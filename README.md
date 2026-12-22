# Oreo.Extensions.Mars

Mars 是独立仓库的新扩展库，建立在现有 Oreo C# 扩展层之上，不属于 Oreo 引擎仓库或 `Oreo.Extensions.Sharp` 主仓库。扩展层只通过 NuGet `PackageReference` 消费，不使用跨仓 `ProjectReference` 或 submodule。

**当前阶段：骨架 + 首批 UI 纯规则/状态机 + 严格 INI 契约加载器。** SDK 仍在迭代、NuGet 包尚未实际发布，引用 SDK 包的模块/薄壳尚未 restore/构建/运行；首批三个 UI 功能的纯规则内核、高亮跟踪/拖框手势/批量上车会话/选择栏 presenter 与 cameo 来源解析、以及把文档 INI 模板严格解析为设置对象的纯加载器已实现并通过不依赖 SDK 的独立检查（含 INI 驱动内核的契约场景）。但官方功能级 INI 宿主通道、组件注册、真实素材加载/引擎输入/渲染/权威命令均未接线，**不是可用功能，运行时不会读取这些设置或加载 cameo，会话/分配结果也不会被提交到引擎**。

## 模块与工程

| 位置 | 职责 |
|---|---|
| `Renders/` | `Oreo.Extensions.Mars.Renders`：渲染便利扩展模块；当前只预留模块边界，尚无功能 |
| `UI/` | `Oreo.Extensions.Mars.UI`：UI 与交互扩展模块；首批三个功能均归这里 |
| `Pack.Mars.NativeAot/` | NativeAOT 薄壳，组装所有模块为原生 `OreoPack.Mars.dll`，不写功能逻辑 |
| `Pack.Mars.CoreClr/` | CoreCLR 薄壳，组装所有模块为托管 `OreoPack.Mars.CoreClr.dll`，不写功能逻辑 |
| `Directory.Build.props` | 集中声明 SDK NuGet 版本，当前占位 `0.1.0-preview.1` |
| `manifest.nativeaot.json` / `manifest.coreclr.json` | 两个后端的加载清单；当前 `components` 为空，组件实现后才登记 |
| `bridge/` | CoreCLR 原生桥接落点，二进制不入库 |
| `docs/` | 模块/功能说明书、INI 契约草案、SDK 能力需求 |

后续新增模块（例如更多 Renders 或 UI 之外的分类）各自建独立类库并加入 `Directory.Build.props` 同级的 NuGet 版本策略，再在两个薄壳的 `ProjectReference` 中组装；薄壳仍保持零业务逻辑。

## 硬性约束

根目录 [`AGENTS.md`](AGENTS.md) 对所有贡献者和 Agent 生效：

- **H1**：所有功能必须通过 INI 暴露设置，开关、阈值、布局、颜色、时序、策略等全部有文档化键表；不得硬编码不可配置。
- **H2**：每次新增功能必须提供独立说明书，与代码、INI、manifest 同步落地并如实标注状态。

## 首批 UI 功能

| 功能 | 来源 | 归属 | 当前状态 | 说明书 |
|---|---|---|---|---|
| 单位选择栏（3×3 单位分组过滤面板） | 行为复刻，参考 `UnitFilterPanel` / `UnitFilterButton` / `UnitGroup` | `UI` | 纯内核+展示状态模型+cameo 来源解析+对应 INI 加载器已实现并检查；官方功能级 INI 通道/真实素材加载/绘制/选中未接线，不可用 | [ui-unit-filter-bar.md](docs/features/ui-unit-filter-bar.md) |
| SelectionHighlight（柔和的选中脉冲高亮） | 行为复刻，参考 `GeneralHooks/SelectionHighlight.cs` | `UI` | 纯公式+跟踪状态机+对应 INI 加载器已实现并检查；官方功能级 INI 通道/渲染钩子/实际重绘未接线，不可用 | [ui-selection-highlight.md](docs/features/ui-selection-highlight.md) |
| 批量上车（长按进入载具后拖框自动分配） | 新功能，非迁移 | `UI` | 分配内核+手势/会话状态机+对应 INI 加载器已实现并检查；官方功能级 INI 通道/引擎输入/容量查询/渲染/权威命令未接线，不可用 | [ui-batch-boarding.md](docs/features/ui-batch-boarding.md) |

INI 契约汇总在 [`docs/ini/mars.example.ini`](docs/ini/mars.example.ini)；纯加载器 `UI/Config/UiSettingsLoader.cs` 已能把它严格解析为三个已验证设置对象并通过检查，但运行时尚未接入官方功能级 INI 宿主通道（C1），引擎不会自动读这份模板。源接口 `IMarsIniSource` 要求区分缺键与存在但为空的键；`MarsIniDocument` 只是仓库模板/工具的纯文本实现，不是引擎最终合并配置来源。各自其余前置条件见说明书与 [`docs/sdk-capabilities.md`](docs/sdk-capabilities.md)。

> **2026-12-23 能力口径修订：** 所需的是通用对象/类型绑定、通用选择模型、通用本地图像绘制原语、通用世界绘制参数钩子、通用指针手势输入、通用玩家命令复制通道，而不是每个功能一个专用 SDK API。引擎内部已有乘客货舱/容量/可接纳判定、类型/ART 元数据与选择/绘制基础；缺口在 C# 公开桥接层。Cameo 优先级、九宫格切片/边框/布局、高亮曲线/tracker、长按拖框/分配都是 Mars 自己的逻辑。

### 当前已实现并验证的纯内核

| 位置 | 已实现内容 |
|---|---|
| `UI/Core/SelectionHighlightCore.cs`、`SelectionHighlightTracker.cs` | 配置范围校验、520ms 默认强度曲线、亮度叠加与上限、隐形/护盾/铁幕抑制判定；选中对象独立跟踪、强度变化/首次/完成报告、取消选中残影“仅对仍存活同身份对象重绘”的意图、地址槽复用/清理/时钟回绕 |
| `UI/Core/UnitFilterBarCore.cs`、`UnitFilterBarPresenter.cs`、`UnitCameoResolver.cs` | 配置范围校验、3×3 默认/自定义布局公式、己方分组/隐藏/同组代表、点击应取消选中的己方对象集合；展示模型仅排序后分组键集合变化才重建，同集合保留旧顺序/代表，支持容量截断与 Reset；ART 节 Image/ID 回退、SHP 名归一、CameoPCX→Cameo SHP→CameoFile SHP→Mars 占位 PCX→引擎默认 SHP→黑底的逐级可用性探测优先级（不加载/绘制） |
| `UI/Core/BatchBoardingCore.cs`、`BatchBoardingGesture.cs`、`BatchBoardingSession.cs` | 配置范围校验、稳定身份排序、`BalancedRoundRobin`/`FillFirst` 分配、不可接纳跳过/容量耗尽未分配、禁用/非法输入拒绝；本地指针按下/长按阈值/死区/拖拽矩形归一/释放提交或原版短按或取消/右键与外部取消；会话在首次进入批量模式时冻结升序单位句柄、有效释放产出 `BoardingCommitIntent`（最终归一化屏幕范围+冻结单位），取消/短按不产出并清空，预览关闭仍保留提交范围 |
| `UI/Config/MarsIni.cs`、`UiSettingsLoader.cs` | `IMarsIniSource` 只读键源接口；严格布尔/整数/枚举/RGB/RGBA 解析；三节全部键映射到已验证设置对象；缺节/缺键/空值默认；非法值抛带节/键/原值/原因的 `MarsConfigException`；跨键约束（Columns×Rows、PeakExtraIntensity≤MaxIntensity）拒绝；纯文档解析器支持模板检查 |

独立检查程序在 `tests/UI.CoreChecks/`，**只链接 `UI/Core/*.cs` 与 `UI/Config/*.cs`，刻意不引用 SDK 包**，因此可在 SDK 未发包时运行：

```powershell
dotnet run --project tests\UI.CoreChecks\UI.CoreChecks.csproj -c Release --nologo
```

2026-12-23 实测输出：`mars ui core checks: 71 passed, 0 failed`（exit code 0）。其中 cameo 解析 7 组、会话 7 组、presenter 4 组、INI 驱动纯内核的 3 组契约场景均在列：自定义高亮 INI → tracker/Core 曲线；自定义选择栏 INI → 布局/容量/presenter/过滤；自定义批量上车 INI → 长按会话产出范围与冻结单位 → `FillFirst` 分配计划。cameo 组验证 ART Image/ID 回退、SHP 后缀归一、CameoPCX→Cameo SHP→CameoFile→Mars 占位→引擎默认→黑底的逐级回退与空 TypeId 跳过 art。只证明纯规则/状态机/严格配置解析与这些**内存契约组合**，不证明运行时从引擎读取到这些值、探测或绘制真实素材，也不证明组件接线、渲染像素、引擎输入、真实载具查询/提交或联机权威执行；`CommitIntent`/分配计划只是意图，不会发送到游戏。

## 外部依赖：只有 NuGet 包

两个模块与薄壳都只引用以下预期包，版本取自 `Directory.Build.props` 的 `$(OreoExtensionsPackageVersion)`：

- `Oreo.Extensions.Sdk`：运行时 API；Raw ABI 由 SDK 包传递引入。
- `Oreo.Extensions.Generators`：编译期生成器，`OutputItemType="Analyzer"`、`ReferenceOutputAssembly="false"`、`PrivateAssets="all"`。

SDK 三个工程目前没有发包元数据，包实际不存在；正式 `PackageId`/版本/单包或双包形态由 `Oreo.Extensions.Sharp` 的评审决定。若最终只发一个内嵌 Analyzer 的包，删除显式 `Generators` 引用即可。

## 以后怎么恢复/构建（现在不执行）

SDK 包发布并更新 `OreoExtensionsPackageVersion` 后：

```powershell
dotnet restore UI\Oreo.Extensions.Mars.UI.csproj
dotnet publish Pack.Mars.NativeAot\Pack.Mars.NativeAot.csproj -c Release -r win-x64 --nologo
dotnet build Pack.Mars.CoreClr\Pack.Mars.CoreClr.csproj -c Release --nologo
```

CoreCLR 仍需要扩展层发行物提供的 `oreo_coreclr_bridge.dll` 放入 `bridge/`；manifest 完整性哈希在真实产物构建后补算。

## 许可证

Oreo.Extensions.Mars 采用 **GNU General Public License v3.0（GPL-3.0-only）** 授权。完整条款见仓库根目录 [LICENSE](LICENSE)；工程元数据中的 SPDX 标识为 `GPL-3.0-only`。分发或修改本项目时须遵守 GPLv3 的相应义务（包括向接收者提供对应源代码等）。
