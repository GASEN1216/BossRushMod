# NPC 委托与任务蓝图

> 2026-12-10 新增。照原版「每个 NPC 都有几条系列任务、部分任务直接给蓝图」的做法，给常驻 NPC 各接一条官方任务链，并给原本只能掉落的 Mod 装备 / 消耗品补了「拿蓝图自己做」的来路。第一批叮当、羽织、阿稳（17 条、9 张）；同日第二批闸伯、余响、天空岛六位居民与阿稳 -6 / -7（22 条），外加 Boss 低概率掉的蓝图与 3D 打印机设计图（22 张）。代码、守卫与执行回归是事实源，本页帮人定位。

<cite>
**本文引用的文件**
- [NpcQuestCatalog.cs](file://Integration/NpcQuests/NpcQuestCatalog.cs)
- [NpcQuestRuntimeModule.cs](file://Integration/NpcQuests/NpcQuestRuntimeModule.cs)
- [NpcQuestPersistence.cs](file://Integration/NpcQuests/NpcQuestPersistence.cs)
- [NpcBlueprints.cs](file://Integration/NpcQuests/NpcBlueprints.cs)
- [OfficialQuestProjection.cs](file://Utilities/OfficialQuests/OfficialQuestProjection.cs)
- [OfficialQuestComponents.cs](file://Utilities/OfficialQuests/OfficialQuestComponents.cs)
- [OfficialQuestReplies.cs](file://Utilities/OfficialQuests/OfficialQuestReplies.cs)
- [CraftingRecipeRegistry.cs](file://Integration/Bestiary/CraftingRecipeRegistry.cs)
- [GoblinReforgeInteractable.cs](file://Integration/Reforge/GoblinReforgeInteractable.cs)
- [NurseInteractable.cs](file://Integration/NPCs/Nurse/NurseInteractable.cs)
- [CourierInteractables.cs](file://Integration/NPCs/Courier/CourierInteractables.cs)
- [PermanentDuckNpcInteractable.cs](file://Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcInteractable.cs)
- [LastShiftYuXiang.cs](file://LastShiftYard/LastShiftYuXiang.cs)
- [SetBonusBossDropHandler.cs](file://Integration/Bonus/SetBonusBossDropHandler.cs)
- [SkyIslandOfficialQuestGivers.cs](file://SkyIsland/SkyIslandOfficialQuestGivers.cs)
- [NpcQuestCatalogGuard.py](file://tests/NpcQuestCatalogGuard.py)
</cite>

## 内容（只在 `NpcQuestCatalog` 一处）

| 链 | 给予者 | 任务号 | 目标与奖励 |
| --- | --- | --- | --- |
| 叮当「龙火锻炉 -1..7」 | 自定义 `5911` | `590224`–`590230` | 交材料 / 打倒龙裔遗族、焚天龙皇；给七张龙系装备蓝图（500452–500458） |
| 羽织「安神方 -1..5」 | `5912` | `590231`–`590235` | 交医疗物资、幽魂孢子 / 打倒幽灵女巫；最后一条给安神滴剂配方（500460） |
| 阿稳「加急件 -1..5」 | `5913` | `590236`–`590240` | 交快递杂物 / 打倒龙裔遗族、焚天龙皇；最后一条给腾云驾雾 I 蓝图（500459） |
| 闸伯「潮闸旧事 -1..3」 | `5914` | `590241`–`590243` | 剧情进度：读信、四页闸工日志、交怀表；信寄到时 -1 自己挂上 |
| 余响「末班车 -1..2」 | `5915` | `590244`–`590245` | 剧情进度（三条线索 + 交票根）/ 交押运钢印 |
| 晴禾「梯田 -1..3」 | `5904` | `590246`–`590248` | 交岛上材料 / 打倒穗镰；给归航菜便当配方（500471）、青穗斗笠蓝图（500472） |
| 眠苔「药臼 -1..3」 | `5906` | `590249`–`590251` | 交岛上材料 / 打倒蚋笛翁；给星苔药膏配方（500473）、苔纱面罩蓝图（500474） |
| 折翎「守路人 -1..3」 | `5905` | `590252`–`590254` | 和解或败过他之后才发；交材料 / 打倒悬根猎首、镜中客；给藤编甲、镜纹甲蓝图（500475–500476） |
| 苇白「风铃 -1..2」 | 岛上原有 `5901` | `590255`–`590256` | 「点亮两端航标」交了之后；打倒残星匠首（+交残铜片）、听雨人；给星铜护目盔、静听耳罩蓝图（500477–500478） |
| 浮舟「点名册 -1..2」 | 岛上原有 `5902` | `590257`–`590258` | 「钟庭之争」交了之后；打倒截信人、断风游猎 · 伏；给旧邮包、断风行囊蓝图（500479–500480） |
| 无声钟守「木牌 -1..2」 | 岛上原有 `5903` | `590259`–`590260` | 「归航钟」交了之后；打倒瞭台观星手、断风游猎 · 守；给观星镜盔、断风兜帽蓝图（500481–500482） |
| 阿稳「加急件 -6..7」 | `5913` | `590261`–`590262` | 交 3D 打印材料 / 零件；给四张 3D 打印机设计图（500467–500470） |

- 任务号按定义表顺序连续分配（`FirstQuestId + 序号`），加链只能往表尾加，不能插队；`590224`–`590299` 是 owner 2026-12-10 授权的段（AGENTS.md §10）。
- 每条都给经验和金钱（原版任务的两种基础奖励），数值写在定义表里。
- 第一批九张的材料总价值约为成品**运行时**价值的 2.7–2.85 倍、第二批 22 张 2.67–2.81 倍（owner 定的口径是 2.6–3.0 倍），每条配方上方的注释写了逐项价值和倍数；成品价值按 `Item.Value`（含代码里的价值下限，第二批在隔离副本实测）算，官方材料按离线物品表，岛上材料按 `SkyIslandItemRules.ValueOf`。逐条合计在 `docs/design/npc-quests/`。祝融那条（v2.7.4 owner 定的 2/10/10）没动，约 2.29 倍。
- 归航菜便当、星苔药膏在岛上灶台 / 药臼本来就能便宜做（只能在岛上、只数背包）；医疗站这两张是「在基地也能做」的便利，按 Mod 配方口径定价，所以比岛上贵。
- 闸伯、余响的剧情目标只读剧情自己的存档，交信、交日志页、交怀表、交票根仍走原来的入口，没有第二个交付口；以前推进过的剧情直接算进度。

## 接线

- **给予者**：叮当、羽织、阿稳整理交互组时（`EnsureGroupedInteractionOptions` 末尾）调 `NpcQuestRuntimeModule.RegisterGiverHost(链, this, 组)`；闸伯、晴禾、眠苔、折翎经 `PermanentDuckNpcInteractable.EnsureGroupedInteractionOptions` 末尾的 `RegisterPermanentNpc(npcId, …)`（别的永久 NPC 直接返回）；余响的对话点在 `LastShiftYuXiang.AddTalk` 里改成交互组再报到；苇白 / 浮舟 / 无声钟守不另挂，任务的 `GiverId` 用岛上原有的 5901–5903，出现在「航路任务」里，门槛读岛上剧情旗标（`SkyIslandOfficialQuestStory.Resolve`）。模块在关卡就绪、当前场景有官方 `QuestGiverView` 时往组里加一个官方 `QuestGiver`（交互名「任务」，`finishWhenTimeOut = false`，同天空岛 / 考古学家）。
- 玩家可以在遇到 NPC 的地方接、交任务。叮当、羽织在普通出击图，阿稳还跑竞技场与阵营模式，余响在末班编组站，岛上的人在岛上，闸伯在地堡下水道，结婚的那位在婚礼教堂。出击中交付时 `RewardsToInbox` 为真，蓝图寄往官方待领取区，回基地在仓库领，避免为发奖提前保存整趟背包。
- 同一局可以连续交付。每笔分别处理奖励和完成记录，`NpcQuestPersistence.BeginDelivery` 为同槽未落盘的交付只保留一份采集器。回基地时 `OfficialQuestItems.AssetCollector` 读取当时的全部待领取物品。基地交付的采集还包含背包和仓库，后续仅寄存的交付会沿用这份完整采集。交付失败回退到上一份，写盘失败时下次重采，切槽清空。执行回归 `ContentTransactions` 检查连续三次交付只采一次待领取区，混合交付重试还会核对背包和仓库。
- **投影**由 `OnAwake` 登记到共享 `OfficialQuestProjection`。接取、任务日志和交付按钮走官方 UI。核心只过滤自己拥有的任务，卸 Mod 后官方快照里不会留下这些任务。
- 共享核心每 0.25 秒同步一次。`QuestBatch` 在本次调用首次需要时读取官方 `ActiveQuests`，后续定义复用原列表。接取和完成会原地增删，当前轮就能看到变化。下一轮、即时进度通知和准备给予者分别重新取表，避免切图后保留旧管理器。逐条重复取表会反复排序，比较时还可能扫描背包。`JeffQuestFlow` 用现装 DLL 核对这条路径，并统计多条委托共存时的排序次数。
- 官方任务给予者在 `InteractableBase.Start` 后由 `Patches/BaseHub/BaseHubBoatPatch.cs` 登记进 `OfficialQuestGiverLocator`。Mod 迟加载时首次未命中可补查场景内的全部给予者，成功补查后也记住未找到的结果。小明等角色随后出现时由登记补上。切图后清空缓存，原实例销毁或检索异常时保留有上限的重试。
- 官方 `ActiveQuests` 在读取时按目标完成情况排序，保存前也要读取每个目标和奖励。单条投影判据异常时，该目标本帧按未完成处理，暂停交付并保留上次通知状态，下帧可重试。说明和提示有独立回退。首个异常在玩家日志中记录 `[OfficialQuest]`、任务号、目标号与出错字段。排查时先区分列表渲染失败和实际存档缺失。
- **回话**：定义表里的 `AcceptZh/En`、`FinishZh/En` 在接取、交付成功时经 `out message` 交给共享核心，核心转给 `OfficialQuestReplies`。玩家关掉官方任务页后，眼前这位用官方对话框说出来。2026-12-31 以前核心只在失败时用 message，这些话从没出现过，岚潮、考古学家、小明、老吴和杰夫的几条引导也一样。排队、打断、分屏和找人说话的规则在该文件头部，执行回归是 `QuestReplies`，它会把全部真实台词过一遍分屏。天空岛主线四条也这样说：居民在跟前由本人开口，任务由委托板、工台代收时仍弹一条提示（`SkyIslandOfficialQuestTable.Reply`）。鸭王征程的章节另有整段对白，成功时给 null。
- **经验行**：共享核心新增 `OfficialQuestBinding.RewardExp` 与 `OfficialQuestProjectionExpReward`（照官方 `Reward_Exp` 格式串显示），只负责展示；客户端在 `PayReward` 里调 `EXPManager.AddExp`。官方 `SaveFile(false)` 不触发采集，交付时由 `NpcQuestPersistence.CollectSnapshot` 将官方经验和金钱快照与完成记录同批保存。完成面板的展示态同金钱 / 物品行一样先挂起（`HoldRewardsForCompletePanel`）。
- **金钱**：同 `SkyIslandStoryService`：先 `BossRushMoneyTransfer.TryAdd`，再写交付事实，写不进就 `TryDebit` 收回；收不回时按委托号分别记下「这条已付过」，下次交不再给钱。付过钱的那次落盘随本槽快照一起写 `EconomyData`。
- **打倒 Boss**：龙裔遗族、焚天龙皇、幽灵女巫各自的死亡回调在 `CodexKillCollector.OnKnownBossDead` 旁边调 `NpcQuestRuntimeModule.OnBossDead`。龙皇与护卫联动死亡时，委托按该护卫的最后一击认领，召唤失败不会给主角记功。只算主角亲手打倒，Mode H 与基地不算，同一实例只算一次；手上没有对应委托时一次判空加几次整数比较就返回。没复用图鉴的击杀收集：那条受图鉴开关门控，结构也被 `CodexKillTrackingGuard` / `BestiaryLedgerGuard` 锁着。计数从接下那一刻起（`kills` 跟着 `accepted` 清零），与原版「接取后击杀」一致。天空岛十位头目 / 岛主走 `SkyIslandBossForge.Defeated`（岛上剧情同一个事件，只在主角打倒时派发，每只一次；模块用私有布尔幂等订阅，`OnDestroy` 退订），按档案 `Id` 映射（`NpcQuestCatalog.IslandBoss`）。
- **剧情进度**：`NpcQuestFact` 目标（TaskId 2 起）读 `TidegateStory` / `LastShiftStory`；`AutoStart` 只给闸伯 -1：`TidegateStoryData.LetterDelivered` 为真时每秒那一拍直接写「已接」，不在给予者处接。
- **丢图补寄**：在基地每个游戏日查一次，切档后单独计日。交过的委托给的蓝图既没录入、主角身上（含容器）/ 仓库 / 快递缓冲都找不到时，由阿稳经 `CourierService.QuickDeliverItems` 补寄到快递站（横幅提示），口径同闸伯补寄信；背包、仓库或快递缓冲未就绪时，下一次更新再查。宠物背包不算（会多补一张，蓝图不能卖，多一张无害）；送给喜欢蓝图的 NPC 也会第二天补回（受每周两礼上限约束）。
- **Boss 掉蓝图**：`SetBonusBossDropHandler` 同一格 roll：套装件（头 20% / 甲 20%）没中时再有 6% 掉一张还没录入、身上也没带着的蓝图（「???」→ 霜之哀伤 / 霜冠 / 寒冰铠甲，风暴区 → 雷神之角 / 雷霆战甲）；幽灵女巫整格只摇 10% 噬魂挽歌蓝图。pending 存 TypeID，走原有 defer 协议的三个消费口。

## 蓝图与配方

- 物品：工作台蓝图克隆官方「蓝图：AK-47」286，医疗站配方克隆官方医疗配方 396，3D 打印机设计图克隆官方「设计图：电棍」1511（带 3D 打印设计图标签，名字「设计图：X」，配方标签 `Printer`）；零新增 bundle，`NotSellable`，借用祝融蓝图图标；`BossRushDynamicItemRegistry` 有对应 `RegistrationPlan`（`FallbackLoader` 走 `NpcBlueprints.EnsureRuntimeRegistration`），全部登记掉落黑名单。克隆源缺配方组件或配置失败时，由共享注册入口回收未发布的克隆。
- 配方：`NpcBlueprints.Entries()` 由 `CraftingRecipeRegistry.EnsureBuiltIns` 注册进 Mod 配方表（祝融、百兽志之后）。成品和 Mod 材料都注册好了才注入官方配方表；模块每秒补一次没进表的（`InjectPending`），所以 `ResetStaticCaches` 撤掉之后能自己补回来。
- 录入：官方「配方录入」经 `ZhurongFormulaPatches` 改道到本表条目 → `TryRegisterBlueprint`：先写 `recorded` 位，写成了才拔出并销毁原件（同百兽志）。解锁事实只在本槽 `BossRush_NpcQuests_v1`，不写官方配方存档键。

## 存档 `BossRush_NpcQuests_v1`

- `NpcQuestPersistence`：独立槽位 JSON（`BossRushSlotJsonStore` + `BossRushSaveCoordinatorEngine`，形状同考古学家）。
- 字段：`accepted` / `done` / `kills` 三个按链排的数组（现 11 串，旧档 3 串），`recorded` 位掩码（一个 int 的 0–30 位，现用满 31 张；读档上限用 `1L << 张数` 算，int 移 31 位会溢出拒读所有存档；再加蓝图要先给存档加第二个字，`NpcQuestCatalogGuard` 守着）；数组短了按 0 补。越界、接着已交过的、没接却有击杀数、未知版本按坏档处理，建写屏障，不覆盖原文。

## 已知限制

- Boss 掉的蓝图丢了不补（再打再掉）；委托给的才补寄。
- 余响的「末班车 -2」收走押运钢印，交了这枚就开不了铅封侧柜。

## 验收

- 守卫：`NpcQuestCatalogGuard`（蓝图表按号连续、录入位 ≤ 31 且读档上限用 long、任务号在授权段内、奖励只能是本表蓝图、给予者号与名字表长度、AGENTS §10 现用末号）、`OfficialQuestProjectionGuard`（经验行也读 Mod 交付事实）、`TypeIdLedgerGuard`、`ModItemIconGuard`、`LootBlacklistDataRegistryGuard`、`ExtraBossDropDeferGuard`、`GameplayValidationCoverageGuard`（`NPC_QUESTS` 九条人工用例）。
- 实机：`Assets/Data/GameplayCoverage.json` 的 `M_NPC_QUESTS_01`–`09`。
- 2026-12-10 隔离副本（第二批）：22 条投影与游戏内价值比（与离线表一致）；真摆一台 3D 打印机，用它自己的录入标签录设计图（工作台蓝图塞不进）；丢图补寄（已录入 / 身上 / 快递站有都不补，同日不重复）；Boss 掉蓝图各 1 万次抽样（???：各约 2%、风暴区各约 3%、幽灵女巫约 10%，录入或带着的不掉）；上岛在晴禾的「任务」里经官方任务页接、交，亲手打倒真实刷出的穗镰计数，领奖面板「全部领取」不重复发；余响交互组「对话 | 任务」，对话仍拉起官方对白。

### 闸伯的上游来水

望月川启用时在[委托表](file://Integration/NpcQuests/NpcQuestCatalog.cs)末尾追加 590263–590265。水尺在撤离后记入 Visits，开闸和水帘出口读取值班簿对应位。实物谢礼单用 GiftTypeId 发放，不走蓝图补寄。闸伯店铺在交付「冲淤」之后出售泄压水枪和防汛救生衣。

### 外区委托

[MoonwatchContracts](file://Moonwatch/MoonwatchContracts.cs) 追加 590300–590319（590317–590319 是 2026-12-22 补的第二条，尾接在山货郎、灰鼠、老板娘三串）。原十一串在前，外区十二串尾接，分别使用 5920–5931。旧数组缺尾项按零，未启用新串的槽写出时省去尾零。接取和交付走 NPC 投影，目标进度读 [MoonwatchZones](file://Moonwatch/MoonwatchZones.cs)。正式构建的地图门控关闭时跳过注册。外区的 GiftTypeId 不参与蓝图补寄。
