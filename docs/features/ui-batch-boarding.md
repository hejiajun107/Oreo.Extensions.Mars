# 批量上车（Batch Boarding）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID | `mars.ui.batch_boarding` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`） |
| 来源 | **新功能（非移植）**；长按/拖圆/自动分配均为 Mars 新设计 |
| 当前状态 | **已接线，部分验证（NativeAOT 真实静音客户端；实际登车已观测）**：真实组件 `mars.ui.batch_boarding@1.0.0#1` 已登记 manifest；真实手势观察→长按捕获→拖圆共享预览→C7 容量查询→Planner→C8 `EnterTarget` 提交→`Executed`→**单位实际进入货舱（`actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`，frame 123）**已证（单机单人 E1→FV，合法 Size-diamond 坐标的测试夹具）。**2026-12-27 C9 闭环：已确认圆形范围按真实屏幕坐标命中未选中的载具并完成实际登车。** 引擎/扩展 SDK 新增只读 `LocalScreenPick`（ABI 1.0 `@248`，capability bit 6）；Mars 以释放时的屏幕圆形筛选候选载具（仍经 C7 容量/类别/CanEnterTransport 过滤与 Planner），无需先把 FV 框选进选区。NativeAOT 真实静音客户端（仅选 E1×2，FV 从未被选中）：`screen-pick hits=2 entries=365@1200,242,own;359@1260,272,own` → `resolve rangeIds=365,359 source=circle` → `plan carriers=1 assignments=1` → `EnterTarget` → `actorInside=true insideTransportId=359 cargoCount=1 rosterIds=364`（frame 136）。仍有边界：通用长按拖圆触发（非仅悬停/进入载具意图）；多车/多类型/联机/回放未验证；旧宿主/无快照时回退选中快照；详见 §7.3–§7.4 |
| INI 节 | 物理 `[Oreo.Extensions.Mars.UI.BatchBoarding]`（逻辑 `Mars.UI.BatchBoarding`） |

> 这是新玩法：首批真实链路已接入并取得静音客户端证据，但存在重要简化边界（见 §7）；下文未实现部分仍是设计/评审项，不是已验收行为。

## 1. 目标体验

玩家先用原版框选选中己方一队单位（通常为可上车的步兵）；随后对“进入载具”发起一次长按并拖动，以长按落点为圆心、指针到圆心距离为半径拉出一个屏幕圆形范围。松开时，Mars 把选中的单位自动分配给该圆形范围内可装载乘客且仍有空位的载具，均衡利用各车载客容量，而不是只上最近的一辆或第一辆。短按/普通点击完全保持原版行为。

## 2. 拟议交互流程

1. **前置条件**：`Enabled=true`，本地玩家已有选中单位，且引擎确认指针正对可进入载具的目标/进入载具意图。如何从 Oreo 输入/光标识别这一意图是待评审接口（需求 C6）。
2. **短按路径**：在 `LongPressMilliseconds` 之前释放且未进入批量模式：Mars 不消费、不延迟、不改变原版“进入这辆车”的点击语义。
3. **长按进入**：按住达到阈值后进入批量模式；此时冻结一份选中单位快照（只含己方、存活、在图上、可移动且未在 Limbo 的单位），冻结拖拽原点。快照与冻结避免拖拽中选中变化导致同一次手势结果不确定。
4. **拖动范围**：指针移动超过 `DragDeadzonePixels` 后形成以拖拽原点（长按落点）为圆心、指针到原点欧氏距离为半径的**屏幕圆形范围**（半径 `floor(sqrt(dx²+dy²))` 像素，与死区判定 `dx²+dy² > deadzone²` 等价）；`ShowRangePreview=true` 时仅用本地覆盖层绘制圆形预览——半透明 `PreviewFillColor` 圆盘 + `PreviewBorderColor` 圆环，圆心为按下点，半径随指针增大/缩小（拖回死区内则回到 Ready、隐藏预览），不写模拟状态。
5. **释放提交**：超过长按阈值且位移超过死区的释放才提交一次批量分配。
6. **取消**：未达到长按阈值（原版短按，不产生批量命令）；达到长按但位移未超死区的释放不提交任何上车命令；`CancelOnRightClick=true` 时右键按下中止并清除预览，不提交命令；指针离开可用战场/菜单/暂停等失去活跃界面时中止。取消/无效输入零命令。
7. **反馈**：当前草案只要求清除预览并提交/忽略；是否显示成功/失败计数提示不在最小验收范围，若加入需另行 INI 配置和说明书更新。

> 触发点尚未最终裁定：用户语义是“在原版点某辆车准备进入的意图上长按”，而具体是 hover 载具、按下进入命令、还是扩展 HUD 的进入载具入口，需要引擎提供可识别的触发信号后固化。未确认前不得用监听普通地图点击的权宜实现冒充该语义。

## 3. 范围与候选载具（拟议规则）

- 范围是**屏幕空间圆形**（圆心=长按落点，半径=指针到圆心距离）；候选载具必须满足：己方（`OwnCarriersOnly=true`；否则由引擎按允许的上车关系判定）、存活/在图上/不在 Limbo、属于允许的类别开关、被引擎判定为可装载乘客（需求 C7）、当前乘客数 < 最大乘客容量（只考虑剩余空位）。
- **圆形成员判定**：`UiPixelCircle.Contains(x, y)` 计算 `(x-cx)² + (y-cy)² <= r²`（边界含）；提交意图 `BoardingCommitIntent.ScreenCircle` 携带该圆。**C9 `LocalScreenPick`（引擎主线程快照）** 给出本帧所有可被战术框选候选的稳定 ID、已绘制锚点的帧像素坐标与是否本方可命令：Mars 逐个用释放圆的 `Contains` 筛选（`OwnCarriersOnly=true` 时还要求 owned），然后照原样执行 C7 容量/类别/可接纳查询与分配器。**无需先选中载具**。命中以对象的画锚点（`round((painted_anchor或pose.screen - round(camera)) * zoom)`）落在圆内为准，与框选同源坐标；不是像素级精灵遮罩。
- 类别映射（草案）：`IncludeGroundCarriers` 对应地面载具、`IncludeAirCarriers` 对应空中载具、`IncludeNavalCarriers` 对应水面/两栖载具、`IncludeBuildingCarriers=false` 默认排除建筑类载具。Oreo 类型分类与布尔开关的最终映射必须在实现时按引擎分类枚举写清并更新本文，不得凭显示名称猜测。
- 屏幕命中：**以对象已绘制锚点（真实投影坐标：`unit_motion.painted_anchor` 优先，否则 `pose.screen - visual_lift`，按 `(world - round(camera)) * zoom` 转成帧像素并四舍五入）落在释放圆内为准**；候选集合是 C9 快照按引擎 `tactical_band_preflight_entity_encounter_order`（框选同一套可选中资格与绘制顺序）列出的对象。边界含在圆上（`<= r²`）。不按选中集合、不按像素遮罩，也不是整屏任意对象扫描。宿主不支持 C9 时才退回释放时选中快照（`source=selection-fallback`）。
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

> **历史快照说明（2026-12-27 00:03 更新）**：本节及 §7.1 中“Executed 后未登车 / `Enter→Guard`”的旧结论来自坐标越界的探针夹具（(21..26,20) 不在该地图 Size-diamond 内）。**已由 §7.2 纠正**：改用合法坐标后 NativeAOT 真实静音客户端已观测到 **`actorInside=true ... cargoCount=1 rosterIds=364` 的实际登车**；根因是夹具而非引擎/Mars 缺陷。其余“范围/意图/多场景”边界仍以 §7.2 末尾清单为准。

**已接线，部分验证（NativeAOT 真实静音客户端；CoreCLR 已加载注册/读配置）。** 真实组件 `UI/Features/BatchBoardingComponent.cs`：C1 读物理节 `[Oreo.Extensions.Mars.UI.BatchBoarding]`；`OnRegister` 用 `ExtensionContext.LocalGestures.Subscribe()` 观察原始指针流；左键 Down 且有本地选中时进入 `BatchBoardingSession`，到达长按阈值后冻结己方单位快照；共享覆盖层（由 UnitFilterBar 的同一 `ExtensionUi` 树承载，避免双 Pump 争用）显示圆形范围预览（两个 Mars 自有 256×256 直通 RGBA 纹理：半透明圆盘 `mars_circle_fill.png` + 圆环 `mars_circle_ring.png`，由 `tools/generate_ui_assets.py` 生成，按圆的外接正方形 1:1 铺放并用 Tint 着色）并调用 `LocalGestures.TryCapture()`；右键/外部失焦按配置取消并 `Release()`；有效释放产出 `BoardingCommitIntent`（含圆形范围 `ScreenCircle`：圆心、半径）。释放后重置原选中，并用 **C9 `LocalScreenPick` 只读快照按圆几何筛选候选**（旧宿主/快照不可用才退回原版选中快照），用 `Techno.PassengerCargoCapacity/Count`、`ObjectType.CategoryValue/Naval/...` 等 C7 只读数据构造 `BoardingCarrierSlot`，由 `BatchBoardingPlanner` 产出分配，并以 `ExtensionPlayerCommands.SubmitEnterTarget(unit, carrier)` 提交通用玩家命令；轮询 `TryPoll` 终态并回读乘客/载具货舱。所有写操作只走 C3/C8 公开 API，不读私有内存、不直接改模拟。

- **已证（NativeAOT 静音 debug 客户端 pack `f7c3c8f9…`/`14089196…` 等，`artifacts/probes/board-readback2-20261226-201831`）**：
  - 手势观察收到真实 Move/Down/Move/Up；长按阈值 50ms 时进入 Dragging，`TryCapture` 返回 `status=Ok captured=true button=Left`；引擎日志 `stock gesture cancelled for managed capture`；之后捕获态 move/up `consumed=true captured=true`（原版不再接收）；短按（5000ms 阈值或普通点击）保持 Pressing→Idle、不捕获、不提交。
  - 覆盖层真实拖框预览 `200,180,28,16 → 200,180,40,25`（旧矩形阶段；`instances` 11→16、释放后 11）；释放产出 `commit-intent rect=200,180,40,25 frozen=358,359,364,365`。
   - **2026-12-27 圆形更新**：`BoardingGestureResult.PreviewCircle` / `DragCircle`、`BoardingSessionUpdate.PreviewCircle`、`BoardingCommitIntent.ScreenCircle`（`UiPixelCircle(CenterX,CenterY,Radius)`）；`circle=200,180,47`（起点 200,180，指针 240,205，floor(sqrt(40²+25²))=47）。日志前缀 `kind=preview circle=cx,cy,r` / `kind=commit-intent circle=cx,cy,r`。
  - 重置后 C7 真实读取：`candidate id=359 kind=ground free=1 detail=category=Vehicle naval=false capacity=1 count=0`；Planner `mode=BalancedRoundRobin frozen=4 carriers=1 assignments=1 unassigned=358,359,365`；C8 `submit actor=364 carrier=359 accepted=true sequence=1 status=Ok`；下一帧 `outcome sequence=1 kindValue=Executed action=1 executed=true commandFrame=47`，引擎日志 `[PLAYER-CMD] executed frame=47`。
- **未闭合/重要边界**：
  1. **Executed ≠ 已登车**：`enter-readback` 在 `Executed` 后连续轮询到 `start+120` 仍为 `actorInside=false insideTransportId=null cargoCount=0 capacity=1 roster=0`，随后 `enter-readback-timeout`。即只证明“读取容量—规划—提交权威玩家命令并获得执行回执”，**没有证明单位最终进入货舱**；需排查测试单位位置/可移动性/路径/股票 Enter 任务时序或条件，再改验收口径，不得写成“批量上车完成”。
  2. **范围筛选（C9 前为简化，现已闭环）**：**2026-12-27 已新增引擎只读 `LocalScreenPick`（C9）+ Mars 圆形筛选**，候选来自真实投影坐标，不再取本地选中快照为准；仅在旧宿主/快照不可用/非活跃时退回选中快照。**历史（C9 前）**：用户只选中步兵 E1 时长按拖圆，日志 `resolve rangeIds=365,364`、`plan carriers=0 assignments=0`——当时候选来自选中集合，不是拖圆手势失效。
  3. **触发语义简化（仍存在）**：无“对进入载具意图长按”的公开输入信号；当前是选中任意己方对象后任意左键长按拖圆，非仅悬停/点击载具；达阈值即捕获会取消原版进行中的拖动/点击（frame35-36），这与“短按保持原版”一致，但原版在按住未达阈值前的拖动仍同时可见（观察模式），需评审接受度或增加更早意图门控。
  4. **规划真实性**：`CanEnterTransport` 回调已接 Planner，但本轮 `carriers=1` 只有一个候选，未观测到真实 `CanEnter=false` 被跳过、真实多载具容量分配、加载 `FillFirst`/`BalancedRoundRobin` 在真实客户端的差异、真实拒绝回执/上限/去重/联机双端/replay/save；`OwnCarriersOnly`、建筑载具、盟友/空军/海军分支未真实验证。
  5. **输入/预览范围**：本轮合成指针仅为 `-SPAWN` 测试驱动；真实 OS 鼠标/可见窗口未验；`PreviewFillColor` RGBA 用 `mars_white.png` 染色，覆盖层实例数证明存在像素但未做独立 PPM 差值统计；右击取消/外部失焦未在真实探针注入。
- **仍待评审**：是否把“选中快照”旧降级路径保留为显式开关（当前仅在 C9 不可用时静默退回）；~~股票 Enter 任务为何未在 120 帧内实际登车~~（已查明为夹具坐标越界，见 §7.2；合法坐标下 frame 123 已实际登车）；是否需要“进入载具意图”信号；是否在到达前允许普通点击/取消；UI 反馈（进度/成功/失败）是否需 INI 配置与说明书扩展。

## 8. 前置能力（见 `docs/sdk-capabilities.md`）

| 需求 | 用途 |
|---|---|
| C1 全局功能 INI | `[Mars.UI.BatchBoarding]` 读取、校验与场景重载 |
| C2 本地选中查询 | 手势开始时冻结己方选中单位快照及稳定顺序 |
| C6 通用指针手势输入路由 | 引擎向扩展提供按下/按住计时/移动/释放/取消及坐标；阈值/死区/拖圆/原版短按让位由 Mars 实现 |
| C7 通用对象/类型只读属性与关系 | 读取对象货舱乘客稳定列表、已载/剩余容量、类型类别/`Passengers`/`SizeLimit` 与通用可接纳谓词；不是批量上车专用查询 API |
| C8 通用玩家命令通道（UI 可发起且权威复制） | 复用既有玩家进车/对象任务命令的有界、有序、去重、回执与双端复制；Mars 只产出分配建议并提交通用命令，不造专用协议，不直接用未复制的模块内部 `AddPassenger` 冒充 |
| C4 基础覆盖层绘制（已部分具备） | 范围预览的圆形填充/圆环；可复用现有 UiSubmit，但事件输入不足见 C6 |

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

> **历史记录（已被 §7.2 纠正）**：以下“未能区分 CanDock/room 条件 / 没有证明实际登车”的阶段结论在合法 Size-diamond 坐标复验后已推翻——`CanDock` 实际是 `Roger`、`room=true`；未登车的原因是编队坐标在 Size-diamond 外导致目标格 `Dummy` → `Can_Enter_Cell=7` → 寻路失败 → Guard 覆盖。保留此节作为诊断过程，不代表当前状态。


- **证据**：`artifacts/probes/board-progress-20261226-203653`（NativeAOT 静音，真实帧）：`enter-readback` 在 `Executed` 后读取：frame 98 `mission=Enter, actorCell=21,20, actorXYZ=5504,5248,0`；frame 100 `mission=Guard`；frame 102 `mission=Move`；frame 104 `mission=Guard`。`board-clear`（在 frame47 清空选中，避免 `-SPAWN` 驱动的后续合成 Move/click 覆盖）仍是 frame48 `mission=Enter` → frame50 `mission=Guard`。两个用例里 cargoCount 始终 0、actorInside=false、actor 的位置 5504,5248 没变。
- **引擎代码核对**：`sim/world/world_commands.rs::apply_player_command_record` 对 `PLAYER_ACTION_ENTER_TARGET` 的实际动作是 `Command::MegaMission { mission: Enter, destination: Entity(target), … }` 通过 `apply_megamission_command`（经 `queue_megamission`）应用到实体；**`Executed` 是此应用成功，不是单位已进入货舱**。`sim/mission/enter.rs::mission_enter`：每次派发向 `Contacts[0]` 或 `ArchiveTarget` 发 `RadioMessage::CanDock`，只有 `RadioResponse::Roger` 才会继续存档/装载；否则发 `BREAK` 并 `enter_idle_mode`，这解释 `Enter→Guard`。`sim/radio/receive.rs::unit_docking` 在 transport 正在移动/NavCom 或 `transport_has_room=false` 等条件下直接 `Negatory`；`transport_has_room` 还检查乘客 `size`、运输 `size_limit`、`BySize=`。**本轮未能在真实探针里区分是哪一条 CanDock/room/Docking 条件拒绝**（需要引擎诊断日志或公开只读 room/result 查询；当前 Mars 只读 `PassengerCargoCapacity/Count` 仅是上限/已载人数，不等于 `transport_has_room` 的尺寸/BySize 规则）。
- **额外宿主风险**：尝试把回读窗口扩到 900 帧/长跑时，`board-long900-20261226-203458` 与 `board-late-gesture-20261226-204219` 的 `-SPAWN` 运行以 exit 101 结束，Rust panic `src/sim/entity_store.rs:1369 read of the objects of a presentation copy of the world: read the presentation frame's records instead`，栈在 `app/input/dispatch/selection.rs:178`（合成指针驱动的选择分发）而非 Mars 回读帧本身；包内随后干净卸载失败/退出不 clean。此为合成测试路径 + 引擎快照只读访问权限问题，未在正常无合成驱动流程验证；已将回读改为保持 120 帧上限等待引擎/评审确认后再扩时长，避免在生产路径经常态读触发该风险。**该 panic 是 run 失败，不能当作 Mars 功能成功证据。**
- **结论更新**：仍只可声称“C7 读容量 + Planner + C8 EnterTarget 被接受并执行 + Executed 回执”；**没有证明乘客实际登车**。当前优先级建议：先请求/实现公开的船坞准入只读诊断（`CanDock`/`transport_has_room` 的逐对结果与原因）或 engine 侧对 `MissionType::Enter` 同场景诊断，再改 Mars 的候选筛选（例如只对实际可装载的 size/BySize 匹配者下单）。


### 7.2 2026-12-26 实测更新：根因是测试夹具坐标越界，实际登车已观测

**先行结论修正**：§7.1 记录的 “`Enter→Guard` 两帧内、`Executed` 后未登车” 不是引擎缺陷或 Mars 命令错误，而是**探针夹具问题**。旧夹具把编队放在 `(21..26,20)` 等格；这些格在该地图分配的 Size-diamond (`Size=0,0,74,82` → 只分配 `x+y>74 && |x−y|<74 && x+y<=238`) 之外，`native_cell_identity` 返回 `Dummy`、`inPlayfield=false`。引擎按正确规则回复目标格 `Can_Enter_Cell=7` → `foot_find_path target_answer=7 destination=goal=(6016,5248)` 且 `outcome=Err(Native)` → `finish_find_path_failure` → `mission_queue_exact(Guard, commence=0)` → Guard 覆盖 Enter。`CanDock` 实际回复 `Roger`、`room=true`、同 zone、transport 静止，均正常；**不是 “C7 capacity 不够” 或引擎寻路 bug**。

**引擎侧改动（Oreo `feature-sharpext` 分支提交 `5208198`，已推送到 `origin/feature-sharpext`；仅 `src/app/local_gesture.rs`，17 行）**：
- `-SPAWN` 测试专用合成指针驱动 `probe_input` 现在在 `SimHost::is_lent()`（模拟线程借出 live runtime）时直接 `return` 且不消耗 STEP；真实窗口事件本来就被 `held_window_events` 暂存到 tick 返回后重放，合成驱动原先没有这个守卫，在 lent 期间读 `runtime()` 拿到 detached presentation copy（entity store 为空），触发 `entity_store.rs:1369 check_attached` debug panic（exit 101）。加守卫后同一长跑（`board-lentguard`，`GestureProbeStartFrame=251`、800 帧、`ClearFrame=400`）**exit 0、clean、0 panic**。
- 新增 `VERA20K_GESTURE_PROBE_LONG_ONLY=1` 测试开关（仅 `-SPAWN` 且设置了 `VERA20K_GESTURE_PROBE_START_FRAME` 时生效；Mars `tools/run-muted-probe.ps1 -GestureLongOnly` 会转发），让长按证据使用 step 0..5（move/down/moves/up），跳过 C6 的尾随短点击 step 6..8。此前长按后 Mars 恢复原始选中，尾随 synthetic 短点击（start+18..20）被原版当成 Move 命令，把单位和载具一起拖走（旧有效坐标 run 中 frame 66 后 `mission=Move`，carrier 从 (53,48) 开始移动）；long-only 消除这一测试污染。普通启动、未设该变量的 C6 `short-passthrough` 行为不变。
- 另把 `mission_queue_exact` 等函数加的 `#[track_caller]` 与临时 `MARS-DIAG` 日志都已在提交前回滚，**没有进入 `5208198`**；仅保留上述守卫与开关。最终 engine exe `I:\vera\Oreo\target\owned-worktrees\f377168b919a7d89\debug\vera20k.exe`（`e898706800c9940ea8d96cf155e54a98235b96704e13e660e90592fbb567e031`，146,126,336 B，mtime 2026-12-26 23:58:26）。

**Mars 侧改动**：`tools/run-muted-probe.ps1` 增加 `-GestureLongOnly` 开关（设置并清理 `VERA20K_GESTURE_PROBE_LONG_ONLY`）。注意探针脚本本身不选坐标，取决于调用者通过 `-AppendMapIni` 传入的 `[Units]`/`[Infantry]` roster。

**有效的真实静音客户端证据（NativeAOT pack 仍为 `8d8be2a3…`，无新 pack 变更；配置 `LongPressMilliseconds=50`；`SelectFrame=22`、`ClearFrame=0` 不提前清选中）**：
- 夹具（都在 Size-diamond 内；全部 `inPlayfield=true`）：MTNK (48,48)、FV(53,48)、HTK(54,48)、SHAD(55,48)、BFRT(56,48)、APOC(49,50)；E1(50,48)、E1(51,48)、E2(50,50)、Neutral E1(57,48)。稳定 ID 仍是 166/16c/16d/167 等（对应旧夹具同序类型）。
- `artifacts/probes/run-board-boarded-final2-20261226-235941`（`board-boarded-final2-*`）：exit 0 / clean shutdown / ext unloaded / 0 panics。
  - `capture frame=36 status=Ok captured=true`；`commit-intent frame=45 rect=200,180,40,25 frozen=358,359,364,365`；`resolve frame=47 rangeIds=359,365,364,358`；`candidate id=359 kind=ground free=1 capacity=1 count=0`；`plan assignments=1`；`submit actor=364 carrier=359 accepted=true sequence=1`；`outcome frame=48 Executed executed=true commandFrame=47`；
  - **`enter-readback frame=123 sequence=1 actor=364 carrier=359 actorInside=true insideTransportId=359 cargoCount=1 capacity=1 roster=1 rosterIds=364 mission=Enter actorCell=53,48 carrierCell=53,48 actorXYZ=13632,12480,416`**。
  - 即真实单位从 (50,48) 沿路径走到载具 (53,48) 并进入货舱（FV 唯一座位 cargo 0→1，roster 出现 364；`insideTransportId=359`）。
- 前一轮 `board-validcoords3-20261226-231606`（使用了带临时诊断的 exe `d1ddb7c3…`，坐标同上，ClearFrame=48）：同样 `frame 124 actorInside=true insideTransportId=359 cargoCount=1 capacity=1 roster=1 rosterIds=364`，且 `mission=Enter` 从 frame 49 持续到 124（`actor 50,48 → 51,48 → 52,48 → 53,48`）；该 run 的 `runDir`/日志保留作根因诊断链（MARS-DIAG 日志含 `target_answer=0/outcome=Ok(())` 对比旧夹具 `Dummy/target_answer=7/Err(Native)`）。**最终 exe 证据以 `e8987068…` 的 board-boarded-final2 为准**。
- 对照：旧坐标 `board-diag5`（exe `d1ddb7c3…`）：`foot entry query id=364 cell=Dummy ... nav_com=Some(Object{id:359})`、`foot_find_path target_answer=7 goal=(6016,5248) outcome=Err(Native)`、`finish_find_path_failure`、`mission_queue_exact Guard commence=0` → `mission=Guard`；确认是夹具越界。

**仍有限（不因登车成功而消失）**：
1. **范围筛选（历史，已在 §7.4 升级）**：2026-12-26 时因公开 SDK 无相机/投影，候选降级为释放时原版选中快照（`resolve fresh=false fallback=true`）——该限制已被 2026-12-27 C9 `LocalScreenPick` 打破；保留此条仅说明旧证据。
2. **触发语义**：无“进入载具意图”输入信号；任意有选中时的左键长按都会捕获。
3. 仅验证了单机单人/一个真实 E1→FV 座位（capacity 1）；多载具真实编队、`BalancedRoundRobin` 对比 `FillFirst`、部分 `CanEnter=false` 跳过、真实拒绝回执、`OwnCarriersOnly`、建筑/空军/海军载具、多类型（E2 等）、联机双端/回放/存读档、右键取消/失焦、可见窗口真实鼠标与 CoreCLR 手势/命令/像素均未真实验证。
4. 证据使用 `-SPAWN` 隐藏窗口 + 测试专用合成指针开关（长按路径）；真实 OS 鼠标/可见窗口仍需人工体验验收。`-GestureLongOnly` 仅用于本探针，默认原版短按让位行为仍由前序 C6/短按测试覆盖。

**一句话**：真实客户端已证明“长按拖框→捕获→预览→C7 容量→Planner→C8 EnterTarget→Executed→单位实际登车（FV cargo 1/1，roster 364）”；根因误判已澄清（旧夹具坐标在 Size-diamond 外）；剩余限制仍是范围/意图/多场景联机未验。

### 7.3 2026-12-27 圆形范围预览更新与证据

- **改动（Mars 工作树）**：
  - `UI/Core/UiPixelCircle.cs` 新增纯几何 `UiPixelCircle(CenterX, CenterY, Radius)`：`Bounds` 为圆的外接正方 `(cx-r, cy-r, 2r+1, 2r+1)`，`Contains(x,y)` 判 `(x-cx)²+(y-cy)² <= r²`（边界包含），`FromDrag(originX,originY,currentX,currentY)` 半径=`floor(sqrt(dx²+dy²))`（与 `ExceedsDeadzone` 完全等价）。
  - `UI/Core/BatchBoardingGesture.cs`：`PreviewRect` → `PreviewCircle`，`DragRect` → `DragCircle`；状态机计时/相位/提交判定不变，输出为圆心=长按落点、半径=指针距离。`UI/Core/BatchBoardingSession.cs`：`BoardingCommitIntent.ScreenRect` → `ScreenCircle`，`BoardingSessionUpdate.PreviewRect` → `PreviewCircle`，释放提交时记录最终圆。
  - `UI/Features/BatchBoardingComponent.cs`：日志与共享预览改用圆；`kind=preview circle=cx,cy,r`、`kind=commit-intent circle=cx,cy,r`、`kind=resolve ... circle=cx,cy,r`。
  - `UI/Features/UnitFilterBarComponent.cs` 的预览层：原来的 1 个实底矩形填充 + 4 条矩形边节点（共 5 个）改为 **2 个 Image 节点**——`mars.overlay.preview.fill`（圆盘 `mars_circle_fill.png`）与 `mars.overlay.preview.ring`（圆环 `mars_circle_ring.png`），`Rect` 为圆的外接正方，`Tint` 取 `PreviewFillColor` / `PreviewBorderColor`。两个纹理是 Mars 自有 GPL 素材（`tools/generate_ui_assets.py` 生成，256×256 白底直通 RGBA alpha mask，边缘抗锯齿），不是零售素材。日志 `nodes=199` 是实际创建的 Image 节点总数（原 202 少 3 个边/填充节点；非预览态仍是这个树），UnitFilterBar 面板与九宫格帧池未变。
  - 单位选择栏 `UnitFilterBarCore.BottomMargin` 默认 0→**56**（Oreo C4 `UiScreenInfo` 给整窗 1920×1080 未扣底栏；默认 UI 缩放 InGameUiScale 167% 时命令栏条带约 53px），详见 `ui-unit-filter-bar.md` §2.1/§3。`docs/ini/mars.example.ini` 同步 `BottomMargin=56`。测试 74→**75 passed**（新增 `UiPixelCircle` floor sqrt / 边界包含 / 外接正方 / 反向拖动检查，更新手势/会话/INI 驱动既有断言为圆）。
- **真实客户端静音探针（NativeAOT，pack `086ad994e301ed68f01ca84c41251f06be0235db571e23e5a0b01f68a7d204bb`，2,082,304 B；debug exe `e8987068…`；2560×1440 隐藏窗口；`run-circle-probe-20261227-024139`，exit 0 / clean / unloaded / 0 panic / 3 PPM）**：
  - 日志：`phase frame=35 advance phase=Dragging preview=200,180,13` → `capture status=Ok captured=true` → `preview frame=36 circle=200,180,32` → `frame=43 circle=200,180,47` → `commit-intent frame=45 circle=200,180,47 frozen=358,359,364,365` → `resolve frame=47 rangeIds=359,365,364,358 circle=200,180,47` → `plan carriers=1 assignments=1`；`ui overlay applied ... nodes=199 runs=8 instances=39`（预览中，两圆节点）/ `instances=37`（释放后隐藏圆节点）。
  - **逐像素验证（`capture/ui_capture_t36_f36.ppm` 圆 r=32；`t44` 圆 r=47；`t46` 为预览消失后的对照）**：两帧预览区域相对 t46 的变化 masked 全部落在对应 `dx²+dy²<=r²` 内——r=32 时圆内 3,209 像素全变、`>r+1` 外 820 像素 0 变；r=47 时圆内 6,921 全变、`>r+1` 外 1,816 像素 0 变。水平行穿过圆心：r=32 时 dy=0 恰 65 像素（-32..+32），dy=16 时 57 像素（±28，理论弦半 27.7）；r=47 时 dy=0 恰 95 像素（-47..+47），dy=23 时 83 像素（±41，理论弦半 41.0）——**圆形一致**。r=47 行剖面中心像素 `(30,84,137)`（半透明填充叠底），dx=45,46 处 `(225,228,233)`（圆环白边 tint 192 alpha），dx=47 回到填充、dx=48 起底图——**填充盘 + 圆环边框均在，外接正方内的四角不绘制**（正方形会有的角上没有变化）。
- **真实可见窗口 1920×1080（非静音，用户手动）日志观察**：
  - `run-visible-acceptance-20261227-014222` 用户实测：Frame 523 `phase=Dragging preview=975,242,8,14 frozen=364,365`（E1 两名）→ `commit-intent rect ... frozen=364,365` → `resolve rangeIds=365,364` → `plan carriers=0 assignments=0 unassigned=364,365`（因为当时 FV 没有在选中里）；另有 `ui click slot=2 group=MTNK handles=5 status=Accepted`（C3 成功仅保留 MTNK 组）。同一窗口 `run-visible-acceptance-20261227-013804` 有两次 `kind=click slot=1 group=BFRT ... Accepted` / `slot=2 group=HTK ... Accepted` 和 SelectionHighlight `apply` 556 次。**说明矩形/圆形手势、选中筛选、面板点击在真实 OS 鼠标下都已被触发**。
  - 圆形预览 + BottomMargin 的可见窗口 `run-visible-circle-20261227-024249`（1920×1080，PID 65192，pack `086ad994…`）运行中；等待用户实际手指复验。静音的逐像素圆证明见上。
- **CoreCLR 口径（按用户 2026-12-27 指示）**：以 NativeAOT 为主；CoreCLR 与 NativeAOT 共享同一份 C# 组件代码，不改逻辑。此前“CoreCLR 仅加载/读配置”只是**没单独再测**，不是功能需分别实现；CoreCLR pack 已随本次重新构建。**不再独立驱动 CoreCLR 交互**。


### 7.4 2026-12-27 C9 闭环：LocalScreenPick 只读屏幕快照 + 圆形范围真实命中与登车

- **问题与方案**：此前圆形几何只在 Mars 手势/预览/意图中生效，候选载具仍取释放时的选中快照（SDK 无相机/投影）。本次经用户授权（“如果要改 sdk 和引擎你也能去改，把这套功能做闭环”）新增**通用只读 C9 能力 `LocalScreenPick`**，不叫 Mars 名，其他扩展也可用：
  - **引擎 Oreo（交接时未提交）**：`specs/abi/native-abi.v1.json` 追加 `OreoHostApi.LocalScreenPick@248`（248→256 字节，capability bit 6 `LocalScreenPickV1 = 64UL`）；新 wire 结构 `OreoLocalScreenPickInfo`（24B：Revision/Epoch/Count/Flags）与 `OreoLocalScreenPickEntry`（24B：Subject u64@0、ScreenX i32@8、ScreenY i32@12、Flags u32@16、Reserved u32@20）；常量 `OreoLocalScreenPick`：`SchemaVersion=1`、`InfoActive=1`、`InfoTruncated=2`、`EntryOwned=1`、`MaxEntries=2048`。`tools/abi_gen/abi_gen.py` 支持新字段（`LocalScreenPick` alias）。新增 `src/util/ext_local_screen_pick.rs`（有界线程安全 mailbox：publish 只在内容/active/truncated 变化时 bump revision；scope 切换 bump epoch；`register_runtime/unregister_runtime/snapshot/teardown`；3 个单测）与 `src/app/local_screen_pick.rs`（`sync(state)` 每帧在 `App::render_frame` 中 `ext_ui::render_frame` 之后、`local_selection::sync` 之后运行；`teardown()` 挂到 `app::state::reset_scenario_exit_runtime` 与 `app::in_game` 的匹配清理处）。`sim::ext_native.rs`：`host_local_screen_pick(ctx,out_info,out_entries,capacity)`（sizing→copy 协议，负值为拒绝；null info=-1、未授权=-4）；host 表设置 `Some(host_local_screen_pick)`、capability 包含 `HOST_CAPABILITY_LOCAL_SCREEN_PICK_V1=64`；三个加载/卸载路径注册/注销 token；新增模块 `pub mod ext_local_screen_pick` 与 `pub(crate) mod local_screen_pick`。
  - **快照语义**：只读，不写模拟/哈希/存档/联机。active 门控同 `ext_ui::overlay_active`（replay/watcher/pause/menu/modal/outcome/shell 均 inactive 空表）；lent tick 时保持上一快照。候选列表来自引擎的 `tactical_band_preflight_entity_encounter_order`（与框选相同的可选中资格、可见性/本地方身份、绘制顺序与 2048 上限，截断时 `InfoTruncated` 置位）；锚点取 `unit_motion.painted_anchor(id)`（存在时）否则 `pose.screen - visual_lift`，再 `round((anchor - round(camera)) * zoom)` 得到帧像素坐标（与 `LocalGestureEvent.X/Y` 同一坐标空间；与渲染 `batch_shader` 的 `world - camera.camera_pos` 后 `* zoom` 像素一致）。`ENTRY_OWNED` 由 `sim.control_projection().can_order(entity.owner())` 标记（与框选 owner 门控同源）。
  - **SDK（vera 仓内 Oreo.Extensions.Sharp）**：新增 `extensions/src/Oreo.Extensions.Sdk/LocalScreenPick.cs`（`ExtensionContext.LocalScreenPick`、`ExtensionLocalScreenPick`、`LocalScreenPickSnapshot`、`LocalScreenPickEntry`；guard 要求非空 host、`StructSize >= 256`、ABI major 1、`OreoHostCapabilities.LocalScreenPickV1`、非空回调；旧 248 host 不会读 ≥248 区域；`TryGetSnapshot` 做 sizing→copy 三次重试，inactive=成功空快照）；`tests/LocalScreenPickTests/` 新增 34 项自检（通过）；并更新旧 248/232/192 尺寸断言为 256（`PlayerCommandTests` 105/105、`LocalGestureTests` 237/237、`LocalPresentationTests` 123/123、`LocalSelectionTests` 67/67、`FeatureConfigEpochTests` 53/53）。
  - **Mars 组件 `UI/Features/BatchBoardingComponent.cs`**：`TryResolvePending` 在释放后读取 `ctx.LocalScreenPick.TryGetSnapshot`；active 时遍历 `Entries`：`releaseCircle.Contains(entry.ScreenX, entry.ScreenY)`（边界含）且当 `OwnCarriersOnly=true` 时 `entry.Owned` → `rangeIds`（顺序保持 encounter order），日志 `kind=screen-pick frame=.. count=.. truncated=false revision=.. epoch=.. circle=cx,cy,r hits=N entries=id@x,y,own;...` 与 `kind=resolve ... source=circle screenHost=true screenRead=true screenActive=true screenCount=.. fallback=false`。随后原 `TryReadCarrier`（类别开关/容量/未满/可装载）、C7 `CanEnterTransport`、Planner（稳定升序、均衡/填满）与 C8 `EnterTarget` 提交/结果/回读不变。老宿主或不活跃/读取失败：`source=selection-fallback`、`fallback=true`，沿用原选中快照，不崩溃。
  - **真实 NativeAOT 静音客户端闭环证据**（`artifacts/probes/run-c9-final-closedloop-20261227-050333`；debug exe SHA-256 `778fa2fc0ba436e290ede17db5d8aec06b343125febb963fc6df0584c1d403a5`、pack `7f361806d66420221d7400127cc685bc3e9be23c8a1e5b5e351e9ff25f194964` 2,101,248 B；2560×1440；`-SelIds 16c,16d -SelectFrame 22` 即**只选了 E1 364、365，FV 359 从未被选中**；`-GestureProbeStartFrame 30 -GestureLongOnly -GestureOriginX 1230 -GestureOriginY 255 -Frames 155`；exit 0、shutdown clean、2 runtime unloaded、0 panic、3 PPM）：
    - `kind=gesture ... Down button=Left x=1230 y=255 eventFrame=31`（真实合成坐标改为落点 1230,255，Rust `local_gesture.rs` 新增 -SPAWN-only `VERA20K_GESTURE_PROBE_ORIGIN_X/Y` 支持，默认仍是 200,180；`tools/run-muted-probe.ps1 -GestureOriginX/-GestureOriginY` 透传；注意日志里的 `gesture probe step` 行由引擎 `oreo_ext_gesture` target 输出）。
    - `preview frame=36 circle=1230,255,32` → `preview frame=43 circle=1230,255,47` → `commit-intent frame=45 circle=1230,255,47 frozen=364,365 baselineRevision=3`
    - `kind=screen-pick frame=46 active=true count=11 truncated=false revision=20 epoch=1 circle=1230,255,47 hits=2 entries=365@1200,242,own;359@1260,272,own`（11 个候选中只筛出 2 个：E1 365 和 **没有被选中的 FV 359**；其他候选如 364@1080,182 等均在圆外或候选外）
    - `kind=resolve frame=46 rangeIds=365,359 circle=1230,255,47 source=circle screenHost=true screenRead=true screenActive=true screenCount=11 revision=3 phase=Committed fresh=false fallback=false`
    - `kind=candidate frame=46 id=359 kind=ground free=1 detail=category=Vehicle naval=false capacity=1 count=0`
    - `kind=plan frame=46 mode=BalancedRoundRobin frozen=2 carriers=1 assignments=1 unassigned=365`
    - `kind=submit frame=46 actor=364 carrier=359 carrierKind=ground accepted=true sequence=1 status=Ok detail=0`
    - `kind=outcome frame=47 n=1 sequence=1 kindValue=Executed action=1 status=Ok refusal=None executed=true commandFrame=46`
    - `kind=enter-readback frame=136 sequence=1 actor=364 carrier=359 actorInside=true insideTransportId=359 cargoCount=1 capacity=1 roster=1 rosterIds=364 mission=Enter actorCell=53,48 carrierCell=53,48 actorXYZ=13760,12352,416`
    - **结论**：仅选 E1、未选 FV，释放圆按真实投影坐标命中 FV（359），容量 1 筛掉 E1 365 作为载具候选，分配 E1 364 进入 FV，最终真实登车成功。C9 闭环成立（单机单人单 FV/单容量、NativeAOT 主路线）。圆形仍严格是屏幕圆形；`OwnCarriersOnly=false` 时所有候选中非 owned 也会作为候选但后续由 C7/CanEnterTransport 权威判定，不保证可进入（本测 OwnCarriersOnly=true）。
  - **负例（`run-c9-smallcircle-negative-20261227-050008`）**：落点 1200,242（E1 365 上）拖到 1240,267 → `circle=1200,242,47`；`screen-pick hits=1 entries=365@1200,242,own`（不命中 FV 359@1260,272：距离 sqrt(60²+30²)=67>47）；`resolve rangeIds=365`；`plan carriers=0 assignments=0 unassigned=364,365`，无 `submit` 日志 → **圆外载具不入候选、无候选不提交**。
  - **定位/排错要点**：探针的默认合成指针落点是 200,180，而 2560×1440 的隐藏窗口单位投影在 x≈900–1500、y≈120–400；若落点远离单位，C9 正常返回 11 个候选但 `hits=0`（已见 `c9-circle-screentest`，不是 C9 失效）。使用 `-GestureOriginX/-GestureOriginY` 把落点设到单位附近（1230,255）即可命中。屏幕锚点随单位移动/相机平移/缩放实时更新（每帧 snapshot revision 变化）。
- **文档同步**：SDK `specs/abi/native-abi.v1.json` / lock（append-only；234 ids、54 structs 计数随本次生成）、`specs/abi/README.md` 新增 C9 节、`specs/abi/abi-1.x-compatibility-matrix.md` 新增 C9 兼容性表；Oreo `.agents/skills/_shared/handoff.md` 更新；Mars 本说明书 §7.4；`docs/sdk-capabilities.md` 扩展 C9；`README.md`、`docs/release/status.md`、评审 `I:\vera\specs\oreo-csharp-stage-review-2026-12-19.md` §28.18。**仓库：Mars（origin/main）、Oreo（feature-sharpext）、vera 仓（main，共享 Oreo.Extensions.Sharp）——提交/推送状态见 status.md 最终段。**
- **仍未验证/诚实边界**：C9 cap 2048 只测了 11 个候选（未填满/未测截断的像素层）；多车容量竞争/多类型/多种载具、空圆、OWN/C7 各类拒收、联机/回放/观察者、暂停/读档作用域、CoreCLR（按用户“以 NativeAOT 为主”不另测）未跑；`OwnCarriersOnly=false` 非己方逻辑未真机测；通用长按触发（非仅载具意图）未改；旧宿主选中快照降级路径未在本轮重新真机跑（逻辑保留）。旧可见窗口已被关闭，不再作为验收对局。
- **复验方式**：用 `tools/run-muted-probe.ps1 -ExePath <新 debug exe> -Tag <tag> -Frames 155 -SelIds '16c,16d' -GestureProbeStartFrame 30 -GestureLongOnly -GestureOriginX 1230 -GestureOriginY 255 -ConfigIni <BatchBoarding Enabled=true LongPressMilliseconds=50> -AppendMapIni <fixture>`；或直接运行可见窗口，手动只框选两名 E1 不选 FV，长按拖圆把 FV 圈入。预期 `source=circle ... fallback=false ... hits`、`assignments=1`、`actorInside=true`。
