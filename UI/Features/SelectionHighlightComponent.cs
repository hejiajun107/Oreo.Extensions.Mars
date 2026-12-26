using System;
using System.Collections.Generic;
using System.Globalization;
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;

namespace Oreo.Extensions.Mars.UI.Features;

/// <summary>
/// Mars UI 模块的真实 SelectionHighlight 功能组件（仅使用公开的
/// <c>Oreo.Extensions</c> SDK 表面与 Mars 自己的纯规则/配置）。
/// <para>
/// 一次性接线：在场景/规则就绪后的 <c>HookFrameEnd</c> 里通过
/// <see cref="MarsFeatureIniSource"/> + <see cref="MarsFeatureConfigCache{T}"/> 读取并严格校验
/// <c>[Oreo.Extensions.Mars.UI.SelectionHighlight]</c>（逻辑节 <c>[Mars.UI.SelectionHighlight]</c>）；
/// 配置失败只记录一次并禁用。每帧以 <see cref="ExtensionLocalSelection.TryGetSnapshot"/> 读取本地选中
/// 快照（有序 StableIds/revision/epoch/Active），按类别开关与可用性（alive/on-map/not-limbo）筛选后交给
/// <see cref="SelectionHighlightTracker"/> 推进脉冲；用生成的全表面只读成员读取隐形/力场护盾/铁幕/护盾状态，
/// 按 <see cref="SelectionHighlightCore.IsSuppressed"/> 决定是否叠加；最后把本帧需要的额外亮度写成
/// <see cref="LocalPresentationContribution"/> 集合一次性提交给 <see cref="LocalPresentation"/>（C5），
/// 并用 <see cref="ExtensionLocalPresentation.TryGetState"/> 回读 generation/epoch/条目。
/// </para>
/// <para>
/// 纯本地呈现：不写模拟、存档、哈希或网络；不读私有内存；只使用公开只读对象状态与 C5 本地面孔。
/// 参考实现的逐次绘制钩子在当前 C5 中由“额外亮度千分位”代替：脉冲额外量按
/// <see cref="SelectionHighlightContract.ReferenceDaylightIntensity"/> 的参考日光标度计算（见说明书）。
/// 建筑附带动画没有独立贡献目标：引擎现有建筑动画照明会从建筑本体本地面孔继承该额外亮度，
/// 组件不另建动画计时器；该已知边界写在说明书中。
/// </para>
/// 每个有效变化只记录一条稳定的 <c>[SEL-HL]</c> trace。
/// </summary>
[OreoExtension(
    Id = UiModule.SelectionHighlightComponentId,
    Version = UiModule.SelectionHighlightComponentVersion,
    Schema = UiModule.SelectionHighlightComponentSchema)]
[OreoHookBinding(OreoAbi.HookFrameEnd, OreoAbi.HookScenarioStart, OreoAbi.HookScenarioEnd)]
[OreoGlobal(OreoAbi.HookFrameEnd)]
public partial class SelectionHighlightComponent : OreoExtensionBase
{
    public const string Marker = "[SEL-HL]";

    private readonly MarsFeatureConfigCache<SelectionHighlightSettings> _cache =
        new(UiSettingsLoader.LoadSelectionHighlight);
    private readonly Dictionary<ulong, string> _subjectSignatures = new();
    private readonly List<LocalPresentationContribution> _desired = new();
    private readonly List<LocalPresentationContribution> _applied = new();

    private ExtensionContext? _context;
    private MarsFeatureIniSource? _source;
    private SelectionHighlightTracker? _tracker;
    private bool _registered;
    private long _loadedGeneration = -1;
    private long _failedGeneration = -1;
    private string _stateReason = "init";
    private ulong _selectionEpoch = ulong.MaxValue;
    private ulong _lastRevision = ulong.MaxValue;
    private bool _hadPulse;
    private string? _lastErrorSignature;

    private struct SubjectFacts
    {
        public SelectionHighlightSubjectKind Kind;
        public ulong TypeHash;
        public string Category;
        public bool Alive;
        public bool InPlayfield;
        public bool InLimbo;
        public bool CellMarked;
        public bool Dying;
        public bool ObjectAlive;
        public int? CloakState;
        public bool? FullyCloaked;
        public bool CloakedPrimary;
        public InvulnKind? InvulnKindValue;
        public int? InvulnRemaining;
        public bool InvulnActive;
        public bool? ShieldActive;
        public bool CloakedOrTransition;
        public bool ForceShieldOrShield;
        public bool IronCurtain;
        public string? Error;
        public bool Usable;
        public bool Suppressed;
        public bool KindEnabled;
        public bool Tracked;
    }

    public override void OnRegister(ExtensionContext context)
    {
        _context = context;
        _source = new MarsFeatureIniSource(context);
        _registered = true;
        bool selectionAvailable;
        bool presentationAvailable;
        try { selectionAvailable = context.Selection.IsAvailable; } catch { selectionAvailable = false; }
        try { presentationAvailable = context.LocalPresentation.IsAvailable; } catch { presentationAvailable = false; }
        Emit("register component=" + UiModule.SelectionHighlightComponentId +
            " version=" + UiModule.SelectionHighlightComponentVersion +
            " schema=" + F(UiModule.SelectionHighlightComponentSchema) +
            " hook=frameend selectionAvailable=" + B(selectionAvailable) +
            " presentationAvailable=" + B(presentationAvailable) +
            " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.SelectionHighlightSection));
    }

    public override void OnScenarioStart()
    {
        var ctx = _context;
        if (ctx == null) return;
        bool had = ResetPulse(ctx, "scenario-start", 0, logClear: true);
        Emit("kind=reset reason=scenario-start hadState=" + B(had));
    }

    public override void OnScenarioEnd()
    {
        var ctx = _context;
        if (ctx == null) return;
        bool had = ResetPulse(ctx, "scenario-end", 0, logClear: true);
        Emit("kind=reset reason=scenario-end hadState=" + B(had));
    }

    public override void OnDestroy()
    {
        var ctx = _context;
        if (ctx != null)
        {
            bool had = ResetPulse(ctx, "destroy", 0, logClear: true);
            Emit("kind=reset reason=destroy hadState=" + B(had));
        }
        _registered = false;
        _context = null;
        _source = null;
        _tracker = null;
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
            string signature = ex.GetType().Name + ":" + ex.Message;
            if (_lastErrorSignature != signature)
            {
                _lastErrorSignature = signature;
                Emit("kind=error op=Frame frame=" + F(frame) + " detail=" + Clean(signature));
            }
        }
    }

    private void Tick(ExtensionContext ctx, MarsFeatureIniSource source, long frame)
    {
        OreoFeatureConfigSnapshot epoch = OreoFeatureConfigEpoch.Current;
        SelectionHighlightSettings settings;
        try
        {
            settings = _cache.Get(source);
            _failedGeneration = -1;
        }
        catch (MarsConfigException ex)
        {
            // 严格配置失败：记录一次（每个失败代际一次）并禁用整个功能，不回退/半初始化。
            if (_failedGeneration != epoch.Generation)
            {
                _failedGeneration = epoch.Generation;
                Emit("kind=config-error frame=" + F(frame) + " gen=" + F(epoch.Generation) +
                    " section=" + Clean(ex.Section) + " key=" + Clean(ex.Key) +
                    " raw=" + Clean(ex.RawValue is null ? "<absent>" : "'" + ex.RawValue + "'") +
                    " reason=" + Clean(ex.Reason));
            }
            Deactivate(ctx, "config-error", frame);
            return;
        }

        long loadedGeneration = _cache.Snapshot.Generation;
        if (loadedGeneration != _loadedGeneration)
        {
            bool reload = _loadedGeneration != -1;
            _loadedGeneration = loadedGeneration;
            _stateReason = "init";
            if (reload)
            {
                ResetPulse(ctx, "config-reload", frame, logClear: true);
            }
            _tracker = settings.Enabled ? new SelectionHighlightTracker(settings) : null;
            Emit("kind=config frame=" + F(frame) + " gen=" + F(loadedGeneration) +
                " change=" + epoch.ChangeKind + " enabled=" + B(settings.Enabled) +
                " rise=" + F(settings.RiseMilliseconds) + " fade=" + F(settings.FadeMilliseconds) +
                " peakPercent=" + F(settings.PeakPercent) + " peakExtra=" + F(settings.PeakExtraIntensity) +
                " maxIntensity=" + F(settings.MaxIntensity) + " strengthScale=" + F(settings.StrengthScale) +
                " applyInfantry=" + B(settings.ApplyToInfantry) + " applyVehicles=" + B(settings.ApplyToVehicles) +
                " applyAircraft=" + B(settings.ApplyToAircraft) + " applyBuildings=" + B(settings.ApplyToBuildings) +
                " applyBuildingAnims=" + B(settings.ApplyToBuildingAnims) +
                " suppressCloaked=" + B(settings.SuppressCloaked) + " suppressForceShield=" + B(settings.SuppressForceShield) +
                " suppressIronCurtain=" + B(settings.SuppressIronCurtain) +
                " referenceIntensity=" + F(SelectionHighlightContract.ReferenceDaylightIntensity) +
                " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.SelectionHighlightSection));
        }

        if (!settings.Enabled)
        {
            Deactivate(ctx, "disabled", frame);
            return;
        }

        ExtensionLocalSelection selection = ctx.Selection;
        ExtensionLocalPresentation presentation = ctx.LocalPresentation;
        if (!selection.IsAvailable)
        {
            Deactivate(ctx, "selection-unavailable", frame);
            return;
        }
        if (!presentation.IsAvailable)
        {
            Deactivate(ctx, "presentation-unavailable", frame);
            return;
        }

        if (!selection.TryGetSnapshot(out LocalSelectionSnapshot snapshot))
        {
            EmitErrorOnce("selection-read-failed:" + selection.LastStatus,
                "kind=error op=read-selection frame=" + F(frame) + " status=" + selection.LastStatus);
            Deactivate(ctx, "selection-read-failed", frame);
            return;
        }

        if (!snapshot.Active)
        {
            if (_stateReason != "inactive")
            {
                Deactivate(ctx, "inactive", frame);
            }
            return;
        }

        if (_stateReason != "active")
        {
            _stateReason = "active";
            Emit("kind=state frame=" + F(frame) + " active=true selectionEpoch=" + F(snapshot.Epoch) +
                " revision=" + F(snapshot.Revision));
        }

        if (snapshot.Epoch != _selectionEpoch)
        {
            bool first = _selectionEpoch == ulong.MaxValue;
            if (!first)
            {
                ResetPulse(ctx, "epoch", frame, logClear: true);
                Emit("kind=epoch frame=" + F(frame) + " old=" + F(_selectionEpoch) + " new=" + F(snapshot.Epoch));
            }
            _selectionEpoch = snapshot.Epoch;
            _lastRevision = ulong.MaxValue;
            _subjectSignatures.Clear();
        }

        bool selectionChanged = snapshot.Revision != _lastRevision;
        if (selectionChanged)
        {
            _lastRevision = snapshot.Revision;
            _subjectSignatures.Clear();
            Emit("kind=selection frame=" + F(frame) + " rev=" + F(snapshot.Revision) +
                " epoch=" + F(snapshot.Epoch) + " count=" + F(snapshot.Count) +
                " ids=" + Ids(snapshot.StableIds));
        }

        // 读取本帧每个选中对象的只读事实（可能包含某些在宿主上不可用的生成成员：逐项 fail-closed 并记录）。
        var facts = new Dictionary<ulong, SubjectFacts>(snapshot.Count);
        var selectedKeys = new List<HighlightObjectKey>(snapshot.Count);
        foreach (ulong id in snapshot.StableIds)
        {
            SubjectFacts fact = ReadFacts(ctx, id, frame);
            fact.Suppressed = SelectionHighlightCore.IsSuppressed(
                fact.CloakedOrTransition, fact.ForceShieldOrShield, fact.IronCurtain, settings);
            fact.KindEnabled = SelectionHighlightContract.IsKindEnabled(fact.Kind, settings);
            fact.Tracked = fact.Usable && fact.KindEnabled;
            facts[id] = fact;
            if (fact.Tracked)
            {
                // C5 以稳定局部对象 ID 寻址；引擎在贡献集存活判定中按同一稳定身份清理，
                // 因此把稳定 ID 同时填入句柄槽与唯一代际槽，不移植参考实现的指针偏移。
                selectedKeys.Add(new HighlightObjectKey(id, id));
            }
            LogSubjectIfChanged(frame, snapshot.Revision, id, fact);
        }

        SelectionHighlightTracker? tracker = _tracker;
        if (tracker == null)
        {
            // 暂停/菜单/失活会清空并解除 tracker；重新进入本地战场时按当前已校验设置重建。
            tracker = new SelectionHighlightTracker(settings);
            _tracker = tracker;
        }

        // C5 的 Apply 每帧替换本运行时的完整贡献集：离开选中的对象自动从集合移除，
        // 引擎据此清除其本地面孔并推进重绘代际；因此不需要参考实现的“残影重绘”地址核对。
        HighlightAdvanceResult advance = tracker.Advance(
            unchecked((uint)Environment.TickCount64),
            selectedKeys,
            Array.Empty<HighlightObjectKey>());

        _desired.Clear();
        int suppressedWithStrength = 0;
        foreach (HighlightObjectUpdate update in advance.Observed)
        {
            ulong id = update.Key.Handle;
            if (!facts.TryGetValue(id, out SubjectFacts fact))
            {
                continue;
            }
            if (fact.Suppressed && update.Strength > 0)
            {
                suppressedWithStrength++;
            }
            int additive = SelectionHighlightContract.ComputeAdditiveIntensity(update.Strength, fact.Suppressed, settings);
            if (additive > 0)
            {
                // 亮度脉冲只叠加亮度，不加颜色：TintRgb=0（黑）不 OR 任何色位，保持参考实现的纯提亮行为。
                _desired.Add(LocalPresentationContribution.Brightness(id, additive));
            }
        }
        _desired.Sort(static (left, right) => left.Subject.CompareTo(right.Subject));

        if (SameContributions(_desired, _applied))
        {
            return;
        }

        bool wasPulsing = _applied.Count > 0 || _hadPulse;
        LocalPresentationReceipt receipt;
        try
        {
            receipt = _desired.Count == 0
                ? presentation.Clear()
                : presentation.Apply(_desired.ToArray());
        }
        catch (Exception ex)
        {
            _applied.Clear();
            _hadPulse = false;
            EmitErrorOnce("apply:" + ex.GetType().Name + ":" + ex.Message,
                "kind=error op=Apply frame=" + F(frame) + " detail=" + Clean(ex.GetType().Name + ": " + ex.Message));
            return;
        }

        if (!receipt.IsAccepted)
        {
            // 被拒绝时不能假定旧贡献仍生效；清空本地镜像并在下一帧按当前状态重试。
            _applied.Clear();
            _hadPulse = false;
            Emit("kind=apply-refused frame=" + F(frame) + " tick=" + F(NowMs()) +
                " status=" + receipt.Status + " reason=" + receipt.Reason +
                " attempted=" + F(_desired.Count) + " tracked=" + F(advance.Observed.Count) +
                " suppressed=" + F(suppressedWithStrength) + " entries=" + Entries(_desired));
            return;
        }

        _applied.Clear();
        _applied.AddRange(_desired);
        uint now = unchecked((uint)Environment.TickCount64);
        if (_desired.Count > 0)
        {
            _hadPulse = true;
            EmitApply(frame, now, receipt, presentation, advance, suppressedWithStrength);
        }
        else
        {
            _hadPulse = false;
            string clearReason = suppressedWithStrength > 0
                ? "suppressed"
                : advance.Observed.Count == 0
                    ? (snapshot.Count == 0 ? "selection-empty" : "no-tracked-subjects")
                    : wasPulsing ? "pulse-finished" : "empty";
            EmitClear(frame, now, receipt, presentation, clearReason, advance, snapshot.Count);
        }
    }

    private SubjectFacts ReadFacts(ExtensionContext ctx, ulong id, long frame)
    {
        var f = new SubjectFacts { Kind = SelectionHighlightSubjectKind.Unknown, Category = "unknown" };
        string? err = null;
        void Note(string text) => err = err is null ? text : err + "," + text;

        Techno tank = ctx.Techno(id);

        // 可用性：参考 IsAlive && IsOnMap && !InLimbo；Oreo 对应 IsAlive + InPlayfield + !InLimbo。
        try
        {
            f.Alive = tank.IsAlive;
            f.InLimbo = tank.InLimbo;
            f.InPlayfield = tank.InPlayfield;
        }
        catch (Exception ex)
        {
            Note("life:" + ex.GetType().Name);
            f.Usable = false;
        }
        try { f.Dying = tank.TerminalLifetimeIsDying; } catch (Exception ex) { Note("dying:" + ex.GetType().Name); }
        try { f.ObjectAlive = tank.ObjectLifecycleObjectAlive; } catch (Exception ex) { Note("objectAlive:" + ex.GetType().Name); }
        try { f.CellMarked = tank.ObjectLifecycleCellMarked; } catch (Exception ex) { Note("cellMarked:" + ex.GetType().Name); }
        // IsOnMap 的 Oreo 映射是 ObjectLifecycle.CellMarked（Mark/cell 列表成员资格），不是 InPlayfield；
        // 探针已证实正常选中单位 InPlayfield=false 但 CellMarked=true。InPlayfield 仅作为诊断字段记录。
        f.Usable = f.ObjectAlive && f.CellMarked && !f.InLimbo;

        // 类别：当前类型的 ObjectType.CategoryValue（生成的主属性 TypeNameHash + 类型句柄）。
        try
        {
            f.TypeHash = tank.TypeNameHash;
            ObjectType type = ObjectType.FromTypeNameHash(f.TypeHash);
            ObjectTypeObjectCategory category = type.CategoryValue;
            f.Category = category.ToString();
            f.Kind = category switch
            {
                ObjectTypeObjectCategory.Infantry => SelectionHighlightSubjectKind.Infantry,
                ObjectTypeObjectCategory.Vehicle => SelectionHighlightSubjectKind.Vehicle,
                ObjectTypeObjectCategory.Aircraft => SelectionHighlightSubjectKind.Aircraft,
                ObjectTypeObjectCategory.Building => SelectionHighlightSubjectKind.Building,
                _ => SelectionHighlightSubjectKind.Unknown,
            };
        }
        catch (Exception ex)
        {
            Note("type:" + ex.GetType().Name);
            f.Kind = SelectionHighlightSubjectKind.Unknown;
        }

        // 隐形/显隐过渡：CloakRuntimeState 0=Uncloaked, 1=Cloaking, 2=Cloaked, 3=Uncloaking。
        bool cloakStateOk = false;
        try
        {
            f.CloakState = tank.CloakRuntimeState;
            cloakStateOk = true;
        }
        catch (Exception ex)
        {
            Note("cloakState:" + ex.GetType().Name);
        }
        bool cloakedPrimaryOk = false;
        try
        {
            f.CloakedPrimary = tank.Cloaked;
            cloakedPrimaryOk = true;
        }
        catch (Exception ex)
        {
            Note("cloaked:" + ex.GetType().Name);
        }
        try { f.FullyCloaked = tank.CloakRuntimeIsFullyCloaked; } catch (Exception ex) { Note("fullyCloaked:" + ex.GetType().Name); }
        if (cloakStateOk)
        {
            f.CloakedOrTransition = (f.CloakState.HasValue && f.CloakState.Value != 0)
                || (cloakedPrimaryOk && f.CloakedPrimary)
                || f.FullyCloaked == true;
        }
        else if (cloakedPrimaryOk || f.FullyCloaked.HasValue)
        {
            f.CloakedOrTransition = (cloakedPrimaryOk && f.CloakedPrimary) || f.FullyCloaked == true;
        }
        else
        {
            // 读不到显隐状态时不能悄悄当作未隐形：保守抑制并记录原因。
            f.CloakedOrTransition = true;
            Note("cloak:unknown");
        }

        // 铁幕/力场护盾：InvulnerabilityState.Kind + Timer.Remaining(frame) > 0。
        bool invulnKindOk = false;
        try
        {
            f.InvulnKindValue = tank.InvulnerabilityStateKind;
            invulnKindOk = true;
        }
        catch (Exception ex)
        {
            Note("invulnKind:" + ex.GetType().Name);
        }
        if (invulnKindOk)
        {
            if (f.InvulnKindValue is InvulnKind kind)
            {
                bool timerKnown = false;
                try
                {
                    TechnoInvulnerabilityStateTimerView? timer = tank.InvulnerabilityStateTimer;
                    if (timer.HasValue)
                    {
                        f.InvulnRemaining = timer.Value.Remaining(unchecked((int)frame));
                        timerKnown = f.InvulnRemaining.HasValue;
                    }
                }
                catch (Exception ex)
                {
                    Note("invulnTimer:" + ex.GetType().Name);
                }
                // 状态存在但计时器不可读时保守视为生效；可读时严格按 remaining > 0。
                bool active = !timerKnown || f.InvulnRemaining!.Value > 0;
                f.InvulnActive = active;
                if (active && kind == InvulnKind.IronCurtain)
                {
                    f.IronCurtain = true;
                }
                if (active && kind == InvulnKind.ForceShield)
                {
                    f.ForceShieldOrShield = true;
                }
            }
        }
        else
        {
            // 无法区分铁幕/力场护盾时两者都保守抑制，不悄悄忽略抑制语义。
            f.IronCurtain = true;
            f.ForceShieldOrShield = true;
            Note("invuln:unknown");
        }

        // 护盾：除 InvulnKind.ForceShield 外，若对象启用了 Oreo 的 ShieldState（Phobos/Ares 护盾），
        // 也归入 SuppressForceShield 的“护盾期间不叠加”保守语义。
        try
        {
            f.ShieldActive = tank.ShieldStateIsActive;
            if (f.ShieldActive == true)
            {
                f.ForceShieldOrShield = true;
            }
        }
        catch (Exception ex)
        {
            Note("shield:" + ex.GetType().Name);
            f.ForceShieldOrShield = true;
        }

        f.Error = err;
        return f;
    }

    private void LogSubjectIfChanged(long frame, ulong revision, ulong id, SubjectFacts f)
    {
        // 签名不含会逐帧递减的 invulnRemaining；护盾剩余时间变化不应刷屏，激活/解除会改变 invulnActive。
        string signature = "subject=" + Hex(id) + " typeHash=" + Hex(f.TypeHash) + " category=" + f.Category +
            " kind=" + f.Kind + " usable=" + B(f.Usable) + " alive=" + B(f.Alive) +
            " inPlayfield=" + B(f.InPlayfield) + " inLimbo=" + B(f.InLimbo) + " cellMarked=" + B(f.CellMarked) +
            " dying=" + B(f.Dying) + " objectAlive=" + B(f.ObjectAlive) +
            " cloakState=" + N(f.CloakState) + " fullyCloaked=" + NB(f.FullyCloaked) +
            " cloakedPrimary=" + B(f.CloakedPrimary) + " cloakedOrTransition=" + B(f.CloakedOrTransition) +
            " invulnKind=" + (f.InvulnKindValue?.ToString() ?? "none") + " invulnActive=" + B(f.InvulnActive) +
            " shieldActive=" + NB(f.ShieldActive) + " forceShieldOrShield=" + B(f.ForceShieldOrShield) +
            " ironCurtain=" + B(f.IronCurtain) + " suppressed=" + B(f.Suppressed) + " kindEnabled=" + B(f.KindEnabled) +
            " tracked=" + B(f.Tracked) + " errors=" + (f.Error ?? "none");
        if (_subjectSignatures.TryGetValue(id, out string? previous) && previous == signature)
        {
            return;
        }
        _subjectSignatures[id] = signature;
        Emit("kind=subject frame=" + F(frame) + " rev=" + F(revision) + " " + signature +
            " invulnRemaining=" + N(f.InvulnRemaining));
    }

    private void EmitApply(
        long frame,
        uint now,
        LocalPresentationReceipt receipt,
        ExtensionLocalPresentation presentation,
        HighlightAdvanceResult advance,
        int suppressedWithStrength)
    {
        string readback = Readback(presentation, out string stateText);
        Emit("kind=apply frame=" + F(frame) + " tick=" + F(now) + " status=" + receipt.Status +
            " reason=" + receipt.Reason + " generation=" + F(receipt.Generation) + " epoch=" + F(receipt.Epoch) +
            " count=" + F(_desired.Count) + " tracked=" + F(advance.Observed.Count) +
            " suppressed=" + F(suppressedWithStrength) + " restoreRedraws=" + F(advance.RestoreRedraws.Count) +
            " tint=0 entries=" + Entries(_desired) + " readback=" + readback + stateText);
    }

    private void EmitClear(
        long frame,
        uint now,
        LocalPresentationReceipt receipt,
        ExtensionLocalPresentation presentation,
        string clearReason,
        HighlightAdvanceResult advance,
        int selectedCount)
    {
        string readback = Readback(presentation, out string stateText);
        Emit("kind=clear frame=" + F(frame) + " tick=" + F(now) + " reason=" + clearReason +
            " status=" + receipt.Status + " reasonCode=" + receipt.Reason +
            " generation=" + F(receipt.Generation) + " epoch=" + F(receipt.Epoch) +
            " count=0 selected=" + F(selectedCount) + " tracked=" + F(advance.Observed.Count) +
            " readback=" + readback + stateText);
    }

    private static string Readback(ExtensionLocalPresentation presentation, out string stateText)
    {
        if (!presentation.TryGetState(out LocalPresentationSnapshot state))
        {
            stateText = " readStatus=" + presentation.LastStatus;
            return "error";
        }
        stateText = " readGen=" + F(state.Generation) + " readEpoch=" + F(state.Epoch) +
            " readActive=" + B(state.Active) + " readCount=" + F(state.Count) +
            " stateEntries=" + Entries(state.Entries);
        return "ok";
    }

    private void Deactivate(ExtensionContext ctx, string reason, long frame)
    {
        bool changed = _stateReason != reason;
        _stateReason = reason;
        if (_tracker != null)
        {
            _tracker.Reset();
            _tracker = null;
        }
        _subjectSignatures.Clear();
        if (_applied.Count > 0 || _hadPulse)
        {
            ClearApplied(ctx, reason, frame);
        }
        if (changed)
        {
            Emit("kind=state frame=" + F(frame) + " active=false reason=" + reason);
        }
    }

    private bool ResetPulse(ExtensionContext ctx, string reason, long frame, bool logClear)
    {
        bool had = _applied.Count > 0 || _hadPulse || (_tracker != null && _tracker.TrackedCount > 0);
        _tracker?.Reset();
        _subjectSignatures.Clear();
        if (logClear && (_applied.Count > 0 || _hadPulse))
        {
            ClearApplied(ctx, reason, frame);
        }
        _applied.Clear();
        _hadPulse = false;
        return had;
    }

    private void ClearApplied(ExtensionContext ctx, string reason, long frame)
    {
        _applied.Clear();
        _hadPulse = false;
        ExtensionLocalPresentation presentation = ctx.LocalPresentation;
        if (!presentation.IsAvailable)
        {
            Emit("kind=clear frame=" + F(frame) + " tick=" + F(NowMs()) + " reason=" + reason +
                " status=Unavailable reasonCode=Unavailable generation=0 epoch=0 readback=unavailable");
            return;
        }
        try
        {
            LocalPresentationReceipt receipt = presentation.Clear();
            string readback = Readback(presentation, out string stateText);
            Emit("kind=clear frame=" + F(frame) + " tick=" + F(NowMs()) + " reason=" + reason +
                " status=" + receipt.Status + " reasonCode=" + receipt.Reason +
                " generation=" + F(receipt.Generation) + " epoch=" + F(receipt.Epoch) +
                " count=0 readback=" + readback + stateText);
        }
        catch (Exception ex)
        {
            Emit("kind=error op=Clear frame=" + F(frame) + " reason=" + reason + " detail=" + Clean(ex.GetType().Name + ": " + ex.Message));
        }
    }

    private static bool SameContributions(List<LocalPresentationContribution> left, List<LocalPresentationContribution> right)
    {
        if (left.Count != right.Count) return false;
        for (int i = 0; i < left.Count; i++)
        {
            if (left[i] != right[i]) return false;
        }
        return true;
    }

    private void EmitErrorOnce(string signature, string text)
    {
        if (_lastErrorSignature == signature) return;
        _lastErrorSignature = signature;
        Emit(text);
    }

    private void Emit(string text)
    {
        var ctx = _context;
        if (ctx == null) return;
        try { ctx.Log(Marker + " " + text); } catch { }
    }

    private static uint NowMs() => unchecked((uint)Environment.TickCount64);
    private static string F(long value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(ulong value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string F(uint value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Hex(ulong value) => "0x" + value.ToString("x16", CultureInfo.InvariantCulture);
    private static string B(bool value) => value ? "true" : "false";
    private static string NB(bool? value) => value.HasValue ? (value.Value ? "true" : "false") : "null";
    private static string N(int? value) => value.HasValue ? value.Value.ToString(CultureInfo.InvariantCulture) : "null";
    private static string Clean(string text) => text.Replace('\r', ' ').Replace('\n', ' ');

    private static string Ids(IReadOnlyList<ulong> ids)
    {
        if (ids.Count == 0) return "none";
        var parts = new string[ids.Count];
        for (int i = 0; i < ids.Count; i++) parts[i] = Hex(ids[i]);
        return string.Join(",", parts);
    }

    private static string Entries(IReadOnlyList<LocalPresentationContribution> items)
    {
        if (items.Count == 0) return "none";
        var parts = new string[items.Count];
        for (int i = 0; i < items.Count; i++)
        {
            LocalPresentationContribution item = items[i];
            parts[i] = Hex(item.Subject) + ":" + F(item.IntensityMilli) + ":" + F(item.TintRgb) + ":" + (item.Hidden ? "hidden" : "shown");
        }
        return string.Join(",", parts);
    }
}
