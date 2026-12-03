# Mode H 入场时序隔离回归

2026-10-22：链接完整生产 ArenaEntry 请求驱动，并逐字抽取 custom 请求、实际 GroundZero 初始化和 ForceTeleport 回退。覆盖目标子图尚未 active、官方同次入图替换角色、AfterInit 尾部、零点、Mode E/H、已到达、跨场景/同名新实例/新角色/新请求/销毁/加载与卸载事件、丧尸 active/pending/startup 接管、加载和就绪超时、0.5 秒尾帧，以及 GroundZero 清场和 Mode E 验证子协程的取消。验证与清场的业务行为本身用有计数和 finally 的协程替身；生产调用位置、嵌套方式与 owner 驱动保持真实。构建后执行本次 TargetPath，并在日志记录 SHA-256。

2026-10-13：新赛季在真实 BeginSeasonSetup 的最前面验证实际付票回执；就绪门全通过但没有回执时必须中止，不能取得 run 或任何场景/角色租约。续赛沿用自己的恢复路径，不新增付票。

2026-10-06：增加导航扫描尚未完成的场景；即使官方主角与最终位置均就绪也不选址、不退款，A* 扫描完成且连续两帧稳定后仅接管一次。

通过 `python tools/run_runtime_regressions.py --filter ModeHSceneEntry` 执行，不启动游戏、不读取玩家存档。

每次构建逐字抽取当前生产 `OnSceneLoaded`、目标匹配、就绪调度/取消、两帧稳定判据、新赛季开局、续赛调度/完成和整个 Legacy custom 传送协程。只为独立宿主适配 `override` / `partial` 声明；续赛方法的返回声明由 UniTask 改为 Task，方法体不变。源码摘要写入 `Build/modeh-scene-entry/source-hashes.json`。

测试替身只控制 Unity 事件/帧、官方场景加载、角色/物理、原生租约与认证/持久化边界。清除 typed intent 模拟认证后正式消费；退款边界记录调用次数，不伪造玩家物品或写入存档。覆盖九图名、先 sceneLoaded 后角色创建/官方传送、Legacy 已在等待时切为 H、认证已消费 intent 后 owner 防护、替换等待/迟到旧枚举器、取消/场景/槽代数变化、销毁角色与宿主、暂停/超时、续赛等待和 Storm B0 / 冷库二次子场景传送。其余资产回归继续由 ModeHReviewFixes / ModeHRecoverySecondReview 覆盖。

这是 L2 时序回归，不证明真实 NavMesh、摄像机视野、Unity 协程/物理表现或九图完整可玩。

官方最终落点专门覆盖：当前 `InitLevel` 在 `LevelInited=true` 后仍等待 0.25 秒，执行
`mainCharacter.SetPosition(startPos)` 后才设 `AfterInit=true`。九张地图各模拟 15 个 60 Hz 帧，
期间即使主角/活动场景/子场景加载都就绪也不能取得租约；最终官方搬人及 AfterInit 后才允许。
全局 AfterInit 已真而后续子场景仍在加载的情况另测，避免两个门彼此掩盖。

2026-09-26：额外覆盖普通 BossRush 自定义落点在 SceneLoader 或 MultiSceneCore 仍加载时不移动玩家，加载完成后只初始化一次。

首次已到达时另测：不再调用 Legacy SetPosition，但仍执行一次竞技场初始化。到达标记在本夹具为替身，其生产生命周期由 EntryAndReforgeCompatibility 执行。

2026-10-15 owner 依赖同步：当前所提取的世界回调/转换或续赛方法读取真实 IsCoopWorldAuthorityCurrent；夹具同步提取该生产属性及所需原房间/原连接字段，没有恒真替身。默认离线用例保持原语义；原生 host Stop、换角色/房间和真实迟到 custom factory 的执行边界集中由 ModeHCoop 的 WorldOwner 用例验证。
