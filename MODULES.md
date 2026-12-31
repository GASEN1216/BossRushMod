# 模块导航

本表由 `architecture/modules.json` 生成。先按职责找到模块 id，再运行 `python tools/task_context.py --module <id> --task "具体任务"` 获取阅读顺序。旧的根目录路径表原文在 `archive/AGENTS_SUBSYSTEM_MAP_2026-09-24.md`。

<!-- BEGIN GENERATED MODULES -->
| id | 职责 | 入口 | 规则文件 |
| --- | --- | --- | --- |
| `host` | 生命周期、调度与模块装配 | `ModBehaviour.cs` | `AGENTS.md` |
| `config` | 运行时配置与参数 | `Config/Config.cs` | `AGENTS.md` |
| `localization` | 玩家文本注入 | `Localization/LocalizationInjector.cs` | `AGENTS.md` |
| `common` | UI、存档、装备与数据共享能力 | `Common/Lifecycle/BossRushRuntimeModuleHost.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `utilities` | 刷怪、场景门控与跨模块 hooks | `Utilities/ModeRuntimeHooks.cs` | `AGENTS.md`、`Utilities/AGENTS.md` |
| `patches` | 跨模块 Harmony 接点 | `Patches/AI/StaleAITaskCallbackPatch.cs` | `AGENTS.md`、`Patches/AGENTS.md` |
| `arena` | 标准与无间炼狱波次 | `WavesArena/WavesArenaRuntimeModule.cs` | `AGENTS.md` |
| `rewards` | 掉落、奖励与欠账 | `LootAndRewards/InfiniteHellMilestoneDelivery.cs` | `AGENTS.md` |
| `mode-d` | 白手起家 | `ModeD/ModeDRuntimeModule.cs` | `AGENTS.md` |
| `mode-e` | 划地为营 | `ModeE/ModeERuntimeModule.cs` | `AGENTS.md` |
| `mode-f` | 血猎追击 | `ModeF/ModeFRuntimeModule.cs` | `AGENTS.md` |
| `mode-g` | 宿命回响 | `ModeG/ModeGRuntimeModule.cs` | `AGENTS.md` |
| `mode-h` | 百战留痕 | `ModeH/ModeHRuntimeModule.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `zombie` | 末日丧尸 | `ZombieMode/ZombieModeRuntimeModule.cs` | `AGENTS.md`、`ZombieMode/AGENTS.md`、`Common/UI/AGENTS.md` |
| `campaign` | 鸭王征程 | `Campaign/CampaignRuntimeModule.cs` | `AGENTS.md` |
| `pet-nest` | 遗种巢 | `PetNest/PetNestRuntimeModule.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `random-events` | 局内随机事件 | `RandomEvents/RandomEventsRuntimeModule.cs` | `AGENTS.md` |
| `achievement` | 成就 | `Achievement/AchievementEntryUI.cs` | `AGENTS.md` |
| `audio` | 音频与 Boss BGM | `Audio/BossBgmCoordinator.cs` | `AGENTS.md` |
| `boss-filter` | Boss 筛选 | `BossFilter/BossFilter.cs` | `AGENTS.md` |
| `ui-signs` | 路牌与通用界面入口 | `UIAndSigns/BossRushInteractionScan.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `interactables` | 共享交互体 | `Interactables/BossRushBuildingInteractableBase.cs` | `AGENTS.md` |
| `map-selection` | 地图选择 | `MapSelection/BossRushMapSelectionHelper.cs` | `AGENTS.md` |
| `sky-island` | 天空岛正式地图、居民与剧情 | `SkyIsland/SkyIslandRuntimeModule.cs` | `AGENTS.md`、`SkyIsland/AGENTS.md`、`Common/UI/AGENTS.md` |
| `tidegate` | 潮闸镇独立出击地图（潮汐、竹筏入口、撤离、搜刮与刷怪） | `Tidegate/TidegateRuntimeModule.cs` | `AGENTS.md`、`SkyIsland/AGENTS.md` |
| `myriad-rooms` | 万间独立出击地图 | `Myriad/MyriadRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `moonwatch` | 望月川独立出击地图 | `Moonwatch/MoonwatchRuntimeModule.cs` | `AGENTS.md`、`SkyIsland/AGENTS.md` |
| `last-shift-yard` | 末班编组站独立出击地图（仓库区剪票入口、列车调度、撤离、搜刮与刷怪） | `LastShiftYard/LastShiftRuntimeModule.cs` | `AGENTS.md`、`SkyIsland/AGENTS.md` |
| `raid-tiers` | 每图险境档位（7 张官方出击图与 3 张自研出击图共用的 12 档累进律令与分槽记录） | `RaidTiers/RaidTierRuntimeModule.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `mod-map-travel` | 快速出发（官方出发地图末尾的四张 Mod 图：图里钉传送路牌开放、每趟付入场费） | `ModMapTravel/ModMapTravelRuntimeModule.cs` | `AGENTS.md`、`Common/UI/AGENTS.md` |
| `devtools` | F3、调试与场景原型 | `DebugAndTools/F3GameplayValidationRunner.cs` | `AGENTS.md`、`DebugAndTools/AGENTS.md`、`Common/UI/AGENTS.md` |
| `integration-core` | 物品、装备工厂与集成生命周期 | `Integration/BossRushIntegrationRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `npcs` | NPC 与建筑内容 | `Integration/IntegrationHostCompatibility.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `npc-quests` | NPC 委托（叮当 / 羽织 / 阿稳的官方任务链与九张任务蓝图 / 配方） | `Integration/NpcQuests/NpcQuestRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md`、`Utilities/AGENTS.md` |
| `items` | 物品内容注册 | `Integration/Items/AwenDepositTokenConfig.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `affinity` | 好感与商店 | `Integration/Affinity/AffinityRuntimeHooks.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `daily-report` | 日报、悬赏与报箱 | `Integration/DailyReport/DailyReportRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md`、`Common/UI/AGENTS.md` |
| `back-mountain` | 竞技场后山 | `Integration/BackMountain/BackMountainRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `wish-fountain` | 星愿许愿台 | `Integration/WishFountain/WishFountainRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `codex` | 鸭皇图鉴 | `Integration/Codex/CodexRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `reforge` | 重铸 | `Integration/Reforge/ColdQuenchFluidConfig.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `affix-forge` | 词缀锻造 | `Integration/AffixForge/AffixBuffFactory.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `dragon-king` | 龙王 Boss 与武器 | `Integration/DragonKing/DragonKingBoss.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `dragon-descendant` | 龙裔 Boss | `Integration/DragonDescendant/DragonDescendantBoss.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `boss-signature` | 龙裔遗族 / 幽灵女巫 / 焚天龙皇的招牌打法与特效 | `Integration/BossSignature/BossSignatureRules.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `phantom-witch` | 幽灵女巫 Boss | `Integration/PhantomWitch/PhantomWitchBoss.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `eclipse-bloom` | 蚀日花冠与残日盾片 | `Integration/EclipseBloom/EclipseBloomRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `sandstorm-champion` | 第六章沙暴冠军 | `Integration/SandstormChampion/SandstormChampionBoss.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `new-weapons` | 新武器 | `Integration/IntegrationHostCompatibility.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `set-bonus` | 套装效果 | `Integration/Bonus/DragonSetBonus.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `frostmourne` | 霜之哀伤 | `Integration/Frostmourne/FrostmourneBootstrap.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `flight-totem` | 飞行图腾 | `Integration/FlightTotem/FlightTotemBootstrap.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `death-wraith` | 死亡亡魂 | `Integration/DeathWraith/DeathWraithSystem.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `reverse-scale` | 逆鳞 | `Integration/ReverseScale/ReverseScaleBootstrap.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `wedding` | 婚姻 | `Integration/Wedding/WeddingRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `sky-items` | 天空岛物品 | `Integration/SkyIsland/SkyIslandBossGearConfig.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `storm-story` | 岚潮风录与终局任务 | `Integration/StormStory/StormStoryRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `field-adventures` | 野外趣事：贪吃宝箱、怪件快递与危险试用品 | `Integration/FieldAdventures/ExplorationRuntimeRegistration.cs` | `AGENTS.md`、`Integration/AGENTS.md`、`Common/UI/AGENTS.md` |
| `collectibles` | 收集品与收藏册（开箱额外一格、系列集齐、杰夫引导 590217） | `Integration/Collectibles/CollectiblesRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md`、`Common/UI/AGENTS.md` |
| `birthday` | 12 月生日活动（每年礼包、随机传送药剂、年礼收集品、活动周的许愿台 / NPC 见闻 / 伙伴蛋糕） | `Integration/Birthday/BirthdayRuntimeModule.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
| `bestiary` | 鸭科夫百兽志（官方出击图的群系敌怪：玩家周围环带刷怪、家族克隆 preset、图鉴与岚潮外溢） | `Bestiary/BestiaryRuntimeModule.cs` | `AGENTS.md`、`Utilities/AGENTS.md`、`Patches/AGENTS.md`、`Integration/AGENTS.md` |
| `mutators` | 变异词条 | `Integration/Mutators/MutatorDefinitions.cs` | `AGENTS.md`、`Integration/AGENTS.md` |
<!-- END GENERATED MODULES -->
