# 审计模式修复执行回归

`respawn_owner` 执行真实的血猎补位请求与空场检查。覆盖零配置点、首批全失败、有存活敌人、仍有首批或补位在途、模式已退出，以及补位找不到可达地面时保留名额。

真实生产逻辑：逐字抽取丧尸 `ZombieModeRuntimeModule` 的 RunId 门、入场转存、存储/收件箱回退、回滚与顶层物品收集方法，并抽取原宿主兼容桥；直接链接生产 `RunScopedRegistry`。另直接链接 Mode H 兼容性 Registry / 真实 JSON 签名表、WavesArena 生命周期 owner；逐字抽取支援弹 builder、认证报告写出与异步诊断 owner / Cancel / Release。运行时抽取记录 SHA-256。

宿主替身：物品 / 收件箱内存模拟（不读玩家存档）、Unity 对象销毁语义、受控异步角色工厂。诊断 owner 的 UniTask 返回类型替换为 Task，方法体保持逐字；不验证 Unity AI / 物理 / 场景引擎。支援弹使用 `Projectile.cs` 中的最小 `ProjectileContext` 契约替身，只声明生产 builder 访问的字段。已核对官方定义是无构造器的结构体，`default(ProjectileContext)` 的数值字段均为 0，特别是 `damageFactorToZombie = 0`；替身不提供非零默认值，遗漏生产赋值会使三类支援弹倍率断言失败。builder 仍逐字抽取当前生产方法；官方 Projectile / Health 如何消费伤害及实际物理命中不在此夹具证明范围内。夹具不再依赖 local-only 官方反编译文件，干净检出只需仓库源码和 .NET SDK。

入口：`python tools/run_runtime_regressions.py --filter AuditModeLifecycle`。所有结果仅 L2。

WaveOrdering 子项逐字抽取真实 StartFirstWave、前期强 Boss 排序、强 Boss 集合与过滤缓存方法，覆盖关闭项不占前 20 个实际出场位、预热缓存刷新、普通 Boss 足够时龙皇不会成为第一波、多个强 Boss 的成员守恒、无间炼狱不限制强 Boss、重复启动与无可替换项。随机输入及启用资格查询、生成入口为可观测替身，不生成游戏角色。恢复原样旧排序方法时，关闭项混合池断言必须失败。

2026-09-28 补齐支援弹新增拖尾的宿主表现依赖：`ProjectileVisualHost` 只提供 Color、奖励分类色、共享材质与
TrailRenderer 的边界替身；生产 builder 与 `ZombieModeSupportProjectileTrailFx` 全类型仍逐字抽取。
对子物体触发失活后，执行真实 OnDisable，核对 Clear 与 Destroy 后普通弹复用不残留拖尾；材质缺席时
真实 Attach 早退而支援弹仍成功生成。此处没有验证实际颜色、着色器、拖尾像素、Unity 回调时序或物理命中，
也没有修改丧尸生产逻辑。

奖励执行迁移后，支援弹 builder 在 `ZombieModeRuntimeModule` 中直接执行；Tick 的掉落 / NPC 和 RunOnly 的奖励清理边界由模块替身记录，原顺序判据继续覆盖模块内部直接调用。

2026-09-22 补充：逐字抽取 Mode E 商人、Mode F 补位及金鸭雨现金生产方法，受控工厂覆盖旧请求的 null / fault / success 和后继请求交错；仅将 UniTask 返回类型与 Yield 换为 Task，其余方法体不改。商人构建/失败、补位结案和现金完成回调以可观测替身记录调用，验证旧任务不消费新局计数、不关闭新商人经济、不投放迟到现金。丧尸转存回归直接执行 RuntimeModule 生产方法，覆盖库存顺序、装备槽引用去重、仓库满与缺失时的收件箱回退、Reforge 同步/序列化/保存/销毁顺序、反向回滚、重复调用，以及第二件保存失败时先撤候选副本再返还原物；认证 owner 增加迟到失败与当前失败对照。

2026-09-25 Mode E 提取后，商人生产方法直接在 `ModeEFMerchantRuntime` 替身中执行，`ModBehaviour` 只提供静态日志替身。抽取入口跟随生产方法访问级别，不从兼容转发复制业务逻辑；既有迟到、失败与后继请求交错断言保持。

Mode F 补位提取后，`RespawnModeFBossAsync` 直接在 `ModeFRuntimeModule` 替身中执行，宿主与共享 Mode E 依赖由用例在构造时显式传入。受控工厂、会话检查和登记结果仍用可观测替身；原有旧请求 null/fault/failure/success 不消费新局计数与预留位的断言不变。

补查的 Mode D 直接链接真实 `ModeDRuntimeModule` 与 `ModeDRuntimeModule_WaveResolution`，验证退出、重开同号波次、同场景重载和销毁均失效旧闭包，以及迟到结案拒绝、等齐生成结果、活敌阻止结算、死敌清除与重复结算门。Tick 和完成效果由可观测替身提供；实际队列消费点由 `ModeDAsyncOwnerGuard` 检查。丧尸拍照直接抽取统一暂停门及暂停时钟方法，以基本 Time/CameraMode 替身验证拍照暂停与恢复，不模拟实际阶段 UI 或敌人 AI。

2026-10-25 Mode D 追加玩家死亡但清理未执行、同图主角替换、销毁连带 Health 判空，以及无玩家时捕获后补建角色的四种异步失效场景。测试直接执行生产 `CaptureValidity`；旧实现已实跑失败在死亡用例，不以模式关闭代替玩家失效。另执行真实波次结算入口，证明退出后的迟到死亡与首波未开始时不能结算第 0 波；旧实现在退出后用例实跑失败。

同轮追加只开启 `SceneLoader.IsSceneLoading`、保持原场景与玩家的用例，验证标准竞技场和 Mode D 的旧刷怪闭包立即失效。Mode D 旧门已实跑失败；此窗口发生在 `sceneLoaded` 推进代数以前，宿主 Update 早返不等于已启动协程和异步工厂停止。真实官方加载时序仍属于 L3 验收范围。

交叉复核另抽取 F3 的 TryReclaimAutotestItems / ClearAutotestSnapshotKey；物品收回器和计数器是可观测替身，仅验证门控顺序、短缺契约与失败留键，不声称测试了真实 Inventory/ES3。里程碑直接链接完整服务，核对 1–16 阶累计完整标价总额、故障重试、每帧/每阶实体预算，另验 15/16/32/33 阶数学边界及宿主 long 饱和。

AutotestBuffer 子夹具另外逐字抽取实际 CountOwnedItems / CountBufferedItems / CountInInventory、ReclaimAutotestItems、RemoveOwnedItems / RemoveFromBuffer / RemoveFromInventory 与清键流程。官方 ItemTreeData 的 rootInstanceID / entries / Count 变量由小型数据替身表达；验证 Buffer 尾部新增奖励回收、原树与无关物品保留、部分堆叠、缺主角/背包、旧快照基线不足、SaveBuffer 和物理写失败留键。只验证生产算法与调用顺序，不声称执行了真实 Unity 或 ES3。

指定仓库收回量的回归从仓库取两件、待领取区取一件，并核对两处原有的同型库存和实例。

RunOnly 清理子夹具逐字抽取 `ZombieModeRuntimeModule` 的登记、敌人 / 未知记录剪枝、单对象移除、RunId 失效及整局清理方法，并抽取宿主薄桥和 `ZombieModeRunOnlyRecord`；直接链接生产 `RunScopedRegistry.ForEachReverse`。Unity 对象替身模拟销毁后判空和 `Destroy`，宿主替身仅记录保险、效果、支援队列、事件索引、奖励 UI 与地图隔离清理动作。断言覆盖旧 RunId 拒绝登记、奖励 UI 死记录回收、对象单项移除、敌人与未知记录剪枝、失败及成功撤离清理顺序、反向回收、RunId 在记录回调前失效以及终局后账本清空；不模拟真实 Unity 场景切换与玩家存档。

2026-10-21 补充星点登记回收：连续 20 轮各创建并销毁 200 个净化点，调用真实剪枝方法后记录数恢复到仍活跃对象数量，尚未拾取及正在吸收动画的星点保留。实际开波时没有实体掉落也应调用剪枝，由 RuntimeOwnership 的生产掉落清理入口回归覆盖；不据此声明实机帧耗。

EnemyRuntime 子项逐字抽取 `ZombieModeRuntimeModule_EnemyRuntime` 的实例 ID / marker 索引与 marker 注册方法，并抽取原宿主入口、视觉复原 / 脚印释放 helper；RunId 和场景有效性门直接抽取模块生产方法。可观测 Unity 替身覆盖 stale RunId 在组件访问前早返、现有 marker 重用、marker 状态重置、比例恢复、脚印池释放、索引缓存命中 / fallback / unregister / clear，以及索引写入先于 RunOnly 清理登记；RunOnly owner 只用夹具记录登记时序并触发抽取自宿主的真实清理回调，真正 RunOnly Registry 行为仍由前述清理子夹具验证。该子项不模拟真实 AI、Unity 生命周期和游戏场景。

Zombie HUD 子项逐字抽取 `ZombieModeRuntimeModule_Hud` 的创建、显隐状态更新、销毁、文本缓存与净化点滚动方法。Unity HUD component、宿主和 RunOnly 登记由可观测替身提供；断言覆盖过期 RunId 早返、创建与登记顺序、独立实例缓存、重复显隐/销毁幂等、文本变化才刷新，以及净化点正向累计、插值、稳定停止和减少路径。夹具不创建 TMP / Canvas，不证明真实画面排版与官方 HUD 隐藏的实机效果。
撤离结算子项逐字抽取 `ZombieModeRuntimeModule_Extraction.cs` 的成功结算、净化点现金结算与官方 `CountDownArea` 成功事件分发方法。可观测替身验证现金失败时保留净化点并恢复撤离选择、现金成功后先通知战役再按停止 / 成功顺序派发并清理、成功回调重复到达不重复结算，以及缺少成功监听时按通知撤离、回基地、清理的顺序兜底；不模拟真实 `EconomyManager`、官方场景加载或 Unity 事件系统。

2026-09-25 共享商人运行时：生产 Spawn 方法用显式装配策略验证迟到请求；另抽取生产 Cleanup 与物品预热方法并链接真实 RunScopedRegistry，覆盖逆序销毁、共享商店列表清理、贝壳策略先退役、重复清理、8 次尝试分帧，以及预热中销毁旧商店、换入后继列表时的快照边界。替身模拟 GameObject 销毁连带组件和 Unity 判空，未验证真实 StockShop 生命周期或实机帧耗。

2026-09-25 后续归属：视觉复原与脚印释放 helper 从 `ZombieModeRuntimeModule_EnemyRuntime.cs` 抽取真实模块方法，宿主入口仍按生产薄桥接通；RunOnly 的地图隔离恢复动作由模块替身记录，旧宿主恢复入口抽取 `ZombieModeEntry.cs` 的真实转发。地图隔离内部行为由专用夹具负责，本套件继续约束清理顺序。

2026-09-27 独立审计修复：MerchantOwner 删除自造的 session 相等门，逐字抽取生产 E/F BeginSession、Invalidate、IsSessionStillValid、共享 gate 与 OnAwake/OnDestroy。End/Exit 的依赖在此故意保持无操作，以证明销毁安全来自生产 gate 本身；完整模式清理另由 ModeDestroyLifecycle 实跑。商人覆盖 dispose 之后才返回的 null/fault/success、直接向已 dispose owner 发请求，以及 gate 自身抛异常的回收。Unity 替身销毁 GameObject 连带角色组件并模拟假 null。

2026-10-29 保存失败补查：`f3_save_latch` 逐字抽取标记专用槽、最终回读、运行标记写 / 清、天空岛快照写 / 清、图鉴回读及日报回滚的 8 个完整生产方法，直接链接真实 `BossRushSaveFileThrottle`。官方边界替身保留私有 `saving` 字段，写盘抛异常后故意不复位；逐路断言真实保护器释放本次闩、后续子系统在同会话可继续保存、已有官方保存不会被重入或释放，且成功路径仍只写一次。覆盖快照提交 / 报告时机、失败清键恢复缓存、图鉴失败不清缓存、日报 `finally` 复位测试拒写标志与最终回读请求原有协调器。

此子项的剧情、图鉴、日报、专用槽资格与文本报告是边界替身，只验证这 8 个生产方法对物理保存结果的处理和调用顺序，不证明对应系统的真实事务或 ES3 磁盘行为。既有 `autotest_restore` / `autotest_buffer` 也直接链接真实保护器，并追加失败后同会话重试及双重失败不遗留 saving 的断言；真实游戏仍属 L3 验收。

三个 F3 子夹具共同抽取生产 `AutotestSnapshotItemIds` 并链接实际 `BestiaryItemIds`。保存闩子项核对百兽志账本拒读时不提交快照，读回成功时采集整个百兽志物品号段。还原子项核对缺少百兽志物品基线时不开始收回。账本读取结果由可控替身提供，不写玩家存档。

mode_f_rewards 执行真实撤离结算、工事寄存、击杀回血、气泡文本。宿主模拟官方提示和写入后事件两个异常点，并模拟当前上限 150、初始上限 100 的玩家。
