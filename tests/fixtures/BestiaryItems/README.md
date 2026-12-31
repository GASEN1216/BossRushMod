# 鸭科夫百兽志物品执行回归（P3）

2026-12-01 百兽志 P3（物品）新增。入口：`python tools/run_runtime_regressions.py --filter BestiaryItems`。

## 真实生产逻辑（整份编译，没有逐字抽取）

- `Integration/Bestiary/BestiaryItemIds.cs`、`BestiaryItemCatalog.cs`、`BestiaryItemCatalogText.cs`：225 件的类别、价值、品质、堆叠、重量、装备数值、中英文本与图标名。
- `Integration/Bestiary/BestiaryDropRules.cs`：掉法（来源判定、掷骰、爆头、岚潮附加、蓝图四态、官方 Boss 补岚晶公式）。
- `Integration/Bestiary/BestiaryRecipeRules.cs`：101 条配方的纯数据与「见过材料」解锁判据。
- `Integration/Bestiary/GearSetRegistry.cs`：冰霜、雷霆、龙裔、龙皇与百兽志 18 套的成套判式。
- `Integration/Bestiary/CraftingRecipeRegistry.cs`：配方注册表（追加、幂等、撤回、缺字段告警、owner 销毁）。
- `Bestiary/BestiaryCatalog.cs` 等 P0 纯文件：拿数据表里的真实家族核掉法来源与群系。
- `BestiaryConsumableUsage.cs`、`BestiaryBeastTideHornUsage.cs`、`BestiarySealingTapeUsage.cs` 与 `RaidMealUsageBehavior.cs`：实际效果回执、三种使用入口及官方使用完成点的 Harmony 指令改写。

## 宿主替身（`Stubs.cs`）

- 官方 `CraftingFormula`（只有 `id`）、`CraftingFormulaCollection`（私有字段 `list` + 静态 `Instance`）、`HarmonyLib.AccessTools.Field`（反射取字段）、`UnityEngine.Debug.LogWarning` 与 `ModBehaviour.DevLog`（记进 `Fx.Log`）、`FormulasRegisterView` 与 `Slot` 空类型。
- `ZhurongFormula.Entry()` / `BestiaryRecipes.Entries()`：生产版本依赖游戏程序集，替身只保留注册表会读的字段；配方号、日志前缀、缺字段告警原句与生产逐字相同，由 `tests/BestiaryItemsGuard.py` 对照。`IsAvailable` 读 `Fx.BestiaryAvailable`，默认关，用例里显式打开。
- 万间直接编译 `MyriadPlans.cs` 与正式物品编号表。验证三张蓝图和两张配方进入工作台，缺灯油定义、登记失败、重复提交、卸载撤表。物品容器、配方存档和动态注册为内存替身，真实存档事务由 MyriadPersistence 夹具另测。
- StormBellFormula.Entry() 和 StormKiteFormula.Entry() 在夹具里只登记，不进工作台。检查追加顺序、配方号和岚鸢成品号。tests/StormArmsGuard.py 另核生产代码里的解锁和耗材。
- `FrostThunderSetConfig`、`DragonDescendantConfig`、`DragonKingConfig` 的八个 TypeID：守卫对照生产同名文件。
- `ConsumableUseStubs.cs` 模拟官方 `Item.Use` 的回调顺序、组件分发、游戏效果返回值和后续扣件。夹具用 `.NET DynamicMethod` 执行生产改写得到的指令，覆盖跳过扣件的真实分支。实际 Harmony 挂载和游戏内效果另看实机。

## 旧实现副本（迁移前后逐字一致的证据）

- `LegacyZhurongFormula.cs`：迁移前 `ZhurongFormula` 的 `EnsureInjected` / `Remove` / `IsInjected` 逐字副本（起点提交 3e06bdb4），只改类名、`Build()` 改走替身。
- `LegacySets.cs`：迁移前 `SetBonusManager` 的冰霜 / 雷霆成套式逐字副本。龙裔 / 龙皇的旧式按名字认，改名后龙皇套穿齐也不激活，2026-12-24 改按 TypeID，副本一并删掉。

## 用例

- **目录**：件数、价值表、品质、堆叠、重量、护甲、耐久、中英文本、图标名。模拟官方枪械把 Damage 按弹丸数分摊，以全中一匣加换弹的伤害核对秒伤；两版浮石投掷器的中英文说明都标明命中敌人触发爆炸。
- **掉落**：数据表 60 个家族与旗帜名单 89 个家族的掉法来源和群系；名册 3.2 逐行（普通 60%、时令 70%、稀有 / 拟态必掉、精英 2 + 1、赤月夜、斥候、兽潮、风痕、小动物、官方杂兵 30%、爆头只加普通 / 时令）；巢穴主与岚化巢穴主的蓝图四态穷举（两个「第一次打倒」各记各的、岚化固定 4 核）；名册 3.6「掉落期望」15 行按 20 格中点穷举三次掷骰精确复算；官方 Boss 补岚晶公式。
- **配方**：101 条、id 唯一且不和祝融撞、每种材料都有配方吃、各类产物条数、名册 3.3 每条的材料与数量（顺序也核）、一个群系三件合计 48 / 24 / 6 / 4、蓝图对应头那一条的配方号、「见过」解锁判据。
- **套装**：冰霜 / 雷霆的 TypeID 组合穷举与旧式逐个相同；龙裔 / 龙皇和相邻编号、别的套装的头甲组合穷举，只有自己那一对成套；百兽志 18 套的头甲组合穷举（混穿、跨群系不成套）；套装属性表结构。
- **注册表**：祝融第一条、102 条不重名、按蓝图找到头那一条；同一串 19 步操作（表没就绪、缺字段、幂等、表里已有同号、换表、造配方抛错、同号全撤、回到旧表）分别交给旧实现、新注册表、新注册表穿插百兽志配方，三份轨迹逐字相同；`IsAvailable` 门控；百兽志 owner 销毁只撤百兽志配方、不动祝融；缺字段告警按日志前缀各一句。
- **使用回执**：胶带目标离开、稀客先刷出、兽潮先启动、全部 12 种通用耗材回执失败、回调使条件失效、回调晚于效果抛错、普通食物放行，以及官方指令失配时保留百兽志耗材。

## 反向验证（2026-12-01，龙套那条 2026-12-24 重做）

逐条破坏 → 实跑转红且红在预期断言 → 按字节还原并核 sha256：龙裔龙皇两格对调、一件就算穿齐、龙皇甲取成龙裔甲、注册表撤回不清告警标记、普通掉率 0.6 → 0.65、岚化巢穴主补掉巢穴蓝图改看翻转前首杀、头的配方巢穴核 1 → 2、诱饵价值 1500 → 1501，八条全部转红在对应断言上。

失败时夹具自己按 UTF-8 打印「FAIL after N assertions: 断言名」并以 1 退出（中文 Windows 控制台默认 GBK，未处理异常的原文在日志里会变成乱码）。
