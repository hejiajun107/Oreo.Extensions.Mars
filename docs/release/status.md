# Mars 发布/集成状态（本地预览）

- 更新：2026-12-26 18:03（Asia/Shanghai）
- 基线：`I:\Oreo.Extensions.Mars` `ae5a5ae` 工作区 + 本次基础集成未提交改动 + 并行 `mars-highlight-w1` 的 SelectionHighlight 未提交改动；依赖 `I:\vera\artifacts\round86\mars\loop0\packages` 的本地 `0.1.0-preview.3` 包（来自 `Oreo.Extensions.Sharp` 当前源码的本地打包产物，未发布公共 NuGet）。
- 范围：基础集成任务（C1 配置适配/代际缓存、本地包构建接线与基础文档）由 `mars-integration-base-w1` 完成；SelectionHighlight 真实组件、manifest 登记、功能说明书与真实客户端证据由 `mars-highlight-w1` 完成并在本文件引用。**本基础任务没有启动游戏宿主或修改 `I:\vera\Oreo`、SDK、生成器源码；没有提交 commit。**
- 总体结论（2026-12-26 20:22 更新）：构建/检查全部通过；SelectionHighlight 为「已接线，部分验证」（NativeAOT 真实静音客户端有配置/曲线/回读/取消/像素证据，带 C5 限制，非完整验收）；**UnitFilterBar 与 BatchBoarding 已接线为真实组件并登记两个 manifest，均有 NativeAOT 真实静音客户端部分证据与明确限制，非完整验收**（此前“仍不可用”为历史快照）。

## 1. 状态一览

| 项目 | 状态 | 证据 / 边界 |
|---|---|---|
| 本地 preview.3 SDK 包消费（`PackageReference`） | ✅ 可还原/构建 | 干净 `NUGET_PACKAGES` 仅本地源 restore exit 0；缓存仅两个 Oreo 包 |
| `Oreo.Extensions.Mars.UI` 模块（C1 适配器 + SelectionHighlight 组件） | ✅ 构建 | 最终工作区 Release 0 警告 / 0 错误；`Oreo.Extensions.Mars.UI.dll` 93,184 B SHA-256 `0D744E5C…` |
| `Pack.Mars.CoreClr` 薄壳 | ✅ 构建；功能任务报告真实 CoreCLR 加载/读配置 | 最终工作区构建 0 警告 / 0 错误；`OreoPack.Mars.CoreClr.dll` 19,968 B SHA-256 `86206257…`，目录复制 SDK/Raw/Bindings 与模块。基础任务未加载宿主；功能任务报告产品包在真实静音客户端单独加载、backend 2、组件登记、读配置、干净退出，未做完整 CoreCLR 脉冲驱动 |
| `Pack.Mars.NativeAot` 薄壳 | ✅ publish；功能任务报告真实静音 NativeAOT 证据 | 最终工作区 publish exit 0；`OreoPack.Mars.dll` 1,495,552 B SHA-256 `D85AB13A…`；依赖机器全局缓存的 ILCompiler。真实运行证据见功能说明书；本基础任务未启动宿主 |
| 纯内核/加载器检查（无 SDK） | ✅ 71/71 | `tests/UI.CoreChecks` exit 0（最终工作区实测） |
| C1 适配/代际缓存检查（真实 SDK 包，假宿主） | ✅ 14/14 | `tests/UI.IntegrationChecks` exit 0（最终工作区实测；无游戏宿主） |
| SelectionHighlight 纯逻辑/合同检查（无 SDK） | ✅ 42/42 | `tests/UI.SelectionHighlightChecks` exit 0（最终工作区实测；并行功能交付） |
| `UnitFilterBar` | ❌ 功能不可用 | 仅纯内核/presenter/cameo resolver/加载器 + C1 适配器；无组件/素材/绘制/选择接线，manifest 未登记 |
| `SelectionHighlight` | ⚠️ **已接线，部分验证** | 真实组件 `mars.ui.selection_highlight@1.0.0#1` 登记 NativeAOT/CoreCLR manifest；NativeAOT 真实静音客户端证据（探针与 PPM 结果均记录最终 pack `d85ab13a…`）：INI 严格读取/禁用/非法配置不生效、真实选中跟踪（含 deselect frame30 strength437 → clear frame31 selection-empty/gen9）、C5 回读、默认脉冲 27 次 apply 31→…→449→…→3、clear frame54/gen28、PPM 提亮（frame40 8,732 强变化像素、均值 +44.465、最大 +85；frame48–72 最大 +101、均值约 +56；选前/取消后对照帧字节一致）；CoreCLR 产品包可加载/读配置/clean unload（未跑完整脉冲）。限制：C5 仅加性亮度、参考日光 1000 归一化、无独立建筑动画目标（`ApplyToBuildingAnims=false` 保守排除整个建筑类别）、激活态抑制/飞机建筑/CoreCLR 完整脉冲未真实验证；详见 [ui-selection-highlight.md](../features/ui-selection-highlight.md) §7–§9，**非完整验收** |
| `BatchBoarding` | ❌ 功能不可用 | 仅纯分配/手势/会话/加载器 + C1 适配器；无手势/容量/预览/权威命令接线，manifest 未登记 |

## 2. 包与工具链

| 项 | 值 |
|---|---|
| SDK nupkg | `Oreo.Extensions.Sdk.0.1.0-preview.3.nupkg`，3,391,983 B，SHA-256 `a3c3ea20f9e8b67188b4f6c77b0632d27b4cea2b6a98f31f54e660263215cc71` |
| Generators nupkg | `Oreo.Extensions.Generators.0.1.0-preview.3.nupkg`，54,104 B，SHA-256 `64e546221c41267df8103e680073659a04c7a3fbcd5a96a7754ddc6bebb2d281` |
| 还原到全局缓存的 SDK 资产 | `Oreo.Extensions.Sdk.dll` 8,573,952 B SHA-256 `cb5d3900ed5f5f2e5f71bb7f9723d91eb7d1bb8c04523f726feb2c883811618d`；`Sdk.Raw.dll` 61,440 B `50a3196b59de08fdd2e05e88fff1ed93f836bccc9baf066cd070803d1abbe89f`；`Bindings.dll` 6,290,944 B `09701110c3c4d71d39abeaf06387bd52e0d250fe0bfbcdd96a0f1a775d42435a`；Generators analyzer 185,344 B `12d18443…` |
| 本机旧缓存处理 | 只把 `F:\DevCache\nuget\oreo.extensions.sdk\0.1.0-preview.3` 与 `...\oreo.extensions.generators\0.1.0-preview.3` 两个 10:06 旧包缓存目录移到 `I:\Temp\nuget-stale-oreo-preview3-20261226-173101`；未删其它包/未改 SDK 源 |
| 隔离干净缓存验证 | 基础阶段 `NUGET_PACKAGES=I:\Temp\mars-clean-nuget-1736`；最终工作区 `NUGET_PACKAGES=I:\Temp\mars-clean-nuget-final-1759`；restore 后均只有 `oreo.extensions.sdk/0.1.0-preview.3`、`oreo.extensions.generators/0.1.0-preview.3` |
| NativeAOT 工具链 | 使用 `F:\DevCache\nuget` 已有 `Microsoft.DotNet.ILCompiler` / `runtime.win-x64.Microsoft.DotNet.ILCompiler`；未验证空缓存/离线 NativeAOT publish |

## 3. 构建/检查结果（实际运行）

统一环境：`$env:TEMP='I:\Temp'; $env:TMP='I:\Temp'`；工作目录 `I:\Oreo.Extensions.Mars`；dotnet SDK 11.0.101。最终工作区 = 基础改动 + SelectionHighlight 组件/清单/测试均已写入后。

| 命令 | exit | 关键输出 |
|---|---:|---|
| `dotnet restore UI\Oreo.Extensions.Mars.UI.csproj --nologo -v minimal` | 0 | 已还原 UI 工程；资产指向 `Oreo.Extensions.Sdk/0.1.0-preview.3`、`Oreo.Extensions.Generators/0.1.0-preview.3`（基础阶段） |
| `dotnet build UI\Oreo.Extensions.Mars.UI.csproj -c Release --no-restore --nologo` | 0 | 最终工作区 0 警告 / 0 错误；`UI/bin/Release/net10.0/Oreo.Extensions.Mars.UI.dll` 93,184 B SHA-256 `0D744E5C13273B9B59EFDD92B4D52726D8A71322E6B57576525F2EA2E81C1BB0` |
| `dotnet run --project tests\UI.CoreChecks\UI.CoreChecks.csproj -c Release --nologo` | 0 | `mars ui core checks: 71 passed, 0 failed`（最终工作区） |
| `dotnet run --project tests\UI.IntegrationChecks\UI.IntegrationChecks.csproj -c Release --nologo` | 0 | `mars ui integration checks: 14 passed, 0 failed`（最终工作区） |
| `dotnet run --project tests\UI.SelectionHighlightChecks\UI.SelectionHighlightChecks.csproj -c Release --nologo` | 0 | `mars selection highlight checks: 42 passed, 0 failed`（最终工作区） |
| 最终工作区干净缓存：`NUGET_PACKAGES=I:\Temp\mars-clean-nuget-final-1759`，`dotnet restore tests\UI.IntegrationChecks\... --force` → `dotnet build ... -c Release --no-restore` → `dotnet run ... --no-build` | 0/0/0 | 仅本地源；新缓存只有 sdk/generators 两个 preview.3 包；build 0 警告 / 0 错误；`mars ui integration checks: 14 passed, 0 failed`；同时重建 UI.dll 保持 SHA-256 `0D744E5C…` |
| `dotnet build Pack.Mars.CoreClr\Pack.Mars.CoreClr.csproj -c Release --nologo` | 0 | 最终工作区 0 警告 / 0 错误；`OreoPack.Mars.CoreClr.dll` 19,968 B SHA-256 `86206257BA028A0BE07D7DEBF103991A79DBE59D8C37CE324BB45436F1E08330`；同目录复制 SDK/Raw/Bindings、Renders.UI 等依赖（`CopyLocalLockFileAssemblies=true`） |
| `dotnet publish Pack.Mars.NativeAot\Pack.Mars.NativeAot.csproj -c Release -r win-x64 --nologo` | 0 | 最终工作区 NativeAOT 发布成功（0 警告）；`publish/OreoPack.Mars.dll` 1,495,552 B SHA-256 `D85AB13AFC571F58E52EA3ACBB3578FF70571A91333BCDF88598EABCE27DB0D0` |

构建快照说明：基础阶段（SelectionHighlight 组件未落入前）UI 构建 74,240 B SHA-256 `C0AA319A…`、CoreCLR `4E4C99DC…`、NativeAOT 1,296,896 B `DF46648A…`；加入并行组件后的最终值如上表。功能任务确认其最终 probe/PPM 证据针对最终重建的 pack `d85ab13a…`（早期 `fa112550…` 是硬化 `ApplyToBuildingAnims` 开关前的旧构建，不作为最终证据）；完整证据在 `I:\vera\artifacts\round86\mars\feature-selection-highlight\` 与其说明书 §7。

## 4. C1 适配/缓存已验证契约

`UI/Config/MarsFeatureIniSource.cs`（`IMarsIniSource`）与 `UI/Config/MarsFeatureConfigCache.cs`：

- 逻辑节 `Mars.UI.*` → 物理节 `Oreo.Extensions.Mars.UI.*`；最终合并 rules 必须写物理节（`docs/ini/mars.example.ini` 已更新）。
- `Found` → `true` + 原值；`Empty` → `true` + `""`；`Missing` → `false` + `null`；其余状态 → `MarsConfigException`（不默认）。
- 非法逻辑节/空键/空参数在访问宿主前确定性拒绝。
- 缓存按 `OreoFeatureConfigEpoch.Generation` 复用；新场景/恢复/运行时生命周期/显式失效后重读；失败清空且不缓存；同代并发只加载一次。
- SelectionHighlight 真实组件已消费此适配器/缓存；功能任务报告 NativeAOT 静音真实客户端中默认生效、`Enabled=no` 不应用、`RiseMilliseconds=0` 记录一次 config-error 且不应用、取消选择后 clear 等行为，以及 C5 回读；证据在其说明书与 artifacts。

以上基础 14 项由 `tests/UI.IntegrationChecks/Program.cs` 在进程内假 `OreoHostApi` 上驱动真实 SDK 读取层验证；不是本基础任务的游戏内证据，也不证明其他两个未接线功能的运行时配置消费。

## 5. 改动文件（未提交，按所有者）

基础集成（`mars-integration-base-w1`）：

- 修改：`Directory.Build.props`（预览版本与注释）、`docs/ini/mars.example.ini`（物理节）、`tests/UI.CoreChecks/Program.cs`（模板检查改物理节）、`tests/UI.CoreChecks/UI.CoreChecks.csproj`（纯 Config 仅两文件）、`docs/sdk-capabilities.md`（能力/接线状态重写）、`README.md`（状态/构建/C1 说明）。
- 新增：`nuget.config`、`UI/Config/MarsFeatureIniSource.cs`、`UI/Config/MarsFeatureConfigCache.cs`、`tests/UI.IntegrationChecks/UI.IntegrationChecks.csproj`、`tests/UI.IntegrationChecks/Program.cs`、`docs/release/status.md`（本文件）。
- 未触碰：`I:\vera\Oreo`、`I:\vera\extensions\src\**`、`Renders/`、`UI/Core/**`、`UI/Features/**`、`UI/UiModule.cs`、`manifest*.json`、两个 Pack 工程、`bridge/`、其他功能说明书。

并行 SelectionHighlight（`mars-highlight-w1`，未由基础任务编辑）：

- 新增：`UI/Features/SelectionHighlightContract.cs`、`UI/Features/SelectionHighlightComponent.cs`、`tests/UI.SelectionHighlightChecks/**`。
- 修改：`UI/UiModule.cs`（组件元数据）、`manifest.nativeaot.json` / `manifest.coreclr.json`（登记 `mars.ui.selection_highlight` `1.0.0` schema `1`）、`Pack.Mars.CoreClr/Pack.Mars.CoreClr.csproj`（`CopyLocalLockFileAssemblies=true`）、`docs/features/ui-selection-highlight.md`（重写为已接线/部分验证+限制+证据）、`docs/features/README.md`（状态行/说明）。
- 证据/工具：`I:\vera\artifacts\round86\mars\feature-selection-highlight\`（运行结果、markers、PPM/像素对比、脚本等，artifacts 不入库）。

## 6. 仍未验证 / 风险

- 基础任务未启动游戏客户端；C1 适配器只经假宿主验证，真实客户端真实场景切换/恢复时序未测试；不提供规则热重载。
- SelectionHighlight 真实证据仅覆盖功能说明书列出的 NativeAOT 场景与 CoreCLR 加载/配置；受 C5 能力限制（仅加性亮度、参考日光 1000 归一化、无独立 building-anim 目标，`ApplyToBuildingAnims=false` 保守排除整个建筑类别），激活态 cloaking/护盾/铁幕抑制、飞机/建筑类别、CoreCLR 完整脉冲等未真实验证，非完整验收。
- `UnitFilterBar`/`BatchBoarding` 无运行时组件；C3 本地选择变更、C4 UiImage 素材绘制、C6 手势、C7 真实载具/乘客关系、C8 权威命令复制均未被 Mars 消费，SDK 原语存在不等于玩法可用。
- NativeAOT publish 依赖机器预填充缓存；未测试完全离线/空缓存 NativeAOT；CoreCLR 真实加载依赖 `bridge/oreo_coreclr_bridge.dll` 与匹配清单，桥接二进制不入库。
- 预览.3 为同版本号重新打包：若任何工具使用旧缓存中的 `0.1.0-preview.3`，会出现缺少 C1–C8 新类型的编译错误；清理对应缓存或使用新 `NUGET_PACKAGES`。
- 本文件的时间/哈希是本次最终工作区构建快照；后续改动或重建后以新证据为准。


## 7. 2026-12-26 20:22 更新：UnitFilterBar / BatchBoarding 接线与真实验证

- **组件登记**：`UI/Features/UnitFilterBarComponent.cs`（`mars.ui.unit_filter_bar@1.0.0#1`）、`UI/Features/BatchBoardingComponent.cs`（`mars.ui.batch_boarding@1.0.0#1`）已加入 `UI` 程序集，两个 manifest 均登记三项。`docs/ini/mars.example.ini` 使用物理节 `[Oreo.Extensions.Mars.UI.*]`。
- **构建**：`UI` Release 构建 0 警告 0 错误；`Pack.Mars.CoreClr` 构建 0 警告 0 错误（20,992 B）；`Pack.Mars.NativeAot` publish 成功（最终带连续回读版本的最终 pack 2,077,696 B，SHA-256 `56782202…`；中间态曾为 2,043,904 B / 2,040,832 B，不用于最终证据）。
- **检查**：`tests/UI.CoreChecks` **73 passed, 0 failed**（新增 `NineSliceGeometry`2 组）；`tests/UI.IntegrationChecks` **14/14**；`tests/UI.SelectionHighlightChecks` **42/42**。
- **真实静音客户端（NativeAOT，debug exe `I:\vera\Oreo\target\owned-worktrees\f377168b919a7d89\debug\vera20k.exe`，SHA `ed78e3d8…`；`artifacts/probes/unitbar-frame-20261226-200317`）**：UnitFilterBar 真实注册/配置/选区读取；选中 `0x167` 产生 `groups=1 keys=AMCV` 与 `images=AMCV=mcvicon.shp`；宿主解析 `uiext.pcx`（24x24）与 `mcvicon.shp`（60x48）；PPM 左下角选中前后 **2,737 像素变化**（cameo+黄框+自绘九宫格），取消后逐字节恢复；`runs/instances` 2→4 runs、11→25→19 instances。未做真实鼠标点击格/多分组/CoreCLR 完整交互。
- **真实静音客户端（NativeAOT，`artifacts/probes/board-readback2-20261226-201831` 等）**：BatchBoarding 真实 C6 手势观察/`TryCapture` Ok/`stock gesture cancelled`/capture moves consumed；共享覆盖层预览 `200,180,28,16→200,180,40,25`；释放 `commit-intent frozen=358,359,364,365`；C7 `candidate id=359 kind=ground free=1 capacity=1 count=0`；Planner `assignments=1`（364→359）；C8 `SubmitEnterTarget accepted=true sequence=1` → `outcome kind=Executed executed=true commandFrame=47`。**边界：命令 Executed≠实际已登车，`enter-readback` 连续 120 帧仍 `actorInside=false cargoCount=0 roster=0` 并 timeout；候选/屏幕范围暂用释放时本地选中快照而非几何矩形；非仅“进入载具意图”触发；未验证联机双端/多车/存档/回放。** 详见 `docs/features/ui-batch-boarding.md` §7。
- **CoreCLR 真实加载**：`tools/run-muted-probe.ps1 -Backend coreclr` 以 `oreo_coreclr_bridge.dll` 启动真实静音客户端，日志 `OreoPack.Mars.CoreClr 0.1.0 (abi 1.0, backend 2, components mars.ui.batch_boarding…, mars.ui.selection_highlight…, mars.ui.unit_filter_bar…)`，三项组件注册/配置/active 与 clean shutdown（exit 0）；未驱动选中/手势完整交互。
- **证据产物**：`artifacts/probes/` 已归档 markers/ra2/console/PPM/result JSON；`tools/run-muted-probe.ps1` 与 `tools/generate_ui_assets.py` 入库，供复现。NativeAOT 工具链仍依赖本机 `F:\DevCache\nuget` 缓存；本地预览包仅来自 `I:\vera\artifacts\round86\mars\loop0\packages`，未公开发布。


## 8. 2026-12-26 20:45 诊断更新（不改变“部分验证”口径）

- **Executed 后未登车的排查**：
  - `board-long`（800 帧，回读仍 120 帧上限）exit 0 但 `enter-readback-timeout frame=168`，无 actorInside/cargoCount 变化；
  - `board-progress`（600 帧，手势起帧 80，带回读进度）：`enter-readback frame=98 mission=Enter actorXYZ=5504,5248 actorCell=21,20 carrierCell=23,20` → frame100 `mission=Guard` → frame102 `mission=Move` → frame104 `mission=Guard`；始终 `actorInside=false cargoCount=0 roster=0`。说明任务被快速改写，非走路未到。
  - `board-clear`（frame47 清空选中避免合成短点击覆盖）仍 frame48 `mission=Enter`→frame50 `mission=Guard`，cargoCount 0，actor 不动。排除纯粹是合成 Move 点击覆盖的解释。
  - 引擎源码核对：`Executed` 是 `apply_player_command_record` 把 `Command::MegaMission{Enter, destination:Entity(target)}` 应用成功；`sim/mission/enter.rs::mission_enter` 对 `CanDock` 只有回复 `Roger` 才真正进入；否则 `enter_idle_mode`。`sim/radio/receive.rs::unit_docking` 在移动/NavCom/无 room 时 `Negatory`，`transport_has_room` 用 `PassengerCargo` 的 size/transport size_limit/BySize 等，不只是 capacity-count。Mars C7 目前读到 capacity=1 count=0，但未证 `transport_has_room(364→359)=true`（需要逐对准入诊断/引擎日志）。
- **宿主风险（合成 -SPAWN 路径）**：扩回读窗口到 900 帧后两次长跑 exit 101，panic `src/sim/entity_store.rs:1369` “read of the objects of a presentation copy of the world: read the presentation frame's records instead”，backtrace 在 `app/input/dispatch/selection.rs:178`（synthetic gesture driver 的选择分发）；非 Mars 回读函数栈、但同一 run 里 pinned real client 失败。已把回读轮询上限保持/恢复 120 帧（`UI/Features/BatchBoardingComponent.cs`），不影响当前“部分验证”证据；建议 SDK/引擎评审看该 panic 是否只存在于合成探针、正常真实鼠标是否不受影响。
- **下一步（需引擎/SDK 评审配合或继续 Mars 排查）**：获得逐对 `CanDock`/`transport_has_room` 只读诊断或 `EnterTarget` 真实单位的 room/条件证据；否则无法从 Mars 端仅凭 capacity/count 区分 `Negatory`，不能把“已下单”提升为“已登车”。批量上车精确屏幕范围仍缺相机/投影/矩形只读查询（见 §7.1 前文）。UnitFilterBar 多分组/真实鼠标点击/CoreCLR 交互、BatchBoarding 多车/双端/回放与 SelectionHighlight 激活态抑制等真实验证仍待补。


## 9. 2026-12-27 00:00 更新：BatchBoarding 实际登车已观测；引擎侧 lent 守卫修复

- **结论更新**：此前“Executed 后 120 帧未登车”的根因已查明为**探针夹具坐标越界**，不是引擎缺陷或 Mars 命令错误。旧夹具把编队放在 `(21..26,20)`，落在该地图 Size-diamond（`Size=0,0,74,82`：`x+y>74 && |x−y|<74 && x+y<=238`）之外 → `native_cell_identity` 返回 `Dummy`、`inPlayfield=false` → `Can_Enter_Cell=7` → `foot_find_path target_answer=7 outcome=Err(Native)` → `finish_find_path_failure` → `mission_queue_exact(Guard, commence=0)` → Guard 覆盖 Enter。`CanDock` 当时返回 `Roger`、`room=true`、同 zone、静止，未出错。
- **实际登车证据**：把夹具移到合法坐标（MTNK 48,48；FV 53,48；HTK 54,48；SHAD 55,48；BFRT 56,48；APOC 49,50；E1 50,48；E1 51,48；E2 50,50；Neutral E1 57,48；全部 `inPlayfield=true`），NativeAOT 真实静音客户端 `artifacts/probes/run-board-boarded-final2-20261226-235941`（`board-boarded-final2-*`，最终引擎 exe `e8987068…`，引擎提交 `5208198`；Mars pack 仍 `8d8be2a3…`）exit 0/clean/unloaded/0 panic：`capture frame=36` → `commit-intent frame=45 rect=200,180,40,25 frozen=358,359,364,365` → `resolve frame=47` → `candidate id=359 free=1 capacity=1 count=0` → `plan assignments=1` → `submit actor=364 carrier=359 sequence=1 accepted=true` → `outcome frame=48 Executed` → **`enter-readback frame=123 actorInside=true insideTransportId=359 cargoCount=1 capacity=1 roster=1 rosterIds=364 mission=Enter actorCell=53,48 carrierCell=53,48 actorXYZ=13632,12480,416`**。即 E1(364) 从 (50,48) 走到 FV(359) 格 (53,48) 并进入货舱；单机单人、一个 capacity-1 FV 座位。前序 `board-validcoords3-20261226-231606`（临时诊断 exe `d1ddb7c3…`）同样在 frame 124 观测 `actorInside=true`。
- **引擎侧（Oreo `feature-sharpext` 提交 `5208198`，已推送 `origin/feature-sharpext`；仅 `src/app/local_gesture.rs`，17 行；工作树干净；按合约未推 main）**：
  1. `probe_input` 在 `SimHost::is_lent()`（模拟线程借出 live runtime）期间直接返回且保留 STEP；真实窗口事件由 `held_window_events` 暂存重放，合成驱动原缺此守卫，在 lent 期间 `runtime()` 拿到 detached presentation copy（entity store 为空）→ `entity_store.rs:1369 check_attached` debug panic（之前长跑 exit 101）。加守卫后同一 `board-lentguard`（start=251、800 帧、ClearFrame=400）exit 0/clean/0 panic。
  2. 新增 `VERA20K_GESTURE_PROBE_LONG_ONLY=1`（仅 `-SPAWN` 且设置 `GESTURE_PROBE_START_FRAME` 生效）跳过 C6 尾随短点击 step 6..8，供长按探针使用；`synthetic short-passthrough` 默认行为不变。Mars `tools/run-muted-probe.ps1` 增加 `-GestureLongOnly` 转发该变量。此前有效坐标 run（无该开关）中 Mars 恢复选中后尾随短点击被原版当成 Move，把单位/载具拖走（frame 66 后 mission=Move）——长按-only 消除测试污染。
  3. 临时 `MARS-DIAG` 日志、`#[track_caller]` 诊断改动均已回滚，不在提交中。
- **Mars 侧**：`tools/run-muted-probe.ps1 -GestureLongOnly`；说明书 `docs/features/ui-batch-boarding.md` §7.2 与 README/索引/本状态同步。
- **仍未验证/限制（不因登车而消失）**：屏幕拖框仍是当前选中快照的降级方案（无相机/投影 API）；触发不是“进入载具意图”专用信号；多载具容量竞争/BalancedRoundRobin 对比 FillFirst/真实 `CanEnter=false` 跳过/拒绝回执/OwnCarriersOnly/建筑/空军/海军载具/E2 等多类型/联机双端/replay/save/右键取消/失焦/可见窗口真实鼠标和 CoreCLR 交互未验；`-GestureLongOnly` 只是测试探针。CoreCLR 仍未做手势/命令。UnitFilterBar 多分组/真实鼠标点击格与 SelectionHighlight 激活态等旧有限项仍保留。

## 10. 2026-12-27 01:10 更新：真实零售 `uiext.pcx`（472×448）九宫格逐像素验证与本地导入工具

- **用户提供的真实素材**：`F:\ra2素材\uiext.pcx`，48,045 B，SHA-256 `4de0a93c6073f2f9c532605adcd246955ceb6ee05fabca06f01e4ce62befcfa0`；472×448、8bpp、**3 平面直接 RGB** RLE PCX（非调色板），精确 `(255,0,255)` 洋红透明。**用户自有的零售第三方素材，不提交进 GPL 仓库、不随包分发**；`.gitignore` 忽略 `assets/ui/uiext.pcx`。Mars 自绘的 GPL 占位边框改名 `assets/ui/mars_frame.pcx`（24×24，`tools/generate_ui_assets.py`），并新增 `FallbackFrameAsset` 键（默认 `mars_frame.pcx`，空串=不回退）；`FrameAsset` 仍默认 `uiext.pcx`。
- **代码（Mars 工作树，尚未提交）**：`UI/Core/NineSliceGeometry.cs` 改为参考 `PanelFrame` 的 1:1 切法——四角 8×8 原尺寸；源边条不短于目标时中点裁剪（`offset=(源-目标)/2`），短于目标时从源起点平铺、末块按剩余长度裁剪；中心不画；`MaxTilesPerEdge=32`，超过上限该边退回整条拉伸（仅极端小图）；边宽仍受素材/目标半边夹紧，`BorderWidth` 0..64 默认 8 且 0 禁用。`UI/Features/UnitFilterBarComponent.cs` 在预览层之前预分配 `4+4*32=132` 个不可交互 Image 帧节点池（总节点 202），按几何输出顺序绑定 `Image/SourceRect/Rect/Visible`；`FrameAsset` 优先，未就绪（Missing/Failed/Unsupported/Invalid/Limit）时用 `FallbackFrameAsset`，Pending 等待解析；两者都不就绪时无边框不崩；先可见命名候选促宿主解析。`UI/Core/UnitFilterBarCore.cs` 与 `UI/Config/UiSettingsLoader.cs` 新增并严格校验 `FallbackFrameAsset`；`docs/ini/mars.example.ini` 同步。
- **本地导入/清理工具 `tools/import_real_uiext.py`**（Python 标准库）：解码 3-plane 直接 RGB PCX，只在四角 `slice×slice`（默认 8）内按参考 `FixCornerFringe` 口径处理洋红过渡像素（`r>>3>=10 && b>>3>=10 && g>>2<=8` 且非精确洋红）：5×5 邻域最近的非黑非过渡前景色（dy、dx 升序，严格更小距离才替换），按 `g/邻点g`（≤63）缩放或黑；重新 RLE 编码写回被忽略的 `assets/ui/uiext.pcx`，原件不改、输出回读自检。原件命中 17 个过渡像素（15 个近洋红 + 2 个较暗洋红过渡）；清理后 48,033 B，SHA-256 `ecee7cd6…`。**不是**引擎 C4 的通用行为，Oreo 仍只做精确洋红键控。
- **实测（NativeAOT 真实静音 debug 客户端，exe `e8987068…`；Mars pack `0572799dae3dee27fc6516bc88ab25f59699721c410bd965bfea68f27313758a`，2,082,304 B；2560×1440；`-Frames 130 -SelIds '166,16c,16d,167' -SelectFrame 20 -ClearFrame 100 -CaptureFrames '20,32,110'`）**：
  - 清理后真实素材 `artifacts/probes/run-unitbar-realclean-20261227-010622`：exit 0 / clean / ext unloaded / 3 PPM；`Art=uiext.pcx: local asset drawn at 472x448`；选中后 `groups frame=21 count=3 keys=FV|E1|MTNK`、`images FV=fvicon.shp|E1=giicon.shp|MTNK=gtnkicon.shp`，三张 cameo 均 `local asset drawn at 60x48`；`ui overlay applied ... nodes=202 ... instances=37`（选中）/19（空态）。像素（frame32 `capture/ui_capture_t32_f32.ppm` 面板 x0..199,y1276..1439）：四角 TL/TR/BL/BR 各 53/57/55/58 个非透明像素与清理后源素材**逐像素一致（mismatch 0）**；四边中段 Top/Bottom/Left/Right 各 920/920/740/888 像素**逐像素一致（mismatch 0）**；面板内近洋红像素 **0**、精确洋红 **0**；frame20→32 面板内仅 8,437 像素变化（cameo 格/空格），边框条带 **0** 变化。frame20 vs 110 整屏差异来自屏中央其它动画，面板区 frame20 vs110 逐字节一致；**不跨 run 比较整屏**。
  - 缺省回退 `artifacts/probes/run-unitbar-fallback-20261227-010703`（`-AssetDir artifacts/probes/no-real-uiext-assets` 不放 `uiext.pcx`）：日志先 `Art=uiext.pcx: local asset missing ... the node shows none`（宿主对 Missing 记录一次）随后 `Art=mars_frame.pcx: local asset drawn at 24x24`；exit 0 / clean / unloaded / 3 PPM；空态 instances 12 → 选中 37 / 117（8×8 平铺多块，nodes=202）。回退面板四角与平铺块（上边 23 块、左 18 整块+末块 4 高）与 24×24 `mars_frame.pcx` 逐像素一致、无洋红残留、中心不画。仅实测 Missing 分支；解码失败/不支持格式分支逻辑同走 `!Found`，未实测。
  - 旧几何对照：`run-unitbar-realuiext2-20261227-004727`（原始未清理素材、仅新切法）四角+四边已全部 1:1 逐像素一致，仅剩 11 个近洋红点；更早 `run-unitbar-realuiext-20261227-002052`（旧整条拉伸）边条为压缩采样，已被修正。
- **测试**：`tests/UI.CoreChecks` **74 passed, 0 failed**（新增真实 472×448 中点裁剪 1:1 与平铺上限检查；原九宫格检查改为 24×24 平铺 23/19 块语义）；`FallbackFrameAsset` 的 INI 映射/校验/显式空值检查已加入。`tools/run-muted-probe.ps1` 新增 `-AssetDir`（默认 `assets/ui`），结果 JSON 记录 `assetDir`。
- **文档**：`docs/features/ui-unit-filter-bar.md` §2.1、§6、新增 §10（来源/许可、格式、切法、清理工具、逐像素实测、回退实测）；README（模块表格、素材许可、状态、74 项）、`docs/features/README.md` 索引、本节。已提交并推送：Mars `82aaa4b`（`origin/main`，父 `d8bde3a`；15 文件，+578/−64；`uiext.pcx` 以 `mars_frame.pcx` 重命名、真实零售文件不入库、工作树干净）。
- **仍未验证/限制**：多分组真实鼠标点击格与 C3 Remove 后续集、隐藏标记过滤真实客户端像素、CoreCLR 交互/像素、`FrameAsset` 解码失败/不支持格式回退、超过 32 块平铺上限的退路（仅纯内核测试）、非 8px 边宽下真实素材的角/边语义（几何支持任意 BorderWidth，但真实素材视觉效果只在 8px 验证）、其它视觉分辨率/缩放、联机/回放。

## 11. 2026-12-27 02:40 更新：可见窗口人工验收反馈修复——单位栏上移、BatchBoarding 圆形范围预览、真实鼠标 C3 证据

- **用户反馈与定性**：
  1. **NativeAOT/CoreCLR 不需要分别实现/处理**：两者是同一份 C# 组件代码的两个运行时；此前“CoreCLR 仅加载/读配置、未驱动完整脉冲”只是未单独再测，不是功能缺口。按用户指示以 NativeAOT 为主，CoreCLR 不再单独驱动交互；本次已重建 `Pack.Mars.CoreClr` 使 UI DLL 与源码一致。
  2. **单位栏压住底边栏（真实缺陷，已修）**：Oreo C4 `UiScreenInfo` 给的是整窗 1920×1080 像素，并未扣底部命令栏；默认 `[VERA] InGameUiScale` 在 InGameUiScale 档位 1=167% 时命令栏条带 `BOTTOM_STRIP_HEIGHT_PX 32 * 167/100 ≈ 53px`（Oreo `src/ui/sidebar/frame.rs`），而旧默认 `BottomMargin=0` 让 200×164 面板贴到 y=1276..1440（2560×1440）底边，压住底栏。**已改** `UnitFilterBarCore.BottomMargin` 默认 **56**，`docs/ini/mars.example.ini` 同步 `BottomMargin=56`；1920×1080 下面板底边落在 y=1024（底栏从 y≈1027 起，留 3px 间隙；2560×1440 时底边 1384 vs 底栏≈1387）。布局公式与配置范围（0..4096，0 仍允许但会压底栏，文档注明）不变。测试更新为默认布局 y 上移 56。
  3. **“批量上车是不是没实现，长按不能有个圆形拖拽区域”**：查用户 01:42–01:44 可见窗口日志（`run-visible-acceptance-20261227-014222`, 1920×1080, NativeAOT）：长按→`phase frame=523 advance phase=Dragging preview=975,242,8,14 frozen=364,365`、`capture status=Ok captured=true`、`commit-intent frame=602 rect=975,242,184,192 frozen=364,365`、`resolve rangeIds=365,364`、`plan carriers=0 assignments=0`。**手势本身实现且触发（拖动预览、捕获都发生），只是当时用户只选中了两名 E1 步兵（364、365），没有选中 FV 运输车；且旧预览是矩形**。原实现“候选载具 = 释放时原版选中快照”，不会按拖框几何去找未被选中的 FV，所以 `carriers=0`，没有提交。**这是既有“候选载具集合来自选中快照”的限制（公开 SDK 无客户端相机原点/世界→屏幕投影/屏幕范围查询），不是命令通道或手势不工作**。
  - **按用户要求改为圆形（已实现）**：长按落点为圆心（“目标点”），拖动时**指针到圆心的欧氏距离为半径**画圆，不再是矩形。
    - 新增 `UI/Core/UiPixelCircle.cs`：`UiPixelCircle(CenterX,CenterY,Radius)`、`Bounds=(cx-r,cy-r,2r+1,2r+1)`、`Contains(x,y): dx²+dy²<=r²`（边界含）、`FromDrag`: `r=floor(sqrt(dx²+dy²))`（与 `ExceedsDeadzone dx²+dy²>deadzone²` 等价）。
    - `BatchBoardingGesture`: `PreviewRect→PreviewCircle`、`DragRect→DragCircle`；计时/相位/提交判定、短按 Vanilla、右键取消、回死区退 Ready 不变。`BatchBoardingSession`: `BoardingCommitIntent.ScreenRect→ScreenCircle`、`BoardingSessionUpdate.PreviewRect→PreviewCircle`，释放时把最终圆写入意图。`BatchBoardingComponent`: 日志 `kind=preview circle=cx,cy,r` / `commit-intent circle=...` / `resolve ... circle=...`。
    - `UnitFilterBarComponent` 预览层由 1 个矩形填充 + 4 条边节点（5 节点）改为 **2 个 Image**：`mars.overlay.preview.fill`（圆盘 `mars_circle_fill.png`）+ `mars.overlay.preview.ring`（圆环 `mars_circle_ring.png`）；按圆外接正方形 `Rect` + `Tint`（`PreviewFillColor`/`PreviewBorderColor`）。两个 256×256 RGBA 抗锯齿 alpha mask 由 `tools/generate_ui_assets.py` 生成，Mars 自有 GPL 素材，非零售。节点数 202→199（少了 3 个旧边框/填充节点；帧节点池 132 未动）。**注意圆形几何/预览/意图已实现并能按圆提交，但“哪些载具在圆里”的候选仍是释放时选中快照——要接上几何查询需引擎补相机/投影/屏幕范围只读 API，本轮未伪造。**
- **验证（NativeAOT 为主）**：
  - `tests/UI.CoreChecks` **75 passed, 0 failed**（新增 `UiPixelCircle` 圆心/半径/包含/外接正方/反向，以及圆形手势/会话断言；`BottomMargin=56` 默认布局断言；真实 `uiext.pcx` 中点裁剪检查保留）。`UI.IntegrationChecks` 14/14（上次运行）、SelectionHighlightChecks 42/42（上次运行）。
  - NativeAOT pack `086ad994e301ed68f01ca84c41251f06be0235db571e23e5a0b01f68a7d204bb`（2,082,304 B，2026-12-27 02:41 publish）；CoreCLR pack 重建（共享同源 UI DLL）。debug exe `e8987068…`。
  - **静音探针圆形逐像素验证** `artifacts/probes/run-circle-probe-20261227-024139`（2560×1440 隐藏窗口，NativeAOT，合成长按手势 `-GestureProbeStartFrame 30 -GestureLongOnly`）：exit 0/clean/unloaded/0 panic/3 PPM。日志 `phase frame=35 Dragging preview=200,180,13` → `capture Ok captured=true` → `preview frame=36 circle=200,180,32` → `frame=43 circle=200,180,47` → `commit-intent frame=45 circle=200,180,47 frozen=358,359,364,365` → `resolve frame=47 rangeIds=359,365,364,358` → `plan carriers=1 assignments=1`；节点 199，预览中 instances=39（圆盘+环两个节点）/释放后 37。逐像素（t36 r=32 / t44 r=47 vs t46 无预览）：r=32 圆内 3,209 像素全变化，圆外（>r+1）820 像素 0 变化；r=47 圆内 6,921 全变化，外 1,816 像素 0 变化；穿过圆心水平行 r=32 dy=0 恰 65px（±32），dy=16 57px（±28，理论 27.7）；r=47 dy=0 95px（±47），dy=23 83px（±41，理论 41.0）。“圆盘+圆环”都存在：r=47 行剖面 dx=45,46 为 `(225,228,233)`（白环 tint192）、中心及 dx=47 为 `(30,84,137)`（蓝填充半透明叠底）、dx=48 起底图；外接正方形四角无变化 → 是圆形不是矩形。
  - **可见窗口 1920×1080（非静音，真实 OS 鼠标）**：
    - `run-visible-acceptance-20261227-013804`：用户点击两次单位栏格 → `kind=click slot=1 group=BFRT handles=3 status=Accepted`（选中 4 混合组 → 仅 BFRT 1 个）、`kind=click slot=2 group=HTK handles=3 status=Accepted`；SelectionHighlight `apply` 556 次；用户 Abort Mission 后 clean exit。
    - `run-visible-acceptance-20261227-014222`：用户长按拖动 → `phase frame=523 Dragging preview=975,242,8,14 frozen=364,365`（当时仅 E1×2 被选中）、`commit-intent frame=602 rect=975,242,184,192 frozen=364,365` → `resolve rangeIds=365,364` → `plan carriers=0 assignments=0 unassigned=364,365`（FV 未被选中 → 没有候选）；`kind=click slot=2 group=MTNK handles=5 Accepted`；Abort→clean exit。**这是“选中快照候选”降级 + 当时旧矩形预览的直接证据。**
    - 新窗口 `run-visible-circle-20261227-024249`（1920×1080，PID 65192，pack `086ad994…`，新圆形预览 + BottomMargin=56 + 新素材）：已启动并正在运行，等用户手动复验。README `ACCEPTANCE-README.txt` 有单位布置：FV(53,48) 容量1、E1×2(52,48/52,49) 紧邻 FV；**复验批量上车时必须先用普通框选把 E1×2 与 FV 一起选中再长按拖圆**，否则 carriers=0（按当前降级）。`run-visible-acceptance-20261227-014222` 的 fixture 里 E1(52,48)/(52,49) + FV(53,48) 可被同一框选覆盖。
- **文档同步**：`docs/features/ui-unit-filter-bar.md` 默认 BottomMargin=56 与真实鼠标 C3 实测；`docs/features/ui-batch-boarding.md` §1/§2/§3/§7 改为圆形、新增 §7.3（圆形改动/静音逐像素/可见窗口/ CoreCLR 口径）；README 模块表/状态行/75 检查；`docs/features/README.md` 索引；`docs/ini/mars.example.ini` `BottomMargin=56`；`tools/generate_ui_assets.py` 新增两个圆纹理；本节。评审 `I:
era\specs\oreo-csharp-stage-review-2026-12-19.md` 同步 §28.17。已提交并推送：Mars `8b9cdf8`（`origin/main`，父 `db4d5fb`；17 文件，+269/−148；真实零售 `uiext.pcx` 不入库，工作树干净）。
- **仍未验证/限制**：载具候选仍取释放时选中快照而非圆几何扫描（SDK 缺口，最大限制）；非“进入载具意图”触发；多车容量竞争/多类型/联机/回放/CoreCLR 交互未验；圆形预览只在静音 2560×1440 做了逐像素、新可见窗口 1920×1080 待用户复验；`UnitFilterBar` 多分组隐藏标记过滤像素未验。


## 12. 2026-12-27 05:05：C9 `LocalScreenPick` 闭环——圆形范围按真实屏幕坐标命中未选中的载具并完成实际登车（Oreo 引擎 + 扩展 SDK + Mars，均由用户授权）

- **用户授权**：用户说“如果要改 sdk 和引擎你也能去改，反正把这套功能做闭环，我先去睡觉了”。因此本轮突破上一轮“SDK 无相机/投影”限制，跨 Oreo 引擎、vera 仓（扩展 SDK，Oreo.Extensions.Sharp）与 Mars 三处实现通用只读 C9 `LocalScreenPick`，并把 Mars BatchBoarding 的候选载具从“选中快照”改为“按释放圆几何筛选真实屏幕投影候选”，保持 C7 容量/类别/CanEnterTransport、确定性 Planner、C8 EnterTarget 与回读不变。**不是仅文档改口径：有新 ABI、新引擎回调与发布泵、新 SDK、Mars 新筛选路径和真机端到端证据。**
- **ABI / SDK（vera 仓，`I:\vera`，与 Oreo.Extensions.Sharp 同仓）**：
  - `specs/abi/native-abi.v1.json` append：`OreoHostApi.LocalScreenPick@248`（248→256B，capability bit 6 `LocalScreenPickV1=64UL`/`HostCapabilityLocalScreenPickV1`）；新 wire 结构 `OreoLocalScreenPickInfo` 24B（Revision/Epoch/Count/Flags）与 `OreoLocalScreenPickEntry` 24B（Subject/ScreenX/ScreenY/Flags/Reserved）；新常量族 `OreoLocalScreenPick`（SchemaVersion=1, InfoActive=1, InfoTruncated=2, EntryOwned=1, MaxEntries=2048）；`tools/abi_gen/abi_gen.py` alias 映射；`ext-native/src/lib.rs` 默认槽 None、size 断言 256；`ext-coreclr-bridge/src/abi_layout_generated.rs`、`Oreo/src/sim/abi_layout_generated.rs` 重新生成。`python tools/abi_gen/abi_gen.py --check` 通过（54 structs、234 ids，append-only lock）。
  - SDK 新文件 `extensions/src/Oreo.Extensions.Sdk/LocalScreenPick.cs`：`ExtensionContext.LocalScreenPick`（`IsAvailable`、`LastStatus`、`TryGetSnapshot(out LocalScreenPickSnapshot)`）；`LocalScreenPickEntry(Subject, ScreenX, ScreenY, Flags)` 含 `Owned`（flag bit 0）；`LocalScreenPickSnapshot`（Revision/Epoch/Flags/Entries/Count/Active/IsTruncated）。guard：非空 host、`StructSize>=256`、ABI major 1、capability bit 6 `OreoHostCapabilities.LocalScreenPickV1`、非空 `LocalScreenPick`；旧 248 host 不读 ≥248；`TryGetSnapshot` 做 sizing→copy 并在快照变化/不一致时重试最多 3 次；inactive 是成功空快照；宿主错误带类型 LastStatus（Unsupported/Refused/InvalidArgument/Limit/Internal）。**SDK 自检**：新增 `extensions/tests/LocalScreenPickTests/`（34 passed, 0 failed）；旧测试尺寸断言更新 256 后 `PlayerCommandTests` 105/105、`LocalGestureTests` 237/237、`LocalPresentationTests` 123/123、`LocalSelectionTests` 67/67、`FeatureConfigEpochTests` 53/53（ext-native lib 7/7 亦过）。
  - **本地 nupkg 重打并刷新缓存**：`I:\vera\artifacts\round86\mars\loop0\packages\Oreo.Extensions.Sdk.0.1.0-preview.3.nupkg` 3,394,254 B，SHA-256 `6eb3cab288902021ae46359d916d0810ad5a31817a57f9156558477bc1de560f`；Generators 54,106 B，`ad4c00d8ee6ef7c4fb3f46ab86a022b427d7c8448728df4bcd4fec4f578e2b54`。旧 `F:\DevCache\nuget\oreo.extensions.sdk`/`.generators` 已移到 `I:\Temp\mars-nuget-backup-c9` / `c9b`（仅本地缓存变更，不是库文件）。Mars 重新 restore 后使用新 SDK。
- **引擎 Oreo（`I:\vera\Oreo` branch `feature-sharpext`）**：
  - 新 `src/util/ext_local_screen_pick.rs`：`ScreenPickEntry{subject,screen_x,screen_y,flags}`、`ScreenPickView{active,source_epoch,entries,truncated}`、`PublishedScreenPick{revision,epoch,flags,entries}`；`LocalScreenPickMailbox` 有界（登记 token、publish、snapshot、teardown），revision 只在 active/truncated/entries 变化时 bump，scope/world 替换 bump epoch；3 个 Rust 单测已写（`cargo check --lib` 过，单独 test 过滤尝试因全库测试构建过久被终止，未取得该 3 项运行结果——诚实标注）。`src/util/mod.rs` 导出。
  - 新 `src/app/local_screen_pick.rs`：`sync(state)` 每帧在 `App::render_frame` 中 `ext_ui::render_frame` 之后、`local_selection::sync` 之后运行；`has_loaded_runtime` 快速跳过；scope 用 `ext_ui::overlay_active`，inactive 发布空表；lent tick（`home_runtime` None）保持上一快照；active 但世界 home 时：`order = tactical_band_preflight_entity_encounter_order(...)`（与框选 preflight 同源 encounter/draw order、相同可选中资格/visible/owner）；对每个有 `sim_runtime.frame().object(id)` 的对象取 `unit_motion.painted_anchor(id)`，否则 `record.pose.screen - record.pose.visual_lift`；`px = round((x - round(camera_x)) * zoom)`、py 同；`ENTRY_OWNED = sim.control_projection().can_order(entity.owner())`；`gather_entries` 截断到 MAX_ENTRIES=2048，设 `truncated`；发布 `ScreenPickView{active:true,source_epoch,entries,truncated}`。`teardown()` 清空；挂接 `app::state::reset_scenario_exit_runtime` 与 `app::in_game` 清理处。`src/app/mod.rs` 注册模块。**只读**，不写模拟/哈希/存档/联机。
  - `src/sim/ext_native.rs`：`host_local_screen_pick(ctx,out_info,out_entries,out_capacity)`——null out_info=-1；未知/零 token=-4；sizing（entries null/容量 0）填 info 并返回 count；满 buffer 拷贝 `min(count,capacity)` 条并设 info.Count=拷贝数；`HOST_CAPABILITY_LOCAL_SCREEN_PICK_V1=64` 并加入 `new_runtime_host_api` capabilities 与 `local_screen_pick: Some(host_local_screen_pick)`；`NativeState::drop`、加载成功、initialize 失败路径对 `ext_local_screen_pick::mailbox()` 注册/注销 token。`src/util/mod.rs`。
  - `src/app/local_gesture.rs`：仅在 `-SPAWN` 且设置 `VERA20K_GESTURE_PROBE_START_FRAME` 的合成探针驱动上新增 `VERA20K_GESTURE_PROBE_ORIGIN_X/Y`（默认 200,180 不变），把固定相对拖动路径整体平移（move origin → left down origin → +12,+6 → +28,+16 → +40,+25 → up），用于把探针落点放到 2560×1440 中单位实际投影附近；非生产输入、不改变普通启动行为。`tools/run-muted-probe.ps1` 新增 `-GestureOriginX/-GestureOriginY` 透传并在清理环境变量表包含这两个名字。**这是测试探针改动，不是玩法行为变更。**
  - **构建**：`python -m tools.cargo_run -- check --lib --profile fast` 通过（0 errors）；`python -m tools.cargo_run -- build --bin vera20k --profile debug` 通过；最终 debug exe `I:\vera\Oreo\target\owned-worktrees\f377168b919a7d89\debug\vera20k.exe`，146,118,144 B，SHA-256 `778fa2fc0ba436e290ede17db5d8aec06b343125febb963fc6df0584c1d403a5`（比上一轮 `61a0c884…` 增加了探针原点支持）。CoreCLR 桥仅重新生成 ABI layout，未编 Rust bridge/未跑交互/未测，按用户 NativeAOT 为主口径不再单测。`ext-native` lib tests 7/7 通过。
  - 未做 Oreo 独立 critic/PR（用户没要求 PR；本次在现有 branch 上提交；若流程要继续，评审要点见本节限制）。
- **Mars 组件 `UI/Features/BatchBoardingComponent.cs`**：
  - `TryResolvePending` 重写：先取 `ctx.LocalScreenPick`（`IsAvailable` / `TryGetSnapshot`），同时读 `ctx.Selection.TryGetSnapshot` 作为旧降级；`useScreenPick = screenHost && screenRead && screen.Active`。使用 C9 时遍历 `screen.Entries`：`releaseCircle.Contains(entry.ScreenX, entry.ScreenY)` 且（`OwnCarriersOnly=false` 或 `entry.Owned`）→ `hits`，`rangeIds` 保持 encounter order；日志 `kind=screen-pick frame=.. active=true count=.. truncated=false revision=.. epoch=.. circle=.. hits=N entries=id@x,y,own;...`；`kind=resolve ... source=circle screenHost=true screenRead=true screenActive=true screenRevision=.. screenEpoch=.. screenCount=.. ... fallback=false`。旧宿主或不可用/非活跃快照：`rangeIds = snapshot.ToArray()`、`source=selection-fallback`、`fallback=true`，保持原选中快照路径，不崩溃。后段 `TryReadCarrier`（类别开关/容量/未满/可装载）、`CanEnterTransport`、Planner、C8 `SubmitEnterTarget`、结果 poll、readback 原样复用；失败/截断日志保持。
  - 日志仅在 screen-pick 解析时每次手势发一行，包含**圆内命中**的候选（不再每 § 全量输出 11 个非命中条目；`all=` 调试字段已移除，避免正式版本持续全量日志）。`round-muted` 测试探针脚本改动如上。
- **真实 NativeAOT 端到端证据（最终闭环）** `artifacts/probes/run-c9-final-closedloop-20261227-050333`（脚本同时写 `artifacts/probes/c9-final-closedloop-{result.json,ra2.log,markers.log,console.txt}`）：
  - fixture `[Units] MTNK(48,48), FV(53,48), HTK(54,48), SHAD(55,48), BFRT(56,48), APOC(49,50)`；`[Infantry] E1(50,48)` 与 `E1(52,48)` 对应稳定句柄 **364、365**（测试驱动 `-SelIds '16c,16d'` 选中的正是 0x16c=364、0x16d=365；日志 `frozen=364,365`）；E2(50,50), Neutral E1(57,48)。**FV 359 不在驱动选择列表；`screen-pick hits=2 ...359@1260,272,own` 是 C9 几何把它从快照候选中筛出来的，不是选中列表提供的。**；`-SelIds '16c,16d' -SelectFrame 22` → **协议只有两名 E1（364,365）被真实 driver `LocalSelection.Replace` 选中；FV 359 从未被选中**。`-GestureProbeStartFrame 30 -GestureLongOnly -GestureOriginX 1230 -GestureOriginY 255 -Frames 155 -CaptureFrames '36,44,46'`，2560×1440 隐藏窗口（`VERA20K_SPAWN_HIDDEN_WINDOW`），NativeAOT pack `7f361806d66420221d7400127cc685bc3e9be23c8a1e5b5e351e9ff25f194964`（2,101,248 B），debug exe `778fa2fc…`。exit 0、clean shutdown、2 runtime unloaded、0 panic、3 PPM。
  - 日志：gesture Move x=1230,y=255 eventFrame=30, Down Left x=1230,y=255 eventFrame=31；Move (1242,261),(1258,271),(1270,280)。`preview frame=36 circle=1230,255,32` → `preview frame=43 circle=1230,255,47` → `commit-intent frame=45 circle=1230,255,47 frozen=364,365 baselineRevision=3` → `preview frame=45 circle=-`（释放后隐藏）。
  - `kind=screen-pick frame=46 active=true count=11 truncated=false revision=20 epoch=1 circle=1230,255,47 hits=2 entries=365@1200,242,own;359@1260,272,own`：**11 个真实候选里释放圆只圈到 365 和 FV 359；359 未在选区，被几何筛出来**。其他候选坐标（来自更早 `run-c9-pickpositions-20261227-045251` 全量输出）包含 358@960,122;364@1080,182;363@900,212;366@960,242;370@1478,282 other;360@1320,302;361@1380,332;362@1440,362;367@1500,392 other 等。
  - `kind=resolve frame=46 rangeIds=365,359 circle=1230,255,47 source=circle screenHost=true screenRead=true screenActive=true screenRevision=20 screenEpoch=1 screenCount=11 revision=3 phase=Committed fresh=false fallback=false`。
  - `kind=candidate frame=46 id=359 kind=ground free=1 detail=category=Vehicle naval=false capacity=1 count=0`；`kind=plan frame=46 mode=BalancedRoundRobin frozen=2 carriers=1 assignments=1 unassigned=365`；`kind=submit frame=46 actor=364 carrier=359 carrierKind=ground accepted=true sequence=1 status=Ok detail=0`；`kind=outcome frame=47 n=1 sequence=1 kindValue=Executed action=1 status=Ok refusal=None executed=true commandFrame=46`。
  - **`kind=enter-readback frame=136 sequence=1 actor=364 carrier=359 actorInside=true insideTransportId=359 cargoCount=1 capacity=1 roster=1 rosterIds=364 mission=Enter actorCell=53,48 carrierCell=53,48 actorXYZ=13760,12352,416`**；此前 Readback from frame 93→135 沿路径从 52,48 到 53,48 然后 136 在舱内；exit 0、`VERA20k shut down cleanly`。结论：**只选 E1 不再需要选中 FV；圆按真实屏幕坐标找到 FV 并完成完整登车链。**
  - **圆形 PPM 逐像素（本 run t36 r=32 / t44 r=47，对照 `ui_capture_t46_f47.ppm` 无预览）：圆心 1230,255；r=32 圆内 3,209 像素全变、水平直径 65px（±32）；r=47 圆内 6,921 全变、水平直径 95px（±47）；r=47 中心 `(219,229,255)`（蓝填充叠底），dx=46 环 `(233,235,241)`，无预览 t46 中心 `(255,255,255)`——圆盘+圆环仍为真圆。本 run 用简单绝对差看 bbox 外还有 484/392 个像素变化，来自底图（单位动画/光标等）而非预览；较早同场景严格对照 `run-circle-probe-20261227-024139`：r=32 外 820 像素 0 变、r=47 外 1,816 像素 0 变。几何断言以严格对照为准，本次圆内全变化/直径长度与圆盘圆环颜色可证渲染未回归。**
- **负例** `artifacts/probes/run-c9-smallcircle-negative-20261227-050008`（同 fixture 仅选 E1 364/365；`-GestureOriginX 1200 -GestureOriginY 242`；Frames 70；运行 pack `be4b05dd…` 2,101,760 B，是带 `all=` 诊断字段的中间版，行为与最终版同逻辑）：`commit-intent frame=45 circle=1200,242,47 frozen=364,365` → `screen-pick frame=46 count=11 hits=1 entries=365@1200,242,own`（FV 359@1260,272 距圆心 67>47 在圆外，不命中、不入 rangeIds；rangeIds=365）→ `resolve ... source=circle ... fallback=false` → `plan carriers=0 assignments=0 unassigned=364,365`；无 `submit`/`outcome`。**圆外载具不入候选、无载具零提交。**
- **定位要点（如实记录）**：
  - 第一次 `run-c9-circle-screentest-20261227-045139` 在默认探针落点 200,180 下，C9 正确返回 `count=11`、但 `hits=0`、`plan carriers=0`；原因是 2560×1440 隐藏窗口里单位屏幕锚点在 x≈900–1500/y≈120–400，离落点远（初版 `c9-pickpositions` 全量坐标可证：FV 359@1260,272、E1 364@1080,182、E1 365@1200,242）。这既证明旧选区方案即使选中有效也看不到 FV，也定位到要平移探针落点；增加 `-GestureOriginX/Y` 后 `run-c9-circle-only-e2e-20261227-045932` 与 `c9-final-closedloop` 均正例闭环、`smallcircle-negative` 负例零提交。**这是探针坐标定位问题，不是 C9 或圆的范围判定错误。**
  - 旧验收可见窗口（用户在 02:42 看到的 `run-visible-circle-20261227-024249` PID 65192）在本轮被关闭，以释放被锁定的 vera20k.exe 进行重新构建；05:03 后无 vera20k 进程。本轮最终以静音 NativeAOT 真实客户端证据交付；未新开可见窗口等待用户（用户已睡觉）。可见窗口复验步骤见说明书 §7.4。
  - **构建/证据顺序**：最终清掉 Mars 诊断日志字段后重新 pack 为 `7f361806…`（2,101,248 B），随后跑出 `c9-final-closedloop-result.json`（`packSha256=7f361806d66420221d7400127cc685bc3e9be23c8a1e5b5e351e9ff25f194964`、`exeSha256=778fa2fc0ba436e290ede17db5d8aec06b343125febb963fc6df0584c1d403a5`、exit 0/clean/unloaded）；初次正例/负例/位置探查使用中间版 `be4b05dd…`。SDK 由 `LocalScreenPickTests 34/34` 及旧 tests 验证；Oreo 全库单元测试构建耗时被终止，不冒充通过。
- **已提交并推送（三仓）**：Oreo `feature-sharpext` **`085c467`**（父 `5208198`，已推 `origin/feature-sharpext`）；vera（Oreo.Extensions.Sharp）main **`b7fde69`**（父 `7421ff6`，已推 `origin/main`，15 files +900/−12，**只提交本任务 paths；仓库既有 4 个无关脏文件未动也未提交**）；Mars `origin/main` **`1e44f4f`**（父 `c5f7b25`，8 files +190/−42，代码/探针/文档同提交；本记录段另以 docs 提交跟随，hash 以 `git log -1` 为准）。最终 `LocalScreenPickTests 34/34`、UI/build等见上。
- **文档同步**：Mars `docs/features/ui-batch-boarding.md` §1/§3/§7.4 增全文 C9 闭环证据与诚实边界；`docs/sdk-capabilities.md` 新增 §2.1 C9 表 + 更新现行口径；`README.md` 模块表/能力口径/C9 闭环段；`docs/features/README.md` 索引；本节 `docs/release/status.md` §12；评审 `I:\vera\specs\oreo-csharp-stage-review-2026-12-19.md` 将追加 §28.18；SDK `specs/abi/README.md` 与 `abi-1.x-compatibility-matrix.md` 将追加 C9 append；Oreo `.agents/skills/_shared/handoff.md` checkpoint 将更新。
- **仍未验证/限制**：C9 MaxEntries=2048 截断未真机测；多 FV/多容量竞争、多类别/多类型、空圆、OwnCarriersOnly=false 的非己方、C7 部分拒收、联机/回放/观察者/暂停/读档作用域未真机测；通用长按拖圆触发（非仅悬停载具意图）未改；旧宿主 `selection-fallback` 未在本轮真机重跑（代码保留）；CoreCLR 仅重建/重生成 layout 未驱动；非己方/不同阵营候选的 others 已在全量坐标中出现（370@1478,282,other、367@1500,392,other）但未围绕它做正反例；仅第一目标候选（PV 359）完成实际登车，365 作为载员未被分配（FREE=1 的单载具正常）。三仓提交后仍需在 `git status` 确认无本任务剩余脏改。
