# 孤鹰回旋：沙漠之鹰转枪模组（DeagleSpin）

2026-12-22，SCHEMA+。TypeID 500521，第二件捐赠物品，献给「卢敖」。官方沙漠之鹰（785）的专用配件：弹匣固定一发，换弹时枪在掌心转起来。新增槽位键 `BossRush_DeagleSpin_Quest_v1`，不新增配置键。

## 玩家路径

去过农场镇（官方到访记录，旧档直接可接）→ 基地老吴（`QuestGiverID.Xavier`）的官方任务 590370「掌心转一圈」→ 在农场镇打倒神秘商人，最后一枪用沙漠之鹰爆头（`MerchantName_Myst`，之前用什么枪都行，打中即记，死亡不撤销；他自带 5 级头身甲和 20% 物理抗性，装着模组爆头也只有约 49 一枪，一枪打不死）→ 交任务拿模组，同时工作台多出配方：武器零件 367、中级 662、高级 663 各 3 个，不花钱。不进奖池，不掉落，没有蓝图物品。

## 生产调用链

- [数值与文案](file://Integration/NewWeapons/DeagleSpin/DeagleSpinConfig.cs)：身体 28.5 → 40，爆头倍率 1.6 → 3.8（无甲爆头 152，捐赠者要求至少 100），换弹 3.0 → 1.2 秒（owner 定，给转枪留时间），射程 +8，超距离伤害系数到 1，腰射散布 −60%，穿甲 +1。换弹用 `PercentageMultiply`，和快速弹匣、重铸相乘，不会加到 0 以下。弹匣是「×0 再 +1」两条修正，顺序 1000 / 1001，排在扩容弹匣与重铸之后，所以恒为 1；这两条不在属性栏里显示。
- [物品与槽](file://Integration/NewWeapons/DeagleSpin/DeagleSpinItem.cs)：从官方 1293「格力克三连发模组」克隆，去掉 `Acc_Glick`，换成自建标签 `Acc_Desert`。官方沙漠之鹰没有特殊槽，在官方 prefab 上补一个 `Special` 槽（要求 `SpecialAcc` + `Acc_Desert`，槽位图标借格力克的）。槽必须在读档前补好：官方还原物品树时按槽名插回配件，槽不在配件就丢了，所以在任务模块 `OnAwake` 补，没补上隔 2 秒重试。停用 Mod 时不撤槽。克隆出来的 prefab 默认是停用的，要挂到停用的父节点下再启用（`ParkPrefab`）：不然实例也停用，`ItemSetting_Accessory` 不跑 `Awake`，插上枪不转、弹也不退。
- [转枪动作](file://Integration/NewWeapons/DeagleSpin/DeagleSpinMotion.cs)：纯函数，按换弹进度 0–1 取角度、送出、下沉和弧光。照捐赠者给的参考视频：枪口上扬，在竖直面里往前翻一圈又四分之一，枪口朝下悬住一瞬，再反着转回来落进掌心，首尾都是 0°。**不往两边歪**（owner 2026-12-22 退回过一版外倾 44° 的）。转的时候手往前外侧送出约 9 厘米，不蹭身子，首尾回到手里。换弹被缩短时等比加快。
- [手持组件](file://Integration/NewWeapons/DeagleSpin/DeagleSpinAccessory.cs)：官方 `ItemSetting_Accessory` 只在手持代理建好时克隆它，拔下、收枪、切图自动销毁，不需要自己订阅手持事件。第一帧把多出来的子弹退回背包并补上一发；手持期间打开官方的打空自动换弹，离手还原。转的是枪根节点下的子物体，不碰根节点：官方后坐力每帧写根节点的位置。
- [特效](file://Integration/NewWeapons/DeagleSpin/DeagleSpinFx.cs)：弧带加外沿亮线，只跟着枪口走一段，悬住和接住时收干净；竖直面从俯视镜头看常常是一条线，所以另有一条横在外沿上的亮边，从哪边看都有一道弧；枪口余烟；接住时枪口亮一点反光。弧光、烟、反光都从官方枪口挂点（`gun.muzzle`）取位置，每次起转时现量。反光整把枪只建一颗、每次重播：挂在枪口下的一次性粒子播完不会自毁，逐枪新建会越攒越多。声音 `deagle_spin_turn / turn2 / catch` 各有三个变体（无后缀、`_b`、`_c`），每次起转换一套、连着两枪不重样，由 [混音脚本](file://tools/gen_deagle_spin_sfx.py) 用整段真实动作录音混成（OpenGameArt，CC0，原文件不进仓库，来源页和 sha256 写在脚本里）：不变调、不切碎，每次转枪两三下磕碰，中间是手指蹭金属，主要那一磕底下轻垫一记大件金属声；响度贴着官方换弹声。全合成版和碎片拼接版先后被 owner 退回，嫌塑料、太 AI（2026-12-24 改成现在这版）。官方换弹开始音和完成音都照常放，混在一起听。
- [任务与配方](file://Integration/NewWeapons/DeagleSpin/DeagleSpinQuest.cs)、[分槽事实](file://Integration/NewWeapons/DeagleSpin/DeagleSpinPersistence.cs)：登记共享 `OfficialQuestProjection`；交付复用共享资产采集器，「已交」与背包变化同批落盘。配方进 [配方注册表](file://Integration/Bestiary/CraftingRecipeRegistry.cs)，解锁事实就是「任务已交」。

## 改动时要知道的

- 任务号 `590350`–`590369` 留给岚潮，这条用 `590370`。
- 模组不能重铸（owner 2026-12-23）：洗低了爆头不到 100，洗满了换弹 0.2 秒看不清转枪。在 `ReforgeSystem.IsItemSupportedForReforge` 整件排除，以前洗过的插上枪或存档时恢复原值；沙漠之鹰本身照样能洗。
- 空仓地雷盒按一匣打够发数才触发，单发弹匣触发不了；换弹节拍器只看换弹时长，转枪时照常能踩。
- 转到一半收枪，再拿出来弹匣是空的，要自己按换弹：官方的打空自动换弹只在打出那一枪时触发，所有枪都这样。
- 物品图标沿用官方模组盒造型，盒盖印有浅青色沙漠之鹰和旋转箭头。`ModItemIcons` 通过 `Assets/Items/deagle_spin_module.png` 从 `production_icons` 取图。原稿与参考图在 `docs/guides/images/deagle-spin-2026-12-22/`。
- 守卫 [DeagleSpinWiringGuard](file://tests/DeagleSpinWiringGuard.py)，执行回归 [DeagleSpin](file://tests/fixtures/DeagleSpin/Program.cs)（用官方 `Stat` 类实算数值，动作曲线做属性测试）。
