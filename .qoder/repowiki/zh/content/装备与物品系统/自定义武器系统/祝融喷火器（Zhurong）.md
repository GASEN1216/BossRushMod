# 祝融喷火器（Zhurong）

2026-11-27，COMPAT。TypeID 500221，第一件**捐赠物品**（照泰拉瑞亚灾厄 Mod 的 Dedicated content）：献给「卢敖」，构想出自他。不新增存档字段或配置键。

## 玩家路径

折翎（`sky_zheling`）好感 5 级 → 永久 NPC 交互组里占他「商店」位的「折翎的兵器架」→ `ZhurongShopInteractable` → 共享 `BossRushConfirmDialog` → 60 枚背包贝壳。兑换与钟守两只匣子共用 `ReloadMetronomeTrade.TryExchangeForShells`（预留贝壳 → 背包交付 → 提交，失败释放预留），门槛共用 `ReloadMetronomeTrade.CanTradeAt`。兵器架挂在永久 NPC 身上，天空岛与婚后基地都在；折翎被挑战后本趟休整，下次出击回镜水寺，没有另挂岛上装置。`DuckNpcs.json` 的折翎蓝图登记 `500221` 5 级、库存 1，不登记好感折扣（贝壳按固定枚数，与钟守一致）。来路靠折翎自己说：问候气泡 0–4 级会提到架上那把龙头枪是封路那年从硬闯航路的人手里缴的，5 级起会说夜里的蚋刀砍不着、火燎得着，拿贝壳来换；天空岛页「夜里的云蚋」的对策清单也列了它。不进叮当商店、随机奖池，登记掉落黑名单。

## 生产调用链

- [数值](file://Integration/NewWeapons/Zhurong/ZhurongConfig.cs)：小能量弹（650，强化小能量弹 1162 同档）每发 3 股、射程 7 米；大型能量弹（918）5 股、10 米；瞄准射程 ×1.45（扇面减半由官方 `ShotAngle` 自带）。判定覆盖：官方把几股火等距排在 `ShotAngle` 里、每股只加一点逐发散布，原来 34° 扇面里股与股之间是固定的缝（小能量弹 7 米处约 2 米），画面满、判定空；现在 `ShotAngle` 取 34° − 12° = 22° 只排中心线，散布默认与上限都取 12° ÷ 散布倍数（腰射 6、瞄准 3，瞄准摆动减半），每股在自己那一格里随机摆，连续喷火时整片扇面都烧得到。`ShotAngle` 不在重铸池里；散布可重铸，洗低了火更集中，画面按实时值跟着收。每股 8 伤害、每秒 9 发、弹匣 45、换弹 3.4 秒、腰射扇面 34°、穿透 2、点燃 35%。品质 6、重量 3.2、基础价值 36000。中英说明由 `DonorItems.WithTagCN / WithTagEN` 包裹，最后一行是暗红「— 捐赠物品 —」。
- [物品配置](file://Integration/NewWeapons/Zhurong/ZhurongWeaponConfig.cs)：`RegisterGunConfigurator` 在 EquipmentFactory 处理前登记，运行时补 `ItemSetting_Gun`，经 `DragonBreathWeaponConfig.ConfigureSharedGunFoundation` 设口径、耐久与瞄具 / 握把 / 枪托 / 弹匣四个配件槽标签（根级 Muzzle/Tec 由 EquipmentFactory 挪进 `Sockets`）；燃烧效果从官方带火 AK-47（862）借，编号写死。`RefreshAmmoProfileAfterRestore` 挂在 `RegisterGunRuntimeConfiguredItem` 的恢复回调上，读档与重铸恢复后按已装弹重算股数。
- [结算](file://Integration/NewWeapons/Zhurong/ZhurongCombat.cs)：`ApplyAmmoProfile` 只改 `ShotCount` 基础值，射程不动基础值（重铸过的射程不会被弹种切换冲掉）；`AdjustStream` 在官方 `Projectile.Init` 之前按引用改好每股火的 `ProjectileContext`（伤害、穿甲、点燃几率与射程）：`ShootOneBullet` 前置在官方两个早退条件之外才登记这一股（`BeginStream`），`Projectile.Init(ProjectileContext)` 前置消费登记、核对武器编号与枪设置后结算一次（`AdjustPendingStream`），后置清登记。放在 Init 之前，丧尸模式的穿甲 / 元素奖励、云蚋弹道预判和半掩体修复这些 Init 后置看到的都是最终值，叠的加成不会被覆盖。股数超过弹种档位（丧尸模式等加弹）时平分伤害，射程按「弹种档位 / 小能量弹档位」缩放、瞄准再乘 1.45。650 与 918 都按官方小能量弹预制体的伤害系数与穿甲加成，1162 用它自己的。点燃几率：官方按弹药 `buffChanceMultiplier` 打折（650 为 0.6，918、1162 为 1.0），这里只往上补到枪面板的 35%，不压低别处加的。
- [补丁](file://Integration/NewWeapons/Zhurong/ZhurongPatches.cs)：`ItemSetting_Gun.IsValidBullet / AutoSetTypeInInventory / GetBulletTypesInInventory` 让两种口径（PWS、PWL）都能装、换弹时在两种弹之间切；`ItemAgent_Gun.TransToFire` 换弹种后刷新股数，`ShootOneBullet` 前后置登记 / 清登记，`Projectile.Init(ProjectileContext)` 前置逐股结算（没有登记时第一行返回）；`InventoryEntry.ShouldHighlight` 后置在背包选中祝融时把 PWL 弹也补亮（官方按口径字符串相等高亮）；`PostShootSound` 在循环火声可用时静音逐发枪声；`ItemVariableEntry.Refresh` 让面板「口径」一栏写出两种口径。
- [火焰弹](file://Integration/NewWeapons/Zhurong/ZhurongFlameProjectile.cs)：官方默认子弹的隐形副本作模板：伤害、穿透、燃烧、半掩体与命中判定全交给官方 `Projectile`，只关掉网格、拖尾与粒子。`hitFx` 不能清空（为空时官方撞墙退回金属弹的 `BulletHitObsticleFx`，喷火时每秒几十份），换成挂 `ZhurongFlameImpact` 的转发体：官方撞墙按 `LookRotation(normal)` 实例化它，它在 Awake 里把撞墙点交给 `ZhurongRuntime.OnFlameImpact` 后销毁自己。转发体模板挂在失活常驻父物体下，自己的 Awake 不跑。两个模板 `HideAndDontSave` 常驻、懒建一次，`ResetStaticCaches` 在卸载路径销毁。
- [表现](file://Integration/NewWeapons/Zhurong/ZhurongFlameFx.cs)：喷口引火、白热火芯外裹火焰、尾端黑烟与火星；小能量弹朱砂色、大型能量弹熔金色。开火时沿瞄准方向对墙层射线截短喷流（不穿墙），撞墙处顺墙溅火（限频 0.06 秒），喷流末端向下打地面 / 墙层射线落地火（约每秒 26 簇，打不到地就不画），暖光随火势起伏并顺火流前探到 0.35 倍可见射程。火焰锥的半角按实时的 `(ShotAngle + CurrentScatter) / 2` 画，与判定铺开的范围一致。开喷火球、松手残烟、命中火舌与火星（限频 0.07 秒）、撞墙溅火、落地火都由四个常驻世界空间发射器 `EmitParams` 发粒子，不逐次建物体。喷流朝向与官方 `TransToFire` 一样朝瞄准点。粒子走 `BossRushFxKit` 共享材质，新增的程序化形状 `BossRushParticleShape.Flame`（128 尺寸，`PetNestAuraTextures` 枚举镜像同步），不新建材质或着色器。撤掉时停发射、灯淡出，已喷出的粒子走完寿命再销毁。
- [运行时](file://Integration/NewWeapons/Zhurong/ZhurongRuntime.cs)：唯一 owner。私有布尔幂等订阅手持变化、死亡、切图与关卡初始化事件；只在主角实际手持时 `Bind`，挂 `ZhurongFlameDriver`、订阅枪的开火与命中事件；离手、死亡、切图、宿主清理统一 `Deactivate`。火声 `zhurong_ignite / zhurong_roar_loop / zhurong_tail.wav` 在绑定时查一次文件，缺失时退回官方枪声。
- [兑换](file://Integration/NewWeapons/Zhurong/ZhurongShop.cs)：确认框只写架子上的这把枪和「只收背包里的贝壳」，不讲机制；交互名 `BossRush_ZhurongShop` 随语言重注入。
- [捐赠物品登记](file://Integration/Items/DonorItems.cs)：献给谁、为什么只登记在这一处，游戏内百科与在线 Wiki 的「捐赠物品」专页逐条对应，不写金额。

## 资源

模型来自 Tripo（源 `ArtSource/Zhurong/Z2.glb`，同批 13 个候选都在该目录），`tools/zhurong_gun_import.py` 在无界面 Blender 里切掉生成时粘上的火焰片、把原点放到握把、导出 FBX 与 512 图标（原版画风三点光）；作者工程 `Assets/Editor/ZhurongBundleBuilder.cs` 打 `Assets/Equipment/zhurong_equipment`（`Zhurong_Gun_Item` / `Zhurong_Gun_Model`，贴图上限 512，Sockets 位置按导入脚本输出的 JSON 校验到 2 cm 内）。音效由 `tools/gen_zhurong_sfx.py` 程序化合成到 `Assets/Sounds/NewWeapons/`。图标登记 `production_icon_manifest`，已进图标包；资源发布清单与物品包清单同步。

## 生命周期与接线

`NewWeaponRuntime` 统一订阅、换场景、配置已加载物品、退订与五个类型的缓存清理。接线：`BossRushItemIds.ZhurongFlamethrower`、ItemFactory 与装备配置器（`EquipmentFactoryConfiguratorRegistrationGuard` 登记）、`BossRushDynamicItemRegistry`、`ModItemIcons`、本地化、掉落黑名单数据与 fallback、编译清单、TypeID 台账三处、`GameplayCoverage.json` 的 `EQ_ZHURONG`。

## 验证边界

守卫 `tests/ZhurongWiringGuard.py`（数值、结算、生命周期、来路，中英 Wiki 数字与配置一致）与 `tests/DonorItemsGuard.py`（登记表、说明标签、两处专页与物品页、不写金额），均已做反向验证。这些属于 L1/L2；股数与射程的手感、火焰与火声观感、配件与换弹、读档恢复和性能需要实机，人工清单见 `Assets/Data/GameplayCoverage.json` 的 `EQ_ZHURONG`。
