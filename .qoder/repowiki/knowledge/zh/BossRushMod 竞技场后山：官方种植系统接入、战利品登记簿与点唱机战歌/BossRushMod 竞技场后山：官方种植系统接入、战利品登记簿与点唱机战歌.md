---

**2026-09-25 现行说明：三种收成均为即时 30 秒 Boss 变身；本文早于该日期的“基地吃、下一局生效”只记录旧设计，现仅用于兼容已预备餐食。当前外观、数值与生命周期见文末三形态小节。**
kind: gameplay_system
name: BossRushMod 竞技场后山：官方种植系统接入、战利品登记簿与点唱机战歌
category: gameplay_system
scope:
    - Integration/BackMountain/**
source_files:
    - Integration/BackMountain/BackMountainConfig.cs
    - Integration/BackMountain/BackMountainUnlocks.cs
    - Integration/BackMountain/BackMountainItems.cs
    - Integration/BackMountain/GardenSeedInjector.cs
    - Integration/BackMountain/RaidMealUsageBehavior.cs
    - Integration/BackMountain/RaidMealService.cs
    - Integration/BackMountain/JukeboxTrackInjector.cs
    - Integration/BackMountain/BackMountainSeedDrops.cs
    - Integration/BackMountain/ShowcaseService.cs
    - Integration/BackMountain/ShowcaseDisplayJudges.cs
    - Integration/BackMountain/ShowcaseDisplayScanner.cs
    - Integration/BackMountain/ShowcaseTrophyCatalog.cs
    - Integration/BackMountain/GardenSiteJudges.cs
    - Integration/BackMountain/GardenConstructionSite.cs
    - Integration/BackMountain/ShowcaseInteractable.cs
    - Integration/BackMountain/ShowcaseBuildingBuilder.cs
    - Integration/BackMountain/BackMountainRuntimeModule.cs
    - Integration/BackMountain/BackMountainBossMorphService.cs
    - Config/ConfigBackMountain.cs
    - Localization/BackMountainLocalization.cs
    - tests/BackMountainStructureGuard.py
---

> 2026-09-18 已按当前实现复审。生命周期、事务、输入租约及验证细节见 `.qoder/repowiki/zh/content/高级功能/竞技场后山修复约定.md` 当日条目。下方带日期的旧修复记录保留历史背景。

## 1. 系统概述

### 2026-09-22 三设施改接官方建筑（COMPAT / SCHEMA+）

**本节之后的旧内容凡提到「战利品登记簿」「自建展示柜」「ShowcaseUI」「菜地不需要另外建造」的，都已过时。**

- 菜地：官方基地的菜地是一个 `ConstructionSite`（`GardenConstruct`，`_key = "GardenConstruction"`），付费交互父物体 `Interactparent` 默认 inactive、官方代码从不引用它，
  玩家原本没有途径建成。第一章交付后 `GardenConstructionSite.EnsureSiteOpen` 只 `SetActive(true)` 那一个父物体（判据 `GardenSiteJudges.ShouldOpenSite`，必须排在 `GardenSeedInjector.EnsureInjected()` 之后），
  付款 / `wasBuilt` / 存档全走官方，Mod 只读官方键 `ConstructionSite_GardenConstruction`（守卫禁止写）。官方将来默认打开或直接建成 → 自动 no-op。开门单向，关总开关不回滚。
- 展示柜：自建柜退役（`ShowcaseUI.cs` 删除，`ShowcaseBuildingBuilder` 只在老档已建过时注入，互动只提示）。官方「陈列柜」能建，但要先建比特币矿机并完成任务 940「玩具收藏家-2」，前置没满足时建造菜单直接隐藏（2026-11-19 更正 09-22「废弃建筑」旧结论），它只收带 `ShowCase` 标签的物品；后山用的是枪械展示架与假人，Mod 枪甲自带槽位标签，不补标签；`ShowcaseTrophyCatalog` 只判哪些 Mod 物品算战利品
  （枚举源 `BossRushDynamicItemRegistry`），`ShowcaseDisplayScanner` 订阅场上各官方 `Showcase.Item.onSlotContentChanged`（未解锁 / 局内零订阅），
  `ShowcaseService.ApplyDisplaySnapshot` 把「官方柜里实际摆着的 Mod 战利品」整体覆盖为陈列（判据 `ShowcaseDisplayJudges`：去重、按品质降序、截 8 件；公式不变，上限 +21%）。
  存档 `BossRush_BackMountain_Showcase_v1` 新增可选 `sourceVersion`（缺失 / 0 = 老登记簿，2 = 官方柜实摆），`schemaVersion` 保持 1（升版会让老档永久写保护）；老登记簿只在基地找到官方柜时被覆盖。
  Dev 探针 `SHOWCASE_OFFICIAL_PROBE` 实测：Gun 架 12 槽 `Gun`、假人 7 槽按装备类型、皮肤柜壁纸 / 摆件。
- 点唱机：不改代码；`BackMountainStructureGuard` 加三条防回归断言（CR-2026-09-18-025）。
- 征程基地侧目标 `garden_built` / `trophy_displayed` 的事实由 `BackMountainRuntimeModule` 注册进 `CampaignBaseObjectives`（依赖方向不变），关开关 / 销毁时撤销。
- 守卫 / 回归：`BackMountainStructureGuard`、`BackMountainPlayabilityGuard`、`ShowcaseHealthSnapshotGuard`（未改仍 PASS）、`BackMountainLifecycle`（判据穷举、快照事务、迁移、提供者登记、飘字延后）、`ContentTransactions`。


竞技场后山是「两局之间做点别的」的基地侧循环，三个设施由鸭王征程的章节 token
逐个解锁（第 1 章→菜地、第 2 章→展示柜、第 3 章→点唱机）。

它是全 mod 第一个**大量复用官方现成闭环**的系统：菜地直接接官方种植，
点唱机直接往官方曲目列表追加，两处都是 public 字段/静态查找，零 Harmony。
2026-09-26：点唱机曲目改为三首（龙裔挽歌、幽影回廊、天空岛主题曲；该曲 2026-09-30 更名为「人鱼湾」/ Mermaid Bay，作者洛克王国），文件是 `Assets/Sounds/BGM/` 下
-16 LUFS 的 ogg。此前两首直接用 Boss 战的 -25 LUFS 氛围循环，比官方曲目（约 -12 LUFS）小 13 dB，
在基地环境声里几乎听不见，被玩家反馈成「放不出来」；游戏自带 FMOD 离线实测两首 wav 都能正常解码播放。
点唱机仍需交付征程第三章才解锁（或 ModConfig 后山全解锁开关）。

「后山」是叙事包装，不做新场景——设施就摆在基地。

总开关 `backMountainEnabled` 属于**默认内容，恒为开启**（见
`Config/ConfigContentSystemSwitches.cs`）；而 `BossRush_BackMountainUnlockAll`
是**旋钮**不是内容开关，照常注册进 ModConfig UI，给的是「不跟剧情走、直接玩后山」
这个玩家偏好，默认 false。两者性质不同，别一起撤掉。

## 2. 关键文件与职责

| 文件 | 职责 |
| --- | --- |
| `BackMountainConfig.cs` | 常量单点：建筑 ID、两个存档 key、cropID 前缀（四个冻结契约）、设施↔章节映射、展示柜格数与造价 |
| `BackMountainUnlocks.cs` | 解锁读侧：现查征程契约（**不缓存**）、幂等订阅实时事件、UnlockAll 旁路 |
| `BackMountainItems.cs` | 六件物品（种子×3 + 出击餐×3）定义表、克隆兜底注册、本地化、出击餐使用行为挂载 |
| `GardenSeedInjector.cs` | 往官方 `CropDatabase.entries/seedInfos` 幂等注入作物与种子；棘轮策略 |
| `RaidMealService.cs` | 旧档已预备出击餐的兼容读取、挂 Modifier 与局末清理 |
| `BackMountainBossMorphService.cs` | 三种新食用统一即时 30 秒 Boss 变身，保留玩家生命、装备与碰撞 |
| `RaidMealUsageBehavior.cs` | 三种果实即时变身；主玩家可在局内食用，读条失效保留果实 |
| `JukeboxTrackInjector.cs` | 往官方 `BaseBGMSelector.entries` 幂等追加 mod 战歌 |
| `BackMountainSeedDrops.cs` | `partial ModBehaviour`：三个自定义 Boss 的种子掉落，接在掉落箱协程末尾 |
| `ShowcaseService.cs` | 战利品登记簿：TypeID 集合持久化 + 品质加成计算 + Modifier 挂/摘 |
| `ShowcaseUI.cs` / `ShowcaseInteractable.cs` / `ShowcaseBuildingBuilder.cs` | 面板 / 交互（骨架在共享的 `Interactables/BossRushBuildingInteractableBase.cs`，本文件只声明 key、标签、解锁条件与打开面板） / 建筑注入 |
| `BackMountainRuntimeModule.cs` | 宿主回调唯一落点：dormant 契约、幂等 bootstrap、场景级设施刷新 |

## 3. 架构与设计约定

### 3.1 菜地：官方种植系统的接入成本极低

2026-09-23 收获去向核查（SAFE）：原版与 Mod 作物都由官方 `Crop.Harvest` 送入基地仓库，优先并入已有堆栈，正常入库没有提示。满仓时到「马蜂自提点」的「待取件」列表领取，按钮叫「发送至仓库」（英文 `Package Pickup` / `Send to Storage`）。本机官方作物库的 23 条作物产量均为 1，后山三条产量为 2；本轮没有确认实际丢物，只补充玩家说明。详细调用链与异常边界见 `.qoder/repowiki/zh/content/高级功能/竞技场后山修复约定.md` 的同日核查记录。

官方 `CropDatabase` 的两张表 `entries`（`List<CropInfo>`）与 `seedInfos`
（`List<SeedInfo>`）都是 public，可以运行时直接追加。注入后官方种植 UI 会自动把
我们的种子列进可选列表（`GardenViewCropSelector` 用 `CropDatabase.IsSeed` 过滤背包）。

**为什么不需要植物模型**：`Crop.RefreshDisplayInstance` 用的是
`ItemAssetsCollection.GetPrefab(resultNormal)` 的 ItemGraphic——作物在地里长什么样，
就是它产出物品的样子。所以食材物品注册好了，作物外观自动就有了。
这是整个菜地方案成本极低的根本原因。

**顺序硬约束 + 棘轮策略**：`Crop.RefreshDisplayInstance` 对 `GetPrefab` 的结果
**没有空检查**，产物 TypeID 未注册时会在官方代码里 NRE。因此食材物品必须先于任何
菜园场景加载完成注册；且一旦玩家种下过 mod 作物，存档里就有了引用，此后注入不再
受开关回退影响（棘轮标记 `BossRush_BackMountain_GardenRatchet_v1`），把破档面缩到
「卸载整个 mod」——即使那样也不会崩，`Crop.Initialize` 找不到 CropInfo 会早退。

**为什么占六个 TypeID 而不是像遗种蛋那样一个号 + KV**：官方按 `SeedInfo.itemTypeID`
认种子、按 `CropInfo.resultNormal` 发产物，两边都是裸 int，认不了 KV。

### 3.2 旧档出击餐兼容：官方 Buff 不跨场景

`CharacterBuffManager` 没有存档，角色对象每场景重建，在基地吃下的 Buff 进图就没了。
所以「出击前吃、下一局生效」必须落存档：食用时登记一条待生效记录，下一局
`LevelManager.OnAfterLevelInitialized`（官方 `BuildingEffect` 给建筑加成用的同一时机，
本 mod 的 `SetBonusManager` / `DragonSetBonus` 处理「已穿戴装备进入游戏」用的也是它）
再挂 Modifier，清理走 `RuntimeStatModifierTracker.RemoveAll`。
同一时间只保留一条，后吃覆盖先吃。以官方 raid ID 和槽位识别一次出击，换区保持当前餐，结束/死亡/换槽清理。

**挂载时机是硬约束，不能退到 `sceneLoaded`**：官方主角由
`LevelManager.CreateMainCharacterAsync` **异步**创建，`SceneManager.sceneLoaded`
那一刻 `CharacterMainControl.Main` 未必就绪；additive 加载也可能保留现有角色。在场景回调里挂加成会静默失败
且没有重试，玩家侧表现为「饭吃了没效果」「登记了不加血」。
因此模块把两类刷新拆开：设施注入走 `OnSceneLoaded` 并在关卡就绪补试，
角色加成（出击餐 Modifier、展示柜加成）走 `OnAfterLevelInitialized`；
模块若在关卡初始化之后才 bootstrap，用 `LevelManager.AfterInit` 补一次。
（CR-2026-08-31-001 / -002 修复。）

### 3.3 展示柜是「登记簿」而不是储物柜

最初设计是「存进去才有加成」，但那会逼玩家在「留着这把传说武器」和「换几个百分点属性」
之间二选一。绝大多数人会选前者，于是整个系统没人用。改成登记制之后，玩家带着战利品来
登记一次，东西照样归自己，加成来自「你确实打到过它」。收集与炫耀的驱动力保留了，
机会成本没了。附带好处：不需要动任何物品消耗/归还的 API，也就没有丢件的风险。

加成按品质给：每高于 Q4 一级 +0.5% 最大生命，八格全满额外 +5%，上限约 +21%。

**收藏缓存必须按槽隔离**：收藏是按槽存档的内存缓存（`ShowcaseService._displayed`）。
不隔离的话，同一次会话里从 A 档切到 B 档，A 档的收藏会在 B 档继续生效，
并在 B 档登记时把「A 档收藏 + 新条目」整体写进 B 档存档——永久污染。
两道防线：运行时模块订阅 `SavesSystem.OnSetFile` / `OnSaveDeleted` 调
`ShowcaseService.NotifySlotChanged()`；缓存自身也带槽位烙印，
`EnsureLoaded` 每次比对 `SavesSystem.CurrentSlot`，对不上就自失效重读
（与 `CampaignPersistence` 同款纪律）。（CR-2026-08-31-004 修复。）

### 3.4 解锁状态不得缓存

征程侧按契约在**读档装载 token 时不发事件**（那不是新授予）。若后山把查询结果缓存
下来，读档后就永远停在「启动瞬间的答案」上——玩家上次通关解锁的菜地，重进游戏后消失。
正确做法是每次现查（O(1) 哈希），并在每次场景加载时重新评估。
由 `tests/BackMountainStructureGuard.py` 断言。

### 3.5 注册顺序

后山 bootstrap 要订阅征程的解锁事件，而 host 按注册顺序回调，
因此 `BossRushRuntimeModuleRegistration` 里**征程必须排在后山之前**。

## 4. 物品与 TypeID

| TypeID | 内部名 | 中文 | 说明 |
| --- | --- | --- | --- |
| 500062 | DragonSeed | 龙裔之种 | 龙裔遗族掉落（25%），种出龙息果 |
| 500063 | EmberSeed | 龙皇焰种 | 焚天龙皇掉落（25%），种出焚心椒 |
| 500064 | PhantomSpore | 幽魂孢子 | 幽灵女巫掉落（25%），种出幽影蘑菇 |
| 500065 | DragonFruit | 龙息果 | 局内食用：30 秒龙裔 Boss 外观变身，保留玩家血量与装备 |
| 500066 | EmberChili | 焚心椒 | 即时 30 秒龙皇形态：焰爆、近战强化与火免 |
| 500067 | PhantomMushroom | 幽影蘑菇 | 即时 30 秒女巫形态：完整幽灵与镰刀、快速镰斩与移速 |

全部走克隆兜底注册（零新增 bundle，照 `RelicEggConfig`），并登记进
`BossRushDynamicItemRegistry`——漏登记会让重启后它们退化成官方 FallbackItem。
自定义 cropID 为字符串 `BossRush_Crop_<seedTypeId>`，不占 TypeID 序列。

三种收成都走 `BackMountainBossMorphService`，模型替换结束后按计时恢复玩家默认模型；变身不改玩家
装备树和生命，只有旧档已预备餐食走兼容兑现。具体手感仍需 L3；三形态数值在 `BackMountainBossMorphService.TryGetProfile`，
旧档餐食与展示加成分别仍在 `RaidMealService` / `ShowcaseService` 的常量。

## 5. 冻结契约

- 建筑 ID `bossrush_backmountain_showcase`
- 存档 key `BossRush_BackMountain_Showcase_v1`、`BossRush_BackMountain_RaidMeal_v1`
- cropID 前缀 `BossRush_Crop_`（进玩家存档的菜地格子）
- 棘轮键 `BossRush_BackMountain_GardenRatchet_v1`

前四条由 `tests/BackMountainStructureGuard.py` 钉住字面值，登记见 `docs/contracts.md` §3。

## 6. 既有文件触点

| 文件 | 改动 |
| --- | --- |
| `LootAndRewards/LootAndRewards.cs` | +1 行 `TryAddBackMountainSeedLoot(inv, bossMain)`，接在掉落箱协程末尾（额外掉落，不顶掉既有战利品） |
| `Integration/BossRushDynamicItemRegistry.cs` | 六件物品的 FallbackLoader 登记 |
| `Integration/BossRushIntegration_StartAndScene.cs` | 本地化注入 + 早期建筑注入 |
| `ModBehaviourRuntimeModules.cs` | 注册单实例，排在征程之后 |

## 7. 风险（必须实机验证）

1. 官方 Garden 三连：`GameplayDataSettings.CropDatabase` 非 null 时机、基地 Garden
   实例存在性、注入后种植/生长显示/收获全流程。失败时先核对恢复标记与注入时机，继续复用官方系统。
2. mod 作物在卸载 mod 后的老档残留（`Crop.Initialize` 找不到定义会早退，仅 L1；未实机证明卸载后的完整表现）。
3. `BaseBGMSelector` 追加时机与官方只存 index 导致的曲目移位（官方机制本身如此，
   mod 条目固定追加在官方之后）。
4. 展示柜建筑注入全链（照日报报箱已趟平，仍需实机过一遍）。

## 8. 2026-08-31 登记与餐食持久化收口

展示柜可从当前手持或 Armor/Helmat/FaceMask 等穿戴槽登记，物品不被收走；菜地种子与全部
后山餐食都排除在战利品外。登记写入返回 bool 并回读 JSON，官方正在保存或回读不一致时
撤销刚加入的 TypeID，不再显示成功后重进丢失。

出击餐在基地、非种子且已识别时才允许使用；存档忙由登记层拒绝并补偿官方扣量，不能在二次 CanBeUsed 阶段拒绝。登记与消费都
回读核对。2026-09-18 起先完整挂载 modifier，再结算登记；任一步失败摘除刚挂的效果并保留餐食记录，
避免同一份餐跨多局重复生效。2026-09-18 起，旧档陌生 ID 保留原值，不应用加成，也不自动清除。

## 2026-09-04 焚心椒的换弹加成用了不存在的 stat key

兼容分类：COMPAT。Finding CR-2026-09-04-008。

`RaidMealService` 给焚心椒挂的是 `ZombieModeStatNames.ReloadSpeedMultiplier`，
但 `"ReloadSpeedMultiplier"` 在官方反编译源码里**零命中**——把
`ZombieModeStatNames` 全部 12 个常量逐个校验，只有这一个不存在。
官方真名是 `ReloadSpeedGain`（`CharacterMainControl` 的 `reloadSpeedGainHash`），
而且早就定义在同一个文件里、丧尸模式的利弊与突变路径用的就是正确的那个。
`RuntimeStatModifierTracker.TryAdd` 走 `GetStat` 拿到 null 后静默丢弃，
所以「焚心椒：换弹速度 +10%」这条从来没有生效过。

同一行上方的 `MoveSpeed` 也是死 key（Animator 参数名），
只是效果被并列的 `RunSpeed`/`WalkSpeed` 兜住了，删掉该行无行为变化。

修复：改用 `ReloadSpeedGain`，删掉幽灵常量本身与死 `MoveSpeed` 调用。
同一个幽灵 key 还让丧尸模式的「换弹速度」属性奖励一起失效，一并修正。
保留 `ZombieModeStatNames.MoveSpeed` 常量——`ZombieModeProductionReadinessGuard`
要求它存在，丧尸模式另有两处带 Walk/Run 扇出兜底的用法仍在用。

回归守卫：新增 `tests/StatKeyExistenceGuard.py`，把 `ZombieModeStatNames` 每个常量值
对 `鸭科夫源码/` 做存在性校验（零命中即红），并单独判「MoveSpeed 挂给 Stat Modifier
却没有 Walk/Run 兜底」（`Animator.StringToHash("MoveSpeed")` 这类正确用法放行）。
这条守卫落地当天就自动抓出了 Mode F Boss 加速的同类缺陷（CR-2026-09-04-009）。

章节来源：`Integration/BackMountain/RaidMealService.cs`、`ZombieMode/ZombieModeTuning.cs`、
`tests/StatKeyExistenceGuard.py`。

## 2026-09-04 审核修复

**展示柜加成不再在开局等于零。** 官方进局治疗发生在 `ShowcaseService.ReapplyBonuses` 之前，
治的是**加成前**的上限；随后抬高 MaxHealth，玩家于是每次进局都差着展示柜那一截血，
加成在开局形同虚设。现在抬上限前先判断玩家是否满血，是则同步补到新的满血；
**只在原本满血时补**，避免变成「收藏一变动就免费回血」。

**三种种子与三种出击餐（500062-500067）已登记掉落黑名单。** 此前九个新 TypeID
全部不在黑名单里，而日报签到池只按该黑名单过滤，许愿台的 `gift` / `healing` 两类
更是把 `Special` 列进 `requireTags`——带 Special 的自定义物品能从那两类进池。

## 2026-09-04 深度复审修复

`COMPAT`。展示柜按存档槽建立写屏障：不存在 key 才初始化可写空收藏；空载荷、未知版本、反序列化/读取错误保持只读，禁止登记覆盖原 key，换槽重新分类。

种子和出击餐配置首先清除克隆来源的 UsageUtilities、旧行为和使用事件；种子解绑使用入口，餐食只挂 RaidMealUsageBehavior。官方 CA_UseItem 在 Use 返回后无条件扣一份，登记失败时通过 Count KV 预补一份抵消扣减（包含满堆与最后一份）；登记写/读回异常尝试恢复上一餐登记，不把 UI 提示失败误判成登记失败。该段描述旧餐食实现；2026-09-25 起新食用改为局内即时变身，旧档已登记餐仍兼容兑现，见文末。

章节来源：`Integration/BackMountain/ShowcaseService.cs`、`Integration/BackMountain/RaidMealUsageBehavior.cs`、`Integration/BackMountain/RaidMealService.cs`、`Integration/BackMountain/BackMountainItems.cs`。


## 2026-09-05 出击餐完成阶段补偿

`COMPAT`。官方 `UsageUtilities.Use` 在使用完成时会再次调用 `CanBeUsed`，而 `CA_UseItem.OnFinish` 随后无条件扣一份。`CanBeUsed` 保留基地、内容启用与餐食身份门禁，但不能用瞬态 `SavesSystem.IsSaving` 拦掉 `OnUse`：使用开始后若变成存档忙，仍要进入登记层拒绝分支，由 `finally` 预补 Count KV 抵消官方扣量。登记成功仍只消费一份，种子与陌生物品仍不可食用。

`tests/fixtures/ContentTransactions/run.py` 保留上述官方二次检查调用顺序，覆盖最后一份、满堆、登记拒绝/异常及重试成功；实际场景切换中断和 Unity 使用动画仍需实机 smoke。

## 2026-09-05 展示柜满血采样顺序（COMPAT）

`ReapplyBonuses` 必须在摘除旧 modifier 之前读取当前生命与旧最大生命，再按收藏重新挂加成；只有原本满血且新上限更高时才补满。例如原上限 102、当前 101 是受伤，新增收藏后上限 102.5，当前生命仍为 101。不能先摘成基础上限 100 再把 101 误判为满血。首次入场原本 100/100 时仍补到新上限，保留开局加成的完整收益。

玩家缺失、设施锁定或收藏为空仍摘旧加成；读取生命失败时只禁用补血，不影响加成刷新。重复刷新不叠加、不重复补血。收藏存档和数值保持不变。

章节来源：`Integration/BackMountain/ShowcaseService.cs`。验证：`tests/ShowcaseHealthSnapshotGuard.py`、`tests/fixtures/ContentSecondReview/` 的四种生命状态与清理/失败分支；真实角色 stat 事件和血条更新仍需游戏内 smoke。

## 2026-09-06 建筑注入器归属收口（D-1）

`SAFE / COMPAT`。报箱、征程公告板、后山展示柜、遗种巢的建筑实现分别归 `DailyReportMailboxBuilder`、`CampaignBoardBuilder`、`ShowcaseBuildingBuilder`、`PetNestBuilder` 四个模块类型，各自持有创建它的 `ModBehaviour _owner`。原有 init、early、restore、notes、slot-change、cleanup 入口保留在 `Integration/IntegrationHostCompatibility.cs` 薄转发；同一宿主内复用模块实例，既有场景装配顺序、事件退订、恢复协程和清理义务不变。

官方建筑反射绑定共用 `Common/Buildings/BuildingInjectionHelper.cs`，包括查询失败结果的一次解析缓存。模型包围盒、shader 与碰撞体工具共用 `Common/Buildings/BuildingModelHelper.cs`；报箱经 owner 的只读模型属性借许愿台现有缓存，加载/卸载仍归许愿台。基地重绘保留唯一 ModBehaviour 协程，由模块显式请求。没有更改建筑 ID、prefab 名、造价、建造条件或官方存档格式。

验证：`tests/ContentBuildingOwnershipGuard.py` 与 `tests/fixtures/ContentBuildingOwnership/run.py`。实际共享反射工具和宿主桥的执行回归覆盖反射契约、容器赋值、调用顺序与 owner 隔离；不替代 Unity 旧档建筑恢复和建造交互 smoke。实现总述见 `.qoder/repowiki/zh/content/架构设计/内容建筑模块归属.md`。


## 2026-09-11 收藏升级入口与失败恢复（COMPAT）

展示柜的八格生命加成按品质计算，旧 UI 只有登记入口，先填满八件 Q5 后即使获得 Q8 也无法升级。
每个已登记行现在提供「替换」「撤销」按钮；替换优先使用当前手持战利品，否则使用第一件符合要求的穿戴物。
底部明确说明选择次序及物品不消耗。长名称单行省略，品质与两个动作独立排列。

`ShowcaseService.CanReplaceRecord` 复用统一物品校验，只略过空位要求；自产种子/餐、低于 Q5、
已在柜中的同 TypeID 仍拒绝。`TryReplaceRecord` 在同一格原位变更后只写一次，失败恢复原 TypeID；
Store 在 Save 已改官方缓存但回读失败时恢复此前 JSON，避免向玩家报告失败后又在下次保存时写入新记录。
现有最大生命公式、八格容量、物品与存档 key/schema 均保持原值。

验证：`BackMountainStructureGuard` 验证可见按钮到服务的接线；`tests/fixtures/ContentTransactions/run.py`
直接执行完整服务，覆盖满柜升级、拒绝非法替代品、写失败/回读失败/重新加载与撤销。未运行游戏，实际中英文
布局、鼠标交互与加成更新仍需实机确认。


## 2026-09-17 满箱种子不丢失

BackMountainSeedDrops 经共享 InteractableLootboxInventoryHelper.TryAddExtraItem 入箱：空位复用、满箱扩一格、失败回收未挂载实例，成功才记录掉落。龙裔/龙王专属奖励也复用该 helper，收藏在交付成功后记录。BossRewardDelivery 的满箱、容量失败、挂载前后异常和门控用例为 L2，原掉率与种植、出击餐数值不变；实际搜刮与收获待 L3。


### 2026-09-23 收获完成横幅（COMPAT / WIRE+）

owner 追加要求收获时提示玩家。`GardenHarvestNoticePatch` 对官方 `Crop.Harvest` 内唯一的 `Cost.Return → Forget` 调用插入任务观察，保持原发货、清格和异常链。正常完成后通过共享 `ShowBigBanner` 显示「已收获 名称 ×数量」与「请到基地仓库查看；满仓部分在马蜂自提点领取」，原版及 Mod 作物都适用。此前「一般没有提示」只描述官方原行为，现在由 Mod 补上。

不订阅 `onHarvest`：该事件在异步发货完成前就可能触发。观察器只快照产品 ID、数量和 owner/主角/槽/场景，完成后现取本地化名称；不再读取已回收的 Crop。发货失败无成功横幅，切图、换槽、卸载及停用后的迟到任务不提示，原 Forget 仍消费异常。单次收获只追加一次提示，数字文案不会被共享横幅的静态去重吞掉。没有逐帧查询或新存档字段。

### 2026-09-25 三形态收成与收获入口（COMPAT / WIRE+）

上文「所有作物进仓」是此前行为。现对官方 Harvest 唯一 Return(false, false, 1, null) 的第二个 bool 插入按作物类型的判断：后山三种产物优先进背包，放不下沿官方仓库/快递；官方原作物不变。Harvest 前缀先验证后山产物注册与 prefab，资源未就绪则保留成熟作物而非清格。发货仍只有一次，原 Forget 消费异常，提示仅在发货完成后出现。临时背包 / 满仓行为仍须实机。

三种收成都由 `BackMountainBossMorphService` 即时变身 30 秒，共用一份角色 owner、计时和退出清理。龙息果为龙裔真实盔甲，枪械/近战 +30%、火免，8 米前方约 70 度龙息，24 火伤/0.8 秒；焚心椒为龙皇真实盔甲，枪械 +15%、近战 +50%、火免，6 米全周焰爆，36 火伤/1.2 秒；幽影蘑菇为 `Cname_Ghost` 模型（只把模型子节点放大到女巫配置的 2 倍）和正式镰刀 500044 纯外观，近战 +40%、跑/走 +20%，5 米前方 120 度镰斩，32 物理伤/0.65 秒。真实射击和近战事件均只排队，下一次 Update 结算；过滤友军、墙遮挡并按 Health 去重。

女巫完整模型与镰刀复用已有资源：镰刀 Handheld prefab 在 inactive staging 下克隆，禁用外观克隆的 MonoBehaviour/Collider，再挂 RightHandSocket，复用 PrepareRuntimeHoldAgentVisual 修复渲染。玩家真实武器继续运行，只隐藏 renderer，临时手势退出后恢复；装备/持握变化事件安排一次延迟刷新。官方 SetCharacterModel/OnMainCharacterSetted 会改写根与受击 CapsuleCollider，特别 Ghost 可能禁用受击，因此切换前快照 enabled/radius/height/center，切换后立即全部还原。无需新资源包，不把 Boss AI 或装备词条绑到玩家。

CharacterItem、装备树、当前和最大生命保持原样。计时用 deltaTime，暂停不扣时；到时、死亡、换主角、过图、停用和卸载均移除临时 modifier 与订阅，正常主角恢复原捏脸。变身期间拒绝重复食用，资源缺失或使用失败补偿官方扣量。旧档已经登记的出击餐仍由 RaidMealService 按原表兑现、结束时清理，新食用不再写这条存档。Jeff 的提示同步为携带收成并在战斗中食用，避免切图立即浪费形态。

两项专属守卫与收获执行夹具覆盖 L1/L2 接线、任务顺序和缺资源保护；变身的模型挂点、龙息物理判定和真实收成数量仍属 L3 待验。

### 2026-09-26 食用失败保护与成功攻击边界（COMPAT / WIRE+）

官方食用的第二次 CanBeUsed 失败后不调用 OnUse，但 CA_UseItem.OnFinish 仍扣一份，原 OnUse 补偿覆盖不到。因此在原 RaidMealUsageBehavior 文件加入果实专用 Harmony 前缀：在扣量入口校验实际使用者是主玩家、场景和变身资格仍有效，失效则保留物品。真正进入 OnUse 后启动失败，继续用原 Count KV 补偿，满堆也不丢。官方 OnUpdateAction 之后仍正常 StopAction。

官方 CharacterMainControl.OnAttackEvent 在动作被拒时也触发；果实能力现改订阅同一角色 CA_Attack.OnAttack，只在成功开始近战时排队，按原 action 实例退订。射击、伤害、范围、冷却、30 秒和退出恢复不变。

实际 DLL 同时核对收获的背包失败→Return 送仓→满仓进入自提缓存。BackMountainMorph 执行真实服务/前缀，覆盖三果实 1/20 堆叠、读条期间失效、无效近战及现有属性/伤害/清理；GardenHarvestNotice 执行真实补丁包装；JeffQuestFlow 只读 DLL 的调用与跳转契约。证据为 L1/L2，未启动游戏；报告与人工步骤见 `docs/reports/reviews/2026-09-26-Jeff任务与果实生产审查.md`。

## 2026-10-18 地下子场景的陈列快照（COMPAT，L1/L2）

[ShowcaseDisplayScanner.RefreshForScene](file://Integration/BackMountain/ShowcaseDisplayScanner.cs) 只在官方 BuildingArea 实例真实载入后扫描陈列并覆盖保存快照。地下区等没有建筑区的子场景不以空列表清掉基地展示架/假人的加成；回到已加载建筑区后仍按现有实际陈列重新计算。

[BackMountainLifecycle 的 Scanner 子回归](file://tests/fixtures/BackMountainLifecycle/README.md) 执行真实完整扫描器，核对缺失、未载入和正常载入边界；去掉门控后真实反例转红。真实跨场景属性表现仍需 L3。
