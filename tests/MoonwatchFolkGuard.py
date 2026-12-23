"""望月川三件野外委托（2026-12-22）：三座土地庙 590317、听墙根 590318、夜游灯 590319。

  1. 委托下标与任务号、给予者对得上；目标数够得着（六座庙供三座、三段闲话、五盏灯）；
  2. 进度进 MoonwatchZones：编解码成对，旧档没有这几项算 0，越界整份拒收；完成位与进度在同一次写入里落；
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
    count = body(FOLK, "private bool CountShrine(string id)")
    assert "d.Shrines |= bit; if (MoonwatchStory.Count(d.Shrines) >= ShrinesWanted) d.Goals |= 1 << ShrineErrand;" in count, FOLK + " 供庙与完成须同一次写入"
    assert "if (CountShrine(id)) return;" in body(COUNTRY, "private void Worship(string id)"), COUNTRY + " 供庙须记进委托"
    light = body(FOLK, "private void LightTour(int bit, Transform spot)")
    assert "d.TourLamps |= bit; if (d.TourLamps == (1 << MoonwatchNightLamps.Tour.Length) - 1) d.Goals |= 1 << LampErrand;" in light, FOLK + " 点灯与完成须同一次写入"
    return names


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
