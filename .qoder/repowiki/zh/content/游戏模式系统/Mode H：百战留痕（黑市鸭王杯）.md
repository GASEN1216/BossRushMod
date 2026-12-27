# Mode H：百战留痕（黑市鸭王杯）

2026-12-25 押注改成局内筹码、押背包物品下线（COMPAT / SCHEMA+，L1/L2）：
- 起因：玩家反馈鸭王杯收益太高、机械雪人那一边尤其好赚。押自己的钱时单场上限跟着余额涨，钱越多一季赚得越多。owner 定：「弄个局内赌注，初始给 xxx 钱，然后结算时最多给 2w 钱给玩家」「那个抵押物品的可以去掉了」「别重拟合了，纯代码即可」。
- 口径（`ModeHConfig.SeasonStartingChips` = 10,000、`SeasonCashOutCap` = 20,000）：每季开局发一份筹码，押注输赢只动筹码，不动玩家的钱，不收入场费。单场上限 = `min(筹码, floor(筹码 × 预测胜率‰ / 920))`，即赢了拿回的不超过手上的筹码。第六场有战报后，筹码超过开局数的部分 1:1 换成钱，封顶 20,000，每季一次；没打完（放弃赛季）不换。
- 账目：`ModeH/ModeHCashBetService_Chips.cs`（同一个静态类的 partial，拆开只为行数预算）。筹码记在原押注账本里：`kind = KindChips(2)`，`chipRunId` / `chips` / `cashedRunId` / `cashedAmount` 为 v3 内的可选字段。`TryReserveChips` 把筹码挪进 `amount`，`TrySettle` 赢了 `chips += 赔付`，`TryRefund` 退回 `chips`，三步钱数恒为 0 仍走 `Commit` 强制落盘；`TryCashOutSeason` 照 `Commit`「先账本后动钱、同批落盘」发钱。筹码不进 `runNet`。
- 余额不足以容纳奖金时，把已完赛盈利计入 `pendingChipTotal`。它独立于下一季的筹码，`pendingChipRunId` 和 `pendingChipAmount` 记录最近一季，防止重复累计。重载和换季会尝试补发，确认本季已兑付或应付已保存后才能覆盖战报。一次账本写入失败时先在同一批次重试，避免别的存档操作只保存了新余额。
- 旧赛季无法继续时，正式版确认框和恢复页按同一份账本提示后果。有战报按结果结，没有开战退旧押注，开战后缺战报则按输处理。未完赛的筹码不兑付。
- 接线（`ModeHRuntimeModule_BetFlow.cs`）：押注行 `AppendCashBetRow` 是「不押 / 筹码 33% / 66% / 自选」，自选的滑条挂在同一行（原「更多」展开行删掉）；锁盘 `ReserveStandingCashBet` → `StandingChipsFor` → `TryReserveChips`；换钱入口 `CashOutSeasonChipsIfDue`（要求账本筹码属于存档里的这一季、`HasFinalMatchReport`、没有挂着的押注），三处调用：`SettleCashBetForMatch` 结完当场、`FinishSeason` 离场前、`ReconcileCashBetOnRestore` 的 finally（读档 / 换档 / 进图补换）。结算页 `AppendChipReportLine`、本场总结 `DescribeSummaryChips` 写手上筹码与换到多少；名人堂净赚 `ComputeGroupSeasonNet` = 这一季筹码能换到的钱（加上更新前已结清的押钱净额）。
- 下线：押物品选择页（`ModeHPage.ItemBet`、`BuildItemBetPickerPage`、`CreateItemBetGrid`）、「更多」展开行、押物品入场费文案。`ModeHItemBetStake.cs` 与账本的 `TryReserve` / `TryReserveItems` / `TrySettleItems` 保留：旧档里挂着的押钱 / 押物品还要照原规则结清或退回，`SaveFailureRecovery`、`ModeHItemBetLedger` 也用它们守三种押法共用的结清、退回与 `Commit`。
- 没改：战力表 `ModeHGroupPowerTable`（owner：不重拟合）。已有 493 场标定数据里，机械雪人多的一边实赢 65%、报价 57%；`Cname_StormBoss5` 81% 对 63%，`Cname_IslandBoss` 76% 对 63%。这几只仍然被低估，押它们照样更容易赢筹码，但一季能换到的钱封死在 20,000。
- 模拟（同一批标定数据，只读）：开局 10,000、封顶 20,000 时，普通押法一季平均换到约 1,600～2,900，到顶的不到 12%；专挑被低估那一边押的约 9,800。
- 兼容：旧版本（含联机版同步到的 2.8.3）读到 `kind = 2` 的账本会拒读并停在写屏障上，那个档在旧版本里押不了注，升级后恢复；不会把筹码当押金赔出真钱。
- 守卫：`ModeHCashBetGuard` 第 9 节（玩家入口不得再押钱 / 押物品、筹码三步钱数为 0、单场上限、换钱条件与封顶、接线、存档字段，全部带内存变异探针）、`ModeHPrematchDeclutterGuard`、`ModeHPrematchPresentationGuard`、`ModeHSessionSummaryGuard` 同步。执行回归：`ModeHItemBetLedger` 第 11 节（抽取的筹码账本对内存钱包）、`SaveFailureRecovery` 的 `ChipSeason`（真账本、真 `Commit`：押注不动钱、没打完不换、到账被拒可重试、至多一次、封顶）。
- 名人堂比筹码（同日追加，owner：「只改名人堂」）：筹码赛季入堂记这一季最后的筹码，不封顶（封顶的只是换钱，换钱不清筹码）。记录仍用原 DTO 和三段记分 `group:押中:场数:成绩`，在原先恒为空串的 `anomalyId` 上写 `ModeHGroupHallOfFame.ChipTag`（`chips`）作记号；名人堂信封整份算摘要，不能加字段。`CompareRank`：筹码赛季排在前，先比筹码、再比押中场数、再比先后；不带记号的是押真钱的旧赛季，排在后，照旧先比押中场数再比净赚。满员淘汰走同一个比较，最高纪录挤不掉。入堂成绩由 `ModeHRuntimeModule_BetFlow.cs` 的 `ComputeGroupSeasonScore` 定：净赚里只有筹码换的钱时算筹码赛季；旧档里这一季押过真钱的仍记净赚、不带记号。名人堂页筹码赛季写「筹码 x」，旧赛季仍写「净赚 ±x」；赛前页押注行末尾写「· 最高 x」（`DescribeBestChips`，取名人堂里筹码赛季的最大值，没有就不写）。旧版本读新记录时三段照常解出，只是把筹码显示成「净赚」。守卫 `ModeHCashBetGuard` 第 10 节（带内存变异探针）；回归 `ModeHGroupRoster`（排名、淘汰、最高纪录）、`SaveFailureRecovery` 的 `HallOfFameScore`（不押、赢过上限、换钱前后、输、旧档混押）。

2026-12-12 押注复核（COMPAT）。中断重打时，战报与名人堂沿用账本冻结的预测胜率。旧账本没有冻结分母时沿用其原赔率档。自选上限在入场费向上取整时精确到元，例如余额 10,502、预计返还倍率 x1.02 时，最多能押 10,000。能否接收返还按扣掉押金和入场费后的余额计算。勾选零估值物品仍收最低入场费 500，选择「不押」免费。对应检查见 `ModeHCashBetGuard` 与 `ModeHItemBetLedger`。

2026-12-09 押注钱来得太快：龙王系数、预测胜率报价、入场费、实测战力表、百兽志与小明进池（COMPAT / SCHEMA+，L1/L2 + 隔离进程 L3）：
- 根因一（龙王）：官方 `Health.Hurt` 对 AI 打 AI 的伤害乘「攻击方 ÷ 受击方」的 `aiCombatFactor`。鸭王杯的官方 Boss 在 `ModeHSpawnBridge` 统一是 1，但焚天龙皇、龙裔从官方 `Boss_Red` 克隆来是 30，女巫从 `Ghost` 来是 1.2。隔离副本实测龙王单只 16 秒打光 25 只官方 Boss，自己只掉 14% 血。改法：`ApplyGroupCustomCombatFactor`（`ModeHRuntimeModule_GroupFlow.cs`）按 `ModeHGroupConfig.CustomAiCombatFactor` 改托管工厂单独克隆的 runtime preset，龙王 2，龙裔、女巫 1；女巫的幽灵随从用官方共享 preset，不碰。守卫 `ModeHGroupCombatFactorGuard`。
- 根因二（赔率）：原先赔率只看两队战力差落在哪一档，档位的假定胜率是拍的；战力本身按「生命 × 伤害」公式估，和实战差得远（风暴 Boss 5 公式 308、实测约 960；街机 Boss 公式 557、实测约 170）。押看起来弱、其实强的那边，长期就是赚的；自选金额能押到钱包上限，几把滚到几百万。
- 实测战力表 `ModeHGroupPowerTable`（switch 常量表）：隔离副本 2 倍速连打 210 场随机两队（红蓝战力比 0.6～1.6，含百兽志与小明），记谁赢和每只的输出、血量。模型：一边赢的概率 = 我方合计^K ÷（我方^K + 对方^K）；每只的对数战力向「实测每秒输出 × 血量」估值收缩（σ = 0.25，五折交叉验证选），缩放到官方 Boss 平均约 224（场次战力目标的单位不变）。表里没有的按 `ComputeOfficialPower` 公式估。脚本与原始对局在 `docs/guides/isolated-sampling/modeh-calibration/`（私有同步，README 有复跑命令）；要重标就重跑同样的批量对战再生成这张表。
- 自定义 Boss 同一口径：龙裔 360（58 场）、女巫 930（42 场）；龙王单挑一群 30 场，对面 2900 以下 19 胜 1 负、3000 以上 1 胜 9 负，取 3100（`DragonKingPower`）。同日早先按公式战力粗测的 4200 是同一个强度，只是口径不同。
- 报价 `ModeHGroupOdds`（`ModeHGroupRoster.cs`）：押的那队预测胜率 = 上面的模型，K = `WinModelExponent` = 7，夹在 80‰～900‰；赢了拿回 = 押金 × 920 ÷ 预测胜率‰。K 同日先按标定批次的留一折回测取 6；按正式抽队另打的 101 场（`prod1`）里热门实赢 76 场，6 把热门报低了，「只押稳的」一季七成人小赚。于是先改成 8（`prod1` logloss 0.529 对 0.540）。抽队收窄后按新规则再打 150 场（`prod2`），强弱差小时 8 把强弱算大了，押冷门反而小赚；两批合计 251 场 K = 6 / 7 一样准，定 7：押热门、押冷门每注都亏约 12%（含抽水与 5% 入场费）。锁盘时 `EnsureGroupOddsQuote` 写 `_groupLockedWinPermille`，`ReserveStandingCashBet` 经 `LockedGroupWinPermille()` 传给 `TryReserve` / `TryReserveItems` 的 `quotedWinPermille`，作为账本冻结的赔付分母；旧赔率档（DTO、分档统计、名人堂）取 `TierFor` 最近的一档。群战不再走「分档实际胜率自动下调」（单挑版仍走）。
- 入场费（owner：「要收入场费，避免一直保守也能稳步增长」）：`ModeHConfig.CashBetEntryFeePermille` = 50（先定 30，留出验证押热门只亏约 2%，owner 同日提到 5%）、`CashBetEntryFeeMin` = 500，押物品按估值算，向上取整到 10。与押金同批扣（押物品时只扣入场费），写进账本新字段 `fee`（可选字段，旧档缺省 0）；结算赢输都不退，只有 `TryRefund`（放弃赛季时没开打的）连押金一起退；自选上限 `MaximumStake` 给入场费留出余额（`StakeAffordable`）；名人堂按季净赚、本场总结、季内净赚都扣它。守卫 `ModeHCashBetGuard` 第 8 条。
- 抽队：红队按蓝队战力 × 0.83～1.2（对数均匀，±5%、至少 ±60）抽（同日由 0.75～1.33 收窄，owner：没意思的局尽量少），K = 7 时热门预测胜率都在 85% 以内；龙王局那一群按龙王战力 ±5%。
- 进池：小明（`Character_Ming`，宿主 Boss 表为了波次刷怪排除它）单独补进；百兽志的普通家族（普通 / 夜行 / 天气 / 稀有 / 精英槽位、没有自制身体，共 58 种）经 `ModeHGroupBeasts`：官方底模克隆 + `BestiaryActors.Tune`（缓存到模块销毁），走官方生成事务，生成后 `Outfit` 换装并套体型；不挂 `BestiaryMember`，不进百兽志计数。每队最多 6 只（`MaxBeastsPerSide`），不算进场次战力目标的平均。家族招式要靠出击里的百兽志生态，鸭王杯没有，只带数值、外观与固定武器。巢穴主、红月团、斥候、风痕、拟态、群飞与自制身体的不上；日蚀花冠、沙暴冠军与丧尸 Boss 和玩家 / 宿主运行时绑死，也不上。
- 验证：回归 `ModeHGroupRoster`（报价单调、上下限、红蓝比 0.79～1.25、热门胜率超过 85% 的局不超过 3%、百兽志每队 ≤ 6、小明只进一次）；隔离副本按正式抽队规则跑验证批次（见 FIX_TRACKER 同日条目），赛前页文字检查与截图。
- 快捷档（owner：「不要写死金额，去掉一个，一个押本钱 33%、一个 66%」）：`ModeHConfig.CashBetWalletPercents = {0, 33, 66}`，按钮上直接写算出来的钱数（owner 追加：不写百分比）；`ModeHCashBetService.StandingAmountFor(odds, quoted)` 按开打锁盘时的余额算（`WalletShare`），再按本场 `GetMaximumStandingAmount` 封顶，所以押低胜率一边时 66% 也可能只押到上限；锁盘 `ReserveStandingCashBet` 用锁定的赔率与预测胜率算金额。
- 押注区（owner 选方案 A）：
  - 押哪队改成点队伍列头：`ModeHPageContent.PlayerSidePick` / `EnemySidePick` 交给 `ModeHUIPages.CreateSidePickHeader` 画，去掉「押哪边赢」一行。沿用押注、记了方向时列头不能点（`BuildGroupSidePick` 的 open）。
  - 押注行是「不押 / 两个金额 / 更多」。自选金额和押物品收进「更多」（`_betMoreOpen`，纯界面状态），展开的一行排在押注行上面。
- 复审整改（2026-12-09，CR-2026-12-09-012～014、024）：押物品时另扣的现金入场费写进模式行、押注后缀和选物页正文（`DescribeItemEntryFee`）。名人堂「冷门」改看锁盘时押的那队预测胜率：每场结果串尾带 `|wp<千分比>`，赛季记录 `maxOddsWin` 存 10000 + 押中场次里最低的预测胜率‰（不加 DTO 字段，`ModeHCanonicalDigest` 不变），低于 50% 才叫冷门，倍率按当时报价格式化；旧档的离散档按 `CashBetAssumedWinPermilleByOdds` 换算（`ModeHGroupHallOfFame.TryGetUpsetWinPermille`）。两档快捷金额封顶后合成一个按钮时，点已选中的那个保留当前档位，不再改成第一档。百科把 0.83～1.2 写成抽取目标，注明凑出来实际约 0.76～1.27。
- 不改：抽水 8%、名人堂规则；两队仍只在运行时，中断重进照旧重抽。

2026-10-13 独立复核补记（L1/L2）：准备与已付款资格绑定玩家及付款时资产身份；同一连接切槽不能继承旧槽准备，旧场待确认结果保留原选择、赔率与目标资产。个人退出结清自己的押注，不关闭其它观众的共享比赛；下一场先到不会把旧场待到账收益自动判为弃赛。房主接受拍铃时同时确定本场操作者，避免沿用上一场客人的控制身份。控制租约只有本机实际绑定镜像、房主收到有效输入后才算确认，丢失的状态重发，超时或释放归还 AI、相机和输入状态。

当前正式默认群战按钮不能作为旧版 ERROR 操控的验收入口。控制桥的执行回归覆盖确认、输入鉴权、重试和归还，但没有确认可达的 Dev ERROR 入口时，人工验收中的 `H_CONTROL` 必须记为未执行；不能根据群战拍铃推断已验证 ERROR。资产账本、观战退出与场景时序仍需真实多机验证。


2026-10-13 联机扩展（COMPAT / WIRE+ / SCHEMA+，L1/L2，L3 待验）：房主生成两队和裁决比赛，所有房间成员共用对阵；第一人准备后锁住阵容，每人本地冻结选择和付款，全部成员真正到场并确认后统一开赛。客人只建立临时公开比赛投影与自己的观战租约，不保存房主 Season。中途加入可观战，下一场参与；个人弃赛只结清自己的押注。各人可切换观战对象，共用的一次拍铃由房主执行。房主维护远程观众中立/无敌状态，结束后归还原状态。

个人联机凭证使用独立 `BossRush_ModeHCoop_v1`，实际现金与押品继续走原账本和原赔率。结果收据支持重试、重复去重和个人名人堂；下一场的世界快照先到时，不把上一场未到账的赢注误判弃赛。房间进程退出后的未落盘网络收据不属于已验证恢复能力。`tests/fixtures/ModeHCoop` 执行生产准备屏障、命令与完整个人凭证逻辑，覆盖 16 人等待、断线、迟到、失败付款与重复结果。真实观战镜头、输入租约、跨机器存盘和收益仍需实机验收。

源码入口：`ModeH/ModeHRuntimeModule_Coop.cs`、`ModeH/ModeHCoopLedger.cs`、`Common/Coop/BossRushCoopControl.cs`；统一契约见 `docs/contracts.md` §14 与知识库《联机适配》。

2026-10-07 独立复审（COMPAT / WIRE+，L1/L2）：正式账户付款的官方 `Pay(Cost)` 预检仍把背包现金相加，接近 long 上限时会溢出误拒。押注 Commit 仅在该和超限时走已核对下界的 `Add(delta)`，普通金额保留原付款通知；只扣本金、不扣现金物品、冻结赔付与一次结算不变。`SaveFailureRecovery` 钱包替身补此官方语义，移除边界分支实际转红。H 的唯一物理写点与共享内容引擎同时复用 `BossRushSaveFileThrottle.RunSaveFile`，只释放本次同步异常留下的官方 saving 闩，保留 pending 并按现有协调器重试；不接管官方自己触发的保存，也不读取或迁移玩家档。详见 `docs/contracts.md` §7.1。

2026-10-07 独立复审（COMPAT，L1/L2）：押注账本单次键写 / 回读失败会使共享 store 的故障标记保持到销毁，原 Tick 因此无法完成保存和结算。`CashBetJournal` 现在只在故障时按秒重试，替换 store 前先校验同槽 accepted 记录，新 store 无缓存时先订阅再接回记录；原协调器、冻结赔率、现金与实物快照义务继续保留。换槽重载新槽，不迁入旧本金或奖品。现金锁盘／结算和实物已送达后的故障均由真实生产回归覆盖，重启不重复扣赔或发奖。

官方 `EconomyManager.Pay(Cost,true,false)` 的前置检查仍固定计算账户加背包现金，极大账户会因该加法上溢而拒付。正常扣款继续走 Pay；只有 Pay 返回 false、账户原额未变、且确认正数背包现金导致 long 加法上溢时，才经官方有符号 `Add(delta)` 完成账户扣款，随后复用既有事后金额核对和同批保存。`SaveFailureRecovery` 读取现装 Core IL 核对 API，并覆盖携带现金的 long.MaxValue 钱包、普通拒付、已扣款后的 false／通知异常。未执行真实游戏钱包与磁盘故障注入，L3 仍待验收。

2026-10-06 自选押注（COMPAT / SCHEMA+，L1/L2）：保留不押 / 1,000 / 5,000 / 20,000 快捷档，赛前增加「自选金额」，取消 20,000 固定上限。真实返还倍率为 `920 / 假定胜率‰`，最大本金为 `min(钱包, floor(钱包 × 假定胜率‰ / 920))`；例如余额 100,000、倍率 2，最多投入 50,000，锁盘只扣 50,000。滑条只使用 0..10000 整数进度，金额用 decimal 安全换算为 long，最右端精确取上限，小钱包也可选。读数显示投入、当前上限、获胜返还与净收益，拖动不重建页面。锁盘再验钱包、倍率和 long 容量，冻结本场赔付分子 / 分母；重进或校准变更不能改写已押本金和返还。原 8% 抽水及返还向下取整到 10 的规则保留，小额赢注返还 0 时仍记录为赢。UI 复用 `Common/UI/BossRushUISlider.cs`，丧尸休息时长同样复用原样式。游戏内指针、长金额布局与实际保存时序仍待 L3 验收。

2026-10-06（COMPAT，L1/L2）：场景入场等待还需确认 A* 实例存在且扫描完成，再进行随机擂台选址。旧门只等主角、活动场景与官方 `AfterInit`，暂时无法查询导航会被选址直接判成无安全擂台而退票回家。复用现有 30 秒超时和两帧稳定判据，等待期间不获取租约、不反复选址、不改变保存或退款顺序；`ModeHSceneEntry` 覆盖扫描中保留入场请求、扫描完成后只开局一次。

2026-09-30：模组 Boss 战力改为龙裔 1500、幻影女巫 500、焚天龙皇 2000（`ModeHGroupConfig`）。

2026-09-29 第四轮（COMPAT，L1/L2）：龙裔在鸭王杯里用 `RefreshPlayerReference()` 把「玩家」引用换成 AI 锁定的对手，二阶段弹幕与燃烧弹朝对面放；龙皇阵营模式下有攻击循环 / 自定义射击心跳看门狗（`TickFactionLoopWatchdog`），循环被静默停掉时重开并打警告。

2026-09-29 第三轮（焚天龙皇，COMPAT，L1/L2）：阵营模式下龙皇攻击循环不再等 1 秒错峰；鸭王杯里龙皇血量 ×3（`ModeHGroupConfig.CustomHealthScale`）；冲击波不击飞看台玩家；「孩儿护我」龙裔落在龙皇脚下；召唤物进 `ModeHGroupBattle` 单位表（`IsAuxiliary`、`SummonedBy`），可切观战、被索敌改打对面；龙皇飞天期间 `IsInChildProtection` 为真时不被锁，正锁着它的优先改打它召唤的龙裔。

2026-09-29 owner 实测第二轮（COMPAT，L1/L2，实机待验）：
- 两队一起抽、一张赛前页：蓝队（左，Teams.scav）与红队（右，Teams.wolf）同时摆出，玩家选押哪队（`_groupBetOnRed`，锁盘时冻结为 `_groupLockedBetOnRed`，结算按「押的那队赢且没投降」判胜）；「换一批」两队一起重抽，页面标题固定走 ModeHUI 同页刷新，不再闪。原「就这队」一步取消。
- 战力与人数随场次爬升：蓝队按 `ModeHGroupConfig.MatchPowerScale`（官方平均战力 × 4 / 6 / 8.5 / 11 / 14 / 17.5，±8%，3~20 人）抽，红队按蓝队配平（差 ≤ 500）；官方 Boss 允许重复，自定义 Boss 每队至多一只；焚天龙皇战力 2000，另两只 1000。
- 刷进墙：站位点除吸附 A* 节点外，再要求身体胶囊不碰墙 / 半高障碍、锚点到该点无墙遮挡（`ModeHGroupFormation`），合格点不够时循环复用。
- 同队误伤：`ModeHFriendlyFireBarrier` 在开打到分出胜负之间上膛，由 `Patches/Combat/ModeHFriendlyFireReceiverPatch.cs`（DamageReceiver.Hurt 前缀）拦同队、非玩家、非自伤的伤害；不动冻结签名的 Health.Hurt 前缀链。
- 血条队伍标识：`ModeHGroupTeamTags` 经统一血条补丁（与划地为营同一个 LateUpdate 后缀）追加「- 蓝队 / - 红队」，蓝 = RarityRare、红 = DangerText，对照页列头同色。
- 观战切换：A / ← / 鼠标左键上一个、D / → / 鼠标右键下一个、W / ↑ 蓝队、S / ↓ 红队（指针在界面上、暂停或确认框打开时不切）；镜头先跟押的那队。
- 焚天龙皇技能：技能释放 Pause AI 时保存原目标（`BossAIController.PausedTarget`，Resume 不传目标时还回去），以太长矛目标丢失时沿用最后瞄点不再抛异常，光束 / 身体碰撞认 AI 当前目标，岩浆烧范围内敌对 Boss（均只在 Mode E / 鸭王杯分支）。
- 名人堂「胜场」即押中场数，头号功臣按押的那队统计。

2026-09-29 owner 改版：群战（COMPAT，L1/L2，实机待验）：
- 玩法：每场选人页抽「本场左边出战的一群」（3~20 人，每场可换 3 批）→「就这队」后按战力随机配右边（人数由战力定，两边合计战力差 ≤ 500）→ 双方对照 + 押注 → 两群同时上场互殴 → 结算；一季固定 6 场，不因输球提前结束；名人堂改成按「胜场 → 押注净赚 → 先入堂」排名，满员挤排名最末的一季。
- Boss 池 = 宿主 `BossFilterEnemyPresets` 里能在官方目录查到 preset 的全部 Boss + 龙裔遗族 / 焚天龙皇 / 幽灵女巫（战力固定 1000，每边同一只至多一只），不再受 `BossProfiles.json` 十二人名单与认证池限制。自定义 Boss 走 Mode G 的托管生成器，新增 `ManagedBossOwner.ModeH`（`CreateModeGManagedCharacterAsync` 在 ModeH owner 下不要求 Mode G run 状态）；三只 Boss 在 `ModeHRuntimeGates.IsModeHRunOwnerActive` 时与 Mode E 同口径只打 AI 仇恨目标，龙王召唤龙裔跟父 owner 走，召唤物经辅助契约登记并跟随召唤者阵营。
- 拍铃改为每场一次的全局天灾（陨星雨 / 导弹轰炸 / 全员加速 50% / 全员狂暴 / 回春 / 寒潮），双方一视同仁；陨石与导弹按每人最大生命比例扣血。单场 240 秒，到时比「存活者战力 × 剩余血量」。
- 「自己调整再开打」按钮注释掉；单挑版选秀 / 接力 / 口令 / 伤病 / 战痕 / 转会代码保留，经 `ModeHGroupConfig.Enabled` 分流后不再走到。沿用原冻结状态机、锁盘 DTO、押注账本、结算页与名人堂信封，**不加持久字段**：两队只在运行时（中断重进回选人页重抽），名人堂群战记录用 `archetypeId="group"`、`quirkId="group:胜:场:净赚"`、`signatureCommandId=头号功臣` 编码。
- 迷宫（冷库）进鸭王杯回基地：擂台选址原来只有严格档（绕路 ≤ 1.6 倍 + 3 m、看台直视擂台），拐角多的图 48 组全被拒；现加宽松档（绕路 ≤ 4 倍 + 20 m、看台不要求视线）兜底。
- 源：[ModeHGroupRoster.cs](file://ModeH/ModeHGroupRoster.cs)、[ModeHGroupBattle.cs](file://ModeH/ModeHGroupBattle.cs)、[ModeHGroupHallOfFame.cs](file://ModeH/ModeHGroupHallOfFame.cs)、[ModeHRuntimeModule_GroupFlow.cs](file://ModeH/ModeHRuntimeModule_GroupFlow.cs)、[ModeHMapSupportRegistry.cs](file://ModeH/ModeHMapSupportRegistry.cs)。回归：ModeHGroupRoster（3000 组抽取与排名）、ManualSeptemberReview（迷宫宽松档）；单挑版夹具经 `tests/fixtures/modeh_group_off.py` 关掉群战分流继续执行。F3 自动验收里的整备与 ERROR 用例在群战下记 SKIP。
- 下文各节描述单挑版，除押注账本、入场、恢复与名人堂持久化外已不是玩家流程。

2026-09-29 发布前审核第二轮（COMPAT，L1/L2，实机待验）：
- 押注跟着这一场走：看台退出、挂起送回基地后内存 owner 已清空，对账改看磁盘上同 runId 的赛季是否仍可续（`HasResumableSeasonRecord`），可续就保留押注到续赛；别的赛季或已结束的赛季照旧退回。
- 换档（`RestoreForSlotChange`）末尾按新槽代次补跑 `EnsureContentScanned`，内容闸不再在进程内换档后卡在未就绪。
- 擂台清场连休眠（inactive）原生角色一起清，只清已载入关卡里的角色，跳过 DontDestroyOnLoad。观战租约释放时阵营与无敌只要同一身体存活就还原，位置仍只在同一场景代次还原。
- owner 拍板：开战后不能白退押注。账本可选字段 `combatStarted` 在进入交战时记 1；看台主动退出先把本场押注按输结清（比赛仍可重打并重新下注），放弃赛季 / 换季对到已开战且无战报的押注按输结清，没开战的退回；技术中止、挂起、崩溃重进仍沿用。Mode H 刷出角色的 `Exp` 置 0，ERROR 互换期间受控选手的击杀不给主角经验。
- 建页抛错换成只带「返回基地」的兜底页（`ModeHRuntimeModule_MatchPages.cs` 的 `OpenPageFailureFallback`），兜底也失败就关页离场；名人堂暂存失败回滚缓存；战斗每帧的倒地判定、触发型战痕与 HUD 口令名不再拼字符串。详见 `docs/reports/reviews/2026-09-29-模式H发布前审核-第二轮.md`。

2026-09-29 发布复核补充（COMPAT，L1/L2，L3 待验）：
- 押品选择只保留角色直属物品，容器与其子项不重复估值；锁盘后形成父子关系时先收子项，避免子项随容器销毁后再扣现金。账本仍按身份认领，与列表排序无关。
- 旧仓库未就绪只推迟证据核对，不直接转人工介入；恢复页的押品取回、风险重扫和关闭不依赖 Season / run owner。放弃先按已有战报履行输赢，未决押注才退款，仍有财务义务时保留赛季。
- 已倒地选手不再触发见血胆怯，继续走接力；ERROR 还原先停止属于本次选手的官方控制动作，之后恢复控制，保留原枪槽。
- 初始、接力的嵌套协程及增援配装异常进入既有技术重试；源见 [ModeHRuntimeModule_SpawnRoutine.cs](file://ModeH/ModeHRuntimeModule_SpawnRoutine.cs)。完整证据与实机步骤见 `docs/reports/reviews/2026-09-29-模式H发布复核与验收.md`。

2026-09-29 发布前审核修复（COMPAT，L1/L2，实机待验）：
- 现金与物品对账在关卡就绪/晚启动时补做；已结束赛季没有运行 owner 时仍按保存的同季同场战报结算。实物押注与旧仓库移出/放回均核对实际数量、归属及槽位，官方“先改状态、后通知”的异常不再造成双扣、丢托管引用或销毁已交付物品。
- 选秀/签约故障耗尽重试后可挂起；早期恢复仍不能跳过准备直接开赛。生成期技术重试先停止主生成协程、回滚事务；挂起离场以 owner + 状态序号去重，跨季同序号可正常退出。
- 普通页面先构造内容，再复核 run、状态序号、场景及 UI 实例后提交，建页触发恢复时旧页不能覆盖新状态。
- 初始生成和接力共用 `ModeHRuntimeModule_SpawnRoutine.cs` 的协程异常边界，嵌套协程同样执行、捕获异常并释放；增援配装失败由生成事务回滚后同场重试。放弃确认会说明已有赛果按输赢结清，其余押注才退款。
- 观战状态写入之前登记补偿；原图刷怪器部分冻结失败照实际登记回滚，晚到实例恢复真实 created 原值。已销毁角色用 handle 双引用清死亡抑制登记。
- 远程受伤事实归当前登场者；高威胁核心击杀者独立记录，后续护卫击杀不覆盖；增援入场清掉前批临时终结标签。回归见 ModeHCombatRelease、ModeHMarketAudit、ModeHPlayerFlow、ModeHReviewFixes、SaveFailureRecovery；完整结论见 `docs/reports/reviews/2026-09-29-模式H发布前审核.md`。

2026-09-29 owner 实测修订（COMPAT / SCHEMA+，L1/L2，观感待 L3）：
- 赛前各页不再挂警告 / 说明文字：选人页去掉页头引导（`BuildDraftPageContent` 不写 `page.Body`）；赔率页不再打开顶部风险横幅（「……长期来看，庄家总是赢的」）；押注行只留余额 / 已押 / 估值，押物品页只留已选件数与估值；本场规则小字不再附「对面有狠角色」。`ModeHPrematchDeclutterGuard` 钉住。
- 调整页页签改为「阵容 / 配装 / 口令」，配装页左列首发、右列接力，各列是该选手全部基础装备 + 可换整备（`AddGearOptions`），与赛前对照页人物卡的装备一致。玩家每次点选按选手身份写入本槽独立 key `BossRush_ModeHKitPreference_v1`（`ModeHKitPreferenceLedger`，走 `BossRushSlotJsonStore`，旧档无 key 读出空表）；新建阵容先沿用上一场，没有（同场重开清空阵容、换赛季）再读账本，只取本季已解锁、可选、同槽一件、不超上限的整备。`ModeHLoadoutPreferenceGuard` 与 `ModeHPreparedEquipment` / `ModeHMarketAudit` 回归覆盖。
- 地图选择器里鸭王杯条目与 BossRush 同一句 `UpdateEntryThumbnailWithImage(uiEntry, mapConfig.previewImageName)`，不再按入口种类分叉、也不再清空 `fullScreenImage`（取代下文 2026-09-25 的横幅清除）。
- 新增「本场总结」（`ModeHSessionSummary`，纯运行时）：这一趟里出了结算的场次、每场押注账本快照（锁盘前、结算相位、原样退回时抄）、技术中止、名人堂；赛季结束或观战退出回基地前，在关停清状态之前组装（`BuildSessionSummaryContent`），用结算页版式弹出，唯一按钮「返回基地」（ESC 同），点完才 `SafeExitFromModeH`；弹不出来、F3 自动验收在跑、这一趟没有事实时照旧直接离场；官方途径离场只给「关闭」；场景被切走时自行收起。放弃赛季后有原样退回也给一张只能关闭的总结。`ModeHSessionSummaryGuard` 钉住。

2026-09-28 修复（COMPAT，L1/L2，完整六场待 L3）：选人页移除风险警告，开盘动画及等待分支删除，倍率保留在赛前对照页；锁盘与押注成功后直接生成。调整页同时列出选手身上的全部基础装备和可用替换装备，基础装备按实际槽位标记「已带上」，点击基础装备会撤掉该槽的替换；页签件数取同一份装备预览。每次修改随 Season 保存，新一场按 profileId 沿用上一场装备，换首发时装备跟选手走。

Season 暂存现在深拷贝整个 DTO 和嵌套列表，避免官方保存忙时运行时继续修改原对象、旧摘要与待写内容失配。临时写入异常保留待写快照供重试；真实读回摘要异常仍进入保护。战斗帧或同帧节流的正常延期不再记成「落盘失败」，显式锁盘/结算仍要求真实写入。预览不装备用弹、实战每枪固定 240 发，低堆叠弹药可能耗尽临时选手原背包；装配器现在只为临时角色的备用弹按需增加容量，弹匣容量及冻结弹量保持原规则。生成技术重试与真实保存失败使用发布版日志，包含场次、阶段和具体原因。

最新提供的 Player.log 明确记录普通入场两次 `release_catalog_unavailable`，没有第三关或落盘失败的详细原因。排查发现预设查询仅依赖启动时的一次 Resources 扫描缓存；现在优先读取官方 `GameplayDataSettings.CharacterRandomPresetData.presets`，目录外条目再回退旧缓存，候选失败日志显示具体 key、失败资格及门槛。上述备用弹与待写快照故障已通过隔离回归复现和反向验证，不宣称已在该日志中直接证实。执行回归见 ModeHPreparedEquipment、ModeHMarketAudit、ModeHPlayerFlow、ModeHReviewFixes；本轮未启动游戏或读取玩家存档。

续做验证补充：ModeHPreparedEquipment 直接执行生产调整页选项生成与回调，覆盖八个基础槽完整展示、同槽基础/替换选中互斥、点回基础装备、保存后刷新、过期回调隔离及伤病槽过滤。ModeHPlayerFlow 使用空扫描缓存和同名失效 clone 验证官方目录优先，目录外预设保留回退；它只证明静态认证与入口接线，不证明实机六场可玩。

2026-09-25 玩家流程修订（COMPAT / SCHEMA+，L1/L2；页面观感与游戏内输入待 L3）：先选首发、再选接力，候选可刷新三次，锁定首发对象和装备预案保留。选人卡显示装配后的八项数值与同比例属性条，所有装备槽画图标。每场都先停在左右双方对照页，我方首发/接力、敌方每名选手均可逐项查看；押注固定在双方对照下方。选人页和上场战报页不提前下注。（「赛况 / 侦察」次级页已于同日晚些时候去掉，见下一段。）

2026-09-25 owner 实测修订（COMPAT，L1/L2；观感待 L3）：看盘 / 押物品 / 结算三页布局全乱的根因是 `ModeHUIPages.CreateScrollHost` 复用官方 ScrollRect prefab 时没有摘掉 content 自带的竖排布局与自适应高度，手动定位的卡片被压成一列；现在实例化后 `StripLayoutControllers`（DestroyImmediate，与 CodexView 同口径）。看盘页（`ModeHUIFighterDetails.CreateMatchComparison`）改成一屏：场次与胜利返还倍率一行、本场擂台规则一行小字，左右两列列头写合计战力，每名选手一张横卡（立绘 + 名字 + 右侧装备图标 / 下方八项属性格，双方同尺度；放得下两行四列就用高卡，否则一行八列矮卡，再放不下才滚动）。owner 拍板去掉「赛况 / 侦察」：`AppendReconLinesAndActions`、`ApplyRecon`、`AppendMatchPreview` 删除，`TryApplyRecon` 与 reconChoices 数据留在规划器里给旧档与执行回归用；`ModeHReachabilityGuard` 同步不再要求生产调用方。「自己调整再开打」直接进整备页签（`OpenLoadoutEditorFromBrief`），「完成」回到双方对照页再锁盘；整备页签下一行写当前首发 / 接力 / 口令，阵容页左列首发右列接力，配装页两列带官方物品图标。押物品页是整卡可点的物品格，选中格底色染主色、描边常亮主色。结算页按内容估高（`ResolvePanelSize`），奖品一排居中，战报单按行数收高。刷新候选 / 结算点下一场时不再先换成「准备参赛选手」占位页：已有页面时原页盖一块透明挡板（`ModeHUI.SetPageBusy`）等预案分帧备好再原地换内容，选人页新卡错峰升起一次；只有没开页面时才出占位页，占位页换正式页不重播面板打开动画。

候选与赛前首次装备预览由 `ModeHRuntimeModule_FighterPresentation` 每帧准备一名选手，完成后才绘制全部数字与装备；同页刷新命中本局预案。准备页允许返回基地，官方暂停时停止推进，离开相位、退出或销毁 UI 会取消协程，每次跨帧均复核 owner/phase，避免旧任务重开页面。侦察/押品子页状态随 UI 清理。

背包与穿戴物品都可选，含任务物品和零估值物品，容器携带内容一起押；押品选择是可滚动图标网格，穿戴状态、估值与选中态就近标出。倍率取双方同一份装配预案的战力，玩家越占优倍率越低；赛前界面显示实际返还倍率（ComputePayout 的比值），不把内部档号当成实付倍数。2026-09-28 起移除开盘动画，锁盘后直接生成战场。

胜利奖励只用物品图标与右下数量，整备奖励同样画图标。现金账本 schema 3 兼容 1/2，新增可选 prizeItems 保存完整奖品计划；pendingItems 清空后仍能重建奖励展示，旧档缺字段时不猜测类型。观战右侧投降/退出使用共享确认框并绑定当前 HUD；退出保留中断赛季，结束赛季统一经 SafeExitFromModeH 回基地。主要文件：ModeHUIFighterDetails、ModeHRuntimeModule_FighterPresentation、ModeHRuntimeModule_PreparedLoadouts。守卫 ModeHPrematchPresentationGuard 与 ModeHCashBetGuard 已做稀疏副本实跑转红和 SHA-256 还原；ModeHItemBetLedger 回归覆盖旧 schema 与奖品图标清单往返。


2026-09-24 F3 认证迁移（COMPAT，L1/L2，实机待复测）：普通新赛季与续赛在正式版、Dev 版均只调用 `TryUseReleaseCatalog`，入场直接选人；两席签约后沿原自动链停在赛前对照页。自动 F3 套件也模拟普通玩家入口，`MODE_H_PLAYER_ENTRY` / `MODE_H_PLAYER_REENTRY` 断言到达 Drafting 且未启动动态认证，再执行整备、ERROR 与六场赛季用例。

逐项生成、受伤、死亡与口令探针仅由 F3 → 玩法验收 →「鸭王杯逐项认证」按钮显式启动，要求 Dev 构建、专用测试档、当前停在选人页，且无其他验收、保存或场景加载。按钮先关闭 F3，再关闭 Mode H 选人页，依次释放两层暂停。完成、失败与「停止测试并返回选人」均回收诊断选手、恢复发布目录和原选人页；不创建新赛季、不重抽候选、不写赛季或认证缓存、不退票。关停及过图取消当前 owner，旧认证的迟到 finally 不能清掉新认证的句柄或 UI。旧的首次入场认证与缓存实测记录只描述历史版本，不再是当前玩家流程。认证驱动复用 `ValidationCoroutineStack`，嵌套协程异常同样清理并返回选人页，取消不记通过。整备页口令说明与候选列表共用兼容表判据，发布支持的效果正常显示。

2026-09-23 人工复查修订（COMPAT / SCHEMA+）：普通入口（正式版与 Dev 版）完成场景与租约就绪后，
`TryUseReleaseCatalog` 同步核对实际 preset、公开 AI 控制点与候选/原型/口令门槛，直接显示选人页。
逐 key 生成、受伤、死亡和口令保持率探针只由 F3 专项按钮显式运行，玩家不再等待「擂台准备中」。
沿用原报告和存档字段，兼容状态末尾追加 `ReleaseSupported=6`，与动态实测的 VerifiedBehavior /
ActionApplied 分开；报告静态来源为 `release_contract_v1`、耗时字段 0，旧枚举和 DTO 字段不变。
当前签名验证、实际生成失败的回收/同场恢复、真实资产屏障继续使用原路径。

同轮交战修复：Mode H 清掉原生追踪玩家后，没有给选手补对手，原生朝向、雨夜视角与围挡会让
无目标双方只等索敌。现在复用 `RefreshFireTargets` 的本场存活敌人扫描，为缺失/已死亡目标的
双方写入 `searchedEnemy`、`noticed`、`SetNoticedToTarget`；已有有效目标不覆盖，当前受控的 ERROR
选手、inactive 隔离对象和中立看台不参与。`StopAcceptingBell` 过去只在赛季取得观战租约时开启，
第一场结束/技术中止后永久关着；现每场成功进入 MatchFighting 时重开，HUD 与点击共用租约门。
`ModeHPlayerFlow` 执行真实目录、报告/兼容矩阵、补目标与开铃方法；静态接线由
`ModeHPlayerReadyGuard` 约束。离线证据为 L1/L2，选手是否真实开火、鼠标命中与完整六场待 L3。

2026-09-22 入场位置 owner 修复（COMPAT，CR22-012）：原生 `sceneLoaded` 只负责匹配 typed
intent 和调度等待。新开局与恢复赛季共用 `ModeHRuntimeModule_SceneFlow` 的单个协程，要求目标
scene handle、主角、`LevelManager.LevelInited`、`LevelManager.AfterInit`、`!SceneLoader.IsSceneLoading` 和
`!MultiSceneCore.IsLoading` 连续两帧就绪，然后才依次取得 arena/spectator 租约。等待携带
请求、场景、槽及入场代数，替换、取消、切图和 shutdown 会作废旧请求；旧协程不能清新句柄
或退新票。普通 custom 入场在调度前、协程起点和等待后都排除 H；认证已消费 intent 时仍按
活跃 H owner 排除，避免把看台搬回普通出生点。续赛遇 Storm B0/冷库的主图先通过官方
`LoadAndTeleport` 到目标子场景，保持旧赛季身份，不重复扣票或创建新赛季。
官方在 LevelInited 后还会等待 0.25 秒并最终 SetPosition，AfterInit 才是这一步已完成的依据，
两帧稳定不能替代 AfterInit。`ModeHSceneEntry` 执行真实入口/等待/Legacy 方法体的隔离回归；
物理、视野与九图完整对局仍待实机。

2026-09-02 F3 验收清理修正：`ForceResetStateForValidation` 复用完整的 `ReleaseRuntimeObjects`
逆序收尾，先保留 run 上下文尝试押品返还，再停止认证/生成、释放选手与两种租约、关闭 UI，
最后清空临时状态和 run owner。两种租约提供 `Release(sceneGeneration)`，不提供 `Dispose`。
此入口仅限 Dev；正式认证拒绝仍按 `AbortSetup` 退款离场，F3 在下个场内用例前恢复竞技场。
晚间完整报告的 H 拒绝后清理、场景恢复和最终泄漏差值已通过。

同日生产认证修正：`ModeHSpawnBridge` 已为独立 clone 打开非 Raid 图死亡，
`ModeHProductionCertification` 改为验证生成后 Health 的该标志，不再按原预设的地图保护标志拒绝。
两个诊断 clone 均走完整 DamageInfo 的 Hurt，并观察 IsDead 与实例受伤/死亡事件；
同步监听在 finally 退订。第三轮真实伤害出现空引用，静态检查发现已安装的击杀提示订阅
直接读取伤害来源；认证现由两只诊断 clone 互作攻击者，拒绝空来源、自身和主玩家，
避免认证计入玩家击杀提示。异常保留完整栈及事件状态，不能只看到 IsDead 就判通过。
第四轮不再出现伤害异常或逐 key 拒绝，但整体认证仍被口令门槛拒绝。

第四轮口令认证修正（COMPAT）：矩阵写入接口此前无人调用，只有 steady 自结算分量提供
1 条可用口令，永远达不到 3 条门槛。`ModeHCommandCertificationProbe` 复用生产适配器，
在双方诊断 AI 激活、无敌期间，对可读且可还原的字段跨至少 3 帧、累计 0.3 秒采样，
先读后重申，并验证还原；双方均通过才写逐效果证据。无目标/路径/技能释放遥测的点火和 marker
保持 ReportOnly。测量前绑定签名，缓存恢复合法逐效果而非相信口令聚合状态，恢复后再检查门槛；
报告也保留招牌口令结果。取消/异常会还原适配器并回收诊断角色，日志输出实际门槛失败原因。
8 个候选、5 原型、3 口令门槛不变；新流程经编译及模拟探针验证，整体首次认证和缓存仍待实机。

<cite>
**本文档引用的文件**
- [ModeHConfig.cs](file://ModeH/ModeHConfig.cs)
- [ModeHRuntimeModule.cs](file://ModeH/ModeHRuntimeModule.cs)
- [ModeHStateMachine.cs](file://ModeH/ModeHStateMachine.cs)
- [ModeHEntry.cs](file://ModeH/ModeHEntry.cs)
- [ModeHDraftController.cs](file://ModeH/ModeHDraftController.cs)
- [ModeHEncounterPlanner.cs](file://ModeH/ModeHEncounterPlanner.cs)
- [ModeHOddsController.cs](file://ModeH/ModeHOddsController.cs)
- [ModeHVirtualStakeController.cs](file://ModeH/ModeHVirtualStakeController.cs)
- [ModeHCommandController.cs](file://ModeH/ModeHCommandController.cs)
- [ModeHCommandAdapters.cs](file://ModeH/ModeHCommandAdapters.cs)
- [ModeHCommandCertificationProbe.cs](file://ModeH/ModeHCommandCertificationProbe.cs)
- [ModeHProductionCertification.cs](file://ModeH/ModeHProductionCertification.cs)
- [ModeHCommandCompatibilityRegistry.cs](file://ModeH/ModeHCommandCompatibilityRegistry.cs)
- [ModeHCombatControl.cs](file://ModeH/ModeHCombatControl.cs)
- [ModeHMatchRules.cs](file://ModeH/ModeHMatchRules.cs)
- [ModeHCombatTelemetry.cs](file://ModeH/ModeHCombatTelemetry.cs)
- [ModeHEventRouter.cs](file://ModeH/ModeHEventRouter.cs)
- [ModeHInjuryAndScarSystem.cs](file://ModeH/ModeHInjuryAndScarSystem.cs)
- [ModeHBattleSnapshot.cs](file://ModeH/ModeHBattleSnapshot.cs)
- [ModeHHarmonyPatches.cs](file://ModeH/ModeHHarmonyPatches.cs)
- [ModeHStandInPerformer.cs](file://ModeH/ModeHStandInPerformer.cs)
- [ModeHWarehouseStakeJournal.cs](file://ModeH/ModeHWarehouseStakeJournal.cs)
- [ModeHRewardTransaction.cs](file://ModeH/ModeHRewardTransaction.cs)
- [ModeHSeasonRewardService.cs](file://ModeH/ModeHSeasonRewardService.cs)
- [ModeHTransferMarket.cs](file://ModeH/ModeHTransferMarket.cs)
- [ModeHUI.cs](file://ModeH/ModeHUI.cs)
- [ModeHLocalization.cs](file://Localization/ModeHLocalization.cs)
</cite>

## 一句话

你不是选手，是经理人。签两只斗士，看懂盘口，全场只喊一嗓子，让它们替你打完六场。

## 进入方式与前置

- 由 `ModeHInteractable` 的擂台门交互进入，走 `BossRushMapSelectionHelper` 的
  typed pending entry kind（`BossRushPendingEntryKind.ModeH`），与 Mode G 互斥。
- `modeHEnabled` 字段与旧键 `BossRush_ModeHEnabled` 仅为兼容保留；Mode H 现属默认内容，
  不再注册总开关，并会在读配置后强制恢复为开启。
- 选人页、看盘页、赔率页都不显示风险警告（2026-09-29 起押注行也不再附输赢说明）；真押仓库物品时锁盘前的共享确认框仍写后果，`BossRush_ModeH_RealStakeRiskNotice` key 为兼容保留。
  2026-09-24 起文案改为押钱口径（「押的是你的钱……押金归庄家」，见下文「押钱」一节）；
  key 不变，`ModeHLocalizationGuard` 按新口径核对中英关键词。
- 五种拒绝原因（内容未就绪、地图不支持、展示资源缺失、旧模式冲突、生产认证失败）
  各自恰好退还一张预扣船票，退款是 `ModeHEntry.TryRefundPrepaidTicket()` 的唯一实现点。

## 一季的形状

```mermaid
graph LR
A["入口 / 发布目录检查"] --> B["五席试棚"]
B --> C["五选二签约"]
C --> D["落选三路分流"]
D --> E["第 1..6 场"]
E --> F["赛季结束 / 名人堂"]
D -.-> D1["回场签 → 第 5 场敌军核心"]
D -.-> D2["候签 → 第 2 场市场"]
D -.-> D3["撕票 → 本季永久移除"]
E --> E1["看盘 → 整备 → 赔率 → 锁盘"]
E1 --> E2["入场 → 拍铃 → 接力 → 终局"]
E2 --> E3["结算 → 战痕 offer → 幕间"]
```

- 六场，第一幕 1/2，第二幕 3/4，第三幕 5/6；第 6 场就是冠军赛，没有第 7 场。
- 每场最多 180 秒；到时判玩家失败，不补伤害、不伪造击倒。
- 市场只有两个窗口：第 2 场后（候签）与第 4 场后（特殊敌军资格）。
- **2026-09-23 历史玩家流程（已由本文开头取代）**：场景就绪后直接进入唯一的选人页，点一位即签主将、自动配接力并开打；
  每场「看盘 → 整备 → 赔率 → 锁盘」由自动链按默认值走完不停页，场间只有结算页一个「下一场」（转会窗口两键直达下一场）。
  状态机相位与上图一致，只是中间相位不再弹页。详见文末「2026-09-23」一节。

## 五席试棚（§17.2）

`ModeHDraftController` 一季只生成一次五名候选，且必须同时满足：

- 覆盖突进 / 远程 / 重装 / 消耗 / 残局五种公开原型各一名；
- 至多一名稀有异常；至少两名稳定型底色；
- `stableKey` 与 `profileId` 两两不同；
- 展示顺序由 `runSeed` 固定——**关掉页面重开不会重抽**。

候选不是运行时角色实例，只是稳定 key 的公开档案。签约顺序固定为“先主将、后替补”，
剩余三席立刻以固定种子做一次 Fisher-Yates，得到回场签 / 候签 / 撕票三张去向牌。

## 2026-09-18 生产复核：现行规则

本轮为 COMPAT / WIRE+。owner 已明确授权补齐擂台与敌军伤势并允许相应玩法、数值调整。
此前只有标签/赔率的条件现由 `ModeHMatchRules` 在本场临时参赛者上执行：

| 条件 | 实战 | 玩家决策 |
| --- | --- | --- |
| center_cover | 中央蓝圈（擂台半径 30%）内物理伤害系数 -25% | 争夺掩护位置；不是新增实体墙 |
| danger_edge | 橙圈（半径 65%）外每秒最大生命 2% 穿甲伤害；每人入场宽限 5 秒 | 可用时留 center 令回中；增援有独立宽限 |
| medical_limited | 每次实际正向生命增量减半 | 治疗和拖延收益下降 |
| narrow_cage | 双方近战伤害系数 +20%、枪械 -20% | 武器/首发选择；不改变导航网格 |
| open_field | 双方枪械伤害系数 +15% | 对射火力取舍 |
| residual_might | 每人入场前 8 秒枪械与近战系数 +20% | 首发、接力、增援分别利用窗口 |

全部规则对双方同等适用。位置与入场的动态优势不虚拟成固定原型赔率分。
`wounded_line` 的 `woundedUnits` 现在由同一规划 helper 分配给最高威胁者优先的计划槽位，
真实入场生命为 75%；侦察公开数量后按既有 woundedEnemy 权重计分。敌方的经理人胆怯/ERROR
仍不投影为实战能力，不再借这些字段改赔率。普通怪癖保留为履历，不消耗侦察；当前可选
侦察为伤病、批次、核心作战特点。旧 ID/字段保留，不迁移存档。

规则由 CombatControl 的本场 owner 持有，首发、接力与增援实际入场时幂等登记，收尾统一移除
Modifier、健康事件与区域圈。属性复用 `RuntimeStatModifierTracker`；医疗只订阅本对象的
`Health.OnHealthChange`，有递归门与对称退订；圈复用 `SkyIslandGroundRing`，不新建材质系统。
生产认证提前核对所需 Stat 和 Health 事件；缺可见标识时拒绝危险场，不能静默伤人。

口令、伤病、战痕的 AI 字段统一经 `ModeHFieldLayers` 合成：同一个 AI/字段只有一个真实基线，
任意窗口到期重算剩余层，最后一层恢复原值。无全局缓存，稳定重申不分配；条件标签比较不再
每次 Substring。首发不提供只能接力使用的 handoff，人数不可能满足的口令也不进入选择/锁盘。
畏强的五秒从实际最高威胁核心入场算起，核心未进场或已死亡不判畏强。

整备复用既有页面，按阵容/首发套装/接力套装/口令分区并分页，展示真实说明与限制。
护甲伤病的无效 kit 在摘要、赔率与实战之前统一剔除；结算显示战痕利弊、奖励说明与名声。
套装文案按真实物品槽、品质与配发弹药修正，不再许诺未实现的额外射速、视野或经验。

证据：生产源码执行回归、结构反向验证及 Windows 隔离正式编译，未获得本轮 L3。
真实 AI、区域圈观感、完整六场、ERROR 与实际帧耗须按本轮交付报告验收。

## 敌军计划与赔率（§17.5）

`ModeHEncounterPlanner` 在玩家整备**之前**冻结敌军计划，三层叠加：

| 层 | 内容 |
| --- | --- |
| 编制骨架 | 独兽 / 双煞 / 头领与护卫 / 猎群 / 接力队 / 远近交替 / 残阵 / 回场核心 / 冠军独兽 / 后程增援 |
| 进场剧本 | 斥候先行 / 开场压上 / 后程增援 / 远近交替 / 核心压轴 / 未知席位 |
| 擂台条件 | 六类双边实战规则，具体数值与接线见上节；只有中央掩护与危险边缘使用区域判定 |

威胁走廊按场次冻结为 `100 / 115 / 130 / 145 / 165 / 190`，同屏上限 `2 / 2 / 3 / 3 / 3 / 3`。
候选先过全局能力矩阵审计（不得同时封死五种原型），再过 roster-level veto
（存活合同选手中至少一名原型未被硬封锁）；连续 8 个候选都失败才以 `TechnicalAbort`
进入 `Recovering`——**始终至少保留一种合法排列**。

**抽签只从「本池真组得出来」的 (骨架, 人数) 里取**（2026-09-12，`CR-2026-09-12-003`）。
走廊下界是 `threatBudget × minFillPercent`，按**基础威胁和**编制，而单体威胁分只有 38..62，
于是一部分骨架档位在任何池子上都够不着自己的下界——第 6 场「冠军独兽」只许 1–2 人（上界 62 / 144
都低于下界 136 / 164）、第 3 场「接力队」的 4 人档、第 1 场「独兽」的 1 人档（除非池里有 62 分那位）
全属此类。这些空抽会吃光候选预算，并因为**对手池 =「认证池 − 本季五席」与签下哪两位无关**，
让整季被判「组不出六场」而玩家在选秀页怎么点都签不下去。

因此 `BuildCandidate` 的取值顺序是 **擂台条件 → 可行 (骨架, 人数) → 进场剧本**：
中间那步用与威胁修复同一条枚举（`TryFindLegalRosterSelection`，同走廊、同必选回响核心、
同擂台条件、同合同原型矩阵）逐档确认至少存在一组解，只从这些档位里抽；一档都筛不出来时
回落原抽签路径并照旧报原来的拒绝原因（对手池大于 `MaxProductionCandidateCount` 时枚举会整体早退，
兜底必须保留）。**数据表、走廊数值与 `ModeHConfig` 常量未变。**

选秀页同时补了一个出口：**再点一次已选中的主将 = 取消选择**（此前点错主将只能在四名替补里打转）。

守卫与回归：`tests/ModeHSeasonViabilityGuard.py`（结构断言 + 破坏探针，并在数据层重算走廊算术：
每场至少一档可行；认证池 ≥ 10 人时任何合法五席都建得出六场）、
`tests/fixtures/ModeHMarketAudit` 的 `TenCertifiedViabilityAudit`（500 组签约组合走真实 `CanConstructFullSeason`）。
**候选池边界**：生产最低候选数已在 2026-09-12 调到 9（见本文末节）。低于足够组合规模时仍须以真实 `CanConstructFullSeason` 结果为准；签约前验证完整六场，不能承诺单凭数量必然可行。

赔率是公开分差，`ModeHOddsController` 只读公开摘要与玩家当前公开整备：

```text
publicEdge = playerPublicScore - enemyPublicScore
x1: >= 20    x2: 5..19    x3: -9..4    x4: -24..-10    x5: <= -25
```

只有 `VerifiedBehavior` 的行为进入分数，`ReportOnly` 计 0 分，`Unavailable` 不得被抽取。
下注额不参与赔率计算，避免循环定价。

## 虚拟筹码（§17.5 的 2026-08-27 定价修订）

每季初始 6 点、上限 30，每场可下 `0..min(2, 余额)`，0 点始终合法。**净赔率**语义：

```text
grossVirtualPayout   = 胜利 ? stake * (1 + odds) : 0
netVirtualProfit     = gross - stake
settledBalance       = clamp(余额 + gross, 0, 30)
rewardCandidateCount = 1 + min(2, floor(max(0, net) / 2))
```

因此押满 2 点在**任何**赔率档胜利时都严格优于不下注；1 点小注只在 `x1` 档与不下注
同为 1 个候选，那是刻意保留的保守选项。失败按 `stake` 扣除余额，
余额下降后可下注额自然收紧，起步 6 点最多承受三次满额失败。

## 拍铃：全场唯一主动操作（§17.6）

赛前从可用通用口令与在场者的招牌口令中锁定**一条**，战中每场只有**一次**拍铃：

- 八条通用口令：稳住 / 压上 / 回到中间 / 清掉旁边 / 收割 / 留一手 / 护替补 / 拼了；
- 五类招牌口令：打弱点 / 钉住 / 最后一梭 / 一起上 / 交给你；
- 口令窗口 6 秒，`ModeHCommandAdapters` 以 **0.1 秒**周期重申；
  具体控制点是否可用以生产认证为准，节流数字本身不能证明能覆盖原版行为树；
- 控制点严格限于 §17.6.2 白名单；`nextReleaseSkillTimeMarker` 写入后**不还原**，
  只把所有权交还原版；
- 窗口结束、倒地、接力、技术中止、切图与 shutdown 共用同一幂等还原入口；
- **点火类效果的目标由 `ModeHCombatControl.RefreshFireTargets` 按遥测的存活敌军名单算出**
  （2026-09-03 修正，CR-2026-09-03-017）。此前这两个目标只有消费者没有生产者，
  「收割」（`finish`）整条是空操作、「压上」（`press`）的转火一项失效，
  而生产认证仍把它们标成通过——`Validate()` 判的是 `_ai.searchedEnemy != null`，
  AI 自己有目标就算保持住。目标以**当前登场选手**为参照点，
  按 0.1 秒重申节奏节流，拍铃那一刻强制重扫。

拍铃不暂停战斗、不弹菜单，HUD 按钮三态呈现（可用 + 口令名 / 窗口进行中 / 已消耗置灰）。

## 伤病与战痕（§17.4）

`ModeHFighterDownToken` 是唯一规范倒地事件，每个 `participantId + matchIndex` 至多一次。
只有本场**从未实际踏入擂台**的选手才算完整休息；带伤选手再次登场被击倒直接退役。

**2026-09-03 补接线**：上述「休息一场解除带伤」此前只是设计与文案，代码里没有任何实现——
`ModeHCombatTelemetry.HasRested` 写好了零调用，`injuryId` 与 `status` 都没有回到
`Available` 的路径。结果是把带伤选手按在替补席毫无收益，伤病 debuff 与赔率惩罚（
`starterInjured -5` / `relayInjured -3`）持续整个赛季，选手实际只有「两条命、无恢复」。
现在 `BeginMatchSettlement` 对 `matchStarter` 与 `matchRelay` 两席各做一次休息结算，
判据取 `HasRested`（本场 entrant 名单里没有它），与倒地结算天然互斥；
结算页用 `Injury_Rested` / `Injury_Retired` 明示本场谁休息好了、谁退役了。
休息名单只存运行时，不进持久化 DTO（赛季摘要按反射遍历全部字段，加字段会触发写屏障）。

**2026-09-03 内容层接通**：上面这条「必须落在已验证控制点上」的规则此前是**一句空话**——
认证探针只遍历 `ModeHContentCatalog.Commands`，只写 `<commandId>.<controlPointId>` 形状的
effectId，于是 `Scars.json` 里那批分量 ID（`leg.sightDistance` 等）与四个裸异常 ID
永远查不到实测记录，`IsEntryUsableForKey` 对任何 key 恒 false。表现是：
**战痕一条都开不出**（`PickScarOffer` 恒 `scar_offer_no_candidate`）、
**伤病永远无名**（可用条目只有全自结算的 `armor` / `spirit` 两条，`PickInjury` 拿不满 3 条返回空串）、
**四个公开异常一次都不触发**——而选秀卡照样把异常名与描述展示给玩家，据此签约与看赔率。
现在探针把伤病与战痕按同一条路径（`ProbeGroup`）实测，认证报告与名人堂缓存往返
（`BuildCommandStatuses` / `RestoreCertificationEffects`）也一并按条目级查询，
否则缓存命中的那一局会把内容层结论整批丢掉、而口令层看起来毫无异常。

三点实现细节值得记住：
- **四个公开异常改走 `selfSettledEffects`**（`blood` / `crowd` / `strong` / `error`）。
  它们不写任何原版字段，没有可实测的对象；§17.6.4 line 1308 本来就要求三条胆怯恒为
  `VerifiedBehavior`。`error` 同列是 owner 2026-09-03 裁决：互换自带 2 秒 deadline
  与完整回滚，运行时已 fail-safe，白名单加不了安全性，实测改由 F3 覆盖。
- **同条目重复控制点必须投影**。战痕 `relay_expert` 有两条分量都写 `skillSuccessChance`，
  后写的会盖掉先写的，`Validate` 只可能确认最后那一条。不做 `(key, controlPointId)` 投影，
  这条战痕会因为「自己盖自己」而对任何 key 永久不可用。口令里不存在重复控制点，
  所以既有探针从没遇到过这一类。
- **`blood_rush` 目前仍不可开出**：它唯一的非自结算分量是 `blood_rush.searchedEnemy`，
  `ReadField` 读不到该字段（守卫明令禁止给它加 case，因为点火类效果没有目标遥测，
  `_ai.searchedEnemy != null` 证明不了仍是**我们**设的那个目标）。战痕池实际是 7 / 8。
  要恢复第 8 条需要真正的目标身份遥测，属独立课题。

五条伤病（`leg` / `hand` / `armor` / `old_wound` / `spirit`）与八条战痕都必须落在
已验证控制点或 Mode H 自结算上，**不存在“只有文案没有战斗影响”的条目**；
任一分量对当前 key 不可用，整条就不进抽池——不允许“收益生效、代价失效”。

**接线口径（2026-09-03 修正，CR-2026-09-03-019）**：战痕分两类落地路径，
`windowSeconds == 0` 的常驻战痕（`center_keeper` / `skill_saver_scar` / `crowd_favorite`）
由选手登场时的 `ApplyStandingScars` 施加；其余为触发型，靠
`TryOpenScarWindow(scarId, triggerId)` 开窗，而它对 `Scars.json` 的 `trigger` 做**逐字**比对，
不匹配时静默返回 false。此前八条里只有两条真能生效：
`broken_shield_charge` 与 `crowd_favorite` 的 triggerId 与表对不上、
`blood_rush` 与 `longshot_memory` 根本没有调用点。三条触发条件现已按表接通——
护甲耐久首次归零 / 敌军首次进残血 / 登场选手首次吃到远程伤害；
`crowd_favorite` 的多余触发调用已删（它本就是常驻）。
由 `ModeHScarTriggerWiringGuard` 按 JSON 反查代码守卫。

**选手归属与窗口收尾（2026-09-05，CR-2026-09-05-002 / 008，COMPAT）**：
登场时先登记该选手持有的全部 `scarIds`，常驻与触发型共享同一份归属集合；
触发入口与快照窗口恢复都必须通过持有检查、逐字触发匹配和整条可用性检查。
切换选手/清理时清空归属与一次性触发记录。健康选手不会因为全局存在某条战痕就得到效果；
`old_wound` / `spirit` 的伤病归属检查独立保留。
适配器每帧扣减后先检查到期并还原，再考虑 0.1 秒重申节流；伤病战痕 owner 在移除窗口前
再次幂等还原，避免 5/6/8 秒窗口在重申间隙结束时遗留字段修改。

自结算分量的 `command_scale` 有两种等价写法（`op=self_settled_command_scale`，
或 `op=self_settled` + `controlPointId=command_scale`），两种都必须被识别：
此前只认前者，`bell_dependence` 的 +20% 收益从未生效而 −10% 代价照常生效，
恰好违反上面那条“不允许收益生效、代价失效”。

**自结算范围与期限（2026-09-05，CR-2026-09-05-009，COMPAT）**：
每个口令倍率分量保存 `TargetCommandId`、倍率和剩余秒数；有目标 ID 的只作用于对应口令，
空目标作用于全部口令。分量期限优先取自身 `windowSeconds`，且不超过所属条目窗口；
未指定时跟随条目窗口，纯自结算条目也按帧到期移除。`spirit` 的整场 x0.85 仍独立保留，
不会与敌军数量门叠加两次；`blood_rush` 的 x0.5 只在五秒窗口内影响 `center`。
拍铃在 Apply 时读取当前口令的组合倍率，并只读预览持有且尚未消费的 `bell_dependence` +20%；
控制器返回成功后才实际打开战痕窗口，并先刷新拍铃条件。资格拒绝或 Apply 失败不会消费战痕；
口令控制器原有“Apply 失败仍消耗本场拍铃次数”契约保持不变。已开始的口令使用 Apply 时的倍率。

**分量条件 `appliesWhen`：随战斗持续求值**（owner 2026-09-03 拍板，CR-2026-09-03-020）。
8 种条件由 `ModeHEffectConditions` 按重申节奏（0.1 秒）求值，分量随条件真伪**上下线**：
条件转真时按当前值重新捕获并施加，转假时还原那一条并摘掉。点火类分量同样受约束，
否则"下线"只对调制类生效。

`condition_<id>` 与本场 `plan.conditionId` 逐字比对——`danger_edge` 与 `open_field`
本就是 `ThreatPlans.json` 里真实存在的 `arenaConditionId`，不存在第二套映射表。

**自结算条件仍只在开窗时求值**：虽然倍率已按范围和期限保存为可撤销记录，动态条件重申
尚未接入该路径，守卫继续限制其只带整场恒定的 `condition_*` 族条件。
登场时 `ModeHCombatControl` 先刷新并向 `BindFighter` 传入当前上下文，再施加常驻效果，
因此首发的 `center_keeper` 在 `danger_edge` 中立即取得 `center` x1.25，
在 `open_field` 中立即取得视距代价（2026-09-05，CR-2026-09-05-010，COMPAT）。

上述四项由 `ModeHEffectLifecycleGuard`（含反向变异检查）及
`tests/fixtures/modeh_effects/run.py` 验证。夹具直接编译效果系统、适配器、口令控制器，
并逐字提取生产登场/拍铃方法，读取当前 Scars.json；AI 字段、场况采集和兼容矩阵是宿主替身，
因此结果只证明调用顺序、数值回读与生命周期，真实 AI 行为和认证后的战痕可用性仍需实机。

此前这一层**完全没有实现**：`appliesWhen` 解析后零读者，9 个分量一律无条件施加。
最明显的是 `crowd_favorite`：收益写“敌军≥3 才给”、代价写“单核战才吃”，
两个互斥条件同时恒真，这条战痕在任何局面下都同时拿到全部收益与全部代价。
战痕最多三条，满三条时接受新战痕必须明确替换一条；拒绝换取稳定名声 +1（上限 99），
名声只用于展示，不影响战斗、赔率、奖励或市场。

## ERROR 完整互换（§17.6.5）

`error` 异常有几率把控制权交到玩家手上，同时选手的性格进入玩家身体在看台自行行动。
三个部件：

1. **控制权切换**复用原版 `ControlOtherCharacter(target, -1f)`，2 秒 deadline 兜底，
   并独立确认 `LevelManager.ControllingCharacter` 已切换，不只信任原版回调。
2. **解冻玩家身体**是 Mode H 首发唯一允许的 Harmony 新增：恰好两个 postfix，
   打在 `CA_ControlOtherCharacter.CanMove` 与 `CanRun` 上。
   **`CanUseHand` 与 `CanControlAim` 保持原版 `false`**——看台身体因此在引擎层面
   就无法使用武器、无法瞄准、无法手部交互。
3. **看台表演**由 `ModeHStandInPerformer` 驱动，六种底色对应六种走位模式，
   只写移动意图，半径 3 米、每 0.5 秒重设一次目标、越界拉回、连续 3 次失败停演；
   停演绝不升级为技术中止。

执行顺序不可颠倒：**先中立无敌，再解冻移动，最后启动表演**；恢复顺序为
停表演 → 清门 → 确认控制目标已还原 → 受控选手重设回 `scav` → 恢复身体 team →
恢复无敌 → 恢复位置。互换期间原版会把击杀归属改写为主角，
因此**接管期间的击杀按原版规则计入你的击杀统计与经验**，候选卡对此有明确说明。

**2026-09-03 接线**：以上三个部件此前**整条是死的**——`TryBeginErrorSwap` 全仓零调用点，
`_swapPhase` 永远停在 `None`，`TickErrorSwap` 首行即早返，于是看台表演与那两个
Harmony postfix 在生产里从未生效过；`_errorTriggered` 只被写进赛后报告，
「本局触发过 ERROR」被记了下来，而游戏里什么都没发生。
唯一生产调用点现在是 `ModeHRuntimeModule_CombatFlow.TryBeginErrorSwapIfDue`，
每帧轮询 `ErrorTriggered && !ErrorSwapAttempted`，
由 `_errorSwapAttempted` 闩住每场至多一次（没有这个闩，deadline 回滚后条件立刻重新成立，
玩家会被反复夺走控制权）。

**同时必须修的硬阻断**：观战租约在 `TryAcquire` 步骤 1 就 `InputManager.DisableInput`，
只在 `Release` 恢复。不让渡输入的话，接通后的互换是把一个**动不了的选手**交到玩家手上，
§17.6.5 整条退化成一次镜头切换。租约新增 `YieldInputForErrorSwap` /
`ReclaimInputAfterErrorSwap`，只动自己的 token（`blockInputSources` 是 HashSet，
增删幂等），`_inputDisabled` 保持 true 使 `Release` 分支不变，最终态恒为「输入已恢复」。
模块侧 `SyncErrorSwapInputYield` 只在相位翻转时才真正调 `InputManager`，
并在 `ReleaseCombatRuntimeObjects` 里兜底收回（结算与技术中止路径不会再进 Tick）。

**已知边界（接受并记录）**：互换期间光标被官方锁定，HUD 上的铃是 uGUI 按钮，
因此**互换期间点不到铃**；互换结束后铃仍可用、未消耗。
另外被接管选手的背包在互换期间是可达的——§17.6.5 只保证看台身体不碰真实仓库，
这条列入 §26.5 人工 smoke。

实测入口：F3 用例 `MODE_H_ERROR_SWAP`（`DebugAndTools/F3GameplayValidationModeHErrorSwap.cs`）
端到端跑一遍触发 → 控制权切换 → 看台表演 → 完整还原，
三态记账；看台身体位移只报告不作判据（`CanMove()` 还要求 `CharacterWalkSpeed > 0f`）。

## 战场快照与恢复（§17.4）

`ModeHBattleSnapshot` 在四类离散事件采集（每批敌军入场后 / 每 10 秒 / 拍铃后 /
倒地或接力后），只在内存构造并随下一次 Season 写入一并落盘，不额外调用 `SaveFile`。
**快照只采集，不重建**（2026-09-03 修正，CR-2026-09-03-018）。
§17.4 原本计划按 `healthFraction * MaxHealth` 就地重建这一场；那套代码写完过，
但全链零调用点，且与实际生效的恢复语义互斥：

§20.3 规定战前/战中的**任何**故障一律回落到**同一场看盘**——
`ResolveRecoveryResumeLifecycle` 把 `MatchBrief..MatchSettling` 整个战斗族映射到 `MatchBrief`，
再由 `RestoreMatchReservationAndSnapshot` 整场回滚：退还虚拟筹码预留、还原选手档案、
删除未归档的战报与奖励 operation、清空 `currentBattleSnapshot`。

冻结转换表站在 §20.3 这边：`Recovering` 的出边只有
`EntryIntent / SceneLoading / Drafting / RosterLocked / MatchBrief / ErrorRecoveryPending /
Intermission / TransferWindow / HallOfFame / Suspended`，**没有任何一条通向战斗态**，
局中重建因此在状态机层面结构性不可达。重建侧四个成员已随之移除，
`ModeHBattleSnapshotGuard` 的断言方向反转为「必须保持缺席」。

玩家侧口径：中断后是**重打这一场**，不是接着打，**绝不判负**。旧仓库托管链按原协议回滚；
2026-09-24 起当前押钱/押背包物品跟着这一场走，中断不退，详见下节。

采集侧保持不变（四类触发点、只在内存构造、随 Season 一并落盘、参与 §20.2 canonical digest）：
`currentBattleSnapshot` 是落盘字段，摘掉它属 `SCHEMA-`，需 owner 签字。

## 押钱 / 押背包物品：押你的选手赢（2026-09-24，COMPAT / SCHEMA+）

**2026-12-25 起玩家入口改押局内筹码（见文首），押钱 / 押背包物品没有入口了；本节是旧档对账和三种押法共用的账本口径。** 当时的起因：`PlayerStorage` 只在基地场景存在，鸭王杯在出击地图上打，下一节的真实仓库押品链在比赛里恒为 `slot_storage_unavailable`，赔率页的押品选择器因此整块不画（`RealStakeSelectorEnabled` 为假）。owner 拍板改押钱：看比赛输赢、按赔率抽水，长期让玩家的钱慢慢往下掉。

- 档位 `ModeHConfig.CashBetAmounts = {0, 1000, 5000, 20000}`（2026-12-09 起换成按余额 33% / 66% 的 `CashBetWalletPercents`，见顶部一节）加「自选金额」和「押物品」，默认不押、读档回到不押；在每场双方对照页与赔率页选择（`AppendCashBetRow`）。快捷档仍受当前钱包 / 返还倍率的锁盘上限约束，选人页与结算页不提前选择下一场押注。
- 赔付：赢了拿回 `押金 × (1000 − 80) ÷ 假定胜率‰`，向下取整到 10；假定胜率表 `CashBetAssumedWinPermilleByOdds`（x1…x5 = 850/700/550/420/300）。每档满 20 场后取 `max(表, 实际胜率)`，只会让赔付变少。
- 资金：`ModeHCashBetService` 的账本是本槽 JSON 字符串存档 `BossRush_ModeHCashBet_v1`（`BossRushSlotJsonStore` + `BossRushSaveCoordinatorEngine`，现金快照同批落盘）；Reserved → Settled / Refunded 单向，结算与退回至多一次。v3 内增加可选 `payoutNumerator` / `payoutDenominator` 保存锁盘真实赔付分数，旧档缺省为 0，按旧档位规则恢复；`settlementResult` 记录赢 / 输，避免 0 返还赢注显示为输。明确声明但解析失败的金额、倍率或结果会触发写屏障。赛季 DTO 不动（canonical digest 反射全部公有字段）。
- 接线：锁盘落盘后下注（`ReserveStandingCashBet`，随后直接生成）；本场结算处结算（`SettleCashBetForMatch` → `SettleReservedBet`）；两处读档与开新赛季对账（`ReconcileCashBetOnRestore`）。
- **押注跟着这一场走**（同日第二轮）：技术重试、恢复回落、挂起 / 关停 / 切图中止（`TryReturnRealStakeOnAbort`）都不退，重锁时经 `ModeHCashBetService.ReservedFor` 沿用挂着的那一笔、按重打结果结算；只有恢复页放弃赛季、开新赛季对到上一季、F3 清理才退。旧版一中断就整额退回，打输了强退重进等于免费重掷。
- **押背包物品**（同日第二轮，第三轮去掉限制并改发奖品）：押注行「押物品」打开 `ModeHPage.ItemBet` 卡片栅格选背包里的东西，有效物品均可押，包括穿戴、容器及零估值物品，零估值不产生凭空利润，估值 = 官方总价 × 0.5 的商人收购口径，只管下一场。物品侧 `ModeH/ModeHItemBetStake.cs` 是玩家资产访问白名单的一条：只读主角色背包，物品押上**不离开背包**；输了由 `ForfeitLocked` 收走仍在玩家身上的那几件，找不到的按估值从余额扣到 0 为止；赢了东西留着、另发奖品——品质 = 押品按估值加权的平均品质，总价值 = 「赔付 − 估值」，件数 = 押上件数（最多 6），从 `BossRushQualityItemPool` 挑、经 `ModeHRewardItemPool.TryInstantiate` 实例化，先固定奖品计划，再由 `SendToPlayerCharacterInventory(prize, true)` 不合并地入包，凑不满的折成钱。满包保留欠账，空位就绪后补发；当前押注完成之前不能覆盖成下一笔。读档只按 TypeID + 持久身份唯一认领，旧记录缺身份或身份重复都走缺失估值补偿。账本仍是同一本。
- **可恢复实物结算（2026-09-25，SCHEMA+）**：原 key 不变，当前 schemaVersion=3 接受 v1/v2，`itemSettlement` / `pendingItems` / `missingValue` 保存结算义务，`prizeItems` 保存完整奖品清单，押品编码追加身份列。锁盘给物品 Variables 写 `BossRush_ModeHBetIdentity`，随主角物品树一起保存。结算先提交固定计划，再把实物与剩余义务同批保存，全部完成后才结清现金与统计；投递异常不抹掉欠账，已入包身份不重发，输局已收押品不再次扣缺失估值。放弃赛季不能清除已准备结算的义务；宿主每秒最多尝试一次补发，保存走原共享协调器。L2 故障、重启、同型号实例与旧账本回归见 `tests/fixtures/SaveFailureRecovery/README.md`，真实物品与切图仍待实机。
- ESC（同日第二轮）：页面动作可标 `IsCancel`（整备页与押物品页的「完成」、恢复壳的「稍后处理」），ESC 等于点它；没有返回语义的页不接 ESC，照常交给官方暂停菜单。
- 守卫 `tests/ModeHCashBetGuard.py`、`tests/ModeHIsolationGuard.py`（`check_item_bet_stake`）；设计与回退见本地 `docs/design/鸭王杯押钱_2026-09-24.md`。

## 真实仓库抵押（§22）

> 2026-09-24：这条链保留（旧档托管的押品照常结清、返还），但在比赛场景里仓库不可用，玩家侧已不再提供押品选择；现行押注见上一节「押钱」。

没有真实资产开关，可用性是**只读派生结果** `IsSlotConsistent`（§22.1 四条取值规则）。

**2026-09-01 已接线**（owner 明确要求）。此前 `LoadPersisted` 没有任何调用点，
`_slotConsistent` 恒为 false，整套抵押事务 API 与 `ModeHRewardTransaction` 全部零调用，
但看盘页仍无条件显示「失败会永久没收」的风险提示——功能不存在却挂着恐吓文案。
现在的实际形态：

- 存档：新增 `ModeHStakeJournalPersistence`（独立 key `BossRush_ModeH_StakeJournal_v1`，
  形态照 `ModeHProfilePersistence`）。该 key 必须同时能反序列化成
  `ModeHStakeJournalHeaderDto`（`InitializeRiskForSlot` 的轻量风险扫描只读 header，
  不许加载 Season/bundle/候选池）与完整 `ModeHStakeJournalDto`——header 是完整 DTO 的
  字段子集，**增删 journal 字段时不得改动 header 的 7 个字段名**。
- 落盘时机：**写盘是阶段推进的一部分**，`TryAdvancePhase` 内联 `RequestStakeJournalWrite`，
  写失败整体回滚阶段。三个 `*Durable` 阶段的名字就是这个语义：内存说"已持久化"
  而磁盘上没有，等于崩溃后无法证明玩家那件装备去了哪。
- 编排：`ModeHRealStakeService` 是选择器与 journal 之间的唯一桥梁，自身不碰库存 API
  （`ModeHIsolationGuard` 冻结「只有 journal 与 `ModeHInventoryPersistenceBridge`
  可引用 `Inventory`/`PlayerStorage`」，选择器需要的只读查询已下沉进 bridge）。
- 状态机：押了物品的那一场走冻结表为真实资产支路预留的
  `LoadoutLocked → StakePrepared → MatchSpawning`；没押的主干仍是直连
  （`ModeHStateMachineGuard` 冻结这一点）。
- 数值：单场件数上限 `MaxRealStakeItemsPerMatch = 3`；最坏损失 = 全部押品（不暗中打折，
  「唯一装备不豁免」）；胜利返还全部押品并按**原始整数倍率**发同品质奖励（x5 上限 = 5 件）。
- 文案：风险提示改为仅在真能押时显示；禁用原因按 `slot_active_journal` /
  `slot_manual_intervention` / `slot_storage_unavailable` 分因展示，
  不再用一句「无法证明资产安全」让玩家以为存档坏了。

⚠️ **仍待实机验证**：escrow 重建、满仓返还（`return_no_empty_slot`）与
`ManualIntervention` 出口只能靠加载存档进基地实测，静态审计与 guard 无法覆盖。

journal 阶段严格单向，`phase` 是唯一终态来源：

```text
None → Prepared → EscrowSnapshotDurable → EscrowRemovedDurable → MatchLocked
     → ResultCommitted → SettlementPending → Terminal
     ↘ AbortReturnCommitted → SettlementPending → RefundedTerminal
任一非终态且证据不一致 → ManualIntervention
```

`ModeHWarehouseStakeJournal` 是**唯一**真实仓库写入者；`ModeHRewardTransaction`
只生成不可变结果计划并调用 journal 的 `CommitResult/Settle`。
物品身份靠 `ModeHItemTreeNormalizer` 的语义树摘要 + 出现次数双重比对，
`Item.GetInstanceID`、TypeID 与 `LockIndex` 都**不是**所有权证明。
证据不足时优先保护资产：保持 `SettlementPending` 或转 `ManualIntervention`，
不追债、不少扣、不静默删除 journal。

## 与其它模式的边界

- 与 Mode D/E/F/G 及僵尸模式互斥；旧模式最终入口只读取
  `IsModeHRiskScanReady` 与 `IsModeHExternalAssetRiskBlocked` 两个门，
  绝不等待 H 内容或恢复壳状态。
- 隔离由 `ModeHArenaIsolationLease`（冻结原图 spawner、清理原生敌人、核对边界）
  与 `ModeHSpectatorLease`（固定获取/释放顺序的观战租约）负责。
- 额外死亡掉落抑制仍走既有的 `Patches/Combat/CharacterOnDeadPatch.cs` 扩展，
  不新增全局补丁。

## 2026-08-31 可玩闭环收口

`ModeHRuntimeModule_CombatFlow` 已把赔率页、虚拟下注、锁盘、分帧生成、双方入场、
拍铃口令、接力、180 秒胜负、遥测、伤病/战痕 offer、奖励、幕间、转会和名人堂接成一条主线。
选手快照与查询辅助拆在 `ModeHRuntimeModule_CombatProfiles`，只用于控制文件规模；
技术故障从 `ErrorRecoveryPending` 有显式出口进入 `Recovering`，不会停在恢复死态。
结算只生成一份未归档 report；恢复时优先路由到该 report，避免重放战斗或重复发奖。
技术重试只有在尚无完整持久战报、真实押品取消/返还终态与槽证据均通过时，才恢复虚拟筹码预约和战前快照并回到同场看盘；已有战报只续做结算，不再回滚重打。

地图选择只展示通过 Mode H 五点位审计的地图，玩家点击其他条目时只重绑冻结目标、
不创建第二个 generation。原图隔离清场只销毁明确敌对玩家的战斗角色；玩家、玩家阵营、
遗种巢随从、带 `INPCController` 的 NPC/配偶/商人与其他非敌对角色全部保留。
HUD 的选手名在备战时缓存，战斗每帧只消费缓存与数值，不重复做本地化/名称解析。

## 已知待办

- 全部运行时结论（生成无副作用、AI 双向伤害、资源显示、存档物理落盘、无泄漏）
  只能由设计提案 §26.5 的 18 项实机 smoke 矩阵确认，静态守卫通过不等于运行时通过。
- 真实仓库押品已于 2026-09-01 接线（见上文 §22 小节）。它仍是**自愿**支路：
  不选押品时不创建 journal，虚拟筹码主线不受影响，可完整打完六场。
  escrow 重建、满仓返还与 ManualIntervention 出口三条路径尚未实机验证。

- **2026-09-03 内容层与 ERROR 接通后的待验项**：认证时长（每 key 由约 3.3 秒升到约 6.6 秒，
  仍在 `CertificationPerKeyTimeoutSeconds = 15f` 内；全池约 100-110 秒，
  在 `CertificationPoolTimeoutSeconds = 180f` 内）需要实机复核 `RecordPassed` 打出的
  `ms=` 数字；缓存命中那一局的伤病/战痕是否仍具名（F3 `MODE_H_CACHE_HIT` 覆盖）；
  ERROR 接管期间玩家**是否真的能操纵**被控选手（这是输入让渡那一腿，
  F3 只能验到状态位，实际手感必须人工确认）。
- **新赛季赔率分布会变**：`profile.behaviorStatuses` 此前恒空，
  导致 `ModeHOddsController.IsVerified` 恒 false，伤病 / 异常 / 战痕三类赔率项
  **一直计 0**。现在抽签与转会签入时一次写定该 key 的实测快照，
  `anomalyBlood -5` / `anomalyCrowd -7` / `anomalyStrong -4` / `anomalyError -2`、
  `starterInjured` / `relayInjured`、战痕 ±3 开始真正生效。
  已存赛季保持空表、不追溯（该表进赛季 canonical digest，事后刷新会让 VerifyDigest 失败）。
- **伤病门只进诊断**：§17.5 的「任一生产 key 可用伤病少于 3 条即拒绝入场」
  按 owner 2026-09-03 裁决**不做成玩家可见的入场拒绝**——那条信息对玩家不可行动，
  而一旦某个官方版本下少验一条就会把整个模式关在门外。
  `MeetsInjuryGate` 现在只出现在 `RecordPassed` 的 DevLog 里。

## 2026-09-02 第五轮：成功入场消费与真实整备

兼容分类：COMPAT / WIRE+。第五轮首次生产认证与缓存复用已实机 PASS（12 个候选，通用可用口令 7 条）；这只关闭认证链，不代表六场赛季与真实押品全部通过。

`ModeHRuntimeModule_SceneFlow.CreateDraftingSeason` 在首份赛季写入并读回成功后调用 `ModeHEntry.CancelPendingEntry` 消费冻结入场意图及预扣票所有权。成功前保留退款凭据，防止后续单纯重访同一地图重开 H；Dev 强制清理也回收遗留意图。

`ModeHLoadoutKitApplicator` 的枪械弹药必须存入新造枪的 Inventory 与临时选手 Inventory，不能用只操作装备槽的 TryPlug。严格保持 kit 的冻结总量，按 MaxStackCount 拆分，每个新实例都进入 CreatedItems；不合并进旧堆，任何失败整批逆序回收。直接写 Inventory 不会失效官方 `_bulletCountCache`，因此缓存反射字段置 -1 后由公开 BulletCount getter 重算并回读；字段缺失明确拒绝，不伪装可开火。

F3 新 `MODE_H_STARTER_KITS` 在缓存认证后的 Drafting 租约内使用真实认证池与隔离生成桥，逐件检查全部 starter kit 的槽位、弹匣实际/可用数、库存总数与堆叠上限；异步迟到产物由请求 owner 回收。生产源码离线模拟 34 项通过。第六轮实机 `MODE_H_STARTER_KITS` 已 8/8 PASS，三枪弹匣可用数/总量分别 30/120、10/40、13/60；两次入场均 intent_cleared=True，后续重访未重开 H。该结果不代表完整 AI 比赛、六场赛季或真实押品恢复已通过（报告 `BossRushValidation_20260902_140735_794.log`）。

章节来源：`ModeH/ModeHRuntimeModule_SceneFlow.cs`、`ModeH/ModeHLoadoutKitApplicator.cs`、`DebugAndTools/F3GameplayValidationModeHKits.cs`。

## 2026-09-04 赔率页「锁盘」被推出屏幕；分量标签双前缀

兼容分类：COMPAT（纯布局与本地化，不动状态机冻结表）。
Finding CR-2026-09-04-004/005/006/007。

**锁盘出屏**：`ModeHUIPages.CreateActions` 是无界单行居中平铺，步距 264，
canvas 参考分辨率固定 1920x1080；而赔率页把数量无上界的「押品格」也塞进了动作行
（格数 = 仓库前 40 格的非空格数，最坏 44 个按钮、行宽约 11600px）。
第 8 个按钮起就越过屏幕半宽 960，即**仓库里有 4 件以上东西就点不到「锁盘」**。
模态 surface 上没有任何 Mask，越界按钮不会被裁掉而是照常画到屏幕外。
`OddsPreview` 唯一的玩家侧出边就是锁盘，该页又是 timeScale=0 且无关闭按钮，
玩家只能靠官方 ESC 菜单退出关卡弃局（ESC 走 `UIInputManager`，
不受 Mode H 的 `InputManager.DisableInput` 影响）。

修复：押品格本质是**选择器**不是**动作**，移出动作行进 `ModeHPageContent.RealStakeSlots`，
渲染到已预留的 `ModeH_RealStakeSelector` 区，超出视口即套 `ScrollRect + RectMask2D`
（形态照 `PetNestUI` 的动作滚动区——同架构、同坑、已修）。
动作行只剩下注档 + 锁盘，固定 4 个以内。`CreateActions` 另加换行兜底
（`MaxSingleRowActions = 7`），越界向上堆而不是往两侧铺。
恢复壳 `RebuildActions` 同款公式、5 个按钮就出面板，一并改为换行（上限 4）。
入口页 5 张选秀卡按固定 3 列排两行时第 2 行会压在动作按钮上，
改为按可用高度推 `maxRows`、放不下就加列。

**双前缀**：`ModeHOddsController.Add` 已把完整 key 写进 `entry.LabelKey`，
`ModeHRuntimeModule_MatchFlow` 又拼了一次 `LocalizationKeyPrefix`，
18 条赔率分量标签全部显示 `*BossRush_ModeH_BossRush_ModeH_Odds_xxx*`。
消费侧改为 `L10n.T(entry.LabelKey)`。

回归守卫：新增 `tests/ModeHActionLayoutGuard.py`（两处动作区换行、押品格不得进
`page.Actions`、押品格必须有滚动兜底、卡片网格必须避让动作行）；
`ModeHLocalizationGuard` 新增双前缀反查（`LocalizationKeyPrefix +` 后不得跟成员读取）
与生产侧对偶断言。均经反向验证。

章节来源：`ModeH/ModeHUIPages.cs`、`ModeH/ModeHRecoveryPanel.cs`、
`ModeH/ModeHRuntimeModule_MatchFlow.cs`、`tests/ModeHActionLayoutGuard.py`。

## 2026-09-04 审核修复（真实押品与结算）

**押品在仓库满时不再只留在内存。** `_escrowItems` 是纯内存 `static List<Item>`，
而 `LoadPersisted` / `ResetStaticCaches` 会清空它。三处滞留点
（`ReturnEscrowItems` / `GrantPlannedRewards` / `RollbackDetached`）此前在无空位时
「保持 pending」，玩家退出 / 切槽 / 删档即物品蒸发，且没有任何路径能从 journal 的语义摘要
反造物品。现全部改走官方 `PlayerStorage.Push(item, toBufferDirectly: true)`，
物品进**持久**的 `IncomingItemBuffer`，玩家之后在 `StorageDock` 取回。

落点被守卫约束死：只能写在 `ModeHWarehouseStakeJournal`
（`check_bridge` 禁止 bridge 出现 `PlayerStorage.Push`，`check_single_writer` 禁止其余
ModeH 文件引用 `PlayerStorage`）。为守 1200 行预算，helper 拆进同一 partial 类的
`ModeHWarehouseStakeJournalStorageBuffer.cs`。

**换槽刻意不做物理返还。** `HandleSetFile` 调 `LoadPersisted` 时 `PlayerStorage` 已经指向
新槽，此时 Push 等于把旧档装备搬进新档。因此排空按调用场景分开：同槽的宿主销毁交缓冲区，
换槽只记账、由该槽自己的 journal 在重新载入时经恢复壳处置。

**三个死态可以续做了。** `ResultCommitted` / `AbortReturnCommitted` / `SettlementPending`
在冻结表里没有通向 `AbortReturnCommitted` 的出边，而 `TryAbortReturn` 此前无条件提交一次
abort return，必撞 `journal_illegal_transition`——押品退不回来，非终态 journal 还会经
`RecomputeSlotConsistency` 把 D/E/F/G/无间/丧尸**七个旧模式入口**一起锁死。

**冻结表未改动**：`ResultCommitted → SettlementPending → Terminal` 与
`AbortReturnCommitted → SettlementPending → RefundedTerminal` 本来就是合法路径，
缺的只是按阶段分派。新增 `TryCompleteFrozenSettlement` 沿用已冻结的 `settlementKind` 续做
（切换 kind 会撞 `journal_settlement_kind_drift`）；`TrySettleMatch` 加重入保护；
`CommitResult` / `CommitAbortReturn` 的字段写入随 `TryAdvancePhase` 一起回滚
（不回滚会让 `commit_result_already_committed` 早退使任何重试永久失败）；
`ManualIntervention` 单留一条**只返还不推进阶段**的物理出路。

**结算失败有玩家可见文案了**（`Settle_Failed`）。此前只写 `CriticalLog`，
而 `ShowMessage` 本身在正式构建里也是静默的（反射绑定恒 null，已同批修复），
等于玩家完全无从察觉押品没结算完。

## 2026-09-04 深度复审修复

`COMPAT` / `SCHEMA+`。真实押品的同步阶段写屏障先采集官方 `Inventory/PlayerStorage` 与 `PlayerStorage_Buffer`，回读仓库树并核对，再写 journal 和同一 ES3 文件。四个锁盘阶段显式绕过普通每帧节流；普通赛季写保留独立物理写欠账，战斗等待不消耗失败重试预算。失败后重试重新采集当前实物与回滚后的 journal，切槽清除旧欠账。

押品规范载荷新增变量类型、显示标记与排序锁，DTO 和 header 七字段不变。跨会话返还检查同槽、合法阶段、仓库 post-image、逐原始索引的移除/返还/没收凭据；先完整校验所有树，再送官方仓库缓冲区。旧载荷只在 prefab 能证明全部变量类型时恢复，否则保留人工介入；不猜测动态变量、不改写旧摘要。返还、奖励、没收均按逐项凭据持久化，满仓与关闭路径也记录返还凭据。

赔率页新增“调整阵容 / 配装 / 口令”入口：可换首发、接力或让接力休息，从已解锁且适配选手的套装中选择；同槽替换，每人最多四件。口令按两席当前可用矩阵列出。滚动列表使用共享 UI；回调检查当前 roster 实例和整备生命周期。选择共同驱动赔率、loadoutDigest 与最终锁盘；接力专属招牌绑定接力持有者；锁盘失败退回预留虚拟筹码。默认值只在创建本场 roster 时提供。

章节来源：`ModeH/ModeHSaveFlushCoordinator.cs`、`ModeH/ModeHInventoryPersistenceBridge.cs`、`ModeH/ModeHWarehouseStakeJournalStorageBuffer.cs`、`ModeH/ModeHItemTreeRestoration.cs`、`ModeH/ModeHRuntimeModule_LoadoutEditing.cs`。


## 2026-09-05 全面复审修复：续赛、保存屏障与合同休息

兼容分类：`COMPAT`。CR-2026-09-05-001 与 CR-2026-09-04-022/024/025 已完成代码修复；没有更改冻结状态表、持久 DTO、存档 key、摘要算法或数值。

`RestoreFromSaveIfPresent` 同时恢复完整 Season 与新 run owner，并保持恢复门。待恢复阶段停止战斗更新；玩家明确续赛后，`ModeHRuntimeModule_Recovery` 校验槽位、游戏/Mod/内容三签名、原地图、资产 journal 和生产认证报告，重新加载原图，按序取得 arena/spectator 租约，然后回到合法恢复目标。续赛不重扣船票、不创建新赛季；有已结算 report 时回幕间，否则撤销本场预约并恢复战前快照后回同场看盘。异步请求绑定 owner、槽位和入场意图代次，换槽/关停取消旧请求；换槽只释放运行时，不向新槽返还旧槽押品。不能证明兼容时保留恢复壳，不重盖旧签名。

强制物理写仅用于需要即时提交结果才能继续的节点：首份赛季、锁盘、结算、幕间归档、名人堂终局及明确弃赛。这些节点通过显式 `requireDurable` 绕过普通每帧节流，允许押品四阶段后的同帧锁盘和冠军终局连续提交；仍尊重官方 IsSaving、typed Store、回读及 I/O 失败。普通写继续节流并保留物理欠账，没有关闭全局节流器。

旧 Prepared 核对按待匹配 snapshot 是否包含恢复载荷选择对应捕获格式；预计数、移除后计数与取消核对均传完整 snapshot，而非只传 digest。保留旧摘要，不能因相同 TypeID 就视为同一押品，新格式的变量/显示/排序锁检查仍有效。

赛后伤病恢复枚举全部有效合同 profile（包含 Injured，排除 Retired/Released/Removed），再由实际入场遥测判断是否休息。清空接力席的选手因此仍有恢复机会；实际出战者不会获得休息恢复。

验证：`tests/fixtures/ModeHReviewFixes/` 用生产源码和准确提取的方法通过 35 条执行断言；`ModeHReviewFixesGuard` 用 6 个反向变异守卫调用关系。地图/租约/认证环境及 I/O 是明确替身，完整六场、真实押品和 Unity 场景调度仍需实机验证。

章节来源：`ModeH/ModeHRuntimeModule_Recovery.cs`、`ModeH/ModeHRuntimeModule.cs`、`ModeH/ModeHRuntimeModule_MatchFlow.cs`、`ModeH/ModeHRuntimeModule_CombatFlow.cs`、`ModeH/ModeHRuntimeModule_SettlementFlow.cs`、`ModeH/ModeHSaveFlushCoordinator.cs`、`ModeH/ModeHInventoryPersistenceBridge.cs`、`ModeH/ModeHWarehouseStakeJournal.cs`、`ModeH/ModeHProductionCertification.cs`。

## 2026-09-05 第二轮修复：恢复动作、赛季身份与增援所有权

兼容分类：`COMPAT`。CR-2026-09-05-011/012/013/014/015/016；不改持久 DTO、存档 key、随机算法、敌军计划数值或冻结状态表。

幕间页面、奖励点击与归档统一从当前场次的持久 report/operation 取事实，恢复不依赖 `_lastRewardOperation` 展示缓存。套装、名声和确认按钮捕获 owner token、matchIndex 与 operationId，重新校验当前生命周期和命令门；旧 owner、旧场次和重复点击不能应用到另一个奖励。

放弃赛季先处理未结押品，再要求 SeasonEnded 写入 durable 成功，随后关闭命令、取消续赛并调用既有 `ReleaseRuntimeObjects`。比赛对象、观战租约、竞技场租约和 UI 释放完成后才清 run/season 与恢复门。ReleaseMatchRuntime 异常隔离，不阻断后续双租约/UI 的释放尝试；写失败仍保留运行 owner 与恢复控件。

新赛季 runId 在地图/generation 前缀后追加一次 Guid，避免进程重启后计数复用。runId 与派生 seed 一起持久化；FromDto 原样保留旧、新格式身份和 seed，只有内存 owner token 更新。名人堂继续用 `hof|runId` 幂等插入，跨季新冠军不会因重启计数相同而被误去重。

增援属于本场运行所有权：整批事务在 Begin 前登记，成功批次也持有到统一战斗收尾才回收；本场版本、场次、control 引用和 run/scene owner 共同阻止晚回调写入下一场。生成事务另持独立代次，官方 UniTask 完成时立即接管 handle，协程已停的晚结果也进入回收。判胜要求最后一批已入场且无 pending/in-flight/预留；整批容量必须和当前存活数、已预留数共同满足场次上限及全局上限，两者都不因分帧生成而放宽。

恢复回归：`tests/fixtures/ModeHRecoverySecondReview/` 每次编译提取 21 个完整生产方法，直接编译 DTO、run owner、状态机与 seed 实现，33 条执行断言覆盖恢复点击、过期动作、失败/异常弃赛、逆序清理、两独立进程 ID、旧档恢复和冠军去重；`ModeHRecoverySecondReviewGuard` 拦截 9 个反向变异。Unity、租约和 I/O 为明确替身，清理异常只证明后续阶段继续尝试；真实输入还原、地图重开和完整六场仍需实机确认。

增援回归：`tests/fixtures/ModeHReinforcementSecondReview/` 的 93 条执行断言与 `ModeHReinforcementSecondReviewGuard` 的 11 个反向变异覆盖真实计划、生成时序、容量、接力、统一清理、旧迭代器及晚结果。除异步完成续作外，SpawnBatch 迭代器也冻结 batchGeneration，旧迭代器不能在事务重新 Begin 后回滚新批。生产沿用官方主线程 UniTask，无额外线程池。相关 44 个 Mode H guards 通过；真实 AI 和 Unity 调度仍需实机。

章节来源：`ModeH/ModeHRuntimeModule_SettlementFlow.cs`、`ModeH/ModeHRuntimeModule_UiFlow.cs`、`ModeH/ModeHRuntimeModule_SceneFlow.cs`、`ModeH/ModeHRuntimeModule_CombatFlow.cs`、`ModeH/ModeHRuntimeModule_CombatProfiles.cs`、`ModeH/ModeHSpawnTransaction.cs`、`ModeH/ModeHRunState.cs`、`tests/ModeHRecoverySecondReviewGuard.py`。

## 2026-09-06 第三轮修复：技术重试押品屏障与战痕持久处置

兼容分类：`COMPAT`。CR-2026-09-06-007 / 008。不增删持久 DTO 字段、存档 key 或 schemaVersion，保留 v1 canonical 摘要兼容。

`ModeHRealStakeService.TryPrepareTechnicalRetry` 是回到可编辑同场准备页前的资产屏障。它先检查 journal 的 run / match 身份和已提交结果；无结果的当前押品只能沿原冻结阶段取消或全额返还，核对 `CancelledTerminal` / `RefundedTerminal` 与 `IsSlotConsistent` 后才清空选择。初次生成失败、战斗自动重试和 `DriveRecovery` 共用此屏障；失败保留锁盘与赛前快照并挂起，不能先撤销虚拟预约或隐式再退款。已有完整战报只恢复幕间结算，已提交 MatchResult 不改为退款后重打。空选择仍检查历史 journal 一致性；退款终态 journal 不属于新比赛的真实押品。

战痕候选归属从战报关联的 `ModeHSeasonRewardOperationDto.rewardProfileId` 恢复，并核对 matchIndex / resultToken。新候选在原有 `appliedEventTokenIds` 中写入 `scar_offered|<operationId>|<scarId>`，处置写入 `scar_resolved|<operationId>|<scarId>`；两者由 `ModeHRunState` 维护并投影进 Season。接受、拒绝换名声和显式替换把 profile 收益与处置 token 同屏障持久化。写入结果不确定时保留两者、进入挂起，不能再次发收益或把 token 单独回滚。UI 回调同时核对 owner token、当前页面场次、历史 operation 和候选身份。

选完装备可继续下一场，未处理战痕仍留在原战报；后续结算按记录逐条显示，避免积压按钮撑出页面。最后一场结束前必须处理剩余有效候选。旧版没有持久处置凭据，无法区分未领取与已拒绝；不能根据 `scarOfferId` 单独推定应补发，旧记录保持不自动发放的既有行为，明确提示无法确认领取结果、保留记录且不阻断赛季。已持有该战痕的旧记录不会被重新判为未领取，查看和保存不补造历史 token。

验证：`tests/fixtures/ModeHThirdReviewFixes/run.py` 直接编译押品服务、结算页面及状态模型，逐字提取恢复/投影/奖励方法，覆盖 59 条执行断言；`ModeHThirdReviewFixesGuard` 拒绝 13 个回归变异。旧两套恢复夹具分别保留 35 / 33 条通过。Unity、真实库存与磁盘是显式替身，官方 ES3、满仓返还、切槽与六场实机仍待验证。

章节来源：`ModeH/ModeHRealStakeService.cs`、`ModeH/ModeHRuntimeModule_MatchFlow.cs`、`ModeH/ModeHRuntimeModule_SettlementFlow.cs`、`ModeH/ModeHRuntimeModule_CombatFlow.cs`、`ModeH/ModeHRuntimeModule.cs`、`tests/ModeHThirdReviewFixesGuard.py`、`tests/fixtures/ModeHThirdReviewFixes/README.md`。

## 2026-09-07 界面可读性与视觉整理（COMPAT）

`ModeH/ModeHUI.cs` 的三条观战状态按 y=64/0/-64 排入原 560×220 背景，计时文字宽度按 320×96 的计时背景计算。`ModeHUIPages.cs` 将卡片标题/副标题/正文拆成互不交叠的区段；战报行固定字号测高后滚动，赔率明细与押品选择器各占一列。战报与战痕卡同时出现时使用上下独立阅读区；底部按钮换行后，各阅读区按同一个 `GetActionBandReserve` 让位。滚动容器继续优先复用官方 ScrollRect，并使用共享滚轮/滑块设置。模态页只保留根遮罩一次，拍铃文字按实际底色配深浅。层段、冻结面板尺寸、唯一模态租约及真实押品/恢复命令不变；实机长战报、五席/32席、多行动作和滚轮待验。

**复核补修**：恢复壳不再叠第二层遮罩；口令窗倒计时条补 sprite 后 `fillAmount` 才真正生效；拍铃三态底色走 `SetButtonBaseColor`；押品格滚动区接入共享滚轮/滑块设置。

## 2026-09-07 F3 六场赛季验收（COMPAT）

`F3GameplayValidationSeasons.RunModeHFullSeason` 接在缓存认证、初始整备和 ERROR 专项之后，仍从 Drafting 开始。通过现有 ModeH_Modal 的 Button 回调签两人、确认/锁盘、处理幕间与 2/4 场转会、名人堂确认，固定零真实押品。
`ModeHEventRouter.GetParticipantsForValidation` 是 Dev 门控的只读本场注册快照，仅 MatchFighting 且无 diagnostic 时返回；测试只对真实登记敌人调用 Health.Hurt，不扫描全场或写模式状态。末尾要求六场实际战斗、六条唯一已归档战报与奖励操作、基地完整就绪、参赛者/诊断注册归零。
自动流程使用辅助伤害，不证明自然战斗、拍铃/口令的操作体验、按钮未遮挡或真实押品可恢复。六场新流程未实机，旧 2026-09-02 的认证 PASS 不可替代。

## 2026-09-07 锁盘与验收归档修复（COMPAT）

已选档再加载 Mod 时，运行时会主动读取当前真实押品日志，先初始化槽一致性再恢复赛季；仓库未就绪延后重算。零押品仍检查旧 journal，历史未结资产及损坏记录不会被略过。这修复了日志中 OddsPreview 连续 `stake_slot_inconsistent`、始终无法开战的初始化缺口。

F3 首次认证结束的主动归档使用 durable 保存，不再被同帧候选写入的普通节流挡住；I/O 真失败仍不退出。阶段日志附押品槽状态和阻断原因，便于区分初始化未完成与真实资产欠账。修复后完整六场仍须实机日志验证。

章节来源：`ModeH/ModeHRuntimeModule.cs`、`ModeH/ModeHRuntimeModule_SceneFlow.cs`、`ModeH/ModeHWarehouseStakeJournal.cs`、`DebugAndTools/F3GameplayValidationModes.cs`、`DebugAndTools/F3GameplayValidationSeasons.cs`。

## 2026-09-12 生产目录下限 8 → 9（`CR-2026-09-12-018`）

`ModeHConfig.MinProductionCandidateCount` 由 8 抬到 9。旧值的理由写的是「5 个候选席 + 至少 3 个敌军/回响备选」，
但那句算术不成立：**对手池 = 认证池 − 本季五席**，8 人只剩 3 人，而第 4 / 第 6 场的走廊在 3 人池上常常一档都建不出来。
用冻结数据穷举（`tests/ModeHSeasonViabilityGuard.py` 每次重算）：

| 认证池 | 建不出六场的合法抽签 |
| --- | --- |
| 8 人 | **52.9%** |
| 9 人 | 2.5%（全在第 4 场） |
| ≥10 人 | 0 |

三条互斥出路的取舍：

- **不放宽第 4 / 第 6 场走廊**——那是改平衡数值，而且离线证不了打起来是什么样。
- **不让落选三席回到对手池**——与已公布设计直接冲突：落选三人各翻一张**去向牌**
  （回场签第 5 场回来打你 / 候签进转会窗口 / **撕票「本季永久移除，谁也签不到」**，见玩家 Wiki）。
  无差别丢回对手池等于让「撕票」那位照样出现在场上。
- **停在 9 而不是 10**：认证失败是**每台机器**的事（12 个预设里可能有几个不可用），
  10 会把只认证过 9 个的玩家整个挡在模式之外；而 9 人的 2.5% **有出路**——
  判死时的提示本来就是「退出本赛季重新进入，候选名单会重抽」，重进即重抽，下一次仍有 97.5%。
  8 人的 52.9% 没有出路：过半的重进照样撞墙。

撞门槛走的是**既有**路径：`EvaluateThreshold` → `certification_passed_below_min` → `AbortSetup`
→ `Abort_Certification` 文案 + `AbortAndRefund`，**发生在玩家选秀、下注、押注之前**，
比让他抽完五席再死在第 6 场好得多。

守卫：`ModeHSeasonViabilityGuard` 枚举起点抬到 9、`KNOWN_DEAD_SCENARIOS` 由 `{8: 1332, 9: 62}` 收成 `{9: 62}`；
`ModeHPresetEligibilityGuard` / `ModeHStructureGuard` 的冻结常量同步；执行回归 `ModeHMarketAudit`
把「8 人在选秀门口被 `draft_pool_too_small` 挡下」正向钉住，原来的 8 人可建性审计整体改到 9 人那一档。

## 2026-09-20：接入全部 BossRush 地图

owner 定：「地图选择器里已有的所有图都接入我们 7 月以来的所有新模式以及新玩法。」

`ModeHMapSupportRegistry.TryBuildMap` 在地图 JSON 没给 Mode H 点位时改走
`TryDeriveMap`，从该图已有 Boss 刷新点与非重复的 `customSpawnPos` 派生：

- 候选 = 展开度落在 [4, 26] 米内且最紧凑的 5 个实点；中心取均值，仅用于范围与口令；
- 斗士 = 离中心最近的候选实点，对手 = 其余四点，避免均值落在墙、坑或楼层间；
- 看台 = 五席之外、离中心最近且仍在合理间距内的实点；
- 隔离点 = 擂台中心正下方 240 米（角色在 staging 是 inactive + invincible 创建的，
  不需要地面，小地图也一定满足 30 米隔离判据）；
- 离场点 = 玩家自定义传送点或已有 Mode E 传送点，均缺失才回落看台，不能回落地下隔离点。

任何一步找不到合格点就返回 null（fail-closed），绝不凭空造坐标。
派生地图带 `Derived = true`，`TryGetPrimaryMap` 优先选 owner 实机调过的显式地图
（DemoChallenge），玩家仍可在地图选择界面改选。`ManualSeptemberReview` 读取真实九图 JSON，
验证 1 张显式配置、8 张派生配置均可构建，派生落点来自已有实点且席位不重叠；37 号实验区
使用既有玩家落点补齐五席。L2 不能证明实际导航连通性、看台视野或完整对局，仍需 L3。


2026-09-22 审计修复（COMPAT，L2，未实机）：逐 effect 报告恢复接受合法 ActionApplied=5，拒绝未知状态与仅用于聚合的 PartiallyVerified=4，finish 动作证据在报告往返后保留。诊断创建改走独立 async 接收器；取消、代次变化和超时后晚成功立即 Recycle，返回成功也在协程读取前交给 owner 持有。pending task 超时不再强行 GetResult，保留接收器等待并回收晚结果。执行回归覆盖 scav/wolf 创建期取消、超时、后继代次及返回后尚未被协程读取的取消。

## 2026-09-23 历史实现（选人/开打流程已由本文开头取代）：观战镜头与拍铃卡（COMPAT / WIRE+，L1/L2，未实机）

owner 人工实测第 6 条：「一进去就在跑什么契约」「选完武将还要选一堆东西」「选完后完全看不到有斗蛐蛐」「拍铃铛按钮太丑」。

- **开发认证页（2026-09-24 更新）**：F3 显式按钮启动后才显示逐项进度与「停止测试并返回选人」。正式版和 Dev 版普通入口均直接使用发布目录；完成或取消回到原选人页，不退款、不写认证缓存。
- **一页选人**：五张大卡，立绘取自鸭皇图鉴（图鉴立绘 → 官方角色图标 → 名字首字），正文是逐人两三句白话（`BossRush_ModeH_Fighter_<id>_Plain`），副标题是打法大白话（`Archetype_<id>_Plain`）。点「选他出战」= 签主将 + 自动配一位能组成六场的接力（优先原型不同）+ 直接开打。风险披露改为页脚小字。
- **默认值**：不下虚拟注、不押真实物品（自动链锁盘前清空押品选择）、默认配装（奖励套装 ID 排在起手套装前，赢来就自动穿上）、先发的招牌口令；主将带伤而接力健康时互换席位。
- **结算 / 转会**：战痕有空位自动留下、满或重复换名声；整备奖励自动领第一件；结算页只剩「下一场 / 继续」。转会页用选人卡展示报价对象，「签下他（换掉接力）」与「不换人，下一场」都直达下一场。
- **兜底**：自动锁盘被拒或技术重试回来时，仍会出现原看盘 / 赔率页：看盘页有「开打」（同一条默认值链）与「自己调整再开打」（原整备、侦察、押品选择）。
- **观战**：交战期间官方镜头 `GameCamera.SetTarget` 对准当前选手（不转移控制权），Raid 图临时打开官方迷雾管理器的全视野分支（私有字段 `allVision`，反射失败只跳过），交战结束 / 技术中止 / 离场全部还原。
- **HUD**：拍铃改为左上状态卡下方的一整张卡片（徽章、「拍铃：口令名」、口令白话、6 秒倒计时细线，三态：可拍 / 生效中 / 已用完）；敌人行改为「场上敌人 N」。

守卫：`ModeHOneClickFlowGuard`（新）、`ModeHSeasonViabilityGuard`、`ModeHSaveCompatibilityGuard`、`ModeHPresetEligibilityGuard`、`ModeHSpectatorLeaseGuard`、`ModeHPerformanceGuard`。执行回归沿用现有七套 Mode H 夹具。实机待验：镜头是否全程跟住、Raid 图上选手是否可见、拍铃卡是否与官方 HUD 冲突、选人卡文字是否完整。

## 2026-09-23 审美修复与一键流程补缺

- 观战 HUD 收小分层：标签小号灰字、值白字，计时 m:ss 等宽数字，最后 10 / 5 秒变金 / 红；整组下移到官方左上时钟之下（y=140）。
- 拍铃卡徽章改用 Mode H 徽记图（不再是「铃」字）；三态颜色渐变、拍下时徽章弹一下，倒计时条改圆角细条。
- 选人页与结算页加 Mode H 横幅（共享组件 `Common/UI/BossRushUIHero.cs`）；结算页顶部大字显示胜 / 负 / 超时 / 弃赛（旧版 `Body` 在有逐行内容时不渲染，胜负从来没显示过）。
- 按钮口径：每页至多一个 `AccentFill` 主按钮，不可逆操作 `Danger`，其余次级描边按钮；选人卡整张可点。同页刷新不重播打开动画、保住滚动位置。
- 复核补缺：凑不出接力搭档时选人页有「退出本赛季」按钮（复用既有退出路径、不退船票）；热身文案不再写「只做这一次」；无报价的转会窗口自动关窗直进下一场（F3 `MODE_H_FULL_SEASON` 已接受这种情况）；12 位选手描述只写战斗代码真实实现的行为；打法标签改为「打持久战」「专收残血」。
- 新文件 `ModeH/ModeHUIPageParts.cs`（从 `ModeHUIPages.cs` 拆出，行数预算）。详情：本地 `docs/reports/testing/2026-09-23-UI与特效审美-看图清单.md`。

## 2026-09-25 官方属性赔率与随机地点

- 候选 Boss 的官方 Wiki 基础属性快照见 `docs/reference/ModeH官方Boss预制体属性.md`，运行时索引由 `ModeHOfficialBossAttributes` 提供。每场比较双方装配后战力来修正公开分差：我方占优时降低倍率，敌方占优时提高倍率；实际属性仍来自游戏内预制体与同一份装备预案。
- 每局按 runSeed 从地图已登记刷新点抽取擂台，使用官方 AI 同用的 A* 图检查可走节点、间距、胶囊净空、完整路径与绕行长度；看台和隔离点随场地移动，续赛按原 seed 重建。无安全组合时中止入场，不回退未经本次检查的固定点；动态障碍和大体型角色仍需实机验证。

## 2026-09-25 赛前参数页与地图选择横幅（COMPAT）

选人签约和幕间自动流程现在只推进到 `MatchBrief`，不再跳过赛前决策页。看盘页用左右独立滚动列列出我方首发/接力、每名敌人的装配属性条与数字；押注选项固定在该页下方，玩家点「开打」后才进入整备、锁盘和开战。选人页不提供押注选择。

（已过时，2026-09-29 取代：预览图改为与 BossRush 同源）从地图选择器进入鸭王杯时，鸭王杯条目清除 `MapSelectionEntry.fullScreenImage`，保留地点卡片与地图名，避免模式横幅遮住地图选择。

## 2026-09-29 比赛中的运行时韧性（COMPAT，L1/L2，待 L3）

玩家实机：打一半镜头回到看台身体、`运行时阶段失败: update - NullReferenceException`、`Health.Hurt_PatchN` 的 NRE、「都死完了还提示有一个敌人」到时判负、第三场「确认 → 开盘 → 又回确认」三次、左侧「恢复」面板关不掉、`kit_apply_magazine_missing:prepared_SecondaryWeapon_92235`、拍铃被「招牌口令的持有者不在场上」拒绝。

- **Hurt NRE 的来源**：创意工坊 `BattlefieldTypeKillNotice` 的 `ModBehaviour.OnDead(Health, DamageInfo)` 挂在静态 `Health.OnDead` 上，不判空直接读 `damageInfo.fromCharacter.IsMainCharacter`（IL 偏移 68–74）。DoT（`DamageAction`）、伤害区（`ZoneDamage`）和 Mode H 危险边界的伤害 `fromCharacter` 都是 null，致死时在官方死亡分支里抛 NRE：排在它后面的 `ModeHEventRouter` 收不到死亡，`SetActive(false)` 也不执行；危险边界又在 Mode H 每帧驱动里，异常冒到 `OnUpdate` 就整局关停、释放观战租约。栈只到 `Hurt_PatchN` 是因为带 Finalizer 的补丁会重抛；`BossRushHealthHurtContextPatch` 的 Finalizer 现在按 5 秒节流打印原始栈（异常照常抛出）。
- **每帧异常分级**（`HandleUpdateFailure`）：交战 / 生成相位按技术故障同场重开，页面相位保留现场，连续约 120 帧失败才走旧的关停兜底；存档与押钱账本的 Tick 单独 try，不再牵连比赛。危险边界伤害走 `ModeHMatchRules.HurtAtEdge`，宿主链路异常被接住并留栈。
- **存活对账**：`ModeHCombatTelemetry.SweepDepartedParticipants` 每帧按事实复核存活名单，已判死、已销毁、失活超过 3 秒的敌军按「死亡、击杀者未知」走原有出列，登场选手同理补倒地；在 `ModeHCombatControl.Tick` 里排在胜利与 180 秒超时之前，并且「敌军全灭」先于超时判定。
- **预选配装兼容其它 Mod 的枪**：`BuildPreparedKits` 不再排除其它 Mod 注册的动态物品（例如 92235 是武器拓展 Mod 的枪），枪械槽按模板弹匣判据把关（`ModeHLoadoutKitApplicator.HasMagazine`：有弹匣容器且容量 > 0）；实例上弹匣仍不可用时，`TryApplyAmmo` 把冻结弹量全部放进临时角色背包，由官方换弹装填，不再判 `kit_apply_magazine_missing`。后者正是「确认 → 开盘 → 又回确认」三次后挂起的根因。
- **恢复壳不进玩家路径**：Recovering / ErrorRecoveryPending 不再弹恢复壳，技术重试静默；场内进入 Suspended（自动重试用完）后下一帧送回基地（`SuspendedExitReasonId`，照常弹本场总结），赛季与押注保留；鸭王杯入口有可续赛季时正式构建直接续赛（`ContinueSeasonFromEntry`，关停后按存档重建内存 owner）；续赛失败在正式构建只给提示或「放弃这一季」确认框。Dev 构建、未结清的旧押品 journal 仍打开恢复壳，恢复壳恒有「稍后处理」，「技术中止」一组只在 Dev 显示。
- **拍铃给所有人用**：删除 `command_signature_owner_absent` 拒绝与文案；handoff「接力登场后才成立」保留。
- **AI 靠近兜底**：目标已锁定但对手在视距八成之外时，每名参赛者按 1.5 秒节流发一次 `MoveToPos` 走近（ERROR 受控选手、口令窗口中的登场选手、寻路未返回时不插手）。
- **押钱在战报落盘后结**：`BeginMatchSettlement` 里 `SettleCashBetForMatch` 挪到 `match_settling` 耐久落盘之后；落盘失败挂起时押注保持 Reserved，下一场下注前（`ReserveStandingCashBet` 先调 `ReconcileCashBetOnRestore`）或读档时按战报补结。

守卫 `ModeHRuntimeResilienceGuard`（18 条变异探针）；回归 `ModeHMarketAudit` 新增存活对账与边界异常隔离断言。

2026-10-13 房主资产复核：共享比赛 owner 冻结房主赛季，房主切槽只放弃自己本场押注和个人写入资格，不能关闭其他参与者的比赛或把旧 Season 写进新槽。重新出现的 Main 重新持有实际观战保护租约。房主已死亡且未选择参赛时，不把该观众当作第 16 个未准备成员；角色尚在加载的 null 与实际死亡分开判断。个人凭证嵌套押注与赔率使用真实 `BossRushCoopJson`，避免动态 DLL 的 JsonUtility 静默省略 DTO。`ModeHCoop` 执行冻结资产、16 人屏障、死亡观众、重入和旧结果接收（L2）。F3 新专用档必须真的准备并消费船票，再通过看盘、选择与准备入口参赛，缺少支付不能记为生产卡死。

2026-10-15 Dev 验收修正：联机准备页会把最后一个开赛动作替换为“确认押注并准备 / Confirm bet and ready”，F3 不能继续按裸 StartMatch 文案精确查找。Seasons 在点击前解析当前生产页面的确切文案，单机 StartMatch / LockIn 仍附真实押注后缀；禁用、隐藏和共享前缀的其它按钮不可点击。ModeHButtons 逐字执行该点击、文案解析、生产页面装饰与押注后缀，双语 24 条断言覆盖；round10 实际两客已 funded 而 host 未 ready，不应归因为客人未付款。此处只修 Dev 按钮助手，比赛、准备和支付规则不变。

2026-10-15 原生世界 owner 补审（COMPAT，L1/L2）：新局与显式续赛同时冻结原生 room 和当时是否连接。原 host 仍在同房时，队友断开、SessionReady 暂失或空握手不判比赛失败；实际 StopNetwork、变为 guest、连入非空新 room 或原单机转联机立即拒绝旧 callback、状态转换、命令和结果发布，实际 Tick 走既有 TechnicalAbort。该出口保留 Season、已付押注和个人 ledger/result delivery；原押品按旧中止返还，恢复原赛季不再消费新入场票。guest projection 永远没有世界权限，即使 Stop 后、清理帧前点开打也不能升为离线 owner。普通组队主流程没有 ERROR 单人控制租约入口；不能把观众拍铃误报成直接控制战斗角色。ModeHCoop 的 88 断言与 13 项独立破坏证据验证这些边界，未新增修后 L3 结论。

2026-10-15 旅行缓存补审：客端投影在 Apply 时冻结实际旅行 token，后续 Tick、延迟准备及 ready 回调均要求实际 Core 绑定且 token 精确匹配。频道自身的收包门无法阻止模块重新使用旧名单，所以该门放在真正的 Prepare/现金预付与镜头驱动前；ledger 和个人结果仍先 Tick，原押款保持 Reserved，不以正常加载当弃赛。新快照到来后继续原准备玩法。ModeHCoop 新增完整 TryPrepareCoopBet 执行，当前 95 断言和独立旧红/破坏恢复证据仅属 L2，钱包持久化与新 DLL 多人玩法仍需实机。

2026-10-16 未确认押注不锁全房（M06，COMPAT）：房主自己的本场资金已确认后，准备页提供显式“开始并跳过未确认”按钮。未确认者本场旁观、下一场可重新加入；原资产的未开始现金押注全额退款，原押品仅解除锁定。真正已 combatStarted 的押注不得通过该路径退款；原季入场票已完成消费，不是本场暂扣。迟到 funded 被本场 skip 判据拒绝，退款失败保留原凭证而非 ACK 成功。ModeHCoop 执行完整 ledger 与当前 host 方法，钱包、存盘和押品最终接收仍为外部边界，未新增 L3。
