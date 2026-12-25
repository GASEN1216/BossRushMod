# 装备能力动作：落地判断、暂停地面约束与飞行升降

本夹具直接链接生产 `EquipmentAbilityAction`、`EquipmentAbilityConfig`、`ReflectionCache`、`CA_Flight`、`FlightConfig`，实跑能力动作里每帧要用的三件事（CR-2026-12-24-MEM07、MEM08）：

- **落地判断**：读当前角色移动组件上的官方属性 `Movement.IsOnGround`；角色换了移动组件、动作换了角色都读新的；官方属性抛异常、没有移动组件、没有角色时当作不在地面；两万次调用不分配托管内存；冷却靠它收尾。
- **暂停地面约束**：调到当前角色的移动体 `ECM2.CharacterMovement.PauseGroundConstraint` 上，时长原样传到；换角色跟着换；没有移动体、没有角色时不调不抛；两万次调用不分配托管内存。
- **飞行升降**：官方移动体的 `velocity` 是只读的 ref 属性，缓存时就不留它；每个物理帧靠改位置升「竖直增量 × 步长」，不抛异常、不碰速度属性、不分配托管内存；再走一遍生产的起飞、飞一帧、停下整条链。

真实生产逻辑：上面五个文件的全部代码，包括按名字找移动体类型、用反射取 `Movement.characterMovement` 私有字段、飞行的体力与加速度计算、平台与云雾的建和收。

宿主替身（`HostStubs.cs`）：Unity 的对象 / 组件 / 向量 / 时间 / 按键，官方的 `CharacterActionBase`、`CharacterMainControl`、`Movement`、`ECM2.CharacterMovement`、`Health`，以及 Mod 的日志、音效、云雾特效和飞行管理器。官方类型的成员形状照官方程序集的元数据写（`IsOnGround` 公开只读、`characterMovement` 私有字段、`velocity` 只读 ref 属性、`PauseGroundConstraint(float)` 公开）。

它不验证的事：官方移动体的真实物理（落地、重力、地面约束怎么起作用）；飞行按键（没有飞行管理器实例，走备用键）；游戏内嵌 Mono 的反射行为（那里反射读 ref 属性直接抛 `NotSupportedException`，.NET 上是读得到、写的时候抛；两边的旧代码都是每个物理帧抛一次异常再回退）。这些看 `FIX_TRACKER.md` 同名章节的实机记录。

运行：`python tools/run_runtime_regressions.py --filter EquipmentAbilityMovement`。
