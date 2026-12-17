# 2026-11 已闭环代码审查原文归档

原文来自 [已确认问题库](../CODE_REVIEW_FINDINGS.md)。标题所记的验证级别与待验事项仍有效。

## 2026-11-29 鸭科夫百兽志打样审查（分支 bestiary；B01–B13 Fixed L1/L2；隔离 Dev 与正式真编译通过；11-30 合入 v2.7.4 后 Dev 构建已部署，L3 待 owner F3 验收引导）

范围：owner「先审核一遍」后「全部修复」。编号用 B 系列，避开主工作区同日的 001–014。逐条对照官方源码、IL 与离线拆包结论；共用证据与反向验证见 FIX_TRACKER 同日节。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-29-B01 · P1 / COMPAT · Fixed L1/L2 | 从 BossRush 地图选择以自定义落点进零号区时，竞技场标志要等关卡初始化后的设置协程才立起来，刷怪根开刷那一刻 `OtherModeActive` 全是假，竞技场里会接管官方根、刷出家族怪。 | 新增只读 `BossRushMapSelectionHelper.HasPendingEntryFlow`；`ModeTookMap` 同时看两者，建立出击状态时否决，建立后每个根再查一次，占了就 `Freeze`，记 Mode 判据。 |
| CR-2026-11-29-B02 · P1 / COMPAT · Fixed L1/L2 | 接管不看底模：零号区刷怪根里的神秘商人（`Merchant_Myst0`，阵营 all）、蘑菇、风暴生物、攀爬怪、机器蛛、USEC 都可能被换掉；沿用 `@root` 的鸭形家族接到狼根会顶着狼的模型出来。 | 群系加可接管名单 `replace`（preset → duck / beast），名单外判 Unlisted；`@root` 家族不接有野兽的根，只剩它时判 NoFamily。名单可选范围由 `BestiaryDataRegistryGuard` 钉成离线核过的 20 条官方普通敌人（UnityPy 读本机 156 条 preset），接管比例 > 0 的官方群系名单不能空。 |
| CR-2026-11-29-B03 · P2 / COMPAT · Fixed L1/L2 | `needToOverrideTeam` 的根由官方在创建后改队伍，接管后家族阵营会盖掉它，可能连着剧情或阵营安排。 | 新判据 Override，不接管。 |
| CR-2026-11-29-B04 · P2 / COMPAT · Fixed L1/L2 | `isStaticTarget` 的根会被官方定成运动学刚体的静止靶，接管后家族怪原地不动。 | 新判据 Static，不接管。 |
| CR-2026-11-29-B05 · P2 / COMPAT · Fixed L1/L2 | 上限只按根的最大数量计，家族 Extra 不算，整图 40 / 子场景 14 会被超出。 | `Decide` 按「最大数量 + 家族 Extra」判 Cap，计入的数量同口径。 |
| CR-2026-11-29-B06 · P2 / COMPAT · Fixed L1/L2 | 任务避让用官方 `SceneRequirementSatisfied`，它只看那个场景此刻加载没有；开局时还没加载的子场景（零号区洞穴）的击杀任务被漏掉，目标根被接管后 nameKey 变了，任务不涨。 | 读私有 `requireSceneID`，和本图主场景加全部 `SubScenes` 比；场景表读不出时限定场景的任务一律避让。 |
| CR-2026-11-29-B07 · P2 / COMPAT · Fixed L1/L2 | 克隆改名丢了「(Clone)」，BossRush Boss 池扫描与死亡亡魂靠它跳过运行时克隆，克隆会被当成官方 preset 参与扫描。 | 名字改为 `<官方名>(Clone) BossRush_Bestiary_<家族>`；`OnSceneLoaded` 也关闭上一趟，赶在下一张图扫描之前销毁克隆。 |
| CR-2026-11-29-B08 · P3 / COMPAT · Fixed L1/L2 | 底模在官方总表里找不到时静默一只不刷。 | 记 `CriticalLog`（正式构建也有），家族判 NoBase。 |
| CR-2026-11-29-B09 · P3 / COMPAT · Fixed L1/L2 | 模组在出击中途卸载时 `OnDestroy` 销毁克隆，场上角色还引用着它们。 | `Dispose(destroyClones)`：只有关卡已经没了才销毁，否则只清引用。 |
| CR-2026-11-29-B10 · P3 / SAFE · Fixed | 夹具缺 README（`tests/AGENTS.md` 要求写清真实逻辑与替身边界），新子系统缺 repowiki 专题（§4.13）。 | 补 `tests/fixtures/BestiaryRules/README.md` 与 `.qoder/repowiki/zh/content/高级功能/鸭科夫百兽志.md`，挂进高级功能索引。 |
| CR-2026-11-29-B11 · P3 / COMPAT（只在 Dev 构建） · Fixed L1 | F3 状态里的判据名直接打枚举名，没有中英文。 | `VerdictLabel` 双语。 |
| CR-2026-11-29-B12 · P3 / SAFE · Fixed | `EnemyOutfitKit.IsKnown` 没有调用方。 | 删除。 |
| CR-2026-11-29-B13 · P3 / SAFE · Fixed L2 | 修复后跑全量守卫才发现：`GameplayValidationCoverageGuard` 报 `Bestiary` 模块没有功能测试映射（打样实现时漏登记）。 | `GameplayCoverage.json` 新增 BESTIARY，带 4 条人工用例 `M_BESTIARY_01`–`04`。 |

实机清单（L3，未执行；没有启动游戏、没有读写存档）：见 `Assets/Data/GameplayCoverage.json` 的 `M_BESTIARY_01`–`04`（正常出击刷出三个家族与名字、商人与蘑菇不被换、BossRush 竞技场里不接管、击杀任务避让）。

## 2026-11-29 v2.7.1 上线后全量代码复审（001–014 Fixed L1/L2；首版修复后经「本轮追加修复」替换 002、003、005、007、009、012 的做法，以现码为准；L3 待 owner）

范围为上线基线 `0f9447fea` 至 `main` 的 `6e171748`，另审当前未提交及未跟踪的生产源码与守卫。`29130376e` 是发版准备点，重铸 200 倍保底与冷淬液库存 9999 随 2.7.1 上线，祝融合入在后。登记时生产代码未改；owner 同日要求「全部修掉」，修复写在第三列，原建议改法与复验要求并进 `GameplayCoverage.json` 的实机条目。

| ID / 状态 | 条件与影响 | 首版修复（约 20:10；002、003、005、007、009、012 已被下方「本轮追加修复」换掉，这几行只作沿革） |
| --- | --- | --- |
| CR-2026-11-29-001 · Fixed · P1 / COMPAT | `WavesArenaRuntimeModule_WaveDeaths.cs:189` 对本波每次 Boss 死亡执行 3 米搜箱。`BossRushLootboxInteractables.cs:547` 会把范围内的普通原版箱或其它尸体箱也标成 BossRush 箱，纳入阿稳扫箱与清箱。即使无间炼狱未生成该 Boss 的尸体箱也执行。 | `HandleBossDeath` 不再按范围搜箱，改调 `DecorateCorpseLootboxOf`，只认官方 `CreateFromItem` 用这只 Boss 的 `CharacterItem` 建出的箱子（`TombLootboxPatch` 后置交给 `NoteCorpseLootboxCreated`，两头谁先到都能配上，记录 2 帧有效、待配对上限 8）。复核后：建箱时先清过期再认同源；竞技场模块 `OnSceneLoaded` / `OnDestroy` 经 `ResetCorpseLootboxPairings` 清空。配对代码原样拆到 `Interactables/BossRushCorpseLootboxPairing.cs`（大文件预算）。守卫 `BossCorpseLootboxPairingGuard`，回归 `ArenaHostRemainder`、`AwenLootSweepRuntime`。 |
| CR-2026-11-29-002 · Fixed · P1 / COMPAT | `ZhurongBlueprint.cs:275,302` 只在提交前预查可写，实际登记写入失败只告警。官方 `FormulasRegisterView.cs:143,155` 仍销毁蓝图并显示成功。 | 登记按钮前置经 `ZhurongMingQuest.BeginFormulaUnlock()` 开交付事务（`BeginDelivery` 接住共享资产采集器，事务期间不单独落盘），开成了才放行官方；终结器看槽里那张蓝图是否被收走：收走则 `EndFormulaUnlock(true)`，「已登记」与背包少了蓝图同批落盘；没收走（官方早退或抛异常）则退回交付前事实再结束事务。不可写、正在交付或拿不到采集器时提示并拦下，蓝图留在槽里；提交期间 `UnlockFormula` 前置直接放过。守卫 `ZhurongWiringGuard` 002 段。没有可执行回归，止于 L1/L2；写盘失败与读回一致性待 L3。 |
| CR-2026-11-29-003 · Fixed · P1 / COMPAT | `ZhurongFlameFx.cs:228,733` 首发可走 `Build(0f)`，取消贴图分帧预算。冷枪同帧最多生成 327,680 像素，约 354 万次梯度噪声采样，再上传两张贴图并创建发射器。隔离链接生产贴图生成，在 .NET 8 替换 Unity 上传，六次重复生成 102–114 ms、各分配约 1.25 MiB。实际游戏峰值待采样。 | 贴图从不当帧补完：不喷时每帧 3 ms 按行推进，开喷 / 命中 / 溅火时当帧预算提到 6 ms，同帧几处共用一份预算；贴图好之前火流与一次性的火不画（首发约 0.3 秒可能还没火）。守卫 `ZhurongFlameStreamGuard`。上传、建层的主线程峰值与 GC 未采样，留 `M_EQ_ZHURONG_03` / `05`。 |
| CR-2026-11-29-004 · Fixed · P2 / COMPAT | `ZhurongCombat.cs:81` 原地切换基础股数 3 / 5。`ZombieModeRewardProjectileSpread.cs:137` 在领卡或持枪时固化股数增量，连续持枪换弹后实际可变成 7 股或 3 股，偏离卡片的 5 股保底。 | `ApplyAmmoProfile` 只在基础股数真变了才调 `RequestProjectileSpreadRebuild()`；复核后改为当场同步重算（经 `projectileSpreadOwner`，丧尸模块 `OnAwake` 登记、`OnDestroy` 放下），换弹后第一发即按新基础值。守卫 `ZhurongWiringGuard` 004 段，回归 `ZombieModeHostOwners` 等丧尸 10 项。 |
| CR-2026-11-29-005 · Fixed · P2 / COMPAT | `ZhurongRuntime.cs:347` 的特效距离少算官方 `ItemAgent_Gun.cs:1442` 的 +0.4 米再乘弹种与瞄准倍率，大弹瞄准约差 0.83 米。`ZhurongFlameFx.cs:611,796` 以中心射线裁整扇，且远端地火可早于伤害到达。 | 特效射程与官方同一算式（+0.4 米再乘弹种与瞄准倍率）；收墙溅火与落地余火等火头匀速推进到那里才冒；复核后每 0.02 秒把喷口、朝向、撞墙点记进环形缓冲（不分配），远端效果取火头飞到那里时的那次瞄准，停喷清空。中心射线截整扇保留：判定逐股精确，侧股真撞墙另有官方火焰弹转发体溅火；逐股截寿命要逐股发射器或粒子碰撞，开销换来的只是少数画面角落。守卫 `ZhurongFlameStreamGuard`；贴墙分配未采样。 |
| CR-2026-11-29-006 · Fixed · P2 / COMPAT | `ZhurongRuntime.cs:117,428` 只凭音效文件和方法可用就跳过官方声音。官方 FMOD 调用可以正常返回空句柄，此时自定义循环音未启动，官方声也被压掉。 | `VoicesShots` 先 `StartRoar()`，拿到非空句柄才静音官方枪声；文件缺失、声音坏掉、空句柄都退回官方枪声。官方 `TransToFire` 先 `PostShootSound` 后发 `OnShootEvent`，复核指出的首发顺序随之解决。守卫 `ZhurongWiringGuard` 006 段。 |
| CR-2026-11-29-007 · Fixed · P2 / COMPAT | `ZhurongMingQuest.cs:232,246` 与 `ZhurongBlueprint.cs:205,245,256` 在小明货架找不到时可每两秒全场扫描。卸载只清引用，仍活着的原版商店可能留下已撤销动态物品的条目。 | 补货记住小明那家商店：先在他自己的层级里找，找不到才全场按商人号找，每场景最多 5 次；卸载先 `Sync(false, null)` 摘条目再清引用。复核后加 `StockShop.ShowUI` 前置，小明的商店打开前先同步一次；`Busy` 时不改列表，要撤先藏（`Show = false`、库存 0）。守卫 `ZhurongWiringGuard` 007 段。 |
| CR-2026-11-29-008 · Fixed · P2 / COMPAT | `TidegateStory.cs:568` 扩展到整棵随身物品树之后，`TidegateWater.cs:120` 仍每 0.5 秒查。游泳且两件都没带时做两次完整遍历，每次分配列表与栈。 | `TidegateStory.CarriesEach` 一次遍历整棵随身物品树同时回答两件，两件都找到就提前退出、复用缓冲，`TidegateWater` 改调它。回归 `TidegateStoryTransactions`（新增嵌套树用例）、`TidegateWater` 等潮闸镇 12 项。 |
| CR-2026-11-29-009 · Fixed · P2 / COMPAT | `DailyReportService.cs:333,688,800` 代签可累计不限量里程碑，开报纸时同步逐件投递，逐件复制、序列化剩余欠奖和快递缓存，积压越多成本增长越快。投递失败时手动签到能把每日欠奖从 7 推到 8，存档解码仍为 8，隔离夹具复现（L2）。 | 亲手签到（`StagePendingMilestones(data, true)`）当天小礼一定入队，7 份上限只管代签；补寄按尝试次数算，每次打开最多试 12 件，投递全失败也只试 12 件，没轮到的下次接着寄；`DailyGiftMailboxFull` 提示删掉。复核指出的「手签当日小礼被永久跳过」「同帧试遍所有失败欠账」随之消失。回归 `ContentThirdReviewFixes`（MailboxCap / LimitedRedelivery 重写）、`DailyReportHostUI`。 |
| CR-2026-11-29-010 · Fixed · P2 / COMPAT | `AffinityManagerPersistenceAndDecay.cs:116` 的衰减仍经 `AffinityRuntimeHooks.cs:116` 发出可见扣分浮字。F3 将事件置空，无法覆盖真实 UI 链。 | 衰减扣分期间置静默标记（`silentChangeNpcId` / `IsSilentAffinityChange`），只挡浮字，同一事件照常刷新商店与配偶。回归 `NpcAuditFixes`。 |
| CR-2026-11-29-011 · Fixed · P2 / COMPAT | `NPCGiftSystem.cs:88,137,256,458` 让钻石戒指绕过周门槛却仍累计周额度，可显示 `3/2`，也可能提前用掉普通礼物名额。当天刚送满会提示明天来，即使明天仍在同一周。 | 戒指只受「同一天一次」限制，`RecordGiftGiven(..., false)` 不计周额度；周额度用完时换不说日子的 `gift_week_full` 台词，只有明天就换周时才说「明天再来」。回归 `NpcAuditFixes`、`BirthdayCakeGift`。 |
| CR-2026-11-29-012 · Fixed · P2 / COMPAT | `ArenaTrials.cs:473,494,525,537` 缓存的是尝试挂载的合成值。`RuntimeStatModifierTracker.cs:78` 遇到属性缺失或抛错会返回失败，原本下次置脏可重试，同物品和数值下新逻辑会跳过。原版自然出现的频率待实测。 | 复核后由「不成立」改判并修复：官方 `ReapplyModifier` 会当场补建缺的属性，七个元素系数里当时缺的记进掩码（玩家 `appliedPlayerMissingElements`、敌人 `AppliedFoeStats.MissingElements`），去重时任何一个出现了就照常重挂；缺的照旧不乘。守卫 `ArenaTrialsGuard`。默认角色能否触发待实机。 |
| CR-2026-11-29-013 · Fixed · P2 / COMPAT（Dev） | `F3GameplayValidationReviewFixes.cs:411,420` 从第 6 天开始运行，但把合成互动日设为当天减 20，导致第 6–19 天触发 `AffinityManager.cs:712` 的无有效互动早返并误判衰减。 | 合成的上次聊天日改为当天前 6 天（用例随星露谷式衰减改名 `AFFINITY_DECAY_GENTLE`）。第 6、19、20 天待 F3 实跑。 |
| CR-2026-11-29-014 · Fixed · P2 / SAFE | `wiki-site/docs/.vitepress/data/infobox.mts:281,288` 中英文速查仍显示每股 8 点、折翎兑换，当前为每股 10 点与小明任务。 | 两行速查改为每股 10 点、小明任务；Wiki 构建通过。 |

审查原文（登记时）：可直接裁减的代码包括无生产调用的 `BossRushParticleShape.Flame` 及遗种巢镜像枚举，还有好感列表未被调用的 `BuildRowStatus` 新分支。正式宿主 `OnGUI` 只去掉 Dev 转发，重铸沿用现有付款和 `RF_PITY_*` 进度格式。全量守卫 803 / 0，定向执行回归 12 / 0，另有 `AwenLootSweepRuntime`、`ContentThirdReviewFixes`、`DailyReportHostUI`、`ArenaHostRemainder`、`F3ValidationExecution` 通过。全量执行回归遇到 `EclipseBloomParticles` 的 Unity Editor 许可证客户端 IPC 阻塞。Windows 正式与 Dev 隔离真编译、DLL 标识检查、Wiki 隔离同步和构建及 80 项导航检查通过。游戏内运行、帧时间和 GC 待验。

裁减已做：删 `BossRushParticleShape.Flame` 与遗种巢镜像枚举里的同值项、好感列表未被调用的 `BuildRowStatus` 分支。原文提到的宿主 `OnGUI` 与重铸付款是对已有改动的核对结论，不需要再改。

### 本轮追加修复（COMPAT；下方为修复前记录）

- 002、007：工作台仅接管 500222。脱槽后仍保留原件，角色资产与解锁由既有协调器同批落盘。写入、回读、资产或物理保存失败时撤回候选、恢复缓存并归还原件；槽位和工作台归属变化也受校验。小明的货架只在 `StockShop.ShowUI` 同步，卸载等清理路径在忙碌时也撤下条目。`TidegateStoryTransactions` 含相应的故障、重试、重读和商店用例。
- 003–006：冷枪先显示共享轻量火流，后续将贴图生成、每张上传和各组粒子配置分帧完成。三段视觉扇区分别收墙，溅火由实际命中点驱动，地火、烟和火光按各自样本的飞行时序推进。换弹首发只同步刷新当前持枪的散射奖励；有效循环音句柄出现前保留官方枪声。守卫及隔离探针覆盖同步冷路径、横扫时序、空句柄及两种换弹方向。
- 001、008、012：尸体箱两种先后顺序都检查有效期，过期记录不挡当前事件，场景和卸载清表。潮闸镇同时查询防水袋与鸭蹼，保留根物品回边保护。出征令只补挂后来出现的属性，添加修饰后订阅者抛错时仍保留清理记录，避免重复叠加。`ArenaHostRemainder` 和潮闸镇夹具覆盖这几种边界。
- 009–011、013、014：日报每次最多尝试 12 件，失败也占预算，同槽下一轮继续检查后续欠账。手签保留并先试当天两类奖励，提示分别按真实寄出结果更新。好感衰减先记账再通知，同时保留嵌套普通通知与旧 `CanGiftToday` 入口。F3 使用有效互动日，Wiki 速查已同步。旧存档格式和 TypeID 保留。
- 最终验证：真实 Windows 正式／Dev 隔离编译与 DLL 标识通过。全量 804 条守卫中的旧日报断言更新后通过，新增断言均按隔离变异验证。定向回归 13 / 0，`AuditModeLifecycle` 更新宿主替身后通过。全量执行回归合计 171 / 174，剩余 `EclipseBloomParticles`、`FieldAdventureVisuals` 为 Unity 许可证 IPC 失败，`TidegateExportOrigin` 为本地回环权限 `WinError 10013`，单跑仍失败。Wiki 构建、80 项导航与 246 条手测覆盖结构通过。游戏内 L3 待验。

### 同日复核旧快照（L1/L2，当时蓝图仍为发版阻塞）

- 001 核心闭环：已按源 Item 精确配对，取消附近搜箱。待配对在验过期前接受同一源，最近记录与待配对尚无场景／卸载清理。003 同步整套贴图计算已移除，首发可先于贴图就绪，上传与粒子建层仍待实机采样。008 已一次遍历，两个早期编译红项在工作区补齐夹具后重跑均通过。
- 002 仍 Open P1：`ZhurongAcquisitionPersistence.cs:55` 的 `Store` 丢掉 `RequestFlush` 返回结果，而 `ZhurongBlueprint.cs:342` 随后放行官方销毁。隔离链接生产存档链注入同槽写入异常，得到 `accepted=True, writable=False, unlockOnDisk=False`。成功路径中先保存新标记与旧资产快照，再由官方收蓝图，隔离快照也复现解锁且仍保留 500222。蓝图资产采集与解锁应共用小明任务已有事务。
- 004–007 部分完成：丧尸散射下一次 Tick 才重算，换弹后立刻开火仍可能使用旧增量。火焰射程口径已合并，中心射线裁整扇及横扫时提前出现远端效果仍在。声效首次空句柄前已经屏蔽官方枪声。小明搜商店已封顶，立即开店可能早于同步，忙碌时卸载仍会跳过撤条目。
- 009 部分完成：只数投递成功会在同一帧尝试所有失败欠账，隔离验证 39 笔可尝试 39 次。积压七份时手签会永久跳过当日小礼，隔离复现快递恢复后旧欠账归零但今日未寄，界面仍说压着七份。应保留手动签到权益并限制尝试量，或沿现有生命周期分帧续投。
- 010、011、013、014 已核对生产调用或展示入口。012 本轮只改注释，官方确实先挂 Modifier 再通知，异常不能一律盲重试。官方装备也能原地补建缺失 Stat，同 Item 缓存在该情况仍会跳过，默认角色实机能否触发待确认。游戏内验收仍待完成。
- 验证：全量守卫先过 803 条，唯一红项是尸体箱源文件超行数预算。拆分为 `BossRushCorpseLootboxPairing.cs` 后，文件预算、尸体箱配对和编译清单守卫均重跑通过。12 项定向执行回归通过（潮闸镇两项以夹具修正后重跑为准），正式与 Dev 隔离真编译、Wiki 构建与 80 项导航检查通过。

### 复核意见闭环（同日，L1/L2；首版，部分做法已被上方追加修复取代）

上一小节由另一位复核者写入，逐条对照现码核实均成立，已按表格第三列修完：001 过期次序与场景清理；002 改为与小明任务共用交付事务，蓝图仍为 L3 重点；004 同步重算；005 瞄准历史（中心射线截整扇按表中理由保留）；006 先起火吼再静音；007 开店前同步、忙碌先藏；009 手签不受上限、按尝试次数限量；012 缺失元素掩码。

首版验证（针对首版代码，不代表现码）：全量守卫 804 / 0，文档收尾后 changed-only 481 / 0；守卫改动均做反向验证（人为破坏转红、按字节还原）。执行回归通过：F3ValidationExecution、F3AutotestJudges、BirthdayCakeGift、DeathBroadcastIsolation、DeathWraithPersistence、JeffQuestFlow、丧尸 10 项、潮闸镇 12 项、DragonBreathZombieRuntime、ArenaHostRemainder、HostMapArenaOwners、LegacyArenaEntry、WavesArenaPresetWeight、AwenLootSweepRuntime、ContentThirdReviewFixes、DailyReportHostUI、NpcAuditFixes。Windows Dev 与正式真编译均退出 0，最后一次为正式构建，`Build/BossRush.dll` SHA-256 `fa72d6f24b2e6e03c1c641c6a0a844d2df18a7c3e2d844dda603c24e6f3961c8`，部署目标按字节核对一致，`BOSSRUSH_DEV_BUILD` 未设。Wiki `vitepress build` 通过。未启动游戏、未访问存档；L3 清单见 `FIX_TRACKER.md` 同日一节。

## 2026-11-28 性能审查：正式构建白跑的宿主 OnGUI、出征令全量重挂属性修饰（001–002 Fixed L1/L2；Dev 与正式真编译通过，L3 待 owner）

范围：owner 要全面找性能优化点，前提是功能不变、玩家体感不出来，重点出征令。其余看过但不改的项与理由见 FIX_TRACKER 同日节。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-28-001 · P3 / COMPAT · Fixed L1/L2 | 宿主 `ModBehaviour.OnGUI` 只转发三个都要 DevMode 的调试面板，正式构建里什么也不画；但组件定义了 OnGUI，Unity 每帧都要在所有场景对它跑 IMGUI 事件。 | 整段 `#if BOSSRUSH_DEV`；`ArchitectureStructureGuard` 钉住（反向 2 处转红）；正式 DLL 反射确认已无 `OnGUI`。 |
| CR-2026-11-28-002 · P3 / COMPAT · Fixed L1/L2 | `ArenaTrials` 每次置脏把玩家与每个敌人的战规修饰全摘再挂；开波收波、换天象、冰封进出、狂暴、护卫来去都对全体敌人整轮重挂，没变的也重新分配 Modifier、属性置脏两次。 | 先合成，同人、同角色 Item、逐字段相等就跳过（玩家照样夹血），快照随修饰一起丢；等价依据见 FIX_TRACKER；`ArenaTrialsGuard` [StatRefresh] 钉住（反向 4 处转红）。L3 见 [L3-PERF-01]。 |

## 2026-11-27 玩家反馈：重铸后再也出不了 Max（004–008 Fixed L1/L2；正式真编译通过，L3 待验）

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-27-004 · P2 / COMPAT · Fixed L1/L2 | 2026-11-25 下调后每次从预制体原值重抽，`新值 = 原值 + 方向 × 幅度 × 半宽`，上限正好是 `u^expo` 连续分布的端点。小数属性抽中上限的概率只有约万分之一（出厂 4.5 满投入也只有 0.37%）；上限是三位小数时（出厂 0.35 → 0.525、0.05 → 0.075）舍到两位只剩 0.52，幅度再大也够不着。读档夹到 150% 的旧满值装备一重铸就掉下来，再也出不了 Max，金色揭晓和 `UI/pop` 等于失效。Min 一侧对称。 | `ReforgeSystem.Reforge` 加顶档：幅度 ≥ `BOUND_SNAP_MAGNITUDE`（0.95）直接取上下限，这一支不舍入、不强行推开。默认投入（p≈0.5）每条约 2.5%、满投入约 8%，再乘倾向；只比普通结果多最多 2.5% 出厂值。`EntryAndReforgeCompatibility` 新增三类属性 × 小数三位上限 / 整数 / 0 值 / 护甲 / 后坐力下限 / 已在 Max 的旧装备 / 顶档以下普通结果；把阈值改成 1.01 后转红，报 `top band reaches Max on a 3-decimal cap: 0.52`。 |
| CR-2026-11-27-005 · P2 / COMPAT · Fixed L1/L2 | 详情对比里 Stat 两边都取 `stat.Value`，而重铸核心与快照都取 `BaseValue`。枪装了配件时 `Value` 带着配件修正：配件的加减被当成重铸差值标出来；满值属性被配件往回拉就不显示 Max，没到上限的属性被配件推过上限反而显示 Max。 | `SetupDetailsWithPrefabComparison` 预制体与玩家 Stat 都取 `BaseValue`；没洗动的 Stat 行照旧显示玩家这件的实际读数（含配件），只是不带差值。守卫断言两处 `= stat.BaseValue;`、无 `= stat.Value;`，改回一处即转红。 |
| CR-2026-11-27-006 · P3 / COMPAT · Fixed L1/L2 | 最终对比面板的差值阈值 `DIFF_THRESHOLD = 0.01` 等于结果舍入的一格：`0.06f - 0.05f` 只有 0.0099999，一格变化被当成没变；出厂 0.02 这类属性顶到上限 0.03 时整行不标，Max 也一起丢。 | 阈值改为 0.005（半格）；守卫要求 0 < 阈值 ≤ 0.005，改回 0.01 即转红。 |
| CR-2026-11-27-007 · P3 / COMPAT · Fixed L1/L2 | 005 修完后，括号差值与 Max / Min 按 `BaseValue`，行里的数字仍是官方 `Value`（`TryGetCurrentItemPropertyDisplayText` 与重铸后即时揭晓 `ShowPropertyChanges` 里 `Setup(selectedItem)` 写的文本）。枪装了 +5 的枪口、伤害洗到上限 45 时，整行显示「50 (↑15.00) Max」，数字和 Max 对不上，玩家会以为上限是 50。owner 要求重铸只看、只显示原始值。 | 两处 Stat 文本改按 `BaseValue` 写，即时揭晓与之后的刷新同口径，没洗动的 Stat 行也换成原始值；背包等官方详情不动。`GetItemValue` 在自身价值为 0 时先回退预制体价值，物品自身 `GetTotalRawValue()`（这时只剩配件价值）挪到最后。守卫断言 `stat.BaseValue.ToString(...)`、揭晓走 `TryGetCurrentItemPropertyDisplayText`、预制体价值先于自身总价；三处分别改回即转红。 |
| CR-2026-11-27-008 · P3 / COMPAT · Fixed L1/L2 | 发版前复审：`GetBeneficialValueDirection` 只认官方极性和两轴后坐力，Mod 自己的变量查不到极性按中性当成越高越好。飞行图腾的 `Flight_AccelerationTime`、`Flight_StartupStamina`、`Flight_FlightStaminaDrain`、`Flight_GlidingStaminaDrain` 是可重铸的 Float 变量，实际越低越好：倾向拉满会把体力消耗往高处推，007 的保底更会在 100 次内稳定把它推到最高并打金色 Max。这几个数只在物品详情里显示，飞行读的是 `FlightConfig.Instance`，不影响玩法，但玩家会以为越洗越差。 | `GetBeneficialValueDirection` 在查官方极性前把这四个键判为 -1（与后坐力同口径），倾向、保底、对比色与揭晓一起改向；`Flight_MaxUpwardSpeed` 等越高越好的不动。守卫按 `FlightConfig.VAR_*` 实值核对四个键都在查官方极性之前、最大向上速度不在其中；夹具断言四键为 -1、向上速度为 1。删掉一个键后守卫与夹具都转红，按字节还原。 |

实机清单（L3，未执行；没有启动游戏、没有读写存档）：

- `M_REFORGE_MAX_01`：拿一把出厂暴击率、散布这类小数属性的枪，投入拉满、倾向拉到最高连续重铸 30 次。应能看到某条属性显示金色 Max 并伴随 `UI/pop`，数值正好是详情页原值的 150%。不合格：30 次一次 Max 都没有，或显示 Max 的数值不是 150%。
- `M_REFORGE_MAX_02`：同一把枪装上会改散布或后坐力的配件后打开重铸页。没重铸过的行不应出现绿 / 红差值或 Max / Min；重铸后差值只等于这次洗出来的变化。不合格：未重铸的行带差值，或配件拆装前后 Max 标记出现 / 消失。
- `M_REFORGE_RAW_01`：枪装上会改伤害或后坐力的配件后打开重铸页，记下背包详情里的读数，再看重铸页同一行。重铸页的数字应是不含配件的原始值（与拆掉配件后背包里的读数一致），重铸后揭晓的那一下与停稳后的数字相同。不合格：重铸页数字含配件，或揭晓时先闪一个含配件的数字。
- `M_REFORGE_MAX_03`：后坐力类属性倾向拉满重铸，出现 Min 时为金色、数值正好是原值的 50%；伤害出现 Min 时为灰色。不合格：颜色反了。

## 2026-11-27 出征令战规复审：F3 用例过期、血债白扣药、内容首领词缀不足（001–003 Fixed L1/L2；Dev 与正式真编译通过，L3 待 owner）

范围：owner 要求审出征令改动「词条够不够有趣多变、是否都实装、效果好不好」。逐档对照 `ArenaTrialsTuning.ProfileFor`、Sky / Curses / Hazards / Affixes / FireRing 各部件、悬赏令文案与 Wiki，四档战规都有生产代码落地；下面三条成立，owner 原话「登记并全修」。共用证据：Dev 与正式真编译均 0 错 0 警告；正式 `Build\BossRush.dll` 与游戏目录 SHA-256 同为 `CAAB5CF7…582C`，`check_dll_identifiers --expect absent` 两份 PASS；`ArenaHostRemainder`、`LegacyArenaEntry` 隔离回归 PASS；守卫与反向验证见 FIX_TRACKER 同日节；未进游戏，未读写玩家存档。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-27-001 · P2 / COMPAT（只在 Dev 构建） · Fixed L1/L2 | 2026-11-25 战规机制化后，困难 / 噩梦不再借变异词条（`ForcedMutatorIds` 只剩轻松的「妙手回春」），F3 仍按旧口径断言：`ARENA_EXPEDITION_TUNING` 要战规条数 {3,0,5,8}、除标准外都有强制词条；`ARENA_EXPEDITION_ORDER` 要场上恰好是三条困难战帖词条。owner 跑 F3 会得到 `forced_Hard`、`writ_mutators_missing` 这类假红，天象、诅咒、天灾、词缀、血债一项都没核。 | 条数改 {3,0,6,10}，强制词条只认轻松；新增逐档战规开关核对 `WishTrialProfileMismatch`，词缀抽取核对 `WishAffixRollMismatch`（40 轮 × 1–4 条 × 有无预设，直接跑生产 `RollInto`），两个血债补丁是否装上 `DescribeWishPrefix`；困难一局改核「不抽变异词条、战规对象在、有天象和诅咒、首领名牌带词缀前缀、额外掉落 1 件」；清理用例加「战规对象已自毁」。判定函数原样挪到新文件 `DebugAndTools/F3GameplayValidationExpeditionTrials.cs`（`LargeFileBudgetGuard` 1200 行），已登记编译清单。Dev 真编译通过；F3 实跑待 owner。 |
| CR-2026-11-27-002 · P1 / COMPAT · Fixed L1/L2 | 噩梦「血债」只拦 `Health.AddHealth`。官方 `Drug.CanBeUsed` 只看生命是否未满，`CA_UseItem.OnFinish` 先 `item.Use` 再扣堆叠 / 耐久，所以血债下吃回血药读条照走、药照扣、一滴血不回，白丢一管药。断补只在封禁窗口里挡用药，挡不住这条。 | `ArenaTrialsBloodDebtDrugPatch` 前置 `Drug.CanBeUsed`：战规在、主玩家、血债正挡回血、`healValue > 0` 时判不可用，官方 `UseItem` 因此不起读条、不扣药；不回血的止血药与同件上的其它效果不受影响。`ArenaTrialsBloodDebtUseNoticePatch` 前置 `CharacterMainControl.UseItem`：只在「整件因此不可用、且含回血药」时改推「血债未清，伤药不灵」（1.2 秒节流）并截断，不与官方「无法使用」叠出。`ArenaTrialsGuard` 补补丁目标与门控断言。 |
| CR-2026-11-27-003 · P2 / COMPAT · Fixed L1/L2 | 内容首领（龙裔、龙皇、女巫、冠军之影、蚀日花冠）没有可复制的预设，只能挂身法 / 死相两类；旧 `Roll` 在「不同类」档位只取 `min(条数, 类数)`，噩梦本该 3 条（压轴 4 条）实际只挂 2 条，额外掉落也从 2 件变成 1 件。悬赏令与 Wiki 写「压轴四类各一条」，内容首领做不到。 | 抽取提成静态 `RollInto`：先每类取一条，条数不够再在已取的类里补同类另一条；内容首领 3 条 = 两类各一再补一条，4 条 = 两类全挂；普通首领结果不变。悬赏令改为「每只首领带 3 条词缀，压轴带 4 条」（数字取自 `NightmareTrials`）；Wiki 中英源与站点生成页同步，并写明内容首领的补法。 |

L3：见 FIX_TRACKER 同日节 [L3-TRIALS-01]～[L3-TRIALS-04]。

## 2026-11-26 外部复审第二轮：启动半途失败、迟到激活漏救、重建期间换档、Harmony 备用副本（005–008 Fixed L1/L2；正式真编译通过，L3 待 owner）

范围：对 f32a1bd4 的外部复审（对方对真实入口注入故障、做隔离测试，未改仓库、未进游戏），四条逐条对照代码与官方 IL 核实成立。共用证据：去掉 `BOSSRUSH_DEV_BUILD` 的正式真编译 0 错 0 警告；`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `9C2236AE…4470`；`check_dll_identifiers --expect absent` 两份 PASS；全量守卫 800 PASS；相关 22 个隔离执行回归 PASS；未进游戏，未读写玩家存档。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-26-005 · P1 / COMPAT · Fixed L1/L2 | 宿主启动只隔离了一半：`RegisterRuntimeModules` 抛错时 `Instance` 已设，后面各阶段与启动自检都不跑；`StartIntegrationRuntime` 抛错时全部模块的 OnStart 被跳过，而自检早在 Awake 末尾写了 `failed=none`。表现为管理器显示已加载、进游戏像没加载。玩家说重新开关就恢复，这与 Harmony 永久缓存那条路径（开关救不回）不符，更像这一条（推断，待 Player.log）。 | 模块登记与集成启动各自单行隔离（`register-modules` / `integration-start`），模块 OnStart 照常分发（宿主逐个模块 try）；启动自检改由 `CompleteStart` 在 Start 末尾打印，覆盖全程。`HostStartupIsolationGuard` 增探针；`CustomBossArenaPresetAwakeRegistrationGuard` 的 `[HostStartOrder]` 按新写法精确比较，「先装配置、再分发 OnStart」不变；`HostDestroyOwnership` 夹具抽取真实 Start，加模块登记抛错、集成启动抛错两例；把生产改回旧写法（两处去隔离、去掉 CompleteStart）三种都转红。宿主 +1 行，partial 预算 19658/19659。 |
| CR-2026-11-26-006 · P1 / COMPAT · Fixed L1/L2 | 迟到激活漏救：官方 `LevelManager.CreateMainCharacterAsync` 先 await `LoadOrCreateCharacterItemInstance`、再 await `CharacterCreator.CreateCharacter`、最后才写 `mainCharacter`（ikdasm 核对 `TeamSoda.Duckov.Core.dll`）。本 Mod 在这几帧里激活：读档失败发生在补丁装上前，没有记号；`BeginAwake` 又以 `MainCharacter != null` 判迟到，抢救 0 次，主武器槽仍空。反馈玩家是否命中未证实。 | 激活时 `LevelManager.Instance` 非空（关卡场景在加载或已加载）即算迟到，抢救照旧等关卡初始化完成再动手；主菜单激活不受影响。新夹具 `EquipmentRescueTiming` 执行生产 `BossRushStartupGuard` 与 `BossRushEquipmentRescue` 复现：判定改回旧写法时红在「生成主角期间激活必须抢救一次」；主菜单激活后正常读档不读存档、不扫场景、不重建。 |
| CR-2026-11-26-007 · P1 / COMPAT · Fixed L1/L2 | 重建期间换档：`RescueMainCharacterAsync` 在 await `InstantiateAsync` 之后只核对宿主与代次，换了存档槽或关卡后仍调当前角色的背包 / 仓库接口，旧档装备进了新档。实际撞上的机会小（换档要先回主菜单），后果是跨档复制。 | 重建前记下存档槽、关卡、主角、角色物品；完成后全部一致且原父物品还在才放，否则销毁重建品、整轮作废、旧孤儿不动（`SameContext`）。孤儿扫描改为 `FindObjectsByType`（含未激活、不排序），不再连同物品预制体资源遍历。`EquipmentRescueEvidenceGuard` 增 5 个探针（共 18）；`EquipmentRescueTiming` 覆盖换槽换关卡、只换槽、都没变三例；去掉核对、去掉存档槽一项、扫描不含未激活对象，三种改法都红在预期断言。 |
| CR-2026-11-26-008 · P2 / COMPAT · Fixed L1/L2 | 首选 Harmony 副本坏了不改试备用：`FindHarmonyCopy` 只要前置目录有这个文件就选它、不验文件头，`EnsureHarmonyLoaded` 只 LoadFrom 一次。 | `FindHarmonyCopies` 只收文件头读得出 0Harmony 身份的文件，前置第一、其余按版本从高到低；`EnsureHarmonyLoaded` 逐个 LoadFrom，抛错换下一份，自检写明跳过了哪份。Unity 2022.3 的 Mono 对真实 `0Harmony.dll` 跑六种目录布局：前置完好、前置截断 + 备用完好、前置不是程序集 + 备用完好、只有备用都载入可用的 Harmony；只有损坏前置、全无时报 `missing`。上一版在后两种「前置坏 + 备用好」里报 `BadImageFormatException`、Harmony 未载入。实测的截断和节表翻转都让文件头读取也失败，逐个重试是第二道兜底，这条分支只有守卫覆盖。`HostStartupIsolationGuard` 共 22 个探针。 |

L3：`M_STARTUP_SELFCHECK_01` 不变，那一行现在在 Start 末尾打印，`failed=` 可能出现 `register-modules` 或 `integration-start`。迟到激活的那几帧人工难以复现，由 `EquipmentRescueTiming` 夹具覆盖；`M_EQUIP_RESCUE_01` 照旧。

## 2026-11-26 玩家反馈：重进加载不出来、Mod 装备消失；「云上的坐标」交不了（001–004 Fixed L1/L2；正式真编译通过，L3 待 owner）

范围：两条玩家反馈，外加一份外部审查意见（对方未改仓库、未进游戏）。全节共用证据：去掉 `BOSSRUSH_DEV_BUILD` 的正式真编译 0 错 0 警告；`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `F4AB0362…653E`；`check_dll_identifiers --expect absent` 两份 PASS；全量守卫 800 PASS；相关 20 个隔离执行回归 PASS；未进游戏，未读写玩家存档。玩家侧没有冷启动失败那次的 Player.log，问题 1 具体走的哪条路径仍未证实，下面是已证实的代码缺陷。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-26-001 · P1 / COMPAT · Fixed L1/L2 | 天空岛「云上的坐标」等交付：`TryDeliverQuest` 在 `EconomyManager.Add` 之后要求余额恰好 `+money`。官方 Add 先改余额、再同步派发 `OnMoneyChanged`，别的订阅者（其它 Mod、收益倍率补丁）在通知里再改一次钱，净变化对不上就判失败：不记账、不上闩，钱却已到账，提示「奖金这会儿发不出去」，玩家每点一次再到账一笔。成就奖金同病。 | 新增 `Common/Infrastructure/BossRushMoneyTransfer.cs`：官方返回 true，或这次调用里余额（扣钱时连同背包现金）确实变了，都算到账。天空岛到账即上闩；排队失败时退款成功才撤闩，两种提示分开写；存档不可写时显示存档状态。成就奖金、征程章节与引导奖金、鸭王杯押注同一口径，鸭王杯原有的「Pay 返回 false 但已扣」用例仍通过。`SkyIslandStory` 夹具加了替身 `AfterAdd` 和两条用例，把天空岛、成就的判定改回「恰好 +奖金」时都红在预期断言上。新守卫 `MoneyDeliveryNetDeltaGuard` 扫全部编译源（9 个变异探针）；征程三份守卫的锚点随调用同步，不变式不变，变异后转红。 |
| CR-2026-11-26-002 · P1 / COMPAT · Fixed L1/L2 | 读档时 Mod 装备没注册上：官方 `ItemTreeData.InstantiateAsync` 造 `FallbackItem_<id>` 空壳，又丢弃 `Slot.Plug` 的返回值（ikdasm 核对 IL），空壳插不进装备槽就成了孤儿。官方下次 `SaveMainCharacter` 只写挂在身上的东西，装备连同配件、背包内容一起丢失；外部审查在隔离环境复现了同一路径。两种触发：Mod 激活晚于读档（创意工坊要等 Steam 回调）；读档时某件注册失败。 | 新增 `Integration/BossRushEquipmentRescue.cs`，只在上述两种情况各跑一次：读还没被覆盖的 `Item/MainCharacterItemData`，按槽位对照；必须有同 TypeID 的空壳孤儿作证据。从记录重建整棵子树，插回原槽或背包；仍是空壳的进仓库原样保住，下次资源就绪即恢复。旧孤儿销毁，不直接写存档。`NeedsFallback` 交出空壳前记一笔。新守卫 `EquipmentRescueEvidenceGuard`（13 个探针，另对照反编译源的存档键与空壳命名）；`DynamicItemInitialization` 夹具断言「注册成功不记、持续缺失记一笔」。抢救流程本身没在游戏里跑过，L3。 |
| CR-2026-11-26-003 · P1 / COMPAT · Fixed L1/L2 | 宿主 Awake 没有隔离：任一初始化段抛错（含 JIT 时程序集缺失）都会中断后面所有阶段。本 Mod 先于前置 HarmonyLib 激活时，Mono 6.13 会把 0Harmony 引用永久记为缺失（同日用 Unity 2022.3 的 Mono 实测，之后再加载、再开关本 Mod 都救不回来）。正式构建里也没有任何启动诊断（DevLog 整条消失），玩家日志无从定位。 | 新增 `Common/Lifecycle/BossRushStartupGuard.cs`（不引用 HarmonyLib）。Awake 第一步预加载 0Harmony：前置目录优先，前置不在时用已安装 Mod 里版本最高的副本。五个初始化段各自单行 try/catch，记下失败阶段；补丁层失败时退回同步登记全部 Mod 物品。正式构建输出一行启动自检：目录、场景、是否迟到激活、Harmony 来源、关键补丁已核 / 总数、失败阶段。新守卫 `HostStartupIsolationGuard`（15 个探针）；`HostDestroyOwnership` 夹具执行真实 Awake，覆盖阶段顺序和三种阶段抛错。宿主 +9/−6 行，在 partial 预算内。 |
| CR-2026-11-26-004 · P3 / OPERATIONAL · Fixed L1/L2 | `compile_official.bat` 把前置 HarmonyLib 的创意工坊 ID 写成 3588386576，工坊页标注的必需前置是 3589088839。本机两份 `0Harmony.dll` SHA-256 相同，编译产物不受影响，但注释和路径会误导人。 | 改为 3589088839（保持 CRLF 和 ASCII 注释）；`HostStartupIsolationGuard` 核对它与 `BossRushStartupGuard` 里的常量一致。五份 Harmony 类夹具 `run.py` 的本机默认路径仍指 3588386576（同一份 DLL），未改。 |

挡不住的情况：读档时本 Mod 根本没在运行，玩家随后撤离或切场景，官方就已经把没有这件装备的角色写回存档，Mod 内补救不了。给玩家的建议：进游戏看到「Mod 变更」提示时点取消，等 Mod 加载完再继续，并保留 Player.log；已经丢的装备可用官方存档备份恢复。要证实问题 1 的真实原因，需要玩家冷启动失败那次的 Player.log（看启动自检那一行）；问题 2 需要第一次失败前后的余额，核对是否有别的 Mod 改钱。

L3 清单（owner）：
- `M_STARTUP_SELFCHECK_01`：正式构建进主菜单，在 Player.log 里搜 `[BossRush] 启动自检`。合格：只有一行，`harmony=loaded:` 或 `preloaded:`，`patches=N/N`，`failed=none`。不合格：没有这一行、`harmony=missing`、patches 两个数不等，或 failed 不是 none。
- `M_EQUIP_RESCUE_01`（用测试档）：身上装 Mod 武器（带配件）进基地后退到桌面；在 Mod 管理器里关掉 BossRush，进档后不撤离、不切场景，直接退到主菜单；重新打开 BossRush 再进档。合格：Player.log 有 `[BossRush] 装备抢救` 且 restored≥1，武器回到原槽，配件和耐久不变，右上角提示「已经放回」；撤离后再读档，武器仍在。不合格：武器没回来、多出一份，或仓库里多出问号空壳。
- `M_SKY_DELIVERY_01`：天空岛序章「云上的坐标」拿到航向仪后交付。合格：一次就成功，任务变成已完成，余额增加 5000（同时装了收益倍率类 Mod 时增加量可以不同）；再点不会再给钱。不合格：提示「奖金这会儿发不出去」，或每点一次钱多一笔。

## 2026-11-25 owner 成就页截图 + 水墨 UI 复核（022–038 Fixed L1/L2，014 复开并改正；C4、C8 不成立；正式真编译通过，L3 待 owner）

范围：owner 实机截图（成就页卡片左侧图标被切、右侧「已授」印与「√ 已领取」被切、统计栏一截金色胶囊浮着、卡与卡之间两道金线），加上随后三路只读复核（A / B / C 组）对 `1f24eec0` 全部水墨界面的排查。截图问题由像素几何与代码互证（图标露出约 27/54，正好左移 50）；其余由代码与坐标计算确认。证据（全节共用）：去掉 `BOSSRUSH_DEV_BUILD` 的正式真编译 0 错 0 警告，`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `DF819996…0242`，两份 `check_dll_identifiers --expect absent` PASS；全量守卫 797 PASS；相关 17 个隔离执行回归 PASS；未进游戏。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-25-022 · P1 / COMPAT · Fixed L1/L2 | 手搭的 ScrollRect 内容节点 `new GameObject` + `AddComponent<RectTransform>()` 默认 sizeDelta 100×100，横向拉伸锚点下比视口宽 100、左右各溢出 50：成就页图标被切一半，右侧印章与「√ 已领取」被切；卡片左右墨笔边被视口遮罩裁掉，只剩上下两道横线，卡与卡之间看着是两道金线。Boss 池列表、图鉴列表同病。 | `AchievementView`、`BossFilter`（`bossPoolContent`）、`CodexView` 内容节点 `sizeDelta = Vector2.zero`，高度仍交给 ContentSizeFitter。新增 `RectTransformDefaultSizeGuard`：新建物体上取到的 RectTransform 若锚点拉伸某一轴、之后 60 行内既不设 sizeDelta 也不设 offset 就报红，无白名单；删掉成就页那一行转红于 `AchievementView.cs:413`，按字节还原后 SHA-256 一致，Boss 池与图鉴的内存探针同样转红。 |
| CR-2026-11-25-023 · P2 / COMPAT · Fixed L1/L2 | 进度底槽用 `Disabled` / `Surface` / `Header`，压在水墨深色面板上看不见，只剩一截填充，像一条浮着的金色胶囊（截图统计栏）。同样的底槽在成就条目、图鉴、收藏册、遗种巢、共享滑条、共享滚动条、Mode H 诊断条。 | 底槽统一改淡金 `Divider`：`AchievementView`、`AchievementEntryUI`、`CodexView`、`CollectionBookView`、`PetNestUILayout`、`BossRushUISlider`、`BossRushUI.ConfigureScrollRect` 滚动条槽、`ModeHUI` 诊断条。填充保持实心胶囊（试过横笔填充：右端收尖飞白，满格也像没满，已退回）。 |
| CR-2026-11-25-024 · P2 / COMPAT · Fixed L1/L2 | 2–4 像素高的细条用横笔贴图做填充：贴图 512×64 无 mipmap、双线性采样，缩到这么细只采到一两行纹素，落在飞白缝里就断成虚线，换分辨率还会闪；节拍器指针同样。 | 细条填充改 `BossRushUI.GetSolidSprite()`：Mode H 钟窗口与选手详情、遗种巢伴宠经验、随机事件进度、Mode G HUD；节拍器指针改 `SolidBar`。 |
| CR-2026-11-25-025 · P3 / COMPAT · Fixed L1/L2（014 复开） | CR-014 的修法不对：标题上移 16 后金笔在 275–283，仍低于卡顶 285，被后建的卡片整条盖住。 | 卡片改 224 见方、中心 y 152：卡顶 264，金笔（约 274–282）在卡顶之上；卡底 40 仍高于滚动名文本框顶 39。 |
| CR-2026-11-25-026 · P3 / COMPAT · Fixed L1/L2 | 远征总结卷轴换成深色纸后，深木色的轴身既贴不上纸边也压不出墨底，只剩两头铜帽浮着；翻牌正面长名字一路排到右上角，压住结果印。 | 总结卷轴上下轴身换古铜（`RodWood` 与 `RodCap` 之间取 0.55）；名字框右侧让出 60、单行自动缩字 16–24、省略号兜底。 |
| CR-2026-11-25-027 · P3 / COMPAT · Fixed L1/L2 | 天空岛 HUD 卡片的水墨强调竖条贴在 x 3–8，压在卡片墨笔边与蚀边上。 | 水墨分支把竖条挪到 x 9–14（中心 11.5），与共享 `CreateCard` 同位，文字列左缘 18.5 不受影响。 |
| CR-2026-11-25-028 · P3 / COMPAT · Fixed L1/L2 | 丧尸投资页标题金笔 360 宽、居中锚顶，落在左对齐标题的右侧，右段伸到余额列下面。 | 金笔改 240 宽、左锚、左端对齐标题字左缘（x 28），止于余额列之前。 |
| CR-2026-11-25-029 · P2 / COMPAT · Fixed L1/L2 | `StampSeal` 震动取 `shake.anchoredPosition` 当原点、结束时写回：入场动画还在推进时落印（Mode G 契约卡开场即点），取到的是半路位置，卡片永久停在那里；Steam 成就弹窗每帧由 `UpdateAllPopups` 写位置，震动写回的旧原点让弹窗跳一帧。 | 新增 `BossRushUIEntranceAnimation.IsPlaying`，入场没走完就不震；Steam 弹窗落印不再传震动目标。 |
| CR-2026-11-25-030 · P2 / COMPAT · Fixed L1/L2 | 冒险家日志切篇时按旧金笔的 `anchoredPosition` 当新笔中心，可 `PlayBrushWrite` 已把旧笔改成左端轴心、x 为左端坐标：每切一篇左移半笔长 270，第四篇起整笔被遮罩裁掉。英文标题收窄金笔时只改遮罩不改内层笔身，右端写不到头；卷首分类名两侧朱笔固定 ±124，英文长分类名被压住字头字尾。 | 标题金笔位置取常量 `ArticleTitleStrokePos`，建笔与重建共用；`FitEnglishBrushTitle` 同步内层 `Brush` 宽度；新增 `LayoutKickerStrokes`，按分类名实际字宽让位（最窄仍是原来的 ±92 内端），换文字后调用，拆除时清引用。 |
| CR-2026-11-25-031 · P3 / COMPAT · Fixed L1/L2 | 日志插图灯箱遮罩用 `CreateButton(..., interactable: false)` 建：不挂 onClick，点暗处关不掉；还被套了按钮墨笔边，整屏四边多一圈金线。 | 遮罩改成纯色铺满 Image + 无过渡 Button，点暗处关闭，关掉 Unity 导航。 |
| CR-2026-11-25-032 · P3 / COMPAT · Fixed L1/L2 | 许愿台首次打开时面板还没排版（高 0、标题框默认 200×50）就放墨：墨晕被跳过，标题金笔按折行前的旧框量宽和高，落在标题下方约 23 像素。 | `OnOpen` 先 `AdjustPanelForResolution()` 再 `PlayWishInkOpen()`。 |
| CR-2026-11-25-033 · P3 / COMPAT · Fixed L1/L2 | 许愿揭晓墨环固定在 (0, 36)，而停靠点带 ±0.3 格宽的随机偏移，墨环左右偏几十像素、还往上偏 36。 | 墨环中心取中奖柔光的实际 `anchoredPosition`（柔光已按轮带偏移 + 格子偏移对位）。 |
| CR-2026-11-25-034 · P2 / COMPAT · Fixed L1/L2 | 邸报 issue / deadline / tip 三张图标是给浅色纸画的深色线稿（PIL 实测深色像素 88% / 84% / 63%），摆在水墨暗纸 `PaperBase` 上几乎看不见。 | 只给这三张图在身后垫一片浅宣纸墨晕（图标 1.45 倍、α 0.86），其余浅色图标不动、贴图不改。重画浅色版属美术后续。 |
| CR-2026-11-25-035 · P3 / COMPAT · Fixed L1/L2 | `CreateSeal` 的英文字号是印宽×0.24，自动缩字下限却写死 9：36–40 像素的英文印（图鉴 SLAIN、成就 DONE、弹窗 RARE / FEAT）下限高于上限缩不下去，再被 `CreateText` 默认左右 4 像素边距挤掉，省略号截成「SL…」。 | 印章文字边距归零；自动缩字下限不超过上限，英文最低可到 7。 |
| CR-2026-11-25-036 · P3 / COMPAT · Fixed L1/L2 | 邸报签到「阅」印 30 像素、中心落在格内 (−12, −12)，左半压住 18 号粗体天号右侧；面板开着跨期时旧印不收，空格上还盖着上一期的「阅」。 | 印改 24 像素、斜钤右上角 (−8, −8)，出格 4 像素落在 10 像素格缝里；`RefreshSignInGrid` 对未签格收走旧印。 |
| CR-2026-11-25-037 · P3 / COMPAT · Fixed L1/L2 | 竖笔贴图上下九宫边共 168 像素，图鉴里程碑刻度与变异词条行强调笔按倍率 3 算边高 56，超过 16–24 像素的实际高度，首尾整体压扁。 | 两处倍率改按宽度换算（64/4、64/5），与 `CreateVerticalBrushStroke` 同口径。 |
| CR-2026-11-25-038 · P3 / COMPAT · Fixed L1/L2 | Boss 池列表行底 `SurfaceRaised` 压在 `Surface` 面板上只差约 1.1:1，又没有边，几十行连成一片分不出边界。 | 行底补一道卡片档细边（`Stroke` 压到 α 0.3），描边子物体 ignoreLayout，不进行内 HLG；开关行三态只作用在行底，不影响细边。 |

复核里不成立的两条：C4「远征总结印压住第 N 行」——远征最多 4 队、总结最多 6 行，印下沿够不到；C8「遗种巢满格改 Success 色变暗」——`Success` 是设计口径的完成色，在卡底上约 2.5:1 仍可辨，不改。

## 2026-11-25 水墨 UI 改动审查（62b03a57 + 未提交工作区；002、004–021 Fixed L1/L2，003 撤回；正式真编译通过，L3 待 owner）

范围：已提交 `62b03a57` 的共享水墨库与调用方，加上未提交的冒险家日志墨卷 / 插图、各集成界面、模式 HUD 与面板。002 由 owner 截图与代码坐标互证；003 已对照本机游戏 Mod 目录逐文件核对；其余由代码与坐标计算确认。审查时另一会话正在同一工作区写这些文件，未改代码。

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-25-002 · P1 / COMPAT · Fixed L1/L2 | 冒险家日志每一篇的正文都左右甩出纸面：左栏被卷轴遮罩切掉开头，右栏越过右边，底行压到页脚线；插图卡在原位。正文 TMP 是 `Page_Article_*`（已在 ±222, −27）的子物体，`ApplyColumnBox` 又写入同一组坐标，实际落在 ±444, −54。 | `WikiUIManager_InkView.cs` `CreateArticleColumn` 把正文 TMP 直接挂到 `pagesGroup`、按栏中心定位；`WikiUIManager.cs` 分页右栏只同步 `sizeDelta`，不再抄左栏偏移。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-003 · P2 / OPERATIONAL · Withdrawn（误报） | 插图清单引用的 `Assets/wiki_diagrams`（5）、`Assets/ui/Codex`（12）、`Assets/ui/ModeG`、`Assets/ui/ModeH`（各 1）没有部署规则，本机游戏目录 19 张全缺；`ResolveAssets` 静默跳过，天空岛 / 潮闸镇 / 末班编组站 / 蚀日花冠 / Mode G 战术图在游戏里不出现。`WikiImageAssetGuard` 只查网页端。 | 撤回：19 张插图都在已部署的 `production_icons` 包里（UnityPy 列包 0 缺，包与游戏目录 SHA-256 一致）；正式构建 `ModSprites.Get` 按原路径先取包、包在时不读散图，审查只查了散图目录。仍给 `WikiImageAssetGuard` 加判据 5（插图路径必须登记 `tools/production_icon_manifest.json`），反向验证转红后按字节还原。 |
| CR-2026-11-25-004 · P2 / COMPAT · Fixed L1/L2 | `CreateButton` 先由主题挂上按钮档墨笔边（ppu 240），`StyleInkButton` 复用同一节点只把 ppum 改成 2.4，边宽从约 16.7 缩到约 6.9 单位：日志目录卡、出征令、邸报、确认框、成就页的墨笔边成了细丝，选中金边几乎看不见。 | `BossRushInkSkin.AddInkFrame` 复用分支换回 `GetFrameSprite()`、Sliced、不填中心，墨笔边恢复原宽。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-005 · P2 / COMPAT · Fixed L1/L2 | 水墨主题下 Stroke 与 Accent 同为鎏金，只差 alpha（0.70 / 1.0），在 SurfaceRaised 上约 1.35:1：遗种巢当前崽、Mode H 选卡、许愿台输入焦点的选中与未选中分不出。 | 选中 / 焦点描边改用 UI 共识的 `WarningText`：`PetNestUIMotion`、`ModeHUIPageParts`（悬停时选中卡保持）、`WishFountainUI_Feel` 输入框。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-006 · P2 / COMPAT · Fixed L1/L2 | 许愿成功后「愿成」印章、余烬粒子挂在带 `VerticalLayoutGroup` + `ContentSizeFitter` 的面板下且没设 `ignoreLayout`，被当成布局行：面板末尾多出整宽金条，粒子每颗占一行；粒子场 `startBurning=true` 不熄，复用面板后每次打开都冒。 | `CreateSeal`、`SpawnRing`、余烬 `SpawnMote` 创建时自带 `LayoutElement.ignoreLayout`；许愿台余烬场改为只爆一次、不常燃。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-007 · P2 / COMPAT · Fixed L1/L2 | 许愿台打开时同一帧调两次 `AddLeftOrAlignedStroke`，第二次 `Find` 到待销毁的旧笔，第一次新建的笔永不删除：每开一次标题下多一道金笔并泄漏对象。 | `AddLeftOrAlignedStroke` 循环找旧笔，先 `SetParent(null,false)` 再销毁；`RefreshLocalizedTexts` 只在面板开着时重画金笔。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-008 · P2 / COMPAT · Fixed L1/L2 | 宿命回响入场页、弃局页、战报的标题金笔锚在面板中心，却按「从顶边往下」的 cursor 定位，落到面板中段横穿说明或契约卡（入场页约低 350 像素）。 | 入场页、弃局页、战报的 `TitleBrush` 改 `anchorMin = anchorMax = (0.5, 1)`，与顶边 cursor 一致。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-009 · P2 / COMPAT · Fixed L1/L2 | 装填节拍器判定窗口创建时宽 0 高 4，被判成竖条选了竖笔贴图；运行时拉成横条后两端约 22% 是软边，金色判定区看着比实际窄且边界模糊，影响按键时机。 | 判定窗口改用纯色硬边条（`SolidBar`，空贴图 Image），不再按尺寸猜朝向选墨笔。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-010 · P3 / COMPAT · Fixed L1/L2 | 带 `RectMask2D` 的墨笔旋转 90° 后，裁剪框按世界角点 [0]/[2] 算出负宽，整条被剔除：日志书缝、左栏典籍 / 篇目竖分隔线、许愿抽奖指针主线不显示（截图里纸面中间确实没有书缝）。 | 新增 `BossRushInkSkin.CreateVerticalBrushStroke`（普通 Image + 竖笔贴图）；书缝、左栏竖分隔、抽奖指针主线改用它，不再把遮罩笔转 90°。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-011 · P3 / COMPAT · Fixed L1/L2 | 打开面板时墨晕叠两层（峰值约 0.75），第一层按排版前尺寸画；`ImageViewerUI` 的 imageFrame 是拉伸锚点，墨晕被算成「父尺寸 + 1.22 倍」，成了全屏暗斑。 | 删掉 Mode G 入场 / 弃局、战报、Mode H 恢复页、Codex 详情的显式 `SpawnOpenBloom`，`PlayInkSurfaceOpen` 也不再另放；`SpawnOpenBloom` 固定中心锚点、按面板实际矩形定位（拉伸的看图器框不再成全屏暗斑）。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-012 · P3 / COMPAT · Fixed L1/L2 | `SpawnRing` 拿印章的 `anchoredPosition` 当中心锚点坐标，印章改成角锚点后墨环炸在卡片中部（成就领取、Steam 弹窗、邸报、宿命回响选中印与战报印）。 | 新增 `BossRushInkSkin.CenterInParent`；`StampSeal` 落印完成时按印章实际中心落环（调用方改锚点之后才算），成就领取波纹同样换算。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-013 · P3 / COMPAT · Fixed L1/L2 | `CreateCard` 强调竖条从 x 3–7 挪到 8–11（工作区又到 9–14），调用方仍按旧位置排：异色崽第二色条压住第一条只剩一色，且高度按建卡时 80 算死；伴宠 HUD 立绘框墨边压住身份色条。 | `AddIdentityRail` 读强调竖条实际贴图、宽度与位置，按槽位排在右侧并竖向拉伸，返回右沿；立绘与文字随右沿右移；伴宠 HUD 同步 `_portraitX`。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-014 · P3 / COMPAT · Reopened → 025 | 孵化揭晓标题框占 y 256–300，卡片顶边 285 且后建在上层，「遗种破壳」下沿与金笔被挡 15–29 像素。 | 标题 y 改 `SurfaceSize.y * 0.5 − 26`（上移 16），下沿与金笔不再被卡片挡。（2026-11-25 复核：金笔仍低于卡顶、被盖住，改正见 CR-2026-11-25-025。）证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-015 · P3 / COMPAT · Fixed L1/L2 | 远征翻牌共用一张卡，阵亡时挂上的余烬场不关，之后归巢的崽（连背面）也飘红灰余烬。 | 新增 `StopCardEmbers()`，翻到背面和非阵亡正面时熄火。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-016 · P3 / COMPAT · Fixed L1/L2 | 音效重复：一键领取 N 个成就同帧 N 声落印（注释写整批一次）；收藏册 `RebuildCards` 每次刷新都走 `SelectCard`，打开、切系列、状态变化自己出声和墨环；邸报落印音放两次。 | `StampSeal` 增 `playSfx`，一键领取只第一枚出落印声；收藏册 `SelectCard(byPlayer)` 只在点卡时出墨环与笔扫；邸报签到波纹不再带音效。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-017 · P3 / COMPAT · Fixed L1/L2 | 看图器「墨藏」印章比 MainImage 先建，被图盖住大半；看图器开着时换图在 `wasVisible` 早返，标题金笔还是旧标题宽度。 | 印章在 MainImage 建好后 `SetAsLastSibling`；`ShowRoot` 在 `wasVisible` 时也按新标题重画金笔（不重放书写）。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-018 · P3 / SAFE · Fixed L1/L2 | 邸报先设 `PaperBase` / `PaperCard` 与按钮色，随后被 `ApplyInkPanel` / `StyleInkButton` 覆盖；`DailyReportPresentationGuard` 仍断言并按这些未渲染的颜色算对比度（§4.10），按其模型 `PaperInkSoft` 在实际墨底上约 3.7:1。 | 纸色、卡面色挪到 `ApplyInkPanel` 之后设，`ButtonIdle = CinnabarFill`；`DailyReportPresentationGuard` 加先后顺序与按钮色断言，守卫复算的是屏幕上的颜色，反向验证转红。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-019 · P3 / COMPAT · Fixed L1/L2 | 危险确认键标签色按调用方原始 Danger 算，底色却已换成 DangerFill，打开即宣纸白字而非设计的浅朱字。 | `CreateButton` 标签色改按 `button.colors.normalColor`（已换成 DangerFill 的实际底色）算。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-020 · P3 / COMPAT · Fixed L1/L2 | 出征令 HUD 变天时天象行先全不透明显示，0.35 秒后突然变透明再淡入，「出现、消失、再出现」。 | 加动效前先 `label.alpha = 0`。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |
| CR-2026-11-25-021 · P3 / COMPAT · Fixed L1/L2 | 宿命回响「契合」印（52 像素）下沿在卡顶下 58 像素，压住从 45 像素起的契约说明第一行右端。 | 印章缩到 40 见方、上移 2，不再压说明首行。证据：正式真编译 0 错、全量守卫通过；L3 待 owner。 |

未证实线索（UNVERIFIED，2026-11-25 已按防御式修法一并处理，L3 待 owner）：关面板淡出与复位不再写根画布缩放（`IntegrationUIFeedback.ScalableRect` 跳过带 CanvasScaler 的根画布）；邸报报头右侧让出 60 像素印宽，报头金笔随居中点左移 30；友好名牌关克隆体 Graphic 时跳过名字整棵子树（`FriendlyNpcNameplateGuard` 同步改断言并反向验证）；`SpawnOpenBloom` 固定中心锚点（并入 011）；`CreateHeaderTitle` 框高不低于字号×1.45+4；日志图库页脚框高 20。

顺带（不影响运行，2026-11-25 已改）：天空岛警示线高度收成常量 `WarningRuleHeight = 5`，创建与字幕显示都用它；`ModeHUIPages.cs` 的滚动列表改用共享库属有意取舍，在 `Common/UI/AGENTS.md` 补「滚动列表用共享库 ScrollRect」例外并记 `docs/ai-docs-migration.md`；出征令 HUD 静态缓存注释改成与 `Hide()` 清空一致。审查时全量守卫 790 PASS / 2 FAIL（另一会话 `ArenaTrialsFx.cs` 未登记），修复后全量 796 PASS / 0 FAIL。

## 2026-11-25 玩家反馈：叮当重铸强度过高（001 Fixed at L1/L2；L3 待验）

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-25-001 · P2 / COMPAT · Fixed L1/L2 | 重铸每次在当前值上累加、只夹在预制体值 30%~200%，倾向拉满（90% 正向）只多收价值的一半。最低投入反复重铸，约 8 次就能把全部未锁属性推到 2 倍：伤害、射速同时翻倍，火力超过 4 倍。原值 1.0 的倍率被当整数取整，只在 0 和 2 之间跳。 | 改为每次从预制体原值重抽，上下限 ±50%（0 值 ±0.25，护甲 ±1），|值|<2 按小数处理，整数上下限取整。旧装备读档时夹进新上限，存档差值不改写，寄存 / 快递同步不写回被夹住的旧差值（owner 2026-11-25 同意）。`EntryAndReforgeCompatibilityGuard` 与同名执行回归覆盖并做反向验证；相关 8 个执行回归通过。 |

实机清单（L3，未执行；没有启动游戏、没有读写存档）：

- `M_REFORGE_CAP_01`：拿一把没重铸过的枪，倾向拉满、最低投入连续重铸 20 次。每条属性都应落在详情页原值的 50%~150% 之间，出现 Max 时正好是 150%；后坐力出现 Min 时正好是 50%。不合格：任一属性超过 150%，或多次重铸后数值整体越来越高。
- `M_REFORGE_CAP_02`：用 2.6.2 及以前重铸到 2 倍的旧装备读档。详情页数值应显示为原值的 150% 并带 Max；在仓库、寄存、快递之间各走一趟再读档，数值不变。不合格：仍显示 200%，或寄存后数值掉到原值。
- `M_REFORGE_CAP_03`：对旧装备一条超限属性用冷淬液锁住，再重铸其他属性。锁住的那条保持 150%，其他属性照常在新范围内变化。不合格：锁住的属性变化，或重铸报错。

## 2026-11-24 玩家反馈：尸潮抽搐扎堆与打不死、龙裔卡墙、叮当停留（001–004 Fixed at L1/L2；L3 待验）

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-24-001 · P1 / COMPAT / WIRE+ · Fixed L1/L2 | 尸潮第 5 波起丧尸一抽一抽、不贴身，挤在实验室出生大厅、农场镇拐角、雪地图和零度挑战的屋外空地。官方 `TraceTarget` 每 0.15 秒调 `AI_PathControl.MoveToPos`，它先取消在途请求再排队；上百只丧尸同时追玩家、A* 积压超过 0.15 秒时，路径几乎都算不完。 | `ZombieModeCrowdNavigation` 前缀只拦本局在册丧尸：在途请求不取消（2.5 秒超时除外），近身 0.15 秒、远处按距离到 1 秒，无路径、到终点、被瞬移或目标大幅挪位时立即重算；模式未激活第一句放行。执行回归 `ZombieModeCrowdNavigation` 用 0.4 秒回调延迟复现「不节流 0 条路径送达」并证明节流后送达；守卫 `ZombieModeCrowdNavigationGuard`。 |
| CR-2026-11-24-002 · P1 / COMPAT · Fixed L1/L2 | 20–30 波时怪「打不死」（戴龙王头盔也一样）。出生点和远距恢复点都取离玩家最近的同一坐标，丧尸落地即叠罗汉；站在别人头顶的丧尸高出子弹平面，命中判定打不到，还堵门卡住整波。 | 出生与恢复落点记 2 秒，被占时按三环找可达、同层、不隔墙、不更靠近玩家的空位（每只最多 8 次查询）。每秒恢复巡检连续两次看到丧尸脚下是别的角色，就用 ECM2 拨到旁边可达地面并重新寻路。安全区兜底弹出同样走散开。复查补源头预防：登记时给丧尸挂 ECM2 碰撞行为回调，别的角色不可站、不可跨上、不可停靠，叠上去会滑下，巡检拨离只兜底。`ZombieModeSpawnRuntime` 散开用例、`EnemyRecoveryRuntime` 巡检断言、`ZombieModeSafeZoneRuntime` 兜底断言、`AuditModeLifecycle` 登记断言；反向验证转红。 |
| CR-2026-11-24-003 · P2 / COMPAT · Fixed L1/L2 | 风暴区黑市鸭王杯里，龙皇「孩儿护我」召唤的龙裔有概率卡在墙里。鸭王杯、Mode E、宿命回响不用场景刷怪点，后备落点固定取起飞点世界 +Z 5 米，不做任何落地校验。 | 起飞点向 8 个方向、按 5 / 3.5 / 2.2 米找点，要求在导航面上、与起飞点连通、同层，起飞点到候选点和吸附点的射线都不碰官方墙体层；都不行就落在起飞点。守卫 `DragonKingDescendantSpawnPlacementGuard`，两处破坏反向转红。 |
| CR-2026-11-24-004 · P3 / COMPAT · Fixed L1/L2 | 和叮当对话、重铸或关掉商店后，他只站 10 秒就走；玩家翻背包挑下一件时人已经走远。 | 默认停留改为 150 秒，聊天与重铸入口改用该常量；商店、重铸界面关闭（`showFarewell`）时至少停留这么久。再次交互、剧情触发照旧打断；婚礼、跟随的短停留不受影响。停留期间移动组件丢弃寻路，所以两个召唤入口先打断停留，否则召唤道具会失效 2.5 分钟。守卫 `GoblinPostDialogueStayGuard`；`GoblinRuntimeModule`、`AffixSelectionUI`、`ReforgeAssetTransactions` 回归通过。 |

实机清单（L3，未执行；没有启动游戏、没有读写存档）：

- `M_ZOMBIE_CROWD_01`：尸潮模式分别进实验室、农场镇、雪地图、零度挑战，打到第 8 波以上，站在离出生区 30 米外的走廊或屋内。丧尸应沿路追来、贴身攻击。不合格：同一位置有丧尸原地抽动超过 10 秒，或出生区、门口出现两只以上叠在一起。
- `M_ZOMBIE_CROWD_02`：打到 20–30 波，分别不戴和戴龙王头盔，向门口的丧尸群连续射击。每只被打中都应掉血、能打死。不合格：有命中特效但血量不降，或某只丧尸站在别的丧尸头顶超过 3 秒。
- `M_DRAGON_CHILD_01`：风暴区黑市鸭王杯，选有龙皇参赛的场次，看龙皇飞起召唤龙裔，至少看 5 次（包括龙皇贴墙时）。龙裔应站在龙皇起飞点附近的空地上并能走动。不合格：龙裔身体陷进墙里，或站着不动。
- `M_GOBLIN_STAY_01`：和叮当对话打开重铸，关掉界面后开背包翻 2 分钟。叮当应一直站在原地，约 2.5 分钟后才走；中途再按交互键应正常打开对话。不合格：3 分钟内自己走开，或再交互没有反应。再做一次：关掉重铸界面后走远，用召唤道具叫他，他应立刻跑过来；不合格：站着不动。

## 2026-11-20 退出重进后武器缺失、仓库问号

| ID / 状态 | 可复现条件与影响 | 修复与证据 |
| --- | --- | --- |
| CR-2026-11-20-001 · P1 / COMPAT · Fixed L1/L2 | 冷启动首次物品树请求只带装备包的武器时，旧注册链先发布 prefab，随后才有机会登记装备配置器。官方角色槽检查标签，拒收后再保存可能漏掉该武器。仓库能容纳同编号空壳。 | 在首次按需加载前登记配置器。生产注册表及补丁的隔离往返验证覆盖主武器、嵌套配件、耐久、仓库原格和数量。移除配置器预登记时武器槽断言失败。 |
| CR-2026-11-20-002 · P1 / COMPAT · Fixed L1/L2 | 工厂会把官方拒收或仅部分成功的包记成已完成。代码克隆和特殊物品会在真实 prefab 尚不可用时锁住后续尝试。刚取消的异步请求还可能在读档接手后卸掉包。 | 逐物品确认官方表、按需补发、按实例管理克隆和资源请求。执行回归覆盖部分拒收、Unity 已销毁对象、异步跨帧、启用路径和挂起回调。 |
| CR-2026-11-20-003 · P1 / COMPAT · Fixed L1/L2 | 六件物品的模型使用独立资源包。物品先登记时，按 TypeID 早返会跳过模型。近战武器还可能把同编号另一件物品的手持绑定当作自己的绑定。 | 冷读档检查当前 prefab 实际绑定的模型，按需补齐独立模型包。同编号、同模型的近战武器共用手持模板，逐件核对绑定。执行回归覆盖先登记物品、同编号更换 prefab 和模型销毁。 |

当前游戏程序集佐证角色读档与仓库读档的装配顺序。反馈来自玩家，尚无该次会话的日志，未启动游戏或访问玩家存档。以上是已复现的代码缺陷；具体反馈属于哪条路径仍待玩家侧证据。

## 2026-11-19 收集品与收藏册审核（001–007 同日 Fixed at L1/L2，已部署；未提交，L3 待验）

范围是 v2.6.0 尚未提交的整批改动：`Integration/Collectibles/` 12 个 `.cs`、本地化、F3 面板、三图开箱钩子、注册链与台账、守卫与夹具、Wiki 与文档，连同同批的旧物品重画图标接线。逐条根因、失败场景与已证伪项见 [审核报告](docs/reports/reviews/2026-11-19-收集品与收藏册审核.md)。没有 P0 / P1；掉落主链路、存档编解码、杰夫 590217、订阅与缓存清理、加成不叠加都逐条核过。审核没有改源码、没有进游戏、没有提交。

| ID / 分类 | 已确认问题 | 建议修法 |
| --- | --- | --- |
| CR-2026-11-19-001 · P2 / COMPAT | `Integration/Collectibles/CollectibleItems.cs:46-70`、`CollectionBookItem.cs:35-59` 只写 `Quality`，`DisplayQuality` 沿用克隆链（遗种蛋 ← 便携安全区装置，实包模板 DQ6，见 `tests/fixtures/TidegateTreasure/FallbackTemplate.json`、CR-2026-11-08-003）。官方 `ItemDisplay` 按 `DisplayQuality` 画光晕：1 档公交月票和 8 档金蛋一样是红光晕，和收藏册内按 `Quality` 的配色对不上。 | 两个 `ConfigureItem` 按 `Quality` 写 `DisplayQuality`（官方枚举 1–8 一一对应）；`CollectibleLoot` 链生产注册链与模板，断言二者一致。L1+L2，颜色待 L3。 |
| CR-2026-11-19-002 · P2 / COMPAT | `CollectiblesRuntimeModule.cs:146-158`：`Commit` 成功、奖金已发之后，`AnnounceRegistered` / `jeffIntro.NotifyChanged()` 不在 try 里。官方任务刷新一抛错，`CollectionRegisterContainer.cs:112-113` 就把 `taken` 当 null，`:115-124` 把整批收集品退回：存档记已登记、奖金已到账、物品还在手上。 | 提交后的副作用逐项 try/catch，保证一旦提交就收走物品，或让 `Finish` 看「已提交」标志；补「提交后抛错仍收走、只发一次钱」与「提交失败全退、不发钱」两条故障注入。L1。 |
| CR-2026-11-19-003 · P3 / OPERATIONAL | 游戏目录 `BossRush.dll` 是 10:53 的 `0241b20e…`，`Build/` 是 11:10 的 `db274963…`（无 Dev 标识）。11:04 起 15 个图标接线文件又改过，交接里「与 Build/ 一致」已不成立，现在进游戏测到的是旧包。 | 关游戏后重跑正式构建并部署，按 D 盘路径核对 SHA-256 再交实测。 |
| CR-2026-11-19-004 · P3 / COMPAT | `CollectiblesRuntimeModule.cs:203-218` 只要找到商店就置 `shopInjectedThisScene = true`，不看 `TryInjectIntoShop` 的结果（`CollectionBookItem.cs:87`、`:93` 都可能返回 false），没挂上这趟基地就不再试。 | 真挂上或已存在才置位，否则按 2 秒节流重试。 |
| CR-2026-11-19-005 · P3 / SAFE | 文案与文档六处：挖沙船船铃英文 "Boss Sand"，已有译名是 "Leadline, the Dredge Boss"（`Localization/CollectiblesLocalization.cs:215-217`）；道岔扳手「司机室」被译成 "switch cabin"（`:239-241`）；Wiki 写「没登记的只显示剪影」，界面实际显示名称、描述与价值（`CollectionBookView.cs:418`、`:432`）；ID 表表头仍写 500001-500118（`docs/reference/Bossrush使用物品ID表.md:3`）；英文工坊简介 `b.md` 缺中文 `a.md:79` 的功能条目；收藏册进了仓库时杰夫仍说「册子你拿着」（`CollectionJeffIntro.cs:103-107`、`:142`）。 | 逐条改。Wiki 归另一个会话；`b.md` 补一行后仍在 7700 字节内。 |
| CR-2026-11-19-006 · P3 / SAFE | `tests/fixtures/TidegateCargo/Stubs.cs:159`、`LastShiftCargoRuntime/Stubs.cs:444` 说回归会核对「每只箱子只交一次」，实际没有断言读 `Notified` / `LastCap`。登记容器与官方箱门控只有结构守卫。 | 两个开箱回归断言交付次数与上限；`CollectibleLoot` 加登记事务夹具（含 002）。 |
| CR-2026-11-19-007 · P3 / COMPAT（需 owner 拍板） | 按代码权重模拟：零号区系列凑齐中位 32 件，「竞技场传说」中位约 397 件（每趟上限 3，至少 130 趟）。两组全图系列的三件 6 档单卖合计 76,500 / 93,431，都高于集齐奖金 60,000；「枪械暴击率 +1%」在官方公式里是乘在暴击率上（`ItemAgent_Gun.cs:1459`）。 | 由 owner 定：调高全图系列奖金或加成，或提高 6 档在全图系列的份额。 |

**UNVERIFIED（本轮，详见报告第 3 节）**：登记容器根对象不跨场景，开着时卸场景会连物品一起销毁（能否触发待实机）；收藏册界面过图不收、「登记」按钮不重算（图鉴过图会收）；天空岛靠活动场景身份走自研回调，需 `M_COLLECTIBLES_02` 的日志确认没走官方路径；`OtherModeActive` 是 EclipseBloom 门控的副本。已证伪：Mod 自建箱误判、满箱扩格界面不刷新、仓库满退回丢物、加成重挂缩包。

**验证**：
- 守卫与回归：`run_guards.py --changed-only` 417 个全部 PASS；`CollectibleLoot` 回归 PASS；`LedgerSizeGuard` PASS。
- 静态核对：ID 表 100 行与代码逐项一致；100 个图标、生图说明、图标清单都覆盖了；`compile_official.bat` 全文 CRLF；工坊简介 7426 / 7558 字节。
- 没做的：本审核没有复跑 Windows 编译（`Build/` 11:10 的产物晚于全部改动）；没有 L3。

写入前台账已到 1197 行，2026-10-08 至 10-11 共 14 节已闭环原文逐字归档到 `archive/CODE_REVIEW_FINDINGS_2026-10.md`（块 SHA-256 `f5df1df2…57eaee`）。

修复追记（同日，owner「全部修复」；详情见 FIX_TRACKER 同日条目）：
- 001 显示品质按档次写；002 改走 `CollectionRegistration.Apply`，写成功后逐步 try；003 正式构建已部署，`Build/` 与游戏目录都是 `c2f65247…1b6a`；004 售货机真挂上才收工；005 代码与文档改完，Wiki 措辞交给 Wiki 会话；006 三组回归补了断言。
- 007 由 owner 授权按好玩优先定：集齐奖金不低于整套卖价（3 万 / 15 万），新件优先 50%，竞技场系列加成改爆头伤害 +5%（主角枪械只有爆头算暴击，`ItemAgent_Gun.cs:1460-1463`）。
- 线索加固：官方路径按箱子所在场景排除 Mod 图，登记容器 DontDestroyOnLoad 并在读条开始时结算，过图收起收藏册。天空岛实际走哪条路径仍以 `M_COLLECTIBLES_02` 的日志为准；`OtherModeActive` 副本未改，它碰的是 EclipseBloom 及其夹具，不在本次范围。
- 验证：三组回归 PASS；改坏 8 处全部转红，按字节还原后哈希一致；Windows 正式编译通过。未实机。

## 2026-11-13 后续实机：官方室内灯与装饰草（003 Fixed at L1/L2；新画面待验）

- **CR-2026-11-13-003 · P2 / COMPAT / WIRE+**：owner 新图确认室内环境亮、人物仍暗；现场 DLL 与地图已更新到上一轮版本，排除旧包未替换。此前“建立普通 Light 即能满足角色亮度”的验收依据不充分。官方 `SodaPointLight.cs` 写 `_LightColor/_Hardness/_FallOff/_EnviromentTintOn`，实际仓库有 59 个外场 / 49 个地下室网格灯（单位球 `SodaPointLightMesh`、`ZeroPoint` 占位材质、SodaLight 层），活动 URP renderer 在 `BeforeRenderingDeferredLights` 以官方 `SodaPointLight` 材质覆盖绘制、读取 GBuffer 补光。普通点光与该通路不是同一实现。
- **修复**：`LastShiftLighting` 改为官方网格灯，转场前用停用 DDOL 节点持有 mesh/material；`LastShiftSession` 在 `lease.BeginLoad` 前准备，世界材质核验后绑定。只读实际相机的 rendererFeatures 校验该 pass；不可用才记录一次回退。三个室内区的角落覆盖按官方球半径 0.91 / 衰减复算，出屋关闭、换屋复用、取消和离场释放自己的节点，官方共享资源不销毁。记录 `INDOOR_FILL_READY mode=SodaPointLight layer=15`，日志不能替代画面验收。
- **草的来源**：五组草/芦苇共 8451 三角面来自地图原型 `yard-details.mjs` / `ambience.js`；初版、上一轮前及上一轮后包的五个 Mesh 原始字节完全一致。官方幕布 `Single` 会先卸旧图，本图无 Terrain / TastyGrass owner；克隆的官方天气子树也无植被。未发现官方旧图残留证据，不把此草归为旧地面闪烁根因。按 owner 要求关闭五个渲染器，源 FBX 删除对应 leaf 网格、原型停止输出并保留其余随机序列，旧 GLB 组装也过滤；其余 5466 个包对象原始字节一致，地贴与原共面修复复验通过。
- **验证**：相关守卫 75 PASS；LastShift 4 回归 PASS（新灯光夹具含 8 场景）；缺跨图保护、漏出屋关闭，以及卸图前捕获/官方网格装配的隔离反向均转红后按字节恢复；Windows 正式编译、Dev 标识缺席、场景判包通过。当前修复未在游戏里运行，目标 DLL / 地图哈希与部署边界见 FIX_TRACKER 同日后续条目。
- **L3**：重新进司机室 / 维修棚 / 押运库，穿同一套装备在门内、中心和远角转身；M_LASTSHIFT_03 看身体是否仍黑与出屋是否残光，回传上述日志。M_LASTSHIFT_READ 到货台院落、沟边和水池边，草叶仍穿出地坪即不合格。此前现场图是旧方案失败证据，不算本次修复通过。

## 2026-11-08 潮闸镇敌人捏脸与演练误报（001–004；COMPAT，L1/L2，修正版 L3 待验）

来源：owner 外观反馈、`BossRushValidation_20261107_170000_978.log` 与对应 Player.log、部署 DLL/资源和当前代码。详细验证见 `docs/reports/testing/潮闸镇_2026-11-08_敌人捏脸与演练误报修复.md`。

- **CR-2026-11-08-001 · P2 · 各岗位只有装备差异，仍是同一张 Scav 脸。** `TidegateEnemyIdentity.Dress` 原先只换装备；官方异步创建在返回前设 `CustomFacePreset_ScavBlue`。新增 `TidegateEnemyAppearance`，创建/配装后从实例完整值复制，应用 11 套真实官方部件、嘴型、羽色、头型和体型；不改共享 preset。部件预检、失败恢复与当前实例读回一并接线；装备遮挡与穿模仍需实机观察。
- **CR-2026-11-08-002 · P2 · 敌人验收仍按旧 27 人断言。** 实机已有 31 槽、镇 10 / 港 7、6 守卫 / 1 Boss、31 个距离样本且无失败，却报 `encounter_roster_expected_27...`。改为当前 31 人纯判据；512 个生产阵容样本同时验证此判据，旧数、错分区、错同伴和错岗位均不通过。
- **CR-2026-11-08-003 · P2 · Q4 鸭蹼继承红色光晕，被误计高档随机奖。** 失败点 `LOOT_buried_50` 实为 Q4 的 135/125/111/500114，整趟抽签未中奖；`CountsAsUnderwaterJackpot` 却额外 OR `DisplayQuality >= Red`。实包模板 Q4/DQ6 经遗种卵和潮闸镇物品克隆保留颜色，鸭蹼仍 Q4。按 owner 定义改为严格 `Quality >= 5`、固定怀表豁免；夹具链接生产注册链与实包模板，复现原失败种子，F3 逐件记录 Q/DQ。概率与物品颜色均未调整。
- **CR-2026-11-08-004 · P3 · 卷走演练先移除唯一投掷手。** 生产把 `dig` 首位分配为 Gunner，旧深水探针选首个非 Boss，随后岗位检查 `gunners_armed=0`。探针改选普通 digger，保留真实卷走过程；自然交战造成样本不足仍报告 WARN。

上一轮性能项 `CR-2026-11-07-011` 已收到 L3：本报告码头/镇区 10 秒 P95 38.22/39.29 ms，均 PASS，基线 31.75 ms、峰值 154.94 ms；游泳禁翻滚也 PASS。结论只覆盖该次旧构建窗口，新捏脸后的性能仍待复测；全项目覆盖 INCOMPLETE 保留。

## 2026-11-07 潮闸镇第二份实机报告（`BossRushValidation_20261106_154008_887`；001–006 已修复，L1/L2，L3 待复测）

来源是 owner 实机跑的 Dev 演练与 Player.log（Dev MVID `c7f3c516`）。修复与验证见 `FIX_TRACKER.md` 同日节。

- **CR-2026-11-07-001 · P2 / COMPAT · 四相用例把锁着的领班柜判成故障。** `DebugAndTools/F3GameplayValidationTidegateDrill.cs` 的箱柜核对只比 `BoxActive` 与 `Flooded`；`Tidegate/TidegateLoot.cs` 的 `Locked` 让 `LOOT_safe_35` 在拿钥匙前停用交互。实机 `Low/High:loot_LOOT_safe_35_flooded_False_deep_False_active_False`。**修复：**纯判据纳入上锁与埋货模型。
- **CR-2026-11-07-002 · P3 / COMPAT · 卷走用例依赖瞬移把人留在深水。** 官方寻路把角色拉回可走面，`deep_s=0.0,left_deep=True`，用例长期 WARN。**修复：**Dev 钩子在生产判定前按住深水点。
- **CR-2026-11-07-003 · P2 / COMPAT · 开闸增援先于撤退阈值被淹。** `Tidegate/TidegateEnemies.cs` 的 `vault` 组等 `LagoonLevel` ≥ −0.9 m 才回海堤，而开闸后泻湖跟随外海，金库地面先超过 0.5 m 深水；实机 `SWEPT_AWAY id=TidegateExtraSpawn_28`。**修复：**与淘沙帮同一「涨潮前 20 秒撤」窗口。
- **CR-2026-11-07-004 · P2 / COMPAT · 普通工作箱内容公式化。** `TidegateLoot.ShiftItem` 写死两套物品 ID（2/3 概率）；实机一趟 7/7 渔篓以 1106 开头、6/10 工具柜为 332+335。**修复：**按官方标签不放回发牌。
- **CR-2026-11-07-005 · P3 / COMPAT · 同趟高价值柜精品重复。** 各柜独立抽精品，实机所长柜 `LOOT_vault_71` 与船长柜 `LOOT_safe_77` 都出 12009。**修复：**同趟精品去重。
- **CR-2026-11-07-006 · P3 / COMPAT · 响铊每杀必掉且可无限使用。** 第二把起只剩卖钱的用处；沙老大与天空岛风猎看守同为 1.0 倍 BALeader。**修复：**已携带时换私货，模型放大 1.2 倍。

## 2026-11-06 新内容审核（`63c9e9df` 之后至 `fc15dbd8`，含未提交的潮闸镇 F3 演练；001–010 已修复）

状态：001–010 全部 Fixed（2026-11-06，L1/L2；L3 待验）。每项保留初审时的调用链和位置，**修复**为当前行为。001–005 影响正式玩法，006–009 影响 Dev 验收，010 影响作者工具。修复与验证见 `FIX_TRACKER.md` 同日节。

- **CR-2026-11-06-001 · P1 / COMPAT · 游泳碰撞体不随潮汐或开闸升降。** `Tidegate/TidegateWater.cs:107`、`:112`：两个缓存初始为 `NaN`，与它的差值取绝对值再比较，首帧和之后都为 false，`SetTop` 一次都不会调用。水盒始终是中心 y=0、高 1 m 的初始形状；官方 `CharacterMainControl.cs:1581` 用 Water 碰撞体检测入水，`:1598` 取其顶面浮起，视觉水位和实际游泳脱节。L1 + .NET 数值复算：−1.5、+0.45、+0.62 m 均不更新。**修复：**首次按真实水位设置海、湖物理顶面，之后各自跟随涨退和开闸。
- **CR-2026-11-06-002 · P2 / COMPAT · 泻湖用一个包围矩形，覆盖了本应退水的岸边。** `Tidegate/TidegateWater.cs:66` 把遮罩的外接矩形整块设为泻湖，外海四块恰好避开它；`Tidegate/TidegateWorld.cs:210` 和水面材质按实际遮罩区分水域。L1/L2：读取本地 `tidegate_raid` 内的 `TidegateHeight`；Unity `(x=41,z=32)` 命中该矩形，G=0.1917（<0.5，外海），地面 y=0.0375 m，无墙或障碍。即使修完 001，未开闸、低潮时这块干地仍会收到 +0.62 m 的泻湖水盒。**修复：**按材质的纹素中心取样并合并水域；发布遮罩上原四处岸点均判海，海、湖可同时查询。
- **CR-2026-11-06-003 · P2 / COMPAT · 交怀表可先保存结局、漏掉谢礼。** `Tidegate/TidegateStory.cs:214` 在扣表、发防水袋前 `Mutate`，`:53` 请求落盘，`:76–78` 声明不欠资产快照。官方 `SavesSystem.cs:503` 的 `SaveFile(false)` 只写已有缓存。若剧情已落盘、官方尚未采集新背包就退出或中断，重载可见旧怀表、没有谢礼，`WatchDelivered` 又禁止重领。F3 清空剧情后才移除物品也有同一保存窗口。L1。**修复：**交表、寄信与 Dev 清空先同批发布资产和事实；缓存失败回滚、物理失败重试。外部抢先写盘和重新加载均已回归。
- **CR-2026-11-06-004 · P2 / COMPAT · 剧情首次读取失败仍能清掉图鉴镜像。** `Tidegate/TidegateNoteBridge.cs:95–96` 在加载前检查可写性；`BossRushSlotJsonStore.LoadOrInitCore` 到加载时才识别坏 JSON 或未知版本，返回全 false 的默认值，随后 `EnsureRegistered` 会收回原有条目。`:143` 的主动点亮也绕过写屏障，读信或翻页写入失败后仍会调用它。官方下次采集可保存错误镜像。L1；是 11-05-007 未覆盖的入口。**修复：**首次加载后再检查写屏障与已记录事实，坏数据不增删官方图鉴。
- **CR-2026-11-06-005 · P2 / COMPAT · 灯塔漏标揭示期间才刷出来的敌人。** `Tidegate/TidegateEnemies.cs:154` 先调 `MarkOnMap`，`:158` 才登记角色；`:251` 因角色为空直接返回，之后没有补挂路径。点灯后的 40 秒内，刚进入刷怪距离的敌人和海堤增援不会出现在地图上。L1。**修复：**新角色成功登记后再挂灯塔标记；揭示期间的异步生成已加入回归。
- **CR-2026-11-06-006 · P2 / COMPAT · 没见到守卫或沙老大，刷怪用例仍可 PASS。** `DebugAndTools/F3GameplayValidationTidegateDrillCases.cs:886` 跳过没开始的槽，`:917–919` 只要求至少启动一个槽。只刷出普通拾荒者时，守卫武器和 Boss 身份都未检查，报告仍可通过。L1。**修复：**分别核对守卫、Boss、距离与活体样本，缺失报告 WARN。
- **CR-2026-11-06-007 · P2 / COMPAT · 演练取消后，尚在创建的增援仍能加入本趟出击。** `Tidegate/TidegateDrillHooks.cs:295` 跳过未返回的创建任务；`DebugAndTools/F3GameplayValidationTidegateDrill.cs:549` 只记错，`:572` 标记已还原。`TidegateEnemies.Spawn` 等待结束仅检查出击会话，取消演练后会话仍有效。L1。**修复：**先取消额外槽，再处理迟到角色与预设；取消后不入场、不加标记。
- **CR-2026-11-06-008 · P2 / COMPAT · 专用测试档清空进度后，旧快递还能领取。** `Tidegate/TidegateDrillHooks.cs:533` 只统计快递缓冲里的剧情物品。留着阿稳寄来的第一封信再点清空，旧信仍可领，`TidegateStory.TryDeliverLetter` 又按未寄送状态寄一封。L1。**修复：**只清四类目标，保留普通物品和子树；连续清空再重载、补寄只留一封。
- **CR-2026-11-06-009 · P2 / COMPAT · 缺失泻湖水盒时，装配和潮相用例跳过这一判据。** `DebugAndTools/F3GameplayValidationTidegateDrillCases.cs:65` 只要求有外海盒；`DebugAndTools/F3GameplayValidationTidegateDrill.cs:457` 仅在泻湖盒存在时才校验。遮罩缺失、全空或不可读时，生产端会退为一个外海盒，演练不会报泻湖物理缺件。L1。**修复：**两类水盒均须存在，逐盒核对有限顶面；缺失、NaN、无穷与错高均不能通过。
- **CR-2026-11-06-010 · P2 / OPERATIONAL · 作者导出服务接受其他网页覆盖导出文件。** `tools/tidegate_dev_server.py:19` 只校验路径和名字，`:26` 直接覆盖同名文件。L2：在临时目录启动原服务，向 `/__save?name=tidegate_layout.json` 发送带不同本机端口 `Origin` 的 `text/plain` POST，实际返回 200 并覆盖测试文件。写入限于配置的导出目录；仅在服务开启时成立。**修复：**合法同源导出可写，异源或伪造 Host 一律拒绝；HTTP 回归确认原文件字节不变。

修复验证：最终全量守卫 756/756、相关执行回归 16/16、Windows 正式与 Dev 真编译通过。隔离部署哈希一致，20 个验收标识只在 Dev DLL 出现。实包水域遮罩与测试输入逐像素一致，另查了两包着色器、导航和音效。

待实机：Dev 专用槽按 `M_TIDEGATE_09`、`M_TIDEGATE_10` 验收，查看文字报告 `BossRushValidation_<runId>.log` 的 `TIDE_DRILL_TIDE_PHASES / SWIM / LIGHTHOUSE / ENEMIES / RESTORE`。四相快进已补足淘沙帮撤回窗口；实际 AI 站位、物理接缝和帧耗仍待实测。未启动游戏或访问玩家存档。

## 2026-11-05 潮闸镇生产水准复审（HEAD 4f9a1642 之后；017～028 当日全部修复；COMPAT，L1/L2，L3 待验）

owner「审核最新代码与 3D 场景是否达到生产水准、UI 交互逻辑特效够不够精致」，看完报告后「开始全部修复」。在 001～016 已修复的基础上补审：通读 `Tidegate/`、`Integration/Tidegate/`、`Utilities/RaidScenes/`，作者工程四个自研着色器与构建器，导航 / 碰撞 / 布局导出数据与作者预览图；与 001～016 及其未证实线索不重复。修复与验证见 `FIX_TRACKER.md` 同日节。没有启动游戏、没有访问存档。

### CR-2026-11-05-017 · P1 / COMPAT · 潮汐换相、渡口来船、暗渠露出全程没有提示

- 状态：Fixed（2026-11-05），L1 + L2，L3 待验。
- 位置：`Tidegate/TidegateTide.cs` 的 `PhaseChanged` 原先全仓零订阅；会话只刷 HUD 文本。owner 认可的原型有涨潮前 15 秒警报、每相字幕与「渡口的船要走」提醒（`docs/design/tidegate-town/v2/js/game.js:180-196`）。
- 影响：涨潮只有 30 现实秒，滩涂约 16 秒后变深水；背重的人在滩涂 / 沉船搜刮时没有任何预警就下沉缺氧；渡口与暗渠开合都没有提示。
- 修复：会话订阅并在清理时退订 `PhaseChanged`，每相出字幕（涨潮警示色加警报、高潮在渡口拉汽笛）；纯规则 `TidegateTideRules.NoticeAt` 给出低潮最后 15 秒涨潮警报、高潮最后 12 秒渡口要走，会话每轮各报一次（执行回归覆盖「每轮恰好一次」）。

### CR-2026-11-05-018 · P2 / COMPAT · 潮位读数放在 HUD「目标」行，读数一变就触发「目标更新」

- 状态：Fixed，L1 + L2，L3 待验。
- 位置：会话每 0.5 秒 `SetObjective(tide.Describe(...))`，文本含一位小数的潮位与 m:ss 倒计时；`SkyIsland/SkyIslandHud.cs` 值一变就挂「目标更新」眉题（停 6 秒）、闪强调条、目标行淡出淡入。
- 影响：带着潮汐怀表时整趟出击眉题常驻、强调条每秒闪、目标行每秒换字；潮闸镇也没有真正的目标引导。
- 修复：目标行改成按进度变化的引导（还剩哪几处阀门 → 带手轮去潮位站 / 手轮在挖沙船 → 泻湖放水中 / 金库露出水面 / 又被淹了 → 带怀表回去交给闸伯）；`TidegateTide.Chip` 把潮相、潮位与怀表倒计时放小标行，负重、游泳与出口同行；没带怀表的人在落地横幅里看到怀表的用处。

### CR-2026-11-05-019 · P2 / COMPAT · 海侧地图边界碰撞顶面 0.307 m，低于高潮水位 0.45 m

- 状态：Fixed，L1 + L2，L3 待验（游不游得出去要实机看）。
- 位置：`ArtSource/Tidegate/collision_boxes.json` 海侧墙（three.js `[-89,-3.5,69]→[89,0.307,70]`）被构建器原样照搬；官方游泳把脚底压在水面下约 0.5 m（`CharacterMainControl.UpdateSwim`）；外海水体铺到 ±170 m，旧兜底要 |z| > 150 才拉回。
- 修复：`TidegateWorld.AddBoundary` 在 `ApplyLayers` 里沿可玩区（180 × 140 m）四边补墙层碰撞（y −12…+6），不重打场景包；越界兜底改为可玩区外 8 m（`OutsidePlayArea`）。

### CR-2026-11-05-020 · P2 / COMPAT · 灯塔点光只照到角色，照不到地面与建筑

- 状态：Fixed，L1 + L2，L3 待验。
- 位置：自研着色器在 GBuffer 里 albedo 置 0、`kLightingInvalid`，延迟光源对地面与建筑的贡献为 0，本图只认 `_TidegateLamp*` 灯数组；`TidegateDevices.LightBeam` 的注释却写「照亮周围的角色与地面」。
- 修复：灯塔点亮后灯头进灯数组第一格（半径 16 m、暖色，白天 35% 亮度）；入夜（夜色 ≥ 0.25）拿着带手电的枪时，瞄准方向前 3.5 m 每帧放一盏近似手电的灯（owner「全部修复」即接）。夜灯最多 14 盏、留一格给手电。注释改正。

### CR-2026-11-05-021 · P2 / COMPAT · 全图没有任何声音

- 状态：Fixed，L1 + L2；音效没人耳试听，L3 待验。
- 修复：新增 `Tidegate/TidegateSounds.cs`（与 `SkyIslandAmbience` 同一套 `PostCustomSFX` / `StopAll` 反射绑定）：码头、滩涂、栈桥、灯塔岬岸边的海浪循环（38 / 44 m 滞回）、栈桥浮标钟、涨潮警报、来船汽笛、阀门、大闸、灯塔点亮。文件由 `tools/gen_tidegate_sfx.py` 程序化生成（标准库，`--check` 校验格式、峰值、首尾与循环接缝）进 `Assets/Sounds/Tidegate`（local-only），正式编译的声音目录自检加 `Tidegate`。

### CR-2026-11-05-022 · P2 / COMPAT · 地表贴图 2–4 m 一铺、不旋转不偏移，一屏能看到约十次同样的裂纹

- 状态：Fixed，L1 + 作者预览前后对比目检，L3 待验。
- 修复：作者工程 `TidegateTerrain.shader` 每层按权重 `[branch]` 采样（梯度分支外算好），水泥、沥青、泥、岩石、海床走 Inigo Quilez「texture repetition」第三法去平铺；铺路石有砖缝，不偏移；整体叠 10–15 m 中频明暗，草地按 30–40 m 一块偏黄。重打 `tidegate_raid`（`fbee4ab5…`），两包着色器判包与 79 包资源校验通过。

### CR-2026-11-05-023～026 · P3（均 Fixed，L1 + L2，L3 待验）

- **023 观感**：水厂沉淀池平涂像绿色地板 → `TidegateEnvironment` 加静水 `_Ripple`（细波纹法线 + 天光），构建器只给 `water{...}` 材质开；水面不接阴影 → `TidegateWater` 接主光阴影（透明按阴影贴图、单级阴影顶点算坐标）；镇外大片同色草地 → 地形着色器草地黄斑。外圈地形没加起伏（要回 three.js 改导出，游戏镜头只看得到边界外约 14 m，那一带已有散布）。
- **024 交互反馈**：走近被淹的箱柜提示一次「等退潮」；潮位站缺手轮写进交互名（交互名随状态变化才重注入）；阀门交互名括号随语言；读信写不进存档时提示稍后再读，不说竹筏出现了。
- **025 一致性**：HUD 地名按 24 m 到访半径与 4 m 滞回；「带着怀表」HUD、交表（`FindCarried`）、竹筏交表选项（半秒缓存）与金库同按整棵物品树。
- **026 维护**：剧情箱柜改成一张表 `TidegateLoot.StoryContainers`，`tools/build_tidegate_navigation.py --check` 逐条核对布局 `fixed` 标签（两个方向都报）；原型「小金条」落为沉船船长保险柜固定多一件金库档值钱物（过价值上限与黑名单）；两处 XML 注释归位；在建角色改计数器；`guard` 按天空岛精英档配枪；游泳时 `VisableDistanceFactor` ×0.5（原型「游泳时敌人发现距离减半」）。Wiki 中英同步。

### CR-2026-11-05-027 · P2 / OPERATIONAL · `4f9a1642` 让 `LedgerSizeGuard` 转红

- 状态：Fixed（2026-11-05），L2。
- 位置：本文件提交时 1218 行，超过 1200 行上限；该提交的 `FIX_TRACKER.md` 写全量守卫 753 PASS，跑在追加台账之前。
- 修复：按 owner「满了立刻归档」把 13 个已闭环节逐字搬进 `archive/CODE_REVIEW_FINDINGS_2026-10.md` / `_2026-09.md` 并补索引，核对零丢失。

### CR-2026-11-05-028 · P2 / COMPAT · 潮闸镇没有预热官方物资池与敌人武器池

- 状态：Fixed，L1 + L2，帧时间未采样。修复期间发现。
- 位置：天空岛进岛读条时 `SkyIslandLootPools.Prewarm()`（顺带武器池，CR-2026-09-14-014）；潮闸镇的箱子同样走 `SkyIslandLootPools`，却没预热，第一只箱子（出生点 60 m 内，落地 0.5 秒就建）那一帧现查官方物品表；守卫配枪后武器池也一样。
- 修复：导航扫描后、放行官方初始化前逐帧预热（读条里），失败只记一次、箱子照常懒建。

### 未证实线索（UNVERIFIED，要实机）

- 竹筏在基地下水道用自研 Environment 着色器：吃 URP 主光与固定天光，不吃下水道的点光与烘焙光，也照不到自己的马灯，可能比周围亮或平（人工清单 `M_TIDEGATE_08` ⑨）。
- 性能没采样：1209 个渲染器、181 个材质、不开静态合批；Environment 着色器对所有不透明件 `clip()`，整镇失去 early-Z。地形改成按权重分支采样后平均采样数应下降，去平铺层多一次采样，同样没采样。
- 灯塔光束白天和夜里一样亮（`TidegateBeam.shader` 不读 `_TidegateNight`）；交表选项挂在竹筏交互组里，不在 6.6 m 外的闸伯身上。
- 程序化音效与手电近似灯（点光、不是光锥）的观感没人看过、听过。

## 2026-11-05 潮闸镇提交 bea44008 全面审查（16 项已当日修复；COMPAT，L3 待验）

owner「全部审核一遍，确保没问题把代码提交了」。按三块分给三个独立审查（出击基础设施与会话、局内玩法运行时、剧情 / 物品 / NPC / 数据），只读、各自对照 `鸭科夫源码/` 与调用链；结论由主会话逐条复核代码后才登记。另有主会话自查守卫与资源校验脚本的改动（未发现放宽断言）。修复与验证见 `FIX_TRACKER.md` 同日节。没有启动游戏、没有访问玩家存档。

### CR-2026-11-05-001 · P1 / COMPAT · 闸伯的信没读就丢了，这个档永远进不了潮闸镇

- 状态：Fixed（2026-11-05），L1 + L2，L3 待验。
- 位置：`Tidegate/TidegateStory.cs` `TryDeliverLetter`（送达即记 `LetterDelivered`，此后永不再送）与 `ReadLetter`（全仓唯一写 `LetterRead` 的地方）；信的配置器只加了 `Special`，官方 `Item.CanBeSold` 只看 `NotSellable`（`鸭科夫源码/ItemStatsSystem/Item.cs`）。
- 触发与影响：快递进仓库后、读信前把信卖掉 / 扔掉 / 带进出击死在外面，竹筏、闸伯、日志、怀表与两件随身装备的获取全部永久锁死，没有恢复途径。
- 修复：送过没读、而身上（整棵物品树）、基地仓库、快递缓冲都找不到信时，阿稳补寄一封（每个官方游戏日最多一次；仓库不在时不判「没有」）；信加 `NotSellable`。不加存档字段。

### CR-2026-11-05-002 · P2 / COMPAT · 在竹筏边结婚的闸伯，玩家一走出下水道就被删掉

- 状态：Fixed，L1 + L2，L3 待验。
- 位置：`Tidegate/TidegateZhabo.cs`（生成后挪进下水道子场景、`Despawn` 不看婚姻）；婚姻系统取的是登记表里同一个实例传送去教堂。
- 触发与影响：竹筏边给戒指 → 婚礼后配偶仍在下水道子场景、仍归本模块；走出下水道时子场景卸载或 `ClearEntry → Despawn` 把配偶销毁并注销，要到下次进基地才由婚姻恢复补回。天空岛居民同类问题早有婚后跳过（`SkyIslandResidents.Dispose`）。
- 修复：`ReleaseIfMarried`：结婚后交给婚姻接管、`MultiSceneCore.MoveToMainScene` 挪回主场景、不回收；模块每秒检查一次，`Despawn` 先走它。

### CR-2026-11-05-003 · P2 / COMPAT · 三个刷怪点落在车辆 / 设备的实心碰撞盒里

- 状态：Fixed，L1 + L2，L3 待验。
- 位置：`Tidegate/TidegateEnemies.cs` `Spawn`：只按地面层射线贴地，射线穿过墙层的 Prop 盒落到盒底；`ArtSource/Tidegate/README.md` 本来写着「运行时要 GetNearest」。
- 触发与影响：`SPAWN_town_scav_0`、`SPAWN_ww_guard_7`、`SPAWN_docks_scav_11` 的敌人出生在碰撞盒内，被挤出或卡住。
- 修复：先吸到本图 A* 最近的可走面（新增 `ArenaPrototypeNavigation.TryNearestWalkable`，只看本租约图），再贴地。

### CR-2026-11-05-004 · P2 / COMPAT · 撤离回基地时「刷新基地环境光」一直被跳过（天空岛同病）

- 状态：Fixed，L1 + L2，L3 待验；天空岛那处不是本提交引入，结构相同一并修。
- 位置：`Tidegate/TidegateRuntimeModule.cs` 与 `SkyIsland/SkyIslandRuntimeModule.cs` 的 `OnLevelReady` / `OnUpdate`：以「会话组件还在」判断仍在出击。撤离返航时组件要等 `ReturnToBase` 走完（基地就绪之后）才销毁，`OnAfterLevelInitialized` 那一刻它还在。
- 影响：`DynamicGI.UpdateEnvironment()` 只在阵亡返航时执行；天空岛 SI-A 实机清单要的「返航进基地光照」日志在撤离时根本不会出现，误导排查。
- 修复：会话加 `IsClosed`；已收尾的会话按「不在出击」算，挂起标记也只在会话未收尾时置位。

### CR-2026-11-05-005～016 · P3

- **005** 交表谢礼走岛上口径「背包满了落地」，在基地会掉在下水道地上，发放失败也照说「塞给你」。→ 基地改 `ItemUtilities.SendToPlayer(item, false, true)`（满了进仓库），失败时换一句提示。
- **006** 潮汐怀表（6000 / 品质 5）每趟金库必出，和「独一份纪念品」的定价理由冲突（经济，按「好玩优先」拍板）。→ 身上已经带着一块时不放；仍是三阀一闸 + 等低潮这条主线的回报。定价注释与 Wiki 同步。
- **007** 剧情存档进写屏障时 `Load()` 是全 false 默认值，图鉴镜像会把六条官方图鉴条目全部收回。→ 存档不可读写时不同步，镜像保留原状态（口径同天空岛）。
- **008** `docs/contracts.md` §3 漏登记 `BossRush_Tidegate_Story_v1` 与图鉴键前缀 `BossRushTidegate_`。→ 补登字段、矛盾态与 NoteIndex 例外。
- **009** Wiki：「四处撤离点都在地上画着光环」（实际只有当前能走的亮环）、「背包总重 14 kg」（实际是含装备的全身负重）。→ 中英改正，并补写「信不能卖、丢了会补寄」「带着怀表时金库不放」。
- **010** 箱子旁 4 m 的保护同时挡住了「水退放出」，站在旁边等退潮的人要先走开再回来。→ 只在收起时看 4 m。
- **011** 灯塔引怪把 `forceTracePlayerDistance` 抬到 80 m 后整趟不还原；沙老大写死 40 m。官方 AI 在这个距离内无视视线每帧锁定玩家（`AICharacterController.cs`），等于透视（按「好玩优先」拍板）。→ 引怪与全图显示敌人同为 40 秒、到时还原官方原值；沙老大不再改，选敌交给官方感知。
- **012** 沙老大也会被潮水卷走，官方 Boss 掉落跟着消失。→ Boss 不卷。
- **013** 撤离读条只走官方控件，控件缺失或反射字段对不上时屏幕上没有任何读秒（天空岛有 HUD 兜底）。→ `Show` 返回 false 时 HUD 文字读秒。
- **014** `ArenaPrototypeNavigation.SetWalkable` 每次给全图约 3900 个节点重写 `Walkable`；官方带的 A* 里这个 setter 无条件把节点交给分层图重算（主会话核对过 IL），涨落期间每秒一次。→ 只写变了的节点、有变化才标图脏。未采样帧时间。
- **015** 泻湖放水与湿痕用 `Time.unscaledDeltaTime`，暂停与拍照模式下潮位停了、泻湖照样放干。→ 用会话传入的游戏帧时间。
- **016** 闸伯第一次生成失败（官方生成返回空）后不再重试，直到下次进下水道。→ 竹筏在时每秒补一次，失败退避 30 秒。

### 未证实线索（UNVERIFIED，未修）

- `SetWalkable` 与 `SetBlockedAreas` 共用一份原始可走性，后调的覆盖先调的封锁；潮闸镇只用前者，暂无触发。
- 主角基础 `CanSwim` 若本来 > 0.01，负重门槛失效、HUD 也显示错；基础值在资源数据里，未核实。
- 防水袋若被官方 `SendToPlayerCharacter` 先 `TryPlug` 进角色槽位，就不在背包顶层，加成不生效；取决于克隆源标签。
- 闸伯固定在 y = 0.02，没贴地；礼物与装备 ID 未离线核对。
- 卷走用物理地面射线、导航封锁用逻辑顶点高度，两者 p95 差 0.49 m；桥面下方射线会打到上方桥面。
- 宠物背包里的手轮 / 防水袋 / 鸭蹼不算「带在身上」（设计口径是背包顶层）。
- `TidegateSession.OnSceneUnloaded` 可能把已卸载场景句柄写回缓存；两张图登记后未登记的 bundle 场景每次多读一遍 `scene.path`。
- `ForceSpawnAtAsync` 等待期间若别的 owner 先登记了闸伯，本模块会把它当成自己的。

## 2026-11-13 双地图官方复用复核（004–014；修复已落地，新画面 L3 待验）

详细根因、复用清单、验证与人工步骤见 [双地图报告](docs/reports/reviews/2026-11-13-双地图官方复用与制作规范复核.md)，后续实机反馈见 [地面与光照报告](docs/reports/testing/末班编组站_2026-11-13_地面与光照反馈.md)。维护方没有启动游戏；owner 的旧版 11 PASS 只证明该次演练，产物哈希与视觉结论分别记录。

| ID / 分类 | 已确认问题与修复 | 证据边界 |
| --- | --- | --- |
| CR-2026-11-13-004 · P2 / COMPAT / WIRE+ | 两图自定义日照覆盖官方天气，室内环境灯未完整覆盖原生角色。共享原生太阳 owner、SodaPointLight 组件及活动相机通道，潮闸建筑补光；原始场景卸载前捕获资源，profile 私有化。 | L1/L2：官方代码/安装资源，双地图补光 12 场景、日照 9 场景及反向验证；精确晴天 profile 缺失时有显式降级，画面仍待 L3。 |
| CR-2026-11-13-005 · P2 / COMPAT | 两图高射线探地可能误取桥面；末班可走浅池缺物理 Water。限定本图地面、近脚朝上命中，浅池补原生触发体；潮闸不可走实心池保持原样。 | L1/L2：生产 World 夹具及实际包标记/网格复算；桥上/桥下、脚步和实际通行待 L3。 |
| CR-2026-11-13-006 · P2 / COMPAT | 末班侧柜只冻结带入钢印数量，可丢旧换新绕过；部分货物创建失败仍可能消耗资格。冻结带入实例、隐藏库存核验和 Reservation 提交；官方成员听觉和技能资源链接线同时补齐。 | L1/L2：生产货箱、失败回滚/换印反向与成员听觉回归；现场交互、音效待 L3。 |
| CR-2026-11-13-007 · P2 / COMPAT | 潮闸阀门先扣物、关键箱部分失败、临界涨潮只停用物件，可能丢关键物或让已开窗口/箱状态残留。预留后提交、关键库存实物验证、匹配 LootView 关闭和原生栈退出后恢复状态。 | L1：官方事件顺序与独立复核；执行回归及最终构建见详细报告，窗口瞬间开关声/显示仍待 L3。 |
| CR-2026-11-13-008 · P2 / COMPAT | 潮闸 M 图只按出口状态更新，切换语言不刷新现有标签；末班缺原生撤离图钉。按语言/状态调用官方 Setup，末班按真实条件维护原生出口标记。 | L1：生产入口、官方缓存/注销重登路径；地图双语与状态一致性待 L3。 |
| CR-2026-11-13-009 · P2 / COMPAT | 潮闸实际包存在外露的异材质共面细节；材质对汇总跨多个节点/高度，首例修复不足。精确分离 13 视觉节点并提供重建后修复工具、实包属性守卫及全图代表点复扫。 | L2：非目标字节一致、重复执行一致、旧包反例、最终包几何/shader/室内检查通过；动态水面与实际相机闪烁待 L3。 |
| CR-2026-11-13-010 · P2 / COMPAT | 原生 SodaPointLight 四个覆盖球叠加，旧暖 HDR 色使室内身体过亮；“接到官方组件”不能证明曝光。两图共享补光改官方中性色与房灯衰减，后备灯减弱，补充总贡献上限及房形覆盖回归。 | owner 旧画面和实际 shader 为根因证据；修正 L1/L2、13 场景及负向通过，最终曝光待新 L3。 |
| CR-2026-11-13-011 · P2 / COMPAT | 末班污迹同时来自四组磨损贴花和 atlas 椭圆/飞溅画笔，修好透明不等于观感合格。精确取消目标装饰、同步源和实包，保护非目标像素/对象；天气灰雾仅补只读诊断，不无证据改官方天气。 | 污迹来源已确认，资源重放及反向证据见后续报告；灰雾现场天气未知，不能称已证明是阴天或已修复天气。 |
| CR-2026-11-13-012 · P2 / COMPAT | 仓库剪票入口包缺实体；末班矮物过滤漏箱柜/宽柱脚、门框未装配；潮闸 marker 重叠删家具碰撞。按作者几何补当前包代理并纠正制作输出，保留实际门路与交互净空。 | 真实制品/生产生成器对照、属性与运行时回归；详见 [本批报告](docs/reports/testing/仓库入口_2026-11-13_实体对话与重进.md)，通行和弹道仍待 L3。 |
| CR-2026-11-13-013 · P2 / COMPAT | 余响完整对白/交票/登车借自制确认框，未复用官方对话。改真实 DialogueActor + 共享 DialogueManager + 官方 DialogueUI，按显示 owner 处理取消，区分提交前取消与提交后结果页关闭。 | 生产入口回归及共享对话消费者回归，原版 UI 视觉与焦点待 L3；不改存档键/经济。 |
| CR-2026-11-13-014 · P2 / COMPAT | 去过编组站后入口 M 标记被隐藏；关闭中旧会话与异步全局 owner 存在阻断/误回收风险。改每趟标记、真实 Scene 归属与实例 generation，迟到请求只回收自己。 | L1/L2；旧日志第二次 ENTRY_READY/YUXIANG_READY 已出现，现场“物件消失”的唯一根因仍未证实，三次往返待 L3。 |

## 2026-11-13 末班编组站第三轮需求验收（001–002 Fixed at L1/L2；实机待验）

范围：owner 四项要求——地面闪烁、室内角色本体照明、押运长靠近签收处、签收至少 7–8 件且保底几件精品。审查当前未提交改动及实际发布包，不把历史修复记录当成验收结果。

- **CR-2026-11-13-001 · P1 / COMPAT · 换台时押运长无法在签收窗口内到达对侧。** `LastShiftYard/LastShiftEnemies.cs:682` 的 `GuardCargo` 到列车进站锁线时才更新驻点，再经 `MoveToPos` 走过去；`LastShiftYard/LastShiftTrains.cs:306` 同时按实际轨道包络封闭导航，`LastShiftYard/LastShiftLoot.cs:547` 在同侧 Dwell 即开放签收。直接读取当前 `lastshift_raid`（SHA-256 `b1b6d708f703bffd5b589888425a5fed93bddae9c70e491f8734e3ed2c0bc86c`），按游戏 A* Int3 坐标焊接及反向共边连接、生产 `InEnvelope` 判据复算 832 顶点 / 1217 三角形：西线占用封 122 节点、东线占用封 119 节点，两种状态均为驻点可站但东西驻点及对侧签收位不连通；空线才全通。作者预烘掩码会给出可达，不能替代这条运行时判据。首班默认西台后扳东即可触发该路径；同侧随车落点可达，不扩大为所有班次都失效。**建议：**保证签收期间的实际跨台路线可达，或在封线前完成换岗，并用运行时封线规则回归。**验证：**主代理复跑 `python Build/lastshift-chief-nav-review.py`，L1 + L2；实机是否被玩家战斗牵引到别处未测，不能消除普通站岗路径缺陷。
- **CR-2026-11-13-002 · P2 / COMPAT · 部分装箱失败仍消耗整趟签收机会。** `LastShiftYard/LastShiftLoot.cs:560–573` 只检查 `added == 0`，任意一格成功即写 `CargoClaimed = true`，没有核验实际达到 8/9 件及至少两件 Q4 以上；`:591–604` 精品池无货会跳过，再由 Q2–Q4 普通池补位。`SkyIsland/SkyIslandRewardCrate.cs:308–336` 在资源、实例或入箱失败时返回 false，调用方没有补货或保留欠账。**影响边界：**现货与装箱正常时计划满足普通台 8 件、加价台 9 件、头两件 Q4 以上；本次未证明常规现货池发生短缺，不能说每局都会少给。**建议：**按实装件数和精品数完成签收事务，失败补足或保留可重试状态，防重复领取。**验证：**L1 条件路径已确认，当前 LastShift 演练不实际签收，待补故障路径执行回归与实机开柜核数。

**视觉线索（UNVERIFIED，不等于已复现新版闪烁）：**地图包的四块磨损地皮已恢复顶点透明度，透明队列 / 混合 / 不写深度均已进入游戏部署包。最终包仍有很小的同层共面几何：`Connected yard / low objects 2` 子网格 0 的三角 1747 / 1758，重叠约 0.01591 m²，顶点 RGB 不同、alpha 均 255；较小面 0.01982 m² 被 `tools/build_lastshift_blend.py` 的 0.02 m² 单面阈值排除。这不证明原五张图的大色块仍在闪，需现场转镜头复测。室内四点光与官方角色 GBuffer 接线及三间房覆盖未发现阻断项，最终亮度仍待 L3。

本轮验证：相关守卫 59 PASS；LastShift 执行回归 2 PASS；在隔离源码与 Managed 副本上运行原 `compile_official.bat`，正式配置 Windows 真编译通过，未改游戏目录；地图包作者 / 仓库 / 游戏三份哈希一致。未修改玩法代码，未启动游戏或访问玩家存档。

修复追记（2026-11-13，owner「全部修复」）：

- **001 Fixed at L1/L2**：首个可签收班次锁线后才在实际铅封柜后 3.2 m 生成押运长；普通兵和围圈小队预留他的名额。已在场时扳岔提前换岗；进出站仍整线封闭，停靠按每节车身加 0.65 m 净空的三角形相交封路，发车 / 进站撤销过期路径。生产判据复算实际包全部 1217 个三角形，东西 × 普通 / 重载四种状态与独立几何判据零差异、跨台均可达。F3 同步检查封闭区与绕行区，缓存区分普通 / 重载。后续班次临近锁线才切台时仍需正常步行，未承诺停靠瞬间就位；交火与实际走路耗时留 L3。
- **002 Fixed at L1/L2**：封签货在停用父节点下装柜，实物件数、TypeID、库存归属与品质全部核对后才开放并写签收；缺货、创建 / 入箱失败、监听器异常与会话关闭时整柜取消，保留签收机会，重入不会重复领奖。`LastShiftCargoRuntime` 链接生产 loot / 班次 / 共享建箱与装箱代码，11 场景含 3 班单 × 普通 / 加价、故障及清理路径通过；去掉实物品质校验后用例转红，按字节还原后通过。
- **补光**：保留已有每屋四盏真实点光，将会话更新改为先更新本帧房间脚点，再开关角色补光；倒置顺序的隔离反向测试准确转红。最终亮度仍待上述人工项。
- **地图**：去掉会漏小面与窄交集的面积门槛，补空间分桶边界；源脚本、FBX 分层及发布包独立转换均有回读证据。Unity 因许可证服务 IPC 超时退出 199，未取得新 Unity 构建；发布包通过 UnityPy 仅更新不透明网格分层，具体证明与哈希见 FIX_TRACKER 本轮记录，不能称 Unity 重构建成功。
- 正式 / Dev 两配置均通过原 `compile_official.bat` Windows 真编译，1352 个快照源与当前源码字节一致，29 个 Dev 标识在正式版全无、Dev 版全有；三个 LastShift 回归 PASS。未启动游戏、未访问玩家存档，未提交。

后续实机清单（截图由 owner 目检；以下为建议文件名，尚未生成。M 编号对应 `Assets/Data/GameplayCoverage.json`，V01 为本轮补充项）：

| 步骤 | 操作及观察位置 | 建议文件名 | 不合格条件 |
| --- | --- | --- | --- |
| V01 地面 | 回到原五图的候车棚旁、钢轨堆场、仓库外及跨线桥下；用移动键慢走并转动镜头，盯地面深绿 / 土黄边缘 | `LSY_V01_ground_01.png` 至 `LSY_V01_ground_05.png`；动态闪烁另记发生位置 | 色块随镜头跳变或互相覆盖；静态截图本身不能证明不闪 |
| M_LASTSHIFT_03 人物 | 同一套装备进出司机室、维修棚、押运库，走到门内、中央和最远角并转身；看玩家身体而不只看地板 | `LSY_M03_driver.png`、`LSY_M03_repair.png`、`LSY_M03_bond.png` | 周围已亮而玩家身体仍近黑，或出屋 / 切图后补光残留 |
| M_LASTSHIFT_06 换台 | 首班允许时用当前绑定的交互键扳东，回访另测换西；列车停靠后到对应签收柜，观察柜后与旧站台 | `LSY_M06_east.png`、`LSY_M06_west.png` | 可签收时押运长仍在另一台，或没有战斗干扰却无法就位 |
| M_LASTSHIFT_05 奖励 | 普通台、加价台分趟用当前交互键签收并开柜，逐格数物品、鉴定前两件品质 | `LSY_M05_normal.png`、`LSY_M05_premium.png` | 普通台少于 8 件、加价台少于 9 件，或少于两件 Q4 以上；日志 `CARGO_CLAIMED items=实际/计划 q=实物品质` 已取自库存核验，但仍需实机开柜确认显示 |
