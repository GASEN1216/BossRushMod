"""望月川的灯：副图灯位表（v0.5.4 交回的 95 盏）、各层房灯、主图屋里的灯、官方灯与分区灯光的接线。

灯位表 Moonwatch/MoonwatchLampTable.cs 由执行方 A 的 Build/mw054/lamps.json 生成，房灯 Moonwatch/MoonwatchHallTable.cs 和
主图屋里的灯 Moonwatch/MoonwatchRoomTable.cs 由 tools/build_moonwatch_lamps.py 按可走范围铺；换表时重新生成、重新核对本守卫钉住的条数。
场景材质写真实反照率、由官方延迟管线照亮，所以副图的灯就是官方 SodaPointLight 网格灯。这里盯住：
  1. 灯都落在本层里，原表 off 不亮、on 常亮；人防一盏都没有；厂房三层的房灯要合上主闸才亮，没合闸时换成几盏电池灯；
  2. 灯只经 MoonwatchGlow 建：取官方灯，取不到才用不投影的点光；画面外的、灭着的不建，已建的关掉；
  3. 换层当帧按区换光：私有的官方 LightControl 压掉主图太阳，人防底光是零；离开时权重归零、临时物全部销毁；
  4. 不再有自研光照的全局量（那条路照不到人和箱子）；
  5. 主图的屋子走进去才亮、出去就收，停电和放映时一盏都不亮；放映厅那块画面映亮座位，画面一停就灭。
"""
import re
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from compile_list import read_compile_sources  # noqa: E402

TABLE = "Moonwatch/MoonwatchLampTable.cs"
LAMPS = "Moonwatch/MoonwatchLamps.cs"
HALL = "Moonwatch/MoonwatchHallTable.cs"
INDOOR = "Moonwatch/MoonwatchRoomTable.cs"
INSIDE = "Moonwatch/MoonwatchRoomLamps.cs"
SCREEN = "Moonwatch/MoonwatchLights.cs"
ROOM = "Moonwatch/MoonwatchInteriorLight.cs"
DISTRICT = "Moonwatch/MoonwatchDistrict.cs"
SESSION = "Moonwatch/MoonwatchSession.cs"

# v0.5.4 灯位表：每层条数与原表三态条数。
COUNTS = {
    "tunnel": 7, "G": 1, "T": 6, "D": 5, "air_raid": 8, "archive": 13, "observatory": 12,
    "obs2": 3, "obs3": 20, "obs4": 1, "conveyor": 8, "soundstage": 11,
}
STATES = {"off": 24, "on": 55, "unknown": 16}
# 各层世界范围（游戏坐标 = 导出坐标）：x 最小 / 最大、y 最小 / 最大、z 最小 / 最大。
# 来自 MoonwatchRooms 的层偏移与 layout 的层尺寸；原型偏移（prototypeWorld）落不进这些框。
BOUNDS = {
    "tunnel": (520, 682, -8, 4, -240, -144),
    "G": (520, 552, 0, 8, 0, 38),
    "T": (600, 632, -6, 2, 0, 38),
    "D": (680, 712, -12, -2, 0, 38),
    "air_raid": (1100, 1190, -2, 4, 0, 60),
    "archive": (1240, 1310, -1, 5, 0, 50),
    "observatory": (1360, 1406, -1, 4, 0, 36),
    "obs2": (1360, 1406, -5, 0, 0, 36),
    "obs3": (1360, 1406, -9, -4, 0, 36),
    "obs4": (1360, 1406, -13, -8, 0, 36),
    "conveyor": (1450, 1550, -13, 3, 0, 40),
    "soundstage": (1620, 1680, -1, 5, 0, 40),
}
DARKROOM = (1671, 1680, 22, 40)  # 片场暗房 local [51,22,60,40]，红灯不许漏到大棚
NUMBER = r"(-?\d+(?:\.\d+)?)f"
ROW = re.compile(
    r'new Row\("(\w+)",\s*' + NUMBER + r",\s*" + NUMBER + r",\s*" + NUMBER +
    r",\s*Kind\.(\w+),\s*Driver\.(\w+),\s*" + NUMBER + r",\s*" + NUMBER + r",\s*" + NUMBER +
    r",\s*" + NUMBER + r',\s*"(\w+)",\s*"(\w+)"(?:,\s*"(\w+)")?\)')
HALL_ROW = re.compile(r'new Row\("(\w+)",\s*' + r",\s*".join([NUMBER] * 7) + r",\s*Driver\.(\w+),\s*(true|false)\)")
INDOOR_ROW = re.compile(r'new Room\("(\w+)",\s*' + r",\s*".join([NUMBER] * 5) + r",\s*(true|false),\s*(true|false),\s*new Color\(" +
                        r",\s*".join([NUMBER] * 3) + r",\s*0f\),\s*" + NUMBER + r"((?:,\s*new Vector2\([^)]*\))+)\)")


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def rows():
    found = []
    for m in ROW.finditer(source(TABLE)):
        layer, x, y, z, kind, driver = m.group(1), float(m.group(2)), float(m.group(3)), float(m.group(4)), m.group(5), m.group(6)
        found.append({"layer": layer, "at": (x, y, z), "kind": kind, "driver": driver,
                      "rgb": tuple(float(m.group(i)) for i in (7, 8, 9)), "strength": float(m.group(10)),
                      "table": m.group(11), "unit": m.group(13)})
    return found


def check_table():
    table = rows()
    assert len(table) == sum(COUNTS.values()) == source(TABLE).count("new Row("), TABLE + " 行数或行格式"
    for layer, count in COUNTS.items():
        assert sum(r["layer"] == layer for r in table) == count, TABLE + " " + layer + " 条数"
    for state, count in STATES.items():
        assert sum(r["table"] == state for r in table) == count, TABLE + " 原表 " + state + " 条数"
    for i, r in enumerate(table, 1):
        tag = "%s 第 %d 行 %s" % (TABLE, i, r["layer"])
        assert r["layer"] in BOUNDS, tag + " 未知图层"
        x0, x1, y0, y1, z0, z1 = BOUNDS[r["layer"]]
        x, y, z = r["at"]
        assert x0 <= x <= x1 and y0 <= y <= y1 and z0 <= z <= z1, tag + " 坐标不在本层（误用 prototypeWorld？）"
        # 原表 off 一律不做、on 一律常亮；unknown 按 plan.md 的建议或中控拍板写，只有它允许待定。
        if r["table"] == "off":
            assert r["driver"] == "Off", tag + " 原表 off 必须 Driver.Off"
        if r["table"] == "on":
            assert r["driver"] == "Always", tag + " 原表 on 必须常亮"
        assert r["driver"] != "Pending" or r["table"] == "unknown", tag + " 只有 unknown 可待定"
        assert (r["driver"] == "Inspection") == (r["unit"] in ("U1", "U2", "U3")), tag + " 检修灯须带机组"
        assert r["unit"] is None or r["driver"] == "Inspection", tag + " 非检修灯不带机组"
        assert all(0 <= c <= 1 for c in r["rgb"]) and 0 < r["strength"] <= 1, tag + " 颜色或强度越界"
        if r["kind"] == "Darkroom":
            assert DARKROOM[0] <= x <= DARKROOM[1] and DARKROOM[2] <= z <= DARKROOM[3], tag + " 暗房红灯在暗房外"
    # 区稿「人防全黑，只有你的手电亮」。
    assert all(r["driver"] == "Off" for r in table if r["layer"] == "air_raid"), TABLE + " 人防必须全灭"


def check_halls():
    code = source(HALL)
    halls = [(m[1],) + tuple(float(m[i]) for i in range(2, 9)) + (m[9], m[10] == "true") for m in HALL_ROW.finditer(code)]
    assert len(halls) == code.count("new Row(") and len(halls) > 80, HALL + " 行数或行格式"
    assert {h[0] for h in halls} == set(COUNTS) - {"air_raid"}, HALL + " 人防不许有灯，其余各层都要有：%s" % sorted({h[0] for h in halls})
    for name in ("G", "T", "D"):
        assert {h[8] for h in halls if h[0] == name} == {"Powered", "Backup"}, HALL + " " + name + " 合闸亮房灯、没合闸亮电池灯"
        assert sum(h[8] == "Backup" for h in halls if h[0] == name) <= sum(h[8] == "Powered" for h in halls if h[0] == name), HALL + " " + name + " 电池灯只是几盏，不能比房灯多"
    for i, (layer, x, y, z, radius, r, g, b, driver, _) in enumerate(halls, 1):
        tag = "%s 第 %d 行 %s" % (HALL, i, layer)
        x0, x1, y0, y1, z0, z1 = BOUNDS[layer]
        assert x0 <= x <= x1 and y0 <= y <= y1 + 1.5 and z0 <= z <= z1, tag + " 不在本层"
        assert 4 <= radius <= 10 and 0 < min(r, g, b) and max(r, g, b) <= 1, tag + " 半径或颜色越界"
        assert (driver != "Always") == (layer in ("G", "T", "D")), tag + " 只有厂房三层的房灯跟主闸走"
    return len(halls)


def check_indoor():
    code = source(INDOOR)
    found = [m for m in INDOOR_ROW.finditer(code)]
    assert len(found) == code.count("new Room(") and len(found) > 80, INDOOR + " 行数或行格式"
    assert len({m[1] for m in found}) == len(found), INDOOR + " 房间重名"
    count = 0
    for m in found:
        west, south, east, north, floor = (float(m[i]) for i in range(2, 7))
        radius, spots = float(m[12]), re.findall(r"Vector2\(" + NUMBER + r",\s*" + NUMBER + r"\)", m[13])
        tag = "%s %s" % (INDOOR, m[1])
        assert -248 <= west < east <= 472 and -410 <= south < north <= 190 and -8 <= floor <= 40, tag + " 不在主图里"
        assert 3 <= radius <= 10 and all(0 < float(m[i]) <= 2 for i in (9, 10, 11)), tag + " 半径或颜色越界"
        assert spots and all(west <= float(x) <= east and south <= float(z) <= north for x, z in spots), tag + " 灯不在自己屋里"
        count += len(spots)
    # 放映厅本来就黑着看片，不铺灯，座位由画面映亮
    assert "cinema" not in {m[1] for m in found}, INDOOR + " 放映厅不铺灯"
    enter = body(INSIDE, "internal void Enter(Vector3 at, bool open, bool powered, float night)")
    assert "int here = open ? Find(at) : -1; if (here < 0) return;" in enter and enter.index("one.Target = 0f;") < enter.index("Find(at)"), INSIDE + " 出门、停电、放映时整间收掉"
    assert "(!rows[i].Roofed || world.Sheltered(at))" in body(INSIDE, "private int Find(Vector3 at)"), INSIDE + " 露天院子不亮灯"
    tick = body(INSIDE, "internal void Tick(float step)")
    assert tick.startswith("for (int i = lit.Count - 1; i >= 0; i--)") and "foreach (var lamp in one.Lamps) lamp.Dispose(); lit.RemoveAt(i);" in tick, INSIDE + " 每帧只碰亮着的那一两间，暗下去就销毁"
    assert "one.Lamps[k].Hide();" in tick, INSIDE + " 画面外的灯不点"
    assert "foreach (var lamp in one.Lamps) lamp.Dispose(); lit.Clear();" in body(INSIDE, "public void Dispose()"), INSIDE + " 退图须销毁全部灯"
    text = source(INSIDE)
    assert "MonoBehaviour" not in text and "FindObjectsOfType" not in text and "AddComponent<Light>" not in text, INSIDE + " 只经 MoonwatchGlow 建灯，不挂回调、不做全场查找"
    return len(found), count


def check_screen():
    code = compact(source(SCREEN))
    cast = body(SCREEN, "private void CastFilm(")
    assert cast.count("screenGlow = new MoonwatchGlow(") == 1 and cast.index("screenGlow = new MoonwatchGlow(") < cast.index("screenGlow.Set("), SCREEN + " 画面映亮座位的灯跟着投影一起建"
    assert "if (inCinema) screenGlow.Set(" in cast and "else screenGlow.Hide();" in cast, SCREEN + " 官方灯不认墙，人不在厅里不点，不然漏到墙外"
    assert "projection?.Hide(); screenGlow?.Hide();" in body(SCREEN, "private void HideFilm()") and code.count("projection?.Hide()") == 1, SCREEN + " 画面一停，映出来的光同时灭"
    assert "screenGlow?.Dispose(); screenGlow = null;" in body(SCREEN, "private void ReleaseProjection()"), SCREEN + " 退图须销毁映光"


def check_lamps():
    code = source(LAMPS)
    glow = body(LAMPS, "internal MoonwatchGlow(MoonwatchWorld world, Transform parent, string name, Vector3 at, float radius)")
    assert "soda = world.Lamp(parent, name); if (soda)" in glow, LAMPS + " 先取官方灯"
    assert "bulb.shadows = LightShadows.None;" in glow, LAMPS + " 退回的点光不投影"
    assert code.count("AddComponent<Light>") == 1 and "LightShadows.Soft" not in code and "LightShadows.Hard" not in code, LAMPS + " 点光只在取不到官方灯时用一盏一盏的"
    assert "MonoBehaviour" not in code and "void Update(" not in code, LAMPS + " 不挂每帧回调，由分区灯光和会话驱动"
    apply = body(LAMPS, "internal void Apply(string region, Vector3 at, bool powered, bool tripped, bool alarm, string unit)")
    assert apply.startswith("if (disposed) return;"), LAMPS + " 退图后不再动灯"
    assert "if (showing != list) Hide(showing);" in apply, LAMPS + " 换层须关掉上一层的灯"
    dark = "if (source.Glow < .01f || (source.At - at).sqrMagnitude > reach * reach) { if (source.Lamp != null) source.Lamp.Hide(); continue; }"
    assert dark in apply and apply.index(dark) < apply.index("source.Lamp = new MoonwatchGlow("), LAMPS + " 灭着的、画面外的不建，已建的关掉"
    tick = body(LAMPS, "internal void Tick(float time, float step)")
    assert tick.startswith("rooms.Tick(step); for (int i = 0; i < broken.Count; i++)"), LAMPS + " 每帧只碰接触不良的那几盏和屋里正在明暗的那一两间"
    assert "case Driver.Powered: return powered && !tripped; case Driver.Backup: return !powered && !tripped || alarm;" in compact(code), LAMPS + " 电池灯在没合闸时亮；拉闸先跟着黑，警报起来再亮"
    dispose = body(LAMPS, "public void Dispose()")
    for piece in ("rooms.Dispose();", "body.Renderer.sharedMaterial = body.Lit;", "Object.Destroy(body.Dark)", "if (root) Object.Destroy(root.gameObject);"):
        assert piece in dispose, LAMPS + " 退图须还原灯体材质、销毁副本和全部灯：" + piece


def check_room():
    pick = body(ROOM, "private static Mood Pick(string region, bool powered)")
    levels = dict(re.findall(r'case "(\w+)": return new Mood\(([^;]*)\);', pick))
    assert set(levels) == set(COUNTS) - {"air_raid"} and "default: return new Mood(0f, 0f, 0f, 0f);" in pick, ROOM + " 每层都要有底光，人防是零"
    for name in ("G", "T", "D"):
        assert "powered ? " in levels[name], ROOM + " " + name + " 合闸前后底光不同"
    code = source(ROOM)
    assert "light.sunIntensity.Override(0f);" in code, ROOM + " 副图里不许有主图的太阳"
    assert "FindObjectsOfType" not in code and "MonoBehaviour" not in code, ROOM + " 不做全场查找、不挂回调"
    shine = body(ROOM, "private void Shine(CharacterMainControl player, bool on, float step)")
    assert "torch.range = Mathf.MoveTowards(" in shine or "BeamReach" in shine, ROOM + " 手电有个尽头"
    assert "Physics.Raycast(start, aim, out hit, BeamReach, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)" in shine, ROOM + " 手电照到墙为止，不透到隔壁"
    assert "from = room.weight > 0f ? now : wanted;" in body(ROOM, "internal void Set(string region, bool dark, bool cut, bool powered, bool alarm)"), ROOM + " 底光从零起时不带上一层的底色"
    drop = body(ROOM, "private static void Drop(Volume volume, VolumeProfile profile)")
    for piece in ("volume.weight = 0f;", "volume.sharedProfile = null;", "Object.Destroy(volume.gameObject);", "Object.Destroy(profile);"):
        assert piece in drop, ROOM + " 退图须撤掉自己的 Volume：" + piece
    dispose = body(ROOM, "public void Dispose()")
    for piece in ("Object.Destroy(torch.gameObject)", "breath.Dispose()", "Drop(grade, gradeProfile);", "Drop(room, roomProfile);"):
        assert piece in dispose, ROOM + " 退图：" + piece


def check_wiring():
    district = body(DISTRICT, "private void ApplyRegionLighting(Vector3 at)")
    order = ["SetUnderground(!outside);", "SetInteriorWeather(!outside || world.Inside);", "finish?.Show(region);",
             "alarm = tripped && elapsed >= blackoutUntil;", "gloom.Set(region, outOfPower || cinema, outOfPower, Powered && !tripped, cut && alarm);",
             "lamps?.Apply(region, at, Powered, tripped, alarm, InspectionUnit);",
             "lamps?.Enter(at, outside && !outOfPower && !cinema, Powered, night);"]
    for piece in order:
        assert district.count(piece) == 1, DISTRICT + " ApplyRegionLighting：" + piece
    assert "inCinema = cinema;" in district, DISTRICT + " 放映厅里有没有人由这里说了算"
    spots = [district.index(piece) for piece in order]
    assert spots == sorted(spots) and district.endswith(order[-1]), DISTRICT + " 先换底光与墙面，灯放最后"
    clear = body(DISTRICT, "private void ClearDistrict()")
    for piece in ("if (gloom != null) gloom.Dispose();", "SetInteriorWeather(false);", "world?.SetRoomBlackout(false);"):
        assert piece in clear, DISTRICT + " 离开须撤掉分区灯光：" + piece
    for path in sorted((ROOT / "Moonwatch").glob("*.cs")):
        text = clean_source(path.read_text(encoding="utf-8-sig"))
        if re.search(r"\blamps\s*\??\.\s*(Apply|Enter)\(", text):
            assert path.name == "MoonwatchDistrict.cs", path.name + " 灯只由 ApplyRegionLighting 驱动"
        assert not re.search(r'PropertyToID\("_Moonwatch(Lamp|Lighting|Ambient)', text), path.name + " 自研光照的全局量已停用"
    build = body(SESSION, "private IEnumerator Build(")
    create = 'Safe("lamps", delegate { lamps = new MoonwatchLamps(world); });'
    assert build.count(create) == 1 and build.index("BindDistrict();") < build.index(create), SESSION + " Build 须在 BindDistrict 后建灯"
    assert "try { gloom?.Tick(player, Time.deltaTime); lamps?.Tick(Time.time, Time.deltaTime); }" in compact(source(SESSION)), SESSION + " 渐变、手电与坏灯管每帧走一次"
    cleanup = body(SESSION, "private void Cleanup(string reason)")
    assert 'Safe("lamps", delegate { if (lamps != null) lamps.Dispose(); }); lamps = null;' in cleanup, SESSION + " Cleanup 须释放灯"
    listed = set(read_compile_sources(str(ROOT / "compile_official.bat")))
    for path in (TABLE, LAMPS, HALL, INDOOR, INSIDE, ROOM):
        assert path in listed, "compile_official.bat 未登记 " + path


def main():
    check_table()
    halls = check_halls()
    rooms, bulbs = check_indoor()
    check_screen()
    check_lamps()
    check_room()
    check_wiring()
    print("MoonwatchLampTableGuard: PASS (%d table lamps, %d hall lamps, %d rooms with %d lamps, air_raid dark)" % (sum(COUNTS.values()), halls, rooms, bulbs))


if __name__ == "__main__":
    main()
