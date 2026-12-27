"""望月川第四批美术（art4）：离线改写出击包里的显示网格，导航、碰撞、机制和贴图一律不动。

分五步，每步的中间结果都落在 --work 目录，改哪一步就从哪一步重跑：
  scan    出击包 → 原始顶点 / 三角 / 渲染器表
  locate  包里每个三角对回 5.10 导出的哪一件东西（moonwatch_art4_locate）
  model   换造型、换配色、按材质分类、重算法线、写棱边坐标（moonwatch_art4_model）；
          完了自动拿新模型对一遍原碰撞：挡着却看不见的盒子（moonwatch_art4_ghost，出包时停用）、看得见却不挡的（moonwatch_art4_fit）
  light   逐顶点天光遮蔽（moonwatch_art4_light）
  build   写回出击包并逐项核对（moonwatch_art4_build）
用法：python -X utf8 tools/moonwatch_art4.py scan locate model light build --source <出击包> --work <目录>
"""
import argparse
import pickle
import sys
import time
from pathlib import Path

import numpy as np

import moonwatch_art3 as art3
import moonwatch_streams as streams

ROOT = Path(__file__).resolve().parents[1]
RAID = ROOT / "Assets/arenas/moonwatch_raid"
WORK = ROOT / "Build/mw-art4"
VERTEX = np.dtype([("pos", "<f4", 3), ("normal", "i1", 4), ("color", "u1", 4), ("uv", "<f4", 2)])


def quaternion(q):
    x, y, z, w = q["x"], q["y"], q["z"], q["w"]
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def scene_tree(scene):
    """场景层级：每个带网格的物体的路径、世界矩阵、网格号、材质号。"""
    trans, objects, filters, renderers = {}, {}, {}, {}
    for uid, obj in scene.objects.items():
        name = obj.type.name
        if name not in ("Transform", "GameObject", "MeshFilter", "MeshRenderer"):
            continue
        t = obj.read_typetree()
        if name == "Transform":
            trans[uid] = t
        elif name == "GameObject":
            objects[uid] = t
        elif name == "MeshFilter":
            filters[t["m_GameObject"]["m_PathID"]] = t["m_Mesh"]["m_PathID"]
        else:
            renderers[t["m_GameObject"]["m_PathID"]] = t
    owner = {t["m_GameObject"]["m_PathID"]: uid for uid, t in trans.items()}
    world = {}

    def matrix(uid):
        if uid not in world:
            t = trans[uid]
            m = np.eye(4)
            m[:3, :3] = quaternion(t["m_LocalRotation"]) * [t["m_LocalScale"][k] for k in "xyz"]
            m[:3, 3] = [t["m_LocalPosition"][k] for k in "xyz"]
            up = t["m_Father"]["m_PathID"]
            world[uid] = matrix(up) @ m if up else m
        return world[uid]
    rows = []
    for g, mesh in filters.items():
        if g not in renderers:
            continue
        names, active, uid = [], True, owner[g]
        while uid:
            o = objects[trans[uid]["m_GameObject"]["m_PathID"]]
            names.append(o["m_Name"])
            active = active and bool(o["m_IsActive"])
            uid = trans[uid]["m_Father"]["m_PathID"]
        r = renderers[g]
        rows.append(dict(path="/".join(reversed(names)), active=active, enabled=bool(r["m_Enabled"]), shadow=r["m_CastShadows"], mesh=mesh, matrix=matrix(owner[g]), materials=[m["m_PathID"] for m in r["m_Materials"]]))
    return rows


def material_table(shared):
    tex = {uid: o.peek_name() for uid, o in shared.objects.items() if o.type.name == "Texture2D"}
    out = {}
    for uid, obj in shared.objects.items():
        if obj.type.name != "Material":
            continue
        t = obj.read_typetree()
        p = t["m_SavedProperties"]
        color, value, maps = dict(p["m_Colors"]), dict(p["m_Floats"]), dict(p["m_TexEnvs"])
        c = color.get("_BaseColor", dict(r=1, g=1, b=1, a=1))
        e = color.get("_EmissionColor", dict(r=0, g=0, b=0))
        out[uid] = dict(name=t["m_Name"], shader=t["m_Shader"]["m_PathID"], map=tex.get(maps.get("_BaseMap", {}).get("m_Texture", {}).get("m_PathID", 0), ""), color=(c["r"], c["g"], c["b"], c["a"]),
                        emission=(e["r"], e["g"], e["b"]), vertex=value.get("_UseVertexColor", 0) > .5, ripple=value.get("_Ripple", 0) > .5, decal=value.get("_Decal", 0) > .5, cutoff=value.get("_Cutoff", 0), cull=value.get("_Cull", 2))
    return out


def scan(source, work):
    began = time.time()
    bundle = streams.load_bundle(source, True)
    shared, scene, res = bundle.files[streams.SHARED], bundle.files[streams.SCENE], bundle.files[streams.RESOURCE]
    rows = scene_tree(scene)
    mats = material_table(shared)
    print("scan tree", len(rows), len(mats), round(time.time() - began, 1), flush=True)
    meshes, v0, t0, skipped = {}, 0, 0, []
    with (work / "verts.bin").open("wb") as fv, (work / "tris.bin").open("wb") as ft:
        for uid in sorted({r["mesh"] for r in rows}):
            obj = shared.objects.get(uid)
            if obj is None:
                continue
            try:
                t, vertices, ix = art3.read_mesh(obj, res)
            except (AssertionError, KeyError, ValueError):
                skipped.append(uid)
                continue
            out = np.zeros(len(vertices), VERTEX)
            for name in ("pos", "normal", "color", "uv"):
                out[name] = vertices[name]
            fv.write(out.tobytes())
            ft.write((ix.astype("<u4") + v0).tobytes())
            meshes[uid] = dict(name=t["m_Name"], v0=v0, v1=v0 + len(out), t0=t0, t1=t0 + len(ix), stride=vertices.dtype.itemsize, stream=bool(t["m_StreamData"]["size"]))
            v0 += len(out)
            t0 += len(ix)
    pickle.dump(dict(rows=[r for r in rows if r["mesh"] in meshes], meshes=meshes, materials=mats, skipped=skipped, source=streams.bundle_facts(source)), (work / "scan.pkl").open("wb"))
    print("MOONWATCH_ART4_SCAN_OK meshes %d vertices %d triangles %d skipped %d %.0fs" % (len(meshes), v0, t0, len(skipped), time.time() - began), flush=True)


class Pack:
    """scan 的结果。顶点与三角按需映射，不整份读进内存。"""

    def __init__(self, work):
        self.work = Path(work)
        d = pickle.load((self.work / "scan.pkl").open("rb"))
        self.rows, self.meshes, self.materials, self.source = d["rows"], d["meshes"], d["materials"], d["source"]
        self.v = np.memmap(self.work / "verts.bin", VERTEX, "r")
        self.t = np.memmap(self.work / "tris.bin", "<u4", "r").reshape(-1, 3)
        self.users = {}
        for r in self.rows:
            self.users.setdefault(r["mesh"], []).append(r)

    def material(self, mesh):
        r = self.users[mesh][0]
        return self.materials.get(r["materials"][0]) if r["materials"] else None


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("steps", nargs="+", choices=("scan", "locate", "model", "light", "build"))
    p.add_argument("--source", default=str(RAID))
    p.add_argument("--work", default=str(WORK))
    p.add_argument("--output")
    p.add_argument("--minimap", help="build 用：主图底图 PNG，尺寸要和包里原来那张一样")
    p.add_argument("--kinds", help="model 用：只有这些种类改过（逗号隔开），别的网格照抄上一版")
    p.add_argument("--reuse", action="store_true", help="light 用：和上一版比，只重算动过的地方")
    a = p.parse_args()
    work = Path(a.work)
    work.mkdir(parents=True, exist_ok=True)
    for step in a.steps:
        if step == "scan":
            scan(Path(a.source), work)
        else:
            module = __import__("moonwatch_art4_" + step)
            more = dict(minimap=Path(a.minimap)) if step == "build" and a.minimap else dict(only=set(a.kinds.split(","))) if step == "model" and a.kinds else dict(reuse=True) if step == "light" and a.reuse else {}
            module.run(Path(a.source), work, Path(a.output) if a.output else None, **more)
            if step == "model":
                __import__("moonwatch_art4_ghost").run(Path(a.source), work)
                __import__("moonwatch_art4_fit").measure(Path(a.source), work, listing=True, each=3)
    return 0


if __name__ == "__main__":
    sys.exit(main())
