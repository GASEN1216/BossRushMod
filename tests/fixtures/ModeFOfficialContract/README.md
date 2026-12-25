# 血猎追击官方方法兼容性

在仓库根目录执行 `python tools/run_runtime_regressions.py --fixtures ModeFOfficialContract`。需要 Windows、.NET SDK 和本机官方 Managed 目录及 Harmony，路径沿用 `Build/BossRush.rsp` 或 `BOSSRUSH_GAME_MANAGED`、`BOSSRUSH_HARMONY_DLL`。

夹具直接编译生产补丁，用官方委托和路径状态检查同帧与跨帧重派边界，覆盖新增、替换或移除回调的情况。另检查 ABPath.Prepare 的签名，读取官方寻路派发、路点跟随、AI 搜索、枪声广播与听声、弹丸初始化和碰撞、两条血条更新方法的 IL，执行真实转写，核对搜索范围查询、视角与遮挡判定、玩家听声顺序、AI 听距比较、完整碰撞查询与排序、HUD 控制器绑定及动画入口跳转。只替换 Mod 宿主与日志，不启动 Unity。结果能发现版本更新造成的指令或签名漂移，不能证明运行时补丁顺序、帧率或动画效果。
