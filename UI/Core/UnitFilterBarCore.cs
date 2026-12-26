using System;
using System.Collections.Generic;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// 单位选择栏的纯配置契约，默认值对应参考实现的 3×3、60×48、2px 间距、8px 边框。
/// 正式接线时由 INI 适配层校验并填充；当前不代表已注册功能。
/// </summary>
public sealed record UnitFilterBarSettings
{
    public bool Enabled { get; init; } = true;
    public int Columns { get; init; } = 3;
    public int Rows { get; init; } = 3;
    public int CellWidth { get; init; } = 60;
    public int CellHeight { get; init; } = 48;
    public int CellGap { get; init; } = 2;
    public int BorderWidth { get; init; } = 8;
    public string FrameAsset { get; init; } = "uiext.pcx";
    /// <summary>FrameAsset 尚未就绪（缺失/解码失败/不受支持）时的 Mars 自有 GPL 回退边框；空串=不回退。</summary>
    public string FallbackFrameAsset { get; init; } = "mars_frame.pcx";
    public int LeftOffset { get; init; } = 0;
    /// <summary>距视口底的额外上移量（像素）。Oreo 的战场视口底边没有扣掉命令栏条带（默认 UI 167% 时约 53px），默认上移 56 以免单位栏压住底边栏。</summary>
    public int BottomMargin { get; init; } = 56;
    public bool ShowEmptySlots { get; init; } = true;
    public bool HideInsignificant { get; init; } = true;
    public bool HideDontScore { get; init; } = true;
    public UiRgbColor BackgroundColor { get; init; } = new(0, 0, 0);
    public UiRgbColor HighlightColor { get; init; } = new(255, 255, 100);
    public bool HighlightSelectedGroups { get; init; } = true;
    public string MissingCameoAsset { get; init; } = "uinocameo.pcx";

    public int Capacity => Columns * Rows;

    public bool Validate(out string? error)
    {
        if (Columns < 1 || Columns > 9) { error = "Columns must be in 1..9"; return false; }
        if (Rows < 1 || Rows > 9) { error = "Rows must be in 1..9"; return false; }
        if (Columns * Rows > 9) { error = "Columns*Rows must not exceed 9"; return false; }
        if (CellWidth < 16 || CellWidth > 256) { error = "CellWidth must be in 16..256"; return false; }
        if (CellHeight < 16 || CellHeight > 256) { error = "CellHeight must be in 16..256"; return false; }
        if (CellGap < 0 || CellGap > 64) { error = "CellGap must be in 0..64"; return false; }
        if (BorderWidth < 0 || BorderWidth > 64) { error = "BorderWidth must be in 0..64"; return false; }
        if (FrameAsset is null) { error = "FrameAsset must not be null (use empty string to disable the frame)"; return false; }
        if (FallbackFrameAsset is null) { error = "FallbackFrameAsset must not be null (use empty string to disable the fallback)"; return false; }
        if (LeftOffset < -4096 || LeftOffset > 4096) { error = "LeftOffset must be in -4096..4096"; return false; }
        if (BottomMargin < 0 || BottomMargin > 4096) { error = "BottomMargin must be in 0..4096"; return false; }
        if (MissingCameoAsset is null) { error = "MissingCameoAsset must not be null (use empty string to skip Mars placeholder)"; return false; }
        error = null;
        return true;
    }
}

/// <summary>
/// 引擎适配层提供的单个“当前本地选中对象”纯快照。非 Techno、未在图上等过滤由适配层完成；
/// 这里保留 IsTechno/所有权/类型可得性以复刻分组与点击过滤的所有权规则。
/// </summary>
public readonly record struct SelectedObjectSnapshot(
    ulong Handle,
    bool IsTechno,
    bool IsOwnedByLocalPlayer,
    bool HasType,
    string TypeId,
    bool Insignificant,
    bool DontScore,
    string? GroupAs);

public readonly record struct UnitFilterBarGroup(string GroupKey, string RepresentativeTypeId, ulong RepresentativeHandle);

public readonly record struct UiPixelRect(int X, int Y, int Width, int Height);

public sealed record UnitFilterBarLayout(UiPixelRect Total, IReadOnlyList<UiPixelRect> Cells);

/// <summary>
/// 复刻参考 UnitFilterPanel/UnitFilterButton 的纯决策部分：布局、分组、点击时需取消选中的己方对象集合。
/// 不包含 INI 读取、cameo 资源加载、绘制或引擎本地选中修改。
/// </summary>
public static class UnitFilterBarCore
{
    public static int GridWidth(UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Columns * settings.CellWidth + (settings.Columns - 1) * settings.CellGap;
    }

    public static int GridHeight(UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Rows * settings.CellHeight + (settings.Rows - 1) * settings.CellGap;
    }

    public static UnitFilterBarLayout ComputeLayout(
        int viewX,
        int viewY,
        int viewWidth,
        int viewHeight,
        UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (viewWidth < 0) throw new ArgumentOutOfRangeException(nameof(viewWidth));
        if (viewHeight < 0) throw new ArgumentOutOfRangeException(nameof(viewHeight));

        int tW = GridWidth(settings) + 2 * settings.BorderWidth;
        int tH = GridHeight(settings) + 2 * settings.BorderWidth;
        int x = viewX + settings.LeftOffset;
        int y = viewY + viewHeight - tH - settings.BottomMargin;
        var total = new UiPixelRect(x, y, tW, tH);
        var cells = new UiPixelRect[settings.Capacity];

        int startX = x + settings.BorderWidth;
        int startY = y + settings.BorderWidth;
        int index = 0;
        for (int row = 0; row < settings.Rows; row++)
        {
            int cy = startY + row * (settings.CellHeight + settings.CellGap);
            for (int col = 0; col < settings.Columns; col++)
            {
                int cx = startX + col * (settings.CellWidth + settings.CellGap);
                cells[index++] = new UiPixelRect(cx, cy, settings.CellWidth, settings.CellHeight);
            }
        }
        return new UnitFilterBarLayout(total, cells);
    }

    /// <summary>GroupAs 非空优先；否则回退为单位类型自身 ID（Ares 默认分组语义）。</summary>
    public static string ResolveGroupKey(SelectedObjectSnapshot selected)
    {
        return string.IsNullOrEmpty(selected.GroupAs) ? selected.TypeId : selected.GroupAs;
    }

    public static IReadOnlyList<UnitFilterBarGroup> BuildGroups(
        IEnumerable<SelectedObjectSnapshot> selected,
        UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled)
        {
            return Array.Empty<UnitFilterBarGroup>();
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var groups = new List<UnitFilterBarGroup>();
        int capacity = settings.Capacity;
        foreach (var candidate in selected)
        {
            if (groups.Count >= capacity)
            {
                break;
            }
            if (!candidate.IsTechno || !candidate.IsOwnedByLocalPlayer || !candidate.HasType || string.IsNullOrEmpty(candidate.TypeId))
            {
                continue;
            }
            if (settings.HideInsignificant && candidate.Insignificant)
            {
                continue;
            }
            if (settings.HideDontScore && candidate.DontScore)
            {
                continue;
            }
            string key = ResolveGroupKey(candidate);
            if (seen.Add(key))
            {
                groups.Add(new UnitFilterBarGroup(key, candidate.TypeId, candidate.Handle));
            }
        }
        return groups;
    }

    /// <summary>
    /// 点击某个有效分组格时，返回应按参考行为调用本地 Deselect 的己方对象句柄。
    /// 非己方、非 Techno 不在此列；类型不可得或分组不等于目标键的己方对象需取消选中。
    /// 调用方必须先确认点击格有效并持有当前选中快照；本函数不执行选中修改。
    /// </summary>
    public static IReadOnlyList<ulong> SelectDeselectHandles(
        IEnumerable<SelectedObjectSnapshot> selected,
        string targetGroupKey,
        UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(targetGroupKey);
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Enabled)
        {
            return Array.Empty<ulong>();
        }

        var handles = new List<ulong>();
        foreach (var candidate in selected)
        {
            if (!candidate.IsTechno || !candidate.IsOwnedByLocalPlayer)
            {
                continue;
            }
            bool keep = candidate.HasType
                && !string.IsNullOrEmpty(candidate.TypeId)
                && string.Equals(ResolveGroupKey(candidate), targetGroupKey, StringComparison.Ordinal);
            if (!keep)
            {
                handles.Add(candidate.Handle);
            }
        }
        return handles;
    }
}
