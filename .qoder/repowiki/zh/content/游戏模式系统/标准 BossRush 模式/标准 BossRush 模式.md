# 标准 BossRush 模式

2026-11-27 出征令改进三批与加码（COMPAT，不改存档；本地偏好新增 `arena.expedition.raise.<档>` / `arena.expedition.raise_best.<档>` 两组键）：① 补强——狂暴另加伤害 +25%（`FrenzyDamageBonus`，经 `ArenaTrialsAffixes` 的伤害修饰）；全场亲卫 + 影从共用上限 `AffixMinionCap`；血债按「一次挨打」记，同一只敌人 `BloodDebtHitWindow` 秒内再打中只算一次。② 天象双刃——雷暴下落雷劈敌方身体伤害 ×`ThunderFoeLightningFactor`（`ArenaTrialsHazards.HitLightning`，身上演 `ArenaTrialsFx.Smite`）；血月下倒下的波次首领多掉 `BloodMoonBonusLoot` 件，只在随机掉落漏斗里经 `ExpeditionAffixBonusLoot` → `ArenaTrialsSky.ClaimBloodMoonLoot` 问一次，问到的同时演 `BloodOffering`；永夜把敌方 AI 的 `baseReactionTime` / `shootDelay` 乘大（`ArenaTrialNightDull`），换天 / 收尾只在值仍是本战规写的那份时写回。③ 厄运池 5 → 8 种（`CurseKinds`）：回响（打中处落紫印、延迟再震，翻滚可躲）、沉疴（伤口按跳流血、翻滚止住）、破绽（玩家七个元素系数 ×`Taken`，天灾焚城也吃），前两种的表现与结算在 `ArenaTrialsCurseActs`，伤害只经 `HurtNeutral` 且来源为空（不连锁）。④ 加码（`WavesArena/ArenaExpeditionRaise.cs`，杀戮尖塔进阶式）：标准 5 级借困难战规、困难 8 级借噩梦战规，由易到难累进；`ArenaTrialsTuning.ProfileFor(tier, raise)` 复制共享配置后 `ApplyTo`，急行军 / 失明经 `ArenaExpeditionTuning` 的双参数重载与 `LiveExpeditionRaise`（Mode D 借用为 0）；每级通关箱件数与无间奖金 +5%。面板左栏加高到 840，战帖卡下一排朱印台阶 `ArenaExpeditionRaiseRow`（落印 / 褪印 / 朱笔、加满燃余烬并响钟磬），悬赏令略去被换掉的档位战规（`IsSuperseded`）、另起「加码」一节；立誓档印后再落级数小印，局内角标同。守卫：`ArenaExpeditionOrderGuard.check_raise`、`ArenaTrialsGuard` 诅咒 / 天象段；F3 `ARENA_EXPEDITION_TUNING` 经 `WishRaiseMismatch` 核对加满与下一档机制相同。

2026-11-28 出征令属性刷新去重（COMPAT；CR-2026-11-28-002、CR-2026-11-29-012）：`ArenaTrials.ApplyPlayerStats` 与 `ApplyFoeStats` 先合成各战规。同一个人、同一件角色 Item、合成数值相同就保留已挂修饰，玩家仍夹血。原本缺失的属性随后在同一 Item 上创建时，只补挂它；官方添加修饰后若通知抛错，登记仍能让收尾撤销它。换角色、数值变更、敌人死亡或收尾按现有归属更新快照。

2026-11-27 出征令战规复审修复（COMPAT，不改存档；CR-2026-11-27-001～003）：① 血债下回血药由 `Drug.CanBeUsed` 前缀判成对主玩家不可用（官方 `CA_UseItem.OnFinish` 读完条照扣数量 / 耐久，只挡 `Health.AddHealth` 会「药扣了、血没回」）；同一件药还有止血等别的用处时照常能用，只跳过回血那段；只剩回血用处、因此用不了的药，`CharacterMainControl.UseItem` 前缀换成「血债未清，伤药不灵」的提示，不弹官方笼统的「无法使用」。② 抽词缀改成纯函数 `ArenaTrialsAffixes.RollInto`：普通 Boss 先每类取一个；内容 Boss 只有身法 / 死相两类，噩梦 3 条、压轴 4 条时在这两类里补同类另一个，条数与额外掉落始终照悬赏令；凶煞文案改为「每只首领带 3 条词缀，压轴带 4 条」，从 `ProfileFor` 取数。③ F3 `ARENA_EXPEDITION_TUNING` 按 3 / 0 / 6 / 10 条战规与「只有轻松借变异词条」核对，另核各档局内机制开关、`RollInto` 条数与两枚血债补丁是否装上；`ARENA_EXPEDITION_ORDER` 改核「场上没有变异词条」与困难档的天象、诅咒、首领名缀、额外掉落；`ARENA_EXPEDITION_CLEANUP` 补「战规对象已收」。

2026-12-12 闪现让位无敌（COMPAT，L2，未实机）：首领 `Health.Invincible` 时，`ArenaTrialsAffixes.TickBlink` 不闪现，并清掉蓄势、推迟下次计时。起因是玩家反馈龙皇带「闪现 / 亡魂 / 殉爆」时卡在孩儿护我；龙皇那一侧的看门狗见「焚天龙皇 Boss / 核心架构与生命周期」同日条目。守卫 `ArenaTrialsGuard`。

2026-11-25 出征令战规机制化（COMPAT，不改存档）：困难 / 噩梦的战规不再借变异词条，改由竞技场自己的局内服务对象 `ArenaTrials`（`WavesArena/Trials/`）承担。唯一 owner 是 `WavesArenaRuntimeModule_Expedition`：开局 Begin、收局 End，开波 / 收波 / 首领登记经 `ArenaTrials.Notify*` 转进去；不是出征令的局根本不建它，每帧零成本。各部分按固定顺序驱动：Sky（轻松 / 标准每 3–4 波换天色、只换画面；困难每 4–5 波、噩梦每 2–3 波变天——暴雪、雷暴、血月、永夜、暴雨，全部自绘，不调官方 WeatherManager，因为官方雨天会改元素系数）；Curses（厄运每波一道，困难轻、噩梦重；噩梦常驻失明 / 断补 / 血债）；Hazards（九种天灾与临时地形，困难 30–45 秒一阵，噩梦 15–25 秒且 25% 叠两种；伤害只经 `ArenaTrials.HurtNeutral`，首领只吃三成）；Affixes（凶相 / 凶煞：四类八种首领词缀，名缀经 `HealthBar.RefreshCharacterIcon` 后缀补丁写进血条名字。分裂 / 双生压着收波：`HandleBossDeath` 两处、`OnBossSpawnFailed` 两处与批量刷怪最终校验，推波前都先问 `ExpeditionHoldsWaveEnd`，压住的那一波由 `ArenaTrials.Update` 最后一句经 `ExpeditionReleaseHeldWave` 交回模块推波，10 秒自检压着时不强推，压收波上限 150 秒。词缀身体走 `SpawnExpeditionAffixBodyAsync`：过阵营安全网、解除距离休眠，不进本波座位、不登记掉落、死了不掉箱；血量在身体落地登记时按首领当时的生命上限折算（变异词条在入场通知之后才挂），狂暴以进入狂暴那刻的体型为底长大；双生拉起途中另一只也倒了就封住这一对，在路上的那只落地即散；带词缀的本体按条数多掉 1 / 2 件，从自己的掉落池出）；FireRing（噩梦焚城：圈心是刷新点重心贴 NavMesh，落不下改用最近刷新点；半径是最远刷新点 +10 米，下限 24 米。开打 30 秒起用 14 秒收到 60%，压轴 40%；收紧前 6 秒地上与 M 图先画落点圈。圈外每秒掉 4% 生命上限的火伤，只烧玩家，收波退去。表现在 `ArenaTrialsFireRingFx`，M 图用两枚官方区域 POI，屏幕热浪画在 `ArenaExpeditionHud` 色调层）。玩家与敌人身上的属性修饰都记在 `ArenaTrials` 的记录表里，Shutdown 逐条摘。结构不变式由 `tests/ArenaTrialsGuard.py` 守。Windows 编译、守卫与隔离回归已通过，局内表现、手感与数值仍需实机验收（人工清单见 FIX_TRACKER）。


2026-10-13 联机接线（COMPAT / WIRE+，L1/L2，L3 待验）：房主裁决波次、刷怪、真实死亡、推进和世界掉落，客人消费场景代次内的世界快照并保留自己的受伤、治疗、成就和快递。开局冻结实际参赛者及其资产身份，无间炼狱再冻结本波仍有效的参赛者；迟加入观战和中途切换到其它存档槽不追加旧局奖励资格。原箱子、现金与里程碑掉落仍由房主按每名有效参赛者一整份原规则生成，不把人数乘到敌人数量。世界胜利和敌人死亡去重，个人事实走定向、可重试收据；旧槽奖励等原槽恢复后领取，迟到旧局事实不借用新局的无伤或速通状态。
入口与份数：[联机模块](file://WavesArena/WavesArenaRuntimeModule_Coop.cs)、[通关奖励](file://WavesArena/WavesArenaRuntimeModule_VictoryRewards.cs)、[炼狱奖励](file://WavesArena/WavesArenaRuntimeModule_InfiniteHellCompletion.cs)、[里程碑落地](file://LootAndRewards/InfiniteHellMilestoneDelivery.cs)。[ArenaCoop](file://tests/fixtures/ArenaCoop/README.md) 执行生产参与者冻结、个人收据和里程碑算法；物理箱子生成、原生拾取和完整房间稳定性仍须按联机验收单在游戏内检查。
2026-10-22 custom 地图入场防护（COMPAT）：custom 使用独立请求槽位并复用现有 ArenaEntry 协程驱动，绑定 sceneLoaded 传入的实际目标 Scene，允许 Main 到目标图的正常激活过渡。官方 loader、MultiSceneCore、`LevelInited` 与 `AfterInit` 全部就绪后只绑定一次主玩家，加载等待也计入 30 秒上限；未就绪时取消。H / 丧尸接管、后继请求、切图、卸载、玩家替换或 owner 销毁后，旧任务停止，写位置前再次检查；GroundZero 后续任务受同一请求约束。正常 custom、Mode E / H、超时与跨局取消由现有入场夹具覆盖，真实 Unity 调度仍需实机验收。

2026-10-08 DEMO 入场协程归属（COMPAT）：就绪等待只在场景、官方 loader、角色、相机与 LevelManager 全部就绪时派发；超时取消。`IntegrationRuntimeModule_ArenaEntry.cs` 持有原场景与角色绑定、后继请求替换、切图 / 卸载 / 销毁取消及任务释放。DEMO setup 每次恢复共用归属检查，Mode E 验证改为受 owner 递归驱动的子 IEnumerator，异步路牌补建也登记同一请求。普通子 IEnumerator 由显式栈推进并逆序释放；CustomYieldInstruction 与 Coroutine 保留 Unity 原生等待语义。Normal / D / E / F / G / H 的正常分支及取消路径由 `LegacyArenaEntry` 执行，实际 Unity 调度和地图画面仍需实机验收。

> 2026-09-26 迁移注：波次、生成、清场、现金磁铁与 Tick 的宿主兼容入口合并到 `WavesArena.cs`；`BossRushEntryFlow.cs` 和 `WavesArenaEntryAndTeleport.cs` 继续承担跨模式入场协调。运行时状态和算法仍在既有 `WavesArenaRuntimeModule` partial，成员语义与初始化顺序不因文件归并改变。

> 2026-10-07 入场与征程隔离：`ArenaActive` 只表示场景已被接管，官方 `AfterInit` 后仍可能执行 BossRush 二次传送。路牌按地图配置定位、垃圾桶按同一路牌坐标偏移；征程复用 `UIAndSignsRuntimeModule.SignInteract` 的真实可用实例作为生成门和场地锚点，要求其属于当前场景，随后在路牌旁投影地面生成报名石。雪图复用同一 owner 的隐形入口。不能提前按玩家原始出生点生成，也不随玩家后来移动改变位置。
>
> Legacy 的 `ClearEnemiesForBossRush` 和持续预清场均尊重 `IsCampaignFinalBossActive`。终章对白、异步工厂在途及决战期间，直接清场早返，持续协程暂停扫描、刷怪器处理和清场次数预算；终章取消/失败后由原协程恢复。只按已认领 Boss 实例过滤会漏掉工厂在途窗口。真实执行边界见 `tests/fixtures/ArenaHostRemainder` 与 `CampaignPlayability`；地图画面、导航及技能仍需实机验收。

<cite>
**本文引用的文件**
- [WavesArena.cs](file://WavesArena/WavesArena.cs)
- [WavesArena.cs](file://WavesArena/WavesArena.cs)
- [WavesArenaSpawnerControl.cs](file://WavesArena/WavesArenaSpawnerControl.cs)
- [LootAndRewards.cs](file://LootAndRewards/LootAndRewards.cs)
- [WavesArenaRuntimeModule_LootCatalog.cs](file://WavesArena/WavesArenaRuntimeModule_LootCatalog.cs)
- [WavesArenaRuntimeModule_LootTracking.cs](file://WavesArena/WavesArenaRuntimeModule_LootTracking.cs)
- [WavesArenaRuntimeModule_LootCleanup.cs](file://WavesArena/WavesArenaRuntimeModule_LootCleanup.cs)
- [WavesArenaRuntimeModule_DragonLoot.cs](file://WavesArena/WavesArenaRuntimeModule_DragonLoot.cs)
- [WavesArenaRuntimeModule_RandomBossLoot.cs](file://WavesArena/WavesArenaRuntimeModule_RandomBossLoot.cs)
- [WavesArenaRuntimeModule_BossLootEvent.cs](file://WavesArena/WavesArenaRuntimeModule_BossLootEvent.cs)
- [WavesArenaRuntimeModule_SpecialLoot.cs](file://WavesArena/WavesArenaRuntimeModule_SpecialLoot.cs)
- [WavesArenaRuntimeModule_VictoryRewards.cs](file://WavesArena/WavesArenaRuntimeModule_VictoryRewards.cs)
- [LootAndRewards.cs](file://LootAndRewards/LootAndRewards.cs)
- [Config.cs](file://Config/Config.cs)
- [BossFilter.cs](file://BossFilter/BossFilter.cs)
- [WavesArenaRuntimeModule_Expedition.cs](file://WavesArena/WavesArenaRuntimeModule_Expedition.cs)
- [ArenaTrials.cs](file://WavesArena/Trials/ArenaTrials.cs)
- [ArenaTrialsAffixes.cs](file://WavesArena/Trials/ArenaTrialsAffixes.cs)
- [ArenaTrialsFireRing.cs](file://WavesArena/Trials/ArenaTrialsFireRing.cs)
- [ArenaTrialsFireRingFx.cs](file://WavesArena/Trials/ArenaTrialsFireRingFx.cs)
- [ArenaExpeditionHud.cs](file://WavesArena/ArenaExpeditionHud.cs)
- [README.md](file://README.md)
</cite>

## 目录
1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [详细组件分析](#详细组件分析)
6. [依赖关系分析](#依赖关系分析)
7. [性能考量](#性能考量)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)
10. [附录：配置与自定义](#附录配置与自定义)

## 简介
本文件系统化说明标准 BossRush 模式的实现机制，覆盖三种难度级别（弹指可灭、有点意思、无间炼狱）的波次管理、敌人生成算法、难度调节、奖励分配、前期 Boss 排除逻辑、多 Boss 同波支持、波次间隔倒计时、里程碑休息奖励，以及无间炼狱的权重随机选择与现金池系统。同时提供各难度的配置项与自定义方法，帮助玩家与开发者快速理解与调优体验。

## 项目结构
BossRush 相关代码集中在以下模块：
- 波次与竞技场：WavesArena 系列负责波次流程、倒计时、敌人生成与生命周期管理。
- 掉落与奖励：LootAndRewards 系列负责 Boss 掉落、通关奖励箱、无间炼狱现金池与里程碑奖励。
- 掉落候选目录、品质保底选择、奖励箱清理协程、龙裔与龙王专属奖励以及 Boss 掉落追踪状态由已注册的 `WavesArenaRuntimeModule` 持有；`LootAndRewards` 各分部保留旧调用入口并转发。候选目录仍按原协程每 20 个物品等待一帧；保底仍用原随机调用选档和选物；奖励箱仍待 Loader 填完再逆序清理；龙系收藏成就在成功入箱后登记；追踪事件仍在记录处理器后订阅，并在清理时退订。
- 随机 Boss 奖励箱的反射元数据、候选/品质 scratch 与入箱调度同属竞技场模块；原宿主入口保留，随机事件的奖励箱路径复用这一份反射缓存。
- 标准通关结算、虚影箱控制、Mode G 严格物化器入口与难度奖励箱生成由 `WavesArenaRuntimeModule_VictoryRewards.cs` 执行；宿主保留旧调用签名。虚影初始化失败时仍立即生成奖励箱，正常完成时仍落地并继续结算。
- Boss 死前掉落事件由 `WavesArenaRuntimeModule_BossLootEvent.cs` 处理，宿主原事件委托转发。Mode E/F 继续保留官方掉落箱，无间炼狱先把待投物品送到世界再清理追踪，随机掉落仍按原门控与概率计算。
- 奖励箱加载后的专属掉落、原版概率保底、Mode F 掠夺增减，以及额外掉落的官方箱回退和无间炼狱世界投放由 `WavesArenaRuntimeModule_SpecialLoot.cs` 执行；宿主保留原入口与种子注入桥，仍等待库存加载并在 `finally` 清理追踪。
- 配置系统：Config 提供本地文件与 ModConfig 动态配置加载、保存与热更新。
- Boss 筛选器：BossFilter 提供 Boss 池启用/禁用与无间炼狱权重因子编辑 UI。
- 地图与刷怪点：通过配置系统获取当前场景刷怪点与默认路牌位置。

```mermaid
graph TB
A["WavesArena<br/>波次与倒计时"] --> B["WavesArenaBossSpawning<br/>敌人生成与重试"]
B --> C["WavesArenaSpawnerControl<br/>禁用场景刷怪点/卡波修复"]
A --> D["LootAndRewards<br/>掉落与奖励"]
D --> E["LootAndRewardsInfiniteHell<br/>现金池/里程碑奖励"]
A --> F["BossFilter<br/>Boss池筛选/权重因子"]
A --> G["Config<br/>全局配置/热更新"]
```

图表来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)
- [WavesArena.cs:346-473](file://WavesArena/WavesArena.cs#L346-L473)
- [WavesArenaSpawnerControl.cs:21-81](file://WavesArena/WavesArenaSpawnerControl.cs#L21-L81)
- [LootAndRewards.cs:300-310](file://LootAndRewards/LootAndRewards.cs#L300-L310)
- [LootAndRewards.cs:30-308](file://LootAndRewards/LootAndRewards.cs#L378)
- [BossFilter.cs:197-232](file://BossFilter/BossFilter.cs#L197-L232)
- [Config.cs:41-81](file://Config/Config.cs#L41-L81)

章节来源
- [README.md:29-61](file://README.md#L29-L61)

## 核心组件
- 波次管理器：负责开始挑战、计算波次间隔、里程碑休息奖励、倒计时横幅、推进下一波或结束挑战。
- 敌人生成器：按单波或多波生成 Boss，支持安全刷怪点选择、批量分配不重复位置、失败重试与位置校验。
- 掉落与奖励：追踪 Boss 掉落、生成通关奖励箱；无间炼狱模式下发放现金、每5波高品质物品、每100波递进里程碑奖励。
- 配置系统：集中管理波次间隔、随机掉落开关、原版概率、交互点开启下一波、掉落箱掩体、无间炼狱每波 Boss 数、Boss 数值倍率、里程碑额外休息时间等。
- Boss 筛选器：启用/禁用 Boss，调整无间炼狱中每个 Boss 的出现权重因子，并持久化到配置文件。

章节来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)
- [WavesArena.cs:346-473](file://WavesArena/WavesArena.cs#L346-L473)
- [LootAndRewards.cs:300-310](file://LootAndRewards/LootAndRewards.cs#L300-L310)
- [LootAndRewards.cs:30-308](file://LootAndRewards/LootAndRewards.cs#L378)
- [Config.cs:41-81](file://Config/Config.cs#L41-L81)
- [BossFilter.cs:197-232](file://BossFilter/BossFilter.cs#L197-L232)

## 架构总览
BossRush 的核心流程如下：
- 进入挑战后，打乱 Boss 池顺序并进行前期强力 Boss 排除（前20波）。
- 根据难度模式决定每波 Boss 数量与生成策略。
- 每波结束后触发掉落与奖励处理，普通模式推进至下一波或通关；无间炼狱持续循环并发放现金与里程碑奖励。
- 配置项可在运行时热更新，影响倒计时与行为。

```mermaid
sequenceDiagram
participant P as "玩家"
participant WA as "波次管理器"
participant SP as "敌人生成器"
participant LR as "掉落与奖励"
participant CFG as "配置系统"
P->>WA : 开始挑战
WA->>WA : 打乱Boss池/前期排除
WA->>SP : SpawnNextEnemy()
SP-->>WA : 生成成功/失败(含重试)
WA->>LR : Boss死亡事件/掉落处理
alt 普通模式
WA->>WA : 推进下一波/通关
else 无间炼狱
WA->>LR : OnInfiniteHellWaveCompleted_LootAndRewards()
LR-->>WA : 发放现金/里程碑奖励
WA->>WA : 继续下一波(无终点)
end
Note over CFG,WA : 配置变更可即时影响倒计时与行为
```

图表来源
- [WavesArena.cs:19-107](file://WavesArena/WavesArena.cs#L19-L107)
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)
- [LootAndRewards.cs:30-308](file://LootAndRewards/LootAndRewards.cs#L378)
- [Config.cs:586-704](file://Config/Config.cs#L586-L704)

## 详细组件分析

### 波次管理与倒计时
- 波次间隔与里程碑休息：每波间隔由配置决定；每5波完成时若配置了额外休息时间，则延长倒计时并显示提示。
- 倒计时横幅：非无间炼狱模式下会预告下一波 Boss 名称；倒计时不足1秒时强制为1秒。
- 推进逻辑：所有 Boss 被击败后，通知快递员战斗结束，递增索引，判断是否还有下一波；若无则通关。

```mermaid
flowchart TD
Start(["开始下一波"]) --> CalcInterval["计算间隔=基础间隔+里程碑额外休息?"]
CalcInterval --> ShowBanner{"需要显示横幅?"}
ShowBanner --> |是| Banner["显示倒计时横幅"]
ShowBanner --> |否| Wait["等待倒计时"]
Banner --> Wait
Wait --> Spawn{"间隔<=0?"}
Spawn --> |是| Next["SpawnNextEnemy()"]
Spawn --> |否| Wait
Next --> End(["结束"])
```

图表来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)

章节来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)

### 敌人生成算法与安全刷怪点
- 单波/多波生成：单波直接生成一个 Boss；多波同一波生成 bossesPerWave 个相同 Boss（无间炼狱下每波可独立随机不同 Boss）。
- 安全刷怪点：优先选择距玩家一定距离外的点，避免太近；批量生成时为每个 Boss 分配不同的安全位置，防止重叠。
- 重试与校验：生成失败最多重试三次；生成后延迟校验位置，若发现地下或虚空则尝试恢复至最近刷怪点。

```mermaid
sequenceDiagram
participant WA as "波次管理器"
participant SP as "敌人生成器"
WA->>SP : SpawnNextEnemy()
alt 单Boss
SP->>SP : FindNearestSafeSpawnPoint()
SP->>SP : SpawnBossWithVerificationAsync()
SP-->>WA : 成功/失败(含重试)
else 多Boss
SP->>SP : FindMultipleSafeSpawnPoints()
SP->>SP : SpawnMultipleBossesWithVerificationAsync()
SP-->>WA : 统计成功/失败并修正计数
end
```

图表来源
- [WavesArena.cs:117-251](file://WavesArena/WavesArena.cs#L117-L251)
- [WavesArena.cs:346-473](file://WavesArena/WavesArena.cs#L346-L473)
- [WavesArena.cs:478-661](file://WavesArena/WavesArena.cs#L478-L661)

章节来源
- [WavesArena.cs:117-251](file://WavesArena/WavesArena.cs#L117-L251)
- [WavesArena.cs:346-473](file://WavesArena/WavesArena.cs#L346-L473)
- [WavesArena.cs:478-661](file://WavesArena/WavesArena.cs#L478-L661)

### 难度调节系统与前期 Boss 排除
- 难度级别：
  - 弹指可灭：每波1个 Boss，适合新手。
  - 有点意思：每波3个 Boss，标准多目标战斗。
  - 无间炼狱：无限波次，每波 Boss 数由配置决定，带现金池与自动吸附。
- 前期排除：挑战开始时对 Boss 池进行洗牌，并将前20波中的强力 Boss（如口口口口、四骑士、龙裔遗族、焚天龙皇、幽灵女巫）与后续普通 Boss 交换；启用的普通 Boss 不足 20 个时窗口缩到普通 Boss 个数，确保前期体验平滑。

章节来源
- [WavesArena.cs:19-107](file://WavesArena/WavesArena.cs#L19-L107)
- [WavesArena.cs:42-104](file://WavesArena/WavesArena.cs#L42-L104)
- [README.md:29-35](file://README.md#L29-L35)

### 多 Boss 模式支持与波次推进
- 多 Boss 同波：维护 currentWaveBosses 列表与剩余计数；任一 Boss 死亡从列表中移除，当剩余为0时推进下一波。
- 生成失败处理：若某 Boss 生成失败，减少当前波剩余计数；若全部失败则跳过本波并推进。
- 卡波自检：定期检测当前波是否有存活 Boss；若无则强制修正并推进，避免卡关。

章节来源
- [WavesArena.cs:209-346](file://WavesArena/WavesArena.cs#L209-L346)
- [WavesArena.cs:511-549](file://WavesArena/WavesArena.cs#L511-L549)
- [WavesArenaSpawnerControl.cs:141-251](file://WavesArena/WavesArenaSpawnerControl.cs#L141-L251)

### 掉落与奖励机制
- Boss 掉落追踪：注册 Boss 死亡前事件，记录原始掉落数量，用于后续随机化或保底逻辑。
- 通关奖励箱：所有敌人击败后生成难度奖励箱，包含高品质物品与现金。
- 箱子模板（2026-12-20）：`GetLootBoxTemplateWithLoader` / `GetDifficultyRewardLootBoxTemplate` 先只认干净的官方预制体（不在任何场景里、根物体开着、带模型、不是宠物背包），一个都没有才退回旧口径「第一个带掉落器的」；外壳模板 `GetVictoryRewardVisualLootBoxTemplate` 同样跳过场景里的箱子。旧口径按 `FindObjectsOfTypeAll` 的顺序取，运行时现造的排在最前：隔离副本在零号区连打两局，模板缓存清空后第二个奖励箱抄的是地上上一局那只（连外壳一起）。抄出来的箱子若是关着的会 `SetActive(true)`。夹具 `ArenaHostRemainder` 钉住挑选顺序。
- 黑名单过滤：掉落候选排除特定标签与黑名单物品，保证掉落质量与合规性。

章节来源
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [LootAndRewards.cs:605-663](file://LootAndRewards/LootAndRewards.cs#L605-L663)

### 无间炼狱：权重随机选择与现金池
- 权重随机选择：
  - 基于基础血量归一化 t 与波次项 waveTerm = infiniteHellWaveIndex / 50 计算权重 w = 1 + t*baseK + waveTerm*t。
  - 应用用户配置的 bossInfiniteHellFactors 作为乘数，最终累计权重抽样。
  - 若无有效血量范围，退化为仅按因子权重随机。
- 现金池系统：
  - 每击杀一个 Boss，按最大生命值累加现金池（maxHp * 10），并在波末掉落3叠现金（或1叠）。
  - 每5波掉落一个高品质物品（优先价格≥10000，皇冠有重抽概率）。
  - 每100波递进里程碑奖励：皇冠数量与现金总额按 2^(tier-1) 增长，分批次掉落。

```mermaid
flowchart TD
S(["Boss死亡"]) --> AddCash["infiniteHellCashPool += maxHp*10"]
AddCash --> WaveEnd{"波末结算?"}
WaveEnd --> |是| DropCash["掉落3叠现金(或1叠)"]
DropCash --> Milestone5{"waveIndex%5==0?"}
Milestone5 --> |是| Reward5["掉落高品质物品(皇冠重抽)"]
Milestone5 --> |否| Milestone100{"waveIndex%100==0?"}
Reward5 --> Milestone100
Milestone100 --> |是| MilestoneReward["掉落皇冠+100叠现金(指数增长)"]
Milestone100 --> |否| NextWave["StartNextWaveCountdown()"]
MilestoneReward --> NextWave
WaveEnd --> |否| NextWave
```

图表来源
- [WavesArena.cs:348-441](file://WavesArena/WavesArena.cs#L348-L441)
- [WavesArena.cs:643-742](file://WavesArena/WavesArena.cs#L643-L742)
- [LootAndRewards.cs:30-308](file://LootAndRewards/LootAndRewards.cs#L378)

章节来源
- [WavesArena.cs:643-742](file://WavesArena/WavesArena.cs#L643-L742)
- [LootAndRewards.cs:30-308](file://LootAndRewards/LootAndRewards.cs#L378)

### 配置选项与自定义方法
- 全局配置项：
  - waveIntervalSeconds：波次间隔（2-60秒，默认15秒）。
  - enableRandomBossLoot：Boss 掉落随机化开关。
  - useLegacyBossLootProbabilities：使用原版 Boss 战利品概率。
  - useInteractBetweenWaves：波次间使用交互点开启下一波。
  - lootBoxBlocksBullets：掉落箱作为掩体。
  - infiniteHellBossesPerWave：无间炼狱每波 Boss 数（1-10，默认3）。
  - bossStatMultiplier：Boss 全局数值倍率（0.1-10，默认1）。
  - milestoneRestBonusSeconds：每5波额外休息时间（0-120秒，默认30秒）。
  - modeDEnemiesPerWave：白手起家每波敌人数（1-10，默认3）。
  - enableMutators / mutatorCount：变异词条开关与数量。
- 自定义方式：
  - 本地文件：StreamingAssets/BossRushModConfig.txt，JSON 格式。
  - ModConfig 模组：通过反射加载与热更新，支持运行时修改并立即生效（如波次间隔）。
  - Boss 筛选器：Ctrl+F10 打开面板，禁用 Boss 或调整无间炼狱权重因子（极低/低/中/高/极高）。

章节来源
- [Config.cs:41-81](file://Config/Config.cs#L41-L81)
- [Config.cs:155-232](file://Config/Config.cs#L155-L232)
- [Config.cs:234-407](file://Config/Config.cs#L234-L407)
- [Config.cs:586-704](file://Config/Config.cs#L586-L704)
- [BossFilter.cs:85-158](file://BossFilter/BossFilter.cs#L85-L158)
- [BossFilter.cs:329-346](file://BossFilter/BossFilter.cs#L329-L346)

## 依赖关系分析
- WavesArena 依赖 BossFilter 获取过滤后的 Boss 列表，依赖 Config 读取配置，依赖 LootAndRewards 处理掉落与奖励。
- WavesArenaBossSpawning 依赖 SpawnPositionHelper 与 ObjectCache 获取安全刷怪点与场景数据。
- LootAndRewards 依赖 ItemAssetsCollection 与 EconomyManager 生成物品与现金。
- 配置系统通过反射与 ModConfig 集成，支持热更新并持久化到本地文件。

```mermaid
graph TB
WA["WavesArena"] --> BF["BossFilter"]
WA --> CF["Config"]
WA --> LR["LootAndRewards"]
BS["WavesArenaBossSpawning"] --> SH["SpawnPositionHelper"]
BS --> OC["ObjectCache"]
LR --> IA["ItemAssetsCollection"]
LR --> EM["EconomyManager"]
```

图表来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)
- [WavesArena.cs:117-251](file://WavesArena/WavesArena.cs#L117-L251)
- [LootAndRewards.cs:605-663](file://LootAndRewards/LootAndRewards.cs#L605-L663)
- [Config.cs:234-407](file://Config/Config.cs#L234-L407)

章节来源
- [WavesArena.cs:108-184](file://WavesArena/WavesArena.cs#L108-L184)
- [WavesArena.cs:117-251](file://WavesArena/WavesArena.cs#L117-L251)
- [LootAndRewards.cs:605-663](file://LootAndRewards/LootAndRewards.cs#L605-L663)
- [Config.cs:234-407](file://Config/Config.cs#L234-L407)

## 性能考量
- 敌人预设初始化缓存：避免每次传送重复扫描，提升启动效率。
- 分帧销毁场景刷怪点：将大量 GameObject 销毁分散到多帧，避免过图卡顿。
- 掉落候选预缓存：异步分帧构建物品价值缓存，减少 Boss 死亡时的同步实例化开销。
- 安全刷怪点批量分配：为多 Boss 同波分配不同位置，减少碰撞与重试。

章节来源
- [WavesArena.cs:551-641](file://WavesArena/WavesArena.cs#L551-L641)
- [WavesArenaSpawnerControl.cs:21-81](file://WavesArena/WavesArenaSpawnerControl.cs#L21-L81)
- [LootAndRewards.cs:490-586](file://LootAndRewards/LootAndRewards.cs#L490-L586)

## 故障排查指南
- 生成失败：检查刷怪点是否为空、玩家是否存在；查看日志中“生成失败”与重试次数。
- 卡波：若当前波无存活 Boss，系统会自动修正并推进；可检查 TryFixStuckWaveIfNoBossAlive 日志。
- 掉落异常：确认掉落黑名单与标签过滤是否正确；查看物品价值缓存初始化日志。
- 配置未生效：确认 ModConfig 键名与范围限制；检查热更新回调是否触发。

章节来源
- [WavesArena.cs:346-473](file://WavesArena/WavesArena.cs#L346-L473)
- [WavesArenaSpawnerControl.cs:141-251](file://WavesArena/WavesArenaSpawnerControl.cs#L141-L251)
- [LootAndRewards.cs:246-262](file://LootAndRewards/LootAndRewards.cs#L246-L262)
- [Config.cs:586-704](file://Config/Config.cs#L586-L704)

## 结论
标准 BossRush 模式通过模块化设计实现了灵活的波次管理、安全的敌人生成、丰富的奖励机制与强大的配置系统。三种难度级别满足不同玩家需求，无间炼狱的权重随机与现金池提供了高重玩性与成长反馈。通过 Boss 筛选器与配置热更新，玩家可以精细调优体验，开发者也可便捷扩展内容。

## 附录：配置与自定义
- 配置文件路径：StreamingAssets/BossRushModConfig.txt（JSON 格式）。
- 关键配置项：
  - waveIntervalSeconds：波次间隔（2-60秒）。
  - milestoneRestBonusSeconds：每5波额外休息时间（0-120秒）。
  - infiniteHellBossesPerWave：无间炼狱每波 Boss 数（1-10）。
  - bossStatMultiplier：Boss 数值倍率（0.1-10）。
  - enableMutators / mutatorCount：变异词条开关与数量。
- 自定义步骤：
  - 编辑本地配置文件或使用 ModConfig 界面。
  - 打开 Boss 筛选器（Ctrl+F10）禁用 Boss 或调整无间炼狱权重因子。
  - 重启或热更新后生效，观察日志确认配置加载。

章节来源
- [Config.cs:41-81](file://Config/Config.cs#L41-L81)
- [Config.cs:155-232](file://Config/Config.cs#L155-L232)
- [BossFilter.cs:85-158](file://BossFilter/BossFilter.cs#L85-L158)
- [BossFilter.cs:329-346](file://BossFilter/BossFilter.cs#L329-L346)

2026-10-13 联机复核（COMPAT / WIRE+，L1/L2）：共享波次由房主推进，个人奖励份数在原开局参赛资产上冻结；迟加入和切槽不会领取已结案份额。Boss 死亡时房主也经原资产个人收据记成就，避免直接写房主当时的新槽。真实 `LootAndRewards.OnPlayerDeath` 以原参赛者是否仍存活判断共享世界终止，后来加入的新槽观察者不能代替已全灭队伍。`ArenaCoop` 连接生产 Arena / Mode D、真实个人交付与 codec、原奖励算法及实际死亡处理，验证乱序、重复、失败重试和 16 份原奖励总量；物品落地、AI 和多进程场景仍属于 L3。
