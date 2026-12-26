using System;
using Oreo.Extensions.Mars.UI.Core;

namespace Oreo.Extensions.Mars.UI.Features;

/// <summary>
/// 选中高亮在 Oreo 扩展层上的可配置对象类别（与 SDK 的 ObjectType 枚举解耦，便于纯检查）。
/// </summary>
public enum SelectionHighlightSubjectKind
{
    Unknown = 0,
    Infantry = 1,
    Vehicle = 2,
    Aircraft = 3,
    Building = 4,
}

/// <summary>
/// SelectionHighlight 组件与 Oreo C5 本地呈现贡献之间的纯映射规则（不引用 SDK、不读引擎）：
/// <list type="bullet">
/// <item><description><see cref="ReferenceDaylightIntensity"/>：说明书 2.2 已声明的参考日光亮度标度（YR 正常日光约 1000）。
/// 参考实现在逐次绘制钩子里拿到真实 <c>intensity</c>；当前通用 C5 只接收“额外叠加量”
/// （<c>IntensityMilli</c>，1000 = 一个完整亮度单位），不暴露每个对象本次绘制的原始亮度，
/// 因此接线层用本参考标度计算脉冲的额外增量：<c>Brighten(1000, strength) - 1000</c>。
/// 对正常日光（约 1000）的对象与参考公式一致；更暗/更亮的对象是文档化近似，不是隐藏魔法常量。</description></item>
/// <item><description><see cref="ComputeAdditiveIntensity"/>：把 tracker 报告的本帧强度映射成 C5 的
/// 有符号千分位额外亮度；被抑制或强度为 0 时返回 0（不产生贡献）。</description></item>
/// <item><description><see cref="IsKindEnabled"/>：按已校验设置中的四类对象开关判定是否跟踪/叠加。</description></item>
/// </list>
/// 本类型只承载纯映射；真正的选中断言、状态读取、重绘代际与清除由组件和 SDK 负责。
/// </summary>
public static class SelectionHighlightContract
{
    /// <summary>
    /// 参考日光亮度标度（与 Core 默认 <c>MaxIntensity=1500</c>、<c>PeakPercent=45</c>、
    /// <c>PeakExtraIntensity=450</c> 的说明一致）。C5 贡献的 <c>IntensityMilli</c> 直接以
    /// 该亮度标度的千分之一为单位叠加到本次绘制；这是参考标度归一化常量，不是可调 INI 项。
    /// </summary>
    public const int ReferenceDaylightIntensity = 1000;

    /// <summary>
    /// 计算本帧应叠加到对象绘制亮度上的额外量（千分位，正数=提亮）。
    /// 被抑制、强度非正、或参考标度下已无提亮空间时返回 0。
    /// </summary>
    public static int ComputeAdditiveIntensity(int strength, bool suppressed, SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (suppressed || strength <= 0)
        {
            return 0;
        }

        int brightened = SelectionHighlightCore.Brighten(ReferenceDaylightIntensity, strength, settings);
        int extra = brightened - ReferenceDaylightIntensity;
        return extra > 0 ? extra : 0;
    }

    /// <summary>对象类别开关是否允许本类别参与脉冲。</summary>
    public static bool IsKindEnabled(SelectionHighlightSubjectKind kind, SelectionHighlightSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return kind switch
        {
            SelectionHighlightSubjectKind.Infantry => settings.ApplyToInfantry,
            SelectionHighlightSubjectKind.Vehicle => settings.ApplyToVehicles,
            SelectionHighlightSubjectKind.Aircraft => settings.ApplyToAircraft,
            // 当前 C5 只有建筑本体 subject、没有逐动画贡献目标：建筑本体的额外亮度会被使用
            // cell drawer 的建筑动画继承。ApplyToBuildingAnims=false 时保守地把整个建筑类别
            // 排除在跟踪之外，保证不会有动画获得额外亮度；不能在保持本体提亮的同时单独关闭动画继承。
            SelectionHighlightSubjectKind.Building => settings.ApplyToBuildings && settings.ApplyToBuildingAnims,
            _ => false,
        };
    }
}
