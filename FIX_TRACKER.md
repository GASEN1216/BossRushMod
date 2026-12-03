# FIX_TRACKER.md — 修复状态与兼容性流水账

更早的完整记录见 `archive/`。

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

## 2026-11-30 守卫与回归提速：注释剥离换等价快路径、清理 Build/ 历史目录、运行器自动回收临时目录（SAFE，只动测试工具与本机产物；L2；未提交）

- 起因：owner 问守卫、回归、编译、站点构建为什么每次都慢。实测（16 核本机）：守卫全量 180 秒；回归全量 410 秒，其中 `FieldAdventureVisuals` 占 328 秒；正式编译加部署 23～27 秒（csc 约 7 秒）；`vitepress build` 约 49 秒。
- 守卫：`tests/cs_source_util.strip_comments` 原来逐字符循环，单 `PersistentHudVisibilityGuard` 就耗 150 秒。现改成按原状态机语义切词的正则，原实现留作 `_strip_comments_reference`。新增 `tests/CsSourceUtilEquivalenceTests.py` 逐字节比对：git 跟踪的 1880 个 .cs、28 条边界用例、2 万条随机串；另一次性比对了含官方反编译源的 5347 个文件，全部一致。反向验证两处（删掉逐字字符串的 `""` 分支、去掉普通字符串的换行终止）都转红，已按 SHA-256 还原。`clean_source` 加 `lru_cache`。`tools/run_guards.py` 按 `Build/guard-durations.json` 里上次的耗时从长到短派发。实测并发 16 比 8 慢，瓶颈是磁盘读写。
- Build/：清理前有 5.2 万个目录、26 GB，约 50 个先遍历整个仓库再过滤的守卫每个多花约 3 秒。经 owner 同意，删掉 95 个无代码引用的历史审查、实测目录、`rdt/` 下 144 个旧目录和 2706 个 mkdtemp 临时目录。美术与图标暂存、`Release240`、`resource-release-backups`、`verification`、Blender 和原型快照，以及今天还有写入的 `content-building-ownership` 都保留。清理后剩 1 万个目录、7.8 GB，遍历整个仓库 0.61 秒。
- 防再积：`run_project_fixture` 通过后删掉本次目录，失败的保留。聚合入口跑完后调用 `prune_invocation_dirs`，按 mkdtemp 命名回收，每组留最新一份和 `latest-result.json` 指向的那份，1 小时内新建的不动；`--prune-only` 只做回收。`ResourceDeploymentPropertyTest` 通过后删掉自己的 `Build/rdt/<uuid>`。
- 验证：守卫全量 805 / 0，58.2 秒；回归全量 174 / 0（设了 `GAME_PATH`、`BOSSRUSH_GAME_MANAGED`、`BOSSRUSH_HARMONY_DLL`），6 分钟，主要还是 `FieldAdventureVisuals` 的 7 次 Unity 批处理。`SourceOnlyGuardProfileTests`、`GuardRunnerChangedPathsTests`、`RuntimeRegressionRunner` 通过。正式编译在 scratchpad 的假 `GAME_PATH` 上计时，没有部署到游戏目录。测时机器上另有 dotnet / node 进程，单项耗时有噪声。
- 同日追加（owner 同意「改成按需跑」）：`FieldAdventureVisuals` 的 6 个宝箱怪变异探针改为按输入指纹决定是否运行。整轮通过后，把隔离工程的 25 项输入 SHA-256 和探针结论记进 `Build/FieldAdventureVisuals/mimic-negative-probes-passed.json`；输入包括生产源码、宿主替身、回归脚本、资源包、`run.py` 和 Unity 编辑器路径。下次输入逐字节相同就只跑基线，并打印 `SKIP` 及沿用的是哪一次；`--force-mimic-negative-probe` 或 `BOSSRUSH_FULL_PROBES=1` 强制重跑。实测：首跑 6 个探针全部按预期转红，4 分 37 秒；二跑沿用记录，42 秒；离线核对过改动任一输入、换编辑器、记录损坏都会重新全跑。回归全量从 6 分钟降到 3 分 36 秒，174 / 0。
- 未做：编译部署只拷变化文件约省 10 秒，属构建改造，没动。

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

## 2026-11-29 v2.7.2 发版准备：中英更新日志、版本号、工坊简介（SAFE / OPERATIONAL；L2 + 正式真编译部署；未提交、未推送）

- 范围：v2.7.1（`0f9447fea`，已上工坊）之后的全部改动——已提交的 `f8c08a4f`～`76f0cb82`，加工作区未提交的祝融火流改版与复核、签到与好感星露谷减负、复审 CR-2026-11-29-001～014 的修复与追加修复。
- 更新日志：新增 `WikiContent/zh|en/changelog__v2_7_2.md`（祝融喷火器、捐赠物品、小明任务与蓝图来路；代签、每周两件礼、衰减 2 点；重铸拉满 1 倍价值、保底 80 倍；阿稳尸体箱、潮闸镇防水袋与鸭蹼、无声钟守折扣三项修复；出征令与宿主 OnGUI 两处性能），`catalog.tsv` 插在总览之后、其余日志顺序各 +1，中英总览补 2.7.x 主线、v2.7.2 段与「最新」提示。未发布版本内部的回归（复审 001、004～007 等）不写进日志。
- Wiki 站点：整站 sync 前给 `wiki-site/docs` 做字节快照，sync 后只差行尾的 8 页按快照还原，只留新日志两页与两份总览；`vitepress build` 通过、RSS 61 个版本，导航 80 条通过。
- 版本号：`info.ini` 2.7.1 → 2.7.2（不进 git），已拷进游戏 `Mods/BossRush/`，SHA-256 一致。
- 工坊简介：`D:\code\ykf\a.md` / `b.md` 的 v2.7.1 段换成 v2.7.2、Wiki 链接指向 v2.7.2（预算只够放一个版本段）；`workshop_description_budget.py` 两份 OK（7699 / 7697，上限 7700）。
- 验证：全量守卫 804 / 0；全量执行回归 174 / 0（`AuditCombatSeptember` 补 `GAME_PATH` 后单跑通过，`EclipseBloomParticles` 单跑通过）；PowerShell 正式真编译 `Build succeeded!`，未设 `BOSSRUSH_DEV_BUILD`，`check_dll_identifiers --expect absent` 30 个 Dev 标识全无；`Build/BossRush.dll` 与游戏目录同为 `23A573BA92EF0917A5EE1CF8349ED61C9F82C9A888C2A43B663D42B1FAD19E36`，资源发布 82 个包 SHA-256 校验通过，`production_icons`（`9d7a244b…`）与 `zhurong_equipment`（`b1c9de3a…`）与仓库一致，WikiContent 已随构建部署。
- 未做：提交与推送、工坊上传（owner 自己贴简介）。本版新内容的 L3 仍未实机：祝融 `M_EQ_ZHURONG_01`～`06`、签到好感 [L3-STARDEW-01..05]、重铸 [L3-REFORGE-PRICE-04..06]，以及本日复审一节的 12 条清单。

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

## 2026-11-28 祝融喷火器对照官方源码审核全修：小明货架自己找商店、登记写失败留警告、Wiki 补技术中心（COMPAT；L1/L2 + 正式真编译部署；L3 待 owner）

- 依据：owner「请你结合鸭科夫源码文件夹全面审核一遍」，审完「全部修复」。
- 货架（`ZhurongBlueprintShop`）：小明的商店挂在 `Building_Merchant_Ming/Func/Spawner_Ming` 异步刷出的他本人身上（离线读包：不按时段、`whenToSpawn=0`、不消失），比进基地时共享 `ObjectCache.GetStockShops()` 那一轮扫描（`InjectAchievementMedalIntoShops` 等）晚，缓存只在空或有死对象时重扫，补货大概率永远看不到他。改为自己记住小明的商店：需要补货又没找到时随 2 秒同步 `FindObjectsOfType<StockShop>()` 按 `Merchant_Ming` 找，不需要补货又没找到过时直接返回；`ZhurongMingQuest.OnSceneLoaded` / `OnDestroy` 清引用。
- 登记：`UnlockFormula` 前置改看 `TryUnlockFormula()` 返回值，写失败打 `Debug.LogWarning`（官方仍会收走蓝图，交过任务的由货架补回）。
- Wiki：中英喷火器页（WikiContent 与 wiki-site）补「小明在基地建筑技术中心 / Tech Center，没建先建」（官方建筑 `Merchant_Ming`，前置官方任务 916）；临时目录跑 sync 与手改页逐字一致（只差行尾）。repowiki「祝融喷火器（Zhurong）」同步。
- 核对无问题：官方给予者任务列表是惰性查询、投影每拍自同步，小明晚刷不影响接任务；带火 AK-47 的 `muzzleFxPfb = MuzzleFlash_Fire`（`Fire` / `Spark`）、`buff = 1121_Buff_Burn`（`BuffFx_Burn` / `Spark`），与 `ZhurongOfficialFire` 读取一致；蓝图克隆只改副本；黑市排除 `Formula` / `Formula_Blueprint`；买价 20,000、卖价 500。官方 `GetAllTypeIds` 含动态物品、蓝图必须保留两个蓝图标签，但官方按标签随机的掉落都不抽这两个标签：95 个关卡场景里的 5630 个 `LootBoxLoader` 与 388 个 `LootSpawner`、23 个预制体箱都不引用（离线读包，原始字节也搜过），黑市把两者列在排除里，蓝图不会从官方随机掉落里出来。`IsFormulaUnlocked` IL 42 字节、无强制内联标记，超过 Mono 默认内联上限，补丁被内联绕过的风险低（仍留 L3 ④）。
- 守卫：`ZhurongWiringGuard` 新增补货不走共享缓存、按商人号现找、两处清引用、写失败警告、中英 Wiki「技术中心」；反向 7 处均转红并按 SHA-256 还原，上一轮 9 处仍转红。
- 验证：全量守卫 802 条全过；全量执行回归 173 / 1，唯一红项 `TidegateExportOrigin` 与本次无关（夹具里的本地 HTTP 服务回 403 时连接被 Windows 中止，WinError 10053），随后经 runner 单跑 3 次、直跑 3 次均通过，判为偶发，合计 174 / 0；隔离与正式真编译均 `Build succeeded!`；Wiki `vitepress build` 通过、导航 80 条通过；正式构建已部署，游戏目录 `BossRush.dll` 与两份 WikiContent 喷火器页按 SHA-256 与仓库一致。L3 待 owner：交过任务后卖掉蓝图、重进基地，技术中心的小明货架上有一张 20,000 的蓝图（`M_EQ_ZHURONG_01` ③），不合格 = 货架上没有。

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

## 2026-10-21 丧尸模式专项审查与修复（COMPAT，L1/L2，未部署）

本轮修复五项新发现与一项既有问题：CR-2026-10-21-004 撤离工厂接受结算回执后才返程；005 现金到账先提交点数、异常时核对官方余额，通知故障不重复发钱；006 开波回收已销毁星点登记，即使实体掉落列表为空也执行；007 三种预警自然过期补结算，避免低帧率漏触发；008 骚扰弹按帧轨迹检测并停在原目标点；CR-2026-10-20-001 三叉/散射移除二次削伤，保留选卡代价。Mode F 未提供新回执时沿用既有工厂行为，新增字段为可选、无存档格式变化。

验证：全量守卫最终 747/747 通过；相关生产执行回归 15/15 通过，覆盖 ZombieMode 八项、EnemyRecoveryRuntime、IntegrationThirdReviewFixes、SpawnPositionPolicy、EnemySpawnRuntime、ModeEFEnemySpawnRuntime、AuditModeLifecycle、RuntimeOwnership。新增或修改守卫与关键行为的隔离反向验证命中预期失败，按字节恢复后通过；报告分别在 `Build/zombie-extraction-negative-probes.json`、`Build/runtime-regressions/ZombieModeRewardRuntime/spread-negative-fz8x8w66/`、`Build/zombie-audit-20261021/star-cleanup-probes/`，预警/弹体修复前失败日志在 `Build/zombie-threat-review-20261021/`。

Windows 正式构建退出码 0，无 Dev，2 条既有 ModeH CS0649 警告；使用游戏 Managed 实体拷贝，编译期间 1,220 项源码/脚本哈希未变，真实游戏 DLL 哈希未变。独立保存产物 `Build/zombie-audit-20261021/BossRush.dll`，SHA-256 `210DC19AEBAE4CCD10431F7365C56E9F209106E086461A883F4D65ED0B2C70BA`；构建日志、源摘要、结果与隔离回归汇总均在同目录。未部署、未启动游戏或访问玩家存档。原第 13 / 23 波 Collider NaN 的首写来源仍未证实，本轮修复不得代称该根因。

另纠正中英 Wiki 与开局注释的旧“2,000 发”承诺（SAFE）：当前游戏说明、实际发放和 2026-10-17 回归均为普通弹药一组、重弹药至少 4 发，未修改数值。相关 Wiki 守卫、数量执行回归与站点构建通过。台账容量守卫发现超限后，将 9 月 27 日两项已闭环记录按原字节归档，证据在 `Build/zombie-audit-20261021/ledger-archive-proof.json`。

审查剩余项（Open，P2 / COMPAT，L1）：CR-2026-10-21-009 即时退款与欠账持久化同时失败后，HostLifecycle Reset 丢失暂扣事务；CR-2026-10-21-010 欠账读取异常被当作 0，随后成功写入可覆盖旧债。均有明确故障分支证据，无正常玩家 L3 复现。前者需单独设计存档身份、换槽/删档/销毁与重试 owner，后者需 TryRead 区分缺键与读错并补故障执行回归；本轮未扩大欠账协议和生命周期。具体路径与触发条件见 CODE_REVIEW_FINDINGS 同号记录。

L3 验收：Z1，单弹枪选三叉/散射后对同种敌人比较全中伤害，仍应体现散射的 5% 枪伤代价，但不能额外只剩原来五分之一；切枪/退局后属性恢复。Z2，Boss/特殊怪预警结束须结算一次，暂停不偷跑、来源死亡/换局不补击；骚扰弹穿过玩家要命中，玩家侧移及目标点后方不误伤。Z3，正常完成多波并撤离，净化点兑现金只发生一次、背包掉落保留、可再次入场；付款不可用须留场保留点数并能重试。Z4，分别覆盖 12→13→14 和 22→23→24 波，身体/头部命中应持续扣血、圈外满进度能结算。未采样帧耗，记录数量回归不等于实机无性能问题。

## 2026-09-30 天空岛第二轮：Mod 武器进池、去浮空字、NPC 单气泡、航路任务点了没反应（COMPAT，L1/L2）

- 武器池（owner 定）：官方与其它 Mod 的武器都进池、口径不再过滤；只排除本 Mod 自己的 500001–500999（主动能力绑主角、且是 Boss 奖励 / 传说级掉落）。枪仍要求有同口径弹药（没弹药 AI 打不响）。`TypeIdLedgerGuard` 豁免 500999 号段上界字面量。
- 搜刮箱与采集点头顶的浮空字整块删掉（连同距离门控与语言重写）；四个守卫同步改为「不得再挂世界字」，真实加回 TextMeshPro 字段四个都转红、按字节还原。
- NPC 一堆气泡：官方只在交互组宿主 Awake 里关组员气泡，Mod 运行时后加的组员（剧情「聊聊航路」、航路任务、各 NPC 送礼 / 服务选项）各挂一个气泡，还按各自偏移散在身上（任务给予者写死 0.1 米，「!」挂在腰上）。`NPCInteractionGroupHelper.AddSubInteractable` 现在 setup 前继承宿主偏移、setup 后 `MarkerActive = false`，全 Mod 的交互组都只剩宿主一个气泡；任务「!」在宿主气泡正上方 0.5 米。
- 航路任务点了没反应：运行时 `AddComponent<QuestGiver>` 拿到字段初值 `finishWhenTimeOut = true`、读条 0 秒，任务页开出来的下一帧交互「读条完成」自动结束，官方 `OnInteractStop` 把页关掉。setup 写 `finishWhenTimeOut = false`（官方预制体的序列化值）。新守卫 `NPCGroupMarkerAndQuestGiverGuard`（4 条内存反向探针）。
- 搜刮箱外观（owner 问要不要换）：现在用的是官方 `LootBoxPrefab`（敌人死亡掉的包），全局预制体里没有别的容器；方案待拍板，未动。
- 验证：守卫 changed-only 除缺 shapely 外全绿；天空岛 16 个执行回归全过；正式编译并部署，`BossRush.dll` SHA-256 `422984C2…` 与 `Build/` 一致（非 Dev；同时含另一会话正在改的 `SkyIslandWorldStory.cs`）。未实机。

## 2026-09-30 天空岛普通巡守密度与固定外形（COMPAT / SCHEMA+ / OPERATIONAL，L1/L2）

新增独立巡守 owner 与 112 个固定点，A6/B8、C10、D/E/F各12、G/H各14、四小岛各6；十二套固定外形、八档由弱到强。原 22 个 Boss/剧情遭遇组不改，普通 active+pending上限24；近远恢复同 Actor/HP/装备，死亡本趟不重刷，晚到创建回收。724个不同守卫、Windows正式编译、16组相关执行回归及Wiki构建通过；调度器346断言与7变异、点位18反例、3修改守卫反向验证通过。实际DLL与配置已部署并核SHA，源码/完整观察步骤见 [密度交付报告](docs/reports/sky-island/2026-09-30-天空岛普通敌人密度与固定外形.md)。没有运行游戏或读写玩家存档，DENS-01～05待L3；此前生产审查问题仍未闭环。

## 2026-09-30 天空岛整体生产审查（未闭环，SAFE 审查记录）

候选 `a8d4c694` / 作者 `8bda2f38` 当前不能整体生产验收通过。CR-2026-09-30-002～012 为 3 项 P1、8 项 P2：主菜单/死亡/撤离的资产结算边界，两居民配偶跟随，婚后衰减，加载异常恢复，长帧漏采，警示恢复，总状态漏红、Shader 默认路径和音频异常停止。完整发现、资源核对、两个生产逻辑 L2 反例及 PROD-SKY-01～09 清单见 [审查报告](docs/reports/sky-island/2026-09-30-天空岛整体生产标准审查.md)。本轮只审查，未改生产代码或运行游戏；L3 待验，旧 F3 PASS 不作为当前候选通过证据。

## 归档索引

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
