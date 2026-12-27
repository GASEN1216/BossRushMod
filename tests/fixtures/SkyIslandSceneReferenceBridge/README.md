# 天空岛场景桥接与黑幕恢复回归

2026 年 12 月 27 日新增阵亡结算的重载回归。真实 Harmony 绑定替身的两种 `ClosureView.ShowAndReturnTask`。非登记场景和撤离重载保持原任务实例，正常死亡不加等待帧，原任务异常必须传回。确认页结束时才撤掉加载器，跨两帧恢复，只允许原任务继续一次。切图、外部加载、退出、更换管理器和管理器销毁分别验证取消，销毁后不得触发惰性重建。此处不模拟官方死亡丢物、转向和写盘，需在隔离游戏补测。

入口：`python tools/run_runtime_regressions.py --filter SkyIslandSceneReferenceBridge`，设置现装 `BOSSRUSH_HARMONY_DLL`。Windows .NET Framework 执行真实 Harmony，编译完整生产桥接文件，不启动游戏或访问玩家存档。

Unity、场景与 UniTask 调度是隔离替身；加载器保留现装宿主的两对 BlackScreen Show / Hide、四处 NextFrame、LevelInited 查询和目标 AsyncOperation。黑幕替身保留引用计数，旧实现会在取消后留下未配对的一层。测试涵盖本次加载失败后的补偿、其他 owner 的黑幕保留、scene 绑定前取消、早期读取循环的取消与激活释放、operation 完成前不得归还资源、最终黑幕结束前不得卸载桥接。现装 DLL 的对应结构由 `SkyIslandOfficialContract` 元数据回归验证。

这是 L2 逻辑与 Harmony 接点证据；真实画面、Unity 原生场景队列与玩家输入仍须实机验证。

2026-11-13：同一共享桥按实际目标派发第二张地图的同步预载。夹具还链接生产 `ModRaidCoopTravel` 与 `ModRaidCoopTransactions`，执行起始场景更换、房间失效、不同资产拒扣、重复授权和已付款清理。准备屏障、网络与物品用可控替身，不启动原生组队投票。

2026-10-13：补齐新的原版联机到达 owner 边界，原有黑幕/激活/保存/清理断言保留。经真实 Harmony 调用官方形状的加载器，确认仅本人是客端且目标为本模块引用时，在加载器方法体之前调用 PrepareNativeArrival；外图、房主/单机和缺 runtime 不触发。这里记录实际调用和顺序，不模拟 runtime 内的租约准备；真实租约由 SkyIslandRaidLease 单独执行。运行记录完整生产桥源码和本次 exe 的 SHA-256。

2026-10-06 独立深审新增：加载替身按官方顺序实际设置两次 allowSceneActivation，覆盖目标已到 0.9、跳过全部早期 NextFrame、第二次黑幕后事件抛错。生产桥必须在首次关闭激活时登记 operation，在任务异常结束后放行原生队列，且入岛与返航均保留 pending owner。失败返航重试只抑制目标场景的新角色保存，原岛上角色与死亡保存保持原生路径。现装 DLL 的两个 setter 调用由 OfficialContract 校验。

宿主请求注销但实际场景尚在时，验证两种顺序。死亡页尚未完成就注销，原版任务应正常继续。已请求注销才收到死亡页时，仍等待临时缺席的加载器恢复。两种顺序都不由桥主动发起第二次加载。
