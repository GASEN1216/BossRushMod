# CODE_REVIEW_FINDINGS.md — 已确认问题库

更早的完整记录见 `archive/`。

## 2026-12-08 近期六个提交复审（015–027，已修复）

范围为 89357e601..f94deb547，含 12 月 4 日至 8 日的六个提交。开始审查时工作区干净。本轮复核生产调用链和官方游戏行为，重点看 12 月 8 日合入后的边界场景。修复及复验证据见 [FIX_TRACKER.md](FIX_TRACKER.md) 的 015–027 条。

- **CR-2026-12-08-015 · P1 · COMPAT · L3。官方地图换层会关掉险境战规和 HUD。** RaidTiers/RaidTierRuntimeModule.cs:71 保留会话，WavesArena/Trials/ArenaTrials.cs:181 和 RaidTiers/RaidTierHud.cs:60 却把对象留在会卸载的子场景。在隔离游戏中从 J-Lab 第一层切到第二层，档位仍是 Ⅹ，战规对象和 HUD 均消失，血债从禁止回血变为允许。将战规和 HUD 交给整局存续的场景或会话管理，复验双向换层和撤离清理。
- **CR-2026-12-08-016 · P1 · COMPAT · L3。多选奖励先拿临时 NPC 会吞掉这张卡。** 涨满涌动后普通波有多次选卡。ZombieMode/ZombieModeRuntimeModule_RewardCatalogAndSelection.cs:989–994 在尚有选择时消耗次数并返回，临时 NPC 只在最后一选后生成。在真实进程放入普通波的两选状态，先选羽织，剩余次数从 2 减至 1，临时 NPC 仍为 0。应把已选 NPC 暂存至下一阶段交付，复验先选及末选。
- **CR-2026-12-08-017 · P2 · COMPAT · L3。离开百兽厅后脱困会回到已拆除的厅内。** Integration/BeastHollow/BeastHollowSession.cs:177–181 把角色送回基地，官方 PlayerPositionBackupManager 仍保留同场景的厅内记录。隔离实机在厅内自然记录一次，离厅后调用脱困的官方落点方法，角色回到距已拆厅内原位置 0.08 m 的坐标。隔离厅内的脱困记录或离厅时恢复进厅前的历史，复验两侧的脱困落点。
- **CR-2026-12-08-018 · P2 · COMPAT · L3。守塔、抢空投等战术波停止补怪。** ZombieMode/ZombieModeWaveObjectives.cs:158–161 把击杀目标设为 0，ZombieMode/ZombieModeRuntimeModule_WaveController.cs:518–525 把它当成击杀已达标，直接退出周期刷怪。真实进程注入守塔战斗态后补怪计时保持 0，歼敌对照从 0 增至 0.01 秒。只在歼敌波应用杀敌进度门控和末段降压，复验守塔及空投持续补怪。
- **CR-2026-12-08-019 · P2 · COMPAT · L1。固定自动重铸目标后，连洗继续扣费。** Integration/Reforge/ReforgeUIManager_AutoReforge.cs:65–67 仅清除已固定的目标，继续按任意未固定属性判停，余下每次重铸仍付费。固定当前目标时结束自动重铸，复验还有其它可重铸属性时账单立即停住。
- **CR-2026-12-08-020 · P2 · COMPAT · L1。天空岛 Ⅹ 档可付费绕过血债。** SkyIsland/SkyIslandServices.cs:341–346 眠苔先扣款再用 SetHealth 补满生命，血债只拦 AddHealth 等特定回血入口。在报价及结算前接入血债门控，分别复验常规档和 Ⅹ 档的生命、扣费与云蚋处理。
- **CR-2026-12-08-021 · P2 · COMPAT · L1。已生成的追猎小队无法跟过子场景。** RaidTiers/RaidTierTrialHost.cs:309–310 把追猎者交给旧子场景的启用节点。官方换层停用该节点，重新定位只改坐标且不补生成已占用的名额。转移仍活着的队员并保留阵亡记录，复验 Ⅶ 档用了传送后仍会被同一队追击。
- **CR-2026-12-08-022 · P2 · COMPAT · L1。追猎者击杀算进原版模板的计数。** RaidTiers/RaidTierTrialHost.cs:307–320 克隆 nameKey，只更改 GameObject 的名字。官方 CharacterMainControl.cs:1293–1295 按 preset.nameKey 记击杀，使用同一键的官方任务会认到这只追猎者。给追猎者独立本地化键，复验匹配官方任务的模板。
- **CR-2026-12-08-023 · P2 · COMPAT · L1。空精英匣超出上限时仍兑换星光。** ZombieMode/ZombieModeDropsAndPerformance.cs:470–475 把开箱前估值传给折算函数，函数遇到已拿空的箱子仍返回这个估值。第七个有效精英匣生成时，最旧的空箱可能再次发奖。只有库存确实不可读才考虑估值兜底，复验满箱、拿过一半的箱和空箱。
- **CR-2026-12-08-024 · P2 · COMPAT · L1。Ⅲ 档腐化契约卡面写错实战数值。** Localization/LocalizationInjector.cs:860–866 固定写入的中英文数值没有随 ZombieModeTuning 更新。卡面承诺奖励 ×2.10、敌人移速 +20%，实际为 ×2.00、+15%。中英文标签从调参表格式化，复验每个档位与下方动态明细一致。
- **CR-2026-12-08-025 · P2 · COMPAT · L1。零通货说明与临时叮当的交易不一致。** ZombieMode/ZombieModeRewardEffectsAndNpc.cs:413–416 仍给商店接净化点扣款，Integration/Reforge/ReforgeUIManager_Reforge.cs:458–464 的重铸也消耗实际可获得的净化点。明确两项服务是否继续使用净化点，统一支付入口和中英文 Wiki，复验商店及重铸的报价与扣款。
- **CR-2026-12-08-026 · P2 · COMPAT · L1。蚀日花冠按险境强化，尸体漏发险境追加掉落。** Patches/Combat/CharacterOnDeadPatch.cs:29–30 恢复它的官方击杀预设后提前返回，跳过第 42 行的险境追加。补接该 Boss 的通用险境奖励，复验专属奖励、官方模板击杀计数和高档位追加件同时正确。
- **CR-2026-12-08-027 · P2 · COMPAT · L3。小明误归图鉴的「其它」阵营。** Integration/Codex/CodexBossCatalog.cs:441–448 按立绘缓存第一个同名键判断阵营。真实进程取到玩家方的任务 NPC，实际岛上 Boss 的预设为 scav，图鉴归类为 Other。阵营用官方 Boss 名册或首领预设，复验同名任务 NPC、商人和首领并存时的分栏。

验证为正式版和 Dev 版隔离编译各 0 错误 0 警告，全量守卫 830/830，执行回归 177/177，Wiki 构建和 80 项导航检查通过。独立游戏副本另验证零号区距羽织 60 m 时用铃成功，羽织到达相距 2.60 m 的落点并启动冷却。尸潮用构造的局内状态调用生产入口，整局流程未跑。

## 2026-12-08 v2.7.5 工作区对照 12-07 定稿计划复核（COMPAT / SCHEMA+，001～014 与下列小项当日已修；L1/L2）

范围为 `b346a184` 之后的全部未提交改动，含 12-08 08:14–08:24 来源不明的尸潮第二轮改动。对照 12-07 定稿的五项计划：A 图鉴阵营、B 星阙两槽、C 护士铃、D 尸潮 D1–D7、E 每图险境档位。计划主体均已落地，险境 12 档数值逐格一致，星阙未发现问题。CR-2026-12-07-002～012 的修复逐项复核成立。验证：正式与 Dev 只编译均 0 错误 0 警告；全量守卫 829/829；全量执行回归 171 通过、6 失败，其中 2 个补游戏 DLL 环境变量后通过，另 4 个见 003；Wiki 构建与 80 项导航检查通过。未进游戏。

修复状态：owner 当日定「全部修」，002 的零通货 · 腐化是 owner 自己的方向，不回现金模式；001 按授权改为按比例补件、品质跟着原有掉落走，不另开经济数值。羁绊详情按 owner 要求不加按键，改成尸潮终端的页签。全部条目与下列小项的处理和验证见 `FIX_TRACKER.md` 2026-12-08 条。

- **CR-2026-12-08-001 · P1 · 经济。险境爆率做成每杀必加高品质随机件。** `RaidTiers/RaidTierLootRuntime.cs:54-81,132-139,161-165` 把「爆率 +N」当成每只敌人追加 ⌊N⌋ 件，小数部分按概率再加 1 件，上限 4。品质在下限到 8 之间均匀抽，候选来自全局 `BossRushQualityItemPool`，不是计划写的场景掉落池。官方箱子同样追加。Ⅻ 档每只小兵约 2.8 件 Q5–8。计划要求实装后再标定，属 §10 大改经济，需 owner 定口径。
- **CR-2026-12-08-002 · P1 · 范围。尸潮第二轮「零通货 · 腐化」改造不在计划内，台账无记录。**
  - `ZombieMode/ZombieModeCorruptionSystem.cs` 805 行整份新增。`ZombieModeCashInvestmentView.cs:620-622` 把入场投入写死为 0，D1 的投入 / 挣得分账成了死代码。
  - 终端改收征用令，回收改成熔炼。撤离现金与勋章最高 ×2.0（`ZombieModeRuntimeModule_Extraction.cs:326`、`ZombieModeMetaPersistence.cs:534`）。D7 的「开局净化点」「终端折扣」两项升级被改，`GetStarterPurificationBonus`、`GetTerminalDiscountMultiplier` 成了死代码。
  - Wiki 与 repowiki 的腐化、涌动、征用令、精英匣等多处数值与 `ZombieModeTuning.cs` 不一致，例如契约开局腐化：文档写 0/20/45/75，代码是 0/25/50/75。
  - 需 owner 决定保留哪一版，再补 FIX_TRACKER。
- **CR-2026-12-08-003 · P2 · 测试。四组执行回归被这批改动带坏。** 以下四组均编译失败：
  - AffixCombat：缺 `GetZombieModeExplosionScale`。
  - LegacyArenaEntry：缺 `NurseBellConfig`、`NurseBellUsage`、`NurseNpcRuntimeModule`。
  - ModuleOwnerCleanup：缺 `NurseNpcRuntimeModule._current`。
  - RuntimeOwnership：缺精英匣与 `RunId` 一组成员。

  12-07 台账写的「26 组回归通过」不含这四组。另外，D2–D7 与险境没有计划要求的新增执行回归，新守卫以字样匹配为主。
- **CR-2026-12-08-004 · P2。尸潮契约档位进图即清零。** 选档写进 `runState.InitialCorruptionPactTier`（`ZombieModeCashInvestmentView.cs:620`）。`BeginZombieModeRunShell` 随后调用 `ResetForNewRun`（`ZombieModeRuntimeModule.cs:517`、`ZombieModeModels.cs:910`），把它清零，只回填现金字段。开局 `ApplyInitialCorruptionPactForRunStart` 读到的是 0。
- **CR-2026-12-08-005 · P2。尸潮目标超时惩罚能致死。** `ZombieModeWaveObjectives.cs:233-242` 按「当前血量 − 1」给伤害封顶，但官方 `Health.Hurt` 之后还要乘物理元素系数。代价卡最多让这个系数 +100%（`ZombieModeRewardRuntimeModifiers.cs:79-88`），残血时超时会直接死亡，违背计划「超时不判负」。
- **CR-2026-12-08-006 · P2。险境切子场景会重建整局。** `RaidTierRuntimeModule.cs:67-74` 在 `MultiSceneCore.IsLoading` 时门控不通过，直接 `EndCurrentSession`，加载完再重新 `Begin`。结果是诅咒重抽、追猎再刷一批，「夜长梦多」计时与血债清零，玩家可借子场景重置压力。
- **CR-2026-12-08-007 · P2。险境 Ⅵ–Ⅹ 档首领的护卫顶掉了唯一词缀。** `RaidTierTrialHost.cs:176-182` 把最后一条词缀替换成护卫，而 Ⅵ–Ⅹ 档 `Affixes = 1`（`RaidTierConfig.cs:167`）。首领只剩护卫，没有和 Ⅲ 档「凶相」叠加。
- **CR-2026-12-08-008 · P2。险境尸体追加件不守自研图上限。** `RaidTierLootRuntime.cs:54-81` 不看地图品质上限（天空岛 6、潮闸镇水下箱 4），也不看天空岛单件 10 万的价值上限，岛上尸体能掉 Q7–8。
- **CR-2026-12-08-009 · P2。护士铃叫不来远处的羽织。** `NurseMovement.cs:42` 的跑动上限是 20 秒，按 4.5 m/s 算最远约 90 m。羽织在大图另一头或另一个子场景时摇铃失败。生成兜底只在图里没有她时才走（`NurseBellUsage.cs:85`）。
- **CR-2026-12-08-010 · P2。未婚玩家丢铃后补领不到。** 补领限定在基地（`NurseInteractable.cs:413-417`），而未婚羽织不在基地刷新。死亡丢铃、背包满时铃掉在她脚边没捡、第一次聊天发生在丧尸模式的临时羽织身上，这几种情况都拿不回来，但 Wiki 写可以回基地补领。这是计划本身的缺口。
- **CR-2026-12-08-011 · P3。一键熔炼不跳过手雷。** `ZombieModeRewardNpcServices.cs:529-532,713-746` 的跳过表里没有投掷物，爆破手的开局手雷会被熔掉。
- **CR-2026-12-08-012 · P3 · 版本与日志。** owner 2026-12-08 定：发版前不加版本号，下一版是 2.8.0，预计 12-16 发布。
  - 工作区已提前建好 v2.7.5：`WikiContent/*/changelog__v2_7_5.md`、`wiki-site/docs/**/changelog/v2.7.5.md`、`catalog.tsv` 与日志高亮条目，发布日期写 2026-12-07，RSS 也带上了 v2.7.5。
  - 日志篇幅超出样板：中文每条 72–176 字，英文每条 148–539 字符。
  - 措辞不合样板：用了「全面改造」「A* 可达性校验」，还写出了物品编号「500449」。
- **CR-2026-12-08-013 · P3 · 契约与知识库。**
  - 新存档键 `BossRush_RaidTiers_v1`、`BossRush_ZombieMode_Meta_v1` 未登记到 `docs/contracts.md` §3。
  - repowiki「鸭皇图鉴系统」没写阵营分栏，「沙暴冠军与星阙」没写两个宝石槽，违反 §4.13。
- **CR-2026-12-08-014 · P3 · 观感待看图。** 尸潮终端与 HUD 新增了 `DarkInkSurface` 等深色底，代码注释写「黑金水墨」。这可能与 12-03 起全项目改纸底、owner 否掉深底的口径冲突。

子代理还报了以下存疑与小项，修复时逐条核实，均已处理；计划外的百兽志地区栏保留，改为至多两行：

- **尸潮**
  - 爆破手雷自伤随加成一起放大（`ZombieModeClassCardsRuntime.cs:42-48`）。
  - 工兵、爆破手不掉弹药。
  - 安全区清场被计入猎杀进度。
  - 空投箱开着时可能被直接销毁。
  - 长按 Tab 可能与官方键位冲突。
  - 职业解锁只靠界面挡，入口不校验。
- **险境**
  - 开局自绘雨雪可能与官方天气叠成两层。
  - 巢穴主在创建成功前就被缩放。
  - 局外延迟队列会攒满 128 条后一直挂着。
  - `OnDead` 前缀里的 `PickSafeGeneralItemId` 在 try 外。
  - 追猎小队模板可能取到百兽志克隆。
  - 中立 NPC 没排除。
  - Wiki 写「Ⅷ 重厄双条」，与代码不符。
- **护士铃**
  - 挑战图也能用。
  - 对话打断时会报「没赶到」。
  - 在坡地上判距可能误判失败。
  - 说明与台词在讲机制。
  - ID 表写「高好感赠予」，实际第一次聊天就送。
- **图鉴与百兽志**
  - 新增了计划外的百兽志地区栏。
  - 阵营名在图鉴里又写了一份。
  - `BestiaryLairAct.cs:21-22` 的两个静态集合没有 `ResetStaticCaches`。

## 2026-12-07 近期提交与 v2.7.5 工作区审核

范围为 `9fb2e969..713ee264` 的 7 个提交，以及实际仓库当前 v2.7.5 工作区中的已跟踪和未跟踪改动。CR-002 至 CR-012 的修复已写入工作区。CR-001 已清理公开分支并提交 GitHub 支持工单，遗留对象待平台清理。修复和验证见 `FIX_TRACKER.md`。

- **CR-2026-12-07-001 · P1 · OPERATIONAL。公开分支发布了 15,560 条许愿台记录。** `713ee264` 把两份含玩家名和自由文本的导出以及反馈摘录推到公开 `main`，原始导出还包含平台记录 ID。证据为匿名仓库元数据、远端分支和聚合统计。定位 `.workbuddy-ai/tmp/wish_rows.json:5`。处理公开历史里的导出与摘录，忽略临时产物，只保留匿名汇总。复核历史和后续提交均无原始记录。
- **CR-2026-12-07-002 · P1 · COMPAT / SCHEMA+。活着撤离可能丢失险境最高档记录。** 切回基地的首个宿主更新可能早于主角重建和关卡就绪。此时 `RaidTierRuntimeModule.cs:65` 尝试记录后立即清掉地图和档位，主角未就绪时直接跳过，关卡未就绪时无法持久化。L1。由官方成功撤离事件按局记账，验证正常撤离、死亡回城、重复通知及重启读档。
- **CR-2026-12-07-003 · P1 · COMPAT。Ⅵ 档以上的首领亲卫会被登记成首领。** `RaidTierTrialHost.cs:429` 用原版首领预设创建词缀衍生单位，随后经 `RaidTierEnemyScaling.cs:165` 恢复首领身份。亲卫可以再召亲卫，死亡时也会优先走首领事件。风暴区目标的同预设亲卫还可能提前解锁岚潮。L1。给衍生单位独立身份，验证它只计入亲卫及对应死亡结算，击杀亲卫不计入原版首领进度。
- **CR-2026-12-07-004 · P1 · COMPAT。猎杀精英小队不会刷出目标。** `ZombieModeWaveObjectives.cs:453` 在目标类型赋值前启动协程，协程的首次检查在等待前直接退出。隔离执行得到生成 0 次、目标 0/2、清怪兜底为 0，只剩 110 秒超时出口。L1/L2。提交目标状态后再启动，并验证生成成功、空结果及退出时的回退和清理。
- **CR-2026-12-07-005 · P2 · COMPAT。Ⅸ 档超时加伤漏掉已在场的敌人。** `RaidTierEnemyScaling.cs:178` 只在首次缩放时读取超时层数。跨过第 5 分钟后，之前已经刷出的首领仍用旧伤害。L1。对所有存量敌人更新超时乘数，核对同一单位超时前后与新生成单位的差值。
- **CR-2026-12-07-006 · P2 · COMPAT。Ⅶ 档追猎生成失败后整局不补刷。** `RaidTierTrialHost.cs:221` 在尝试生成前永久置位。150 秒时缺少可用敌人预设或落点，之后换位置也不重试。L1。区分生成中与已生成，确认首次失败、换位置后成功、成功后无重复。
- **CR-2026-12-07-007 · P2 · COMPAT。Ⅹ 档可通过羽织治疗绕过血债。** 新铃在正常出击中可用，`Integration/NPCs/Nurse/NurseHealingService.cs:568` 付费后直接设置生命，绕过只挂在 `Health.AddHealth` 的血债限制。L1。在报价和扣费前应用血债规则，验证受伤时召唤羽织不会恢复生命或为未提供的治疗扣款。
- **CR-2026-12-07-008 · P2 · COMPAT。羽织寻路失败会报已抵达。** `Integration/NPCs/Nurse/NurseMovement.cs:406` 把无路径回调清除移动状态当作抵达，铃已进入 180 秒冷却，羽织仍留在原处。L1。区分寻路结果，在可达与不可达位置验证抵达提示、落点和重试。
- **CR-2026-12-07-009 · P2 · SCHEMA+。战死时会把未完成的波次写进最高纪录。** `ZombieModeMetaPersistence.cs:520` 用 `Combat` 判断扣掉当前波，正常死亡路径先切换成 `FailedExit`。隔离执行中首波未通关却登记最高第 1 波并发 1 枚勋章。L1/L2。用实际完成波数结算，覆盖战斗中阵亡、波间阵亡和成功撤离。
- **CR-2026-12-07-010 · P2 · COMPAT。破片扩爆不强化爆破手的原版手雷。** `ZombieMode/ZombieModeRewardTriggerEffects.cs:247` 的范围与伤害系数只供模组自建奖励爆炸使用，原版手雷用自己的参数直接调用爆炸管理器。L1。把加成接入玩家投掷的手雷或收窄卡面描述，验证选择前后的半径与伤害。
- **CR-2026-12-07-011 · P2 · COMPAT。百兽志满员时补猎物可能回收同一对里的猎手。** `Bestiary/BestiaryRaidScenes.cs:21` 腾位时未排除已选中的猎手，若它是第一个可回收成员，补刷仍会占用本局演出额度。L1。为已选成员保留名额，验证只缺猎物且当前满员的场景。
- **CR-2026-12-07-012 · P2 · COMPAT。货堆长虫的尾节近战会按头部位置判定。** `Bestiary/Lair/BestiaryLairAct.cs:63` 把尾节受击球挂在头部同一变换上，官方近战按碰撞体的变换位置计算角度和着点，可能漏判或掉错节。L1。以真实尾节位置判定，验证朝尾端挥砍与一刀触及多个部位的结算。

验证覆盖正式与 Dev 隔离真编译、829 项守卫、21 组执行回归、Wiki 构建、80 项导航检查及构建后链接检查。两个丧尸模式问题另用提取的生产方法及宿主替身复现。实机画面、完整过图及实机存档重启待验证。

## 2026-12-04 百兽厅与 Three.js v3 定稿的实机对照

基准为审核开始时游戏目录内的正式 DLL 与地景资源。对照定稿、原安装版、修复版的原图、坐标、采样方法和验证边界见[实机对照报告](docs/reports/reviews/BeastHall-Parity-20261204.html)。

| 编号 | 已证实的玩家可见差异 | 修复与证据 |
| --- | --- | --- |
| BH-V3-01 | 进厅时两只眼窝超出画面上边，营地没有表现出巨鸭头骨 | 调整官方进厅相机的视场、朝向与前看距离，两眼中心回到定稿位置。L3 |
| BH-V3-02 | 编组站与风暴室等区域偏亮，远景被蓝雾吞没；洞壁的投影贴图在尽头拉出亮边 | 百兽厅独立的分区曝光、雾和后期；外崖按世界坐标展开并恢复渐暗。150,513 个有效地面和洞壁三角面完整，另以同机位实拍量化明暗差。L2、L3 |
| BH-V3-03 | 黑影姿态、货堆长虫节数、部分已认识展品的装备与颜色偏离定稿 | 分别导出 89 种静止轮廓和已认识外观，保留原生角色和名牌。游戏同机位近拍逐只核对，几何逐角点验证。L2、L3 |
| BH-V3-04 | 记认灯发灰，菌盖和蛋窝缺少定稿里接近玩家时的反馈 | 调整晶体与光晕，拆分 46 组蘑菇，恢复距离响应；实测 0、88、89 三档灯数、眼睑与蛋窝摆动。L3 |
| BH-V3-05 | 厅内缺少定稿的环境声开关和按地点触发的录音 | 考古学家对话接入开关。游戏进程验证海浪、岛风、站铃、风铃与集齐归来的石磬；实体扬声器听感未采样。L3 |

更早记录见 `archive/`。2026-12-03 百兽志 CR-001～008（COMPAT）覆盖保存前归还、满包领取、装备借还、移动目标、地图与岚染取证、召唤、兽潮和中断报告。旧轮 26 项失败见[复核与复测表](docs/reports/bestiary-autonomous-2026-12-03.md)。随后实机 `20261203_005910_904` 的 28 个红项和两项缺样，逐组根因、修复与签收条件见[第七轮计划](docs/reports/reviews/百兽志第七轮修复与实机验收-2026-12-03.md)。

## 2026-12-03 丧尸 Boss、纸底界面与图鉴立绘审核（COMPAT，029～041 当日已修）

范围是提交 `a14b1206` 里的丧尸 Boss 重做、全项目纸底界面与鸭皇图鉴。L3 指在隔离副本里看过。

- **CR-2026-12-03-029 P1　图鉴里 16 只打过才出现的 Boss 没有立绘。** 已修（L3）。
- **CR-2026-12-03-030 P1　毒沼、毒云、突进的预警边缘开头看不见，毒云还要长一会才到真实半径。** 已修（L3）。
- **CR-2026-12-03-031 P2　远程丧尸当 Boss 时武器长在头上。** 已修（L3）。官方右手挂点就在头上，改用捏脸骨架的手部挂点。
- **CR-2026-12-03-032 P2　换脸放大了爆头判定。** 已修（L3，三种体型换脸前后一致）。
- **CR-2026-12-03-033 P2　大型丧尸做底子时体型多乘一次。** 已修（L3）。
- **CR-2026-12-03-034 P2　暂停、面板打开与拍照时招式特效照常走。** 已修（L1）。
- **CR-2026-12-03-035 P3　巨坦护身时误播砸地动作。** 已修（L1）。
- **CR-2026-12-03-036 P3　缺一个部件文件就丢掉名字与图标；护盾建不出时每帧重试。** 已修（L1）。
- **CR-2026-12-03-037 P3　第一次放毒沼时现读贴图卡一下。** 已修（L3，42 → 30 毫秒）。
- **CR-2026-12-03-038 P1　禁用的彩色按钮褪成浅粉，白字读不出。** 已修（L2，离线画面）。`BossRushUI.GetDisabledColor`。
- **CR-2026-12-03-039 P2　深色面板仍用浅纸的描边、按钮与字色，纸面上仍有给深底用的字色。** 已修（L2，离线画面；重铸台 L3）。描边与禁用色改按底色选。
- **CR-2026-12-03-040 P2　丧尸模式临时哥布林离开时，重铸界面没有清理，词缀面板叠进下一次重铸。** 已修（L3）。`ReforgeUIManager.CloseUI` 先退出重铸模式，监控器因此跳过清理。
- **CR-2026-12-03-041 P3　词缀页按钮上的「F」键帽被标签文字覆盖。** 已修（L3）。

## 2026-12-03 全项目代码审核

基于 `9fb2e969` 及当时的未提交和新增源码。正式编译清单有 1,621 个 C# 文件，按清单扫描，重点人工追踪玩家入口、跨模块调用、官方受击与库存实现、逐帧更新和场景加载。以下 10 项及 1 项局部复开均已修至 L1/L2（COMPAT），同一反例复验通过。[逐项反例、采样与实机步骤](tests/fixtures/AuditDecemberWorld/README.md)。

- **CR-2026-12-03-009 P1　阿稳寄存会解锁本存档的官方商品。** 已修（L1/L2）。寄存条目继续用自己的 forceUnlock，取消全局解锁写入。锁定物品在寄存可取，取件并还原经济快照后仍锁定；原有解锁保留。无法区分旧存档中的合法解锁和误解锁，未反写历史数据。 原审核定位见 `Integration/NPCs/Courier/StorageDepositLifecycle.cs:94`、同文件第 366、636 行及 `鸭科夫源码/TeamSoda.Duckov.Core/Duckov/Economy/EconomyManager.cs:349`。
- **CR-2026-12-03-010 P1　羽织的剧情可以走完而领不到对应实物。** 已修（L1/L2）。按已有剧情与领取键补领 3 级安神滴剂和 8 级平安护身符。创建前检查资源，投递前核对类型及占位标记，只在实收后销账。两个奖励资源缺失、入包与落地都失败、恢复后连续交谈和通知重入均有反例。 原审核定位见 `Integration/NPCs/Nurse/NurseNPCController.cs:507`、同文件第 548、622、642 行及 `Patches/ItemStatsSystem/ItemAssetsCollectionDynamicRegistrationPatch.cs:293`。

- **CR-2026-12-03-011 P2　血猎补位可越过安全距离。** 已修（L1/L2）。补位按导航修正后的水平距离优先选至少 50 米的可达点。首选 51 米不可达、2/80 米可达时，三个起始下标由 2/2/80 米变为 80/80/80 米；仅有 2 米点时仍可补位。 原审核定位见 `ModeF/ModeFRespawn.cs:948`、`Utilities/SpawnPositionHelper.cs:43`。
- **CR-2026-12-03-012 P2　丧尸工事补给在合堆通知异常时重复发放。** 已修（L1/L2）。工事补给按合堆前后实收量处置余量。8+1 在目标堆通知抛错时由包 9、地 1 改为包 9、地 0；8+3 由包 9、地 3 改为包 9、地 2。正常通知得到相同数量。 原审核定位见 `ZombieMode/ZombieModeRewardItemGrants.cs:150`、`ZombieMode/ZombieModeRewardNpcServices.cs:498`、`鸭科夫源码/ItemStatsSystem/Item.cs:1405`。
- **CR-2026-12-03-013 P2　甩锅许可证爆炸跳过受击器上的保护。** 已修（L1/L2）。爆炸沿命中的 DamageReceiver 结算，持有者优先走自身主受击器；同一 Health 去重。输入 160、四瓣完整时核心实收 44.8，破瓣后 160，受保护驾驶员为 0，普通目标与多碰撞体回归通过。 原审核定位见 `Integration/NewWeapons/PassTheBomb/PassTheBombRuntime.cs:295`、`Integration/EclipseBloom/EclipseBloomAbilityController.cs:140`、`鸭科夫源码/TeamSoda.Duckov.Core/DamageReceiver.cs:77`。
- **CR-2026-12-03-014 P2　玩家弹弓装木矢时的基础减速概率为 30%，说明为 50%。** 已修（L1/L2）。在 Projectile.Init 的玩家弹弓木矢分支取实际枪械 BuffChance。基础投射物概率从 0.30 恢复到 0.50，仍交给官方命中与抗性处理；敌人弹弓保持自己的减速入口。 原审核定位见 `Integration/Bestiary/BestiarySlingshot.cs:47`、同文件第 125 行及 `鸭科夫源码/TeamSoda.Duckov.Core/ItemAgent_Gun.cs:1505`。
- **CR-2026-12-03-015 P2　末班编组站同一帧反复构造整列车的车厢位置。** 已修（L1/L2）。同班次表按阶段、股道、编组、车头位置复用车厢姿态。固定四节车 4,000 次热读的本机同夹具分配 1,984,000 → 0 B，车尾校验和一致；停站导航独立持有数据。 原审核定位见 `LastShiftYard/LastShiftTimetable.cs:374`、`LastShiftYard/LastShiftTrains.cs:298`、`LastShiftYard/LastShiftEnemies.cs:886`。
- **CR-2026-12-03-016 P2　基地船点入口已经装好，兜底协程仍扫到上限。** 已修（L1/L2）。已有船点入口即结束扫描。启动 5 → 1 次、切图 10 → 1 次；船到第三次才出现时仍执行 3 次，最后均仅有 1 个入口。 原审核定位见 `UIAndSigns/UIAndSigns.cs:833`、`UIAndSigns/BossRushInteractionScan.cs:101`、`Integration/BossRushIntegration_StartAndScene.cs:431`。
- **CR-2026-12-03-017 P2　仓库区搭围栏时，同一模板被按摆放数量重复查找。** 已修（L1/L2）。按模板名及父前缀归并，找到全部模板即停，仍按配置顺序摆放。87 个 Transform 的夹具中名称读取 7,568 → 6 次，摆放 85 件、协程让出 29 次。 原审核定位见 `Integration/BossRushIntegrationRuntimeModule_MapObjects.cs:105`、同文件第 329 行。
- **CR-2026-12-03-018 P2　百兽志耗尽本轮完整寻路预算后仍做兜底查询。** 已修（L1/L2）。配置点已用完整寻路预算时跳过环上兜底，后续已验证点仍可用。同输入环上射线与导航各 2 → 0，完整寻路仍 1 次。配置点失败数仍 1，总不可达数 3 → 1，只计实际失败。 原审核定位见 `Bestiary/BestiaryRaid.cs:638`、同文件第 655、661 行及 `Bestiary/BestiaryRules.cs:133`。
- **CR-2026-12-02-015 P2 原局部复开　打包机器蛛继承了巢穴目标，胶带落地时却丢掉它。** 已修（L1/L2）。机器蛛护卫保留本次施法锁定的巢穴目标。原版敌人、登记成员、玩家同处胶带区时，每跳命中由 0/1/1 变为 1/1/1；锁定成员或玩家也只结算一次。 原审核定位见 `Bestiary/BestiaryEcologyAbilityEffects.cs:317`、`Bestiary/BestiaryEcologyAbilities.cs:489`、`Assets/Data/Bestiary.json:758`。

传统竞技场备战已在隔离 Dev 游戏的 Level_DemoChallenge_1 采样。修前 120 次原生查询，第二个角色在 +2.67 秒出现，开头两扫只隔 30 毫秒。去掉循环外首扫，保留半秒兜底；修后 35 次采样在 +2.42 秒捕获第二个角色。详见同节复验记录。

原审核时做过编译、守卫及 13 组离线回归。本次修复的 Windows 正式 / Dev 仅编译通过；18 组相关隔离回归、826/826 全量守卫通过。5 个改动过的守卫在旧行为或壳名误判反例上转红，逐字恢复后转绿。竞技场有隔离实机采样，其余 11 项保留游戏内验收。

## 2026-12-03 遗种巢改版审核（COMPAT，019～028 当日已修；L1/L2，标 L3 的在隔离副本实机看过）

范围是遗种巢当天全部未提交改动及捏脸 NPC 的走路组件。

- **CR-2026-12-03-019 P1　撤离回来崽不来迎，出来了的还会消失重来。** 已修（L3）。进基地装配建筑把巢的交互点关一次再开，欢迎逻辑误当成刚离开过。`PetNestBuilder_DataEventsAndRuntime.cs`、`PetNestDenScenes.cs`。
- **CR-2026-12-03-020 P2　崽顶着墙角、床头柜原地踏步，每趟约 15 秒再重来。** 已修（L3，同一组起点修前必现，修后 14 条路线全到）。官方走路组件离拐点 3 米就转，路线拉直后斜切进墙。`DuckNpcMovement.TurnAtCorners`。
- **CR-2026-12-03-021 P2　在家的崽头上挂着血条和 Boss 名字。** 已修（L3）。
- **CR-2026-12-03-022 P2　跟着你走的崽每 0.6 秒刹一下。** 已修（L3，速度由 1.2–4.4 变为 3.7–4.4）。重新寻路先清空了脚下的路线；婚后配偶同样受益。
- **CR-2026-12-03-023 P2　粘人的崽落脚点被挡时一直踏步；你停在墙角时它在 3 米外反复停跟。** 已修（L3，16 处落点全跟到，最慢 2.4 秒）。
- **CR-2026-12-03-024 P2　系统时间拨回后，派出去的崽和喂食冷却要多等几小时。** 已修（L2）。改版前就有。
- **CR-2026-12-03-025 P3　面板开着时崽到家，看不到带回了什么。** 已修（L3）。当场自动翻牌；翻牌卡上的长名字不再被截短。
- **CR-2026-12-03-026 P3　放生后的空背包反复封存失败；名字互为前缀的 Boss 漏记回忆。** 已修（L2）。
- **CR-2026-12-03-027 P3　窝边没落脚点时误把那只崽跳过；在家被误伤到 1 血不回满；结算一直失败时每秒整页重画。** 已修（L1）。
- **CR-2026-12-03-028 P3　文案新旧混用（放走 / 放生、心头好 / 点星星、chick / hatchling）与死亡时代的旧说法。** 已修（L2）。

验证：PetNest 守卫 25 条通过、窝边断言 31 处反向转红，正式与 Dev 编译 0 错误 0 警告，相关执行回归通过。`IntegrationThirdReviewFixes` 当时因丧尸模式在写的新文件编不过，用临时替身跑过 127 项。未部署。

## 2026-12-02 百兽志正常入口复核（COMPAT / SCHEMA+）

- CR-2026-12-02-011～015：按死亡顺序分配尸体额度、蓝图三件套、岚染选名、限定真竿介入、巢穴与敌群动作，当日已修 L1/L2。015 的打包机器蛛护卫结算于 12 月 3 日局部复开后已修至 L1/L2，见上节。
- CR-2026-12-02-016～019：地图线索与跨日、杂兵枪伤、测试槽恢复回执及下落误判、普通出击密度，已修 L1/L2。
- CR-2026-12-02-020：四家巢穴动作 2026-12-04 已修（L3，隔离副本逐只看过）。021～022：交战密集时醒着数越限、生成时估价偏离真箱取样，仍 OPEN。逐条位置、理由、回归和实机门见[定稿与入口报告](docs/reports/bestiary-autonomous-2026-12-02.md)。

## 2026-12-02 百兽志 F3 第五轮（COMPAT）

- 第三方第一人称控制器接管了渲染相机，原有演练却按俯视站位拍摄。农场拟态箱与现形两张原图都能看到准星附近的带牙箱形，构图与外观几乎相同，难以辨认前后状态。旧报告中 `PASS` 的状态断言不能证明截图包含同一主体。修复将渲染模式与拍摄对象纳入演练前置检查。
- 同三角面寻路时原始 ABPath 通常只返回一个节点中心，旧路径验收要求至少两个路点，跨大三角面也可能因末节点中心偏离目标被拒。已修正端点，隔离夹具覆盖单面、跨面拐点、隔墙、上下层和不可达终点。
- 浮石粉先在帧更新中限速，官方随后又加重力，再把速度提交给 ECM2 移动。旧实机读回 3.11 m/s 超过用例上界 3.10 m/s。已改到位移入口。
- 报告原先把第 299 步的空结果算作 SKIP，并给百兽志全快照展示仅手工写回天空岛剧情键的提示。现单列未判定并要求核对同一轮的自动恢复日志。其余第五轮红项及现场复核顺序见 `FIX_TRACKER.md`。

## 2026-12-02 血猎误清场与出征令护卫龙裔失联（COMPAT）

- 血猎接管后标准波次仍处于未启动状态。待机清场只识别 Mode E/G/H，可以继续删除新生成的敌人，血猎自检随即要求补位。旧代码在交接回归中确实再次进入清场。
- 出征令的护卫龙裔原先直接取全图随机点；存活但不可达或被停用的护卫不会触发死亡监听，也不会被标准波次的位置巡检发现。双龙皇夹具恢复旧选点后，护卫在本龙皇附近生成的断言失败。

- 血猎原先在提交首批生成后才重置回调和计数。首批若无成功登记，死亡和对象丢失两条补位入口都不会发生。首批现在等待可达落点，初始化与应急补位也有独立保护。出征令词缀工厂生成的大兴兴现登记实例归属，专项清场可区分同预设的原生角色。
- 血猎只按角色和 Health 是否存在、是否死亡判断要不要补位。官方停用子场景时，存活表可以全是失活角色。自检现在区分空表和活体全停用，后者恢复原实例。隔离用例覆盖场景加载、可达性与原血量。
- 官方 `Health.Hurt` 在子场景加载期间直接返回。旧联动先退出保护并停止巡检，当时收到的死亡回调或召唤超时可丢失龙皇死亡结算。出征令现保留请求到实际死亡，托管角色按所属对决交接。

上述路径已修复并通过隔离回归。玩家所报的第 49 波现场未复现，实机验收见同日 `FIX_TRACKER.md`。

## 2026-12-02 百兽志 F3 第三轮（COMPAT）

实机 `20261201_145540_627` 有 31 步在刷怪名额、27 步在特效粒子预算上失败。官方血条在切图无相机时异常，从调用栈和官方程序集可见迷雾注销在该回调之后。闪现用例有三份截图却按一份判缺图。天空岛套装 56 次触发缓降，仍记录到 3.15 m/s；官方 `Movement.UpdateMovement` 在执行位移前再次施加重力。代码与离线复验见同日 FIX_TRACKER，新游戏进程待验。

## 2026-12-02 修复与复验 031–040

对应 12 月 1 日全项目审核的四项 P1、六项 P2。沿用原有存档键。以下结果为 Windows 构建或隔离测试证据。

| 编号 | 已修改的行为 | 复验入口与观察结果 |
| --- | --- | --- |
| 031 | 运行器和各夹具仅对自己创建的临时目录写入路径标记。回收只接受路径吻合的标记，保留旧版未标记目录、人工基线和复制的标记。 | `RuntimeRegressionRunner` 在独立临时根中同时检查两个手工目录、两次运行和一个复制标记，只有旧的真实运行目录被移除。 |
| 032 | 日报、远征现金经共享转账方法回读到账结果，到账后的异常核销该笔欠款，未到账仍可续发。 | `ContentTransactions` 从领取、基地续发入口注入到账后异常，重复执行仍只增加一笔，余额和领取状态一并持久化。 |
| 033 | 交谈补发已看但未领的剧情礼物。沿用原领取键，确认交付后才标记；交付进行中屏蔽重入。 | `SkyIslandDelivery` 覆盖资源缺失、恢复后再聊、转移通知异常和重复对话，最终只交付应有的两件。 |
| 034 | 连锁和溅射保留碰撞体对应的受击器，按生命组件去重，次级伤害标成效果以防递归。 | `CombatAndSaleReceipts` 对比无盾和四花瓣核心，100 点次级输入分别结算为 100 和约 28，每个目标只经一次受击器。 |
| 035 | 末班编组站套装只在官方生命组件确认正伤害时记受击时间，卸下时退订。 | `BestiaryGearTraitsGuard` 检查穿脱接线及反例；`CombatAndSaleReceipts` 验证零伤害及正常伤害两条路径。 |
| 036 | 票根和余响绷带通过局内库存事务确认合堆、入包或落地，取得回执才记领取。 | `SkyIslandDelivery` 让背包满载，验证票根、绷带正常落地，第二次同局领取绷带没有生成新实例。 |
| 037 | 非弹药购买的保底搜货下限采用承诺品质，找不到时保留保底，允许普通购买。 | `ZombieModeRewardRuntime` 走商店实际购买入口，只有品质 4 时仍保留保底，下一次品质 6 交付时核销。 |
| 038 | 商店忙时停止批量出售，按每件商品与商店匹配官方成交事件，退出原界面时停止该轮交易。 | `CombatAndSaleReceipts` 验证忙碌、正常空返回、物品与店铺不匹配、成交后通知报错及正常 Mode E 出售。 |
| 039 | 默认部署核对 DLL 复制结果和文件内容，失败返回非零。`BOSSRUSH_COMPILE_ONLY=1` 为仅编译入口。 | 隔离 Windows 脚本在缺少 Mod 目标目录时实际复制失败并返回 1。百兽志模型部署直接用 .NET 流式计算 SHA-256，避免 PowerShell 子进程的模块路径影响核验。 |
| 040 | 补弹按局内库存归属验收。先填未满弹堆，余量入包或落脚边。重弹药之后的补堆失败仍承认已经交付的首堆。 | `SkyIslandDelivery` 验证一个空余堆叠位和三发落地余量。`ZombieModeAmmoSelection` 验证没有局内领取者、重弹补堆失败和正常配弹。 |

2026-12-02 最终复验。全量守卫 825/825 通过。177 组隔离回归通过 174 组，本轮直接覆盖修复项的夹具全部通过。`EclipseBloomParticles` 与 `FieldAdventureVisuals` 在 Unity 许可证 IPC 启动时退出（199），`TidegateExportOrigin` 在本机套接字操作处被 Windows 拒绝（10013）。这与修前基线的三组环境阻塞一致。

Windows 使用本机游戏程序集的拷贝，对包含并行改动的工作区快照进行了正式版、Dev 版真编译，两者均成功。审核基线叠加本次修复的正式产物另通过隔离部署，脚本退出 0，源和目标 DLL 的 SHA-256 一致（`E4476DA0E4250242032BF7D3565E5A093250F7882AF37BA477E0A3E335DD50E0`），另核对了 83 个资源包和 42 个模型的 52 个部件。实际游戏安装目录和玩家存档未用于此轮验证。

实机复验（L3 待采样）

- 满包进入末班编组站，按交互键取票根或余响绷带，观察脚下掉落和第二次交互。同一领取机会生成第二件即失败。
- 用电弧手枪或浮石投掷器打核心旁的敌人，对比花瓣完整与破除后的次级伤害。穿末班编组站套装分别测试驾驶员受保护和实际扣血，拒伤时出现受击加速即失败。
- 在 Mode F 分类商店点「一键卖出」，对照背包中实际移走的商品数量与屏幕通知。丧尸商店满包补弹时对照弹堆、地面余量、扣点和库存。

## 2026-12-01 全项目代码审核

审核基线为 `main@9fb2e9698` 加审核开始时的工作区改动。范围以项目的 54 个模块和编译清单内 1,610 个 C# 源文件为边界。全量执行守卫和隔离回归，再沿奖励入账、物品归属、战斗结算、商店和构建工具追查高风险入口。下表保留修前证据。2026-12-02，031–040 已完成代码修复，L2 回归及待实机项目见 FIX_TRACKER 同日「全项目审核 031–040」。L1 为生产入口与代码或程序集接线，L2 为隔离反例。本轮没有 L3 游戏进程证据。

### P1

| 编号、分类 | 触发条件与影响 | 证据与修复验收 |
| --- | --- | --- |
| CR-2026-12-01-031 · OPERATIONAL | 隔离回归的收尾清理按目录名猜测归属。在 `Build` 子目录中，同前缀、符合八字符规则且超过一小时的人工基线也可能被递归删除。 | L2。在独立临时根中放入人工目录 `custom/manual-baseline` 和 `custom/manual-snapshot`，调用生产清理函数，旧目录连同标记文件被删，新目录保留。见 `tools/run_runtime_regressions.py:145`、`tools/run_runtime_regressions.py:184`。清理时应核对由运行器写入的归属标记或清单，验收应同时覆盖人工目录保留和旧夹具目录回收。 |
| CR-2026-12-01-032 · COMPAT | 日报悬赏和宠物远征都直接调用官方入账接口。官方先改余额，再广播变更。监听器抛异常后，这两处保留待发状态，重新开日报或基地维护重试会给同一笔钱再入账。 | L2。隔离调用生产发奖方法，保留官方入账及通知顺序并令监听器抛错。同一笔 500 悬赏重试后余额增加 1,000，同一笔 300 远征增加 600。见 `Integration/DailyReport/DailyReportRewards.cs:143`、`PetNest/PetNestExpeditionService.cs:979`。复用 `Common/Infrastructure/BossRushMoneyTransfer.cs:25` 的余额核验，分别验证「已加钱后抛错」与「入账前失败」的重试结果。 |
| CR-2026-12-01-033 · COMPAT | 常驻鸭 NPC 剧情先写「已看」，再尝试发礼物。物品实例化失败后，「已领」仍为空，下一次交谈却按「已看」跳过剧情，晴禾、眠苔的 8 级剧情礼物由此失去正常补领入口。 | L2。令生产发奖逻辑的物品工厂抛错，得到 `seen=True, claimed=False, pendingNextChat=False`。见 `Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcStoryPlayer.cs:58`、同文件第 193、224 行及 `Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcInteractable.cs:467`。交谈时单独处理已看且欠发的奖励，覆盖首次创建失败、下一次补领和已领后再对话。 |
| CR-2026-12-01-034 · COMPAT | 电弧手枪的连锁和浮石投掷器的溅射选中次级目标时丢掉了命中的受击器，直接调用目标的 `Health.Hurt`。蚀日花冠等挂在受击器上的目标专属减伤因此失效。 | L2。用相同的 100 点次级输入及无甲宿主，四花瓣核心经受击器缩放后传入生命层约 28，生产次级伤害路径传入 100。见 `Integration/Bestiary/BestiaryWeaponTraits.cs:517`、同文件第 545、581、602 行及 `Integration/EclipseBloom/EclipseBloomAbilityController.cs:140`。保留选中的受击器，分别验证有盾和无盾次级目标，并确保每次只应用一次修正。 |

### P2

| 编号、分类 | 触发条件与影响 | 证据与修复验收 |
| --- | --- | --- |
| CR-2026-12-01-035 · COMPAT | 穿末班编组站受击加速套装时，敌人的伤害请求在官方决定是否接受前就刷新加速计时。官方保护中的载具驾驶员可以在此次伤害被拒绝时触发加速。 | L1。`Patches/Combat/ModeHFriendlyFireReceiverPatch.cs:36` 调入 `Integration/Bestiary/BestiaryWeaponTraits.cs:134`，随后 `Integration/Bestiary/BestiaryGearSetEffects.cs:208` 记时。官方驾驶员保护在 `鸭科夫源码/TeamSoda.Duckov.Core/DamageReceiver.cs:80` 才返回。验收覆盖受保护命中和一次正常受击，只允许后者刷新计时。 |
| CR-2026-12-01-036 · COMPAT | 末班编组站的票根和余响绷带在满包时已被官方放到地上，调用方只检查背包或装备，再次尝试丢弃同一物品。第二次失败后领取状态未记录，重复交互可再次生成。 | L2。在模拟满包和拾取物归属的宿主中执行生产发放分支。连续取两次票根，地上有两张，两次均返回失败。余响绷带同样出现两份，局内领取标记仍为空。见 `LastShiftYard/LastShiftStory.cs:387`、`LastShiftYard/LastShiftYuXiang.cs:349`、`鸭科夫源码/TeamSoda.Duckov.Core/ItemUtilities.cs:233`。应统一确认背包、合堆或落地结果，只落地一次，第二次交互不得增加物品。 |
| CR-2026-12-01-037 · COMPAT | 丧尸商人承诺的最低品质为 6，非弹药保底却按商品原有下限向下搜货。没有合格货时，低品质物品也会消耗保底。 | L2。商品池仅有品质 4 时，生产购买方法发出品质 4，返回成功并清除保底。仅有品质 6 的对照也成功。见 `ZombieMode/ZombieModeRewardEffectsAndNpc.cs:723` 和 `ZombieMode/ZombieModeRewardNpcServices.cs:271`、同文件第 285 行。低于承诺品质的交付不得核销保底。 |
| CR-2026-12-01-038 · COMPAT | Mode F 分类商店的一键卖出把官方异步方法正常结束当作成交。商店忙时该方法会正常返回且不卖物品，界面仍把这些物品计入已售数量。 | L1。核对本机官方程序集，`StockShop.<Sell>d__59.MoveNext` 的 Busy 分支转到成功完成，跳过物品移交和出售事件。Mod 在 `ModeE/ModeEMerchantSellAllUI.cs:379` 决定按钮可用，在同文件第 522、524 行等待调用后直接加一。开始前应检查 Busy，计数按每件物品的实际成交结果，验收对照忙碌和正常两种购买方状态。 |
| CR-2026-12-01-039 · OPERATIONAL | 正式构建脚本在 DLL 编译成功、复制到 Mod 目录失败时只输出警告，并跳过后续资源部署。调用方仍收到退出码 0，无法据此判断新版本是否安装。 | L2。以游戏 Managed 的拷贝作为隔离目标，令 Mod 目标目录缺失。正式版和 Dev 版均产出 DLL，均输出部署失败警告并返回 0。见 `compile_official.bat:1750`。为仅编译和请求部署分别定义成功条件，部署场景应核验目标 DLL，失败时让调用方收到失败状态。 |
| CR-2026-12-01-040 · COMPAT | 丧尸模式补弹指定禁止合堆且允许送仓。背包无空格、无可用装备槽，但有同型号未满弹堆时，整组弹药可被送往仓库或缓冲区，本局商店仍扣点并消耗库存。 | L1。`ZombieMode/ZombieModeRewardItemGrants.cs:636` 的参数使官方走 `鸭科夫源码/TeamSoda.Duckov.Core/ItemUtilities.cs:269` 的空格分支，失败后在同文件第 230 行送仓。`ZombieMode/ZombieModeRewardNpcServices.cs:158` 按发放返回值判定交易成功。验收应覆盖空位、仅有未满弹堆、背包完全装满三种状态，并核对玩家局内可取得的弹量与扣款。 |

### 本轮验证

- Windows 正式版、Dev 版均使用复制的本机游戏程序集完成真编译。两种产物的类级 Harmony 声明分别有 128/128、131/131 个能在当前目标程序集中唯一匹配；运行时安装尚待实机验证。
- 全量源码守卫 825/825 通过。176 组隔离回归通过 173 组。`EclipseBloomParticles` 和 `FieldAdventureVisuals` 在 Unity 许可证 IPC 启动处退出（199），`TidegateExportOrigin` 在创建本机测试套接字时被 Windows 拒绝（10013）。三组均未取得功能通过证据。
- 为保留工作区原有证据，全量隔离回归跳过了最后对真实 `Build` 的清理；清理函数另在临时目录执行。上述 L2 反例以生产代码和受控宿主验证具体分支，不读取玩家存档。

## 2026-12-01 百兽志 F3 实机跟进

| 已确认的问题 | 实机与代码证据 | 修复与复验 |
| --- | --- | --- |
| 演示对象可能在屏幕外 | 零号区草狼崽首刷在 55.3 米外，旧步骤据生成统计通过。 | 自然出生后检查模型投影和遮挡。演示定向刷怪采用屏内选点，非致死攻击和击倒先定位具体实例，见同日 FIX_TRACKER。 |
| 三个习性步骤分别空等约四分钟 | 旧轮次三个 `guide_timeout`，普通怪仍在生成；拾尸和捕猎还可读到前项累计数。 | 定向准备目标和同伴，用本步增量与具体实例的生产事件验结果。实机重新计时尚待采样。 |

## 2026-12-01 百兽志 F3 全自动验收复核

本轮审核 `f9adac45` 与工作区已有的「跑远收回」调整。下表保留修前证据。026–030 的代码、步骤表与反例已补齐，整轮 L3 待验。Dev 验收流程属 OPERATIONAL，manifest 增加可选字段属 SCHEMA+。最终验证为全量守卫 825/825、四组隔离回归通过、隔离 Windows Dev 和正式版真编译通过。新表为 52 段、400 步、99 行；修前统计留作对照。

| 编号 / 级别 | 触发条件与影响 | 证据 | 建议修复与复验 |
| --- | --- | --- | --- |
| CR-2026-12-01-026 · P1 | 必测项跳过仍可整轮通过。一步内只要有 PASS 且无 FAIL，其余 SKIP 就不影响该步。所有步骤都有记录、至少一步 PASS 且无红项时，整轮也可 PASS。 | L2，`DebugAndTools/F3GameplayValidationAutotestJudges.cs:912`、`:1145`。`tests/fixtures/F3AutotestJudges/ManifestCases.cs:186` 和 `:202` 的执行用例分别验证了这两种输入。 | 给百兽志区分必测断言与条件性跳过。对必测项构造同一步 PASS + SKIP、同一轮 PASS + SKIP，分别要求步骤与总评显示未验全。 |
| CR-2026-12-01-027 · P1 | 01c 的模样与血条进入「等人确认」就记录 PASS。普通截图步骤即使因为遮挡、编码或写盘失败没有图片，只要另有 PASS 也能变绿。外观错配、未判画面与已确认画面不能从通过数中分辨。 | L1，`Assets/Data/BestiaryAutotest.json:345`、`DebugAndTools/F3GameplayValidationAutotestBestiary.cs:670`、`DebugAndTools/F3GameplayValidationAutotestCapture.cs:146`。逐张检查缺图的特例只认 `BEST_AUTO_FXA_FX_`，见 `DebugAndTools/F3GameplayValidationAutotestBestiaryFxA.cs:166`。L2，`ManifestCases.cs:205` 验证只有截图也判步骤 PASS。 | 分别记录动作、必需图片是否落盘、画面是否有人确认。复验 01c 的落图待看和零张落盘两种结果，均不得显示外观已通过。 |
| CR-2026-12-01-028 · P1 | 测试台的成套项在启动时拒绝自己的测试台。「全部连测」最后的全部成套项也走这条路径。独立的「百兽志全自动验收」在测试台关闭时可以开跑。 | L1，`DebugAndTools/BestiaryTestBenchSegments.cs:299`、`:466` 把活动台传入；`DebugAndTools/F3GameplayValidationAutotestBestiary.cs:185` 装入所选段后调用普通入口，`:168` 发现同一个台就返回 false。`DebugAndTools/BestiaryTestBench.cs:181` 按宿主组件取台。 | 成套入口核对发起测试台的实例和归属，保留普通按钮的互斥。分别从独立按钮、打开的测试台成套按钮、全部连测最后一段开跑。 |
| CR-2026-12-01-029 · P2 | 03 只看本趟累计收回数大于零。先发生过因人数超限的收回，即使本次跑远没有收回目标，也可能通过。已有的远点搜索调整改善了走位，判据仍读同一计数。 | L1，`DebugAndTools/BestiaryTestGuideJudges.cs:279`、`Bestiary/BestiaryRaid.cs:347`、`:378`、`:882`。普通距离收回和超限收回都增加同一家族计数。 | 动作前登记未交战目标、距离与计数基线，核实目标因距离退出；加入「之前已收回一只，本次目标还在」反例。 |
| CR-2026-12-01-030 · P2 | 06 把「官方角色数至少三名」和离线刷怪守卫作为整行自动证据。清单还要求神秘商人可交易且中立、原版生物在场、击杀使官方任务进度增长；其中任何一项失效，三名无关角色仍能满足断言。02 的人数上限判据同样未覆盖清单里刷怪瞬间卡顿的判定。 | L1，`Assets/Data/GameplayCoverage.json:2482`、`Assets/Data/BestiaryAutotest.json:425`、`DebugAndTools/F3GameplayValidationAutotestBestiary.cs:571`。02 的判据见 `DebugAndTools/BestiaryTestGuideJudges.cs:262`。 | 拆分每条预期和证据。商人、交易与任务需要独立观测或显式待验；性能分别报告人数预算与刷怪前后帧耗。用商人缺席但仍有三名官方角色的样本复验。 |

覆盖核对：步骤表与玩法清单的 98 个百兽志编号完全对应。52 段 375 步，249 步标自动、126 步标截图。清单行分为自动 62、截图 32、人工 4。逐家族 `ability:<id>` 覆盖六张官方图 60/60、三张 Mod 图 3/27。两种跨图家族另有专项。三张 Mod 图有首刷来源、巢穴等专项，按群系通过不能证明同图每个家族都放过招。钓鱼专项调用 `BeforeOfficialSpawn` 与 `DevWait`，真实持竿抛收留给第 98 项。

验证：18 个百兽志守卫、共用 F3 编排守卫及 BestiaryRules、BestiaryItems、F3AutotestJudges 三组隔离回归通过。既有 L3 报告 `20261201_100312_211` 录到四个基地步骤、零号区进图和首刷 PASS；Player.log 下一条是 `BEST_AUTO_GZ_RECALL begin`。复核时 manifest 为 RUNNING，未见整轮结束与回档结果。该记录无法验证工作区的远点搜索调整。

## 2026-12-01 鸭科夫百兽志全链路审核

**整改状态：001–025 已修复，L3 实机待验。** 原审核确认 1 项 P0、8 项 P1、16 项 P2。玩家侧改动属 COMPAT，Dev 恢复快照向后兼容扩展属 SCHEMA+，验收与资源部署属 OPERATIONAL。历史触发条件及当时的源码位置保留在下表，修复结果见末列。

审核从 `main` 的 `c8abb5fa` 开始，纳入同一工作区随后到达的 `4791bd56`，后者增加了测试台跨图、巢穴传送与包抄测试。6 位 GPT-6.2 Sol（xhigh）子代理分查运行时与生态、存档图鉴、装备配方、世界事件、特殊机制及表现验收，主审交叉核对生产调用、官方代码和离线结果。覆盖九群系 89 家族、19 种小动物、物品与战斗接线、存档与奖励、F3 与资源交付。

### 阻断与主要缺陷

| 编号 / 级别 | 触发条件与影响 | 生产证据 | 修复与复验 |
| --- | --- | --- | --- |
| CR-2026-12-01-001 · P0 | **偷窃失物重复合堆可卡死死亡或撤离结算**。小偷掉落一堆普通材料，玩家捡回同一实例，堆未满且没有可插槽。在下一次失物 Tick 前阵亡或撤离，账目仍为 Ground。ReturnAll 再把它交给背包，官方 AddAndMerge 选中这堆本身，Combine 遇自身直接返回，while 的数量永不减少。 | `Bestiary/Mechanics/BestiaryLostItems.cs:182`；同文件 206、290。官方 ItemUtilities.cs:157、164、169、218 和 Item.cs:1375。 | **已修复。** 归还先核实实例归属与实际到账，再关账。部分合堆抛错时只重试剩余数量；同帧拾回、满包、重入及部分合堆均有隔离回归。 |
| CR-2026-12-01-002 · P1 | **赤月钓鱼先扣饵，风痕失败也用掉本趟名额**。赤月普通饵把异步刷怪请求获准当作成功，当场扣一份。通用刷怪在 await 后仍会拒收 25 米内的岸边落点，收图或身体挂载失败也会销毁实体。风痕同样用发起次数关掉本趟后续尝试。 | `Bestiary/Fishing/BestiaryFishing.cs:169、193`；`Bestiary/Events/BestiaryRaidEvents.cs:319`；`Bestiary/BestiaryRaid.cs:694`；`Bestiary/StormSurge/BestiaryRaidWindscar.cs:64` | **已修复。** 以实际留场回调结算一份饵或一个风痕名额；普通赤月鱼允许近岸。并发咬钩、回调重复、饵被销毁、换槽和跨场景各走对应取消路径。 |
| CR-2026-12-01-003 · P1 | **图鉴「已见掉落」缺少写入端**。正常掉落只创建堆叠并播特效，拾取监听只记配方材料。家族详情从 SeenDrops 取数，RecordSeenDrop 门面在生产代码里没有调用方。新档拿过材料、蓝图也一直显示未见。 | `Integration/Bestiary/BestiaryDrops.cs:79`；`Bestiary/Save/BestiaryLedger.cs:247`；`Integration/Codex/CodexView_Bestiary.cs:511` | **已修复。** 物品实际交付后按家族登记 SeenDrops；兼容头击、岚染和旧档，失败投递不记。已测试去重和读档恢复。 |
| CR-2026-12-01-004 · P1 | **一次性旗帜可能永久漏发**。先把家族记为已发，再发实物。在基地可以先 SaveFile(false)，此处不采集背包资产。若实物尚未交付进程即退出，或交付抛错，标记阻止下次补发。 | `Bestiary/Banner/BestiaryBanners.cs:150、157、174`；`Bestiary/Save/BestiaryLedger.cs:365、382`；`Common/Lifecycle/BossRushSaveCoordinatorEngine.cs:284` | **已修复。** 出击达标即时点亮效果。基地核实背包、仓库或缓冲收据后，同批保存实物与一次性标记。失败可重试，同步换槽不污染另一槽。 |
| CR-2026-12-01-005 · P1 | **岚潮强化的官方 Boss 没有岚晶补偿**。官方 Boss 走生命 ×30、经验 ×2 的加强路径。死亡时风暴区翻转 Boss 走翻转判断，其余走明确排除 isBoss 的杂兵分支。地图版专属结算又要求 Mod 标记。官方 Boss 岚晶公式没有生产调用。 | `Bestiary/StormSurge/StormSurgeBuff.cs:79、120`；`Bestiary/StormSurge/StormSurgeRuntime.cs:183、200`；`Integration/Bestiary/BestiaryDropRules.cs:207`；WikiContent/zh/system__storm_surge.md。 | **已修复。** 仅已实际加强并在本局死亡的官方 Boss 结算一次。原生战利品按实际装备和背包中允许进尸体箱的物品计价，沿用现有岚晶公式。 |
| CR-2026-12-01-006 · P1 | **岚潮地图 Boss 的多种主动技绕过加强与单击保护**。倍率仅在 DamageReceiver.Hurt 前缀生效。龙皇冲撞和灵矛直接调用 Health.Hurt；女巫鬼影连段填了武器 TypeID，噬风风眼爆炸标成效果伤害，均被过滤。F3 用合成参数直调倍率函数，覆盖不到这些路径。 | `Bestiary/BossEncounters/StormSurgeMapBuff.cs:166`；`Patches/Combat/ModeHFriendlyFireReceiverPatch.cs:34`；`Integration/DragonKing/DragonKingAbilityController_ProjectileAndMovement.cs:138`；`Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs:441`；`SkyIsland/SkyIslandStormBoss.cs:267` | **已修复。** 冲撞、灵矛、鬼影和风眼等生产伤害入口接入单击保护及加强倍率；官方爆炸只在本次同步结算中识别。 |
| CR-2026-12-01-007 · P1 | **锈钉霰弹枪两版基础持续伤害约为标称的六分之一**。配表先按 6 颗弹丸分摊，将所得值写入官方 Damage，官方发射时再除 ShotCount。生产配表＋官方分摊的离线算例得到普通版 500285 为 11.6667（目标 70），岚染版 500312 为 16.6667（目标 100）。按所有弹丸命中、无额外乘区计算。 | `Integration/Bestiary/BestiaryItemCatalog.cs:258、294`；`Integration/Bestiary/BestiaryItems.cs:282、291`；官方 ItemAgent_Gun.cs:1451。 | **已修复。** 按官方每发再分摊到弹丸的规则修正两版霰弹枪。执行回归覆盖全弹命中理论基础伤害；实战还受护甲、命中数和弹种影响。 |
| CR-2026-12-01-008 · P1 | **最后一个刷怪名额可被普通刷怪、风痕和钓鱼重复使用**。每秒 Tick 填一次 census.InFlight 与活跃数。发起或结束 Spawn 更新实际 inFlight/live。风痕在下轮清点前读旧 census，钓鱼也能在帧间读它。剩一格时可放行第二只，前一只尚在创建时也可同时在途。 | `Bestiary/BestiaryRaid.cs:216、678、711`；`Bestiary/BestiaryRuntimeModule.cs:164`；`Bestiary/StormSurge/BestiaryRaidWindscar.cs:46`；`Bestiary/Events/BestiaryRaidEvents.cs:312` | **已修复。** 各入口在申请名额和异步角色返回时均查当前人数、在途数、关卡及子场景；过期或超限的角色退场。 |
| CR-2026-12-01-009 · P1 | **Dev 全自动回滚可遗漏测试档账本与强制 Boss 状态**。P1 的账本恢复发生在后续击杀之前。P10 的还原依赖表中 p10_restore 指令；手动取消、致命错误或阶段超时可以跳过该指令。最终恢复核对的是天空岛剧情、物品与环境，可报告还原成功，同时留下击杀、每日奖励记录或 DevForceHome。 | `Assets/Data/BestiaryAutotest.json:2476、3711、3931`；`DebugAndTools/F3GameplayValidationAutotestBestiary.cs:209、297`；`DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs:474` | **已修复。** 专用测试槽的恢复快照覆盖两份百兽志原始存档与测试物品基线；退出时恢复本轮临时覆盖，取消与故障恢复使用同一条核对路径。 |

### 其余已确认问题

| 编号 / 级别 | 触发条件与影响 | 生产证据 | 修复与复验 |
| --- | --- | --- | --- |
| CR-2026-12-01-010 · P2 | **胶带、诱饵、号角在读条中条件改变时空耗**。胶带开始后走出 6 米、稀客在诱饵读条中生成、黎明自然兽潮抢先开始，都会使完成时的 CanBeUsed 为假。官方跳过行为后仍无条件扣栈。 | `Bestiary/Mechanics/BestiarySealingTapeUsage.cs:37`；`Bestiary/Consumables/BestiaryConsumableUsage.cs:36`；`Bestiary/Events/BestiaryBeastTideHornUsage.cs:45`；官方 UsageUtilities.cs:52、CA_UseItem.cs:123。 | **已修复。** 14 种耗材在官方读条结束处重新核对并执行，效果成功才扣件。执行回归覆盖条件变化、最后一件及普通食物原流程。 |
| CR-2026-12-01-011 · P2 | **站在兽潮来向图钉处，后续批次停止**。旧锚点在同场景且离玩家不超过 90 米就保留。刷怪只在锚点旁 2.5–5 米找点，还要求离玩家至少 25 米。站在图钉处时没有合法候选，持续返回挡住普通环带刷怪，直到玩家走开。 | `Bestiary/Events/BestiaryRaidEvents.cs:339、355`；`Bestiary/BestiaryRaid.cs:241、489` | **已修复。** 原来向点离玩家过近或找不到可达刷点时改选锚点。有效刷点确认前保留本批进度。 |
| CR-2026-12-01-012 · P2 | **标本鸭的蛋会等待玩家接近才孵化**。J-Lab 标本鸭同时带罐中伏击与下蛋。蛋复用同一家族，出生先进入潜伏；未孵蛋的十秒计时检查位于跳过潜伏成员的分支。玩家留在唤醒半径外可一直等不到孵化。 | `Assets/Data/Bestiary.json:309`；`Bestiary/BestiaryEcologyAbilities.cs:114`；`Bestiary/BestiaryEcology.cs:183`；`Bestiary/Mechanics/BestiaryEcologyMechanics.cs:415` | **已修复。** 孵化按独立的到期时间处理；蛋未孵时不继承伏击门槛，孵出后再初始化家族行为。 |
| CR-2026-12-01-013 · P2 | **招式击杀另一只怪时，可能覆盖它刚排入的亡语**。ResolveCast 在同步伤害前先标槽可用。官方死亡回调可马上分配同一格，外层随后 ClearCast 清掉新招式；当前帧的计数回填还可能漏掉已遍历过的格。J-Lab 清扫机器蛛攻击带自爆的漏电变异体即可形成该调用顺序。 | `Bestiary/BestiaryEcologyAbilities.cs:425、455、480、786`；`Bestiary/BestiaryEcologyAbilityEffects.cs:55`；`Bestiary/BestiaryEcology.cs:306` | **已修复。** 结算中保留当前招式槽直到回调结束。同步击杀生成的亡语能另占槽位，随后正常执行。 |
| CR-2026-12-01-014 · P2 | **正面减伤与全向盾漏掉敌对家族主动招式**。搬运工和收容队长的减伤登记在 DamageReceiver 链；家族招式直接走 Health.Hurt。盾已生效时，同一方向的主动技与普通命中遵循不同防护规则。 | `Bestiary/BestiaryEcologyAbilityEffects.cs:63、82、221`；`Utilities/ReceiverDamageScaling.cs:31`；`Patches/Combat/ModeHFriendlyFireReceiverPatch.cs:22` | **已修复。** 直接造成伤害的主动招式接入共享受击减伤；保留正面及全向盾的原有条件，并避免旗帜重复乘算。 |
| CR-2026-12-01-015 · P2 | **弹丸命中前换普通枪会丢失百兽武器特性**。官方弹丸在发射时记录武器 TypeID，到命中时仍携带它。共享受击入口先查当前手持缓存；换成普通枪或空手、没有在场标记或受击套装时会跳过特性。 | `Patches/Combat/ModeHFriendlyFireReceiverPatch.cs:35`；`Integration/Bestiary/BestiaryWeaponTraits.cs:97、144、224`；官方 ItemAgent_Gun.cs:1501、Projectile.cs:319。 | **已修复。** 用弹丸记录的发射武器 TypeID 判定百兽志效果；命中前换枪不改变已经发射的弹丸。 |
| CR-2026-12-01-016 · P2 | **固定巢穴和遭遇图钉随子场景卸载后不能重建**。图钉新对象留在创建时的活动场景。卸载后内部列表移除对象，但巢穴仍持非零编号，只尝试改样式；遭遇仍持 pinned=true。重新进该子场景，标记不再出现。 | `Bestiary/Lair/BestiaryMapPins.cs:134、168`；`Bestiary/Lair/BestiaryLairs.cs:137`；`Bestiary/BossEncounters/BestiaryBossEncounters.cs:115`；官方 SimplePointOfInterest.cs:211。 | **已修复。** 固定巢穴和遭遇图钉归关卡主场景管理；持有者检测失效句柄后可重新挂载。 |
| CR-2026-12-01-017 · P2 | **损坏或缺失身体资源会让同一巢穴反复创建和销毁角色**。玩家在有效触发带内时，巢穴优先分支占用本秒。身体挂载失败后角色销毁且在途状态复位，下一秒重新命中同一巢穴。其后顺序的普通刷怪和事件可一直排不到。正式脚本对身体目录缺失或复制失败也不强制失败。当前工作树资源存在。 | `Bestiary/BestiaryRaid.cs:238、707、751`；`Bestiary/Lair/BestiaryLairs.cs:143、187`；compile_official.bat:1855。 | **已修复。** 巢穴占用角色名额前预检身体；确定性损坏本趟停刷该首领，暂时失败退避 10 秒。部署按清单核对每块的目标 SHA-256。 |
| CR-2026-12-01-018 · P2 | **中途卸载 Mod 会留下失去 AI 的活巢穴主**。卸载时有意保留现存活怪。巢穴主生成时已停官方 AI，清理只撤自制身体与移动，原模型恢复，但追击和攻击的控制器未恢复。 | `Bestiary/BestiaryRuntimeModule.cs:278`；`Bestiary/BestiaryRaid.cs:986`；`Bestiary/Lair/BestiaryLairs.cs:187、304`；`Integration/EclipseBloom/EclipseBloomBoss.cs:121` | **已修复。** 卸载时直接收回尚活且由本模块驱动的巢穴主；不走死亡结算，普通官方 AI 敌人沿用原清理规则。 |
| CR-2026-12-01-019 · P2 | **发布表字段错型可静默关闭全部小动物**。用当前 89 家族、19 种小动物的真实发布表作输入，只将 critters 改为对象或 null。生产解析器两次均返回成功、89 家族和 0 小动物，运行时不会走内置兜底。 | `Bestiary/Critters/BestiaryCritterCatalog.cs:75、110`；`Common/Data/BossRushJsonValue.cs:313`；`Bestiary/BestiaryData.cs:42` | **已修复。** 校验 biomes、families、critters 顶层数组及必需数据。真实发布表的缺键、错型和空数组均进入完整内置兜底。 |
| CR-2026-12-01-020 · P2 | **账本有写屏障时地图 Boss 专属物可同日重复发放**。无法读取当日事实时按未发处理，送出后忽略 RecordMapBossReward 失败。对龙裔、龙皇等必出专属的地图 Boss，下一次又按首次结算。 | `Bestiary/BossEncounters/BestiaryMapBossLoot.cs:75`；`Bestiary/Save/BestiaryLedger.cs:314、324、357` | **已修复。** 专属物先核资源与实际投递，再按原槽账本确认日限；写屏障或同帧换槽时撤回实物并走补偿，成功领取后保留限额。 |
| CR-2026-12-01-021 · P2 | **巢穴主重招的地面留痕全程透明**。重击创建透明场特效后在同一调用立即 Retire，首次负责上色的 Update 未运行，淡出只会在初始零透明度上乘系数。 | `Bestiary/BestiaryHitFeel.cs:163`；`Bestiary/Fx/BestiaryHitFx.cs:101`；`Bestiary/Fx/BestiaryFxField.cs:408、439`；`WavesArena/Trials/ArenaTrialsFx.cs:436` | **已修复。** 重击墨迹创建当帧先写墨面与边缘透明度，再启动原有退场淡化。最终可见性留给实机。 |
| CR-2026-12-01-022 · P2 | **多项 F3 绿灯无法证明正在测的目标成功**。测试台用全出击同类招式/机制计数；「看计数与掉落」只核倒下数。FX-A 用整屏两帧的差异，移动或天气也能满足。图鉴探针按候选条目计数；日报探针只读事实门面且要求翻转日仍是今天，恰逢换期会误报。 | `DebugAndTools/BestiaryTestBenchCases.cs:249、287、327`；`DebugAndTools/F3GameplayValidationAutotestBestiaryFxA.cs:126`；`Integration/Codex/CodexView_Bestiary.cs:750`；`DebugAndTools/F3GameplayValidationAutotestBestiaryZ.cs:36` | **已修复。** F3 判据改查指定实例、实际掉落或界面。日报验收复用只读渲染；缺 FX 截图的步骤跳过，截图观感由人工核对。 |
| CR-2026-12-01-023 · P2 | **F3 关闭测试台可提前结束自然赤月夜**。点「开」时登记收尾动作；执行时重新获取当前 Raid，未保存原出击或原事件状态。在已经自然赤月时点开再关闭，或跨图后关闭，都可能关掉测试台未开启的事件。 | `DebugAndTools/BestiaryTestBenchCases.cs:530、541`；`Bestiary/Events/BestiaryRaidEvents.cs:502、615` | **已修复。** 调试赤月记录发起者和所属出击；关台只撤本次测试持有的状态，保留自然赤月。 |
| CR-2026-12-01-024 · P2 | **浮石投掷器说明承诺落地爆炸，实际须直接命中角色**。普通与岚染说明都写落地炸开。运行时先要从受击器拿到角色才排入 Burst；对着敌人脚边普通地面或墙开火不会触发这项百兽志溅射。 | `Integration/Bestiary/BestiaryItemCatalogText.cs:362、470`；`Integration/Bestiary/BestiaryWeaponTraits.cs:134、318、522` | **已修复。** 普通与岚染浮石投掷器的中英文说明均改为直接命中敌人后溅射，保持现有伤害触发方式。 |
| CR-2026-12-01-025 · P2 | **Dev 测试台跨图时，未结失物可能晚于角色快照返还**。测试台在出击中调用非撤离路径 LoadBaseScene，目标基地会保存角色。已安装游戏程序集的场景加载顺序为先 NotifySaveBeforeLoadScene，再派发失物所订的 onStartedLoadingScene。此时物品仍挂在失物账，返还可能赶不上该次快照。正常撤离另有更早的 OnEvacuated。 | `DebugAndTools/BestiaryTestBenchTravel.cs:78`；`Bestiary/Mechanics/BestiaryLostItems.cs:350`；官方 SceneLoader.LoadScene 状态机 IL_0130、IL_014F。 | **已修复。** 跨图前确认全部失物已归还，未确认则留在原图。回基地等待官方保存与拉图完成，失败中止。 |

### 修复前的审核证据（本轮修复验证另见 FIX_TRACKER 同日条目）

- L1：查玩家入口、生产调用、官方反编译源。001 还核了安装程序集的合堆分支及拾取时的对象身份。静态路径足以证明循环可达，未尝试在真实存档触发卡死。
- L2：`python tools/run_guards.py --filter Bestiary` 18/18、`--filter StormSurge` 2/2、`--filter OfficialCompileList` 1/1；跨图变更后单独补跑 BestiaryTestGuideGuard 通过（已包含在 18 项中）。BestiaryRules、BestiaryItems、F3AutotestJudges、F3ValidationExecution 四组隔离回归全部通过。007 与 019 另用生产配表和生产解析器做了独立算例。其余条目按 L1 定级，F3 源码审查不计入实机。
- 编译：真实 Windows、官方 Managed 副本、工坊 Harmony、原 `compile_official.bat`，隔离正式及 Dev 双构建均成功。正式 DLL SHA-256 `9D3B5ADE10C04D0D67868D4DE562F4572E20956B4AE4CF92AF8AF8AD1295C992`，Dev `00D6902A09AC0AD08FAB5AE5E5C9359216D52F609C0A3174ED30A5112E0AA19C`。隔离目录未设游戏 Mod 安装目标，脚本末尾有复制告警；本次验证的是编译。未部署，未启动游戏，未读写玩家存档。
- 资源离线检查：本工作树 52 个 BRCM 的格式、索引和 DXT1 数据长度自洽；本地装备包哈希与清单吻合。图集有 20 个特效精灵，立绘包中 89 张家族本体、19 张小动物、78 张需要的岚染图均可按名找到。材质表现、碰撞、可见性与帧时间尚无本轮 L3 证据。
- 反证：正常换槽在官方事件与读写槽位烙印上均有保护，未确认串档；耐久初始化没有查到在正常读档后给实例修满的调用；高级工作台从登记到官方解锁查询的入口存在。上述结论均未延伸为读档、制作全程实机通过。

### 待核的玩法口径与 L3 验收

- 名册的尸体箱按前 12/15/18 次有效死亡分配，材料和蓝图随箱；实际在生成时占额度，特殊物品直接落地。地图版龙裔等在生成成功时就消费本趟名额；若玩家离开并卸载其子场景，未击杀的实例亦可消失。两处代码均有明确的现行处理，留给 owner 核对玩法口径，未把这两项算进上述数量。
- Dev 测试台的可写操作要求当前槽带有专用测试档标记。跨图使用官方“点击继续”，面板等待目标就绪；同编号恢复备份也会作废原会话。
- L3 使用专用测试槽按以下编号复验。具体地图可从 Dev 版 F3 的百兽志测试台进入。本轮尚无修复后实机截图或报告。
  1. **BR-01 失物**。让小偷偷走一堆未满的普通材料，在无其它同类堆时捡回；在同一次失物轮询前触发阵亡，另外测正常撤离。主线程须继续推进，遗体或背包物品总量恰为原数。
  2. **BR-02 奖励与图鉴**。在基地补发一面达标旗，测背包有位与满包，再重载测试槽。每个档案只得一面。出击击杀必掉材料家族，回基地打开鸭皇图鉴 → 百兽志 → 该家族，须出现材料，另一槽不应继承。
  3. **BR-03 特殊刷怪**。在赤月夜近岸钓普通饵，记录饵数、实体和是否留场；在仅剩一格时交错普通刷怪与风痕。失败不得消耗或占用本趟机会，成功生成数不得超过上限。
  4. **BR-04 战斗与事件**。同弹种比较两版锈钉霰弹枪全弹命中；岚潮前后对比龙皇冲撞与官方 Boss 岚晶掉落；两批兽潮之间走到来向图钉，确认能继续至 24 只。
  5. **BR-05 验收恢复**。记录专用槽账本，在 P10 强制头目在家后取消 F3 全自动，再完整跑一次。比较前后账本、奖励日、覆盖开关与下一趟出击；同时打开真实日报、NPC 对话和图鉴核对界面。

## 2026-11-29 鸭科夫百兽志打样审查（分支 bestiary；B01–B13 Fixed L1/L2；隔离 Dev 与正式真编译通过；11-30 合入 v2.7.4 后 Dev 构建已部署，L3 待 owner F3 验收引导）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-29 v2.7.1 上线后全量代码复审（001–014 Fixed L1/L2；首版修复后经「本轮追加修复」替换 002、003、005、007、009、012 的做法，以现码为准；L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-28 性能审查：正式构建白跑的宿主 OnGUI、出征令全量重挂属性修饰（001–002 Fixed L1/L2；Dev 与正式真编译通过，L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-27 玩家反馈：重铸后再也出不了 Max（004–008 Fixed L1/L2；正式真编译通过，L3 待验）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-27 出征令战规复审：F3 用例过期、血债白扣药、内容首领词缀不足（001–003 Fixed L1/L2；Dev 与正式真编译通过，L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-26 外部复审第二轮：启动半途失败、迟到激活漏救、重建期间换档、Harmony 备用副本（005–008 Fixed L1/L2；正式真编译通过，L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-26 玩家反馈：重进加载不出来、Mod 装备消失；「云上的坐标」交不了（001–004 Fixed L1/L2；正式真编译通过，L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-25 owner 成就页截图 + 水墨 UI 复核（022–038 Fixed L1/L2，014 复开并改正；C4、C8 不成立；正式真编译通过，L3 待 owner）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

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

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-24 玩家反馈：尸潮抽搐扎堆与打不死、龙裔卡墙、叮当停留（001–004 Fixed at L1/L2；L3 待验）

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-20 退出重进后武器缺失、仓库问号

原文见 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。验收状态见归档原节。

## 2026-11-19 收集品与收藏册审核（001–007 同日 Fixed at L1/L2，已部署；未提交，L3 待验）

001–007 已修复并部署，天空岛登记路径的实机核对仍见 M_COLLECTIBLES_02。[11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)保留逐条结论与待验事项。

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

## 2026-11-07 潮闸镇后续室内图与水下奖励口径（007 复开、012；L3 待复测）

owner 新图证实 007 的上一轮“只隐藏瓦面”修复不满足室内视野。现按官方建筑资源的上部外壳分组修正：23 栋入室隐藏上部外壳、设备和高墙，保留本图 0.9 m 低墙及完整家具。实际包语义/面积验证、反向破坏、民居与商店作者预览已通过；仍需实机进出门复测。官方存在 Fade 和 ShadowOnly 两种模式，并无统一 0.9 m 常量。

- **CR-2026-11-07-012 · P2 / COMPAT · 水下高档随机奖励过密。** 旧金库普通池、精品、所长/船长珍藏及滩涂货单各自出高档货，没有整趟限制。owner 明确以 Quality ≥ 5 计“红”，要求整趟约 80% 有、20% 无，并确认固定剧情怀表豁免。改为进图一次分配随机奖励预算，中奖趟一件 Q5–6，其余随机物品最高 Q4；怀表固定保留。2,048 趟实际物品生成样本 1,642 趟有奖、406 趟无奖、每趟最多一件；开箱顺序、货单及陆地兼容由生产逻辑隔离回归覆盖。

完整证据与交付状态见 `docs/reports/testing/潮闸镇_2026-11-07_室内切顶与水下红品概率.md`。

## 2026-11-07 潮闸镇建筑、桥梁和第三份实机报告（007–011；新版 L3 待复测）

来源：owner 四张截图、`BossRushValidation_20261107_024811_443.log`、当前生产代码与作者模型。详情见 `docs/reports/testing/潮闸镇_2026-11-07_建筑桥梁敌人与性能修复.md`。

- **CR-2026-11-07-007 · P1 / COMPAT · 建筑虚化范围错误。** 旧运行时给全体建筑安装视线裁切属性。第一轮改为脚点进入本栋触发官方 `ShadowOnly`，但资源只隐藏真实瓦面，owner 新图证实仍留下多层外墙和悬空太阳能设备。该问题重新打开，修正判据为同栋上部建筑及附着物一起隐藏、低墙与完整家具保留；官方住宅和商店实际 `Fade` 组有上层外墙和屋顶设备，证据见后续室内切顶报告。新版 L3 待复测。
- **CR-2026-11-07-008 · P1 / COMPAT · 桥头落差、重叠面及栏杆无碰撞。** 平滑地形先低于甲板、逐格甲板断开，导致卡桥唇；地形与甲板重叠，多个栏杆只有渲染。作者构建新增连续坡面、可见引桥、地形让位及按实际栏杆网格的碰撞。用 Unity 物理逐点检查，不以导航连通替代真实通道。
- **CR-2026-11-07-009 · P2 / COMPAT · 岗位敌人继承拾荒者通名。** 除 Boss 外未覆盖 `nameKey`，外观仍随机。创建前写入双语岗位名，创建后按岗位装备；全部人形以官方 Scav 为底模。另按 owner 要求适度提高人数与箱子奖励，数值见台账。
- **CR-2026-11-07-010 · P2 / WIRE+ · 游泳仍可翻滚。** 官方 `StartAction` / `CA_Dash` 无游泳门。新增潮闸镇主角限定拦截，入水后终止未结束翻滚并清除冲量。隔离回归通过；真实补丁命中由 `TIDE_DRILL_SWIM` 观测。
- **CR-2026-11-07-011 · P1 / COMPAT · 远处角色持续运行造成显著帧耗。** 实机码头/镇区 P95 105.75/134.91 ms；同站位停用远处角色从 61.37 降至 34.40 ms，仅停 AI 或建筑无同等收益。新增保留实体状态的距离挂起；战斗、调查和潮汐行动豁免。2026-11-08 收到后续 L3 `20261107_170000_978`：两个 10 秒窗口 38.22/39.29 ms 均通过，原窗口超阈值问题已取得修复证据；峰值仍 154.94 ms，不延伸为全程流畅或新捏脸构建通过。

## 2026-11-05 潮闸镇生产水准复审（HEAD 4f9a1642 之后；017～028 当日全部修复；COMPAT，L1/L2，L3 待验）（归档索引）

12 项（017～028）已在 L1/L2 修复，完整原文（含未证实线索）移至 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。实机验收事项继续有效。

## 2026-11-05 潮闸镇提交 bea44008 全面审查（16 项已当日修复；COMPAT，L3 待验）（归档索引）

16 项（001～016）已在 L1/L2 修复，完整原文（含未证实线索）移至 [2026-11 月归档](archive/CODE_REVIEW_FINDINGS_2026-11.md)。实机验收事项继续有效。

## 2026-10-29 HEAD a8aed728 全面复审（归档索引；L3 待验）

4 项已在 L1/L2 修复，完整原文移至 [2026-10 月归档](archive/CODE_REVIEW_FINDINGS_2026-10.md)。实机验收事项继续有效，归档不等于实机通过。

## 2026-10-21 丧尸模式专项审查（COMPAT，L1/L2；未部署、L3 待验）

- CR-2026-10-21-004，P1：撤离付款失败仍被共享撤离工厂送回基地。原工厂不读取丧尸结算结果，`OnSucceed` 返回后无条件通知撤离并返程，导致显示保留的净化点在退局清理中丢失。`Utilities/ModeExtractionPointFactory.cs::ConfigureEvents` 增加可选成功回执，丧尸 `CompleteZombieModeExtractionSuccess` 返回明确结果；失败留场并允许原区域重试，成功保持幂等与原 Mode F 行为。生产事件装配→结算→递归回调→清理回归确认，实机仍需验证付款失败留场和正常撤离。
- CR-2026-10-21-005，P2：撤离现金已到账后，通知抛错会保留可重复兑换的净化点；官方 `EconomyManager.Add` 也可能写完余额后在 `OnMoneyChanged` 抛错。`SettleZombieModeExtractionCashShell` 核对异常后的余额，到账先清点数、再隔离通知，避免重复兑付。前提交失败、后提交异常、通知失败和重复回调均由生产执行回归覆盖。
- CR-2026-10-21-006，P2：净化点拾取只摘掉待结算星点，吸收动画销毁后，`RunOnlyObjects` 中的 `PurificationPoint` 记录仍整局累积；后续敌人/光环/清理扫描会反复遍历这些死记录。`ZombieModeRuntimeModule.cs::PruneZombieModeUnknownRunOnlyRecords` 纳入已销毁星点，`ZombieModeDropsAndPerformance.cs::CleanupZombieModeExpiredDropCandidates` 在强制开波清理时无条件调用，即使没有实体掉落也回收。20 轮共 4,000 个星点的生产剪枝回归保持活跃记录数有界，活星点与吸收动画继续受退局 owner 管理；未做实机帧耗采样。
- CR-2026-10-21-007，P2：三类预警的触发窗口只有到期前 0.1 秒，单帧跨过触发与过期时间时，基类直接销毁，爆炸/减速/毒云不执行。`ZombieModePollution_RuntimeComponents.cs` 的对应 `OnRuntimeStopping` 在自然过期时复用单次触发路径，保留暂停、换局和来源死亡取消；真实 Update 掉帧回归已复现原错并验证修复。
- CR-2026-10-21-008，P2：骚扰弹仅测移动前后端点，10 m/s、0.3 秒一帧时可跨过玩家而漏判；也可能越过锁定落点继续飞。现按当前帧线段检测，并限制步长到原目标点，保留躲开后不追踪的行为。生产 Update 回归覆盖中途命中、侧移躲避、目标点后方不误伤和到期取消。
- CR-2026-10-20-001（既有 Open）本轮修复：三叉/散射不再重复修改武器 Damage，仅扩弹数/角度，由官方分弹公式处理；各卡原有代价保持。生产重建、官方分弹语句、重复调用、切枪和清理回归及反向验证通过。
- CR-2026-10-21-009，P2 / COMPAT / Open，L1：入场回退时即时退款及欠账写入同时失败，`ZombieModeRuntimeModule.cs:407,1008` 虽保留暂扣旗标，`ZombieModeRuntimeModule_HostLifecycle.cs:111,127` 随后无条件 `Reset()` 丢掉未兑现义务，下一次入口也会重置。触发需要经济/物品交付不可用再叠加 ES3 或缓存读写异常；正常切图单独不足以触发，未获玩家 L3 证据。完整修复需在暂扣前绑定可验证的存档身份，并设计跨场景/销毁重试、换槽及同槽删档重建边界，不能只删 Reset 而造成串档。留待退款生命周期专项；需故障注入覆盖双失败、恢复、换槽和销毁。
- CR-2026-10-21-010，P2 / COMPAT / Open，L1：`ZombieModeEntryDebt.cs:109,125` 吞读取异常返回 0，`OweCash/OweInvitation:180,190` 随后若可写成功，会把已有欠账覆盖为本次新增数量。触发条件为已有账本、读取暂时失败而写入可用；不属于正常读取下的数量计算错误。建议读写入口改用区分“缺键”和“读取失败”的 TryRead，失败禁止覆盖；需已有现金/邀请函债务、读错但可写、恢复后继续累加的执行回归。本轮未修改欠账协议或 owner。

说明对齐（SAFE）：枪手开局当前代码、游戏文案与 2026-10-17 数量回归均为普通弹药一组、重弹药至少 4 发；中英 Wiki 仍写历史 2,000 发，现已纠正并同步站点。未修改弹药发放数值；不能把旧文档不一致报告成新增发放缺陷。

本轮覆盖奖励与弹道、敌人/技能/刷怪、入场转存与撤离、波次/局内清理；尚未证实第 13 / 23 波无敌的首次 NaN 来源。统一守卫、正式编译及最终验证记录见 FIX_TRACKER 同名条目。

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

## 2026-10-13 玩家反馈实现全面复审与修复（归档索引；L3 待验）

CR-001～011 已在 L1/L2 修复，完整根因、验证和手工验收原文见 [2026-10 月归档](archive/CODE_REVIEW_FINDINGS_2026-10.md)。REF / GIFT / MD / MH / PET / BR 实机体验与 PERF-01 帧耗仍待 L3；归档不关闭这些验收事项。

## 2026-09-29 Mode H 发布前审核第二轮（14 项 Fixed / COMPAT / L1+L2）
CR-2026-09-29-013～015（P1）：看台退出回基地押注被误退、进程内换档后内容闸不重开、休眠原生敌人未清场；016～020（P2）：附加场景离场残留无敌中立、名人堂暂存失败重试误报成功、建页异常留下无按钮模态页、五处单行 TMP 框高不足、战斗每帧拼字符串；021～026（P3）六项。证伪 3、未证实 4；owner 拍板 2 项已落地（开战后退出 / 放弃押注按输结清、观战击杀不给经验），触发 / 修法 / 实机清单见[第二轮报告](docs/reports/reviews/2026-09-29-模式H发布前审核-第二轮.md)。
## 2026-09-27 UI / 特效 / Boss 与模块解耦审计归档

两项 L1/L2 已闭环记录已按原字节迁入 [9 月归档](archive/CODE_REVIEW_FINDINGS_2026-09.md)，保留原验证结果与 L3 待验边界。

2026-09-27 Jeff 任务与菜地果实链路复审：8 项 Fixed / L1+L2，L3 仍待验；完整原文见 [2026-09 归档](archive/CODE_REVIEW_FINDINGS_2026-09.md)。

2026-09-26 Jeff 任务与菜地果实链路：4 项 Fixed / L1+L2，L3 仍待验；完整原文见 [2026-09 归档](archive/CODE_REVIEW_FINDINGS_2026-09.md)。

2026-09-26 天空岛发版审查：代码修复与 L1/L2 已闭环，L3 仍待验；完整原文见 [2026-09 归档](archive/CODE_REVIEW_FINDINGS_2026-09.md)。

## 2026-09-25 全仓审查与修复：5 项新登记、1 项旧问题局部复开（均 Fixed / L1+L2，L3 待 owner）

六项已修复的原始根因、验证和待实机边界已逐字移至 `archive/CODE_REVIEW_FINDINGS_2026-09.md`（2026-11-08）；未证实线索保留如下。

UNVERIFIED 不计入上述六项：嵌套 Sticky 押品需要 `AcceptSticky=true` 的玩家可达容器，尚未证实；特殊 Boss 提交失败分支的完整回收与反向遍历回调多删元素，也仍缺可达性 / 后续回收证据。云蚋 render 报错已证伪为缺 Pillow 后的半初始化连带异常，依赖齐全时原守卫通过。

## 归档索引

- [2026-11 月已闭环审核原文](archive/CODE_REVIEW_FINDINGS_2026-11.md)。近期按原节标题保留索引，未结事项留在正文。
- 2026-09-18 鸭王征程生产审核与体验优化（CR-2026-09-22-001～007、CR-2026-09-18-026～033，均 Fixed / documented，L3 待验）（2026-12-08 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-10-29 最新代码审核与遗种崽反馈（COMPAT；L1/L2 修复，L3 待验）（2026-11-29 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-23 CR-008 补充：吞咽动画受击外沿修复（COMPAT；Fixed at L1/L2，L3 待验）（2026-11-29 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-23 CR-008 / 009 修复与交叉复审（COMPAT；Fixed at L1/L2，L3 待验）（2026-11-29 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-23 野外趣事初始独立审核（SAFE；008、009 初始复现，后续修复见上节）（2026-11-29 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-22 Demo 丧尸入场与旧传送防护（COMPAT，CR-001/002 Fixed at L1/L2；未部署）（2026-11-29 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-25 全模块重点链路审查（COMPAT；L1/L2 修复，L3 待验）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-24 龙息丧尸伤害修复（COMPAT / WIRE+；Fixed at L1/L2，L3 待验）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-23 野外趣事六项修复与交叉复审（COMPAT；002～007 Fixed at L1/L2，L3 待验）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-23 蚀日花冠粒子持续报错（COMPAT）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-22 蚀日花冠地图接入与正式资源审核（COMPAT / SCHEMA+ / WIRE+）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-21 自定义实体绕过迷雾隐藏（COMPAT / WIRE+）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-21 自定义友好 NPC 常驻头顶姓名（COMPAT）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-13 推送后跨平台门禁修复（Fixed，COMPAT / SAFE，L2）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-12 玩家反馈与 Player(1).log 全面修复（COMPAT / SCHEMA+，L1/L2）（2026-11-25 台账将超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-18 v2.3.5 之后五个提交审查（001～023 全部 Fixed，COMPAT / OPERATIONAL，L1/L2，L3 待 owner）（2026-11-25 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-11 最近五次提交审查修复（COMPAT / SAFE，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-10 提交前复核（COMPAT / SAFE / OPERATIONAL，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-10 节拍器生产图标持有（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-10 点名册获取与商店收口（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-09 小满商店升级提示（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 噬魂挽歌内部名称显示（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 天空岛入场与兼容恢复（COMPAT / WIRE+，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 未提交改动全面审核（COMPAT / OPERATIONAL，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 实档章节缺失、沙圈出生点与末阶段调度（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 首次读档时机、沙暴持续与星阙命中（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 沙暴冠军接管与移动（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 进入竞技场的额外预热（COMPAT，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 空仓地雷盒全面复审（COMPAT / SAFE，L1/L2）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-08 空仓地雷盒实现期复核（COMPAT，L1）（Fixed，L3 待 owner；2026-11-19 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-07 Player.log 复现：二次传送与终章误清场（COMPAT，L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-07 征程直接关闭与终章报名石（COMPAT，L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-07 远端合并后的全部改动复审（COMPAT / WIRE+，L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-07 最新提交独立深度复审（COMPAT / WIRE+，L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-06 第二轮深审：征程重复报名、宠物全模式、押注全余额与晴岚黑屏（L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-10-06 玩家 16 项反馈审核（COMPAT / SCHEMA+，L1/L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-10.md`
- 2026-09-30 天空岛整体生产审查（2026-10-01 全部 Fixed，L2；实机待验）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-29 Mode H 发布前审核（12 项 Fixed / COMPAT / L1+L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-29 Mode H 发布前审核与复核（19 项 Fixed / COMPAT / L1+L2）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-28 天空岛全面审核与修复（8 项 Fixed / L1+L2，L3 待实机）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-27 生产就绪全面审计（代码修复与 L1/L2 已闭环，L3 待实机）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-25 F3 实机报告（runId 20260925_044506_391）复核：4 项生产缺陷 + 4 项验收数据 / 判据问题（均 Fixed / L1+L2，L3 待下一轮 F3）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-26-001 — 船票 owner 迁移后地图费用读回旧 ID（P1，已修复，COMPAT）（2026-11-05 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-27 天空岛发版复审（Wiki 对账、可达性、居民、Boss 质感）（Fixed，L3 待 owner；2026-10-25 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-27 丧尸模式 Boss 表现、官方计数与补丁隔离复审（Fixed，L3 待 owner；2026-10-25 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-29 天空岛发布前生产级审查（Fixed，L3 待 owner；2026-10-25 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-30 天空岛道路与阴影（COMPAT，模型专题）（Fixed，L3 待 owner；2026-10-25 台账超 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-22 人工实测复核修复交付（12 项均 Fixed / L1+L2，L3 待 owner；2026-10-18 台账满 1200 行时逐字归档） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-24 UI 共识对照审查中确认的缺陷（均 Fixed / L1+L2，L3 待 owner） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-23 UI / 交互 / 特效审美审查中确认的缺陷（均 Fixed / L1+L2，L3 待 owner） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-23 人工实测 16 项中确认的缺陷（均 Fixed / L1+L2，L3 待 owner） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-22 全仓审计条目修复闭环 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-20 人工实测第二轮补漏（COMPAT） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-20 资源生产化续作（COMPAT / OPERATIONAL） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-20 Unity 资源交付与运行时所有权（COMPAT / OPERATIONAL） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-20 词缀选物 UI 覆盖（COMPAT） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-19 奖励池可靠性复核（COMPAT） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-19 Mode G 异常路径复核（COMPAT） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-19 NPC 对白与天空岛气泡复核（COMPAT / SAFE） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-19 鸭科夫日报入口、阅读与边界复核 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-18 晴岚群岛生产复核：库存与奖励交付 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-18 Mode G 生产审核与可玩性修复 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-18 鸭皇图鉴生产审核 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-18 竞技场后山生产复审 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-20 第三轮（外部审查 11 条复核） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-21—22 全仓范围审计阶段记录（SAFE / OPERATIONAL；未修代码） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 天空岛导航优化后全面复审（023–025 已修复，待 L3） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 天空岛导航与场景刷新复核 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 天空岛婚姻修复复审（两项均已修复，待实机） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 全项目续审：战斗追加效果与生命周期 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 天空岛 NPC 中途结婚与剧情衔接（已修复，待实机） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 龙裔燃烧弹误选烟花 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 全项目玩法闭环复核：无伤判定、纯演出与额外战利品 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-17 天空岛主线与任务生命周期复核 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-16 天空岛昼夜时钟与官方任务接口审核：1 P1 + 1 P2 + 2 P3（均已修，L1 / L2） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-16 天空岛入口与 Jeff 序章审核：2 P1（均已修，L1 / L2） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-15 F3 全自动验收首轮复核补修：1 P2 + 2 P3（均已修，未实机） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-14（四）UI 优化对照审核：6 P2 + 18 P3（均已修）+ 5 条 PLAUSIBLE → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-14（三）天空岛 B 轮「噬风·回响」：1 P3（已修）+ 两条帧时间线索的处置 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-14（二）天空岛首轮岛内 F3 实机日志复核：1 P2 + 3 P3（均已修）+ 线索 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-14 天空岛与共享 UI「实机前减负」：4 P2 + 5 P3（均已修）+ 登记与未验证线索 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-13（第三轮）天空岛 owner 试用反馈：4 P2 + 2 P3（均已修）+ 1 条 documented 决策 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-13 天空岛 UI 美术化审核：1 P1 + 4 P2 + 2 P3（均已修） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-12（第四轮）玩家链路审核：3 P2 + 4 P3（均已修，含待拍板项 R-6 落地） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-12（第五轮）owner 授权后的待拍板项落地：1 P1 + 2 P2 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-12（第三轮）F3 实机报告驱动：1 P1 + 2 P2 + 4 P3（均已修） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-12（第二轮）关闭历史 Open 项：1 P1 + 1 孪生缺陷 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-12 近两月新增内容的「可玩性」审核：2 P2（均已修）+ 2 条登记在案的取舍 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-11 本轮全面生产审核新增确认项 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-11 天空岛内容批次四「云蚋」：接判夜与灶火时确认并修掉的既有缺陷 1 P2 + 1 P3（Fixed） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-11 天空岛内容批次三：顺带确认的既有经济风险 1 P1（Fixed，同日 owner 授权拍板后修） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 天空岛内容批次二：评估报告遗留项 1 P2 / 3 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 天空岛可玩性与时长评估：4 P2 / 3 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 天空岛全方位审核：3 P1 / 13 P2 / 5 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 碰撞排障：1 P1（替换件是空气墙、附加件能穿过去） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 地形全黑排障：1 P0（鸭科夫跑在 URP Deferred，自研着色器没有 GBuffer pass） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 船点入口误报排障：1 P2（`基地船点入口未找到` 是假警报） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 实机日志排障：3 P0（天空岛 100% 进不去，三个独立成因） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-10 天空岛验收设施轮：0 新 confirmed，3 条既有 finding 补 L2 证据 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-09 天空岛全面审核（第三轮）：1 P1 / 2 P2 / 6 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-09 天空岛可玩性复审（第二轮）：1 P1 / 5 P2 / 2 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-09 天空岛进出岛流程对照复审：2 P2 / 1 P3 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-08 天空岛全面审计追加：1 P1 / 1 P2 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-08 天空岛端到端验收：3 P1 / 1 P2 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-08 附加资源 Scene 与装备卸装：1 项 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-07 最新实机日志修复：7 项 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-07 近两周复核与 F3：4 项已修复 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-06 全量深度审查：5 P1 / 5 P2 已修复（2026-09-07 回填） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-06 设计与代码规范复审：D-4 / D-3 / D-2 三项已修复 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-06 冰霜 / 雷霆套装开放获取后的全面审核：4 项（均已修） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-06 冰霜 / 雷霆套装重做时确认的 3 项（均已修） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-05 二次深度复审：10 项已完成代码修复（2026-09-06 验收） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- 2026-09-05 全面复审：15 项已完成代码修复 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-001：遗种蛋与词缀熔石 100% 作废（两个新系统的入门产出口全断） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-002：无间炼狱下全部额外掉落丢失（含既有的寒霜长矛与女巫镰刀） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-003：龙皇绕过掉落登记，defer 判定对它恒假 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-004：Mode H 赔率页「锁盘」被推出屏幕，玩家只能弃局 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-005：Mode H 入口页第 4、5 张选秀卡被画在动作按钮底下 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-006：Mode H 恢复壳动作行 5 个按钮就出面板 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-007：Mode H 赔率分量 18 条标签双前缀，全显示星号 raw key → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-008：焚心椒「换弹更利索」用了不存在的 stat key（丧尸模式同款奖励一并失效） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-009：Mode F 血猎 Boss 加速完全不生效 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-010：Mode H 真实押品在仓库满时只留在内存，重启/切槽即永久丢失 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-011：Mode H 押品阶段机三个死态，中止返还必然失败并连带锁死七个旧模式入口 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-012：随机事件乱入 Boss 顶掉本波 Boss 身份，标准竞技场卡波或误推波 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-013：`ShowMessage` 在正式构建里对玩家完全不可见（约 137 处调用） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-014：随机事件商人交互名 key 全仓零注入 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-015：大兴兴血脉的遗种巢随从入场即被自家清理扫描销毁并循环重生 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-016：空投「翻箱保护」判据选错，宽限窗口几乎永不生效 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-017：两个落盘协调器的重试链被自身消费，SaveFile 失败后数据永不落盘 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-018：Mode F 补位重生克隆 preset 未挂租约，每次补位泄漏一个 ScriptableObject → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-019：九个新 TypeID（500059-500067）全部未登记掉落黑名单 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-020：本轮次要项汇总（7 条 P2/P3） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-022：在线 Wiki 的 favicon 一直 404 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-021：多行 callout 在线上 Wiki 掉出提示框（渲染缺陷） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-019：Mode H 八条战痕只有两条能生效（触发接线 + 自结算分量双重断链） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-020：战痕的 `appliesWhen` 条件层完全未求值 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-017：Mode H 口令点火目标无生产者，`finish` 整条是空操作 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-018：Mode H 战场快照的重建侧整条不可达，与 §20.3 恢复语义互斥 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-016：游戏内 Wiki 三处内容与代码不符（玩家可见） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-012：模式H 伤病 / 战痕 / 公开异常三层内容整体不生效 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-013：ERROR 完整互换（§17.6.5）从未被调用，且租约不让渡输入 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-015：焚天龙皇不掉词缀熔石（挂接点漏并联） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-014：ApplyRetirement 零调用点，名人堂把冠军与替补记反 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-001：模式H 押品脱离仓库后阶段推进失败无回滚，真实物品永久丢失 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-002：模式H 濒退制「休息一场解除带伤」完全未实现 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-003：模式H 锁盘按钮所有失败原因均静默 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-004：ERROR 互换期间的击杀归属渗入图鉴与日报 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-005：战役交付退款失败时可重复领取奖金 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-006：ResolveFallbackActions 已成死逻辑 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-007：GameQuality 的 CS0649 注释与实际取色不符 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-008：摘要集合语义清单漏登记第二份入场名单 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-009：非本波 Boss 经掉落漏斗推进波次（跳波 + Mode D 跨模式串台） → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-010：空投补给箱到时即销毁，不看玩家是否正在开箱 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-03-011：战役目标追踪按「进场景」而非「开局」武装，且换模式不解除 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-001：F3 直载基地子场景导致黑屏，模式失败返程污染后续用例 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-002：F3 终章 DamageInfo 零值初始化造成伤害空引用 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-003：F3 验收源码引用三个不存在的 API，阻断正式编译 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-004：距离休眠退订使用了角色的主场景索引 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-005：Mode H 认证拒绝已归一化的克隆，且旧受控击杀未触发死亡 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-006：撤离工厂删除官方回调后仍跳过通知与返程兜底 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-007：BGM 非空曲目表经 JsonUtility 读取后数组为空 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-008：F3 在 Mode F 退出重置后读取瞬时结算标志 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-009：F3 在标准 Boss 完成登记之前击杀创建中对象 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-010：F3 多波测试把波次推进误当作下一波生成完成 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-011：Mode H 诊断伤害空来源与外部死亡订阅不兼容 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-012：F3 同帧连续击杀触发外部经验提示的未初始化文本解析 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-013：Mode H 口令矩阵无人写入，缓存也未恢复逐效果证据 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-014：丧尸撤离验收要求正数净化点，却没有准备样本 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-015：H 成功创建赛季后保留入场意图，回到地图会重开 H → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-016：H 将冻结弹药写入装备槽，真实比赛生成反复失败 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-02-017：终章直接销毁 Boss 未清掉熔石掉落订阅 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-05-001：焚天龙铳切弹时容量 baseline 会被取整反推污染 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-05-002：焚天龙铳场景清理会丢失手持枪弹种 baseline → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-05-003：焚天龙铳射击热路径每发重复写 Stat → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-01-001：售货机 UI 崩溃 — 延迟注入商品未缓存 itemInstance → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-02-001：许愿台弹幕当前打开轮次不会接入新拉取结果 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-02-002：许愿台弹幕失败结果被 45 秒 TTL 缓存，重开面板也不会立即重试 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-07-02-003：许愿台关闭后未解绑静态弹幕回调，旧 View 会被挂到请求结束 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-08-17-001：Mode G 官方快照绕过逐 key eligibility，且九波计划错误要求整局全局去重 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-17-002：未知存档版本和临时挂起宿敌可能被后续对局覆盖 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-17-003：Mode G 奖励 API 回调异常会误判交付失败，Rewarding 死亡可能被完成回调抢占 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-17-004：Mode G 启动退款所有权不唯一，后续初始化异常可能双退 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-17-005：Mode G 候选地图没有显式验证状态，未实测地图会被当作 Verified → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-008：模式H 锁盘按钮转换非法，玩家被困在时停赔率页 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-009：模式H 生成回滚「退回看盘」转换非法，成功路径卡死在 MatchSpawning → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-010：模式H Recovering 是死态：全部技术故障出口通向无按钮的壳 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-011：模式H shutdown 闩锁永不复位：一次会话只能玩一局，二次入场吞船票并搁浅 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-012：模式H 恢复壳在重启后不可达，「船坞恢复分支」未实现 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-013：模式H 开局中止链全程无玩家可见文案，14 个 Unavailable_* 键零消费 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-014：模式G 无伤成就读跨局残留的 HasTakenDamage，同进程受过伤后 flawless 永久锁死 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-015：遗种巢 会话重启后血脉目录空窗：进一次竞技场之前官方血脉在基地全面不可用 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-016：遗种巢 关开关不清掉落追踪，dormant 契约被已挂接的 per-boss handler 穿透 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-017：日报 开关关闭期间换档：跨存档槽状态渗漏并覆写新档 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-018：模式H P2/P3 打磨项汇总（复审确认，6+3 项） → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-019：模式G P2 打磨项汇总（复审确认，4 项） → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-020：遗种巢 P2：PetNestDropService._hooks 慢泄漏 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-29-021：日报 P2/P3 打磨项汇总（复审确认，1+5 项） → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-001：后山 P1：出击餐在正常流程中永远不会生效 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-002：后山 P1：展示柜加成在战局内实际不存在 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-003：征程 P1：终章决战打输一次即永久卡死 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-004：后山 P1：展示柜收藏跨存档槽泄漏，可写脏另一个档 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-005：征程 P2：召唤石维护 tick 每帧分配字符串 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-006：征程 P2：契约 HUD 每帧构建字符串，与头注释承诺不符 → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-007：征程/后山 P3 设计取舍汇总（7 项） → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-08-31-008：全内容可用性复核补充（5 个 P1 + 2 个 P2） → `archive/CODE_REVIEW_FINDINGS_2026-08.md`
- CR-2026-09-04-021：真实押品 journal 与仓库快照没有共同提交 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-022：持久化 escrow 快照没有跨会话实物重建入口 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-023：Mode H 延迟物理落盘后下一帧丢弃欠账 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-024：真实押品同步四阶段必然撞每帧保存节流 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-025：Mode H 赛前阵容、kit 与口令缺少玩家编辑入口 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-026：孵化新崽已保存但蛋消耗未采集 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-027：远征发奖游标先于实物快照落盘 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-028：新材料和餐食继承便携安全区使用行为 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-029：日报跨日改写待发悬赏日期 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-030：普通 NPC 模块与永久模块重复生成小满 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-031：无间炼狱龙皇额外掉落订阅晚于同步消费 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-032：全量 CI 依赖未纳管制品与本机文档 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-033：展示柜未知版本或读档失败后仍可覆盖原 key → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-034：出击餐登记失败 return 仍触发官方扣量 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-035：血月收尾清表前未结清最后轮询窗口的击杀 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`
- CR-2026-09-04-036：孵化资产延期成功后不再补记孵化统计 → `archive/CODE_REVIEW_FINDINGS_2026-09.md`


<!-- BEGIN UI CONSENSUS AUDIT FINDINGS 2026-09-24 -->

<!-- BEGIN FULL AUDIT 2026-09-21 -->

## 2026-09-19 Wiki 内容与公开部署复核（SAFE / OPERATIONAL）

来源：owner 要求全面核对 Wiki 与最新代码，随后授权修复并提交本地 commit。文案问题已按现有代码修正，公开部署仍待推送授权；验证证据见 `FIX_TRACKER.md` 同日 Wiki 小节。

| ID | 级别 / 分类 | 已确认问题与影响 | 状态与证据 |
| --- | --- | --- | --- |
| CR-2026-09-19-013 | P2 / SAFE | 中文消耗品、NPC 物品和护士页把安神滴剂写成负面 Buff 全清，并推荐解除幽灵女巫诅咒；实际 `CalmingDropsUsage` 要求 `NurseHealingService.HasDebuffs`，可治疗名单不含诅咒 ID 500043，仅有该状态时无法使用。 | Fixed：三组中英正文同步限定清除范围与使用条件，使用实际本地化名 Ghost Curse，生成页与构建后 HTML 已核对（L1/L2）。未扩展药品或治疗行为。 |
| CR-2026-09-19-014 | P2 / SAFE | `infobox.mts` 的护士服务中英文都列出复活、野战诊所，普通护士交互与治疗代码没有这些服务；正文背景中的诊所不是独立服务入口。 | Fixed：速查框改为恢复满血、清除可治疗的负面状态；正文同时修正 Lv.6 的 75 折笔误为 7.5 折。双语渲染与 HTTP 页面检查通过（L1/L2）。 |
| CR-2026-09-19-015 | P2 / OPERATIONAL | 公开 main 与成功 Pages 部署仍为 2026-09-08 的 4b1b5b68，天空岛双语/新装备页面 404，日报仍显示旧悬赏规则；本地 commit 不会更新公开网站。 | Open（待发布）：本地最新完整站点构建、237 页链接检查和 12 个关键页面 HTTP 检查通过；owner 本轮授权本地 commit，未授权 push，未发布。需推送经审核的提交后核对 Actions head_sha 和公开页面。 |

## 状态汇总

| 严重级 | Open | Fixed | Deferred | WontFix | 合计 |
| --- | ---: | ---: | ---: | ---: | ---: |
| P0 | 0 | 17 | 0 | 0 | 17 |
| P1 | 6 | 44 | 0 | 0 | 50 |
| P2 | 4 | 42 | 0 | 0 | 46 |
| P3 | 1 | 25 | 0 | 0 | 26 |

最后更新：2026-09-03 在线 Wiki 渲染层核查（owner 追问"页面风格是否一致"）。
新增 CR-2026-09-03-021（P2，已修）：`[tip]/[warn]` 的 sync 正则 `(.+)$` 只吃第一行，
源文里折成两行的 callout 其续行会掉到闭合 `:::` 之外，线上渲染成「提示框 + 游离正文」，
多数还是从逗号处断开。全站 42 处（其中 8 处是前一批 CR-2026-09-03-016 改写整节时新引入的），
连同全站唯一的双 `<h1>` 页面（reforge）一并修平。修在源文不动正则——那个 transform 被
`ZombieModeMutantWikiGuard` 逐字节镜像，JS/Python 的 `$`+MULTILINE 语义不同，改正则会静默漂移。
新增 `WikiCalloutSingleLineGuard`（4 例反向验证），生成物全量审计 224 篇零缺陷，
并起 VitePress dev server 做了 DOM 核对。

上一次更新：2026-09-03「全部玩法完整性」全量扫描批（数据表 → 代码反查，覆盖全部 Assets/**/*.json）。
新增 CR-2026-09-03-019（P1，已修）与 CR-2026-09-03-020（P2，已修）：
Mode H 八条战痕**只有两条真能生效**——三条触发型的 triggerId 与数据表逐字对不上或干脆没有调用点，
加上 `bell_dependence` 的自结算收益分量识别不到、只兑现代价的"纯负面利弊绑定"；
以及 `appliesWhen` 条件层被解析后零读者，9 个分量一律无条件施加。
两条均已修：019 当轮修复；020 由 owner 拍板「随战斗持续求值」后实施。
编译零警告；`ModeHScarTriggerWiringGuard`（按 JSON 反查代码）共 9 条断言逐条反向验证。

上一次更新：2026-09-03「新模式生产可玩性」审核批（f9b83c0..工作区，零调用点扫描）。
新增 CR-2026-09-03-017（P1）与 CR-2026-09-03-018（P2），两条都属"实现完整但入口没接线"：
口令点火目标无生产者导致 `finish` 整条是空操作（且认证/遥测都报 held，三层检查全绿），
战场快照的重建侧全链零调用且与 §20.3 恢复语义互斥、在冻结转换表下结构性不可达。
两条均已修：Windows 编译零警告、新增 `ModeHCommandFireTargetGuard`，
新旧断言共 8 项逐条反向验证转红（其中 2 条断言方向由"必须存在"反转为"必须缺席"）。

上一次更新：2026-09-03 游戏内 Wiki 内容核对批（f9b83c0 以来全量改动 vs `WikiContent/`）。
新增 CR-2026-09-03-016：1 条合并立条的内容缺陷（1 个 P2 + 2 个 P3），全部玩家可见且已修——
图鉴页写了一个不存在的"Wiki 书入口"（`ToggleCodexPanel` 全仓库只有物品这一个调用点）、
随机事件页承诺乱入 Boss 掉战利品箱（无间炼狱里既不掉箱也不进现金池，杀它零产出）、
Boss 筛选器页的生效范围停在 Mode G / Mode H / 随机事件立项之前。
另有 14 处开发预览装备提示不再宣传"调试授予"路径。纯内容改动，`SAFE`，无代码变更；
517 guard 中 Wiki/repowiki/图鉴/随机事件相关全绿（工作区另有 4 个与本批无关的红项，见下）。

上一次更新：2026-09-03 可达性接线批（审核发现的全部问题，含次要项）。新增 CR-2026-09-03-012..014：
1 个 P0（Mode H 伤病/战痕/公开异常三层内容整体不生效——认证只覆盖 13 条口令，
异常与分量 ID 永远查不到实测记录，战痕一条开不出、伤病永远无名、四个异常一次不触发，
而选秀卡照样把异常当卖点展示）、1 个 P1（ERROR 完整互换 §17.6.5 零调用点，
连同两个 Harmony postfix 与看台表演整条是死代码；同时修掉观战租约不让渡输入这个硬阻断）、
1 个 P1（ApplyRetirement 零调用点，名人堂把已退役的主选手记成冠军、真正夺冠的替补
反被写进 substituteHistory，冠军与替补整个对调）。
三条均已修：Windows 编译通过、516 guard 全绿（新增 ModeHDataStampGuard）、
15 项新断言逐条反向验证转红。次要项 7 条一并消化（接线 4、删除 2、documented 1）。
实机 smoke 七项待人工，见 `FIX_TRACKER.md` 同日条目。

上一次更新：2026-09-03 f9b83c0 以来 365 个改动 .cs 的玩法向审核。新增 CR-2026-09-03-009..011：
1 个 P0（非本波 Boss 经掉落漏斗推波——乱入 Boss 跳波 + Mode D 把标准 Boss 刷进自己局内）、
1 个 P1（空投箱到时即销毁，不看玩家是否正在开箱）、1 个 P2（战役追踪按进场景而非开局武装）。
三条均已修：Windows 编译通过、515 guard 全绿、两个新 guard 各做过反向验证（共 12 项逐条转红）。
实机 smoke 五项待人工，见 `FIX_TRACKER.md` 同日条目。

上一次更新：2026-09-03 七日全面审核（96 个提交 / 约 10 万行新增）。新增 CR-2026-09-03-001..008：
1 个 P0（押品脱离仓库后无回滚，真实物品可永久丢失）、1 个 P1（濒退制「休息解除带伤」完全未接线）、
2 个 P2（锁盘全静默；ERROR 互换归属渗入图鉴与日报）、4 个 P3。八条全部已修：
Windows 编译通过、513 guard 全绿、新增/增补 guard 均经**反向验证**（逐条破坏不变式确认转红）。
实机 smoke 四项待人工，见 `FIX_TRACKER.md` 同日条目。

上一次更新：2026-09-02 第六轮（138 PASS / 0 FAIL / 0 SKIP / 0 WARN；014–017 转 Fixed。
H 初始整备 8/8、入场意图清除、丧尸结算返程、终章与最终订阅差值均实机通过。
人工清单仍有 113 条待验；既有 AI / 外部 Mod 异常不等同已排除）。

上一次更新：2026-09-02 第五轮（134 PASS / 3 FAIL / 1 WARN；H 首次认证及缓存通过，005/013 转 Fixed。
新增 014–017：丧尸撤离测试缺少正数样本、H 成功入场意图未消费、H 弹药误走装备槽、终章掉落订阅残留。
代码与离线验证完成；新增项在下一轮实机验证前保持 Open）。

上一次更新：2026-09-02 第四轮（完整 F3 报告 69 PASS / 2 FAIL；D 多波通过，010/012 转 Fixed。
H 逐候选不再拒绝或出现伤害异常，011 转 Fixed，但总体认证和缓存仍卡口令门，005 保持 Open。
新增 013：口令矩阵无生产写入者、签名绑定顺序与缓存恢复缺失；已修正并编译，游戏内复测前保持 Open）。

上一次更新：2026-09-01（新增 CR-2026-09-01-010，记录第二次 F3 报告确认的
2 个 P1 + 1 个 P2 + 1 个 P3；修复与静态验证已完成，下一份完整实机报告通过前保持 Open）。

上一次更新：2026-08-31（新增 CR-2026-08-31-009，记录首次 F3 完整验收日志确认的
4 个 P1 + 3 个 P2；代码、守卫和 Windows 编译修复已完成，但按发布门槛在下一份完整实机
报告通过前保持 Open，不提前标 Fixed）。

更早更新：2026-08-31（用户明确要求全部修复并保持内容开启。CR-2026-08-31-001..006
与原 deferred 的 CR-2026-08-31-007 七项均已 Fixed；新增 CR-2026-08-31-008 记录本轮
静态确认并修复的 5 个 P1 + 2 个 P2。模式H 赔率、日报未读提示两个旧 deferred 也已闭环。
修复内容与验证见 `FIX_TRACKER.md` 同日条目；涉及真实游戏对象、UI 和存档切槽的实机 smoke 仍待人工）。

更早更新：2026-08-29（四系统复审全面修复完成：CR-2026-08-29-008..021 全部 Fixed，
修复内容与验证见 `FIX_TRACKER.md` 的「四系统复审全面修复」条目。
Open 计数按问题条目计，分组条目内多项分别计数。上午修复轮的
CR-2026-08-29-001..007 未单独立条，见 `FIX_TRACKER.md` 四个修复包）。

## Confirmed Findings

### CR-2026-08-31-009：首次 F3 完整验收暴露的运行时回归（4 个 P1 + 3 个 P2）

**严重级**：P1（4 项）/ P2（3 项）
**兼容分类**：`COMPAT` + `OPERATIONAL`
**状态**：Open（修复与静态验证已完成；等待下一份完整 F3 报告确认后转 Fixed）
**来源**：Player.log + `BossRushValidation_20260831_125247_246.log`

#### 已确认问题

1. (P1) `CampaignContentCatalog` 使用 `JsonUtility` 解析两层对象数组时，实机只读出 version、
   `chapters` 静默为 null，导致已部署且哈希正确的正式表回退到硬编码。
2. (P1) Boss 乱入从图鉴目录抽到稳定 key 后直接进入 SpawnCore，但标准模式没有初始化
   `cachedCharacterPresets`；五次候选都报未找到预设。F3 只看 `TryForceTrigger=true`，仍把空转计 PASS。
3. (P1) F3 清场把除主玩家以外的所有存活角色都算成敌人；日志在开波前已有一个友方角色，
   清掉唯一 Boss 后仍报 `enemies=1` 并中止后续全套模式。
4. (P1) 动态商人 Animator 首个 `MagicBlendState.OnStateEnter` 早于 `MagicBlending.Start`，
   对空 Playable 调 `SetJobData` 抛异常；同时自定义 merchantID 被官方数据库报“未配置商人”。
5. (P2) Harmony 逐类隔离扫描对程序集内每个普通类型都创建 processor，普通业务方法名
   `Cleanup` 被 Harmony 当成 cleanup 回调，产生 3 条虚假补丁失败；真实补丁实际为 53/53。
6. (P2) 运行时 AddComponent 的日报报箱和征程公告板没有在 `base.Awake` 前初始化官方私有
   `otherInterablesInGroup`，每次进基地都产生可稳定复现的 NRE 警告；同类新增交互组件有相同风险。
7. (P2) F3 在 0.35 秒内轮流触发八种事件并立刻收尾，事件横幅在官方队列中延后播放，
   验收结束后仍持续弹出；这既污染清场结论，也遮蔽异步生成失败。

#### 已实现修复

- 征程表复用 Mode H 的严格 token parser，并保留整表签名/顺序/目标校验。
- 乱入桥先幂等准备官方 preset 缓存；八个事件新增实际副作用验收协议，F3 逐项等待至
  `Passed/Failed` 或 30 秒超时并写独立 case，不再把调度成功等同功能成功。
- 清场只统计 `Team.IsEnemy(Teams.player, team)` 的存活角色，明确排除遗种随从，并把残留实例、
  运行时 team 与 preset key 写进报告。
- 新增 MagicBlend 初始化顺序兼容补丁；商店以官方 ID 引导 Awake，同帧 Start 前切回稳定 Mod ID
  并覆盖事件库存。
- Harmony scanner 只处理类级或方法级含 `[HarmonyPatch]` 元数据的类型。
- 新增交互体均在 `base.Awake` 前建立私有分组空表；完整验收期间抑制普通消息/大横幅入队，finally 复位。

#### 验证需求

下一份 Dev F3 完整报告必须满足：Campaign `source=Json`；八个 `RANDOM_EVENT_*` 分项均 PASS；
Boss 乱入 `spawned>0`；商人 `merchant/shop=true, entries>0`；标准清场 `enemies=0`；完成后继续覆盖
Mode D/E/F/G/H、Zombie、终章/BGM、回基地回读与最终性能。Player.log 同时不得再出现本条所列
BossRush Harmony、Campaign、MagicBlend、merchantID 或自建 Interactable `base.Awake` 错误。

### CR-2026-09-01-010：第二次 F3 验收暴露的共享队列与模式清理回归

**严重级**：P1（2 项）/ P2（1 项）/ P3（1 项）
**兼容分类**：`COMPAT` + `OPERATIONAL`
**状态**：Open（修复与静态验证已完成；等待下一份完整 F3 报告确认后转 Fixed）
**来源**：Player.log + `BossRushValidation_20260831_152526_013.log`

#### 已确认问题

1. (P1) 标准模式的 Boss 乱入复用 Mode E/F 分帧后处理队列，但 scheduler 位于
   `TickWavesArenaRuntime` early-return 之后；标准模式中任务永远不推进，最终超时并在下一模式被清空。
2. (P1) Mode E/F 克隆预设在角色销毁前被提前 Destroy。Unity 伪 null 使后续
   `dropBoxOnDead`、Health 与 OnDestroy 链 NRE，Mode E 结束后留下 `no_preset` 角色并阻断整套验收。
3. (P2) Mode D 生成只强制 AI 仇恨，没有把中立官方预设的 runtime team 改成玩家敌对；
   角色虽进入本波登记表，却不满足战斗与 F3 敌对判定。旧 `EndModeD` 还只清列表，不销毁实体。
4. (P3) Mode E 动态分类商店在配置 merchantID 前以默认 `Albert` 执行 Awake，每次生成商人产生
   13 次无效官方数据库查询与警告；库存随后被覆盖，未造成当前用例失败，但污染日志并做无用工作。

#### 已实现修复

- 共享后处理 scheduler 在 WavesArena early-return 前无条件推进；空队列为 O(1) 快速返回。
- Mode D 在登记前设置并回读 wolf 敌对状态，失败即销毁；结束路径确定性注销恢复、禁掉落并销毁实体，
  非活动状态下重复调用也会清残留。
- Mode E/F 克隆预设改由对象级 lease 持有，角色 OnDestroy 后延迟释放；退出路径不再 Hurt，按顺序
  注销运行时并销毁角色。
- Mode E StockShop 使用 inactive → 官方 bootstrap ID → Awake → 稳定 Mode ID → 分类库存流程。
- F3 新增模式自有角色诊断与 2 秒逐帧清场等待；Mode D 报告登记对象的存活、阵营和敌对状态。

#### 验证需求

下一份完整 Dev F3 报告必须看到 `RANDOM_EVENT_BOSSINTRUSION`、`MODE_D_LIFECYCLE`、
`CLEANUP_AFTER_MODE_D`、`MODE_E_LIFECYCLE` 与 `CLEANUP_AFTER_MODE_E` 全部 PASS，并继续执行
Mode F/G/H、Zombie、终章/BGM、最终清场与存档回读。Player.log 不得再出现 Mode E 清理 NRE、
`scheduler_cleared` 乱入失败或 Mode E 分类商店 `Albert` 未配置噪声。

## UNVERIFIED / Seeded Leads

> 这里的内容不是 bug。升格前必须读代码或运行验证。

- **遗种巢 跨档写污染组合链**（016 的延伸，逐环节已静态核过、多步组合需实机）：关开关后已挂 handler 触发 `AddSouls` 会从当前槽重建缓存 → 主菜单切档（无人清缓存）→ 重开开关（EnsureBootstrapped 不重置缓存）→ 下次 Commit 把 A 档巢数据写进 B 档。与 017 的日报跨档渗漏同构。
- **遗种巢 远征奖励非崩溃失败被吞（已复核关闭）**：该历史线索已由 `PetNestExpeditionService.TryGrantPendingRewards` 的按条目游标与 `rewardsGranted` 门控修复；`GrantRewards` 任一物品或现金失败都会保留欠账和游标，下一次运行时重试。`ContentTransactions` 82 条断言含盖章失败后恢复且只投递一次；仍需 Unity 实机资源故障注入。
- **遗种巢 OnExpedition 孤儿锁无自愈（已实现，待专门验证）**：`PetNestExpeditionService.ReconcileOrphanedExpeditionLocks` 在可写事务内检查远征记录，确认无匹配后才复位 `OnExpedition` / `lockedByExpeditionId`，并在写屏障或存档故障时保持不动，避免误解锁。当前尚无专门夹具覆盖该入口，保留验证缺口，不再视为未修复代码问题。
- **遗种巢 P3 一组**：基地闲逛崽实为跟随玩家（含 >40m 传送，观感是仪仗队）；场景切换只停两个演出层、主面板 modal lease 极端时序可带进战斗图；天赋/战痕/蛋 KV 展示裸英文 key。
- **模式H 关停竞态孤儿**：StopCoroutine 打断 `CreateCharacterAsync` await 期间，`CreateIsolatedAsync`（SpawnBridge:58-176）async 延续仍会完成并登记抑制表+生成隔离角色，RollbackAll 只回收已入列 handle（窗口数帧）。
- **模式G 弃局确认页开在 Spawning 相位且时停拖住工厂 >15s 是否误报 TechnicalIntegrityLoss**：取决于官方 `CreateCharacterAsync` 是否受 timeScale 影响，静态无法判定。
- **模式G SceneChanged 终局的 `ShowMessage` 在 OnSceneLoaded 时机是否可见**：需实机确认。
- **日报 中途弃 raid 可能计成「成功撤离」**：`DailyReportStatsCollector.cs:190-204` 按 `!info.dead` 计撤离；官方对「战局中退出→回基地」是否判死亡未定，若不判则撤离数可刷（并入 D6 冒烟项）。

## 新条目模板

```markdown
### CR-YYYY-MM-DD-NNN：问题标题

**严重级**：P0/P1/P2/P3  
**兼容分类**：SAFE / COMPAT / SCHEMA+ / SCHEMA- / WIRE+ / WIRE- / BREAKING / OPERATIONAL  
**状态**：Open / Fixed / Deferred / WontFix  
**来源**：代码审查 / 用户复现 / Player.log / guard / 人工 smoke

#### 位置

- `文件路径:行号`

#### 问题

是什么错，为什么是错。

#### 影响

玩家可见后果、静默失效、性能、存档或维护风险。

#### 建议修复

最小修复步骤。

#### 验证需求

编译、guard、人工 smoke 或无法验证原因。
```


## 2026-09-22：20260920 人工实测 17 项当前实现复核

状态：以下均为 Open / 未修；7 项新登记，3 项旧结论因残余路径复开，2 项既有 Open finding 本轮重新取证仍成立。只登记本次已确认事实，不把待 L3 和需求口径差异列作缺陷。

完整逐子要求、触发链、官方资源/代码证据、最小修复与人工清单见 [完整报告](docs/reports/testing/20260922人工实测复核修复记录.md)。本轮未修生产代码、未重打包/真实部署、未启动游戏或访问玩家存档。

| ID | 严重度 / 分类 | 当前问题、准确锚点与玩家影响 | 证据 | 最小建议 |
| --- | --- | --- | --- | --- |
| CR-2026-09-22-011 | P1 / COMPAT | 冰原掠夺者 `Cname_RaiderIce` 被补入目录，但官方唯一预设 `EnemyPreset_Snow_Raider` 的 `isBoss=false`，`Integration/Codex/CodexKillCollector.cs:289` 拒收；全收集被该卡阻断。目录入口 `Integration/Codex/CodexBossCatalog.cs:255`。 | L1 + L2：实际官方资源字段、现机官方 DLL、生产 Catalog/Collector 探针：`listed=True recorded=False ... complete=False`。详见附录 A。 | 让采集资格与权威目录身份一致，保留玩家归属、H 排除和自定义/丧尸优先级；不通过改官方预设的全局 Boss 身份修补图鉴。 |
| CR-2026-09-22-012 | P1 / COMPAT | Mode H 已把玩家放到看台，旧普通传送等待结束后又搬到 custom 点：`Integration/BossRushIntegration_StartAndScene.cs:431` → `Integration/BossRushIntegration_TravelAndSetup.cs:121`，H 早退在同文件 `:319`，已经太晚。七张图两点相差 11.24–23.76 m。 | L1 + L2 点位复算；实际官方 async 加载顺序也存在后续覆盖源。未宣称九图全部必失败。详见附录 B。 | 普通传送在入口和等待后排除 typed H；H 租约等待当前角色、目标子场景和官方传送就绪，并带 generation 取消。 |
| CR-2026-09-22-013 | P1 / COMPAT | 远征出发/放生清 `deployedPetId` 后未通知实体层：`PetNest/PetNestExpeditionService.cs:305`、`PetNest/PetNestService.cs:289`；已激活的宠和光环继续存在，后续记录甚至可能被删除。 | L1 实体维护链 + L2 生产事务/通知探针。详见附录 C 的 PN-01。 | 成功提交所有席位变更后统一通知，复用现有代数和 CleanupOnce；失败事务不提前回收。 |
| CR-2026-09-22-014 | P1 / OPERATIONAL | 当前管线 D 盘 `Duckov_Data/Mods/BossRush` 缺 13 个发布包，包含图鉴、生产图标、四建筑；已部署 DLL 的类型集和霜冠包内姿态不含当前完整实现。`compile_official.bat:1097`、`:1391` 为目标路径依据。 | L2 文件清单、包内姿态、DLL 元数据、VerifyOnly 失败。另有 59 包字节不同，仅凭该数字不判断全部内容损坏。 | 后续修复完成后向核实的实际目标交付正式 DLL/全部清单包/散装数据，验包、验类型、验路径后由 owner 启动验收。本轮不执行。 |
| CR-2026-09-22-015 | P2 / COMPAT | 旧套装协程先清新请求的 pending，再发现 generation 失效；第三击可重排，结算又不复核冷却。`Integration/Bonus/FrostSetBonus_Nova.cs:98`、`Integration/Bonus/ThunderSetBonus_Storm.cs:105`。 | L2：两套装都复现 `extraQueued=1 hitsWithin40ms=2`。固定低伤并不能满足内置冷却要求。 | pending 绑定请求 owner，旧代数不得写新状态；结算重新核冷却。保留空结算不扣冷却。 |
| CR-2026-09-20-016（复开） | P2 / OPERATIONAL | raw 日报底图移除了动态块，但正式优先加载的 `Assets/ui/production_icons` 内仍烤旧签到格/按钮/图例。`Integration/DailyReport/DailyReportBackground.cs:36`、`Integration/ProductionIconCache.cs:29`。 | L1 + L2 三端内容取样：raw 动态位均纸色，作者源及包/仓库包保留旧色。不是实际截图。 | 更新作者生产图标输入并重导入/重打包，检查实际 alias 像素，不能仅重出 raw PNG。 |
| CR-2026-09-20-017（复开） | P2 / COMPAT | PreferredSize 修了纵向高度，但横向 stretch 保留旧 `sizeDelta.x`，正文实际宽是 viewport 两倍；遮罩裁字且不能横滚。`Integration/DailyReport/DailyReportUI_Dashboard.cs:243`、`:260`、`:264`、`:268`。 | L1 + L2 尺寸复算；现有 DailyReportPresentationGuard 仍 PASS，未覆盖此条件。 | stretch 后清 `sizeDelta.x`，保留纵向 PreferredSize；验首字、末行、宽度和中英文。 |
| CR-2026-09-20-019（复开） | P2 / COMPAT | 升级前在途记录没有颜色快照，原彩宠真死移除后翻牌退回裸名，尽管结算前原宠颜色仍在。`PetNest/PetNestExpeditionService.cs:416`、`:452`；`PetNest/PetNestModels.cs:649`。 | L2：结算前 Shiny，结算后 `LegacyCub`，纪念碑仍保有异色/black。详见 PN-02。 | 删除原宠前从同 petId 补齐缺失外观快照；不猜无来源的历史死亡记录。 |
| CR-2026-09-21-034（仍未修） | P2 / COMPAT | 远征奖励只判 InstantiateSync 非 null，官方已知 TypeID 缺 prefab 时返回非 null FallbackItem，仍消费奖励游标。`PetNest/PetNestExpeditionService.cs:936`、`:961`；官方 `鸭科夫源码/ItemStatsSystem/ItemAssetsCollection.cs:147`。 | 本轮重新取证 L1 + L2：fallback 被投递，`grantedLootUnits=1,rewardsGranted=true`，prefab 预检 0 次。 | 投递前核真实 prefab，失败保留欠账和游标，恢复后只交付一次。 |
| CR-2026-09-22-016 | P2 / COMPAT | 已远征的选中宠仍能走目的地→风险→出发菜单，但服务必拒绝。`PetNest/PetNestUIPages.cs:531`、`:561`；`PetNest/PetNestExpeditionService.cs:254`。 | L1，PN-03。没有发现重复成功派遣，不夸大为重复扣款。 | 显示和执行复用可派遣判据；锁定宠正文说明，改选其他宠后再挂出发卡。 |
| CR-2026-09-22-017 | P2 / COMPAT | 远征翻牌仍以 WaitForSecondsRealtime 自动推进且标已翻，缺孵化已有的暂停门。`PetNest/PetNestExpeditionRevealView.cs:196`、`:206`。 | L1 门控遗漏；从该模态界面调出官方暂停的具体操作尚未 L3 验证，不能称已复现错过结果。 | 复用暂停感知等待；暂停期间不推进或 MarkRevealed。 |
| CR-2026-09-21-038（仍未修） | P2 / SAFE / OPERATIONAL | 云蚋守卫仍要求旧 `Assets\\Sounds\\SkyIsland\\*.wav` 语句，构建已整树复制，导致全量门禁红。`tests/SkyIslandMosquitoGuard.py:158` 对比 `compile_official.bat:1224`。 | 本轮 L2 全量实跑重现；是守卫漂移，不是音效缺失证据。 | 守卫随当前部署语义更新，并做反向验证；不能加白名单或删除检查求绿。 |

旧 CR-2026-09-20-016 的 raw 修正、017 的纵向高度修正、019 的新快照修正仍成立；复开仅表示它们分别未覆盖正式包内容、横向 stretch 宽度和升级前在途记录。历史当日的部署记录不等同于当前 D 目标已部署。


## 2026-09-26 丧尸模式 Boss、图鉴与完整链路复核

分类：COMPAT / WIRE+；修复完成，L1+L2，L3 待 owner。详见 [审查与实机清单](docs/reports/reviews/2026-09-26_丧尸模式Boss与完整链路审查.md)。沿同日现有编号 110 继续登记，不覆盖其他会话的天空岛记录。

| ID | 等级 / 分类 | 已确认根因与影响 | 修复 / 验证 |
| --- | --- | --- | --- |
| CR-2026-09-26-111 | P1 / COMPAT / WIRE+ | `ZombieModeWaveController.HandleZombieModeHealthHurt` 在 OnHurt 补血，官方已先扣血/OnDead，Boss/群盾/减伤拦不住致死；`ZombieModePollution.ApplyZombieModeEnemyHurtAffixes` 的精英防御另按原始 damageValue 补血。 | Fixed：`ZombieModeDamageRuntime` 经既有 Hurt 补丁在 finalDamage 计算后、生命钳制前消费防御，删除补血与二次消费。L2 完整官方 Hurt + 真实 Harmony、本机官方 DLL 两种注入顺序、精英与 Boss 致死/溢出/来源边界。 |
| CR-2026-09-26-112 | P2 / COMPAT | `ZombieModeBossController.TickZombieModeHunterState` 在预警前改角色位置，然后在玩家位置落伤害，实际是提前瞬移。 | Fixed：先预警，再复用 `ZombieModeSprinterDashRuntime` 强制移动，在实际落点结算一次。L2 暂停、恢复、掉帧、死亡/换局取消通过；真实墙体碰撞待 L3。 |
| CR-2026-09-26-113 | P2 / COMPAT | 五类 Boss 没有独立轮廓；普通变异外形路径排除 IsBoss，原来只有体型与飘字，不能满足明确区分需求。 | Fixed：独立 `ZombieModeBossVisuals` 五类轮廓/色系/技能脉冲/官方姓名，跟随 modelRoot，暂停与销毁清理。L1+L2 接线与反向守卫；审美、遮挡、帧耗待 owner 目检。 |

图鉴复核：五个 `zombie_boss_*` key、主角亲手击杀、杂兵过滤、实例去重、回基地 flush 与持久化链未发现新增确认缺陷；`ContentThirdReviewFixes`、`SaveFailureRecovery` 通过。未修改图鉴生产代码，不能将隔离回归写成实机重启后已保存。独立 Windows 正式构建通过，未部署实际游戏目录；并行改动应整合后另作正式交付。

## 2026-12-02 百兽志三个会话任务只读复审（A / B / C）

主证据为 14:38 工作区快照、14:47 全量守卫复核与第四、第五轮原始文字报告。下列定位保留只读复审时的证据。后续修复状态标在各条标题，当前证据 L1/L2，L3 仍按同一 run 和 DLL 复测。

### CR-2026-12-02-001 · P1 · COMPAT（Dev） · 家族展示能在招牌件缺失时通过外观断言（已合入 L1/L2，家族画面待 L3）
- 定位与证据：DebugAndTools/F3GameplayValidationAutotestBestiary.cs 的 family_nameplate 分派；F3GameplayValidationAutotestBestiaryField.cs 的 BestiaryNameplate / family_appearance；DebugAndTools/BestiaryShowcase.cs:421；Bestiary/Body/BestiaryProps.cs:313、348；外观方案 §5 第 177 行。L1。家族步骤检查名称、脸、毛皮或机身色。DevAttached 和 DevOfficialUnderGear 的调用方只有陈列的 SHOWCASE 日志。DevShowing 查子渲染器是否开启，也未核实它已登记到官方 subVisuals。
- 影响：道具漏挂、官方帽包叠穿或渲染器漏登记时，自动外观断言仍可通过。
- 建议修复与验证：在家族步骤对同一活体逐件比对声明数、实际渲染登记、顶替插槽内活动的官方件。保留陈列日志。撤去一件招牌件、漏绑一个渲染器、重新启用一顶被顶替的帽子，三例分别应使相应断言失败。复验：BestiaryNameplate 已把同一活体的网格登记、官方件显隐与槽内物品纳入 family_props；撤去接线的反例转红。

### CR-2026-12-02-002 · P1 · COMPAT（Dev） · 缺少仓库证据仍可能得到失物核对 PASS（已合入 L1/L2，同轮失物归属待 L3）
- 定位与证据：DebugAndTools/F3GameplayValidationAutotestBestiaryP11.cs 的 BestiaryP11StorageCounts 与 BestiaryP11AssertPack（写账时第 766、787、788 行）；Assets/Data/BestiaryAutotest.json:5004。L1。P11_FARM_LEAVE 回基地后要求核对仓库增减。基线缺失或仓库不可读时，moved 保持 0，代码仍只按 wrong.Count == 0 判 PASS。输入例为基线一件、包内仍一件、仓库不可读。
- 影响：报告可以同时写出 PASS 与 storage=no_baseline 或 unreadable。该结果无法排除重复入仓，也不能解释旧报告的 500014 差值。
- 建议修复与验证：出图核对缺任一仓库样本时返回 INCOMPLETE 或 FAIL，附原因，保留局内核对口径。分别覆盖缺基线、缺终值、正常仓库差额、重复入仓与真实短少。复验：BestiaryP11AssertPack 已接入证据判据，回基地后若有未结失物也判 FAIL；旧出击账不能抵消短少。

### CR-2026-12-02-003 · P2 · COMPAT · 固定武器创建链仍用私有字段反射并运行时辨认候选武器（已修 L1/L2，配枪与掉箱待 L3）
- 定位与证据：Bestiary/BestiaryActors.cs:35；Utilities/EnemyOutfitKit.cs:66、79、97、199、207；官方 CharacterRandomPreset.cs:427。L1。Tune 调用 UseFixedWeapon；助手缓存 FieldInfo，每只经 GetValue/SetValue 改克隆的 itemsToGenerate。随机池分支还逐项 GetPrefab 并判标签。百兽志目录内的字符串禁用检查覆盖不到这条共享路径。
- 影响：与本次要求的全链禁反射、避免运行时查找有差距。官方字段失配会保留随机武器，玩家可能拿不到该家族的武器表现。未测帧耗。
- 建议修复与验证：使用已核实的公开装备操作与离线预设映射，保留配弹、防掉落和失败回退。若继续采用私有字段，应由 owner 确认具名例外。对 9 个官方和 6 个 Mod 武器家族覆盖枪、近战、缺模与无弹，加入跨目录调用链检查。复核了已安装 resources.assets（SHA-256 93c4ab6a…）九种底模的生成条目及官方 AddBullet 的来源标记。换枪和补弹均成功才收旧主枪的单叠专用备弹；副武器可用、来源不同或无法唯一识别的弹均保留。

### CR-2026-12-02-004 · P2 · COMPAT · 招牌件绑定仍经官方方法遍历子层级（已修 L1/L2，显隐待 L3）
- 定位与证据：Bestiary/Body/BestiaryProps.cs:127、160、182、248；鸭科夫源码/TeamSoda.Duckov.Core/CharacterSubVisuals.cs:22、28、48、55。L1。每件非 FX 道具绑定时调用 SetRenderers()；官方实现在同一容器下分别 GetComponentsInChildren<Renderer>(true) 和 GetComponentsInChildren<Light>(true)。
- 影响：固定下标复制网格已实现，生成时仍发生两次层级扫描。范围限于新建道具容器，未测实际耗时。
- 建议修复与验证：复制或实例化已知网格时保留渲染器引用，调用官方 AddRenderer 后再绑定角色，保留受击与迷雾注册。用单块和多块道具覆盖登记数，实机检查受击闪白、迷雾和销毁。

### CR-2026-12-02-005 · P2 · COMPAT（Dev） · 陈列的两种出招模式都过滤了 43 个家族（已修 L1/L2，89 家观感待 L3）
- 定位与证据：DebugAndTools/BestiaryTestBenchCases.cs:158；DebugAndTools/BestiaryShowcase.cs:480、496、519；Bestiary/BestiaryAbilityRules.cs:160。L1/L2 数据枚举。89 个家族各有招式，两个按钮共用 DemoAbility，只允许 26 个 Strike、11 个 Lob、9 个 Field；其余 43 家在计算分母前即被排除。
- 影响：若按 owner 原话在查看全部预设时逐家比较出招，扑击、闪现、号令、光环等无法通过陈列观看。当前实现的三类重招演示入口可达。
- 建议修复与验证：为遗漏招式增加无伤害的表现演示，或逐类明确转交哪一项家族实战用例，并让界面列出跳过的家族与原因。在足够空地摆出全家族，两个模式对 89 家逐一给出可核验结果。

### CR-2026-12-02-006 · P2 · SAFE · 第四轮余项把货堆长虫的整步记成已通过（已更正）
- 定位与证据：FIX_TRACKER.md 第四轮余项九条“已被上午修复覆盖”（写账时第 32 行）；20261202_043102_040/manifest.json → BEST_AUTO_FAM_WH_LAIR_STACKWORM。历史 L3。两次 show_member、名字和招式断言均 PASS，整步 result=SKIP，reason=owner_review_pending。第四轮原 52 红在第五轮为 24 PASS、13 FAIL、15 SKIP。
- 影响：把技术断言通过写成整步通过，会漏掉画面签核。
- 建议修复与验证：台账分别记录取景结果、整步结果和 owner 图片结论，并列出 run ID。逐 ID 对齐两轮 manifest，只有 owner 评图结论到位才能关掉该项。

### CR-2026-12-02-007 · P2 · SAFE · 外观方案家族表与招式名册仍含过期状态（已更正，772 保留枪械底模）
- 定位与证据：docs/design/bestiary/百兽化外观方案-2026-12-02.md:24、72、109、116、148、165；同目录 名册与经济表-2026-11-30.md:96；Bestiary/BestiaryCatalogBuiltIn.cs:615；Bestiary/BestiaryAbilityRules.cs:378。L1。第五批状态段已更新，但家族表仍将弹弓等列为待做、信鸽列为云雀；名册仍将捞钩列为命中附带。夜班保安那行把警棍 772 交给 weapon，当前 JSON 没有该字段，兜底也无该家族映射。
- 影响：维护者可能重复制作或按旧机制验收。夜班保安是否继续持枪仍需产品决定，不能仅凭设计表改成近战。
- 建议修复与验证：标明历史提案并给出当前决议和接线键，更新现行名册、家族表与知识库状态。单列 772 的实现或保留现状理由。对照当前 JSON、内置表、招式表和最终模型，检查全表的待做标记。

### CR-2026-12-02-008 · P2 · SAFE · 第四轮台账将最后一次 manifest 刷新写成最后一次实际执行（已更正）
- 定位与证据：FIX_TRACKER.md 第四轮 52 红“证据”（写账时第 69 行）；BossRushValidation_20261202_025042_525.log:454–456、459；Player.log 中 recovered_run=20261202_025042_525。历史 L3。manifest 有 186 条，到 P4_ENTER；同轮逐步文本随后还记录 P4_GIFT、P4_PRIME 两条 PASS，合计 188 个有结果的玩法步骤。后续 Player.log 记录第四轮在基地恢复读回 PASS。
- 影响：52 个失败项不变，但交接会遗漏两项通过及第四轮恢复证据。第五轮的 PENDING_RECOVERY 不能转记为第四轮状态。
- 建议修复与验证：台账同时注明 manifest 最后落盘位置、逐步日志最后完成位置及按 run ID 归属的恢复结果。分别核对 manifest、逐步 log 和下一次启动的 recovered_run，不覆盖原始文件。

### CR-2026-12-02-009 · P2 · SAFE · 中英文百兽志站点页和新增知识库段落存在混合换行（已修并验证）
- 定位与证据：wiki-site/docs/systems/bestiary.md:11；wiki-site/docs/en/systems/bestiary.md:11；.qoder/repowiki/zh/content/高级功能/鸭科夫百兽志.md:1171；wiki-site/scripts/sync-content.mjs。L2 逐字节计数。两份站点生成页各含 97 个 CRLF、34 个单 LF；知识库在 14:38 快照还是 1170 个 CRLF，交付前另一个写入方追加的第五轮 8 行为 LF。
- 影响：违反本次一致换行要求，容易造成噪声差异。渲染异常未获证实。
- 建议修复与验证：对站点通过生成器在输出处统一换行，知识库只统一新增段落；保留实际文字和原有无关文件。对实际生成页和专题文档逐字节核对，运行站点构建和导航检查。

### CR-2026-12-02-010 · P1 · COMPAT · 偷取后通知失败与出击销毁均可丢失失物账（已修 L1/L2，待 L3）
- 玩家入口与影响：小偷贴身摸包 → Steal。旧实现先摘下原件再迁场景、标图钉，任一后续回调抛错可返回 -1，物品已不在玩家包内。出击 Dispose 在最后一次 ReturnAll 失败时也会把 open 强制清零。
- 修复定位：Bestiary/Mechanics/BestiaryLostItems.cs 的 Steal、SendBack、Dispose。以实际归属接管原件后先记账。出击关闭时，普通归还未交付的余量经官方 PlayerStorage.Push 直送待领取区，核对同实例收据。两个去向都没收到时留下未结计数，在当前场景恢复可拾取原件。
- 复验：tests/fixtures/BestiaryRules/LostItemTests.cs 的 DetachedItemKeepsCustodyAfterNotification、CloseConfirmsBufferOnce、ClosePreservesFailedCount。现场仍需同轮比对背包、仓库和待领取区；旧报告中 327 与 500014 的差值归因仍为 UNVERIFIED。

### UNVERIFIED 与历史 L3 归属

- 余项九组以两轮 manifest 的步骤 ID 对齐。第五轮与第四轮原 52 红交集为 24 PASS、13 FAIL、15 SKIP。P5_LEAP、P11_MIMIC_LS、P11_MIMIC_WALK_UP 和货堆长虫的技术断言有通过，整步仍待 owner 评图。P5_FLANK / FARM_CLEAN、P11_MIMIC_WH / HIT 仍有取景失败；旧证据不能解释 HIT 第四轮同族消失。Needs runtime smoke。
- P11_THIEF_LS 与 P11_VEIL_DOWN 两轮原表均要求 kill:…:2，当前表为 1。P11_FARM_LEAVE 第四轮 327 少 3，第五轮 500014 为 3→2；新日志与计仓口径已接，旧记录没有逐件最终归属。不得据此认定实际吞物或已经修复。Needs runtime smoke。
- 雷光幽灵第五轮在观察施法前取景失败。天空岛自然首刷 120 秒、自然拟态 150 秒超时；另一个写入方已更新 F3、试验用例、FieldAdventureRoute 以及同日第五轮台账。未取得这些改动之后的同版 L3。
- 头盔与耳机同挂 HelmatSocket（官方 CharacterEquipmentController.cs:107、118）；HideOfficial 判直接子节点 ItemAgent。是否有本批生物实际同时生成应保留的耳机待定。缺照片的家族比例、朝向、迷雾、受击和掉箱仍由 owner 签核。
- 第五轮为 298 个已结束玩法步骤及 1 个未判定。故事恢复 PENDING_RECOVERY；已有 AUTOTEST_RECOVERY PASS 对应第四轮 run ID。第五轮恢复需同 runId 读回。
