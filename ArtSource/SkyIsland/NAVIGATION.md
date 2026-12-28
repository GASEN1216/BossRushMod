# 晴岚群岛几何事实源

2026-09-08 初版；2026-09-10 布局 v2（岛群压缩 + 中继平台）。分类：`COMPAT`（离线资源），不修改存档、地图配置入口或游戏模式。

`layout.json` 由 `tools/sky_island_navigation.py` 生成，是岛桥布局与设计导航的几何事实源；发布导航的碰撞避让层见下节。坐标固定为 **Unity X/Y/Z、米**，Y 向上；运行时整体偏移只应加一次。不要独立移动某一份桥或岛的碰撞。

## 2026-09-29 实体碰撞与发布导航（COMPAT / SCHEMA+）

`layout.json` 保留岛、桥、剧情标记和设计导航；发布使用 `collision_navigation.json` 的实际实体避让导航。可见岛面和 `COL_Ground_<区域>` 都覆盖完整岛轮廓，设计导航里的建筑占位洞不能再变成玩家脚下的地面洞。桥面仍按原分片高程生成，边栏保留相反绕序的双面。

`SkyIslandCollisionBuilder` 对最终硬质 VIS 网格烘焙静态非凸碰撞，不再使用旧名义包围盒堵住门洞与树下空间。Flora、Paving、GroundDetail 分组分别标注软植被、铺装和已有地面支持的薄装饰；树干、墙柱、岩石、栏杆仍有实体碰撞。斜桥支柱按桥面最大坡度和柱顶半径下移，柱顶不得穿入较低一侧的桥板。

新增导航文件是作者阶段的可重复烘焙结果，不是玩家存档扩展。它记录设计布局 SHA-256、全部生产硬物（含桥梁）的几何指纹、岛区刚性物体的身体高度切片、交互接近处的精细修正和连通性。生成器从作者 SkyIslandCollisionBuilder.cs 当前材料和分组规则重新枚举硬物，名称集合新增、删除或硬软转换也必须使旧 sidecar 失效；岛区切片与全硬物签名使用不同名单，桥梁不能从失效检测中排除。平岛合并后重新三角化，桥面只合并同一平面；最终顶点必须小于 4095。生成器遇到布局或实体指纹过期会中止发布，不能静默回退到穿过实体的旧导航。

2026-10-13 换行兼容：源布局与运行时摆放表的新 SHA-256 只把 CRLF 统一为 LF，由现有 `sky_island_road_layout.source_text_sha256` 计算。生产应用与属性测试通过同模块 `matches_source_text_sha256` 兼容既有原字节、统一 LF、统一 CRLF 的签名。不会重排 JSON 或去掉空白、BOM；字段、坐标、字符串和空白变化仍使证据过期。几何及道路 payload 的规范 JSON 指纹保持原规则，现有地图、导航和审计 JSON 不因 checkout 换行而重生成。

修改实体模型后的顺序：
1. 在同一作者工程执行 `tools/generate_sky_island.py -- --project <作者工程> --skip-render --prepare-navigation`，只导出 `ArtSource/SkyIsland/sky_island_collision_footprints.json`，不覆盖生产 FBX。可通过 Blender MCP 调用，后台运行仍须加 `--factory-startup --python-exit-code 1`。
2. 在普通 Python 环境执行 `python tools/build_sky_island_collision_navigation.py --footprints <作者工程>/ArtSource/SkyIsland/sky_island_collision_footprints.json`；需要 Shapely 2.1，原子更新本仓库 `collision_navigation.json`。不满足预算、连通或必达标记时不得发布。
3. 重新执行不带 `--prepare-navigation` 的生成命令，指纹核对后将发布 NAV 写进 `.blend` / FBX，并同步作者工程 `Assets/SkyIsland/sky_island_collision_navigation.json`。
4. Unity 顺序运行 `BuildResourcesAndExit`、`SkyIslandRaidBuilder.BuildAndExit`、`SkyIslandCollisionValidation.ValidateAndExit`；最后一步不加 `-quit`。运行后必须读取新报告与退出码。
5. 运行 `SkyIslandCollisionNavigationPropertyTest`、相关天空岛守卫、执行回归与着色器判包，再正式编译部署并核对三份包体 SHA-256。

原设计导航的性质检查继续验证设计布局。发布侧另检查实际 NAV 的地面支持、预算、连通、交互距离和五道剧情门，Unity 直接对最终 raid 包执行 PhysX 胶囊扫掠、区域地面、桥口、边界与实体双面射线。以上属于 L2，游戏内角色、战斗和性能仍需 L3。

## 2026-09-30 外边界凸挡块与 ECM2 实跑（COMPAT）

双面栏杆外侧另有 `COL_Rail_Buttress_*` 定向凸 BoxCollider：生成器 `rail_buttresses` 写 `geometry.json` 的 `railButtress`，作者构建器按它建盒。原因是 ECM2 解穿插不扫掠，压进零厚度栏杆的角色可能被推向虚空。改动碰撞后在作者工程追加 `BossRush.SkyIslandMovementSimulation.RunAndExit`（不加 `-quit`），它用官方 ECM2 参数在最终 raid 包里做外边冲撞、起步穿插与随机游走，任何越界或坠落记红。

## 2026-09-30 场景净空、穿模与质感（COMPAT / SCHEMA+）

按坐标画的件全部经统一摆放裁决（`tools/sky_island_prop_placement.py` `PlacementSpace.fit`），全岛净空由实例台账复核，证据进 `Validation/sky_island_scene_audit.json`（守卫 `SkyIslandSceneCleanlinessPropertyTest`）。报告：`docs/reports/sky-island/天空岛_场景净空穿模质感审计_20260930.md`。重建顺序在上文「修改实体模型后的顺序」之外补四步：

0. C# 运行时落点数据（搜刮锚点、`SkyIslandLootTables.PlacementFor` 改写表、巡守槽位）改了，先 `python tools/sky_island_runtime_placements.py`，生成器据它给运行时物件让位；
1. 导航重烘后 `python tools/sky_island_patrol_slots.py`，再跑一次第 0 步（巡守槽位进了运行时表，供场景审计查净空；生成器不读巡守槽位，不用为此重新生成）；
2. 正式生成之外再跑一次 `generate_sky_island.py -- --project <作者工程> --skip-render --audit-ledger <Build 目录>`，然后 `PYTHONPATH=Build/sky-island-python-deps python tools/sky_island_scene_audit.py --ledger <目录> --out <目录> --compact ArtSource/SkyIsland/Validation/sky_island_scene_audit.json`，非设计接触必须为 0；
3. 调色板材质或平铺贴图变了，先 `python tools/sky_island_surface_textures.py bake --project <作者工程>`，正式生成后还要跑 `generate_sky_island_kit.py`（模型库材质表与整图同源，`SkyIslandSettlementGeometryTests` 核对）。

Unity 碰撞校验报 `navigation_sweep_blocked` 时，把 `raid_collision_validation.json` 交给导航烘焙的 `--physics-report`，阻挡件会按精确截面挖洞，再从第 2 步起重跑。导航顶点 2026-11-12 起为 4073 / 4095（0.9 档：两轮按 Unity 碰撞报告精确挖洞后 0.8 档超限；烘焙器取预算内最细的简化档，`--min-tolerance` 可指定从更粗的档起试），余量 22，再加实体件前先算这一项。

## 2026-11-12 读图通则：头目场掩体、岛缘碎石、矮灌木（COMPAT）

玩家反馈「太空旷、Boss 扎堆、没有掩体拉扯；分不清哪些能挡」。规则 `SkyIsland/AGENTS.md` §6.1。

- `sky_island_navigation.py` 给 E（噬风 / E_03）与 S1–S4 各登记两块 `ArenaCover`（1.8 m 全掩体 + 1.2 m 半掩体），生成器让每块自成一组（`VIS_<岛>_ArenaCoverNN_*`），作者碰撞构建器因此给每块单独出网格碰撞体，运行时 `SkyIslandRendering` 按名登记半掩体。每块在设计导航上约多 18 个顶点，设计导航 3870 → 4050。
- 岛缘石块（`landscape_scatter` 的 `scatter_rock`）改成不出碰撞的贴地碎石（`_GroundDetail` 组、露出 < 0.6 m），H 与 S1 例外保持原样：这两座岛小，石块一撤岛缘导航三角形合并，巡守槽位（只取三角形中心、间距 ≥ 5 m）凑不够。灌木与门前绿篱压到 0.55 m（`BUSH_LOW`），护栏木梁 0.12 → 0.16 m。
- 发布导航 4073（1.0 档）→ 4073（0.9 档；岛缘碎石腾出的余量被 10 块掩体和两轮 `--physics-report` 精确挖洞（E 岛根石、F 岛大屋挡扫掠）用回去了）。作者校验器同时放行 `SkyPavilionRooms` 下两只亭内揭顶触发盒（3635f84 加入时没跟上，报 inactive / unexpected collision）。改了布局要按 roads（`--prepare-roads` + `sky_island_road_layout.py`）→ 聚落 → 布局的顺序反复跑到三者 MD5 不变，这次两轮收敛。

## 原设计布局重建与检查

在 BossRushMod 根目录执行：

```powershell
python -m pip install --target Build/sky-island-python-deps shapely==2.1.2
python -X utf8 tools/sky_island_navigation.py
python -X utf8 tests/SkyIslandNavigationPropertyTest.py
```

生成器需要 Shapely 2.1 的 GEOS 约束三角化；依赖可放在被 Git 忽略的任务目录，不必修改全局 Python。默认同时输出此目录的 `layout.json`、`navigation_validation.json` 和作者工程 `D:/code/ykf/duckov_modding-main/UnityFiles/BossRush/Assets/SkyIsland/sky_island_layout.json`。`--output`、`--source-copy` 可覆盖输出路径，`--validate <json>` 只验证指定文件。

布局 v2 起岛位只在 `ISLAND_SPECS` / `BRIDGE_SPECS` 里改；障碍、聚落摆件点、地标偏移、铺路、布景与 Tripo 锚点仍按 2026-09-08 版岛位手写，统一经 `tools/sky_island_frame.py` 换算（生成器 `bind_specs`，Blender 侧脚本 `bind_layout`）。换岛位后的完整重建链：

1. `python -X utf8 tools/sky_island_navigation.py`：聚落规划的 `layoutFrame` 与当前参照系不符时自动不带摆件生成；
2. `D:/blender/blender.exe -b --factory-startup --python tools/sky_island_settlement.py -- --project <作者工程>`：按新岛重排 28 个生活摆件；
3. 再跑一次第 1 步，确认标记不再移动（导航读摆件当障碍，聚落读导航布局，是自举环）；
4. `D:/blender/blender.exe -b --factory-startup --python tools/generate_sky_island.py -- --project <作者工程> --skip-render`；
5. `python tools/build_sky_island_minimap.py`（颜色取手绘底图；几何变了它会拒绝旧底图，先用 `tools/sky_island_minimap_art.py` 重做，或加 `--flat`），Unity 依次 `BossRush.SkyIslandBundleBuilder.BuildResourcesAndExit` 与 `BossRush.SkyIslandRaidBuilder.BuildAndExit`，最后 `python tools/verify_sky_island_bundle_shaders.py`。

Blender 后台遇到 Python 异常默认**仍返回退出码 0**：可加 `--python-exit-code 1` 让异常变成非零退出，每一步也都要在日志里确认 `SKY_ISLAND_SETTLEMENT_PLAN_PASS` / `SKY_ISLAND_MODEL_OK`；`--factory-startup` 防止加载用户偏好里的 MCP 等插件。先在草稿目录跑通时，可用环境变量 `SKY_ISLAND_SETTLEMENT_PLAN` 指定规划文件、`--source-copy` 与小地图脚本的 `--layout / --out-dir / --out-json` 把输出放到仓库外，全部通过后与 C# 门坐标、遭遇标记一起整体换进仓库——分批换会让依赖仓库布局的守卫半红。

独立回归 `tests/SkyIslandNavigationPropertyTest.py` 只需 Python 标准库，直接检查保存的 JSON；不导入生成器，也不依赖 Blender、Unity、Shapely 或游戏进程。它还主动破坏桥、三角面、标记、障碍、高程、边界和顶点预算，另覆盖桥转角、横截面、桥口共边、高程缓入与未焊接桥口，确认十二种错误均被拒绝。

## 消费约定

| 字段 | 用途 |
| --- | --- |
| `islands` | 12 岛的 `id/name/theme/center/size/height/outline`；`outline` 为 X/Z 二维实际边界，桥口与两侧 10 m 保持直线，其余岸段圆润起伏 |
| `bridges` | 15 条全部开放的实体连接；`path` 为相切圆弧及缓坡采样后的三维路点，`controlPointsXZ` 保留原路线控制点，`entryEaseMeters` 记录桥口缓入长度；`width` 为实体宽度，`crossSections/surfaceTriangles` 保留实际缓坡高程；可选 `relays` 记录中继平台的 `id/station/startStation/endStation/center/along/width/yawDegrees`：平台段横截面加宽、高程水平，前后 3 m 线性过渡宽度、2.5 m 二次缓和坡度 |
| `obstacles` | 唯一实障碍表：`id/island/kind/center/size/yaw/bounds`；`bounds` 是 XZ 矩形，`size` 顺序为 X/Y/Z |
| `ground` | 真实可行走地面，给可见铺地与 MeshCollider；不包含建筑或水池内部 |
| `navigation` | 仅给 A*。由实体域内缩 0.7 m、障碍外扩等价余量后，按每个实体三角片切分，保留同一高程 |
| `sourceGroundFaces` | 位于 `navigation` 内，与导航三角形一一对应的原实体面索引，用于逐面几何/高程复核 |
| `boundaryEdges` | 各 mesh 的边界索引对；地面外边界可用于护栏，障碍洞边界需要剔除后再做栏杆 |
| `markers` | 81 个唯一、落在导航安全域且连通的标记（含 5 个中继平台中心 `Relay_<桥 ID>`，其 `island` 字段为桥 ID）；`Exit` 是 `MainExtraction` 同坐标别名 |
| `verifiedPathsFromSpawn` | 由实际导航面边及面内线段组成的可行路线折线；路径长度是上界，不是游戏 A* funnel 最短距离 |
| `validation` | 当前生成结果的面积、包围框、坡度、数量、连通性与路线实测报告 |

全部 `vertices` 为三维数组，全部 `triangles` 为三个顶点索引，Unity 面朝上。桥坡为分片连续平面；桥口与目标岛必须共享完整边，不能只碰一个顶点、留 T 型接缝或依赖接近的坐标自动连通。

所有主区有 `Region_`、`EnemySpawn_`、`POI_`、`Search_`、`Search_*_02`、`Lamp_`、`Lamp_*_02`；S1–S4 有区域、敌人、POI、搜索点。`PlayerSpawn` 在 A，`MainExtraction` 和别名 `Exit` 在 A，`BellExtraction` 在 H。区域点在岛心被占用时按候选偏移避让（v2 里 F、G、S1–S4 的区域点离岛心 18 m，其余在岛心）；`Region_D` / `Region_G` 同时是两处航标撤离圈的锚点，挪动要同步验证撤离与搜刮避让。任何新标记都必须重新执行几何检查。

装饰树根、柱脚、桌椅若实际挡角色，应加入同一障碍表或收进已有障碍脚印；不能仅增加可见模型，再给它随意补独立碰撞。纯薄铺地、空中风铃、树冠等装饰不应产生额外障碍。

## 本次离线验证结果（布局 v2，2026-09-10）

- 12 岛、15 条道路（K1/K2/K3/DE/GE 带中继平台）、88 个障碍（60 个手写 + 28 个聚落摆件）、81 个标记。
- 导航 3870 顶点 / 4048 三角面；实体地面 1270 顶点 / 1448 面，低于游戏 A* 单块 4095 顶点限制（余量 225）。
- X `-320…335`、Y `0…26`、Z `-262.5…277.5` 米；包围范围包含天空空隙。
- 实体可行走 XZ 面积 `114177.912 m²`；导航 XZ 面积 `107973.192 m²`，导航三维表面积 `108029.030 m²`。
- 全部导航共边连通，15 条桥分别验证两端与声明岛屿共边；最大坡度 `15.4612°`。
- 导航与实体边界、障碍的水平安全余量 `0.7 m`；逐导航面复核实体覆盖与高程相符。
- 桥长（米）：AB 30、BC 35、CD 37.5、DE 50、BF 45、FG 27.5、GE 42.5、EH 40、CS1/DS2/FS3/GS4 各 30、K1 118.5、K2 147.4、K3 70。
- 出生至 H 区的可行路线长 `520.46 m`，至钟庭撤离 `524.56 m`；按 A 出生 → B → C → D → E → G → F → B → E → H → 钟庭撤离的示例探索路线为 `1704.03 m`。均为可行折线的上界，不能据此声称精确最短路径或游玩时长。

上一版（2026-09-09 聚落摆件进导航后）：导航 4037 顶点、可走面积约 22.2 万 m²、最大坡度 `16.3139°`、出生至钟庭撤离 `930.72 m`、示例探索 `2665.42 m`；2026-09-08 初版数字见 git 历史。

这些是离线实际几何检查。Unity 导入、游戏内角色通行、AI 行为、镜头遮挡与性能必须另行验证；不能把此报告当作实机 smoke 通过。

桥路视觉由同一 `crossSections` 构造纵梁，桥板和桥墩按全桥弧长连续布置。岛内铺装的 30 个入口吸附真实桥心并沿入岛方向设置 8 / 16 米控制点，前 8 米与桥严格相切；花草布景读取实际铺路采样点避让。


## 2026-09-30 道路、家具与阴影重建（COMPAT / SCHEMA+）

`road_layout.json` 按登记模型的真实包络与名义占地并集规划，回放合并后的单层道路，不再次用 Catmull 插值。`sky_island_prop_placement.py` 用最终道路和实际模型包络摆放附加模型与房前家具；同位置登记地标的旧程序化重复结构只保留一个视觉 owner。房前招牌作为上方附着物保留立面支撑，柔性植物允许自然搭接，但不得侵入道路或登记实体。

固定模型、朝向或原始道路变化时先运行 Blender 生成器 `--prepare-roads`，导出作者工程 `ArtSource/SkyIsland/sky_island_registered_bounds.json` 和 `sky_island_road_inputs.json`，不覆盖生产 FBX。随后在 Shapely 2.1 环境运行 `tools/sky_island_road_layout.py --baseline <作者工程>/ArtSource/SkyIsland/sky_island_road_inputs.json --actual <作者工程>/ArtSource/SkyIsland/sky_island_registered_bounds.json`。确认道路属性回归后，继续本页的 `--prepare-navigation`、碰撞导航烘焙和正式模型生成顺序。生产生成会核对实际包络，旧道路不可静默沿用。

阴影修复需要重建 prefab 和 raid 包：作者构建器将反绕序共面配对信息存入 UV8，Shader 使用 TEXCOORD7；只换 Shader 不能给旧网格补标记。完整作者资产检查用 `SkyIslandShadowStabilityPropertyTest`；源码 CI 中作者部分为 PARTIAL。`SkyIslandRoadPlacementPropertyTest` 需要 Shapely，CI 已声明相同依赖。

## 2026-12-27 鸣风栈道 E7、E8

半掩体中心为 (5,18,74)、(−24,18,48)，各自切出八角避障区。修改前三角网 4073 顶点、4777 面，修改后 4089 顶点、4797 面。现仅余 6 顶点。tools/sky_island_cover_navigation.py 与常规导航重建共用步骤，原有 footprint 避障断言保持启用。只替换已发布场景包中的导航对象之前，必须确认其余实例与资源流未变；今后任意其他几何改动需回到完整生产流程。

巡守 E10、E15 随之改到相邻可用三角面，Assets/Data/SkyIsland/Patrols.json 和 SkyIslandPatrolRules.cs 同步。tools/sky_island_runtime_placements.py 复算后 499 个运行时点位仅这两个中心有差异。复核全部 1,279 个已发布场景实例的占地、道路与运行时净空，另查这两名巡守身边 0.5 米无硬件。原 23 处设计接触保留，未引入未决冲突。明确区分本轮导航增量和原 Blender 场景静态审计。详见[定稿复核](../../docs/reports/sky-island/live-2026-12-27/adoption/README.md)。
