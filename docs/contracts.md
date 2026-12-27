# BossRushMod 外部契约与破坏性变更边界

> 本文件汇总 Mod 与玩家存档、配置、资源、官方游戏、外部服务之间的契约。改动前先按 `AGENTS.md` 的兼容性分类标注影响。

## 1. TypeID 与存档身份

- 自定义物品/装备 TypeID 使用 500xxx 区间。
- 已登记范围：`500001-500533`，空洞 `500009`、`500047` 不回填。
- 500483–500517 望月川（Dev 接入）。500490–500497、500508–500517 是收藏品，号段外按 TypeID 检索。500518–500520 望月川「合龙班」三件专属装备。500521 沙鹰刺客模组（沙漠之鹰转枪模组，捐赠物品，克隆官方 1293，插在官方沙漠之鹰 785 由本 Mod 补的 `Special` 槽里）。500522 折月（近战武器，克隆通用物品，叮当打造）、500523 一截龙脊（岚君背脊掉的材料，只用来打折月）。500524 望月、500525 月岚盔、500526 月岚甲（岚君断招与打赢掉，克隆官方 1286 / 43 / 2）、500527 召岚铃（工作台配方 `BossRush_StormBell`）、500528–500530 潮信 / 铁信 / 云信（三只岚使必掉）、500531 锚链炮、500532 道钉连弩、500533 帆刃（三只岚使掉，克隆官方 250 / 1289 / 1074）；六件有模型的都在 `bestiary_gear`，没载进来就不注册。下一号 500534。
- `500058` 已登记为便携安全区装置，`500059` 已登记为遗种蛋（遗种巢通用蛋，血脉写在物品 KV `PetNest_Lineage` 上，全谱系共用一个号）；`500060` 已登记为词缀熔石（词缀锻造材料，词缀身份写在装备 KV `AFX_*` 上），`500061` 已登记为鸭皇图鉴（图鉴面板入口物品，使用不消耗）；`500062-500064` 已登记为后山菜地种子（龙裔之种、龙皇焰种、幽魂孢子），`500065-500067` 已登记为后山出击餐（龙息果、焚心椒、幽影蘑菇）；`500068-500072` 已登记为天空岛物品（晴岚航徽、噬风之核两件纪念品，风标罗盘道具，归航菜便当、星苔药膏两种岛上特产；纪念品发放记录写在天空岛剧情存档的 `discoveredNotes` 里，id 前缀 `Keepsake_`）；`500073-500082` 已登记为天空岛内容批次三（云苔纤维、青穗草、浮木、残铜片、风晶碎片、星屑六种采集材料，晴岚风晶一件碎片凑整物品，风灯、驱风香、晴岚护符三种局内耗材；采集点与增益按出击刷新，不加存档字段）；`500083-500085` 已登记为天空岛内容批次四「云蚋」（云苔纱笠随身装备、风晶灭蚊灯局内耗材、药烟蒲扇岛上工具；放回蛙鸣池的蛙卵记在天空岛剧情存档的 `discoveredNotes` 里，id 前缀 `Frog_`，不加存档字段）；`500086-500089` 已登记为天空岛头目 / 岛主的专属装备（星铜护目盔、星炉背甲、星炉背囊出自岛主残星匠首，观星镜盔出自头目瞭台观星手；走装备 bundle `skyisland_boss_gear` 注册、全部登记掉落黑名单；首杀记录写在天空岛剧情存档的 `discoveredNotes` 里，id 为 `Lord_Foreman` / `Chief_Stargazer`，不加存档字段）；`500090-500102` 已登记为天空岛头目 / 岛主 R2–R4 的专属装备（根须面罩、藤编甲、悬根箭囊出自岛主悬根猎首，旧邮包出自头目截信人，青穗斗笠、蓑衣甲、谷囊出自岛主穗镰，静听耳罩出自头目听雨人，苔纱面罩出自头目蚋笛翁，镜纹甲出自头目镜中客，断风兜帽、断风披甲、断风行囊分别出自断风游猎 · 守 / 追 / 伏；同一装备 bundle、全部登记掉落黑名单；首杀记录同样写进 `discoveredNotes`，id 前缀 `Lord_` / `Chief_`，不加存档字段）；`500103` 已登记为失落的航向仪（Jeff 序章「云上的坐标」的交付物：零号区的断风游猎 · 守倒下后留在官方尸体箱里，带回基地交给 Jeff 换 5000 金钱与晴岚航线，交付即消耗；售价 0、登记掉落黑名单，不加存档字段）；`500104` 已登记为星阙（第六章沙暴冠军必掉的纯代码近战光棍，三段棍势，不进随机奖池，无专属 bundle）；`500105` 已登记为空仓地雷盒（图腾，同枪一轮装填中至少开火 6 次后打空弹匣放置延时地雷，不加存档字段）；`500106` 已登记为教导主任的点名册（天空岛登云码头的浮舟好感 3 级商店专属图腾，5 秒内直接命中 3 名不同敌人触发集体追伤，冷却 6 秒，不加存档字段）；`500107` 已登记为钟守节拍器（图腾，整匣换弹时单次节拍判定，成功仅推进官方装填计时；无声钟守好感 5 级、20 枚随身贝壳兑换，岛上与婚后基地一致；不加存档字段）；`500108` 已登记为回火液（重铸界面解除一条已固定属性的消耗品，克隆冷淬液 prefab、零新增 bundle；叮当商店好感 4 级 + 叮当好感 6 级一次性赠 2 瓶，赠送记录走好感 `claimedRewardKeys` 的 `tempering_solvent_lv6_gift`；登记掉落黑名单，不加存档字段）；`500109` 已登记为甩锅许可证（图腾，直接命中敌人挂 5 秒炸弹，携带者直接命中其他角色便转移，转移不刷新引信；浮舟好感 3 级的航前杂货出售，婚后基地与渡口装置共用库存配置；不加存档字段）；`500110` 已登记为残日盾片（蚀日花冠必掉图腾，翻滚后短暂正面减伤并充能下一次直接攻击；不进随机奖池，不加存档字段）；`500111-500115` 已登记为潮闸镇物品（阀门手轮任务零件、潮汐怀表纪念品、防水袋与鸭蹼脚掌两件随身装备、闸伯的信；零新增 bundle 克隆注册，`Integration/Tidegate/TidegateItems.cs`；五件全部登记掉落黑名单；信使用不消耗）；`500116` 已登记为淘沙响铊（沙老大专属尸体掉落，潮闸镇内使用标出最近未搜的退潮埋货，不消耗，不进随机池）；`500117-500118` 已登记为末班编组站物品（押运钢印：打倒押运长取得，下一趟开一次押运库铅封侧柜后消耗；末班票根：读齐三条线索得到，下次在仓库区剪票时交给余响收进图鉴，不可出售；零新增 bundle 克隆注册，`Integration/LastShift/LastShiftItems.cs`；两件都登记掉落黑名单；剧情事实写在 `BossRush_LastShiftYard_Story_v1`）；`500119-500218` 已登记为 100 件收集品（定义表 `Integration/Collectibles/CollectibleCatalog.cs`，按 TypeID 连续排列；官方出击图与自研三图的场景箱第一次开箱时按档次额外多一格，不进官方搜箱池，全部登记掉落黑名单；登记事实写在 `BossRush_CollectionBook_v1`），`500219` 已登记为收藏册（登记收集品的可用书，杰夫引导 590217 送一本后基地售货机上架，使用不消耗、不可出售）；`500220` 已登记为止语钟罩（图腾，80 点回充式护罩先于血量吃敌方伤害，挨打 5 秒后每秒回 20、打碎后至少 9 秒；无声钟守好感 5 级「钟守的铜钟罩」30 枚随身贝壳兑换，岛上装置与婚后基地一致；登记掉落黑名单，不加存档字段）；`500221` 已登记为祝融喷火器（第一件捐赠物品，献给「卢敖」：小、大能量弹都能装，同伤同穿，小弹 3 股短射、大弹 5 股长射，腰射宽而短、开镜窄而长；2026-11-28 起来路改为小明任务 590218「龙鳞里的火」，击败过龙皇后交一枚逆鳞换枪和蓝图，另可在工作台按蓝图自制；装备 bundle `zhurong_equipment`；登记掉落黑名单）；`500222` 已登记为蓝图：祝融喷火器（克隆官方「蓝图：AK-47」286，零新增 bundle；`ItemSetting_Formula.formulaID = BossRush_Zhurong`，工作台「配方录入」后解锁 Mod 注入的配方 1 逆鳞 + 4 赤核碎片 309 + 4 高级武器零件 663；配方解锁事实以 `BossRush_Zhurong_Acquisition_v1` 为准，不写官方配方存档键；交过任务、未录入时小明 `Merchant_Ming` 货架补一张，单价 20,000、库存 1，录入后撤下；登记掉落黑名单）；`500223-500447` 已登记为鸭科夫百兽志物品（2026-11-30，225 件，按类别连续：材料 46、消耗品 14、装备 54、蓝图 18、旗帜 89、小动物相关 4；常量 `Integration/Bestiary/BestiaryItemIds.cs` 只写起始号，其余按类别起点加偏移算出，`BestiaryItemIdsGuard` 核唯一、连续、件数与台账上限；这段号在百兽志发版前还没进任何玩家存档，名册改动时整体重排、合并回 main 时可整体平移，发版那次提交起冻结；全部挂官方 `Special` 标签并登记掉落黑名单；54 件装备的模型在装备 bundle `bestiary_gear`：27 个模型预制体 `Bestiary<键>_<Helmet|Armor|Gun|Melee>_Model`，岚染版复用本体模型，包里没有 Item 预制体）；`500448` 已登记为弹弓（2026-12-02，弹弓顽童手里那把：克隆官方劣质弓 357，ARR 口径装官方木矢 648，打中按 50% 几率挂官方 Cold 减速；弹弓顽童倒下 8% 另掉一把连同 12 支木矢；敌人那一把挂 `DestroyOnLootBox` 不进尸体箱；模型 `BestiarySlingshot_Gun_Model` 在装备 bundle `bestiary_gear`；百兽志号段已冻结，所以单独占这个号，常量 `BossRushItemIds.Slingshot`；登记掉落黑名单，不加存档字段）；`500449` 已登记为红绳铜铃（`NurseBell`，2026-12-07，与羽织聊天赠予的可无限使用便携召唤铃，零新增 bundle；999 耐久 `useDurability = true, durabilityUsage = 0`、180 秒冷却、售价 0、不可出售 `NotSellable`、借用图标 `collectible_sky_bronze_windbell`、`claimedRewardKeys` 键 `nurse_bell_gifted`；登记掉落黑名单，不加存档字段）；`500450` 已登记为随机传送药剂（`RandomTeleportPotion`，2026-12-09，小猪鲨 2026 年的研究成果，只随 12 月生日礼包送 3 瓶；克隆小件物品 prefab、零新增 bundle；可叠 10、使用 1.2 秒，传到当前地图的刷怪点（尸潮 / Mode E / F 用 Mode E 点，Mode H 用 Mode H 点，没有点表的地方在 25–90 米内找能走的地面，找不到再在 15–40 米补一圈），至少 15 米外；找不到落点时退还这一瓶；售价 0、不可出售 `NotSellable`、`Special` 标签、图标 `random_teleport_potion`；登记掉落黑名单，不加存档字段）；`500451` 已登记为小猪鲨的研究手稿 · 2026（`KeepsakeResearchNotes2026`，2026-12-09，收集品「年礼」系列第一件，品质 6、价值 12160，只随 12 月生日礼包送；不连在 `500119-500218` 的连续段里，`CollectibleCatalog.Get` 先按下标再扫尾部；「年礼」系列 `Droppable = false`，不进开箱额外一格、不算进 100 件集齐；登记事实仍写在 `BossRush_CollectionBook_v1`；陈列柜模型待 Tripo 出件后补 `.brcm`，图标 `collectible_keepsake_2026_research_notes`；登记掉落黑名单）；`500452-500460` 已登记为 NPC 委托给的九张蓝图 / 配方（2026-12-10，`Integration/NpcQuests/NpcQuestCatalog.cs`：叮当「龙火锻炉」给赤龙首、焰鳞甲、龙息、龙皇之冕、龙皇鳞铠、焚皇断界戟、焚天龙铳七张蓝图，阿稳「加急件」给腾云驾雾 I 蓝图，羽织「安神方」给安神滴剂配方；蓝图克隆官方蓝图 286、配方克隆官方配方 396，零新增 bundle，`ItemSetting_Formula.formulaID = BossRush_NpcBlueprint_<键>`，工作台 / 医疗站「配方录入」后解锁 Mod 注入的配方，材料总价值约为成品运行时价值的 2.7–2.85 倍；录入事实只在 `BossRush_NpcQuests_v1` 的 `recorded` 位掩码，不写官方配方存档键；不可出售 `NotSellable`、借用祝融蓝图图标 `zhurong_blueprint`；全部登记掉落黑名单）；`500461-500482` 已登记为第二批蓝图 / 配方 / 设计图（2026-12-10，同一张表 `Integration/NpcQuests/NpcQuestCatalog.cs`，号段与第一批连续、录入位接在后面）：`500461-500466` 是 Boss 低概率额外掉落的工作台蓝图（霜之哀伤、霜冠、寒冰铠甲出自官方「???」，雷神之角、雷霆战甲出自官方风暴区 Boss，噬魂挽歌出自幽灵女巫；只掉还没录入、身上也没带着的，走 `SetBonusBossDropHandler` 的同一格 roll 与 defer 协议）；`500467-500470` 是阿稳「加急件 -6 / -7」给的 3D 打印机设计图（折叠掩体包、应急维修喷剂、加固路障包、阻滞铁丝网包；克隆官方「设计图：电棍」1511，配方标签 `Printer`，材料以 3D 打印材料 1439 为主）；`500471-500482` 是天空岛居民委托给的配方与头目装备蓝图（晴禾：归航菜便当配方、青穗斗笠；眠苔：星苔药膏配方、苔纱面罩；折翎：藤编甲、镜纹甲；苇白：星铜护目盔、静听耳罩；浮舟：旧邮包、断风行囊；钟守：观星镜盔、断风兜帽；配方在医疗站、蓝图在工作台，材料多是岛上采的）；材料总价值约为成品运行时价值的 2.67–2.81 倍；委托给的丢了时在基地每个游戏日由阿稳补寄一次到快递站；其余同第一批（零新增 bundle、`formulaID = BossRush_NpcBlueprint_<键>`、录入事实只在 `BossRush_NpcQuests_v1` 的 `recorded` 位掩码（一个 int 的 0–30 位，现用 0–30 共 31 位，再加要给存档加第二个字）、不可出售、借用图标 `zhurong_blueprint`、全部登记掉落黑名单）；下一可用 ID 以 `docs/reference/Bossrush使用物品ID表.md` 实际末尾为准。

Breaking:

- 复用、删除、回填 TypeID。
- 改变已发布物品的 TypeID、存档 key、掉落引用。
- 把装备改成物品或把物品改成装备但不做迁移。

## 2. 配置契约

配置入口：

- `ModConfig`
- `StreamingAssets/BossRushModConfig.txt`（JSON）

已知配置 key 包括：

- `waveIntervalSeconds`
- `enableRandomBossLoot`
- `useLegacyBossLootProbabilities`
- `useInteractBetweenWaves`
- `lootBoxBlocksBullets`
- `infiniteHellBossesPerWave`
- `bossStatMultiplier`
- `bossHealthPercent`（SCHEMA+，2026-10-06）：整数 10–200，默认 / 旧配置缺省 100；ModConfig 键 `BossRush_BossHealthPercent`。仅在新 Boss 生成时应用生命比例，保留旧全局倍率，普通敌人与玩家随从不消费；战役额外显式缩放不重复乘。
- `modeDEnemiesPerWave`
- `disabledBosses`
- `bossInfiniteHellFactors`
- `enableDragonDash`
- `achievementHotkey`
- `useWolfModelForWildHorn`
- `enableDeathWraithSystem`
- `milestoneRestBonusSeconds`

`randomEventsEnabled` 默认 true，玩家可在 ModConfig 开关；不再被恒开策略覆盖。`backMountainUnlockAll` 旧字段保留兼容，正式构建恒返 false，不注册设置。

Mode H 保留唯一配置字段 `modeHEnabled`（当前默认 true，内容恒开策略），详见第 6.1 节。
**不存在也不得引入** `modeHRealWarehouseStakeEnabled`：真实押品没有开关，进入模式即知情同意（§22.1），`ModeHConfigApiGuard` 断言该符号一律不出现。

Breaking:

- 删除或重命名已有 key。
- 改变默认值导致旧玩家无操作时玩法明显变化。
- 改变值类型或单位，例如秒变帧、`KeyCode` 整数变字符串且无兼容解析。

## 3. 存档与持久化 key

- `BossRush_EclipseBloom_Introduction_v1` — `EclipseBloomIntroductionPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-10-22，`SCHEMA+`）。`accepted` / `defeated` / `completed` 均为布尔；缺 key 默认为未接取，未知 schema 或矛盾状态拒绝覆盖。死亡清空接取与击败事实并自动放弃官方任务，回基地可重新接取；交付完成后普通 37 号探索仍可每次出击刷新一只。只保存 Mod 事实，官方任务快照由共享投影核心过滤。
- `BossRush_Tidegate_Story_v1` — `TidegateStoryPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-11-05，`SCHEMA+`）。`letterDelivered` / `letterRead` / `watchDelivered` 为布尔，`pages` 为 0–15 的位掩码（闸工日志第 1–4 页）；缺 key 默认为全未发生，未知 schema、越界页码或矛盾态（读过信却没送达）拒绝覆盖。送达后没读、信又哪儿都找不到时每个官方游戏日最多补寄一次，不加字段。信、日志与收尾镜像进官方笔记图鉴（键前缀 `BossRushTidegate_`，见 §7.1 的 NoteIndex 例外）；没有官方任务。
- §10 已授权的望月川外区支线 590300–590349，现用 590300–590319，给予者 5920–5931。任务绑定和交付复用 NpcQuestRuntimeModule，编号独立追加，定义在 MoonwatchContracts，普通委托全局序号不跨段。只在望月川接、交。包裹的 BossRush_Moonwatch_Parcel 变量为任务号，普通纸箱无此变量。
- BossRush_Moonwatch_Zones_v1 — SCHEMA+，schemaVersion 1。MoonwatchZones 维护 goals 的 17 个目标位、pieces 的 14 个分项位（生产单、卡片、弹药箱、信件和仪表）、stamps 五位、findings 二十位、notes 六位、debt 0–6000、market、freeMailUsed。空槽按零或 false，越界与未知版本保留原文。接取和交付只读 NPC 委托分槽数据。
- `BossRush_Moonwatch_Visits_v1` — 望月川抵达次数，SCHEMA+，由 MoonwatchVisits 管理。schemaVersion 为 1，count 非负，缺键按首访，未知版本或无效计数拒绝覆盖。仅启用地图的构建在角色可操作后计数。gauge 为曾读水尺并撤离，duty 为十二位值班簿掩码，misses 为六组三位掉落计数。保留早期 Dev 的 notes / delivered 字段，不用作剧情权威。旧档缺字段取零和 false，越界拒绝覆盖。
- `BossRush_Moonwatch_Story_v1` — SCHEMA+，schemaVersion 1。pages 低三位对应放映单、废模、尾卷，第 4 位交片，第 5 位值班日志。hasReel 表示已取得且未交付，丢失后回基地复查，保留笔记。bell 为已领到站铃，greeted 为初遇。told 低三位依次为考古学家钩子、收尾脚印、纸月亮，缺 told 默认 0。旧档已听脚印只补说纸月亮，播完才将两个收尾位一起写入。权威为 MoonwatchStoryPersistence，NoteIndex 只镜像 BossRushMoonwatch_ 五页，写屏障后不改镜像。
  可选 misses 低 18 位对应闸刀、白头翁、套索、坐地虎、金喇叭、望舒，每人三位连续未得专属物次数。旧档按零，超掩码拒绝覆盖。
- `BossRush_LastShiftYard_Story_v1` — `LastShiftStoryPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-11-11，`SCHEMA+`）。`runs` 为安全撤离次数（≥ 0，大于 0 即回访、跳过首班教学），`notes` 为 0–7 的位掩码（打孔钳 / 旧录音 / 退件簿），`journal` 为票根已交给余响，`records` 为站台记录位掩码（下标见 `LastShiftStory.RecordIds`，只能往后加），`notice` 为基地告示已贴（只贴一次），`jeffAccepted` / `met` / `jeffDone` 为杰夫引导 590216 的接取、见过余响（对话或剪票上车）、交付，`told` 为余响已对哪几条带出的线索说过话（0–7 位掩码）（均 2026-11-11 同 schema 追加，缺键按 false / 0 读，`SCHEMA+`）；缺 key 默认为全未发生，未知 schema 或越界拒绝覆盖。本趟线索与记录只在编组站撤离读条完成时并入，阵亡不写。押运钢印与末班票根是真实物品，不进这个键。线索与收尾镜像进官方笔记图鉴（键前缀 `BossRushLastShift_`，见 §7.1 的 NoteIndex 例外）；仅已有 owner 授权的 Jeff 官方引导 590216，剧情事实仍以本 Mod 状态为准，不由此扩展其它官方任务。
- `BossRush_Zhurong_Acquisition_v1` — `ZhurongAcquisitionPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-11-28，`SCHEMA+`）。`accepted` / `completed` 为小明任务 590218 的接取与交付，`formulaUnlocked` 为祝融喷火器配方已在工作台录入；三键缺一或 `accepted && completed` 同真整份拒收，未知 schema 只读不覆盖。任务交付通过共享资产采集器把状态与实物变化同批保存。工作台 500222 登记保留脱槽原件，沿用同一资产采集器与保存协调器，将扣除与解锁同批落盘。保存成功才销毁原件和提示成功，失败恢复缓存及待写状态后归还原件。`IsFormulaUnlocked` 后置按 Mod 分槽事实回答，官方配方解锁表不纳入这把枪。
- `BossRush_DeagleSpin_Quest_v1` — `DeagleSpinPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-12-22，`SCHEMA+`）。`accepted` / `killed` / `completed` 为老吴任务 590370 的接取、局内目标与交付；三键缺一、没接先杀、已交还留着前两项都整份拒收，未知 schema 只读不覆盖。`completed` 同时就是工作台配方 `BossRush_DeagleSpin` 的解锁事实，不写官方 `Crafting` 存档键。
- `BossRush_StormStory_v1` — `StormStoryData.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-12-23，`SCHEMA+`）。`accepted` / `done` 为低 7 位位掩码（对应 `590350–590356`），`(accepted & done) != 0` 视作坏档；`seenMilestones` 为低 3 位（首岚使 / 三岚使 / 岚君）；`firstEnvoyDay` / `allEnvoysDay` / `lordDay` 为触发当天的日报期号（默认 `-1`）。缺键按默认全 0 / -1 读取，未知 schema、越界位掩码或矛盾态拒绝覆盖并建写屏障。官方任务与笔记快照均由共享投影核心与 Mod 权威态管理；交付时同批快照 `EconomyData` 与 `EXP_Value`。
- `BossRush_NpcQuests_v1` — `NpcQuestPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-12-10，`SCHEMA+`）。`accepted` / `done` / `kills` 三个按 NPC 链排的数组（原 11 串之后追加望月川 12 串，尾零可省，首批 3 串的旧档仍可读）：当前接着的第几条（0 = 没接）、已交位掩码、接着的击杀委托已打倒几只；`recorded` 为 31 张蓝图、配方和设计图的录入位掩码（下标 = TypeID − 500452）。数组短了按 0 补（以后加链不坏旧档）；越界、接着已交过的、没接却有击杀数或未知版本按坏档处理，建立写屏障，不覆盖原文。交付时用官方管理器生成 `EconomyData` 和 `EXP_Value` 快照，随任务进度同批保存。接取和单独记录击杀不采集这两项。
- `BossRush_Archaeologist_v1` — `ArchaeologistPersistence.StorageKey`，独立槽位 JSON，`schemaVersion = 1`（2026-12-04，`SCHEMA+`）。`met` 见过、`book` 图鉴已送、`chats` / `visits` 聊天与去百兽厅的次数、`told` 讲过的见闻（位掩码）、`accepted` 当前接着的任务（1–5，0 = 没接）、`done` 已交任务位掩码（5 位）。缺键即全新；越界、接着已交过的任务或未知版本按坏档处理，建立写屏障，不覆盖原文。
- `BossRush_BirthdayGift_<年份>` / `BossRush_BirthdayPetCake_<年份>` — `BirthdayCalendar.GiftKey` / `PetCakeKey`，官方 `SavesSystem` 布尔（2026-12-09，`SCHEMA+`）。前者为这个存档这一年的 12 月生日礼包（蛋糕 + 当年小猪鲨的研究成果 + 年礼收集品）已送到，整份礼包进入背包、仓库或快递缓冲之后才写；后者为这一年生日活动周（12-16 起 7 天）里遗种巢伙伴已经叼过一块生日蛋糕。缺 key 即未送。`BossRush_BirthdayGiftSent_<年份>` 是逐件交付的进度，旧档缺键按 0 读，交付失败时退回上一个已送达的件数。旧版每存档一次的 `BossRush_BirthdayCakeGiven_2024` 不再读写，老存档今年照样收到礼包。
- `BossRush_RaidTiers_v1` — `RaidTierPersistenceService.StorageKey`，独立槽位 JSON，`Version = 1`（2026-12-07，`SCHEMA+`，随 2.8.0 首发）。`Records` 为 `{MapId, LastSelectedTier, HighestExtractedTier}` 数组：`MapId` 是七张官方出击图的主场景 ID（`MultiSceneCore.MainSceneID`）或三张 Mod 图的身份 sceneID；两个档位都夹到 0–12，`HighestExtractedTier` 只在活着撤离时抬高。迷宫（`Level_SnowMilitaryBase_ColdStorage_Main`）自己没选过档时随 37 号（`ResolveTierOwnerMapId`）。缺键按全部 0 档读；读写经 `BossRushSlotJsonStore` + `BossRushSaveCoordinatorEngine`，不写官方存档键。
- `BossRush_ZombieMode_Meta_v1` — `ZombieModeMetaService` 的 `SaveKey`，独立槽位 JSON，`schemaVersion = 1`（2026-12-07，`SCHEMA+`，随 2.8.0 首发）。`medals` / `totalMedalsEarned` / `highestWave` / `totalBossKills` / `highestMilestoneWave` 非负；勋章圣所等级 `freeRefreshLevel` 0–2、`starterPurificationLevel` 0–4、`terminalDiscountLevel` 0–3、`eliteQualityLevel` 0–3、`banSlotLevel` 0–3，`starterFreePickUnlocked` / `engineerUnlocked` / `demolitionistUnlocked` 为布尔，越界读入时夹回。2026-12-08 零通货改造后字段名不变、含义改为：`starterPurificationLevel` 每级开局涌动充能 +25%，`terminalDiscountLevel` 每级每波多 1 次征用；这份存档发版前未进任何玩家存档，按改造后的含义冻结。缺键按全未解锁读。
- `BossRush_CollectionBook_v1` 由 `CollectionBookPersistence` 管理，按槽保存 JSON，保留 `schemaVersion = 1`。`registered` 按升序保存 `CollectibleCatalog.KnownRecord` 接受的 TypeID，含已登记的非连续号段。`paidSeries` 按升序保存已发奖系列下标，枚举只能在末尾追加。未知值、重复项、数组或布尔字段类型不符及未知版本均整册只读。旧档缺字段按默认值。`fullPaid` 表示全集奖金已发，`jeffAccepted` 与 `jeffDone` 保存杰夫引导 590217 进度。先暂存登记，奖金拒付恢复旧册。角色、仓库、缓冲、启用的宠物仓与余额快照先于登记事实写入同槽同一批次。切槽中止旧操作，系列加成仅在运行时生效。
  寄信、交表与 Dev 专用槽重置涉及物品。当前槽的主角物品、仓库、待取快递及剧情须同批进入缓存；确认谢礼已有归属、剧情写入并回读成功后才消耗怀表。缓存发布失败恢复旧缓存与物品；物理写盘失败保留完整的新状态等待重试，切槽不转移待办。重置只移除指定剧情物品，容器内的普通物品仍可领取；不改变 schema。

新持久化 key 使用 `BossRush_` 前缀，避免与原版或其他 Mod 碰撞。

Mode G 冻结 key：

- `BossRush_ModeG_NemesisRecord_v1`
- `BossRush_ModeG_Profile_v1`

两个 key 独立 typed Save。未知 schema、payload 不可读或 key 分类失败时只为对应 key
建立当前槽写屏障，不覆盖未来版本；另一 key 仍可独立保存。`StoreFaulted` 在本 runtime
单向 fail-closed，不能靠切槽清除。

鸭王征程 / 竞技场后山 冻结 key（M0 起）：

- `BossRush_Campaign_Progress_v1` — 章节进度、契约状态、线索解锁、已授予 token；2026-09-25 `SCHEMA+` 追加可选 `acceptedGuides` / `experiencedGuides` / `completedGuides` 一次性新内容引导 ID 数组，分别表示接取 / 已体验 / 已向 Jeff 交付；缺字段按空数组读取，`schemaVersion` 保持 1 以兼容旧档。
- `BossRush_BackMountain_Showcase_v1`（2026-09-22 `SCHEMA+`：新增可选 `sourceVersion`，缺失 = 1 老登记簿、2 = 官方枪械展示架 / 假人实摆；`schemaVersion` 保持 1，升版会让老档被 `EnsureLoaded` 永久写保护；语义改为「官方陈列柜里现在摆着的 Mod 战利品」，老登记簿只在基地找到官方柜时被覆盖） — 展示柜收藏
- `BossRush_BackMountain_RaidMeal_v1` — 出击餐待生效登记
- `BossRush_BackMountain_GardenRatchet_v1` — 槽位级 `bool`，由
  `GardenSeedInjector.RatchetSaveKey` 定义。缺键或读取失败视为 false，由当前解锁状态决定是否注入；
  解锁并注入作物后单向写 true，表示本槽可能已经种过 Mod 作物，以后即使解锁查询暂不可用也维持注入。
  它不是 JSON，没有独立 `schemaVersion` 字段；不得改名、重置为 false 或清掉旧值，否则可能使已种作物失去引用。
- `BossRush_BackMountain_StarterSeeds_v1` — 槽位级 `bool`（2026-09-23 `SCHEMA+`，`GardenSeedInjector.StarterSeedsSaveKey`）。缺键 = 起步种子还没发；
  菜地开放后主角在基地就绪时先写 true 并回读、再发三种种子各 2 颗。回读失败或一颗都没送出去时写回 false 以便下次重试；
  已发过的槽不再发。旧档没有这个键，第一次在基地就绪时补发一次。

常量单点分别在 `Campaign/CampaignTuning.cs` 与
`Integration/BackMountain/BackMountainConfig.cs`，由
`tests/CampaignSkeletonGuard.py`、`tests/BackMountainStructureGuard.py` 钉住字面值。

鸭皇图鉴冻结 key：

- `BossRush_Codex_v1` — `CodexTuning.StorageKey`，槽位级 JSON 字符串，`schemaVersion = 1`。
  已有条目的 Boss key、击杀进度与收藏身份属于兼容面；使用当前 `CodexCodec` 读取，
  缺键创建默认空数据，未知版本或不可读内容由共享存档门面建立本槽写屏障，禁止覆盖原数据。
  门面的 `StoreFaulted` 是本 runtime 的单向故障状态，不能通过换槽绕过。
  `CodexPersistence.Store` 只接受待保存快照，物理落盘由 `CodexSaveCoordinator` 负责。
  切槽／删档／槽位漂移必须同步复位目录、采集器及保存协调器，不得把上一槽的收藏带入下一槽。
  击杀在候选快照上修改，Store 接受后才发布收藏、同步目录和评估成就；拒写不改变当前进度。
  v1 的 entries 必须是数组，已有条目 key 不得重复或缺失；错误字段、非有限计时、超上限数组整体拒读，
  由共享门面保护原始数据，不能跳过坏条目或截断后覆盖。缺少可选统计字段仍按 0 / 空串读取。

以上两键于 2026-09-06 补齐登记（D-5，`SAFE`）：只记录既有实际格式，不增加字段或迁移数据。

晴岚群岛冻结 key（2026-09-08，`SCHEMA+`）：

- `BossRush_SkyIsland_Story_v1` — `SkyIslandStoryRules.StorageKey`，独立槽位 JSON 字符串，`schemaVersion = 1`。
  `flags` 保存两航标、四支线、三捷径与两个角色的互斥结果、终章；`visitedRegions` 的位 0–7 对应 A–H，
  位 8–11 对应 S1–S4；`clearedEncounters` / `discoveredNotes` 保存稳定内容 ID。枚举位与 ID 不随显示名变化。
  2026-09-16 扩展三个入口事实位：`PreludeAccepted = 65536`、`PreludeInstrumentRecovered = 131072`、
  `RouteUnlocked = 262144`；同日再扩六位岛上主线任务的接取 / 交付事实 `BeaconQuestAccepted = 524288` … `HomecomingQuestDelivered = 16777216`
  （`KnownFlags = 33554431`）。已解锁航线的旧槽按既有事实一次性回填对应任务位（`TryBackfillIslandQuests`）；Codec 拒绝「交付无接取」「交付无对应事实」「未解锁航线却有任务位」。既有槽只有出现旧旗标、到访、清场或手记任一真实群岛事实时才一次性补齐三位；
  完全空白槽不迁移。schemaVersion 与 key 保持不变，Codec 拒绝「未接任务却已取物证」或「未完成前两步却已解锁航线」的矛盾数据。
  `islandQuestMigrationComplete` 是可选布尔字段（2026-09-17，`SCHEMA+`）：缺省 false；存在但不是布尔值时拒绝解码。
  正常解锁航线 / 接取任务时置 true；旧槽回填只执行一次，已有任意岛上任务位时只标记迁移完成，绝不替玩家交付。
  钟庭事件解决且两端航标已亮即可在钟守处接「归航钟」，不必先回码头交「钟庭之争」；可先敲钟、就地交付，再顺路向浮舟复命。
  不保存 Unity 对象，不与 Campaign 或好感字段混用；未知版本、坏字段、矛盾结局经共享 store 建立写屏障。
  独立出击地图仅在会话确认无战斗时经共享 coordinator 保存；离岛推迟由 `SkyIslandStorySaveRecovery` 保留 owner 重试。
  纪念品发放按实际缓冲回执区分：寄存的实物与 `Keepsake_*` 收据同批保存，包含罗盘满包自动寄存；随身物品和材料消费仍随出击结算。交付期间冻结剧情采集，官方只采集而未写盘时，独立快照义务仍须驱动重试，不以 typed pending 已消费为完成。
  入口在同槽恢复 owner 尚未结束时不得创建第二个 store；换槽、同槽删档必须使旧会话失效。

成就现金领奖补偿（2026-09-22，`SCHEMA+ / COMPAT`，修 `CR-2026-09-21-007`）：

- `BossRush_Achievements` 和 `BossRush_AchievementRewards` 必须均读取成功后才允许保存。首次发奖先检查余额上限，已有收据可在余额已满时补交全局标志。支付同步回调切槽后禁止发布或回滚到新槽。
- `BossRush_AchievementCashIntent_v1`：全局字符串，空值表示无待结清领奖；非空采用 `1|slot|achievementId`，先成功落盘才允许发钱。其他槽不能接管未结清意向。
- `BossRush_AchievementCashReceipts_v1`：当前槽 JSON，`schemaVersion=1`，`receipts` 为已发现金的成就 ID 数组；缺键即空，未知版本、坏数组或重复 ID 建立写屏障。

`AchievementRewardJournal` 复用共享槽位 store 与保存协调器。现金快照与本槽收据同批持久化后才提交既有全局领奖标记，最后清意向。物理保存失败可在原槽重试，不重复到账；全局标记已成功但清意向失败时按已领事实补清。既有成就 ID、全局解锁/领取 key 与奖金不变。天空岛任务现金同样先确认实际到账，再把 `EconomyData` 快照与交付旗标交给同一存档批次；不得恢复为先交付旗标、后无保证发钱。

Dev 专用测试档的 `BossRush_Validation_AutotestSnapshot_v1` 保持 version=1，2026-09-22 增加可选布尔 `bufferCountsIncluded`（SCHEMA+）。新快照为 true，物品数量包括背包、仓库和官方收件箱 Buffer；缺字段视为 false。旧快照遇到相关 Buffer 物品时无法恢复测试前基线，必须保留恢复键并报告 `legacy_snapshot_buffer_baseline_missing`，不能按零基线删物。新快照先回收增量、核对三处总数并采集全部容器，成功后才清恢复键；任一读取或保存失败都保留恢复入口。

末日丧尸模式入场欠账冻结 key（2026-09-12，`SCHEMA+`，修 `CR-2026-09-11-019`）：

- `BossRush_ZombieMode_RefundDebt_Cash` — `long`，入场回滚时退不出去的现金总额。
- `BossRush_ZombieMode_RefundDebt_Invitations` — `int`，退不出去的尸潮邀请函张数。

2026-12-27 增加三个槽内原始键（SCHEMA+），仍由 ZombieMode/ZombieModeEntryDebt.cs 独占。BossRush_ZombieMode_RefundDebt_Owner_v1 是 N 格式 GUID，暂扣前与槽号共同绑定本次入场。BossRush_ZombieMode_RefundDebt_CashReceipt_v1 和 BossRush_ZombieMode_RefundDebt_InvitationReceipt_v1 均为 long。旧档欠账和回执缺键都为 0，身份在首次有事务时建立。

正数回执记录本次已交付那一笔对应的旧欠账余额。现金一次付清，邀请函一次减一。结账前验证回执键可写，成功交付后将余额或实物快照和支付回执放入同一存档缓存，再减旧键、清回执。旧键已经扣减时只补清回执。如果只有回执写入失败，仍凭已确认的当次交付尝试直接扣减原欠款。两处都失败时保留内存凭据，下次结账或官方采集补写。读不到旧账时禁止覆盖，尚未写入的增量只在本进程内按原档身份重试，持续无法读写直至进程退出时不能保证增量落盘。

邀请函逐张推进，中途资源或接收方掉线时剩余张数留在账上。实例化成功不等于送达：先确认角色或完整仓库就绪，
再核对角色物品树、仓库、有效拾取代理或官方 Buffer 内同实例 ID 的树回执。投递前失败保留欠账，
投递后通知异常已有回执则不重发。结账点是官方 `EconomyManager.OnEconomyManagerLoaded`、
`LevelManager.OnAfterLevelInitialized`（命名方法、幂等订阅、随模块销毁成对退订）与每次入场扣款之前。
由 `tests/ZombieModeEntryDebtGuard.py` 与执行回归 `tests/fixtures/ZombieModeEntryDebt` 守卫。

天空岛截信人单件核账（2026-10-18，`COMPAT / SCHEMA+ / WIRE+`）：

- `BossRush_CoopWaylayerJournal` — 当前槽 JSON 字符串，`schemaVersion = 1`；保存持久 `Identity`、单件完整 `Debt.Tree` / `Commit.Tree`、终态和排除/返还证明。新增可选 `Grants` 及 `ClaimId` / `ClaimOwner` / `ClaimProof`，旧档缺省为空，不升级 schema 或清历史。
- 物品 KV `BossRush_WaylayerSource` / `BossRush_WaylayerSnapshot` / `BossRush_WaylayerRefund` / `BossRush_WaylayerCustody` 保留原物来源与事务身份；角色根 `BossRush_WaylayerOwner` / `BossRush_WaylayerExcluded` / `BossRush_WaylayerReturned` 为本角色实际正常保存的拥有/排除证明。`BossRush_WaylayerClaimLock` 表示世界领取凭证或待发布本人原件私有锁，`BossRush_WaylayerGrant` 只标实际交付原树。不得按 TypeID、数量相似或包内自报 owner 猜归属。
- 新事务 `PublicationProtocol = 3`：房主持久托管完整树，耐久 Success 后只恢复锁定领取凭证；实际 transport 发送者、当前角色/资产与持久 journal GUID 唯一冻结 claimant，复用个人递送。`LocalAssetId` 为当前进程租约，不能代替跨进程 GUID。原房主换槽不能接管旧槽责任；领取者离线时义务留在原房主账本，原身份唯一重新绑定后恢复。旧 protocol0 unknown、protocol2 已公开/未知结果均沿原保守语义，不自动退款、重新公开或清账。
- owner 于本次 PC06 验收明确授权：仅本人领取、追回或明确 Failure 退款发布，调用官方 `ItemSavesUtilities.Save(actualMain.CharacterItem,"MainCharacterItemData")`、共享节流的 `SaveFile(false)`，物理 key 是 **`Item/MainCharacterItemData`**。完整当前角色物品树与 Returned proof 同批保存并用 ES3.File 完整读回匹配后才解锁/确认；失败保留 exact 私有原件重试。此调用会提前落盘当前整份角色物品树，不保存 Health/仓库、不触发 CollectSaveData，授权不扩到其它系统或后续所有普通转交。保存/读回后均复核原 owner、槽、文件、资产、活体、角色根与 exact 库存归属；同帧其它原件等待后续帧。
NPC 好感 key（早于 `BossRush_` 前缀约定，冻结不改名）：

- `NPCAffinity` — `AffinityJsonSerializer` 整存的 `npcDataList`，每只 NPC 一条 `AffinityData`；读不出来时整局写屏障。
  2026-10-17 `SCHEMA+`：每条追加可选 `shopStockTokens`（NPC 商店剩余库存，`NPCShopStockLedger` 编码 `typeId:remaining:refillDay:shown`，
  逗号分隔、坏 token 逐条跳过）；缺字段 = 满库存，旧档行为不变。离婚不清它；钻石戒指（2026-10-18 起 `RestockOnlyWhenSingle`）
  已婚期间不补，单身时距上次补货满 3 个游戏日补 1 枚，所以离婚后照样能再买，编码与字段不变。
  2026-10-17 `SCHEMA+`（好感剧情）：不加字段，只往已有的逗号串里追加 token。`triggeredEventKeys` 的 `story_N`（3/5/8/10）仍是剧情标，
  婚礼教堂（`story_10` / `hasTriggeredStory10`）与好感衰减下限读它；捏脸 NPC 另记 `story_seen_N` 表示「剧情真的播完了」
  （旧档的 `story_N` 是当年只打横幅时打上的，缺 `story_seen_N` 时下次聊天补播）；剧情奖励领取记在 `claimedRewardKeys` 的 `duck_story_reward_N`。
  `ResetStoryTriggers` 按 `story_` 前缀清除时连 `story_seen_N` 一并清掉。剧情文案在 `Assets/Data/DuckNpcs.json` 的可选 `permanent.storyEvents`。
  2026-11-29 `SCHEMA+`（每周送礼配额）：每条追加可选整数 `giftWeekIndex`（缺省 -1，周号 = `GameClock.Day / 7`）与 `giftsThisWeek`（缺省 0），
  字段在但不是整数时整份拒收（与其它整数字段同一规则）。旧档缺这两个字段时，`lastGiftDay` 落在本周按已送 1 件推断；
  `SetLastGiftDay(-1)` 与离婚同时清零。旧版本读新档会忽略这两个字段，只按 `lastGiftDay` 判一天一件。
- NPC 商店（`NPCShopSystem`）开店时摘掉官方 `StockShop.Awake` 挂的 `SavesSystem.OnCollectSaveData += Save` 与 `OnSetFile += Load`
  （2026-10-18，CR-2026-10-18-012），不再写 `StockShop_BossRushNpc_<npcId>`；旧档里已写过的这条键 Mod 从不读，留着无害。
  反射找不到 `Save` / `Load` 时只记 DevLog，退回旧行为（merchantID 仍是 Mod 命名空间，不碰官方 Albert 的库存键）。

Breaking:

- 改名旧 key 且无迁移。
- 多 key 存储改成单 key 但不兼容读取旧格式。
- 清空玩家成就、好感度、婚姻、寄存、配置、Wiki 状态等持久数据。

## 3.1 战役 → 后山 跨系统解锁契约（M0 起）

两个子系统之间唯一的耦合面，实现在 `Campaign/CampaignFacilityUnlocks.cs`。
选静态 API 而非「后山去读战役的存档 key」：键名改一次两边会静默失联，
方法签名改一次编译期就报错。

冻结面：

- token 字面值 `BossRush_Campaign_Unlock_Ch1` … `_Ch6`
  （前缀常量 `CampaignTuning.FacilityTokenPrefix`，发布后不得改名）。
- 语义：战役只发「第 N 章通行 token」；token → 具体设施的映射由后山自持
  （`BackMountainConfig.GetRequiredChapter`），两侧解耦，调整映射不动战役侧。
- `IsTokenGranted` / `GetGrantedTokens`：权威查询，**未装载存档时 fail-closed**。
- `OnFacilityTokenGranted`：**只在本会话真正新授予时触发**；读档回放按契约不发事件。
  因此消费方必须在自身 init 与每次场景加载时做全量查询，不得只依赖事件，
  也不得缓存查询结果——否则玩家上次通关解锁的设施在重进游戏后会消失。
- 换槽：`LoadGrantedTokens` 整体替换而非追加；`ResetForSlotReload` 负责复位，
  防止 A 档解锁泄漏到 B 档。

Breaking:

- 改 token 字面值或前缀。
- 让读档装载改为触发 `OnFacilityTokenGranted`（会导致每次读档重播解锁提示）。
- 把查询侧改成缓存或默认已解锁（fail-open）。

## 3.2 鸭王征程章节数据契约

正式内容文件为 `Assets/Data/Campaign/Chapters.json`，构建脚本必须部署到
`BossRush/Assets/Data/Campaign/Chapters.json`。运行时整表校验 version、六章数量与顺序、
模式、目标阈值、奖励、唯一 token/线索及终章位置；任一字段不合约即整表回退硬编码。
解析必须使用 `ModeHCanonicalDigest` 的严格 token parser；实机已证实 Unity `JsonUtility`
对该两层对象数组会只填 version、静默把 chapters 留空，禁止再用它解析本表。
运行时公开 `CampaignContentCatalog.Source`（`Json` / `Fallback`）与
`ContentSignature`。硬编码表是灾备而非正式发布来源：F3 完整验收只接受
`Source=Json`、六章及与冻结 fallback 相同的内容签名。

冻结 ID（2026-09-22 换故事《册子上的名字》时确认）：`chapterId` 固定 `ch1`–`ch6`、`clueId` 固定 `clue_ch1`–`clue_ch6`。
它们分别进了存档 `chapters[].chapterId` / `unlockedClues[]` 与官方笔记键 `Note_BossRushCampaign_clue_chN_*`（官方存档），
改名 = 老档进度静默归零 + 官方图鉴留孤儿条目（BREAKING）。换故事只换标题、目标类型 / 阈值 / 文案、线索正文与对话台词；
章节 ↔ 官方 Quest ID 映射为 `590100 + order`（`CampaignQuestTable`）。目标类型 `garden_built` / `trophy_displayed` 是**基地侧**目标：
不进局内追踪器、不落盘，事实由 `Integration/BackMountain` 经 `CampaignBaseObjectives` 注册提供者给出；`ReadyToDeliver` 仍只由局内目标同局达成触发，交付另核对基地侧目标全真。

## 4. 地图与 SpawnPoints JSON

`Assets/SpawnPoints/*.json` 是地图刷新点数据契约。字段至少包括：

- `sceneName`
- `sceneID`
- `spawnPoints`
- `modeESpawnPoints`
- `modeEPlayerSpawnPos`
- `customSpawnPos`
- `defaultSignPos`
- `mapNorth`
- `beaconIndex`
- `previewImageName`
- `displayNameCN`
- `displayNameEN`

标准 BossRush 与无间炼狱可用 `arenaSpawnPoints`（SCHEMA+）。它与 `spawnPoints` 都使用世界坐标的 [x, y, z] 数组。首领、压波词缀的远端备选、复位及焚城围圈优先取竞技场表。缺字段或没有有效点时取共享表。显式设置的非空动态数组优先，进图时写回的原共享数组不视为覆盖。其他模式和 NPC 继续从原入口取点。

Mode H 的地图点位是已实现的可选 `SCHEMA+` 扩展：`modeHSpawnPoints`、`modeHStagingPos`、`modeHSpectatorPos`、`modeHPlayerSpawnPos`、`modeHExitPos`。旧 JSON 缺字段时只能使用已通过同一构建版本实机 smoke 的硬编码 fallback；没有有效擂台、隔离生成点、看台、玩家或出口点位就拒绝进入。Mode H entry intent 必须在切图前冻结精确 `sceneName + sceneID + sceneGeneration`，非目标或旧 generation 的 scene callback 不得消费。

Breaking:

- 改字段名、删除字段、改变坐标单位或轴语义。
- 改 `sceneName` / `sceneID` 导致旧地图配置失配。
- 删除硬编码 fallback 但没有版本迁移和 guard 证明。

Mode G 当前生产契约（2026-08-17 owner 裁决）：

- 直接复用地图选择 UI 的 `ModBehaviour.GetAllMapConfigs()`；能够被 JSON registry 正常加载且包含非空 `sceneName`、`sceneID` 和 `spawnPoints` 的配置均为 Mode G 支持地图。首次有效读取形成零热路径分配的缓存快照，Mod runtime 销毁时由 `ResetStaticCaches()` 释放。
- 入口 preview 按当前 active scene 冻结玩家实际选择的 exact `sceneName + sceneID`，不再固定首张地图。
- 新增地图 JSON 会同时进入地图选择 UI 与 Mode G 支持集合；重复 pair、空字段或空刷新点仍 fail-closed。

## 5. 本地化契约

- `DisplayNameRaw = "BossRush_<Name>"` 必须有对应本地化注入。
- UI、Wiki、物品、装备、NPC 文本需要中文/英文双语路径，现状以 `L10n.T`、`LocalizationHelper`、`LocalizationInjector` 等为主。

Breaking:

- 删除已发布 key。
- 改 raw key 但不保留旧 key。
- 新玩家可见文本只写硬编码中文/英文且绕过本地化系统。

## 6. AssetBundle 与工厂命名契约

- 装备走 `Assets/Equipment/` + `EquipmentFactory`。
- 通用物品走 `Assets/Items/` + `ItemFactory`。
- 工厂依赖文件名、Prefab base name、`_Bullet` / `_Buff` 等命名规则。
- 历史拼写如 `dargon_Helmet`、`dargon_Armor` 不要随手纠正。
- 头盔 EquipmentModel 根节点为单位变换；官方挂载清零根节点位置/旋转而保留缩放，校准放网格子节点。源网格轴向、尺寸/中心及子节点姿态以 `tools/helmet_fit_profiles.json` 为准，经 `tools/helmet_fit.py --sync` 同步作者工程。生成时只绝对赋值一次，不能同时烤入 FBX。新增头盔或换源网格必须重校准；全量构建与头盔构建都先验证，包内清单/姿态须回读。盔壳定位不等于整体包围盒居中，实机捏脸与动作另行验收。
- 已发布自定义物品/装备 TypeID 必须登记到 `Integration/BossRushDynamicItemRegistry.cs`。官方存档、仓库、商店和 UI 可能早于延迟 bootstrap 调用 `ItemAssetsCollection.GetMetaData/GetPrefab/Instantiate*`，统一注册表是避免白底问号和 `FallbackItem_<id>` 的按需兜底入口。
- 冷读档先登记配置器，再交付资源。包内逐个确认官方动态表里的真实 prefab，单个发布失败可以重试。官方物品树先创建实例、再写入变量和装配槽位，槽位拒收的空壳可能在下次保存时丢失。执行回归 `DynamicItemInitialization` 核对发布清单、主武器和嵌套配件、仓库格位及二次保存。
- 同一物品 TypeID 只声明一份注册计划。重复登记时正式版保留首条并记录编号，自动回归报错。PR 与 main 推送会执行物品恢复回归，覆盖角色先读、仓库先读、分包模型以及首次资源获取失败后重试。
- 物品包、装备包与特殊物品包的来源依据实际导出的根 prefab 核对。公开回归使用 `tools/item_bundle_inventory.json` 核对 TypeID、独立模型和发行路径。更新包后运行 `python tools/item_bundle_inventory.py` 重生成清单，并用 `tools/verify_unity_resource_release.py` 核对待交付文件的 SHA-256 与包内内容。

Breaking:

- 改 AssetBundle 文件名或 Prefab base name 但不更新工厂配置。
- 把已有资源移动到新目录导致工厂扫描不到。
- 删除已有模型、图标、Buff、Projectile 依赖。
- 新增或迁移已发布 TypeID 后未同步 `BossRushDynamicItemRegistry`，导致重启后存档物品按官方 fallback 还原。

## 6.1 Mode H 外部契约（百战留痕：黑市鸭王杯，已实现）

Mode H 的正式入口、五席试棚、三幕六战、虚拟整备与下注、口令/伤病/战痕、ERROR 互换、
真实仓库 escrow/journal/清算、转会、名人堂、恢复与存档已接线。恢复按同场看盘重开，
不支持快照位置上的局中续战。代码接线、隔离回归与编译不等于所有实机玩法已验收。

**正式入场与开发认证（2026-09-23，COMPAT / SCHEMA+）。** 正式入口在地图与两种租约就绪后
同步检查发布目录，直接进入选人页；正式版与 Dev 版的新局和续赛均采用相同入口。
逐 key 生成、伤害与口令动态认证仅由 F3 专项按钮在专用测试档、选人页显式启动；
完成、失败或取消后恢复原选人页与发布目录，不重抽候选、不写赛季或认证缓存。
发布目录仍核对实际 preset 静态资格、官方控制点及既有候选/原型/口令数量门槛。
`ModeHCommandCompatibilityStatus` 末尾追加 `ReleaseSupported=6`：表示发布能力支持，不是本局实测；
旧 0–5 值及 DTO 字段不变，旧摘要不变，未知的 7 及以上继续拒绝。
复用既有报告载体，静态记录标 `spawnTimelineDigest=release_contract_v1`、`durationMs=0`，
不写动态认证缓存。该状态可用于口令、伤病/战痕与赔率，动态实测继续区分 VerifiedBehavior / ActionApplied。
擂台 AI 复用本场存活对手扫描，仅给缺失/已死亡目标补 `searchedEnemy` 与警觉；
保留有效目标，排除中立看台、inactive 选手与 ERROR 当前受控者。观战拍铃门在每场成功入场时重开，
结算/中止关闭；HUD 与点击使用同一租约门。

**擂台与敌军伤势（2026-09-18，COMPAT / WIRE+）。** owner 授权补全效果并允许玩法与数值调整。
`ModeHMatchRules` 只管理实际入场的临时参赛者，所有规则双边生效；属性复用官方 Stat Modifier
及共享 tracker，医疗限制通过实例 Health.OnHealthChange 递归门实现并对称退订，不新增 Harmony。
场地区域使用现有贴地圈，判定与画圈使用同一个半径；缺可见圈拒绝危险场。
`woundedUnits` 按最高威胁优先分配到计划槽位，敌军以 75% 生命入场。伤势侦察与赔率共用该
计划 helper；旧伤势数量被实际数量封顶，未实现的敌方胆怯/ERROR 字段不计分。
位置与入场时机的优势不额外换算成固定原型地形分。旧 ID、schema 与存档键不变。
本节替换 2026-08-26 的旧稿：**不再存在“先做 H0 技术样机”的阶段划分**，
也不再存在旧稿列出的真实资产开关与四门口径。

**配置面（COMPAT，2026-09-07 按当前代码校正）。** `ModBehaviour.BossRushConfig` 保留字段 `modeHEnabled=true`，
运行时只通过 `ModBehaviour.IsModeHConfiguredEnabled()` 读取。
该系统已纳入 `ConfigContentSystemSwitches.ForceContentSystemSwitchesOn` 的内容恒开策略：
总开关不再注册到 ModConfig UI，不读取旧镜像 `BossRush_ModeHEnabled`；读本地配置后把历史 false 归为 true。
字段和只读入口保留供兼容，未新增或改名配置键。本节旧“缺省关闭”描述已失效，见 `docs/ai-docs-migration.md`。

**没有真实资产开关。** `modeHRealWarehouseStakeEnabled`、
`IsModeHRealWarehouseStakeConfiguredEnabled` 与 `ModeHStakeJournal.GatePassed`
三个符号一律不得出现，`ModeHConfigApiGuard.py` 与 `ModeHStakeJournalGuard.py` 显式断言这一点。
玩家在赛前押注选项和真实押品确认框获知后果；2026-09-28 按 owner 要求移除选人页风险警告和开盘动画，倍率保留在赛前双方对照页。
`BossRush_ModeH_RealStakeRiskNotice` 本地化 key 为兼容保留。系统唯一会自行禁用真实押品的情况是
只读派生结果 `ModeHWarehouseStakeJournal.IsSlotConsistent` 为假，它不是可写开关。

**运行时门。** `ModeHRuntimeGates` 提供**五个**互不混用的 no-throw 只读结果：

- `IsModeHRunOwnerActive`：当前唯一 Mode H runtime 是否持有 owner。
- `IsModeHRiskScanReady`：当前槽的轻量持久风险头是否读取完成。
- `IsModeHContentReady`：配置、资源、地图、候选池与口令兼容矩阵是否具备发布目录检查的条件。
- `IsModeHExternalAssetRiskBlocked`：是否存在未终结真实资产 journal/operation 或风险未知。
- `IsModeHRecoveryOnlyBlocked`：是否存在 Season 恢复壳、late cleanup 或 slot barrier。

旧模式最终入口**只**读取 `IsModeHRiskScanReady` 与 `IsModeHExternalAssetRiskBlocked`，
绝不等待 H 内容或恢复壳状态；recovery-only 阻断不得并入普通 NPC 或场景分类 predicate。
三个 Mode H key 均不存在时，轻量扫描同步得到 ready 且 unblocked。
`OnSetFile` 后按新 `slotGeneration` 重新读取风险头，I/O 异常时最终模式入口 fail-closed 并提供重试。

**赛季与旧仓库押品存档键（SCHEMA+）。** 三个 typed key 全部已实现：

- `BossRush_ModeH_Season_v1`
- `BossRush_ModeH_HallOfFame_v1`
- `BossRush_ModeH_StakeJournal_v1`

envelope 带 `schemaVersion`、`gameBuildSignature`、`modBuildSignature`、
`contentCatalogSignature`、`payloadDigest` 与 `slotGeneration`；
存档处理幂等订阅/退订 `SavesSystem.OnCollectSaveData`、`OnSetFile`、`OnSaveDeleted`。
`MatchSettling` 在一个完整 Season payload 中一次提交 report、profile、roster 与
唯一虚拟奖励 operation，report 只引用 operation ID；`Intermission` 不首次写入伤病或筹码。
名人堂跨 key 写入使用带完整记录快照和稳定 `hallOfFameId` 的 pending command，
按 ID 幂等插入、读回后再标记完成，上限 32 条。
删档清空对应 cache、pending barrier、recovery shell、owner/token、presentation 引用与 slot generation。

**选人页刷新次数（2026-09-25，SCHEMA+）。** 独立冻结 key `BossRush_ModeHDraftRefresh_v1`，
`Save<string>` 存 `schemaVersion|已用次数|runId`（`ModeH/ModeHDraftRefreshLedger.cs`，复用 `BossRushSlotJsonStore`）。
只认当前赛季 runId；旧档无此 key 读作 0 次；更高版本或损坏进写屏障、只读不写。赛季 DTO 不动。

**选手配装偏好（2026-09-29，SCHEMA+）。** 独立冻结 key `BossRush_ModeHKitPreference_v1`，
`Save<string>` 存 `schemaVersion|stableKey=kitA,kitB;stableKey2=`（`ModeH/ModeHKitPreferenceLedger.cs`，复用 `BossRushSlotJsonStore`），
按选手 stableKey 记调整页上穿上的整备套装 ID（空列表 = 全套基础装备），最多 64 位、最近改动排最后。
旧档无此 key 读作空表（行为同改动前）；读出后只取本季已解锁、可选、同槽一件、不超上限的套装。赛季 DTO 不动。

**押钱 / 押背包物品账本（2026-09-25，COMPAT / SCHEMA+）。** 独立冻结 key
`BossRush_ModeHCashBet_v1`，用 `Save<string>` 保存 JSON，复用 `BossRushSlotJsonStore` 与
`BossRushSaveCoordinatorEngine`。当前 `schemaVersion=3`，兼容 v1/v2；新增可选 `prizeItems` 保存完整奖品图标清单，旧档缺省为空。更高版本与损坏数据仍进写屏障。
v1 新字段缺省为未准备结算、无待交付项、缺失估值 0，下一次正常写入才升级；不迁移或删除旧 key。

- 押品编码追加第六列身份，旧五列可读；每次锁盘给实际押品的 Variables 写
  `BossRush_ModeHBetIdentity`，只按 TypeID + 唯一身份恢复。身份缺失或重复时不认领同型号替代品，
  沿用原有缺失估值补偿。主角物品树经官方 `Save("MainCharacterItemData")` 采集，随账本同批保存；不依赖基地仓库。
- 追加 `itemSettlement`（0 未准备 / 1 赢 / 2 输）、`pendingItems`、`missingValue`。
  先接受固定输赢与奖品计划，再保存实物与剩余义务，全部实物完成后才结清现金与统计。
  失败保持 Reserved；恢复、放弃或开新季都不能退款或覆盖已经准备的实物结算。
- 奖品仅通过官方 `SendToPlayerCharacterInventory(prize, true)` 不合并地入包；满包时保留欠账，
  不把无法随主角快照保存的落地物当成持久交付。身份回执防止已入包奖品重发；缺失估值与收走后的树同存，
  重启不得再次扣同一笔。宿主驱动共享保存重试，待交付最多每秒尝试一次，无待交付时只做常量时间检查。
- 金额变更仍与 `EconomyData` 快照同批保存；零金额计划不能清掉之前尚未完成的现金快照义务。
  实物或钱包变更期间关闭采集门，避免通知重入保存半完成的账本。

- 追加可选 `combatStarted`（2026-09-29，SCHEMA+，不升 `schemaVersion`）：本场进入交战时记 1，新押注清零；
  旧档缺省为 0，旧版本读到会忽略。看台主动退出、放弃赛季、换季对到已开战且无战报的押注按输结清，
  未开战的仍原样退回；技术中止、挂起、崩溃重进仍沿用。标记不动钱、不强制写盘，丢失时回到旧口径退款。
- 追加可选 `betSide`、`netRunId`、`runNet`、`netMatchMask`（2026-10-01，SCHEMA+，不升 `schemaVersion`）：
  `betSide` 记群战押哪一队（0 未记录 / 1 蓝 / 2 红，非法值读作 0），沿用押注时恢复方向并收起选边与「换一批」；
  `netRunId` / `runNet`（long 写成字符串）/ `netMatchMask`（bit = 场次号）在结清时与账本同批按季累计「拿回 − 押金」，
  名人堂群战「净赚」以它为准，换季从零起算，同一场只计一次。旧档缺省为 0 / 空，旧版本读到会忽略；
  修复前已结的场次账本里没有累计，名人堂只能用本次会话快照补。
- 追加可选 `payoutNumerator` / `payoutDenominator` 与 `settlementResult`（2026-10-06，SCHEMA+，不升 `schemaVersion`）：
  前两项在锁盘冻结实际返还分数，现金与物品结算、重进后的倍率显示均沿用；旧档两者缺省 0，继续按旧赔率档及校准规则恢复。
  `settlementResult` 为 0 未记录 / 1 赢 / 2 输，旧档默认 0 并沿用原结果推断；新押注清零，结算与金额同批记录，
  以支持小额赢注按原十位取整后返还 0。字段已声明但格式或范围非法时触发写屏障，不把坏金额静默读为 0。
  自选金额取消 20,000 固定上限，按 `min(钱包, floor(钱包 × 假定胜率‰ / (1000 − 抽水‰)))` 确定最大本金，
  锁盘复验当前钱包、赔率与 long 容量；只扣所选本金，保持原返还及退款口径。UI 只传 0..10000 整数进度，金额用 decimal / long 换算。
- 追加可选 `fee`（2026-12-09，SCHEMA+，不升 `schemaVersion`；long 写成字符串）：入场费，押金（押物品按估值）的
  `CashBetEntryFeePermille`‰、最少 `CashBetEntryFeeMin`，锁盘时与押金同批扣（押物品只扣它），结清赢输都不退，
  只有退回（`TryRefund`）连押金一起退；按季净赚扣它。旧档缺省 0，旧版本读到会忽略；声明了但为负或格式非法触发写屏障。
  自选上限改为再与「押金 + 入场费 ≤ 钱包」取小。群战锁盘把押的那一队的预测胜率（`ModeHGroupOdds`）作为
  `payoutDenominator` 冻结，不再按赔率档与分档校准；单挑版口径不变。
- 追加押法 `kind = 2`（局内筹码）与可选 `chipRunId` / `chips` / `cashedRunId` / `cashedAmount`（2026-12-25，SCHEMA+，
  不升 `schemaVersion`；long 写成字符串）。owner 定：每季发一份筹码、结算时最多给 2 万、押背包物品下线。
  玩家入口只押筹码；`TryReserve` / `TryReserveItems` 没有玩家入口，只剩旧档里挂着的押注对账与回归夹具在用，旧押注照原规则结清或退回。
  `chipRunId` 记筹码属于哪一季，换季从 `ModeHConfig.SeasonStartingChips` 重新起算；押筹码、筹码输赢、筹码退回的钱数恒为 0，
  不收入场费，不进 `runNet`。单场上限 `min(筹码, floor(筹码 × 预测胜率‰ / (1000 − 抽水‰)))`。
  第六场有战报后按 `clamp(chips − SeasonStartingChips, 0, SeasonCashOutCap)` 换钱（先账本后动钱、同批落盘），
  `cashedRunId` 保证每季至多一次；没打完的赛季不换。旧档缺省为空 / 0；筹码或已换金额为负、格式非法触发写屏障。
  v3 另有可选字段 `pendingChipRunId`、`pendingChipAmount`、`pendingChipTotal`，依次记录最近的待兑赛季、该季金额和各季待兑总额。两个金额按 long 的十进制字符串编码。缺省为空串和 0。
  已计入待兑的赛季不得重复累计，换季保留总额。该季金额不得超过每季上限，总额不得小于该季金额。兑付时将余额和账本一起交给存档缓存。
  **旧版本（含同步单机 2.8.3 的联机版 1.3.1）读到 `kind = 2` 会拒读并停在写屏障上**：那个档在旧版本里押不了注，升级后恢复；
  不会把筹码当押金赔出真钱。执行回归 `ModeHItemBetLedger` 第 11 节、`SaveFailureRecovery` 的 `ChipSeason`。
- 名人堂群战记录的筹码赛季记号（2026-12-25，SCHEMA+，`BossRush_ModeH_HallOfFame_v1` 不加字段、不升版本）：
  记分仍是 `quirkId = "group:押中:场数:成绩"` 三段；筹码赛季在原先恒为空串的 `anomalyId` 上写 `chips`，成绩那一段存这一季最后的筹码（不封顶）。
  不带记号的群战记录是押真钱的旧赛季，成绩那一段是净赚，原样保留、不改写。排名筹码赛季在前（筹码 → 押中场数 → 先后），旧赛季在后照旧规则。
  旧版本读到带记号的记录时三段照常解出，只是把筹码显示成「净赚」并按旧规则排。名人堂信封整份算摘要，这里不得加字段。
  结构守卫 `ModeHCashBetGuard` 第 10 节；执行回归 `ModeHGroupRoster`、`SaveFailureRecovery` 的 `HallOfFameScore`。

结构守卫 `ModeHCashBetGuard` / `ModeHIsolationGuard`，故障恢复执行回归 `SaveFailureRecovery`。

**战痕选择凭据（2026-09-06，COMPAT）。** 复用现有 `appliedEventTokenIds` 保存
`scar_offered|<operationId>|<scarId>` 与 `scar_resolved|<operationId>|<scarId>`，不新增字段、
key 或 schemaVersion，不改变 canonical digest 算法。归属由持久 report / operation 恢复；
接受、拒绝或替换与 profile / 名声变化在同一 Season 持久屏障中完成，重复或过期动作不再次发奖。
候选可跨幕间保留，终局前处理完成。旧版没有凭据且未持有该候选的记录无法区分「未选择」与
「已拒绝领取名声」：保留记录并提示，不猜测补发、不清除旧记录、不阻断继续赛季。

**技术重试押品边界（2026-09-06，COMPAT）。** 旧场真实押品必须完成 journal 退款屏障，
才能还原虚拟预约、清理旧锁盘并重新选择；失败保留快照与恢复入口。零件选择同样检查历史
journal；已提交结果不得转成退款重打，已退款的旧场不得标记为新场押品。

**玩家资产边界。** 白名单按 `ModeHIsolationGuard` 的实际职责限制：
`ModeHEntry.TryRefundPrepaidTicket()`（唯一退款实现点）、
`ModeHLoadoutKitApplicator`（只访问 owner 标记且 inactive 的临时选手实例）、
`ModeHWarehouseStakeJournal`（唯一真实仓库写入者，经 `ModeHInventoryPersistenceBridge` 落地），
以及 `ModeHItemBetStake`（背包押品身份、收走、奖品交付与主角物品快照，不碰仓库）。
旧仓库物品树的规范化与恢复仍归 `ModeHItemTreeNormalizer` / `ModeHItemTreeRestoration`。
其余 Mode H 文件不得出现
`Inventory`、`PlayerStorage` 或玩家 `ItemTreeData` 任一符号。
`ModeHSeasonRewardService` 与 `ModeHRewardTransaction` 都在白名单之外：
前者只发虚拟套装/名声，后者只生成不可变结果计划并经 journal 提交。

**构建签名兼容门。** 三签名对生产认证报告、活动 Season 与 preset/command/kit 审计是执行兼容门：
签名变化后不得继续生成或战斗，活动 Season 进入写保护并等待用户从恢复面板明确结束。
已完成的 HallOfFame 记录只把签名作为来源标记，旧构建记录仍可只读展示，不删除、不改写。

**数据目录。** `Assets/Data/ModeH/` 含七份 JSON：`BossProfiles.json`、`Commands.json`、
`CommandCompatibility.json`、`LoadoutKits.json`、`ThreatPlans.json`、`Scars.json`、`OddsWeights.json`。
每份都有 `schemaVersion`、稳定 ID 与自洽 `contentSignature`，加载后按 §20.2 生成
一个 `contentCatalogSignature`。安全审计数据没有跨构建 fallback；
只有纯数值权重（`OddsWeights.json`）允许同版本内置 fallback。
`LoadoutKits.json` 的 typeId 已固定为官方 `Item.TypeID`，运行时不再走
`ItemAssetsCollection.Search`；`resolveTags`/品质区间/序号保留为固定 id 失效时的降级检索口径。

**地图可选字段。** 地图配置支持经审计的 `modeHSpawnPoints`、`modeHStagingPos`、
`modeHSpectatorPos`、`modeHPlayerSpawnPos`、`modeHExitPos`；
字段缺失或构建签名不匹配时 `IsModeHContentReady=false`。

**本地化。** key 统一使用 `BossRush_ModeH_` 前缀，唯一来源是
`Localization/ModeHLocalization.cs`，由 `Integration/BossRushIntegration_StartAndScene.cs` 的
`ModBehaviour.InjectLocalization_Extra_Integration()` 注入；不创建第二个 JSON parser/registry。

**视觉制品（external / local-only）。** 展示资源不由根仓库源码 checkout 自动生成：

- bundle：`Assets/ui/modeh_presentation`
- Unity 格式：`UnityFS`，恰好两个 Sprite，零依赖，大小不超过 `384 KiB`（首版 256 KiB；2026-11-27 美术重画后新图压缩率较低，Mode G / Mode H 一起上调）
- Sprite 短名：`ModeH_BlackMarketCup_Emblem`、`ModeH_BlackMarketCup_Banner`
- 对应完整输入路径：`Assets/UI/ModeH/ModeH_BlackMarketCup_Emblem.png`、
  `Assets/UI/ModeH/ModeH_BlackMarketCup_Banner.png`
- 构建器：兄弟 Unity 工程 `Assets/Editor/ModeHPresentationBundleBuilder.cs`
- 构建输出：兄弟 Unity 工程 `ModeHExport/modeh_presentation`
- **2026-08-29 已落位基线**：`97,301` 字节，
  SHA-256 `04A9BFDFB7C9659A53A5E71CAFC453A133E2889D4E2AF2C9FEB7BF33233D24AC`，
  回载验证 `ModeH_BlackMarketCup_Emblem 256x256` / `ModeH_BlackMarketCup_Banner 1024x576`，
  依赖 `[]`。重新生成图片或换 Unity 版本后哈希变化属正常，但必须重跑全套验证再更新本行。

运行时一次预检并同时加载两张 Sprite；缺包或缺资源 fail-closed。
展示资源只认 bundle，没有 raw PNG 回退（2026-11-19 删除了恒 false 的 `AllowDevRawPngFallback` 开发门与散图路径）。
卸载顺序固定为：销毁引用这两张 Sprite 的 UI 根 -> 清空 Sprite 引用 -> 幂等 `Unload(true)`。
`compile_official.bat` 与 `test_bossrush_official.bat` 显式复制 `Assets\Data\ModeH\*.json`
与上述 bundle；缺正式 bundle 时明确失败或把 Mode H 标成不可用，不静默依赖 fallback。
由于当前 `/Assets/*` 约定会忽略 UI 二进制，发布流程必须从外部 Unity 制品目录复制并记录
source/input/bundle SHA-256；若未来要把它们纳入 Git，需另行登记 `OPERATIONAL` 例外。

**Harmony 面。** Mode H 单机控制保留
`CA_ControlOtherCharacter.CanMove` 与 `CanRun` 两个 postfix
（`ModeH/ModeHHarmonyPatches.cs`）。2026-10-13 联机扩展通过
`Common/Coop/BossRushCoopControl.cs` 的临时操控租约转发指定实体的输入；
只有租约拥有者、本场景代次、递增序号匹配的包可在房主执行，退出/断线/切图恢复原控制器。
租约建立与控制确认分开：房主收到所属玩家真实输入、本机绑定目标镜像后才报告控制成功；未确认时重发状态，释放时清除移动、射击、奔跑和瞄准。
不扩展 `CanUseHand`/`CanControlAim`；额外死亡掉落抑制仍只走
`Patches/Combat/CharacterOnDeadPatch.cs` 的既有扩展。

**联机个人比赛凭证（SCHEMA+）。** `BossRush_ModeHCoop_v1` 由 `ModeHCoopLedger`
通过 `BossRushSlotJsonStore` 和共享保存协调引擎整存 JSON，schemaVersion 为 1。
旧档无键时为空记录；未知版本或不可读数据进入写屏障。记录各人的对阵 run/match、
选择队伍、赔率、种子、弃赛、结果 token 与个人净收益，不复制房主 Season。
实际本金、押品和赔付继续经过原 `ModeHCashBetService`，重复收据不能再次支付。
各个人收据与在途玩法命令冻结随机资产身份 `AssetId`；网络不传存档槽号或内容。切槽不能沿用旧准备资格、在途支付或奖励，旧义务保留至原槽身份回来；删除当前槽后新建身份，旧义务不能进入新档。
个人选择持久化和付款完成后才报告准备；上一场收据晚到时保留未结义务。

**UI 层级面。** `BossRushUILayers` 新增四个常量，必须保持按数值升序声明：
`ModeHHud = 960`、`ModeHDiagnostics = 970`、`ModeHModal = 980`（插在 `ModeGEntry = 950`
与 `Hud = 1000` 之间），`ModeHRecovery = 3100`（插在 `Modal = 3000` 与 `ModalConfirm = 3200` 之间）。

## 6.2 遗种巢外部契约（PetNest 养崽系统，已实现）

遗种巢按 `docs/design/2026-08-28_养崽系统创意脑暴.md` 与其附录 A（spec 定稿）实现：
遗种蛋 + 遗魂双轨获取、全 Boss 谱系幼体化、孵化 roll 与命名、单席随从进局、
重伤退场与战痕、天灾远征与真死、博物馆图鉴与纪念碑、驯养成就。
**2026-12-03 改版（SCHEMA+）。** 崽不会死：重伤退场、战痕、远征真死与成败判定全部取消，被打趴歇 45 秒起身；
`Bundle_v2` 的键、`schemaVersion` 与枚举取值不变。`riskTier` 改指外出远近（0 近 / 1 中 / 2 远），`deathChance` 新记录恒 0、
`successRate` 恒 1、`petDied` / `petWounded` 恒 false，读到旧值也按平安回来结算；`scars` / `mergedOldScarCount` 只随档保留；
`state=Downed` 读档还原。`museum.memorials` 不再新增，由玩家在图鉴页点「接它们回家」逐条移回巢里（`PetNestLostCubs`）。
同日加三个可选字段（`PetNestPetRecord`，旧档缺字段按 0 / 空）：`bond` 亲近分，`memories` 记得的事（`类别|对象|UTC ticks`，分号隔开，最多六条），`lastGiftDay` 上次送东西的游戏日。
**数值与远征产出已实装（2026-09-18，COMPAT）。** 远征战利品池接入 `Common/Loot/BossRushQualityItemPool`（官方全物品表按品质随机 + 黑名单过滤，与日报签到奖品同源共享缓存）；随从数值成长与性格表集中在 `PetNest/PetNestTuning.cs` 与 `PetNest/PetNestPersonality.cs`；步骤 0 的实机闸门五项待 owner 实机验证。

**配置面（COMPAT）。** `ModBehaviour.BossRushConfig` 只新增**一个**字段
`petNestEnabled=true`，运行时只通过 `ModBehaviour.IsPetNestConfiguredEnabled()` 读取
（定义在 `Config/ConfigPetNest.cs`，与 `Config/Config.cs` 同一 partial class，
拆开只为 1200 行预算）。**owner 2026-08-30 定：遗种巢属于默认内容，总开关不再
暴露给玩家**——`RegisterPetNestModConfigOption` 不再接线，`BossRush_PetNestEnabled`
也不再从 ModConfig 读取，且由 `ForceContentSystemSwitchesOn()`
（`Config/ConfigContentSystemSwitches.cs`）在读档后强制拉回 true，
抹掉老版本可能存下的 false。关闭时整个子系统 dormant：不订阅存档、不建血脉目录、
不 tick 协调器、不产蛋、不生成任何角色。开关运行时可变，
bootstrap 幂等且可退回 dormant。

**TypeID（SCHEMA+）。** 只占 `500059` 遗种蛋一个号。**通用蛋 + KV 记血脉**：
全 Boss 谱系共用这一个 TypeID，血脉写在 `Item.Variables` 的 `PetNest_Lineage` 上，
随 `ItemTreeData` 持久化；展示名走 `Var_PetNest_Lineage`。
`MaxStackCount = 1` 是硬要求——堆叠合并会把两枚不同血脉的蛋并成一枚，血脉信息丢失。
遗魂与遗物不占号（遗魂是纯账本，不掉实体）。

**存档键（SCHEMA+）。** `BossRush_PetNest_Bundle_v2` 是唯一权威状态，使用
`SavesSystem.Save<string>` JSON 整存，顶层固定包含 `schemaVersion=2`、`generation`、
`nest`、`expedition`、`museum`。所有运行时写操作均以深拷贝候选包提交，三个分区不会再
独立写盘。

2026-09-11 `SCHEMA+`：远征记录增加可选 `petLineageKey`（原 `schemaVersion=2` 不变）。
新远征在出发时冻结原崽血脉；旧记录缺字段读为 null，Bundle 规范化仅从相同 `petId` 的
原崽补齐，并随下一份候选包保存。已有非空快照不覆盖，不能借用其他崽、显示名或名册顺序猜测。
待发遗种蛋使用这份快照，放生或后续远征阵亡不改变奖励身份；血脉仍缺失或盖章失败时
保留欠账与原游标，禁止当作已投递。已被旧代码错误标记为发完且移除的奖励无法自动重建。

以下三个 v1 key 永久保留为**只读迁移材料**，不得删除或复用：

- `BossRush_PetNest_Nest_v1`（崽列表 / 出战席位 / 遗魂账本 / 巢容量）
- `BossRush_PetNest_Expedition_v1`（进行中远征 + 已结算未翻牌）
- `BossRush_PetNest_Museum_v1`（图鉴统计 / 纪念碑 / 异色收集）

没有 v2 时才读取三份 v1 envelope（`{schemaVersion, payload}`），合并成候选 Bundle；
v2 写入并回读成功后才完成迁移。v1 原键不删除，但之后不再分拆写入。v2 已存在却损坏、
不可读或版本过新时 fail-closed 建立整包写屏障，**不得回退 v1**，以免用过期快照覆盖新状态。
**不用 typed `Save<T>`**：ES3 会把 assembly-qualified 类型名写进存档，mod 程序集改名或
类型重构就会让老档读不回来。写入路径异常进入单向 `StoreFaulted`。
三个官方存档事件 `OnCollectSaveData` / `OnSetFile` / `OnSaveDeleted` 幂等订阅与退订。
`PetNest/PetNestSaveCoordinator.cs` 是遗种巢**唯一**的物理落盘入口（2026-09-06 起它持有一个
共享引擎 `Common/Lifecycle/BossRushSaveCoordinatorEngine.cs` 实例，`SavesSystem.SaveFile` 本身只在引擎里；
PetNest/ 目录零处直调），每批至多一次；`IsSaving` 时改走 deferred，重试有预算上限，超预算保留 pending 并报错。
高频写（每次击杀记遗魂、统计计数）只入队不落盘，由官方采集与切图/回基地的 flush 写下去。

**Harmony 面：零新增补丁。** 遗种巢不新增任何 `[HarmonyPatch]`，只在两条既有链上加消费者：

- 致死钳制链（`Patches/Combat/BossLethalHealthProtectionPatch.cs`）第四消费者
  `TryClampPetNestCompanion`：钳 1 血 + 登记歇一会儿，先读静态 armed bool 早返；
- 死亡抑制链（`Patches/Combat/CharacterOnDeadPatch.cs`）第三 registry
  `PetNestDeathSuppressionRegistry`：命中时**只**跳过本 Mod 的两个额外掉落 handler，
  不返回 false、不改写原版 OnDead。

`Health.Hurt` 的 Prefix 签名**不得改动**（`ReverseScaleLethalProtectionGuard` 与
`ModeGPerformanceGuard` 断言该字面量）；随从受伤由**只在随从在场期间**订阅的
官方 `Health.OnHurt` 静态事件得知，离场立刻退订。

**反射面。** `PetNest/PetNestPetProxyBridge.cs` 的旧探针反射写
`LevelManager` 的私有字段 `petCharacter`（`AccessTools.Field`），用于让官方
`PetProxy` 的旧借席探针跟随随从。2026-09-28 起生产背包不再消费该桥，旧桥只保留 Dev 探针与兼容清理。**历史实测修正**：该字段并非"无可见赋值点"——每张图的
关卡初始化都会创建官方宠物并占席，因此实现的是**借席不夺席**：只在非基地图借席、
借席前记录原占位者、离场/死亡/切图必然还原、还席前核对席位仍是自己的随从、
反射解析失败或字段类型变更一律 fail-closed（随从无背包，不崩）。

2026-09-28 `WIRE+`：`PetNestBackpackRestoration` 缓存并只读官方 `ItemTreeData.OnItemLoaded` 的私有同名 `Action<Item>` 字段，在每节点 `Variables.SetRaw` 完成后、整树连接前调用，保留官方恢复通知的时机及其它 Mod 的订阅。字段缺失或类型变更时拒绝恢复并保留原快照；回调异常由本次恢复 owner 回收已创建节点，不静默跳过订阅者。

**独立背包（2026-09-28，SCHEMA+）。** `PetNestBackpack` 在基地 / 出击随从的共同激活入口绑定崽的稳定 `id`，头顶官方交互名为「背包」。点击后惰性建立官方 `Item.Inventory`，界面走 `LootView.LootItem`；容量沿用原基础格数、等级、性格与天赋公式。物品完整 `ItemTreeData`、槽位与排序锁序列化成可选 `PetNestPetRecord.backpackJson`，随 `Bundle_v2` 保存，原 schemaVersion 与键不变，旧档缺字段视为空背包。半途恢复失败不覆盖原记录；迟到的异步物品核对对象代数与存档槽后才入袋。切图 / 重伤先封存再销毁；换崽不转移物品，有物品的崽不能放生或派去远征，先取空才允许。

**收藏（2026-10-17，SCHEMA+）。** 可选 `PetNestPetRecord.favorite`（布尔，键 `favorite`），随 `Bundle_v2` 保存，原 schemaVersion 与键不变，旧档缺字段视为未收藏。收藏的崽不能放生（`pet_favorite`）、不进批量放生的一键勾选；2026-12-03 起可以去任何一趟外出；取消收藏即恢复。

`PetNestBackpackSnapshot` 使用共享 JSON 读写器显式保留官方树节点、原始 KV 字节、配件连接与嵌套容器；官方连接类型没有 `Serializable`，不能直接用 `JsonUtility` 保存整棵树。恢复逐节点登记唯一 owner，缺物品、连接失败、取消或通知异常时回收全部本次节点。变更事件立即登记资产义务，正常保存继续通过原协调器；封存失败关闭交互并保留未保存的物品容器，禁止用另一主角或存档槽的资产完成旧转移。持久化前的进程崩溃仍不能保证恢复。

背包资产快照独立于孵化 / 远征的基地仓库快照：官方 LootView 内的主角和官方宠物背包与崽记录同批采集，出击图不等待基地仓库。物理落盘仍仅经 `PetNestSaveCoordinator` 的共享引擎；官方收集回调只允许更新 ES3 缓存，不重复 `SaveFile`，即便宿主 `IsSaving` 已置位也能采到本次记录。普通主动落盘仍受 `IsSaving` 延迟闸保护。已有官方宠物背包中的物品没有可靠的崽身份，保留在原容器，不猜测迁移。

**版本升级检查单（隐性契约）。** 官方更新后必须复查：

- `LevelManager.petCharacter`（私有字段名与类型）——仅旧借席探针使用；
- `AICharacterController.leader`（public 字段）——跟随驱动；
- `CharacterMainControl.modelRoot`（public Transform）——幼体视觉缩放；
- `CharacterRandomPreset` 的 `hasSkill` / `exp` / `hasSoul` / `team` / `dropBoxOnDead`
  ——中性化五件套；
- `Item.CreateInventoryComponent`、`LootView.LootItem`、`Inventory.onContentChanged` 与 `ItemTreeData` 的完整恢复语义；
- `ItemTreeData.OnItemLoaded` 私有 backing field 的名称、`Action<Item>` 类型及变量恢复后的通知时机；
- `PetProxy.Update` / `CharacterMainControl.PetCapcity` 仅旧探针仍需复核（官方拼写少一个 a）；
- `Health.OnHurt` 静态事件签名——战痕凶手来源。

**本地化。** key 统一使用 `BossRush_PetNest_` 前缀，唯一来源是
`Localization/PetNestLocalization.cs`，由 `InjectLocalization_Extra_Integration()` 注入。
建筑键按官方约定用 `Building_petnest_relic_nest` / `_Desc`（不带模块前缀）。

**UI 层级面。** `BossRushUILayers` 新增三个常量，必须保持按数值升序声明：
`PetNestCompanionHud = 990`（插在 `ModeHModal = 980` 与 `Hud = 1000` 之间）、
`PetNestPanel = 2100`（插在 `Panel = 2000` 与 `Modal = 3000` 之间）、
`PetNestModal = 3150`（插在 `ModeHRecovery = 3100` 与 `ModalConfirm = 3200` 之间）。

**成就分类面（SCHEMA+）。** `AchievementCategory` 末尾追加 `Taming`。
新分类只能追加到末尾——分类排序与存档都依赖 int 值，插在中间会让老档里已解锁成就的
分类整体错位。

**资源制品（2026-08-29 已落位，此前为占位）。** 三件，全部随 `compile_official.bat` 部署：

| 制品 | 路径 | 规格 | 消费者 |
| --- | --- | --- | --- |
| 建筑模型 bundle | `Assets/buildings/petnest_relic_nest` | `UnityFS`，prefab 短名 `PetNestRelicNest`，14,387 B，43 renderer / 0 collider | `LoadPetNestBuildingModel()` |
| 建筑图标 | `Assets/buildings/petnest_relic_nest.png` | 256×256 RGBA，铅笔线稿（与既有建筑图标同风格） | `LoadPetNestBuildingIcon()` |
| 遗种蛋图标 | `Assets/Items/relic_egg.png` | 512×512 RGBA | `ModItemIcons`（注册前由 `BossRushDynamicItemRegistry.Publish` 套用） |

构建器 `Assets/Editor/PetNestBuildingBundleBuilder.cs`（兄弟 Unity 工程），
prefab 由脚本确定性生成，不依赖手工场景摆放。

**fallback 仍是契约**：三件资源任一缺失都不得 fail——建筑退回运行时占位圆柱体、
图标退回官方默认。不要因为资源已落位就删掉 fallback 分支。

历史口径（首版规划）：建筑走占位模型（巢体 + 三枚蛋，`CreatePrimitive` 自带的
Collider 必须删），蛋图标复用官方 fallback 物品。占位路径至今保留为 fallback。
幼体外观始终是官方模型缩放，这一条不变。

**掉落范围。** 挂接点是 `LootAndRewards.RegisterBossRandomLootTracking` 体内单行并联，
覆盖标准三档 / Mode D / E / F，天然**不含** Mode G 托管路径（其 adapter 会
`ClearBossRandomLootTracking`）与丧尸模式。随从进局与掉蛋范围分开：
所有游戏关卡和模式允许携崽，唯一模式例外是 Mode H 鸭王杯，不要求 `IsRaidMap`。
Mode G 的宠物伤害不计入主角直伤／反制轴，Boss 死亡仍按已登记 Health 结案；
丧尸的清场豁免宠物身份，敌人计数与掉分只认本局敌人 marker，宠物攻击照常消费 Boss 护盾和精英防御。
基地继续由闲逛 owner 单独生成，激活前包含 inactive 子物体查找并停用官方 AI 子树，
跟随复用 `DuckNpcMovement`，不会对其他 Mod 带来的商人主动索敌。
出击创建独立的新角色并保留官方战斗 AI，主角换队通过实例事件同步；死亡、换主角、切图或进入 H 时取消在途生成并回收旧角色。

远征奖励属于持久化债务：`cashGranted` 与 `grantedLootUnits` 是续发游标，
`rewardsGranted` 仅在现金和全部物品单位送达后置位。基地 `LevelManager`、经济和物品资源
未就绪时不尝试；失败按固定退避无限保留，不再因达到历史尝试次数而吞奖。官方经济/背包 API
与 Mod 存档无法原子提交，采用至少一次语义：极端崩溃窗口下宁可重复，不允许静默少发。

Breaking：

- 复用或回收 `500059`。
- 改名 `BossRush_PetNest_Bundle_v2` 或三个 v1 迁移源、删除 v1 原键、让 v2 损坏时回退 v1。
- 把 `AchievementCategory.Taming` 插到枚举中间。
- 改动 `Health.Hurt` Prefix 的既有签名。
- 把捡漏背包从"借席不夺席"改成夺席不还。

## 6.3 鸭科夫日报外部契约（DailyReport 日报系统，已实现）

日报按 `docs/design/P2-日报系统.md` 实现：自算游戏日出刊、昨日战绩新闻化、
每日悬赏、签到梯度奖励、明日天气预报与趣味杂谈，投递载体是玩家自建的报箱建筑。

**配置面（COMPAT）。** `ModBehaviour.BossRushConfig` 只新增**一个**字段
`dailyReportEnabled=true`，运行时只通过 `ModBehaviour.IsDailyReportConfiguredEnabled()` 读取
（定义在 `Config/ConfigDailyReport.cs`，与 `Config/Config.cs` 同一 partial class）。
字段与 `BossRush_DailyReportEnabled` 镜像键为兼容保留；当前 ModConfig 注册流程不再调用日报总开关注册。
默认开启的理由：报箱要玩家花 500 金自建，已是天然门槛，不必再用开关拦一道。

普通签到每天赠送一件品质 2 奖品，复用快递欠奖队列。v1 新增可选 `lastDailyRewardDayIndex`（默认 0）及债务字段 `m{n}_isDaily`（默认 false），不改变既有 key/schemaVersion；日常债务不占里程碑掩码。升级当日已签到但未领普通礼可补一次，不追溯没有记录的历史普通日。

仅代签受待寄每日小礼上限约束。亲手签到的小礼与里程碑奖品始终按原身份冻结，暂时无法发货时保留欠账。每次开报或签到的补发预算按尝试次数扣减，失败也占预算。续点只保存在当前会话中，打开报纸时接着检查未处理的欠账，存档格式沿用 v1。

**存档面（SCHEMA+）。** 新增**一个**槽级 key `BossRush_DailyReport_v1`，
`SavesSystem.Save<string>` 整存扁平 JSON，顶层带 `schemaVersion`。
不用 typed `Save<T>`：ES3 会把 assembly-qualified 类型名写进存档，
mod 程序集改名/重构就会让老档读不回来。
未知或更高 `schemaVersion`、payload 不可读时进写屏障，**只读不写，绝不覆盖该 key**。
`Integration/DailyReport/DailyReportSaveCoordinator.cs` 是日报**唯一**的物理落盘入口
（2026-09-06 起它持有一个共享引擎 `Common/Lifecycle/BossRushSaveCoordinatorEngine.cs` 实例，
`SavesSystem.SaveFile` 本身只在引擎里），且每批至多一次；`IsSaving` 时只登记 deferred 由宿主 tick 重试。
单 key 整存门面的状态机同样共享：`Common/Lifecycle/BossRushSlotJsonStore.cs`（征程 / 图鉴 / 日报三者共用）。

所有状态变化必须先修改 `DailyReportData.Clone()` 候选副本，只有 `Store` 接受后才替换
权威内存状态；签到、跨日、里程碑、悬赏种子、未读提示和补发路径都遵守同一规则。
跨日计时以 **Store 接受**为推进边界：接受后立即消费对应的 `_carrySeconds`，再请求物理保存；
写盘失败由协调器重试同一份状态，不能让已消费的一天再次推进。Store 拒绝则保留计时并退避重试。
跨日悬赏先把完成结果作为“待发债务”随 rollover 提交，再触碰官方经济，最后以第二次候选提交标记领取。
面向玩家的领取入口仍保留物理保存失败反馈，不因为跨日计时修复而把硬写失败显示为成功。

**DTO 扁平化是契约的一部分。** 里程碑领取用位掩码 `periodClaimedMask` 而不是 token 列表，
往期数据用定长编码而不是嵌套对象；这是发布后冻结的存档字段面，不因解析器升级而改。
写出仍走 `Utilities/SimpleJsonHelper.cs` 的 `Append*` 系列（字节格式不变）；读取自 2026-09-06 起
改走全 Mod 共享的节点解析器 `Common/Data/BossRushJsonValue.cs`（原 `ModeH/ModeHJsonValue.cs`，
遗种巢的 `PetNestJson` 已并入），不再依赖「key 互不为带引号前缀」「envelope 只能有一个数组」
这类提取器约束。仓库只保留这一套嵌套 JSON 解析器。

**里程碑欠奖（2026-09-06，SCHEMA+）。** `schemaVersion=1` 与旧字段保留；
追加可选 `pendingMilestoneCount`，以及每笔 `m{n}_periodIndex` / `m{n}_slot` /
`m{n}_signDayIndex` / `m{n}_quality` / `m{n}_seed` 扁平字段，`n` 从 0 开始。
它们冻结已经赚取但未送达的奖励身份，独立于当前签到墙；翻期（以及从没签过的存档断签）只重置原进度，
不能清除欠账；2026-11-29 起签过一次的存档漏签由 `AutoSignMissedDay` 代签，不清零，代签同样先冻结欠账。旧档缺少追加字段时，先从尚存的已签格位与未领掩码补建，再允许重置；
历史版本已经丢失的信息不猜测回填。计数、身份或种子损坏时整体拒绝解码，不能静默删债或重抽。
实际发物前必须确认存储层未故障且无写屏障；发后才删除对应欠账并标记匹配的当前格位。
一次送达后恰逢写失败仍保留至少一次恢复语义，已知永久故障之后则不得反复送出同一奖励。

**悬赏欠款合并（2026-09-18，SCHEMA+）。** 保留现有 key、schemaVersion=1 与 Bounty* 字段；追加可选 `bountyCashReward`（最新结算冻结的奖金）和 `pendingBountyCash`（更早各期尚欠现金合计），旧档默认 0。旧未领结果未冻结金额时，按既有种类与目标还原原档奖金，不重抽题。跨天先把旧未领金额归入合计，再照常结算当天；发钱仍经同一现金快照义务，成功提交后清除合计并标记最新已完成结果。损坏的已声明金额拒收整份 payload；不可还原的旧债务阻止该次结算，不能清统计吞奖。合计使存储与补发成本不随欠款天数增长。曾被旧版本跳过的历史奖励无事实可还原，不猜测回填。

悬赏 `no_death` 要求当日成功撤离至少一次且截至结算零死亡；跨天出击记入实际撤离日。`earn_money` 保持进账口径，不扣支出，日报奖金不自我计入。Mode H 整个采集器排除；击杀/输出只计玩家对敌方角色，承伤包含环境来源。

签到随机奖励用官方 `GetAllTypeIds` 精确过滤品质，再过既有黑名单，候选排序后使用原随机流。空池保留欠奖而不降级；实例化前复核 prefab，避免把官方同 TypeID 空壳当成奖品。奖品池内容与品质梯度不变。日报、Mode H 同品质奖励与天灾远征共用 `BossRushQualityItemPool` 的候选数组和缓存，缓存清理由集成层统一负责；各调用方不另做全表扫描。

**计时口径（不可改）。** 一天 = **86300 游戏秒**，镜像官方 `GameClock.SecondsPerDay`
（**不是 86400**）。天数由 `DailyReportService` 自算：累计宿主
`deltaTime × clockTimeScale`，与官方 `GameClock.Update` 逐帧同源。
**禁止订阅 `GameClock.OnGameClockStep`，禁止改读 `GameClock.Day`**——
官方睡觉（`SleepView`）与 Continue 跳早 7 点（`LevelManager.OnNewBoot`）走 `StepTimeTil`
不经 `Update`，自算口径天然把这些跳变排除掉；改成跟随官方 Day 会让玩家睡一觉就白跳一期。
由 `tests/DailyReportPersistenceGuard.py` 守卫。

**建筑面（发布即冻结）。** 建筑 ID `bossrush_daily_mailbox`，占地 1x1，
造价 500 金，`maxAmount=1`。玩家放置记录以此 ID 进官方 `BuildingData` 存档，
**永不可改名**，否则老存档里的报箱会变成缺 prefab 的幽灵。
prefab 名 `BossRushDailyMailbox` 必须与 `BuildingInfo.prefabName` 严格一致
（官方 `GetPrefab` 按 `e.name == prefabName` 匹配）。

**本地化面。** key 统一使用 `BossRush_DailyReport_` 前缀，唯一来源是
`Localization/DailyReportLocalization.cs`，由 `InjectLocalization_Extra_Integration()` 注入。
建筑键按官方约定用 `Building_bossrush_daily_mailbox` / `_Desc`（不带模块前缀）。
**日报正文不进本地化表**：它是每天变的动态长文，塞进全局字符串表既污染表也无法按天变，
一律走 `L10n.T(cn, en)` 内联。

**UI 层级面。** 不新增层级常量，复用既有 `BossRushUILayers.Panel = 2000`。
纸张的浅色配色是局部参数不是第二套 token：`BossRushUI.ApplyPanelSkin` 只给形状不给色。

**零新增 TypeID、零新增资源制品。** 奖品全部从官方物品表按品质随机抽取
（经 `LootBlacklistRegistry` 过滤），不新造物品；报箱优先加载专属 bundle，
缺席时借用已加载的许愿台模型，否则使用几何报箱模型（石砌基座 + 箱体 +
半圆柱顶 + 小红旗 + 报纸卷，`CreatePrimitive` 自带的 Collider 必须删）。
报箱 PNG 已有本地制品；专属模型只需在 `Assets/buildings/` 放同名 bundle，代码零改动。

**发奖路径。** 走 `CourierService.QuickDeliverItems` → `PlayerStorage` 快递缓冲
（官方 `StorageDock` 待领 UI），因此玩家在战斗中跨天也安全，不会往战斗背包里塞东西。
发放顺序是**先发后标记**：奖品到手才置领取掩码，宁可极端情况下重发也不吞奖励。

Breaking：

- 改名或复用建筑 ID `bossrush_daily_mailbox`。
- 改名存档 key `BossRush_DailyReport_v1` 且无迁移。
- 把一天的秒数从 86300 改成 86400（会与官方时钟累计漂移）。
- 把计时改成跟随 `GameClock.Day` 或订阅 `OnGameClockStep`。
- 把 DTO 改成嵌套结构（会逼出第三套 JSON 解析器）。

## 7. Harmony、反射与官方游戏契约

**独立联机发布入口（2026-10-19，COMPAT / WIRE+ / OPERATIONAL）。** 官方加载器按 `ModInfo.name` 查找同名 DLL 和 `<name>.ModBehaviour`，并按 name 去重；它没有硬编码要求 name 必须为 BossRush。联机元数据模板为 `tools/coop_release_info.ini`，name 冻结为 `BossRushCoop`，入口为 `BossRushCoop.dll` / `BossRushCoop.ModBehaviour`。核心继续是 `BossRush.dll` / `BossRush.ModBehaviour`：EasySave3 的 typed 存储记录短程序集限定名，不能随展示名改动核心程序集、DTO 命名空间、存档 key 或 ModConfig 身份。

入口 `Common/Infrastructure/CoopModEntry.cs` 不静态引用核心。先拒绝旧版已激活或 BossRush 程序集已载入的进程，安装窄 Harmony 前缀后，才从当前包路径显式加载核心；核对实际 Assembly.Location、程序集名与组件类型。核心组件与入口共用 GameObject，保留 Unity 原生生命周期顺序；Setup 和停用通知转发，失败销毁官方加载器未回收的入口对象。

互斥前缀只针对官方 public `ModManager.ActivateMod(ModInfo) : Duckov.Modding.ModBehaviour`，只拒绝 BossRush / BossRushCoop 的后续激活；其它 Mod 放行。没有 HarmonyPatch 元数据、事件订阅或 Update。核心载入后门控保留到进程退出，因为 Mono 普通 AppDomain 无法卸载它；停用后重新启用或切换两版必须重启。门控不持有 Unity owner。核心尚未载入的失败才撤销前缀。

`compile_official.bat` 分别编译核心与入口，部署目标为游戏目录 `Mods/BossRushCoop`；两份 DLL 缺一不可，正式构建部署后核心 `BossRush.dll` 与入口 `BossRushCoop.dll` 都逐字节核对。owner 未要求时不生成候选包或 ZIP。完整本地候选包由 `tools/package_coop_release.py` 从新目录创建，按权威资源清单选择文件，包含 cutscenes、不透明 wish_config.dat、没有运行时后备的资源树（百兽志身体 `Assets/Bestiary/Bodies` 与空壳 `Assets/Bestiary/Hollow`、望月川模型 `Assets/Moonwatch/Models` 与绿植数据 `Assets/Moonwatch/moonwatch_greens.bytes`、丧尸 Boss 装备 `Assets/ZombieMode/BossGear`，缺了就打包失败）及既有根音频 Assets/dragonToSecond.mp3、Assets/hurt.mp3、Assets/ngm.mp3；第三方 DLL 不入包。包外清单记录逐文件 SHA-256，根元数据和模板都不能带既有 publishedFileId。已安装依赖核对为 EscapeFromDuckovCoopMod（3591341282）、LiteNetLibLoader（3591339491）、HarmonyLoadMod（3589088839）。发布平台的必需项需在正式发布时另行设置。文件校验、真实 DLL 元数据和替身回归不能替代改名候选的实机冷启动、互斥与旧档验收。

Mod 对官方游戏没有稳定 public API，依赖 Harmony patch、`AccessTools`、字符串反射和强绑定类型。

高风险：

- `[HarmonyPatch(typeof(...), "...")]` 目标方法。
- `Projectile.Init(ProjectileContext)` 等重载敏感目标。
- Projectile 私有字段 FieldRef。
- `CharacterMainControl` 事件字段、装备槽、商店、场景生命周期。

Breaking/Operational:

- 官方游戏更新后目标消失或签名漂移。
- 新 patch 未指定重载导致 `PatchAll()` 歧义。
- 反射失败被 catch 吞掉造成静默功能死亡。

官方更新后按 `docs/architecture/Harmony补丁契约稳定性.md` 复查。

血猎追击（2026-12-25，COMPAT / WIRE+）用 `ModeFPathRequests` 核对 `AI_PathControl.MoveToPos(Vector3)` 的回调构造与 `Seeker.StartPath(Vector3, Vector3, OnPathDelegate)`。仅本局登记的 Boss 按控制器复用回调。同帧合并排队或计算中的同一请求时也核对默认预处理、即时回调、回调身份、寻点策略与导航图。ABPath.Prepare 会写入区域及工作坐标，这两项只在排队时核对。跨帧要求 PathQueue、NotCalculated、原始和生效起终点完全一致、默认寻点条件及相同图和回调配置，且自入队不足 2.5 秒。变更官方程序集后需检查 Path.Reset、Seeker.StartPathInternal、pathID、取消后的队列行为和 StopMove 清除等待标志的行为。

移动追击按新坐标重新派发。`ModeFCancelledPathPatch` 只在新请求成功替代旧请求后标记已取消的在队 ABPath。工作线程仅查托管字段和弱表，核对错误状态、Processing、pathID、约束和回调引用。附加寻路监听或身份不符走原版。升级 A* 后核对 ABPath.Prepare 前的 PrepareBase、失败后不执行 CalculateStep、空临时节点清理、回调及对象池重置。`ModeFPathFollow` 匹配 `AI_PathControl.Update()` 中路点读数和方向计算。只沿用本帧最后一次 Distance 的输入和长度，保留原版路点推进、减速与停止。

血猎追击的 `ModeFSearch` 匹配 `AIMainBrain.DoSearch(AIMainBrain.SearchTaskContext)`。仅限同一同步搜索的方向和同一候选的连续位置读取。官方更新后检查高度判定到角度计算之间的指令、候选顺序、遮挡射线前的位置重读及拾取回调。匹配失败保留原版搜索并记录诊断。

`ModeFSoundBroadcast` 匹配 `AIMainBrain.MakeSound(AISound)` 内 OnSoundSpawned 委托调用，保留后续 FilterPlayerHearSound。只在血猎的 combatSound 同步分发内共享 Time.time，嵌套和异常用 finally 还原。`ModeFSoundListener` 在 `AICharacterController.OnSound(AISound)` 保留原 Distance 和严格听距比较，复用距离求方向。Unity 更新后需复核 Vector3.Normalize 的阈值及除法顺序。

`ModeFProjectileBuffers.cs` 匹配 `Projectile.UpdateMoveAndCheck()` 中的检测起点计算、SphereCastAll 后写入 hits 的 ToList、单次命中从 Contains 到 `GetComponent<DamageReceiver>` 之前的同索引访问，以及 `Projectile.Init()` 中赋值给 damagedObjects 后立即 Clear 的列表构造。默认起点运算在各模式中只取一次 transform，血猎指定首帧检测起点时直接采用该坐标。单次命中的碰撞体和场景对象不得跨 Hurt 回调复用。仅血猎追击启用时复用各弹丸的列表。保留物理查询、排序、命中处理和原版清空操作。若未匹配到相应指令，保留对应原版分配并记录诊断。

`ModeFBleedAnimation` 依赖 `Health.CurrentHealth` 的同步通知和 `BarDisplayController_HP.OnHealthChange(Health)` 的基类字段 bar。转写只匹配 `HealthBar.Refresh()` 和 `BarDisplay.SetValue(float, float, string, float)` 末尾的 DOKill / DOFillAmount 动画段，HUD 还需 SetEase。按官方具体返回类型绑定 ChangeEndValue、播放方向与 onKill。匹配失败时保留官方调用并记录诊断。用 `python tools/run_runtime_regressions.py --fixtures ModeFOfficialContract` 检查本机 DLL 的签名和 IL，实机挂载情况另看补丁日志。

丧尸模式寻路节流（2026-11-24，COMPAT / WIRE+）：`ZombieModePathRequestThrottlePatch` 是官方 `AI_PathControl.MoveToPos(Vector3)`
的前缀，显式指定 `Vector3` 重载，只在丧尸模式激活、调用者是本局在册且未结算的丧尸时生效。前缀返回 false 只是这一拍不重新寻路：
保留官方已算好的路径或在途请求，不改写 `path`、`seeker` 与 `waitingForPathResult`。官方更新后核对 `MoveToPos` 仍先取消在途请求、
`WaitingForPathResult` / `ReachedEndOfPath` / `path` 仍是公开成员；判定抛异常时放行官方寻路。
同一批的叠罗汉预防依赖 ECM2 `CharacterMovement.collisionBehaviourCallback`（`Collider → ECM2.CollisionBehaviour`）：官方不使用该回调，丧尸登记时仅在它为空时写入。ECM2 升级后核对 `IsWalkable(Collider, Vector3)`、`CanStepUp`、`CanPerchOn`、`CanRideOn` 仍读取它，且 `NotWalkable` 仍让该面不可站。

天空岛租约放下官方加载忙标志（2026-10-01，CR-2026-09-30-007，`COMPAT` / `WIRE+`）：官方 `SceneLoader.LoadScene` 的状态机
置起静态 `IsSceneLoading` 后若抛异常，catch 只 `SetException` 不复位，之后所有切图入口早返、Esc 菜单也打不开。
`SkyIslandRaidLease.ReleaseStuckOfficialLoadingFlag` 只在租约自己等待的那次进岛 / 返航加载抛异常后，用反射调这个属性的
非公开 setter 放下标志，再走 2 秒节流重试。官方更新后核对属性名与 setter 仍在；反射失败只记日志、保持原行为。

天空岛加载失败恢复补充（2026-10-07，COMPAT / WIRE+）：`SkyIslandSceneReferenceBridge` 在官方首次设置
`AsyncOperation.allowSceneActivation=false` 时登记本租约的原生加载操作，不能只依赖 `NextFrame` 观察。
黑幕等待或 `onBeforeSetSceneActive` 抛错后也须放行激活；Unity 操作完成前保留资源和补丁，黑幕只偿还本租约的引用计数。
返航失败即使岛图已被幕布卸载，也由原租约等待原生操作完成后重试；仅在失败返航的目标基地角色上跳过再次保存，
避免半恢复角色覆盖离岛快照，原岛角色与死亡保存照常。`NotifySaveBeforeLoadScene(false)` 仍会采集角色，不能靠该参数保护快照。

补丁启动扫描只允许把类级或方法级带 `[HarmonyPatch]` 元数据的类型交给 class processor；
普通业务方法名为 `Cleanup` 不得被 Harmony 当作 cleanup 回调。动态角色的
`MagicBlendState.OnStateEnter` 可能早于 `MagicBlending.Start`，兼容补丁只推迟未初始化的首个回调，
已初始化角色必须完整走官方方法。

套装元素吸收另有兼容观察补丁 `SetBonusDamageObservation`（2026-09-06，`COMPAT` / `WIRE+`），
目标仍为官方 `Health.Hurt`。安装必须唯一匹配元素抗性调用、连乘、最低 1 点、累加与
`finalDamage` 的数据流，只插入观察调用，不改写伤害。缺失或失配明确诊断并跳过元素治疗；
官方更新必须复验实际程序集 IL，不能回退为减免前因子占比估算。上下文只在主玩家启用相应
套装时采集，按一次 Hurt 调用持有并由 Finalizer 清理，嵌套调用互不污染。

自定义 Boss 按预定击杀时长减伤是 `Health.Hurt` 上唯一改写伤害的 transpiler：`BossKillPacePatch`
（2026-12-23，`COMPAT` / `WIRE+`）。在暴击与护甲之后、元素循环之前计算预算。仅记入进度表的命中跳过逐元素最低 1 点，防止多弹丸与多元素扣血超出预算。套装观察和限时补丁共用同一处最低伤害定位，
跳字、累加与掉血因此一致；官方更新后对不上就抛错拒绝安装（Boss 不减伤，其余照常），不能改挂到
循环之后或 Postfix。`damageType == realDamage` 且不是持续伤害（`isFromBuffOrEffect`）的、以及不是玩家这边打的不减：
脚本处决、清场一律写 `realDamage`，不要标成持续伤害；龙焰灼烧在资源里也是 `realDamage`，照减。

收获提示 `GardenHarvestNoticePatch`（COMPAT / WIRE+）只匹配 `Crop.Harvest()` 内唯一的
`Cost.Return(bool, bool, int, List<Item>) → UniTaskExtensions.Forget(UniTask)`，保留原交付与 Forget，
在两者之间包装等待任务。对三种后山果实，验证 prefab 后仅将 Return 的第二个 bool 改为优先进背包；
官方作物仍进仓库。发货正常完成后才提示名称、数量及对应去向；失败继续由原 Forget 观察。
失配保留全部原 IL 并警告；切图、换槽、换主角、停用或卸载后不迟发通知。

## 7.1 官方游戏行为：静默失败类陷阱

**独立地图复用官方能力（2026-11-13 核对，COMPAT / WIRE+）**

- 原版 `SodaPointLight` 不是普通 `UnityEngine.Light`：公开属性 setter 调用 `SyncToLight`，向官方网格代理写光色、硬度和衰减。活动相机的 `SodaLight` RenderObjects 在 `BeforeRenderingDeferredLights` 以覆盖材质读取 GBuffer 补光。自研 shader 灯数组只能证明环境通路，不能证明官方角色受光；使用 `Common/World/RaidOfficialIndoorLighting`，核对实际相机的层、队列、事件和覆盖材质，不修改全局 URP 来修一张图。
- `SodaPointLight` 实际材质为加法混合，多个覆盖球的贡献会相加；组件 READY 不证明曝光正确。按当前 shader、人物高度和房形复算总量及边角覆盖，实际颜色/衰减的原版用途须记录。自研环境灯数组和原生角色灯是不同通路，不把前者 HDR 色逐盏直接复制给后者。
- `SunFogTD` 由官方相机 overlay 绘制，与 `RenderSettings.fog` 分离。天气 target profile、最终 VolumeStack、LightControl 实际目标、RenderSettings.sun 和 SunFogEntry/全局 shader 雾参数分别取证；没采到现场值时不把灰雾认定为阴天，也不以关闭内置 fog 当作雾已关闭。
- 官方幕布以 Single 卸载旧场景；`MultiSceneCore.LoadSubScene` 也会先卸旧子场景。不能进入下水道后才从已卸载的基地户外获取唯一太阳。模板须在源存活时捕获为只含安全组件的停用对象，明确 owner；每趟独立复制并释放。原生天气系统保持光照权威，自研材质仅镜像当前场景的 `RenderSettings.sun` 与环境光。检测到副本 bakingOutput.isBaked 时将其转为实时（当前基地源为 Mixed 且已烘焙）；Umbra profile 会被官方写入，须克隆私有副本。不得手动驱动第二套太阳、强占高优先级 Volume 或改写共享 profile。
- `SubSceneEntry.IsInDoor` 是整个子场景的天气 / AI 语义，不是每间房的角色补光开关；没有已核实的 `CharacterMainControl.SetIndoor` API。脚点入室通过 `RaidIndoorRoofs` 调用官方 `OcclusionFadeObject` 的 `ShadowOnly`；雨棚和桥下的遮挡处理不等于封闭房间照明。
- 官方脚部 / 身体水体查询与 `Water` 层决定脚步和游泳；可见水面不等于物理水体。可走浅水按真实水面和地面配置触发体，不隔着不可走实心池体加水。跨层探地限定本图非触发地面碰撞、朝上面和接近脚点的高度，避免桥下高射线误中桥面。
- `SimplePointOfInterest` 的文字与颜色会被官方地图缓存；仅覆盖本地化字典不会刷新已有图钉。按状态或语言变化调用原生 `Setup` 更新登记；`Setup(null, key)` 保留图标。清理自己的图钉，不动官方其它标记。原生撤离图标的 `IsArea` 默认值可保留，不把小出口强改成不可辨认的小面积图形。
- `ItemAssetsCollection.InstantiateSync` 可能返回非空 `FallbackItem`，搜索品质条件也可能有软回退。关键提交物与奖励先核 prefab，再核实际 TypeID / Quality / StackCount / 所属 Inventory；计划数量和 `added > 0` 不是完整交付证据。停用父节点装箱，用现有 `TidegateInventory.Reservation` 扣费事务，库存完整且激活成功才提交；失败保留重试。“进图前携带”的不可堆叠凭证需冻结实例身份，不能仅冻结数量。
- `InteractableLootbox.OnStartLoot` 是通知，不是可返回 false 的准入门。官方 LootView 可能已先打开；`StopInteract` 或停用箱子不自动关界面，且原生 `OnUpdate` 会在事件返回后写回 `looting`。事后拒绝须只关闭目标库存对应的官方 LootView，并在原生栈退出后的 owner 更新中恢复被拒箱状态；离场清理和反向订阅顺序也要覆盖。不得全局关闭其它库存或只移远箱子。
- 休眠队伍的 AI 被停用时不消费官方听觉事件；地图专有唤醒适配仍须遵守官方声源类型、队伍过滤和每个成员的 `hearingAbility`，异步生成中的成员用自己的待生成点，不能以营地中心距离替代成员听力。

官方实现以 `鸭科夫源码/` 及当前游戏 DLL 为准；完整符号定位、失败路径与证据要求见 `docs/architecture/官方能力复用与自定义地图接入规范.md`。版本不吻合时查实际类型，不照抄历史行号。

**野外交互、轻量血量与附加射击（2026-10-23 核对）**

- `HealthSimpleBase.OnHurt` 先重新判定 `crit`，再按暴击倍率与非主玩家倍率扣血；随后发出的 `DamageInfo.damageValue` 仍是原始值。主玩家伤害累计须使用已判定的 `crit` / `critDamageFactor` 或实际血量差，不能把原始值当作最终伤害。核实：`鸭科夫源码/TeamSoda.Duckov.Core/HealthSimpleBase.cs`。
- `CA_Interact.SearchInteractableAround` 用 `CurrentAimDirection` 偏移查询球，角色朝向来自 `modelRoot.forward`，不能假定角色根 `transform.forward` 同步旋转。`InteractSelectionHUD.SetInteractable` 只在绑定时拷贝名称；`LocalizationManager.SetOverrideText` 不主动刷新已显示的文字。动态交互须刷新当前已绑定行，并保留分组选择。核实：同一官方源码目录中的 `CA_Interact.cs`、`CharacterMainControl.cs`、`InteractHUD.cs`、`InteractSelectionHUD.cs`。
- `Duckov.AudioManager.Bus.Apply` 只控制 FMOD 总线。独立 Unity `AudioSource` 要显式读取 Master 和 Master/SFX 的 `Volume`、`Mute`，包括暂停菜单内的设置变化；AI 听觉与玩家播放音量分开。核实：`鸭科夫源码/TeamSoda.Duckov.Core/Duckov/AudioManager.cs`。
- `ItemAgent_Gun.TransToFire` 仅在瞄点水平距离大于角色到枪口距离加 0.1 米、且 `CharacterMoveability > 0.5f` 时改用瞄点方向，其余保留枪口前向。附加弹道与后坐不能无条件取瞄点减枪口，否则脚边瞄准会翻向身后。核实：`鸭科夫源码/TeamSoda.Duckov.Core/ItemAgent_Gun.cs`。

**同步写盘失败与账户预检（2026-10-07，现装 DLL / IL 核对）**

- `SavesSystem.SaveFile` 先置私有静态 `bool saving=true`，再备份并调用 `ES3.StoreCachedFile`，末尾才置 false，方法没有异常处理区。物理写失败会把后续调用永久挡在 `IsSaving`。共享内容引擎和 Mode H 协调器通过 `BossRushSaveFileThrottle.RunSaveFile` 包装各自的同步调用：已有保存时拒绝调用；只在自己同步调用抛异常且字段仍为 true 时反射复位，保留原异常及 pending 交既有重试。字段缺失或类型变化保持原异常并记录 DevLog。此保护不覆盖官方自行发起、Mode G / 好感旧直调路径，不保证持续 IO 故障或进程终止时的未落盘事实；没有新增轮询或写盘机制。
- `EconomyManager.Pay(Cost, accountAvailable, cashAvailable)` 的前置 `IsEnough` 固定传 `cashAvailable=true`，把账户与现金物品数以 unchecked long 相加。即使实际禁用现金付款，接近 long 上限仍可能溢出并误拒。Mode H 先验证本金和下界，仅此和将溢出时用已有 `EconomyManager.Add(delta)` 做账户变动；普通金额保留 Pay 通知，现金物品不消耗。现装契约分别由 `JeffQuestFlow` 与 `IntegrationThirdReviewFixes` 只读元数据检查。

- 非激活克隆物品不会执行 Awake；官方 ItemAssetsCollection 的同步/异步 Instantiate 不保证 Initialize。动态注册补丁在同步、异步本地与 fallback 返回前幂等补初始化，确保 AgentUtilities.Master 指向实际实例，否则使用与丢弃都会失败。

下面每条都能在反编译源（`鸭科夫源码/`）里核实，而编译和 guard 都查不出来。共同点是**不报错**，表现只是「功能不工作」。
写到相关 API 时先对照这里；发现新的同类行为就追加一条，并写明核实位置。

**食用、收获与攻击事件（2026-09-26 核对）**

- `CA_UseItem.OnFinish` 在 `Item.Use(characterController)` 后无条件减 `StackCount`；
  `UsageUtilities.Use` 又会重新检查 `CanBeUsed`，失败时根本不调用 `OnUse`。只在 OnUse 内补偿，
  覆盖不了读条期间失效。后山果实前缀在 OnFinish 扣量入口重新验证实际主玩家/场景/使用资格；
  门通过但 TryBegin 失败仍沿原 Count KV 预补。其它物品照官方流程。
- `CharacterMainControl.Attack` 即使 `StartAction` 拒绝也会发 `OnAttackEvent`；需要成功近战的效果
  应监听同一角色的 `CA_Attack.OnAttack`（在 OnStart 内触发），并对原 action 实例退订。
- `Cost.Return` 的异步状态机不在当前反编译文本中。实际官方 DLL 显示：按 MaxStackCount 分堆，
  背包路线调用 `SendToPlayerCharacterInventory`，成功跳过仓库，失败由 Return 继续调用
  `SendToPlayerStorage`；后者经 `PlayerStorage.Push` 合堆/空格，余量序列化进入 `IncomingItemBuffer`。
  Harvest 在 Return().Forget() 后清格，所以成功提示必须等发货任务完成。只读 DLL 契约检查在
  `tests/fixtures/JeffQuestFlow/OfficialAssemblyContract.cs`，真实收获数量仍需实机验证。

**换模、雨天与菜地读档（2026-09-27 核对）**

- `CharacterMainControl.SetCharacterModel` 先 `StoreHoldWeaponBeforeUse`、`ChangeHoldItem(null)`，末尾
  `SwitchToWeaponBeforeUse`（切完无条件把 `holdWeaponBeforeUse` 置 -1）。`ChangeHoldItem` 受 `CanEditInventory` 门控，
  任一动作 Running 且未放行（`CA_UseItem`、近战、冲刺、交互……）时换手持物被拒，旧模型连同挂在它插槽上的手持物一起销毁。
  在 `CA_UseItem.OnFinish` 里换模 → 官方记下的吃前武器位被清成 -1 → `OnStop` 把玩家切到近战位（没近战武器就空手）。
  后山果实换模前后原样写回 `holdWeaponBeforeUse`；到期恢复等动作结束（最多 3 秒）再换回。
- `Health.ElementFactor(fire)` 在出击地图下雨时再减 0.15，结果不截断；`Health.Hurt` 对负最终伤害照样
  `CurrentHealth -= finalDamage`，也不钳上限。把火焰系数乘成 0 的免疫在雨天会变成火伤回血、血量越过上限。
  后山火系形态在雨天补一条 `overrideOrder` 排在乘算之后的 `Add +0.15`。`Stat` 按 `Modifier.Order`（默认等于类型枚举值）排序计算。
- `Garden.Start → Load` 遇到 `CropDatabase.GetCropInfo` 查不到的记录时，`Crop.Initialize` LogError 早退，
  但未初始化的 Crop 仍进字典，`Data` 为默认值；下一次 `Garden.Save` 就把原记录写成空 cropID，Mod 作物永久丢失。
  作物表必须在 `sceneLoaded` 那一拍注入；晚到时 `GardenSeedInjector` 对含空壳 Crop 的 Garden 重读一次存档。
  `ItemAssetsCollection.AddDynamicEntry` 在 `Instance == null` 时返回 false 而不抛异常，调用方要检查返回值。
  官方作物不浇水不累计生长（`Crop.Tick`）。

**任务奖励物品与提交物品（2026-09-27 核对）**

- 官方 `RewardItem` 把 claimed 写在 Quest 实例上、领取时 `PlayerStorage.Push`；`SubmitItems` 的已交数量也存在官方 Quest 快照里。
  我们每次加载都从 Mod 事实重建投影并剥离官方快照，所以两者都不能直接用：物品奖励行用
  `OfficialQuestProjectionItemReward`（照 RewardItem 的图标与「名字 xN」显示，「已领取」读交付事实），
  提交物投影成 `OfficialQuestProjectionTask`（身上够了才完成，交付后恒完成）。
- 交付事务只在共享核心 `OfficialQuestProjection.TryCommitDelivery`：先生成奖励物（先问 `GetPrefab`，缺件整体中止），
  再用 `SkyIslandInventoryTransaction` 整份预留背包里的提交物，客户端 `Deliver` 成功才收走提交物、发出奖励物，失败原样归还并销毁预生成物。
  已交付的重试只补事实，不收不发。提交物只认主角背包（官方 `GetItemCount` 还数仓库与宠物背包，这里有意更严）。

**生成与激活**

- `CreateCharacterAsync` 传 `relatedScene != -1` 且 preset 的 `setActiveByPlayerDistance` 为 true 时，角色进官方
  `SetActiveByPlayerDistance`：玩家跑出约 100 m 就被 `SetActive(false)`，`IsDead` 仍为 false，波次永不结算、NPC 服务凭空消失。
  Mod 刷怪统一经 `Utilities/SpawnedEnemyActivationHelper` 解除；NPC 用 `SetRelatedScene(sceneIndex, false)`。
- 官方 preset 的队伍可能是中立，生成后必须走敌对性安全网（`AGENTS.md` §4.5）。
- `LootBoxLoader.Awake` 按位置哈希随机 `SetActive(false)` 箱子。复用官方 `InteractableLootbox` 预制体时：
  在**未激活**的暂存父节点下 Instantiate；用 `DestroyImmediate` 摘掉 `LootBoxLoader`（`Destroy` 帧末才生效，挂到活动父节点会本帧触发 `Awake`）；
  激活前摆好世界坐标；再调 `InteractableLootboxInventoryHelper.EnsureLocalInventory`（官方按位置哈希共享 Inventory，靠近的箱子会串味）。
- 官方 `OnDead` 在倒下位置 +0.1 m 生成尸体箱，而 `CA_Interact` 按到交互体轴心的距离**严格小于**取唯一目标：同点的第二个交互体整局选不中。
- 改敌人体型只缩放 `characterModel`，不改角色 transform：`CreateCharacterAsync` 返回时角色已初始化，事后缩放会让碰撞体、导航半径与官方口径失步。染色走 `MaterialPropertyBlock`，碰 `sharedMaterial` 会污染同款的所有敌人。
- `AICharacterController.noticed` **不是「看见玩家」**：它在「听见一处声音」（`OnHeardSound`，距离 < `sound.radius * hearingAbility`）或「挨了打」（`OnHurt`）时置 true，**而且全程不复位**。
  队友在几十米外开一枪、两伙敌人自己打起来，都会把它点亮。拿它当「发现玩家」用，表现就是敌人对着空气喊话、Boss 在玩家露面前念出场白——不报错、不掉帧。
  判断当前目标优先读 `searchedEnemy` 并与主玩家 `mainDamageReceiver` 比；视觉搜索和强制追踪可直接写该字段，不一定先有声音。无当前目标时才将 `NoticeFromCharacter` 与主玩家比，并同时要求 `isNoticing(timeThreshold)`，否则旧听声来源会误报；目标已转向别人时不能被旧来源覆盖。只要「最近有动静」用 `isNoticing(timeThreshold)`。
  核实位置：`鸭科夫源码/TeamSoda.Duckov.Core/AICharacterController.cs` 的 `noticed`、`NoticeFromCharacter`、`isNoticing` 与 `Update` 的 `searchedEnemy` 追踪分支。
- 该组件挂在角色的**子物体**上，根节点 `GetComponent<AICharacterController>()` 恒为 null。
- 要让一个敌人见谁打谁，别给它 `Teams.all`：`Team.IsEnemy(Teams.all, 任何队)` 恒为真，连它自己也算，官方索敌取最近的敌对受击体，会一直搜到自己。换成和两边都敌对的普通队伍（末班轨检机短路用 `Teams.lab`）。

**物品与属性**

- `ItemAssetsCollection.Search` 结果为空时会自行下调品质区间反复重搜。要精确品质带用 `GetAllTypeIds`；它经过 HashSet、顺序不稳定，固定 seed 抽样前先 `Sort()`。
- `InstantiateSync` 缺资源时返回空壳 `FallbackItem`（非 null、不抛），还会把同一个 TypeID 写回空壳，回读 `TypeID` 分辨不出。实例化**之前**先问 `ItemAssetsCollection.GetPrefab(typeId)`。
- 角色没有 `MoveSpeed`、`ReloadSpeedMultiplier` 这类 stat：移动只读 `WalkSpeed` / `RunSpeed` / `Moveability`，`MoveSpeed` 是 Animator 参数名。
  挂到不存在的 stat 会被 `RuntimeStatModifierTracker` 静默丢弃（`StatKeyExistenceGuard`）。
- 不设 `item.Value` 时 NPC 商店标价 0（价格 = Value × 耐久比 × priceFactor）；有耐久的装备要 `EquipmentHelper.AddRepairableTag`，维修入列门是 `ItemRepairView.CanRepair`。
- `EquipmentHelper.AddModifierToItem` 不幂等，配置器又可能被重复调用；要「保证存在一条」时用 `EnsureModifierOnItem`。
- 每次进图官方都重建主角与 `CharacterItem`（`LevelManager.LoadOrCreateCharacterItemInstance`），挂在旧 Item 上的运行时 Modifier 与旧角色上的特效随之作废。
  装备类「激活态」要在 `LevelManager.OnAfterLevelInitialized` 先停用再重查。
- `InteractableBase.interactTime` 是私有序列化字段，`AddComponent` 出来恒为 0（首帧就完成）。要读条时经 `ModeFItemConfigHelper.SetHiddenMember` 写入，**读回 `InteractTime` 核对**，不一致打警告。

- 官方投掷物按物品身份取 `ItemAssetsCollection.GetPrefab(typeId)` → `ItemSetting_Skill.Skill` → `Skill_Grenade.grenadePfb`，不按 `fire` 名称子串或 `fxType` 猜燃烧弹（`Firework` 烟花同样命中）。龙裔使用官方 #941 / `Item_FireGrenade`；缺失时走明确后备，不能随机挑手雷。
  `Skill_Grenade.OnRelease` 还会写 `createExplosion`、`explosionShakeStrength`、`SkillContext.effectRange`、`delayFromCollide`、`delay`、`isLandmine`、`landmineTriggerRange`；仅克隆 Grenade 会漏掉技能上的设置。核实位置：`鸭科夫源码/TeamSoda.Duckov.Core/Skill_Grenade.cs`、`Grenade.cs`。

**伤害与掉落**

- 官方角色互打（双方都不是主角）的伤害再乘 `打人者 characterPreset.aiCombatFactor ÷ 挨打者 characterPreset.aiCombatFactor`（`Health.Hurt`），主角打人、挨打都不经过。各官方预设的系数差得很远，让敌人自己打起来之前先算一遍；想压住互打只改那份克隆预设的系数，不动枪和血。
- 玩家装备 / 奖励自建爆炸显式传 `canHurtSelf: false`（官方默认 true 时 `selfTeam = Teams.all`）；明确带伤己风险的玩法如共享变异「天降殉爆」保留 true。玩家效果 `DamageInfo` 置 `isFromBuffOrEffect = true`、`fromWeaponItemID = 0`，避免被只认直接击杀的系统当成击杀起链；敌方技能保持原来的受击反应语义。
  `OnHurt` 与 `OnDead` 都可能正处在官方 `ExplosionManager` 的循环里，嵌套 `CreateExplosion` 会覆写它共用的 colliders / damagedHealth，追加爆炸须先让出一帧。延迟请求在暂停时等待，换局 / 切图 / 装备 context 失效 / 玩家死亡时作废；丧尸模式复用 RunOnlyObjects，执行完即移除记录。
  原爆炸禁止自伤时，接口失败后的 player-only fallback 也不能伤害施放者。`AffixCombat` 以生产入口与官方缓冲语义替身验证这些边界，实际物理与性能仍待实机。
- 想让**原版地图**击杀也掉落，挂 `CharacterMainControl.OnDead` 前缀（`Patches/Combat/CharacterOnDeadPatch.cs`），只在 Mod 奖励箱协程里加是不够的。
  走 OnDead 必须补齐 defer 协议的四处接线，掉落 roll 在死亡帧定下并随 pending 携带（`ExtraBossDropDeferGuard`）。

**时间、界面与输入**

- `TimeScaleManager` 在暂停菜单（`GameManager.Paused`，它是 `UIPanel` 不是 `View`）与拍照模式时把 `timeScale` 置 0；`CountDownArea` 按 `Time.time` 计时。
  玩法计时走游戏时间；表现层走 unscaled 时，暂停中要停推进（`BossRushUI.IsGamePaused()`）。
- NPC 完整对话必须用真实角色的官方 `DialogueActor` / `IDialogueActor`，经共享 `DialogueManager` 驱动 `Dialogues.DialogueUI`；原版气泡只用于短招呼，`BossRushConfirmDialog` 只用于纯操作确认。UI 为单 owner，排队者不消费当前 owner 的取消输入；切图/角色销毁取消本次请求并退订，不能把排空时的默认选项当成真实确认。提交前取消无副作用，提交后的结果页关闭与场景失效分别处理。详见 `Common/UI/AGENTS.md` 和 `docs/architecture/官方能力复用与自定义地图接入规范.md` §6.3。
- 官方 HUD 显示条件是：无存活隐藏令牌、`View.ActiveView == null`、`!DialogueUI.Active`、`CustomFaceUI.ActiveView == null`、`!CameraMode.Active`，本库判定收在 `BossRushUI.IsOfficialHudHidden()`。
  官方 Views 画在 sortingOrder 100，本库 `HudOverlay` 是 1200，常驻 HUD 不跟随显隐就会压在背包、地图、对话上面。
- 官方 HUD 画布是 2560×1440 按短边缩放，本库是 1920×1080 Expand，1 本库单位恒等于 4/3 官方单位。避让官方 HUD 按预制体实测，不按截图估。
- 输入资产 `Duckov Controls` 只有键鼠方案，没有手柄绑定；`UIInputManager.OnNavigate` 在 started / performed / canceled 各发一次，自绘面板导航按边沿走一步。
- `NoteIndex.SetNoteDynamic` 只写查询字典、不写 `notes` 列表，两边都写界面才看得到；`titleKey` / `contentKey` 是只读派生属性，文案走 `LocalizationHelper.InjectLocalizations`。
- `NoteIndex` 的解锁状态随官方存档写进 `NoteIndexData`（`Save()` 挂在 `OnCollectSaveData` 上，`unlockedNotes` 与 `readNotes` 两份列表都从 `unlockedNotes` 拷）。所以镜像我们自己的图鉴条目**就是在写官方存档键**：卸载 Mod 后只剩带本 Mod 前缀的孤儿 key，官方读档不报错，图鉴「已解锁数」可能虚高。
  2026-09-14 拍板接受为例外（天空岛见闻、征程线索；2026-11-05 起含潮闸镇的信、日志与收尾，键前缀 `BossRushTidegate_`；2026-11-11 起含末班编组站的三条线索与收尾，键前缀 `BossRushLastShift_`；2026-12-23 起含《岚潮风录》4 篇，键前缀 `BossRushStorm_`，权威为 `StormSurgeState.FlippedNow` 与 `StormEnvoyHost.Beaten()`，遇百兽志写屏障时不改动镜像）。我们的存档仍是权威，镜像双向同步：官方点亮而我们存档里没有的，经公开属性 `UnlockedNotes`（返回的就是解锁集合本身）收回并照官方写法调 `onNoteStatusChanged`。
  潮闸镇先加载当前槽并检查可写性。遇到未知版本、损坏数据或写故障，不依据返回的默认值回收官方笔记，也不提前点亮尚未接受的剧情事实。
- 切图前要禁输入，就用**当前场景内的临时对象**调 `InputManager.DisableInput`：`blockInputSources` 只在源销毁或失活时解封，挂 DontDestroyOnLoad 会让输入永久锁死。
  `SceneLoader.LoadScene` 同步拒绝时 `LoadFinished` 立刻为 true，等待场景的循环必须看它。
  官方在 `allowSceneActivation = true` 之前等待玩家“点击继续”；天空岛等场景根节点时仅对本租约仍加载、无错误且 `LoadingComment == "Wait for click..."` 的阶段延长期限，点击后真实加载仍须超时。官方更新后复核诊断字符串与激活顺序（`SkyIslandRaidLease.HasSceneLoadTimeRemaining`）。
- `DialogueBubblesManager.Show` 在 manager 缺席，或无可复用气泡且 prefab 缺失时，正常完成 UniTask 而不显示。异常也会进入返回任务，`Forget` 没有同步抛错不代表发送成功。
  天空岛只发送非交互、正时长气泡：主线程调用后正常展示必定跨帧；已完成任务只消费一次结果并拒绝记账，挂起的请求用异常观察回调消费一次。该判断依赖官方当前 `Show` / `ShowTask` 合同；官方更新时需复核，计数不是像素可见性证据。
- 岛上判夜 22–6（`SkyIslandNight.StartHour / EndHour`），刻意等于官方 `TimeOfDayController` 运行时的 `nightStart = 22 / morningStart = 6`（官方 Volume 与敌人夜间感知同相；反编译源字段初值 19 / 5 会被 `LevelManagerPrefab` 序列化值覆盖，2026-09-25 F3 实机读出）；仍只经 `SkyIslandLighting.ClockHours()` 读 `GameClock`，不读 `AtNight`。官方改这两个值要跟着改（Dev 只读用例 `SKY_NIGHT_BOUNDARY_OFFICIAL` 实机比对）。
- `SceneLoader.LoadBaseScene` 恒传 `clickToConinue: true`（`<LoadBaseScene>d__47` IL 实查）：基地读完后停在「点击继续」，等 `clicked` 的循环没有超时；进等待前先 `SetActive(true)` 点击接收器 `pointerClickEventRecevier` 并把 `clicked` 复位。
  无人值守的流程要在接收器激活后调 `NotifyPointerClick`，否则玩法代码发起的返基地（Mode F / 丧尸撤离）会一直停在加载屏。卡加载时先看 `SceneLoader.LoadingComment`，官方每个等待点都写了一句（如 `Wait for click...`）。
- `Duckov.Quests` 接天空岛跨局主线（任务表 `SkyIslandOfficialQuestTable`，2026-09-16 授权）与鸭王征程六章（任务表 `CampaignQuestTable`，2026-09-22 owner 授权）；投影核心只有 `Utilities/OfficialQuests/` 一份：

  | Quest | 给予者（`QuestGiverID` 整数） | 接取 / 交付位 |
  | --- | --- | --- |
  | `590001` 云上的坐标 | 官方 Jeff（1），只在基地接、回基地交 | `PreludeAccepted` / `RouteUnlocked` |
  | `590101`–`590106` 鸭王征程 ch1–ch6（`590100 + order`） | 官方 Jeff（1），在基地接、在基地交 | 章节状态 `ContractActive` / `Completed`（权威 `BossRush_Campaign_Progress_v1`，见 §3.2）；交付另核对基地侧目标（菜地建成 / 战利品陈列，`CampaignBaseObjectives`） |
  | `590011` 点亮两端航标 | 苇白 `5901`（缺席时 `Search_B` 委托板） | `BeaconQuestAccepted` / `BeaconQuestDelivered` |
  | `590012` 钟庭之争 | 浮舟 `5902`（缺席时 `Search_A` 渡口工台） | `BellCourtQuestAccepted` / `BellCourtQuestDelivered` |
  | `590013` 归航钟 | 钟守 `5903`（缺席时 `Search_H` 钟庭装置） | `HomecomingQuestAccepted` / `HomecomingQuestDelivered` |

  区间 5900–5949 归 BossRush 的自定义给予者（官方 UI 不显示给予者名，`Quest.Compare` 只做整数减法，`GetAllQuestsByQuestGiverID` 只做相等比较）。
  BossRush 保留任务 ID 段：`590001`–`590099` 天空岛入口、`590011`–`590013` 岛上主线、`590101`–`590106` 鸭科夫征程六章、`590201`–`590214` 新内容一次性引导、`590224`–`590299` NPC 委托；章节下一可用 `590107`。征程六章的奖金由 `CampaignProgressService.TryDeliver` 的补偿式事务发放（官方奖励行只展示 `def.RewardCash`，`PayReward = null`），线索与设施 token 同一事务；引导任务以 `acceptedGuides` / `experiencedGuides` / `completedGuides` 为权威；2026-09-27 起交付发奖金（`CampaignProgressService.TryDeliverGuide`，与章节同一套先发钱、写事实、失败退款、会话闩）与奖励物品，数值只在 `Campaign/CampaignRewardTable.cs`；2026-09-25 owner 明确授权挂 Jeff，接取和交付均限基地；官方 UI 没有「放弃任务」入口，`TryAbandonContract` 只留 Dev 演练。
  `590216` 为 2026-11-11 owner 明确授权的 Jeff 末班编组站引导（「末班车还在剪票」），客户端 `LastShiftJeffIntro` 登记共享 `OfficialQuestProjection`；本槽没接过、没交过且编组站两个包都在时可接（2026-11-11 起不再要求「没见过余响、没撤离过」：接之前见过她，目标直接算完成），接取与交付限基地，目标为在仓库区和余响对话（剪票上车也算），事实在 `BossRush_LastShiftYard_Story_v1`。无提交物、金钱或实物奖励；死亡不撤销（见过就是见过）。
  `590217` 为 2026-11-19 owner 明确授权的 Jeff 收藏册引导（「压箱底的老物件」），客户端 `CollectionJeffIntro` 登记共享 `OfficialQuestProjection`；本槽没接过、没交过时在基地可接，接取时把一本收藏册放进背包（放不下进仓库）并让基地售货机上架收藏册，目标为用收藏册登记任意一件收集品，交付限基地；无提交物、金钱或额外奖品，死亡不撤销；事实在 `BossRush_CollectionBook_v1`。
  `590218` 为 2026-11-28 owner 明确授权的小明祝融喷火器任务（「龙鳞里的火」），给予者为官方小明（`QuestGiverID.Ming`），客户端 `ZhurongMingQuest` 登记共享 `OfficialQuestProjection`；本槽没接过、没交过、人在基地且 `AchievementTracker.TotalDragonKingKills > 0`（累计击败过龙皇，旧档直接可接）时可接；提交物为身上一枚逆鳞，奖励为祝融喷火器 500221 与它的蓝图 500222（背包放不下进仓库）；无局内目标，死亡不撤销接取；事实只写 `BossRush_Zhurong_Acquisition_v1`，官方任务快照由投影核心过滤。交过任务、配方未录入时，小明的 `StockShop` 运行时补一条蓝图条目（`forceUnlock`、单价系数 20、库存 1，写法同收藏册上架），录入后撤下；条目在场时它的库存数会随官方 `StockShop` 存档一起写下（与收藏册同口径，卸 Mod 后官方按 TypeID 找不到条目即忽略），注入时库存重置为 1。
  `590370` 为 2026-12-22 owner 明确授权的老吴任务（「掌心转一圈」），给予者为官方老吴（`QuestGiverID.Xavier`），客户端 `DeagleSpinQuest` 登记共享 `OfficialQuestProjection`；本槽没接过、没交过、人在基地且去过农场镇（官方 `MultiSceneCore.GetVisited`，旧档直接可接）时可接；目标为在农场镇用沙漠之鹰 785 爆头击杀神秘商人（`MerchantName_Myst`，口径同官方 `QuestTask_KillCount` 只看最后一枪），打中即记，死亡不撤销；奖励为沙漠之鹰转枪模组 500521 一个并解锁工作台配方。事实只写 `BossRush_DeagleSpin_Quest_v1`。
  `590350`–`590369` 为 2026-12-23 owner 明确授权的岚潮终局接力主线（客户端 `StormStoryQuests`，独立模块 `Integration/StormStory/StormStoryRuntimeModule.cs`，登记共享 `OfficialQuestProjection`），现用 `590350`–`590356`：`590350` 考古学家（`5910`）「风眼初开」、`590351` 闸伯（`5914`）「潮信 · 沉锚」、`590352` 余响（`5915`）「铁信 · 脱轨」、`590353` 浮舟（`5902`）「云信 · 长帆」、`590354` 考古学家（`5910`）「三风归谷」、`590355` 老观测员（`5930`）「假月与真龙」、`590356` 考古学家（`5910`）「风止录」。旧档已满足击杀条件的直接可交；无提交物扣除，死亡不撤销；奖励岚晶 + 金钱（补偿式事务）+ 经验（地图 NPC 交付时物品寄往基地自提点）。事实只写 `BossRush_StormStory_v1`。
  `590219`–`590223` 为 2026-12-03 owner 明确授权的考古学家百兽志任务，给予者为基地里的考古学家（自定义 `5910`），客户端 `ArchaeologistQuests` 登记共享 `OfficialQuestProjection`；前一条交了才出下一条，接取与交付限基地。判据读百兽志累计统计，旧档可直接交；无提交物，奖励为百兽志消耗品；死亡不撤销。事实只在 `BossRush_Archaeologist_v1`。
  `590224`–`590299` 为 2026-12-10 owner 明确授权的 NPC 委托段（照原版 NPC 的系列任务），客户端 `NpcQuestRuntimeModule` 登记共享 `OfficialQuestProjection`，定义表只在 `Integration/NpcQuests/NpcQuestCatalog.cs`。现用 `590224`–`590230` 叮当「龙火锻炉 -1..7」（给予者自定义 `5911`）、`590231`–`590235` 羽织「安神方 -1..5」（`5912`）、`590236`–`590240` 阿稳「加急件 -1..5」（`5913`）；第二批 `590241`–`590243` 闸伯「潮闸旧事 -1..3」（`5914`）、`590244`–`590245` 余响「末班车 -1..2」（`5915`）、`590246`–`590248` 晴禾「梯田 -1..3」（`5904`）、`590249`–`590251` 眠苔「药臼 -1..3」（`5906`）、`590252`–`590254` 折翎「守路人 -1..3」（`5905`）、`590255`–`590256` 苇白「风铃 -1..2」（挂岛上原有给予者 `5901`）、`590257`–`590258` 浮舟「点名册 -1..2」（`5902`）、`590259`–`590260` 钟守「木牌 -1..2」（`5903`）、`590261`–`590262` 阿稳「加急件 -6..7」（`5913`）；望月川启用时追加 `590263`–`590265` 闸伯「上游来水」，下一可用 `590266`。实物谢礼用 GiftTypeId，只有蓝图走补寄。
  每条 NPC 一条链：前一条交了、链上没有接着的才出下一条；大多数人不住基地，人在哪儿（普通出击图、竞技场与阵营模式、末班编组站剪票处、天空岛、地堡下水道、婚礼教堂）就在哪儿接、交，苇白 / 浮舟 / 钟守的两条接在各自原有航路任务交了之后、折翎的三条要先和解或打赢他，给予者挂在该 NPC 已有的交互组里（「任务」一项），当前场景没有官方 `QuestGiverView` 时不挂。目标三种：交物品（官方提交行，交付时收走）、接取后打倒指定 Boss（龙裔遗族 / 焚天龙皇 / 幽灵女巫与十位天空岛头目 / 岛主，主角击杀、Mode H 与基地不算，接取前打的不算；岛上的走 `SkyIslandBossForge.Defeated`），或剧情进度（闸伯：读信、四页闸工日志、交怀表，读 `BossRush_Tidegate_Story_v1`；余响：三条线索与交票根，读 `BossRush_LastShiftYard_Story_v1`；剧情原有的交付路径不变，任务只读，进度满了回去找人交差；闸伯第一条在信寄到时自己挂上）。奖励为经验（官方 `Reward_Exp` 行展示，交付时 `EXPManager.AddExp`，官方经验快照与完成记录同批写入）、金钱（先发钱再写事实，失败退款；与天空岛同一补偿式事务，`EconomyData` 随本槽快照）与蓝图 / 配方 / 设计图 `500452-500482`（在基地进背包、放不下进仓库；出击中经 `RewardsToInbox` 寄往官方待领取区，回基地在仓库领）；死亡不撤销接取。事实只在 `BossRush_NpcQuests_v1`。
  `590215` 为 2026-10-22 owner 明确授权的独立 Jeff 蚀日花冠引导，使用 `EclipseBloomIntroduction` 客户端登记共享 `OfficialQuestProjection`；接取和交付限基地，目标为普通 37 号探索中击败当前遭遇 owner 持有的花冠。无提交物、额外金钱或实物奖励，专属盾片由 Boss 掉落且不收走；主玩家死亡立即撤销 accepted / defeated，随后共享核心移除四类官方投影，可回 Jeff 重新接取，不自动重接，不锁地图或其它进度。
  运行时向官方 `QuestCollection` 注册 prefab，接取、任务日志、目标完成通知与交付按钮均走官方 `QuestManager` / `Quest` / `Task` / `QuestGiverView`；岛上三条只在岛上接、岛上交，返航后仍留在官方任务日志里。
  各客户端的 Mod 分槽事实是唯一权威（天空岛为 `BossRush_SkyIsland_Story_v1`，花冠引导为 `BossRush_EclipseBloom_Introduction_v1`）；官方 `GenerateSaveData` / `SetupSaveData` 快照会剥离这些 ID 的 active、history、completed、ever-inspected 记录（`Quest.SaveData.questGiverID` 随整条记录一起剥掉，卸载后不留野枚举值），
  加载后从 Mod 事实重建官方投影，保证卸载后 `"Quest"/"Data"` 没有孤儿 ID；`completedQuests` 的残留还会把 `IsQuestAvaliable` 永久钉死，所以四类一个都不能少。
  已接受的副作用：已交付任务的 history 投影缺失时用 `ForceComplete` 重建，会再发一次 `Quest.onQuestCompleted`（`AchievementManager` 查不到 `Quest_59xxxx` 直接返回，`BDSManager` 上报一条匿名遥测），每次加载每条至多一次。
  所有补丁与清理都按条目验证专用模板所有权（ID + 对象名 + 核心专用 `OfficialQuestProjectionTask` 组件）；ID 冲突时那一条 fail closed，不得改动占用相同整数 ID 的其它内容。
  实现落点（2026-09-22）：注册 / 投影 / 四个 Harmony 补丁 / 四类快照过滤 / 给予者扫描全在共享核心 `Utilities/OfficialQuests/`（唯一实例由 `OfficialQuestRuntimeModule` 持有，注册顺序先于天空岛与征程；守卫 `tests/OfficialQuestProjectionGuard.py`）；天空岛桥只是客户端（`IOfficialQuestClient` + `OfficialQuestBinding` 闭包）。
  官方 `QuestGiverView` 在出击图缺席时不挂岛上给予者（fail-closed，自绘面板照常）。岛上按出击刷新的居民委托不接跨局 Quest。

**NPC 商店（StockShop 动态创建，2026-10-17 反编译源核实）**

- `StockShop.merchantID` 序列化默认值是 `"Albert"`（基地官方商人）。`AddComponent<StockShop>()` 立刻跑 `Awake`：按 Albert 的档案填条目、读 `StockShop_Albert`，
  并订阅 `SavesSystem.OnCollectSaveData += Save`。不改 ID 的话，NPC 商店开着时一旦存档，就会用 NPC 商品的库存覆盖官方 Albert 的库存存档。
  `NPCShopSystem.ConfigureShopIdentity` 在 `AddComponent` 后同帧改成 `BossRushNpc_<npcId>` 并回读核对（`Awake` 只读，不写）；
  随后 `DetachOfficialShopSaveHooks` 用同一实例的 `Save` / `Load`（私有、无参）建委托，从 `OnCollectSaveData` / `OnSetFile` 退订，
  官方 `OnDestroy` 再退订一次是空操作（2026-10-18）。
- `ShowUI` 先调 `RefreshIfNeeded`：新对象的 `lastTimeRefreshedStock` 落在很久以前，必定 `DoRefreshStock`，把库存补满、重掷 `possibility`。
  所以「每次开店新建 `StockShop`」等于每次开店都补货。现金 NPC 商店的库存改由 `NPCShopStockLedger` 按游戏日管理并跟好感存档走，
  `SuppressOfficialRestock` 把 `refreshAfterTimeSpan` 推到 3650 天、`lastTimeRefreshedStock` 写成当前时间、`refreshStockOnStart` 钉 false。
  净化点商店（丧尸模式局内）保持每次开店满库存，不和基地共用库存。执行回归：`NpcAuditFixes`（规则）、`NPCShopPayment`（回写）。

**渲染与程序集**

- 自定义友好 NPC 姓名沿用 `DuckovDialogueActor` / 商店 UI。`HealthBar.LateUpdate` 在目标失活或 `Health.Hidden` 时释放，并按镜头前方判定切换 `FadeGroup`；复制出独立标签、移除行为再强制显示，会绕过上述控制并在不同视角产生常驻大字。`NPCNameTagHelper` 的旧登记入口只保留兼容与显式本地化更新，不新建 Health、actor 或常驻 UI，不改官方姓名 key。核实位置：`鸭科夫源码/TeamSoda.Duckov.Core/Duckov/UI/HealthBar.cs`、`Integration/Utils/NPCNameTagHelper.cs`（2026-10-21）。
- 迷雾是组件与层级控制链，不是换成游戏材质就自动生效：`DuckovHider` → `CharacterMainControl.Hide/Show` → `CharacterModel.SyncHiddenToMainCharacter` → 已登记的 `CharacterSubVisuals.SetRenderersHidden`。装备 `SetParent`、手持 `SetHolder` 不自动添加 `CharacterSubVisuals`；只有枪的 `ItemAgent_Gun.BuildAgent` 显式补缺失组件并 `SetRenderers()`。自定义装备 / 近战由 `EquipmentFactory.EnsureModelSubVisuals` 在模型建好后补缺失组件，保留已有组件缓存；挂载时由其 `OnTransformParentChanged` 登记。运行时近战准备会重新写渲染层和显示状态，末尾须再同步角色 Hidden。核实位置：官方 `CharacterSubVisuals.cs`、`CharacterModel.cs`、`CharacterEquipmentController.cs`、`DuckovItemAgent.cs`、`ItemAgentHolder.cs`、`ItemAgent_Gun.cs`（同目录，2026-10-21）。
- `CharacterMainControl.Hide()` 对 `Teams.player` 早退，`CharacterModel.SyncHiddenToMainCharacter()` 对不敌对玩家的队伍强制可见；友好 NPC 不能靠改成敌对队伍获得迷雾隐藏。独立 NPC / 角色外附加外形用 `Utilities/ModEntityFogVisibility` 只控制已缓存 Renderer 的 `forceRenderingOff` 与 Light 的 `cullingMask`，不关角色、AI、碰撞或 `Renderer.enabled`，出入视野保留技能自身的显隐状态。与 `DuckovHider` 的场景和死亡语义一致，仅在出击图且主玩家存活时隐藏，停用 / 销毁还原并退订。
- `FOW.FogOfWarHider` 在 **FOW.dll**：`OnEnable` 立即读取 `SamplePoints`，注册时同步发出不可见事件；缺失源须在 inactive probe 上填好非空采样数组，订阅后再启用。优先复用角色已有源，避免重复探针。`PermanentlyReveal` 表示首次被观察后保持显示，不能当成出生就可见；禁用 hider 会发出可见事件，因此初始状态按 `!isActiveAndEnabled || NumObservers > 0` 对齐。以上由本机官方 DLL / IL 核对（2026-10-21）；现有反编译文本未包含该程序集，不以夹具替身当官方证据。
- `CharacterMainControl.Show()` 会清除角色的 `Hidden`；迷雾观察者只在变化时发事件，技能收尾擅自 Show 后，零观察者状态可能一直等不到下一次隐藏。技能应只恢复自身隐身 / 无敌状态，保留迷雾 owner 的状态。守卫 `tests/ModEntityFogVisibilityGuard.py` 覆盖安装与收尾接线，执行回归 `tests/fixtures/ModEntityFogVisibility/` 使用官方宿主替身验证状态恢复和退订；真实遮挡几何、URP 像素表现及性能仍需实机。

- 项目色彩空间是 **Linear**（`ProjectSettings` 的 `m_ActiveColorSpace=1`）：uGUI 的半透明在线性光里混合，屏幕上的相对亮度 `Y = Y(前景)·α + Y(背景)·(1-α)`。
  在 sRGB 数值上做 alpha 混合算出来的对比度严重偏高——深色半透明压暗底上的小字，sRGB 口径 5.95:1，线性实际 2.13:1。
  对比度复算一律按线性模型（`tests/SkyIslandUiContrastGuard.py`，模型钉在审核报告的复算值上），观感修复以实机截图取色为准。

- 游戏跑在 URP Deferred：自研世界着色器必须带 `UniversalGBuffer` pass，缺了进得去、走得动，但画面全黑（`docs/architecture/自研着色器与官方渲染管线约定.md`，闸门 `tools/verify_sky_island_bundle_shaders.py`）。
- URP 14 的粒子着色器声明了 `_BaseMap_ST` 却从不读，贴图坐标直接取顶点上的：用属性块裁贴图、滚花纹不报错也没效果，要写进网格顶点（`Common/Effects/BossRushGroundSheet.cs`，守卫 `MapEnemyVarietyGuard`）。平躺的公告板粒子（`HorizontalBillboard`）只画粒子尺寸的 0.707 倍，照判定半径画圈要再乘 1.4142（`BestiaryAbilityFx.FlatFix`）。
- 对字节数组加载的程序集，`Assembly.Location` 返回空串；在静态字段初始化器里拼它会抛 `TypeInitializationException`，把类型永久毒化。Mod 根目录一律走 `ModBehaviour.GetModPath()`。

## 8. Wiki 内容契约

- `WikiContent/catalog.tsv` 索引游戏内 Wiki 条目。
- markdown 文件路径、条目 ID、标题需保持 catalog 一致。

Breaking:

- 删除 catalog 条目但 UI 仍引用。
- 改条目 ID 或文件路径但不更新索引。

## 9. 外部服务与密钥

星愿许愿台使用飞书 API 记录愿望。密钥资料在本地 docs 中，可能含敏感信息。
生日活动周（12-16 起 7 天，`BirthdayCalendar.FestivalNow`）里送出的心愿在「心愿内容」字段前加 `【生日】`，表结构与字段不变；星灯取回时活动周里去掉标记、排在前面，活动周外带标记的不上墙（2026-12-09 owner 选定）。

Off-limits:

- 泄露 App ID、secret、token、webhook。
- 改外部请求 schema、鉴权方式、目标表格或部署配置，除非 owner 明确确认。

## 10. Guard 契约

`tests/*.py` 是静态契约守卫。代码结构改变时同步 guard；不要为通过而删除关键断言。

Breaking:

- 删除 guard 覆盖的不变量。
- 把 guard 检查对象移走但不更新脚本。
- 新增子目录后让 guard 漏扫。

## 11. Mode G Boss 池发布契约

2026-08-17 owner 已确认现有过滤 Boss 池可整体用于 Mode G：

- 唯一来源是 `InitializeEnemyPresets()` + `GetFilteredEnemyPresets()`，不维护第二份硬编码 Boss 名单。
- 托管三 Boss 的 Legacy preset 仍从普通官方池排除；空 key、同 stable key 多 preset 引用仍 fail-closed。
- 至少 1 个唯一官方 key 即可启动。6 个是完整编排目标；池为 1-5 个时，`ModeGWavePlan` 使用本局 `runSeed` 从已有 stable key 确定性随机复制 primary/reserve，不伪造新 preset、不修改 run-scoped 快照。
- `TrustConfiguredBossPool=true` 只批准现有池成员，不允许绕过池快照按任意字符串生成 Boss。
- `disabledBosses` 继续影响过滤池；只有过滤后没有任何可用普通 Boss 时，Mode G 才不消费入场物品并拒绝启动。

Mode G 入场与旧路牌契约（2026-08-18 owner 裁决）：

- 玩家携带船票与宿命回响信物即可沿 Mode F 同类自动分流进入 Mode G，允许保留当前武器、装备、弹药和消耗品；营旗与血猎收发器仍按 Mode E/F 优先级拒绝 Mode G。
- 旧 BossRush 路牌只保留三个 Legacy 难度选项，不再注入 Mode G 第四项。过图后由短命 `ModeGInteractable` presenter 打开契约二选一确认页。
- Mode G 不移动、卸下、复制或保险玩家装备；死亡损失继续服从当前地图的官方规则。

## 12. Dev F3 完整玩法验收契约（OPERATIONAL）

`DebugAndTools/F3GameplayValidationRunner.cs` 只允许 Dev 构建在基地、专用测试档、无活动模式、
无模态租约且存档空闲时启动。专用档标记与运行中标记均存当前槽；崩溃后运行标记保留，
下次启动先提示中断并执行安全清理。测试会推进该测试档的日报、遗种巢、模式与战役状态，
不得对普通档开放。

独立报告固定写到
`Application.persistentDataPath/BossRushTestReports/BossRushValidation_<runId>.log`；每个用例为
`CASE_ID | PASS/FAIL/SKIP | 耗时 | 场景 | 指标 | 原因`。取消必须输出 `CANCELLED`，清理失败
立即中止。最终空闲不变式包含模式、敌人、随机事件、临时 modifier、弹窗/输入租约、BGM owner
及遗种巢奖励债务全部为零。

“敌人”只指 runtime team 明确敌对 `Teams.player` 的存活角色；友军、设施 NPC 与遗种随从不构成
清场债务。全部已登记随机事件必须分别等待实际副作用完成并输出独立 `RANDOM_EVENT_*` case，不能只把
`TryForceTrigger=true` 当成功。完整验收期间普通消息和大横幅不进入官方通知队列，所有退出路径
必须复位该抑制标记。

清场同时统计带 `BossRush_` / `ModeD_` / `ModeE_` / `ModeF_` / `RndEvt_` / `ZombieMode_`
前缀的模式自有角色，即使对象已 inactive 也不能跨用例残留。调用安全清理后最多逐帧等待 2 秒，
允许 Unity 完成延迟 Destroy；仍不满足空闲不变式时必须输出 hostile/owned 明细并立即中止。

## 12.1 共享刷怪后处理与模式角色生命周期契约

`ModeEFSpawnPostprocess` 是共享刷怪核心的分帧队列，不只服务 Mode E/F；标准模式随机事件 Boss
也会借用。`TickModeEFSpawnPostprocessScheduler()` 必须在 `TickWavesArenaRuntime` 的 early-return
之前推进，不能以 Mode E/F active 状态门控。空队列路径必须保持 O(1) 且无分配。

Mode D 角色进入 `modeDCurrentWaveEnemies` 前必须确认 runtime team 对 `Teams.player` 敌对；
仅设置 AI target 不构成敌对性证明。无法修正的角色必须拒绝登记并销毁。模式结束、重复结束与
异常退出都必须注销恢复监控、禁掉落、销毁已登记实体，再清登记表。

Mode E/F 的克隆 `CharacterRandomPreset` 归角色对象级 lease 所有，禁止在角色本体销毁前释放；
Health、血条与 OnDestroy 链仍可能读取 `characterPreset`。模式结束按禁掉落、注销运行时、停用、
销毁角色的顺序执行，不通过 `Health.Hurt` 伪造正常死亡。

动态 Mode E `StockShop` 必须在 inactive 对象上创建，先写已存在的官方 bootstrap merchant ID，
激活触发 Awake 后在同帧 Start 前恢复稳定 `ModeE_*` ID，再覆盖分类库存。身份反射回读失败时
整个商人构建 fail-closed，不得退回默认 `Albert` 或现金商店路径。

## 13. Boss BGM owner 租约契约

Boss 音频调用使用 `AcquireBossBgm(bossKey, owner)` / `ReleaseBossBgm(bossKey, owner)`。
同 key 多 owner 只在最后一个释放后停止；不同 key 按最近仍存活的 owner 抢占并在其释放后恢复。
切场景统一清空租约。幽灵女巫普通局保留标准死亡表现；鸭王征程终章只允许 Campaign 发一次
终章文案、胜利与 stinger，公共死亡清理始终执行且重复回调幂等。


## 14. 原版 COOP 联机边界（2026-10-13，COMPAT / WIRE+）

适配目标是 Mr.sans & InitLoader 的工坊 `3591341282`、原版 `EscapeFromDuckovCoopMod` / `EscapeFromDuckovModApi` 公开扩展 API。可选反射绑定集中在 `Common/Coop/BossRushCoopTransport.cs`；没有该程序集时维持单机路径，不加编译时 DLL 依赖。上游源码核对版本为 `65d13a96f47697eac863178f0c3542779299d618`，实装 API 检查由 `CoopInstalledApi` 夹具记录。其他同名重制联机模组不自动视为此协议的实现。

- 房间身份由原生 NetPeer 与房主分配 ID 绑定。`ModMessageContext.IsServer` 是接收侧身份，不能用来认证发送方。客户端快照只接受当前房主 peer；私有命令通过房间、场景代次、序号和发送者校验。
- 原版 Direct 可能不发 ModNetworkApi 断线事件，成员状态还须以原生 ConnectedPeerList 对账；重连先核对实际旧 peer 已离线。hello 序号冻结槽位变更顺序，welcome 回显该序号并拒绝旧回执；进入另一房间时清空旧成员、roster 序号和场景代次。
- DLL 与 Assets 内容指纹一致后房间才可接收玩法命令。世界波次、AI、机关、共享容器由房主裁决，个人装备、成长、关系和永久奖励只在所属客户端提交。
- 动态加载的 Mod 类型不进入 Unity 构建期类型树，实机 JsonUtility 会静默省略部分嵌套数组 / List。联机边界及其中的 JSON 字符串载荷统一使用 BossRushCoopJson：复用共享 BossRushJsonParser，只映射编译期目标类型字段，不接受远端类型名；官方 CustomData 的 SerializeField 私有字段保留。UInt64 种子用十进制字符串保留全部位，接收兼容非负 Int64 数值；UnityEngine.Object、委托、字典和循环图拒绝进入 DTO。不能用 System.Text.Json 替身的成功证明 Unity 序列化可靠。
- 同步去重不能减少各玩家原有内容：亡魂按玩家、资产身份、raid 与记录快照分别生成；配偶、宠物及召唤保留各自归属。竞技场奖励按冻结参赛名单保留各人的原有份数，不能只留下房主一份，也不能给迟加入的观战者补发旧波奖励。
- 个人请求、预扣付款及结果收据冻结资产身份；只发送本进程内随机身份，不发送本机槽号。切槽后旧请求不能写新档，切回原槽可重试；删除存档后废弃旧身份，新建同槽不得继承旧收据。聚合统计也要在采集时冻结该身份。
- `ModNetworkApi` 的频道缓存只有最新一条消息，不是持久事件队列；`CoopGameplayChannel` 发布完整现态，`CoopPersonalDelivery` 用稳定收据 ID、重发与确认完成个人交付。断线期间收据保留，已经离线的人不阻塞当前连接成员的返程。传输队列随房间生命周期清理；不能据此承诺房主进程终止后恢复所有尚未落盘的收据。
- 客端重连到 welcome 之前的空 RunId 不是新房间，不能清除已收收据和欠交义务。控制租约的授予和释放共用递增 revision；释放墓碑不得被迟到授予覆盖，旧释放也不得抢占较新的租约。
- 世界箱完整快照按 UTF-16 安全边界分片，单片 envelope 必须低于传输字节上限；只在同 generation / revision 的所有片收齐后替换待装配清单。乱序与重复不得应用半个世界；原生箱 key 冲突查找以实际已注册箱数为界，不得用固定低人数容量裁掉同位置内容。
- 原版 ModApi 的 byte[] 长度为 UInt16。完整 envelope 保持既有大小预算，大包在 Runtime 原生发送前分片，每帧连头部须低于原生上限；接收按已认证 peer 隔离，完整长度和 SHA 校验后才进入原会话、身份与消息去重判据。断开、会话清理与超时释放未完成片，不能靠降低内容数量修复截断。
- 原生已批准 Base 返程包含普通 TryPerform/Authorize 与死客 HandleSceneBeginLoad 提前显示 Closure 两条路径。死客只能承接当前房主 peer 的真实 Base Begin 消息，不能以 ready、投票或旧 launched 标志推定批准；两条许可都绑定原资产、身体、源 Core，取消、新旅行、换体、卸载、换档和断线失效，房主先到不撤销慢客有效许可。
- 场景准备事实允许玩法逐帧声明，但同一实际场景代次 / key 只首次立即发送；保留既有 hello 周期重报覆盖丢失、迟加入与重连。清理和新场景实例仍清准备集合，不能把旧就绪继承到同名重载。
- 原生地图投票可跳过官方 WaitForConfirm，普通 BossRush / Mode D 客端本地设施初始化因此在实际场景绑定后，复用地图配置的世界落点补一次本机对齐。已由初始出生路由到达的角色不重复设置；原生 scene token、房间、代次、资产、实际身体与 scene handle 在位置操作后再次核对。不同模式的独立落点仍由各模式 owner 负责，后续快照不能持续拉回玩家。
- roster 携带房主官方 Core 的 sceneId；客端收到新代次与本地实际场景绑定分别推进。房主先到时须等待客端离开原 Core，客端先到时须等待匹配代次；首次同图加入不强制重载。当前 Core 必须存在、已加载且结束初始化，官方 ID 与实际 handle 均匹配；绑定时不消费该包的存活事实，下一完整名单再绑定身体。未绑定 Core 不发送 ready，缺失/卸载中的 Core 不可用缓存恢复远端存活；换房清除待绑定状态。
- 原生 AI 标识是有符号 int，负数有效，只有 `0` 表示未知；统一经 `GetAiId` / `FindAi`，不得使用 `id > 0` 判断登记成功。
- 原版 COOP 的客端预测死亡会追加强制击杀上报。仅对玩法 owner 明确登记的 Mod AI，在本机玩家攻击的 `Health.Hurt` 上下文中保留至少 1 点预测生命；命中反馈与原伤害上报继续执行，真实死亡由房主快照落地。上下文须支持嵌套和异常清理，场景更换立即撤销保护，同一 AI ID 换身后重新绑定。
- Mod 世界实体的出生角色和原房间保留在实体 marker。停止原生网络后门面恢复单机判据，不代表存量客端复制体或旧房主实体取得单机/新房间的世界伤害资格。实体入口用 `HasEntityAuthority` 校验，预测 owner 清理不擦出生归属；新建单机和新房间实体沿原玩法执行。
- 副机的小地图区域查询由 `BossRushCoopAreaLookup` 缓存落空的名字，Harmony 目标是 `AISyncService.NativeAreaPrefabs(string)`。不要改挂 `ResolveCharacterPreset`：它还负责生成敌人和换外观，预设可能稍后才加载。名字带「(Clone)」的是房主运行时克隆的预设（百兽志、鸭生无常、Mod 图守备），副机不会有，本场景内不再重查；换场景照常清空。
- 联机版 1.3.0 起（同步单机 2.8.1）：百兽志的刷怪、巢穴、风痕与地图头目只由有世界权限的一端开局，客机看联机模组同步的复刻；客机钓鱼按官方走，不出冠军之影与赤月夜鱼。望月川没有联机适配，联机时班车拒绝上车。尸潮补弹由房主按逐人回执发给每个活着的队友，各自按自己枪的口径入包。
- COOP 依赖 LiteNetLibLoader 载入的 LiteNetLib。官方按优先级、同级按名字激活，默认顺序会让 COOP 先于 LiteNetLibLoader；联机版入口在载入核心前替已启用的 LiteNetLibLoader 先载 LiteNetLib。仍载不到时传输层只在异常链指名 LiteNetLib 时按单机放行并提示改模组顺序，其余读不到 COOP 状态照旧按在线封锁。
- 联机模块每帧查询房间场景状态。取场景 ID 用 `BossRushCoopSceneIdentity.SceneId`，不要在这条路径上直接读官方 `MultiSceneCore.SceneInfo`，它每次都扫描整张场景表。
- 新可破坏物件使用房主分配的 entity key，通过 `RegisterWorldDestructible` 给双端原生 tag 赋同一非零 uint。不要用 sibling index 或生成顺序推断跨端身份；完成 Awake 后登记，伤害继续走原生可破坏物通道。
- 世界宝箱由房主填唯一库存，客户端只有可交互外壳，库存内容继续走原生 Loot 同步。个人奖励收据不能同时填入第二份共享掉落。
- 原生 SceneLoader 投票返回 CompletedTask 不代表换图完成。必须等实际场景、官方关卡初始化、角色和模块自己的到达屏障；同一场景再次加载也必须换代，旧命令不得作用于新一局。
- 联机个人模态界面只阻断本地输入，不把 Time.timeScale 置零。HUD 每帧沿用官方界面隐藏与暂停双门。
- 随机事件及共享变异由房主决定本场集合与世界副作用，客端只应用本机属性/天气/表现；不能重放世界生成、敌方属性修改或伤害。鸭生无常血月现金作为各成员个人收据，金鸭雨与空投继续走唯一原生世界库存。

L1/L2 验证只证明接线、编译及隔离逻辑；房间实际人数、丢包、重连、动作表现、性能和资源加载仍需 L3 多进程游戏验收。
