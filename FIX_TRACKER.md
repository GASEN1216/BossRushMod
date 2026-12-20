# FIX_TRACKER.md — 修复状态与兼容性流水账

更早的完整记录见 `archive/`。

## 2026-12-20 独立联机版 1.3.1 候选：同步单机 2.8.3 + 多人出发与丧尸入场修复（COMPAT / WIRE+ / OPERATIONAL）

- **合并**：克隆分支 `coop/sync-2.8.3`（从 1.3.0 `5b71b4c9` 拉出）以 `--no-commit --no-ff` 合并单机 v2.8.3 `2c091cf4`，12 处冲突已解；未提交、未推送。带入百兽志兽窝、岚潮外溢降血与强度旋钮、Boss Rush 奖励箱与宠物出战修复、快速出发。
- **合并适配**：快速出发在联机房间里不挂（`ModMapTravelSelection.OnOpen` 联机早返）。台账超 1500 行，11-29 签到减负、重铸定价两节逐字归档到 `archive/FIX_TRACKER_2026-11.md`。克隆缺的 12 个未受跟踪资源（快速出发预览图、合龙班装备图标与立绘、图标包）和物品 ID 表从主工作区补齐。
- **修复**：玩家反馈「多人点 BossRush 没反应、丧尸客机是打不了怪的旁观者」，见 [CR-2026-12-20-C01～C03](CODE_REVIEW_FINDINGS.md)。关地图不再撤掉已开的准备投票，点击被拒或投票被撤时提示房主；房主阵亡回基地后换全新基地身份，能再出发；丧尸客机没带尸潮邀请函时直接提示本场旁观，房主也收到一句。
- **验证**：
  - 全量守卫 876 PASS，余 4 条红是克隆缺 ArtSource 与作者工程（LastShift 三条、Tidegate 碰撞），与 1.3.0 相同。
  - 全量回归 205 / 209。`EntryAndReforgeCompatibility`、`ModeEntryPaymentDelivery` 的 `OnMapClosed` 替身改为返回 bool 并补 `HoldsMapVote` 后单跑通过；`EclipseBloomParticles`、`FieldAdventureVisuals` 是本机 Unity 编辑器许可证不可用（No valid Unity Editor license），与本次改动无关。
  - 新改守卫与夹具逐条反向验证转红，按字节还原。宿主引用计数守卫因新增提示函数转红，客机提示改走同一个 `Say` 后回到基线。
  - Dev 与正式真编译通过。正式版部署核心 `2FA603E8`、入口 `A2D9D72A`，与构建逐字节一致，102 个 Dev 标识全无，资源 89 包 SHA-256 核对通过；游戏目录 `info.ini` 版本 1.3.1、简介已手动同步、发布 ID 保留。
- **隔离副本双端 L3**（房主、客机两个副本，真实原生投票与切图）：关地图后投票仍在，准备后一起到达、只扣一张票；房主阵亡（观战按 F8 进结算）回基地后已绑定，点 BossRush 开出两人投票并一起到达；客机没带邀请函时两端提示、不弹出征卷，带上后作为参战者入场。
- **未验证**：点击被拒的提示没在实机触发过（L2 覆盖）；非参战旁观者能否打伤丧尸未测。房主阵亡、客机仍在原图时，客机撤离会在房主端留下只有房主一人的原生「前往地堡」投票，属原生模组行为，未改。兽窝只按房主位置醒来。
- **工坊**：`tools/coop_release_info.ini` 升 1.3.1；三份工坊长说明改写为 1.3.1（双语 7296 字节），发布指南的更新说明同步；未上传。

## 2026-12-20 玩家反馈三条：岚潮外溢开关、Boss Rush 掉箱、宠物出战（COMPAT / SCHEMA+）

- **宠物出战（根因已证，COMPAT）：** 血脉目录的官方血脉取自 Boss 池过滤后的 `GetFilteredEnemyPresets()`；玩家关掉某个 Boss 后，已有的这只崽 `TryGet` 失败，出战被 `lineage_unknown` 静默挡下。`PetNestLineageCatalog` 加后备表（未过滤池、只收过滤池里没有的），`TryGet` 认它；`IsBossLineage` / `IsKnownLineage` 改走只查资格表的 `TryGetEligible`，掉新蛋和凝练口径不变；`PetNestLostCubs.IsKnown`、`CountKnownEggs` 改用 `TryGet`。
- **岚潮外溢开关（按设计加强，加玩家旋钮，SCHEMA+）：** 新 ModConfig 滑条 `StormSurgeOfficialStrength` 0–100、默认 100（旧配置文件没这个字段按 100）；新文件 `Config/StormSurgeStrengthConfig.cs`（已登记编译清单与热更新白名单）。只管七张原版图的官方杂兵和区域首领：`StormSurgeRules.Blend` 收回多出来的生命、枪伤（保险之后）、近战与经验；强度 0 时杂兵和官方 Boss 都不额外掉岚晶。百兽志岚染、巢穴主、风痕、Mod 图不受影响。宿主 partial 预算未抬（19653 / 19654）。
- **Boss Rush 掉箱（玩家场景未复现，加固模板挑选，COMPAT）：** HEAD 上 DemoChallenge、岚潮后、宠物抢最后一击、零号区 Boss Rush 四种场景实机都有 Boss 尸体箱与通关奖励箱。实测到的缺陷：模板缓存清空后，`FindObjectsOfTypeAll` 把运行时现造的箱子排在前面，第二个奖励箱抄的是地上上一局那只。`GetLootBoxTemplateWithLoader` / `GetDifficultyRewardLootBoxTemplate` 先只认干净的官方预制体（不在场景、开着、带模型、不是宠物背包），没有才退回旧口径；外壳模板跳过场景里的箱子；抄出来关着的 `SetActive(true)`。玩家那边的确切原因仍待日志（无间炼狱本就不掉箱、Mode D、掩体开关、第三方 Mod 都可能）。
- **守卫与夹具：** `StormSurgeGuard` 钉旋钮接线（7 条新反向，合计 42 条全红）；`ModConfigOptionChangeGuard` 钉滑条接线（删白名单一行转红、按字节还原）；夹具 `BestiaryRules` 加 Blend 断言、`PetNestLineageNames` 加 4 条（两次反向）、`ArenaHostRemainder` 加模板挑选 3 条（删场景判断转红、按字节还原）。
- **验证：** 全量守卫 841/841；正式编译通过（仅编译，未部署）；全量回归 175 + 1（ArenaHostRemainder 补桩后过），另 3 项补 DLL / Harmony / TEMP 路径后过，EclipseBloomParticles、FieldAdventureVisuals 两项是 Unity 授权客户端签名校验失败、与本次无关。
- **隔离副本（L3，Dev）：** 关掉 `Character_Orange` 后它的崽基地跟随（2.1 m）、零号区 `HasCompanion=True`；零号区拾荒者旋钮 100 / 50 / 0 → 生命 493 / 260 / 28（含副本难度 0.8）；零号区 Boss Rush 连打两局，模板都是资源里的 `LootBox_DeliverBox_883`，两局 Boss 箱（8 件）与奖励箱（3 件）都在，截图可见奖励箱外壳。
- **百科：** `system__storm_surge`、`config__overview` 中英同步，三条与下面的降血写进新的 `changelog__v2_8_3`（v2.8.2 已上传工坊，owner：「应该是2.8.3了」；目录 `catalog.tsv` 与中英总览、站点页同步，`info.ini` 升 2.8.3 并拷进游戏目录）；知识库 `遗种巢系统.md`、`鸭科夫百兽志.md`、`标准 BossRush 模式.md` 已更新。
- **岚潮外溢降血（owner 同日问「是不是太肉了」，看过方案后拍板「按方案改」，COMPAT）：** 定血量时参照的是「官方枪重铸到一半、爆发秒伤、全中」再乘专家 ×2，拿原版枪的玩家打零号区拾荒者（616）要 30 发 MCX Spear。改法只改数，伤害不动：
  - 原版七图官方杂兵的门槛公式不乘专家 ×2：`StormSurgeRules.OfficialGruntExpert` = 1，`GruntBuff` 加专家系数参数（默认 `GruntExpert` = 2），只经新口 `StormSurgeBuff.TryBuffOfficialGrunt`（写入点与 `DrainPendingBuff` 两处调）传 1。225–308 血（零号区拾荒者 616 → 308，37 号雇佣兵 450 → 225）。百兽志本体与 Mod 图守备队仍 ×2。
  - 官方 Boss `BossHealthFactor` 30 → 14，与 `MapBossRules.ModHeadHealthFactor` 相同（艾力克斯 24000 → 11200）。死亡亡魂原先借这个数，改成自己的 `DeathWraithHealthFactor` = 30，不变。
  - 补的岚晶按最终生命算：隔离副本里 6 只官方 Boss 自身掉落 6700–25500，×30 时也只有 Killa 补 1 个，×14 后都是 0；口口口口这类血厚的会少几个。
  - 守卫：`StormSurgeGuard` 钉 `TryBuffOfficialGrunt` 单行转发、只有两处调用、专家系数原样进公式，新增 6 条反向（合计 48 条全红）。夹具 `BestiaryRules` 加原版图十行一半与 225–308、Boss ×14 各值，反向两次（杂兵改回 ×2 红在「是一半: 616」、Boss 改回 ×30 红在「×14 在 25% 时是 ×4.25」），按字节还原。
  - 验证：全量守卫 841/841；`BestiaryRules`、`BestiaryItems` 回归通过；正式编译并部署，DLL `03acfeab…` 与游戏目录一致；站点构建通过。隔离副本（L3，Dev，难度 0.8）：拾荒者（45 血）36 → 238、伊格尼 / 弗里兹 / 校霸 ×14.00；低配拾荒者旋钮 100 / 50 / 0 → 246 / 137 / 28。正式 DLL 没在游戏里跑过。

## 2026-12-17 独立联机版 1.3.0 候选：同步单机 2.8.1（COMPAT / WIRE+ / OPERATIONAL）

- **合并**：本地分支 `coop/sync-2.8.1`（从 1.2.0 `e9e79890` 拉出）合并单机 v2.8.1 `67721a6d`，合并基 `3e06bdb4`；未提交、未推送。带入百兽志、望月川、尸潮零通货与「崽不会死」等单机内容。
- **合并适配**：
  - 崽：联机侧删掉战痕与「打趴退场」，改走单机的歇着（`PetNestCoopRuntimeModule`；`PetNestService.ApplyCoopOutcome` 只结经验）。`TryActivate` 中间多了 `stayHome`，联机调用必须具名传参，否则按位置传的 `false` 落到 `stayHome`，远端崽会绑上房主背包（`PetNestCompanionLifecycleGuard` 钉住）。
  - Dev：百兽志 P7 改走联机的 `MultiSceneLocation` 船点；判据文件合并后超 1200 行，快照编解码原样拆到 `F3GameplayValidationAutotestSnapshotCodec.cs`。传输层同样超预算，LiteNetLib 识别拆到 `BossRushCoopNativeDependency.cs`。两个新文件已登记编译清单。
  - 守卫迁到合并后的入口：`ChooseEntry`、龙王 `ApplyDamageToPlayer(damage, target)`、`TryGetRaid(..., shared)`、征程终章作用域、部署目录 `%MOD_FOLDER%`、汲血 `heal`、普通掉落入口；夹具冲突由子代理逐个合并，说明写在各夹具 README。
  - 联机克隆的本地 `Assets` 缺 1437 个文件（约 1.2 GB，含望月川、百兽志资源包），已从主工作区按未受跟踪文件补齐；`docs/reference` 物品 ID 表同步。
- **修复**：加载顺序导致点地图没反应、客机本地开百兽志、客机掉帧、望月川联机、尸潮补弹归属，见 [CR-2026-12-17-001～005](CODE_REVIEW_FINDINGS.md)。
- **验证**：正式与 Dev 真编译通过（隔离副本用正式 `2BE77C19` / 入口 `A2D9D72A`）。全量守卫 870 PASS，余 4 条红是联机克隆缺 ArtSource 与作者工程（LastShift 三条、Tidegate 碰撞），单机主仓库同项全绿。全量回归 209 / 209 通过（AuditCombatSeptember、SkyIslandCombatRuntime 要设 `GAME_PATH`、`BOSSRUSH_GAME_MANAGED`、`BOSSRUSH_HARMONY_DLL` 指向本机游戏与 Harmony，只读）。新改守卫逐条反向验证转红，按字节还原。
- **隔离副本单端 L3**：默认字母序下预载 LiteNetLib、房主可绑定、可点地图；禁用 LiteNetLibLoader 时按单机放行并弹提示；正确顺序回归不变；联机时班车拒绝上车、不开险境框，断网后能打开。
- **未验证（需 owner 双端 / 三端实测）**：
  - 客机遇百兽志怪的帧率：同站位比 0 只和 N 只。新复刻生成时 `ResolveCharacterPreset` 的单次扫描尖峰仍在，契约不许缓存失败，留 owner 定。
  - 客机能否看到巢穴主（它的官方 AI 子物体被停用，联机模组可能不同步）、补弹回执到账、Mod 图客机是否还叠怪。
  - 沿用 1.2.0 的待测项：尸潮客机腐化契约、联机开局流派免费选。
- **工坊**：`tools/coop_release_info.ini` 升 1.3.0，简介写了模组顺序；owner 定随单机改名，显示名改为「异象 · Anomaly（独立联机版）」，游戏内顺序提示改称「异象联机版」，三份工坊长说明重写为 1.3.0。游戏上传器每次用 `info.ini` 的 displayName 改写工坊标题，而部署脚本遇到已带 ID 的安装文件只换版本号，所以显示名与简介已手动同步进游戏目录 `info.ini`（ID 行保留），发布指南 §3 写明。改名后正式构建部署核心 `39BECB91`、入口 `A2D9D72A`。

## 2026-12-03 独立联机版 1.2.0 候选（COMPAT / WIRE+）

基于单机正式版 2.7.4（`3e06bdb4`），修正标准及黑市选图重试、天空岛场景绑定与等待、副机快照重复处理及开箱归属。发版复审修正同房重连、换人时的房间就绪判断、潮闸镇涨潮时的远端开箱，血猎追击空圈撤离，以及构建部署时保留工坊条目身份。见 [CR-2026-12-03-001～005](CODE_REVIEW_FINDINGS.md)。

本机双端实测发现两处掉帧，均已修复，见 [CR-2026-12-03-006～007](CODE_REVIEW_FINDINGS.md)：副机在天空岛只有 1–2 帧；开启联机后，两端在竞技场都只有约 20–35 帧。修复后，天空岛、标准和黑市各跑一次，再互换房主重跑，六组都同房到图，副机静止帧时间中位数均为 11.1 ms（90 帧，锁帧上限）。之后只补了缓存释放，最终 DLL 复测两组：天空岛 14.8 ms，标准 11.1 ms。战斗中的帧率、两人开同一个箱子、双人返航和队员墓碑回收仍未实测。

## 2026-12-16 望月川洪峰急流冲人上岸（CR-2026-12-16-MW30 已修、MW31 关闭、MW32 新开，COMPAT）

- **问题：** 洪峰急流每秒扣 20% 最大生命，还固定往 −z 推 0.6 m。西沟口的人被洪峰空气墙和这股推力关在沟里，关无敌约 4.3 s 死亡；漫水桥东往西沿桥南浅坡被推下河床。原 MW30 是开着无敌测的，影响写轻了。
- **修法：** 改成把主角冲向最近的干地，`MoonwatchScenery.cs`、`MoonwatchWorld.cs`、`MoonwatchNavigation.cs`。
  - `MoonwatchNavigation.TryShorePath` 在本区导航面上从急流面往外搜，找开着、又不会变急流的面；
  - 路线逐段经 `MoonwatchWorld.SolidBetween` 查实体墙，洪峰空气墙不算；最多试 3 片岸，都不行才按原样往 −z 推；直线能上岸就走直线；
  - 每秒一跳，每跳 = clamp(剩余路程 ÷ (3 − 已推跳数), 0.6, 3.0) m（250A 定）；
  - 扣血、浮具减半、只推主角都不变。
- **守卫：** `MoonwatchRaidGuard` 加 `check_surge_ashore`，钉住：
  - 推人不写死方向，先找岸、找不到再退回 −z；
  - 查墙只经 `SolidBetween`，它只放过 `States/flood/peak/Air`；
  - 步长常量 0.6 / 3 / 3，最多试 3 片岸。
  - 六处破坏全红，还原后按字节一致。全量守卫 835/835（交副本前）。
- **验证（L3，Dev `cf013851`，关无敌）：**
  - 西沟口两处困人点满血不操作，各 3 跳上岸，剩 40%；
  - 沟里另三处、尾水栈道、渡口外水面都冲向正确的岸；
  - 漫水桥两头各三条线，最低 −1.02 m，推向最近的岸；
  - 平水时：渡口三条线和四处站立都不掉血、不挪动；渡船、吊篮、电梯的提示照旧；8 个出生点落地正常；
  - 找岸平均 0.08 ms，某一块第一次建相邻表最多 10.5 ms。
- **部署：** 正式 DLL `ff1e3409…`（`Build/mw6next/seventh/surge/formal/`），与游戏目录逐字节一致，Dev 标识 0。
- **250A 裁决：** 3 m 上限下，漫水桥中段（约 x 68–82）满血不带浮具会死。接受，不改：警笛预警 20–45 s，过桥约 10 s，带浮具能活。MW31 关闭。
- **MW32（包 / 导航数据，P3，这一版不修）：** 洪峰时水面下超过 1 m、又不算急流的地方：人走得进去的有 17 片，西沟口一带另有 13 片没有干地起点。只是泡在水里，不掉血、不困死，下次打包时处理。片表在第六轮报告第九节和 `docs/design/moonwatch-dam/verify/perf-kit/surge/`。
- **台账：** `CODE_REVIEW_FINDINGS.md` 满了，把 2026-12-01 百兽志全链路审核原文逐字移进 12 月归档。

## 2026-12-16 望月川换 5.10-art-tour 出击包（tour2，COMPAT）

- **换包：** 出击包换成 Codex 第二批 5.10-art-tour（`405853f5…`，436,972,769 字节，已含 5.10-art 那批 523 件）；入口包、幕布包和 5.8 逐字节相同。5.10、5.10-art 没有单独部署过。
- **代码：** 这包改了导航和状态。`MoonwatchNavigation.cs` 的 Dev、正式两支同时改审定值：States `da1ad1c1…`，Navigation `4f793821…`，导航面数 267,591 → 267,601。`MoonwatchRaidGuard` 同步改；两处破坏都转红，还原后按字节一致。
- **验包：** 验包脚本 PASS 13 / WARN 3 / FAIL 0；Codex 离线核对 `BUNDLE_OK`；着色器校验 PASS（需要叠加 tour 版数据，工具没改）。全量守卫 835/835。
- **部署：** 正式 DLL `71b504bb…` 已部署，与五个包和游戏目录逐字节一致，Dev 标识 0。
- **验证（L3）：** 隔离副本实走：厂西桥三条线双向、推栏 14 次；捷径 83、278 双向；东街口斜看远景；摄影棚景片倒地后能看见；洪峰三处、渡口、渡船撤离、救助站和停车场、8 个出生点，结果和 5.10 逐趟一致；夹巷门前区重扫，现有常量表仍全覆盖。正式 DLL 冒烟通过。性能待 Codex 全图优化包，tour2 只测基线。CR-2026-12-16-MW30（西沟口洪峰困人）照旧，待 250A 定。详见本地第六轮报告第七、八节。

## 2026-12-16 望月川第六轮遗留项（CR-2026-12-16-MW26～29，COMPAT）

- **飞猫（MW26）：** 扑不到就不预告，屋檐死角照旧能躲；弧线加身体扫墙，起跳前再判。`MoonwatchChiefs.cs`、`MoonwatchCanopy.cs`。
- **套索视线（MW27）：** 护绳登记成套索身边的半掩体（官方 `AddnearByHalfObsticles`），本图视线跳过登记过的半掩体。子弹不改，原因见 `CODE_REVIEW_FINDINGS.md`。`MoonwatchCanopy.cs`、`MoonwatchWatch.cs`。
- **考古学家（MW28）：** 闲逛半径 14 → 8 m，不再走到钟姨大巴旁抢交互焦点。`ArchaeologistRuntimeModule.cs`。
- **M 图标注（MW29）：** 次要标注走官方 `ScaleFactor` 0.72，12 m 内合并，说明分行。`MoonwatchMap.cs`。
- **守卫：** `MoonwatchRaidGuard` 加 `check_seventh_round` 和地图标注断言；九处破坏全红，还原后按字节一致。全量守卫 835/835；回归 `MoonwatchRules`、`F3MapTourJudges`、`HostMapArenaOwners` 通过。
- **验证：** Dev 构建在隔离副本 L3，见第六轮报告第六节。正式构建 `cfdefe66…` 已部署，与仓库逐字节一致，游戏目录没有 Dev DLL。百科无需改（飞猫的躲法本来就写的屋檐死角）。
- **台账：** 两份都满。`CODE_REVIEW_FINDINGS.md` 的 2026-12-01 全项目代码审核原文逐字移入新建的 12 月归档；本文件的 2026-11-28 性能审查原文逐字移入 11 月归档。

## 2026-12-16 Mod 地图离场迷雾空引用（CR-2026-12-16-MW25，COMPAT）

- **问题：** Mod 出击图（望月川、潮闸镇等）的服务根里同时放着官方相机和角色容器。卸载时相机先停用；被迷雾藏着、开着血条的角色接着在官方 `FogOfWarHider.OnDisable` 里显形、请求血条，读空的 `Camera.main` 抛空引用，注销没走完。已销毁的 hider 留在 `FogOfWarWorld.HidersList`，回基地后官方迷雾每帧报空引用，直到重开游戏。官方地图角色不在相机那棵树下，不受影响。
- **修法：** 共用桥 `ModRaidSceneBridge` 沿用现有的 `subscribed` 开关，订阅 `SceneLoader.onStartedLoadingScene`，在 `CleanupPatches` 退订。离开已登记的 Mod 图时趁相机还在，把本图在表里的 hider 全部停用，官方 `OnDisable` 照常显形、注销。官方地图直接返回；不打补丁，不改官方类型。
- **守卫：** `SkyIslandSceneReferenceBridgeGuard` 钉订阅、退订、按本图过滤、停用，并且不得挪到场景卸载回调；四处破坏全红，还原后按字节一致。
- **验证：** 正式构建 `b00daabc…` 部署，与仓库逐字节一致。隔离副本 L3：望月川冷启动 1 趟加连续 3 趟，迷雾空引用都是 0；第 4 趟离场时有一只被藏着的百兽志狼，正常注销。潮闸镇修后 0（修前同法 6 个死 hider、593 条）；零号区修前修后都是 0。百兽志角色远处藏、近处显、有血条，击杀掉箱。

## 2026-12-16 望月川阶段 6 第六轮（CR-2026-12-16-MW22、MW23、MW24、CR-2026-12-16-001、002、003，COMPAT）

- **洪峰打断读条（MW22）：** 出②读条以前没登记，洪峰来了照样读满。现在出②和涨水封路的换层都登记，洪峰到达当帧停读条并提示改道。`MoonwatchTransit.cs`、`MoonwatchSession.cs`。
- **夹巷遮挡（002）：** 全图按默认镜头扫出 110 条被本栋屋顶连续挡住 ≥ 3 m 的通道，写成常量表 `MoonwatchPassages`（`MoonwatchWorld.cs`），进图登记为门前区，只收本栋屋顶；室内补光不变。现算要 7.4 s，所以写常量表，换包后按报告里的办法重扫。
- **门机铁箱压人（MW23）：** 铁箱落点就是门机开关，站在开关上会被落下的箱子压穿坝顶。`MoonwatchMachinery.cs` 新增 `ClearBoxDrop`，箱底压到头顶时把箱下的人挪到箱边的合法落点；落点和开关位置不动。
- **套索自己打断栈道（MW24）：** 桥上任何一块被任何人打中都算一枪，套索站在桥上开霰弹，一枪 5 颗就断了自己的桥。`MoonwatchChiefs.cs` 的栈道受击改为只认主角伤害、同一帧只算一枪。
- **守卫：** `MoonwatchRaidGuard` 加 `check_flood_interrupt`、`check_gantry_drop`、`check_roof_passages`、`check_bridge_cut`；`TidegateIndoorRoofGuard` 的门前区登记方放宽为 `TidegateDoorways` 或按审定常量表登记的 `MoonwatchPassages`。人为破坏全部转红。
- **台账：** `CODE_REVIEW_FINDINGS.md` 超 1200 行，2026-09-26 丧尸模式 Boss 复核原文逐字移入 9 月归档；记 MW24 后再超，2026-10-20 丧尸第 23 波复核原文逐字移入 10 月归档。两处都留索引，未证实线索留在正文。
- **验证：** Dev 构建在隔离副本 L3：出②洪峰打断、夹巷双向、另三处抽查、木桥和桥上人员、室内补光、站在门机开关上绞满 40 s、套索吊人与断桥计数。不改存档格式、TypeID 和包。5.8 收口版：正式编译并部署（DLL `0e93cdff…`），DLL 与五个包和游戏目录逐字节一致；正式 DLL 冷启动冒烟（百科、钟姨邀大集、进图、头目、撤离）通过，无本 Mod 异常。12-16 换 5.9 出击包（`dbcd092a…`）：`MoonwatchNavigation.cs` 与 `MoonwatchRaidGuard` 的审定摘要、导航面数随包更新，守卫反向验证转红；正式 DLL `cc48e236…` 部署，与五个包和游戏目录逐字节一致，冒烟通过。河滩摆渡水面色界（001）和码头接岸尖三角（003）随包修复，5.8 / 5.9 同机位对照确认（L3）。详见本地 `docs/reports/testing/2026-12-15-望月川阶段6第六轮.md`。

## 2026-12-15 任务列表与售货机异常隔离（CR-2026-12-15-QS01、QS02，COMPAT）

- 官方任务投影逐个隔离目标、说明、提示和奖励状态读取。目标判据抛错时本帧暂停该目标的交付，下帧重试，刷新保留上次通知状态。首次异常记入 `[OfficialQuest]`。不改存档格式、快照所有权、任务编号或奖励。
- 原有 `GetItemInstanceDirect` 前缀按样品存活状态补建并绑定到商店，保留 Mode E 专属商店的跳过条件。工厂或绑定失败时记 `[StockShop]` 和 TypeID。
- L2 通过 `JeffQuestFlow`、`HostUtilityOwners`、`LastShiftEntryRuntime`、`NPCShopPayment`、`ContentTransactions`。另跑的 `TidegateStoryTransactions` 在望月川英文对白断言 `tracks first` 失败，断言找 `footprints`，当前对白是 `boot prints`，未改该专题。
- Windows 正式编译通过，未部署。L3 使用独立测试档和正式 DLL，模拟 590216 见过余响并交付、接取 590244，再注入目标读取异常和失效样品。两者同时发生时仍可打开任务页和售货机，交付被拒，原版快照保留 21、111，解除异常后原实例恢复进度。回主菜单再进和完整重启后，590216 都在历史中，590244 在进行中，售货机正常打开。未读取玩家档，原反馈触发条件待玩家日志核对。

## 2026-12-15 望月川阶段 6 第五轮（CR-2026-12-15-MW15～21，COMPAT）
- **维修廊道：** 墙、扶手和梯栏在作者包里按廊外状态初始关闭，进廊后一直没开，人能穿过南扶手掉出坝体；廊外才有的下口后壁则挡住下段楼梯。现按玩家所在层切换两组碰撞，换层落地当帧同步。
- **坝顶开口：** 原先敞着，主层走进去会掉出世界，廊内也能顺梯走上坝顶。现补两片薄墙，换层只能用交互。
- **观测室：** 四层叠在同一块地上，只开玩家所在层的碰撞；名册里追人的守卫在玩家换层后脚下没地，会掉出世界。现在叠层守卫不在玩家层就一律睡下。
- **输料廊道皮带：** 原先每帧接管位置，被皮带上的箱子挡住时会把玩家钉死；箱子由执行方 A 在 5.6 挪走。挪走后人又被钉在带尾，原因是按导航最近点定位、横向被吸回窄线，再加上官方 `SetPosition` 每帧清速度。现在只在落点确实往前时接管，只沿 x 送，横向保留玩家位置，改用 ECM2 挪位置、不清速度。5.6 上两条路线从头走到尾。
- **铁索吊桥：** 断态的断口没有挡，执行方 A 在 5.6 封口、补河底，抽查 35 例全过。
- **黑板：** 5.6 放了可见板件，`BindBlackboards()` 改为直接绑导出标记；BB-01 和三套机组的 BB-02/03/04 实测都对。
- **T 层南头楼梯间（MW21）：** 上行、下行两条交互在包里同点，焦点总被上行抢走。按中控裁决在绑定处各往自己那段梯挪 0.6 m，包内数据不动；两段梯脚分别拿到各自焦点，来回换层正常。
- **守卫：** MoonwatchRaidGuard 加了廊道、叠层、皮带、楼梯间分点四项检查，人为破坏全部转红。
- **收口（5.6）：** 望月川正式开放（`Released = true`），正式分支四份摘要换成 5.6 的值。出击包、入口包放进 `Assets/arenas`，幕布包换成 5.6 交付版。`compile_official.bat` 部署四个包，发布清单补登四个包。守卫断言翻转，5 处破坏全红。覆盖清单的百科页按四页改正（MW20）。全量守卫 835/835；正式编译部署后 DLL 与五个包逐字节一致，88 个包 SHA 核对通过。正式 DLL 在隔离副本冒烟通过：入口、百科、进图、头目、撤离。未提交。
- **验证：** 隔离副本 L3：廊道两端正反和洪峰、叠层守卫三层往返、皮带两条路线、长局 2,798 s（`exc=0`）。详见 `docs/reports/testing/2026-12-15-望月川阶段6第五轮.md`。

## 2026-12-15 望月川阶段 6 第四轮（CR-2026-12-15-MW12～14，COMPAT）
大集失败清临时摊、恢复日常岗，下一趟重试。急流按所有分支的平水条件与毫米共边判定。三名头目保留遮挡检查并放宽贴身视角，白头翁半血开窑先于丢失目标的返回。Dev 首帧接入卡脚探针。切换 5.4 四份引用、264,151 个面，井门已烘入的北移不再重复叠加。修正圆顶内部与环道视线。追加修正百科前缀、配乐回差、冷库与摇把中止、窑火范围、开窑联动、珍品展柜及两件物品说明，守备回退沿用百兽志记账。补齐六页百科验收登记，钓位重持只重试原会话，分开中柜和货梯焦点并恢复展板。5.5 已按三套通道与新涵管格撤掉两处兼容，套用 95 灯补丁，实机验收待第五轮。验证见阶段 6 第四轮报告与 Build/mw6next/fourth。

## 2026-12-15 望月川阶段 6 第三轮（COMPAT）
大集资格移到基地确认，抵达后才记开集。码头直借只生成当局岸船两点，卸载时退还 9 件内嵌网格。尾水槽跟随检修机组，5.3 涵管在洪峰时选用已验证的干岸格。外区文本按 20 条定稿更新。同槽 17 条交付后重进、交易与撤离拒绝、跨局持竿、两种机组共 20 次换层均通过。五趟基地内存持续上升，S 区与树冠断绳仍有连通问题。见本地 docs/reports/testing/2026-12-15-望月川阶段6第三轮五趟与全图验收.md。

## 2026-12-15 望月川阶段 6 第二轮（COMPAT、SCHEMA+）
5.3 运行时改用本局相机粒子缓存、VolumeManager 与本场景小地图挂点。留印按原字节表校验后压成位数组，载荷减少 5.77 MiB。归来幕标题按 M-09 更新为「答到 / Present!」。第 60 件纸月亮挂入百兽厅，交尾卷后补听 AR-02 后半。故事 told 新增值为 4 的位，旧档保留原两位，听完脚印只补纸月亮。第 61 件救生衣修正上前片，按护甲挂点下移 0.25 m。内存归因、码头时序、实拍与后续 5.4 换包范围见 docs/reports/testing/2026-12-15-望月川阶段6第二轮运行时与内存复核.md。

## 2026-12-15 望月川阶段 6 现场接入（CR-2026-12-15-MW04～07，COMPAT）

开发版接入冷启钓位、原生特殊饵表及场景卸载保护。地图按 20 层切换并保持实际宽高比，水尺交互显示下段刻度。厂房转子落点避开井门到机组段的通道。以上均沿用 5.3 四份摘要，未改存档格式和发布开关。

见本地 docs/reports/testing/2026-12-15-望月川阶段6玩法接入与隔离验收.md。白模源已调整五件坡地摆件、出水口跨区脚圈与踏面坡度。整图候选已重导，主图六块导航变化，交接包仍是原版。六件模型已有本地程序化候选。内存和新包整体验收继续开放。

## 2026-12-15 望月川 5.3 开发版适配（CR-2026-12-15-MW01～03，COMPAT）

开发版按 5.3 的四份摘要校验 20 图、690 块、264,104 面、75 条连接和 100 个条件。四层观测室按表开放。5.2 旧包不能替代这套数据。电梯按官方交互进度运行，井门沿世界 +Z 调整 5 cm 并按导出尺寸折叠。G 层撤离需主动选择，离圈或乘梯取消。

Windows 开发版与正式版均为 0 错误、0 警告。变更守卫和 MoonwatchRules 通过。L3 隔离副本完成基地进图、9 条观测室连接、通电和手摇上下行、临近到站取消、下梯停留、离圈取消、改选换层及通电撤离回基地。详见本地 docs/reports/testing/2026-12-15-望月川5.3复核修正与阶段6交接.md 和 Build/mw53fix。

## 2026-12-12 Windows 回归执行器（CR-2026-12-12-013，SAFE）

MSBuild 单独输出本次 DLL 路径，保留完整日志、文件存在性和目录归属检查。RuntimeRegressionRunner 在真实编译后追加一条警告，修前报 Extra data，修后运行新 DLL 且保留警告。另验证旧产物无法掩盖执行或编译失败。Windows 冷读档的 5 项回归、执行器、SkyIslandRaidLease 及另外 59 项相关回归均在本地通过。

## 2026-12-12 近期改动复审与修复（CR-2026-12-12-001～012，COMPAT）

范围从 `7759879f` 至本地 3 个提交及待提交工作区。逐项位置、触发条件与修法见 [审查记录](CODE_REVIEW_FINDINGS.md)。

- 委托、蓝图与生日礼包（001、003、004、006、007、012）。委托交付只由持久层维护交付状态，按任务号记未能扣回的款项。用官方管理器生成经验和经济快照，保留原有键与类型。移除蓝图注册内部吞错、手写礼包合堆估算和重复物品创建逻辑。补齐 11 条委托链、31 张图纸及生日礼包进度的契约说明。
- 尸潮、鸭王杯与伙伴（002、005、008～011）。修正波次重复结算、死亡清理、预警位置、押注金额与战报、送礼及拾荒记账。精简场景判断、幕布路由、领养、经验折算和名单构建中的重复检查。保留存档校验、官方回调隔离与未交付物品回滚。
- 守卫与编译。全量守卫 833 通过，两个生日守卫在临时副本中做 4 种破坏，5 次按预期报错并核对恢复后的 SHA-256。补采经验后复验委托、投影、编号和文档引用。Windows Dev / 正式构建均成功，使用 `BOSSRUSH_COMPILE_ONLY=1`。
- 执行回归。全量 179 通过，`EquipmentConfiguratorRegistry` 创建系统临时目录时被拒绝。换用构建目录内独立临时目录复跑该项和 `ContentTransactions` 均通过，合计 180 项通过。覆盖礼包合堆与快递故障、鸭王杯金额边界、伙伴送礼、失物、龙皇和尸潮。Wiki 构建成功，315 页共 67,808 条引用，无缺失及坏锚点。
- 隔离副本。修前 590224 实发 1,500 经验，重启后任务已交、经验仍为 0。修后 590231 增加 1,000 经验和 2,000 金钱，重启后经验为 1,000、余额为 5,000，下一条可接，重复交付被拒。39 条委托注册成功。生日礼包重复领取后仍为蛋糕 1、药剂 3、手稿 1。用切档回调和模拟已交进度验证同日补寄，未切换真实玩家存档。已关闭并清理隔离副本。
- 未在游戏中跑完整场战斗。后续实机可在尸团存活时完成守塔，观察支援令是否只加一次，再测试超时是否只扣一次血。接叮当的龙皇委托后由主角击倒护卫，检查任务日志进度只增一次。鸭王杯续赛后核对战报与锁盘胜率。
- 归档。11 月 25 日水墨 UI 审查 002～021 原文移入 `archive/CODE_REVIEW_FINDINGS_2026-11.md`，保留索引。

## 2026-12-12 玩家反馈四项修复（序章守卫挪位、开局动画掉帧、龙皇出征令卡护子、尸潮 Boss 打不死；COMPAT；L2 + 正式真编译 + 隔离进程 L3 两项）

- 来源：12-11 玩家反馈，owner 转述。四条互不相关，分开修。
- 序章守卫挪位（`SkyIsland/SkyIslandPreludeFlow.cs`）：
  - 问题：零号区的断风游猎·守老往玩家和矮鸭的仗里凑。旧锚点 (373.52, 0.02, 286.93) 离官方 `BossGroups`（矮鸭一伙）的刷点不到 50 米。
  - 改动：`ObjectiveAnchor` 改为 (304.0, 8.22, 234.0)，在地图中部、神秘商人西南约 20 米的平地上，离矮鸭一伙约 120 米。按 owner 要求只挪位置，数值、配枪、惊醒距离与行为都不改。本会话先做过一版「降数值 + 领地回撤 + 换小兵档枪」，owner 否了，已整版撤回，相关文件和守卫与提交版逐字一致。
  - 已知取舍：owner 12-12 看过实测后拍板保留。官方神秘商人阵营 `Teams.all`、只会收摊不还手，守卫惊醒后会把它当目标；隔离实测 25 秒内打死。接了序章的玩家去商人那里买东西也会惊醒守卫。
  - 百科：地图页「如何出发」写明「地图中部、神秘商人附近」（中英两份 + 站点页）。
- 开局动画 / 选难度 / 通关动画掉帧（`Utilities/SceneRuntimeGate.cs`、`Integration/Utils/FriendlyNpcNameplates.cs`）：
  - 根因：这些场景没有 LevelManager。官方 `LevelManager.Instance` 在私有静态 `instance` 为空时每读一次都跑 `FindFirstObjectByType`，开局动画里实测每次约 4 毫秒。旧场景门放行这些场景，Mod 每帧多处经 `CharacterMainControl.Main` 走到这里。
  - 改动：`CanRunGameplayRuntimeCached` 多要求 `HasLevelManagerThrottled`。先反射读字段；为空时每个场景每秒最多探一次 getter；反射失败时放行，保持旧行为。友好 NPC 名牌的 `Update` 先过场景门。
- 龙皇出征令卡护子（`Integration/DragonKing/DragonKingAbilityController_ChildProtection.cs`、`WavesArena/Trials/ArenaTrialsAffixes.cs`）：
  - 问题：带「闪现 / 亡魂 / 殉爆」时，儿子不出来、本体一直无敌。
  - 升空：`FlyToHeight` 加 3 秒上限，到点按当前高度锁定。
  - 看门狗：发弹循环每轮记心跳，护子期间每秒检查一次。
    - 子龙活着但心跳超时：重接发弹循环。
    - 子龙已死，或 20 秒还没召出来：作废召唤代次，走 `TriggerLinkedDeath`（龙皇回起飞点倒下、照常掉落）。
  - 闪现：首领无敌时 `TickBlink` 不闪现并清蓄势。
  - 另：12-11 以前的远处刷子龙问题已由 a14b1206 的 `RecoverExpeditionDescendant` 修过（未发版）。
- 尸潮 Boss 打不死（`ZombieMode/ZombieModeRuntimeModule_BossSilentDeathSweep.cs`、`_BossController.cs`、`ZombieModeSpawner.cs`）：
  - 血量坏掉：生命 ≤ 0 或 NaN 却没进死亡，满 1 秒后补走一次官方死亡；仍不死就走模式死亡路由结案、停用并销毁。血量回正就清计时。
  - 卡地形：「刚交过手」的豁免要求 6 秒内真挨过打，卡进地形的 Boss 会被卡死传送救回。
  - 刷 Boss：传 `skipDragonDescendant` / `skipDragonKing`，首次失败后的随机重试不会换成龙裔、龙皇。
  - 没加波次硬超时。
- 守卫（同步改的）：
  - `DragonKingChildSpawnCancellationGuard`：看门狗、重接、无子收尾、升空超时。
  - `ArenaTrialsGuard`：无敌不闪现。
  - `DeathBroadcastIsolationGuard`：早返与坏血量三条。
  - `ZombieModeBossFallbackTeleportGuard`：豁免条件、刷 Boss 跳龙。
  - `MenuSceneRuntimeHookGuard`：字段 → 节流 → getter 的顺序，getter 只调一次。
  - `FriendlyNpcNameplateGuard`：三道门。
  - 反向验证：各探针都转红，按字节还原后转绿。
- 夹具：
  - `ZombieModeWaveRuntime`：新增 `BrokenHealthBossSweep`，覆盖 −1、NaN、回血三种。
  - `ZombieModeSpawnRuntime`：断言跳龙。
  - `EquipmentResourceScene`：没有 LevelManager 的场景只探一次、每秒最多一次；有了以后读字段不走 getter。
  - `SceneRuntimeGateSupport.cs`：加 LevelManager 替身。
  - `AuditCombatSeptember/Child`：一并抽出 `TickChildProtectionWatchdog`，替身补心跳 / 看门狗字段，并加三条断言：无子 20 秒收尾、心跳过期重接、儿子死后只倒一次。反向：去掉 `LateUpdate` 里的看门狗调用后转红，按字节还原（SHA-256 一致）后转绿。
- 证据：
  - 全量守卫 833 通过。
  - 全量回归 180 条，首跑 177 通过；修完复跑后 179 通过，剩 1 条是环境问题：
    - `AuditCombatSeptember` 首跑红，原因是 Child 夹具抽方法时缺新字段，本次已补。
    - `TidegateExportOrigin` 首跑本地 HTTP 连接被中止，单跑通过。
    - `EquipmentConfiguratorRegistry` 在临时目录建文件夹被拒（Access is denied），换临时目录也一样。它不编本次任何文件。
  - 正式版只编译，0 错 0 警告，未部署。
  - 百科站点构建没跑成：esbuild 在本机删不掉自己的临时文件（Access is denied），Bash 和 PowerShell 都一样，与页面无关。本次只改一句纯文本。
- 隔离进程 L3（Dev DLL，用完已 `down`）：
  - 守卫：在零号区新锚点刷出，离圈心 4.7 米并落地。数值与改前一致：伤害 1.5、反应 0.2、1600 血、RPG-7。离矮鸭一伙约 120 米。商人被打死，见上文取舍。
  - 开局动画 `CutScene_EggPlanet`：门控为 false，不限帧约 104 帧（中位 9.1 毫秒）。对照组每帧多做 8 次空场景查找，掉到 21 帧。
  - 通关动画 `Cutscene_Ending`：门控为 false，约 83 帧。
  - 选难度界面没单独测。
- 未实机，请 owner 验：
  - 龙皇：出征令困难档，给龙皇挂上闪现 + 亡魂 + 殉爆，打到 1 血。
    - 要看到：儿子召出来；打死儿子后龙皇跟着倒下。
    - 不合格：龙皇悬空无敌超过 20 秒、没有儿子。
  - 尸潮 Boss 波：打满几波。
    - 不合格：Boss 血条见底却不倒、计数不归零。
    - 日志里搜「却没判死，兜底结案」，有就说明兜底触发过。

## 2026-12-10 工作树质量复审 012–016 修复（CR-2026-12-10-012～016；COMPAT / SCHEMA+；L2 + 正式 / Dev 真编译 + 隔离进程 L3）

- 前提：这五项都要改游戏内表现，owner 12-10 回复「一起修掉」。按 `CODE_REVIEW_FINDINGS.md` 同名一节写的修法修。
- 012 尸团放大不再叠加：
  - 改动：`ZombieModeEnemyRuntimeMarker` 加 `HordeEnlarged`。`HordePromoteBrute`（大块头、蛇头）与 `HordeScaleModel`（举盾者）放大时立这个标志，`Pullable` 跳过它，`RegisterZombieModeEnemyRuntimeShell` 复位。
  - 结果：放大过的丧尸散团后照常追人，但不会再被下一团抽去。
- 013 尸堆改在集结期按帧预合成：
  - 合成接口：`ZombieModeHordeMass` 拆成三步：`Begin` 分组，`Step` 按预算合，`Finish` / `Attach` 收尾。`Build` 等于 `Begin` 加 `Finish`。
  - 集结基类：姿势库攒满或离成型只剩 1.5 秒时，`PlanPrebuild` 按各形态的 `PlannedMasses` / `MassBodies` 分组，挂在一个停用的挂架下。之后 `StepPrebuild` 每帧合到 2 毫秒为止。
  - 成型时：`TakeMass` 直接挂上。没合完的当场补完，规模超出预备的当场合成，没用上的在成型后、散掉、整局清理时连同挂架拆掉。开始预合成后不再烘姿势。
  - 四种形态：尸球 1 堆、尸山 3 层、尸墙按举盾者数、尸蛇按头加节数，改成经 `TakeMass` 取。
  - 顺手：尸墙去掉只剩这一处用的 `rng` 字段，尸蛇的半径 / 长度收成 `SegmentRadius` / `SegmentLength`。
- 014：`ZombieModeHordeFx.Formed` 挪到 `OnFormed` 之后，尘浪落在 `BackOff` 挪过的中心。
- 015：回忆里「一起出过」改读 `PetNestMemories.TogetherTripsShown`，即 `careerCount − expeditionCount`。亲近分仍按 `TogetherTrips`。
- 016：
  - 存档：`PetNestPetRecord.formerPlaces` 新字段（SCHEMA+，旧档为空），`Clone` 与编解码同步。
  - 规则：地方那条滚动时把被挤掉的场景 id 记进去。`Knows` 与 `Note` 都认，再去不记成第一次，也不再多开事务。
- 守卫：
  - `ZombieModeHordeFormationGuard` 加第 11–13 条：放大标志的立、跳、复位；特效在 `OnFormed` 之后；预合成按帧限时；形态只经 `TakeMass`；`End` / `Abort` 先拆预合成。
  - 反向验证 10 个探针全部转红，按字节还原（SHA-256 一致）后转绿。
- 夹具：
  - `PetNestCare` 加 015 与 016 的断言。旧断言「c 不认得」改成「被挤掉的 c 仍认得、不再记」，因为 016 有意改了这个行为。
  - `AuditModeLifecycle` 的 marker 替身补字段，并断言重新登记时复位。
  - 两个替身加 `formerPlaces`：`PetNestCare`、`ManualSeptemberReview`。
  - 反向：三处 PetNest 改动、一处复位分别回退，相应夹具都转红，还原后转绿。
- 证据：
  - 全量守卫 830 通过，2 条红：`GameplayValidationCoverageGuard`、`ModuleIndexGuard`。两条红都来自另一会话 09:04 起新建、还没收尾的 `Integration/NpcQuests/`，和本次无关。
  - 全量回归 177 通过。`AuditCombatSeptember`、`SkyIslandCombatRuntime` 补设游戏 DLL 路径后通过。另 3 条编不过，原因是 `NpcBlueprints` / `NpcQuestRuntimeModule` 不存在，也是那个会话的半成品：`BestiaryItems`、`ContentThirdReviewFixes`、`DynamicItemInitialization`。
  - Dev 与正式版都只编译、0 错 0 警告。正式版没有部署：编译清单里已有那个会话没收尾的文件，游戏目录仍是上一版 `DD0645E8…`，不含 012–016。
- 隔离进程 L3：零号区与基地各跑一轮，四种尸团都成型。
  - 预合成在集结第 1.6–1.8 秒开始，十几到二十帧内合完；成型那一帧挂上的数和原先当场合成的一样：
    - 尸蛇 15 堆、60 块
    - 尸山 3 层、12 块
    - 尸墙 8 垛、32 块
    - 尸球 1 堆、4 块
  - 挂架成型后已拆。截图里尸墙、尸山的尸堆都在原位、渲染正常。
  - 隔离副本在低帧率下（约 6 帧 / 秒）当场合一整堆的耗时：尸蛇一节 8 毫秒，尸球 59 毫秒。正式游戏里按作者实测约是这个的四分之一。现在单帧最多只合一组材质，尸球一组。
  - 举盾者 8 只、蛇头 1 只都立了标志，`Pullable` 全部为 false。
  - 014 的尘浪位置没在画面里核对，只有守卫（L2）。
- 百科无需改：WikiContent 里「打碎一块盾，举盾的变回普通丧尸」仍然对；遗种巢回忆的条数与文字没变。repowiki `僵尸模式.md`、`遗种巢系统.md` 各补一条 2026-12-10 复审整改，并改正巨型化那段「成型时」合成的说法。

## 2026-12-10 工作树质量复审 001–011 修复（CR-2026-12-10-001～011；COMPAT / SAFE；L2 + 正式 / Dev 真编译）

- 范围与前提：`CODE_REVIEW_FINDINGS.md` 同名一节。owner 要求最小修改、最大复用、无性能问题，并且优化不改游戏内表现。001–011 逐条对代码核实后修复；012–016 要改游戏内表现，没修，等 owner 定。
- 正确性：
  - 001：`CountOfficial` 只数宿主预设表来的官方 Boss，排除小明与百兽志物种。
  - 002：押物品退回的提示不看金额，旧档没有入场费也照样弹。
  - 003：重铸 `AfterRestore` 补回 `entry != null`。
- 复用：
  - 004：`BestiaryData.FamilyOfNameKey`、`BestiaryActors.ApplyScale` 各收成一份，`PetNestBeasts.FamilyOf` 改成转调。
  - 005：焦橙色收成 `BossRushInkParchmentColors.Ember`。
  - 006：「叫一声 + 墨晕」收成 `ZombieModeHordeFx.Shout`，11 处改调。
- 性能与精简：
  - 007：删掉横幅 7 个没人读的读数。
  - 008：合批网格合成后 `UploadMeshData(true)`。
  - 009：传送药剂删掉重复的起点连通判定。
  - 010：改正四处过时或挂错的注释。
  - 011：删掉死方法 `PetNestAdoption.CountAt`。
- 改法：补丁按各文件原行尾（CRLF / LF）写入，事后逐文件核对没有混排。夹具 `IntegrationThirdReviewFixes` 的 `ZombieModeHordeFx` 替身补了 `Shout`。
- 守卫：`ModeHGroupCombatFactorGuard` 新增 001 断言（排除百兽志、排除小明、`EnsureGroupPool` 只在计数大于 0 时复用），加 3 个内置变异探针，7 个探针全部转红。手工反向：`CountOfficial` 改回旧行转红，按字节还原（SHA-256 一致）后转绿。
- 证据：
  - 全量守卫 832 / 832。
  - 全量回归 180 / 180：`SkyIslandCombatRuntime` 补设 `BOSSRUSH_HARMONY_DLL` 后通过，与本次改动无关。
  - Dev 版只编译，0 错 0 警告。
  - 正式版 0 错 0 警告，已部署，游戏目录与 `Build/` 的 `BossRush.dll` SHA-256 同为 `DD0645E8…DC6B`，不含 Dev 成员；84 个资源包核对通过。
- 没有实测：
  - 001 的触发条件（建池时宿主表为空）只在 L1 层面。
  - 008 省下的内存没量，尸团成型的画面没在隔离副本里看。
  - 其余是不改行为的重构，只有 L2 证据。
- 百科、repowiki 无需改：玩家可见的行为与文字都没变。

## 2026-12-09 近期五个提交及工作树复审 27 项全修（CR-2026-12-09-002～028；COMPAT / SCHEMA+ / OPERATIONAL；L2 + 正式 / Dev 真编译 + 隔离进程 L3）

- 范围：`CODE_REVIEW_FINDINGS.md` 同名一节 27 条逐条对代码核实，全部属实、全部修复。不新增 TypeID、不写官方存档键；SCHEMA+ 只有生日礼包按件进度键 `BossRush_BirthdayGiftSent_<年份>`（旧档缺键按 0）。
- 尸潮：002 达标后尸团压着本波时 Tick 不再提前返回，照跑安全区驱逐与战斗更新，被压时顺带 `HurryOpener`；003 撞墙那一帧不碾人，`TryCrush` 加球心到主角的墙层 Linecast；004 尸山毒云带 `shelteredBySafeZone`，`ZombieModeAreaTickRuntime` 每次结算按主角当时位置判庇护；008 蛇节外壳与里面的真丧尸被同一下碰到只算一次（子弹按颗、近战与横扫按同人同武器同帧，见下方补修一条）；009 `PounceSent` 只扑一次、合围每次重算，逃出圈不再扑；010 尸团在场时人体炮弹上限 1 发；011 第 3 波初见尸球没登场前压着本波（`OpenerPending`，连找 4 次摆不下放行），达标时开场延时提前到 1.5 秒内；018 阵亡 / 撤离清模式前 `BossRushCurtainRuntimeModule.NoteLeaving` 留一次性离场主题，回基地走「丧尸 · 倒下 / 归来」幕布，切图后清空。
- 百战留痕：012 押物品时行标题、押注后缀与选物品页写出另扣的现金入场费；013 名人堂冷门按锁盘实际报价（胜率‰写进战报 `resultToken` 尾巴 `|wp`，`maxOddsWin` 用 10000+ 编码，DTO 不加字段；旧记录按旧档位假定胜率近似，≥ 50% 不算冷门）；014 再点已选中的快捷金额不改下一场比例；019 从基地续赛按冻结的 Mode H 目标场景认出发幕布；024 百科四页把「0.83～1.2 倍」改写成凑队目标、实际约 0.76～1.27 倍。
- 生日与传送药剂：005 礼包逐件记进度、每件交付前先写，这件确实没落地才退回并中止，下次从它接着送；已入包 / 叠上 / 交仓库后的通知报错算送到。实机发现补修一处：官方合堆先给目标堆加数、再扣这一件，加数那下的通知报错时这件看着没动，原判定会退回进度致重发；改按背包里该物品实际多出来的数认，叠剩的照官方入口补送、全叠进去就销毁空壳。006 玩家站在导航图上时只挑与玩家连通的点；007 满栈传送失败另生一瓶经官方 `SendToPlayer` 送回。Dev 生日重置同时清进度。
- 遗种巢：015 一起归巢走 `PetNestMemories.CountTogetherTrip`，跨进「离不开你」那次记回忆；016 升到满级那次溢出的经验接着换亲近（`AddAdultExp`）；017 窝边坐满时每 5 秒查一次轮换位，换下离主角 10 m 外、不占最亲三位、分数最低的那只。
- 百兽志与其余：020 主角方平均击杀耗时把首击秒杀算 0 秒进分母；021「认出一半」话题加上限，「三面旗」到十面为止；026 测试台单刷的禁换班标志在 `Spawn` 开头取走并清空；028 本台账 12-09 百兽志一节对 `ContentTransactions` 的说法已更正；022 `ShowcaseRefreshSlotWeaponEffectsPatch` 原样搬到 `Integration/Reforge/ShowcaseWeaponEffectsPatch.cs`（已登记编译清单，`ZhurongWiringGuard` 同步），`ReforgeDataPersistence.cs` 回到 1101 行；023 `LastShiftEntryRuntime` 夹具补 `Duckov.UI.NotificationText` 替身并加跳过通知、收尾结局两段断言；025 余响英文改指加价站台；027 蚀日花冠跟踪目标、接取与交付失败提示中英补「常规出击」。
- 顺带：`ContentTransactions`、`ManualSeptemberReview` 抽取清单加 `AddAdultExp`；`AuditModeLifecycle`、`ZombieModeStarterRuntime` 补幕布替身；`IntegrationThirdReviewFixes` 替身签名同步。台账超 1500 行，11-27 出征令两节逐字归档到 `archive/FIX_TRACKER_2026-11.md`。
- 回归与反向验证：`ZombieModeWaveRuntime`（压波时安全区照跑、催初见）、`BossRushCurtainRoute`（新增 5 例，去掉修复 3 例转红）、`ContentTransactions`（新增 `BestiaryKillAccounting`：伙伴补刀、重复派发、打中过后被环境 / 旁人收掉、没打中、主角直杀；伙伴与打中过两例去掉修复各自转红）、`AuditModeLifecycle`（阵亡先记幕布再清理）、`LastShiftEntryRuntime`、`PetNestCare`。全量回归 180 / 180（`AuditCombatSeptember`、`SkyIslandCombatRuntime` 需配游戏 DLL 环境变量）；生日补修后 `BirthdayCakeGift`、`IntegrationLeafOwners` 复跑通过。
- 编译与守卫：Dev 构建通过；正式构建通过并部署，游戏目录 `BossRush.dll` SHA-256 `AB7F10AC…E2A7`（含下方 008 补修）与 `Build/` 一致。全量守卫 832 / 832 通过（生日补修之后），台账改完复跑台账与 repowiki 守卫通过。站点 `vitepress build` 通过。repowiki《自有内容切图幕布》《僵尸模式》《Mode H：百战留痕》《遗种巢系统》《鸭科夫百兽志》《12 月生日活动》同步。
- 008 补修（owner 12-09 要求把近战余项也修掉）：官方近战与凤凰戟横扫都是一帧内对范围里每个受击体各 Hurt 一次，挡体把人挡在约 1.3 m 外，里面那只的受击球 0.45 m，刀长 0.8 m 以上就外壳、真身各吃一刀。新增纯数据账本 `ZombieModeHordeShellLedger`（`ZombieModeHordeRules.cs`）：不是子弹的外壳伤害先 `Hold`，下一次 `TickActive` 开头 `Flush`，同一人、同一把武器、同一帧直接打中过里面那只（丧尸模式全局受击回调经 `horde.NoteMemberHurt` 记，自己转过去的那下由 `forwarding` 挡掉）的丢掉；子弹改为找「已打中列表最后一个是这层外壳、又是同一人」的那颗当场定，顺带补上同一步里射线先撞里面那只再撞外壳时仍会两下的缺口。回归 `ZombieModeHordeRules` 新增 `ShellHits` 一组（先后两种顺序、换武器 / 换人 / 隔帧不误删、一刀扫两节、结算中再压、表上限、子弹三种），删掉去重判定与子弹 `Contains` 各自转红；`ZombieModeHordeFormationGuard` 新增第 10 节（只经 `Apply` 转伤、`forwarding` 挡回调、`TickActive` 开头 `Flush`、收场清账、全局受击回调接线），三处人为破坏转红、按字节还原。隔离进程 L3（零号区真实尸蛇，临时挂官方 `Health.OnHurt` 数里面那只挨了几下）：同一帧外壳先 / 真身先各 1 下、只砍外壳当帧 0 下、下一帧 1 下（每下 −1.5）；三颗穿透 5 的真子弹各穿过数节，每节真身都只挨 1 下。全量守卫 832 / 832，正式构建已部署。
- 隔离进程 L3 · 基地（Dev 构建，生产入口逐项读数）：016 9 级 99 经验一次给 20 与拆成 1+19 都是 10 级、亲近 1、余 9；015 117 分的崽走 `SettleRunHomecoming` 后 120 分、档位 3、记下 `bonded`，再归巢不重记；013 锁盘胜率 600‰ 不算冷门，400‰ / 150‰ 显示 ×2.30 / ×6.13 与报价一致，旧档位 1–3 不算、4–5 按假定胜率；005 背包里没有 / 已有同种药剂，分别在第 1、第 2 次入包通知注入报错，礼包都只到一份、当年键写上（补修前已有同种时多出 3 瓶药剂）。
- 隔离进程 L3 · 零号区：007 点表换成玩家脚下一个点让传送必然失败，1 / 3 / 10 瓶喝后都不少、人不动，原点表对照组传走 121 m、少一瓶；002 尸球压着本波、主角在圈内、击杀达标后仍是战斗阶段，安全区节拍从 −120 推进到当前时刻；003 球半径 6.5 m、主角在 6.1 m 处，中间立墙层方块不掉血，拿掉墙 40 → 19.6，撞墙计时生效时贴在球心 1.5 m 也不掉血；004 毒云压在圈边，圈内一侧 2.5 秒不掉血，云还在时走出圈 40 → 15.4；018 真实阵亡回基地途中幕布为 Zombie / Fallen（「被尸潮吞了」），生产撤离入口为 Zombie / Back（「活着回来了」），到基地后一次性主题已清空。
- 没有实测：006 不连通区域（L1 与守卫）、009–011 尸团招式与 008 近战打蛇的手感、012 / 014 押注界面观感、017 换崽观感、019 续赛幕布、020 / 021 / 027 的对白与总结行。

## 2026-12-09 百兽志生态一次性优化：旗帜与配方降门槛、伙伴补刀记账、换班 / 追近才逃 / 拾荒叼材料、浮石粉轻身、金毛团与生肉有用处（COMPAT，L2 + Dev 真编译；L3 待验）

- 方案经 owner 审核批准（含 §10 经济改动）：旗帜门槛 50 / 25 / 10 / 5 → 20 / 10 / 5 / 3（老档读档按新门槛点亮）；群系装备成本按档位查表，1–3 档打折，4–5 档与岚染版不变，配方仍 101 条。不改存档 schema，不新增 TypeID。
- 击杀口径：凶手是主角或遗种巢伙伴就算；主角方打中过（`BestiaryMember.PlayerTouched`）、最后被别的怪或环境收了也算。冠军之影只认凶手。`RAID_CLOSE` 末尾接 `PlayerSideSummary`（记账倒下、平均击杀秒数、主角被命中次数与伤害、换班 / 追猎 / 叼走次数）。
- 生态：夜行、雨雪槽位的家族不在班就背着主角撤（`OffShift` / `BestiaryFleeCause.Shift`，交过手、跟着领队、Dev 单刷的不撤，一趟一句提示）；猎手追到 8 m 内猎物才逃（`HuntBolt`，原方案写复用 `SceneBolts`，实际单设常量）；拾荒成员走近尸体叼走地上的百兽志材料（`BestiaryLostItems.Scoop`，全图同时最多 2 叠，倒下落脚下、收回落原处，离场销毁）；图鉴「猎物」行改「食物链 / Food web」。
- 物品与 NPC：浮石粉这一趟负重上限 +20%（不叠加，`Close` 撤），删掉「不受坠落伤害」的说法；金毛团进叮当、羽织最爱；遗种巢喂食先挑生肉；考古学家第五条任务正文补一句岚潮后果，见闻话题 10 → 13（三面旗、认出一半、十面旗）。
- 腾地方：`BestiaryRaid.cs` 的 Dev 只读观测块原样搬到 `Bestiary/BestiaryRaidDevProbe.cs`（已登记编译清单），三个守卫扩大读取范围。
- 守卫：`BestiaryLedgerGuard`、`BestiaryFishingGuard`、`BestiaryEcologyGuard`（新增 G5：叼走只经 `TryScoop`、释放只经 `DropCarried`、结账分流在 `LostStep` 之前且不送主角）、`BestiaryConsumablesGuard`、`BestiaryBannerGuard`、`BestiaryItemsGuard` 同步，新断言逐条反向验证（人为破坏转红、按字节还原）。
- 回归：`BestiaryRules`（OffShift 与 `Eligible` 交叉核对、门槛、浮石粉常量、叼走 / 上限 / 离场、食物链）、`BestiaryItems`（档位成本）、`ContentTransactions`（当时夹具没有调用 `CollectKill`、伙伴识别替身恒为 false，并未覆盖伙伴与打中过的记账；12-09 复审 028 后补了 `BestiaryKillAccounting`，从 `CollectKill` 入口覆盖伙伴补刀、打中过后被收掉、没打中三种结果）、`PetNestCare`（生肉优先）、`BossRewardDelivery`（只有落地的才登记）。
- 百科：`WikiContent` 中英的百兽志、百兽志消耗品、遗种巢三页和对应在线站生成页同步；repowiki《鸭科夫百兽志》同步并更正两处过时说法（巢穴主只打主角、`Recall` 只有三个调用点）；设计稿经济表 3.3 标 12-09 修订；日志底稿 `docs/changelog/v2.8.0-draft/` 加条目。
- 隔离进程 L3（Dev 构建，零号区，各项逐条读数）：换班——按夜里刷提灯鸭，测试台标记在时不撤，清掉后按 `Shift` 背着主角撤（33.8 → 68.7 m），离主角 12 m 时提示推出、一趟一次；追猎——草狼崽在 11.9、8.5 m 时雏鸭照常拾尸，进 8 m 后按 `Chased` 逃；拾尸——自然顺序下雏鸭走到尸体跟前叼走同一叠（`FromGround`、挂图钉、拾取体消失），打倒后落在它倒下处 0.7 m、收回后落回尸体旁 0.7 m，两种都重新登进地面环、账清零；浮石粉负重 45 → 54、再用不叠、`Close` 回 45；击杀口径——主角打过再由环境收尾 +1、没碰过的 +0、直接打倒 +1（伙伴那条与主角同一判据，这次副本里没带伙伴，未实测）；图鉴「食物链」中英都不截断，英文标签自动缩到 12 号；`RAID_CLOSE` 带全部新字段。
- 实机发现并修了一处：官方寻路走到尸体跟前约停在 2.9 m，原定翻找距离 2.5 m 一次也碰不上，`BestiaryEcologyRules.ScoopReach` 放宽到 4 m（叼的仍只是尸体周围 3 m 内的），夹具同步并反向验证。
- 证据：全量守卫 831 PASS + 1 红（`Integration/Reforge/ReforgeDataPersistence.cs` 超 1200 行，另一会话未提交的龙铳重铸改动，非本节）；收尾 `--changed-only` 557 PASS。全量回归 179 / 180（`AuditCombatSeptember`、`SkyIslandCombatRuntime` 配上游戏 DLL 环境变量后通过；`LastShiftEntryRuntime` 红在已提交的 7759879f 给 `LastShiftYuXiang.cs` 加了 `NotificationText.Push`、夹具缺替身，非本节）。正式版与 Dev 版真编译各 0 错 0 警告；正式版已部署，`BossRush.dll` 与游戏目录 SHA-256 同为 `31E82F30…`，不含 Dev 成员。站点 `vitepress build` 通过。
- L3 待 owner：长时间游玩的旗帜与装备节奏、带着伙伴出门时伙伴补刀记账、考古学家三个新话题与第五条任务正文的对话观感。

## 2026-12-09 崽的生态优化：记忆配额、亲近拆分、窝边轮换、元素癖好、闻箱子、送去熟人家（SCHEMA+ / COMPAT，L2 + 隔离进程 L3）

- 方案：`docs/design/遗种巢生态优化_2026-12-09.md`（九项）。新文件 `PetNestMemories`（纯规则）、`PetNestQuirks`、`PetNestSniff`、`PetNestAdoption`，已登记编译清单。不加按键、不改战斗数值、不动经济（新小物件单价 10–347）。
- SCHEMA+：`PetNestPetRecord.soloTrips` / `lastHomeTicks`，`PetNestMuseumData.adoptions`（最多 40 条）。旧档缺字段为 0 / 空；`soloTrips` 只从这次起记，旧崽分数与档位不变。本地化键名不变，只改值（「放生」→「送走」）。
- 修了什么：BossRush 连打几只 Boss 就把「记得的事」写满（改成按类配额）；自己出门与一起出门同价（改成 1 分对 3 分）；满级后经验白攒（每 10 点换 1 点亲近）；新孵的、认生的永远进不了家（第 4 个窝边位轮换）；图鉴抬头只写 Boss 却按全部血脉扩建（抬头分开写）。
- 实机发现并修了一处：谁都没到好感 2 级时，`PickHome` 把「起点值」当成并列，仍会挑一户；改成先过门槛。另把官方宠物背包挂的那只箱子（`PetProxy`）排除在闻箱子之外，去掉 `TrySniff` 里多余的「你站久了不去闻」条件。
- 守卫：`PetNestCompanionLifecycleGuard` 新增「闻箱子」一节（不得读 `Looted` / `Inventory`、开箱事件与「嘎」同开同关、离场清空）与窝边轮换位；`PetNestUILayerGuard` 改断言送走确认的服务调用；`GameplayReliabilityPersistenceGuard` 原来按固定 3300 字窗口看 `TryReleasePet`，改成检查真正的实现重载与两层转发。三者都做了反向验证（人为改坏 → 转红 → 按字节还原）。
- 回归：`PetNestCare` 76 条断言（新增配额、滚动、分隔符、拆分计分、离不开你），`ContentTransactions`（独自出门计分、带回小东西、记忆、满级换亲近、送走写图鉴、编解码往返、收藏的不能送），`ManualSeptemberReview`、`PetNestGrowth`、`PetNestCompanionActivation`、`PetNestLineageNames` 全过。
- 隔离进程 L3（Dev 构建，零号区与基地）：进零号区记下「零号区」；局内第一次挨着你睡着、跨进离不开你、第一份蛋壳都记进去，回忆句子正常；强制下雪冰系约 30% 的闲时打滚，六种天气 × 七系反应表与设计一致；闻箱子时崽走到 7 米外的箱子再回来（走 17.7 米，无瞬移）；自己出门结算后 `soloTrips` 0→1、亲近 0→1、雪球进背包、回忆「它自己去了极寒荒原，叼回来一个雪球」；窝边 3 个最亲位 + 1 个轮换位，刚回来的那只走近时先转一圈；送走确认框 5 段文字 0 处截断，送去叮当家后图鉴出现「送去别人家的 1 只：叮当家 1 只」，叮当问候里说出了那只崽。
- 没有实测：空间系在天空岛上蹦（只验了逻辑）、「你快倒下时它替你放倒一个」（触发条件只在 L1 / 回归层面）、动作与表情的观感、叫声。
- 百科：`WikiContent` 中英与在线站生成页已同步（生成页与临时目录里整站 sync 的结果逐字节一致），站点构建通过；下一版日志底稿 `docs/changelog/v2.8.0-draft/` 加了「遗种巢的崽」一节。

## 2026-12-09 焚天龙铳重铸属性过图一致（CR-2026-12-09-001，COMPAT，L2 + 隔离进程 L3）

- 重铸沿用 `RF_STAT_*` 保存武器基础属性差值。弹种使用先于配件计算的运行时修饰器，保持原倍率、弹匣取整和去震规则。重铸完成、物品恢复、换弹和进图按各自入口刷新，武器销毁时撤下修饰器。历史误写的差值缺少可辨认的来源，旧档按存值读取。
- 隔离进程使用正式构建，从基地持同一把装有突击弹的龙铳出发：重铸基础伤害 39，基地实际伤害和零号区都是 29.25，重铸差值均为 +13。验证了物品树重建、配件计算顺序、换弹、不叠乘和空枪清除选中弹种。
- 正式编译 0 错误 0 警告，龙铳守卫 14/14，新增 `DragonKingBossGunReforge` 与相关回归通过，Wiki 构建及导航检查通过。

## 2026-12-09 鸭王杯押注钱来得太快：龙王系数改正、按模拟胜率报价、入场费、名单扩到小明与百兽志（COMPAT + SCHEMA+，L2 + 隔离进程 L3）

- **来由**　玩家反馈鸭王杯「玩几把就几百万」、龙王太强。owner 第一轮：龙王限 1% 刷出、对面加倍、实测几只能杀龙王；第二轮：自己多场模拟出大概胜率，按战力偏离电脑预测的程度给倍率，收入场费避免一直保守也能稳涨；自定义 Boss、官方 Boss 都要多场测；Boss 图鉴与百兽志的怪都加进来；写脚本批量跑。
- **根因**
  - 官方 `Health.Hurt` 对 AI 打 AI 的伤害乘「攻击方 ÷ 受击方」的 `aiCombatFactor`。焚天龙皇、龙裔从官方 `Boss_Red` 克隆来是 30，官方 Boss 是 1。隔离副本实测龙王单只 16 秒打光 25 只官方 Boss、只掉 14% 血。
  - 战力是公式估的，赔率按六档表给，档内实际胜率和赔付对不上；押热门、看情况押冷门都能稳赚。
- **做法**　详见 `.qoder/repowiki/zh/content/游戏模式系统/Mode H：百战留痕（黑市鸭王杯）.md` 顶部一节。
  - 系数：`ApplyGroupCustomCombatFactor` 把自定义 Boss 与龙裔的系数改成龙王 2、其余 1。龙王只在每次抽队 1% 的龙王局里出现，独自一边对一群。
  - 战力表：新文件 `ModeH/ModeHGroupPowerTable.cs`，由隔离副本 210 场随机两队对局拟合生成（两边战力和的 Bradley-Terry 模型，对数战力向 sqrt(秒伤 × 血量) 收缩，σ = 0.25）。表里没有的走原公式兜底。龙王 3100（30 场五五开估计 3115，95% 区间 2650～3700），龙裔 360，女巫 930。
  - 报价：预测胜率 = 本方^7 ÷（本方^7 + 对方^7），夹在 8%～90%；赔付 = 押金 × 920 ÷ 胜率‰，锁盘时冻结进账本 `payoutDenominator`。赛前页每队显示「预测胜率 N%」。
    - K 先按标定批次的袋外回测取 6（logloss 0.368）。owner 追问「怎么押都赚」后复核：正式抽队的 101 场 `prod1` 里热门实赢 76 场，K = 6 把热门报低了，「只押稳的」一季七成人赚钱。
    - 先改成 K = 8：`prod1` logloss 0.529（K = 6 是 0.540），也和战力表拟合出的约 7.9 一致。
    - 抽队收窄后按新规则另打 150 场 `prod2`，8 把强弱差算大了，最后定 K = 7，见「实测」。
  - 红队抽法：按蓝队战力 × 0.83～1.2（对数均匀）抽。owner 追加「没意思的局尽量少」，范围从原来的 0.75～1.33 收窄。
    - 原范围按 K = 8 报价，24% 的局热门预测胜率超过 85%。
    - `ModeHGroupRoster` 抽 9000 次，收窄后按 K = 7 报价：热门胜率 60% 以下占 32%，60%～75% 占 53%，75%～85% 占 15%，没有超过 85% 的。
    - 夹具新加两条断言：超过 85% 的局不超过 3%，五五开的局不超过 40%。
  - 快捷押注：「押 1,000 / 5,000 / 20,000」三档换成按余额 33% / 66% 的两个按钮，按钮上直接写这一场押多少钱（owner 追加），按锁盘时的余额算，超过本场上限（赢了拿回不超过余额、留出入场费）时按上限押。
  - 赛前页押注区（owner 选方案 A，按钮从 9 个减到 6 个）：
    - 押哪队改成点队伍列头（`CreateSidePickHeader`），去掉单独一行「押哪边赢」。选中那队描本队颜色的边，队名后写「押这队 x1.35」，没选的那队只写倍率。沿用押注、记了方向时列头不能点。
    - 押注行改成「不押 / 两个金额 / 更多」，自选金额与押物品收进「更多」，展开的那一行排在押注行上面。
  - 入场费：押金（押物品按估值）的 5%（先定 3%，留出验证押热门只亏约 2%，owner 定 5%），最少 500，锁盘时与押金一起扣，输赢都不退；只有技术退回连押金一起退。账本加可选字段 `fee`（SCHEMA+，不升 schemaVersion，旧档缺省 0），按季净赚扣它；`docs/contracts.md` 已登记。
  - 名单：加小明（`Character_Ming`）和 58 种百兽志物种（常见 / 夜行 / 天气 / 稀有 / 精英档、用官方身体的）。物种用官方底子克隆后按图鉴调数值、换装，每边最多 6 只，不计入官方平均战力；赛前页副标题「百兽志」，头像走图鉴立绘。
  - 没加的：蚀日花冠、沙暴冠军、尸潮 Boss（和玩家或宿主运行时绑在一起）；巢穴之主、红月、斥候、风痕、拟态、虫群、自制身体的物种（要百兽志生态或自制身体才能动）。家族招牌技能在鸭王杯里不放。
  - Wiki（游戏内与在线站，中英）、2.8.0 日志底稿、repowiki 已同步。标定脚本与原始对局存进 `docs/guides/isolated-sampling/modeh-calibration/`（README 有复跑命令）。
- **实测**（隔离副本，全自动批量）
  - 第一轮系数：系数 30 对 1913～5040 全胜；系数 2 对约 4000 九场五胜四负。
  - 标定：`calib1` 38 场 + `calib2` 175 场随机两队；`dk1` / `dk2` 共 30 场龙王局。
  - 袋外回测（按 K = 6 报价、扣入场费）：一直押热门回报率约 −6%，只押胜率 75% 以上的热门约 −6.4%，押冷门约 −37%。
  - 验证批次 `prod1`（按正式抽队规则打 101 场，每场押蓝队 5,000）：100 场的余额变化与公式逐分一致——输了 −5,500，赢了按预测胜率赔，比如胜率 83% 的热门赢了只净赚 10。按游戏里的实际报价算，一直押热门的回报率约 −4.3%（3% 入场费时 −2.3%，不收是 +0.7%），押冷门约 −35%。改成 K = 8 后按同一批对局重算：押热门约 −10%，押冷门约 −20%。
  - 整季模拟 `season_sim.py`：从 `prod1` 重抽，每种押法 2 万季，起始 100,000，一季 6 场。
    - K = 6 时，「只押胜率 ≥ 75% 的热门、押三分之二」一季中位数 +9.3%，七成季赚钱。
    - K = 8 时，同一押法一季均值 −25%、中位数 +0.4%（赢得少、输得多），十季中位 −99.7%。
    - K = 8 时其他押法：一直押热门、押三分之一，一季均值 −19%；随便押 −23%～−35%；押冷门 −27%。没有哪种押法长期赚钱。
  - 验证批次 `prod2`（按收窄后的抽队规则打 150 场；副本余额为 0，没押注，只看胜负）：
    - 按 K = 8 报价，热门平均报 66%、实赢 62%；报 75%～85% 的 28 场，热门只赢 61%。强弱差这么小时，8 把强弱算大了，押冷门每注反而赚约 5%。
    - 并上 `prod1` 里落在新范围的 86 场，共 236 场：K = 6 最准（logloss 0.643），7 是 0.645，8 是 0.649。
    - 两批全部 251 场：K = 6 / 7 的 logloss 是 0.6221 / 0.6223。K = 7 时押热门约 −11.5%、押冷门约 −12.7%，两边一样亏，于是定 K = 7。
    - 蓝队实赢 47%～50%，和预测一致，没有站位偏差。
    - 整季模拟（`prod2`，K = 7）：一直押冷门、押三分之一，一季均值 −9%；一直押热门 −24%；随便押 −16%。K = 8 时一直押冷门一季均值是 +1.5%。
  - 快捷档（新代码重启隔离副本）：余额 132,280、押蓝队（胜率 68%）时，33% 押 43,652，66% 押 87,304；改押红队（32%）时 66% 封顶到 45,579，赢了拿回 132,270。点开打实扣 46,949（押金 + 入场费 1,370），账本冻结 920/317。界面检查 0 问题，看过截图。
  - 押注区方案 A（隔离副本重启新代码，余额 132,280，截图自看）：
    - 默认押蓝队（85%）时押注行是「不押 / 43,652 / 87,304 / 更多」。
    - 点红队列头改押红队（15%，x6.30），两档都封顶到 20,992，只挂一颗按钮。
    - 展开「更多」选自选金额再收起，「更多」亮着，开打按钮写「自选金额」。界面检查 0 问题。
    - 余额 0 时两档押不出钱，原先显示「0」，已改成不挂。
- **验证**
  - 全量守卫 832/832（中途 `LargeFileBudgetGuard` 报 `ModeHRuntimeModule_GroupFlow.cs` 1203 行超 1200，把列头押注方法原样挪进 `ModeHRuntimeModule_BetFlow.cs` 后转绿）；`ModeHCashBetGuard` 加不变式 8（入场费与群战报价），80 个内置变异探针全部转红（含快捷档封顶、锁盘取数、记了方向时队伍列头不能点），反向验证后按字节还原。
  - 回归：`ModeHGroupRoster`（小明只出现一次、胜率单调与夹边、红队倍率边界、物种每边不超过 6、自定义战力）、`ModeHItemBetLedger`（入场费公式、押物品只扣入场费、交不起不押、输赢不退、退回连入场费、存档往返）、`SaveFailureRecovery`（406 条：余额全按押金 + 入场费核对，补了 `fee` 非法值的写屏障与 33% / 66% 封顶）全过。全量回归 179 条 176 过；另外 3 条红都不是本项：`LastShiftEntryRuntime`（另一个会话改了 `LastShiftYard/LastShiftYuXiang.cs`，夹具缺 `NotificationText` 替身），`EntryAndReforgeCompatibility` 与 `ManualEquipmentRecovery`（另一个会话正在改重铸，生产码新加的 `CustomItemRuntimeStateHelper` / `RefreshDerivedRuntimeState` 还没进这两个夹具）。`ModeHGroupRoster` 按 K = 7 改了断言：1.25 倍战力约 83%、0.8 倍约 17%、1.4 倍到 90% 上限，两边相加为 100% 改用不碰上限的 1.25 倍。新加两条热门胜率分布断言（超过 85% 的局不超过 3%、五五开不超过 40%），旧范围与 0.97～1.03 各反向跑红一次，常量已按字节还原。
  - 收窄范围、改 K = 7 之后的最终一轮：正式构建 0 错误；在线 Wiki `vitepress build` 通过。
    - 全量回归 180 条 179 过，红的 `LastShiftEntryRuntime` 同上，不是本项。
    - 全量守卫 831/832，红的 `LargeFileBudgetGuard` 报 `Integration/Reforge/ReforgeDataPersistence.cs` 超 1200 行，是另一个会话正在改的重铸文件。
- **未覆盖**
  - 没有真人押注跑完整一季；押注上限、抽水不动。
  - K = 7 时押热门、押冷门的庄家优势都约 12%，依据是 251 场对局，误差约 ±5%。要再调就改 `ModeHGroupConfig.WinModelExponent` 或 `ModeHConfig.CashBetEntryFeePermille`。
  - 物种与少数官方 Boss 的出场样本少，战力主要靠先验；上线后可按需要再跑一批 `rand` 重标。
  - 观察到的旧问题（未改）：人多时模组 Boss 卡片副标题「战力 930 · 域外强敌」会省略；有一只战力 308 的官方 Boss 名字显示成「□□□□」。

## 2026-12-09 自有内容切图幕布：3D 小景 + 画的远景 + 玩家自己的鸭（COMPAT，L2 + 隔离进程 L3）

- **来由**　owner 发现自己的内容切图时黑屏：调用方传的幕布是 null，官方就加载纯黑的 `LoadingScreen_Black`。owner 要求凡是我们自己内容的切图，都换成专属幕布，并拍板：画面是「3D 小景 + 画的远景」，主角是玩家自己的鸭；远景交给画师，不走网关；点击继续要有官方那个圆圈动效。
- **做法**　见 `.qoder/repowiki/zh/content/高级功能/自有内容切图幕布.md`。
  - `Utilities/Curtains/` 下三个文件：路由与文案（`BossRushCurtainCatalog`）、模块与 Harmony 前缀（`BossRushCurtainRuntimeModule`）、搭景（`BossRushCurtainStage`）。
  - 模块注册在 `ExplorationRuntimeRegistration`，不加 `ModBehaviour` partial。
  - 借官方黑幕场景搭景，不自己登记幕布场景；任何一步失败都退回官方原样。
  - 「出发」时前缀把 `clickToConinue` 改成 true。原因：擂台入口原先不点击，幕布只停 1 秒左右，就被黑幕盖掉。
  - 官方点击圆圈原样复用。
  - 地图着色器的光照全局量只在幕布相机渲染时换入，渲染完换回。原因：编组站会话在幕布期间仍每帧写光、退场清零，常驻占用会被覆盖。
  - `ModRaidSceneBridge.SceneIdOf` 新增一个只读查询。
- **资源**
  - 画师交付的 10 张远景在 `docs/guides/images/curtain-backdrops/`。
  - 包 `Assets/arenas/bossrush_curtains` 约 25 MB，由 `tools/build_curtains.py` 一条龙构建与判包，由 `compile_official.bat` 部署；已登记进发布清单 `tools/resource_release_manifest.json`（没登记时部署脚本按「未登记的包」拒绝，构建返回 1）。
  - 作者工程 `BossRushCurtainBuilder` 与 `curtain_sets.json` 未提交，改动有：
    - 新增贴地、借物件、重涂地表。
    - 勘测支持探地面高度和地表混合。
- **验证**
  - 全量守卫 831/831 通过。
  - 全量执行回归 179/179 通过（`AuditCombatSeptember`、`SkyIslandCombatRuntime` 要设 `GAME_PATH` / `BOSSRUSH_HARMONY_DLL`）。
  - 新增 `BossRushCurtainRoute` 回归，52 条断言。反向验证过：把倒下 / 归来判反后转红，按字节还原。
  - 正式构建只编译，0 错误。
  - 隔离副本走真实入口，五个主题的出发与归来都过了：
    - 天空岛、潮闸镇。
    - 末班编组站（从官方仓库区搭车）。
    - 擂台（`StartBossRush`）。
    - 末日丧尸（反射摆好入场意图）。
  - 每次都确认了：
    - 出发时点击圆圈在动。
    - 幕布期间小景光照正确，渲染外是地图自己的值。
    - 进图后地图光照正常。
    - 回基地后包卸载、鸭子复制品销毁、全局量还原。
- **未覆盖**
  - 「倒下」只在单独渲染里看过。
  - 擂台 / 丧尸的选图界面没有真人点过。
  - 正式构建已部署（DLL D90BBD0C），未提交。
- **按玩家路线验收（同日，隔离进程）**
  - 潮闸镇：竹筏交互 → 险境令 → 出发 → 撤离环 → 结算 → 归来，全程真实入口。
  - 擂台：船票选图界面 → 确认扣票 → 出发 → 局内真阵亡 → 「被打下擂台」。
  - 丧尸：邀请函选图 → 腐化契约确认 → 「进城！」。
  - owner 要求的「是不是玩家本身」：两套显眼装备与立绘对比，幕布里是同一身。阵亡时官方已把物品转进尸体箱，「倒下」里是光鸭子，这是玩家此刻的真实样子。
  - 画幅：4:3 字缩到 75%，与全部 Mod 界面一致；21:9 / 3440×1440 编组站左边露出画框外的近处杆子。作者工程构建器新增 `carve`（按盒子挖掉三角形），挖掉后重打包（sha256 4c4a89fe）并重新部署（DLL DB30A7C6，84 个包核对通过）。

## 2026-12-08 尸潮节奏：尸团摆不下不放弃、第 3 波初见尸球、波间休息 30 秒（COMPAT，L2 + 隔离进程 L3）

- **来由**　owner 让评估丧尸模式「是否足够有趣，多变，好玩，具有视觉冲击力，紧张刺激」，评估提了四条建议，owner 批了「四条都改」。设计记在 `docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md` §13。
- **尸团摆不下不放弃**（缺陷）　`ZombieModeHordeRuntime.TickSchedule` 原先试 3 次就放弃整波，Boss 召集两种形态都摆不下就丢掉这次召集。主角被挤进洼地、林子边时，整波都没有尸团。现在：
  - 普通尸团三次以后每 5 秒把四种形态都试一遍，直到这一波结束。
  - Boss 召集把四种都试一遍，都不行就放回队列。
  - `ZombieModeHordeFormationGuard` 新增第 9 条，反向验证过：两种破坏都转红，之后按字节还原。
- **第 3 波初见**　`ZombieModeHordeRules` 新增 `OpenerWave = 3`、`OpenerKind = Ball`；这一团不占登场顺序。
- **波间休息 30 秒**　新增 `ZombieModeTuning.WaveRestDefaultSeconds = 30`，`ZombieModeRunState.SelectedPreparationDurationSeconds` 默认改为 30；开局准备仍是 45 秒。`ZombieModePacingTuningGuard`、`ZombieModeStateModelGuard` 和 `AuditModeLifecycle` 夹具已同步。
- **头顶血条不用改**　评估时说普通丧尸挂血条，是看错了：普通丧尸本来就不挂，那一轮是跳波堆出来的 36 个精英。按每波清场复测，第 22 波同屏血条只有 1～3 条。
- **第二轮漏跑的夹具**　`IntegrationThirdReviewFixes` 抽了 `ApplyZombieModeEnemyDefense`。第二轮把精英自适应词缀的头顶冒字换成 `ZombieModeHordeFx.Bark` / `Cue` 后，这个夹具编不过，当时只跑了尸潮回归，没有发现。现在已补 `ZombieModeHordeFx` 桩，并新增断言「自适应切换叫一声并有墨晕」：在夹具标记没填 `Owner` 时，这条断言转红过。
- **验证**
  - 正式构建只编译，0 错误。
  - 全量守卫 831/831 通过，全量执行回归 178/178 通过（`AuditCombatSeptember` 要设 `GAME_PATH`）。
  - `ZombieModeHordeRules` 回归新增初见与「连抽三次覆盖另外三种」的断言。
  - Wiki 站点构建通过。
  - 隔离副本复测：
    - 第 3 波第 13 秒集结尸球。
    - 第 1～6 波的波间休息都是 30 秒。
    - 洼地里重找 6 次，尸团保留到挪出来。
    - 只摆得下尸蛇的空地上，四轮都一次成团。
    - Boss 召集在洼地里排队，挪出来 3 秒内召出。
  - 一次四种全试约 0.5 毫秒。
- **未覆盖**　真人手感，以及新节奏下整局的长度和难度。未部署，未提交。

## 2026-12-08 尸团巨型化、尸潮墨字横幅与纸面界面、尸团复审整改（COMPAT，L2 + 隔离进程 L3）

- **来由**　owner 看过第一轮尸团后说「不是很具有视觉效果，要足够大足够高占半个屏幕」，后来又加了一句「整个暴露出来可以占据屏幕 80% 的视野」；还要求丧尸模式的界面改成 Mod 风格。owner 批准了整套方案（「全部开工」）：巨型尸团、演出、界面换皮（只换观感不动布局，先给前后对比图，批了再部署）、复审问题全修。设计与偏差记在 `docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md` §12。
- **巨型化**　新增 `ZombieMode/ZombieModeHordeMass.cs`，已登记编译清单。集结时烘成员姿势，成型时把上百具身体按材质合批成几张大网格，真丧尸克隆留作可剥落的外壳。四种形态的尺寸：
  - 尸球直径约 13 米。
  - 尸山底宽约 18 米、三层。
  - 尸蛇每节近 3 米粗，蛇头 ×2.3。
  - 尸墙举盾者 ×1.8，每面盾后有一座 4.6 米高的尸堆。

  挡路用 `Default` 层的碰撞体，挡人不挡子弹；成员经 ECM2 豁免碰撞。尸堆和外壳都去掉了官方的隔墙透视材质。
- **演出**
  - 尸潮的大字通知改走新的 `ZombieModeInkBanner`（三档，尸团档有半屏大字、墨幅、朱印和战鼓），由界面子代理完成。
  - 配合与特殊丧尸不再往头顶冒字，改成叫一声加脚下墨晕；守卫第 8 条禁止 PopText。
  - 点着的自爆丧尸会发红光、留焦痕。
  - HUD 显示打断进度。
  - 踩肩落点有墨痕。
- **界面换皮**　四个纸面页（奖励页、整备卷、医疗站与补给终端、撤离战报卷）的深色条和紫色标签换成纸面配色。HUD 主面板补了描边，罗盘改成深底，涌动条改用 HUD 配色。布局没动。前后对比图在 `docs/design/zombie-mode/界面换风格对比_2026-12-08/`，owner 已批（「可以，部署」）。
- **复审整改**
  - 尸团还在时本波不结算。
  - Boss 召集每波最多 3 团，两团间隔不少于 20 秒，Boss 死后不再召。
  - 合围收网由任意精英或大块头发令。
  - 尸球碰到安全区边缘会滑开；在安全区里不受配合和尸团伤害。
  - 碾压、雪崩、蛇咬带 3 点穿甲。
  - 打垮尸团后，下次选卡多一张。
  - 尸团在场时只剩人体炮弹，最多同时 1 发。
  - 尸蛇勒紧要求真正围住。
  - 普通丧尸生命每周期 +12%，上限 ×2.2。
  - 点燃的自爆丧尸死后不再二次爆炸。
  - 集结距离改为 11–14 米。
- **实测修的**
  - 尸堆整团显示成红网格：隔墙透视材质被层层叠画，已去掉。
  - 一座尸山原本有 180 个批次，按材质合批后降到 12 个。
  - 尸墙在空地上摆不出来：主角跟前 3 米不再查树。
  - `Bark` 自己写了反射，改走 `BossRushOfficialAudio.TryPost`。
- **验证**
  - 正式构建只编译，0 错误。全量守卫 831/831 通过。
  - `ZombieModeHordeFormationGuard` 第 8 条做过反向验证：转红后按字节还原。
  - 尸潮执行回归 10/10 通过。`ZombieModeWaveRuntime` 补了 `horde` 桩，并新增一条「尸团在场不结算、散了才结算」的断言；`ZombieModeSpawnRuntime` 补了 `armorPiercing` 桩。
  - 中英 Wiki 和站点副本已更新。
- **横幅迟到**　选卡页挡住横幅时原先停着计时，选完卡才冒出过时的「第 N 波已肃清」。现在挡住的时间也算寿命，副本里已确认不再补演。
- **隔离副本 L3**　四种巨型形态各起一次，截图自看：
  - 尸球压到主角身上时约占八成屏幕。
  - 尸山整座入镜约占七成。
  - 尸蛇收紧后能圈住主角。
  - 尸墙在空地上推进。

  隐藏窗口下尸山有尸堆时 27.6 帧，藏起尸堆时 28.5 帧，目标 30 帧，只作相对比较。
- **未覆盖**　以下项目没有实机验证：
  - Boss 召集上限
  - 多一张选卡
  - 安全区免伤
  - 真人手感
  - 真机帧数

  owner 批过对比图后部署正式构建：DLL AC398609，已逐字节核对；83 个资源包按 SHA-256 核对一致。代码未提交。

## 2026-12-08 尸潮尸团与组合技落地 + 断界戟挑飞后掉落箱悬空（COMPAT，L2 + 隔离进程 L3）

- **来由**　owner 12-08 拍板四种尸团（尸墙、尸蛇、尸球、尸山）和四个组合技（人体炮弹、踩肩扑击、点火连爆、合围收网），要求明显更难、递进出场、压迫恐怖、一次做完。定稿见 `docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md`，实机后的偏差记在 §11 第 9～15 条。另有玩家反馈：「断界戟会把 Boss 的盒子打到天上拿不到」。
- **尸团与组合技**　新增 `ZombieMode/ZombieModeHorde*.cs`，包括规则、调度、四种形态、组合技、成员接管、假体与特效。另加 `ZombieModeRuntimeModule_Horde.cs` 和中英本地化。状态归 `ZombieModeHordeRuntime`，没有新增宿主 partial。出场节奏：第 7 波起每轮第 2、4 波各一团，第 16 波起每个普通波都有；Boss 在 60% 和 30% 血时各召一次招牌尸团。打散奖励涌动和 1 枚支援令；击溃奖励涌动、2 枚支援令和精英匣。新守卫 `ZombieModeHordeFormationGuard`，新规则夹具 `tests/fixtures/ZombieModeHordeRules`。
- **实机调校**　尸墙要找到整面墙站得下的集结点（`WallLaneClear`），贴脸后不再判掉队。尸球低速碰到障碍会顺着滑开；碾压把人往侧前方甩，碾完先直冲 1 秒再掉头。尸蛇松开后挑能走通的方向退开。踩肩改为冲刺丧尸进到 3 米内就一跃上肩，1.5 秒冲不进就放弃。合围按尸群来的方向分三组，沿外圈绕 3～5 秒再收网，只抽调和主角之间不隔墙的丧尸。
- **顺手修**　点火连爆的自爆，以及原有自定义自爆者的自伤，都补了 `ignoreArmor`。丧尸身上有 2 点护甲，原先自伤只掉一半血，炸完还活着（实测 56 → 27.5）。原有自爆者是同一根因，一并修好。
- **断界戟**　二段上挑直接改目标的根坐标。Boss 死在半空时，官方尸体箱和 BossRush 奖励箱都建在尸体当前位置，而官方交互只在玩家脚下 0.5 米处找交互物，所以够不着。现在由 `FenHuangComboManager` 记下目标离地前的地面高度，官方 `OnDead` 前缀的第一行把死在半空的目标放回地面，然后才建箱；没有挑飞中的目标时 O(1) 返回。新增的两处 catch 带 DevLog（空 catch 预算 967/968）。`EclipseBloomIntegrationGuard`、`SandstormChampionCombatGuard` 和两份夹具替身已同步前缀新增的第一行。
- **验证**　正式只编译 0 错误。全量守卫 831/831 通过。执行回归 15 组全过：ZombieModeHordeRules、尸潮 10 组、ResidualSunShield、EclipseBloomRuntime、AuditCombatSeptember、SkyIslandCombatRuntime；后两组需要设置游戏 DLL 环境变量。中英 Wiki、站点副本与 2.8.0 日志底稿已补，站点 vitepress 构建通过。
- **隔离副本 L3**　四种形态各起一次并打到结束：
  - 尸山按 14/10/4 加山主成型，每 3 秒扔一只丧尸，逐层塌落后雪崩，判击溃并出精英匣。
  - 尸墙在空地上 8 面盾顶了 11 秒并打出盾击；出生点院子里正确地不成型。
  - 尸球碾压后直冲 1 秒再掉头，两次碾压至少隔 2.4 秒，撞墙炸散。
  - 尸蛇完成缠绕、收紧、退到 9 米，被打断成 7 节和 5 节两条，击溃后给奖。

  组合技由普通丧尸代演冲刺、毒疫、自爆和号令：人体炮弹自然触发并落到主角身上，踩肩一跃上肩，点火连爆的连锁成立并结算 3 次击杀，合围 3 秒内分出三组再收网。断界戟挑飞后击杀，掉落箱离地 0.10 米（对照组 3.12 米）。
- **未覆盖**　Boss 60% / 30% 召集只有规则回归；真特殊丧尸参与组合技与真人手感待 owner 实机。正式构建已部署（DLL 08C6A7F2，83 个资源包核对一致），代码未提交。

## 2026-12-08 近期提交复审整改（CR-2026-12-08-015～027，COMPAT）

- **015、021、022**　险境战规和 HUD 随整局主场景存活。竞技场清理只结束出征令战规。险境换层时清理旧楼层的世界天灾，保留血债与计时。已经生成且存活的追猎者调整到新楼层的可达位置，击杀使用独立本地化键。
- **016、018、023、024**　多选节点记录已选临时 NPC，末选完成后按顺序交付。守塔、尸巢、猎杀和空投仍在战斗阶段补怪，歼敌波按剩余击杀数收尾。精英匣有可读库存时只折算剩余物品，空匣给零。腐化契约中英文卡面取实时调参。
- **017、019、027**　百兽厅借用独立的官方脱困历史，离厅恢复原来的基地记录。自动重铸时固定当前目标立即停手。图鉴按官方首领预设判断阵营，同键的任务 NPC 不再把小明分入「其它」。
- **020、026**　天空岛血债期间不提供眠苔的报价与付费回血。蚀日花冠恢复原版击杀身份后按险境首领档追加掉落，专属残日盾片照实例结算。
- **025**　临时叮当购货或重铸、羽织治疗及阿稳收费服务沿用终端的战地支援令口径，每笔扣一枚。取回全部物品至少完成一项收费交付才保留扣款。中英文 Wiki 与站点副本同步。
- **复验**　Windows 正式版和 Dev 版隔离编译各 0 错误、0 警告。830 项守卫经全量检查和定向复跑均通过。中英文 Wiki 构建与 80 项导航检查通过，315 页的 67,495 个引用无缺失、无断锚。交易、掉落、战规归属与服务布局的相关守卫均做过反向验证。
- **隔离 Unity**　J-Lab Ⅹ 档双向换层后保留同一 HUD 与战规，血债仍有效，回基地后都清理。为迁移探针先放入一名普通敌人提供模板，生产代码生成三名各用独立险境键的追猎者。把这三名原队员挂到第二层后返回第一层，三名原队员全部重新激活，已生成总数仍为三。用构造的普通波多选状态验证先选羽织会在末选后生成，守塔和空投的补怪计时继续推进，Ⅲ 档卡面正确显示 ×2.00 结算与 +15% 移速。实测临时 NPC 扣一枚支援令、余额不足拒绝交易、失败退款，战果积分保持原值。百兽厅内外的脱困、固定目标后停止重铸收费和小明归入 Scav 也已实机复验。本轮实机使用无图形模式。
- **执行回归**　共 176/177 组通过，含同步支援令替身后复跑通过的 AuditDecemberWorld。EclipseBloomParticles 的 Unity Editor 在脚本编译与 IL 后处理阶段连续两次超时，未产出粒子测试结果。EclipseBloomRuntime 与 ResidualSunShield 通过，覆盖花冠的死亡与掉落接线。

## 2026-12-08 v2.8.0 工作区复核全修：尸潮零通货收口、险境掉落改口径、护士铃补位（COMPAT、SCHEMA+）

- **CR-001（险境掉落）**　「爆率 +N」改按原有件数补：多出件数 = 原件数 × 额外掉率，整数部分必给、小数部分按概率；小兵与箱子最多 +4，首领按至少 2 件计、最多 +6。每件按已有物品的品质抽样，抬到品质下限后夹到地图上限（天空岛 6，其余 8，自研箱另守箱子上限），没有候选时最多往下退三档；天空岛另守单件 10 万价值上限。owner 授权「全部修、可直接优化」，未另调经济数值。
- **CR-002（尸潮零通货 · 腐化）**　owner 确认是自己的方向，不回现金。D7 两项升级改接新系统：开局净化每级开局涌动充能 +25%，终端折扣每级每波多 1 次征用，删掉两个死函数，存档字段名不变（契约已登记）。熔炼与回收预览的涌动共用 `ScaleZombieModeSurgeEssence`。Wiki、repowiki 与设计文档 §27 的数值对齐 `ZombieModeTuning`。血脉火花改成 16 个循环复用。
- **CR-003**　七组回归补夹具：AffixCombat、LegacyArenaEntry、ModuleOwnerCleanup、RuntimeOwnership（另加精英匣波次清理 4 项），以及全量回归里才暴露的 ZombieModeHostOwners、ZombieModeSafeZoneRuntime、ZombieModeStarterRuntime（各加一条断言：契约档位跨新局重置、未解锁流派退回枪械、猎杀目标精英被推出圈外而不是清掉）。ZombieModeWaveRuntime 加超时不致死场景，NpcAuditFixes 的护士铃扩到 9 个场景。新增守卫 `ZombieModeCorruptionRunGuard`，`RaidTiersGuard` 加掉落比例与上限、地图品质与价值上限、中立不加、护卫追加、同图切子场景保留会话的断言。新守卫与新回归都做过反向验证。
- **CR-004、005、011**　契约档位在新局重置前取出、重置后写回。目标超时扣血改用 `SetHealth` 直接设值、至少留 1 点，不经 `Hurt` 的元素系数。一键熔炼跳过投掷物手雷。
- **CR-006、007、008**　同一张图切子场景时保留整局，不重抽诅咒、不再派追猎、不清加时与血债；迷宫的档位随 37 号。Ⅵ–Ⅹ 档首领的护卫追加在原词缀之后，拉回间隔 1.5 秒。尸体追加件守地图品质上限与天空岛价值上限。
- **CR-009、010**　护士铃：羽织在 40 m 外时先挪到玩家画面外的接近点再跑来；跑不起来或没跑到，就直接到玩家身边；对话或剧情打断时静默进冷却；按水平 4 m、高差 2.5 m 判到达。补领不限基地，主角身上、仓库存档快照和待领缓冲区都没有铃时就能再领。铃只在七张官方出击图能用。
- **CR-012**　撤掉提前建好的 v2.7.5 日志页、高亮条目与 catalog 行，原稿移到 `docs/changelog/v2.8.0-draft/` 作 2.8.0 底稿；上线前按 v2.7.2 样板压篇幅、去掉物品编号。不改 info.ini。
- **CR-013**　`docs/contracts.md` §3 登记 `BossRush_RaidTiers_v1`、`BossRush_ZombieMode_Meta_v1`。repowiki 补图鉴阵营分栏与地区栏、星阙两个宝石槽、险境新口径。
- **CR-014**　尸潮终端去掉深色底，徽章与熔炉条改成焦纸底、铜框、墨字。羁绊详情不加按键，改成终端第三个页签「七系羁绊」，七系全列、零张也显示还差几张；HUD 只在获得或升级时短暂展开。
- **小项**
  - 尸潮：放大后的手雷不再伤自己；工兵与爆破手也掉弹药；安全区清场不清猎杀目标精英，猎杀只认结算过的死亡；空投箱销毁前先关界面；未解锁的职业在入口退回枪手。
  - 险境：官方下雨雪或血月时收起自绘降水与险境天色；巢穴主创建成功后才缩放；局外不排延迟队列；三个掉落入口包 try；追猎各用一份克隆模板；中立角色不缩放也不加掉落；Wiki 里Ⅷ 档的写法改正；天空岛与末班编组站的档位弹窗在确认出发时再核条件。
  - 护士铃：说明与台词改成短句、不讲机制；ID 表改为第一次聊天赠予。
  - 图鉴：五个官方阵营名统一取 `FactionDisplayHelper`；只看未收集为空时提示「已全部收集」；`BestiaryLairAct` 的静态集合随模块清理；空页提示占一个卡片格子会折成两行，改成单行居中。计划外的百兽志地区栏保留，最多两行。
- **验证**　正式与 Dev 只编译均 0 错误 0 警告。全量守卫 830/830。全量执行回归 177/177：首轮 174 通过，另 3 组缺这批新成员的桩，补上后通过。新守卫、新断言都做过反向验证：改坏生产代码后转红，按字节还原。Wiki 构建与 80 项导航检查通过，RSS 不含 v2.7.5。隔离副本实测（L3）：图鉴八个阵营页签、百兽志两行地区栏显示正常；BEAR 空页提示折行已修，复看为单行。尸潮终端「七系羁绊」七行与「异变熔炉」均为纸底，无截断。正式构建已部署，DLL 142F7F1D，83 个资源包核对一致。护士铃远距补位与对话打断、险境掉落与同图切子场景、尸潮整局流程要实机出击才能看到，未覆盖。修复代码未提交。

## 2026-12-07 v2.7.5 审查修复（COMPAT、SCHEMA+、OPERATIONAL）

- **CR-001**　确认并移除公开 `main` 中的唯一误提交 `713ee264`。清理版 `b346a184` 以 `598bde84` 为父提交，只新增 WorkBuddy 本地文件忽略规则。其余公开分支及标签校验一致。两个导出对象经匿名 GitHub API 仍返回 200，已提交并核对 GitHub 支持工单，平台侧清理待确认。
- **CR-002、003、005、006**　险境按官方成功撤离通知按局登记并去重。首领词缀的衍生单位使用独立非首领预设。在场敌人与后续生成的敌人共用超时伤害倍率。追猎首次或部分生成失败时只补缺少的名额。
- **CR-004、009、010**　先提交猎杀精英目标再开始异步生成，按实际刷出的精英计目标，全部失败时切回正常清怪，旧波回调不修改新波。战死和撤离均按已完成波次结算勋章。爆破手的破片扩爆增益应用于玩家投掷的原版伤害型手雷。
- **CR-007、008**　羽织在血债期间仅清可治疗的减益，并据此报价与扣费。召唤铃从实际抵达起计 180 秒，寻路失败、中断或 20 秒未抵达可重试。
- **CR-011、012**　百兽志补猎物时保留已选猎手，实际刷出后计补刷次数。货堆长虫的近战判定使用尾节球心，同一次挥砍对共用受击体只结算一次。
- **验证**　正式版与 Dev 版使用本机游戏程序集隔离编译，26 组执行回归通过。全量守卫有 828 项一次通过，台账索引位置修正后复查通过。中英文 Wiki 构建、80 项导航及链接检查通过。隔离游戏在零号区实际生成 2 只猎杀精英，确认原版手雷两层加成和在局外还原，并确认尾节近战补丁成功安装。险境完整撤离、护士实际寻路和货堆长虫逐节挥砍仍需实机覆盖。修复代码保留在工作区。

## 2026-12-05 百兽厅卡脚、M 地图、考古学家第三项与不再退开（COMPAT / SCHEMA+，L2 + 隔离进程 L3）

- **来由**：owner 实机：「发现有很多地方还是会卡脚」「记得加上地图，要好看一点」「考古学家的聊天改成第一次就触发并且触发了之后增加一个排在第三位选项“百兽厅”」「靠近考古学家它会离开一步导致和他交互比较困难」。
- **卡脚**：新加贴墙滑测试（`docs/design/beast-hall/live/check.py snag`）。直着跑不卡；贴墙按键 5542 次卡住 242 次。原因是墙线按 0.25 米格子描的锯齿、115 圈墙朝向反了（单面碰撞）、几处只比人宽一点的窄兜。`tools/beast_hall_collision.py` 改成墙线先抹圆、朝向按抹圆前多数线段定、可走范围做一次开运算（封掉 6.2 平方米窄兜）。复查：直跑 20318 次卡住 0，贴墙滑 94 次（多是死角），边界外冲 0 漏出。
- **地图**：Blender 正上方渲厅的俯视图，`tools/beast_hall_map.py` 转世界北向、沿外圈羽化、描墨色虚线，出 `Assets/Bestiary/Hollow/hall_map.png`。`BeastHollowMap` 进厅时租官方地图数据（复用石堡前哨的租约），标九处群系「认得几种」和官方的「你」，第一次打开把整个厅缩放到标题下面；出厅还原基地地图、标题和玩家原来的缩放。不写官方地图标记，右键不落点。
- **地图钩子合并**：石堡前哨的四个官方地图补丁挪到 `Utilities/MiniMapLeaseHooks.cs`，前哨和百兽厅共用，同一时刻一个 owner。
- **顺手修**：官方地图点登记表是 List，前哨的点在停用状态下 Setup 再启用，每个点登记两回；离场只退一回，地图上留下目标已销毁的条目，每帧空引用。百兽厅第一版也犯了，实测抓到后两边都改成先启用再 Setup，守卫加了这一条。
- **考古学家**：第一次聊天就邀请去百兽厅；邀请过（或去过、聊过两次以上的旧档）以后，身上多一项「百兽厅」，排在「聊天」「任务」后面，在厅里不显示。存档加 `invited` 键，旧档默认 false。
- **同行者**：厅里考古学家离你 1.15 米以内就退一步的逻辑删掉，走到身边就站住。
- **验证**：全量守卫 825 通过；`StoneOutpostMapOwnershipGuard` 4 处破坏全部转红（拆景顺序、Release、部署 png、停用着 Setup）。全量执行回归 176 / 1，唯一红 `TidegateExportOrigin` 是本地 HTTP 夹具连接被 Windows 中止（WinError 10053，此前已记为环境问题，本次没碰相关文件）。隔离副本：进厅开地图看过标题、九处标签、「你」、取景；开着地图出厅，地图点全部退还、无空引用，基地地图、标题、缩放复原；第一次聊天出邀请、记下 invited，之后选项为「聊天」「任务」「百兽厅」，点「百兽厅」弹确认框。正式编译 0 错误 0 警告，DLL 9F250527 已部署，`BeastHollow.json`、`hall_map.png`、墙体碰撞与游戏目录逐字节一致。未提交。真人手感（贴墙走、和考古学家说话）待 owner 实机。
- **待办**：下一版更新日志要写（地图、第一次聊天就邀请、第三项「百兽厅」、卡脚）。

## 2026-12-04 百兽厅按 Three.js v3 复核并修复（COMPAT、SCHEMA+，L2、L3）

- **范围**　BH-V3-01～05。游戏内正式安装作为修复前基线，在独立的真实 Unity 进程中加载 Windows 正式构建与对应资源。
- **布局与渲染**　恢复出生取景、八室的明暗过渡、全景可视距离和外崖渐暗。定稿导出增加展品静止变换、配色、发光、动作、菌林分件和洞壁纹理。旧布局仍有原展示路径。
- **展品与反馈**　89 种黑影、89 种已认识展品逐个配对；货堆长虫四节，未知展品使用共享边光。实测收集进度与灯数一致，满进度才睁眼；追踪菌林、蛋窝、环境声事件和出厅清理。
- **玩家路径**　实测第二次聊天弹出邀约，确认后进厅。等官方对话选项可接收输入，先后开启和关闭环境声，再选返回，基地输入恢复。4,416 次边界外冲无越界或坠落，24 名角色共走 5,024 段，卡住和坠落均为 0。
- **复核**　[实机报告含逐区前后图、89 组近照、运动和碰撞结果、同步渲染耗时与构建指纹](docs/reports/reviews/BeastHall-Parity-20261204.html)。交付包按本机原安装筛出变化的文件，各条目与隔离游戏实测文件逐字节核对。

## 2026-12-04 重铸与词缀锻造界面重做，出 Max 后停手、一直洗到出 Max（COMPAT，L2 + 隔离进程 L3）

- **来由**：owner 要求像泰拉瑞亚那样，出 Max / Min 后停一下，免得连点错过；再加一个一直重铸到出 Max 的办法；界面改成和已有界面一样的风格，不再给官方界面打补丁。
- **界面**：自绘纸底。左边装备列表，中间锻台，右边属性标尺或词缀卡。官方分解界面的补丁全部删掉。
- **第二轮打磨**：重铸和词缀锻造成了两个页签，不用关了重开；词缀页列出这件能随机到的词缀；属性行去掉方框，数值和变化分列，百分比属性的变化也写百分比；倾向滑条从中间往两边画。共享滑条的手柄被拉成长方块，一并修好（丧尸模式、Mode H 的滑条也变了样）。
- **第三轮打磨**：落一锤有锤子砸下、装备烧红、迸火星；出 Max 等锤子抬起再盖印、刻度环转金；固定属性是淬火，词缀一张张显影。列表加「身上」一栏，指着装备写名字；停手时按钮从左往右回满；盯着一条时写保底进度；连洗中按 Esc 只停手，再按才关。隔离进程逐帧看过，连洗与单次重铸没有掉帧，手里的枪重铸后伤害当场变。
- **停手与连洗**：抽到目标后按钮停用 1 秒。点一条属性就只盯它，连洗到出 Max 为止；每次照常扣费，停下时报次数和总花费。
- **为什么要选目标**：隔离进程各洗 200 次，幅度和倾向拉满时 AK-103 有 67% 的重铸会带出某条 Max，噬魂挽歌 84%，不选目标几乎次次停。
- **顺手修**：近战体力消耗、冰 / 灵承伤倍率、被发现距离系数被当成越高越好，保底会往坏处顶；现按越低越好算。已经洗出来的数值不变。
- **验证**：隔离进程真实点击：连洗停在上限，实扣与记账一致；停手期间连点不扣钱；手动停、关界面后不再扣钱；固定、解除、词缀随机与锁定正常。中英文、空列表、60 件仓库都看过。`ReforgeUIFeelGuard` 12 处破坏全部转红。改动未部署。
- **待办**：下一版更新日志要写。

## 2026-12-04 考古学家、百兽的蛋、巢穴主招牌动作与生态入镜（SCHEMA+ / COMPAT，L2 + 隔离进程 L3）

- **来由**：owner 看完百兽志问答后「都做吧」，另要考古学家 NPC、百兽厅、百兽掉自己的蛋。
- **考古学家**：住基地，首次见面送鸭皇图鉴；官方任务 590219–590223；聊天可去百兽厅。新存档键 `BossRush_Archaeologist_v1`。
- **巢穴主**（CR-2026-12-02-020）：锈泥团分裂、货堆长虫断节、漂浮培养舱下潜、雷云团散聚。顺手修好贴脸不出招、投掷型不保持距离、贴脸时手下补不出来。
- **生态**：一趟最多两场追猎或翻尸体在玩家附近演；三张 Mod 图补齐习性；5 个和别家重复的招式换掉，理货组长改成砸货。
- **百兽的蛋**：每种都有小几率掉，越好看越难得；孵出来照它自己的样子。
- **修了一个差点漏掉的问题**：「雾里走」没过数据校验，整张数据表被拒收、退回内置兜底；校验已放宽。
- **百兽厅**：owner 认可原型画面后，场景进 Blender、打包接进游戏，换掉旧地景。重建步骤与审核结果在 `docs/design/beast-hall/`。
- **头顶名字**：百兽的名字改走官方头顶名字。顺手查出叮当、羽织等友好角色的头顶名字一直没亮过（克隆的官方血条原件是关着的），已修。
- **咬人箱**：不再随机戴南瓜。
- **验证**：全量守卫、回归全部通过，正式编译 0 错误 0 警告，Wiki 站点构建通过；隔离副本看过巢穴主四家动作、任务页、图鉴「手记」、挥刀只算一次，百兽厅按自审清单全审（89 只近拍、边界 4416 处、走遍全图、进出三次）。DLL 7F6EBA5C 已部署，未提交，等 owner 实机看。

## 2026-12-03 丧尸 Boss、纸底界面与图鉴立绘审核全修（CR-2026-12-03-029～041；COMPAT，L2 + 隔离进程 L3）

- **来由**：owner「全面审核并看看图鉴里是否都有立绘了」。
- **图鉴立绘**：常驻 55 条本来就齐；另有 16 只打过才出现的 Boss（天空岛 14、潮闸镇、末班编组站）一直没图，都在隔离游戏里刷出真 Boss 拍摄抠底。`codex_portraits` 重打为 292 张。隔离进程全解锁后翻完：Boss 页 71 条、百兽志 89 家族与 19 种小动物，缺图 0。
- **丧尸 Boss**：毒沼、毒云、突进从第一帧就按真实判定半径描边；远程丧尸的武器回到手上；换脸不再放大爆头判定；暂停时特效停住；缺件不再连累名字与图标；出场先备好地面贴图。
- **界面**：禁用按钮、深色面板上的描边与按钮、许愿台和遗种巢等处看不清的小字。成就弹窗维持浅纸。
- **重铸台**：丧尸模式里临时哥布林离开时界面没清干净，词缀面板会叠进下一次重铸；词缀页的「F」键帽被标签覆盖。
- **验证**：隔离回归 177 项全过；全量守卫 826 项，红的两项（台账行数、停留时长写法）改完单跑通过；正式与 Dev 编译 0 错误。40 张页面离线重画逐张对比，重铸台两页在隔离进程看过。暂停、缺件、巨坦护身三处只有代码证据。
- **部署**：DLL `C1F97F62` 与新立绘包，从只含本节改动的干净工作树编出，不含同一工作区里百兽志的未提交改动。换下的两份在 `Build/deploy-backup-20261203/`。
- **L3（owner 看）**：鸭皇图鉴翻到底有没有缺图；丧尸第 5 波起的 Boss 预警圈是否一出现就看得清边。

## 2026-12-03 百兽志图钉、取景与首次特效（COMPAT）

- 地图跟随演练原先仅移动玩家。金羽鸭停留原地时，正常的图钉也会被判失败。改为移动本步已登记的领队，使用同一个官方标记核对位置、语言重发与击倒摘除。隔离实机 `20261203_140223_554` 的图钉 9 移动 24.87 米，最终偏差 0.14 米，发布版本 1 → 2，摘除后为 0 枚。
- 日报用例遇到距离出刊还有 32 分钟时，原来的 30 分钟等待会提前退出。后续隔离整轮又遇到剩余 34 分钟，超过第二版的 33 分钟等待。现按日报余时加两分钟，等候上限 50 分钟，另留一分钟给返程和问候。停表仍提前退出。执行回归覆盖第 2040 秒出刊、停表、取消及到期；实际表超出整步预算一秒时守卫转红，恢复后通过。
- 九把武器各三次打击感的演练改为逐次核对同步反馈，把让出游戏帧期间其他角色的反馈单列。隔离生产协程实跑覆盖“额外帧间反馈”和“一次漏记加一次重复记抵消”的情况。
- 家族、编队与群飞的近照改用主体网格预测站位，并核对实际落地后的连续可见时间。独立回放 `20261203_135253_502` 的灯笼鸭、金羽鸭通过；`20261203_135825_007` 的岚雀群和星屑群留下截图供目检。
- 通用特效的 2 毫秒首发预算在隔离游戏中可复现超限。出击期间分帧准备实际会用的火焰粒子、线条、灯和发声体。切图和卸载回收未使用的对象。对提前回收与取消路径做了九次反向破坏验证。完整步骤、待目检项与后续性能读数见 `docs/reports/reviews/百兽志截图与隔离复验-2026-12-03.md`。

- 12 月 4 日凌晨复核：真实日报从第 6 期到第 7 期，确认当期头条；九把武器逐次反馈 27/27。三次进实验室实测同一随从回血并核对原领队的用招次数，三次风暴区远距收回均未增加击杀。正式包普通进零号区自然刷出弹弓鸭，回基地后未使用的预备对象归零。826 项守卫与五组隔离执行回归通过。完整回合结果和仍待目检的项目记在上述报告内。

- 失物掉落演练里，`20261203_165157_936` 的粮贼 -821228 已偷到物品，后续按距离选中同家族的 -850962。原持有者仍活着，所以地面自然没有这件物品。P11_THIEF_DOWN 现按生产失物格的 Held 状态和角色引用找持有者，回归同时覆盖同家族复用格号、物品已落地。

- 绕行和拟态演练先找能站得下玩家与原角色的场地。农场拟态在玩家靠近前已有箱体，受击和胶带各用独立目标。三个隔离进程各跑 16 步，均为 11 PASS、5 项待目检、0 FAIL，各有 6 张截图。详情与报告号见上述复验报告。
- 同一阶段完成进图和返程时，演练在成功核对群系时保存出击对象。相同的 15 步旌旗场景修订前只有基地清理失败，修订后 15 步全部通过。风痕贴身时用移动角色取景；两次分别连续观察 0.81 秒后击倒原目标，都按预期结算三枚风暴结晶、摘除图钉并产生一盏收场灯。

## 2026-12-03 丧尸模式五只 Boss 外观与招式特效重做（COMPAT，L2 + 隔离进程 L3）

- **来由**：owner「这几个丧尸 boss 是不是特效太差了？需要重做」。原来是荧光绿丧尸插几片纯色锥体，脚下套一圈霓虹光。
- **外观**：24 件自建低模跟着骨骼走：巨坦石肩石拳、追猎宽檐帽与爪、尸群三颗寄生头（分裂时逐颗爆掉）、盾卫牛角盔与骨盾、腐蚀蘑菇帽。官方有五种丧尸共用 `Cname_Zombie`，身子先统一再穿部件，取到哪一种都一样。
- **招式**：地裂岩浆、血痕爪印、毒沼长蘑菇、黏液毒径、毒云，护身石块与骨墙，碎块与死亡散落。手绘贴图进图标包；换画失败时原来的预警圆盘照旧显示。
- **不变**：数值、判定半径、起手与冷却时间、掉落、图鉴键。
- **资源**：`production_icons` 重打为 786 张（新增 5 张，其余名单不变）；五张图鉴立绘按新外观重拍，`codex_portraits` 重打；作者工程里两张立绘的导入上限 2048 改回 512。
- **验证**：隔离副本里逐招截图看过，没碰玩家存档与正式安装。`ZombieModeBossPresentationGuard` 10 处破坏全部转红；全量守卫 826/826；丧尸模式 9 项与相关执行回归通过（`IntegrationThirdReviewFixes` 夹具补了新类型的桩）。
- **L3（owner 看）**：打到第 5 波起的 Boss 波。不合格：Boss 是荧光绿、身上缺件、预警圈看不清或消失、毒沼在场太黑看不见自己、Boss 出场那一下明显卡顿。官方爆炸特效叠在砸地上的合成效果没看过。
- **部署**：正式构建 DLL `53B833FD`，图标包、立绘包与 24 件模型逐件哈希一致；带着同一工作区里百兽志、遗种巢与界面换纸底的未提交改动。换下的 DLL 在 `Build/deploy-backup-20261203/BossRush-2CC09043.dll`。
- **待办**：下一版更新日志要写。

## 2026-12-03 全项目界面换成天空岛纸底（COMPAT，L2 + 离线画面，正式构建已部署，鸭皇图鉴在隔离进程看过）

- **来由**：owner 嫌满屏金边土、黑底方板普通；看过几版后选天空岛的亮调子：背景自然铺满、不为图留空、不改布局。鸭皇图鉴按认可的示意图重做。
- **做法**：只动共享层与颜色。面板由 `BossRushPaperSheet` 铺撕边纸（底画 `skyisland_paper.png`，缺图退成渐变）；`BossRushUIColors` 改浅纸深字；新增 `BossRushHudColors` 给战斗画面、深色遮罩、插图与官方深色界面（重铸台）上的字；分段与页签不描框，选中是朱砂下划线。
- **刻意不变**：战斗中的常驻 HUD、头顶条、横幅仍是深底浅字；各页布局不动（图鉴除外）。
- **守卫**：`BossRushInkThemeGuard`、`SkyIslandUiContrastGuard`、`PetNestChromaGuard`、`DailyReportPresentationGuard`、`ModSpritesGuard` 等随结构更新，各带反向用例。7 个夹具桩补 `BossRushHudColors`。
- **验证**：全量守卫 826/826；正式真编译（仅编译）0 错误；受影响的执行回归全过（缺 Unity 包的两组粒子回归未跑）。用真实界面代码在 Unity 里离线画了 40 张页面逐张看过。
- **图鉴立绘（同日追加）**：目录 55 条里缺图的只有冠军之影、蚀日花冠两条；泥巴、老吴是带底色的方形截图，5 只丧尸 Boss 是手绘。9 张都改成在隔离游戏进程里刷出真 Boss 拍摄、抠底（512² 透明），`codex_portraits` 重打为 276 张（新增 2、改 7、其余逐字节不变）并已部署；旧图在 `Build/codex-portrait-backup-20261203/`。站点立绘同步。百兽志页签仍用画师立绘。
- **部署**：正式构建 DLL `2CC09043`（不含 F3 与测试台；带着同一工作区里百兽志、遗种巢的未提交改动），换下的 Dev DLL 在 `Build/deploy-backup-20261203/`。
- **L3（owner 看）**：逐页打开鸭皇图鉴、出征令、冒险家日志、收藏册、日报、许愿台、遗种巢、鸭王争霸、丧尸模式各面板、天空岛对话。不合格：浅字压浅纸、深字压夜景看不清，面板仍是黑底金框，撕边被裁成直线，小弹窗里岛挤成一团，HUD 变成浅底。

## 2026-12-03 遗种巢重做成「伙伴」（SCHEMA+ / COMPAT，L2 + 隔离进程 L3）

- **来由**：owner「不想交互按键这么多」「明确宠物的定位」「出征会死亡这种请直接删掉」「参照洛克王国的界面、交互和优点」，另要自家 Boss 的立绘换成游戏内实际模型。
- **规则**：崽不会死也不会丢。被打趴躺下歇 45 秒，起来回到 60% 生命；战痕、治疤、重伤退场、远征真死与成败全部取消。自己出门三档（10 / 30 / 60 分钟）都平安回来且有收获。老档走丢的崽在图鉴页「接它们回家」。存档键、版本、枚举取值不变。
- **交互**：巢一项、崽身上一项「背包」；其余进面板或 Tab 菜单的「伙伴」。面板四页签变三页签，伙伴页改成头像盒子 + 大立绘 + 六维属性卡，一屏一个主操作。
- **立绘**：龙皇、龙裔、幽灵女巫在隔离的游戏进程里按真实底模与装备生成后拍摄，替换 `Assets/ui/Codex` 三张与站点三张 webp；`codex_portraits` 重打，274 张里只有这三张字节变化。
- **隔离实机（未碰玩家存档与正式安装）**：物理副本 + `-batchmode -force-d3d11`，无窗口也能渲染。跑过孵化入巢、点「跟我走」、基地与零号区跟随、被打趴后 45.6 秒起身到 622/1036.8、三页面板与状态牌截图。发现并修掉：提示条压住「派出去」按钮（520 → 420 宽），歇着的崽看不出在歇（改为躺平）。
- **待办**：成就「自己会回家」图标暂借「第一声嘎」，等画师；下一版更新日志要写；手感、演出与声音由 owner 看（清单 `M_PETNEST_*`）。明细见 repowiki《遗种巢系统》同日节。

## 2026-12-03 崽的活人感与陪伴（SCHEMA+ / COMPAT，L2 + 隔离进程 L3）

- **来由**：owner「学习洛克王国里面是如何让精灵有活着的感觉的，全面优化我们崽的活人感，并尽可能的弄成一个可以陪伴你的伙伴」。
- **内容**：崽会坐到你身边、睡着、应「嘎嘎叫！」并跑回来、翻箱子时凑近看、血低时着急、见敌示警、放倒 Boss 后庆祝；想被摸 / 想吃时，身上那一项「背包」临时换成「摸摸它 / 喂它」，不加按键。亲近四档只改它怎么待你，不给数值；亲近后每游戏日最多送一次原版小物件。旁白句子全部撤掉。
- **存档**：`PetNestPetRecord` 加 `bond`、`memories`、`lastGiftDay`，旧档按 0 / 空。
- **隔离实机修掉的问题**：应完声立刻又睡；想要东西时站原地不跟人；凑太近挡路；打完还端着枪坐下。
- **窝边（同日追加，owner「要」）**：没带出门的崽里最亲的 4 只在家活动，走近能摸；带走或派出门的半秒内收走。再追加（owner「再多元化一点」）：撤离回来跑来迎、随机两只打架、粘人的在基地里跟着你亲（同时最多 2 只），对放音乐、开枪、翻滚、打游戏机等十几种行为有反应。新增 `PetNestDen.cs`、`PetNestDenCub.cs`、`PetNestDenScenes.cs`。
- **待办**：下一版更新日志要写；叫声与手感由 owner 看（`M_PETNEST_LIFE_01`、`M_PETNEST_DEN_01`）。明细见 repowiki《遗种巢系统》同日节。

## 2026-12-03 遗种巢改版审核全修（CR-2026-12-03-019～028；COMPAT，L2 + 隔离进程 L3）

- **来由**：owner「全面审核一遍」。逐条现象与位置见 `CODE_REVIEW_FINDINGS.md` 同名节。
- **共用组件**：`DuckNpcMovement` 的跟随改为旧路线先走着、新路线算好再换；`IntegrationThirdReviewFixes` 的断言随之改为「旧回调不能顶掉新请求」，破坏所有权判断仍转红。
- **实机**：隔离副本里真去零号区一趟再回来，四只依次来迎；进出卧室 14 条路线、跟随 16 处落点、到点自动翻牌均通过，没碰玩家存档与正式安装。副本已删。
- **未做**：没部署（游戏目录里的 DLL `2CC09043` 不含本节修复）；建好的游戏机、官方菜地旁的反应没实测。

## 2026-12-03 提交前收尾：F3 大文件拆分与刷怪守卫同步（SAFE，L2）

- `F3GameplayValidationAutotestActions.cs`、`…Bestiary.cs`、`…BestiaryField.cs` 超过 1200 行，代码原样拆到同一 partial 的 `…Asserts.cs`、`…BestiaryZ.cs` 与新文件 `…BestiaryOfficials.cs`，编译清单、守卫与夹具取源路径同步。
- `BestiarySpawnBudgetGuard` 按现码更新：`BestiaryRaid.Frame` 每帧至多准备一层冲击材质，五层备齐后直接返回。
- 验证：隔离正式 / Dev 真编译 0 错误 0 警告，相关守卫与 `F3ValidationExecution`、`F3AutotestJudges` 通过。

## 2026-12-03 百兽志 032448 七项失败与截图复核（COMPAT）

- 核对 402 步、99 项清单和 380 张图。捕猎目击、自然偷取、极光鸭、超距收回、驻军站位、天空岛下降和兽潮取景已修改。另修屋顶与矮障碍遮挡、两项步态取景、特效场地与岚潮横幅落盘时机。
- 隔离 D3D11 完整轮 095731 留下 352 张图，原七项均取得对应的实机动作或结算证据，天空岛下降 2.98 米、峰值 2.50 米/秒，兽潮结算 24/24。该轮另有 5 步失败，回放继续发现首帧材质加载超过 2 毫秒。独立测试档已实测现金成交、任务 111 跨进程读回，以及使用冠菌蚓真实咬钩后生成存活的冠军之影。L3 与主观体验分列在同一份截图报告中。
- Windows 正式和 Dev 构建通过，102 个 Dev 标识分离正确。全量守卫 826/826、四组相关执行回归通过。单独去掉地面和矮障碍掩码的两个反例均在预期断言转红。[截图索引与实机复验记录](docs/reports/reviews/百兽志截图与隔离复验-2026-12-03.md)。


更早的完整记录见 `archive/`；近期已闭环的大篇幅审计正文也按月份存档，当前文件保留索引与未闭环条目。 2026-12-02 百兽志 CR-011～019 已修至 L1/L2，CR-020～022 未闭环，本轮 L3 为零。四项巢穴动作、掉落、配方、恢复和最终验收逐项见[本轮修复流水](docs/reports/bestiary-autonomous-2026-12-02.md)。 2026-12-03 百兽志修复与逐项证据见[第六轮流水](docs/reports/bestiary-autonomous-2026-12-03.md)，旧轮 395 个有结论步骤与修复后证据分开记录。 测试槽 1 后续 28 项失败、2 项缺样的修复、逐步门槛和目检清单见[第七轮方案](docs/reports/reviews/百兽志第七轮修复与实机验收-2026-12-03.md)。 2026-12-03 全项目审核 009–018 及 12-02-015 局部复开共 11 项均已修至 L1/L2（COMPAT）。Windows 正式和 Dev 构建、18 组隔离回归、826/826 全量守卫及 5 项守卫反向验证全部通过。竞技场单独获隔离 L3 首扫与迟到角色样本，[逐项反例、采样与实机步骤](tests/fixtures/AuditDecemberWorld/README.md)。

## 2026-12-02 百兽志三项复审修复（COMPAT / SAFE，L1/L2）
- 新增 CR-010：小偷摘下原件先记账，关闭出击时官方待领取收据核销余量。CR-001–009 逐条状态见 CODE_REVIEW_FINDINGS 同日节。陈列和逐个拍照严查招牌、装备与缺图，排队不再逐帧延期；15 种招式都有表现。固定武器使用公开槽，换装失败回退；招牌逐网格注册，替换头盔保留耳机。两处 F3 入口已合入：家族逐件核外观、基地核仓库双端证据与未结失物；两处入口的 19 个离线输入通过，撤去接线的反例转红。全量守卫 826/826、正式 / Dev 仅编译、专项 5/5、全回归 174/177（三项环境失败），未部署或启动游戏。第五轮恢复、失物和拟态仍待同版 L3。逐项复验与实机步骤见 [修复复验](docs/reports/reviews/百兽志三项任务修复复验-2026-12-02.md)。

## 2026-12-02 百兽志 F3 第五轮中断与错误取景（COMPAT，实机复验待做）

- 槽 1，运行 `20261202_043102_040`，DLL MVID `f91b7503-1a30-4ff9-89c7-fbbc7bbfd43e`。表内 401 步，已结束 298 步（208 PASS、29 FAIL、61 SKIP），第 299 步 `BEST_AUTO_PC1_NEXT` 没有结果。140 张截图中可见第一人称界面、农场拟态两张照片准星附近都是同一远处带牙箱形、无法分辨现形前后、坐骑照片里主体出框。60 项等待目检，日报一项在翻潮当天，下一期才刊发。环境还原通过，测试槽快照待回基地恢复。旧日志中较早的恢复成功属于另一轮。
- 15 个取景失败涉及 12 次找不到站位和 3 次主体出屏或被墙挡。Dev 在拍摄前通过第一人称插件公开接口临时切回俯视，退出时恢复视角。家族、拟态和骑乘照在拍摄前重新锁定同一主体。拟态按真箱壳取景，骑乘状态变化会报错。招式期间持续持有官方输入，日志记录同一实例的实际施放数与可见施放数，弹弓自然命中的限时调到 90 秒。
- 天空岛 19 个固定出没点全部被拒，120 秒自然首刷和 150 秒自然拟态均无产物。大三角面内未经修饰的 ABPath 返回节点中心；现按实际起终三角面投影端点，跨面保留原拐点，沿路扫实体墙。Dev 对小岛补近环站位，J-Lab 的演练在登记刷点附近分帧寻找站位，保留正常距离、容量和导航检验。
- 炮台、拴桩在取景后再站到真正触发脱战的边界外，召唤上限只认可本个体已经召满的活随从。P3 发 8 件样品时只回收本步骤刚建的独立实例来腾格，分开报告实例化和入包失败。普通掉落实例在展示和击杀之间受保护，攻击前解除保护。浮石粉在 ECM2 实际位移入口按本帧速度限速。
- 切图归还 `500014` 的旧日志只记到 3→2。Dev 现在覆盖实际装备槽和嵌套容器，记录失物实例、件数、交付归属及实收差值；旧日志无法判明这一件最终去了哪里。两处单目标击杀已在当前表改为 1，旧轮用的是要求 2 次的表。报告把已开始未判定的步骤单列，恢复提示给出同轮 runId。
- 本地验证（L2）：Windows Dev 与正式构建均通过。已检查 Dev 包含本轮截图库与百兽志全自动入口，正式包去除该入口。全库 825 项守卫（含百兽志专项 18 项）、6 组隔离回归通过。寻路夹具在独立副本恢复单三角面拒绝逻辑及跳过末节点投影时，对应断言各自转红；共 14 项反向验证通过，生产源码的 SHA-256 前后一致。
- 实机复验条件：槽 1 回基地，先见 `AUTOTEST_RECOVERY | PASS | recovered_run=20261202_043102_040`；再确认新 Dev DLL 与用例表，运行 F3 百兽志至还原完成。优先对照 `BEST_AUTO_P11_MIMIC_FM`（箱、现形两张）、`BEST_AUTO_P11_MOUNT`（骑手与坐骑同框）、`BEST_AUTO_P11_FARM_LEAVE`（实收与基线）、`BEST_AUTO_P7_SI_FIRST`、`BEST_AUTO_P11_MIMIC_NATURAL_SI` 和 `BEST_AUTO_PC1_PUMICE`。日志中的其他模组报错各按来源归属，保留原始错误。

## 2026-12-02 百兽化外观：Tripo 第五批 33 件（官方没有模型的物品、七个拟态外壳、对照立绘补做）（COMPAT）

- **来由**：煤油灯、电线、对讲机等 12 种官方物品地上只有图标，借不到模型。owner：「用 Tripo 做」「凑够 1000 积分的量」。Tripo 网页版 33 件共 990 积分（H3.5、2K、关 PBR、关超清、去光、3 万面，余额 1260 → 270）；输入图经生图网关从画师立绘抠成单件，原件、输入图、提示词与任务 uuid 存 `ArtSource/Bestiary/tripo/glb_img/`（107–139）。`tools/bestiary_prop_mesh.py` 加第五批（白鸽转 90° 朝前），打成 `Assets/Bestiary/Bodies/prop_<键>/`。
- **接线**（数据表 `props` 与 `BestiaryCatalogProps` 内置表同步改 32 家）：马灯（提灯鸭、雾中旅人）、手信号灯（信号员）、熄灭的站台灯（站台幽客）、渔灯（提灯渔夫）、对讲机（夜班保安）、电线卷（漏电工）、铜线盘（避雷针鸭）、断电线（漏电变异体）、断束缚带（逃逸实验体）、胶带卷（打包机器蛛）、金蛋窝（金冠母鸭）、金羽（金羽鸭）、望远镜（狙击组长）、冻水壶（冻伤拾荒者）、燃料罐（清扫机器蛛）、蜂蜜罐（养蜂鸭）；七个群系的拟态外壳（行李、谷箱、鱼箱、器材箱、补给箱、电箱、云箱，挂法同零号区、仓库区）；对照立绘换掉借来的件：大帆布包（拾荒雏鸭）、弹丸袋（弹弓顽童）、铺盖卷（提灯鸭）、白鸽（换云雀）、纸箱（纸箱伏兵，原先借带牙的拟态货箱）、报纸帽与破布雨披（避雨流浪汉，原先借粮袋）、荷叶帽（泥塘鸭，换芦苇斗笠）、黄安全帽（雏鸭领班，换叉车工帽）、扇贝壳（拾贝鸭，换官方贝壳 1646）。
- **运行时**：挂头、背插槽的 Tripo 件顶替同插槽官方帽、背包的外观（`BestiaryProps.ReplacesOfficial`，同群系装备停用官方模型），官方件仍在槽里，护甲与尸体箱不变（雏鸭领班 42、流浪汉锅 59、拾荒雏鸭小学背包 37）；Dev 读回 `officialUnderGear` 一并数这些件。outfit、编号、掉落、数值不动。
- **结果**：挂招牌件的家族 49 → 63，件数 63 → 91，Tripo 模型 30 → 63，`prop_*` 目录全部有家族在用；同一模型至多两家（马灯、鱼篓、盘点夹板）。`BestiaryRules` PropTests 改计数，加「九个拟态都有外壳」「顶替件的官方件留在槽里」「不再借贝壳与云雀」。
- **验证**：全量守卫 825/825；百兽志相关守卫 18/18；隔离正式 / Dev 真编译（仅编译）0 错误 0 警告；回归 BestiaryRules、BestiaryItems PASS；Blender 出网格 BODY_PASS 33、打包 BODY_PACK_PASS 33。L2；未部署、未实机。
- **L3（owner 看）**：部署后在测试台「家族展示」逐家看这 32 家：不合格条件是招牌件漂浮、穿模、朝向反、尺寸离谱，头 / 背顶替件下面还露出官方帽或背包，迷雾里招牌件还露在外面。摆位是按插槽约定估的，尤其要看断电线（背上绕 X 转 −90°）、胶带卷（叠在打包机上）、燃料罐、白鸽、纸箱、报纸帽。

## 2026-12-02 百兽志 F3 第四轮余项九条：取景按住官方输入、拟态留距、表里两处击杀数、仓库计入失物核对（Dev 专用，SAFE）

接第四轮实机（`20261202_025042_525`）未修的九条线索，另对照同日第五轮半程（`20261202_043102_040`，已带上午的修复）。只动 Dev 代码（`#if BOSSRUSH_DEV`）与 F3 用例表，正式构建无变化。
- **贴身目标出画（`P5_LEAP`、`P11_MIMIC_LS` 0.1 m，第五轮 `P5_FLANK` / `P5_FARM_CLEAN` 第二次取景同因）**：官方镜头跟着鼠标偏（`GameCamera.UpdateAimOffsetNormal`），鼠标停在屏幕上沿时贴身 1 m 的目标落在画面 y≈0.13–0.2。取景期间 `InputManager.DisableInput` 按住官方输入（按层数计，嵌套只在最外层归还；关卡换了 InputManager 不在新的上面放开；`EndBestiaryTrial` 统一归还），镜头偏移收回 0。副作用：取景那几秒（最多约 8.5 秒）鼠标显示、引导热键不响应，F3 菜单与取消走原生按键不受影响。`F3GameplayValidationAutotestBestiaryField.cs`。
- **拟态提前现形（`P11_MIMIC_WH`）**：取景时离还装着箱子的拟态至少现形距离 + 1 m（`BestiaryMimicFrameMin`）；新失败原因 `revealed_before_trigger` / `revealed_while_framing` 带血量与距离，再红能分清是挨打还是走近。
- **挨打后同族不见（`P11_MIMIC_HIT`）**：`P11_MIMIC_*` 用例显式挨打之后到本步结束临时无敌（复用 `BestiaryShelterSubjects`），`kill` 照常先放开；为什么不见仍未查明。
- **表里击杀数写多（`P11_THIEF_LS`、`P11_VEIL_DOWN`）**：只刷一只却要杀两只，`BestiaryAutotest.json` 两处 `kill:…:2` → `:1`。
- **失物核对少 3 个（`P11_FARM_LEAVE`）**：生产侧还失物先填背包、满了进仓库，`p11_pack` 没算仓库。进图前在基地记一份仓库件数（只读），出图后把仓库的增减算进去，读数加 `storage=delta`。第五轮的寒淬液 500014 少 1 个是另一原因，未查。
- **已被上午修复覆盖**：`GZ_CALL`、`FAM_FM_RANCHER` 出画与 `GZ_ELITE`、`P1_LEDGER_KILL` 迷雾，第五轮已通过。货堆长虫 `FAM_WH_LAIR_STACKWORM` 的两项取景断言通过，整步为 SKIP（owner_review_pending），须评图。第四轮 20261202_025042_525 的 52 红在第五轮 20261202_043102_040 为 24 PASS / 13 FAIL / 15 SKIP。
验证：相关守卫（BestiaryAutotestTableGuard、F3AutotestOrchestratorGuard、EmptyCatchGuard、StaticCacheLifecycleGuard、GameplayValidation 三条、BestiaryTestGuideGuard 等）PASS；本会话补跑 Dev / 正式仅编译 0 错误 0 警告、全量守卫 825/825、回归 F3AutotestJudges、F3ValidationExecution PASS。证据级别 L2（判据依据两轮日志，L1 接线），未部署、未实机。L3：owner 部署 Dev 构建复跑百兽志全自动，看贴身目标取景读数的 viewport 在 0.35–0.65、没有 0.0–0.2 m 的 `no_reachable_viewpoint`；`P11_MIMIC_WH` 触发时 `uses_before=0`；`P11_FARM_LEAVE` 读数带 `storage=delta` 且不再少件。

## 2026-12-02 百兽化外观：招牌件第二批（群系装备、收集品、官方物品、小动物、共用 Tripo、招牌特效）（COMPAT）

外观方案第二步剩下的来源全部接上，没有新做 Tripo 模型。招牌件数据 `props` 加来源 `src`（缺省 tripo，旧表照读）：`gear` 百兽志群系装备的头 / 甲模型 13 件挂 11 家，`collectible` 收集品陈列模型 10 件挂 10 家，`item` 官方物品 3 家（夜班保安手电 25、拾贝鸭背贝壳 1646、提灯渔夫背破旧鱼竿 343），`body` 白羽信鸽鸭肩上云雀（另挂收集品信鸽脚环当臂章；云雀没换白羽），`tripo` 已有模型借给第二家（货箱给纸箱伏兵、麻袋给避雨流浪汉、鱼篓给提灯渔夫），`fx` 招牌特效 3 家（极光鸭背后流光、雷鸟鸭头顶雷云、暴风猎犬背脊电火花，特效库新类 `BestiaryFxSignature`，登记表 `family_signature`）。挂招牌件的家族 29 → 49，件数 30 → 63。方案表里喷吐实验体「酸囊用收集品 `jlab_glow_vial` 先试」不用做：第四批已新做 `spitter_acid_sac`。泥塘鸭摘牛仔帽 104、采珠鸭摘滑雪镜 27（换成群系装备头，装饰件不留在槽里藏着掉落）。

做法：不在运行时查找。官方物品与群系装备不实例化预制体，只按离线读出的子物体下标复制网格与材质（`BestiaryPropLook.OfficialModel`：手电 [2][3]、贝壳 [1]、鱼竿 [1]；bestiary_gear 18 件头甲都是空根 + [0]，UnityPy 读包核过；手电的光晕球与聚光灯不带）。官方 DisplayNameRaw 运行时再对一次。群系装备照官方 `ChangeEquipmentModel` 挂在插槽原点，同插槽官方装备的模型（带 ItemAgent 的直接子物体）停用，官方件仍在槽里，护甲与尸体箱不变（官方 ItemAgent 没有启用 / 停用回调；头插槽下的 HeadCollider 没有 ItemAgent，不动）。收集品与小动物 `.brcm` 经 `BestiaryBodyAssets.AcquireFile` / `Acquire` 借模板同一套租约。招牌特效被官方迷雾藏起来或离主角 35 米外不画（判据由玩法侧给，表现层不读角色）；`MemberDown` 统一调一次 `BestiaryFxShared.Release`，所有挂在怪身上的持续特效倒下当帧收尾（走法 / 词条那几份原本由 MechanicDown 收，重复调用是空操作）。`tools/Deploy-BestiaryBodies.ps1` 只核 Tripo 招牌件的部件。Dev 读回：家族展示多一项 `officialUnderGear`（挂群系装备的插槽下还开着的官方模型数，应为 0），`props=` 把招牌特效算在内。

验证：`BestiaryRules` 的 PropTests 改成 49 家 63 件、Tripo 仍是 30 个、一件模型最多两家共用、群系装备一件一家、三家挂招牌特效，坏表加 6 条（来源不认识、官方物品不在白名单 / 不是数字、群系装备填武器或岚染版、特效键不认识 / 带旋转 / 太小）；反向 6 处（拿掉白名单、拿掉头甲判定、来源不认识也放行、第三家借麻袋、数据表与内置表不同步、采珠鸭面罩没摘）全部转红并按哈希还原；特效登记表删掉 `family_signature` 后 `BestiaryFxManifestGuard` 报没登记。第一版复制官方模型用了层级搜索，三条守卫（运行时查找、百兽志号段字面量）转红后改成上面的写死下标与按群系前缀算编号。全量守卫 825/825，正式 / Dev 仅编译 0 错误 0 警告，回归 `BestiaryRules`、`BestiaryItems`、`TidegateDrillJudges`、`F3AutotestJudges`、`F3ValidationExecution` PASS。

未部署，未实机。没有 3D 模型、留给 owner 定是否新做的：煤油灯 97（提灯鸭、信号员、站台幽客、提灯渔夫、雾中旅人）、对讲机 64、电线 337（漏电工、避雷针鸭、漏电变异体）、绳子 87、胶带 765、报纸 116、鸭蛋 84、羽毛 368、望远镜 99、水壶 107、金属桶 93、蜂蜜 70；武器弹弓、草叉、信号枪、鱼叉枪仍待 weapon。L3 清单（owner，Dev 构建测试台「家族展示」）：群系装备 11 家是否盖住官方帽 / 甲、没有两层叠穿；手电、贝壳、鱼竿、夹板、标本罐、避雷针、信号旗、臂章、头灯、哨子、铜铃、云雀的位置与大小；三种特效的高度与颜色（极光的月白 + 苔绿要 owner 拍板）。不合格条件：招牌件浮空、穿模、朝向反；官方帽甲还露在外面（`officialUnderGear` 不为 0）；迷雾里招牌件或特效还露着；受击不闪；击杀后特效还在尸体上跳。

## 2026-12-02 百兽化外观：官方装备位一批（帽子五家、背包三家）（COMPAT）

外观方案（`docs/design/bestiary/百兽化外观方案-2026-12-02.md`）第二步的「官方装备位」来源。`outfit` 新增 `Backpack` 槽（官方槽名，官方 `CharacterEquipmentController` 照这个槽在 `BackpackSocket` 建外观），`EnemyOutfitKit.OfficialKey` 加 36 / 37 / 38 背包与 1312 毛帽、1635 头巾、1636 草帽，`BestiaryDataRegistryGuard.OUTFIT_SLOTS` 加 `Backpack`。编号与官方名经离线探针 `probe_item_typeid.py` 核对，价值、品质、标签从 resources.assets 解出。换装：弹弓顽童 104 → 头巾 1635，泥田鸭、拾贝鸭 104 → 草帽 1636，冻伤拾荒者 104 → 毛帽 1312，扳道工 1143 → 毛帽 1312；拾荒雏鸭背小学背包 37，雾中旅人背旅行包 38，白羽信鸽鸭背装饰包 36。内置表与 `Bestiary.json` 同改，背包排在各家 `outfit` 末位。

与方案表不同的两处及理由：鸭舌帽 1136 带 `Special` / `ShowCase`、5 级、价值 965，是陈列品，挂在零号区常见家族身上就成了能刷的陈列品，弹弓顽童改戴头巾 1635（价值 678，与草帽同为 `DecorateEquipment`）；拾荒雏鸭原定旅行包 38（价值 995），新手图常见家族、成群刷，改小学背包 37（价值 338）。官方件照常进尸体箱（官方只在主角死亡时过滤 `DontDropOnDeadInSlot`），同现有帽子；每只多掉的价值：帽子 +142～+511，背包 87 / 338 / 995，不改存档键、TypeID 与掉落表。

验证：BestiaryDataRegistryGuard 反向 4 处（JSON 槽名改 `Bag`、背包编号改 39、对照表删草帽、守卫不认 `Backpack`）全部转红并按字节还原；`BestiaryRules` 夹具加「三家背上官方背包」「头巾、草帽、毛帽换掉牛仔帽，鸭舌帽不进普通家族」两条。全量守卫 825/825，正式 / Dev 仅编译（不部署）0 错误，回归 `BestiaryRules`、`TidegateDrillJudges` PASS。
顺手修两个回归夹具（只动测试，SAFE）：`TidegateDrillJudges` 编译 `EnemyOutfitKit.cs`，同日固定武器加了 `RandomItemGenerateDescription` / `Tag` / `ItemSetting_Gun` 等用法后夹具一直编不过（固定武器两批只跑了别的回归），补齐桩类型后 PASS；`BestiaryItems` 的 csproj 漏登记招牌件新文件 `Bestiary/BestiaryCatalogProps.cs`（同日招牌件只跑了守卫与编译），补登记后 PASS。全量回归 172/177 → 修后余下 4 项：`AuditCombatSeptember`（要官方 ItemStatsSystem.dll 环境变量）、`SkyIslandCombatRuntime`（要 BOSSRUSH_HARMONY_DLL），本机环境原因；`AuditModeLifecycle`、`ModeEFEnemySpawnRuntime` 编不过，报 `TryFindModeFRespawnPosition`、`SpawnPositionHelper.TryFindReachableCombatPoint` 不存在，是工作区里另一写入方正在改的 Mode F / `SpawnPositionHelper`，本会话未动。
未部署，未实机。L3 清单（owner）：Dev 构建进零号区、农场镇、37 号、末班编组站、潮闸镇、天空岛，测试台各家「家族展示」；看弹弓顽童头巾、泥田鸭与拾贝鸭草帽、冻伤拾荒者与扳道工毛帽、雏鸭 / 雾中旅人 / 信鸽鸭背包是否在头 / 背上；不合格条件：仍是牛仔帽或光头、背包悬空或穿进招牌件（泥田鸭秧苗在背、拾贝鸭鱼篓在胸）、迷雾里背包还露着、击杀后尸体箱里没有这件或多出两件。

## 2026-12-02 血猎刷怪后消失、出征令龙皇护卫失联（COMPAT）

血猎接管即停止普通竞技场的待机和直接清场。大兴兴专项清理按 E/F 存活表保护血猎已登记实例。出征令每只龙皇在自己的起飞点附近召唤龙裔，若该点与玩家导航区隔绝则改在玩家附近选点。保护期间沿用三秒棱彩弹节拍，唤醒停用的龙裔，连续两次不可达才移动原实例。子亡父随按各自实例幂等结算。

扩展修复覆盖同类失效路径。血猎先初始化再登记，首批生成等到有可达点才占用预设，过期会话自动放弃等候。一旦整批结案仍为空且没有待补或在途工作，自检只申请一个应急名额。场上只剩停用角色时，连续两次确认后唤醒一只；若原地隔断则移动该实例，保留血量和击杀归属。出征令的词缀大兴兴在激活前登记为本局实例。龙裔死亡或召唤超时遇到官方场景加载时，龙皇保留结算请求，直至普通出征令的官方死亡完成；托管对决只接收一次有效淘汰。

交付 DLL 由 Windows 正式编译生成，已核对 1608 个源码输入，其中 10 个为此次修复，其余匹配 `9fb2e969`。全量守卫 825/825 通过。独立复测件 `Build/hotfix-bloodhunt-expedition-9fb2e969-r2/BossRush.dll`，SHA-256 为 `14510da2a5d8f60c93365ff7abd60373d6dad64c5d9f6753049b421b9086cf21`。

L2 执行回归 13 组通过：`ArenaHostRemainder`、`AuditCombatSeptember`、`AuditModeLifecycle`、`ModeEFEnemySpawnRuntime`、`LegacyArenaEntry`、`BossHealthScaling`、`SpawnPositionPolicy`、`EnemyRecoveryRuntime`、`ModeEFEnemyRegistry`、`ModeEFSpawnPostprocessScheduler`、`CampaignPlayability`、`ZombieModeSpawnRuntime`、`ModeDestroyLifecycle`。隔离撤掉待机清场门控、词缀归属、空场补位、延后结算、等待导航、龙裔失联恢复、血猎全停用恢复，七项均在对应行为断言失败。另在隔离源码中分别断开初始化、空场检查、活体恢复，三次守卫均转红，按字节还原后通过。

L3 待验（正式构建未部署）。BH-01：裸装携船票与血猎收发器进 DEMO，沿地图标记找到首批敌人，击杀后再找补位敌人；抵达标记处仍反复空场为失败。DK-49：在玩家反馈的出征令第 49 波把龙皇打到飞升，观察对应地面护卫出现并可受击；同场有两只龙皇时，击杀一只龙裔应只结束对应龙皇，清完本波敌人应推进波次或进入通关结算。记录失败时的地图、战帖、加码和 `Player.log`。

## 2026-12-02 百兽志 F3 第四轮实机 52 个红项：已修约 30 项，余项待下一轮（COMPAT / SAFE）

- **证据**：`20261202_025042_525` 与同轮 Player.log（10:50–11:18，manifest 最后写到第 186 步 `BEST_AUTO_P4_ENTER`，RUNNING，103 PASS / 52 FAIL / 31 SKIP；同轮逐步日志另有 P4_GIFT、P4_PRIME 两条 PASS，共 188 个有结果的步骤，105 PASS / 52 FAIL / 31 SKIP；后续在基地读回第四轮 recovered_run=20261202_025042_525 为 PASS）。分簇：37 号 10 步 `blocked_OfficialActive`（`quiet_relocate:officials_near=0->0` 仍挡）；J-Lab 10 步 `no_reachable_point` / `blocked_pack_room`（开图 `ceiling=1 points=1`）；取景 19 步（出画 7、无机位 3、迷雾 2、跟丢 7）；引导超时 2；其余为拟态、小偷、包抄、叫人、炮台、伏击。
- **已修（原会话 11:37 被删前改完，本会话核对接手）**：官方醒着数只算休眠半径内（`BestiaryRoster.Awake`，生产 census 与补手下两处，`BestiarySpawnBudgetGuard` 同步；原先跨子场景的官方角色整张图保持激活、全算醒着，**COMPAT**）；以下均 Dev：近景展示室内无点改回通常距离、编队放不下先离开人多处；取景期间目标 `SetInvincible`（6 步 2 秒内被打倒或自爆）；迷雾里取景 1.5 秒仍藏就官方 `Show` 一次；07f / 07g 同家族任一只做到都算；伏击现身判可见改按身体所在处（纸箱伏兵 23 次扑出 0 次算见）；叫人已叫满不算没放；炮台 / 冲锋 / 高跳发起前挪进射程，包抄在最终站位重挑后排、拴绳放到绳长边缘、啃甲临时戴本群系头盔；`DevRearmAmbush`、`DevAbilityProbe` 读数。
- **本会话加（Dev，SAFE）**：ability 用例取景与挑衅后拉开距离封顶 7 m（`BestiaryAbilityFrameMax`；雷云巢穴主按射程 0.6 倍站到 9.8 m 出画）。
- **余项已由下面「F3 第四轮余项九条」接手**（2026-12-02 同日）。原记的线索：`GZ_CALL`、`FAM_FM_RANCHER`、`FAM_WH_LAIR_STACKWORM` 连挪 7 次仍出画（2.2–4 m，非距离问题，疑似自制身体或成对展示的可见判定）；`P5_LEAP`、`P11_MIMIC_LS` 目标贴在主角身上 0.1 m 时 `no_reachable_viewpoint`；`P11_MIMIC_WH` 走到 6 m 前已现形（`uses_before=1`）；`P11_THIEF_LS` 得手后找不到活的小偷；`P5_FLANK` 两只牧狼常规距离刷不出、连带 `P5_FARM_CLEAN`；`P11_MIMIC_HIT` 挨打后同族不在、`P11_MIMIC_WALK_UP` 跟丢；`P11_FARM_LEAVE` 背包 327 号少 3 个；`P11_VEIL_DOWN` 30 秒内无目标；`GZ_ELITE`、`P1_LEDGER_KILL` 迷雾 `hidden=True`（显形一次的修复可能已覆盖）。
- **验证**：全量守卫 825/825（含取景上限改动后重跑），正式 / Dev 仅编译（BOSSRUSH_COMPILE_ONLY=1，不部署）均 0 错误，回归 F3AutotestJudges、F3ValidationExecution PASS。未部署（工作区里另有 Codex 正在改 DragonKing / WavesArena 的未完成改动，部署会一起带进游戏），未实机；L3 待 owner 部署 Dev 构建后复跑百兽志全自动，先看 37 号与 J-Lab 两段是否刷得出来。

## 2026-12-02 百兽志逐家族加强：招式名副其实、五家补词条（COMPAT）

接「名字说什么就做什么」（同日固定武器两批之后）。招式表加三个可选参数：`Pull` / `PullSeconds` 打中玩家时拽一下或推开（经 `BestiaryWeaponTraits.StartShove` 走官方强制移动，一下 ≤ 4 m、0.1–0.4 秒，拽到离施放者 1.8 m 为止；只许抛物、落招、扑击、光环，光环两次之间留 4 倍时长），`Vanish` 闪现前先隐身（模型沉下、定住、清目标，到点按 Blink 去处现身，≤ 4 秒，只许闪现），`Area` 号令附带区域（号令成功后在目标脚下预警放区域，半径经 `BestiaryAbilityRules.CastRadius`；带效果的号令必须写）。改动：举旗报位叫来的同伴加速 30% 4 秒（`Rally` 带加成）；灯灭一闪先隐身 1.2 秒再闪到身后；捞钩由命中附带改为落招（往脚下甩钩、预警 0.9 秒、钩中拽 3.5 m、40% 流血）；扑浪撞开 2.5 m；渔灯由减速光环改为每 1.5 秒往灯下扯 1.2 m；潜水先潜 3 秒再从远处冒头（冷却 6 → 8）；开闸号令同时放 3.5 m 积水 6 秒、减速 40%。五家补词条 / 走法：理货鸭 `armor_gnaw`、扳道工 `bone_crack`、理货组长与巡道队长 `summon`、雪地哨兵 `turret`。`Bestiary.json` 与内置兜底同步，图鉴破法文案（`CodexBestiaryText`）中英改写；`BestiaryAbilityGuard` 的伏击模型根写入次数 4 → 6（隐身两处）、落招预警半径改认 `CastRadius`。不改伤害公式、存档、TypeID、本地化键。

本会话接手时这项代码已写完但没记账、没验证（原会话 11:37 被删）。接手补做：`BestiaryRules` 夹具新增 `AbilityPullVanishArea`（拽距与封顶、7 条名副其实、5 家词条走法、13 条拒收）；全量守卫首跑 824/825，唯一红项 `EmptyCatchGuard` 969 > 968（同日击打感、陈列、Field 新加的空 catch 合计超预算），把陈列 `OnDestroy` 恢复截图隐藏那处补成 `Debug.LogWarning`（Dev 专用文件），回到 968；隔离正式 / Dev 仅编译 0 错误；回归 BestiaryRules、F3AutotestJudges、F3ValidationExecution PASS。未部署、未实机。L3 待 owner（潮闸镇、末班编组站）：捞尸人往脚下甩钩先有预警圈、走开躲得过、钩中被拽过去；潮狗扑中被撞开；提灯渔夫灯光里隔一会儿被扯一下、退出灯光就不扯；采珠鸭被发现后消失约 3 秒再从远处冒出；闸工头吹号时脚下先有预警再冒积水；站台幽客先黑掉约 1 秒再从身后出现；信号员举旗后叫来的同伴明显跑得快。不合格：被拽时长按方向键超过半秒没反应、拽进墙里、隐身时还在开枪、隐身结束不现身。

## 2026-12-02 百兽志测试台加陈列出招：全部一起 / 逐个排队（Dev 专用，SAFE）

owner 要求「查看预设的时候让它们出招看看力量感？可以全部一起同时出招 / 逐个排队出招」。`DebugAndTools/BestiaryShowcase.cs` 加 `Perform(queue)` / `StopPerform`：摆好的陈列里招式是落招、抛物、区域的假人各放一次自己的招，预警圈、抛物、区域走正式特效，带自制身体的照正式喂 `Windup`、到点 `Strike`、落点 `BestiaryHitFeel.PlayLanding`（巢穴主重档）；只演不打，不经习性层、不调 HitArea、不建伤害区域；排队一只演完隔 0.8 秒下一只，收起陈列时一并停。测试台首页与群系页在陈列下面加「陈列出招：全部一起」「陈列出招：逐个排队」两个看图项（读数显示正在演哪只）。整份 Dev，正式构建无变化。隔离 Dev / 正式真编译 0 错误 0 警告；全量守卫 824/825，唯一红项 BestiaryAbilityGuard D/F 来自另一会话正在改的 BestiaryEcologyAbilities.cs（潜伏下沉、落招结算时刻），与本项无关；未实机。

## 2026-12-02 百兽志大型怪出招力量感：蓄力、出手一甩、落地冲击（COMPAT）

owner 要求「我们自己的大型怪出招要有力量感」。自制身体（巢穴主、风痕、红月史莱姆等）原来出招时姿态不动、只有地面符环。`BestiaryBodyGaits.AttackPose` 加按身体种类的蓄力 / 出手两套满姿态（升降、压扁、俯仰、前后扑）：蓄力正弦缓入并加抖，弹跳蓄满拉长跳起；出手 0.08 秒甩到位，0.57 秒正弦减速归零、不回弹。`BestiaryBody` 加 `Windup` / `Strike` / `Attacking`，每帧叠到外形上，出招时移动系数归零（原地站定），停喂 0.25 秒算撤招；读数加 `StrikeCount`。`BestiaryEcologyAbilities`：落招预警期间每帧喂蓄力进度，到点 `BigBodyStrike` 甩身子；抛物出手时甩；落招与抛物落地在落点经打击感入口新加的 `BestiaryHitFeel.PlayLanding` 调 `BestiaryHitFx.Landing`（贴地冲击环不小于招式半径、闷响、向下震屏按距离衰减；巢穴主重档并留裂痕，其余中档），先于命中判定放，与命中主角的重招震屏 0.15 秒内合并成一下。区域型招只甩不放冲击，亡语与无自制身体的怪不变。不改伤害、预警时长与判定。BestiaryRules 夹具加 `AttackPoses`（慢起渐快、单调攒劲、弹跳先压后跳、五种身体收势单调归零不回弹、收势后让给下一次蓄力、分节后缩前扑；反向：收势相位放大到越过零点转红、按字节还原）。全量守卫 825/825、隔离正式 / Dev 真编译 0 错误 0 警告、回归 BestiaryRules、F3AutotestJudges PASS；游戏开着未部署，未实机（实机看：巢穴主放招前有无明显蓄力、落地有无尘环与震屏、浆团砸地是否从跳起最高点落下）。

## 2026-12-02 百兽志固定武器第二批：Mod 武器与新弹弓 500448（COMPAT / SCHEMA+）

owner 定「按建议做」：上一批待定的 6 个家族改拿 Mod 武器——弹弓顽童拿新做的弹弓，守夜农夫拿草叉 500294（底模改为 `EnemyPreset_Scav_Melee`），信号员、巡道队长拿信号枪 500291，闸工头拿鱼叉枪 500297，收容队长拿注射枪 500300。`BestiaryWeaponRules` 白名单加 `Mod` 标记（原始名称即本地化键，兜底弹按口径：信号枪 / 注射枪 595、鱼叉枪 622、弹弓 648）。敌人手里那把 Mod 武器由 `BestiaryActors.ArmModWeapon` 经 `EnemyOutfitKit.MarkNoDrop` 挂官方 `DestroyOnLootBox`（官方只对主角过滤 `DontDropOnDeadInSlot`，敌人只认这个标签），挂不上就整把拿掉；模型没载入（`BestiaryItems.EnemyWeaponReady` 为否）时不换，保留官方原武器。

新物品 500448 弹弓（`Integration/Bestiary/BestiarySlingshot.cs`，编译清单已登记；常量 `BossRushItemIds.Slingshot`，百兽志号段冻结所以单独占号）：克隆官方劣质弓 357（ARR 口径装官方木矢 648），借格洛克 254 的弹头；单发、每发 24、打中 50% 挂官方 Cold 减速；品质 2、价值 900、耐久 60，Special、可修。弹弓顽童那把清掉 Cold（减速由招式给，免得叠两份）。来路：弹弓顽童倒下 8% 另掉一把，连同 12 支木矢（`BestiaryDropRules.DropsSlingshot`），记进图鉴见过的掉落；在掉落黑名单里（兜底数组与 JSON 同序）。模型进 `bestiary_gear`（`BestiarySlingshot_Gun_Model`），图标 `bestiary_item_slingshot`；TypeID 台账三处已改（下一可用 500449）。

守卫：`BestiaryItemIdsGuard` 第 4 条由「百兽志最大号 = 台账上限」放宽为「不超过台账上限」（号段外的单件由 `TypeIdLedgerGuard` 按字面量核），反向（台账上限改 500446）转红后按字节还原；`LootBlacklistDataRegistryGuard` 登记 `BossRushItemIds.Slingshot` 常量来源，反向（JSON 删 500448）转红后还原；`ModItemIconGuard` 同收藏册按常量认弹弓图标并要求 `BestiaryItems.IconNameOf` 交出，反向（删交出行）转红后还原。夹具：`BestiaryRules.FamilyWeapons` 加 6 个家族、Mod 标记与本地化键核对、3 条新拒收；`BestiaryItems.DropSlingshot` 钉掉法。

同批 Tripo（owner：「一次性整理所有需要 tripo 的地方我们一次性建完所有的模型」，选 33 件 990 积分，实花 990，余额 2303 → 1313）：74 弹弓、75–102 家族道具（交给百兽志敌怪预设那条线挂）、103 蜂蜡蜡烛与 104 道钉夹、105 / 106 零号区与仓库区拟态外壳；输入图经生图网关按立绘抠成单件（78 粮袋、84 围巾、102 酸囊各重画一次），GLB、输入图、任务 uuid 归档在 `ArtSource/Bestiary/tripo/glb_img/`（README 第四批）。

弹弓模型：`tools/bestiary_gear_import.py` 加 `SLINGS` 表与 `place_sling`（叉口朝前放平再抬 15°，握点离柄尾两成，全长 0.36 m，枪口在两叉之间、握把前 0.24 m），作者工程 `BestiaryGearBundleBuilder` 加这一件，`bestiary_gear` 重打（28 个模型，BUILD PASS），仓库 `Assets/Equipment/bestiary_gear` 与 `tools/item_bundle_inventory.json` 已更新；`BestiaryItemsGuard` 4b 要求 `SLINGS` 恰为弹弓、包清单加 `BestiarySlingshot_Gun_Model`。图标 `bestiary_item_slingshot` 从输入图抠出、斜放成 512 透明图，登记 `production_icon_manifest` 并重打 `production_icons`（781 张，UnityPy 核到这张）。夹具 `DynamicItemInitialization` 补弹弓替身（TypeId 从生产源码抄）——加注册计划后它曾红。

布置物：蜂蜡烛、道钉夹用了以后在原地摆模型（新文件 `Bestiary/Consumables/BestiaryDeployableProp.cs`，编译清单已登记；`tools/bestiary_deployable_mesh.py` 出网格、`bestiary_critter_pack.py` 打成 `Assets/Bestiary/Bodies/deploy_*/part_00.brcm`，`Deploy-BestiaryBodies.ps1` 加这两个 id）。到点、夹住、整份撤掉时销毁并退租约；缺模型只警告不摆，效果照常。

验证：全量守卫 825/825，隔离正式 / Dev 仅编译 0 错误 0 警告，回归 BestiaryRules、BestiaryItems、DynamicItemInitialization、F3AutotestJudges PASS。两个包与布置物模型都没部署到游戏目录。L3 待 owner（部署后）：零号区弹弓顽童手里是 Y 形弹弓、打中会减速、偶尔倒下掉弹弓 + 12 支木矢、尸体箱里没有那把弹弓；捡到的弹弓在背包里有图标、能装木矢开火、打中敌人偶尔减速；守夜农夫挥草叉、信号员与巡道队长拿信号枪、闸工头拿鱼叉枪、收容队长拿注射枪，五家倒下尸体箱里都没有这几把；点蜂蜡烛脚下出现一根蜡烛、60 秒后消失；放道钉夹地上有夹子、有怪踩上后夹子消失。不合格：弹弓顽童仍拿随机枪、弹弓朝向反了或插在地里、尸体箱里出现 Mod 武器、图标显示空白、蜡烛 / 夹子悬空或不消失。

Wiki（同日补）：`WikiContent/zh|en/system__bestiary.md` 加「手里的家伙 / What they carry」一节，列 15 个家族手里拿什么（官方武器用官方译名），写明群系武器、弹弓与敌人版雪球枪不进尸体箱；「掉什么 / Drops」加弹弓顽童 8% 掉弹弓 + 12 支木矢。站点生成页 `wiki-site/docs/(en/)systems/bestiary.md` 同步重生成，`npm --prefix wiki-site run build` 通过，Wiki 守卫 18/18、PlayerFacingGlyph PASS；在线站点未发布。

## 2026-12-02 百兽志家族招牌件：Tripo 第四批 30 件挂上 29 个家族（COMPAT / SCHEMA+）

外观方案第二步的新做部分。数据表家族加可选字段 `props`（插槽 head/face/chest/back、插槽局部 pos/rot、最长边 size，每家至多 3 件），旧表缺字段按家族 ID 走 `BestiaryCatalog.BuiltInProps`（新文件 `Bestiary/BestiaryCatalogProps.cs`），写空数组即不挂。运行时 `Bestiary/Body/BestiaryProps.cs` 在 `BestiaryActors.Adopt` 外形之后，经 `BestiaryBodyAssets` 借 `Assets/Bestiary/Bodies/prop_<键>/part_00.brcm` 模板复制到官方 `CharacterModel` 插槽下，挂 `CharacterSubVisuals` 接受击闪白与迷雾，`BestiaryPropLease` 随角色销毁还租约；只挂模型、不进装备槽（不改掉落、数值、AI），失败只记一次警告。模型由新工具 `tools/bestiary_prop_mesh.py` / `bestiary_prop_pack.py` 从 `ArtSource/Bestiary/tripo/glb_img/75–102、105、106` 打包（30 件 × 5000 面、512 贴图，共约 8.2 MB；蒙眼布转 180° 让结在脑后），`tools/Deploy-BestiaryBodies.ps1` 按 props 计数部署（保留布置物计数）。插槽朝向按 2026-12-02 离线探针读的官方预制体：鸭形 / 丧尸 / 机器蛛不转，狼背约 62°、熊背约 88°。拟态 105/106 是现形后狼身上的咬人箱（潜伏时仍是官方箱子）。养蜂鸭 outfit 改成 Helmat 0、FaceMask 0（纱网帽代替牛仔帽与防毒面具，头部防护随之没了，普通家族、影响小）。摆放是按探针尺寸推的初值，等逐个拍照的照片再调（只改数据表，不用重编译）。BestiaryRules 夹具加 `FamilyProps`（数据表 = 兜底、旧表恢复、7 种写坏报错、空数组不回退；反向：改一个 size 转红、按字节还原）。外观陈列日志加 `props=挂上/应挂`。全量守卫 825/825，隔离正式 / Dev 真编译 0 错误 0 警告，回归 BestiaryRules、F3AutotestJudges PASS；部署时游戏开着、DLL 被占用，未部署、未实机。

## 2026-12-02 百兽志测试台加外观陈列（Dev 专用，SAFE）

owner：「加上把所有百兽志的敌人刷出的按钮，根据可达空间自动排列展示预设，这样我方便看样子」。测试台首页加「外观陈列：全部百兽志敌人」与「收起陈列」，每个群系页加「外观陈列：这一群系」。不要求百兽志这一趟开着，基地和任意出击里都能摆（owner 追加「改，基地也能用」；Mod 图沿用子场景 -1，其余放主角所在子场景，取不到时放当前活动场景）。新文件 `DebugAndTools/BestiaryShowcase.cs`（整份 Dev，已登记编译清单）：主角为原点、镜头朝向为前，每排 10 格、格距 3.5 米往前铺，每格经 `SpawnPositionHelper.TryResolveReachableFrom` 吸到与主角 A* 连通的可走面，高差 > 4 米、离墙 < 0.5 米、和已占格子挤在一起的跳过顺延，前 24 排铺不满翻到身后 12 排；每个群系另起一排。逐只克隆官方底模，走正式 `BestiaryActors.Tune` / `Adopt`（换装、羽色、毛色、机身色、体型），带身体的家族装 `BestiaryBody`，造好后 `EclipseBloomBoss.StopVanillaAI`、无敌、不掉箱、解除距离休眠；不经 `BestiaryRaid`，不占这一趟的名额、掉落预算与图鉴计数。关面板（`AddRestore`）、换图或按「收起陈列」时撤身体、销毁角色。自动项报「摆出 N/M」与没摆出的原因，再停下等 owner 逐只看样子；每只的位置与外观核对写 Player.log `[Bestiary] SHOWCASE`。同日追加两项：一是原地动态（owner「补上原地动态」）——带自制身体的假人（巢穴主、赤月浆团、无人机、风痕、群飞）每帧按「原地待着」驱动同一个 `BestiaryBody.Frame`，出错就停在当前姿势不撤身体；二是逐个拍照（owner「所有百兽在玩家面前逐个刷出并截图」）——首页与群系页各加「逐个拍照」，`BestiaryShowcase.Parade` 一次一只摆到当前镜头正前方、面朝镜头，等 0.9 秒、藏起测试台、帧末截屏存 `BossRushTestReports/bestiary-photos-<时间>/<序号>_<id>.jpg` 与 `index.tsv`，拍完收走再下一只，视角用 owner 当时的镜头。`BestiaryTestGuideGuard` 加 6e（造假人的八个约束、格子连通、销毁收干净、不碰百兽志刷怪入口 / 计数 / 存档 / 阵营、测试项经 `Show` 发起并登记收起），内置反向 8 条（逐个拍照的收走与藏面板也在内，Dispose 按最后一处删）；外部反向（删停 AI 与登记收起）实跑转红后按字节还原。

验证：全量守卫 825/825，正式、Dev 仅编译通过（未部署）。L3 待 owner：Dev 构建在基地或任意出击里 → F3 测试工具开测试台 → 首页「外观陈列：全部百兽志敌人」。看：前方空地上按群系一排排站好、都不动不打人、打不死；头上名字对；草狼崽 / 牧狼 / 潮狗 / 暴风猎犬毛色各不相同，白熊暖白，三种机器蛛机身色不同，丧尸与幽灵羽色不同。不合格：有人站进墙里或悬空、开枪打人、摆出数远小于总数、关面板后还留在场上。

## 2026-12-02 百兽志家族「名字说拿什么就拿什么」：固定武器第一批（SCHEMA+ / COMPAT）

owner：「名字是弹弓啥的武器也应该是弹弓才对」。原来家族武器全是官方预设随机池，理货鸭「撬棍豁口」拿随机刀、狙击组长拿普通步枪、雪球鸭拿步枪。`Bestiary.json` 家族加可选字段 `weapon`（官方编号，0 / 不写 = 官方随机），旧表缺字段按家族 ID 取 `BuiltInWeapon`；白名单与底模校验在新文件 `Bestiary/BestiaryWeaponRules.cs`（纯规则，编译清单与 `BestiaryRules` 夹具已登记）。运行时走 `Utilities/EnemyOutfitKit`：官方创建前 `UseFixedWeapon` 换掉克隆 preset 的武器生成条目（官方照常按口径配弹），创建后 `EnsureAmmo` 只在官方没配到能装的弹时补兜底弹（复用 `SkyIslandEnemyArmory.TopUpReserve`）；任一步失败保留官方原武器。编号查自 escapefromduckov.net 物品表（同表 254 / 782 / 1074 与仓库已核编号一致），运行时再按 `DisplayNameRaw` 核一次。

第一批 9 个家族：理货鸭 101 撬棍、漏电工 1510 电棍、泥田鸭 98 铲子、扳道工 47 汽车扳手、避雨流浪汉 1074 棒球棍（木棍 365 的 prefab 没有近战组件，AI 挥不出来；带钉棒球棍 3669 太贵，都不收）、捞尸人 343 破旧鱼竿（以上近战；漏电工、泥田鸭、避雨流浪汉底模改为 `EnemyPreset_Scav_Melee`），农场主 250 MP-155、雪球鸭 1462 敌人版雪球枪、狙击组长 781 Mosin-Nagant。掉落：手里这把照官方尸体箱掉（官方只在主角死亡时过滤 `DontDropOnDeadInSlot`，敌人身上的近战照样进箱），替换的是原来同样会掉的随机武器，按价位相当挑件：近战 282–1062、MP-155 1703、精英狙击组长 Mosin 7993（对官方 AK-103 6049）；1462 带 `DestroyOnLootBox` 不进箱。待 owner 定：弹弓顽童（新做弹弓）、守夜农夫（草叉）、信号员 / 巡道队长（信号枪）、闸工头（鱼叉枪）、收容队长——官方没有对得上的武器，要不要给敌人用群系武器（死后不掉）与新做弹弓。

验证：`BestiaryRules` 夹具新增 `FamilyWeapons`（归属表、兜底一致、白名单全被使用、旧表恢复、白名单外 / 近战底模拿枪 / 枪械底模配近战 / 野兽配枪 / 类型错误 5 条拒收），反向（兜底把理货鸭改成 47）实跑转红后按字节还原；全量守卫 825/825；正式、Dev 仅编译 0 错误（未部署）。L3 待 owner：仓库区理货鸭手里是撬棍、漏电工是电棍；农场镇泥田鸭拿铲子、农场主拿猎枪；末班编组站扳道工拿扳手、避雨流浪汉拿棒球棍；潮闸镇捞尸人拿鱼竿并会挥；37 号雪球鸭打雪球、狙击组长拿栓动狙并开得了火。不合格：手里仍是随机枪刀、近战家族站着不动不挥、持枪家族喊「没子弹了」不开火、Player.log（Dev 构建）出现「换武器失败」或「补弹失败」。

## 2026-12-02 百兽志外形第一步：狼换毛、丧尸与幽灵换羽色、机器蛛换机身色（SCHEMA+ / COMPAT）

方案见 `docs/design/bestiary/百兽化外观方案-2026-12-02.md` 第 2 节。`Bestiary.json` 家族加可选字段 `fur`（熊、狼毛皮调色板前 4 列）与 `tint`（机器蛛机身 `_Tint`），`face` 允许只写 `feather`（丧尸、幽灵；鸭形仍须写全），旧表缺字段按家族 ID 取内置同一份；`BestiaryCatalog.ValidateLook` 按底模把关。白熊的雪白毛皮并入通用 `fur`，颜色不变。离线探针：`EnemyPreset_Animal_Wolf` / `_Farm` 用 `0_CharacterModel_Beast_Template`、`_Ice` 用 `_WolfIce`，网格 `Wolf/Mesh_LOD1`，贴图 `T_Wolf` / `T_WolfIce` 16×4，主毛第 3 列约 64%；丧尸各预设与幽灵（`CharacterModel_Custom_Ghost`）都带 `CustomFaceInstance`；机器蛛普通与 J-Lab 暗色同层级，暗色只把腿和躯干材质 `_Tint` 压到 0.349。机身三块按写死路径取，不做运行时查找。Dev 家族展示的外观断言改走 `BestiaryAppearance.Has`，覆盖毛皮与换色。

验证：`BestiaryRules` 夹具新增毛皮 / 换色归属、兜底一致、旧表恢复与 6 条坏数据反例，反向（关掉机器蛛底模检查）实跑转红后按字节还原；百兽志守卫 18/18；正式、Dev 仅编译通过（未部署）。L3 待 owner：零号区草狼崽草黄、农场镇牧狼麦秆黄、潮闸镇潮狗泥灰褐、风暴区暴风猎犬炭灰；J-Lab 丧尸各有羽色而五官仍是丧尸；打包机器蛛发黄、清扫机器蛛发白、风暴机器蛛焦黑，红眼不变；受击闪白后颜色恢复。任一只仍是原版颜色或日志出现「家族外观未应用」即不合格。

## 2026-12-02 百兽志 F3 第三轮剩余红项：招式站位、同图事件收尾、群飞身体（SAFE）

- **证据**：`20261201_145540_627` 同轮 Player.log。招式步骤里雷光幽灵、风痕、岚雀群都是官方幽灵底模，挑衅后贴在主角身上（0.1 m）；风痕 90 秒里放了 8 次金光晃眼，但 `pc2_windscar_ability` 不在「盯招式」名单里，一次也没记成可见。草狼崽扑咬要隔开 3 m，主角被追到 0.3–1.7 m。农场镇 P8 兽潮清场失败后兽潮与赤月一直开着，同图合趟的 P11 里拟态 `tries=0`、名额被兽潮补刷占满。岚雀群贴近后 1.5 秒被天空岛 Patrol5 巡逻队打掉。
- **修复（全部 Dev）**：`pc2_windscar_ability` 也开招式可见观测；招式用例挑衅后对方重叠或进了最小施放距离，就把主角挪到离它 stand 米的连通点（`BestiaryKeepCastGap`），失败时附每秒判定输入读数（`DevAbilityProbe`）；新动词 `p8_events_end` 收掉本趟赤月 / 兽潮 / 斥候（`BestiaryRaid.DevEndEvents` → 生产 `EndEvents`），步骤表在每段 P8 之后的同图下一段第一步先做；拟态强刷被性能上限挡住时离开营地一次，失败与天空岛首刷失败附刷怪管线读数（`DevPipeline`、`blocks_seen`）；`PC2_SI_*` 群飞身体用例刷出后到步骤结束临时无敌，`EndBestiaryTrial` 还原。GZ_CALL 的同伴入镜今早已有（展示灯笼鸭时同框弹弓崽），本次未改。
- **验证**：全量守卫 825/825；隔离正式真编译通过；Dev 真编译并部署，DLL SHA-256 `68E8B5958C90F82EF4BF217E902AE9AECA739D464CBC7ECC5249D2DCA9A208F9`，步骤表已同步到游戏目录；回归 F3AutotestJudges、BestiaryRules、F3ValidationExecution、BestiaryItems PASS。未实机（L3 待 owner 复跑全自动）。UNVERIFIED：雷光幽灵挪开后是否放出闪背后（若仍红，看 `probe=` 里 engaged / searched）；天空岛首刷是否靠今早的路线校验修好（若仍红，看 `blocks_seen` 与 `pipeline`）。

## 2026-12-02 百兽志外形复核：白熊主毛改暖白（COMPAT）

复核工作区里的鸭形家族捏脸与白熊换毛（`Bestiary/BestiaryAppearance.cs`）。41 个鸭形家族的发型、眼、眉、喙编号经离线探针确认在官方部件预制体里都存在；熊模型 `0_CharacterModel_Beast_Bear/Bear_LOD1/Mesh` 只有一级，`T_Bear_Black` 为 16×4；官方 `HurtVisual` 先读后写属性块，受击闪白不会冲掉换上的毛皮。按熊网格三角面积量出调色板上排第二列占表面约 60%（身体主毛）、第三列约 34%，原改动把第二列填成灰蓝 `BCC8CE`，游戏里会是一只灰蓝熊，现改为第二列 `F4F1E8`、第三列 `DDD7CA`，其余色块不变。全量守卫 825/825；正式、Dev 仅编译通过（未部署）。L3 待 owner：37 号刷白熊，主体应为暖白、受击闪白后恢复白色；灰蓝或变黑即不合格。百兽化后续方案见 `docs/design/bestiary/百兽化外观方案-2026-12-02.md`。

## 2026-12-02 百兽志 F3 第三轮 401 步（COMPAT，修后 L3 待复跑）

实机 `20261201_145540_627` 为 223 PASS、99 FAIL、79 SKIP。切图血条异常打断迷雾注销，随后该轮内超过十一万次访问失效 Transform。修复 Dev 切图保护、近景战斗与刷怪名额、真实路线及巢穴坐标系、偷窃诱饵拆叠、岚染距离、三帧截图计数与粒子归属；套装在实际位移前限速，涉水改在潮闸镇真实水域测。步骤与验证入口见知识库《鸭科夫百兽志》“F3 专用测试档的实机复验”。旧包还原读回通过；新包的耗时、异常数与 99 项结论待同一套件复跑。 Windows Dev / 正式编译通过，全量守卫 825/825、相关隔离回归 7/7。交付 Dev MVID 为 `7aed3deb-572b-42dd-929a-f047e8e0701b`。

## 2026-12-02 全项目审核 031–040（COMPAT / OPERATIONAL）

完成四项 P1 和六项 P2，覆盖回归清理、奖励到账与补领、受击结算、满包投递、商店和构建退出码。逐项复验、夹具和实机观察条件见 `CODE_REVIEW_FINDINGS.md` 的「2026-12-02 修复与复验 031–040」。 全量守卫 825/825，隔离回归 174/177，三项环境阻塞与审核基线一致；Windows 正式版、Dev 版真编译通过，正式版在隔离目录部署并核对 SHA-256。

## 2026-12-01 百兽志全自动第二轮实机：提速与 105 个红项整改（SAFE / COMPAT）

- **证据**：`BossRushValidation_20261201_125838_818.log` 与同轮 Player.log（20:58–21:51，284/400 步，PASS 149 / FAIL 105 / SKIP 30，中途被打死后游戏退出，还原段未跑）。进图 33 次 18.5 分钟；风暴区 4 次进图各白等约 100 秒；失败步骤共 26 分钟。
- **提速**：步骤表同图合趟（省 21 次进图）；`enter_raid` 改认本群系百兽志出击已建立（风暴区子场景名不再误判）；07a / 07b 先清场（230 秒 → 等一只自然刷出）；展示刷怪请求接下后另起 12 秒，不和重试共用期限。
- **执行器（Dev，SAFE）**：挨打期间生命上限缓冲 2000，防一帧多枪打死；取景与刷点新算法、官方刷点兜底、按住自然刷怪与巢穴补刷（新文件 `Bestiary/BestiaryRaidDevTrial.cs`，已登记）；血条名字轮询 1.5 秒；`elite` 找不到带手下的领队退到领队本人；冲锋 / 高跳拉开距离；啃甲测试头盔；地图 Boss 分次补刀；夹子、诱饵走开、天空岛出没点逐个换站位、巢穴子场景先经官方 LoadAndTeleport 下去、伏击重新潜伏、骑乘看护期间无敌并记 `cause=`、小偷诱饵换官方止血绷带、商人判据改核「百兽志没动它」、Z_NEWS 等 NPC 刷出并在出击图里另探一次。
- **步骤表**：P5 四步自带刷怪；GZ_HUNT 先展示猎手再放猎物；P2_SZ_LAIR_PINS 挪到风暴区这一趟最后、先下到 B0；新增 `BEST_AUTO_Z_NEWS_RAID`；击杀数按实际刷出数改（P5_FARM_CLEAN、P11_THIEF_DOWN / DEAD、P11_MOUNT_DROP）；P3_DROP_COMMON 先靠近。
- **生产（COMPAT）**：冠军之影与赤月夜钓出落点高度取主角脚下（`BestiaryFishingRules.RiseCandidate`、`BestiaryMapChampion.TryRiseAt`、`BestiaryRaidEvents`），`BestiaryFishingGuard` 第 5 节与 `FishingTests` 同步；小动物 Dev 刷点多试几轮。
- **验证**：全量守卫 825/825（`BestiaryAutotestTableGuard` 本阶段刷过规则、`BestiaryFishingGuard`、`F3AutotestOrchestratorGuard` 各做反向验证）；回归 F3AutotestJudges、BestiaryRules、F3ValidationExecution PASS；隔离正式真编译、Dev 真编译 0 错误。Dev DLL 已部署，SHA-256 `E9E73331A90ED87880760107CDCF4DFAB5E4CE6985C37C83556CB93265142FDA`。未实机（L3 待 owner 重跑全自动）；UNVERIFIED：天空岛 a1 出没点运行时是否可达、农场镇岸边落点能否吸到导航面、P10 两只 Boss 能否在 25 秒内打完、潮闸镇警觉驻军是否会休眠让出名额。

## 2026-12-01 百兽志 F3 实机中断后的近景和推进修复（COMPAT）

- 旧 Dev 实机证据见 `BossRushValidation_20261201_113518_651.log` 和同轮 Player.log。零号区草狼崽首刷耗时 3.607 秒、距离 55.3 米。稀有逃跑、精英编队、领队倒下溃散分别用时 240.626、240.624、240.637 秒，均超时。中断时正处于呼救步骤。
- 自然首刷先验原条件再展示。单体展示先挑可达的屏内近点，编队等真实手下完成后再移动观察者。近景用真实主相机、模型投影、墙体射线和连续停留判定。自动扣血和击倒走官方 Health.Hurt，目标、扣血结果和可视读数进报告。
- 六项习性由用例准备角色并读取当前试验的行为。捕猎和拾尸临时降低观察者被 AI 看见的距离，结束或中断移除修饰。呼救需要同伴实际响应主角造成的伤害。07i 单独展示三个家族的招式。官方现存百兽志血条在语言重注入后刷新名称。
- 运行期间在步骤结束时定期写进度。中断的旧轮次与修复后的验证分开记账，修复后的实际画面、游戏内耗时和整轮结论仍待新进程采样。旧轮还有英文官方血条未匹配、神秘商人阵营判断失败，商店实际打开且有 47 项在售；后者继续单列。
- 本次验证通过 825 个守卫、4 组隔离回归及 Windows Dev / 正式编译。已核对两份隔离部署 DLL 与各自构建一致。Dev 包 `Bestiary-F3-Visible-Autotest.zip` 内 DLL SHA-256 为 `15DFC2E656E26EAF0AEF1D6AFC0ED04F812380D37BAF2D3D04350FB284428764`。

## 2026-12-01 百兽志 F3 全自动验收整改（CR-2026-12-01-026 至 030）

- **026、027 · 结果可信度**。必测断言跳过会使本轮 INCOMPLETE。自动步骤要有实际通过的断言。截图按声明张数核对落盘；缺帧失败。截图类完整落盘后仍待目检，测试台确认后记结果。manifest 的可选字段 `visualReview` 独立保留画面结论，summary 和离线 review 列出待看步骤与文件。
- **028、029 · 入口与收回**。成套入口仅复用发起测试台和绑定的专用档。独立按钮跳过人工热键。03 先登记本趟同场景的满血近距成员，再检查传送后的实际距离，并等待同一实例走生产距离收回分支。此前收回、超限清理与清场均不能充当证据。
- **030 · 原版共存、性能和覆盖**。官方拾荒者、蘑菇、狼、神秘商人分项观测，各自报告缺样。商人另验中立、真实商店界面和在售库存，第 90 项记录实际成交与回基地后的任务进度。性能分别核人数上限和实际刷怪窗口的帧耗。三张 Mod 图增加 24 个家族招式用例，九图共覆盖 87 个本地家族；两个跨图家族保留专项。75 个步骤读取官方血条文本。
- **验证边界**。流程与判定为 OPERATIONAL，报告扩展为 SCHEMA+。按 Dev 与正式构建、源码守卫、隔离回归及 L3 分开记录。新代码的整轮 L3 尚待专用测试档产生本轮 manifest；此前截断的实机报告不算通过。
- **本轮结果**。全量守卫 825/825，百兽志表 72 条反向样本、F3 编排 41 条反向样本均如预期转红。BestiaryRules、BestiaryItems、F3AutotestJudges、F3ValidationExecution 四组隔离回归通过。Windows 下使用游戏程序集副本编译 Dev 和正式版，97 个 Dev 标识在两版分别全部存在、全部缺席。游戏安装目录复核仍为修前的 375 步。

## 2026-12-01 百兽志全链路审核整改（CR-2026-12-01-001 至 025）

25 项均已修复。每项的触发条件、原始证据、修复及复验对应关系见 [审核表](CODE_REVIEW_FINDINGS.md)。玩家侧改动属 COMPAT，专用测试档的可选恢复字段属 SCHEMA+，F3 流程和模型部署校验属 OPERATIONAL。沿用玩家存档键、物品 TypeID 及奖励日限。

- **失物、图鉴与奖励（001、003、004、019、020、025）**。失物按原件归属、合堆数量和投递回执结账。实际交付的掉落才写入家族图鉴。旗帜达标即给加成，实物在基地与领取标记同批落盘。地图 Boss 的专属物检查真实预制件、投递归属、原槽与日限；不能记账则撤回并补偿。发布表错型走完整兜底。测试台跨图等待失物结清及官方回基地保存。
- **刷怪、事件与巢穴（002、005、008、011、012、016、017、018）**。实刷前和异步返回后重核名额；近岸咬钩扣饵、风痕占额都以实际留场为准。官方 Boss 的岚晶取实际加强与原生战利品，兽潮可重选来向，标本鸭蛋到时孵化。静态图钉能重挂，巢穴预检资源并区分永久、临时故障，卸载时收回失去驱动的活首领。
- **战斗、耗材与表现（006、007、010、013、014、015、021、024）**。实际 Boss 招式接入加强与单击保护，霰弹按官方弹丸分摊，发射武器决定在途弹特性。重入死亡回调保留亡语槽，主动伤害应用受击减伤。14 种耗材在效果成功后扣减。墨迹先显色再淡出，浮石投掷器中英文文案说明直接命中敌人才产生溅射。
- **验收（009、022、023）**。专用槽恢复两份原始账本及物品基线，检查真正的用例目标、实物、卡片、日报页和 NPC 气泡。FX 截图缺帧及跨期条件不足记作 SKIP；自然赤月保持自己的生命周期。可写手动测试台绑定开台存档，换槽或同编号备份替换后旧会话失效。
- **L2 与构建**。在临时目录用 Windows 原构建脚本、官方 Managed 副本和工坊 Harmony 编译正式版及 Dev 版。实际执行回归包括同帧拾回后阵亡、部分合堆异常重试、写盘失败与同步换槽、近岸双咬钩与迟到回调、真实用物 IL 分支、霰弹分摊、亡语重入及 F3 恢复。独立部署 42 个模型的 52 个部件并逐一核对 SHA-256；源文件缺最后一节或目标多出一节时按预期失败。中英文 Wiki 已构建。
- **最终守卫与构建**。全库守卫 825/825 通过，无已知红项。最终正式版 SHA-256 为 `0a1c6013070d503fb4d55c7d731fcb2ef0442ce4e62816a4847c6785327b9b0a`，Dev 版为 `727a46116ef31de3712a9174c33f5032bb1a8e944a260689ac9ea542c527ba77`。Dev 版同编号备份恢复修改后，F3ValidationExecution、F3AutotestJudges、AuditModeLifecycle 复跑 3/3 通过。
- **全库执行回归**。176 组中 173 组通过。EclipseBloomParticles、FieldAdventureVisuals 在 Unity 授权 IPC 握手时退出 199，修改前的 `4791bd56` 也在同一位置退出。TidegateExportOrigin 在向临时本地 HTTP 服务建立连接时收到 WinError 10013。三项都没有取得通过证据。
- **L3 待实机**。使用专用测试槽按审核表的 BR-01～BR-05 逐项核对。另看重击落点墨面是否先出现再淡出、穿过子场景后固定图钉是否回来，以及关闭测试台后自然赤月是否继续。此次仅隔离编译和执行验证，未部署至游戏、启动游戏或读写玩家存档。

**2026-11-20 · COMPAT · L1/L2**　玩家反馈退出重进后武器消失、仓库物品变问号。修复冷启动注册、分包手持模型绑定、部分失败重试和克隆/异步资源归属。角色和仓库合成档往返、重复 TypeID 与真实包来源已纳入自动回归。故障证据与玩家侧验证边界见 [CR-2026-11-20-001 至 003](CODE_REVIEW_FINDINGS.md)。随 v2.6.1 发版：`info.ini` 升 2.6.1，WikiContent 新增中英 `changelog__v2_6_1` 并补总览，工坊简介同步；L3 待玩家侧确认。

## 2026-12-01 百兽志文案审核全修（物品 225 件、NPC 见闻、图鉴词条与招式名、飘字、日报、Wiki；COMPAT，不改 TypeID、存档键、本地化键与数值；L2 + 隔离正式真编译；L3 待 owner）

- 起因：owner 审百兽志文案，结论是事件横幅、飘字、日报、图鉴破法好，物品说明与 NPC 见闻像策划表且有人设穿帮。按「同条数改写、数值保留」全修。
- 人设穿帮（`Bestiary/BestiaryNews.cs`）：无声钟守不再开口，岚潮见闻改成写铜牌，也不传 Boss 闲话；叮当改回自称「叮当」、砧子和锤子，不再说「我货架上的瓶瓶罐罐」；Boss 传闻只有跑外勤的阿稳说亲眼见的，叮当用自称转述，其余驻守的人转述「听跑腿的说」。
- 跨表不一致：六个巢穴主的英文名统一到数据表（Rust Slime、Coal Golem、Haystack Brute、Mudflat Eel、Floating Vat、Ice Worm），物品、蓝图、旗帜跟着改；捞尸人英文 Body Hooker 有俚语歧义，改 Corpse Gaffer，金冠母鸭 Gold-Crest Hen 改 Gold-Crest Duck（`Bestiary.json` 与 `BestiaryCatalogBuiltIn` 两边同改）。岚潮横幅英文两份不一致，`BestiaryLocalization` 改为引 `StormSurgeRuntime.BannerCN / BannerEN` 同一处。
- 物品 225 件（`Integration/Bestiary/BestiaryItemCatalogText.cs`，仍两行、中文每行 ≤ 30 字，脚本逐行核过）：材料第一行写东西本身，不再写「普通家族 / 夜行家族 / 稀有家族和拟态掉的」；装备第一行写来历与护甲等级，武器第二行写「连射 / 连挥每秒约 X 伤害」；「重铸和锻造不继承」从 27 件岚染装上挪到 9 张岚化蓝图（升级前就看得到），去掉岚染装的 27 次重复；防化、绝缘两套岚染甲「电抗，另加一档电抗」的自相矛盾改成「电抗更强」，其余写「外加电抗」；英文 `the three the Warehouse` 等 3 处笔误随模板一并消除；岚染注射枪第二行超 30 字已缩；旗帜 89 面第一行按档位（普通 / 精英 / 稀有 / 巢穴主 / 拟态 / 赤月夜 / 风痕 / 斥候）、第二行按群系写收旗人的缘由，收旗人与 `GifteeOf` 不变；蓝图第一行补纸面细节；诱饵写「碰上稀客的机会翻倍」（35% → 70% 的具体数留在 Wiki）；蜂蜡烛「夜行家族」改「夜里出没的野兽」；烤肉补一句物感；金毛团改写成「毛、羽、壳都有」的金屑，兼容螃蟹、海鸥等；中文「37 号」写全「37 号实验区」；「实验层蓝图」补成「废弃实验层蓝图」。
- 图鉴：习性里的词条显示名改「施法闪身、死后不散、残血发狂、入夜发狂（EN Night Frenzy）、啃护甲」；五个过短的招式名改「箱底偷袭、甩一身泥、破罐扑出、脚下结冰、闪到背后」；只改 NameCN / NameEN，id 不变。冠菌蚓出没写「钓点旁林边的土里」。
- 飘字与日报：诱饵用不了的两句改说「稀客」，账本暂不可写的「现在记不上」改「现在用不了，过一会儿再试」；蜂蜡烛点着的飘字改「烟里一股焦蜜味」，不再和驱兽烟重复「呛人」；巢穴易主的头条正文改成不挑群系的「地上只剩一圈压塌的印子」；稀客落网的主语「猎手」改成日报惯用的「某鸭」。
- Wiki：三对中文页（WikiContent 与 wiki-site 生成页）「37 号」写全；Wiki 是攻略，诱饵概率等数字保留。repowiki「鸭科夫百兽志」改招式表四行并补「文案复审」一段。
- 守卫：`BestiaryBannerGuard` 第 5 条原来钉死第二行整句，改钉第二行开头（「叮当很喜欢收这面旗，」等）并要求只有两行；反向验证把零号区一面旗改写成羽织 → 转红，按 SHA-256 还原。
- 验证：`run_guards.py --changed-only` 343 / 0；回归 `BestiaryItems`、`BestiaryRules`、`ContentThirdReviewFixes`、`DailyReportHostUI` 4 / 0；隔离正式真编译（`GAME_PATH` 指 scratchpad 的 Managed 拷贝）Build succeeded，游戏目录 DLL 哈希不变、未部署；`vitepress build` 通过。Dev 构建没跑（没改 Dev 代码）。
- L3 待 owner（英文界面同样看）：出击岚潮外溢后找无声钟守问候，应是括号里写铜牌，不是开口说话；找叮当问候，应自称「叮当」；物品栏悬停任一百兽志材料 / 岚染装备 / 岚化蓝图 / 旗帜，说明两行不出框；图鉴百兽志页签里提灯鸭、搬运鸭等的「习性」不再出现「亡语留场」「半血变身」。不合格：字出框、显示键名、英文界面有中文。

## 2026-11-29 鸭科夫百兽志打样 + 审查全修（分支 bestiary，第二版已提交 `89779cc7`、未推送；第二轮 F3 11 项通过；11-30 第三版铺到六张官方图、同日 42 个家族各配专属招式，未提交、未实机；游戏目录是 v2.7.4 正式版；COMPAT；L2 + 隔离 Dev / 正式真编译 + L3 owner F3（第二版））

- 打样：零号区 3 个家族，在官方 `CharacterSpawnerRoot.StartSpawn` 前把选中根的 preset 表换成家族克隆，角色仍由官方刷怪器创建；不新增 TypeID、存档键、ModConfig 键或官方任务。结构见 repowiki「鸭科夫百兽志」。
- 审查全修：[CR-2026-11-29-B01 至 B13](CODE_REVIEW_FINDINGS.md)。判据拆成 `Screen`（根能不能接，12 条固定顺序）与 `Decide`（挑家族与带 Extra 的上限），删旧 `Judge`；数据表加 `replace` 名单。
- 守卫：`BestiarySpawnBudgetGuard` 改钉新取数、门控与冻结、任务按本图场景表避让、克隆命名与只在关卡没了才销毁；`BestiaryDataRegistryGuard` 加名单封闭集合与类别、空名单拒收。反向：新断言 26 处逐一改坏均转红；改生产判据 6 处（去 Override、对调 Static / Unlisted、上限不算 Extra、`@root` 放行野兽根、去两条名单校验）夹具均转红；均按字节还原，`git status` 前后一致。
- 回归：`BestiaryRules`（54090 条断言）、`TidegateDrillJudges`，以及从地图选择助手抽方法的 `EntryAndReforgeCompatibility`、`IntegrationLeafOwners`、`ModeEntryPaymentDelivery` 全 PASS。
- 编译：`GAME_PATH` 指向游戏程序集拷贝，Dev 与正式各一次 0 错误，最后一次为正式构建，DLL 只在工作树 `Build/`，没有部署（主工作区还有别的会话未提交的改动，部署方式待 owner 定）。
- 全量守卫：除 16 项工作树缺本地资源的常驻红项（干净签出基线）外全 PASS。
- 2026-11-30 F3 验收引导（owner：百兽志区一个按钮，右上提示做什么、预期什么，实时记成败，手动翻下一项）：`BestiaryTestGuide` + 纯判据 `BestiaryTestGuideJudges`，十项对应 `M_BESTIARY_01`–`04`；提示卡与热键门控从录制模式原样提成 `DevStepOverlay` 两边共用；顺手修倒下数（官方 `Health.DestroyOnDead` 会销毁尸体，成员家族另存一份，空引用算倒下）。新守卫 `BestiaryTestGuideGuard` 反向 41 处、常驻 HUD 登记反向 3 处、夹具判据反向 17 处均转红并按字节还原；`BestiaryRules`、`PromoRecordingLifecycle` PASS；全量守卫 805 项除 16 项基线红外全 PASS；隔离 Dev / 正式真编译各 0 错误（Dev DLL 有引导类型、正式 DLL 没有），最后一次为正式构建。同日 owner 发完 v2.7.4 后，分支快进到 main `3e06bdb4`（分支本身没有提交，改动仍在工作区），台账、覆盖表与编译清单三方合并为纯新增；全量守卫 807 项除 16 项基线红外全 PASS；全量回归 169 / 6，其中 5 项是工作树缺官方 DLL 路径、Unity 编辑器或本地资源（补 DLL 路径后两项 PASS），`TidegateCargo` 在干净的 main 同样缺作者导出时同一处失败，与本改动无关；隔离 Dev 真编译 0 错误并部署到游戏（DLL SHA-256 `A3E71FAE…` 一致），v2.7.4 正式版 DLL 备份在 `Build/deploy-backup-20261130-v274/`；未实机。
- 2026-11-30 owner 反馈键盘没有小键盘，也没有 PgUp / PgDn：引导热键改成主键区 `]` 下一项、`[` 上一项、`=` 记通过、`-` 记不通过、`\` 结束（从游戏资源读出官方默认键盘绑定，这五个键都没用到，Mod 其它热键也不占）；提示条、F3 区说明、判据提示、覆盖表人工步骤、repowiki 与 `DebugAndTools/AGENTS.md` 同步，录制模式热键不动。`BestiaryTestGuideGuard` 加钉引导热键不用导航键与小键盘、五个键齐全，反向 3 处均转红并按字节还原；全量守卫 807 项除 16 项基线红外全 PASS；`BestiaryRules`、`PromoRecordingLifecycle` PASS；隔离 Dev 真编译 0 错误并重新部署（DLL SHA-256 `C7AFA522…` 一致）；未实机。
- 2026-11-30 owner 第一轮 F3 实机（Player.log，零号区正常出击两趟）：接管、打倒 7 只、模样与血条名字、官方特殊敌人原样通过；英文名字、竞技场不接管、回到正常出击恢复接管、击杀任务避让四项是手动记的通过，游戏里没出现对应情况（没切语言、没走 BossRush 地图选择、两趟都没有判 Quest 的根），留待第二轮。查出两处并修：① 三个家族只出两个——按日志里的种子与根号重放，弹弓顽童两趟抽中的根都排在子场景 14 只上限之后被判 Cap；`BestiaryRules.PreferUnseen` 改为本趟没接管过根、又能接这个根的家族优先，出击状态按家族记根数；回放两趟开头三个根三个家族各一个，只按权重的对照组没有弹弓顽童。② 拾荒雏鸭 7 次击杀官方 7 次报「release的对象与调用者不一致」并打整段堆栈——官方 `Slot.Plug` / `Unplug` 自己会刷新装备外观，`EnemyOutfitKit` 插完又手动 `ForceInvokeSlotContentChangedEvent`，同一件帽子建两个外观代理，角色在官方 100 m 距离休眠里没激活过时被换掉的代理不退订；去掉两处手动刷新（同一入口也服务潮闸镇、末班编组站），潮闸镇夹具替身 `Plug` 照官方计一次刷新。反向：再加回手动刷新 → `TidegateDrillJudges` 红；去掉优先 → `BestiaryRules` 红；出击不记根数 / 传 null → `BestiarySpawnBudgetGuard` 红；均按字节还原。全量守卫 807 项除 16 项基线红外全 PASS；`BestiaryRules`、`TidegateDrillJudges` PASS；隔离 Dev / 正式真编译各 0 错误；游戏目录已换回 v2.7.4 正式版（SHA-256 `780554B0…` 一致）；修复未实机。
- 2026-11-30 owner 拍板改成泰拉瑞亚式环带刷怪（§10 两项：原版敌人全保留；每趟只有前 12 只掉尸体箱）：官方刷怪根一律不碰，删掉 `StartSpawn` 前置、换 preset 表、`Screen` 十二条、任务避让与接管比例；`AddCreatedCharacter` 后置改成只读，记官方角色与出生点（新文件 `BestiaryRoster.cs`，已登记编译清单）；`BestiaryRaid` 每秒点数，在玩家所在子场景、35–60 m 环里的官方出生点上按官方 `CreateCharacterAsync` 一次造一只。owner 硬要求性能不超过纯官方、也不超过接管版：官方 + 百兽志的存活数、活跃数都不超过本趟官方自己的峰值（活跃峰值 `firstDelay` 后才采），超了先收回没交手的，收不回记 `overTicks`；不在玩家子场景、超过 100 m、或满血超过 80 m 连续 5 秒就收回。刷点先过 `SpawnPositionHelper.TryResolveReachableFrom`，第一次用再过 `FieldAdventureRoute.IsWalkable` 真算路，不通过 60 秒后重试、3 次作废。数据表改 `ambient` 与 `bases`（未发布，直接改 schema）；验收引导换成 11 项对应 `M_BESTIARY_01`–`06`，开着时掉落预算临时为 2。实施中查出并修：`OverOfficialPeak` 把进图 `firstDelay` 内每一秒都算成超出（活跃峰值还是 0）。守卫：`BestiarySpawnBudgetGuard` 重写、`BestiaryDataRegistryGuard` 改钉底模白名单与同一模样和环带范围、`BestiaryTestGuideGuard` 改钉掉落预算先存后改与快照字段都有人填；反向 66 处、夹具判据反向 14 处均转红并按字节还原，`git status` 前后一致。`BestiaryRules`（277305 条断言）、`TidegateDrillJudges` PASS；全量守卫 807 项除 16 项基线红外全 PASS；全量回归 171 / 4，4 项与基线相同（两项要 Unity 编辑器与本地资源、`TidegateWater` 缺作者导出、`TidegateCargo` 在干净 main 同处失败）。隔离正式 / Dev 真编译各 0 错误（游戏目录 DLL 前后不变），之后 Dev 构建部署到游戏：DLL SHA-256 `CABD716E…` 与 `Build/` 一致、`Bestiary.json` 一致；资源包脚本因工作树缺本地包在复制前就停了，游戏里 82 个发布包与主工作区逐个 SHA-256 一致。v2.7.4 正式版 DLL 备份仍在 `Build/deploy-backup-20261130-v274/`；未实机。
- 2026-11-30 owner 指出「开局一直不刷不正常」（好方法都可以用）：查出三处原因——存活峰值上限（开局官方全员活着就到顶）、活跃峰值等待期内不采、开局官方出生点都被官方自己占着。改：性能上限只剩一条「醒着的官方 + 百兽志 ≤ 原版本趟最挤处同时醒着的数」（新 `BestiaryCeiling`：官方角色按出生位置登记，格里是同一子场景、官方休眠半径内活着的官方数，倒下退出、上限只升不降；存活数不设上限）；刷点加两个来源：`RandomCharacterSpawner` / `WaveCharacterSpawner.Init` 两个只读后置收普通敌人刷怪器关卡设计放的全部点位（敌人表有家族底模的才收，不改官方字段），环里没有能用的点时在环上散列取 2 个方向往下打地面层、过同一套可达判据、通过才刷并记成已核刷点；玩家锚点吸不上导航面时整轮早退；`firstDelay` 20 → 8 秒；验收引导 01a 加「进图 60 秒还没刷出判不通过」，02 改读「醒着 官方+百兽志/原版最挤处」；覆盖表、repowiki、夹具 README 同步。没加 55 / 65 m 挂起：80 m 外没交手的已收回，醒着的总数由上限压住。`BestiarySpawnBudgetGuard` 改钉三个只读后置、点位与敌人表只读、上限记账与兜底取点顺序，反向 16 处、夹具判据反向 10 处（含「开局官方满员不刷」回归）均转红并按字节还原，`git status` 前后一致。`BestiaryRules` PASS（上限记账对暴力计算 200 趟属性测试）；全量守卫 807 项除 16 项基线红外全 PASS；全量回归 171 / 4（与基线相同）；隔离正式 / Dev 真编译各 0 错误、百兽志无警告；Dev 构建部署到游戏：DLL SHA-256 `CEEAD037…` 与 `Build/` 一致，`Bestiary.json`、`GameplayCoverage.json` 一致，82 个发布包与主工作区一致（资源包脚本照旧在复制前停）。v2.7.4 正式版备份仍在 `Build/deploy-backup-20261130-v274/`；未实机。
- 2026-11-30 owner 第二轮 F3 实机（Player.log，Dev `CEEAD037…`，零号区正常出击两趟，中间走一趟竞技场）：11 项全部通过，01c、01e、06 为手动记。`RAID_OPEN` 后几行就刷出第一只，开局不刷已解决；性能上限第一趟从建立时的 2 涨到 13、第二趟 11，两趟 `overTicks=0`，02 判通过时读数「醒着 5+5/13」；刷点 124 个几乎全来自官方刷怪器的关卡点位（`officialPoints=124` / `123`），环上兜底只用到 1 次（`sampledPoints=1`），`unreachable` 12 / 20 次；三个家族都刷出；前 2 只掉箱、之后 4 只不掉；收回 3 + 2 只；竞技场里没建立；回到正常出击重新开刷。第一轮的换装报错没再出现；日志里的错误（击杀提示模组找不到 HUDManager、官方「已经在加载场景了」、基地 `casino_building` 没有预制体、官方游戏机 `Slot.Plug` 空引用）都不在百兽志。01e 是提示还停在「到设置里把语言切成英文」时手动记的通过，游戏里的英文名字没看到，留待下次。游戏目录已换回 v2.7.4 正式版：DLL SHA-256 `780554B0…` 与备份一致、`GameplayCoverage.json` 与 main 一致；`Bestiary.json` 留在游戏目录，正式版不读它。
- 2026-11-30 第三版（owner：继续以最高质量完成百兽志计划）：六张官方出击图全部接入，每图 7 个家族共 42 个（普通 3 + 夜行、天气、稀有、精英各 1），底模优先用本图官方实际刷的普通敌人（离线读本机关卡文件核过），J-Lab 实验体借丧尸、37 号白熊借熊、风暴区雷光幽灵借幽灵。数据表加 `slot` / `weather` / `indoor` / `chance` / `exp` / `traits` / `prey` / `pack`（未发布，直接扩 schema），结构校验拒收夜行不写夜、天气家族不写天气、稀有没有概率、`flee` 与 `skittish` / `hunter` / `caller` 同用、捕猎对象同阵营或跨群系、精英手下不是同群系同阵营普通家族或满编超过存活上限等；`BuiltIn()` 兜底拆到新文件 `BestiaryCatalogBuiltIn.cs` 并按数据表逐条生成。挑家族每秒取官方时段、官方天气（含强制天气）、玩家子场景是否室内：夜行只在夜里，天气家族要天气对上且在户外（写 `indoor` 的室内也刷），稀有开图时每个按概率掷一次、一趟最多 1 只，精英进图 90 秒后才出、一趟最多 2 只且要放得下领队加最少手下；「没出过的优先」只管普通 / 夜行 / 天气。精英刷出后每秒在领队身边 2.5–5 m 补一只手下（与领队连通、离玩家不近于 25 m，不看预热 / 间隔 / 附近敌人数，存活上限、性能上限、冻结、在途照挡），领队倒下、被收回或 12 秒没补齐就停。经验乘家族倍率（稀有 3、精英 2）。习性层 `BestiaryEcology`（新文件，纯判据 `BestiaryEcologyRules`）：稀有家族 `flee` 见人或挨打就逃 10 秒（感知先存后压、背离威胁 20 m 取连通点、每秒重压），`skittish` 血少 35% 跑 6 秒一次，`caller` 第一次挨打叫 25 m 内不同阵营于打人者的同伴，`hunter` 没目标时追 20 m 内阵营不同的猎物家族，`scavenger` 去 30 m 内 90 秒内的新尸体（官方的由出击按最后见到的位置报），精英手下设官方 `leader` / `leaderAI` 跟着走、领队倒下溃散 8 秒；只改登记过的成员自己的官方 AI 字段，感知与领队先存后写、注销与关闭原样写回；挨打 / 倒下订阅成员自己 `Health` 的实例事件，幂等、四处退订，`BestiaryMember.OnDestroy` 也退订；所在子场景被官方隐藏时只走计时；稳态不分配、不做场景查找。F3 引导加 9 项共 20 项：07a–07h 在零号区看夜行、天气、稀有逃跑、精英带队、溃散、拾尸、捕猎、呼救（`M_BESTIARY_07`），08 请 owner 去别的官方图看名字与模样（`M_BESTIARY_08`），每项按 `ScenarioFor` 设 `DevScenario`、开始先存、结束还原；Dev 场景覆盖只改百兽志自己的挑家族环境，不碰官方时间与天气。守卫：`BestiarySpawnBudgetGuard` 加钉挑家族环境只读官方、Dev 覆盖只在 Dev、稀有开图掷一次、补手下挡法与调用点、习性层只由出击建一个且五个接点各一处，新守卫 `BestiaryEcologyGuard` 六组（只经 `AiOf` 改字段、先存后写写回、无运行时查找与反射、订阅幂等与退订、稳态不分配、接线顺序）反向 71 处，`BestiaryTestGuideGuard` 加钉用例号格式与顺序、汇总项数、Dev 场景三处赋值与先存后改、快照字段三处来源与读数，反向 20 处另加 2 个正向探针，`BestiarySpawnBudgetGuard` 含 `OnDestroy` 退订在内反向 19 处，均转红并按字节还原；夹具 加六张图组成、槽位与习性结构校验、槽位判据与 Dev 场景、精英手下只数与刷点、习性判据（尸体缓冲对暴力模型随机游走）与 07a–08 判据，反向习性 14 处、引导 6 处转红。三个新文件已登记编译清单。`BestiaryRules` PASS；全量守卫 808 项除 16 项基线红外全 PASS；全量回归 171 / 4（与基线相同，`AuditCombatSeptember` / `SkyIslandCombatRuntime` 补官方 DLL 路径、`TidegateExportOrigin` 重跑后通过）；语法探针 PASS；隔离正式 / Dev 真编译各 0 错误、百兽志 0 警告（正式构建里只有 Dev 场景写的三个挑家族字段恒为默认值，定点 `#pragma warning disable 0649` 并写明原因），正式 DLL 有习性层、没有引导与 Dev 场景，Dev DLL 都有；游戏目录 DLL 前后都是 v2.7.4 `780554B0…`，没部署；未实机。
- 2026-11-30 家族专属招式（owner：「要像泰拉瑞亚那种生态，有各种各样自己独立的机制或者攻击方式，不是改个名换个样子的怪」）：42 个家族各配一条、不共用，15 类（命中附带、落招、抛物、区域、光环、扑击、狂暴、正面减伤、护盾、号令、照明弹、伏击、闪现、警报、撒粮），每图至少 5 类、三个普通家族互不同类，号令 / 照明弹只给精英、精英不伏击；数据表加必填 `ability`，结构校验 `ValidateAbilities` 在 `TryParse` 里交叉核对。招式表与纯判据在新文件 `BestiaryAbilityRules.cs`（§4.8 第 2 层），执行是习性层另两份 partial `BestiaryEcologyAbilities.cs` / `BestiaryEcologyAbilityEffects.cs`（后者是行数超预算时原样拆出的结算与还原），表现在 `BestiaryAbilityFx.cs` / `BestiaryAbilityFxParts.cs`（子代理写，复用竞技场试炼与 BossRushFxKit 的形状，只有火、照明弹、落雷带瞬时点光），四个新文件已登记编译清单。开火、近战、寻路仍归官方行为树。公平与范围：只有离玩家 50 m 内的成员放招、刷出 / 现身后 2 秒才放第一招；目标点伤害先画真实半径的预警、落点锁定，抛物飞行即预警、提前量只算一半最多 4 m，扑击先蓄力站住，翻滚躲得过；伤害按受害者生命上限比例（单招上限 20%，档位 0.8–1.3、家族倍率夹 0.5–1.5、打怪折半），最坏一招 39%、连落三道打不死满血；经官方 `Health.Hurt` 一次、无视护甲并标成效果伤害，状态用官方燃烧 / 中毒 / 触电 / 流血，按官方阵营判敌我，潜伏中的不挨打。还原：减速 / 加成是 `CharacterItem` 上的官方运行时修饰，一人只挂一份（取更强、更晚）并在到点、人没了、关闭时摘；正面减伤与护盾经 `ReceiverDamageScaling` 登记成员自己的受击体，倒下、注销、关闭与 `BestiaryMember.OnDestroy` 撤销；伏击不碰官方显隐，只把官方模型根沉到地下 3 m、现身 0.45 秒升回，感知照逃跑先存后压；命中附带只在这一趟有该类家族时才订阅玩家 `Health` 的实例事件、换人与关闭退订。成本（§4.12）：每秒判一次触发，预警 / 区域 / 被减速的人放在构造时建好的定长池（12 / 12 / 16），出击每帧调 `Frame`，闲着只判四个计数；伏击定身的加成不让它每帧扫成员（审查时自己查出的漏判，已改并钉守卫）。F3 引导加 07i（零号区见到 3 类招式，自动）共 21 项，读数加放过几类、几次。守卫：新 `BestiaryAbilityGuard` 八组（招式表绑定、八个接点各一处且先后固定、每帧成本、公平与范围、还原、伏击只动模型根、表现不碰玩法、F3 读数只在 Dev）；`BestiaryEcologyGuard` 改为三份 partial 合看，并补「调用表达式当接收者」的计数核对（反向探针 `AiOf(m).StopMove()` 原先漏网）；`BestiarySpawnBudgetGuard` 改钉每帧推进与 `OnDestroy` 撤销受击体；`BestiaryTestGuideGuard` 加两项读数。反向 55 处均转红并按字节还原。夹具 `BestiaryRules` 新增 `AbilityTests.cs`：常量、招式表合法、一家一条、不是换皮（每图类别数）、公平最坏情况、校验拒收 40 条、数据表拒收、伤害 / 几何 / 减速合并（2000 次随机叠加）/ 触发、07i，PASS。全量守卫 809 项除 16 项基线红外全 PASS；全量回归 170 / 5，`TidegateExportOrigin` 重跑通过即 171 / 4 与基线相同（`TidegateCargo` 在工作树缺作者导出时走仓库里的摘录、在同一处失败，输入与 main 逐字节相同，main 上 PASS）；隔离正式 / Dev 真编译各 0 错误 0 警告（正式 DLL `3F0A4C7E…`），游戏目录仍是 v2.7.4 `780554B0…`，没部署；未实机，人工清单见 repowiki「鸭科夫百兽志」的「还要实机确认的」。计划里的岚潮外溢、巢穴与招牌怪、材料 / 配方 / 蓝图与 TypeID、图鉴页签、三张 Mod 图等，owner 在另一会话问答定稿后再做。
- 2026-12-01 P0 共用底座（owner 无人值守授权「全部开始实现」；计划 13.1；COMPAT；L2 + 隔离正式真编译；未提交、未部署、未实机）：新 `Integration/Bestiary/BestiaryItemIds.cs`（225 件 TypeID 500223–500447，只写一个字面量、按类别逐段偏移；AGENTS.md §4.3、`docs/contracts.md` §1 与 ID 表同次改到 500447）、`Bestiary/BestiaryMechanicRules.cs`（走法 14 种、被动词条 14 条，静态表 + `Validate`；数据表与兜底每个家族加 `gait` / `affixes`，只是数据，行为归 P5）、`Bestiary/Save/BestiarySaveData.cs`（`BossRush_Bestiary_v1`、`BossRush_StormSurge_v1` 字段表与默认值，codec 归 P1）；`BestiaryLocalization` 加 8 条事件横幅键与 1 条 HUD 键；`BestiaryRoster` / `BestiaryRuntimeModule` 加 Mod 图守备槽位与守备角色两个登记入口（槽位按已站一人进性能上限，角色格号 -1 只进清点），击杀 handler `OnGlobalDead` 只定签名、未订阅；名册 1.6 的 18 个 Mod 图家族与 18 条招式进数据表、兜底与招式表（三个群系没有 `ambient`，不会刷；岚雀群、星屑萤群底模先用幽灵占位）；`BestiaryCatalog` 夜间注释改成 22–6。新守卫 `BestiaryItemIdsGuard`（反向验证转红并按字节还原）；`BestiarySpawnBudgetGuard` 放行守备槽位那一处 `Ceiling.Add` 并钉住两个入口的写法，反向 3 处（守备角色进上限、槽位不计数、槽位不进上限）均转红并按字节还原；`architecture/modules.json` 与 `GameplayCoverage.json` 登记 `Integration/Bestiary`。`BestiaryRules` PASS（含机制库解析拒收、60 个家族 / 60 条招式）；全量守卫 810 项除 16 项基线红外全 PASS；隔离正式真编译 0 错误 0 警告；repowiki「鸭科夫百兽志」、夹具 README 与名册 1.6 同步。
- 2026-12-01 F 包搬库（计划 6.13 / 13.2；SAFE〔只搬家与拆文件〕+ 新登记表与守卫；L2 + 隔离正式真编译；未提交、未部署、未实机）：`Bestiary/BestiaryAbilityFx.cs`、`BestiaryAbilityFxParts.cs` 原样拆进 `Bestiary/Fx/` 9 份（入口与配色、发射器预设、一次性演出、六个持续对象各一份），编译清单同步（CRLF），拆前拆后隔离编译 DLL 长度同为 8476160；`BestiaryAbilityGuard` / `BestiaryEcologyGuard` / `BestiarySpawnBudgetGuard` / `BestiaryDataRegistryGuard` 改为递归读 `Bestiary/`，表现层那条按 `Bestiary/Fx/` 认文件（反向验证：Fx 子文件里伤人、另开 JSON、Harmony 补丁、全局监听、少一份文件都转红）。新 `Assets/Data/BestiaryFxManifest.json`（17 个库特效全为 review，60 条招式，39 条待做覆盖走法 / 词条 / 事件 / Boss 登场 / 岚染，6.14 的 16 个打击感场合）与 `tests/BestiaryFxManifestGuard.py`（色板与预算、风格主色、预算 / 四层 / 起承收 / 声音键 / 入口齐全、招式对表、源码禁纯色 / 默认材质 / 回弹缓动 / 写 timeScale / 库外现画；21 种破坏反向验证全红、字节还原）。已知问题记在登记表 styles：Spark、Lightning 亮色偏蓝白，Aurora 青绿配淡紫，不在色板，留特效复审轮改。全量守卫 PASS=795、只剩 16 条本地基线红；BestiaryRules PASS；repowiki 百兽志篇同步。
- 2026-12-01 T 包百兽志全自动验收（owner 11-30「F3 能够自动化完成的就自动化完成，非必要不人工」「百兽志一个全自动验收、一个需要人工的，总共两个按钮」；计划 13.9；COMPAT，整份 Dev；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机）：F3 百兽志区加「百兽志全自动验收」按钮（共两个，人工引导按钮在全自动跑时不动它开的引导），不进全流程验收。执行器与天空岛全自动共用，新增口径 `F3AutotestProfile`（Judges；天空岛口径 `Sky` 规则不变，旧 5 参 `ValidateTable` 转发），百兽志口径是 `BEST_AUTO_` 步骤、`M_BESTIARY_NN` 清单、没有剧情阶段；共用执行器的分派、断言求值与开跑门第一句按口径分流。新文件 `DebugAndTools/F3GameplayValidationAutotestBestiary.cs`（已登记编译清单）：会话三段（基地开引导、读表、取快照 → 四个出击阶段各占一段预算 → 还原：收引导、回基地、环境复位、剧情读回、收物品、记钱），专属动词 10 个（官方信标出击 / 经地图巡游登记进竞技场 / 回基地 / 引导跳项 / 等引导判定带辅助 / 贴近 / 跑远 / 打倒 / 打一下 / 换英文）、断言 4 个；会写状态的 6 个方法先过写入门。判定一律交给人工引导的纯判据（`BestiaryTestGuide.AutoJump` 走 `StartStep`、`AutoVerdict` 只读）。fight 辅助那一步解除无敌让主角真的挨打（Dev 构建里 `ProtectCurrentPlayer` 看 `PlayerExposed` 早退，血量 75% 以下回满，逐步与会话两层 finally 关掉）。新表 `Assets/Data/BestiaryAutotest.json`：5 个阶段 25 步覆盖引导 21 项里的 20 项（06 的商人与任务进度留人工，全自动断言原版敌人照常刷并引用离线守卫），覆盖表 8 行（01、08 截图待看，其余自动）。`tools/check_dll_identifiers.py` 加 2 个标识。新守卫 `BestiaryAutotestTableGuard`（名单、分派与表三方一致且不与天空岛重名、引导编号 / 群系 / 选择器 / 辅助动作对得上、等待不超预算、按表推演主角位置、换英文同步换回、覆盖与引导项齐全、表名与会话入口只在百兽志文件里（计划 13.9「全流程不引用这张表」）；22 条内存反向检查、1 处磁盘反向）；`F3AutotestOrchestratorGuard` 加百兽志会话次序、写入门、三处 `DriveSessionPhase`、还原五件事、口径分流与主角暴露两层关闭（磁盘反向 6 处）；`BestiaryTestGuideGuard` 改钉两个按钮、全自动在跑先拦、`AutoJump` / `AutoVerdict`（磁盘反向 2 处）；夹具 `F3AutotestJudges` 加第 1b 节（名单先于口径初始化、口径字段、真实表按游戏读表方式通过、8 个红样本；磁盘反向 2 处）。以上均转红并按字节还原。首轮全量守卫查出 `SkyIslandValidationSuiteGuard` 新红（无敌调用点同一行要写 `if (!_skyIslandMode)`），改为把暴露判断挪进 `ProtectCurrentPlayer`、调用点恢复原样。全量守卫 812 项除 16 项基线红外全 PASS；`F3AutotestJudges`（353 条断言）、`BestiaryRules` PASS；全量回归 168 / 7：`AuditCombatSeptember`、`SkyIslandCombatRuntime` 缺官方 DLL / Harmony 路径，`EclipseBloomParticles`、`FieldAdventureVisuals` 要 Unity 编辑器与本地包，`TidegateWater` 缺作者导出、`TidegateCargo` 在 main 同处失败（以上同基线）；`DynamicItemInitialization` 是 P0 留下的中间红——台账已扩到 500447、225 件物品要到 P3 才注册，P3 必须把它清绿；隔离 Dev / 正式真编译各 0 错误 0 警告，Dev DLL 32 个标识全在、正式 DLL 一个都没有且长度仍为 8476160。`DebugAndTools/AGENTS.md` §4.17 补百兽志按钮例外（记 `docs/ai-docs-migration.md`），repowiki 百兽志篇加「T 全自动验收」、调试工具篇同步。实机要看：两种进图在实机能不能切过去、传送落点站不站得住、夜行 / 天气 / 稀有碰不上时会超时、fight 回血来不来得及、英文名读不读得到。
- 2026-12-01 P2 图钉、巢穴与打击感（计划 6.2 / 6.12 / 6.14 与第 7 节「招牌怪物」；COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机）：地图图钉 `Bestiary/Lair/BestiaryMapPins.cs` 走官方 `SimplePointOfInterest`，精英领队暖灰、稀有鎏金、巢穴朱砂 / 淡色，跟着角色走、倒下或收回就摘、手下不挂；巢穴：六张官方图各一处（数据表群系加 `lairs`，中心借 `Assets/SpawnPoints` 里竞技场刷点，半径 18 m）、9 只巢穴主（`slot` 为 `lair`、必写 `body`，三张 Mod 图的 3 只等 P7），纯判据 `BestiaryLairRules`（在家 40% / 翻转后 60%、风暴区必在、信物待生效全在；主角同子场景离巢穴 25–75 m 时定点刷、算进同一存活与性能上限；生命按档位 6000–14000、岚化 ×3 乘岚潮系数；图钉在家朱砂、发现过淡色；拴绳半径加 6 m），出击里 `BestiaryLairs` 停官方 AI（`EclipseBloomBoss.StopVanillaAI`），移动经官方 `SetForceMoveVelocity` / `ForceTurnTo`，追人时写成员 `LairTarget` 让招式按交手放，倒下重击、散架、图钉转淡；自制身体 `Bestiary/Body/`（五种动作的纯数学、装在受击壳下的身体与受击闪抖 / 硬直 / 散架、身体包租借与卸载），藏壳经新 `Utilities/CharacterShellVisuals.cs`；身体资源见下一条（改走 `.brcm` 部件）；缺资源硬失败：这只不刷、警告一次、F3 读数记原因，不退回鸭子外形。打击感入口 `Bestiary/BestiaryHitFeel.cs`（16 个场合的手段表与登记表 `hitFeel` 一致、0.05 秒合并、顿帧只停两只角色的 Animator、击退只推主角并到点归零），表现那一半在特效库 `Bestiary/Fx/BestiaryHitFx.cs`（震屏合并、留痕、粒子、声音）；P2 接了「玩家打中有身体的怪」与「巢穴主倒下」两处，其余 14 处由各包调。引导加 21 地图图钉、22 巢穴共 23 项（都是看完手动记）；全自动加阶段「零号区 · 地图图钉与巢穴」与风暴区巢穴图钉断言、六只巢穴主各一步，共 12 个阶段 81 步，新断言 `pinned` / `lair_pins` 在新 Dev 文件 `DebugAndTools/F3GameplayValidationAutotestBestiaryP2.cs`；覆盖表加 `M_BESTIARY_21`（自动）/ `22`（截图待看）。11 个新文件已登记编译清单。新守卫 `BestiaryLairGuard`（打击感三张表与登记表逐条一致、巢穴规则常量、先停 AI 再装身体且身体为空不刷、`Body/` 不凑替身、藏壳全仓库只在 `BestiaryBody` 构造里一次、`SetForceMoveVelocity` 与 `SimplePointOfInterest` 各只在一处、销毁卸包与关闭顺序）反向 13 处；`BestiarySpawnBudgetGuard` 改钉出击 `Frame` 转给巢穴与图钉、`Tick` 里巢穴先于冻结、`TrySpawnLair` 挡法与次序、`Spawn` 调用点 5 处（正式构建 4 处）与造怪步骤里的巢穴三句，反向 5 处；`BestiaryItemIdsGuard` 改为家族旗帜不含巢穴主、巢穴主旗帜单独对数据表，反向 1 处；夹具 `F3AutotestJudges` 覆盖行改为「每条登记的人工行一行、01–08 与 21 / 22 必在」、删末行的红样本按被删的那行判，反向 2 处；以上均转红并按字节还原。首轮全量守卫查出两条新红并修：`EmptyCatchGuard` 超预算 2（P2 新加 9 个空 catch，其中 4 处是对官方 `SetForceMoveVelocity` / `Animator.speed` / 显隐的兜底，官方实现只写字段，改成判空后去掉 try，回到 966 / 968）、`BestiaryAutotestTableGuard` 要求引导 21 / 22 进全自动表（两条 P2 图钉步骤开头加 `guide_item`）。编译还查出 `BossRushInkSkin` 没有颜色，图钉色改取 `BossRushInkColors`。`BestiaryRules` 夹具加 `LairTests.cs`（常量、20000 种子掷骰比例、触发与图钉、生命与经验、数据表接线、5 条拒收、身体动作）PASS；`F3AutotestJudges` PASS；全量守卫 813 项除 16 项基线红外全 PASS；全量回归 168 / 7，7 项同基线（`DynamicItemInitialization` 仍是 P0 中间红，待 P3）；隔离 Dev 真编译 0 错误（DLL 9785344 字节，34 个 Dev 标识全在）、正式真编译 0 错误 0 警告（DLL 8512512 字节，Dev 标识一个都没有），游戏目录未动。和计划不一样、还没做的：巢穴主只打主角（「任何阵营进圈都打」没做）、各巢穴主的专属机制（分裂、断节、重组、钻地无敌）与按部位减伤没做、`isBoss` 仍为 false、发现记录只在内存（P1 存档合并后接）、岚潮翻转恒为未翻转（P4）。repowiki「鸭科夫百兽志」加「P2 图钉、巢穴与打击感」并改项数与步骤数，夹具 README 同步。
- 2026-12-01 P2 补 · 巢穴主身体改走 `.brcm` 部件（COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机）：原设计要在作者工程里把 Tripo 模型拼成预制体打 AssetBundle，改为照收集品陈列模型（owner 已实机确认过的路子）离线做成 `.brcm`：新 `tools/bestiary_body_mesh.py`（Blender 后台，`import` 收集品脚本复用导入、减面、平滑、坐标换算、绕序与写网格；先焊点再减面，不焊的话 GLB 沿 UV 缝拆开的顶点各自坍缩、切口补不上；按运动原型切块并补切口、切口 UV 取原表面，导出整体与拆开两张预览）与 `tools/bestiary_body_pack.py`（DXT1 1024 + mip、量化网格；part_00 带整张贴图、其余部件 4×4 占位；煤块傀儡暗部抬一点免得糊成黑团），收集品脚本只把末尾 `main()` 包进 `if __name__ == '__main__':`。9 只巢穴主做成 19 个部件约 10.5 MB（弹跳 / 悬浮 / 钻地各 1 块，分节虫 5 节，煤块傀儡 / 草垛 / 浮石各 3 层），切口全部补上（开口边 0），生产读法离线解析（`brcm_parse_check.py`）19 / 19 通过；`Assets/Bestiary/Bodies/` 不进公开仓库，走私有同步。运行时 `BestiaryBodyAssets` 重写：按需读部件、用 `CollectibleShowcaseModels.Parse`，材质复制 `CollectibleShowcaseModels.MaterialTemplate()`（由 private 改 internal，其余不动）只换 `_MainTex`，模板挂停用的 DontDestroyOnLoad 根、租约归零或模块销毁时销毁网格 / 贴图 / 材质；部件摆法按运动原型推（新 `BestiaryBodyGaits.SegmentZ`，叠罗汉按下层包围盒顶累加），块数不合运动原型、缺文件、格式不对、拿不到官方材质都硬失败。`BestiaryBody` 受击闪按材质选 `_BaseColor` / `_Color` / `_Tint`（官方 SodaLit 是 `_Color`，原来写死 `_BaseColor` 闪不起来）。按做出来的尺寸改两处常量：悬浮离地 1.6 → 0.6 m（身体挡在受击壳那段高度）、钻地下潜 1.8 → 2.4 m（2.8 m 高的身体只露约 0.4 m 脊背）。`compile_official.bat` 加 `xcopy /E` 部署 `Assets\Bestiary\Bodies`（隔离构建不部署，单独抽出这段对临时目录跑过：19 个文件 SHA-256 一致）。`BestiaryLairGuard` 加第 8 项（只走 `.brcm` 与官方材质、`Body/` 不碰 AssetBundle / Shader.Find / Resources.Load、切节长度两边相等、切块脚本家族与数据表巢穴主逐只一致、部署行带 `/E`、本机有身体文件时逐只核连号、块数与文件格式），反向 8 处均转红并按字节还原；`BestiaryRules` 夹具加分节摆法与悬浮高度两条。全量守卫 813 项除 16 项基线红外全 PASS；隔离 Dev 真编译 0 错误（DLL 9786880 字节，34 个 Dev 标识全在）、正式真编译 0 错误（DLL 8514560 字节，Dev 标识一个都没有）。没做：按部位减伤与受击体随身体变大（官方熊的受击胶囊比身体小，打身体边缘可能穿过去），要实机看。repowiki「鸭科夫百兽志」自制身体一段与 `M_BESTIARY_22` 的不合格说明同步。
- 2026-12-01 P5 机制库 A 档（计划机制库 A 档与 13.4 / 13.9 / 6.14；COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：新 `Bestiary/Mechanics/`（`BestiaryMechanicJudge` 23 条机制编号与纯判据、7 个借用招式；习性层 partial `BestiaryEcologyMechanics` / `BestiaryEcologyMechanicEffects`；出击 partial `BestiaryRaidBrood`），按 id 分发 7 种走法与 13 条被动词条，外加闻声、包抄、爆头击杀；决定放每秒 Tick，转向只在 Frame 里 10 Hz、50 m 内；状态池化、Tick 不分配；唯一新增的全局订阅是官方 `AIMainBrain.OnSoundSpawned`（幂等、关闭退订）；分裂 / 下蛋 / 召唤经 `CanSpawnFollower` 与同一个 `Spawn` 代刷（不掉箱、不复核 25 m、不连锁，召唤本体没了就收回）；缩壳与招式正面减伤共用一个 `ReceiverDamageScaling` 登记；不震屏、不改全局时间，没有 Harmony / 反射。没做：骑乘、拟态（9 只拟态家族不在数据表）、偷东西、吸附遮视野（`Deferred` 写明）。全自动加 5 个阶段 32 步 `BEST_AUTO_P5_*`（新 Dev 文件 `DebugAndTools/F3GameplayValidationAutotestBestiaryP5.cs`），人工清单新 feature `BESTIARY_MECHANICS`（`M_BESTIARY_51`–`59`）。守卫：`BestiaryEcologyGuard` G 组、`BestiarySpawnBudgetGuard` 第 13 条、`BestiaryAbilityGuard` Frame 门控、`BestiaryAutotestTableGuard` 第 7 条、`F3AutotestOrchestratorGuard` 登记 P5 文件与写入门，子代理反向 37 + 11 处均转红还原。合并：25 个路径里 13 处冲突逐块裁决（多为两包往同一张名单追加，两边都留）；出击 `Tick` 定为习性层 → 巢穴 → 召唤物收回 → 冻结判断，刷怪段为补手下 → 巢穴主 → 代刷 → 环带，`BestiarySpawnBudgetGuard` 的 P2 相邻串随之加上 `DismissOrphans();` 并反向 1 处；`F3AutotestJudges` 覆盖行判据合成「01–08、21 / 22、51–59 必在且与登记项一一对应」，保留 P2 删末行红样本、加 P5 缺 59 行与未知机制断言两条；`GameplayCoverage.json` 按 JSON 插入新 feature（原文排版不动）。合并后 `BestiaryRules`、`F3AutotestJudges` 夹具 PASS，全量守卫 813 项除 16 项基线红外全 PASS、全量回归 168 / 7 与基线同，隔离 Dev 真编译 0 错误（DLL 9822208 字节，36 个 Dev 标识全在）、正式真编译 0 错误 0 警告（DLL 8542208 字节，Dev 标识一个都没有）。打击感入口还没接到机制库的调用点（P5 用的是招式特效），留给特效复审轮按 6.14 换；爆头多掉材料的判据等 P1 合并后接到掉材料处。repowiki「鸭科夫百兽志」加「P5 机制库 A 档」一节、文件表一行与实机待确认一条。
- 2026-12-01 P3 物品、配方与套装（计划 13.2 P3 与名册第 2、3 节；COMPAT / SCHEMA+，TypeID 500223–500447 由 P0 登记；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：225 件（材料 46、消耗品 14、装备 54、蓝图 18、旗帜 89、小动物物品 4）的数值在 `Integration/Bestiary/BestiaryItemCatalog.cs`（纯判据），中英名、说明、图标名在 `BestiaryItemCatalogText.cs`，注册走 `BossRushDynamicItemRegistry` 的 FallbackLoader → `RuntimeItemFallback.Ensure`，ItemFactory 配置器补官方实例化，克隆源官方编号离线写死，全部进掉落黑名单；新 `CraftingRecipeRegistry`（祝融迁成第一条、行为逐字一致，百兽志 101 条随后，装备与岚染版要 `bestiary_gear` 模型已载入才进表；解锁只读写 Mod 事实，不写官方 Crafting/UnlockedFormulaIDs）；新 `GearSetRegistry`（冰霜 / 雷霆按 TypeID、龙 / 龙王按名字片段迁入，夹具对照旧判式逐例一致；百兽志 18 套两件套常驻属性 `BestiaryGearSetEffects`，停用 / 卸载 / 进图重建时摘）；掉落 `BestiaryDropRules` + `BestiaryDrops`（`Item.Drop`）。`DynamicItemInitialization` 回归由 P0 中间红转绿。守卫 / 夹具：新 `BestiaryItemsGuard`、回归 `BestiaryItems`；同步 `ZhurongWiringGuard`、`LootBlacklistDataRegistryGuard`、`ModItemIconGuard`、`DynamicItemInitialization`、`ModuleOwnerCleanup`、`F3AutotestJudges`、`BestiaryTestGuideGuard`（加 `AUTOTEST_ONLY`：只由全自动覆盖的清单项不进人工引导）、`F3AutotestOrchestratorGuard`；子代理反向 31 处均转红还原。F3 全自动加阶段 `p3_items`（`BEST_AUTO_P3_*` 9 步，`M_BESTIARY_31`–`35`，新 Dev 文件 `DebugAndTools/F3GameplayValidationAutotestBestiaryP3.cs`）。合并：51 个路径 6 处冲突逐块裁决（两边都留；`F3AutotestJudges` 判据合成「01–08、21 / 22、31–35、51–59 必在且与登记项一一对应」，加 P3 缺 33 行红样本）；掉落接线改成 `if (!IsBrood(m)) BestiaryDrops.OnMemberDown(…, IsHeadshotKill(info, player))`（P3 原写法对代刷的也掉、任何暴击都算爆头），`OnMemberDown` 改收 `bool headshot`，`BestiaryItemsGuard` 加钉这一行并反向 2 处。核对：P3 的 225 个图标名与画师清单 `docs/design/bestiary/画师说明-*.md` 逐个一致。合并后 `BestiaryItems`、`BestiaryRules`、`F3AutotestJudges`、`DynamicItemInitialization`、`ModuleOwnerCleanup` 回归 PASS，合并后全量守卫 797 项 PASS、红 17 项（16 项基线 + 预期的 ModItemIconGuard），全量回归 170 / 6（6 项都是基线，DynamicItemInitialization 转绿）；隔离 Dev 真编译 0 错误（DLL 9965568 字节，39 个 Dev 标识全在）、正式真编译 0 错误 0 警告（DLL 8676864 字节，Dev 标识一个都没有）。`ModItemIconGuard` 红是预期的：225 张图标没画，不放占位图。还没做：消耗品使用效果、武器特性、条件套装效果、旗帜发放、跟尸体箱一起掉；等 P1：`BestiaryItemFacts.Provider` / `Commit`（之前配方都不解锁、蓝图登记不上、蓝图首杀必掉不生效）；等美术：225 张图标与 `bestiary_gear` 装备模型。repowiki「鸭科夫百兽志」加「P3 物品、配方与套装」一节、文件表四行与实机待确认一条。
- 2026-12-01 P1 存档与页签（计划 6.5、13.2 P1、13.3、13.4「资源不对就硬失败」、13.9；owner 已拍板 Q10 / Q11；SCHEMA+ / COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并并接线）：两个新的 Mod 自有存档键 `BossRush_Bestiary_v1`（击杀、岚染击杀、第一次打倒、见过的掉落、旗帜已发、巢穴、材料、蓝图、当天 / 昨天计数、地图 Boss 奖励日、巢穴信物待生效）与 `BossRush_StormSurge_v1`（世界阶段只能 0 → 1、翻转日、翻转场景），复用 `BossRushSlotJsonStore` + `BossRushSaveCoordinatorEngine`（只在基地落盘、宿主销毁绕闸兜底），坏档与未知 schema 走写屏障只读不覆盖，不写官方存档键；新 `Bestiary/Save/BestiarySaveCodec.cs`、`BestiaryLedgerRules.cs`（纯函数）、`BestiaryLedger.cs`（门面）；击杀复用鸭皇图鉴那一个全局死亡订阅：`CodexKillCollector.OnGlobalDead` 第一句转给 `BestiaryRuntimeModule.OnGlobalDead`（偏离方案：宿主 `PlayerLifecycleRuntimeHooks.cs` 是 ModBehaviour partial、预算已满，加两行就红，§4.15 不抬预算，改在采集器第一句转发，与 6.5「复用图鉴已有订阅」一致），口径同图鉴、岚染合计并另记；鸭皇图鉴页头加「Boss / 百兽志」页签（新 `Integration/Codex/CodexView_Bestiary.cs`、`CodexBestiaryText.cs`，只读；没打倒过的只留剪影与出没；立绘缺图硬失败画空框记 [ERROR]）。守卫：新 `BestiaryLedgerGuard`（8 项）、`StormSurgeIrreversibleGuard`；`CodexKillTrackingGuard` 第 5 项只放行那句转发；`BestiaryTestGuideGuard` 加 `AUTOTEST_ONLY`；`F3AutotestOrchestratorGuard` 登记 P1 文件与写入口；子代理反向 13 + 8 + 4 + 3 + 2 条与编排探针 27 条全部转红还原。全自动加阶段 `p1_ledger` / `base_after` 与 `BEST_AUTO_P1_*`（清单 `M_BESTIARY_11` / `12`）。合并：30 个路径 10 处冲突逐块裁决（都是两包往同一张名单追加，两边都留）；`F3AutotestJudges` 判据合成「01–08、11 / 12、21 / 22、31–35、51–59 必在且与登记项一一对应」并加 P1 缺 11 行红样本；`GameplayCoverage.json` 按 JSON 插入；P1 的统计阶段原本接在 T 的风暴区阶段之后、合并后前一阶段停在零号区（`BestiaryAutotestTableGuard` 推演报红），给 `p1_ledger` 加第一步 `BEST_AUTO_P1_ENTER`（回基地正常出击风暴区），合并脚本此后把 `p1_ledger` / `base_after` 固定排在最后；页签破法表补 P2 的 9 个巢穴主招式（`LedgerTests` 改核 69 条）。接线（主会话）：P3 的 `BestiaryItemFacts` 去掉三个委托钩子与静态状态，读 `BestiaryLedger.Data` / `WorldStage`、写经 `MarkMaterialSeen` / `MarkBlueprintRecorded`（P1 的缓存只读，原来的「原地改再 Commit」与它的写入口不兼容）；P2 的 `BestiaryLairMemory` 改成存档读写口（`discoveredLairs` 存巢穴点 id，巢穴信物在有巢穴主的图开图时用掉并清掉，`Flipped` = 世界阶段 ≥ 1），模块不再清记忆；P3 掉落的「爆头多 1 份」改用 P5 的 `BestiaryMechanicJudge.MaterialShares`（原来两处各写一份，`BestiaryItems` 夹具加编该文件）。`BestiaryItemsGuard` 加 5b、`BestiaryLairGuard` 加第 9 项钉住这两处只经存档门面，反向 7 处全部转红、按 SHA-256 还原。合并后全量守卫 799 PASS、红 17 项（16 项基线 + 预期的 `ModItemIconGuard`），全量回归 170 / 6（都是基线），`BestiaryRules`（含 `LedgerTests`）、`BestiaryItems`、`F3AutotestJudges`、`ContentThirdReviewFixes` PASS；隔离 Dev 真编译 0 错误 0 警告（DLL 10020352 字节，42 个 Dev 标识全在）、正式真编译 0 错误 0 警告（DLL 8718336 字节，Dev 标识一个都没有）。实机待 owner：全自动 `BEST_AUTO_P1_*` 五步 PASS、亲手打倒与收回的计数、存档重读、页签显示与英文、立绘缺图空框、图鉴总开关关掉照记、巢穴发现跨存档保留。旗帜进度一行留 P4；`BestiaryMember.Storm` 由 P6 置位。repowiki「鸭科夫百兽志」加「P1 存档与图鉴页签」一节、文件表两行、实机待确认一条，P0 / P2 / P3 几处「等 P1」的说法改成现状。
- 2026-12-01 P4 旗帜（计划 6.5、13.2 P4，名册 2.5；COMPAT，不改存档 schema、不新 TypeID、不新配置键；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：新 `Bestiary/Banner/BestiaryBannerRules.cs`（纯判据：档位、门槛普通 50 / 精英 25 / 稀有 10 / 巢穴主 5，只看本体 + 岚染合计击杀；倍率打它 ×1.15、被它打 ×0.9；页签文字；谁喜欢）与 `BestiaryBanners.cs`（静态运行时，owner 是 `BestiaryRuntimeModule`：每秒比 `BestiaryLedger.Data` 引用、变了才重算点亮集合；发旗先造物品再 `MarkBannerIssued`，记不上就销毁不发，记上了进背包、放不下进仓库或官方缓冲区；最爱礼物往叮当、羽织的 `INPCGiftConfig.PositiveItems` 补键、销毁时撤回，送礼与心意簿全走 `NPCGiftSystem`）。加成接在现有 `DamageReceiver.Hurt` 前缀（`ModeHFriendlyFireReceiverPatch` 第三个消费者，一面没点亮时只读一个 bool）与招式 `HitOne`，不新增补丁；只算主角本人，随从与官方 Buff 直接扣血（流血、灼烧）不吃。图鉴百兽志详情「击杀」下多一行「旗帜」（合计 / 门槛 · 已点亮），只读。偏差（主会话按「好玩优先、改动小」定下，owner 可改）：名册写「阿稳最爱」的零号区、末班编组站、农场镇三个群系——快递员阿稳没有好感与送礼系统，改为零号区、末班编组站给叮当，农场镇给羽织；P3 的 32 条旗帜说明末行同步改，89 面里叮当 50、羽织 37、两位都喜欢 2（风痕、斥候）。守卫：新 `BestiaryBannerGuard`（8 组，子代理 28 个破坏点全部转红并还原）；夹具 `BestiaryRules` 加 `BannerTests`。全自动加阶段 `p4_banner`（7 步 `BEST_AUTO_P4_*`，清单 `M_BESTIARY_41`–`44`，在 `p1_ledger` 之前，收尾还原账本时一起撤掉）。合并：22 个路径 0 冲突（第二批祖先是 P1 / P3 / P5 合并后的快照），自动验收表与包逐字节一致。同时修 P4 报出的 P3 漏收：`p3_give` 发的 8 件百兽志物品原来收尾不收回（共用 `ReclaimAutotestItems` 只管天空岛物品），每跑一次测试档多 8 件；现在 `p3_give` 按件记基准，新动词 `p3_reclaim`（步骤 `BEST_AUTO_P3_RECLAIM` 紧跟在发物品后）按基准收回并断言回到基准；`F3AutotestOrchestratorGuard` 的写入门与 `RemoveOwnedItems` 调用方名单加上它，去掉写入门实跑转红、按字节还原。合并后：百兽志守卫 12/12、F3 编排守卫 PASS，`BestiaryRules` / `BestiaryItems` / `F3AutotestJudges` PASS；隔离 Dev 真编译 0 错误 0 警告（DLL 10042368 字节，45 个 Dev 标识全在）、正式真编译 0 错误 0 警告（DLL 8724992 字节，Dev 标识一个都没有）；全量守卫 800 PASS、红 17 项与基线逐条一致，全量回归 170 / 6（都是基线）。实机待 owner：`BEST_AUTO_P4_*` 七步与 `BEST_AUTO_P3_RECLAIM` PASS；详情「旗帜」行写成「11 / 10 · 已点亮」、不出框、英文无中文残留；加成读数 1.150 / 1.000、0.900 / 1.000；零号区的旗送叮当、农场镇的旗送羽织是正向反应、好感 +100。repowiki「鸭科夫百兽志」加「P4 旗帜」一节、文件表一行、实机待确认一条，P3 节「没做」删掉旗帜发放。
- 2026-12-01 P6 岚潮（子代理在独立工作树做完、主会话三方合并；未提交、未部署、未实机；owner 依据：计划 6.1 / 6.11 / 6.13 / 6.14 / 13.9 与名册与经济表 3.5–3.6，「全部开始实现、不限制直接往下做」；`COMPAT` + `SCHEMA+`；L2 + 隔离 Dev / 正式真编译）：在风暴区由主角或随从打倒口口口口（一枪打死、随从一枪打死、被别的怪抢走最后一击都算；主角先倒、挑战图 / 区域 Z / 裂谷不算）→ 世界阶段经 `BestiaryLedger.TryFlipWorldStage` 写 0→1，只翻一次、不可逆；击杀那一趟只有 4 秒后一条横幅，下一趟起生效（`StormSurgeState` 开图快照是唯一读点）。岚潮后：按官方天气掷岚染（晴 0.3 / 雨雪 0.5 / 暴风 1.0，数据表 `stormVariant`），岚染生命 900 / 990 / 720 / 1800、伤害 2.2 并套单次扣扳机保险（6 级头甲一次扣扳机 ≤ 20）、抽 1 条岚染词条（雷爆遗骸 / 风刃 / 导电护壳 / 疾风步 / 招雷，不进共享变异）、必掉岚晶、击杀单列；巢穴主全部岚化；本体照官方杂兵门槛公式（精英 ×2）；同时在场 +2（风暴区 +3）、掉落预算 15（风暴区 18）；七张官方图的官方杂兵经 `AddCreatedCharacter` 后置按门槛公式加强（只改这只角色的属性 BaseValue 与经验，不换 preset、不改 nameKey，官方击杀任务照常计数；出击状态建立前造的补加强），倒下 30% 掉岚晶；风痕缺模型硬失败（不刷、记 [ERROR]）。给 P10 留 `StormSurgeBuff.TryBuffOfficialBoss / TryBuffGrunt / InBuffRaid / Eligible`。守卫：新 `StormSurgeGuard`（17 条探针）；`StormSurgeIrreversibleGuard` 第 5 条钉 Dev 还原口；`BestiarySpawnBudgetGuard` 钉第 4 个补丁只转一行；`BestiaryItemsGuard` / `BestiaryLairGuard` / `BestiaryEcologyGuard` / `SandstormChampionCombatGuard` / `ModeHExtraDeathSuppressionGuard` / `PetNestDeathSuppressionGuard` / `F3AutotestOrchestratorGuard` 随结构同步；落盘反向 16 处全部转红并按字节还原。夹具 `BestiaryRules` 新 `StormSurgeTests`（落盘反向 4 处转红并还原）。全量守卫 817 项除 17 项基线红外全 PASS；全量回归 170 / 6（6 项同基线）；隔离 Dev / 正式真编译各 0 错误 0 警告，正式 DLL 8,739,328 字节、Dev 标识 47 个 absent。F3 百兽志全自动加阶段 `p6_surge` 与 10 步 `BEST_AUTO_P6_*`（`M_BESTIARY_61`–`69`）。实机要看：岚潮后的手感与难度（69）、横幅（68）、官方杂兵加强后官方击杀任务是否照常计数、岚染词条特效是否到位。合并：41 个路径 7 处冲突逐块裁决（都是 P4 与 P6 往同一张名单追加，两边都留、P4 在前；`F3AutotestJudges` 判据合成「41–44、51–59、61–69 必在」、下限 39），`GameplayCoverage.json` 三方合并无冲突并核过 JSON 与 CRLF。合并后变更相关守卫只剩基线红，`BestiaryRules`、`BestiaryItems`、`F3AutotestJudges`、`EclipseBloomRuntime`、`ResidualSunShield` PASS；隔离 Dev 真编译 0 错误 0 警告（DLL 10083840 字节，50 个 Dev 标识全在）、正式 0 错误 0 警告（DLL 8745984 字节，Dev 标识一个都没有）；全量守卫 801 PASS、红 17 项与基线逐条一致，全量回归 170 / 6（都是基线）。没做完：风痕只有门与缺模型硬失败（Tripo 已出 `10_all_windscar` GLB，还没转部件、没接造角色）；翻转演出只有横幅（天空泛光、雷声、日报、NPC 台词没做）；岚染专属特效没登记。给 P10 的接口：`StormSurgeBuff.TryBuffOfficialBoss` / `TryBuffGrunt` / `InBuffRaid` / `Eligible`。F3 风险：`surge_flip` 与 `surge_restore` 之间中断，测试档会留在世界阶段 1（下一轮 `surge_flip` 记 SKIP），`surge_flip` 还会让测试档官方击杀计数 `Cname_StormBoss5` +1。repowiki「鸭科夫百兽志」加「P6 岚潮」一节、文件表一行、实机待确认一条。
- 2026-12-01 P7 三张 Mod 图（计划 6.7、13.9；COMPAT / SCHEMA+；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：出击门槛原样提成 `FieldAdventureSupport.PassesRaidGate`，新增并列判据 `TryGetModRaid` 按三张图各自的身份认场景（不按场景名猜）；`BestiaryRuntimeModule.TryGetRaidNow` 先认 Mod 图再走普通出击，群系按身份的 sceneID 取、Mod 图只认 `official: false` 的条目；三张图写 `ambient` 与巢穴 `lairs`（坐标离线取自各图导航网格），末班群系 scene 改成身份常量 `BossRush_LastShiftYard`；天空岛单列规则只认 19 处固定出没点 `haunts`（`ValidateHaunts`），不在环带上刷；三张图开局把计划内守备槽位与造出的角色报进上限（`RegisterModGarrisonSlot` / `RegisterModGarrisonCharacter`，5 个刷怪文件各一两行），原守备、Boss、天空岛 Boss 池不动；刷点来源记进 `RAID_CLOSE`；Mod 图判夜读 `SkyIslandNight`；巢穴「没加载」哨兵改 -2（Mod 场景 buildIndex 本身是 -1）。守卫：新 `BestiaryModMapGuard`、`BestiaryModMapPointsPropertyTest`（潮闸镇、末班的证据在 local-only ArtSource，缺了记 SKIP），同步 `FieldAdventureIntegrationGuard` 等 7 条，子代理反向 38 处全部转红并还原；夹具 `FieldAdventureGate` / `TidegateDrillJudges` / `SkyIslandEncounters` 补替身与用例。全自动三个阶段 9 步 `BEST_AUTO_P7_*`（清单 `M_BESTIARY_71`–`79`），走玩家入口进图。合并：38 个路径 12 个文件 19 处冲突逐块裁决——名单类两边都留；`BestiaryRuntimeModule` 选群系取 P7 的按身份、掉落预算取 P6 的岚潮后读法；P6 给每条 `ambient` 加了 `surgeAliveBonus` / `surgeLootBudget`（缺了 Validate 拒收），P7 新接的三张图没有，照名册 3.5 补成 +2 / 15（数据表、兜底表、夹具锚点三处一致）；`BestiaryRules` 夹具保留 P6 的岚潮字段用例、去掉已被 P7 放开的「Mod 图写环带拒收」旧用例；`F3AutotestJudges` 判据合成「41–44、51–59、61–69、71–79 必在」、下限 48。合并后 P7 的 `BestiaryModMapGuard` 抓到 P6 `StormSurgeRuntime.NormalRaid` 直接调 `TryGetRaid`：改成经模块新增的 `OfficialRaidNow()`（`TryGetRaidNow` 成立且不是 Mod 图，与原口径等价），`BestiaryModMapGuard` / `StormSurgeGuard` PASS。合并后变更相关守卫只剩基线红，`BestiaryRules`、`BestiaryItems`、`F3AutotestJudges`、`FieldAdventureGate`、`TidegateDrillJudges`、`SkyIslandEncounters` PASS；隔离 Dev 真编译 0 错误 0 警告（DLL 10105344 字节，54 个 Dev 标识全在）、正式 0 错误 0 警告（DLL 8751616 字节，Dev 标识一个都没有）；全量守卫 803 PASS / 17 条基线红（新增两条 P7 守卫 PASS）、全量回归 170/6（6 条基线红，三张图相关夹具全过）。实机待 owner：三张图 `RAID_OPEN` 与 `RAID_CLOSE` 的 `garrisonSlots` / `fromHaunt`；第一只从屏幕外走来、不刷在水里铁轨车厢或岛外悬空处；Mod 图上图钉画得出来；原守备与 Boss 照旧；巢穴主走近刷出；夜行家族与画面昼夜一致；守备满员时帧率（未采样）。Mod 图 Boss 与守备队的岚潮后加强归 P10。repowiki「鸭科夫百兽志」加「P7 三张 Mod 图」一节、文件表一行、实机待确认一条。
- 2026-12-01 P8 B 档身体与世界事件（计划 6.9；COMPAT / SCHEMA+：数据表加 `event` 槽位、`swarm` 原型、全图共用群系 `all`，没有新 TypeID、存档键、ModConfig 键或官方任务；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：数据表 9 种赤月夜家族（狼底模、弹跳身体 + 分裂、每群系一种、不出岚染）与全图共用的斥候无人机 `all_scout_drone`（见人就逃、悬浮身体），身体 `.brcm` 11 块（三个团形按群系上色、无人机、养蜂鸭的蜂群）；运行时在 `Bestiary/Events/`（`BestiaryRaid` 的 partial `BestiaryRaidEvents`，`BestiaryRaid.cs` 各一行接点），判据是纯函数 `BestiaryEventRules`、夹具 `EventTests` 11 组。赤月夜：开图是夜里、打过巢穴主、约 1/9 才开；普通刷怪「离上一只的秒数」×2，存活上限与性能上限不动，每两只换一只本图赤月夜家族；丧尸类追人时开 2 m 内的普通门（与官方 `DoorTrigger` 同条件），钥匙门、任务门只记下、收场复核关卡数据；天色暗角复用随机事件血月、横幅走官方提示条；天亮或出图收场。斥候逃脱：开图掷 25%、一趟最多一只（六张官方图与潮闸镇、末班编组站，天空岛不出），逃出 60 m 收回，60 秒后来一队本图精英带手下（朱砂图钉、每秒盯人）；打下斥候就不来。兽潮：号角必开，官方时钟每过一次 6:00 掷 20%；同群系普通家族按空出的名额一批批补，打倒 24 只收场并多掉一份巢穴核；来向朱砂图钉与扬尘，常驻进度条过官方 HUD 显隐与暂停双门。养蜂鸭的蜂群从黑点粒子换成真模型群飞（`BestiaryFxSwarm`）。给 P9 的只读口：`BestiaryRedMoon.Active` / `FamilyFor`。守卫：`BestiarySpawnBudgetGuard` 第 14 条、`BestiaryLairGuard`、`BestiaryDataRegistryGuard`、`BestiaryItemIdsGuard`、`PersistentHudVisibilityGuard`、`F3AutotestOrchestratorGuard`、`BestiaryFxManifestGuard`，子代理反向 22 处全部转红并还原。全自动 6 个阶段 23 步 `BEST_AUTO_P8_*`，`GameplayCoverage` 新 feature `BESTIARY_EVENTS`（`M_BESTIARY_81`–`89`）。合并：44 个路径 10 个文件 18 处冲突——名单类两边都留；数据表总注释两边的新句子都要；`GameplayCoverage` 只把 `BESTIARY_EVENTS` 整段接在最后；`BestiaryDrops` 取 P8 的「斥候按本趟群系掉」加 P6 的 `StormVariant` 读法；`BestiaryRules` 夹具合成「九张图接入、天空岛 6 种、其余 9 种（各含 1 种赤月夜家族）、家族 79」。合并后补的接缝：P7 给 `TryPickPoint` 加了刷点来源出参，P8 的三处调用跟着改（斥候、猎杀队领队记来源，兽潮的落脚点只取点）；天空岛兽潮落脚点改走固定出没点；P8 交付时提醒「岚潮挑岚染要排除事件家族」，`StormSurgeRules.IsStorm` 加 `Event` 槽位恒否（Dev 强制岚染同样排除），夹具加一条正反样本；`BestiaryDataRegistryGuard` 的每群系槽位表（P7 加的）补 `event: 1`，反向把天空岛赤月夜家族改成 common 转红、按字节还原。P8 交付里「潮闸镇、末班编组站进了斥候白名单但不开图」一条在合并 P7 后不成立，三张 Mod 图现在都会走赤月夜与兽潮。合并后变更相关守卫只剩基线红，`BestiaryRules`、`BestiaryItems`、`F3AutotestJudges`、`DynamicItemInitialization` PASS；隔离 Dev 真编译 0 错误 0 警告（DLL 10165248 字节，57 个 Dev 标识全在）、正式 0 错误 0 警告（DLL 8784384 字节，Dev 标识一个都没有）；全量守卫 803 PASS / 17 条基线红、全量回归 170/6（6 条基线红）。没做完：天色与蜂群没有声音键，水墨横幅（`event_red_moon_start` / `end`）归特效复审轮；天空岛两种群飞（雾雀群、星尘群）还没换真模型（要各自出 `.brcm` 再调 `BestiaryFxSwarm.Attach`）。实机待 owner：`M_BESTIARY_81`–`89` 与截图（天色浓淡、横幅时机、重击手感、团的身体观感、Mod 图上的赤月夜与兽潮）。repowiki「鸭科夫百兽志」加「P8 世界事件与 B 档身体」一节、文件表一行、实机待确认一条。
- 2026-12-01 P9 小动物与钓鱼彩蛋（计划 6.9–6.11、13.9；COMPAT / SCHEMA+：百兽志存档新字段 `seenCritters`，旧档缺字段取空集；征程冠军之影的工厂与控制器只加可选参数，征程三处调用逐字不变；没有新 TypeID、ModConfig 键或官方任务；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：19 种小动物（九个群系各两种 + 冠菌蚓彩蛋），每趟 4–6 只、同屏 ≤ 6、屏幕外刷，受惊逃跑、金色 2% 只换材质，轻量物体（不建官方角色、不进性能上限、不订死亡事件），打倒掉生肉（金色另掉金毛团）并记击杀与「见过」，模型缺失硬失败；冠菌蚓：岚潮后农场镇夜里约三成、一趟最多一条，跑步声钻土、慢走捧起（官方读条 1 秒），打死不掉东西；钓鱼三档（`Action_FishingV2` 两个 Harmony 前缀各只转一行）：冠菌蚓在农场镇钓点钓冠军之影（地图版生命 40000、不备星阙、离钓点 40 m 暴怒、倒下记一次目录外 Boss 击杀），赤月夜里普通饵三分之一钓出本群系赤月夜家族，第 3 档官方原样，只有刷成功才扣 1 个饵；图鉴百兽志页签加小动物栏；F3 百兽志全自动加阶段 `p9_farm`（21 步、`M_BESTIARY_91`–`98`）；新守卫 `BestiaryFishingGuard`，子代理反向全部转红并还原。合并：19 个文件冲突全是名单类追加（两边都留），`GameplayCoverage` 只把 `BESTIARY_CRITTERS` 整段接在最后，`BestiaryRules` 夹具合成九张图的名册、`F3AutotestJudges` 下限 48 + 8 = 56；小动物身体 19 块（`.brcm`，不进 git）从包工作树拷入并逐个核 SHA-256。合并后补的接缝：钓鱼第 2 档接通 P8——`BestiaryRaid` 的事件 partial 加 `TrySpawnFished`（赤月夜里、挡法同补手下、走同一个 `Spawn`），钓鱼读 `BestiaryRedMoon.Active` / `FamilyFor(本趟群系)`，判档掷点加 Dev 覆盖 `DevRedMoonRoll`（会话收尾与模块销毁时复位），全自动 `FISH_REDMOON` 从 SKIP 改成真跑；小动物改走模块的出击判据入口（P7 的 `BestiaryModMapGuard` 钉百兽志只在 `TryGetRaidNow` 调 `TryGetRaid`，P9 原来三处直调），Mod 图按身份取群系，天空岛固定点从数据表 `haunts` 读，删掉没人调的 `RegisterCritterPoints`；守卫同步：`BestiarySpawnBudgetGuard` 事件文件 `Spawn` 3 → 4 处并钉 `TrySpawnFished` 的挡法（反向删挡法转红、按字节还原），`BestiaryFishingGuard` 改钉接通后的读法、加 3 条自带反向（赤月夜不看 P8、第 2 档不刷、掷点覆盖漏进正式），`F3AutotestOrchestratorGuard` 写入门名单加 `BestiaryP9FishRedMoon`。合并后变更相关守卫只剩基线红；隔离 Dev 真编译 0 错误 0 警告（DLL 10245632 字节，62 个 Dev 标识全在）、正式 0 错误 0 警告（DLL 8826880 字节，Dev 标识一个都没有）；全量守卫 PASS 804 / 失败 17（正好是基线红名单），全量回归（设了 `GAME_PATH`）171 PASS / 5 FAIL（都在基线内）。没做完 / 待拍板：冠军之影倒下按每帧读 `IsDead` 记，别的怪或随从打倒也算（P1 口径是只算主角亲手），留到合并 P10 结算时一起定；冠菌蚓出没点坐标是离线推的，没进游戏看；小动物立绘（画师 01 批已交 2 张，其余 17 张在后面各批）没进包前 `assert:p9_critter_portraits` 判红。实机待 owner：`M_BESTIARY_91`–`98` 与截图（小动物模样与逃跑手感、冠菌蚓捧起与钻土、真抛竿钓出冠军之影、地图版暴怒范围、征程那一战不变、赤月夜钓上来的落点）。repowiki「鸭科夫百兽志」加「P9 小动物与钓鱼彩蛋」一节、文件表一行、实机待确认一条。
- 2026-12-01 P10 Boss 进地图、岚潮后加强、专属掉落每日上限（计划 6.11 / 6.1 / 6.7 / 13.9；COMPAT：不加 TypeID、不加存档字段，每日上限与「打倒过龙裔」用 P1 已有字段经 P1 门面写，不加官方任务、Harmony 补丁或死亡订阅；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在独立工作树做完、主会话三方合并）：蚀日花冠的放置常量搬进共用遭遇表 `BossEncounterTable`、算法参数化成 `BossEncounterPlacement`（花冠只剩转调，夹具逐点对比旧公式）；岚潮后龙裔遗族进零号区洞口外、焚天龙皇进风暴区（本存档在地图里打倒过龙裔才出）、幽灵女巫夜里进农场镇麦田，每趟在家 30%、一趟至多一只，开图钉头目图钉、刷出后跟着 Boss；生成走宿主原有入口、前面 Offer 一份同一帧有效的地图版请求（绑目标子场景、不进竞技场掉落登记、不放 BGM、不乘全局 Boss 倍率、进同时在场清点）；专属掉落统一走官方 OnDead 前缀一行 `BestiaryMapBossLoot.OnCharacterDead`（剥专属物 → 今天没发过才掷 → 真放进尸体箱才记 → 没出给 3 个岚晶），女巫额外掉落、龙皇竞技场登记、龙裔掉落追踪让路；岚潮后加强：地图版 Boss、三张 Mod 图 Boss 与守备队、亡魂按加强表 × 生命系数写完读回，技能伤害 ×2 套单次保险（受伤前缀一行），官方 Boss 经 `StormSurgeBuff.OnOfficialSpawned` 转进来。新守卫 `BestiaryMapBossGuard`（子代理反向 25 处全部转红并还原），同步改 `BestiarySpawnBudgetGuard`、`EclipseBloomIntegrationGuard`、`BestiaryTestGuideGuard`、`F3AutotestOrchestratorGuard`；全自动 4 个阶段 17 步 `M_BESTIARY_23`–`30`。合并：43 个路径 8 个文件冲突全是名单类追加（两边都留），`OnDestroy` 两边都停在同一个 `#if BOSSRUSH_DEV` 里（先两边的非 Dev 行再 Dev 行），刷怪预算守卫钉的 `OnUpdate` 整句合成「小动物 / 钓鱼的 Frame 后接遭遇的 Frame」，`check_dll_identifiers` 里两边都有的 `DevSpawnNear` 只留一份；`GameplayCoverage` 与全自动表三方合并无冲突，阶段顺序 P9 农场镇 → P10 四段 → P1 存档。合并后补的接缝（P9 留给 P10 的两件）：钓出来的冠军之影设好 40000 后调 `MarkMapVersion`，星阙走统一结算与每日上限（工厂地图版本来不备星阙，P10 建议的控制器让路一行不用加）；冠军之影击杀改成和家族同一口径（P1：只算主角亲手打倒）——`OnDown` 不再每帧见 `IsDead` 就记，`BestiaryLedger.CollectKill` 经 `KillIdOf` 认出这只、过完同一套过滤后记（owner 授权按「好玩 > 可证 > 改动小」拍板：随从或别的怪打倒不该进图鉴）；`BestiaryFishingGuard` §5 改钉新接法、加 3 条自带反向（倒下又自己记、不标地图版、不看谁打的，全部转红），`BestiaryLedgerGuard` 的过滤串都还在、照常 PASS。合并后变更相关守卫只剩基线红；隔离 Dev 真编译 0 错误 0 警告（DLL 10311168 字节，67 个 Dev 标识全在）、正式 0 错误 0 警告（DLL 8850944 字节，Dev 标识一个都没有）；全量守卫 805 PASS + 17 项基线红、全量回归 171 PASS + 5 项基线红（设了 GAME_PATH；名单与合并前一致）。没做完：地图版 Boss 的特效（没有岚潮光环）归特效复审轮；贪婪宝箱怪加强没接（生命公式用在多处，加强表一行留好 ×10）。实机待 owner：`BEST_AUTO_P10_*`；岚潮后三张图有没有图钉、走近会不会出现、难度是否憋屈；尸体箱里的专属物、当天第二次只有岚晶；竞技场同名 Boss 照旧；地面射线取高度后候选点是否稳定；女巫白天不该出现。repowiki「鸭科夫百兽志」加「P10 Boss 进地图与岚潮后加强」一节、文件表一行、实机待确认一条。
- 2026-12-01 Z 收尾第一段：百兽志 Wiki、日报头条、NPC 见闻（计划 6.1「演出」、6.11、第 7 节「日报」、13.6；COMPAT：不加 TypeID、存档字段、ModConfig 键、官方任务或补丁，日报存档不动；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；主会话在 bestiary 工作树做）：Wiki 新增四对中英页 `system__bestiary`（出没、稀有 35% / 诱饵 70%、精英、巢穴主 40% / 60% / 风暴区必在、生命 6000–14000、掉落、材料与配方、九套群系装备、旗帜门槛与 +15% / -10%、击杀口径）、`system__storm_surge`、`system__bestiary_events`、`system__bestiary_consumables`，冠菌蚓一节并进坤坤彩蛋页、三只 Boss 页各补「进地图」一节；`catalog.tsv`、站点 `entry-map.mjs` / `structure.mts` / 系统类目主页同步，生成页按站点同步写出（只有换行差异的 149 个生成页按 git 还原）；`GameplayCoverage.json` 把四页挂到 `BESTIARY` / `BESTIARY_SURGE` / `BESTIARY_EVENTS`；`-10%` 改用 ASCII 减号过 `PlayerFacingGlyphGuard`。日报：新 `Bestiary/BestiaryNews.cs`（只读）给事实，`DailyReportContent.BuildHeadline` 选稿顺序改为「岚潮外溢 > 无事发生 > Boss 击杀 > 巢穴主 > 高击杀 > 多次阵亡 > 大额进账 > 稀有野兽 > 撤离 > 平常」，岚潮两版稿按当天种子选、重开不换稿。天数口径：日报自己数天（睡觉跳时不算），和官方 `GameClock` 天数对不上，所以巢穴主 / 稀有当天小计与岚潮翻转日改按日报期号记（新 `BestiaryLedger.ReportDay`），日报读「昨天」与期号同一天；地图版 Boss 专属掉落「一天一次」仍按官方天数。世界阶段与翻转日经 `StormSurgeState.FlippedNow` 与新 `BestiaryLedger.SurgeFlipDay` 读（`StormSurgeGuard` 的单一读点照钉，第一版直读 `Surge` 被它抓到后改正）。NPC 见闻：`NPCDialogueSystem.GetDialogue` 的问候 / 闲聊与阿稳的随机气泡各问一次 `BestiaryNews.TryNpcLine`：翻转当天与次日 60% 说一句岚潮见闻（叮当、羽织、阿稳各一句，其余 NPC 一句通用），之后 25% 说一句地图 Boss 传闻（龙裔洞口火光、麦田夜里的歌声；龙皇那句要先在地图里打倒过龙裔），只说见闻、不报数字。夹具 `ContentThirdReviewFixes/DailyReport` 加 `BestiaryNews` 替身（默认全关）与 `BestiaryHeadlines` 7 条用例，反向把巢穴主分支关掉转红、按字节还原。验证：变更相关守卫只剩基线红（`GameplayValidationCoverageGuard`、`PlayerFacingGlyphGuard`、`StormSurgeGuard`、Wiki 18 条 PASS）；站点构建通过、导航 80 项；回归 `ContentThirdReviewFixes` PASS；隔离正式真编译 0 错误（DLL 8,855,552 字节）、Dev 0 错误（10,315,776 字节，67 个 Dev 标识全在）。实机待 owner：岚潮翻转后回基地找叮当、羽织、阿稳多说几次话，应偶尔听到见闻；第二天日报头条是岚潮稿；打倒巢穴主或稀有家族后第二天头条。偏差记录：Wiki 冠菌蚓没有单独开页，并进坤坤彩蛋页。
- 2026-12-01 Z 收尾第二段：画师 01–12 批美术接进构建（计划 13.1、13.4、6.13；COMPAT：不加 TypeID、存档字段、ModConfig 键，运行时代码不动；L2；未提交、未部署、未实机；主会话在 bestiary 工作树做）：画师 01–12 批共 440 张全部验收合格（立绘 186、图标 225、特效贴图 20、群系横幅 9），结论记在主工作区 `docs/design/bestiary/画师对话.md`。立绘按计划进 `codex_portraits`：`tools/build_codex_bundle.ps1` 改成 `codex_portrait_*` 与 `bestiary_portrait_*` 都拷；作者工程 `CodexPortraitBundleBuilder.cs` 改成两种前缀都收、体积上限 8 → 24 MiB（作者工程未提交），分辨率照 Boss 立绘 512 / DXT5；重打出 274 张、18.4 MB（原 4.7 MB），UnityPy 回读 78 个家族、19 种小动物的立绘一张不缺，岚染 78 张，另有拟态 9 张、风痕与斥候无人机各 1 张。图标：`tools/production_icon_manifest.json` 加 225 张百兽志图标（512）、9 张群系横幅（1024）与 20 张特效贴图（512，`Assets/ui/BestiaryFx/`），经 `optimize_unity_resources.py --stage IconsBuild` 在暂存根目录重打 `production_icons`，BUILD PASS sprites=780，84.5 MB（原 56.7 MB），UnityPy 核对容器名与清单一致、全是 BC7、不超上限；跑完把作者工程被覆盖的两个编辑器脚本按备份字节还原。群系横幅：`WikiContent/illustrations.json` 加 9 条 `bestiary-biome-*`（源图 `Assets/wiki_bestiary/`），`system__bestiary`「在哪遇到」一节末尾挂一组配图（在线站三张一行、点开 1024；游戏内冒险家日志同一份清单），WebP 9 张共 0.8 MB 写进 `wiki-site/docs/public/images/scenes/`，`image-manifest.json` 同步。两个包、源图与特效贴图暂存在 `D:/code/ykf/bestiary-assets-staging/`（442 个文件，带 SHA256SUMS 与合并说明），主工作区 `Assets/` 和游戏目录都没碰；合并那天整棵拷进主工作区再正式编译部署。验证：`WikiImageAssetGuard`、`ModItemIconGuard`、Wiki 18 条守卫 PASS；站点构建通过、导航 80 项（整站同步后只有换行差异的 149 个生成页按 git 还原）。体积：两个包合计多出约 41 MB，口径与现有 Boss 立绘、物品图标一致；要省可把百兽志图标降到 256（约省一半）。特效贴图不另建计划 6.13 写的 `bestiary_fx` 包，登记进 `production_icons`，特效库按 `sprite.texture` 取来做粒子材质（少一个包、少一套加载入口）；代码还没接，留给特效复审轮。
- 2026-12-01 百兽志 PC1 合并：12 种消耗品的使用效果（计划 6.4、名册 2.2；COMPAT：不加 TypeID、存档字段、ModConfig 键，巢穴信物沿用 P1 的 `lairTokenPending`；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 pc1 工作树做，主会话合并）：草籽饵、道钉夹、蜂蜡烛、潮苔膏、中和剂、暖炉贴、引雷桩、浮石粉、诱饵、驱兽烟、巢穴信物、绝缘贴经官方使用入口生效（`UsageBehavior` + `ModeFItemConfigHelper.BindUsageUtilitiesToItem`，用不了不读条不扣件，说明写原因、中英双语）。判据 `Bestiary/Consumables/BestiaryConsumableRules.cs`；运行时 `BestiaryConsumableRuntime` 由 `BestiaryRuntimeModule` 唯一持有，`Frame` 首句布尔早返，效果只存本趟内存，出图 / 换关卡 / 倒下 / 销毁整份撤掉。别的包经无状态门面 `BestiaryWards` 各一行接入（习性、招式、机制库、小动物、物品配置），新守卫 `BestiaryConsumablesGuard` 钉住（20 个反向探针转红后还原）；夹具 `BestiaryRules/ConsumableTests.cs` 8 组（诱饵同一个随机数开图约 35%、用后约 70%；绝缘贴晴雨正好减半；各边界对），两处反向转红后还原。本包自定的数：草籽饵 60 秒、驱兽烟 12 米、赶开一次跑 3 秒、道钉夹最多 3 个（判定 0.9 米 / 高差 1.2 米）、浮石粉下落上限 2.5 米 / 秒，理由写在规则文件头。F3 百兽志全自动加阶段 `pc1_gz` / `pc1_gz_next`（`BEST_AUTO_PC1_*` 15 步，清单 `M_BESTIARY_45`–`50`；夹子、引雷桩、草籽饵、蜂蜡烛、驱兽烟另有截图给 owner 看）。合并：`merge_pkg.py`（祖先 -base7）29 个路径，`BestiaryEcologyRules.cs` 一处整份冲突是换行差异（百兽志工作树是 LF、包与祖先检出成 CRLF，内容只差 PC1 那 3 行），取包内容转 LF；两张 JSON 表按 id 追加。验证：全量守卫 PASS 807、红 16 条全是基线（PC1 报的 `UnityTextureImportPolicyGuard` 新红是作者工程里百兽志立绘 .meta 顶层旧字段 2048，已按策略工具写回 512 并重打立绘包，产物与第一次逐字节相同）；隔离 Dev 0 错误（10,367,488 字节，71 个 Dev 标识全在）、正式 0 错误（8,876,544 字节，71 个一个不在）。遗留：P11 合并时「吸附遮视野」的开始处要接 `BestiaryWards.Immune(Latch)`；打击感登记表 `consumable_effect` 一行仍是 planned，留特效复审轮改；行为取舍待 owner 看（官方幽灵不怕蜂蜡烛、赶开会让逃跑计数一起涨、巢穴信物出击里也能用）。实机待 owner：F3 百兽志全自动看 `BEST_AUTO_PC1_*` 与 5 张截图；人工补看雨天贴绝缘贴挨电、空旷处高处撒浮石粉跳下、风暴区引雷桩改劈、夜里点蜂蜡烛、带驱兽烟走过狼群。
- 2026-12-01 百兽志 P11 合并：拟态与补做机制（计划 6.9、名册 1.3 / 3.2；COMPAT：不加 TypeID、存档字段、ModConfig 键；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 p11 工作树做，主会话合并）：拟态 9 只（每群系一只，环带不挑，开图按种子掷一次 30%、20–90 秒后点名刷 1 只、挡法同补手下；装成官方战利品箱沉在地下、没有图钉；走近 3 米、挨打或用封箱胶带时现形，箱子裂开放木屑纸屑 `BestiaryFxCrateBurst`）；封箱胶带走官方 `UsageBehavior`（6 米内有拟态才能用，现形定身 5 秒，普通箱子旁用不了、不扣）；骑乘（农场主骑牧狼，照官方开车做法，骑着减伤到 1/4，坐骑倒下骑手落地步战）；偷东西与失物账 `BestiaryLostItems`（摸走 → 掉地上 → 捡回；撤离、切图、主角倒下时经官方 `ItemUtilities.SendToPlayer` 送回，倒下那一路是 `CharacterOnDeadPatch` 前缀一行转发；官方事件只在有没结的失物时订阅）；吸附遮视野 `BestiaryFxLatchVeil`（常驻全屏层，过 HUD 显隐与暂停双门）。数值改动：小偷单件价值上限按名册 3.2「档位 × 2000」改小（3–5 档 8000 / 12000 / 20000 → 6000 / 8000 / 10000），待 owner 确认，要改回只动一行。F3 百兽志全自动加 9 个阶段 37 步 `BEST_AUTO_P11_*`（feature `BESTIARY_MECHANICS_B`，清单 `M_BESTIARY_13`–`20`），`BestiaryAutotestTableGuard` 的延后项清空。合并：`merge_pkg.py`（祖先 -base6）43 个路径、11 处冲突，都是各包往同一张名单追加，两边都留；`GameplayCoverage.json` 按 feature 追加；`BestiaryItems.Configure` 里封箱胶带接成 `else if`；拟态家族排在家族声明末尾、小动物之前，家族与招式计数到 88。合并时补的两处：① PC1 抹潮苔膏解除吸附（`WardClear`）与 F3 试吸附前的清场只清了吸附状态，没撤 P11 新加的那片墨，抹药后墨会一直挂着，两处补 `CloseVeil()`，`BestiaryEcologyGuard` 新钉「任何文件里松开吸附都要紧跟 CloseVeil」（反向转红后按字节还原）；吸附开始处本来就在 PC1 的 `Immune(Latch)` 判断里，P11 的墨只在那里糊，不用另接。② 风暴区拟态的跳闸电弧是落在目标脚下的电属性落招，按 PC1 的判据就是落雷（引雷桩改劈、绝缘贴减半都管它），PC1 夹具「落雷就是这四招」改成五招，注释与夹具说明同步。验证：全量守卫 PASS 807、红 16 条全是基线；隔离 Dev 0 错误（10,426,880 字节，76 个 Dev 标识全在）、正式 0 错误（8,902,656 字节，76 个一个不在）；全量回归 170 PASS 加修好后单跑通过的 BestiaryRules，另 5 条基线红。遗留（L3 待 owner）：切图时送回的失物能不能存进档只能实机核（`BEST_AUTO_P11_FARM_LEAVE` 回基地核背包；若红，要把送回挪到更早的时机）；主角真倒下时遗体箱里有没有那件只在人工清单 `M_BESTIARY_18`；骑手位置可能比坐骑晚一帧；骑乘与偷东西借现成特效，没有专属声音。
- 2026-12-01 百兽志 PC2 合并：风痕、岚潮演出、岚染特效与天空岛群飞身体（计划 6.1 / 6.12 / 6.13 / 6.14 / 13.9，名册 3.6；COMPAT / SCHEMA+：数据表多家族 `all_windscar`、两家天空岛写 `body: swarm`，不加 TypeID、存档键、ModConfig 键、官方任务、Harmony 补丁或死亡订阅；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 pc2 工作树做，主会话合并）：风痕身体 `.brcm`（悬浮，按群系换色）到位，岚潮后暴风天每趟一次门经 `BestiaryRaid.TrySpawnWindscar` 刷出（`Teams.all`、生命 1800 × 岚潮生命系数、跟随图钉；各图借本图一个家族的招式，风暴区用自己的裂风 `windscar_gale`；倒下掉 3 个岚晶、计击杀与旗帜；缺模型仍硬失败）。岚潮演出：天边辉光（`BestiaryFxSurgeSky`，3.4 秒收掉、不改场景光）→ 远处闷雷（`BestiaryHitFeel` 重档）→ 横幅（仍是官方通知）。岚染贴身雾与细弧 `BestiaryFxStormTaint`（粒子 ≤ 12、无灯、35 米外不画、对象池），五个岚染词条与岚晶落地各一个一次性特效进登记表。天空岛岚雀群、星屑萤群换成群飞身体（`BestiaryBody` 的 Swarm 型，三团绕转）。F3 百兽志全自动加阶段 `pc2_gz` / `pc2_sky` 13 步，`BEST_AUTO_P6_WINDSCAR` 改为断言真刷出并打倒、`BEST_AUTO_P6_FLIP` 等待 5 → 9 秒（这两步 bestiary 没改过，按包的版本取）；人工清单 `M_BESTIARY_36`–`40`。三块身体（风痕与两种群飞，约 2.9 MB，local-only）按 SHA-256 拷进工作树。合并：`merge_pkg.py`（祖先 -base7）41 个路径、16 处冲突；数据表家族与特效登记表（fx 追加 8 条、planned 删 `event_storm_surge` / `storm_taint_body`、招式键加裂风）按 JSON 结构合；家族与招式计数 88 + 1 = 89，三处夹具同步。合并时补的两处：① P11 与 PC2 各自给 `BestiaryFxManifestGuard` 加了 fx 条目 `for` 的覆盖计算，合在一起后第二段会把第一段登记过的全报成重复，删掉第二段（第一段还校验写法）；fx 与 planned 同 for、两条 fx 同 for、for 少冒号、删掉岚染贴身条目四个反向探针全部转红。② 计划写明拟态有岚染变种，PC2 的贴身雾挂在角色根上，拟态装着箱子时箱子上就冒雾，等于提前露馅：`BestiaryFxStormTaint` 加 `Hold`，装箱时藏、现形时放开、回池重挂时清掉，`BestiaryEcologyGuard` 钉四处（反向各转红后还原）。验证：全量守卫 PASS 807、红 16 条全是基线；隔离 Dev 0 错误（10,465,280 字节，81 个 Dev 标识全在）、正式 0 错误（8,918,016 字节，81 个一个不在）；全量回归 171 PASS、5 条基线红，改 `Hold` 后单跑 BestiaryRules / BestiaryItems / F3AutotestJudges 通过。没做（留特效复审轮）：P10 Boss 岚潮光环、岚潮后常驻云光、余烬眼光、水墨横幅。待 owner 拍板：风暴区风痕用自己的裂风，以及图鉴里风痕的招式说明写哪条；岚潮横幅要不要换成水墨横幅。实机待 owner：`BEST_AUTO_PC2_*` 13 步与 `BEST_AUTO_P6_WINDSCAR`，`M_BESTIARY_40` 七张截图合看；`Teams.all` 让官方敌人也会打风痕，风痕可能在主角到之前就被打死。
- 2026-12-01 T 包补「每个家族一条」（计划 13.9「每个家族至少一条自动用例：刷出 → 触发 → 断言 → 截一张图」；COMPAT，整份 Dev；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机）：新动词 `spawn:<家族>[:<米>[:<只数>]]` 经 Dev 专用 `BestiaryRaid.DevSpawnFamily` 在主角前方刷指定家族（跳过挑家族概率、槽位与环带；存活上限、性能上限、冻结与在途照 `CanSpawnFollower` 挡；刷点不近于官方 25 m、八个方向找 A* 走得到的点；走同一个 `Spawn`），`ability:<家族>:<秒>` 只读等放招（`DevAbilityUses` 计数、光环开着、正面减伤挡过），等的时候主角暴露、回血，每 4 秒挑衅一次（站进射程、倒下才放的打倒、其余打一成血）。表改由生成脚本出：11 个阶段 71 步，六张官方图 42 个家族各一步（零号区、仓库区就地跑，农场镇 / J-Lab / 37 号实验区 / 风暴区各回基地出击一趟），入夜才放的借 07a 场景，覆盖行 07 / 08 的证据随之扩充。`BestiaryAutotestTableGuard` 加家族属于当前图、ability 等待留 10 秒余量、每个官方家族都有 spawn + ability（26 条反向检查）；`F3AutotestOrchestratorGuard` 写入门加 `BestiarySpawn` / `BestiaryProvoke`，主角暴露改为两处各自 finally 关；`BestiarySpawnBudgetGuard` 钉 `DevSpawnFamily` 在 Dev 区、先挡后刷、25 m 下限，`Spawn` 调用点 Dev 下 4 处、正式 3 处；`tools/check_dll_identifiers.py` 加 `DevSpawnFamily`。落盘反向 7 处（删上限门、去 25 m 下限、挪出 Dev 区、去掉 ability 的 finally、去掉两处写入门、删动词）全部转红并按字节还原。全量守卫 812 项除 16 项基线红外全 PASS，`LargeFileBudgetGuard` PASS；`F3AutotestJudges`（353 条，真实表 71 步按游戏读表方式通过）、`BestiaryRules` PASS；隔离 Dev / 正式真编译各 0 错误，Dev DLL 33 个标识全在、正式 DLL 一个都没有且长度仍为 8476160。实机要看：各图找不找得到刷点、90 秒内能不能逼出挨打 / 成群 / 入夜 / 伏击这几类招式、四张图来回切的总时长。
- 2026-12-01 特效复审 FX-A 与 Z 收尾第三段（计划 6.13 / 6.14 / 13.6 / 13.9；COMPAT：不加 TypeID、存档字段、ModConfig 键、官方任务或补丁；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；主会话在 bestiary 工作树做）：手绘特效图集 `Bestiary/Fx/BestiaryFxAtlas.cs`（20 张，精灵借自 `ModSprites`，取不到图硬失败、这一层不画、每张只报一次 `[ERROR]`，出图经 `ResetStaticCaches` 清引用）；共用 `BossRushFxBurst` 加可选 `Texture` / `Tiles`（默认 null 时行为不变），一次性爆发与常驻发射器按图取材质，2×2 序列帧每颗随机取格。已有特效换图：碎屑（墨 → 墨点、泥 → 泥点、电 → 电火花、火 / 照明弹 → 余烬，尺寸 ×1.35）、尘雾（扬尘类 → 尘团、其余 → 雾团，×1.2）、墨晕环与 12 处冲击环 → 笔刷环、岚染贴身 → 一缕雾 / 分叉电弧、预警符环 → 刻度符环（计划「预警一律带刻度的符环」）、持续区域的边 → 分段符环、护盾电弧 → 长电弧；圆环外圈按 PIL 量的可见外径（刻度 0.86、分段 0.80、笔刷 0.84）对到真实判定半径，`ArenaTrialsFx` 只加 `FlatSprite` 一个入口复用原摆法。打击感补接：主角打倒精英 / 稀有 / 拟态走「打倒精英与稀有」中档，其余爆头击杀走「爆头击杀」（判据与掉落同一 `IsHeadshotKill`；巢穴主仍在 `BestiaryLairs` 走重档；事件怪成群，只认爆头）；别的角色打中百兽志成员走「怪打怪」只出粒子；蓝图录入、图鉴条目第一次点亮各一声磬（点亮放在 `BestiaryLedger.RecordKill` 提交成功之后，`CollectKill` 的过滤与两处 `RecordKill` 原样，小动物 / 冠菌蚓第一次记也会响）；「打断与破防」「分裂自爆亡语」等 FX-B1 合并、「怪打中玩家」「重招打中玩家」等 PC3 合并后再接。守卫 `BestiaryFxManifestGuard` 三处：一次性入口认所有 `BestiaryFx*Shots.cs`、预算表认所有百兽志全自动文件且同一 id 只许一张、新第 11 条图集名字 ↔ 枚举 ↔ 图标清单。F3 百兽志全自动：`BEST_AUTO_Z_NEWS`（`M_BESTIARY_99`，翻转日成日报期号、四个 NPC 各说自己那句岚潮见闻）与 `BEST_AUTO_FXA_FX_ONE / TWO`（`M_BESTIARY_80`，新 Dev 文件 `F3GameplayValidationAutotestBestiaryFxA.cs`：11 个通用一次性特效各演一次、起 / 峰 / 收三张世界截图，核粒子上限与灯数不超过登记表、除光束外至少一处用手绘图、演这一下的调用不超过 2 毫秒；计划 6.13 第 2 道门的像素探针做成纯判据 `F3AutotestJudges.JudgeFxFrame`：起手前与峰值两帧隔 4 像素采样比对，判看得见、新变近白不超过 6%（无整屏白闪）、有颜色的变化点里蓝紫品红不超过 15%，`F3AutotestJudges` 夹具加 12 条合成帧用例、改坏色相带后转红）。Wiki `system__bestiary` 补「拟态」中英一节；文案按 13.6 词表自检，17 处命中全是误报。验证：反向探针（Z 4 处、FX-A 6 处、图集与守卫 3 处）全部转红、按字节还原；`--changed-only` 守卫除基线红外全 PASS；回归 `BestiaryRules`、`F3AutotestJudges`、`ContentThirdReviewFixes` PASS；Dev 10,483,712 / 正式 8,922,624 字节，0 错误 0 警告，Dev 专用标识 83 个、正式里一个都没有；`F3AutotestJudges` 380 条断言；站点构建通过。未实机：手绘图的大小、亮度与笔触方向要 owner 看 F3 拼图（`M_BESTIARY_80`），预警 / 区域符环换图后要在家族招式截图里看一眼外圈是否压线。
- 2026-12-01 百兽志 PC3 合并：群系武器特性、两件套条件效果、武器打击感（计划 6.3 / 6.14 / 13.9，名册 2.1；COMPAT：不加 TypeID、存档字段、ModConfig 键、官方任务、Harmony 补丁或静态事件订阅；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 pc3 工作树做，主会话合并）：9 把群系武器各一个特性（零号区流血、仓库区钉住减速、末班编组站点燃、农场镇穿甲近战、潮闸镇拉近、J-Lab 标记增伤 8%、37 号冰霜减速、风暴区连锁、天空岛打中炸开溅射），岚染版另加 25% 官方「触电」（同目标 1 秒一次）；单体持续秒伤本体 ≤ 132、岚染 ≤ 190，Boss 不吃拉近 / 钉住 / 击退、减速减半，流血 / 点燃 / 触电交官方抗性；纯判据 `BestiaryItemCatalogTraits`、运行时 `BestiaryWeaponTraits`，入口复用受击前缀 `ModeHFriendlyFireReceiverPatch`（第五个消费者，一行）与 `BestiaryRuntimeModule.OnUpdate` 一行，手里不是百兽志武器时 O(1) 返回。18 套两件套加条件效果（零号区不奔跑 ×0.75 被发现距离、农场镇站定 2 秒 ×0.5、末班编组站挨打后 2.5 秒走跑 +25%、潮闸镇齐腰水不减速、风暴区暴风天走跑 +15%、仓库区近战击退 1.5 米、天空岛慢落），`GearSetRegistry` 条件效果一节 + `BestiaryGearSetEffects`，只在穿齐时由 `SetBonusRuntimeModule.OnUpdate` 一行驱动，脱套 / 死亡 / 切图 / 卸载摘掉。武器打击感 `BestiaryHitFeel.PlayWeapon` 27 场合登记 `weaponFeel`，新增 `weapon_muzzle`（7 粒子无灯、至少隔 0.1 秒）。新守卫 `BestiaryGearTraitsGuard`、夹具 `BestiaryItems/TraitTests.cs`；改 `BestiarySpawnBudgetGuard`、`BestiaryTestGuideGuard`、`BestiaryAutotestTableGuard`、`F3AutotestOrchestratorGuard`、`BestiaryTableCases`（包内均反向验证）。F3 百兽志全自动阶段 `pc3_gz` 33 步 `BEST_AUTO_PC3_*`（Dev 文件 `F3GameplayValidationAutotestBestiaryPC3.cs`），清单 `M_BESTIARY_09` / `10`。合并：5 处文本冲突（动词 / 断言名单与分派、编译清单、编排守卫、DLL 标识、清单行数）全按两边并集，清单行下限改 96。验证：`--changed-only` 守卫 PASS=514、红 9 条全是干净签出基线；回归 `BestiaryItems`、`F3AutotestJudges`、`BestiaryRules` PASS；Dev 10,532,864 / 正式 8,942,592 字节，0 错误 0 警告，Dev 专用标识 86 个、正式里一个都没有。未实机；要 owner 拍板：Boss 控制口径、触电 25% / 1 秒、标记 +8%、浮石做成打中炸开（官方子弹无重力，不是抛物线）、「蹲」按不奔跑算、末班编组站套只认经 `DamageReceiver.Hurt` 的伤害、潮闸镇只补齐腰水；官方流血 / 点燃 / 触电实际数值离线核不到。
- 2026-12-01 百兽志 FX-B1 合并：12 种走法 + 13 种被动词条特效（计划 6.13「走法」「被动词条」两行与质量门；COMPAT：纯表现层 + Dev 验收，不动存档、TypeID、配置键、本地化键、资源包；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 fxb1 工作树做，主会话合并）：登记表 planned 里 25 条（冲锋、高跳、施法瞬移、绕圈、拴桩、炮台、盲听、骑乘、群飞、弹跳、钻地、穿墙；分裂、自爆、亡语留场、半血变身、入夜变身、缩壳、蛋、治疗、召唤、骨裂、泥浆、啃甲、偷东西）做成库特效挪进 fx（review）：一次性入口 `BestiaryFxGaitShots.cs` / `BestiaryFxAffixShots.cs`，跟着怪走的 9 个持续对象（ChargeTrail、TetherLine、TurretCone、SwarmMotes、PhaseVeil、FuseSwell、ShellGlow、EggPulse、ThiefBundle），共用底座 `BestiaryFxShared`（色板、绑定表、12 层共享发射器、35 米外不画、读数，`ResetStaticCaches` 由 `BestiaryRuntimeModule.OnDestroy` 一行调）；杂兵档每条 ≤ 60 粒子，只有自爆一盏 0.35 秒的灯。玩法层每处一行，原来借用的 HitPuff / Puff / Emerge / Whistle / FrenzyFlare / Splash 换掉；`BestiaryBody.cs` 动了 3 行（弹跳落地、钻地冒头、犁土，唯一调用点在身体姿态里）。全自动阶段 `fxb1_fx`（零号区）32 步 `BEST_AUTO_FXB1_*`，28 步逐条演并截起 / 峰 / 收、核粒子与灯不超登记表，3 步真实玩法（高跳、召唤、亡语留场）核计数 +1；清单 `M_BESTIARY_60`。包内守卫与夹具改动均反向验证。合并：4 处文本冲突（名单 / 分派、编排守卫、DLL 标识、清单行数）全按两边并集，清单行下限改 97。未实机：样子与读数要跑全自动看 `M_BESTIARY_60`；拴桩没画绳长圈（会和预警圈抢画面），亡语留场只分火 / 毒 / 电三版。
- 2026-12-01 百兽志 FX-B2 合并：巢穴主、世界事件、Boss 登场、小动物与钓鱼、常驻特效与水墨横幅（计划 6.13 各行与「事件只说见闻」；COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；子代理在 fxb2 工作树做，主会话合并）：登记表 planned 里 23 条挪进 fx，另立 `lair_presence`、`boss_storm_aura`、`blueprint_drop`、`surge_after_cloud`、`ink_banner`，岚染眼光并进 `storm_taint_body`（同一对象，合计仍 12 颗）。一次性特效 `BestiaryFxLairShots`（9 只巢穴主参数化三拍）、`BestiaryFxEventShots`（7 条世界事件 + 蓝图落地）、`BestiaryFxBossShots`（三只地图版 Boss 登场）、`BestiaryFxCritterShots`；常驻 `BestiaryFxLairPresence`（拴绳边界淡墨弧，主角第一次走进 22 米演登场、生命过半演阶段转换）、`BestiaryFxStormAura`（巢穴主岚化与地图版 Boss 岚潮光环共用，24 颗、无灯、35 米外不画）、`BestiaryFxCritterGleam`、`BestiaryFxSurgeCloud`（岚潮后屏幕右上一团暖灰云光，屏幕层、无灯）、`BestiaryFxInkBanner`（事件那一句见闻从官方右侧提示条改成画面上方居中的水墨横幅，排队至多 3 句，挡住时计时停）；两块屏幕层登记 `PersistentHudVisibilityGuard`。玩法侧每处一行（巢穴 4、事件 8、岚潮 2、Boss 2、小动物 3、钓鱼 2、`BestiaryDrops.cs` 1）。`StormSurgeGuard` 改钉岚染三项上限与眼光 `Cap`、岚潮横幅走水墨横幅；包内反向 10 处。全自动阶段 `fxb2_fx`（农场镇）24 步 `BEST_AUTO_FXB2_*`，清单 `M_BESTIARY_70`；`GameplayCoverage.json` 里 `M_BESTIARY_38` / `40` / `85` 的「右侧一句」改为水墨横幅。合并：8 处冲突，登记表按条目合（3 条两边各改一处的取包、28 条追加、planned 清空），人工清单 60 / 70 两行拆成两个对象，其余并集，清单行下限改 98。未实机：淡墨弧在雪地 / 泥地 / 室内的可读性、眼光高度、云光与赤月夜暗角叠加、横幅与兽潮进度条的位置，看 `M_BESTIARY_70`。
- 2026-12-01 特效复审轮收尾：打击感 16 个场合全部接上、登记表清空 planned（计划 6.13 / 6.14；COMPAT；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机；主会话做）：「怪的普通招式打中玩家」「巢穴主和 Boss 的重招打中玩家」接在 `BestiaryEcology.HitOne` 后一行 `PlayerHitFeel`（出手的是巢穴主走重档：震屏、推开、脚下留痕；别的按这一下占主角生命上限的比例分轻 / 中，纯判据 `BestiaryHitFeel.PlayerHitTier`，一成为界）；「打断与破防」接缩壳被侧面 / 背后打断（`ShellMultiplier`）与没孵出来的蛋被打碎（`MechanicDown`），货箱挡身、电磁盾、标本罐、蜂箱、长虫节段在玩法里没有「打碎」这一下，不接；「分裂、自爆、亡语」接分裂与亡语留场当场、自爆在落招结算真正炸开那一下（`ResolveCast` 认 `ExplodeStrike`）。`BestiaryAbilityGuard` 钉着 `HitOne` 里 `if (damage > 0f) Hurt(...)` 那一行，原样保留、另起一行调。登记表 hitFeel 16 条全部 review 并写 `wired` 调用点，FX-A 换图的 14 条 fx 补「看 `M_BESTIARY_80`」的 todo，预警 / 区域 / 护盾三条的「形」改写成手绘符环与长电弧。`BestiaryFxManifestGuard` 第 7 条加：hitFeel 状态只许 planned / review / passed，review / passed 的场合源码里真有 `BestiaryHitScene.<场合>` 调用（页签点亮这类认 `PlayUi`），枚举与登记表同序；反向 3 处（删调用、写错状态、调换枚举顺序）转红、按字节还原。地图版 Boss 用官方攻击，不经百兽志招式，所以「Boss 的重招打中玩家」目前只有巢穴主会触发。行数预算（`LargeFileBudgetGuard`，新文件 1200 行）：FX-A 的特效像素探针让 `F3GameplayValidationAutotestJudges.cs` 到 1232 行，原样拆到同一 partial 的 `F3GameplayValidationAutotestFxProbeJudges.cs`（类改 `static partial`；夹具 `F3AutotestJudges` 的 run.py / csproj、编排守卫、字形守卫的豁免清单同步）；四个包合并后 `F3GameplayValidationAutotestBestiary.cs` 到 1216 行，把挑目标的三个只读小工具原样拆到 `F3GameplayValidationAutotestBestiaryTargets.cs`（编译清单与编排守卫同步），两份都回到 1200 以内。验证：守卫全量除 16 条干净签出基线红外全 PASS；回归全量 171 PASS + 5 条基线红（`AuditCombatSeptember` 要设 `GAME_PATH`）；Dev 10,642,944 / 正式 9,013,760 字节，0 错误 0 警告，Dev 专用标识 92 个、正式里一个都没有。
- 2026-12-01 百兽志身体与小动物换成画师图生模型（owner：「tripo 的要不要重新生成……看看哪个符合就选哪个」「全部都做」「19 件都做」，积分压在 3000 内；COMPAT：只换 local-only 的 `.brcm` 与离线脚本的表，不动运行时代码、TypeID、存档、配置键；L2；未提交、未部署、未实机）：旧模型按文字描述生成，和画师立绘对不上。Tripo 网页版拿立绘图生 70 件（H3.5、2K、去光、PBR 关、30000 面；01–52 开超清每件 45，53–70 关超清每件 30；积分 14564 → 11684，共 2880），立绘带道具的六只小动物（壁虎的管子、冠冕蚯蚓的土堆、麻雀的铁轨、雀鸟的麦秆、蜥蜴的石头、老鼠的纸箱）先经生图网关去掉道具再图生。原件、任务 uuid、选用表与对照图在 `ArtSource/Bestiary/tripo/glb_img/`（local-only，README 写明哪件在用）；18、20 两件带道具弃用，养蜂鸭蜂群仍用旧版。`tools/bestiary_body_mesh.py` 的 `BODIES` 与 `bestiary_critter_mesh.py` 的 `CRITTERS` 换成新文件，赤月夜九种团各用自己的一件（不再三个团形共用），`bestiary_body_pack.py` 删掉按群系上色那一步；转角按俯视与正前方预览逐只核过（泥鳗 −80；野兔、蛙、雪兔、蜥蜴、蜗牛、壁虎转正；海鸥、实验鼠、白鼬、雀鸟转负）。重切重打 42 只共 52 个部件、约 26 MB（`BODY_PASS` / `BODY_PACK_PASS`），换下来的旧文件备份在会话草稿区。`run_guards --filter Bestiary` 18/18 PASS，`BestiaryLairGuard` 本机 23 只身体文件已核；repowiki「鸭科夫百兽志」两处同步。装备 27 件（23–49）原件已就绪，`bestiary_gear` 包还没打，54 个装备配方仍按 `IsGearModelReady` 不出。实机待 owner：巢穴主、赤月夜团、群飞与小动物的观感与朝向（跑起来头朝前）。
- 2026-12-01 百兽志装备模型包 `bestiary_gear` 首版（owner：「接着做装备包」「你可以直接用超」；计划 13.4「资源不对就硬失败」；COMPAT：不加 TypeID、存档字段、ModConfig 键，新增一个只含模型的 AssetBundle；L2 + 隔离 Dev / 正式真编译；未提交、未部署、未实机）：Tripo 图生又做 3 件只留上身的连体服（71–73 替 26 / 32 / 34，原件连着裤腿），累计 73 件、积分 14564 → 11549。新 `tools/bestiary_gear_import.py`（Blender 后台）：Tripo 原件已立正、只带立绘偏航，按正前方与俯视预览定方位角 / 前倾；头盔宽度对照 resources.assets 实测的官方头盔（鸭舌帽 0.60、草帽 0.80、舞狮头 0.79），甲按官方护甲尺寸定盒；枪按立绘的枪口 / 握把摆、原点在握把、枪口朝 +Z，信号枪的烟与电弧手枪的电火花剪掉；草叉按主成分摆成竖杆；减面后再量头盔包围盒。实测 Unity 导入 FBX 时 X 取反（Unity = Blender 的 −x、z、−y，望星镜网格 UnityPy 回读核过），给 Unity 的包围盒、头盔 `meshCenter`、蛙人面罩偏移都按此换算。作者工程新 `Assets/Editor/BestiaryGearBundleBuilder.cs`（未提交）：Standard 材质写 `_MainTex`、头盔过 `HelmetFitUtility`、枪补 `Sockets/Muzzle` 与 `Tec`、打完回读 27 个预制体，BUILD PASS 10,523,064 字节（sha256 `d24d09fe…`），拷进工作树 `Assets/Equipment/` 与暂存目录（README / SHA256SUMS 443 条已更新，并补记工作树 `Assets/Bestiary/Bodies` 合并时也要拷）。接线：`ModelBaseName` = `Bestiary<本体键>_<Helmet|Armor|Melee|Gun>`（岚染共用）；`ConfigureGear` 头甲 `TryBindLoadedEquipmentModel`、枪新 `TryBindLoadedGunModel`（克隆源官方枪自带有效图形，`InjectItemGraphic` 加 `forceReplace` 参数跳过有效性检查）、草叉 `TryBindLoadedMeleeModel`；百兽志注册计划 `EquipmentBundles = { GearBundleName }`；F3 `BEST_AUTO_P3_GEAR_MODELS` 改读 `ready=27/27,bound=54/54`（新 `IsGearModelBound`）。登记：`resource_release_manifest.json`、`item_bundle_inventory.json`（UnityPy 回读 27 个 `_Model`、0 个 Item）、`helmet_fit_profiles.json` 9 条（位置是首版估值）、`docs/contracts.md`。守卫：`BestiaryItemsGuard` 新第 4b 节（键与导入脚本、基础名、绑定、注册计划、三份清单、头盔校准），反向 11 处全红并按字节还原；`DynamicItemInitialization` 夹具替身补 `GearBundleName`、来源审计加纯模型包分支（不放宽：要求包里没有根 Item、每条计划有克隆兜底），反向 2 处全红。验证：全量守卫 808 PASS + 16 条工作树基线红（全是缺 local-only 资源）；隔离 Dev / 正式真编译 0 错误；全量回归 171 PASS + 5 条基线红（EclipseBloomParticles、FieldAdventureVisuals、SkyIslandCombatRuntime、TidegateCargo、TidegateWater，与合并后基线相同），BestiaryItems、DynamicItemInitialization、EquipmentConfiguratorRegistry PASS。repowiki「鸭科夫百兽志」改物品段、加「装备模型包」与打包链路、改实机清单；`ArtSource/Bestiary/tripo/glb_img/README.md` 记 71–73 与花费。实机待 owner：F3 `BEST_AUTO_P3_GEAR_MODELS` 读数；9 顶头盔逐顶试戴（位置是估的）；9 件甲不穿模不悬空；8 把枪握把在手、火光出枪口；草叉握杆不反握；地上掉落大小。
- 2026-12-01 百兽志测试台（owner：「左边专门弄个不挡视野的半透明控制 UI……按照生态分类，点进去就专门是这个怪的一些测试按钮……记得实时记录日志，能自动化判别的就自动化除非需要人眼看的就由人工判定」；SAFE：整份 `#if BOSSRUSH_DEV`，正式构建里不存在；L2 + 隔离 Dev / 正式真编译；未实机）：新增 `DebugAndTools/BestiaryTestBench.cs`（贴左缘的半透明面板，不暂停游戏，鼠标在面板上时才经官方 `InputManager.DisableInput` 挡输入；判定队列、人工判按钮、日志）与 `BestiaryTestBenchCases.cs`（首页 → 通用 / 小动物 / 九个群系 / 全图共用 → 家族页：刷一只、拉到跟前、看模样、放招式、看招式、走法、每条词条、看走法、拟态、打倒）。`BestiaryEcologyAbilities` 与 `BestiaryRaid` 加 Dev 入口 `DevCastAbility`（不看仇恨、距离、冷却，冲着主角放一次；复用 TryCast / AbilityHurt / EnsureAura / ApplyOnHit / Spill / Emerge），走法与词条复用全自动的 `DevTriggerMechanic`。自动项按计数判（`DevCountFamily`、`DevAbilityUses`、`DevMechanicUses`、光环、正面减伤、天气读回），要看的停下等 owner 按通过 / 不通过；改过的无敌、赤月夜、岚潮阶段、天气关面板时还原；日志实时写 `BossRushTestReports/bestiary-bench-<时间>/bench.log`，`results.tsv` 每次结论重写，关面板写 `summary.md`。不在本图的家族只列信息（跨群系刷怪要改出击的家族表，不做）。F3 测试工具加第五个按钮开 / 关测试台（全自动在跑时不开），给装备 / 给物资改 internal 供测试台复用。守卫：`BestiaryTestGuideGuard` 6b 改五个按钮、新增 6c（反向 10 处全红并按字节还原）；`PersistentHudVisibilityGuard` 常驻清单登记；`DebugAndTools/AGENTS.md` 百兽志例外补测试台一句，repowiki 鸭科夫百兽志补测试台一节。验证：changed-only 守卫 147 PASS + 5 条工作树 local-only 资源基线红；隔离 Dev / 正式真编译 0 错误 0 警告；回归 BestiaryRules、F3ValidationExecution、F3AutotestJudges、BestiaryItems PASS。实机待 owner：Dev 构建测试档进正常出击，F3「NPC/剧情」页点「打开百兽志测试台」，左侧出现半透明面板、游戏不暂停、鼠标移上去时开不了枪；进本图群系、任选一家点「本页全部依次测」，每项出 √ / ×（× 下一行有原因）、［看］项停下等判；关面板后 `bestiary-bench-<时间>/` 里有 bench.log、results.tsv、summary.md，天气与无敌回到原样。
- 2026-12-01 百兽志测试台：去这张图、传送到巢穴、包抄凑队（owner：「只在特定的群系里的你也可以再加一个按钮就是去特定地图的特定位置，这样我就不用跑图了。包抄你也可以模拟一下呀，可以刷多几个同伴」；SAFE：测试台整份 `#if BOSSRUSH_DEV`，潮闸镇新加的入口也在 `#if BOSSRUSH_DEV` 里，正式构建无变化；L2 + 隔离 Dev / 正式真编译；未实机）：不在本图的群系页、家族页给「去这张图」——回基地后官方图走 `SceneLoader.LoadScene`（同全自动 `enter_raid`），潮闸镇走新 Dev 入口 `TidegateRuntimeModule.DevBoard`（竹筏交互后同一个 `TidegateSession.Enter` 与光照委托，光照不降级），天空岛 / 末班编组站（先进仓库区）走各自 `Session.Enter`；百兽志这一趟在目标群系建起来才算到，页面栈随即重建（`BenchPage.Reload`，测试台加 `RequestRefresh`，返回上一页也重建）。巢穴主家族加「传送到巢穴附近」：落在本趟第一个巢穴触发带里走得到的地面，判 `Lairs.Spawned` 涨。包抄改成凑队测：凑齐 3 只（刷不出就 2 只），1 只摆在主角跟前、其余在后排，对后排逐只 `DevTriggerMechanic(Flank)`，另有人工「看包抄」。行数预算：`BestiaryTestBenchCases.cs` 到 1383 行（`LargeFileBudgetGuard` 新文件 1200），去别的图 / 巢穴 / 包抄原样拆到同一 partial 的 `BestiaryTestBenchTravel.cs`（编译清单登记），分别 1051 / 355 行。`BestiaryTestGuideGuard` 6c 加：去这张图的六个入口、包抄对后排触发、`DevBoard` 在 Dev 区并带光照委托、新文件整份 Dev 且不许直接造角色；反向 17 处全红并按字节还原。规则（`DebugAndTools/AGENTS.md`）、repowiki 百兽志与潮闸镇两篇同步。验证：全量守卫 808 PASS + 16 条工作树基线红（缺 local-only 资源）；隔离 Dev / 正式真编译 0 错误 0 警告；回归 BestiaryRules、F3ValidationExecution、F3AutotestJudges、BestiaryItems PASS。实机待 owner（测试档）：基地开测试台，进一个别的群系点「去……」，到图后页面换成能测的按钮；潮闸镇登筏后光照正常（不黑、不是借来的雨天）；天空岛主线没解锁时结论写拒绝原因；末班编组站先进仓库区再进；巢穴主家族点「传送到巢穴附近」，主角落在巢附近、巢穴主刷出；有包抄的家族点「包抄」通过，「看包抄」里后排两只往两侧绕。
- 2026-12-01 百兽志测试台：成套测与全部连测（owner：「有需要人工的地方你就自动跳转场景并自动弄出效果，我只需看和打完成/不完成就行了是吗？然后也有全部可以提供我单独测试的按钮对吧？」——「两样都加」；SAFE：新增三份整份 `#if BOSSRUSH_DEV`，全自动与 `BestiaryNews` 的改动只在 Dev 区或 `_benchSegment` 为空时不生效，正式构建无变化；L2 + 隔离 Dev / 正式真编译；未实机）：首页加「成套测」八组 80 个按钮（物品、11 种消耗品与巢穴信物、旗帜、10 把群系武器与打击感、9 套两件套、9 种习性、图钉、基础、竞技场、赤月夜 / 斥候 / 农场事件、小动物 / 冠菌蚓 / 钓鱼、岚潮 / 风痕 / 天空岛群飞 / 潮闸镇守备 / 三只地图 Boss、拟态 / 封箱胶带 / 骑乘 / 偷东西 / 吸附 / 各图拟态、页签统计、三张 Mod 图、两组特效，另有全部成套项一轮），每个经新入口 `F3GameplayValidationRunner.TryStartBestiaryBench` 借百兽志全自动只跑选中的步骤（`F3GameplayValidationAutotestBestiaryBench.cs`：`BenchSelect` 展开段 / 步骤并补进图步骤，第一步不进图的段按 `BenchStageEntry` 借；`RunAutotestStage` 逐步问 `AutotestStepSelected`，会话逐段问 `AutotestStageSelected`；shot / burst 经 `AutotestShotOrEyes` 截图时藏测试台、截完停下等人判，结论记 eyes 断言，等人的时间不算步骤预算、会话预算逐帧顺延；还原段另有 `BenchRestoreTail` 兜底收回岚潮阶段、风暴与地图 Boss 的内存覆盖（统计与岚潮存档由全自动按开跑前的快照整份换回，`RestoreBestiaryAutotestSave`）；测试台写入门（`BestiaryTestSave`，全自动在跑时一律拒写）经 `BenchSessionOwnedBy` 只放行这张测试台自己借的那一轮，回基地走与「去这张图」同一个 `ReturnToBase`（先送回失物）；`Actions.cs` 改动不增行仍 1199 行）。左下「等你看」提示单独成文件 `BestiaryTestBenchEyes.cs`（Toast 层，盖在图鉴 / 日报之上，面板随之上让），测试台加「停止」、跳过只跳一项、展开项（`BenchCase.Expand`）与成套项取消（`BenchCase.Cancel`）。日报头条与 NPC 见闻按钮只改内存：`BestiaryNews` 加 Dev 区 `DevFlippedToday` / `DevForceLine` / `DevLines`（关测试台还原）。全部连测：开无敌，逐张图「去这张图」后每家逐项测、清场，第一张到了的图另测全图共用、小动物、拟态与世界事件、四种天气，最后全部成套项与日报见闻。守卫：`BestiaryTestGuideGuard` 新增 6d（连同下面三条守卫的新检查，反向 22 处破坏全部转红并按字节还原）；`BestiaryAutotestTableGuard` 钉 `TryStartBestiaryBench` 只许成套项调（含内置反向）；`F3AutotestOrchestratorGuard` 登记新运行器文件；`PersistentHudVisibilityGuard` 模态清单登记提示；常量映射写成 switch 免得被 `StaticCacheLifecycleGuard` 当缓存。规则（`DebugAndTools/AGENTS.md`）、repowiki 百兽志同步。验证：全量守卫 808 PASS + 16 条工作树基线红（缺 local-only 资源，与上一提交同一批）；隔离 Dev / 正式真编译 0 错误；回归 BestiaryRules、F3ValidationExecution、F3AutotestJudges、BestiaryItems、ContentThirdReviewFixes PASS。实机待 owner（Dev 构建、专用测试档、在基地）：F3「NPC/剧情」→ 打开百兽志测试台 → 首页「成套测」→「物品、消耗品与旗帜」→「成套 · 绝缘贴」：自己进零号区、用掉绝缘贴，左下出现「看：…」提示时测试台面板不挡截图，按「通过」后回基地，按钮显示 √ 与「通过 N 步…」，`bestiary-bench-<时间>/results.tsv` 有 `auto.BEST_AUTO_PC1_INSULATE`；不合格：提示不出现、等提示时报步骤超时、回基地后百兽志统计 / 背包里的绝缘贴没还原。再试一次中途按「停止」：回基地还原、按钮 × 写「停止了」。「看日报头条」：基地里日报打开、头条是岚潮稿；「看 NPC 的岚潮见闻」后找叮当说话，问候带那句；关测试台后两者恢复原样。「全部连测」：开始后自己去第一张图并逐项测，要看的停下等判。
- 2026-12-01 百兽志全自动 03「跑远了收回」干等 90 秒（owner 实机截图：「为什么全自动验收卡在这里？」→「改吧」；SAFE：改动只在 Dev 构建里——`BestiaryRaid` 新增的两个只读访问器在 `#if BOSSRUSH_DEV` 区，全自动整份 Dev，正式构建无变化；L2 + 隔离 Dev / 正式真编译；未实机）。根因：`far` 的落点只从开局位置与 220 m 内已加载的官方角色里挑，零号区刚进图时官方角色很少，落到拾荒者旁边、离巢穴主锈泥团不够 80 m；只在开头传一次，之后新刷的都在 35–60 m 环上往主角走、6/6 占满，没有谁离得够远；落点不够远只记一条非致命失败，照样干等 90 秒才判超时。修法：落点候选加上本趟玩家所在子场景的刷点（`BestiaryRaid.DevFarthestLanding`，先只取和主角 A* 连通的，都不连通才不看连通；`DevClearance` 按活着的百兽志怪算最近距离）；`far:<米>` 落点不够远或传送失败改判致命、当场结束这一步（P1 账本收回、P11 失物收回、PC2 岚染远近同样受益）；`guide_verdict` 加辅助 `far`（不带选择器，每 10 秒：离得不够本群系收回距离 + 10 m、且换得到更远的落点就再甩开一次），`BEST_AUTO_GZ_RECALL` 改成 `guide_verdict:90:far`。`F3GameplayValidationAutotestBestiary.cs` 1188 行（预算 1200）。守卫：`BestiaryAutotestTableGuard` 允许 far 不带选择器，并要求等引导 03 的步骤带 far 辅助；新增两条内置反向（去掉 far 辅助、去掉 far 的分派）转红，69 条反向全部转红。repowiki 百兽志辅助动作补 `far`。验证：全量守卫 825/825；隔离 Dev / 正式真编译 0 错误 0 警告；回归 F3AutotestJudges、F3ValidationExecution、BestiaryRules、BestiaryItems PASS。实机待 owner（Dev 构建、专用测试档）：F3 百兽志区「百兽志全自动验收」跑到「03 跑远了收回」时，主角被传到离家族怪很远的地方，十几秒内右上角读数「收回」加一、这一步 PASS 并接着跑 04；不合格：这一步仍停满 90 秒、或报 `no_spot_far_enough`（报告 `far:` 那行的 clearance_m 会写落点离最近一只多远）。
- 2026-12-01 F3 百兽志区加测试工具（owner：「F3 里的测试的地方要记得一键给我这些装备 / 一键刷这些敌怪啥的方便测试」；SAFE：整份 `#if BOSSRUSH_DEV`，正式构建里不存在；L2 + 隔离 Dev / 正式真编译；未实机）：`DebugAndTools/BestiaryDebugControls.cs` 两个验收按钮下面加 `BuildTestKit` 四个按钮——给装备（54 件各一）、给物资（材料 ×20、消耗品 ×5、蓝图 ×1、小动物物品 ×5）、刷下一种家族、本图家族各刷一只。发东西经动态注册表 + 官方 `ItemUtilities.SendToPlayer`（会进存档，只用测试档）；刷怪只走 `BestiaryRaid.DevSpawnFamily`（照挡上限，挡住就停并报原因）。`BestiaryTestGuideGuard` 第 6 节加挂点检查、新 6b（四个按钮、注册与发放入口、整段号段、刷怪不绕开 DevSpawnFamily、不碰验收入口），反向 6 处全红并按字节还原；`DebugAndTools/AGENTS.md` 百兽志例外补测试工具一句与「别的系统也配一键工具」。验证：changed-only 守卫 517 PASS + 10 条工作树基线红；隔离 Dev / 正式真编译 0 错误；回归 F3ValidationExecution、F3AutotestJudges、BestiaryItems、BestiaryRules、DynamicItemInitialization PASS。实机待 owner：Dev 构建测试档里点「给装备」，背包 / 仓库多出 54 件且图标、模型对；进出击图点「本图家族各刷一只」，通知里每种都「刷出」或写明挡住原因。

## 2026-11-29 复审追加修复（CR-2026-11-29-001～014；COMPAT；L3 待验）

- 本轮关闭余下的登记写入、欠奖轮转、祝融冷首发／墙面／换弹／声音及运行时清理边界。蓝图登记保留原件直到提交成功，沿用 `BossRushSaveCoordinatorEngine` 与小明任务资产采集；抽出潮闸镇的同槽缓存回滚实现供两处复用。原版其它蓝图仍走官方流程。
- 日报保留手签权益，逐次尝试有上限，失败不阻塞后续队列；尸体箱、潮闸镇、出征令和好感修正见 [复审台账](CODE_REVIEW_FINDINGS.md)。本批代码保留存档 schema、TypeID 和玩法数值。
- 最新工作区正式／Dev 隔离真编译与标识检查通过。全量 804 条守卫含更新后复跑，13 项定向回归通过。全量回归合计 171 / 174，另三项受 Unity 许可证或本地回环权限阻塞。Wiki 构建和 80 项导航通过。此批构建在隔离环境执行。
- 游戏内验收使用 `GameplayCoverage.json` 的 `M_EQ_ZHURONG_01/03/05/06`、`M_DAILY_03` 和扫箱用例。工作台登记后读档应只保留配方；首发应立即有火流，换弹后第一发股数正确，侧墙溅火随实际撞点。次序、故障和资源释放由本批隔离验证覆盖，声音、帧时与 GC 需实机采样。

## 2026-11-29 v2.7.1 上线后全量复审 14 项全修 + 同日复核意见闭环（CR-2026-11-29-001～014；COMPAT，不改存档 schema / TypeID / 配置键；L1/L2；首版部分做法已被上一节追加修复替换；L3 待 owner；未提交）

- 状态：本节记的是约 20:10 的首版。002 蓝图登记、003 冷首发、005 远端火效与收墙、007 小明货架同步、009 补寄轮转、012 缺失属性补挂的做法已被上一节「复审追加修复」换掉，以那一节与现码为准；下面的 L3 清单已按现码改过，仍然有效。
- 依据：owner 贴来外部审查「当前版本不建议发版」（`0f9447fea` → `6e171748` 加未提交，14 项、3 项发版阻塞），核实后 13 项成立、012 当时判不成立；owner「全部修掉」。修复期间 `CODE_REVIEW_FINDINGS.md` 多出另一位复核者写的「同日复核最新修订」，逐条对照现码都成立，一并修完（012 改判成立）。逐项改法见审查台账同日一节第三列。
- 尸体箱（001）：按源 `CharacterItem` 精确配对，过期先清，竞技场模块切场景 / 销毁清空；配对代码拆到 `Interactables/BossRushCorpseLootboxPairing.cs`，登记编译清单。
- 祝融（002–007）：蓝图登记与小明任务共用交付事务（`BeginFormulaUnlock` / `EndFormulaUnlock` + 终结器回滚）；贴图分帧、从不当帧补完；丧尸散射经 `projectileSpreadOwner` 同步重算；远端火效用瞄准历史；`VoicesShots` 先起火吼再静音；小明商店开店前同步、忙碌先藏。
- 潮闸镇（008）：`CarriesEach` 一次遍历、提前退出。日报（009）：亲手签到不受 7 份上限，每次开报纸最多试寄 12 件。好感（010、011、013）：衰减静默浮字、戒指不计周额度与 `gift_week_full`、F3 合成聊天日改为前 6 天。出征令（012）：缺失元素系数掩码。Wiki（014）：速查改每股 10 点、小明任务。
- 裁减：`BossRushParticleShape.Flame` 与遗种巢镜像同值项、好感列表 `BuildRowStatus` 死分支。
- 守卫（均反向验证）：`BossCorpseLootboxPairingGuard`、`LootboxTrackingRegistryGuard`（类声明可带 partial）、`ZhurongWiringGuard` 002 / 004 / 006 / 007 段、`ZhurongFlameStreamGuard`（瞄准历史）、`ArenaTrialsGuard`（缺失掩码）。夹具：`TidegateStoryTransactions` 新增嵌套树用例，`TidegateWater` / `ArenaHostRemainder` 替身补齐，`ZombieModeHostOwners` 抽取 owner 字段，`ContentThirdReviewFixes` 的 MailboxCap / LimitedRedelivery 重写。
- 文档：中英 Wiki 日报与好感各四份、`infobox.mts` 速查；repowiki 日报知识页、好感框架核心、阿稳、祝融、标准 BossRush 模式；`GameplayCoverage.json` 的 `M_DAILY_03`、`M_EQ_ZHURONG_01/03/05/06`。
- 首版验证（针对首版代码）：全量守卫 804 / 0，文档收尾后 changed-only 481 / 0；执行回归 F3ValidationExecution、F3AutotestJudges、BirthdayCakeGift、DeathBroadcastIsolation、DeathWraithPersistence、JeffQuestFlow、丧尸 10 项、潮闸镇 12 项、DragonBreathZombieRuntime、ArenaHostRemainder、HostMapArenaOwners、LegacyArenaEntry、WavesArenaPresetWeight、AwenLootSweepRuntime、ContentThirdReviewFixes、DailyReportHostUI、NpcAuditFixes 全过；Windows Dev 与正式真编译退出 0，最后一次为正式，`Build/BossRush.dll` SHA-256 `fa72d6f24b2e6e03c1c641c6a0a844d2df18a7c3e2d844dda603c24e6f3961c8`，部署目标按字节一致，`BOSSRUSH_DEV_BUILD` 未设；Wiki `vitepress build` 通过。蓝图事务没有可执行回归，止于 L1/L2。未启动游戏、未访问存档，帧时间与 GC 未采样。
- 台账：两本台账将超上限，先逐字归档——审查台账 10-29、10-23 三节、10-22 共五节 → `archive/CODE_REVIEW_FINDINGS_2026-10.md`；修复流水 11-19 四节 → `archive/FIX_TRACKER_2026-11.md`，与 HEAD 原文逐行比对无差异。
- L3 人工清单（专用测试档；步骤 → 不合格条件）：
  1. BossRush 竞技场让本波 Boss 倒在原版箱、别的尸体箱或开局难度奖励箱 1–2 米内，用阿稳扫箱，再用垃圾桶「清空所有箱子」→ 旁边的箱子被扫或被清空，或这只 Boss 自己的尸体箱没被认到。
  2. 交「龙鳞里的火」后到工作台录入蓝图，成功后立刻存档退出再读档 → 配方在而蓝图又回到背包，或蓝图没了配方却不在。写盘失败、回读失败与归还原件由 `TidegateStoryTransactions` 的蓝图用例覆盖（L2），普通游玩触发不到。
  3. 重启游戏，第一次拿起祝融立刻开火；另一次拿到手 2 秒后再开火，两次同站位对比帧时间（正式构建拿不到分项计数器）→ 冷首发明显卡一下、第一发没有火流，或轻量出膛火流换成完整火流时跳一下；Dev 日志出现「火焰粒子层创建失败」。
  4. 丧尸局领散射卡后，小能量弹与大型能量弹来回换、全程不切枪，每次换完立刻开第一枪数股数（股数以 `M_EQ_ZHURONG_06` 为准）→ 出现 7 股或 3 股。
  5. 平地与贴墙各横扫喷 3 秒，再斜对墙边喷（一侧被挡、一侧空着）→ 落地余火或撞墙溅火落在火还没飞到的地方、早于火头出现，或被挡那侧没收短、空着那侧也被截断。
  6. 拿起祝融的第一发 → 没有火吼，或火吼与官方逐发枪声叠在一起。
  7. 交任务后不离开基地直接打开小明的商店；在工作台录入后再开一次 → 第一次货架上没有 20,000 的蓝图，或录入后蓝图还在。
  8. 离开超过 12 个游戏日（局内连续代签）后回基地，连开两次报纸；另找一天亲手签到 → 第一次寄出超过 12 件、第二次没接着寄、有件数丢失或重复，或亲手签到那天没有小礼。
  9. NPC 在场时跨过衰减日 → 弹出扣分浮字，或商店 / 配偶跟随不刷新。
  10. 这周已送满两件礼后对 Lv.10 的 NPC 送钻戒求婚；周额度用完时再送普通礼 → 戒指送不出、周计数显示 3/2，或拒绝台词说「明天再来」而明天并不换周。
  11. Dev 构建在游戏第 6、19、20 天各跑一次 F3 `AFFINITY_DECAY_GENTLE` → 任何一天转红。
  12. 出征令困难 / 噩梦局里换上、脱下带元素抗性的护甲 → 七个元素系数里有一项不再被战规乘到（「破绽」下受伤没有变大）。

## 2026-11-29 祝融喷火器复核：配件全部生效、每股伤害 8 → 10 且整段射程不减半；「瞄准时开不了枪」本 Mod 代码里查无原因（COMPAT，改数值；L2 + 正式真编译部署；L3 待 owner）

- 依据：owner「全面审核一下要求达到了没有，那些配件装上去是否有用？伤害是否平衡？并且核查为什么我现在右键瞄准时开不了枪（所有枪都是）」。
- 瞄准开不了枪：按游戏 11-08 当前版本的 IL 逐个核了官方开火链（`CharacterInputControl` 输入 → `InputManager.SetTrigger` → `CharacterMainControl.Trigger` / `CanUseHand` → `ItemAgentHolder.SetTrigger` → `ItemAgent_Gun.UpdateStates` / `TransToFire` / `ShootOneBullet`），没有任何读瞄准状态的开火门槛；本 Mod 编译清单里全部 Harmony 补丁、`DisableInput` 租约、读右键的五个武器能力管理器（都只在手持自己的武器时动、只关瞄准不关扳机）、`Trigger(false)` 调用（全是 Boss / NPC）都排除了；另外 13 个已启用工坊 Mod 声明的补丁里没有碰开火或瞄准的。剩下没法静态排除的是三角鸭拓展包（TriangleDuckAttachmentExpansion 3.5.4，代码混淆、大量反射改枪的 `triggerMode` 等字段，自带开火模式与按键系统）。Player.log 两份都没有开火相关异常。未修改代码，排查步骤见本节 L3。
- 配件：四个槽只要求官方类别标签（Scope / Grip / Stock / Magazine），步枪专用配件也插得上；祝融的判定与画面都读枪的实时属性，配件全部生效。按官方 Wiki 抽查：扩容弹匣 +50%、快速弹匣换弹 −20%、快速枪托与快速弹匣加快瞄准、垂直握把附带射速 +5%、红点暴击伤害 +0.1（准星压头时每股都暴击）、4 倍镜射程 +5% 都有用；减后坐几乎没用（祝融后坐 6 / 8，AK-47 49.5 / 54），腰射散布握把把扇面收窄、画面跟着收。
- 伤害：原来每股 8、过半射程按官方默认减半，单个敌人只吃得到扇面里的一部分股，小能量弹腰射 3 米每秒约 72、5 米约 22，低于 AK-47 的 160（16 × 10）。改为 `ZhurongConfig.DamagePerStream = 10`、新增 `FarDamageFactor = 1` 写进官方 `DmgOverDistance`（面板显示）：小能量弹瞄准 3 / 5 米约 180 / 110，大型能量弹瞄准 3 / 5 / 7 米约 300 / 180 / 130，最贴脸全股命中 270 / 450；焚天龙铳 299（28 米）。能量弹自带穿甲 +3（离线读官方表：650 / 918 为 +3、1162 为 +4.5，伤害系数都是 1）。估算按目标宽 0.6 米、未计点燃与暴击，未实测。理由：好玩（喷火器贴脸要烧得过步枪）、改动小（两个常量）、可回退。
- 文档：中英游戏内百科与在线 Wiki 祝融页改掉过期的「火用的是游戏里现成的火」，补每股 10 伤害整段不减半与配件怎么挑；repowiki 祝融页补平衡与配件复核；`GameplayCoverage.json` 的 `M_EQ_ZHURONG_02` / `04` 补伤害与配件判据。这四份 Wiki 文件里其它会话的未提交改动原样保留。
- 守卫：`ZhurongWiringGuard` 改钉每股 10、`FarDamageFactor = 1`、枪属性写进 `DmgOverDistance`、中英 Wiki「**10 点**」/「**10 damage**」；反向验证 5 处人为破坏均转红、按 SHA 还原。
- 图标返修（owner「图标你换了吗？怎么感觉画风不是很像？」）：上一版以旧 Tripo 渲染图为主参照、保留原配色，细碎鳞片铆钉、暗褐锈色和发光燃料罐都带了过来，和现有图标的厚实圆润、深红配金铜、不发光不一致。改以九个现有图标拼的画风样张为第一参照、旧图只给构图，造型用文字写死（深红漆枪身、黄铜箍、铜色圆筒燃料罐、小号铜龙头，和焚天龙铳大金龙头的短火铳从轮廓上区分），四张候选选 A1，主轴转到 45°、主体占比与焚天龙铳一致；重打 `production_icons`（`9d7a244b…`，UnityPy 抽回比对不透明像素色差 1.5）并部署到游戏目录，三处 SHA-256 一致；在线 Wiki 物品图同步重转。上一版图与图标包备份在 `Build/icons-zhurong-flame-20261129/gateway_v1_*`。ZR-ICON-1：物品格、详情页与工作台配方里的图标是新图，和焚天龙铳、星阙法杖并排色调一致。
- **L3 待 owner**：ZR-BAL-1 详情面板伤害 10、超距离伤害系数 1，敌人站在射程后半段时伤害数字不减半；ZR-BAL-2 装扩容弹匣约 67 发、垂直握把射速约 9.45、快速枪托瞄准变快，读数与配件一致；ZR-BAL-3 瞄准 3～5 米对单个普通敌人，击杀速度不慢于 AK-47，贴脸腰射明显更快。ZR-ADS-1 进一局，手持任意官方枪按住右键再按左键：①有没有枪声、弹匣数有没有减少（区分「扳机没到枪」和「子弹出去了看不见」）；②在 Mod 管理里只关三角鸭拓展包重进再试，③只关 BossRush 再试；④游戏设置里看「开火」「瞄准」两个键位，恢复默认再试；⑤关掉鼠标驱动的宏或按键组合（如左右键同按的手势）再试。哪一步之后恢复，原因就在那一步；试完把 Player.log 留着。

## 2026-11-29 祝融喷火器火流改版两轮：火全部换成 Mod 自己的程序化火、火头对齐判定、去枪感，图标按现有画风重画（COMPAT，只改表现、手感与图标；L2 + 正式真编译部署；L3 待 owner）

- 依据：第一轮 owner「喷火器不应该是一连串的火吗？你现在射出来的有子弹又有不连续的火焰」→「按 1–6 改」「要最顶级的」；第二轮实机截图「火焰视觉看到了但是实际上没打到敌人」「不依赖游戏已有的火焰粒子特效，做的更像喷火器，我要最像的」；图标「和我们现有的风格一致，可以拿现有的去重新生成」「不要做的太像龙铳的图标」。
- 没打到的根因：第一轮画面按「出口速度 + 阻力」走、按指数衰减反推寿命，但 Unity 限速模块关掉两个倍数后的阻力不是指数衰减，火实际飞出射程四成多；火团 1.5～2.9 米、往上飘、带噪声，看着比判定远一截、宽一截。
- 改动：
  - 新增 `ZhurongFlameTextures.cs`（已登记编译清单）：程序化火团 512²、烟团 256²，各 4×4 共 16 帧首尾相接；域扭曲 fBm 梯度噪声 + 温度色表，预乘 RGBA、sRGB 存色，与离线 numpy 原型逐式一致；拿在手上后每帧 3 毫秒按行生成，开喷 / 命中 / 溅火时没好就当帧补完；`NewWeaponRuntime` 卸载路径改调 `ZhurongFlameTextures.ResetStaticCaches` 销毁。
  - `BossRushFxMaterials.cs`：新增 `BossRushFxBlend.Premultiplied`（One / OneMinusSrcAlpha，不开 `_ALPHAPREMULTIPLY_ON`），Alpha / Additive 行为不变；游戏 Unity 雾是关的，预乘粒子不会被雾染出方框。
  - `ZhurongFlameFx.cs` 重写：删掉借官方火的 `ZhurongOfficialFire`、两条带状火芯与翻滚火团层；喷流 = 火身（每秒 320 颗、扇面 0.66 倍、走 0.9 倍射程）+ 火芯（280 颗、0.18 倍、0.5 倍）+ 余烟，全部贴程序化序列帧、预乘；速度由限速模块（dampen = 1）压在 S(τ) = 0.06 + 0.94(1 − τ)² 上，火身寿命 = 判定飞行时间 ÷ 0.634，判定子弹到射程那一刻火身中心在 0.81 倍射程；收墙按比例截寿命、最短 0.6 米；火身 / 火芯不加噪声、不受重力、不自转，竖直方向压扁成扇；燎火、开喷火球、残烟、引火苗也换成程序化火 / 烟，火星与火花用 Mod 的 GlowDot。
  - 第一轮留下的：火星从火流后半段飘散（向前 ≤ 4.5 米 / 秒、拉伸 0.012）；`ZhurongRuntime` 绑定时把官方 `_recoilDistance` 置 0、开喷期间每 0.06 秒一次 0.02 的持续低震；`ZhurongPatches` 跳过出弹那一帧的后坐类镜头冲击，准星后坐不动。第一轮加的共享贴图 `FlameStream` 已退回（`BossRushParticleTextures.cs`、`PetNestAuraTextures.cs` 与 HEAD 一致）。
  - 图标：以旧图标为底、配一张非龙铳的现有图标样张，经生图网关高保真参照重画、保留枪的原配色；`Assets/Items/zhurong_flamethrower.png` sha256 `4db503e1…`（旧 `892bc716…`），重打 `Assets/ui/production_icons`（`895b9ea8…`，上一版留在 `Build/icons-zhurong-flame-20261129/previous_production_icons`）；蓝图仍用官方蓝图图。
- 不变：伤害、射程、扇面、股数、点燃、弹药、TypeID、存档、配置均未改。离线原型（同一套速度曲线、贴图与包络，俯视 55° 渲染）在 7 米腰射、14.5 米瞄准、来回扫射三种情况下火头都落在射程刻度上，图只在会话临时目录、未入库。
- 守卫：`tests/ZhurongFlameStreamGuard.py` 按第二轮重写（不借官方火、预乘材质、贴图预算与当帧补完、sRGB 与噪声哈希、限速曲线 / 曲线面积 / FrontTau、火身中心 ≤ 0.85 倍射程、扇面窄于判定、无噪声无重力不自转、收墙截寿命、自带发射率与循环序列帧、火星、去枪感）；`ZhurongWiringGuard.py` 只改画面与清理两处，其它会话的未提交改动原样保留。反向验证 7 处人为破坏均转红，按 SHA 还原。`run_guards --changed-only` 396 PASS、0 新红；`ManualEquipmentRecovery` 回归 PASS。
- 编译与部署：PowerShell 正式真编译成功（退出码 0，无 [DEV]），`Build/BossRush.dll` 与游戏 `Mods/BossRush/BossRush.dll` SHA-256 同为 `137a3123…de8ca8`；图标与图标包已部署、哈希一致。这份 DLL 同时带着其它会话未提交的改动。repowiki `祝融喷火器（Zhurong）.md` 与 `GameplayCoverage.json` 的 `EQ_ZHURONG` 已同步。
- **L3 待 owner**（装上祝融，空地、靠墙、敌人刚好在火头处各喷一次）：ZR-FX-1 火流从喷口到火头连成一道扁扇，串珠或断档不合格；ZR-FX-2 喷口白黄、往前越来越红、尾端发暗成黑烟，整片纯白、方框硬边或尾端没烟不合格；ZR-FX-3（关键）敌人站在火刚好够到处会掉血并冒燎火，看着烧到却不掉血不合格；ZR-FX-4 火团纹理在翻动、相邻不同步，静止圆斑或整串同闪不合格；ZR-FX-5 拉长的火团顺着喷射方向，横着或斜着拉不合格；ZR-FX-6 火星向上飘、慢，像曳光弹不合格；ZR-FX-7 贴墙喷在墙面截住、顺墙溅开，穿墙不合格；ZR-FX-8 枪身不逐发后坐、镜头只有轻微持续震动；ZR-FX-9 拿到手一两秒后开火无卡顿，大型能量弹更亮更金。
- 待 owner 定：会持续伤害的地面火池未做。

## 2026-10-21 丧尸模式专项审查与修复（COMPAT，L1/L2，未部署）

本轮修复五项新发现与一项既有问题：CR-2026-10-21-004 撤离工厂接受结算回执后才返程；005 现金到账先提交点数、异常时核对官方余额，通知故障不重复发钱；006 开波回收已销毁星点登记，即使实体掉落列表为空也执行；007 三种预警自然过期补结算，避免低帧率漏触发；008 骚扰弹按帧轨迹检测并停在原目标点；CR-2026-10-20-001 三叉/散射移除二次削伤，保留选卡代价。Mode F 未提供新回执时沿用既有工厂行为，新增字段为可选、无存档格式变化。

验证：全量守卫最终 747/747 通过；相关生产执行回归 15/15 通过，覆盖 ZombieMode 八项、EnemyRecoveryRuntime、IntegrationThirdReviewFixes、SpawnPositionPolicy、EnemySpawnRuntime、ModeEFEnemySpawnRuntime、AuditModeLifecycle、RuntimeOwnership。新增或修改守卫与关键行为的隔离反向验证命中预期失败，按字节恢复后通过；报告分别在 `Build/zombie-extraction-negative-probes.json`、`Build/runtime-regressions/ZombieModeRewardRuntime/spread-negative-fz8x8w66/`、`Build/zombie-audit-20261021/star-cleanup-probes/`，预警/弹体修复前失败日志在 `Build/zombie-threat-review-20261021/`。

Windows 正式构建退出码 0，无 Dev，2 条既有 ModeH CS0649 警告；使用游戏 Managed 实体拷贝，编译期间 1,220 项源码/脚本哈希未变，真实游戏 DLL 哈希未变。独立保存产物 `Build/zombie-audit-20261021/BossRush.dll`，SHA-256 `210DC19AEBAE4CCD10431F7365C56E9F209106E086461A883F4D65ED0B2C70BA`；构建日志、源摘要、结果与隔离回归汇总均在同目录。未部署、未启动游戏或访问玩家存档。原第 13 / 23 波 Collider NaN 的首写来源仍未证实，本轮修复不得代称该根因。

另纠正中英 Wiki 与开局注释的旧“2,000 发”承诺（SAFE）：当前游戏说明、实际发放和 2026-10-17 回归均为普通弹药一组、重弹药至少 4 发，未修改数值。相关 Wiki 守卫、数量执行回归与站点构建通过。台账容量守卫发现超限后，将 9 月 27 日两项已闭环记录按原字节归档，证据在 `Build/zombie-audit-20261021/ledger-archive-proof.json`。

审查剩余项（Open，P2 / COMPAT，L1）：CR-2026-10-21-009 即时退款与欠账持久化同时失败后，HostLifecycle Reset 丢失暂扣事务；CR-2026-10-21-010 欠账读取异常被当作 0，随后成功写入可覆盖旧债。均有明确故障分支证据，无正常玩家 L3 复现。前者需单独设计存档身份、换槽/删档/销毁与重试 owner，后者需 TryRead 区分缺键与读错并补故障执行回归；本轮未扩大欠账协议和生命周期。具体路径与触发条件见 CODE_REVIEW_FINDINGS 同号记录。

L3 验收：Z1，单弹枪选三叉/散射后对同种敌人比较全中伤害，仍应体现散射的 5% 枪伤代价，但不能额外只剩原来五分之一；切枪/退局后属性恢复。Z2，Boss/特殊怪预警结束须结算一次，暂停不偷跑、来源死亡/换局不补击；骚扰弹穿过玩家要命中，玩家侧移及目标点后方不误伤。Z3，正常完成多波并撤离，净化点兑现金只发生一次、背包掉落保留、可再次入场；付款不可用须留场保留点数并能重试。Z4，分别覆盖 12→13→14 和 22→23→24 波，身体/头部命中应持续扣血、圈外满进度能结算。未采样帧耗，记录数量回归不等于实机无性能问题。

## 2026-09-30 天空岛普通巡守密度与固定外形（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）

新增独立巡守 owner 与 112 个固定点，A6/B8、C10、D/E/F各12、G/H各14、四小岛各6；十二套固定外形、八档由弱到强。原 22 个 Boss/剧情遭遇组不改，普通 active+pending上限24；近远恢复同 Actor/HP/装备，死亡本趟不重刷，晚到创建回收。724个不同守卫、Windows正式编译、16组相关执行回归及Wiki构建通过；调度器346断言与7变异、点位18反例、3修改守卫反向验证通过。实际DLL与配置已部署并核SHA，源码/完整观察步骤见 [密度交付报告](docs/reports/sky-island/2026-09-30-天空岛普通敌人密度与固定外形.md)。没有运行游戏或读写玩家存档，DENS-01～05待L3；此前生产审查问题仍未闭环。

## 2026-09-30 天空岛整体生产审查（未闭环，SAFE 审查记录）

候选 `a8d4c694` / 作者 `8bda2f38` 当前不能整体生产验收通过。CR-2026-09-30-002～012 为 3 项 P1、8 项 P2：主菜单/死亡/撤离的资产结算边界，两居民配偶跟随，婚后衰减，加载异常恢复，长帧漏采，警示恢复，总状态漏红、Shader 默认路径和音频异常停止。完整发现、资源核对、两个生产逻辑 L2 反例及 PROD-SKY-01～09 清单见 [审查报告](docs/reports/sky-island/2026-09-30-天空岛整体生产标准审查.md)。本轮只审查，未改生产代码或运行游戏；L3 待验，旧 F3 PASS 不作为当前候选通过证据。

## 归档索引

- 2026-11-29 签到与好感照星露谷减负：漏签自动代签、每周两件礼、衰减每天 2 点不提示（玩家反馈「像网游上班」；COMPAT / SCHEMA+；L2 + 隔离正式与 Dev 真编译；L3 待 owner）（2026-12-20 联机版同步 2.8.3 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-29 重铸幅度拉满改为 1 倍价值、保底 80 倍必中（玩家价格建议，owner 选乙档；COMPAT；L2 + 隔离正式真编译；L3 待 owner）（2026-12-20 联机版同步 2.8.3 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-09-30 天空岛第二轮：Mod 武器进池、去浮空字、NPC 单气泡、航路任务点了没反应（COMPAT，L1/L2）（2026-12-17 联机版同步 2.8.1 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-11-13 独立联机版 1.1.0：同步主线与 COOP 1.4.8.1（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL；L1/L2）（2026-12-17 联机版同步 2.8.1 时逐字归档：1.2.0 已取代） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-28 祝融喷火器对照官方源码审核全修：小明货架自己找商店、登记写失败留警告、Wiki 补技术中心（COMPAT；L1/L2 + 正式真编译部署；L3 待 owner）（2026-12-17 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-30 守卫与回归提速：注释剥离换等价快路径、清理 Build/ 历史目录、运行器自动回收临时目录（SAFE，只动测试工具与本机产物；L2；未提交）（2026-12-16 按 §9 逐字归档已闭环的旧节：测试工具改动已随 `e4b735f5` 提交） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-29 v2.7.2 发版准备：中英更新日志、版本号、工坊简介（SAFE / OPERATIONAL；L2 + 正式真编译部署；未提交、未推送）（2026-12-16 按 §9 逐字归档已闭环的旧节：发版提交 `8a4476d7` 已推送） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-28 性能审查：宿主 OnGUI 只进 Dev 构建、出征令属性刷新去重（COMPAT，不改存档与数值；L1/L2 + Dev 与正式真编译部署；L3 待 owner，性能未采样）（2026-12-16 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-28 祝融喷火器来路改小明任务 590218 + 蓝图 500222，火焰改用游戏里现成的火（COMPAT / SCHEMA+；新 TypeID、新官方任务；L2 + 正式真编译部署；L3 待 owner）（2026-12-15 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-28 玩家反馈两项：阿稳不收花冠 / 冠军之影的箱子；潮闸镇防水袋不加负重上限（COMPAT；L2 + 隔离正式真编译；L3 待 owner）（2026-12-15 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-28 祝融喷火器全面审核与接入：结算挪到 Init 前、撞墙火、落地火、瞄准对齐、判定铺满扇面、折翎台词、贝壳不打折（COMPAT / WIRE+；L1/L2 + 隔离真编译；L3 待 owner）（2026-12-15 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 捐赠物品机制 + 祝融喷火器 500221（COMPAT；新 TypeID；2026-11-28 合入 main；L2 + 正式真编译；L3 待 owner）（2026-12-12 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 重铸降价 + 保底按投入累计 + 冷淬液 / 回火液补货（并入 v2.7.1；COMPAT；L2 + 隔离正式真编译；L3 待验）（2026-12-12 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 v2.7.1 发版准备 + 发版前复审（COMPAT；L2 + 隔离正式真编译；L3 待验）（2026-12-12 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 重铸顶格保底 + 面板只显示原始值（SCHEMA+ / COMPAT；L2 + 正式真编译；L3 待验）（2026-12-12 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 重铸 Max / Min 抽不到与显示口径（COMPAT；L2 + 正式真编译；L3 待验）（2026-12-12 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 全项目 AI 味美术重画安装（COMPAT / OPERATIONAL；不改 Key / TypeID / 存档；L2 + 正式构建部署；L3 待 owner）（2026-12-10 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 v2.7.0 发版：文案润色收口、日志补齐（COMPAT；不改 Key / TypeID / 存档；L2 + 正式真编译；L3 待 owner）（2026-12-10 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 出征令改进三批：补强、天象双刃与新诅咒、加码阶梯（COMPAT；本地偏好 SCHEMA+；L2 + Dev / 正式真编译；L3 待 owner）（2026-12-09 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-27 出征令战规复审三项（CR-2026-11-27-001～003；COMPAT；L2 + Dev / 正式真编译；L3 待 owner）（2026-12-09 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-26 路牌出征令不见了，只剩「哎哟~你干嘛~」（COMPAT；L2 + 正式真编译；L3 待 owner）（2026-12-09 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-26 外部复审第二轮四项（CR-2026-11-26-005～008；COMPAT；L2 + 正式真编译；L3 待 owner）（2026-12-09 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-26 玩家反馈两项：重进加载不出来 / Mod 装备消失；「云上的坐标」交不了（CR-2026-11-26-001～004；COMPAT / OPERATIONAL；L2 + 正式真编译；L3 待 owner）（2026-12-09 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 成就页截图与水墨 UI 复核全修（CR-2026-11-25-022～038，014 复开改正；COMPAT；L2 + 正式真编译；L3 待 owner）（2026-12-08 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 水墨 UI 审查全修（CR-2026-11-25-002～021 与线索、顺带项；COMPAT / SAFE；L2 + 正式真编译；L3 待 owner）（2026-12-08 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 文案去 AI 味与机制对齐（COMPAT；不改 Key / TypeID / 存档；L2 + 正式隔离真编译；L3 待 owner）（2026-12-08 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 出征令困难 / 噩梦战规机制化：天象、诅咒、天灾、首领词缀、焚城（COMPAT，不改存档；L2 + Dev 隔离真编译；L3 待 owner）（2026-12-08 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 全项目 UI 纯水墨升级：彻底消弭官方预制件与现代细条混搭（COMPAT；L2 + 正式真编译；L3 待 owner）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 owner 实机反馈：名牌照原版、出征令不开变异词条、噩梦加码、全项目统一水墨 UI（COMPAT；L2 + Dev 真编译；L3 待 owner）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 叮当重铸强度下调（COMPAT；旧装备读档压到新上限经 owner 同意；L2 + 正式真编译；L3 待验）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 owner 实机反馈五项：许愿台两行字、名牌去配置、止语钟罩金钟罩、出征令悬赏令 + 战规多元化、专项 F3 日志（COMPAT；L2 + Dev 真编译；L3 待 owner）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-25 F3「只跑本次改动」专项 + 配置下拉标题自动用例（COMPAT；L2 + Dev 真编译；L3 待 owner 按一次按钮）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 F3 首跑结论 + 配置下拉标题本地化 + 烽烟圈漏标内容 Boss（COMPAT；L2 + Dev 真编译；两处修复的 L3 待 owner 复跑）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 玩家反馈：尸潮抽搐扎堆与打不死、龙裔卡墙、叮当停留（COMPAT / WIRE+；L1/L2，L3 待 owner）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 F3 验收补用例：许愿七项 + 尸潮 / 龙裔 / 叮当（SAFE 为主；龙裔落点函数改 internal static 属 COMPAT；L2，L3 待 owner 跑 F3）（2026-12-03 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 玩家许愿七项 · 批 E 止语钟罩 500220（COMPAT；L1/L2，L3 待 owner，未提交）（2026-12-02 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 玩家许愿七项 · 批 D 烽烟圈（COMPAT；L1/L2，L3 待 owner，未提交）（2026-12-02 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 玩家许愿七项 · 批 C 献魂 + 心意簿 + 友好 NPC 名牌（COMPAT / SCHEMA+；L1/L2，L3 待 owner，未提交）（2026-12-02 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-24 玩家许愿七项 · 批 0 水墨套件 + 批 A 出征令与群鼠战术 + 批 B 许愿台星宿与星灯（COMPAT / SCHEMA+；L1/L2，L3 待 owner，未提交）（2026-12-02 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-21 玩家反馈四项 + v2.6.2 发版准备（COMPAT；L1/L2，L3 待 owner）（2026-12-02 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-17 潮闸镇背向门前区：门背对镜头时站到门前也收起本栋上部（COMPAT；L1/L2，L3 待 owner）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 官方室内补光与去装饰草（COMPAT / WIRE+；L1/L2，未部署 / 新画面待验）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 末班编组站验收缺陷修复（COMPAT；L1/L2 完成，未部署 / L3 待验）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 末班编组站第三轮独立验收初始记录（当时未闭环；后续修复见上节）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 末班编组站第三轮：还在闪、人身上没亮、押运长离签收太远、签收太少（COMPAT；L1/L2，L3 待 owner）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-12 末班编组站实机八条：闪烁、屋顶、室内灯、围圈小队、押运长、卡脚、司机室楼面、交互点（COMPAT；L1/L2，L3 待 owner）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-12 三张自研图读图优化：边界实物、逐件碰撞、半掩体、天空岛掩体与错峰（COMPAT；L1/L2，L3 待 owner）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-12 末班编组站并入 main、杰夫引导门槛与流程断点（COMPAT / SCHEMA+；L1/L2，L3 待 owner）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-08 v2.4.0 发布准备：潮闸镇敌人整体加强、版本号与 Wiki（COMPAT；L1/L2，手感 L3 待验）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-08 潮闸镇敌人捏脸与演练误报（COMPAT；L1/L2，新外观 L3 待验）（2026-12-01 月初归档，台账超 1500 行） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-19 v2.6.0 发版收口（COMPAT；L1/L2/L3）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-19 执行回归 NpcAuditFixes 恢复（SAFE；L2）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-19 主角枪械暴击率加成改为爆头伤害（COMPAT；L1/L2/L3，已部署，owner 2026-11-19 实机确认）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-19 收集品与收藏册审核七条全修（COMPAT；L1/L2/L3，已部署，owner 2026-11-19 实机确认）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-07 潮闸镇室内切顶与水下品质概率（COMPAT；L1/L2，L3 待复测）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-07 潮闸镇建筑、通行与第三份实机反馈（COMPAT / WIRE+；L1/L2，新版 L3 待复测）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-07 潮闸镇第二份实机报告修复（COMPAT；L1/L2，L3 待复测）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-06 死亡广播逐订阅者隔离 + 丧尸 Boss 死亡兜底（COMPAT；L1/L2，L3 待验）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 v2.5.0 发版：末班编组站快节奏改版、每班一场仗、审查六条与卡口站位（COMPAT；L2，部分 L3）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 仓库入口、官方对话与重进修复（COMPAT / SAFE；L3 待验）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 后续实机地面与曝光反馈（COMPAT / SAFE；新画面待 L3）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-13 双地图官方复用及制作规范（COMPAT / WIRE+；L1/L2 完成，未部署 / L3 待验）（2026-11-29 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-09-29 Mode H 实机反馈九项 + 十四项复核（COMPAT / SCHEMA+）（2026-11-28 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-25 鸭王杯选人与押注、遗种成长、后山变身及 Jeff 引导（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL）（2026-11-28 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-25 F3 实机报告红项修复 + F3 逐图进场（COMPAT / SAFE / OPERATIONAL）（2026-11-28 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-23 全 Mod UI / 交互 / 特效「塑料感」审查与修复（COMPAT / OPERATIONAL，少量 WIRE+）（2026-11-27 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 玩家文案去人机味：全部修复（COMPAT）（2026-11-27 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-11-06 潮闸镇五分钟体验复审（COMPAT / WIRE+）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-06 潮闸镇高价值搜刮与装船货单（COMPAT）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-06 潮闸镇路线、密度与工业危险（COMPAT / WIRE+）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-06 潮闸镇首轮实机反馈（COMPAT / WIRE+）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-06 潮闸镇新内容审核 001–010 全部修复（COMPAT / OPERATIONAL，L1/L2；L3 待验）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-05 潮闸镇生产水准复审与全部修复（COMPAT / OPERATIONAL；L1/L2，L3 待验）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-05 潮闸镇提交全面审查与全部修复（COMPAT；L1/L2，L3 待验）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-11-05 新地图「潮闸镇」接入游戏（COMPAT / SCHEMA+ / OPERATIONAL；L1/L2，L3 待验）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-11.md`
- 2026-09-26 模块解耦 P0–P6 离线完成（SAFE / COMPAT / OPERATIONAL，L3 待验收）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-22 人工实测复核后的 12 项修复与正式交付（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 天空岛发布前生产级审查与修复（COMPAT / SAFE / OPERATIONAL）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 天空岛摆放与阴影修复（COMPAT / SCHEMA+ / OPERATIONAL）（2026-11-25 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-10-30 v2.3.9 正式发布包准备（COMPAT / OPERATIONAL；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-30 全面复审四项修复（COMPAT；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-29 最新代码审核与遗种崽名字/背包排查（COMPAT；L1/L2 修复，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-25 F3 面板滚动、录制小键盘热键与野外趣事落点放宽（COMPAT；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-25 全模块边界审查与修复（COMPAT / SAFE；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-24 第三轮：新敌人更耐打、随机遇敌、叮当委托与五种试用品（COMPAT / SCHEMA+；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-24 提交前全量核对与残日盾片图标重做（COMPAT / SAFE；L1/L2）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-24 蚀日花冠 37 号目标圈不刷新（COMPAT；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-24 新敌人难度重做与表现质感提升（COMPAT；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-24 冠军之影入池与龙息丧尸兼容（COMPAT / WIRE+；L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-23 CR-008 补充：吞咽动画受击外沿修复（COMPAT；Fixed at L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-23 CR-008 / 009 修复（COMPAT；Fixed at L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-23 野外趣事初始独立审核（SAFE；CR-008、009 后续修复见上节）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-23 野外趣事六项修复与交叉复审（COMPAT；CR-002～007 Fixed at L1/L2，L3 待验）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-23 蚀日花冠粒子报错与独立音乐（COMPAT）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-22 蚀日花冠官方地图、Boss 池与作者资源（COMPAT / SCHEMA+ / WIRE+）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-22 Demo 丧尸入场与旧传送防护（COMPAT，CR-001/002 Fixed at L1/L2；未部署）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-21 v2.3.7 发版准备与游戏目录部署（OPERATIONAL / SAFE，已部署、未发布）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-21 自定义 Boss / NPC 迷雾可见性（COMPAT / WIRE+，L1/L2，未部署、未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-21 自定义友好 NPC 移除常驻头顶姓名（COMPAT，L1/L2，未部署、未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-21 丧尸满进度滞留与信标后续波次（COMPAT，L1/L2，未部署、未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-20 丧尸第 23 波无敌：NaN 传播防护与碰撞恢复（COMPAT / WIRE+，L1/L2，未部署、未自行实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-18 v2.3.6 发版准备（COMPAT / OPERATIONAL，L1/L2；本轮修复的 F3 核对 L3 见下一节，未推送）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-18 v2.3.5 之后五个提交审查：CR-2026-10-18-001～022 全部修复（COMPAT / OPERATIONAL，L1/L2，未提交、未部署、未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-16 玩家反馈四项 + v2.3.4 发版（COMPAT / OPERATIONAL，L1/L2，未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-14 玩家反馈五项（COMPAT，L1/L2，未提交、未实机）（2026-11-25 台账超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 玩家反馈：丧尸模式 J-Lab 掉帧、RPG 不配火箭弹、属性满了还出、白手起家前两波出 Boss（COMPAT，L1/L2，未提交、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 NPC 好感 / 商店改进阶段一（COMPAT / SCHEMA+，L1/L2，未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 遗种巢 UI 与交互全部修复 + 丧尸模式崽打不动（COMPAT / SCHEMA+，L1/L2，未部署、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 遗种巢远征与战痕调整（COMPAT，经济调整经 owner 授权，L1/L2，未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 v2.3.5 发版（COMPAT / OPERATIONAL，L1/L2，未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 天空岛交互点可见性：每处交互都有实体物件（COMPAT，L1/L2，未提交、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 天空岛剧情指引全面核查（COMPAT，L1/L2，未提交、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-17 玩家反馈「双航标门在哪里，风晶哪里烧」（COMPAT，L1/L2，未提交、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-16 天空岛任务指引指向复核（COMPAT，L1/L2，未提交、未实机）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-15 v2.3.3 发版准备（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-13 甩锅许可证提交验收（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-13 推送后源码门禁兼容修复（COMPAT / SAFE，L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-13 玩家反馈实现复审修复（COMPAT / SAFE / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-12 玩家反馈与 Player(1).log 全面修复（COMPAT / SCHEMA+，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-11 最近五次提交审查的四项修复（COMPAT / SAFE，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-11 钟守节拍器原版 Boss 掉落续作（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-10 提交前最小修复（COMPAT / SAFE / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-10 节拍器赛璐璐资源与反馈（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-10 点名册改由浮舟出售与工台兜底（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-09 教导主任的点名册与小满旧物摊（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-09 冠军之影 / 星阙打磨与 v2.3.2（COMPAT，L1/L2，图标经 owner 实机确认）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 噬魂挽歌文本与本轮交付（COMPAT / WIRE+ / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 天空岛入场与兼容恢复（COMPAT / WIRE+，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 未提交改动全面审核（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 沙暴冠军系列提交前复核（SAFE / COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 沙尘浓度、内向泡泡与沙龙轮廓（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 用户截图反馈后的砂云表现重做（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 实档章节缺失、沙圈出生点与末阶段调度（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 追踪双圈、沙暴翻倍与沙卫提速（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 征程加载时机、猪鲨循环与星阙表现（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 沙暴冠军站桩、纯弹幕与持棍沙卫（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 进图预热、沙暴冠军与星阙（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 空仓地雷盒全面复审与提交（COMPAT / SAFE，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-08 空仓地雷盒与炸弹狂人专属掉落（COMPAT，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-09-30 天空岛搜刮箱三种木箱外观（COMPAT / OPERATIONAL，L1/L2）（2026-11-24 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 天空岛桥栏凸挡块：修角色被模型「弹」出地图（COMPAT，L2）（2026-11-21 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 天空岛主题曲更名「人鱼湾」（COMPAT，L1/L2）（2026-11-21 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 天空岛敌人与头目武器品质（COMPAT，L1/L2）（2026-11-21 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 天空岛模型碰撞修复续接（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）（2026-11-21 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-30 鸭王杯模组 Boss 战力、丧尸模式 Boss 波补刷、WikiContent 全量对照代码（COMPAT，L1/L2）（2026-11-21 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-10-07 日志复现的报名石位置与女巫误清场（COMPAT，L1/L2）（2026-11-19 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-07 征程直接关闭与第六章报名石复核（COMPAT，L1/L2）（2026-11-19 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-07 远端合并与全部改动复审收尾（COMPAT / WIRE+ / OPERATIONAL，L1/L2）（2026-11-19 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-07 最新提交独立深度复审（COMPAT / WIRE+ / OPERATIONAL，L1/L2）（2026-11-19 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-09-24 docs 整理收尾：丧尸治疗文案、过时注释与死常量、资源部署描述（SAFE / COMPAT）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 日报正式包没跟版面重打，底图与新版面错位（OPERATIONAL / SAFE）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 合并 origin/main（b2f98312 续接人工复查与鸭王杯 F3 认证收尾）（OPERATIONAL）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 第三轮：押背包物品不设限，赢了按押品的品质与价值发奖品（COMPAT / SCHEMA+）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 第二轮：押背包物品、押注跟着这一场走、鸭王杯 ESC、遗种巢确认框迁共享件、看图器重复加载（COMPAT / SCHEMA+）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 UI 共识全量修复 + 鸭王杯押钱（COMPAT / SCHEMA+）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 遗种巢 UI 交互重排：列表 + 详情、按钮跟着对象走（COMPAT）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-24 续接人工复查与鸭王杯 F3 认证收尾（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL）（2026-11-12 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-10-16 F3 第十轮（`20261016_135926_649`）6 条新红复核（SAFE，L1/L2/L3，未提交；复跑 5 条转绿、云蚋按 owner 目检改判）（2026-11-08 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-06 第二轮深审完成（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL，L1/L2）（2026-11-07 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-06 玩家 16 项反馈审核与修复（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）（2026-11-07 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-01 天空岛实机反馈七项（第二批）：完成面板、序章前入口、Boss 备弹、贝壳签筒、数值减半、岛上白天户外后处理、静默门 5 m（COMPAT，L1/L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-01 收尾：天空岛 CR-2026-09-30-005～012 与审查遗留 P3 / 复用全部修复（COMPAT / WIRE+ / OPERATIONAL，L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-01 发布前外部审查：6 条 P1 + 11 条 P2/P3 全部核实成立并修复（COMPAT / SCHEMA+，L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-01 天空岛实机反馈七项：全岛官方 Boss、属性 ×3、加密巡守、搜刮箱、居民中立、码头 BGM（COMPAT / OPERATIONAL，L1/L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-10-01 天空岛路灯夜里亮并照亮周围（COMPAT，L1/L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-10.md`
- 2026-09-30 天空岛场景净空、穿模与质感全岛清理（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）（2026-11-05 台账将超 1500 行时逐字归档） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 鸭王杯群战第四轮：龙裔二阶段弹幕、龙皇一阶段攻击（COMPAT，L1/L2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 鸭王杯群战第三轮：焚天龙皇（COMPAT，L1/L2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 鸭王杯群战第二轮：刷墙 / 观战切换 / 押哪边 / 队伍标识 / 同队误伤 / 可重复 / 场次爬升 / 龙皇（COMPAT，L1/L2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 鸭王杯改群战 + 全 Boss 池 + 迷宫入场 + 词条 HUD 重叠（COMPAT，L1/L2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 天空岛发布前复审（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 Mode H 发布复核（7 项新增修复，COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 未提交改动提交前复核（COMPAT / SAFE / OPERATIONAL，L1/L2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 Mode H 发布前审核第二轮闭环（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-29 Mode H 发布前审核闭环（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-28 十四项玩家反馈与日志复核（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-28 天空岛八项修复与生产验收准备（COMPAT / WIRE+） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 生产就绪审计与 Boss 设计修复（COMPAT / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 WikiContent 对照最新代码全面审校（SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 修复独立验收问题并合并远端（COMPAT / SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 序章「云上的坐标」加物品奖励（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 天空岛三条主线加物品奖励（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 Jeff 任务的物品奖励、引导奖金与提交物品（COMPAT / WIRE+ / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 Jeff 任务、菜地收获与果实变身复审（COMPAT / WIRE+ / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 天空岛发版复审：Boss 光与声回执、苇白礼物标签、Wiki 对账（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 点唱机曲目响度、天空岛常驻 BGM、模组更名与网址、v2.3.0 日志并版（COMPAT / SCHEMA+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 天空岛敌人与 Boss 按原版参照提升 50%（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 Jeff 任务、菜地收获与三形态生产链审查（COMPAT / WIRE+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 焚天龙铳所有弹药去掉那层很白的光效（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 天空岛发版全链审查与修复（COMPAT / SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 鸭王杯四页重排、刷新不闪、Jeff 引导一条接一条、崽炫彩蓝白绿精修（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-25 全仓审查六项修复与提交（COMPAT / SCHEMA+ / SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 丧尸模式 Boss 表现、击杀图鉴与完整链路（COMPAT / WIRE+ / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-26 入场 Mod 兼容与重铸后坐力（COMPAT / WIRE+ / SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27 丧尸模式 Boss 表现、官方计数与补丁隔离（COMPAT / WIRE+ / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-27（第二轮）追猎狂暴常驻与残留区死因（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-22 全仓审计报告修复闭环（COMPAT / SCHEMA+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-22 实机启动报错：资源加载器路径键不一致导致全部 Mod 物品注册失败（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-22 鸭王征程重设计：杰夫发放 + 新故事 + 后山改接官方建筑（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-23 菜地收获完成横幅（COMPAT / WIRE+） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-23 人工复查六项续修（COMPAT / SCHEMA+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-23 玩家文案去「人机感」打磨（SAFE / COMPAT，纯文本） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 人工实测第二轮补漏（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 资源生产化续作（COMPAT / OPERATIONAL，无 LOD） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 基地四建筑模型接入（COMPAT / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 Unity 资源生产优化（COMPAT / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 全部头盔校正与佩戴管线统一（COMPAT / SAFE / 局部 OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 词缀选物 UI 覆盖与资源生产审计（COMPAT / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 人工实测补漏（第三轮，COMPAT / SAFE / 局部 OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 雷霆头盔佩戴试修（COMPAT / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 岛上三条主线：交付奖金与文案统一（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 地图标记场景参数：原判被推翻 + 三处收成一份解析（SAFE / 更正） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 序章任务实物交付、奖金与地图标记（COMPAT / SCHEMA+ / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 人工实测补漏（第二轮，COMPAT / SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 人工实测 25 项修复（COMPAT / SCHEMA+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 Mode H 奖励池可靠性复核（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 Wiki 内容修正与发布前验证（SAFE / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 Mode G 异常路径复核（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 NPC 对白与天空岛气泡修复（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 鸭科夫日报生产复核（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 遗种巢（PetNest）生产水准审核与优化（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 天空岛导航、语言与气泡修复提交（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 晴岚群岛生产复核与交付可靠性（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 天空岛复审 023–025 全部修复（COMPAT / SAFE，待实机） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 Mode G 全链审核与生产修复（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 鸭皇图鉴生产审核与体验优化（COMPAT） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 鸭王征程生产审核与体验优化（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-18 竞技场后山生产复审（COMPAT / SCHEMA+） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-19 Wiki 内容一致性核对与本地网站验证（SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 人工实测 17 项修复（COMPAT / SCHEMA+ / OPERATIONAL） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-20 第三轮：外部审查 11 条复核 + 补漏 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛导航优化后全面复审 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛完成度复核与导航/场景刷新优化（COMPAT / SAFE） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛婚姻复审问题全部修复（COMPAT / SAFE，待实机） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛「活人感」：居民漫步、全岛头顶气泡与居民对白改写（COMPAT，待实机） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛婚姻修复复审（只审核，未修复新问题） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛婚姻剧情修复（COMPAT，待实机） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 全项目续审：战斗回调、效果归因与清理 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛 NPC 婚姻与剧情衔接审核（未改生产代码） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 龙裔燃烧弹误选烟花 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 游戏内百科与在线 Wiki 内容一致性核对 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 玩家文案审核：阿稳新内容、天空岛对白与 UI 阅读负担 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 全项目玩法闭环复核：保留内容，修正目标与交付 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-17 天空岛完成度复核：主线就地衔接、交付恢复与任务入口优化 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-16 天空岛审核：昼夜对齐官方 19–5、岛上主线接官方任务（挂岛上 NPC） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-16 天空岛 Jeff 官方任务接入、旧档迁移与出击回滚修复 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-16 F3 第八轮复核：四条红项全修 + 日志里审出的两条（落脚点弹球、观星手无自动首杀断言） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 F3 第七轮复核（R2–R4 首次实机）：三位头目等不到是步骤顺序、苇白台词期望过时、钟庭门中途漏通；补头目专属捏脸 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 天空岛头目 / 岛主 R2–R4：九位 Boss 与 13 件专属装备（模型已进包、Dev 已部署；第七轮 F3 复核见上一节） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 头目 R1 补齐：残星匠首真实击杀后读尸体箱，核对「配装即掉落」 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 全自动实机验收第五轮：撤离环实机生效，截图审出字幕截断、地图标签星号、手记视口、钟守空面板 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 全自动实机验收第四轮：日志全绿，截图审出广场撤离环被台面盖住 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 全自动实机验收第三轮：点对话选项太早、风级读早、官方对话框溢出误报 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 全自动实机验收第二轮：Mode F 撤离后停在「点击继续」 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-15 全自动实机验收首轮复核补修：世界文字跟语言、婚礼教堂注入前判存在、Mode H 赛季收场判据 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 全自动实机验收：首轮实测复核与修复 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 全自动实机验收：待拍板落地 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 全自动实机验收（F3「自动验收」接上天空岛后半程，Dev 构建） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14（五）天空岛头目 / 岛主 R1：残星匠首 + 瞭台观星手（新内容，TypeID 500086–500089） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14（四）UI 优化对照审核：全部修复（6 P2 + 18 P3 已修；5 条 PLAUSIBLE 中 4 条防御性修复、1 条 Deferred） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14（三）天空岛 B 轮「噬风·回响」+ 物资池预热 + 帧时间分项计时（新内容 + 1 P3 已修） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 天空岛实体植被、道路可视净空与 B 南石凳穿插修复 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 天空岛第三轮瀑布法线保持与屋面接缝修复 → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14（二）天空岛首轮岛内 F3 实机日志复核：可达性假红与探路判据、对话演练崩溃、夜里指标、退游戏返航（1 P2 + 3 P3，全部已修） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-14 天空岛与共享 UI「实机前减负」：F3 自动检查 / 剧情面板三处 / 常驻 HUD 跟随官方界面（4 P2 + 5 P3，全部已实现） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-13 天空岛第三轮：官方 API 复用 / 选项分层 / 文案分层 / 敌怪补洞 / 立绘抠图（4 P2 + 2 P3 + 1 documented） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-13 天空岛 UI 美术化（1 P1 + 4 P2 + 2 P3，全部已实现） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-12（第五轮）owner 授权后把待拍板项全部定案并实现（1 P1 + 2 P2） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-12（第四轮）玩家链路审核与修复（3 P2 + 4 P3 已修，含 R-6 落地） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-12（第三轮）F3 实机报告驱动的审核与修复（1 P1 + 2 P2 + 4 P3 已修） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-12（第二轮）关闭历史 Open 项（1 P1 + 1 孪生缺陷已修） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-12 近两月新增内容的可玩性审核（2 P2 已修） → `archive/FIX_TRACKER_2026-09.md`
- 2026-09-11 全面生产审核（进行中） → `archive/FIX_TRACKER_2026-09.md`
- 最新修复 → `archive/FIX_TRACKER_2026-09.md`
- 状态定义 → `archive/FIX_TRACKER_2026-09.md`
- 条目模板 → `archive/FIX_TRACKER_2026-09.md`
- 修复记录 → `archive/FIX_TRACKER_2026-09.md`
- 变更日志 → `archive/FIX_TRACKER_2026-08.md`
- 2026-08-30 三系统落地：鸭皇图鉴 / 局内随机事件 / 词缀锻造 → `archive/FIX_TRACKER_2026-08.md`
- 2026-08-30 鸭王征程 / 竞技场后山 全面审核 → `archive/FIX_TRACKER_2026-08.md`
- 2026-09-14 天空岛生产整合：朝向漂移、退化面与最终资源 → `archive/FIX_TRACKER_2026-09.md`


<!-- BEGIN SYNTAX PROBE COMPILE LIST PARITY 2026-09-23 -->

## 2026-09-23 离线语法探针漏检编译清单文件（已归档）

已闭环的完整原文见 [2026-09 月台账归档](archive/FIX_TRACKER_2026-09.md)，验证边界随原文保留。

<!-- END SYNTAX PROBE COMPILE LIST PARITY 2026-09-23 -->

<!-- BEGIN MANUAL 16 FIX 2026-09-23 -->

## 2026-09-23 人工实测 16 项修复（已归档）

已闭环的完整原文见 [2026-09 月台账归档](archive/FIX_TRACKER_2026-09.md)，验证边界随原文保留。

<!-- END MANUAL 16 FIX 2026-09-23 -->

<!-- BEGIN FULL AUDIT FIXES 2026-09-22 -->

## 2026-09-21—22 全仓审计登记（SAFE / OPERATIONAL，未修复）

本轮累计确认 82 项（含并发修复后的历史项）：P1 25、P2 57；L1 48、L2 34。没有 L3。

本轮仅建立审计报告、逐文件覆盖与发现记录；未修生产代码、未改守卫断言、未更改存档/TypeID/配置结构、未部署或发布。新问题通常为Open；已由其他会话修复者按逐项差异复核回填，不能把外部修复记成本审计的代码改动。

完整问题、触发/保护/建议与人工步骤见 [审计报告](docs/reports/reviews/2026-09-21_full_audit_report.md)。CSV明确区分关键链深读与结构扫描；剩余正文审查继续清单为 `docs/reports/reviews/2026-09-21_full_audit_report.md`。

| ID | 原分卷 | 证据 | 状态 |
| --- | --- | --- | --- |
| CR-2026-09-21-001 | INT-11 | L2 | Open / 本审计未修 |
| CR-2026-09-21-002 | MODES-01 | L2 | Open / 本审计未修 |
| CR-2026-09-21-003 | INT-16 | L1 | Open / 本审计未修 |
| CR-2026-09-21-004 | INT-01 | L1 | Open / 本审计未修 |
| CR-2026-09-21-005 | INT-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-006 | INT-03 | L1 | Open / 本审计未修 |
| CR-2026-09-21-007 | ROOT-01 | L2 | Open / 本审计未修 |
| CR-2026-09-21-008 | SKY-01 | L1 | Open / 本审计未修 |
| CR-2026-09-21-009 | MODES-05 | L2 | Open / 本审计未修 |
| CR-2026-09-21-010 | INT-20 | L2 | Open / 本审计未修 |
| CR-2026-09-21-011 | INT-19 | L1 | Open / 本审计未修 |
| CR-2026-09-21-012 | INT-17 | L1 | Open / 本审计未修 |
| CR-2026-09-21-013 | INT-13 | L2 | Open / 本审计未修 |
| CR-2026-09-21-014 | INT-04 | L1 | Open / 本审计未修 |
| CR-2026-09-21-015 | BOS-01 | L2 | Open / 本审计未修 |
| CR-2026-09-21-016 | BOS-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-017 | MODES-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-018 | MODES-03 | L1 | Open / 本审计未修 |
| CR-2026-09-21-019 | INT-05 | L1 | Open / 本审计未修 |
| CR-2026-09-22-018 | B13etc-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-001 | IF-07 | L1 | Open / 本审计未修 |
| CR-2026-09-22-036 | TERRA-BOSS-01 | L1 | Open / 本审计未修 |
| CR-2026-09-22-037 | TERRA-BOSS-02 | L1 | Open / 本审计未修 |
| CR-2026-09-22-038 | TERRA-BOSS-03 | L1 | Open / 本审计未修 |
| CR-2026-09-22-039 | TERRA-NPC-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-020 | BOS-03 | L2 | Open / 本审计未修 |
| CR-2026-09-21-021 | BOS-04 | L2 | Open / 本审计未修 |
| CR-2026-09-21-022 | BOS-05 | L1 | Open / 本审计未修 |
| CR-2026-09-21-023 | DEV-01 | L1 | Open / 本审计未修 |
| CR-2026-09-21-024 | INT-06 | L1 | Open / 本审计未修 |
| CR-2026-09-21-025 | INT-07 | L1 | Open / 本审计未修 |
| CR-2026-09-21-026 | INT-08 | L2 | Open / 本审计未修 |
| CR-2026-09-21-027 | INT-09 | L2 | Open / 本审计未修 |
| CR-2026-09-21-028 | INT-10 | L1 | Open / 本审计未修 |
| CR-2026-09-21-029 | INT-12 | L2 | Open / 本审计未修 |
| CR-2026-09-21-030 | INT-14 | L1 | Open / 本审计未修 |
| CR-2026-09-21-031 | INT-15 | L1 | Open / 本审计未修 |
| CR-2026-09-21-032 | INT-18 | L1 | Open / 本审计未修 |
| CR-2026-09-21-033 | MODES-04 | L1 | Open / 本审计未修 |
| CR-2026-09-21-034 | PET-01 | L1 | Fixed (concurrent edit; L1) / 本审计未修 |
| CR-2026-09-21-035 | RNG-01 | L1 | Open / 本审计未修 |
| CR-2026-09-21-036 | RNG-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-037 | ROOT-02 | L1 | Open / 本审计未修 |
| CR-2026-09-21-038 | ROOT-03 | L2 | Fixed (concurrent edit) / 本审计未修 |
| CR-2026-09-21-039 | ROOT-04 | L1 | Open / 本审计未修 |
| CR-2026-09-21-040 | ROOT-06 | L1 | Open / 本审计未修 |
| CR-2026-09-21-041 | SKY-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-019 | B03-01 | L1 | Open / 本审计未修 |
| CR-2026-09-22-010 | B04-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-020 | B13etc-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-021 | B13etc-03 | L2 | Open / 本审计未修 |
| CR-2026-09-22-022 | B13etc-04 | L1 | Open / 本审计未修 |
| CR-2026-09-22-023 | B17B20-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-024 | B17B20-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-025 | B17B20-03 | L1 | Fixed (concurrent edit; L1) / 本审计未修 |
| CR-2026-09-22-026 | B17B20-04 | L2 | Open / 本审计未修 |
| CR-2026-09-22-027 | B35-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-028 | B35-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-029 | B35-03 | L2 | Open / 本审计未修 |
| CR-2026-09-22-030 | B36B28-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-031 | B36B28-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-032 | B36B28-03 | L2 | Open / 本审计未修 |
| CR-2026-09-22-033 | B48-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-034 | B49-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-035 | B50B47-01 | L1 | Open / 本审计未修 |
| CR-2026-09-22-002 | COMMON-01 | L2 | Open / 本审计未修 |
| CR-2026-09-22-003 | COMMON-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-040 | CONT-ROOT-01 | L1 | Open / 本审计未修 |
| CR-2026-09-22-041 | CONT-ROOT-02 | L1 | Open / 本审计未修 |
| CR-2026-09-22-042 | CONT-ROOT-03 | L1 | Open / 本审计未修 |
| CR-2026-09-22-043 | CONT-ROOT-04 | L1 | Open / 本审计未修 |
| CR-2026-09-22-044 | CONT-ROOT-05 | L1 | Open / 本审计未修 |
| CR-2026-09-22-045 | CONT-ROOT-06 | L2 | Open / 本审计未修 |
| CR-2026-09-22-046 | CONT-ROOT-07 | L1 | Open / 本审计未修 |
| CR-2026-09-22-048 | CONT-ROOT-08 | L1 | Open / 本审计未修 |
| CR-2026-09-22-004 | IF-01 | L1 | Open / 本审计未修 |
| CR-2026-09-22-005 | IF-02 | L2 | Open / 本审计未修 |
| CR-2026-09-22-006 | IF-03 | L2 | Open / 本审计未修 |
| CR-2026-09-22-007 | IF-04 | L1 | Open / 本审计未修 |
| CR-2026-09-22-008 | IF-05 | L1 | Open / 本审计未修 |
| CR-2026-09-22-009 | IF-06 | L1 | Open / 本审计未修 |
| CR-2026-09-22-047 | TERRA-BOSS-04 | L1 | Open / 本审计未修 |

验证：隔离正式Windows构建通过；647守卫原聚合645 PASS/2 FAIL，资源依赖补验通过后剩1旧断言红；51组回归在.NET10 roll-forward下50通过，1项tiering对照通过；70类级Harmony目标元数据解析；Wiki构建/80导航/237页39130引用通过。各失败、对照和新缺陷探针日志完整保留，不能将原始失败命令写成全绿。

真实部署DLL前后SHA-256一致：`2C8FFD5D398204076132DCB2B708628ECDCCAF7025ADBD642FF5844A3E8E2140`。没有L3或性能采样。
<!-- END FULL AUDIT 2026-09-21 -->

## 2026-09-22：人工实测 17 项审核登记（SAFE；无生产修复）

完整报告：[20260920 人工实测 17 项全面复核](docs/reports/testing/20260922人工实测复核修复记录.md)。当前结论：不能认定全部修复。4 项 P1、8 项 P2，详见 findings 对应最新小节。

| ID | 对应原要求 | 当前状态 / 证据 |
| --- | --- | --- |
| CR-2026-09-22-011 | 3、6 图鉴收录 | Open / L1+L2 |
| CR-2026-09-22-012 | 10 Mode H 地图入场 | Open / L1+L2 算术，待 L3 |
| CR-2026-09-22-013 | 14、15 远征/放生收回 | Open / L1+L2 |
| CR-2026-09-22-014 | 部署链跨项 | Open / L2，目标限定当前 D 管线 |
| CR-2026-09-22-015 | 1 套装冷却 | Open / L2 |
| CR-2026-09-20-016 | 9 日报生产底图 | Reopened / L1+L2 |
| CR-2026-09-20-017 | 9 日报正文裁字 | Reopened / L1+L2 |
| CR-2026-09-20-019 | 14 旧在途彩宠翻牌 | Reopened / L2 |
| CR-2026-09-21-034 | 远征全流程奖励 | Open / 本轮补 L2 |
| CR-2026-09-22-016 | 16 远征菜单 | Open / L1 |
| CR-2026-09-22-017 | 远征展示暂停 | Open / L1，实操可达性待 L3 |
| CR-2026-09-21-038 | 验证门禁 | Open / 本轮重新 L2 |

本轮全量守卫 646 PASS / 1 FAIL / 0 KNOWN-RED；全部执行回归 51 PASS / 0 FAIL；Windows 原样正式脚本在 960 源码冻结副本编译成功，自动部署隔离到临时游戏目录。真实 D 目标校验失败（13 缺包，59 不同），未修复或部署它。L3 为 0。初始环境失败、本轮命令和探针证据均保留在 Build/audit-20260922-manual/ 及两个专项审查目录。新增坏行为探针的 PASS 仅表示缺陷复现。


<!-- MANUAL 17 FIXED 2026-09-22 -->
