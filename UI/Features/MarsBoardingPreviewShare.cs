using System.Runtime.CompilerServices;
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Core;
using CoreCircle = Oreo.Extensions.Mars.UI.Core.UiPixelCircle;

namespace Oreo.Extensions.Mars.UI.Features;

/// <summary>BatchBoarding 计算出的本地圆形范围预览；由 pack 的唯一 UI 覆盖层所有者 UnitFilterBarComponent 负责绘制。</summary>
internal readonly record struct BoardingPreviewVisual(CoreCircle Circle, UiRgbaColor Fill, UiRgbaColor Border);

internal static class MarsBoardingPreviewShare
{
    private sealed class Box
    {
        public BoardingPreviewVisual? Value;
    }

    private static readonly ConditionalWeakTable<ExtensionContext, Box> Table = new();

    public static void Set(ExtensionContext context, BoardingPreviewVisual? value)
    {
        if (context == null) return;
        var box = Table.GetValue(context, static _ => new Box());
        box.Value = value;
    }

    public static BoardingPreviewVisual? Get(ExtensionContext context)
    {
        if (context != null && Table.TryGetValue(context, out Box? box)) return box.Value;
        return null;
    }
}
