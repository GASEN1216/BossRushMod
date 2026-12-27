"""望月川三件野外委托（2026-12-22）：三座土地庙 590317、听墙根 590318、夜游灯 590319。

  1. 委托下标与任务号、给予者对得上；目标数够得着（六座庙供三座、三段闲话、五盏灯）；
  2. 进度进 MoonwatchZones：编解码成对，旧档没有这几项算 0，越界整份拒收；完成位与进度在同一次写入里落；写入被拒时保留供品和可偷听的敌人；
  3. 五盏夜游灯的位置就是夜灯表里的月亮灯，没拧上的夜里不亮，委托办完全亮；每盏旁边都站得下人；
  4. 偷听只认藏好了的主角与没起疑的敌人，不全场查找；委托之外也有闲话，每人只说一回；
  5. 本机有标记导出时，庙与提示点都在。
"""
import json
import math
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
FOLK, ZONES, NIGHT, COUNTRY, DISTRICT = ("Moonwatch/Moonwatch%s.cs" % n for n in ("Folk", "Zones", "NightLamps", "Countryside", "District"))
ART = ROOT / "ArtSource/Moonwatch"


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def check_errands():
    code = compact(source(FOLK))
    assert "private const int ShrineErrand = 17, GossipErrand = 18, LampErrand = 19;" in code and \
        "private const int ShrinesWanted = 3, GossipWanted = 3;" in code, FOLK + " 委托下标或目标数"
    side = (ROOT / "Moonwatch/MoonwatchContracts.cs").read_text(encoding="utf-8-sig")
    for quest, who in ((590317, 3), (590318, 0), (590319, 8)):
        assert len(re.findall(r"Side\(entries, %d, %d, " % (quest, who), side)) == 1, "委托 %d 的给予者" % quest
    text = source(FOLK)
    secrets = re.search(r"Secrets =\s*\{(.*?)\n        \};", text, re.S).group(1)
    assert secrets.count("new Gossip(") == 3, "要听的闲话须是三段"
    shrines = re.search(r"Shrines =\s*\{(.*?)\};", source(COUNTRY), re.S).group(1)
    names = re.findall(r'"(field-fill-\d+)"', shrines)
    assert len(names) == len(set(names)) == 6, COUNTRY + " 土地庙六座"
    worship = body(COUNTRY, "private void Worship(string id)")
    assert "bool counts = Pending(ShrineErrand) && (Zones.Current.Shrines & bit) == 0;" in worship, COUNTRY + " 未接委托或已计入的寺仍可拜"
    reserve = "if (!TidegateInventory.Reservation.TryCreate(Gift(), false, out offering)) return; using (offering)"
    write = "if (counts && !Zones.Change(d => { d.Shrines |= bit; if (MoonwatchStory.Count(d.Shrines) >= ShrinesWanted) d.Goals |= 1 << ShrineErrand; })) return;"
    assert all(step in worship for step in (reserve, write, "offering.Commit();", "visitedSites.Add(id);", "blessings += Blessed;")), COUNTRY + " 供庙须预留一件供品，进度与完成同写"
    assert worship.index(reserve) < worship.index(write) < worship.index("offering.Commit();") < min(
        worship.index("visitedSites.Add(id);"), worship.index("blessings += Blessed;")), COUNTRY + " 写入成功后才扣供品、记来过和给祝福"
    light = body(FOLK, "private void LightTour(int bit, Transform spot)")
    assert "d.TourLamps |= bit; if (d.TourLamps == (1 << MoonwatchNightLamps.Tour.Length) - 1) d.Goals |= 1 << LampErrand;" in light, FOLK + " 点灯与完成须同一次写入"
    return names


def check_map_refresh():
    path = "Moonwatch/MoonwatchMap.cs"
    mask = body(path, "private static int TrackedErrands()")
    assert "i < MoonwatchContracts.Count;" in mask and "if (NpcQuestRuntimeModule.Tracking(MoonwatchContracts.Start + i)) mask |= 1 << i;" in mask, (
        path + " 同一层接交、换单须按任务编号区分")
    tick = body(path, "internal void Tick(Vector3 feet)")
    night = "if (tracked != 0 && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours())) code |= 1 << 13;"
    hit = "signature == code && trackedErrands == tracked) return;"
    assert 'int tracked = shownRegion == "main" ? TrackedErrands() : 0;' in tick and night in tick and hit in tick, (
        path + " 主图缓存须识别任务与昼夜变化")
    assert tick.index(night) < tick.index(hit) < tick.index("trackedErrands = tracked;") < tick.index("RebuildPoints();"), (
        path + " 须先判断当前任务与昼夜再复用旧图")
    opening = body(path, "public void BeforeOpen()")
    assert "nextCheck = 0;" in opening and opening.index("nextCheck = 0;") < opening.index("Tick(player.transform.position);"), (
        path + " 开图时不能等下一轮定时检查")


def check_save():
    code = compact(source(ZONES))
    for name, field, mask in (("shrines", "Shrines", 63), ("gossip", "Gossip", 7), ("tourLamps", "TourLamps", 31)):
        assert code.count('.Int("%s", d.%s)' % (name, field)) == 1, ZONES + " 编码缺 " + name
        assert code.count('!Later(r, "%s", %d, out d.%s)' % (name, mask, field)) == 1, ZONES + " 解码缺 " + name
    later = body(ZONES, "private static bool Later(BossRushJsonValue r, string name, int mask, out int value)")
    assert later == "value = 0; return r.GetProperty(name) == null || r.TryGetInt(name, out value) && (value & ~mask) == 0;", ZONES + " 旧档缺项算 0、越界拒收"
    assert "(d.Goals & ~((1 << MoonwatchContracts.Count) - 1)) != 0" in code, ZONES + " 完成位跟委托数走"


def check_lamps():
    table = (ROOT / "Moonwatch/MoonwatchNightLampTable.cs").read_text(encoding="utf-8")
    moons = {(m[1], m[2], m[3]) for m in re.finditer(r"new Row\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f, -?[\d.]+f, Body\.Moon, false\)", table)}
    tour = re.search(r"Vector3\[\] Tour =\s*\{(.*?)\};", source(NIGHT), re.S).group(1)
    spots = re.findall(r"new Vector3\((-?[\d.]+)f, (-?[\d.]+)f, (-?[\d.]+)f\)", tour)
    assert len(spots) == 5 and set(spots) <= moons, NIGHT + " 夜游灯须是夜灯表里的月亮灯：%s" % (set(spots) - moons)
    refresh = body(NIGHT, "internal void Refresh(float night, bool powered, float litTo, int tour)")
    dark = "if (lamp.TourAt >= 0 && (tour & 1 << lamp.TourAt) == 0) glow = 0f;"
    assert dark in refresh and refresh.index(dark) < refresh.index("lamp.Glow = glow;"), NIGHT + " 没拧上的夜里不亮"
    assert "Zones.Completed(LampErrand) ? ~0 : Zones.Current.TourLamps" in compact(source(FOLK)), FOLK + " 办完以后夜夜都亮"
    chatter = body(FOLK, "private static Gossip PickAmbientChatter(int seed)")
    assert "if (Zones != null && Zones.Completed(LampErrand) && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours())) return LampLitChatter[" in chatter, (
        FOLK + " 只有夜游灯委托完成后的夜间才能说五盏全亮")
    assert "float.NegativeInfinity, TourLit);" in body(DISTRICT, "private void ApplyRegionLighting(Vector3 at)"), DISTRICT + " 夜灯须收到拧亮了哪几盏"
    flags = ART / "5.10-art-tour/export/grid_flag.u8"
    if flags.exists():
        cells = flags.read_bytes()
        for x, _, z in spots:
            i, j = int((float(x) + 248) * 4), int((float(z) + 410) * 4)
            free = sum(1 for b in range(-5, 6) for a in range(-5, 6) if math.hypot(a, b) <= 5 and not cells[(j + b) * 2880 + i + a] & 1)
            assert free >= 12, "夜游灯 (%s, %s) 旁边站不下人：%d 格" % (x, z, free)


def check_ears():
    hear = body(FOLK, "private void Eavesdrop(float dt, Vector3 feet)")
    for piece in ("if (elapsed < quietUntil) return;", "if (hide == null || !hide.Hidden) { listened = 0f; return; }", "p.AI.searchedEnemy || overheard.Contains(p)) continue;",
                  "p.Boss != null", "p.Resting", "p.Alerted", "overheard.Add(near);", "if (line == null) line = Chatter[chatterNext++ % Chatter.Length];"):
        assert piece in hear, FOLK + " 偷听：" + piece
    write = "if (!Zones.Change(d => { d.Gossip |= bit; if (MoonwatchStory.Count(d.Gossip) >= GossipWanted) d.Goals |= 1 << GossipErrand; })) return;"
    assert write in hear and hear.index(write) < hear.index("overheard.Add(near);"), FOLK + " 闲话写入失败时该守卫仍可重试"
    code = source(FOLK)
    for banned in ("FindObjectsOfType", "GameObject.Find", "MonoBehaviour", "GetComponentsInChildren"):
        assert banned not in code, FOLK + " 不全场查找：" + banned
    assert "Mathf.Min(.08f, (playerHealth.CurrentHealth - 1f) / playerHealth.MaxHealth)" in body(COUNTRY, "private void Gather(Crop crop)"), COUNTRY + " 蜂蛰不许致命"
    assert "Eavesdrop(dt, feet);" in body(COUNTRY, "private void TickCountryside(float dt)"), COUNTRY + " 偷听须逐帧推进"


def check_marks(shrines):
    path = ART / "markers.json"
    if not path.exists():
        return "marks SKIP (local-only)"
    have = {m["key"] for m in json.loads(path.read_text(encoding="utf-8-sig"))}
    hints = re.findall(r'"(guard/field-\d+)"', source(FOLK))
    want = ["POI/" + s for s in shrines] + ["Spawn/" + h for h in hints]
    assert len(hints) == 3 and not [w for w in want if w not in have], "现场点缺失：%s" % [w for w in want if w not in have]
    return "%d marks" % len(want)


def main():
    shrines = check_errands()
    check_map_refresh()
    check_save()
    check_lamps()
    check_ears()
    print("MoonwatchFolkGuard: PASS (3 errands, %s)" % check_marks(shrines))


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchFolkGuard: FAIL - " + str(error))
        sys.exit(1)
