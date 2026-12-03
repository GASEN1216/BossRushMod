# 独立联机版入口身份执行回归

运行聚合入口：`python tools/run_runtime_regressions.py --filter CoopReleaseIdentity --jobs 1`。
需要 Windows .NET Framework、本机 .NET SDK 和实际安装的 Harmony；可用
`BOSSRUSH_HARMONY_DLL` 指定兼容安装。`BOSSRUSH_COOP_ENTRY_SOURCE` 仅供稀疏副本反向验证完整源码，默认链接生产文件。

真实执行范围：完整 `Common/Infrastructure/CoopModEntry.cs` 原样编入独立 `BossRushCoop.dll`；
实际 Harmony 安装、执行及撤销官方激活入口前缀；CLR 真实 `Assembly.LoadFrom`、程序集身份和物理 Location。
宿主通过官方形状的 `ActivateMod(ModInfo)` → `AddComponent(Type)` → `Setup(master, info)` 驱动入口，
不通过私有 helper 代替启动。每个场景是新 Framework 子进程，避免上一场景的程序集缓存污染结论。

明确替身：Unity 的对象、组件、Awake/OnDestroy 调度与销毁语义，官方 ModManager 的加载/注册/关闭外壳、
ModInfo 和日志，以及仅计数/注入失败的 `BossRush.ModBehaviour` 核心。替身实现已销毁对象与 null 等价、
销毁 GameObject 连带销毁组件；核心 DLL 具有真实 BossRush 程序集和类型身份，但不运行游戏内容。
Harmony、包装器逻辑、动态加载和路径核验没有替身。测试不读取或写入游戏/玩家存档。

覆盖首次启动一次、完整 ModInfo 传递、实际核心私有 Unity 消息、重复 Setup；legacy 先启动、
核心仅提前绑定但未实例化、错误包路径、缺失核心、错误程序集身份和错误基类；Awake/Setup/停用异常；
正常关闭与直接 GameObject 销毁的幂等通知及清理。核心已载入后保留进程窄门，拒绝任何两版热切或重载；
尚未载入核心的失败撤销真实补丁并允许合法恢复。其它 Mod 仍可加载；入口不订官方全局事件，
销毁后静态窄门不持有 Unity owner。日志、完整输入 SHA 和新编译实际执行目标均留在 `Build/runtime-regressions/CoopReleaseIdentity/`。

此为 L2，不证明 Unity/Mono 的真实启动顺序、工坊双订阅 UI、资源加载或 ES3 档案类型解析；这些仍需实际游戏冷启动验收。
