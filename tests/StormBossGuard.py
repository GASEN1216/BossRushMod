"""StormBossGuard: 岚化 Boss 的新招、必杀与断招（Integration/BossSignature/Storm/，2026-12-22）的接线与归还。

数值与几何在 StormBossRules.cs，由执行回归 BestiaryRules 的 StormBossTests 跑；本守卫只核源码结构，不证明画面与手感。

1. 只有岚化的才有：StormBossPilot 只在 BestiaryLairs 里、只在 member.Storm 时建；流沙葬只给岚潮后的地图版冠军之影；
   风刃只挂在 StormSurgeField.PickHead 挑中的首领上。九只巢穴主在出招表里各有一条。
2. 新伤害只对主角：Storm/ 下不建官方爆炸、不直接 Hurt，只经 BossSignatureStrike.Heavy / Ultimate（那里先认主角、翻滚跳过）。
3. 普通招亮金光、必杀亮朱砂：Start 里二选一；断招只认亮着的那一面、玩家方打的，必杀时不认。
4. 每条收尾都归还：巢穴主倒下与收回都调 Moves.End()；End 退掉 StormStruck；风刃退订挨打事件并放开官方 AI；
   流沙葬沉在沙里的无敌在破沙时解除，控制器收场也解除。
5. 借来的身体不越界：移动交给 BestiaryLairs 的 Push（Storm/ 下不碰 SetForceMoveVelocity），挪位置只有流沙葬破沙那一次；
   不 Shader.Find、不 CreatePrimitive、不写 timeScale、不用纯色常量。
"""

from pathlib import Path
import re
import sys

from cs_source_util import clean_source

ROOT = Path(__file__).resolve().parents[1]
STORM = ROOT / "Integration" / "BossSignature" / "Storm"
FAMILIES = ("gz_lair_rustslime", "wh_lair_stackworm", "ls_lair_coalgolem", "fm_lair_haystack", "tg_lair_mudeel",
            "jl_lair_vat", "ta_lair_iceworm", "sz_lair_thundercloud", "si_lair_floatstone")


def read(path):
    return " ".join(clean_source(path.read_text(encoding="utf-8-sig")).split())


def body(src, signature):
    at = src.find(signature)
    if at < 0:
        return ""
    start = src.index("{", at) + 1
    end, depth = start, 1
    while depth and end < len(src):
        depth += (src[end] == "{") - (src[end] == "}")
        end += 1
    return src[start:end - 1]


def main():
    errors = []

    def need(ok, label):
        if not ok:
            errors.append(label)

    storm = {p.name: read(p) for p in sorted(STORM.glob("*.cs"))}
    raw = {p.name: p.read_text(encoding="utf-8-sig") for p in sorted(STORM.glob("*.cs"))}
    pilot, gale, burial = (storm.get(n, "") for n in ("StormBossPilot.cs", "StormHeadGale.cs", "StormChampionBurial.cs"))
    lairs = read(ROOT / "Bestiary/Lair/BestiaryLairs.cs")
    field = read(ROOT / "Bestiary/StormSurge/StormSurgeField.cs")
    ecology = read(ROOT / "Bestiary/BestiaryEcology.cs")
    champion = read(ROOT / "Integration/SandstormChampion/SandstormChampionAbilityController.cs")
    strike = read(ROOT / "Integration/BossSignature/BossSignatureStrike.cs")
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="replace")

    # 1. 只有岚化的才有
    need(len(storm) >= 9 and all("Integration\\BossSignature\\Storm\\" + n in bat for n in storm), "1 Storm/ 下的文件都登记进编译清单")
    need("Moves = member.Storm ? StormBossPilot.For(" in lairs and lairs.count("StormBossPilot.For(") == 1, "1 新招只给岚化的巢穴主")
    made = [p.relative_to(ROOT).as_posix() for d in ("Bestiary", "Integration") for p in (ROOT / d).rglob("*.cs")
            if "StormBossPilot.For(" in p.read_text(encoding="utf-8-sig")]
    need(made == ["Bestiary/Lair/BestiaryLairs.cs"], "1 StormBossPilot 只由巢穴建，实际 %s" % made)
    moves = raw.get("StormLairMovesA.cs", "")
    names = {"wh_lair_stackworm": "StackwormId", "fm_lair_haystack": "HaystackId", "ta_lair_iceworm": "IcewormId",
             "sz_lair_thundercloud": "ThundercloudId", "si_lair_floatstone": "FloatstoneId"}
    need(all("case " + ("BestiaryLairRules." + names[f] if f in names else '"%s"' % f) + ":" in moves for f in FAMILIES), "1 九只巢穴主在出招表里各有一条")
    need("return mapVersion && StormSurgeState.AfterFlip ?" in burial, "1 流沙葬只给岚潮后的地图版")
    need("StormChampionBurial.For(this, boss, _body, enrageRadius > 0f)" in champion, "1 征程那只不带流沙葬")
    pick = body(field, "private void PickHead(")
    need(0 <= pick.find("StormSurgeBuff.TryBuffHead(chosen, strength)") < pick.find("StormHeadGale.Attach(chosen, strength)") and field.count("StormHeadGale.Attach(") == 1,
         "1 风刃只挂在挑中的岚化首领上")

    # 2. 只对主角
    for name, src in storm.items():
        need(not re.search(r"\bCreateExplosion\b|\.Hurt\(|\bHitArea\b", src), "2 %s 只许经 BossSignatureStrike 出伤害" % name)
    for method in ("internal static bool Ultimate(", "internal static bool Heavy("):
        need("!IsPlayer(player) || BossSkillDamageRules.IsDodging(player)) return false;" in body(strike, method), "2 只打主角、翻滚跳过: " + method)

    # 3. 金光与朱砂
    start = body(pilot, "private void Start(")
    need("if (ultimateRunning) tell = BossSignatureTell.Begin(" in start and "spot = StormWeakSpot.Begin(" in start, "3 必杀亮朱砂、普通招亮金光")
    struck = body(pilot, "private void Struck(")
    for token in ("ultimateRunning || spot == null", "ZombieModeDamageRuntime.IsPlayerSideAttack(from)", "!= site) return;", "StormBossRules.CounterFactor"):
        need(token in struck, "3 断招只认亮着的那一面、玩家方打的，必杀不认: " + token)
    need("StormBossRules.SiteOf(" in body(gale, "private void Struck(") and "ZombieModeDamageRuntime.IsPlayerSideAttack(from)" in body(gale, "private void Struck("), "3 官方首领断招同一套判据")
    drive = body(pilot, "internal bool Drive(")
    need("BossSignatureRules.UltimateReady(phaseOpen, BossSignatureStrike.InView(Actor.Boss)" in drive and "StormBossRules.UltimateLife" in drive, "3 必杀半血后、进画面、隔够时间才放")

    need("if (!ultimateRunning) Actor.Steer(StormBossRules.TurnRate(Actor.Velocity.magnitude));" in drive and "Actor.Hold();" in start, "3 亮着金光时慢慢转身：官方转身是一瞬间的，不拦着就绕不到侧面和背后")
    struck = body(pilot, "private void Struck(")
    need("Actor.Steer(spot != null ? StormBossRules.LitTurn : StormBossRules.RestTurn);" in drive and "ultimateRunning || spot == null" in struck and "routine == null" not in struck, "3 喘气时金光还亮着、照样打得断：招短的几只才绕得到背后")
    gust = body(gale, "private IEnumerator Cast()")
    need(gust.count("dir = Track(dir);") == 2 and gust.count("Aim()") == 1 and "StormBossRules.HeadTurn" in body(gale, "private Vector3 Track("), "3 岚化首领劈风时也慢慢转身")

    # 4. 归还
    need("l.Moves.End();" in body(lairs, "private void OnDown(") and "l.Moves.End();" in body(lairs, "private void Release("), "4 巢穴主倒下与收回都收掉新招")
    end = body(pilot, "internal void End()")
    for token in ("StormStruck = null;", "current.Stop();", "spot.End(", "tell.End(", "routine = null;"):
        need(token in end, "4 StormBossPilot.End 缺: " + token)
    need("if (m.StormStruck != null) m.StormStruck(info);" in ecology, "4 挨打由百兽志统一转来，不另订事件")
    gone = body(gale, "private void OnDestroy()")
    for token in ("OnHurtEvent.RemoveListener(Struck);", "control.IsPaused && head != null) control.Resume();", "gale.Hush();", "spot.End("):
        need(token in gone, "4 StormHeadGale.OnDestroy 缺: " + token)
    cast = body(burial, "internal IEnumerator Cast()")
    need(0 <= cast.find("SetInvincible(true)") < cast.find("boss.SetPosition(") < cast.find("SetInvincible(false)"), "4 沉在沙里无敌，破沙时解除")

    need("Mathf.Max" in body(champion, "internal void HoldContact(") and 0 <= cast.find("SetInvincible(false)") < cast.find("owner.HoldContact(BossSignatureRules.UltimateRest)") < cast.find("BossSignatureStrike.Ultimate("),
         "4 破沙那一下之后贴身不另扣血")
    need("(!Fx.Done || Rolling)" in body(storm.get("StormBossMove.cs", ""), "internal void Stop("), "4 被打断时还在外推的浪也收掉")
    waves = "".join(storm.get("StormLairMoves%s.cs" % c, "") for c in "ABC")
    need(waves.count("!A.Walled(") == 5, "4 拍扁、添煤、退潮、破舱、踏石这五道浪隔着实墙不算打中，实际 %d 处" % waves.count("!A.Walled("))
    for name, reach in (("StormLairMovesB.cs", "EbbReach"), ("StormLairMovesC.cs", "StompReach")):
        need("bool Rolling { get { return front >= 0f && front < StormBossRules.%s; } }" % reach in storm.get(name, ""), "4 %s 的浪没报自己还在推" % name)

    # 4b. 断招只给岚晶和材料，按巢记账：跑远重刷的那只接着数。装备只在打死后掉
    reward = body(pilot, "private void Reward(")
    need(0 <= reward.find("if (tally.Paid >= StormBossRules.BreakRewards) return;") < reward.find("tally.Paid++;") < reward.find("DropStack("), "4b 断招掉落有上限")
    need("Gear(" not in reward and "GearSlotOf" not in pilot, "4b 断招不掉装备，只在打死后掉")
    drops = read(ROOT / "Integration" / "Bestiary" / "BestiaryDrops.cs")
    need("context.FavoredGear = 1 << StormBossRules.GearSlotOf(StormBossRules.SiteOf(facing.x, facing.z, to.x, to.z));" in body(drops, "internal static void OnMemberDown("), "4b 打死它的人站在哪一面，那一件机会大些")
    need(drops.count("BestiaryDropRules.FinishGear(") == 1 and "BestiaryDropRules.FinishGear(c, UnityRoll())" in body(drops, "internal static int Grant("), "4b 打死后掉一件岚染装备")
    need("internal readonly StormBreakTally Breaks = new StormBreakTally();" in body(lairs, "private sealed class Site") and "anchored ? sites[site].Breaks : null" in lairs, "4b 断招账记在巢上，不记在那只身上")

    # 5. 不越界
    for name, src in storm.items():
        need(not re.search(r"SetForceMoveVelocity|CreatePrimitive|Shader\.Find|\btimeScale\b|Color\.(red|blue|green|cyan|magenta|yellow)\b", src), "5 %s 碰了不该碰的入口" % name)
        moved = re.findall(r"\b(?:boss|Boss|head)\.(?:Force)?SetPosition\(", src)
        need(len(moved) == (1 if name == "StormChampionBurial.cs" else 0), "5 %s 不许直接挪角色，实际 %d 处" % (name, len(moved)))

    if errors:
        print("StormBossGuard: FAIL")
        for e in errors:
            print("  - " + e)
        return 1
    print("StormBossGuard: PASS (%d files, 9 families)" % len(storm))
    return 0


if __name__ == "__main__":
    sys.exit(main())
