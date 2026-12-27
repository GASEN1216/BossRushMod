# AI 协作文档收敛迁移记录

## 2026-12-11 隔离游戏自动化测试：打开即静音（SAFE / OPERATIONAL）

owner 要求把「使用隔离游戏、无窗口 Unity 自动化测试，打开时静音」写进 docs 与各 agent 记忆。新增 `docs/architecture/隔离游戏自动化测试约定.md`（授权边界、打开即静音、进程与清理），根 `AGENTS.md` §8 的隔离副本一句补上「打开即静音」并指向该文；`docs/guides/Windows隔离游戏进程与无窗口采样.md` 与 `docs/README.md` 同步入口和检查顺序。探针 `LiveBoot.cs.txt` / `ArenaSample.cs.txt` 在 `AudioListener.volume = 0` 之外把官方 FMOD `Master` 总线静音并写 `audio muted` 日志（依据 `docs/contracts.md` §7.1：`Bus.Apply` 只控制 FMOD）；`live.py up` 缺该日志时打印重建提醒。各 agent 入口仍只转发 `AGENTS.md`；工具记忆 `.cunzhi-memory/rules.md`、`.cunzhi-memory/preferences.md` 与 `.workbuddy-ai/memory/2026-12-11.md` 同步，repowiki「测试自动化」记同一专题。未启动游戏、未编译生产代码；两个探针用本机游戏 DLL 单独编译通过，静音是否实际出声仍待隔离副本 L3。

## 2026-12-10 AGENTS.md §4.3、§10：NPC 委托与九张蓝图（SCHEMA+ / COMPAT）

owner：「尽可能的合理，贴近原版的逻辑」「我们mod的设为材料总价值约为成品价值的 2.6–3.0 倍」。新增 500452–500460 九张蓝图 / 配方，根 §4.3 登记范围推到 500460、下一可用 500461，`docs/contracts.md` §1 与物品 ID 表同步；根 §10 已授权例外追加 NPC 委托段 590224–590299（现用 590224–590240）；contracts 记下 `BossRush_NpcQuests_v1` 存档键与三条链的口径，`Common/UI/AGENTS.md` 的授权范围同步。

## 2026-12-02 构建与夹具目录归属

仓库规则补充仅编译开关和 DLL 部署失败退出码。测试规则记录夹具目录的创建标记与路径核验，旧目录缺少归属证据时保留。

## 2026-11-28 祝融喷火器蓝图台账与小明任务授权（SCHEMA+ / COMPAT）

新增蓝图：祝融喷火器（500222），根 §4.3 登记范围推到 500222、下一可用 500223，`docs/contracts.md` §1 与物品 ID 表同步；根 §10 已授权例外追加 owner 2026-11-28 授权的小明祝融喷火器任务 590218，contracts 记下 `BossRush_Zhurong_Acquisition_v1` 存档键、590218 的口径与小明货架补货随官方商店存档写库存一事。祝融喷火器原来路（折翎的兵器架）已撤，contracts 与物品 ID 表的 500221 条目改为任务与蓝图。

## 2026-11-20 物品冷读档的自动回归（COMPAT）

根 §4.2 与 `tests/AGENTS.md` 同步 Guards 工作流的 Windows 隔离回归入口。物品恢复夹具在公开源码上执行，正式 DLL 仍按本机游戏程序集构建。重复编号和保存后再次读档的约束见 `docs/contracts.md` §6。

## 2026-11-19 收集品 TypeID 台账与收藏册引导授权（SCHEMA+ / COMPAT）

新增 100 件收集品（500119-500218）与收藏册（500219），根 §4.3 登记范围推到 500219、下一可用 500220，`docs/contracts.md` §1 与物品 ID 表同步；根 §10 已授权例外追加 owner 2026-11-19 授权的 Jeff 收藏册引导 590217，contracts 记下 `BossRush_CollectionBook_v1` 存档键与 590217 的口径。`architecture/modules.json` 新增 `collectibles` 模块并重生成 `MODULES.md`。

## 2026-11-13 仓库入口实体、官方对话与重进规范（COMPAT / SAFE）

按 owner 要求，把 NPC 完整对话统一复用真实 DialogueActor + 共享 DialogueManager + 官方 DialogueUI 写入根 §4.14、Common/UI 与 Integration 规则；纯操作确认仍用共享确认框。新增对话取消所有权、已确认事务/未确认选择、切图取消、双语分页与重入验收说明。将“所有可见硬实物必须有合形实体”落入根 §4.16 和 SkyIsland §6.1，纠正教程把 0.12–0.6 m 一律无碰撞、玩法点重叠就只删家具 collider 当作通用方案的旧句；低矮物改按实际胶囊通行与视觉语义处理，历史审计口径显式分开。详细规范扩充 §4.1、§6.3、§6.4；new-map 原型/组装/接入/验收、contracts、两图知识库与人工覆盖同步。入口 READY 仅证明创建时刻，不再用它推断持续可见；同名 Scene 重进按实例与请求 generation 核验。修复和本次证据见 `docs/reports/testing/仓库入口_2026-11-13_实体对话与重进.md`。

## 2026-11-13 实机画面反馈与验收口径纠错（SAFE / COMPAT）

收到末班演练 11 PASS 及地面污迹/室内偏亮反馈后，补充官方灯加法叠加预算、原版数值用途核对、天气/相机雾现场诊断、贴花与 atlas 污迹分层定位、内容移除和透明数据合同的边界。长期结论同时落入官方复用规范、渲染规范、contracts §7.1 和 SkyIsland 规则；两图知识库及人工验收表同步，纠正潮闸知识库表格仍指向旧 SkyIslandOutdoorDaylight 的引用。new-map 验收指南补充全项目 COVERAGE 与本套件 PASS/FAIL 的区分、零基线不能证明性能回归；修正其“干净签出恒有红、可自行排除”旧句，统一服从 tests/AGENTS 与 runner。带日期报告保留各轮产物身份，不把旧版实机或新增诊断当成本批画面通过。

## 2026-11-13 官方能力复用与双地图制作规范纠错（SAFE / COMPAT / WIRE+）

按 owner 要求，将末班编组站与潮闸镇本轮教训整理到 `docs/architecture/官方能力复用与自定义地图接入规范.md`，同步 new-map 分步指南、旧 Blender→Unity→Mod 教程、渲染与地图专题。契约 §7.1 收录已核实的官方 API 陷阱，`SkyIsland/AGENTS.md` §6.1 落下可随公开源码传递的关键约束，两图 repowiki 对齐当前接线。纠正“普通点光存在即可验收人物亮度”“高射线命中就是脚下地面”“草必来自原版地图”“贴花 alpha 可当共面层”“事件回调返回等于原生状态最终值”等误判；固定间距不是通用深度判据。规则、操作步骤、当前实现与带日期验收证据分别归位，旧报告保留历史身份，不把编译 / 回归写成实机通过。另纠正 contracts 末班剧情条目“没有官方任务”的旧句：当前已有授权 Jeff 引导 590216，仅镜像 Mod 事实，不扩展授权。既有存档、TypeID、任务 key 不变，未启动游戏。


## 2026-11-13 联机版同步主线（COMPAT / SCHEMA+ / OPERATIONAL）

同步 `main` 提交 `28438244`。`AGENTS.md` §4.3、`docs/contracts.md` §1 与物品 ID 表统一登记到 500118，保留 500009 与 500047 空洞，下一个可用 ID 为 500119。根规则 §10 与契约同步记录 Jeff 引导 590215、590216 的既有授权。独立联机构建与部署、双版本互斥及房间权威约定沿用联机版现行规则。

## 2026-10-21 自定义 NPC 姓名与迷雾接线教训（SAFE / COMPAT / WIRE+）

按 owner 要求，将本轮修复中可复用的约束落入 `Integration/AGENTS.md` 与 `Utilities/AGENTS.md`：友好 NPC 姓名由官方对话 / 商店管理，装备 / 近战补缺失的 `CharacterSubVisuals`，运行时图形准备后同步 Hidden，独立模型共用迷雾 owner，技能收尾不得清除迷雾状态。`docs/contracts.md` §7.1 同步官方源码与现装 FOW.dll / IL 核实的静默失败事实，明确友好阵营豁免、inactive 采样配置、首次观察后的永久显示语义与事件 / 缓存生命周期。守卫和执行回归入口随规则登记；不把离线替身当作实际遮挡、各视角画面或性能证据，不变更存档及公开 API。

## 2026-10-19 独立联机发布身份（COMPAT / WIRE+ / OPERATIONAL）

核实官方 ModInfo / ModManager：name 约束 DLL 与入口类型的名字，不是硬编码 BossRush。旧 FIX_TRACKER 中“官方加载器要求 name = BossRush”只适用于当时的单 DLL 包，标记历史限制。当前增加 BossRushCoop 独立入口并保留 BossRush 核心程序集以兼容 typed 存档，规则落到 AGENTS 与 contracts，联机适配和构建专题同步。修正知识库“未装 COOP 完全原单机”的笼统表述：离线账本与反射 / 补丁额外工作仍存在。用户决定不合并 main，只准备独立候选；实机未闭环不改写为通过。


## 2026-10-13 原版 COOP 房间适配（COMPAT / WIRE+ / SCHEMA+）

以实装 API 和上游源码为依据登记联机边界、房间身份、负数 AI 标识、真实换图屏障、个人收据和可破坏机关身份。Mode H 增加独立个人联机凭证，保留原 Season/现金/押品 key 与赔率。contracts 的历史“首发唯一 Harmony”段改为当前单机控制加可选联机租约边界；这不是对其它全局补丁策略的授权。统一联机知识库和各专题随代码同步，证据限 L1/L2；未把隔离编译或模拟 16 人写成实机兼容结论。

## 2026-10-10 拉取更新与节拍器编号合并（COMPAT / SCHEMA+）

拉取 1f32b473，保留点名册 500106，owner 授权本地钟守节拍器改为 500107；TypeID 台账、黑名单、百科及守卫同步，下一可用 500108。钟守商品登记到远端新增的 permanent.shop 蓝图接口，专属贝壳兑换先于通用现金商店装配；浮舟现金商店、库存与婚后入口保留。未读写玩家存档，不将两种物品互相迁移。

## 2026-10-10 浮舟渡口商店收尾（COMPAT）

为 Search_A 渡口工台补通用商店子选项，与浮舟本人共用好感和商品配置，覆盖婚后离岛与居民生成失败。核对本机 resources.assets 的 UICanvas 注册及官方 LevelConfig → LevelManager prefab 创建链，确认当前官方 UI 包含 StockShopView；修正 SkyIsland/AGENTS 对独立地图商店 UI 的笼统说明。备用入口不占故事面板选项，生命周期由 WorldStory 装配和清理。中英 Wiki、验收步骤与专题文档同步。

## 2026-10-09 点名册获取角色纠正（COMPAT）

用户纠正小满是普通玩家不易接触的示例 NPC，指定护士、哥布林及天空岛六位居民为内容分配范围，并保留不再往叮当商店追加的要求。点名册改由天空岛登云码头浮舟的航前杂货出售：好感 3 级、库存 1、售价 20000。蓝图、物品中英描述、Wiki、物品台账与专题文档同步修正；原小满交付报告标为历史。通用可选商店与原关系 ID 保留。


## 2026-10-09 点名册与自定义 NPC 获取分配（COMPAT / SCHEMA+）

新增 500106 教导主任的点名册，同步根 AGENTS、contracts 与物品 ID 表，下一可用为 500107。按用户本轮要求，将新物品按主题分配给已有自定义 NPC 的获取约定补入 Integration/AGENTS；点名册由小满旧物摊出售。核实现有永久捏脸 NPC 已支持婚姻但没有商店入口，本轮新增可选 permanent.shop 数据及通用交互；旧蓝图缺省仍无商店。对应 Wiki 与 NPC / 装备专题随代码更新。

## 2026-10-10 新增商品分配与钟守节拍器（SAFE / COMPAT）

按用户要求：后续新增商品不再加入叮当商店，优先选背景合适的已有可结婚自定义 NPC，核实商店与婚后入口。根 AGENTS §4.16 与 Integration 规则同步。代码核对发现永久居民此前未实现通用商店配置；本次只为无声钟守启用商品入口，独立岛图使用共享兑换弹窗与既有物品事务，20 枚背包贝壳换一件钟守节拍器，婚后基地相同。TypeID 原在本地暂用 500106；2026-10-10 合并已发布点名册后，经 owner 授权改为 500107，下一可用 500108，不改旧存档字段。

## 2026-10-08 并发提交合并核对（SAFE / COMPAT）

提交推送时远端新增 57a65f15 空仓地雷盒，实现已合入当前分支。台账同时登记 500104 星阙与 500105 空仓地雷盒，下一可分配号 500106；下方两侧提交前的“未包含实现”描述是历史快照。保留双方编译清单、本地化、注册、Wiki 与回归入口。沙暴专题原 CR-2026-10-08-001～004 与远端审查编号冲突，本次顺延为 010～013，相关本地报告同步；005～009 不变。

## 2026-10-08 提交前 TypeID 占用台账核对（SAFE）

私有台账 c363d3c 已把 500105 分配给空仓地雷盒，本分支只实现到 500104。根 AGENTS 与 contracts 同步登记范围到 500105、下一可分配号到 500106，并明确登记占用不等于本分支已有实现；不删除另一项内容的记录，不复用编号，不改守卫放行。原 SkyIslandFieldcraftGuard 的跨台账不一致据此消除。下方早先 500105 可用的记录为当时快照，现已被本条替代。

## 2026-10-08 沙暴冠军与星阙（COMPAT）

按当前实现补齐 500104 星阙的根规则、契约与物品台账；旧本地物品表所写的叮当商店来源不对应当前代码，按本次用户选择改记第六章冠军专属掉落。下一可用 TypeID 为 500105。
## 2026-10-08 空仓地雷盒 TypeID 台账核对（SAFE / COMPAT）

本次新增装备前核对发现：`docs/reference/Bossrush使用物品ID表.md` 已登记 `500104` 为星阙，根 `AGENTS.md` §4.3 与 `docs/contracts.md` §1 仍只记录到 `500103`；当前源码中未检出星阙登记。本次保留本地台账既有 `500104` 内容，空仓地雷盒顺延使用 `500105`，同步根规则与契约的登记范围，下一可用为 `500106`。本条仅记录台账冲突及修正，不将星阙的本地登记视为运行时实现证据。

## 2026-10-07 独立深度复审（COMPAT / WIRE+ / OPERATIONAL，L1/L2）

新增复审报告 `docs/reports/reviews/2026-10-07-最新提交独立深度复审.md`，当前根台账引用的 2026-10-06 完整报告本地缺失，只读既有台账并从生产代码、官方源码和现装 DLL 重建证据，没有伪造旧报告正文。天空岛资源重新实读已包含三件搜刮箱 Mesh，旧红项作为历史保留并在本轮更正。契约 §7.1 新记官方 saving 异常闩与 Pay(Cost) 现金预检溢出，以及受控恢复的明确边界。相关知识库同步到当前生产调用与测试边界。

## 2026-10-07 独立复审的规则与资源证据更正（SAFE / COMPAT / WIRE+）

天空岛规则中“小包只有两个材质”的描述漏了现有守卫要求的搜刮箱网格，已按构建器、包内对象和守卫补正；2026-10-06 缺网格结论保留为历史，当前资源重新实读和部署证据见本日复审报告。刷怪设计文档的丧尸 NavMesh 强制路径改为生产 `TryResolveReachableFrom` 的官方 A* 优先契约。根 findings 中旧 G／丧尸禁入描述按用户明确的“仅鸭王杯禁止”纠正。加载异常后的原生操作、返航重试和目标角色快照边界补入 `docs/contracts.md`。

## 2026-10-06 第二轮反馈裁决与证据更正（COMPAT / SCHEMA+ / WIRE+）

用户明确仅鸭王杯禁止携崽，覆盖旧 G／丧尸禁入范围，契约和专题已按实际门控、清场与战斗接线更新。用户确认押注只扣本金、上限按余额÷真实倍率，撤销上轮固定 20,000 额度；赔付分数和结果为向后兼容可选字段。

第二轮真实存储订阅和跨进程文件回归复现“报个名”重置，取代上轮仅正常保存路径的“未复现”结论。晴岚黑屏定位官方黑幕引用计数配对及早期取消缺口，补精确租约恢复和运行时 GBuffer 准入。天空岛归航钟没有女巫生成环节。历史首轮结论保留在修复台账，当前报告重写为最终实现。


## 2026-10-06 用户反馈规则校正（COMPAT / SCHEMA+）

`docs/contracts.md` 登记 Boss 生命比例可选配置与普通 Raid 宠物范围；`SkyIsland/AGENTS.md` 明确 1000 生命为 100% 设置时的基准保底，玩家设置的 10%–200% 在基准之后应用，数值从已有 owner 显式传入。相关专题同步实际代码，不将未复现的征程清空、未接序章刷怪或具体敲钟个案写成已确认缺陷。为保持宿主 partial 预算，原 ModConfig 类型查找实现迁入已有 API 类型并由所有旧调用点复用。


## 2026-10-01 docs 与资源改走私有仓库（SAFE / OPERATIONAL）

按 owner 要求，根 `AGENTS.md` §3、§13 与 `docs/AGENTS.md` 把「`docs/`、多数 `Assets/`、`ArtSource/` 默认 local-only」改为「不进公开仓库，多机同步走私有仓库 `GASEN1216/BossRushMod-private`」，并写明 `private-sync.ps1 sync` 的推送已授权、不再为别的文档或资源新增 `.gitignore` 放行。守卫直接读的那几份仍留在公开仓库，CI 不受影响。`docs/guides/私有仓库同步.md` 补「另一台电脑拉代码编译测试」一节：只拉公开仓库也能编出 DLL，但部署会缺资源或带旧资源。同日按 owner 要求，`compile_dev.bat` 编译前自动跑 `private-sync.ps1 sync`：没有私有仓库或脚本就跳过，失败只警告、继续编译，`BOSSRUSH_SKIP_PRIVATE_SYNC=1` 可关；`compile_official.bat` 不变。

## 2026-09-28 遗种背包合同修正（SCHEMA+ / COMPAT / WIRE+）

按用户要求把无效的官方 PetProxy 加格子改为崽独立背包，docs/contracts.md §6.2 与知识库遗种巢系统同步。旧借席桥仅留给 Dev 探针，生产改用官方 Inventory / LootView，按 pet.id 的可选 backpackJson 持久化，版本键保持 v2。专题补充滚轮输入归一与重伤待办清理；DownedCount 是累计次数，F3 漏检指标原误用累计值，现同步修正验收口径。

续查补充官方 ItemTreeData 连接类型不能直接 JsonUtility 序列化的边界：背包改走共享 JSON 的完整树快照，恢复 owner 负责失败节点回收；只读缓存官方 OnItemLoaded backing field，按官方顺序通知既有订阅者。§6.2 同步物理保存失败保留容器、主角 / 槽位隔离及反射字段版本检查；没有新增持久化引擎或物理落盘入口。

## 2026-09-28 宿命回响入场文案合同修正（COMPAT）

按用户要求删除 Mode G 入场 Disclosure / Cost / Cancel 文案和按钮，保留 ESC 取消与退款，三条规则居中；旧 §3.1 强制披露要求不再作为当前入场 UI 合同，相关守卫同步用户要求。

## 2026-09-28 丧尸刷怪点来源规则修正（COMPAT）

按 owner 本次“复用官方刷怪的位置”要求，ZombieMode/AGENTS.md 取消“仅 BossRush 画像、不混入原版 CharacterSpawnerRoot”的限制，明确复用既有官方 Points 缓存、画像 / 候选环回退以及生成前的 NavMesh 完整路径校验。历史文件名 ZombieModeBossRushSpawnPointsOnlyGuard.py 保留以兼容现有调用，实际断言和 tests/README.md 已同步新行为；ZombieModeReuseCompatibilityGuard 不再把允许 Raycast 兜底的 helper 当成安全落点证明，改守实际 NavMesh 采样和完整路径。知识库同步毒疫官方 Buff 与商人单一入口说明。

## 2026-09-28 天空岛修复规则与台账收敛（SAFE）

天空岛专项规则将已过时的作者工程绝对路径改为 `tools/unity_project_path.py` 解析入口，并落下本轮实际寄存回执、自动组选敌与爆炸缓冲恢复约束。剧情专题纠正旧“先交付事实再 SendToPlayer”的说明，与当前任务事务和岛上缓冲口径一致；生产复核、自动化与本地化专题补充缓存、采样和语言刷新边界。为满足台账预算，将 2026-09-27 生产就绪审计的代码修复闭环段按字节归档，根库保留索引及未完成 L3 提醒，原文 SHA 证据位于 `Build/sky-island-fixes-20260928/ledger-archive-proof.json`。

## 2026-09-27 独立审计修复与合并（SAFE / COMPAT / OPERATIONAL）

七项确认问题及合并适配见 `architecture/MIGRATION_REPAIR_20260927.md`。根规则保持 180 行，将远端新 ScrollRect / 引导 UI 细则保留在 `Common/UI/AGENTS.md`；根补正式构建须移除 Dev 环境变量、已授权 Jeff 引导任务段。五类上下文按磁盘重新计量，台账保留双方记录并恢复顶部归档入口。两篇当前本地专题改正天空岛路径。模块索引、回归清单、覆盖表与实机步骤同步；计划状态明确新修复版尚未部署，未把历史 L2 / 部署记录当作本轮 L3。

## 2026-09-25 天空岛判夜口径改正（SAFE）

- `DebugAndTools/SkyIsland/AGENTS.md` 与 `docs/contracts.md` §7.1 的「夜是 19–5 点」与官方运行时不符（F3 实机读 `TimeOfDayController` 为 22 / 6，反编译初值 19 / 5 被 prefab 覆盖），随代码改为 22–6、夜里约 8 分钟，并写明以实机读数为准、不照抄反编译初值。
- `tests/AGENTS.md` 补记 `tests/fixtures/Directory.Build.props` 排除夹具本地 `obj/`、`bin/`。

## 2026-09-22 官方任务授权范围扩到鸭王征程（SAFE）

根 `AGENTS.md` §4.14 与 §10 的 `Duckov.Quests` 授权文字改为「天空岛跨局主线 + 鸭王征程六章（590101–590106，给予者官方 Jeff）」，任务表按子系统各一份、投影核心只有 `Utilities/OfficialQuests/` 一份；`Utilities/AGENTS.md` 加 `OfficialQuests/` 职责边界；`docs/contracts.md` §7.1 加征程一行与 ID 保留段、§3.2 加 `chapterId` / `clueId` 冻结说明与基地侧目标口径；教程 `docs/guides/官方任务系统接入教程.md` 加 §12a「多客户端：共享投影核心」。

## 2026-09-20 头盔佩戴与装备尺寸口径统一（SAFE / OPERATIONAL）

按实际官方挂载源码、两龙参考、源网格及 owner 雷霆试戴反馈，修正旧教程的底部原点、统一负 Y 偏移、bounds 约 0.8、根节点全部重置等错误。补充源网格轴向与盔壳中心的区别，Blender 标准化和 Editor 佩戴变换分开；唯一校准表为 `tools/helmet_fit_profiles.json`。同时纠正制作教程建议 600xxx ID 和“仅放包无需内容接线”的旧说法。更新两篇头盔护甲教程、Tripo 教程、模型绑定知识库、根/Integration AGENTS 与 contracts，统一入口为 `docs/guides/头盔佩戴与装备尺寸校准.md`。关键约束由入库规则和 HelmetFit 两项检查承载，不只留在 local-only 文档；第一阶段文档保留历史并注明 owner 确认及第二轮入口。


日期：2026-07-01  
范围：登记知识库和文档维护入口；同一提交另含 Mode G 功能基线。

## 1. Inventory 摘要

| 路径 | 旧用途 | 处理 |
| --- | --- | --- |
| `AGENTS.md` | 根级协作规则 | 合并重写为唯一事实源 |
| `CLAUDE.md`、`GEMINI.md` | Claude/Gemini 入口 | 改为薄转发 |
| `.github/copilot-instructions.md` | Copilot 入口 | 改为薄转发 |
| `.cursor/rules/agents.mdc` | Cursor 入口 | 保留 frontmatter，正文改为薄转发 |
| `README.md`、`README_EN.md` | 用户/开发总览 | 保留；README_EN 补 AI 入口提示 |
| `docs/AI使用提示词.md` | 旧 AI 提示词和历史需求片段 | 改为转发/归档说明，保留少量原则到 AGENTS |
| `docs/代码审查/CODE_REVIEW.md` | 旧审查方法 | 内容迁移到根 `CODE_REVIEW.md`，旧路径转发 |
| `docs/代码审查/CODE_REVIEW_FINDINGS.md` | 旧 confirmed findings | 迁移到根 `CODE_REVIEW_FINDINGS.md`，旧路径转发 |
| `docs/协作/FIX_TRACKER.md` | 旧修复流水 | 迁移到根 `FIX_TRACKER.md`，旧路径转发 |
| `docs/architecture/*.md` | 专项架构约定 | 保留，AGENTS 索引 |
| `.kiro/specs/architecture-extensibility-refactor/*` | 历史重构 spec/plan | 保留为历史，不作为当前规则源 |
| `.cunzhi-memory/*`、`.claude/*` | 工具私有记忆/计划/权限 | 不迁为 canonical；仅记录冲突/偏好 |
| `skills/*/SKILL.md`、`codex-skills/*/SKILL.md` | 技能工作流 | 保留；与 AGENTS 冲突时以 AGENTS 为准 |
| `docs/飞书应用密钥.md` | 本地敏感资料 | 未展开迁移；只记录不要提交/泄露 |
| 大量 `docs/design`、`docs/design`、`docs/superpowers`、`docs/视频策划` | 设计稿、历史计划、内容策划 | 保留为参考，不作为协作规则 |

## 2. 保留并迁移的规则

- 新增 `.cs` 必须加入 `compile_official.bat`。
- 仅 Windows 能真正编译，WSL/Linux 不能声明“已编译验证”。
- TypeID 严格递增、不复用、不回填空洞。
- `DisplayNameRaw = "BossRush_*"` 必须配本地化注入。
- Boss 生成后敌对性安全网 `SetTeam(Teams.wolf)` 不得移除。
- 静态/全局事件订阅必须幂等并退订。
- 防御式 catch 是宿主防崩策略，不成批清理。
- Config 三层归位、Hooks 分层、Utilities 边界、BOSS 模板约定继续有效。
- Python guard 与被守卫结构同步。
- ZombieMode 不接共享 mutator roll，loot 类变异不回归。
- 审查只记录 confirmed finding；seeded lead 不等于 bug。
- 修复后记录验证方式、失败尝试和兼容分类。

## 3. 改写压缩的规则

- 多个 AI 入口重复的红线被压缩进根 `AGENTS.md`，入口文件只保留转发。
- 旧 `CODE_REVIEW.md` 的 9 维检查清单压缩为阶段式审查和必查清单。
- 旧 `FIX_TRACKER.md` 模板保留核心字段，新增兼容分类和 owner decision。
- Kiro/spec 中“行为保真、先结构后语义、小步验证”被保留为 AGENTS 的修改前/修改后要求。
- `.cunzhi-memory` 中“低端机可用不是过度删减”被归并为性能审查语境，不单独作为硬规则。

## 4. 覆盖或废弃的旧规则

- 旧 AI 入口中的重复红线不再独立维护。
- `docs/AI使用提示词.md` 中具体旧任务需求、地图坐标、一次性提示不进入 canonical。
- 旧 `bossrush-code-review` skill 中“所有 external-facing methods 都必须 try/catch + DevLog”的泛化要求被覆盖：新规则采用“保留防崩空 catch，关键初始化/绑定/存档路径补低噪声日志”。
- `.cunzhi-memory/preferences.md` 中“不生成总结性 Markdown 文档/不要生成测试脚本”的历史偏好被本次用户明确请求覆盖。本次创建迁移/审查/契约文档。
- `.kiro/specs/*` 中已完成的 P1/P2/P3 任务清单不作为当前待办，只作为历史证据。

## 5. 冲突记录

| 冲突点 | 旧说法 | 新采用说法 | 理由 | 是否需确认 |
| --- | --- | --- | --- | --- |
| 审查/修复文档位置 | 旧 AGENTS 说过程文档放 `docs/` local-only | 根级 `CODE_REVIEW.md`、`CODE_REVIEW_FINDINGS.md`、`FIX_TRACKER.md` 为当前入口，旧 docs 路径转发 | 用户明确要求创建这些根级文件；兼容旧路径 | 需要 owner 确认是否纳入 git |
| catch 日志 | `bossrush-code-review` 要求 external-facing method 都 DevLog | 防御式 catch 保留；只在关键路径补低噪声日志 | 当前 AGENTS/架构文档明确 catch 是宿主防崩保险 | 不需要，除非 owner 想更新 skill |
| AI 入口厚度 | Copilot/Cursor/Claude/Gemini 各自重复红线 | 全部薄转发到 AGENTS | 避免多处分叉 | 不需要 |
| docs 是否 git 跟踪 | docs local-only | docs 仍 local-only；根级新流程文档是否跟踪待定 | 兼容旧约定和新请求 | 需要 owner 确认 |
| 旧工具偏好 | 不生成总结性 Markdown | 本次生成迁移、契约、审查文档 | 用户当前明确要求 | 不需要 |

## 6. Needs owner confirmation

1. 根级 `CODE_REVIEW.md`、`CODE_REVIEW_FINDINGS.md`、`FIX_TRACKER.md` 是否要加入版本控制，还是仅作为本地协作文件保留。
2. 是否需要同步更新 `skills/bossrush-code-review/SKILL.md`，使其 catch 日志要求与新 AGENTS 完全一致。
3. `docs/飞书应用密钥.md` 是否需要改名为更明显的 local-secret 名称，或迁移到不被 AI 默认读取的位置。
4. 是否希望为 `ModeD/`、`ModeE/`、`ModeF/` 分别新增更细的子系统 `AGENTS.md`。本次只为 Integration、Patches、Utilities、ZombieMode、tests、docs 创建专项入口。

## 7. 以后 AI 应按什么顺序读

1. `AGENTS.md`
2. 最近目录的 `AGENTS.md`
3. `docs/contracts.md`
4. `CODE_REVIEW.md` / `CODE_REVIEW_FINDINGS.md` / `FIX_TRACKER.md`（审查或修复任务）
5. `docs/architecture/` 对应专项文档
6. README / 项目全景文档
7. 实际代码、构建脚本、guard

## 8. 本次未做

- 未修改业务代码。
- 未运行 `compile_official.bat`。
- 未运行 Python guard 全量套件。
- 未提交 git commit。

---

# 追加记录：登记 `.qoder/repowiki/` 详细 Wiki 内容库

日期：2026-08-12
范围：只改文档，不改业务代码。

## 背景

仓库 `.qoder/repowiki/` 已生成详细的 Wiki 内容库（约 290 个文件）：`knowledge/zh/` 模块级知识卡（`_index.yaml` 为模块索引）与 `zh/content/` 主题级详解（架构、模式、Boss、装备、NPC、调试等），此前未在任何协作文档中登记，导致代码变更不会同步维护该目录。

## 本次变更

- `.qoder/repowiki/README.md`：新增面向维护者的知识库导航、检索方式、文档边界和同步清单。
- `AGENTS.md`：阅读顺序、子系统地图、Golden Rule 4.13（代码变更必须同步 repowiki）、验证要求第 3 步（repowiki 同步检查）、第 11 节区分 `.qoder/` 工具材料与 repowiki、最后更新日期。
- `docs/项目全景文档.md`：目录结构总览、补充说明、第 11.4 节文档索引。
- `README.md` / `README_EN.md`：开发向说明指向 repowiki。

## 兼容性

本节记录的知识库登记为 `SAFE`；同一提交中的 Mode G 为 `COMPAT`（新增玩法、物品、持久化 key 与共享层接入）。

## 验证

以最终提交前实际执行的 Windows 编译、Python guard 和知识库静态检查为准。

---

## 2026-09-02 F3 复测暴露的文档与实际代码冲突

兼容分类：SAFE（事实校正）；对应生产修复为 COMPAT，明细见 FIX_TRACKER。

- Mode H 历史设计提案 §17.2 要求原 preset.canDieIfNotRaidMap=true，但实际 SpawnBridge
  早已在独立 clone 打开该字段。官方 Health 只在非 Raid 图据此保护角色，静态按原值拒绝会
  把全部 12 个候选挡在已实现的生成逻辑之外。当前约束以生成后的 Health 和真实死亡事件为准，
  其他静态资格、最低候选数和签名门保留；历史提案不再作为此字段的执行事实。
- 根 AGENTS 2026-09-01 的 BGM DTO/CS0649 记录属于当时版本。本次非空部署表实机读成空数组，
  现改为 BossBgmTrackTable 显式 token 解析；该文件字段有实际赋值，原四个 JsonUtility DTO 的
  局部 pragma 不再适用。一般 JsonUtility 字段契约仍不改变，未批量改造其他 DTO。
- 旧注释将 SetHealth(0) 或 F10 称为 Health.Kill 不准确。官方 SetHealth 只写生命值；
  标准验收和 Mode H 死亡认证必须走 Hurt 并观察 IsDead/实际事件。


## 2026-09-04 深度复审更正（SAFE / OPERATIONAL）

旧龙皇掉落顺序 guard 只考虑等待宝箱的标准分支，漏掉无间炼狱同步消费；当前按 CR-2026-09-04-031 改为 pending 生产者先注册。源码 CI 按用户本轮“全部修复”授权明确外部制品 PARTIAL，发布完整验收不降级。info.ini/捏脸制作本地资料仍 local-only，不强制纳管。

## 2026-09-07 近两周审核校正（SAFE）

- `docs/contracts.md` 仍写 Mode H 默认 false、读取 ModConfig 镜像；实际 `Config/Config.cs` 默认 true，
  `ConfigContentSystemSwitches.ForceContentSystemSwitchesOn` 按已有 owner 决策强制内容开启，并撤下旧开关 UI。
  本轮只修正第 2 / 6.1 节文字，不改变产品开关或配置数据。
- `CODE_REVIEW_FINDINGS.md` 的 2026-09-06“全量深度审查”007–016 已被后续提交修复，顶表仍写 Open。
  本轮按生产代码、执行夹具与 Wiki 导航检查回填 Fixed，保留原审查证据及当时验证数字。
  同日套装批次另有 007–010 重号；引用必须带批次名，不擅自改写历史 ID。
- repowiki 的 F3 文档曾写“报告状态四分”却列五项，且“p95 只警告”与 `SamplePerformance` 的阈值判红冲突。
  本轮按当前实现校正，并新增 9 波 / 6 场流程、会话清理及日志判定边界。2026-09-02 的 138 PASS 保留为旧 DLL 证据。


## 2026-09-08 天空岛制作方案引用口径（SAFE）

新增[天空岛大地图制作教程](design/天空岛大地图_场景设计与制作教程.md)时复核了已有地图和 NPC 资料。以下只记录旧文本与当前源码/守卫的口径差异，不修改运行时代码、数据表或既有守卫：

- [Hooks 分层约定](architecture/Hooks分层约定.md)末尾 FAQ 将模块 Hook 描述为独立 `partial class ModBehaviour`，与根 `AGENTS.md` 第 4.15 节的新子系统状态归属要求冲突。天空岛按独立 RuntimeModule/Session 设计，宿主仅保留必要分发；旧示例不作为新增状态型 partial 的依据。
- [捏脸 NPC 工具](guides/捏脸NPC工具.md)前部收益表仍列 `AICharacterController.MoveToPos()`；其后续章节及当前 [DuckNpcMovement](../Integration/NPCs/DuckNpc/DuckNpcMovement.cs)实际使用 `AI_PathControl + Seeker`，不引入战斗行为树。天空岛区分外观/交互实例与带官方 AI 的战斗实例，不把修改阵营当作敌人制作已经完成。
- [捏脸 NPC 使用手册](guides/捏脸NPC使用手册.md)通用字段表允许 `scenes` 留空，仅适用于相应显式召唤场景；当前 [DuckNpcInvariantGuard](../tests/DuckNpcInvariantGuard.py)对永久 NPC 要求非空且已认可的场景名。天空岛永久蓝图须等真实场景接入及守卫同步后登记；不通过虚构 SpawnPoints 文件或放宽守卫绕过可达性要求。

Unity 作者工程 manifest 的 URP `17.0.3` 与本机缓存 `14.0.12` 的差异在既有可行性评估中已有记录，本次仍可见。新教程将实际编辑器解析版本/游戏材质兼容核对列为制作前置项，未据此宣称项目故障或执行升级。天空岛本身是未实装设计，不更新玩家 Wiki 或把拟建模块写成 repowiki 的当前实现。

## 2026-09-08 新场景从零制作教程（SAFE）

用户要求把从 Blender 新建模型、Unity 新建 Scene/打包，到 Mod 代码和测试的流程完整写入 docs。新增 `制作教程/从零搭建自定义场景_Blender到Unity到Mod完整教程.md`，包含手工建模和已验证石堡重建两条路线、两个完整编辑器工具示例、运行时源码职责、地图/光照/A*、部署与验收。两张自有预览图保存在 `制作教程/images/`，明确区分作者模型、地图底图和实机画面。

统一 docs/README 和三份旧场景文档的入口；原评估中“尚未进入”的描述明确限定为历史调查，石堡试用按后续成功日志更新。用户对地图版本的正向反馈只记为反馈，不扩大成完整用例验收。两份 repowiki 同步教程入口，不改变运行代码或正式地图身份。

验证：五份文档 76 个本地链接/图片存在；教程 25 个围栏代码块配对，8 段 PowerShell 经原生 Parser 检查，Python 片段语法检查通过；两个完整 Unity Editor 示例以本机 Unity 2022.3.62f3 程序集独立编译通过（C# 7.3）。验证记录位于 `Build/scene-tutorial-validation/`。未重新执行会覆盖作者成果的 Blender 生成、Unity 场景重建、Mod 部署或游戏操作。docs 及图片仍遵守 local-only，不强制 git add。

## 2026-09-14 AI 协作文档体系整理（SAFE）

起因：owner 要求全面检查文档里「不新增内容、不加 TypeID、不改存档 schema、不重打包」这类约束是否属于模型能力较弱时期的过时限制，检查整套文档是否适配当前开发，并参考高星项目的 agent 规范全面更新。

盘点结论：

- 仓库里没有字面上的「不新增内容 / 不加 TypeID」长期禁令。这类说法来自三处：各轮交付记录（`FIX_TRACKER.md`、repowiki 天空岛文档的带日期小节、代码注释）对**那一轮**范围的描述，用 `rg` 单独搜到时像长期规则；`docs/prompts/天空岛全面优化提示词.md` 的「优先不新增 TypeID」；根 `AGENTS.md` §7 / §10 偏保守的通用条款（「不把产品 / 数值决策擅自定案」，以及与本项目无关的「计费 / 支付」「认证 / 权限模型」）。
- 根 `AGENTS.md` 796 行，其中约 470 行是 §14 的按日期变更记录；编译调用还写 `cmd /c`（沙箱下失败），验证步骤还写 `python3 tests/*.py` 循环（与 `tests/AGENTS.md` 矛盾）；Claude 会话里 `CLAUDE.md` 只是文字转发，规则并不会自动进上下文。
- `tests/README.md` 运行方式过时；`skills/` 下 8 个 bossrush 技能大多过时且没有工具加载，丧尸编排技能里有「每阶段停下来问」「未经批准不编译」这类闸门；`.cunzhi-memory/preferences.md` 的「不要生成测试脚本」与现行做法冲突；`docs/项目全景文档.md` 停在 08-27；`wiki-site/AGENTS.md` 有 5 处与代码不符。
- repowiki 319 个文件中 231 个自 08-13 导入后未动，§4.13「每次变更必须同步、过时即未完成」无法做到也无法校验。

处理：

- 根 `AGENTS.md` 重写：新增 §2 常用命令、§4.16 新增内容原则（新内容 / TypeID / `SCHEMA+` / 重打包是正常开发手段，要求接得上）、§7 决策权三档、§8 证据分级 L1–L3；§10 按本项目实际改写；§14 变更记录迁出（原文 `git show 00c8624:AGENTS.md`）。§4.1–§4.15、§5、§6、§10 编号不变——守卫与代码注释按编号引用，§4.1 / §4.3 的文本被 `OfficialCompileListFileExistenceGuard`、`TypeIdLedgerGuard`、`SkyIslandFieldcraftGuard`、`PetNestEggItemRegistryGuard` 解析。
- 经验按主题归位：天空岛 → 新建 `DebugAndTools/SkyIsland/AGENTS.md`；官方 API 静默失败类陷阱 → `docs/contracts.md` §7.1；守卫、反向验证与夹具纪律 → `tests/AGENTS.md`；物品接线与可达性 → `Integration/AGENTS.md`。
- 其余更新：各子系统 `AGENTS.md`、`CODE_REVIEW.md`、`CLAUDE.md`（改为 `@AGENTS.md` 导入）、`README.md` / `README_EN.md`、`tests/README.md`、`docs/README.md`、`docs/AGENTS.md`、两份长任务提示词、`.qoder/repowiki/README.md` 与 `_index.yaml`、遗种巢 repowiki 文档的自相矛盾处、`.github/workflows/guards.yml` 注释里写死的数字。
- 过时资料只加归档标注、不删除：`docs/项目全景文档.md`、`skills/`（新增 `skills/README.md`，8 个 bossrush 技能加标注）、`codex-skills` 示例补参数；`.cunzhi-memory` 两份按现状改写。
- repowiki：§4.13 改为「改到已有专题文档时更新，代码为准」，快照期旧文档按快照对待。

未做：没有编译（纯文档）；没有改代码注释里的「见 AGENTS §14」（原文仍可由上面的提交取到）；没有删除任何 local-only 文件；没有提交。

仍需 owner 决定：

1. `skills/`、`codex-skills/` 是删除、移出仓库目录，还是保留归档。
2. `docs/architecture/` 是否纳入 git（根规则引用了它，fresh clone 看不到）。
3. 根目录 2026-09-13 的五份 WSL 审查报告（未入库、内容不可靠）是否删除。

## 2026-09-14 全自动实机验收：F3 第三档（SAFE / OPERATIONAL）

- 根 `AGENTS.md` §4.17 新增「全自动实机回归是第三档」：入口只有「自动验收 + 完整待测清单」按钮；Dev 构建 + 专用测试档；可以写该槽的天空岛剧情与背包，但必须先快照、写入过 `AutotestWriteAllowed`、两道还原并复位环境；只读套件与演练不得引用；守卫 `F3AutotestOrchestratorGuard`、`SkyIslandAutotestTableGuard`，正式构建后 `tools/check_dll_identifiers.py --expect absent`。
- `DebugAndTools/SkyIsland/AGENTS.md` §5：两个 Dev 入口文件（`SkyIslandSessionAutotest.cs`、`SkyIslandStoryServiceAutotest.cs`）的纪律，以及「改标记、居民站位、采集点、面板与字幕文案时同步步骤表」。
- 天空岛人工清单（local-only）顶部改为「按按钮 + AI 审阅」，列出仍需人手的 6 行与两处照原步骤手测的范围；原步骤保留作判据出处。
- repowiki「调试工具」新增「全自动实机验收」一节。
- 冲突记录：旧口径「天空岛是独立出击，只能岛内按钮跑、不能挂在自动验收上」（F3 页面文案、Runner 注释）已按新实现改写——自动验收会自己出发、跑完回基地；两个岛内按钮保留为局部重跑。

## 2026-09-15 F3 截图由 owner 看，AI 不读（SAFE / OPERATIONAL）

- 起因：owner 指出读截图很耗 token，要求「非必要不看截图」；随后进一步明确：「每次如果要跑 F3 的话，就告诉我要我看截图的哪些地方，然后我看完后把结果给你就行了，不用你读截图除非我要求」。
- 根 `AGENTS.md` §4.17 在「全自动实机回归是第三档」后面新增一条「截图由 owner 看，AI 不读」，共三点：
  - AI 审阅只读文字：`review.md`、`review.json`、`summary.md`、`manifest.json` 里的断言与 metrics，以及 `Player.log` 里的 `[AUTOTEST]` 行。`shots/`、`thumbs/`、`sheets/` 里的图，owner 没有明确要求就不读。
  - 每次请 owner 跑 F3 时附一份看图清单，写明步骤 id、文件名、看画面哪里、什么算不合格。owner 看完回报，证据来源记「owner 目检」。
  - 同一类视觉项反复需要人看时，改成进程内像素探针。
- 冲突记录：上一节写的「按按钮 + AI 审阅」，在截图这一环改为 owner 目检；文字部分仍由 AI 审阅。`tools/autotest_review.py` 照常生成拼图，但拼图是给 owner 看的。
- 未做：没有改代码与工具。

## 2026-09-15 天空岛头目 / 岛主 R2–R4（SAFE；代码本体见 FIX_TRACKER）

- 根 `AGENTS.md` §4.3：「5000xx 区间」改成「500xxx 区间」（TypeID 已越过 500099），登记范围 `500001-500102`、下一可用 `500103`；`docs/contracts.md` §1 同步。`TypeIdLedgerGuard` 的扫描正则同步放宽，否则 500100 起的号整段漏扫。
- `DebugAndTools/SkyIsland/AGENTS.md` §3 头目组补两条（夜限定在遭遇层等夜、不在 Forge 跳过；换阵营写在 wolf 安全网之后），§4 补两条（招式控制器走 `SkyIslandBossProps` 共用件：换位顺序、倒影不克隆角色、面罩 / 耳机由控制器照头盔口径磨；主角穿戴只在 `SkyIslandFieldcraftBossGear` 读、其余读快照）。
- repowiki「天空岛剧情与持久化」新增 R2–R4 一节，「调试工具」补 `approach_boss` / `feed_shots` 两个动词。
- 冲突记录：计划稿里的 `WakeGroup`、镜池对称、悬根猎装「减速减半」、苔纱面罩「不累积瘙痒」与最终代码不一致，文档一律按代码写（`CallGroup`、以玩家为轴翻身、翻箱特产翻倍、云蚋不躲枪口）；官方 `Health.Hurt` 是暴击磨头盔、非暴击磨身甲，不是「只在暴击时磨头盔与身甲」。
- 天空岛人工清单：2.20 已被剧情面板一节占用，R2–R4 用 2.21–2.23；`SkyIslandAutotestTableGuard` 的清单区间暂不含 2.20（那一节还没进覆盖表）。

## 2026-09-16 Jeff 官方任务接入规则校正与教程（SAFE）

- 起因：owner 明确要求复用官方任务系统，把天空岛序章接到官方 NPC Jeff；生产代码已注册运行时 `Quest` / `Task`，官方任务保存快照会过滤本 Mod ID，进度权威仍是 Mod 分槽故事。
- 冲突：根 `AGENTS.md` §4.14 仍写「官方任务系统刻意不接」，§10 只登记了 `NoteIndex` 例外，已经与当前代码、`docs/contracts.md` 和 owner 的 2026-09-16 授权冲突。
- 处理：§4.14 改为“跨局、一次性持久剧情可在明确授权后接入，Jeff 序章为已授权实例；按出击刷新的岛内委托不接”；§10 登记 Jeff 例外的保存过滤边界，明确不自动授权其它新任务。
- 新增 `制作教程/官方任务系统接入教程.md`，记录官方调用链、运行时 prefab、Jeff 绑定、Mod 权威投影、四类保存快照过滤、ID 所有权保护、生命周期、性能与 L1–L3 验证方法；`docs/README.md` 增加入口。
- 本轮只改文档，没有启动游戏、部署或读写玩家存档。

## 2026-09-16 岛上主线接官方任务、昼夜对齐官方（COMPAT / SCHEMA+）

- 起因：owner 审核天空岛后拍板两件事：昼夜边界对齐官方 `TimeOfDayController`（19–5）；Jeff 只留序章，岛上主线三段挂到岛上自己的 NPC 名下走官方任务。
- 冲突：`DebugAndTools/SkyIsland/AGENTS.md` §4 仍写「官方任务系统刻意不接」（上一轮只改了根 AGENTS）、「夜里约 8 分钟」；repowiki「天空岛剧情与持久化」仍有「刻意不接」一节；教程示例标识符与实现对不上。
- 处理：根 §4.14 / §10 授权范围改为「天空岛跨局主线（590001 + 590011–590013，自定义给予者 5901–5903）」；子 AGENTS §4 两条改口径；contracts Quest 段改成任务表 + 副作用、§7.1 补判夜口径；教程补多任务注册表、自定义给予者一节并对齐标识符；repowiki 该节重写；Wiki 两语补岛上三条任务与 19–5。

## 2026-09-18 Mode H 按生产代码校正

`docs/contracts.md` §6.1 的“一次性完整实现/快照续战”超出了当前代码事实，改为已接线与同场看盘
重开，明确 L1/L2 不等于实机验收。补充 owner 本轮授权的擂台与伤势规则、实例事件生命周期和
公开赔率边界；同步 Mode H 专题、中英文 Wiki 与夹具边界。不改变存档 schema、key 或既有授权范围。


## 2026-09-19 实测要求同步

按本轮实测清单，第21项恢复鸭生无常默认开启、玩家可关闭，作为恒开策略例外；第23项后山跳过战役调试入口从设置移除，正式构建忽略旧值。已同步仓库/Integration规则、配置读写和守卫。

## 2026-09-19 实测补漏（第二轮）三条长期规则入库

- §4.14 新增「玩家可见文本只能用 GBK 收录的符号」。起因：雷戒的 ⚡ 在游戏里是空白豆腐块，
  复查发现征程 HUD 的 ✓✗、百科项目符号 •◦▪、诅咒词缀里的 U+2212 减号等同类越界字符还有二十多处。
  判据落在 `tests/PlayerFacingGlyphGuard.py`（GBK 可编码性，不靠人肉记字形），日志与只给人读的报告不受限。
- §4.16 新增「贴图导入设置属于交付内容」。起因：第一轮只改了出图脚本的输出上限，
  但真正决定玩家看到什么的是作者工程的 `TextureImporter`；口径落在 `tools/apply_unity_texture_policy.py`
  与 `tests/UnityTextureImportPolicyGuard.py`。
- §4.16 新增「作者工程与 Unity Editor 路径不要写死」。起因：仓库里六处写死 `D:/code/ykf/...`，
  工程搬家后这些「找不到就跳过」的引用让守卫静默变成永远 PASS——
  `SkyIslandMiniMapGuard` 的 Unity 构建器检查从来没真正执行过。统一走 `tools/unity_project_path.py`。


## 2026-09-22 资源守卫清单归位

`tests/AGENTS.md` 不再把依赖 local-only 制品的守卫写死成“三个”，改以 `tools/run_guards.py` 的 `EXTERNAL_ARTIFACT_GUARDS` 为事实源；新增日报实际 Sprite 检查亦在其中。源码 CI 的 PARTIAL 不等于发布资源验证通过。

## 2026-09-22 模块解耦计划补为完整迁移执行书（SAFE / OPERATIONAL）

owner 要求全面审查计划，并使新窗口可一次授权后完成全部迁移。原计划末尾仍仅推荐 0/1A/1B，目标目录是示意；本次将范围改为全仓，补入逐域目标、精确文件/成员台账、M00–M15 连续检查点、工作区快照/合并/续接、完整验收及可复制启动指令。见 [执行计划](design/2026-09-22_BossRushMod模块解耦与上下文治理计划.md) §7–12。

复审核实的重点包括：Host 多阶段 Tick 与 early-return、G 每局核心、Campaign 消费 F 死亡闩、OfficialQuest 初始化顺序、内容分阶段装配、公共 UI 租约、目录空扫假绿、编译清单解析差异、正式/Dev 环境变量和 CI 分级协议。它们是执行计划的约束，不宣称已修生产代码或验证实机。

本次精确放行计划与配套 GitHub 研究记录两份文件，便于后续提交后跨窗口/签出使用；不开放其他 local-only 提案。同步 docs 导航和研究记录的范围说明，保留原历史研究依据。已跑编译清单与 partial 预算两个守卫、文档结构/路径核验；未启动游戏、未访问玩家存档、未编译部署，未提交。新架构目录和工具仍待实施。

## 2026-09-23 AGENTS §4.14 增加「质感层」「按钮配色口径」「程序化特效材质」三条

- 来源：owner 要求 UI / 交互 / 特效不要塑料感，本轮在共享层落地（`Common/UI/BossRushUIFeel.cs`、`Common/Effects/BossRushFxMaterials.cs`、`BossRushUIColors.AccentFill`）。长期规则写进 §4.14，守卫 `tests/BossRushUIFeelGuard.py` 登记进 §4.14 守卫列表。
- 明细见 `FIX_TRACKER.md` 2026-09-23「全 Mod UI / 交互 / 特效」一节。

## 2026-09-24 AGENTS §4.14 增加「交互骨架（UI 制作共识）」，新增 `docs/architecture/UI制作共识.md`

- 来源：owner 指出 UI「一股脑把所有功能都做成按钮丢出来」，遗种巢面板按主流交互重排（记录见 `docs/design/遗种巢UI交互重排_2026-09-24.md`）；owner 点名鸭王杯入场选人页「干净」，要求沉淀成以后所有新 UI 都照做的共识。
- 共识全文在 `docs/architecture/UI制作共识.md`：页型选择、按钮归位、按钮层级、渐进披露、选择与状态、鸭王杯选人页的视觉拆解、反馈与空状态、交付前自检、待沉淀的共享件。§4.14 新增一条「交互骨架」写关键结论并指向全文。
- 纳管：`docs/architecture/` 默认 local-only，本文件在 `.gitignore` 单独放行（同 2026-09-22 两份设计提案的先例），其余架构说明仍 local-only。
- 首轮对照审查（其他界面是否符合共识）放 `docs/reports/reviews/2026-09-24-UI共识对照审查.md`。
- 同日追加：owner「全部修复」后确认弹窗抽成共享件 `Common/UI/BossRushConfirmDialog.cs`（第三个自绘确认框出现，按共识第 11 节抽取），§4.14「交互骨架」一句改为「确认一律走共享的 `BossRushConfirmDialog`，不再各写一份」；`UI制作共识.md` 第 11 节表格同步标「已共享」，并补 `ModeHUIPageRows`（正文选项行）一行。修复状态见审查报告第九节。

## 2026-09-24 全面修订《模块解耦与上下文治理计划》

- 来源：owner 要求审核 09-22 版计划是否可行、是否真省上下文、是否最好架构。审核结论：方向对，但全仓搬迁不减少读取字节且波及 468 个守卫文件、212 条夹具引用、1.16 万条 repowiki 链接；Frameworks/Contracts/Adapter 与 Roslyn/IL 分析器对单游戏单 DLL 的 Mod 是净负担；原 MIG-08 已由 `tools/compile_list.py`（29480ec0）落地；原 §9.2 的 `D:\sofrware` 是笔误。
- 处理：主计划原地重写（同路径，约 95 KB 压到约三分之一）。新范围：上下文治理（根 AGENTS 瘦身但章节号不动、台账按月归档到 `archive/`、`MODULES.md` + `architecture/modules.json` + `tools/task_context.py`）、宿主状态提取（按目录 partial 占比排簇）、1A/1B 复用试点、耦合点表、只搬 `DebugAndTools/SkyIsland/` 与删 `Injection/`。研究记录只改开头的过期引用段。
- 执行时会动到本文件：根 AGENTS §4.14 / §4.16 / §4.17 迁出后要在这里记「原 §x → 新位置」对照（主计划 §3.2）。

## 2026-09-24 `docs/` 整理为英文标准目录（SAFE / OPERATIONAL）

- 来源：owner 要求删掉无用 / 冗余 / 过期文档，留下的内容与代码一致、无矛盾，结构符合主流行业文档结构。owner 拍板：英文标准目录；删前整体打 zip 备份（仓库外 `D:\code\ykf\BossRushMod_docs_backup_2026-09-24.zip`，591 个文件）；历史过程记录「删过程件、留结论件」。
- 结构：`architecture/`（原 `架构说明/`）、`guides/`（原 `制作教程/`，天空岛在 `guides/sky-island/`）、`reference/`（物品 ID 表、官方本地化表、参考图）、`design/`（原 `设计文档/`、`设计提案/`、`实现方案/`，丧尸在 `design/zombie-mode/`，未实现拓展在 `design/roadmap/`）、`reports/{reviews,testing,sky-island}/`（原 `代码审查/`、`testing/`、`测试分析/` 与根目录各轮天空岛报告）、`changelog/`、`prompts/`。`contracts.md`、`ai-docs-migration.md`、两份密钥文件路径不动。
- 删除：591 → 147。`superpowers/`、`视频策划/`、三个转发页（`代码审查/CODE_REVIEW*.md`、`协作/FIX_TRACKER.md`）、`AI使用提示词.md`、`项目全景文档.md`，全量审计的批次件，审美审查分报告，逐轮人工实测与 F3 诊断的中间轮次，截图，已落地的实施计划书，重复教程与重复设计稿。有同专题结论件的，引用改指结论件；没有的（如 `项目全景文档.md`）在 `FIX_TRACKER.md` 等历史台账里保留原文，不改写历史。
- 内容：留下的教程、架构说明与设计稿逐篇对照代码改正（例：Mode F 回血数值、护士折扣档位、丧尸准备期与刷怪模型、日报签到奖励、物品 ID 表末尾与明细、Config 黑名单已 JSON 化、Hooks 约定与 §4.15 冲突处）；设计稿文首加状态行；报告加历史快照行；长期文档里的 `文件:行号` 改为「文件 + 符号名」。
- 同步：全仓库引用改写（`AGENTS.md`、子系统 `AGENTS.md`、`CODE_REVIEW*.md`、`FIX_TRACKER.md`、`.qoder/repowiki/`、守卫与工具路径、26 个 `.cs` 的注释），`.gitignore` 放行行改为新路径（嵌套目录先放行父目录），`docs/AGENTS.md` 的「放哪里」表与 `docs/README.md` 重写。全量守卫 665/665 PASS。
## 2026-09-24 模块解耦 P1：根规则迁出对照（SAFE / OPERATIONAL）

- 原根 §3 子系统地图 → `MODULES.md` 生成表与保留的旧地图、`architecture/modules.json` 归属表；子目录规则清单仍在根 §3。
- 原根 §4.14 UI 全文 → `Common/UI/AGENTS.md`，根 §4.14 留入口和四项总则。
- 原根 §4.16 新增内容全文 → `Integration/AGENTS.md`「原根规则 §4.16」，根 §4.16 留四项要点。
- 原根 §4.17 F3 与常驻 HUD 全文 → `DebugAndTools/AGENTS.md`，根 §4.17 留三项要点。
- 根 §5、§7、§9、§11、§14 压缩为指针与要点；长期细则以原专项规则、`docs/contracts.md` 及相应守卫为准。§4.1 与 §4.3 标题、正文原样保留。前后数字见 `architecture/CONTEXT_BASELINE.md`。

## 2026-09-25 Integration 初始化归属修正（COMPAT）

- `Integration/AGENTS.md` 原将自定义武器参数登记定位在宿主 `BossRushIntegration.cs`；P3 将实现迁到 `BossRushIntegrationRuntimeModule_Initialization.cs` 后，宿主同名方法只保留兼容转发，已同步修正规则中的生产入口。

## 2026-09-26 模块解耦 P5：天空岛正式目录归位（SAFE / OPERATIONAL）

- `DebugAndTools/SkyIsland/` 的 99 个 C# 与专项 `AGENTS.md` 迁到顶级 `SkyIsland/`；97 个源码字节不变，另外两个只更新规则路径注释。命名空间、资源名、存档键与正式/Dev 条件保持。
- 编译清单、模块索引和生成导航、当前规则、守卫、夹具、工具及 repowiki 定位引用同步。历史台账、归档和前测中的旧路径保留其历史含义。
- 复核发现原计划 §7 所称 `tools/gameplay_coverage.py` 的天空岛特殊分域深度逻辑已经不存在；现工具直接按顶级目录分域，因此仅改覆盖表的源目录与受影响消费者，不增加分域特例。
- `F3AutotestOrchestratorGuard` 的递归扫描显式纳入新目录；守卫路径修改均以独立副本的真实生产结构变异证明仍命中原断言。验证与交付记录见 `architecture/MIGRATION_STATUS.md`。

## 2026-09-26 模块解耦 P6：终态与验收口径（SAFE / COMPAT / OPERATIONAL）

- 模块索引修正 Integration 实际 owner/入口与 Config 参数归属，补 22 组现有专题导航；生成 MODULES.md。宿主终态、生命周期和 hook 专题同步，四篇 local-only 架构文档按当前 owner/路径更新。
- architecture/CONTEXT_BASELINE.md 保留原样本并追踪真实 owner：自动导入链下降，四类完整文件源码阅读量上升。未把字节换算为 token，也未用薄桥文件冒充迁出实现。
- architecture/MIGRATION_ACCEPTANCE.md 使用现有人工与 F3 ID，明确报告路径、截图文件主名、观察位置和不合格条件。覆盖表的两条内容建筑步骤按退役事实修正：旧公告板/展示柜恢复并指引，现行报箱/遗种巢走建造功能。
- 交付审查发现宿主字段迁属性后地图费用仍用 GetField 取票 ID，已通过生产注册/费用回归复现并修复；记录为 CR-2026-09-26-001。最终构建、部署、离线证据与 L3 待测边界汇总在 architecture/MIGRATION_STATUS.md。


- 2026-09-25：依 owner 本轮明确请求，根 AGENTS §4.14 / §10 登记 Jeff 新内容引导授权 590201–590214，并明确引导与六章共用征程客户端；contracts 同步三态可选存档字段和任务范围，避免旧“只限天空岛/六章”规则与现代码冲突。

- 2026-09-25：按 `compile_official.bat` 的 `if defined BOSSRUSH_DEV_BUILD` 补充正式构建命令口径：必须移除变量，设成 0 仍是 Dev；交付需再核 DLL 标识与部署哈希。

- 2026-09-26：根 AGENTS §4.14「复用官方 prefab」一条补上官方 `UIPrefabs.ScrollRect` 的 content 自带竖排布局与自适应高度、手动摆位前必须 `DestroyImmediate` 摘掉（鸭王杯看盘 / 押物品 / 结算三页布局全乱的根因；图鉴 `CodexView.EnsureGridLayout` 早已这样做）。

- 2026-09-26：在线 Wiki 正式地址定为 https://bossrushmod.pages.dev/（owner 原话「我们的网址是 https://bossrushmod.pages.dev/」）。`wiki-site/AGENTS.md` §4.9 随 `seo.mts` 的 `siteUrl()` 改写：默认返回正式站、与 base 无关，Cloudflare 构建不再省略 sitemap / canonical / RSS，GitHub Pages 副本的 canonical 指回正式站；README 链接同步。模组显示名改为「BossRush · 晴岚群岛」（英文 BossRush · Qinglan Archipelago），Mod 标识 `name = BossRush`、命名空间与各类 key 不变。

- 2026-09-29：`ZombieMode/AGENTS.md` 刷怪可达性一条按代码修正。官方 AI 走 A* Pathfinding，官方关卡不烘焙 Unity NavMesh，旧规则写的「NavMesh 采样与完整路径」在官方地图上恒不成立（丧尸模式 Demo 图收集刷怪点为 0 的根因）；现改为经共享 `SpawnPositionHelper.TryResolveReachableFrom`（A* 连通区优先，无 A* 退 NavMesh），并补上「收集与失败回基地都要等 `LevelManager.AfterInit`」。

- 2026-09-29：`Common/UI/AGENTS.md` 交互骨架一条与 `docs/architecture/UI制作共识.md` §5 / §7 / §10 按 owner 要求改口径：鸭王杯赛前各页「警告 / 提示文字全部删掉，不要再自己往 UI 上加说明文字」——页头只留横幅 / 标题（去掉引导句），流程页不挂风险横幅或页脚免责小字，危险操作的后果写进确认框；代码侧由 `tests/ModeHPrematchDeclutterGuard.py` 钉住。

- 2026-09-29：根 `AGENTS.md` §4.17 与 `SkyIsland/AGENTS.md` §5 的「F3 只在 Dev 构建存在」按代码改正为「只在 Dev 构建可用」：演练 / 全自动入口整份 `#if BOSSRUSH_DEV`，只读用例代码编入正式构建、由 `DevModeEnabled` 常量门控不可达（CR-2026-09-29-114）。

## 2026-09-29 天空岛碰撞发布合同

修正 NAVIGATION.md 将设计导航同时视为全部实体地面与发布导航的旧描述；记录完整岛面、硬质实体碰撞、软植被分组、碰撞导航 sidecar、指纹拒绝过期和新的预备/生成/PhysX 验证顺序。SkyIsland/AGENTS.md 只保留入口规则，不固定本轮资源统计。

2026-09-30：补齐天空岛碰撞导航的来源合同。按生产问题 CR-2026-09-30-001 明确签名含桥梁且重枚举当前硬物名称集合，分开岛区高度切片与全硬物失效检测；同步 SkyIsland/AGENTS.md、NAVIGATION.md 和生产复核专题。源码 CI 保留几何判据，作者策略指纹部分缺制品时明确 PARTIAL，完整验证失败封闭。

2026-10-12：`Integration/AGENTS.md`「后续新增商品不放进叮当商店」补记唯一例外 500108 回火液（owner 当轮点名放进叮当商店与好感奖励，与冷淬液成对）；根 `AGENTS.md` §4.3 TypeID 登记到 500108、下一可用 500109，`docs/reference/Bossrush使用物品ID表.md` 同时补登此前漏记的 500106 / 500107。`tests/modbehaviour_partial_budget.json` 的总行数按退票实现迁出 `ModeH/ModeHEntry.cs` 后的实测值下调到 19948。

## 2026-10-13：甩锅许可证 TypeID 与内容接线

合并远端已发布的 500108 回火液后，本任务尚未提交的甩锅许可证顺延为 500109；根规则、contracts、参考表、商店、黑名单、验收登记及双语 Wiki 同步，下一可用号为 500110。此前 2026-10-11 本地实现使用 500108 的记录仅为开发快照，不作为发布编号。补齐参考表中的回火液并保留已有编号与存档字段；兼容性为 COMPAT。

## 2026-11-06：潮闸镇 Dev 演练接进 F3 规则

`DebugAndTools/AGENTS.md` 只读套件那一条补一句：潮闸镇演练（`F3GameplayValidationTidegateDrill*.cs`，钩子 `Tidegate/TidegateDrillHooks.cs`）沿用天空岛演练的纪律，由 `TidegateDrillGuard` 守，纯判据回归 `tests/fixtures/TidegateDrillJudges`。规则本身未改；`tests/SkyIslandValidationSuiteGuard.py` 的运行标记与收尾清理两条断言同步认 `_tidegateDrill`（更严，不是放宽），兼容性 SAFE（Dev 专用）。

## 2026-11-11：新地图流程补「3D 场景边缘渐变」

`guides/new-map/02_three.js原型与精修.md` §4.1 规则加一条：玩法区外的地形用同一套公式、同一套地表贴图继续延伸，边界 8 m 内平滑过渡；外圈只放稀疏散布；雾跟镜头距离走，全景与巡览镜头距离设上限并随窗口尺寸重算（依据潮闸镇 `terrain.js` / `world.js` / `build.js`）。§5 第 4 项改为「俯视图与边缘」，自查加上拉到全图、手机竖屏各看一次。起因：末班编组站独立审核发现场景是切出来的台面、竖屏默认视角整屏雾色，而原文只写了 M 图羽化。
同日把 `guides/new-map/` 复制进 `BossRushMod-raid-scene` 工作树并修好其 `docs/README.md` 的断链（仍指向已不存在的 `guides/新地图与新内容制作流程.md`）。`docs/` 不进公开仓库，新开工作树不会自动带上这些流程文档。

## 2026-11-11：新地图流程 03 补四条 Blender 组装坑

末班编组站阶段 4 组装时查出：glTF 导入器丢实例颜色、FBX 导出器对共享网格只给第一个对象连材质、JSON 串材质名 FBX 往返被截断、`onBeforeCompile` 改动不进 glTF。`guides/new-map/03_Blender组装.md` §9 各加一条（主工作树与 raid-scene 工作树副本同步）。潮闸镇 containers 组有 40 个共享网格、street / setpieces / props 有实例，可能踩了第二条，未核实，未改潮闸镇。

## 2026-11-12：自研出击地图读图通则（三图共用）

玩家反馈「地图边界不明；分不清哪些能挡子弹、哪些是贴图；天空岛太空旷、Boss 扎堆、没掩体；潮闸镇莫名其妙卡脚」。`SkyIsland/AGENTS.md` 新增 §6.1「自研出击地图读图通则」（看得见 = 摸得着、0.12–0.6 m 实体禁区与 0.8–1.4 m 半掩体、碰撞贴模型、边界是实物、战斗区要有掩体与减杂件、离线审计），潮闸镇与末班编组站模块规则已经引用该文件。`guides/new-map/` README 加读图通则总表，02 §4.1 推翻 11-11 那条「边缘无缝渐变、靠空气墙」改为「边界必须有符合环境的实物，铁轨 / 公路 / 撤离点按常理留口」，03 §5.1、04 §5.1、06 §2 / §4.1 各补对应做法（逐件碰撞、栏杆跟坡、架空层、按地块选边界实物、读图审计、Dev 卡脚探针）。

## 2026-11-12：读图通则第二轮（末班编组站 owner 实机八条）

owner 实机反馈「很多地方一直在闪；进屋 / 头顶有屋顶没隐藏；屋里不亮；连接处卡脚翻滚才能过；悬空司机室一进去就掉；交互点不在物体中心、NPC 对话在头顶」。`SkyIsland/AGENTS.md` §6.1 追加第 7–10 条（不许共面重叠，靠层号 + 着色器深度偏移而不是挪几何；地面碰撞落差竖直、单面楼面逐三角形朝上；构建后离线走格；顶棚也切屋顶组、可进的屋子要有室内光、交互提示放在物体本身）。`guides/new-map/README.md` 读图表加两行，`03_Blender组装.md` 加 §5.2、`04_Unity作者工程与打包.md` 加 §5.2。

## 2026-11-13：读图通则第三轮（末班编组站「还是闪」「人身上没亮」）

`SkyIsland/AGENTS.md` §6.1 第 7 条补两句：共面分层的单位是对象里的连通块（同一张网格里互相压着的块也要分层）；原型里 `transparent` + `depthWrite:false` 的顶点 alpha 贴花不进分层、Unity 侧按透明不写深度画。第 10 条补「室内光要另放真点光，灯数组照不到官方材质的角色」。依据：本次在 .blend 里查出四张磨损地皮网格内部约 4950 m² 互相压着、另有约 1461 m² 同网格内部的不透明重叠，第二轮按对象分层都没查到。

- 2026-11-13：末班编组站复核发现共面检测面积门槛漏检；SkyIsland/AGENTS.md §6.1 第 7 条补数值容差规则，LastShiftCoplanarPropertyTest 覆盖小面、窄交集与分桶边界。

- 2026-11-13 后续实机：更正 SkyIsland/AGENTS.md §6.1 第 10 条“普通真点光即可照官方角色”的过强结论，补官方 SodaPointLight 渲染路径与卸图前持有资源；末班编组站专题及人工项同步。

2026-11-13 补充：新增物品指南 §0.1 接入官方复用前置清单，并纠正 §2 获取途径仍建议向叮当/售货机加新品的旧描述，与根规则 §4.16 一致；补充回调断言被 catch 吞掉的夹具教训、材质对不等于实例数的几何检查、潮闸镇重建后处理命令与包读回守卫。

- 2026-11-17：复核 11-05～11-13 提交的教训落地情况，补四处缺口：SkyIsland/AGENTS.md §6.1 第 9 条补站位避开楼梯 / 坡道占地；DebugAndTools/AGENTS.md 登记末班编组站演练与「推后末班、班号不回拨」；new-map 05 补站位楼梯判据、引导任务可接条件不用历史门槛（590216 初版接不到）、演练快进不回拨计数；new-map 07 补 owner 两次否片的口径（字幕不讲规则、叙事优先不闪、配乐换写法、出片前查穿模）与实录素材处理，并更新路线 B 状态。

- 2026-11-17：SkyIsland/AGENTS.md §6.1 新增第 15 条「门要从游戏镜头看得见」（官方机位下北墙、西墙背对镜头；背向门登记门前区，不恢复全图视线裁切）。按 owner「以上所有的都要写进 docs 下新地图制作流程里」，new-map README 加 11-11～11-17 教训索引，02 §4.1 / §5 加门朝向与逐栋找门，05 §3 / §15、06 §2 加门前区与验收；repowiki 潮闸镇专题与 ArtSource/Tidegate/README 同步。

- 2026-11-19：wiki-site/AGENTS.md §4.5 改写实体链接规则（四个名字来源、三种落点、列表项补 id、登记表 `scripts/wiki-entities.json` 与 WikiEntityRegistryGuard），新增 §4.12 敌人抗性（`tools/build_wiki_enemy_stats.py` 生成 enemy-stats.json，抗性表 / Boss 速查框 / Boss 页「基础数据」只读它，WikiEnemyStatsGuard），§5 补物品图标组与 `build_wiki_images.py --only`，§7 登记两个新守卫。依据：玩家反馈敌怪抗性没标；核对时发现蚀日花冠速查框血量手抄成 5000（代码 7500）、龙系 Boss「受火反而回血」与代码不符（实为下一帧原数补回，净零）。

- 2026-11-19：物品图标统一入口。`Integration/AGENTS.md` 新增物品清单加第 10 项「图标」：图标名只声明一次（模块定义表或 `Integration/ModItemIcons.cs` 的 `LegacyIconName`），prefab 一律经 `BossRushDynamicItemRegistry.Publish` 注册并在 `AddDynamicEntry` 前套图标，配置器与界面不写 `Item.Icon`、不按路径读物品图标（新守卫 `ModItemIconGuard`）。repowiki 新增《物品图标统一入口》，工厂架构、空仓地雷盒、点名册、残日盾片、星阙专题里指向已删除的 `EquipmentHelperIcon` 与五个物品专属图标组件的链接与说明同步改写；`docs/contracts.md` 遗种蛋图标一行改口径。依据：owner 要求重画的旧图标按最佳设计接线、并统一旧代码里不一致的写法；盘点发现同一件物品有五六种设图标方式、先注册后配图标会被官方元数据缓存住旧图、Mod 重新启用时借用的图标随生产包一起失效。

- 2026-11-19：更正「官方陈列柜 `Showcase01` 是废弃建筑、建不了」（2026-09-22 结论，owner 当时实机看不到）。按字节读 `resources.assets` 的 `BuildingDataCollection` 并对照官方 `BuildingSelectionPanel.GetBuildingsToDisplay` / `BuildingInfo.RequirementsSatisfied` / `Showcase.RefreshSlot`：陈列柜在官方建造清单里，前置是比特币矿机 + 任务 940「玩具收藏家-2」，没满足前置就被建造菜单隐藏；12 个展示位全要 `ShowCase`，没有 ItemGraphic 的物品不摆。改了后山 `ShowcaseTrophyCatalog` / `ShowcaseService` / `ShowcaseDisplayJudges` / `BackMountainRuntimeModule` 注释、`BackMountainPlayabilityGuard` 注释与报错文案（断言不变）、`BackMountainLifecycle` 夹具注释、repowiki《竞技场后山修复约定》（新增 11-19 节，09-22 节划掉旧句）与后山知识库条目；`CODE_REVIEW_FINDINGS.md` 的 CR-2026-09-22-001 / 006 只追加更正。行为不变（SAFE）。owner 同日拍板维持现状：不给后山战利品补展示标签；5 档以上收集品摆进陈列柜照常计后山加成与征程第三章目标。中英 Wiki 后山页原写「陈列柜是废弃建筑，不用找」，与收藏册页矛盾，同步改为「只收展示品、要矿机 + 任务 940 才出现、收集品可计入」。

- 2026-11-24：`docs/architecture/UI制作共识.md` 新增第 12 节「水墨主题」，`Common/UI/AGENTS.md` 加一条指向它。新增内容：配色 token、构件入口（`Common/UI/BossRushInkSkin.cs`）、动效和音效口径，以及禁止清单。依据：owner 在玩家愿望批次里要求「高级高端大气史诗感，无塑料感」，美术方向选定水墨东方。

- 2026-11-25：水墨主题改为全项目统一。`Common/UI/AGENTS.md` 的「水墨主题」一条改写为「`BossRushInkTheme` 接管共享库入口，调用方不用改」，补接管点清单、`AddTitleStroke` 用法与新守卫 `BossRushInkThemeGuard`；「质感层」一条注明水墨主题下投影与顶边高光换成按角色的墨笔边。`docs/architecture/UI制作共识.md` 第 12 节加「全局接管」表与遗种巢、确认框的旗舰改法。依据：owner 看过出征令后要求「项目已有的 UI……都改成出征令这种 UI……统一一下我们项目的风格……极简化，但是已有的功能都要有」。

- 2026-11-25：`Common/UI/AGENTS.md`「复用官方 prefab」一条补滚动列表例外。依据：水墨主题改动把成就、Boss 池、图鉴、鸭王杯的滚动容器从官方 `UIPrefabs.ScrollRect` 换成共享库自建 `ScrollRect` + `ConfigureScrollRect`（代码为准），旧条文与代码冲突（UI 审查 CR-2026-11-25 顺带项）。

## 2026-11-29 Utilities/AGENTS.md：百兽志保留官方距离休眠

`Utilities/AGENTS.md` 的「解除官方距离休眠」一条后补一句：百兽志只换官方刷怪根的 preset 表、角色仍由官方刷怪器创建，算原版 spawner 角色，保留官方 100 m 距离休眠，只保留敌对性安全网；由 `BestiarySpawnBudgetGuard` 守。改动在分支 `bestiary`（工作树 `D:\code\ykf\BossRushMod-bestiary`），未合并。


## 2026-11-29 wiki-site/AGENTS.md：去掉版式参照声明

`wiki-site/AGENTS.md` §8 删去「版式参照某站 / 净室重写 / 不含某方素材」那段要求，改为：样式、Logo、纹理、徽标全部自制，站点、代码注释和文档都不写这类声明（owner 2026-11-29 原话「凡是有这种话的都删掉」）。`WikiThemeSwitchGuard` 同步去掉对署名文案的检查。

## 2026-12-01 DebugAndTools/AGENTS.md：百兽志区加测试工具

owner：「F3 里的测试的地方要记得一键给我这些装备 / 一键刷这些敌怪啥的方便测试」。百兽志例外那条原写「总共两个按钮」，现在两个验收按钮不变，下面加一组测试工具（给装备、给物资、刷下一种、各刷一只），写明不算验收、发的东西进存档只用测试档、刷怪照挡上限；并加一句别的系统加测试内容时也配上一键工具。`BestiaryTestGuideGuard` 第 6 节加挂点检查、新增 6b。

## 2026-12-01 百兽志装备模型包的教训写进规则

owner：「把得到的教训都记录到文档里」。`Integration/AGENTS.md`「新增物品 / 装备要接的地方」第 8 条补物品包清单与纯模型包、在工作树里只补一条；「自定义头盔与装备尺寸」补 Unity 导入 FBX 的 X 取反、头盔源盒取减面后的网格、克隆官方枪换模型要 `forceReplace`。根 `AGENTS.md` §2 补 Git Bash heredoc 折半反斜杠。`tests/fixtures/DynamicItemInitialization/README.md` 补同一条清单做法。local-only 指南：`docs/guides/头盔佩戴与装备尺寸校准.md` 加官方尺寸实测、坐标换算、枪与近战的摆法；`docs/guides/Tripo网页版批量建模流程.md` 加图生模型（立绘输入、去道具、只留上身、朝向修正、价格变化）；`docs/guides/私有仓库同步.md` 加工作树里被忽略的资源合并时要手动拷。

## 2026-12-01 DebugAndTools/AGENTS.md：百兽志全自动验收的按钮例外

§4.17「全自动实机回归是第三档：入口只有……这一个按钮（不另加按钮）」与 owner 2026-11-30 的拍板冲突（「加在百兽志里，不要加在全流程验收里，那个太久了；百兽志一个全自动验收、一个需要人工的，总共两个按钮」）。在该条下补「百兽志例外」：两个按钮、同一个执行器换 `F3AutotestProfile` 口径、表与守卫的位置，并写明别的系统要全自动时照例问 owner、不默认加按钮。改动在分支 `bestiary`（工作树 `D:\code\ykf\BossRushMod-bestiary`），未合并。

## 2026-12-01 DebugAndTools/AGENTS.md：百兽志测试台

owner：「左边专门弄个不挡视野的半透明控制 UI……按照生态分类，点进去就专门是这个怪的一些测试按钮……能自动化判别的就自动化除非需要人眼看的就由人工判定」。百兽志例外那条在测试工具后补一句：第五个按钮开左侧测试台 `BestiaryTestBench`，只走现成 Dev 入口、自动 / 人工判、不暂停只在鼠标在面板上时挡输入、开关可还原、日志目录与三份文件、跨群系不刷；并加一句别的系统要逐个机制测时照它做。`BestiaryTestGuideGuard` 6b 改成五个按钮、新增 6c。

## 2026-12-01 DebugAndTools/AGENTS.md：百兽志测试台去别的图与包抄

owner：「只在特定的群系里的你也可以再加一个按钮就是去特定地图的特定位置，这样我就不用跑图了。包抄你也可以模拟一下呀，可以刷多几个同伴」。百兽志例外那条把「不在本图的家族只列信息（跨群系刷怪要改出击的家族表，不做）」改成：跨群系仍不刷，改给「去这张图」（官方图、潮闸镇 Dev 入口、天空岛、末班编组站各走哪条现成入口，会离开当前这趟、只用测试档），并补巢穴传送与包抄凑队。`BestiaryTestGuideGuard` 6c 同步。

## 2026-12-01 DebugAndTools/AGENTS.md：百兽志测试台成套测与全部连测

owner：「有需要人工的地方你就自动跳转场景并自动弄出效果，我只需看和打完成/不完成就行了是吗？然后也有全部可以提供我单独测试的按钮对吧？」——「两样都加」。百兽志例外那条在测试台后补一句：首页「成套测」按组列按钮、经 `TryStartBestiaryBench` 借百兽志全自动只跑选中的步骤，截图停下在「等你看」提示里等 owner 判（等的时间不算预算），日报头条与 NPC 见闻只改内存当场看；「全部连测」逐张图逐家测、最后全部成套项。`BestiaryTestGuideGuard` 新增 6d，`BestiaryAutotestTableGuard` 钉新入口只许成套项调。

## 2026-12-03 Common/UI/AGENTS.md：天空岛纸底与两套配色

owner：「是不是都加上了一层金边，我怎么感觉有点土」「天空岛的呗」「没有叫你改 UI 布局」「把所有 UI 都做成这样」。§4.14 的「水墨主题」一条改成「天空岛纸底」，颜色一条补 `BossRushUIColors`（面板）与 `BossRushHudColors`（战斗画面与深底）各用在哪；加一句换观感只动共享层，要动布局先给前后对比图。`docs/architecture/UI制作共识.md` 第 12 节同步。

## 2026-12-04 AGENTS.md §4.17、§8：隔离副本统一入口

owner：「最终是帮助agent更好工作以及省token同时又不降低任务质量的。人工尽可能减少」。§8 加一行，指向 `docs/guides/isolated-sampling/live/live.py`，能在隔离副本里验的由 AI 自己验；授权沿用 2026-12-03 owner 同意的无窗口隔离副本，正式安装与玩家存档仍按 §10。§4.17「截图由 owner 看」限定为 F3 报告的截图。

## 2026-12-04 AGENTS.md §10：考古学家百兽志任务

owner 同意新增 5 条官方任务，§10 已授权例外追加 590219–590223；`docs/contracts.md` 补存档键与任务行，`Common/UI/AGENTS.md` 的授权范围同步。

## 2026-12-21 AGENTS.md §4.8 / §4.16：创意工坊拆分包

拆分版（核心 + 17 个内容包，方案在 `docs/design/workshop-split/README.md`）阶段 2 落地后补两句：§4.8 第 1 条末尾「内容取舍只经资源包，不另加总开关」；§4.16 第 1 条末尾「新物品、任务、居民、委托链、百科页、成就与 ModConfig 键在 `architecture/packs.json` 归属表里选包，新入口按包门控（`PackManifestGuard`、`PackEntryGateGuard`）」。根 AGENTS.md 仍是 180 行预算内，所以并进已有条目、不新开一条。知识库 `.qoder/repowiki/zh/content/配置与部署/创意工坊拆分包.md` 写做法。

## 2026-12-24 Integration/AGENTS.md「新增物品 / 装备要接的地方」第 10 条：取图缓存切图时放手

owner：「由于现在机器内存不够，请你看看我们项目代码有什么需要优化的地方」。`ModSprites` 与 `ProductionIconCache` 改为官方切图开始时放下借出的图，第 10 条补一句：要跨图用的图由调用方自己拿住引用。守卫 `UiArtSceneReleaseGuard`，台账 CR-2026-12-24-MEM01。

## 2026-12-24 SkyIsland/AGENTS.md：观感层、天气与影子、路灯、官方地图

owner：「全面查看天空岛，专注于3d模型以及玩家游玩地图过程中的任何视觉表现以及UI……最重要的就是地图模型是否足够优秀有沉浸感而不是塑料感」。§6 新增「观感层 `skyisland_surface`」一组规则（重出顺序、看得见的和撞得到的要对齐、旧件整批重做、过场小景、亭室屋顶）与「天气与影子」「贴地圈是笔触」两条；「光色四处同步」「路灯夜里亮」「搜刮箱按档次换外观」「运行时特效小包」「小地图」按新做法改写，旧的「着色器自己算光、灯数组 `_SkyIslandLamp*`」作废。§1 目录表加一行。守卫 `SkyIslandSurfaceGuard`。12-25 续：旧可见件由“停画”改为进岛拆掉并放内存，新增「重出网格先写暂存」「旧模型逐件点名」两条，重出顺序去掉 `mend`、`props`，加上 `bodies`、`dome`、`chimes`。

## 2026-12-25 wiki-site/AGENTS.md：右栏目录、分组、更新日志时间线、渲染期排版

owner：「全面优化一下我们的wiki页面以及其内容展示之类的。」§3 写明类目分组与实机截图两个字段，更新日志的日期和要点改从日志正文取；§4、§4.7、§4.8.1、§8、§9 按现在的版式改写；新增 §4.13（配图、表格、编号列表的渲染期处理，以及 `illustrations.json` 的 `section`）；§7 守卫表加 `WikiChangelogTimelineGuard`。台账见 `FIX_TRACKER.md` 同日「在线 Wiki 版式与内容展示整体优化」。

## 2026-12-25 SkyIsland/AGENTS.md、知识库《天空岛观感层》：抬脚规矩、脚本顺序、M 图上色

owner 在总控问答里选了「写，由总控代写」。两份各补同样三件事：人抬脚 25 厘米、矮盒子不能凑成台阶（`steps.py` 写盒子、`climb.py` 查）；`sink.py fit` 之后接着跑 `steps.py`、`climb.py`；M 地图的红瓦和池水在 `chart.py` 单独上色。只加不删。同日 `docs/guides/创意工坊上传流程.md` §4 末尾加一句「核心和百兽志内容包同一批传」。

## 2026-12-26 质量基准 `docs/guides/quality-bar/` 与两日优化总记录（SAFE）

owner（12-25 夜）：「请你把我们这两天所有会话做的优化和修改，包括任何细节如创意的确定，地图材质的优化，特效的制作，一个大型boss岚君是怎么做的都整合成文档，除此之外还要更新旧文档，并在此基础上写各个方向的通用文档，确保以后都达到我们这几天优化的水准。」

- 新增 `docs/reports/reviews/2026-12-25_两日优化总记录/`：`00_总览与索引.md` 加 01–12 各章（创意与拍板、望月川、末班编组站、潮闸镇、天空岛、百兽厅、岚君、地图敌人与特效、内存与操作手感、鸭王杯筹码与百科与发版前审查、发版收口与投稿、多会话协作）。历史快照，数字都是当时的。
- 新增 `docs/guides/quality-bar/`：首页（索引加总则十二条）和十份规范（创意确定与拍板流程、地图美术、地图可玩性、特效、敌人设计与外观、大型 Boss、声音、性能与内存的量法和底线、宣传片与投稿、多会话协作与发版收口）。规范里不写会过期的数字，经过和数字留在总记录。
- 入口：根 `AGENTS.md` §7 加一句「质量基准：`docs/guides/quality-bar/`」（过了 `RootAgentsBudgetGuard`，根文件只剩几十字节预算，以后别再往里加）；`docs/AGENTS.md`「放哪里」表、`docs/README.md`、`.qoder/repowiki/README.md` 各加一处；`architecture/modules.json` 给四张地图、`storm-story`、`boss-signature`、`bestiary`、`audio` 的专题文档挂上对应规范，`tools/task_context.py --module <id>` 会打印出来。
- 改正一条过时的规则：`SkyIsland/AGENTS.md` §6.1「光色与天色硬编码在四处……改一处同步四处」改成「只认 `SkyIslandLighting.Presets` 一处」，并写明还留着旧硬编码的三处（作者工程构建器的预览光、仍在画的旧件所用旧着色器里的 haze 与兜底天光、观感包样张模式自带的四档），它们只影响作者预览、旧件和离线样张。依据是现在的 `SkyIsland/SkyIslandLighting.cs`（2026-12-24 换观感层时收的口）。同一行后半句（线性与 sRGB、画风基准）没动。
- 更新的旧文档（只加不删，换行照原样）：`docs/architecture/BOSS模板约定.md`（指向大型 Boss 规范；顺手改正两处早已失效的路径：天空岛头目在 `SkyIsland/`，专属武器的动态注册在 `Integration/BossRushDynamicItemRegistry.cs`）、`docs/architecture/自研着色器与官方渲染管线约定.md`（新增 §8，几张图重做画面时补记的坑）、`docs/guides/new-map/README.md`、`10_场景自审清单.md`（补七条）、`07_宣传片制作.md`、`docs/guides/Boss宣传片制作与B站投稿流程.md`、`docs/guides/创意工坊上传流程.md`（主 Mod 简介单独写的步骤）、`docs/guides/Windows隔离游戏进程与无窗口采样.md`、`docs/guides/duckov-audio-kit/README.md`。
- 没动：其余各子系统 `AGENTS.md`、台账、守卫、代码。规范和规则冲突时以规则和代码为准。
- 注意：质量基准和总记录都在 `docs/` 下，是本地文档，靠私有仓库同步才到别的机器；公开仓库里 `AGENTS.md` 和 `modules.json` 的指向在没同步的机器上是空的，只影响开工提示里那一行。

## 2026-12-26 待做清单 `docs/backlog/`（SAFE）

owner（12-26 上午）：「你把这些都写进待做清单，并写到docs里，详细一点哈，分文件夹和文件写，以便我以后来继续优化」。「这些」指当天在对话里列给他的 41 项没做完的事（12-24 到 12-25 八个会话加发版收口的遗留）。

- 新增顶层目录 `docs/backlog/`：首页 `README.md`（怎么用、状态写法、限制、建议先后、总表）、`_模板.md`、`make_index.py`（读各项表头生成总表，`--check` 查缺项和重号），十二个文件夹按方向分，一项一份。
- 每个地图和系统的文件夹另有 `已定不改与有意保留.md`（owner 定了先不改的，带出处，别再开、别再问）和 `重出包与换包备忘.md`。
- 为什么另起顶层目录：`design/roadmap/` 放的是没实现的新玩法选题，`reports/` 是历史快照不追着改；待做项要随做随改状态，两处都不合适。`docs/AGENTS.md`「放哪里」表加了一行，`docs/README.md` 目录表和正文各加一处入口。
- 没动：根 `AGENTS.md`（预算已满）、各子系统规则、台账、守卫、代码。待做清单只是记录，不是规则；它和规则、代码冲突时以规则和代码为准。
- 注意：`docs/backlog/` 是本地文档，靠私有仓库同步才到别的机器。

## 2026-12-25 AGENTS.md §2：联机版部署那句缩成指针，细则挪到 docs/contracts.md §7

合并单机 2.9.0 后根 `AGENTS.md` 在 Windows 签出下是 20,154 字节，超出 `RootAgentsBudgetGuard` 的 20,000 上限（主线自己 19,908，联机版独有的那句占了 246）。§2 末尾改成「联机版部署到 `Mods/BossRushCoop`，不主动打包；见 `docs/contracts.md` §7」；原句里的「核心与入口两份 DLL 都逐字节核对」「owner 未要求时不生成候选包或 ZIP」原样写进 `docs/contracts.md` §7「独立联机发布入口」的部署一段，规则没有删减。
