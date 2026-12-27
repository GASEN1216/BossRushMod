# 客机推怪交房主

2026-12-25 新增。入口：`python tools/run_runtime_regressions.py --filter CoopEnemyShove`。

- `CoopEnemyShoveRules` 整个类：房主不收的数（不是数、无穷大、时长不为正）、太快太久压到上限且方向不变、什么时候提前补报、几个节奏常数之间的关系。
- `CoopEnemyStatusRules` 整个类：定身、停手、打湿哪些不收、太久压到上限、每位客机每秒处理多少条。

攒批、上报、房主核对来源与敌对、逐帧推动要真联机房间，不在这里核。
