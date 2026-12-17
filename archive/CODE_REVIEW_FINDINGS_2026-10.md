# 2026-10 已闭环代码审查原文归档

本文件保留历史原文；Fixed 仅指所记证据级别，实机待验状态不因归档关闭。

## 2026-10-13 推送后跨平台门禁修复（Fixed，COMPAT / SAFE，L2）

- CR-2026-10-13-012，P2 / COMPAT：天空岛导航、道路与摆放审计将 Windows CRLF 原字节 SHA 带入公开仓库，Linux LF 签出误报布局/证据过期；生产 `apply_navigation` 同样误拒绝。复用 `sky_island_road_layout` 的纯函数，新签名只统一 CRLF→LF，读取兼容既有原字节、LF 和 CRLF。真实坐标、字段、空白、BOM 与字符串变化仍拒绝；不重写现有地图或审计 JSON。三项旧码在真实 Ubuntu LF 环境均复现，修后两种换行及生产拒绝路径完成反向验证。
- CR-2026-10-13-013，P2 / SAFE：植物几何测试在公开源码 CI 强制读取私有 OBJ/MTL，干净签出必失败。源码模式改用公开摆放包络驱动真实细化算法，明确报告 `PARTIAL`；完整模式保留真实模型、原半径与拓扑检查，缺原件仍失败。公开 12 类 / 36 包络、本地 12 个真实模型及 4 类破坏/恢复检查通过，证据 `Build/ci-flora-20261013/probe-687b5c9a/evidence.json`。

首推提交 `15439905` 的远端 Guards 失败由以上两类原因导致，共 4 项；Wiki 构建与部署通过。修后公开 LF 副本全量 736 PASS / 9 PARTIAL / 0 FAIL，日志 `Build/commit-20261013/source-only-final-outside-build.log`；指纹证据 `Build/ci-fingerprint-20261013/`。本次只改离线工具、测试与文档，1196 个已编译生产源哈希一致；不据门禁修复宣称实机或性能验证完成。


## 2026-10-13 玩家反馈实现全面复审与修复（Fixed，COMPAT，L1/L2）

审查基线为 `f3bb8e3b` 之后当时未提交工作区（125 个已跟踪改动文件、4 个新增 C# 文件）。随后按 owner「修复所有你觉得需要修复的地方」完成 CR-001～011；修复沿用库存事务、保存协调器、入口与排序流程，未增加生产 C# 文件或存档字段。下列位置和复现结果保留审查时快照，修复结果见本节闭环表。未部署、启动游戏或访问玩家存档，Fixed 只表示 L1/L2 闭环。

### CR-2026-10-13-001 — P1 / Fixed / COMPAT：解锁材料扣除后异常会重新锁回属性

- 位置：`Integration/Reforge/ReforgeUIManager.cs:119–123`；依赖 `Integration/ItemFactory.cs:496–554`。
- 触发与影响：官方库存先修改数量/移除物品，再发通知；通知抛异常时 `ConsumeItem` 返回 false，新入口将已经解除的属性重新锁回。玩家损失回火液却没有获得解除效果。
- 证据 L1/L2：抽取原样生产消耗、锁定/解锁与点击方法，模拟官方提交后通知异常。正常路径 `2→1, locked=false`；部分堆叠异常 `2→1, locked=true`；最后一件移除异常 `1→0, locked=true`。探针：`Build/review-20261013/reforge_probe.py`。
- 最小修复与验证：复用现有库存预留/回滚事务形态，按实际物品与锁定结果提交，不能以捕获异常后的 false 判断“尚未扣除”。补部分堆叠、最后一件、通知异常及失败回滚的执行回归；REF-01 实机在蓝色锁定行按当前确认流程操作，材料与锁定状态不一致即不合格。

### CR-2026-10-13-003 — P1 / Fixed / COMPAT：旧欠票未清仍允许再次付票，连续失败丢失退款责任

- 位置：`ModeH/ModeHTicketRefund.cs:57,67–86`、`ModeH/ModeHEntry.cs:136–142`。
- 触发与影响：首次退票失败留下 `_owedSlot`；下次入口补发仍失败，却继续打开选图并允许支付新票。再次退款失败只覆盖同一槽号，两张欠票最终只退一张。
- 证据 L1/L2：正式入口调用链已核对；独立探针链接完整生产退款类，两次输出 Owed，恢复发票后仅创建 1 张且 `HasOwedRefund=false`。探针：`Build/entry-review-20261013/prepare.py`。
- 最小修复与验证：让结清方法返回结果，同槽欠票未结清时保留责任、阻止新付款入口并提示重试，无需增加多笔债务系统。补持续失败后恢复的正式入口回归；MH-01 实机连续入场失败后在背包/脚下核对退票，少票不合格。

### CR-2026-10-13-004 — P1 / Fixed / COMPAT：白手起家仍把创建武器视为交付成功

- 位置：`ModeD/ModeDEquipment_StarterKit.cs:61–65,123,151–161`。
- 触发与影响：`lastGivenWeapon` 在装备前赋值；装备失败后忽略入包返回值。两处均拒绝交付或交付前异常时，新的成功判据仍为 true，模式继续启动，玩家却没有开局武器。本项是 CR-2026-10-12-003 的修复遗漏。
- 证据 L1/L2：抽取真实 `GivePlayerStarterKit` 与 `GiveRandomWeapon`，模拟官方明确失败返回，结果 `success=true, player items=0`；现有 ModeDEntryOwnership 替换了真实物品池，不能覆盖该路径。探针同 CR-003。
- 最小修复与验证：让武器发放返回真实交付结果，确认装备或入包后设置后续弹药引用；异常先核对归属，只清理未交付实例。补两种拒绝与提交后通知异常；MD-01 实机进入白手起家检查武器槽/背包，无武器却进入战斗不合格。

### CR-2026-10-13-005 — P1 / Fixed / COMPAT：喂食通知异常导致食物损失且经验不增加

- 位置：`PetNest/PetNestCompanionCare.cs:148–152`，与 CR-001 共用 `ItemFactory.ConsumeItem` 的提交判定问题。
- 触发与影响：食物已经移除，通知抛错后消耗函数返回 false；新喂食入口中止经验/冷却事务，`consumed` 仍为 false，也不执行返还。
- 证据 L1/L2：原样生产喂食、选食物、消耗及提交方法的隔离执行确认食物从 1 变 0、经验仍为 0。探针：`Build/review-20261013-pets/probe.py`。
- 最小修复与验证：和 CR-001 共用可靠的消耗收据/回滚方式，保留具体对象与原数量，不靠重新创建同 TypeID 代替原资产恢复。补消费后的通知异常；PET-01 实机通过宠物“喂食”查看背包和经验，食物减少但无经验不合格。

### CR-2026-10-13-006 — P1 / Fixed / COMPAT：喂食成长与食物消耗未建立同批保存义务

- 位置：`PetNest/PetNestCompanionCare.cs:146–157`；保存链 `PetNestRuntimeModule.cs:221` → `PetNestSaveCoordinator.cs:185–187` → 共享保存引擎。
- 触发与影响：成功喂食后，在下一次官方 CollectSaveData 前卸载 Mod/销毁宿主，且没有其他操作登记主角资产快照。成长与冷却已 StageCommit，但没有调用现有资产屏障；CollectPendingAssets 第 105–106 行直接返回，官方 SaveFile 仅落已有缓存，可能保存新成长和旧食物快照。
- 证据 L1/L2：探针链接实际共享保存引擎与节流器、原样生产资产采集，宿主销毁落盘结果 `exp=20, food=1, inventory captures=0`；官方 `SavesSystem.SaveFile:503–519` 不触发采集。探针同 CR-005。
- 最小修复与验证：消费前登记局内可用的 `RequireBackpackAssetSnapshot`，沿现有协调器将消费、经验和冷却作为一批提交/落盘，并保留失败重试义务；不另建存档管线。补宿主销毁及落盘失败重试；PET-02 实机喂食后卸载/重载并检查食物与成长，二者恢复到不同时间点不合格。

### CR-2026-10-13-002 — P2 / Fixed / COMPAT：新增一次性好感赠礼可能反复发放

- 位置：`Integration/Reforge/GoblinReforgeInteractable.cs:459–465`；依赖 `Integration/NPCs/Goblin/GoblinNPCReward.cs:58–78`。
- 触发与影响：回火液已进入背包后库存通知抛错，旧赠礼辅助方法返回 false，新一次性奖励入口便不写 claimed 标记。再次聊天再次发放。本项限定新增回火液赠礼，不扩大为旧奖励系统整体审计。
- 证据 L1/L2：抽取真实赠礼方法，并执行新领取条件，连续两次得到 `claimed=false, owned=4`。探针同 CR-001。
- 最小修复与验证：核对实际交付凭据后标记领取，提示失败不能改写交付结果；补已入包后通知异常和重复聊天。GIFT-01 实机达到好感门槛后连续聊天，奖励多于一次不合格。

### CR-2026-10-13-007 — P2 / Fixed / COMPAT：基地宠物照料入口全部被禁用

- 位置：`PetNest/PetNestCompanionCare.cs:330–331`；基地装配在 `PetNestBaseIdleSpawner.cs:175`、`PetNestCompanionSpawner.cs:530`。
- 触发与影响：基地由 BaseIdleSpawner 持有宠物，场景流程清空局内 CompanionRuntime；新选项却要求后者的 CompanionCharacter 非空。基地已有喂食、摸摸、行为选项，但无法操作。
- 证据 L1/L2：正式基地生命周期与装配链可达；真实 IsInteractable 在基地 owner 为空时返回 false。探针同 CR-005。
- 最小修复与验证：选项绑定实际宠物实例与 PetId，行为设定沿现有记录保存、出击时应用。补基地 owner 用例；PET-03 实机在基地选中宠物依次操作三项，任一无故禁用不合格。

### CR-2026-10-13-008 — P2 / Fixed / COMPAT：切换语言后照料菜单继续显示旧语言

- 位置：`PetNest/PetNestCompanionCare.cs:245–248`。
- 触发与影响：生成时将当前语言的文字写进不分语言的全局 override，仅生成/切行为时重新注入；之后切语言仍显示旧的喂食、摸摸和行为文本。
- 证据 L1/L2：官方 override 机制与所有注入调用点已核对；原样注入探针中文生成后切英文，文字仍为中文。探针同 CR-005。
- 最小修复与验证：复用现有语言切换事件由 runtime owner 刷新现存选项，或显示时解析当前语言；保持幂等订阅/清理。PET-04 实机保持宠物存在并切换中英文，菜单残留旧语言不合格。

### CR-2026-10-13-009 — P2 / Fixed / COMPAT：旧远征死亡结果会同时显示死亡率 0%

- 位置：`PetNest/PetNestExpeditionService.cs:127–130`、`PetNest/PetNestExpeditionRevealView.cs:552`。
- 触发与影响：更新前已经结算、尚未翻牌的风浪档死亡记录，仍保留死亡结果；新增统一概率封顶同时用于历史结果显示，打开 PlayPending 会同时显示“死亡率 0%”与“没有回来”。
- 证据 L1：结算状态、基地 PlayPending 到结果文案的正式链已核对；本项未做独立执行或实机验证。
- 最小修复与验证：当前概率封顶只影响未结算远征；历史结果显示当时记录的概率，不更改旧死亡结果。补升级前已结算/未结算两种记录；PET-05 实机翻旧结果，概率与历史结果相互矛盾不合格。

### CR-2026-10-13-010 — P2 / Fixed / COMPAT：Boss 过滤后第一波仍可能出现龙皇

- 位置：`WavesArena/WavesArenaRuntimeModule_Start.cs:62`，影响 `WavesArenaRuntimeModule.cs:102–113` 的旧排序逻辑。
- 触发与影响：新改动使洗牌后的过滤缓存生效，但前 20 波排除强 Boss 仍按未过滤池下标处理。关闭部分 Boss 后，原池第 21 位龙皇可以成为实际第一波，即使还有 22 个启用普通 Boss。此为 CR-2026-10-12-010 的直接影响面遗漏。
- 证据 L1/L2：抽取真实启动、过滤、预处理方法，合法洗牌数据包含 20 个关闭项、22 个普通启用项、1 个龙皇，输出 `raw index=20, enabled index=0, first=boss_dragonking`。探针：`Build/dragon-review-probe/probe.py`。
- 最小修复与验证：复用现有强 Boss 集合，按启用 Boss 的实际出场顺序处理前 20 个位置，再重建缓存；不新增配置。补混合开关池；BR-01 实机关闭部分 Boss 多次开局，普通候选足够时前 20 波出现龙皇不合格。

### 既有兼容债务与未证实线索

- CR-2026-10-13-011，P2 / Fixed / COMPAT / L1+L2：`ModeH/ModeHTicketRefund.cs` 迁入的旧交付逻辑，在其他 Mod 使船票可堆叠且合并通知异常时，可能目标堆加一后又将 incoming 落地。默认包 `maxStackCount=1`，不满足触发条件；不得写成默认必现。旧探针输出 `target=2, dropped=1`。现复用共享事务按实际合并差额修正剩余原件，只有未合并余量进入不合堆入包/落地；新增堆叠兼容执行回归与旧码反例均通过。
- 兼容加固（原 UNVERIFIED，不升级为默认可达故障）：付款回执绑定选中费用数组身份、generation 与槽位；对照当前游戏 DLL 的 Cost/LoadTask/Pay 链确认真实付款保留同一数组，回归覆盖另一费用数组的同价付款拒收。
- 兼容加固（原 UNVERIFIED）：场景回调不再推定付款；取消清理 H planned 与地图意图，换槽复用现有 RestoreForSlotChange 清入口；取得 run/租约前核对真实收据。正式清槽链已复核，相关真实方法断言通过。
- UNVERIFIED：若第三方更早的 OnCostPaid 订阅者抛异常，仍可能阻断本订阅收据；缺玩家现场证据，本轮未整体替换事件/Harmony 策略，需在具体 Mod 组合中验证。
- UNVERIFIED：宿命回响近身龙裔出生点未新增可达性校验；缺真实地图阻挡证据，保留墙边/平台/不同楼层 L3 检查。
- 天空岛修改确实将 `SpawnTomb=false` 改为放行并保留 SaveCharacter 门槛；这不能单凭旧复合条件日志证明玩家当次一定由 NoDeathDrops 导致。本轮结束时用户所给 `C:/Users/GASEN/Downloads/Player(1).log` 路径不存在，仓库 `Player.log` 是 8 月旧文件，未拿它替代当次日志。
- 范围差异：当前是两次点击确认解锁、亡命档保留死亡、宠物装备延期，已有 10-12 台账称当轮确认；本次不把这些设计差异当代码 bug。

### 修复闭环（COMPAT，L1/L2）

| ID | 已实施的最小修复 | 执行证据 |
| --- | --- | --- |
| 001 | 锁定/解锁共用现有材料预留事务，按真实属性标记提交；失败归还原件，阻止点击重入与行换绑。 | ReforgeAssetTransactions 38 项；旧解锁代码 5 项转红。 |
| 002 | 赠礼共用合堆差额收据与真实入包/落地归属，显示失败不否定交付；防重入，领取前要求好感存储可写。 | 同上；旧赠礼代码 6 项转红，含提交后通知异常。 |
| 003 / 004 / 011 | 欠票未还阻止新付款；退款按真实差额交付；白手起家仅在武器确实属于玩家时承认成功。 | ModeEntryPaymentDelivery 50 项；旧码三类反例转红。 |
| 005 / 006 | 食物使用原件预留/回滚；消费前登记资产快照义务，成长接纳后沿原协调器落盘/重试；表现失败不撤销资产结果。 | PetNestCare 37 项；ContentTransactions 609 项含真实保存链 8 项；旧喂食代码反例转红。 |
| 007 / 008 / 009 | 基地选项绑定实际宠物与槽位；复用现有语言重注入；已结算远征保留历史概率，在途记录按新规则结算。 | PetNestCare、CompanionActivation 27 项、Growth 51 项；旧行为 9 类失败场景。 |
| 010 | 按过滤后实际启用顺序保护前 20 波，在启动时完成一次排序并复用缓存失效。 | AuditModeLifecycle 新增 11 项；旧排序方法反例转红。 |

修改过的重铸、Mode H、宠物守卫均做隔离副本「通过→破坏后失败→按字节还原后通过」，证据分别在 `Build/fix-20261013/reforge-negative/`、`Build/entry-fix-baseline/guard-reverse/`、`Build/review-20261013-pets/guard-negative/`。修复未提高宿主 partial 预算，58 个文件仍为 19948 行；新增工作仅在点击、入场和既有语言事件触发，不增加每帧扫描。

修复后 Windows 真编译 1196 个源文件通过（0 错误、2 个既有 CS0649），隔离 DLL SHA-256 `e584696a31e03de5c6454ea7819442774a51c56215ed916317f37c5129343ab7`，源码清单在 `Build/fix-20261013/compile/manifest.json`。全量回归初跑 127/128，通过补齐旧 ModeHReviewFixes 夹具对真实退款清理方法的依赖，重试 70 项通过，最终 128/128；未用恒成功替身代替生产逻辑。初次汇总与重试分别保留在 `Build/fix-20261013/runtime-results.json`、`Build/entry-fix-baseline/ModeHReviewFixes-results.json`。

资源阻断同步闭环（SAFE / OPERATIONAL）：从作者原件在隔离工程恢复 `production_icons` 与缺失的 `reload_metronome`，349 个公共图标及既有 348 个 Sprite 的尺寸/PPU 一致；未改发布清单，未部署游戏。完整资源校验发现天空岛检查器仍使用旧的 7 张纹理名，已改为沿 Renderer → Material → _BaseMap 的真实引用验证，复用现行作者元数据与尺寸表，检查 BC7、不可读、完整 mip 和材质绑定，保留原导航/网格判据。真实 99 材质 / 919 材质槽及作者 GUID 引用一致，天空岛包未改；7 类移除判据的隔离反向验证与 6 类真实包记录反例均准确失败。最终发布清单 74/74 包、0 错误，证据 `Build/resource-recovery-20261013/full-resource-verification-final.json`；初次 73/74 结果保留。

745 项守卫均有修复后通过证据：全量初跑 743 通过，宿主预算与退款调用链守卫修正后重跑通过，之后变化的资源属性测试与文档引用检查通过。没有实机或帧耗数据；上方 REF / GIFT / MD / MH / PET / BR 的操作、观察位置与不合格条件仍需 L3，PERF-01 同地图比较无宠物、三种行动方式和密集战斗，观察稳定帧时间、周期尖峰及切图残留。

### 复审阶段验证证据（修复前历史快照）

- 全量守卫 744 项：743 通过，DailyReportArtPropertyTest 唯一失败，原因是本机既有 production_icons 包与清单的 alias/Sprite 不一致；不能写成全部通过。日志 `Build/review-20261012-guards.log`。另核实 release 清单要求的 `Assets/ui/reload_metronome` 缺失，完整发布资源校验未通过。
- Windows 真编译：按当前官方显式清单编译 1196 个源文件、真实游戏/Harmony 引用、C# 7.3、非 Dev，输出到隔离 Build 目录；0 错误、2 个既有 CS0649。不是完整部署流水线通过。哈希和源码清单：`Build/review-20261013/compile/manifest.json`。
- 执行回归 125/125 通过：初次两项因缺环境变量失败，补游戏 DLL/Harmony 拷贝后仅复跑失败项通过；汇总 `Build/review-20261013/runtime-results.json`，保留初次与重试结果。当前夹具未覆盖上述全部新增入口，因此另做独立探针。
- Wiki 构建及 80 项导航检查通过；现金交付独立探针另有 9 项通过，包括金额守恒、堆叠上限、最多 12 堆、到账后广播异常和账户缺失留余额。
- 所有结论上限 L1/L2。没有 L3 或帧耗采样，不能承诺“无性能问题”；PERF-01 仍需在同地图比较无宠物、跟随/主动/回避及多敌人战斗，检查稳定帧时间、周期尖峰和切图后残留任务。本次提出的修复优先沿用库存事务、保存协调器、入口门和现有过滤流程，避免重写模式状态机。

<!-- 归档原文结束；以上原文按字节保留。 -->

## 2026-10-07 Player.log 复现：二次传送与终章误清场（COMPAT，L1/L2）

| ID | 级别 / 状态 / 分类 | 根因与最小修复 |
| --- | --- | --- |
| CR-2026-10-07-017 | P1 / Fixed / COMPAT | `AfterInit` 只代表官方初始化，BossRush 的延迟入口协程还会再次搬人；报名石已在旧落点生成。复用真实路牌 owner：当前场景路牌实际生成后才允许报名石出现，以路牌实际位置为锚点投影地面，与垃圾桶共用同一场地来源。 |
| CR-2026-10-07-018 | P1 / Fixed / COMPAT | 第六章独白、异步生成和决战期间普通波次 `IsActive` 仍为 false，Legacy 持续预清场因此删除女巫；征程检测实例消失收尾并重建石头。直接清场首部检查终章占场；原持续协程在占场时暂停扫描、刷怪器处理和次数预算，失败/退出后恢复。 |

用户提供的 `Player.log` 证明旧交付仍有运行时缺口：先生成石头，后执行 BossRush 传送；女巫生成成功后紧接着清理一个敌人，随后征程自动收尾。CR-016 的 active scene 缓存修复保留，但其“等待 AfterInit 即可避免旧位置”的结论不成立，由 CR-017 补齐。新修复的验证与人工步骤见 [日志复现报告](docs/reports/reviews/2026-10-07-报名石位置与冠军女巫误清场.md)。

当前修复：相关守卫 30 / 30、执行回归 117 / 117、Windows 正式编译及部署哈希一致；征程真实入口/路牌/几何 225 checks、真实预清场 661 assertions。全量守卫 737 / 738，唯一红项为未改动的 local-only 物品 ID 表已写 500104/下一可用 500105，而公开台账仍止于 500103；未修改或放宽该守卫。新制品 L3 未运行，Fixed 仅指本次代码与离线验证闭环。

## 2026-10-07 征程直接关闭与终章报名石（COMPAT，L1/L2）

| ID | 级别 / 状态 / 分类 | 根因与最小修复 |
| --- | --- | --- |
| CR-2026-10-07-015 | P1 / Fixed / COMPAT | 官方采集先消费征程 typed pending，但引擎未登记此路径的物理保存义务；随后未写盘或失败时，Tick 与关闭兜底误判无事可做。成功写入和回读后通过可选回调通知征程原引擎保留 owed/deferred，真正保存成功或切槽才清除。真实采集、关闭补盘、切槽与独立新进程文件恢复回归覆盖。 |
| CR-2026-10-07-016 | P1 / Fixed（场景缓存）；二次传送遗漏见 CR-017 / COMPAT | sceneLoaded 后 active scene 可能晚切换，终章只按 generation 缓存 false 导致报名石整局缺失。缓存加入 active scene.handle，否定结果每秒重试，并等待官方 AfterInit。原回归仅覆盖官方搬人，未覆盖 BossRush 后续二次传送；玩家日志已证实该测试缺口。 |

完整 16 项反馈复核、验证与 RQ-01～03 实机步骤见 [本轮报告](docs/reports/reviews/2026-10-07-征程重启与终章石复核.md)。用户明确关闭前第六章“已接取”；没有读取玩家档、启动游戏或推定已丢进度恢复，Fixed 表示代码和离线证据闭环。

## 2026-10-07 远端合并后的全部改动复审（COMPAT / WIRE+，L1/L2）

用户授权快进合并 `f0711934`，本地全部修复经保护快照恢复，未创建或推送公开提交。当前完整结论见 [合并复审报告](docs/reports/reviews/2026-10-07-全部改动独立深度复审.md)。远端已占用 001～005，以下本地项采用 006～014；两边重复发现的极值支付合并为 001，最终保留“先 Pay、明确拒付且余额未变、确有溢出才 Add”的窄分支。

| ID | 级别 / 状态 / 分类 | 根因、最小修复与 L2 证据 |
| --- | --- | --- |
| CR-2026-10-07-006 | P1 / Fixed / COMPAT / WIRE+ | 官方激活栅栏之后的事件／黑幕异常不会再经过 NextFrame，漏登记或放行原生 operation 使后续切图阻塞。首次 setter 登记，异常与表现结束放行，完成前保留资源；真实 Harmony、现装 DLL 与反向探针通过。 |
| CR-2026-10-07-007 | P1 / Fixed / COMPAT | 未产生岛图时无 sceneUnloaded 可供 Session 清理，成功返家后重复重载基地。无岛实例的返航派发后交回租约；真实 DispatchReturnIfReady 修前红、修后绿。 |
| CR-2026-10-07-008 | P1 / Fixed / COMPAT / WIRE+ | 返航幕布卸掉岛图后再失败，旧释放门放弃重试，目标半恢复角色可能覆写旧快照。保留 returnFailed 并保护失败返航目标的再次采集；原岛与死亡保存继续，租约／Harmony 回归通过。 |
| CR-2026-10-07-009 | P1 / Fixed / COMPAT | 按技能目标判断友军被碰撞入口复用，追敌中的友军龙裔会伤害同营主角。入口按实际碰撞双方 Team.IsEnemy 判断；真实碰撞回归与旧判据反向验证通过。 |
| CR-2026-10-07-010 | P1 / Fixed / COMPAT | 押注键写／回读一次故障留下单向 store fault，资金已扣但结算／物理保存永久受阻。同槽恢复已接受账本，空 replacement 先订阅，保留原协调器现金／物品义务；真实故障、重启、冻结赔率与换槽回归通过。 |
| CR-2026-10-07-011 | P2 / Fixed / COMPAT | 加载立即清理先于基地回调，归巢随从 ID 被清空，漏经验和场次。既有 Update 在清理前留 ID；实际归巢 AddExp 流程修前转红。 |
| CR-2026-10-07-012 | P2 / Fixed / COMPAT | 龙皇护卫龙裔降基础生命后写基值为当前生命，200% 设置时半血登场。改回读 Health.MaxHealth；10/50/100/200% 与旧代码反向回归通过。 |
| CR-2026-10-07-013 | P2 / Fixed / COMPAT | 归巢事务拒绝仍清待办与预算，真实写故障也不恢复。成功接受才消费待办，5 秒维护重试并绑定槽；已接受 pending 真正写入／回读一致后清写故障，未知 schema 屏障保留。生产模块和真实 store／协调器回归及四项反向验证通过。 |
| CR-2026-10-07-014 | P2 / Fixed / COMPAT | 普通非 Boss 预设 fallback 的龙皇／龙裔实例死亡先清 preset，全局入口在组件辨认前早返漏图鉴。两位既有死亡 owner 复用稳定身份入口；两个生产方法、普通 fallback、第三方改 key、归属与去重回归通过，逐个删调用准确转红。 |

合并后的共享内容与 H 独立保存协调器均补 sticky saving 自动恢复回归，H 的测试不再使用非 sticky 替身；荆棘补三档 finalDamage、冷却、来源及递归验证，未改玩法数值。最终全量守卫 736 / 736、一次完整回归 117 / 117、Windows 正式编译及 73 包部署验证通过；源／部署 DLL SHA-256 为 `3A378E05F60EDB9107FDD225450EBD9D2A1788907AFD4C677CFAA7716BC0F034`，14 个 Dev 标识不存在。三件资源网格已确认齐全。详细证据及人工步骤在合并报告；L3 未执行。

## 2026-10-07 最新提交独立深度复审（COMPAT / WIRE+，L1/L2）

重新从玩家入口、生产调用、现装官方 DLL / IL 与失败恢复审查 `af9bcb43`，没有把旧 Fixed 或绿测试当结论。完整逐项结论、反向证据和 R01～R18 实机步骤见 [本轮报告](docs/reports/reviews/2026-10-07-最新提交独立深度复审.md)。下述 Fixed 仅为代码与离线验证闭环；未启动游戏、访问玩家存档或提交 / 推送公开代码。

| ID | 级别 / 状态 / 分类 | 根因与最小修复 |
| --- | --- | --- |
| CR-2026-10-07-001 | P2 / Fixed / COMPAT | 官方 Pay(Cost) 忽略 cashAvailable 的预检仍相加账户与背包现金，unchecked long 溢出误拒合法大额押注。仅此上溢边界改走已有账户 Add(delta)，普通支付和账本流程保留。真实官方预检替身与现装 IL 证明；移除生产分支后金额回归和守卫均转红。 |
| CR-2026-10-07-002 | P1 / Fixed / COMPAT | inactive 巡守根下的官方子 AI 被默认 GetComponentInChildren 漏掉，首次生成或挂起恢复失败。唯一查询补 true；直接执行生产 ConfigureNavigation，旧 HEAD 在 inactive_child_navigation 实际转红，另 8 项隔离变异验证。 |
| CR-2026-10-07-003 | P1 / Fixed / COMPAT | 官方先派发实例死亡再派发全局死亡，女巫实例 owner 先清 preset，使普通击杀也漏图鉴。清理前提交稳定身份并复用原过滤 / 实例去重；三 Boss clone 名统一既有清理约定，第三方改名后仍释放自有副本。真实死亡方法、清理 helper、官方顺序共 471 条断言；移除身份调用及逐个恢复旧 clone 名均使生产回归与守卫转红。 |
| CR-2026-10-07-004 | P1 / Fixed / WIRE+ | 官方 SaveFile 置 saving 后写盘异常没有 finally，后续重试永久被 IsSaving 拦住。共享引擎和 H 的已有唯一写点复用受控同步包装，只释放自己失败调用留下的私有 saving 闩，原异常与 pending 保留。旧 sticky 测试手清闩已纠正；去掉包装后生产回归与新守卫均转红。现装 IL 钉住字段、时序和无 finally。 |
| CR-2026-10-07-005 | P1 / Fixed / COMPAT | 官方对话 UI / actor 失效独立取消终章独白，旧 catch 留下活动闩，记名石持续不可用。仅当前 runId 取消时归还召唤权，旧请求不清后继 owner；恢复旧 catch 后独立取消回归实际转红。 |

保存保护只覆盖共享内容引擎与 H 发起的同步写盘，不接管官方独立保存、Mode G / 好感旧直调；持续 IO 故障、进程终止与已丢历史数据仍有边界。未新增常驻扫描、生产源文件或存档 schema，未放宽守卫。全量守卫 736 / 736；回归覆盖 117 / 117（全量 116 加修正测试替身后复跑，保留逐次结果）；Windows 正式编译 / 73 包部署通过，源 / 部署 DLL SHA-256 `CB1DCB32458ACAA87C9366A04910F1261B3FC4DB435F20D11237491C4752B205` 一致，14 项 Dev 标识检查通过，详见本轮报告。

资源复核：起始全量守卫 735 / 735，源与部署 skyisland_fx 均直接读到三件 LootCrate 网格（199,122 B，SHA-256 `1699BADD7F674CF81B51D24AE28483F4C13E513C30B9FC2E11EFBA9C12FD67E1`），本轮未重打包。CR-2026-10-06-012 的历史缺失在当前制品上不成立，不能继续作为既有红项。旧 10-06 报告本机缺失，以下历史验证数字保留，当前结论以本轮报告为准。

## 2026-10-06 第二轮深审：征程重复报名、宠物全模式、押注全余额与晴岚黑屏（L1/L2）

用户补充与最终实施见 [完整 17 项报告](docs/reports/reviews/2026-10-06-用户反馈审核与修复.md)。本节取代首轮对征程“未复现”、宠物 G／丧尸禁入、押注固定 20,000 和敲钟地图未知的结论。以下已修复项均未作 L3 声明。

| ID | 级别 / 状态 / 分类 | 根因与修复证据 |
| --- | --- | --- |
| CR-2026-10-06-013 | P1 / Fixed / COMPAT | `Campaign/CampaignPersistence.cs:158` 恢复时先 Store 再首次订阅，订阅主动清缓存使已接受进度丢失。已改为先订阅再恢复；真实订阅旧代码转红，三类异常分别经独立写进程／读进程文件回归验证。 |
| CR-2026-10-06-014 | P1 / Fixed / COMPAT | `Campaign/CampaignOfficialQuestClient.cs:103` 故障时仍 Ready，会拿默认空章节刷新 Jeff。读屏障或写故障时暂停投影，防止“报个名”重新可接；现装 Core／EasySave3 IL 契约与官方投影夹具通过。 |
| CR-2026-10-06-015 | P1 / Fixed / COMPAT | `PetNest/PetNestCompanionSpawner.cs` staging 根 inactive 时未包含 inactive 子树，旧基地禁战可能拿不到 AI。包含 inactive 查询后在激活前停战斗树；真实 TryActivate／Agent 回归证明基地禁战、出击新实体正常 AI／伤害，并覆盖换队、换主角、死亡和长加载。 |
| CR-2026-10-06-016 | P2 / Fixed / COMPAT | `MapSelection/BossRushMapSelectionHelper.cs:220` 地图费用仍残留 868 回退，首轮只修 Mode D 漏了此入口。两条入口回退共享发布常量 500001；真实地图费用与注册失败回归通过。 |
| CR-2026-10-06-017 | P1 / Fixed / WIRE+ | `SkyIsland/SkyIslandSceneReferenceBridge.cs` 与 `SkyIslandRaidLease.cs` 在官方加载异常后漏 Hide，且早期分帧等待不观察取消。只补本租约黑幕引用计数，观察四处官方等待并释放目标 operation 的激活阻塞，资源和补丁延迟到各自真正完成再释放。真实 Harmony／现装 DLL／租约回归与两项反向验证通过。 |
| CR-2026-10-06-018 | P1 / Fixed / SCHEMA+ | `ModeH/ModeHCashBetService.cs` 大额乘法、胜率、估值及累计有溢出风险，恢复会按变化后的分数赔付。decimal／long 安全计算，锁盘复验上限和扣款，新增可选冻结分子／分母／胜负结果；旧 v1/v2/v3 可读，小额零返还赢注和 long.MinValue 展示均正确。 |

按用户裁决，宠物仅 H（含待入场）禁止；G 清场／Boss 结案沿用现有豁免，丧尸清场显式排除宠物身份，宠物攻击正常消费 Boss 防御；不把宠物计为敌人。押注只扣本金，上限为 min(余额, floor(余额÷本场真实返还倍率))，取消固定 20,000 上限，UI 用归一化整数进度，大额不经过 float。

补充黑屏兼容：当前源与部署包 shader 判包通过；`SkyIslandRendering` 入场按 shader 去重校验 GBuffer，旧 Forward-only 包虽然 isSupported 也不会静默进入黑地形。天空岛“归航钟”没有女巫生成调用，敲钟写 Ending 后向钟守交付。

验证：117 / 117 全量执行回归，734 / 735 全量守卫；唯一失败仍是首轮 CR-012 既有特效包缺三件搜刮箱网格。Windows 正式编译／部署通过，DLL SHA-256 `0F109A2031B81F4EA376AF862F72AEE86624DD44A851E46B61C6348F4B7F883C`，14 项 Dev 标识检查通过，未启动游戏／读取玩家存档。

## 2026-10-06 玩家 16 项反馈审核（COMPAT / SCHEMA+，L1/L2）

逐项结论、生产路径、故障边界与 UF-01～15 实机步骤见 [审核报告](docs/reports/reviews/2026-10-06-用户反馈审核与修复.md)。本轮未启动游戏、未读取或修改玩家存档。以下 Fixed 只表示代码与离线验证闭环，不表示 L3 已通过。

| ID | 级别 / 状态 | 证据与修复 |
| --- | --- | --- |
| CR-2026-10-06-001 | P1 / Fixed / COMPAT | `ZombieMode/ZombieModeSpawner.cs` 的 Boss 全图点可落在追踪范围外；复用最近可达点、拥挤环和追踪距离，ZombieModeSpawnRuntime 覆盖。 |
| CR-2026-10-06-002 | P1 / Fixed / COMPAT | `PetNest/PetNestModeGate.cs` 允许名单排除普通出击；最终按用户裁决允许所有游戏地图与模式，仅 H（含待入场）禁止，基地由独立闲逛 owner 管理。PetNestGrowth 覆盖；旧 G／丧尸禁入描述已撤销。 |
| CR-2026-10-06-003 | P1 / Fixed / COMPAT | 基地宠物未禁战；`PetNestCompanionSpawner.cs` 显示前停官方 AI 子树并复用跟随，基地调用显式 allowCombat:false，ManualSeptemberReview 覆盖。 |
| CR-2026-10-06-004 | P1 / Fixed / COMPAT | `SkyIslandSession.cs` 与 `ModeHRuntimeModule_SceneFlow.cs` 在 A* 正扫描时立即扫描或选址，会触发返家；复用有界等待，导航未就绪不可提前接管。 |
| CR-2026-10-06-005 | P1 / Fixed / COMPAT | `CampaignFinalBoss.cs` 把竞技场环境已激活误判成普通波次在战斗，挡住记名石；改为同时检查 IsActive，CampaignPlayability 覆盖。 |
| CR-2026-10-06-006 | P1 / Fixed / COMPAT | `ModeD/ModeD.cs` 注册未就绪时把船票 ID 回退成 868；改用共享 500001 常量，ModeDEntryOwnership 覆盖。 |
| CR-2026-10-06-007 | P1 / Fixed / COMPAT | 龙皇、女巫注册被旧 static 成功标记阻断，目录清空后无法补登记；改查当前目录，WavesArenaPresetWeight 覆盖三 Boss 重建。 |
| CR-2026-10-06-008 | P2 / Fixed / COMPAT | 女巫基础预设查找缓存失败或销毁对象，迟到资源无法恢复；仅成功有效结果早返，执行回归覆盖迟到与 Unity 销毁语义。 |
| CR-2026-10-06-009 | P2 / Fixed / COMPAT | `CodexKillCollector.cs` 仅用可变 nameKey 归档，第三方改名可把龙皇记成观测者；复用已有能力组件识别，普通杂兵轻门与后续命中 O(1) 保留，图鉴回归覆盖。 |
| CR-2026-10-06-010 | P1 / Fixed / COMPAT | Mode E 猎犬友军恢复强追玩家，龙裔技能固定指主角；按友军身份禁强追、共用官方 AI 敌对目标，ModeECombatTargeting 覆盖。 |
| CR-2026-10-06-011 | P2 / Fixed / COMPAT | `ModeDRuntimeModule_Waves.cs` 对已乘生命比例的 Value 求 Add 增量会二次缩放并让当前血量与上限不一致；改为每波 3% 整体乘算并回读上限，BossHealthScaling 覆盖 50/100/200。 |
| CR-2026-10-06-012 | P2 / Rechecked 2026-10-07 / OPERATIONAL | 10-06 历史记录为特效包缺三件网格；10-07 源 / 部署包均直接读到三件，原守卫通过。当前资源缺口不成立，本轮未重打包，未把资源存在当画面验收。 |

首轮待确认项已重新调查：征程故障恢复重置见 CR-013／014；天空岛归航钟没有女巫生成步骤。本次按用户明确的鸭王杯 Mode H 复核，仍未从当前生产链证实“正常观众被全员攻击”。未接序章刷零号区守卫被当前前置／异步复核门反证。随机敌人 Mod 全面兼容性未实机测试。

验证：115 / 115 执行回归；734 / 735 全量守卫，唯一失败 CR-012；Windows 正式编译通过，1148 源文件，正式 DLL 源与目标 SHA-256 `1875537F...97E2F93B` 一致，Dev 标识检查通过。详细完整哈希和测试边界见报告。

## 2026-10-29 HEAD a8aed728 全面复审（4 项已于 2026-10-30 修复；COMPAT，L3 待验）

起点工作区干净，审查对象为 HEAD `a8aed728`。逐调用链复核 `41360aa4..a8aed728` 最新改动及其直接影响面，同时抽查未改动大模块的关键入口、退出、异步回调和存档边界。覆盖共享持久层、遗种巢、成就、好感、野外趣事、霜之哀伤、F3、标准竞技场、Mode D–H、丧尸、征程、天空岛和随机事件；全仓守卫与已有执行回归均运行。大模块采用关键路径抽查，不表示所有源码逐行或所有状态组合穷举。

2026-10-29 仅审查与登记；2026-10-30 按 owner「全部修复」完成以下四项生产修复及回归。下面保留原始触发与审查证据，不将历史报告作为确认依据，也不表示四项均由最后一个提交引入。没有提交、部署到真实游戏目录、启动游戏或访问玩家存档。

### CR-2026-10-29-008 · P1 / COMPAT · 零到账的远征补发失败仍可阻塞出击中的崽包保存

- 状态：Fixed（2026-10-30），L1 + L2，L3 待验；CR-2026-10-29-007 修复后的残余分支。
- 位置：`PetNest/PetNestExpeditionService.cs:585-590`、`:629-637`；后续阻塞在 `PetNest/PetNestSaveCoordinator.cs:148`。
- 触发：基地里有已结算欠奖，现金已经到账，但剩余物品的真实 prefab 暂时不可用。补发先调用 `RequireAssetSnapshot` 登记必须采集基地仓库的义务，实际没有调用现金或物品交付；无进展分支只提交诊断计数或中止事务，既不申请物理保存，也不撤销本次空义务。
- 证据：链接真实远征服务、Bundle、崽包 Store、共享保存引擎和协调器的隔离探针确认 `Adds=0`、无物品交付、`HasDeferredFlush=False`。额外模拟官方 `LevelManager.NotifySaveBeforeLoadScene` 的 Collect + SaveFile，物理写成功一次，义务仍保留；切到没有 `PlayerStorage` 的出击场景后，崽包前置检查和 Store 均成功，`RequestAssetFlush` 返回 `asset_save_not_ready:storage_instance`。官方 SaveFile 没有通知该协调器清义务，`PetNestPersistence.HandleCollectSaveData` 也只采集/flush，因而常规切图保存不能消除此状态。证据：`Build/review-head-20261029/persistence-transition/result.log`；原始探针 `Build/review-persistence-20261029/probe.log`。
- 影响：一次未到账的奖励重试把后续崽包转移绑定到出击图不存在的基地仓库，造成保存失败并反复提示，符合此前修复想消除的阻塞类型。
- 建议：补发持有 `AssetSnapshotToken`，在确认尚未调用任何资产变更 API 的失败路径撤销本次新建义务，或在基地妥善结清该批次。不能单凭奖励游标没有前进就撤销，外部通知可能在资产已变更后抛异常；已有真实欠账和重入的新义务必须保留。
- 修复：持有本次 token，以 `ref assetDeliveryStarted` 在现金/物品外部 API 调用前置位，`finally` 仅在投递尚未开始时撤销。缺 prefab、实例化/身份/盖章失败及计数封顶不再遗留空义务；旧 owner、重入 owner 和可能已变更资产的异常路径保留。ContentTransactions 新回归在旧代码先红、修后 698 条断言通过；两项同步守卫的 6 个隔离反向探针均命中并按字节还原，证据 `Build/fixes-20261030/content-before.log`、`content-after.log`、`asset-guard-negative-results.json`。
- 验证需求：补齐“现金已领 + 物品 prefab 缺失 + 官方切图前保存成功 + 出击崽包转移”回归，同时保留部分发奖、外部通知抛错、已有义务与重入 owner 的保护。L3 在专用测试档模拟缺资源后进出基地，观察崽包转移是否仍报仓库未就绪，并确认重载后的资产一致性。

### CR-2026-10-29-009 · P2 / COMPAT · 宝箱扑跳落地冲击忽略墙体遮挡

- 状态：Fixed（2026-10-30），L1 + L2，L3 待验；当前既有缺陷，与已修的炮弹撞墙分支不同。
- 位置：`Integration/FieldAdventures/Mimic/GreedyMimicEncounter.cs:395-396`。
- 触发与影响：扑跳预警锁定落点后，玩家移动到附近薄墙另一侧，只要仍在落地半径内且高度差小于 2.5 米，就会被直接扣血。落点自身的净空检查不覆盖整个冲击半径，合法落点也能出现这一条件。
- 证据：真实 Encounter、Rules、官方 HealthSimpleBase / DamageReceiver 隔离执行，落点 z=12、玩家 z=14，墙体位于两者之间；未投喂时身位半径 1.1 米、冲击半径 2.4 米，墙距落点 1.5 米不妨碍落点净空。遮挡查询分别返回无遮挡/有遮挡，当前实现两种情况均造成 26 伤害。只在隔离副本补 `Unblocked(leapTo, p)` 后，无遮挡仍伤 26、有墙伤害为 0。真实 PhysX 未执行。证据：`Build/review-integration-20261029/pounce-evidence.json`、`pounce-current.log`、`pounce-occlusion-counterfactual.log`。
- 建议：扑跳伤害结算复用舌击和炸弹已有的 `Unblocked` 门控，保留落地视觉、伤害值、半径和后续连招。
- 修复：落地伤害在原半径/高差判定后增加 `Unblocked(leapTo, p)`。执行回归覆盖薄墙分割冲击范围、无遮挡伤害、半径和高度边界；旧生产先红，4 个隔离反向探针验证承重判据。
- 验证需求：覆盖墙前/墙后、冲击半径边缘、落点有效但冲击区域被墙分割的情形；L3 在薄墙拐角观察扑跳预警后躲到墙后是否仍掉血。

### CR-2026-10-29-010 · P2 / COMPAT · 烟花试用品异步达标后遗漏完成通知和借用收尾

- 状态：Fixed（2026-10-30），L1 + L2，L3 待验；当前既有缺陷。
- 位置：`Integration/FieldAdventures/Prototypes/DangerousPrototypeRuntimeModule.cs:93`、`:117-125`；仅有的成功收尾在 `:369-373`。
- 触发：巨型烟花筒（GrandFinale）的主弹或子弹在后续 `OnUpdate → TickFinales → TryHurt → ObserveHit` 中达到目标，规则立即变成 `Completed=true / Active=false`。OnUpdate 随后从 `!rules.Active` 分支返回；成功的 `EndLease(false)` 和完成通知仅存在于同步的 `OnShot` 尾部。再次开枪又被 `IsHeld()` 内的 Active 条件提前拦截，不能补做收尾。
- 证据：从生产文件逐字抽取 OnUpdate、OnShot、LaunchFinale、TickFinales、Explode、TryHurt、EndLease 等方法，链接真实 Rules，用隔离宿主/物理/视觉替身执行。真实烟花爆炸达成 10 次命中后，`completed=True, subscribed=True, borrower=True, rig=True, notifications=0`；再开一枪并推进 200 秒仍保持同样残留。证据：`Build/review-head-20261029/finale-completion/result.log`。现有 `FieldAdventurePrototypeRuntime` 只验证射向/后坐，并将 FireSpecial 替身化，已有通过结果不覆盖此路径。
- 影响：试验已完成却无达标提示，枪上试用品模型和借用事件保持到换枪/切图等后续操作；试验台仍可按 Completed 状态领奖，未证实奖励丢失。
- 建议：成功收尾由一个幂等入口负责，同步射击和异步爆炸达标均调用，执行退订、清借用引用、收模型与一次性完成通知，同时保留已发射烟花的尾效。
- 修复：同步 OnShot 与 TickFinales 后共用 `CompleteLeaseIfReady()`，在 Active 早返前通过 lease owner 幂等收尾并通知；保留在途烟花的 Shooter 与尾效。新增 FieldAdventurePrototypeCompletion 执行真实方法，覆盖主弹、子弹、收枪后达标、重复 Tick/开枪、规则领奖、暂停、取消与超时；旧生产先红，81 条断言与 4 个隔离反向探针通过，真实奖励交付仍待实机。
- 验证需求：覆盖主弹达标、子弹达标、达标后不换枪等待、再次开枪、领奖和切图；L3 观察完成提示及手持模型是否及时撤去。

### CR-2026-10-29-011 · P2 / COMPAT · F3 数字输入会误触发录制快捷键

- 状态：Fixed（2026-10-30），L1 + L2，L3 待验；只影响 Dev 构建。
- 位置：`DebugAndTools/PromoRecording/PromoRecordingDirector.cs:102`、`:127-133`。
- 触发与影响：录制模式保持运行时打开 F3 的物品/金额输入框，用小键盘输入数字。HandleKeys 无条件先于暂停门执行，原始 `Input.GetKeyDown` 也不检查官方输入阻塞或输入框焦点：输入 3 会切换拍摄项，0 发起三个靶子生成，1 销毁录制组件。F3 的 `InputManager.DisableInput` 只登记官方输入阻塞源，不会截获 Unity 原始按键查询。
- 证据：完整生产 PromoRecordingDirector.cs 配现有生命周期夹具的宿主替身，将 `IsGamePaused` 设为 true 后驱动实际 Update：数字 3 令 index 从 -1 变 0，数字 0 产生 3 个敌人请求，数字 1 销毁导演。证据：`Build/review-head-20261029/recording-input/result.log`。输入焦点/实际 UI 尚未 L3。
- 建议：处理录制快捷键前检查 F3/模态输入与文本框焦点，暂停菜单中不消费拍摄操作；保留正常录制时的小键盘兼容和录制自身暂停键。
- 修复：快捷键统一检查官方暂停、timeScale、模态租约、官方输入和 legacy/TMP 焦点，录制自身 paused 不屏蔽 Home/7 恢复。真实 Update 回归在旧代码先红、修后 319 条断言通过，7 个隔离反向探针确认各门及恢复键；证据 `Build/fix-recording-input-20261030/`。
- 验证需求：录制中分别在 F3 金额、数量和属性输入框键入含 0/1/3/7/9 的数值，确认不会刷怪、切项或结束；关闭输入界面后快捷键照常生效。

2026-10-30 修复验证：全量守卫 752 PASS / 0 FAIL；Windows 正式/Dev 隔离真编译通过，独立复核无新增 confirmed issue。全量回归首轮 148 PASS / 1 组视觉夹具超时；单独延长该次等待重跑，真实 Unity 基线和 6 项原生反向验证通过，最终 149 组均有本轮通过证据，是多轮合并。原日志、各次结果、合并清单和源码/DLL 哈希证据见 `Build/fixes-20261030/`，详细修复与 FIX30-01～04 实机步骤见 `FIX_TRACKER.md`。未取得 L3，未提交或部署。

2026-10-29 审查验证：

- `python tools/run_guards.py --verbose`：752 PASS / 0 NEW-FAIL / 0 KNOWN-RED，未使用 source-only；日志 `Build/review-head-20261029/guards.log`。
- `python tools/run_runtime_regressions.py --jobs 4`：148 组 PASS / 0 FAIL；汇总 `Build/review-head-20261029/regression-results.json`，日志 `regressions.log`。新增审查探针单独执行，现有套件全绿不覆盖上述四项遗漏。
- Windows 官方脚本正式和 Dev 构建均退出 0，使用本机游戏 Managed 的独立拷贝。只有 ModeHUIPages 两个既有 CS0649 警告。隔离目录没有 Mod 子目录，脚本的自动复制未完成，本轮不将其记为部署或发布资源验证。日志 `Build/review-head-20261029/compile-release.log`、`compile-dev.log`；两种 DLL 分别保留，`Build/BossRush.dll` 已还原为本轮正式产物。
- `check_dll_identifiers.py`：正式 DLL 不含所检查的 14 个 Dev 专用标识，Dev DLL 能检出全部 14 个，正反对照均通过。
- 未取得 L3：真实输入栈、场景物理遮挡、过图存档时序和运行帧耗仍需游戏内验证。审查探针模拟宿主，不视作实机证据。

<!-- 2026-11-13 archive byte SHA-256: 04652d5ce38170410f167fc908553bd4016a9e12aedf9d1bdac83decee7d2057 -->

## 2026-10-11 最近五次提交审查修复（COMPAT / SAFE，L1/L2）

| ID | 等级 / 状态 / 分类 | 修复与验证边界 |
| --- | --- | --- |
| CR-2026-10-11-001 | P2 / Fixed / COMPAT | 冠军有效战斗遇到零游戏帧时长时不推进 Update 内招式；暂停与拍照保留冲锋，失效 owner 仍清理。真实 Update / Dashes 暂停与恢复回归通过。 |
| CR-2026-10-11-002 | P2 / Fixed / COMPAT | 穿墙冲锋以不超过 50 ms 的子步消费整帧时间，逐段验证地面；超时采用位移帧的已消费时间，途中取消停止剩余子步。120/60/30/20/10 FPS、交替长帧、断崖/高度、穿墙、翻滚与部分安全段伤害回归通过。 |
| CR-2026-10-11-003 | P2 / Fixed / COMPAT | 棍卫三档地面光带显式启用游戏时间；玩家默认仍用未缩放时间，光带几何、颜色与寿命参数不变。完整生产光带与棍卫前摇回归覆盖拍照、慢动作、结束与销毁。 |
| CR-2026-10-11-004 | P2 / Fixed / SAFE | 两个 2026-09-23 已闭环章节逐字追加到既有月归档，正文留索引；原文 SHA-256 与归档字节一致，1500 行上限未放宽。LedgerSizeGuard 通过。 |

新增执行入口 `SandstormCombatTiming`，旧代码先有 8 个场景失败，修复后通过；原 SandstormCombatRuntime / SandstormChampionPattern 继续覆盖完整调度表。只增加普通分支与小步地面检查，不改伤害、招式数值、音效、资源、存档或 Harmony 目标。最终守卫、正式编译及回归证据见 FIX_TRACKER 同日条目；没有实机 L3，不以离线通过承诺观感或性能。

## 2026-10-10 提交前复核（COMPAT / SAFE / OPERATIONAL，L1/L2）

- CR-2026-10-10-004，P1 / Fixed：钟守的商品原仅挂本人交互，`SkyIslandResidents.SpawnOneAsync` 会跳过婚后居民，缺席时岛内无法兑换。`SkyIslandWorldStoryServices` 现让 `Search_H` 复用同一 `ReloadMetronomeShopInteractable`，装配/清理与渡口商店共用方法，不增加 Tick。真实方法回归 955 项通过；断开钟庭入口的隔离探针准确转红，字节与 SHA-256 还原后通过。本人及婚后基地入口保持不变，实机可见性待验。
- CR-2026-10-10-005，P2 / Fixed：AchievementIcons 与 ResourceProduction 的旧 Unity 替身缺少共享 `ProductionIconCache.CloneTexture` 使用的 GraphicsFormat / CopyTexture API，导致两组回归编译失败。仅补共享测试替身，新增不支持、尺寸/格式/mip/采样参数与异常释放断言；两组回归均通过，不改变生产复制逻辑，不代表真实 GPU 像素或耗时通过。

- CR-2026-10-10-006，P2 / Fixed：已提交的点名册资源清单要求原图和正式包 alias，但本机两者均缺，导致 DailyReportArt 正式资源校验失败。复用 owner 指定作者工程原 PNG，以现有 IconsBuild 重建并只替换本地 production_icons；349 个 alias/Sprite 与压缩、预算、日报像素检查通过，旧包已备份。未部署实机，私有资源不进公开 commit。完整证据见[提交前审核报告](docs/reports/reviews/2026-10-10-提交前全面审核.md)。

## 2026-10-10 节拍器生产图标持有（COMPAT，L1/L2）

- CR-2026-10-10-003，P2 / Fixed：节拍器接入独立资源包时直接把包内 Sprite 交给持久物品 prefab，`ReloadMetronomeAssets.ResetStaticCaches()` 的 `Unload(true)` 会销毁其依赖贴图。已改为 `ReloadMetronomeIcon` 经 `ProductionIconCache.CloneTexture` 持有 GPU 副本，并以组件实例 ID 限定释放 owner；普通物品克隆销毁不释放副本。守卫删除实际 GPU 复制调用后按预期转红，按字节恢复、SHA-256 核对后通过。此项为交付前静态发现，热重载实机仍待验。

## 2026-10-10 点名册获取与商店收口（COMPAT，L1/L2）

- CR-2026-10-10-001，P1 / Fixed：先前把唯一获取途径接到普通玩家无法正常遇到的小满示例蓝图。商品迁至天空岛浮舟 sky_fuzhou，好感 3 级、售价 20000；Search_A 渡口工台追加同配置商店，兜底婚后离岛和居民生成失败。数据回归 666 条、婚姻 949 条、交互 949 条通过；删除装配/清理接线与错误 NPC ID 等 6 个隔离探针准确转红。
- CR-2026-10-10-002，P2 / Fixed：NPCShopSystem.Cleanup 销毁店铺对象却未关闭官方 StockShopView，owner 回收或 runtime 清理后仍可能残留窗口与输入屏蔽。现先停服务、退订，再仅关闭显示当前店且仍打开的 View；NPCShopPayment 18 条通过，旧 Cleanup 与删 Target 归属检查均在隔离副本转红。

743 项守卫、Windows 正式编译和 73 包部署哈希通过；13 个关键部署文件另行匹配。L3 待 RC-FZ-01～05，见[浮舟商店修正报告](docs/reports/testing/2026-10-10-点名册浮舟商店修正.md)。

## 2026-10-09 小满商店升级提示（COMPAT，L1/L2）

- CR-2026-10-09-001，P2 / Fixed：PermanentDuckNpcAffinityConfig.UnlocksByLevel 与 AffinityUIManager 都添加“解锁”/“Unlocked”前缀，导致好感升级横幅重复显示。配置改为仅返回 ShopName；中英文完整名称回归先确认旧实现失败，修正后 PermanentDuckNpcDialogue 666 checks 通过。正式编译部署完成；真实横幅与婚后购买待 RC-05 实机检查。见[点名册交付报告](docs/reports/testing/2026-10-09-点名册与小满商店交付.md)。

## 2026-10-08 噬魂挽歌内部名称显示（COMPAT，L1/L2）

- CR-2026-10-08-021，P1 / Fixed：500044 专属包走 EquipmentFactory，旧装配只登记 ItemFactory 与实例恢复；文本位于配置末段，未接统一启动/语言刷新。首次查看可能漏出 PhantomScythe_Melee_Item，切语言保留旧文本。补装备配置器 TypeID 过滤、统一文本注入及实际 raw key/历史别名，先命名再配置组件；保留编号和资源身份。实际包字段已读回；28 项生产入口/文本断言、4 个行为与 1 个登记守卫反向探针通过。见[文本修复报告](docs/reports/testing/2026-10-08-噬魂挽歌内部名称显示修复.md)。

提交前再次独立复核 CR-2026-10-08-018～021，未发现新增 confirmed issue。提交候选全量 743 项守卫、122 组回归与 Windows 正式编译通过；竞技场另做重入取消及 MoveNext / Current 异常释放探针，57 项通过。L3、完整 Unity 生命周期及自定义位置地图旧流程的边界见[提交前复核报告](docs/reports/reviews/2026-10-08-天空岛与镰刀提交前复核.md)。

## 2026-10-08 天空岛入场与兼容恢复（COMPAT / WIRE+，L1/L2）

- CR-2026-10-08-018，P1 / Fixed：旧竞技场等待跨图迟到派发，可能在岛上误启动裸装 Mode D。由 Integration owner 绑定原场景、请求代数和角色，在切图、后继请求与销毁时取消；超时不派发，嵌套协程透传并释放。LegacyArenaEntry 53 项及模式 / 征程接线回归通过，旧码与归属 / 取消变异准确转红。
- CR-2026-10-08-019，P1 / Fixed：不支持或缺少 GBuffer 的世界 shader 原来直接阻断整趟入场。现按支持与 GBuffer 检查选择本机官方材质，岛面 / 水面优先双面 Mask，保留世界材质名、贴图与参数；全部候选不可用及碰撞缺失仍拒绝。完整生产渲染类 180 项与旧码 / 7 类变异通过。本机官方 Cull、GBuffer 及当前包 alpha / 单位 ST 已核实，GPU 等价与新增图形后端支持未承诺。
- CR-2026-10-08-020，P1 / Fixed：慢读包挤占相机激活预算、导航 owner / data 延迟以及可选表现失败均可能误返航。激活独立计时，导航真实就绪后再扫描；HUD / 灰显 / 路灯 / 音景 / 居民 / 预热隔离，失败清理，居民装置任务兜底。预热 Build 上层与 owner 取消均释放，首个失败原因在基地黑幕后提示。租约 100、婚姻 949、战斗 64 条执行验证及 9 个隔离反向探针通过。

Fixed 表示代码与 L2 闭环；全量 743 项守卫、122 组回归、Windows 正式构建与 73 包部署哈希验证通过，最终引用清理另复跑相关验证。尚未取得反馈玩家当次日志或 L3，不能宣称已经确认玩家当次根因、实际画面或性能通过。证据与 SI-01～06 人工步骤见 [入场修复报告](docs/reports/sky-island/2026-10-08-天空岛入场与兼容修复.md)。

## 2026-10-08 未提交改动全面审核（COMPAT / OPERATIONAL，L1/L2）

| ID | 级别 / 状态 | 证据、根因与修复 |
| --- | --- | --- |
| CR-2026-10-08-014 | P1 / Fixed | F3 清空失败仍留下默认 pending，后续 Tick 可能真正清空。生产事务回归确认；改候选 store 保存，失败恢复原快照与重试义务，确认槽号再次核对，提交成功后的界面异常不误报失败，并清旧对白队列。 |
| CR-2026-10-08-015 | P2 / Fixed | 原磁盘诊断走官方内存缓存。改 ES3 File 显式读回；遗漏物理更新的故障注入与改回 Cache 的反向探针准确失败。Dev 真编译补齐 EasySave3 引用和构造器重载。 |
| CR-2026-10-08-016 | P1 / Fixed | 三 Boss 补注册时配置尚未载入，单纯作废筛选或立即读默认配置均不闭环。按真实宿主 Awake → LoadConfig → OnStart 顺序回归，由 BossFilter.OnStart 统一恢复实际禁用状态/因子；20 项反向探针通过。 |
| CR-2026-10-08-017 | P2 / Fixed | 共享包卸载摧毁地雷盒持久 prefab 借用的图标。生产 Config/Icon 回归重现，由 prefab 持有独立压缩 Texture/Sprite 副本；4 项资源所有权反向探针通过。 |

全量 743 项守卫、120 组回归、最终征程专项回归、Windows Dev/正式编译及部署哈希验证通过；保留 L3 与实际性能采样缺口。逐项需求、制品哈希与人工验收见 [审核报告](docs/reports/reviews/2026-10-08-未提交改动全面审核.md)。

## 2026-10-08 实档章节缺失、沙圈出生点与末阶段调度（COMPAT，L1/L2）

- CR-2026-10-08-008，P1 / Fixed：授权只读的实际征程 JSON 缺少整个 chapters 字段，前五章交付 token 仍在。以共享显式 JSON 编解码替换 Unity DTO 序列化，按持久化交付凭据兼容恢复，不重新发奖。
- CR-2026-10-08-009，P2 / Fixed：双生沙圈把 target 作为出生位置，直接落在玩家两侧。现统一使用 Boss 发射点贴地，并保持接触或到时凝柱。

末阶段停在首次换侧为日志确认的症状，宿主触发点尚未复现；局部改为 Update 驱动嵌套招式及定时等待，隔离回归验证宿主停止协程不会中断主攻击。泡泡官方 Hurt / HealthSimpleBase / OnShotDown 接线执行回归通过，外观更新为空心薄弧及细砂裂光。证据边界及人工验收见 [本轮报告](docs/reports/testing/2026-10-08-实档章节恢复与沙暴战斗修复.md)。没有离线修改玩家存档，未启动游戏。

## 2026-10-08 首次读档时机、沙暴持续与星阙命中（COMPAT，L1/L2）

- CR-2026-10-08-005，P1 / Fixed：征程主菜单阶段缓存未就绪的槽位并提前锁定初始化；对齐天空岛序章的关卡就绪门，已加载同槽保留退出保存，未知事实不反锁线索。真实生产读写/延迟加载/退出/换槽及 9 对独立写读进程回归通过。
- CR-2026-10-08-006，P1 / Fixed：召卫清除沙柱且存活门禁止喷弹；改并行召卫与沙柱独立寿命，转阶段也保留场上柱。
- CR-2026-10-08-007，P2 / Fixed：星阙重击没有核验 Hurt 结果及实际掉血，空砸仍强反馈；现真实伤害才触发停顿、震屏、击退，兼容沙泡简单生命并移除重复提示。

Fixed 为代码和离线闭环，真实重启与战斗尚待 L3。新制品、机制来源和实机步骤见 [升级报告](docs/reports/testing/2026-10-08-征程重启进度与猪鲨机制升级.md)。

## 2026-10-08 沙暴冠军接管与移动（COMPAT，L1/L2）

- CR-2026-10-08-012，P1 / Fixed：NodeCanvas BehaviourTree 继承 ScriptableObject，旧暂停辅助类转 Component 得空，原图可继续跑。新冠军/棍卫局部显式 Stop 四图与 owner，停 AI 子树、剥原武器和技能；未整体替换共享辅助类。
- CR-2026-10-08-013，P1 / Fixed：新冠军连续移动使用 SetPosition，官方每次暂停贴地并清速度，且每米近点 0.8 门槛可拒绝正常地板；改用官方 SetForceMoveVelocity / ECM2 与低频 A* 绕障，根碰撞体不放大，受阻后结束整组连冲转绕障。

用户反馈站桩，日志确认生成成功及 BehaviourTrees:0；没有记录具体地形拒绝分支。Fixed 表示代码与 L2 验证闭环，未宣称新 DLL 实机移动通过。小弟无掉落创建窗口、额外奖励过滤和清理接线已检查；证据见 [修复报告](docs/reports/testing/2026-10-08-沙暴冠军站桩与召唤修复.md)。

## 2026-10-08 进入竞技场的额外预热（COMPAT，L1/L2）

- CR-2026-10-08-010，P2 / Fixed：普通 DEMO 场景无条件启动整套 Mode E 预热；已删除场景公共路径的启动，E/F 实际入口仍保留按需准备。
- CR-2026-10-08-011，P2 / Fixed：焚皇戟管理器切图时同步加载龙王包，背包闲置也承担成本；现由主玩家手持事件触发异步加载并分帧扩池，离手/死亡/切图/停用取消，预览不抢同步请求。

本轮日志可证旧戟初始化时载包，Mode E 的 1607.5 ms 仅来自此前对话，本轮未重获竞技场样本。报名石无主因证据，性能提升比例和视觉手感等待 L3。守卫、回归、正式构建及部署核对记录见 [交付报告](docs/reports/testing/2026-10-08-沙暴冠军与星阙交付.md)。

## 2026-10-08 空仓地雷盒全面复审（COMPAT / SAFE，L1/L2）

| ID | 级别 / 状态 / 分类 | 根因与最小修复 |
| --- | --- | --- |
| CR-2026-10-08-002 | P2 / Fixed / COMPAT | ManualEquipmentRecovery 夹具未链接新增引用的 BossRushItemIds，导致 CS0103；补链接真实 Config/ConfigItemIds.cs，复跑 57 checks 通过。 |
| CR-2026-10-08-003 | P2 / Fixed / COMPAT | 地雷只等待目标场景 LevelBeginInitializing 取消，官方旧场景黑幕渐变期间仍可引爆。订阅 SceneLoader.onStartedLoadingScene 即时取消，使用判据检查 IsSceneLoading，阻断回调中开始切图后的剩余目标。旧生产代码失败后补修，地雷回归扩为 17 场景 / 223 断言。 |
| CR-2026-10-08-004 | P2 / Fixed / SAFE | 中英 Mod 简介仍写 37 / 20 件装备，和本轮 38 / 21 不一致。同步 WikiContent 源文并补全掉落专题与切图取消说明。 |

全量守卫 738 / 738、执行回归 118 / 118、Windows 正式编译、Wiki 构建与 80 项导航检查通过；未发现剩余 confirmed issue，L3 尚未运行。证据与剩余实机步骤见 [全面复审记录](docs/reports/reviews/2026-10-08-空仓地雷盒全面复审.md)。

## 2026-10-08 空仓地雷盒实现期复核（COMPAT，L1）

CR-2026-10-08-001：P2 / Fixed。新图腾动态 prefab 使用 DontDestroyOnLoad 并留在 ItemAssetsCollection；初版却由 NewWeaponRuntime cleanup 销毁程序化 Sprite/Texture，同进程重新启用时复用旧 prefab 会继续引用失效图标。改由动态 prefab 上的组件拥有资源，用创建者 instanceId 保护共享图标，宿主 cleanup 不再释放它。当前代码审查与正式编译通过；实际热重载未做 L3，证据和验收步骤见 [交付记录](docs/reports/testing/2026-10-08-空仓地雷盒交付与验收.md)。

<!-- 2026-11-19 archive byte SHA-256: f5df1df2845bea8b8a3983e42c3d73eb0cf99451fb47ea8eb608684a6257eaee -->

## 2026-10-18 v2.3.5 之后五个提交审查（001～023 全部 Fixed，COMPAT / OPERATIONAL，L1/L2，L3 待 owner）

范围 `3abfddcc..e25005ee`：`5a835089`、`9f9f9449`、`1170e834`、`c09c53cb`、`e25005ee`。审查时 HEAD 隔离签出 Windows 正式编译 0 错误；全量守卫 747/747；相关执行回归 7 项全过。没有 P0 / P1。下列位置按审查时 HEAD 行号；owner 要求全部修复，钻戒限量与官方存档键两条授权按好玩优先自定。

| ID | 级 / 分类 | 问题 | 位置 |
| --- | --- | --- | --- |
| CR-2026-10-18-001 | P2 / COMPAT | 丧尸模式减伤按负数累加，判上限用正数 0.40，满级后仍出卡、选了不加 | `ZombieMode/ZombieModeRuntimeModule_RewardCatalogAndSelection.cs:329`、`ZombieModeRewardItemGrants.cs:534` |
| CR-2026-10-18-002 | P2 / COMPAT | 商人「下次购买保底 6 品」在该口径没有 6 品弹药时被回退成最低品质弹药并清掉保底 | `ZombieModeRewardItemGrants.cs:653-681`、`ZombieModeRewardNpcServices.cs:183-195` |
| CR-2026-10-18-003 | P2 / COMPAT（PLAUSIBLE） | 弹药补给 / 弹雨：手上口径发不出弹药时不再退回开局口径，直接发随机弹（是否存在无弹药口径的枪未核实） | `ZombieModeRewardItemGrants.cs:89-99,560-569`、`ZombieModeRewardTriggerEffects.cs:307-318` |
| CR-2026-10-18-004 | P2 / COMPAT | 钻石戒指终身限 1 枚，离婚不重置，求婚 / 丢失后只能赌许愿池，离婚后基本无法再婚 | `Integration/Affinity/NPCs/GoblinAffinityConfig.cs:805`、`NPCShopStockLedger.cs:96` |
| CR-2026-10-18-005 | P2 / COMPAT | 好感页对所有 NPC 读 `DiscountsByLevel` 并写「商店折扣」，羽织的治疗折扣被写成商店折扣 | `Integration/Affinity/UI/AffinityTabData.cs:101,195-198` |
| CR-2026-10-18-006 | P2 / COMPAT | 「全部孵化」每枚蛋各走一次 `RequestAssetFlush(bypassGates)`，一次点击同步整档写盘 N 次 | `PetNest/PetNestHatchService.cs:123-138,156-180` |
| CR-2026-10-18-007 | P2 / COMPAT | 刚归来未揭晓的崽再派出后，巢页按 petId 取到旧的已结算记录，显示「远征已归来 / 查看结果」 | `PetNest/PetNestUINestPage.cs:265-284,372-380` |
| CR-2026-10-18-008 | P3 / COMPAT | 弹药区间回退一律取最低品质；请求区间高于可用品质时应取最接近的那档 | `ZombieModeRewardItemGrants.cs:669-681` |
| CR-2026-10-18-009 | P3 / SAFE | 「按手上的枪配口径」实际是主武器槽优先，没读当前手持 | `ZombieModeRewardNpcServices.cs:210-228` |
| CR-2026-10-18-010 | P3 / SAFE | 弹药夹具替身降级语义与官方 `Search` 不一致，缺保底 (6,6) 与区间高于可用品质用例 | `tests/fixtures/ZombieModeAmmoSelection/Stubs.cs:84-93` |
| CR-2026-10-18-011 | P3 / SAFE | 衰减提示直接赋值，未聊天期间第二次衰减覆盖第一次，提示天数 / 扣分偏少 | `Integration/Affinity/AffinityManagerPersistenceAndDecay.cs:118` |
| CR-2026-10-18-012 | P3 / OPERATIONAL | 动态 `StockShop` 的 `Awake` 已订阅 `SavesSystem.OnCollectSaveData`，商店开着时会写官方存档键 `StockShop_BossRushNpc_<npcId>`（Mod 不读） | `Integration/Affinity/Systems/NPCShopSystem.cs:85-87,776-777` |
| CR-2026-10-18-013 | P3 / COMPAT | 永久 NPC 折扣上限 0.5 超过低买高卖临界 1/3（现有数据最高 0.20） | `Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcData.cs:109,172` |
| CR-2026-10-18-014 | P3 / SAFE | 对话系统吞掉非取消异常后，剧情仍被记成看过并发奖 | `PermanentDuckNpcStoryPlayer.cs:148-150`、`Integration/Dialogue/DialogueManager.cs:424-427` |
| CR-2026-10-18-015 | P3 / SAFE | 远征队满时巢页仍挂「派去远征」，点进去才被拒 | `PetNest/PetNestUINestPage.cs:326-334` |
| CR-2026-10-18-016 | P3 / SAFE | 「治一道疤」遗魂不够时不挂、按钮不写价钱，不符合付费服务口径 | `PetNest/PetNestUINestPage.cs:308-324` |
| CR-2026-10-18-017 | P3 / COMPAT | 摸摸脉冲结束时把体型还原成开始时的值，期间升级的新体型被盖回；曲线用 `Mathf.Sin` | `PetNest/PetNestUIMotionParts.cs:138-172`、`PetNestCompanionCare.cs:265` |
| CR-2026-10-18-018 | P3 / COMPAT | 远征到期提醒去重集合跨存档槽不清，换槽后同 id 的远征不提醒 | `PetNest/PetNestRuntimeModule.cs:324,340,354-364` |
| CR-2026-10-18-019 | P3 / COMPAT | 「全部孵化」孵出过一枚后吞掉后续失败原因；写盘失败但已提交的那枚不进揭晓 | `PetNest/PetNestUIPages.cs:546`、`PetNestHatchService.cs:138,175-177` |
| CR-2026-10-18-020 | P3 / SAFE | 博物馆驯养成就行复用 `Shiny`，给白字标题挂每帧流光 | `PetNest/PetNestUIMuseumPage.cs:222` |
| CR-2026-10-18-021 | P3 / SAFE | 守卫缺口：三份新 PetNestUI 文件不在分层守卫清单；丧尸反制守卫只断言子串 `IsPlayerOwnHit(`，加 `|| IsPlayerSideAttack` 仍能过 | `tests/PetNestUILayerGuard.py:130-134`、`tests/ZombieModeCompanionCounterplayGuard.py:39-44` |
| CR-2026-10-18-022 | P3 / SAFE | 页签指示条用 `AccentFill`（应为 `Accent`）；`RollNewPet` 的 summary 错挂到 `TryHatchAll` 头上 | `PetNest/PetNestUIMotion.cs:84`、`PetNestHatchService.cs:148-156` |
| CR-2026-10-18-023 | P2 / SAFE | 修复阶段全量回归发现：`1170e834` 后 HEAD 上两份执行回归就是红的（当轮只跑了按名过滤的回归）。`ManualSeptemberReview` 抽取的揭晓 / 归巢方法引用新成员却没有替身，编译失败；`IntegrationThirdReviewFixes` 仍断言「崽的远程命中吃刚硬减伤」，与有意改成「反制只认玩家本人」的设计相反 | `tests/fixtures/ManualSeptemberReview/Stubs.cs`、`HomecomingStubs.cs`；`tests/fixtures/IntegrationThirdReviewFixes/ZombieBossCases.cs:235` |

修复闭环（详见 `FIX_TRACKER.md` 同日节）：001 `IsZombieModeAttributeBonusAtCap` 比绝对值；002 / 008 `allowQualityFallback` + 取离区间最近的品质；003 `TryGiveZombieModeSupplyAmmo` 退回开局口径；009 先读 `GetGun()`；010 替身按官方 `DownGradeSearch`、补用例；004（拍板）戒指 `RestockOnlyWhenSingle` + 3 天，已婚不补、单身补；005 羽织标「治疗折扣」；011 衰减提示累加；012（拍板）开店摘掉官方 `Save` / `Load` 回调；013 折扣上限 0.30；014 `DialogueManager.SequenceFailureSerial`；006 / 019 整批单次落盘、部分孵化写原因；007 按 `lockedByExpeditionId` 找本趟；015 队满不挂；016 治疤有疤就挂并写价钱；017 `PetNestPulse.Rebase` + 共享缓动；018 换槽清空、键带出发时间；020 `ShinyFrameOnly`；021 两个守卫补强；022 `Accent` 与 summary 归位；023 补替身、断言随设计更新。为满足大文件预算，`NPCShopSystem` 改 partial，官方商店钩子三方法原样移到 `NPCShopSystemOfficialShopHooks.cs`（已登记编译清单）。

- Refuted：「好感写屏障期间剧情奖励能反复领、钻戒限量守不住」。屏障只在读档失败时保持，反序列化先进候选表、失败不写入，内存好感表为空且加分同样被拦，等级停在 0，到不了 3 级以上剧情与 7 级戒指。
- UNVERIFIED / Needs runtime smoke：没有 `GameClock` 的场景里 `GameClock.Day` 为 0，可能被当成「日子倒退」补满每日商品；好感页签克隆自笔记按钮，笔记未解锁时是否随模板隐藏、是否带「笔记」悬浮字；好感页根节点盖住 `ViewArea` 是否挡页签栏点击；批量孵化揭晓汇总 9–10 行时是否压住关闭按钮；博物馆首次打开全谱系头像同步加载耗时；白手起家小怪池按实例 ID 正负排除运行时 preset 的假设，以及 Mode E/F 阵营小怪表是否因排除 `isBoss` 变空；平安档现金期望实际上调约 16%（文字口径写的是不变）。

## 2026-10-25 全模块重点链路审查（COMPAT；L1/L2 修复，L3 待验）

本轮从干净工作区开始，四路并行检查宿主与共享持久层、各玩法模式、Integration 内容，以及世界/UI/音频链路，并交叉复核加载时宿主早返后的实际可达性。范围包括进入/退出、死亡、玩家销毁与替换、异步晚到、切图与切槽、重复回调、无效数值、交易和资源清理；这是按风险选择的生产链路审核，不代表全部源码逐行或全部状态组合已穷举。

以下问题均已修复，兼容分类为 COMPAT，证据为生产接线 L1 与隔离执行 L2。有效配置、已发布 key、TypeID 和存档 schema 保持兼容；没有游戏内 L3 证据。

- **CR-2026-10-25-001，P1：共享存档漏收切槽通知后可跨槽写入。** `Common/Lifecycle/BossRushSlotJsonStore.cs` 的 Store / FlushPending 原来只依赖读取入口检查槽位。官方 `SavesSystem.SetFile` 先切槽再调用普通多播事件，前置订阅者异常会截断后续通知；旧 pending 随协调器 flush 覆盖新槽。现两条写入口复核槽位，漂移时拒绝请求、清旧 pending 并通知 owner；首次直接 Store 也先加载 schema 并绑定槽位。`SaveFailureRecovery` 以真实 store 和内存宿主先复现红项，再验证通知中断、首次直接写入、高版本屏障和新槽恢复。
- **CR-2026-10-25-002，P1：危险试用品委托迟到完成可写入新槽。** `Integration/FieldAdventures/Prototypes/DangerousPrototypeCommission.cs` 的异步对话原未绑定原玩家、关卡与存档槽。现提交时复核请求所有权，并在加载开始、切图、切槽、玩家失效和销毁时取消；旧回调不能重复收尾新对话。`PrototypeCommissionLifecycle` 完整执行生产模块，67 条断言通过；忽略取消的迟到回调、加载时不调用模块 Tick、NPC 复位与退订均覆盖，三项隔离反向探针按预期转红。
- **CR-2026-10-25-003，P1：Mode D 的旧波次任务不绑定原玩家。** `ModeD/ModeDRuntimeModule.cs` 的 CaptureValidity 原只检查模式、波次及场景。死亡广播被截断、主角销毁或同图替换时仍可接受旧生成结果与自动开波。现捕获原玩家并检查身份和 Health；`AuditModeLifecycle` 在旧生产代码的死亡用例转红，修复后覆盖死亡、销毁、替换和重生后的旧请求失效。
- **CR-2026-10-25-004，P2：加载开始至 sceneLoaded 之间旧生成任务仍有效。** `ModeD/ModeDRuntimeModule.cs` 与 `WavesArena/WavesArenaRuntimeModule.cs` 的 CaptureValidity 补充 SceneLoader 加载门。根 Update 早返不会终止已运行的协程和异步生成，单靠场景代数更新过晚。`AuditModeLifecycle` 覆盖仅改变 loading 标志、场景和玩家仍相同的两模式窗口，旧 Mode D 实跑失败。
- **CR-2026-10-25-005，P2：Mode D 退出后可误结算第 0 波。** `ModeD/ModeDRuntimeModule_WaveResolution.cs` 的 TryResolveModeDWaveComplete 原可把退出后的空列表与零 pending 判为完成，迟到死亡回调可能改提示和路牌。现要求 modeDActive 且波次大于 0；真实入口的关停后再次结算用例先红后绿，现有连续波次回归仍通过。
- **CR-2026-10-25-006，P2：霜之哀伤慢创建被正常收招取消。** `Integration/Frostmourne/FrostmourneAction.cs` 原在 1.5 秒动作结束时无条件取消生成代数，冷加载超过动作时长便销毁合法召唤物。现区分正常完成和主动中断，管理器在离手、停用、死亡、加载与销毁时仍拒绝旧请求。`ManualEquipmentRecovery` 合计 72 条断言通过，恢复旧正常收势取消行为的隔离探针按预期失败。
- **CR-2026-10-25-007，P2：成就面板可跨加载或玩家失效残留。** `Achievement/AchievementRuntimeModule.cs` 与 `Achievement/AchievementView.cs` 统一检查关卡、主角与加载状态；View 自身 Update 负责关闭已开面板，独立于根宿主 gameplay gate。`AchievementRuntime` 执行真实宿主早退/模块分发及 View.Update，先证明加载时模块未被驱动，再证明面板自行关闭。实际 Unity 输入租约归还仍需 L3。
- **CR-2026-10-25-008，P2：无效 Boss 倍率污染生命与 AI 数值。** `Utilities/BossStatScaling.cs` 原直接使用零、负数或非有限倍率，可生成零生命并除零计算 AI 时序。现优先回退有效全局倍率，否则使用中性值 1；无效生命比例也使用 1。`BossHealthScaling` 在旧版零生命用例转红，修复后覆盖五类无效值，保留正常倍率叠加、护卫减半和生命比例语义。
- **CR-2026-10-25-009，P2：NaN 配置可拖住波次倒计时。** `Config/Config.cs` 的两个休息时间 getter 原仅用大小比较钳制，NaN 可穿透。现 NaN 沿用本地默认值，有限值与正负无穷沿用既有范围钳制。`BossHealthScaling` 链接真实 getter，旧版 NaN 断言转红，修复后默认值和上下限均通过。
- **CR-2026-10-25-010，P2：JSON 浮点转 Int64 在上边界溢出。** `Common/Data/BossRushJsonValue.cs` 原将 double 与 long.MaxValue 比较，但后者转为 double 已舍入到 2^63，导致该越界值被转成负数。现排除上界并拒绝非有限整数转换，保留真正的 long.MaxValue 整数 token、long.MinValue 浮点边界和既有四舍五入。`AuditCoreParsing` 在旧版解析 `9223372036854775808` 时先红，修复后边界回归通过。

首轮全量守卫为 751 PASS / 1 FAIL，唯一红项是 `architecture/modules.json` 漏登记既有 PromoRecording 两份源码，已补归属（SAFE）。首轮全量执行回归为 142 PASS / 2 环境失败；两组失败分别缺少显式 Managed / Harmony 环境变量，需补齐环境后重跑，不能计为通过。最终构建、门禁与重跑结果在同日 `FIX_TRACKER.md` 记录。

其他已审查链路未形成新增 confirmed finding：Mode E 阵营退出与共享租约、Mode F 补怪和撤离、Mode G/H 生成与场景准备、丧尸波次与安全区及结算、征程与随机事件取消、里程碑奖励、装备启停、NPC 商店/好感/婚姻交易、天空岛返航/剧情/巡守、遗种巢晚到生成、共享确认框、地图选择及 BGM owner。未测实际帧耗时，不据静态门控宣称无性能问题；历史待实机条目不因本轮离线通过而关闭。

人工验收记录建议文件名 `BossRush_Audit_20261025_smoke.txt`，以下是手工步骤 ID，并非新增 F3 自动用例：

- `AUDIT-01`：Mode D 待刷怪或自动下一波期间死亡；观察死亡画面和波次提示，死亡后继续生成或提示新波即不合格。
- `AUDIT-02`：标准竞技场批量生成、Mode D 自动下一波期间返基地；观察加载画面及入基地后的场景，不得有迟到敌人、下一波提示或“第 0 波完成”。
- `AUDIT-03`：冷启动后持霜之哀伤右键召唤；观察玩家周围，慢加载仍应完成召唤。另在生成中切武器和切图，原请求不得留下迟到亡灵。
- `AUDIT-04`：基地与加载、死亡期间分别按 L；观察屏幕中央成就面板、鼠标和移动控制，加载/死亡不得被面板遮挡，关闭后控制必须恢复。
- `AUDIT-05`：接叮当危险试用品委托后中断对话并返基地；观察叮当交互选项与朝向，取消后应能重新交互，正常完成只记录当前槽一次。
- `AUDIT-06`：使用独立测试槽正常切换两槽，核对图鉴、征程与日报各自进度；新槽出现另一槽进度或未知格式被覆盖即不合格。前置订阅者异常只在离线夹具注入，不要求修改真实玩家存档。

本轮未启动游戏、未访问玩家存档；以上实机结果尚未采集。

## 2026-10-24 龙息丧尸伤害修复（COMPAT / WIRE+；Fixed at L1/L2，L3 待验）

CR-2026-10-24-001，P2：龙息资源及运行时配置缺少 `DamageFactorToZombie`，官方枪械读取缺项为 0，弹道送入 `Health.Hurt` 后对 isZombie 目标把直接伤害清零。现装 resources.assets 五种 Cname_Zombie 的该标记均为 1，当前 DLL 的创建状态机也明确复制 preset.isZombie 至 Health，故不是只由测试替身构造的靶子。玩家未提供“无法使用”的具体表现，不能据此认定所有无法开火/装弹反馈都同因。

`Integration/DragonDescendant/DragonBreathWeaponConfig.cs` 为缺项补中性值 1，并刷新官方 StatCollection 的懒哈希缓存；`Integration/BossRushIntegrationRuntimeModule_Initialization.cs` 登记龙息专属恢复判据，使旧枪经初始化和手持入口补配，保留已有系数、重铸、磨损与运行时修饰。42 项回归直接执行生产恢复入口及完整官方枪械→弹道→DamageReceiver→Health 方法，旧行为直伤为 0、修复后恢复伤害，5 项负向探针均在预期断言转红。正式 Windows 隔离编译通过；无 L3。证据及宿主替身边界见 `Build/champion-dragonbreath-20261024/` 与夹具 README；待实机验收 BR 装弹、开火、旧枪重入场及普通/大体型丧尸伤害。

## 2026-10-23 野外趣事六项修复与交叉复审（COMPAT；002～007 Fixed at L1/L2，L3 待验）

本轮覆盖三个玩法的 17 份生产源码及直接调用链、宿主/资源登记与相关夹具；实际修改 6 份既有生产文件，无新增 TypeID、存档字段或生产源码文件。三个子代理均按用户要求使用 GPT-6.1 Sol / xhigh，分别修复后交叉审核其他模块，主审复核共享门、材质租约、官方 API、构建与测试边界。最终未发现新的 confirmed P0/P1/P2；不将未实机的观感或性能推测记为已确认问题。

- **CR-2026-10-23-002，P2 / COMPAT / Fixed at L1/L2。** 原 `OnHurt` 仅累加 raw damageValue，30 × 2 暴击实扣 60 却无法达到 45 点回血打断。`Integration/FieldAdventures/Mimic/GreedyMimicEncounter.cs:159` 现使用官方已判定的 crit 倍率累计正伤害，保留主玩家过滤，零/负倍率和回血不计入。FieldAdventureMimicRuntime 完整执行生产 Encounter、Rules、官方 HealthSimpleBase 与 DamageReceiver，覆盖普通/暴击边界及累计、拒收、非主玩家和负伤害；恢复旧累计方式会在真实扣血归因断言转红。L3 验证：实际普通/暴击达到 45 时药瓶蓄力应中断。

- **CR-2026-10-23-003，P2 / COMPAT / Fixed at L1/L2。** 原包裹按角色根 forward 摆放，官方按模型朝向检测，转身约 81° 后失去交互。`Integration/FieldAdventures/Delivery/OddParcelRuntimeModule.cs:350` 现沿 CurrentAimDirection 放在前方一米，抱起当刻同步；`:360` 的携带交互球退回玩家上方，放下/喷发成功落地时恢复中心，失败保持携带态。复审发现仅改朝向还不足以覆盖移动先于包裹更新，已补该帧序修复与回归；完整官方 CA_Interact 覆盖移动 0.5 米、任意转向与先搜索后更新。L3 验证：奔跑转身期间 F 交互持续可用，落地后须靠近包裹。

- **CR-2026-10-23-004，P2 / COMPAT / Fixed at L1/L2。** 原 32 米舌长与 45 米攻击门不一致，40 米仍受击但舌尖差约 8 米。`Integration/FieldAdventures/Mimic/GreedyMimicVisual.cs:216` 现伸至实际锁定落点，独立十二段各有迷雾采样与清理；弹幕保留八段/32 米。真实 Unity Transform 检查 31.99/32.01/40/45 米的连续端点、每段长度及采样登记，恢复旧截断会在真实端点断言转红。官方迷雾后端仍为替身，L3 验证最大射程实体、预警、命中及远端迷雾是否一致。

- **CR-2026-10-23-005，P2 / COMPAT / Fixed at L1/L2。** 原只更新本地化表，持续同一目标时压力/完整度文字不刷新。`Integration/FieldAdventures/Delivery/OddParcelInteractable.cs:62` 现仅在值/语言变化时刷新官方 HUD 已绑定行，不清目标、不重新选中；喷发当刻刷新。夹具执行完整官方 InteractHUD / InteractSelectionHUD，覆盖同目标变化、组选中与事件保留、语言切换；恢复只改本地化时按预期失败。L3 验证官方交互文字随搬运和喷发变化，组内选择不跳回。

- **CR-2026-10-23-006，P2 / COMPAT / Fixed at L1/L2。** 原无条件用瞄点减枪口，近瞄点会使附加攻击和巨炮后坐反向。`Integration/FieldAdventures/Prototypes/DangerousPrototypeRuntimeModule.cs:316` 与官方基础方向一致：水平距离超过角色到枪口距离加 0.1 米且 Moveability > 0.5 时才取瞄点，否则保留枪口前向；OnShot 和后坐共用结果。`:296` 遇墙沿胸口检查段退回，避免切向/反向射击时沿射向退到墙后。310 场景/2316 断言比对抽取的真实生产与官方方向分支，并执行 OnShot、TraceBlast、TickRecoil；六项隔离旧行为均转红。墙面为解析平面替身，L3 仍需脚边/高差/薄墙/斜墙与实际接触验证；私有 OverrideShootPoint 和第三方改弹道不在官方基础方向合同内。

- **CR-2026-10-23-007，P2 / COMPAT / Fixed at L1/L2。** 原 Unity 音源固定 0.7，不受官方 FMOD 设置影响。`Integration/FieldAdventures/Delivery/OddParcelVisual.cs:256` 现桥接 Master 与 Master/SFX 的 Volume、Mute；播放前及 runtime 暂停早返之前同步，AI 声源独立。运行时回归覆盖设置与暂停，真实 Unity AudioSource 检查实际音量属性；固定音量、漏 Mute、暂停后更新均被负探针抓到。L3 验证播放期间改主/音效音量或静音，叫声立即服从设置、敌人听觉不随玩家静音关闭。

验证：中央 `python tools/run_runtime_regressions.py --filter FieldAdventure` **6 PASS / 0 FAIL**；规则/库存 1376、场景门 43、宝箱 199、快递 2993、试用品 2316 条断言通过，真实 Unity 六组 Deferred 视觉无引擎错误和粉色像素。新运行时负探针 15 项、舌头结构守卫负探针 4 项、原生舌头负探针 1 项全部在预期断言转红，隔离副本按字节还原，生产输入 SHA 未变。新夹具已登记中央入口，各 README 写明真实生产与替身边界，不能把整体生命周期都声称为 L2。

全量 751 项守卫初跑 749 PASS / 2 FAIL：台账超限已把三节九月已闭环记录原字节追加至月档、正文留索引，LedgerSizeGuard 复测通过；唯一保留的是既有 ZombieModeRuntimeModule.cs 1239 > 1200，与本次无关。最终 FieldAdventureIntegrationGuard 与 533 项 changed-only 守卫全部通过。Windows 正式隔离构建通过、无 Dev 定义，只有两条既有 ModeH CS0649 警告；DLL SHA-256 `A38565E7B6B3E1848EAE4812CAFAB478D1C89714E568D010C32B3A3D7E02ABF8`。GAME_PATH 指向 Managed 实体拷贝，未部署、启动游戏、访问存档或提交。

证据汇总与人工验收见 `Build/field-adventures-fixes-20261023/`：`final-evidence.json`、`runtime-final.log`、`windows-build-final.log`、`guards-full.log`、`guard-probes/results.json` 与 `验收与复审.md`。原生最终报告 `Build/FieldAdventureVisuals/run-arsh4p5k/baseline.json`，旧舌长反向报告 `run-9l2xui66/negative-short-tongue.json`；快递七项负探针 `Build/runtime-regressions/FieldAdventureDeliveryRuntime/source-9sjlupx2/result.json`，试用品六项 `Build/runtime-regressions/FieldAdventurePrototypeRuntime-negative/copy-t_2yc3ek/report.json`，宝箱负探针随中央夹具默认执行。

剩余证据边界（非 confirmed finding）：反复切回借用枪会重建视觉对象，尚无帧耗采样，不能认定卡顿；宝箱直接 Health.Hurt 的载具保护路径未证实在普通出击可达；真实 PhysX、地形、迷雾遮挡、音量听感与操作手感仍待 L3。公开发布前按人工步骤检查，不能以编译/离线预览宣称游戏内已验证。

## 2026-10-23 蚀日花冠粒子持续报错（COMPAT）

CR-2026-10-23-001，P1 / COMPAT / Fixed at L1/L2，Needs runtime smoke：玩家日志中花冠生成后出现 239 次 `Particle Velocity curves must all be in the same mode`。`Integration/EclipseBloom/EclipseBloomBody.cs` 的 `BuildParticles` 只把线性 y 轴设为 TwoConstants，x/z 留为 Constant；现显式设置 x/z 零区间，保留 y 随机漂移与原轨道速度。真实 Unity 2022.3.62f3 播放模式的 94 次原生模拟零错误，三阶段/四瓣破碎/死亡清理均通过；隔离副本去掉 x/z 赋值后相同测试真实重现 112 次原报错，源码与资源 SHA 不变。此前静态预览和宿主替身未覆盖该约束，已新增 `EclipseBloomParticles` 中央执行入口。Windows 正式编译通过；修复后的游戏内复测待 owner。详见 [本轮报告](docs/reports/testing/蚀日花冠粒子报错与独立配乐-2026-10-23.md)。

## 2026-10-22 蚀日花冠地图接入与正式资源审核（COMPAT / SCHEMA+ / WIRE+）

CR-2026-10-22-003～009 已在 L1/L2 修复，L3 待验收。详见 [专题报告](docs/reports/testing/蚀日花冠官方地图与资源审核-2026-10-22.md)。

- 003，P1：盾片早期缺独立完整三维资源；已接 Blender MCP 作者模型、同源 512 图标、地面/装备代理及缺资源拒绝。
- 004，P2：日核旧网格接缝/极点退化；作者网格及最终包九个部件逐一验证闭合、绕序、各连通体积和包络。
- 005，P2：平面预警在起伏地面可能埋入地表仍判伤；改为分帧贴地与真实绘制面判伤。
- 006，P2：玩家同帧死亡使 owner 失效时可能吞已击杀 Boss 的专属掉落；以已提交实例实际死亡及 loaded 目标场景为准，发奖仍幂等。
- 007，P2：迷雾 forceRenderingOff / Renderer 关闭仍通过预警覆盖门；补真实可绘制状态，执行隐藏/恢复回归。
- 008，P2：死亡放弃拒写时销毁 flush 可能提交旧 accepted pending；共享保存采集受待放弃与交付事务门约束。
- 009，P2：SpawnCore 再归一化抹掉花冠已缩放的伤害；仅花冠保留工厂倍率，其他 Boss 不变。

全量 750 守卫为 749 PASS / 1 无关既有大文件预算 FAIL；Windows 正式隔离构建、相关中央回归与 108 项反向验证通过。已实读最终资源和离线 URP 预览；未部署、启动游戏或访问存档。

## 2026-10-21 自定义实体绕过迷雾隐藏（COMPAT / WIRE+）

CR-2026-10-21-011，P2 / COMPAT / WIRE+ / Fixed at L1/L2，Needs runtime smoke：自定义装备 / 近战模型缺官方 CharacterSubVisuals，独立 NPC / 沙暴外形缺 FOW 接线，女巫技能恢复还会强制 Show 清除官方 Hidden。现在分别补齐原版组件、共享官方 hider 渲染绑定并移除跨职责 Show；友好 NPC 不改阵营，AI / 交互继续运行。真实资源与 DLL 链已核对，正式隔离编译、260 项 changed-only 守卫、38 条实链执行断言和相关回归通过；19 个隔离守卫变异及其中 15 个执行变异按预期失败、还原后通过。L3 待实机，验证与步骤见 FIX_TRACKER 同名条目。

## 2026-10-21 自定义友好 NPC 常驻头顶姓名（COMPAT）

CR-2026-10-21-003，P2 / COMPAT / Fixed at L1/L2，Needs runtime smoke：旧 `NPCNameTagHelper` 禁用原版名牌组件后手工投影、每帧强制打开姓名，俯视、第一和第三人称均常驻。原版基地友好 NPC 没有这类头顶名牌，姓名在对话 / 商店 / 交互界面中展示。现撤掉独立 UI，保留登记兼容与显式语言更新；不创建 actor / Health，不覆盖原版姓名键，普通刷新不重写延迟 actor 的当前语言。正式编译通过，L3 待实机；验证见 FIX_TRACKER 同名条目。

## 2026-10-13 推送后跨平台门禁修复（Fixed，COMPAT / SAFE，L2）

- CR-2026-10-13-012，P2 / COMPAT：天空岛导航、道路与摆放审计将 Windows CRLF 原字节 SHA 带入公开仓库，Linux LF 签出误报布局/证据过期；生产 `apply_navigation` 同样误拒绝。复用 `sky_island_road_layout` 的纯函数，新签名只统一 CRLF→LF，读取兼容既有原字节、LF 和 CRLF。真实坐标、字段、空白、BOM 与字符串变化仍拒绝；不重写现有地图或审计 JSON。三项旧码在真实 Ubuntu LF 环境均复现，修后两种换行及生产拒绝路径完成反向验证。
- CR-2026-10-13-013，P2 / SAFE：植物几何测试在公开源码 CI 强制读取私有 OBJ/MTL，干净签出必失败。源码模式改用公开摆放包络驱动真实细化算法，明确报告 `PARTIAL`；完整模式保留真实模型、原半径与拓扑检查，缺原件仍失败。公开 12 类 / 36 包络、本地 12 个真实模型及 4 类破坏/恢复检查通过，证据 `Build/ci-flora-20261013/probe-687b5c9a/evidence.json`。

首推提交 `15439905` 的远端 Guards 失败由以上两类原因导致，共 4 项；Wiki 构建与部署通过。修后公开 LF 副本全量 736 PASS / 9 PARTIAL / 0 FAIL，日志 `Build/commit-20261013/source-only-final-outside-build.log`；指纹证据 `Build/ci-fingerprint-20261013/`。本次只改离线工具、测试与文档，1196 个已编译生产源哈希一致；不据门禁修复宣称实机或性能验证完成。

## 2026-10-12 玩家反馈与 Player(1).log 全面修复（COMPAT / SCHEMA+，L1/L2）

| ID | 等级 / 状态 / 分类 | 修复与验证边界 |
| --- | --- | --- |
| CR-2026-10-12-001 | P1 / Fixed / COMPAT | 天空岛合同把 `SpawnTomb` 当硬门槛，死亡不掉落类 Mod 让进岛必被拒（日志两次）。现只要求 `SaveCharacter`，`SpawnTomb=false` 记警告放行；夹具改为「墓碑关闭放行 / 保存关闭仍拒」，守卫禁止回退。 |
| CR-2026-10-12-002 | P1 / Fixed / COMPAT | 官方狗子背包跨局保留，里面任何东西（含船票）都让白手起家静默回落普通模式，正式版无日志；出战遗种崽的独立背包又完全不查。裸装遍历带出拦截项并双语提示，船票放行，加载中不算空，补查崽背包。 |
| CR-2026-10-12-003 | P2 / Fixed / COMPAT | `TryStartModeD` 恒返回 true，开局武器没发出时留下半激活状态；旧回归把这当预期。现以本次启动结论返回，失败回滚并提示；夹具三条断言反转并补重试。路牌晚于启动时重新布置 Mode D。 |
| CR-2026-10-12-004 | P1 / Fixed / COMPAT | 第三方 `OnAfterLevelInitialized` 订阅者抛异常时官方 `afterInit` 永远为假，鸭王杯卡满 30 秒后中止退票。改认官方最终落点后写入的 `"Done!"`，顺序由真实 DLL IL 断言钉住（反向改值转红）。 |
| CR-2026-10-12-005 | P2 / Fixed / COMPAT | 鸭王杯中止原因只写 DevLog；退票提示不看结果；退票失败即丢凭据；地图界面打不开时走直接传送丢 H 意图且不扣票；付票到目标场景之间无退款依据；意外场景静默清状态。退票迁 `ModeHTicketRefund`（NotPaid / Refunded / Owed，欠账入口补发），`OnCostPaid` 即登记，其余分支如实提示。 |
| CR-2026-10-12-006 | P2 / Fixed / COMPAT | 航向仪入箱 / 入包后广播抛错被代码销毁；死亡提示无条件说「在箱子里」；任一模式激活时守卫被静默清掉。改用共享 `TryAddExtraItem` 与归属核对，提示按真实结果，冲突时明说一次。 |
| CR-2026-10-12-007 | P1 / Fixed / COMPAT | 一击打到 1 血时孩儿护我与二阶段同时启动，二阶段收尾撤无敌、开组件。现互斥；二阶段被打断时补完收尾；召唤请求作废或龙裔消失时联动死亡收尾；宿命回响龙裔刷在龙皇旁。 |
| CR-2026-10-12-008 | P2 / Fixed / COMPAT | 龙裔死后迟到的受伤回调仍起冰减速协程（日志 10 次 inactive 报错）。补存活 / 激活守门。 |
| CR-2026-10-12-009 | P2 / Fixed / COMPAT | 擂台阵营模式下死目标仍算「有目标」，攻击循环空转、心跳照刷，看门狗不触发。清掉死目标逼官方 AI 重新索敌，`Resume` 不写回死目标。 |
| CR-2026-10-12-010 | P1 / Fixed / COMPAT | 开局洗牌只改 `EnemyPresets`，出场读的过滤缓存不失效，顺序从未打乱，龙裔 / 龙皇 / 幽灵女巫固定最后一波。洗牌后失效缓存。 |
| CR-2026-10-12-011 | P2 / Fixed / COMPAT | 无间炼狱关闭奖励箱后龙皇 / 龙裔专属装备整份丢失；单波现金三等分丢余数、超过单堆上限被截断、发放前先清账。专属抽签抽成纯函数落地掉落；现金按堆叠上限分堆、余额记账户、记不进滚入下一波。 |
| CR-2026-10-12-012 | P2 / Fixed / COMPAT | 遗种巢风浪档卡面「不会真死」，实际 6% 删档。owner 定风浪档改不死、亡命档保留真死；在途旧记录经 `EffectiveDeathRate` 封顶，不改存档。 |

均为 L1/L2：真实 DLL 合同、守卫与执行回归、Windows 正式编译；未启动游戏、未读写存档。验收清单与玩法新增（回火液 500108、毒蛇匕首厚血项、宠物行动方式 / 喂食 / 经验共享 / 伤害曲线）见 FIX_TRACKER 同日条目与本地 `docs/reports/testing/玩家反馈全面修复_2026-10-12.md`。

## 2026-10-29 最新代码审核与遗种崽反馈（COMPAT；L1/L2 修复，L3 待验）

本轮从干净工作区、HEAD `f9ef9fd4` 开始，审查 `41360aa4..HEAD` 的最新变更及直接影响面，并沿玩家反馈回查遗种巢、共享持久层和旧物理保存入口。三位子代理均为 gpt-6.1-sol / xhigh。覆盖宿主生命周期、存档与本地化、Mode D–H / 标准竞技场 / 丧尸 / 征程 / 天空岛 / 随机事件的相关状态路径、Integration 野外趣事与装备、F3 录制；未改动的大模块做重点链路抽查与全量已有回归，不声称全部源码逐行或状态组合穷举。

以下七项均已修复，兼容分类 COMPAT，证据为 L1 生产调用链与 L2 执行回归；未发现新增 P0，未取得游戏内 L3：

- **CR-2026-10-29-001，P1：已有崽的默认名泄漏 Cname key。** `PetNest/PetNestService.cs:428` 原来在血脉被当前 Boss 筛选器排除、目录尚未建成时直接返回 `lineageKey`；`PetNest/PetNestLineageCatalog.cs:33` 又缓存构建当时的本地化结果，官方缺词条的 `*Cname_*` 也被当作有效名字。现按取用时的语言解析，即使目录缺项仍查询名字；没有词条时显示双语“未知血脉”，保留稳定血脉 ID 与玩家自定义昵称。`PetNestLineageNames` 14 条断言覆盖语言晚就绪、切语言、筛选缺项、目录未建与昵称；两项隔离反向探针均在预期断言失败。玩家入口与报告吻合，但实际玩家包和日志尚未取得。
- **CR-2026-10-29-002，P1：部分 Mod 保存入口失败后可把全局保存状态永久留在忙碌。** `ModeG/ModeGPersistenceFlushCoordinator.cs`、`ModeG/ModeGProfilePersistence.cs`、`ModeG/ModeGNemesisPersistence.cs` 的三个物理入口，以及 `Integration/Affinity/AffinityManager.cs:151` 的关停保存，原来直接调用官方 `SaveFile`。官方 `SavesSystem` 先置 `saving=true` 再备份/写文件，异常时没有 finally；后续遗种崽背包、共享存档等都被 `IsSaving` 拦截，可能贯穿基地与出击。现四处复用既有 `BossRushSaveFileThrottle.RunSaveFile`，只复位本调用留下的闩，保留原异常、已有缓存及各模块原有故障语义，不重入或释放他方保存。`ModeGPersistenceRecovery` 14 个独立进程场景 / 86 条断言、`NpcAuditFixes` 关停失败回归先红后绿；三个 Mode G 旧调用反向探针和相关守卫反向验证均通过。该缺陷需要先发生物理保存异常，不能仅凭玩家提示认定本次报告就是此因。
- **CR-2026-10-29-003，P2：崽包把隐藏的官方宠物容器也当作必须就绪的转移来源。** `PetNest/PetNestSaveCoordinator.cs:79`、`:116` 原无条件检查 `PetProxy.PetInventory.Loading`，与官方 `LootView.OnOpen` 只在 `LevelConfig.SavePet=true` 展示该容器不一致。现前置与采集共同采用官方可见条件；显示中的官方宠物包仍须加载完成并同批采集。`PetNestCare` 51 条断言及恢复旧门控的隔离反向探针通过。此为条件性缺陷，正常关卡隐藏容器默认不加载，不把它说成玩家“基地和出击都持续报错”的充分根因。`PetNestBackpack.cs:373` 另按原因变化记录一次 Warning，区分保存中、槽位、主角、角色物品、官方宠物包；用户提示仍经原本地化前缀解析。
- **CR-2026-10-29-004，P2：宝箱投喂未遵守“选最便宜”承诺。** `Integration/FieldAdventures/Mimic/GreedyMimicInventory.cs:49` 原先按品质优先，低品质高价和高品质低价同类食物同时存在时会吃掉更贵者。现价格优先，同价才用品质排序。真实生产 Rules 夹具修前失败、修后 1417 条断言通过，12 项隔离负探针包含恢复旧品质排序；仍保留锁槽、装备、配件和非空容器保护。L3 核对不同品质/价格食物的实际消耗。
- **CR-2026-10-29-005，P2：宝箱炮弹可在同帧隔墙扣血。** `Integration/FieldAdventures/Mimic/GreedyMimicEncounter.cs:432` 原先先判玩家命中，再以 else-if 查墙；本帧弹道同时越过墙和墙后玩家时墙判定完全不执行。现 `GreedyMimicTerrain.cs:41` 返回最近墙点，先截短有效弹道，再判墙前玩家，并阻止命中半径跨过墙面。`FieldAdventureMimicRuntime` 生产逻辑与官方伤害组件隔离执行：修前墙后玩家仍受伤，修后 271 条断言、3 项隔离负探针通过，含墙前/墙后/同面和半径边缘。真正场景的 PhysX 墙层仍需 L3。
- **CR-2026-10-29-006，P2：Dev 录制的迟到角色生成越过结束和场景边界。** `DebugAndTools/PromoRecording/PromoRecordingDirector.cs` 的靶子 await 后原无 owner 校验，花冠旧回调还能重写清理后的静态引用。现绑定请求代数、原主角与普通出击场景，开始/换步骤/结束/销毁取消在途请求，花冠生成期间预留，拒绝并回收迟到角色；已提交的拍摄角色仍按原场景生命周期运行。`PromoRecordingLifecycle` 完整生产文件 65 条断言、旧生产及四项隔离变异均在预期断言转红。仅影响 Dev，正式构建不含该录制实现。
- **CR-2026-10-29-007，P1：无奖励的基地维护留下仓库保存义务，阻塞之后的崽包转移。** `PetNest/PetNestExpeditionService.cs:572` 原先在检查欠奖、重试间隔和事务可用性之前调用 `RequireAssetSnapshot`。空扫描没有资产变化，也不请求物理保存，却遗留必须采集基地仓库的标志；进入没有 `PlayerStorage` 的出击图后，崽包转移落盘被该标志拦住。现只有真实欠奖、已过重试间隔且取得事务时才建立义务。`PetNestHatchService.cs:128` 同类失败分支也已修复：先核对蛋的归属，未摘取或确认完整回滚时凭本次 owner 撤销新建义务；已有真实欠账、重入中新建的义务和不完整回滚均保留，回滚不得覆盖原槽新物品。`ContentTransactions` 旧实现先红、修后通过，覆盖基地空扫描后出击实际崽包快照落盘、退避、拒绝事务、旧债、部分发奖及孵化回滚。真正开始外部到账后不凭奖励游标未变就清除义务，避免宿主通知抛异常后漏存已改变的资产。无 L3，不据此认定玩家在基地的持续阻塞已完全解释。

CR-2026-10-29-002 同因入口已继续补齐：`DebugAndTools/F3GameplayValidationRunner.cs` 四处、`F3GameplayValidationAutotestStory.cs` 两处、`F3GameplayValidationEconomy.cs` 与 `F3GameplayValidationPersistence.cs` 各一处，均复用同一保护器，保持回读和快照回滚顺序。新增 `AuditModeLifecycle/f3_save_latch` 执行八个生产方法与真实保护器，50 条断言通过；八次执行反向验证及八次守卫反向验证均准确转红并还原（`Build/F3SaveLatch-negative/results.json`）。这八条为 Dev 验收入口，不将它们推断为玩家运行正式版时的原因。

玩家反馈的归因边界：名字有明确的本 Mod 展示缺陷；背包已确认三类可阻塞路径，007 在正常基地维护到出击的链路中已离线复现。玩家补充“基地和出击地图都会出现”，仍需实际运行包和日志确认完整归因。本机只有 2026-10-24 的旧 Player.log，未含对应错误，且不是玩家日志。需要修复包复现后的 `[PetNest] 背包暂不可用: asset_save_not_ready:<原因>` 及其前置异常判断实际命中哪个条件；不为消除提示强行清宿主保存状态或跳过资产采集。

完整验证、构建产物和哈希见 `FIX_TRACKER.md` 同日记录。人工验收记录建议文件名 `BossRush_Audit_20261029_smoke.txt`，以下为手工 ID，不是新增 F3 自动步骤：

- `AUDIT-29-01`：重进游戏，在遗种巢列表、出战 HUD、改名框核对默认名；改变 Boss 筛选并切换中英后重开面板。出现 Cname / 星号 key、旧语种锁死或玩家昵称变化即不合格。
- `AUDIT-29-02`：没有远征奖励待领取时在基地停留至少 5 秒，基地闲逛崽和随后出击的随从各按 F 打开背包，存入/取出一件普通物品，关闭后重开并正常切图。持续“准备中”、丢失/重复物品或正常就绪仍不能开启即不合格；复现时提交 Player.log 中上述新诊断及前面的保存/物品加载异常。
- `AUDIT-29-03`：向贪吃宝箱投喂两种同类、品质与价格高低相反的食物，观察背包消耗；未选择低价者即不合格。
- `AUDIT-29-04`：分别站在宝箱炮弹与实体墙之间、墙后，观察血量；墙前正常命中，墙后隔墙扣血即不合格。
- `AUDIT-29-05`：Dev 按 F3 开始录制，在刷靶/花冠慢创建期间结束录制或返基地；加载后出现迟到敌人、重复花冠即不合格。正常结束录制已在场的拍摄对象不应被误删。

本轮未启动游戏、未访问玩家存档或部署；修复按 owner 要求纳入本地提交。未采集帧耗时；离线通过不代表玩家实机故障全部消失。

## 2026-10-23 CR-008 补充：吞咽动画受击外沿修复（COMPAT；Fixed at L1/L2，L3 待验）

CR-2026-10-23-008 的动画外沿遗漏已补齐。`GreedyMimicVisual.cs:66、165、207` 缓存主箱身和两块箱盖网格包络，每帧变换 24 个角点；`GreedyMimicEncounter.cs:69、156、194` 在成长回调及动画后更新唯一 BoxCollider，通过 kinematic Rigidbody 发布姿态，保留胸口基点与一次成长缩放。吞咽正负相、呼吸、跳动与开盖均覆盖；不逐帧重建碰撞体或全局 SyncTransforms。官方爆炸和近战不为 simpleHealth 多 Collider 去重，因此保持单盒。

真实 Unity 原生基线 5,754,526 项检查通过，486,373 次实际主网格射线、1,459,119 次球扫全部命中，吞咽外沿漏判为 0，四次官方爆炸均只扣一次血；成长当刻、回血打断、收缩拒收、暂停和销毁均覆盖。六项原生变异、15 项结构变异、独立旧盒变异及原有两项伤害变异共 24 项反向验证均实跑预期转红并恢复字节/SHA。独立复审另有 129,702 项检查通过，旧盒 875 条射线漏判准确转红；三位子代理均 gpt-6.1-sol / xhigh，未发现最终候选新增 confirmed issue。

533 项相关守卫、六组 FieldAdventure 中央回归与共享迷雾回归通过；Windows 正式隔离构建通过，DLL SHA-256 `B1DD5331ABDEBD4E2C1F172EE2A658631544CC93826F0288625F8648082B65A2`，14 个 Dev 标识缺席、77 个资源包 SHA 校验通过，仅两条既有 ModeH CS0649。真实游戏 DLL SHA 未变，其他任务改动保留；未提交、真实部署、启动游戏或访问存档。单盒为当前主箱体的保守包络，包含开口空隙，曲面边缘不逐三角形贴合；L3 与实际帧耗仍待验。完整证据与人工清单见 [吞咽受击修复报告](Build/mimic-swallow-collision-fix-20261023/修复与验证.md)。

## 2026-10-23 CR-008 / 009 修复与交叉复审（COMPAT；Fixed at L1/L2，L3 待验）

- **CR-2026-10-23-008，P2 / COMPAT / Fixed at L1/L2。** `Integration/FieldAdventures/Mimic/GreedyMimicVisual.cs:48、174` 新增单位缩放 Facing，由它统一朝向；`GreedyMimicEncounter.cs:48` 的受击体挂同节点。Body 保留原成长、呼吸、吞咽、跳动，受击尺寸/中心仅乘一次 Rules.Scale，世界预警与长舌仍挂 Root。当前 Encounter + Visual + 官方 HealthSimpleBase / DamageReceiver 的真实 Unity 装配通过 456 条断言：0～3 餐、8 朝向、左右边缘 64 组网格/射线/0.1 米球扫均中；隔离恢复固定 Root 后 16 组横向射线与球扫在预期断言转红，按字节恢复。成长、锁向、第三餐即时受击与清理均覆盖。该轮仅闭环稳定朝向；吞咽动画外沿的后续补充修复见上节。

- **CR-2026-10-23-009，P2 / COMPAT / Fixed at L1/L2。** `Integration/FieldAdventures/Delivery/OddParcelRuntimeModule.cs:200` 用 CanInteract(Offer) 同步阿稳组员；变更前保留选中对象，变更后通过官方索引切换保留服务或收敛到阿稳主项。`OddParcelInteractable.cs:88` 定向调用当前官方 HUD 的内容/选择刷新，保留选中事件幂等并同步索引缓存；隐藏祖先、池中 inactive 行同样处理。ClearWorld 先退组清引用再结束订单，旧 generation 对话不能修改新 owner。永久夹具实际执行官方 F 动作、分组和 HUD，3300 条通过，覆盖订单全流程、LIFO 池复用、持续/重开菜单、跨代次挂起对话；19 项隔离负探针全部在预期断言转红并恢复。局部新增官方 HUD 私有成员兼容调用属于 WIRE+，目标已对照当前官方实现与独立执行核实。

最终 533 项相关守卫、6 组 FieldAdventure 中央回归、共享迷雾回归与 Windows 正式隔离构建通过；7 项结构守卫负探针、1 项原生固定受击盒负探针、19 项快递负探针、2 项独立选择负探针及原有 2 项宝箱伤害负探针通过。三个子代理均 gpt-6.1-sol / xhigh；互相复审与独立 77 条完整官方交互探针未发现新增 confirmed issue。DLL SHA-256 `458722F995D2B9B7BBE3239591754D0150ADC900411453062DEC8C1330C46EA5`，无 Dev 标识，仅两条既有 ModeH CS0649。

证据和人工验收见 [本轮交付报告](Build/field-adventures-fixes-008-009-20261023/修复与验证.md)。只改 4 份既有生产文件及配套回归/守卫/专题文档，保留其它任务改动；无提交、真实游戏部署、游戏启动或存档访问。L3、游戏 PhysX 帧序及实际性能仍待验；未重跑全量守卫。

## 2026-10-23 野外趣事初始独立审核（SAFE；008、009 初始复现，后续修复见上节）

本轮重新对照当前生产、官方源码与资源，三个子代理统一 gpt-6.1-sol / xhigh。确认两个 P2，未发现 P0/P1；均在上一轮六项修复前存在。CR-2026-10-23-002～007 维持 Fixed at L1/L2，尚无 L3。本轮只审核，未修生产。

- **CR-2026-10-23-008，P2 / COMPAT / Fixed at L1/L2（修复见上节；以下为初始复现）。** `Integration/FieldAdventures/Mimic/GreedyMimicEncounter.cs:48、52` 将矩形受击盒挂在固定 Root，`GreedyMimicVisual.cs:171` 只转 Body。玩家绕到 90/270 度后射击主木质箱体边缘，真实网格命中但受击盒漏判，可能同时影响回血打断。真实 Unity 装配当前 Encounter、Visual 与官方 HealthSimpleBase / DamageReceiver：0～3 餐、四朝向共 16 组网格均命中，其中横向 8 组 BoxCollider 射线与 0.1 米 SphereCast 均漏，正反向 8 组正常。建议同步稳定 yaw 并避免重复成长缩放；修后补斜向、成长、实际子弹及 L3 四侧射击。原生 42 条生命周期/装配断言通过包含缺陷特征复现，不代表已修复。

- **CR-2026-10-23-009，P2 / COMPAT / Fixed at L1/L2（修复见上节；以下为初始复现）。** `Integration/FieldAdventures/Delivery/OddParcelRuntimeModule.cs:185、231、461` 把快递子项持续留在阿稳组中；已有订单或两单额度耗尽时仅拒绝动作。官方 GetInteractableList 不检查子项可用性，HUD 仍建可选行。生产挂组、接单与取消，结合完整官方 HUD / CA_Interact / CharacterActionBase，复现两状态均 `visible=true、selected=true、StartActionByCharacter=false`，F 无反馈。建议按订单/额度同步成员并刷新列表、按对象保留选择；验证首单前中后、第二单用尽、持续打开菜单与重新靠近。3048 条隔离断言包含该坏行为的特征复现。

新增真实 PhysX 40 个胸口在墙外的射击组合均挡住墙后伤害；另 8 个胸口在墙内/表面的构造有穿墙伤害，尚未证明合法角色位置可达，记 UNVERIFIED。官方 HUD 真实资源父链、FOW.dll 启停 IL 已核实；性能无实机采样。

本轮 533 项 changed-only 守卫、6 组 FieldAdventure 回归、共享迷雾回归与 Windows 正式隔离构建通过；未重跑上轮全部 20 项负探针及全量守卫。旧丧尸文件仍 1239 行。详细触发、锚点、替身边界、证据与 FA-A01～A08 实机清单见 [独立审核报告](Build/field-adventures-independent-audit-20261023/审核报告.md)。没有真实部署、游戏启动、存档访问或提交；其他任务原字节保留。

## 2026-10-22 Demo 丧尸入场与旧传送防护（COMPAT，CR-001/002 Fixed at L1/L2；未部署）

- CR-2026-10-22-001，P2 / COMPAT / Fixed at L1/L2，Needs runtime smoke：custom 请求现归 IntegrationRuntimeModule，绑定实际目标 Scene 与官方 AfterInit 后的 Main；新入场、切图、卸载、角色替换 / 死亡、销毁及 H / 丧尸接管取消。写位置前复核归属，加载计入超时，GroundZero、持续清场与 Mode E 验证共用取消范围；正常与跨局路径由真实驱动隔离回归覆盖。
- CR-2026-10-22-002，P2 / COMPAT / Fixed at L1/L2，Needs runtime smoke：目标图等待绑定本次入场身份，超时后完整复核场景 handle、loader、LevelInited 与 AfterInit；未就绪走原失败 / 退款协议，旧等待不清理或退款新局。真实等待、Begin / Initialize 与失败退款门覆盖 12 组场景，包含最终 yield 才 ready 和同图重新入场。

461 项 changed-only 守卫、153 项 ZombieMode 守卫与 11 组相关执行回归通过；12 个隔离变异均在预期处转红并逐字还原。Windows 正式隔离编译通过、游戏 DLL 哈希未变，未部署 / 启动游戏 / 访问存档。官方资源与 DLL 未发现 Demo 自动回起点规则，玩家第 17 波现场原因仍 UNVERIFIED。产物与验证见 `Build/teleport-safety-20261022/`，原调查见 `Build/reviews/2026-10-22-zombie-demo-teleport/investigation.txt`；验收步骤见 FIX_TRACKER 同名条目。

## 2026-10-20 丧尸第 23 波无敌反馈修复（COMPAT / WIRE+；L1/L2，玩家现场 L3 日志，未自行实机复现）

- CR-2026-10-20-002，P1 / COMPAT / Fixed at L1/L2，Needs runtime smoke：玩家日志按原字节 LF 计行，44905–49110 行共 198 次 Collider 变换矩阵 NaN / Infinity；同名迅捷精英的根、DamageReceiver、HeadCollider 各 66 次。原恢复只按位置距离判断，NaN 会绕过比较，旋转 / 缩放和受击祖先也没有恢复入口。共享 `Utilities/EnemyRecoveryMonitor.cs` 现先检测根与缓存受击祖先，配合 `EnemyRecoveryTransformSafety.cs` 保留合法姿态、在原可达落点恢复同一实体并保留剩余 HP，清除 Movement 输入、ECM2 速度 / 积累力及动态刚体惯性，最后同步物理并复核。无历史快照或可达点不假报成功；完整恢复失败保留待重试状态。常规下坠 / 卡住冷却及各模式落点 / 仇恨策略沿用。正式限频诊断保留原始坏值、节点路径、实例 ID 和移动状态。
- 同项已证传播缺口：`ZombieModeRuntimeModule_EnemyRuntime.cs::RefreshZombieModeGravityWellTargets` 原先让 NaN 穿过范围比较并直接写 Transform；现检查输入、旋转和中间结果，调用 `ECM2.CharacterMovement.SetPositionAndRotation(..., false)` 同步。真实 ECM2.dll IL 已核对该入口不禁启角色、不暂停贴地、保留正常速度；正式编译补显式 ECM2 引用与新安全助手清单。不能把这条传播链等同于现场首发源。
- UNVERIFIED / 继续保留：首次写入 NaN 的调用者，以及「第 23 波全体完全不受伤」与碰撞错误的具体对应。日志没有波次、BossRush 版本或首写托管栈，Run13 是局次而非波次，名称不含实例 ID；不能认定唯一实体或归因于其他 Mod。已核对官方 Movement、AI 路径与真实 ECM2.dll：未找到正常有限输入必然产生首个 NaN 的闭环算式；没有第 23 波专属无敌分支、普通 / Boss 生成托管无敌或污染刷新反复回血证据。原日志证据摘要及 SHA-256 在 `Build/zombie-invincible-20261020/player-log-evidence.json`。
- 2026-10-21 追加线索（SAFE，只读复核，UNVERIFIED）：玩家确认第 13 波也出现同样反馈，仍使用原版本、未安装上述修复 DLL，奖励组合已忘记；不能当作修复后复发。第 13 / 23 波均为普通波，波次移速从第 9 波起已封顶；黑洞 / 引力拖拽没有第 13 / 23 波专属门槛。正常领取上限下，丧尸奖励自身的枪伤代价最多累加 52%，与三叉 / 散射对武器 Damage 的修饰分属不同 Stat，不能直接相加判为归零。刚硬 / 反制可进一步削低伤害，护盾可暂时吸收，但尚未证实正常奖励组合造成全场永久无敌或首个 NaN。原 Player.log 当前路径已不存在，本次只复核会话记录、保存的证据摘要和当前代码，未新增 L3 证据。
- CR-2026-10-20-001，P2 / COMPAT / Fixed at L1/L2（2026-10-21）：三叉 / 散射原先按原弹数 / 新弹数降低枪械 `Damage`，官方 `ItemAgent_Gun.ShootOneBullet` 又除以 `ShotCount`，造成额外总伤损失。现仅增加弹数 / 散射角，由官方分摊单颗伤害，选卡代价保留；实际生产重建与官方分弹语句回归、反向验证已通过，详见本轮专项审查。该问题不足以解释第 13 / 23 波全体完全无敌，不能当作现场根因；游戏内全中伤害与切枪恢复仍待 L3。

- 2026-10-21 玩家补充：圈外击杀时仍显示战斗击杀进度且已满，之后进圈用尸潮信标开波，新波无法命中。自动准备安全区与战斗便携安全区均有生产入口；站位不控制结算。不能把现场直接解释为准备期环境怪，也不能凭描述确定圈的来源。
- CR-2026-10-21-001，P1 / COMPAT / Fixed at L1/L2，Needs runtime smoke：满目标 Combat Tick 只停刷、未补结算；死亡副作用抛错可能吞击杀或中断官方 OnDead 后的禁用，CompleteWave 的清理 / 补给异常可能留下 Settling 无协程。现达标检查先于安全区工作；死亡先去重 / 计数再执行隔离死效；波末副作用分别隔离，结算协程有唯一 owner，启动 / 迭代器失败最多每秒重试且不重复补给、污染。尚未证明谁首次制造现场满目标滞留。
- CR-2026-10-21-002，P2 / COMPAT / Fixed at L1/L2：StartWave 原只验 run，重复调用可再增波；信标尾帧只验 bool，缺阶段与操作 owner。现仅准备阶段可开波，副作用前初始化目标；信标捕获 run / wave / operationId，尾帧复核阶段与撤离、finally 仅释放自有读条，启动 null 回滚。正常入口下导致本次现场的竞态未复现，不能把防御缺口称作现场根因。
- 验证（2026-10-21）：全量守卫 747/747，最终 changed-only 144/144；相关执行回归 13/13（ZombieMode 八项及原五项），新波次夹具 80 场景 / 274 断言、恢复 117 断言；4 项新隔离变异均预期转红、按字节还原后通过（另保留 10-20 的 8 项证据）。Windows 正式编译退出码 0，无 Dev，2 条既有警告；DLL SHA-256 `16ED59D3573F2622A1213FEE9DD5FAF53C5E6CA25891D7F95023EECF19ACE727`，未部署。证据 `Build/zombie-wave-progress-20261021/`、`Build/runtime-regression-probes/ZombieModeWaveRuntime-9_8a2p97/report.json`。L3 待验：22→23→24 波，圈外达标应进入结算 / 选奖励；选完奖励才进入准备倒计时，正常 / 信标均只开下一波一次，身体 / 头部连续命中应扣血；持续满进度、跳波、重复奖励、无伤害或重复 Collider NaN 均不合格。首次 NaN 托管来源仍未证实。

验证（2026-10-20）：全量守卫 747/747 通过；最终失败重试 / 层级排序补丁后 changed-only 114/114 通过。隔离反向验证 8 个变异全部按预期转红并还原；相关生产执行回归 12/12 通过（ZombieMode 七项、EnemyRecoveryRuntime、IntegrationThirdReviewFixes、SpawnPositionPolicy、EnemySpawnRuntime、ModeEFEnemySpawnRuntime），恢复夹具 117 条断言。Windows 正式编译退出码 0，无 Dev 定义，2 条既有 ModeHPageContent 未赋值警告；使用 Managed 实体拷贝，游戏目录 DLL SHA-256 未变。正式产物 `Build/BossRush.dll` SHA-256 `C0159A3BAED3DF957265B79D500D824DB1FD1677B7AB2876259CF6BB816AC7DC`，完整证据在 `Build/zombie-invincible-20261020/` 和 `Build/runtime-regressions/`。L3 待验证：正常入场打过 22→23→24 波，命中身体 / 头部应掉血、波次可推进；发生恢复时怪的剩余血量应保留。持续无敌、恢复后满血或重复 Collider NaN 均为不合格，不把编译与隔离回归写成实机通过。

## 2026-10-18 候选5实机续验与候选6修复（COMPAT / WIRE+，L1/L2，L3 未闭环）
CR-2026-10-18-016：P1 / Fixed（L1/L2），L3 待验。原生 COOP 地图投票绕过官方确认入口，初始出生路由没有建立 pending；房主普通 / D 入口有地图世界坐标兜底，客端早退后仅创建本地设施，因而留在原生落点。候选5的 Normal4 已实际付款一次并生成完整首波三名 Boss；两客实际目标距离约 249 米，三端开火为 0，随后房主真实死亡。未采到精确 ARM 坐标，房主零输入与攻击者身份不能据此推定。修复仅在普通 / D 的真实本机场景绑定后复用房主配置落点一次，同步位置调用后重核房间、场景、代次、资产、entry token 和实际身体，再建立设施。完整生产入口回归 81 项通过，相关竞技场 212 项、入口兼容 493 项通过，结构与行为负向均按预期失败并按字节恢复。冻结证据 `Build/coop-audit-20261018/L3/normal4-entry-placement-review-v2/source-stable.receipt.json`；候选6的真实落点、原生开火、死亡、个人收据与 ACK 仍须验收。
Normal4 原失败保持为失败：`L3/normal-v4-draft/normal-first-wave-attempt4-candidate5-0e8147a4c56744e1bbaf334fc0a0bffb/results.json`。返程首次因测试驱动在死者分支跳过官方结算“继续”而超时；一次真实官方按钮操作后，三端回基地、完整非空原物实例及全部变量恢复通过，见 `L3/normal4-restoration-draft/normal4-restoration-candidate5-ca2bdb050a5f4a0e9ca7e5b8dc913c6c/results.json`，SHA `181bd1f4e06ab896ab0f114d6f49dd2de577e4223f414df9437ebfb9171e55ac`。随后三端各一次官方保存、完整物品树读盘与正常退出均通过，见 `L3/cutover6-native-save/actual-graceful-close-candidate5/closure.json`。这些证明原件保护与退出闭环，不能充当战斗或发版通过。
CR-2026-10-18-015 的付款修复已编入候选5，Normal4 实采房主扣票一次、客机不扣且首波真正开始；取消、失败与完整玩法验收仍未闭环。此前候选4段落保留为历史状态。PC-06 继续维持 P1 / Reopened，未因离线回归或原件恢复而放行。

来源：`CODE_REVIEW_FINDINGS.md`；归档区间 2026-10，原节正文保持逐字不变。

## 2026-10-18 联机候选4实机续验发现（COMPAT / WIRE+，L1）
CR-2026-10-18-015：P1 / Open。实际安装 COOP 的自有地图点击前缀启动投票后跳过原版 `MapSelectionView.LoadTask`，全员准备后的原生调用链直接加载场景，没有执行 `Cost.Pay`。当前 `BossRushMapSelectionHelper.MarkTargetSceneLoadStarted()` 对非 H 模式仅凭 `MapSelectionUi` 来源登记预付，普通挑战不会补扣，E/F/G 还可能把不存在的付款用于预付及退款判断。仅投票通过不能证明已经付票；发布验收继续阻断。候选4首波尝试实际停在准备投票，真实扣票为 0、开火为 0，未把尚未入场记成 L3 漏票复现。
证据为 `Build/coop-audit-20261018/L3/native-variable-trace/native-and-candidate-fees-35e70fe6fe38401a90a2100b251f1c76.json`：完整核对实际安装 COOP、官方原版地图付款状态机、场景加载及候选 Dev 的真实 IL；安装 COOP 没有支付调用，原版付款在被跳过的方法中。修复要求在房主实际投票提交、任何开始加载广播之前完成同一自有选中条目的真实一次付款；客端不扣、取消不扣、单机不重复扣，未知支付结果不得自动重试。修复与实际三端付款、取消及失败用例尚待闭环。

来源：`CODE_REVIEW_FINDINGS.md`；归档区间 2026-10，原节正文保持逐字不变。

## 2026-10-18 独立目录联机复审（COMPAT / WIRE+，L1/L2）
工作目录为 `C:/Users/GASEN/.codex/worktrees/coop-audit/BossRushMod`，分支 `codex/coop-full-compat`，起点 `2ea2c476`。本轮审查实际安装的原版 COOP（工坊 3591341282）、整个联机分支和主线相关修复；所有改动、回归与构建均在此独立目录进行。Fixed 只表示相应生产修复及离线回归闭环，最终统一验证见 `FIX_TRACKER.md` 本日记录，不能外推为真实多人游戏通过。
| ID | 等级 / 状态 | 原因、玩家影响与修复 | 证据 |
| CR-2026-10-18-001 | P1 / Fixed / COMPAT | 丧尸业务命令只有场景屏障，同图内旧局或旧波的奖励、重力、安全区命令能影响后继状态；旧奖励卡回调也可能消费重抽后的选项。命令增加局与波绑定，starter/decline 保留本局迟加入语义；奖励视图捕获本次 roll token，并复核资产与阶段。 | `ZombieCoopFlow` 执行完整 Send/Execute、codec、Roll/View.Select；run/wave/token 等隔离破坏实际转红并按字节恢复。 |
| CR-2026-10-18-002 | P1 / Fixed / COMPAT | 客端新局沿用旧参与资产表，上一局换槽后合法新准入被拒绝；撤离周期快照重复打开已关闭提示，迟加入撤离位置及已有安全圈位置也可能过期。新局先清 cohort，撤离提示按波/关闭回调管理，镜像同步真实撤离点及安全圈中心、半径。 | `ZombieCoopFlow` 完整 ApplyWorld、镜像及真实撤离 View 关闭路径；cohort、提示及圈位置负向验证。 |
| CR-2026-10-18-003 | P1 / Fixed / COMPAT / WIRE+ | 客端复制体死亡事件在世界权限门早返，击杀回血、额外净化星与连杀爆炸无法按客人奖励生效。房主按原生攻击者和已冻结参与资产结算，世界星及爆炸只生成一次，回血使用可靠个人投递；过期局、波、场景及错误资产不执行瞬时效果。 | `ZombieCoopKillRewards` 链接完整生产死亡入口、奖励桥、Delivery 与 codec；实际安装 COOP 的攻击者解析和死亡转发 IL 已核对；重复死亡/丢 ACK/换槽/房主死亡执行回归及负向验证。 |
| CR-2026-10-18-004 | P1 / Fixed / COMPAT | 房主死亡或本体卸载后，丧尸 Boss 技能与解卡仍取 Main，活客人无法成为有效目标。技能按已准入原资产选择真实存活目标。 | `ZombieModeSpawnRuntime` 执行真实 Boss 方法，房主死亡且客人在场、导航失败退避均有行为反例。 |
| CR-2026-10-18-005 | P1 / Fixed / COMPAT | 本机异步召唤只冻结角色和手持物，在创建期间进房、换房或断线后仍可能把旧召唤生成到新世界。霜之哀伤与召唤法杖统一复用原有 `CoopBossCreationLease`，各次 await 前后与最终激活复核，晚到对象销毁。 | `DragonKingCoopWorld` 租约场景；`CoopPersonalSceneBindingGuard` 两分支稀疏副本反向验证。 |
| CR-2026-10-18-006 | P2 / Fixed / COMPAT | 联机分支缺主线刷怪可达性优化：每候选都跑路径、同帧重复失败、Boss 无点持续重试。保留最近/公平选择，最近排序后找到有效点即停；所有合资格玩家均无导航锚点时才早退，同帧失败缓存与 Boss 一秒退避。 | `ZombieModeSpawnRuntime` 真生产选择/恢复方法，排序/准入/缓存守卫和缓存/客人目标/退避行为负向验证。性能改善尚未实机采样。 |
| CR-2026-10-18-007 | P1 / Fixed / COMPAT | 联机分支低品质区间配不到 RPG 等重弹药，补给仍按开局口径；致死一击汲血遗漏。按当前手持口径补给，区间无弹时取同口径最低品质，重弹至少四发且不超过请求量；沿真实死亡事件共用汲血判断。属性达到上限不再提供无效卡。 | `ZombieModeAmmoSelection` 受控真实物品搜索/授予生产方法，RPG 和手持口径行为负例；击杀回归执行真实致死入口。 |
| CR-2026-10-18-008 | P1 / Fixed / COMPAT / WIRE+ | 腐蚀区域伤害及减速只取 Main，客人不受完整区域技能影响；简单重试会在区域消失后续上旧效果，直接从短 tick 扣全程时延又让高延迟客人永不减速。房主遍历有效活人，伤害复用原版转发；持续减速绑定真实区域剩余寿命与实时中心，保留原 tick 时长，仅从源有效期扣完整 nonce 往返时间；重发保留首次时钟，停用及暂停恢复正确失效。 | `ZombieCoopZoneEffects` 完整原版伤害 Prefix/消息字段 IL、生产 timed base/AreaTick/桥及收据、codec，199 条断言；覆盖 125/125、450/10、10/450、400/400 ms、三阶段丢包、离开/死亡/禁用/销毁/切图和暂停恢复，六项最终负向准确转红并按字节恢复。 |
| CR-2026-10-18-009 | P1 / Fixed / COMPAT | 停止 COOP、换房或角色变化时，旧局因全局恢复单机权限而继续刷怪或执行旧现金回调。冻结本局房间/角色归属，入口异步、Tick、命令及世界抓取统一复核；过期局清理，但原资产退款与结算义务仍保留。 | `ZombieCoopFlow` 完整入口/Send/Execute/ApplyWorld 与生命周期回归，`ZombieModeHostOwners`；局归属、异步及世界延迟爆炸反向验证。 |
| CR-2026-10-18-010 | P1 / Fixed / COMPAT | 普通丧尸掉落直接进房主背包，安全区清怪、临时 NPC 与近身掉落保护也只认房主。联机普通掉落按原数量质量在尸体位置走原生 Drop；安全区、NPC 与五米保护识别已准入原资产活人，旁观者不影响判定。移除仇恨释放的多余 Main 门，房主卸载后仍恢复追击有效客人。 | `ZombieCoopDrops` 11 条真实授予方法断言，`ZombieModeSafeZoneRuntime` 覆盖客人/旁观者/强制清理及 Main 为空释放追击；原门反向准确转红并恢复。Drop 原生登记与广播 IL 已核对；并发拾取仲裁另列 013，L3 待验。 |
| CR-2026-10-18-011 | P2 / Fixed / COMPAT | 宠物攻击被共用玩家方判断计入刚硬/反制，误伤宠物玩法；普通怪生成敌对性又在房主体缺失时跳过。刚硬/反制限定本人及真实联机玩家；敌对安全网取有效参赛活人。 | `IntegrationThirdReviewFixes` 官方 Hurt IL/Harmony 与 `ZombieModeSpawnRuntime`，宠物及 Main 缺失生成回调负例。 |
| CR-2026-10-18-012 | P1 / Fixed / COMPAT | 地下子场景没有 BuildingArea，空陈列扫描覆盖已有加成；G/Waves 漏收死亡事件时已死 Boss 仍占波次。扫描等官方建筑区载入；每 0.25 秒检查本波已死 Boss，走原结案/奖励。G 对销毁 Health 使用同场景已发布身份补死亡事实，避免客人卡下一波。 | `BackMountainLifecycle/Scanner`、`ModeGCombat`、`ArenaCoop` 实际生产方法，含完整 G 发布器及被销毁原引用；11 项玩法反向验证按字节恢复。 |
| CR-2026-10-18-013 | P1 / Fixed / COMPAT / WIRE+ | 原生拾取先在各端入包再请求删除，两个客人可同时拿走普通共享掉落。专属网络 marker 在 Drop 前登记，房主授予单一持有人，真实拾取结果按 nonce 去重；未知异常保留原授权。部分合堆即使返回 false 也按已提交数量处理，旧 DropId 退役，原物余量带新 marker 重新落地。通知异常补原生 pending 保护已装备物；换局清理地面复制体，原房间/场景/registry/entry/item 身份限制防误删新房物。 | `ZombieCoopDropClaims` 217 条断言，执行八个官方完整方法与 17 个安装 COOP 完整原生 IL；覆盖争抢、重复、丢包、异常、部分合堆数量守恒及旧房 ID/对象复用。20 项行为、10 项专属 guard 负向均按预期转红并按字节恢复。实际 ItemSpawn 先同步应用 metadata，再创建可拾 agent；真实三端仍需 COOP-Z07/Z08 验收。 |
历史 CR-2026-10-13-020（截信人 PC-06）维持 P1 / Reopened。protocol2 已阻止 Success 耐久确认前公开实物，并能在重启后拒绝未公开的 Custody；原 WaylayerEscrow 167 / Harmony Framework 183 条及 10 项双红恢复证据保留于 `Build/coop-independent-audit/pc06-reverse-gip05y70/`。但追加生产链反例确认：Success 实际写入、确认失败后强杀，原房主新进程返回 Success，使客人原资产终态扣除至 2 件，世界为 0 件；journal 虽保留原树，生产中没有实际领取或核账入口。`Build/coop-audit-20261018/L3/pc06-success-after-contract/receipt.json` 的真实文件强杀 / 新进程 L2 反例按发布契约转红，不能把责任树留存计为物品可用。正在补向后兼容的持久托管与领取凭据，必须覆盖未公开恢复、已公开未领取重建、已领取保存重载和原生搬包 / 合堆边界。protocol3 草稿在受控库存/ES3 替身中另有实际文件和新进程反例：领取物未随本人原生保存便转移到另一受控库存，后者保存后强杀领取进程，重启合计由 3 变 4；有效红证据为 `Build/coop-audit-20261018/L3/pc06-claim-crossasset-before-03/receipt.json`，前两次 runner 失败原样保留。明确拒收退款在同一受控库存/ES3 替身链中保存、崩溃可使总数 1 变 2，反例见 `Build/coop-audit-20261018/L3/pc06-refund-crossasset-before-01/receipt.json`。2026-10-18 owner 明确同意「仅为这类领取增加一次保存」；结合已说明的领取与明确退款范围，正在接入仅 PC-06 涉事原物的发布屏障：官方当前角色物品树保存并物理读回后才解锁，不改旧 unknown 语义。领取/明确退款屏障生产逻辑已接入并经 L2 冻结复审：同一角色根、槽位、资产、身体存活、原物归属在物理读回后和解锁前再次复核，同帧一次原生保存，死亡恢复保留原实例；待发布物的原生使用/消费入口正补独立窄锁。Claim/Refund 的实际文件强杀新进程正例见 `L3/pc06-native-publication-process-03/receipt.json`（宿主库存/ES3 为明确替身，等级 L2）。另有无 PC06 metadata 的纯原生库存替身对照同样暴露旧角色树回滚，不能由此宣称安装 COOP 的完整实机转移会复制，或据此放宽数量合同。此项修复与 Unity 三端强杀重连、真实 Drop/Pickup 对照、库存及保存重载验证通过前不放行；原生 SaveFile 忙状态未被强改。
2026-10-18 续验：CR-2026-10-18-014，P2 / Fixed（L1/L2）/ COMPAT / WIRE+。F3 船点未加载时，把官方缓存的世界坐标传给要求局部坐标的重载，再加一次地图偏移，角色会落到地形外。改用原场景 ID 与完整地点路径调用官方 `LoadAndTeleport(MultiSceneLocation)`，只在真实终态返回 true 后继续查找船点。Windows 正式/Dev 真编译、全量 781 守卫与 155 执行回归通过，11 项结构破坏实际转红并还原。三端独立原生地点工具已证实正确落地，但修改后的生产 F3 入口仍待候选4实机验证，不能由工具替代。证据 `Build/coop-audit-20261018/L3/f3-boat-location/`。
PC-06 的六个原生使用/消费门与同一原实例死亡恢复已完成 L1/L2 冻结；前期反例演进保留，当前仍为 P1 / Reopened，真实三端领取、明确退款、死亡恢复、转移与强杀重载未闭环。升级准备中，三端原生保存只给角色根补两条空收据，原枪弹完整节点不变；正常退出只刷新日报累计时间和更新时间戳，退出后完整物品树与原生读盘一致。这些准备证据不构成玩法通过。

来源：`CODE_REVIEW_FINDINGS.md`；归档区间 2026-10，原节正文保持逐字不变。

## 2026-10-13 联机独立复审（COMPAT / WIRE+，L1/L2；L3 单独记载）
覆盖 `codex/coop-full-compat` 相对 `f18ec695` 的全部工作区代码，包括未跟踪文件。下列为本轮已确认的具体缺陷，续审新时序失败会重新打开对应条目；Fixed 表示生产修复与相应回归闭环，不表示 2–16 人全玩法实机通过。完整原始失败、后续复验、源码和产物对应关系见 [独立验收报告](docs/reports/testing/2026-10-13-联机独立复审与实机验收.md)。
| ID | 等级 / 状态 | 原因、玩家影响与修复 | 证据 |
| CR-2026-10-13-014 | P0 / Fixed | 动态 Mod DTO 经 Unity JsonUtility 在真实游戏漏 players / 嵌套物品数据，客端无法完成会话及玩法。联机消息及内层 JSON 统一真实字段 codec，复用现有解析器，完整保留 UInt64、官方物品字段和集合。 | 真实双端缺字段 → 真实 Mono JsonProbe2 92/0；CoopJson 和实际 codec 回归。 |
| CR-2026-10-13-015 | P1 / Fixed | 原生 Direct 断线漏 ModApi 回调、重连旧 peer、hello/welcome 乱序可使身份/资产过期。按原生 peer 对账、单调握手、换槽立即 hello 和换房重置。 | CoopSession 实际运行时，5 反向探针；真实重连日志。 |
| CR-2026-10-13-016 | P1 / Fixed | 同房重连空 RunId 清待交付及去重收据；旧控制授权/释放乱序复活旧租约。保留同房欠账，控制权采用版本与释放墓碑。 同轮场景通道补原 Core/token、ReadyEpoch、连续序号与发送失败重试；业务前消耗序号、finally 确认分发，防止部分副作用后异常被重复执行。 | CoopProtocol 真实递送 / 租约方法，旧码红、新码绿。 CoopProtocol 当前 141 条及 Channel 8 组守卫/生产执行双红、原字节恢复双绿；ACK 只确认分发，业务结果仍由各自账本裁决。 |
| CR-2026-10-13-017 | P1 / Fixed（三端传输 L3 已复验） | 世界箱大快照超上限、同位置仅查 256 次；续审核实原生 byte[] 长度为 UInt16，65536 字节变空而 Mod 允许 262144。世界完整快照分片及实际箱数探键；所有大 envelope 再按原生安全帧完整分片，收齐校验后进入原身份/去重链，不减内容。 | 2048 箱与 300 同位置箱；安装 LiteNetLib 真执行 65536→0、70000→4464；CoopSession 129 条，含真实 SendRaw/OnPacket、逆序/重复/UTF8/来源/清理；7 类守卫+回归破坏转红、按字节恢复绿；round9 真三端每客 140304 字节完整往返、各3帧与唯一回调，个人交易另验。 2026-10-15 续审完整 Tick→ApplyPending 确认新代次快照提前修改旧同名 Core 的共享箱；已加实际场景绑定门，保留快照到达后应用，生产旧码实红、修后 419 条 L2 通过，修后 L3 待验。 |
| CR-2026-10-13-018 | P1 / Fixed（L2，新增场景边界待 L3） | 房主换槽清其他人的亡魂、同 AI ID 新身体漏装配、空握手丢当前墓箱请求。区分个人/世界清理，绑定实际对象，保留同房在途记录。 续审为每条墓箱请求冻结原 Core、资产和场景 token，新房握手前排队的请求仅由原 Core 认领身份；不同记录仍分别生成。 | DeathWraithCoop / Persistence，完整 tomb 入口、16 主人、多条同位置不同 raid，真 codec。 personal-scene-consumers：完整墓箱入口、真实 codec 与异步判据旧红新绿；亡魂 13 项双红/字节恢复绿。 |
| CR-2026-10-13-019 | P1 / Fixed（L2，新增场景边界待 L3） | 配偶旧帧恢复已离婚实体；宠物部署/释放乱序、换体漏绑定、重连重开经验预算。按主人资产与序号裁决，换体重绑，同房保留 XP 去重及预算。 新场景实体消费及工厂续作另外复核真实 token，个人经验、死亡清理和已提交 ACK 仍走原资产事务。 | CoopSpouses / CoopContent，失败/乱序/重连/资产边界；真实 AI 另需 L3。 Content 199、Spouses 141；个人域 35 项双红/字节恢复绿覆盖亡魂、宠物、NPC/配偶、召唤，未减数量。 |
| CR-2026-10-13-020 | P1 / Reopened（PC-06，待核账持久化复审） | 截信人原资产预留与取消退款已修，但续审复现房主已入包、客端未收到确认即换房时退款复制，反向直接扣除又可能丢物。owner 允许仅此结果不明的断联持久保留待核账原物，重连原房主结清；正常劫包即时完成。新增单件 journal 与原生保存/加载窄接线正在复审，不保存整份出击背包。 | 原 WaylayerEscrow 通过不能覆盖跨进程提交不明；两份实际 3→4 反例及原始日志保留在 personal-claude-followup/pc06-blocker。新实际事务回归、API/存盘屏障与独立复审完成前不关闭。 |
| CR-2026-10-13-021 | P1 / Fixed / COMPAT | D/E/F 准入、起始物交付及失败退款不完整；F 累计账本乱序、结算写当前槽。按实际交付确认、原资产欠账、累积幂等结算；中途 D 仅参加未完成波次。round9 实际三端另确认 E 结束后两个远端原生玩家仍为 scav：新增按原 body/room/player 归还原队伍，失败保留重试，保护新 owner 与外部队伍变更。 | 模式域生产入口回归，支付/库存/交付可失败；旧 DLL 两轮身份/队伍复现保留。round10 首轮 E/F 同一真实远端/本机身体归还 player、三端生产敌数归零；两客各 6 个 E/F/G epoch 实际准入/原物恢复。深度个人击杀/撤离奖励正采样仍缺，不作已到账结论。 |
| CR-2026-10-13-022 | P1 / Fixed | G/H 房主个人死亡/换槽影响世界流程或旧个人结算；G 未开 UI 客人不注册通道。世界与个人义务分离，原参与资产保留，G 通道按正确生命周期常驻注册。 | ModeGEntryOwners / ModeHCoop；真实 round3 G 就绪超时与 round4 初始化异常均保留并逐轮修复。 |
| CR-2026-10-13-023 | P1 / Fixed | 丧尸准备阶段按尚未领起始物的参赛名单寻找出生点，实机名单必空；房主先死也可能阻断活客人准备。初始化使用实际活队员，战斗仍按已准入集合。 | round3 CollectSpawnPoints=0 真实失败，ZombieCoopFlow 生产边界回归。 |
| CR-2026-10-13-024 | P1 / Fixed（L1/L2，新增边界待 L3） | 天空岛原生迟加入缺旅行租约；旧快照恢复旧效果；征程旧场景事实混入当前进度。真实入口冻结原合同对象、资产、epoch 和旅行 token，保留原局事实；A→B→A 共享原失败状态/精确计时，F 个人早入口先退休旧局。S-03 续审按本人及召唤物/宠物/雇佣 Boss 归属记击杀，团队事实限原正式准入者，换槽不冒领，D/Arena 迟加入从后续波开始。 | CampaignPlayability 当前 437 条；34 项实际守卫/生产双红、按字节恢复绿，原失败和无效探针保留。真实模式资格 getter 执行，七源另经 modes 独立只读复核；完整游戏入口和新三端待验。证据 root-claude-followup/handoff.json；历史 397 条和 F current13 红/current15 绿不冒充当前全量。 |
| CR-2026-10-13-025 | P1 / Fixed | 多个 Boss 只认房主、远端镜像无法 AddForce、固定 32 接收体截断多人和 AI。逐角色裁决，本人生命 token 接收击退，查询扩容且保留完整兜底；换目标重新采样速度。 | DragonKingCoopWorld / AuditCombatSeptember / SandstormCombatTiming；16×4 与超过 512 接收体，真实生产裁决和 codec。 |
| CR-2026-10-13-026 | P1 / Fixed / SAFE | 验证可能执行旧 bin；F3 同图提前判成功、H 未真付票、终章在官方无敌期间仅伤害一次、报告 DTO 漏字段。显式构建并执行本次 TargetPath；场景实际换 handle、真实付票/关闭按钮、检查实际 Hurt 与完整 JSON 报告。 | RuntimeRegressionRunner / GameplayValidation / CampaignPlayability / ResourceProduction；真实失败报告保留，不把流程修复当玩法通过。 |
| CR-2026-10-13-027 | P1 / Fixed | 龙裔在未激活对象上 Initialize，实机无法启动手雷协程。初始化移到异步有效性检查、激活和解除距离休眠之后。 | round5 唯一 RUNTIME_ERRORS；DragonSpawn 50 条执行断言、旧顺序副本实红/按字节恢复再绿。 |
| CR-2026-10-13-028 | P1 / Fixed（L2，资产屏障待 L3） | 玩法每帧重复 MarkSceneReady，原生按帧消费的消息队列被重复准备事实占用。首次立即发送，保留既有 hello 周期重报。 | round5 实际 30 秒收到 577 条 ready、房主转发 1112 条；CoopSession 16 人生产表、逐帧重复、周期重报、新代次共 5 条新增断言，旧码红/修后绿。低帧和全部历史丢包原因不只据此归因。 2026-10-15 另确认切档旧 ready、A→B→A、旧广播重加及同代重连 epoch 缺失；10 个实际 false→true 反例，已加入资产代次/握手 epoch/完整快照撤回及乱序门；181 条实际 Runtime 回归与 15 组双红/字节恢复闭环，后续联合真实 SceneIdentity 扩展为 204 条。新实机尚未放行。 |
| CR-2026-10-13-029 | P2 / Fixed / COMPAT / SCHEMA+ | F3 取样/截图帧不一致、LastShot 沿用旧值、模式入场前提不全。现对齐帧末、清旧分析、实付与异步等待；原物快照 v2 按完整树及原实例保管并保留旧版恢复待办；真实 Coop.IsPlayer 排除其他玩家，防止敌人计数与自动战斗误伤。 | 旧取样/旧缓存及原物错删执行反例转红并恢复；原物实际方法 62 条及纯判据 337 条，守卫负例保留 SHA；round9 两次 F3 均实际 ABORTED_DIRTY，身份探针确认两 scav 为远端玩家。新保护/原物修复待新候选 L3。 |
| CR-2026-10-13-030 | P1 / Fixed（L2，连续旅行待 L3） | 全员死亡后客端仍把原生健康镜像算活人；round7 又发现房主先回 Base 时把新代次绑在客端旧图，客端实际回城后永久丢弃存活名单。真实存活事实绑定原资产、代次、身体和实际已加载 Core；待换图期间不发旧 ready，绑定后由下一完整名单恢复。 | round6/7 原始三端矛盾保留；2026-10-15 CoopSession 71 条真实 Player/Runtime/codec 断言，旧码红；5 类语义破坏均守卫与 fresh 回归转红、逐字恢复绿，含 Core 空隙/同图/乱序/迟加入。round9 实际三端 2/1/0、房主先回与慢客后回全部通过，最终同 generation=3、三活。 round10 连续旅行后实际新 Base 被旧 pending 代次先认领，后到代次 32 永久要求第二次加载，两客只有本人存活；原顺序死亡返程 PASS 仍有效但不覆盖此序列。现按真实批准旅行 token 与实际 Core 关联，pending 不提前公开 generation；完整 Runtime+真实 SceneIdentity 204 条通过，旧 Runtime 同一夹具 16 条断言实际失败，10 组守卫/执行双红并原字节恢复，修后 L3 待验。 |
| CR-2026-10-13-031 | P1 / Fixed / WIRE+（三端返程与注册 L3） | 原版 Base 十秒许可会在 Closure 等待中过期；round8 顺序全死又证实死客 Begin RPC 直接结束观战并显示结算页，跳过 Authorize。现同时承接真正房主批准的死客分支；许可仍绑定房间/资产/身体/源 Core，取消、换体、卸载及换档清理，房主先走不撤销慢客许可。 | 安装 DLL 完整 Begin IL/Harmony 290 断言及旧码/3项破坏红恢复绿；遗漏 SpectatorForceEndRpc 仅补原 handler，实际注册 API/handler IL 24 断言及4项反例闭环。round9 返程通过；round10 真三端顺序 2/1/0、两客分别走实际 2 次/0 次 Authorize 分支，等18.578秒后房主先回、慢客再等14.563秒，最终新Base活体/三人名单/旧lease清除。当前轮未见缺注册异常，不外推所有时序。 |
| CR-2026-10-13-032 | P1 / Fixed | G 准入缺少实际付款后的房主确认，入场在途事实可能丢失，迟到旧波可能阻断顺序，错槽付款缺可靠拒绝退款。冻结实际入场基准，可靠确认或拒绝，保留所有有效新事实，旧波按严格顺序确认；原客端和房间约束覆盖异步续作。 | ModeGEntryOwners 290 条生产外层/核心/codec/真实退款断言，ModeGCombat 33 组；错误新槽在付款前拒绝，过期快照已付时原船票/信物各退一次。 |
| CR-2026-10-13-033 | P1 / Fixed | E/F/Z 旧局个人收据可能丢失或写入新局/新合同；Zombie 世界成功快照提前标个人结清，且不同房主相同数字 run 覆盖旧钱包。按原房间、资产、局与原合同保留债务，E 每十杀原烟雾弹分别补发；Zombie 仅实际现金及合同完成后结清。 | E 84、F 108、Zombie 59 条生产执行边界，Campaign 原合同对象与接受版本冻结、真实观察及写失败重试；模式最新 10 项 guard+runtime 破坏转红/按字节恢复。 |
| CR-2026-10-13-034 | P1 / Fixed | E/F 共享给物函数在入包、合堆或落地已提交后异常，仍可能重复给物或销毁已交付物。复用实际库存交付事务，以物品归属、合堆差额与落地 agent 确认提交，只销毁未交付实例。 | ModeECoopEpoch 真实 helper 与库存事务覆盖通知、合堆、Drop、bubble 异常及工厂期间换资产；旧路径执行转红，恢复后绿。 |
| CR-2026-10-13-035 | P1 / Fixed（L2，当前候选待 L3） | 断开 COOP 或换房后旧客端实体、模式投影及异步工厂可能获得单机世界权限；旧 Arena 续作还会清除新付费入口。冻结原房间与角色，实体保留永久出生身份，旧任务失效并仅清理自己持有的入口；E/F 原会话门覆盖敌人、煤球及商人异步，恢复传送逐实体检查出生权限。 H 世界 owner 与客端投影误变单机已修；续审又确认 G 缓存可绑定新同 ID AI，H 旧投影可触发新 Core 押注准备，已修复。FX/AI 预测与变异已补精确 token，清临时保护时保留永久复制体身份。 | CoopAiPrediction 32 条与 5 组 guard/执行反向验证；模式生命周期、Arena 120、Random 762、Campaign 273、DragonKing 159 与 DragonSpawn 77 条，世界最后 10 组负例按字节恢复。 2026-10-15 实际 H TickCoop/回调门另复现 StopNetwork 后旧 world callback 仍有效；现已冻结房间/角色 owner，保留原押注与个人欠账。 FX/Prediction 54 条与 22 项守卫负例（其中 7 项实际生产双红）；MutatorCoop 89 条与 10 项当前双红/字节恢复；G 306、H 95、GCombat 36 条与 14 项守卫负例（9 项实际生产双红）。 |
未完成的实机人数、玩法和性能边界统一在独立验收报告标出。正常玩家存档未访问，所有实机只在新建隔离专用档执行。
[CR-2026-10-13-012/013 的完整闭环记录](archive/CODE_REVIEW_FINDINGS_2026-10.md)已按原字节归档；范围仅为跨平台守卫与离线工具修复。

来源：`CODE_REVIEW_FINDINGS.md`；归档区间 2026-10，原节正文保持逐字不变。
