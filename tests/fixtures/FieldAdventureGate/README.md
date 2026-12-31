# 野外趣事入口与落点隔离回归

直接链接生产 `FieldAdventureSupport.cs`，覆盖普通出击入口、基地与模式隔离、加载与死亡、主/子场景归属、导航连通、地面/坡度/净空、玩家真实路线（`FieldAdventureRoute` 替身：走不到即作废、只在廉价判据之后查、逐档放宽每档都要求）、候选预算及无效坐标。

2026-12-01 百兽志 P7 起还覆盖五张 Mod 图的并列判据 `TryGetModRaid`：与 `TryGetRaid` 共用 `PassesRaidGate` 那一道门槛（基地、模式、切图、出发租约、主角死亡同样挡住），场景按潮闸镇、末班编组站、天空岛、望月川、万间各自的身份认并给出身份的 sceneID。五个身份类是替身，按场景名认；生产走 `ModRaidSceneBridge.IsScene` 比场景路径与句柄，这一层只有实机能证。

2026-12-22 起还覆盖按帧共享的 `TryGetRaidThisFrame`：同一帧三次调用只判一次、下一帧重判、换宿主重判，帧内状态变化时实时的 `TryGetRaid` 不受影响。

宿主替身只提供场景、角色和物理/导航查询的可控响应。它不证明官方地图实际可达性、物理碰撞或游戏内渲染；`FieldAdventureRoute` 的 A* 路径与沿路扫墙只有 L1 接线与实机能证。

运行：`python tools/run_runtime_regressions.py --filter FieldAdventureGate`。
