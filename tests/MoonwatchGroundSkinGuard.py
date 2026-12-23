"""望月川重画地表（2026-12-22）：数据齐全、接线、只换观感、释放。

地表页由 tools/build_moonwatch_ground.py 离线画好放在 ArtSource/Moonwatch/ground/，run_surface.py 打进 moonwatch_surface 包，
运行时 MoonwatchSkin 换到出击包的地面材质上。这里盯住：
  1. 本机有数据时：外区十六页、坝区一页、平铺细节图、坝区地皮高度的尺寸与格式都对；细节图均值保持中性，不整体压暗或提亮；
  2. 缺图、缺地面当场抛错，不静默退回旧地表；远景边环只叠细节、不换图；
  3. 坝区地皮抬高夹在「原地面共面层」与「地上画的线」之间，按贴花混合、不写深度、不投影、没有碰撞体；
  4. 换图趁读条分帧做，退图销毁自己建的材质和网格，贴图随包卸；编译清单登记。
"""
import re
import struct
import sys
from pathlib import Path

from cs_source_util import clean_source
from BestiarySpawnBudgetGuard import compact, method_body

ROOT = Path(__file__).resolve().parents[1]
SKIN, SESSION, COUNTRY = "Moonwatch/MoonwatchSkin.cs", "Moonwatch/MoonwatchSession.cs", "Moonwatch/MoonwatchCountryside.cs"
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
    assert 'if (!rim) { step = surface.Load<Texture2D>(page.Key + ".jpg", t => texture = t); while (step.MoveNext()) yield return step.Current; }' in dress, SKIN + " 边环沿用原图，其余逐张异步读"
    assert "Resources.UnloadAsset(old)" in dress, SKIN + " 换下来的原图须放掉"
    core = body(SKIN, "private IEnumerable CoreTiles()")
    for piece in ('material.SetFloat("_Decal", 1f);', 'material.SetFloat("_ZWrite", 0f);', "ShadowCastingMode.Off", "mesh.UploadMeshData(true);",
                  "material.renderQueue = (int)RenderQueue.Transparent - 10;", 'visual.Find("VIS_CORE_ground")'):
        assert piece in core, SKIN + " 坝区地皮：" + piece
    lift = float(re.search(r"private const float Lift = ([\d.]+)f;", code).group(1))
    assert .017 <= lift <= .032, SKIN + " 抬高须在一到两层共面深度之间（1.65 cm 一层）：%s" % lift
    grain = float(re.search(r"internal const float GritAmount = ([\d.]+)f;", code).group(1))
    assert .3 <= grain <= 1, SKIN + " 细节强度越界"
    night = body(SKIN, "internal void Moonlight(float night)")
    assert "Mathf.Abs(night - moonlight) < .02f" in night and "new Vector4(pair.Value.x * lift, pair.Value.y * lift, pair.Value.z * lift, pair.Value.w)" in night, SKIN + " 夜里补亮须在原底色上乘，没变化须早返"
    assert "grounds.Add(material, material.GetVector(BaseColor));" in body(SKIN, "private void Grain(Material material, float metersWide, float metersHigh)"), SKIN + " 须先记下原底色"
    boost = float(re.search(r"private const float NightLift = ([\d.]+)f;", code).group(1))
    assert .1 <= boost <= .35, SKIN + " 夜里补亮越界：%s" % boost
    fill = body(SKIN, "private void Fill(Transform parent, Shader shader)")
    assert "ShadowCastingMode.Off" in fill, SKIN + " 坝体剖面不投影"
    numbers = [float(n) for n in re.findall(r"([\d.]+)f", re.search(r"DamFill =\s*\{(.*?)\};", code, re.S).group(1))]
    rows = [numbers[i:i + 6] for i in range(0, len(numbers), 6)]
    assert len(rows) == 3 and all(len(r) == 6 and r[0] < r[3] and r[1] < r[4] and r[2] < r[5] for r in rows), SKIN + " 坝体剖面表"
    for x0, y0, z0, x1, y1, z1 in rows:
        assert y1 <= 6.85 or z0 >= 150.1, SKIN + " 坝体剖面不许伸进廊道（z 147.9–150.1、y 6.85 以上）"
        assert y1 < 10 and x1 >= 210, SKIN + " 坝体剖面须在路面以下，东头要伸进山体"
    dispose = body(SKIN, "public void Dispose()")
    assert "foreach (var item in owned) if (item) UnityEngine.Object.Destroy(item);" in dispose, SKIN + " 退图须销毁材质和网格"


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
    assert "Moonwatch\\ground" not in bat, "地表已进 moonwatch_surface 包，不再散着部署"


def check_data():
    if not (GROUND / "core.bytes").exists():
        return "data SKIP (local-only)"
    import numpy as np
    from PIL import Image
    want = {"vale_%d_%d.jpg" % (a, b): (1940, 1940) for a in range(4) for b in range(4)}
    want.update({"core.jpg": (2240, 1800), "grit.png": (1024, 1024)})
    have = {p.name for p in GROUND.iterdir()}
    assert have == set(want) | {"core.bytes"}, "地表文件不齐或多余：%s" % sorted(have ^ (set(want) | {"core.bytes"}))
    for name, size in want.items():
        with Image.open(GROUND / name) as image:
            assert image.size == size, "%s 尺寸 %s" % (name, image.size)
    grit = np.asarray(Image.open(GROUND / "grit.png").convert("L"), "f4") / 255
    assert abs(grit.mean() - .491) < .012 and .06 < grit.std() < .2, "细节图均值 %.3f / 起伏 %.3f" % (grit.mean(), grit.std())
    seam = np.abs(grit[0] - grit[-1]).mean() / np.abs(np.diff(grit, axis=0)).mean()
    assert seam < 1.6, "细节图上下接不上缝 %.2f" % seam
    blob = (GROUND / "core.bytes").read_bytes()
    magic, wide, deep = struct.unpack_from("<4sHH", blob)
    assert magic == b"MWGC" and (wide, deep) == (449, 361), "坝区地皮表头"
    assert len(blob) == 8 + wide * deep * 2 + ((wide - 1) * (deep - 1) * 2 + 7) // 8, "坝区地皮长度"
    height = np.frombuffer(blob, "<i2", wide * deep, 8)
    assert -5000 < height.min() < -3000 and 12000 < height.max() < 15000, "坝区地皮高度越界"
    return "%d files, %.1f MB" % (len(have), sum(p.stat().st_size for p in GROUND.iterdir()) / 1e6)


def main():
    check_code()
    check_wiring()
    print("MoonwatchGroundSkinGuard: PASS (" + check_data() + ")")


if __name__ == "__main__":
    try:
        main()
    except AssertionError as error:
        print("MoonwatchGroundSkinGuard: FAIL - " + str(error))
        sys.exit(1)
