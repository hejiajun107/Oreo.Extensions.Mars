namespace Oreo.Extensions.Mars.UI;

/// <summary>
/// UI 模块标识与组件登记元数据。单位选择栏、SelectionHighlight、批量上车都归属本模块。
/// 目前只有 SelectionHighlight 在本模块登记了真实组件（<c>mars.ui.selection_highlight</c>，
/// NativeAOT/CoreCLR manifest 同步登记）；单位选择栏与批量上车仍为纯内核/加载器设计，
/// 未在 manifest 登记组件。
/// </summary>
public static class UiModule
{
    public const string ModuleId = "mars.ui";

    /// <summary>SelectionHighlight 组件 ID（与 <c>[OreoExtension]</c> 和 manifest 条目一致）。</summary>
    public const string SelectionHighlightComponentId = "mars.ui.selection_highlight";
    public const string SelectionHighlightComponentVersion = "1.0.0";
    public const int SelectionHighlightComponentSchema = 1;
}
