#!/usr/bin/env python3
"""Import the user-supplied retail `uiext.pcx` frame as a local (untracked) Mars asset.

WHY THIS TOOL EXISTS
--------------------
Mars does not redistribute the retail/third-party `uiext.pcx` artwork. The
repository only ships Mars' own GPL placeholder `assets/ui/mars_frame.pcx`.
If you own a copy of the real retail artwork (for example `F:\\ra2素材\\uiext.pcx`),
run this tool once on your machine to put a cleaned copy at
`assets/ui/uiext.pcx`. That path is ignored by `.gitignore` and must never be
committed.

The retail file is a 472x448, 8-bit, 3-plane (direct RGB) RLE PCX. Oreo's C4
picture decoder draws it with exact magenta `(255,0,255)` chroma-key
transparency. The artwork's four corners contain a handful of near-magenta
anti-aliased pixels (e.g. `(240,0,240)`, `(189,13,190)`, `(171,3,173)`). They
are not exactly magenta, so the host draws them as bright pink dots on the
opaque frame corner. The reference mod's `PanelFrame.FixCornerFringe` masks
the same defect for its 565 surfaces by blending each near-magenta pixel
towards the nearest foreground neighbour.

This tool implements that idea for 8-bit RGB:

1. Decode the source PCX (3-plane direct RGB, RLE).
2. Look at the four `slice x slice` corner patches only.
3. A pixel is "fringe" when, in RGB565 terms, red >= 10, blue >= 10 and
   green <= 8 (i.e. `r >> 3 >= 10`, `b >> 3 >= 10`, `g >> 2 <= 8`) and it is
   not the exact key colour.
4. For each fringe pixel, find the nearest non-black, non-fringe neighbour in
   a 5x5 window; scale that foreground colour by the pixel's green ratio
   (`g / neighbour_g`, clamped to 63/63) so the pink component is absorbed
   into a dark neutral bevel pixel. With no usable neighbour, paint black.
5. Re-encode as a 3-plane direct-RGB RLE PCX and write it to the destination.

The original file is never modified. Running the tool is optional: without the
imported file the Mars component falls back to its own `mars_frame.pcx`.

Usage:
    python tools/import_real_uiext.py "F:\\ra2素材\\uiext.pcx"
    python tools/import_real_uiext.py <source.pcx> --dest assets/ui/uiext.pcx --slice 8

Only the Python standard library is required. Output is deterministic.
"""

from __future__ import annotations

import argparse
import hashlib
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_DEST = ROOT / "assets" / "ui" / "uiext.pcx"
DEFAULT_SLICE = 8
MAGENTA = (255, 0, 255)


def decode_pcx3(path: Path) -> tuple[int, int, bytearray, bytes]:
    """Decode a 3-plane 8-bit direct-RGB RLE PCX. Returns width, height, rgb, header."""
    data = path.read_bytes()
    if len(data) < 128:
        raise ValueError("PCX shorter than the 128-byte header")
    header = data[:128]
    if header[0] != 0x0A or header[1] != 5 or header[2] != 1 or header[3] != 8:
        raise ValueError("expected PCX version 5, RLE encoding 1, 8 bits per plane")
    xmin = int.from_bytes(header[4:6], "little")
    ymin = int.from_bytes(header[6:8], "little")
    xmax = int.from_bytes(header[8:10], "little")
    ymax = int.from_bytes(header[10:12], "little")
    planes = header[65]
    bpl = int.from_bytes(header[66:68], "little")
    if planes != 3:
        raise ValueError(f"expected 3-plane direct RGB PCX, got planes={planes}")
    width = xmax - xmin + 1
    height = ymax - ymin + 1
    if width <= 0 or height <= 0 or bpl < width:
        raise ValueError("invalid PCX geometry")

    stride = bpl * planes
    expected = stride * height
    scan = bytearray()
    i = 128
    n = len(data)
    while len(scan) < expected and i < n:
        b = data[i]
        i += 1
        if b >= 0xC0:
            count = b & 0x3F
            if count == 0:
                raise ValueError("PCX RLE run count is zero")
            if i >= n:
                raise ValueError("PCX RLE truncated")
            scan.extend(bytes([data[i]]) * count)
            i += 1
        else:
            scan.append(b)
    if len(scan) != expected:
        raise ValueError(f"PCX scan data size mismatch: got {len(scan)}, expected {expected}")
    if i < n and any(data[i:]):
        raise ValueError("unexpected trailing non-zero bytes after PCX scan data")

    rgb = bytearray(width * height * 3)
    out = 0
    for row in range(height):
        base = row * stride
        red = base
        green = base + bpl
        blue = base + 2 * bpl
        for col in range(width):
            rgb[out] = scan[red + col]
            rgb[out + 1] = scan[green + col]
            rgb[out + 2] = scan[blue + col]
            out += 3
    return width, height, rgb, header


def is_fringe(r: int, g: int, b: int) -> bool:
    """Near-magenta anti-aliasing pixel in RGB565 terms (same class as the reference)."""
    if (r, g, b) == MAGENTA:
        return False
    return (r >> 3) >= 10 and (b >> 3) >= 10 and (g >> 2) <= 8


def clean_corner_fringe(width: int, height: int, rgb: bytearray, slice_px: int) -> list[tuple[int, int, tuple[int, int, int], tuple[int, int, int]]]:
    """Rewrite fringe pixels inside the four `slice x slice` corner patches.

    Returns a report list of (x, y, before, after).
    """
    if slice_px <= 0 or slice_px * 2 > min(width, height):
        raise ValueError("slice must be positive and at most half the image size")

    def corner(x: int, y: int) -> bool:
        return (x < slice_px or x >= width - slice_px) and (y < slice_px or y >= height - slice_px)

    def get(x: int, y: int) -> tuple[int, int, int]:
        o = (y * width + x) * 3
        return rgb[o], rgb[o + 1], rgb[o + 2]

    report: list[tuple[int, int, tuple[int, int, int], tuple[int, int, int]]] = []
    for y in range(height):
        if not (y < slice_px or y >= height - slice_px):
            continue
        for x in range(width):
            if not corner(x, y):
                continue
            r, g, b = get(x, y)
            if not is_fringe(r, g, b):
                continue
            # Nearest non-black, non-fringe foreground colour in a 5x5 window.
            # Same scan order as the reference: dy ascending, dx ascending,
            # first strictly-smaller distance wins (ties keep the earlier one).
            fr = -1
            fg = fb = 0
            best = 1 << 30
            for dy in range(-2, 3):
                for dx in range(-2, 3):
                    if dx == 0 and dy == 0:
                        continue
                    nx, ny = x + dx, y + dy
                    if nx < 0 or ny < 0 or nx >= width or ny >= height:
                        continue
                    nr, ng, nb = get(nx, ny)
                    if nr == 0 and ng == 0 and nb == 0:
                        continue
                    if is_fringe(nr, ng, nb):
                        continue
                    d = dx * dx + dy * dy
                    if d < best:
                        best = d
                        fr, fg, fb = nr, ng, nb
            if fr < 0:
                out = (0, 0, 0)
            else:
                ratio = min(63, g * 63 // fg) if fg > 0 else 0
                out = (fr * ratio // 63, fg * ratio // 63, fb * ratio // 63)
            report.append((x, y, (r, g, b), out))
            o = (y * width + x) * 3
            rgb[o], rgb[o + 1], rgb[o + 2] = out
    return report


def encode_rle_row(row: bytes | bytearray, out: bytearray) -> None:
    index = 0
    n = len(row)
    while index < n:
        value = row[index]
        run = 1
        while index + run < n and row[index + run] == value and run < 63:
            run += 1
        if run > 1 or value >= 0xC0:
            out.append(0xC0 | run)
            out.append(value)
        else:
            out.append(value)
        index += run


def encode_pcx3(width: int, height: int, rgb: bytearray) -> bytes:
    """Encode a 3-plane direct-RGB RLE PCX (same layout Oreo's decoder accepts)."""
    if len(rgb) != width * height * 3:
        raise ValueError("RGB buffer does not match dimensions")
    out = bytearray(128)
    out[0] = 0x0A  # manufacturer
    out[1] = 5  # version
    out[2] = 1  # RLE encoding
    out[3] = 8  # bits per pixel per plane
    out[8:10] = (width - 1).to_bytes(2, "little")
    out[10:12] = (height - 1).to_bytes(2, "little")
    out[12:14] = width.to_bytes(2, "little")  # horizontal DPI
    out[14:16] = height.to_bytes(2, "little")  # vertical DPI
    out[65] = 3  # planes
    out[66:68] = width.to_bytes(2, "little")  # bytes per line, per plane
    out[68:70] = (1).to_bytes(2, "little")  # colour palette type: direct RGB
    out[70:72] = width.to_bytes(2, "little")
    out[72:74] = height.to_bytes(2, "little")

    red = bytearray(width)
    green = bytearray(width)
    blue = bytearray(width)
    for y in range(height):
        row = y * width * 3
        for x in range(width):
            o = row + x * 3
            red[x] = rgb[o]
            green[x] = rgb[o + 1]
            blue[x] = rgb[o + 2]
        encode_rle_row(red, out)
        encode_rle_row(green, out)
        encode_rle_row(blue, out)
    return bytes(out)


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Import and clean the retail uiext.pcx frame as a local (untracked) Mars asset.")
    parser.add_argument("source", help="Path to the user-supplied uiext.pcx (retail artwork; NOT redistributed)")
    parser.add_argument("--dest", default=str(DEFAULT_DEST), help="Destination PCX (default: assets/ui/uiext.pcx, git-ignored)")
    parser.add_argument("--slice", type=int, default=DEFAULT_SLICE, help="Corner patch size in pixels (default 8, matching the nine-slice border)")
    args = parser.parse_args(argv)

    source = Path(args.source)
    dest = Path(args.dest)
    src_bytes = source.read_bytes()
    width, height, rgb, _header = decode_pcx3(source)
    report = clean_corner_fringe(width, height, rgb, args.slice)

    encoded = encode_pcx3(width, height, rgb)
    # Round-trip self check: decode the output again and compare the RGB buffer.
    tmp = dest.with_suffix(dest.suffix + ".verify")
    tmp.write_bytes(encoded)
    try:
        vw, vh, vrgb, _ = decode_pcx3(tmp)
    finally:
        tmp.unlink(missing_ok=True)
    if (vw, vh) != (width, height) or bytes(vrgb) != bytes(rgb):
        raise AssertionError("round-trip verification failed")

    dest.parent.mkdir(parents=True, exist_ok=True)
    dest.write_bytes(encoded)
    print(f"source {source} ({width}x{height}) sha256={hashlib.sha256(src_bytes).hexdigest()}")
    print(f"cleaned fringe pixels: {len(report)} (corner slice={args.slice})")
    for x, y, before, after in report:
        print(f"  ({x:3d},{y:3d}) {before} -> {after}")
    print(f"output {dest} sha256={hashlib.sha256(encoded).hexdigest()} bytes={len(encoded)}")
    print("NOTE: assets/ui/uiext.pcx is git-ignored retail artwork; do not commit it.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
