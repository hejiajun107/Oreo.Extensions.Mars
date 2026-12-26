using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;
using CoreRect = Oreo.Extensions.Mars.UI.Core.UiPixelRect;
using CoreCircle = Oreo.Extensions.Mars.UI.Core.UiPixelCircle;

namespace Oreo.Extensions.Mars.UI.Features;

/// <summary>
/// Mars 批量上车真实组件的首个可运行切片。
/// C1 严格读取 [Oreo.Extensions.Mars.UI.BatchBoarding]；C6 观察通用左键手势：已有本地选中单位时按住超过阈值并拖出死区，
/// 冻结阈值时的单位快照并显示本地圆形预览；释放后以 C9 LocalScreenPick 的只读屏幕快照（真实投影的屏幕坐标）按圆几何筛选候选载具，
/// 再读取 C7 的真实货舱容量/类别/CanEnterTransport，交给 Mars 确定性 Planner；通过 C8 EnterTarget 提交权威玩家命令并轮询终态，
/// 同时恢复原选中单位。短按/普通点击不消费、不改命令。
/// 当前边界：没有光标“进入载具”意图 API，因此触发是通用长按拖圆而不是仅限悬停载具；老宿主/快照不可用时退回原版选中快照。
/// </summary>
[OreoExtension(Id = UiModule.BatchBoardingComponentId, Version = UiModule.BatchBoardingComponentVersion, Schema = UiModule.BatchBoardingComponentSchema)]
[OreoHookBinding(OreoAbi.HookFrameEnd, OreoAbi.HookScenarioStart, OreoAbi.HookScenarioEnd)]
[OreoGlobal(OreoAbi.HookFrameEnd)]
public partial class BatchBoardingComponent : OreoExtensionBase
{
    public const string Marker = "[MARS-BOARD]";

    private sealed class PendingBoarding
    {
        public BoardingCommitIntent Intent = null!;
        public long UpFrame;
        public ulong BaselineRevision;
    }

    private sealed class PendingReadback
    {
        public uint Sequence;
        public ulong ActorId;
        public ulong CarrierId;
        public long StartFrame;
        public string LastState = "";
    }

    private readonly MarsFeatureConfigCache<BatchBoardingSettings> _cache = new(UiSettingsLoader.LoadBatchBoarding);
    private ExtensionContext? _context;
    private MarsFeatureIniSource? _source;
    private BatchBoardingSettings? _settings;
    private BatchBoardingSession? _session;
    private PendingBoarding? _pending;
    private bool _registered;
    private bool _subscribed;
    private ulong _token;
    private long _loadedGeneration = -1;
    private long _failedGeneration = -1;
    private string? _lastErrorSignature;
    private long _lastEvtEnvMs;
    private ulong _lastEvtMicros;
    private bool _hasEventClock;
    private ulong _frameRevision;
    private ulong _frameEpoch;
    private bool _frameActive;
    private string _lastPreviewSignature = "";
    private int _outcomeCount;
    private int _observedEventCount;
    private bool _captureAttempted;
    private bool _captureSucceeded;
    private readonly Dictionary<uint, BoardingAssignment> _submitted = new();
    private readonly List<PendingReadback> _readbacks = new();

    private static string F(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string U(ulong value) => value.ToString(CultureInfo.InvariantCulture);
    private static string B(bool value) => value ? "true" : "false";
    private static string Clean(string text) => text.Replace('\r', ' ').Replace('\n', ' ').Replace('"', '\'');

    private void Emit(string text)
    {
        try { _context?.Log(Marker + " " + text); } catch { }
    }

    private void EmitErrorOnce(string signature, string text)
    {
        if (string.Equals(_lastErrorSignature, signature, StringComparison.Ordinal)) return;
        _lastErrorSignature = signature;
        Emit(text);
    }

    public override void OnRegister(ExtensionContext context)
    {
        _context = context;
        _source = new MarsFeatureIniSource(context);
        _registered = true;
        bool gesturesAvailable;
        try { gesturesAvailable = context.LocalGestures.IsAvailable; } catch { gesturesAvailable = false; }
        if (gesturesAvailable)
        {
            try
            {
                OreoStatus status = context.LocalGestures.Subscribe();
                _subscribed = context.LocalGestures.IsSubscribed;
                _token = context.LocalGestures.Token;
                Emit("register component=" + UiModule.BatchBoardingComponentId + " version=" + UiModule.BatchBoardingComponentVersion +
                    " schema=" + F(UiModule.BatchBoardingComponentSchema) + " gesturesAvailable=true subscribe=" + status +
                    " subscribed=" + B(_subscribed) + " token=" + U(_token) +
                    " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.BatchBoardingSection));
            }
            catch (Exception ex)
            {
                Emit("register component=" + UiModule.BatchBoardingComponentId + " gesturesAvailable=true subscribed=false error=" + Clean(ex.GetType().Name + ":" + ex.Message));
            }
        }
        else
        {
            Emit("register component=" + UiModule.BatchBoardingComponentId + " version=" + UiModule.BatchBoardingComponentVersion +
                " schema=" + F(UiModule.BatchBoardingComponentSchema) + " gesturesAvailable=false subscribed=false");
        }
    }

    public override void OnScenarioStart() => ResetRuntime("scenario-start");

    public override void OnScenarioEnd() => ResetRuntime("scenario-end");

    public override void OnDestroy()
    {
        ResetRuntime("destroy");
        var ctx = _context;
        if (ctx != null && _subscribed)
        {
            try { ctx.LocalGestures.Unsubscribe(); } catch { }
        }
        _subscribed = false;
        _token = 0;
        _registered = false;
        _context = null;
        _source = null;
    }

    private void ResetRuntime(string reason)
    {
        var ctx = _context;
        bool had = _session != null || _pending != null;
        if (_session != null)
        {
            try { _session.Cancel(); } catch { }
        }
        _session = null;
        _pending = null;
        _submitted.Clear();
        _readbacks.Clear();
        _hasEventClock = false;
        _lastPreviewSignature = "";
        if (ctx != null) MarsBoardingPreviewShare.Set(ctx, null);
        if (had) Emit("kind=reset reason=" + reason);
    }

    public override void OnFrame(long frame)
    {
        var ctx = _context;
        var source = _source;
        if (ctx == null || source == null || !_registered) return;
        try
        {
            Tick(ctx, source, frame);
        }
        catch (Exception ex)
        {
            EmitErrorOnce(ex.GetType().Name + ":" + ex.Message,
                "kind=error op=Frame frame=" + F(frame) + " detail=" + Clean(ex.GetType().Name + ": " + ex.Message));
            MarsBoardingPreviewShare.Set(ctx, null);
        }
    }

    private void Tick(ExtensionContext ctx, MarsFeatureIniSource source, long frame)
    {
        OreoFeatureConfigSnapshot epoch = OreoFeatureConfigEpoch.Current;
        BatchBoardingSettings settings;
        try
        {
            settings = _cache.Get(source);
            _failedGeneration = -1;
        }
        catch (MarsConfigException ex)
        {
            if (_failedGeneration != epoch.Generation)
            {
                _failedGeneration = epoch.Generation;
                Emit("kind=config-error frame=" + F(frame) + " gen=" + F(epoch.Generation) + " section=" + Clean(ex.Section) +
                    " key=" + Clean(ex.Key) + " raw=" + Clean(ex.RawValue is null ? "<absent>" : "'" + ex.RawValue + "'") +
                    " reason=" + Clean(ex.Reason));
            }
            if (_session != null || _pending != null)
            {
                ResetRuntime("config-error");
            }
            MarsBoardingPreviewShare.Set(ctx, null);
            try { ctx.LocalGestures.TryPoll(out _); } catch { }
            return;
        }

        long loadedGeneration = _cache.Snapshot.Generation;
        if (loadedGeneration != _loadedGeneration)
        {
            bool reload = _loadedGeneration != -1;
            _loadedGeneration = loadedGeneration;
            _settings = settings;
            if (reload) ResetRuntime("config-reload");
            _session = settings.Enabled ? new BatchBoardingSession(settings) : null;
            _hasEventClock = false;
            Emit("kind=config frame=" + F(frame) + " gen=" + F(loadedGeneration) + " change=" + epoch.ChangeKind +
                " enabled=" + B(settings.Enabled) + " longPressMs=" + F(settings.LongPressMilliseconds) +
                " deadzone=" + F(settings.DragDeadzonePixels) + " allocation=" + settings.AllocationMode +
                " ownOnly=" + B(settings.OwnCarriersOnly) + " ground=" + B(settings.IncludeGroundCarriers) +
                " air=" + B(settings.IncludeAirCarriers) + " naval=" + B(settings.IncludeNavalCarriers) +
                " building=" + B(settings.IncludeBuildingCarriers) + " preview=" + B(settings.ShowRangePreview) +
                " fill=" + Rgba(settings.PreviewFillColor) + " border=" + Rgba(settings.PreviewBorderColor) +
                " cancelRight=" + B(settings.CancelOnRightClick) + " reload=" + B(reload) +
                " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.BatchBoardingSection));
        }
        if (!settings.Enabled || _session == null)
        {
            ctx.LocalGestures.TryPoll(out _);
            MarsBoardingPreviewShare.Set(ctx, null);
            return;
        }

        ExtensionPlayerCommands commands = ctx.PlayerCommands;
        PollOutcomes(ctx, commands, ref frame);
        PollReadbacks(ctx, frame);

        ulong[] selectedIds = ReadSelectedIds(ctx, out _frameRevision, out _frameEpoch, out _frameActive);

        if (_pending != null)
        {
            TryResolvePending(ctx, settings, commands, frame);
        }

        ExtensionLocalGestures gestures = ctx.LocalGestures;
        if (!_subscribed || !gestures.IsSubscribed) return;
        if (!gestures.TryPoll(out GestureEvent[] events))
        {
            EmitErrorOnce("poll:" + gestures.LastStatus, "kind=error op=poll-gestures frame=" + F(frame) + " status=" + gestures.LastStatus);
            return;
        }

        long envNow = Environment.TickCount64;
        CoreCircle? preview = MarsBoardingPreviewShare.Get(ctx)?.Circle;
        if (events.Length > 0)
        {
            Emit("kind=events frame=" + F(frame) + " polled=" + F(events.Length) + " total=" + F(_observedEventCount + events.Length) +
                " selected=" + F(selectedIds.Length) + " phaseBefore=" + _session.Phase + " captured=" + B(gestures.IsCaptured) + " subToken=" + U(gestures.Token));
        }
        for (int i = 0; i < events.Length; i++)
        {
            GestureEvent evt = events[i];
            _observedEventCount++;
            Emit("kind=gesture frame=" + F(frame) + " n=" + F(_observedEventCount) + " eventKind=" + evt.Kind + " button=" + evt.Button +
                " x=" + F(evt.X) + " y=" + F(evt.Y) + " eventFrame=" + U(evt.Frame) + " us=" + U(evt.TimestampMicros) +
                " pointer=" + F(evt.PointerId) + " token=" + U(evt.Token));
            uint nowMs = unchecked((uint)(evt.TimestampMicros / 1000UL));
            _lastEvtMicros = evt.TimestampMicros;
            _lastEvtEnvMs = envNow;
            _hasEventClock = true;
            switch (evt.Kind)
            {
                case GestureEventKind.Down when evt.Button == GestureButton.Left:
                    if (_session.Phase == BoardingGesturePhase.Idle && selectedIds.Length > 0)
                    {
                        _captureAttempted = false;
                        _captureSucceeded = false;
                        BoardingSessionUpdate down = _session.PointerDown(evt.X, evt.Y, nowMs, selectedIds);
                        preview = down.PreviewCircle;
                    }
                    break;
                case GestureEventKind.Down when evt.Button == GestureButton.Right:
                    if (_session.Phase != BoardingGesturePhase.Idle)
                    {
                        BoardingSessionUpdate right = _session.RightButtonDown();
                        if (right.Outcome == BoardingGestureOutcome.Cancel)
                        {
                            preview = null;
                        if (gestures.IsCaptured) gestures.Release();
                        Emit("kind=cancel reason=right-click frame=" + F(frame));
                        }
                        else preview = MarsBoardingPreviewShare.Get(ctx)?.Circle;
                    }
                    break;
                case GestureEventKind.Move when evt.Button == GestureButton.Left:
                    if (_session.Phase != BoardingGesturePhase.Idle)
                    {
                        BoardingSessionUpdate move = _session.PointerMove(evt.X, evt.Y, nowMs, selectedIds);
                        preview = move.PreviewCircle;
                        EmitTransition(frame, "move", move, ref preview);
                    }
                    break;
                case GestureEventKind.Up when evt.Button == GestureButton.Left:
                    if (_session.Phase != BoardingGesturePhase.Idle)
                    {
                        BoardingSessionUpdate up = _session.PointerUp(evt.X, evt.Y, nowMs, selectedIds);
                        preview = null;
                        EmitTransition(frame, "up", up, ref preview);
                        if (up.Outcome == BoardingGestureOutcome.Commit && up.CommitIntent != null)
                        {
                            _pending = new PendingBoarding { Intent = up.CommitIntent, UpFrame = frame, BaselineRevision = _frameRevision };
                            Emit("kind=commit-intent frame=" + F(frame) + " circle=" + Circle(up.CommitIntent.ScreenCircle) +
                                " frozen=" + Ids(up.CommitIntent.FrozenUnitHandles) + " baselineRevision=" + U(_frameRevision));
                        }
                    }
                    break;
                case GestureEventKind.Cancel:
                    if (_session.Phase != BoardingGesturePhase.Idle)
                    {
                        BoardingSessionUpdate cancel = _session.Cancel();
                        preview = null;
                        _captureAttempted = false;
                        _captureSucceeded = false;
                        if (gestures.IsCaptured) gestures.Release();
                        Emit("kind=cancel reason=gesture-cancel frame=" + F(frame) + " gestureFrame=" + U(evt.Frame));
                    }
                    break;
            }
        }

        if (_session.Phase != BoardingGesturePhase.Idle && _hasEventClock)
        {
            long elapsedMs = envNow - _lastEvtEnvMs;
            if (elapsedMs > 0)
            {
                ulong projected = _lastEvtMicros / 1000UL + (ulong)elapsedMs;
                BoardingSessionUpdate advanced = _session.Advance(unchecked((uint)projected), selectedIds);
                if (advanced.PreviewCircle.HasValue) preview = advanced.PreviewCircle;
                EmitTransition(frame, "advance", advanced, ref preview);
            }
        }

        if (_session.Phase == BoardingGesturePhase.Ready || _session.Phase == BoardingGesturePhase.Dragging)
        {
            if (!_captureAttempted && !gestures.IsCaptured)
            {
                _captureAttempted = true;
                GestureCapture capture = gestures.TryCapture();
                _captureSucceeded = capture.Captured;
                Emit("kind=capture frame=" + F(frame) + " phase=" + _session.Phase + " status=" + capture.Status +
                    " captured=" + B(capture.Captured) + " button=" + capture.Button + " token=" + U(capture.Token) +
                    " pointer=" + F(capture.PointerId));
            }
        }

        MarsBoardingPreviewShare.Set(ctx, preview is CoreCircle circle ? new BoardingPreviewVisual(circle, settings.PreviewFillColor, settings.PreviewBorderColor) : null);
        string signature = preview is CoreCircle p ? Circle(p) : "-";
        if (!string.Equals(signature, _lastPreviewSignature, StringComparison.Ordinal))
        {
            _lastPreviewSignature = signature;
            Emit("kind=preview frame=" + F(frame) + " circle=" + signature + " fill=" + Rgba(settings.PreviewFillColor) + " border=" + Rgba(settings.PreviewBorderColor));
        }
    }

    private void EmitTransition(long frame, string label, BoardingSessionUpdate update, ref CoreCircle? preview)
    {
        preview = update.PreviewCircle;
        if (update.Phase == BoardingGesturePhase.Ready || update.Phase == BoardingGesturePhase.Dragging)
        {
            EmitErrorOnce("phase:" + update.Phase + ":" + update.Outcome,
                "kind=phase frame=" + F(frame) + " event=" + label + " phase=" + update.Phase + " outcome=" + update.Outcome +
                " preview=" + (update.PreviewCircle.HasValue ? Circle(update.PreviewCircle.Value) : "-") + " frozen=" + Ids(_session?.FrozenUnitHandles ?? Array.Empty<ulong>()));
        }
        else if (update.Outcome == BoardingGestureOutcome.Cancel)
        {
            Emit("kind=phase frame=" + F(frame) + " event=" + label + " phase=Idle outcome=Cancel");
        }
    }

    private void PollOutcomes(ExtensionContext ctx, ExtensionPlayerCommands commands, ref long frame)
    {
        bool available;
        try { available = commands.IsAvailable; } catch { available = false; }
        if (!available) return;
        if (!commands.TryPoll(out PlayerCommandOutcome[] outcomes))
        {
            EmitErrorOnce("poll-commands:" + commands.LastStatus, "kind=error op=poll-commands frame=" + F(frame) + " status=" + commands.LastStatus);
            return;
        }
        foreach (PlayerCommandOutcome outcome in outcomes)
        {
            _outcomeCount++;
            Emit("kind=outcome frame=" + F(frame) + " n=" + F(_outcomeCount) + " sequence=" + F(outcome.Sequence) +
                " kindValue=" + outcome.Kind + " action=" + outcome.ActionId + " status=" + outcome.Status +
                " refusal=" + outcome.Refusal + " executed=" + B(outcome.Executed) + " commandFrame=" + F(outcome.Frame));
            if (_submitted.TryGetValue(outcome.Sequence, out BoardingAssignment assignment))
            {
                _submitted.Remove(outcome.Sequence);
                if (outcome.Executed && outcome.ActionId == (uint)PlayerCommandAction.EnterTarget)
                {
                    var pending = new PendingReadback { Sequence = outcome.Sequence, ActorId = assignment.UnitId, CarrierId = assignment.CarrierId, StartFrame = frame };
                    _readbacks.Add(pending);
                    ReadbackEnter(ctx, frame, pending);
                }
            }
        }
    }

    private void PollReadbacks(ExtensionContext ctx, long frame)
    {
        if (_readbacks.Count == 0) return;
        for (int i = _readbacks.Count - 1; i >= 0; i--)
        {
            PendingReadback pending = _readbacks[i];
            if (frame <= pending.StartFrame) continue;
            bool done = ReadbackEnter(ctx, frame, pending);
            // Keep the bounded observation window at 120 frames: extending it
            // on the synthetic -SPAWN path exposed a host presentation-copy
            // access panic (entity_store.rs:1369) that is a host risk, so the
            // probe stays at the previously verified window until engine
            // review clarifies it.
            if (done || frame >= pending.StartFrame + 120)
            {
                if (!done) Emit("kind=enter-readback-timeout frame=" + F(frame) + " sequence=" + F(pending.Sequence) + " actor=" + U(pending.ActorId) + " carrier=" + U(pending.CarrierId));
                _readbacks.RemoveAt(i);
            }
        }
    }

    private bool ReadbackEnter(ExtensionContext ctx, long frame, PendingReadback pending)
    {
        uint sequence = pending.Sequence;
        ulong actorId = pending.ActorId;
        ulong carrierId = pending.CarrierId;
        try
        {
            Techno actor = ctx.Techno(actorId);
            Techno carrier = ctx.Techno(carrierId);
            bool inside = actor.PassengerRoleIsInsideTransport;
            ulong? insideId = actor.PassengerRoleInsideTransportId;
            uint? cargoCount = carrier.PassengerCargoCount;
            uint? capacity = carrier.PassengerCargoCapacity;
            string progress = "";
            try { progress += " mission=" + actor.Mission; } catch { progress += " mission=?"; }
            try { progress += " actorCell=" + F(actor.Cell.X) + "," + F(actor.Cell.Y); } catch { progress += " actorCell=?"; }
            try { progress += " carrierCell=" + F(carrier.Cell.X) + "," + F(carrier.Cell.Y); } catch { progress += " carrierCell=?"; }
            try { progress += " actorXYZ=" + F(actor.X) + "," + F(actor.Y) + "," + F(actor.Z); } catch { progress += " actorXYZ=?"; }
            int roster = 0;
            string state = (inside ? "inside" : "outside") + ":" + (cargoCount.HasValue ? F(cargoCount.Value) : "null") + ":" + (insideId.HasValue ? U(insideId.Value) : "null");
            try
            {
                IReadOnlyList<Techno> passengers = carrier.GetPassengers();
                roster = passengers.Count;
                var ids = new List<string>(passengers.Count);
                foreach (Techno p in passengers) ids.Add(U(p.Subject));
                state += ":" + F(roster) + ":" + (roster == 0 ? "-" : string.Join(",", ids)) + progress;
                if (state != pending.LastState || inside || roster > 0)
                {
                    pending.LastState = state;
                    Emit("kind=enter-readback frame=" + F(frame) + " sequence=" + F(sequence) + " actor=" + U(actorId) +
                        " carrier=" + U(carrierId) + " actorInside=" + B(inside) + " insideTransportId=" + (insideId.HasValue ? U(insideId.Value) : "null") +
                        " cargoCount=" + (cargoCount.HasValue ? F(cargoCount.Value) : "null") +
                        " capacity=" + (capacity.HasValue ? F(capacity.Value) : "null") +
                        " roster=" + F(roster) + " rosterIds=" + (roster == 0 ? "-" : string.Join(",", ids)) + progress);
                }
                return inside || roster > 0;
            }
            catch (Exception ex)
            {
                string errState = state + ":error:" + ex.GetType().Name;
                if (errState != pending.LastState)
                {
                    pending.LastState = errState;
                    Emit("kind=enter-readback frame=" + F(frame) + " sequence=" + F(sequence) + " actor=" + U(actorId) +
                        " carrier=" + U(carrierId) + " actorInside=" + B(inside) + " insideTransportId=" + (insideId.HasValue ? U(insideId.Value) : "null") +
                        " cargoCount=" + (cargoCount.HasValue ? F(cargoCount.Value) : "null") +
                        " capacity=" + (capacity.HasValue ? F(capacity.Value) : "null") +
                        " rosterError=" + Clean(ex.GetType().Name + ":" + ex.Message));
                }
                return inside;
            }
        }
        catch (Exception ex)
        {
            string errState = "exception";
            if (errState != pending.LastState)
            {
                pending.LastState = errState;
                Emit("kind=enter-readback frame=" + F(frame) + " sequence=" + F(sequence) + " actor=" + U(actorId) +
                    " carrier=" + U(carrierId) + " error=" + Clean(ex.GetType().Name + ":" + ex.Message));
            }
            return false;
        }
    }

    private static ulong[] ReadSelectedIds(ExtensionContext ctx, out ulong revision, out ulong epoch, out bool active)
    {
        revision = 0;
        epoch = 0;
        active = false;
        try
        {
            ExtensionLocalSelection selection = ctx.Selection;
            if (!selection.IsAvailable || !selection.TryGetSnapshot(out LocalSelectionSnapshot snapshot)) return Array.Empty<ulong>();
            revision = snapshot.Revision;
            epoch = snapshot.Epoch;
            active = snapshot.Active;
            return snapshot.ToArray();
        }
        catch
        {
            return Array.Empty<ulong>();
        }
    }

    private void TryResolvePending(ExtensionContext ctx, BatchBoardingSettings settings, ExtensionPlayerCommands commands, long frame)
    {
        PendingBoarding pending = _pending!;
        if (frame <= pending.UpFrame) return;

        // Preferred path (C9): the engine-published, read-only local screen-pick
        // snapshot. It lists the local battlefield's drawn selection candidates
        // with their frame-pixel anchors in the same coordinate space as
        // LocalGestureEvent.X/Y. The release circle decides which carriers are
        // inside; capacity, category and CanEnterTransport checks follow below.
        bool screenPickHost = false;
        bool screenPickRead = false;
        LocalScreenPickSnapshot screen = LocalScreenPickSnapshot.Empty;
        try
        {
            ExtensionLocalScreenPick pick = ctx.LocalScreenPick;
            screenPickHost = pick.IsAvailable;
            if (screenPickHost)
            {
                screenPickRead = pick.TryGetSnapshot(out screen);
                if (!screenPickRead)
                {
                    EmitErrorOnce("screen-pick-read:" + pick.LastStatus, "kind=error op=read-screen-pick frame=" + F(frame) +
                        " status=" + pick.LastStatus);
                }
            }
        }
        catch (Exception ex)
        {
            screenPickHost = false;
            EmitErrorOnce("screen-pick:" + ex.GetType().Name + ":" + ex.Message, "kind=error op=screen-pick frame=" + F(frame) +
                " detail=" + Clean(ex.GetType().Name + ":" + ex.Message));
        }
        bool useScreenPick = screenPickHost && screenPickRead && screen.Active;

        LocalSelectionSnapshot snapshot = LocalSelectionSnapshot.Empty;
        bool selectionAvailable = false;
        try
        {
            ExtensionLocalSelection selection = ctx.Selection;
            selectionAvailable = selection.IsAvailable && selection.TryGetSnapshot(out snapshot);
        }
        catch
        {
            selectionAvailable = false;
        }

        if (!useScreenPick)
        {
            // Legacy host or inactive screen snapshot: keep the original
            // selection-snapshot fallback so older hosts stay functional.
            if (!selectionAvailable)
            {
                if (frame >= pending.UpFrame + 8) _pending = null;
                return;
            }
            bool freshEnoughLegacy = snapshot.Revision != pending.BaselineRevision && snapshot.IsCommitted;
            bool fallbackLegacy = frame >= pending.UpFrame + 2;
            bool timeoutLegacy = frame >= pending.UpFrame + 8;
            if (!(freshEnoughLegacy || fallbackLegacy || timeoutLegacy)) return;
        }
        _pending = null;

        BoardingCommitIntent intent = pending.Intent;
        UiPixelCircle releaseCircle = intent.ScreenCircle;
        var hits = new List<LocalScreenPickEntry>();
        ulong[] rangeIds;
        string resolutionSource;
        if (useScreenPick)
        {
            foreach (LocalScreenPickEntry entry in screen.Entries)
            {
                if (!releaseCircle.Contains(entry.ScreenX, entry.ScreenY)) continue;
                if (settings.OwnCarriersOnly && !entry.Owned) continue;
                hits.Add(entry);
            }
            rangeIds = hits.Select(entry => entry.Subject).ToArray();
            resolutionSource = "circle";
            string hitSummary = hits.Count == 0 ? "-" : string.Join(";", hits.Select(entry =>
                U(entry.Subject) + "@" + F(entry.ScreenX) + "," + F(entry.ScreenY) + "," + (entry.Owned ? "own" : "other")));
            Emit("kind=screen-pick frame=" + F(frame) + " active=true count=" + F(screen.Count) +
                " truncated=" + B(screen.IsTruncated) + " revision=" + U(screen.Revision) + " epoch=" + U(screen.Epoch) +
                " circle=" + Circle(releaseCircle) + " hits=" + F(hits.Count) + " entries=" + hitSummary);
        }
        else
        {
            // Unavailable/inactive C9: preserve the old candidate source.
            rangeIds = snapshot.ToArray();
            resolutionSource = "selection-fallback";
        }
        bool freshEnough = selectionAvailable && snapshot.Revision != pending.BaselineRevision && snapshot.IsCommitted;
        Emit("kind=resolve frame=" + F(frame) + " rangeIds=" + Ids(rangeIds) + " circle=" + Circle(releaseCircle) +
            " source=" + resolutionSource + " screenHost=" + B(screenPickHost) + " screenRead=" + B(screenPickRead) +
            " screenActive=" + B(screen.Active) + " screenRevision=" + U(screen.Revision) + " screenEpoch=" + U(screen.Epoch) +
            " screenCount=" + F(screen.Count) + " revision=" + U(snapshot.Revision) + " phase=" + snapshot.Phase +
            " fresh=" + B(freshEnough) + " fallback=" + B(!useScreenPick));
        var slots = new List<BoardingCarrierSlot>();
        var carrierKinds = new Dictionary<ulong, string>();
        foreach (ulong id in rangeIds)
        {
            if (!TryReadCarrier(ctx, settings, id, out BoardingCarrierSlot slot, out string kind, out string detail)) continue;
            slots.Add(slot);
            carrierKinds[slot.CarrierId] = kind;
            Emit("kind=candidate frame=" + F(frame) + " id=" + U(id) + " kind=" + kind + " free=" + F(slot.FreeCapacity) + " detail=" + Clean(detail));
        }

        World world;
        try { world = World.Global(); }
        catch (Exception ex)
        {
            Emit("kind=error op=world frame=" + F(frame) + " detail=" + Clean(ex.GetType().Name + ":" + ex.Message));
            return;
        }
        bool CanBoard(ulong unit, ulong carrier)
        {
            try { return world.CanEnterTransport(unit, carrier); }
            catch (Exception ex)
            {
                EmitErrorOnce("canenter:" + ex.GetType().Name + ":" + ex.Message, "kind=error op=CanEnterTransport frame=" + F(frame) + " detail=" + Clean(ex.GetType().Name + ":" + ex.Message));
                return false;
            }
        }

        BoardingPlan plan = BatchBoardingPlanner.Plan(pending.Intent.FrozenUnitHandles, slots, settings, CanBoard);
        Emit("kind=plan frame=" + F(frame) + " mode=" + settings.AllocationMode + " frozen=" + F(pending.Intent.FrozenUnitHandles.Count) +
            " carriers=" + F(slots.Count) + " assignments=" + F(plan.Assignments.Count) + " unassigned=" + Ids(plan.UnassignedUnits));
        if (plan.Assignments.Count == 0) return;

        bool available;
        try { available = commands.IsAvailable; } catch { available = false; }
        if (!available)
        {
            EmitErrorOnce("commands-unavailable", "kind=error op=commands frame=" + F(frame) + " available=false assignments=" + F(plan.Assignments.Count));
            return;
        }
        foreach (BoardingAssignment assignment in plan.Assignments)
        {
            PlayerCommandReceipt receipt = commands.SubmitEnterTarget(assignment.UnitId, assignment.CarrierId);
            Emit("kind=submit frame=" + F(frame) + " actor=" + U(assignment.UnitId) + " carrier=" + U(assignment.CarrierId) +
                " carrierKind=" + (carrierKinds.TryGetValue(assignment.CarrierId, out string? k) ? k : "?") +
                " accepted=" + B(receipt.Accepted) + " sequence=" + F(receipt.Sequence) +
                " status=" + receipt.Status + " detail=" + F(receipt.Detail));
            if (receipt.Accepted)
            {
                _submitted[receipt.Sequence] = assignment;
            }
        }
    }

    private bool TryReadCarrier(ExtensionContext ctx, BatchBoardingSettings settings, ulong id, out BoardingCarrierSlot slot, out string kind, out string detail)
    {
        slot = default;
        kind = "";
        detail = "";
        try
        {
            Techno tank = ctx.Techno(id);
            if (!tank.ObjectLifecycleObjectAlive || !tank.ObjectLifecycleCellMarked || tank.InLimbo) return false;
            ulong typeHash = tank.TypeNameHash;
            ObjectType type = ObjectType.FromTypeNameHash(typeHash);
            ObjectTypeObjectCategory category = type.CategoryValue;
            bool naval;
            try { naval = type.Naval; } catch { naval = false; }
            bool included;
            switch (category)
            {
                case ObjectTypeObjectCategory.Vehicle:
                    included = naval ? settings.IncludeNavalCarriers : settings.IncludeGroundCarriers;
                    kind = naval ? "naval" : "ground";
                    break;
                case ObjectTypeObjectCategory.Aircraft:
                    included = settings.IncludeAirCarriers;
                    kind = "air";
                    break;
                case ObjectTypeObjectCategory.Building:
                    included = settings.IncludeBuildingCarriers;
                    kind = "building";
                    break;
                default:
                    included = false;
                    kind = category.ToString();
                    break;
            }
            detail = "category=" + category + " naval=" + B(naval);
            if (!included) return false;
            uint? capacity = tank.PassengerCargoCapacity;
            uint? count = tank.PassengerCargoCount;
            if (!capacity.HasValue || !count.HasValue)
            {
                detail += " capacity=unknown";
                return false;
            }
            detail += " capacity=" + F(capacity.Value) + " count=" + F(count.Value);
            if (capacity.Value == 0 || count.Value >= capacity.Value) return false;
            uint free = capacity.Value - count.Value;
            slot = new BoardingCarrierSlot(id, checked((int)free));
            return true;
        }
        catch (Exception ex)
        {
            detail = "error=" + ex.GetType().Name + ":" + ex.Message;
            return false;
        }
    }

    private static string Ids(IEnumerable<ulong> ids)
    {
        string text = string.Join(",", ids);
        return text.Length == 0 ? "-" : text;
    }

    private static string Circle(CoreCircle c) => c.CenterX + "," + c.CenterY + "," + c.Radius;

    private static string Rgba(UiRgbaColor c) => c.R + "," + c.G + "," + c.B + "," + c.A;
}
