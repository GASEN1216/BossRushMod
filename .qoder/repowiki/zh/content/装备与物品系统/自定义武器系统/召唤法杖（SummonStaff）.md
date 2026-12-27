# 召唤法杖（SummonStaff）

## 2026-09-20 慢加载与离手取消（COMPAT）

`TotalActionDuration` 的 1.2 秒只结束施法动作，不再撤销尚未完成的角色创建。异步请求仍按代数、当前主角、生命、手持和场景检查后才接纳实体；新施法、非正常中断、销毁或停用会撤销旧请求。

手持变化由管理器立即调用 `CancelPendingSummons`，因此离手后在异步完成前迅速拿回，也不能复活旧请求。NPC 的手持事件不影响主玩家。迟到实体仍在原 `SpawnAlliesAsync` 拒绝分支销毁，数量/生命/伤害/冷却不变。`ManualEquipmentRecovery` 覆盖慢请求、动作收势、换走再拿回、死亡、切图、停用与销毁；尚无真实帧耗采样。


## 2026-09-19 首次施法准备（COMPAT）

`SummonStaffManager` 仅在主玩家实际手持法杖时启动两阶段协程：下一帧查找并缓存官方召唤 preset，再下一帧准备共享环形精灵和粒子材质。各阶段重新验证主角、生命与手持状态；离手、停用、切图、销毁时取消未完成任务，事件按命名方法成对退订。未拿在手中的背包/仓库法杖不预热。

右键动作只消费 `cachedPreset`，准备完成前不放行，避免首次右键回调扫描全部 preset。三只召唤物之间使用 `UniTask.NextFrame` 确保分到不同帧；异步生成后还要复查仍持有法杖，换武器时销毁迟到的新实体。未改数量、生命、伤害与存活时间。官方 CreateCharacterAsync 内部的单次实例化耗时需实机采样，离线守卫不能证明无卡顿。

<cite>
**本文引用的文件**
- [SummonStaffManager.cs](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs)
- [SummonStaffAction.cs](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs)
- [SummonStaffConfig.cs](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs)
- [SummonStaffWeaponConfig.cs](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs)
- [EquipmentFactory.cs](file://Integration/EquipmentFactory.cs)
- [ModBehaviour.cs](file://ModBehaviour.cs)
- [summon-staff.md](file://wiki-site/docs/en/equipment/summon-staff.md)
</cite>

> **2026-09-18 变更（以代码为准，下文正文是 2026-08 快照）**
> 五把新武器的**装备判定**统一改走 `NewWeaponEquipState`（事件驱动缓存，查询 O(1)）：
> `IsHoldingViperDagger` / `IsHoldingSummonStaff` / `IsEquippingEnergyShield` / `IsEquippingThunderRing`
> 四份实现已删除，不再在 `Health.OnHurt` 回调里遍历 `CharacterItem.Slots`。
> 五个 `XxxWeaponConfig` 只声明差异项 `Spec`，配置流程收敛到 `NewWeaponConfiguratorCore`
> （`ConfigureStats` / `ConfigureMeleeAgent` / `ConfigureTags` / `InjectLocalization` 四段模板已删）。
> 生命周期（初始化 / 过图 / 加载后配置 / 销毁清理）从 `partial ModBehaviour` 移到
> `NewWeaponRuntime`，`NewWeaponBootstrap.cs` 只剩四个一行转发。
> 新增文件：`Integration/NewWeapons/Common/NewWeaponEquipState.cs`、`NewWeaponConfiguratorCore.cs`、`NewWeaponRuntime.cs`。
>
> 本武器专有（**定位重做**）：原实现与 `FrostmourneAction` 是同一件事——同一个 `Cname_Zombie` 预设、
> 同一套阵营与 AI 设置、同样召在脚边，差别只有数量 3<5、血量 80<100、冷却 12>10，
> 品质 5 的它被品质 6 的霜之哀伤完全覆盖。现在两者错开：
> - 霜之哀伤 = 5 只**常驻**亡灵贴身护卫（无时限）；
> - 召唤法杖 = 3 只**可投放**的短命灵魂：在 `CurrentAimDirection` 前方
>   `SummonStaffConfig.PlacementDistance(6f)` 处召出（撞墙自动缩短、找不到地面退回脚边），
>   存活 `SummonLifetime` 由 15 秒改为 **12 秒**（与 12 秒冷却对齐），
>   **消散或阵亡时**原地触发**灵魂爆裂**：`SoulBurstDamage(45)` / `SoulBurstRadius(3m)` /
>   `ElementTypes.ghost` / `canHurtSelf=false`。
> 爆裂只在 `SummonStaffAllyLifetime.Update` 里触发，**不订阅 `Health.OnDead`**——
> 在死亡派发栈里调官方 `CreateExplosion` 会覆写它的命中缓冲（CR-2026-09-17-015）。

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
10. [附录：战术与高级配置](#附录：战术与高级配置)

## 简介
召唤法杖是一件近战武器，自身伤害偏弱，但右键技能「灵魂召唤」可在瞄准方向前方生成若干短命友军协助战斗。该实现通过装备能力管理器监听输入、在动作中异步生成并配置单位、为每个单位附加生命周期组件到期销毁，并通过预设名匹配复用游戏内角色模板。

## 项目结构
召唤法杖相关代码集中在 NewWeapons/SummonStaff 目录下，包含管理器、动作、配置与武器装配器；同时依赖通用装备工厂进行资源加载与本地化注入。

```mermaid
graph TB
A["SummonStaffManager<br/>输入检测与能力调度"] --> B["SummonStaffAction<br/>生成与配置召唤物"]
B --> C["SummonStaffConfig<br/>参数常量数量/时长/血量等"]
A --> D["SummonStaffWeaponConfig<br/>近战属性/标签/本地化注入"]
D --> E["EquipmentFactory<br/>模型绑定与资源管理"]
B --> F["ModBehaviour<br/>预设查找/清理辅助"]
```

**图表来源**
- [SummonStaffManager.cs:17-84](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L17-L84)
- [SummonStaffAction.cs:20-91](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L20-L91)
- [SummonStaffConfig.cs:13-89](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L13-L89)
- [SummonStaffWeaponConfig.cs:23-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L23-L88)
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

**章节来源**
- [SummonStaffManager.cs:17-84](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L17-L84)
- [SummonStaffAction.cs:20-91](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L20-L91)
- [SummonStaffConfig.cs:13-89](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L13-L89)
- [SummonStaffWeaponConfig.cs:23-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L23-L88)
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

## 核心组件
- 管理器（SummonStaffManager）：负责右键输入检测、持有判定、冷却控制、原生 ADS 抑制与场景切换时的缓存重置。
- 动作（SummonStaffAction）：执行「灵魂召唤」的完整流程，包括预设查找、位置计算、异步生成、AI 初始化、生命值设置、生命周期挂载与 UI 反馈。
- 配置（SummonStaffConfig）：定义物品信息、近战属性、召唤数量、半径、血量、持续时间、预设名等常量。
- 武器装配器（SummonStaffWeaponConfig）：在装备工厂加载后为法杖注入近战 Stats、Melee 组件、标签与本地化文本。
- 装备工厂（EquipmentFactory）：提供 AssetBundle 加载、模型绑定与缓存机制，支撑武器装配。
- 运行时桥接（ModBehaviour）：提供预设查找、清理与工具方法，供召唤逻辑复用。

**章节来源**
- [SummonStaffManager.cs:17-84](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L17-L84)
- [SummonStaffAction.cs:20-91](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L20-L91)
- [SummonStaffConfig.cs:13-89](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L13-L89)
- [SummonStaffWeaponConfig.cs:23-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L23-L88)
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

## 架构总览
下图展示了从输入到召唤完成的关键调用链路与数据流。

```mermaid
sequenceDiagram
participant P as "玩家"
participant M as "SummonStaffManager"
participant A as "SummonStaffAction"
participant C as "SummonStaffConfig"
participant F as "EquipmentFactory"
participant MB as "ModBehaviour"
P->>M : 按下右键(ADS)
M->>M : 检查是否持有召唤法杖/输入允许
M->>A : TryExecuteAbility()
A->>C : 读取配置(数量/半径/时长/血量/预设名)
A->>MB : 查找 CharacterRandomPreset(nameKey=预设名)
MB-->>A : 返回预设或空
A->>A : 计算环形生成位置并落点
A->>F : 使用预设异步创建角色
F-->>A : 返回 CharacterMainControl
A->>A : 设置队伍/血量/AI/生命周期
A-->>P : 显示气泡提示
```

**图表来源**
- [SummonStaffManager.cs:92-112](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L92-L112)
- [SummonStaffAction.cs:102-196](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L102-L196)
- [SummonStaffConfig.cs:49-79](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L49-L79)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

## 详细组件分析

### 管理器：SummonStaffManager
- 职责
  - 每帧检测右键输入，屏蔽原版 ADS 动画干扰。
  - 校验当前是否持有召唤法杖、是否允许输入、是否在冷却中。
  - 将能力执行委托给 SummonStaffAction。
- 关键点
  - 持有判定通过近战武器槽或手持物品槽的类型 ID 匹配。
  - 输入合法性检查包含时间缩放、光标锁定、UI 遮挡等。
  - 场景切换时重置预设缓存，避免跨场景引用失效。

```mermaid
flowchart TD
Start(["Update/LateUpdate"]) --> CheckRun["检查运行环境"]
CheckRun --> AdsSuppression["抑制原版ADS(如需要)"]
AdsSuppression --> InputCheck{"是否允许输入?"}
InputCheck --> |否| End
InputCheck --> |是| HoldCheck{"是否持有召唤法杖?"}
HoldCheck --> |否| End
HoldCheck --> Cooldown{"冷却中?"}
Cooldown --> |是| End
Cooldown --> |否| Execute["触发能力执行"]
Execute --> End
```

**图表来源**
- [SummonStaffManager.cs:31-112](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L31-L112)
- [SummonStaffManager.cs:133-183](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L133-L183)

**章节来源**
- [SummonStaffManager.cs:31-112](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L31-L112)
- [SummonStaffManager.cs:133-183](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L133-L183)

### 动作：SummonStaffAction
- 职责
  - 执行「灵魂召唤」：查找预设、计算生成位、异步生成单位、配置 AI、设置血量、挂载生命周期、显示提示。
- 关键点
  - 预设查找基于 nameKey 精确匹配，结果缓存以避免重复扫描。
  - 生成位置以瞄准方向前方 6 米为中心（`PlacementDistance`；撞墙就缩短，找不到地面退回玩家脚下），按均分角度分布在 2.2 米半径处，并进行地面吸附。
  - 通过 ModBehaviour 提供的工具方法进行安全清理与兼容处理。
  - 使用请求 ID 防止并发/重入导致的竞态问题。

```mermaid
sequenceDiagram
participant A as "SummonStaffAction"
participant P as "CharacterRandomPreset"
participant U as "Unity/场景"
participant L as "生命周期组件"
A->>A : FindPreset() (nameKey匹配)
A->>U : 计算环形偏移并射线落点
A->>P : CreateCharacterAsync(位置,朝向,场景)
P-->>A : 返回角色实例
A->>A : 设置队伍/血量/AI
A->>L : 添加并初始化(持续时长)
A-->>A : 记录已召唤列表/计数
A-->>A : 显示气泡提示
```

**图表来源**
- [SummonStaffAction.cs:102-196](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L102-L196)
- [SummonStaffAction.cs:209-237](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L209-L237)
- [SummonStaffAction.cs:239-281](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L239-L281)
- [SummonStaffAction.cs:283-318](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L283-L318)

**章节来源**
- [SummonStaffAction.cs:102-196](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L102-L196)
- [SummonStaffAction.cs:209-237](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L209-L237)
- [SummonStaffAction.cs:239-281](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L239-L281)
- [SummonStaffAction.cs:283-318](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L283-L318)

### 配置：SummonStaffConfig
- 内容
  - 物品基础信息：类型ID、名称、描述、品质、标签、图标。
  - 右键技能参数：冷却、启动耐力消耗、每秒耐力消耗。
  - 近战属性：伤害、攻速、范围、暴击率/倍率、穿透、耐力消耗、攻击耗时、流血概率、移速加成、格挡子弹比例。
  - 召唤参数：数量、半径、血量、存活时长、预设名、技能总持续时间。
  - 音效与日志前缀。

```mermaid
classDiagram
class SummonStaffConfig {
+int ItemTypeId
+string DisplayNameCN
+string DisplayNameEN
+string DescriptionCN
+string DescriptionEN
+int ItemQuality
+string[] ItemTags
+string IconAssetName
+float CooldownTime
+float StartupStaminaCost
+float StaminaDrainPerSecond
+const float Damage
+const float AttackSpeed
+const float AttackRange
+const float CritRate
+const float CritDamageFactor
+const float ArmorPiercing
+const float StaminaCost
+const float DealDamageTime
+const float BleedChance
+const float MoveSpeedMultiplier
+const float BlockBullet
+const int SummonCount
+const float SummonRadius
+const float SummonHealth
+const float SummonLifetime
+const string SummonPresetName
+const float TotalActionDuration
+string StartSFX
+string LoopSFX
+string EndSFX
+string LogPrefix
}
```

**图表来源**
- [SummonStaffConfig.cs:13-89](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L13-L89)

**章节来源**
- [SummonStaffConfig.cs:13-89](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L13-L89)

### 武器装配：SummonStaffWeaponConfig
- 职责
  - 在装备工厂加载资源后，为目标 Prefab 注入近战 Stats、Melee 组件、标签与本地化文本。
- 关键点
  - 通过字典批量写入 Stats，区分显示项与非显示项。
  - 动态添加/配置 Melee 组件，并尝试设置声音键。
  - 绑定模型与物品，确保展示一致。
  - 注入本地化名称与描述。

```mermaid
flowchart TD
Entry["TryConfigure(item, baseName)"] --> Match{"是否匹配召唤法杖?"}
Match --> |否| Exit
Match --> |是| Stats["写入近战Stats(含显示标记)"]
Stats --> Agent["配置ItemAgent_MeleeWeapon"]
Agent --> Setting["配置ItemSetting_MeleeWeapon"]
Setting --> Tags["添加Weapon/MeleeWeapon/Special等标签"]
Tags --> Bind["绑定模型与物品"]
Bind --> Local["注入本地化名称/描述"]
Local --> Done["完成"]
```

**图表来源**
- [SummonStaffWeaponConfig.cs:52-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L52-L88)
- [SummonStaffWeaponConfig.cs:90-193](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L90-L193)

**章节来源**
- [SummonStaffWeaponConfig.cs:52-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L52-L88)
- [SummonStaffWeaponConfig.cs:90-193](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L90-L193)

### 装备工厂：EquipmentFactory
- 职责
  - 自动扫描并加载 Assets/Equipment 下的 AssetBundle，维护模型/Buff/子弹缓存，支持手动加载与查询。
- 对召唤法杖的意义
  - 为武器装配提供模型绑定与资源管理能力，确保法杖外观与交互正确。

**章节来源**
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)

## 依赖关系分析
- 管理器依赖动作与配置，动作依赖配置与运行时工具（ModBehaviour），装配器依赖装备工厂。
- 预设查找通过 nameKey 精确匹配，避免误用其他单位模板。
- 所有外部调用均包含异常保护与最佳努力回退，提升鲁棒性。

```mermaid
graph LR
Manager["SummonStaffManager"] --> Action["SummonStaffAction"]
Action --> Config["SummonStaffConfig"]
Action --> Mod["ModBehaviour"]
WeaponCfg["SummonStaffWeaponConfig"] --> Factory["EquipmentFactory"]
Manager --> WeaponCfg
```

**图表来源**
- [SummonStaffManager.cs:17-84](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L17-L84)
- [SummonStaffAction.cs:20-91](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L20-L91)
- [SummonStaffWeaponConfig.cs:23-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L23-L88)
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

**章节来源**
- [SummonStaffManager.cs:17-84](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L17-L84)
- [SummonStaffAction.cs:20-91](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L20-L91)
- [SummonStaffWeaponConfig.cs:23-88](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L23-L88)
- [EquipmentFactory.cs:132-200](file://Integration/EquipmentFactory.cs#L132-L200)
- [ModBehaviour.cs:1035-1090](file://ModBehaviour.cs#L1035-L1090)

## 性能考量
- 预设缓存：首次查找后缓存 CharacterRandomPreset，减少后续扫描开销。
- 异步生成：使用异步任务逐只生成，并在每只之间让出一帧，避免卡顿。
- 对象生命周期：为每个召唤物附加独立生命周期组件，到期自动销毁，避免内存泄漏。
- 列表清理：定期清理死亡或无效的召唤物引用，保持 summonedAllies 列表精简。
- 输入与状态检查：多重重入与场景一致性校验，避免无效操作与资源浪费。
- 建议优化
  - 可考虑引入对象池复用召唤物实例，降低频繁 Instantiate/Destroy 的分配压力。
  - 将地面吸附与碰撞层采样频率适当降低或在热路径中缓存层掩码。
  - 在大规模敌人场景中，限制同屏召唤上限或根据性能档位动态调整数量。

[本节为通用性能讨论，不直接分析具体文件]

## 故障排查指南
- 无法触发右键技能
  - 检查是否持有召唤法杖（近战槽或手持槽）。
  - 检查输入是否被 UI 遮挡、时间缩放是否为 0、光标是否解锁。
  - 确认技能冷却是否仍在计时。
- 未生成召唤物
  - 确认预设 nameKey 是否存在且可匹配。
  - 查看预设查找是否失败或场景索引不一致导致中断。
  - 检查生成位置是否有效（地面射线命中）。
- 召唤物不消失或残留
  - 确认生命周期组件是否正确挂载与初始化。
  - 场景切换时是否调用了缓存重置与全部清理接口。
- 性能掉帧
  - 观察是否在同一帧内大量生成。
  - 评估是否需要降低召唤数量或启用对象池。

**章节来源**
- [SummonStaffManager.cs:92-112](file://Integration/NewWeapons/SummonStaff/SummonStaffManager.cs#L92-L112)
- [SummonStaffAction.cs:102-196](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L102-L196)
- [SummonStaffAction.cs:209-237](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L209-L237)
- [SummonStaffAction.cs:320-359](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs#L320-L359)

## 结论
召唤法杖以“低个人输出、高召唤压场”为核心设计，通过管理器与动作解耦输入与生成流程，借助配置集中管理数值与行为，配合装备工厂完成资源装配。整体实现简洁稳健，具备良好扩展性与容错能力。未来可通过对象池、动态难度适配与更丰富的 AI 行为进一步释放其战术潜力。

[本节为总结性内容，不直接分析具体文件]

## 附录：战术与高级配置
- 战术指导
  - 利用 3 个召唤物分散 Boss 仇恨，创造安全的输出窗口。
  - 在僵尸模式或多敌场景中发挥最大价值，吸引火力并拖延关键技能。
  - 冷却与寿命都是 12 秒：到期消散并触发灵魂爆裂之后立即续投，节奏是「投放 → 吸火力 → 爆裂 → 再投放」。
- 高级配置技巧
  - 调整 SummonCount、SummonLifetime、SummonHealth 以平衡强度与性能。
  - 修改 SummonRadius 以改变站位密度，避免拥挤或过散。
  - 更换 SummonPresetName 以切换不同兵种外观与基础行为（需确保预设存在）。
  - 微调近战属性（Damage、AttackSpeed、AttackRange 等）以契合不同玩法风格。
- 获取说明
  - 获取途径：大兴兴（`Cname_XING`）额外掉落 20%（原版地图同样生效），或叮当的小店好感 5 级限量购买；未来更新计划加入获取路径。

**章节来源**
- [summon-staff.md:1-38](file://wiki-site/docs/en/equipment/summon-staff.md#L1-L38)
- [SummonStaffConfig.cs:49-79](file://Integration/NewWeapons/SummonStaff/SummonStaffConfig.cs#L49-L79)
- [SummonStaffWeaponConfig.cs:28-47](file://Integration/NewWeapons/SummonStaff/SummonStaffWeaponConfig.cs#L28-L47)

## 2026-10-13 联机接线（COMPAT / WIRE+）

施法请求由实际玩家认证，房主执行原异步召唤并登记 AI；每个主人独立计算冷却、召唤上限和随从归属。客户端收到独立数量投影，不本地复制 AI。请求重发按唯一 ID 去重，完成后仍检查房间、场景、主人和手持状态。原手持预热与逐帧生成约束保留。

实现：[SummonStaffAction.cs](file://Integration/NewWeapons/SummonStaff/SummonStaffAction.cs)、[BossRushCoopContentRuntimeModule.cs](file://Integration/Coop/BossRushCoopContentRuntimeModule.cs)。`EquipmentManualFindingsGuard` 更新 UniTask 签名并完成隔离破坏分帧语句的反向验证；属于 L2，不能证明网络和实机召唤（L3）。

请求、数量回复、个人冷却与生成后的随从归属都绑定创建时的资产身份。相同角色对象切槽后，旧 await 续作失效，旧请求不重发，数量立即清空；房主清理旧槽随从且不以伤害触发爆裂。`CoopContent` 直接执行生产协议与归属方法，覆盖 16 位玩家、重复输入、错槽回复、独立冷却与异步主人检查（L2）。

2026-10-15 补充：召唤输入、数量与异步 owner 冻结实际原生旅行 `SceneToken`。实际 Core 尚未绑定房主代次时暂停世界消费，完成后只消费当前 token 的事实；异步续作传入开始时捕获的 token，不在 await 后重读新值冒充同一次施法。已完成召唤的 ACK 仍可在绑定窗口确认原请求。单机入口保持原流程；新增场景时序由真实生产方法的 L2 回归覆盖，L3 仍需当前候选实测。


2026-10-15 Claude PC-03/04（COMPAT，L1/L2）：联机模块不再清空武器全局静态召唤表。单机 OnSceneLoaded 早返；同实际 MultiSceneCore、room 与 SceneToken 的 Additive 加载保留全部网络召唤和未完成施法，真实换图仅销毁本模块登记的实体/施法。请求返回是否成功排队，ACK 带房主准入结果；未发或被拒绝时提示并返还冷却。退款在真实基类 OnStop 分配冷却后生效，旧结果不能退款后来一次施法，切槽取消原回调。房主冷却保留 0.5 秒到达抖动容差，拒绝结果仍逐请求冻结去重。TryGetSummonOwner 只读原 summonOwners 表，联机再核当前 owner/body/asset/token，客端镜像不能归功；单机只认当前 Main。CoopContent 执行实际场景/请求/动作与基类方法，工厂、Unity 和传输受控，不证明新 L3。

2026-10-16 关停补充（COMPAT，L2）：`NewWeaponRuntime.CleanupOnDestroy` 调用 `SummonStaffAction.ResetStaticCaches`，清理召唤实体、主人表与预设缓存，再退订 Manager；不恢复单机切图全清。主 Action 的 OnDestroy 递增自己的联机回调代数，`SummonStaffAllyLifetime.OnDestroy` 只关闭该随从的爆裂闸。ModuleOwnerCleanup 与 ManualEquipmentRecovery 执行这些真实方法；前者将 owner 调用退回仅清实体时，守卫与缓存断言同时转红，后者恢复把 Action 字段写进随从组件的旧错误时真实编译失败。原字节恢复后通过；仍不证明 Unity 实机销毁时序。
