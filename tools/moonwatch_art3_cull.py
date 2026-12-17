"""望月川第三批美术：删掉贴地 / 埋地的朝下三角形，给精模腾包体与显示预算。

Vertex_One 是单面材质，所有 pass（含 ShadowCaster、DepthOnly）都 Cull Back。朝下的面只有从它下方才看得见。
这里只删「三个角都不高出地形 0.25 m、也不低于地形 6 m」的朝下面（法线 y < -0.9）：物件压在地上的底面、埋进地里的部分。
游戏的俯视相机、任何高出地面的取景都在它们上方，看不到；屋檐、桥面、树冠等离地的底面一律保留。
只处理主图地形格覆盖的范围（副图不在格内，不动），只处理 Visual 下的 Vertex_One 网格。
"""

import pickle
from collections import Counter
from pathlib import Path

import moonwatch_art3_waterfield as wf
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
SCENEMAP = ROOT / "Build/MoonwatchArt3-1216/work/scenemap.pkl"
ABOVE, BELOW = 0.25, 6.0


def hidden_down(p, terrain):
    """p：(n,3,3) 世界三角形。返回可删的布尔掩码。"""
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    n /= np.linalg.norm(n, axis=1)[:, None] + 1e-12
    down = n[:, 1] < -0.9
    x, z = p[:, :, 0], p[:, :, 2]
    inside = ((x > wf.X0 + 1) & (x < wf.X0 + wf.NX * wf.STEP - 1)
              & (z > wf.Z0 + 1) & (z < wf.Z0 + wf.NZ * wf.STEP - 1)).all(1)
    g = wf.sample(terrain, x.ravel(), z.ravel()).reshape(x.shape)
    h = p[:, :, 1] - g
    return down & inside & (h < ABOVE).all(1) & (h > -BELOW).all(1)


def apply(b, edits, extra, scenemap=None, **_):
    terrain = np.fromfile(wf.EXPORT / "terrain_height.f32", "<f4").reshape(wf.NZ, wf.NX)
    rows = scenemap or pickle.loads(SCENEMAP.read_bytes())
    report = Counter()
    seen = set()

    def hook(t, vertices, ix, remove):
        p = vertices["pos"][ix].astype("f8")
        cut = hidden_down(p, terrain) & ~remove
        remove |= cut
        report["triangles"] += int(cut.sum())
        return vertices

    for r in rows:
        if r["mats"] != ["Vertex_One"] or "/Visual" not in r["path"] or r["mesh"] in seen:
            continue
        # 补缝件要与作者面流逐面相同（verify_moonwatch_bundle_shaders「补件面数」），一律不剔。
        if (r["meshName"] or "").startswith(("VIS_Gap_", "VIS_GapDetail_")):
            continue
        seen.add(r["mesh"])
        edits[r["mesh"]]
        extra[r["mesh"]] = hook
        report["meshes"] += 1
    return report
