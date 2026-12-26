using System;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// 屏幕空间的整数像素圆：以长按落点（“目标点”）为圆心，指针当前到圆心的距离为半径。
/// 仅描述本地手势几何，不包含引擎状态；像素包含判定用圆心到像素坐标的欧氏距离平方。
/// </summary>
public readonly record struct UiPixelCircle(int CenterX, int CenterY, int Radius)
{
    /// <summary>圆的像素外接正方形（左上角与直径）。绘制时把圆形纹理铺满这个正方形。</summary>
    public UiPixelRect Bounds => new(CenterX - Radius, CenterY - Radius, Radius * 2 + 1, Radius * 2 + 1);

    /// <summary>以整数像素坐标判定是否落在圆内（边界包含）：dx^2+dy^2 &lt;= radius^2。</summary>
    public bool Contains(int x, int y)
    {
        long dx = (long)x - CenterX;
        long dy = (long)y - CenterY;
        long r = Radius;
        return dx * dx + dy * dy <= r * r;
    }

    /// <summary>
    /// 由长按起点（圆心）与当前指针位置求圆：半径 = floor(sqrt(dx^2 + dy^2))，
    /// 即不超过指针实际距离的最大整数像素半径。该值与“位移平方 &gt; 死区平方”判定等价。
    /// </summary>
    public static UiPixelCircle FromDrag(int originX, int originY, int currentX, int currentY)
    {
        long dx = (long)currentX - originX;
        long dy = (long)currentY - originY;
        long squared = dx * dx + dy * dy;
        return new UiPixelCircle(originX, originY, FloorSqrt(squared));
    }

    private static int FloorSqrt(long value)
    {
        if (value <= 0) return 0;
        long r = (long)Math.Sqrt((double)value);
        while ((r + 1) * (r + 1) <= value) r++;
        while (r * r > value) r--;
        return checked((int)r);
    }
}
