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
- **文档同步**：`docs/features/ui-unit-filter-bar.md` 默认 BottomMargin=56 与真实鼠标 C3 实测；`docs/features/ui-batch-boarding.md` §1/§2/§3/§7 改为圆形、新增 §7.3（圆形改动/静音逐像素/可见窗口/ CoreCLR 口径）；README 模块表/状态行/75 检查；`docs/features/README.md` 索引；`docs/ini/mars.example.ini` `BottomMargin=56`；`tools/generate_ui_assets.py` 新增两个圆纹理；本节。评审 `I:era\specs\oreo-csharp-stage-review-2026-12-19.md` 同步 §28.17。已提交并推送：Mars `8b9cdf8`（`origin/main`，父 `db4d5fb`；17 文件，+269/−148；真实零售 `uiext.pcx` 不入库，工作树干净）。
- **仍未验证/限制**：载具候选仍取释放时选中快照而非圆几何扫描（SDK 缺口，最大限制）；非“进入载具意图”触发；多车容量竞争/多类型/联机/回放/CoreCLR 交互未验；圆形预览只在静音 2560×1440 做了逐像素、新可见窗口 1920×1080 待用户复验；`UnitFilterBar` 多分组隐藏标记过滤像素未验。
