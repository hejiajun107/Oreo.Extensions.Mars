using System;

namespace Oreo.Extensions.Mars.UI.Core;

public enum BoardingGesturePhase
{
    Idle = 0,
    /// <summary>已按下、未达到长按阈值；仍属于原版短按候选路径。</summary>
    Pressing = 1,
    /// <summary>已达到长按阈值但位移未超过死区：批量模式已进入，尚无有效拖框。</summary>
    Ready = 2,
    /// <summary>已达到长按阈值且位移超过死区：正在拖框。</summary>
    Dragging = 3,
}

public enum BoardingGestureOutcome
{
    /// <summary>本事件无提交/取消语义（包括功能关闭、空闲忽略、右键不中止等）。</summary>
    None = 0,
    /// <summary>在达到长按阈值前释放：不得消费/延迟原版输入，Mars 不产生批量命令。</summary>
    Vanilla = 1,
    /// <summary>已进入批量模式但释放时位移未超死区：不提交任何命令。</summary>
    Cancel = 2,
    /// <summary>有效拖框释放：提交一次确定性分配/权威命令序列的意图。</summary>
    Commit = 3,
}

public readonly record struct BoardingGestureResult(
    BoardingGesturePhase Phase,
    BoardingGestureOutcome Outcome,
    UiPixelRect? PreviewRect);

/// <summary>
/// 批量上车的纯本地指针手势状态机：按下计时、长按阈值、位移死区、拖拽屏幕矩形、释放/取消判定。
/// 只报告意图与本地预览矩形；不读取引擎输入、不绘制、不查询载具、不提交权威命令。
/// </summary>
public sealed class BatchBoardingGesture
{
    private readonly BatchBoardingSettings _settings;
    private int _originX;
    private int _originY;
    private int _currentX;
    private int _currentY;
    private uint _pressTime;

    public BatchBoardingGesture(BatchBoardingSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.Validate(out string? error))
        {
            throw new ArgumentException(error, nameof(settings));
        }
        _settings = settings;
    }

    public BoardingGesturePhase Phase { get; private set; } = BoardingGesturePhase.Idle;

    public bool Enabled => _settings.Enabled;

    /// <summary>
    /// 当前按下点到指针位置的归一化屏幕矩形（按下/按住/拖动期间可用）。
    /// 与 PreviewRect 不同：不受 ShowRangePreview 开关影响，供提交时交给范围候选查询；不负责绘制。
    /// </summary>
    public UiPixelRect? DragRect => Phase == BoardingGesturePhase.Idle ? null : CurrentPreview();

    public BoardingGestureResult PointerDown(int x, int y, uint nowMilliseconds)
    {
        if (!_settings.Enabled || Phase != BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        _originX = x;
        _originY = y;
        _currentX = x;
        _currentY = y;
        _pressTime = nowMilliseconds;
        Phase = BoardingGesturePhase.Pressing;
        return Snapshot(BoardingGestureOutcome.None);
    }

    public BoardingGestureResult PointerMove(int x, int y, uint nowMilliseconds)
    {
        if (!_settings.Enabled || Phase == BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        _currentX = x;
        _currentY = y;
        UpdatePhase(nowMilliseconds);
        return Snapshot(BoardingGestureOutcome.None);
    }

    /// <summary>无指针移动时也让按住计时推进（例如每帧调用；WASD/菜单/暂停失活时用 Cancel）。</summary>
    public BoardingGestureResult Advance(uint nowMilliseconds)
    {
        if (!_settings.Enabled || Phase == BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        UpdatePhase(nowMilliseconds);
        return Snapshot(BoardingGestureOutcome.None);
    }

    public BoardingGestureResult PointerUp(int x, int y, uint nowMilliseconds)
    {
        if (!_settings.Enabled || Phase == BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        _currentX = x;
        _currentY = y;
        UpdatePhase(nowMilliseconds);

        BoardingGestureOutcome outcome;
        if (Phase == BoardingGesturePhase.Dragging)
        {
            outcome = BoardingGestureOutcome.Commit;
        }
        else if (Phase == BoardingGesturePhase.Pressing)
        {
            outcome = BoardingGestureOutcome.Vanilla;
        }
        else
        {
            // Ready：长按已发生但位移没超过死区，不提交也不当作短按。
            outcome = BoardingGestureOutcome.Cancel;
        }
        ResetState();
        return new BoardingGestureResult(BoardingGesturePhase.Idle, outcome, null);
    }

    /// <summary>
    /// 右键按下：CancelOnRightClick=true 时中止并返回 Cancel；false 时本模式保持且本事件不提交也不取消。
    /// 之后仍可由左键释放按正常判定提交/取消。
    /// </summary>
    public BoardingGestureResult RightButtonDown()
    {
        if (!_settings.Enabled || Phase == BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        if (!_settings.CancelOnRightClick)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        ResetState();
        return new BoardingGestureResult(BoardingGesturePhase.Idle, BoardingGestureOutcome.Cancel, null);
    }

    /// <summary>菜单/暂停/窗口失焦/指针离开战场等外部失活：无条件中止，零命令。</summary>
    public BoardingGestureResult Cancel()
    {
        if (Phase == BoardingGesturePhase.Idle)
        {
            return Snapshot(BoardingGestureOutcome.None);
        }
        ResetState();
        return new BoardingGestureResult(BoardingGesturePhase.Idle, BoardingGestureOutcome.Cancel, null);
    }

    private void ResetState()
    {
        Phase = BoardingGesturePhase.Idle;
        _originX = 0;
        _originY = 0;
        _currentX = 0;
        _currentY = 0;
        _pressTime = 0;
    }

    private long DeltaX => (long)_currentX - _originX;

    private long DeltaY => (long)_currentY - _originY;

    private bool ExceedsDeadzone()
    {
        long dx = DeltaX;
        long dy = DeltaY;
        long deadzone = _settings.DragDeadzonePixels;
        return dx * dx + dy * dy > deadzone * deadzone;
    }

    private void UpdatePhase(uint nowMilliseconds)
    {
        uint held = unchecked(nowMilliseconds - _pressTime);
        if (held < (uint)_settings.LongPressMilliseconds)
        {
            Phase = BoardingGesturePhase.Pressing;
            return;
        }
        // 到达长按阈值后，位移是否超过死区决定 Ready/Dragging；拖回死区内会退出 Dragging 预览。
        Phase = ExceedsDeadzone() ? BoardingGesturePhase.Dragging : BoardingGesturePhase.Ready;
    }

    private UiPixelRect CurrentPreview()
    {
        long dx = DeltaX;
        long dy = DeltaY;
        int x = (int)Math.Min((long)_originX, (long)_currentX);
        int y = (int)Math.Min((long)_originY, (long)_currentY);
        int width = (int)Math.Abs(dx);
        int height = (int)Math.Abs(dy);
        return new UiPixelRect(x, y, width, height);
    }

    private BoardingGestureResult Snapshot(BoardingGestureOutcome outcome)
    {
        UiPixelRect? preview = Phase == BoardingGesturePhase.Dragging && _settings.ShowRangePreview
            ? CurrentPreview()
            : null;
        return new BoardingGestureResult(Phase, outcome, preview);
    }
}
