# 自有内容切图幕布路由回归

入口：`python tools/run_runtime_regressions.py --filter BossRushCurtainRoute`。Windows .NET Framework 编译生产 `Utilities/Curtains/BossRushCurtainCatalog.cs`，不启动游戏、不碰存档。

真实生产逻辑：`TryRoute` 的全部判据（去自己的图按目标、出来按所在地、模式局丧尸先于 BossRush、基地里只认「正要进」的意图、回主菜单交还官方），以及资源名、印文、光照前缀与中英文案的取用。
宿主替身（`Stubs.cs`）：三个 Mod 出击图的场景 ID 常量（与生产同值）和 `L10n.T` 的双语开关。

这是 L2 路由证据。路由输入从官方 `SceneLoader.LoadScene` 前缀里读（`BossRushCurtainRuntimeModule.ReadRouteInput`），那一段与幕布画面要实机验证。
