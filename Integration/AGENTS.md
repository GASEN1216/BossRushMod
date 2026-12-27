# Integration/AGENTS.md — 集成层专项规则

> 先读根目录 `AGENTS.md`。本文件只记录 `Integration/` 独有的约束。官方 API 的静默失败类陷阱见 `docs/contracts.md` §7.1。

## 职责边界

`Integration/` 是内容集成总线：动态物品与装备、NPC（含捏脸 NPC `NPCs/DuckNpc/`）、商店、游戏内 Wiki、好感度与婚姻、重铸、词缀锻造、鸭皇图鉴、日报、竞技场后山、新武器与套装、死亡亡魂、Boss 专属资源，以及天空岛物品（`SkyIsland/`；岛上运行时在 `SkyIsland/`）。

## 新增物品 / 装备要接的地方

漏掉任何一处都**不会编译报错**，只会在运行时表现为「有代码拿不到」或「拿到了是坏的」。逐项清单与参考实现见 `docs/guides/新增物品代码接线清单.md`（local-only），最少过这几项：

1. **TypeID**：取 `docs/contracts.md` §1 的下一可用号，同时更新 contracts §1、根 `AGENTS.md` §4.3、`docs/reference/Bossrush使用物品ID表.md`（`TypeIdLedgerGuard` 交叉核对）。常量放 `BossRushItemIds`，不散落魔法数。
2. **配置器**：在 `Integration/Items/ItemContentRegistry.cs` 的 `RegisterItemContentConfigurators()` 里登记。「注册 TypeID」和「登记配置器」是两件事，漏后者就是只注册不配置（`ContentRegistryGuard`）。
3. **动态注册**：`BossRushDynamicItemRegistry` 登记注册计划（bundle，或无专属模型时的克隆兜底）。漏了，重启后玩家手里的物品会退化成 `FallbackItem`（`BossRushDynamicItemRegistryGuard`）。
4. **本地化**：`DisplayNameRaw = "BossRush_*"` 注入中英文，并挂进 `InjectLocalization_Extra_Integration()`（根 §4.4，`LocalizationInjectionGuard`）。
5. **数值**：设 `item.Value`（不设 NPC 商店标价 0）；有耐久的装备加 `EquipmentHelper.AddRepairableTag`；配置器可能被重复调用，挂 Modifier 用幂等的 `EquipmentHelper.EnsureModifierOnItem`。
6. **掉落黑名单**：自定义物品默认登记 `Config/LootBlacklistRegistry.cs` 与 `Assets/Data/LootBlacklist.json`（`LootBlacklistDataRegistryGuard`）。黑名单只挡随机奖池，专属掉落、商店、奖励箱不查它；`Special` tag 挡不住随机奖池。
7. **获取途径**：至少一条玩家实际走得到的产出（商店、掉落、奖励、配方、剧情）。「类型存在」不等于「拿得到」，编译和守卫都查不出零获取途径。
8. **资源部署**：新 bundle 登记进 `tools/resource_release_manifest.json` 的 `bundles`（`compile_official.bat` 结尾由 `tools/Deploy-ResourceBundles.ps1` 按它部署并校验 SHA-256，游戏目录出现清单外的 bundle 会让构建失败）；新的 JSON / PNG 目录才需要在 `compile_official.bat` 部署段补 copy 行（`Assets/Sounds` 整树已自动复制），否则只在作者本机能用。装备 / 物品包还要登记 `tools/item_bundle_inventory.json`（UnityPy 回读的根 Item 与模型名、文件 SHA-256），`DynamicItemInitialization` 回归按它核对注册计划的来源；只放模型、物品靠运行时克隆的包写 `items: []`，审计要有对应的纯模型包分支，不能放宽成「没有根 Item 也算」。`tools/item_bundle_inventory.py` 按本地现有的包重写整张表，在缺私有包的工作树里别整份跑，只按它的 `inspect_prefab_roots` 补那一条（保持排序与 CRLF）。
9. **Wiki**：玩家可见的内容同步 `WikiContent/{zh,en}/`（规则见 `wiki-site/AGENTS.md`）。
10. **图标**：PNG 放 `Assets/Items/<图标名>.png` 并登记 `tools/production_icon_manifest.json`；图标名只声明一次——有定义表的模块写在定义表（经模块的 `IconNameOf` 交出），其余写进 `Integration/ModItemIcons.cs` 的 `LegacyIconName`。prefab 一律经 `BossRushDynamicItemRegistry.Publish` 注册，由它在 `AddDynamicEntry` 之前套图标；配置器和界面不写 `Item.Icon`、不按路径读物品图标，界面要图标调 `ModItemIcons.ForType`（`ModItemIconGuard`）。其它按路径取的图（UI 插图、建筑图标、贴图）一律调 `ModSprites.Get`，拿到的是借用对象、调用方不销毁，不手抄压缩包 / 散图回退（`ModSpritesGuard`）。官方切图开始时取图缓存会放下借来的压缩图，没人引用的由引擎回收（`UiArtSceneReleaseGuard`）；要跨图用的图自己拿住引用，预热别指望缓存留到下一张图。

内容设计上，每件新东西写清「从哪来 / 拿来做什么（卖钱不算）/ 串到哪条系统线」，功能重叠的拉开定位。
新增物品的出售途径优先分配给主题贴合的自定义 NPC，不默认全部加入叮当商店；永久捏脸 NPC 可通过 `permanent.shop` 配置接通通用商店，未配置者不自动获得库存。
分配前核对普通构建的实际生成入口、所在场景的商店 UI 与婚后迁居；示例蓝图或 Dev 探针不能作为唯一获取证明。天空岛居民缺席时按岛上规则接装置兜底。

后续新增商品不放进叮当商店（唯一例外：500108 回火液，owner 2026-10-12 点名放进叮当商店与叮当好感奖励，因为它与叮当的冷淬液成对）。优先按角色背景分配给已有可结婚的自定义 NPC，实际核对该角色的商店与婚后基地入口；不能把「可结婚」视为「已有可用商店」。独立出击地图不保证有 `StockShopView`，兑换店可复用共享弹窗与已有物品事务。玩家在岛上与婚后基地应使用同一套商品、价格及货币口径；只读背包的货币须在商品说明里写清。

## 自定义头盔与装备尺寸

- `EquipmentModel` 根节点保持单位变换。官方 `ChangeEquipmentModel` 清零根节点位置/旋转，不清缩放；轴向、尺寸与佩戴偏移只改网格子节点。
- 头盔以 `tools/helmet_fit_profiles.json` 为唯一校准数值源，登记源网格 bounds、源上方/正面及子节点绝对变换。先核对轴向，再按盔壳校准；长角/帽绳/飘带拉偏的整体盒中心不能当佩戴中心。参考龙王/龙裔的佩戴关系，不照抄 Scale。
- `python tools/helmet_fit.py --sync` 同步至作者工程，`HelmetFitUtility` 在生成时绝对赋值，不能把偏移重复烤入 FBX。新头盔或源网格尺寸改变须更新校准，缺登记或与源资源不符时构建失败。
- 头盔走 `HelmetFitBundleBuilder`，天空岛模型生成保留校准调用，全量 `DuckovBundleBuilder` 打包前验证。构建后运行 `python tools/helmet_fit.py --check` 与 `python tools/run_guards.py --filter HelmetFit`，再核对包内姿态和部署哈希；缺作者工程的 PARTIAL 不是资源通过。
- Unity 导入 FBX 时 X 取反：Unity 的 (x, y, z) = Blender 的 (−x, z, −y)，外观不镜像。离线在 Blender 里算给 Unity 的包围盒、头盔 `meshCenter`、左右不对称件的偏移都要把 x 取反；`meshCenter` / `meshSize` 取减面、清理之后的最终网格（构建器按导入后的 `Mesh.bounds` 比，容差只有尺寸的千分之二）。
- 克隆官方物品换成 Mod 模型：头甲走 `EquipmentFactory.TryBindLoadedEquipmentModel`；枪走 `TryBindLoadedGunModel`——克隆源官方枪自带有效的 `ItemGraphic`，`InjectItemGraphic` 默认见到有效图形就跳过，要带 `forceReplace`；近战走 `TryBindLoadedMeleeModel`。验收看「换上了」（prefab 的图形就是包里的模型），不只看「包载入了」。
- 护甲按胸腹与肩臂活动范围、背包按贴背面、面罩/耳机按脸部与两侧定位，不套统一尺寸或偏移。实际头型和动作仍需 owner 试戴；固定资源无法保证极端捏脸均无穿模。教程见 `docs/guides/头盔佩戴与装备尺寸校准.md`。

## NPC 姓名与角色视野

- NPC 的完整对话一律接共享 `DialogueManager` 和官方 `DialogueActor` / `DialogueUI`，不得另用确认弹窗模拟人物交谈；台词、选项与后续提交分开，实际会话 owner 才能响应取消。具体规范在 `Common/UI/AGENTS.md` 与 `docs/architecture/官方能力复用与自定义地图接入规范.md`。

- 自定义友好 NPC 的姓名交给官方对话 / 商店 owner；`NPCNameTagHelper` 只兼容登记与显式语言更新。不为姓名新建 `Health`、常驻屏幕标签，或克隆 `HealthBar` 后绕过其 `Hidden`、镜头前后和 `FadeGroup` 控制。不要按第一 / 第三 / 俯视角分别打补丁。
- 装备与近战模型经 `EquipmentFactory.EnsureModelSubVisuals` 补缺失的 `CharacterSubVisuals`；模型子树建好后才 `SetRenderers()`，已有组件及其缓存交原 owner 管理。官方装备 / 手持挂载不会自动补此组件，枪的 `BuildAgent` 有自己的补齐流程。运行时近战重新设层、材质和渲染状态后，以 `characterModel.SyncHiddenToMainCharacter()` 收尾。
- 独立 NPC 模型与沙暴等角色外的附加外形，建好渲染子树后装配 `ModEntityFogVisibility`，复用角色已有的官方迷雾源；不能以改友好阵营、停用整只角色或关闭 AI / 碰撞来隐藏模型。技能收尾只恢复技能自己的状态，不调用 `CharacterMainControl.Show()` 清掉迷雾的 `Hidden`。
- 官方 API 的具体陷阱见 `docs/contracts.md` §7.1；对应守卫为 `tests/NPCNameTagHotPathTransformGuard.py`、`tests/ModEntityFogVisibilityGuard.py`，执行回归为 `SkyIslandInteraction` 与 `ModEntityFogVisibility`。离线验证不证明实际迷雾遮挡和各视角观感。

## 其他规则

- 装备走 `EquipmentFactory`，物品走 `ItemFactory`，不要绕过工厂手写注册。
- 想让原版地图击杀也掉落，挂 `CharacterMainControl.OnDead` 前缀并补齐 defer 协议（`docs/contracts.md` §7.1，`ExtraBossDropDeferGuard`）。
- 新增 NPC 优先实现 `INPCModule`，由 `NPCModuleRegistry` 自动发现，不往 `InitializeAffinitySystem()` 里堆特例。永久捏脸 NPC 写 `Assets/Data/DuckNpcs.json` 蓝图（`DuckNpcInvariantGuard`）。
- 礼物、好感、商店、婚姻复用 `Integration/Affinity/`、`Integration/NPCs/Common/`、`Integration/Wedding/`；台词走 `Integration/Dialogue/` 的 `DialogueManager`。
- 事件订阅要有幂等的 owner 与退订路径（根 §4.6）；静态缓存类提供 `ResetStaticCaches()`；新子系统的状态放自己的 RuntimeModule（根 §4.15）。
- 表现层（特效、粒子、光）写独立类型，不往 `ModBehaviour` partial 上加；程序化粒子材质复用 `RingParticleEffect.GetSharedParticleMaterial()`。
- 装备专属的预热、轮询、对象池只在主玩家实际手持或穿戴时启动（根 §4.12）。
- 持久化复用共享实现：落盘走 `Common/Lifecycle/BossRushSaveCoordinatorEngine` 与 `BossRushSlotJsonStore`，嵌套 JSON 走 `Common/Data/BossRushJsonValue`，不再建第二套。新存档 key 用 `BossRush_` 前缀，读取要兼容旧档。
- 捏脸 NPC 的台词每句可以写裸字符串或 `{"cn": …, "en": …}`，两种能混排。档位判据看 `lines` 键，不能只看 JSON Kind，否则 `[{cn,en}]` 单档会被误判成档位数组、整组台词静默丢失（执行回归 `PermanentDuckNpcDialogue`）。
- 击杀触发的技能：`Health.OnDead` 回调里只做过滤与调度，结算延后到协程；每个系统只保留一个订阅点；嵌套死亡用深度计数或「结算中」标志门控；首跳只认 `!isFromBuffOrEffect` 的直接击杀。
- 建筑交互体继承 `Interactables/BossRushBuildingInteractableBase`，子类只声明交互名、日志前缀、交互组标签、标记高度、可交互条件与完成动作。
- Boss 子目录新增文件遵循 `docs/architecture/BOSS模板约定.md`；旧 Boss 不强制重构。
- 自定义武器的运行时参数由 `Integration/BossRushIntegrationRuntimeModule_Initialization.cs` 的 `RegisterCustomWeaponRuntimeConfigs_Integration()` 登记；`Integration/BossRushIntegration.cs` 保留 `RegisterCustomWeaponRuntimeConfigs()` 兼容转发。
- 各子系统的本地化放 `Localization/<子系统>Localization.cs`，挂进 `InjectLocalization_Extra_Integration()`；台词语言在取用时解析（玩家能在游戏里切语言）。
- 玩法系统总开关默认恒开，只暴露调参旋钮；鸭生无常默认开启并允许手动关闭；新增 ModConfig 键要登记白名单，否则热更新静默失效（`ModConfigOptionChangeGuard`）。
- 游戏内 Wiki 书由 `Integration/WikiContentManager.cs` 解析 `WikiContent/`：只认标题、粗体、列表、行内代码、链接与单行 `[tip]` / `[warn]`，不认图片和表格（详见 `wiki-site/AGENTS.md` §2）。

## 验证

- `python tools/run_guards.py --changed-only`，然后 Windows 编译（命令见根 `AGENTS.md` §2）。
- 名称不是 `*BossRush_*`、图标不是白底问号、商店价格、掉落与使用行为只能实机确认；没实机就写明。

## 原根规则 §4.16：新增内容

### 4.16 新增内容：可以加，但要接得上

新物品、新系统、新 TypeID、`SCHEMA+` 的存档与配置扩展、重打 AssetBundle 都是正常开发手段，不需要事先申请；需要 owner 签字的只有 §10 的破坏性事项。要求在于做完整：

- 每件内容写清「从哪来 / 拿来做什么（卖钱不算）/ 串到哪条系统线」。功能重叠的拉开定位，不为新增而新增。
- 「有代码」不等于「拿得到」：零获取途径、入口没接线、配置器没登记，编译和守卫都查不出来。交付前从玩家入口读一遍到生产逻辑，能写成守卫或属性测试的写上。
- 存档扩展走 `SCHEMA+`：新字段可选、旧档读出有合理默认值、掩码与版本同步。持久化复用 `Common/Lifecycle/BossRushSaveCoordinatorEngine` 与 `BossRushSlotJsonStore`，不再复制状态机。
- 重打包会把作者工程当下的全部资产一起发出去：打包前确认作者工程里没有别人未完成的改动，打包与部署后按 `SkyIsland/AGENTS.md` §6 核对。
- **贴图导入设置属于交付内容**：作者工程里的 `TextureImporter` 才决定玩家看到什么，PNG 多大不算数。物品 / 装备 / 图标 128–512（最多 512），立绘、横幅、海报最多 1024，并关掉 `crunchedCompression`（只压磁盘、不省显存，quality 50 在近距离看的图上是可见块状噪点）。口径与批量修正见 `tools/apply_unity_texture_policy.py`，守卫 `tests/UnityTextureImportPolicyGuard.py`。改完必须在 Unity 里重新导入并重打相关 bundle 才生效。
- **头盔佩戴校准是资源契约**：EquipmentModel 根节点保持单位变换，校准写在网格子节点；官方挂载只清位置/旋转。轴向与盔壳定位逐件核对，不按整体 bounds 统一居中。数值唯一源 `tools/helmet_fit_profiles.json`，经 `tools/helmet_fit.py --sync` 和作者工程 `HelmetFitUtility` 应用；生成不能覆盖或重复烤入偏移，打包须校验与回读。新增/换网格同步校准表；专项规则见 `Integration/AGENTS.md`，守卫 `HelmetFitWiringGuard`、`HelmetFitPolicyPropertyTest`。
- 作者工程与 Unity Editor 的路径不要写死：统一走 `tools/unity_project_path.py`（`BOSSRUSH_UNITY_PROJECT` / `BOSSRUSH_UNITY_EDITOR` 优先）。写死路径在工程搬家后会让「找不到就跳过」的守卫**静默变成永远 PASS**。
- 交付记录里写的「本轮不加 TypeID / 不改存档 / 不重打包」只描述那一轮的范围，不是长期规则。
