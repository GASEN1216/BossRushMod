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
