# Mode D：白手起家

## 2026-12-25 共享敌人配装与掉落（COMPAT）

[同步与分帧配装](file://ModeD/ModeDEquipment.cs)共用武器槽判断。主武器已有内容时跳过副武器槽，有枪时跳过近战槽，只有纯近战已确定保留时才跳过 PetAI 查询。默认掉落缓存就绪后，抽取期间只读现有品质分组。缓存未就绪或使用动态掉落时，每件物品都重新查询候选，只复用按次清空的整数集合和分组，嵌套调用单独借用容器。物品仍由官方工厂逐件创建。

[动态品质抽取](file://ModeD/ModeDItemPool_Quality.cs)按当前品质计算权重。两个循环都按原品质顺序执行，保留空桶跳过和边界判定。划地为营和血猎追击的分帧配装继续在每步进出时切换随机状态，退出时还原外层状态。

2026-10-13 联机接线（COMPAT / WIRE+，L1/L2，L3 待验）：房主唯一推进波次并生成敌人，客人投影共享战况，每人按原净身检查与原数值领取自己的初始物资。物资标签绑定本场与本人资产身份，不把房主装备复制给客人，也不因全房人数合并物资。每波冻结有效参与者；5 波无伤、10 波通关和 Boss 类型事实定向交付到本人的成就入口。真实 Boss 实例沿用原去重集合，个人网络事实另由收据去重。切槽后不会把原槽的物资或成绩交给新槽，原槽恢复可继续处理尚未确认的收据。

实现：[Mode D 联机模块](file://ModeD/ModeDRuntimeModule_Coop.cs)、[开局物资与生命周期](file://ModeD/ModeDRuntimeModule_Lifecycle.cs)、[权威波次](file://ModeD/ModeDRuntimeModule_Waves.cs)、[执行回归](file://tests/fixtures/ArenaCoop/README.md)。这些提供隔离执行与接线证据；实际多机裸装校验、复活后装备和战斗同步尚须游戏内验收。

2026-10-25 异步主角归属修复（COMPAT）：波次队列、单只刷怪完成回调和自动下一波共用的 `CaptureValidity` 现在同时绑定捕获时的主玩家与存活状态。主玩家死亡、被销毁、同图换成另一个角色或捕获时尚无主玩家，都让旧任务立即失效；不依赖全局死亡广播一定传到 `EndModeD`。`AuditModeLifecycle` 直接链接生产门控，旧实现已在「死亡但清理尚未执行」用例实跑失败，新实现另覆盖 Unity 销毁判空、同图换人和无玩家后补建。证据为 L1 / L2，真实死亡回调与跨图时序仍需实机验收。

同轮补齐结算入口：`TryResolveModeDWaveComplete` 要求模式仍激活且波次大于 0，避免退出后迟到死亡或首波前旧回调把空列表当成「第 0 波完成」，重新弹出波次提示、改路牌并安排自动开波。`AuditModeLifecycle` 已直接执行真实入口完成先红后绿验证；正常生成失败结案、死敌清除与重复结算仍沿用原计数规则。

加载开始时同样立即失效旧闭包：`CaptureValidity` 读取 `SceneLoader.IsSceneLoading`，覆盖旧场景尚未卸载、场景代数尚未变化的窗口。宿主 Update 的加载门不能停止 Unity 已启动协程；因此使用 unscaled 时间的自动下一波也必须消费该闭包。标准竞技场的异步批量刷怪使用同一加载门，回归在不改变场景与主玩家的前提下单独开启 loading 验证。

2026-10-08 入场归属修复（COMPAT，CR-2026-10-08-018）：DEMO 竞技场的就绪等待、完整 setup、Mode E 启动验证和路牌补建共用 `IntegrationRuntimeModule` 的 arena entry request。请求绑定原场景 handle 与就绪后的唯一主角；原图卸载、官方开始下一次加载、角色替换 / 死亡、后继请求与模块销毁会取消旧任务，30 秒等待超时也不再派发 setup。旧代码原图卸载后仍等待满 30 秒，再读取当前天空岛角色的裸装状态并误启动 Mode D；修复后每次协程恢复都检查原请求归属。`LegacyArenaEntry` 执行真实模式判定、完整 DEMO setup 与 Mode D 生命周期，旧生产源码在跨图迟到启动断言实跑转红；证据为 L1 / L2，具体玩家返航原因仍需对应日志或实机确认。

2026-10-06 波次血量与难度叠加（COMPAT）：`ApplyModeDWaveScaling` 保留每波 3% 规则，用整体 `PercentageMultiply` 叠加并回读 `Health.MaxHealth` 同步满血。先按已经受 Boss 生命比例影响的 `Stat.Value` 算 Add 增量，会让增量再次吃末尾百分比，例如 50% 难度、第 2 波的 1000 基准 Boss 原会得到 507.5 上限却写入 515 当前血量；修正后两者均为 515。普通敌人仍只接受本来的波次倍率。

2026-10-06 入场船票回退修复（COMPAT）：`GetBossRushTicketTypeId()` 在动态注册 ID 尚未就绪时使用共享 `BossRushItemIds.BossRushTicket`（500001），不再回退旧模板 868，避免合法船票被裸装检查当成杂物。仍要求装备槽、武器槽、主角背包与官方狗子背包满足原空装规则。正式入口本来已有加载等待，不能仅凭 0.5 秒延迟断言初始化竞态就是玩家报告的原因；`ModeDEntryOwnership` 覆盖未注册 ID 和已注册 ID 两条准入，真实地图与其他 Mod 自动发物仍需实机核对。

2026-09-02 激活保护修正（COMPAT）：官方把角色挂到 MultiSceneCore 主场景父级，距离休眠却按
relatedScene 子场景登记。`Utilities/SpawnedEnemyActivationHelper.cs` 现在按已加载场景索引
只移除当前角色的登记，避免已刷狼群被重新关闭并卡波次；不改变原版敌人的休眠或波次结算规则。
F3 仍要求登记敌人同时激活、存活且敌对，第三轮首波三只狼已通过这些检查。
多波用例在第二次死亡期间另抛格式异常；已安装的击杀提示在同帧连杀时可能解析尚未初始化的经验文本。
F3 当前波快照改为每次真实击杀后让出一帧，异常输出完整栈并 FAIL，推进后仍等新波完成生成。
这只调整 Dev 验收节奏，生产规则不变；第四轮多波已实机通过，wave=1->2、playable=3/3。

<cite>
**本文引用的文件**
- [ModeD.cs](file://ModeD/ModeD.cs)
- [ModeDEquipment.cs](file://ModeD/ModeDEquipment.cs)
- [ModeDEquipment_StarterKit.cs](file://ModeD/ModeDEquipment_StarterKit.cs)
- [ModeDGlobalLoot.cs](file://ModeD/ModeDGlobalLoot.cs)
- [ModeD.cs](file://ModeD/ModeD.cs)
- [ModeDInteractables.cs](file://ModeD/ModeDInteractables.cs)
- [ModeDRuntimeModule.cs](file://ModeD/ModeDRuntimeModule.cs)
- [Config.cs](file://Config/Config.cs)
</cite>

## 目录
1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [详细组件分析](#详细组件分析)
6. [依赖关系分析](#依赖关系分析)
7. [性能与平衡性](#性能与平衡性)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)
10. [附录：配置与扩展](#附录：配置与扩展)

## 简介
Mode D（白手起家）是 BossRush 的“独立敌池 + 随机装备”挑战模式。玩家以“裸体+船票”入场，系统发放随机开局装备，随后通过击杀敌人获取更好的掉落。该模式采用独立的小怪池与Boss池、全局掉落池、波次管理与难度递增机制，提供独特的游戏循环与策略规划空间。

## 项目结构
Mode D 由多个职责清晰的模块组成：
- 模式核心：状态管理、启动/结束、物品池与敌人池初始化
- 装备系统：开局包生成、敌人配装、配件填充、弹药匹配
- 全局掉落：全物品池构建与按品质抽取
- 波次管理：分波生成、Boss/小怪配比、存活检测与完成结算
- 交互组件：路牌选项注入、“冲下一波”按钮
- 运行时模块：生命周期钩子与完整性自检
- 配置系统：每波敌人数、概率模型等可调参数

```mermaid
graph TB
A["模式核心<br/>ModeD.cs"] --> B["装备系统<br/>ModeDEquipment.cs / StarterKit"]
A --> C["全局掉落<br/>ModeDGlobalLoot.cs"]
A --> D["波次管理<br/>ModeD.cs"]
A --> E["交互组件<br/>ModeDInteractables.cs"]
A --> F["运行时模块<br/>ModeDRuntimeModule.cs"]
A --> G["配置系统<br/>Config.cs"]
```

图表来源
- [ModeD.cs:126-227](file://ModeD/ModeD.cs#L126-L227)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)
- [ModeDInteractables.cs:118-194](file://ModeD/ModeDInteractables.cs#L118-L194)
- [ModeDRuntimeModule.cs:12-30](file://ModeD/ModeDRuntimeModule.cs#L12-L30)
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)

章节来源
- [ModeD.cs:126-227](file://ModeD/ModeD.cs#L126-L227)
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)

## 核心组件
- 模式核心（ModeD.cs）
  - 检测“裸体”条件、启动/结束模式、初始化物品池与敌人池、预构建全局掉落池、设置路牌为 Mode D 模式
- 装备系统（ModeDEquipment.cs / ModeDEquipment_StarterKit.cs）
  - 开局装备包：武器必给并优先低品质，弹药匹配，护甲/头盔各50%概率，近战40%，医疗品3格，图腾/面具各30%，背包40%
  - 敌人配装：根据血量与波次计算品质等级，清空或保留特定类型敌人的原始近战配置，确保掉落物数量与质量
  - 配件池：按槽位有限随机抽样安装，避免大量 Instantiate/Destroy
- 全局掉落（ModeDGlobalLoot.cs）
  - 预热与缓存全物品池，按品质分桶；支持历史/非历史两种品质分布；皇冠权重降低
- 波次管理（ModeD.cs）
  - 第1-5波全小怪，6-10波1个Boss+小怪，11-15波2个Boss+小怪，16+波全Boss
  - 分帧生成、安全刷点、存活检测、结案计数、波次完成触发
  - 数值强化：每波约3%属性提升，统一伤害倍率为1
- 交互组件（ModeDInteractables.cs）
  - 注入“冲下一波”到路牌，运行时隐藏/显示；清理BossRush箱子
- 运行时模块（ModeDRuntimeModule.cs）
  - 每帧调用完整性检查，保障状态一致
- 配置（Config.cs）
  - modeDEnemiesPerWave 控制每波敌人数（1-10），useLegacyBossLootProbabilities 控制掉落概率模型

章节来源
- [ModeD.cs:126-227](file://ModeD/ModeD.cs#L126-L227)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)
- [ModeDInteractables.cs:118-194](file://ModeD/ModeDInteractables.cs#L118-L194)
- [ModeDRuntimeModule.cs:12-30](file://ModeD/ModeDRuntimeModule.cs#L12-L30)
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)

## 架构总览
Mode D 的核心流程围绕“启动→开局包→波次循环→完成结算”展开，配合全局掉落池与敌人配装形成资源获取闭环。

```mermaid
sequenceDiagram
participant P as "玩家"
participant M as "模式核心<br/>ModeD.cs"
participant E as "装备系统<br/>StarterKit/Equipment"
participant W as "波次管理<br/>Waves"
participant L as "全局掉落<br/>GlobalLoot"
participant I as "交互组件<br/>Interactables"
P->>M : 进入竞技场/尝试启动
M->>M : 检测裸体条件
M->>M : StartModeD()
M->>E : GivePlayerStarterKit()
M->>L : EnsureModeDGlobalItemPool()
M->>I : SetupSignForModeD()
P->>I : 点击“冲下一波”
I->>W : ModeDStartNextWave()
W->>W : 计算Boss/小怪配比
W->>W : SpawnModeDWaveEnemies()
W-->>P : 显示横幅/生成敌人
P->>W : 击杀敌人
W->>W : TryResolveModeDWaveComplete()
W-->>M : OnModeDWaveComplete()
M-->>P : 提示完成波次/继续下一波
```

图表来源
- [ModeD.cs:139-195](file://ModeD/ModeD.cs#L139-L195)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeDInteractables.cs:68-100](file://ModeD/ModeDInteractables.cs#L68-L100)
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)

## 详细组件分析

### 模式核心（ModeD.cs）
- 裸体检测：仅允许携带船票，其他为空
- 启动流程：清理残留状态、读取配置、初始化物品池/敌人池、预构建全局掉落池、发放开局包、抽取变异词条、设置路牌
- 结束流程：保存完成波次数、清理状态与词条、提示结果

```mermaid
flowchart TD
S["开始"] --> N["检测裸体条件"]
N --> |满足| T["TryStartModeD()"]
N --> |不满足| X["退出"]
T --> I["InitializeModeDItemPools()"]
I --> J["InitializeModeDEnemyPools()"]
J --> K["EnsureModeDGlobalItemPool()"]
K --> L["GivePlayerStarterKit()"]
L --> M["SetupSignForModeD()"]
M --> R["等待路牌触发下一波"]
```

图表来源
- [ModeD.cs:131-195](file://ModeD/ModeD.cs#L131-L195)

章节来源
- [ModeD.cs:131-195](file://ModeD/ModeD.cs#L131-L195)

### 装备系统与开局包（ModeDEquipment.cs / ModeDEquipment_StarterKit.cs）
- 开局包规则：
  - 武器：必给，优先低品质（1-3级），配件随机概率安装
  - 弹药：必给，按武器口径匹配并填满弹夹
  - 护甲/头盔：各50%概率
  - 近战：40%概率
  - 医疗品：必给3格，过滤 Healing Tag
  - 图腾/面具：各30%概率
  - 背包：40%概率
- 敌人配装：
  - 根据波次与血量计算品质等级
  - 对近战/宠物型敌人保留原始近战配置，仅追加掉落
  - 其他敌人清空后重新配装，确保有可用武器与掉落物

```mermaid
classDiagram
class ModBehaviour {
+GivePlayerStarterKit()
+EquipEnemyForModeD(enemy, waveIndex, health, isBoss)
+GetRandomItemByQuality(pool, minQ, maxQ)
+TryFillSlotWithRandomAccessory(weapon, slot)
}
class ItemPool {
+modeDWeaponPool
+modeDArmortPool
+modeDHelmetPool
+modeDAmmoPool
+modeDMedicalPool
+modeDMeleePool
+modeDTotemPool
+modeDMaskPool
+modeDBackpackPool
}
ModBehaviour --> ItemPool : "使用"
```

图表来源
- [ModeDEquipment.cs:53-88](file://ModeD/ModeDEquipment.cs#L53-L88)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)

章节来源
- [ModeDEquipment.cs:53-88](file://ModeD/ModeDEquipment.cs#L53-L88)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)

### 全局掉落池（ModeDGlobalLoot.cs）
- 预热与节流：避免 TagsData 未就绪时频繁重试
- 构建流程：遍历所有标签，排除黑名单与不应掉落项，按品质分桶
- 抽取逻辑：支持历史/非历史两种品质分布；皇冠权重降低；失败回退

```mermaid
flowchart TD
A["EnsureModeDGlobalItemPool()"] --> B{"TagsData就绪?"}
B --> |否| R["稍后重试"]
B --> |是| C["收集可掉落标签"]
C --> D["搜索物品并去重"]
D --> E["按品质分桶"]
E --> F{"池非空?"}
F --> |是| G["标记初始化完成"]
F --> |否| R
```

图表来源
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)

章节来源
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)

### 波次管理系统（ModeD.cs）
- 波次规则：
  - 1-5波：全小怪
  - 6-10波：1个Boss+小怪
  - 11-15波：2个Boss+小怪
  - 16+波：全Boss
- 小怪池：只收不显示名字、敌对阵营、非商人 / 宠物 / 载具的官方 preset；`isBoss` 的官方 Boss（如同样不显示名字的 `Cname_Boss_Red/Blue`）和运行时克隆（实例 ID 为负，含改过名、不带 "(Clone)" 的天空岛小兵、遗种崽、冠军杖卫等）一律不收。第 1–2 波只刷血量最低的那批，混进 Boss 会让前两波直接出 Boss（2026-10-17 玩家反馈）。按名字缓存 preset 时同名优先官方资源，避免遗种崽克隆顶替官方狼。
- 生成流程：
  - 计算Boss/小怪数量，准备安全刷点，分帧逐个生成
  - 注册死亡事件，追踪当前波敌人列表
  - 结案计数：成功或失败均计入，防止卡波
- 难度控制：
  - 每波约3%属性提升
  - 统一伤害倍率为1，避免高倍率Boss过强
  - 前期Boss过滤：6-10波排除强力Boss

```mermaid
sequenceDiagram
participant W as "波次管理"
participant S as "生成器"
participant H as "存活检测"
participant U as "用户界面"
W->>W : ModeDStartNextWave()
W->>W : 计算Boss/小怪配比
W->>S : SpawnModeDWaveEnemies()
S->>U : 显示横幅
S-->>W : 分帧生成敌人
W->>H : 监听死亡事件
H-->>W : 敌人死亡
W->>W : TryResolveModeDWaveComplete()
W-->>U : 提示完成/下一波
```

图表来源
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)
- [ModeD.cs:185-334](file://ModeD/ModeD.cs#L238)
- [ModeD.cs:659-681](file://ModeD/ModeD.cs#L238)

章节来源
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)
- [ModeD.cs:185-334](file://ModeD/ModeD.cs#L238)
- [ModeD.cs:659-681](file://ModeD/ModeD.cs#L238)

### 交互组件（ModeDInteractables.cs）
- 注入“冲下一波”到路牌，运行时隐藏/显示
- 清理BossRush箱子（全部/仅空箱）
- 防抖：本地标志防止帧内重复触发

章节来源
- [ModeDInteractables.cs:68-100](file://ModeD/ModeDInteractables.cs#L68-L100)
- [ModeDInteractables.cs:118-194](file://ModeD/ModeDInteractables.cs#L118-L194)

### 运行时模块（ModeDRuntimeModule.cs）
- 每帧调用完整性检查，保障状态一致与异常恢复

章节来源
- [ModeDRuntimeModule.cs:12-30](file://ModeD/ModeDRuntimeModule.cs#L12-L30)

## 依赖关系分析
- 模式核心依赖装备系统、全局掉落、波次管理、交互组件与配置
- 装备系统依赖物品池与配件池，依赖全局掉落进行掉落物生成
- 波次管理依赖通用生成核心与AI仇恨设置，依赖存活检测与UI反馈
- 交互组件依赖路牌与BossRush箱子工具
- 配置系统提供难度与节奏调节键

```mermaid
graph LR
Core["模式核心"] --> Equip["装备系统"]
Core --> Global["全局掉落"]
Core --> Waves["波次管理"]
Core --> Inter["交互组件"]
Core --> Config["配置系统"]
Equip --> Global
Waves --> Inter
```

图表来源
- [ModeD.cs:126-227](file://ModeD/ModeD.cs#L126-L227)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeD.cs:45-138](file://ModeD/ModeD.cs#L238)
- [ModeDInteractables.cs:118-194](file://ModeD/ModeDInteractables.cs#L118-L194)
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)

章节来源
- [ModeD.cs:126-227](file://ModeD/ModeD.cs#L126-L227)
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)

## 性能与平衡性
- 性能优化
  - 分帧生成敌人，避免低端机帧尖刺
  - 复用 List 与向量缓存，减少分配与GC
  - 配件安装采用有限随机抽样，避免全池洗牌
  - 全局掉落池预热与节流，避免 TagsData 未就绪时的频繁重试
- 平衡性设计
  - 每波约3%属性提升，平滑难度曲线
  - 统一伤害倍率为1，避免高倍率Boss过强
  - 前期Boss过滤，保护新手体验
  - 皇冠权重降低，避免稀有掉落过度集中
- 玩家体验优化
  - 开局包保证基本战斗能力（武器+弹药+医疗）
  - 敌人配装确保掉落物数量与质量
  - 路牌交互清晰，支持手动开波与清理箱子

章节来源
- [ModeD.cs:185-334](file://ModeD/ModeD.cs#L238)
- [ModeDEquipment.cs:412-459](file://ModeD/ModeDEquipment.cs#L412-L459)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeD.cs:692-781](file://ModeD/ModeD.cs#L238)

## 故障排查指南
- 常见问题
  - 波次无法开始：检查上一波是否仍有敌人生成未完成（结案计数）
  - 开局包缺失：确认物品池与配件池已初始化
  - 全局掉落池为空：检查 TagsData 是否就绪，查看日志中的重试记录
  - 敌人无掉落：确认敌人配装流程是否执行，检查库存是否为空
- 调试建议
  - 启用详细日志，关注“[ModeD]”前缀
  - 检查波次索引与预期敌人数是否一致
  - 验证配置项是否正确加载（如 modeDEnemiesPerWave）

章节来源
- [ModeD.cs:57-65](file://ModeD/ModeD.cs#L238)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeDEquipment.cs:469-623](file://ModeD/ModeDEquipment.cs#L469-L623)

## 结论
Mode D 通过独立敌池、随机装备与全局掉落池，构建了“从零开始、逐步变强”的挑战循环。其波次管理与难度递增机制保证了长期游玩的可持续性，而丰富的配置项与性能优化则提升了可玩性与稳定性。对于希望体验高风险高回报、策略规划与资源管理的玩家，Mode D 提供了独特且富有深度的玩法。

## 敌对性与退出清理

官方小怪 preset 可能属于中立阵营。Mode D 在把角色加入本波登记表前必须设置并回读 runtime team，
确认其确实对玩家敌对；AI target 只能决定追踪目标，不能替代伤害与敌对判定。修正失败的角色直接
销毁，不进入波次计数。结束模式会注销敌人恢复、禁掉落并销毁已登记实体；即使模式 active 标记已
提前清除，重复结束仍执行残留清理。

## 附录：配置与扩展
- 关键配置项
  - modeDEnemiesPerWave：每波敌人数（1-10），默认3
  - useLegacyBossLootProbabilities：是否使用历史掉落概率模型
  - bossStatMultiplier：Boss全局数值倍率（影响整体难度）
  - milestoneRestBonusSeconds：每5波额外休息时间（秒）
- 自定义扩展方法
  - 调整开局包概率：修改 StarterKit 中的随机判断阈值
  - 扩展敌人池：在 InitializeModeDEnemyPools 中添加过滤规则
  - 自定义掉落池：在 GlobalLoot 中增加标签或黑名单
  - 波次规则定制：修改 GetModeDWaveBossCount 的区间逻辑
- 最佳实践
  - 保持开局包基础能力，避免玩家过早陷入困境
  - 控制前期Boss强度，保护新手体验
  - 使用分帧生成与缓存优化，确保低端设备流畅运行

章节来源
- [Config.cs:55-56](file://Config/Config.cs#L55-L56)
- [ModeDEquipment_StarterKit.cs:44-116](file://ModeD/ModeDEquipment_StarterKit.cs#L44-L116)
- [ModeD.cs:580-799](file://ModeD/ModeD.cs#L580-L799)
- [ModeDGlobalLoot.cs:64-208](file://ModeD/ModeDGlobalLoot.cs#L64-L208)
- [ModeD.cs:155-177](file://ModeD/ModeD.cs#L238)

## 2026-09-18 征程契约的近战开局工具

`ModeD/ModeDEquipment_StarterKit.cs` 保留原随机配装。仅 `modeDActive` 且征程活动契约含近战击杀目标时，保证调用原 `GiveRandomMeleeWeapon`；无需另建物品池或装备管线。无契约/待交付沿用原 40% 分支，E/F 共用整备不受该保证影响。判据位于 `CampaignObjectiveTracker.NeedsMeleeStarterKit`，开局发装早于追踪武装，所以读取当前契约，不依赖 `IsArmed`。门控由 `CampaignFlowGuard` 钉住，契约判据由 `CampaignPlayability` 执行。局内可正常拾取和穿戴装备，第二章不是全程裸装挑战。

2026-09-22 审计修复（COMPAT，CR-2026-09-22-049）：`ModeDRuntimeModule` 持有生成代次，开局、结束、切图和销毁都会失效旧请求。分帧刷怪队列在每次取共享队列项前验证 owner；单敌生成、成功/失败结案与自动下一波也持有同一代次，因此重开后同号波次不会接收旧任务。沿用既有自动休整 unscaled 计时。`ModeDAsyncOwnerGuard` 与 `AuditModeLifecycle` 验证接线和跨局同号隔离（L1/L2）；实际切图时序待 L3。

2026-09-25 模块解耦（COMPAT）：[ModeDItemPool.cs](file://ModeD/ModeDItemPool.cs) 与配装、StarterKit、GlobalLoot partial 持有 D/E/F 共用的发装池、物化计划、品质分桶和全局掉落缓存；装配时绑定既有 Boss 候选目录、Legacy 配置、征程近战工具判据和丧尸候选排除判据。后两项仍在原随机分支位置求值。[ModeDRuntimeModule.cs](file://ModeD/ModeDRuntimeModule.cs) 持有 D 波次状态、敌人列表与协程句柄，敌池扫描、预设选择、自动下一波、路牌、刷怪、结算与启停主体均进入同一模块。裸装及玩家背包检查由 [ModeEntryInventory.cs](file://Utilities/ModeEntryInventory.cs) 承接；[ModeD.cs](file://ModeD/ModeD.cs) 保留跨模式入场协调与兼容桥。`CaptureValidity` 直接读取模块状态，D 与 Arena 的完整性计时仍沿用原共享时钟和调度槽位。隔离正式编译、Mode D 守卫与全量 69 项执行回归通过；波次结案回归直接链接生产模块，覆盖迟到任务、生成未结案、活敌及重复完成门，真实游戏仍待验收。

2026-10-06 二次深审：地图选择费用查询也统一在注册未就绪／查询异常时回退 BossRushItemIds.BossRushTicket，和裸体准入使用同一发布常量；不再使用原版模板 868。

2026-10-13 联机事务复核（COMPAT / WIRE+，L1/L2）：实际入口仍要求裸装，完整 starter 成功落地后才认可个人参与；发装失败回收本次新物，部分回收失败保留原对象欠账，只在原资产重试。同场景重复进入尚未结束的共享 run 不失效其刷怪代次；迟获准可参与当前未结案波次，已完成波次奖励不会补给后来者。房主死亡仅结束自己的个人资格，原参赛者仍存活时共享世界继续。个人 Boss 成就和波次奖励用冻结资产收据，房主也走该归属路径。`ArenaCoop`、`AuditModeLifecycle`、`ModeDEntryOwnership` 执行生产事务与边界；F3 验收先保管真实原装备和整个物品树，再走 `TryStartModeD`，最后原物恢复，避免裸装前提错误造成假失败。
