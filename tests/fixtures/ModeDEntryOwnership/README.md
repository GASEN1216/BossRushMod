# Mode D 准入 owner 回归

2026-12-21 创意工坊拆分版：`InventoryEntry` 工程连真实 `BossRushEntryPackGate`、`BossRushPacks`、归属表与缺包提示。临时目录写核心的 `edition.json`（没有内容包）后，脱干净带船票也判普通 Boss Rush；到场开局（`SetupBossRushInDemoChallenge`）带营旗或宿命回响信物各提示一次「需要订阅」，其它时机、没带入场物都不提示；换回合集布局后 Mode D 准入恢复。`NotificationText` 是记录推送的替身。反向破坏门控四处都转红。

2026-10-07：同组第二个工程直接链接生产 `ModeEntryInventory`，逐字执行真实 `DetermineBossRushEntryMode` 和船票查询；容器替身仅提供官方物品/槽位。覆盖背包仅带发布船票、注册未就绪/失败、装备与狗子背包阻断、移除阻断后重新判定，不再只靠库存替身核对白名单参数。把生产回退改回 868 会在真实库存遍历路径转红。

直接编译完整生产 `ModeDRuntimeModule.cs` 与 `ModeDRuntimeModule_Lifecycle.cs`，逐字提取当前宿主的 `TryStartModeD`、`StartModeD`、裸体检查及船票查询薄桥。验证风险门 → Mode E 互斥 → 裸体检查 → 真实 StartModeD 的顺序，所有拒绝分支、两段异常边界、初始状态清理、配置读取、物品 / 敌人池 / 开局装备 / 变异 / 路牌顺序及调用实例身份。包含 Awake 前调用，避免把原来捕获的空状态异常移到宿主转发之外。

替身仅覆盖外部风险服务、库存读取、Unity 类型、装备池、变异、路牌和 UI 边界，记录调用并允许注入异常；没有替换准入或启动实现。实际 Unity 场景调度、物品资源与玩家存档不在此夹具范围。生成目录保存生产源 SHA-256。

经 `python tools/run_runtime_regressions.py --filter ModeDEntryOwnership` 运行。`BOSSRUSH_FIXTURE_OUT` 可将生成工程和构建产物写入独立验证目录。

2026-10-06：未注册 ID（0 / -1）按已发布船票 500001 进入，正 ID 继续取运行期注册值；库存替身核对传入的真实白名单参数，旧 868 回退会让准入失败。
