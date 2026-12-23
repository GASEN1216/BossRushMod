# 危险试用品委托异步生命周期回归

入口：`python tools/run_runtime_regressions.py --filter PrototypeCommissionLifecycle`。

完整提取当前生产 `DangerousPrototypeCommission` 模块和数据类型，执行真实接取、异步对话收尾、完成提交、场景/存槽回调和清理。覆盖正常完成、重复交互、旧交互体、切槽事件及无事件槽位漂移、加载、死亡、主玩家替换、关卡替换、NPC/选项销毁、模块销毁，以及取消后开启新对话再收到旧回调。

宿主替身包括 Unity 对象、对话服务、好感、NPC 交互组与内存持久层。对话替身故意忽略取消并延迟返回成功，验证业务 owner 自身能够拒绝过期回调；持久层只记录写入槽号，不读取或写入玩家存档。Unity 销毁模拟假 null 与根对象连带组件销毁。该夹具不验证官方对话画面、真实磁盘写入或游戏存档流程。

2026-12-22 起还覆盖叮当报到：叮当不在时连跑 120 次检查，场景扫描次数必须是 0（`FindObjectsOfType` 替身只计数）；好感不够不挂、隐藏的不挂、只挂一次，叮当销毁后换到另一位，切图后重挂。

局内借测直接提取生产 `TryCreateEntries`、`TryAttachGoblin` 与 `ClearEntries`。替身模拟试验台持续找不到落点。用尽 15 次机会后，迟到的同区域叮当仍能挂上借测选项。后续检查保留同一选项，切区时验证对话取消、退组和新区域重新挂入。

加载开始用真实模块所订阅的 `SceneLoader.onStartedLoadingScene` 替身事件驱动，期间不调用模块 Tick，与宿主加载时跳过模块 Update 的门保持一致；销毁后检查订阅归零。

每次用独立目录显式构建并只执行本次 TargetPath，保存生产源码 SHA-256 与结果日志。反向验证见 `negative_probes.py`。
