namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>RGB 颜色（三通道各 0..255）。</summary>
public readonly record struct UiRgbColor(byte R, byte G, byte B);

/// <summary>RGBA 颜色（四通道各 0..255）；alpha 用于本地范围预览。</summary>
public readonly record struct UiRgbaColor(byte R, byte G, byte B, byte A);
