# Oreo.Extensions.Mars

Mars 是独立仓库的新扩展库，建立在现有 Oreo C# 扩展层之上，不属于 Oreo 引擎仓库或 `Oreo.Extensions.Sharp` 主仓库。扩展层只通过 NuGet `PackageReference` 消费，不使用跨仓 `ProjectReference` 或 submodule。

**当前阶段（2026-12-27）：本地 `0.1.0-preview.3` 包可还原/构建；档案 `UI/Features/` 已接线三项真实组件并在 NativeAOT 真实静音 debug 客户端取得部分验证。** `UnitFilterBar`（`mars.ui.unit_filter_bar@1.0.0#1`）：真实选区读取、最终 rules/ART cameo 元数据、C4 `UiImage` cameo + Mars 自绘九宫格边框 + 高亮黄框/底色像素、C3 `LocalSelection.Remove` 点击接线已证；多分组/真实鼠标点击/CoreCLR 完整交互未验。`BatchBoarding`（`mars.ui.batch_boarding@1.0.0#1`）：真实手势观察→长按 `TryCapture` 捕获→共享拖框预览→C7 真实容量查询→Planner→C8 `EnterTarget` 提交→`Executed`→**单位实际进入货舱已验证**（NativeAOT 静音真实客户端 `frame 123 actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`，单机单人 E1→FV；合法 Size-diamond 坐标夹具）。**仍有限：屏幕范围暂等同释放时选中快照而非几何交集；非仅“进入载具意图”触发；多车/多类型/联机/回放未验证**（曾记录的 `Executed` 未登车已查明为旧夹具坐标越界，已修正）。`SelectionHighlight`（`mars.ui.selection_highlight@1.0.0#1`）：前序任务已接线并部分验证（NativeAOT 脉冲/回读/取消清除/像素；CoreCLR 加载读配置），带 C5 限制。纯内核/加载器检查 **73 项**（新增 NineSliceGeometry）；C1 假宿主集成 **14 项**、SelectionHighlight 合同 **42 项** 均通过。**以上均为部分验证，非完整验收；CoreCLR 三项注册/配置已真实跑通，完整交互与联机未验。**

> **素材许可（2026-12-27）**：真实零售 `uiext.pcx` 由用户本地提供，**不提交、不随仓库分发**（`.gitignore` 忽略 `assets/ui/uiext.pcx`）；仓库只提交 Mars 自有的 GPL 素材 `assets/ui/mars_frame.pcx`、`uinocameo.pcx`、`mars_white.png`、`mars_circle_fill.png`、`mars_circle_ring.png`。本地导入与清理见 `tools/import_real_uiext.py`，实测见 [`docs/features/ui-unit-filter-bar.md`](docs/features/ui-unit-filter-bar.md) §10。

## 模块与工程

| 位置 | 职责 |
|---|---|
| `Renders/` | `Oreo.Extensions.Mars.Renders`：渲染便利扩展模块；当前只预留模块边界，尚无功能 |
| `UI/` | `Oreo.Extensions.Mars.UI`：UI 与交互扩展模块；纯内核在 `UI/Core/`，配置加载与 C1 适配在 `UI/Config/`，已接线的 SelectionHighlight 组件在 `UI/Features/` |
| `Pack.Mars.NativeAot/` | NativeAOT 薄壳，组装所有模块为原生 `OreoPack.Mars.dll`，不写功能逻辑 |
| `Pack.Mars.CoreClr/` | CoreCLR 薄壳，组装所有模块为托管 `OreoPack.Mars.CoreClr.dll`，不写功能逻辑；已设 `CopyLocalLockFileAssemblies=true` 让真实 CoreCLR 宿主从 pack 目录解析 SDK/Raw/Bindings 与模块依赖 |
| `Directory.Build.props` | 集中声明 SDK NuGet 版本，当前 `0.1.0-preview.3`（与本地打包源码一致） |
| `nuget.config` | 根目录还原配置：唯一包源是本地 `I:\vera\artifacts\round86\mars\loop0\packages`；全局缓存 `F:\DevCache\nuget` 仅提供 NativeAOT 所需的 .NET 工具链包 |
| `manifest.nativeaot.json` / `manifest.coreclr.json` | 两个后端的加载清单；当前登记三项：`mars.ui.selection_highlight`、`mars.ui.unit_filter_bar`、`mars.ui.batch_boarding`（均 `1.0.0` schema `1`） |
| `bridge/` | CoreCLR 原生桥接落点，二进制不入库；实际宿主加载仍需扩展层提供 `oreo_coreclr_bridge.dll` |
| `tests/UI.CoreChecks/` | 纯内核/配置加载器检查：只编译 `UI/Core/*` 与 `UI/Config/{MarsIni,UiSettingsLoader}.cs`，刻意不引用 SDK 包 |
| `tools/run-muted-probe.ps1` | 真实静音客户端探针（Mars NativeAOT/CoreCLR pack + 现有选择/手势驱动），部署 `assets/ui` 并采集标记/PPM/结果 JSON |
| `tools/generate_ui_assets.py` | 生成 Mars 自有 GPL 素材 `mars_white.png`/`mars_frame.pcx`（24×24 九宫格回退边框）/`uinocameo.pcx`/`mars_circle_fill.png`+`mars_circle_ring.png`（圆形范围预览的 256×256 RGBA 盘/环） |
| `tools/import_real_uiext.py` | 可选本地导入：解码用户提供的零售 `uiext.pcx`（472×448 3-plane PCX）、按参考 `FixCornerFringe` 口径清理四角近洋红过渡像素后写入**被 `.gitignore` 忽略**的 `assets/ui/uiext.pcx`；不提交零售素材 |
| `tests/UI.IntegrationChecks/` | C1 配置集成检查：引用本地 preview.3 `Oreo.Extensions.Sdk` 包与 `UI` 工程，用进程内假 `OreoHostApi` 驱动真实 SDK 读取层，不需要游戏宿主 |
| `tests/UI.SelectionHighlightChecks/` | SelectionHighlight 纯逻辑/合同/元件辅助检查（不引用 SDK 包；并行功能变更交付） |
| `docs/` | 模块/功能说明书、INI 模板、SDK 能力与接线状态、发布状态 |

## 构建与检查（本地 preview.3，实测）

2026-12-26 本机实测均将 `TEMP`/`TMP` 重定向到 `I:\Temp`，未改动 `I:\vera\Oreo`、SDK 或生成器源码：

```powershell
$env:TEMP='I:\Temp'; $env:TMP='I:\Temp'
cd I:\Oreo.Extensions.Mars
dotnet restore UI\Oreo.Extensions.Mars.UI.csproj
dotnet build UI\Oreo.Extensions.Mars.UI.csproj -c Release --no-restore --nologo
dotnet run --project tests\UI.CoreChecks\UI.CoreChecks.csproj -c Release --nologo
dotnet run --project tests\UI.IntegrationChecks\UI.IntegrationChecks.csproj -c Release --nologo
dotnet run --project tests\UI.SelectionHighlightChecks\UI.SelectionHighlightChecks.csproj -c Release --nologo
dotnet build Pack.Mars.CoreClr\Pack.Mars.CoreClr.csproj -c Release --nologo
dotnet publish Pack.Mars.NativeAot\Pack.Mars.NativeAot.csproj -c Release -r win-x64 --nologo
```

| 命令（基础集成 + 并行 SelectionHighlight 均已落地后的最终工作区；基础任务实测） | 实际结果 |
|---|---|
| `dotnet restore UI\Oreo.Extensions.Mars.UI.csproj` | exit 0；从本地 preview.3 源还原当前包，0 警告 |
| `dotnet build UI\... -c Release --no-restore` | exit 0；**0 警告 / 0 错误**；`UI/bin/Release/net10.0/Oreo.Extensions.Mars.UI.dll` 93,184 B，SHA-256 `0D744E5C…` |
| `dotnet run --project tests\UI.CoreChecks -c Release` | exit 0；`mars ui core checks: 71 passed, 0 failed` |
| `dotnet run --project tests\UI.IntegrationChecks -c Release` | exit 0；`mars ui integration checks: 14 passed, 0 failed` |
| `dotnet run --project tests\UI.SelectionHighlightChecks -c Release` | exit 0；`mars selection highlight checks: 42 passed, 0 failed` |
| 全新空缓存验证（基础阶段 `NUGET_PACKAGES=I:\Temp\mars-clean-nuget-1736`）的集成检查 restore/build/run | restore exit 0；缓存仅含 `oreo.extensions.sdk`、`oreo.extensions.generators` 的 `0.1.0-preview.3`；build **0 警告 / 0 错误**；run 14/14 通过（此验证在组件落地前完成；最终工作区构建使用已刷新的常规缓存） |
| `dotnet build Pack.Mars.CoreClr\... -c Release` | exit 0；**0 警告 / 0 错误**；`Pack.Mars.CoreClr/bin/Release/net10.0/OreoPack.Mars.CoreClr.dll` 19,968 B，SHA-256 `86206257…`（同目录复制出 SDK/Raw/Bindings 与模块 DLL） |
| `dotnet publish Pack.Mars.NativeAot\... -c Release -r win-x64` | exit 0；`Pack.Mars.NativeAot/bin/Release/net10.0/win-x64/publish/OreoPack.Mars.dll` 1,495,552 B，SHA-256 `D85AB13A…` |

- 以上最终工作区哈希来自本基础任务在并行组件/清单落地后的重新构建；真实客户端运行证据（NativeAOT 静音探测与 PPM 像素对比、CoreCLR 产品包单独加载）由 SelectionHighlight 功能任务记录在 [docs/features/ui-selection-highlight.md](docs/features/ui-selection-highlight.md) 与 `artifacts/round86/mars/feature-selection-highlight/`，**不是本基础任务产生**；其探测所用 exe/包哈希以该任务证据为准。
- **本基础任务只证明构建/发布与无宿主检查通过**：没有由基础任务启动真实游戏宿主；真实客户端证据仅覆盖功能说明书列出的 SelectionHighlight 范围与限制，不代表 C1 在真实宿主的全部边界、输入、联机、save/replay 或 LAN 已验证。
- **本地包身份**：`Oreo.Extensions.Sdk.0.1.0-preview.3.nupkg` 3,391,983 B，SHA-256 `a3c3ea20f9e8b67188b4f6c77b0632d27b4cea2b6a98f31f54e660263215cc71`（内嵌 `Oreo.Extensions.Sdk.dll`、`Oreo.Extensions.Sdk.Raw.dll`、`Oreo.Extensions.Bindings.dll`）；`Oreo.Extensions.Generators.0.1.0-preview.3.nupkg` 54,104 B，SHA-256 `64e546221c41267df8103e680073659a04c7a3fbcd5a96a7754ddc6bebb2d281`（仅 analyzer）。未发布公共源。
- **缓存注意**：本机 `F:\DevCache\nuget` 原先残留 10:06 生成的同名旧 `0.1.0-preview.3`（不含 C1–C8 新原语）。本次只把 `oreo.extensions.sdk\0.1.0-preview.3` 与 `oreo.extensions.generators\0.1.0-preview.3` 两个旧缓存目录移到 `I:\Temp\nuget-stale-oreo-preview3-20261226-173101`，随后还原得到新包（`Oreo.Extensions.Sdk.dll` 8,573,952 B SHA-256 `CB5D3900…`；Raw 61,440 B `50A3196B…`；Bindings 6,290,944 B `09701110…`；Generators analyzer 185,344 B `12D18443…`）。若缓存再次被旧包占用，删除对应 `0.1.0-preview.3` 缓存目录，或把 `NUGET_PACKAGES` 指向全新空目录后重试；不要只依赖 `--force`。
- NativeAOT publish 还消费 `F:\DevCache\nuget` 里已安装的 `Microsoft.DotNet.ILCompiler` / `runtime.win-x64.Microsoft.DotNet.ILCompiler` 等工具链包（不在 Mars 本地源）；托管 restore/build 可在全新空 `NUGET_PACKAGES` 下仅靠本地源完成，未验证空缓存/离线的 NativeAOT 发布。

## C1 配置适配与代际缓存（已实现于 `UI/Config/`）

`UI/Config/MarsFeatureIniSource.cs`、`UI/Config/MarsFeatureConfigCache.cs` 是 Mars 侧唯一接入官方功能级 INI 的适配层：

- **物理节名**：引擎最终合并 rules 的 category-4 只读取 `[Oreo.Extensions....]`。因此用户必须把设置写在 `[Oreo.Extensions.Mars.UI.UnitFilterBar]`、`[Oreo.Extensions.Mars.UI.SelectionHighlight]`、`[Oreo.Extensions.Mars.UI.BatchBoarding]`（模板见 [`docs/ini/mars.example.ini`](docs/ini/mars.example.ini)）。纯加载器的逻辑节名仍是 `Mars.UI.*`（`UiSettingsLoader.*Section`），由 `MarsFeatureIniSource.ToPhysicalSection` 做 `Mars.UI.X → Oreo.Extensions.Mars.UI.X` 映射；只写 `[Mars.UI.X]` 的旧草稿不会被真实 SDK 通道读到，会得到缺节默认值。
- **保真读取**：底层 `ExtensionContext.TryReadFeatureIni` 的 `Found` → `true` + 原值；`Empty`（作者显式 `Key=`，含后层空值清除前层）→ `true` + `""`；`Missing` → `false` + `null`。非 `Found/Empty/Missing` 的宿主状态（`HostUnavailable`/`RulesUnavailable`/`AccessRefused`/`InvalidArgument`/`HostError`）一律抛 `MarsConfigException` 失败关闭，不伪装成缺键默认。非法/已带前缀/大小写不符的逻辑节名也在访问宿主前拒绝。
- **代际重校验**：`MarsFeatureConfigCache<T>` 在加载前捕获 `OreoFeatureConfigEpoch.Current`；仅当缓存代际等于当前 `Generation` 才复用解析实例（零宿主读取）。新场景（`ScenarioChanged`）、快照恢复（`ScenarioRestored`）、运行时初始化/重新初始化/关闭或 `OreoFeatureConfigEpoch.Invalidate()` / `cache.Invalidate()` 推进代际后，下一次 `Get` 先丢弃旧值再完整重读并校验。恢复也保守重读；**不提供规则热重载**，同代际内修改规则存储不会自动生效。
- **失败不缓存**：加载器抛 `MarsConfigException`（非法值/跨键约束失败）或宿主读取失败时异常原样传播，缓存保持为空，下一次 `Get` 重试；新代际加载失败绝不回退返回上一代设置。

组件接线时按如下方式消费（SelectionHighlight 真实组件据此接入；其他功能尚未消费）：

```csharp
using Oreo.Extensions;
using Oreo.Extensions.Mars.UI.Config;

var source = new MarsFeatureIniSource(context); // 绑定本 pack 的 ExtensionContext
var cache = new MarsFeatureConfigCache<SelectionHighlightSettings>(UiSettingsLoader.LoadSelectionHighlight);
try
{
    SelectionHighlightSettings settings = cache.Get(source); // 首次/代际变化时读取并严格校验；同代复用
    // 仅在完整校验成功后启用功能；之后失败应记录一次并禁用，不得半初始化。
}
catch (MarsConfigException ex)
{
    context.Log("mars config rejected: " + ex.Message);
    // 禁用该功能；缓存为空，下一次 Get 会重试。
}
```

集成检查用假宿主写死最终合并值并统计 `IniValue` 回调，验证了：三节全键映射、模板默认、Found 原值逐字、Missing/Explicit-Empty、非法范围/布尔/枚举/跨键诊断、五种宿主失败、非法参数零宿主访问、同代复用零额外读取、新场景/恢复/显式失效/运行时生命周期各自只重读一次、失败不缓存/不回退、并发同代共享一次加载。**它证明的是托管 SDK 读取层 + Mars 适配/缓存/加载器的契约，不是引擎最终配置实际送达或任何功能在游戏内生效。**

## 硬性约束

根目录 [`AGENTS.md`](AGENTS.md) 对所有贡献者和 Agent 生效：

- **H1**：所有功能必须通过 INI 暴露设置，开关、阈值、布局、颜色、时序、策略等全部有文档化键表；不得硬编码不可配置。
- **H2**：每次新增功能必须提供独立说明书，与代码、INI、manifest 同步落地并如实标注状态。

## 首批 UI 功能

| 功能 | 来源 | 归属 | 当前状态（2026-12-26） | 说明书 |
|---|---|---|---|---|
| 单位选择栏（3×3 单位分组过滤面板） | 行为复刻，参考 `UnitFilterPanel` / `UnitFilterButton` / `UnitGroup` | `UI` | **已接线，部分验证**：真实组件已登记；NativeAOT 真实静音客户端验证配置/选择、cameo+高亮像素；**真实鼠标点击格走 C3 Remove 已在可见窗口实测**（`kind=click slot=1 group=BFRT ... Accepted`）；**真实零售 `uiext.pcx` 472×448 已加载并绘制，1:1 中点裁剪九宫格四角+四边逐像素一致（§10）**；缺省时回退 Mars 自有 `mars_frame.pcx`；默认 `BottomMargin=56` 让出底部命令栏；详见说明书 §6、§10 | [ui-unit-filter-bar.md](docs/features/ui-unit-filter-bar.md) |
| SelectionHighlight（柔和的选中脉冲高亮） | 行为复刻，参考 `GeneralHooks/SelectionHighlight.cs` | `UI` | **已接线，部分验证**：真实组件 `mars.ui.selection_highlight@1.0.0#1` 已登记 NativeAOT/CoreCLR manifest 并经 `MarsFeatureIniSource`/`MarsFeatureConfigCache<T>` 严格读配置；NativeAOT 真实静音客户端已验证默认脉冲/回读/取消清除/禁用与非法配置不生效/PPM 像素提亮，CoreCLR 产品包可加载/读配置；受 C5 仅加性亮度（参考日光 1000）、无独立建筑动画目标（`ApplyToBuildingAnims=false` 保守排除整个建筑类别）、激活态抑制/飞机建筑/CoreCLR 完整脉冲未真实验证等限制，**非完整验收**（详见说明书 §7–§9） | [ui-selection-highlight.md](docs/features/ui-selection-highlight.md) |
| 批量上车（长按进入载具后拖圆自动分配） | 新功能，非迁移 | `UI` | **已接线，单机 NativeAOT 闭环已验（圆命中未选中的载具→实际登车）**：真实手势捕获/共享圆形预览/C9 `LocalScreenPick` 按圆筛选候选/C7 容量/Planner/C8 `EnterTarget` Executed → `actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`（只选 E1×2、**未选 FV**，圆命中 FV 359，frame 136）；**2026-12-27：长按拖动改为以长按点为圆心的圆形范围预览（圆盘+圆环）与圆形意图，静音逐像素验证了圆，C9 闭环真机验证**；仍有限：通用长按拖圆触发（非仅载具意图）、旧宿主/无快照时退回选中快照、多车/多类型/联机未验；详见说明书 §7.2–§7.4 | [ui-batch-boarding.md](docs/features/ui-batch-boarding.md) |

INI 模板在 [`docs/ini/mars.example.ini`](docs/ini/mars.example.ini)，物理节名见上；键的缺省、空值、合法范围、非法值禁用语义以各说明书和 `UiSettingsLoader` 为准。纯加载器 `MarsIniDocument` 仍是模板/工具/无 SDK 检查用的纯文本解析器，不是引擎最终配置源；运行时来源是 `MarsFeatureIniSource`。C1–C9 的 SDK 原语清单与 Mars 接线边界见 [`docs/sdk-capabilities.md`](docs/sdk-capabilities.md)。

> **能力口径（2026-12-26 更新）：** SDK 本地 preview.3 包已提供 C1–C9 通用原语：功能级最终 INI（C1）、通用本地选择只读/变更（C2/C3）、`UiImage` 本地素材句柄与通用图像绘制（C4）、`LocalPresentation` 本地逐对象呈现贡献（C5）、`LocalGestures` 原始指针手势（C6）、乘客/容量/可接纳只读关系与类型元数据（C7）、`PlayerCommands` 通用玩家命令通道（C8）、**`LocalScreenPick` 只读本地屏幕候选快照（C9，ABI 1.0 `@248`，capability bit 6）**。Mars 只把 C1 接到配置适配/缓存层；Cameo 优先级与九宫格、高亮曲线/tracker、长按拖框/分配仍是 Mars 自己的逻辑，其余功能是否/如何消费这些原语由各功能实现与证据决定。

### 当前已实现并验证的内核、配置基础与 SelectionHighlight 组件

| 位置 | 已实现内容 |
|---|---|
| `UI/Core/SelectionHighlightCore.cs`、`SelectionHighlightTracker.cs` | 配置范围校验、520ms 默认强度曲线、亮度叠加与上限、隐形/护盾/铁幕抑制判定；选中对象独立跟踪、强度变化/首次/完成报告、取消选中残影“仅对仍存活同身份对象重绘”的意图、地址槽复用/清理/时钟回绕 |
| `UI/Core/UnitFilterBarCore.cs`、`UnitFilterBarPresenter.cs`、`UnitCameoResolver.cs`、`NineSliceGeometry.cs` | 配置范围校验、3×3 默认/自定义布局公式、己方分组/隐藏/同组代表、点击应取消选中的己方对象集合；展示模型仅排序后分组键集合变化才重建，同集合保留旧顺序/代表，支持容量截断与 Reset；ART 节 Image/ID 回退、SHP 名归一、CameoPCX→Cameo SHP→CameoFile SHP→Mars 占位 PCX→引擎默认 SHP→黑底的逐级可用性探测优先级（不加载/绘制） |
| `UI/Core/BatchBoardingCore.cs`、`BatchBoardingGesture.cs`、`BatchBoardingSession.cs` | 配置范围校验、稳定身份排序、`BalancedRoundRobin`/`FillFirst` 分配、不可接纳跳过/容量耗尽未分配、禁用/非法输入拒绝；本地指针按下/长按阈值/死区/拖拽矩形归一/释放提交或原版短按或取消/右键与外部取消；会话在首次进入批量模式时冻结升序单位句柄、有效释放产出 `BoardingCommitIntent`（最终归一化屏幕范围+冻结单位），取消/短按不产出并清空，预览关闭仍保留提交范围 |
| `UI/Config/MarsIni.cs`、`UiSettingsLoader.cs` | `IMarsIniSource` 只读键源接口；严格布尔/整数/枚举/RGB/RGBA 解析；三节全部键映射到已验证设置对象；缺节/缺键/空值默认；非法值抛带节/键/原值/原因的 `MarsConfigException`；跨键约束（Columns×Rows、PeakExtraIntensity≤MaxIntensity）拒绝；纯文档解析器支持模板检查 |
| `UI/Config/MarsFeatureIniSource.cs`、`MarsFeatureConfigCache.cs` | C1 真实 SDK 配置通道适配（逻辑节→物理节、Found/Empty/Missing 保真、宿主失败关闭、无效参数拒绝）与基于 `OreoFeatureConfigEpoch` 的代际解析缓存（同代复用、代际重读、失败不缓存/不回退、显式失效、线程安全）；由 `tests/UI.IntegrationChecks` 14 项覆盖 |
| `UI/Features/SelectionHighlightContract.cs`、`SelectionHighlightComponent.cs` | 并行功能变更交付的真实组件：`HookFrameEnd` 中读取/校验配置 → C2 本地选中快照 → 生成只读对象状态 → Mars 曲线/tracker/抑制合同 → C5 `LocalPresentation` 提交与回读；纯逻辑合同由 `tests/UI.SelectionHighlightChecks` 42 项覆盖，真实静音运行/像素证据与能力限制见其说明书 §7–§9 |

纯内核检查（无需 SDK/游戏宿主）：

```powershell
dotnet run --project tests\UI.CoreChecks\UI.CoreChecks.csproj -c Release --nologo
```

2026-12-27 实测：`mars ui core checks: 75 passed, 0 failed`（exit 0；新增 `UiPixelCircle` 圆心/半径/边界/外接正方与圆形手势/会话断言；真实 472×448 `uiext.pcx` 九宫格中点裁剪 1:1 与平铺上限检查保留）。其中 cameo 解析 7 组、会话 7 组、presenter 4 组、INI 驱动纯内核的 3 组契约场景均在列：自定义高亮 INI → tracker/Core 曲线；自定义选择栏 INI → 布局/容量/presenter/过滤；自定义批量上车 INI → 长按会话产出范围与冻结单位 → `FillFirst` 分配计划。模板检查已改为验证物理节 `[Oreo.Extensions.Mars.UI.*]` 并把节头映射回逻辑名喂给无 SDK 加载器。纯检查只证明规则/状态机/严格解析/内存契约，不证明真实 harness 中引擎读取到这些值、真实素材探测/绘制、像素、输入或联机权威执行；`CommitIntent`/分配计划只是意图，不会发送到游戏。SelectionHighlight 的真实组件接线与真实静音客户端部分验证由并行功能任务另行提供证据；其余 `UnitFilterBar`/`BatchBoarding` 仍只有纯内核/加载器。

### C9 `LocalScreenPick` 闭环（2026-12-27）

- **能力**：只读快照给出当前本地活跃战场中可被战术框选候选的对象稳定 ID、帧像素绘制锚点 `(round((painted_anchor 或 pose.screen - visual_lift - round(camera)) * zoom))` 和是否本方可命令（`Owned`）；按框选同一套可选中资格与绘制顺序，上限 2048，字段 `Revision/Epoch/Count/Flags(Active|Truncated)`。`ExtensionContext.LocalScreenPick.TryGetSnapshot(out LocalScreenPickSnapshot)` 有 guard：非空 host、`StructSize>=256`、ABI major 1、capability bit 6、非空 `LocalScreenPick` 回调。
- **落点**：引擎 `I:\vera\Oreo`（新 util `ext_local_screen_pick.rs` + app `local_screen_pick.rs` + `ext_native.rs` host callback/注册/teardown + ABI 生成）；SDK `I:\vera\extensions\src\Oreo.Extensions.Sdk\LocalScreenPick.cs` + 34 项自检 `LocalScreenPickTests`；Mars `UI/Features/BatchBoardingComponent.cs` 用 `UiPixelCircle.Contains` 筛 `Entries`（`OwnCarriersOnly` 还要求 `Owned`），随后照旧 C7/Planner/C8。旧宿主/不可用快照退回原选中快照。
- **证据**：`run-c9-final-closedloop-20261227-050333`（NativeAOT 静音，只选 E1 364/365，FV 359 未被选中）：`screen-pick ... hits=2 entries=365@1200,242,own;359@1260,272,own` → `resolve rangeIds=365,359 source=circle ... fallback=false` → `plan carriers=1 assignments=1` → `submit actor=364 carrier=359 accepted=true` → `Executed` → `enter-readback frame=136 actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`。负例 `run-c9-smallcircle-negative-20261227-050008`：圆只命中 E1 365，FV 在外，`plan carriers=0 assignments=0`，零 submit。SDK `LocalScreenPickTests` 34/34；`PlayerCommandTests` 105、`LocalGestureTests` 237、`LocalPresentationTests` 123、`LocalSelectionTests` 67、`FeatureConfigEpochTests` 53 全过；Mars UI.CoreChecks 75、IntegrationChecks 14、SelectionHighlightChecks 42 全过。CoreCLR 仅重建未测交互（以 NativeAOT 为主）。

## 外部依赖：只有 NuGet 包

本仓库工程只引用以下包（版本统一取自 `Directory.Build.props` 的 `$(OreoExtensionsPackageVersion)`，当前 `0.1.0-preview.3`），不引用 `Oreo.Extensions.Sharp` 的 MSBuild 工程：

- `Oreo.Extensions.Sdk`：运行时 API；本地 nupkg 内已打包 `Oreo.Extensions.Sdk.dll`、`Oreo.Extensions.Sdk.Raw.dll`、`Oreo.Extensions.Bindings.dll`。
- `Oreo.Extensions.Generators`：编译期生成器，`OutputItemType="Analyzer"`、`ReferenceOutputAssembly="false"`、`PrivateAssets="all"`；本地 nupkg 只含 analyzer DLL，无运行时程序集。

`tests/UI.IntegrationChecks` 通过 `PackageReference` 消费本地预览包并引用真实 `UI` 工程，用来验证 C1 适配/缓存；它不属于游戏运行时。包尚未发布到公共 NuGet，本地还原依赖根 `nuget.config` 与上文缓存说明。

## 运行时边界与排错

- **功能是否生效看组件与证据**：只有纯内核/加载器检查或 C1 适配器存在，不代表功能注册或游戏内生效；以各功能说明书的状态行、manifest 与 `docs/release/status.md` 为准。
- **写了 `[Mars.UI.*]` 没生效**：运行时只读物理节 `[Oreo.Extensions.Mars.UI.*]`；请用 `docs/ini/mars.example.ini` 的节头，并把设置放在引擎最终合并的 rules/map 层，而不是独立未被引擎加载的文件。
- **配置读取抛 `RulesUnavailable`/`HostUnavailable`**：`RulesUnavailable` 表示在钩子世界之外或规则尚未就绪时读取；懒加载应发生在进入对局后的钩子中。`HostUnavailable` 表示宿主无 `IniValue` 回调或 ABI/布局过旧；必须视为失败并禁用功能，不能改为默认值继续。
- **配置非法**：`MarsConfigException` 的 `Message` 含逻辑节、键、原值、原因；记录一次并禁用对应功能。新代际读取失败不会沿用上一代设置。
- **没有热重载**：`OreoFeatureConfigEpoch` 只通知生命周期/场景/恢复边界；代际前进后下一次读取才重读当前 rules。同一对局内直接改磁盘文件不会生效。
- **CoreCLR 宿主加载**：`Pack.Mars.CoreClr` 已设 `CopyLocalLockFileAssemblies=true` 并复制 SDK/Raw/Bindings 与模块依赖，真实 CoreCLR 宿主加载还需提供 `bridge/oreo_coreclr_bridge.dll` 与匹配的 pack 目录/清单；SelectionHighlight 功能任务报告其产品包已在真实 CoreCLR 静音客户端单独加载/读配置，但未做完整 CoreCLR 脉冲驱动；本次基础任务本身未启动宿主。

## 许可证

Oreo.Extensions.Mars 采用 **GNU General Public License v3.0（GPL-3.0-only）** 授权。完整条款见仓库根目录 [LICENSE](LICENSE)；工程元数据中的 SPDX 标识为 `GPL-3.0-only`。分发或修改本项目时须遵守 GPLv3 的相应义务（包括向接收者提供对应源代码等）。
