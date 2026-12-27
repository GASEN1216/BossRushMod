#!/usr/bin/env python3
"""末班编组站的联机接线与权限边界。"""

import re
import sys
from pathlib import Path

from cs_source_util import clean_source


ROOT = Path(__file__).resolve().parents[1] / "LastShiftYard"


def body(source, method):
    start = re.search(r"\b(?:internal|private|public)\s+[^{};\n]*\b" + method + r"\([^;{}]*\)\s*\{", source)
    if start is None:
        return ""
    depth = 1
    for i, char in enumerate(source[start.end():], start.end()):
        if char == "{":
            depth += 1
        elif char == "}":
            depth -= 1
            if depth == 0:
                return source[start.end():i]
    return ""


def require(file, method, *anchors):
    source = body(clean_source((ROOT / file).read_text(encoding="utf-8-sig")), method)
    for anchor in anchors:
        if anchor not in source:
            errors.append(f"{file} {method} 缺少 {anchor}")


errors = []
require("LastShiftRuntimeModule.cs", "OnAwake", "new ModRaidCoopTravel", "LastShiftEntryPoint.CanReach")
require("LastShiftRuntimeModule.cs", "OnDestroy", "BossRushCoop.ItemSnapshotRequested -= WriteStampTravel",
        "BossRushCoop.ItemSnapshotApplied -= ReadStampTravel")
require("LastShiftRuntimeModule.cs", "WriteStampTravel", "BossRushItemIds.LastShiftStamp", "data[LastShiftSession.StampTravelKey] = value")
require("LastShiftRuntimeModule.cs", "ReadStampTravel", "BossRushItemIds.LastShiftStamp", "item.SetString(LastShiftSession.StampTravelKey, value)")
require("LastShiftEscortChief.cs", "BeforeLoot", "item.SetString(LastShiftSession.StampTravelKey, travelId)")
require("LastShiftSession.cs", "Build", "travel.WaitForScene(false)", "travel.WaitForScene(true)", "travel.Seed")
require("LastShiftSession.cs", "Update", "lease.ReturnToBase(true)", 'Cleanup("coop_session_lost")')
require("LastShiftSessionCoop.cs", "OnCoopEvacuated", "deathPending", "player != CharacterMainControl.Main", "CommitStory")
require("LastShiftSessionCoop.cs", "ExecuteCommand", "requester.IsAlive", "requester.AssetId != command.AssetId", "ExecuteDevice(requester.Character")
require("LastShiftSessionCoop.cs", "ReserveRemoteCabinet", "cabinetEligibility.TryGetValue(CabinetEligibilityKey(peer)", "loot.IsNear(requester, Cabinet, false)",
        "loot.PrepareCabinet()", "personal.Deliver(owner")
require("LastShiftSessionCoop.cs", "CompleteRemoteCabinet", "command.AssetId != cabinetAsset", "command.ReadyEpoch != cabinetEpoch",
        "command.Text != cabinetPayment", "loot.ExecuteDevice(Cabinet, true)")
require("LastShiftSessionCoop.cs", "ApplyPersonal", "payments.Complete(value.Request, value.CabinetAccepted)", 'channel.RequestRepeat("stamp_paid"')
require("LastShiftSessionCoop.cs", "RequestCabinet", "StampAtArrival()", "TidegateInventory.Reservation.TryCreate(stamp")
require("LastShiftSessionCoop.cs", "CaptureArrivalStamps", "!IsSameTravelStamp(item)")
require("LastShiftSessionCoop.cs", "StampAtArrival", "!IsSameTravelStamp(item)")
require("LastShiftTrains.cs", "Tick", "if (BossRushCoop.HasWorldAuthority)", "else timetable.ProjectMotion(advance)")
require("LastShiftEnemies.cs", "Spawn", "BossRushCoop.RequestAiRegistration(created)")
require("LastShiftLoot.cs", "ApplyWorld", "Build(box)", "box.Unlocked = entry.Open")
require("LastShiftLoot.cs", "Tick", "if (!BossRushCoop.HasWorldAuthority) return;")

# 付过钢印的客机倒下也要开柜：付款处理必须排在存活检查之前。
execute = body(clean_source((ROOT / "LastShiftSessionCoop.cs").read_text(encoding="utf-8-sig")), "ExecuteCommand")
if not 0 <= execute.find("CompleteRemoteCabinet(requester, command)") < execute.find("!requester.IsAlive"):
    errors.append("LastShiftSessionCoop.cs ExecuteCommand 的 stamp_paid 必须先于存活检查")
require("LastShiftLeaders.cs", "HurtFrom", "else CoopCombat.HurtPlayer(victim, info);")
require("LastShiftLeaders.cs", "TickCart", "CartHitsPlayer(g, st, peers[i].Character, at)")
# 灯挂在复刻模型下，复刻销毁后关灯不能抛；副本先出列再释放，收尾出错不打断世界快照。
require("LastShiftChiefFx.cs", "Lamp", "if (was && lamp != null) lamp.enabled = false;",
        "if (was && lampGlow != null) lampGlow.enabled = false;")
require("LastShiftLeaders.cs", "ReleaseReplica", "try { if (chiefFx != null) chiefFx.Dispose(); }")
apply_leaders = body(clean_source((ROOT / "LastShiftLeaders.cs").read_text(encoding="utf-8-sig")), "ApplyLeaders")
if not 0 <= apply_leaders.find("leaderReplicas.RemoveAt(i)") < apply_leaders.find("ReleaseReplica(gone)"):
    errors.append("LastShiftLeaders.cs ApplyLeaders 必须先移出副本再释放")
require("LastShiftSessionCoop.cs", "ApplyWorld", "enemies.ApplyLeaders(value.Leaders)", "enemies.ApplyTrolleys(value.Trolleys)")

if errors:
    print("\n".join(errors))
print("LastShiftCoopGuard: " + ("FAIL" if errors else "PASS"))
sys.exit(bool(errors))
