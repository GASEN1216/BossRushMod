"""BestiaryTestGuideGuard: F3 百兽志验收引导的结构不变式（2026-11-30）。

owner 要「F3 的百兽志区就一个按钮，点了后右上角提示现在要做什么、预期出现什么，实时记录成功 / 失败，支持手动下一个」。
判据本身（每一项什么时候等、通过、失败、请 owner 看，防抖与记录规则）由执行回归 BestiaryRules 直接编
DebugAndTools/BestiaryTestGuideJudges.cs 测；提示条显隐的语义由 PersistentHudVisibilityGuard 的常驻清单测。
本守卫钉它们测不到的接线：

1. 引导、判据、共用提示条、F3 区四份文件整份只在 Dev 构建；判据文件不引用 Unity 与游戏类型（夹具才能直接编它）。
2. 剧本覆盖判据的每一项、每项只出现一次，标题 / 做什么 / 预期都中英双语；用例号形如 01a / 08、按用例号排序（] / [ 键按数组翻页），
   对得上 GameplayCoverage.json 的 M_BESTIARY 人工步骤，每条人工步骤都有剧本项（AUTOTEST_ONLY 里登记的除外：它们只由百兽志全自动
   验收覆盖，必须在 Assets/Data/BestiaryAutotest.json 的覆盖表里是 auto / shot 行，且引导剧本里没有它）；人工步骤里写的结束汇总
   `GUIDE_SUMMARY pass=<N>` 的 N 等于剧本项数。判据的 switch 每一项都有分支。
3. 热键门控只有一份：引导与录制模式的 HandleKeys 都先过 DevStepOverlay.HotkeysAllowed，两边不再各写一套输入判断；
   共用门控仍含暂停、时间暂停、模态、官方输入禁用、两种文本框焦点。录制模式开着时引导不显示、不吃热键。
   引导的热键只用主键区的键：owner 的键盘没有小键盘，也没有 PgUp / PgDn 这类导航键（2026-11-30）。
4. 取数节流：每 0.5 秒（unscaled）取一次，取数只在 Poll 里调；记录走纯函数 Settle / AutoMark，换步骤时清防抖。
5. 引导只读：不刷怪、不改阵营、不碰存档、不做运行时全场景查找。掉落预算覆盖只有三处赋值：模块默认值（-1 = 按数据表）、
   引导开始时设成判据里的 GuideLootBudget（先存旧值）、引导销毁时还原。Dev 场景（DevScenario，07a–07h 让百兽志按夜里 /
   雨雪天户外 / 稀有必在 / 精英先刷挑家族）同样只有三处赋值：模块默认值 None、换项时按纯函数 ScenarioFor 设、引导销毁时还原；
   开引导时先存旧值再进第一项。
6. F3 区的验收按钮只有两个（全自动一个、人工引导一个，开引导、结束引导都经后者）；调用点把 close 传进去（开引导时关掉菜单）。
   6b. 两个验收按钮下面挂测试工具 BuildTestKit（owner 2026-12-01）：五个按钮，发东西经动态注册表 + 官方 SendToPlayer、按号段整段发，
   刷怪只走 DevSpawnFamily（照挡上限），不碰全自动与引导的入口；第五个开 / 关左侧测试台。所有可写入口复用专用测试档标记，
   同号备份替换也结束原会话；跨图前后和逐只重试都核原槽身份。
   6c. 测试台 BestiaryTestBench / BestiaryTestBenchCases / BestiaryTestBenchTravel（owner 2026-12-01）整份 Dev；刷怪只走 DevSpawnFamily，招式只走 DevCastAbility，
   走法与词条只走 DevTriggerMechanic（与全自动同一入口），不直接造角色；改过的 Dev 开关登记 AddRestore；鼠标在面板上时才经官方
   InputManager.DisableInput 挡输入；起跑、结论、结束都写日志与 results.tsv / summary.md；登记在 PersistentHudVisibilityGuard 常驻清单。
   「去这张图」只走现成入口：回基地 LoadBaseScene、官方图 SceneLoader.LoadScene（同全自动 enter_raid）、潮闸镇经 Dev 专用的
   TidegateRuntimeModule.DevBoard（同竹筏交互的会话入口与光照委托）、天空岛 / 末班编组站经各自 Session.Enter；包抄先凑队再对后排触发。
   6d. 成套项与全部连测（owner 2026-12-01「两样都加」）：BestiaryTestBenchSegments / BestiaryTestBenchEyes 与运行器那份
   F3GameplayValidationAutotestBestiaryBench 整份 Dev；成套项借百兽志全自动只跑选中的步骤（经 TryStartBestiaryBench），每个按钮写的
   段 id / 步骤 id 都在 Assets/Data/BestiaryAutotest.json 里，出击段第一步不进图的都在 BenchStageEntry 里有借用的进图步骤；
   全自动的 shot / burst 截完经 AutotestShotOrEyes 停下等人判、步骤预算扣掉等人的时间、逐段逐步问 AutotestStepSelected；
   「等你看」提示登记在 PersistentHudVisibilityGuard 的模态清单；日报与见闻的 Dev 开关（BestiaryNews）都在 #if BOSSRUSH_DEV 里。
   测试台写入门在核原档之后只放行自己借的那一轮（BenchSessionOwnedBy），成套项回基地走 ReturnToBase（先送回失物）。
   6e. 外观陈列（owner 2026-12-02「把所有百兽志的敌人刷出……根据可达空间自动排列展示预设，这样我方便看样子」）：
   BestiaryShowcase 整份 Dev，是测试台唯一直接造角色的地方（测试项文件仍只调它）；只造只看样子的假人：克隆关掉距离休眠与掉箱，
   走正式那套 Tune / Adopt，造好后停官方 AI、无敌、解除距离休眠；格子经 TryResolveReachableFrom 与主角连通；不碰百兽志这一趟的
   名额、计数、存档与阵营；销毁时撤身体、销毁角色。测试项经 BestiaryShowcase.Show 发起并登记 AddRestore(BestiaryShowcase.Clear)。
   逐个拍照（同日 owner「所有百兽在玩家面前逐个刷出并截图」）走同一个 Make，摆在镜头前、帧末截屏、拍完 RemoveNewest 收走；
   测试项经 BestiaryShowcase.Parade(families, bench.HideForShot) 发起（截图那一帧藏面板），同样登记收起。
7. 百兽志出击状态里给引导用的只读访问器都在 #if BOSSRUSH_DEV 里。快照的每个字段都有人填，判据读到的不会是没人写的默认值：
   填的地方有三处，任一处填了就算——引导的 Observe、BestiaryRaid.DevObserve（刷怪、槽位）、BestiaryEcology.DevObserve（带队与习性
   次数）；生态那份只有在 BestiaryRaid.DevObserve 或引导的 Observe 里被调到时才算数。别的图张数（OtherBiomesSeen）由引导在
   取到出击读数之后、按纯函数 OtherBiomeSpawned 去重累计，提示条读数用 Poll 那次的快照，并列出场景、各槽位只数与习性次数。
   官方 Health.DestroyOnDead 会在角色倒下后连身份标记一起销毁：
   倒下数按家族另记（每秒清点时记入），还没清点的空引用也按「已倒下」计，箱子配额与超额死亡数来自官方死亡前缀。
8. 日志：开始、换项、每次记录、结束汇总与本趟状态都写 Player.log（AI 只读文字报告，DebugAndTools/AGENTS.md）。
"""

from pathlib import Path
import json
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]

GUIDE = "DebugAndTools/BestiaryTestGuide.cs"
JUDGES = "DebugAndTools/BestiaryTestGuideJudges.cs"
OVERLAY = "DebugAndTools/DevStepOverlay.cs"
CONTROLS = "DebugAndTools/BestiaryDebugControls.cs"
CALLSITE = "DebugAndTools/CampaignPetNestDebugControls.cs"
PROMO = "DebugAndTools/PromoRecording/PromoRecordingDirector.cs"
RAID = "Bestiary/BestiaryRaid.cs"
# BestiaryRaid 的 Dev 只读观测在这份 partial 里（行数预算拆出），第 7 节两份合起来读。
RAID_PROBE = "Bestiary/BestiaryRaidDevProbe.cs"
ECOLOGY = "Bestiary/BestiaryEcology.cs"
MODULE = "Bestiary/BestiaryRuntimeModule.cs"
BENCH = "DebugAndTools/BestiaryTestBench.cs"
BENCH_CASES = "DebugAndTools/BestiaryTestBenchCases.cs"
BENCH_TRAVEL = "DebugAndTools/BestiaryTestBenchTravel.cs"
BENCH_SEGMENTS = "DebugAndTools/BestiaryTestBenchSegments.cs"
BENCH_EYES = "DebugAndTools/BestiaryTestBenchEyes.cs"
BENCH_SHOWCASE = "DebugAndTools/BestiaryShowcase.cs"
EXHIBIT = "Integration/BeastHollow/BestiaryExhibit.cs"
AUTOTEST_BENCH = "DebugAndTools/F3GameplayValidationAutotestBestiaryBench.cs"
AUTOTEST_BESTIARY = "DebugAndTools/F3GameplayValidationAutotestBestiary.cs"
AUTOTEST_ACTIONS = "DebugAndTools/F3GameplayValidationAutotestActions.cs"
NEWS = "Bestiary/BestiaryNews.cs"
BREED = "Bestiary/Mechanics/BestiaryRaidBrood.cs"
ABILITIES = "Bestiary/BestiaryEcologyAbilities.cs"
TIDEGATE = "Tidegate/TidegateRuntimeModule.cs"
HUD_GUARD = "tests/PersistentHudVisibilityGuard.py"
FIXTURE = "tests/fixtures/BestiaryRules/BestiaryRules.csproj"
COVERAGE = "Assets/Data/GameplayCoverage.json"
AUTOTEST_TABLE = "Assets/Data/BestiaryAutotest.json"
# 不进验收引导、只由百兽志全自动验收覆盖的人工项（编号 → 理由）。各包加自己的项时在这里补一行。
AUTOTEST_ONLY = {
    # PC3 群系武器与两件套：要发武器进背包、换手、换头甲、临时强制天气并按原样换回，引导只读不发物品不换装，交给全自动。
    "M_BESTIARY_09": "PC3 群系武器特性：全自动 BEST_AUTO_PC3_WEAPON_* 把每把拿到手上、经官方受击入口打家族怪并读回特性、命中与击杀反馈，BEST_AUTO_PC3_FEEL 核 27 次打击感",
    "M_BESTIARY_10": "PC3 两件套条件效果：全自动 BEST_AUTO_PC3_SET_* 把 18 套逐一插进头甲槽、读回常驻与条件修饰、插回原件后核摘干净",
    "M_BESTIARY_11": "P1 百兽志统计的存档往返：要在专用测试档上写入、读回、换回，引导只读不碰存档，交给全自动 BEST_AUTO_P1_LEDGER_*",
    "M_BESTIARY_12": "P1 图鉴百兽志页签：开面板、切页签、截图由全自动 BEST_AUTO_P1_TAB 做，立绘缺图由 BEST_AUTO_P1_PORTRAITS 判红",
    "M_BESTIARY_31": "P3 物品注册、名字与说明、品质价值标签：全自动 BEST_AUTO_P3_ITEMS / _EN 逐件核，不用人看",
    "M_BESTIARY_32": "P3 每类物品各一件进背包：要写背包并由收尾收回，引导只读不碰背包，交给全自动 BEST_AUTO_P3_GIVE",
    "M_BESTIARY_33": "P3 打倒家族怪掉材料：全自动刷怪、打倒并按名册范围核地上的掉落（BEST_AUTO_P3_DROP_*），引导不刷怪",
    "M_BESTIARY_34": "P3 配方注册表与官方配方表：全自动 BEST_AUTO_P3_RECIPES 读表比对",
    "M_BESTIARY_35": "P3 装备模型载入：全自动 BEST_AUTO_P3_GEAR_MODELS 读模型缓存，缺包判红",
    # PC2 风痕、岚潮演出、岚染特效与天空岛群飞：要岚潮后暴风天（或在内存里切到岚潮后）、补刷风痕、打倒并收掉落，引导只读不刷怪不翻阶段。
    "M_BESTIARY_36": "PC2 风痕刷出与借招：全自动 BEST_AUTO_P6_WINDSCAR（风暴区等岚潮的门自己刷）与 BEST_AUTO_PC2_GZ_WINDSCAR*（零号区补一只）核阵营、生命、图钉、换色与招式",
    "M_BESTIARY_37": "PC2 风痕倒下：全自动打倒风痕，按实例 id 收倒下处新出现的掉落、核 3 个岚晶、击杀 +1、图钉摘掉、岚晶落地光",
    "M_BESTIARY_38": "PC2 岚潮演出与岚染特效：要在内存里切到岚潮后、排演出、比对粒子与灯数，全自动 BEST_AUTO_PC2_TAINT_* / FX / SURGE 读计数核",
    "M_BESTIARY_39": "PC2 天空岛群飞身体：全自动坐船进天空岛、各刷一群贴近，读回身体类型与团数（BEST_AUTO_PC2_SI_*）",
    "M_BESTIARY_40": "PC2 画面合看：截图由全自动 BEST_AUTO_P6_WINDSCAR 与 BEST_AUTO_PC2_* 截好，owner 只看图，引导不另设一项",
    "M_BESTIARY_41": "P4 旗帜点亮与发放：要在专用测试档上改击杀数、打到门槛、发旗再收回，引导只读不碰存档与背包，交给全自动 BEST_AUTO_P4_PRIME / LIGHT / RECLAIM",
    "M_BESTIARY_42": "P4 页签「旗帜」一行：全自动 BEST_AUTO_P4_ROW 开详情读字与纯判据比对，版式随 BEST_AUTO_P1_TAB 截图",
    "M_BESTIARY_43": "P4 点亮加成：全自动 BEST_AUTO_P4_BONUS 经官方受击入口打固定伤害比倍率，人眼看不出 15% 与 10%",
    "M_BESTIARY_44": "P4 最爱礼物：全自动 BEST_AUTO_P4_GIFT 读礼物表并经 NPCGiftSystem 问反应与好感，引导不送礼",
    # PC1 12 种消耗品：要经官方使用入口真用、改本趟内存与存档里的信物并按原样还原，引导只读不发物品，交给全自动。
    "M_BESTIARY_45": "PC1 诱饵：全自动 BEST_AUTO_PC1_LURE 改写本趟稀有读数造出三种情形、经官方入口用并按同一个随机数核 70%，跑完写回",
    "M_BESTIARY_46": "PC1 巢穴信物：要写专用测试档的待生效并在下一趟开图核巢穴主在家，全自动 BEST_AUTO_PC1_TOKEN_USE / _NEXT 做",
    "M_BESTIARY_47": "PC1 三件免疫：全自动 BEST_AUTO_PC1_SALVE / _NEUTRALIZER / _HEAT 经真实施加入口核解除、免疫、到点后又会中招",
    "M_BESTIARY_48": "PC1 绝缘贴与浮石粉：全自动 BEST_AUTO_PC1_INSULATE 比元素系数与真打掉血，_PUMICE 量下落速度，人眼看不出",
    "M_BESTIARY_49": "PC1 道钉夹与引雷桩：全自动 BEST_AUTO_PC1_TRAP / _STAKE 判夹住与改劈并截图，引导不刷怪不发物品",
    "M_BESTIARY_50": "PC1 草籽饵、蜂蜡烛、驱兽烟：全自动 BEST_AUTO_PC1_BAIT / _CANDLE / _SMOKE 判聚拢与赶开并截图",
    # FX-B2 特效：要在主角前方演特效、挂空物体、比对新出现的粒子与灯、暂停横幅，引导只读不刷不演，交给全自动。
    "M_BESTIARY_70": "FX-B2 巢穴主三拍、世界事件、Boss 登场、小动物与钓鱼、常驻特效与水墨横幅：全自动 BEST_AUTO_FXB2_* 演一次比对粒子与灯、挂上再收掉、真实玩法触发核计数 +1，并截图",
    # P7 三张 Mod 图：引导只跟官方图的剧本走；这几项要照玩家入口进图、记巢穴信物、把主角放到巢穴带里，交给全自动。
    "M_BESTIARY_71": "P7 潮闸镇进图：全自动 BEST_AUTO_P7_TG_ENTER 走竹筏交互进图并核百兽志认出这张图，引导不带人进 Mod 图",
    "M_BESTIARY_72": "P7 潮闸镇第一只：全自动 BEST_AUTO_P7_TG_FIRST 读回上限、守备槽位与第一只的刷点来源",
    "M_BESTIARY_73": "P7 潮闸镇巢穴：要先记巢穴信物、再把主角放到巢穴带里，全自动 BEST_AUTO_P7_TG_LAIR 做并截图",
    "M_BESTIARY_74": "P7 末班编组站进图：全自动 BEST_AUTO_P7_LS_ENTER 从仓库区出击里经剪票处上车并核百兽志认出这张图",
    "M_BESTIARY_75": "P7 末班编组站第一只：全自动 BEST_AUTO_P7_LS_FIRST 读回上限、守备槽位与第一只的刷点来源",
    "M_BESTIARY_76": "P7 末班编组站巢穴：全自动 BEST_AUTO_P7_LS_LAIR 记信物、走近、核巢穴主与图钉并截图",
    "M_BESTIARY_77": "P7 天空岛进图：全自动 BEST_AUTO_P7_SI_ENTER 走船点交互进图并核百兽志认出这张图",
    "M_BESTIARY_78": "P7 天空岛第一只：全自动 BEST_AUTO_P7_SI_FIRST 核第一只来自固定出没点（天空岛不走环带）",
    "M_BESTIARY_80": "FX-A 已有通用特效换手绘图：全自动 BEST_AUTO_FXA_FX_ONE / TWO 演一次、比对粒子与灯和手绘图并截起峰收三张，owner 只看图，引导不另设一项",
    "M_BESTIARY_79": "P7 天空岛巢穴：全自动 BEST_AUTO_P7_SI_LAIR 记信物、走近、核巢穴主与图钉并截图",
    # P10 Boss 进地图：引导只读不刷 Boss、不碰存档；在家要 30% 掷骰（女巫还要夜里、龙皇还要打倒过龙裔），交给全自动强制在家后核。
    "M_BESTIARY_23": "P10 龙裔遗族进零号区：全自动 BEST_AUTO_P10_GZ_* 内存里强制在家，核开图图钉、地图版生成与子场景归属",
    "M_BESTIARY_24": "P10 焚天龙皇进风暴区：全自动 BEST_AUTO_P10_SZ_* 强制在家后核图钉与地图版生成，引导不刷 Boss",
    "M_BESTIARY_25": "P10 幽灵女巫进农场镇：全自动 BEST_AUTO_P10_FARM_* 强制在家（跳过夜里）后核图钉与地图版生成",
    "M_BESTIARY_26": "P10 加强表与技能 ×2 保险：全自动读回 BaseValue 并经生产的受伤入口造伤害比倍率，人眼看不出系数",
    "M_BESTIARY_27": "P10 专属掉落每日上限：要打倒 Boss、写每日上限记录再按快照换回，引导只读不碰存档，交给全自动",
    "M_BESTIARY_28": "P10 竞技场 / 模式同名 Boss 不加强：全自动走随机事件那条路生成同名 Boss 并核标记、加强记录与结算",
    "M_BESTIARY_29": "P10 Mod 图守备队加强：全自动 BEST_AUTO_P10_TG_* 进潮闸镇、走到沙首守备点读回加强记录",
    "M_BESTIARY_30": "P10 跑完换回：每日上限记录与强制在家的还原由全自动 BEST_AUTO_P10_RESTORE 写入并读回核对",
    # FX-B1 走法与被动词条特效：要在场上按编排演特效、建临时锚点并读粒子与灯数，引导只读不演特效。
    "M_BESTIARY_60": "FX-B1 25 条走法 / 被动词条特效看图：全自动 BEST_AUTO_FXB1_* 逐条演一遍、核计数与粒子 / 灯数并截起、峰、收三帧，owner 只看拼图，引导不另设一项",
}

CJK = re.compile(r"[一-鿿]")
STRING = re.compile(r'"((?:[^"\\]|\\.)*)"')
SHARED_GATE = (
    "BossRushUI.IsGamePaused()", "Time.timeScale <= 0f", "BossRushUIKit.IsModalInputPaused", "!InputManager.InputActived",
    "if (input != null && input.isFocused) return false;", "if (tmpInput != null && tmpInput.isFocused) return false;",
)
GATE_CALL = "if (!DevStepOverlay.HotkeysAllowed()) return;"
# 笔记本与紧凑键盘没有的键（小键盘另按 Keypad 前缀判）。
FULL_SIZE_ONLY_KEYS = ("PageUp", "PageDown", "Insert", "Delete", "Home", "End")
WRITE_TOKENS = (
    "SavesSystem", "ES3.", "SlotJsonStore", "SaveCoordinator", "PlayerPrefs", "SetTeam(", "CreateCharacterAsync",
    "SpawnTargets", "InstantiateAsync", "FindObjectsOfType", "FindObjectOfType", "FindObjectsOfTypeAll", ".Freeze(",
)
LOOT_ASSIGN = re.compile(r"\bDevLootBudget\s*=(?!=)\s*([^;]+);")
EXPECTED_ASSIGN = {(MODULE, "-1"), (GUIDE, "BestiaryGuideJudges.GuideLootBudget"), (GUIDE, "previousLootBudget")}
SCENARIO_ASSIGN = re.compile(r"\bDevScenario\s*=(?!=)\s*([^;]+);")
EXPECTED_SCENARIO_ASSIGN = {(MODULE, "BestiaryDevScenario.None"), (GUIDE, "BestiaryGuideJudges.ScenarioFor(Steps[next].Step)"),
                            (GUIDE, "previousScenario")}
# 提示条读数要列出的新读数（场景、各槽位只数、习性次数、别的图张数）。
READING_FIELDS = ("Scenario", "AtNight", "Indoor", "Weather", "RareHere", "NightSpawned", "WeatherSpawned", "RareSpawned",
                  "EliteSpawned", "FollowersSpawned", "PackFollowing", "FleeStarts", "RareFlees", "Routs", "Scavenges", "Hunts",
                  "Calls", "AbilityKinds", "AbilityUses", "OtherBiomesSeen")


def raw(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def read(rel):
    return clean_source(raw(rel))


def body_of(source, signature, start=0):
    at = source.find(signature, start)
    if at < 0:
        return None
    brace = source.find("{", at + len(signature) - 1)
    if brace < 0:
        return None
    depth = 0
    for i in range(brace, len(source)):
        if source[i] == "{":
            depth += 1
        elif source[i] == "}":
            depth -= 1
            if depth == 0:
                return source[brace + 1:i]
    return None


def dev_regions(source):
    """#if BOSSRUSH_DEV 到配对 #endif 的区间（按 #if / #endif 配对计数）。"""
    regions, stack = [], []
    for m in re.finditer(r"^[ \t]*#(if|endif)\b([^\n]*)$", source, re.M):
        if m.group(1) == "if":
            stack.append((m.start(), m.group(2).strip() == "BOSSRUSH_DEV"))
        elif stack:
            start, dev = stack.pop()
            if dev:
                regions.append((start, m.end()))
    return regions


def inside_dev(source, pos):
    return any(start <= pos < end for start, end in dev_regions(source))


def dev_observe_bodies(source):
    """源码里每个 DevObserve(… ref BestiaryGuideSnapshot <名> …) 方法：[(声明处, 参数名, 方法体)]。调用（后面跟分号）不算。"""
    found = []
    for m in re.finditer(r"\bDevObserve\s*\(([^)]*)\)\s*\{", source):
        param = re.search(r"\bref\s+BestiaryGuideSnapshot\s+(\w+)", m.group(1))
        if not param:
            continue
        body = body_of(source, m.group(0)[:-1].rstrip(), m.start())
        if body is not None:
            found.append((m.start(), param.group(1), body))
    return found


def first_statement(body):
    return " ".join(body.strip().split(";", 1)[0].split()) + ";" if body and body.strip() else ""


def manual_save_errors(bench, controls, travel):
    def ordered(source, signature, *tokens):
        body = body_of(source, signature) or ""
        end = 0
        for token in tokens:
            at = body.find(token, end)
            if at < 0:
                return False
            end = at + len(token)
        return True

    checks = (
        (bench, "internal BestiaryTestSave(MonoBehaviour owner)", "绑定换档事件与宿主销毁", "SavesSystem.OnSetFile += OnSetFile;",
         "GetCancellationTokenOnDestroy().Register(Dispose)"),
        (bench, "private void OnSetFile()", "换档即时作废", "Dispose();"),
        (bench, "public void Dispose()", "作废时退订", "subscribed = false;", "SavesSystem.OnSetFile -= OnSetFile;", "ownerDestroyed.Dispose();"),
        (bench, "internal static bool CanWrite(out string reason)", "复用专用档标记且拒绝并行验收", "F3GameplayValidationRunner.HasActiveSession",
         "!F3GameplayValidationRunner.IsDedicatedCurrentSlot()", "return reason == null;"),
        (bench, "internal static BestiaryTestBench Open(ModBehaviour owner, out string reason)", "开台前验证及绑定",
         "if (!BestiaryTestSave.CanWrite(out reason)) return null;", "AddComponent<BestiaryTestBench>()", "new BestiaryTestSave(bench)"),
        (bench, "internal bool CanWrite(out string reason)", "动作核原档身份再核写入门", "if (!OwnsTestSave)", "return false;",
         "return BestiaryTestSave.CanWrite(out reason);"),
        (bench, "private void Run(BenchCase c)", "执行动作前核原档", "if (!CanWrite(out why))", "c.Start(run)"),
        (bench, "private void TickRun()", "轮询动作前核原档", "if (!CanWrite(out why))", "run.Case.Probe(run)"),
        (bench, "private void JudgeByHand(bool pass)", "人工判据核原档", "!OwnsTestSave) return;", "Record("),
        (bench, "private void Stop()", "关台同时作废会话", "testSave.Dispose();", "Destroy(this);"),
        (bench, "private void OnDestroy()", "销毁时释放身份订阅", "testSave.Dispose();", "restores[i]()"),
        (controls, "private static void GiveForTest(Func<string> give, Action<string, bool> report)", "发物资前核专用档",
         "if (!BestiaryTestSave.CanWrite(out reason))", "report(give(), false);"),
        (controls, "private static bool SpawnNext(out string message)", "单次刷怪前核专用档", "if (!BestiaryTestSave.CanWrite(out message))",
         "raid.DevSpawnFamily("),
        (controls, "private static bool StartSpawnEach(ModBehaviour host, out string message)", "批量刷怪前核专用档",
         "if (!BestiaryTestSave.CanWrite(out message))", "new BestiaryTestSave(host)", "SpawnEachRoutine(raid, testSave)"),
        (controls, "private static IEnumerator SpawnEachRoutine(BestiaryRaid raid, BestiaryTestSave testSave)", "逐只刷怪及重试前核原档",
         "do", "if (!testSave.IsCurrent || !BestiaryTestSave.CanWrite(out gate)) yield break;", "raid.DevSpawnFamily(", "while (true);", "finally",
         "testSave.Dispose();"),
        (travel, "private static bool CanContinueTravel(BestiaryTestBench bench, TravelState t)", "跨图续跑复用测试台写入门",
         "if (bench != null && bench.CanWrite(out reason)) return true;", "return false;"),
        (travel, "private static IEnumerator Travel(BestiaryTestBench bench, BestiaryBiome biome, TravelState t)", "每段跨图前核原档",
         "if (!CanContinueTravel(bench, t)) yield break;", "ReturnToBase(bench, t)", "if (!CanContinueTravel(bench, t)) yield break;",
         "SceneLoader.Instance.LoadScene(", "if (t.Error != null || !CanContinueTravel(bench, t)) yield break;", "TidegateRuntimeModule.DevBoard(",
         "SkyIslandSession.Enter(", "if (SettleTravelLoss(t) && CanContinueTravel(bench, t)) LastShiftSession.Enter("),
        (travel, "private static IEnumerator WaitFor(BestiaryTestBench bench, Func<bool> done, float seconds, TravelState t, string timeout)",
         "切图等待核原档再检查到达", "while (bench != null && bench.OwnsTestSave)", "if (done()) yield break;"),
    )
    errors = [label for source, sig, label, *tokens in checks if not ordered(source, sig, *tokens)]
    if "private readonly int slot = SavesSystem.CurrentSlot;" not in bench \
            or "return subscribed && SavesSystem.CurrentSlot == slot;" not in bench \
            or "return host != null && testSave != null && testSave.IsCurrent;" not in bench:
        errors.append("换档事件和当前槽编号双重校验")
    return errors


def manual_save_reverse_errors(bench, controls, travel):
    probes = (
        (0, "F3GameplayValidationRunner.IsDedicatedCurrentSlot()", "false", "复用专用档标记且拒绝并行验收"),
        (0, "private void OnSetFile() { Dispose(); }", "private void OnSetFile() { }", "换档即时作废"),
        (0, "if (!BestiaryTestSave.CanWrite(out reason)) return null;", "", "开台前验证及绑定"),
        (0, "if (!CanWrite(out why)) { Note(why); Stop(); return; }", "", "轮询动作前核原档"),
        (1, "if (!testSave.IsCurrent || !BestiaryTestSave.CanWrite(out gate)) yield break;", "", "逐只刷怪及重试前核原档"),
        (2, "if (t.Error != null || !CanContinueTravel(bench, t)) yield break;", "if (t.Error != null) yield break;", "每段跨图前核原档"),
        (2, "while (bench != null && bench.OwnsTestSave)", "while (true)", "切图等待核原档再检查到达"),
    )
    errors = []
    for i, good, broken, expected in probes:
        sources = [bench, controls, travel]
        if good not in sources[i]:
            errors.append("测试档反向验证缺少探针位置：" + expected)
            continue
        sources[i] = sources[i].replace(good, broken, 1)
        if expected not in manual_save_errors(*sources):
            errors.append("测试档反向验证应转红：" + expected)
    return errors


SEGMENT_CALL = re.compile(r'\bS\(\s*((?:"(?:[^"\\]|\\.)*"\s*,?\s*)+)\)')
ENTER_VERBS = ("enter_raid", "enter_mod", "enter_arena")


def bench_segment_errors(sources):
    """6d：测试台的成套项与全部连测（BestiaryTestBenchSegments.cs）及其在全自动里的接线。"""
    errors = []
    segments, eyes = sources[BENCH_SEGMENTS], sources[BENCH_EYES]
    runner, bestiary, actions = sources[AUTOTEST_BENCH], sources[AUTOTEST_BESTIARY], sources[AUTOTEST_ACTIONS]
    table = json.loads(raw(AUTOTEST_TABLE))
    stages = {s["id"]: s for s in table.get("stages", [])}
    steps = {s["id"]: s for s in table.get("steps", [])}
    calls = [STRING.findall(m.group(1)) for m in SEGMENT_CALL.finditer(segments)]
    if len(calls) < 40:
        errors.append("%s 里没能解析出成套项按钮（S(id, 中文, 英文, 段或步骤…)，只找到 %d 个）" % (BENCH_SEGMENTS, len(calls)))
    ids = set()
    for lits in calls:
        if len(lits) < 4:
            errors.append("成套项 %s 没写要跑的段或步骤" % (lits[0] if lits else "?"))
            continue
        if lits[0] in ids:
            errors.append("成套项 id %s 重复" % lits[0])
        ids.add(lits[0])
        for pick in lits[3:]:
            if pick not in stages and pick not in steps:
                errors.append("成套项 %s 写的 %s 不在 %s 里（段 id 或步骤 id）" % (lits[0], pick, AUTOTEST_TABLE))
    # 出击段第一步不进图的，运行器要知道借哪一步进图（否则这一段在基地里空跑）。
    entry = body_of(runner, "private static string BenchStageEntry(string stageId)") or ""
    for sid, stage in stages.items():
        if stage.get("when") != "raid":
            continue
        first = next((s for s in table["steps"] if s.get("stage") == sid), None)
        if first is None or any(a.split(":", 1)[0] in ENTER_VERBS for a in first.get("actions", [])):
            continue
        if '"%s"' % sid not in entry:
            errors.append("出击段 %s 第一步不进图，%s 的 BenchStageEntry 没写借哪一步" % (sid, AUTOTEST_BENCH))
    for borrowed in re.findall(r'return\s+"(BEST_AUTO_\w+)"', entry):
        if borrowed not in steps:
            errors.append("BenchStageEntry 借的 %s 不在步骤表里" % borrowed)
    for token, why in (("F3GameplayValidationRunner.TryStartBestiaryBench(", "成套项借全自动开跑"),
                       ("F3GameplayValidationRunner.BenchRunning(", "成套项按这一段是否还在跑判进度（进天空岛那几步 IsRunning 为假）"),
                       ("bench.ShowExternalEyes(", "全自动停下等人判时把提示交给测试台"),
                       ("bench.RecordExternal(", "全自动每一步的结论记进测试台日志"),
                       ("F3GameplayValidationRunner.TryCancel(out ", "「停止」请求全自动停下并还原"),
                       ("Expand = () => MarathonCases(bench)", "全部连测轮到时才展开（到了新图才知道能测什么）"),
                       ("BestiaryNews.DevFlippedToday = true;", "日报头条只改内存"),
                       ("bench.AddRestore(", "日报与见闻的开关关测试台时还原")):
        if token not in segments:
            errors.append("%s 缺 %s（%s）" % (BENCH_SEGMENTS, token, why))
    start = body_of(bestiary, "internal static bool TryStartBestiaryBench(ModBehaviour host, BestiaryBenchSegment segment, out string reason)") or ""
    entry = body_of(bestiary, "internal static bool TryStartBestiaryAutotest(ModBehaviour host, out string reason)") or ""
    if "ReferenceEquals(_instance._benchSegment.Bench, openBench)" not in entry or "!openBench.OwnsTestSave" not in entry or "ReferenceEquals(BestiaryTestBench.Find(host), segment.Bench)" not in start:
        errors.append("成套入口共享测试档门，且仅允许自己的活动测试台")
    if "BenchSelect(" not in start or "TryStartBestiaryAutotest(host, out reason)" not in start:
        errors.append("%s 的 TryStartBestiaryBench 要先选步骤（BenchSelect）再走全自动同一个开跑门（TryStartBestiaryAutotest）" % AUTOTEST_BESTIARY)
    for token, why in (("!AutotestStageSelected(stage)", "会话逐段跳过没选中的出击段"),
                       ("if (_benchSegment != null) BenchRestoreTail();", "还原段收回岚潮阶段、风暴与地图 Boss 的内存覆盖"),
                       ("_autotest.ExpectedSteps = AutotestSelectedStepCount(table);", "应跑步骤数按选中的算")):
        if token not in bestiary:
            errors.append("%s 缺 %s（%s）" % (AUTOTEST_BESTIARY, token, why))
    if not re.search(r"\bCompleteSession\(\);\s*BenchSessionEnded\(\);", bestiary):
        errors.append("%s 的会话 finally 要在 CompleteSession() 之后紧接 BenchSessionEnded()（把结论交给测试台）" % AUTOTEST_BESTIARY)
    for token, why in (("!AutotestStepSelected(step)", "逐步问测试台这一段要不要跑"),
                       ("- AutotestEyesSeconds(step.Id) > step.BudgetSeconds", "等人看的时间不算步骤预算"),
                       ("yield return AutotestShotOrEyes(record, step, i, CaptureAutotestShot(", "shot 截完停下等人判"),
                       ("yield return AutotestShotOrEyes(record, step, n == count - 1 ? i : -1, CaptureAutotestShot(", "burst 最后一张截完停下等人判")):
        if token not in actions:
            errors.append("%s 缺 %s（%s）" % (AUTOTEST_ACTIONS, token, why))
    # 测试台自己借的那一轮在跑时，测试台的写入门要放行它自己；否则 TickRun 因「全自动正在运行」把测试台连同这一段一起关掉。
    gate = body_of(sources[BENCH], "internal bool CanWrite(out string reason)") or ""
    owned = body_of(runner, "internal static bool BenchSessionOwnedBy(BestiaryTestBench bench)") or ""
    at_owner, at_owned = gate.find("if (!OwnsTestSave)"), gate.find("F3GameplayValidationRunner.BenchSessionOwnedBy(this)")
    if at_owner < 0 or at_owned < at_owner or gate.find("return BestiaryTestSave.CanWrite(out reason);") < at_owned \
            or "_instance._running" not in owned or "ReferenceEquals(_instance._benchSegment.Bench, bench)" not in owned:
        errors.append("测试台写入门要在核原档之后、核全自动之前放行自己借的那一轮（BenchSessionOwnedBy 按这一段的 Bench 比对）")
    if "ReturnToBase(bench, t)" not in segments or "LoadBaseScene(" in segments:
        errors.append("%s 回基地要走 ReturnToBase（先送回失物），不直接调 LoadBaseScene" % BENCH_SEGMENTS)
    eyes_body = body_of(runner, "private IEnumerator AutotestBenchEyes(F3AutotestStepRecord record, string lookCn, F3AutotestStep step, int index)") or ""
    wait_loop = body_of(eyes_body, "while (ask.Verdict == 0 && segment.Bench != null && !ShouldAbort())") or ""
    if "_suiteStartedAt += now - last;" not in wait_loop or 'AutotestAssertion("eyes", "FAIL", "owner_marked_fail", metrics)' not in eyes_body:
        errors.append("%s 的 AutotestBenchEyes 要在等人的循环里逐帧把会话预算往后顺延（否则等久了会话超时），并把「不通过」记成 eyes 断言 FAIL" % AUTOTEST_BENCH)
    if "BestiaryBenchEyesPrompt.Create(" not in sources[BENCH] or "BossRushUILayers.Toast" not in eyes:
        errors.append("测试台的「等你看」提示要由 %s 建（画在弹窗之上的 Toast 层）" % BENCH_EYES)
    if '"DebugAndTools/BestiaryTestBenchEyes.cs":' not in raw(HUD_GUARD):
        errors.append("「等你看」提示要登记在 %s 的模态清单" % HUD_GUARD)
    news = sources[NEWS]
    for name in ("DevForceLine", "DevFlippedToday", "DevLines"):
        hits = [m.start() for m in re.finditer(r"\b%s\b" % name, news)]
        if not hits:
            errors.append("%s 缺 %s" % (NEWS, name))
        for pos in hits:
            if not inside_dev(news, pos):
                errors.append("%s 的 %s 不在 #if BOSSRUSH_DEV 里（正式构建的日报与问候不能被它改）" % (NEWS, name))
    return errors


# 6e. 外观陈列：只看样子的假人（停 AI、无敌、不掉箱、不进百兽志这一趟的计数），格子与主角连通，销毁时收干净。
SHOWCASE_MAKE = (
    "clone.setActiveByPlayerDistance = false;", "clone.dropBoxOnDead = false;", "BestiaryActors.Tune(clone, family);",
    "created = await clone.CreateCharacterAsync(position, facing, scene, null, false);",
    "SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);", "BestiaryActors.Adopt(created, family);",
    "EclipseBloomBoss.StopVanillaAI(created);", "created.Health.SetInvincible(true);",
)
SHOWCASE_BANNED = ("DevSpawnFamily", "SavesSystem", "BestiaryLedger", "SetTeam(", "lootUsed", "spawnedByFamily", "FindObjectsOfType",
                   "FindObjectOfType", "GetComponentsInChildren")


def showcase_errors(showcase, cases, exhibit):
    errors = []
    make = body_of(exhibit, "internal static async UniTask<BestiaryExhibit> Create(BestiaryFamily family, Vector3 position, Vector3 facing, int scene, bool bar, Func<bool> cancelled)") or ""
    if "await BestiaryExhibit.Create(family, slot.Position, slot.Facing, scene, true, () => closed)" not in showcase:
        errors.append("外观陈列要经 BestiaryExhibit.Create 造假人（与地底百兽厅同一份）")
    for token in SHOWCASE_MAKE:
        if token not in make:
            errors.append("外观陈列造假人缺 %s（只看样子：关距离休眠与掉箱、走正式 Tune / Adopt、停 AI、无敌）" % token)
    if "CreateCharacterAsync(" in showcase or len(re.findall(r"CreateCharacterAsync\(", exhibit)) != 1:
        errors.append("陈列只许 BestiaryExhibit.Create 一处 CreateCharacterAsync")
    row = body_of(showcase, "private static void Row(int index, Vector3 anchor, Vector3 forward, Vector3 right, int wall, List<Vector3> taken, List<Vector3> row)") or ""
    if "SpawnPositionHelper.TryResolveReachableFrom(raw, anchor, Snap, 0f, out at)" not in row:
        errors.append("外观陈列的格子要经 TryResolveReachableFrom 吸到与主角连通的可走面")
    destroy = body_of(showcase, "private void OnDestroy()") or ""
    if "s.Body.Dispose();" not in destroy or "Destroy(s.Character.gameObject);" not in destroy:
        errors.append("外观陈列销毁时要撤身体、销毁角色")
    for token in SHOWCASE_BANNED:
        if token in showcase:
            errors.append("外观陈列不许碰 %s（不占百兽志这一趟的名额与计数、不写存档、不改阵营、不做全场景查找）" % token)
    case = body_of(cases, "private static BenchCase ShowcaseCase(BestiaryTestBench bench, string id, List<BestiaryFamily> families, string whatCn, string whatEn)") or ""
    if "BestiaryShowcase.Show(families)" not in case or "bench.AddRestore(BestiaryShowcase.Clear);" not in case:
        errors.append("测试台的外观陈列要经 BestiaryShowcase.Show 发起，并登记 AddRestore(BestiaryShowcase.Clear)（关面板时收起）")
    parade = body_of(showcase, "private IEnumerator ParadeRoutine()") or ""
    for token in ("MakeInto(slot,", "yield return new WaitForEndOfFrame();", "hideForShot(true);", "Capture(Path.Combine(photoDir, file));",
                  "hideForShot(false);", "RemoveNewest();"):
        if token not in parade:
            errors.append("逐个拍照缺 %s（走同一个 Make、帧末截屏、截图那一帧藏面板、拍完收走）" % token)
    removal = body_of(showcase, "private void RemoveNewest()") or ""
    if "s.Body.Dispose();" not in removal or "Destroy(s.Character.gameObject);" not in removal:
        errors.append("逐个拍照拍完要撤身体、销毁角色")
    pcase = body_of(cases, "private static BenchCase ParadeCase(BestiaryTestBench bench, string id, List<BestiaryFamily> families, string whatCn, string whatEn)") or ""
    if "BestiaryShowcase.Parade(families, bench.HideForShot)" not in pcase or "bench.AddRestore(BestiaryShowcase.Clear);" not in pcase:
        errors.append("测试台的逐个拍照要经 BestiaryShowcase.Parade(families, bench.HideForShot) 发起，并登记 AddRestore(BestiaryShowcase.Clear)")
    return errors


def drop_last(source, token, replacement=""):
    at = source.rfind(token)
    return source if at < 0 else source[:at] + replacement + source[at + len(token):]


def main():
    errors = []
    sources = {rel: read(rel) for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS, CALLSITE, PROMO, RAID, MODULE, BENCH, BENCH_CASES, BENCH_TRAVEL, BREED, ABILITIES, TIDEGATE,
                                          BENCH_SEGMENTS, BENCH_EYES, BENCH_SHOWCASE, EXHIBIT, AUTOTEST_BENCH, AUTOTEST_BESTIARY, AUTOTEST_ACTIONS, NEWS)}
    # 生态那份由另一条线在写：还没有文件时按空源码处理，靠它填的字段会在第 7 节报没人填。
    sources[ECOLOGY] = read(ECOLOGY) if (ROOT / ECOLOGY).exists() else ""
    guide, judges, overlay, controls = sources[GUIDE], sources[JUDGES], sources[OVERLAY], sources[CONTROLS]

    # 1. 整份 Dev；判据纯。
    for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS, BENCH, BENCH_CASES, BENCH_TRAVEL, BENCH_SEGMENTS, BENCH_EYES, BENCH_SHOWCASE, AUTOTEST_BENCH):
        src = sources[rel]
        regions = dev_regions(src)
        stripped = src.strip()
        if not stripped.startswith("#if BOSSRUSH_DEV") or not stripped.endswith("#endif") or not regions \
                or max(end for _, end in regions) < len(src.rstrip()):
            errors.append("%s 必须整份包在 #if BOSSRUSH_DEV … #endif 里（正式构建不编入）" % rel)
    for token in ("using UnityEngine", "using Duckov", "UnityEngine.", "Debug.", "Time.", "L10n.", "LevelManager",
                  "BestiaryRaid", "GameObject", "MonoBehaviour"):
        if token in judges:
            errors.append("%s 引用了 %s：判据要保持纯，执行回归直接编这份文件" % (JUDGES, token))

    # 2. 剧本覆盖每一项、双语、对得上人工步骤。
    enum = re.search(r"enum\s+BestiaryGuideStep\s*\{([^}]*)\}", judges)
    members = [m.strip() for m in enum.group(1).split(",") if m.strip()] if enum else []
    if not members:
        errors.append("%s 里找不到 BestiaryGuideStep 枚举" % JUDGES)
    judge_body = body_of(judges, "internal static BestiaryGuideVerdict Judge(") or ""
    for member in members:
        if "case BestiaryGuideStep.%s:" % member not in judge_body:
            errors.append("判据 Judge 缺 %s 的分支" % member)
    table = body_of(guide, "private static readonly StepInfo[] Steps =") or ""
    chunks = table.split("S(BestiaryGuideStep.")[1:]
    seen, ids = [], []
    for chunk in chunks:
        name = re.match(r"(\w+)\s*,", chunk)
        texts = STRING.findall(chunk)
        if not name or len(texts) < 7:
            errors.append("剧本项格式不对：S(BestiaryGuideStep.%s …" % chunk[:30])
            continue
        seen.append(name.group(1))
        ids.append(texts[0])
        for i, label in ((1, "标题"), (3, "做什么"), (5, "预期")):
            if not CJK.search(texts[i]):
                errors.append("剧本项 %s 的%s缺中文" % (name.group(1), label))
            if not texts[i + 1].strip() or CJK.search(texts[i + 1]):
                errors.append("剧本项 %s 的%s缺英文或英文里混了中文" % (name.group(1), label))
    for member in members:
        if seen.count(member) != 1:
            errors.append("剧本里 %s 出现了 %d 次（每一项恰好一次）" % (member, seen.count(member)))
    for name in seen:
        if name not in members:
            errors.append("剧本项 %s 不是判据的枚举成员" % name)
    if len(set(ids)) != len(ids):
        errors.append("剧本项的用例号重复：%s" % ids)
    for case_id in ids:
        if not re.fullmatch(r"\d{2}[a-z]?", case_id):
            errors.append("剧本项的用例号 %s 不是 01a / 08 这种两位数字加可选小写字母" % case_id)
    if ids != sorted(ids):
        errors.append("剧本项要按用例号排序（] / [ 键按数组顺序翻页）：现在是 %s" % ids)
    coverage = json.loads(raw(COVERAGE))
    manual = set()
    summary_counts = []
    for feature in coverage.get("features", coverage if isinstance(coverage, list) else []):
        if isinstance(feature, dict) and feature.get("id") == "BESTIARY":
            manual = {m.get("id") for m in feature.get("manual", [])}
            for m in feature.get("manual", []):
                for key in ("steps", "expected"):
                    summary_counts += [int(n) for n in re.findall(r"GUIDE_SUMMARY pass=(\d+)", m.get(key, ""))]
    if not summary_counts:
        errors.append("%s 的 BESTIARY 人工步骤要写出结束时的汇总行 GUIDE_SUMMARY pass=<剧本项数>" % COVERAGE)
    for count in summary_counts:
        if count != len(seen):
            errors.append("%s 写的结束汇总 GUIDE_SUMMARY pass=%d 与剧本项数 %d 不一致" % (COVERAGE, count, len(seen)))
    if not manual:
        errors.append("%s 里找不到 BESTIARY 的人工步骤" % COVERAGE)
    cases = {"M_BESTIARY_" + i[:2] for i in ids}
    for case in sorted(cases - manual):
        errors.append("剧本用例 %s 在 %s 的 BESTIARY 人工步骤里不存在" % (case, COVERAGE))
    autotest_rows = {}
    for row in json.loads(raw(AUTOTEST_TABLE)).get("coverage", []):
        autotest_rows[row.get("checklist")] = row.get("class")
    for case, why in sorted(AUTOTEST_ONLY.items()):
        if not why:
            errors.append("AUTOTEST_ONLY 的 %s 没写理由" % case)
        if case in cases:
            errors.append("%s 已经有剧本项了，从 AUTOTEST_ONLY 里删掉" % case)
        if case not in manual:
            errors.append("AUTOTEST_ONLY 的 %s 不在 %s 的 BESTIARY 人工步骤里" % (case, COVERAGE))
        if autotest_rows.get(case) not in ("auto", "shot"):
            errors.append("AUTOTEST_ONLY 的 %s 要在 %s 的覆盖表里是 auto / shot 行（只由全自动覆盖）" % (case, AUTOTEST_TABLE))
    for case in sorted(manual - cases - set(AUTOTEST_ONLY)):
        errors.append("人工步骤 %s 没有对应的剧本项" % case)
    if 'return "M_BESTIARY_" + Steps[step].Id;' not in guide:
        errors.append("日志与提示条的用例号要统一由 CaseId 拼成 M_BESTIARY_<项>")

    # 3. 热键门控只有一份。
    gate = body_of(overlay, "internal static bool HotkeysAllowed()") or ""
    for token in SHARED_GATE:
        if token not in gate:
            errors.append("DevStepOverlay.HotkeysAllowed 缺 %s（F3 / 暂停 / 模态 / 文本框里不能吃提示条热键）" % token)
    for rel, src in ((GUIDE, guide), (PROMO, sources[PROMO])):
        keys = body_of(src, "private void HandleKeys()")
        if keys is None or first_statement(keys) != GATE_CALL:
            errors.append("%s 的 HandleKeys 第一句必须是 %s" % (rel, GATE_CALL))
        for token in ("InputManager.InputActived", "currentSelectedGameObject", "Input.GetKeyDown", "IsModalInputPaused"):
            if token in src:
                errors.append("%s 又自己写了一份输入判断（%s）：热键门控统一走 DevStepOverlay" % (rel, token))
    guide_keys = set(re.findall(r"KeyCode\.(\w+)", body_of(guide, "private void HandleKeys()") or ""))
    if len(guide_keys) < 5:
        errors.append("%s 的 HandleKeys 要有下一项、上一项、记通过、记不通过、结束五个热键" % GUIDE)
    for key in sorted(guide_keys):
        if key.startswith("Keypad") or key in FULL_SIZE_ONLY_KEYS:
            errors.append("%s 的热键 KeyCode.%s 只有全尺寸键盘才有：owner 的键盘没有小键盘和导航键，改用主键区的键" % (GUIDE, key))
    ensure = body_of(sources[PROMO], "private void EnsureOverlay()") or ""
    if "DevStepOverlay.Create(" not in ensure:
        errors.append("录制模式的提示条要经 DevStepOverlay.Create 建（与验收引导同一份画布构造）")
    update = body_of(guide, "private void Update()") or ""
    if "PromoRecordingDirector.Find(host) == null" not in update.split("canvas.enabled = visible;")[0]:
        errors.append("引导的 visible 要在录制模式开着时为假（两条提示条同一位置）")
    if not re.search(r"if \(visible && !AutotestOwnsGuide\) HandleKeys\(\);", update):
        errors.append("引导只在提示条显示且非自动验收时接受人工热键")
    if '"DebugAndTools/BestiaryTestGuide.cs", None, "private void Update()"' not in raw(HUD_GUARD):
        errors.append("引导提示条要登记进 PersistentHudVisibilityGuard 的常驻清单（跟随官方 HUD 与暂停）")

    # 4. 节流与记录。
    if "private const float PollSeconds = 0.5f;" not in guide:
        errors.append("引导每 0.5 秒取一次数（PollSeconds = 0.5f）")
    tail = update.split("pollTimer -= Time.unscaledDeltaTime;", 1)
    if len(tail) != 2 or not re.search(r"if \(pollTimer > 0f\) return;\s*pollTimer = PollSeconds;\s*Poll\(\);", tail[1]):
        errors.append("引导的 Update 要按 unscaled 计时节流，到点才 Poll")
    if len(re.findall(r"\bObserve\(", guide)) != 2:
        errors.append("Observe 只许在 Poll 里调一次（取数不能每帧跑）")
    poll = body_of(guide, "private void Poll()") or ""
    if "Observe(out raid)" not in poll:
        errors.append("取数要在 Poll 里")
    if "if (BestiaryGuideJudges.Settle(ref pendingState, ref pendingPolls, live.State)) LatchAuto(live);" not in poll:
        errors.append("自动结论要经纯函数 Settle 防抖后才记")
    latch = body_of(guide, "private void LatchAuto(BestiaryGuideVerdict verdict)") or ""
    if "BestiaryGuideJudges.AutoMark(marks[index], manual[index], verdict.State)" not in latch:
        errors.append("自动结论落到记录上要经纯函数 AutoMark（手动优先、失败盖通过）")
    start = body_of(guide, "private void StartStep(int next)") or ""
    for token in ("pendingPolls = 0;", "pendingState = BestiaryGuideState.Waiting;", "live = new BestiaryGuideVerdict"):
        if token not in start:
            errors.append("换步骤时要清掉防抖与上一项的判定（缺 %s）" % token)
    by_hand = body_of(guide, "private void MarkByHand(BestiaryGuideMark mark)") or ""
    if "manual[index] = true;" not in by_hand:
        errors.append("手动记录要标成手动，之后的自动判定不再改它")

    # 5. 只读；掉落预算覆盖只有三处。
    for rel in (GUIDE, JUDGES, OVERLAY, CONTROLS):
        for token in WRITE_TOKENS:
            if token in sources[rel]:
                errors.append("%s 出现 %s：验收引导只读，不刷怪、不改阵营、不碰存档、不做全场景查找" % (rel, token))
    assigns = set()
    for folder in ("Bestiary", "DebugAndTools"):
        for path in (ROOT / folder).rglob("*.cs"):
            rel = path.relative_to(ROOT).as_posix()
            for m in LOOT_ASSIGN.finditer(clean_source(path.read_text(encoding="utf-8-sig"))):
                assigns.add((rel, m.group(1).strip()))
    if assigns != EXPECTED_ASSIGN:
        errors.append("DevLootBudget 的赋值应恰好是模块默认值、引导开始设 GuideLootBudget、引导销毁还原：现在是 %s" % sorted(assigns))
    begin = body_of(guide, "internal static BestiaryTestGuide Begin(ModBehaviour owner)") or ""
    save_at = begin.find("guide.previousLootBudget = BestiaryRuntimeModule.DevLootBudget;")
    set_at = begin.find("BestiaryRuntimeModule.DevLootBudget = BestiaryGuideJudges.GuideLootBudget;")
    if save_at < 0 or set_at < 0 or save_at > set_at:
        errors.append("引导开始时要先存旧的掉落预算覆盖，再设成 GuideLootBudget")
    if "PromoRecordingDirector.End(owner);" not in begin:
        errors.append("开引导要先停掉录制模式（两条提示条同一位置）")
    scenario_assigns = set()
    for folder in ("Bestiary", "DebugAndTools"):
        for path in (ROOT / folder).rglob("*.cs"):
            rel = path.relative_to(ROOT).as_posix()
            for m in SCENARIO_ASSIGN.finditer(clean_source(path.read_text(encoding="utf-8-sig"))):
                scenario_assigns.add((rel, " ".join(m.group(1).split())))
    if scenario_assigns != EXPECTED_SCENARIO_ASSIGN:
        errors.append("DevScenario 的赋值应恰好是模块默认值 None、换项时按 ScenarioFor 设、引导销毁还原：现在是 %s" % sorted(scenario_assigns))
    save_scenario = begin.find("guide.previousScenario = BestiaryRuntimeModule.DevScenario;")
    first_step = begin.find("guide.StartStep(0);")
    if save_scenario < 0 or first_step < 0 or save_scenario > first_step:
        errors.append("引导开始时要先存旧的 DevScenario，再进第一项（StartStep 会改它）")
    if "BestiaryRuntimeModule.DevScenario = BestiaryGuideJudges.ScenarioFor(Steps[next].Step);" not in start:
        errors.append("换项时要按纯函数 ScenarioFor 设 DevScenario（StartStep 里）")
    destroy = body_of(guide, "private void OnDestroy()") or ""
    for token in ("BestiaryRuntimeModule.DevLootBudget = previousLootBudget;", "BestiaryRuntimeModule.DevScenario = previousScenario;",
                  "Destroy(overlayRoot);", '"GUIDE_SUMMARY pass="', '"F3_STATUS\\n"'):
        if token not in destroy:
            errors.append("引导销毁时缺 %s（还原掉落预算与 Dev 场景、销毁提示条、写汇总与本趟状态）" % token)

    # 6. 两个按钮：全自动一个、需要人工的引导一个（owner 2026-11-30：「百兽志一个全自动验收、一个需要人工的，总共两个按钮」）。
    build = body_of(controls, "internal static void Build(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)")
    if build is None:
        errors.append("%s 的 Build 要接 close（开引导时关掉 F3 菜单）" % CONTROLS)
    else:
        if len(re.findall(r"\bButton\(", build)) != 2:
            errors.append("F3 百兽志区只许两个按钮（全自动一个、人工引导一个，owner 2026-11-30），现在 %d 个" % len(re.findall(r"\bButton\(", build)))
        for token in ("F3GameplayValidationRunner.StartBestiaryAutotestFromPanel(host)", "F3GameplayValidationRunner.IsRunning",
                      "BestiaryTestGuide.Begin(host)", "BestiaryTestGuide.End(host)", "close();"):
            if token not in build:
                errors.append("F3 百兽志区的按钮缺 %s" % token)
        auto_at, guard_at = build.find("StartBestiaryAutotestFromPanel"), build.find("F3GameplayValidationRunner.IsRunning")
        end_at = build.find("BestiaryTestGuide.End(host)")
        if guard_at < 0 or end_at < 0 or guard_at > end_at:
            errors.append("人工引导按钮要先看全自动是不是正在跑（引导是它开的），再结束 / 开始引导")
        if "BuildTestKit(panel.transform, host, close, report);" not in build:
            errors.append("F3 百兽志区要在两个验收按钮下面挂测试工具 BuildTestKit（owner 2026-12-01：一键给装备、一键刷怪）")
    # 6b. 测试工具（owner 2026-12-01）：五个按钮，发东西走动态注册表 + 官方 SendToPlayer，刷怪只走 DevSpawnFamily；
    #     不碰全自动的会话与引导，不绕开存活 / 性能上限；第五个开 / 关测试台。
    kit = body_of(controls, "private static void BuildTestKit(Transform parent, ModBehaviour host, Action close, Action<string, bool> report)")
    if kit is None:
        errors.append("%s 缺 BuildTestKit（测试工具：一键给装备、给物资、刷下一种、各刷一只、测试台）" % CONTROLS)
    else:
        if len(re.findall(r"\bButton\(", kit)) != 5:
            errors.append("测试工具应是五个按钮（给装备、给物资、刷下一种、各刷一只、测试台），现在 %d 个" % len(re.findall(r"\bButton\(", kit)))
        for token in ("GiveForTest(GiveGear, report)", "GiveForTest(GiveSupplies, report)", "SpawnNext(out message)",
                      "StartSpawnEach(host, out message)", "BestiaryTestBench.Open(host, out reason)", "BestiaryTestBench.Close(host)"):
            if token not in kit:
                errors.append("测试工具缺 " + token)
        for token in ("StartBestiaryAutotestFromPanel", "BestiaryTestGuide.Begin", "BestiaryTestGuide.End"):
            if token in kit:
                errors.append("测试工具不许碰验收入口 " + token + "（它不算验收）")
    give = body_of(controls, "private static int GiveRange(int first, int kinds, int each, List<int> failed)") or ""
    if "BossRushDynamicItemRegistry.EnsureRegistered(id)" not in give or "ItemUtilities.SendToPlayer(item);" not in give:
        errors.append("测试工具发东西要先经 BossRushDynamicItemRegistry.EnsureRegistered，再走官方 ItemUtilities.SendToPlayer（背包满了进仓库）")
    gear = body_of(controls, "internal static string GiveGear()") or ""
    if "GiveRange(BestiaryItemIds.EquipmentFirst, BestiaryItemIds.EquipmentCount, 1, failed)" not in gear:
        errors.append("一键给装备要按 BestiaryItemIds.EquipmentFirst / EquipmentCount 整段发（本体 + 岚染 54 件），不写字面量")
    for sig in ("private static bool SpawnNext(out string message)", "private static IEnumerator SpawnEachRoutine(BestiaryRaid raid, BestiaryTestSave testSave)"):
        spawn = body_of(controls, sig) or ""
        if "raid.DevSpawnFamily(" not in spawn:
            errors.append("%s 要走 BestiaryRaid.DevSpawnFamily（照挡存活上限、性能上限、冻结与在途）" % sig)
        if re.search(r"\b(?:Spawn|SpawnFollower|CreateCharacterAsync)\s*\(", spawn.replace("DevSpawnFamily(", "")):
            errors.append("%s 不许绕开 DevSpawnFamily 直接造角色" % sig)
    # 6c. 测试台：只走现成的 Dev 入口，开关可还原，挡输入只在鼠标在面板上时，日志齐全，常驻清单有登记。
    # 页面与测试项分在同一 partial 类的两份文件里（行数预算），按一份看。
    bench, cases = sources[BENCH], sources[BENCH_CASES] + "\n" + sources[BENCH_TRAVEL] + "\n" + sources[BENCH_SEGMENTS]
    errors.extend(manual_save_errors(bench, controls, sources[BENCH_TRAVEL]))
    errors.extend(manual_save_reverse_errors(bench, controls, sources[BENCH_TRAVEL]))
    if re.search(r"\b(?:CreateCharacterAsync|SpawnFollower|SetTeam)\s*\(", cases) or re.search(r"(?<!\w)Spawn\s*\(", cases):
        errors.append("%s / %s / %s 不许直接造角色或改阵营：刷怪只走 BestiaryRaid.DevSpawnFamily" % (BENCH_CASES, BENCH_TRAVEL, BENCH_SEGMENTS))
    for token in ("raid.DevSpawnFamily(f.Id, SpawnMeters)", "raid.DevCastAbility(r.Member, player)", "raid.DevTriggerMechanic(mech, m, player)"):
        if token not in cases:
            errors.append("%s 缺 %s（刷怪、放招、触发机制都走现成的 Dev 入口）" % (BENCH_CASES, token))
    for name, suffix, required in (
        ("CastCase", "(BestiaryFamily f, BestiaryAbility a, bool eyes)", ("r.Member.DevAbilityUses(r.Kind)",)),
        ("MechanicCase", "(BestiaryFamily f, BestiaryMechanic mech, string kindCn, string kindEn, string nameCn, string nameEn)", ("r.Member.DevMechanicUses(mech)",)),
        ("KillCase", "(BestiaryFamily f)", ("r.Member.DevDeathObserved", "r.Member.DevDropRolled", "if (expected != dropped)")),
        ("RedMoonCase", "(BestiaryTestBench bench, bool on)", ("raid.DevSetOwnedRedMoon(bench, on, out started)",
            "if (started)", "raid.DevSetOwnedRedMoon(bench, false, out ignored)")),
    ):
        test = body_of(cases, "private static BenchCase " + name + suffix) or ""
        for token in required:
            expected = 2 if name in ("CastCase", "MechanicCase") else 1
            if test.count(token) < expected:
                errors.append("测试台 %s 必须核自己的目标或原出击，缺 %s" % (name, token))
    red_moon_file = ROOT / "Bestiary/Events/BestiaryRaidEvents.cs"
    red_moon = body_of(clean_source(red_moon_file.read_text(encoding="utf-8-sig")),
        "internal string DevSetOwnedRedMoon(object owner, bool on, out bool started)") or ""
    if "if (redMoon) return null;" not in red_moon or "if (ReferenceEquals(devRedMoonOwner, owner)) EndRedMoon();" not in red_moon:
        errors.append("测试台赤月夜只可关闭测试台本轮启动的事件，自然赤月夜保持原样")
    if len(re.findall(r"\bbench\.AddRestore\(", cases)) < 4:
        errors.append("测试台改的无敌、赤月夜、岚潮阶段、天气都要登记 bench.AddRestore（关面板时还原）")
    weather = body_of(cases, "private static BenchCase WeatherCase(BestiaryTestBench bench, Weather weather, string cn, string en)") or ""
    if not re.search(r"bench\.AddRestore\(\(\) =>\s*\{\s*if \(manager == null\) return;\s*manager\.ForceWeather = force;\s*manager\.ForceWeatherValue = value;", weather):
        errors.append("测试台跨图后只还原原 WeatherManager 实例的强制天气")
    update = body_of(bench, "private void Update()") or ""
    if "InputManager.DisableInput(inputBlocker)" not in update or "PointerOver()" not in update:
        errors.append("测试台只在鼠标在面板上时经官方 InputManager.DisableInput 挡输入（不暂停游戏）")
    for token in ('"BENCH_START dir="', '"BENCH_RUN "', '"BENCH "', '"BENCH_EYES "', '"BENCH_END "', '"results.tsv"', '"summary.md"'):
        if token not in bench:
            errors.append("测试台缺日志 %s" % token)
    destroy = body_of(bench, "private void OnDestroy()") or ""
    if "restores[i]()" not in destroy or "WriteSummary();" not in destroy:
        errors.append("测试台销毁时要倒序执行还原并写汇总")
    for rel, sig in ((BREED, "internal string DevCastAbility(BestiaryMember member, CharacterMainControl player)"),
                     (ABILITIES, "internal string DevCastAbility(BestiaryMember m, CharacterMainControl p)")):
        at = sources[rel].find(sig)
        if at < 0 or not inside_dev(sources[rel], at):
            errors.append("%s 的 DevCastAbility 要在 #if BOSSRUSH_DEV 里" % rel)
    if '"DebugAndTools/BestiaryTestBench.cs"' not in raw(HUD_GUARD):
        errors.append("测试台要登记在 %s 的常驻清单（跟随官方 HUD 显隐与暂停）" % HUD_GUARD)
    travel = body_of(cases, "private static IEnumerator Travel(BestiaryTestBench bench, BestiaryBiome biome, TravelState t)") or ""
    for token in ("ReturnToBase(bench, t).Forget();", "LevelManager.loadLevelBeaconIndex = map.beaconIndex;",
                  "SceneLoader.Instance.LoadScene(map.sceneID, null, true)", "TidegateRuntimeModule.DevBoard(report)",
                  "SkyIslandSession.Enter(bench.Host, report)", "LastShiftSession.Enter(bench.Host, report)"):
        if token not in travel:
            errors.append("测试台「去这张图」要走现成入口，缺 %s" % token)
    return_to_base = body_of(cases, "private static async UniTask ReturnToBase(BestiaryTestBench bench, TravelState t)") or ""
    settle = body_of(cases, "private static bool SettleTravelLoss(TravelState t)") or ""
    if not re.search(r"if \(!CanContinueTravel\(bench, t\) \|\| !SettleTravelLoss\(t\) \|\| !CanContinueTravel\(bench, t\)\) return;\s*"
                     r"await SceneLoader\.Instance\.LoadBaseScene\(null, true\);\s*if \(CanContinueTravel\(bench, t\)\) t\.Returned = true;", return_to_base) \
            or "catch (Exception e) { t.Error =" not in return_to_base \
            or "t.Error != null || (t.Returned && InBase()" not in travel:
        errors.append("测试台回基地前要确认失物归还，并等官方加载成功才继续旅程")
    if "if (lost == null || lost.ReturnAll(BestiaryLostEvent.SceneChange)) return true;" not in settle \
            or "if (SettleTravelLoss(t) && CanContinueTravel(bench, t)) LastShiftSession.Enter(bench.Host, report);" not in travel:
        errors.append("测试台从当前出击跨图时要先归还失物，失败不派发下一张图")
    if "raid.DevTriggerMechanic(BestiaryMechanic.Flank, pack[i], player)" not in cases:
        errors.append("测试台的包抄要凑队后对后排经 DevTriggerMechanic 触发")
    tide = sources[TIDEGATE]
    board_at = tide.find("internal static string DevBoard(Action<string, bool> report)")
    board = body_of(tide, "internal static string DevBoard(Action<string, bool> report)") or ""
    if board_at < 0 or not inside_dev(tide, board_at) or "TidegateSession.Enter(module.owner, report, module.PrepareRaidLighting);" not in board:
        errors.append("%s 的 DevBoard 要在 #if BOSSRUSH_DEV 里，并走竹筏交互同一个会话入口与光照委托" % TIDEGATE)

    # 6e. 外观陈列（测试台唯一直接造角色的地方），带内置反向：削掉任一关键约束都要转红。
    errors += showcase_errors(sources[BENCH_SHOWCASE], cases, sources[EXHIBIT])
    for good, bad in (("EclipseBloomBoss.StopVanillaAI(created);", ""), ("created.Health.SetInvincible(true);", ""),
                      ("clone.dropBoxOnDead = false;", ""), ("s.Body.Dispose();", ""),
                      ("SpawnPositionHelper.TryResolveReachableFrom(raw, anchor, Snap, 0f, out at)", "true"),
                      ("RemoveNewest();", ""), ("hideForShot(true);", "")):
        # 取最后一处：s.Body.Dispose() 在 RemoveNewest 与 OnDestroy 都有，OnDestroy 在后；其余只有一处。
        if not showcase_errors(drop_last(sources[BENCH_SHOWCASE], good, bad), cases, drop_last(sources[EXHIBIT], good, bad)):
            errors.append("削掉外观陈列的 %s 时应转红" % good)
    if not showcase_errors(sources[BENCH_SHOWCASE] + "\n// raid.DevSpawnFamily(", cases, sources[EXHIBIT]):
        errors.append("外观陈列碰百兽志这一趟的刷怪入口时应转红")

    # 6d. 成套项与全部连测：借全自动只跑选中的步骤，截图停下等人判；按钮写的 id 都在步骤表里。
    errors += bench_segment_errors(sources)
    for token in ("ReferenceEquals(_instance._benchSegment.Bench, openBench)", "!openBench.OwnsTestSave",
                  "ReferenceEquals(BestiaryTestBench.Find(host), segment.Bench)"):
        broken = dict(sources)
        broken[AUTOTEST_BESTIARY] = broken[AUTOTEST_BESTIARY].replace(token, "true", 1)
        if "成套入口共享测试档门，且仅允许自己的活动测试台" not in bench_segment_errors(broken):
            errors.append("削掉测试台身份或原档验证时应转红：" + token)


    auto_jump = body_of(guide, "internal bool AutoJump(string id)") or ""
    if "StartStep(i);" not in auto_jump:
        errors.append("全自动跳项要走 StartStep（与翻页同一条：换引导场景、清掉上一项的判定）")
    auto_verdict = body_of(guide, "internal BestiaryGuideState AutoVerdict(out BestiaryGuideMark mark, out string caseId, out string reason)") or ""
    if not auto_verdict or re.search(r"\b(marks|manual|live|index)\s*(\[[^\]]*\])?\s*=(?!=)", auto_verdict):
        errors.append("全自动读结论（AutoVerdict）只读：不许改记录、判定与当前项")
    if "BestiaryDebugControls.Build(parent, host, close, report);" not in sources[CALLSITE]:
        errors.append("%s 要把 close 传给百兽志区" % CALLSITE)

    # 7. Dev 访问器与倒下计数。
    raid, module = sources[RAID] + "\n" + read(RAID_PROBE), sources[MODULE]
    for name in ("DevObserve", "DevCountFamily", "DevFamilies"):
        hits = [m.start() for m in re.finditer(r"\b%s\b" % name, raid)]
        if not hits:
            errors.append("%s 缺 %s" % (RAID, name))
        for pos in hits:
            if not inside_dev(raid, pos):
                errors.append("%s 的 %s 不在 #if BOSSRUSH_DEV 里" % (RAID, name))
    for name in ("DevLootBudget", "DevScenario", "DevDescribe"):
        hits = [m.start() for m in re.finditer(r"\b%s\b" % name, module)]
        if not hits:
            errors.append("%s 缺 %s" % (MODULE, name))
        for pos in hits:
            if not inside_dev(module, pos):
                errors.append("%s 的 %s 不在 #if BOSSRUSH_DEV 里" % (MODULE, name))
    snap = re.search(r"struct\s+BestiaryGuideSnapshot\s*\{([^}]*)\}", judges)
    fields = []
    for decl in (snap.group(1) if snap else "").split(";"):
        m = re.match(r"\s*internal\s+[\w.]+\s+(.+)$", decl.strip())
        if m:
            fields += [f.strip() for f in m.group(1).split(",") if f.strip()]
    if len(fields) < 20:
        errors.append("%s 里没能解析出 BestiaryGuideSnapshot 的字段" % JUDGES)
    observe = body_of(raid, "internal void DevObserve(ref BestiaryGuideSnapshot s)") or ""
    guide_observe = body_of(guide, "private BestiaryGuideSnapshot Observe(out BestiaryRaid raid)") or ""
    ecology = sources[ECOLOGY]
    for pos in [m.start() for m in re.finditer(r"\bDevObserve\b", ecology)]:
        if not inside_dev(ecology, pos):
            errors.append("%s 的 DevObserve 不在 #if BOSSRUSH_DEV 里" % ECOLOGY)
    # 生态那份 DevObserve 要被取数链调到才算数：BestiaryRaid.DevObserve 里转调，或引导 Observe 里在出击那一次之外再调一次。
    ecology_called = re.search(r"\bDevObserve\s*\([^;]*\bref\s+s\b", observe) is not None \
        or len(re.findall(r"\bDevObserve\s*\(\s*ref\s+s\s*\)", guide_observe)) >= 2
    fillers = [("s", guide_observe)] + [(param, body) for _, param, body in dev_observe_bodies(raid)]
    ecology_bodies = dev_observe_bodies(ecology)
    if ecology_bodies and not ecology_called:
        errors.append("%s 有 DevObserve，但 BestiaryRaid.DevObserve 与引导 Observe 都没调它：它填的字段到不了判据" % ECOLOGY)
    if ecology_called:
        fillers += [(param, body) for _, param, body in ecology_bodies]
    for field in fields:
        if not any(re.search(r"\b%s\.%s\s*(=(?!=)|\+\+|\+=)" % (param, field), body) for param, body in fillers):
            errors.append("快照字段 %s 没人填（引导 Observe、BestiaryRaid.DevObserve、%s 的 DevObserve 里都没有写它%s）"
                          % (field, ECOLOGY, "" if (ROOT / ECOLOGY).exists() else "；这个文件还不存在"))
    raid_call = guide_observe.find("current.DevObserve(ref s);")
    accumulate = guide_observe.find("if (BestiaryGuideJudges.OtherBiomeSpawned(s)) otherBiomes.Add(s.BiomeId);")
    total = guide_observe.find("s.OtherBiomesSeen = otherBiomes.Count;")
    if raid_call < 0 or accumulate < raid_call or total < accumulate:
        errors.append("别的图张数要在取到出击读数之后，按纯函数 OtherBiomeSpawned 把群系 id 记进 otherBiomes，再写 s.OtherBiomesSeen")
    if "private readonly HashSet<string> otherBiomes = new HashSet<string>(StringComparer.Ordinal);" not in guide:
        errors.append("otherBiomes 要是按群系 id 去重的 HashSet（Ordinal）")
    poll_body = body_of(guide, "private void Poll()") or ""
    readings = body_of(guide, "private void AppendReadings(BestiaryRaid raid)") or ""
    if "observed = snapshot;" not in poll_body or "BestiaryGuideSnapshot s = observed;" not in readings or "DevObserve(" in readings:
        errors.append("提示条读数要用 Poll 那次的快照（observed），不另取数：别的图张数只在引导的 Observe 里累计")
    for field in READING_FIELDS:
        if not re.search(r"\bs\.%s\b" % field, readings):
            errors.append("提示条读数缺 %s（场景、各槽位只数与习性次数都要列出来给 owner 看）" % field)
    members = body_of(raid, "private void CountMembers(Vector3 at, int playerScene, float now)") or ""
    if not re.search(r"if \(member == null \|\| !member\.Alive\)\s*\{\s*downByFamily\[m\.Family\]\+\+;", members):
        errors.append("每秒清点时倒下的要按家族记入 downByFamily")
    if not re.search(r"if \(m\.Member == null \|\| !m\.Member\.Alive\)\s*\{\s*s\.Dead\+\+;\s*continue;", observe):
        errors.append("DevObserve 要把还没清点、已被官方销毁的成员算作倒下（不能跳过空引用）")
    if "s.LootDown = lootUsed;" not in observe or "s.NoLootDown = noLootDown;" not in observe:
        errors.append("DevObserve 的掉箱 / 超额只从死亡结算的累计读数取")
    count = body_of(raid, "internal void DevCountFamily(int index, out int alive, out int dead)") or ""
    if "dead = downByFamily[index];" not in count or "if (m.Member != null && m.Member.Alive) alive++;" not in count:
        errors.append("DevCountFamily 要从按家族另记的倒下数起算，空引用算倒下")
    describe = body_of(raid, "internal string Describe()") or ""
    if "DevCountFamily(i, out alive, out dead);" not in describe:
        errors.append("Describe 的家族读数要经 DevCountFamily（与提示条同一口径）")

    # 8. 日志与夹具接线。
    for token in ('"GUIDE_START steps="', '"GUIDE_STEP "', '"GUIDE "'):
        if token not in guide:
            errors.append("引导缺日志 %s" % token)
    fixture = raw(FIXTURE)
    if '<Compile Include="../../../DebugAndTools/BestiaryTestGuideJudges.cs" />' not in fixture or "BOSSRUSH_DEV" not in fixture:
        errors.append("执行回归 BestiaryRules 要以 BOSSRUSH_DEV 编入 %s" % JUDGES)

    if errors:
        print("FAIL: BestiaryTestGuideGuard")
        for e in errors:
            print("  - " + e)
        return 1
    print("PASS: BestiaryTestGuideGuard (%d 项剧本, %d 条人工步骤)" % (len(seen), len(manual)))
    return 0


if __name__ == "__main__":
    sys.exit(main())
