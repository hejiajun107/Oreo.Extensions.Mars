# Mars 功能说明书索引

依据 [`AGENTS.md`](../../AGENTS.md) H2：每个功能必须拥有一份独立说明书；新建功能时在此表登记并同步代码、INI、manifest。

| 功能 ID | 名称 | 模块 | 来源 | 状态 | 说明书 |
|---|---|---|---|---|---|
| `mars.ui.unit_filter_bar` | 单位选择栏 / Unit Filter Bar | `UI` | 行为复刻 DP-Extension-Dionysus | **已接线，部分验证**：真实组件 `mars.ui.unit_filter_bar@1.0.0#1` 登记 NativeAOT/CoreCLR manifest；NativeAOT 真实静音客户端验证配置/选择读取、cameo+九宫格+选中黄框像素、C3 Remove 调用；真实零售 `uiext.pcx` 472×448 已加载并绘制，1:1 中点裁剪九宫格四角+四边逐像素一致，缺省回退 `mars_frame.pcx`（说明书 §10）；默认 `BottomMargin=56` 让出底栏；真实鼠标点格 C3 Remove 已在可见窗口实测（slot=1 group=BFRT Accepted）；详见说明书 §10；CoreCLR 以 NativeAOT 为主不再单测 | [ui-unit-filter-bar.md](ui-unit-filter-bar.md) |
| `mars.ui.selection_highlight` | SelectionHighlight | `UI` | 行为复刻 DP-Extension-Dionysus | **已接线，部分验证**：真实 UI 组件 `mars.ui.selection_highlight@1.0.0#1` 已登记 NativeAOT/CoreCLR manifest；NativeAOT 静音真实客户端已验证 INI 严格读取/失败禁用、真实选中跟踪与 C5 回读、默认脉冲强度曲线、取消选中清除、调优参数下真实像素提亮；受 C5 限制：仅加性亮度（参考日光 1000 归一化）、建筑动画开关不可独立保证、激活态抑制/飞机建筑/CoreCLR 完整脉冲未真实验证（见说明书 §8） | [ui-selection-highlight.md](ui-selection-highlight.md) |
| `mars.ui.batch_boarding` | 批量上车 / Batch Boarding | `UI` | 新功能 | **已接线，部分验证（实际登车已观测）**：真实组件 `mars.ui.batch_boarding@1.0.0#1` 登记 manifest；NativeAOT 真实静音客户端验证手势观察/长按捕获/共享圆形预览（2026-12-27 改为以长按点为圆心的圆盘+圆环，静音逐像素验证）/C7 容量查询/Planner/C8 `EnterTarget` Executed→`frame 123 actorInside=true cargoCount=1 roster=364`（单机 E1→FV，合法 Size-diamond 坐标）；**2026-12-27 C9 闭环**：引擎/SDK 新增只读 `LocalScreenPick`（ABI 1.0 `@248`、capability bit 6），Mars 以释放圆的真实屏幕坐标筛选候选；NativeAOT 静音真机（仅选 E1×2，FV 未被选中）圆命中 FV 359 → `source=circle` → `plan carriers=1 assignments=1` → EnterTarget Executed → `frame136 actorInside=true cargoCount=1 rosterIds=364`；负例小圆只命中 E1→零提交。仍有边界：通用长按拖圆（非仅载具意图）、旧宿主/不可用快照退回选中快照、多车/多类型/联机/回放未验 | [ui-batch-boarding.md](ui-batch-boarding.md) |

状态用词：纯内核已实现并检查 ≠ 功能可用；`已接线` 指进入模块并由组件注册且读取已校验的 INI；`已验证` 必须有对应引擎/后端证据。当前三项均已接线并在 NativeAOT 真实静音客户端取得部分验证证据（各自带明确的限制，非完整验收）；CoreCLR 为同一份 C# 组件代码的另一运行时，已重建并加载注册/读配置；按用户指示以 NativeAOT 为主，不再独立驱动 CoreCLR 交互。
