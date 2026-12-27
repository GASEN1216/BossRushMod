# NPC 交互系统

## 2026-12-25 对话去重、婚后混池、情境问候与数据驱动婚礼（COMPAT / SCHEMA+）

- 新增 [DialogueLinePicker.cs](file://Integration/Affinity/Core/DialogueLinePicker.cs) 与 [NPCContextDialogueHook.cs](file://Integration/Affinity/Systems/NPCContextDialogueHook.cs)，并随 `NPCDialogueSystem.ResetStaticCaches()` 接入 [AffinityManagerStaticCacheReset.cs](file://Integration/Affinity/AffinityManagerStaticCacheReset.cs)。
- [NPCDialogueSystem.cs](file://Integration/Affinity/Systems/NPCDialogueSystem.cs) 婚后 `Greeting` / `Idle` / `Farewell` 按 70% 婚后池 + 30% 常规池混抽，并在新闻钩子之后挂载低血量、招牌装备、雨雪与夜间只读情境问候（按 `(npcId, contextKey)` 120s 冷却）。
- `Assets/Data/DuckNpcs.json` 新增可选字段 `weddingLines`，由 [PermanentDuckNpcAffinityConfig.cs](file://Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcAffinityConfig.cs) 的 `GetWeddingCutsceneDialogues()` 与 [NPCMarriageSystem.cs](file://Integration/Wedding/NPCMarriageSystem.cs) 优先消费（无该字段时回落内置过场）。

## 2026-12-22 选择交互菜单时停步（COMPAT）

官方 `CA_Interact` 在按键前就选出整组交互主体。`NPCInteractionGroupHelper.HasInteractionFocus` 按 `MasterInteractableAround` 所在层级判断当前选中了谁，滚动菜单不会换人。交互动作执行期间改认 `InteractingTarget`，动作结束后忽略该字段留下的上次目标。

叮当、羽织和阿稳选中时只更新重力及待机动画，阿稳的扫箱路线和战斗避让仍有优先权。考古学家、天空岛居民等使用 `DuckNpcMovement` 的角色还会停掉官方路径及待回调的请求。菜单移开后按原有跟随、漫步、对话和驻留状态继续活动。`IntegrationThirdReviewFixes` 隔离回归覆盖交互组、子选项和迟到的寻路回调。

## 2026-10-21 NPC 接回官方战争迷雾（COMPAT / WIRE+）

阿稳、叮当、羽织的 bundle 只有模型和 Standard 材质，既无 FOW hider，也无原版角色显隐组件；换成游戏 shader 并固定 Default 层不会自动获得玩家视野判据。三者在材质 / 层设置完成后装配 [ModEntityFogVisibility.cs](file://Utilities/ModEntityFogVisibility.cs)。捏脸 NPC 在工厂完成外形配置后装配同一绑定，保留原阵营；官方 CharacterModel 对非敌对角色豁免隐藏，因此单调 `Hide()` 不足以让友好模型遵循迷雾。

绑定监听官方 `FOW.FogOfWarHider.OnActiveChanged`；有 hider 时复用，无 hider 才创建 inactive 子 probe，先配置原版中心高 0.526、左右各 0.15 的三采样点再激活。只缓存一次 Renderer / Light，隐藏用 `forceRenderingOff` 和光源 mask，显露时恢复原值，不改技能使用的 Renderer.enabled、根对象、AI、碰撞器或交互。隐藏期间 LateUpdate 仅检查缓存，防止其它视觉准备重开渲染；可见时 O(1) 早返，不逐帧扫树。非战斗图、主玩家死亡沿原版保持可见；停用 / 销毁退订并恢复。真实视野边界、切图与视角模组画面仍待实机。

## 2026-10-21 自定义友好 NPC 姓名遵循原版展示（COMPAT）

本机原版资源中，友好 Jeff、Alex、Fo、XiaoMing 的 preset 均为 `showName=false`、`showHealthBar=false`；基地 Orange / Xavier 是静态模型与商店交互组件，没有 Health 或头顶姓名 TMP。原版姓名显示在 `DialogueUI`、`StockShopView` 和选中交互提示中。自定义阿稳、叮当、羽织、永久捏脸 NPC 与天空岛居民同样不创建常驻头顶名牌，俯视、第一和第三人称使用一致行为。

`NPCNameTagHelper` 保留原登记 / 刷新 API，初始姓名由对话 owner 设置，普通刷新不重写它；显式 `UpdateOriginalHealthBarDisplayName` 改名后才同步现有 `DuckovDialogueActor` 的 `BossRush_` 本地化键。不创建 actor、Health、UI 或 Harmony 补丁，不修改原版姓名键。相同姓名不重复注入，有待更新但无 actor 时每秒至多查找一次；延迟创建的 actor 不会被出生时的旧语言姓名覆盖。注销与静态清理只释放 helper 登记，官方 actor 仍由原对话 owner 管理。原有对话与商店姓名接线继续使用。

旧实现仅复制原版名牌外观，却禁用 `HealthBar` / `FadeGroup`，自行投影且每帧强制打开姓名，因此所有视角都会出现额外姓名。兼容用 `CreateNameTag` / `UpdateNameTagRotation` 入口仍保留，自定义友好 NPC 禁止重新调用它们。

来源：[NPCNameTagHelper.cs](file://Integration/Utils/NPCNameTagHelper.cs)。守卫与 `SkyIslandInteraction` 执行回归验证登记、官方姓名绑定和生命周期；游戏渲染效果仍需实机确认。

## 2026-09-22 审计修订（COMPAT）

共享 `DialogueManager` 的官方请求捕获 actor、UI 实例、session owner 和请求代次。actor 销毁、UI 被替换或 Cleanup 后，旧字幕/多选等待会取消；已销毁对象按 Unity 的 null 语义判定。原本不带 token 的本地化 key 序列也传播 `OperationCanceledException`，阿稳、羽织、叮当及婚礼文字重播分别处理取消，不再把中断当作成功，也不强行关闭后继对话。输入令牌随场景销毁；取消后的官方 drain 只能推进原 UI、原代次的请求。`DialogueActorFactory` 在 Get/Create 时清掉销毁项，Remove 使用托管引用身份，避免 Unity destroyed-as-null 使字典项无法移除。

赠礼返还在背包无法接收时调用官方 `Item.Drop` 创建拾取代理；主玩家暂缺时交给官方仓库缓冲区持有物品树。仅移动和激活 Item 数据对象不能作为可拾取交付。已婚玩家可进入当日重复赠礼的选物步骤，最终普通礼物/同配偶戒指/其他 NPC 戒指仍在 `NPCGiftSystem.GiveGift` 使用原规则分别裁决。

`SkyIslandDialogue` 直接链接共享生产对话逻辑，验证旧故事取消传播、迟到回调及同一 UI 在 Cleanup 后的 drain 隔离；`NpcAuditFixes` 覆盖 actor 缓存、礼物拾取 API 与仓库缓冲路径。官方动画、场景卸载帧序与真实拾取必须由实机验证。

<cite>
**本文引用的文件**
- [NPCInteractableBase.cs](file://Integration/Affinity/Interactables/NPCInteractableBase.cs)
- [NPCGiftInteractable.cs](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs)
- [NPCShopInteractable.cs](file://Integration/Affinity/Interactables/NPCShopInteractable.cs)
- [NPCDialogueSystem.cs](file://Integration/Affinity/Systems/NPCDialogueSystem.cs)
- [NPCShopSystem.cs](file://Integration/Affinity/Systems/NPCShopSystem.cs)
- [NPCGiftContainerService.cs](file://Integration/Affinity/Services/NPCGiftContainerService.cs)
- [NPCInteractionGroupHelper.cs](file://Integration/Utils/NPCInteractionGroupHelper.cs)
- [NPCExceptionHandler.cs](file://Integration/Utils/NPCExceptionHandler.cs)
- [ZombieModeTemporaryNpcAwakeGuard.py](file://tests/ZombieModeTemporaryNpcAwakeGuard.py)
- [ZombieModeRewardServiceAtomicityGuard.py](file://tests/ZombieModeRewardServiceAtomicityGuard.py)
- [ZombieModeUIHelperGraphicCompositionGuard.py](file://tests/ZombieModeUIHelperGraphicCompositionGuard.py)
- [ZombieModeTemporaryNpcResponsiveUiGuard.py](file://tests/ZombieModeTemporaryNpcResponsiveUiGuard.py)
</cite>

## 目录
1. [简介](#简介)
2. [项目结构](#项目结构)
3. [核心组件](#核心组件)
4. [架构总览](#架构总览)
5. [详细组件分析](#详细组件分析)
6. [依赖关系分析](#依赖关系分析)
7. [性能与可维护性](#性能与可维护性)
8. [故障排查指南](#故障排查指南)
9. [结论](#结论)
10. [附录：扩展开发指南与最佳实践](#附录：扩展开发指南与最佳实践)

## 简介
本文件系统化梳理并文档化 NPC 交互框架，覆盖可交互对象基类、交互事件处理、状态管理、对话系统、礼物交换、商店交易、任务接取等交互类型，以及服务层注册、生命周期管理与错误处理。同时给出 UI 集成方案（对话框显示、进度条、反馈效果）和扩展开发指南，帮助开发者快速接入或扩展新的 NPC 交互能力。

## 项目结构
NPC 交互系统围绕“可交互组件 + 服务系统 + UI 桥接”的三层组织方式展开：
- 可交互组件层：提供统一的交互入口、生命周期、标记可见性与基础交互流程。
- 服务系统层：封装具体业务（对话、商店、礼物容器、临时服务等），负责状态机、事件订阅与资源清理。
- UI 集成层：通过游戏原生 UI 或自定义 UI 展示对话气泡、商店界面、进度提示与反馈。

```mermaid
graph TB
subgraph "可交互组件"
A["NPCInteractableBase"]
B["NPCShopInteractable"]
C["NPCGiftInteractable"]
end
subgraph "服务系统"
D["NPCDialogueSystem"]
E["NPCShopSystem"]
F["NPCGiftContainerService"]
end
subgraph "工具与基础设施"
G["NPCInteractionGroupHelper"]
H["NPCExceptionHandler"]
end
A --> B
A --> C
B --> E
C --> F
A --> D
A --> G
A --> H
```

图表来源
- [NPCInteractableBase.cs:18-122](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L18-L122)
- [NPCShopInteractable.cs:19-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L19-L164)
- [NPCGiftInteractable.cs:20-81](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs#L20-L81)
- [NPCDialogueSystem.cs:18-168](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L18-L168)
- [NPCShopSystem.cs:28-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L28-L189)
- [NPCGiftContainerService.cs](file://Integration/Affinity/Services/NPCGiftContainerService.cs)
- [NPCInteractionGroupHelper.cs](file://Integration/Utils/NPCInteractionGroupHelper.cs)
- [NPCExceptionHandler.cs](file://Integration/Utils/NPCExceptionHandler.cs)

章节来源
- [NPCInteractableBase.cs:18-122](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L18-L122)
- [NPCShopInteractable.cs:19-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L19-L164)
- [NPCGiftInteractable.cs:20-81](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs#L20-L81)
- [NPCDialogueSystem.cs:18-168](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L18-L168)
- [NPCShopSystem.cs:28-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L28-L189)

## 核心组件
- NPCInteractableBase：所有 NPC 交互组件的基类，统一处理 Awake/Start、交互标记偏移、控制器获取、交互音效播放、异常捕获、对话状态控制与关闭交互。
- NPCShopInteractable：通用商店交互，基于好感度解锁与事件驱动更新可见性，打开 NPCShopSystem 提供的商店 UI。
- NPCGiftInteractable：通用礼物赠送交互，支持今日已赠送判断、容器式 UI 打开与对话提示。
- NPCDialogueSystem：统一对话显示与文本选择，支持问候、收到礼物、升级、购物、告别等类别，并适配当前配偶关系对话。
- NPCShopSystem：动态创建与管理 StockShop，配置商品、折扣、卖出加成、UI 文字修改、事件绑定与清理；临时叮当商店按战地支援令结算。
- 临时商店复用寄存的 `StockShop.Buy` / `Sell` 前缀。鼠标和快捷交互都会在官方发货、合并或销毁物品前核对商店身份。未取得报价、库存不足、重复购买或扣令失败会拒绝交易，出售直接拒绝。购买完成后按官方结果和库存判断是否退令。商店关闭后不允许旧引用退回现金交易。
- NPCGiftContainerService：以容器式 UI 承载礼物赠送流程，配合好感度系统与对话反馈。

章节来源
- [NPCInteractableBase.cs:57-180](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L57-L180)
- [NPCShopInteractable.cs:40-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L40-L164)
- [NPCGiftInteractable.cs:36-93](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs#L36-L93)
- [NPCDialogueSystem.cs:31-168](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L31-L168)
- [NPCShopSystem.cs:75-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L75-L189)
- [NPCGiftContainerService.cs](file://Integration/Affinity/Services/NPCGiftContainerService.cs)

## 架构总览
NPC 交互系统采用“组件触发 -> 服务处理 -> UI 反馈”的事件驱动架构。可交互组件仅关注输入与基础状态，具体业务由服务层实现，UI 通过统一管理器呈现。

```mermaid
sequenceDiagram
participant Player as "玩家"
participant Base as "NPCInteractableBase"
participant ShopInt as "NPCShopInteractable"
participant ShopSvc as "NPCShopSystem"
participant Dialogue as "NPCDialogueSystem"
Player->>Base : 触发交互
Base->>Base : 播放交互音效/获取控制器
Base->>ShopInt : DoInteract(character)
ShopInt->>ShopSvc : OpenShop(npcId, transform, controller)
ShopSvc->>ShopSvc : 创建StockShop/配置商品/设置UI
ShopSvc->>Dialogue : ShowShoppingDialogue()
Dialogue-->>Player : 显示对话气泡
ShopSvc-->>Player : 打开商店UI
```

图表来源
- [NPCInteractableBase.cs:149-172](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L149-L172)
- [NPCShopInteractable.cs:158-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L158-L164)
- [NPCShopSystem.cs:95-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L95-L189)
- [NPCDialogueSystem.cs:662-686](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L662-L686)

## 详细组件分析

### NPCInteractableBase：可交互对象基类
- 职责
  - 初始化交互名称、标记偏移、控制器引用与可见性。
  - 统一拦截 OnInteractStart/Stop，播放交互音效，执行子类 DoInteract。
  - 提供 StartNPCDialogue/EndNPCDialogue/CloseCurrentInteraction 等便捷方法。
  - 从父对象或控制器继承 npcId，保证跨层级复用。
- 关键流程
  - Awake 中安全调用 base.Awake，避免异常导致后续流程中断。
  - IsInteractable 基于初始化与 npcId 有效性判定。
  - OnInteractStart 中捕获异常并结束交互，确保稳定性。

```mermaid
flowchart TD
Start(["进入 Awake"]) --> SetupName["设置交互名称"]
SetupName --> MarkerOffset["设置交互标记偏移"]
MarkerOffset --> CallBase["调用 base.Awake()"]
CallBase --> GetController["获取 INPCController"]
GetController --> ResolveNpcId["尝试从父对象/控制器解析 npcId"]
ResolveNpcId --> ConfigureMarker["配置交互标记可见性"]
ConfigureMarker --> EndAwake(["完成初始化"])
```

图表来源
- [NPCInteractableBase.cs:57-100](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L57-L100)
- [NPCInteractableBase.cs:189-207](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L189-L207)

章节来源
- [NPCInteractableBase.cs:57-180](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L57-L180)

### NPCShopInteractable：商店交互
- 职责
  - 根据好感度等级解锁商店选项，事件驱动更新可见性，避免每帧轮询。
  - 打开 NPCShopSystem 提供的商店 UI，并让 NPC 进入对话状态。
- 关键点
  - 使用 AffinityManager 的事件监听 OnAffinityChanged/OnLevelUp 刷新可见性。
  - 缓存可见性状态，减少重复计算。

```mermaid
classDiagram
class NPCShopInteractable {
+SetupInteractName()
+Awake()
+Start()
+OnEnable()
+OnDestroy()
+IsInteractable() bool
+DoInteract(character)
-RegisterAffinityListeners()
-UnregisterAffinityListeners()
-UpdateVisibility()
}
NPCShopInteractable --> NPCShopSystem : "OpenShop()"
```

图表来源
- [NPCShopInteractable.cs:40-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L40-L164)
- [NPCShopSystem.cs:75-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L75-L189)

章节来源
- [NPCShopInteractable.cs:40-164](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L40-L164)

### NPCGiftInteractable：礼物交换
- 职责
  - 检查今日是否已赠送，若不可赠送则显示对应对话。
  - 打开容器式 UI（NPCGiftContainerService）进行礼物放入与确认。
  - 支持配偶跟随、离婚、回家等衍生交互（同文件内其他类）。
- 关键点
  - 始终可交互（即使今日已赠送），但行为分支不同。
  - 通过 NPCDialogueSystem 显示提示与反馈。

```mermaid
sequenceDiagram
participant Player as "玩家"
participant Gift as "NPCGiftInteractable"
participant Service as "NPCGiftContainerService"
participant Dialogue as "NPCDialogueSystem"
Player->>Gift : 触发交互
Gift->>Gift : 检查今日是否已赠送
alt 今日未赠送
Gift->>Service : OpenService(npcId, transform, config, controller)
Service-->>Player : 打开容器UI
else 今日已赠送
Gift->>Dialogue : ShowAlreadyGifted()
Dialogue-->>Player : 显示提示对话
end
```

图表来源
- [NPCGiftInteractable.cs:60-93](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs#L60-L93)
- [NPCDialogueSystem.cs:165-168](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L165-L168)
- [NPCGiftContainerService.cs](file://Integration/Affinity/Services/NPCGiftContainerService.cs)

章节来源
- [NPCGiftInteractable.cs:60-93](file://Integration/Affinity/Interactables/NPCGiftInteractable.cs#L60-L93)

### NPCDialogueSystem：对话系统
- 职责
  - 根据 NPC ID 与对话类别返回文本，优先匹配关系对话（如已婚）。
  - 在 NPC 头顶显示对话气泡，支持自定义高度与时长。
  - 提供快捷方法：问候、收到礼物、升级、购物、告别等。
- 关键点
  - 默认对话兜底，确保无配置时仍可显示友好提示。
  - 对特殊事件键（eventKey）支持关系对话覆盖。

```mermaid
flowchart TD
Entry["ShowDialogue(npcId, target, category)"] --> GetText["GetDialogue(npcId, category)"]
GetText --> LevelCheck{"是否有关系对话?"}
LevelCheck --> |是| UseRel["使用关系对话文本"]
LevelCheck --> |否| UseDefault["使用默认对话"]
UseRel --> ShowBubble["显示对话气泡"]
UseDefault --> ShowBubble
```

图表来源
- [NPCDialogueSystem.cs:93-135](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L93-L135)
- [NPCDialogueSystem.cs:217-236](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L217-L236)

章节来源
- [NPCDialogueSystem.cs:93-168](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L93-L168)

### NPCShopSystem：商店服务
- 职责
  - 检查商店解锁条件（好感度等级）。
  - 动态创建 StockShop，配置商品条目、折扣、卖出加成与物品实例缓存。
  - 修改 UI 文字（购买/净化点）、注册事件（购买、出售、UI 关闭）。
  - 支持临时净化点商店的特殊价格计算与货币 UI 更新。
- 关键点
  - 反射缓存 UI 字段，避免每次访问开销。
  - 严格的生命周期管理：OpenShop -> RegisterEvents -> ShowUI -> CloseShop -> Cleanup。
  - 与 ModBehaviour 集成，支持临时 NPC 服务的边界与权限校验。

```mermaid
sequenceDiagram
participant Int as "NPCShopInteractable"
participant Svc as "NPCShopSystem"
participant View as "StockShopView"
participant UI as "UI元素"
Int->>Svc : OpenShop(npcId, transform, controller)
Svc->>Svc : CreateShop(npcId)
Svc->>Svc : ConfigureShopEntries()
Svc->>Svc : CacheItemInstancesManually()
Svc->>View : ShowUI()
Svc->>UI : ModifyShopUIText()
Svc->>Svc : RegisterEvents()
Svc-->>Int : 服务激活
Note over Svc,View : 关闭时恢复UI并清理资源
```

图表来源
- [NPCShopSystem.cs:95-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L95-L189)
- [NPCShopSystem.cs:311-462](file://Integration/Affinity/Systems/NPCShopSystem.cs#L311-L462)
- [NPCShopSystem.cs:534-558](file://Integration/Affinity/Systems/NPCShopSystem.cs#L534-L558)

章节来源
- [NPCShopSystem.cs:75-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L75-L189)
- [NPCShopSystem.cs:311-462](file://Integration/Affinity/Systems/NPCShopSystem.cs#L311-L462)
- [NPCShopSystem.cs:534-558](file://Integration/Affinity/Systems/NPCShopSystem.cs#L534-L558)

### 临时 NPC 服务与边界约束（测试保障）
- 临时服务终端必须在基类 Awake 之前准备 InteractableBase 内部组，确保交互组正确初始化。
- 临时服务关闭时需按顺序关闭各子系统（商店、锻造 UI、快递服务、存储寄存、付费扫货），再销毁对象。
- UI 尺寸与响应式布局需遵循共享辅助方法，确保多分辨率适配。

章节来源
- [ZombieModeTemporaryNpcAwakeGuard.py:34-49](file://tests/ZombieModeTemporaryNpcAwakeGuard.py#L34-L49)
- [ZombieModeRewardServiceAtomicityGuard.py:205-233](file://tests/ZombieModeRewardServiceAtomicityGuard.py#L205-L233)
- [ZombieModeUIHelperGraphicCompositionGuard.py:31-52](file://tests/ZombieModeUIHelperGraphicCompositionGuard.py#L31-L52)
- [ZombieModeTemporaryNpcResponsiveUiGuard.py:32-44](file://tests/ZombieModeTemporaryNpcResponsiveUiGuard.py#L32-L44)

## 依赖关系分析
- 组件耦合
  - NPCInteractableBase 与 INPCController 松耦合，通过接口解耦控制器实现。
  - NPCShopInteractable 依赖 NPCShopSystem，不直接操作 StockShop 细节。
  - NPCGiftInteractable 依赖 NPCGiftContainerService 与 NPCDialogueSystem。
- 外部依赖
  - 游戏原生的 StockShop/StockShopView 用于商店 UI。
  - DialogueBubblesManager 用于对话气泡显示。
  - AffinityManager 提供好感度与关系数据。
- 潜在循环依赖
  - 服务层与组件层通过明确接口与静态方法解耦，避免循环引用。
  - 事件订阅在组件启用时注册，销毁时取消，防止内存泄漏。

```mermaid
graph LR
Base["NPCInteractableBase"] --> Ctrl["INPCController"]
ShopInt["NPCShopInteractable"] --> ShopSys["NPCShopSystem"]
GiftInt["NPCGiftInteractable"] --> GiftSvc["NPCGiftContainerService"]
GiftInt --> DialSys["NPCDialogueSystem"]
ShopSys --> Stock["StockShop/View"]
DialSys --> Bubble["DialogueBubblesManager"]
ShopInt --> Aff["AffinityManager"]
```

图表来源
- [NPCInteractableBase.cs:149-172](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L149-L172)
- [NPCShopInteractable.cs:77-93](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L77-L93)
- [NPCShopSystem.cs:95-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L95-L189)
- [NPCDialogueSystem.cs:119-135](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L119-L135)

章节来源
- [NPCShopInteractable.cs:77-93](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L77-L93)
- [NPCShopSystem.cs:95-189](file://Integration/Affinity/Systems/NPCShopSystem.cs#L95-L189)
- [NPCDialogueSystem.cs:119-135](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L119-L135)

## 性能与可维护性
- 性能优化
  - 商店可见性使用事件驱动与缓存，避免每帧轮询。
  - 反射字段一次性缓存，降低运行时反射开销。
  - 物品实例手动缓存，解决动态创建商店的空引用问题。
- 可维护性
  - 统一异常处理包装，避免单点失败影响整体流程。
  - 清晰的组件职责划分，便于独立测试与替换。
  - 通过测试守卫保障关键路径（Awake 顺序、关闭顺序、UI 组成与响应式布局）。

[本节为通用指导，无需特定文件来源]

## 故障排查指南
- 常见问题
  - 商店无法打开：检查场景是否存在 StockShopView，若无则显示提示并退出。
  - 对话气泡不显示：确认目标 Transform 有效且文本非空。
  - 礼物赠送无效：检查今日是否已赠送与容器 UI 是否正确打开。
- 定位步骤
  - 查看日志输出（DevLog）中的模块前缀（如 [NPCShop]、[NPCDialogue]）。
  - 验证 NPC ID 是否正确解析（从父对象或控制器）。
  - 检查事件订阅是否正确注册与注销。
- 修复建议
  - 确保 Awake 中先初始化交互组再调用 base.Awake。
  - 关闭服务时按顺序关闭各子系统，再销毁对象。
  - 使用共享 UI 辅助方法创建高亮条与文本，避免图形组合错误。

章节来源
- [NPCShopSystem.cs:109-140](file://Integration/Affinity/Systems/NPCShopSystem.cs#L109-L140)
- [NPCDialogueSystem.cs:119-135](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L119-L135)
- [ZombieModeTemporaryNpcAwakeGuard.py:34-49](file://tests/ZombieModeTemporaryNpcAwakeGuard.py#L34-L49)
- [ZombieModeRewardServiceAtomicityGuard.py:205-233](file://tests/ZombieModeRewardServiceAtomicityGuard.py#L205-L233)
- [ZombieModeUIHelperGraphicCompositionGuard.py:31-52](file://tests/ZombieModeUIHelperGraphicCompositionGuard.py#L31-L52)

## 结论
NPC 交互系统通过基类抽象、服务分层与 UI 解耦，提供了稳定可扩展的交互框架。商店与礼物交互均具备完善的生命周期管理与错误处理，并通过测试守卫保障关键路径的正确性。开发者可基于此框架快速接入新交互类型，并保持代码的可维护性与性能表现。

[本节为总结性内容，无需特定文件来源]

## 附录：扩展开发指南与最佳实践
- 新增交互类型
  - 继承 NPCInteractableBase，实现 SetupInteractName 与 DoInteract。
  - 在 Awake/Start 中按需注册事件与更新可见性。
  - 通过服务层（如 NPCShopSystem、NPCDialogueSystem）完成复杂业务。
- 服务注册与生命周期
  - 在服务开启时注册事件，关闭时注销并清理资源。
  - 使用 NPCInteractionGroupHelper 管理交互组，确保基类 Awake 前初始化。
- 错误处理
  - 使用 NPCExceptionHandler 包裹关键逻辑，记录日志并忽略不影响主流程的错误。
  - 对 UI 操作增加空引用与可用性检查。
- UI 集成
  - 对话气泡通过 NPCDialogueSystem 显示，支持自定义高度与时长。
  - 商店 UI 通过 StockShopView 打开，必要时修改按钮与文本。
  - 进度条与反馈使用共享 UI 辅助方法，确保响应式布局与图形组合正确。
- 最佳实践
  - 保持组件职责单一，复杂逻辑下沉至服务层。
  - 使用事件驱动替代轮询，提升低端设备性能。
  - 通过测试守卫验证关键路径，避免回归问题。

章节来源
- [NPCInteractableBase.cs:114-122](file://Integration/Affinity/Interactables/NPCInteractableBase.cs#L114-L122)
- [NPCShopInteractable.cs:50-75](file://Integration/Affinity/Interactables/NPCShopInteractable.cs#L50-L75)
- [NPCShopSystem.cs:534-558](file://Integration/Affinity/Systems/NPCShopSystem.cs#L534-L558)
- [NPCDialogueSystem.cs:93-135](file://Integration/Affinity/Systems/NPCDialogueSystem.cs#L93-L135)
- [NPCInteractionGroupHelper.cs](file://Integration/Utils/NPCInteractionGroupHelper.cs)
- [NPCExceptionHandler.cs](file://Integration/Utils/NPCExceptionHandler.cs)
- [ZombieModeTemporaryNpcAwakeGuard.py:34-49](file://tests/ZombieModeTemporaryNpcAwakeGuard.py#L34-L49)
- [ZombieModeUIHelperGraphicCompositionGuard.py:31-52](file://tests/ZombieModeUIHelperGraphicCompositionGuard.py#L31-L52)
- [ZombieModeTemporaryNpcResponsiveUiGuard.py:32-44](file://tests/ZombieModeTemporaryNpcResponsiveUiGuard.py#L32-L44)
