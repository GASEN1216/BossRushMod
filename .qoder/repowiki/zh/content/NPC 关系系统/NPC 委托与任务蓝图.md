# NPC 委托与任务蓝图

> 2026-12-10 新增。照原版「每个 NPC 都有几条系列任务、部分任务直接给蓝图」的做法，给叮当、羽织、阿稳各接一条官方任务链，并给九件原本只能掉落的 Mod 装备 / 消耗品补了「拿蓝图自己做」的来路。代码、守卫与执行回归是事实源，本页帮人定位。

<cite>
**本文引用的文件**
- [NpcQuestCatalog.cs](file://Integration/NpcQuests/NpcQuestCatalog.cs)
- [NpcQuestRuntimeModule.cs](file://Integration/NpcQuests/NpcQuestRuntimeModule.cs)
- [NpcQuestPersistence.cs](file://Integration/NpcQuests/NpcQuestPersistence.cs)
- [NpcBlueprints.cs](file://Integration/NpcQuests/NpcBlueprints.cs)
- [OfficialQuestProjection.cs](file://Utilities/OfficialQuests/OfficialQuestProjection.cs)
- [OfficialQuestComponents.cs](file://Utilities/OfficialQuests/OfficialQuestComponents.cs)
- [CraftingRecipeRegistry.cs](file://Integration/Bestiary/CraftingRecipeRegistry.cs)
- [GoblinReforgeInteractable.cs](file://Integration/Reforge/GoblinReforgeInteractable.cs)
- [NurseInteractable.cs](file://Integration/NPCs/Nurse/NurseInteractable.cs)
- [CourierInteractables.cs](file://Integration/NPCs/Courier/CourierInteractables.cs)
</cite>

## 内容（只在 `NpcQuestCatalog` 一处）

| 链 | 给予者 | 任务号 | 目标与奖励 |
| --- | --- | --- | --- |
| 叮当「龙火锻炉 -1..7」 | 自定义 `5911` | `590224`–`590230` | 交材料 / 打倒龙裔遗族、焚天龙皇；给七张龙系装备蓝图（500452–500458） |
| 羽织「安神方 -1..5」 | `5912` | `590231`–`590235` | 交医疗物资、幽魂孢子 / 打倒幽灵女巫；最后一条给安神滴剂配方（500460） |
| 阿稳「加急件 -1..5」 | `5913` | `590236`–`590240` | 交快递杂物 / 打倒龙裔遗族、焚天龙皇；最后一条给腾云驾雾 I 蓝图（500459） |

- 任务号按定义表顺序连续分配（`FirstQuestId + 序号`），加链只能往表尾加，不能插队；`590224`–`590299` 是 owner 2026-12-10 授权的段（AGENTS.md §10）。
- 每条都给经验和金钱（原版任务的两种基础奖励），数值写在定义表里。
- 九张蓝图 / 配方的材料总价值约为成品**运行时**价值的 2.7–2.85 倍（owner 定的口径是 2.6–3.0 倍），每条配方上方的注释写了逐项价值和倍数；成品价值按 `Item.Value`（含代码里的价值下限）算，官方材料按离线物品表。祝融那条（v2.7.4 owner 定的 2/10/10）没动，约 2.29 倍。

## 接线

- **给予者**：三人整理交互组时（`EnsureGroupedInteractionOptions` 末尾）调 `NpcQuestRuntimeModule.RegisterGiverHost(链, this, 组)`；模块在关卡就绪、当前场景有官方 `QuestGiverView` 时往组里加一个官方 `QuestGiver`（交互名「任务」，`finishWhenTimeOut = false`，同天空岛 / 考古学家）。
- **地点**：三人都不住基地（叮当、羽织在普通出击图，阿稳还跑竞技场与阵营模式，结婚的那位在婚礼教堂），所以不限基地——人在哪儿就在哪儿接、交。出击中交付时 `RewardsToInbox` 为真，蓝图寄往官方待领取区（回基地在仓库领），也不为发奖提前保存整趟背包。本槽的保存引擎只在基地物理落盘，出击中交的那笔采集要挂到回基地；`NpcQuestPersistence.BeginDelivery` 允许在挂着的采集上接着交（两个采集器串起来，同一批回基地采），这一笔没成就退回上一笔挂着的那个。不能照祝融 / 考古学家那样「挂着就拒绝」，否则一趟出击里只能交一条（2026-12-10 隔离副本实机发现，一趟连交三条已复验）。
- **投影**：17 条在 `OnAwake` 登记共享 `OfficialQuestProjection`；接取、任务日志、交付按钮全走官方 UI。官方任务快照由核心过滤，卸 Mod 不留孤儿。
- **经验行**：共享核心新增 `OfficialQuestBinding.RewardExp` 与 `OfficialQuestProjectionExpReward`（照官方 `Reward_Exp` 格式串显示），只负责展示；真正发经验在客户端 `PayReward` 里调 `EXPManager.AddExp`。完成面板的展示态同金钱 / 物品行一样先挂起（`HoldRewardsForCompletePanel`）。
- **金钱**：同 `SkyIslandStoryService`：先 `BossRushMoneyTransfer.TryAdd`，再写交付事实，写不进就 `TryDebit` 收回；收不回时记下「这条已付过」，下次交不再给钱。付过钱的那次落盘随本槽快照一起写 `EconomyData`。
- **打倒 Boss**：龙裔遗族、焚天龙皇、幽灵女巫各自的死亡回调在 `CodexKillCollector.OnKnownBossDead` 旁边调 `NpcQuestRuntimeModule.OnBossDead`。只算主角亲手打倒，Mode H 与基地不算，同一实例只算一次；手上没有对应委托时一次判空加几次整数比较就返回。没复用图鉴的击杀收集：那条受图鉴开关门控，结构也被 `CodexKillTrackingGuard` / `BestiaryLedgerGuard` 锁着。计数从接下那一刻起（`kills` 跟着 `accepted` 清零），与原版「接取后击杀」一致。

## 蓝图与配方

- 物品：八张克隆官方「蓝图：AK-47」286，安神滴剂那张克隆官方医疗配方 396；零新增 bundle，`NotSellable`，借用祝融蓝图图标；`BossRushDynamicItemRegistry` 有对应 `RegistrationPlan`（`FallbackLoader` 走 `NpcBlueprints.EnsureRuntimeRegistration`），全部登记掉落黑名单。
- 配方：`NpcBlueprints.Entries()` 由 `CraftingRecipeRegistry.EnsureBuiltIns` 注册进 Mod 配方表（祝融、百兽志之后）。成品和 Mod 材料都注册好了才注入官方配方表；模块每秒补一次没进表的（`InjectPending`），所以 `ResetStaticCaches` 撤掉之后能自己补回来。
- 录入：官方「配方录入」经 `ZhurongFormulaPatches` 改道到本表条目 → `TryRegisterBlueprint`：先写 `recorded` 位，写成了才拔出并销毁原件（同百兽志）。解锁事实只在本槽 `BossRush_NpcQuests_v1`，不写官方配方存档键。

## 存档 `BossRush_NpcQuests_v1`

- `NpcQuestPersistence`：独立槽位 JSON（`BossRushSlotJsonStore` + `BossRushSaveCoordinatorEngine`，形状同考古学家）。
- 字段：`accepted` / `done` / `kills` 三个按链排的数组，`recorded` 九张的位掩码；数组短了按 0 补。越界、接着已交过的、没接却有击杀数、未知版本按坏档处理，建写屏障，不覆盖原文。

## 已知限制

- 蓝图丢了不补：录入前带进出击图死了、或当礼物送给叮当（他喜欢蓝图），就没了。要补的话可以照祝融的做法，在某位 NPC 货架上「交过、未录入」时补一张。
- 闸伯（潮闸镇）、余响（末班编组站）和天空岛居民没接：他们的剧情已有自己的交付路径，再投影一份会出现两个交付入口，留给第二批。

## 验收

- 守卫：`OfficialQuestProjectionGuard`（经验行也读 Mod 交付事实）、`TypeIdLedgerGuard`、`ModItemIconGuard`、`LootBlacklistDataRegistryGuard`、`GameplayValidationCoverageGuard`（`NPC_QUESTS` 四条人工用例）。
- 实机：`Assets/Data/GameplayCoverage.json` 的 `M_NPC_QUESTS_01`–`04`。
