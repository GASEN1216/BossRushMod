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

## 2026-11-25 成就页截图与水墨 UI 复核全修（CR-2026-11-25-022～038，014 复开改正；COMPAT；L2 + 正式真编译；L3 待 owner）

- 依据：owner 成就页截图「你看还有这些问题，请你再次确保UI显示都正确的哈」。先按截图几何定根因，再分三路只读复核全部水墨界面，确认项全修，C4、C8 两条核实不成立（理由见 `CODE_REVIEW_FINDINGS.md` 同日节）。
- 共享库：
  - 内容节点宽度：成就、Boss 池、图鉴三处手搭 ScrollRect 的内容 `sizeDelta` 归零（022）；新守卫 `RectTransformDefaultSizeGuard` 拦住以后再漏设（反向验证三处转红，按字节还原）。
  - 底槽与细条：共享滑条、共享滚动条槽改淡金 `Divider`（023）。
  - `BossRushInkSkin.CreateSeal`：边距归零、自动缩字下限不超过上限，英文印最低 7（035）。
  - `StampSeal` 入场动画没走完就不震（`BossRushUIEntranceAnimation.IsPlaying`，029）。
- 调用方：成就 / 图鉴 / 收藏册 / 遗种巢 / Mode H 诊断条底槽改 `Divider`（023）；Mode H 钟窗口与选手详情、伴宠经验、随机事件、Mode G HUD 细条填充改纯色，节拍器指针改 `SolidBar`（024）；孵化卡 224 见方、中心 152（025）；远征总结轴身换古铜、正面名字让出结果印（026）；天空岛 HUD 竖条挪到 x 9–14（027）；丧尸投资标题金笔左对齐 240 宽（028）；Steam 成就弹窗落印不震弹窗（029）；日志标题金笔位置取常量、英文标题笔身同步收窄、卷首朱笔按字宽让位（030）；灯箱遮罩可点暗处关闭、去掉整屏金边（031）；许愿台先排版再放墨（032）；许愿墨环套在中奖格上（033）；邸报三张深色图标垫浅纸（034）、「阅」印缩到 24 斜钤右上角并随跨期收走（036）；图鉴刻度与变异词条强调笔倍率按宽度换算（037）；Boss 池行底补 α 0.3 细边（038）。
- 台账：两本台账将超行数上限，先把已闭环旧节逐字归档——修复流水 11-05～11-06 潮闸镇八节 → `archive/FIX_TRACKER_2026-11.md`（新建），9 月四节 → `archive/FIX_TRACKER_2026-09.md`；审查台账 10 月九节 → `archive/CODE_REVIEW_FINDINGS_2026-10.md`。带 Open / UNVERIFIED 的节留在正文；「旧文件每一非空行要么在正文要么在归档」核对 0 丢失。
- 验证：
  - 守卫：全量 `python tools/run_guards.py` `PASS=797 NEW-FAIL=0 KNOWN-RED=0`（含新守卫）；回填台账后 `--changed-only` 与 `LedgerSize` 复跑。
  - 正式编译：去掉 `BOSSRUSH_DEV_BUILD` 后 `& "$PWD\compile_official.bat"` 0 错误 0 警告，81 个资源包 SHA-256 校验通过；`Build\BossRush.dll` 与游戏目录同为 `DF819996F49A18A63D176A37DE791DA799D8FB7A401BC5510ADA8F31F7AA0242`，两份 `check_dll_identifiers --expect absent` PASS。
  - 隔离执行回归：ManualSeptemberReview、AchievementRuntime、AchievementIcons、BossFilterRuntime、DailyReportHostUI、ModeGCombat、ModeHPlayerFlow、ModeHReviewFixes、PetNestCompanionActivation、RandomEventTempo、ReloadMetronome、SharedModalInput、SkyIslandHudPolicy 等 17 个 17 PASS。
  - 未进游戏，以下为 L3 待 owner。
- L3 实机清单（正式构建；不合格即记回本节）：
  - [L3-INK-16] 成就页（L 键）：卡片左侧图标完整，右侧「已授」印与「√ 已领取」完整；每张卡四边墨笔边都在，卡与卡之间不再是两道孤立金线；统计栏进度条看得见淡金底槽，填充在槽里。不合格：图标或印章被切、统计栏只有一截金色胶囊。
  - [L3-INK-17] Ctrl+F10 Boss 池：列表行左右不被切，行与行之间有一道淡淡的细边分开；勾选 / 悬停只改行底颜色。不合格：行越出面板、整片连成一块。
  - [L3-INK-18] 图鉴与收藏册：进度条有淡金底槽；图鉴里程碑刻度是细竖笔，不是压扁的墨团；图鉴「已击败」英文印读得出 SLAIN，成就 DONE、成就弹窗 RARE / FEAT 不带省略号。
  - [L3-INK-19] 遗种巢：孵化揭晓「遗种破壳」下的金笔完整露在卡片上方；远征总结卷轴上下轴身是古铜色；翻牌正面长名字不压右上角结果印；伴宠 HUD 经验细条连贯、不断成虚线。
  - [L3-INK-20] HUD 细条：鸭王杯钟窗口与选手详情血条、随机事件进度、Mode G HUD 进度条、装填节拍器指针都是连贯实线，切分辨率不闪；天空岛 HUD 卡片左侧竖条不压卡片墨边。
  - [L3-INK-21] 冒险家日志：连续切换 5 篇以上，标题下金笔始终在标题正下方、长度完整；切英文后长分类名（EQUIPMENT & POWERS）两侧朱笔不压字；点开插图后点暗处能关，屏幕四边没有一圈金线。
  - [L3-INK-22] 许愿台：进游戏后第一次打开，标题金笔紧贴标题、有墨晕；许愿揭晓时墨环套在中奖格上。
  - [L3-INK-23] Mode G 宿命回响入场页：开场动画没放完就点契约卡，卡片最终回到原位，不停在半路；Steam 式成就弹窗落印时弹窗不跳。
  - [L3-INK-24] 邸报：期号、截止、提示三处图标看得清（身后有浅纸底）；签到后「阅」印斜钤在格子右上角，不压天号。
  - [L3-INK-25] 丧尸投资页：标题下金笔从标题左缘起笔，不伸到余额下面；任一共享滚动条与滑条能看见淡金底槽。

## 2026-11-25 水墨 UI 审查全修（CR-2026-11-25-002～021 与线索、顺带项；COMPAT / SAFE；L2 + 正式真编译；L3 待 owner）

- 依据：owner「等它停下就全修」。另一会话停下后改；只动本批的行，不碰别的会话同文件里的其它改动。
- 共享库（一处改、全项目受益）：
  - `BossRushInkSkin`：新增 `CreateVerticalBrushStroke`（普通 Image + 竖笔贴图，代替转 90° 的遮罩笔，010）；`AddInkFrame` 复用主题按钮边时换回原图（004）；新增 `CenterInParent`，`StampSeal` 墨环按印章实际中心落（012），可选不出声（016）；印章、墨环、余烬粒子一律 `ignoreLayout`（006）。
  - `BossRushInkWidgets`：`AddLeftOrAlignedStroke` 先摘下再销毁旧笔（007）；`PlayInkSurfaceOpen` 不再多放一滴墨（011）；`CreateHeaderTitle` 框高不低于字号×1.45+4。
  - `BossRushInkTheme.SpawnOpenBloom`：固定中心锚点、按面板实际矩形定位（拉伸 / 非中心轴心面板不再成全屏暗斑）。
  - `IntegrationUIFeedback`：关闭淡出与复位不写根画布缩放（成就、收藏册、图鉴的根画布由 CanvasScaler 驱动）。
- 调用方：日志正文挂到 pagesGroup、右栏不再抄左栏偏移、书缝与竖分隔改竖笔、图库页脚框高 20（002 / 010）；宿命回响三处标题金笔锚顶边（008）、「契合」印 40 见方上移（021）；节拍器判定窗口纯色硬边（009）；身份色条读强调竖条实际位置排在右侧、竖向拉伸，立绘与文字随之右移（013）；孵化标题上移 16（014）；远征翻下一张前熄余烬（015）；一键领取只第一枚出落印声、收藏册只在点卡时出墨环与笔扫、邸报不再双响（016）；看图器印章挪到图上层、开着换图重画标题金笔（017）；邸报纸色在皮肤之后设、`ButtonIdle` 取实际铺的 `CinnabarFill`（018）；危险键字色按落下的底色算（019）；天象行先藏再淡入（020）；遗种巢 / 鸭王杯 / 许愿输入框选中改 `WarningText`（005，照 UI 共识）；Codex 详情、宿命回响三面板、鸭王杯恢复页删掉多放的一滴墨（011）；报头让出印宽（线索）；友好名牌不关名字底下的回退字形（线索）。
- 顺带：天空岛警示线高度常量改 5；出征令 HUD 静态缓存注释改成与 `Hide()` 一致；`Common/UI/AGENTS.md` 补「滚动列表用共享库」例外并记 `docs/ai-docs-migration.md`；repowiki《UI 系统集成》附录五补「审查全修后的用法约定」。
- 003 撤回：19 张插图都在已部署的 `production_icons` 包里（UnityPy 列包 0 缺，包与游戏目录 SHA-256 一致），正式构建按路径取图走包、不读散图，审查时只查了散图目录。`WikiImageAssetGuard` 加判据 5「游戏内插图都登记进 production_icons 清单」，防真正会漏的那种情况。
- 守卫：`WikiImageAssetGuard` 加判据 5；`DailyReportPresentationGuard` 加「纸色在皮肤之后设 / ButtonIdle 是 CinnabarFill」；`FriendlyNpcNameplateGuard` 改为断言跳过名字整棵子树。三处都做了反向验证（破坏转红，按字节还原后 SHA-256 一致）。
- 验证：
  - 守卫：全量 `python tools/run_guards.py` `PASS=796 NEW-FAIL=0 KNOWN-RED=0`；回填台账、补夹具替身后 `--changed-only` 与 `LedgerSize` 复跑通过。
  - 正式编译：去掉 `BOSSRUSH_DEV_BUILD` 后 `& "$PWD\compile_official.bat"` 0 错误 0 警告，81 个资源包 SHA-256 校验通过；`Build\BossRush.dll` 与游戏目录同为 `69E867781C2C2595170BF3DC0D16FE18A1759A23A6072B000F8CB14141AE4B9D`，`check_dll_identifiers --expect absent` 两份都 PASS（无 Dev 标识）。
  - 隔离执行回归：相关 17 个夹具 17 PASS。`ManualSeptemberReview` 首跑红：另一会话给孵化揭晓新增 `PlayInkResultAccents()`，夹具只抽 `ShowResult` 等五个方法，不认识它；在夹具 `Stubs.cs` 补惰性替身（与 `PlayRevealBurst` 同类，纯表现），复跑通过。
  - 未进游戏，以下为 L3 待 owner。
- L3 实机清单（正式构建；不合格即记回本节）：
  - [L3-INK-01] 冒险家日志任翻一篇：两栏正文都在纸面内，纸中间有书缝、左栏典籍 / 篇目之间有竖分隔。不合格：正文越出纸边或压到页脚线，纸中间没有书缝。
  - [L3-INK-02] 装填节拍器：金色判定窗两端是硬边，宽度与实际判定一致。不合格：两端发虚、看着比判定窄。
  - [L3-INK-03] 遗种巢异色 / 炫彩崽的卡片与伴宠 HUD：两条身份色条都看得见、贯通卡高，立绘和文字不压色条。不合格：只剩一色或色条只到半高。
  - [L3-INK-04] 孵化揭晓：「遗种破壳」标题与金笔完整，不被卡片挡；远征翻牌出现阵亡后，后面归巢的崽与卡背不飘红灰余烬。
  - [L3-INK-05] 许愿台连开三次：标题下始终只有一道金笔；许愿成功后「愿成」印不在面板末尾多出整宽金条，粒子不排成一列，再开面板不冒火星；抽奖指针主线可见。
  - [L3-INK-06] 成就页一键领取多个：只响一声落印，墨环落在各自印章上（不在卡片中部）；收藏册打开、切系列时无声无墨环，点卡才有。
  - [L3-INK-07] 邸报：签到只响一声；切英文后报头 "THE DUCKOV DAILY" 不压右侧「NEWS」印；纸面是暖宣纸色，签到按钮是朱砂底。
  - [L3-INK-08] 宿命回响入场页、弃局页、战报：标题金笔紧贴标题下方，不横穿说明或契约卡；选中卡的「契合」印不压说明首行右端。
  - [L3-INK-09] 任一带危险键（朱红底）的确认框：危险键文字是浅朱色。不合格：宣纸白字。
  - [L3-INK-10] 出征令变天：天象行直接淡入。不合格：先整行显示、突然消失、再淡入。
  - [L3-INK-11] 2560×1440 或 4K：反复开关成就、收藏册、图鉴，关闭时不闪、不缩错。
  - [L3-INK-12] 友好 NPC 名牌：带回退字形的名字（生僻字、日文假名等）完整显示，不缺字。
  - [L3-INK-13] 看图器：「墨藏」印在图片上层；开着时切换图片，标题金笔宽度跟着新标题变。
  - [L3-INK-14] 日志目录卡、出征令、确认框、成就页的按钮：墨笔边是粗笔触，不是细丝；遗种巢当前崽、鸭王杯选中卡、许愿输入框获得焦点时的描边明显比未选中亮。
  - [L3-INK-15] 打开宿命回响、鸭王杯恢复页、图鉴详情、看图器：只有一层墨晕，没有全屏暗斑；天空岛警示字幕下的警示线约 5 像素高。

## 2026-11-25 文案去 AI 味与机制对齐（COMPAT；不改 Key / TypeID / 存档；L2 + 正式隔离真编译；L3 待 owner）

- 依据：owner 2026-11-25 审定的文案优化方案（同条数改写，梗、彩虹字、颜文字与配色保留；机制照代码写，不许诺没有的东西；中英逐句对应）。
- 第一次提交 `9d2f73ab`：
  - 路牌主交互与长按改为「出征令」，彩蛋「哎哟~你干嘛~」降为子选项、原文不动；两类子选项原样提到 `Interactables/BossRushSignOptionInteractables.cs`。
  - Mode E / F 带阵营旗或血猎收发器却没脱光时，提示写明是哪件挡住，仍放行进标准竞技场（`NotifyBloodHuntBlocked`，D 的提示压 8 秒）。
  - 小满经 `PermanentDuckNpcRegistry.AllowsAutoSpawn` 只在 Dev 构建自动出现（含配偶恢复），F3 照常刷；JSON 与存档不改。
  - 设置标题写清作用；成就与宿命回响热键加「禁用 / None」（存 0，不再退回 L）。
  - 丧尸投资卡与保险卡按代码写实（保住的是首次领保险时背包第一件）；报错给下一步，英文货币 `$`，贝壳官方英文名 Seashells。
  - 叮当 123 行、羽织 120 行、天空岛居民 66 句改写，条数不变，「人类」清零；README 中英更新到 v2.6.2，掉落保底改为 Q5+、最大生命超过 250。
  - 新守卫 `TestNpcDevOnlySpawnGuard`、`AchievementWikiStatsGuard`、`NpcDialogueHumanWordGuard`，均做反向验证。顺带收入另一会话已改好的成就 Wiki 统计行（46 个、奖金合计 20,640,000），新守卫依赖它。
- 本次补完（当时文件在另一会话的未提交改动里，只改本批的行、只暂存本批的行）：
  - `WavesArenaRuntimeModule_BossSpawning.cs` 第三处 Boss 池为空的提示改指「Boss池设置」；`ArenaExpeditionTuning.cs` 悬赏令「不计通关成就」改为「不计通关/无伤/速通成就」（与 `ExpeditionCountsForClearAchievements` 一致）。
  - 新守卫 `BossPoolHotkeyHintGuard`：带 Ctrl+F10 的提示必须写明「Boss池设置」/ Boss Pool Settings，并核对窗口标题；三处破坏转红、只改注释不误报，文件按字节还原。
  - Wiki 中英：装备 / 武器 / 模式 / 系统页的模板小标题「这是啥？/ 这是什么 / What Is It?」与「怎么进？」改为武器定位 / 装备定位 / 玩法机制 / 入场条件 / 概述（Role / At a Glance / How It Plays / Overview）；六处口水句改写，婚后送戒指改按代码写递增扣分；新手路线、首局指引、模式总览、无间炼狱入场改为「出征令选阵容」；地图数补潮闸镇与末班编组站；成就大全 19 条描述按出征令后的计数口径；配置总览补禁用热键、Q5+ 保底条件、倍率影响反应与伤害上限、烟花巡游不占次数；后山页引用的设置旧名、逆鳞开场句同步。生成页按同一行手改，没跑整站同步。
- 验证：快照（HEAD + 本批）单独正式编译 0 错误；全量守卫与 HEAD 基线比无新增红项；相关执行回归通过；`npx vitepress build docs` 通过。游戏目录 DLL 未动。
- L3 待 owner：①竞技场路牌提示为「出征令」、长按开面板，子选项仍能生小鸡；②阵营旗 + 背心进竞技场有具体提示且能进；③ModConfig 成就热键选「禁用」后按 L 不开面板；④正式构建基地里没有小满；⑤叮当、羽织、岛民气泡与丧尸卡面无方块字、不溢出；⑥出征令选短征时悬赏令那行写「不计通关/无伤/速通成就」且不溢出框。

## 2026-11-25 出征令困难 / 噩梦战规机制化：天象、诅咒、天灾、首领词缀、焚城（COMPAT，不改存档；L2 + Dev 隔离真编译；L3 待 owner）

- 来由：交接单「出征令困难 / 噩梦战规机制化」分四批（① 天象 + 诅咒，② 天灾 + 临时地形，③ 首领词缀 + 额外掉落，④ 焚城）；owner 追加「所有特效交互逻辑都要高级高端大气史诗感，不要塑料廉价感」。
- 各档战规（悬赏令与 Wiki 标准模式页同口径）：
  - 轻松 / 标准：只换天色（每 3–4 波），不改数值。
  - 困难：磨刀、凶相（1 条词缀，压轴 2 条）、厄运（轻）、急行军、天象无常（每 4–5 波变天）、天灾（30–45 秒一阵）。
  - 噩梦：杀心、凶煞（3 条，压轴 4 条）、失明、断补、血债、厄运（重）、急行军、焚城、天翻地覆（每 2–3 波变天）、天灾连环（15–25 秒一阵，25% 叠两种）。
- 结构：新目录 `WavesArena/Trials/`（13 个 .cs，全部登记 `compile_official.bat`）。局内服务对象 `ArenaTrials` 的唯一 owner 是 `WavesArenaRuntimeModule_Expedition`：开局 Begin、收局 End，开波 / 收波 / 首领登记经 `ArenaTrials.Notify*` 转入；不是出征令的局不建对象，每帧零成本。各部分按 Sky → Curses → Hazards → Affixes → FireRing 的固定顺序驱动；伤害一律经 `ArenaTrials.HurtNeutral`（不吃难度倍率、不看护甲），属性修饰记在 `ArenaTrials` 的记录表里，Shutdown 逐条摘。没有新增 ModBehaviour partial，也没有新增 `ModBehaviour.Instance` 引用。
- 取舍与理由：
  - 天象全部自绘，不调官方 `WeatherManager`：官方雨天会改元素系数，等于暗改数值。
  - 天灾做了九种（交接单写的是八种），九种都能被抽到；暴雨减半毒雾 / 熔缝。首领只吃天灾三成伤害，免得天灾替玩家打 Boss。
  - 词缀身体是首领预设的小号复制（亲卫 / 影从体型 0.6、生命为首领上限的 12%、伤害 ×0.5、主将倒下随之散去）；内容 Boss 没有可复制的预设，只挂身法 / 死相两类。
  - 双生一对最多拉起 2 次，否则两只轮流倒下永远打不完；分身 / 双生压收波上限 150 秒，超时散掉剩下的身体照常收波（兜底防卡波）。
  - 亡魂、殉爆不随收波消失，各自走完时长才收（下一波开打也不打断），收局 Shutdown 时一并收掉；伤害都能翻滚躲开。
  - 额外掉落：挂 1–2 条词缀的首领本体多掉 1 件，挂 3–4 条的多掉 2 件，从它自己的掉落池出；身体一律 0、死了不掉箱。
  - 焚城只烧玩家（不让首领被风筝到圈外烧死）；圈心是刷新点重心贴 NavMesh，落不下改用最近刷新点；半径取最远刷新点（开波时玩家更远就按玩家）+10 米，下限 24 米；开打 30 秒起用 14 秒收到 60%（压轴 40%），收紧前 6 秒地上与 M 图先画落点圈；圈外每 0.5 秒结算一跳，合每秒 4% 生命上限的火伤，翻滚躲不掉；收波 4 秒退去。
- 表现（按「史诗、不塑料」做）：天象横扫是墨书天象名加一方朱印、一声低钟；焚城是三笔地面火线（焦痕、余烬床、炽缝），火舌、浓烟、火星只在玩家看得见的那段弧上发，配三盏随噪声明灭的暖光；燃起从离玩家最近的点向两头烧合拢；收紧时战鼓、合拢时盖印；屏幕热浪画在 `ArenaExpeditionHud` 色调层，跟官方 HUD 显隐与暂停双门。M 图用两枚官方区域 POI（火圈、落点）。
- 第四批完成后请独立审查（只读代码），报 6 个问题和 1 个推测，全部修了：
  1. 词缀身体的血量基准与狂暴体型取得太早：首领入场通知在变异词条挂上之前（`LegacySpawn` 先乘战帖并通知、后 `MutatorManager.ApplyToEnemy`）。现在身体血量在落地登记时按首领当时的生命上限折算（`MasterMaxHealth` 现读，首领倒下时再读一次，读不到用上次的值）；狂暴以进入狂暴那一刻的体型为底长大，收尾也还原到它。巨灵兵首领狂暴不会再先缩回 1.0，群鼠首领长到 0.75×1.3。
  2. 燃起最后一帧没补画整圈：帧率低于约 40 时火墙停在开口的弧上，一直到 30 秒收紧才补上。现在燃起结束的那一帧也重画（`wasIgniting`）。
  3. 双生拉起途中幸存者倒下，先演了「封住」，被拉起的那只却照样落地、压着收波。现在这一对封住后，在路上的那只落地即散（`pairSealed`）。
  4. `OnBossSpawnFailed` 两处推波和批量刷怪最终校验绕过了压收波，同波另一只首领刷不出来时会把先倒下那只的分身一起收掉。三处都补了 `ExpeditionHoldsWaveEnd(null)`。
  5. 燃起火头按帧发粒子：144 帧时占满火舌粒子上限，30 帧时只有一半。改按秒计量（每个火头每秒 54 条火舌、22 颗火星）。
  6. 退场把关着的灯以旧亮度重新点亮，在原位置闪一下。现在关灯前先把亮度清零。
  7. （推测）身体的生命修饰记录只在收局时摘，无间长局会越攒越多。现在身体移出列表时一并丢掉它那条记录（`ForgetBodyAt`）。
  - 另附 HUD 一处：HUD 不在时焚城的第一次收紧连鼓声都没有。`PlayOmenSweep` 改为返回是否真的演出来，演不出来就只擂鼓、下回再写横扫。
- 守卫：新增 `tests/ArenaTrialsGuard.py`，覆盖 owner 与生命周期、补丁早返、各档开关、天象、诅咒、天灾、词缀、焚城与编译登记 11 组不变式；夹具 `ArenaHostRemainder/Stubs.cs` 跟着 `ApplyExpeditionTierToSpawnedBoss` 签名补。反向验证 112 条，全部实跑转红、按字节还原并核对 SHA-256：① 20、② 21、③ 28、④ 26、审查修复 17。
- 验证（最后一轮，审查修复之后）：
  - `python tests/ArenaTrialsGuard.py` PASS；`python tools/run_guards.py --changed-only` PASS=475 NEW-FAIL=0 KNOWN-RED=0。
  - Dev 真编译在隔离签出（HEAD 9d2f73ab + 本条文件，`GAME_PATH` 指 Managed 拷贝）上 0 错误。
  - 提交 dab03116 之后在主工作区正式构建并部署：0 错误，81 个资源包 SHA-256 校验通过；游戏目录 `BossRush.dll` SHA-256 `4139F1D5796FCBEEE2FA12AFDE37E89A129865B989E80352F87C212DC29596B7` 与 `Build/` 一致，`check_dll_identifiers --expect absent` PASS。主工作区里另一个会话未提交的 UI 水墨升级与 Wiki 插图改动也编进了这个包。
  - 本条涉及的文件：`WavesArena/Trials/`（13 个新文件）、`ArenaExpeditionHud.cs`、`ArenaExpeditionTuning.cs`、`ArenaInkTitleCard.cs`（只加 `Playing`，变天横扫等标题幕收完再出）、`WavesArenaRuntimeModule_` 的 BossLootEvent / BossSpawning / Expedition / LegacySpawn / Tick / WaveDeaths、`compile_official.bat` 的 13 行 Trials、`tests/ArenaTrialsGuard.py`、夹具 `ArenaHostRemainder/Stubs.cs`、Wiki 四页、repowiki 一篇。
  - 执行回归 15/15 PASS：ArenaHostRemainder、AuditModeLifecycle、LegacyArenaEntry、ModuleOwnerCleanup、HostMapArenaOwners、WavesArenaPresetWeight、BossRewardDelivery、ModeDEntryOwnership、ModeRuntimeDispatch、ModeDestroyLifecycle、EnemyRecoveryRuntime、AchievementRuntime、AudioRuntime、EclipseBloomRuntime、EntryAndReforgeCompatibility。
  - 文档：Wiki 中英「标准 BossRush 模式」新增「战规细则」节、各档条目改写，「变异词条」页改成只有轻松借妙手回春；`npm --prefix wiki-site run build` 通过（会重写受跟踪的生成页）。repowiki《标准 BossRush 模式》加 2026-11-25 一段和 6 个文件引用。
- 遗留：
  - repowiki《难度级别系统》第 31 行的出征令描述已过时，但这份文件已被另一个会话暂存，本条没有动。
  - 局内表现、手感与数值都没有实机采样，性能也没测。
- L3 待 owner（游戏目录已是上面那个正式包；正式包里没有 DevLog，全程看屏幕即可，不需要截图）：
  - T1 天象：标准档打 8 波，每 3–4 波天色换一次，数值不变。不合格：天色不换，或伤害 / 移速有变化。
  - T2 变天横扫：困难档变天时，屏幕上方出现墨色横扫（天象名 + 朱印 + 低钟），屏幕右侧中线偏上、战帖印下方的「天象 · 名」一行随之更新。不合格：横扫和标题卡叠在一起，或那一行没换。
  - T3 雾天：困难档遇到雾，雾里的敌人在玩家视野里被遮住，散雾后恢复。不合格：雾里的敌人照常清楚可见，或雾散后 AI 仍然半瞎。
  - T4 推力类天灾：站着会被推动，翻滚中不被推，收波当帧停止推。不合格：翻滚中被推，或收波后还在推。
  - T5 词缀名缀：困难档首领血条名字前面有彩色词缀名（如「分裂 」），不截断、不显示 `*BossRush_*`。不合格：缺字、出现省略号或键名。
  - T6 分裂 / 双生压波：打倒带分裂的首领后出现两只分身，分身没打完不进下一波。不合格：分身还在就收波，或分身全倒后 10 秒内还不收波。
  - T7 双生拉起：只打倒一只，10 秒内地上倒计时符阵转满，那只半血站起来；同一对最多站起 2 次；拉起途中打倒另一只，演「封住」且不再有身体站起来。不合格：站起第 3 次，或封住后仍有双生落地。
  - T8 护驾：三名亲卫在时首领明显难打（减伤 80%），打掉最后一名时首领身上的护罩碎裂。不合格：亲卫全倒后仍然减伤。
  - T9 闪现：首领蓄势约 0.5 秒后落到玩家身后约 2.6 米，落点在地面上，不卡墙、不悬空。不合格：落进墙里、掉下地面或闪到别的楼层。
  - T10 狂暴：首领半血时 0.6 秒内平滑长大到 1.3 倍、移速加快。另开一局带巨灵兵（以及一局带群鼠），以开局体型为底长大。不合格：先缩小再长大，或长完小于开局体型。
  - T11 亡魂：首领倒下后亡魂追玩家约 15 秒，翻滚能躲开碰撞伤害。不合格：亡魂穿墙瞬移，或翻滚中仍然掉血。
  - T12 殉爆：倒地 3 秒后爆炸，地上的预警圈与实际伤害范围（6 米）一致。不合格：站在圈外挨炸，或站在圈内没事。
  - T13 额外掉落：挂 1–2 条词缀的首领多掉 1 件、3–4 条的多掉 2 件；分身、双生、亲卫、影从死了都不掉箱。不合格：身体掉箱，或件数不对。
  - T14 焚城燃起：噩梦开波时火线从离玩家最近的点烧向两头，约 3 秒合拢成整圈，不留缺口。不合格：留缺口，或从远端起火。
  - T15 预告与收紧：开打 24 秒时地上与 M 图出现金色落点圈；30 秒时战鼓响，首次收紧（与压轴）有「焚城」横扫，14 秒收到落点圈，合拢时盖印。不合格：M 图没圈，横扫与标题卡重叠，或第一次收紧时没有鼓声。
  - T16 圈外灼烧：站到圈外，每 0.5 秒掉一跳火伤，屏幕四周出现橙红热浪晕，回到圈内后逐渐消退；敌人站在圈外不掉血。不合格：圈内也掉血，翻滚能躲开灼烧，或敌人被烧。
  - T17 退去与清理：收波后火墙 4 秒内退去、热浪归零，M 图上两枚圈都消失；切图或中途退出不残留火线和灯光。不合格：残留任何火线、光斑或 M 图圈。
  - T18 性能：噩梦第 10 波以后（天灾 + 焚城 + 4 条词缀同屏）帧率与不开出征令时对比。本条未采样，没有数据。

## 2026-11-26 路牌出征令不见了，只剩「哎哟~你干嘛~」（COMPAT；L2 + 正式真编译；L3 待 owner）

- 依据：owner 反馈「出征令选项现在没有在路牌上出现了，现在只有哎哟你干嘛了」。
- 根因：`9d2f73ab` 把生小鸡 `BossRushEntryInteractable` 挂成路牌子选项，它的 Awake 沿用旧写法把自身碰撞体置为 `enabled = true`（其余子选项都关掉）。该碰撞体与路牌碰撞体同点、同在 Interactable 层；官方 `CA_Interact.SearchInteractableAround` 按碰撞体距离取最近、平局取先到，常选中这个非组交互，菜单只剩它一项，出征令主交互与交互组整体不可见，长按也走生小鸡。
- 修复：`Interactables/BossRushSignOptionInteractables.cs` 生小鸡子选项改为关闭自身碰撞体，只经路牌交互组菜单出现。
- 守卫：`ArenaExpeditionOrderGuard` 新增 `[Entry]` 断言；反向验证（改回 `true` 转红，按字节还原后转绿）。
- 证据：`--changed-only` 守卫 PASS；正式真编译成功，`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `D44FEE84…DEF2`。未进游戏。
- [L3-SIGN-01] 进竞技场走到路牌：主交互名是「出征令」，切换可见「哎哟~你干嘛~」；长按主交互打开出征令面板。不合格：只有「哎哟~你干嘛~」一项，或长按直接下蛋。

## 2026-11-26 外部复审第二轮四项（CR-2026-11-26-005～008；COMPAT；L2 + 正式真编译；L3 待 owner）

- 依据：对 f32a1bd4 的外部复审四条，逐条核实成立；owner 原话「全部修复」。根因与证据见 `CODE_REVIEW_FINDINGS.md` 同日第二轮节。
- 启动：宿主 Awake 的 `RegisterRuntimeModules`、Start 的 `StartIntegrationRuntime` 改为单行隔离；`BossRushStartupGuard.CompleteStart` 在 Start 末尾打印启动自检，`CompleteAwake` 只接装备抢救。
- 迟到激活：`BeginAwake` 以 `LevelManager.Instance != null` 判迟到（关卡在加载也算）。
- 装备抢救：重建完成后 `SameContext` 核对存档槽、关卡、主角、角色物品与原父物品，变了就作废；孤儿扫描改 `FindObjectsByType`（含未激活、不排序）。
- Harmony：`FindHarmonyCopies` 验文件头、前置第一、版本从高到低；`EnsureHarmonyLoaded` 逐个尝试。
- 守卫：`HostStartupIsolationGuard`（22 探针）、`EquipmentRescueEvidenceGuard`（18 探针）同步；`CustomBossArenaPresetAwakeRegistrationGuard` 的 Start 精确比较随写法更新，顺序不变式不变。
- 夹具：新增 `EquipmentRescueTiming`（登记进 `tools/run_runtime_regressions.py`，五个用例，四种生产回退都红在预期断言）；`HostDestroyOwnership` 抽取真实 Start，加两种抛错用例，三种生产回退都转红。生产文件均按字节还原、SHA-256 一致。
- 证据：正式真编译 0 错 0 警告，`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `9C2236AE…4470`，Dev 标识缺席；全量守卫 800 PASS；22 个相关隔离回归 PASS；Mono 六种目录布局实测见台账。未进游戏，未读写玩家存档。
- repowiki：《运行时模块系统》《物品注册表与动态加载》2026-11-26 节就地改为现行行为（不再写「RegisterRuntimeModules 保持直调」）。

## 2026-11-26 玩家反馈两项：重进加载不出来 / Mod 装备消失；「云上的坐标」交不了（CR-2026-11-26-001～004；COMPAT / OPERATIONAL；L2 + 正式真编译；L3 待 owner）

- 依据：两条玩家反馈；owner 原话「问题1已经反复出现多次请你看看如何一次性解决？结合"鸭科夫源码"文件夹」。外部审查意见作参考：读档前就绪门控、保留原始物品树、奖金幂等可重试、修正 Harmony 前置 ID。根因与证据见 `CODE_REVIEW_FINDINGS.md` 同日节。
- 钱：新增 `BossRushMoneyTransfer`。天空岛 `TryDeliverQuest`、成就 `TryPay`、征程章节 / 引导的发钱与退款、鸭王杯 `Commit` 统一按「官方返回 true 或余额确实变了即到账」判定。
- 装备：新增 `BossRushEquipmentRescue`；`NeedsFallback` 交出空壳前记一笔。
- 启动：新增 `BossRushStartupGuard`。宿主 Awake 五段改成单行 try/catch，结尾 `CompleteAwake`，OnDestroy 调 `Shutdown`；`RegisterRuntimeModules`、`runtimeModuleHost.OnAwake`、Start 保持直调，以满足既有结构守卫。
- 构建：`compile_official.bat` 的 HARMONY_MOD_ID 改为 3589088839；三个新 `.cs` 登记进编译清单。
- 守卫：新增 `HostStartupIsolationGuard`、`EquipmentRescueEvidenceGuard`、`MoneyDeliveryNetDeltaGuard`，以及共用的 `tests/guard_mutation_util.py`（内存变异探针，要求红在预期的那条断言上，不碰工作区）。`ModeHCashBetGuard`、`CampaignGuideLifecycleGuard`、`CampaignSkeletonGuard`、`ContentCashSnapshotGuard` 的锚点随调用同步，不变式不变；在工作区变异后确认转红，再按字节还原，SHA-256 一致。
- 夹具：`SkyIslandStory` 加 `AfterAdd` 两条用例；`HostDestroyOwnership` 覆盖启动顺序和三种阶段抛错；`DynamicItemInitialization` 断言「记一笔」；`ContentTransactions`、`F3AutotestJudges`、`SkyIslandValidationJudges` 补链接；README 写明替身边界。反向验证：天空岛、成就、鸭王杯 Pay-false 三条，把生产改回旧判定后都红在预期断言上。`TryDebit` 的「Pay 返回 false 但已扣」没有夹具经过，只有守卫覆盖。
- 证据：正式真编译 0 错 0 警告，`Build\BossRush.dll` 与游戏目录 SHA-256 同为 `F4AB0362…653E`，Dev 标识缺席；全量守卫 800 PASS；20 个相关隔离回归 PASS。未进游戏，未读写玩家存档。L3 清单见 `CODE_REVIEW_FINDINGS.md` 同日节。
- repowiki：《物品注册表与动态加载》《运行时模块系统》《天空岛剧情与持久化》《开发环境搭建》各补 2026-11-26 节。

## 2026-11-27 出征令改进三批：补强、天象双刃与新诅咒、加码阶梯（COMPAT；本地偏好 SCHEMA+；L2 + Dev / 正式真编译；L3 待 owner）

- 依据：复审后 owner 要改进方案，随后「都做，第三批搞成杀戮尖塔那种，战规简单到难排序，玩家自己选择加码。确保UI，交互逻辑，局内特效都是高端高级大气符合逻辑，具有史诗感」。
- 第一批（补强）：狂暴另加伤害 +25%；全场亲卫 + 影从共用上限 12；血债同一只敌人 0.6 秒内连中只记一次。`ArenaTrialsAffixes.cs`、`ArenaTrialsCurses.cs`、`ArenaTrialsTuning.cs`。
- 第二批（天象双刃与新诅咒）：雷暴下落雷劈敌 ×2 并演银色电弧（`ArenaTrialsHazards.HitLightning`、`ArenaTrialsFx.Smite`）；血月下倒下的波次首领多掉 1 件，掉落入口问到时演血月献祭（`ArenaTrialsSky.ClaimBloodMoonLoot`、`ArenaTrialsFx.BloodOffering`）；永夜压慢敌方反应 ×1.5 / 开火间隔 ×1.35，换天与收尾只在值仍是本战规写的那份时写回（`ArenaTrialNightDull`）。厄运池 5 → 8：回响（紫印收缩后再震，翻滚可躲）、沉疴（墨絮随身流血，翻滚即清）、破绽（玩家元素系数 ×1.15 / ×1.25，朱砂火星），新文件 `WavesArena/Trials/ArenaTrialsCurseActs.cs`。
- 第三批（加码）：新文件 `WavesArena/ArenaExpeditionRaise.cs`（梯子、`ApplyTo`、奖励、本地偏好两组键）与 `WavesArena/ArenaExpeditionRaiseRow.cs`（朱印台阶：逐枚落印、朱笔、褪印、加满燃余烬加金环与钟磬）；`ArenaExpeditionOrder` 带 `Raise`；`ArenaTrialsTuning.ProfileFor(tier, raise)` 复制后改；`ArenaExpeditionTuning` 加双参数休整 / 额外休整 / 烽烟圈 / 无间奖金 / 通关箱重载与 `RaiseRule`、`IsSuperseded`；模块经 `LiveExpeditionRaise`，通关记最高级、横幅写级数；面板左栏加高到 840、悬赏令加「加码」一节并略去被换掉的档位战规、立誓落级数小印；局内角标右上一枚级数小印。两个新 `.cs` 登记 `compile_official.bat`（CRLF 保持）。
- 守卫：`ArenaExpeditionOrderGuard` 新增 `check_raise`（梯子顺序、`RaiseRule` 按名对表、`ApplyTo` 十二级、复制语义、`LiveExpeditionRaise`、奖励与通关记录、面板接线），休整 / 烽烟圈 / 赏格断言随双参数更新；`ArenaTrialsGuard` 补厄运 8 种、新诅咒只经 `HurtNeutral` 且翻滚可躲 / 可清、不放碰撞体、血月 / 永夜 / 雷暴三处。反向验证 10 种改法（梯子换序、`RaiseRule` 错下标、删 `Clone`、焚城级不生效、悬赏令不略去、`LiveExpeditionRaise` 不认 Mode D、`CurseKinds` 改 5、沉疴不认翻滚、永夜无条件写回、雷暴不加倍）全部转红，按字节还原、SHA-256 一致后转绿。
- F3：`ARENA_EXPEDITION_TUNING` 加 `WishRaiseMismatch`（梯子 0/5/8/0、标准 +5 与困难 / 困难 +8 与噩梦机制逐项相同、共享配置未被改、急行军第 3 级与失明第 2 级、困难 +8 悬赏令 10 条、奖励、厄运 8 种都有名字）。
- Wiki / repowiki：`WikiContent/{zh,en}/mode/mode__mode_a.md` 与受跟踪的 `wiki-site/docs/{,en/}game-modes/standard.md` 逐段手改（加码一节、天象双刃、三种新诅咒、狂暴 / 召唤 / 血债），没跑整站同步；《标准 BossRush 模式》《难度级别系统》补 2026-11-27 段。
- 证据：全量守卫 800 PASS、0 新红；Dev 与正式真编译均 0 错 0 警告；正式 DLL 与游戏目录 SHA-256 同为 `C747A9EF…B1C9`，30 个 Dev 标识缺席；`ArenaHostRemainder`、`LegacyArenaEntry` 隔离回归 PASS；`vitepress build docs` 通过（未跑 sync）。未进游戏，未读写玩家存档。
- 工作区：`ArenaExpeditionTuning.cs`、`ArenaTrialsCurses.cs`、`ArenaExpeditionHud.cs` 等与别的会话未提交的改动并存，本次只动上面列出的段落；编译含那些改动。
- [L3-RAISE-01] 路牌打开出征令选标准：战帖卡下一排「不加 · Ⅰ–Ⅴ」，每枚下写战规名；点 Ⅲ，Ⅰ→Ⅲ 从左到右依次落印、只响一声、朱笔写到 Ⅲ；悬赏令出现「加码」一节列出三条、战帖大字旁落 Ⅲ 小印、赏格多一行「加码 Ⅲ：通关箱件数 +15%」；再点「不加」，印慢慢褪去。不合格：落印顺序乱、台阶与战帖卡或征程卡相叠、名字被截、悬赏令压到「等等 / 立誓」。
- [L3-RAISE-02] 选困难点 Ⅷ：最高一级燃起余烬、外圈金环、一声古钟；悬赏令列磨刀、急行军与八条加码，不再出现天象无常 / 厄运 / 天灾 / 凶相，整张不截字。不合格：被换掉的那几条仍在，或正文缩到读不清。
- [L3-RAISE-03] 选轻松、噩梦：加码一栏整体压暗，只写一句为什么不加码，点不动。
- [L3-RAISE-04] 困难加 Ⅱ 立誓：档印之后再落一枚 Ⅱ 小印；开局右侧角标右上有 Ⅱ；M 图不标首领烽烟圈；每 2–3 波变天。不合格：小印与档印同时落下，或 M 图仍有烽烟圈。
- [L3-RAISE-05] 标准加 Ⅰ 打短征通关：通关横幅带「加码 Ⅰ」；再开出征令，标准的 Ⅰ 上方有「最高」，并停在 Ⅰ。
- [L3-OMEN-01] 雷暴下把首领引进落雷：首领身上炸开冷银电弧、掉血明显多于平时。血月下打死波次首领：尸身一圈血色余烬升起，掉落多 1 件。永夜下敌人开火变慢、换天后恢复。
- [L3-CURSE-01] 回响：挨打处亮紫印、收缩约 1 秒后震一下，翻滚出圈不掉血。沉疴：挨打后身上墨絮跟随、按跳掉血，翻滚一次墨尘散开即止。破绽：挨打溅朱砂火星，同一下伤害明显变大。
- [L3-RAISE-06] Dev 构建跑 F3 `ARENA_EXPEDITION_TUNING`：PASS，`wrong` 里没有 `raise_` 开头的码。

## 2026-11-27 出征令战规复审三项（CR-2026-11-27-001～003；COMPAT；L2 + Dev / 正式真编译；L3 待 owner）

- 依据：owner「请你审核一下我们出证令做的那些改动，看看是否词条什么的都足够有趣多变并且都实装了效果也好」，随后「登记并全修」。根因见 `CODE_REVIEW_FINDINGS.md` 同日节。
- F3（001）：`DebugAndTools/F3GameplayValidationWishes.cs` 改战规条数、强制词条口径，加逐档战规开关、词缀抽取、血债补丁装上核对与清理后战规自毁；四个判定函数原样挪进新文件 `DebugAndTools/F3GameplayValidationExpeditionTrials.cs`，登记 `compile_official.bat`（CRLF 保持）。
- 血债（002）：`WavesArena/Trials/ArenaTrialsPatches.cs` 新增 `Drug.CanBeUsed`、`CharacterMainControl.UseItem` 两个前置。
- 词缀（003）：`WavesArena/Trials/ArenaTrialsAffixes.cs` 抽取提成 `RollInto`；`WavesArena/ArenaExpeditionTuning.cs` 凶煞一行改文案。
- 守卫：`tests/ArenaTrialsGuard.py` 补两个补丁目标、药品前置门控、提示前置只截「因血债不可用且含回血药」、`Roll` 只委托 `RollInto`、补齐循环在取类之后、文案不再写「四类各一」。反向验证 10 种改法（药品前置不认主玩家、药品前置放行、删掉药品补丁、提示不看可用性、提示判反、提示对任何药都截、不补齐、无视预设、补齐挪到取类前、文案改回四类各一）全部红在预期断言，按字节还原、SHA-256 一致后转绿。
- Wiki / repowiki：`WikiContent/{zh,en}/mode/mode__mode_a.md` 与受跟踪的 `wiki-site/docs/{,en/}game-modes/standard.md` 逐行手改（凶煞条数、血债不扣药、内容首领补法），没跑整站同步；《标准 BossRush 模式》补 2026-11-27 段。
- 证据：台账写完后全量守卫 800 PASS、0 新红；Dev 与正式真编译均 0 错 0 警告；正式 DLL 与游戏目录 SHA-256 同为 `CAAB5CF7…582C`，Dev 标识缺席；`ArenaHostRemainder`、`LegacyArenaEntry` 隔离回归 PASS。未进游戏。
- 工作区：`ArenaExpeditionHud.cs`、`ArenaExpeditionTuning.cs`、`ArenaInkTitleCard.cs`、`ArenaTrialsCurses.cs`、`ArenaTrialsPatches.cs` 与英文 Wiki 两份同时有别的会话未提交的改动，本次只动上面列出的行；本次两次编译都含那些改动。
- [L3-TRIALS-01] 噩梦出征令，被 Boss 打掉血、血债生效时用医疗包 / 绷带：出「血债未清，伤药不灵」，读条不开始、药不少。不合格：读条走完药被扣，或官方「无法使用」与它叠出。再用只止血不回血的药：照常能用。
- [L3-TRIALS-02] 噩梦出征令，Boss 池只开内容首领（如冠军之影）：普通波首领名牌前 3 个词缀前缀，压轴 4 个；压轴打死多掉 2 件。不合格：只有 2 个前缀，或压轴只多掉 1 件。
- [L3-TRIALS-03] Dev 构建跑 F3 `ARENA_EXPEDITION_TUNING`、`ARENA_EXPEDITION_ORDER`、`ARENA_EXPEDITION_CLEANUP`：三条 PASS，TUNING 指标含 `blood_debt_patches=installed/installed`。不合格：任一 FAIL（附失败码）。
- [L3-TRIALS-04] 路牌打开出征令选噩梦：悬赏令「凶煞」一行是「每只首领带 3 条词缀，压轴带 4 条」。

## 2026-11-27 全项目 AI 味美术重画安装（COMPAT / OPERATIONAL；不改 Key / TypeID / 存档；L2 + 正式构建部署；L3 待 owner）

- 依据：owner「全部检查一遍……都加进来重绘」→ 生图师交回 138 张 →「现在装」。说明与验收记录见 `docs/guides/images/codex-redraw/重绘说明.md`。
- 验收：138 张齐全、规格合规；4 张无伤成就（38、39、40、53）的护罩在 60 像素下分不出，返修成玻璃钟罩后通过。
- 安装：
  - 138 张新图和 35 张 Wiki 复用图装进 `Assets/`，旧图备份在 `Build/ArtRedraw/OldBackup/`。
  - `nightmare_clear.png` 是新图，已登记 `production_icon_manifest.json`。
  - 重打 `codex_portraits`、`campaign_presentation`、`modeg_presentation`、`modeh_presentation`、`production_icons`（`BUILD PASS sprites=524`）。
  - 用 UnityPy 逐个核对：贴图尺寸、格式和数量与旧包一致，被换的 186 张都是新图。
- 修复 `tools/build_codex_bundle.ps1` 的假成功：个人版授权下图形界面模式的 Unity 在第一次脚本域加载后就以 0 退出，脚本把 9-20 的旧包拷回来并报成功。改成 `-batchmode -force-d3d11`，并核对导出文件比开跑前新；实跑通过，结果逐字节可复现。
- 预算：
  - 新图压缩率比旧的平涂图低，Mode G / H 展示包超出首版 256 KiB（新包 261 / 308 KiB）。上限一起调到 384 KiB，同步了打包器、`ModeG/ModeHPresentationAssetGuard`、`UnityResourceBudgetPropertyTest`、`verify_unity_resource_release.py`、`docs/contracts.md` 和 repowiki。
  - Mode H 打包器写死徽记 256，但纹理策略和线上包都是 512，现改为 512。
- 顺带：`gen_wiki_icons.py` 里叮当（是哥布林）、许愿台（是浮空星殿）的提示词改对。Wiki 产物、天空岛模糊底图与站标已重出。repowiki 图鉴、成就两篇的美术来源说明已更新。
- 证据：
  - 全量守卫 800 PASS。改过的守卫做了反向验证：改回 256、把包撑大都转红，还原后按字节一致。
  - `verify_unity_resource_release.py`：81 个包 0 错误。vitepress 构建通过。
  - 正式构建部署后，游戏目录里 116 个包和散图的 SHA-256 与仓库一致。
  - 未进游戏，未读写玩家存档。
- [L3-ART-01] 打开鸭皇图鉴，翻到焚天龙皇、龙裔遗族、幽灵女巫和 5 只丧尸 Boss。不合格：仍是旧的厚涂立绘，或卡片里出现方形底、裁切。
- [L3-ART-02] 打开成就页，看噩梦通关和四个无伤成就。不合格：噩梦通关没有图标；无伤版和普通版看不出区别。
- [L3-ART-03] 打开鸭王征程章节海报、Mode G 宿命回响、Mode H 黑市鸭王杯确认页，以及天空岛居民对话和区域横幅。不合格：仍是旧图、拉伸，或徽记模糊。
- [L3-ART-04] 打开词缀熔炉和局内随机事件提示，看图标。不合格：仍是旧图标。

## 2026-11-27 v2.7.0 发版：文案润色收口、日志补齐（COMPAT；不改 Key / TypeID / 存档；L2 + 正式真编译；L3 待 owner）

- 依据：owner「请你看看准备好没有，我们准备发版」，复核后「全部补齐再提交」。
- 文案润色：别的会话留在工作区、没登记的一轮改动，本次逐项对过代码后并入。
  - 叮当统一写男性「他 / his」：试用品委托提示、注释、Wiki 各页；本次补 v2.3.8 旧日志与英文 highlights。
  - 结婚过场：叮当、闸伯（`tidegate_zhabo`）、无声钟守（`sky_bellkeeper`）各写一套四句，见 `NPCMarriageSystem.BuildMarriageCutsceneDialogues`；其余 NPC 仍用通用四句。闸伯在 `DuckNpcs.json` 补 7 类婚后台词。
  - 叮当：送礼被嫌弃时换成专属台词，好感台词去掉傲娇口癖；五种危险试用品各有一句完成台词（`DangerousPrototypeRuntimeModule.PrototypeCompleteLine`）。
  - 出征令：战帖印文、压轴横幅、天象 / 战场印改成双语（`ArenaExpeditionTuning`、`ArenaInkTitleCard`、`ArenaExpeditionHud`）；断补提示改写「消耗品」；悬赏令英文按单复数取词。
  - 交互名：「开始第一波」「查看宿命回响」改走本地化键 `BossRush_StartFirstWave` / `BossRush_ModeG_Interact`，两个键已在 `LocalizationInjector_NpcUiAndItems` 注入；`BossRush_ModeG_Preview` 留给 HUD。
  - 术语：英文 Pet Nest → Relic Nest、cub → hatchling、Test Area 37 → Experimental Area 37，成就英文名与「Residual Sun Shield Shard」等对齐物品名。船票改名「BossRush 船票 / BossRush Ticket」，本次补 Mode F / G 退款提示、许愿台奖励英文名、Wiki 关键物品页与 a.md 开头。
  - 物品说明写实：平安符写明「生命低于 50% 受击、10% 概率回满、每图 1 次」，对照 `PeaceCharmConfig` / `PeaceCharmRuntime`；砖石、钻石写明「使用即召唤叮当」。
  - 潮闸镇：闸伯的信和剧情提示把竹筏位置改成「下水道东头那条水道的最北头」，与 `TidegateEntryPoint` 注释一致（离线读官方场景）。本次同步 Wiki 潮闸镇页和 `GameplayCoverage.json` 人工步骤。
  - 其余：英文旧版本日志 26 篇（v1.6.2 起）里残留的中文译成英文、术语对齐；README 中英更新到 v2.7.0；`BossRushMoneyTransfer` 与 `MoneyDeliveryNetDeltaGuard` 的注释改记 11-27 玩家确认的根因（前置 HarmonyLib 排在后面），判定逻辑不变。
- 发版：
  - `info.ini` 升 2.7.0，已在游戏目录。
  - `changelog__v2_7_0` 中英补上加码、天象双刃与回响 / 沉疴 / 破绽。「云上的坐标」改写为前置排序这一根因，并注明发钱判定为何保留；highlights 中英同步。
  - 上级目录 a.md / b.md 的 v2.7.0 条目加上加码，`workshop_description_budget.py`：a.md 7696、b.md 7695，均 OK。
  - 生成页用 `npm --prefix wiki-site run build` 整站同步，比同步前后的 git status，只多出预期的 5 个生成页。
- 夹具：`ModuleOwnerCleanup` 自 97584f07 起编译失败。原因是生产文件 `WavesArenaRuntimeModule_BossAccess.cs` 改调 `LiveExpeditionRaise()` 和两参数的 `HidesMapBeacons`，那一轮只跑了两项隔离回归，没发现。本次在 `tests/fixtures/ModuleOwnerCleanup/Program.cs` 补上这两个只供编译的替身，断言不变。
- 证据：
  - 全量守卫 800 PASS、0 新红。
  - 正式真编译 0 错 0 警告，`Build/BossRush.dll` 与游戏目录 SHA-256 同为 `5971E5F5…713C`，Dev 标识缺席，81 个包核对通过。
  - 执行回归：全量跑完，补夹具后 `ModuleOwnerCleanup` PASS。`FieldAdventureVisuals` 换到新证据目录后 PASS（含反向探针）。`Build/FieldAdventureVisuals/UnityProject/Library/SourceAssetDB` 已损坏（`MDB_INVALID`），这次没有删它。
  - `npm --prefix wiki-site run build` 通过。
  - 未进游戏，未读写玩家存档。
- [L3-REL-01] 新档读闸伯的信，照信里写的「东头那条水道」走到竹筏。不合格：信里的方向和竹筏实际位置对不上（这条位置至今只有离线读场景的依据）。
- [L3-REL-02] 中文、英文各进一次竞技场：路牌「开始第一波」和宿命回响的交互名都显示文字，不出现 `*BossRush_...*`；英文下战帖印显示 CHILL / STD / HARD / DOOM，压轴横幅显示 FINAL / HEADLINER，都不截字。
- [L3-REL-03] 分别与叮当、闸伯、无声钟守结婚：各自播放专属的四句过场，不再是通用台词。

## 2026-11-27 捐赠物品机制 + 祝融喷火器 500221（COMPAT；新 TypeID；2026-11-28 合入 main；L2 + 正式真编译；L3 待 owner）

- 依据：QQ 玩家「想要成为成都市传说」打赏并提出喷火器构想；owner「按照灾厄那种做法……wiki 和 wikicontent 里加上专页，物品说明里有一行暗红色的「- Donor Item -」……也列出每件物品献给谁、为什么」「可以给它署名」。不写金额，实装后对方随意打赏。
- 捐赠物品：登记表 `Integration/Items/DonorItems.cs`（献给谁 + 中英理由），说明末行经 `WithTagCN/EN` 接暗红标签 #B84A3E；WikiContent 与 wiki-site 中英「捐赠物品」专页 `system__donor_items`。
- 祝融喷火器（`Integration/NewWeapons/Zhurong/` 8 个文件，已登记编译清单）：小 / 强化小能量弹每发 3 股、7 米，大型能量弹 5 股、10 米；每股伤害与穿甲相同（650 / 918 按小能量弹系数，1162 用自身）；腰射扇面 34°、瞄准减半且射程 ×1.45；四个配件槽；点燃 35%、穿透 2。股数随弹种写 `ShotCount` 基础值，射程在逐股结算时缩放，不冲掉重铸值；加弹效果平分伤害。数值理由：小弹好找但射程短、大弹稀有给更多股与射程，总伤靠股数拉开（每秒 9 发 × 3 / 5 股 × 8），射程短的短板靠点燃与穿透补群伤；未与官方枪做实测对比。
- 来路：折翎好感 5 级「折翎的兵器架」60 枚背包贝壳（与钟守匣子共用贝壳事务），婚后基地同样可换；不进叮当商店、随机奖池，进掉落黑名单。TypeID 台账三处更新到 500221。
- 资源：Tripo 13 个候选（495 积分）存 `ArtSource/Zhurong/`；`tools/zhurong_gun_import.py` 切火焰片、导 FBX 与 512 图标；作者工程 `Assets/Editor/ZhurongBundleBuilder.cs` 打 `zhurong_equipment`（作者工程未提交）；`tools/gen_zhurong_sfx.py` 合成三段火声。图标进生产图标包，资源与物品包清单同步。
- 守卫：新增 `ZhurongWiringGuard`、`DonorItemsGuard`，反向 8 处（说明去标签、专页去署名、写入金额、标签改字、大弹改 4 股、英文页数字、漏退订、去平分伤害）均转红并按 SHA-256 还原；`GameplayCoverage.json` 登记 `EQ_ZHURONG` 与 5 条人工用例。主工作区全量守卫 802 条全过（当时含另一会话的未提交改动）。
- 编译与回归：隔离与正式构建均 0 错误 0 警告；全量回归 169 / 5，`DynamicItemInitialization`、`ManualEquipmentRecovery`（新增喷火器读档恢复用例，去掉恢复回调后转红）、`PermanentDuckNpcDialogue`（折翎商店）三个夹具补上后通过，`SkyIslandCombatRuntime` 补 `BOSSRUSH_HARMONY_DLL` / `BOSSRUSH_GAME_MANAGED` 后通过，`EntryAndReforgeCompatibility` 红在另一会话未完成的重铸改动。Wiki 站点构建与导航检查通过。
- 合入：owner 先要求「先不实装到2.7.1」，代码单独提交在分支 `zhurong-flamethrower`，本地资源暂时挪出 `Assets/`、500221 在台账预留；2026-11-28 owner「可以合并到主分支了」，变基到 main `0f9447fe`（无冲突）后快进合入。资源放回 `Assets/`；图标包沿用当时含喷火器的那份（`1fd68e0f…`，其间图标源与清单未变）；ID 表的预留改回已登记。没有写进 v2.7.1 更新日志，也没改版本号。合入后主工作区复核：全量守卫 802 条全过；执行回归 174 / 0（`AuditCombatSeptember` 需设 `GAME_PATH` 指向游戏程序集拷贝）；Wiki 站点构建通过；正式真编译 0 错误 0 警告并部署，游戏目录的 DLL、装备包、火声、图标与图标包（`compile_official.bat` 不部署图标包，手动拷）、数据 JSON、百科页按 SHA-256 与主工作区一致。
- 文档：Wiki 装备页、捐赠物品页、装备 / NPC 总览、天空岛页中英同步；repowiki 新增「祝融喷火器（Zhurong）」并登记到自定义武器系统总览。
- 实机清单见 `Assets/Data/GameplayCoverage.json` 的 `M_EQ_ZHURONG_01`～`05`：兑换门槛与扣贝壳、两种弹的股数与射程、腰射与瞄准、火焰与火声观感（声音没人耳听过）、配件 / 换弹 / 读档、性能。不合格条件写在各条 expected。

## 2026-11-27 重铸降价 + 保底按投入累计 + 冷淬液 / 回火液补货（并入 v2.7.1；COMPAT；L2 + 隔离正式真编译；L3 待验）

- 依据：玩家反馈「几千万都重铸不出满配」「400 手续费的武器幅度 45% 拉到 50% 就是天文数字」「冷淬液、回火液希望无限买」；owner「其实还是不太希望轻易刷出最高词条，但是如果花了足够的钱还是可以刷的」「尽快，赶着上线」。改动并进还没上线的 v2.7.1。
- 二次定价：看完初稿对比后 owner「现在太便宜了感觉」，在三档里选了乙（保底 200 倍、顶档 0.99，约贵 5～10 倍）。
- 改动：
  - 价格：`MONEY_BONUS_TIER*_MULTIPLIER` 10 / 100 / 1000 → 1 / 10 / 100。曲线形状不变，同一幅度所需投入为原来的 1/10；界面反推价格读同一组常量。
  - 保底（`ReforgeSystem_Pity.cs`）：由「每次 +1、100 次必中」改为按幅度投入推进，累计投满物品价值 200 倍必中（`PITY_GUARANTEE_VALUE_MULTIPLIER`，初稿 20），单次最多 25（单次投 50 倍价值才推满，至少 4 次），推进后为 x 时额外 `(x/100)^2`。只付手续费每次 +0.005，倾向费用不计。进度改存 float（上限 99.99），首版整数计数同刻度直接读，未上线，无旧档风险。
  - 自然顶档：`BOUND_SNAP_MAGNITUDE` 0.95 → 0.99，小数属性自然出 Max 约降到五分之一（默认投入每条约 0.5%、满投入约 1.7%，再乘倾向），顶格主要靠投钱推保底。出厂值小的整数属性（如 4，上限 6）四舍五入就到上限，不受顶档影响，比表里的小数属性容易。
  - 补货：叮当回火液每个游戏日 3 → 10 瓶；冷淬液 5 → 20 瓶，11-28 owner「冷淬液不限量供应」「直接设置数量 9999 就好了」，改为库存 9999、照旧每个游戏日补满，不加新机制（价格不变，5000 / 7500）。
- 数值（6 条全满的次数 / 花费，出一条锁一条，不含冷淬液）。2.7.0 之前按 11-25 前的累加规则蒙特卡洛（每次 ±100% 出厂值、夹在 30%～200%，上限是 2 倍），其余按生产公式精确期望；v2.7.0 按出厂 4.5 的小数属性，三位小数属性在 v2.7.0 永远洗不出：

  | 场景 | 2.7.0 之前（上限 2 倍） | v2.7.0（线上） | v2.7.1 首版（已推送未上线） | 初稿（20 倍、0.95） | 定稿（200 倍、0.99） |
  | --- | --- | --- | --- | --- | --- |
  | 中档（价值 4 万）只付手续费、倾向居中 | 54 次 / 2.1 万 | 4836 次 / 193 万 | 37 次 / 1.5 万 | 166 次 / 6.6 万 | 808 次 / 32 万 |
  | 中档 只付手续费、倾向拉满 | 10 次 / 19 万 | 2686 次 / 5480 万 | 35 次 / 72 万 | 109 次 / 222 万 | 543 次 / 1107 万 |
  | 中档 每次投 1 倍价值、倾向拉满 | 9 次 / 56 万 | 2651 次 / 1.6 亿 | 35 次 / 211 万 | 13 次 / 76 万 | 61 次 / 367 万 |
  | 中档 每次投 5 倍价值、倾向拉满 | 9 次 / 198 万 | 2509 次 / 5.5 亿 | 35 次 / 767 万 | 4 次 / 85 万 | 21 次 / 462 万 |
  | 高档（价值 50 万）只付手续费、倾向居中 | 45 次 / 23 万 | 3878 次 / 1939 万 | 37 次 / 18 万 | 144 次 / 72 万 | 708 次 / 354 万 |
  | 高档 每次投 1 倍价值、倾向拉满 | 8 次 / 603 万 | 2119 次 / 15.9 亿 | 34 次 / 2543 万 | 12 次 / 935 万 | 60 次 / 4525 万 |
  | 高档 每次投 5 倍价值、倾向拉满 | 8 次 / 2118 万 | 1977 次 / 54.4 亿 | 33 次 / 9208 万 | 4 次 / 1058 万 | 21 次 / 5737 万 |

  - 幅度拉到 100%：中档 910 万 → 91 万，高档 6947 万 → 695 万。另加锁 6 条的冷淬液 3 万。
  - 定稿下每次投 10 倍价值：中档约 13 次 / 548 万，高档约 13 次 / 6804 万；单条属性平均约 9 次，第 20 次必中。
  - 结论：钱投得越多次数越少、总价越高；最省钱仍是只付手续费、倾向居中硬洗，但要洗 800 次上下。2.7.0 之前上限是 2 倍、几次就顶满，比定稿便宜一到两个数量级。
- 守卫：`EntryAndReforgeCompatibilityGuard` 断言步长在循环前按投入算、抽签与写回带步长、三个保底常量（100 / 200 / 25）、步长公式与封顶、抽签算上本次推进、价格分段 1 / 10 / 100、顶档阈值 0.99。反向：去掉步长封顶、分段改回 1000、抽签不加本次推进、倍数改回 20、顶档改回 0.95，守卫均转红（第三处先由夹具转红后补的断言）；均按字节还原。
- 回归：`EntryAndReforgeCompatibility` 抽取改为 `GetPityProgress` / `GetPityStep`（含 private const）。夹具价值恒 100、FinalProbability 恒 0.5，`ReforgeOnce` 默认投 200 使每次正好 +1，原有逐次、99→100、清零、冻结、共享、分布用例沿用；顶档种子改为幅度 ≥0.99；新增步长（手续费 0.005、1 倍 0.5、10 倍 5、50 倍及以上 25、无投入或价值无效为 0）、进度读写（小数保留、首版整数照读、上限 99.99）、投 50 倍 75→100 必中、最低价只涨 0.005、按比例累加。`NpcAuditFixes` 回火液库存替身同步到 10。
- 实机清单：
  - [L3-REFORGE-PRICE-01] 选一把手续费约 400 的武器，把幅度滑块拉到 50%：显示的投入约 2 万（以前约 20 万）；拉满约 91 万。不合格：仍是几十万起步或上千万。
  - [L3-REFORGE-PRICE-02] 同一把武器每次投 10 倍价值（手续费 400 的武器约 40 万）、倾向拉满连续重铸：单条没固定的属性平均约 9 次出金色 Max，最慢第 20 次必出。只付手续费连洗 50 次，多数属性一次 Max 都没有。不合格：手续费档频繁出 Max，或 10 倍投入 20 次还不出。
  - [L3-REFORGE-PRICE-03] 叮当好感 4 级以上开店：冷淬液显示 9999/9999、回火液 10 瓶；回火液买空后第二个游戏日补满。旧档当天剩下的冷淬液库存要到下一个游戏日才变成 9999。不合格：冷淬液仍是 5 / 20，或回火液买空不补。
  - 上一节 [L3-REFORGE-PITY-02]（最低投入 100 次内必出 Max）已被本节取代，不再适用。

## 2026-11-27 v2.7.1 发版准备 + 发版前复审（COMPAT；L2 + 隔离正式真编译；L3 待验）

- 依据：owner「确保没问题就准备发版吧」。发版内容为 66287e52、321fb22b 与本节修复，另一会话未提交的祝融火焰器 / 赞助物品不进本版。
- 发版前复审（独立审查 004–007 的两次提交）：没有确定的正确性 bug；一条改了，三条记录不改：
  - 改：CR-2026-11-27-008，飞行图腾加速时间与三项体力消耗按越低越好处理，倾向与保底不再往高处推。
  - 不改：同键同类型的重复属性共用一个保底计数，一条顶格就一起清零（与 `RF_MOD_` 等差值按键共享同口径，影响很小）。
  - 不改：只剩一条没固定的属性且已在边界上时，抽中同一端的顶档或保底会原样保留、看不到变化。玩家保住了 Max，之前靠截断也会出现，不算回归。
  - 不改：拿不到预制体时面板回退官方 `Setup(playerItem)`，显示带配件的 `Value`。这时重铸本身也拿不到边界，正常物品走不到。
  - 观察未改：飞行图腾的这些变量只用于显示，重铸它们不改变飞行手感（飞行读 `FlightConfig.Instance`）；要不要让重铸值真正生效由 owner 定。
- 发版文本：WikiContent 中英 `changelog__v2_7_1` 新建，catalog 插入第 2 位、其余更新日志顺延；总览 2.7.x 段与最新清单补 v2.7.1；wiki-site 两页同步；`info.ini` 升到 2.7.1 并拷进游戏目录（SHA-256 一致）。工坊简介 a.md / b.md 换成 v2.7.1 段，超预算后按规则删掉 v2.7.0 段，余量 102 / 59 字节。
- 隔离验证：干净 worktree（HEAD + 发版文本 + 本节修复，不含另一会话的未提交改动），`GAME_PATH` 指向游戏 Managed 的拷贝。
  - 正式构建 0 错误；DLL 含 `RF_PITY_*`，不含 `Zhurong` / `DonorItem` 字样。
  - 全量守卫 800 条：784 过，16 条是干净签出缺本地资源包 / ArtSource（与基线 16 条一致）；同批守卫在主工作区全过，主工作区另有 5 条红全部来自另一会话的祝融半成品。
  - 全量回归 174 项：172 过；`EclipseBloomParticles`、`FieldAdventureVisuals` 需要本机 Unity 编辑器与作者资源包，PARTIAL。首轮 26 项红：22 项缺 `鸭科夫源码/` 或潮闸镇导出清单，worktree 补拷后通过；`SkyIslandCombatRuntime` 补设 `BOSSRUSH_HARMONY_DLL` 后通过；`TidegateCargo` 首轮断言失败（与全量守卫并发跑），重跑通过，原因未查。
  - wiki-site `vitepress build` 通过。
- 实机清单：
  - [L3-REFORGE-FLIGHT-01] 拿一件飞行图腾，倾向拉满连续重铸：体力消耗、加速时间往低处走，顶到下限时标金色 Min；最大向上速度照常往高处走。不合格：体力消耗被推到金色 Max。

## 2026-11-27 重铸顶格保底 + 面板只显示原始值（SCHEMA+ / COMPAT；L2 + 正式真编译；L3 待验）

- 依据：owner「每次重铸都累加成功率……保底升到 max/min」「重铸只看和显示原始值，去掉配件的影响」「UI 不变」「平方，改成 100 次保底」「确保兼容旧存档」。
- 保底（新文件 `Integration/Reforge/ReforgeSystem_Pity.cs`，已登记 `compile_official.bat`）：
  - 每条属性单独记连续未顶到有利边界的次数（越高越好记 Max，后坐力这类记 Min）。第 k 次在幅度之后再抽一次，额外 `(k/100)^2` 概率直接取有利边界、不看倾向；第 100 次必中。
  - 按实际写入值判顶格：自然顶格与保底都清零，顶到不利边界照常 +1；冷淬液固定的属性计数冻结；同键同类型共用一个计数，一次重铸只写一次。
  - 数值理由：owner 选平方曲线、100 次封顶。只靠保底平均约 27 次、九成 40 次内；倾向中立叠自然顶档约 23 次。线性 100 次平均约 12 次，Max 会太常见。
- 存档（SCHEMA+）：计数写物品 Variables `RF_PITY_MOD_` / `RF_PITY_STAT_` / `RF_PITY_VAR_` + 属性键，`Display=false`。旧物品无条目读 0 从头算，已有差值、锁定与 Max/Min 值不动；从没记过数的属性顶格不新建条目。`RF_` 前缀已被 `IsRuntimeTrackingVariableKey` 挡在重铸池和锁定列表外，`RF_PITY_` 不匹配差值（`RF_MOD_/RF_STAT_/RF_VAR_`）与锁定（`RF_LOCK_`）解析；v2.7.0 同样挡 `RF_`，降级读到新档也忽略。
- 原始值：重铸面板 Stat 数字改按 `BaseValue`（刷新与即时揭晓两处），背包详情不动；`GetItemValue` 自身价值为 0 时先回退预制体价值，自身总价（只剩配件价值）挪到最后。见 CR-2026-11-27-007。UI 布局、文字不变。
- 守卫：`EntryAndReforgeCompatibilityGuard` 新增保底抽签次序、命中取有利边界、按写入值判顶格、整次结束后写回、100 次与平方曲线、三类前缀与 `RF_` 挡池、计数隐藏、顶格不建空条目、面板原始值与价值回退次序。反向：去掉保底分支、曲线改线性、前缀改 `RF_MOD_PITY_`、`Display=true`、Stat 改回 `Value`、揭晓改回官方文本、价值回退改写七处均转红，按 SHA-256 还原。
- 回归：`EntryAndReforgeCompatibility` 夹具补物品变量 API 替身，Variable 资格改为生产同口径（抽取 `IsRuntimeTrackingVariableKey`），新增保底用例：键格式与兼容前缀、曲线（0.01% / 25% / 100%、逐次递增）、旧档与脏值读 0 / 封顶 99、三类属性逐次 +1 且计数不被重抽、第 99 次可不中而第 100 次倾向负面也取 Max 并清零、后坐力取 Min、自然顶格清零、不利边界照常 +1、首次顶格不建条目、固定属性冻结、同键共用计数；生产路径实跑 60000 次重铸，有利边界全靠保底时平均间隔 27.37、最长 62。反向：保底取 `sign` 方向、曲线改线性、顶格时无条件建条目三处转红；去掉写入封顶 99 仍绿，读取已夹到 99，属等价变异。
- 编译与验证：正式构建 0 错误 0 警告并部署，游戏目录 `BossRush.dll` 与 `Build/` 的 SHA-256 一致（`0f5cb024…`），DLL 内含 `RF_PITY_*` 键。全量守卫 800 条、`--changed-only` 125 条全过；`EntryAndReforgeCompatibility`、`NpcAuditFixes`、`ReforgeAssetTransactions`、`DragonBreathZombieRuntime`、`AffixSelectionUI`、`DynamicItemInitialization`、`ManualEquipmentRecovery`、`ZombieModeRewardRuntime` 回归通过；Wiki 站点构建通过。
- 文档：Wiki 中英（WikiContent 与 wiki-site）「属性变化范围」补保底与面板只看原始值；repowiki「重铸系统」同步并登记新文件。
- 实机清单见下方 [L3-REFORGE-PITY-01]～[L3-REFORGE-PITY-03] 与 `CODE_REVIEW_FINDINGS.md` `M_REFORGE_RAW_01`：
  - [L3-REFORGE-PITY-01] 旧存档里重铸过的武器（更新前就有 Max 的那种）放进重铸页：数值与更新前一致，Max 标记仍在，详情页没有多出看不懂的条目。不合格：数值变了、Max 消失或出现 `RF_PITY_` 字样。
  - [L3-REFORGE-PITY-02] 投入最低、倾向居中连续重铸同一件装备：每条没固定的属性在 100 次内都至少出一次金色 Max（后坐力为金色 Min），出的时候有 `UI/pop`。不合格：某条连续 100 次都没顶格。
  - [L3-REFORGE-PITY-03] 用冷淬液固定一条属性后继续重铸，再用回火液解开：固定期间那一行不变；解开后照常参与。存档退出重进后继续洗，保底进度不清零（同一条属性不会比 100 次更久还不顶格）。不合格：固定的行被改，或重进后要重新洗满 100 次以上。

## 2026-11-27 重铸 Max / Min 抽不到与显示口径（COMPAT；L2 + 正式真编译；L3 待验）

- 起因：玩家反馈原本满值的武器重铸后怎么洗都不显示 Max。显示用的上下限在 11-25 已同步成 ±50%，没漏改；问题在两处：
  - 改成从出厂值重抽后，上限是幅度分布的端点。按生产公式解析：出厂 30 的整数属性默认投入 1.6%、满投入 5.5%；出厂 4.5 满投入 0.37%；出厂 0.35 / 0.05 这类三位小数上限为 0（舍到两位到不了）。
  - 详情对比 Stat 取 `Value`，枪上配件会挪动 Max / Min 判定。
- 改动：
  - `ReforgeSystem.cs`：新增 `BOUND_SNAP_MAGNITUDE = 0.95`，幅度落进顶档直接取上下限，不舍入、不强行推开；修正文件头「≤1 用 0~1」与金钱档位、护甲范围的过期注释。数值理由：Max 变成看得见的小奖（默认投入每条约 2.5%、满投入约 8%，再乘倾向），只比普通结果多最多 2.5% 出厂值，不回到 11-25 前全属性 2 倍；常量可回退。
  - `ReforgeUIManager_RuntimeAndCleanup.cs`：预制体与玩家 Stat 都按 `BaseValue` 比；没洗动的 Stat 行显示玩家实际读数、不带差值。
  - `ReforgeUIManager.cs`：`DIFF_THRESHOLD` 0.01 → 0.005。
- 守卫：`EntryAndReforgeCompatibilityGuard` 新增顶档分支（且不舍入）、阈值区间、Stat 取 `BaseValue`、差值阈值；去掉顶档、阈值改 1.0、顶档支加舍入、改回 `stat.Value`、阈值改回 0.01 五处破坏均转红，按 SHA-256 还原。
- 回归：`EntryAndReforgeCompatibility` 新增顶档用例（按生产 `RollMagnitude` 实算挑种子）；阈值改 1.01 后转红并复现 0.52。`NpcAuditFixes`、`ReforgeAssetTransactions`、`DragonBreathZombieRuntime`、`AffixSelectionUI`、`DynamicItemInitialization`、`ManualEquipmentRecovery` 通过。
- 编译：正式构建通过并部署，游戏目录 `BossRush.dll` 与 `Build/` 的 SHA-256 一致（`4d56a79a…`）。`--changed-only` 守卫 19 条全过。
- 文档：Wiki 中英「重铸系统 · 属性变化范围」写明顶档与配件不计入差值；repowiki「重铸系统」同步。
- 观察未改：出厂值正好是 2、3 这类整数的倍率按整数取整（2 → 只能是 1 / 2 / 3），属 11-25 的整数判定，是否改由 owner 定。
- 实机清单见 `CODE_REVIEW_FINDINGS.md` CR-2026-11-27-004 至 006。

## 2026-11-28 祝融喷火器来路改小明任务 590218 + 蓝图 500222，火焰改用游戏里现成的火（COMPAT / SCHEMA+；新 TypeID、新官方任务；L2 + 正式真编译部署；L3 待 owner）

- 依据：owner「第一次击杀龙皇之后小明那会刷一个任务，要求上交一个逆鳞，任务奖励是武器本体和蓝图，同时小明那会开放蓝图购买」；看完方案「同意」（授权官方任务 590218、撤掉折翎的兵器架），并要求特效与图标向焚天龙铳对齐、复用游戏内已有的火焰粒子。
- 来路（`ZhurongMingQuest` / `ZhurongAcquisitionPersistence`，新增）：小明（`QuestGiverID.Ming`）任务「龙鳞里的火」登记共享 `OfficialQuestProjection`；可接 = 本槽没接没交、在基地、主角活着、`AchievementTracker.TotalDragonKingKills > 0`（全局累计，旧档打过直接可接）。提交身上一枚逆鳞，奖励枪 500221 + 蓝图 500222。事实写新槽位键 `BossRush_Zhurong_Acquisition_v1`（`accepted` / `completed` / `formulaUnlocked`），交付事务把核心的资产采集器留到物理保存成功，「已交」与背包变化同批落盘。没有局内目标，死亡不撤销接取。
- 蓝图与配方（`ZhurongBlueprint`，新增）：蓝图克隆官方「蓝图：AK-47」286，零新增 bundle，`formulaID = BossRush_Zhurong`，品质 5、价值 1000，图标用官方蓝图同一张图（`Assets/Items/zhurong_blueprint.png`，`production_icons` 已重打 526 Sprite）。配方反射追加进 `CraftingFormulaCollection.list`：1 逆鳞 + 4 赤核碎片 309 + 4 高级武器零件 663、不花钱、标签 `WorkBenchAdvanced`。解锁事实不写官方 `Crafting/UnlockedFormulaIDs`：`UnlockFormula` 前置接走本配方、`IsFormulaUnlocked` 后置按 Mod 事实回答（官方工作台列表经它过滤），`FormulasRegisterView.OnSubmitButtonClicked` 前置在事实写不进时拦下、蓝图不被收走。交过任务、未录入时小明 `Merchant_Ming` 货架头插一张蓝图（20,000、库存 1，写法同收藏册上架，库存随官方商店存档写下），录入后撤下；卖给商人回 500。
- 撤兵器架：删 `ZhurongShop.cs`（编译清单同步）、`PermanentDuckNpcInteractable` 的祝融分支、`ZhurongConfig.VendorNpcId / ShellCost`；`DuckNpcs.json` 折翎不开店、去掉两句龙头枪问候；物品说明来路句与来源行改成小明。`PermanentDuckNpcDialogue` 夹具改为 3 家开店。
- 表现（`ZhurongFlameFx` / `ZhurongRuntime` / `ReforgeDataPersistence`）：新增 `ZhurongOfficialFire` 从带火 AK-47 862 借材质：火芯 / 火身 / 开喷火球 / 引火苗用枪口火子物体「Fire」（燃烧弹火球 8×8 序列帧），新增翻滚火团层与命中燎火 / 溅火 / 落地火用燃烧效果 `buffFxPfb` 的火焰材质，火星用其「Spark」；读不到的层退回程序化材质并打 Dev 日志。手持时 `Bind` 调 `DragonBreathWeaponConfig.TryAddFireEffectsToGraphic`，枪身烟、火星与暖光和焚天龙铳同一套；陈列柜 `ShowcaseWeaponEffects` 同样登记。卸载路径清 `ZhurongOfficialFire` 缓存。
- 图标：枪的图标按焚天龙铳画风写了重画说明 `docs/guides/images/zhurong-icon/重画说明.md`（附参考图），交生图师，现用图未换。
- 接线：`BossRushItemIds.ZhurongBlueprint = 500222`、动态注册计划（`RuntimeItemFallback` 克隆）、`ModItemIcons`、`production_icon_manifest`、掉落黑名单数据与 fallback、本地化随 `ZhurongWeaponConfig.InjectLocalization` 重注入、`ExplorationRuntimeRegistration` 注册模块一次。台账：AGENTS.md §4.3（500001-500222，下一可用 500223）与 §10 例外清单、`docs/contracts.md` §1 / 槽位键 / 任务表、物品 ID 表。
- 文档：WikiContent 与 wiki-site 中英喷火器页重写来路与视觉反馈（图集折翎立绘换焚天龙皇），装备 / NPC 总览、天空岛页（商店段与云蚋对策）、捐赠物品页同步，英文捐赠页「His weapon idea」改中性写法；临时目录跑 sync 与手改页逐字一致（只差行尾）。repowiki「祝融喷火器（Zhurong）」与「自定义武器系统」索引改来路、表现、新文件链接。`GameplayCoverage.json` 的 `M_EQ_ZHURONG_01` 改为任务 / 蓝图 / 工作台 / 货架流程，`03` 补官方火材质与手持火效判据。
- 守卫：`ZhurongWiringGuard` 改写来路段并新增官方火材质读取顺序、手持与陈列火效、任务可接顺序 / 提交物 / 奖励、采集义务、配方常量与三个补丁目标、注册计划、兵器架已撤、中英 Wiki 配方与补货价；反向 9 处（去手持火效、去陈列火效、不借官方火、可接不看龙皇、赤核碎片改 5、补货倍数改 25、补丁目标改名、采集义务恒假、Wiki 价格写错）均转红并按 SHA-256 还原。补丁目标那一处首轮没转红，补了三条 `[HarmonyPatch]` 目标断言后转红。`DynamicItemInitialization` 夹具补 `ZhurongBlueprint` 桩。
- 验证：全量守卫 802 条全过；全量执行回归 171 / 3，三条红里 `DynamicItemInitialization` 是缺桩（补后通过），`AuditCombatSeptember`、`SkyIslandCombatRuntime` 是本次 shell 没设官方 DLL 环境变量（设 `GAME_PATH` / `BOSSRUSH_GAME_MANAGED` / `BOSSRUSH_HARMONY_DLL` 后单跑通过），合计 174 / 0；隔离与正式两次真编译均 `Build succeeded!`；Wiki `vitepress build` 通过、导航 80 条通过。正式构建已部署，游戏目录 `BossRush.dll`、`Assets/ui/production_icons`（手动拷）、蓝图图标、`DuckNpcs.json`、`LootBlacklist.json`、WikiContent 按 SHA-256 与仓库一致；旧图标包留在 `Build/icons-zhurong-blueprint-20261128/previous_production_icons`。
- L3 待 owner（清单见 `M_EQ_ZHURONG_01`、`03`）：①打过龙皇后小明有任务、没打过没有；②交付收走逆鳞、给枪和蓝图，读档不丢不重；③卖掉蓝图后小明货架 20,000 有一张，录入后撤下；④工作台录入后配方出现、材料对、能做出枪——`IsFormulaUnlocked` 是很小的官方方法，若被调用方内联则补丁不生效，不合格 = 录入提示成功但工作台没有配方；⑤喷出来的火看得出序列帧在动、手持和陈列时枪身冒烟带火星，Dev 日志出现「官方火焰材质缺项」即不合格；⑥折翎不再有兵器架。性能未采样。
- 下一版更新日志要写：祝融喷火器与捐赠物品、来路是小明任务与蓝图、折翎 / 钟守贝壳兑换去掉不生效的折扣。

## 2026-11-28 玩家反馈两项：阿稳不收花冠 / 冠军之影的箱子；潮闸镇防水袋不加负重上限（COMPAT；L2 + 隔离正式真编译；L3 待 owner）

- 阿稳扫箱：扫箱令、付费扫箱、垃圾桶清箱只认带 `BossRushLootboxMarker` 的箱子。BossRush 竞技场里只有走随机奖励箱漏斗的 Boss 箱和 Mode E/F 的箱子带标记；蚀日花冠、冠军之影刻意不接漏斗（专属掉落在官方建箱前入箱，见两个 `*PoolAdapter.cs`），官方尸体箱从没被标记，关掉随机掉落时所有原版箱也一样。改为 `WavesArenaRuntimeModule.HandleBossDeath` 过了本波成员校验后，给死亡点 3 米内的尸体箱补标记（排到下一帧、带 15 帧重试；漏斗箱重复处理是幂等的）。不改两只 Boss 的控制器与夹具。未覆盖：两只 Boss 作为非本波乱入实例出现时的箱子。
- 防水袋：Mod 侧代码自潮闸镇上线后没改过，查不到版本回归；能确认的缺口是 `TidegateInventory.Has` 只认背包最外层，放进收纳容器里的防水袋 / 鸭蹼不算（怀表、手轮早就按整棵物品树认）。`Has` 改为先查最外层、找不到再整树遍历（每 0.5 秒一次，只在潮闸镇里）。两个防水袋不叠加，照旧。
- 验证：主工作区全量守卫 802 条全过（当时含另一会话未提交的祝融改动）；执行回归 `TidegateWater`、`TidegateStoryTransactions`、`TidegateCargo`、`AwenLootSweepRuntime`、`WavesArenaPresetWeight` 全过；HEAD 加本次两处改动的隔离签出正式真编译 `Build succeeded!`，游戏目录 DLL 未变（未部署）。repowiki 阿稳、潮闸镇两篇同步。
- L3 待 owner：①普通 BossRush 打死花冠、冠军之影后用扫箱令，阿稳应跑去收它们的箱子，不合格 = 气泡「现在还没有箱子可扫」或箱子留在原地；②关随机掉落再打任意 Boss，同上；③潮闸镇把防水袋放进背包里的收纳容器，HUD「负重 x/20」，不合格 = 仍是 /14。若玩家的防水袋本来就在背包最外层，则①③之外的原因还没找到，要问玩家具体放法与 HUD 读数。

## 2026-11-28 祝融喷火器全面审核与接入：结算挪到 Init 前、撞墙火、落地火、瞄准对齐、判定铺满扇面、折翎台词、贝壳不打折（COMPAT / WIRE+；L1/L2 + 隔离真编译；L3 待 owner）

- 依据：owner「全面审核一下喷火器的代码，确保特效足够优秀并且代码都足够好」。审的是 `Integration/NewWeapons/Zhurong/` 8 个文件与它挂到的官方出弹 / 子弹 / 背包链路，对照 `鸭科夫源码/`。
- 结算（`ZhurongCombat` / `ZhurongPatches`）：
  - 原来在 `ShootOneBullet` 后置改 `projInst.context`，此时官方 `Projectile.Init` 已经跑完，挂在 Init 后置上的丧尸模式奖励（穿甲 +25% 被 `agent.ArmorPiercing + gain` 覆盖）、云蚋弹道预判（读到放大前的射程）都吃亏。改为 `ShootOneBullet` 前置在官方两个早退条件之外登记这一股、`Projectile.Init(ProjectileContext)` 前置按引用结算一次、后置清登记；武器编号与枪设置对不上原样放行。全游戏每发子弹多一次静态引用判空。
  - 点燃几率：官方按弹药 `buffChanceMultiplier` 打折，离线读官方表 650 为 0.6、918 与 1162 为 1.0，小能量弹实际只有 21%，与说明的 35% 不符；改为只往上补到枪面板几率，不压低别处加的。
- 撞墙（`ZhurongFlameProjectile`）：原模板把 `hitFx` 清成 null，官方撞墙时为空退回金属弹 `BulletHitObsticleFx`，喷火时每秒几十份白色火星碎屑。换成挂 `ZhurongFlameImpact` 的转发体（失活常驻父物体下，模板自身 Awake 不跑），官方实例化后把撞墙点交给 `ZhurongRuntime.OnFlameImpact` 画顺墙溅火（限频 0.06 秒）再销毁自己。
- 表现（`ZhurongFlameFx` / `ZhurongRuntime`）：开喷火球、残烟、命中火舌火星、溅火、落地火改由四个常驻世界空间发射器 `EmitParams` 发，不再每次命中建 GameObject；喷流对墙层射线截短不穿墙；喷流末端向下打地面层射线画贴地火苗（约每秒 26 簇，打不到地不画）；暖光顺火流前探到 0.35 倍可见射程、不越过墙；喷流朝向照官方 `TransToFire` 朝瞄准点，原来按枪口朝向画、与真实弹道有偏差。
- 背包：官方按口径字符串相等高亮可装的弹，祝融口径常量是 PWS，大型能量弹不亮；`InventoryEntry.ShouldHighlight` 后置在选中祝融时补亮 PWL（官方已亮或没选中枪时第一行返回）。
- owner 看完审核报告与接入方案后「全部修复」，同日补做：
  - 判定铺满扇面（`ZhurongConfig` / `ZhurongWeaponConfig` / `ZhurongRuntime`）：官方把几股火等距排在 `ShotAngle` 里、每股只加 ±0.6°～1.5° 的逐发散布，34° 扇面里股与股之间是固定的缝（小能量弹 7 米处约 2 米），站在缝里的敌人烧不到。改为 `ShotAngle` 22° 只排中心线，散布默认与上限都取 12°（腰射，瞄准 6°），每股在自己那一格里随机摆，小能量弹三格连起来正好铺满 34°、大型能量弹五股互相重叠。没选加大子弹半径：官方 `SphereCastAll` 对墙层同样生效，贴墙喷会被擦到的墙截住、起点嵌墙时当场停。画面锥半角改按实时 `(ShotAngle + CurrentScatter) / 2` 画，数值上与原来的 17° / 8.5° 相同；`ShotAngle` 不在重铸池里，散布可重铸，画面跟着实时值收放。代价：腰射远处单点的命中率按面积摊薄（总输出不变），远距离点名靠瞄准。
  - 折翎台词（`DuckNpcs.json`）：问候气泡 0 级档加「架上那把龙头枪，是封路那年从硬闯的人手里缴的……」，5 级档加「夜里那些蚋，刀砍不着，火燎得着……拿贝壳来换」，都是见闻、不讲数值；好感剧情原样不动。
  - 云蚋（Wiki）：喷火器页 tip 与天空岛页「夜里的云蚋」（躲子弹一句与对策清单）写进喷火器，依据云蚋闪避预算 5、每秒回 1、冷却 0.22 秒对连续多股火（L1 静态推断，实机待验）。
  - 贝壳不打折：折翎、钟守两家只收贝壳、按固定枚数结算，蓝图却登记了 5/8/10 级折扣，升级横幅与好感页签写出兑换时不生效的折扣；删掉这两条 `discountsByLevel`（浮舟、闸伯是现金商店，不动）。`PermanentDuckNpcDialogue` 夹具改钉「不登记折扣」，`ZhurongWiringGuard` 同查。下一版更新日志要写这条（v2.3.6 日志曾写钟守给折扣）。
  - 不改：60 贝壳兑换不限次数，与钟守匣子一致。
  - 署名：owner「喷火器是『卢敖』这位捐赠者的」，`DonorItems` 登记表、中英「捐赠物品」专页与喷火器页（WikiContent + wiki-site）、repowiki、`docs/contracts.md` 与物品 ID 表由「想要成为成都市传说」改为「卢敖」（英文页写「卢敖」 (Lu Ao)）；上面 11-27 一节记的是当时的 QQ 昵称，原样保留。
  - 补做部分的验证：`ZhurongWiringGuard` 新增判定覆盖与不打折断言，反向 7 处（摆动改 10°、瞄准不减半、ShotAngle 改回 34°、腰射 / 瞄准散布上限改回旧值、画面半角只用 ShotAngle、钟守加回折扣）均转红并按 SHA-256 还原；`PermanentDuckNpcDialogue` 夹具在折翎加回折扣时转红、还原后通过。全量守卫 802 条全过；隔离工作树正式真编译 0 错误 0 警告（未部署）；相关回归 8 个（含 `SilenceBellRules`、`SkyIslandMarriage`）全过；Wiki 站点构建与导航 80 条通过。
- 守卫：`ZhurongWiringGuard` 补 Init 重载与结算顺序、登记一次消费并核对编号与枪设置、不再写 `___projInst` / `stream.context=`、点燃统一、`hitFx` 不清空且是转发体、转发体先转发后销毁、模板在失活父物体下、卸载销毁父物体；反向 8 处均转红并按字节还原。主工作区全量守卫 802 条全过（含另一会话未提交的 `WavesArena/WavesArenaRuntimeModule_WaveDeaths.cs`）。
- 编译与回归：隔离工作树（`GAME_PATH` 指 Managed 拷贝）真编译 0 错误 0 警告，源码与主工作区按 blob 哈希一致；未部署，游戏目录 DLL 未动。相关夹具 `DynamicItemInitialization`、`HarmonyBindingSecondReview`、`ManualEquipmentRecovery`、`PermanentDuckNpcDialogue`、`SkyIslandCombatRuntime`、`ZombieModeRewardRuntime` 全过；全量执行回归 173 / 1，唯一红 `TidegateExportOrigin` 是本地 HTTP 夹具并发时连接被中止（WinError 10053），单跑通过。
- 文档：WikiContent 与 wiki-site 中英装备页补撞墙溅火、落地火、暖光前探、三种弹都点燃 35%、丧尸模式加成照常叠加、背包高亮；repowiki「祝融喷火器（Zhurong）」改结算时机、撞墙转发体与表现。
- 实机：`GameplayCoverage.json` 的 `M_EQ_ZHURONG_02`（小能量弹点燃频率、背包高亮）、`03`（撞墙、落地火、暖光、朝向）补了步骤与不合格条件，新增 `06`（丧尸模式穿甲 / 元素奖励叠加、云蚋）。L3 全部待 owner；性能未采样（`05`）。

## 2026-11-28 性能审查：宿主 OnGUI 只进 Dev 构建、出征令属性刷新去重（COMPAT，不改存档与数值；L1/L2 + Dev 与正式真编译部署；L3 待 owner，性能未采样）

- 依据：owner「全面查看我们的项目代码，看看有没有哪里可以优化性能的地方？前提是所有功能都要能用不能修改游戏内实际表现……尤其是出征令」。
- 范围：编译清单里全部 Update / LateUpdate / FixedUpdate / OnGUI、常驻协程循环、FindObjects* 调用点与 Harmony 补丁的早返；出征令 `WavesArena/Trials/` 全部部件、角标 HUD、标题幕、悬赏令面板与竞技场模块的 Tick / 登记表 / 掉落模板。热路径大多已有按帧缓存门控、零分配受伤回调、节流扫描与 O(1) 早返；出征令不开的局不建 `ArenaTrials`，各补丁第一句早返。能零表现差收掉的只有下面两处，见 [CR-2026-11-28-001、002](CODE_REVIEW_FINDINGS.md)。
- 宿主 OnGUI（`ModBehaviour.cs`）：只转发 F2 物品生成器、婚姻测试、FPS 三个调试面板，三者都要 DevMode，正式构建 `DevModeEnabled` 是常量 false（F2 开关同样要 DevMode）。Unity 每帧都要对定义了 OnGUI 的组件跑 IMGUI 事件，正式版里这一份白跑。改为整段 `#if BOSSRUSH_DEV`，Dev 构建照旧。对正式 `Build\BossRush.dll` 做反射：`ModBehaviour` 已无 `OnGUI`，`Update` 照在。`InventoryInspector` 的 OnGUI 只在 DevMode 下挂组件，不动。代价：只改源码常量 `HardcodedDevModeEnabled = true`、不注入 `BOSSRUSH_DEV` 的调试方式不再画这三个面板（源码注释本来就要求走 `BOSSRUSH_DEV`）。原来那行历史注释并进新注释，净增 1 行，宿主 partial 预算用满 19659 行。
- 出征令属性刷新（`WavesArena/Trials/ArenaTrials.cs`）：原来每次置脏都把玩家和每个敌人身上的战规修饰全摘再挂（敌人每人最多 11 条、玩家最多 16 条，每条重新分配 Modifier 与记录、属性置脏两次）；开波收波、换天象、冰封集合变化、狂暴、护卫来去都对全体敌人整轮重挂。改为先合成，同一个人（敌人）、同一件角色 Item、逐字段精确相等时跳过摘挂，玩家跳过分支照样 `ClampPlayerHealth`。
  - 等价依据：各部件的 `ContributePlayer / ContributeFoe` 只读自身状态、不读角色属性，先合成后摘与原先先摘后合成算出同一组数。
  - 官方 `Stat.OnSetDirty` 只有 UI（`ItemStatEntry`、`MainCharacterStatValueDisplay`）订阅，`Health.OnMaxHealthChange` 只有血条订阅。
  - 官方按来源整批摘修饰只摘自己的来源（`Item` 的 endowment、`AICharacterController`），战规修饰只有本类会摘。
  - 唯一差别：原先重挂会把修饰挪到列表末尾，`Stat.Recalculate` 是不稳定排序，同类乘法先后可能变，结果最后一位浮点会抖；去重后不再抖。
  - 快照随修饰一起丢：敌人倒下、销毁（stale 扫描）、收尾、玩家不在。
- 守卫：
  - `ArchitectureStructureGuard` 新增：宿主 OnGUI 必须在 `#if BOSSRUSH_DEV … #endif` 里、不带 `#else`、全文件只有一个。反向 2 处（去掉 `#if`、补 `#else` 空 OnGUI）转红，并按 SHA-256 还原。
  - `ArenaTrialsGuard` 新增第 12 条 [StatRefresh]，钉住六点：两个 `SameAs` 逐字段比全、先合成后摘挂、跳过判断之前不摘、玩家跳过照样夹血、挂完才记快照、三处摘修饰同步丢快照。反向 4 处（SameAs 漏比 Taken、敌人倒下不丢快照、跳过不夹血、跳过判断前多摘一次）均转红并还原。第 4 处首轮没转红，补「跳过前不得摘」两条后转红。
  - `PersistentHudVisibilityGuard` 的 OnGUI 登记说明补「只在 Dev 构建编入」。
- 验证：
  - 全量守卫 802 条全过（台账与 repowiki 之前跑），写完台账后台账与 repowiki 相关守卫复跑通过。
  - 执行回归 `ArenaHostRemainder`、`AuditModeLifecycle`、`ModuleOwnerCleanup`、`EntryAndReforgeCompatibility` 4 / 0。没有夹具直接编进 `ArenaTrials.cs`，去重的执行正确性只有 L1 静态推断与 L2 结构守卫。
  - Dev 构建与正式构建都 0 错误 0 警告。正式构建最后跑并部署，游戏目录 `BossRush.dll` 与 `Build\` 按 SHA-256 一致（`73E09B48…`）。
  - repowiki「标准 BossRush 模式」「调试菜单系统」已同步。
- 看过但不改（理由）：
  - `BossRushFxKit.PlayBurst` 每次新建粒子物体：换对象池要动可见表现的生命周期，只在事件时发，也没有采样证据。
  - `BossRushInkSkin.PlaySfxAt` 每次拼路径加 `File.Exists`：只在 UI 事件时调，收益极小，资源入口另有统一守卫。
  - `BossRushUI.IsOfficialHudHidden` 反射读 `hideTokens`：每帧一次字段读取，可忽略。
  - `TryCleanNonBossRushDaXingXing` 按名字扫描：每 0.5 秒一次，已节流。
  - 血债逐条属性比对：整体比对已覆盖大头。
- L3 待 owner（性能没采样，不宣称有可感提升）：
  - [L3-PERF-01] 正式构建进困难或噩梦出征令，打到有冰封天灾、狂暴或护驾词缀的波次。冰封减速进出即生效、狂暴后首领加速加伤、护卫在时首领减伤，换天象后视野随之变化，血债每挨一下生命上限少一格。不合格：出冰封后速度不恢复、狂暴后敌人不变快、护卫全倒后首领仍减伤、血债扣上限不跟着挨打变。
  - [L3-PERF-02] Dev 构建按 F2 仍弹出物品生成器，FPS 计数照常显示。不合格：不弹或不显示。

## 2026-11-29 v2.7.2 发版准备：中英更新日志、版本号、工坊简介（SAFE / OPERATIONAL；L2 + 正式真编译部署；未提交、未推送）

- 范围：v2.7.1（`0f9447fea`，已上工坊）之后的全部改动——已提交的 `f8c08a4f`～`76f0cb82`，加工作区未提交的祝融火流改版与复核、签到与好感星露谷减负、复审 CR-2026-11-29-001～014 的修复与追加修复。
- 更新日志：新增 `WikiContent/zh|en/changelog__v2_7_2.md`（祝融喷火器、捐赠物品、小明任务与蓝图来路；代签、每周两件礼、衰减 2 点；重铸拉满 1 倍价值、保底 80 倍；阿稳尸体箱、潮闸镇防水袋与鸭蹼、无声钟守折扣三项修复；出征令与宿主 OnGUI 两处性能），`catalog.tsv` 插在总览之后、其余日志顺序各 +1，中英总览补 2.7.x 主线、v2.7.2 段与「最新」提示。未发布版本内部的回归（复审 001、004～007 等）不写进日志。
- Wiki 站点：整站 sync 前给 `wiki-site/docs` 做字节快照，sync 后只差行尾的 8 页按快照还原，只留新日志两页与两份总览；`vitepress build` 通过、RSS 61 个版本，导航 80 条通过。
- 版本号：`info.ini` 2.7.1 → 2.7.2（不进 git），已拷进游戏 `Mods/BossRush/`，SHA-256 一致。
- 工坊简介：`D:\code\ykf\a.md` / `b.md` 的 v2.7.1 段换成 v2.7.2、Wiki 链接指向 v2.7.2（预算只够放一个版本段）；`workshop_description_budget.py` 两份 OK（7699 / 7697，上限 7700）。
- 验证：全量守卫 804 / 0；全量执行回归 174 / 0（`AuditCombatSeptember` 补 `GAME_PATH` 后单跑通过，`EclipseBloomParticles` 单跑通过）；PowerShell 正式真编译 `Build succeeded!`，未设 `BOSSRUSH_DEV_BUILD`，`check_dll_identifiers --expect absent` 30 个 Dev 标识全无；`Build/BossRush.dll` 与游戏目录同为 `23A573BA92EF0917A5EE1CF8349ED61C9F82C9A888C2A43B663D42B1FAD19E36`，资源发布 82 个包 SHA-256 校验通过，`production_icons`（`9d7a244b…`）与 `zhurong_equipment`（`b1c9de3a…`）与仓库一致，WikiContent 已随构建部署。
- 未做：提交与推送、工坊上传（owner 自己贴简介）。本版新内容的 L3 仍未实机：祝融 `M_EQ_ZHURONG_01`～`06`、签到好感 [L3-STARDEW-01..05]、重铸 [L3-REFORGE-PRICE-04..06]，以及本日复审一节的 12 条清单。

## 2026-11-30 守卫与回归提速：注释剥离换等价快路径、清理 Build/ 历史目录、运行器自动回收临时目录（SAFE，只动测试工具与本机产物；L2；未提交）

- 起因：owner 问守卫、回归、编译、站点构建为什么每次都慢。实测（16 核本机）：守卫全量 180 秒；回归全量 410 秒，其中 `FieldAdventureVisuals` 占 328 秒；正式编译加部署 23～27 秒（csc 约 7 秒）；`vitepress build` 约 49 秒。
- 守卫：`tests/cs_source_util.strip_comments` 原来逐字符循环，单 `PersistentHudVisibilityGuard` 就耗 150 秒。现改成按原状态机语义切词的正则，原实现留作 `_strip_comments_reference`。新增 `tests/CsSourceUtilEquivalenceTests.py` 逐字节比对：git 跟踪的 1880 个 .cs、28 条边界用例、2 万条随机串；另一次性比对了含官方反编译源的 5347 个文件，全部一致。反向验证两处（删掉逐字字符串的 `""` 分支、去掉普通字符串的换行终止）都转红，已按 SHA-256 还原。`clean_source` 加 `lru_cache`。`tools/run_guards.py` 按 `Build/guard-durations.json` 里上次的耗时从长到短派发。实测并发 16 比 8 慢，瓶颈是磁盘读写。
- Build/：清理前有 5.2 万个目录、26 GB，约 50 个先遍历整个仓库再过滤的守卫每个多花约 3 秒。经 owner 同意，删掉 95 个无代码引用的历史审查、实测目录、`rdt/` 下 144 个旧目录和 2706 个 mkdtemp 临时目录。美术与图标暂存、`Release240`、`resource-release-backups`、`verification`、Blender 和原型快照，以及今天还有写入的 `content-building-ownership` 都保留。清理后剩 1 万个目录、7.8 GB，遍历整个仓库 0.61 秒。
- 防再积：`run_project_fixture` 通过后删掉本次目录，失败的保留。聚合入口跑完后调用 `prune_invocation_dirs`，按 mkdtemp 命名回收，每组留最新一份和 `latest-result.json` 指向的那份，1 小时内新建的不动；`--prune-only` 只做回收。`ResourceDeploymentPropertyTest` 通过后删掉自己的 `Build/rdt/<uuid>`。
- 验证：守卫全量 805 / 0，58.2 秒；回归全量 174 / 0（设了 `GAME_PATH`、`BOSSRUSH_GAME_MANAGED`、`BOSSRUSH_HARMONY_DLL`），6 分钟，主要还是 `FieldAdventureVisuals` 的 7 次 Unity 批处理。`SourceOnlyGuardProfileTests`、`GuardRunnerChangedPathsTests`、`RuntimeRegressionRunner` 通过。正式编译在 scratchpad 的假 `GAME_PATH` 上计时，没有部署到游戏目录。测时机器上另有 dotnet / node 进程，单项耗时有噪声。
- 同日追加（owner 同意「改成按需跑」）：`FieldAdventureVisuals` 的 6 个宝箱怪变异探针改为按输入指纹决定是否运行。整轮通过后，把隔离工程的 25 项输入 SHA-256 和探针结论记进 `Build/FieldAdventureVisuals/mimic-negative-probes-passed.json`；输入包括生产源码、宿主替身、回归脚本、资源包、`run.py` 和 Unity 编辑器路径。下次输入逐字节相同就只跑基线，并打印 `SKIP` 及沿用的是哪一次；`--force-mimic-negative-probe` 或 `BOSSRUSH_FULL_PROBES=1` 强制重跑。实测：首跑 6 个探针全部按预期转红，4 分 37 秒；二跑沿用记录，42 秒；离线核对过改动任一输入、换编辑器、记录损坏都会重新全跑。回归全量从 6 分钟降到 3 分 36 秒，174 / 0。
- 未做：编译部署只拷变化文件约省 10 秒，属构建改造，没动。

## 2026-11-13 独立联机版 1.1.0：同步主线与 COOP 1.4.8.1（COMPAT / SCHEMA+ / WIRE+ / OPERATIONAL；L1/L2）

- 主线同步至 `284382446ff464d9c2bcc1425029a82868f6dee7`，保留联机工作区原有改动及独立双 DLL 身份；未提交或推送。
- 适配原生加载许可、死亡房主/客机返基地、精确信标单票投票、新版掉落登记；1.4.8.1 与 1.4.7 真 DLL 接口和执行夹具通过。
- 接入潮闸镇、末班编组站、蚀日花冠、残日盾片及野外趣事联机，房主权威与个人资产分离；修复旧旅程跨图/跨房和先开机关后退款窗口。
- 保留主线保存闩、刷怪去重与损坏坐标恢复，同时补齐联机房间租约及个人准入；新物品台账至 500118，空洞不复用。
- Windows 正式/Dev 编译、801 守卫、81 资源包哈希、Wiki 构建与链接通过。192 执行回归按分组/定向重跑汇总为 189 PASS、3 环境阻塞（Unity 许可两组、回环 socket 一组）。
- 真实游戏目录拒绝写入，未部署；未启动游戏或读写玩家存档。双端实机、盾片网络时序和付款后强制断线窗口待 L3，不能据离线结果声称可玩。
- 证据和逐步验收：`docs/reports/testing/2026-11-13-联机版主线同步与新版适配.md`；`Build/coop-sync-20261113/verification-summary.json`。
- 同日二次复核（SAFE / OPERATIONAL）：实时公开主线与原生 Latest 均无新增；754 同步路径、1419 编译源、81 正式资源包复核通过，32 联机守卫和真实 1.4.8.1 DLL 的 1140 条隔离断言重跑通过。独立 Mono 只读原生 IL 也在自然退出时崩溃，补充 smoke 仍未完整通过。相邻单机仓库拒绝读取，未推送改动未核对；真实安装仍 1.0.1、缺 7 包且 2 包旧指纹，未部署、未实机。详见 `docs/reports/testing/2026-11-13-联机版二次同步复核.md`。
- 同日补齐发布说明（SAFE / OPERATIONAL）：中英 README、双语简短 metadata 与联机标签更新；新增中英/双语工坊 BBCode 和正式发布指南。真实已安装 info.ini 确认联机条目 ID `3822961339`；编译会清 ID，指南要求编译后只补回目标文件。真实官方 DLL 确认现有条目上传保留长描述且设为 Public，网页文案须另存。本地文案字节预算与发布打包检查通过；未启动游戏、部署或上传工坊。
来源：`FIX_TRACKER.md`；归档区间 2026-11，原节正文保持逐字不变。

## 2026-11-28 祝融喷火器对照官方源码审核全修：小明货架自己找商店、登记写失败留警告、Wiki 补技术中心（COMPAT；L1/L2 + 正式真编译部署；L3 待 owner）

- 依据：owner「请你结合鸭科夫源码文件夹全面审核一遍」，审完「全部修复」。
- 货架（`ZhurongBlueprintShop`）：小明的商店挂在 `Building_Merchant_Ming/Func/Spawner_Ming` 异步刷出的他本人身上（离线读包：不按时段、`whenToSpawn=0`、不消失），比进基地时共享 `ObjectCache.GetStockShops()` 那一轮扫描（`InjectAchievementMedalIntoShops` 等）晚，缓存只在空或有死对象时重扫，补货大概率永远看不到他。改为自己记住小明的商店：需要补货又没找到时随 2 秒同步 `FindObjectsOfType<StockShop>()` 按 `Merchant_Ming` 找，不需要补货又没找到过时直接返回；`ZhurongMingQuest.OnSceneLoaded` / `OnDestroy` 清引用。
- 登记：`UnlockFormula` 前置改看 `TryUnlockFormula()` 返回值，写失败打 `Debug.LogWarning`（官方仍会收走蓝图，交过任务的由货架补回）。
- Wiki：中英喷火器页（WikiContent 与 wiki-site）补「小明在基地建筑技术中心 / Tech Center，没建先建」（官方建筑 `Merchant_Ming`，前置官方任务 916）；临时目录跑 sync 与手改页逐字一致（只差行尾）。repowiki「祝融喷火器（Zhurong）」同步。
- 核对无问题：官方给予者任务列表是惰性查询、投影每拍自同步，小明晚刷不影响接任务；带火 AK-47 的 `muzzleFxPfb = MuzzleFlash_Fire`（`Fire` / `Spark`）、`buff = 1121_Buff_Burn`（`BuffFx_Burn` / `Spark`），与 `ZhurongOfficialFire` 读取一致；蓝图克隆只改副本；黑市排除 `Formula` / `Formula_Blueprint`；买价 20,000、卖价 500。官方 `GetAllTypeIds` 含动态物品、蓝图必须保留两个蓝图标签，但官方按标签随机的掉落都不抽这两个标签：95 个关卡场景里的 5630 个 `LootBoxLoader` 与 388 个 `LootSpawner`、23 个预制体箱都不引用（离线读包，原始字节也搜过），黑市把两者列在排除里，蓝图不会从官方随机掉落里出来。`IsFormulaUnlocked` IL 42 字节、无强制内联标记，超过 Mono 默认内联上限，补丁被内联绕过的风险低（仍留 L3 ④）。
- 守卫：`ZhurongWiringGuard` 新增补货不走共享缓存、按商人号现找、两处清引用、写失败警告、中英 Wiki「技术中心」；反向 7 处均转红并按 SHA-256 还原，上一轮 9 处仍转红。
- 验证：全量守卫 802 条全过；全量执行回归 173 / 1，唯一红项 `TidegateExportOrigin` 与本次无关（夹具里的本地 HTTP 服务回 403 时连接被 Windows 中止，WinError 10053），随后经 runner 单跑 3 次、直跑 3 次均通过，判为偶发，合计 174 / 0；隔离与正式真编译均 `Build succeeded!`；Wiki `vitepress build` 通过、导航 80 条通过；正式构建已部署，游戏目录 `BossRush.dll` 与两份 WikiContent 喷火器页按 SHA-256 与仓库一致。L3 待 owner：交过任务后卖掉蓝图、重进基地，技术中心的小明货架上有一张 20,000 的蓝图（`M_EQ_ZHURONG_01` ③），不合格 = 货架上没有。
来源：`FIX_TRACKER.md`；归档区间 2026-11，原节正文保持逐字不变。

## 2026-11-29 签到与好感照星露谷减负：漏签自动代签、每周两件礼、衰减每天 2 点不提示（玩家反馈「像网游上班」；COMPAT / SCHEMA+；L2 + 隔离正式与 Dev 真编译；L3 待 owner）

- 依据：玩家「希望签到和好感优化一下，整得跟像网游似的上班一样挺累的」；owner「你按照星露谷来设计吧」。取星露谷两条：不来不罚、送礼按周不按天。
- 签到（`DailyReportService`）：签过至少一次的存档，跨天时刚结束那天没签就由 `AutoSignMissedDay` 代签，签到墙不再清零；从没签过的新档仍走旧逻辑。代签与手动签到同一顺序（先冻结欠奖、满 30 格先翻期、推进计数、再冻结），`ResolveMilestoneSignDayIndex` 依赖的「本期连续签下来」照旧成立，欠奖身份不重不漏。代签只记账，奖励等下次打开报纸补发；每日小礼最多积 7 份（`DailyReportTuning.MaxMailboxDailyGifts`），里程碑每期 4 份不受限。状态行「连续 N 天」改为「累计签到 N 天」。
- 好感：
  - 送礼：同一位 NPC 同一天仍只收一件，另外每周最多 2 件（`AffinityConfig.GIFTS_PER_WEEK = 2`，周号 = `GameClock.Day / 7`），记账统一走 `AffinityManager.RecordGiftGiven`。`AffinityData` 追加 `giftWeekIndex`（缺省 -1）与 `giftsThisWeek`（缺省 0），旧档按 `lastGiftDay` 落在本周推断已送 1 件，`SetLastGiftDay(-1)` 与离婚一并清零。周额满了说新人设句 `gift_week_full`（叮当、羽织各一句，其余用通用句），今天送过的仍是原「明天再来」那批。钻石戒指不受周额限制，Lv.10 以上周额满时仍能打开选礼求婚。
  - 衰减：`DAILY_DECAY_AMOUNT` 10 → 2，满级不掉，剧情里程碑下限与配偶 Lv.10 保护不变；撤掉「好久不见（N 天没来往，好感 -M）」提示与它的内存记账。
  - 好感页签：列表行写「本周礼物 n/2」，红点不再亮；详情「今天」一节改名「来往」，满额时写几天后能再送。
  - 节奏代价：天天送喜欢礼物的人原先一周 7 件、现在 2 件；只靠聊天 +30/天加每周两件 +80，Lv.1→Lv.10 约 43 个游戏日（原先每天送礼约 21 天）。经济面：代签让签过一次的玩家都拿到天天签的里程碑速率。
- 回归：`ContentThirdReviewFixes/DailyReport` 原「断签清零」用例改为代签不清零，新增 `AutoSign`（新档不代签、无人值守 10 天按序记账、报箱封顶 7 + 1 份里程碑、打开报纸前不发、打开后补发并认领欠奖、清空报箱后再收、签满翻到第 2 期）；`NpcAuditFixes` 新增 `GiftAllowance`（跨周、存档往返、旧档推断、坏字段拒收、调试重置、克隆），`DecayFloor` 改每天 2 点并加满级不掉。反向：关代签、关报箱封顶、衰减改回 10、去满级下限、周计数卡住、关旧档推断，夹具六处均转红，按 SHA-256 还原。
- F3 / 覆盖表：只读用例 `AFFINITY_DECAY_NOTICE_ACCUMULATE` 换成 `AFFINITY_DECAY_GENTLE`（300 点闲置 5 天扣 10、满级不扣）；`GameplayCoverage.json` 改 `M_RELATIONSHIP_01`、新增 `M_DAILY_03`。
- 文档：中英 Wiki（日报、好感与婚姻、NPC 总览、新手第一步、总览，WikiContent 与 wiki-site 手改；在只含本次改动的隔离签出跑 sync，生成页与手改逐字一致，只差行尾）；repowiki 好感度框架核心、日报知识库各加 2026-11-29 一节；`docs/contracts.md` 记 `NPCAffinity` 两个新字段的 SCHEMA+ 与日报欠奖一句。更新日志没动，留给下一版。
- 验证：全量守卫 802 条全过；全量执行回归 171 / 3，三项都是环境：`AuditCombatSeptember`、`SkyIslandCombatRuntime` 没设官方 DLL 环境变量（按 `tests/AGENTS.md` 设 `GAME_PATH` / `BOSSRUSH_GAME_MANAGED` / `BOSSRUSH_HARMONY_DLL` 后单跑通过），`FieldAdventureVisuals` 撞上另一会话同时开着同一个 Unity 工程（`HandleProjectAlreadyOpenInAnotherInstance` 与 Library 缓存搬移报错），等那个进程退出后单跑通过，合计 174 / 0。只含本次改动的隔离签出（HEAD `6e171748` + 本次 38 个文件，`GAME_PATH` 指 Managed 拷贝）正式真编译 0 错误 0 警告，产物含 `AutoSignMissedDay` / `RecordGiftGiven` / `BuildGiftLine`、不含 `TryConsumeDecayNotice` / `CanGiftToday`；Dev 真编译 0 错误，含 `AFFINITY_DECAY_GENTLE`。Wiki `vitepress build` 通过（共用工作区没跑整站同步）。本会话没有部署；09:43 另一会话从主工作区正式构建并部署过一次，游戏目录 DLL 因此已含本次与那个会话的未提交改动。
- 实机清单（L3 待 owner）：
  - [L3-STARDEW-01] 签过一次后，在基地或局内连着过一整个游戏日不开报箱，再打开：签到墙多签了一格、没有清零，漏的那天的签到小礼在报箱里。不合格：本期格子回到 0 或少一格。
  - [L3-STARDEW-02] 连续很多天不开报箱再打开：报箱里每日小礼最多 7 份，碰到的里程碑格也在。不合格：小礼超过 7 份，或里程碑奖励丢了 / 重复发。
  - [L3-STARDEW-03] 给叮当送一件喜欢的，隔天再送一件，第三天再送：第三次说「宝贝盒子都快合不上盖了」一类周满台词，好感页写「本周礼物 2/2，N 天后能再送」。不合格：第三件照收，或说的是「明天再来」。
  - [L3-STARDEW-04] Lv.10 未婚、本周礼物已满时对叮当或羽织送钻石戒指：能打开选礼并求婚。不合格：被周额挡住。
  - [L3-STARDEW-05] 不聊天过几天：好感只少几点，聊天时不弹「好久不见」；Lv.10 的 NPC 不掉。好感页列表不再亮红点。不合格：一天掉 10 点以上、仍弹提示、满级掉分或红点还亮。

## 2026-11-29 重铸幅度拉满改为 1 倍价值、保底 80 倍必中（玩家价格建议，owner 选乙档；COMPAT；L2 + 隔离正式真编译；L3 待 owner）

- 依据：玩家建议「重铸幅度+词条倾向加起来, 差不多等同于原价或原价2倍就好」「一个最低级102的包包重铸拉满都会变天文数字」，并认为 ±50% 上下限已经平衡、唯一离谱的是价钱；owner 看完甲 / 乙 / 丙三档对比后「按乙档改」。
- 原因：倾向拉满本来就是 0.5 倍价值；贵的是幅度拉满，即把概率补到 100% 所需的钱。旧对数分段（1 / 10 / 100 倍）下要 10～61 倍价值，本身概率低的低档物品倍数反而最高：手续费 102（价值约 1 万）的 2 档包拉满约 40 万。
- 改动：
  - `ReforgeSystem.cs`：删 `MoneyBonus` 与 `MONEY_BONUS_TIER*`；新增 `FULL_MAGNITUDE_VALUE_MULTIPLIER = 1`、`GetFullMagnitudeCost`（价值 × 1，不低于手续费，无效价值回退 1 万）、`MagnitudeFill`（投入 ÷ 拉满，夹到 0～1）。`FinalProbability = p_item + (1 − p_item) × MagnitudeFill`，拉满时恰为 100%；`GetProbabilityDescription` 同口径。
  - 界面：`ResetUIState` / `UpdateUIStateKeepSlider` 的幅度滑块上限改读 `GetFullMagnitudeCost`；删逆算 `CalculateMoneyForBonus` 与 `ReforgeUIManager.cs` 末尾的孤立注释，顺手把两处「物品价值的1/10」手续费注释改成 1/100。倾向费用不变（0.5 倍价值），两个滑块都拉满一次最多 1.5 倍价值。丧尸模式临时叮当用净化点付同一个数，一起变便宜，和价值的比例不变。
  - 保底：`PITY_GUARANTEE_VALUE_MULTIPLIER` 200 → 80，幅度拉满每次推进 1.25、连洗 80 次必中；`PITY_MAX_STEP` 25 留作防御（界面投不到）。进度单位不变，旧档进度照读，不改存档。
- 数值（同一套生产公式按 6 档、价值 4 万精确期望，6 条全满、出一条锁一条，不含冷淬液；与 11-27 表的只付手续费行差几十次，是品质档位假设不同）：

  | 场景 | 11-27 定稿 | 乙档（本次） |
  | --- | --- | --- |
  | 幅度、倾向全拉满 | 10 次 / 589 万 | 32 次 / 191 万 |
  | 每次投 1 倍价值、倾向拉满 | 60 次 / 362 万 | 同上一行（1 倍就是拉满） |
  | 幅度拉满、倾向居中 | — | 33 次 / 132 万 |
  | 幅度投一半、倾向拉满 | — | 52 次 / 207 万 |
  | 只付手续费、倾向居中 | 708 次 / 28 万 | 524 次 / 21 万 |
  | 价值 50 万（8 档）全拉满 | 13 次 / 6744 万 | 32 次 / 2389 万 |
  | 手续费 102 的包（2 档）全拉满 | 5 次 / 192 万 | 32 次 / 49 万 |

  - 每次全拉满：包 40.2 万 → 1.5 万，价值 2 万的武器 44 万 → 3 万，4 万 57.6 万 → 6 万，50 万 525 万 → 75 万。单条属性平均约 20 次顶格。甲档（60 次必中）4 万武器约 27 次 / 160 万，丙档（100 次）约 37 次 / 220 万。
  - 取舍：倾向费用不推保底，只想刷满时倾向居中更省；只付手续费硬洗仍最省钱，但要 500 次上下。
- 守卫：`EntryAndReforgeCompatibilityGuard` 保底倍数改钉 80；价格分段断言换成拉满倍数 1、旧分段与 `MoneyBonus(` 不得残留、`FinalProbability` 补齐公式、`MagnitudeFill` 夹紧、拉满价不低于手续费、两处滑块上限读拉满价、界面无 `CalculateMoneyForBonus`。反向：拉满倍数改 10、保底改回 200、去掉 `(1 − p_item)`、去掉夹紧、去掉手续费下限、保留滑块那支改回 `maxMoney`，守卫六处均转红，第一、二、四、五处夹具也转红（第三、六处只跑守卫）；均按字节还原。
- 回归：`EntryAndReforgeCompatibility` 新抽 `GetBaseCost(float)`、`GetFullMagnitudeCost`、`MagnitudeFill` 与核心的 int 常量，新增拉满价用例（价值即拉满价、手续费下限、无效值回退、手续费填 1%、一半填一半、超额封顶、无投入为 0）；保底步长用例改为 0.0125 / 1.25 / 12.5，`ReforgeOnce` 默认投 80（仍每次 +1），超额与按比例用例改投 2000 / 1000；`Mathf` 替身补 `RoundToInt`、`Clamp01`、int `Max`。
- Wiki：中英重铸页（WikiContent 与 wiki-site 四份手改）改投入金额段、实用建议、保底与使用建议；顺手把回火液「库存 3、每次开店重置」改成每个游戏日补到 10 瓶（与叮当页、代码一致）。更新日志没动：owner 11-29 确认 v2.7.1 已上传工坊，这条留给下一版更新日志；2.7.1 日志与总览里的 200 倍保底是当时线上的事实，不改。repowiki：重铸系统两篇与叮当一篇同步。
- 验证：全量守卫 802 条全过；执行回归 `EntryAndReforgeCompatibility` PASS；Wiki 站点 vitepress 构建通过（共用工作区，没跑整站同步）；干净签出（HEAD `4ea3dff6` + 本次 8 个代码 / 测试文件）正式真编译 0 错误 0 警告，`GAME_PATH` 指 Managed 拷贝，产物含 `GetFullMagnitudeCost` / `MagnitudeFill`、不含 `MoneyBonus`，游戏目录 DLL 哈希前后一致。未部署：共用工作区里另一会话的祝融改动尚未提交。
- 实机清单：
  - [L3-REFORGE-PRICE-04] 叮当重铸台放手续费约 100 的包（价值约 1 万）：幅度滑块最右端约 1 万（以前约 40 万），拉满时幅度显示 100%；倾向拉到头后总计约 1.5 万。不合格：拉满仍是几十万，或拉满不到 100%。
  - [L3-REFORGE-PRICE-05] 价值约 4 万的武器两个滑块都拉满连续重铸：每次扣约 6 万，单条没固定的属性平均约 20 次出金色 Max，最慢第 80 次必出。不合格：每次扣款明显高于 1.5 倍价值，或 80 次还不出。
  - [L3-REFORGE-PRICE-06] 拉满重铸一次后不关界面接着洗：滑块停在拉满、上限不变。不合格：滑块跳回最低或上限变了。
  - 11-27 一节的 [L3-REFORGE-PRICE-01]（幅度 50% 约 2 万、拉满约 91 万）与 [L3-REFORGE-PRICE-02]（每次投 10 倍价值）已被本节取代，不再适用。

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

## 2026-11-29 签到与好感照星露谷减负：漏签自动代签、每周两件礼、衰减每天 2 点不提示（玩家反馈「像网游上班」；COMPAT / SCHEMA+；L2 + 隔离正式与 Dev 真编译；L3 待 owner）

- 依据：玩家「希望签到和好感优化一下，整得跟像网游似的上班一样挺累的」；owner「你按照星露谷来设计吧」。取星露谷两条：不来不罚、送礼按周不按天。
- 签到（`DailyReportService`）：签过至少一次的存档，跨天时刚结束那天没签就由 `AutoSignMissedDay` 代签，签到墙不再清零；从没签过的新档仍走旧逻辑。代签与手动签到同一顺序（先冻结欠奖、满 30 格先翻期、推进计数、再冻结），`ResolveMilestoneSignDayIndex` 依赖的「本期连续签下来」照旧成立，欠奖身份不重不漏。代签只记账，奖励等下次打开报纸补发；每日小礼最多积 7 份（`DailyReportTuning.MaxMailboxDailyGifts`），里程碑每期 4 份不受限。状态行「连续 N 天」改为「累计签到 N 天」。
- 好感：
  - 送礼：同一位 NPC 同一天仍只收一件，另外每周最多 2 件（`AffinityConfig.GIFTS_PER_WEEK = 2`，周号 = `GameClock.Day / 7`），记账统一走 `AffinityManager.RecordGiftGiven`。`AffinityData` 追加 `giftWeekIndex`（缺省 -1）与 `giftsThisWeek`（缺省 0），旧档按 `lastGiftDay` 落在本周推断已送 1 件，`SetLastGiftDay(-1)` 与离婚一并清零。周额满了说新人设句 `gift_week_full`（叮当、羽织各一句，其余用通用句），今天送过的仍是原「明天再来」那批。钻石戒指不受周额限制，Lv.10 以上周额满时仍能打开选礼求婚。
  - 衰减：`DAILY_DECAY_AMOUNT` 10 → 2，满级不掉，剧情里程碑下限与配偶 Lv.10 保护不变；撤掉「好久不见（N 天没来往，好感 -M）」提示与它的内存记账。
  - 好感页签：列表行写「本周礼物 n/2」，红点不再亮；详情「今天」一节改名「来往」，满额时写几天后能再送。
  - 节奏代价：天天送喜欢礼物的人原先一周 7 件、现在 2 件；只靠聊天 +30/天加每周两件 +80，Lv.1→Lv.10 约 43 个游戏日（原先每天送礼约 21 天）。经济面：代签让签过一次的玩家都拿到天天签的里程碑速率。
- 回归：`ContentThirdReviewFixes/DailyReport` 原「断签清零」用例改为代签不清零，新增 `AutoSign`（新档不代签、无人值守 10 天按序记账、报箱封顶 7 + 1 份里程碑、打开报纸前不发、打开后补发并认领欠奖、清空报箱后再收、签满翻到第 2 期）；`NpcAuditFixes` 新增 `GiftAllowance`（跨周、存档往返、旧档推断、坏字段拒收、调试重置、克隆），`DecayFloor` 改每天 2 点并加满级不掉。反向：关代签、关报箱封顶、衰减改回 10、去满级下限、周计数卡住、关旧档推断，夹具六处均转红，按 SHA-256 还原。
- F3 / 覆盖表：只读用例 `AFFINITY_DECAY_NOTICE_ACCUMULATE` 换成 `AFFINITY_DECAY_GENTLE`（300 点闲置 5 天扣 10、满级不扣）；`GameplayCoverage.json` 改 `M_RELATIONSHIP_01`、新增 `M_DAILY_03`。
- 文档：中英 Wiki（日报、好感与婚姻、NPC 总览、新手第一步、总览，WikiContent 与 wiki-site 手改；在只含本次改动的隔离签出跑 sync，生成页与手改逐字一致，只差行尾）；repowiki 好感度框架核心、日报知识库各加 2026-11-29 一节；`docs/contracts.md` 记 `NPCAffinity` 两个新字段的 SCHEMA+ 与日报欠奖一句。更新日志没动，留给下一版。
- 验证：全量守卫 802 条全过；全量执行回归 171 / 3，三项都是环境：`AuditCombatSeptember`、`SkyIslandCombatRuntime` 没设官方 DLL 环境变量（按 `tests/AGENTS.md` 设 `GAME_PATH` / `BOSSRUSH_GAME_MANAGED` / `BOSSRUSH_HARMONY_DLL` 后单跑通过），`FieldAdventureVisuals` 撞上另一会话同时开着同一个 Unity 工程（`HandleProjectAlreadyOpenInAnotherInstance` 与 Library 缓存搬移报错），等那个进程退出后单跑通过，合计 174 / 0。只含本次改动的隔离签出（HEAD `6e171748` + 本次 38 个文件，`GAME_PATH` 指 Managed 拷贝）正式真编译 0 错误 0 警告，产物含 `AutoSignMissedDay` / `RecordGiftGiven` / `BuildGiftLine`、不含 `TryConsumeDecayNotice` / `CanGiftToday`；Dev 真编译 0 错误，含 `AFFINITY_DECAY_GENTLE`。Wiki `vitepress build` 通过（共用工作区没跑整站同步）。本会话没有部署；09:43 另一会话从主工作区正式构建并部署过一次，游戏目录 DLL 因此已含本次与那个会话的未提交改动。
- 实机清单（L3 待 owner）：
  - [L3-STARDEW-01] 签过一次后，在基地或局内连着过一整个游戏日不开报箱，再打开：签到墙多签了一格、没有清零，漏的那天的签到小礼在报箱里。不合格：本期格子回到 0 或少一格。
  - [L3-STARDEW-02] 连续很多天不开报箱再打开：报箱里每日小礼最多 7 份，碰到的里程碑格也在。不合格：小礼超过 7 份，或里程碑奖励丢了 / 重复发。
  - [L3-STARDEW-03] 给叮当送一件喜欢的，隔天再送一件，第三天再送：第三次说「宝贝盒子都快合不上盖了」一类周满台词，好感页写「本周礼物 2/2，N 天后能再送」。不合格：第三件照收，或说的是「明天再来」。
  - [L3-STARDEW-04] Lv.10 未婚、本周礼物已满时对叮当或羽织送钻石戒指：能打开选礼并求婚。不合格：被周额挡住。
  - [L3-STARDEW-05] 不聊天过几天：好感只少几点，聊天时不弹「好久不见」；Lv.10 的 NPC 不掉。好感页列表不再亮红点。不合格：一天掉 10 点以上、仍弹提示、满级掉分或红点还亮。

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

## 2026-11-29 重铸幅度拉满改为 1 倍价值、保底 80 倍必中（玩家价格建议，owner 选乙档；COMPAT；L2 + 隔离正式真编译；L3 待 owner）

- 依据：玩家建议「重铸幅度+词条倾向加起来, 差不多等同于原价或原价2倍就好」「一个最低级102的包包重铸拉满都会变天文数字」，并认为 ±50% 上下限已经平衡、唯一离谱的是价钱；owner 看完甲 / 乙 / 丙三档对比后「按乙档改」。
- 原因：倾向拉满本来就是 0.5 倍价值；贵的是幅度拉满，即把概率补到 100% 所需的钱。旧对数分段（1 / 10 / 100 倍）下要 10～61 倍价值，本身概率低的低档物品倍数反而最高：手续费 102（价值约 1 万）的 2 档包拉满约 40 万。
- 改动：
  - `ReforgeSystem.cs`：删 `MoneyBonus` 与 `MONEY_BONUS_TIER*`；新增 `FULL_MAGNITUDE_VALUE_MULTIPLIER = 1`、`GetFullMagnitudeCost`（价值 × 1，不低于手续费，无效价值回退 1 万）、`MagnitudeFill`（投入 ÷ 拉满，夹到 0～1）。`FinalProbability = p_item + (1 − p_item) × MagnitudeFill`，拉满时恰为 100%；`GetProbabilityDescription` 同口径。
  - 界面：`ResetUIState` / `UpdateUIStateKeepSlider` 的幅度滑块上限改读 `GetFullMagnitudeCost`；删逆算 `CalculateMoneyForBonus` 与 `ReforgeUIManager.cs` 末尾的孤立注释，顺手把两处「物品价值的1/10」手续费注释改成 1/100。倾向费用不变（0.5 倍价值），两个滑块都拉满一次最多 1.5 倍价值。丧尸模式临时叮当用净化点付同一个数，一起变便宜，和价值的比例不变。
  - 保底：`PITY_GUARANTEE_VALUE_MULTIPLIER` 200 → 80，幅度拉满每次推进 1.25、连洗 80 次必中；`PITY_MAX_STEP` 25 留作防御（界面投不到）。进度单位不变，旧档进度照读，不改存档。
- 数值（同一套生产公式按 6 档、价值 4 万精确期望，6 条全满、出一条锁一条，不含冷淬液；与 11-27 表的只付手续费行差几十次，是品质档位假设不同）：

  | 场景 | 11-27 定稿 | 乙档（本次） |
  | --- | --- | --- |
  | 幅度、倾向全拉满 | 10 次 / 589 万 | 32 次 / 191 万 |
  | 每次投 1 倍价值、倾向拉满 | 60 次 / 362 万 | 同上一行（1 倍就是拉满） |
  | 幅度拉满、倾向居中 | — | 33 次 / 132 万 |
  | 幅度投一半、倾向拉满 | — | 52 次 / 207 万 |
  | 只付手续费、倾向居中 | 708 次 / 28 万 | 524 次 / 21 万 |
  | 价值 50 万（8 档）全拉满 | 13 次 / 6744 万 | 32 次 / 2389 万 |
  | 手续费 102 的包（2 档）全拉满 | 5 次 / 192 万 | 32 次 / 49 万 |

  - 每次全拉满：包 40.2 万 → 1.5 万，价值 2 万的武器 44 万 → 3 万，4 万 57.6 万 → 6 万，50 万 525 万 → 75 万。单条属性平均约 20 次顶格。甲档（60 次必中）4 万武器约 27 次 / 160 万，丙档（100 次）约 37 次 / 220 万。
  - 取舍：倾向费用不推保底，只想刷满时倾向居中更省；只付手续费硬洗仍最省钱，但要 500 次上下。
- 守卫：`EntryAndReforgeCompatibilityGuard` 保底倍数改钉 80；价格分段断言换成拉满倍数 1、旧分段与 `MoneyBonus(` 不得残留、`FinalProbability` 补齐公式、`MagnitudeFill` 夹紧、拉满价不低于手续费、两处滑块上限读拉满价、界面无 `CalculateMoneyForBonus`。反向：拉满倍数改 10、保底改回 200、去掉 `(1 − p_item)`、去掉夹紧、去掉手续费下限、保留滑块那支改回 `maxMoney`，守卫六处均转红，第一、二、四、五处夹具也转红（第三、六处只跑守卫）；均按字节还原。
- 回归：`EntryAndReforgeCompatibility` 新抽 `GetBaseCost(float)`、`GetFullMagnitudeCost`、`MagnitudeFill` 与核心的 int 常量，新增拉满价用例（价值即拉满价、手续费下限、无效值回退、手续费填 1%、一半填一半、超额封顶、无投入为 0）；保底步长用例改为 0.0125 / 1.25 / 12.5，`ReforgeOnce` 默认投 80（仍每次 +1），超额与按比例用例改投 2000 / 1000；`Mathf` 替身补 `RoundToInt`、`Clamp01`、int `Max`。
- Wiki：中英重铸页（WikiContent 与 wiki-site 四份手改）改投入金额段、实用建议、保底与使用建议；顺手把回火液「库存 3、每次开店重置」改成每个游戏日补到 10 瓶（与叮当页、代码一致）。更新日志没动：owner 11-29 确认 v2.7.1 已上传工坊，这条留给下一版更新日志；2.7.1 日志与总览里的 200 倍保底是当时线上的事实，不改。repowiki：重铸系统两篇与叮当一篇同步。
- 验证：全量守卫 802 条全过；执行回归 `EntryAndReforgeCompatibility` PASS；Wiki 站点 vitepress 构建通过（共用工作区，没跑整站同步）；干净签出（HEAD `4ea3dff6` + 本次 8 个代码 / 测试文件）正式真编译 0 错误 0 警告，`GAME_PATH` 指 Managed 拷贝，产物含 `GetFullMagnitudeCost` / `MagnitudeFill`、不含 `MoneyBonus`，游戏目录 DLL 哈希前后一致。未部署：共用工作区里另一会话的祝融改动尚未提交。
- 实机清单：
  - [L3-REFORGE-PRICE-04] 叮当重铸台放手续费约 100 的包（价值约 1 万）：幅度滑块最右端约 1 万（以前约 40 万），拉满时幅度显示 100%；倾向拉到头后总计约 1.5 万。不合格：拉满仍是几十万，或拉满不到 100%。
  - [L3-REFORGE-PRICE-05] 价值约 4 万的武器两个滑块都拉满连续重铸：每次扣约 6 万，单条没固定的属性平均约 20 次出金色 Max，最慢第 80 次必出。不合格：每次扣款明显高于 1.5 倍价值，或 80 次还不出。
  - [L3-REFORGE-PRICE-06] 拉满重铸一次后不关界面接着洗：滑块停在拉满、上限不变。不合格：滑块跳回最低或上限变了。
  - 11-27 一节的 [L3-REFORGE-PRICE-01]（幅度 50% 约 2 万、拉满约 91 万）与 [L3-REFORGE-PRICE-02]（每次投 10 倍价值）已被本节取代，不再适用。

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
