using System;
using System.Collections.Generic;
using System.Linq;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// 一次有效批量拖圆释放的意图数据：屏幕圆形范围（圆心=长按落点，半径=指针距离）+ 手势进入批量模式时冻结的己方单位稳定句柄（升序、只读快照）。
/// 不包含候选载具或最终分配；适配层据范围查询真实载具/容量/可接纳性后调用 BatchBoardingPlanner，再经权威复制通道提交。
/// </summary>
public sealed record BoardingCommitIntent(UiPixelCircle ScreenCircle, IReadOnlyList<ulong> FrozenUnitHandles);

public readonly record struct BoardingSessionUpdate(
    BoardingGesturePhase Phase,
    BoardingGestureOutcome Outcome,
    UiPixelCircle? PreviewCircle,
    BoardingCommitIntent? CommitIntent);

/// <summary>
/// 批量上车的纯本地会话：包装 BatchBoardingGesture，在首次达到长按阈值进入批量模式时冻结调用方提供的
/// 己方可选单位句柄快照；有效拖框释放时产出 BoardingCommitIntent（最终拖动范围 + 冻结句柄），
/// 短按/取消不产出意图并清空冻结快照。不读取引擎输入/选中、不查询载具、不分配、不提交命令。
/// </summary>
public sealed class BatchBoardingSession
{
    private readonly BatchBoardingGesture _gesture;
    private ulong[] _latestSelection = Array.Empty<ulong>();
    private IReadOnlyList<ulong> _frozen = Array.Empty<ulong>();
    private bool _frozenCaptured;

    public BatchBoardingSession(BatchBoardingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        _gesture = new BatchBoardingGesture(settings);
    }

    public BoardingGesturePhase Phase => _gesture.Phase;

    public bool Frozen => _frozenCaptured;

    /// <summary>批量模式中冻结的稳定句柄升序快照；未刚进入批量模式或已结束后为空。</summary>
    public IReadOnlyList<ulong> FrozenUnitHandles => _frozen;

    public BoardingSessionUpdate PointerDown(int x, int y, uint nowMilliseconds, IEnumerable<ulong> selectedOwnMobileUnits)
    {
        var latest = Normalize(selectedOwnMobileUnits);
        if (_gesture.Phase == BoardingGesturePhase.Idle)
        {
            _latestSelection = latest;
            _frozen = Array.Empty<ulong>();
            _frozenCaptured = false;
        }
        var r = _gesture.PointerDown(x, y, nowMilliseconds);
        CaptureIfNeeded();
        return Map(r);
    }

    public BoardingSessionUpdate PointerMove(int x, int y, uint nowMilliseconds, IEnumerable<ulong> selectedOwnMobileUnits)
    {
        var latest = Normalize(selectedOwnMobileUnits);
        if (_gesture.Phase == BoardingGesturePhase.Idle)
        {
            return new BoardingSessionUpdate(BoardingGesturePhase.Idle, BoardingGestureOutcome.None, null, null);
        }
        if (!_frozenCaptured)
        {
            _latestSelection = latest;
        }
        var r = _gesture.PointerMove(x, y, nowMilliseconds);
        CaptureIfNeeded();
        return Map(r);
    }

    public BoardingSessionUpdate Advance(uint nowMilliseconds, IEnumerable<ulong> selectedOwnMobileUnits)
    {
        var latest = Normalize(selectedOwnMobileUnits);
        if (_gesture.Phase == BoardingGesturePhase.Idle)
        {
            return new BoardingSessionUpdate(BoardingGesturePhase.Idle, BoardingGestureOutcome.None, null, null);
        }
        if (!_frozenCaptured)
        {
            _latestSelection = latest;
        }
        var r = _gesture.Advance(nowMilliseconds);
        CaptureIfNeeded();
        return Map(r);
    }

    public BoardingSessionUpdate PointerUp(int x, int y, uint nowMilliseconds, IEnumerable<ulong> selectedOwnMobileUnits)
    {
        var latest = Normalize(selectedOwnMobileUnits);
        if (_gesture.Phase == BoardingGesturePhase.Idle)
        {
            _frozen = Array.Empty<ulong>();
            _frozenCaptured = false;
            return new BoardingSessionUpdate(BoardingGesturePhase.Idle, BoardingGestureOutcome.None, null, null);
        }
        if (!_frozenCaptured)
        {
            _latestSelection = latest;
        }

        // 先推进到最终指针坐标/相位，记录提交瞬间的范围圆，再让手势状态机复位并给出结果。
        _gesture.PointerMove(x, y, nowMilliseconds);
        CaptureIfNeeded();
        var finalPhase = _gesture.Phase;
        UiPixelCircle? finalCircle = finalPhase == BoardingGesturePhase.Dragging ? _gesture.DragCircle : null;
        var r = _gesture.PointerUp(x, y, nowMilliseconds);

        BoardingCommitIntent? intent = null;
        if (r.Outcome == BoardingGestureOutcome.Commit && finalCircle.HasValue)
        {
            intent = new BoardingCommitIntent(finalCircle.Value, _frozen);
        }
        _frozen = Array.Empty<ulong>();
        _frozenCaptured = false;
        _latestSelection = Array.Empty<ulong>();
        return new BoardingSessionUpdate(r.Phase, r.Outcome, r.PreviewCircle, intent);
    }

    public BoardingSessionUpdate RightButtonDown()
    {
        var r = _gesture.RightButtonDown();
        if (r.Phase == BoardingGesturePhase.Idle)
        {
            ClearLocalSession();
        }
        return Map(r);
    }

    /// <summary>菜单/暂停/失焦等外部中止：手势与冻结快照一并清除。</summary>
    public BoardingSessionUpdate Cancel()
    {
        var r = _gesture.Cancel();
        if (r.Phase == BoardingGesturePhase.Idle)
        {
            ClearLocalSession();
        }
        return Map(r);
    }

    private void CaptureIfNeeded()
    {
        if (_frozenCaptured)
        {
            return;
        }
        if (_gesture.Phase == BoardingGesturePhase.Ready || _gesture.Phase == BoardingGesturePhase.Dragging)
        {
            _frozen = Array.AsReadOnly(_latestSelection);
            _frozenCaptured = true;
        }
    }

    private void ClearLocalSession()
    {
        _frozen = Array.Empty<ulong>();
        _frozenCaptured = false;
        _latestSelection = Array.Empty<ulong>();
    }

    private BoardingSessionUpdate Map(BoardingGestureResult r)
        => new(r.Phase, r.Outcome, r.PreviewCircle, null);

    private static ulong[] Normalize(IEnumerable<ulong> selectedHandles)
    {
        ArgumentNullException.ThrowIfNull(selectedHandles);
        var array = selectedHandles.ToArray();
        Array.Sort(array);
        for (int i = 1; i < array.Length; i++)
        {
            if (array[i] == array[i - 1])
            {
                throw new ArgumentException("duplicate selected unit handle", nameof(selectedHandles));
            }
        }
        return array;
    }
}
