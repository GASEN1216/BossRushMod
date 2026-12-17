"""望月川第三批美术：替换出击包里的 Environment 着色器对象，并给水材质补新属性。

着色器在作者工程临时目录单独打包（Build/MoonwatchArt3-1216/unity/run_shader.py，材质开 GPU 实例化以保留 INSTANCING_ON 变体），
这里取那份 Shader 对象的类型树替换包内同名对象（path_id 不变，引用它的材质不用动）。
硬核对：关键字表、各 pass 的名字与标签、每个 pass 每个阶段的变体关键字组合与 tour2 原对象完全一致；
不一致就失败，不降级、不回退原着色器。未改着色器时（编译基线）整块字节应与原对象相同。
"""

import json
from pathlib import Path

import moonwatch_streams as streams
import UnityPy

ROOT = Path(__file__).resolve().parents[1]
COMPILED = ROOT / "Build/MoonwatchArt3-1216/unity/water/bundle/art3shader"
SOURCE = ROOT / "ArtSource/Moonwatch/5.10-art3/water/MoonwatchEnvironment.shader"
NAME = "BossRush/Moonwatch/Environment"
WATER_MATERIAL = "Vertex_One_Water"
# 新属性的默认值（与着色器 Properties 同步；材质里显式写上，不依赖缺省回填）。
WATER_VECTORS = {
    "_WaterSkyHorizon": (0.62, 0.48, 0.34, 0.0),
    "_WaterSkyZenith": (0.31, 0.46, 0.56, 0.0),
    "_WaterFoamColor": (0.62, 0.60, 0.53, 0.0),   # v3：原 0.80 / 0.76 / 0.66，夜里白水像发光
    # v2（2026-12-16 实机后）：周期 2.4 → 1.2 s、条纹 3.5 × 0.32 → 4.0 × 0.45 m，压低跨顶点流速差造成的花纹剪切。
    "_WaterFlow": (1.2, 4.0, 0.45, 2.6),
    "_WaterLook": (0.5, 0.7, 0.55, 0.7),
    "_WaterFoam": (0.75, 0.22, 0.75, 0.4),        # v3：白水增益 1.0 → 0.75，跌水潭、溪不再整片发白
    "_WaterLight": (0.9, 0.1, 0.45, 0.45),
}


def variant_table(tree):
    form = tree["m_ParsedForm"]
    names = form["m_KeywordNames"]
    out = []
    for sub in form["m_SubShaders"]:
        for p in sub["m_Passes"]:
            row = [p["m_State"]["m_Name"], sorted(map(tuple, p["m_State"]["m_Tags"]["tags"]))]
            for stage in ("progVertex", "progFragment"):
                subs = p[stage]["m_PlayerSubPrograms"]
                row.append([sorted(tuple(sorted(names[i] for i in sp["m_KeywordIndices"])) for sp in tier) for tier in subs])
            out.append(row)
    return names, out


def load_compiled(path=COMPILED):
    env = UnityPy.load(str(path))
    shaders = [o.read_typetree() for o in env.objects if o.type.name == "Shader"]
    assert len(shaders) == 1, "compiled bundle must hold exactly one shader"
    return shaders[0]


def apply(b, replaced, compiled=COMPILED, **_):
    shared = b.files[streams.SHARED]
    target = [o for o in shared.objects.values() if o.type.name == "Shader" and o.read_typetree()["m_ParsedForm"]["m_Name"] == NAME]
    assert len(target) == 1, "Environment shader object"
    obj = target[0]
    old = obj.read_typetree()
    new = load_compiled(compiled)
    assert new["m_ParsedForm"]["m_Name"] == NAME
    assert variant_table(new) == variant_table(old), "variant set differs from tour2: refuse to replace"
    for key in ("platforms", "stageCounts", "m_ShaderIsBaked"):
        assert new[key] == old[key], key
    props_old = {p["m_Name"] for p in old["m_ParsedForm"]["m_PropInfo"]["m_Props"]}
    props_new = {p["m_Name"] for p in new["m_ParsedForm"]["m_PropInfo"]["m_Props"]}
    assert props_old <= props_new and props_new - props_old <= set(WATER_VECTORS), sorted(props_new ^ props_old)
    new["m_Name"] = old["m_Name"]
    new["m_Dependencies"] = old["m_Dependencies"]
    replaced[obj.path_id] = obj.save_typetree(new)
    report = {"shader": obj.path_id, "decompressed": [old["decompressedLengths"], new["decompressedLengths"]],
              "compressedBlob": [len(old["compressedBlob"]), len(new["compressedBlob"])],
              "newProperties": sorted(props_new - props_old), "variants": sum(len(r[2][3]) + len(r[3][3]) for r in variant_table(new)[1])}
    # 水材质：把新属性写成显式值。
    mats = [o for o in shared.objects.values() if o.type.name == "Material" and o.peek_name() == WATER_MATERIAL]
    assert len(mats) == 1
    mt = mats[0].read_typetree()
    assert mt["m_Shader"]["m_PathID"] == obj.path_id and mt["m_Shader"]["m_FileID"] == 0
    colors = mt["m_SavedProperties"]["m_Colors"]
    have = {k for k, _ in colors}
    for key, (r, g, b_, a) in WATER_VECTORS.items():
        if key in props_new - props_old and key not in have:
            colors.append((key, {"r": r, "g": g, "b": b_, "a": a}))
    # 原有顺序不动，新键追加在后（Unity 读取时按键建表，不依赖顺序）。
    mt["m_SavedProperties"]["m_Colors"] = colors
    replaced[mats[0].path_id] = mats[0].save_typetree(mt)
    report["material"] = mats[0].path_id
    print("shader", json.dumps(report, ensure_ascii=False), flush=True)
    return report
