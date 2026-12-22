using System;
using System.Collections.Generic;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// 复刻参考 UnitFilterPanel.RebuildButtons 的有状态纯展示模型：
/// 与上次展示相比，排序后的分组键集合不变则不重建（保留原展示顺序与每格首见类型代表）；
/// 集合变化才用新扫描结果替换按钮分组。场景初始/切换清缓存时 Reset。
/// 不做绘制/命中测试/选中修改/资源加载；空位由适配层按 ShowEmptySlots 与布局容量补齐。
/// </summary>
public sealed class UnitFilterBarPresenter
{
    private readonly UnitFilterBarSettings _settings;
    private readonly List<UnitFilterBarGroup> _groups = new();
    private string[] _lastSortedKeys = Array.Empty<string>();

    public UnitFilterBarPresenter(UnitFilterBarSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Validate(out string? error))
        {
            throw new ArgumentException(error, nameof(settings));
        }
        _settings = settings;
    }

    /// <summary>当前面板应显示的有效分组（按首次出现顺序；不含补位空格）。</summary>
    public IReadOnlyList<UnitFilterBarGroup> Groups => _groups.AsReadOnly();

    public int Capacity => _settings.Capacity;

    /// <summary>刷新展示模型；返回 true 表示分组集合变化、按钮需要重建/重绘。</summary>
    public bool Refresh(IEnumerable<SelectedObjectSnapshot> selected)
    {
        var scanned = UnitFilterBarCore.BuildGroups(selected, _settings);
        var sorted = new string[scanned.Count];
        for (int i = 0; i < scanned.Count; i++)
        {
            sorted[i] = scanned[i].GroupKey;
        }
        Array.Sort(sorted, StringComparer.Ordinal);

        if (sorted.Length == _lastSortedKeys.Length)
        {
            bool same = true;
            for (int i = 0; i < sorted.Length; i++)
            {
                if (!string.Equals(sorted[i], _lastSortedKeys[i], StringComparison.Ordinal))
                {
                    same = false;
                    break;
                }
            }
            if (same)
            {
                return false;
            }
        }

        _groups.Clear();
        for (int i = 0; i < scanned.Count; i++)
        {
            _groups.Add(scanned[i]);
        }
        _lastSortedKeys = sorted;
        return true;
    }

    /// <summary>场景清理/切换时清空已展示分组与上次键集合；之后同一选中需要重新重建。</summary>
    public void Reset()
    {
        _groups.Clear();
        _lastSortedKeys = Array.Empty<string>();
    }
}
