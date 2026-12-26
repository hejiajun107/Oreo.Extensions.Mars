# Oreo C# 扩展层通用能力与 Mars 接线状态

> 更新：2026-12-27（Asia/Shanghai）。取代 2026-12-23「C1–C8 尚未提供」的旧口径。
> 现行口径：**SDK 侧 C1–C9 通用托管原语已存在于当前源码打出的本地 `0.1.0-preview.3` 包中（C9 `LocalScreenPick` 为 2026-12-27 追加）；Mars 侧 UnitFilterBar/SelectionHighlight/BatchBoarding 均已接线并取得单机 NativeAOT 部分/闭环验证（见各自说明书与 release/status.md）。** 包尚未发布到公共 NuGet。

## 1. 结论

- **SDK 通用层（已存在，本地 preview.3 包）**：C1–C8 的通用对象/关系读取、本地选择读写、本地呈现贡献、本地素材句柄/图像绘制入口、原始指针手势与通用复制玩家命令通道均已在 `Oreo.Extensions.Sdk` / `Oreo.Extensions.Sdk.Raw` / `Oreo.Extensions.Bindings` 托管程序集中提供（包内三 DLL 齐备）。这些是**通用原语**，不按 Mars 功能命名；它们不等于 Mars 功能已实现或已在真实对局中验证。
- **Mars 基础集成（本次已完成并检查）**：`UI/Config/MarsFeatureIniSource.cs` 与 `UI/Config/MarsFeatureConfigCache.cs` 把 C1 的 `ExtensionContext.TryReadFeatureIni`（最终合并 rules 的 category-4 功能节）与 `OreoFeatureConfigEpoch` 接入三个既有纯加载器。`tests/UI.IntegrationChecks` 14/14 通过（进程内假 `OreoHostApi`，无游戏宿主）；`tests/UI.CoreChecks` 71/71 通过（刻意不引用 SDK）。
- **Mars 运行时**：SelectionHighlight 已由并行功能变更交付真实组件 `mars.ui.selection_highlight@1.0.0#1`（NativeAOT/CoreCLR manifest 均登记），实际消费 C1 配置、C2 本地选中只读与 C5 本地呈现贡献，状态为「已接线，部分验证」（NativeAOT 真实静音客户端曲线/回读/取消清除/禁用与非法配置不生效/PPM 像素提亮，CoreCLR 产品包可加载/读配置；带 C5 能力限制，非完整验收，详见其说明书与 [release/status.md](release/status.md)）。C3、C4、C6、C7、C8 仍未被 Mars 功能接线；`UnitFilterBar`/`BatchBoarding` 仍只有纯内核/加载器。本基础集成任务**没有运行游戏宿主、没有做像素/输入/权威复制验证**，也不把假宿主集成检查当作引擎功能完成。

## 2. C1–C8 能力矩阵（2026-12-26 历史矩阵；其下端列 C9）

| 需求 | SDK 本地 preview.3 包中已有的通用原语（托管侧） | Mars 侧当前状态（2026-12-26） | 边界 / 本轮未证明 |
|---|---|---|---|
| **C1 功能级 INI 配置** | `ExtensionContext.TryReadFeatureIni`（最终合并 category-4，`Found`/`Missing`/`Empty`/`HostUnavailable`/`RulesUnavailable`/`AccessRefused`/`InvalidArgument`/`HostError`）；`FeatureIniSchema`/`TypedFeatureSection`/`OreoFeatureValue<T>` 类型化读取；`OreoFeatureConfigEpoch`（`Initialized`/`Reinitialized`/`ScenarioChanged`/`ScenarioRestored`/`Invalidated`/`Shutdown` 代际）与 `OreoFeatureConfigCache<T>` | **配置层已接线**：`MarsFeatureIniSource : IMarsIniSource` + `MarsFeatureConfigCache<T>`；三个纯加载器（`UiSettingsLoader`）已通过真实 SDK 读取通道在假宿主上驱动；`docs/ini/mars.example.ini` 改为引擎可读的物理节 `[Oreo.Extensions.Mars.UI.*]`；SelectionHighlight 真实组件已据此读取物理节（功能任务报告 NativeAOT 静音真实客户端默认/禁用/非法配置的证据） | 本基础任务的假宿主检查只证明托管读取/适配/缓存/校验；真实客户端证据仅覆盖 SelectionHighlight 的配置场景，未在真实宿主验证 UnitFilterBar/BatchBoarding 三节最终合并值、真实场景切换/恢复或 C1 全部宿主状态；不提供规则热重载 |
| **C2 通用本地选择模型只读** | `ExtensionContext.Selection` → `ExtensionLocalSelection`；`LocalSelectionSnapshot`（有序本地选中集合、revision/epoch、Pending/Committed/Inactive 阶段等）及宿主异常/状态类型 | SelectionHighlight 真实组件在 `HookFrameEnd` 消费 `ExtensionContext.Selection` 有序快照（功能任务报告真实静音 NativeAOT 选中 revision 变化与 4 个对象跟踪、取消选中清除）；`UnitFilterBarPresenter`/分组/代表选择仍是纯模型，未接线 | SelectionHighlight 的已测场景不等同 UnitFilterBar 的选择过滤；未全面证明暂停/切图/重放/观察者/逻辑选中等所有快照边界；`UnitFilterBar` 未接线 |
| **C3 通用本地选中变更** | 同一 `ExtensionContext.Selection` 的通用本地操作：`LocalSelectionOperation`（Replace/Add/Remove/Clear）、`LocalSelectionReceipt`/状态与拒绝原因；只影响本地选择呈现/权威本地选择路径，不写未声明网络包 | `UnitFilterBarCore` 的“点击应取消哪些己方对象”纯集合决策；未调用本地选择服务 | 未验证真实点击过滤、引擎准入/事件/联机语义；Mars 未接线 |
| **C4 通用本地素材访问与图像绘制** | `UiImage` 类型化本地素材句柄（`TryCreate`、`Kind`、`Frame`、`Info`/`UiImageStatus`：Pending/Ready/Found/Missing/Failed/Limit/Unsupported/Invalid；名称解析/解析状态由宿主图片管线回报），配合扩展覆盖层的 Image/本地呈现绘制入口；支持格式与限制见 SDK `UiImage.cs` 文档 | `UnitCameoResolver`（ART Image/ID、CameoPCX→Cameo→CameoFile→占位→引擎默认→黑底优先级）、九宫格/布局/容量均为纯决策；未创建 `UiImage`、未绘制真实 cameo/边框 | 未做真实客户端像素/截图/素材解码证明；Mars UI 未接线；`UiDrawList.AddSprite` 原型仍不等同于真实宿主路径 |
| **C5 通用本地逐对象呈现贡献与重绘** | `ExtensionContext.LocalPresentation` → `ExtensionLocalPresentation`；`LocalPresentationContribution(Subject, TintRgb, IntensityMilli, Hidden)` 与 `LocalPresentationReceipt`/快照；仅本地绘制贡献（tint 按 RGB565 OR 入、强度千分位叠加、隐藏仅本地），不进入模拟/哈希/存档/网络；含容量/范围与恢复拒绝语义 | SelectionHighlight 真实组件在 `HookFrameEnd` 提交/清零贡献并 `TryGetState` 回读；功能任务报告真实静音 NativeAOT 脉冲峰值/清零、回读 generation/epoch/条目一致及 PPM 像素提亮差异 | 受 C5 限制：仅加性亮度（参考日光 1000 归一化计算 `PeakPercent`/`MaxIntensity`）；无独立 building-anim 目标，`ApplyToBuildingAnims=false` 保守排除整个建筑类别（无法只关动画而保留本体提亮）；激活态 cloaked/force-shield/iron-curtain 抑制、飞机/建筑类别与 CoreCLR 完整脉冲未在真实客户端验证；本基础任务未做像素证明 |
| **C6 通用原始指针手势路由** | `ExtensionContext.LocalGestures` → `ExtensionLocalGestures`（`IDisposable`）；`GestureEvent`（`Down`/`Move`/`Up`/`Cancel`、按钮/修饰键/坐标/时间/指针）、`GestureCapture`、Poll/TryPoll 与捕获/释放接口；观察默认不吞原版输入，取消补齐终态 | `BatchBoardingGesture` 长按/死区/拖拽矩形/取消策略与 `BatchBoardingSession` 冻结/提交意图均纯实现；未订阅真实手势 | 未用真实 OS 输入证明短按不被吞/长按捕获/右键取消/失焦取消；Mars 未接线 |
| **C7 通用对象/类型只读属性与关系** | `World.CanEnterTransport(passengerId, transportId)`、`World.EntityStoreContains`；生成 `ReadQueryProxy.CanEnter` + 生产 `HostReadQueryBridge`（活对象校验、`Ok(true/false)`、`InvalidArgument`/`Unavailable` 区分）；`Techno.PassengerCargoCapacity/Count/TotalSize/CanAccept/IsEmpty/Passengers`；主句柄 `ObjectType.Passengers`/`SizeLimit`、`Techno.StableId` 等 | `BatchBoardingCore` 分配（BalancedRoundRobin/FillFirst、跳过不可接纳/耗尽）以调用方注入的稳定身份/容量/可接纳判定为输入；未查询真实载具/乘客 | 假宿主/纯测试不证明真实载具容量/乘客名单/可接纳布尔在活世界中正确；`CanEnter` 只有布尔/通用状态，不含细分拒绝原因；Mars 未接线 |
| **C8 通用玩家命令通道（权威复制）** | `ExtensionContext.PlayerCommands` → `ExtensionPlayerCommands`；`PlayerCommandAction`（EnterTarget/MoveToObject/Stop 白名单）、`PlayerCommandReceipt`、`PlayerCommandOutcome`/`Executed`/`Refused` 与细化拒绝原因、提交/轮询接口；引擎拥有并校验/复制/回执，不由扩展注册动作 | 只有 `BoardingCommitIntent`/确定性分配建议的纯意图；未提交任何命令 | 本任务未验证真实单机/联机双端、save/replay、拒绝回执或 NativeAOT/CoreCLR 实际复制；Mars 未接线 |

> 表中 SDK 原语名称来自本机 `I:\vera\extensions\src\Oreo.Extensions.Sdk\*.cs` 与打包出的 preview.3 托管程序集。SDK 源码与 Oreo 引擎不在本仓库本次改动范围内。

## 2.1 C9 本地屏幕候选只读快照（2026-12-27 追加，本次实现）

| 条目 | 内容 |
|---|---|
| ABI | `OreoHostApi.LocalScreenPick@248`（248→256 字节，append-only）；`OreoLocalScreenPickInfo` 24B `Revision u64@0/Epoch u64@8/Count u32@16/Flags u32@20`；`OreoLocalScreenPickEntry` 24B `Subject u64@0/ScreenX i32@8/ScreenY i32@12/Flags u32@16/Reserved u32@20`；capability bit 6 `LocalScreenPickV1 = 64UL`；`OreoLocalScreenPick`：`SchemaVersion=1`、`InfoActive=1`、`InfoTruncated=2`、`EntryOwned=1`、`MaxEntries=2048` |
| SDK | `ExtensionContext.LocalScreenPick` → `ExtensionLocalScreenPick`；`TryGetSnapshot(out LocalScreenPickSnapshot)`（sizing/copy 协议，变更时重试）；`LocalScreenPickEntry(Subject, ScreenX, ScreenY, Flags)` 含 `Owned`；快照 `Revision/Epoch/Count/Flags/Entries/Active/IsTruncated`；guard 为 `StructSize>=256`、ABI major 1、capability bit 6、非空回调，旧 248 host 不读 ≥248 槽 |
| 引擎发布 | 主线程每帧 `app::local_screen_pick::sync`（同 `ext_ui::overlay_active` 门控；replay/watcher/pause/menu/modal/outcome/shell inactive；lent tick 保持上一快照）。候选来自 `tactical_band_preflight_entity_encounter_order`（框选同源可选中资格、绘制顺序、2048 上限，truncated 标记）；`ScreenX/Y = round((painted_anchor 或 pose.screen - visual_lift - round(camera)) * zoom)`，与 `LocalGestureEvent.X/Y` 同帧像素；`EntryOwned = sim.control_projection().can_order(owner)`。只读，不写模拟/哈希/存档/联机；有界 mailbox（revision 按内容变化、epoch 按 scope 切换）；`teardown` 接在匹配清理与 `reset_scenario_exit_runtime`；host 回调 `host_local_screen_pick`（sizing/copy，null info=-1、未授权=-4） |
| Mars 接线 | `BatchBoardingComponent.TryResolvePending` 用 `UiPixelCircle.Contains(entry.ScreenX, entry.ScreenY)`（边界含）从 `Entries` 取 `rangeIds`（`OwnCarriersOnly` 还要求 `entry.Owned`），顺序保持 encounter order；随后仍 C7 容量/类别/`CanEnterTransport`、Planner、C8 EnterTarget。旧宿主/快照不可用/非活跃：`source=selection-fallback`、沿用旧选中快照。日志 `kind=screen-pick ... hits=N entries=id@x,y,own;...` / `kind=resolve ... source=circle ... fallback=false` |
| 证据 | SDK `LocalScreenPickTests` 34/34；`abi_gen.py --check` 通过（234 ids）；ext-native lib 7/7；Mars core 75/75、integration 14/14、SelectionHighlight 42/42；NativeAOT 真机闭环 `run-c9-final-closedloop-20261227-050333`：只选 E1 364/365（FV 359 未被选中）→ `screen-pick count=11 hits=2 entries=365@1200,242,own;359@1260,272,own` → `resolve rangeIds=365,359 source=circle ... fallback=false` → `plan carriers=1 assignments=1` → `submit actor=364 carrier=359 accepted=true` → `Executed` → `frame136 actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`；负例 `run-c9-smallcircle-negative-20261227-050008` 小圆只命中 E1 365（`hits=1`）→ `carriers=0 assignments=0` 零提交。MaxEntries 截断/多车/多类型/联机/回放/CoreCLR 交互未验（CoreCLR 仅重建） |

## 3. Mars 已接线的 C1 配置层（细节）

- **节映射**：纯加载器与说明书使用逻辑节名 `Mars.UI.<Feature>`（`MarsFeatureIniSource.LogicalSectionPrefix`）；引擎最终合并 rules 实际读取的是物理节 `Oreo.Extensions.Mars.UI.<Feature>`（`PhysicalSectionPrefix = "Oreo.Extensions." + LogicalSectionPrefix`）。`MarsFeatureIniSource.ToPhysicalSection` 只接受 ASCII 大小写精确的 `Mars.UI.<非空>` 逻辑名；已带前缀、大小写不符或其它节名确定性抛 `MarsConfigException`，不会静默当作缺节默认。
- **存在性保真**：`Found` → `TryGetValue` 返回 `true` 与原值（不裁剪、不改写）；`Empty`（作者写 `Key=`，含后续层清空先前非空值）→ 返回 `true` 且 `rawValue == ""`；`Missing`（无节/无键）→ 返回 `false` 且 `null`，纯加载器采用文档默认。`Empty` 是否等价于默认由各加载器文档规定（当前数值键空值取默认；字符串键如 `FrameAsset=` 保留显式空串语义）。
- **失败关闭**：`HostUnavailable`、`RulesUnavailable`、`AccessRefused`、`InvalidArgument`、`HostError` 一律抛 `MarsConfigException`（`Section` 为逻辑节、`Key`、`RawValue=null`、`Reason` 含宿主状态名），不返回 `Missing`/空值/默认；调用方捕获后记录并禁用功能，禁止半初始化。
- **代际与缓存**：`MarsFeatureConfigCache<T>(Func<IMarsIniSource,T> loader).Get(MarsFeatureIniSource source)` 在加载前捕获 `OreoFeatureConfigEpoch.Current`，只有缓存代际等于当前 `Generation` 才复用同一解析实例（零宿主读取）；代际变化后先清空旧缓存再完整重读/重校验一次。显式 `OreoFeatureConfigEpoch.Invalidate()` 或 `cache.Invalidate()` 同样强制重读。新代际加载失败（非法配置或宿主错误）不缓存任何结果、不保留上一代可用值，下一次 `Get` 重试。`ScenarioRestored` 也保守重读；所有重读都针对宿主当前已加载 rules，**不表示规则热重载**。
- **验证**：`tests/UI.IntegrationChecks`（真实 `Oreo.Extensions.Sdk` 包 + 真实 `Oreo.Extensions.Mars.UI` 程序集 + 进程内假 `OreoHostApi`）覆盖 14 组：物理节映射/哈希/category-4、Found 原值逐字、Missing/Empty/Found、全键三加载器、模板默认、非法/跨键定位、五种宿主失败、非法参数无宿主访问、同代复用、新场景/恢复/显式失效/生命周期代际重读、失败不缓存/不回退、同代并发只加载一次。**仅托管 SDK 读取层 + Mars 适配层行为，不是引擎运行证据。**

## 4. 本地包与可复现性

- `Directory.Build.props` 的 `OreoExtensionsPackageVersion` 为 `0.1.0-preview.3`；根 `nuget.config` 只把 `I:\vera\artifacts\round86\mars\loop0\packages` 列为包源（无公共 NuGet）。
- 本次实测包：`Oreo.Extensions.Sdk.0.1.0-preview.3.nupkg` 3,391,983 B，SHA-256 `a3c3ea20f9e8b67188b4f6c77b0632d27b4cea2b6a98f31f54e660263215cc71`（内嵌 Sdk/Raw/Bindings 三 DLL）；`Oreo.Extensions.Generators.0.1.0-preview.3.nupkg` 54,104 B，SHA-256 `64e546221c41267df8103e680073659a04c7a3fbcd5a96a7754ddc6bebb2d281`（仅 analyzer）。
- 还原/构建实测结果与缓存清理步骤见根 [README](../README.md) 的「构建与检查」节与 [release/status.md](release/status.md)。

## 5. 仍然不能宣称的内容

- （2026-12-26 的历史初稿段落，已被后续接线证据取代）当前三个组件均已接线并有 NativeAOT 单机真实客户端证据：UnitFilterBar（cameo/九宫格/真实鼠标点击格 C3）、SelectionHighlight（脉冲/提亮/清除）、BatchBoarding（圆形范围 + C9 圆命中 FV + 实际登车）；各自仍有边界，以各自说明书与 [release/status.md](release/status.md) 为准。
- 本次基础集成没有启动游戏、没有验证真实宿主的 `IniValue` 返回、场景 epoch 转发、选择/素材/高亮/手势/命令行为；也没有 NativeAOT/CoreCLR 运行时加载包或像素/联机证据。NativeAOT publish 与 CoreCLR build 成功只证明本地包可编译/发布。
- 不提供规则热重载；不把 `OreoFeatureConfigEpoch` 的托管代际计数当作引擎状态或联机同步数据。

## 6. 历史记录

2026-12-23 的审计口径（当时只有 preview.1/preview.2 旧包，C1–C8 在 SDK 公开面缺失，Mars 仅纯内核 71 项检查）已被本页取代；当时的审计正文保留在主仓 `artifacts/round86/mars/PRIMITIVES-AUDIT.md`（不在本仓库）。本页只描述当前本地 preview.3 包与 Mars 基础接线状态。
