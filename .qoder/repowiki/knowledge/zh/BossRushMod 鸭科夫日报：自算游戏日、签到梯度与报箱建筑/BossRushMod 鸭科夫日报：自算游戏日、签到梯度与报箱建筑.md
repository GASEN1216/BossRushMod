---
kind: gameplay_system
name: BossRushMod 鸭科夫日报：自算游戏日、签到梯度与报箱建筑
category: gameplay_system
scope:
    - Integration/DailyReport/**
source_files:
    - Integration/DailyReport/DailyReportTuning.cs
    - Integration/DailyReport/DailyReportModels.cs
    - Integration/DailyReport/DailyReportCodec.cs
    - Integration/DailyReport/DailyReportPersistence.cs
    - Integration/DailyReport/DailyReportSaveCoordinator.cs
    - Integration/DailyReport/DailyReportService.cs
    - Integration/DailyReport/DailyReportBounty.cs
    - Integration/DailyReport/DailyReportContent.cs
    - Integration/DailyReport/DailyReportRewards.cs
    - Integration/DailyReport/DailyReportStatsCollector.cs
    - Integration/DailyReport/DailyReportRuntimeModule.cs
    - Integration/DailyReport/DailyReportInteractable.cs
    - Integration/DailyReport/DailyReportUI.cs
    - Integration/DailyReport/DailyReportRuntimeModule_UI.cs
    - Integration/DailyReport/DailyReportMailboxBuilder.cs
    - Integration/DailyReport/DailyReportMailboxRuntime.cs
    - Config/ConfigDailyReport.cs
    - Localization/DailyReportLocalization.cs
    - tests/DailyReportPersistenceGuard.py
---

## 1. 系统概述

玩家在基地花 500 金建一个**报箱**建筑，此后每过一个游戏日（≈24 现实分钟）收到一期《鸭科夫日报》：昨日战绩被写成报纸新闻，附每日悬赏结果、签到墙、明日天气预报与趣味杂谈。

设计文档：`docs/design/P2-日报系统.md`。

`dailyReportEnabled` 字段与旧键只为兼容保留；日报现属恒开默认内容，不再注册总开关。
dormant 退订与清理路径仍保留供卸载和故障回落。

## 2. 关键文件与职责

| 路径 | 作用 |
|---|---|
| `DailyReportTuning.cs` | 数值常量单点（一天秒数、签到梯度、建筑参数、存档 key、本地化前缀） |
| `DailyReportModels.cs` | 运行时 DTO（`DailyReportData` / `DailyReportStats`），刻意保持**扁平** |
| `DailyReportCodec.cs` | 扁平 JSON 编解码：写侧 `Utilities/SimpleJsonHelper.cs` 追加（字节格式冻结），读侧 2026-09-06 起走共享节点解析器 `Common/Data/BossRushJsonValue.cs` |
| `DailyReportPersistence.cs` | 单 key 存档门面：只保留 key / schema / 编解码绑定、采集前置（同步余数 + 采现金）与下游复位；整存 `Save<string>`、写屏障、回读核对、fail-closed 在共享的 `Common/Lifecycle/BossRushSlotJsonStore.cs` |
| `DailyReportSaveCoordinator.cs` | **唯一**物理落盘入口：门面持有 `Common/Lifecycle/BossRushSaveCoordinatorEngine.cs` 实例（每批至多一次 SaveFile；`IsSaving` 时 deferred 重试）并携带现金快照义务 |
| `DailyReportService.cs` | 核心状态机：自算计时、跨天结算、断签、签到、悬赏、统计写入 |
| `DailyReportBounty.cs` | 悬赏目录与判定（当日悬赏是纯函数，不占存档） |
| `DailyReportContent.cs` | 版面组装：头条选题、战绩栏、天气预报、运势与杂谈 |
| `DailyReportRewards.cs` | 发奖：按品质全表随机 + 黑名单过滤 → 官方快递缓冲 |
| `DailyReportStatsCollector.cs` | 战绩采集（Health / EconomyManager / RaidUtilities） |
| `DailyReportRuntimeModule.cs` | 宿主回调唯一落点，单实例由 ModBehaviour 持有 |
| `DailyReportMailboxBuilder.cs` / `_MailboxRuntime.cs` | 报箱建筑注入（资源、prefab、数据、事件、场景恢复） |
| `DailyReportUI.cs` / `_UIBridge.cs` | 报纸面板（官方 `Duckov.UI.View` + FadeGroup） |
| `DailyReportInteractable.cs` | 报箱交互组件：只声明交互名 key / 交互组标签 / 可交互条件 / 打开面板，骨架在共享的 `Interactables/BossRushBuildingInteractableBase.cs` |

## 3. 架构与设计约定

### 3.1 「一天」是自算的，不跟随官方 GameClock.Day

**这是本系统最容易被改错的地方，改动前必读。**

`DailyReportRuntimeModule.OnUpdate` 里累计 `deltaTime × clockTimeScale`，与官方 `GameClock.Update` 的 `StepTime(Time.deltaTime * clockTimeScale)` 逐帧同源（`鸭科夫源码/TeamSoda.Duckov.Core/GameClock.cs:191`）。

**绝不订阅 `GameClock.OnGameClockStep`，也不读 `GameClock.Day`**，理由有三条：

1. 官方睡觉（`SleepView`）与 Continue 跳早 7 点（`LevelManager.OnNewBoot`）走的是 `StepTimeTil`，不经 `Update` → 自动被排除，不需要任何"跳变阈值"启发式。
2. 读档时 `GameClock.Load()` 会额外 fire 一次 `OnGameClockStep`；没订阅所以零影响。
3. 暂停时 `Time.timeScale = 0` → `deltaTime = 0`，与官方钟同步停表。

一天 = **86300 游戏秒**（镜像官方 `GameClock.SecondsPerDay`，**不是 86400**）。

宿主 `Update` 由 `SceneRuntimeGate` 门控，只排除主菜单、失败加载屏、撤离屏与加载中；**基地不在排除列表**，所以基地挂机照常计时（产品决策：挂机也算）。

由 `tests/DailyReportPersistenceGuard.py` 守卫这几条。

### 3.2 跨天结算时序

`while (carry >= 86300)` 循环（单帧增量至多约 120 游戏秒，实际不可能一帧跨多天，循环仅兜底）：

1. 悬赏结算（**必须在 `Today` 被重置之前**，进度源就是今日统计）
2. 漏签处理：刚结束那天没签 → 签过至少一次的存档由 `AutoSignMissedDay` 代签（2026-11-29 起，见文末同日一节）；从没签过的才走旧的 `Streak` / `PeriodSignedCount` / `PeriodClaimedMask` 清零，**`PeriodIndex` 保留**
3. `Today` 快照转存为 `Yesterday`，`Today` 清零
4. `DayIndex++`
5. `Store` 接受候选后立即消费这一天的计时，再请求协调器物理保存；Store 拒绝则保留计时并退避
6. 出刊提示：在基地立即横幅，否则挂起到回基地再发

2026-09-25 修复 `CR-2026-09-25-001`：SaveFile 失败只重试同一份待写状态，不能保留已消费的跨天计时再次推进 DayIndex。隔离回归 `SaveFailureRecovery` 覆盖 Store 拒绝、物理异常后 IsSaving 保持 true、恢复与领取失败反馈。

### 3.3 存档

- key `BossRush_DailyReport_v1`（槽级），`Save<string>` 整存扁平 JSON，顶层带 `schemaVersion`。
- **缓存带槽位烙印**：`LoadOrInit` 命中缓存也要比对 `SavesSystem.CurrentSlot`，不一致就自失效重载并回调 `NotifySlotChanged` 复位运行时计时。原因是 `ShutdownSubscription`（关掉开关）会退订 `OnSetFile`，此后在主菜单换档没有任何回调能重置缓存，只靠事件就会把上一个槽的日报写进新档。校验必须在**读取侧**，这样订阅在不在都安全。
- 不用 typed `Save<T>`：ES3 会把 assembly-qualified 类型名写进存档，mod 程序集改名就会让老档读不回来。
- 未知/更高 `schemaVersion`、payload 不可读 → 写屏障，只读不写，**绝不覆盖该 key**。
- 当天余数借官方 `OnCollectSaveData` 顺带写（零额外 IO），跨天才主动入队。
- DTO 保持扁平是刻意的：里程碑领取用**位掩码** `PeriodClaimedMask` 而不是 token 列表，因此只需 `SimpleJsonHelper`，不必引入第三套 JSON 解析器（ModeH 有 `BossRushJsonValue`、遗种巢有 `PetNestJson`，都与各自模块语义绑定）。

### 3.4 签到梯度

每期 30 天一页。第 1 期第 7/15/24/30 格发品质 5/6/7/8 各一件；第 2 期起第 7/14/21/28 格固定发品质 8。UI 显示累计天号（第 2 期第 1 格显示 31）。

本期签满 30 后**不立刻翻期**，而是在下一次签到时先翻期再签，这样"第 30 格已签"能在 UI 上停留一整天。

发奖顺序是**先发后标记**：`TryGrantMilestone` 成功才 `MarkMilestoneClaimed` 置掩码，宁可极端情况下重发也不吞奖励。发放失败时保留未领状态，下次打开面板由 `TryRedeliverPendingMilestones` 补发。

抽奖序列的「天」这一维必须是**签到当日**而不是补发当日，否则跨天补发会抽到另一件，破坏「同一 `(seed, 签到当日, slot)` 得到同一件」的确定性承诺。签到当日**不占存档**，由 `ResolveMilestoneSignDayIndex` 从既有字段推导：漏签要么代签（2026-11-29 起）、要么把 `PeriodSignedCount` 清零，因此 `1..PeriodSignedCount` 必然是连续签下来的，第 `slot` 格 = `LastSignedDayIndex - (PeriodSignedCount - slot)`。

### 3.5 悬赏

**当日悬赏不占存档**：它是 `(bountySeed, dayIndex)` 的纯函数（`ModeHSeedStream` 派生），任何时候重算都得到同一条，因此重启/读档不会换题。存档里那组 `Bounty*` 字段记的是**已结算的昨日悬赏**，即当期日报要公布的那条。

进度不单独计数，直接把 `DailyReportStats` 当进度源——少一套计数器就少一处双重计数和漏退订的风险。

### 3.6 报箱建筑

完整照抄 `PetNest/PetNestBuilder.cs` 两件套形态。要点：

- 建筑 ID `bossrush_daily_mailbox` 会进官方 `BuildingData` 存档，**发布后永不可改名**。
- prefab 创建时先 `SetActive(false)`，等反射把 `graphicsContainer` / `functionContainer` 填好再激活（官方 `Building.Awake` 会解引用它们）。
- `BuildingInfo` 的 `requireBuildings` / `alternativeFor` / `requireQuests` **必须给空数组不能留 null**，官方 `RequirementsSatisfied` 会直接遍历。
- 注入后必须把 `readonlyInfos` 置 null，让官方重建只读视图。
- 老存档三保险：`TryInitializeDailyReportMailboxEarly`（抢在 `BuildingArea.Start` 前）→ deferred bootstrap 兜底 → 有存量时 repaint。
- 缺专属 bundle 时先借用已加载的许愿台模型，否则走 primitive 报箱模型（石砌基座 + 箱体 + 半圆柱顶 + 小红旗 + 报纸卷）；`CreatePrimitive` 自带的 Collider 必须删掉。

### 3.7 UI

继承官方 `Duckov.UI.View` + `FadeGroup` 运行时装配，挂在 `GameplayUIManager` 下——官方 View 栈自带 ESC 与焦点互斥，不必手动判 `View.ActiveView`。

纸张的浅色配色是**局部的**，不是第二套设计 token：`BossRushUI.ApplyPanelSkin` 只给形状不给色，颜色由调用方传入。层级常量与遮罩色仍走共享库（`BossRushUILayers.Panel` / `BossRushUIColors.Backdrop`），由 `tests/BossRushUISharedLibraryGuard.py` 守卫。

正文**不进本地化表**：日报是每天变的动态长文，塞进全局字符串表既污染表也无法按天变，一律走 `L10n.T(cn, en)` 内联。只有官方会主动查表的 key（`Building_*`、交互名）才进 `Localization/DailyReportLocalization.cs`。

## 4. 性能

| 每帧路径 | 成本 |
|---|---|
| `RuntimeModule.OnUpdate` | 两个早退判断 + 一次乘加 + 一次比较，零分配零反射 |
| `Health.OnDead` / `OnHurt` handler | 开关早退 → 主角判定 → 整数/浮点自增；**禁字符串拼接、LINQ、装箱** |
| 落盘 | 仅跨天入队与官方 collect 搭车；每批至多一次 `SaveFile`；绝无每帧 IO |
| 奖品候选表 | 按品质缓存，`ItemAssetsCollection.Search` 是全表扫描，只跑一次；**空结果不入缓存**（官方 Search 自带降品质兜底，空数组必然是故障残影，缓存它会把一次瞬时失败放大成整会话 `no_candidate`） |
| 槽位烙印比对 | 缓存命中路径上多一次 int 比较，无 IO 无分配（官方 `CurrentSlot` 只是静态可空 int 读取） |

## 5. 契约面（发布后冻结）

- 存档 key `BossRush_DailyReport_v1`
- 配置 key `BossRush_DailyReportEnabled`
- 建筑 ID `bossrush_daily_mailbox`
- 本地化前缀 `BossRush_DailyReport_` 与 `Building_bossrush_daily_mailbox`

零新增 TypeID（奖品全部使用官方物品随机抽取）。

## 6. 调试

F3 调试菜单提供三个按钮：**快进一天**（一个游戏日是 24 现实分钟，冒烟不可能真等）、**打开报纸**、**输出状态**。

「输出状态」里的「悬赏题目」打的是 `GetActiveBounty()?.Id`（**今日**在售题），与旁边的「悬赏进度」同源；存档里的 `data.BountyKindId` 是 `SettleBounty` 写入的**昨日**已结算题，新档首个 rollover 前恒空，不能拿来当在售题显示。

「输出状态」除签到/悬赏/统计外，另打印当前场景名与官方 `LevelConfig.IsRaidMap`：出击与撤离两个计数完全由官方 `RaidUtilities` 的 raid 事件驱动，非 raid map 不会触发，而「成功撤离 N 次」「出击且零阵亡」两类悬赏依赖它们。用于实机确认竞技场地图是否会让这两类悬赏变成废题。

## 7. 2026-08-29 收口更新

**开关热切**：`OnUpdate` 在未 bootstrap 时先尝试 `EnsureBootstrapped()` 再早返，玩家在场景内关掉再打开开关能当帧复活；此前唯一唤醒路径是 `OnSceneLoaded`，不切场景就会让计时器一直冻结、订阅不恢复。开关关闭路径 `ShutdownIfEnabledTurnedOff` 补上统计采集器退订，与 `OnDestroy` 对齐，dormant 期间不再留下经济/raid 订阅空转。PetNest 的同形写法同步修改，两系统保持同构。

**落盘时机**：物理 `SaveFile` 只在基地场景执行。官方 `SaveFile` 会做备份文件拷贝 + 整档同步写盘，而跨天由计时器驱动（每约 24 现实分钟一次），完全可能落在交火帧上。非基地时 `FlushBatch` 保留 pending 并返回 `flush_deferred_not_base`，回基地由 `Tick` 补写；**非基地的 Tick 不消耗 deferred 重试预算**，否则长时间战斗会把 pending 丢成 `budget_exhausted`。宿主销毁与开关关停走 `bypassSceneGate` 绕过该闸（最后机会，宁可写一次也不丢当日进度）。

**建筑 dormant 闸**：开关关闭且老档从未建过报箱时不再注入建造数据，避免玩家花 500 金买到一座交互恒 false、连提示都不出的死建筑；老档已建过是例外，必须照常注册 prefab 否则官方 `BuildingArea` 会报缺 prefab。形态与 `PetNestBuilder` 一致。

**发放语义**：`CourierService.QuickDeliverItems` 新增带 `out fallbackDeliveredCount` 的重载（返回值语义不变，既有调用方零改动）。快递站入库失败但回退 `SendToPlayer` 成功时，物品已在玩家手上，日报侧视为已送达并标记领取——此前会对这件已到手的奖品调 `DestroyTree` 并标记未领，下次开面板重抽补发。只有两路都失败才销毁。

**其余口径修正**：报纸选稿改走 `EnsureBountySeed`（新档首开不再用 0 号种子，同日重开不换稿）；签到墙里程碑「已领」配色以实际领取掩码为准；写屏障下不发悬赏现金（钱进官方存档而已领标记落不了盘，会跨会话重复领）；悬赏奖金通过发放侧 `SetMoneyDeltaSuppressed` 屏蔽，不再计入被报道那天的「进账」（结算顺序本身不动——进度判定必须用今日统计）；战绩栏新增输出/承伤行（承伤不含无来源者的环境伤害）。

## 8. 2026-08-29 二次收口（P1 + P2 + P3）

**跨存档槽渗漏（P1，CR-2026-08-29-017）**：`DailyReportPersistence` 的缓存加上槽位烙印 `_cacheSlot`。`LoadOrInit` 命中缓存时比对 `SavesSystem.CurrentSlot`，不一致就丢弃缓存与 pending、从新槽重读，并回调 `DailyReportSaveCoordinator.NotifySlotChanged()` + `DailyReportService.NotifySlotChanged()` 复位 `_initialized` / `_carrySeconds`（否则"数据换了、计时没换"）。补充一道 `DiscardCacheOnResubscribe`：重新订阅那一刻丢弃 dormant 期间的缓存——官方 `DeleteCurrentSave` 删的是当前槽、**不改 `CurrentSlot`**，同槽删档重开靠槽号比不出来，重新挂上监听是唯一确定的重新对齐点。`SyncCarrySecondsToPersistence` 取到数据后重新确认 `_initialized`，避免复位后把 0 写进新槽的当日余数。

**悬赏现金失败被吞（P2，CR-2026-08-29-021 ①）**：官方 `EconomyManager.Add` 在 `Instance == null` 时**返回 false 且不抛异常**（场景级 MonoBehaviour，无 `DontDestroyOnLoad`）。`TryGrantBountyCash` 原先丢弃返回值一律返回 true → `SettleBounty` 置 `BountyRewardClaimed` 落盘 → 补发被 claimed 闸死，现金永久丢失而报纸仍公示「奖金已寄出」。现在检查返回值，失败返回 `economy_unavailable` 走既有补发路径，与里程碑物品路径的投递结果检查对齐。

**其余 P3**：候选池空结果不再入缓存；里程碑发奖序列改用签到当日（见 3.4）；F3「悬赏题目」改打今日在售题（见 6）。

**新一期提示已持久化（SCHEMA+）**：新增可选字段 `pendingIssueBanner`。跨天时与内存标志同步置 true，
提示真正发出后同步清 false；旧档缺字段由解码器按 false 处理。战斗中跨天后直接退游，下一次回基地
仍会收到“新一期已送达”。`DailyReportUI.OnDestroy` 同时补回 `base.OnDestroy()`，确保 Fade/View 清理完整。

`tests/DailyReportPersistenceGuard.py` 相应新增四条断言（槽位烙印、`EconomyManager.Add` 返回值、里程碑签到当日序列、空候选池不缓存）。

## 9. 2026-08-31 候选提交与奖励债务

签到、跨日、里程碑、种子、未读提示和补发路径统一改为“克隆候选 → `Store` → 成功后交换”。
Store 拒绝时权威内存不变，调用方得到明确失败，UI 不得显示成功。Store 接受与物理落盘是两件事：跨日计时只随前者消费一次，硬写失败留给协调器重试；面向玩家的领取入口仍报告物理失败。跨日悬赏先把待发债务随 rollover 提交，再发现金并以第二次候选提交标记领取。

Dev F3 在专用测试档真实执行签到、跨日、物理保存、清缓存回读，并注入 Store 失败验证
`PersistBlocked + 序列化状态不变`。

## 2026-09-04 深度复审修复

`COMPAT`。日报跨日结算先检测上一笔已完成但未付款的悬赏；存在欠款时保留 BountyDayIndex、种类、目标、进度与领取状态这一整组债务事实，不查询或替换为今日悬赏。补发仍按债务发生日和既有 seed 决定原金额，成功后才清偿。

章节来源：`Integration/DailyReport/DailyReportService.cs` 的 StageBountySettlement、TryRedeliverPendingBountyReward。


## 2026-09-05 现金领取与余额同批保存

`COMPAT`。官方 `EconomyManager.Add` 只改变实时余额；`SaveFile(false)` 只把已采集键写盘。因此补发前先由 `DailyReportSaveCoordinator.TryPrepareCashReward` 确认当前槽、经济管理器和存档就绪，并登记余额采集义务。协调器与官方 `OnCollectSaveData` 回调均先生成并保存官方 `EconomyData`，再刷新领取标记。

余额采集义务独立于 typed pending；采集失败、物理写失败或同帧节流都保留它，重试重新采集当时余额，不重发已接受候选的奖金。仅成功写盘或切槽/卸载后清除。沿用原保存键、字段、金额和 Store 拒绝后的至少一次补偿策略。

回归：`tests/ContentCashSnapshotGuard.py`、`tests/fixtures/ContentTransactions/run.py`。夹具覆盖正常一次领取、缺经济实例、余额采集失败、typed pending 清空后的物理失败、节流、官方采集与切槽复位；不替代 Unity/ES3 实机验证。

## 2026-09-06 里程碑欠奖独立保存

`SCHEMA+ / COMPAT`。`BossRush_DailyReport_v1`、schemaVersion=1 和旧字段均保留。新增可选扁平字段 `pendingMilestoneCount` 与 `m{n}_periodIndex`、`m{n}_slot`、`m{n}_signDayIndex`、`m{n}_quality`、`m{n}_seed`，将已挣得但尚未发出的奖励独立记账。签到入队、断签清零、满期翻页之前，Service 先根据当前未领掩码补齐债务，并冻结原期号、格位、签到日、品质与抽样种子；旧 v1 档无扩展字段时按现存进度补建，已被旧版本清除的历史信息不作猜测性补偿。

断签仍清零本期进度且保留期号，满 30 格仍在下一次签到翻期。补发遍历独立债务，所以旧期或上轮连续签到的奖励仍可送达；成功后只删除匹配身份的债务，只有期号、格位、签到日均匹配当前签到墙才置当前掩码。解析到损坏的已声明债务时整份 payload 拒收，走写屏障，不丢弃债务或重新抽奖。

发实物前先确保欠奖候选已被 Store 接受，再复查 IsStoreFaulted/HasWriteBarrier。签到入队时新发生的故障同样阻断首次发奖。先发后标记的至少一次恢复语义保留：发物之后才出现故障时保留欠奖，恢复后允许补偿；已知故障期间反复打开面板不再继续发物。

回归：`tests/ContentThirdReviewFixesGuard.py` 与 `tests/fixtures/ContentThirdReviewFixes/run.py`。执行夹具链接真实 Service、Codec 和共享 JSON 工具，涵盖字面旧档、跨期/断签/同格不同签到日、重载、故障与拒写；实物配送与 ES3 仍需实机复测。

## 2026-09-06 建筑注入器归属收口（D-1）

`SAFE / COMPAT`。报箱、征程公告板、后山展示柜、遗种巢的建筑实现分别归 `DailyReportMailboxBuilder`、`CampaignBoardBuilder`、`ShowcaseBuildingBuilder`、`PetNestBuilder` 四个模块类型，各自持有创建它的 `ModBehaviour _owner`。原有 init、early、restore、notes、slot-change、cleanup 入口保留在 `Integration/IntegrationHostCompatibility.cs` 薄转发；同一宿主内复用模块实例，既有场景装配顺序、事件退订、恢复协程和清理义务不变。

官方建筑反射绑定共用 `Common/Buildings/BuildingInjectionHelper.cs`，包括查询失败结果的一次解析缓存。模型包围盒、shader 与碰撞体工具共用 `Common/Buildings/BuildingModelHelper.cs`；报箱经 owner 的只读模型属性借许愿台现有缓存，加载/卸载仍归许愿台。基地重绘保留唯一 ModBehaviour 协程，由模块显式请求。没有更改建筑 ID、prefab 名、造价、建造条件或官方存档格式。

验证：`tests/ContentBuildingOwnershipGuard.py` 与 `tests/fixtures/ContentBuildingOwnership/run.py`。实际共享反射工具和宿主桥的执行回归覆盖反射契约、容器赋值、调用顺序与 owner 隔离；不替代 Unity 旧档建筑恢复和建造交互 smoke。实现总述见 `.qoder/repowiki/zh/content/架构设计/内容建筑模块归属.md`。

## 2026-09-18 日报内容与可玩性复核（COMPAT / SCHEMA+）

当前语义以本节为准，早期修复记录中“保留旧悬赏、跳过新结算”的权宜方案已替换。

- 五类悬赏与既有目标/奖金不变；不另加任务系统。零死亡必须成功撤离且截至出刊零死亡，只出门不够；进账仍为毛收入。任务自动计数，报纸显示奖金、进度、结算时间和失败条件。
- `bountyCashReward` 冻结本期奖金，`pendingBountyCash` 合并更早未付款；两者是旧 schemaVersion=1 下的可选字段。旧欠款不再吞掉后续每天的新奖励，补发仍走共享现金快照协调器，按成功提交后的状态显示到账。旧档无字段可读；负数或错误类型走写屏障。极端发后提交失败仍保留既有至少一次补偿语义。
- 首领属于总击杀，不再写成总击杀之外的“随行者”。击杀和输出排除友方/场景物件，承伤包含环境伤害，纯伤害日也视为有活动。Mode H 排除规则不变。
- 首次选稿统一冻结权威缓存中的种子；不能冻结时不展示虚构的零种子悬赏。官方时钟缺席或倍率为零时停表；切槽/重置清除结算退避。同槽同日横幅即使消费标记拒写也只提示一次。
- 奖品改用官方精确品质查询（Search 会降级），候选排序保证相同候选集合下重开不换奖；实例化前检查 prefab，失败清理游离实例，保留欠账。仍沿用全表品质池、黑名单和官方快递回退。
- 报纸复用官方 ScrollRect prefab 与共享滚动配置，正文/签到墙滚动、关闭固定下沿。刊头、栏目标题、图例和按钮均在刷新时取语言，只有打开且数值变化时更新；格子/按钮字色用共享对比度选择。下次奖励品质和欠发数量明确展示，卸载清理 View/Canvas。
- 天气注明“明日此时（世界时间）”，固定天气单列；运势注明无加成。杂谈围绕补给、存储、快递和模式计数，移除没有对应玩法的地下室敲门与枪械卡壳暗示。

证据与边界：真实 Service/Bounty/Content/StatsCollector/Codec 的隔离回归在 `tests/fixtures/ContentThirdReviewFixes/DailyReport/`；现金事务沿用 `ContentTransactions`，UI 颜色与接线由 `DailyReportPresentationGuard` 复算。字体、滚动、实际刷怪归属和帧耗仍需 L3，详见 `docs/reports/reviews/2026-09-19-鸭科夫日报生产复核.md`。

## 2026-09-19 复核补充

奖品候选改为直接调用 `BossRushQualityItemPool`，日报私有扫描/缓存已移除。报箱注册分别确认元数据与活着的 prefab，失败不置完成标记。阅读面板使用共享文本测量动态排版并按容器缩放，签到子控件固定上沿以容纳长说明，悬赏明确展示失败与待结算状态，刊头显示剩余游玩时间。五类悬赏、签到梯度、日长、已发布 key 和原发奖恢复协议保持不变。详细行为与证据见 `.qoder/repowiki/zh/content/高级功能/日报悬赏欠款.md` 的同日章节。

## 2026-09-22 人工实测复核修复

`COMPAT / OPERATIONAL`。当前报纸使用 `DailyReportLayoutTable` 固定版面，长正文在各自卡片内滚动。`CreateText` 将正文横向锚点伸展到视口后清零 `sizeDelta`，使宽度等于视口；纵向仍由 `ContentSizeFitter.PreferredSize` 按完整文本撑开，横向不启用尺寸拟合。这样英文换行也按可见宽度计算，不再保留旧固定宽度造成双倍宽度裁字。

正式背景经 `ModSprites`（按路径取图的统一入口）由 `ProductionIconCache` 优先借用 `production_icons` 中的 `assets/ui/dailyreport/daily_report_bg.png` Sprite，散图只是回退。底图修改须同步作者工程的 `Assets/ProductionIcons/` 输入、重新导入并重打正式包，不能只更新散图。底图仅保留固定装饰，签到格、按钮和图例色块由运行时绘制。共享判据 `tools/daily_report_art_contract.py` 按版面表检查这些区域，`DailyReportArtPropertyTest` 和正式包验证器都读取实际 Sprite 像素；缺资源或仅检查源码不能算发布资源通过。2026-09-24 起还要求正式 Sprite 与当前原图同源（`measure_source_drift`：按打包口径缩放后整图比对），改版面后只重出原图、没重打包会直接报 stale。

### 2026-09-23 人工复查（COMPAT / OPERATIONAL）

日报底部不再放关闭按钮，ESC 完整交给官方 View 的取消流程。腾出的高度用于悬赏全文：悬赏区由 56 px 加高至 116 px，换行直接显示全部内容，不创建 ScrollRect；其他卡片长正文仍可滚动。状态四行各 85 px，图标与吉祥物均从独立 Sprite 绘制，正式底图不得残留旧图标。14 张日报图标的缺失散图按作者工程原件恢复，重打的 `production_icons` 同时包含新版底图与独立图标，实际 Sprite 像素判据覆盖 45 个留白区域。

淡出曲线使用 0 到 1 的插值进度：官方 CanvasGroupFade 已经把目标 alpha 设为 0，反向曲线会导致关闭时先消失、再亮起。详细根因、验证与人工边界见 `.qoder/repowiki/zh/content/高级功能/日报悬赏欠款.md` 的同日人工复查章节。

本轮 Sprite 别名、几何、导入预算及其余贴图载荷保持原值。离线取色不替代 owner 在游戏中检查描边、字体、滚轮及中英文末行。完整交付与复测见 `docs/reports/testing/20260922人工实测复核修复记录.md`。

## 2026-09-26 日报面板 owner 归位（COMPAT）

`dailyReportView` 与首次创建、复用和打开逻辑现在由既有 `DailyReportRuntimeModule` 的 `DailyReportRuntimeModule_UI.cs` 持有。`IntegrationHostCompatibility.cs` 保留公开 `OpenDailyReportUI()`，每次读取一次原配置门并转发。官方 UI 管理器缺失或创建返回 null 时仍可重试；切图销毁父对象后按 Unity 对象语义重建。保存、退订、View、报箱与静态缓存的卸载顺序维持原模块顺序。

`python tools/run_runtime_regressions.py --filter DailyReportHostUI` 完整编译真实模块和 UI owner，执行当前宿主装配/入口及真实 `DailyReportView.CleanupRuntime`。夹具覆盖 16 条行为断言，包含 Flush/Close 抛异常时继续清理和父对象销毁重建；存档、UI 呈现与 Unity 调度为替身，证据为 L2。L3 检查应从基地报箱打开日报，ESC 关闭后重开，再切图返回重开；打不开、重复面板、遗留遮罩或异常日志均不合格。

## 2026-11-25 古宣水墨邸报 UI 重构（COMPAT）

> 2026-12-03 起版面换成亮纸配色（深墨底板、木轴与横笔标题底衬去掉），坐标表、图标与签到逻辑不变，见「UI 系统集成」附录六。

为消除浅色烤图报纸与全项目水墨主题的混搭，`DailyReportUI.cs` 与 `DailyReportUI_Dashboard.cs` 全面重制为深墨古宣邸报：沿用 `DailyReportLayoutTable` 与 `DailyReportBackground` 运行时图标/吉祥物坐标，运行时以 `BossRushInkSkin.ApplyInkPanel` 绘制外盘与四张墨纸卡、双端卷轴杆装饰、古宣标题「邸报」朱砂印、暗朱铜横向毛笔标题底衬、墨金描边签到格与朱砂主操作按钮；签到成功播放「阅」字印章落地与金墨波纹（`PlaySignedStamp`）。所有状态机、存档、悬赏、里程碑欠奖、滚轮/ESC/三档字号规范不变，`DailyReportArtPropertyTest` 原有资产契约保持完整，`DailyReportPresentationGuard` 同步更新水墨对比度与构造校验。

## 2026-11-29 漏签自动代签（COMPAT，L1/L2，未实机）

玩家反馈签到「像上班」。照星露谷「不来也不罚」改成：签过至少一次的存档（`LastSignedDayIndex > 0`），跨天结算时刚结束那天没签就由 `DailyReportService.AutoSignMissedDay` 代签，签到墙不再清零。从没签过的新档不代签，仍按原逻辑处理。

- 代签走和手动签到同一套顺序：先 `StagePendingMilestones` 冻结已挣的格子，满 30 格先翻期，再推进 `PeriodSignedCount` / `Streak` / `TotalSignedDays` 与 `LastSignedDayIndex`，最后再冻结一次，新到的里程碑格当场记成欠奖。所以 `ResolveMilestoneSignDayIndex` 依赖的「本期每一格连续签下来」仍然成立，欠奖身份 `(期号, 格位, 签到日)` 不重复不漏。
- 代签不发东西，只记账；奖励等玩家下次打开报纸时一起补发。每日签到小礼最多积 7 份（`DailyReportTuning.MaxMailboxDailyGifts`），积满后那天直接把 `LastDailyRewardDayIndex` 记成当天，不再新增；里程碑每期最多 4 份，不受这条限制。封顶判断在 `StagePendingMilestones` 的每日小礼分支里，只管代签：`AutoSignMissedDay` 调 `StagePendingMilestones(data, autoSigned: true)` 才看上限，玩家亲手签到不带这个参数，当天小礼一定入队，投递一直失败也不会出现「签了却没有小礼」（CR-2026-11-29-009 复审）。
- 打开报纸或签到每次最多试寄 `DailyReportTuning.MaxDeliveriesPerOpen` = 12 件，失败也占用预算。手签优先尝试当天奖品；同一档会话的轮转位置继续处理后面的积压，让暂时投递失败的旧债不挡住整份队列。横幅按补发后的真实状态显示已寄出或待补发。
- 界面：状态行由「连续 N 天」改为「累计签到 N 天」；`Streak` 字段保留，代签后与 `PeriodSignedCount` 一起递增。
- 经济面：代签让每位签过一次的玩家都拿到天天签到的里程碑速率，报箱小礼封顶 7 份。

验证：`ContentThirdReviewFixes/DailyReport` 原「断签清零」用例改为「漏签代签、不清零」，新增 `AutoSign`（新档不代签、连续 10 天无人代签按顺序记账、报箱封顶 7 + 1 份里程碑、打开报纸前不发、打开后补发且 `5/99/7/7` 一类欠奖认领、清空报箱后再收、签满一期翻到第 2 期）。反向探针：关掉代签、关掉报箱封顶各自转红。实机清单 `Assets/Data/GameplayCoverage.json` 的 `M_DAILY_03`。
