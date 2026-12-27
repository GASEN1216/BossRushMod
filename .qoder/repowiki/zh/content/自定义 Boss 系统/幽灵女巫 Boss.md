# 幽灵女巫 Boss

## 2026-10-08 当前实现补记（COMPAT）

第六章冠军已改为 `Integration/SandstormChampion/` 的独立沙暴控制器；下文所述「冠军使用女巫技能／死亡 owner」仅为历史实现。普通女巫行为不随本次改动变化，旧兼容分支保留。

## 2026-10-06 预设恢复（COMPAT）

女巫注册以当前敌人预设目录是否含条目为准，取消静态「曾注册」标志的提前返回，覆盖宿主 / 预设池重建。基础预设只缓存仍有效的成功结果；首次请求早于资源加载或缓存对象已销毁时，下次实际召唤重新查找，不再将失败锁定整场。查询仍只在召唤 / 托管准备入口执行，没有新增每帧轮询。

`WavesArenaPresetWeight` 执行三个 Boss 的完整注册方法与女巫查找方法，覆盖目录重建、迟到资源、Unity 销毁缓存及有效缓存复用；Resources / 目录是宿主替身。隔离副本恢复静态提前返回或绕过 Unity 销毁空值语义均转红，不能以此代替实际地图出场验证。

当前 Mod 女巫入口是标准波次、通用刷怪、Mode G 托管生成及征程召唤石。仓库代码中没有女巫敲钟入口；玩家所说的敲钟个案需要地图 / 钟的身份确认，不能将上述恢复修复当成其已验证根因。

2026-09-22 战斗与特效审计修复（COMPAT）：诅咒的 WalkSpeed / RunSpeed 修饰器显式使用 `PercentageAdd`，每层按原配置的 30% 基础速度减速。镰刀普通攻击只由官方 `Health.Hurt` 判定一次附加概率，流汗视觉回调只观察已存在的 Buff；领域 tick 标记 `isFromBuffOrEffect`，不能被直接命中词缀重复消费。决定招式的残影预警和持续领域边界使用 Critical 视觉通道，特效降档不移除危险提示或切换伤害招式。

池化特效归还时解除旧控制器登记，新借用者取得 owner，旧控制器清理只处理仍属于自己的对象。Billboard 使用独立 XY 网格，地面投影仍保留 XZ 网格。执行回归涵盖真实 Stat 的 1 / 2 / 3 层减速、单次概率、跨 owner 借还与领域归因；几何和绘制接线由源码核对，实际画面与帧耗待 owner 实机确认。下方历史快照中的双重 Buff 兜底、共享地面网格做 Billboard 等描述不再适用。

<cite>
**本文引用的文件**
- [PhantomWitchBoss.cs](file://Integration/PhantomWitch/PhantomWitchBoss.cs)
- [PhantomWitchAbilityController.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs)
- [PhantomWitchConfig.cs](file://Integration/PhantomWitch/PhantomWitchConfig.cs)
- [PhantomWitchScytheWeaponConfig.cs](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs)
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs)
- [PhantomWitchAbilityController_StealthAndAttacks.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs)
- [PhantomWitchAbilityController_Minions.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs)
- [PhantomWitchAbilityController_MovementAndDamage.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs)
- [PhantomWitchBossCurseRealmRuntime.cs](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs)
- [PhantomWitchScytheAction.cs](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs)
</cite>

## 目录
1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [详细组件分析](#详细组件分析)
6. [依赖关系分析](#依赖关系分析)
7. [性能考量](#性能考量)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)
10. [附录](#附录)

## 简介
本文件为“幽灵女巫”Boss 的完整技术文档，聚焦以下主题：隐身机制、诅咒领域、召唤系统、镰刀武器系统、相位转换、潜行攻击、生存与伤害减免、范围攻击、AI 行为模式、技能组合、特效系统，以及应对策略与性能优化建议。内容基于仓库中 PhantomWitch 模块的实现进行梳理与可视化说明，帮助策划、程序与测试人员快速掌握该 Boss 的设计与运行方式。

## 项目结构
幽灵女巫相关代码集中在 Integration/PhantomWitch 目录下，采用“主控制器 + 能力控制器（分部分文件）+ 配置 + 武器配置 + 领域运行时 + 动作”的分层组织方式：
- 生成与生命周期：PhantomWitchBoss.cs
- AI 状态机与战术包调度：PhantomWitchAbilityController.cs 及其多个 partial 文件
- 数值与阶段参数：PhantomWitchConfig.cs
- 武器装配与属性：PhantomWitchScytheWeaponConfig.cs
- Boss 诅咒领域运行时：PhantomWitchBossCurseRealmRuntime.cs
- 玩家右键技能（诅咒领域）：PhantomWitchScytheAction.cs

```mermaid
graph TB
A["PhantomWitchBoss<br/>生成/生命周期"] --> B["PhantomWitchAbilityController<br/>AI/阶段/战术包"]
B --> C["PhantomWitchAbilityController_*<br/>移动/伤害/隐身/攻击/随从"]
B --> D["PhantomWitchBossCurseRealmRuntime<br/>Boss领域运行时"]
E["PhantomWitchScytheAction<br/>玩家右键领域"] --> F["PhantomWitchCurseRealmRuntime<br/>玩家领域运行时"]
B --> G["PhantomWitchConfig<br/>阶段/技能/特效参数"]
A --> H["PhantomWitchScytheWeaponConfig<br/>武器装配/Stats"]
```

图表来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:19-103](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L19-L103)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:19-88](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L19-L88)
- [PhantomWitchAbilityController_MovementAndDamage.cs:74-131](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L74-L131)
- [PhantomWitchAbilityController_Minions.cs:19-83](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L19-L83)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)

章节来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchConfig.cs:60-185](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L185)

## 核心组件
- 生成与生命周期管理：负责查找基础预设、创建角色、装备武器、设置血条、订阅死亡事件、清理资源等。
- 能力控制器：维护当前阶段、战术包序列、AI 暂停/恢复、传送、隐身、范围伤害、召唤随从、阶段切换、领域控制、统计与看门狗。
- 配置中心：定义阶段阈值、技能参数、特效配色、Buff ID、战术包序列等。
- 武器装配：为 Boss 装配专属大镰，注入 Stats、元素、诅咒 Buff、本地化与渲染修复。
- 领域运行时：Boss 与玩家的诅咒领域分别由独立运行时处理，周期伤害并施加诅咒 Buff。
- 玩家右键技能：在脚下生成领域，持续期间周期性伤害与叠加诅咒。

章节来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchConfig.cs:60-185](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L185)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)

## 架构总览
幽灵女巫以“生成器 + 能力控制器”为核心，能力控制器通过“战术包调度器”驱动不同阶段的技能组合；阶段切换时执行传送、清领域、播放过渡特效并重启循环。诅咒领域由独立运行时对象承载，按区间对范围内敌人造成伤害并叠加诅咒 Buff。玩家右键技能同样生成独立领域，与 Boss 共享同一套视觉与伤害逻辑。

```mermaid
sequenceDiagram
participant M as "ModBehaviour"
participant B as "PhantomWitchBoss"
participant C as "PhantomWitchAbilityController"
participant R as "领域运行时"
participant W as "武器装配"
M->>B : 生成幽灵女巫
B->>W : 装配大镰(Stats/元素/Buff)
B->>C : 初始化能力控制器
C->>C : 启动 AttackLoop(战术包调度)
C->>R : 触发 Boss 诅咒领域(前摇→承诺→伤害循环)
Note over C,R : 阶段切换时清除活跃领域并重启循环
```

图表来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:19-103](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L19-L103)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)

## 详细组件分析

### 生成与生命周期（PhantomWitchBoss）
- 生成流程：查找基础预设 → 异步创建角色 → 设置名称/血条/缩放 → 应用全局倍率 → 装备武器 → 创建能力控制器 → 激活角色 → 显示血条 → 设置仇恨 → 登记回收锚点 → 订阅死亡事件 → 出场特效 → 记录掉落追踪。
- 失败回滚：捕获异常后释放资产引用、清理预设、移除波次列表、销毁实例。
- 死亡回调：播放死亡特效、通知能力控制器、清理追踪与预设。

```mermaid
flowchart TD
Start(["开始生成"]) --> FindPreset["查找基础预设"]
FindPreset --> |成功| CreateChar["异步创建角色"]
FindPreset --> |失败| NotifyFail["通知生成失败"]
CreateChar --> Setup["设置名称/血条/缩放/倍率"]
Setup --> Equip["装配大镰"]
Equip --> Controller["创建能力控制器并初始化"]
Controller --> Activate["激活角色/显示血条/设置仇恨"]
Activate --> Effects["出场特效/记录掉落"]
Effects --> End(["完成"])
NotifyFail --> End
```

图表来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchBoss.cs:381-514](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L381-L514)

章节来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchBoss.cs:381-514](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L381-L514)

### 能力控制器与阶段系统（PhantomWitchAbilityController）
- 阶段枚举：Phase1/Phase2/Phase3/Transitioning/Dead。
- 战术包序列：每阶段有固定包序列，如 Phase1 包含侧翼压力、中距挽歌、幽灵轨迹观察等；Phase2/Phase3 引入诅咒陷阱、残局召唤、撤退等。
- 阶段切换：暂停 AI、清除活跃领域、传送至目标附近、播放过渡特效、更新环境气息、重置包索引、恢复 AI 并重启循环。
- 目标解析：优先从 AI 搜索目标获取有效战斗目标，否则回退到主玩家。

```mermaid
classDiagram
class PhantomWitchAbilityController {
+CurrentPhase : PhantomWitchPhase
-bossCharacter : CharacterMainControl
-aiController : BossAIController
-currentPackageIndex : int
+Initialize(character, anchorPosition) void
-BeginPhaseTransition(nextPhase) void
-RunPhaseTransition() IEnumerator
-ExecuteTelegraphedCurseRealm(radiusScale, durationScale) IEnumerator
-ClearActiveBossCurseRealm(reason) void
+OnBossDeath() void
+OnPlayerDeath() void
}
```

图表来源
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:19-103](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L19-L103)

章节来源
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:19-103](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L19-L103)

### 隐身机制与潜行攻击
- 隐身模式：TrueStealthTransition（完全隐藏）、SemiStealthWindup（半隐前摇，降低透明度并附加效果）、Visible（可见）。
- 实现要点：缓存渲染器与材质块，切换时统一修改 alpha；支持检测是否可调制 alpha，不可用时降级为可见；进入/退出隐身均上报遥测。
- 潜行攻击：跟踪传送打击在播报期持续刷新标记位置，最终瞬移至标记处并立即执行镰刀横扫；横扫前会强制播放攻击动画并调整朝向。

```mermaid
flowchart TD
Enter["进入隐身模式"] --> Mode{"模式类型"}
Mode --> |TrueStealthTransition| HideAll["禁用所有渲染器"]
Mode --> |SemiStealthWindup| AlphaDown["降低透明度并附加半隐效果"]
Mode --> |Visible| Restore["恢复原状"]
HideAll --> Attack["潜行攻击准备"]
AlphaDown --> Attack
Attack --> Teleport["跟踪标记→瞬移"]
Teleport --> Sweep["立即镰刀横扫"]
Sweep --> Resume["恢复可见/继续AI"]
```

图表来源
- [PhantomWitchAbilityController_StealthAndAttacks.cs:19-88](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L19-L88)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:271-343](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L271-L343)
- [PhantomWitchAbilityController_MovementAndDamage.cs:514-574](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L514-L574)

章节来源
- [PhantomWitchAbilityController_StealthAndAttacks.cs:19-88](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L19-L88)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:271-343](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L271-L343)
- [PhantomWitchAbilityController_MovementAndDamage.cs:514-574](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L514-L574)

### 传送与位移
- 传送过程：短暂无敌、隐藏、移动到目标位、取消无敌、播放进出场特效；若目标位与当前位置几乎一致则跳过主体移动避免“原地卡住”。
- 目标选择：围绕目标随机角度与距离采样 NavMesh，失败时尝试目标后方或靠近目标的回退点；全部失败时使用锚点或最近可行点。
- 面向目标：计算水平方向并平滑对齐，避免频繁旋转。

```mermaid
sequenceDiagram
participant C as "能力控制器"
participant T as "目标"
C->>C : PauseAI()
C->>C : SetStealthMode(TrueStealthTransition)
C->>C : TeleportTo(targetPos)
C->>T : FaceTarget()
C->>C : ResumeAI(T)
```

图表来源
- [PhantomWitchAbilityController_MovementAndDamage.cs:74-131](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L74-L131)
- [PhantomWitchAbilityController_MovementAndDamage.cs:196-273](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L196-L273)
- [PhantomWitchAbilityController_MovementAndDamage.cs:337-367](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L337-L367)

章节来源
- [PhantomWitchAbilityController_MovementAndDamage.cs:74-131](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L74-L131)
- [PhantomWitchAbilityController_MovementAndDamage.cs:196-273](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L196-L273)
- [PhantomWitchAbilityController_MovementAndDamage.cs:337-367](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L337-L367)

### 诅咒领域（Boss 与玩家）
- Boss 领域：前摇播报圈→承诺生成独立运行时→按区间对范围内敌人造成幽能伤害并叠加诅咒 Buff；阶段切换或 Boss 死亡时强制清除。
- 玩家领域：右键技能在地面生成领域，持续期间周期性伤害与叠加诅咒；视觉多层叠加（地面染色、黑烟、冲击波、符文环、五芒星、光晕、上升粒子等），并根据性能档位自适应细节。
- 伤害过滤：使用层掩码与接收者去重，仅对敌方单位生效，避免自伤与重复伤害。

```mermaid
flowchart TD
Start(["领域启动"]) --> Warn["播报圈(半径/时长)"]
Warn --> Commit{"承诺生成?"}
Commit --> |是| Runtime["创建领域运行时"]
Commit --> |否| Abort["取消并恢复可见"]
Runtime --> Tick{"时间到?"}
Tick --> |是| Damage["范围伤害+诅咒Buff"]
Tick --> |否| Wait["等待下一周期"]
Damage --> Tick
Wait --> Tick
Runtime --> End{"持续时间结束?"}
End --> |是| Destroy["销毁领域"]
End --> |否| Wait
```

图表来源
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:105-171](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L105-L171)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)

章节来源
- [PhantomWitchAbilityController_PhaseAndLifecycle.cs:105-171](file://Integration/PhantomWitch/PhantomWitchAbilityController_PhaseAndLifecycle.cs#L105-L171)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)

### 召唤系统（随从）
- 职责分工：Sustain（治疗型）与 Harass（骚扰型）两种角色，成对生成于 Boss 左右两侧。
- 生成流程：计算偏移位置→采样 NavMesh→播放生成特效→异步创建随从→设置队伍/血量/血条→配置 AI→加入存活列表。
- 死亡处理：监听任意实体死亡，若为随从则从列表移除并上报遥测；Phase3 首次随从被击杀时记录关键节点。

```mermaid
sequenceDiagram
participant C as "能力控制器"
participant P as "随从预设"
participant M as "随从实例"
C->>P : 获取缓存预设
P-->>C : 返回预设
C->>M : 异步创建随从
M-->>C : 返回实例
C->>M : 设置队伍/血量/血条/AI
C->>C : 加入存活列表
```

图表来源
- [PhantomWitchAbilityController_Minions.cs:19-83](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L19-L83)
- [PhantomWitchAbilityController_Minions.cs:126-141](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L126-L141)
- [PhantomWitchAbilityController_Minions.cs:143-174](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L143-L174)

章节来源
- [PhantomWitchAbilityController_Minions.cs:19-83](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L19-L83)
- [PhantomWitchAbilityController_Minions.cs:126-141](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L126-L141)
- [PhantomWitchAbilityController_Minions.cs:143-174](file://Integration/PhantomWitch/PhantomWitchAbilityController_Minions.cs#L143-L174)

### 镰刀武器系统
- 装配流程：优先正式镰刀 TypeID，缺失时回退断界戟占位；注入近战 Stats（伤害、攻速、范围、穿透、暴击等）、Ghost 元素、诅咒 Buff 绑定、标签与本地化；修复运动模糊与 Shader/Layer。
- 实战影响：Boss 近战攻击附带 Ghost 元素与诅咒 Buff 概率触发；横扫与重斩根据 Boss 缩放调整视觉范围但保持判定范围稳定。

章节来源
- [PhantomWitchBoss.cs:414-514](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L414-L514)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)
- [PhantomWitchScytheWeaponConfig.cs:196-231](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L196-L231)
- [PhantomWitchScytheWeaponConfig.cs:468-550](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L468-L550)

### 范围攻击与伤害处理
- 扇形/圆形范围：横扫与重斩使用扇形判定（半径、半角、前向偏移），结合 Boss 朝向与目标方向计算攻击前向；命中后构造 DamageInfo 并调用 Hurt，同时可选施加诅咒 Buff。
- 领域伤害：按区间对球体范围内敌人造成伤害与叠加诅咒，使用层掩码与接收者去重，确保仅对敌方生效。
- 伤害减免与生存：Boss 在传送期间短暂无敌；领域伤害与近战伤害均通过标准伤害系统处理，受游戏内护甲/抗性影响；Boss 血量由配置设定并在生成时设置。

章节来源
- [PhantomWitchAbilityController_MovementAndDamage.cs:369-489](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs#L369-L489)
- [PhantomWitchBossCurseRealmRuntime.cs:89-162](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L89-L162)
- [PhantomWitchBoss.cs:381-412](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L381-L412)

### AI 行为模式与技能组合
- 战术包调度：每阶段有固定包序列，按间隔轮播；Phase1 侧重游走与中距压制，Phase2 增加诅咒陷阱与双发中距，Phase3 强调残局召唤与撤退。
- 技能组合：闪现贴身 + 诅咒范围技 + 镰刀重斩 + 二阶段召唤；Phase3 更倾向短距漂移压力与最后站立召唤。
- 看门狗：防止协程被 Unity 静默中断导致 Boss 卡死；当攻击循环长时间未推进时触发恢复逻辑。

章节来源
- [PhantomWitchConfig.cs:282-303](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L282-L303)
- [PhantomWitchAbilityController.cs:205-219](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L205-L219)
- [PhantomWitchAbilityController.cs:102-113](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L102-L113)

### 特效系统
- 颜色体系：紫罗兰/银灰/血玫/幽灵呼吸等多色系，用于传送环、诅咒领域、横扫弧、重斩、召唤阵、阶段过渡、伤害命中等。
- 领域视觉：多层叠加（地面染色、黑烟、冲击波、符文环、五芒星、光晕、上升粒子、轨道火花），并按性能档位自适应段数与发射率。
- 半隐效果：半隐前摇时附加临时效果，增强施法前摇的可读性。

章节来源
- [PhantomWitchConfig.cs:186-271](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L186-L271)
- [PhantomWitchScytheAction.cs:369-471](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L369-L471)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:74-81](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L74-L81)

## 依赖关系分析
- 生成依赖：PhantomWitchBoss 依赖预设查找、物品工厂、场景管理器与 ModBehaviour 的全局服务。
- 能力依赖：能力控制器依赖 AI 控制器、环境气息组件、资产管理器、配置中心与伤害系统。
- 领域依赖：Boss 与玩家领域均依赖伤害接收者层掩码、Buff 系统与视觉构建工具。
- 武器依赖：武器装配依赖 StatCollection、ItemAgent、本地化与渲染修复工具。

```mermaid
graph LR
Boss["PhantomWitchBoss"] --> Ctrl["PhantomWitchAbilityController"]
Ctrl --> Config["PhantomWitchConfig"]
Ctrl --> Realm["PhantomWitchBossCurseRealmRuntime"]
PlayerSkill["PhantomWitchScytheAction"] --> RealmPlayer["PhantomWitchCurseRealmRuntime"]
Boss --> Weapon["PhantomWitchScytheWeaponConfig"]
```

图表来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchConfig.cs:60-185](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L185)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)

章节来源
- [PhantomWitchBoss.cs:140-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L140-L340)
- [PhantomWitchAbilityController.cs:221-250](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L221-L250)
- [PhantomWitchConfig.cs:60-185](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L185)
- [PhantomWitchBossCurseRealmRuntime.cs:28-87](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L28-L87)
- [PhantomWitchScytheAction.cs:59-117](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L59-L117)
- [PhantomWitchScytheWeaponConfig.cs:109-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L109-L171)

## 性能考量
- 分帧与缓冲：生成与武器装配过程中多次 await UniTask.Yield 以降低出场尖峰；技能协程使用 WaitForSeconds 复用常量减少分配。
- 静态缓存：预设、随从预设、特效材质/网格等静态缓存，场景切换时集中清理。
- 碰撞与重叠：使用 OverlapSphereNonAlloc 与静态缓冲区减少 GC；接收者去重避免重复伤害。
- 视觉细节自适应：领域与特效按性能档位调整段数与粒子数量，最小档关闭噪声与光源。
- 隐身渲染优化：缓存渲染器与材质块，批量修改 alpha，避免逐帧反射查找。

章节来源
- [PhantomWitchBoss.cs:183-258](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L183-L258)
- [PhantomWitchAbilityController.cs:31-43](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L31-L43)
- [PhantomWitchBossCurseRealmRuntime.cs:9-11](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L9-L11)
- [PhantomWitchScytheAction.cs:395-419](file://Integration/PhantomWitch/PhantomWitchScytheAction.cs#L395-L419)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:90-120](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L90-L120)

## 故障排查指南
- 生成失败：检查基础预设是否存在、物品资源是否加载、异常日志中的错误堆栈；确认 ModBehaviour 的全局服务可用。
- 武器装配失败：确认 TypeID 与基础名匹配、StatCollection 字典失效是否执行、本地化键是否注入。
- 领域不生效：检查层掩码、接收者是否为敌方、Buff 是否可用、视觉创建是否成功；关注阶段切换时的强制清除。
- 隐身异常：确认 alpha 支持检测、渲染器缓存是否有效、半隐效果是否创建；必要时降级为可见。
- AI 卡死：查看看门狗日志，确认 AttackLoop 是否推进；必要时重启循环或恢复 AI。

章节来源
- [PhantomWitchBoss.cs:319-379](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L319-L379)
- [PhantomWitchScytheWeaponConfig.cs:166-171](file://Integration/PhantomWitch/PhantomWitchScytheWeaponConfig.cs#L166-L171)
- [PhantomWitchBossCurseRealmRuntime.cs:164-182](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs#L164-L182)
- [PhantomWitchAbilityController_StealthAndAttacks.cs:60-66](file://Integration/PhantomWitch/PhantomWitchAbilityController_StealthAndAttacks.cs#L60-L66)
- [PhantomWitchAbilityController.cs:102-113](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs#L102-L113)

## 结论
幽灵女巫以“三阶段战术包调度 + 隐身/传送 + 诅咒领域 + 召唤随从”的组合形成高机动、强压制的 Boss 体验。其实现注重性能与稳定性：分帧生成、静态缓存、非分配碰撞、视觉自适应与看门狗保护。玩家应对时应重点关注领域预警、隐身前摇与传送落点，合理规避范围伤害并利用阶段间隙输出。

## 附录
- 阶段阈值与包间隔：Phase2/Phase3 血量阈值与包间隔在配置中定义，便于调参与平衡。
- 诅咒 Buff：共享 Buff ID 与层数限制，确保多来源叠加可控。
- 武器 Stats：攻速、范围、穿透、暴击等数值位于武器配置，便于后续平衡调整。

## 2026-09-23 特效系统修复

- 材质：原先首选的 `Legacy Shaders/Particles/Additive` 等着色器在游戏里不存在，全部改走共享工厂 `Common/Effects/BossRushFxMaterials.cs`（URP `Particles/Unlit` 透明变体；线与面片 Alpha，星尘 / 魂焰核心 / 闪光 Additive）。上色写 `_BaseColor`，不写废弃的 `_Color`。
- 粒子尺寸：不再用 `startSizeMultiplier`（两常数随机模式下它只改上限，把烟与星尘拉到 2 m 的紫雾团），显式 `MinMaxCurve`；守卫 `PhantomWitchScytheSwingParticleProfileGuard` 禁止目录内再出现该写法。
- `Circle` 发射器统一放平；诅咒领域预警外圈固定在判定半径、中心填充按蓄力长满、最后闪一下；横扫与怨灵拖斩出手前有扇形预警（守卫 `PhantomWitchVfxReadabilityGuard`）。判定半径与时序未改。
- 灯光强度与范围收敛，特效按粒子寿命淡出后再回收；瞬移标记给借来的霜之哀伤冰焰改色走 MaterialPropertyBlock，不再污染共享材质。
- 待 owner 定：横扫刀光视觉半径仍是判定的 2 倍（旧要求，守卫钉着）；怨灵拖斩刀光按蓄力起点锁方向、判定却跟随玩家。详情：本地 `docs/reports/testing/2026-09-23-UI与特效审美-看图清单.md`。

## 2026-09-27 出招与破绽调整

- 出招从固定轮播改为「阶段战术包袋」：`DrawNextPackageIndex` 在当前阶段序列里随机抽、不连出同一招，抽空重装；每招出现次数仍按 `Phase*Packages`。换阶段 `ResetPackageBag`。
- 主力招式补收招硬直：追踪瞬移斩 `TrackedStrikeRecovery` 0.4 s、安魂弧 `RequiemArcRecovery` 0.35 s、亡魂两段斩 `WraithTrailRecovery` 0.5 s。
- 三阶段「残喘突袭」不再与侧翼压制同码：瞬移斩后接 `ExecuteLastBreathCleave`（`HeavyScytheSlash*`：0.6 s 扇形预警、3.6 m / 65°、30 伤、0.7 s 硬直）。
- 删去从未调用的诅咒范围技与领域传送/蓄力常量；亡魂两段斩、诅咒领域、重斩起手播放 `NewWeaponSfx.SoulSummon`。
- 技能伤害与诅咒领域每跳伤害乘 `ResolveSkillDamageScale()`，冠军之影的决战倍率由此生效。诅咒领域仍不吃翻滚豁免（持续地面区域）。

## 2026-10-07 图鉴死亡采集

官方先调用女巫的实例死亡回调，再派发全局 `Health.OnDead`；实例回调会销毁并清空普通女巫的 runtime preset。女巫现于清理前向图鉴提供 owner 确认的稳定身份，冠军之影使用自己的既有 key。两个图鉴入口共用原有归属与实例去重，不改变死亡掉落、波次或能力清理顺序，也不增加扫描。执行回归覆盖实际清理顺序、一击、重复全局事件和第三方 preset 改名；游戏内表现仍待验收。

女巫 Legacy 生成的 clone 实例名现与托管 G/H 一致为 `PhantomWitch_Preset`。既有清理依 nameKey 或此实例名识别所有权，冠军之影改变 nameKey 和第三方改名后仍能释放自己的副本，不误删原版共享 preset。


## 2026-10-08 噬魂挽歌名称与装备配置接线（COMPAT）

`phantomscyth_melee_item` 对应玩家反馈中的内部名；当前实际资源包中的 TypeID 为 500044，raw 名为 `PhantomScythe_Melee_Item`，正式显示名为「噬魂挽歌 / Soulreaper's Requiem」。它是幽灵女巫的正常专属近战掉落，现码额外掉落概率 50%，竞技场奖励箱由 defer owner 转交。单凭名称漏出不能认定坏档或非法物品。

此前该武器只登记 ItemFactory 与实例恢复入口，但资源包实际走 EquipmentFactory，导致首次元数据查询可早于完整配置；本地化又只依赖配置末段，统一启动/语言刷新不会重新注入。现在 `EquipmentConfiguratorBootstrap` 登记其专属配置器并按 TypeID 过滤；共享 `PhantomWitchScytheLocalization` 挂进扩展本地化入口，配置器在模型/数值操作前先注入实际 raw key。保留 Item_500044、旧名字和 prefab 名，补大小写/反馈拼写别名，不改 TypeID、存档和资源身份。

真实本地化、统一注入入口与配置入口顺序由 `tests/fixtures/PhantomScytheLocalization` 执行回归；Unity 物品/资源和其他组件为宿主替身，真实 UI、战斗与旧存档仍需实机验收。

## 2026-10-13 联机接线（COMPAT / WIRE+）

女巫在房主选择全房间最近存活玩家；Mode F 准备期拒绝任意房间玩家作为直接攻击目标。客户端只同步原生 AI 上的显隐、阶段与纯特效，不挂自定义战斗控制器或再扣一次角色生命。

实现：[PhantomWitchAbilityController.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController.cs)、[BossRushCoopFxRuntimeModule.cs](file://Integration/Coop/BossRushCoopFxRuntimeModule.cs)。`ModeFPreparationSpawnGuard` 已随全玩家判据更新并实际负向验证（L2）；网络与游戏进程表现待 L3。
## 2026-10-13 联机密集受击查询（COMPAT / WIRE+）

女巫范围技能与 Boss 咒域通过 `PhantomWitchAbilityController.QueryDamageReceivers` 查询世界接收体，32 个初始槽位满时增长，超过常规缓冲时完整查询，避免 16 人多碰撞器或密集 AI 截断后排目标。每个控制器/咒域持有自己的缓冲和去重集合，敌对过滤、伤害、诅咒与招式规则保留；客户端咒域不再次结算世界伤害。

实现：[PhantomWitchAbilityController_MovementAndDamage.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_MovementAndDamage.cs)、[PhantomWitchBossCurseRealmRuntime.cs](file://Integration/PhantomWitch/PhantomWitchBossCurseRealmRuntime.cs)。`DragonKingCoopWorld` 额外执行生产女巫查询与咒域伤害，覆盖 16 人每人多碰撞器、一次诅咒、敌对过滤、极端满载与客端权威（L2）；真实阵营互打、墙体和 PhysX 仍需 L3。

本人镰刀领域的真实 `DealRealmDamage` 查询已从固定 32 改按需增容，保留缓冲最多 1024 后用完整 OverlapSphere，不截断目标；按本人 caster 归属，不加世界房主门，原队伍/角色/距离/伤害/诅咒过滤保留。个人代理的 `AuditCombatSeptember` Realm 111 条生产断言及饱和/fallback 副本负向通过；实际物理、网络伤害及帧耗仍待 L3。

世界女巫首次 Initialize 即冻结实体归属；真实 cone、Boss 诅咒领域与 minion 异步续作检查原 caster/boss 的 HasEntityAuthority。Stop 不把旧镜像或旧房间首领变成离线世界 owner，晚到随从在实际创建与认领之间失去归属时销毁。个人镰刀领域继续按本人 caster 归属，未增加世界房主门。四首领工厂的原 room/role lease 与实体 helper 分别有生产执行边界用例；原版物理、同步到达及帧耗仍须 L3。

## 2026-12-22 招牌打法（只对玩家）

实现在 [PhantomWitchAbilityController_Signature.cs](file://Integration/PhantomWitch/PhantomWitchAbilityController_Signature.cs)，演出在 [WitchSignatureFx.cs](file://Integration/BossSignature/WitchSignatureFx.cs)。本节数值覆盖上面几节里的旧值。

共用件在 `Integration/BossSignature/`：[BossSignatureRules.cs](file://Integration/BossSignature/BossSignatureRules.cs)（纯判据，夹具 `BestiaryRules` 直接编译）、[BossSignatureStrike.cs](file://Integration/BossSignature/BossSignatureStrike.cs)（落刀口）、[BossSignatureFx.cs](file://Integration/BossSignature/BossSignatureFx.cs)（火、烟、裂纹、笔刷冲击圈与「眼里朱砂光」预告）。

- 新招和新伤害只对主角本人用；鸭王杯、阵营战里和别的 Boss 互打时一律走旧数值、旧顺序。血量、护甲、抗性不动。
- 重招原始伤害 52：6 级头甲、40 血，竞技场每下 10.4（4 下），岚潮后地图版 ×2（2 下），地图版技能上限因此从旧值抬到 28。
- 必杀不看护甲、难度、抗性，约 12 秒一次，放完停 1.5 秒，不在画面里不放，不能打断，翻滚能穿。
- 判定几何与画面共用同一份函数，改半径或角度只改 `BossSignatureRules`。
- 对玩家时招式范围 ×1.16、起手 ×0.85；主要镰斩 52、连段快刀 36；攻击间隔一 / 二 / 三阶段 1.0 / 0.7 / 0.9 秒。
- 瞬移斩后接一刀快的，二阶段起再接一刀重的（有意拉开快慢）。
- 回旋镰：掷出 9 米、悬停 0.28 秒、沿弧线飞回手里，去回各算一次命中；飞行期间手里的镰刀隐藏，回手、换阶段、被打断都要还回来。
- 必杀「谢幕」（二阶段起）：三个身影围住玩家，跟 1 秒、锁 0.6 秒，三道 5.5 米 / 76° 的扇形一起落下，最多算一次，扣七成血。
- 影子由 `BossFxMirror` 照真身现身后的网格画，统一放在 `Character` 层：官方会把视野外的敌人挪到不渲染的层，照抄层号影子会跟着消失；真身站在玩家背后时也由影子补上。
