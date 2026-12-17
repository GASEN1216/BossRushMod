# 捏脸 NPC 工具链

## 已看剧情的礼物补领

常驻 NPC 开始聊天时检查已看且未领的剧情礼物，覆盖已有存档。先合堆，再核对背包、仓库或待领缓冲的交付结果。创建失败时可在下次聊天补领，确认交付后才写领取键。

## 2026-10-09 可选商店与浮舟航前杂货（SCHEMA+）

永久 NPC 蓝图支持可选 `permanent.shop`：包含双语 `nameCn` / `nameEn`、`unlockLevel` 和商品 `items`（`typeId`、`requiredLevel`、`maxStock`）。未配置或没有有效商品时保持关闭；现有数据给天空岛登云码头的浮舟 `sky_fuzhou` 启用「浮舟的航前杂货 / Fuzhou's Departure Supplies」，好感 3 级出售教导主任的点名册（500106，20000）与甩锅许可证（500109，18000），各库存 1、价格因子 1；婚后基地与 `Search_A` 渡口工台共用配置。无声钟守另有好感 5 级的节拍器贝壳兑换，小满保留示例定位。新增物品应按主题分配给玩家可接触的 NPC，不能把支持通用接口误写成所有居民已有商店库存。

`PermanentDuckNpcAffinityConfig` 实现 `INPCShopConfig`；根交互通过共享助手幂等创建 `NPCShopInteractable`，组件订阅现有好感事件并控制解锁显隐，仍走 `NPCShopSystem` 和官方商店界面。婚前婚后使用同一 NPC id 与商店配置，不修改关系存档；捏脸 NPC 回收前按实例关闭所属商店。`NPCShopSystem.Cleanup` 先停用服务并退订事件，再仅关闭 Target 对应当前店且仍打开的官方窗口；静态清理和打开失败共用此收口。天空岛渡口工台另挂同 ID 商店作为居民缺席兜底，由 WorldStory 的构造/Dispose 管理。`PermanentDuckNpcDialogue` 执行真实解析器和配置器，`DuckNpcInvariantGuard` 守卫通用接线；实机购买、动态解锁和婚后交易仍需验收。

## 2026-10-10 钟守旧物匣（COMPAT）

永久 NPC 配置沿用蓝图 `permanent.shop` 的 `INPCShopConfig`：浮舟现金商店与 `sky_bellkeeper` 旧物匣同时启用，其余未配置居民不出现空商店。`PermanentDuckNpcInteractable` 在通用现金商店装配前，为钟守本人交互组挂 `ReloadMetronomeShopInteractable`；好感显隐复用 `NPCShopInteractable`，商品面板用共享确认框，兑换使用 `SkyIslandInventoryTransaction`。岛上与婚后基地同一组件、同一 20 贝壳价格，只数背包。后续新增商品按背景分配，不再放入叮当商店。下文快照若称所有永久 NPC 均无商店，以本节与生产代码为准。

## 2026-09-26 天空岛六位关系身份补齐（COMPAT）

六位实际居民晴禾、苇白、浮舟、眠苔、折翎、无声钟守全部使用永久 NPC 蓝图；后四位补全分档聊天、礼物偏好与婚后台词，身份 ID、外观与场景不变。`SkyIslandResidentInteractable.AttachPermanent` 改为按 `SkyIslandResidents.MarkerOf` 识别六位，普通生成、教堂恢复与随行恢复共用原交互组。关系仍写入既有 `NPCAffinity` 字典，不添加存档字段或迁移玩家数据。

折翎开战后本趟休整，下一趟恢复本人和关系入口，已战败旧档也能继续培养。显隐读 `SkyIslandEncounters.WasStartedThisRaid` 的局内 `Started`，不能读含旧档 `Cleared` 的 `HasStarted`。婚后岛上任务和服务仍有装置兜底，基地配偶只聊当前进度及回岛位置。`SkyIslandMarriage` 覆盖六位生产交互与婚姻生命周期，`PermanentDuckNpcDialogue` 覆盖六位真实蓝图解析；实机验收清单在 `docs/reports/sky-island/天空岛_NPC关系发版审查_2026-09-26.md`。


## 2026-09-17 婚姻延迟收尾与对话角色复用修复（COMPAT）

`CR-2026-09-17-019` / `020` 均已修复（L1 / L2，待 L3），上轮 `013` / `014` 的任务接管与实体回收继续有效。婚姻成功变更后，`NPCMarriageSystem.BeginOperation` 捕获宿主、玩家、槽、场景 handle 和 registry 中的原 NPC 实例。每次成功的新结婚/离婚更新操作代际；继续视频、显示反馈和延迟回收前核对代际、身份及婚姻/跟随状态。旧操作失效时不回收新实例、不取消当前恢复请求；文字回退使用原角色销毁令牌。只新增一个静态数值代际，Unity 引用归该次异步操作持有，不写存档。

`DialogueActorFactory.RefreshPresentation` 按复用 actor 实际 `NameKey` 注入当前语言名字；剧情入口补可用 portrait，资源缺失时保留原图，婚礼回忆复用也刷新名字。沿用同一 actor 和原 key，不另建身份或本地化键。`SkyIslandMarriage` 从真实送戒指/离婚入口覆盖上下文切换与同一实例重复关系操作，并用真实工厂覆盖两种 actor 创建顺序、两个居民及中英双向切换。Windows 正式隔离编译已通过；没有 L3、真实游戏部署或玩家数据操作。完整证据与 R-01～03 补验见 `docs/reports/sky-island/2026-09-17-天空岛婚姻复审问题修复与验收.md`。


## 2026-09-17 天空岛婚姻生命周期修复（COMPAT）

晴禾 / 苇白在岛上满足戒指条件即可结婚，婚礼收尾移除当前实例，后续驻留 / 跟随仍走既有永久配偶异步 owner。`AttachPermanentParts` 新接 `SkyIslandResidentInteractable.AttachPermanent`，普通生成与婚后恢复共用幂等子选项，不复用旧岛上闭包：岛上解析当前会话并使用原服务，基地只读当前槽的进度与下一步。配偶在岛上恢复时还可挂同 ID 的航路给予者；装置先接管也继续保留，不造第二套故事。

`CR-2026-09-17-013` 已修：给予者实例被婚礼 / 送回家销毁后，现有桥撤销对应成功缓存，恢复有界重试并在同趟补到装置。`CR-2026-09-17-014` 已修：离婚先使异步请求失效、删除占位物，再调用 `PermanentDuckNpcModule.ReleaseDivorcedNpc` 回收真实实例并注销 registry。原 NPC 由其蓝图场景的后续 owner 恢复，天空岛居民不会在基地当普通居民重刷。

婚姻与群岛存档 schema / ID 不变，双语对白读当前关系、地点和剧情。基地对话在切图、换槽、死亡、离婚或对象失活时取消；没有每帧全局搜索。`SkyIslandMarriage` / `SkyIslandStory` 回归及正式隔离编译为 L1 / L2，尚无 L3；实机操作见 `docs/reports/sky-island/2026-09-17-天空岛婚姻复审问题修复与验收.md`。


<cite>
**本文引用的文件**
- [DuckNpcFaceCatalog.cs](file://Integration/NPCs/DuckNpc/DuckNpcFaceCatalog.cs)
- [DuckNpcFaceCodec.cs](file://Integration/NPCs/DuckNpc/DuckNpcFaceCodec.cs)
- [DuckNpcFactory.cs](file://Integration/NPCs/DuckNpc/DuckNpcFactory.cs)
- [DuckNpcRuntimeMarker.cs](file://Integration/NPCs/DuckNpc/DuckNpcRuntimeMarker.cs)
- [DuckNpcDebugProbe.cs](file://Integration/NPCs/DuckNpc/DuckNpcDebugProbe.cs)
- [F3DebugCheatMenuUi.cs](file://DebugAndTools/F3DebugCheatMenuUi.cs)
- [F3DebugCheatMenuActions.cs](file://DebugAndTools/F3DebugCheatMenuActions.cs)
- [AlwaysOnRuntimeHooks.cs](file://Utilities/AlwaysOnRuntimeHooks.cs)
- [DeathWraithSpawnFlow.cs](file://Integration/DeathWraith/DeathWraithSpawnFlow.cs)
- [ModeHArenaIsolationLease.cs](file://ModeH/ModeHArenaIsolationLease.cs)
- `docs/guides/捏脸NPC工具.md`（本地制作资料）
</cite>

## 目录
1. [简介](#简介)
2. [与现有 NPC 的关系](#与现有-npc-的关系)
3. [核心组件](#核心组件)
4. [生成链路](#生成链路)
5. [兼容面与不变式](#兼容面与不变式)
6. [F3 数据采集](#f3-数据采集)
7. [当前进度与后续](#当前进度与后续)

## 简介

### 永久配偶异步 owner（2026-09-05，COMPAT）

永久 NPC 的婚后驻留和跨图跟随都由 `WeddingModBehaviourBridge.RequestPermanentSpouseRestore` 接入真实异步收尾。请求按 NPC、场景 handle、驻留/跟随状态去重；完成时复核当前配偶、owner/request 代际以及建筑或玩家可用性。`ForceSpawnAtAsync` 还验证模块代际，失效请求只销毁自身新建对象，不影响 registry 中更新的实例。驻留 marker、占位物清理与子物体交互刷新必须发生在生成完成后；跟随使用完成时的玩家位置。普通未婚生成同样在 await 后检查关系与代际。关系键及 schema 不变。

章节来源：`Integration/NPCs/DuckNpc/Permanent/PermanentDuckNpcModule.cs`、`Integration/Wedding/WeddingModBehaviourBridge.cs`。专属守卫：`tests/PermanentSpouseRestoreLifecycleGuard.py`；生产方法隔离验证：`tests/fixtures/RuntimeOwnership`。

`Integration/NPCs/DuckNpc/` 是**未来新增鸭形 NPC** 的工具链：不建模、不打 AssetBundle，
直接复用官方捏脸系统（`CustomFaceSettingData` / `CustomFaceInstance`）与官方角色管线
（`CharacterCreator.CreateCharacter`）造 NPC。NPC 的长相由一份可进版本库的 JSON 定义，
移动、动画、语音、脚步全部由官方栈提供。

这条链路不是新发明：`Integration/DeathWraith/` 的死亡亡魂已经在做同一件事
（抓玩家捏脸 → 落 ES3 → 凭空造角色 → `SetFaceFromData` 贴脸）。本模块把它提炼为通用工具，
并把亡魂那边对 `LevelManager.characterModel` 的反射替换为官方 public 的
`GameplayDataSettings.Prefabs.DefaultCharacterModel`。

完整设计说明、官方 API 参照表、可捏参数区间与坑位清单见
`docs/guides/捏脸NPC工具.md`（本地制作资料）。

## 与现有 NPC 的关系

**并行，不替代。** 阿稳（快递员）、叮当（哥布林）、羽织（护士）三个 AssetBundle NPC
不在本模块范围内，也不迁移：

- 它们有独立且可用的移动（A* + `NPCFollowMovementBase`）、动画与对话栈。
- 叮当是异形，捏脸系统只能造鸭子，**技术上不可能**迁。
- 迁移属于纯风险，无收益。

本模块面向的是"下一个 NPC"，与 [NPC 交互系统](NPC%20交互系统.md) 共用
`INPCController` / `NPCInteractableBase` / 好感度框架，因此新 NPC 可以直接挂现成的交互组件。

## 核心组件

| 组件 | 职责 | 关键设计 |
| --- | --- | --- |
| `DuckNpcFaceCatalog` | 清点官方捏脸家底 | 部件 ID 枚举**纯 public API 实现**：`GetPartPrefab(不存在的 ID)` 回落 `parts[0]`，再用 `GetNextOrPrevPrefab` 步进，`totalCount` 卡上限防打转 |
| `DuckNpcFaceCodec` | 脸数据 JSON 双向 + 归一化 | `ApplyBaselineGeometry` 用官方基线补齐 `radius` / `heightOffset`（捏脸 UI 不暴露这两项）；`Clamp` 按 `CustomFaceUI.Init()` 的真实滑条区间夹取 |
| `DuckNpcFactory` | 生成核心 | 走无 preset 裸造路线，失败自清理不留半成品角色或孤儿物品树 |
| `DuckNpcRuntimeMarker` | 运行时身份 | 实现 `INPCController`，是清场豁免的凭证 |
| `DuckNpcDebugProbe` | F3 数据采集与探针 | 报告落盘 `persistentDataPath/BossRushTestReports/`；日志走 `LogInfo` 而非 `DevLog` |

### 为什么日志不用 DevLog

`ModBehaviour.DevLog` 带 `[System.Diagnostics.Conditional("BOSSRUSH_DEV")]`，
正式构建（未定义 `BOSSRUSH_DEV`）里整句调用被编译器删除。探针的产出需要给人看，
所以采集路径统一用无条件的 `ModBehaviour.LogInfo` / `LogWarning`。
模块内部的诊断信息仍用 `DevLog`。

## 生成链路

```mermaid
sequenceDiagram
participant F3 as F3 调试菜单
participant Probe as DuckNpcDebugProbe
participant Codec as DuckNpcFaceCodec
participant Factory as DuckNpcFactory
participant Official as 官方角色管线
F3->>Probe : SpawnProbe(usePlayerFace)
Probe->>Codec : Normalize(face, baseline)
Codec-->>Probe : 补齐几何 + 夹取区间
Probe->>Factory : SpawnAsync(request)
Factory->>Official : LoadOrCreateCharacterItemInstance(DefaultCharacterItemTypeID)
Official-->>Factory : Item
Factory->>Official : MultiSceneCore.MoveToMainScene(item)
Factory->>Official : CharacterCreator.CreateCharacter(item, 底模, pos, rot)
Official-->>Factory : CharacterMainControl
Factory->>Official : characterModel.SetFaceFromData(face)
Factory->>Official : SetRelatedScene(scene, false)
Factory->>Official : SetTeam / Health.SetInvincible
Factory->>Factory : AddComponent DuckNpcRuntimeMarker
Factory-->>Probe : NPC
```

### `characterPreset` 留 null 是安全的

裸造路线不经 `CharacterRandomPreset`，因此 `character.characterPreset` 为 null。
官方与本仓库的全部消费方都有 null 守卫：`HealthBar`、`QuestTask_KillCount`、
`BDSManager`、`DamageInfo`、`CodexKillCollector`。唯一副作用是没有官方名条和等级图标，
而交互型 NPC 本来就使用自绘气泡。

## 兼容面与不变式

以下四条是本模块的 load-bearing 约束，回退任何一条都会导致**静默失败**（编译绿、guard 绿、功能不工作）：

1. **`SetRelatedScene` 第二参必须为 `false`。**
   传 `true` 会注册进官方 `SetActiveByPlayerDistance`，该组件每帧无条件
   `SetActive(距玩家 < 100m)`，玩家跑远后 NPC 被静默关掉、服务凭空消失且零报错。
   同一坑位见 `AGENTS.md` 第 14 节与 `Utilities/SpawnedEnemyActivationHelper.cs`。

2. **`DuckNpcRuntimeMarker` 必须挂上。**
   `ModeHArenaIsolationLease.ShouldPreserveNativeCharacter` 靠
   `GetComponentInChildren<INPCController>()` 判定豁免。挂载失败在 `DuckNpcFactory`
   里是**硬失败**（抛异常并销毁半成品），而不是留一个开局就会被清掉的 NPC。

3. **阵营须为非敌对（默认 `Teams.player`）。**
   丧尸模式隔离走"非敌对阵营即保留"，不看 `INPCController`。

4. **外来脸数据必须先过 `DuckNpcFaceCodec.Normalize`。**
   否则 `radius` / `heightOffset` 为 0，五官糊在头部中心。

其他注意项：
- `CustomFaceInstance` 每帧有 `LateUpdate`，不要批量生成大量捏脸 NPC。
- `LoadFromData` 会 Instantiate 7 个部件并 Destroy 旧的，只能在生成时调一次。
- 移动速度写 `WalkSpeed` / `RunSpeed` / `Moveability`，**不是** `MoveSpeed`（那只是 Animator 参数名）。
- `CustomFaceData.Decorations` 是死代码，`CustomFacePartTypes` 与 `CustomFaceSettingData` 都没有对应项。

## F3 数据采集

入口：**F3 → NPC/剧情 页 → 捏脸 NPC 工具区**，六个按钮：

| 按钮 | 产出 |
| --- | --- |
| 输出捏脸家底报告 | `DuckNpcInventory_*.md`：7 类部件的完整 ID 列表、去重底模池及其 `CustomFace` 挂载情况、官方捏脸基线与 preset 模板 JSON |
| 导出玩家捏脸 JSON | `DuckNpcFace_*.json.txt` + 剪贴板。这是新 NPC 长相的**作者工作流** |
| 探针：用玩家脸生成 | 验证"抓脸 → 贴脸"链路 |
| 探针：用官方基线生成 | 验证"手写蓝图"链路的几何补全是否正确 |
| 探针：输出状态 | `DuckNpcProbeState_*.md`，含自动观测项 + 人工目视清单 |
| 探针：回收 | 销毁探针 |
| 探针：随机夸张脸 | 用 `DuckNpcFaceRandomizer` 的 Exaggerated 档生成，参数推到官方区间两端 |
| 探针：随机脸+随机装备 | 上一条 + `DuckNpcOutfitter` 随机穿 8 个视觉槽位 |
| 探针：原地换一张脸 | 不重新生成角色，直接 `SetFaceFromData` 换脸，连点几次即可确认差异 |

探针的静态字段握有 `CharacterMainControl` 引用，已在
`AlwaysOnRuntimeHooks` 卸载路径接入 `DuckNpcDebugProbe.ResetStaticCaches()`。

## 随机脸与装备

`DuckNpcFaceRandomizer` 两档：`Varied`（像玩家正常捏的脸）与 `Exaggerated`
（`PickExtreme()` 只取区间两端各 25% 的窄带，避开中间地带，用于肉眼验证差异）。

**部件 ID 必须走 `DuckNpcFaceCatalog.EnumeratePartIds()` 的真实枚举结果。**
2026-09-04 实测 hair 的合法 ID 是 `0,1,2,3,4,6,...,18` —— **缺 5，不连续**。
用 `Random.Range(0, totalCount)` 会取到不存在的 5，官方 `GetPartPrefab`
找不到时**静默回落 `parts[0]`**，随机结果会异常偏向 0 号且不报任何错。

`DuckNpcOutfitter` 给 NPC 穿官方装备，**不硬编码任何 TypeID**：

```
ItemAssetsCollection.Search(全表) → GetPrefab(id)（不实例化）
  → slot.CanPlug(prefab) → 该槽位候选池（按槽位 key 静态缓存，惰性构建）
  → 随机取一件 InstantiateAsync → characterItem.TryPlug(item)
```

`Slot.CanPlug` 归根到底是 `item.Tags.Check(requireTags, excludeTags)`，
拿预制体判定安全且避免为筛选实例化上千个物品；游戏更新新增装备会自动进池。
装备插进物品树后，官方 `CharacterModel` 自行把模型挂到
`HelmatSocket` / `ArmorSocket` / `BackpackSocket` 等 socket。

2026-09-04 实测：6 个槽位 6 件全中、0 跳过（五级作战头盔 / 五级重型防弹衣 /
橘子耳机 / 防毒面具 / 行军背包MAX / SKS-45）。角色完整槽位为
`PrimaryWeapon / SecondaryWeapon / MeleeWeapon / Helmat / Armor / FaceMask /
Headset / Backpack / Totem1 / Totem2`。

全表扫描的缓存由 `AlwaysOnRuntimeHooks` 调
`DuckNpcOutfitter.ResetStaticCaches()` 在卸载时清掉。

## 物理诊断结论

2026-09-04 的并排诊断显示：探针与官方角色的 **layer、`MovementEnabled`、
Rigidbody（kinematic / detectCollisions）、根 `CapsuleCollider`（enabled、
非 trigger、同 layer）、根组件清单全部一致**，唯一多出的是我们自己挂的
`DuckNpcRuntimeMarker`。因此生成链路没有漏配任何碰撞相关配置。

裸造路线相对官方 `CreateCharacterAsync` 唯一漏调的是
`movementControl.SetPushCharacter(preset.pushCharacter)`，已补为
`DuckNpcSpawnRequest.PushCharacter`（默认 `true`）。

探针报告另加了「层碰撞矩阵 Character↔Character」与 `AllowPushCharacters`
两行：若前者显示"已忽略"，则"玩家能穿过 NPC"是本作既定行为而非本工具缺陷。

## 蓝图层（Phase 2）

新增一个 NPC 的成本 = 往 `Assets/Data/DuckNpcs.json` 的 `npcs` 数组加一条，
不写 C#、不建模、不打包、不改编译清单。代码召唤是一行
`DuckNpcSpawner.SpawnAsync(id, position, facing)`。

分层：`DuckNpcRegistry`（数据）→ `DuckNpcSpawner`（唯一生成入口）→
`DuckNpcFactory`（官方角色管线）/ `DuckNpcOutfitter`（装备）/
`DuckNpcMovement`（可选移动）/ `DuckNpcRuntimeMarker`（身份与清场豁免）；
`DuckNpcModule` 实现 `INPCModule` 接进 `NPCModuleRegistry` 复用场景刷新与销毁。

两个非显然选择：

- **蓝图表不用 Unity `JsonUtility`**。实机 Unity 2022.3 在「int version + 对象数组」
  的 internal DTO 上会只填 version、静默把数组留成 null（Campaign 章节表实测，
  `Campaign/CampaignContentCatalog.cs:136`），故复用 `BossRushJsonParser`；
  配套 DTO 禁字段初始化器，默认值只在 `ParseRow` 里给。
- **移动只接 `AI_PathControl` + `Seeker`，不接 `AICharacterController`**。
  后者的 `pathControl` 与四棵行为树都是 private SerializeField（只能反射 preset 掏），
  `Init()` 还会覆写音色、占技能槽、挂 Stat Modifier、注册 OnHurt 监听。
  `AI_PathControl` 字段全 public，可直接 `AddComponent` 接线，零反射零战斗面，
  且 ECM2 位移与走路动画白送。必须自补的一处是每帧刷 `SetAimPoint`，
  否则官方 `Movement.UpdateAiming` 会把朝向锁死在生成时的固定 aimPoint（NPC 会横着走）。

模块自动发现依赖 **public 无参构造**（`internal sealed` 不写显式构造即可）；
第一版在竞技场主动返回 false，避让注册中心的「随机支援 NPC 三选一」抽签，
不与哥布林/护士抢名额。

不变式由 `tests/DuckNpcInvariantGuard.py` 锁住，并做过负向测试
（逐条破坏确认都会变红）。

## 永久 NPC（模式 B）

除一次性随机 NPC 外，本链路还支持**永久 NPC** —— 常驻、每个存档长相一致、
接好感度/对话/送礼/婚姻，与羽织、叮当同一套系统。
代码在 `Integration/NPCs/DuckNpc/Permanent/`，用法见
[捏脸NPC使用手册](../../../../docs/guides/捏脸NPC使用手册.md)。

**好感度那一整套零改动复用**：`AffinityManager`、`NPCDialogueSystem`、
`NPCGiftSystem`、`NPCMarriageSystem` 及四个婚姻子交互的耦合面只有
`string npcId` + `Transform` + `INPCController` 三样，与 NPC 载体形态无关，
而 `DuckNpcRuntimeMarker` 已实现 `INPCController`。
新 npcId 对旧存档零风险：好感度整表存在单个 ES3 key `"NPCAffinity"` 里，
按 npcId 懒创建，无版本号无迁移。

**配置是数据驱动的一套类**：`PermanentDuckNpcAffinityConfig` 一个类服务所有
永久捏脸 NPC，文本全部来自 `Assets/Data/DuckNpcs.json` 的 `permanent` 子对象
（对话支持按好感度分档）。对比羽织/叮当「一 NPC 一类、900~1200 行、九成是对话字符串」，
第二只永久 NPC 的增量仍是「往 JSON 加一条」。
**故意不实现 `INPCShopConfig`** —— 不实现时商店选项自动隐藏，
正好满足"专属服务留接口但先不显示"。

**台词可以写成中英对照（`SCHEMA+`，2026-09-12 / `CR-2026-09-12-016`）**：
`dialogues`、`marriedDialogues` 与三组气泡里的**每一句**既可以是裸字符串（只有中文，老写法），
也可以是 `{"cn": "...", "en": "..."}`，两种形态能混在同一个数组里：

```json
"lines": ["只有中文的一句", { "cn": "中文", "en": "English" }]
```

老蓝图（`duck_npc_xiaoman`）一个字不用改、行为完全不变——缺 `en` 时 `L10n.T` 自动回落中文。
两条 load-bearing 细节：

- **语言在取用时解析**（`PermanentDuckNpcLine.Text` → `L10n.T(cn, en)`），不是解析时定死：
  蓝图只在载入时解析一次，而玩家可以在游戏里切语言；气泡那份 `string[]` 视图按语言缓存并在切换时重建。
- **档位判据必须看 `lines` 这个键**（`IsTierObject`），不能只看 `Kind`：台词的对照形态本身也是对象，
  只看 `Kind` 会把 `[{"cn":…,"en":…}]` 这样的单档误判成 `{minLevel, lines}` 档位数组，
  于是**整组台词静默丢失**——不编译报错、不抛异常，只表现为「这个 NPC 突然不说话了」。

天空岛的晴禾与苇白（46 条好感 / 婚姻台词）已按这套补齐英文；
结构由 `tests/DuckNpcInvariantGuard.py` 守卫，解析行为由执行回归
`tests/fixtures/PermanentDuckNpcDialogue`（162 条断言）覆盖。

### 两条硬约束

**交互必须挂专用子物体。** 官方 `InteractableBase.Awake` 会征用同 GameObject 上的
第一个 Collider 并把该 GO 的 layer 改成 `Interactable`。捏脸 NPC 根节点那个
Collider 是 ECM2 的移动胶囊、层是 `Character`(9)，挂根节点会静默打坏角色物理
（`Zone` / `DoorTrigger` / `OnTriggerEnterEvent` 的 `layer != Character` 提前 return、
ECM2 层碰撞矩阵）**且全程无报错**。
故由 `PermanentDuckNpcInteractable.Attach()` 建 `InteractRoot` 子物体承载，
并 `Physics.IgnoreCollision` 掉与角色自身碰撞体的接触。
这也是官方自己的做法（可交互 NPC 的交互挂在 `AISpecialAttachment_Shop.shop` 子物体上）。

**10 级必须打剧情标记。** 婚礼教堂的解锁判据是
`AffinityManager.HasAnyNPCEverReachedMaxLevel()`，它查的是 `hasTriggeredStory10`
标记而非当前点数。漏掉这步该 NPC 永远解锁不了教堂。

### 好感剧情（2026-10-17，`SCHEMA+`）

蓝图可选字段 `permanent.storyEvents`：每项 `{level, titleCn, titleEn, lines, rewardTypeId?, rewardCount?}`，
`level` 只能是 3/5/8/10，台词同样接受裸字符串或 `{cn, en}`。七位永久捏脸 NPC（小满与天空岛六位）每人四段，
晴禾 8 级送归航便当（500071）×1、眠苔 8 级送星苔药膏（500072）×2，其余不带奖励。

- 触发：到级后找 NPC **聊天**（不是走近自动播）。`PermanentDuckNpcInteractable.DoChat` 先算每日聊天好感，
  再 `TryPlayPendingStory`：有待播剧情就用官方大对话（`DialogueManager.ShowDialogueSequenceBilingual`）一句一屏播，
  代替本次问候气泡；一次只播一段，按等级从低往高补。
- 打标：`PermanentDuckNpcStoryPlayer` **播完才**打 `story_N`，并另记 `story_seen_N`（旧档的 `story_N` 是当年只打横幅时打的，
  缺 `story_seen_N` 时下次聊天补播）。被打断（NPC 停用、切图）不打标，下次重播。10 级首次打标时推「婚礼教堂的建造条件已达成」。
- 没配剧情的等级照旧当场打标 + 通用横幅；对话角色建不出来时同样当场打标，保住教堂判据。
- 对话角色复用角色根节点上的 `DuckovDialogueActor`（与天空岛居民对话、结婚过场同一个），已有只刷名字、保留立绘。
- `PermanentDuckNpcAffinityConfig.UnlocksByLevel` 按语言缓存，列出商店与剧情节点名（「XX的故事（一）」…），供升级横幅与好感页使用。
- 守卫：`DuckNpcInvariantGuard`（数据合法性、播完才打标、聊天先试播、`story_seen_N`）；执行回归 `PermanentDuckNpcDialogue`（解析与真实数据四段齐全）。

叮当（`GoblinNPCController.GetNextPendingStoryLevel`）同日补了 3 / 8 级两段（文案在 `LocalizationInjector_NpcUiAndItems.cs`），
走近或聊天按 3 → 5 → 8 → 10 补播；羽织原本就有四段，只在好感页补了 3 / 8 级节点名。

### 婚姻接线：一条泛化分支而非每 NPC 六处硬编码

婚姻系统对可婚 NPC 原有 6 处 `if (叮当) … else if (羽织) …` 硬编码
（教堂点生成 / 取实例 / 设站桩 / 跟随准备 / 结婚移走 / 教堂拆除）。
本链路在每处**只追加一条** `PermanentDuckNpcRegistry` 泛化分支，
一并接住所有捏脸永久 NPC，此后新增零改动；不动现有叮当/羽织分支。
`tests/DuckNpcInvariantGuard.py` 逐站点断言这 6 处都在（漏一处不会报错，
只会表现成结婚后 NPC 卡住或不消失）。

## 当前进度与后续

**Phase 1（已落地）**：家底清点、脸数据编解码、生成核心、运行时标记、F3 采集。
纯新增，默认不激活任何玩法路径，未改动现有 NPC、preset、存档 key、TypeID、本地化或 Harmony 目标。

**蓝图、永久 NPC 与移动层（已落地）**：

- 蓝图层 `DuckNpcBlueprint` + `Assets/Data/DuckNpcs.json` + Registry + 硬编码 fallback
  （按 `AGENTS.md` 4.8 的 Config 三层归位第 3 层，属 `SCHEMA+`）
- 模块层 `DuckNpcModule : INPCModule`，接进 `NPCModuleRegistry` 复用现成的场景刷新/销毁
- 移动层只接官方 `AI_PathControl` 与 A* `Seeker`，不引入带战斗行为树的 `AICharacterController`。
  `DuckNpcMovement` 自管请求版本与完成回调，取消时同时归零路径；旧成功回调不得在暂停/停用后重新驱动移动。
- 驻留与对话独立持有暂停，时间暂停优先于跟随。跟随移动中仍每 0.6 秒重规划，
  计算中的路径保留至超时，近距离停车和远距离追赶可以立即取消在途请求。
- Python guard 断言上述四条不变式不被回退

2026-09-06（`COMPAT`）移动回归：`tests/fixtures/IntegrationThirdReviewFixes/run.py` 直接执行生产
`DuckNpcMovement`、`DuckNpcRuntimeMarker` 与官方 `AI_PathControl`，覆盖晚回调、取消异常、
停用、对话/驻留交叉释放及跟随重规划。隔离执行不等于 Unity 导航实机验证。


## 2026-09-08 天空岛居民（COMPAT / SCHEMA+）

`Assets/Data/DuckNpcs.json` 登记六个稳定身份：`sky_qinghe`（晴禾）、`sky_weibai`（苇白）、`sky_fuzhou`（浮舟）、`sky_miantai`（眠苔）、`sky_zheling`（折翎）、`sky_bellkeeper`（无声钟守）。2026-09-26 起六位全部复用永久 NPC 好感、按日聊天/礼物与婚姻配置；旧版仅前两位接关系的限制已经补齐。外观使用完整固化 `faceJson`，在现有小满数据基线上编辑体色、翼色和体型，经官方基线补几何；不是已经通过 F3 导出的实机审定形象，配色与穿戴效果须游戏确认。

正式地图场景为 `SkyIslandRaid`，独立身份 `BossRush_SkyIsland`，经官方 LevelManager 重建角色；蓝图的 `scenes` 登记此场景，两个通用 DuckNpcModule 显式排除自动刷新，由地图固定落点生成。`SkyIsland/SkyIslandResidents.cs` 是显式会话 owner，先检查婚姻与已有 registry，异步生成后再次验证会话和关系，再调用共享 `PermanentDuckNpcModule.AttachPermanentParts` 并登记。既有实例不搬动、不复制；未被保留的迟到对象只销毁自己。Dispose 先关闭许可、再注销引用仍匹配的登记并回收对象，已被婚姻系统接管者交还婚姻 owner。

剧情选项挂角色专用子物体，永久角色通过 `NPCInteractionGroupHelper.AddSubInteractable` 加入原聊天/送礼组。角色根层不改为 Interactable；普通角色子交互胶囊忽略自身碰撞。眠苔可在林缘短距离走动，所有 Seeker 限制到天空岛导航。折翎与无声钟守使用 `SetVisible` 暂藏剧情体，战斗实例独立创建，并通过 `ApplyBattleFace` 使用同一张脸；隐藏不构成击杀。剧情进度、分支、任务补交由天空岛故事服务与会话交互负责，不能把实体存在当作任务事实。

验证边界：`DuckNpcInvariantGuard` 和 `SkyIslandResidentsGuard` 覆盖数据身份、显式 owner、导航与清理接线；独立场景合同及官方 DLL 回归 55 条断言通过；Windows 编译由地图整合批次执行。真实交互组、好感礼物、婚姻离岛、NPC 外观与寻路仍需游戏 smoke。
