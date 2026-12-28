# 自定义 Boss 系统

2026-12-27（COMPAT）龙裔与龙皇共用原有受伤登记表。`BossKillPace.Shape` 在官方扣血与时长计算前复制命中的元素列表并清零正火焰系数，保留其他元素比例。纯火保留零项，防止官方补成物理伤害。零伤害不触发复活或转阶段，后续旧治疗回调也没有正火焰分量可退。

## 2026-10-22 蚀日花冠独立挑战（COMPAT / WIRE+）

[蚀日花冠与残日盾片](蚀日花冠与残日盾片.md) 记录兼容 Boss 池、杰夫官方任务引导及 37 号实验区自然刷新、四瓣部位破坏、三阶段扇区攻击、独立程序化外形与专属图腾奖励。引导任务死亡自动放弃，可回基地重接；专门 runtime owner 保证模式互斥与每趟出击名额；核心可直接攻击，拆瓣形成安全缺口。实现与验收边界见专题，尚无实机画面与碰撞证据。

[岚君与三只岚使](岚君与三只岚使.md) 记录岚潮后三只岚使与岚君的来路、掉落和专属装备。

## 2026-10-21 自定义外观与原版迷雾接线（COMPAT / WIRE+）

原版敌人按 FOW hider → DuckovHider → CharacterMainControl.Hide / Show → CharacterSubVisuals 切换 Character / SpecialCamera 层。自定义龙王 / 龙裔装备和女巫镰刀、焚皇戟的实际 bundle 缺少 CharacterSubVisuals；工厂现在为缺组件的装备 / 近战模型补齐并收集渲染器，实例 SetParent 时沿官方链登记，已有组件保留。枪械 BuildAgent 原本会补组件，继续使用原链。近战渲染准备会重设 Default，因此准备完成后再调用持有者 CharacterModel.SyncHiddenToMainCharacter，恢复当前迷雾层。

女巫结束技能隐身只恢复自己的 Renderer / alpha，不再调用角色 Show 清除战争迷雾 Hidden；观察者为 0 时官方只在边沿发事件，强制 Show 后可能一直暴露。沙暴冠军与召唤物的独立粒子外形在 Build 后接 [ModEntityFogVisibility.cs](file://Utilities/ModEntityFogVisibility.cs)，复用 Boss 现有 hider，保留技能隐身和 AI。离开视野时武器、装备、沙云和光源应与本体一起隐藏；未做游戏渲染采样，不把守卫、隔离回归或编译当作实机通过。

<cite>
**本文引用的文件**
- [BossRushIntegration.cs](file://Integration/BossRushIntegration.cs)
- [DragonDescendantBoss.cs](file://Integration/DragonDescendant/DragonDescendantBoss.cs)
- [DragonKingBoss.cs](file://Integration/DragonKing/DragonKingBoss.cs)
- [PhantomWitchBoss.cs](file://Integration/PhantomWitch/PhantomWitchBoss.cs)
- [DragonDescendantConfig.cs](file://Integration/DragonDescendant/DragonDescendantConfig.cs)
- [DragonKingConfig.cs](file://Integration/DragonKing/DragonKingConfig.cs)
- [PhantomWitchConfig.cs](file://Integration/PhantomWitch/PhantomWitchConfig.cs)
- [LootAndRewards.cs](file://LootAndRewards/LootAndRewards.cs)
- [BossRushEventBus.cs](file://Common/Events/BossRushEventBus.cs)
- [BossRushRuntimeModuleBase.cs](file://Common/Lifecycle/BossRushRuntimeModuleBase.cs)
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
10. [附录：新增 Boss 开发指南与最佳实践](#附录新增-boss-开发指南与最佳实践)

## 简介
本模块为“Boss Rush”模式提供一套可扩展的自定义 Boss 框架，涵盖 Boss 生成、能力系统、阶段转换、掉落与奖励、事件总线与运行时生命周期管理。当前内置三个核心 Boss：龙裔遗族、焚天龙皇、幽灵女巫，分别实现不同的战斗风格与机制。文档面向开发者与高级玩家，既解释整体架构，也给出代码级流程与优化策略，帮助快速理解并扩展新 Boss。

## 项目结构
- 集成层：负责与游戏系统对接（商店注入、本地化、场景加载等）
- Boss 实现层：每个 Boss 一个子目录，包含主控制器、配置、能力控制器、资源管理等
- 通用基础设施：事件总线、运行时模块基类、工具与缓存
- 掉落与奖励：统一的掉落追踪、随机化、通关奖励箱与特殊池
- 模式与地图：Boss 在特定模式/地图中的生成与调度

```mermaid
graph TB
subgraph "集成层"
A["BossRushIntegration<br/>商店/本地化/场景"]
end
subgraph "Boss 实现层"
B1["龙裔遗族<br/>DragonDescendantBoss + Config"]
B2["焚天龙皇<br/>DragonKingBoss + Config"]
B3["幽灵女巫<br/>PhantomWitchBoss + Config"]
end
subgraph "通用基础设施"
C1["BossRushEventBus<br/>事件总线"]
C2["BossRushRuntimeModuleBase<br/>生命周期基类"]
end
subgraph "掉落与奖励"
D["LootAndRewards<br/>掉落追踪/随机化/奖励箱"]
end
A --> B1
A --> B2
A --> B3
B1 --> D
B2 --> D
B3 --> D
B1 --> C1
B2 --> C1
B3 --> C1
B1 --> C2
B2 --> C2
B3 --> C2
```

**图表来源**
- [BossRushIntegration.cs:1-120](file://Integration/BossRushIntegration.cs#L1-L120)
- [DragonDescendantBoss.cs:1-120](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L1-L120)
- [DragonKingBoss.cs:1-120](file://Integration/DragonKing/DragonKingBoss.cs#L1-L120)
- [PhantomWitchBoss.cs:1-120](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L1-L120)
- [LootAndRewards.cs:1-120](file://LootAndRewards/LootAndRewards.cs#L1-L120)
- [BossRushEventBus.cs:1-60](file://Common/Events/BossRushEventBus.cs#L1-L60)
- [BossRushRuntimeModuleBase.cs:1-15](file://Common/Lifecycle/BossRushRuntimeModuleBase.cs#L1-L15)

**章节来源**
- [BossRushIntegration.cs:1-120](file://Integration/BossRushIntegration.cs#L1-L120)
- [LootAndRewards.cs:1-120](file://LootAndRewards/LootAndRewards.cs#L1-L120)

## 核心组件
- 集成与初始化：动态物品注册、商店注入、本地化、场景加载钩子
- Boss 主控制器：统一生成、属性设置、AI 仇恨、血条显示、位置兜底、死亡订阅
- 能力控制器：各 Boss 的技能编排、阶段切换、特效与音效
- 配置中心：血量、伤害倍率、技能参数、掉落概率、名称与本地化键
- 掉落与奖励：Boss 掉落追踪、随机品质、黑名单过滤、通关奖励箱
- 事件总线：低开销类型安全的事件发布/订阅，避免重入问题
- 运行时模块：Awake/Start/Update/LateUpdate/OnDestroy 生命周期钩子

**章节来源**
- [BossRushIntegration.cs:436-492](file://Integration/BossRushIntegration.cs#L436-L492)
- [DragonDescendantBoss.cs:56-235](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L56-L235)
- [DragonKingBoss.cs:206-371](file://Integration/DragonKing/DragonKingBoss.cs#L206-L371)
- [PhantomWitchBoss.cs:137-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L137-L340)
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [BossRushEventBus.cs:18-113](file://Common/Events/BossRushEventBus.cs#L18-L113)
- [BossRushRuntimeModuleBase.cs:3-13](file://Common/Lifecycle/BossRushRuntimeModuleBase.cs#L3-L13)

## 架构总览
Boss 系统采用“主控制器 + 能力控制器 + 配置 + 掉落系统 + 事件总线”的分层设计。主控制器负责实例化、装配、生命周期；能力控制器专注 AI 行为与技能；配置集中管理数值与资源路径；掉落系统统一处理掉落与奖励；事件总线用于跨模块通信。

```mermaid
sequenceDiagram
participant Game as "游戏系统"
participant Int as "集成层"
participant Boss as "Boss 主控制器"
participant Ab as "能力控制器"
participant Loot as "掉落与奖励"
participant Bus as "事件总线"
Game->>Int : 场景加载/商店扫描
Int->>Boss : SpawnXxx(position)
Boss->>Boss : 预设查找/复制/属性设置
Boss->>Ab : Initialize(character, position)
Boss->>Loot : RegisterBossRandomLootTracking(...)
Boss->>Game : 激活角色/请求血条/AI 仇恨
Note over Boss,Ab : 战斗中由 Ab 驱动阶段与技能
Boss-->>Bus : 发布 Boss 相关事件(可选)
Boss->>Loot : OnBossBeforeSpawnLoot(...)
Loot-->>Game : 生成掉落/奖励箱
```

**图表来源**
- [BossRushIntegration.cs:631-774](file://Integration/BossRushIntegration.cs#L631-L774)
- [DragonDescendantBoss.cs:61-235](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L61-L235)
- [DragonKingBoss.cs:206-371](file://Integration/DragonKing/DragonKingBoss.cs#L206-L371)
- [PhantomWitchBoss.cs:137-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L137-L340)
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [BossRushEventBus.cs:60-113](file://Common/Events/BossRushEventBus.cs#L60-L113)

## 详细组件分析

### 龙裔遗族（Dragon Descendant）
- 生成与装配：基于基础预设创建角色，复制预设以显示名称与血条，装备龙头/龙甲与龙息武器，附加能力控制器，订阅死亡事件，记录掉落追踪。
- 能力系统：一阶段射击与火焰效果，二阶段使用原始武器子弹数据发射弹幕，具备复活与狂暴状态，燃烧弹投掷与碰撞击退。
- 阶段转换：血量阈值触发狂暴/复活，调整攻击间隔与伤害倍率。
- 掉落机制：基础掉落数量固定，支持随机化与黑名单过滤。
- 性能优化：预设与物品缓存、反射读取属性失败回退、分帧激活。

```mermaid
flowchart TD
Start(["生成入口"]) --> FindPreset["查找基础预设(带缓存)"]
FindPreset --> CreateChar["异步创建角色"]
CreateChar --> Setup["复制预设/设置血条/属性/全局倍率"]
Setup --> Equip["装备龙头/龙甲/龙息武器"]
Equip --> AddCtrl["添加能力控制器并Initialize"]
AddCtrl --> Track["注册掉落追踪/订阅死亡事件"]
Track --> Activate["激活角色/请求血条/设置AI仇恨"]
Activate --> End(["进入战斗"])
```

**图表来源**
- [DragonDescendantBoss.cs:61-235](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L61-L235)
- [DragonDescendantBoss.cs:262-426](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L262-L426)
- [DragonDescendantBoss.cs:568-676](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L568-L676)

**章节来源**
- [DragonDescendantBoss.cs:61-235](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L61-L235)
- [DragonDescendantBoss.cs:262-426](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L262-L426)
- [DragonDescendantBoss.cs:568-676](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L568-L676)
- [DragonDescendantConfig.cs:13-232](file://Integration/DragonDescendant/DragonDescendantConfig.cs#L13-L232)

### 焚天龙皇（Dragon King）
- 生成与装配：复用基础预设，复制预设，设置血条与属性，应用全局倍率，禁用部分原版 AI，添加能力控制器，订阅死亡与掉落事件，播放 BGM。
- 能力系统：多段攻击序列（棱彩弹、冲刺、太阳舞、永恒彩虹、以太长矛），含切屏与螺旋弹幕，阶段间切换有过渡特效与音效。
- 阶段转换：血量阈值触发二阶段，攻击间隔缩短，序列变化。
- 掉落机制：专属掉落池（飞行图腾、逆鳞、龙王之冕/鳞铠、断界戟、焚皇铳），概率可配。
- 性能优化：多实例字典管理、引用计数释放共享资源、静态缓存清理、BGM 状态重置。

```mermaid
classDiagram
class DragonKingBoss {
+SpawnDragonKing(position)
+SetupDragonKingAttributes(character)
+EquipDragonKing(character)
+DisableDragonKingOriginalAI(character)
+RegisterDragonKingSetBonus(kingInstance)
+UnregisterDragonKingSetBonus(kingInstance)
-OnDragonKingBossHurt(health, damageInfo)
}
class DragonKingConfig {
<<static>>
+BaseHealth
+DamageMultiplier
+Phase2HealthThreshold
+Phase1Sequence[]
+Phase2Sequence[]
+DROP_CHANCE_*
}
DragonKingBoss --> DragonKingConfig : "读取配置"
```

**图表来源**
- [DragonKingBoss.cs:206-371](file://Integration/DragonKing/DragonKingBoss.cs#L206-L371)
- [DragonKingBoss.cs:414-551](file://Integration/DragonKing/DragonKingBoss.cs#L414-L551)
- [DragonKingBoss.cs:700-800](file://Integration/DragonKing/DragonKingBoss.cs#L700-L800)
- [DragonKingConfig.cs:30-734](file://Integration/DragonKing/DragonKingConfig.cs#L30-L734)

**章节来源**
- [DragonKingBoss.cs:206-371](file://Integration/DragonKing/DragonKingBoss.cs#L206-L371)
- [DragonKingBoss.cs:414-551](file://Integration/DragonKing/DragonKingBoss.cs#L414-L551)
- [DragonKingBoss.cs:700-800](file://Integration/DragonKing/DragonKingBoss.cs#L700-L800)
- [DragonKingConfig.cs:30-734](file://Integration/DragonKing/DragonKingConfig.cs#L30-L734)

### 幽灵女巫（Phantom Witch）
- 生成与装配：查找基础预设（优先幽灵，回退红 Boss），复制预设并标记 Boss 图标，放大模型，装备镰刀（正式或占位），添加独立控制 GO 的能力控制器，登记资产引用。
- 能力系统：三阶段战术包序列，闪现贴身、诅咒范围技、镰刀横扫/重斩、残局召唤双幽灵，隐身与可见切换，Boss 诅咒领域。
- 阶段转换：按血量阈值进入二/三阶段，调整包间隔与隐身目标比例，阶段提示消息。
- 掉落机制：基础掉落数量固定，支持随机化与黑名单过滤。
- 性能优化：分帧初始化、独立控制器 GO 避免 SetActive 杀死协程、资源引用计数与缓存清理。

```mermaid
sequenceDiagram
participant W as "幽灵女巫主控制器"
participant P as "能力控制器"
participant L as "掉落与奖励"
participant E as "事件总线"
W->>W : 查找预设/复制/放大模型
W->>W : 装备镰刀/准备物品配置
W->>P : Initialize(character, position)
W->>L : RegisterBossRandomLootTracking(...)
W->>W : 激活/请求血条/设置AI仇恨
loop 战斗循环
P->>P : 选择战术包/执行技能
P->>E : 发布阶段/技能事件(可选)
end
W->>L : OnBossBeforeSpawnLoot(...)
```

**图表来源**
- [PhantomWitchBoss.cs:137-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L137-L340)
- [PhantomWitchBoss.cs:381-514](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L381-L514)
- [PhantomWitchConfig.cs:60-316](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L316)

**章节来源**
- [PhantomWitchBoss.cs:137-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L137-L340)
- [PhantomWitchBoss.cs:381-514](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L381-L514)
- [PhantomWitchConfig.cs:60-316](file://Integration/PhantomWitch/PhantomWitchConfig.cs#L60-L316)

### 掉落与奖励系统
- 掉落追踪：为每个 Boss 记录生成时间与原始掉落数，订阅死亡前事件，统一处理掉落生成。
- 随机化与黑名单：收集候选物品 ID，构建质量桶，过滤黑名单与特殊标签，支持高品质保底。
- 通关奖励箱：根据难度与模式生成奖励箱，支持无间炼狱现金池与特殊奖励。
- 性能优化：物品价值缓存、分帧初始化、批量处理与复用缓冲区。

```mermaid
flowchart TD
S["Boss 死亡前事件"] --> T["注册/更新掉落追踪"]
T --> R["计算掉落数量与品质"]
R --> F{"是否在黑名单?"}
F -- 是 --> Skip["跳过该物品"]
F -- 否 --> Roll["随机抽取/质量桶分配"]
Roll --> Spawn["生成掉落/奖励箱"]
Skip --> End["结束"]
Spawn --> End
```

**图表来源**
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [LootAndRewards.cs:490-586](file://LootAndRewards/LootAndRewards.cs#L490-L586)
- [LootAndRewards.cs:605-710](file://LootAndRewards/LootAndRewards.cs#L605-L710)

**章节来源**
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [LootAndRewards.cs:490-586](file://LootAndRewards/LootAndRewards.cs#L490-L586)
- [LootAndRewards.cs:605-710](file://LootAndRewards/LootAndRewards.cs#L605-L710)

### 事件总线与生命周期
- 事件总线：类型安全的 Subscribe/Publish，快照发布避免重入，异常隔离与日志。
- 生命周期：运行时模块基类提供 Awake/Start/Update/LateUpdate/OnDestroy 钩子，便于各子系统接入。

**章节来源**
- [BossRushEventBus.cs:18-113](file://Common/Events/BossRushEventBus.cs#L18-L113)
- [BossRushRuntimeModuleBase.cs:3-13](file://Common/Lifecycle/BossRushRuntimeModuleBase.cs#L3-L13)

## 依赖关系分析
- 集成层依赖游戏系统（商店、本地化、场景），并为 Boss 提供初始化入口
- 各 Boss 主控制器依赖对应配置与能力控制器，同时依赖掉落系统进行掉落追踪
- 掉落系统依赖物品资产集合与标签系统，进行候选集构建与过滤
- 事件总线被 Boss 与掉落系统间接使用，用于解耦通知

```mermaid
graph LR
Int["集成层"] --> DDB["龙裔遗族主控制器"]
Int --> DKB["焚天龙皇主控制器"]
Int --> PWB["幽灵女巫主控制器"]
DDB --> DCfg["龙裔遗族配置"]
DKB --> DKCfg["焚天龙皇配置"]
PWB --> PWCfg["幽灵女巫配置"]
DDB --> Loot["掉落与奖励"]
DKB --> Loot
PWB --> Loot
DDB --> Bus["事件总线"]
DKB --> Bus
PWB --> Bus
```

**图表来源**
- [BossRushIntegration.cs:631-774](file://Integration/BossRushIntegration.cs#L631-L774)
- [DragonDescendantBoss.cs:61-235](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L61-L235)
- [DragonKingBoss.cs:206-371](file://Integration/DragonKing/DragonKingBoss.cs#L206-L371)
- [PhantomWitchBoss.cs:137-340](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L137-L340)
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)
- [BossRushEventBus.cs:60-113](file://Common/Events/BossRushEventBus.cs#L60-L113)

**章节来源**
- [BossRushIntegration.cs:631-774](file://Integration/BossRushIntegration.cs#L631-L774)
- [LootAndRewards.cs:322-432](file://LootAndRewards/LootAndRewards.cs#L322-L432)

## 性能考量
- 预设与物品缓存：避免重复 Resources 扫描与反射调用，提升生成与装配速度
- 分帧初始化：物品价值缓存与大型资源加载分帧处理，减少卡顿
- 引用计数与清理：Boss 销毁时释放共享资源，防止内存泄漏
- 事件发布快照：避免订阅者在发布过程中修改订阅列表导致异常
- 独立控制器 GO：幽灵女巫将能力控制器置于独立对象，避免 SetActive(false) 杀死协程

[本节为通用指导，不直接分析具体文件]

## 2026-08-31 Boss BGM owner 租约与终章死亡表现

2026-09-02 曲目读取补充：`Audio/BossBgmTrackTable.cs` 复用现有 BossRushJsonParser，显式解析
bossTracks/stingers/jukebox 三组数组，修复 JsonUtility 从非空部署文件读出空数组的问题。
缺省数组仍是零曲目、loop 默认 true，phase 与素材存在性仍由协调器过滤；龙王旧 mp3 路径保留。
实际部署表的独立解析探针已通过，播放与租约仍需新 DLL 的 F3 实机确认。

Boss BGM 由 `BossBgmCoordinator` 按 `(bossKey, owner)` 持有：同曲多 Boss 最后一个 owner 释放
才停止；不同曲按最近仍存活 owner 抢占并在释放后恢复；切场景清空全部租约。龙裔遗族和幽灵
女巫均传入实例 owner，不再用单一全局 bool 推断存活状态。

幽灵女巫死亡清理始终幂等执行。普通模式保留标准胜利表现；鸭王征程终章由 Campaign 独占最终
文案、胜利与 stinger，避免同一次死亡触发两套结算。

## 故障排查指南
- 生成失败：检查预设查找是否成功、角色创建是否返回空、能力控制器是否正确初始化
- 掉落异常：确认掉落追踪是否注册、事件订阅是否生效、黑名单与标签过滤是否符合预期
- 性能问题：查看是否频繁 Resources 扫描、是否存在未释放的资源引用、是否缺少分帧处理
- 事件丢失：检查事件总线订阅是否正确、发布深度是否为 0、异常是否被捕获并记录

**章节来源**
- [DragonDescendantBoss.cs:237-260](file://Integration/DragonDescendant/DragonDescendantBoss.cs#L237-L260)
- [DragonKingBoss.cs:636-650](file://Integration/DragonKing/DragonKingBoss.cs#L636-L650)
- [PhantomWitchBoss.cs:664-678](file://Integration/PhantomWitch/PhantomWitchBoss.cs#L664-L678)
- [LootAndRewards.cs:246-262](file://LootAndRewards/LootAndRewards.cs#L246-L262)
- [BossRushEventBus.cs:90-113](file://Common/Events/BossRushEventBus.cs#L90-L113)

## 结论
本 Boss 系统通过清晰的分层与模块化设计，实现了高内聚、低耦合的 Boss 能力与掉落体系。三个核心 Boss 展示了不同战斗风格与阶段机制，配合事件总线与运行时生命周期管理，具备良好的扩展性与可维护性。建议新增 Boss 时遵循现有模式，充分利用缓存与分帧优化，确保性能与稳定性。

[本节为总结，不直接分析具体文件]

## 附录：新增 Boss 开发指南与最佳实践
- 新建 Boss 目录与文件
  - 主控制器：实现 SpawnXxx、属性设置、装备、能力控制器初始化、死亡回调
  - 配置类：定义血量、伤害倍率、阶段阈值、技能参数、掉落概率、名称与本地化键
  - 能力控制器：实现技能序列、阶段切换、特效与音效
  - 资源管理：预加载与释放、引用计数、缓存清理
- 集成步骤
  - 在集成层注册本地化与商店注入（如需）
  - 在主控制器中注册到敌人预设列表
  - 在掉落系统中注册掉落追踪
  - 在事件总线中发布必要事件（可选）
- 最佳实践
  - 使用预设与物品缓存，避免重复扫描
  - 分帧初始化与激活，降低出场顿挫
  - 使用引用计数管理共享资源，确保正确释放
  - 对反射与外部 API 访问做异常保护与回退
  - 合理划分阶段与技能包，保持战斗节奏与可读性
  - 完善日志与调试信息，便于定位问题

[本节为通用指导，不直接分析具体文件]

## 2026-09-02 终章生成中止与掉落清理

兼容分类：COMPAT。第五轮终章 spawn_timeout 的日志证明 H 残留入场意图在重访地图后重开赛季，触发决战主动让路；并非证据表明女巫资源无法生成。H 成功创建赛季后消费意图，保持终章对真实活动模式的既有互斥规则。

`CampaignFinalBoss` 在生成编号失配的迟到分支与主动 destroyBoss 清理分支，先 `ClearBossRandomLootTracking` 再 Destroy；自然死亡不提前解除掉落回调。配合 Integration 场景订阅回收，避免最后一只 Boss 被销毁后静态熔石追踪留到下次刷怪。第六轮 `BossRushValidation_20260902_140735_794.log` 已实机确认终章 death_presentations=1、bgm_owners=0，最终熔石及其它被测订阅全部归零。H 重访不再抢占终章；主动中止/迟到生成故障注入仍独立保留。

章节来源：`Campaign/CampaignFinalBoss.cs`、`ModeH/ModeHRuntimeModule_SceneFlow.cs`、`Integration/BossRushIntegration.cs`。

## 2026-09-27 自制技能的翻滚豁免与数值倍率

- 共享口径在 [BossSkillDamageRules.cs](file://Utilities/BossSkillDamageRules.cs)。官方子弹、爆炸、近战在目标 `Dashing` 时跳过伤害，自制技能对齐：瞬发命中（投射物、冲撞、一次性范围斩）调用 `IsDodging` 豁免；持续地面区域（龙王岩浆、女巫诅咒领域、丧尸 Corruptor 毒区）按官方 `ZoneDamage` 口径不豁免。
- 全局 Boss 倍率与鸭王征程决战倍率乘在 `GunDamageMultiplier` / `MeleeDamageMultiplier` Stat 上；自制技能不走官方武器管线，改为按「当前 Stat / 刷怪基线」放大（`ResolveGunDamageScale` / `ResolveMeleeDamageScale`，夹在 0.1–5）。龙王、龙裔以各自 Config 的 `DamageMultiplier` 为基线；幽灵女巫在全局倍率之前读基线并交给控制器（普通与 Mode G 两条刷怪路径）。
- 龙裔二阶段不再直接覆盖伤害 Stat，保留全局倍率。
- 丧尸模式同场多 Boss 的伤害技能起手按 `BossSkillGlobalSpacingSeconds` 错开（`TryClaimZombieModeBossSkillWindow`），Boss 数量与奖励不变；Hunter 冲刺起手 0.3 → 0.45 s。

## 2026-12-18 蚀日花冠基础生命 3000（COMPAT）

owner 转新档玩家反馈「血厚伤害不高，像在打木桩」，拍板 [EclipseBloomRules.cs](file://Integration/EclipseBloom/EclipseBloomRules.cs) 的 `BaseHealth` 由 7500 降到 3000；花瓣占比 7.5%、每片护核 18% 不变。37 号地图版与 BossRush 池版都读这一个常量。

## 2026-12-18 共用停手真正暂停官方行为树（COMPAT，行为修复）

`BossAIController.Pause`（[DragonKingAbilityHelpers.cs](file://Integration/DragonKing/DragonKingAbilityHelpers.cs)）原先按 `AICharacterController` 上 BehaviourTree 类型的字段 `as Component` 去找要关的树，可那些字段是图资源（ScriptableObject），一个都找不到：只关了 AI 组件、收了枪，AI 子物体上的官方 FSM 照跑，会重新掏枪，头目边放招边开火。望月川合龙班子代理实机发现，owner 拍板「修，全部头目一起」。现在 `PauseGraphs()` 暂停 AI 子物体上正在跑的 `NodeCanvas.Framework.GraphOwner` 并记下，`Resume` 里 `ResumeGraphs()` 只对自己暂停的 `StartBehaviour()`，`Cleanup` 清空记录；删掉了旧的反射缓存。影响所有 `new BossAIController` 的地方：龙王、龙裔、幽灵女巫、蚀日花冠、沙暴冠军、天空岛各头目、望月川合龙班与道具眩晕。守卫 `tests/BossAIPauseGraphGuard.py`。

隔离副本实测又发现一处：官方 `CharacterMainControl.SetPosition` 会经 ECM2 `CharacterMovement.SetPosition` 把角色 `SetActive` 关了再开，触发 `GraphOwner.OnEnable` → `StartBehaviour`，把刚暂停的图又启动了（头目放招里瞬移、扑击落地都会这样）。所以 `Pause` 还会经 `WatchGraphs(true)` 订阅静态事件 `GraphOwner.onOwnerBehaviourStateChange`：自己暂停过的图在停手期间又跑起来就立刻再 `PauseBehaviour()`；`Resume` 先退订再恢复，`Cleanup` 也退订。修完后在前奏守卫上实测：21 次停手、停手期间 1802 帧，开枪 0 次、图在跑的帧 0；恢复后照常开火。

同日复审（独立审查）又改了两处，停手状态从控制器实例挪到角色身上的 `BossAIPauseLease`（同文件）：
- 同一角色可能同时有两个控制器（头目自己出招 + 望月川道具震晕）。原先各记各的，先松手的会把 AI 和图提前放出来（出招途中又开枪），后松手的还会把被别人改过的 `defaultWeaponOut` 写回去。现在按角色计数：第一个 `Pause` 真停、原状只记一次，最后一个 `Resume` 才真恢复，`Cleanup` 只松一层。
- 暂停中倒下时，静态事件订阅原先没人退。现在由租约订阅：宿主销毁就 `Release`，倒下就退订（倒下只退订不清记录，龙裔复活后最后一个 `Resume` 仍能放出图），这两条判断写在名单过滤之前；租约 `OnDestroy` 也 `Release`。望月川合龙班删掉了自己重复的那套图暂停，销毁时调 `aiControl.Cleanup()`；道具震晕的敌人倒下时 `Cleanup()`。
- 隔离副本实测（仓库区两只官方 AI）：两个控制器叠着停手计数到 2，先松一个仍停着，瞬移后仍停着，最后一个松手时 AI、图与 `defaultWeaponOut`（True）都回到原样，静态订阅数归 0；另一只停手中被打死，订阅数当即归 0。

前奏守卫的冲步落点（下段 `AnyGround`）同时加了落差上限 `SkyIslandBossContext.AnyGroundStep`（1.2 m）：官方地图上射线从 3 m 高往下打，可能先打到集装箱、棚顶，落差超了宁可不冲。

同一次实测还查出天空岛前奏守卫（仓库区那只）在官方地图上从不扑击、不脱离：`SkyIslandBossForge.SnapToGround` 只认 `context.Root` 底下的地面，而官方仓库区的地不在前奏的 objectiveRoot 底下，落点全部判失败。`SkyIslandBossContext` 新增 `AnyGround` 开关，前奏流程置 true，任何实地都可落脚；岛上头目不变。守卫 `tests/SkyIslandPreludeGuard.py`，夹具 `tests/fixtures/SkyIslandEncounters` 断言前奏上下文带 `AnyGround`。

## 2026-12-23 按强度定最快时长（COMPAT / WIRE+）

玩家一方首次命中后，首领掉血过快会触发减伤。原版首领只在游动风眼临时岚化期间受限。

2026-12-28 主版本地调整（COMPAT）。临时岚化的原版首领固定 8 秒，退出时恢复原先的计时状态。原版首领按 [岚潮首领判定](file://Bestiary/StormSurge/StormSurgeBuff.cs) 和官方名单共同识别。自制地图具名首领临时岚化仍用 0.95 系数。[巢穴主](file://Bestiary/Lair/BestiaryLairs.cs) 生成时记录普通或岚化身份，按每次命中时的最大生命计算，下限分别不超过 10 秒和 18 秒。更短的原值保留。

- 算法在 [BossKillPaceRules](file://Integration/BossSignature/BossKillPaceRules.cs)：默认 0.08 × 生命^0.7 × 强度系数，夹在 4–150 秒；岚君单独写死 180 秒、岚使 89 秒。掉血跑在进度前面就减伤，超前一成五到顶。
- 进度表 [BossKillPace](file://Integration/BossSignature/BossKillPace.cs) 挂在 Boss 身上。身份是 Boss 且名字是本 Mod 的（`BossRush_` 开头或已登记的老 Boss 键）自动认，别的 Mod 的 Boss 不碰；竞技场和终章的冠军之影写死 22 秒；巢穴主、丧尸 Boss、望月川合龙班、岚使和岚君在生成处 `Enroll`。风眼用 `SaveEnrollment` 保存首领原设置，临时登记后在退出时恢复。
- 入口 [BossKillPacePatch](file://Patches/Combat/BossKillPacePatch.cs)：`Health.Hurt` 的 transpiler，插在暴击与护甲之后、元素循环之前，跳出来的数字就是真掉的血。
- 新 Boss 要注意：断招、碎部位用 `BossKillPace.Raw` 攒伤害；招式里直接扣血的走 `BossKillPace.Extra`；脚本处决写 `DamageTypes.realDamage`，别标 `isFromBuffOrEffect`（龙焰灼烧也是真实伤害，靠这一位区分，照减）。
- `BossKillPaceGuard` 钉接线，`BestiaryRules` 的 `BossKillPaceTests` 逐只跑击杀秒数，`IntegrationThirdReviewFixes` 核官方 IL。
