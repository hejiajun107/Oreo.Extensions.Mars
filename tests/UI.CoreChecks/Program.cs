using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Oreo.Extensions.Mars.UI.Config;
using Oreo.Extensions.Mars.UI.Core;

namespace Mars.UI.CoreChecks;

internal static class Program
{
    private static int _passed;
    private static int _failed;

    private static int Main()
    {
        CheckSelectionHighlight();
        CheckSelectionTracker();
        CheckUnitFilterBar();
        CheckBatchBoarding();
        CheckBoardingGesture();
        CheckBatchBoardingSession();
        CheckUnitFilterBarPresenter();
        CheckCameoResolver();
        CheckNineSlice();
        CheckConfigLoader();
        CheckIniDrivenScenarios();
        Console.WriteLine($"mars ui core checks: {_passed} passed, {_failed} failed");
        return _failed == 0 ? 0 : 1;
    }

    // ---------- SelectionHighlight ----------

    private static void CheckSelectionHighlight()
    {
        var d = new SelectionHighlightSettings();

        Check("selection: defaults valid", () =>
        {
            Eq(d.Validate(out string? error), true);
            Eq(error, null);
            Eq(d.RiseMilliseconds, 100);
            Eq(d.FadeMilliseconds, 420);
            Eq(d.PeakPercent, 45);
            Eq(d.PeakExtraIntensity, 450);
            Eq(d.MaxIntensity, 1500);
        });

        Check("selection: invalid values rejected without clamping", () =>
        {
            var cases = new (SelectionHighlightSettings S, string Key)[]
            {
                (d with { RiseMilliseconds = 0 }, "RiseMilliseconds"),
                (d with { RiseMilliseconds = 5001 }, "RiseMilliseconds"),
                (d with { FadeMilliseconds = 0 }, "FadeMilliseconds"),
                (d with { FadeMilliseconds = 10001 }, "FadeMilliseconds"),
                (d with { PeakPercent = -1 }, "PeakPercent"),
                (d with { PeakPercent = 101 }, "PeakPercent"),
                (d with { MaxIntensity = 0 }, "MaxIntensity"),
                (d with { PeakExtraIntensity = -1 }, "PeakExtraIntensity"),
                (d with { MaxIntensity = 100, PeakExtraIntensity = 101 }, "PeakExtraIntensity"),
                (d with { StrengthScale = 0 }, "StrengthScale"),
            };
            foreach (var (settings, key) in cases)
            {
                Eq(settings.Validate(out string? error), false, key);
                True(error != null && error.Contains(key), $"error should mention {key}: {error}");
            }
        });

        Check("selection: default strength curve", () =>
        {
            Eq(SelectionHighlightCore.ComputeStrength(0, d), 0);
            Eq(SelectionHighlightCore.ComputeStrength(25, d), 156);
            Eq(SelectionHighlightCore.ComputeStrength(50, d), 500);
            Eq(SelectionHighlightCore.ComputeStrength(100, d), 1000);
            Eq(SelectionHighlightCore.ComputeStrength(310, d), 500);
            Eq(SelectionHighlightCore.ComputeStrength(520, d), 0);
            Eq(SelectionHighlightCore.ComputeStrength(600, d), 0);
        });

        Check("selection: default brighten formula", () =>
        {
            Eq(SelectionHighlightCore.Brighten(1000, 0, d), 1000);
            Eq(SelectionHighlightCore.Brighten(1000, 500, d), 1225);
            Eq(SelectionHighlightCore.Brighten(1000, 1000, d), 1450);
            Eq(SelectionHighlightCore.Brighten(1000, 2000, d), 1450);
            Eq(SelectionHighlightCore.Brighten(200, 1000, d), 290);
            Eq(SelectionHighlightCore.Brighten(0, 1000, d), 0);
            Eq(SelectionHighlightCore.Brighten(-5, 1000, d), -5);
            Eq(SelectionHighlightCore.Brighten(1500, 1000, d), 1500);
            Eq(SelectionHighlightCore.Brighten(2000, 1000, d), 2000);
            Eq(SelectionHighlightCore.Brighten(1000, -1, d), 1000);
        });

        Check("selection: default evaluate samples", () =>
        {
            Eq(SelectionHighlightCore.Evaluate(1000, 0, d), 1000);
            Eq(SelectionHighlightCore.Evaluate(1000, 50, d), 1225);
            Eq(SelectionHighlightCore.Evaluate(1000, 100, d), 1450);
            Eq(SelectionHighlightCore.Evaluate(1000, 310, d), 1225);
            Eq(SelectionHighlightCore.Evaluate(1000, 520, d), 1000);
            Eq(SelectionHighlightCore.Evaluate(200, 100, d), 290);
            Eq(SelectionHighlightCore.Evaluate(0, 100, d), 0);
            Eq(SelectionHighlightCore.Evaluate(1500, 100, d), 1500);
        });

        Check("selection: suppression flags", () =>
        {
            Eq(SelectionHighlightCore.IsSuppressed(true, false, false, d), true);
            Eq(SelectionHighlightCore.IsSuppressed(false, true, false, d), true);
            Eq(SelectionHighlightCore.IsSuppressed(false, false, true, d), true);
            Eq(SelectionHighlightCore.IsSuppressed(false, false, false, d), false);
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 100, true, false, false, d), 1000);
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 100, false, true, false, d), 1000);
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 100, false, false, true, d), 1000);
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 100, false, false, false, d), 1450);
            var off = d with { SuppressCloaked = false, SuppressForceShield = false, SuppressIronCurtain = false };
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 100, true, true, true, off), 1450);
        });

        Check("selection: custom parameters and cap", () =>
        {
            var custom = new SelectionHighlightSettings
            {
                RiseMilliseconds = 50,
                FadeMilliseconds = 50,
                PeakPercent = 100,
                PeakExtraIntensity = 100,
                MaxIntensity = 2000,
            };
            Eq(custom.Validate(out _), true);
            Eq(SelectionHighlightCore.ComputeStrength(25, custom), 500);
            Eq(SelectionHighlightCore.ComputeStrength(50, custom), 1000);
            Eq(SelectionHighlightCore.ComputeStrength(75, custom), 500);
            Eq(SelectionHighlightCore.ComputeStrength(100, custom), 0);
            Eq(SelectionHighlightCore.Evaluate(1000, 25, custom), 1050);
            Eq(SelectionHighlightCore.Evaluate(1000, 50, custom), 1100);
            Eq(SelectionHighlightCore.Evaluate(500, 50, custom), 600);
            var capped = custom with { MaxIntensity = 1950 };
            Eq(SelectionHighlightCore.Evaluate(1900, 50, capped), 1950);
            Eq(SelectionHighlightCore.Evaluate(1950, 50, capped), 1950);
        });
    }

    // ---------- SelectionHighlightTracker ----------

    private static void CheckSelectionTracker()
    {
        var d = new SelectionHighlightSettings();
        var a = new HighlightObjectKey(1, 100);
        var b = new HighlightObjectKey(2, 200);

        Check("tracker: invalid settings rejected at construction", () =>
        {
            Throws<ArgumentException>(() => new SelectionHighlightTracker(d with { RiseMilliseconds = 0 }));
            Throws<ArgumentException>(() => new SelectionHighlightTracker(d with { PeakExtraIntensity = 5000 }));
        });

        Check("tracker: new selection rises, peaks, completes, then stays baseline", () =>
        {
            var t = new SelectionHighlightTracker(d);
            var r = t.Advance(1000, new[] { a }, new[] { a });
            Eq(t.TrackedCount, 1);
            Eq(r.Observed.Count, 1);
            var o = r.Observed[0];
            Eq(o.Key, a);
            Eq(o.Strength, 0);
            Eq(o.Changed, true);
            Eq(o.IsNew, true);
            Eq(o.Finished, false);
            Eq(r.RestoreRedraws.Count, 0);

            r = t.Advance(1016, new[] { a }, new[] { a });
            o = r.Observed[0];
            Eq(o.Strength, SelectionHighlightCore.ComputeStrength(16, d));
            True(o.Strength > 0);
            Eq(o.Changed, true);
            Eq(o.IsNew, false);
            Eq(o.Finished, false);

            Eq(t.Advance(1050, new[] { a }, new[] { a }).Observed[0].Strength, 500);
            r = t.Advance(1100, new[] { a }, new[] { a });
            Eq(r.Observed[0].Strength, 1000);
            Eq(r.Observed[0].Changed, true);

            r = t.Advance(1400, new[] { a }, new[] { a });
            Eq(r.Observed[0].Strength, SelectionHighlightCore.ComputeStrength(400, d));
            Eq(r.Observed[0].Changed, true);

            r = t.Advance(1520, new[] { a }, new[] { a });
            Eq(r.Observed[0].Strength, 0);
            Eq(r.Observed[0].Changed, true);
            Eq(r.Observed[0].IsNew, false);
            Eq(r.Observed[0].Finished, true);
            Eq(t.TrackedCount, 1);

            r = t.Advance(1536, new[] { a }, new[] { a });
            Eq(r.Observed[0].Strength, 0);
            Eq(r.Observed[0].Changed, false);
            Eq(r.Observed[0].Finished, true);
            Eq(r.Observed[0].IsNew, false);
            Eq(r.RestoreRedraws.Count, 0);
        });

        Check("tracker: deselect while bright requests one restore for same live identity", () =>
        {
            var t = new SelectionHighlightTracker(d);
            t.Advance(1000, new[] { a }, new[] { a });
            Eq(t.Advance(1100, new[] { a }, new[] { a }).Observed[0].Strength, 1000);
            var r = t.Advance(1116, Array.Empty<HighlightObjectKey>(), new[] { a });
            Eq(r.Observed.Count, 0);
            Seq(r.RestoreRedraws, new[] { a });
            Eq(t.TrackedCount, 0);
            r = t.Advance(1132, Array.Empty<HighlightObjectKey>(), new[] { a });
            Eq(r.RestoreRedraws.Count, 0);
        });

        Check("tracker: deselect at completed baseline needs no restore", () =>
        {
            var t = new SelectionHighlightTracker(d);
            t.Advance(1000, new[] { a }, new[] { a });
            t.Advance(1520, new[] { a }, new[] { a });
            var r = t.Advance(1536, Array.Empty<HighlightObjectKey>(), new[] { a });
            Eq(r.Observed.Count, 0);
            Eq(r.RestoreRedraws.Count, 0);
            Eq(t.TrackedCount, 0);
        });

        Check("tracker: destroyed or reused slot is not restored; new identity starts fresh", () =>
        {
            var destroyed = new SelectionHighlightTracker(d);
            destroyed.Advance(1000, new[] { a }, new[] { a });
            destroyed.Advance(1100, new[] { a }, new[] { a });
            var r = destroyed.Advance(1116, Array.Empty<HighlightObjectKey>(), Array.Empty<HighlightObjectKey>());
            Eq(r.RestoreRedraws.Count, 0);
            Eq(destroyed.TrackedCount, 0);

            var reused = new SelectionHighlightTracker(d);
            reused.Advance(1000, new[] { a }, new[] { a });
            reused.Advance(1100, new[] { a }, new[] { a });
            var next = new HighlightObjectKey(1, 101);
            r = reused.Advance(1116, new[] { next }, new[] { next });
            Eq(r.RestoreRedraws.Count, 0);
            Eq(r.Observed.Count, 1);
            Eq(r.Observed[0].Key, next);
            Eq(r.Observed[0].IsNew, true);
            Eq(r.Observed[0].Strength, 0);
            Eq(reused.TrackedCount, 1);
            Eq(reused.Advance(1200, new[] { next }, new[] { next }).Observed[0].Strength, SelectionHighlightCore.ComputeStrength(84, d));
        });

        Check("tracker: multiple objects independent and Reset clears", () =>
        {
            var t = new SelectionHighlightTracker(d);
            t.Advance(1000, new[] { a }, new[] { a, b });
            var r = t.Advance(1050, new[] { a, b }, new[] { a, b });
            Eq(r.Observed[0].Key, a);
            Eq(r.Observed[0].Strength, 500);
            Eq(r.Observed[0].Changed, true);
            Eq(r.Observed[1].Key, b);
            Eq(r.Observed[1].Strength, 0);
            Eq(r.Observed[1].IsNew, true);
            Eq(t.TrackedCount, 2);
            r = t.Advance(1100, new[] { a, b }, new[] { a, b });
            Eq(r.Observed[0].Strength, 1000);
            Eq(r.Observed[1].Strength, 500);
            Eq(r.Observed[1].Changed, true);
            t.Reset();
            Eq(t.TrackedCount, 0);
            r = t.Advance(1116, Array.Empty<HighlightObjectKey>(), new[] { a, b });
            Eq(r.RestoreRedraws.Count, 0);
        });

        Check("tracker: millisecond clock wraps and bad inputs are rejected", () =>
        {
            var t = new SelectionHighlightTracker(d);
            uint start = unchecked(uint.MaxValue - 100);
            t.Advance(start, new[] { a }, new[] { a });
            uint later = unchecked(start + 151);
            var r = t.Advance(later, new[] { a }, new[] { a });
            int expected = SelectionHighlightCore.ComputeStrength(151, d);
            Eq(r.Observed[0].Strength, expected);
            True(expected > 0);
            Eq(r.Observed[0].Changed, true);
            Eq(r.Observed[0].Finished, false);
            uint done = unchecked(start + 620);
            r = t.Advance(done, new[] { a }, new[] { a });
            Eq(r.Observed[0].Strength, 0);
            Eq(r.Observed[0].Changed, true);
            Eq(r.Observed[0].Finished, true);
            Throws<ArgumentException>(() => t.Advance(done, new[] { a, a }, new[] { a }));
            Throws<ArgumentNullException>(() => t.Advance(done, null!, new[] { a }));
            Throws<ArgumentNullException>(() => t.Advance(done, new[] { a }, null!));
        });
    }

    // ---------- UnitFilterBar ----------

    private static SelectedObjectSnapshot Own(
        ulong handle,
        string typeId,
        string? groupAs = null,
        bool insignificant = false,
        bool dontScore = false)
        => new(handle, true, true, true, typeId, insignificant, dontScore, groupAs);

    private static SelectedObjectSnapshot OwnMissingType(ulong handle)
        => new(handle, true, true, false, string.Empty, false, false, null);

    private static void CheckUnitFilterBar()
    {
        var d = new UnitFilterBarSettings();

        Check("unitbar: defaults valid and capacity", () =>
        {
            Eq(d.Validate(out string? error), true);
            Eq(error, null);
            Eq(d.Capacity, 9);
            Eq(d.BackgroundColor, new UiRgbColor(0, 0, 0));
            Eq(d.HighlightColor, new UiRgbColor(255, 255, 100));
            Eq(UnitFilterBarCore.GridWidth(d), 184);
            Eq(UnitFilterBarCore.GridHeight(d), 148);
        });

        Check("unitbar: invalid values rejected", () =>
        {
            var cases = new (UnitFilterBarSettings S, string Fragment)[]
            {
                (d with { Columns = 0 }, "Columns"),
                (d with { Rows = 10 }, "Rows"),
                (d with { Columns = 3, Rows = 4 }, "Columns*Rows"),
                (d with { CellWidth = 15 }, "CellWidth"),
                (d with { CellWidth = 257 }, "CellWidth"),
                (d with { CellHeight = 15 }, "CellHeight"),
                (d with { CellHeight = 257 }, "CellHeight"),
                (d with { CellGap = -1 }, "CellGap"),
                (d with { CellGap = 65 }, "CellGap"),
                (d with { BorderWidth = -1 }, "BorderWidth"),
                (d with { BorderWidth = 65 }, "BorderWidth"),
                (d with { LeftOffset = -4097 }, "LeftOffset"),
                (d with { LeftOffset = 4097 }, "LeftOffset"),
                (d with { BottomMargin = -1 }, "BottomMargin"),
                (d with { BottomMargin = 4097 }, "BottomMargin"),
                (d with { FrameAsset = null! }, "FrameAsset"),
        (d with { FallbackFrameAsset = null! }, "FallbackFrameAsset"),
                (d with { MissingCameoAsset = null! }, "MissingCameoAsset"),
            };
            foreach (var (settings, fragment) in cases)
            {
                Eq(settings.Validate(out string? error), false, fragment);
                True(error != null && error.Contains(fragment), $"error should mention {fragment}: {error}");
            }
            Eq((d with { FrameAsset = string.Empty, FallbackFrameAsset = string.Empty, MissingCameoAsset = string.Empty }).Validate(out _), true);
            Eq((d with { Columns = 9, Rows = 1 }).Validate(out _), true);
        });

        Check("unitbar: default layout 200x164 bottom-left raised 56 px above frame bottom for the command bar", () =>
        {
            Eq(d.BottomMargin, 56);
            var layout = UnitFilterBarCore.ComputeLayout(100, 200, 800, 600, d);
            Eq(layout.Total, new UiPixelRect(100, 580, 200, 164));
            Eq(layout.Cells.Count, 9);
            Eq(layout.Cells[0], new UiPixelRect(108, 588, 60, 48));
            Eq(layout.Cells[2], new UiPixelRect(232, 588, 60, 48));
            Eq(layout.Cells[3], new UiPixelRect(108, 638, 60, 48));
            Eq(layout.Cells[8], new UiPixelRect(232, 688, 60, 48));
            Eq(layout.Cells[8].Y + layout.Cells[8].Height, 736);
            // Panel bottom 744 leaves a 56px strip below it for Oreo's command bar at default UI scale (≈53px).
            Eq(layout.Total.Y + layout.Total.Height, 744);
            Eq(800 - (layout.Total.Y + layout.Total.Height), 56);
        });

        Check("unitbar: layout responds to settings", () =>
        {
            var s = d with { Columns = 2, Rows = 2, CellWidth = 64, CellHeight = 50, CellGap = 3, BorderWidth = 4, LeftOffset = 10, BottomMargin = 20 };
            Eq(s.Validate(out _), true);
            var layout = UnitFilterBarCore.ComputeLayout(100, 200, 800, 600, s);
            Eq(layout.Total, new UiPixelRect(110, 669, 139, 111));
            Eq(layout.Cells.Count, 4);
            Eq(layout.Cells[0], new UiPixelRect(114, 673, 64, 50));
            Eq(layout.Cells[1], new UiPixelRect(181, 673, 64, 50));
            Eq(layout.Cells[2], new UiPixelRect(114, 726, 64, 50));
            Eq(layout.Cells[3], new UiPixelRect(181, 726, 64, 50));
            var noBorder = s with { BorderWidth = 0 };
            var nb = UnitFilterBarCore.ComputeLayout(0, 0, 800, 600, noBorder);
            Eq(nb.Total, new UiPixelRect(10, 600 - 103 - 20, 131, 103));
            Eq(nb.Cells[0], new UiPixelRect(10, 477, 64, 50));
        });

        Check("unitbar: grouping, ownership, GroupAs, hiding, order", () =>
        {
            var selected = new[]
            {
                Own(1, "E1"),
                Own(2, "ENEMY") with { IsOwnedByLocalPlayer = false },
                Own(3, "E2", insignificant: true),
                Own(4, "E3", dontScore: true),
                Own(5, "E1_ALT", groupAs: "E1"),
                new SelectedObjectSnapshot(6, false, true, true, "X", false, false, null),
                Own(7, "E4", groupAs: "TankGroup"),
                Own(8, "E5", groupAs: ""),
                Own(9, "E6"),
                Own(10, "E7"),
            };

            var groups = UnitFilterBarCore.BuildGroups(selected, d);
            Seq(groups.Select(g => g.GroupKey), new[] { "E1", "TankGroup", "E5", "E6", "E7" });
            Seq(groups.Select(g => g.RepresentativeTypeId), new[] { "E1", "E4", "E5", "E6", "E7" });
            Seq(groups.Select(g => g.RepresentativeHandle), new ulong[] { 1, 7, 8, 9, 10 });

            var allVisible = d with { HideInsignificant = false, HideDontScore = false };
            var visible = UnitFilterBarCore.BuildGroups(selected, allVisible);
            Seq(visible.Select(g => g.GroupKey), new[] { "E1", "E2", "E3", "TankGroup", "E5", "E6", "E7" });
            Seq(visible.Select(g => g.RepresentativeHandle), new ulong[] { 1, 3, 4, 7, 8, 9, 10 });

            var perhapsHidden = d with { HideInsignificant = false };
            Seq(UnitFilterBarCore.BuildGroups(selected, perhapsHidden).Select(g => g.GroupKey), new[] { "E1", "E2", "TankGroup", "E5", "E6", "E7" });
            var dontHidden = d with { HideDontScore = false };
            Seq(UnitFilterBarCore.BuildGroups(selected, dontHidden).Select(g => g.GroupKey), new[] { "E1", "E3", "TankGroup", "E5", "E6", "E7" });

            var capacityTwo = allVisible with { Columns = 2, Rows = 1 };
            Seq(UnitFilterBarCore.BuildGroups(selected, capacityTwo).Select(g => g.GroupKey), new[] { "E1", "E2" });
            Seq(UnitFilterBarCore.BuildGroups(selected, d with { Enabled = false }), Array.Empty<UnitFilterBarGroup>());
            Eq(UnitFilterBarCore.ResolveGroupKey(Own(99, "E9", groupAs: "G")), "G");
            Eq(UnitFilterBarCore.ResolveGroupKey(Own(99, "E9", groupAs: "")), "E9");
        });

        Check("unitbar: click filter targets only own mismatched groups", () =>
        {
            var selected = new[]
            {
                Own(1, "E1"),
                Own(2, "ENEMY") with { IsOwnedByLocalPlayer = false },
                Own(3, "E2", insignificant: true),
                Own(4, "E3", dontScore: true),
                Own(5, "E1_ALT", groupAs: "E1"),
                new SelectedObjectSnapshot(6, false, true, true, "X", false, false, null),
                Own(7, "E4", groupAs: "TankGroup"),
                Own(8, "E5", groupAs: ""),
                Own(9, "E6"),
                Own(10, "E7"),
                OwnMissingType(11),
                OwnMissingType(12) with { IsOwnedByLocalPlayer = false },
            };
            Seq(UnitFilterBarCore.SelectDeselectHandles(selected, "E1", d), new ulong[] { 3, 4, 7, 8, 9, 10, 11 });
            Seq(UnitFilterBarCore.SelectDeselectHandles(selected, "TankGroup", d), new ulong[] { 1, 3, 4, 5, 8, 9, 10, 11 });
            Seq(UnitFilterBarCore.SelectDeselectHandles(selected, "E5", d), new ulong[] { 1, 3, 4, 5, 7, 9, 10, 11 });
            Seq(UnitFilterBarCore.SelectDeselectHandles(selected, "E1", d with { Enabled = false }), Array.Empty<ulong>());
        });
    }

    // ---------- BatchBoarding ----------

    private static BoardingPlan RunPlan(
        ulong[] units,
        BoardingCarrierSlot[] carriers,
        BoardingAllocationMode mode,
        Func<ulong, ulong, bool>? canBoard = null)
        => BatchBoardingPlanner.Plan(units, carriers, mode, canBoard ?? ((_, _) => true));

    private static void CheckBatchBoarding()
    {
        var d = new BatchBoardingSettings();
        var all = new[] { new BoardingCarrierSlot(10UL, 3), new BoardingCarrierSlot(20UL, 2), new BoardingCarrierSlot(30UL, 3) };

        Check("boarding: defaults valid", () =>
        {
            Eq(d.Validate(out string? error), true);
            Eq(error, null);
            Eq(d.LongPressMilliseconds, 350);
            Eq(d.DragDeadzonePixels, 8);
            Eq(d.AllocationMode, BoardingAllocationMode.BalancedRoundRobin);
            Eq(d.PreviewFillColor, new UiRgbaColor(64, 160, 255, 64));
            Eq(d.PreviewBorderColor, new UiRgbaColor(255, 255, 255, 192));
            Eq(d.IncludeBuildingCarriers, false);
        });

        Check("boarding: invalid settings rejected", () =>
        {
            var cases = new (BatchBoardingSettings S, string Fragment)[]
            {
                (d with { LongPressMilliseconds = 49 }, "LongPressMilliseconds"),
                (d with { LongPressMilliseconds = 5001 }, "LongPressMilliseconds"),
                (d with { DragDeadzonePixels = -1 }, "DragDeadzonePixels"),
                (d with { DragDeadzonePixels = 257 }, "DragDeadzonePixels"),
                (d with { AllocationMode = (BoardingAllocationMode)99 }, "AllocationMode"),
            };
            foreach (var (settings, fragment) in cases)
            {
                Eq(settings.Validate(out string? error), false, fragment);
                True(error != null && error.Contains(fragment), $"error should mention {fragment}: {error}");
            }
            Eq((d with { LongPressMilliseconds = 50, DragDeadzonePixels = 0 }).Validate(out _), true);
            Eq((d with { LongPressMilliseconds = 5000, DragDeadzonePixels = 256 }).Validate(out _), true);
        });

        Check("boarding: BalancedRoundRobin documented example", () =>
        {
            var plan = RunPlan(new ulong[] { 6, 2, 4, 1, 5, 3 }, new[] { all[2], all[0], all[1] }, BoardingAllocationMode.BalancedRoundRobin);
            Seq(plan.Assignments, new[]
            {
                new BoardingAssignment(1, 10), new BoardingAssignment(2, 20), new BoardingAssignment(3, 30),
                new BoardingAssignment(4, 10), new BoardingAssignment(5, 20), new BoardingAssignment(6, 30),
            });
            Eq(plan.UnassignedUnits.Count, 0);
        });

        Check("boarding: FillFirst documented example", () =>
        {
            var plan = RunPlan(new ulong[] { 6, 2, 4, 1, 5, 3 }, new[] { all[1], all[2], all[0] }, BoardingAllocationMode.FillFirst);
            Seq(plan.Assignments, new[]
            {
                new BoardingAssignment(1, 10), new BoardingAssignment(2, 10), new BoardingAssignment(3, 10),
                new BoardingAssignment(4, 20), new BoardingAssignment(5, 20), new BoardingAssignment(6, 30),
            });
            Eq(plan.UnassignedUnits.Count, 0);
        });

        Check("boarding: input order does not change result", () =>
        {
            var a = RunPlan(new ulong[] { 1, 2, 3, 4, 5, 6 }, all, BoardingAllocationMode.BalancedRoundRobin);
            var b = RunPlan(new ulong[] { 6, 2, 4, 1, 5, 3 }, new[] { all[2], all[0], all[1] }, BoardingAllocationMode.BalancedRoundRobin);
            Seq(a.Assignments, b.Assignments);
            Seq(a.UnassignedUnits, b.UnassignedUnits);
        });

        Check("boarding: CanBoard rejection skips to next eligible carrier", () =>
        {
            var carriers = new[] { new BoardingCarrierSlot(30UL, 2), new BoardingCarrierSlot(10UL, 2), new BoardingCarrierSlot(20UL, 1) };
            var plan = RunPlan(new ulong[] { 5, 4, 3, 2, 1 }, carriers, BoardingAllocationMode.BalancedRoundRobin, (u, c) => !(u == 4 && c == 10));
            Seq(plan.Assignments, new[]
            {
                new BoardingAssignment(1, 10), new BoardingAssignment(2, 20), new BoardingAssignment(3, 30),
                new BoardingAssignment(4, 30), new BoardingAssignment(5, 10),
            });
            Eq(plan.UnassignedUnits.Count, 0);
        });

        Check("boarding: capacity exhaustion leaves others unassigned", () =>
        {
            var carriers = new[] { new BoardingCarrierSlot(30UL, 2), new BoardingCarrierSlot(20UL, 0), new BoardingCarrierSlot(10UL, 1) };
            var plan = RunPlan(new ulong[] { 6, 5, 4, 3, 2, 1 }, carriers, BoardingAllocationMode.BalancedRoundRobin);
            Seq(plan.Assignments, new[]
            {
                new BoardingAssignment(1, 10), new BoardingAssignment(2, 30), new BoardingAssignment(3, 30),
            });
            Seq(plan.UnassignedUnits, new ulong[] { 4, 5, 6 });
        });

        Check("boarding: empty inputs", () =>
        {
            var noUnits = RunPlan(Array.Empty<ulong>(), all, BoardingAllocationMode.BalancedRoundRobin);
            Eq(noUnits.Assignments.Count, 0);
            Eq(noUnits.UnassignedUnits.Count, 0);
            var noCarriers = RunPlan(new ulong[] { 3, 1, 2 }, Array.Empty<BoardingCarrierSlot>(), BoardingAllocationMode.BalancedRoundRobin);
            Eq(noCarriers.Assignments.Count, 0);
            Seq(noCarriers.UnassignedUnits, new ulong[] { 1, 2, 3 });
        });

        Check("boarding: settings overload and disabled gate", () =>
        {
            var active = BatchBoardingPlanner.Plan(new ulong[] { 2, 1 }, all, d, (_, _) => true);
            Seq(active.Assignments, new[] { new BoardingAssignment(1, 10), new BoardingAssignment(2, 20) });
            bool called = false;
            var disabled = BatchBoardingPlanner.Plan(new ulong[] { 3, 1, 2 }, all, d with { Enabled = false }, (_, _) => { called = true; return true; });
            Eq(called, false);
            Eq(disabled.Assignments.Count, 0);
            Seq(disabled.UnassignedUnits, new ulong[] { 1, 2, 3 });
        });

        Check("boarding: invalid arguments throw", () =>
        {
            Throws<ArgumentException>(() => RunPlan(new ulong[] { 1, 1 }, all, BoardingAllocationMode.BalancedRoundRobin));
            Throws<ArgumentException>(() => RunPlan(new ulong[] { 1 }, new[] { new BoardingCarrierSlot(10, 1), new BoardingCarrierSlot(10, 0) }, BoardingAllocationMode.BalancedRoundRobin));
            Throws<ArgumentOutOfRangeException>(() => RunPlan(new ulong[] { 1 }, new[] { new BoardingCarrierSlot(10, -1) }, BoardingAllocationMode.BalancedRoundRobin));
            Throws<ArgumentOutOfRangeException>(() => RunPlan(new ulong[] { 1 }, all, (BoardingAllocationMode)42));
            Throws<ArgumentNullException>(() => BatchBoardingPlanner.Plan(null!, all, BoardingAllocationMode.BalancedRoundRobin, (_, _) => true));
            Throws<ArgumentException>(() => BatchBoardingPlanner.Plan(new ulong[] { 1 }, all, d with { LongPressMilliseconds = 0 }, (_, _) => true));
        });
    }

    // ---------- BatchBoardingGesture ----------

    private static void CheckBoardingGesture()
    {
        var d = new BatchBoardingSettings();

        Check("gesture: invalid settings throw; disabled recognizer ignores input", () =>
        {
            Throws<ArgumentException>(() => new BatchBoardingGesture(d with { LongPressMilliseconds = 0 }));
            Throws<ArgumentException>(() => new BatchBoardingGesture(d with { AllocationMode = (BoardingAllocationMode)7 }));
            var off = new BatchBoardingGesture(d with { Enabled = false });
            var r = off.PointerDown(10, 10, 0);
            Eq(off.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            Eq(off.PointerMove(50, 50, 500).Phase, BoardingGesturePhase.Idle);
            Eq(off.PointerUp(50, 50, 500).Outcome, BoardingGestureOutcome.None);
            Eq(off.Cancel().Outcome, BoardingGestureOutcome.None);
        });

        Check("gesture: short press before threshold is vanilla", () =>
        {
            var g = new BatchBoardingGesture(d);
            var r = g.PointerDown(100, 100, 1000);
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            Eq(r.PreviewCircle, null);
            r = g.PointerMove(102, 101, 1200);
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(r.PreviewCircle, null);
            r = g.PointerUp(102, 101, 1349);
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Vanilla);
            Eq(r.PreviewCircle, null);
            Eq(g.Phase, BoardingGesturePhase.Idle);
        });

        Check("gesture: exact long-press boundary enters batch mode; release without drag cancels", () =>
        {
            var g = new BatchBoardingGesture(d);
            g.PointerDown(100, 100, 1000);
            Eq(g.Advance(1349).Phase, BoardingGesturePhase.Pressing);
            var r = g.Advance(1350);
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(r.PreviewCircle, null);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            r = g.PointerUp(100, 100, 1350);
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.PreviewCircle, null);
        });

        Check("gesture: drag before threshold activates at threshold; release commits", () =>
        {
            var g = new BatchBoardingGesture(d);
            g.PointerDown(100, 100, 1000);
            var r = g.PointerMove(150, 120, 1100);
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(r.PreviewCircle, null);
            r = g.Advance(1350);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(100, 100, 53));
            Eq(r.Outcome, BoardingGestureOutcome.None);
            r = g.PointerUp(150, 120, 1350);
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            Eq(r.PreviewCircle, null);
            Eq(g.Phase, BoardingGesturePhase.Idle);
        });

        Check("gesture: long press then drag circle is centred on the press point (same radius both directions)", () =>
        {
            var g = new BatchBoardingGesture(d);
            g.PointerDown(200, 200, 0);
            Eq(g.Advance(350).Phase, BoardingGesturePhase.Ready);
            var r = g.PointerMove(150, 160, 400);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(200, 200, 64));
            r = g.PointerMove(250, 230, 420);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(200, 200, 58));
            r = g.PointerUp(250, 230, 430);
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            Eq(r.Phase, BoardingGesturePhase.Idle);
        });

        Check("gesture: drag deadzone boundary equal cancels, exceeding drags", () =>
        {
            var equal = new BatchBoardingGesture(d);
            equal.PointerDown(100, 100, 0);
            var r = equal.PointerMove(108, 100, 400);
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(r.PreviewCircle, null);
            Eq(equal.PointerUp(108, 100, 400).Outcome, BoardingGestureOutcome.Cancel);

            var beyond = new BatchBoardingGesture(d);
            beyond.PointerDown(100, 100, 0);
            r = beyond.PointerMove(109, 100, 400);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(100, 100, 9));
            Eq(beyond.PointerUp(109, 100, 430).Outcome, BoardingGestureOutcome.Commit);
        });

        Check("gesture: zero deadzone accepts any movement; dragging back into deadzone cancels", () =>
        {
            var zero = new BatchBoardingGesture(d with { DragDeadzonePixels = 0 });
            zero.PointerDown(100, 100, 0);
            Eq(zero.PointerMove(101, 100, 100).Phase, BoardingGesturePhase.Pressing);
            var r = zero.Advance(350);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(100, 100, 1));
            Eq(zero.PointerUp(101, 100, 360).Outcome, BoardingGestureOutcome.Commit);

            var back = new BatchBoardingGesture(d);
            back.PointerDown(100, 100, 0);
            r = back.PointerMove(130, 100, 350);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            True(r.PreviewCircle != null);
            r = back.PointerMove(105, 100, 380);
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(r.PreviewCircle, null);
            Eq(back.PointerUp(105, 100, 400).Outcome, BoardingGestureOutcome.Cancel);
        });

        Check("gesture: right click cancels when enabled, otherwise leaves mode active", () =>
        {
            var cancel = new BatchBoardingGesture(d);
            cancel.PointerDown(100, 100, 0);
            cancel.PointerMove(200, 100, 350);
            Eq(cancel.Phase, BoardingGesturePhase.Dragging);
            var r = cancel.RightButtonDown();
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.PreviewCircle, null);
            Eq(cancel.PointerUp(200, 100, 360).Outcome, BoardingGestureOutcome.None);

            var keep = new BatchBoardingGesture(d with { CancelOnRightClick = false });
            keep.PointerDown(100, 100, 0);
            keep.PointerMove(200, 100, 350);
            r = keep.RightButtonDown();
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            True(r.PreviewCircle != null);
            Eq(keep.PointerUp(200, 100, 380).Outcome, BoardingGestureOutcome.Commit);
        });

        Check("gesture: external Cancel aborts; idle events ignored", () =>
        {
            var g = new BatchBoardingGesture(d);
            Eq(g.Advance(123).Outcome, BoardingGestureOutcome.None);
            Eq(g.PointerUp(10, 10, 123).Outcome, BoardingGestureOutcome.None);
            Eq(g.RightButtonDown().Outcome, BoardingGestureOutcome.None);
            Eq(g.Cancel().Outcome, BoardingGestureOutcome.None);
            g.PointerDown(100, 100, 0);
            g.PointerMove(200, 150, 350);
            var r = g.Cancel();
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.PreviewCircle, null);
            Eq(g.Phase, BoardingGesturePhase.Idle);
            Eq(g.PointerUp(200, 150, 360).Outcome, BoardingGestureOutcome.None);
        });

        Check("gesture: custom threshold and preview-disabled still commit", () =>
        {
            var s = d with { LongPressMilliseconds = 500, ShowRangePreview = false };
            Eq(s.Validate(out _), true);
            var g = new BatchBoardingGesture(s);
            g.PointerDown(100, 100, 0);
            Eq(g.PointerMove(180, 100, 499).Phase, BoardingGesturePhase.Pressing);
            Eq(g.Advance(499).Phase, BoardingGesturePhase.Pressing);
            var r = g.Advance(500);
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, null);
            r = g.PointerUp(180, 100, 500);
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            Eq(r.Phase, BoardingGesturePhase.Idle);
        });

        Check("gesture: circular range uses floor(distance) radius and per-pixel containment", () =>
        {
            var circle = UiPixelCircle.FromDrag(100, 100, 150, 120);
            Eq(circle, new UiPixelCircle(100, 100, 53));
            True(circle.Contains(100, 100));
            True(circle.Contains(153, 100), "center+radius is on the boundary");
            True(!circle.Contains(154, 100), "one pixel past the radius is outside");
            True(!circle.Contains(153, 101), "diagonal corner of the bounding square is outside the circle");
            Eq(circle.Bounds, new UiPixelRect(100 - 53, 100 - 53, 107, 107));
            // Reverse direction: centre stays the press point, radius is still distance.
            Eq(UiPixelCircle.FromDrag(100, 100, 50, 100), new UiPixelCircle(100, 100, 50));
            // Radius 0 at the origin; (3,4) is exactly 5.
            Eq(UiPixelCircle.FromDrag(100, 100, 100, 100), new UiPixelCircle(100, 100, 0));
            Eq(UiPixelCircle.FromDrag(100, 100, 103, 104), new UiPixelCircle(100, 100, 5));
        });
    }

    // ---------- UnitCameoResolver ----------

    private static void CheckCameoResolver()
    {
        var d = new UnitFilterBarSettings();

        Check("cameo: art section fallback, Image override, missing TypeId and SHP normalization", () =>
        {
            var m = new UnitCameoMetadata("TANK", null, null, null, null, false);
            Eq(UnitCameoResolver.ResolveArtSection(m), "TANK");
            Eq(UnitCameoResolver.ResolveArtSection(m with { RulesImage = "   " }), "TANK");
            Eq(UnitCameoResolver.ResolveArtSection(m with { RulesImage = " TANKART " }), "TANKART");
            Eq(UnitCameoResolver.ResolveArtSection(m with { TypeId = "  ", RulesImage = "ART" }), string.Empty);
            Eq(UnitCameoResolver.NormalizeShpName("TANKICON"), "TANKICON.shp");
            Eq(UnitCameoResolver.NormalizeShpName("TANKICON.SHP"), "TANKICON.SHP");
            Eq(UnitCameoResolver.NormalizeShpName("  Tank.ShP  "), "Tank.ShP");
            Throws<ArgumentNullException>(() => UnitCameoResolver.NormalizeShpName(null!));
            Throws<ArgumentNullException>(() => UnitCameoResolver.Resolve(m, d.MissingCameoAsset, null!));
        });

        Check("cameo: all available chooses art CameoPCX first and probes once", () =>
        {
            var m = new UnitCameoMetadata("TANK", "TANKART", " tankicon.pcx ", "TANKICON", "filedcameo", true);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, d.MissingCameoAsset, (kind, file) =>
            {
                calls.Add((kind, file));
                return kind == CameoDrawSource.CameoPcx;
            });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.CameoPcx, "tankicon.pcx"));
            Seq(calls, new[] { (CameoDrawSource.CameoPcx, "tankicon.pcx") });
        });

        Check("cameo: missing PCX falls back to art Cameo SHP", () =>
        {
            var m = new UnitCameoMetadata("TANK", null, "missing.pcx", "TANKICON", "filed", true);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, d.MissingCameoAsset, (kind, file) =>
            {
                calls.Add((kind, file));
                return kind == CameoDrawSource.CameoShp && file == "TANKICON.shp";
            });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.CameoShp, "TANKICON.shp"));
            Seq(calls, new[] { (CameoDrawSource.CameoPcx, "missing.pcx"), (CameoDrawSource.CameoShp, "TANKICON.shp") });

            var withSuffix = new UnitCameoMetadata("TANK", null, null, "TANK.SHP", null, true);
            choice = UnitCameoResolver.Resolve(withSuffix, d.MissingCameoAsset, (kind, file) => kind == CameoDrawSource.CameoShp);
            Eq(choice, new CameoDrawChoice(CameoDrawSource.CameoShp, "TANK.SHP"));
        });

        Check("cameo: missing art decoys fall back to engine CameoFile SHP with normalization", () =>
        {
            var m = new UnitCameoMetadata("TANK", "TANKART", "missing.pcx", "MISSINGART", " FiledCameo ", true);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, d.MissingCameoAsset, (kind, file) =>
            {
                calls.Add((kind, file));
                return kind == CameoDrawSource.EngineCameoFileShp && file == "FiledCameo.shp";
            });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.EngineCameoFileShp, "FiledCameo.shp"));
            Seq(calls, new[]
            {
                (CameoDrawSource.CameoPcx, "missing.pcx"),
                (CameoDrawSource.CameoShp, "MISSINGART.shp"),
                (CameoDrawSource.EngineCameoFileShp, "FiledCameo.shp"),
            });
        });

        Check("cameo: engine CameoFile failure falls back to configured Mars placeholder PCX", () =>
        {
            var m = new UnitCameoMetadata("TANK", null, null, null, "MISSINGENGINE", true);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, d.MissingCameoAsset, (kind, file) =>
            {
                calls.Add((kind, file));
                return kind == CameoDrawSource.MarsPlaceholderPcx && file == "uinocameo.pcx";
            });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.MarsPlaceholderPcx, "uinocameo.pcx"));
            Seq(calls, new[]
            {
                (CameoDrawSource.EngineCameoFileShp, "MISSINGENGINE.shp"),
                (CameoDrawSource.MarsPlaceholderPcx, "uinocameo.pcx"),
            });
        });

        Check("cameo: placeholder unavailable/empty falls through to engine default SHP", () =>
        {
            var m = new UnitCameoMetadata("TANK", null, null, null, "MISSINGENGINE", true);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, d.MissingCameoAsset, (kind, file) =>
            {
                calls.Add((kind, file));
                return false;
            });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.EngineDefaultMissingCameo, null));
            Seq(calls, new[]
            {
                (CameoDrawSource.EngineCameoFileShp, "MISSINGENGINE.shp"),
                (CameoDrawSource.MarsPlaceholderPcx, "uinocameo.pcx"),
            });

            calls.Clear();
            choice = UnitCameoResolver.Resolve(m, string.Empty, (kind, file) => { calls.Add((kind, file)); return false; });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.EngineDefaultMissingCameo, null));
            Seq(calls, new[] { (CameoDrawSource.EngineCameoFileShp, "MISSINGENGINE.shp") });
        });

        Check("cameo: all unavailable with no engine default gives black fill; empty TypeId skips art sources", () =>
        {
            var m = new UnitCameoMetadata("TANK", null, "a.pcx", "B", "E", false);
            var calls = new List<(CameoDrawSource Kind, string File)>();
            var choice = UnitCameoResolver.Resolve(m, "u.pcx", (kind, file) => { calls.Add((kind, file)); return false; });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.BlackFill, null));
            Seq(calls, new[]
            {
                (CameoDrawSource.CameoPcx, "a.pcx"),
                (CameoDrawSource.CameoShp, "B.shp"),
                (CameoDrawSource.EngineCameoFileShp, "E.shp"),
                (CameoDrawSource.MarsPlaceholderPcx, "u.pcx"),
            });

            var noType = new UnitCameoMetadata(" ", "ART", "a.pcx", "B", "enginefile", false);
            calls.Clear();
            choice = UnitCameoResolver.Resolve(noType, "u.pcx", (kind, file) => { calls.Add((kind, file)); return kind == CameoDrawSource.EngineCameoFileShp; });
            Eq(choice, new CameoDrawChoice(CameoDrawSource.EngineCameoFileShp, "enginefile.shp"));
            Seq(calls, new[] { (CameoDrawSource.EngineCameoFileShp, "enginefile.shp") });
        });
    }

    // ---------- INI configuration loader ----------

    private static void CheckNineSlice()
    {
        Check("nineslice: 24x24 border 8 into 200x164 tiles edges 1:1, keeps corners, no centre", () =>
        {
            var dest = new UiPixelRect(100, 1276, 200, 164);
            var parts = NineSliceGeometry.Compute(dest, 24, 24, 8);
            // source middle span is 8; destination middle is 184 -> 23 tiles each side.
            var top = parts.Where(x => x.Part == NineSlicePart.Top).ToArray();
            Eq(top.Length, 23);
            for (int i = 0; i < top.Length; i++)
            {
                Eq(top[i].Source, new UiPixelRect(8, 0, 8, 8));
                Eq(top[i].Destination, new UiPixelRect(108 + i * 8, 1276, 8, 8));
            }
            Eq(top[^1].Destination.X + top[^1].Destination.Width, 292);
            foreach (NineSlicePart corner in new[] { NineSlicePart.TopLeft, NineSlicePart.TopRight, NineSlicePart.BottomLeft, NineSlicePart.BottomRight })
            {
                NineSlicePlacement c = parts.First(x => x.Part == corner);
                Eq(c.Source.Width, 8); Eq(c.Source.Height, 8); Eq(c.Destination.Width, 8); Eq(c.Destination.Height, 8);
            }
            Eq(parts.First(x => x.Part == NineSlicePart.TopLeft).Source, new UiPixelRect(0, 0, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.TopLeft).Destination, new UiPixelRect(100, 1276, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.TopRight).Source, new UiPixelRect(16, 0, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.TopRight).Destination, new UiPixelRect(292, 1276, 8, 8));
            var left = parts.Where(x => x.Part == NineSlicePart.Left).ToArray();
            Eq(left.Length, 19); // 148 / 8 = 18.5 -> 19 tiles, last clipped to 4
            Eq(left[^1].Source, new UiPixelRect(0, 8, 8, 4));
            Eq(left[^1].Destination, new UiPixelRect(100, 1284 + 18 * 8, 8, 4));
            var right = parts.Where(x => x.Part == NineSlicePart.Right).ToArray();
            Eq(right.Length, 19);
            Eq(right[0].Source, new UiPixelRect(16, 8, 8, 8));
            Eq(right[0].Destination, new UiPixelRect(292, 1284, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.Bottom).Source, new UiPixelRect(8, 16, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.BottomLeft).Destination, new UiPixelRect(100, 1432, 8, 8));
            Eq(parts.First(x => x.Part == NineSlicePart.BottomRight).Destination, new UiPixelRect(292, 1432, 8, 8));
            // No centre: every destination lies outside the interior rectangle.
            True(parts.All(x => x.Destination.X < 100 + 8 || x.Destination.X + x.Destination.Width > 292
                || x.Destination.Y < 1276 + 8 || x.Destination.Y + x.Destination.Height > 1432));
            // Tiles must not overlap and cover exactly the border band.
            int area = parts.Sum(x => x.Destination.Width * x.Destination.Height);
            Eq(area, 200 * 164 - 184 * 148);
            True(parts.All(x => x.Source.X >= 0 && x.Source.Y >= 0 && x.Source.X + x.Source.Width <= 24 && x.Source.Y + x.Source.Height <= 24));
            True(parts.All(x => x.Destination.X >= 100 && x.Destination.Y >= 1276 && x.Destination.X + x.Destination.Width <= 300 && x.Destination.Y + x.Destination.Height <= 1440));
        });

        Check("nineslice: real uiext.pcx 472x448 border 8 into 200x164 crops edge middles 1:1 (no stretch)", () =>
        {
            var dest = new UiPixelRect(0, 1276, 200, 164);
            var parts = NineSliceGeometry.Compute(dest, 472, 448, 8);
            Eq(parts.Count, 8);
            foreach (NineSlicePart p in Enum.GetValues<NineSlicePart>())
                True(parts.Any(x => x.Part == p), "missing " + p);
            // Top: source middle 456 wide, destination middle 184 -> centred crop starts at 8+(456-184)/2 = 144.
            var top = parts.Single(x => x.Part == NineSlicePart.Top);
            Eq(top.Source, new UiPixelRect(144, 0, 184, 8));
            Eq(top.Destination, new UiPixelRect(8, 1276, 184, 8));
            // Bottom similarly at source rows 440..448.
            Eq(parts.Single(x => x.Part == NineSlicePart.Bottom).Source, new UiPixelRect(144, 440, 184, 8));
            // Left: source middle 432 tall, destination middle 148 -> y=8+(432-148)/2=150.
            Eq(parts.Single(x => x.Part == NineSlicePart.Left).Source, new UiPixelRect(0, 150, 8, 148));
            Eq(parts.Single(x => x.Part == NineSlicePart.Right).Source, new UiPixelRect(464, 150, 8, 148));
            Eq(parts.Single(x => x.Part == NineSlicePart.TopLeft).Source, new UiPixelRect(0, 0, 8, 8));
            Eq(parts.Single(x => x.Part == NineSlicePart.TopRight).Source, new UiPixelRect(464, 0, 8, 8));
            Eq(parts.Single(x => x.Part == NineSlicePart.BottomLeft).Source, new UiPixelRect(0, 440, 8, 8));
            Eq(parts.Single(x => x.Part == NineSlicePart.BottomRight).Source, new UiPixelRect(464, 440, 8, 8));
            int area = parts.Sum(x => x.Destination.Width * x.Destination.Height);
            Eq(area, 200 * 164 - 184 * 148);
            // Every edge sample must be 1:1 in both directions for the real asset (no scaling).
            foreach (NineSlicePlacement p in parts)
            {
                Eq(p.Source.Width, p.Destination.Width);
                Eq(p.Source.Height, p.Destination.Height);
            }
        });

        Check("nineslice: degenerate inputs yield empty; border clamps to image/destination half; tiling bounded", () =>
        {
            var d = new UiPixelRect(0, 0, 200, 164);
            Eq(NineSliceGeometry.Compute(d, 24, 24, 0).Count, 0);
            Eq(NineSliceGeometry.Compute(d, 0, 24, 8).Count, 0);
            Eq(NineSliceGeometry.Compute(new UiPixelRect(0, 0, 0, 10), 24, 24, 8).Count, 0);
            // 24x24 image with border 8 requested, but dest only 10 wide: border clamps to 5.
            var small = NineSliceGeometry.Compute(new UiPixelRect(0, 0, 10, 10), 24, 24, 8);
            True(small.Count > 0);
            Eq(small.First(x => x.Part == NineSlicePart.TopLeft).Destination.Width, 5);
            // A tiny source edge must not explode into unbounded nodes: capped to the stretched fallback.
            var tiny = NineSliceGeometry.Compute(new UiPixelRect(0, 0, 2048, 2048), 16, 16, 1);
            True(tiny.Count <= 4 + 4 * NineSliceGeometry.MaxTilesPerEdge,
                "tile count must stay within the bounded node pool, got " + tiny.Count);
        });
    }

    private static void CheckConfigLoader()
    {
        var defaultsUnit = new UnitFilterBarSettings();
        var defaultsSelection = new SelectionHighlightSettings();
        var defaultsBatch = new BatchBoardingSettings();

        Check("config: docs/ini template uses physical engine sections and yields exact code defaults", () =>
        {
            string path = Path.Combine(AppContext.BaseDirectory, "mars.example.ini");
            True(File.Exists(path), "copied INI template must exist at " + path);
            string templateText = File.ReadAllText(path);
            string[] physicalSections =
            {
                "[Oreo.Extensions.Mars.UI.UnitFilterBar]",
                "[Oreo.Extensions.Mars.UI.SelectionHighlight]",
                "[Oreo.Extensions.Mars.UI.BatchBoarding]",
            };
            foreach (string physical in physicalSections)
                True(templateText.Contains(physical, StringComparison.Ordinal), "template must author engine-readable physical section " + physical);
            True(!templateText.Contains("\n[Mars.UI.", StringComparison.Ordinal), "template must not author logical-only [Mars.UI.*] section headers");
            // 纯加载器不使用 SDK，逻辑节名保持 Mars.UI.*；这里仅把物理节头换回逻辑名喂给它。
            var doc = MarsIniDocument.Parse(templateText.Replace("[Oreo.Extensions.Mars.UI.", "[Mars.UI."));
            Eq(UiSettingsLoader.LoadUnitFilterBar(doc), defaultsUnit);
            Eq(UiSettingsLoader.LoadSelectionHighlight(doc), defaultsSelection);
            Eq(UiSettingsLoader.LoadBatchBoarding(doc), defaultsBatch);
            True(doc.TryGetValue("Mars.UI.UnitFilterBar", "Enabled", out string? raw) && raw == "true");
        });

        Check("config: missing sections and empty document yield defaults", () =>
        {
            var empty = MarsIniDocument.Parse(string.Empty);
            Eq(UiSettingsLoader.LoadUnitFilterBar(empty), defaultsUnit);
            Eq(UiSettingsLoader.LoadSelectionHighlight(empty), defaultsSelection);
            Eq(UiSettingsLoader.LoadBatchBoarding(empty), defaultsBatch);
            var partial = MarsIniDocument.Parse("[Mars.UI.SelectionHighlight]\nEnabled=no\nRiseMilliseconds=\n");
            var loaded = UiSettingsLoader.LoadSelectionHighlight(partial);
            Eq(loaded.Enabled, false);
            Eq(loaded.RiseMilliseconds, defaultsSelection.RiseMilliseconds);
            Eq(loaded.FadeMilliseconds, defaultsSelection.FadeMilliseconds);
        });

        Check("config: every UnitFilterBar key maps and validates", () =>
        {
            var doc = MarsIniDocument.Parse(string.Join("\n", new[]
            {
                "[Mars.UI.UnitFilterBar]",
                "Enabled=no", "Columns=2", "Rows=4", "CellWidth=80", "CellHeight=52", "CellGap=3",
                "BorderWidth=4", "FrameAsset=custom.pcx", "FallbackFrameAsset=fallback.pcx", "LeftOffset=12", "BottomMargin=16",
                "ShowEmptySlots=no", "HideInsignificant=no", "HideDontScore=no",
                "BackgroundColor=1, 2, 3", "HighlightColor=250,240,10", "HighlightSelectedGroups=false",
                "MissingCameoAsset=other.pcx",
            }));
            var loaded = UiSettingsLoader.LoadUnitFilterBar(doc);
            var expected = new UnitFilterBarSettings
            {
                Enabled = false, Columns = 2, Rows = 4, CellWidth = 80, CellHeight = 52, CellGap = 3,
                BorderWidth = 4, FrameAsset = "custom.pcx", FallbackFrameAsset = "fallback.pcx", LeftOffset = 12, BottomMargin = 16,
                ShowEmptySlots = false, HideInsignificant = false, HideDontScore = false,
                BackgroundColor = new UiRgbColor(1, 2, 3), HighlightColor = new UiRgbColor(250, 240, 10),
                HighlightSelectedGroups = false, MissingCameoAsset = "other.pcx",
            };
            Eq(loaded, expected);
            Eq(loaded.Validate(out _), true);
        });

        Check("config: every SelectionHighlight key maps and validates", () =>
        {
            var doc = MarsIniDocument.Parse(string.Join("\n", new[]
            {
                "[Mars.UI.SelectionHighlight]", "Enabled=no", "RiseMilliseconds=80", "FadeMilliseconds=300",
                "PeakPercent=60", "MaxIntensity=1800", "PeakExtraIntensity=500", "StrengthScale=2000",
                "ApplyToInfantry=no", "ApplyToVehicles=no", "ApplyToAircraft=no", "ApplyToBuildings=no",
                "ApplyToBuildingAnims=no", "SuppressCloaked=no", "SuppressForceShield=no", "SuppressIronCurtain=no",
            }));
            var loaded = UiSettingsLoader.LoadSelectionHighlight(doc);
            var expected = new SelectionHighlightSettings
            {
                Enabled = false, RiseMilliseconds = 80, FadeMilliseconds = 300, PeakPercent = 60,
                MaxIntensity = 1800, PeakExtraIntensity = 500, StrengthScale = 2000,
                ApplyToInfantry = false, ApplyToVehicles = false, ApplyToAircraft = false,
                ApplyToBuildings = false, ApplyToBuildingAnims = false, SuppressCloaked = false,
                SuppressForceShield = false, SuppressIronCurtain = false,
            };
            Eq(loaded, expected);
            Eq(loaded.Validate(out _), true);
        });

        Check("config: every BatchBoarding key maps and enum is case-insensitive", () =>
        {
            var doc = MarsIniDocument.Parse(string.Join("\n", new[]
            {
                "[Mars.UI.BatchBoarding]", "Enabled=no", "LongPressMilliseconds=500", "DragDeadzonePixels=0",
                "AllocationMode=fillfirst", "OwnCarriersOnly=no", "IncludeGroundCarriers=no", "IncludeAirCarriers=no",
                "IncludeNavalCarriers=no", "IncludeBuildingCarriers=yes", "ShowRangePreview=no",
                "PreviewFillColor=10, 20, 30, 40", "PreviewBorderColor=200,210,220,230", "CancelOnRightClick=no",
            }));
            var loaded = UiSettingsLoader.LoadBatchBoarding(doc);
            var expected = new BatchBoardingSettings
            {
                Enabled = false, LongPressMilliseconds = 500, DragDeadzonePixels = 0,
                AllocationMode = BoardingAllocationMode.FillFirst, OwnCarriersOnly = false,
                IncludeGroundCarriers = false, IncludeAirCarriers = false, IncludeNavalCarriers = false,
                IncludeBuildingCarriers = true, ShowRangePreview = false,
                PreviewFillColor = new UiRgbaColor(10, 20, 30, 40), PreviewBorderColor = new UiRgbaColor(200, 210, 220, 230),
                CancelOnRightClick = false,
            };
            Eq(loaded, expected);
            Eq(loaded.Validate(out _), true);
        });

        Check("config: boolean spellings and section/key case-insensitivity", () =>
        {
            var trueCases = new[] { "true", "TRUE", "yes", "Yes", "1", " 1 " };
            var falseCases = new[] { "false", "FALSE", "no", "No", "0", " 0 " };
            foreach (string token in trueCases)
            {
                var doc = MarsIniDocument.Parse("[mars.ui.selection_highlight]\r\napplyToInfantry = " + token + "\r\n");
                Eq(UiSettingsLoader.LoadSelectionHighlight(doc).ApplyToInfantry, true, token);
            }
            foreach (string token in falseCases)
            {
                var doc = MarsIniDocument.Parse("[MARS.UI.SELECTIONHIGHLIGHT]\nApplyToInfantry=" + token + "\n");
                Eq(UiSettingsLoader.LoadSelectionHighlight(doc).ApplyToInfantry, false, token);
            }
        });

        Check("config: explicit empty strings differ from missing keys", () =>
        {
            var empty = MarsIniDocument.Parse("[Mars.UI.UnitFilterBar]\nFrameAsset=\nFallbackFrameAsset=\nMissingCameoAsset=   \n");
            var loaded = UiSettingsLoader.LoadUnitFilterBar(empty);
            Eq(loaded.FrameAsset, string.Empty);
            Eq(loaded.FallbackFrameAsset, string.Empty);
            Eq(loaded.MissingCameoAsset, string.Empty);
            Eq(loaded.Validate(out _), true);
            var missing = MarsIniDocument.Parse("[Mars.UI.UnitFilterBar]\nColumns=3\n");
            Eq(UiSettingsLoader.LoadUnitFilterBar(missing).FrameAsset, defaultsUnit.FrameAsset);
            Eq(UiSettingsLoader.LoadUnitFilterBar(missing).MissingCameoAsset, defaultsUnit.MissingCameoAsset);
        });

        Check("config: unknown keys are ignored and duplicate keys last-win in docs parser", () =>
        {
            var doc = MarsIniDocument.Parse("[Mars.UI.SelectionHighlight]\nFutureKey=whatever\nRiseMilliseconds=111\nRiseMilliseconds=222\n");
            Eq(UiSettingsLoader.LoadSelectionHighlight(doc).RiseMilliseconds, 222);
        });

        Check("config: invalid scalar types/ranges/enums/colors identify section key raw reason", () =>
        {
            void Bad(string ini, string section, string key)
            {
                var doc = MarsIniDocument.Parse(ini);
                MarsConfigException ex = Throws<MarsConfigException>(() =>
                {
                    if (section == UiSettingsLoader.UnitFilterBarSection) UiSettingsLoader.LoadUnitFilterBar(doc);
                    else if (section == UiSettingsLoader.SelectionHighlightSection) UiSettingsLoader.LoadSelectionHighlight(doc);
                    else UiSettingsLoader.LoadBatchBoarding(doc);
                });
                Eq(ex.Section, section, key);
                Eq(ex.Key, key);
                True(ex.RawValue != null && ex.RawValue.Length > 0, "raw value recorded");
                True(ex.Reason.Length > 0, "reason recorded");
                True(ex.Message.Contains("[" + section + "]") && ex.Message.Contains(key) && ex.Message.Contains(ex.RawValue!), "message locates error");
            }

            Bad("[Mars.UI.UnitFilterBar]\nEnabled=on\n", UiSettingsLoader.UnitFilterBarSection, "Enabled");
            Bad("[Mars.UI.UnitFilterBar]\nColumns=abc\n", UiSettingsLoader.UnitFilterBarSection, "Columns");
            Bad("[Mars.UI.UnitFilterBar]\nColumns=0\n", UiSettingsLoader.UnitFilterBarSection, "Columns");
            Bad("[Mars.UI.UnitFilterBar]\nCellWidth=15\n", UiSettingsLoader.UnitFilterBarSection, "CellWidth");
            Bad("[Mars.UI.UnitFilterBar]\nCellHeight=257\n", UiSettingsLoader.UnitFilterBarSection, "CellHeight");
            Bad("[Mars.UI.UnitFilterBar]\nCellGap=-1\n", UiSettingsLoader.UnitFilterBarSection, "CellGap");
            Bad("[Mars.UI.UnitFilterBar]\nBorderWidth=65\n", UiSettingsLoader.UnitFilterBarSection, "BorderWidth");
            Bad("[Mars.UI.UnitFilterBar]\nLeftOffset=-4097\n", UiSettingsLoader.UnitFilterBarSection, "LeftOffset");
            Bad("[Mars.UI.UnitFilterBar]\nBottomMargin=4097\n", UiSettingsLoader.UnitFilterBarSection, "BottomMargin");
            Bad("[Mars.UI.UnitFilterBar]\nBackgroundColor=1,2\n", UiSettingsLoader.UnitFilterBarSection, "BackgroundColor");
            Bad("[Mars.UI.UnitFilterBar]\nBackgroundColor=1,2,999\n", UiSettingsLoader.UnitFilterBarSection, "BackgroundColor");
            Bad("[Mars.UI.UnitFilterBar]\nHighlightColor=1,2,3,4\n", UiSettingsLoader.UnitFilterBarSection, "HighlightColor");
            Bad("[Mars.UI.UnitFilterBar]\nColumns=3\nRows=4\n", UiSettingsLoader.UnitFilterBarSection, "Columns/Rows");
            Bad("[Mars.UI.SelectionHighlight]\nRiseMilliseconds=0\n", UiSettingsLoader.SelectionHighlightSection, "RiseMilliseconds");
            Bad("[Mars.UI.SelectionHighlight]\nFadeMilliseconds=10001\n", UiSettingsLoader.SelectionHighlightSection, "FadeMilliseconds");
            Bad("[Mars.UI.SelectionHighlight]\nPeakPercent=101\n", UiSettingsLoader.SelectionHighlightSection, "PeakPercent");
            Bad("[Mars.UI.SelectionHighlight]\nMaxIntensity=6001\n", UiSettingsLoader.SelectionHighlightSection, "MaxIntensity");
            Bad("[Mars.UI.SelectionHighlight]\nMaxIntensity=1500\nPeakExtraIntensity=1501\n", UiSettingsLoader.SelectionHighlightSection, "PeakExtraIntensity");
            Bad("[Mars.UI.SelectionHighlight]\nStrengthScale=0\n", UiSettingsLoader.SelectionHighlightSection, "StrengthScale");
            Bad("[Mars.UI.SelectionHighlight]\nSuppressIronCurtain=maybe\n", UiSettingsLoader.SelectionHighlightSection, "SuppressIronCurtain");
            Bad("[Mars.UI.BatchBoarding]\nLongPressMilliseconds=49\n", UiSettingsLoader.BatchBoardingSection, "LongPressMilliseconds");
            Bad("[Mars.UI.BatchBoarding]\nDragDeadzonePixels=257\n", UiSettingsLoader.BatchBoardingSection, "DragDeadzonePixels");
            Bad("[Mars.UI.BatchBoarding]\nAllocationMode=Nearest\n", UiSettingsLoader.BatchBoardingSection, "AllocationMode");
            Bad("[Mars.UI.BatchBoarding]\nPreviewFillColor=1,2,3\n", UiSettingsLoader.BatchBoardingSection, "PreviewFillColor");
            Bad("[Mars.UI.BatchBoarding]\nPreviewBorderColor=1,2,3,999\n", UiSettingsLoader.BatchBoardingSection, "PreviewBorderColor");
            Bad("[Mars.UI.BatchBoarding]\nCancelOnRightClick=nah\n", UiSettingsLoader.BatchBoardingSection, "CancelOnRightClick");
        });

        Check("config: parse errors carry line number; custom source interface works", () =>
        {
            var ex = Throws<MarsIniParseException>(() => MarsIniDocument.Parse("\n[Mars.UI.UnitFilterBar]\nno equals here\n"));
            Eq(ex.LineNumber, 3);
            Throws<MarsIniParseException>(() => MarsIniDocument.Parse("Key=1\n"));
            Throws<MarsIniParseException>(() => MarsIniDocument.Parse("[Broken\n"));
            Throws<MarsIniParseException>(() => MarsIniDocument.Parse("[]\n"));
            var source = new DictionarySource();
            source.Set("Mars.UI.SelectionHighlight", "RiseMilliseconds", "150");
            Eq(UiSettingsLoader.LoadSelectionHighlight(source).RiseMilliseconds, 150);
            Eq(UiSettingsLoader.LoadSelectionHighlight(source).FadeMilliseconds, defaultsSelection.FadeMilliseconds);
        });
    }

    private sealed class DictionarySource : IMarsIniSource
    {
        private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.OrdinalIgnoreCase);
        public void Set(string section, string key, string value)
        {
            if (!_sections.TryGetValue(section, out var values))
            {
                values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _sections[section] = values;
            }
            values[key] = value;
        }
        public bool TryGetValue(string section, string key, out string? rawValue)
        {
            if (_sections.TryGetValue(section, out var values) && values.TryGetValue(key, out string? v))
            {
                rawValue = v;
                return true;
            }
            rawValue = null;
            return false;
        }
    }

    // ---------- BatchBoardingSession ----------

    private static void CheckBatchBoardingSession()
    {
        var d = new BatchBoardingSettings();

        Check("session: freezes selection at threshold, later changes ignored, commit carries circle and frozen units", () =>
        {
            var s = new BatchBoardingSession(d);
            var r = s.PointerDown(100, 100, 1000, new ulong[] { 5, 2, 4 });
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            Eq(r.CommitIntent, null);
            Eq(s.Frozen, false);
            Eq(s.FrozenUnitHandles.Count, 0);

            r = s.PointerMove(150, 120, 1100, new ulong[] { 9, 8 });
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(s.Frozen, false);

            r = s.Advance(1349, new ulong[] { 100 });
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            Eq(s.Frozen, false);

            r = s.Advance(1350, new ulong[] { 7, 3 });
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(100, 100, 53));
            Eq(r.CommitIntent, null);
            Eq(s.Frozen, true);
            Seq(s.FrozenUnitHandles, new ulong[] { 3, 7 });

            r = s.PointerMove(180, 140, 1400, new ulong[] { 1, 2, 3 });
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, (UiPixelCircle?)new UiPixelCircle(100, 100, 89));
            Seq(s.FrozenUnitHandles, new ulong[] { 3, 7 });

            r = s.PointerUp(180, 140, 1500, new ulong[] { 99 });
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            Eq(r.PreviewCircle, null);
            True(r.CommitIntent != null);
            Eq(r.CommitIntent!.ScreenCircle, new UiPixelCircle(100, 100, 89));
            Seq(r.CommitIntent.FrozenUnitHandles, new ulong[] { 3, 7 });
            Eq(s.Frozen, false);
            Eq(s.FrozenUnitHandles.Count, 0);
        });

        Check("session: vanilla short press and long-press-no-drag cancel produce no intent or retained freeze", () =>
        {
            var s = new BatchBoardingSession(d);
            s.PointerDown(100, 100, 1000, new ulong[] { 2, 1 });
            var r = s.PointerUp(102, 101, 1349, new ulong[] { 3 });
            Eq(r.Outcome, BoardingGestureOutcome.Vanilla);
            Eq(r.CommitIntent, null);
            Eq(s.Frozen, false);
            Eq(s.FrozenUnitHandles.Count, 0);

            r = s.PointerDown(100, 100, 2000, new ulong[] { 5, 4 });
            Eq(r.Phase, BoardingGesturePhase.Pressing);
            r = s.PointerUp(100, 100, 2350, new ulong[] { 6 });
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.CommitIntent, null);
            Eq(s.Frozen, false);
            Eq(s.FrozenUnitHandles.Count, 0);
        });

        Check("session: release event alone crossing threshold+drag freezes and commits with final circle", () =>
        {
            var s = new BatchBoardingSession(d);
            s.PointerDown(100, 100, 1000, new ulong[] { 5, 1 });
            Eq(s.Frozen, false);
            var r = s.PointerUp(130, 100, 1350, new ulong[] { 8, 2 });
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            True(r.CommitIntent != null);
            Eq(r.CommitIntent!.ScreenCircle, new UiPixelCircle(100, 100, 30));
            Seq(r.CommitIntent.FrozenUnitHandles, new ulong[] { 2, 8 });
            Eq(s.Frozen, false);
        });

        Check("session: dragging back into deadzone cancels, no intent, clears frozen snapshot", () =>
        {
            var s = new BatchBoardingSession(d);
            s.PointerDown(100, 100, 0, new ulong[] { 5 });
            var r = s.Advance(350, new ulong[] { 5 });
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(s.Frozen, true);
            Seq(s.FrozenUnitHandles, new ulong[] { 5 });
            r = s.PointerMove(130, 100, 380, new ulong[] { 9 });
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Seq(s.FrozenUnitHandles, new ulong[] { 5 });
            r = s.PointerMove(105, 100, 390, new ulong[] { 10 });
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(r.PreviewCircle, null);
            r = s.PointerUp(105, 100, 400, new ulong[] { 11 });
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.CommitIntent, null);
            Eq(s.Frozen, false);
            Eq(s.FrozenUnitHandles.Count, 0);
        });

        Check("session: right click default cancels/clears; disabled cancel keeps threshold-time frozen snapshot", () =>
        {
            var cancel = new BatchBoardingSession(d);
            cancel.PointerDown(100, 100, 0, new ulong[] { 4, 2 });
            cancel.PointerMove(200, 100, 350, new ulong[] { 7 });
            Seq(cancel.FrozenUnitHandles, new ulong[] { 7 });
            var r = cancel.RightButtonDown();
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.CommitIntent, null);
            Eq(cancel.Frozen, false);
            Eq(cancel.PointerUp(200, 100, 360, new ulong[] { 9 }).Outcome, BoardingGestureOutcome.None);

            var keep = new BatchBoardingSession(d with { CancelOnRightClick = false });
            keep.PointerDown(100, 100, 0, new ulong[] { 4, 2 });
            keep.PointerMove(200, 100, 350, new ulong[] { 7 });
            r = keep.RightButtonDown();
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.Outcome, BoardingGestureOutcome.None);
            Eq(r.CommitIntent, null);
            Eq(keep.Frozen, true);
            Seq(keep.FrozenUnitHandles, new ulong[] { 7 });
            r = keep.PointerUp(200, 100, 400, new ulong[] { 9 });
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            True(r.CommitIntent != null);
            Eq(r.CommitIntent!.ScreenCircle, new UiPixelCircle(100, 100, 100));
            Seq(r.CommitIntent.FrozenUnitHandles, new ulong[] { 7 });
        });

        Check("session: external Cancel clears, disabled session does nothing, preview-off still yields circle", () =>
        {
            var c = new BatchBoardingSession(d);
            c.PointerDown(100, 100, 0, new ulong[] { 4, 2 });
            c.Advance(350, new ulong[] { 4, 2 });
            Eq(c.Frozen, true);
            var r = c.Cancel();
            Eq(r.Outcome, BoardingGestureOutcome.Cancel);
            Eq(r.CommitIntent, null);
            Eq(c.Frozen, false);
            Eq(c.FrozenUnitHandles.Count, 0);
            Eq(c.PointerUp(100, 100, 400, new ulong[] { 4 }).Outcome, BoardingGestureOutcome.None);

            var off = new BatchBoardingSession(d with { Enabled = false });
            r = off.PointerDown(10, 10, 0, new ulong[] { 1 });
            Eq(r.Phase, BoardingGesturePhase.Idle);
            Eq(off.Frozen, false);
            Eq(off.PointerMove(50, 50, 500, new ulong[] { 1 }).Outcome, BoardingGestureOutcome.None);
            Eq(off.Advance(500, new ulong[] { 1 }).CommitIntent, null);
            Eq(off.PointerUp(50, 50, 500, new ulong[] { 1 }).Outcome, BoardingGestureOutcome.None);

            var noPreview = new BatchBoardingSession(d with { ShowRangePreview = false });
            noPreview.PointerDown(100, 100, 0, new ulong[] { 2, 1 });
            r = noPreview.Advance(350, new ulong[] { 3 });
            Eq(r.Phase, BoardingGesturePhase.Ready);
            Eq(r.PreviewCircle, null);
            Eq(noPreview.Frozen, true);
            r = noPreview.PointerMove(180, 100, 400, new ulong[] { 9 });
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, null);
            r = noPreview.PointerUp(180, 100, 410, new ulong[] { 9 });
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            True(r.CommitIntent != null);
            Eq(r.CommitIntent!.ScreenCircle, new UiPixelCircle(100, 100, 80));
            Seq(r.CommitIntent.FrozenUnitHandles, new ulong[] { 3 });
        });

        Check("session: invalid settings/duplicate handles/null selection rejected", () =>
        {
            Throws<ArgumentException>(() => new BatchBoardingSession(d with { DragDeadzonePixels = -1 }));
            var s = new BatchBoardingSession(d);
            Throws<ArgumentException>(() => s.PointerDown(0, 0, 0, new ulong[] { 1, 1 }));
            Throws<ArgumentNullException>(() => s.PointerDown(0, 0, 0, null!));
            Throws<ArgumentNullException>(() => s.Advance(0, null!));
            Seq(s.FrozenUnitHandles, Array.Empty<ulong>());
        });
    }

    // ---------- UnitFilterBarPresenter ----------

    private static void CheckUnitFilterBarPresenter()
    {
        var d = new UnitFilterBarSettings();
        var first = new[]
        {
            Own(1, "TANK_A", groupAs: "TankGroup"),
            Own(2, "E2"),
        };
        var secondSameSortedKeys = new[]
        {
            Own(9, "E2"),
            Own(10, "TANK_B", groupAs: "TankGroup"),
        };

        Check("presenter: invalid settings rejected; first refresh builds in first-seen order", () =>
        {
            Throws<ArgumentException>(() => new UnitFilterBarPresenter(d with { Columns = 0 }));
            var p = new UnitFilterBarPresenter(d);
            Eq(p.Capacity, 9);
            Eq(p.Groups.Count, 0);
            Eq(p.Refresh(first), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "TankGroup", "E2" });
            Seq(p.Groups.Select(g => g.RepresentativeTypeId), new[] { "TANK_A", "E2" });
            Seq(p.Groups.Select(g => g.RepresentativeHandle), new ulong[] { 1, 2 });
        });

        Check("presenter: same sorted key set does not rebuild, preserving old order and representatives", () =>
        {
            var p = new UnitFilterBarPresenter(d);
            Eq(p.Refresh(first), true);
            Eq(p.Refresh(secondSameSortedKeys), false);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "TankGroup", "E2" });
            Seq(p.Groups.Select(g => g.RepresentativeHandle), new ulong[] { 1, 2 });
            Eq(UnitFilterBarCore.BuildGroups(secondSameSortedKeys, d)[0].GroupKey, "E2", "raw scan would differ");
        });

        Check("presenter: adding/removing/changing key set rebuilds with new scan order and representatives", () =>
        {
            var p = new UnitFilterBarPresenter(d);
            p.Refresh(first);
            p.Refresh(secondSameSortedKeys);
            var added = secondSameSortedKeys.Concat(new[] { Own(11, "E3") }).ToArray();
            Eq(p.Refresh(added), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "E2", "TankGroup", "E3" });
            Seq(p.Groups.Select(g => g.RepresentativeHandle), new ulong[] { 9, 10, 11 });
            Eq(p.Refresh(secondSameSortedKeys), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "E2", "TankGroup" });
            var swapped = new[] { Own(21, "E9"), Own(22, "E2") };
            Eq(p.Refresh(swapped), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "E9", "E2" });
            Seq(p.Groups.Select(g => g.RepresentativeHandle), new ulong[] { 21, 22 });
        });

        Check("presenter: Reset clears display and next refresh rebuilds; capacity truncation follows settings", () =>
        {
            var p = new UnitFilterBarPresenter(d with { Columns = 2, Rows = 1 });
            Eq(p.Capacity, 2);
            var three = new[] { Own(1, "A"), Own(2, "B"), Own(3, "C") };
            Eq(p.Refresh(three), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "A", "B" });
            p.Reset();
            Eq(p.Groups.Count, 0);
            Eq(p.Refresh(three), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "A", "B" });
            var off = new UnitFilterBarPresenter(d with { Enabled = false });
            Eq(off.Refresh(first), false);
            Eq(off.Groups.Count, 0);
        });
    }

    // ---------- INI-driven pure contract scenarios ----------

    private static void CheckIniDrivenScenarios()
    {
        Check("scenario: custom INI changes highlight curve applied by tracker/core", () =>
        {
            var doc = MarsIniDocument.Parse("[Mars.UI.SelectionHighlight]\nRiseMilliseconds=50\nFadeMilliseconds=50\nPeakPercent=100\nPeakExtraIntensity=100\nMaxIntensity=2000\n");
            var settings = UiSettingsLoader.LoadSelectionHighlight(doc);
            var tracker = new SelectionHighlightTracker(settings);
            var key = new HighlightObjectKey(7, 77);
            tracker.Advance(1000, new[] { key }, new[] { key });
            var r = tracker.Advance(1025, new[] { key }, new[] { key });
            Eq(r.Observed[0].Strength, 500);
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 25, false, false, false, settings), 1050);
            Eq(r.Observed[0].Finished, false);
            r = tracker.Advance(1075, new[] { key }, new[] { key });
            Eq(r.Observed[0].Strength, SelectionHighlightCore.ComputeStrength(75, settings));
            Eq(SelectionHighlightCore.EvaluateForObject(1000, 50, false, false, false, settings), 1100);
            r = tracker.Advance(1100, new[] { key }, new[] { key });
            Eq(r.Observed[0].Strength, 0);
            Eq(r.Observed[0].Finished, true);
        });

        Check("scenario: custom INI drives unit bar layout/capacity through presenter", () =>
        {
            var doc = MarsIniDocument.Parse("[Mars.UI.UnitFilterBar]\nColumns=2\nRows=1\nCellWidth=64\nCellHeight=50\nCellGap=3\nBorderWidth=4\nLeftOffset=10\nBottomMargin=20\nShowEmptySlots=no\nHighlightColor=1,2,3\n");
            var settings = UiSettingsLoader.LoadUnitFilterBar(doc);
            var layout = UnitFilterBarCore.ComputeLayout(100, 200, 800, 600, settings);
            Eq(layout.Total, new UiPixelRect(110, 722, 139, 58));
            Eq(layout.Cells.Count, 2);
            Eq(layout.Cells[0], new UiPixelRect(114, 726, 64, 50));
            Eq(layout.Cells[1], new UiPixelRect(181, 726, 64, 50));
            Eq(settings.HighlightColor, new UiRgbColor(1, 2, 3));
            Eq(settings.ShowEmptySlots, false);
            var p = new UnitFilterBarPresenter(settings);
            Eq(p.Capacity, 2);
            Eq(p.Refresh(new[] { Own(10, "TANK_A", "TankGroup"), Own(20, "E2"), Own(30, "E3") }), true);
            Seq(p.Groups.Select(g => g.GroupKey), new[] { "TankGroup", "E2" });
            Seq(UnitFilterBarCore.SelectDeselectHandles(new[] { Own(10, "TANK_A", "TankGroup"), Own(20, "E2"), Own(30, "E3") }, "TankGroup", settings), new ulong[] { 20, 30 });
        });

        Check("scenario: custom INI drives gesture session into FillFirst planner", () =>
        {
            var doc = MarsIniDocument.Parse("[Mars.UI.BatchBoarding]\nLongPressMilliseconds=500\nDragDeadzonePixels=0\nAllocationMode=FillFirst\nShowRangePreview=no\nCancelOnRightClick=no\n");
            var settings = UiSettingsLoader.LoadBatchBoarding(doc);
            var session = new BatchBoardingSession(settings);
            var carriers = new[] { new BoardingCarrierSlot(30UL, 3), new BoardingCarrierSlot(10UL, 3), new BoardingCarrierSlot(20UL, 2) };
            session.PointerDown(100, 100, 1000, new ulong[] { 6, 2, 4, 1, 5, 3 });
            Eq(session.PointerMove(101, 100, 1250, new ulong[] { 6, 2, 4, 1, 5, 3 }).Phase, BoardingGesturePhase.Pressing);
            Eq(session.Advance(1499, new ulong[] { 6, 2, 4, 1, 5, 3 }).Phase, BoardingGesturePhase.Pressing);
            var r = session.Advance(1500, new ulong[] { 6, 2, 4, 1, 5, 3 });
            Eq(r.Phase, BoardingGesturePhase.Dragging);
            Eq(r.PreviewCircle, null, "preview disabled by INI");
            Seq(session.FrozenUnitHandles, new ulong[] { 1, 2, 3, 4, 5, 6 });
            r = session.PointerUp(180, 100, 1510, new ulong[] { 99 });
            Eq(r.Outcome, BoardingGestureOutcome.Commit);
            True(r.CommitIntent != null);
            Eq(r.CommitIntent!.ScreenCircle, new UiPixelCircle(100, 100, 80));
            var plan = BatchBoardingPlanner.Plan(r.CommitIntent.FrozenUnitHandles, carriers, settings, (_, _) => true);
            Seq(plan.Assignments, new[]
            {
                new BoardingAssignment(1, 10), new BoardingAssignment(2, 10), new BoardingAssignment(3, 10),
                new BoardingAssignment(4, 20), new BoardingAssignment(5, 20), new BoardingAssignment(6, 30),
            });
            Eq(plan.UnassignedUnits.Count, 0);
        });
    }

    // ---------- assertions ----------

    private static void Check(string name, Action body)
    {
        try
        {
            body();
            _passed++;
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception ex)
        {
            _failed++;
            Console.WriteLine($"FAIL {name}: {ex.Message}");
        }
    }

    private static void True(bool condition, string what = "")
    {
        if (!condition) throw new InvalidOperationException("expected true " + what);
    }

    private static void Eq<T>(T actual, T expected, string what = "")
    {
        if (!EqualityComparer<T>.Default.Equals(actual, expected))
        {
            throw new InvalidOperationException($"expected {expected}, got {actual} {what}".TrimEnd());
        }
    }

    private static void Seq<T>(IEnumerable<T> actual, IEnumerable<T> expected, string what = "")
    {
        var a = actual.ToArray();
        var e = expected.ToArray();
        if (!a.SequenceEqual(e))
        {
            throw new InvalidOperationException($"expected [{string.Join(", ", e)}], got [{string.Join(", ", a)}] {what}".TrimEnd());
        }
    }

    private static TException Throws<TException>(Action action, string what = "") where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException ex)
        {
            return ex;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"expected {typeof(TException).Name}, got {ex.GetType().Name}: {ex.Message} {what}".TrimEnd());
        }
        throw new InvalidOperationException($"expected {typeof(TException).Name}, no exception thrown {what}".TrimEnd());
    }
}
