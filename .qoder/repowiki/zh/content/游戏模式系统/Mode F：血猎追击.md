# Mode F：血猎追击

## 2026 年 12 月 27 日的寄存与回血（COMPAT）

[撤离结算](file://ModeF/ModeFExtraction.cs)和[工事补给](file://ModeF/ModeFFortifications_RepairRewardsCleanup.cs)共用同一寄存方法。若官方通知抛出异常，先在本次新增的缓冲记录中寻找同一实例编号。找到记录即完成交付，未写入时才回退直写。旧存档中相同的实例编号不算本次回执。

[击杀奖励](file://ModeF/ModeFPhases.cs)仍按入场生命上限计算治疗额度。气泡与日志显示实际恢复的生命值，满血时省略回血项。之后获得的上限成长单列。

## 2026-12-25 集中击杀、悬赏与补位（COMPAT）

[死亡回调](file://ModeF/ModeFRespawn.cs)仍按实例编号去重，先从存活列表移除，再在 finally 中登记补位。每次只允许一个请求在途，失败回队。自检发现缺失的角色时也逐个处理。正常登记和移除会记录名册版本，版本或数量不符时恢复逐项核对，保留出场顺序和重复记录清理。

[预掠夺](file://ModeF/ModeFBounty.cs)集中判断击杀者、印记和名册，按原顺序统计装备槽与背包中的高品质物品，同一物品实例只算一次。[榜首判断](file://ModeF/ModeFBounty_EquipmentAndLoot.cs)仍即时检查存活者和并列优先级。名册可靠且有效印记数量一致时省去重复建集合，发现异常时仍排查过期印记。玩家击杀的额外奖励和 Boss 互杀的印记转移按原条件执行。

## 2026-12-25 开场与死亡补位（COMPAT）

[血猎补位](file://ModeF/ModeFRespawn.cs)和[开场生成](file://Utilities/ModeEFEnemySpawnRuntime.cs)在一次同步选点内共用玩家位置与导航锚点，逐个检查候选点。新请求和重试重新取样。补位仍优先选择 50 米外可达的位置，保留近点回退、同局检查、失败回队与单个在途请求。

[装备计划](file://ModeD/ModeDEquipment.cs)按原顺序逐件创建。已完成预热的旧版掉落表可直接读对应品质分组，未完成时继续逐件查询。预设按角色独立克隆，补位登记、阵营、名称和死亡清理沿用原流程。

## 2026-12-25 搜索、换枪、雷达和维修（COMPAT）

[AI 搜索](file://ModeF/ModeFSearch.cs)保留官方 DoSearch 的候选顺序、高度、视角、遮挡、近身和拾取条件。单个候选用于高度判断的坐标也用于紧接着的距离和角度计算，同一次非空搜索按需归一化一次搜索方向。遮挡射线仍在原位置重新读取坐标。[自检](file://ModeF/ModeFRespawn.cs)找到活跃 Boss 后继续清理其余死亡和失效角色，无需再逐个读取激活状态。所有 Boss 都隐藏时仍用原来的候选恢复。

[雷达](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs)复用同次布局的矩形，淡入完成后不重复写相同透明度。[脉冲贴图](file://ModeF/ModeFUI_BountyRadarAssets.cs)按行提交像素，保留可见的榜首脉冲。换枪时[转移弹药](file://ModeF/ModeFBounty_EquipmentAndLoot.cs)直接枚举库存内容，满包时优先排除品质不符合替换条件的候选，兼容口径、精确弹种优先、回滚和掉落流程照旧。

[维修选取](file://ModeF/ModeFFortifications.cs)优先鼠标射线，回退到屏幕距离选取时每轮只读取一次玩家坐标，每个合格工事只读取一次位置。[高亮回收](file://ModeF/ModeFFortifications_RepairRewardsCleanup.cs)会在全部轮廓淡出后等到最早一项超过原销毁延迟再扫描。新显示、切换或清理会撤销等待，丧尸模式也使用这套维修流程。

## 2026-12-25 追击寻路、枪声、弹丸与流血动画（COMPAT）

[追击寻路](file://ModeF/ModeFPathRequests.cs)保留官方 TraceTarget 约 0.15 秒的重算间隔，给本局登记的 Boss 按控制器复用路径回调。同一帧再次请求时，要核对控制器、角色、会话、Seeker、路径对象和编号、导航图掩码、可走标签、代价数组引用及起终点。同帧只合并仍在排队或计算中且原始起终点逐分量相同的请求。遇到自定义预处理、即时回调、回调替换或导航策略变化时交给原版重新派发。仅对尚未出队的路径额外核对区域和修正前的工作坐标。

跨帧只保留仍在 PathQueue 且尚未计算的请求，避免反复取消并排到队尾。还需核对 A* 实例、扫描状态、寻点约束、启发式参数、回调和生效坐标。自定义预处理或遍历策略、开始计算、停止、微小位移、失败、进入返回队列或自实际入队起满 2.5 秒，均重新走官方逻辑。重复请求不会延长等待期限。

角色或目标移动时仍按最新坐标派发。仅当新请求成功接替已取消、尚在排队的默认 ABPath 时，才给旧任务作标记。工作线程核对状态、编号、寻点约束及回调后可以跳过旧任务的 Prepare。保留队列、基础初始化、清理和返回流程。另有全局寻路监听、定制策略或身份不符时保留原流程。[路点跟随](file://ModeF/ModeFPathFollow.cs)只在本次 Update 内复用最后一次比较的坐标、路点和距离来求方向。跨过多个路点仍逐个判距，末段减速和停步由官方处理。

[枪声广播](file://ModeF/ModeFSoundBroadcast.cs)在血猎期间为每一次 combatSound 同步广播单独记录首次听见时读取的帧时间。嵌套广播独立计时，返回或抛异常后还原外层状态。每个 AI 仍读取自己的实时位置，使用原水平距离和严格听距判断，再复用该距离计算朝向。枪声次数、订阅顺序、手雷反应和玩家听声过滤照旧。

[弹丸列表](file://ModeF/ModeFProjectileBuffers.cs)在血猎追击期间按弹丸复用碰撞结果和已伤害对象列表。每帧仍执行完整的 SphereCastAll 和原版排序，初始化时仍清空该弹丸的命中记录。外部替换的记录列表不参与复用。枪弹首帧指定检测起点时省去随后被覆盖的默认坐标运算。处理单次命中时，在命中历史查重和读取受击组件之间共用碰撞体及其场景对象，每个命中重新读取，绝不跨越受伤回调。

[流血结算](file://ModeF/ModeFPhases.cs)每次照常写入当前生命，触发原版血量通知。[血条动画](file://ModeF/ModeFBleedAnimation.cs)只在非致死流血赋值的同步通知中复用本次流血已经启动的动画。头顶血条的追随层和 HUD 的生命条从当前显示值重新过渡，沿用各自的缓动、时长与时钟。初次播放、暂停、倒放、结束、治疗或普通受击由原版创建动画。颜色、文字和致死处理沿用原版流程。

## 2026-12-25 悬赏目标与雷达（COMPAT）

[悬赏名单](file://ModeF/ModeFBounty.cs) 先结算印记和榜首，进入悬赏阶段时只统一派发一次追击目标。[定期选敌](file://ModeF/ModeFPhases.cs) 每 1.5 秒刷新，同一批共用主角引用和嗜血猎犬词条状态，按五个常规阵营复用各自的首选目标。遍历时先排除无分、分数不足或同分但不能替代当前目标的候选，再核对阵营和存活状态。补位和脱困单独判断。追击其他 Boss 时关闭官方强追玩家的距离判定，嗜血猎犬直接锁定玩家，猎潮和撤离沿用强追玩家的规则。

[悬赏雷达](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs) 单列榜首，普通目标保留水平距离最近的 5 个屏外角色，等距时先登记的优先，标签仍按三维距离显示。新 Boss 的血条先查登记表，未命中由官方管理器复用或创建。隐藏中的角色等官方 Show 时请求血条。敌人脱困巡检按每秒一轮分帧完成。

[榜首结算](file://ModeF/ModeFBounty_EquipmentAndLoot.cs)一次遍历存活名单，同时记录有效印记和最高分。只有字典多出无效记录时才清理，双方都没有印记时直接清空榜首。并列时沿用原来的击杀者、旧榜首和出场顺序判定。榜首或最高分变化且需要播报时才拼接击杀文案。

[血条名称](file://ModeF/ModeFUI.cs)在改名、获得或转移印记时只刷新当事人，批量发放印记、切换语言和清理异常印记时仍整批更新。雷达固定槽位沿用创建时的样式，印记、整数距离或语言变化时更新文字。未开启工事维修选择时跳过该入口的输入检查。

首批敌人与补位共用[存活名单](file://Utilities/ModeEFEnemyRegistry.cs)和[虚拟刷怪器](file://Utilities/ModeEFVirtualSpawnerRegistry.cs)的登记检查。[掉落箱](file://Interactables/BossRushLootboxInteractables.cs)登记与注销按箱子直接操作节点，收集时按登记倒序筛选。

## 开局清场与战中补位

本局状态初始化先于首批生成，已登记的死亡回调可持续到战斗结束。首批保留原阵营名额，先校验落点和玩家所在导航区域连通，导航未就绪时等候并复核本局身份。补位采用同一落点校验。找不到可达配置点时尝试玩家周围的地面，暂时无路可走则保留待补名额。首批全部结案、场上确实为空，且队列和进行中的补位都为空时，自检只申请一个应急名额。

若存活表还有角色，但连续两次自检都没有活动角色，优先唤醒其中一只。子场景停用时等加载完成，把原角色转回活动子场景。出生区域已隔断才移到玩家能到达的落点，恢复时保留原有血量和击杀归属。

进图时先清理原生敌人。血猎接管后，竞技场待机清场协程退出，直接清场入口也随即关闭，覆盖首批敌人仍在配装、尚未登记的窗口。大兴兴专项清理通过 E/F 共用的存活表辨认本局敌人。真实死亡和异常销毁仍由血猎原有补位流程处理。交接回归见 `tests/fixtures/ArenaHostRemainder`。

## 分类商店的一键卖出

一键卖出逐件核对官方 OnItemSoldByPlayer 回传的商店和物品。商店忙碌时停止发起出售，异步调用结束但没有对应成交事件的物品不计入已售。关闭或更换商店会终止这一轮剩余出售。

2026-09-02 撤离修正（COMPAT）：`Utilities/ModeExtractionPointFactory.cs` 清空 prefab 官方事件后，
再决定通知与返基地兜底；一次性成功标记在结算前占有，防止重复或递归事件发起双重加载。
`ModeF/ModeFExtraction.cs` 在真实成功结算并退出后累计成功次数。F3 不再读取已被 Reset 的
ExtractionResolved，而是核对计数增量、模式退出和基地完整就绪；第三轮 MODE_F_EXTRACTION
已通过，baseReady=True。共享工厂的丧尸实际撤离不在此项覆盖范围。

<cite>
**本文引用的文件**
- [ModeFEntry.cs](file://ModeF/ModeFEntry.cs)
- [ModeFPhases.cs](file://ModeF/ModeFPhases.cs)
- [ModeFBounty.cs](file://ModeF/ModeFBounty.cs)
- [ModeFFortifications.cs](file://ModeF/ModeFFortifications.cs)
- [ModeFFortifications_RuntimePlacement.cs](file://ModeF/ModeFFortifications_RuntimePlacement.cs)
- [ModeFUI.cs](file://ModeF/ModeFUI.cs)
- [ModeFUI_BountyRadarAndHealthBars.cs](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs)
- [ModeFBounty_EquipmentAndLoot.cs](file://ModeF/ModeFBounty_EquipmentAndLoot.cs)
- [ModeFModels.cs](file://ModeF/ModeFModels.cs)
- [ModeFRuntimeModule.cs](file://ModeF/ModeFRuntimeModule.cs)
</cite>

## 目录
1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [详细组件分析](#详细组件分析)
6. [依赖关系分析](#依赖关系分析)
7. [性能与内存优化](#性能与内存优化)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)
10. [附录：策略、配置与扩展](#附录：策略配置与扩展)

## 简介
Mode F（血猎追击）是一个以“持续掉血 + 阶段推进 + 悬赏目标 + 工事防御”为核心的高压力生存模式。玩家进入后，会经历准备、悬赏、猎潮、撤离四个阶段，每阶段提升掉血速率并改变 Boss 行为；击杀 Boss 可回血并提升最大生命值，同时可能获得额外高品质掉落；玩家可部署和维修工事构建防线；界面提供雷达、血条名称、阶段广播等反馈。

## 项目结构
Mode F 的核心逻辑集中在 ModeF 目录下，按职责拆分为：
- 入口与生命周期：ModeFEntry.cs、ModeFRuntimeModule.cs
- 状态机与阶段控制：ModeFPhases.cs
- 悬赏系统：ModeFBounty.cs、ModeFBounty_EquipmentAndLoot.cs
- 工事系统：ModeFFortifications.cs、ModeFFortifications_RuntimePlacement.cs
- UI 与显示：ModeFUI.cs、ModeFUI_BountyRadarAndHealthBars.cs
- 数据模型：ModeFModels.cs

```mermaid
graph TB
A["入口与启动<br/>ModeFEntry.cs"] --> B["运行时模块<br/>ModeFRuntimeModule.cs"]
B --> C["状态机与阶段<br/>ModeFPhases.cs"]
C --> D["悬赏系统<br/>ModeFBounty.cs"]
C --> E["工事系统<br/>ModeFFortifications.cs"]
D --> F["装备与战利品<br/>ModeFBounty_EquipmentAndLoot.cs"]
E --> G["运行时放置与物理<br/>ModeFFortifications_RuntimePlacement.cs"]
C --> H["UI 与提示<br/>ModeFUI.cs"]
H --> I["雷达与血条<br/>ModeFUI_BountyRadarAndHealthBars.cs"]
C --> J["数据模型<br/>ModeFModels.cs"]
```

**图表来源**
- [ModeFEntry.cs:15-396](file://ModeF/ModeFEntry.cs#L15-L396)
- [ModeFRuntimeModule.cs:1-23](file://ModeF/ModeFRuntimeModule.cs#L1-L23)
- [ModeFPhases.cs:72-267](file://ModeF/ModeFPhases.cs#L72-L267)
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFFortifications_RuntimePlacement.cs:14-188](file://ModeF/ModeFFortifications_RuntimePlacement.cs#L14-L188)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)
- [ModeFUI_BountyRadarAndHealthBars.cs:264-428](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs#L264-L428)
- [ModeFModels.cs:7-98](file://ModeF/ModeFModels.cs#L7-L98)

**章节来源**
- [ModeFEntry.cs:15-396](file://ModeF/ModeFEntry.cs#L15-L396)
- [ModeFModels.cs:7-98](file://ModeF/ModeFModels.cs#L7-L98)

## 核心组件
- 入口与启动：检测入场道具（船票、血猎收发器）、裸装校验、原子性消耗与退款、初始化共享池与变异词条、生成 Boss 与商人、启动状态机。带收发器但没裸装时，`BossRushEntryFlow` 调 `ModeDNakedEntryNotice.NotifyBloodHuntBlocked` 说明挡住的东西，照常放行进标准竞技场，随后 8 秒内不再叠白手起家的提示（2026-11-25）。
- 状态机：四阶段（准备、悬赏、猎潮、撤离），每阶段固定时长与不同掉血率；Tick 驱动掉血、阶段广播、Boss 目标刷新、阶段切换。
- 悬赏系统：生成初始标记、Boss 间印记继承与成长、玩家击杀回血与封顶生命成长、溢出命火与过载、榜首广播、额外高品质掉落。
- 工事系统：三种工事类型（折叠掩体、加固路障、铁丝网），放置预览、碰撞检测、健康绑定、DamageReceiver 配置、维修选择与修复。
- UI：阶段广播、奖励气泡、血条名称覆盖（含悬赏后缀）、赏金雷达（方向、距离、首领标识）。

**章节来源**
- [ModeFEntry.cs:69-396](file://ModeF/ModeFEntry.cs#L69-L396)
- [ModeFPhases.cs:72-267](file://ModeF/ModeFPhases.cs#L72-L267)
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)

## 架构总览
Mode F 采用“入口 → 运行时模块 → 状态机 → 子系统（悬赏/工事/UI）”的分层架构。状态机作为中枢，驱动掉血、阶段切换与全局压力调整；悬赏系统与工事系统通过事件与状态共享协作；UI 层订阅状态变化进行渲染更新。

```mermaid
sequenceDiagram
participant 玩家 as "玩家"
participant 入口 as "入口(ModeFEntry)"
participant 状态机 as "状态机(Phase)"
participant 悬赏 as "悬赏系统"
participant 工事 as "工事系统"
participant UI as "UI层"
玩家->>入口 : 尝试启动 Mode F
入口->>入口 : 校验道具/裸装/消费
入口->>状态机 : 启动状态机(进入准备阶段)
状态机->>UI : 广播阶段开始
loop 每帧 Tick
状态机->>状态机 : 应用掉血/计时
状态机->>悬赏 : 刷新目标/榜首
状态机->>工事 : 更新高亮/维修选择
状态机->>UI : 更新雷达/血条
状态机->>状态机 : 检查阶段切换
end
状态机-->>玩家 : 阶段结束/撤离点生成
```

**图表来源**
- [ModeFEntry.cs:265-396](file://ModeF/ModeFEntry.cs#L265-L396)
- [ModeFPhases.cs:116-267](file://ModeF/ModeFPhases.cs#L116-L267)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)

## 详细组件分析

### 四阶段状态机
- 阶段定义：准备（180s，1%/s）、悬赏（180s，1.5%/s）、猎潮（180s，2%/s）、撤离（无限，3%/s）。
- 阶段切换：基于 PhaseElapsed >= PhaseDuration 自动推进；撤离阶段无限持续。
- 掉血机制：按阶段速率对玩家施加伤害，致死路径使用真实伤害并忽略护甲/难度；异常兜底确保死亡处理触发。
- 压力调整：猎潮/撤离阶段为 Boss 增加速度加成并强制追踪玩家；非标记 Boss 在猎潮阶段额外加速。
- 持续补位：Boss 死亡或完整性检查发现对象失效时按缺口补 1 只，准备阶段也立即执行；两条路径一旦移除活跃引用，就通过 `finally` 保证奖励、日志、掉落或清理异常不会丢失补位，且重复死亡回调不会重复入队。队列保持单个异步生成在途，连续恢复压力但不额外抬高场上目标数量。
- 广播与 UI：每 15 秒广播当前阶段剩余时间或撤离提示。

```mermaid
flowchart TD
Start(["进入状态机"]) --> Prep["准备阶段(180s, 1%/s)"]
Prep --> Bounty{"是否到达时限?"}
Bounty -- 否 --> Tick["Tick: 掉血/广播/刷新目标"]
Tick --> Prep
Bounty -- 是 --> BountyPhase["悬赏阶段(180s, 1.5%/s)"]
BountyPhase --> Storm{"是否到达时限?"}
Storm -- 否 --> Tick
Storm -- 是 --> StormPhase["猎潮阶段(180s, 2%/s)"]
StormPhase --> Extract{"是否到达时限?"}
Extract -- 否 --> Tick
Extract -- 是 --> ExtractPhase["撤离阶段(无限, 3%/s)"]
ExtractPhase --> End(["等待撤离完成"])
```

**图表来源**
- [ModeFPhases.cs:15-45](file://ModeF/ModeFPhases.cs#L15-L45)
- [ModeFPhases.cs:189-267](file://ModeF/ModeFPhases.cs#L189-L267)
- [ModeFPhases.cs:272-361](file://ModeF/ModeFPhases.cs#L272-L361)

**章节来源**
- [ModeFPhases.cs:72-267](file://ModeF/ModeFPhases.cs#L72-L267)
- [ModeFPhases.cs:272-361](file://ModeF/ModeFPhases.cs#L272-L361)

### 赏金系统
- 生成名单：第二阶段开始时为所有存活 Boss 赋予 1 层印记，并刷新名称标签与压力。
- 印记继承：Boss 被其他 Boss 击杀时，受害者印记全部转移给击杀者，并按印记数增长生命与伤害（每层 5%）。
- 玩家击杀：击杀带印记 Boss 为玩家加 1 印记。回血按入场最大生命结算：普通 30%，悬赏基础 45%，每层额外印记再加 5%，最高 60%。最大生命成长同样按入场最大生命结算：普通击杀 +4%，悬赏击杀 +4%×印记数（至少 1 倍），本局累计成长最多为入场上限的 +50%。成长奖励与成长上限必须同为比例量纲，否则击杀量无法填满上限、命火永远不会触发。
- 命火过载：超过生命成长上限的部分按“成长上限容量”归一化为 0～100 命火；满值自动进入 15 秒过载，枪械/近战 +40%、移速 +15%、Mode F 失血 ×2，并向玩家施加官方 Burn Buff。过载期间击杀悬赏 Boss 续时 3 秒，剩余时间最高 24 秒；自然结束保留 25 命火。
- 榜首广播：根据印记数计算榜首，若玩家最高则玩家为榜首；变更时广播上下文消息。
- 额外掉落：悬赏 Boss 额外掉落高品质物品，数量等于其印记数。

```mermaid
sequenceDiagram
participant 玩家 as "玩家"
participant 悬赏 as "悬赏系统"
participant BossA as "Boss A"
participant BossB as "Boss B"
玩家->>悬赏 : 击杀 Boss A(带印记)
悬赏->>玩家 : 基于入场生命回血+封顶生命成长
悬赏->>玩家 : 溢出成长转命火/满值触发过载
悬赏->>玩家 : 玩家印记+1
悬赏->>悬赏 : 计算榜首(可能为玩家)
玩家->>悬赏 : 广播榜首变化
BossB->>悬赏 : 击杀 Boss A
悬赏->>BossB : 继承全部印记
悬赏->>BossB : 应用成长(生命/伤害)
悬赏->>悬赏 : 计算榜首(可能为 BossB)
悬赏->>悬赏 : 广播榜首变化
```

**图表来源**
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFBounty.cs:213-311](file://ModeF/ModeFBounty.cs#L213-L311)
- [ModeFBounty.cs:570-653](file://ModeF/ModeFBounty.cs#L570-L653)
- [ModeFPhases.cs:363-635](file://ModeF/ModeFPhases.cs#L363-L635)

**章节来源**
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFBounty.cs:213-311](file://ModeF/ModeFBounty.cs#L213-L311)
- [ModeFBounty.cs:570-653](file://ModeF/ModeFBounty.cs#L570-L653)
- [ModeFPhases.cs:363-635](file://ModeF/ModeFPhases.cs#L363-L635)

### 工事系统
- 工事类型：折叠掩体、加固路障、铁丝网，每种有独立预制体、最大生命、碰撞体尺寸与半障碍物触发范围。
- 放置流程：进入放置模式 → 创建预览对象 → 禁用碰撞/刚体 → 射线检测地面 → 颜色反馈可放置性 → 左键确认放置。
- 碰撞与物理：Wall 层承担挡子弹与挡角色移动；DamageReceiver 子对象负责扣血；避免重复扣血与误伤。
- 维修流程：使用维修喷雾进入选择模式 → 鼠标悬停高亮受损工事 → 左键确认修复（恢复 25% 生命，范围 3m）。
- 限制与优化：活动工事硬上限（24），低端机 Raycast 层掩码收敛，Outline 延迟销毁避免资源泄漏。

```mermaid
flowchart TD
UseItem["使用工事/维修物品"] --> CheckState{"是否已有放置/维修中?"}
CheckState -- 是 --> Block["提示并拒绝"]
CheckState -- 否 --> PlaceOrRepair{"放置还是维修?"}
PlaceOrRepair -- 放置 --> Preview["创建预览/射线检测"]
Preview --> CanPlace{"可放置?"}
CanPlace -- 否 --> Cancel["取消并退还物品"]
CanPlace -- 是 --> Confirm["确认放置"]
Confirm --> Build["绑定健康/物理/碰撞/DamageReceiver"]
Build --> Register["注册监听/显示血条"]
PlaceOrRepair -- 维修 --> Select["选择附近受损工事"]
Select --> Repair["修复25%生命"]
Repair --> Done["完成"]
```

**图表来源**
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFFortifications.cs:269-408](file://ModeF/ModeFFortifications.cs#L269-L408)
- [ModeFFortifications.cs:474-544](file://ModeF/ModeFFortifications.cs#L474-L544)
- [ModeFFortifications_RuntimePlacement.cs:14-188](file://ModeF/ModeFFortifications_RuntimePlacement.cs#L14-L188)
- [ModeFFortifications_RuntimePlacement.cs:441-684](file://ModeF/ModeFFortifications_RuntimePlacement.cs#L441-L684)

**章节来源**
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFFortifications.cs:269-408](file://ModeF/ModeFFortifications.cs#L269-L408)
- [ModeFFortifications.cs:474-544](file://ModeF/ModeFFortifications.cs#L474-L544)
- [ModeFFortifications_RuntimePlacement.cs:14-188](file://ModeF/ModeFFortifications_RuntimePlacement.cs#L14-L188)
- [ModeFFortifications_RuntimePlacement.cs:441-684](file://ModeF/ModeFFortifications_RuntimePlacement.cs#L441-L684)

### UI 系统集成
- 阶段广播：每 15 秒显示当前阶段与剩余时间或撤离提示。
- 血条名称覆盖：为 Boss 与玩家添加悬赏后缀（如“悬赏 x”），支持语言切换与版本缓存。
- 赏金雷达：显示最多 5 个最近未可见的悬赏目标与首领，包含方向箭头、图标、距离面板；Canvas 层级与字体缓存优化。
- 奖励气泡：击杀回报（血量、生命上限、命火、续时、悬赏印记）以玩家头顶对话气泡展示；过载开始时优先显示 4 秒警告，明确火力 +40%、移速 +15%、失血 ×2 与烧伤状态。

```mermaid
classDiagram
class 血条管理器 {
+注册健康条()
+覆盖名称()
+缓存目标ID()
}
class 赏金雷达 {
+更新条目()
+计算方向()
+显示距离()
}
class 阶段广播 {
+广播阶段状态()
+广播榜首变化()
}
血条管理器 <.. 赏金雷达 : "读取目标信息"
阶段广播 <.. 血条管理器 : "触发名称刷新"
```

**图表来源**
- [ModeFUI.cs:116-138](file://ModeF/ModeFUI.cs#L116-L138)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)
- [ModeFUI_BountyRadarAndHealthBars.cs:264-428](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs#L264-L428)

**章节来源**
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)
- [ModeFUI_BountyRadarAndHealthBars.cs:264-428](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs#L264-L428)

## 依赖关系分析
- 入口依赖：共享运行时准备、地图刷怪点分配、变异词条抽取、Boss 生成与商人生成。
- 状态机依赖：悬赏系统（生成名单、榜首计算）、工事系统（高亮、维修选择）、UI（广播、雷达）。
- 悬赏系统依赖：装备互换与弹药补给、高品质掉落池、Boss 成长 Modifier。
- 工事系统依赖：实体模型工厂、物理层掩码、DamageReceiver 反射字段、健康事件绑定。
- UI 依赖：本地化、对话框气泡、小地图遮挡判断、字体与纹理缓存。

```mermaid
graph LR
入口["入口"] --> 状态机["状态机"]
状态机 --> 悬赏["悬赏系统"]
状态机 --> 工事["工事系统"]
状态机 --> UI["UI层"]
悬赏 --> 装备["装备与弹药"]
工事 --> 物理["物理与碰撞"]
UI --> 本地化["本地化与气泡"]
```

**图表来源**
- [ModeFEntry.cs:265-396](file://ModeF/ModeFEntry.cs#L265-L396)
- [ModeFPhases.cs:116-267](file://ModeF/ModeFPhases.cs#L116-L267)
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)

**章节来源**
- [ModeFEntry.cs:265-396](file://ModeF/ModeFEntry.cs#L265-L396)
- [ModeFPhases.cs:116-267](file://ModeF/ModeFPhases.cs#L116-L267)
- [ModeFBounty.cs:69-208](file://ModeF/ModeFBounty.cs#L69-L208)
- [ModeFFortifications.cs:202-261](file://ModeF/ModeFFortifications.cs#L202-L261)
- [ModeFUI.cs:289-350](file://ModeF/ModeFUI.cs#L289-L350)

## 性能与内存优化
- 掉血与 Tick：每帧仅一次掉血计算与阶段广播节流（15s），Boss 目标刷新间隔 1.5s，完整性检查 1s。
- 工事放置：Raycast 层掩码收敛至地面/墙体，Fallback 全层仅在必要时触发；OverlapBox 使用预分配缓冲避免分配。
- 工事渲染：Outline 高亮延迟销毁（10s），减少频繁创建/销毁 MeshFilter/MeshRenderer。
- UI 缓存：血条名称版本化缓存、雷达字体与纹理静态缓存、相机帧级缓存。
- 内存与状态清理：活动工事硬上限（24）；退出时清理所有 Boss、工事、商人、快递员与龙息 Buff 处理器，释放提取区域与 UI 对象；先撤销命火过载的枪械、近战和移速 Modifier，再撤销玩家本局最大生命成长并把当前生命限制到恢复后的真实上限，避免临时属性或超额生命进入模式外。

**章节来源**
- [ModeFPhases.cs:116-184](file://ModeF/ModeFPhases.cs#L116-L184)
- [ModeFFortifications.cs:142-158](file://ModeF/ModeFFortifications.cs#L142-L158)
- [ModeFFortifications.cs:366-403](file://ModeF/ModeFFortifications.cs#L366-L403)
- [ModeFUI.cs:59-69](file://ModeF/ModeFUI.cs#L59-L69)
- [ModeFPhases.cs:579-837](file://ModeF/ModeFPhases.cs#L579-L837)

## 故障排查指南
- 启动失败：检查是否已运行其他模式、是否携带营旗、是否满足裸装条件；查看日志中的“未检测到船票或血猎收发器”“玩家不满足裸装条件”。
- 阶段卡住：确认 TickModeF 是否正常调用，检查 PhaseElapsed 与 PhaseDuration；查看“阶段切换”相关日志。
- 赏金不生效：验证 GenerateBountyList 是否执行，检查 Boss 存活列表与印记字典；查看“悬赏名单已生成”日志。
- 工事无法放置：确认放置位置过近或被场景物体占用；检查 Raycast 层掩码与 OverlapBox 结果；查看“部署位置被场景物体占用”提示。
- UI 不显示：检查 ShouldShowModeFBountyRadar 条件（阶段、叠加层、是否有悬赏标记）；查看“隐藏雷达条目”日志。
- 命火不触发：确认玩家最大生命成长已达到入场上限的 +50%（每杀 +4%，约 13 杀到顶），检查 `BloodfireCharge` 是否随溢出成长增加（每杀约 +8）；查看“命火过载开始”以及 Burn/Stat 缺失警告。若成长奖励被改回绝对 HP 值，本局击杀量将永远填不满比例上限，表现为命火恒为 0。
- 退出后生命异常：检查日志是否出现“退出时钳制超额生命”；退出后必须满足 `CurrentHealth <= MaxHealth`，否则说明 `ExitModeF` 未完成生命成长清理。

**章节来源**
- [ModeFEntry.cs:69-164](file://ModeF/ModeFEntry.cs#L69-L164)
- [ModeFPhases.cs:250-267](file://ModeF/ModeFPhases.cs#L250-L267)
- [ModeFBounty.cs:69-114](file://ModeF/ModeFBounty.cs#L69-L114)
- [ModeFFortifications.cs:613-632](file://ModeF/ModeFFortifications.cs#L613-L632)
- [ModeFUI_BountyRadarAndHealthBars.cs:403-428](file://ModeF/ModeFUI_BountyRadarAndHealthBars.cs#L403-L428)

## 结论
Mode F 通过清晰的状态机驱动高压生存体验，结合悬赏系统与工事系统形成“进攻-防守-撤离”的循环。代码实现注重性能与稳定性，采用缓存、节流、层掩码收敛与硬上限等手段保障低端设备流畅运行。UI 层提供丰富的反馈，帮助玩家理解局势与决策。

## 附录：策略、配置与扩展
- 策略建议：
  - 准备阶段优先部署关键工事（路障封路、掩体掩护、铁丝网减速）。
  - 悬赏阶段集中击杀高印记 Boss，以 45%～60% 入场生命回血并快速积累生命上限；达到上限后利用命火过载抢一段高风险输出节奏。
  - 猎潮阶段利用工事拖延，优先清除无标记 Boss 以减少追兵压力。
  - 撤离阶段保持移动，利用工事延缓 Boss 接近，尽快抵达撤离点。
- 配置选项：
  - 阶段时长与掉血率：可通过常量调整（准备/悬赏/猎潮/撤离）。
  - 命火曲线：生命成长上限、充能容量、过载时长/续时、属性加成与失血倍率均由 `MODEF_*` 常量集中维护。
  - 工事上限与修复比例：活动工事硬上限（24），修复比例（25%）。
  - 雷达显示阈值：最大目标数（5）、刷新间隔（0.2s）、边缘边距（54）。
- 扩展方法：
  - 新增工事类型：在 FortDef 表注册新类型，定义预制体、碰撞体尺寸与最大生命。
  - 新增悬赏规则：修改 GenerateBountyList 与 ApplyModeFBossGrowth，调整印记继承与成长公式。
  - 扩展 UI：在 ModeFUI_BountyRadarAndHealthBars.cs 中添加新的雷达条目或血条样式。

**章节来源**
- [ModeFPhases.cs:15-45](file://ModeF/ModeFPhases.cs#L15-L45)
- [ModeFFortifications.cs:142-158](file://ModeF/ModeFFortifications.cs#L142-L158)
- [ModeFUI.cs:24-38](file://ModeF/ModeFUI.cs#L24-L38)
- [ModeFFortifications.cs:15-78](file://ModeF/ModeFFortifications.cs#L15-L78)

## 2026-09-04 Boss 加速全程无效（幽灵 stat key）

兼容分类：COMPAT。Finding CR-2026-09-04-009。

`ApplyModeFBossMoveSpeedModifier` 取的是 `boss.CharacterItem.GetStat("MoveSpeed")`，
但官方角色**没有** `MoveSpeed` 这个 stat（那是 Animator 参数名，AGENTS §14），
`GetStat` 恒返回 null，紧接着的 `if (speedStat == null) return;` 让整个函数每次都静默退出。
血猎追击的 Boss 提速档位从来没有生效过。

修复：改挂官方真实的 `WalkSpeed` + `RunSpeed` 两条（追击走 Run、巡逻走 Walk，
只挂一条会让加速在另一半时间里看不出来），并改用共享的 `RuntimeStatModifierTracker`
——它记的是 Stat 引用而非 stat 名，Boss 销毁时不会误摘别人的 Modifier。
每只 Boss 的记录容器从单个 `Modifier` 改为 record 列表。

本条是新增的 `tests/StatKeyExistenceGuard.py` 自动抓出来的，不是人工翻到的：
该守卫把 `ZombieModeStatNames` 每个常量值对官方反编译源码做存在性校验，
并单独判「MoveSpeed 挂给 Stat Modifier 却没有 Walk/Run 兜底」。

章节来源：`ModeF/ModeFPhases.cs`、`Common/Stats/RuntimeStatModifierTracker.cs`、
`tests/StatKeyExistenceGuard.py`。


2026-09-22 审计修复（COMPAT，L1，未实机）：补位生成的失败/异常续体在扣 inflight 和清龙裔预约前复核 session。工事部署、维修先检查官方 InputActived，再复用现有完整 overlay 判据；输入禁用、暂停、官方界面、其他 View 和地图打开时停止读取鼠标，恢复后保留原选择。EntityModelFactory 返回无 Renderer 的空壳时，预览和直接落地都销毁空壳并走已有几何后备。补位名称 marker 保存 preset name key，显示时解析当前语言。补位的旧 null / fault / success 与后继请求交错另由 `AuditModeLifecycle` 生产方法抽取回归验证（L2）。

## 2026-09-23 审美修复：阶段状态从横幅改成常驻状态卡

- 旧行为「每 15 秒推一条多色阶段广播横幅」已删除（撤离阶段也不留）。阶段名、剩余时间、命火进度改由常驻状态卡 `ModeF/ModeFStatusHud.cs` 显示：左上 (16,-140)，与随机事件徽章同一让位口径，避开官方左上时间显示；每帧入口过 `BossRushUI.IsOfficialHudHidden()` 与 `IsGamePaused()`，已登记 `PersistentHudVisibilityGuard`。
- 横幅只保留阶段切换、榜首变更与胜负；颜色一律 token（得到 `SuccessText`、命火 / 金 `WarningText`、危险 `DangerText`），不再用纯红纯绿。
- 击杀奖励气泡改为分段换行、收益用 `SuccessText`；赏金雷达字改用 TMP 距离场描边（`BossRushUIKit.ApplyWorldTextOutline`，旧的 `UI.Outline` 挂在 TMP 上无效），隐藏改淡出。
- 放置预览与维修高亮改由 `ModeF/ModeFFortificationHologramFx.cs` 负责（旧预览着色器不支持透明，0.4 alpha 不生效，出来是实心纯色模型）。
- 详情：本地 `docs/reports/testing/2026-09-23-UI与特效审美-看图清单.md`、`fix_vfxA_report.md`。


### E/F 共享生成归属（2026-09-26）

阵营 Boss/小怪缓存、狼阵营分配计数、生成预计数与完成数、龙裔/龙王占位及分批生成现归 `Utilities/ModeEFEnemySpawnRuntime.cs`。根装配把同一实例交给 E/F，并复用既有 `ModeEFSpawnPreparation` 与 `EnemySpawnRuntime`；Mode F 的初始生成、池预热和龙裔占位不再通过 Mode E 字段。筛选池、原 D 小怪池、会话有效性与 E 提交登记通过窄委托绑定。

分批顺序仍按玩家距离排序，原 800/500 ms 等待、生成前预计数、随机调用次数、失败回退和重试后最终预设检查保持。E 的贝壳奖励分类与生成提交仍由 E 模块负责，并查询共享服务的缓存。活敌列表、去重集合、阵营登记、回血缓存及死亡/掉落订阅句柄已归 `Utilities/ModeEFEnemyRegistry.cs`，E/F 持有同一实例；E 的同阵营禁掉落策略、缩放与贝壳结算仍在 E。F 对 E 的残留缩放、仇恨及入局重置使用明确清理动作，不再直接修改其私有仇恨字典。原列表次序、引用身份、Unity 假 null、先退订后派发死亡回调，以及重置时与 E 私有状态清理的交错顺序保持。登记回归直接链接服务与真实 E 掉落策略，见 `tests/fixtures/ModeEFEnemyRegistry/`。执行证据见 `tests/fixtures/ModeEFEnemySpawnRuntime/`，不代表实机帧耗时已验证。

2026-10-16 联机断线撤离（M04，COMPAT）：host 每次真正推进撤离时保存各原参与者的最后存活／圈内事实及倒计时资格。提前在圈外离线没有资格；倒计时开始后离线或离线前最后一次实际在圈内的存活成员，保留原存档的完整印记与击杀结算，已观察死亡不恢复。在线成员仍执行原全员进圈，个人收据不依赖断线后当前名册存在。ModeFCoop 的真实资格与终局方法提供 L2，尚未有本修复后的 L3。

联机撤离倒计时要求至少一名存活且已获准入场的参与者，并要求所有此类参与者同时位于撤离圈内。等待准入确认的存活玩家可以维持本局，房主按已确认准入的名单推进撤离。`ModeFCoop` 覆盖待准入、圈外、完整计时和个人收据四种判据。

## 补位刷怪距离

补位检查最终可达位置与玩家的水平距离。首选点失败后，从随机起点遍历地图点，优先选至少 50 米者；全部可达配置点都更近时，用首个可达近点继续补位。
