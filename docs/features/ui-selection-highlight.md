# SelectionHighlight（柔和选中高亮）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID / 组件 ID | `mars.ui.selection_highlight` |
| 组件版本 / Schema | `1.0.0` / `1` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`），组件 `UI/Features/SelectionHighlightComponent.cs` |
| 来源 | 行为复刻：`F:/work/DP-Extension/DPExtension-Dionysus/GeneralHooks/SelectionHighlight.cs`（只作行为/公式依据，未搬运其代码） |
| 当前状态 | **已接线，部分验证**：UI 组件已实现并登记进 NativeAOT/CoreCLR manifest；真实静音 NativeAOT 客户端已验证 INI 读取与严格校验、真实选中跟踪、强度曲线与 C5 读回、取消选中清除及真实像素提亮；CoreCLR 包已构建并在真实静音客户端加载/登记/读配置（未做 CoreCLR 完整驱动脉冲）；受 C5 能力限制的偏差与未验证项见 §7–§9，**不宣称完整验收** |
| 物理 INI 节 | `[Oreo.Extensions.Mars.UI.SelectionHighlight]`（引擎最终合并 rules 中实际书写的节名） |
| 逻辑 INI 节 | `[Mars.UI.SelectionHighlight]`（仅 Mars 纯加载器/适配器内部名称；由 `MarsFeatureIniSource` 映射到物理节） |

## 1. 功能概览

单位被玩家选中时，在正常绘制亮度基础上叠加一次柔和的亮度脉冲：先平滑提亮，再平滑回落到原亮度，默认总时长 520ms。只改变**本次本地绘制的亮度叠加量**，不写回永久光照缓存、不改变对象模拟状态、不发网络事件。

覆盖对象：步兵、地面载具（SHP/VXL）、飞机等空中 Voxel、建筑本体 SHP。建筑运行动画没有独立的 C5 贡献目标；引擎现有的建筑动画照明会从建筑本体的本地呈现（`LocalLook`/`custom_tint`）继承亮度（见 §3.6 的边界说明）。

运行链路：`HookFrameEnd` → `MarsFeatureIniSource`/`MarsFeatureConfigCache<SelectionHighlightSettings>` → `UiSettingsLoader.LoadSelectionHighlight`（严格校验）→ `ExtensionContext.Selection`（有序 StableIds/revision/epoch）→ 生成只读对象状态（可用性/类别/隐形/铁幕/力场护盾/护盾）→ `SelectionHighlightContract` + `SelectionHighlightCore`/`SelectionHighlightTracker` → `ExtensionContext.LocalPresentation.Apply/Clear`（C5）→ `TryGetState` 回读 generation/epoch/条目。

## 2. 参考算法（默认参数）

参考使用毫秒时钟 `now`（原实现为 `Environment.TickCount`），对每个当前选中且可用、未抑制的 Techno 维护一条以对象地址+`UniqueID` 绑定的记录。Oreo 不移植指针偏移或内存写入；用本地选中快照的稳定对象 ID 作为身份，用进程单调毫秒时钟 `Environment.TickCount64`（截断为 uint，支持回绕）驱动 `SelectionHighlightTracker`。

### 2.1 强度曲线

令 `Rise=RiseMilliseconds`，`Fade=FadeMilliseconds`，`Duration=Rise+Fade`，`elapsed` 为从本次选中首次被观察到起的毫秒数，`S=StrengthScale`：

- `elapsed >= Duration`：`strength = 0`（完成）。
- `elapsed < Rise`：`t = elapsed / Rise`。
- 否则：`t = (Duration - elapsed) / Fade`。
- 平滑：`strength = floor(S * t*t*(3 - 2*t) + 0.5)`，整数/浮点舍入与参考等价。

默认 `Rise=100, Fade=420, Duration=520, S=1000`：前 100ms 由 0 升到 1000，后 420ms 从 1000 降回 0；是选中瞬间的一次柔和脉冲，不是持续发光。

### 2.2 亮度叠加与 C5 归一化

参考实现在每次对象绘制时把“本次绘制原始亮度 `intensity`”传入曲线：

1. 若 `intensity <= 0` 或 `intensity >= MaxIntensity` 或 `strength <= 0`，原样返回（保留暗场景、全亮/特殊亮度，且不降低原亮度）。
2. `extraCap = min(PeakExtraIntensity, floor(intensity * PeakPercent / 100))`。
3. `extra = extraCap * clamp(strength, 0, S) / S`（非负整数除法，向零截断）。
4. 返回 `min(MaxIntensity, intensity + extra)`。

**Oreo C5 接线（已实现，含文档化近似）**：`ExtensionContext.LocalPresentation` 的贡献只有 `TintRgb`（0x00RRGGBB，OR 进 RGB565 色字）与 `IntensityMilli`（有符号千分位额外亮度；`1000` 加一个完整亮度单位，直接加到本次绘制亮度）。当前 C5 **只接收额外叠加量，不暴露每个对象本次绘制的原始 `intensity`**。因此接线层将“从首次观察到起算的强度”按说明书中已声明的参考日光标度 `SelectionHighlightContract.ReferenceDaylightIntensity = 1000` 计算额外增量：

```
additiveMilli = suppressed ? 0 : max(0, Brighten(1000, strength, settings) - 1000)
```

`IntensityMilli = additiveMilli`、`TintRgb = 0`（黑不 OR 任何色位）、`Hidden = false`。即：

- 对正常日光（亮度约 1000）的对象，结果与参考公式一致：默认峰值 `extra = min(450, 1000*45/100)=450`，`IntensityMilli=+450`；`elapsed=50ms`（strength=500）→ `+225`；`elapsed=100ms` → `+450`；`elapsed=310ms` → `+225`；完成 → 0。
- `PeakPercent`、`PeakExtraIntensity`、`MaxIntensity`、`StrengthScale` 全部参与该计算：例如 `PeakPercent=20` 时峰值上限 `min(PeakExtraIntensity, 200)`；`MaxIntensity=1200` 时默认配置峰值额外量被压到 200；`MaxIntensity<=1000` 时参考日光对象不再提亮（返回 0 叠加）；`PeakExtraIntensity=0` 时不产生贡献。
- **偏差**：对实际绘制亮度明显低于或高于 1000 的对象（暗场景、被 EMP/隐身/特殊效果压暗或已高于 1500 的对象），真实参考实现会按该对象的原始亮度缩放或跳过；当前 C5 只拿到加性通道，无法读回该原始亮度，因此本组件仍按 1000 标度给固定正增量。这是当前通用能力边界下的近似，不宣称逐对象与参考完全等价。修正它需要 C5 暴露本次绘制原始亮度（见 §8）。
- 参考是纯提亮，无颜色键；本功能不新增隐藏的颜色常量，`TintRgb` 恒为 0。

### 2.3 选中跟踪、可用性与类别

- 每帧通过 `ExtensionContext.Selection.TryGetSnapshot` 读取本地选中快照：有序 `StableIds`、`Revision`、`Epoch`、`Active`。组件用 `Revision/Epoch/Active` 变化决定是否记录选中变化、重置或进入失活态；`Selection` 不可用或读失败时禁用并不产生任何贡献。
- 可用性映射参考 `IsAlive && IsOnMap && !InLimbo`：Oreo 用生成只读成员 `Techno.ObjectLifecycleObjectAlive && Techno.ObjectLifecycleCellMarked && !Techno.InLimbo`。`ObjectLifecycle.CellMarked` 是 Mark/cell 列表成员资格，对应 IsOnMap；探针证实正常选中单位 `InPlayfield` 可能为 false 而 `CellMarked=true`，因此 `InPlayfield` 只记录为诊断字段、不参与可用性。另记录 `IsAlive`、`TerminalLifetimeIsDying` 等作为 trace 诊断。
- 类别：`Techno.TypeNameHash`（主属性）→ `ObjectType.FromTypeNameHash(hash).CategoryValue` → `SelectionHighlightSubjectKind`：`Infantry→ApplyToInfantry`、`Vehicle→ApplyToVehicles`、`Aircraft→ApplyToAircraft`、`Building→ApplyToBuildings`。类别读取失败或未知类别不跟踪、不叠加（fail-closed）。
- 跟踪身份：`HighlightObjectKey(subjectId, subjectId)`（C5 以稳定局部 subject ID 寻址，引擎在贡献集存活判定中按稳定身份清理；不再需要参考实现的指针槽复用核对）。本帧不在选中集合的记录由 `SelectionHighlightTracker.Advance` 移除；选中对象首次被观察时记录强度 0，之后每帧推进。选中脉冲完成后保持基线；取消再选中重新开始。
- 类别开关在进入跟踪前过滤：被类别开关关闭的选中对象不分配给 tracker、不占 C5 贡献项。
- 抑制不改 tracker 推进：被抑制对象仍按选中进度推进强度，但本帧不产生贡献；若抑制在脉冲中途解除，剩余强度继续生效（与参考 `Apply` 在绘制时判断抑制一致）。
- `Revision` 变化（含 Pending→Committed）会重新记录 selection/subject；组件按同一稳定 ID 续用已有脉冲进度，不因 Pending→Committed 重开计时。

### 2.4 抑制映射（生成只读状态）

每帧对每个选中对象读取以下生成成员，按 `SelectionHighlightCore.IsSuppressed(cloakedOrTransition, forceShieldOrShield, ironCurtain, settings)` 决定是否叠加：

| 参考概念 | Oreo 只读映射 | 说明 |
|---|---|---|
| 隐形/显隐过渡 `CloakState != 0` | `Techno.CloakRuntimeState`（0 Uncloaked、1 Cloaking、2 Cloaked、3 Uncloaking）非 0；并 OR `Techno.Cloaked`（主属性）与 `Techno.CloakRuntimeIsFullyCloaked` | `SuppressCloaked` 控制；状态读取失败时保守视为隐形并记录 `errors=` |
| 力场护盾 `ForceShielded != 0` | `Techno.InvulnerabilityStateKind == InvulnKind.ForceShield` 且计时器 `InvulnerabilityStateTimer.Remaining((int)frame) > 0`；另若 `Techno.ShieldStateIsActive == true`（Oreo 的 ShieldState/Phobos-Ares 护盾）也保守归入 | `SuppressForceShield` 控制；状态存在但计时器不可读/读取失败时保守视为生效 |
| 铁幕 | `Techno.InvulnerabilityStateKind == InvulnKind.IronCurtain` 且 `InvulnerabilityStateTimer.Remaining((int)frame) > 0` | `SuppressIronCurtain` 控制；计时器不可读时保守视为生效 |
| 死亡/离场/Limbo | §2.3 的可用性（`ObjectAlive && CellMarked && !InLimbo`） | 不可用对象不进入 tracker、不产生贡献 |

`InvulnerabilityStateKind` 读取失败时，铁幕与力场护盾都按“未知=保守抑制”处理并记录 `invuln:unknown`，不会悄悄忽略抑制语义。所有读取均经公开生成绑定，不按 YR 1.001 内存偏移直读。

### 2.5 重绘、清除与场景边界

- C5 `Apply(contributions)` 每帧原子替换本运行时的**完整**贡献集；引擎在有效本地呈现变化时推进 `Generation`，静止帧门控据此重绘；相同集合不产生新代际。组件每帧只在所需集合与上次接受集合不同时才调用 `Apply`，`Clear` 等价于空集。
- 本帧无任何正贡献时（完成、取消选中、全部被抑制、类别被关）：组件调用 `Clear()`（空集），trace `kind=clear` 带原因（`pulse-finished`/`selection-empty`/`suppressed`/`no-tracked-subjects` 等）。因 `extra = extraCap*strength/S` 整数截断，脉冲在 `extra` 首次降为 0 时即清除，可能比标称 `Rise+Fade` 早不足 1ms 的最后一个不可见强度刻度；与参考“extra=0 无像素变化”一致。
- 离开选中的单个对象自动从新贡献集移除；引擎按稳定 subject 清理并推进 generation，因此不需要参考实现的“残影重绘”地址核对；`advance.RestoreRedraws` 在 trace 中记录为 0，仅保留纯 tracker 契约。
- `Enabled=false`、配置失败、Selection/LocalPresentation 不可用或宿主读失败：清空贡献、重置 tracker、不产生进一步贡献；状态原因只在变化时记录一次（`kind=state active=false reason=...`）。
- 暂停/菜单/读档/失活：选中快照 `Active=false` → 清空并重置；重新进入活动战场（新 epoch）从空开始。
- `Epoch` 变化（新场景/读档/重加活动）：重置 tracker、清除旧贡献、重新记录。`OnScenarioStart`/`OnScenarioEnd`/`OnDestroy` 也执行同一重置/清除（幂等，best-effort `Clear`）；`OnDestroy` 后不再响应帧。引擎在场景 epoch/匹配退场/运行时卸载时也会自动丢弃贡献。

### 2.6 建筑附带动画（已声明的 C5 边界）

参考在建筑动画槽上单独套用同一高亮进度。当前 C5 的贡献按 subject 作用于**建筑本体**的 `LocalLook`：引擎现有 `building_anim_light` 会让使用 cell drawer 且未设 `UseNormalLight` 的建筑动画从建筑本体的 `custom_tint` 继承该额外亮度；其它动画路径不继承亮度（只继承色字，本功能色字为 0）。因此：

- `ApplyToBuildings=true` 且 `ApplyToBuildingAnims=true`（默认）：建筑本体脉冲时，上述可继承动画面会自动跟随同一进度，无独立计时器；其它动画不受影响。
- `ApplyToBuildingAnims=false`：**当前 C5 无法在保持建筑本体提亮的同时单独关闭动画继承**；为保证关闭语义不被违背，组件保守地把整个 `Building` 类别排除在跟踪之外（`IsKindEnabled(Building) = ApplyToBuildings && ApplyToBuildingAnims`），因此不会有建筑动画继承额外亮度，同时建筑本体也不提亮。这是该键的真实、确定性效果，不是空壳开关；`ApplyToBuildings=false` 时同样不跟踪建筑。
- 需要 C5 提供逐动画/逐绘制槽贡献目标或原始亮度钩子后，才能完整满足“保持本体提亮、仅独立关闭/调整动画”的参考语义；本功能不声称已完成该独立动画语义，列为已知限制/后续前置。

## 3. INI 设置

运行时来源：引擎最终合并 rules（含 map/spawnmap 追加、rules 覆盖等合并后的最终值）中物理节 `[Oreo.Extensions.Mars.UI.SelectionHighlight]`。`UI/Config/MarsFeatureIniSource.cs` 把纯加载器的逻辑节 `Mars.UI.SelectionHighlight` 映射到该物理节，并通过 `ExtensionContext.TryReadFeatureIni` 读取：`Found`→原值；`Empty`（作者写 `Key=`）→存在且空串；`Missing`→缺键取默认；`HostUnavailable/RulesUnavailable/AccessRefused/InvalidArgument/HostError`→抛 `MarsConfigException`（失败关闭，不伪装成缺键/默认）。

`UiSettingsLoader.LoadSelectionHighlight` 按本表逐键解析：先读 `MaxIntensity`，再以 `0..MaxIntensity` 校验 `PeakExtraIntensity`，最终 `SelectionHighlightSettings.Validate` 复核跨键约束。布尔接受 `true/false`、`yes/no`、`1/0`（ASCII 不区分大小写）；整数为 invariant 十进制；缺节/缺键/空值取默认；未知键忽略以允许前向兼容。**任一键非法或交叉约束失败**：抛带节/键/原值/原因的 `MarsConfigException`；组件记录一次 `kind=config-error`（含 gen/section/key/raw/reason）并禁用整个功能（所有对象保持原亮度），不做局部回退、不静默截断、不半初始化。

| 键 | 类型 | 默认值 | 合法范围/取值 | 缺省与修改效果 / 实际接线语义 |
|---|---|---|---|---|
| `Enabled` | bool | `true` | INI 布尔 | 总开关；`false` 不跟踪、不产生 C5 贡献，记录 `state active=false reason=disabled` |
| `RiseMilliseconds` | int | `100` | 1..5000 | 选中后提亮阶段时长（毫秒） |
| `FadeMilliseconds` | int | `420` | 1..10000 | 回落阶段时长；总时长=两者之和 |
| `PeakPercent` | int | `45` | 0..100 | 相对原始亮度的最大提亮百分比；C5 接线按参考日光 1000 计算 `floor(1000*PeakPercent/100)` 参与 `extraCap`（见 §2.2 偏差） |
| `PeakExtraIntensity` | int | `450` | 0..`MaxIntensity` | 单次叠加的绝对上限（参考亮度单位；C5 中 1 单位=1000 milli） |
| `MaxIntensity` | int | `1500` | 1..6000 | 参考亮度上限；在参考日光 1000 标度下限制 `Brighten` 结果；`<=1000` 时无额外叠加 |
| `StrengthScale` | int | `1000` | 1..100000 | 强度曲线归一化峰值；影响 strength 与 `extra = extraCap*clamp(strength,0,S)/S` |
| `ApplyToInfantry` | bool | `true` | INI 布尔 | 是否跟踪/提亮 `ObjectType.CategoryValue=Infantry` 的对象 |
| `ApplyToVehicles` | bool | `true` | INI 布尔 | 是否跟踪/提亮 `Vehicle`（地面 SHP/VXL 载具） |
| `ApplyToAircraft` | bool | `true` | INI 布尔 | 是否跟踪/提亮 `Aircraft`（空中 Voxel 等） |
| `ApplyToBuildings` | bool | `true` | INI 布尔 | 是否允许跟踪/提亮 `Building` 本体；false 时整个建筑不跟踪（动画也不会从本体继承）；还需 `ApplyToBuildingAnims=true` 才实际启用建筑 |
| `ApplyToBuildingAnims` | bool | `true` | INI 布尔 | `true`：建筑本体脉冲时，使用 cell drawer 且未设 `UseNormalLight` 的建筑动画从本体继承同一额外亮度（其它动画不受影响）；`false`：当前 C5 无独立动画目标，保守地不跟踪整个建筑类别（本体与动画都不提亮），确保动画不会被增亮。见 §2.6 |
| `SuppressCloaked` | bool | `true` | INI 布尔 | 隐形/显隐过渡期间不叠加（`CloakRuntimeState != 0` 等，见 §2.4） |
| `SuppressForceShield` | bool | `true` | INI 布尔 | 力场护盾（`InvulnKind.ForceShield` 生效）或 `ShieldStateIsActive` 期间不叠加 |
| `SuppressIronCurtain` | bool | `true` | INI 布尔 | 铁幕计时器剩余>0 期间不叠加 |

**读取/缓存/重载/epoch 语义**：`OreoFeatureConfigEpoch` 由生成的 pack 运行时在初始化、重新初始化、场景/地图/规则新 epoch、快照恢复/接管、关闭时推进。`MarsFeatureConfigCache<T>` 在代际未变时复用上次解析结果（每帧不读 INI）；代际前进后下一次 `Get` 重新实时读取并完整校验一次。加载失败不缓存：失败代际内只记录一次并禁用，不沿用旧代际设置；下一次 `Get`/新代际重试；成功加载新代际会清除并重置脉冲跟踪（避免混用旧时长/旧开关）。恢复（restore）也保守触发一次重读，不声称热重载。

示例（模板见 [`docs/ini/mars.example.ini`](../ini/mars.example.ini) 的 `[Oreo.Extensions.Mars.UI.SelectionHighlight]` 节）：

```ini
[Oreo.Extensions.Mars.UI.SelectionHighlight]
Enabled=true
RiseMilliseconds=100
FadeMilliseconds=420
PeakPercent=45
PeakExtraIntensity=450
MaxIntensity=1500
StrengthScale=1000
ApplyToInfantry=true
ApplyToVehicles=true
ApplyToAircraft=true
ApplyToBuildings=true
ApplyToBuildingAnims=true
SuppressCloaked=true
SuppressForceShield=true
SuppressIronCurtain=true
```

## 4. 模块、组件与文件

| 位置 | 内容 |
|---|---|
| `UI/Core/SelectionHighlightCore.cs` | 纯强度/亮度/抑制规则与设置校验（既有） |
| `UI/Core/SelectionHighlightTracker.cs` | 纯选中脉冲跟踪状态机（既有） |
| `UI/Config/UiSettingsLoader.cs`、`MarsIni.cs` | 严格 INI 加载器与纯解析器（既有） |
| `UI/Config/MarsFeatureIniSource.cs`、`MarsFeatureConfigCache.cs` | C1 宿主功能 INI 适配与 epoch 缓存（集成基础新增） |
| `UI/Features/SelectionHighlightContract.cs` | 参考日光标度与 C5 额外亮度/类别开关纯映射（新增，独立可测） |
| `UI/Features/SelectionHighlightComponent.cs` | `[OreoExtension(Id="mars.ui.selection_highlight", Version="1.0.0", Schema=1)]` 组件；`HookFrameEnd` + `HookScenarioStart/End` + `OreoGlobal(HookFrameEnd)`；只使用公开 SDK 与 Mars 代码（新增） |
| `UI/UiModule.cs` | 组件 ID/版本/Schema 常量与模块说明（本功能登记） |
| `manifest.nativeaot.json` | `runtimes[0].components` 登记 `{id:"mars.ui.selection_highlight",version:"1.0.0",schema:1}` |
| `manifest.coreclr.json` | 顶层 `components` 登记同一条目 |
| `Pack.Mars.NativeAot`、`Pack.Mars.CoreClr` | 薄壳仍只组装模块；CoreCLR 壳补 `CopyLocalLockFileAssemblies=true` 以把 SDK/Raw/Bindings 复制到 pack 目录供真实 CoreCLR 宿主加载 |
| `tests/UI.SelectionHighlightChecks/` | 新增纯契约检查（42 项）：参考日光/C5 映射、类别开关（含 `ApplyToBuildingAnims=false` 保守排除建筑）、INI→设置→tracker→contract 场景、抑制开关 |

## 5. 确定性、联机与存档

- 纯本地呈现：只读本地选中快照、本地对象只读生成状态、本次本地毫秒时钟与已校验配置；只调用 C5 本地面孔。不写模拟、不发网络包、不使用同步随机数、不写永久光照缓存/存档；不持久化 tracker 或 C5 状态（瞬时视觉）。
- 多端可有不同帧时序/脉冲相位/本地贡献集合；它们不属于权威模拟状态，不参与哈希/回放/存档。C5 贡献仅本查看者可见，远程端不接收。
- 组件不做任何模拟写入/选择写入；探针中 `ExtensionContext.Selection.Replace/Clear` 仅属于独立 probe driver 包，不在 Mars 产品代码或 manifest 中。

## 6. 依赖的 SDK/引擎通用能力

| 需求 | 用途 | 当前状态 |
|---|---|---|
| C1 功能级 INI（`TryReadFeatureIni` + `OreoFeatureConfigEpoch` + `FeatureIni` 类型化读取） | 读取/校验物理节与代际重读 | 已用 `MarsFeatureIniSource`/`MarsFeatureConfigCache` 接线并真实验证 |
| C2 本地选择只读（`ExtensionContext.Selection` 快照/变更） | 有序 StableIds、revision、epoch、Active | 已接线并真实验证；C3 仅由独立 probe driver 使用 |
| C5 本地逐对象呈现贡献（`ExtensionContext.LocalPresentation.Apply/Clear/TryGetState`） | 叠加额外亮度、红绘代际、清除 | 已接线并真实验证（加性亮度）；逐绘制原始亮度不可得、无逐动画目标 |
| 生成只读对象/类型状态（`Techno.*`、`ObjectType.CategoryValue`、`InvulnerabilityState*`、`ShieldState*`、`CloakRuntime*`、`ObjectLifecycle*`） | 可用性/类别/抑制 | 读取已真实运行（fixture 中为未激活值）；激活抑制状态真实场景未验证 |

## 7. 验证证据（2026-12-26，真实静音客户端）

证据根目录：`I:\vera\artifacts\round86\mars\feature-selection-highlight\`。被验证的 debug 可执行文件 `I:\vera\Oreo\target\owned-worktrees\f377168b919a7d89\debug\vera20k.exe` SHA-256 `ed78e3d86d04e8e828dbf81cf0e9f0ec2994bccb3af13df7e8f0ca3504b375c3`；启动参数 `-SPAWN -NOAUDIO`，隐藏窗口，实际运行由组件/驱动 trace、引擎日志与交换链回读证明（无音频标记；脚本检查 `shutdownClean=true`/`extUnloaded=true`）。NativeAOT 产品包（最终构建，SHA-256 `d85ab13afc571f58e52ea3acbb3578ff70571a91333bcdf88598eabce27db0d0`，`Pack.Mars.NativeAot/bin/Release/net10.0/win-x64/publish/OreoPack.Mars.dll`）；驱动探针为独立包 `OreoPack.SelectionHighlightDriver.dll`，不属于 Mars manifest。日志中 `[SEL-HL] kind=driver-*` 行来自驱动包，其余 `kind=config/subject/apply/clear/state/...` 来自 Mars 产品组件。以下 trace 与像素结果均由该最终 NativeAOT 包重新运行产生。

### 7.1 构建与纯检查

- `dotnet build UI/Oreo.Extensions.Mars.UI.csproj -c Release`：0 warning / 0 error（`ui-build.log`）。
- `dotnet build Pack.Mars.CoreClr/Pack.Mars.CoreClr.csproj -c Release`：0 warning / 0 error；输出含 `OreoPack.Mars.CoreClr.dll` 与复制的 SDK/Raw/Bindings/模块（`coreclr-build.log`）。
- `dotnet publish Pack.Mars.NativeAot/Pack.Mars.NativeAot.csproj -c Release -r win-x64`：成功，`OreoPack.Mars.dll` 为原生 pack（`nativeaot-publish.log`）。
- `dotnet run --project tests/UI.SelectionHighlightChecks -c Release`：`mars selection highlight checks: 42 passed, 0 failed`（`selection-highlight-checks.log`）；既有 `UI.CoreChecks` 71 项与 base 的 `UI.IntegrationChecks` 14 项另行由集成负责人运行记录。

### 7.2 NativeAOT 真实 trace（默认配置）

`trace-default-markers.log`（56 条 `[SEL-HL]`；driver 在 frame20 `Replace(166,16c,16d,167)`，frame64 `Clear`；`Frames=100`；`trace-default-result.json` 记录 pack sha `d85ab13a…`、exit 0、`shutdownClean=true`、`extUnloaded=true`）：

- `kind=config frame=1 gen=2 change=ScenarioChanged enabled=true rise=100 fade=420 peakPercent=45 peakExtra=450 maxIntensity=1500 strengthScale=1000 ... referenceIntensity=1000`：真实从最终合并 INI 读取默认值。
- `kind=selection frame=21 rev=2 ... count=4 ids=0x…167,0x…16d,0x…16c,0x…166`；`kind=subject ... category=Vehicle/Infantry usable=true alive=true inPlayfield=false inLimbo=false cellMarked=true objectAlive=true cloakState=null fullyCloaked=null cloakedPrimary=false cloakedOrTransition=false invulnKind=none invulnActive=false shieldActive=null ... suppressed=false tracked=true errors=none`：真实生成只读读取成功（4 个选中对象：MTNK/FV 两载具、2 个 E1 步兵）。
- 27 条 `kind=apply` 全部 `status=Accepted ... readback=ok`，`readGen` 与 `receipt.Generation` 一致（generation 1..27）、`readCount=4`/`stateEntries` 与提交条目一致；条目数 4、`tint=0`、`tracked=4`、`suppressed=0`。默认配置下逐帧 `IntensityMilli`（四个对象相同；首个可见帧 `31` 对应 strength≈70）：`31 → 103 → 204 → 310 → 394 → 449(峰值) → 437 → 414 → 382 → 362 → 340 → 294 → 271 → 245 → 220 → 196 → 171 → 146 → 123 → 101 → 81 → 62 → 44 → 30 → 18 → 9 → 3`（frame22 tick=551282406 … frame53 tick=551282890）；随后 `kind=clear frame=54 tick=551282906 reason=pulse-finished status=Accepted generation=28 epoch=1 count=0 selected=4 tracked=4 readback=ok readGen=28 readEpoch=1 readActive=true readCount=0 stateEntries=none`。峰值 449 是约 15–16ms 帧采样间隔下最接近 100ms 的一帧（frame28 tick=551282500），纯公式在整 100ms 为 450；采样间隔导致部分中间帧未记录（如 449→437），不是跳过状态机推进。
- frame64 driver `Clear` → `kind=selection frame=65 rev=4 count=0 ids=none`（frame66 rev5 committed 空集）；之后无任何 apply；`kind=reset reason=destroy hadState=false`。

### 7.3 配置/生命周期分支

- `trace-disabled-markers.log`：`kind=config ... enabled=false`、`kind=state frame=1 active=false reason=disabled`；driver 仍成功选中 4 个对象（rev2/3），组件零 `kind=apply`；`kind=reset reason=destroy hadState=false`。
- `trace-invalid-markers.log`（`RiseMilliseconds=0`）：仅一条 `kind=config-error frame=1 gen=2 section=Mars.UI.SelectionHighlight key=RiseMilliseconds raw='0' reason=value 0 is outside the allowed range [1, 5000]` 与 `kind=state frame=1 active=false reason=config-error`；driver 选中成功但组件零 `kind=apply`，无半初始化。
- `trace-deselect-markers.log`（默认配置，frame30 `Clear` 在脉冲中途）：frame30 apply 强度 437（generation=8）；`kind=selection frame=31 rev=4 count=0` 后同帧 `kind=clear frame=31 tick=551416921 reason=selection-empty status=Accepted generation=9 epoch=1 count=0 selected=0 tracked=0 readback=ok readGen=9 readEpoch=1 readActive=true readCount=0 stateEntries=none`；随后无贡献。

### 7.4 真实像素证据（交换链 PPM）

为避免默认 450 的短脉冲在真实帧率下采样过少，使用**调优 INI 覆盖**验证像素：`Enabled=true, RiseMilliseconds=500, FadeMilliseconds=1500, PeakPercent=100, PeakExtraIntensity=1000, MaxIntensity=3000, StrengthScale=1000`（均合法且有文档）；driver `Replace` 于 frame20、`Clear` 于 frame110，`Frames=140`，`GameResolution=800x600`。同一可执行文件/同一 Mars 产品包+驱动包/同一 roster/同一驱动帧，仅 `Enabled` 为 true vs false 的对照运行（`pixels3-enabled-*`、`pixels3-disabled-*`，各 19 张 `VERA20K_UI_CAPTURE_DIR` 交换链 P6 PPM，由 `analyze_pixels.py` 逐像素比较）：

- 选中前 frame19、选中后尚未出现可见贡献的 frame24：两运行逐字节相同（所有 800×600×3 通道差 0）。
- 脉冲期间：真实像素提亮集中在被选中的 4 个单位（MTNK/FV/E1/E1）的绘制像素，差异为**正向增亮**（三通道有符号和为正；全帧 `signedSumAllChannels` 为正）。峰值采样 frame40：8,732 个像素任意通道差 ≥10（8,956 个像素任意通道有差），最大单通道差 +85，强变化像素平均有符号差 +44.465，强差异包围盒 `[124,0,409,225]`（仅战场区域，右侧栏无差异）。frame44 最大差 +99/均值 +55.751；frame48–72 最大差 +101、强变化像素均值 +55.7～+56.1；frame80 最大差 +99/均值 +55.669；frame90 +85/+46.983；frame100 +74/+38.471；frame106 +61/+31.076（回落期）。见 `pixels3-enabled-pixel-diff.json` 与三联图 `pixels3-enabled-peak-crop.png`（左=禁用对照、中=启用脉冲、右=绝对差×2）及 `pixels3-enabled-frame40-enabled.png`/`-disabled.png`。
- 取消选中后 frame112、frame125：两运行逐字节相同（所有通道差 0），证明清除后无残留高亮像素。
- 此像素实验同时验证了真实 `Apply` 的有效改动触发交换链重绘与 `Clear` 后恢复；它使用调优参数，不是默认时长下的像素逐帧匹配证明。

### 7.5 CoreCLR 真实加载

`coreclr-runs/coreclr-product.result.json`：使用打包后的 Mars CoreCLR 产品包单独在 f377 debug exe 上静音运行（`Backend=coreclr`）；引擎日志 `loaded oreo-pack:OreoPack.Mars.CoreClr 0.1.0 (abi 1.0, backend 2, components mars.ui.selection_highlight@1.0.0#1)`、`native extensions preflight: 1 runtime(s) planned, 1 loaded, capabilities 0x000000000000000e (active)`；组件日志 `register ... selectionAvailable=true presentationAvailable=true`、`kind=config frame=1 gen=2 ... enabled=true`、`kind=state frame=4 active=true selectionEpoch=1 revision=1`、`kind=selection ... count=0`、`kind=reset reason=destroy hadState=false`；exit 0、`shutdownClean=true`、`extUnloaded=true`（最终构建后重跑，包 SHA-256 `86206257…`）。**未运行** CoreCLR 带选中驱动的完整脉冲/像素对照（NativeAOT 已覆盖驱动+像素）；CoreCLR 与 NativeAOT 在选中下的行为一致性未验证。

## 8. 已知限制与未验证项（如实声明）

1. **加性亮度近似**：C5 不提供原始逐绘制亮度，`PeakPercent`/`MaxIntensity` 只按文档参考日光 1000 归一化；对暗/超亮对象的逐对象缩放或跳过未实现。需要 C5 暴露原始亮度（或逐绘制钩子）才能与参考完全一致。
2. **建筑附带动画**：无独立动画目标；`ApplyToBuildingAnims=true`（默认）时建筑本体与可继承动画面共用同一贡献，其它动画不受影响；`ApplyToBuildingAnims=false` 时保守地整个建筑类别不提亮以免动画继承，无法做到“本体提亮但动画关闭”的独立组合（§2.6）。未做建筑本体/动画的真实像素证据（fixture 选中对象为载具/步兵）。
3. **激活态抑制未做真实场景证明**：真实 trace 证明 cloaked/invuln/shield 生成读取可执行且在未激活对象上返回 `cloakState=null`/`invulnKind=none`/`shieldActive=null`、`suppressed=false`；未在真实游戏内触发隐形过渡、铁幕或护盾来观察 `suppressed=true`/零叠加（fixture 未提供激活手段）。抑制公式与开关映射由 42 项纯检查覆盖；读取失败时保守抑制的策略仅代码审查，未在真实宿主注入失败。
4. **类别覆盖**：真实证据仅覆盖 `Vehicle`（MTNK/FV）与 `Infantry`（E1）；`Aircraft`/`Building` 分支与各自开关的纯映射有检查，但未真实选中飞机/建筑做像素证明。`ApplyToInfantry=false` 等类别过滤未单独做真实运行（由纯契约检查覆盖）。
5. **取消选中清除**：默认配置 trace（脉冲已完成）与调优像素对照（frame110 取消→frame112/125 差 0）证明清除；单对象从多选中移除、对象死亡/转换/同槽复用未在真实引擎单独触发；依赖 C5 按稳定 subject 清理与每帧全量替换。
6. **场景切换/读档重置**：代码在 epoch 变化、失活、`OnScenarioStart/End/Destroy` 均重置/清除；真实 probe 仅经历启动、单场景与运行结束 `OnDestroy`，未做真实换图/读档过程中脉冲中途重置的测量。
7. **永久光照/哈希/回放**：实现只调用 C5 本地面孔、不写模拟；未对真实权威 state hash 或回放字节做前后对比测量（C5 设计上仅本地呈现）。
8. **CoreCLR 完整脉冲**：见 §7.5。
9. **像素证据范围**：仅 800x600 隐藏窗口、调优参数、一组 4 个选中对象；未验证其它分辨率/默认时长下逐帧像素与参考实现对齐，也未验证其它地图/帧率。

## 9. 排错

- 无高亮：确认物理节名是 `[Oreo.Extensions.Mars.UI.SelectionHighlight]` 并位于引擎最终合并层（rules/map 覆盖），不是只写在独立 `Mars.UI.*` INI；查 `[SEL-HL] kind=config` 是否出现及 `enabled` 是否为 true；查 `kind=config-error` 的 key/raw/reason；查 `kind=state active=false reason=...`；确认 `selectionAvailable=true presentationAvailable=true`、`referenceIntensity` 与 `MaxIntensity` 是否使参考日光下已无叠加空间。
- 有 trace 无像素：确认选中对象在相机视野内且未被遮挡/空白图标；`kind=apply` 是否 `status=Accepted readback=ok`；`entries` 中 `IntensityMilli` 是否 >0；`MaxIntensity<=1000` 或 `PeakPercent=0`/`PeakExtraIntensity=0` 会得到零额外量。注意 `InPlayfield` 可能是 false 但 `CellMarked=true` 才是可用。
- 选中后立刻消失/被抑制：查 `kind=subject` 的 `cloakedOrTransition/forceShieldOrShield/ironCurtain` 与 `errors`；读取失败会保守抑制。
- 高亮不退：查 `kind=apply/clear` 与 `tick` 是否推进（本地毫秒时钟）；`Epoch`/`Active` 变化或场景回调应触发 `kind=clear`/`kind=reset`；建筑动画继承见 §2.6。
- 亮度观感与旧版不同：当前是加性亮度千分位（1000=一个完整单位），使用参考日光 1000 计算；不是每对象原始亮度缩放；属 §8.1 已声明偏差。

## 10. 验收清单与实际状态

| 验收项 | 状态 |
|---|---|
| 1. 纯公式测试（0/半程/峰值/回落/完成/上限/暗/超亮/自定义） | 既有 `UI.CoreChecks` 覆盖；新增 42 项覆盖 C5 映射/类别/INI→tracker→contract/抑制开关；通过 |
| 2. 步兵/SHP载具/建筑、Voxel载具/飞机、建筑动画真实局部提亮；类别开关 | 部分：真实像素证明 MTNK/FV（载具）与 E1（步兵）提亮；飞机/建筑/建筑动画未真实验证；类别过滤纯检查通过 |
| 3. 隐形/过渡、护盾、铁幕按开关不叠加；关闭开关可叠加 | 仅纯检查覆盖公式/开关；真实场景未触发激活抑制状态（§8.3） |
| 4. 取消选中/销毁/转换/复用不误重绘；无残留；场景切换/读档重置 | 部分：取消选中后零像素差；销毁 `OnDestroy`/失活/epoch 代码路径存在；单对象移除/转换/换图读档未真实验证 |
| 5. 永久亮度缓存不改写；模拟 hash/回放不变；NativeAOT/CoreCLR 一致 | 设计上纯本地 C5；未做真实 hash/回放测量；CoreCLR 仅加载/配置，未跑完整脉冲对照 |
| 6. 峰值/回落/取消后像素证据 + 持续帧纯本地 + 文档状态更新 | 部分通过：调优参数下像素峰值/回落/取消零差已取得；默认参数仅 trace 曲线；文档已按实际状态更新，未宣称完整验收 |
