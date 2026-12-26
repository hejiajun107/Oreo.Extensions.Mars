using System;
using System.Collections.Generic;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;
using Oreo.Extensions.Mars.UI.Features;

namespace UI.SelectionHighlightChecks;

/// <summary>
/// SelectionHighlight 接线映射（C5 额外亮度千分位）的纯契约检查：不引用 SDK，
/// 只链接 UI/Core、Config 纯加载器与 Features/SelectionHighlightContract。
/// </summary>
internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static void Check(string name, bool condition)
    {
        if (condition) { _passed++; }
        else { _failed++; Console.WriteLine("FAIL " + name); }
    }

    private static int Main()
    {
        var d = new SelectionHighlightSettings();
        Check("defaults validate", d.Validate(out _));
        Check("reference daylight is documented 1000", SelectionHighlightContract.ReferenceDaylightIntensity == 1000);
        Check("zero strength adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(0, false, d) == 0);
        Check("negative strength adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(-5, false, d) == 0);
        Check("default peak strength adds PeakExtraIntensity 450", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, d) == 450);
        Check("default half strength adds 225", SelectionHighlightContract.ComputeAdditiveIntensity(500, false, d) == 225);
        Check("strength below integer threshold adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(1, false, d) == 0);
        Check("suppressed adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(1000, true, d) == 0);
        Check("suppressed at half strength adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(500, true, d) == 0);

        var peak20 = d with { PeakPercent = 20 };
        Check("PeakPercent caps at 200", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, peak20) == 200);
        var peakExtra100 = d with { PeakExtraIntensity = 100 };
        Check("PeakExtraIntensity caps at 100", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, peakExtra100) == 100);
        var max1200 = d with { MaxIntensity = 1200 };
        Check("MaxIntensity caps extra at 200", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, max1200) == 200);
        var max900 = d with { MaxIntensity = 900 };
        Check("MaxIntensity below reference daylight gives no boost", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, max900) == 0);
        var strong = d with { PeakPercent = 100, PeakExtraIntensity = 1000, MaxIntensity = 3000 };
        Check("tuned 100%/1000 peak adds 1000", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, strong) == 1000);
        Check("tuned half strength adds 500", SelectionHighlightContract.ComputeAdditiveIntensity(500, false, strong) == 500);
        var scale2000 = d with { StrengthScale = 2000 };
        Check("StrengthScale 2000 full strength still adds 450", SelectionHighlightContract.ComputeAdditiveIntensity(2000, false, scale2000) == 450);
        Check("StrengthScale 2000 half strength adds 225", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, scale2000) == 225);
        var noExtra = d with { PeakExtraIntensity = 0 };
        Check("PeakExtraIntensity 0 adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(1000, false, noExtra) == 0);

        foreach (SelectionHighlightSubjectKind kind in new[]
        {
            SelectionHighlightSubjectKind.Infantry,
            SelectionHighlightSubjectKind.Vehicle,
            SelectionHighlightSubjectKind.Aircraft,
            SelectionHighlightSubjectKind.Building,
        })
        {
            Check("default enables " + kind, SelectionHighlightContract.IsKindEnabled(kind, d));
        }
        Check("unknown kind never enabled", !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Unknown, d));
        Check("ApplyToInfantry=false only disables infantry",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Infantry, d with { ApplyToInfantry = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Vehicle, d with { ApplyToInfantry = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Aircraft, d with { ApplyToInfantry = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Building, d with { ApplyToInfantry = false }));
        Check("ApplyToVehicles=false only disables vehicles",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Vehicle, d with { ApplyToVehicles = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Infantry, d with { ApplyToVehicles = false }));
        Check("ApplyToAircraft=false only disables aircraft",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Aircraft, d with { ApplyToAircraft = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Building, d with { ApplyToAircraft = false }));
        Check("ApplyToBuildings=false only disables buildings",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Building, d with { ApplyToBuildings = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Infantry, d with { ApplyToBuildings = false }));
        Check("ApplyToBuildingAnims=false conservatively disables buildings only",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Building, d with { ApplyToBuildingAnims = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Infantry, d with { ApplyToBuildingAnims = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Vehicle, d with { ApplyToBuildingAnims = false })
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Aircraft, d with { ApplyToBuildingAnims = false }));

        // INI（逻辑节名，纯文档解析器）→严格加载→contract→tracker 的端到端纯契约场景。
        const string ini = """
            [Mars.UI.SelectionHighlight]
            Enabled=true
            RiseMilliseconds=300
            FadeMilliseconds=700
            PeakPercent=100
            PeakExtraIntensity=1000
            MaxIntensity=3000
            StrengthScale=1000
            ApplyToInfantry=false
            ApplyToVehicles=false
            ApplyToAircraft=true
            ApplyToBuildings=true
            SuppressCloaked=true
            SuppressForceShield=true
            SuppressIronCurtain=true
            """;
        MarsIniDocument doc = MarsIniDocument.Parse(ini);
        SelectionHighlightSettings custom = UiSettingsLoader.LoadSelectionHighlight(doc);
        Check("INI custom loads", custom.Enabled && custom.RiseMilliseconds == 300 && custom.FadeMilliseconds == 700
            && custom.PeakPercent == 100 && custom.PeakExtraIntensity == 1000 && custom.MaxIntensity == 3000);
        Check("INI custom disables infantry/vehicles only",
            !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Infantry, custom)
            && !SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Vehicle, custom)
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Aircraft, custom)
            && SelectionHighlightContract.IsKindEnabled(SelectionHighlightSubjectKind.Building, custom));
        var tracker = new SelectionHighlightTracker(custom);
        var key = new HighlightObjectKey(0x166, 0x166);
        var selected = new List<HighlightObjectKey> { key };
        var live = Array.Empty<HighlightObjectKey>();
        HighlightAdvanceResult first = tracker.Advance(100, selected, live);
        Check("tracker first observe starts at 0", first.Observed.Count == 1 && first.Observed[0].IsNew && first.Observed[0].Strength == 0);
        Check("start strength 0 adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(first.Observed[0].Strength, false, custom) == 0);
        HighlightAdvanceResult peak = tracker.Advance(400, selected, live);
        Check("tracker at +300ms reaches 1000", peak.Observed.Count == 1 && peak.Observed[0].Strength == 1000);
        Check("tuned INI peak adds 1000 milli", SelectionHighlightContract.ComputeAdditiveIntensity(peak.Observed[0].Strength, false, custom) == 1000);
        Check("suppressed tuned peak adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(peak.Observed[0].Strength, true, custom) == 0);
        HighlightAdvanceResult done = tracker.Advance(1100, selected, live);
        Check("tracker at +1000ms finished strength 0", done.Observed.Count == 1 && done.Observed[0].Strength == 0 && done.Observed[0].Finished);
        Check("finished adds nothing", SelectionHighlightContract.ComputeAdditiveIntensity(done.Observed[0].Strength, false, custom) == 0);
        HighlightAdvanceResult deselected = tracker.Advance(1200, Array.Empty<HighlightObjectKey>(), Array.Empty<HighlightObjectKey>());
        Check("deselect removes finished entry without restore", deselected.Observed.Count == 0 && tracker.TrackedCount == 0);

        // 抑制开关全部由 Core.IsSuppressed 决定；contract 的 suppressed 入参由适配器传入该结果。
        Check("suppress cloaked on", SelectionHighlightCore.IsSuppressed(true, false, false, d));
        Check("suppress force shield on", SelectionHighlightCore.IsSuppressed(false, true, false, d));
        Check("suppress iron curtain on", SelectionHighlightCore.IsSuppressed(false, false, true, d));
        SelectionHighlightSettings unSuppressed = d with { SuppressCloaked = false, SuppressForceShield = false, SuppressIronCurtain = false };
        Check("suppress switches off allow each state", !SelectionHighlightCore.IsSuppressed(true, true, true, unSuppressed));

        Console.WriteLine($"mars selection highlight checks: {_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }
}
