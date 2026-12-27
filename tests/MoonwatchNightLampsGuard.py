"""望月川主图夜灯（2026-12-22）：灯位约束、光源走灯池、昼夜与送电、释放。

灯位由 tools/build_moonwatch_night_lamps.py 离线挑好写成 Moonwatch/MoonwatchNightLampTable.cs。这里盯住：
  1. 立杆只落在「人本来就站不进去、又紧挨着能走处」的格子，不占路、不进水、不挡箱子机关；本机有设计导出时逐盏核对；
  2. 坝顶一排立在南侧护栏上，z 147.25–159 的场地一格不占，并且全部要合上主闸才亮；
  3. 任何一屏（半径 24 m）里的灯不超过 16 盏：官方网格灯按盏画，再密就是白花帧时；
  4. 自己不建灯，光只经 MoonwatchLamps 的灯池；白天与没变化时早返；退图销毁灯架和材质。
"""
import json
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
TABLE, NIGHT = "Moonwatch/MoonwatchNightLampTable.cs", "Moonwatch/MoonwatchNightLamps.cs"
LAMPS, DISTRICT, SESSION = "Moonwatch/MoonwatchLamps.cs", "Moonwatch/MoonwatchDistrict.cs", "Moonwatch/MoonwatchSession.cs"
EXPORT = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
MARKERS = ROOT / "ArtSource/Moonwatch/markers.json"
N = r"(-?\d+(?:\.\d+)?)f"
STAND = re.compile(r"new Row\(%s, %s, %s, %s, Body\.(\w+), (true|false)\)" % (N, N, N, N))
FIXED = re.compile(r"new Row\(%s, %s, %s, Body\.(\w+)\)" % (N, N, N))


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def rows():
    text = source(TABLE)
    stand = [(float(m[1]), float(m[2]), float(m[3]), m[5], m[6] == "true") for m in STAND.finditer(text)]
    fixed = [(float(m[1]), float(m[2]), float(m[3]), m[4]) for m in FIXED.finditer(text)]
    assert len(stand) + len(fixed) == text.count("new Row(") and len(stand) >= 100, TABLE + " 行数或行格式"
    return stand, fixed


def check_code(stand, fixed):
    code = source(NIGHT)
    for banned in ("Light>", "typeof(Light)", "LightShadows", "FindObjectsOfType", "MonoBehaviour", "void Update("):
        assert banned not in code, NIGHT + " 不建 Light、不全场查找、不挂每帧回调：" + banned
    posts = {"Globe", "Pole", "Lantern", "Moon"}
    assert {r[3] for r in stand} == posts, TABLE + " 立杆只用包里现成的四种灯具"
    where = body(NIGHT, "private static string Source(Body body)")
    for kind in posts:
        assert re.search(r'case Body\.%s: return "Visual/VIS_\w+_props/VIS_Prop_p\d{3}";' % kind, where), NIGHT + " 缺灯具来源 " + kind
    refresh = body(NIGHT, "internal void Refresh(float night, bool powered, float litTo, int tour)")
    assert "!lamp.Powered ? night : powered && lamp.Light.x >= litTo ? night : 0f;" in refresh, NIGHT + " 坝顶灯须等合闸并跟着电杆亮"
    assert "if (Mathf.Abs(glow - lamp.Glow) < .01f) continue;" in refresh, NIGHT + " 亮度没变须跳过"
    # 首领演出借坝顶灯：只压暗、停喂就恢复、退图后不留静态引用
    hush = body(NIGHT, "internal static void Hush(int lamp, float level)")
    assert "if (live == null || lamp < 0 || lamp >= Crest) return;" in hush and "Mathf.Clamp01(level)" in hush, NIGHT + " 压暗口子须先验会话与序号"
    assert "Time.time < hushUntil[lamp.CrestAt]) glow *= hush[lamp.CrestAt];" in refresh, NIGHT + " 坝顶灯只许乘着压暗，到时自己恢复"
    assert refresh.index("glow *= hush[lamp.CrestAt];") < refresh.index("lamp.Glow = glow;"), NIGHT + " 先压暗再写亮度"
    crest = int(re.search(r"internal const int Crest = (\d+);", code).group(1))
    assert crest == sum(r[4] for r in stand), NIGHT + " 坝顶盏数与灯表不符"
    dispose = body(NIGHT, "public void Dispose()")
    assert "if (live == this) live = null;" in dispose, NIGHT + " 退图须放掉静态引用"
    for piece in ("UnityEngine.Object.Destroy(root)", "UnityEngine.Object.Destroy(rack)", "UnityEngine.Object.Destroy(wood)"):
        assert piece in dispose, NIGHT + " Dispose 须销毁：" + piece
    apply = body(LAMPS, "internal void Apply(string region, Vector3 at, bool powered, bool tripped, bool alarm, string unit)")
    assert "source.Glow = source.Street != null ? source.Street.Glow : Lit(" in apply, LAMPS + " 灯池亮度须跟昼夜"
    dark = "if (source.Glow < .01f || (source.At - at).sqrMagnitude > reach * reach)"
    assert dark in apply and apply.index(dark) < apply.index("new MoonwatchGlow("), LAMPS + " 白天和画面外的灯不建、已建的关掉"


def check_wiring():
    light = body(DISTRICT, "private void ApplyRegionLighting(Vector3 at)")
    assert light.count("nightLamps?.Refresh(") == 1 and light.index("nightLamps?.Refresh(") < light.index("lamps?.Apply("), "先算夜灯亮度再写灯池"
    pole = body(DISTRICT, "private void TickPowerLine()")
    assert "litTo = pole && nextPole < powerLine.childCount ? pole.position.x : float.NegativeInfinity;" in pole, "坝顶灯跟着逐杆送电"
    text = compact(source(SESSION))
    assert text.count('Safe("night_lamps", LightStreets);') == 1 and text.index('Safe("lamps", delegate {') < text.index(
        'Safe("night_lamps", LightStreets);'), "夜灯须在灯池之后建"
    clean = body(SESSION, "private void Cleanup(string reason)")
    assert "nightLamps.Dispose()" in clean and clean.index("nightLamps.Dispose()") < clean.index("world.Dispose()"), "夜灯须先于世界释放"
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    for name in ("MoonwatchNightLamps", "MoonwatchNightLampTable"):
        assert len(re.findall(r"^echo\(Moonwatch\\%s\.cs\s*$" % name, bat, re.M)) == 1, "compile_official.bat 须登记 " + name


def check_places(stand, fixed):
    for a in range(len(stand)):
        near = sum((r[0] - stand[a][0]) ** 2 + (r[2] - stand[a][2]) ** 2 <= 24 ** 2 for r in stand + fixed)
        assert near <= 16, "一屏里超过 16 盏：%s" % (stand[a][:3],)
    crest = [r for r in stand if r[4]]
    assert len(crest) >= 8 and all(r[3] == "Globe" and 147 <= r[2] < 147.25 and r[1] == 10 for r in crest), "坝顶灯须贴南侧护栏"
    assert not [r for r in stand if 60 <= r[0] <= 120 and 147.25 <= r[2] <= 159], "坝顶场地里不许立灯"
    if not (EXPORT / "grid_flag.u8").exists():
        return "places SKIP (local-only data absent)"
    import numpy as np
    from scipy import ndimage as nd
    grid = lambda name, kind="u1": np.fromfile(EXPORT / name, kind).reshape(2400, 2880)
    flag, height, water = grid("grid_flag.u8"), grid("grid_height.f32", "<f4"), grid("water_base.u8")
    road = np.fromfile(EXPORT / "terrain_splat.u8", "u1").reshape(2400, 2880, 4).max(2)
    lab, _ = nd.label((flag & 3) == 0)
    size = np.bincount(lab.ravel())
    size[0] = 0
    walk = lab == size.argmax()
    marks = [m for m in json.loads(MARKERS.read_text(encoding="utf-8")) if m["layer"] == "main" and m["region"] == "main"
             and m["type"] in ("box", "pile", "device", "npc", "exit", "clue", "stair", "link", "portal")]
    for x, y, z, kind, powered in stand:
        i, j = int((x + 248) * 4), int((z + 410) * 4)
        tag = "%s (%s, %s) " % (kind, x, z)
        assert not walk[j, i], tag + "立在人能走到的格子上"
        around = walk[j - 3:j + 4, i - 3:i + 4]
        assert around.any(), tag + "离能走的地方太远"
        assert np.abs(height[j - 3:j + 4, i - 3:i + 4][around] - y).min() < .15, tag + "没贴地"
        assert not water[j, i] and (powered or road[j, i] <= 24), tag + "立在水里或路面上"
        assert min((m["x"] - x) ** 2 + (m["z"] - z) ** 2 for m in marks) > 1.5 ** 2 or powered, tag + "挡住箱子或机关"
    return "%d posts, %d fixtures" % (len(stand), len(fixed))


def main():
    stand, fixed = rows()
    check_code(stand, fixed)
    check_wiring()
    print("MoonwatchNightLampsGuard: PASS (" + check_places(stand, fixed) + ")")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchNightLampsGuard: FAIL - " + str(error))
        sys.exit(1)
