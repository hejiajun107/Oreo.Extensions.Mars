using System;
using Oreo.Extensions;

namespace Oreo.Extensions.Mars.UI.Config;

/// <summary>
/// Oreo 扩展层功能级 INI 通道的 Mars 只读适配器（C1）：
/// 把纯加载器使用的逻辑节名 <c>Mars.UI.&lt;Feature&gt;</c> 映射为 SDK
/// <see cref="ExtensionContext.TryReadFeatureIni"/> 要求的物理节名
/// <c>Oreo.Extensions.Mars.UI.&lt;Feature&gt;</c>（引擎最终合并 rules 中实际书写的节名），
/// 并逐键读取最终合并后的原始字符串。
/// <para>
/// 存在性语义与 SDK 一致且不合并：<see cref="OreoFeatureIniStatus.Found"/> → 返回
/// <c>true</c> 与原值；<see cref="OreoFeatureIniStatus.Empty"/>（作者显式写 <c>Key=</c>，
/// 含后续层用空值清除先前非空值）→ 返回 <c>true</c> 与空串，绝不当作缺键；
/// <see cref="OreoFeatureIniStatus.Missing"/> → 返回 <c>false</c>，由纯加载器采用文档默认值。
/// </para>
/// <para>
/// 失败关闭：宿主不可用、规则未就绪（钩子世界之外）、读取被拒、 host 错误或参数无效时，
/// 本适配器抛出带逻辑节/键/原因的 <see cref="MarsConfigException"/>，不把失败伪装成
/// Missing/默认值；调用方记录一次并禁用对应功能，不进入半初始化状态。
/// 适配器自身不缓存；每次调用都是对当前已加载 rules 的实时只读查询。跨场景/恢复的
/// 解析结果缓存与失效由 <see cref="MarsFeatureConfigCache{T}"/> 基于
/// <see cref="OreoFeatureConfigEpoch"/> 负责。
/// </para>
/// <para>
/// 该通道只读取引擎已加载的最终合并配置：不扫描/解析 INI 文件、不读私有引擎数据、
/// 不写任何状态、不发起重载；它不提供规则热重载。物理节缺失时全部键为 Missing（默认值），
/// 不是错误。
/// </para>
/// </summary>
public sealed class MarsFeatureIniSource : IMarsIniSource
{
    /// <summary>纯加载器与说明书使用的逻辑节前缀（例如 <c>Mars.UI.SelectionHighlight</c>）。</summary>
    public const string LogicalSectionPrefix = "Mars.UI.";

    /// <summary>SDK 功能级 INI 通道要求的命名空间前缀。</summary>
    public const string SdkSectionPrefix = "Oreo.Extensions.";

    /// <summary>引擎最终合并 rules 中实际书写的物理节前缀：<c>Oreo.Extensions.Mars.UI.</c>。</summary>
    public const string PhysicalSectionPrefix = SdkSectionPrefix + LogicalSectionPrefix;

    private readonly ExtensionContext _context;

    /// <summary>绑定到一次 pack 运行时上下文；只保存只读引用。</summary>
    /// <exception cref="ArgumentNullException"><paramref name="context"/> 为 null。</exception>
    public MarsFeatureIniSource(ExtensionContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
    }

    /// <summary>创建时绑定的扩展上下文（只读通道的宿主）。</summary>
    public ExtensionContext Context => _context;

    /// <summary>
    /// 把逻辑节名 <c>Mars.UI.X</c> 映射为物理节名 <c>Oreo.Extensions.Mars.UI.X</c>。
    /// 仅接受 ASCII 大小写完全一致、以 <c>Mars.UI.</c> 开头且后缀非空的逻辑节名；
    /// 其它形式（包括已带 <c>Oreo.Extensions.</c> 前缀的物理名）确定性拒绝，
    /// 避免把拼写错误静默解释为缺节默认值。
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="logicalSection"/> 为 null。</exception>
    /// <exception cref="MarsConfigException">节名不是合法的逻辑 Mars UI 节。</exception>
    public static string ToPhysicalSection(string logicalSection)
    {
        ArgumentNullException.ThrowIfNull(logicalSection);
        if (logicalSection.Length <= LogicalSectionPrefix.Length
            || !logicalSection.StartsWith(LogicalSectionPrefix, StringComparison.Ordinal))
        {
            throw new MarsConfigException(
                logicalSection,
                "<section>",
                null,
                $"expected a logical Mars feature section named '{LogicalSectionPrefix}<Feature>' (for example '{LogicalSectionPrefix}SelectionHighlight'); the engine's final merged rules use the physical name '{SdkSectionPrefix}' + logical name");
        }
        return SdkSectionPrefix + logicalSection;
    }

    /// <summary>
    /// 读取一个逻辑节键。Found 返回 <c>true</c> 与原始非空值；显式空值（Empty）返回
    /// <c>true</c> 与 <c>""</c>；Missing 返回 <c>false</c> 且 <paramref name="rawValue"/> 为 null。
    /// 任何宿主/权限/协议失败抛 <see cref="MarsConfigException"/>（失败关闭，绝不回退默认）。
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="section"/> 或 <paramref name="key"/> 为 null。</exception>
    /// <exception cref="MarsConfigException">节名不合法、键为空，或宿主读取未得到 Found/Empty/Missing。</exception>
    public bool TryGetValue(string section, string key, out string? rawValue)
    {
        string physicalSection = ToPhysicalSection(section);
        ArgumentNullException.ThrowIfNull(key);

        OreoFeatureIniStatus status = _context.TryReadFeatureIni(physicalSection, key, out string value);
        switch (status)
        {
            case OreoFeatureIniStatus.Found:
                rawValue = value;
                return true;
            case OreoFeatureIniStatus.Empty:
                // 显式空值：对加载器是“键存在且原值为空串”，不是缺键。
                rawValue = string.Empty;
                return true;
            case OreoFeatureIniStatus.Missing:
                rawValue = null;
                return false;
            default:
                rawValue = null;
                throw new MarsConfigException(
                    section,
                    key,
                    null,
                    $"feature INI read failed with host status {status} for physical section '{physicalSection}'; refusing to treat the failure as Missing, an explicit empty value, or a default");
        }
    }
}
