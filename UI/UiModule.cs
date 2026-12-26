namespace Oreo.Extensions.Mars.UI;

/// <summary>
/// UI 模块标识与组件登记元数据。单位选择栏、SelectionHighlight、批量上车都归属本模块。
/// 真实组件包括 SelectionHighlight、单位选择栏；批量上车仍为纯内核/加载器设计。
/// manifest 只登记实际接线并通过构建的组件。
/// </summary>
public static class UiModule
{
    public const string ModuleId = "mars.ui";

    /// <summary>SelectionHighlight 组件 ID（与 <c>[OreoExtension]</c> 和 manifest 条目一致）。</summary>
    public const string SelectionHighlightComponentId = "mars.ui.selection_highlight";
    public const string SelectionHighlightComponentVersion = "1.0.0";
    public const int SelectionHighlightComponentSchema = 1;

    /// <summary>单位选择栏组件 ID（与 <c>[OreoExtension]</c> 和 manifest 条目一致）。</summary>
    public const string UnitFilterBarComponentId = "mars.ui.unit_filter_bar";
    public const string UnitFilterBarComponentVersion = "1.0.0";
    public const int UnitFilterBarComponentSchema = 1;

    /// <summary>批量上车组件 ID（与 <c>[OreoExtension]</c> 和 manifest 条目一致）。</summary>
    public const string BatchBoardingComponentId = "mars.ui.batch_boarding";
    public const string BatchBoardingComponentVersion = "1.0.0";
    public const int BatchBoardingComponentSchema = 1;
}
