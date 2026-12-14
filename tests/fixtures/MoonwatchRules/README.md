# 望月川规则回归

链接生产的状态数据解析、出击抽签、搜刮档位、DL-06 撤离阶段与记账位、卷扬机计时与航点判定。输入是手写的最小 states.json 样本。无 Unity 场景，不代替实包节点、碰撞与寻路验收。

在仓库根运行 `python tools/run_runtime_regressions.py --filter MoonwatchRules`。

可选私有输入中，BOSSRUSH_MOONWATCH_PROTOTYPE 指向 v0.5 的 states.json，BOSSRUSH_MOONWATCH_NEXT_EXPORT 指向 v0.5.1 导出目录。两者同时给出会分别验证，不替换旧版计数。后者检查三段塌方、原木、22 块门板、三灯的角差、两侧爬梯、人防出口和主图所有格心。BOSSRUSH_MOONWATCH_CONDITIONS 与 BOSSRUSH_MOONWATCH_NEXT_CONDITIONS 可分别提供 conditionSets、groupTiles 和 cases（每条含 selection、open）作谓词对照，夹具用合成块而非实包。实际几何、动件姿态、灯光和角色行走另在隔离副本验证。
