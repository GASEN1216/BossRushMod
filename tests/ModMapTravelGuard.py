#!/usr/bin/env python3
"""快速出发（官方出发地图末尾的四张 Mod 图，owner 2026-12-18）的结构不变式。

1. 四张图都在目录里，场景 ID 用各图常量，入场费为正。
2. 开放记录只写 Mod 自己的分槽存档（BossRush_ModMapTravel_v1），不碰官方 BeaconManager 存档键（AGENTS.md §10）。
3. 出发地图只在普通出击选图里挂（BossRush / 尸潮借用选图不挂），自有条目的 Refresh 由自己接管。
4. 照官方 LoadTask：确认后才再核 CanDepart、按官方 Cost.Pay 扣费，付成功才出发；还在基地就出发失败的退钱。
5. 潮闸镇、望月川的出发由各自模块登记（带光照准备）并在 OnDestroy 撤掉；天空岛走码头同一个出发前收尾。
6. 图里路牌：位置吸到导航面并与锚点连通，读条时长写进官方私有字段并读回核对。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read(rel):
    return (ROOT / rel).read_text(encoding="utf-8-sig")


def main():
    errors = []
    catalog = read("ModMapTravel/ModMapTravelCatalog.cs")
    persistence = read("ModMapTravel/ModMapTravelPersistence.cs")
    module = read("ModMapTravel/ModMapTravelRuntimeModule.cs")
    selection = read("ModMapTravel/ModMapTravelSelection.cs")
    signpost = read("ModMapTravel/ModMapTravelSignpost.cs")
    tidegate = read("Tidegate/TidegateRuntimeModule.cs")
    moonwatch = read("Moonwatch/MoonwatchRuntimeModule.cs")
    prelude = read("SkyIsland/SkyIslandPreludeFlow.cs")
    registration = read("Integration/FieldAdventures/ExplorationRuntimeRegistration.cs")

    for scene in ("LastShiftRaidScene.SceneId", "TidegateRaidScene.SceneId", "MoonwatchRaidScene.SceneId",
                  "SkyIslandSceneReferenceBridge.SceneId"):
        if "Id = " + scene not in catalog:
            errors.append("目录缺少 " + scene)
    fees = [int(m) for m in re.findall(r"Fee = (\d+)L", catalog)]
    if len(fees) != 4 or min(fees) <= 0:
        errors.append("四张图都要有正的入场费: %s" % fees)

    whole = catalog + persistence + module + selection + signpost
    code = "\n".join(line for line in whole.splitlines() if not line.strip().startswith("//"))
    if re.search(r"\bBeaconManager\s*\.", code) or "\"BeaconManager\"" in code:
        errors.append("快速出发不得读写官方 BeaconManager（官方存档键）")
    if 'StorageKey = "BossRush_ModMapTravel_v1"' not in persistence or "BossRushSlotJsonStore<ModMapTravelData>" not in persistence:
        errors.append("开放记录要走 Mod 分槽存档 BossRush_ModMapTravel_v1")

    if "host.Register(new ModMapTravelRuntimeModule());" not in registration:
        errors.append("模块没有注册进宿主")

    open_body = selection.split("internal static void OnOpen(MapSelectionView view)", 1)[-1].split("internal static void OnClose()", 1)[0]
    if "!RaidTierSelectionUI.IsNormalRaidMapSelection()" not in open_body:
        errors.append("出发地图条目只在普通出击选图里挂")
    for patch in ('[HarmonyPatch(typeof(MapSelectionView), "OnOpen")]', '[HarmonyPatch(typeof(MapSelectionView), "OnClose")]',
                  '[HarmonyPatch(typeof(MapSelectionView), "NotifyEntryClicked", new Type[] { typeof(MapSelectionEntry), typeof(PointerEventData) })]',
                  '[HarmonyPatch(typeof(MapSelectionEntry), "Refresh")]'):
        if patch not in selection:
            errors.append("缺少补丁 " + patch)
    if "HarmonyPriority(Priority.HigherThanNormal)" not in selection:
        errors.append("挂条目要排在险境角标之前")

    confirm = selection.split("private static IEnumerator Confirm(", 1)[-1].split("private static bool Alive(", 1)[0]
    order = ["ViewConfirmClicked(view)", "module.CanDepart(dest, out reason) && cost.Enough", "paid = cost.Pay();",
             "if (!paid)", "yield break;", "module.Depart(dest, dest.Fee);"]
    pos = -1
    for token in order:
        nxt = confirm.find(token, pos + 1)
        if nxt < 0:
            errors.append("确认流程缺少或乱序: " + token)
            break
        pos = nxt

    report = module.split("private void Report(", 1)[-1].split("private bool StillInBase()", 1)[0]
    if "error && refundAmount > 0 && StillInBase()" not in report or "BossRushMoneyTransfer.TryAdd(amount" not in report:
        errors.append("还在基地就出发失败要退入场费")
    if "refundAmount = 0;" not in report:
        errors.append("退款只能退一次")

    for name, text, scene in (("潮闸镇", tidegate, "TidegateRaidScene.SceneId"), ("望月川", moonwatch, "MoonwatchRaidScene.SceneId")):
        if "ModMapTravelRuntimeModule.RegisterDeparture(" + scene not in text:
            errors.append(name + "模块没有登记出发入口")
        destroy = text.split("public override void OnDestroy()", 1)[-1][:400]
        if "ModMapTravelRuntimeModule.UnregisterDeparture(" + scene + ");" not in destroy:
            errors.append(name + "模块 OnDestroy 没有撤掉出发入口")
    if "internal static bool TryPrepareActiveDeparture(out string reason)" not in prelude \
            or "SkyIslandPreludeFlow.TryPrepareActiveDeparture(out reason)" not in module:
        errors.append("天空岛快速出发要走码头同一个出发前收尾")

    transfer = module.split("private void StartTransfer(", 1)[-1].split("private bool StillInBase()", 1)[0]
    if "LastShiftSession.CanEnter(owner, false, out reason)" not in module \
            or 'TransferSceneId = "Level_HiddenWarehouse_Main"' not in module \
            or "SceneLoader.Instance.LoadScene(TransferSceneId" not in transfer \
            or "LastShiftSession.Enter(owner," not in transfer:
        errors.append("末班编组站只能出击途中转车：快速出发要先进仓库区、站稳后再走 LastShiftSession.Enter")
    if "if (!requireRaid) return true;" not in read("LastShiftYard/LastShiftSession.cs"):
        errors.append("LastShiftSession.CanEnter 要能只核出发前的通用条件")
    if "SpawnPositionHelper.TryResolveReachableFrom(candidate, reachFrom," not in signpost \
            or "TryFindSpot(anchor.position, playerAt," not in signpost:
        errors.append("路牌位置要吸到导航面，并且从玩家出生处走得到")
    if "if (!Grounded(p) || !Grounded(approach)) continue;" not in signpost:
        errors.append("路牌脚下和朝锚点一侧都要踩得到实地（导航面可能铺在河床上）")
    if 'SetHiddenMember(this, "interactTime", ModMapTravelSignpost.MarkTime)' not in signpost \
            or "Mathf.Abs(InteractTime - ModMapTravelSignpost.MarkTime)" not in signpost:
        errors.append("路牌读条时长要写进官方私有字段并读回核对")

    for error in errors:
        print("  - " + error)
    print("ModMapTravelGuard: " + ("FAIL" if errors else "PASS"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
