# AchievementRuntime

通过 `python tools/run_runtime_regressions.py --filter AchievementRuntime` 运行。

直接编译完整的 `AchievementTriggers.cs`、`AchievementRuntimeModule.cs`、宿主兼容 Hooks 与 `AchievementMedalItem.cs`。另外抽取当前根装配语句、原销毁槽位的成就清理及 Manager/Icon 重置语句、宿主 Update 在 gameplay gate 到模块分发之间的语句、View 的独立 Update 与 CloseIfOpen、勋章 TypeID/存档键/默认库存常量。生产查询字段不设替身默认值，通过真实绑定语句装配。

覆盖初始化及两次 Popup 请求顺序、异常初始化后原外层路径、同实例注册、实际退订先于缓存重置、Medal 原独立订阅时机、重复清理、Legacy 引用去重、Mode G 三元组去重及会话隔离、玩家事件门、Health 重绑和销毁、快捷键实时读取与官方界面门、加载时关闭现有面板并拒绝快捷键、初始化未完成/死亡/销毁门、无面板清理不创建实例、下一场景恢复、勋章注入幂等、库存保存、跨槽缓存失效与失败 fallback。

Unity/输入、事件源、成就统计及落盘服务、商店和资源为记录替身。宿主 gameplay gate 的输入由用例显式设置，实际早退/模块分发执行生产语句；View 的失效检查和不创建实例的关闭入口执行生产方法，最终关闭请求由替身记录，真实模态租约释放、Manager/Tracker 的持久化内部实现、真实 Steam 弹窗、完整库存和场景行为不在本夹具范围。Unity 替身模拟 destroyed-null 和销毁 GameObject 连带销毁组件，场景销毁为必经用例。生产源 SHA-256 写入对应构建目录；结论属于 L2。
# 2026-10-13 执行证据

运行入口显式构建到本次新建目录，解析真实 TargetPath 后执行该文件并记录 SHA-256；不复用旧 bin 可执行文件。联机个人交付边界与成就生产 owner 的接线由各自夹具验证，本夹具不证明真实多人奖励实物已验收。
