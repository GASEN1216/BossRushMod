# 百兽厅规则执行回归

编译完整的生产文件 `Integration/BeastHollow/BeastHollowRules.cs`，没有替身，也没有抽取。这份文件不引用 Unity。

测到的真实生产逻辑：

- `HollowVisit`：厅搭到一半缺文件时不记到访、不说「到了」，只说没去成；切图、倒下时都不说；正常来回各记一次。
- `HollowSteps`：一段抛异常只停那一段，记一次，别的照跑。
- `HollowVoice`：地名横幅和考古学家的气泡不同时出现。

不在这里测的：`BeastHollowSession` 有没有真的接上这三样，由 `tests/BeastHollowGuard.py` 查；画面里看到的由隔离副本查。
