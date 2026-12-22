using System;

namespace Oreo.Extensions.Mars.UI.Core;

/// <summary>
/// SelectionHighlight 的纯规则参数。默认值对应参考实现的 100ms 提亮 + 420ms 回落、
/// 峰值 45% / 额外上限 450、亮度上限 1500。正式接线前由 INI 适配层校验并填充；
/// 本类型不读取文件、不访问引擎，也不代表功能已经注册。
/// </summary>
public sealed record SelectionHighlightSettings
{
    public bool Enabled { get; init; } = true;
    public int RiseMilliseconds { get; init; } = 100;
    public int FadeMilliseconds { get; init; } = 420;
    public int PeakPercent { get; init; } = 45;
    public int PeakExtraIntensity { get; init; } = 450;
    public int MaxIntensity { get; init; } = 1500;
    public int StrengthScale { get; init; } = 1000;
    public bool ApplyToInfantry { get; init; } = true;
    public bool ApplyToVehicles { get; init; } = true;
    public bool ApplyToAircraft { get; init; } = true;
    public bool ApplyToBuildings { get; init; } = true;
    public bool ApplyToBuildingAnims { get; init; } = true;
    public bool SuppressCloaked { get; init; } = true;
    public bool SuppressForceShield { get; init; } = true;
    public bool SuppressIronCurtain { get; init; } = true;

    /// <summary>按说明书范围逐键校验；不截断、不自动回退。</summary>
    public bool Validate(out string? error)
    {
        if (RiseMilliseconds < 1 || RiseMilliseconds > 5000) { error = "RiseMilliseconds must be in 1..5000"; return false; }
        if (FadeMilliseconds < 1 || FadeMilliseconds > 10000) { error = "FadeMilliseconds must be in 1..10000"; return false; }
        if (PeakPercent < 0 || PeakPercent > 100) { error = "PeakPercent must be in 0..100"; return false; }
        if (MaxIntensity < 1 || MaxIntensity > 6000) { error = "MaxIntensity must be in 1..6000"; return false; }
        if (PeakExtraIntensity < 0 || PeakExtraIntensity > MaxIntensity) { error = "PeakExtraIntensity must be in 0..MaxIntensity"; return false; }
        if (StrengthScale < 1 || StrengthScale > 100000) { error = "StrengthScale must be in 1..100000"; return false; }
        error = null;
        return true;
    }
}

/// <summary>
/// 复刻参考 SelectionHighlight 的纯数学部分：强度曲线、亮度叠加与抑制判定。
/// 不包含选中跟踪、重绘或渲染钩子；这些需要扩展层能力 C2/C5。
/// </summary>
public static class SelectionHighlightCore
{
    public static int ComputeStrength(uint elapsedMilliseconds, SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        long duration = (long)settings.RiseMilliseconds + settings.FadeMilliseconds;
        if ((long)elapsedMilliseconds >= duration)
        {
            return 0;
        }

        double t = elapsedMilliseconds < settings.RiseMilliseconds
            ? (double)elapsedMilliseconds / settings.RiseMilliseconds
            : (double)(duration - elapsedMilliseconds) / settings.FadeMilliseconds;
        double scaled = settings.StrengthScale * t * t * (3.0 - 2.0 * t) + 0.5;
        return Math.Clamp((int)Math.Floor(scaled), 0, settings.StrengthScale);
    }

    public static int Brighten(int intensity, int strength, SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (intensity <= 0 || intensity >= settings.MaxIntensity || strength <= 0)
        {
            return intensity;
        }

        int extraCap = Math.Min(settings.PeakExtraIntensity, intensity * settings.PeakPercent / 100);
        int clampedStrength = Math.Min(strength, settings.StrengthScale);
        long extra = (long)extraCap * clampedStrength / settings.StrengthScale;
        long result = (long)intensity + extra;
        return result >= settings.MaxIntensity ? settings.MaxIntensity : (int)result;
    }

    public static int Evaluate(int intensity, uint elapsedMilliseconds, SelectionHighlightSettings settings)
    {
        int strength = ComputeStrength(elapsedMilliseconds, settings);
        return Brighten(intensity, strength, settings);
    }

    public static bool IsSuppressed(
        bool cloakedOrTransition,
        bool forceShieldActive,
        bool ironCurtainActive,
        SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return (settings.SuppressCloaked && cloakedOrTransition)
            || (settings.SuppressForceShield && forceShieldActive)
            || (settings.SuppressIronCurtain && ironCurtainActive);
    }

    public static int EvaluateForObject(
        int intensity,
        uint elapsedMilliseconds,
        bool cloakedOrTransition,
        bool forceShieldActive,
        bool ironCurtainActive,
        SelectionHighlightSettings settings)
    {
        if (IsSuppressed(cloakedOrTransition, forceShieldActive, ironCurtainActive, settings))
        {
            return intensity;
        }
        return Evaluate(intensity, elapsedMilliseconds, settings);
    }
}
