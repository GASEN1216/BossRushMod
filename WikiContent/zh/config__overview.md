## 配置选项

### 概述
- 下面的参数都能改；格式：默认值 · 范围 · 作用。

### 配置方式
- **配置文件**：`StreamingAssets/BossRushModConfig.txt`（JSON），首次运行自动生成。
- **游戏内设置**：有 ModConfig UI 时在 Mod 设置里改，即时生效并写回配置文件。

### 配置项一览

#### waveIntervalSeconds
- 15 · 2-60 · 波次之间的倒计时秒数

#### enableRandomBossLoot
- true · true/false · BossRush 随机 Boss 掉落：Boss 血越厚、杀得越快品质越好；关闭后不再接管原版 Boss 掉落

#### useLegacyBossLootProbabilities
- true · true/false · `true` 原版概率（各品质独立概率；最大生命 > 250 的 Boss 箱里没有 Q5+ 时补 1 件），`false` 简化概率（无保底）
- 作用于标准 BossRush 战利品箱，以及白手起家、划地为营、血猎追击敌人背包额外掉落的品质；不改数量、穿戴装备、手持武器，不影响血猎悬赏与撤离结算

#### useInteractBetweenWaves
- false · true/false · 改为在路牌手动触发下一波

#### lootBoxBlocksBullets
- false · true/false · 战利品箱是否挡子弹

[tip] 开启后箱子能当掩体，但也挡你自己的子弹；长线模式箱子堆多了会明显改变打法。

#### infiniteHellBossesPerWave
- 3 · 1-10 · 无间炼狱每波 Boss 数

#### bossStatMultiplier
- 1.0 · 0.1-10 · Boss 全局属性倍率（生命、伤害、反应速度；伤害最高按 3 倍算）

#### bossHealthPercent
- 100 · 10-200（%）· Boss 生命比例，只改生命上限、对新生成的 Boss 生效，与 bossStatMultiplier 相乘

#### milestoneRestBonusSeconds
- 30 · 0-120 · 每 5 波额外休息时间，0 为关闭

#### modeDEnemiesPerWave
- 3 · 1-10 · 白手起家每波敌人数

#### disabledBosses
- [] · Boss 名称列表 · 禁用的 Boss（也可在 Boss 筛选器 UI 设置）

#### bossInfiniteHellFactors
- {} · Boss:倍率 · 各 Boss 在无间炼狱的权重；筛选器「无间炼狱因子」五档对应 0.2 / 0.5 / 1.0 / 1.5 / 2.0

#### enableDragonDash
- true · true/false · 龙裔 / 龙王套装冲刺

#### achievementHotkey
- L · ModConfig 下拉：L / K / J / H / G / Y / U / O / P / F5 / F6 / F7 / F8 / 禁用；配置文件存 `KeyCode` 整数值
- 成就面板快捷键；「禁用」存 `0`，仍可右键成就勋章打开

#### useWolfModelForWildHorn
- true · true/false · 荒野号角坐骑用狼模型

#### enableDeathWraithSystem
- true · true/false · 死亡亡魂系统；关闭后不再记录或生成，并清掉当前存档的亡魂记录

#### enableMutators
- true · true/false · 每局变异词条；关闭后开局不抽（丧尸模式本来就不受影响）

#### mutatorCount
- 3 · 1-10 · 每局抽几个变异词条

#### randomEventsEnabled
- true · true/false · 鸭生无常总开关；关闭会结束当前事件、清掉临时效果，再开重新计时

#### randomEventsFrequency
- 2 · 1-3（低 / 中 / 高）· 一局最多触发 `2` / `3` / `5` 次，烟花与巡游不占次数
- 只改上限；事件间隔 `45～75` 秒和「同时只有一个」不变

#### modeGAbandonHotkey
- K · 下拉同成就快捷键 · 宿命回响中途放弃；「禁用」存 `0`


### 常用调整建议
- 节奏更快：`waveIntervalSeconds` 调到 `5-8`。
- 更难：`bossStatMultiplier` 调到 `1.5-2.0`。
- 手动控制节奏：开 `useInteractBetweenWaves`。
- 白手起家太简单：`modeDEnemiesPerWave` 调到 `5-8`。
- 无间炼狱太挤：`infiniteHellBossesPerWave` 调到 `1-2`。
- 不要每 5 波多歇 30 秒：`milestoneRestBonusSeconds` 设 `0`。
