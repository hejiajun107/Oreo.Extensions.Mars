using System;
using System.Collections.Generic;
using Oreo.Extensions.Mars.UI.Core;

namespace Oreo.Extensions.Mars.UI.Config;

/// <summary>
/// H1 的纯配置加载器：把功能级最终 INI 的键值严格解析为已验证设置对象。
/// 全部缺键取代码集中默认值；值非法抛 MarsConfigException（含节/键/原值/原因），调用方记录并禁用功能。
/// 未知键忽略以允许前向兼容；字符串键存在但为空保留“显式空”语义。
/// 正式运行时仍需 Oreo 扩展层提供功能级 INI 通道/适配器；这里没有读写引擎 INI 或注册组件。
/// </summary>
public static class UiSettingsLoader
{
    public const string UnitFilterBarSection = "Mars.UI.UnitFilterBar";
    public const string SelectionHighlightSection = "Mars.UI.SelectionHighlight";
    public const string BatchBoardingSection = "Mars.UI.BatchBoarding";
    private const string CrossKey = "<cross-key>";

    public static UnitFilterBarSettings LoadUnitFilterBar(IMarsIniSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        const string S = UnitFilterBarSection;
        var d = new UnitFilterBarSettings();
        var s = new UnitFilterBarSettings
        {
            Enabled = Bool(source, S, "Enabled", d.Enabled),
            Columns = Int(source, S, "Columns", d.Columns, 1, 9),
            Rows = Int(source, S, "Rows", d.Rows, 1, 9),
            CellWidth = Int(source, S, "CellWidth", d.CellWidth, 16, 256),
            CellHeight = Int(source, S, "CellHeight", d.CellHeight, 16, 256),
            CellGap = Int(source, S, "CellGap", d.CellGap, 0, 64),
            BorderWidth = Int(source, S, "BorderWidth", d.BorderWidth, 0, 64),
            FrameAsset = Str(source, S, "FrameAsset", d.FrameAsset),
            FallbackFrameAsset = Str(source, S, "FallbackFrameAsset", d.FallbackFrameAsset),
            LeftOffset = Int(source, S, "LeftOffset", d.LeftOffset, -4096, 4096),
            BottomMargin = Int(source, S, "BottomMargin", d.BottomMargin, 0, 4096),
            ShowEmptySlots = Bool(source, S, "ShowEmptySlots", d.ShowEmptySlots),
            HideInsignificant = Bool(source, S, "HideInsignificant", d.HideInsignificant),
            HideDontScore = Bool(source, S, "HideDontScore", d.HideDontScore),
            BackgroundColor = Rgb(source, S, "BackgroundColor", d.BackgroundColor),
            HighlightColor = Rgb(source, S, "HighlightColor", d.HighlightColor),
            HighlightSelectedGroups = Bool(source, S, "HighlightSelectedGroups", d.HighlightSelectedGroups),
            MissingCameoAsset = Str(source, S, "MissingCameoAsset", d.MissingCameoAsset),
        };
        if (s.Columns * s.Rows > 9)
        {
            throw new MarsConfigException(S, "Columns/Rows", $"{s.Columns},{s.Rows}", "Columns*Rows must not exceed 9");
        }
        Validate(s, S);
        return s;
    }

    public static SelectionHighlightSettings LoadSelectionHighlight(IMarsIniSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        const string S = SelectionHighlightSection;
        var d = new SelectionHighlightSettings();
        int maxIntensity = Int(source, S, "MaxIntensity", d.MaxIntensity, 1, 6000);
        var s = new SelectionHighlightSettings
        {
            Enabled = Bool(source, S, "Enabled", d.Enabled),
            RiseMilliseconds = Int(source, S, "RiseMilliseconds", d.RiseMilliseconds, 1, 5000),
            FadeMilliseconds = Int(source, S, "FadeMilliseconds", d.FadeMilliseconds, 1, 10000),
            PeakPercent = Int(source, S, "PeakPercent", d.PeakPercent, 0, 100),
            MaxIntensity = maxIntensity,
            PeakExtraIntensity = Int(source, S, "PeakExtraIntensity", d.PeakExtraIntensity, 0, maxIntensity),
            StrengthScale = Int(source, S, "StrengthScale", d.StrengthScale, 1, 100000),
            ApplyToInfantry = Bool(source, S, "ApplyToInfantry", d.ApplyToInfantry),
            ApplyToVehicles = Bool(source, S, "ApplyToVehicles", d.ApplyToVehicles),
            ApplyToAircraft = Bool(source, S, "ApplyToAircraft", d.ApplyToAircraft),
            ApplyToBuildings = Bool(source, S, "ApplyToBuildings", d.ApplyToBuildings),
            ApplyToBuildingAnims = Bool(source, S, "ApplyToBuildingAnims", d.ApplyToBuildingAnims),
            SuppressCloaked = Bool(source, S, "SuppressCloaked", d.SuppressCloaked),
            SuppressForceShield = Bool(source, S, "SuppressForceShield", d.SuppressForceShield),
            SuppressIronCurtain = Bool(source, S, "SuppressIronCurtain", d.SuppressIronCurtain),
        };
        Validate(s, S);
        return s;
    }

    public static BatchBoardingSettings LoadBatchBoarding(IMarsIniSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        const string S = BatchBoardingSection;
        var d = new BatchBoardingSettings();
        string mode = MarsIniScalars.EnumToken(source, S, "AllocationMode", d.AllocationMode.ToString(), nameof(BoardingAllocationMode.BalancedRoundRobin), nameof(BoardingAllocationMode.FillFirst));
        var s = new BatchBoardingSettings
        {
            Enabled = Bool(source, S, "Enabled", d.Enabled),
            LongPressMilliseconds = Int(source, S, "LongPressMilliseconds", d.LongPressMilliseconds, 50, 5000),
            DragDeadzonePixels = Int(source, S, "DragDeadzonePixels", d.DragDeadzonePixels, 0, 256),
            AllocationMode = mode == nameof(BoardingAllocationMode.FillFirst) ? BoardingAllocationMode.FillFirst : BoardingAllocationMode.BalancedRoundRobin,
            OwnCarriersOnly = Bool(source, S, "OwnCarriersOnly", d.OwnCarriersOnly),
            IncludeGroundCarriers = Bool(source, S, "IncludeGroundCarriers", d.IncludeGroundCarriers),
            IncludeAirCarriers = Bool(source, S, "IncludeAirCarriers", d.IncludeAirCarriers),
            IncludeNavalCarriers = Bool(source, S, "IncludeNavalCarriers", d.IncludeNavalCarriers),
            IncludeBuildingCarriers = Bool(source, S, "IncludeBuildingCarriers", d.IncludeBuildingCarriers),
            ShowRangePreview = Bool(source, S, "ShowRangePreview", d.ShowRangePreview),
            PreviewFillColor = Rgba(source, S, "PreviewFillColor", d.PreviewFillColor),
            PreviewBorderColor = Rgba(source, S, "PreviewBorderColor", d.PreviewBorderColor),
            CancelOnRightClick = Bool(source, S, "CancelOnRightClick", d.CancelOnRightClick),
        };
        Validate(s, S);
        return s;
    }

    private static void Validate(SelectionHighlightSettings settings, string section)
    {
        if (!settings.Validate(out string? error))
        {
            throw new MarsConfigException(section, CrossKey, null, error ?? "invalid settings");
        }
    }

    private static void Validate(UnitFilterBarSettings settings, string section)
    {
        if (!settings.Validate(out string? error))
        {
            throw new MarsConfigException(section, CrossKey, null, error ?? "invalid settings");
        }
    }

    private static void Validate(BatchBoardingSettings settings, string section)
    {
        if (!settings.Validate(out string? error))
        {
            throw new MarsConfigException(section, CrossKey, null, error ?? "invalid settings");
        }
    }

    private static bool Bool(IMarsIniSource source, string section, string key, bool defaultValue)
        => MarsIniScalars.Boolean(source, section, key, defaultValue);

    private static int Int(IMarsIniSource source, string section, string key, int defaultValue, int min, int max)
        => MarsIniScalars.Int32(source, section, key, defaultValue, min, max);

    private static string Str(IMarsIniSource source, string section, string key, string defaultValue)
        => MarsIniScalars.String(source, section, key, defaultValue);

    private static UiRgbColor Rgb(IMarsIniSource source, string section, string key, UiRgbColor defaultValue)
    {
        byte[] channels = MarsIniScalars.Channels(source, section, key, new[] { defaultValue.R, defaultValue.G, defaultValue.B }, 3);
        return new UiRgbColor(channels[0], channels[1], channels[2]);
    }

    private static UiRgbaColor Rgba(IMarsIniSource source, string section, string key, UiRgbaColor defaultValue)
    {
        byte[] channels = MarsIniScalars.Channels(source, section, key, new[] { defaultValue.R, defaultValue.G, defaultValue.B, defaultValue.A }, 4);
        return new UiRgbaColor(channels[0], channels[1], channels[2], channels[3]);
    }
}
