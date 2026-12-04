来源：`FIX_TRACKER.md`；归档区间 2026-11，原节正文保持逐字不变。

## 2026-11-19 v2.6.0 发版收口（COMPAT；L1/L2/L3）

- **内容**：26da41b4 加入 6–8 档收集品陈列柜与地面特效（`CollectibleShowcaseFx.cs`），收集品页与 v2.6.0 更新日志按「点登记才登记、关上只退回」改写并补齐陈列柜、格框、特效、近战体力下调、图标重画与焚天龙皇射击声；5d6dd583 改写实机清单 `M_COLLECTIBLES_03`。
- **验证**：全量守卫 777 PASS；全量执行回归首跑 166/170，配游戏程序集环境变量后 `AuditCombatSeptember`、`SkyIslandCombatRuntime` PASS，`NpcAuditFixes` 另修（见下条），`FieldAdventureVisuals` 因作者工程被另一 Unity 实例占用未跑成；Wiki 构建通过；工坊简介 a.md 7675、b.md 7671 字节（b.md 原本超 121，压缩英文玩法细节）。owner 2026-11-19 回复已完成实机验收（`M_COLLECTIBLES_01`–`08`）并换回正式构建；游戏目录 DLL 与 `Build/BossRush.dll` SHA-256 一致（`4816af54dbda7ca1…`），`info.ini` 2.6.0 一致。

## 2026-11-19 执行回归 NpcAuditFixes 恢复（SAFE；L2）

- **起因**：v2.5.0（f97177e7a，2026-11-13）删掉了 `tests/fixtures/SkyIslandDialogue/Stubs.cs` 里的 UniTask 替身；`NpcAuditFixes/run.py` 一直截取那份文件 `namespace UnityEngine` 之前的一段当异步宿主，于是 Transactions 组从那天起编不过（CS0246 找不到 `Cysharp` / `UniTask<>`），全量回归恒红一项。生产代码无关。
- **改动**：替身原样搬进本夹具自带的 `tests/fixtures/NpcAuditFixes/AsyncHost.cs`（内容取自 f97177e7a 之前那份），`run.py` 改读它，不再跨夹具借用；README 的「net10 要临时改 net8」过期说明同步改掉。
- **验证**：`NpcAuditFixes` 5 组全绿（Affinity 44、Daily 12、Presentation 11、Transactions 22、Reforge 21）。反向探针：把替身 `UniTaskBuilder<T>.SetResult` 改成写默认值，Transactions 转红（「stable identity removes exactly the delivered record」），按字节还原（SHA-256 前缀 `1262bf00d4423fd6` 一致）后转绿。

## 2026-11-19 主角枪械暴击率加成改为爆头伤害（COMPAT；L1/L2/L3，已部署，owner 2026-11-19 实机确认）

- **起因**：owner 提醒「这游戏只有爆头才有暴击伤害」。官方 `ItemAgent_Gun.cs:1459-1463` 按 `CritRate × (1 + GunCritRateGain + 子弹加成)` 算完暴击率后，只要持枪的是主角，就改成 `AimingEnemyHead ? 1 : 0`。挂在主角身上的 `GunCritRateGain` 因此完全无效。近战暴击率 `MeleeCritRateGain` 官方没有改写，照常有效。
- **改动**（枪械那一半一律换成爆头伤害 `GunCritDamageGain`，基础值 0，用 Add；近战部分不动）：
  - 词缀鹰目：4 / 7 / 11% 的数值不变。文案改为「近战暴击率与爆头伤害各 +{0}」。词缀 id 与存档 KV 都没变。
  - 变异百步穿杨：改成「爆头伤害 +25%，枪械散射 -15%」。原来的「爆头伤害 +30%」只会是致命一击（暴伤 +50%）的弱化版，所以换成准头加爆头的组合，和致命一击、稳定瞄准（散射 -30%）各有分工。
  - 变异幸运星：改为「近战暴击率与爆头伤害各 +20%」。
  - 丧尸暴击专注：常量 `ZombieModeStatNames.GunCritRateGain` 改为 `GunCritDamageGain`。文案改为「爆头伤害 +15%，最多45%」，代价不变。
  - 收藏册竞技场系列已在上一条改过。
- **不动的**：
  - 鸭王杯机器人（`ModeHRuntimeModule_PreparedLoadouts.cs`）、宠物、天空岛和沙暴冠军的敌人。这些不是主角，官方的改写碰不到它们。
  - 武器自身的 `CritRate` 属性。和官方枪一样照常显示。
  - 焚天龙铳的自定义弹道（`DragonKingBossGunRuntime_ProjectilesAndPatches.cs:649-656`）：主角不瞄头时保留身体暴击，和官方不同。owner 拍板保留，作为这把枪的特色，代码处已加注释说明不要「修正」。
- **守卫**：
  - 新增 `tests/PlayerGunCritRateBonusGuard.py`：生产代码剥注释后出现 `"GunCritRateGain"` 字面量就判红，只放行作用于非主角的白名单；这几处已改的玩家加成必须继续用 `GunCritDamageGain`。
  - `ZombieModeRewardStatNameGuard`、`ZombieModeRewardPlainTextGuard` 同步到新属性名和新文案。
  - 反向验证：改回旧属性名、旧文案共 6 处，全部转红，按字节还原后哈希一致。
- **验证**：Windows 正式编译通过并部署。`Build/` 与游戏目录 `BossRush.dll` 的 SHA-256 都是 `4a5a7dbad24a137276289e6948a134d53b4b580a1293c3b0509a440c36bf85ad`，没有 Dev 标识。repowiki 词缀锻造页已同步。Wiki 三处文字（鹰目、百步穿杨、幸运星，中英各一）已交给 Wiki 会话，要等它改完再部署一次。
- **回归与台账**：
  - 回归：AffixCombat、ZombieModeRewardRuntime、IntegrationThirdReviewFixes、ZombieModeHostOwners、ZombieModeSafeZoneRuntime、ZombieModeWaveRuntime、CollectibleLoot 共 7 组，全部 PASS；
  - 守卫：changed-only 483 个，全部 PASS；
  - 台账：本条写完后超过 1500 行，把 2026-10-07 的 4 节原样移到 `archive/FIX_TRACKER_2026-10.md`，块 SHA-256 `c2127adc…04a2`，正文留了索引。
- **Wiki 与再部署**（同日稍后）：
  - Wiki 会话 `local_73a5bbd6` 改完了两批 Wiki，中英都有：收藏册的奖金、加成、剪影措辞和新件优先，以及鹰目、百步穿杨、幸运星和 v2.6.0 更新日志；站点构建通过。
  - 本会话逐条核对过文字。随后重新正式构建并部署：`Build/` 与游戏目录 DLL 均为 `9f99ee1e83a8fc8baf6fa0bb3dc5a1e182097d78100387a5bdcf10913eda0d80`，取代本条与下一条记的旧哈希；WikiContent 277 个文件和游戏目录逐字节一致；没有 Dev 标识。
- **待实机**：
  - 带鹰目或变异「百步穿杨 / 幸运星」爆头，伤害数字应明显高于不带时；打身体不暴击，和原来一样。
  - 丧尸模式拿「暴击专注」后，爆头伤害随层数上升。

## 2026-11-19 收集品与收藏册审核七条全修（COMPAT；L1/L2/L3，已部署，owner 2026-11-19 实机确认）

owner 看过审核清单后说「全部修复」，修的是 CR-2026-11-19-001～007，审核报告见 `docs/reports/reviews/2026-11-19-收集品与收藏册审核.md`。仍未提交。

- **001 光晕**：两处 `ConfigureItem` 按档次写 `DisplayQuality`（`CollectibleTuning.DisplayQualityOf`，1–8 档对应官方 White…Q8），不再沿用克隆源的红光晕。
- **002 登记事务**：新增纯函数 `CollectionRegistration.Apply`，先写存档，写成功才逐个 try 跑后续三步：发奖金、提示、刷新杰夫任务。一旦提交，物品必定收走。
- **003 部署**：关游戏后重跑正式构建并部署。`Build/` 与游戏目录 `BossRush.dll` 的 SHA-256 都是 `c2f65247bdd6b634d854194e8517b30c8cb82c7e61ee93abb05ae5beaefc1b6a`，按字节查不到 Dev 标识，81 个资源包 SHA-256 校验通过。
- **004 售货机**：`TryInjectIntoShop` 改为「现在卖不卖」，刚挂上或本来就在都算；`TickShop` 真挂上才收工，否则每 2 秒再试。
- **005 文案文档**：
  - 挖沙船船铃的英文改用 "The Dredge Boss"，道岔扳手改 "driver's cab"；
  - 杰夫按册子实际去处说话（背包 / 仓库 / 去售货机拿）；
  - ID 表表头范围改到 500219，补了 11-19 的变更记录；
  - 英文工坊简介 `b.md` 补上功能条目，现在 7675 字节。
  - Wiki 的措辞、奖金与加成数字已发给 Wiki 会话（`local_73a5bbd6`）去改，本会话没碰 `WikiContent/`、`wiki-site/`。
- **006 测试**：
  - TidegateCargo 新增 `CollectibleHook`：淹着不交、首开交一次、重开不交，水下上限 4、陆地 8；
  - LastShiftCargoRuntime 断言封签柜、铅封侧柜不交；
  - CollectibleLoot 新增登记事务故障注入、新件优先、显示品质、奖金不低于卖价四组断言。
- **007 平衡**（owner 授权，按好玩优先定）：
  - 集齐奖金不低于整套卖价：地图系列 2 万 → 3 万，全图系列 6 万 → 15 万，全集大奖 50 万不变；
  - 新件优先：抽中品质后，一半机会只在还没登记的件里挑。出现率、品质分布和 7、8 档每箱概率都不变；凑齐全图系列的中位数从约 400 件降到约 250 件，地图系列从 32 件降到 28 件；
  - 主角枪械只有爆头才算暴击（官方 `ItemAgent_Gun.cs:1460-1463` 对主角改成瞄头 = 1、否则 = 0），所以竞技场系列的加成从「枪械暴击率 +1%」改为「爆头伤害 +5%」（`GunCritDamageGain`）。
- **线索加固**：
  - 官方开箱判定另按箱子所在场景排除 Mod 图（`buildIndex < 0`），不再依赖活动场景；
  - 登记容器根对象 DontDestroyOnLoad，容器开着时一开始读条就先登记、退回；
  - 过图时收起收藏册（口径同图鉴）。
- **验证**：
  - 回归：CollectibleLoot（2,482,008 条断言）、TidegateCargo、LastShiftCargoRuntime 都通过；
  - 守卫：`CollectiblesCatalogGuard` 同步到新结构。反向验证改坏 8 处（显示品质、售货机置位、DDOL、Apply 的 try、全图奖金、新件优先、编组站排除、潮闸水下上限），全部转红，按字节还原后哈希一致；
  - Windows 正式编译通过。
- **待实机**：`M_COLLECTIBLES_01`～`05` 已补光晕颜色、奖金 30,000、背包满时送册的预期。
- **后续**：词缀锻造、变异词条、丧尸模式里同样无效的枪械暴击率，已在上一条「主角枪械暴击率加成改为爆头伤害」里改完。

## 2026-11-13 v2.5.0 发版：末班编组站快节奏改版、每班一场仗、审查六条与卡口站位（COMPAT；L2，部分 L3）

- **改版**（owner「做成快节奏的多趟火车的激战……每个有宝箱的地方都有激战……小队长……」）：一班 118 秒；第 8 班末班车尾梯是跟车走的撤离口，出站后 `YardClosed` 封站；车头撞押运；每班可签一柜（续签 4/5 件、Q5 随柜数升）；加价台逐班抽、进站揭晓；守货岗 12 处与三种小队长（`LastShiftLeaders.cs`）。追加「每班一场仗」：列车押运每班 3–5 人、另记一本账，来车给那一侧打光的守货岗补岗。
- **独立审查六条全修**：守货岗成员不走 25–75 m 刷怪环（只要求 ≥ 18 m）、卡口有开张上限、一个都没刷成不算打光；关着的会动出口补注销官方地图标记；押运班长压上来改整队叫醒；末班车走后尾梯锚点回站界外；一班车一人只撞一次；末班多放那人有座位、封站后不给拉铃；Dev 演练改推后末班、不回拨班号。
- **实机日志（owner 11-13 一局，旧一版）**：续签与收回、车尾送人、车挡 / 压上来 / 推车误伤都跑了；北公路卡口四个站位压在北跨线桥中间楼梯实心台阶里、整处没开——圈心挪到 (4.5, -46)，`LastShiftSquadPlacementPropertyTest` 加楼梯 / 坡道判据，原坐标反向转红。
- **验证**：全量守卫 768 PASS；全量执行回归 169 项：首跑 164 PASS，配上游戏程序集环境变量后 `AuditCombatSeptember`、`SkyIslandCombatRuntime` PASS，`TidegateWater` 夹具补链同日新增的 `TidegateBuildingCollision.cs` 与两处 Unity 替身后 PASS；仍红两项与本版无关——`FieldAdventureVisuals`（本机 Unity 无许可证）、`NpcAuditFixes`（夹具缺 UniTask 替身，18 个生产输入均未改动，HEAD 即红，待单独修）。正式 + Dev Windows 真编译通过（仅既有 Mode H 两条 CS0649），游戏目录 DLL 与 `info.ini` 哈希一致。每班一场仗与卡口新位置未实机（L2），实测清单 `M_LASTSHIFT_10`。
- **发版**：`info.ini` 2.5.0；WikiContent `changelog__v2_5_0` 中英、总览与目录；工坊 `a.md` / `b.md` 换 v2.5.0（7553 / 7699 字节）。宣发片录制计划 `docs/guides/trailer-kit/lastshift/实机视频计划.md`。

## 2026-11-13 仓库入口、官方对话与重进修复（COMPAT / SAFE；L3 待验）

- **CR-012**：入口原包零碰撞，补桌/站牌/接驳车与剪票钳分件；末班补五处门框、两宽柱脚、四药箱。潮闸按真实部件补 279 代理，11 个邻近交互可达、27 个既有门洞净空保留。作者脚本不再按高度或交互 marker 重叠删硬体，新旧包碰撞幂等复用，停用根装配不误建重复体。
- **CR-013**：余响聊天、交票、登车与收尾接真实官方 Actor / DialogueUI 和共享 DialogueManager。只当前 owner 消费 Esc，选择前取消无交物/登车，已确认登车的提交后结果页关闭沿用既定流程；切图单独取消。未读完回应不提前记已告知，语言刷新现有 M 图标记。
- **CR-014**：入口按真实 Scene handle 与有效状态重建；余响在角色刚创建、尚待配装时就归入口，旧任务只清自己的对象，销毁后的 actor 缓存也移除。每趟保留剪票处标记。旧日志证实第二次创建过，用户现场后来不可见的唯一根因未证实，仍须连续往返复验。
- **验证**：全量 768 PASS；四组生产执行回归通过，入口 51 断言、共享对话 42 断言；故障注入按预期转红/还原；Windows 原 bat 正式+Dev 真编译通过，1357 源码输入与工作区一致，29 个 Dev 标识分别全无/全有。未做 L3、不声明性能无回归。
- **交付**：正式 `33a3abfc8a6074a0cea65cfdd97b3c4a5e8c4ff4d4a22ae0116d9ddd0dfbb203`，Dev `0981f5a0abcfbec9d1d829d95146adb0f31f99f34c449a89bda18204166eef3b`，位于 `Build/warehouse-entry-20261113/`。真实游戏安装件仍为 `8fe6e102f9fd5fd501d52446b5122e1620e8706059877149aab1df6089672a15`，权限外未部署。场景包保持上一轮修复哈希，未完整重打 Blender/Unity。
- **规范与边界**：根/子系统规则、官方复用规范、新图教程、NPC 手册、contracts、两图知识库和人工覆盖已更新；禁止复制旧“矮硬物免碰撞”与自绘 NPC 全文确认框方案。未启动游戏、未读写存档、未提交；私有同步未运行。详见 [本批报告](docs/reports/testing/仓库入口_2026-11-13_实体对话与重进.md)。

## 2026-11-13 后续实机地面与曝光反馈（COMPAT / SAFE；新画面待 L3）

- **现场口径**：owner 回传 `BossRushValidation_20261113_045031_241`：末班演练 11 PASS / 0 FAIL，COVERAGE 的 387/211 为全项目未通过/未运行及人工待测，不是本图错误数量。原生补光 READY 证实路径，但人物过亮和地面污迹仍为视觉不合格。零性能基线不用于前后对比。
- **CR-010**：确认官方 SodaPointLight 为加法混合，四盏暖 HDR 灯重叠过强；两图共同改中性 191/255 色、Hardness .5 / FallOff 1.5，覆盖范围保留、后备普通灯强度减半。13 场景含房形和上身叠加峰值，放大灯体积负向命中并按字节还原。
- **CR-011**：污迹定位到作者四组 worn ground 贴花及 atlas 中深色椭圆/飞溅画笔；精确取消，生产源和实包配套，保留正常铺面结构、轨道/道砟与投影。专用资源检查和恢复路径见后续报告及 ArtSource README。
- **天气诊断**：原版仓库配置与官方相机链完整，未确认重复主光/错误 Volume。保留官方天气和 fog 阈值；两图 F3 装配在搬人前只读记录天气/时段、真实太阳与绑定、环境色、相机雾及房间灯值。缺现场参数不把灰雾归为阴天。生产日照夹具 10 场景、诊断偷换来源的负向通过。
- **验证与交付**：Windows 原 bat 正式/Dev 两版真编译通过，7 组相关执行回归通过，29 个 Dev 标识正式全无/Dev 全有。新正式 DLL `924d783cc9071b257a45392207d531dde3c3f0fd3873ecf1183ca370cf462992`，Dev `05a0bb31a5897d19607c606eec06052eeaa927765e2ce8282d76df27ae472535`；文件在 `Build/lastshift-visual-feedback-20261113/`，未覆盖真实游戏目录。最终资源与守卫结果见 [后续报告](docs/reports/testing/末班编组站_2026-11-13_地面与光照反馈.md)。
- **最终核验**：全量 766 PASS / 0 NEW-FAIL / 0 KNOWN-RED；末班资源包 `6d78eaf76b85d2f104c6f90fcfd9bbae85837e4965f8f197aae47ed4010aba27`，四个 Mesh + 一张 atlas 改动、其余 5466 对象字节一致，旧包/旧PNG/旧FBX独立反向、幂等及原备份重放均通过。编译输入与工作区零差异，20 文档 280 链接存在。实际安装 DLL 仍 D94B…，未把工程修复称为已部署。
- **规范**：官方复用/渲染规范、new-map 验收指南、contracts、SkyIsland 规则、两图知识库与人工覆盖项同步。当前图不算本批新外观通过；按报告到相同地面与司机室复测，并用新增日志确定实际天气/雾。未启动游戏、未读取或修改玩家存档、未提交；私有同步目录不可写，本批未同步。


## 2026-11-13 双地图官方复用及制作规范（COMPAT / WIRE+；L1/L2 完成，未部署 / L3 待验）

- **代码**：两图共享原生主光与 SodaPointLight，潮闸在基地户外卸载前捕获资源；官方驱动天气、自研材质只镜像。补近脚地面选择、末班两处原生浅水、带入钢印实例和奖励事务、潮闸手轮预留/关键库存核验/涨潮 LootView 与原生状态回写复位，以及官方出口标记与语言刷新。
- **资源**：潮闸实际外露共面修复覆盖 13 节点（8 Mesh / 5 marker Transform），只改已确认视觉层，非目标对象字节一致；最终静态水平扫描外露代表样本为零。作者源未重打，后续重建须按 ArtSource/Tidegate/README.md 重跑定点工具与实包核验。末班去草与透明/分层修复保持。
- **文档**：新官方复用规范，更新 new-map 各阶段、渲染规范、旧教程、物品接线、contracts、SkyIsland 规则与两图知识库；纠正新品默认进叮当/售货机的旧建议。官方原有能力、地图适配职责、资源所有权、交易时序、反向测试与 L3 条件分列。
- **验证**：全量 765 PASS；19 组相关执行回归 PASS；新增库存/原生状态/手轮提交三种生产变异及四项守卫变异命中预期并恢复。正式 / Dev Windows 真编译成功，1356 构建输入哈希一致，正式 51 个演练标识全无、Dev 全有。潮闸 shader、23 室内区几何及反向通过；19 份文档 275 条本地链接核验通过。详见 [本批报告](docs/reports/reviews/2026-11-13-双地图官方复用与制作规范复核.md)。
- **正式产物**：`Build/BossRush.dll` = `16249c1bbba2cf0317848d67d7170f364ef38bdfb00d79cdd8cbffcb44fee014`；潮闸包 = `a268a5f65fe40ed7896b5abae5756e0b00e1b81565da03a827a28b6260bf245c`；末班包 = `499a15401868d7f308de998391723e1e31fa21921e7f915a6e4a31df8904e699`。
- **边界**：安装目录、原 Unity 工程与私有同步 Git 目录不在可写范围；未部署、未执行私有同步、未启动游戏/访问存档、未提交。精确晴天 profile 缺失时有官方同时段后备与警告；室内实际亮度、天气观感、开窗瞬态与帧耗仍需报告中的 L3 操作验收。

## 2026-11-07 潮闸镇室内切顶与水下品质概率（COMPAT；L1/L2，L3 待复测）

对应复开的 `CR-2026-11-07-007` 与新增 `012`。owner 新图证实上一轮只隐藏瓦面仍留下高层外墙与太阳能设备。本轮按官方实际 Fade 分组包含上层外墙/设备的事实，重新划分全部 23 栋建筑：隐藏上部外壳及附着物，结构保留到本图设计的 0.9 m，地板与完整家具按语义保留；入室限定本栋，室外与邻屋完整。作者民居、五金店预览已目检；实际包逐面、面积/材质及反向验证通过，10 组栏杆碰撞逐值保持。

水下以 owner 明确的 Quality ≥ 5 为高档阈值；每趟 80% 分配一件 Q5–6 随机奖，其余水下随机物资最高 Q4，船长柜、金库与滩涂货单共用预算。固定怀表按 owner 确认继续保留并豁免统计。10,000 个生产抽签种子命中 80.05%；2,048 趟实际建箱命中 80.18%，每趟最多一件，基础标价 −53.75%、格数不变。陆地无货单 256 种子及含货单 64 种子逐件指纹与旧生产一致；货单在旧路线抽签结束后独立调整水下货，避免共享随机流带动陆地变化。

全量守卫 757 PASS，潮闸镇隔离回归 12 PASS，Windows Dev/正式真编译通过，正式版已部署并核对 DLL/地图哈希。覆盖包和预览在 `Build/TidegateRound5/`；完整证据见 `docs/reports/testing/潮闸镇_2026-11-07_室内切顶与水下红品概率.md`。本轮未启动游戏、未读写存档；建筑 renderer 增加 41 个，新版帧时间与最终视野仍待 L3，不关闭原性能待验证项。

## 2026-11-07 潮闸镇建筑、通行与第三份实机反馈（COMPAT / WIRE+；L1/L2，新版 L3 待复测）

对应 `CR-2026-11-07-007` 至 `011`。屋顶改为脚点进入本栋才调用官方 `ShadowOnly`，资源端分离真实屋顶；取消室外视线裁切与墙体虚化。桥头增加实际可见引坡和连续碰撞面，地形在甲板下让位，实际栏杆网格生成实体碰撞。游泳翻滚在官方动作入口拒绝，翻滚入水时终止并清冲量。

人形全部优先用官方 Scav；11 类岗位外观与双语名，猎犬保留普通狼。实际常驻 27→31（+14.8%），海堤增援另计。官方目录 256 种子×78箱：基础标价均值 +5.91%，普通街区 +5.74%；埋货与沉船单点抽样分别 +8.77% / +8.90%。容量与品质上下限不动。

最新报告 `20261107_024811_443` 为 16 PASS、2 FAIL、2 WARN，码头/镇区 P95 105.75/134.91 ms。消融中远处角色停用收益明显，新增 55/65 m 滞回、0.35 秒节拍的整角色挂起；返回保留同一血量与装备，死亡不重刷。战斗/调查、淘沙帮、海堤增援与 Boss 保持运行；灯塔先唤醒再发声。性能窗口补充挂起数；新版 P95 尚未取得，不宣称已达标。

首轮全量守卫 757 PASS、最终相关守卫 109 PASS、潮闸镇执行回归 12 PASS；隔离反向验证覆盖屋顶范围、专名/装备/密度、滞回/旧路径/死亡/游泳门。Windows Dev/正式编译、实际包屋顶逐面与着色器验证通过；四路线 574 个通行采样及 10 组栏杆双侧物理射线通过。正式版已部署并核对 DLL 和地图 SHA-256；`Build/TidegateRound4/` 留有 Dev/正式覆盖包。最终资源与部署记录见 `docs/reports/testing/潮闸镇_2026-11-07_建筑桥梁敌人与性能修复.md`。本次不改 TypeID 或存档 schema，未启动游戏或读写玩家存档。

## 2026-11-07 潮闸镇第二份实机报告修复（COMPAT；L1/L2，L3 待复测）

对应 `CODE_REVIEW_FINDINGS.md` 的 `CR-2026-11-07-001` 至 `006`。实机报告 `BossRushValidation_20261106_154008_887`（Dev MVID `c7f3c516`，即游戏目录 17:38 的 Dev 构建，潮闸镇代码与 `b64628aa` 相同）：12 PASS、3 FAIL、2 WARN。存档键、schema、TypeID 均未变。

- **001 演练误报**：领班柜拿钥匙前故意关着，四相判据只按淹没判断。改为纯判据 `TidegateDrillLootStateOk`（淹没与水深一致、没淹也没锁才可交互、埋货模型随淹没显隐），埋货按 0.12 m 泥面口径。新增 `TIDE_DRILL_SHIFT_KEY_LEAD`：到场上锁 → 走生产取钥匙一步 → 开锁、金圈、目标行 → 还原重锁；响铊测深只指未搜埋货。
- **002 卷走观测不到**：官方寻路会把人拉回可走面，演练瞬移一次留不住（`left_deep=True`、`deep_s=0`）。改为 Dev 钩子在生产 `TickTide` 查水深前把一名淘沙帮按在深水点上，由生产规则自己卷走；用例 finally 与还原都释放。
- **003 开闸增援被白白卷走**：开闸后泻湖跟着外海涨落，增援等泻湖涨过 −0.9 m 才撤，金库地面先淹（实机 `TidegateExtraSpawn_28`）。增援去金库改为同时要求淘沙帮的「下滩」窗口（涨潮前 20 秒撤）。卷走规则本身不变：增援也是淘沙帮。
- **004 箱子又公式化**：同一趟 7 只渔篓开头全是褐沙丁鱼，10 只工具柜 6 只是螺栓加螺母（写死的两套班次单）。改为工具柜 / 渔篓 / 药柜头两格按官方标签从同类别同品质带的小池加权不放回发牌，进图按标记名排序一次排好；渔篓只放 1–2 档小鱼。`TidegateTreasure` 256 种子全图：同类箱开头重复 2290/4841 → 0、对题率 84% → 100%、渔篓开头 42 种杂物 → 9 种小鱼都会出现；普通区箱均总标价 68,218 → 71,702（+5.1%），全图 367,565 → 378,893（+3.1%），单件价值上限未改。
- **005 精品撞车**：所长柜与船长柜同趟开出同一件 12009。同一趟的精品（含惊喜格与沙老大私货）去重，最多重抽 6 次；两柜共享 6 档以上物品的局 18/256 → 2/256（剩下的是金库随机格偶合）。
- **006 响铊重复与沙老大辨识**：带着响铊再打倒沙老大，尸体换成一件品质 5–6 私货（`TidegateLoot.RollBossSpare`，目录缺货仍给响铊）；模型放大 1.2 倍与同底模的风猎看守区分；血量 1000 取天空岛头目保底，理由写进代码（离线拿不到官方武器伤害，击杀用时待 `M_TIDEGATE_12` 实测）。轮班钥匙拿到后 HUD 目标行与 M 图金圈指向领班柜，开柜后撤掉。
- **性能（未修）**：码头 / 老镇 P95 58.90 / 61.50 ms，基线 29.56 ms（场上 12 名）→ 窗口时 26–27 名、批次 567 → 约 900；显卡约 7 ms、等待显示 0、潮闸镇 owner 合计 < 0.2 ms、官方 AI Update 加行为树 < 1 ms；渲染线程 / 物理 / 脚本更新 / GC 计数在正式游戏进程中不可用。新增 `TIDE_PERF_ABLATION`：老镇同一站位依次关远处敌人、敌人 AI、敌人模型、全部敌人、建筑属性块、阴影、装饰、建筑，各 5 秒报 P95 与降幅，首尾全开看漂移，测完即恢复。拿到这份数据前不改人数、不削特效。
- **验证**：反向探针 5 处（钥匙金圈、成套发牌、精品去重、私货替换、锁柜判据）均转红并按字节还原；用旧版 `TidegateLoot` 跑新断言转红。相关守卫与 Windows Dev / 正式真编译通过（各两条既有 Mode H CS0649），正式 DLL 已部署并核对 SHA-256，23 个 Dev 标识正式版全无、Dev 版齐全。Dev 复测 DLL 在 `Build/TidegateRound3/`。未启动游戏、未读写存档。
- **另**：生成全彩赛璐璐信纸样张 `ArtSource/Tidegate/journal/samples/`（与现行三色版画风并排），未替换游戏内插画，待 owner 选。

## 2026-11-06 死亡广播逐订阅者隔离 + 丧尸 Boss 死亡兜底（COMPAT；L1/L2，L3 待验）

玩家反馈「末日丧尸第 10 波 Boss 不见了，卡关」→ owner「确保以后所有模式都不会出现类似问题，并且不会有性能问题」。根因（读码确认，玩家那局的具体抛异常者 UNVERIFIED，需 `Player.log`）：官方 `Health.Hurt` 致死时依次发 `OnDeadEvent` → `Health.OnDead` → `SetActive(false)` → `OnHurtEvent` → `Health.OnHurt`，全程无 try；前面的订阅者抛异常（击杀提示类 Mod 不判空攻击者，流血 / 毒区必抛）就截断后面的所有订阅者，而 `DestroyOnDelay` 已启动，尸体照常消失。丧尸 Boss 波只靠死亡回调扣 `CurrentWaveBossesRemaining`，于是永远不结束；10-16 只给宿命回响和标准竞技场补过轮询兜底。

- **全模式根治**：新增 `Patches/Combat/DeathBroadcastIsolationPatch.cs`，两个独立 transpiler 把 `Health.Hurt` 的 `OnDeadEvent` / `Health.OnDead` / `Health.OnHurt` 与 `CharacterMainControl.OnDead` 的 `BeforeCharacterSpawnLootOnDead` 原地换成逐订阅者 try/catch 的等价调用，顺序与参数不变，异常 5 秒节流记 `Debug.LogWarning`（带抛异常的程序集与方法名）。各模式订阅写法不用改，官方、第三方与本 Mod 订阅者一并受益，以后新写的死亡订阅自动受保护。不改伤害、准入与返回值；`OnHurtEvent` 每击都发，不做反射隔离。
- **性能**：静态多播按委托引用缓存调用列表，稳态零分配；`OnDeadEvent` 只在死亡时走一次反射（`PrepareInvoke` + 逐监听器 `Invoke(object[])`），每次死亡几个小对象；丧尸兜底 0.25 秒扫本波几只 Boss，战斗外 O(1) 早返。未实机采样，上述为静态预期。
- **丧尸 Boss 兜底**：`ZombieModeRuntimeModule_BossSilentDeathSweep.cs`，已死未结案的 Boss 走同一条死亡路由（`DeathSettled` 去重），已销毁或登记丢失的按本波扣除、注销、不发奖励箱，扣完推进本波结算。补丁因官方 IL 变化没装上时也能兜住。
- **守卫与回归**：新守卫 `DeathBroadcastIsolationGuard`（三个探针反向验证转红、按字节还原）；`ModeGSpawnTransactionGuard` 按精确路径 / 类名登记新 Hurt 补丁；新执行回归 `DeathBroadcastIsolation`（官方方法体 + 真实 Harmony，复现截断后验证隔离；现装 DLL 上 IL 各命中一次、真实 `UnityEvent` 逐监听器送达）；`ZombieModeWaveRuntime` 加第 10 波双 Boss 截断 / 销毁场景（83 场景 293 断言）。
- **验证**：全量守卫 755/755；Windows 正式编译 0 错误、2 条既有 CS0649（隔离 worktree，`GAME_PATH` 指 Managed 拷贝，游戏目录 DLL 哈希不变）；全量执行回归 152/152（首轮 150/2，两条红是未设 `GAME_PATH` / `BOSSRUSH_HARMONY_DLL` 的环境缺失，设好后 `AuditCombatSeptember`、`SkyIslandCombatRuntime` 单跑通过）。
- **L3 待验**：ZB-A 末日丧尸打到第 10 波，让 Boss 流血 / 毒死（装着击杀提示类 Mod 更好），Boss 倒下后 1 秒内本波不结算即不合格；`Player.log` 搜「订阅者抛异常，已隔离」核对抛异常者。WG-A 游戏加载日志出现「Health.Hurt 广播隔离只命中部分调用点」或「掉落广播隔离未命中」即补丁失配。

## 2026-11-06 潮闸镇五分钟体验复审（COMPAT / WIRE+）

室内按建筑占地隐藏上层并保留投影，码头首次试闸停在头顶，泄洪先教横游。沙老大固定参照原版 BALeader，专属掉落 500116 用于测深找埋货。普通箱按模型容量与班次配套出货，五金店钥匙开码头二号仓库领班柜。按同样的 256 个种子，整图箱货平均标价上升 2.1%，普通点单格率从 38.1% 降至 6.9%。六幅手记改用同一张水渍信纸定稿作参考编辑。旧基地空引用定位到 F3 直接加载子场景；旧栈无实例名，最强静态候选为基地移动厕所箱。没有足以解释旧 55 ms 的逐帧数据，暂维持人数组成，用新 Dev 分项核对。参见 `docs/reports/testing/潮闸镇_2026-11-06_有趣度差距表.md` 及 `潮闸镇_2026-11-06_实机清单09-14.md`。旧日志是旧版 L3；本轮是 L1/L2。

## 2026-11-06 潮闸镇高价值搜刮与装船货单（COMPAT）

高价值地点提升已有的一格，所长与船长柜保底品质 6、可出售，不出跨图门票。普通民居与码头杂箱的对照点掉落不变。三个地区每局最多出两张封签，第一次成功开封才决定留下哪批，弃选点保留原货；重开无重复奖励。出击种子独立，日志可定位具体一局。使用本机 1,569 件官方物品目录，9 个代表点各跑 2,048 个种子；所长与船长精品分别抽到 10 种。48 趟真实目录货单均有两处可选。高品质误降与跨图票证误入均做了可转红的复现。数据与新版实机步骤见 `docs/reports/testing/潮闸镇_2026-11-06_高价值搜刮与装船货单.md` 的 `M_TIDEGATE_11`、`M_TIDEGATE_14`。L1/L2，未取得新版 L3。

## 2026-11-06 潮闸镇路线、密度与工业危险（COMPAT / WIRE+）

M 图按真实撤离状态更新；轻装能在涨退潮抓缆，货单提供可跳过的当趟目标，四页日志按线索串联。镇港由单哨改为首哨加错峰巡逻同伴，常规点最高 27 名、海堤另 3 名；普通狼、固定射手和有限投掷手替换原阵容名额，灯塔声源不替敌人锁定玩家。修正货单缺预制件时误报和海堤近身刷怪。实际吊机下的落货和泄洪中的吸水口为可绕开的一击致命环境事件；仅命中设施的主角在一次官方 Hurt 中按致死处理，避免同步回调导致双重死亡。场景位置、离线证据与实机步骤见 `docs/reports/testing/潮闸镇_2026-11-06_路线生态与危险设施.md`，`M_TIDEGATE_11`～`13`。未取得新版 L3，不据此宣称码头/镇街帧耗已解决。

## 2026-11-06 潮闸镇首轮实机反馈（COMPAT / WIRE+）

旧演练 `20261106_045339_716`：灯塔岬的岸哨进入深水，码头 / 老镇 P95 为 55.28 / 53.21 ms（基线 21.34 ms）；卷走 WARN 实际漏记了同行的另一名淘沙帮。新版调整区域守敌、干地落点、箱种与格数，取消自建 A* 对成功路径的逐条日志；演练记录真实卷走和站位、主线程 / 渲染 / GC 指标。闸伯移到距登筏感应点约 2 m 的岸道，竹筏与潮位站复用原版物品需求行。按视线裁切屋顶、M 图朝北沿岸淡出；六幅剧情插画只在阅读时加载。修前 L3、修后作者预览 / L2，实机帧耗与手感待新版复测。详见 `docs/reports/testing/潮闸镇_2026-11-06_实机反馈与复测.md`。

## 2026-11-06 潮闸镇新内容审核 001–010 全部修复（COMPAT / OPERATIONAL，L1/L2；L3 待验）

对应 `CODE_REVIEW_FINDINGS.md` 的 `CR-2026-11-06-001` 至 `010`。存档键、schema v1、TypeID 未变。

- **001 / 002 水体**：首次就给海、湖设置物理顶面；高度图一次读入，按与材质相同的纹素中心和 Clamp 插值，从 G > 0.5 的范围生成互不重叠的水盒。当前包的 427 个盒（246 海、181 湖）只挂在两个对象上，潮位变化只改相应父节点。实包 G 通道与夹具输入 109,461 像素逐个相等；95,789 项离线断言覆盖首帧、涨退潮、开闸、岸点和两地同时查询。
- **003 交还怀表 / 004 官方图鉴 / 008 专用槽清空**：交表、寄信、清空在物品变更和剧情同批进入缓存且剧情回读成功后才提交。缓存发布失败则撤销实物与事实；物理写盘失败保留完整新状态，由共享协调器重试。首次加载坏数据、未知版本或写故障时不增删官方笔记。清空只移除四类剧情物品，保留普通快递、容器内非目标子树、格位和变量。`TidegateStoryTransactions` 模拟独立刷盘、官方采集顺序、持续故障、漏收切槽、重载与重复清空。
- **005 灯塔 / 006 敌人验收 / 007 迟到增援**：新敌人在登记角色后才挂灯塔标记；演练分别核对守卫、Boss 和刷怪距离，缺样本记 WARN。取消时先注销增援槽，异步创建迟到也销毁角色与克隆预设。四相和提示用例在快进前给淘沙帮留出撤回时间。
- **009 缺失水体**：装配与四相均要求外海、泻湖两类水盒齐全，逐盒核对有限顶面；空集合、NaN、无穷或高度错误不能通过。
- **010 作者导出**：只接受本机允许的 Host 和严格同源 Origin；临时 HTTP 服务既能保真写入二进制，也会拒绝跨站写入、域名重绑定及越界路径，拒绝后合法文件字节不变。
- **反向验证**：副本中水体与灯塔 16 个守卫变异、6 个执行变异，F3 演练 7 个、剧情存储 7 个、导出服务 2 个探针均按预期转红，恢复原字节后通过。剧情事务最终 263 项断言包含回滚尚未完成时的宿主退出。
- **存储边界**：持续写不进剧情 key 时，已覆盖外部写盘和官方采集，保留完整旧态。如果官方资产缓存连旧值也持续无法恢复，本模块会保留回滚待办并停止自己的后续发布；共享 ES3 没有多键原子写，其他模块此时自行落盘仍可能保存部分状态。
- **验证**：最终全量守卫 **756/756**，相关执行回归 **16/16**。Windows Dev 与正式版均用 `compile_official.bat` 在游戏程序集副本上真编译；各有两条既有 Mode H CS0649，隔离部署 DLL 哈希一致，20 个 Dev 标识在正式版全无、Dev 版齐全。两包着色器、112 个低潮导航标记、7 个音效和 79 个部署资源包校验通过。完整日志与产物见 `Build/verification/tidegate-fixes-20261106/`。
- **L3 待验**：开发版专用测试槽按 `M_TIDEGATE_09` 跑 F3 完整演练，再按 `M_TIDEGATE_10` 复核低潮岸点与内湖、灯塔期间新敌标记和取消增援、交表/清空后立即重载；ENEMIES 若为 WARN 仍需补测。PhysX 接缝与帧耗尚未实测，未启动游戏或访问玩家存档。

## 2026-11-05 潮闸镇生产水准复审与全部修复（COMPAT / OPERATIONAL；L1/L2，L3 待验）

owner「审核最新代码与 3D 场景是否达到生产水准、UI 交互逻辑特效够不够精致」→「开始全部修复」。复审登记 `CODE_REVIEW_FINDINGS.md` 的 `CR-2026-11-05-017`～`028`，当日全部修复；没有新增存档字段、TypeID 或官方任务，没有改官方存档键。

- **P1 潮汐提示**：会话订阅 / 退订 `TidegateTide.PhaseChanged`，每相字幕（涨潮警示色 + 警报、高潮渡口汽笛）；纯规则 `TidegateTideRules.NoticeAt` 给低潮最后 15 秒涨潮警报、高潮最后 12 秒渡口要走，每轮各一次。
- **P2**：HUD 目标行只放按进度变化的引导、潮位与怀表倒计时移到小标行；可玩区四边运行时补墙层碰撞（海侧原墙顶面低于高潮水位），越界兜底按可玩区外 8 m；灯塔灯头与入夜手电进灯数组（自研着色器不吃延迟光源）；新增 `TidegateSounds` 与程序化音效 `tools/gen_tidegate_sfx.py`（海浪、浮标钟、警报、汽笛、阀门、大闸、灯塔）；地形着色器去平铺；读条里预热物资池与武器池（新发现 028）。
- **P3**：沉淀池静水波纹、水面接阴影、草地黄斑；被淹箱柜提示、缺手轮写进交互名、括号随语言、读信写不进存档的提示；地名到访半径与滞回；「带着怀表」三处按整棵物品树；剧情箱柜一张表并由导航检查脚本核对布局 `fixed`；沉船船长保险柜固定一件金库档值钱物；在建角色计数器；水厂与灯塔岬守卫精英档配枪；游泳时敌人发现距离减半。
- **台账**：`4f9a1642` 让 `LedgerSizeGuard` 转红（发现 027）；两本台账的已闭环节逐字归档（`CODE_REVIEW_FINDINGS` 13 节、`FIX_TRACKER` 6 节，新建 `archive/FIX_TRACKER_2026-10.md`），核对零丢失。
- **作者工程**（独立仓库，未提交）：`TidegateTerrain` / `TidegateWater` / `TidegateEnvironment` 三个着色器与构建器静水材质；`BuildAndExit` PASS，重打 `tidegate_raid` → **`fbee4ab5…1d07`**（51,044,931 字节，旧包 `dc3f558e…` 备份在会话 scratchpad）。竹筏包没重打。

**验证（L2）**：
- 全量守卫 **753 PASS / 0 NEW-FAIL / 0 KNOWN-RED**；`TidegateRaidGuard` 新增复审断言，**29 个变异全部转红**、红在预期那条，按字节还原（副本里做，工作区没动）。
- 执行回归 `TidegateTideRules` **95,337 条断言 PASS**（新增换相前提示每轮一次）；`SkyIslandSceneReferenceBridge`、`LegacyArenaEntry`、`PermanentDuckNpcDialogue` PASS。未跑全量执行回归（改动只在 `Tidegate/` 与工具）。
- `gen_tidegate_sfx.py --check` 七个文件 PASS；`build_tidegate_navigation.py --check` 通过且输出与原 `navigation.json` 同 sha（`c66c2a26…`），把布局里一只剧情箱柜改号后两个方向都报错。
- 判包 `verify_tidegate_bundle_shaders.py` 两包 PASS；`verify_unity_resource_release.py` **79 包 0 错误**；作者预览前后对比：码头、水厂裂纹不再按网格重复，沉淀池看着是水。
- Wiki 站点构建通过（只变两张潮闸镇页）。Windows 正式真编译成功（两条既有 Mode H CS0649），已部署：`BossRush.dll` **`CD006A90…7034`**，`tidegate_raid`、`tidegate_entry`、人工清单数据与 `Assets/Sounds/Tidegate` 按 SHA-256 与仓库一致。

**未验证（L3）**：没进游戏。人工清单 `M_TIDEGATE_08`（九项：提示与警报、目标行不闪、游不出边界、灯塔照地与手电、声音、被淹箱柜提示与交互名、地名、守卫与游泳隐蔽、竹筏明暗与帧时间）。音效没人耳试听；水面阴影、灯数组与手电近似灯在作者预览里看不到；帧时间未采样。私有仓库未同步（`Assets/Sounds/Tidegate`、新场景包、`ArtSource` 说明都是 local-only）。

## 2026-11-05 潮闸镇提交全面审查与全部修复（COMPAT；L1/L2，L3 待验）

owner「全部审核一遍，确保没问题把代码提交了」。对 `bea44008` 做三路独立只读审查，主会话逐条复核后登记 `CODE_REVIEW_FINDINGS.md` 的 `CR-2026-11-05-001`～`016` 并当日全部修复；8 条未证实线索只登记不修。没有新增存档字段、TypeID 或官方任务。

- **P1 丢信**：送过没读、信又哪儿都找不到时阿稳每个游戏日最多补寄一封；信不可出售。
- **P2**：在竹筏边结婚的闸伯交给婚姻接管并挪回主场景，不再随下水道一起卸掉；三个落在实心碰撞盒里的刷怪点先吸到本图导航可走面；撤离返航时「刷新基地环境光」改看会话是否已收尾（天空岛同一写法一并修，不是本提交引入）。
- **P3**：谢礼背包满了进仓库；图鉴镜像在存档读不了时保留原状态；契约补登存档键；Wiki 两处说法改正；箱子水退立刻放出；Boss 不卷走；撤离读条 HUD 文字兜底；导航只写变化的节点；泻湖放水跟游戏时间暂停；闸伯生成失败 30 秒后重试。
- **两条按「好玩优先」拍板的数值 / 体验口径**：潮汐怀表身上带着一块时金库不再放（仍是主线回报，挡住白拿第二块去卖）；不再给敌人常驻透视（沙老大的 40 m 锁定去掉、灯塔引怪限时 40 秒后还原官方原值），理由是官方 AI 在这个距离内无视视线锁定，常驻就是透视。

**验证（L2）**：
- `TidegateRaidGuard` 新增 22 条审查修复断言，22 个变异全部转红、按字节还原；全量守卫 **753 PASS / 0 NEW-FAIL / 0 KNOWN-RED**。
- 全量执行回归 **150 PASS / 0 FAIL**（这次没和 Unity 撞车，`FieldAdventureVisuals` 在聚合入口内通过）。
- Wiki 站点构建通过、导航 80 项检查通过，只变两张潮闸镇页面。
- Windows 正式真编译成功（两条既有 Mode H CS0649），已部署：`BossRush.dll` **`0F509D18…0E45`**（无 Dev 专属串、含 `LETTER_RESENT` / `ZHABO_HANDED_TO_MARRIAGE`），Wiki 页、人工清单数据与三个资源包按 SHA-256 一致。

**未验证（L3）**：人工清单 `M_TIDEGATE_03`（三个刷怪点的敌人不卡在车里）与 `M_TIDEGATE_07`（丢信补寄、婚后配偶不消失）已补看点；撤离回基地后看日志里是否出现返航刷新环境光（天空岛为 `[SkyIsland] 返航进基地光照`）。导航只写变化后的帧时间未采样。

## 2026-11-05 新地图「潮闸镇」接入游戏（COMPAT / SCHEMA+ / OPERATIONAL；L1/L2，L3 待验）

owner 拍板方向与竹筏入口后，从 three.js 原型 → Blender → 作者工程 Unity → 游戏侧接入一路做完。结构与行为见 `.qoder/repowiki/zh/content/游戏模式系统/潮闸镇独立出击地图.md`，设计与剧情见 `docs/design/tidegate-town/README.md`，作者资源见 `ArtSource/Tidegate/README.md`。

- **独立出击**：天空岛的官方加载状态机转译补丁抽成多图共用的 `Utilities/RaidScenes/ModRaidSceneBridge`（全仓只能装一份），天空岛只剩门面、常量不变；另有通用 `ModRaidLease` / `ModRaidOfficialContract`，天空岛自己的租约与合同还没迁。
- **玩法**（`Tidegate/`）：潮汐挂官方时钟、负重决定能否游泳（官方 Water 层 + `CanSwim`）、四处撤离、搜刮、刷怪（`SetTeam(Teams.wolf)` 与距离休眠解除照旧）、淘沙帮跟潮走、三阀一闸、灯塔光束与叫船、地图标签。
- **剧情与内容**（SCHEMA+）：阿稳快递湿包裹 → 闸伯的信 → 四页闸工日志 → 潮汐怀表交给闸伯；存档 `BossRush_Tidegate_Story_v1`（分槽 JSON），信与日志镜像进官方笔记图鉴；没有新增官方任务号。新物品 TypeID **500111–500115**（阀门手轮、潮汐怀表、防水袋、鸭蹼脚掌、闸伯的信），三处台账已更新，下一可用 500116。永久捏脸 NPC `tidegate_zhabo` 站在竹筏边，四段好感剧情，商店卖防水袋 / 鸭蹼脚掌。
- **入口**：基地地堡下水道北端「闸伯的竹筏」，读过信才出现；竹筏是作者工程的正式模型（小包 `Assets/arenas/tidegate_entry`），包缺失或着色器被剥光时整个入口不开，不拿几何体顶替。
- **顺带修复**：`SceneRuntimeGate.IsBaseHubSceneName` 曾把仓库区地下室当成基地下水道；正式版只从 `production_icons` 取图标，10-12 加的回火液图标一直没登记（正式版显示克隆源的图标），与五件新物品一起登记并重打包。
- **宣传片会话报的潮汐 bug（已修）**：潮位原先读当天时刻（每天归零），24 不是 4.5 的整数倍，午夜会从低潮 −1.5 m 一步跳回高潮 +0.45 m（滩涂上的人当场被淹、没有涨潮过程）。改为跨天连续的「官方天数 × 86300 + 当天秒数」（`TidegateTideRules.ElapsedHours`），潮汐运行时与淘沙帮撤回计时同改。代价是每天同一钟点的潮相往后挪约 1.5 小时，这正是潮汐怀表「看准涨落」的用处，所以保留 4.5 小时一轮。

**验证（L2）**：
- 全量守卫 **753 PASS / 0 NEW-FAIL / 0 KNOWN-RED**（潮汐修复前）；潮汐修复后 `--changed-only` **250 PASS**。`TidegateRaidGuard` 本轮新增竹筏模型五条、潮汐时钟三条，八条变异全部转红、按字节还原。
- 全量执行回归 **149 PASS / 1 FAIL**：唯一失败 `FieldAdventureVisuals` 超出聚合入口 600 秒（同时段 Unity 在打图标包），单独重跑 430 秒 **PASS**；未改 runner 时限。潮汐修复后 `TidegateTideRules` 重跑 **95327 条断言 PASS**；把跨天时钟改回只读当天时刻（两种变异）都转红。
- 图标包 `IconsBuild` `BUILD PASS sprites=357`；新旧包逐张比对只多 6 张、原 351 张一致。`production_icons` `f6c70956…22d6` → **`affc0cfd…8e5b`**（旧包备份在本会话 scratchpad）。资源发布校验 **79 包 0 错误**；`verify_tidegate_bundle_shaders.py` 两个包 PASS。
- Windows 正式真编译成功（只有两条既有 Mode H CS0649），已部署到 `D:\software\steam\...\Mods\BossRush`：`BossRush.dll` **`857497EE…D382`**（无 Dev 专属串），`tidegate_raid` `dc3f558e…`、`tidegate_entry` `b0e7e70e…`、`production_icons`、数据 JSON、图标与 Wiki 页按 SHA-256 与仓库一致。
- 作者工程（独立仓库）里 `Assets/Tidegate/`、`Assets/Editor/TidegateBuilder.cs` 与图标构建写入的 `Assets/ProductionIcons/` 七个新源图都未提交。

**未验证（L3）**：没进游戏。人工清单是 `Assets/Data/GameplayCoverage.json` 的 `M_TIDEGATE_01`～`07`；本轮补了竹筏外观、灯塔光束与五件物品图标三处不合格条件。竹筏站位、闸伯站位与井盖 / 钓鱼点的交互抢占都是离线读场景文件得出的，最需要实机看。宣传片成片在 `ArtSource/Tidegate/trailer/`（three.js 场景渲染，不是实录），未上传。

## 2026-11-17 潮闸镇背向门前区：门背对镜头时站到门前也收起本栋上部（COMPAT；L1/L2，L3 待 owner）

- **起因**（owner「玩家是俯视角，潮闸镇有些门是上面被建筑挡住了，导致玩家需要蹭门才知道在哪里有门」）：官方默认机位俯仰 55°、偏航 −30°，从东南往西北看，北墙、西墙整面背对镜头，门外紧贴墙那几米地也被楼体挡住。布局 27 扇门里 11 扇背向：海员旅馆西门、仓房、镇卫生所、民居 h10、杂货铺、镇区泵站两扇、三号仓库北门、潮位站、船舱、沉没的储蓄所。
- **做法**：`Common/World/RaidIndoorRoofs.cs` 加门前区（`AddDoorway` / `TryGetRoom`），收起哪一栋只有「脚点在屋里」和「脚点在登记的门前区」两个来源，屋里优先；官方 `OcclusionFadeObject` 按进出计数，改成只经 `faded` 一个字段成对调用。室内补光仍只认真正进屋。新文件 `Tidegate/TidegateDoorways.cs`（已登记编译清单）把布局门表写死，只给背向门登记；门前区沿墙是门洞两侧各 1.5 m，深度取「楼高 × 背向分 / tan 55°」与「回到墙面前横移出墙端」两个约束的小者再加 1 m（至少 2.5 m），楼高读本栋 Roof 渲染器的实际顶高。`TidegateSession` 在世界与图层建好后登记一次。不恢复 11-07 撤掉的全图视线裁切，邻楼与室外其余地方不变。
- **验证**：`TidegateIndoorRoofGuard` 改到新结构（8 条新断言逐条人为破坏转红、按字节还原）；新增 `TidegateDoorwayPropertyTest`（门表与布局逐项一致、背向恰是北西两面、光线步进复算门洞两边与中点的被挡带，门前区要盖住又不能多出 0.3 m 以上；自检三种篡改转红），登记 `EXTERNAL_ARTIFACT_GUARDS`。首版公式按无限长墙算，被光线步进查出窄楼深 2–3 m，改成闭式两约束。夹具 `LastShiftLightingRuntime` 的 `OcclusionFadeObject` 替身改成官方的计数语义，新增门前区用例（只收本栋、补光不亮、进出不重复计数、别栋门前区盖进屋时屋里优先、清理还原）；去掉 `OnLeave`、把门前区排到屋里前面两种变异都转红（`if (true)` 是等价变异，不算）。`LastShiftWorldRuntime` 回归 PASS。正式 Windows 构建通过（仅既有 Mode H 两条 CS0649），已部署，游戏目录 DLL 与 `Build/` 同为 `7DEA0897…D3F0`，Dev 标识缺席；资源 81 包 SHA 一致。
- **待实机**：覆盖表人工项 `M_TIDEGATE_DOOR`（逐扇走到门口、进门、退回、走开；日志「背向镜头的门前区 11 处」）。手感（门前区够不够大、收起会不会突兀）只有 L3 能定。
- **规则**：`SkyIsland/AGENTS.md` §6.1 第 15 条；新地图流程 02 §4.1 / §5、05 §3 / §15、06 §2、README 教训索引。

## 2026-11-13 官方室内补光与去装饰草（COMPAT / WIRE+；L1/L2，未部署 / 新画面待验）

owner 反馈室内角色仍暗，并询问从地下冒出的草是否来自官方旧地图。已直接读官方源码、真实仓库资产 / URP 配置 / 草插件 IL，并核对现场安装 DLL 与上一轮地图包一致。

- **官方补光**：替换旧四盏 2.4 强度普通点光为官方 `SodaPointLightMesh` + `ZeroPoint` 占位材质，走活动相机的 `SodaLight` 覆盖渲染。官方着色器从深度重建位置、读法线与 GBuffer 反照率；因此角色获得补光，自研 albedo=0 的环境不再叠亮。使用官方低硬度与近线性衰减，按三间房尺寸设置椭球；不调相机或全局渲染配置，不去掉屋顶阴影。
- **生命周期**：仓库卸载前捕获并用停用 DDOL 持有节点保留共享资源，入图世界检查之后绑定；只建本图灯体。离屋当帧关、换屋复用、失败 / 离场均清理，不销毁官方共享资源。只读当前 renderer 的 protected `rendererFeatures` 校验官方通道，缺资源 / feature / mask / shader 时明确记录一次回退。成功日志 `INDOOR_FILL_READY mode=SodaPointLight layer=15`。
- **草**：四组 `Connected yard / grass ribbons 0..3` 加 `Verges and drainage reeds` 是原型细节脚本自动装饰，三版包 Mesh 字节一致；根高 .06 / -.05 / -.04，容易露出地坪。与官方 TastyGrass 全局画质无关，未改全局设置。五个 MeshRenderer 各改一个 enabled 字节，其余 5466 个对象不变；源 `props` / `scatter` FBX 同步去掉这五个 leaf 对象且保留上一轮分层，其它模型 / 材质一致。原型取消五组草的输出但保留其他使用的随机序列；Blender 组装按准确名单过滤旧 GLB。工具 `tools/remove_lastshift_grass.py`、名单 `tools/lastshift_vegetation.py`，报告 `ArtSource/LastShiftYard/lastshift_raid_grass_report.json`。
- **闪烁判断**：没有证据支持“官方旧地图叠在下面”。原型大块透明度与共面层问题已有独立证明；草面近乎竖直，不将其当成先前地面平行重叠的根因。移除草后，两组已修共面三角与四透明地贴均再次通过读回，135 材质 / 4 pass 保持。
- **验证**：75 项相关守卫 PASS；4 组 LastShift 回归 PASS，新 `LastShiftLightingRuntime` 内部 8 场景及四项隔离反向验证通过；真实 Windows 正式编译通过（两条既有 Mode H CS0649），正式 DLL 不含 29 个 Dev 标识；5 个渲染器修改、非草原型输出等价、FBX 保留、判包与旧闪面样本复核通过。灯资源跨图与逻辑正确性是 L2，屏幕亮度 / 帧耗仍待 L3。
- **工程产物**：`Build/BossRush.dll` SHA-256 `bfd7ced29cfcd563bc014574b2eb25e1015153d84f3e83229afceab66b5fcec0`；`Assets/arenas/lastshift_raid` SHA-256 `499a15401868d7f308de998391723e1e31fa21921e7f915a6e4a31df8904e699`。备份 / 编译日志 `Build/lastshift-official-light-20261113/`。本次没有新 Unity 构建，未启动游戏、未读写存档、未提交。
- **部署**：当前会话可写范围仍不含游戏 / 原 Unity 工程，安装件未被本次替换。owner 本机在仓库根去掉 `BOSSRUSH_DEV_BUILD` 后运行 `compile_official.bat` 部署，再按 M_LASTSHIFT_03 / M_LASTSHIFT_READ 复验；后续 Unity 重建前先同步本目录更新后的 FBX。

## 2026-11-13 末班编组站验收缺陷修复（COMPAT；L1/L2 完成，未部署 / L3 待验）

owner 在独立验收后要求「全部修复」。`CR-2026-11-13-001/002` 的代码缺陷已关闭，最终实机画面及到岗时机保留人工验收，不把离线通过写成已生效。

- **地图**：移除 0.02 m² 单面 / 0.01 m² 交集阈值，改为只排除 1e-8 数值退化面并补空间分桶边界。`tools/rebuild_lastshift_fbx_layers.py` 重算 6 份 FBX 与实例 layers，坐标 / 索引 / RGB / UV 等逐项不变；原 .blend 未重新生成。Blender 启动失败、Unity 许可证 IPC 超时退出 199，因此改用 `tools/rebuild_lastshift_bundle_layers.py` 在既有合法场景包上只重排顶点 alpha。最终包 5471 个对象中 243 Mesh 更新，其余对象、未改场景 member、容器参数、类型树与依赖保持；11 个原无颜色通道的网格所用材质均 `_UseVertexColor=0 / _Decal=0`，新增白 RGB 不影响着色。两个原漏检样本 alpha 255/255 → 223/255、191/223；四磨损贴花几何 / RGBA / UV / 混合均不变；独立低位水平面扫描未检出原有可见同层重叠。判包 135 材质 / 4 pass（含 GBuffer）通过。报告 `ArtSource/LastShiftYard/lastshift_fbx_layer_report.json` 与 `lastshift_raid_layer_report.json`，本次不是 Unity 重构建。
- **角色补光**：保留每屋四个真点光，`LastShiftSession.Update` 先发布当帧室内脚点再执行 `lights.Tick`，消除进出门慢一帧；反向顺序探针转红并按字节恢复。
- **Boss**：首个可签收班次锁线后，在对应柜后 3.2 m 生成并预留人数名额；已出场时扳岔即提前换岗。停靠导航按车身加 0.65 m 净空封三角形，进出站仍整线封锁，形状变化取消过期路径；普通 / 重载缓存分开。实际导航包 1217 三角形 × 四种停车状态与独立几何判据无差异、跨台均可达。后续临近锁线换台时正常步行需要时间，不承诺瞬间到柜，最终到岗时机待 L3。
- **签收**：必须实装普通 8 / 加价 9 件，前两件 Q4 以上、其余 Q2–Q4，才开放并消耗签收。隐藏装柜、实物核验、整柜回滚、重入门控；缺货 / 创建失败 / 库存异常 / 中途关闭均保留签收机会。新 `LastShiftCargoRuntime` 链接生产路径，11 场景（含三班单各两档）通过；移除实物校验的隔离反向转红后按字节恢复。
- **验证**：全量守卫 764 PASS；LastShift 回归 3 PASS；正式 / Dev 原脚本 Windows 编译通过（仅既有 Mode H 两条 CS0649），1352 个编译源与快照逐字节一致；正式 29 个 Dev 标识全无、Dev 全有；Wiki 构建通过。旧台账一节逐字移入 2026-10 月归档，LedgerSizeGuard 恢复通过，待 L3 状态保留。
- **产物**：工程 `Build/BossRush.dll` 是正式版，SHA-256 `6b18f9c640a1f9f8928bd67ed7df6785c0e4c7e3941746354d2efb9ff4af4b97`；`Assets/arenas/lastshift_raid` 为修正版，SHA-256 `f2f169469c86f2de393bbc47adf9ff8b83ab7e8b08a6d6f8b4a5bf54143a49fe`。旧包 / FBX 在 `Build/lastshift-fix-before-artifacts/`，编译证据在 `Build/lastshift-fix-compile-20261113/`，地图可重算工具已入源码目录。
- **交付边界**：游戏与原 Unity 作者工程均不在当前会话可写范围，未覆盖安装件；只读核对游戏 DLL 仍为 `a18b36c0…7af06`、地图仍 `b1b6d708…bc86c`。owner 可在本机仓库根运行 `Remove-Item Env:BOSSRUSH_DEV_BUILD -ErrorAction SilentlyContinue; $env:BOSSRUSH_NO_PAUSE='1'; & "$PWD\compile_official.bat"` 部署正式版，按目标哈希核对后重新进图复测。未启动游戏、未读写存档、未提交。

## 2026-11-13 末班编组站第三轮独立验收初始记录（当时未闭环；后续修复见上节）

- `CR-2026-11-13-001` Open / P1：当前发布导航包在西线或东线占用期间均无法跨台，押运长却到锁线后才换岗，对侧已能签收。生产规则与发布包复算 L1/L2，详见 `CODE_REVIEW_FINDINGS.md`；不能按驻点坐标已改判定完成。
- `CR-2026-11-13-002` Open / P2：计划为 8/9 件、两件 Q4 以上，但部分装箱失败仍消耗签收；L1 条件路径，未证明正常现货短缺。
- 地图大地贴修复已在实际部署包，角色真实点光接线通过离线核查；很小的共面几何及最终闪烁 / 人物亮度留 L3，未把 owner 的旧问题截图当新版通过证据。
- 本轮实跑：`run_guards.py --changed-only` 59 PASS；LastShift 回归 2 PASS；隔离源码 / 游戏 Managed 副本的原正式脚本 Windows 编译通过（两条无关 ModeH CS0649 警告），构建快照与当前 1352 个源文件逐字节相同；未部署该隔离 DLL。作者 / 仓库 / 游戏 `lastshift_raid` SHA-256 一致 `b1b6d708…bc86c`。只补验收台账，不改玩法，不启动游戏、不读写玩家存档，不提交。

## 2026-11-13 末班编组站第三轮：还在闪、人身上没亮、押运长离签收太远、签收太少（COMPAT；L1/L2，L3 待 owner）

owner 实机（六张截图）：①地图上还是闪（截图里锯齿边的深绿 / 土黄 / 青灰大块）；②进屋后周围亮了，玩家身上没亮；③押运长离签收的地方太远，放到签收处；④签收奖励太少，起码 7、8 件，品质不用都好，保底几件好的。

- ①根因：截图里的大块是 three.js 的磨损地皮 `Connected yard / worn ground 0–3`（`yard-details.mjs` `stain`），原型是 `transparent` + `depthWrite:false` 的顶点 alpha 贴花（斑心 0.24–0.64、外圈 0）。第二轮共面分层把它们的顶点 alpha 改写成层号、Unity 按不透明画，成了实心色块，同一张网格里几百块斑在同一高度互相抢深度（约 4950 m²；第二轮只查不同对象之间，查不到）。`tools/build_lastshift_blend.py` 新增 `mark_vertex_alpha_decals`（材质 Alpha 直接接顶点色 ⇒ 贴花：保留原 alpha、不进分层、清单记 `decal`）；作者工程 `LastShiftBuilder` 给贴花建透明队列 3000、SrcAlpha / OneMinusSrcAlpha、不写深度、不投影的材质（清单丢了标记就构建失败），`LastShiftEnvironment.shader` 前向 pass 的 `Blend` / `ZWrite` 走材质属性、`_Decal` 时顶点 alpha 当不透明度。另外共面分层的单位从对象细到「对象 × 连通块」：同一张网格内部还有约 1461 m² 不透明重叠（镜头可见约 186 m²，「废弃短线」等），本次 9718 个节点、0–5 层、同层重叠 0。
- ②`LastShiftLighting`：人在司机室 / 维修棚 / 押运库时，除了灯数组，在四盏顶灯位置各放一盏真点光（不投影、强度 2.4、出屋当帧关、`Dispose` 销毁）。灯数组只有自研着色器读，官方材质的角色只吃真光源；自研着色器 albedo 为 0，真光源不会把屋里照第二遍。
- ③`LastShiftEnemies`：押运长不再站押运库前院，守在停靠那一台的铅封柜正背面 3.2 m（`ChiefPost`）；开局在道岔当前指向的那一台，每班车进站锁线后换到停靠那一台、车走了原地等下一班（`GuardCargo`，交火中交给官方行为树）；押运库那一岗改由普通押运员顶（`PostHeld` 去掉押运长特例）。余响提示「押运长守着那儿」改为「库门口有押运员守着」。
- ④`LastShiftLoot.PlanCargo`：一柜 8 件（加价台 9 件）：头格照旧 Q4 75% / Q5 25%（加价台各半）、第二格保底 Q4，按班单类别抽精品；其余按班单类别补 Q2–Q4（每高一档权重 ×0.6，同风险柜普通格）。箱子 12 格。签收提示改成「满满一柜，最上面压着……」。经济：每趟签收从 1 件精品变成 2 件精品 + 6–7 件杂货，owner 本次明确要求。
- 文档：Wiki 中英与站点副本、`GameplayCoverage.json` 人工项 M_LASTSHIFT_05 / 06、repowiki 末班编组站页、设计稿、`ArtSource/LastShiftYard/README.md`「第三轮」、`SkyIsland/AGENTS.md` §6.1 第 7 / 10 条、`docs/ai-docs-migration.md`。守卫 `LastShiftReadabilityPropertyTest` 加第三轮段（源码 + 组装 / 构建报告 `decals`），反向 9 处破坏全部转红并按字节还原。
- 验证：全量守卫 763 PASS；回归 LastShift 2 PASS；Blender 组装 `LASTSHIFT_BLEND_OK`；Unity 批处理 `[LastShiftBuilder] PASS`（日志里那一行 `Build Finished, Result: Failure.` 与以往成功的编组站 / 潮闸镇场景包构建相同）、判包 PASS；UnityPy 读包：4 个贴花材质队列 3000 / 混合 5、10 / ZWrite 0，其余 131 个默认队列，磨损地皮顶点 alpha 字节 0…163，「废弃短线」按块 0–3 层；Wiki 站点构建通过；正式编译 `Build succeeded!` 并部署，D 盘游戏目录 DLL `91455a14…`、`lastshift_raid` `b1b6d708…86c` 与仓库产物逐字节一致。
- 未做 / 未验证：没开游戏（L3 待 owner）——贴花在官方延迟管线的透明前向 pass 里收不收阴影、真点光 2.4 的亮度在实机里是否合适、押运长换台时走的路线都要看实机；签收在官方 LootView 里 8–9 件的显示；BossRushMod、作者工程、私有资源均未提交。

## 2026-11-12 末班编组站实机八条：闪烁、屋顶、室内灯、围圈小队、押运长、卡脚、司机室楼面、交互点（COMPAT；L1/L2，L3 待 owner）

owner 实机（附 Player.log）：①很多地方一直在闪；②进屋 / 头顶有屋顶时没隐藏；③屋里不亮；④敌人生态要有趣，比如几个小队围成一圈不动、发现玩家才恢复 AI；⑤Boss 特效塑料、机制简单，血可减 1/3；⑥很多连接处卡脚、翻滚才能过；⑦悬空的司机室进去没实体、一进去就掉；⑧交互点不在物体中心，NPC 对话在头顶。

- ①根因是共面重叠：离线在 .blend 里查出 1982 对、2815 m² 同向投影重叠（间距 < 1 cm，435 对完全为 0）。`tools/build_lastshift_blend.py` 新增 `layer_coplanar`：不动几何，给上层排层号写进顶点色 alpha / 实例表 `layers`；作者工程着色器 `LastShiftLayerBias` 按层推深度（GBuffer / Forward / DepthOnly），实例合批把层号烘进 alpha。本次 0–6 层、同层重叠 0。
- ②除三栋楼外，作者工程 `BuildCanopyRoofs` 把西台雨棚、煤场 / 洗手 / 验货雨棚、南班房后檐、旧候车台、北线廊桥、悬着的 017 号机车切成屋顶组并放触发区（往北多放镜头被挡的一截）；运行时 `RaidIndoorRoofs` 不改逻辑，只加只读 `TryGetInside`。
- ③`LastShiftLighting`：人在司机室 / 维修棚 / 押运库里时排 2×2 盏不随昼夜的顶灯。
- ④⑤由子代理做：`LastShiftYard/LastShiftSquads.cs`（五处营地每趟开三处、同时一伙，AI 子物体停用 + 官方 Sleeping，看见 / 听见 / 受伤 / 同伴倒下 / 警铃整队醒，轨道车铃能调开）；`LastShiftEscortChief.cs` 重写 + `LastShiftChiefFx.cs`（1000 血；封线带、响墩两招轮换，半血两条封线 / 三颗响墩、预警缩短；纯色线换成流动斜纹带、弹着点、曳光、红旗、红灯；三个程序化哨音 `tools/gen_lastshift_sfx.py`）。新属性测试 `LastShiftSquadPlacementPropertyTest`、F3 演练加冻结站位与朝向判据、夹具 `LastShiftDrillJudges` 同步；Wiki 中英与站点副本、设计稿已改。
- ⑥日志里 4 条 `[RaidStuck]` 全是焚皇近战连段时的误报（`RaidStuckProbe` 现在动作进行中不记）。真正的卡点靠新加的作者工程离线走格 `LastShiftWalkSweep` 找到：地面碰撞是格心顶点连成的高度场，梯段 / 坡道侧面、坑沿成了伸进旁边一格的约 77° 隐形陡坡（37 处），司机室南沿两侧还留着 5.2 m 实心柱。构建器改成每格一块平面、落差立墙；走格从 877 次失败 / 37 处地面卡点降到 738 次（全是墙、栏杆、家具、站界）/ 0 处。
- ⑦构建器把桥面与司机室楼面并成一张碰撞、按第一个三角形整张翻绕序，司机室楼面因此朝下、从上面踩不住。改为逐三角形朝上，坐标探针断言四处楼面 / 桥面先打到架空层。
- ⑧`LastShiftWorld.InteractOffset` / `CrateMarkerOffset`（按 Blender 量的物体高度）替换各处一律 +1 m，官方箱子的 `interactMarkerOffset` 一并改；余响对话点从头顶（1 m，偏 0.3 m）挪到她胸口 0.62 m；剪票交互从台前半空挪到台上的打孔钳。
- 规则与文档：`SkyIsland/AGENTS.md` §6.1 加第 7–10 条；新地图流程 README / 03 §5.2 / 04 §5.2；`docs/ai-docs-migration.md`；`ArtSource/LastShiftYard/README.md`；repowiki 末班编组站页。守卫 `LastShiftReadabilityPropertyTest` 加第二轮段（源码 + 组装 / 构建 / 走格报告），反向 9 处破坏全部转红并按字节还原；F3 演练室内判据收紧为 11 个触发区全部绑定。
- 验证：全量守卫 763 PASS；回归 LastShift 2 / Tidegate 12 / SkyIsland 17 全 PASS；Unity 批处理构建 PASS、判包 PASS；正式编译 `Build succeeded!` 并部署，D 盘游戏目录 DLL `4B794FB1…E37F`、`lastshift_raid` `d1516912…6816`、三个新哨音按 SHA-256 一致，正式 DLL 无 Dev 标识。旧包备份在会话 scratchpad。
- 未做 / 未验证：没开游戏（L3 待 owner，清单见同日回复）；跨车厢的模型没做共面检查（模板在 Blender 里叠在原点，场上不会同时重叠）；导航仍单层，AI 不钻桥下 / 司机室下；BossRushMod、作者工程、私有资源均未提交。

## 2026-11-12 三张自研图读图优化：边界实物、逐件碰撞、半掩体、天空岛掩体与错峰（COMPAT；L1/L2，L3 待 owner）

玩家反馈「地图边界不明；地面无用装饰太多，分不清哪些有实体能挡子弹；天空岛太空旷、Boss 扎堆、没有掩体拉扯；潮闸镇特别容易被莫名其妙的东西卡脚」。owner 追加：边缘空气墙处放符合环境的实物；火车要过的地方别拦，要符合常理；教训写进 `docs/guides/new-map/`。

- 规则：`SkyIsland/AGENTS.md` §6.1 读图通则（三图共用）；新地图流程 README / 02 / 03 / 04 / 06 同步（`docs/ai-docs-migration.md` 有记）。
- 共用：`Utilities/RaidHalfCover.cs`（0.8–1.4 m 墙层盒挂贴身触发区，主角贴着时子弹越过，复用 ModeF 触发器与 `BossRushProjectileInitPatch`）；Dev 卡脚探针 `DebugAndTools/RaidStuckProbe.cs`（`[RaidStuck] STUCK` / `PARAMS`）；审计 `tools/map_readability_audit.py` 与三个 `*ReadabilityPropertyTest`（反向验证各自转红，登记 `EXTERNAL_ARTIFACT_GUARDS`）。
- 潮闸镇：碰撞改逐件有向盒（建筑墙 / 家具 / 外梯 / 管道 `tools/build_tidegate_building_colliders.mjs`；散布 / 大件 / 路灯 / 搜刮箱 / 阀门按可见网格），0.6 m 以下杂物无实体、战斗区杂件减半；栏杆网格碰撞阈值 0.3 → 0.6 m、外梯实心块；边界按地块放木栅栏 / 钢栅栏 / 隔离墩 / 警示桩，撤离口留空；三个刷怪 / 巡逻点挪出车与集装箱；导航 3456 → 3708 顶点。包 `25c0db1e…`。
- 末班编组站：站界废钢轨栅栏，铁轨出站处断开架限界门；栏杆跟坡分段；跨线桥 / 司机室下落回地坪、架空层另起 `COL_Ground_Overhead` 与桥墩立柱盒；押运长火线东侧两高两矮四块掩体；矮实心体去掉或并柱。包 `03f6fa39…`。
- 天空岛：E 与 S1–S4 头目场各一高一矮 `ArenaCover`（单独成组、登记半掩体）；遭遇组 6.5 m 散开、45 m 错峰、遭遇战 30 m 内不拉新巡守；灌木 / 绿篱压到 0.55 m；岛缘石块改贴地碎石（H / S1 保留，保巡守槽位）；护栏木梁加粗；B3 搜刮箱挪出路缘。发布导航 4073（0.9 档），场景审计 0 开放缺陷，作者碰撞校验 0 失败（顺带放行 `SkyPavilionRooms` 触发盒误报），ECM2 行走模拟 PASS。包 `00765c0c…`。
- 验证：全量守卫 762 PASS；隔离回归 SkyIsland / Tidegate / LastShift 全 PASS（两个夹具补 `RaidHalfCover` 替身，`TidegateDrillJudges` 点位样本随挪点更新）；Windows 正式编译部署，DLL 与三包按 D 盘游戏目录 SHA-256 一致，正式 DLL 无 Dev 标识。
- 未做 / 未验证：没开游戏（L3 待 owner：`M_TIDEGATE_READ`、`M_LASTSHIFT_READ`、`M_SKY_ISLAND_24`，回传 `[RaidStuck]` 行）；末班编组站导航单层，AI 不钻桥下；BossRushMod 与作者工程改动均未提交。

## 2026-11-12 末班编组站并入 main、杰夫引导门槛与流程断点（COMPAT / SCHEMA+；L1/L2，L3 待 owner）

owner 反馈「杰夫也没有开新任务」。查明两层原因：一是游戏目录 11-11 17:01 被移走 `lastshift_raid` / `lastshift_entry`，17:04 换成 main 正式构建（SHA-256 `12DE18F4…460A`，不含本图任何代码），590216 根本不存在；二是 `LastShiftJeffIntro.CanOffer` 要求「没见过余响且没从编组站撤离过」，先自己摸到仓库区的档（含 owner 实测档）永远接不到。对照天空岛序章 590001（可接只看接取 / 交付位 + 包在不在），改为没接没交且两包都在就发；接之前见过余响，目标直接算完成，杰夫换一句「你已经见过她了？」。`docs/contracts.md` 同步。

静态走查全链路（基地告示 → 仓库区剪票处与余响 → 转车 → 站内列车 / 道岔 / 搜刮 / 押运 → 撤离与存档 → 回访）未见卡死或回不了基地的断点，另修四处：缺包时基地告示不再贴（只贴一次，贴了就指向不存在的剪票处）；回访不再写首班教学落地提示；收尾页（单按钮）按 Esc 等同继续，票根交出后不再吞掉上车；`switch` 与 `note1`–`note3` 缺任一即装配失败（已用 UnityPy 核对现包四个标记都在）。`LegacyArenaEntry` 夹具补 `LastShiftItems` 替身（分支带入的红）。

并入：分支 `codex/new-raid-scene`（72a2d7d2…1ac8870c）以 910220d8 合入 main，冲突仅 `compile_official.bat` 与 `tools/check_dll_identifiers.py` 两处追加，两边都保留。合并后的树（`7310f8e2`）与部署所用临时合并树逐一相同。TypeID 500117/500118、存档键 `BossRush_LastShiftYard_Story_v1`、任务 590216 随分支进入 main（登记见 AGENTS §4.3 / §10 与 contracts）。

验证：临时合并树全量守卫 759 中 757 PASS，余 2 项（`BaseBuildingResourcePropertyTest`、`SkyIslandFloraGeometryPropertyTest`）为临时树缺 `output/` 与 `ArtSource/` 源，主工作树单跑均 PASS；全量执行回归 164 中首跑 139 PASS，补入官方源码与潮闸镇导出后 25 项重跑 24 PASS，`FieldAdventureVisuals` 因本机 Unity 无许可证超时（环境，未覆盖）。`LastShiftBundleShaders` 两包 PASS。Windows 正式编译通过（仅既有 Mode H 两条 CS0649），已部署：游戏目录 `BossRush.dll` 与构建产物均为 `83BBEF1148AFCE3466805819A9C2AF720E472223DB32BE5804A8B40083AC8E19`，无 Dev 专用标识；`lastshift_raid` `290CA682…`、`lastshift_entry` `92E56E98…`、含两枚新图标的 `production_icons` `B6AEFFE1…`、带余响的 `DuckNpcs.json` 逐一与构建一致，资源 81 包 SHA-256 校验通过，`info.ini` 仍 2.4.0 未改。

L3 待 owner：①基地找杰夫，可接页有「末班车还在剪票」，已见过余响的档接下即可交；②仓库区西场第二座龙门吊下有剪票台与余响，M 图有她的标记；③进站后 M 图上余响台子、三处线索图钉与场景位置一致（本图没有潮闸镇那样的地图校准与撤离点标记，整体平移即不合格）；④带票根剪票、收尾页按 Esc 仍上车；⑤第二趟起落地横幅不再出现「站到南护栏后面」。剪票处台灯是否起作用需在仓库区目视。未启动游戏、未读写存档。

## 2026-11-08 v2.4.0 发布准备：潮闸镇敌人整体加强、版本号与 Wiki（COMPAT；L1/L2，手感 L3 待验）

owner 要求发布前「提升敌人整体强度」并升版本、整理 WikiContent。新增 `Tidegate/TidegateCombatTuning.cs`（已登记编译清单）：刷怪在岗位 / 身份调好后、官方创建前改克隆——生命 ×1.5（守卫、突击队长 ×1.8），枪械与近战伤害 ×1.25，反应与开火前摇 ÷1.3，散布 ÷1.2；狙击手只加血，沙老大跳过，`aiCombatFactor` 不动。沙老大 1000→1500 血、伤害 1→1.25、前摇 0.4→0.3、两招 38/46→44/52（预警不变）；投掷手手雷上限 25→32。不加人、不换武器 / 掉落，经济不变。理由：好玩（镇上普通拾荒者太软）、可证（倍率全在一个文件、夹具执行）、改动小可回退（改常量即可）。

版本 2.3.9→2.4.0（`info.ini` 与描述加潮闸镇）；WikiContent 新增 `changelog__v2_4_0` 中英、catalog 插行、总览补 2.4.x；`map__tidegate` 中英按第四至六轮实况更新（31 人与分区上限、11 种岗位名、入室切顶、水里不能翻滚、水下约八成一件 Q5–6 大奖、敌人强度）。工坊 `a.md` / `b.md` 换 v2.4.0 + v2.3.9 并加潮闸镇段，预算 7500 / 7641（上限 7700）。repowiki 潮闸镇专题同步。

验证：`TidegateDrillJudges` 新增「倍率只写克隆」执行断言，`TidegateSandBoss` / `TidegateGunner` 夹具改断言新值；`TidegateRaidGuard` 守调用顺序与例外。反向：注释掉 Apply 后夹具与守卫均转红、删去 Boss 例外守卫转红，按字节还原。全量守卫 757 PASS；全量执行回归首跑 147 PASS / 15 FAIL——13 项为游戏目录中途消失导致缺官方 / Harmony DLL，设隔离路径后复跑 PASS；`F3ValidationExecution` 是 11-06 起的既有红（夹具桩缺 `CaptureEnemyStart`），补桩后 PASS；`EclipseBloomParticles`、`FieldAdventureVisuals` 因本机 Unity 无许可证无法执行（环境，未覆盖）。Wiki 构建通过，仅相关 6 页变化。Windows 正式编译通过（仅既有 Mode H 两条 CS0649），因 `D:\software\steam\...\Escape from Duckov` 在 21:26 后缺少 `Managed` 与工坊 Harmony（游戏疑被卸载或迁移），本次用 `Build/Release240/` 的隔离拷贝编译，**未部署到游戏目录**；`Build/BossRush.dll` SHA-256 `290B6EFD3C252DF3A1B2C22583F11BA4371ACA5B531A0D714E5E208B887E643B`，Dev 专用标识不在。同晚游戏装回后（`Managed` 与隔离拷贝的 `TeamSoda.Duckov.Core.dll`、工坊 Harmony 逐字节一致）按真实路径重跑正式编译并部署：游戏目录 `BossRush.dll` 与 `Build/` 均为 `61B6EC2D97B160E5ED7FD61CA33DC2D07B7B158C956DE423F39048967D84F6F9`，79 个资源包 SHA-256 校验通过，`info.ini`（2.4.0）已拷入 `Mods\BossRush\` 并核对哈希（旧件备份在 `Build/Release240/pre-deploy/`），WikiContent 抽查一致。

L3 待 owner：进潮闸镇看普通拾荒者与守卫的耐打和还手速度是否合适、沙老大击杀时间（M_TIDEGATE_12）、投掷手手雷伤害；不合格条件：普通敌人两三枪内无法击倒 / 刚露头就被秒、或沙老大打得过久。未启动游戏、未读写存档。

## 2026-11-08 潮闸镇敌人捏脸与演练误报（COMPAT；L1/L2，新外观 L3 待验）

对应 CR-2026-11-08-001–004：Scav 完成创建/配装后应用 11 套官方实例捏脸，区分嘴型、羽色、头型与体型；F3 读取当前实例。敌人验收改用真实 31 人纯判据并与 512 种子阵容回归共用；深水卷走仅选普通帮众。水下严格按 Quality ≥ 5、固定怀表豁免，修正 Q4/DQ6 鸭蹼误报；概率与颜色不改，夹具执行真实两层克隆注册链。

验证：全量守卫首跑 756 PASS + 1 台账超限，旧已完成节逐字归档后该项通过，最终 7 项相关守卫通过；12 组潮闸镇回归通过（首轮 DrillJudges 替身命名空间缺失，修正后单组补验通过）。外观 5、F3 3、水下 4 个执行/落盘反向探针均预期转红并按字节恢复。Windows Dev/正式编译成功，23 个 Dev 标识分离，正式部署 DLL SHA-256 `D2C04938CFEAD8B1B2AD92FE6ACB8B4279C71DFA46E234F0723588303FC1652E`，79 包核对一致。覆盖包 `Build/TidegateRound6/`，完整记录 `docs/reports/testing/潮闸镇_2026-11-08_敌人捏脸与演练误报修复.md`。

owner 新 L3 日志 `20261107_170000_978` 已确认上一版码头/镇区 P95 38.22/39.29 ms 通过，游泳禁翻滚通过；整套峰值 154.94 ms，不能扩展为全程无卡顿。此次未启动游戏或读写存档，新捏脸的装备遮挡、穿模和帧耗待实机。

## 2026-11-24 玩家许愿七项 · 批 E 止语钟罩 500220（COMPAT；L1/L2，L3 待 owner，未提交）

- **止语钟罩**（第 10 项「自充能护盾」）：新增 `Integration/NewWeapons/SilenceBell/`，含 Config、Rules、Runtime、Fx、WeaponConfig、Shop 六个文件。
  - 图腾，品质 5。80 点护罩先于生命吃敌方直接与爆炸伤害；持续伤害、装备效果不吃。最后一次挨打 5 秒后每秒回 20，打碎后至少 9 秒。
  - 接在现有致死前入口 `ZombieModeDamageRuntime.ReduceFinalDamage`，顺序：残日盾片 → 钟罩 → 丧尸模式门，所以对全模式生效。
  - 未佩戴时首行 O(1) 返回；驱动只在出击场景实际佩戴时存在。卸下只撤驱动、余量保留（穿脱不能补满）；死亡、换场景、宿主销毁才满罩。
  - 表现：头顶铜条压在官方血条上沿，过官方 HUD 显隐与暂停双门并登记 `PersistentHudVisibilityGuard`。另有铜钟虚影、碎裂金屑墨烟、回满金环、三声钟声。只用共享 FX 材质与水墨色板，不新建材质或着色器。
  - 来路：无声钟守好感 5 级的第二只匣子「钟守的铜钟罩」，30 枚背包贝壳；本人、钟庭装置、婚后基地一致。节拍器的兑换事务提成 `ReloadMetronomeTrade.TryExchangeForShells(typeId, shellCost)`，门槛提成 `CanTradeAt`，两只匣子共用；节拍器行为不变。不进叮当商店，登记掉落黑名单。
  - 不新增配置键或存档字段。TypeID 台账三处改为下一可用 500221。
- **图标**：暂借 `collectible_sky_bronze_windbell`。正式图标 `silence_bell.png` 的说明已追加到 `docs/guides/出征令与许愿七项_生图说明.md` 末节：照现有物品图标的玩具感 3D 渲染画风，钟舌被布条缠住，轮廓必须和铜风铃分得开。交付后换声明、登记 `production_icon_manifest`、重打图标包、补 Wiki 页图标。Wiki 页暂用首字字牌。
- **守卫**：
  - 新守卫 `SilenceBellWiringGuard`。
  - 同步修改 `ReloadMetronomeWiringGuard`（钟守货架两件、事务转发）、`EquipmentFactoryConfiguratorRegistrationGuard`、`LootBlacklistDataRegistryGuard`、`PersistentHudVisibilityGuard`。
  - 反向验证：在生产代码里做 7 处破坏，全部转红，按 SHA 还原。
    - 护罩改 60
    - 卸下时重置护罩
    - 入口挪到盾片前
    - 货架门槛改 4 级
    - 铜条不跟官方显隐
    - 配置器名错位
    - 打碎只顺延 5 秒（执行回归转红）
- **执行回归**：
  - 新增 `SilenceBellRules`，直接编译生产状态机，23 项断言，含「打碎后不挨打第 13 秒回满」时间线。
  - `ResidualSunShield`、`IntegrationThirdReviewFixes` 两个夹具编译真实伤害入口，补钟罩替身。前者新增断言：钟罩收到的是盾片挡完之后的伤害。
  - `DynamicItemInitialization`、`PassTheBomb`、`ReloadMetronome` 同跑 PASS。
  - 终验全量时又发现两个夹具没跟上钟守的第二只匣子，已同步：
    - `PermanentDuckNpcDialogue`：钟守蓝图改断言两件（节拍器、钟罩），都是 5 级、各一件。
    - `SkyIslandInteraction`：生成器带上钟罩匣子字段，链接真实 `SilenceBellConfig`。新增断言：装置上有第二只匣子，5 级前隐藏，5 级打开贝壳兑换而不是现金商店，销毁时一起释放。反向验证：把装置子节点名改错后转红，按 SHA 还原。
- **终验（批 0–E 合计）**：
  - 全量守卫 788/788 PASS。首轮全量查出 `ModBehaviourInstanceClassificationGuard` 红：批 A 的出征令让 `Interactables/` 净减 1、`WavesArena/` 新增 2，总数 414 → 415。`--changed-only` 跑不到这条守卫。已同步守卫基线与分类文档，往生产文件加一行探针后转红，按 SHA 还原。
  - 全量执行回归（带 DLL 环境变量）170 PASS / 3 FAIL。其中两项是上面那两个夹具，修好后单独重跑都 PASS。第三项 `FieldAdventureVisuals` 和批 D 一样，Unity 没出报告；本批没有改它涉及的文件。
  - Windows 正式编译 0 错误，部署 DLL 与 `Build/BossRush.dll` 的 SHA-256 一致（`66FAFBEF8C32EAAF…`）。
  - Wiki 构建 PASS。
  - 台账超过 1500 行：把 10-11 至 10-17 已闭环的 16 节逐字归档到 `archive/FIX_TRACKER_2026-10.md`，核对零丢失。10-18、10-16 玩家反馈、10-14 三节带 UNVERIFIED，留在正文。
- **文档**：
  - Wiki 新增中英 `equipment__silence_bell`，并接入目录、导航、信息框；装备总览加一条，件数改为 42 / 25。
  - repowiki 新增专题「止语钟罩（SilenceBell）」，挂进「自定义武器系统」，节拍器专题补一行事务提取说明。
  - 实机用例 `M_EQ_SILENCE_BELL_01`–`05`。
  - 没有启动游戏，没有读写存档；铜条位置、虚影观感、钟声与性能都待 L3。

## 2026-11-24 玩家许愿七项 · 批 D 烽烟圈（COMPAT；L1/L2，L3 待 owner，未提交）

- **烽烟圈**（第 8 项「Boss 地图标记」）：新增 `Utilities/BossMapBeacon/`，含纯规则、表现、RuntimeModule 三个文件；宿主只注册一行。
  - 适用模式：标准 / 无间、Mode D、E、G。
  - 地图标记：每只 Boss 一个官方 `SimplePointOfInterest`。
    - 先画朱砂区域圈，35 / 20 / 10 米三档；圆心偏开 Boss，偏移不超过半径的 15/35，每 8 秒重落一次。
    - 安静满 60 秒收一档；主角打到这只 Boss，安静计时从头算。
    - 主角走到 40 米内，或者圈收到 10 米后又安静 60 秒，就显形：圈换成点标记，换水墨烽火图标并放大 1.3 倍。显形时 Boss 身上冲起一道暗红墨烟光柱，配一声战鼓，全场同一时刻最多一道。
    - 同屏最多 8 个，按距离由近到远补位；只标敌对的 Boss（Mode E 不标自己阵营）。
  - 数据只读现成登记表，不做场景查找：竞技场 / Mode D 读 `CopyTrackedBossCharactersTo`，Mode E 读 `ModeEAliveEnemies`，Mode G 读 `CollectTrackedBosses`。
  - 三种模式都不在时 O(1) 早返。`Health.OnHurt` 只在有标记时订阅；最后一个标记移除、ClearAll、换场景、销毁时都会退订。
  - 不新增 TypeID、配置键或存档字段。
- **批 A 漏跑的夹具**：本批跑全量回归时才发现，批 A 在竞技场模块加了出征令调用，两个整编 `WavesArenaRuntimeModule` 的夹具缺替身，一直编不过。
  - `ModuleOwnerCleanup`：替身补上 `ApplyExpeditionTierToContentBoss`，并断言每个内容 Boss 登记前都先乘战帖。
  - `AuditModeLifecycle`：
    - `wave_ordering`：补出征令替身，断言定队列发生在洗牌与前 20 波保护之后，全征仍按过滤池计数。
    - `wave_owner`：补 `EndExpeditionRun` 与两处 `ResetStaticCaches` 计数，断言换场景结束本局、销毁时同时清两份缓存。
- **守卫**：新守卫 `BossMapBeaconGuard`。反向验证：在生产代码里做 4 处破坏（订阅布尔、敌对过滤、重落常量、宿主来源），守卫全部转红，按 SHA 还原。执行回归 `BossMapBeaconRules` 约 2025 项断言；把显形边界的 `<=` 改成 `<` 后转红，按 SHA 还原。
- **验证**：
  - 变更相关守卫 534/534 PASS。
  - 全量执行回归 166 PASS / 5 FAIL，5 项都是环境原因：
    - `AuditCombatSeptember`、`SkyIslandCombatRuntime` 缺 `GAME_PATH` / `BOSSRUSH_HARMONY_DLL`；`EnemyRecoveryRuntime`、`ZombieModeSpawnRuntime` 受 NuGet 缓存内存不足（OutOfMemory）影响。这四项补齐 DLL 环境变量后单独重跑，全部 PASS。
    - `FieldAdventureVisuals` 两次都是 Unity 的 `Library/SourceAssetDB` 被另一进程锁住、没出报告；本批没有改它涉及的文件。
  - Windows 正式编译 0 错误，部署 DLL 与 `Build/BossRush.dll` 的 SHA-256 一致（`75135C493D29F5CA…`）。
  - Wiki 构建 PASS。
- **文档**：
  - Wiki 中英「游戏模式总览 · 通用规则」新增一条。
  - repowiki 新增专题「Boss 地图烽烟圈」，并在「高级功能」挂上链接。
  - 实机用例 `M_BOSS_BEACON_01`。
  - 没有启动游戏，没有读写存档；圈在 M 图上的观感、光柱与战鼓、8 个上限、性能都待 L3。

## 2026-11-24 玩家许愿七项 · 批 C 献魂 + 心意簿 + 友好 NPC 名牌（COMPAT / SCHEMA+；L1/L2，L3 待 owner，未提交）

- **献魂**（第 5 项）：巢页「成长」下一行「献魂（N 遗魂）」，水墨确认框。只扣这只崽自己血脉的遗魂，2 魂换 1 经验，一次补到下一级；每只崽每个游戏日一次（`lastSoulFeedDay` = `GameClock.Day + 1`，0 = 从没献过，SCHEMA+、bundle 版本不变）；满级、远征中、拿不到游戏时钟时拒绝。事务照治疤的候选包。演出 `PetNestSoulFeedFx`：魂火绕头像汇入、墨环、磬声、「Lv.N」朱印。
- **心意簿**（第 6 项）：`NPCGiftSystem.ResolveGiftPreference` 成为反应类型与心意簿共用的唯一判定（厌恶物品 → 喜欢物品 → 收集品 LikedBy → 喜欢的标签）；普通礼物路径第一次命中就记进 `AffinityData.knownLikes` / `knownDislikes`（SCHEMA+，旧档读成空），好感浮字贴纸笺「心意簿添了一笔」。好感页详情加「心意」一节，按当前配置对照，未摸清的只写剩几样。
- **友好 NPC 名牌**（第 6 项）：ModConfig 下拉「不显示（默认）/ 走近时显示 / 一直显示」，默认关延续 CR-2026-10-21-003。选项状态在静态类型 `FriendlyNpcNameplateSettings`：第一版写成 ModBehaviour partial，被 `ModBehaviourPartialBudgetGuard` 拦下，按 AGENTS 4.15 改成独立类型，`Config.cs` 只留三行转发。显示 `FriendlyNpcNameplates` 只读 `NPCNameTagHelper` 登记快照，每帧先过 HUD 显隐与暂停两道门；关时 O(1)，不建任何东西。
- **守卫**：
  - 新守卫 `PetNestSoulFeedGuard`、`AffinityGiftJournalGuard`、`FriendlyNpcNameplateGuard`。
  - `PetNestUILayerGuard` 纳入献魂文件；`PersistentHudVisibilityGuard` 登记名牌。
  - `CollectiblesCatalogGuard` 改为在解析器里查收集品偏好，并要求反应类型转发给解析器（同步改动，不是放宽）。
  - `ModConfigOptionChangeGuard` 能识别「静态设置类型」形状：白名单要写 `ModName + 类名.常量`，单键 loader 要写类名转发，未接线时扫描报盲。
  - 新增与改动的断言全部做了反向验证：共 32 处破坏都转红，按 SHA 还原。其中一处破坏写在注释里，守卫先剥注释，所以没转红，这是一次无效探针；改成真实代码后转红。
- **回归**：
  - `ContentTransactions` 的 `PetNestSoulFeed` 13 项。
  - `NpcAuditFixes` 的 Affinity 组，心意簿用例共 56 项。
  - `SkyIslandInteraction` 的名牌快照 3 项。
  - 三处生产变异（删日戳、删去重、删 2.2 米缺省高度）各自让对应夹具转红。
  - `PetNest` 四组仍 PASS。
- **验证**：
  - 变更相关守卫 487/487 PASS。
  - Windows 正式编译一次报 CS0165（名牌屏幕坐标 `local` 在 `&&` 短路后未确定赋值）；初始化后 0 错误。部署 DLL 与 `Build/BossRush.dll` 的 SHA-256 一致（`4A3DB955CFDA5839…`）。
  - Wiki 源中英同步了遗种巢（献魂）、好感与婚姻（心意簿）、配置选项（名牌）；repowiki 更新了「遗种巢系统」「好感度框架核心」「功能开关配置」。
  - 实机用例：`M_PETNEST_SOULFEED_01`、`M_AFFINITY_JOURNAL_01`、`M_NPC_NAMEPLATE_01`。
  - 没有启动游戏，没有读写存档；献魂数值手感、演出位置、纸笺与名牌观感都待 L3。

## 2026-11-24 玩家许愿七项 · 批 0 水墨套件 + 批 A 出征令与群鼠战术 + 批 B 许愿台星宿与星灯（COMPAT / SCHEMA+；L1/L2，L3 待 owner，未提交）

- **背景**：许愿台优先级表第 1、2、4 项，owner 逐项拍板（方案 `.claude/plans/toasty-frolicking-fern-*.md`）；美术方向水墨东方，UI、交互、特效要史诗、无塑料感。第 7 项天空岛刷新不做（已经削过一次）。
- **批 0 水墨套件**：`Common/UI/BossRushInkSkin.cs`（墨底、金框、朱印、笔势揭示、落印、`BossRushInkMotion` 不受 timeScale 影响、暂停时冻结）；`tools/gen_ink_ui_sfx.py` 程序化生成 11 个低频音效到 `Assets/Sounds/InkUI`（钟、磬、纸、笔、战鼓、余烬）；`UI制作共识.md` 新增第 12 节。
- **出征令**：路牌主选项改为「出征令」，打开水墨面板 `ArenaExpeditionOrderPanel`，三栏为阵容 × 战帖（轻松 / 标准 / 困难 / 噩梦）× 征程（短征 12 / 长征 24 / 全征）。
  - 数值只在 `ArenaExpeditionTuning.cs`，是本局临时倍率：不进 ModConfig，Mode D 借用竞技场模块时不生效。
  - 本局快照 `ArenaExpeditionRun` 由竞技场模块持有。短征、长征在洗牌之后定队列，末波是强 Boss 压轴。出场、倒计时预告与完成判定都经 `ResolveRunPresets` 读队列。
  - 战帖倍率：普通 Boss 在全局倍率之后乘，内容 Boss 在 `RegisterContentWaveBoss` 登记时乘。乘法用修饰器，来源是 `ArenaExpeditionBossScaling`，保持当前血量比例，并调低 AI 反应时间。
  - 不随战帖变的奖励：Boss 自带掉落和无间奖金按未乘战帖的生命计算。
  - 通关箱：件数按 `ceil(基数 × √(L/N))` 折算再按战帖增减；困难起品质下限 6。
  - 成就：旧通关、无伤、速通、累计只认全征 + 标准及以上；无间成就轻松档不计。新成就 `nightmare_clear`，图标待画，说明见 `docs/guides/出征令与许愿七项_生图说明.md`，没交之前用默认图标。
  - 面板记住上次选择：`BossRushLocalPrefs`，写入 `<Mod>/Cache/LocalPrefs.txt`（SCHEMA+）。
  - 演出：局内右侧有战帖小朱印 `ArenaExpeditionHud`（登记为 PERSISTENT 常驻 HUD）；压轴与噩梦登场有水墨标题幕 `ArenaInkTitleCard`（登记为 EXCLUDED）。
- **群鼠战术**：`MutatorDefinition` 加 `Weight` / `ExclusiveGroup`，`RollAndApply` 改为按权重不放回抽取，抽中后剔除同组。群鼠权重 0.5、体型 ×0.75、移速 +30%（原 ×0.6 / +45%），与巨灵兵同在 `enemy_size` 组。
- **许愿台（批 B，第 3 项）**：
  - 最少字数 20 → 4，按标准化后的有效字（字母、数字、汉字）数；提交校验与面板计数同一口径（`CountWishChars`），修掉旧版两边口径不一致。提示改成玩家视角，删掉「请不要输入无效/垃圾内容哦~」。
  - 星宿祈向：标题下一道十二宿穹顶（`WishFountainConstellations.cs` + `WishFountainUI_Constellations.cs`），一宿对应一个奖励类别。点亮后关面板开抽时经 `AddChosenWishCategory` 并进 `matchedCategoryIds`，等同写中关键词；品质概率与偏置上限不变。抽奖前先建奖池，关键词匹配不再依赖预热是否已完成。祈向只在本地，不进发送管线。送出时流星从点亮的一宿划进星泉。
  - 星灯：`WishFountainDanmakuView` 保留类名与公开入口，横向弹幕改成从面板两侧升起的纸灯，三层景深，同屏最多 12 盏，本层嵌套 Canvas 隔离批次重建。上墙前经 `FilterLanternWishes` 重跑联系方式 / 敏感词 / 字符多样性、压三遍以上的连续重复片段、按规范化文本去重。
  - 「星灯」开关在面板右上角，记在 `BossRushLocalPrefs` 的 `wish.starRiver`；熄灯后不拉取、不预热。
- **重铸注释**（SAFE）：`ReforgeSystem.cs` 三处与代码不符的注释改正：费用是价值的 1/100 不是 1/1000，没有保底，最终值夹在预制体值的 30%~200%。数值维持现状。
- **守卫与回归**：
  - 新守卫 `tests/ArenaExpeditionOrderGuard.py`：6 处破坏都在预期断言上转红，按字节还原。
  - `NonWaveBossSpawnGuard` 逐字钉住的 `RegisterContentWaveBoss` 方法体同步加入战帖调用，删掉这行即转红。
  - `PersistentHudVisibilityGuard` 登记了三个新文件。
  - 新守卫 `tests/WishConstellationLanternGuard.py`：最少字数、计数口径、十二宿与类别一致、抽奖顺序、清洗、开关门控共 7 处破坏都转红，按字节还原。
  - 执行回归 `ArenaHostRemainder`：替身记录调用顺序，断言「全局倍率 → 战帖 → 激活」和「销毁收掉快照与面板」。在 scratchpad 稀疏副本里两处破坏都转红，共享生产文件没有被改动。
- **文档**：Wiki 源 `WikiContent` 中英同步了标准 BossRush（出征令）、变异词条、成就大全（46 个）、许愿台（星宿祈向、星灯、4 字）；repowiki「许愿台系统」已更新；实机用例新增 `M_WISH_02`、`M_WISH_03`；repowiki「难度级别系统」「功能开关配置」和竞技场「架构设计」已更新；`GameplayCoverage.json` 新增实机用例 `M_STANDARD_03`–`06`、`M_MUTATORS_03`。
- **验证**：
  - 已通过：变更相关守卫全部 PASS；Windows 正式编译 0 错误（只有 2 条既有 CS0649），游戏目录 DLL 的 SHA-256 与 `Build/BossRush.dll` 一致；执行回归 10 项 PASS（含 `ArenaHostRemainder`、`AchievementRuntime`、`HostMapArenaOwners`、`BossHealthScaling`）；Wiki 站点构建通过。
  - 批 B：变更相关守卫 430 PASS；正式编译 0 错误，游戏目录 DLL 与 `Build/BossRush.dll` SHA-256 一致（`7261404191d77e6c…`）；Wiki 站点构建通过。许愿台没有可隔离的执行回归夹具，行为只到 L1/L2；星灯同屏开销未采样。
  - 未做：没有启动游戏，也没有读写存档；面板手感、角标位置、压轴标题幕、星宿穹顶与星灯观感都待 L3。
  - 待定：更新日志等发版时定版本号再写。

## 2026-11-21 玩家反馈四项 + v2.6.2 发版准备（COMPAT；L1/L2，L3 待 owner）

- **收藏册没鼠标**：`BossRushUIKit.EnforceModalInputPause` 每帧把未归还租约的 token 补进当前 InputManager（`ReassertModalInputBlocks`；`blockInputSources` 是 HashSet，幂等），记下实际挡住的那个 InputManager，归还时只在它身上放开。官方 `InputManager.UpdateCursor` 每帧按「输入是否被挡」重写光标，token 一丢就和租约来回拉扯。执行回归 `SharedModalInput` 新增晚到的 InputManager、token 丢失补占、已归还不补占三项；去掉补占调用实跑转红，还原后转绿。
- **出击图崽背包反复「背包与仓库还没就绪」**：官方 `OnCollectSaveData` 采集成功且巢数据进了缓存后，`PetNestSaveCoordinator.SettleOfficiallyCollectedAssets` 只撤采集那一刻 owner 的基地资产义务，降为引擎「还欠一次 SaveFile」；失败提示只在原因变了或玩家主动操作时弹。`AssetSnapshotBoundaryGuard` 同步；`ContentTransactions` 新增 `PetNestOfficialCollectSettlesBaseObligation`（基地采集后出击可封存 / 出击图采集不降级 / 巢数据没进缓存不降级），去掉降级调用实跑转红。
- **首次登记格子没弹出**：`CollectionRegisterContainer` 逐个调用 `OnStartLoot` 订阅者、各自 try；调完 LootView 没开就直接设 `targetLootBox` 再开；打不开、3 秒超时、按钮没建出来都走 `Fail()`，提示并回到收藏册。收藏册页脚写真实原因（`RegisterBlockedReason`），人在基地却登记不了时打 `Debug.LogWarning`；「能不能登记」变了就重刷。根因没在实机复现，这是对所有失败路径的加固。`CollectiblesCatalogGuard` 新增 5 条断言，4 处破坏实跑转红。
- **许愿抽奖削弱**（玩法数值，owner 要求「狠狠削弱，按游玩时长限制品质」）：下限 Q3，权重 Q3..Q8 = 45/33/15/5.5/1.2/0.3（旧表 Q4 起步 13:9:5:3:2，Q7 以上约 16%）；按本档游玩时长封顶，不满 5/15/30/60 小时最高 Q4/Q5/Q6/Q7，读不出按 Q4；品质改为对整个奖池掷，关键词筛出的池子只决定同品质里挑哪件。品质掷骰原样提到新 partial `WishFountainRewardOdds.cs`（Selection 超了 1200 行新文件预算），已登记编译清单。新守卫 `tests/WishRewardOddsGuard.py`，5 处破坏实跑转红。
- **发版准备**：`info.ini` 升 2.6.2 并拷进游戏目录（SHA-256 一致）；WikiContent 新增中英 `changelog__v2_6_2`，补总览与 catalog；收藏册、许愿台 Wiki 中英同步；工坊简介 `../a.md` / `../b.md` 换成 v2.6.2，超预算按规则删掉 v2.6.1 段（7587 / 7648 ≤ 7700）；repowiki 收集品、许愿台、遗种巢、UI 系统集成四篇同步。
- **验证**：全量守卫 778 PASS；Windows 正式编译 0 错误（2 条既有 CS0649），游戏目录 DLL SHA-256 与 `Build/BossRush.dll` 一致；全量执行回归 167/170，补设游戏程序集环境变量后 `AuditCombatSeptember`、`SkyIslandCombatRuntime` PASS，`FieldAdventureVisuals` 因本机 Unity 批处理没有许可证（No ULF license）产不出报告，它不编译本次改动的任何文件，记为未验证；Wiki 站点构建通过。没有启动游戏，也没有读写玩家存档，四项都待 L3。

## 2026-11-24 玩家反馈：尸潮抽搐扎堆与打不死、龙裔卡墙、叮当停留（COMPAT / WIRE+；L1/L2，L3 待 owner）

- **尸潮第 5 波起抽搐、不贴身、挤拐角和门外**（CR-2026-11-24-001）：官方 `TraceTarget` 每 0.15 秒调一次 `AI_PathControl.MoveToPos`，后者先取消在途寻路再排队。上百只丧尸同时追玩家时 A* 队列积压超过 0.15 秒，路径几乎都在算完前被取消，丧尸只能沿旧输入直走。新文件 `ZombieMode/ZombieModeCrowdNavigation.cs` 给 `MoveToPos(Vector3)` 加前缀，只拦本局在册、未结算的丧尸：
  - 在途请求不取消，超过 2.5 秒没回调才重发。
  - 近身保持官方 0.15 秒；8–40 米按距离插值到 1 秒，比较时留 0.03 秒一帧余量。
  - 没有路径、走到终点、被瞬移，或玩家挪位超过距离的两成（至少 2 米）时立即重算。
  - 模式未激活时第一句就放行；判定异常也放行官方寻路。
- **叠罗汉、打不到**（CR-2026-11-24-002）：最近刷怪点会让一波几十只在同一坐标出生，恢复监控也把掉队的拉回同一点。叠在别人头顶的丧尸高出子弹平面，看着打中实际打不到，还堵门卡住整波。
  - 普通 / 分裂丧尸的出生点和远距恢复点记 2 秒。目标点已被占时，按 1.6 / 3.0 / 4.4 米三环找可达、同层、不隔墙、不更贴近玩家的空位，每只最多 8 次查询；找不到就用原点。
  - 每秒一次的恢复巡检连续两次看到丧尸脚下是别的角色，就用 ECM2 `SetPositionAndRotation` 把它拨到下面那只旁边的可达地面，并立即重新寻路。不新增 Update。
  - 安全区兜底弹出原来也把多只丧尸送到同一个最近刷怪点，提交前复查补上，同样走散开入口。
  - 复查补源头预防：登记丧尸时给它的 ECM2 移动组件挂 `collisionBehaviourCallback`，别的角色（刚体上有 ECM2 `CharacterMovement`）不可站、不可跨上、不可停在边缘、不随其移动，叠上去会顺着胶囊滑下；聚怪奖励每 0.2 秒往一点拉也不再摞起来。回调全体共用一个静态委托，ECM2 只在脚下命中、台阶、停靠、平台判定时调用，地面和墙没有刚体时一次属性读取就返回。上面的巡检拨离只兜卡在两只中间缝里的少数情况。
- **鸭王杯龙皇召唤龙裔卡墙**（CR-2026-11-24-003）：后备落点固定取起飞点世界 +Z 5 米，不做落地校验。现在从起飞点向 8 个方向、按 5 / 3.5 / 2.2 米找点，要求在导航面上、与起飞点连通、同层、射线不隔墙；都不行就落在起飞点。
- **叮当重铸时乱跑**（CR-2026-11-24-004）：对话、重铸、商店结束后只站 10 秒。`DEFAULT_DIALOGUE_STAY_DURATION` 改为 150 秒，聊天与重铸入口改用这个常量；商店和重铸界面关闭（`showFarewell`）时至少站这么久。再次交互、剧情触发照旧会打断；婚礼与跟随的短停留不变。
  - 提交前复查发现：停留期间移动组件丢弃寻路结果，停留结束还会恢复闲逛，召唤道具在这 2.5 分钟里会像失效一样。两个召唤入口现在先打断停留；剧情对话和婚礼教堂站桩不打断。
- **守卫与回归**：
  - 新守卫 `ZombieModeCrowdNavigationGuard`、`DragonKingDescendantSpawnPlacementGuard`、`GoblinPostDialogueStayGuard`；`ZombieModeBossRushSpawnPointsOnlyGuard`、`EnemyRecoveryOwnershipGuard` 随结构同步。
  - 新执行回归 `ZombieModeCrowdNavigation`：覆盖节流判定，并用 0.4 秒回调延迟模拟队列积压，不节流时一条路径都送不到。
  - `ZombieModeSpawnRuntime` 新增散开用例：占位、三环、隔墙、查询上限、记忆过期、贴安全距离、恢复散开。`EnemyRecoveryRuntime` 断言巡检逐只调用拨离，`ZombieModeSafeZoneRuntime` 断言兜底弹出走散开入口。
  - 反向验证 15 处破坏全部转红，按 SHA 还原。
  - 源头预防复查：守卫补断言（共享静态委托、四个标志、回调里不记日志 / 不分配 / 不查场景、不覆盖别的系统已挂的回调、登记入口必挂）；`AuditModeLifecycle` 断言登记只挂一次；6 处破坏全部转红，按 SHA 还原。
- **性能复查**（owner 要求「是优化、不卡顿、最优实现」）：
  - 寻路前缀：模式未激活读一个属性就返回；激活时 HashSet、Dictionary 各查一次加几次字段读取，不分配。原来每只每秒 6.7 次请求、在途的全被取消；现在每只最多一个在途请求，远处约 1 秒一次，算出来的路径都被用上，A* 总请求量下降。
  - 可达性查询走 A* `GetNearest` 加连通区比较，不发起寻路。散开先用落点记忆排除已占格子，只在目标点被占时查，每只最多 8 次；拨离只在连续两次叠住时查。
  - 叠罗汉回调不新增帧循环；巡检复用原有每秒一次的恢复巡检。龙裔落点每次召唤算一次，先射线后可达；叮当停留只是协程计时。
  - 以上是静态分析与离线回归，实机帧耗未采样。
- **验证**：
  - 变更相关守卫 545 项 PASS；`GameplayValidationCoverageGuard` 在全量里瞬时转红一次（另一会话正在改覆盖数据），单独复跑 PASS。
  - 相关回归 16/16 PASS（含 Reforge、Goblin、Zombie、Mode H 各组）。
  - Windows 正式编译 0 错误，只有既有的 Mode H 两条 CS0649。部署 DLL 与 `Build/BossRush.dll` 的 SHA-256 一致（`E8A418A8C0CCBCAA…`）。
  - 归档：台账将超 1500 行，2026-10-09 / 10 五节逐字移入 `archive/FIX_TRACKER_2026-10.md`。
  - 源头预防复查后：干净签出（HEAD + 本次改动）正式编译通过（ECM2 回调按真实程序集编过）；全量守卫失败集合与 HEAD 相同（16 条缺本地资源）；相关回归 12/12 PASS。主工作区正式构建已部署，游戏目录 DLL 与 `Build/BossRush.dll` 一致（`289682D2…`，含其他会话未提交的改动）。
  - 没有启动游戏、没有读写存档。实机清单见 CR 条目，性能未采样。

## 2026-11-24 F3 验收补用例：许愿七项 + 尸潮 / 龙裔 / 叮当（SAFE 为主；龙裔落点函数改 internal static 属 COMPAT；L2，L3 待 owner 跑 F3）

- 覆盖：本会话批 0–E 的许愿七项，以及 `d21fe965`、`f7747bbb` 两个提交（尸潮寻路节流、落点散开、叠罗汉；龙裔落点避墙；叮当关店后停留 2.5 分钟、召唤可打断）。
- 新文件 `DebugAndTools/F3GameplayValidationWishes.cs`：整份 `#if BOSSRUSH_DEV`，不写存档。共 14 条用例，另有 2 条清场核对。
  - 基地阶段接在 `RunReviewFixBaseCases()` 后面，宿主 partial 只多一行。
    - `INK_SKIN_ASSETS`
    - `ARENA_EXPEDITION_TUNING`
    - `MUTATOR_SWARM_WEIGHT`：生产加权抽取 20 万次，群鼠频率与权重 1 的平均之比要落在 0.4–0.6。
    - `WISH_FOUNTAIN_RULES`
    - `PETNEST_SOUL_FEED_RULES`
    - `AFFINITY_GIFT_JOURNAL_ROUNDTRIP`
    - `NPC_NAMEPLATE_SETTING`
    - `GOBLIN_POST_DIALOGUE_STAY`：照关店调用传 10 秒加告别，等 11.5 秒仍在站，召唤后停留清掉、开始跑向玩家。
  - 竞技场阶段接在 `MODE_ZOMBIE_REWARD_FIXES` 后面。
    - `ZOMBIE_CROWD_NAVIGATION`：
      - 节流前缀已挂上，每只丧尸都挂着尸潮碰撞回调。
      - 12 秒采样内，没有丧尸连续 3 秒站在别的角色身上且高出半米。
      - 20 米外的丧尸平均每秒重算不超过 3.5 次。
    - `ARENA_EXPEDITION_ORDER`、`BOSS_MAP_BEACON`、`EQ_SILENCE_BELL_WARD`、`ARENA_EXPEDITION_CLEANUP`：开「单挑 · 困难 · 短征」这一局后依次核对。
      - 钟罩走受击扣血前的共享入口，并核对 `Health.Hurt` 的转写补丁。原因：套件每帧给玩家开无敌，`Hurt` 在无敌判定处就返回了。
      - 收尾时调 `ArenaExpeditionState.End()`，与切图时的收尾相同，免得后面的用例带着困难战帖。
    - `DRAGON_DESCENDANT_SPAWN_PLACEMENT`：从玩家脚下和贴墙处各取 16 次落点。
- 生产代码只动一处：`DragonKingAbilityController.ResolveDescendantSpawnNear` 由 `private` 改为 `internal static`。它本来就不读实例状态，F3 直接调它。`DragonKingDescendantSpawnPlacementGuard` 跟着改签名；把签名改回 `private` 后守卫转红，按 SHA 还原。
- 接线：
  - `compile_official.bat` 登记新文件。
  - `ArenaCaseIds` 补 6 个场内 ID，进不了竞技场时这些用例一起记 SKIP。
  - `GameplayCoverage.json` 把 16 个 ID 分进 11 个功能的 `automatic`。
- 验证：
  - 全量守卫 788/788 PASS。
  - `AuditCombatSeptember`、`BossHealthScaling` 两个编译龙皇文件的回归 PASS。
  - Dev 构建 0 错误，已部署，游戏目录 DLL 与 `Build/BossRush.dll` 一致（`418686A3D6254241…`）。`check_dll_identifiers --expect present` PASS。
- 结论（2026-11-24 首跑 `20261124_150538_879`）：见上面「F3 首跑结论」一节。新增用例 11 条 PASS、1 条 SKIP（叮当在婚礼教堂）、2 条 FAIL 已修（烽烟圈漏标内容 Boss 是产品缺陷，尸潮用例被初始流派面板卡住是脚手架问题）。交付前要换回正式构建，并用 `check_dll_identifiers --expect absent` 实查。

## 2026-11-25 全项目 UI 纯水墨升级：彻底消弭官方预制件与现代细条混搭（COMPAT；L2 + 正式真编译；L3 待 owner）

- owner 原话：「全部都做了！不要混搭，我也看到了混搭的效果并不是很好看。并且都以最高水平做了」。
- 共享底座扩展（`Common/UI/BossRushInkWidgets.cs` 新文件已登记 `compile_official.bat`；同步扩充 `Common/UI/BossRushInkSkin.cs` 与 `Common/UI/BossRushUI.cs`、`Integration/UI/IntegrationUIFeedback.cs`）：
  - 新增 `GetVerticalBrushSprite()` 纵向尖锋毛笔 Sprite 并在 `ResetStaticCaches()` 销毁释放。
  - 新增共享组件 `CreateSealBadge`、`CreateHeaderTitle`、`SetSegmentUnderline`、`PlayActionRipple`、`PlayInkSurfaceOpen`、`StyleInkBarPair`、`CreateScrollShell`、`PlayScrollUnroll`、`BossRushInkEmberField`，统一印章落印、金笔底划、展卷、水墨渐强栏与火星粒子。
- 彻底清除独立界面中的 `GameplayDataSettings.UIPrefabs.Button`/`ScrollRect`、`TitleRail`/`TopTrace`/`AccentRail`/`AccentLine` 与几何 `Hairline` 混搭（原生贴合系统 `ReforgeUIManager*`、`AffinityTabView`、`FriendlyNpcNameplates`、`LootView`、`ModeEMerchantSellAllUI` 保持原版融入；独立弹窗 `OriginalConfirmDialogueAdapter` 改为全水墨自绘）：
  - 系统界面：`AchievementView`、`BossFilterUi`、`CodexView`/`CodexView_Grid`（已诛/未逢印章 + 详情金笔）、`CollectionBookView`、`AchievementEntryUI`（已授印章）、`SteamAchievementPopup`（达成/绝响印章 + 墨环/火星）、`ImageViewerUI`（金轴边框 + 墨藏印章 + 墨晕开屏）、`OriginalConfirmDialogueAdapter`、`MutatorUI`。
  - 许愿台与遗种巢：`WishFountainUI`/`WishFountainUI_Feel`（去顶条、去状态竖条、愿成金印 + 火星粒子）、`WishFountainRewardAnimationView`/`_Reveal`（品质笔触条、得赐金印 + 墨环 + 爆发微粒）、`PetNestHatchRevealView`（异色/炫彩/初鸣印章 + 墨环 + 粒子、斜削毛笔侧条）、`PetNestExpeditionRevealView`（展卷摘要 `InkScrollShell` + 铭记/凯旋/陨落/负伤/归巢落印 + 灰烬微粒）、`PetNestUILayout` / `PetNestCompanionHudView`。
  - 擂台模式：`ModeGInteractable` / `ModeGRecapPanel` / `ModeGHUD`（契合/凯旋/饮恨印章、噩梦卡火星、进度条毛笔化）；`ModeHUI` / `ModeHUIPages`（移除独立 `UIPrefabs.ScrollRect` 实例化并加 `#pragma warning disable 0649` 守住已停用风险横幅兼容字段）/ `ModeHUIPageParts` / `ModeHUIFighterDetails` / `ModeHRecoveryPanel`（钟罩敲响墨环、胜出/败绩/待决印章、水墨条）。
  - 《鸭科夫日报》改版古宣水墨邸报：`DailyReportUI.cs` / `DailyReportUI_Dashboard.cs` 弃用浅色烤纸底图 `daily_report_bg.png`，改用近黑崩边墨底 + `GetFiberSprite()` 宣纸纤维 + 木金轴杆 + 鎏金/暗朱毛笔分栏条 + 「邸报」/「阅」朱印，并保留 `DailyReportLayoutTable` 与 `dr_icon_*`/`dr_mascot.png`；`DailyReportPresentationGuard.py` 同步改用线性色彩对比度与古宣构件检查。
  - 天空岛与战术/独立 HUD：`SkyIslandHud`（水墨主题下切换纵向毛笔指示条 + 横幅金环）、`ModeFStatusHud`、`ZombieModeHudController`/`ZombieModeUiWidgets`/各确认与选卡视图、`CampaignHud`、`RandomEventHud`、`ReloadMetronomeHud`。
- 守卫与文档同步：
  - `AwenOriginalConfirmDialogueGuard.py`、`UIConsensusSystemPanelsGuard.py`、`DailyReportPresentationGuard.py` 同步并在盘上用破坏探针反向验证（全部实跑 `rc=1` 转红、恢复后 SHA-256 逐字节一致 `cdd23ad3f781` / `5d489fb3d7b2`）。
  - 更新 `docs/architecture/UI制作共识.md` §12、`.qoder/repowiki/zh/content/用户界面与本地化/UI 系统集成.md` 附录五、`.qoder/repowiki/knowledge/zh/BossRushMod 鸭科夫日报：自算游戏日、签到梯度与报箱建筑/...md`（`RepowikiReferenceGuard` 309 篇 / 994 目标 PASS）。
- 验证：
  - 正式编译：`& "$PWD\compile_official.bat"` 0 错误 0 警告，81 个资源 bundle 校验通过；`Build\BossRush.dll` 与游戏目录 `D:\software\steam\steamapps\common\Escape from Duckov\Duckov_Data\Mods\BossRush\BossRush.dll` SHA-256 一致为 `428DF3655674826E2425FC92E68D06A785371AC60233CF1D31F01FE7BF5B5B5C`。
  - 守卫：`python tools/run_guards.py --changed-only` 跑通全部 468 个脚本（`PASS=468 NEW-FAIL=0 KNOWN-RED=0`）；另有 25 项核心 UI/编译/契约守卫 + `StaticCacheLifecycleGuard.py` 逐项 PASS。
  - 隔离执行回归：`python tools/run_runtime_regressions.py` 所选 17 项 UI/宿主/模式夹具全部通过（`17 PASS / 0 FAIL`）。
- L3 实机核对清单：见本次交付说明中的 `[L3-UI-*]` 分项核对点、位置与不合格判据。

## 2026-11-25 owner 实机反馈：名牌照原版、出征令不开变异词条、噩梦加码、全项目统一水墨 UI（COMPAT；L2 + Dev 真编译；L3 待 owner）

- owner 原话：「名牌的样式和原版 NPC 的不一致」「打出征令时不开变异词条吧，以免乱七八糟」「噩梦加的倍率不是很多啊，你可以大胆加加」「我们项目已有的 UI，你觉得可以改的都改成出征令这种 UI……统一一下我们项目的风格……确保是最优方案并且符合人体直觉，高级高端大气感，极简化。但是已有的功能都要有」。
- 名牌：`FriendlyNpcNameplates.CreatePlate` 克隆官方 `HealthBarManager.healthBarPrefab`，只留它的 `nameText`（同字体、字号、描边、颜色），其余图形都拆掉；画布缩放经新增的共享 `BossRushUIKit.MatchCanvasScaler` 照抄官方 HUD 画布。F3 用例 `NPC_NAMEPLATE_SETTING` 加 `official_style` 判据。
- 出征令不开变异词条：`TryRollMutatorsForArena(…, ExpeditionForcedMutators(expeditionOrder), expeditionOrder == null)` 一路透传 `allowRandom` 到 `MutatorModeFlow`，出征令开的局不抽随机词条。战帖借用的战规（共享词条）照常强制加上，但不进变异词条栏；只有战规时词条栏不出现（`MutatorUI.ShowBanner`）。
- 噩梦加码（`ArenaExpeditionTuning`）：首领生命 ×1.6 → ×2.5、伤害 ×1.3 → ×1.75、反应 ÷1.3 → ÷1.5、无间奖金 ×1.5 → ×2；轻松、标准、困难不变。理由：困难与噩梦之间的倍率台阶原来只有 0.3 / 0.15，叠上 8 条战规仍不够「噩梦」；奖金同步抬，不冲经济（只作用于无间奖金池，通关箱规则不变）。Wiki 中英标准模式页、变异词条页同步。
- 全项目统一水墨 UI（新文件 `Common/UI/BossRushInkTheme.cs`，已登记编译清单）。只接管共享库入口，调用方不改，已有功能全在：
  - 底图：`GetInjected` 的面板 / 卡片 / 按钮三档换成 `BossRushInkSkin` 的崩边墨块（按档换 pixelsPerUnit 的 Sprite 壳，不复制纹理），分隔线档换成淡金横笔；滚动滑块仍取图集。
  - 描边：`ApplyPanelStroke` 先走 `TryApplyFrame` 画墨笔边，面板档另铺宣纸纤维。
  - 按钮：不挂投影与斜面（`ApplyDepth` 早返）；`TryApplyButtonFrame` 按角色挂墨笔边——主操作金边；危险的 `Danger` 实色底在 `ApplyButtonColors` 里换成墨底 `DangerFill`，朱边、浅朱字（`GetButtonTextColor` 认出），与主操作的朱砂底分得开。
  - `CreateModalSurface` 不画强调竖条与顶边细条；`CreateCard` 的强调竖条往里收。
  - 打开动效：0.42 秒从 0.97 缓出、0.3 秒淡入，240×160 以上的面板背后墨晕洇开再散并自毁；`WriteRevealStrokes` 把面板里的墨笔标题金笔写出（`PlayBrushWrite` 记下整笔宽度，重播不越写越短）。
  - `BossRushUIColors` 换成与 `BossRushInkColors` 同色的水墨 token；宣纸字提亮到 #F1E9D6，白字底判定上限 0.143。日报面板浅纸按钮压暗一档以保 4.5:1。
- 旗舰界面：
  - 遗种巢：标题换成 `CreateBrushTitle`（「遗种巢」+ PET NEST）；四个页签居中改成一行字（常态透明、悬停字后洇淡金，三态色经 `ApplyButtonColors`），选中为宣纸粗字；指示条换成一笔鎏金，切页时边滑边从左重写（`TickTabStroke`），配翻纸声；页签行下托一道淡金横笔。所有页、按钮、键位（Q / E、ESC、说明页）不变。
  - 共享确认框、遗种巢改名框：`BossRushInkTheme.AddTitleStroke` 按 TMP 字形边界在标题下配一笔金，随打开动效写出；丧尸模式各面板标题下本来就有分隔线（现为淡金横笔），不加。
- 守卫（§4.10 同步，反向验证均做）：
  - 新增 `BossRushInkThemeGuard`：锁 10 类接管点、动效时长与起始缩放、墨晕自毁、缓存清理链、色板同色；16 个内存反向检查，另在磁盘上把 `Active` 改成 false 实跑转红、按字节还原。
  - `SkyIslandUiContrastGuard`：墨笔边覆盖率按生产贴图公式的 Python 移植复算（拉伸边中位覆盖率取四边最小，0.83），新增危险角色（DangerText on DangerFill 常态 / 悬停 ≥ 4.5）一节，30 个反向检查。
  - `UILayoutReadabilityGuard`：遗种巢标题按 `CreateBrushTitle` 固定版式复算不越过面板上边、英文小字不压页签行；页签底色必须经共享 ColorBlock 入口；17 个反向检查。
  - `BossRushUISkinLoaderGuard`、`FriendlyNpcNameplateGuard`、`ArenaExpeditionOrderGuard`、`MutatorSemanticsGuard`、`WavesArenaStateOwnershipGuard` 跟着结构改；磁盘反向探针 7 处（allowRandom、噩梦倍率、词条栏过滤、宿主透传两处、名牌缩放、遗种巢标题高度）全部转红，sha 校验还原。
  - 夹具：`AuditModeLifecycle/WaveOrdering.cs`、`IntegrationLeafOwners/Program.cs` 跟着 allowRandom 签名补。
- 验证：
  - 全量守卫：791/791 PASS（含新增 `BossRushInkThemeGuard`）。
  - Dev 真编译 0 错误并部署，游戏目录 `BossRush.dll` SHA-256 `49FD8CCA2FF0D21C744D027DFB652B2A716ABA914B7CE9B640EFC5D5C07A01F6` 与 `Build/` 一致；`check_dll_identifiers --expect present` 30/30。
  - 执行回归 13/13 PASS：SharedModalInput、IntegrationLeafOwners、AuditModeLifecycle、LegacyArenaEntry、WavesArenaPresetWeight、ArenaHostRemainder、F3ValidationExecution、SkyIslandInteraction、DailyReportHostUI、PetNestCare、PetNestGrowth、PetNestCompanionActivation、HostMapArenaOwners。
  - Wiki 站点构建：`npm --prefix wiki-site run build` 通过。
  - 文档：`Common/UI/AGENTS.md` 水墨主题一条改写、`docs/architecture/UI制作共识.md` §12 加「全局接管」、`docs/ai-docs-migration.md` 记一笔；repowiki《UI 系统集成》附录五、《遗种巢系统》同步。
- 同一时段另一个会话在改冒险家日志（`Integration/WikiUIManager*.cs`、`WikiContentManager.cs` 与几条守卫），不属于本条，本条未动这些文件。
- L3 待 owner（游戏目录现在是 Dev 包；交付前换正式构建并跑 `--expect absent`）：
  1. 名牌：走近小明与叮当 / 羽织，对比头顶名字的字体、字号、描边、颜色；不合格 = 任何一项肉眼可分。
  2. 出征令（ModConfig 变异词条保持打开）：四档各开一局，屏幕左上与开波横幅都不出现变异词条；困难 / 噩梦的战规照常生效。不合格 = 出现任何变异词条横幅或词条栏。
  3. 噩梦：同一只 Boss 在困难与噩梦下的血条长度与挨打掉血明显不同（约 ×1.9 / ×1.5）。
  4. 水墨 UI（遗种巢、确认框、改名框、图鉴、成就、日报、Mode H、丧尸模式面板、天空岛剧情面板）：面板是墨块 + 墨笔边，没有圆角高光与投影；主操作朱底金边、危险墨底朱边朱字；打开时背后一滴墨洇开再散、没有残留墨斑；所有按钮、页签、滚动、ESC 照常。不合格 = 文字看不清、墨斑留在屏幕上、按钮点不动或功能缺失。
  5. 遗种巢页签：Q / E 与鼠标切页时金笔边滑边重写、配翻纸声；「说明」页里金笔藏起、返回后重写。不合格 = 金笔停在旧页签下或宽度异常。
  6. 天空岛：剧情面板选项行在亮插图上仍看得出能点；右上 HUD 卡片可读。

## 2026-11-25 叮当重铸强度下调（COMPAT；旧装备读档压到新上限经 owner 同意；L2 + 正式真编译；L3 待验）

- 起因：玩家反馈重铸太离谱。旧实现每次在当前值上累加，结果只夹在预制体值 30%~200%；倾向拉到 90% 只多收价值的一半，离线模拟 5 万价值、5 条属性的装备中位 8 次（约 20 万）全属性 ≥1.9 倍。
- 改动（`ReforgeSystem.cs`）：
  - 每次以预制体原值为基准重抽，不再累加；单次幅度上限与最终上下限统一为预制体值 ±50%（`MAX_VALUE_OFFSET_PERCENT` 1.0 → 0.5）。下限因此从 30% 变为 50%。
  - 预制体为 0 的属性 ±0.5 → ±0.25；护甲 ±1 不变。去掉「|值|≤1 用 0~1 绝对幅度」分支，小数值属性同样按 ±50%。
  - 整数判定改为 |值| ≥ 2 且为整数；整数属性的上下限取到整数，Max/Min 标记与实际可抽值一致。1.0 倍率不再被取整成 0/2。
  - 新增 `ClampToReforgeBounds`。倾向滑块、费用、投入曲线、冷淬液 / 回火液均不变。
- 旧装备（owner 同意「读档恢复时压到新上限」）：`TryRestoreModifier/Stat/Variable` 把预制体值 + RF_ 差值夹进新上下限后生效；存档里的差值不改写。寄存 / 快递前的 `SyncCurrentReforgeState` 改走 `SyncTrackedReforgeValue`（在 `ReforgeDataPersistenceCleanup.cs`）：旧差值夹取后等于当前值时不写回，回退旧版本仍读回原值；玩家重新重铸的属性照常写新差值。
- 守卫：`EntryAndReforgeCompatibilityGuard` 新增重抽基准、三处读档夹取、存档同步不改写旧差值；3 处破坏均转红，在 scratchpad 副本里做，生产文件未动。
- 回归：`EntryAndReforgeCompatibility` 新增 8 组边界、3 条旧值夹取、12 组（三类属性 × 4 种预制体值）连续 30 次重铸不累加；scratchpad 副本里改回累加、改回 ±100%、改回 ±0.5、去掉夹取 4 处均转红。`DragonBreathZombieRuntime` 用例的 RF 差值从 +15 改为 +10（旧值 38 超出预制体 23 的新上限 34），桩补 `ClampToReforgeBounds`；其负向探针全部按预期转红。`NpcAuditFixes`、`ReforgeAssetTransactions`、`AffixSelectionUI`、`AffixCombat`、`DynamicItemInitialization`、`ManualEquipmentRecovery`、`ZombieModeRewardRuntime` 通过。
- 编译与守卫：正式构建通过并部署，游戏目录 `BossRush.dll` 的 SHA-256 与 `Build/` 一致（`2c7f4c91…`）。全量守卫 790 条里唯一新红是 `LargeFileBudgetGuard`（`ReforgeDataPersistence.cs` 1207 > 1200），已把新增的 `SyncTrackedReforgeValue` 放进同一 partial 的 `ReforgeDataPersistenceCleanup.cs`，回到 1185 行。
- 文档：Wiki 中英「重铸系统 · 属性变化范围」、repowiki「重铸系统」已更新。中英更新日志随下一次发版写（当前 `info.ini` 仍为 2.6.2）。
- 实机清单见 `CODE_REVIEW_FINDINGS.md` CR-2026-11-25-001。

## 2026-11-25 owner 实机反馈五项：许愿台两行字、名牌去配置、止语钟罩金钟罩、出征令悬赏令 + 战规多元化、专项 F3 日志（COMPAT；L2 + Dev 真编译；L3 待 owner）

- F3 专项报告 `BossRushValidation_20261125_004916_070.log`（这五项改动之前的 Dev 包）：pass=26、fail=0、skip=1。
  - 上一轮的两条红项都已转绿：BOSS_MAP_BEACON（beacons=1，偏移 14.8 米，没有贴在 Boss 身上）、ZOMBIE_CROWD_NAVIGATION（关掉初始流派面板后 20.6 秒内扫到 12 只丧尸，没有叠罗汉）。MODCONFIG_OPTION_LABELS 在中→英→中三轮里，12 个下拉标题都没有错。
  - SKIP：GOBLIN_POST_DIALOGUE_STAY，叮当当时在婚礼教堂，前置条件不满足，同上一轮。
  - 13 条 EXTERNAL_ERRORS 都不是本 Mod 的：鸭鸭市场 `DuckMarketView_NoteClone.OnLanguageChanged` 抛 NRE ×12，被配置标题用例的两次切语言触发，以前各轮都登记过；`No prefab for building casino_building` ×1，外部资源缺失，同 2026-09 的记录。
  - 回基地那一帧峰值 323 ms，算切图加载；最终 p95 为 33.93 ms，泄漏增量全部为 0。
  - SUMMARY 记 INCOMPLETE，原因是 17 条人工项没跑，属于预期。
- 许愿台：去掉标题下面那行说明（`WishFountainUI.hintText`），也去掉星宿带里星泉那行字（`springText` / `RefreshSpringText`）。流星落点改读 `springPoint`。
- 友好 NPC 名牌：去掉 ModConfig 三档，固定为走近显示（8 米亮、10 米灭）。名牌里只有名字，没有墨笔横条。
  - 配置键只在 2026-11-24 那批未提交的改动里出现过，从没发布，所以不算 SCHEMA-。
  - `FriendlyNpcNameplateGuard`、F3 用例 `NPC_NAMEPLATE_SETTING`、覆盖清单与 Wiki 已同步。
- 止语钟罩：戴着时主角身上常驻一口鎏金钟罩（`SilenceBellFx`），只在出击时随驱动生灭。
  - 钟身高度等于护罩余量：挨打变矮，回充时从钟口一圈圈铸回去，满罩时有流光上升。打碎后只剩钟口一圈余烬。
  - 只用共享 `BossRushFxKit` 材质，没有新着色器。钟跟着人走，不随 HUD 隐藏，暂停时定格；头顶条仍过 HUD 显隐和暂停两道门。
- 出征令：
  - 原面板下方的两行说明和「收起 / 立誓」按钮去掉。右边新增一张悬赏令，从上轴卷开：
    - 标题是档位名，下面依次是征程一行、「战规」、「赏格」。
    - 按钮「等等 / 立誓」都在令上，ESC 等于「等等」。
    - 换一个选择，整张令重新落墨。噩梦档纸色发焦、底边燃余烬。立誓时朱印盖在令上。
  - 战帖卡下面加一排小印，表示这档有几条战规。
  - 难度梯度改成一叠战规，参考杀戮尖塔的进阶，分四类：首领、己身、战场、天时。
    - 轻松：3 条宽限。
    - 标准：不加。
    - 困难：5 条。
    - 噩梦：8 条，含急行军（休整 ×0.5、取消每 5 波额外休整）、盲战（首领不进烽烟圈）。
  - Boss 倍率回落：生命改为 ×1.3 / ×1.6（原 1.4 / 2），伤害改为 ×1.15 / ×1.3（原 1.25 / 1.5）。难度主要靠战规叠出来。
  - 借用的战规就是共享变异词条：经 `ExpeditionForcedMutators` → `TryRollMutatorsForArena` → `MutatorModeFlow` → `MutatorManager.RollAndApply(forcedIds)` 强制加上。
    - 不占随机条数，关掉随机词条照样生效。
    - 同一互斥组的词条退出随机候选：四条治疗类词条新归 `healing` 组。
    - HUD 角标显示「战帖」。
  - 休整倍率和盲战都经 `LiveExpeditionTier` 判定，Mode D 不受影响。F3 竞技场用例结束后，用 `ClearMutatorsForMode` 清掉强制词条。
- 守卫与夹具：
  - `ArenaExpeditionOrderGuard` 新增第 8–10 项，反向验证 10/10 转红。
  - 四个守卫原先钉着旧代码，按 §4.10 跟着结构改了：`ArchitectureStructure`、`IntegrationLeafOwnership`、`MutatorSemantics`、`WavesArenaStateOwnership`。反向验证 7/7 转红，均按字节还原。
  - 夹具改动：
    - `IntegrationLeafOwners` 加强制词条断言。
    - `AuditModeLifecycle`、`ModuleOwnerCleanup` 补编译替身，两者原先都是 CS0103。
- 验证：
  - 全量守卫 790/790 PASS。
  - Dev 真编译 0 错误，部署 SHA-256 `34EC12DBD1C0C9F14E630611046520B26E7472B8EDBC3E230AF8C8A5A7E1593E`，与游戏目录一致；`check_dll_identifiers --expect present` 30/30。
  - Wiki 构建通过。
  - 执行回归 16 个 PASS：IntegrationLeafOwners、AffixCombat、AudioRuntime、AuditModeLifecycle、DailyReportHostUI、EquipmentBootstrapOwners、GameplayLogFixes、IntegrationThirdReviewFixes、ModuleOwnerCleanup、SkyIslandMarriage、ArenaHostRemainder、SilenceBellRules、WavesArenaPresetWeight、SkyIslandInteraction、F3ValidationExecution、LegacyArenaEntry。
  - 常驻 HUD 没有执行回归夹具，由 `PersistentHudVisibilityGuard` 覆盖。
- L3 待办：游戏目录里现在是 Dev 包。owner 按 M_STANDARD_03 / 04 / 07、M_NPC_NAMEPLATE_01、止语钟罩、许愿台各项实测。交付前换正式构建，再跑 `--expect absent`。

## 2026-11-25 F3「只跑本次改动」专项 + 配置下拉标题自动用例（COMPAT；L2 + Dev 真编译；L3 待 owner 按一次按钮）

- owner：「能不能从全量测试里分离出来我们这次的，单单测试我们这次的。」
- F3 面板「末班编组站演练」那一行新增按钮「只跑本次改动（许愿七项、尸潮、龙裔、叮当）」。实现在 `DebugAndTools/F3GameplayValidationWishFocus.cs`，整份只在 Dev 构建里编译。
  - 编排：基线 → 基地九条 → 进竞技场 → 场内六条与两次清场核对 → 回基地最终核对。
  - 开跑门、会话外壳与完整验收相同；不接天空岛全自动后半程；不改 `RunSession`（另一守卫的反向探针按字节钉着它）。
  - 覆盖账本用新增的 `GameplayCoverageReport.Focus`（Dev 独占）收窄到本次的用例与 17 条新增人工项，SUMMARY 能给出真 PASS，没跑到的仍算 INCOMPLETE。
  - 宿主 partial 只多 3 行（按钮直接调运行器静态入口，处理函数不进宿主），预算 19653 / 19659。
- 新增自动用例 `MODCONFIG_OPTION_LABELS`（基地阶段，完整验收与专项都跑）：每个登记过的下拉项按官方同一口径 `Options_<配置键>`.ToPlainText() 取标题，与当前语言那句逐字比；再切到另一种语言比一遍，`finally` 里切回原语言后再比一遍。没装 ModConfig 记 SKIP。
  - 用例体单列 `DebugAndTools/F3GameplayValidationModConfigLabels.cs`：许愿用例文件加上它到 1206 行，超出新文件 1200 行上限（`LargeFileBudgetGuard`）。
  - `ModConfigOptionLocalization.SnapshotForValidation`（Dev 独占）给出登记表快照；覆盖清单 CONFIG_UI 加自动项与人工项 `M_CONFIG_UI_04`。
- 守卫：新增 `tests/F3WishFocusGuard.py`，内置 18 条反向检查；另做 3 条落盘反向验证（用例文件加新用例、专项不回基地、删按钮），都转红并按 SHA 还原。`tools/check_dll_identifiers.py` 登记 `TryStartWishFocus`。
- 验证：`--changed-only` 535/535 PASS；执行回归 F3ValidationExecution、LegacyArenaEntry、AuditModeLifecycle PASS；Dev 真编译 0 错误，部署 SHA-256 `D1A53C1867D702F8CCF7D89D7129FD6F5B4DA509F05DE79E94D4B4BECC41B997`，`check_dll_identifiers --expect present` 30 个标识齐全。正式构建里标识不存在这一条未验（会覆盖游戏目录里 owner 正要用的 Dev 包），留到换回正式构建时跑 `--expect absent`。
- L3 待办：owner 在基地、专用测试档按一次按钮，把最新的 `BossRushValidation_*.log` 给 AI 读。复跑前先在 Boss 池里全开（烽烟圈那条要内容 Boss 也能开出来）。

## 2026-11-24 F3 首跑结论 + 配置下拉标题本地化 + 烽烟圈漏标内容 Boss（COMPAT；L2 + Dev 真编译；两处修复的 L3 待 owner 复跑）

- F3 报告 `BossRushValidation_20261124_150538_879.log`：pass=499、fail=11、skip=10。
- 新增用例的结果：
  - PASS（L3）：
    - INK_SKIN_ASSETS、ARENA_EXPEDITION_TUNING、MUTATOR_SWARM_WEIGHT（群鼠频率比 0.501）
    - WISH_FOUNTAIN_RULES、PETNEST_SOUL_FEED_RULES
    - AFFINITY_GIFT_JOURNAL_ROUNDTRIP、NPC_NAMEPLATE_SETTING
    - ARENA_EXPEDITION_ORDER（Boss 生命 ×1.40，有角标）
    - EQ_SILENCE_BELL_WARD（护罩 80 → 60，受击后转写补丁在位，卸下后驱动消失）
    - ARENA_EXPEDITION_CLEANUP、DRAGON_DESCENDANT_SPAWN_PLACEMENT（32 次取点，0 个不合格）
  - SKIP：GOBLIN_POST_DIALOGUE_STAY，原因是叮当此时在婚礼教堂（goblin_at_wedding_chapel），属于前置条件不满足。
  - FAIL，下面两处已修：
    - BOSS_MAP_BEACON（beacons=0）：产品缺陷。
      - 冠军之影、蚀日花冠经 `RegisterContentWaveBoss` 只进 `CurrentBoss` / `CurrentWaveBosses`，刻意不挂随机掉落漏斗，所以不在 `bossSpawnTimes` 里。烽烟圈原先只读 `CopyTrackedBossCharactersTo`（也就是 `bossSpawnTimes`），这两只在竞技场里永远不会有烽烟圈。
      - 修法：新增 `WavesArenaRuntimeModule.CopyMapBeaconBossesTo`，内容为掉落登记表加本波内容 Boss，去重后交给 `IsLiveHostile` 过滤；宿主注册这一行改接它。
      - `CopyTrackedBossCharactersTo` 不动：女巫离场清理会逐个销毁那张表里的角色。
      - `BossMapBeaconGuard` 跟着改接线断言，并新增来源断言。反向验证：接线退回旧函数、漏掉本波内容 Boss，两种破坏都转红，按 SHA 还原。
    - ZOMBIE_CROWD_NAVIGATION（57 秒内一只丧尸都没扫到）：测试脚手架的问题。
      - `ValidationStartZombie` 直接替玩家选了初始流派，但「初始流派选择」面板没关，一直占着模态输入；丧尸模式在模态期间整体暂停，不倒计时也不刷怪。
      - 用例改为照玩家点卡片时的收尾关掉面板，输入租约随面板的 OnDestroy 释放；等一帧后若仍在模态，记 FAIL `zombie_runtime_paused_by_modal`。
      - 共用的 `ValidationStartZombie` 不动：另外三条丧尸用例本来就是绿的，也受宿主 partial 预算约束。
  - 其余 FAIL：
    - 环境原因：MODE_F_LIFECYCLE、MODE_F_BOUNTY、MODE_G_LIFECYCLE、MODE_G_NINE_WAVES（preview_invalid）。
      - Player.log 记的是「Boss 池筛选初始化完成，已启用 2/49」，`BossRushModConfig.txt` 里 `disabledBosses` 有 47 个。只剩蚀日花冠和冠军之影两只，E/F 阵营池和 Mode G 的官方池都不收这两只，所以开不出敌人。
      - Boss 池只有在 Boss 池窗口关闭时才落盘；F3 收窄池子只改内存并在 finally 里还原，所以这 47 个禁用项是 owner 自己在窗口里设的。
      - 复跑这几条前，先在 Boss 池里全开。
    - 老红项，2026-10-18 那轮已经是红的：MODE_G_NINE_WAVES、MODE_H_PLAYER_ENTRY / _CLEANUP / REENTRY / _CLEANUP、CAMPAIGN_FINAL_BOSS。本轮没有动。
- 配置项「没有本地化键」（owner 反馈）：
  - 原因：
    - 用本地扫描器读 ModConfig.dll 的 IL，再对照官方源码。ModConfig 的下拉项（包括 `AddBoolDropdownList`）实例化的是官方 `OptionsUIEntry_Dropdown`，ModConfig 只在创建时 `SetText` 一次说明文字。
    - 官方组件在 Awake、OnValidate 和每次切语言时，都把标题重设为 `("Options_" + provider.Key).ToPlainText()`。这个键没人注入，于是显示成 `*Options_BossRush_xxx*`。
    - ModConfig 自己的滑块条目 `OptionsUIEntry_Slider_Mod.RefreshLable` 是空操作，标题一直是说明文字，不受影响。
  - 修法：
    - 新增 `Localization/ModConfigOptionLocalization.cs`。注册点改为 `Label(配置键, 中文, 英文)`：返回当前语言的文字给 ModConfig，同时登记下来并注入 `Options_<配置键>`。中英文仍只写在注册点一处。
    - `Inject()` 挂在 `InjectLocalization_Extra_Integration()`。宿主在切语言时会重调这条注入链，而且宿主的切语言回调比任何下拉项订阅得都早，所以先注入、后读取，读到的是新语言。
    - `ResetStaticCaches()` 挂在 `IntegrationRuntimeModule.OnDestroy`。
  - 覆盖范围：
    - 面板上实际显示的 12 个下拉项全部改完：8 个布尔开关、成就快捷键、宿命回响放弃快捷键、友好 NPC 名牌、鸭生无常开关。
    - 词缀锻造、图鉴、日报、遗种巢四个总开关的注册函数没有调用方（总开关恒开），也一并统一。
  - 已知限制：
    - 下拉选项文字（如名牌的「1 不显示」）仍在注册时按当时语言定稿，切语言后要重启才会跟着变。
    - 布尔项的「True / False」是 ModConfig 写死的，不归我们管。
- 新守卫 `ModConfigOptionLabelLocalizationGuard`：
  - 扫正式编译清单里所有 add*Bool* / add*Dropdown* / add*Toggle* 的 `.Invoke` 注册点（共 16 处），说明文字必须经 `Label`。
  - 同时核对键前缀 `Options_`、登记与重注入、挂载点。
  - 反向验证：布尔项退回 `L10n.T`、内联标题退回 `L10n.T`、注入链漏挂、前缀写错，四种破坏都转红，按 SHA 还原。
- 夹具：`LegacyArenaEntry` 编译 `IntegrationRuntimeModule.cs`，补了 `ModConfigOptionLocalization.ResetStaticCaches` 的空替身。
- 验证：
  - 全量守卫 789/789 PASS。
  - 隔离回归 PASS：DynamicItemInitialization、EquipmentConfiguratorRegistry、LegacyArenaEntry、ModuleOwnerCleanup、PhantomScytheLocalization、AchievementRuntime、AudioRuntime、BossHealthScaling、DailyReportHostUI。
  - Dev 构建 0 错误，已部署；游戏目录 DLL 与 `Build/BossRush.dll` 一致（`DBFEF456B76E25FD…`），`check_dll_identifiers --expect present` PASS。
- 待办：
  - owner 复跑 F3 看 BOSS_MAP_BEACON、ZOMBIE_CROWD_NAVIGATION，并在 ModConfig 面板切一次语言看标题。
  - 交付前换回正式构建，用 `check_dll_identifiers --expect absent` 实查。
