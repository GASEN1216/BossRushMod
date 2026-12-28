"""StormLinksGuard checks the boundaries between independent modes.
The combat fixtures and in-game sampler cover timing, damage, queue behavior and model leases.
"""
from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]


def source(path):
    return re.sub(r"\s+", "", clean_source((ROOT / path).read_text("utf-8-sig")))


def method(path, marker):
    text = source(path)
    offset = text.index("{", text.index(marker))
    level = 1
    for end in range(offset + 1, len(text)):
        level += (text[end] == "{") - (text[end] == "}")
        if level == 0:
            return text[offset + 1:end]
    raise ValueError(path + " unclosed member " + marker)


def audit():
    faults = []

    def order(text, parts, message):
        start = 0
        for token in parts:
            place = text.find(token, start)
            if place < 0:
                faults.append(message + " / " + token)
                break
            start = place + len(token)

    # A successful catch is observed over several frames. Clear the pending handle before
    # awarding anything. A failed hook or replacement spawn cannot award a Stormscale.
    fishing = "Bestiary/Fishing/BestiaryFishing.cs"
    order(method(fishing, "boolBeforeOfficialSpawn("),
          ("StormSurgeState.AfterFlip", "stormCast=action;", "SkipsOfficialSpawn(tier)", "stormCast=null;"),
          "普通垂钓与改写收竿不得同时兑奖")
    caught = method(fishing, "voidStormCatch(")
    order(caught, ("!hook.Running", "FishingStates.ring:return;", "stormCast=null;", "FishingStates.successBack",
                   "InMovingEye(bobber)", "DropStack(BossRushItemIds.Stormscale,1,"),
          "只在官方成功收竿且浮标位于移动风眼时发一条")
    if caught.count("DropStack(") != 1 or "StormCatch();" not in method(fishing, "voidFrame("):
        faults.append("收竿必须只通过原逐帧入口结算一次")
    if "StormSurgeRuntime.TodayEyeName()" not in source("Integration/DailyReport/DailyReportUI.cs"):
        faults.append("风讯必须与当日大风眼共用日期和地图")

    # Combat shells must not be reused as companion visuals.
    cub = source("PetNest/PetNestWindCub.cs")
    if any(hazard in cub for hazard in ("StormShell.", "StormEnvoy.Begin(", "StormEnvoyBody.Attach(",
                                         "RecordDefeat(", "AddComponent<BoxCollider>", "AddComponent<SphereCollider>")):
        faults.append("幼崽不可借用首领的碰撞体、击杀与演出")
    order(cub, ("IsBeast=true", "AcquireFile(", "leases++", "InMovingEye(", "voidOnDestroy()", "BestiaryBodyAssets.Release()"),
          "幼崽身份、入眼动作与模型归还缺失")
    pet = "PetNest/PetNestCompanionSpawner.cs"
    order(method(pet, "voidCleanupOnce("), ("handle.CleanedUp=true;", "release();", "Destroy(handle.Character.gameObject)"),
          "未激活的幼崽也要在销毁前主动归还模型")
    order(method("Integration/BossSignature/Storm/StormEnvoyHost.cs", "voidBeat("),
          ("envoy.FirstKill", "PetNestDropService.TryDropEgg(owner,den.NameKey"), "血脉蛋必须从遭遇持有者走遗种巢掉落")

    arena = "WavesArena/ArenaStormDuel.cs"
    if "newList<EnemyPresetInfo>(filtered)" not in method(arena, "List<EnemyPresetInfo>Include("):
        faults.append("单首领出征必须复制名单，不能改写共享 Boss 池")
    order(method(arena, "List<EnemyPresetInfo>Unlocked("), ("StormSurgeState.AfterFlip", "StormEnvoyHost.Beaten()"),
          "只解锁本存档在岚潮后打败过的对手")
    if ("envoy.ArenaSummoned=true;" not in source(arena)
            or "while(!ArenaSummoned&&" not in method("Integration/BossSignature/Storm/StormEnvoy.cs", "IEnumeratorEnter(")):
        faults.append("竞技场安全距离在野外唤醒半径以外，出征必须跳过休眠")
    order(method(arena, "voidDisableBrake("), ("Destroy(tripod);", "tripod=null;"), "消耗后清除断风闸")
    order(method(arena, "boolTripOnce("), ("!target.Knock()", "returnfalse;", "DisableBrake();"),
          "必杀不能耗闸，成功断招当帧解除第二次交互")
    order(method("WavesArena/ArenaExpeditionOrder.cs", "ArenaExpeditionRunWithStorm("),
          ("order.Lineup!=ArenaExpeditionLineup.Single", "unlocked.Find(", "newList<EnemyPresetInfo>{duel}"),
          "单挑战帖必须从可用名单取一波，不能冒领全征")

    storm = "ZombieMode/ZombieModeStormHorde.cs"
    # The official maps have A* graphs only. Unity NavMesh alone rejects every nearby point.
    zombie = source(storm)
    for path, member in ((arena, "voidBind("), (storm, "voidEndFormation(")):
        placement = method(path, member)
        if "SpawnPositionHelper.TryResolveReachableFrom(" not in placement or "NavMesh.SamplePosition(" in placement:
            faults.append(path + " 岗位必须兼容仅有 A* 的官方地图")
    order(method(storm, "voidEndFormation("),
          ("TryResolveReachableFrom(", "HordeInsideSafeZone(", "ClearLine(", "IsOpen(", "StormSurgeCluster.Create("),
          "晶簇必须落在可达、可见、足够开阔的非安全区")
    if any(x in zombie for x in ("MutatorManager", "BestiaryDrops.", "SavesSystem.", "BestiaryLedger.")):
        faults.append("尸团岚化不接共享变异、百兽掉落或存档写入")
    order(method(storm, "voidEndFormation("), ("paid", "HordeCombatLive", "Defeated", "StormSurgeCluster.Create(",
                                               "host.HordeRunId!=run", "host.HordeWave!=wave", "cluster=null;", "host.HordeReward(false,"),
          "晶簇只向当前局和波次发放一次尸团奖励")
    order(method(storm, "voidReset("), ("Enabled=false;", "ClearMist();", "Destroy(cluster.gameObject)"),
          "重开或换波必须同时收雾、收晶簇")
    runtime = "ZombieMode/ZombieModeHordeRuntime.cs"
    for point, call in (("voidBeginWave(", "storm.Begin("), ("voidTick(", "storm.Follow("),
                        ("voidHitPlayer(", "storm.Knock("), ("voidOnEnded(", "storm.EndFormation("),
                        ("voidReset(", "storm.Reset();")):
        if call not in method(runtime, point):
            faults.append("岚化没有接入尸团的 " + point)
    return faults


if __name__ == "__main__":
    errors = audit()
    for error in errors:
        print("StormLinksGuard FAIL", error)
    if not errors:
        print("StormLinksGuard PASS")
    sys.exit(bool(errors))
