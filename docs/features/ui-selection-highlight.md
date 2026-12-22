# SelectionHighlight（柔和选中高亮）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID | `mars.ui.selection_highlight` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`） |
| 来源 | 行为复刻：`F:/work/DP-Extension/DPExtension-Dionysus/GeneralHooks/SelectionHighlight.cs` |
| 当前状态 | **纯公式、跟踪状态机与对应 INI 加载器已实现并通过独立检查；官方功能级 INI 宿主通道/渲染钩子/实际重绘未接线，游戏内不可用、未验证；manifest 未登记组件** |
| INI 节 | `[Mars.UI.SelectionHighlight]` |

## 1. 功能概览

单位被玩家选中时，在正常绘制亮度基础上叠加一次柔和的脉冲：先平滑提亮，再平滑回落到原亮度，总计默认 520ms。只改变**本次绘制的局部亮度参数**，不写回永久光照缓存、不改变对象状态、不发网络事件。属于本地呈现。

覆盖对象：共享 SHP 本体的步兵/SHP 载具/建筑、载具 Voxel、飞机等公共 Voxel；建筑附带的运行动画（Anim）单独接入同一高亮进度，不另起计时器。

## 2. 参考算法（默认参数）

参考使用毫秒时钟 `now`（原实现为 `Environment.TickCount`），对每个当前选中且可用、未抑制的 Techno 维护一条以对象地址+`UniqueID` 绑定的记录。Oreo 适配时用稳定对象引用+唯一身份，不移植指针偏移或内存写入；时间源由本地渲染/呈现时钟提供。

### 2.1 强度曲线

令 `Rise=RiseMilliseconds`，`Fade=FadeMilliseconds`，`Duration=Rise+Fade`，`elapsed` 为从本次选中首次被观察到起的毫秒数，`S=StrengthScale`：

- `elapsed >= Duration`：`strength = 0`（完成）。
- `elapsed < Rise`：`t = elapsed / Rise`。
- 否则：`t = (Duration - elapsed) / Fade`。
- 平滑：`strength = floor(S * t*t*(3 - 2*t) + 0.5)`，整数/浮点舍入与参考等价。

默认 `Rise=100, Fade=420, Duration=520, S=1000`：前 100ms 由 0 升到 1000，后 420ms 从 1000 降回 0；是选中瞬间的一次柔和脉冲，不是持续发光。

### 2.2 亮度叠加

对本次绘制原始亮度 `intensity`：

1. 若 `intensity <= 0` 或 `intensity >= MaxIntensity` 或 `strength <= 0`，原样返回（保留暗场景、全亮/特殊亮度，且不降低原亮度）。
2. `extraCap = min(PeakExtraIntensity, floor(intensity * PeakPercent / 100))`。
3. `extra = extraCap * clamp(strength, 0, S) / S`（非负整数除法，向零截断；与参考一致）。
4. 返回 `min(MaxIntensity, intensity + extra)`。

默认：`PeakPercent=45, PeakExtraIntensity=450, MaxIntensity=1500`。正常日光亮度约 1000 时，峰顶最多 `+450`；低亮度对象按 45% 线性比例受 `PeakExtraIntensity` 上限约束，结果不超过 1500。

校验示例（默认参数）：`intensity=1000`：`elapsed=0`→1000；`elapsed=50`（t=0.5，strength=500）→1225；`elapsed=100`（峰值）→1450；`elapsed=310`（回落半程）→1225；`elapsed>=520`→1000。`intensity=200` 峰值 extra=90 →290；`intensity<=0` 不变；`intensity>=1500` 不变。

### 2.3 选中跟踪与重绘

- 每帧从“当前选中集合”完整遍历（含建筑）；仅存活、已在图上、非 Limbo 且仍 `IsSelected` 的 Techno 参与。首次被观察或强度变化时请求重绘本地本体。
- 同一地址且 `UniqueID` 相同续用原进度；身份改变视为新对象，从头开始。
- 本帧不再出现在选中集合（取消选中/销毁）的对象：记录一旦 `SeenAt != now` 即移出跟踪；若其上一强度 > 0，需要清除可能残留的高亮像素，因此在仍存活的 Techno 集合里按稳定身份核对“同一对象+同一 UniqueID”后请求本体（及建筑动画）重绘。已销毁或地址被复用者不得误重绘。
- 选中脉冲完成后（elapsed≥Duration）保持基线；取消再选中重新开始。
- 建筑：跟踪建筑时把其运行动画槽（参考 `BuildingClass::Anims[21]`，含 Active/Idle/生产/升级/低电量/特殊动画等）按“动画身份=所属建筑当前进度”绑定到本次高亮强度；绑定每帧重建，动画中途替换也能沿用当前进度；建筑重绘时让其动画一起重绘，暂停动画也可淡出。`ApplyToBuildingAnims=false` 时不修改动画亮度。
- 场景清场/读档结束时重置所有跟踪/绑定，不留跨场景残影。

### 2.4 抑制条件

参考在对象处于以下状态时原样返回亮度（不叠加）：

- 隐形或显隐过渡：`CloakState != Uncloaked(0)`；`SuppressCloaked` 控制。
- 力场护盾：`ForceShielded != 0`；`SuppressForceShield` 控制。
- 铁幕：铁幕计时器剩余 >0；`SuppressIronCurtain` 控制。

Oreo 必须通过引擎公开的只读对象状态查询映射这些概念，不得按 YR 1.001 内存偏移直读；若某状态暂无可查 API，应在实施前补需求并保持该抑制语义，不能悄悄忽略。

## 3. INI 设置（严格纯加载器已实现并检查；官方运行时源未接线）

布尔接受 `true/false`、`yes/no`、`1/0`（ASCII 不区分大小写）；整数为 invariant 十进制。缺节/缺键/空值取默认；未知键忽略以允许前向兼容。`UI/Config/UiSettingsLoader.cs` 的 `LoadSelectionHighlight(IMarsIniSource)` 已按本表逐键解析：先读 `MaxIntensity`，再以 `0..MaxIntensity` 校验 `PeakExtraIntensity`，并做最终校验；任一失败抛 `MarsConfigException`（含节/键/原值/原因），调用方记录后禁用本功能（所有对象保持原亮度），不做局部参数回退或静默截断。当前只有纯加载器/模板解析验证，尚无 Oreo 宿主提供的功能级最终 INI 源接线，运行时不会读取这些设置。

| 键 | 类型 | 默认值 | 合法范围/取值 | 语义 |
|---|---|---|---|---|
| `Enabled` | bool | `true` | INI 布尔 | 总开关；`false` 不挂渲染钩子、不跟踪 |
| `RiseMilliseconds` | int | `100` | 1..5000 | 选中后提亮阶段时长 |
| `FadeMilliseconds` | int | `420` | 1..10000 | 回落阶段时长；总时长=两者之和 |
| `PeakPercent` | int | `45` | 0..100 | 相对原亮度的最大提亮百分比 |
| `PeakExtraIntensity` | int | `450` | 0..`MaxIntensity` | 单次叠加的绝对上限 |
| `MaxIntensity` | int | `1500` | 1..6000 | 亮度硬上限；原亮度≥此值或≤0不改 |
| `StrengthScale` | int | `1000` | 1..100000 | 强度曲线归一化峰值（浮点/整数实现应等价） |
| `ApplyToInfantry` | bool | `true` | INI 布尔 | 是否作用于步兵 |
| `ApplyToVehicles` | bool | `true` | INI 布尔 | 是否作用于地面载具（含 SHP/VXL） |
| `ApplyToAircraft` | bool | `true` | INI 布尔 | 是否作用于飞机等空中 Voxel |
| `ApplyToBuildings` | bool | `true` | INI 布尔 | 是否作用于建筑本体 SHP |
| `ApplyToBuildingAnims` | bool | `true` | INI 布尔 | 是否把建筑运行动画接入同一脉冲（仅在建筑启用时考虑） |
| `SuppressCloaked` | bool | `true` | INI 布尔 | 隐形/显隐过渡时不叠加 |
| `SuppressForceShield` | bool | `true` | INI 布尔 | 力场护盾期间不叠加 |
| `SuppressIronCurtain` | bool | `true` | INI 布尔 | 铁幕剩余时间>0 时不叠加 |

示例见 [`docs/ini/mars.example.ini`](../ini/mars.example.ini) 的 `[Mars.UI.SelectionHighlight]` 节。参数在场景/规则就绪后解析一次并缓存；不逐对象读 INI，不在每帧解析配置。

## 4. 确定性、联机与存档

- 纯本地呈现：只读本地选中、本地对象只读状态与本帧绘制参数；不写模拟、不发网络事件、不使用同步随机数。
- 不持久化跟踪表（选中脉冲是瞬时视觉），存档/读档或场景清理后重置。多端可有不同帧时序/脉冲相位，不属于模拟状态分歧。
- 不得改变永久光照缓存；只影响被选中的对应对象本次绘制。

## 5. 当前实现状态

**引擎功能未实现、未接线；纯公式、本地跟踪状态机与对应 INI 加载器已落地。** `UI/Core/SelectionHighlightCore.cs` 实现配置范围校验、默认/自定义强度曲线、亮度叠加与上限、三类抑制判定；`UI/Core/SelectionHighlightTracker.cs` 按 `now` 毫秒与稳定身份（句柄槽+唯一代际）推进每个选中对象的脉冲，报告首次/强度变化/完成（供适配层请求本体重绘），离开选中后移除记录，并仅对仍然存活且身份相同的旧对象返回残影清理重绘意图；支持 Reset、同槽换新对象不误重绘与 uint 毫秒回绕。`UI/Config/UiSettingsLoader.LoadSelectionHighlight` 已能把 `IMarsIniSource` 中本节全部键（含缩放/开关/抑制）严格加载为已验证设置并通过检查。`tests/UI.CoreChecks` 已验证本文校验示例与上述跟踪场景，并有“自定义 INI（Rise/Fade=50, PeakPercent=100, PeakExtra=100, Max=2000）→ 加载设置 → tracker/Core 输出”的纯契约场景。Core 的抑制判定只影响亮度是否叠加；tracker 不接收类别/抑制标志，仍推进已选中对象的脉冲，适配层按类别开关与 `EvaluateForObject` 决定最终绘制亮度。尚无组件注册、官方宿主 INI 运行时读取、渲染亮度钩子、实际重绘调度或真实引擎跟踪接线；tracker 不修改亮度。Oreo 当前公开扩展 API 没有逐对象绘制亮度修改口，也没有选中集合/铁幕/力场状态的完整只读查询。

## 6. 前置能力（见 `docs/sdk-capabilities.md`）

| 需求 | 用途 |
|---|---|
| C1 全局功能 INI | `[Mars.UI.SelectionHighlight]` 读取与校验 |
| C2 只读选中/对象状态 | 当前选中集合顺序与存活/在图上/隐形/护盾/铁幕状态；稳定身份用于重绑与清理重绘 |
| C5 逐对象绘制亮度钩子 | 在 SHP/VXL/公用 Voxel/建筑 Anim 绘制处把局部强度传入曲线，并请求本体与动画重绘以清除残影 |

## 7. 验收清单（待实现后执行）

1. 纯公式测试覆盖 0、上升半程、峰值、回落半程、完成点、强制上限、暗/超亮不变与自定义参数。
2. 步兵/SHP载具/建筑、Voxel 载具/飞机、建筑附带动画均在真实渲染路径观测到局部提亮；不同类别开关生效。
3. 隐形/显隐过渡、护盾、铁幕按各自开关不叠加；关闭对应抑制开关时可正常叠加（前提是只读状态可查）。
4. 取消选中/销毁/对象转换/重用标识不误重绘；峰值取消后像素无残留；场景切换/读档后无旧记录。
5. 永久亮度缓存不被改写；权威模拟 state hash/回放不因高亮改变；NativeAOT 与 CoreCLR 行为一致。
6. 像素证据（峰值/回落/取消后）与持续帧纯本地性质验证后，才可更新状态为“已验证”。

## 8. 排错

- 无高亮：确认 `Enabled`、配置校验、需求 C5 是否在工作副本提供、对象类别开关与抑制条件。
- 高亮不退：检查渲染时钟是否推进、建筑动画绑定是否重建、取消后是否发出本体/动画重绘。
- 亮度异常：核对引擎原始 intensity 标度与默认 1000 参考标度差异；适配层必须做有文档的归一化，不得直接套错量纲。
