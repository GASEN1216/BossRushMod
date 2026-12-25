# 望月川规则回归

链接生产的状态数据解析、出击抽签、搜刮档位、DL-06 撤离阶段与记账位、卷扬机计时与航点判定。输入是手写的最小 states.json 样本。无 Unity 场景，不代替实包节点、碰撞与寻路验收。

在仓库根运行 `python tools/run_runtime_regressions.py --filter MoonwatchRules`。

有私有导出时，在 PowerShell 里指定现行出击包所用的那份导出 `5.10-art-tour/export`（夹具同时读取它上一级的 `navigation.json`），箱位表另给一个变量。`ArtSource/Moonwatch/export` 是早一版的底本，只供重放和认件对照，别拿它验收。

```powershell
$env:BOSSRUSH_MOONWATCH_NEXT_EXPORT = (Resolve-Path 'ArtSource/Moonwatch/5.10-art-tour/export').Path
$env:BOSSRUSH_MOONWATCH_MARKERS = (Resolve-Path 'ArtSource/Moonwatch/markers.json').Path
python tools/run_runtime_regressions.py --filter MoonwatchRules
```

搜刮圈层（2026-12-17）：夹具核对 `MoonwatchLootRules` 三圈品质表（边缘 Q1–4 为 35/35/22/8，腹地 Q2–5 为 30/37/25/8，中心 Q3–6 为 25/45/24/6）、逐个点数不低于旧表（外区 58/29/13、坝区 51/31/18）且圈层单调，件数不低于旧件数且不超容量，成套格与头格升档，六区与九张副图的中心点样例。另给 `BOSSRUSH_MOONWATCH_MARKERS` 指向 `ArtSource/Moonwatch/markers.json`（或已给导出目录时读它上一级）时，逐箱检查每区三圈都有箱、中心占 8%–35%、几只大奖箱在中心或腹地、每个中心点的腹地圈不罩住别区的箱。2026-12-17 实包结果：坝区 33/37/14、西 36/37/14、西南 30/18/14、南 86/46/14、东南 46/23/20、东 29/33/23（边缘/腹地/中心，含博物馆展柜）。

离线对照（官方物品表 1581 件按 PickGood 同口径建池、取各档均价，800 局平均；子弹一格按 35 发；天空岛按 `SkyIslandLootTables` 同口径）：普通箱每只期望价值由改前约 1.2k（坝区 1.5k，各圈一样，Q4 以上为 0）改为边缘 2.5k、腹地 6.9k、中心 18.3k（坝区中心 13.6k），每只红（Q≥5）期望 0 / 0.24 / 1.2。40 只普通箱一趟：改前 4.2–6.3 万、0 红；改后贴边走约 10 万、0 红，混合约 21–34 万、7–16 红，专搜中心约 31–53 万、13–31 红。天空岛一趟全开 39 箱约 64 万、24 红（补给 2.0k、航程 12.5k、星工 39.0k 每箱）。全图开遍由约 103 万、10 红升到约 398 万、159 红；子弹不计堆时约 337 万。

无须导出即可检验厂房转子落点，含现场堵门点 (533, 32.487)、通道两侧和机组段可落点。留印格的合成输入检验位边界、行边界、半开坐标边界以及缺失、长度错误和非 0/1 输入。

私有导出覆盖三段塌方、原木、22 块门板、三灯的角差、两侧爬梯和人防出口。生产条件解析器按实际导航块复核反向索引。夹具还会对照机制表和导航表，检查观测室四层的 9 条有向连接、单向限制和落点，并从各层格场确认全部 75 条连接的落点在默认态可走。留印查询逐个比对实际 5.3 的 6,912,000 个格心，核对 325,309 个留印格，并以 .NET 当前线程分配计数确认查询循环零分配。

实包读取先校验原始 `TextAsset.bytes` 的 SHA-256，再验证格式并压成每格一位。会话持有的留印表载荷从 6,912,000 字节降到 864,000 字节，少 5.77 MiB。`PlayableDirector` 继续引用包内 `TextAsset`，读入和压位期间仍有临时原字节数组。Unity 分配器保留及进图峰值需用游戏进程测量。

`BOSSRUSH_MOONWATCH_PROTOTYPE` 可另指向 v0.5 的 `states.json`。两套输入同时给出时分别校验。`BOSSRUSH_MOONWATCH_CONDITIONS` 与 `BOSSRUSH_MOONWATCH_NEXT_CONDITIONS` 可分别提供 `conditionSets`、`groupTiles` 和 `cases`（每条含 `selection`、`open`）作谓词对照，这项检查使用合成块。几何、动件姿态、灯光和角色行走另在隔离副本验证。
