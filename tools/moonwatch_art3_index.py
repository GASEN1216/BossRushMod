"""望月川第三批美术：在 tour2 出击包里给导出原型的每个实例定位原面。

只读包和导出，结果写成 pickle 供 moonwatch_art3.py 使用。按原面世界坐标三点求和建索引，命中后逐角比对，
与 moonwatch_art.locate 同一判据，但不限区域和合批父节点。
"""

import argparse
import json
import pickle
from collections import Counter, defaultdict
from pathlib import Path

import moonwatch_art as art
import moonwatch_geometry as geometry
import moonwatch_streams as streams
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
TOUR = ROOT / "ArtSource/Moonwatch/5.10-art-tour"
# tour2 包内原面与 5.10 导出逐位相同；巡图导出重排过浮点，不能用来定位。草垛 5076、2367 例外，见 moonwatch_art3。
EXPORT = TOUR / "base510/export"
TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"
S = np.diag([1.0, 1.0, -1.0])
# 已由 5.10-art 精修的四类。它们的原面已不在包里。
DONE = {"小轿车", "观光电瓶车", "集市摊棚", "遮阳伞桌"}


def unity_matrix(matrix):
    return S @ matrix[:3, :3] @ S, S @ matrix[:3, 3]


def collect(kinds=None):
    """每个实例的原面三点（Unity 世界坐标）。kinds 为 None 时取全部有 kind 的原型。"""
    manifest = geometry.read_manifest(EXPORT)
    expected, instances = {}, []
    for group, rec, mat, attr, faces, world, tint in geometry.batches(EXPORT, manifest):
        kind = rec["kind"]
        if not kind or kind in DONE or (kinds is not None and kind not in kinds):
            continue
        pts, ix = geometry.expand(attr, faces, world)
        # 轴换向后绕序反转，与 moonwatch_art.targets 相同。
        tris = pts[:, [0, 2, 1]][ix[:, [0, 2, 1]]].reshape(len(world), len(faces), 3, 3)
        for i, matrix in enumerate(world):
            index = len(instances)
            for f, tri in enumerate(tris[i]):
                key = tri.sum(0, dtype="f8").tobytes()
                # 同一位置的重复原面（导出里极少）记成列表，命中时依次认领。
                expected.setdefault(key, []).append((index, f, tri))
            instances.append(
                dict(
                    kind=kind,
                    group=group,
                    label=rec["label"],
                    path=rec["path"],
                    material=mat["name"],
                    faces=len(faces),
                    matrix=matrix,
                    tint=tint[i].copy(),
                    hard=rec["hard"],
                    tree=rec.get("tree"),
                )
            )
    return expected, instances


def mesh_rows(shared):
    rows = []
    for uid, obj in shared.objects.items():
        if obj.type.name != "Mesh":
            continue
        name = obj.peek_name()
        if not name.startswith("VIS_"):
            continue
        rows.append((uid, name))
    return rows


def read_any(obj, res):
    t = obj.read_typetree()
    v, st = t["m_VertexData"], t["m_StreamData"]
    if st["size"]:
        res.Position = st["offset"]
        buf = res.read_bytes(st["size"])
    else:
        buf = bytes(v["m_DataSize"])
    if len(buf) != art.RECORD.itemsize * v["m_VertexCount"]:
        return t, None, None
    ix = np.frombuffer(bytes(t["m_IndexBuffer"]), "<u4" if t["m_IndexFormat"] else "<u2").reshape(-1, 3)
    if len(t["m_SubMeshes"]) != 1:
        return t, None, None
    return t, np.frombuffer(buf, art.RECORD), ix


def locate(bundle, expected, instances):
    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    owners = defaultdict(lambda: defaultdict(list))
    matched = 0
    for uid, name in mesh_rows(shared):
        obj = shared.objects[uid]
        t, vertices, ix = read_any(obj, res)
        if vertices is None:
            continue
        positions = vertices["pos"][ix]
        sums = positions.sum(1, dtype="f8")
        for j in range(len(sums)):
            bucket = expected.get(sums[j].tobytes())
            if not bucket:
                continue
            for n, (index, f, tri) in enumerate(bucket):
                if any(np.array_equal(positions[j], np.roll(tri, k, axis=0)) for k in range(3)):
                    owners[index][uid].append((f, j))
                    del bucket[n]
                    matched += 1
                    break
    return owners, matched


def moved_hay(instances, owners):
    """5.10 与巡图 solids.json 中编号 5076、2367 的实体平移量（Unity 世界坐标）。"""
    rows = {}
    for name, src in (("old", EXPORT), ("new", TOUR / "export")):
        data = json.loads((src / "solids.json").read_bytes())["data"]
        for r in data:
            if r[12:14] in ([5076, 0], [2367, 0]):
                rows[name, r[12]] = np.array(r[:3], "f8")
    out = {}
    for hay in (5076, 2367):
        old = rows["old", hay]
        shift = (rows["new", hay] - old)[[0, 2, 1]]
        for i, inst in enumerate(instances):
            if inst["kind"] != "草垛" or owners.get(i):
                continue
            _, t = unity_matrix(inst["matrix"])
            if abs(t[0] - old[0]) < 0.6 and abs(t[2] - old[1]) < 0.6:
                out[i] = shift
    assert len(out) == 2, out
    return out


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path)
    parser.add_argument("out", type=Path)
    parser.add_argument("--kinds", nargs="*")
    args = parser.parse_args()
    assert streams.bundle_facts(args.bundle)["sha256"] == TOUR2
    expected, instances = collect(set(args.kinds) if args.kinds else None)
    total = sum(len(v) for v in expected.values())
    print("instances", len(instances), "faces", total, flush=True)
    bundle = streams.load_bundle(args.bundle, True)
    owners, matched = locate(bundle, expected, instances)
    # 巡图把草垛 5076、2367 整垛平移（moonwatch_tour_visual.visuals），按同一平移再认领一次。
    moved = {}
    for index, shift in moved_hay(instances, owners).items():
        moved[index] = shift
    if moved:
        retry = {}
        for key, bucket in expected.items():
            for index, f, tri in bucket:
                if index in moved:
                    t2 = (tri + moved[index]).astype("f4")
                    retry.setdefault(t2.sum(0, dtype="f8").tobytes(), []).append((index, f, t2))
        extra, n = locate(bundle, retry, instances)
        for index, row in extra.items():
            owners[index].update(row)
            instances[index]["shift"] = moved[index]
        matched += n
        for key in list(expected):
            expected[key] = [e for e in expected[key] if e[0] not in extra]
    missing = Counter()
    for bucket in expected.values():
        for index, f, tri in bucket:
            missing[instances[index]["kind"]] += 1
    print("matched", matched, "missing", sum(missing.values()), missing.most_common(20), flush=True)
    for i, inst in enumerate(instances):
        # owners[uid] 为 (原型面号, 合批三角形号) 对。
        inst["owners"] = {uid: np.array(v, "i4").reshape(-1, 2) for uid, v in owners.get(i, {}).items()}
        inst["found"] = sum(len(v) for v in inst["owners"].values())
    with args.out.open("wb") as f:
        pickle.dump(dict(instances=instances, missing=dict(missing), bundle=TOUR2), f)
    short = Counter(inst["kind"] for inst in instances if inst["found"] != inst["faces"])
    print("partial instances", sum(short.values()), short.most_common(20))


if __name__ == "__main__":
    main()
