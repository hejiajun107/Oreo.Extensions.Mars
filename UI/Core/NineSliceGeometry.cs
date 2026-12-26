using System;
using System.Collections.Generic;

namespace Oreo.Extensions.Mars.UI.Core;

public enum NineSlicePart
{
    TopLeft = 0,
    Top = 1,
    TopRight = 2,
    Left = 3,
    Right = 4,
    BottomLeft = 5,
    Bottom = 6,
    BottomRight = 7,
}

public readonly record struct NineSlicePlacement(NineSlicePart Part, UiPixelRect Source, UiPixelRect Destination);

/// <summary>
/// Mars 自有的九宫格切片几何（不是引擎/SDK 功能）：给定素材像素宽高、配置边宽与目标矩形，
/// 产生角/边绘制片段（四角保持边宽原尺寸；边条 1:1 采样：源边条不短于目标跨度时
/// 取中点裁剪，短于目标时从源边条起点平铺并在最后一块按目标剩余宽度裁剪；中心不绘制）。
/// 边宽同时受素材半边与目标半边限制，避免重叠/负尺寸；空素材/零边宽返回空列表。
/// 与参考 PanelFrame 的 1:1 切片一致，边条不做最近邻缩放；需要平铺且单条边所需
/// 块数超过 <see cref="MaxTilesPerEdge"/> 时，该边退回整条源边条拉伸以限制节点数。
/// </summary>
public static class NineSliceGeometry
{
    /// <summary>单条边最多生成的平铺块数（内部安全上限，避免极窄源边条产生无界节点）。</summary>
    public const int MaxTilesPerEdge = 32;

    public static IReadOnlyList<NineSlicePlacement> Compute(
        UiPixelRect destination,
        int imageWidth,
        int imageHeight,
        int borderWidth)
    {
        if (destination.Width <= 0 || destination.Height <= 0 || imageWidth <= 0 || imageHeight <= 0 || borderWidth <= 0)
        {
            return Array.Empty<NineSlicePlacement>();
        }
        int b = Math.Min(borderWidth, Math.Min(Math.Min(imageWidth / 2, imageHeight / 2), Math.Min(destination.Width / 2, destination.Height / 2)));
        if (b <= 0)
        {
            return Array.Empty<NineSlicePlacement>();
        }

        int x = destination.X;
        int y = destination.Y;
        int w = destination.Width;
        int h = destination.Height;
        int srcMidW = imageWidth - 2 * b;
        int srcMidH = imageHeight - 2 * b;
        int dstMidW = w - 2 * b;
        int dstMidH = h - 2 * b;
        var parts = new List<NineSlicePlacement>(8);

        parts.Add(new(NineSlicePart.TopLeft, new UiPixelRect(0, 0, b, b), new UiPixelRect(x, y, b, b)));
        AddHorizontalEdge(parts, NineSlicePart.Top, b, 0, b, srcMidW, dstMidW, x + b, y, b);
        parts.Add(new(NineSlicePart.TopRight, new UiPixelRect(imageWidth - b, 0, b, b), new UiPixelRect(x + w - b, y, b, b)));
        AddVerticalEdge(parts, NineSlicePart.Left, 0, b, b, srcMidH, dstMidH, x, y + b, b);
        AddVerticalEdge(parts, NineSlicePart.Right, imageWidth - b, b, b, srcMidH, dstMidH, x + w - b, y + b, b);
        parts.Add(new(NineSlicePart.BottomLeft, new UiPixelRect(0, imageHeight - b, b, b), new UiPixelRect(x, y + h - b, b, b)));
        AddHorizontalEdge(parts, NineSlicePart.Bottom, b, imageHeight - b, b, srcMidW, dstMidW, x + b, y + h - b, b);
        parts.Add(new(NineSlicePart.BottomRight, new UiPixelRect(imageWidth - b, imageHeight - b, b, b), new UiPixelRect(x + w - b, y + h - b, b, b)));
        return parts.AsReadOnly();
    }

    private static void AddHorizontalEdge(
        List<NineSlicePlacement> parts,
        NineSlicePart part,
        int srcX, int srcY, int srcThickness, int srcSpan, int dstSpan,
        int dstX, int dstY, int dstThickness)
    {
        if (srcSpan <= 0 || dstSpan <= 0 || dstThickness <= 0) return;
        if (srcSpan >= dstSpan)
        {
            // Reference PanelFrame: a source edge at least as long as the
            // destination keeps its middle: 1:1, no scaling.
            int offset = (srcSpan - dstSpan) / 2;
            parts.Add(new(part, new UiPixelRect(srcX + offset, srcY, dstSpan, srcThickness),
                new UiPixelRect(dstX, dstY, dstSpan, dstThickness)));
            return;
        }
        int tiles = (dstSpan + srcSpan - 1) / srcSpan;
        if (tiles > MaxTilesPerEdge)
        {
            // Safety bound for pathological tiny images: one stretched piece.
            parts.Add(new(part, new UiPixelRect(srcX, srcY, srcSpan, srcThickness),
                new UiPixelRect(dstX, dstY, dstSpan, dstThickness)));
            return;
        }
        for (int done = 0; done < dstSpan; done += srcSpan)
        {
            int length = Math.Min(srcSpan, dstSpan - done);
            parts.Add(new(part, new UiPixelRect(srcX, srcY, length, srcThickness),
                new UiPixelRect(dstX + done, dstY, length, dstThickness)));
        }
    }

    private static void AddVerticalEdge(
        List<NineSlicePlacement> parts,
        NineSlicePart part,
        int srcX, int srcY, int srcThickness, int srcSpan, int dstSpan,
        int dstX, int dstY, int dstThickness)
    {
        if (srcSpan <= 0 || dstSpan <= 0 || dstThickness <= 0) return;
        if (srcSpan >= dstSpan)
        {
            int offset = (srcSpan - dstSpan) / 2;
            parts.Add(new(part, new UiPixelRect(srcX, srcY + offset, srcThickness, dstSpan),
                new UiPixelRect(dstX, dstY, dstThickness, dstSpan)));
            return;
        }
        int tiles = (dstSpan + srcSpan - 1) / srcSpan;
        if (tiles > MaxTilesPerEdge)
        {
            parts.Add(new(part, new UiPixelRect(srcX, srcY, srcThickness, srcSpan),
                new UiPixelRect(dstX, dstY, dstThickness, dstSpan)));
            return;
        }
        for (int done = 0; done < dstSpan; done += srcSpan)
        {
            int length = Math.Min(srcSpan, dstSpan - done);
            parts.Add(new(part, new UiPixelRect(srcX, srcY, srcThickness, length),
                new UiPixelRect(dstX, dstY + done, dstThickness, length)));
        }
    }
}
