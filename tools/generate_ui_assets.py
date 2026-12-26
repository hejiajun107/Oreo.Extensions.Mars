"""Generate Mars' own small GPL-compatible UI assets (no third-party art).

Run from the repository root:
    python tools/generate_ui_assets.py

Outputs (deployed with the Mars mod under the active mod folder):
    NOTE: the real `uiext.pcx` frame art is user-supplied (not redistributed here).
    assets/ui/mars_white.png   8x8 opaque white; UiNode.Tint gives configurable solid colours.
    assets/ui/mars_frame.pcx   24x24 beveled frame; Mars' own GPL nine-slice fallback border (slice width 8).
    assets/ui/uinocameo.pcx    60x48 neutral missing-cameo placeholder.
    assets/ui/mars_circle_fill.png  256x256 white opaque antialiased disc (alpha mask) for the BatchBoarding circular range fill; tinted by PreviewFillColor.
    assets/ui/mars_circle_ring.png  256x256 white opaque antialiased ring (alpha mask) for the circular border; tinted by PreviewBorderColor.
"""
from pathlib import Path
from PIL import Image, ImageDraw

OUT = Path(__file__).resolve().parent.parent / "assets" / "ui"
OUT.mkdir(parents=True, exist_ok=True)


def make_white() -> None:
    Image.new("RGBA", (8, 8), (255, 255, 255, 255)).save(OUT / "mars_white.png")


def make_frame() -> None:
    # 24x24 = 8px corners + 8px middle + 8px corners. The edge slices are
    # constant along their stretch direction, so UiImage scaling stays clean.
    w = h = 24
    img = Image.new("RGB", (w, h), (88, 96, 110))
    px = img.load()
    for y in range(h):
        for x in range(w):
            edge = min(x, y, w - 1 - x, h - 1 - y)  # 0 = outside, 7 = innermost
            top_left = x < w // 2 or y < h // 2
            if edge == 0:
                c = (30, 34, 42)
            elif edge == 1:
                c = (170, 178, 190) if top_left else (44, 48, 58)
            elif edge == 2:
                c = (132, 142, 158) if top_left else (60, 66, 78)
            elif edge == 3:
                c = (96, 106, 122)
            elif edge == 4:
                c = (76, 84, 98)
            elif edge == 5:
                c = (60, 66, 78)
            elif edge == 6:
                c = (42, 46, 56)
            else:
                c = (28, 32, 40)
            px[x, y] = c
    img.save(OUT / "mars_frame.pcx")


def make_circle_textures() -> None:
    # 256x256 RGBA masks, white with alpha coverage. Stretched to the circle's
    # bounding square by UiImage and tinted by the range preview colours.
    # The fill is a 3px antialiased outer edge; the ring is centred on r=0.97 of
    # the half-size with a ~3px feather so both read cleanly at common radii.
    size = 256
    r = size / 2.0
    fill = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    ring = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    pf, pr = fill.load(), ring.load()
    ring_center = 0.955 * r
    ring_half = 2.5
    for y in range(size):
        for x in range(size):
            d = ((x + 0.5) - r) ** 2 + ((y + 0.5) - r) ** 2
            dist = d ** 0.5
            fa = max(0.0, min(1.0, r - dist + 0.5))
            pf[x, y] = (255, 255, 255, int(round(255 * fa)))
            ra = max(0.0, min(1.0, ring_half - abs(dist - ring_center) + 0.5))
            pr[x, y] = (255, 255, 255, int(round(255 * ra)))
    fill.save(OUT / "mars_circle_fill.png")
    ring.save(OUT / "mars_circle_ring.png")


def make_missing_cameo() -> None:
    w, h = 60, 48
    img = Image.new("RGB", (w, h), (24, 30, 42))
    d = ImageDraw.Draw(img)
    d.rectangle((1, 1, w - 2, h - 2), outline=(58, 72, 94))
    d.rectangle((4, 4, w - 5, h - 5), outline=(34, 44, 60))
    for i in range(0, w, 8):
        d.line((i, 5, i + 20, 5), fill=(30, 38, 52))
    d.text((24, 17), "?", fill=(120, 150, 190))
    img.save(OUT / "uinocameo.pcx")


if __name__ == "__main__":
    make_white()
    make_frame()
    make_missing_cameo()
    make_circle_textures()
    print("generated", sorted(p.name for p in OUT.iterdir()))
