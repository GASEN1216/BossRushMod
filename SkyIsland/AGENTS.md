# SkyIsland/AGENTS.md — 天空岛（晴岚群岛）专项规则

> 先读根目录 `AGENTS.md`。本文件只记天空岛独有的约束与踩过的坑。
> 每轮的数字、包体大小、验证记录写在 `FIX_TRACKER.md`；设计稿、待拍板与人工验证清单在 `docs/reports/sky-island/天空岛_*.md`、`docs/guides/sky-island/`（local-only）。
> 官方游戏 API 的静默失败类陷阱（刷怪距离休眠、搜刮箱随机关闭、品质静默降级等）全仓共用，收在 `docs/contracts.md` §7.1。

## 1. 范围

天空岛是从基地船点进入的**独立出击地图**：经官方 `SceneLoader` 切图，基地场景卸载，普通构建即可进入。正式运行时位于 `SkyIsland/`；F3 入口位于 `DebugAndTools/`，普通构建保留完整地图内容。

| 位置 | 内容 |
| --- | --- |
| `SkyIsland/` | 入口 `SkyIslandRuntimeModule`、切图租约 `SkyIslandRaidLease`、会话 `SkyIslandSession*`、剧情（纯规则 `SkyIslandStoryRules`，存档 `SkyIslandStoryService` / `SkyIslandStoryCodec`）、遭遇、搜刮、采集、居民服务、云蚋、HUD 与面板 |
| `Integration/SkyIsland/` | 岛上物品的注册与使用行为 |
| `DebugAndTools/F3GameplayValidationSkyIsland*.cs` | 岛内只读 F3 验收套件（Dev 构建） |
| `ArtSource/SkyIsland/`、`tools/generate_sky_island*.py`、`tools/sky_island_*.py` | 布局、导航、小地图等可重复生成的数据与生成器 |
| `ArtSource/SkyIsland/surface/`、`tools/sky_island_surface/` | 观感层：着色器、打包脚本、造形与贴图脚本、地图俯拍与成图（§6） |
| 作者 Unity 工程（由 `tools/unity_project_path.py` 解析） | 场景、自研着色器、构建器 `SkyIslandRaidBuilder.BuildAndExit`；**独立 git 仓库**，那边的改动在那边提交 |

## 2. 证据分级

每条结论标明级别，不能往上抬：

- **L1 静态接线**：从玩家入口一路读到生产逻辑。
- **L2 隔离回归**：守卫、执行回归、离线几何 / 导航 / 属性测试全绿。
- **L3 实机**：真实游戏进程里跑出来的结果。

编译绿 + 守卫绿 + 部署成功不等于「已生效」「实际可用」。离线能证的（几何可达、导航连通、落点复算、同点交互竞争、掉落池品质带）做成可重跑的属性测试；证不了的写进 `docs/guides/sky-island/天空岛_待人工验证清单.md`，粒度到按哪个键、看哪行 HUD、什么算不合格。`Assets/Data/GameplayCoverage.json` 里没跑过的用例不标 PASS。

## 3. 内容设计

- 新物品、新系统、新 TypeID、`SCHEMA+` 的存档扩展**都可以做**。前提是每件内容写清三栏：从哪来 / 岛上拿来做什么（卖钱不算）/ 串到哪条剧情或系统线。功能重叠的拉开定位；能写成结构守卫的写成守卫（范例 `SkyIslandContentWeaveGuard`）。
- 新物品除 `Integration/AGENTS.md` 的通用接线外，还要进 `SkyIslandItemRules`（中英名、`ValueOf` 正价值、`AllTypeIds`），由 `SkyIslandFieldcraftGuard` 逐项核对。
- **头目 / 岛主「配装即掉落」**（`SkyIslandBossRules` 档案表，`SkyIslandBossEcologyGuard`）：
  - 档案挂在已有自动组的带队位上，只改内容表的 lead 档次，不动 id / marker / count。
  - 夜限定（`NightOnly`）在遭遇层等夜，不在 `SkyIslandBossForge` 里跳过：自动组每个位置每趟只刷一次，Forge 一跳过就把带队位烧成白板拾荒者。`SkyIslandEncounters` 白天留着带队位、不算缺人、不挡清场，入夜再单独补刷；判夜照 §4 的唯一口径。
  - 换阵营（`RivalFaction`）整组 `SetTeam(Teams.bear)`，写在 `Spawn` 里 `SetTeam(Teams.wolf)` 安全网之后、身份层之前，不替代安全网（根 `AGENTS.md` §4.5）。
  - 每次都穿全套专属装备：配装前先 `ItemAssetsCollection.GetPrefab` 预检，刷新模型用 `ForceInvokeSlotContentChangedEvent`，不重复调 `SetItem`。
  - 死后只在该角色实例的 `BeforeCharacterSpawnLootOnDead`（官方建尸体箱之前）按权重留一件、其余配装卸下销毁，箱里其余照官方掉落；不走 BossRush 奖励箱、不挂 `OnDead` 前缀。
  - 专属装备走装备 bundle `skyisland_boss_gear` 注册，名字与价值进 `SkyIslandItemRules`，但**不进** `AllTypeIds`（那张表是 500068 起连续的岛上克隆物品），登记在 `SkyIslandBossRules.AllGearTypeIds`。
  - 模型尺寸、原点与朝向按已上线装备实测：挂点空间 Y 上 Z 前、原点居中；贴图写在 `_MainTex`（`tools/sky_island_boss_gear_import.py` 文件头）。
- 按品质带抽物资要**加权**。在筛出来的清单上均匀抽，一档被抽中的概率会正比于这一档的物品种类数。岛上物资池有单件价值上限，挡住高价官方物品。
- 做收集品的节奏门之前，先算它把完成路径拉长多少、拉长的那段有没有新内容。
- 按出击刷新的状态（搜刮、委托进度、局内 buff、采集点）不进存档。持久事实优先复用剧情存档的 `discoveredNotes`，按 id 前缀区分。确需新旗标走 `SCHEMA+` 并同步 `SkyIslandStoryRules.KnownFlags`，否则 Codec 拒绝整份存档；新区域同步 `RegionBit`、Codec 区域掩码、marker 与作者布局。
- 撤离提前写盘（`DispatchReturnIfReady` 的 `SettleRaidHeld(true)` + `Tick(true)`）由 `SkyIslandStoryService.CollectSnapshot` 同批存出击角色的物品与血量（CR-2026-09-30-005）：随出击结算的记录不许不带背包单独落盘。
- 纪念品保存按实际缓冲回执区分，包含背包满时自动寄存的罗盘：寄存实物和发放记录同批保存；随身物品、点灯和放生的成本仍随出击结算。交付冻结与重试走 `SkyIslandStoryService`，不能只按名义 `ToStorage` 或 typed pending 是否存在判断。

## 4. 运行时规则

- 自动遭遇复用官方感知选敌，避免强制追踪每帧覆盖已选中的敌对 NPC；手动剧情挑战保留原追踪。生成后敌对性与距离休眠解除仍按根规则执行。
- **刷怪底模全是官方 Boss 预设**（owner 2026-10-01，`SkyIslandEnemySources`，`SkyIslandCombatBalanceGuard`）：头目 / 岛主 / 具名对手 / 噬风 / 序章守卫克隆各自参照的那位 Boss，小兵、精英与巡守按点位 key 散列到官方 Boss 池（排除 `_NPC_`、口口口口、`_Test`、载具、中立 / 玩家阵营与非 `EnemyPreset_` 前缀）。别的文件不许自己扫 `CharacterRandomPreset`。小兵、精英、巡守的数值是那位 Boss 原版乘统一倍率，掉落 / 经验 / 现金由 `SkyIslandMinionKit` 换回岛屿拾荒者口径并关掉 `isBoss`（战役、日报、Rogue 结算按 `isBossCharacter` 计数）。统一倍率：生命、伤害、反应、开火前摇、散布、暴击 ×1.5（owner 2026-10-01 先定 ×3、同日减半）；移速、弹速、射程、视野、听觉、夜视 ×1.5（`SkyIslandCombatBalance.PerceptionMultiplier`，不随减半，再低就比原版还瞎）。本 Mod 专属 Boss（具名对手、头目、岛主、噬风，即 `IsBossTier`）统一倍率之后生命保底 1000（owner 2026-10-02，`BossHealthFloor`），序章守卫再 ×2。上述数值作为全局 Boss 血量设置的 100% 基准；玩家设置的 10%–200% 在保底之后应用，仅影响 `IsBossTier`。难度由已有会话 / 序章 owner 显式传入，不在属性函数查询全局宿主。
- 普通巡守由独立 `SkyIslandPatrols` owner 持有，配置与兜底在 `SkyIslandPatrolRules`；不消费 Boss/剧情组预算。固定位置按岛区配置（选点离居民 ≥35 m / 码头 45 m、离岛缘 ≥12 m / 小岛 10 m、离路网与地标 ≤20 m、离导航边界 ≥2 m，`SkyIslandPatrolPlacementPropertyTest` 钉住；改槽位后重跑 `tools/sky_island_runtime_placements.py` 与场景审计 `--compact`），外形就是抽到的那位 Boss，近远切换保留同一活体、生命与装备，死亡本趟不重刷；在途预留计入预算，退出拒绝旧 token 并回收晚到对象。停用/恢复清掉旧请求与 AI 路径，恢复前重设岛图 mask；战斗/保存半径门同时计入巡守。
- **敌人武器按档次配**（`SkyIslandEnemyArmory`，品质表 `SkyIslandEnemyArmoryRules`，`SkyIslandEnemyArmoryGuard`）：底模是官方 Boss（见上），Boss 原装武器可能低于下限，Forge 只换护甲。owner 2026-09-30 定：岛上敌人手里武器至少品质 3，具名对手 / 头目 / 岛主 / 噬风至少品质 5。新增刷怪路径必须在官方创建完成、身份 / 外形装好之后调 `Arm` / `ArmPatrol`；官方与其它 Mod 的武器都发、口径不限，只排除本 Mod 自己的 500xxx；过岛上物资池价值上限，不发控心与粘手物品，枪必须有同口径弹药并配满。主武器槽空着的不补枪：那是近战 Boss，塞了枪也不开。**手里每一把枪都补备弹**（换上的、达标留下的官方原装、副武器，`EnsureAmmo`）：官方 `AddBullet` 按 Boss 预设的弹药品质表抽，不少口径抽不到弹，留下的原装枪打空一匣就反复喊「没子弹了」（owner 2026-10-01）。退回「任何能用的弹药」不设品质上限（官方 Boss 专属枪的弹药品质码可能 > 7）；达标原装怎么都找不到弹药就换枪；配完弹挂 `SkyIslandAmmoKeeper` 每 3 秒续一次备弹（owner 2026-10-02）。
- **搜刮箱与采集点头顶不挂浮空字**（owner 2026-09-30，`SkyIslandHudGuard` / `SkyIslandFieldcraftGuard`）：远处靠光斑与点光认，名字只在官方交互提示里出现。
- **搜刮箱按档次换外观**（`SkyIslandLootCrateLook`，`SkyIslandLootCrateLookGuard`）：交互仍是官方 `InteractableLootbox`，只藏官方包的渲染器；三种样子从观感包的小件架上取（`loot_supply` / `loot_voyage` / `loot_starworks`，下标就是 `SkyIslandLootTier`），造形在 `tools/sky_island_surface/loot.py`，改完重出 `kit.py` 再打观感包。箱子没有碰撞，占地照 `tools/sky_island_runtime_placements.py` 登记的来，朝向在运行时挑：不压墙、正面尽量对着镜头。
- 密集爆炸只在天空岛句柄门内临时借换官方工作缓冲，继续执行官方伤害/阵营/遮挡/去重循环；异常、嵌套和正常返回均恢复原引用。缓冲按 manager 和同步调用深度复用，停用时不加每帧工作。

- **判夜只有一个口径**：`SkyIslandNight` + `SkyIslandLighting.ClockHours()`。没有 `GameClock` 实例时 `TimeOfDay` 恒为 00:00 且不抛异常；不要用官方 `TimeOfDayController.AtNight`。夜是 22–6 点，刻意等于官方 `TimeOfDayController` 运行时的 `nightStart / morningStart`（官方 Volume 与敌人夜间感知同相；反编译源的字段初值 19 / 5 会被 `LevelManagerPrefab` 序列化值覆盖，官方数值以 F3 `SKY_NIGHT_BOUNDARY_OFFICIAL` 实机读数为准，不照抄反编译初值）；一昼夜约 24 现实分钟、夜里约 8 分钟（`clockTimeScale = 60`），写夜间内容先按这个算（`SkyIslandMosquitoGuard`）。
- **玩法计时走游戏时间**（撤离读秒、救援），暂停菜单与拍照模式会冻结它；表现层可以走 unscaled，但暂停时停推进。
- **战斗静默门 5 m**（owner 2026-10-01，`SkyIslandSession.StoryPanelQuietRadius`）：剧情面板、居民对话、交任务、航徽拉缆绳与云蚋「附近有敌人就散」都只看贴身 5 m；巡守离居民的摆放净空仍是 35 / 45 m、写盘静默 45 m，这两个不跟着收。
- **岛上白天用官方户外后处理**（owner 2026-10-01「视野外白天和黑夜一样」，`SkyIslandOutdoorDaylight`）：租约克隆的是地堡的 `TimeOfDayConfig`，它的晴天条目白天 / 黎明 / 夜里全用室内 `BaseVolume`（`SunFogTD` 远景雾纯黑）。副本里把白天、黎明换成已加载的 `Volume_Level_GroundZero_Morning`（浅蓝远景雾、视野系数 1），夜里保留原样，基地原件不碰。官方视野迷雾 `FogOfWarWorld` 本身没问题（各图同一份），不要再去调它。
- **贝壳签筒**（owner 2026-10-01，`SkyIslandShellLottery`）：航路图交互组里的两个子选项，小签 3 枚抽航务补给档、大签 10 枚抽星工遗存档，扣贝壳与发奖品走合成台同一套事务；不新增世界交互体，所以交互竞争与运行时摆放表不变。
- **常驻 HUD 跟随官方 HUD 显隐**（`BossRushUI.IsOfficialHudHidden()`），右上角卡片排在官方「操作说明」提示栈下沿之下（`BossRushUI.GetTopRightHudTop`）。
- **当前区域按脚下地面判定**（`COL_Ground_{区域}` 碰撞体），不按离地标的距离。场景包的 `POI_` 节点数不等于区域数，可完成量一律取地面切分出的区域表。
- **交互体落点**走 `SkyIslandRewardCrate.TryFindCratePosition`，不要把箱子放在角色倒下的位置。新增静态交互体后跑 `SkyIslandInteractionCompetitionPropertyTest` 两两复算。
- **选项先判再挂**：「能不能挂」与「点了会不会被拒」共用 `SkyIslandStoryRules` 里同一份判据；不挂灰项；同页超过 3–4 项分二级（`SkyIslandChoiceGateGuard`）。
- **叙事走官方对话，图鉴走官方 `NoteIndex`**（`SkyIslandNoteBridge`），**跨局主线走官方 `Duckov.Quests`**：任务表只有 `SkyIslandOfficialQuestTable` 一份（序章 590001 挂 Jeff；岛上 590011–590013 挂苇白 / 浮舟 / 钟守，官方 enum 之外的整数给予者 5901–5903，居民缺席那趟由委托板 / 渡口工台 / 钟庭装置兜底），Mod 分槽存档为权威、每条任务 Accepted + Delivered 两位、官方四类快照剥离自己的 ID；桥常驻 `SkyIslandRuntimeModule` 且先于「岛上会话存在就早退」运行（`SkyIslandPreludeGuard`）。按出击刷新的委托不接（`SkyIslandOfficialApiReuseGuard`）。自绘面板只因 `timeScale = 0` 模态保留，理由写在文件头。
- **云蚋这类可被打中的轻量目标不克隆角色**：先失活，建伤害接收体层非触发球 + 运动学刚体 + `DamageReceiver`（`useSimpleHealth`）+ `HealthSimpleBase`（阵营 wolf）再激活；死亡看 `activeSelf`；挪完 `Physics.SyncTransforms()`。躲子弹在 `Projectile.Init(ProjectileContext)` 的后缀里拿弹道，起点用 `firstFrameCheckStartPoint`；瞄准辅助会吸附伤害接收体，所以瞄准线扫过时也要预闪。伤害只在 `SkyIslandGnats`，局内 owner `SkyIslandFieldcraft` 不出现伤害。
- **头目 / 岛主招式控制器走 `SkyIslandBossProps` 共用件**（`SkyIslandBossEcologyGuard`）：
  - 换位只走 `Teleport`：`CancelCurrentPathRequest(true)` →（要硬直时）`BossAIController.Pause` → `SetPosition` → `Physics.SyncTransforms()`，硬直结束由调用方 `Resume`。`StopMove` 不取消在途寻路，回调会把旧路径装回来。
  - 倒影一类分身用 `CreateDecoy`（`BakeMesh` 烤成静态网格挂在轻量接收体上），不 `Instantiate` 角色或模型：会连身上的 `Item` / `ItemAgent` 一起复制。
  - 官方 `Health.Hurt` 在出击图上只磨头盔（暴击）与身甲（非暴击），不磨面罩与耳机：穿这两槽专属装备的 Boss 由自己的控制器在 `Health.OnHurtEvent` 里调 `WearSoftPiece`（照头盔口径），`OnDestroy` 退订。
- **主角穿戴只在一处读**：`SkyIslandFieldcraftBossGear` 按局内 owner 的节拍读主角装备槽，写进快照 `SkyIslandBossGearWorn`；招式控制器、剧情、搜刮箱与云蚋只读快照，不自己读槽，离岛与模块销毁时复位。要进剧情判据的（镜纹甲放行折翎）写 `SkyIslandStoryData` 的 `[NonSerialized]` 运行时字段，不加存档字段。
- 整备、苔药等岛上服务自带 UI，维修入列门照官方 `ItemRepairView.CanRepair`。浮舟航前杂货复用官方 LevelManager prefab 内的 `StockShopView` 与 `NPCShopSystem`；渡口 `Search_A` 原交互组挂通用商店，沿用浮舟好感门槛，会话销毁时关闭对应商店并移除子项。游戏版本变化导致官方 View 缺失时，通用商店保留缺失提示，不能据编译成功推定界面存在。每项居民服务都要有装置兜底，居民生成失败的那一趟服务也不断线。
- `SkyIslandSession.cs` 主文件有行数上限，新批次的接线挂到 `SkyIslandWorldStory` 等 owner 上，不往主文件加；落脚点与坠落捞回在同一 partial 的 `SkyIslandSessionFooting.cs`。
- **落脚点必须站得住**：地面探针只把净空的落点（`Blocked`，墙体层胶囊，口径同头目冲步落点）记成 `safePosition`；同一处连捞 3 次换成地标锚点并记一条带坐标的 `FALL_RESCUE_LOOP`。落点自己站不住时捞回去会再掉一次，人在原地弹球（2026-09-16 第八轮 F3 在 `EnemySpawn_C` 一步之内连捞 11 次，步骤还记 PASS）。捞回次数经 `RescueCount` 进 F3，一步之内 ≥3 次记红。

## 5. 岛内 F3 验收套件

- 主套件从基地出发、收尾切图，天空岛不能用。岛内套件要求人已在岛上、只在岛内跑、收尾不切图。
- **只读**：不写剧情、不搬玩家、不刷怪、不开箱、不写运行标记、不给无敌、不跑全宿主清理。`SkyIslandValidationSuiteGuard` 用禁用清单钉死，并区分纯函数 `SkyIslandStoryRules.TryApply`（允许）与会落盘的 `SkyIslandStoryService.TryApply`（禁止）。
- 判据不成立时抛 `SkyIslandSkipCase` 记 SKIP，不记 PASS；会话中途结束后的用例记 SKIP 并附原因。
- F3 只在 Dev 构建可用（编译命令见根 `AGENTS.md` §2；只读用例代码编入正式构建但不可达，演练与全自动入口整份 `#if BOSSRUSH_DEV`），验收完换回正式构建再部署。
- 会改状态的检查（刷怪、强制夜里、弹对话）不进只读套件，进 Dev 演练套件；演练的隔离、还原与不落盘规则见根 `AGENTS.md` §4.17。
- 全自动实机回归（根 `AGENTS.md` §4.17 第三档）在岛上只经两个 Dev 入口文件动会话与存档：`SkyIslandSessionAutotest.cs`（先核地面再瞬移、兜底返航）与 `SkyIslandStoryServiceAutotest.cs`（整份清空 / 还原剧情，只走共享 store 与协调器）。两者整份 `#if BOSSRUSH_DEV`、写入口第一句过 `AutotestWriteAllowed`；剧情阶段推进只走生产入口（`TryApply`、`RecordEncounterCleared`、`RecordNote`、`SkyIslandFieldcraft.LightLamp`）。步骤表里写的标记、居民站位、采集点、面板与字幕文字要对得上生产代码（`SkyIslandAutotestTableGuard`）：改了这些名字或文案，同步 `Assets/Data/SkyIslandAutotest.json`。

## 6. 场景、布局与打包

- 改 `ArtSource/SkyIsland/*.json` 不等于改了游戏里的场景：生成器 → 作者工程重打包 → 判包 → 部署，每一环留证据。
- 岛位、障碍、聚落摆件、铺路、布景、门与木牌的坐标统一经 `tools/sky_island_frame.py` 换算。导航与聚落互相依赖，要反复跑到标记不再移动。挪内容锚点时连门的位置一起看「开门前从哪边够得着」（`SkyIslandGateNavigationPropertyTest`）；岛距一变，按旧岛距调的触发、追踪半径全要跟。
- 贴路、靠墙这类语义化摆放不要用 `tools/sky_island_dressing.py` 的 `PlantingSpace.free()` 当可放判据：它是给植被远离路径撒点用的排除语义，会全部拒绝。

- 道路回放 `ArtSource/SkyIsland/road_layout.json` 的合并面，修改登记模型先 `--prepare-roads` 重测实际包络再烘焙；家具用最终道路与实际模型尺寸定位，不能用中心点或旧名义半径保证整件模型净空。具体构建顺序见 NAVIGATION.md。
- **按坐标画的东西一律走统一摆放裁决**（2026-09-30）：地标零件、码头货箱、村景灯柱与花丛、灯标记铜灯、岛缘散布树石花、Tripo 锚点件都经 `fitted` / `PlacementSpace.fit`——量实际网格在身体层（离地 0.06–2.2 m）与上层的截面，查最终路面 + 0.2 m 路缘、桥口直段、门口、玩法标记、运行时物件（`ArtSource/SkyIsland/runtime_placements.json`）与先摆的硬物截面；挡住就近平移，找不到就撤下并记 `propOmissions`。花草最后撒，`PlantingSpace` 经 `blocked_circle` 看得见前面的硬物。新增按坐标画的件必须走 `fitted`，`SkyIslandSceneCleanlinessPropertyTest` 钉住名单与发射顺序。
- **全岛净空证据**：`generate_sky_island.py --audit-ledger <目录>`（实例台账，不写作者工程）→ `tools/sky_island_scene_audit.py --compact ArtSource/SkyIsland/Validation/sky_island_scene_audit.json`（压路 / 互穿 / 悬空 / 陷地 / 伸出岛缘 / 挡桥口门口交互点 / 运行时物件 / 共面闪烁）。设计上就接在一起的只能登记进 `DESIGNED_CONTACT` / `DESIGNED_KIND_CONTACT` 并写理由，不放宽判据。C# 运行时落点数据改了先跑 `tools/sky_island_runtime_placements.py`；导航重烘后跑 `tools/sky_island_patrol_slots.py`（巡守槽位必须落在新导航三角形中心，JSON 与 C# 兜底一起写）。巡守槽位从导航派生，生成器**不给它让位**（`DERIVED_RUNTIME_KINDS`），否则几何 → 导航 → 槽位 → 几何成环、重跑结果随上一轮槽位漂移；其余运行时物件来自固定数据，照常让位。
- **出击场景只按可见硬网格建碰撞**，`COL_Wall_` 挡盒不进 raid：想让一件东西「只看不上」只能改几何或撤下；桥面导航不按摆件挖洞，桥面上不要立实体摆件（中继平台灯只能坐在护栏线上）。Unity 碰撞校验报 `navigation_sweep_blocked` 时，把报告交给 `build_sky_island_collision_navigation.py --physics-report` 再烘一次。
- 实体几何修改后重烘焙 `ArtSource/SkyIsland/collision_navigation.json`；发布 NAV 由实际硬质网格身体高度切片得到，绑定布局与全部生产硬物（含桥梁）的指纹；生成时重新枚举当前硬物名称集合，新增 / 删除 / 硬软转换不得沿用旧名单验签。`--prepare-navigation` 只准备输入，不覆盖生产 FBX。完整重建命令与验证见 `ArtSource/SkyIsland/NAVIGATION.md`；旧设计导航不能替代发布侧 PhysX / 剧情门检查。
- 导航网格顶点硬上限 4095，超了进岛前就抛异常。余量按运行时 `mesh.vertexCount` 算，不按 UnityPy 离线计数。
- 中继平台是桥的一段（中心标记 `Relay_<桥 ID>`），不是新岛：`RegionBit`、`COL_Ground_<岛>`、门语义都不因它改变。
- 布局、聚落规划、小地图、验证台账与 C# 门坐标、遭遇标记互相引用：先在草稿目录里整条跑通（`SKY_ISLAND_SETTLEMENT_PLAN` 覆盖规划路径，小地图脚本有 `--layout` / `--out-dir` / `--out-json`），再整体换进仓库，避免别的会话看到半红的守卫。
- **重打包不是隔离操作**，会把作者工程当下的全部资产一起发出去：打包前看作者工程资产的修改时间；打包后用 UnityPy 读已构建 bundle 与上一版逐项对照，再跑 `python tools/verify_sky_island_bundle_shaders.py`。作者 / 仓库 / 游戏 Mod 目录三份 SHA-256 写回 `ArtSource/SkyIsland/Validation/raid_deployment_hashes.json`。
- Unity 批处理：先确认没有别的实例占用工程；每步单独执行并检查退出码与产物，不用分号或 `&&` 串联（会把失败伪装成成功）。Blender 后台加 `--factory-startup --python-exit-code 1`，并在日志里找 PASS 标记。
- **运行时小件**（告示牌、木栅、航路图架、信鸽、采集物、归航阵）从观感包的小件架上取：`SkyIslandKit.Take(名字)`，不再用基本体拼。加一件要同时登记 `SkyIslandKit.Pieces` 与 `tools/sky_island_surface/kit.py`；归航阵画多大就按多大判（`ModelRadius` = `ExtractionRadius`）。
- **运行时特效小包 `skyisland_fx`** 独立于场景包：作者工程 `SkyIslandFxBundleBuilder.BuildOnlyAndExit` 打包热浪折射、泥面流动材质及其着色器，包里还留着三件旧搜刮箱网格，运行时已不读，下次重打这个包时连同 `tools/sky_island_loot_crates.py` 一起去掉。产物复制到 `Assets/ui/skyisland_fx`，正式编译脚本部署。重打它**不会**把场景与其它资产一起发出去，想加运行时特效材质优先放这里、别动场景包。透明特效着色器只写一个 `UniversalForward` pass（Deferred 下透明物体走前向，不需要 GBuffer pass）；采样 `_CameraOpaqueTexture` 的材质只在 `SkyIslandFxAssets.SceneColorAvailable()` 为真时启用，否则退回粒子版（`SkyIslandFxBundleGuard`）。
- **观感层 `skyisland_surface`**（2026-12-24）：岛上看得见的全部来自这个包，由 `SkyIslandSurface` 在 `root.SetActive(true)` 之前放进岛场景；场景包 `sky_island_raid` 只剩碰撞、导航和玩法标记。它里面的旧可见件（`VIS_*`）进岛时按包里的 `retired.txt`（头一行是件数，往下一行一条名字规则）拆掉网格与渲染两个部件并放出内存，物件和挂在底下的碰撞留着；有一件没登记、件数对不上，就是两份包一新一旧，当场报错不进岛。
  - 只改观感就重出这个包，不动场景包：`tools/sky_island_surface/` 按 ground → paint → leaves → terrain → falls → plants → sheets → themes → dressing → roofs → carpentry → masonry → airship → waterwheel → walls → facade → bodies → dome → chimes → plants（有房子的岛再出一遍）→ produce → life → restock → gulls → kit → curtain 出网格与贴图（`carpentry`、`masonry`、`plants`、`dressing`、`falls` 会清掉后面几步写的件，重跑它们就要接着往后跑；`life` 会重写会转的件，`restock` 必须在它后面；动过硬件或树根，`restock` 之后接 `sink.py fit`），`run_surface.py --chart` 俯拍、`chart.py` 画地图，最后 `run_surface.py` 打包、判包、写进 `Assets/SkyIsland/`。
  - **重出网格先写暂存**：几个会话共用工作树，一张张换会让别人的守卫红一阵。`work.py begin` → `export SKY_OUT=<打印的目录>` → 跑造形脚本 → `work.py commit`，清点过了才一步换进 `out/`。贴图和地图原地写，不走这里。
  - **旧模型逐件点名**（`leftover.py`，打包前后各跑一遍，不过就不打）：旧可见件必须全部退役，退役的每个零件都有新件顶上；新网格照抄旧外形超过三成要在 `COPIED` 里写理由，裁一刀、改个名再用也会被认出来；换料按同款对号时三角数、面积、高长宽都要对上（`bodies.audit`）；碰撞对账差出半米以上要在 `solid.KNOWN` 里写理由。着色器与打包脚本在 `ArtSource/SkyIsland/surface/`，用小工程 `Build/sky-surface-unity`，不占作者工程。
  - 所有世界着色器都是真正受光的 `Lit`：日光、阴影、灯光交给官方延迟管线，天光自己补。包缺、着色器不可用、旧件认不全都当场报错，不退回旧样子。新网格不留可读的第二份（打包脚本的 `Seal`），地图图的边长取 2 的幂才压得动；要在运行时读顶点的件别放这个包。石、铜、瓦、墙、土、地面按世界坐标铺贴图，打包时去掉 UV；`_Skin.y` 为 0 的材质（木、布、树皮、瓜果）读 UV，换铺法时两处一起改（打包脚本的 `Mapped`）。
  - **看得见的和撞得到的要对齐**：场景包打包时名义盒 `COL_Wall_*` 全部销毁，每个硬的旧 `VIS_*` 网格换成一份与表面一比一的 `COL_Wall_Mesh_*`；`Flora` / `Paving` / `GroundDetail` / `Geology` 与 `SoftMaterials` 名单里的材质没有碰撞。所以撤掉、挪动旧硬件会留下空气墙，新立的硬件会让人穿过去。动了硬件就跑 `tools/sky_island_surface/solid.py`（逐岛列出「撞得到看不见」「看得见撞不到」，只算主角走得到的地方）；非立不可的硬件经 `geo.blocks` 写进 `out/blocks.json` 自带碰撞盒，只许立在导航网本来绕开的地方。走路范围里只加软的花草，岸石只摆在边界外、露出地面不超过 0.32 m；重做的石头木件不得明显超出或小于原件轮廓。
  - **人会不会陷进看得见的东西里**另核一遍（`sink.py`，打包前自动跑）：照人的胶囊从寻路网漫水，不看材质和名单。树根梢、散石、麻袋用 `sink.py fit` 配贴合的矮盒子（`Snug##`），成片的矮石登记在 `oddments.LOOSE`；盒子不许压寻路网。路面上的菌子不补碰撞，会堵敌人的路，改由 `SkySolid` 让伞盖跟着玩家的脚陷下去（`CapGive`，0 就是撤掉）。
  - **抬得上脚的和翻不过去的**：人抬脚一次最多 25 厘米、不陡于 45 度的面就站得住，矮盒子不能和旁边的石座、矮根凑成台阶；门阶斜面、垫高的矮盒和池角堵口都由 `steps.py` 写进 `blocks.json`，翻不翻得上、进去出不出得来拿 `climb.py` 查。`sink.py fit` 会把 `steps.py` 写的冲掉，跑完一定接着跑 `steps.py`，再跑 `climb.py`，顺序不能反。M 地图的红瓦和池水在 `chart.py` 里照现场的颜色单独上色，动了屋顶或池子要重出地图。新立的半身掩体和两处能走上去的台阶在 `footholds.py`：只落在旧散石的空圈里，造形由 `restock.py` 一并写盘，盒子由它自己写进 `blocks.json`；瞭台扶手上头的四只盒子不许删。
  - **旧 Tripo 小物件整批重做**：生活摆件在 `life.py`（零件 `lifekit.py`），货箱、掩体、花箱、街灯、旗杆、断柱、石碑、晶簇、钟架、亭柱这些在 `wares.py` / `relics.py` / `landmarks.py`（工具 `warekit.py`），生成器拼的方盒子（石灯笼、收信亭、彩旗、店招、故事墙、栈桥灯、祈愿灯、星环、护栏柱头铜帽）在 `oddments.py`，码头货箱和集市货台桌凳在 `yard.py`，桥边崖边的白鸥在 `gulls.py`，`restock.py` 按旧件一只只对出来的位置、朝向、大小并网写盘，清单 `wares.json`。改样子只改造形函数，外形照旧件轮廓收；改完跑 `solid.py`。会转的件（小风车、校准后的风杯）写进 `vanes.json`，由 `SkyIslandSurface` 转；会飘的布用 `lifekit.flutter` 把离拴点多远写进顶点透明度，`SkySolid` 的 `Place` 推开它，画面和投影两遍都得走 `Place`。
  - 房子整栋翻新（瓦、墙、窗、窗灯）但外形不动，立面只贴着原墙面；室外不做墙体虚化，只有树冠、粗树干和比玩家高 12 m 以上的高物会让开一个洞，离镜头 9–15 m 以内整块淡掉。
  - 云海在官方视野遮罩之外会被压成一片黑：进岛把遮罩收到镜头看得见的地面为止，离岛还原；雨天、雪天官方远雾会把云海糊平，岛上另有一份低优先级的雾配置（在官方底雾之上，在受击和头目光环之下）。夜里云海和远处天色压到四成，`SkyCloud.shader` 与 `SkyIslandLighting.HazeColor` 用同一组系数，要改一起改，不然云边会露出一圈亮边。
  - 延迟管线没有环境反射探针，金属不补一层映景就像一块黄泥：铜件走 `SkyShine`。
  - 着色器改完先离线编一遍再排 Unity：`_SkyIsland*` 由 `SkyIslandLighting` 写，`_Sky*` 由 `SkyIslandSurface` 写，两边名字守卫会对。
  - **切图过场的登云码头小景**是单独一包 `Assets/arenas/skyisland_curtain`：`curtain.py` 出网格，`run_surface.py --curtain` 打包、判包、出三种光的预览。约定（`Camera` / `Sun` / `DuckSpot` / `Diorama`）见 `Utilities/Curtains/BossRushCurtainStage.cs`；着色器和岛上是同一份源，`SKY_CURTAIN` 下全局量取定数。
  - 可进的亭室（`SkyPavilionRooms`）给屋顶加件时，要在装配阶段挂进旧的 `BLD_*_Roof` 组，进亭才会一起收起；别的件不许留在亭室正上方，否则进去以后浮在头顶。
  - 守卫 `SkyIslandSurfaceGuard`。
- 光色与天色只认 `SkyIslandLighting.Presets` 一处（2026-12-24 换观感层后收口）：岛上看得见的东西都读它写出的全局量，远处天色由 `SkyIslandLighting.HazeColor` 从日光和天光算出。改光色只改它，改完进岛读全局量并量画面像素。还留着三处旧硬编码，改 `Presets` 它们不会跟着动，也不报错：作者工程构建器的预览光、仍在画的旧件所用旧着色器里的 haze 与兜底天光、观感包样张模式自带的四档；只影响作者预览、旧件和离线样张。颜色按线性写；`Light.color`、`RenderSettings.ambient*` 按 sRGB 存，写之前先转。画风基准是原版暖琥珀色带，材质 `_BaseColor` 全白、颜色在贴图里（`ArtSource/SkyIsland/VANILLA_GRADE.md`）。
- **天气与影子**（2026-12-24）：阴雨、风暴只压日光**强度**、影子发虚、天光变灰，日光色一点不动——判昼夜、路灯亮灭、自发光都按日光色算。干湿与雨量由 `SkyIslandLighting.Overcast` 给出，会话递给着色器（`_SkyRain`）；新写的实体着色器在收尾处调一次 `SkyRain`，最后一个参数是湿了亮不亮：石面、土路 1，木头 0.60，草、瓦、布 0（只变深，亮了就像刷漆）；过场变体里 `_SkyRain` 是定数。自己造的太阳必须挂官方那套柔影 `RaidOfficialLighting.AddOfficialShadows`（先停用、配好、再启用，配置是副本，离岛销毁），不然岛上的影子比别的图硬一截。影子只画到镜头前 66 米（`ShadowReach`，画面里同层地面最远 57 米），画质里关了影子就不碰；管线资产是全局的，离岛必须把距离和淡出还回去。
- **颜色进贴图**（2026-09-30）：每个环境材质一张平铺手绘贴图 `<材质>_handpainted_mat.png`，由 `tools/sky_island_surface_textures.py`（`generate` 出底纹、`bake` 在线性空间定级）生成，清单 `ArtSource/SkyIsland/surface_textures.json`，生成器的 `TILED_TEXTURES` 从清单派生、tint 全为 1；原有平铺材质一律 1024²（不许降纹素），新增调色板材质 512²；新增调色板材质要一起进清单，不要再加没贴图的纯色材质。自发光色走 `emissionRgba`（作者构建器读），材质定义只在 `generate_sky_island.material_definition()`，整图与模型库共用。着色器自发光按日照压暗（晴昼约三成、星夜全亮）。
- **路灯夜里亮并照亮周围**（2026-10-01，2026-12-24 改）：地面、草木和物件都受光后，路灯就是真点光源：`SkyIslandStreetLamps`（会话持有，白天 O(1) 早返）按玩家附近的 `NightLamp_*` 场景标记点亮最近的几盏，同时最多 `MaxLights`，不投影；不再有着色器里的灯数组。新增发光灯具要在生成器里 `lamp_light(kind, position)` 登记灯位（摆放裁决会同步平移 / 撤掉），Tripo 灯的灯罩玻璃走 `sky_island_surface_materials` 分面并登记玻璃中心；守卫 `SkyIslandStreetLampGuard`。
- **Tripo 件法线与图集**：`_stamp` 焊接后按 40° 切硬边求 corner normals（只对 Tripo 专属材质；回退到调色板 / 平铺材质的件照旧合批）；法线按焊接顶点上的平滑扇区（共享一条 <40° 的边即同扇区）求平均，平滑边两侧逐位相同、不留折痕；面的朝向取源绕序与 bmesh 定向里相邻冲突少的一份（bmesh 在非流形边处会整块翻反），瀑布水 / 石分面也先在整件上求同一份法线（`sector_normals`）。要带自己法线又用平铺贴图的件（岛缘卵石 `rock_b`）走 `TILED_ALIASES` 别名材质单独成组（`Pebble` 跟随 RockLight 的贴图）。图集高清版用 `tools/sky_island_tripo_textures.py` 从留存原件重导（与现有图集相关系数 < 0.9 拒绝），不重跑 `sky_island_tripo_import.py`——那会重新减面、改包络，连带道路与导航重烘。
- **官方地图按现场俯拍重画**（2026-12-24）：场景包里仍是按几何烘焙的旧图（中心、分区偏移与裁切都以它为准），进岛后 `SkyIslandMapFog.Repaint` 换成观感包里的同名 13 张，世界边长照图反推，离岛换回。地面、道路、建筑或摆件一变，就重跑 `run_surface.py --chart` 与 `chart.py`（`map.json` 记着地面指纹，对不上守卫就红）。不设 `MiniMapSettings.combinedSprite`：官方一见到它就把分区图层全藏掉。
- **贴地圈与预警地块是笔触**（`SkyIslandBrushTextures`，`SkyIslandGroundRingGuard`）：圈带一笔扫成（粗细有变、枯笔带丝、外沿淡墨），地块是晕开的一片；潮闸镇、望月川、Mode H 的圈共用。只换图不动半径、带宽与判定，中线两侧各 10% 必须始终是满的（F3 沿中线取样判覆盖率）；光柱、供能线这类直线在 `StraightLine` 里改回等宽。
- 场景包里的旧图：布局几何一变，`tools/build_sky_island_minimap.py` 会拒绝旧底图：重走 `tools/sky_island_minimap_art.py` 的 reference / generate / align，或加 `--flat`。

## 6.1 自研出击地图读图通则（天空岛 / 潮闸镇 / 末班编组站共用，2026-11-12）

来由：玩家反馈「边界不明；分不清哪些能挡子弹、哪些是贴图；没有掩体拉扯；莫名其妙卡脚」。三张图同一口径，新图照此做。

1. **看得见的硬质实体必须摸得着（owner 2026-11-13 更新）。**建筑墙体、门框/横梁、立柱、车辆、桌柜、设备、栏杆与硬质摆件都要有匹配外形的非 trigger 碰撞，低矮、装饰用途或合批不能成为缺碰撞的理由。贴纸、光、雾、水和明确柔性的草叶按各自语义处理，不能用软类豁免硬质障碍。薄附着物可由其承载实体统一覆盖，不要求每个 renderer 单独一只 Collider。
2. **有实体也要能正常通行。**低矮物按真实主角跨步、坡度与脚点验证跨越，不能为防卡脚只删碰撞却留下能穿透的硬质外观。需要调整时改几何、位置、路径或移除对应可见物；门洞、桌腿空隙、桥下与楼梯不能用整件 AABB 粗盒封死。玩家阻挡与子弹/射线层按官方用途分别配置。
   - 旧版 `map_readability_audit.py` 的 0.12–0.6 m 高度排除和历史 `LOW_LIMIT` 数据仅表示旧地图的通行设计，不能继续当新地图/新内容的实体覆盖标准，也不能据其 PASS 宣称所有可见硬物都有碰撞；迁移时单列既有内容边界和实际制品验证。
   - 0.8–1.4 m 的是半掩体：用 `RaidHalfCover` 挂贴身触发区，玩家贴着能越过它开枪（官方 `HalfObsticle` 语义，共用补丁 `BossRushProjectileInitPatch`）。
   - 1.4 m 以上是全掩体 / 墙。
3. **碰撞贴合可见模型。**取模型自身的有向包围盒或胶囊，每边外扩不超过 0.15 m。不用逻辑网格方盒、旋转后的轴对齐包围盒，也不按顶点高度阈值成批吃三角面。看起来一样的东西碰撞也一样（同一种系缆桩不能这里有实体、那里没有）。
4. **边界是实物。**可玩区边缘放连续、可见、读作「过不去」的东西（护栏、围栏、消波块、浮标线、石沿），空气墙紧贴其后，M 图画实线。不再做「地面无缝渐变到图外，靠空气墙挡人」。
5. **战斗区要有掩体、要减杂件。**遭遇点、Boss 场 15 m 内要有可绕的全掩体和半掩体；同屏（约 28×20 m）里没有玩法作用、又容易被误认成障碍的中等高度杂件优先删。
6. **离线审计**：`tools/map_readability_audit.py` 按 1–3 条逐件判定，三图各有一个 `*ReadabilityPropertyTest`。登记例外必须写理由，不放宽判据。
7. **不许有共面重叠**（2026-11-12 末班编组站「很多地方一直在闪」）：地面拼块、磨损层、地面漆、铺板、相邻实例应核对真实共面与当前相机深度精度；近间距是排查线索，不是固定 1 cm 的通用闪烁判据。先区分可见上表面和被遮盖的内部接缝，不对整图反复抬高。末班编组站在组装时排层号、着色器按层把深度往镜头推（末班编组站 `build_lastshift_blend.py` 的 `layer_coplanar` + `LastShiftLayerBias`）。组装报告里同层重叠必须为 0；小三角面和窄交集同样参与，只用数值容差排除退化面，不用可见面积门槛漏检。分层单位是「对象里的连通块」，不是对象：原型常把一整片院落的地坪、枕木、油渍并成一张网格，块与块在同一张网格里互相压着（2026-11-13「还是闪」）。原型里 `transparent` + `depthWrite:false` 的顶点 alpha 贴花（磨损、油渍、水渍）不进分层、保留原 alpha，Unity 侧建透明队列、不写深度的材质；按不透明画就是实心大色块并互相抢深度。
8. **地面碰撞的落差要竖直**（同日「连接处卡脚，翻滚才能过」）：高度场碰撞的顶点不能放在格心连成一张——梯段 / 坡道侧面、坑沿会变成横跨一格的隐形陡坡，伸进旁边可走格。每格一块平面、落差处在格边立墙（末班编组站 `BuildGroundCollider`）。单面网格碰撞（楼面、桥面）逐个三角形核对朝上，朝下的从上面踩不住。
9. **离线走格**：构建后用和主角同尺寸的 CharacterController（半径 0.3、身高 1.0、跨步 0.25、坡度 45°）在相邻可走格之间来回走一遍（末班编组站 `LastShiftWalkSweep`）；地面破洞、只碰地面碰撞就走不过去的卡点必须为 0。Dev 卡脚探针在动作进行中（近战、换弹、读条）不记。敌人站位、守岗圈心与刷怪点另要避开楼梯 / 坡道的水平占地（外扩约 0.8 m）：台阶是实心体，运行时贴地查询取到地面高度，胶囊就卡在台阶里；离线导航三角形和碰撞盒都查不出这一类（2026-11-13 末班编组站北公路卡口四个站位全压在跨线桥楼梯上、整处没开，`LastShiftSquadPlacementPropertyTest`）。
10. **头顶的东西人在下面时要隐藏**：可进的楼之外，雨棚、廊桥、悬挂物也按区切出屋顶组、放触发区（往镜头反方向多放「顶高 / tan 55°」一截），交给 `RaidIndoorRoofs`；可进的屋子里要有室内光：自研着色器的灯数组只照环境，主角、敌人、掉落物是官方材质，角色补光要对照官方室内渲染路径；末班编组站和潮闸镇通过 `RaidOfficialIndoorLighting` 复用官方 `SodaPointLight` 组件及活动相机的 `SodaLight` pass，不能仅凭建了普通 `Light` 就验收通过。官方场景会卸载时，需在转场前持有灯的共享资源，由本图 owner 释放。交互提示放在物体本身（面板 / 把手 / 箱面中部、NPC 胸口），不一律 +1 m。

11. **先复用官方，再做最薄的地图适配。**新图立项时按场景加载、时钟天气、角色光照、遮挡、交互、物品、AI、音效、水体、地图、存档 / 死亡逐项登记当前官方入口、现有桥、唯一 owner、清理、失败降级与 L1/L2/L3 证据；已覆盖的入口不复制一套。自研差异写理由，禁止以类名相似替代官方调用核实。步骤见 `docs/architecture/官方能力复用与自定义地图接入规范.md` 与 `docs/guides/new-map/`。
12. **资源跨图与天气权威。**源场景卸载前捕获安全叶节点；停用模板和每趟实例分 owner。新独立出击图通过 `RaidOfficialLighting` 让官方天气管理实时太阳，自研材质只镜像；天空岛既有专属风格不因此改写。缺资源记录具体降级，不宣称视觉一致；不强设全局天气、修改共享 profile 或新建覆盖全部场景的高优先级 Volume。
13. **草、闪烁、水体分开取证。**实际场景根与包对象列表、作者输入、渲染队列、透明度、共面面片分别核对。只清除已定位且不属于设计的节点；不以“像原版草”推断旧场景未卸载，不全局关闭官方草。不透明水的 Fresnel / 涟漪与透明地贴是不同材质合同，不能照过时原型批量改透明度。资源修补必须有可再现作者输入或幂等复放工具及构建后检查。
14. **官方通路也要验参数和叠加。**SodaPointLight 加法补光须按真实 shader 衰减、人物高度与房形核对总量，不能只凭 READY 或组件名判曝光正常；后备灯同步校准。阴灰画面须记录官方天气/时段、实际太阳、Volume 与相机 SunFogTD，`RenderSettings.fog=false` 不证明无雾，不凭截图强制晴天。取消油污装饰按精确目标同步源贴花/atlas 和实际包，不能损坏其余 alpha 合同、地面标记或实时阴影。
15. **门要从游戏镜头看得见**（2026-11-17 owner「门上面被建筑挡住了，要蹭门才知道哪里有门」）：官方默认机位俯仰 55°、偏航 −30°，从东南往西北看，北墙、西墙整面背对镜头，门外紧贴墙那条地也被楼体挡住（深约「楼高 × 背向分 / tan 55°」，再受墙长限制：窄楼上射线会从楼角旁边漏过去）。新图的门、招牌、柜台口优先开在朝南、朝东的墙上；必须开在背面的，登记门前区：主角站进去就收起本栋上部隐藏组，与进屋同一套官方 `ShadowOnly`、只限本栋，室内补光仍只认真正进屋（`RaidIndoorRoofs.AddDoorway`，潮闸镇 `TidegateDoorways` 写死布局门表并只给背向门登记，`TidegateDoorwayPropertyTest` 用光线步进复算被挡带）。不做全图室外虚化或视线裁切（2026-11-07 已撤）。原型自查要在游戏机位下逐栋找一遍门。

## 7. Wiki 与文本

- `WikiContent/{zh,en}/map__sky_island.md` 由 `SkyIslandWikiParityGuard` 按章节形状与语义锚点对齐，改一边就改另一边。
- 码位区间断言写整数常量（如 `0x4E00`），不写字面汉字或 `\u` 转义。

## 8. 命令

```bash
python tools/run_guards.py --filter SkyIsland
python tools/run_runtime_regressions.py --filter SkyIsland
python tools/verify_sky_island_bundle_shaders.py
```

执行回归里依赖官方 DLL 的夹具要能找到游戏程序集，环境变量见 `tests/AGENTS.md`。

## 9. 相关文档

- `ArtSource/SkyIsland/README.md`（资源与打包）、`OFFICIAL_SCENE_CONTRACT.md`（独立官方场景合同）、`NAVIGATION.md`（导航与重建顺序）。
- `docs/architecture/自研着色器与官方渲染管线约定.md`。
- `docs/guides/sky-island/天空岛_待人工验证清单.md`：实机验收从这里开始。
- `docs/guides/从零搭建自定义场景_Blender到Unity到Mod完整教程.md`：新增一张官方级 Mod 地图的完整流程。
