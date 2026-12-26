# Mars 功能说明书索引

依据 [`AGENTS.md`](../../AGENTS.md) H2：每个功能必须拥有一份独立说明书；新建功能时在此表登记并同步代码、INI、manifest。

| 功能 ID | 名称 | 模块 | 来源 | 状态 | 说明书 |
|---|---|---|---|---|---|
| `mars.ui.unit_filter_bar` | 单位选择栏 / Unit Filter Bar | `UI` | 行为复刻 DP-Extension-Dionysus | 纯规则内核+展示状态模型+cameo 来源解析+对应 INI 严格加载器已实现并检查；官方功能级 INI 通道/素材加载/引擎未接线，功能不可用 | [ui-unit-filter-bar.md](ui-unit-filter-bar.md) |
| `mars.ui.selection_highlight` | SelectionHighlight | `UI` | 行为复刻 DP-Extension-Dionysus | **已接线，部分验证**：真实 UI 组件 `mars.ui.selection_highlight@1.0.0#1` 已登记 NativeAOT/CoreCLR manifest；NativeAOT 静音真实客户端已验证 INI 严格读取/失败禁用、真实选中跟踪与 C5 回读、默认脉冲强度曲线、取消选中清除、调优参数下真实像素提亮；受 C5 限制：仅加性亮度（参考日光 1000 归一化）、建筑动画开关不可独立保证、激活态抑制/飞机建筑/CoreCLR 完整脉冲未真实验证（见说明书 §8） | [ui-selection-highlight.md](ui-selection-highlight.md) |
| `mars.ui.batch_boarding` | 批量上车 / Batch Boarding | `UI` | 新功能 | 分配内核+手势/会话状态机+对应 INI 严格加载器已实现并检查；官方功能级 INI 通道/引擎输入/渲染/权威命令未接线，功能不可用 | [ui-batch-boarding.md](ui-batch-boarding.md) |

状态用词：纯内核已实现并检查 ≠ 功能可用；`已接线` 指进入模块并由组件注册且读取已校验的 INI；`已验证` 必须有对应引擎/后端证据。当前仅 SelectionHighlight 已接线并在 NativeAOT 真实静音客户端取得部分验证证据（带上述已知限制，非完整验收）；单位选择栏与批量上车仍为纯内核/加载器设计，manifest 中不登记其组件。
