"""望月川重画地表（2026-12-22）：数据齐全、接线、只换观感、释放。

地表页由 tools/build_moonwatch_ground.py 离线画好放在 ArtSource/Moonwatch/ground/，run_surface.py 打进 moonwatch_surface 包，
运行时 MoonwatchSkin 换到出击包的地面材质上。这里盯住：
  1. 本机有数据时：外区十六页、坝区一页、材质分布图、坝区地皮高度的尺寸与格式都对；
  2. 缺图、缺地面当场抛错，不静默退回旧地表；远景边环沿用原图，所有地面都按材质分布图混纹样；
  3. 坝区地皮抬高夹在「原地面共面层」与「地上画的线」之间，排在实物之后、贴花之前，不写深度、不投影、没有碰撞体；
  4. 换图趁读条分帧做，退图销毁自己建的材质和网格，贴图随包卸；编译清单登记；
  5. 硬化的路单独铺一层高清网格（MoonwatchRoads，数据由 tools/build_moonwatch_roads.py 出）：只有外观，不写深度、不投影、没有碰撞，
     画的先后夹在坝区地皮和地上原有的贴花之间；数据格式、长度、贴图任何一样不对当场抛错。
"""
import re
import struct
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
SKIN, SESSION, COUNTRY = "Moonwatch/MoonwatchSkin.cs", "Moonwatch/MoonwatchSession.cs", "Moonwatch/MoonwatchCountryside.cs"
SURFACE = "Moonwatch/MoonwatchSurface.cs"
ROADS = "Moonwatch/MoonwatchRoads.cs"
GROUND = ROOT / "ArtSource/Moonwatch/ground"


def source(path):
    return clean_source((ROOT / path).read_text(encoding="utf-8-sig"))


def body(path, signature):
    code = method_body(source(path), signature)
    assert code, path + " 缺少 " + signature
    return compact(code)


def check_code():
    code = source(SKIN)
    for banned in ("Collider", "FindObjectsOfType", "MonoBehaviour", "void Update(", "File.", "LoadImage"):
        assert banned not in code, SKIN + " 只换观感，不加碰撞、不全场查找，图只从包里取：" + banned
    assert ".mainTexture" not in code and 'Shader.PropertyToID("_BaseMap")' in code, SKIN + " 环境着色器的底图是 _BaseMap，mainTexture 读不到"
    dress = body(SKIN, "internal IEnumerator Dress()")
    assert 'if (pages.Count == 0) throw new InvalidOperationException(' in dress, SKIN + " 找不到地表页须当场失败"
    assert 'var step = surface.Load<Texture2D>(page.Key + ".jpg", t => texture = t); while (step.MoveNext()) yield return step.Current; var swapped' in dress, SKIN + " 逐张异步读"
    assert "vale_rim_" not in dress, SKIN + " 图外边环和图内一样换：同一套画法，过了边界地面不断"
    assert "Ground(made); if (!retired.Contains(was)) retired.Add(was); made.SetTexture(BaseMap, texture);" in dress, SKIN + " 每页都换图、混纹样，原图记下来放掉"
    assert "Resources.UnloadAsset(old)" in dress, SKIN + " 换下来的原图须放掉"
    core = body(SKIN, "private IEnumerable CoreTiles()")
    for piece in ("Ground(material);", 'material.SetFloat("_ZWrite", 0f);', "ShadowCastingMode.Off", "mesh.UploadMeshData(true);",
                  "material.renderQueue = (int)RenderQueue.Geometry + 5;", 'visual.Find("VIS_CORE_ground")'):
        assert piece in core, SKIN + " 坝区地皮：" + piece
    decals = re.search(r"private const int DecalQueue = \(int\)RenderQueue\.Geometry \+ (\d+);", source(SURFACE))
    assert decals and int(decals[1]) > 5, SURFACE + " 地上的线和水渍须画在坝区地皮之后，不然被盖住"
    lift = float(re.search(r"private const float Lift = ([\d.]+)f;", code).group(1))
    assert .017 <= lift <= .032, SKIN + " 抬高须在一到两层共面深度之间（1.65 cm 一层）：%s" % lift
    night = body(SKIN, "internal void Moonlight(float night)")
    assert "Mathf.Abs(night - moonlight) < .02f" in night and "new Vector4(pair.Value.x * lift, pair.Value.y * lift, pair.Value.z * lift, pair.Value.w)" in night, SKIN + " 夜里补亮须在原底色上乘，没变化须早返"
    assert body(SKIN, "private void Ground(Material material)") == "surface.Ground(material); grounds.Add(material, material.GetVector(BaseColor));", SKIN + " 每张地面都混纹样，并记下原底色"
    blend = body(SURFACE, "internal void Ground(Material material)")
    for piece in ("material.renderQueue = queue;", "material.SetTexture(SplatMap, splat);", "material.SetTexture(LitterMap, litter);", "material.SetFloat(GroundPage, 1f);"):
        assert piece in blend, SURFACE + " 地表页：" + piece
    boost = float(re.search(r"private const float NightLift = ([\d.]+)f;", code).group(1))
    assert .1 <= boost <= .35, SKIN + " 夜里补亮越界：%s" % boost
    fill = body(SKIN, "private void Fill(Transform parent)")
    assert "ShadowCastingMode.Off" in fill, SKIN + " 坝体剖面不投影"
    numbers = [float(n) for n in re.findall(r"([\d.]+)f", re.search(r"DamFill =\s*\{(.*?)\};", code, re.S).group(1))]
    rows = [numbers[i:i + 6] for i in range(0, len(numbers), 6)]
    assert len(rows) == 3 and all(len(r) == 6 and r[0] < r[3] and r[1] < r[4] and r[2] < r[5] for r in rows), SKIN + " 坝体剖面表"
    for x0, y0, z0, x1, y1, z1 in rows:
        assert y1 <= 6.85 or z0 >= 150.1, SKIN + " 坝体剖面不许伸进廊道（z 147.9–150.1、y 6.85 以上）"
        assert y1 < 10 and x1 >= 210, SKIN + " 坝体剖面须在路面以下，东头要伸进山体"
    dispose = body(SKIN, "public void Dispose()")
    assert "foreach (var item in owned) if (item) UnityEngine.Object.Destroy(item);" in dispose, SKIN + " 退图须销毁材质和网格"


def check_roads():
    code = source(ROADS)
    for banned in ("Collider", "FindObjectsOfType", "MonoBehaviour", "void Update(", "File.", "LoadImage", "Resources."):
        assert banned not in code, ROADS + " 只铺外观，图和网格只从包里取：" + banned
    coats = re.findall(r'new Coat \{ Map = "([\w.]+)", (Paving = true, )?Kind = MoonwatchSurface\.(\w+), Order = (\d+) \}', code)
    assert [c[0] for c in coats] == ["road_tar.png", "road_slab.png", "road_stone.png", "road_brick.png", "road_lines.png", "road_marks.png", "road_marks.png"], ROADS + " 材质号的次序就是数据里的次序：%s" % coats
    ground, decal = 5, int(re.search(r"private const int DecalQueue = \(int\)RenderQueue\.Geometry \+ (\d+);", source(SURFACE))[1])
    paved, drawn = [int(c[3]) for c in coats if c[1]], [int(c[3]) for c in coats if not c[1]]
    assert len(paved) == 4 and ground < min(paved) and max(paved) < min(drawn) and max(drawn) <= decal, ROADS + " 先铺面、再画线、最后是地上原有的贴花：%s %s" % (paved, drawn)
    assert paved[0] == max(paved) and paved.count(max(paved)) == 1, ROADS + " 沥青压在水泥、石板和砖的口子上"
    lay = body(ROADS, "internal IEnumerator Lay()")
    for piece in ('surface.Load<TextAsset>("roads.bytes",', "surface.Load<Texture2D>(Coats[i].Map,", "renderer.shadowCastingMode = ShadowCastingMode.Off;", "mesh.UploadMeshData(true);",
                  '!= "MWRD" || BitConverter.ToInt32(data, 4) != Version) throw new InvalidOperationException(', "if (at != data.Length) throw new InvalidOperationException(", "yield return null;"):
        assert piece in lay, ROADS + " 分帧铺，数据不对当场抛：" + piece
    overlay = body(SURFACE, "internal Material Overlay(string name, Texture map, bool paving, int kind, int queue)")
    for piece in ('material.SetFloat("_ZWrite", 0f);', 'material.SetFloat("_SrcBlendA", (float)BlendMode.Zero);', 'material.SetFloat("_DstBlendA", (float)BlendMode.One);', "material.renderQueue = queue;"):
        assert piece in overlay, SURFACE + " 路面混进 GBuffer，不写深度：" + piece
    dispose = body(ROADS, "public void Dispose()")
    for piece in ("if (root) UnityEngine.Object.Destroy(root);", "foreach (var mesh in meshes) if (mesh) UnityEngine.Object.Destroy(mesh);", "foreach (var material in materials) if (material) UnityEngine.Object.Destroy(material);"):
        assert piece in dispose, ROADS + " 退图须销毁网格和材质：" + piece
    dress = body(SKIN, "internal IEnumerator Dress()")
    assert "roads = new MoonwatchRoads(core.transform.parent, core.layer, surface);" in dress and "foreach (var material in roads.Materials) grounds.Add(material, material.GetVector(BaseColor));" in dress, SKIN + " 路跟着地表一起换、夜里一起补亮"
    assert "if (roads != null) roads.Dispose();" in body(SKIN, "public void Dispose()"), SKIN + " 退图须把路收掉"
    head = int(re.search(r"Head = (\d+), Stride = (\d+);", code)[1])
    stride = int(re.search(r"Head = (\d+), Stride = (\d+);", code)[2])
    return head, stride, len(coats)


def check_wiring():
    build = body(SESSION, "private IEnumerator Build(")
    assert build.count("var dressing = DressGround();") == 1, "地表须在读条里换"
    assert build.index("world.ApplyLayers(") < build.index("DressGround()") < build.index("navigationReady = true;"), "换地表须在着色器核对之后、入场之前"
    clean = body(SESSION, "private void Cleanup(string reason)")
    assert "skin.Dispose()" in clean and clean.index("skin.Dispose()") < clean.index("world.Dispose()"), "地表须先于世界释放"
    dress = body(COUNTRY, "private System.Collections.IEnumerator DressGround()")
    tick = body(COUNTRY, "private void TickCountryside(float dt)")
    assert 'skin.Moonlight(region == "main" ? MoonwatchNightLamps.Night(' in tick and tick.index("skin.Moonlight(") < tick.index("if (dt <= 0f) return;"), COUNTRY + " 地表须跟昼夜补亮"
    assert "skin = new MoonwatchSkin(root.transform, finish);" in dress and dress.index("skin.Dress()") < dress.index("finish.Dress("), COUNTRY + " 先换地表，再换其余材质"
    bat = (ROOT / "compile_official.bat").read_text(encoding="utf-8", errors="ignore")
    assert len(re.findall(r"^echo\(Moonwatch\\MoonwatchSkin\.cs\s*$", bat, re.M)) == 1, "compile_official.bat 须登记 MoonwatchSkin"
    assert len(re.findall(r"^echo\(Moonwatch\\MoonwatchRoads\.cs\s*$", bat, re.M)) == 1, "compile_official.bat 须登记 MoonwatchRoads"
    assert "Moonwatch\\ground" not in bat, "地表已进 moonwatch_surface 包，不再散着部署"


def check_road_data(head, stride, coats):
    """逐块走一遍：块头、长度、下标、包围盒都要和运行时读法一致，铺装不许出图外边环。"""
    import numpy as np
    blob = (GROUND / "roads.bytes").read_bytes()
    magic, version, count = struct.unpack_from("<4sii", blob)
    assert magic == b"MWRD" and version == 1 and 100 < count < 500, "路面数据头 %s %s %s" % (magic, version, count)
    at, seen, corners = 12, set(), 0
    for i in range(count):
        kind, points, tris = struct.unpack_from("<3i", blob, at)
        low, high = np.frombuffer(blob, "<f4", 6, at + 12).reshape(2, 3)
        at += head
        assert 0 <= kind < coats and 0 < points <= 65535 and tris > 0, "路面第 %d 块的头 %s" % (i, (kind, points, tris))
        place = np.frombuffer(blob, "<f4", points * stride // 4, at).reshape(points, stride // 4)
        assert np.abs(place[:, :3].min(0) - low).max() < .01 and np.abs(place[:, :3].max(0) - high).max() < .01, "路面第 %d 块的包围盒" % i
        # 公路出了地图还往外铺一段，进到远处的雾里
        assert low[0] >= -322 and high[0] <= 546 and low[2] >= -484 and high[2] <= 191 and -9 < low[1] and high[1] < 30, "路面第 %d 块铺到了图外边环以外" % i
        assert np.isfinite(place[:, 5:7].astype("f4")).all(), "路面第 %d 块的贴图坐标" % i
        at += points * stride
        index = np.frombuffer(blob, "<u2", tris * 3, at)
        assert index.max() < points, "路面第 %d 块下标越界" % i
        at += tris * 6
        seen.add(kind)
        corners += tris
    assert at == len(blob), "路面数据长度 %d / %d" % (at, len(blob))
    assert seen == set(range(coats)), "七种材质都要用上：%s" % sorted(seen)
    assert 60000 < corners < 160000, "路面三角数 %d" % corners
    return count, corners


def check_data(head, stride, coats):
    if not (GROUND / "core.bytes").exists():
        return "data SKIP (local-only)"
    import numpy as np
    from PIL import Image
    want = {"vale_%d_%d.jpg" % (a, b): (1940, 1940) for a in range(4) for b in range(4)}
    want.update({"core.jpg": (2240, 1800), "splat.png": (2048, 2048), "litter.png": (1024, 1024)})
    want.update({"road_%s.png" % name: (2048, 2048) for name in ("tar", "slab", "stone", "brick", "marks")})
    want["road_lines.png"] = (512, 1024)
    data = {"core.bytes", "roads.bytes", "laid.npz"}
    rims = {p.name for p in GROUND.glob("vale_rim_*.jpg")}
    assert len(rims) == 21, "图外边环二十一页，现在 %d" % len(rims)
    for name in rims:
        with Image.open(GROUND / name) as image:
            assert all(side & (side - 1) == 0 and 128 <= side <= 2048 for side in image.size), "%s 边长须是 2 的幂，打包才不放大：%s" % (name, image.size)
    have = {p.name for p in GROUND.iterdir()}
    assert have == set(want) | rims | data, "地表文件不齐或多余：%s" % sorted(have ^ (set(want) | rims | data))
    for name, size in want.items():
        with Image.open(GROUND / name) as image:
            assert image.size == size, "%s 尺寸 %s" % (name, image.size)
            if name == "splat.png":
                assert image.mode == "RGBA", "材质分布图须四个通道（草皮、翻土、碎石、铺装）：" + image.mode
                part = np.asarray(image)[::4, ::4].reshape(-1, 4).mean(0)
                assert (part > 1).all(), "材质分布图有一层是空的：%s" % part.round(1)
            if name.startswith("road_"):
                assert image.mode == "RGBA", name + " 的透明通道存着高低或边口：" + image.mode
            if name == "litter.png":
                assert image.mode == "L" and 5 < np.asarray(image).mean() < 120, "落叶分布图须是单通道，林地里有、别处没有"
    blob = (GROUND / "core.bytes").read_bytes()
    magic, wide, deep = struct.unpack_from("<4sHH", blob)
    assert magic == b"MWGC" and (wide, deep) == (449, 361), "坝区地皮表头"
    assert len(blob) == 8 + wide * deep * 2 + ((wide - 1) * (deep - 1) * 2 + 7) // 8, "坝区地皮长度"
    height = np.frombuffer(blob, "<i2", wide * deep, 8)
    assert -5000 < height.min() < -3000 and 12000 < height.max() < 15000, "坝区地皮高度越界"
    blocks, corners = check_road_data(head, stride, coats)
    return "%d files, %.1f MB; %d road blocks, %d triangles" % (len(have), sum(p.stat().st_size for p in GROUND.iterdir()) / 1e6, blocks, corners)


def main():
    check_code()
    roads = check_roads()
    check_wiring()
    print("MoonwatchGroundSkinGuard: PASS (" + check_data(*roads) + ")")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchGroundSkinGuard: FAIL - " + str(error))
        sys.exit(1)
