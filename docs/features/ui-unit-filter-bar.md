# 单位选择栏（Unit Filter Bar）功能说明书

| 项目 | 内容 |
|---|---|
| 功能 ID | `mars.ui.unit_filter_bar` |
| 归属模块 | `UI`（`Oreo.Extensions.Mars.UI`） |
| 来源 | 行为复刻：`F:/work/DP-Extension/DPExtension-Dionysus/Projects/Extension.UI/` 的 `UnitFilterPanel.cs`、`UnitFilterButton.cs`、`UnitGroup.cs` 及 `UIRoot.cs` 的挂载/清理顺序 |
| 当前状态 | **已接线，部分验证**：真实组件 `mars.ui.unit_filter_bar@1.0.0#1` 已登记 NativeAOT/CoreCLR manifest；NativeAOT 真实静音客户端已验证配置/选择读取、真实零售 `uiext.pcx` 472×448 九宫格边框（1:1 中点裁剪，逐像素一致，§10）、cameo 图标 + Mars 自绘九宫格边框/回退 + 选中黄框像素、点击格调用 C3 本地 Remove；多分组点击/真实鼠标点击/CoreCLR 完整交互未验证，详见 §6、§10 |
| INI 节 | 物理 `[Oreo.Extensions.Mars.UI.UnitFilterBar]`（逻辑 `Mars.UI.UnitFilterBar`） |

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
  - `X = view.X + LeftOffset`，`Y = view.Y + view.Height - TotalHeight - BottomMargin`。Oreo 的 C4 `UiScreenInfo` 给出整窗尺寸，未扣除底部命令栏条带（默认 UI 缩放 167% 时约 53px），故默认 `BottomMargin=56` 以留出底栏，不再压住命令栏。
- 单元按行优先排列，从边框内沿 `(X+BorderWidth, Y+BorderWidth)` 开始，每格尺寸 `CellWidth×CellHeight`，间距 `CellGap`。
- 面板先铺 `BackgroundColor` 实心底，再画九宫格边框素材 `FrameAsset`，最后画各格子 cameo；容量不足且 `ShowEmptySlots=true` 时，空格画纯黑底。
- 边框是参考实现的 `uiext.pcx` 九宫格切片：四角原尺寸；**边条 1:1 采样、不拉伸**——源边条不短于目标跨度时取中点裁剪（`offset = (源跨度 - 目标跨度) / 2`，整数向下取整；真实素材 472×448、边宽 8、目标 200×164 时上/下边取源 x=144..327，左/右边取源 y=150..297），短于目标时从源边条起点平铺、最后一块按目标剩余长度裁剪；中心不画。Oreo 适配层必须遵守对应素材的透明色/切片规则，不能假定通用 UI 框架自带该素材。实现在 Mars 的 `NineSliceGeometry`（不是引擎功能）：`BorderWidth` 配置 0..64 默认为 8，同时被源素材半边与目标半边夹紧；平铺块数超过内部上限 `MaxTilesPerEdge=32` 时该边退回整条源边条拉伸（仅极端病态小图触发）。组件在预览层之前预分配 `4 + 4*32 = 132` 个不可交互 Image 节点作为节点池（总节点 202 个），按 `NineSliceGeometry` 输出顺序绑定 `Image/SourceRect/Rect/Visible`。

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
| `FrameAsset` | string | `uiext.pcx` | 非空资源名；空串=禁用边框 | 首选边框素材（默认指向用户本地提供的真实零售 `uiext.pcx`；不随仓库分发） |
| `FallbackFrameAsset` | string | `mars_frame.pcx` | 空串或资源名 | `FrameAsset` 未就绪（缺失/解码失败/不受支持）时的 Mars 自有 GPL 回退边框；空串=无回退；回退也未就绪时降级为无边框，不崩 |
| `LeftOffset` | int | `0` | -4096..4096 | 相对视口左缘水平偏移（右为正） |
| `BottomMargin` | int | `56` | 0..4096 | 距视口底的额外上移量（像素）；默认 56 用来让出 Oreo 底部命令栏条带（默认 UI 缩放 167% 约 53px；调大 UI 缩放时可相应加大，0 会压住底栏） |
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

**已接线，部分验证（NativeAOT 真实静音客户端有像素证据）。** 真实组件 `UI/Features/UnitFilterBarComponent.cs` 通过 `MarsFeatureIniSource`/`MarsFeatureConfigCache<UnitFilterBarSettings>` 读取物理节 `[Oreo.Extensions.Mars.UI.UnitFilterBar]`；在 `HookFrameEnd` 读 `ExtensionLocalSelection.TryGetSnapshot` 的选中单位，经 `Techno.TryReadTypeText` 取 `Id`/`Image`/`CameoPCX`/`Cameo`/`GroupAs`，用 `ObjectType.Insignificant/DontScore` 与 `UnitFilterBarCore`/`UnitFilterBarPresenter` 分组；用 `UiImage`（`mcvicon.shp` 等 cameo）、Mars 自有 `mars_white.png`（可染色纯底）+ `uiext.pcx`（`UI/Core/NineSliceGeometry.cs` 自绘九宫格）+ 1px 高亮边框绘制到扩展覆盖层；点击有效格调用 `ExtensionLocalSelection.Remove(己方非同行句柄)`。

- **已验证（NativeAOT 真实静音 debug 客户端，`artifacts/probes/unitbar-frame-20261226-200317`）**：组件注册/配置读取；选中 `0x167` 后 `groups=1 keys=AMCV`、`images=AMCV=mcvicon.shp`；宿主日志 `Art=uiext.pcx: local asset drawn at 24x24`（先请求后解析）与 `Art=mcvicon.shp: local asset drawn at 60x48`；PPM 选中前后左下角区域 **2,737 个像素变化**（含 cameo 图标 + 选中黄框 + 自绘九宫格面板），取消选择后该区域与选中前逐字节一致；覆盖层 `runs/instances` 随选中/取消变化（2→4 runs、11→25→19 instances）。
- **2026-12-27 可见窗口（真实 OS 鼠标、1920×1080、非静音）补充实测**：用户点左下角面板某格后日志 `kind=click slot=1 group=BFRT handles=3 status=Accepted sequence=2`，下一次选中快照变为只剩 `BFRT` 那 1 个对象（4→1）；另一 run 两次 `kind=click slot=2 group=HTK ... Accepted`（4 个混合组→仅 HTK 1 个）；`kind=click slot=2 group=MTNK handles=5 status=Accepted`。C3 Remove 的完整真实鼠标路径与后续选中集已实测。
- **仍未验证**：隐藏标记过滤的真实客户端像素；CoreCLR 按用户 2026-12-27 指示以 NativeAOT 为主、不再单测交互；`ApplyToBuilding...` 无关。
- **当前素材**：`FrameAsset` 默认 `uiext.pcx` 指向**用户本地提供的真实零售素材**（原件 472×448 24-bit 3-plane direct-RGB PCX，SHA-256 `4de0a93c…`；不随仓库分发，`.gitignore` 忽略 `assets/ui/uiext.pcx`）；`FallbackFrameAsset` 默认 `mars_frame.pcx` 是 Mars 自有 `tools/generate_ui_assets.py` 生成的 24×24 GPL 回退边框（边宽 8）；`MissingCameoAsset` 默认 `uinocameo.pcx` 为自有 60×48 占位；`mars_white.png` 是 8×8 可染色实底。配置可直接替换为其他真实素材名（宿主只解析本地资源名，不探路径）。真实素材的加载、切法、清理与许可边界详见 §10。
- **纯规则证据仍是底座**：`tests/UI.CoreChecks` 现为 75 项全过（新增真实 472×448 九宫格 1:1 中点裁剪与平铺上限检查、`UiPixelCircle` 圆形几何），覆盖分组/隐藏/点击目标/presenter/cameo 优先级/九宫格几何/严格 INI。

## 7. 前置能力（见 `docs/sdk-capabilities.md`）

| 需求 | 用途 |
|---|---|
| C1 全局功能 INI | 读取 `[Mars.UI.UnitFilterBar]` 最终配置与校验 |
| C2 本地选中查询 | 稳定顺序读取己方选中单位、类型 ID、归属/存活等 |
| 类型/ART 元数据只读 | 最终 rules/art 的 `GroupAs`、`Insignificant`、`DontScore`、`Image`、`CameoPCX`、`Cameo`、`CameoFile` 及类型哈希/ID；不得读引擎私有内存 |
| C3 本地选中过滤 | 点击格保留同组己方对象、取消其他己方对象选中 |
| C4 通用 UI 素材访问与图像绘制原语 | 引擎仅需提供通用资源探测/加载访问与任意本地图片/纹理绘制；Cameo 优先级、九宫格切片/边框/颜色、选中黄框均由 Mars 实现。当前真实 VUI1 宿主只做实心/字形，没有该通用图像原语 |

## 8. 验收清单（待实现后执行）

1. 默认 3×3 面板尺寸为 200×164，默认 `BottomMargin=56` 让出底部命令栏（1920×1080 默认 UI 167% 时命令栏条带约 53px）；改动 Columns/Rows/Cell*/Gap/Border/Offset 后布局按公式变化；非法值禁用并报错。
2. 选中己方混合编队：每分组一格；同 `GroupAs` 合并；`Insignificant`/`DontScore` 按开关隐藏；空格/不足 9 格行为符合 `ShowEmptySlots`。
3. Cameo 优先级逐一覆盖（PCX/SHP/CameoFile/占位/默认/黑），素材缺失不崩。
4. 点击有效格：同组己方全保留，其余己方被取消选中，非己方不变；空格无操作；选中边框随当前选择更新。
5. 切图/地图 INI 覆盖后缓存与按钮刷新；联机两个客户端点击只影响各自本地选中，权威模拟/哈希无变化。
6. NativeAOT 与 CoreCLR 后端都能加载并保持上述行为；真实客户端隐藏窗口下验证到像素/输入证据后再改状态为“已验证”。

## 9. 排错

- 无面板：先看 `Enabled`、是否加载到 `[Mars.UI.UnitFilterBar]` 节、是否配置校验失败被禁用；再看是否有己方选中对象，是否全被 `Insignificant`/`DontScore` 隐藏。
- 有格无图：依次检查 rules `Image`→art `CameoPCX`/`Cameo` 名、素材文件、调色板与占位配置。
- 点格未过滤：确认对象所有权判定、分组键、以及使用的是 C3 提供的本地选中操作而非只刷新绘制缓存。

## 10. 真实 `uiext.pcx` 素材：格式、切法、清理与许可边界（2026-12-27 更新）

### 10.1 素材来源与许可边界

- 用户提供真实零售素材 `F:\ra2素材\uiext.pcx`：48,045 B，SHA-256 `4de0a93c6073f2f9c532605adcd246955ceb6ee05fabca06f01e4ce62befcfa0`。
- **这是用户本地持有的第三方/零售游戏素材，不是 Mars 的自有资产，不能提交进 GPL-3.0-only 仓库，也不随仓库或 NuGet 包分发。** `.gitignore` 明确忽略 `/assets/ui/uiext.pcx`；Mars 仓库只提交自绘的 GPL 替代品 `assets/ui/mars_frame.pcx`、`uinocameo.pcx`、`mars_white.png`。
- 参考实现源码（`F:/work/DP-Extension/.../Extension.UI/PanelFrame.cs`）只用于行为研究，未复制其二进制或代码进 Mars；Oreo 引擎侧本轮无改动（原样用 C4 的 3-plane direct-RGB PCX 解码支持，引擎侧无新提交）。
- 使用者在自己的机器上把自有素材放到 `assets/ui/uiext.pcx`（被忽略，永不提交），或调用 `tools/import_real_uiext.py <原件>` 生成清理后的同名文件（见 §10.3）。重新克隆仓库后该文件不存在时，组件自动回退到 Mars 自有 `mars_frame.pcx`。

### 10.2 文件格式与切片语义（已实测）

- 格式：PCX manufacturer 10、version 5、encoding 1（RLE）、bpp 8、**planes 3**、bytesPerLine 472、rect 0..471 × 0..447，即 **472×448 24-bit 直接 RGB 三平面交错 RLE**（不是调色板 PCX）。解码完整消费 48,045 B；Oreo C4 的 `local_assets.rs::decode_pcx` 支持该格式，透明色是**精确** `(255,0,255)`（direct RGB 逐字节匹配，不做容差/alpha）。
- 像素结构：斜角立体边框；top rows 0..4 实体（内区从 y=5）；bottom 443..447；left cols 0..4（内区 x=5..465，461 宽）；right 466..471。内部 461×438 全洋红透明；四角附近有 15 个近洋红抗锯齿像素（全图仅此 15 个；原 `PanelFrame` 注释也指出“透明色按精确值匹配，四角的抗锯齿过渡像素会漏过 colorkey，需在切片时重写 FixCornerFringe”）。
- 切法：**固定 8px 角/边**（参考 `PanelFrame.Slice = 8`）。四角为 8×8 原尺寸；边条按 §2.1 的 1:1 中点裁剪/平铺；中心不画。Mars `NineSliceGeometry.Compute(dest=200×164 @ (0,1276), 472, 448, 8)` 输出恰好 8 片：TL 源 (0,0,8,8)、Top 源 (144,0,184,8)、TR 源 (464,0,8,8)、Left 源 (0,150,8,148)、Right 源 (464,150,8,148)、BL 源 (0,440,8,8)、Bottom 源 (144,440,184,8)、BR 源 (464,440,8,8)。
- 宿主取图行为：`UiNode.SourceRect` 像素坐标按 1:1 最近邻采样、`Rect` 为精确目标尺寸；因此边条不再被拉伸，条带像素与源素材逐字节一致。

### 10.3 抗锯齿残留清理工具（本地导入）

- `tools/import_real_uiext.py`：用 Python 标准库解码原件 3-plane RLE PCX → 只在四个 `slice×slice`（默认 8）角块内找“洋红过渡”像素（RGB565 口径 `r>>3>=10 && b>>3>=10 && g>>2<=8`，且不是精确洋红）→ 在 5×5 邻域找最近的非黑、非洋红过渡前景色（扫描顺序 dy 升序、dx 升序、距离严格更小时替换，与参考 `FixCornerFringe` 一致的 tie-break）→ 按 `g / 邻点g`（上限 63）缩放前景色、无参考则黑 → 重新编码为 3-plane direct-RGB RLE PCX，写入默认 `assets/ui/uiext.pcx`（被忽略）；原件不改。
- 实测原件命中 17 个过渡像素（参考 565 阈值下的 15 个近洋红 + 2 个较暗的洋红过渡）；清理后文件 48,033 B，SHA-256 `ecee7cd6…`，解码回读逐字节自检通过；8px 角块外像素不变。清理样例：`(1,0) (240,0,240)→(0,0,0)`、`(469,0) (171,3,173)→(17,2,19)`、`(1,447) (150,19,150)→(39,18,39)`。
- 这是对参考实现 565 算法的 8-bit RGB 适配（Mars 侧工具），**不是**引擎 C4 的通用行为；Oreo 解码器仍只做精确洋红键控。

### 10.4 NativeAOT 真实静音客户端验证（2026-12-27 01:06，当前 pack）

- 环境：debug exe `I:\vera\Oreo\target\owned-worktrees\f377168b919a7d89\debug\vera20k.exe` SHA-256 `e8987068…`；Mars NativeAOT pack SHA-256 `0572799dae3dee27fc6516bc88ab25f59699721c410bd965bfea68f27313758a`（2,082,304 B）；静音窗口、真实 2560×1440、driver 驱动选中/清除；`-Frames 130 -SelIds '166,16c,16d,167' -SelectFrame 20 -ClearFrame 100 -CaptureFrames '20,32,110'`。
- 清理后真实素材 run `artifacts/probes/run-unitbar-realclean-20261227-010622`（exit 0、clean shutdown、extension unloaded、3 PPM）。日志：`Art=uiext.pcx: local asset drawn at 472x448`；选中后 `groups frame=21 count=3 keys=FV|E1|MTNK`、`images signature=FV=fvicon.shp|E1=giicon.shp|MTNK=gtnkicon.shp`；三张 cameo 均 `local asset drawn at 60x48`；`ui overlay applied ... nodes=202 ... instances=37`（选中）/`instances=19`（空态）；清选后恢复。
- 像素证据（`capture/ui_capture_t32_f32.ppm`，面板 x0..199,y1276..1439）：TL/TR/BL/BR 四角各 53/57/55/58 个非透明像素与清理后源素材**逐像素完全一致（mismatch 0）**；Top/Bottom/Left/Right 四条边中段各 920/920/740/888 个非透明像素**逐像素完全一致（mismatch 0，均值差 0）**；面板内近洋红像素 **0**、精确洋红像素 **0**；frame20（尚未选中）到 frame32（选中）面板内仅 8,437 像素变化（cameo 格/空格出现），**边框条带 0 像素变化**（边框在各帧稳定一致）。
- 同 run frame20 vs 110 整屏差异很大（屏中央其它场景动画/遮挡，与面板无关）；面板区 frame20 vs 110 逐字节一致。**不要跨 run 比较整屏**（不同 run 的屏中央内容不同）；本结论只用同一 run 内的面板区。
- 实测修正过程：改法前的旧几何（整条源边条缩放到中段宽度，宿主最近邻）在 `run-unitbar-realuiext-20261227-002052` 中四角与源素材一致，但边条是压缩采样、非 1:1；改为中点裁剪后 `run-unitbar-realuiext2-20261227-004727`（原始未清理素材）四角+四边中段已全部逐像素一致，仅剩 11 个近洋红残留点；清理素材后即上述 `realclean` run 全部一致且残留为 0。

### 10.5 缺省/回退实测（`FallbackFrameAsset`）

- run `artifacts/probes/run-unitbar-fallback-20261227-010703`：部署目录故意不放 `uiext.pcx`（`-AssetDir artifacts/probes/no-real-uiext-assets`，只有 `mars_frame.pcx`/`uinocameo.pcx`/`mars_white.png`），其余参数同上。日志：`Art=uiext.pcx: local asset missing from every local source is not drawable; the node shows none`（宿主对 Missing 状态记录一次）→ 随后 `Art=mars_frame.pcx: local asset drawn at 24x24`；空态 `instances=12` → 选中 `instances=37`/`instances=117`（选中时 8×8 九宫格平铺至 200×164，多条边平铺为多块节点；`nodes=202`）。exit 0 / clean / unloaded。
- 像素证据：回退面板四角 8×8 与平铺块（上边 23 块 + 左 18 整块 + 末块 4 高）均与 24×24 `mars_frame.pcx` 逐像素一致，无洋红残留；中心不画。证明真实素材缺失时不会空白或崩溃，而是可用的 GPL 回退边框。
- 未验证：`FrameAsset` 指向解码失败/不支持格式的素材时回退是否同样生效（逻辑上走同一 `!Found` 分支，但本轮只实测 Missing）；回退素材也可被 INI 改名为任意本地素材。

### 10.6 相关提交与命令

- `python tools/import_real_uiext.py "F:\ra2素材\uiext.pcx"` 生成本地 `assets/ui/uiext.pcx`（可选；不执行则用原件或回退）。
- `tools/run-muted-probe.ps1 -AssetDir <dir>` 可指定部署源目录（默认 `assets/ui`），用于真实素材/缺省素材 A/B 实测；结果 JSON 记录 `assetDir`。
- `dotnet run --project tests\UI.CoreChecks\UI.CoreChecks.csproj -c Release --nologo`：74 passed, 0 failed。
