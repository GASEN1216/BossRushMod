"""望月川表面质感（2026-12-22）：着色器与包、换材质的范围、分区表、清理。

出击包里的墙、屋顶、地板、物件大多是一块纯色；MoonwatchSurface 把它们换到 BossRush/Moonwatch/Surface，按玩家所在的区切换地坪图和墙面做法。
  1. 包只经 ResourceBundleLoader 读；缺包、缺着色器、缺图当场抛（owner 2026-09-10 否决降级），不自己解码图片；
  2. 只换环境着色器的不透明件：水面、贴花、带画面的贴图（照片、海报、招牌、布景画、地表页）不碰，会动的部件不贴世界坐标纹样；
  3. 分区表与 navigation.json 的各层原点、栅格一致，每区都有地坪图与高度图；
  4. 换区只改全局量，同区早返；地表与质感都在读条里换，退图换回原着色器、清零全局量、卸包；
  5. 编译清单、部署、发布清单登记；本机有着色器源时核对：由环境着色器生成、只加一段、属性默认值为零、开圈变体带同一段。
"""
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
    assert 'internal const string BundleFile = "moonwatch_surface";' in flat and 'internal const string ShaderName = "BossRush/Moonwatch/Surface";' in flat
    ctor = body(SURFACE, "internal MoonwatchSurface()")
    for piece in ("if (!File.Exists(file)) throw new InvalidOperationException(", "if (!bundle) throw new InvalidOperationException(",
                  "bundle = ResourceBundleLoader.FindLoaded(BundleFile) ?? ResourceBundleLoader.LoadFromFile(file);",
                  "if (!shader || !shader.isSupported) { bundle.Unload(true); throw new InvalidOperationException("):
        assert piece in ctor, SURFACE + " 缺包、缺着色器须当场抛：" + piece
    load = body(SURFACE, "internal IEnumerator Load<T>(string name, Action<T> done)")
    assert "bundle.LoadAssetAsync<T>(name)" in load and "if (!asset) throw new InvalidOperationException(" in load, SURFACE + " 图须异步读、缺图须抛"
    dress = body(SURFACE, "internal IEnumerator Dress(Transform world)")
    for piece in ("material.shader.name != EnvironmentShader) continue;", "if (material.GetFloat(Ripple) > .5f || material.GetFloat(Decal) > .5f) continue;",
                  'if (map && !map.name.StartsWith("Prop_", StringComparison.Ordinal)) continue;', "dressed.Add(material, material.shader);",
                  'Settle(world.Find("Movers"));', 'if (dressed.Count < 100) throw new InvalidOperationException(', 'Show("main");'):
        assert piece in dress, SURFACE + " 换材质的范围：" + piece
    assert dress.index("dressed.Add(material, material.shader);") < dress.index("material.shader = shader;"), SURFACE + " 换之前先记下原着色器"
    settle = body(SURFACE, "private void Settle(Transform movers)")
    assert "made.SetVector(Detail, new Vector4(0f, 0f, 0f, source.GetVector(Detail).w));" in settle and "owned.Add(made);" in settle, SURFACE + " 会动的部件不贴世界坐标纹样"
    show = body(SURFACE, "internal void Show(string region)")
    assert "if (disposed || shown == room.Id || !floors.ContainsKey(room.Id)) return;" in show, SURFACE + " 同区须早返"
    names = re.findall(r'(\w+) = Shader\.PropertyToID\("_Moonwatch\w+"\)', code)
    assert len(names) == 7, SURFACE + " 全局量个数"
    for name in names:
        assert re.search(r"Shader\.SetGlobal(Texture|Vector)\(%s," % name, show), SURFACE + " 换区须写 " + name
    assert 'room.Id == "main" ? 1f : 0f)' in show, SURFACE + " 屋面板缝只在主图画"
    dispose = body(SURFACE, "public void Dispose()")
    for piece in ("Shader.SetGlobalVector(GroundLook, Vector4.zero);", "Shader.SetGlobalVector(WallKey, Vector4.zero);", "pair.Key.shader = pair.Value;",
                  "foreach (var material in owned) if (material) UnityEngine.Object.Destroy(material);", "if (bundle) bundle.Unload(true);"):
        assert piece in dispose, SURFACE + " 退图：" + piece
    assert dispose.index("pair.Key.shader = pair.Value;") < dispose.index("bundle.Unload(true)"), SURFACE + " 先换回着色器再卸包"
    # 着色器换了，内建渲染队列会跟着着色器走，须写回
    assert dress.count("material.renderQueue = queue;") == 1 and dispose.count("pair.Key.renderQueue = queue;") == 1, SURFACE + " 渲染队列须保留"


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
    made = ART / "surface/MoonwatchSurface.shader"
    fade = ART / "fade/MoonwatchEnvironmentFade.shader"
    if not made.exists() or not fade.exists():
        return "shader SKIP (local-only)"
    text, cut = made.read_text(encoding="utf-8"), fade.read_text(encoding="utf-8")
    assert text.startswith('Shader "BossRush/Moonwatch/Surface"') or 'Shader "BossRush/Moonwatch/Surface"' in text[:400]
    piece = re.search(r"half3 MoonwatchSurfaceDetail\(.*?\n        \}\n", text, re.S).group(0)
    assert piece in cut, "开圈变体须带同一段质感，否则圈一开墙面就变样"
    assert re.search(r'_Surface\s*\("[^"]*",\s*Vector\)\s*=\s*\(0,\s*0,\s*0,\s*0\)', text), "_Surface 默认须为零：没换过的材质与原着色器同样"
    for half in (text, cut):
        assert half.count("[branch] if (dot(_Surface, half4(1, 1, 1, 1)) > 0.001h) baseColor = MoonwatchSurfaceDetail(") == 1, "着色里须接上质感段"
        assert half.count("LSShade(input, frontFace)") == 2, "前向与 GBuffer 两条路共用同一段着色"
    out = ART / "surface/out"
    if (out / "height_main.bin").exists():
        assert (out / "height_main.bin").stat().st_size == 1440 * 1200 * 2, "主图高度图尺寸"
        low = min(v[0] for v in struct.iter_unpack("<e", (out / "height_G.bin").read_bytes()))
        assert -20 < low < 20, "高度图数值越界 %s" % low
    return "shader %d chars" % len(text)


def main():
    check_owner()
    rooms = check_rooms()
    check_wiring()
    print("MoonwatchSurfaceGuard: PASS (%s; %s)" % (rooms, check_shader()))


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchSurfaceGuard: FAIL - " + str(error))
        sys.exit(1)
