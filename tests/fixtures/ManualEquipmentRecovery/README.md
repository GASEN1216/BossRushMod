# 人工实测补漏：装备恢复与召唤请求

通过统一入口执行：`python tools/run_runtime_regressions.py --filter ManualEquipmentRecovery`。

逐字抽取真实新武器登记、补配/重铸恢复、词缀资格、召唤请求代数及手持取消方法；完整链接物品 ID 与公共物品属性代码。执行三件真实 TypeID 的缺组件读档、已有 RF 增益、零耐久/磨损、重复查询，以及召唤超过 1.2 秒、换走再拿回、NPC 事件、死亡、切图、停用与销毁分支。

宿主替身只模拟基础配置覆盖、RF 差值读回、角色状态与动作调度。异步角色创建保持挂起，由测试驱动生产请求判据；不模拟 Unity 实例化、Harmony、物理、真实资源耗时或特效。属于 L2，不能代替 L3。抽取源哈希保存在 `Build/manual-equipment-recovery/production-sha256.json`。

2026-10-16 补入同文件第二个类型 `SummonStaffAllyLifetime.OnDestroy` 的真实方法，独立于主 Action 编译；主 Action 销毁必须递增自己的请求代数并取消请求，随从生命周期只能关闭爆裂闸。副本恢复旧错误时必须出现未定义 `coopSummonAttempt` 编译错误，不能由给随从补同名字段掩盖。联机请求在本离线夹具中误达时直接抛错；实际联机拒绝与 CD 恢复由 CoopContent 覆盖。

2026-10-08 合并星阙登记后，补齐其组件配置/表现依赖的宿主替身，链接生产 AstralStaffConfig 并抽取 ApplyAttributes，TypeID 使用生产 BossRushItemIds。额外验证真实注册入口登记星阙，以及缺组件实例恢复重铸、不修复磨损、重复查询不叠加；组件替身不验证 Unity 真实组件装配和粒子表现。

2026-10-25：增加霜之哀伤生产动作与管理器方法，验证慢生成跨越 1.5 秒正常收势、主动打断、离手再拿回、NPC 手持事件、死亡、加载、切图和销毁。召唤实例创建为可控挂起替身，这组验证请求资格，不证明游戏内生成速度、寻路或实际显示。执行入口改为显式构建并运行本次 TargetPath。
