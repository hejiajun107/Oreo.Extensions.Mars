# 批量上车（Batch Boarding）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID | `mars.ui.batch_boarding` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`） |
| 来源 | **新功能（非移植）**；长按/拖框/自动分配均为 Mars 新设计 |
| 当前状态 | **已接线，部分验证（NativeAOT 真实静音客户端）**：真实组件 `mars.ui.batch_boarding@1.0.0#1` 已登记 manifest；真实手势观察→长按捕获→拖框共享预览→C7 容量查询→Planner→C8 `EnterTarget` 提交并收到 `Executed=true` 回执已验证；**但命令 Executed 不等于已登车（120 帧回读仍 actorInside=false/cargoCount=0），屏幕范围取原版选中快照而非几何交集**；详见 §7 |
| INI 节 | 物理 `[Oreo.Extensions.Mars.UI.BatchBoarding]`（逻辑 `Mars.UI.BatchBoarding`） |

> 这是新玩法：首批真实链路已接入并取得静音客户端证据，但存在重要简化边界（见 §7）；下文未实现部分仍是设计/评审项，不是已验收行为。

## 1. 目标体验

玩家先用原版框选选中己方一队单位（通常为可上车的步兵）；随后对“进入载具”发起一次长按并拖动，拉出一个屏幕范围矩形。松开时，Mars 把选中的单位自动分配给该矩形范围内可装载乘客且仍有空位的载具，均衡利用各车载客容量，而不是只上最近的一辆或第一辆。短按/普通点击完全保持原版行为。

## 2. 拟议交互流程

1. **前置条件**：`Enabled=true`，本地玩家已有选中单位，且引擎确认指针正对可进入载具的目标/进入载具意图。如何从 Oreo 输入/光标识别这一意图是待评审接口（需求 C6）。
2. **短按路径**：在 `LongPressMilliseconds` 之前释放且未进入批量模式：Mars 不消费、不延迟、不改变原版“进入这辆车”的点击语义。
3. **长按进入**：按住达到阈值后进入批量模式；此时冻结一份选中单位快照（只含己方、存活、在图上、可移动且未在 Limbo 的单位），冻结拖拽原点。快照与冻结避免拖拽中选中变化导致同一次手势结果不确定。
4. **拖动范围**：指针移动超过 `DragDeadzonePixels` 后形成从拖拽原点到指针当前位置的屏幕矩形；`ShowRangePreview=true` 时仅用本地覆盖层绘制预览框（`PreviewBorderColor` 边框 + 可选半透明 `PreviewFillColor` 填充），不写模拟状态。
5. **释放提交**：超过长按阈值且位移超过死区的释放才提交一次批量分配。
6. **取消**：未达到长按阈值（原版短按，不产生批量命令）；达到长按但位移未超死区的释放不提交任何上车命令；`CancelOnRightClick=true` 时右键按下中止并清除预览，不提交命令；指针离开可用战场/菜单/暂停等失去活跃界面时中止。取消/无效输入零命令。
7. **反馈**：当前草案只要求清除预览并提交/忽略；是否显示成功/失败计数提示不在最小验收范围，若加入需另行 INI 配置和说明书更新。

> 触发点尚未最终裁定：用户语义是“在原版点某辆车准备进入的意图上长按”，而具体是 hover 载具、按下进入命令、还是扩展 HUD 的进入载具入口，需要引擎提供可识别的触发信号后固化。未确认前不得用监听普通地图点击的权宜实现冒充该语义。

## 3. 范围与候选载具（拟议规则）

- 范围是**屏幕空间**矩形；候选载具必须满足：己方（`OwnCarriersOnly=true`；否则由引擎按允许的上车关系判定）、存活/在图上/不在 Limbo、属于允许的类别开关、被引擎判定为可装载乘客（需求 C7）、当前乘客数 < 最大乘客容量（只考虑剩余空位）。
- 类别映射（草案）：`IncludeGroundCarriers` 对应地面载具、`IncludeAirCarriers` 对应空中载具、`IncludeNavalCarriers` 对应水面/两栖载具、`IncludeBuildingCarriers=false` 默认排除建筑类载具。Oreo 类型分类与布尔开关的最终映射必须在实现时按引擎分类枚举写清并更新本文，不得凭显示名称猜测。
- 屏幕命中（待评审）：建议以载具在屏幕上的代表点（位置投影点/屏幕包围盒中心）落在矩形内为“范围里”；最终命中规则需与战术选中判定一致并经评审，不在本文假称已实现。
- 分配前必须尊重当前已上车乘客/已占用槽，只使用实际剩余容量；不得把正有乘客的载具当空车。

## 4. 自动分配算法（拟议，确定性）

输入：冻结的选中单位列表 `U`、范围候选载具列表 `V`、每车剩余可接纳容量与引擎的逐对可装载判定 `CanBoard(unit, carrier)`。

1. `U` 按稳定对象身份（建议升序对象句柄/ID）排序；`V` 同样按稳定身份升序排序。不得使用指针地址、未定义遍历顺序、时间戳或随机数。
2. `AllocationMode=BalancedRoundRobin`（默认）：维护每车剩余空位和轮转游标。按 `U` 顺序，对每个单位从游标开始循环尝试最多 `|V|` 辆车，选择第一辆“仍有空位且 `CanBoard` 为真”的车，分配它并把该车余量减 1，游标移到该车下一辆。找不到可接纳车辆则跳过该单位并计入未分配（不改单位状态）。
3. `AllocationMode=FillFirst`：对每个单位从 `V` 第一辆开始顺序选择第一辆有空位且可接纳的车；装满一辆再转下一辆。
4. 例（默认 BalancedRoundRobin）：选中 `u1..u6`，候选 `v1(空3), v2(空2), v3(空3)`，全部可接纳 → `u1→v1, u2→v2, u3→v3, u4→v1, u5→v2, u6→v3`，各车得到 2 人，余量 `v1=1,v2=0,v3=1`。相同输入必须每次得到同一映射；改变 `AllocationMode=FillFirst` 得 `u1→v1,u2→v1,u3→v1,u4→v2,u5→v2,u6→v3`。
5. 本功能只做**分配建议**并提交命令；不传送、不直接改乘客列表、不强制卸员、不改变载具指令。是否可进入仍由权威引擎在命令执行时判定；被拒的个别上车命令按引擎正常拒绝语义处理，不声称原子回滚。

## 5. INI 设置（严格纯加载器已实现并检查；官方运行时源未接线）

布尔接受 `true/false`、`yes/no`、`1/0`（ASCII 不区分大小写）；整数为 invariant 十进制；颜色为 `R,G,B,A` 四个 0..255 十进制通道；`AllocationMode` 只接受 `BalancedRoundRobin` 或 `FillFirst`（ASCII 不区分大小写，缺键默认前者）。缺节/缺键/空值取默认；未知键忽略以允许前向兼容。`UI/Config/UiSettingsLoader.cs` 的 `LoadBatchBoarding(IMarsIniSource)` 已按本表逐键严格解析并最终校验；任一失败抛 `MarsConfigException`（含节/键/原值/原因），调用方记录后在本场景禁用本功能，保持原版输入完全不受影响；不静默回退混合配置。当前只有纯加载器/模板解析验证，尚无 Oreo 宿主提供的功能级最终 INI 源接线，运行时不会读取这些设置。

| 键 | 类型 | 默认值 | 合法范围/取值 | 语义 |
|---|---|---|---|---|
| `Enabled` | bool | `true` | INI 布尔 | 总开关；`false` 不接管任何输入/不显示预览 |
| `LongPressMilliseconds` | int | `350` | 50..5000 | 按住达到该时长进入批量框选模式（新功能草案默认，待交互评审） |
| `DragDeadzonePixels` | int | `8` | 0..256 | 拖动小于等于该距离不提交批量映射；0 表示任何移动即开始范围 |
| `AllocationMode` | enum | `BalancedRoundRobin` | `BalancedRoundRobin` / `FillFirst` | 自动分配策略；非法值禁用报错 |
| `OwnCarriersOnly` | bool | `true` | INI 布尔 | 仅己方载具；`false` 时由引擎允许的追随者/盟友上车关系判定 |
| `IncludeGroundCarriers` | bool | `true` | INI 布尔 | 候选是否包含地面载具 |
| `IncludeAirCarriers` | bool | `true` | INI 布尔 | 候选是否包含空中载具 |
| `IncludeNavalCarriers` | bool | `true` | INI 布尔 | 候选是否包含水面/两栖载具 |
| `IncludeBuildingCarriers` | bool | `false` | INI 布尔 | 候选是否包含具备载客能力的建筑类载具（默认排除） |
| `ShowRangePreview` | bool | `true` | INI 布尔 | 拖动时是否显示本地范围预览 |
| `PreviewFillColor` | RGBA | `64,160,255,64` | 四个 0..255 整数 | 范围预览半透明填充色 |
| `PreviewBorderColor` | RGBA | `255,255,255,192` | 四个 0..255 整数 | 范围预览边框色 |
| `CancelOnRightClick` | bool | `true` | INI 布尔 | 批量模式中右键取消并清除预览；`false` 时右键不中止本模式但也不提交 |

示例见 [`docs/ini/mars.example.ini`](../ini/mars.example.ini) 的 `[Mars.UI.BatchBoarding]` 节。配置在场景/进局时解析（最终规则合并后）；手势开始时不得重读/改变策略；换图/退出清空手势与冻结快照。

## 6. 确定性、联机与存档

- 长按时长/拖动距离只是本地输入识别；不写入模拟，不依赖同步随机数，不作为联机时序判据。
- 真正影响游戏状态的是提交后的“单位 N 进入载具 M”命令序列：必须按稳定单位/载具身份排序、走 Oreo 权威且复制的玩家命令通道（需求 C8），远端用同一权威执行。Mars UI 不得在本地直接改乘客数组或调用未复制写接口。
- 回放/存档只包含已执行命令及其结果，不包含按压计时/预览；读档后无待处理手势/分配状态。若命令批次需要事务/序号语义，由 C8 的扩展命令契约定义并在实施时补入本文。
- 相同选中快照、候选集合、容量与配置必须得出相同映射；当前满员/不可接纳对象不参与，不产生随机公平性。

## 7. 当前实现状态、证据与待评审问题

**已接线，部分验证（NativeAOT 真实静音客户端；CoreCLR 已加载注册/读配置）。** 真实组件 `UI/Features/BatchBoardingComponent.cs`：C1 读物理节 `[Oreo.Extensions.Mars.UI.BatchBoarding]`；`OnRegister` 用 `ExtensionContext.LocalGestures.Subscribe()` 观察原始指针流；左键 Down 且有本地选中时进入 `BatchBoardingSession`，到达长按阈值后冻结己方单位快照；共享覆盖层（由 UnitFilterBar 的同一 `ExtensionUi` 树承载，避免双 Pump 争用）显示拖框预览并调用 `LocalGestures.TryCapture()`；右键/外部失焦按配置取消并 `Release()`；有效释放产出 `BoardingCommitIntent`。释放后重置原选中得到范围候选（**当前简化：用原版本地选中快照作为载具候选集合，公开 SDK 无相机/屏幕投影 API 做精确几何筛选**），用 `Techno.PassengerCargoCapacity/Count`、`ObjectType.CategoryValue/Naval/...` 等 C7 只读数据构造 `BoardingCarrierSlot`，由 `BatchBoardingPlanner` 产出分配，并以 `ExtensionPlayerCommands.SubmitEnterTarget(unit, carrier)` 提交通用玩家命令；轮询 `TryPoll` 终态并回读乘客/载具货舱。所有写操作只走 C3/C8 公开 API，不读私有内存、不直接改模拟。

- **已证（NativeAOT 静音 debug 客户端 pack `f7c3c8f9…`/`14089196…` 等，`artifacts/probes/board-readback2-20261226-201831`）**：
  - 手势观察收到真实 Move/Down/Move/Up；长按阈值 50ms 时进入 Dragging，`TryCapture` 返回 `status=Ok captured=true button=Left`；引擎日志 `stock gesture cancelled for managed capture`；之后捕获态 move/up `consumed=true captured=true`（原版不再接收）；短按（5000ms 阈值或普通点击）保持 Pressing→Idle、不捕获、不提交。
  - 覆盖层真实拖框预览 `200,180,28,16 → 200,180,40,25`（`instances` 11→16、释放后 11；PPM 帧已采集 `capture/` 但本轮未做独立逐像素断言）；释放产出 `commit-intent rect=200,180,40,25 frozen=358,359,364,365`。
  - 重置后 C7 真实读取：`candidate id=359 kind=ground free=1 detail=category=Vehicle naval=false capacity=1 count=0`；Planner `mode=BalancedRoundRobin frozen=4 carriers=1 assignments=1 unassigned=358,359,365`；C8 `submit actor=364 carrier=359 accepted=true sequence=1 status=Ok`；下一帧 `outcome sequence=1 kindValue=Executed action=1 executed=true commandFrame=47`，引擎日志 `[PLAYER-CMD] executed frame=47`。
- **未闭合/重要边界**：
  1. **Executed ≠ 已登车**：`enter-readback` 在 `Executed` 后连续轮询到 `start+120` 仍为 `actorInside=false insideTransportId=null cargoCount=0 capacity=1 roster=0`，随后 `enter-readback-timeout`。即只证明“读取容量—规划—提交权威玩家命令并获得执行回执”，**没有证明单位最终进入货舱**；需排查测试单位位置/可移动性/路径/股票 Enter 任务时序或条件，再改验收口径，不得写成“批量上车完成”。
  2. **范围筛选简化**：公开 SDK 的 World/Techno/House 全表面读取面没有客户端相机 origin、世界→屏幕投影或屏幕矩形查询；当前把释放时本地选中快照当作候选，而非按矩形几何扫描真实货舱并过滤。`OwnCarriersOnly` 未强制使用（候选来自本地选中）——属于通用 SDK 能力缺口（相机/投影/屏幕范围只读查询）。
  3. **触发语义简化**：无“对进入载具意图长按”的公开输入信号；当前是选中己方对象后任意左键长按拖框，非仅悬停/点击载具；达阈值即捕获会取消原版进行中的拖动/点击（frame35-36），这与“短按保持原版”一致，但原版在按住未达阈值前的拖动仍同时可见（观察模式），需评审接受度或增加更早意图门控。
  4. **规划真实性**：`CanEnterTransport` 回调已接 Planner，但本轮 `carriers=1` 只有一个候选，未观测到真实 `CanEnter=false` 被跳过、真实多载具容量分配、加载 `FillFirst`/`BalancedRoundRobin` 在真实客户端的差异、真实拒绝回执/上限/去重/联机双端/replay/save；`OwnCarriersOnly`、建筑载具、盟友/空军/海军分支未真实验证。
  5. **输入/预览范围**：本轮合成指针仅为 `-SPAWN` 测试驱动；真实 OS 鼠标/可见窗口未验；`PreviewFillColor` RGBA 用 `mars_white.png` 染色，覆盖层实例数证明存在像素但未做独立 PPM 差值统计；右击取消/外部失焦未在真实探针注入。
- **仍待评审**：公开的相机/投影或屏幕范围只读 API（供按矩形筛候选）；是否把当前“选中快照”临时方案保留为显式降级模式；股票 Enter 任务为何未在 120 帧内实际登车；是否需要“进入载具意图”信号；是否在到达前允许普通点击/取消；UI 反馈（进度/成功/失败）是否需 INI 配置与说明书扩展。

## 8. 前置能力（见 `docs/sdk-capabilities.md`）

| 需求 | 用途 |
|---|---|
| C1 全局功能 INI | `[Mars.UI.BatchBoarding]` 读取、校验与场景重载 |
| C2 本地选中查询 | 手势开始时冻结己方选中单位快照及稳定顺序 |
| C6 通用指针手势输入路由 | 引擎向扩展提供按下/按住计时/移动/释放/取消及坐标；阈值/死区/拖框/原版短按让位由 Mars 实现 |
| C7 通用对象/类型只读属性与关系 | 读取对象货舱乘客稳定列表、已载/剩余容量、类型类别/`Passengers`/`SizeLimit` 与通用可接纳谓词；不是批量上车专用查询 API |
| C8 通用玩家命令通道（UI 可发起且权威复制） | 复用既有玩家进车/对象任务命令的有界、有序、去重、回执与双端复制；Mars 只产出分配建议并提交通用命令，不造专用协议，不直接用未复制的模块内部 `AddPassenger` 冒充 |
| C4 基础覆盖层绘制（已部分具备） | 范围预览的矩形边框/半透明填充；可复用现有 UiSubmit，但事件输入不足见 C6 |

## 9. 验收清单（待实现后执行）

1. `Enabled=false` 或短按：与原版单击进入载具逐项对照一致，无 Mars 预览或命令。
2. 长按阈值边界、拖动死区、右键取消、离开战场/暂停取消：取消路径均零命令；预览不残留。
3. 候选正确排除非己方/关闭类别/已满/引擎判定不可装载/不在范围对象；多类别开关分别验证。
4. 容量/可接纳性组合下 `BalancedRoundRobin` 与 `FillFirst` 映射与确定性例子一致；输入顺序扰动经稳定排序后结果相同；测试含已有乘客、部分不可接纳与容量耗尽。
5. 同车容量与权威执行后乘客列表/最终状态在单机与真实双端 LAN（NativeAOT 与 CoreCLR 当 C8 支持时）一致；replay 复现同样权威结果。
6. 修改各 INI 键有可观测效果；非法值禁用且原版输入不受影响；专项说明书与最终键表同步。

## 10. 排错

- 长按无反应：确认 `Enabled`、配置校验、需求 C6 输入是否送达、是否在允许的进入载具意图上触发、长按是否达到阈值。
- 有预览但不派发：检查位移是否超过死区、是否右键取消、所选单位/范围载具是否全被可接纳性或容量过滤。
- 单机正常联机异常：立即按 C8 查命令是否经复制通道；任何仅本地改变乘客的路径都是错误实现，不能作为验收通过。


### 7.1 真机排查补充（2026-12-26 20:45）：Executed 后 mission 回到 Guard 的阶段性定位

- **证据**：`artifacts/probes/board-progress-20261226-203653`（NativeAOT 静音，真实帧）：`enter-readback` 在 `Executed` 后读取：frame 98 `mission=Enter, actorCell=21,20, actorXYZ=5504,5248,0`；frame 100 `mission=Guard`；frame 102 `mission=Move`；frame 104 `mission=Guard`。`board-clear`（在 frame47 清空选中，避免 `-SPAWN` 驱动的后续合成 Move/click 覆盖）仍是 frame48 `mission=Enter` → frame50 `mission=Guard`。两个用例里 cargoCount 始终 0、actorInside=false、actor 的位置 5504,5248 没变。
- **引擎代码核对**：`sim/world/world_commands.rs::apply_player_command_record` 对 `PLAYER_ACTION_ENTER_TARGET` 的实际动作是 `Command::MegaMission { mission: Enter, destination: Entity(target), … }` 通过 `apply_megamission_command`（经 `queue_megamission`）应用到实体；**`Executed` 是此应用成功，不是单位已进入货舱**。`sim/mission/enter.rs::mission_enter`：每次派发向 `Contacts[0]` 或 `ArchiveTarget` 发 `RadioMessage::CanDock`，只有 `RadioResponse::Roger` 才会继续存档/装载；否则发 `BREAK` 并 `enter_idle_mode`，这解释 `Enter→Guard`。`sim/radio/receive.rs::unit_docking` 在 transport 正在移动/NavCom 或 `transport_has_room=false` 等条件下直接 `Negatory`；`transport_has_room` 还检查乘客 `size`、运输 `size_limit`、`BySize=`。**本轮未能在真实探针里区分是哪一条 CanDock/room/Docking 条件拒绝**（需要引擎诊断日志或公开只读 room/result 查询；当前 Mars 只读 `PassengerCargoCapacity/Count` 仅是上限/已载人数，不等于 `transport_has_room` 的尺寸/BySize 规则）。
- **额外宿主风险**：尝试把回读窗口扩到 900 帧/长跑时，`board-long900-20261226-203458` 与 `board-late-gesture-20261226-204219` 的 `-SPAWN` 运行以 exit 101 结束，Rust panic `src/sim/entity_store.rs:1369 read of the objects of a presentation copy of the world: read the presentation frame's records instead`，栈在 `app/input/dispatch/selection.rs:178`（合成指针驱动的选择分发）而非 Mars 回读帧本身；包内随后干净卸载失败/退出不 clean。此为合成测试路径 + 引擎快照只读访问权限问题，未在正常无合成驱动流程验证；已将回读改为保持 120 帧上限等待引擎/评审确认后再扩时长，避免在生产路径经常态读触发该风险。**该 panic 是 run 失败，不能当作 Mars 功能成功证据。**
- **结论更新**：仍只可声称“C7 读容量 + Planner + C8 EnterTarget 被接受并执行 + Executed 回执”；**没有证明乘客实际登车**。当前优先级建议：先请求/实现公开的船坞准入只读诊断（`CanDock`/`transport_has_room` 的逐对结果与原因）或 engine 侧对 `MissionType::Enter` 同场景诊断，再改 Mars 的候选筛选（例如只对实际可装载的 size/BySize 匹配者下单）。
