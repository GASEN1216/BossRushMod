# 沙漠之鹰转枪模组执行回归

2026-12-22 新增。入口：`python tools/run_runtime_regressions.py --filter DeagleSpin`。

## 真实生产逻辑

- `DeagleSpinConfig.BuildModifiers`：九条修正交给官方 `ItemStatsSystem.Stat` 实算，核对身体 40、爆头 152、换弹 1.2 秒、弹匣恒为 1（叠扩容弹匣与重铸后仍是 1）。
- `DeagleSpinMotion.cs` 整份：动作曲线连续、结尾正好 720°、首尾无倾斜与下沉。
- `DeagleSpinQuest.CountsAsKill`：对的人、对的枪、打的头、在农场镇，少一样都不算。
- `DeagleSpinPersistence` 的编解码与坏档拒收、`DeagleSpinFormula` 的材料常量。

## 宿主替身与边界

- `L10n`、`LocalizationHelper`、`DonorItems` 的标签包裹各一行。官方 DLL 只读引用，不启动游戏。
- 官方枪代理、插槽、存档落盘、任务界面和画面不在这里，要在隔离副本里跑。
