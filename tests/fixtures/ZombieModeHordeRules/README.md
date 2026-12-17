# ZombieModeHordeRules

通过 `python tools/run_runtime_regressions.py --filter ZombieModeHordeRules` 运行。

2026-12-08 丧尸模式加入尸团（尸墙、尸蛇、尸球、尸山）与四个组合技（人体炮弹、踩肩扑击、点火连爆、合围收网），设计稿 `docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md`。

**真实生产逻辑**：直接编译 `ZombieMode/ZombieModeHordeRules.cs` 全文（数值常量 + 纯函数，只依赖 System）；`ZombieModeBossKind` 由 `run.py` 从 `ZombieMode/ZombieModeModels.cs` 逐字抽取。断言出场节奏（第 1 周期只有组合技、第 7 波起每周期第 2 / 4 波、第 16 波起每个普通波、Boss 波不出、腐化 75 提前到第 11 波、第 26 波起一波两团）、前四团登场顺序与之后不重样、Boss 招牌尸团、规模与腐化放大、打散门槛、尸山分层与塌层外溢、尸蛇断节规则、尸球剥皮 / 核心开合 / 速度、缠绕半径、雪崩扇形、抛物线、组合技解锁与大块头配额。

**不在此夹具内**：编队调度、接管与放回官方 AI、假体克隆与命中壳、特效与 HUD、Boss 召集、奖励发放都依赖 Unity 与游戏进程，由 `tests/ZombieModeHordeFormationGuard.py`（接线）、正式编译与隔离副本实机验证；本夹具结论为 L2。
