# 2026-12 已闭环代码审查原文归档

原文来自 [已确认问题库](../CODE_REVIEW_FINDINGS.md)。标题所记的验证级别与待验事项仍有效。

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

来源：`CODE_REVIEW_FINDINGS.md`；归档区间 2026-12，原节正文保持逐字不变。
