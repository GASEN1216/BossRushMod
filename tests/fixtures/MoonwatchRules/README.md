# 望月川规则回归

链接生产的状态数据解析、出击抽签、搜刮档位、DL-06 撤离阶段与记账位、卷扬机计时与航点判定。输入是手写的最小 states.json 样本。无 Unity 场景，不代替实包节点、碰撞与寻路验收。

在仓库根运行 `python tools/run_runtime_regressions.py --filter MoonwatchRules`。

有私有导出时，在 PowerShell 里指定 v0.5.2 白模目录。夹具同时读取上一级的阶段 5.3 `navigation.json`。

```powershell
$env:BOSSRUSH_MOONWATCH_NEXT_EXPORT = (Resolve-Path 'ArtSource/Moonwatch/export').Path
python tools/run_runtime_regressions.py --filter MoonwatchRules
```

无须导出即可检验厂房转子落点，含现场堵门点 (533, 32.487)、通道两侧和机组段可落点。留印格的合成输入检验位边界、行边界、半开坐标边界以及缺失、长度错误和非 0/1 输入。

私有导出覆盖三段塌方、原木、22 块门板、三灯的角差、两侧爬梯和人防出口。生产条件解析器按实际导航块复核反向索引。夹具还会对照机制表和导航表，检查观测室四层的 9 条有向连接、单向限制和落点，并从各层格场确认全部 75 条连接的落点在默认态可走。留印查询逐个比对实际 5.3 的 6,912,000 个格心，核对 325,309 个留印格，并以 .NET 当前线程分配计数确认查询循环零分配。

实包读取先校验原始 `TextAsset.bytes` 的 SHA-256，再验证格式并压成每格一位。会话持有的留印表载荷从 6,912,000 字节降到 864,000 字节，少 5.77 MiB。`PlayableDirector` 继续引用包内 `TextAsset`，读入和压位期间仍有临时原字节数组。Unity 分配器保留及进图峰值需用游戏进程测量。

`BOSSRUSH_MOONWATCH_PROTOTYPE` 可另指向 v0.5 的 `states.json`。两套输入同时给出时分别校验。`BOSSRUSH_MOONWATCH_CONDITIONS` 与 `BOSSRUSH_MOONWATCH_NEXT_CONDITIONS` 可分别提供 `conditionSets`、`groupTiles` 和 `cases`（每条含 `selection`、`open`）作谓词对照，这项检查使用合成块。几何、动件姿态、灯光和角色行走另在隔离副本验证。
