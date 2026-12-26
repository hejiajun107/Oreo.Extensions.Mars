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
/// 产生八个绘制片段（四角保持边宽原尺寸，四边沿一个方向延展，中心不绘制）。
/// 边宽同时受素材半边与目标半边限制，避免重叠/负尺寸；空素材/零边宽返回空列表。
/// </summary>
public static class NineSliceGeometry
{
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
        if (srcMidW > 0 && dstMidW > 0)
            parts.Add(new(NineSlicePart.Top, new UiPixelRect(b, 0, srcMidW, b), new UiPixelRect(x + b, y, dstMidW, b)));
        parts.Add(new(NineSlicePart.TopRight, new UiPixelRect(imageWidth - b, 0, b, b), new UiPixelRect(x + w - b, y, b, b)));
        if (srcMidH > 0 && dstMidH > 0)
        {
            parts.Add(new(NineSlicePart.Left, new UiPixelRect(0, b, b, srcMidH), new UiPixelRect(x, y + b, b, dstMidH)));
            parts.Add(new(NineSlicePart.Right, new UiPixelRect(imageWidth - b, b, b, srcMidH), new UiPixelRect(x + w - b, y + b, b, dstMidH)));
        }
        parts.Add(new(NineSlicePart.BottomLeft, new UiPixelRect(0, imageHeight - b, b, b), new UiPixelRect(x, y + h - b, b, b)));
        if (srcMidW > 0 && dstMidW > 0)
            parts.Add(new(NineSlicePart.Bottom, new UiPixelRect(b, imageHeight - b, srcMidW, b), new UiPixelRect(x + b, y + h - b, dstMidW, b)));
        parts.Add(new(NineSlicePart.BottomRight, new UiPixelRect(imageWidth - b, imageHeight - b, b, b), new UiPixelRect(x + w - b, y + h - b, b, b)));
        return parts.AsReadOnly();
    }
}
