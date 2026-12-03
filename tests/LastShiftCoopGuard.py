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

if errors:
    print("\n".join(errors))
print("LastShiftCoopGuard: " + ("FAIL" if errors else "PASS"))
sys.exit(bool(errors))
