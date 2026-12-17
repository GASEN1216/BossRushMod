# 丧尸普通掉落联机归属回归

运行 `python tools/run_runtime_regressions.py --filter ZombieCoopDrops`。

直接提取生产 `TryDropZombieModeItemNearPosition`、`DropZombieModeItemAtPlayerFeet` 和 `RegisterZombieModeDropCandidate`，执行单机入包/超重落脚、多人尸体处共享掉落、房主本体不可用、客端禁止重复创建及过期局门控。注册对象、品质标记、原波次及清理时间保持真实方法行为。每次构建执行 fresh TargetPath 并记录生产 SHA-256。

物品工厂、背包、原生 Item.Drop 与 run-only 的最终接收器为可记录替身；本回归证明实际交付路径与次数，不证明原生跨进程同步、拾取竞争、碰撞或游戏内清理。原生同步契约另查安装 COOP DLL，最终由三端 L3 验收。

2026-12-17 联机版同步单机 v2.8.1：主线尸潮零通货删掉了 `TryDropZombieModeItemNearPosition` 与 `DropZombieModeItemAtPlayerFeet`（`ZombieModeEnemyDropInventoryGuard` 禁止它们回来），敌人掉落改为星点、精英匣与补弹。本回归改为逐字提取现行 `TrySpawnZombieModeEnemyDrop`、`GetZombieModeEnemyDropChance`、`SpawnZombieModeDeathStars`、`RegisterZombieModeDropCandidate` 与两个枚举，联机归属断言逐条迁到现行入口：单机掉落与本地钱包兜底、尸体处单份世界星点、星点创建失败走逐人点数回执而不进房主钱包、精英匣只由世界权威在尸体处造一次、清理登记保留价值 / 波次 / 时间、客端与过期局不造也不登记。

旧断言「房主本体不可用时客人的世界掉落照常」在现行入口不再有对应：掉落结算不读房主本体。旧断言「联机掉落不能悄悄进房主背包」保留，并随生产侧的联机补弹回执扩展：联机时补弹不进房主背包，每次补弹给每个活着的参与者各发一张同号 `ammo` 回执（逐字提取 `DeliverCoopZombieAmmo`），倒地者与非参与者不发；接收方逐字执行 `ApplyCoopZombieAmmo`，本局本房才合进自己的背包，过期局、别的房间与近战开局只确认不发。精英匣的创建与共享世界战利品登记、入包本身由替身记录，接线由守卫检查。
