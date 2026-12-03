#!/usr/bin/env python3
"""构建之后实查 DLL 里有没有全自动实机验收的 Dev 专用标识（2026-09-14）。

全自动实机验收（DebugAndTools/F3GameplayValidationAutotest*.cs 等）整份包在 #if BOSSRUSH_DEV 里：会写专用测试档的剧情与背包，
正式构建里必须一个标识都查不到。守卫（tests/F3AutotestOrchestratorGuard.py）只能看源码；这里看编出来的 DLL。

.NET 程序集的类型名、成员名在 #Strings 堆里是 UTF-8，字符串字面量与常量在 #US 堆 / Constant 表里是 UTF-16LE，两种编码都搜。
Dev 构建用 --expect present 跑一次，证明探针本身找得到（否则 absent 的绿没有意义）。

用法：
  python tools/check_dll_identifiers.py --dll Build/BossRush.dll --expect absent
  python tools/check_dll_identifiers.py --dll <Dev 构建的 BossRush.dll> --expect present
"""
import argparse
import hashlib
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]

# 类型名、方法名与只在 Dev 代码里出现的字符串常量。
IDENTIFIERS = (
    "ResourcePerformanceWindow",
    "ResourcePerformanceMetrics",
    "SampleResourcePerformance",
    "F3AutotestJudges",
    "F3AutotestSnapshotRecord",
    "AutotestWriteAllowed",
    "RunSkyIslandAutotestLeg",
    "FinishAutotestRestoreSynchronously",
    "CaptureAutotestShot",
    "DevAutotestReplace",
    "DevAutotestTeleport",
    "BossRush_Validation_AutotestSnapshot_v1",
    "SkyIslandAutotest.json",
    "bossrush-autotest-manifest/1",
    # 2026-11-06 潮闸镇 Dev 演练与 F3 潮闸镇区（F3GameplayValidationTidegateDrill*.cs、TidegateDrillHooks.cs、TidegateProgressDebugControls.cs）。
    "TryStartTidegateDrill",
    "FinishTidegateDrillRestoreSynchronously",
    "TidegateProgressDebugControls",
    "DevTurnValve",
    "DevResetCurrentSlot",
    "TIDE_DRILL_ASSEMBLY",
    # 2026-11-07 钥匙柜 / 响铊演练用例与同站位性能开关对比（F3GameplayValidationTidegatePerfAblation.cs）。
    "TIDE_DRILL_SHIFT_KEY_LEAD",
    "TIDE_PERF_ABLATION",
    "DevTakeShiftKey",
    # 2026-11-11 末班编组站 Dev 演练（F3GameplayValidationLastShiftDrill*.cs、LastShiftDrillHooks.cs、ArenaPrototypeNavigation 的 Dev 计数）。
    "TryStartLastShiftDrill",
    "FinishLastShiftDrillRestoreSynchronously",
    "DevFastForward",
    "DevCountNodes",
    "LSY_DRILL_ASSEMBLY",
    # 2026-11-25「只跑本次改动」专项（DebugAndTools/F3GameplayValidationWishFocus.cs）。
    "TryStartWishFocus",
    # 2026-12-01 百兽志全自动验收（DebugAndTools/F3GameplayValidationAutotestBestiary.cs）。
    "TryStartBestiaryAutotest",
    "BestiaryAutotest.json",
    "BestiaryArmRecall",
    "F3SceneTransitionHealthBarPatch",
    "BestiaryNameplate",
    "BestiaryFrameActor",
    "BestiaryVisibleStrike",
    "BestiaryPrepareHabit",
    "DevCalledToPlayer",
    "BestiaryOfficialNeighbors",
    "BestiarySpawnFrames",
    "DevRecalledForDistance",
    # 2026-12-01 百兽志 P3 物品的全自动用例（DebugAndTools/F3GameplayValidationAutotestBestiaryP3.cs）。
    "BestiaryP3Items",
    "BestiaryP3Drop",
    "p3_gear_models",
    "DevSpawnFamily",
    "BestiaryP2AssertLairPins",
    # 2026-12-01 百兽志机制库 A 档（DebugAndTools/F3GameplayValidationAutotestBestiaryP5.cs、Mechanics/ 的 Dev 只读与触发）。
    "DevTriggerMechanic",
    "BestiaryTriggerMechanic",
    # 2026-12-01 百兽志统计与页签（DebugAndTools/F3GameplayValidationAutotestBestiaryP1.cs、BestiaryLedger / CodexView_Bestiary 的 Dev 区块）。
    "BestiaryP1LedgerKill",
    "DevAutotestLedgerRestore",
    "DevBestiaryState",
    # 2026-12-01 百兽志旗帜（DebugAndTools/F3GameplayValidationAutotestBestiaryP4.cs、Bestiary/Banner 的 Dev 读数）。
    "BestiaryP4Light",
    "p4_banner_bonus",
    "DevInvalidate",
    # 2026-12-01 百兽志岚潮（DebugAndTools/F3GameplayValidationAutotestBestiaryP6.cs、StormSurge/ 与 BestiaryLedger 的 Dev 区块）。
    "BestiaryP6Flip",
    "DevAutotestSurgeRestore",
    "DevForcePhase",
    "DevForceStorm",
    "DevBuffRecord",
    # 2026-12-01 百兽志三张 Mod 图（DebugAndTools/F3GameplayValidationAutotestBestiaryP7.cs、BestiaryRaid 的 Dev 读数）。
    "BestiaryP7EnterModMap",
    "BestiaryP7LairApproach",
    "SpawnedFrom",
    "CeilingValue",
    # 2026-12-01 百兽志世界事件（DebugAndTools/F3GameplayValidationAutotestBestiaryP8.cs、Bestiary/Events/BestiaryRaidEvents.cs 的 Dev 区块）。
    "DevForceRedMoon",
    "BestiaryP8HordeClear",
    "p8_force_scout",
    # 2026-12-01 百兽志小动物与钓鱼彩蛋（DebugAndTools/F3GameplayValidationAutotestBestiaryP9.cs、Critters/ 与 Fishing/ 的 Dev 区块）。
    "BestiaryP9Fish",
    "p9_worm_force",
    "DevSpawnNear",
    "DevForceCampaignBeaten",
    "DevShowBestiaryCritter",
    # 2026-12-01 百兽志 Boss 进地图（DebugAndTools/F3GameplayValidationAutotestBestiaryP10.cs、Bestiary/BossEncounters 的 Dev 读数）。
    "BestiaryP10Spawn",
    "BestiaryP10Restore",
    "DevForceHome",
    "DevSettled",
    "DevSkillArmedFor",
    # 2026-12-01 百兽志 12 种消耗品（DebugAndTools/F3GameplayValidationAutotestBestiaryPC1.cs、Bestiary/Consumables/ 的 Dev 区块）。
    "BestiaryPC1Lure",
    "pc1_token_spent",
    "DevWardTry",
    "DevRestoreLure",
    # 2026-12-01 百兽志拟态与补做机制（DebugAndTools/F3GameplayValidationAutotestBestiaryP11.cs、Mechanics/ 的 P11 Dev 区块）。
    "BestiaryP11MimicForce",
    "p11_mimic_force",
    "DevForceMimic",
    "DevP11Residue",
    "DevReturnAll",
    # 2026-12-01 百兽志 PC2 风痕与岚潮演出（DebugAndTools/F3GameplayValidationAutotestBestiaryPC2.cs、StormSurge/ 与 BestiaryRaidWindscar 的 Dev 区块）。
    "BestiaryPC2WindscarKill",
    "BestiaryPC2SurgePresent",
    "pc2_swarm_body",
    "DevPresentNow",
    "DevBodyOf",
    # 2026-12-01 百兽志 Z 收尾：日报头条与 NPC 见闻（DebugAndTools/F3GameplayValidationAutotestBestiaryZ.cs）。
    "BestiaryZSummary",
    # 2026-12-01 百兽志特效复审 FX-A：通用特效换手绘图（DebugAndTools/F3GameplayValidationAutotestBestiaryFxA.cs）。
    "BestiaryFxAAssertFx",
    # 2026-12-01 百兽志 PC3 群系武器与两件套（DebugAndTools/F3GameplayValidationAutotestBestiaryPC3.cs、BestiaryWeaponTraits 的 Dev 区块）。
    "BestiaryPC3Weapon",
    "pc3_clean",
    "DevForceRolls",
    # 2026-12-01 百兽志 FX-B1 走法与被动词条特效（DebugAndTools/F3GameplayValidationAutotestBestiaryFxB1.cs）。
    "BestiaryFxB1Fx",
    "BestiaryFxB1Direct",
    "fxb1_plays",
    # 2026-12-01 百兽志 FX-B2 特效（DebugAndTools/F3GameplayValidationAutotestBestiaryFxB2.cs、Bestiary/Fx/BestiaryFxInkBanner.cs 的 Dev 开关）。
    "BestiaryFxB2Persist",
    "fxb2_banner_hold",
    "DevHoldHidden",
    # 2026-11-12 三图卡脚探针（DebugAndTools/RaidStuckProbe.cs）。
    "RaidStuckProbe",
)


def scan(data):
    found = []
    for name in IDENTIFIERS:
        if name.encode("utf-8") in data or name.encode("utf-16-le") in data:
            found.append(name)
    return found


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--dll", type=Path, default=ROOT / "Build" / "BossRush.dll", help="要检查的 BossRush.dll")
    parser.add_argument("--expect", choices=("absent", "present"), default="absent",
                        help="absent：正式构建一个都不许有；present：Dev 构建必须全部找得到")
    args = parser.parse_args()
    if not args.dll.is_file():
        print("check_dll_identifiers: FAIL 找不到 DLL：%s" % args.dll)
        return 2
    data = args.dll.read_bytes()
    found = scan(data)
    missing = [name for name in IDENTIFIERS if name not in found]
    digest = hashlib.sha256(data).hexdigest().upper()
    print("check_dll_identifiers: dll=%s size=%d sha256=%s" % (args.dll, len(data), digest))
    if args.expect == "absent":
        if found:
            print("check_dll_identifiers: FAIL 正式构建里查到了 Dev 专用标识：%s" % ", ".join(found))
            return 1
        print("check_dll_identifiers: PASS 正式构建里 %d 个 Dev 专用标识一个都没有" % len(IDENTIFIERS))
        return 0
    if missing:
        print("check_dll_identifiers: FAIL Dev 构建里缺少标识（探针失效或代码没编进去）：%s" % ", ".join(missing))
        return 1
    print("check_dll_identifiers: PASS Dev 构建里 %d 个标识全部找得到（探针有效）" % len(IDENTIFIERS))
    return 0


if __name__ == "__main__":
    sys.exit(main())
