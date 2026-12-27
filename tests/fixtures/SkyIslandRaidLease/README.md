# 天空岛官方独立出击租约回归

直接编译生产 SkyIslandRaidLease.cs，SceneLoader、Unity Scene/AssetBundle 与角色死亡状态使用可控替身。
覆盖加载中宿主消失、迟到官方关卡装配、等待实际 scene 卸载和官方加载完成、死亡任务所有权、
返航失败重试、准备/装配错误清理。测试不启动 Unity，不修改玩家存档，不能替代实机切图与死亡验收。

2026-10-06 独立深审补充：原样抽取 `SkyIslandSession.DispatchReturnIfReady`，检查尚未收到岛图 sceneLoaded 的失败返航不会循环重载基地；会话其余清理用边界替身，资源保留与最终释放仍执行真实租约。另覆盖官方异常主动取消、原生 operation 完成前禁止重试、岛图已被幕布卸载后返航失败仍由租约重试，以及重试启用目标场景快照保护。此前三个缺陷均以旧生产方法实跑转红，修后通过；抽取方法 SHA-256 写入 `session-return-source.json`。

加载时钟回归直接执行生产租约：官方“点击继续”停留超过 120 秒或两小时仍可继续，点击后实际加载卡住仍超时，陈旧提示与取消状态不延长预算。提示文字与激活顺序已对照本机官方 `SceneLoader.LoadScene` DLL；Unity 加载、按钮与时钟仍为替身。

运行：`python tools/run_runtime_regressions.py --filter SkyIslandRaidLease`。

2026-12-25 两个资源包：假包照官方包头造，里面写的总长等于文件长度。覆盖场景包、观感包各自缺文件、只剩半截、空文件、全零、断在包头里、只剩 git-lfs 指针，都不放行，并点对是哪一个包。本机 `Assets/` 里有真包时，再用同一份生产代码量真包；没有就写明 SKIP。观感包打不开时，`StepPreparation` 当场抛错，这时还没订阅场景事件、没领初始化令牌、没开始加载；走完一趟、半路取消、岛自己先卸过这三条路，观感包都只卸一次。包能不能打开由替身的开关决定，没有执行 Unity 真正的读包。

2026-10-08 入场恢复补充：完整链接 `SkyIslandSessionEntry`，原样抽取 Build 的场景读入 / 激活等待与预热驱动，以及生产 Safe / TickFault。验证 A* owner / data 延迟、既有扫描忙、错误即时取消、独立激活超时、可选步骤释放、预热 Current 与 Build 上层取消、owner 显式取消及二次释放幂等。租约覆盖失败提示只在成功回基地、黑幕后消费一次，重试保留首次原因。每次构建使用独立目录，只执行 MSBuild 返回的本次 TargetPath，并留存源文件与产物 SHA-256。Unity / UI / GPU 仍为边界替身，不证明实机画面和切图通过。
