# 2026-12 已闭环代码审查原文归档

原文来自 [已确认问题库](../CODE_REVIEW_FINDINGS.md)。标题所记的验证级别与待验事项仍有效。

## 2026-12-25 划地为营血条与雇佣、血猎同帧寻路（CR-2026-12-25-EF09，COMPAT，L1 / L2，已修复，未部署）

划地为营给普通名字剥离阵营标签时，可能先构造六个后缀再拼接实际后缀。每次余额变化还会对余额不足或已被雇佣的角色重复读取组件。血猎在同一帧重复提交相同坐标时，原去重分支缺少对预处理、即时回调和策略变化的复核，可能跳过自定义寻路逻辑。

已对照换绑、语言切换、临界价格和雇佣状态，核对同帧自定义回调、排队与计算中的路径。官方 ABPath.Prepare 会写入区域和工作坐标，已开始计算的任务只比较原始坐标和仍有效的配置。

## 2026-12-25 划地为营与血猎追击的集中死亡结算（CR-2026-12-25-EF08，COMPAT，L1 / L2，已修复，未部署）

两模式进入原生掉落箱分支前仍读取了标准波次专用的名称与龙王身份。密集死亡时，存活名册移除逐项触发 Unity 相等判断，成长属性的字符串查询分配闭包，掉落箱的交互、标记和清理反复访问同一对象。扫箱令只查数量也会计算完整最近邻路线。血猎在预掠夺、移除和刷新榜首时重复查表与遍历名册。

已核对实际 E / F 路径。独立模式保留原生掉落箱，官方 Health.DestroyOnDelay 控制角色延迟销毁。静态与离线证据支持减少上述重复工作。高品质奖励池未命中时的同步物品创建、原生掉落箱产生与销毁、每次击杀后的即时 AI 目标刷新仍可能叠加，帧耗时占比未测。

## 2026-12-25 划地为营与血猎追击的生成、补位和配装（CR-2026-12-25-EF07，COMPAT，L1 / L2，已修复，未部署）

普通 Boss 的分帧配装在旧版掉落缓存就绪后仍逐件复制全量 ID 和各品质列表，每步还创建捕获角色与装备计划的委托。缓存未就绪或使用动态掉落时，临时集合反复分配。开场的点位过滤为每个占用格创建列表，任务排序反复求同一距离，后处理逐帧扫描整队判断是否需要加速。血猎的同一次落点查询对多个候选重复采样玩家锚点。

离线对照确认以上重复工作已减少。保留原版角色创建、独立预设租约、配件实例化及销毁回调。BEAR 晋升和龙裔的特殊配装使用提交时的生命值与波次条件，仍按原逻辑执行。大量物品初始化、动态候选搜索和单帧实际耗时占比尚无实机采样。

## 2026-12-25 血猎追击与划地为营性能复查（CR-2026-12-25-EF06，COMPAT / WIRE+，L1 / L2，已修复，未部署）

血猎 AI 在同一候选的高度、距离、角度判断间重复读取位置，每个候选还会重复归一化同一个搜索方向。战斗外的重复工作包括稳定血条重绑、雷达透明度写入、工事淡出后的整表轮询、满员地图标记的存活检查和换枪时筛选满包弹药。两模式共用的阿稳扫箱在逐站规划时反复通过 Unity 读取箱子标记和位置。

离线已核对重复调用和行为输出。地图标记改为先查引用，在候选大量转友方时可能增加引用比较。扫箱使用可扩容的纯值缓冲区，按需增加常驻容量，逐站选最近箱仍需两两比较。真实帧时占比未测。

## 2026-12-25 血猎追击的移动寻路、枪声与碰撞（CR-2026-12-25-EF05，COMPAT / WIRE+，L1 / L2，已修复，未部署）

持续移动时，官方重新派发会取消仍排队的旧任务。A* 出队后会先执行 ABPath.Prepare 再决定是否开始有效计算。对已确认由新请求接替的取消任务，可以省去旧的导航节点查找。正常逐帧跟随时，官方在选出路点后又读了一次位置并重算长度。

枪声广播中，每个听见的 AI 都取同一帧时间并为方向再次求长度。枪弹首帧会覆盖刚算出的默认检测起点，单次碰撞又多次按实例编号查找同一个对象。已经缩小这些重复操作的范围。游戏实际排队时长、听众分布、物理查询耗时仍未采样。

## 2026-12-25 血猎追击的排队寻路与密集交火（CR-2026-12-25-EF04，COMPAT / WIRE+，L1 / L2，已修复，未部署）

`MoveToPos` 会取消旧请求后重排。核对本机 A* 后确认，取消只会将旧任务标为失败，队列仍需取出这些任务。若角色和目标坐标完全未变，原请求在下次追击时仍在排队，反复重派会继续推迟有效结果。修复仅保留相同且尚未开始计算的排队请求。实际对局的积压程度与坐标重复率未知。

官方 `Projectile.UpdateMoveAndCheck` 每次把完整碰撞数组转成新列表，`Init` 每次创建命中历史。血猎期间按弹丸复用这两个列表。同时减少批量索敌的重复取值、敌人互攻时的玩家词缀遍历和受伤时的诅咒查找分配。原版碰撞查询、枪声广播仍有成本，尚无实机帧时占比。

## 2026-12-25 血猎追击的寻路重派与流血动画（CR-2026-12-25-EF03，COMPAT / WIRE+，L1 / L2，未部署）

官方 `AI_PathControl.MoveToPos` 每次清路、取消上条请求并分配回调。同一帧向同一位置重复派发时，仍在排队或计算的相同请求也会被撤销。只对已登记的血猎 Boss 合并满足完整条件的同帧请求，并按控制器复用回调。官方约 0.15 秒的追击重算照常执行。离线验证了重复请求的处理，实战发生频率未知。

非致死流血每次改写 `CurrentHealth` 都同步通知头顶血条和玩家 HUD。两条动画各自逐帧终止并重建。现在只在此次流血通知内，从正在播放的当前显示值重设动画终点，常规伤害与治疗继续使用官方流程。

## 2026-12-25 血猎榜首、血条和两模式长局登记开销（CR-2026-12-25-EF02，COMPAT，L1 / L2，已修复，未部署）

血猎追击每次改动印记要两遍检查存活名单，并使全场血条名字失效。即使榜首不变也会取角色名并拼接双语播报。维修未开启时还会逐帧查询输入与界面状态。

两模式登记新敌人前会在存活名单、阵营名单和虚拟刷怪器里搜索未登记的角色。掉落箱每次启停又会逐个检查旧箱。血猎持续补位，累计开销随死亡次数和场上箱数增长。已验证离线操作计数，实机帧耗时占比未知。

## 2026-12-25 划地为营和血猎追击的重复计算（CR-2026-12-25-EF01，COMPAT，L1 / L2，已修复，未部署）

血猎追击把追玩家的 500 米强追也套在追悬赏 Boss 的 AI 上。官方 `AICharacterController.Update` 对范围内的敌对 AI 每帧改写目标，下一次派发命令就会走到 `AI_PathControl.MoveToPos`，取消并重建路径。另外，榜首同阵营的每名追击者都重新遍历名单，玩家居首时也无法命中快速判断。准备期的击杀和悬赏开场还会重复派发全场命令。

划地为营的阵营成长会反复拆装三项属性。两模式的防卡地形巡检把存活名单集中到同一帧。已确认这些调用及其离线工作量，玩家实际卡顿中各项的占比尚无帧时证据。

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

## 2026-12-09 近期五个提交及当前工作树复审（002–028，已修复）

以 12 月 8 日上次审查后的 `38ba5abe2` 为基线，审到 `5185c7cd9` 和当前工作树。含 5 个提交、167 个本地修改文件和 10 个未跟踪文件。两项 P1，二十五项 P2。

- **CR-2026-12-09-002 · P1 · COMPAT · L3。达标后等尸团退场时，便携安全区停止驱逐。** `ZombieMode/ZombieModeRuntimeModule_WaveController.cs:882`。尸团使结算提前返回，调用方在第 328 行也直接返回，跳过每帧的安全区更新。隔离进程里带着活动尸团和圈内玩家，击杀 5/5 时驱逐计时保持 −120，改为 4/5 后同一帧路径将其推进至 117.4461。应在实际进入结算后才停战斗更新，复验达标到尸团解散之间的驱逐。
- **CR-2026-12-09-003 · P1 · COMPAT · L3。尸球撞墙的同一帧仍能碾中墙后玩家。** `ZombieMode/ZombieModeHordeBall.cs:330`。满员尸球半径扩大到 6.5 米，碾压只查与球心的距离和高度。隔离进程中将实体墙放在球前 5 米，玩家站在球心 6.5 米外的墙后，墙挡住了路径且已触发撞毁，生命仍由 40 降至 17.6。应让墙体遮挡碾压，并以墙前、墙后两侧复验。
- **CR-2026-12-09-004 · P2 · COMPAT · L3。尸山毒云绕过安全区。** `ZombieMode/ZombieModeHordeMountain.cs:274`。尸山向玩家脚下投放毒云，后续伤害沿普通毒云路径结算，漏掉尸团直接伤害使用的庇护判定。隔离进程识别玩家在圈内，一次毒云伤害仍将生命从 40 降到 35.2。按每次伤害发生时的位置判定庇护，复验毒云持续期间进圈与出圈。
- **CR-2026-12-09-005 · P2 · COMPAT · L3。生日礼包中途报错后会重复发放。** `Integration/BossRushIntegrationRuntimeModule_BirthdayCake.cs:444`。按件发物品，整包结束才写年度领取标志。在隔离进程中让第二件物品入包后的库存通知抛错，已收到 1 个蛋糕和 3 瓶药，领取标志仍为空。再领后累计 2 个蛋糕、6 瓶药。应让领取进度与已交付物品一起提交，覆盖堆叠、仓库和快递交付后的异常重试。
- **CR-2026-12-09-006 · P2 · COMPAT · L3。随机传送会把可行走的玩家送进不连通区域。** `Integration/Items/RandomTeleportPotionUsage.cs:123`。连通抽样失败后总是改为只验落点。在零号区将候选表临时限定为一个实际存在的隔离导航区，玩家位于区域 1，方法成功返回区域 2，官方寻路判定两点不连通。默认表此次抽查的 24 个点均连通。只在起点脱离导航面时放宽约束，复验两种起点。
- **CR-2026-12-09-007 · P2 · COMPAT · L3。满栈药剂传送失败仍扣一瓶。** `Integration/Items/RandomTeleportPotionUsage.cs:93`。补偿发生在官方扣药之前，满栈无法再加一瓶。隔离进程将候选点限定在原地，从官方用药完成入口使用 10 瓶满栈，角色位移为 0，数量变为 9。正常单份活动礼包发 3 瓶。让失败结果抵销这次消耗，复验 1、3 和 10 瓶。
- **CR-2026-12-09-008 · P2 · COMPAT · L1。穿透弹能对同一蛇节结算两次伤害。** `ZombieMode/ZombieModeHordeSnake.cs:148`。蛇节新增受击壳，把子弹伤害转给内部真丧尸，真丧尸的受击体仍启用。官方 Projectile 按碰撞体所在 GameObject 去重，有穿透余量的子弹同时命中外壳和本体时会再次调用 Hurt。应共享命中身份或消除重叠受击入口，用穿透弹沿同一节贯穿复验。
- **CR-2026-12-09-009 · P2 · COMPAT · L1。玩家已逃出蛇圈仍触发猎手扑击。** `ZombieMode/ZombieModeHordeSnake.cs:404`。四秒收圈计时结束即调用 OnCoilClosed，实际包围判定 Enclosed 只用于后面的勒紧伤害。猎手会对已经逃出的玩家启动联动。让扑击和实际包围使用同一条件，复验玩家留在圈内、从缺口跑出两种情况。
- **CR-2026-12-09-010 · P2 · COMPAT · L1。尸团在场时一次能发射两枚人体炮弹。** `ZombieMode/ZombieModeHordeCombos.cs:193`。外层检查限额为 1，TryCannonball 在遍历大块头时直到计数到 2 才退出。两个符合条件的大块头各自有可抛丧尸时，同一帧就会启动两次。把当前上限用于每次发射，复验有无尸团时各自的并发数。
- **CR-2026-12-09-011 · P2 · COMPAT · L1。提前完成第 3 波会跳过固定出场的尸球。** `ZombieMode/ZombieModeHordeRuntime.cs:169`。初见事件在开波 8～14 秒后才尝试创建尸球，只有已集结或成型的尸团能延迟结算。第 3 波可抽到抢空投，开箱或在箱边守满 2.5 秒即可完成，下一波会重置尚未执行的事件。让首次出场与结束条件协调，复验快速开箱及无场地可刷的情况。
- **CR-2026-12-09-012 · P2 · COMPAT · L1。押物品前看不到另扣的现金入场费。** `ModeH/ModeHRuntimeModule_BetFlow.cs:56`。物品分支只显示数量和估值，费率和最低费用只出现在现金分支。选择估值 20,000 的物品开打会从账户另扣 1,000，输赢均不退。应在物品确认和赛前行展示这次的现金费用，以实际扣款复验。
- **CR-2026-12-09-013 · P2 · COMPAT · L3。名人堂把热门记作冷门，返还倍率也与当时报价不符。** `ModeH/ModeHRuntimeModule_GroupFlow.cs:1128`。名人堂用旧的离散赔率档还原倍率，并将大于 1 的档都称为冷门。隔离进程调用生产报价及格式化路径，60% 胜率一侧报价 ×1.53，转为档 3 后名人堂格式化为 ×1.67。保存当场锁定的倍率与选边胜率，分别复验新旧赛季的显示。
- **CR-2026-12-09-014 · P2 · COMPAT · L1。点击已选中的快捷金额会改掉下一场的押注比例。** `ModeH/ModeHRuntimeModule_BetFlow.cs:84`。两档封顶后共用按钮，按钮合并选中状态，回调却固定选第一档。余额 132,280 时先选 66% 档的 87,304，切边后点选中的封顶金额 20,992，再切回只剩 43,652。保留当前档位，复验两侧赔率不同且两档在一边合并的情况。
- **CR-2026-12-09-015 · P2 · SCHEMA+ · L3。一起归巢达到亲近门槛时漏记「离不开你」。** `PetNest/PetNestProgressionService.cs:121`。归巢直接递增生涯次数，没有触发跨越 120 分时的新记忆。隔离进程将 117 分的宠物正常走归巢结算，结算成功、亲近达到 120，记忆仍为空。将归巢纳入门槛判定，复验首次跨线和之后的重复归巢。
- **CR-2026-12-09-016 · P2 · COMPAT · L3。升到满级的那次会吞掉剩余经验。** `PetNest/PetNestProgressionService.cs:72`。9 级 99 经验时一次给 20，隔离进程中得到 10 级、0 亲近、0 余数。同一起点分两次给 1 和 19，得到 10 级、1 亲近、9 余数。升到 10 级后应把扣除升级所需点数后的经验按成年规则结算，复验单笔与拆笔一致。
- **CR-2026-12-09-017 · P2 · COMPAT · L1。窝边坐满四只后，轮换位不再换宠物。** `PetNest/PetNestDen.cs:149`。核对函数只移走死亡、离家或出战的宠物，四席满时在计算候选前返回。玩家留在基地时，新孵化、刚远征归来或次日应轮到的宠物都要等空位才有机会登场。定期核对第四席的当前候选，复验满员状态下的孵化、归来和换日。
- **CR-2026-12-09-018 · P2 · COMPAT · L3。末日丧尸阵亡回基地时丢失专属过场。** `Utilities/Curtains/BossRushCurtainRuntimeModule.cs:159`。阵亡路径先清空模式，再以空幕布调用 LoadBaseScene。隔离进程在零号区的有效战斗态执行阵亡返回，模式变为未激活，路由主题为 None，实际经过 LoadingScreen_Black 回到基地。清理前保留一次性的离场主题和死亡原因，复验死亡与正常撤离各自的画面。
- **CR-2026-12-09-019 · P2 · COMPAT · L1。从基地续赛百战留痕时漏掉出发过场。** `Utilities/Curtains/BossRushCurtainRuntimeModule.cs:150`。恢复赛季通过 FreezeModeHEntryIntent 冻结目标并调用官方切图，只读取通用 HasPendingEntryFlow 的幕布路由看不到这次续赛。按已冻结的 Mode H 目标匹配此次加载，复验从基地读档续赛和普通新开赛季。
- **CR-2026-12-09-020 · P2 · OPERATIONAL · L1。击杀耗时统计排除了首击秒杀。** `Bestiary/BestiaryEcology.cs:285`。官方 Health 先发死亡事件再发致命一击的受伤事件，直接秒杀时 PlayerTouched 仍为假。它会算进击杀数，却不进平均耗时。9 次秒杀加 1 次耗时 10 秒的击杀会显示 10 秒。将主角方首击致死按 0 秒纳入分母，复验全秒杀和混合样本。
- **CR-2026-12-09-021 · P2 · COMPAT · L1。百兽志全收集后还能听到只完成半本的对白。** `Integration/Archaeologist/ArchaeologistTalk.cs:169`。话题依序选择，集齐触发的话题 9 早于半本话题 11，后者只检查已收集至少一半。已有全收集存档可在获完整收集评价后听到「后半本都是难见的」。为进度话题设置适用区间，复验半本和全收集旧档。
- **CR-2026-12-09-022 · P2 · OPERATIONAL · L2。重铸持久化文件超过仓库行数上限。** `Integration/Reforge/ReforgeDataPersistence.cs:707`。本轮加入派生状态注册与刷新后达到 1,222 行，LargeFileBudgetGuard 规定的该文件上限为 1,200 行，是全量守卫唯一失败。将这部分职责移到已有相关组件或拆分同类实现，复验行数守卫与龙铳重铸回归。
- **CR-2026-12-09-023 · P2 · OPERATIONAL · L2。末班编组站入口回归因新增通知依赖无法编译。** `LastShiftYard/LastShiftYuXiang.cs:283`。正式版与 Dev 版可编译，LastShiftEntryRuntime 的测试替身缺少 Duckov.UI.NotificationText，CS0234 使整组场景用例都没执行。补齐该组替身并重新运行，验证对话完播和主动跳过后均能上车。
- **CR-2026-12-09-024 · P2 · COMPAT · L2。百科把配队目标误写成最终战力范围。** `WikiContent/zh/mode/mode__mode_h.md:19`。配队额外允许目标的 5% 或至少 60 点的误差。重算仓库 150 场样本，有 6 场落在 0.83～1.20 之外，第 132 行蓝队 1,391、红队 1,730，比值约 1.244。中英文应明确这个区间用于抽取目标，核对两侧最终总战力。
- **CR-2026-12-09-025 · P2 · COMPAT · L1。余响英文对白把加价站台说成最近的站台。** `LastShiftYard/LastShiftText.cs:326`。英语承诺首班车停在 closer platform，实际按 UpcomingPremium 选择加价台，东西侧按班次随机决定。将英文改为指向加价台，复验回访东西两侧及与中文提示的一致性。
- **CR-2026-12-09-026 · P2 · OPERATIONAL · L1。测试台取消单刷后，禁止换班的标志会落到普通怪身上。** `Bestiary/BestiaryRaidDevProbe.cs:247`。调试入口先把家族写进共享字段，异步生成只有成功注册同一家族领队才清空。取消或校验失败会提前返回，下一只自然生成的同家族领队会误领 DevNoShift。把标志绑到这一次生成请求，复验取消后自然刷出的同类。
- **CR-2026-12-09-027 · P2 · COMPAT · L1。蚀日花冠的任务目标漏掉常规出击条件。** `Integration/EclipseBloom/EclipseBloomIntroduction.cs:92`。完整任务描述保留了常规出击限制，跟踪目标、接取及交付失败提示却移除了它。其他模式不显示任务圈，也不记这次击败。让常用任务提示带上出击类型，分别在 37 号实验区常规局与模式局核对提示。
- **CR-2026-12-09-028 · P2 · OPERATIONAL · L1。百兽志测试台账多记了伙伴与助攻记账的执行覆盖。** `FIX_TRACKER.md:13`。ContentTransactions 链接了生产账本，但夹具没有调用 CollectKill，伙伴识别替身始终返回 false。已有实机记录也注明当时没有带伙伴。修正台账并从死亡记账入口分别验证伙伴补刀、打中过后环境收尾、全程未参与三种结果。

Windows 正式版和 Dev 版均通过编译。全量守卫 831/832，通过 179/180 组执行回归。两项失败分别见 022、023。现有 Wiki 导航 80/80 通过，VitePress 构建通过。L3 使用独立游戏副本和隔离存档，针对表中列出的状态运行生产入口或组件。其余条目标注为 L1 或 L2，未将其当作整局实测。

2026-12-09 已全部修复：27 条逐条核实属实，修法、回归与反向验证、正式构建 SHA、隔离进程 L3 读数与未实测项见 `FIX_TRACKER.md`「2026-12-09 近期五个提交及工作树复审 27 项全修」；生日礼包在实机复验中另发现合堆通知报错会重发，已一并补修。008 当时留下的近战贴壳两下，同日按 owner 要求补修。
