using System;
using System.Collections.Generic;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// 对象的稳定绘制身份：句柄槽 + 唯一代际（对应参考实现的地址 + UniqueID 核对）。
/// 同一槽位被新对象复用时 UniqueId 不同，旧记录的残影清理不得误重绘新对象。
/// </summary>
public readonly record struct HighlightObjectKey(ulong Handle, ulong UniqueId);

public readonly record struct HighlightObjectUpdate(
    HighlightObjectKey Key,
    int Strength,
    bool Changed,
    bool IsNew,
    bool Finished);

/// <summary>
/// 一次 Advance 的结果。Observed 覆盖传入的全部当前选中可用对象（含已完成/强度为0者）；
/// RestoreRedraws 是已离开选中集合、但原强度&gt;0 且仍以同一身份存活的旧对象，
/// 适配层应对它们请求本地本体/动画重绘以清除残影。两者都只是重绘意图，不执行绘制。
/// </summary>
public sealed record HighlightAdvanceResult(
    IReadOnlyList<HighlightObjectUpdate> Observed,
    IReadOnlyList<HighlightObjectKey> RestoreRedraws);

/// <summary>
/// 复刻参考 SelectionHighlight.Update/Observe 的纯本地状态机：
/// 以本地毫秒时钟推进选中脉冲、在强度变化时报告重绘意图、移除离开选中的记录并核对仍需清残影的存活对象。
/// 不访问引擎、不选择渲染标度、不执行重绘/绘制；调用方只传入当前选中且可用的对象身份与仍存活可用对象身份。
/// </summary>
public sealed class SelectionHighlightTracker
{
    private struct Entry
    {
        public uint Started;
        public int Value;
        public uint SeenAt;
        public bool Finished;
    }

    private readonly Dictionary<HighlightObjectKey, Entry> _entries = new();
    private readonly SelectionHighlightSettings _settings;
    private readonly uint _duration;

    public SelectionHighlightTracker(SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Validate(out string? error))
        {
            throw new ArgumentException(error, nameof(settings));
        }
        _settings = settings;
        _duration = checked((uint)(settings.RiseMilliseconds + settings.FadeMilliseconds));
    }

    public int TrackedCount => _entries.Count;

    /// <summary>场景清理/读档结束时调用，丢弃全部脉冲与清理意图；之后不再报告旧对象。</summary>
    public void Reset() => _entries.Clear();

    public HighlightAdvanceResult Advance(
        uint nowMilliseconds,
        IReadOnlyList<HighlightObjectKey> selectedUsableObjects,
        IReadOnlyList<HighlightObjectKey> liveUsableObjects)
    {
        ArgumentNullException.ThrowIfNull(selectedUsableObjects);
        ArgumentNullException.ThrowIfNull(liveUsableObjects);

        var observed = new List<HighlightObjectUpdate>(selectedUsableObjects.Count);
        var seen = new HashSet<HighlightObjectKey>();
        foreach (var key in selectedUsableObjects)
        {
            if (!seen.Add(key))
            {
                throw new ArgumentException("duplicate selected object key", nameof(selectedUsableObjects));
            }

            if (_entries.TryGetValue(key, out Entry entry))
            {
                entry.SeenAt = nowMilliseconds;
                if (!entry.Finished)
                {
                    uint elapsed = unchecked(nowMilliseconds - entry.Started);
                    int value = SelectionHighlightCore.ComputeStrength(elapsed, _settings);
                    bool changed = value != entry.Value;
                    entry.Value = value;
                    entry.Finished = elapsed >= _duration;
                    _entries[key] = entry;
                    observed.Add(new HighlightObjectUpdate(key, value, changed, false, entry.Finished));
                }
                else
                {
                    _entries[key] = entry;
                    observed.Add(new HighlightObjectUpdate(key, entry.Value, false, false, true));
                }
                continue;
            }

            // 首次观察到该选中对象：此刻起算，强度0但需要一次本体重绘来建立脉冲起点。
            var fresh = new Entry { Started = nowMilliseconds, Value = 0, SeenAt = nowMilliseconds, Finished = false };
            _entries[key] = fresh;
            observed.Add(new HighlightObjectUpdate(key, 0, true, true, false));
        }

        var restore = new List<HighlightObjectKey>();
        if (_entries.Count == 0)
        {
            return new HighlightAdvanceResult(observed.AsReadOnly(), restore.AsReadOnly());
        }

        var removeKeys = new List<HighlightObjectKey>();
        var restoreCandidates = new List<HighlightObjectKey>();
        foreach (var pair in _entries)
        {
            if (pair.Value.SeenAt == nowMilliseconds)
            {
                continue;
            }
            removeKeys.Add(pair.Key);
            if (pair.Value.Value > 0)
            {
                restoreCandidates.Add(pair.Key);
            }
        }
        foreach (var key in removeKeys)
        {
            _entries.Remove(key);
        }

        if (restoreCandidates.Count > 0)
        {
            var live = new HashSet<HighlightObjectKey>();
            foreach (var key in liveUsableObjects)
            {
                live.Add(key);
            }
            foreach (var candidate in restoreCandidates)
            {
                // 键同时包含句柄槽与 UniqueId：已销毁或同槽换新对象都不会命中。
                if (live.Contains(candidate))
                {
                    restore.Add(candidate);
                }
            }
        }
        return new HighlightAdvanceResult(observed.AsReadOnly(), restore.AsReadOnly());
    }
}
