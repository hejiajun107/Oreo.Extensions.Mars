using System;
using System.Collections.Generic;
using System.Linq;

namespace Oreo.Extensions.Mars.UI.Core;

public enum BoardingAllocationMode
{
    BalancedRoundRobin = 0,
    FillFirst = 1,
}

/// <summary>
/// 批量上车的纯配置契约。默认值是新功能草案（350ms 长按、8px 死区、均衡轮转），
/// 正式接线时由 INI 适配层校验并填充；当前不代表已注册功能或已实现真实输入。
/// </summary>
public sealed record BatchBoardingSettings
{
    public bool Enabled { get; init; } = true;
    public int LongPressMilliseconds { get; init; } = 350;
    public int DragDeadzonePixels { get; init; } = 8;
    public BoardingAllocationMode AllocationMode { get; init; } = BoardingAllocationMode.BalancedRoundRobin;
    public bool OwnCarriersOnly { get; init; } = true;
    public bool IncludeGroundCarriers { get; init; } = true;
    public bool IncludeAirCarriers { get; init; } = true;
    public bool IncludeNavalCarriers { get; init; } = true;
    public bool IncludeBuildingCarriers { get; init; } = false;
    public bool ShowRangePreview { get; init; } = true;
    public UiRgbaColor PreviewFillColor { get; init; } = new(64, 160, 255, 64);
    public UiRgbaColor PreviewBorderColor { get; init; } = new(255, 255, 255, 192);
    public bool CancelOnRightClick { get; init; } = true;

    public bool Validate(out string? error)
    {
        if (LongPressMilliseconds < 50 || LongPressMilliseconds > 5000) { error = "LongPressMilliseconds must be in 50..5000"; return false; }
        if (DragDeadzonePixels < 0 || DragDeadzonePixels > 256) { error = "DragDeadzonePixels must be in 0..256"; return false; }
        if (AllocationMode != BoardingAllocationMode.BalancedRoundRobin && AllocationMode != BoardingAllocationMode.FillFirst)
        {
            error = "AllocationMode must be BalancedRoundRobin or FillFirst";
            return false;
        }
        error = null;
        return true;
    }
}

/// <summary>候选载具的纯输入：稳定身份与引擎已确认的剩余可接纳空位（非负）。</summary>
public readonly record struct BoardingCarrierSlot(ulong CarrierId, int FreeCapacity);

/// <summary>一个单位到一个载具的分配建议；不是已执行的权威命令。</summary>
public readonly record struct BoardingAssignment(ulong UnitId, ulong CarrierId);

public sealed record BoardingPlan(IReadOnlyList<BoardingAssignment> Assignments, IReadOnlyList<ulong> UnassignedUnits);

/// <summary>
/// 批量上车的确定性分配内核。输入已由引擎适配层冻结为稳定身份与剩余容量；
/// CanBoard 代表引擎的逐对可接纳判定。本内核不移动单位、不修改乘客列表、不提交命令。
/// </summary>
public static class BatchBoardingPlanner
{
    public static BoardingPlan Plan(
        IEnumerable<ulong> selectedUnitIds,
        IEnumerable<BoardingCarrierSlot> candidateCarriers,
        BoardingAllocationMode mode,
        Func<ulong, ulong, bool> canBoard)
    {
        ArgumentNullException.ThrowIfNull(selectedUnitIds);
        ArgumentNullException.ThrowIfNull(candidateCarriers);
        ArgumentNullException.ThrowIfNull(canBoard);
        if (mode != BoardingAllocationMode.BalancedRoundRobin && mode != BoardingAllocationMode.FillFirst)
        {
            throw new ArgumentOutOfRangeException(nameof(mode), "unknown boarding allocation mode");
        }

        var units = selectedUnitIds.ToArray();
        Array.Sort(units);
        for (int i = 1; i < units.Length; i++)
        {
            if (units[i] == units[i - 1])
            {
                throw new ArgumentException("duplicate selected unit id", nameof(selectedUnitIds));
            }
        }

        var carriers = candidateCarriers.ToArray();
        for (int i = 0; i < carriers.Length; i++)
        {
            if (carriers[i].FreeCapacity < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(candidateCarriers), "carrier free capacity must be non-negative");
            }
        }
        Array.Sort(carriers, static (a, b) => a.CarrierId.CompareTo(b.CarrierId));
        for (int i = 1; i < carriers.Length; i++)
        {
            if (carriers[i].CarrierId == carriers[i - 1].CarrierId)
            {
                throw new ArgumentException("duplicate carrier id", nameof(candidateCarriers));
            }
        }

        int count = carriers.Length;
        var remaining = new int[count];
        for (int i = 0; i < count; i++)
        {
            remaining[i] = carriers[i].FreeCapacity;
        }

        var assignments = new List<BoardingAssignment>(units.Length);
        var unassigned = new List<ulong>();
        int cursor = 0;
        foreach (ulong unitId in units)
        {
            int chosen = -1;
            for (int attempt = 0; attempt < count; attempt++)
            {
                int index = mode == BoardingAllocationMode.BalancedRoundRobin
                    ? (cursor + attempt) % count
                    : attempt;
                if (remaining[index] <= 0)
                {
                    continue;
                }
                if (!canBoard(unitId, carriers[index].CarrierId))
                {
                    continue;
                }
                chosen = index;
                break;
            }

            if (chosen < 0)
            {
                unassigned.Add(unitId);
                continue;
            }
            assignments.Add(new BoardingAssignment(unitId, carriers[chosen].CarrierId));
            remaining[chosen]--;
            if (mode == BoardingAllocationMode.BalancedRoundRobin)
            {
                cursor = (chosen + 1) % count;
            }
        }
        return new BoardingPlan(assignments.AsReadOnly(), unassigned.AsReadOnly());
    }

    public static BoardingPlan Plan(
        IEnumerable<ulong> selectedUnitIds,
        IEnumerable<BoardingCarrierSlot> candidateCarriers,
        BatchBoardingSettings settings,
        Func<ulong, ulong, bool> canBoard)
    {
        ArgumentNullException.ThrowIfNull(selectedUnitIds);
        ArgumentNullException.ThrowIfNull(candidateCarriers);
        ArgumentNullException.ThrowIfNull(canBoard);
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Validate(out string? error))
        {
            throw new ArgumentException(error, nameof(settings));
        }
        if (!settings.Enabled)
        {
            var disabledUnits = selectedUnitIds.ToArray();
            Array.Sort(disabledUnits);
            for (int i = 1; i < disabledUnits.Length; i++)
            {
                if (disabledUnits[i] == disabledUnits[i - 1])
                {
                    throw new ArgumentException("duplicate selected unit id", nameof(selectedUnitIds));
                }
            }
            return new BoardingPlan(Array.Empty<BoardingAssignment>(), disabledUnits);
        }
        return Plan(selectedUnitIds, candidateCarriers, settings.AllocationMode, canBoard);
    }
}
