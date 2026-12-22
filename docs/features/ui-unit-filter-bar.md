# 单位选择栏（Unit Filter Bar）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID | `mars.ui.unit_filter_bar` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`） |
| 来源 | 行为复刻：`F:/work/DP-Extension/DPExtension-Dionysus/Projects/Extension.UI/` 的 `UnitFilterPanel.cs`、`UnitFilterButton.cs`、`UnitGroup.cs` 及 `UIRoot.cs` 的挂载/清理顺序 |
| 当前状态 | **纯规则内核、展示状态模型、cameo 来源解析与对应 INI 加载器已实现并通过独立检查；官方功能级 INI 宿主通道/真实素材探测加载/绘制/选中/引擎未接线，游戏内不可用、未验证；manifest 未登记组件** |
| INI 节 | `[Mars.UI.UnitFilterBar]` |

> 本文只记录目标行为、INI 契约与验收条件，不表示 Oreo 已具备实现所需渲染/选择能力。前置能力见第 7 节。

## 1. 功能概览

当玩家选中己方多个不同类型的单位时，在战场视口左下方显示一个 cameo 图标网格（默认 3×3）。每种可分组类型占一格；点击某格只保留当前选中里属于该分组的己方单位，其他己方单位取消选中。界面仅改变本地选中/显示状态，不改权威游戏模拟。

它复刻的是“单位过滤栏”，不是替换原版侧边建造栏，也不新增生产能力。

## 2. 参考行为（默认参数下的原实现）

### 2.1 位置与布局

- 视口 `view = UiViewport.View`（战场可见区域）左侧，底部对齐：
  - `GridWidth = Columns*CellWidth + (Columns-1)*CellGap`，参考值 `3*60 + 2*2 = 184`
  - `GridHeight = Rows*CellHeight + (Rows-1)*CellGap`，参考值 `3*48 + 2*2 = 148`
  - `TotalWidth = GridWidth + 2*BorderWidth`，默认 `200`
  - `TotalHeight = GridHeight + 2*BorderWidth`，默认 `164`
  - `X = view.X + LeftOffset`，`Y = view.Y + view.Height - TotalHeight - BottomMargin`，默认贴视口左下。
- 单元按行优先排列，从边框内沿 `(X+BorderWidth, Y+BorderWidth)` 开始，每格尺寸 `CellWidth×CellHeight`，间距 `CellGap`。
- 面板先铺 `BackgroundColor` 实心底，再画九宫格边框素材 `FrameAsset`，最后画各格子 cameo；容量不足且 `ShowEmptySlots=true` 时，空格画纯黑底。
- 边框是参考实现的 `uiext.pcx` 九宫格切片：四角原尺寸、边条按方向平铺/延展、中心不画；Oreo 适配层必须遵守对应素材的透明色/切片规则，不能假定通用 UI 框架自带该素材。

### 2.2 扫描与分组

1. 按引擎提供的当前本地选中顺序（参考：`ObjectClass.CurrentObjects`）扫描；空对象、非 Techno、`Owner != 本地玩家`、类型为空的对象跳过。
2. 每个类型的最终 rules 配置：
   - `HideInsignificant=true` 且该类型 `Insignificant` 为真 → 不显示；
   - `HideDontScore=true` 且该类型 `DontScore` 为真 → 不显示；
   - 分组键取该类型 rules 中的 `GroupAs`；未配置/为空时回退为该类型自己的 ID（Ares 语义）。同一分组键只占一格，首次遇到的类型决定该格用哪个类型的图标。
3. 直到填满 `Columns*Rows` 个分组或扫描完选中集合。参考实现上限为 9 格；本契约要求 `Columns*Rows <= 9`。
4. 默认布局顺序是选中集合中分组**首次出现顺序**；参考实现用排序后的分组键集合仅判断“是否需要重建”，并不把按钮改成字典序。若 Oreo 侧选中顺序不稳定，适配层必须提供等价稳定顺序并在落地时补充说明，不得随机换位。
5. 分组键列表变化才重建按钮；单个类型读取异常被隔离，不拖垮其他格子；重建失败不提交“已重建”状态，下一帧可重试。

### 2.3 Cameo 解析顺序

参考 `UnitFilterButton` 对非空格按以下优先级取图，成功即止：

1. 定位 art 节：最终 rules `[类型ID] Image=`，缺省为类型 ID 本身。
2. 最终 art 中该节 `CameoPCX=` 指定的 PCX（按源图尺寸 1:1，通常 60×48，带透明色）。
3. art 中 `Cameo=` 指定的 SHP（名字无后缀时补 `.shp`），使用游戏 cameo 调色板绘制。
4. 引擎类型字段已解析的 `CameoFile` 对应 SHP。
5. Mars `MissingCameoAsset`（默认 `uinocameo.pcx`）占位图。
6. 引擎默认 missing cameo SHP。
7. 仍失败则画纯黑。

选中提示：若当前选中里仍有属于该格 `GroupKey` 的 Techno（按分组键而非类型指针比较），且 `HighlightSelectedGroups=true`，在该格矩形画 `HighlightColor` 边框（参考默认 RGB `255,255,100` 亮黄）。

### 2.4 点击过滤

1. 空格或无效格点击无操作。
2. 点击有效格时先快照当前选中集合，再遍历：仅处理 `Owner == 本地玩家` 的 Techno；空类型或分组键不等于被点格 `GroupKey` 的己方对象执行本地 `Deselect`；同组全部保留；其他玩家/中立对象不参与也不调用 `Deselect`。
3. 原实现只操作本地选中，不广播网络事件、不改模拟状态。Oreo 版必须由引擎公开的本地选中操作完成（需求 C3），不能用直接修改模拟成员冒充。
4. 场景初始化/切换时清空按类型 ID/ART 节的缓存并清理面板，使地图 INI 覆盖下一次重新生效。

## 3. INI 设置（严格纯加载器已实现并检查；官方运行时源未接线）

布尔接受 `true/false`、`yes/no`、`1/0`（ASCII 不区分大小写，首尾空白忽略）；整数为 invariant 十进制；颜色为 `R,G,B` 十进制 0..255。缺节/缺键/空值取默认；字符串键存在但为空保留显式空语义（`FrameAsset=` 禁用边框，`MissingCameoAsset=` 跳占位）；未知键忽略以允许前向兼容。`UI/Config/UiSettingsLoader.cs` 的 `LoadUnitFilterBar(IMarsIniSource)` 已按本表逐键解析并做最终校验；非法值抛 `MarsConfigException`（含节/键/原值/原因），跨键 `Columns*Rows>9` 以键 `Columns/Rows` 报错。调用方捕获后一次性记录并禁用本功能，不构建半成品面板、不静默截断。当前只有纯加载器/模板解析验证，尚无 Oreo 宿主提供的功能级最终 INI 源接线，运行时不会读取这些设置。

| 键 | 类型 | 默认值 | 合法范围/取值 | 语义 |
|---|---|---|---|---|
| `Enabled` | bool | `true` | INI 布尔 | 本功能总开关；`false` 时完全不建面板、不挂输入 |
| `Columns` | int | `3` | 1..9，且 `Columns*Rows <= 9` | 网格列数 |
| `Rows` | int | `3` | 1..9，且 `Columns*Rows <= 9` | 网格行数；容量上限=乘积 |
| `CellWidth` | int | `60` | 16..256 | 单格宽（像素） |
| `CellHeight` | int | `48` | 16..256 | 单格高（像素） |
| `CellGap` | int | `2` | 0..64 | 相邻格间距（像素） |
| `BorderWidth` | int | `8` | 0..64 | 九宫格边框边宽；0 时不画边框 |
| `FrameAsset` | string | `uiext.pcx` | 非空资源名；空串=禁用边框 | 边框素材；缺失时记录一次并降级为无边框，不崩 |
| `LeftOffset` | int | `0` | -4096..4096 | 相对视口左缘水平偏移（右为正） |
| `BottomMargin` | int | `0` | 0..4096 | 距视口底的额外上移量（像素） |
| `ShowEmptySlots` | bool | `true` | INI 布尔 | 分组不足容量时是否以黑色空格保留布局 |
| `HideInsignificant` | bool | `true` | INI 布尔 | 类型最终 rules `Insignificant=true` 时隐藏该分组 |
| `HideDontScore` | bool | `true` | INI 布尔 | 类型最终 rules `DontScore=true` 时隐藏该分组 |
| `BackgroundColor` | RGB | `0,0,0` | 三个 0..255 整数 | 面板底色/空格色 |
| `HighlightColor` | RGB | `255,255,100` | 三个 0..255 整数 | 仍在选中中的分组格边框色 |
| `HighlightSelectedGroups` | bool | `true` | INI 布尔 | 是否画选中分组边框 |
| `MissingCameoAsset` | string | `uinocameo.pcx` | 空串或资源名 | cameo 全部失败后的第一占位；空串直接落到引擎默认 missing cameo/黑底 |

示例见 [`docs/ini/mars.example.ini`](../ini/mars.example.ini) 的 `[Mars.UI.UnitFilterBar]` 节。

配置时机：应在场景规则/ART 就绪后读取并解析一次；地图/场景切换时重新读取/重建；不要在每帧重复读 INI。规则/ART 的最终值来源必须与引擎一致（含地图覆盖等），缓存随场景清理。

## 4. 确定性、联机与存档

- 单位选择/过滤是本地交互状态，不向模拟写对象、命令或随机数；不序列化进游戏存档或 state hash。
- 多端可有不同选中/UI显示，不构成同步状态分歧。禁止为了让 UI 过滤生效而向权威模拟发送删除/转换等替代命令。
- 图标、组键、顺序只依赖确定的最终规则/ART 与选中顺序，不依赖指针地址或未排序字典枚举。

## 5. 非目标

- 不改变原版侧栏建造页签/超武栏布局算法（参考项目的其他面板不属于本功能）。
- 不实现教程/帮助按钮、截屏缩放、搜索框、拖拽排序。
- 不将非己方单位纳入过滤操作。

## 6. 当前实现状态

**引擎功能未实现、未接线；纯规则内核与对应 INI 加载器已落地。** `UI/Core/UnitFilterBarCore.cs` 已实现配置范围校验、网格/面板布局公式、己方分组与隐藏规则、点击后应调用本地 `Deselect` 的己方句柄集合；`UI/Config/UiSettingsLoader.LoadUnitFilterBar` 已能把 `IMarsIniSource` 中本节全部键严格加载为已验证设置（模板默认、全键覆盖、非法值定位均通过检查）；`tests/UI.CoreChecks` 的布局/分组/过滤检查已通过。加载器尚不接官方宿主配置源，内核不读 INI、不绘制 cameo、不修改选中，也未注册组件。manifest `components` 为空；尚未宣称任何真实客户端像素/点击证据。

**展示层纯状态模型已落地。** `UI/Core/UnitFilterBarPresenter.cs` 复刻参考 `RebuildButtons` 的“是否需要重建”语义：`Refresh(selected)` 扫描新分组后仅比较**排序后的分组键集合**；集合相同返回 `false`、保留上次展示的按钮顺序与每格首见类型代表（即使新扫描的首次出现顺序或代表类型已不同）；集合增加/删除/替换返回 `true` 并以新扫描的显示顺序/代表整体替换；容量按 `Columns*Rows` 截断；`Reset()` 清空展示与上次键集合，场景清理后下一次刷新重新重建。构造时校验设置。`tests/UI.CoreChecks` 已覆盖首建/同集合保留/增删换键/Reset/容量截断/禁用。它不保存资源、不绘制、不做命中测试或选中过滤，空位补黑仍由适配层按 `ShowEmptySlots` 与布局决定。

**Cameo 来源决策已落地（尚未探测/加载真实素材）。** `UI/Core/UnitCameoResolver.cs` 实现第 2.3 节的纯优先级：`ResolveArtSection` 按类型 ID 取最终 rules `Image=`，缺省/空白回退 ID，类型 ID 缺失则跳过 art 来源；`NormalizeShpName` 对无 `.shp` 后缀（ASCII 不区分大小写）追加 `.shp`。`Resolve(metadata, MissingCameoAsset, canLoad)` 按 [CameoPCX PCX → art Cameo SHP → 引擎 CameoFile SHP → Mars MissingCameoAsset PCX → 引擎默认 missing SHP → 黑底] 逐级调用 `canLoad(来源,资源名)`，只有探测成功才采用；`MissingCameoAsset` 为空跳过 Mars 占位；引擎默认/黑底无资源名。解析器不访问文件/引擎资源、不加载绘制、不缓存；真实适配层需提供最终 rules/ART/类型字段、素材存在性与加载缓存（失败也缓存可回退），之后才可按结果绘制。`tests/UI.CoreChecks` 的 7 组 cameo 检查已验证全部优先级与回退顺序、Image/ID 回退、后缀归一、空串占位、空 TypeId 跳过 art。当前没有真实 PCX/SHP 像素证据。

## 7. 前置能力（见 `docs/sdk-capabilities.md`）

| 需求 | 用途 |
|---|---|
| C1 全局功能 INI | 读取 `[Mars.UI.UnitFilterBar]` 最终配置与校验 |
| C2 本地选中查询 | 稳定顺序读取己方选中单位、类型 ID、归属/存活等 |
| 类型/ART 元数据只读 | 最终 rules/art 的 `GroupAs`、`Insignificant`、`DontScore`、`Image`、`CameoPCX`、`Cameo`、`CameoFile` 及类型哈希/ID；不得读引擎私有内存 |
| C3 本地选中过滤 | 点击格保留同组己方对象、取消其他己方对象选中 |
| C4 通用 UI 素材访问与图像绘制原语 | 引擎仅需提供通用资源探测/加载访问与任意本地图片/纹理绘制；Cameo 优先级、九宫格切片/边框/颜色、选中黄框均由 Mars 实现。当前真实 VUI1 宿主只做实心/字形，没有该通用图像原语 |

## 8. 验收清单（待实现后执行）

1. 默认 3×3 面板位置/尺寸为 200×164，贴视口左下；改动 Columns/Rows/Cell*/Gap/Border/Offset 后布局按公式变化；非法值禁用并报错。
2. 选中己方混合编队：每分组一格；同 `GroupAs` 合并；`Insignificant`/`DontScore` 按开关隐藏；空格/不足 9 格行为符合 `ShowEmptySlots`。
3. Cameo 优先级逐一覆盖（PCX/SHP/CameoFile/占位/默认/黑），素材缺失不崩。
4. 点击有效格：同组己方全保留，其余己方被取消选中，非己方不变；空格无操作；选中边框随当前选择更新。
5. 切图/地图 INI 覆盖后缓存与按钮刷新；联机两个客户端点击只影响各自本地选中，权威模拟/哈希无变化。
6. NativeAOT 与 CoreCLR 后端都能加载并保持上述行为；真实客户端隐藏窗口下验证到像素/输入证据后再改状态为“已验证”。

## 9. 排错

- 无面板：先看 `Enabled`、是否加载到 `[Mars.UI.UnitFilterBar]` 节、是否配置校验失败被禁用；再看是否有己方选中对象，是否全被 `Insignificant`/`DontScore` 隐藏。
- 有格无图：依次检查 rules `Image`→art `CameoPCX`/`Cameo` 名、素材文件、调色板与占位配置。
- 点格未过滤：确认对象所有权判定、分组键、以及使用的是 C3 提供的本地选中操作而非只刷新绘制缓存。
