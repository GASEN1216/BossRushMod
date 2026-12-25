"""望月川表面质感（2026-12-24 改受光材质）：着色器与包、材质库、换材质的范围、分区表、清理。

出击包里的不透明件换到 BossRush/Moonwatch/Surface：写真实反照率、法线和光滑度，由官方延迟管线照亮；每个面按顶点里的类别取材质库的一层。
  1. 包只经 ResourceBundleLoader 读；缺包、缺着色器、缺图、材质库层数不对当场抛（owner 2026-09-10 否决降级），不自己解码图片；
  2. 材质库的层序三处一致：C# 的 Library、画图脚本的 LAYERS、造型脚本的常量；
  3. 换之前记下原着色器和队列；水面换水着色器；贴花混进 GBuffer、排在实物之后；会动的部件不贴世界坐标的雨痕；
  4. 分区表与 navigation.json 的各层原点一致，每区都有地坪图与高度图；换区只改全局量，同区早返；
  5. 退图换回原着色器、清掉全局量、卸包；编译清单、部署、发布清单登记；
  6. 本机有着色器源时核对：开圈变体与本体逐行同义、只多切口；世界着色器都带 UniversalGBuffer。
"""
import difflib
import json
import re
import struct
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
SURFACE, SESSION, DISTRICT, COUNTRY = ("Moonwatch/Moonwatch%s.cs" % n for n in ("Surface", "Session", "District", "Countryside"))
ART = ROOT / "ArtSource/Moonwatch"


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def check_owner():
    code = source(SURFACE)
    flat = compact(code)
    for banned in ("Collider", "FindObjectsOfType", "MonoBehaviour", "LoadImage", "ReadAllBytes", "AssetBundle.LoadFrom", "void Update("):
        assert banned not in code, SURFACE + " 只换观感，图只从包里取：" + banned
    assert not re.search(r"\.materials\b|\.material\b", code), SURFACE + " 不得取实例材质"
    for piece in ('internal const string BundleFile = "moonwatch_surface";', 'ShaderName = "BossRush/Moonwatch/Surface", WaterName = "BossRush/Moonwatch/Water";'):
        assert piece in flat, SURFACE + " 包名与着色器名：" + piece
    ctor = body(SURFACE, "internal MoonwatchSurface()")
    for piece in ("if (!File.Exists(file)) throw new InvalidOperationException(", "if (!bundle) throw new InvalidOperationException(",
                  "bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);",
                  "if (!shader || !shader.isSupported || !water || !water.isSupported) { bundle.Unload(true); throw new InvalidOperationException("):
        assert piece in ctor, SURFACE + " 缺包、缺着色器须当场抛：" + piece
    load = body(SURFACE, "internal IEnumerator Load<T>(string name, Action<T> done)")
    assert "bundle.LoadAssetAsync<T>(name)" in load and "if (!asset) throw new InvalidOperationException(" in load, SURFACE + " 图须异步读、缺图须抛"
    prepare = body(SURFACE, "internal IEnumerator Prepare()")
    assert "if (library.depth != Library.Length) throw new InvalidOperationException(" in prepare, SURFACE + " 材质库层数不对须抛"
    dress = body(SURFACE, "internal IEnumerator Dress(Transform world)")
    for piece in ("!dressed.ContainsKey(material) && material.shader && material.shader.name == EnvironmentShader) Adopt(material);",
                  'Settle(world.Find("Movers"));', 'if (dressed.Count < 100) throw new InvalidOperationException(', 'Show("main");'):
        assert piece in dress, SURFACE + " 换材质的范围：" + piece
    adopt = body(SURFACE, "private void Adopt(Material material)")
    keep = "dressed.Add(material, new Before { Shader = material.shader, Queue = queue });"
    assert keep in adopt and adopt.index(keep) < adopt.index("material.shader = "), SURFACE + " 换之前先记下原着色器和队列"
    assert "if (material.GetFloat(Ripple) > .5f) { material.shader = water;" in adopt, SURFACE + " 水面换水着色器"
    for piece in ('material.SetFloat("_SrcBlendA", (float)BlendMode.Zero);', 'material.SetFloat("_DstBlendA", (float)BlendMode.One);', "queue = DecalQueue;",
                  "overlay || map && !printed ? Vector4.zero : printed ? Printed : Plain"):
        assert piece in adopt, SURFACE + " 贴花与带画面的件：" + piece
    # 着色器换了，内建渲染队列会跟着着色器走，须写回
    assert adopt.count("material.renderQueue = queue;") == 2, SURFACE + " 渲染队列须写回"
    settle = body(SURFACE, "private void Settle(Transform movers)")
    assert "made.SetVector(Detail, Vector4.zero);" in settle and "owned.Add(made);" in settle, SURFACE + " 会动的部件不贴世界坐标的雨痕"
    show = body(SURFACE, "internal void Show(string region)")
    assert "if (disposed || shown == room.Id || !floors.ContainsKey(room.Id)) return;" in show, SURFACE + " 同区须早返"
    names = re.findall(r'(\w+) = Shader\.PropertyToID\("_Moonwatch\w+"\)', code)
    assert len(names) == 13, SURFACE + " 全局量个数 %d" % len(names)
    for name in names:
        assert re.search(r"Shader\.SetGlobal(Texture|Vector|VectorArray)\(%s," % name, show + prepare), SURFACE + " 全局量须写 " + name
    dispose = body(SURFACE, "public void Dispose()")
    for piece in ("Shader.SetGlobalVector(GroundLook, Vector4.zero);", "Shader.SetGlobalVector(WallKey, Vector4.zero);", "Shader.SetGlobalTexture(Materials, null);",
                  "pair.Key.shader = pair.Value.Shader;", "pair.Key.renderQueue = pair.Value.Queue;",
                  "foreach (var material in owned) if (material) UnityEngine.Object.Destroy(material);", "if (bundle) bundle.Unload(true);"):
        assert piece in dispose, SURFACE + " 退图：" + piece
    assert dispose.index("pair.Key.shader = pair.Value.Shader;") < dispose.index("bundle.Unload(true)"), SURFACE + " 先换回着色器再卸包"


def check_library():
    code = source(SURFACE)
    kinds = re.findall(r'new Kind\("(\w+)", ([^)]*)\)', code)
    names = [k[0] for k in kinds]
    assert len(names) == len(set(names)) >= 26, SURFACE + " 材质库"
    for i, (name, values) in enumerate(kinds):
        numbers = [float(v.strip().rstrip("f")) for v in values.split(",")]
        assert len(numbers) == 12 and numbers[-1] == i, "%s 材质库第 %d 类 %s 的层号须等于序号" % (SURFACE, i, name)
        assert 0 < numbers[0] <= 2 and all(0 <= v <= 1.5 for v in numbers[1:-1]), "%s 材质库 %s 的数值越界" % (SURFACE, name)
    for name, at in re.findall(r"(\w+) = (\d+)", re.search(r"internal const int (Wood = [^;]*);", code)[1]):
        assert names[int(at)] == name.lower(), "%s 常量 %s 指错了类" % (SURFACE, name)
    painted = re.search(r"^LAYERS = \[(.*?)\]", (ROOT / "tools/build_moonwatch_materials.py").read_text(encoding="utf-8"), re.S | re.M)[1]
    assert re.findall(r"\w+", painted) == names, "tools/build_moonwatch_materials.py 的画图次序与材质库不一致"
    shaped = re.search(r"\(PAINT,(.*?)\) = range\((\d+)\)", (ROOT / "tools/moonwatch_art4_shapes.py").read_text(encoding="utf-8"), re.S)
    assert ["paint"] + [n.lower() for n in re.findall(r"\w+", shaped[1])] == names and int(shaped[2]) == len(names), "tools/moonwatch_art4_shapes.py 的类别常量与材质库不一致"
    return len(names)


def check_rooms():
    graphs = json.loads((ART / "navigation.json").read_text(encoding="utf-8-sig"))["graphs"] if (ART / "navigation.json").exists() else None
    code = source(SURFACE)
    rooms = {}
    for text in re.findall(r"new Room \{([^}]*)\}", code):
        fields = dict(re.findall(r'(\w+) = ("?[\w.\-]+"?)', text))
        rooms[fields["Id"].strip('"')] = {k: float(fields.get(k, "0").rstrip("f")) for k in ("X", "Z", "Width", "Depth")}
    assert len(rooms) == 13 and next(iter(rooms)) == "main", "分区表须有 13 区，主图居首：%s" % list(rooms)
    if not graphs:
        return "rooms %d, graphs SKIP" % len(rooms)
    if isinstance(graphs, dict):
        graphs = [dict(v, id=k) for k, v in graphs.items()]
    seen = 0
    for graph in graphs:
        room = rooms.get(graph["id"])
        if not room:
            continue
        seen += 1
        origin = graph["origin"]
        assert [room["X"], room["Z"]] == [origin[0], origin[2]], "%s 原点 %s" % (graph["id"], origin)
    assert seen == 13, "navigation.json 里只对上 %d 区" % seen
    return "rooms 13"


def check_wiring():
    dress = body(COUNTRY, "private System.Collections.IEnumerator DressGround()")
    assert "finish = new MoonwatchSurface();" in dress and "step = finish.Dress(root.transform);" in dress, COUNTRY + " 质感须在读条里换"
    assert body(DISTRICT, "private void ApplyRegionLighting(Vector3 at)").count("lightRegion = region; finish?.Show(region);") == 1, DISTRICT + " 换区须换全局量"
    clean = body(SESSION, "private void Cleanup(string reason)")
    assert clean.index("skin.Dispose()") < clean.index("finish.Dispose()") < clean.index("world.Dispose()"), SESSION + " 清理顺序：地表 → 表面包 → 世界"
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    assert len(re.findall(r"^echo\(Moonwatch\\MoonwatchSurface\.cs\s*$", bat, re.M)) == 1, "compile_official.bat 须登记 MoonwatchSurface"
    assert "moonwatch_fade moonwatch_surface moonwatch_greens.bytes) do (" in bat, "compile_official.bat 须部署 moonwatch_surface"
    manifest = json.loads((ROOT / "tools/resource_release_manifest.json").read_text(encoding="utf-8-sig"))
    assert manifest["bundles"].count("Assets/Moonwatch/moonwatch_surface") == 1, "发布清单须登记 moonwatch_surface"


def check_shader():
    made, water, fade = ART / "surface/MoonwatchSurface.shader", ART / "surface/MoonwatchWater.shader", ART / "fade/MoonwatchEnvironmentFade.shader"
    if not made.exists() or not water.exists() or not fade.exists():
        return "shader SKIP (local-only)"
    text, cut = made.read_text(encoding="utf-8"), fade.read_text(encoding="utf-8")
    assert text.startswith('Shader "BossRush/Moonwatch/Surface"') and 'Shader "BossRush/Moonwatch/Water"' in water.read_text(encoding="utf-8")[:400]
    # 圈一开、墙就换到开圈变体上：两份须逐行同义，不然走到墙后材质会跳一下
    lost = [line[2:] for line in difflib.ndiff(text.splitlines(), cut.splitlines()) if line.startswith("- ")]
    assert lost == ['Shader "BossRush/Moonwatch/Surface"', "        #define MW_CUT(positionWS, positionCS)"], "开圈变体须由本体重新生成（fade/fade_edit.py），差了：%s" % lost[:4]
    assert re.search(r'_Surface\s*\("[^"]*",\s*Vector\)\s*=\s*\(0,\s*0,\s*0,\s*0\)', text), "_Surface 默认须为零"
    for code in (text, cut, water.read_text(encoding="utf-8")):
        assert code.count('"LightMode"="UniversalGBuffer"') == 1, "世界着色器须带 UniversalGBuffer，官方光照才照得到"
    names = len(re.findall(r'new Kind\("', source(SURFACE)))
    for array in ("_MoonwatchClassA", "_MoonwatchClassB", "_MoonwatchClassC"):
        assert "float4 %s[MW_CLASSES];" % array in text, "着色器缺 " + array
    assert int(re.search(r"#define MW_CLASSES (\d+)", text)[1]) == names, "着色器的类数须与材质库 %d 类一致" % names
    out = ART / "surface/out"
    if (out / "height_main.bin").exists():
        assert (out / "height_main.bin").stat().st_size == 1440 * 1200 * 2, "主图高度图尺寸"
        low = min(v[0] for v in struct.iter_unpack("<e", (out / "height_G.bin").read_bytes()))
        assert -20 < low < 20, "高度图数值越界 %s" % low
    return "shader %d chars" % len(text)


def main():
    check_owner()
    kinds = check_library()
    rooms = check_rooms()
    check_wiring()
    print("MoonwatchSurfaceGuard: PASS (%d kinds; %s; %s)" % (kinds, rooms, check_shader()))


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchSurfaceGuard: FAIL - " + str(error))
        sys.exit(1)
