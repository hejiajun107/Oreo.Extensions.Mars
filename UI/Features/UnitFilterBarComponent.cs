using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;
using CoreRect = Oreo.Extensions.Mars.UI.Core.UiPixelRect;
using SdkRect = Oreo.Extensions.UiPixelRect;

namespace Oreo.Extensions.Mars.UI.Features;

/// <summary>
/// Mars 单位选择栏真实组件：通过 C1 配置、C2 本地选择只读、C3 本地 Remove 过滤、C4 UiImage 绘制 cameo/九宫格/色块。
/// cameo 优先级、GroupAs 分组、隐藏标记、布局、九宫格切片与点击目标均由 Mars 自己的纯内核决定。
/// 只读选中/写回本地选中，不触碰权威模拟、存档或网络。
/// </summary>
[OreoExtension(Id = UiModule.UnitFilterBarComponentId, Version = UiModule.UnitFilterBarComponentVersion, Schema = UiModule.UnitFilterBarComponentSchema)]
[OreoHookBinding(OreoAbi.HookFrameEnd, OreoAbi.HookScenarioStart, OreoAbi.HookScenarioEnd)]
[OreoGlobal(OreoAbi.HookFrameEnd)]
public partial class UnitFilterBarComponent : OreoExtensionBase
{
    public const string Marker = "[MARS-UI-BAR]";
    private const string SolidAsset = "mars_white.png";
    private const int OutlineThickness = 1;

    private sealed class SlotNodes
    {
        public UiNode Button = null!;
        public UiNode Backdrop = null!;
        public UiNode Cameo = null!;
        public UiNode[] Outline = Array.Empty<UiNode>();
    }

    private readonly MarsFeatureConfigCache<UnitFilterBarSettings> _cache = new(UiSettingsLoader.LoadUnitFilterBar);
    private readonly List<SelectedObjectSnapshot> _lastSelected = new();
    private readonly Dictionary<string, UnitCameoMetadata> _metadataByTypeId = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<UiImage>> _candidatesByTypeId = new(StringComparer.Ordinal);

    private ExtensionContext? _context;
    private MarsFeatureIniSource? _source;
    private UnitFilterBarSettings? _settings;
    private UnitFilterBarPresenter? _presenter;
    private UiNode? _root;
    private UiNode? _backdrop;
    private UiImage _solidImage;
    private UiImage _frameImage;
    private UiImage _fallbackFrameImage;
    private bool _frameRequested;
    private bool _frameFallbackRequested;
    private readonly List<SlotNodes> _slots = new();
    private UiNode[] _frameNodes = Array.Empty<UiNode>();
    private UiNode? _previewFill;
    private UiNode[] _previewOutline = Array.Empty<UiNode>();
    private bool _registered;
    private long _loadedGeneration = -1;
    private long _failedGeneration = -1;
    private string? _lastErrorSignature;
    private string _deactivatedReason = "";
    private ulong _lastRevision = ulong.MaxValue;
    private string _lastGroupSignature = "";
    private string _lastImageSignature = "";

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
        bool selectionAvailable;
        bool uiAvailable;
        try { selectionAvailable = context.Selection.IsAvailable; } catch { selectionAvailable = false; }
        try { uiAvailable = context.Ui.IsAvailable; } catch { uiAvailable = false; }
        Emit("register component=" + UiModule.UnitFilterBarComponentId + " version=" + UiModule.UnitFilterBarComponentVersion +
            " schema=" + F(UiModule.UnitFilterBarComponentSchema) + " selectionAvailable=" + B(selectionAvailable) +
            " uiAvailable=" + B(uiAvailable) + " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.UnitFilterBarSection));
    }

    public override void OnScenarioStart() => ResetFeature("scenario-start");

    public override void OnScenarioEnd() => ResetFeature("scenario-end");

    public override void OnDestroy()
    {
        ResetFeature("destroy");
        _registered = false;
        _context = null;
        _source = null;
    }

    private void ResetFeature(string reason)
    {
        var ctx = _context;
        bool had = _root != null || _presenter != null;
        if (ctx != null) ResetOverlay(ctx);
        _presenter?.Reset();
        _metadataByTypeId.Clear();
        _candidatesByTypeId.Clear();
        _lastSelected.Clear();
        _lastRevision = ulong.MaxValue;
        _lastGroupSignature = "";
        _lastImageSignature = "";
        _deactivatedReason = "";
        if (had) Emit("kind=reset reason=" + reason);
    }

    private static void ResetOverlay(ExtensionContext ctx)
    {
        try { ctx.Ui.TryUiReset(); } catch { }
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
        }
    }

    private void Tick(ExtensionContext ctx, MarsFeatureIniSource source, long frame)
    {
        OreoFeatureConfigSnapshot epoch = OreoFeatureConfigEpoch.Current;
        UnitFilterBarSettings settings;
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
            if (_root != null)
            {
                ResetOverlay(ctx);
                _root = null;
                _backdrop = null;
                _slots.Clear();
                _frameNodes = Array.Empty<UiNode>();
                _presenter = null;
                _settings = null;
            }
            return;
        }

        long loadedGeneration = _cache.Snapshot.Generation;
        if (loadedGeneration != _loadedGeneration)
        {
            bool reload = _loadedGeneration != -1;
            _loadedGeneration = loadedGeneration;
            if (_root != null) ResetOverlay(ctx);
            _root = null;
            _backdrop = null;
            _slots.Clear();
            _frameNodes = Array.Empty<UiNode>();
            _metadataByTypeId.Clear();
            _candidatesByTypeId.Clear();
            _lastRevision = ulong.MaxValue;
            _lastGroupSignature = "";
            _lastImageSignature = "";
            _presenter = settings.Enabled ? new UnitFilterBarPresenter(settings) : null;
            _settings = settings;
            _deactivatedReason = "";
            Emit("kind=config frame=" + F(frame) + " gen=" + F(loadedGeneration) + " change=" + epoch.ChangeKind +
                " enabled=" + B(settings.Enabled) + " columns=" + F(settings.Columns) + " rows=" + F(settings.Rows) +
                " cellWidth=" + F(settings.CellWidth) + " cellHeight=" + F(settings.CellHeight) + " gap=" + F(settings.CellGap) +
                " border=" + F(settings.BorderWidth) + " frameAsset=" + Clean(settings.FrameAsset) +
                " missingCameoAsset=" + Clean(settings.MissingCameoAsset) + " reload=" + B(reload) +
                " physicalSection=" + MarsFeatureIniSource.ToPhysicalSection(UiSettingsLoader.UnitFilterBarSection));
        }

        var presenter = _presenter;
        if (!settings.Enabled || presenter == null)
        {
            BoardingPreviewVisual? sharedPreview = MarsBoardingPreviewShare.Get(ctx);
            if (sharedPreview is BoardingPreviewVisual preview)
            {
                if (!ctx.Ui.IsAvailable || !ctx.Ui.TryGetScreenInfo(out UiScreenInfo pvScreen) || !pvScreen.Active) return;
                UnitFilterBarLayout pvLayout = UnitFilterBarCore.ComputeLayout(0, 0, (int)pvScreen.Width, (int)pvScreen.Height, settings);
                EnsureTree(settings);
                UpdateTree(ctx.Ui, settings, pvLayout, Array.Empty<UnitFilterBarGroup>(), new HashSet<string>(StringComparer.Ordinal), barVisible: false, preview);
                ctx.Ui.Pump(BuildRoot);
                return;
            }
            if (_root != null) { ResetOverlay(ctx); _root = null; _backdrop = null; _slots.Clear(); _frameNodes = Array.Empty<UiNode>(); _previewFill = null; _previewOutline = Array.Empty<UiNode>(); }
            return;
        }

        ExtensionLocalSelection selection = ctx.Selection;
        if (!selection.IsAvailable)
        {
            if (_deactivatedReason != "selection-unavailable") { _deactivatedReason = "selection-unavailable"; Emit("kind=state frame=" + F(frame) + " active=false reason=selection-unavailable"); }
            return;
        }
        if (!selection.TryGetSnapshot(out LocalSelectionSnapshot snapshot))
        {
            EmitErrorOnce("selection:" + selection.LastStatus, "kind=error op=selection frame=" + F(frame) + " status=" + selection.LastStatus);
            return;
        }
        if (!snapshot.Active)
        {
            if (_root != null) { ResetOverlay(ctx); _root = null; _backdrop = null; _slots.Clear(); _frameNodes = Array.Empty<UiNode>(); }
            presenter.Reset();
            _lastSelected.Clear();
            _lastRevision = ulong.MaxValue;
            _lastGroupSignature = "";
            if (_deactivatedReason != "inactive") { _deactivatedReason = "inactive"; Emit("kind=state frame=" + F(frame) + " active=false reason=inactive"); }
            return;
        }
        if (_deactivatedReason != "active")
        {
            _deactivatedReason = "active";
            Emit("kind=state frame=" + F(frame) + " active=true selectionEpoch=" + U(snapshot.Epoch) + " revision=" + U(snapshot.Revision));
        }

        _lastSelected.Clear();
        var selectedKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (ulong id in snapshot.StableIds)
        {
            Techno techno = ctx.Techno(id);
            ulong hash;
            string typeId;
            try
            {
                hash = techno.TypeNameHash;
                typeId = ReadText(techno, "Id") ?? "";
            }
            catch (Exception ex)
            {
                EmitErrorOnce("subject:" + ex.GetType().Name + ":" + ex.Message, "kind=error op=subject frame=" + F(frame) + " id=" + U(id) + " detail=" + Clean(ex.GetType().Name + ": " + ex.Message));
                continue;
            }
            if (hash == 0 || string.IsNullOrEmpty(typeId)) continue;
            string groupAs = ReadText(techno, "GroupAs") ?? "";
            bool insignificant = false, dontScore = false;
            try
            {
                ObjectType type = ObjectType.FromTypeNameHash(hash);
                insignificant = type.Insignificant;
                dontScore = type.DontScore;
            }
            catch (Exception ex)
            {
                EmitErrorOnce("type:" + ex.GetType().Name + ":" + ex.Message, "kind=error op=type-flags frame=" + F(frame) + " id=" + U(id) + " detail=" + Clean(ex.GetType().Name + ": " + ex.Message));
            }
            var selected = new SelectedObjectSnapshot(id, true, true, true, typeId, insignificant, dontScore, string.IsNullOrEmpty(groupAs) ? null : groupAs);
            _lastSelected.Add(selected);
            selectedKeys.Add(UnitFilterBarCore.ResolveGroupKey(selected));
            if (!_metadataByTypeId.ContainsKey(typeId))
            {
                var meta = new UnitCameoMetadata(typeId, ReadText(techno, "Image"), ReadText(techno, "CameoPCX"), ReadText(techno, "Cameo"), null, false);
                _metadataByTypeId[typeId] = meta;
                _candidatesByTypeId[typeId] = BuildCandidates(meta, settings);
            }
        }

        if (snapshot.Revision != _lastRevision)
        {
            _lastRevision = snapshot.Revision;
            Emit("kind=selection frame=" + F(frame) + " revision=" + U(snapshot.Revision) + " epoch=" + U(snapshot.Epoch) + " count=" + F(snapshot.Count));
        }

        bool rebuilt = presenter.Refresh(_lastSelected);
        var groups = presenter.Groups;
        string groupSignature = string.Join("|", groups.Select(g => g.GroupKey));
        if (rebuilt || !string.Equals(groupSignature, _lastGroupSignature, StringComparison.Ordinal))
        {
            _lastGroupSignature = groupSignature;
            Emit("kind=groups frame=" + F(frame) + " rebuilt=" + B(rebuilt) + " count=" + F(groups.Count) +
                " keys=" + (groupSignature.Length == 0 ? "-" : Clean(groupSignature)));
        }

        if (!ctx.Ui.IsAvailable) return;
        UiScreenInfo screen;
        if (!ctx.Ui.TryGetScreenInfo(out screen) || !screen.Active || screen.Width == 0 || screen.Height == 0) return;
        UnitFilterBarLayout layout = UnitFilterBarCore.ComputeLayout(0, 0, (int)screen.Width, (int)screen.Height, settings);
        EnsureTree(settings);
        UpdateTree(ctx.Ui, settings, layout, groups, selectedKeys, barVisible: true, MarsBoardingPreviewShare.Get(ctx));

        bool ready = ctx.Ui.Pump(BuildRoot);
        if (ready)
        {
            bool imagesChanged = ApplyCameoImages(ctx.Ui, groups);
            if (imagesChanged) ctx.Ui.Pump(BuildRoot);
        }
    }

    private static string? ReadText(Techno techno, string key)
    {
        try
        {
            OreoTypeTextStatus status = techno.TryReadTypeText(key, out string value);
            return status == OreoTypeTextStatus.Found ? value : null;
        }
        catch
        {
            return null;
        }
    }

    private static List<UiImage> BuildCandidates(UnitCameoMetadata meta, UnitFilterBarSettings settings)
    {
        var list = new List<UiImage>();
        void Add(string? name)
        {
            if (string.IsNullOrWhiteSpace(name)) return;
            UiImageStatus status = UiImage.TryCreate(name, out UiImage image);
            if (status != UiImageStatus.Pending) return;
            if (!list.Contains(image)) list.Add(image);
        }

        if (!string.IsNullOrEmpty(meta.ArtCameoPcx)) Add(meta.ArtCameoPcx);
        if (!string.IsNullOrEmpty(meta.ArtCameo)) Add(UnitCameoResolver.NormalizeShpName(meta.ArtCameo));
        if (!string.IsNullOrEmpty(settings.MissingCameoAsset)) Add(settings.MissingCameoAsset);
        return list;
    }

    private static UiImage ChooseCameo(ExtensionUi ui, List<UiImage> candidates)
    {
        foreach (UiImage image in candidates)
        {
            UiImageStatus status;
            try
            {
                if (!ui.TryGetImageInfo(image, out UiImageInfo info)) continue;
                status = info.Status;
            }
            catch { continue; }
            if (status == UiImageStatus.Pending || status == UiImageStatus.Ready) return image;
        }
        return UiImage.None;
    }

    private bool ApplyCameoImages(ExtensionUi ui, IReadOnlyList<UnitFilterBarGroup> groups)
    {
        bool changed = false;
        string signature = "";
        for (int i = 0; i < _slots.Count; i++)
        {
            UiNode cameo = _slots[i].Cameo;
            UiImage desired = UiImage.None;
            if (i < groups.Count && _candidatesByTypeId.TryGetValue(groups[i].RepresentativeTypeId, out var candidates))
            {
                desired = ChooseCameo(ui, candidates);
            }
            if (!cameo.Image.Equals(desired))
            {
                // Keep a non-None handle: a node created as Image must never flip
                // its handle to None/back (the bridge fixes the kind at first
                // submission). A missing picture is represented by the white
                // solid tinted to the configured background.
                UiImage next = desired.IsNone ? _solidImage : desired;
                UiColor tint = desired.IsNone ? Opaque(_settings?.BackgroundColor ?? new UiRgbColor(0, 0, 0)) : new UiColor(255, 255, 255, 255);
                if (!cameo.Image.Equals(next) || cameo.Tint != tint)
                {
                    cameo.Image = next;
                    cameo.Tint = tint;
                    changed = true;
                }
            }
            if (i < groups.Count)
            {
                if (signature.Length != 0) signature += "|";
                signature += groups[i].GroupKey + "=" + (desired.IsNone ? "-" : desired.Name);
            }
        }
        if (!string.Equals(signature, _lastImageSignature, StringComparison.Ordinal))
        {
            _lastImageSignature = signature;
            Emit("kind=images signature=" + Clean(signature));
        }
        return changed;
    }

    private UiNode BuildRoot() => _root ?? throw new InvalidOperationException("Mars unit filter bar UI tree is not built");

    private void EnsureTree(UnitFilterBarSettings settings)
    {
        if (_root != null) return;
        UiImage.TryCreate(SolidAsset, out _solidImage);
        _frameRequested = settings.BorderWidth > 0 && !string.IsNullOrEmpty(settings.FrameAsset);
        if (_frameRequested) UiImage.TryCreate(settings.FrameAsset, out _frameImage);
        else _frameImage = UiImage.None;
        _frameFallbackRequested = _frameRequested && !string.IsNullOrEmpty(settings.FallbackFrameAsset);
        if (_frameFallbackRequested) UiImage.TryCreate(settings.FallbackFrameAsset, out _fallbackFrameImage);
        else _fallbackFrameImage = UiImage.None;

        var root = new UiNode("mars.unitbar.root", new UiRect(0, 0, 1, 1));
        _backdrop = new UiNode("mars.unitbar.backdrop", new UiRect(0, 0, 1, 1)) { Image = _solidImage, Tint = Opaque(settings.BackgroundColor) };
        root.Add(_backdrop);

        int capacity = settings.Capacity;
        _slots.Clear();
        for (int i = 0; i < capacity; i++)
        {
            int slot = i;
            var nodes = new SlotNodes();
            nodes.Button = new UiNode("mars.unitbar.slot." + F(i) + ".hit", new UiRect(0, 0, 1, 1), "") { Interactive = true, Focusable = false, Visible = false };
            nodes.Button.OnClick = _ => OnSlotClick(slot);
            nodes.Backdrop = new UiNode("mars.unitbar.slot." + F(i) + ".bg", new UiRect(0, 0, 1, 1)) { Image = _solidImage, Tint = Opaque(settings.BackgroundColor), Visible = false };
            nodes.Cameo = new UiNode("mars.unitbar.slot." + F(i) + ".cameo", new UiRect(0, 0, 1, 1)) { Image = _solidImage, Visible = false };
            nodes.Outline = new UiNode[4];
            for (int edge = 0; edge < 4; edge++)
            {
                nodes.Outline[edge] = new UiNode("mars.unitbar.slot." + F(i) + ".outline." + F(edge), new UiRect(0, 0, 1, 1)) { Image = _solidImage, Tint = Opaque(settings.HighlightColor), Visible = false };
            }
            root.Add(nodes.Button);
            root.Add(nodes.Backdrop);
            root.Add(nodes.Cameo);
            foreach (UiNode outline in nodes.Outline) root.Add(outline);
            _slots.Add(nodes);
        }

        // Pre-allocate the whole nine-slice pool before the preview layer so
        // plain tiling can never reorder nodes over the drag rectangle.
        // NineSliceGeometry caps each edge at MaxTilesPerEdge tiles; four
        // corners + four edges bound the pool exactly.
        _frameNodes = new UiNode[4 + 4 * NineSliceGeometry.MaxTilesPerEdge];
        for (int part = 0; part < _frameNodes.Length; part++)
        {
            _frameNodes[part] = new UiNode("mars.unitbar.frame." + F(part), new UiRect(0, 0, 1, 1)) { Image = _solidImage, Visible = false };
            root.Add(_frameNodes[part]);
        }
        _previewFill = new UiNode("mars.overlay.preview.fill", new UiRect(0, 0, 1, 1)) { Image = _solidImage, Visible = false };
        root.Add(_previewFill);
        _previewOutline = new UiNode[4];
        for (int edge = 0; edge < 4; edge++)
        {
            _previewOutline[edge] = new UiNode("mars.overlay.preview.border." + F(edge), new UiRect(0, 0, 1, 1)) { Image = _solidImage, Visible = false };
            root.Add(_previewOutline[edge]);
        }
        _root = root;
    }

    private void UpdateTree(ExtensionUi ui, UnitFilterBarSettings settings, UnitFilterBarLayout layout, IReadOnlyList<UnitFilterBarGroup> groups, HashSet<string> selectedKeys, bool barVisible, BoardingPreviewVisual? preview)
    {
        UiNode root = _root!;
        if (!barVisible)
        {
            _backdrop!.Visible = false;
            foreach (SlotNodes node in _slots)
            {
                node.Button.Visible = false;
                node.Backdrop.Visible = false;
                node.Cameo.Visible = false;
                for (int edge = 0; edge < node.Outline.Length; edge++)
                {
                    node.Outline[edge].Visible = false;
                    node.Outline[edge].Rect = new UiRect(0, 0, 1, 1);
                }
                node.Button.Rect = new UiRect(0, 0, 1, 1);
                node.Backdrop.Rect = new UiRect(0, 0, 1, 1);
                node.Cameo.Rect = new UiRect(0, 0, 1, 1);
            }
            foreach (UiNode node in _frameNodes) node.Visible = false;
            UpdatePreview(preview);
            root.Rect = preview is BoardingPreviewVisual pv ? Rect(new CoreRect(pv.Rect.X, pv.Rect.Y, Math.Max(1, pv.Rect.Width), Math.Max(1, pv.Rect.Height))) : new UiRect(0, 0, 1, 1);
            return;
        }
        root.Rect = Rect(layout.Total);
        _backdrop!.Rect = Rect(layout.Total);
        _backdrop.Visible = true;
        _backdrop.Tint = Opaque(settings.BackgroundColor);

        for (int i = 0; i < _slots.Count && i < layout.Cells.Count; i++)
        {
            SlotNodes node = _slots[i];
            CoreRect cell = layout.Cells[i];
            UiRect rect = Rect(cell);
            bool hasGroup = i < groups.Count;
            bool show = hasGroup || settings.ShowEmptySlots;

            node.Button.Rect = rect;
            node.Button.Visible = hasGroup;
            node.Button.Enabled = hasGroup;
            node.Backdrop.Rect = rect;
            node.Backdrop.Visible = show;
            node.Backdrop.Tint = Opaque(settings.BackgroundColor);
            node.Cameo.Rect = rect;
            node.Cameo.Visible = hasGroup;
            if (!hasGroup)
            {
                node.Cameo.Image = _solidImage;
                node.Cameo.Tint = Opaque(settings.BackgroundColor);
            }

            bool highlight = hasGroup && settings.HighlightSelectedGroups && selectedKeys.Contains(groups[i].GroupKey);
            SetOutline(node.Outline, cell, highlight, settings.HighlightColor);
        }

        UpdateFrame(ui, settings, layout);
        UpdatePreview(preview);
    }

    private void UpdatePreview(BoardingPreviewVisual? preview)
    {
        if (_previewFill == null || _previewOutline.Length != 4) return;
        if (preview is not BoardingPreviewVisual pv || pv.Rect.Width <= 0 || pv.Rect.Height <= 0)
        {
            _previewFill.Visible = false;
            foreach (UiNode node in _previewOutline) node.Visible = false;
            return;
        }
        CoreRect r = new(pv.Rect.X, pv.Rect.Y, pv.Rect.Width, pv.Rect.Height);
        _previewFill.Rect = Rect(r);
        _previewFill.Tint = new UiColor(pv.Fill.R, pv.Fill.G, pv.Fill.B, pv.Fill.A);
        _previewFill.Visible = true;
        UiColor border = new(pv.Border.R, pv.Border.G, pv.Border.B, pv.Border.A);
        int t = Math.Min(1, Math.Min(r.Width, r.Height));
        CoreRect[] edges =
        {
            new(r.X, r.Y, r.Width, t),
            new(r.X, r.Y + r.Height - t, r.Width, t),
            new(r.X, r.Y, t, r.Height),
            new(r.X + r.Width - t, r.Y, t, r.Height),
        };
        for (int i = 0; i < 4; i++)
        {
            _previewOutline[i].Rect = Rect(edges[i]);
            _previewOutline[i].Tint = border;
            _previewOutline[i].Visible = true;
        }
    }

    private static void SetOutline(UiNode[] outline, CoreRect cell, bool visible, UiRgbColor color)
    {
        int t = Math.Min(OutlineThickness, Math.Min(cell.Width, cell.Height));
        CoreRect[] rects =
        {
            new(cell.X, cell.Y, cell.Width, t),
            new(cell.X, cell.Y + cell.Height - t, cell.Width, t),
            new(cell.X, cell.Y, t, cell.Height),
            new(cell.X + cell.Width - t, cell.Y, t, cell.Height),
        };
        for (int i = 0; i < outline.Length; i++)
        {
            outline[i].Visible = visible;
            outline[i].Rect = Rect(rects[i]);
            outline[i].Tint = Opaque(color);
        }
    }

    private bool TryFrameInfo(ExtensionUi ui, UiImage image, out UiImageInfo info)
    {
        info = default;
        if (image.IsNone) return false;
        return ui.TryGetImageInfo(image, out info);
    }

    private static bool IsPendingStatus(UiImageStatus status)
        => status == UiImageStatus.Pending;

    private void UpdateFrame(ExtensionUi ui, UnitFilterBarSettings settings, UnitFilterBarLayout layout)
    {
        bool ready = false;
        if (_frameRequested)
        {
            // The configured retail asset wins; only an unavailable primary
            // (Missing/Failed/Unsupported/Invalid/Limit) uses Mars' own GPL
            // fallback frame. Pending waits for the host's resolution pass.
            UiImage chosen = UiImage.None;
            UiImageInfo info = default;
            bool primaryInfo = TryFrameInfo(ui, _frameImage, out UiImageInfo primary);
            if (primaryInfo && primary.Found)
            {
                chosen = _frameImage;
                info = primary;
            }
            else if (_frameFallbackRequested)
            {
                if (TryFrameInfo(ui, _fallbackFrameImage, out UiImageInfo fallback) && fallback.Found)
                {
                    chosen = _fallbackFrameImage;
                    info = fallback;
                }
            }

            if (!chosen.IsNone && info.Found && info.Width > 0 && info.Height > 0)
            {
                var dest = new CoreRect(layout.Total.X, layout.Total.Y, layout.Total.Width, layout.Total.Height);
                IReadOnlyList<NineSlicePlacement> parts = NineSliceGeometry.Compute(dest, info.Width, info.Height, settings.BorderWidth);
                if (parts.Count > 0 && parts.Count <= _frameNodes.Length)
                {
                    for (int i = 0; i < _frameNodes.Length; i++) _frameNodes[i].Visible = false;
                    for (int i = 0; i < parts.Count; i++)
                    {
                        NineSlicePlacement p = parts[i];
                        UiNode node = _frameNodes[i];
                        node.Image = chosen;
                        node.Rect = Rect(p.Destination);
                        node.SourceRect = new SdkRect(p.Source.X, p.Source.Y, p.Source.Width, p.Source.Height);
                        node.Visible = true;
                    }
                    ready = true;
                }
            }
        }
        if (!ready)
        {
            foreach (UiNode node in _frameNodes) node.Visible = false;
            // Make the host resolve the next candidate: a visible Image node
            // must name it before UiBridge reports status. Show the raw picture
            // (no SourceRect) until Ready, then the slices take over. Probe the
            // primary while it is Pending; after a terminal non-Ready answer,
            // probe the fallback so its status becomes known as well.
            if (_frameRequested && _frameNodes.Length > 0)
            {
                UiImage probe = UiImage.None;
                bool primaryInfo = TryFrameInfo(ui, _frameImage, out UiImageInfo primary);
                if (!primaryInfo || IsPendingStatus(primary.Status))
                {
                    probe = _frameImage;
                }
                else if (_frameFallbackRequested)
                {
                    probe = _fallbackFrameImage;
                }
                if (!probe.IsNone)
                {
                    _frameNodes[0].Image = probe;
                    _frameNodes[0].SourceRect = null;
                    _frameNodes[0].Rect = Rect(layout.Total);
                    _frameNodes[0].Visible = true;
                }
            }
        }
    }

    private void OnSlotClick(int index)
    {
        var ctx = _context;
        var settings = _settings;
        var presenter = _presenter;
        if (ctx == null || settings == null || presenter == null || index < 0 || index >= presenter.Groups.Count) return;
        UnitFilterBarGroup group = presenter.Groups[index];
        IReadOnlyList<ulong> handles = UnitFilterBarCore.SelectDeselectHandles(_lastSelected, group.GroupKey, settings);
        if (handles.Count == 0)
        {
            Emit("kind=click slot=" + F(index) + " group=" + Clean(group.GroupKey) + " handles=0 status=NoChange");
            return;
        }
        var ids = new ulong[handles.Count];
        for (int i = 0; i < ids.Length; i++) ids[i] = handles[i];
        LocalSelectionReceipt receipt = ctx.Selection.Remove(ids);
        Emit("kind=click slot=" + F(index) + " group=" + Clean(group.GroupKey) + " handles=" + F(ids.Length) +
            " status=" + receipt.Status + " reason=" + receipt.Reason + " sequence=" + U(receipt.Sequence) +
            " epoch=" + U(receipt.Epoch) + " revision=" + U(receipt.Revision));
    }

    private static UiRect Rect(CoreRect r) => new(r.X, r.Y, r.Width, r.Height);
    private static UiColor Opaque(UiRgbColor c) => new(c.R, c.G, c.B, 255);
}
