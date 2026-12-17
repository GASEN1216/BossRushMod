"""望月川副图灯位表（v0.5.4 交回的 95 盏）与环境灯数组的接线不变式。

灯位表 Moonwatch/MoonwatchLampTable.cs 由执行方 A 的 Build/mw054/lamps.json 生成；换表时重新生成、
重新核对本守卫钉住的条数。环境着色器（Unlit + GBuffer albedo 0）不吃 Unity Light，副图的灯只能进
_MoonwatchLamp* 全局数组，所以这里同时盯住：不建 Light、不超 16 格、人防让给 SetTunnelLight、
环境光等于着色器关闭自研光照时的固定值、Session 建立与释放、编译清单登记。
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
from unity_project_path import find_unity_project  # noqa: E402

# 作者工程不在本机（如 CI）时跳过着色器比对，其余断言照跑。
UNITY = find_unity_project()
SHADER = Path(UNITY) / "Assets/Moonwatch/Shaders/MoonwatchCommon.hlsl" if UNITY else None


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
    # 区稿「人防全黑，只有你的手电亮」：人防的全局量归 SetTunnelLight。
    assert all(r["driver"] == "Off" for r in table if r["layer"] == "air_raid"), TABLE + " 人防必须全灭"


def check_lamps():
    code = source(LAMPS)
    # Light 组件照不到望月川环境（Unlit），只会给角色补光、白占阴影与剔除预算。
    for banned in ("AddComponent<Light>", "AddComponent(typeof(Light))", "new Light(", "LightShadows", ".shadows"):
        assert banned not in code, LAMPS + " 不建 Light：" + banned
    assert "MonoBehaviour" not in code and "void Update(" not in code, LAMPS + " 不挂每帧回调，只由 ApplyRegionLighting 驱动"
    assert "private const int MaxSlots = 16;" in code, LAMPS + " 槽数须等于 MOONWATCH_MAX_LAMPS"
    for array in ("new Source[MaxSlots]", "new float[MaxSlots]", "new Vector4[MaxSlots], colors = new Vector4[MaxSlots]"):
        assert array in code, LAMPS + " 数组长度：" + array
    ambient = re.search(r"FallbackAmbient = new Vector4\(([\d.]+)f, ([\d.]+)f, ([\d.]+)f, 1f\)", code)
    assert ambient, LAMPS + " 缺 FallbackAmbient"
    ambient = tuple(float(v) for v in ambient.groups())
    assert ambient == (0.34, 0.36, 0.40), LAMPS + " 环境光须等于着色器关闭自研光照时的固定值"
    shader_note = "author shader skipped"
    if SHADER is not None and SHADER.exists():
        hlsl = SHADER.read_text(encoding="utf-8-sig")
        assert "#define MOONWATCH_MAX_LAMPS 16" in hlsl, "MoonwatchCommon.hlsl 灯数上限变了，同步 MaxSlots"
        fixed = re.search(r"l\.ambient = lerp\(half3\(([\d.]+)h, ([\d.]+)h, ([\d.]+)h\), _MoonwatchAmbientColor", hlsl)
        assert fixed and tuple(float(v) for v in fixed.groups()) == ambient, "MoonwatchCommon.hlsl 固定环境光变了，同步 FallbackAmbient"
        shader_note = "author shader matched"
    apply = body(LAMPS, "internal void Apply(string region, Vector3 at, bool powered, bool tripped, string unit)")
    guard = 'if (region == "air_raid") {'
    assert apply.startswith("if (disposed) return; " + guard), LAMPS + " 人防须在写任何全局量之前让出"
    assert apply.index(guard) < apply.index("Shader.SetGlobal"), LAMPS + " 人防让出排在写全局量之前"
    assert apply.index("RaidOfficialLighting.TryRead(scene,") < apply.index("Shader.SetGlobal"), LAMPS + " 先读官方主光再开自研光照"
    assert "if (count > 0 && !RaidOfficialLighting.TryRead(" in apply, LAMPS + " 读不到主光须退回关闭"
    assert "Shader.SetGlobalVector(AmbientId, FallbackAmbient);" in apply, LAMPS + " 环境光照抄固定值"
    assert "Shader.SetGlobalFloat(EnabledId, 1f);" in apply, LAMPS + " 有灯才打开自研光照"
    release = body(LAMPS, "private void Release()")
    assert "Shader.SetGlobalFloat(CountId, 0f);" in release and "Shader.SetGlobalFloat(EnabledId, 0f);" in release, (
        LAMPS + " Release 须清灯数并关闭自研光照")
    dispose = body(LAMPS, "public void Dispose()")
    assert "if (owned) Release();" in dispose and "Object.Destroy(body.Dark)" in dispose and (
        "body.Renderer.sharedMaterial = body.Lit;" in dispose), LAMPS + " Dispose 须还原灯体材质并释放全局量"
    return shader_note


def check_wiring():
    district = body(DISTRICT, "private void ApplyRegionLighting(Vector3 at)")
    call = "lamps?.Apply(region, at, Powered, tripped, InspectionUnit);"
    tunnel = 'SetTunnelLight(region == "air_raid");'
    assert district.count(call) == 1 and tunnel in district, DISTRICT + " ApplyRegionLighting 须调用灯位表一次"
    assert district.index(tunnel) < district.index(call), DISTRICT + " 灯位表须排在 SetTunnelLight 之后"
    assert district.endswith(call), DISTRICT + " 灯位表须是 ApplyRegionLighting 最后一步"
    assert "private MoonwatchLamps lamps;" in source(DISTRICT), DISTRICT + " 缺 lamps 字段"
    writers = set()
    for path in sorted((ROOT / "Moonwatch").glob("*.cs")):
        text = clean_source(path.read_text(encoding="utf-8-sig"))
        if re.search(r"\blamps\s*\??\.\s*Apply\(", text):
            assert path.name == "MoonwatchDistrict.cs", path.name + " 灯位表只由 ApplyRegionLighting 驱动"
        if "_MoonwatchLightingEnabled" in text:
            writers.add(path.name)
    assert writers == {"MoonwatchDistrict.cs", "MoonwatchLamps.cs"}, "自研光照开关只许人防与灯位表两处写：" + repr(sorted(writers))
    build = body(SESSION, "private IEnumerator Build(")
    create = 'Safe("lamps", delegate { lamps = new MoonwatchLamps(root.transform); });'
    assert build.count(create) == 1 and build.index("BindDistrict();") < build.index(create), SESSION + " Build 须在 BindDistrict 后建灯"
    cleanup = body(SESSION, "private void Cleanup(string reason)")
    assert 'Safe("lamps", delegate { if (lamps != null) lamps.Dispose(); }); lamps = null;' in cleanup, SESSION + " Cleanup 须释放灯"
    listed = set(read_compile_sources(str(ROOT / "compile_official.bat")))
    for path in (TABLE, LAMPS):
        assert path in listed, "compile_official.bat 未登记 " + path


def main():
    check_table()
    note = check_lamps()
    check_wiring()
    print("MoonwatchLampTableGuard: PASS (%d lamps, air_raid yields to SetTunnelLight, %s)" % (sum(COUNTS.values()), note))


if __name__ == "__main__":
    main()
