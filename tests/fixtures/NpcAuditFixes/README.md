# NPC 与交易审计修复执行回归

通过 `python tools/run_runtime_regressions.py --filter NpcAuditFixes` 运行；无需启动游戏或访问玩家存档。

2026-10-29 补充：好感关停链接真实 `BossRushSaveFileThrottle`，宿主替身按官方行为先置 `saving=true` 再注入磁盘异常。验证异常不泄漏全局保存闩、已采集的好感缓存保留，且已有外部保存时不重入、不释放他方的闩；旧生产入口在保存闩断言实跑失败。

好感管理、解码、日报存储与协调器、NPC 文本配置和 actor 工厂直接链接生产源码。寄存事务、婚礼资格与场景判据、重铸按钮收费入口，以及阿稳扫箱「开启下次扫箱」的整箱寄快递（`CourierService.BufferItemsSilently` 静默入缓冲、一次落盘、一条汇总横幅；只寄扫箱产出的物品，玩家塞进箱子的东西退回背包；快递站未就绪时退回逐件交付、交付失败保留旧箱）按原文逐次抽取；产物及源文件 SHA-256 写入 `Build/runtime-regressions/NpcAuditFixes/`。

宿主替身提供内存存档、可控恢复任务、经济账户、官方快递站缓冲（`PlayerStorageBuffer`，Instance 可置空模拟 Awake 前）与横幅计数，以及 Unity 已销毁对象等于 null 的语义。工程目标框架是 net8.0。重铸资格与收费入口为生产逻辑，随机数值修改算法由成功/失败结果替身隔离；这套用例验证先后顺序、补偿和 owner，不替代算法属性测试或游戏实机。UI 渲染、物理拾取和 Harmony 实际挂载仍须 L3 验证。

2026-11-19：寄存事务用的 UniTask 替身改为本夹具自带的 `AsyncHost.cs`。原先从 `SkyIslandDialogue/Stubs.cs` 截取 `namespace UnityEngine` 之前的一段借用，v2.5.0 那边删掉 UniTask 替身后 Transactions 组编不过，从 2026-11-13 起一直红。

护士用例直接编译铃铛入口及共享寻路回调，按原文抽取寻路推进和治疗报价、收费、退款。替身控制寻路完成状态、移动终点、当前场景、血债和账户；覆盖寻路失败与部分路径、玩家离开原落点、过图回调、超时可重试、实际抵达后的 180 秒冷却，以及血债期间清减益但保留原血量。
