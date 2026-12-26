// Mars C1 集成检查：不启动游戏宿主，在进程内用假的 OreoHostApi（模拟引擎最终合并
// category-4 功能 INI 存储）构造真实的 SDK ExtensionContext，再驱动真实的
// MarsFeatureIniSource / MarsFeatureConfigCache<T> / UiSettingsLoader。
// 证明的是 SDK 托管读取层 + Mars 适配层/缓存/加载器的行为（节映射、Found/Empty/Missing、
// 宿主错误失败关闭、非法值定位、代际失效与失败不缓存）；不证明引擎真实读写、组件注册、
// 渲染、输入、命令或联机行为。
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;

namespace Mars.UI.IntegrationChecks;

internal static unsafe class Program
{
    private const string UnitLogical = "Mars.UI.UnitFilterBar";
    private const string SelectionLogical = "Mars.UI.SelectionHighlight";
    private const string BatchLogical = "Mars.UI.BatchBoarding";
    private const string UnitPhysical = "Oreo.Extensions.Mars.UI.UnitFilterBar";
    private const string SelectionPhysical = "Oreo.Extensions.Mars.UI.SelectionHighlight";
    private const string BatchPhysical = "Oreo.Extensions.Mars.UI.BatchBoarding";
    private const uint FeatureIniCategory = 4;

    private static readonly IntPtr FakeCtx = (IntPtr)0x5EED;
    private static readonly Dictionary<(ulong SectionHash, string Key), string> Store = new();
    private static readonly List<(uint Category, ulong SectionHash, string Key)> IniCalls = new();
    private static OreoHostApi* _host;
    private static ExtensionContext _context = null!;
    private static int _iniFailure;
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        Console.WriteLine("mars ui integration checks (real Mars.UI + local preview.3 SDK over an in-process fake host; no game host)");
        StartHost();
        try
        {
            _context = new ExtensionContext(_host);
            RunAdapterChecks();
            RunCacheChecks();
        }
        finally
        {
            FreeHost();
        }
        Console.WriteLine($"mars ui integration checks: {_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    // ---------- adapter over the real SDK final-merged feature INI reader ----------

    private static void RunAdapterChecks()
    {
        Check("adapter: maps logical Mars.UI.* to physical Oreo.Extensions.Mars.UI.* and returns Found raw verbatim", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RawSample", "  padded raw value  ");
            var source = new MarsFeatureIniSource(_context);
            True(ReferenceEquals(source.Context, _context), "Context exposes the bound ExtensionContext");
            Eq("Mars.UI.", MarsFeatureIniSource.LogicalSectionPrefix, "logical prefix constant");
            Eq("Oreo.Extensions.Mars.UI.", MarsFeatureIniSource.PhysicalSectionPrefix, "physical prefix constant");
            Eq(MarsFeatureIniSource.PhysicalSectionPrefix, MarsFeatureIniSource.SdkSectionPrefix + MarsFeatureIniSource.LogicalSectionPrefix, "physical prefix composition");
            Eq(UnitPhysical, MarsFeatureIniSource.ToPhysicalSection(UnitLogical), "unit section mapping");
            Eq(SelectionPhysical, MarsFeatureIniSource.ToPhysicalSection(SelectionLogical), "selection section mapping");
            Eq(BatchPhysical, MarsFeatureIniSource.ToPhysicalSection(BatchLogical), "batch section mapping");
            True(source.TryGetValue(SelectionLogical, "Enabled", out string? raw), "Enabled is present");
            Eq("no", raw, "Enabled raw value");
            True(source.TryGetValue(SelectionLogical, "RawSample", out string? rawSample), "RawSample is present");
            Eq("  padded raw value  ", rawSample, "adapter returns the raw text verbatim (no trimming/case folding)");
            Eq(4, IniCalls.Count, "two host calls per non-empty Found value (length probe + read)");
            ulong expectedHash = ExtensionContext.FeatureSectionHash(SelectionPhysical);
            foreach ((uint category, ulong sectionHash, string key) in IniCalls)
            {
                Eq(FeatureIniCategory, category, "typed feature INI category 4");
                Eq(expectedHash, sectionHash, "section hash targets the physical Oreo.Extensions.Mars.UI.* section");
                True(key.Length > 0, "SDK forwards a non-empty key spelling (engine matches keys ASCII case-insensitively)");
            }
            Eq("Enabled", IniCalls[0].Key, "first host lookup key keeps loader spelling");
            Eq("RawSample", IniCalls[2].Key, "second host lookup key keeps adapter/loader spelling");
        });

        Check("adapter: preserves Missing vs explicit Empty vs Found and feeds the pure loaders correctly", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", ""); // explicit Key= -> SDK Empty -> adapter true+""
            Put(UnitPhysical, "FrameAsset", "");             // explicit empty string for a string key
            var source = new MarsFeatureIniSource(_context);
            True(source.TryGetValue(SelectionLogical, "Enabled", out string? found) && found == "no", "Found -> true with raw value");
            True(source.TryGetValue(SelectionLogical, "RiseMilliseconds", out string? empty) && empty == string.Empty, "Empty -> true with empty raw string, not missing");
            True(!source.TryGetValue(SelectionLogical, "FadeMilliseconds", out string? missing) && missing == null, "Missing key -> false/null");
            True(!source.TryGetValue(BatchLogical, "Enabled", out string? missingSection) && missingSection == null, "Missing section -> false/null");
            SelectionHighlightSettings selection = UiSettingsLoader.LoadSelectionHighlight(source);
            var selectionDefaults = new SelectionHighlightSettings();
            Eq(false, selection.Enabled, "Found Enabled=no overrides the default");
            Eq(selectionDefaults.RiseMilliseconds, selection.RiseMilliseconds, "explicit empty integer key follows the loader's documented default policy");
            Eq(selectionDefaults.FadeMilliseconds, selection.FadeMilliseconds, "missing integer key uses default");
            UnitFilterBarSettings unit = UiSettingsLoader.LoadUnitFilterBar(source);
            var unitDefaults = new UnitFilterBarSettings();
            Eq(string.Empty, unit.FrameAsset, "explicit empty string reaches the loader as empty rather than the default asset");
            Eq(unitDefaults.MissingCameoAsset, unit.MissingCameoAsset, "missing string key keeps the default");
            True(unit.Validate(out _), "loaded unit settings valid");
        });

        Check("adapter+cache: all three pure loaders map every key from physical sections", () =>
        {
            ResetStore();
            Put(UnitPhysical, "Enabled", "no");
            Put(UnitPhysical, "Columns", "2");
            Put(UnitPhysical, "Rows", "4");
            Put(UnitPhysical, "CellWidth", "80");
            Put(UnitPhysical, "CellHeight", "52");
            Put(UnitPhysical, "CellGap", "3");
            Put(UnitPhysical, "BorderWidth", "4");
            Put(UnitPhysical, "FrameAsset", "custom.pcx");
            Put(UnitPhysical, "LeftOffset", "12");
            Put(UnitPhysical, "BottomMargin", "16");
            Put(UnitPhysical, "ShowEmptySlots", "no");
            Put(UnitPhysical, "HideInsignificant", "no");
            Put(UnitPhysical, "HideDontScore", "no");
            Put(UnitPhysical, "BackgroundColor", "1, 2, 3");
            Put(UnitPhysical, "HighlightColor", "250,240,10");
            Put(UnitPhysical, "HighlightSelectedGroups", "false");
            Put(UnitPhysical, "MissingCameoAsset", "other.pcx");

            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            Put(SelectionPhysical, "FadeMilliseconds", "300");
            Put(SelectionPhysical, "PeakPercent", "60");
            Put(SelectionPhysical, "MaxIntensity", "1800");
            Put(SelectionPhysical, "PeakExtraIntensity", "500");
            Put(SelectionPhysical, "StrengthScale", "2000");
            Put(SelectionPhysical, "ApplyToInfantry", "no");
            Put(SelectionPhysical, "ApplyToVehicles", "no");
            Put(SelectionPhysical, "ApplyToAircraft", "no");
            Put(SelectionPhysical, "ApplyToBuildings", "no");
            Put(SelectionPhysical, "ApplyToBuildingAnims", "no");
            Put(SelectionPhysical, "SuppressCloaked", "no");
            Put(SelectionPhysical, "SuppressForceShield", "no");
            Put(SelectionPhysical, "SuppressIronCurtain", "no");

            Put(BatchPhysical, "Enabled", "no");
            Put(BatchPhysical, "LongPressMilliseconds", "500");
            Put(BatchPhysical, "DragDeadzonePixels", "0");
            Put(BatchPhysical, "AllocationMode", "fillfirst");
            Put(BatchPhysical, "OwnCarriersOnly", "no");
            Put(BatchPhysical, "IncludeGroundCarriers", "no");
            Put(BatchPhysical, "IncludeAirCarriers", "no");
            Put(BatchPhysical, "IncludeNavalCarriers", "no");
            Put(BatchPhysical, "IncludeBuildingCarriers", "yes");
            Put(BatchPhysical, "ShowRangePreview", "no");
            Put(BatchPhysical, "PreviewFillColor", "10, 20, 30, 40");
            Put(BatchPhysical, "PreviewBorderColor", "200,210,220,230");
            Put(BatchPhysical, "CancelOnRightClick", "no");

            var source = new MarsFeatureIniSource(_context);
            var unitCache = new MarsFeatureConfigCache<UnitFilterBarSettings>(UiSettingsLoader.LoadUnitFilterBar);
            var selectionCache = new MarsFeatureConfigCache<SelectionHighlightSettings>(UiSettingsLoader.LoadSelectionHighlight);
            var batchCache = new MarsFeatureConfigCache<BatchBoardingSettings>(UiSettingsLoader.LoadBatchBoarding);
            UnitFilterBarSettings unit = unitCache.Get(source);
            SelectionHighlightSettings selection = selectionCache.Get(source);
            BatchBoardingSettings batch = batchCache.Get(source);
            Eq(new UnitFilterBarSettings
            {
                Enabled = false,
                Columns = 2,
                Rows = 4,
                CellWidth = 80,
                CellHeight = 52,
                CellGap = 3,
                BorderWidth = 4,
                FrameAsset = "custom.pcx",
                LeftOffset = 12,
                BottomMargin = 16,
                ShowEmptySlots = false,
                HideInsignificant = false,
                HideDontScore = false,
                BackgroundColor = new UiRgbColor(1, 2, 3),
                HighlightColor = new UiRgbColor(250, 240, 10),
                HighlightSelectedGroups = false,
                MissingCameoAsset = "other.pcx",
            }, unit, "all UnitFilterBar keys");
            Eq(new SelectionHighlightSettings
            {
                Enabled = false,
                RiseMilliseconds = 80,
                FadeMilliseconds = 300,
                PeakPercent = 60,
                MaxIntensity = 1800,
                PeakExtraIntensity = 500,
                StrengthScale = 2000,
                ApplyToInfantry = false,
                ApplyToVehicles = false,
                ApplyToAircraft = false,
                ApplyToBuildings = false,
                ApplyToBuildingAnims = false,
                SuppressCloaked = false,
                SuppressForceShield = false,
                SuppressIronCurtain = false,
            }, selection, "all SelectionHighlight keys");
            Eq(new BatchBoardingSettings
            {
                Enabled = false,
                LongPressMilliseconds = 500,
                DragDeadzonePixels = 0,
                AllocationMode = BoardingAllocationMode.FillFirst,
                OwnCarriersOnly = false,
                IncludeGroundCarriers = false,
                IncludeAirCarriers = false,
                IncludeNavalCarriers = false,
                IncludeBuildingCarriers = true,
                ShowRangePreview = false,
                PreviewFillColor = new UiRgbaColor(10, 20, 30, 40),
                PreviewBorderColor = new UiRgbaColor(200, 210, 220, 230),
                CancelOnRightClick = false,
            }, batch, "all BatchBoarding keys");
            True(unit.Validate(out _) && selection.Validate(out _) && batch.Validate(out _), "all loaded settings validate");
            True(unitCache.IsCurrent && selectionCache.IsCurrent && batchCache.IsCurrent, "all three caches current");
        });

        Check("adapter+cache: physical docs/ini/mars.example.ini drives the real channel to exact code defaults", () =>
        {
            ResetStore();
            string path = Path.Combine(AppContext.BaseDirectory, "mars.example.ini");
            True(File.Exists(path), "copied template exists at " + path);
            var sections = new HashSet<string>(StringComparer.Ordinal);
            string? section = null;
            int keys = 0;
            foreach (string line in File.ReadAllLines(path))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed[0] == ';' || trimmed[0] == '#') continue;
                if (trimmed[0] == '[')
                {
                    True(trimmed[^1] == ']', "template section header closed: " + trimmed);
                    section = trimmed[1..^1];
                    True(section.StartsWith(MarsFeatureIniSource.PhysicalSectionPrefix, StringComparison.Ordinal), "template authors engine-readable physical section: " + section);
                    sections.Add(section);
                    continue;
                }
                int equals = trimmed.IndexOf('=');
                True(section != null && equals > 0, "template key=value inside a physical section: " + trimmed);
                string key = trimmed[..equals].Trim();
                string value = trimmed[(equals + 1)..].Trim();
                True(key.Length > 0, "template key non-empty");
                Put(section!, key, value);
                keys++;
            }
            Eq(3, sections.Count, "template authors exactly three physical sections");
            True(sections.Contains(UnitPhysical) && sections.Contains(SelectionPhysical) && sections.Contains(BatchPhysical), "template sections are the three Oreo.Extensions.Mars.UI.* names");
            True(keys >= 40, "template carries the full key set; got " + keys);
            var source = new MarsFeatureIniSource(_context);
            var unitCache = new MarsFeatureConfigCache<UnitFilterBarSettings>(UiSettingsLoader.LoadUnitFilterBar);
            var selectionCache = new MarsFeatureConfigCache<SelectionHighlightSettings>(UiSettingsLoader.LoadSelectionHighlight);
            var batchCache = new MarsFeatureConfigCache<BatchBoardingSettings>(UiSettingsLoader.LoadBatchBoarding);
            Eq(new UnitFilterBarSettings(), unitCache.Get(source), "template UnitFilterBar equals code defaults");
            Eq(new SelectionHighlightSettings(), selectionCache.Get(source), "template SelectionHighlight equals code defaults");
            Eq(new BatchBoardingSettings(), batchCache.Get(source), "template BatchBoarding equals code defaults");
            True(source.TryGetValue(UnitLogical, "Enabled", out string? enabled) && enabled == "true", "template values are visible through the runtime adapter");
            True(IniCalls.Exists(c => c.Category == FeatureIniCategory && c.SectionHash == ExtensionContext.FeatureSectionHash(UnitPhysical) && c.Key == "Enabled"), "host observed physical UnitFilterBar lookup");
        });

        Check("adapter: invalid scalar/range/enum/cross-key values throw MarsConfigException locating logical section/key/raw", () =>
        {
            var source = new MarsFeatureIniSource(_context);

            ResetStore();
            Put(SelectionPhysical, "RiseMilliseconds", "0");
            MarsConfigException ex = Throws<MarsConfigException>(() => UiSettingsLoader.LoadSelectionHighlight(source));
            Eq(SelectionLogical, ex.Section, "logical section on range failure");
            Eq("RiseMilliseconds", ex.Key, "key on range failure");
            Eq("0", ex.RawValue, "raw on range failure");
            True(ex.Reason.Contains("outside the allowed range", StringComparison.Ordinal), "reason explains the range: " + ex.Reason);
            True(ex.Message.Contains("[Mars.UI.SelectionHighlight]", StringComparison.Ordinal), "message locates logical section");

            ResetStore();
            Put(SelectionPhysical, "ApplyToInfantry", "maybe");
            ex = Throws<MarsConfigException>(() => UiSettingsLoader.LoadSelectionHighlight(source));
            Eq(SelectionLogical, ex.Section, "logical section on bool failure");
            Eq("ApplyToInfantry", ex.Key, "key on bool failure");
            Eq("maybe", ex.RawValue, "raw on bool failure");
            True(ex.Reason.Contains("expected a boolean", StringComparison.Ordinal), "reason explains the boolean: " + ex.Reason);

            ResetStore();
            Put(UnitPhysical, "Columns", "3");
            Put(UnitPhysical, "Rows", "4");
            ex = Throws<MarsConfigException>(() => UiSettingsLoader.LoadUnitFilterBar(source));
            Eq(UnitLogical, ex.Section, "logical section on cross-key failure");
            Eq("Columns/Rows", ex.Key, "cross-key name");
            Eq("3,4", ex.RawValue, "cross-key raw");
            True(ex.Reason.Contains("Columns*Rows", StringComparison.Ordinal), "reason explains cross-key constraint: " + ex.Reason);

            ResetStore();
            Put(BatchPhysical, "AllocationMode", "Nearest");
            ex = Throws<MarsConfigException>(() => UiSettingsLoader.LoadBatchBoarding(source));
            Eq(BatchLogical, ex.Section, "logical section on enum failure");
            Eq("AllocationMode", ex.Key, "key on enum failure");
            Eq("Nearest", ex.RawValue, "raw on enum failure");
            True(ex.Reason.Contains("expected one of", StringComparison.Ordinal), "reason lists accepted enum values: " + ex.Reason);
        });

        Check("adapter: every non-Missing host status is fail-closed (never defaults / partial config)", () =>
        {
            var source = new MarsFeatureIniSource(_context);
            var statuses = new (int Code, string Name)[]
            {
                (-1, "InvalidArgument"),
                (-2, "RulesUnavailable"),
                (-7, "AccessRefused"),
                (-99, "HostError"),
            };
            foreach ((int code, string name) in statuses)
            {
                ResetStore();
                _iniFailure = code;
                MarsConfigException ex = Throws<MarsConfigException>(() => source.TryGetValue(SelectionLogical, "Enabled", out _));
                Eq(SelectionLogical, ex.Section, name + " logical section");
                Eq("Enabled", ex.Key, name + " key");
                True(ex.RawValue == null, name + " raw value not fabricated");
                True(ex.Reason.Contains(name, StringComparison.Ordinal), $"{name} reported in reason: {ex.Reason}");
                Eq(1, IniCalls.Count, name + " host called once (failure not retried as lookup)");
            }

            ResetStore();
            _iniFailure = -2;
            MarsConfigException loadEx = Throws<MarsConfigException>(() => UiSettingsLoader.LoadSelectionHighlight(source));
            Eq(SelectionLogical, loadEx.Section, "loader-level RulesUnavailable section");
            True(loadEx.Reason.Contains("RulesUnavailable", StringComparison.Ordinal), "loader-level reason names RulesUnavailable");
            Eq(1, IniCalls.Count, "loader stops at first host failure; no key-by-key default fallback");

            // HostUnavailable: present host but null IniValue callback (older host / callback absent).
            ResetStore();
            var savedIniValue = _host->IniValue;
            try
            {
                _host->IniValue = null;
                MarsConfigException hostEx = Throws<MarsConfigException>(() => UiSettingsLoader.LoadUnitFilterBar(source));
                Eq(UnitLogical, hostEx.Section, "HostUnavailable logical section");
                True(hostEx.Reason.Contains("HostUnavailable", StringComparison.Ordinal), "HostUnavailable reason: " + hostEx.Reason);
                Eq(0, IniCalls.Count, "no callback invoked when host lacks IniValue");
            }
            finally
            {
                _host->IniValue = savedIniValue;
            }

            // Empty key: SDK rejects it as InvalidArgument without calling the host; adapter fails closed.
            ResetStore();
            MarsConfigException keyEx = Throws<MarsConfigException>(() => source.TryGetValue(SelectionLogical, "", out _));
            Eq(SelectionLogical, keyEx.Section, "empty-key logical section");
            Eq("", keyEx.Key, "empty key preserved in diagnostic");
            True(keyEx.Reason.Contains("InvalidArgument", StringComparison.Ordinal), "empty key reason names InvalidArgument: " + keyEx.Reason);
            Eq(0, IniCalls.Count, "no host call for empty key");
        });

        Check("adapter: invalid/null arguments are rejected before any host access", () =>
        {
            ResetStore();
            var source = new MarsFeatureIniSource(_context);
            string[] badSections =
            {
                "",
                "Mars.UI.",
                "Mars.UI",
                "mars.ui.SelectionHighlight",
                "MARS.UI.SelectionHighlight",
                "Oreo.Extensions.Mars.UI.SelectionHighlight",
                "Other.UI.Feature",
            };
            foreach (string bad in badSections)
            {
                MarsConfigException ex = Throws<MarsConfigException>(() => MarsFeatureIniSource.ToPhysicalSection(bad));
                Eq(bad, ex.Section, "rejected section preserved");
                Eq("<section>", ex.Key, "section-level diagnostic key");
                True(ex.RawValue == null, "no raw value for invalid section");
                True(ex.Reason.Contains("logical", StringComparison.Ordinal), "reason explains logical section contract: " + ex.Reason);
                MarsConfigException readEx = Throws<MarsConfigException>(() => source.TryGetValue(bad, "Enabled", out _));
                Eq(bad, readEx.Section, "TryGetValue rejects invalid section");
            }
            Eq(0, IniCalls.Count, "invalid section names never reach the host");
            Throws<ArgumentNullException>(() => MarsFeatureIniSource.ToPhysicalSection(null!));
            Throws<ArgumentNullException>(() => new MarsFeatureIniSource(null!));
            Throws<ArgumentNullException>(() => source.TryGetValue(SelectionLogical, null!, out _));
            Throws<ArgumentNullException>(() => new MarsFeatureConfigCache<SelectionHighlightSettings>(null!));
            Throws<ArgumentNullException>(() => new MarsFeatureConfigCache<SelectionHighlightSettings>(UiSettingsLoader.LoadSelectionHighlight).Get(null!));
            Eq(0, IniCalls.Count, "null arguments never reach the host");
        });
    }

    // ---------- epoch-aware parsed-configuration cache ----------

    private static void RunCacheChecks()
    {
        Check("cache: same generation reuses parsed settings with zero extra host reads (no implicit hot reload)", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            True(!cache.IsCurrent, "fresh cache is not current");
            Eq(default(OreoFeatureConfigSnapshot), cache.Snapshot, "fresh cache snapshot is default");
            SelectionHighlightSettings first = cache.Get(source);
            Eq(1, loads, "first Get loads once");
            Eq(false, first.Enabled, "Enabled=no loaded");
            Eq(80, first.RiseMilliseconds, "RiseMilliseconds=80 loaded");
            True(cache.IsCurrent, "cache current after load");
            OreoFeatureConfigSnapshot snapshot = cache.Snapshot;
            Eq(OreoFeatureConfigEpoch.Generation, snapshot.Generation, "snapshot captured current generation");
            True(snapshot.IsCurrent, "snapshot reports current");
            int callsAfterFirst = IniCalls.Count;
            True(callsAfterFirst > 0, "initial load performed host reads");

            SelectionHighlightSettings second = cache.Get(source);
            True(ReferenceEquals(first, second), "second Get returns the same parsed instance");
            Eq(1, loads, "second Get does not invoke loader");
            Eq(callsAfterFirst, IniCalls.Count, "second Get performs no host reads");
            Eq(snapshot, cache.Snapshot, "cached snapshot unchanged");

            // 修改假存储但不推进代际：缓存按代际复用，不声称规则热重载。
            Put(SelectionPhysical, "Enabled", "yes");
            Put(SelectionPhysical, "RiseMilliseconds", "222");
            SelectionHighlightSettings third = cache.Get(source);
            True(ReferenceEquals(first, third), "same-generation Get still returns cached instance after store mutation");
            Eq(1, loads, "no reload without epoch advance");
            Eq(false, third.Enabled, "old generation value not silently hot-reloaded");
            Eq(80, third.RiseMilliseconds, "old generation numeric value not silently hot-reloaded");
            Eq(callsAfterFirst, IniCalls.Count, "no host reads for cached Get");
        });

        Check("cache: fresh scenario epoch invalidates and re-reads changed final rules once", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            SelectionHighlightSettings before = cache.Get(source);
            Eq(false, before.Enabled, "scenario A Enabled");
            Eq(80, before.RiseMilliseconds, "scenario A Rise");

            Put(SelectionPhysical, "Enabled", "yes");
            Put(SelectionPhysical, "RiseMilliseconds", "95");
            long generationBefore = OreoFeatureConfigEpoch.Generation;
            // 测试进程直接模拟生成运行时转发引擎场景 epoch 通知（SDK 自己的生成运行时测试覆盖转发本身）。
            OreoFeatureConfigEpoch.OnScenarioEpoch(8601UL, restore: false);
            Eq(generationBefore + 1, OreoFeatureConfigEpoch.Generation, "ScenarioChanged advances generation by one");
            Eq(OreoFeatureConfigChangeKind.ScenarioChanged, OreoFeatureConfigEpoch.ChangeKind, "change kind ScenarioChanged");
            Eq(8601UL, OreoFeatureConfigEpoch.ScenarioEpoch, "scenario epoch recorded");
            True(!cache.IsCurrent, "cache stale after fresh scenario epoch");
            int callsBeforeReload = IniCalls.Count;
            SelectionHighlightSettings after = cache.Get(source);
            Eq(2, loads, "fresh scenario triggers exactly one reload on next Get");
            Eq(true, after.Enabled, "new scenario Enabled=yes observed");
            Eq(95, after.RiseMilliseconds, "new scenario Rise=95 observed");
            True(!ReferenceEquals(before, after), "new parsed instance for new generation");
            True(cache.IsCurrent, "cache current after reload");
            True(IniCalls.Count > callsBeforeReload, "reload re-read through SDK host channel");
            OreoFeatureConfigSnapshot snapshot = cache.Snapshot;
            Eq(generationBefore + 1, snapshot.Generation, "cached snapshot generation");
            Eq(8601UL, snapshot.ScenarioEpoch, "cached snapshot scenario epoch");
            Eq(OreoFeatureConfigChangeKind.ScenarioChanged, snapshot.ChangeKind, "cached snapshot change kind");
            True(!snapshot.IsRestore, "fresh scenario snapshot is not restore");
            int callsAfterReload = IniCalls.Count;
            True(ReferenceEquals(after, cache.Get(source)), "next Get within new generation reuses new value");
            Eq(2, loads, "no further reload within new generation");
            Eq(callsAfterReload, IniCalls.Count, "no further host reads within new generation");
        });

        Check("cache: snapshot restore epoch conservatively invalidates and re-reads loaded rules", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            cache.Get(source);
            Eq(1, loads, "initial load");
            Put(SelectionPhysical, "Enabled", "yes");
            Put(SelectionPhysical, "RiseMilliseconds", "97");
            long generationBefore = OreoFeatureConfigEpoch.Generation;
            OreoFeatureConfigEpoch.OnScenarioEpoch(8602UL, restore: true);
            Eq(generationBefore + 1, OreoFeatureConfigEpoch.Generation, "ScenarioRestored advances generation by one");
            Eq(OreoFeatureConfigChangeKind.ScenarioRestored, OreoFeatureConfigEpoch.ChangeKind, "change kind ScenarioRestored");
            Eq(8602UL, OreoFeatureConfigEpoch.ScenarioEpoch, "restore scenario epoch recorded");
            True(!cache.IsCurrent, "restore epoch also marks cache stale");
            SelectionHighlightSettings reloaded = cache.Get(source);
            Eq(2, loads, "restore epoch re-reads once at next Get");
            Eq(true, reloaded.Enabled, "re-read sees rules currently loaded by host");
            Eq(97, reloaded.RiseMilliseconds, "re-read numeric");
            True(cache.IsCurrent, "cache current after restore re-read");
            True(cache.Snapshot.IsRestore, "snapshot distinguishes restore");
            Eq(OreoFeatureConfigChangeKind.ScenarioRestored, cache.Snapshot.ChangeKind, "snapshot change kind restored");
            Eq(8602UL, cache.Snapshot.ScenarioEpoch, "snapshot restore epoch");
        });

        Check("cache: explicit OreoFeatureConfigEpoch.Invalidate() and cache.Invalidate() force reload", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            cache.Get(source);
            Eq(1, loads, "initial load");
            Put(SelectionPhysical, "Enabled", "yes");
            long generationBefore = OreoFeatureConfigEpoch.Generation;
            long advanced = OreoFeatureConfigEpoch.Invalidate();
            Eq(generationBefore + 1, advanced, "explicit Invalidate advances generation");
            Eq(advanced, OreoFeatureConfigEpoch.Generation, "Generation mirrors Invalidate result");
            Eq(OreoFeatureConfigChangeKind.Invalidated, OreoFeatureConfigEpoch.ChangeKind, "change kind Invalidated");
            True(!cache.IsCurrent, "cache stale after explicit epoch invalidation");
            SelectionHighlightSettings second = cache.Get(source);
            Eq(2, loads, "Get reloads after epoch invalidation");
            Eq(true, second.Enabled, "reloaded Enabled=yes");
            True(cache.IsCurrent, "cache current after reload");
            True(!cache.Snapshot.IsRestore, "explicit invalidation snapshot is not restore");
            Eq(OreoFeatureConfigChangeKind.Invalidated, cache.Snapshot.ChangeKind, "snapshot records explicit invalidation");

            Put(SelectionPhysical, "Enabled", "no");
            True(cache.IsCurrent, "cache still current before local Invalidate()");
            cache.Invalidate();
            True(!cache.IsCurrent, "cache.Invalidate() clears cached value");
            Eq(default(OreoFeatureConfigSnapshot), cache.Snapshot, "cache.Invalidate() resets snapshot");
            SelectionHighlightSettings third = cache.Get(source);
            Eq(3, loads, "Get reloads after cache.Invalidate()");
            Eq(false, third.Enabled, "reloaded Enabled=no");
            True(cache.IsCurrent, "cache current again");
        });

        Check("cache: runtime lifecycle transitions (Initialized/Reinitialized/Shutdown/re-Initialize) invalidate", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            cache.Get(source);
            Eq(1, loads, "initial load");
            Put(SelectionPhysical, "Enabled", "yes");
            Put(SelectionPhysical, "RiseMilliseconds", "85");

            long generation = OreoFeatureConfigEpoch.Generation;
            OreoFeatureConfigEpoch.OnRuntimeInitialized();
            Eq(generation + 1, OreoFeatureConfigEpoch.Generation, "Initialized advances generation");
            Eq(OreoFeatureConfigChangeKind.Initialized, OreoFeatureConfigEpoch.ChangeKind, "Initialized kind");
            True(!cache.IsCurrent, "cache stale after runtime Initialized");
            SelectionHighlightSettings afterInit = cache.Get(source);
            Eq(2, loads, "reload after Initialized");
            Eq(true, afterInit.Enabled, "Initialized reload Enabled=yes");
            Eq(85, afterInit.RiseMilliseconds, "Initialized reload Rise=85");
            Eq(OreoFeatureConfigChangeKind.Initialized, cache.Snapshot.ChangeKind, "snapshot records Initialized");
            Eq(generation + 1, cache.Snapshot.Generation, "snapshot generation after Initialized");

            OreoFeatureConfigEpoch.OnRuntimeReinitialized();
            Eq(generation + 2, OreoFeatureConfigEpoch.Generation, "Reinitialized advances generation");
            Eq(OreoFeatureConfigChangeKind.Reinitialized, OreoFeatureConfigEpoch.ChangeKind, "Reinitialized kind");
            True(!cache.IsCurrent, "cache stale after Reinitialized");
            SelectionHighlightSettings afterReinit = cache.Get(source);
            Eq(3, loads, "reload after Reinitialized");
            Eq(true, afterReinit.Enabled, "Reinitialized reload Enabled=yes");
            Eq(OreoFeatureConfigChangeKind.Reinitialized, cache.Snapshot.ChangeKind, "snapshot records Reinitialized");

            Put(SelectionPhysical, "RiseMilliseconds", "99");
            OreoFeatureConfigEpoch.OnRuntimeShutdown();
            Eq(generation + 3, OreoFeatureConfigEpoch.Generation, "Shutdown advances generation");
            Eq(OreoFeatureConfigChangeKind.Shutdown, OreoFeatureConfigEpoch.ChangeKind, "Shutdown kind");
            Eq(0UL, OreoFeatureConfigEpoch.ScenarioEpoch, "scenario epoch resets after last runtime shuts down");
            True(!cache.IsCurrent, "cache stale after Shutdown");
            SelectionHighlightSettings afterShutdown = cache.Get(source);
            Eq(4, loads, "reload after Shutdown");
            Eq(99, afterShutdown.RiseMilliseconds, "post-Shutdown reload Rise=99");
            Eq(OreoFeatureConfigChangeKind.Shutdown, cache.Snapshot.ChangeKind, "snapshot records Shutdown");

            Put(SelectionPhysical, "RiseMilliseconds", "105");
            OreoFeatureConfigEpoch.OnRuntimeInitialized();
            Eq(generation + 4, OreoFeatureConfigEpoch.Generation, "second runtime Initialize advances generation");
            Eq(OreoFeatureConfigChangeKind.Initialized, OreoFeatureConfigEpoch.ChangeKind, "second runtime Initialized kind");
            True(!cache.IsCurrent, "previous runtime value stale for the new runtime");
            SelectionHighlightSettings afterNewRuntime = cache.Get(source);
            Eq(5, loads, "reload for new runtime generation");
            Eq(105, afterNewRuntime.RiseMilliseconds, "new runtime reload Rise=105");
            Eq(OreoFeatureConfigChangeKind.Initialized, cache.Snapshot.ChangeKind, "new runtime snapshot records Initialized");
            Eq(generation + 4, cache.Snapshot.Generation, "new runtime snapshot generation");

            OreoFeatureConfigEpoch.OnRuntimeShutdown();
            Eq(generation + 5, OreoFeatureConfigEpoch.Generation, "final Shutdown advances generation");
            Eq(OreoFeatureConfigChangeKind.Shutdown, OreoFeatureConfigEpoch.ChangeKind, "final Shutdown kind");
        });

        Check("cache: failures are never cached, stale settings never fall back, and next Get retries", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "0"); // invalid range
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                loads++;
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            MarsConfigException ex = Throws<MarsConfigException>(() => cache.Get(source));
            Eq(1, loads, "invalid config invokes loader once");
            Eq(SelectionLogical, ex.Section, "first failure logical section");
            Eq("RiseMilliseconds", ex.Key, "first failure key");
            Eq("0", ex.RawValue, "first failure raw");
            True(!cache.IsCurrent, "failed load leaves cache empty");
            Eq(default(OreoFeatureConfigSnapshot), cache.Snapshot, "failed load leaves default snapshot");
            ex = Throws<MarsConfigException>(() => cache.Get(source));
            Eq(2, loads, "invalid config is retried on next Get (not cached)");
            Eq("RiseMilliseconds", ex.Key, "retry failure key");
            True(!cache.IsCurrent, "retry failure also leaves cache empty");

            Put(SelectionPhysical, "RiseMilliseconds", "75");
            SelectionHighlightSettings loaded = cache.Get(source);
            Eq(3, loads, "Get after fixing config invokes loader");
            Eq(false, loaded.Enabled, "loaded Enabled=no");
            Eq(75, loaded.RiseMilliseconds, "loaded Rise=75");
            True(cache.IsCurrent, "cache current after successful load");
            Eq(3, loads, "subsequent Get within generation reuses");
            True(ReferenceEquals(loaded, cache.Get(source)), "same instance within generation");
            Eq(3, loads, "cached Get did not invoke loader");

            // 新代际遇到非法值：必须抛错并清空缓存，绝不回退返回上一代成功设置。
            Put(SelectionPhysical, "RiseMilliseconds", "0");
            OreoFeatureConfigEpoch.Invalidate();
            True(!cache.IsCurrent, "new generation makes cached success stale");
            ex = Throws<MarsConfigException>(() => cache.Get(source));
            Eq(4, loads, "new generation invalid config invokes loader");
            Eq("RiseMilliseconds", ex.Key, "new-generation invalid failure key");
            Eq("0", ex.RawValue, "new-generation invalid failure raw");
            True(!cache.IsCurrent, "failed reload does not keep previous-generation value usable");
            Eq(default(OreoFeatureConfigSnapshot), cache.Snapshot, "failed reload cleared snapshot (no stale fallback)");
            ex = Throws<MarsConfigException>(() => cache.Get(source));
            Eq(5, loads, "failed reload retried rather than returning old settings");
            Eq("RiseMilliseconds", ex.Key, "retry after failed reload key");

            Put(SelectionPhysical, "RiseMilliseconds", "110");
            SelectionHighlightSettings recovered = cache.Get(source);
            Eq(6, loads, "loader invoked once config is fixed");
            Eq(110, recovered.RiseMilliseconds, "recovered Rise=110");
            Eq(false, recovered.Enabled, "recovered Enabled=no");
            True(cache.IsCurrent, "cache current after recovery");

            // 新代际遇到宿主读取失败：同样抛 MarsConfigException 并清空缓存，不返回旧设置。
            OreoFeatureConfigEpoch.Invalidate();
            True(!cache.IsCurrent, "new generation stale before host failure");
            _iniFailure = -2;
            ex = Throws<MarsConfigException>(() => cache.Get(source));
            Eq(7, loads, "host failure invokes loader once");
            Eq(SelectionLogical, ex.Section, "host failure logical section in cache path");
            Eq("MaxIntensity", ex.Key, "host failure key in loader order");
            True(ex.Reason.Contains("RulesUnavailable", StringComparison.Ordinal), "host failure reason preserved: " + ex.Reason);
            True(!cache.IsCurrent, "host failure does not leave cache current");
            Eq(default(OreoFeatureConfigSnapshot), cache.Snapshot, "host failure leaves no stale snapshot");
            _iniFailure = 0;
            SelectionHighlightSettings afterHostFailure = cache.Get(source);
            Eq(8, loads, "Get retries after host recovers");
            Eq(110, afterHostFailure.RiseMilliseconds, "host-recovered Rise=110");
            Eq(false, afterHostFailure.Enabled, "host-recovered Enabled=no");
            True(cache.IsCurrent, "cache current after host recovery");
            True(ReferenceEquals(afterHostFailure, cache.Get(source)), "post-recovery result reused within generation");
            Eq(8, loads, "no extra load after successful recovery");
        });

        Check("cache: concurrent same-generation callers share one loader invocation and result", () =>
        {
            ResetStore();
            Put(SelectionPhysical, "Enabled", "no");
            Put(SelectionPhysical, "RiseMilliseconds", "80");
            var source = new MarsFeatureIniSource(_context);
            int loads = 0;
            var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(s =>
            {
                Interlocked.Increment(ref loads);
                Thread.Sleep(40);
                return UiSettingsLoader.LoadSelectionHighlight(s);
            });
            const int workers = 8;
            var tasks = new Task<SelectionHighlightSettings>[workers];
            for (int i = 0; i < workers; i++)
                tasks[i] = Task.Run(() => cache.Get(source));
            Task.WaitAll(tasks);
            Eq(1, loads, "loader invoked once across concurrent callers in the same generation");
            for (int i = 0; i < workers; i++)
                True(ReferenceEquals(tasks[0].Result, tasks[i].Result), "worker " + i + " received the shared instance");
            Eq(false, tasks[0].Result.Enabled, "concurrent result Enabled=no");
            Eq(80, tasks[0].Result.RiseMilliseconds, "concurrent result Rise=80");
            True(cache.IsCurrent, "cache current after concurrent Get");
        });
    }

    // ---------- fake OreoHostApi: final-merged category-4 feature INI store ----------

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static int IniValueCallback(
        IntPtr ctx,
        uint category,
        ulong sectionHash,
        byte* key,
        uint keyLen,
        byte* outBuf,
        uint outCap)
    {
        if (ctx != FakeCtx) return -99;
        string keyText = keyLen == 0 || key == null ? "" : Encoding.UTF8.GetString(new ReadOnlySpan<byte>(key, (int)keyLen));
        IniCalls.Add((category, sectionHash, keyText));
        if (_iniFailure != 0) return _iniFailure;
        if (category != FeatureIniCategory) return 0;
        if (!Store.TryGetValue((sectionHash, AsciiLower(keyText)), out string? value)) return 0;
        // 引擎协议：显式空值在线上是单字节 NUL；SDK 将其映射为 OreoFeatureIniStatus.Empty。
        byte[] bytes = value.Length == 0 ? new byte[] { 0 } : Encoding.UTF8.GetBytes(value);
        if (outBuf != null && outCap >= (uint)bytes.Length)
            bytes.AsSpan().CopyTo(new Span<byte>(outBuf, bytes.Length));
        return bytes.Length;
    }

    private static void StartHost()
    {
        _host = (OreoHostApi*)NativeMemory.AllocZeroed((nuint)sizeof(OreoHostApi));
        if (_host == null) throw new InvalidOperationException("failed to allocate fake OreoHostApi");
        *_host = new OreoHostApi
        {
            AbiVersion = (OreoAbi.AbiMajor << 16) | OreoAbi.AbiMinor,
            StructSize = (uint)sizeof(OreoHostApi),
            Capabilities = 0,
            Ctx = FakeCtx,
            IniValue = &IniValueCallback,
        };
    }

    private static void FreeHost()
    {
        if (_host != null)
        {
            NativeMemory.Free(_host);
            _host = null;
        }
    }

    // ---------- harness ----------

    private static void ResetStore()
    {
        Store.Clear();
        IniCalls.Clear();
        _iniFailure = 0;
    }

    private static void Put(string physicalSection, string key, string value)
        => Store[(ExtensionContext.FeatureSectionHash(physicalSection), AsciiLower(key))] = value;

    private static char AsciiLower(char value) =>
        value is >= 'A' and <= 'Z' ? (char)(value + ('a' - 'A')) : value;

    private static string AsciiLower(string text)
    {
        char[] chars = text.ToCharArray();
        for (int i = 0; i < chars.Length; i++) chars[i] = AsciiLower(chars[i]);
        return new string(chars);
    }

    private static void Check(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine("  ok   " + name);
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine("  FAIL " + name);
            Console.WriteLine("       " + ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static void True(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("assertion failed: " + what);
    }

    private static void Eq<T>(T expected, T actual, string what)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{what}: expected <{expected}> but got <{actual}>");
    }

    private static TException Throws<TException>(Action action) where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException expected)
        {
            return expected;
        }
        catch (Exception other)
        {
            throw new InvalidOperationException($"expected {typeof(TException).Name} but got {other.GetType().Name}: {other.Message}");
        }
        throw new InvalidOperationException($"expected {typeof(TException).Name} but no exception was thrown");
    }
}
