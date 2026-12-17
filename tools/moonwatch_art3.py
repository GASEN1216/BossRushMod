"""望月川第三批美术（5.10-art3）：在 tour2 出击包上一次合入物件精模、水面、地表、导航修正与补件。

只写新目录，不改 tour2、作者工程或游戏目录。增量全部落在流送包的显示网格、内嵌贴图、材质、
着色器和两份文本资源上；场景层级、碰撞体和其余对象逐项回读核对。
"""

import argparse
import gc
import hashlib
import importlib
import json
import pickle
import shutil
import struct
import filecmp
from collections import defaultdict
from pathlib import Path

import moonwatch_art as art
import moonwatch_streams as streams
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"
RAID = "moonwatch_raid"
INPUT = ROOT / "ArtSource/Moonwatch/5.10-art3"
S = np.diag([1.0, 1.0, -1.0])
# 包里两种顶点布局：UV 半精度（24 字节）与单精度（28 字节）。
DECK = np.dtype(art.RECORD.descr[:-1] + [("uv", "<f4", 2)])
# 物件精模分组：模块名、PARTS 名、model 名。缺模块时跳过并在清单里写明。
MODEL_SETS = [
    ("moonwatch_art3_models_a", "PARTS_A", "model_a"),
    ("moonwatch_art3_models_b", "PARTS_B", "model_b"),
]


def load(path):
    return json.loads(Path(path).read_bytes())


def write(path, data):
    with Path(path).open("x", encoding="utf8") as f:
        json.dump(data, f, indent=1, ensure_ascii=False)
        f.write("\n")


def stream_rows(shared):
    """tour2 的流送网格按偏移排序。贴图都在网格之前，网格紧排到 resS 末尾。"""
    rows = []
    for uid, obj in shared.objects.items():
        if obj.type.name != "Mesh":
            continue
        t = obj.read_typetree()
        st = t["m_StreamData"]
        if not st["size"]:
            continue
        assert st["path"] == streams.RESOURCE_PATH
        rows.append(dict(pathId=str(uid), name=t["m_Name"], offset=str(st["offset"]), payloadBytes=str(st["size"])))
    rows.sort(key=lambda r: int(r["offset"]))
    return rows


def read_mesh(obj, res):
    t = obj.read_typetree()
    v, st = t["m_VertexData"], t["m_StreamData"]
    if st["size"]:
        res.Position = st["offset"]
        buf = res.read_bytes(st["size"])
    else:
        buf = bytes(v["m_DataSize"])
    dtype = {24: art.RECORD, 28: DECK}[len(buf) // max(v["m_VertexCount"], 1)]
    assert len(buf) == dtype.itemsize * v["m_VertexCount"], t["m_Name"]
    ix = np.frombuffer(bytes(t["m_IndexBuffer"]), "<u4" if t["m_IndexFormat"] else "<u2").reshape(-1, 3)
    (sub,) = t["m_SubMeshes"]
    assert sub["topology"] == sub["baseVertex"] == sub["firstVertex"] == sub["firstByte"] == 0
    assert sub["indexCount"] == ix.size and sub["vertexCount"] == v["m_VertexCount"]
    return t, np.frombuffer(buf, dtype).copy(), ix


def as_dtype(new, dtype):
    if new.dtype == dtype:
        return new
    out = np.zeros(new.shape, dtype)
    for name in ("pos", "normal", "color", "uv"):
        out[name] = new[name]
    return out


def rebuild_mesh(t, vertices, ix, remove, new):
    """保留未删三角形的全部顶点属性与绕序，追加新面。与 moonwatch_art.assemble 同一做法。"""
    keep, remap = np.unique(ix[~remove], return_inverse=True)
    parts = [vertices[keep]]
    indices = [remap.ravel()]
    if new is not None and len(new):
        new = as_dtype(new, vertices.dtype)
        values, added = np.unique(new.view("V%d" % vertices.dtype.itemsize), return_inverse=True)
        parts.append(values.view(vertices.dtype))
        indices.append(len(keep) + added.ravel())
    out = np.concatenate(parts)
    tri = np.concatenate(indices).reshape(-1, 3)
    kept = len(ix) - int(remove.sum())
    assert out[tri[:kept]].tobytes() == vertices[ix[~remove]].tobytes()
    if new is not None and len(new):
        assert out[tri[kept:]].tobytes() == new.tobytes()
    t["m_IndexFormat"] = int(len(out) > 65535)
    t["m_IndexBuffer"] = tri.astype("<u4" if t["m_IndexFormat"] else "<u2").tobytes()
    t["m_VertexData"]["m_VertexCount"] = len(out)
    (sub,) = t["m_SubMeshes"]
    sub.update(indexCount=tri.size, vertexCount=len(out))
    lo, hi = out["pos"].min(0), out["pos"].max(0)
    c = (hi + lo) * 0.5
    ext = np.maximum(hi - c, c - lo)
    bounds = {"m_Center": dict(zip("xyz", c.tolist())), "m_Extent": dict(zip("xyz", ext.tolist()))}
    t["m_LocalAABB"] = sub["localAABB"] = bounds
    stats = {
        "name": t["m_Name"],
        "oldVertices": len(vertices),
        "newVertices": len(out),
        "removed": int(remove.sum()),
        "added": 0 if new is None else len(new),
    }
    return out, stats


def world_faces(local, colors, matrix, tint):
    """模型局部（单位盒、three 局部 z 取反）到 Unity 世界。与 moonwatch_art.make_faces 相同。"""
    translation = S @ matrix[:3, 3]
    transform = S @ matrix[:3, :3] @ S
    assert np.linalg.det(transform) > 0
    p = (local @ transform.T + translation).astype("<f4")
    normals = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    length = np.linalg.norm(normals, axis=1)
    assert np.min(length) > 1e-9, translation
    result = np.zeros(p.shape[:2], art.RECORD)
    result["pos"] = p
    result["normal"][:, :, :3] = np.rint(normals / length[:, None] * 127)[:, None, :]
    result["color"][:, :, :3] = np.rint(np.clip(colors * tint, 0.0, 1.0) * 255)
    result["color"][:, :, 3] = 255
    return result


def variant_of(matrix):
    translation = S @ matrix[:3, 3]
    seed = streams.digest(np.round(translation * 100).astype("<i4").tobytes())
    return int(seed[:8], 16) % 24


def model_sets(specs=MODEL_SETS):
    sets = {}
    for module, parts, fn in specs:
        try:
            m = importlib.import_module(module)
        except ModuleNotFoundError:
            print("skip", module, flush=True)
            continue
        for kind, row in getattr(m, parts).items():
            assert kind not in sets, kind
            sets[kind] = (row, getattr(m, fn), module)
    return sets


def props(index, sets, edits):
    """按实例删原面、加精模。edits[uid] = [删去的合批三角形号集合, 新面列表]。"""
    report = defaultdict(lambda: dict(instances=0, skipped=0, removed=0, added=0))
    models = {}
    for inst in index["instances"]:
        kind = inst["kind"]
        if kind not in sets:
            continue
        (count, pick), fn, module = sets[kind]
        row = report[kind]
        row["module"] = module
        if inst["found"] != inst["faces"] or inst["faces"] != count:
            row["skipped"] += 1
            continue
        matrix = inst["matrix"].copy()
        if "shift" in inst:
            # 平移过的两垛：世界坐标加同一平移，按平移后的位置取变体。
            matrix[:3, 3] += S @ inst["shift"]
        key = (kind, variant_of(matrix))
        if key not in models:
            # 精模原样进网格：不合并相邻面的颜色（2026-12-16 晚 owner「质量第一」，撤掉了共面取平均色）。
            # 完全相同的 24 字节顶点记录照旧由 rebuild_mesh 去重，这一步无损。
            models[key] = fn(kind, key[1], False)
        local, colors = models[key]
        new = world_faces(local, colors, matrix, inst["tint"])
        pick = set(np.asarray(pick).tolist())
        removed_at = []
        for uid, pairs in inst["owners"].items():
            mask = np.isin(pairs[:, 0], list(pick))
            if mask.any():
                edits[uid][0].update(pairs[mask, 1].tolist())
                removed_at.append((uid, pairs[mask, 1]))
        owners = list(inst["owners"])
        if len(owners) == 1:
            edits[owners[0]][1].append(new)
        else:
            # 物件跨合批边界：每个新面跟最近的原面走。
            centers, labels = [], []
            for uid, pairs in inst["owners"].items():
                centers.append(inst_centers(inst, uid))
                labels.append(np.full(len(centers[-1]), uid))
            centers, labels = np.concatenate(centers), np.concatenate(labels)
            mid = new["pos"].mean(1)
            near = np.argmin(((mid[:, None, :] - centers[None]) ** 2).sum(-1), axis=1)
            for uid in np.unique(labels[near]):
                edits[int(uid)][1].append(new[labels[near] == uid])
        row["instances"] += 1
        row["removed"] += len(pick)
        row["added"] += len(new)
    return {k: dict(v) for k, v in report.items()}


def inst_centers(inst, uid):
    return inst["_centers"][uid]


def apply_edits(bundle, edits, changed, replaced, inline_stats, extra=None):
    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    for uid, (remove_set, new_list) in edits.items():
        obj = shared.objects[uid]
        t, vertices, ix = read_mesh(obj, res)
        remove = np.zeros(len(ix), bool)
        if remove_set:
            remove[np.fromiter(remove_set, "i8")] = True
        original = vertices
        for hook in (extra or {}).get(uid, ()):
            vertices = hook(t, vertices, ix, remove)
        new = np.concatenate(new_list) if new_list else None
        if new is None and not remove.any() and (vertices is original or np.array_equal(vertices, original)):
            continue  # 钩子什么都没改：原对象原样保留，不重排字节
        out, stats = rebuild_mesh(t, vertices, ix, remove, new)
        if t["m_StreamData"]["size"]:
            changed[uid] = (t, out.tobytes(), stats)
        else:
            # 内嵌顶点的网格（可读或小件）直接改对象本体。
            t["m_VertexData"]["m_DataSize"] = out.tobytes()
            replaced[uid] = obj.save_typetree(t)
            inline_stats.append(stats)


def attach_centers(bundle, index, kinds):
    """多合批的实例需要原面中心来分配新面。只读一次相关网格。"""
    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    need = defaultdict(list)
    for inst in index["instances"]:
        if inst["kind"] in kinds and len(inst["owners"]) > 1:
            for uid in inst["owners"]:
                need[uid].append(inst)
    for uid, items in need.items():
        _, v, ix = read_mesh(shared.objects[uid], res)
        mids = v["pos"][ix].mean(1)
        for inst in items:
            inst.setdefault("_centers", {})[uid] = mids[inst["owners"][uid][:, 1]]


def count_position(header, table, n):
    """v22 对象表前的对象数（int32，不对齐），后面补齐到 4 字节才是第一行。"""
    for p in range(table - 4, table - 8, -1):
        if (p + 4 + 3) // 4 * 4 == table and struct.unpack_from("<i", header, p)[0] == n:
            return p
    raise AssertionError("object count not found")


def splice_with_new(member, replaced, new_objects):
    """splice_member 的扩展：替换已有对象，并在对象表末尾追加新对象（path_id 递增、类型号取自同类已有对象）。
    new_objects：[(path_id, type_id, bytes)]。元数据长度、数据偏移（16 对齐）、文件长度同步改写。"""
    header, table = streams.serialized_metadata(member)
    ids = list(member.objects)
    n, k = len(ids), len(new_objects)
    assert ids == sorted(ids)
    new_ids = [pid for pid, _, _ in new_objects]
    assert new_ids == sorted(new_ids) and new_ids[0] > ids[-1] and len(set(new_ids)) == k
    count_at = count_position(header, table, n)
    meta = struct.unpack_from(">I", header, 20)[0]
    old_data = member.header.data_offset
    assert struct.unpack_from(">Q", header, 32)[0] == old_data and len(header) == old_data
    end = table + n * streams.OBJECT_ROW.size
    meta_end = 48 + meta
    head = bytearray(header[:end]) + bytearray(k * streams.OBJECT_ROW.size) + bytearray(header[end:meta_end])
    new_meta = meta + k * streams.OBJECT_ROW.size
    new_data = (48 + new_meta + 15) // 16 * 16
    head += bytes(new_data - len(head))
    struct.pack_into("<i", head, count_at, n + k)
    struct.pack_into(">I", head, 20, new_meta)
    struct.pack_into(">Q", head, 32, new_data)
    output = streams.EndianBinaryWriter()
    output.flags = member.flags
    output.write_bytes(bytes(head))
    position = old_data
    rows = {path_id: table + i * streams.OBJECT_ROW.size for i, path_id in enumerate(ids)}
    for obj in sorted(member.objects.values(), key=lambda item: item.byte_start):
        streams.transfer(member.reader, position, obj.byte_start, output.write_bytes)
        position = obj.byte_start + obj.byte_size
        offset = output.Position - new_data
        data = replaced.get(obj.path_id)
        if data is None:
            count = obj.byte_size
            streams.transfer(member.reader, obj.byte_start, position, output.write_bytes)
        else:
            count = len(data)
            output.write_bytes(data)
            output.write_bytes(bytes((obj.byte_size - count) % 8))
        struct.pack_into("<qI", head, rows[obj.path_id] + 8, offset, count)
    streams.transfer(member.reader, position, member.reader.Length, output.write_bytes)
    for i, (pid, type_id, data) in enumerate(new_objects):
        output.write_bytes(bytes((-(output.Position - new_data)) % 8))
        offset = output.Position - new_data
        output.write_bytes(data)
        struct.pack_into("<qqIi", head, end + i * streams.OBJECT_ROW.size, pid, offset, len(data), type_id)
    total = output.Position
    struct.pack_into(">Q", head, 24, total)
    output.Position = 0
    output.write_bytes(bytes(head))
    output.Position = total
    return output


def scene_metadata(member, new_ids=()):
    """场景元数据摘要：去掉新增对象的行、对象数还原，长度 / 偏移字段清零，前后可比。"""
    header, table = streams.serialized_metadata(member)
    ids = list(member.objects)
    n = len(ids)
    count_at = count_position(header, table, n)
    meta = struct.unpack_from(">I", header, 20)[0]
    body = bytearray(header[:48 + meta])
    body[20:40] = bytes(20)
    for i in range(n):
        q = table + i * streams.OBJECT_ROW.size + 8
        body[q:q + 12] = bytes(12)
    drop = [i for i, pid in enumerate(ids) if pid in set(new_ids)]
    assert drop == list(range(n - len(drop), n))
    end = table + n * streams.OBJECT_ROW.size
    body = body[:end - len(drop) * streams.OBJECT_ROW.size] + body[end:]
    struct.pack_into("<i", body, count_at, n - len(drop))
    return streams.digest(bytes(body))


def snapshot(path, rows_before, changed_ids, inline_ids, scene_ids, scene_new=()):
    """除改动对象外，共享与场景对象逐项回读；流送网格去掉偏移记录后比对。"""
    b = streams.load_bundle(path, True)
    shared, scene, res = (b.files[k] for k in (streams.SHARED, streams.SCENE, streams.RESOURCE))
    fixed = {}
    streamed = {int(r["pathId"]) for r in rows_before}
    for uid, obj in shared.objects.items():
        if uid in changed_ids or uid in inline_ids:
            continue
        raw = obj.get_raw_data()
        if uid in streamed:
            t = obj.read_typetree()
            st = t["m_StreamData"]
            res.Position = st["offset"]
            payload = streams.digest(res.read_bytes(st["size"]))
            raw = raw[: -len(streams.stream_record(streams.RESOURCE_PATH, st["offset"], st["size"]))]
            fixed[uid] = (streams.digest(raw), payload)
        else:
            fixed[uid] = streams.digest(raw)
    sc = {uid: streams.digest(o.get_raw_data()) for uid, o in scene.objects.items()
          if uid not in scene_ids and uid not in scene_new}
    prefix = min(int(r["offset"]) for r in rows_before)
    return {
        "metadata": streams.normalized_metadata(shared),
        "sceneMetadata": scene_metadata(scene, scene_new),
        "shared": streams.digest(json.dumps(fixed, sort_keys=True).encode()),
        "sharedObjects": len(fixed),
        "scene": streams.digest(json.dumps(sc, sort_keys=True).encode()),
        "sceneObjects": len(sc),
        "texturePrefix": streams.hash_range(res, prefix),
    }


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path, help="新的独立输出目录")
    parser.add_argument("--base", type=Path, default=ROOT / "Build/MoonwatchTour-1216/tour2")
    parser.add_argument("--index", type=Path, default=ROOT / "Build/MoonwatchArt3-1216/work/index.pkl")
    parser.add_argument("--stages", default="props,cull,shade,shader,water,terrain,floodwall,extras")
    parser.add_argument("--models", nargs="*", help="试跑用：模块:PARTS:函数，替换默认两组")
    args = parser.parse_args()
    stages = set(args.stages.split(","))
    base = args.base
    assert streams.bundle_facts(base / RAID)["sha256"] == TOUR2
    assert streams.UnityPy.__version__ == streams.UNITYPY_VERSION
    out = args.out.resolve()
    out.mkdir(parents=True, exist_ok=False)
    b = streams.load_bundle(base / RAID, True)
    shared = b.files[streams.SHARED]
    rows = stream_rows(shared)
    edits = defaultdict(lambda: [set(), []])
    changed, replaced, transforms = {}, {}, {}
    scene_new = []  # 场景里新增的对象：[(path_id, type_id, bytes)]，由阶段模块追加
    extra = defaultdict(list)
    sets = {}
    report = {"base": TOUR2}
    if "props" in stages:
        index = pickle.loads(args.index.read_bytes())
        assert index["bundle"] == TOUR2
        sets = model_sets([tuple(m.split(":")) for m in args.models] if args.models else MODEL_SETS)
        attach_centers(b, index, set(sets))
        report["props"] = props(index, sets, edits)
        print("props", {k: (v["instances"], v["added"] - v["removed"]) for k, v in report["props"].items()}, flush=True)
    for stage, module in (("cull", "moonwatch_art3_cull"), ("shade", "moonwatch_art3_shade"),
                          ("shader", "moonwatch_art3_shader"),
                          ("water", "moonwatch_art3_water"),
                          ("terrain", "moonwatch_art3_terrain"), ("floodwall", "moonwatch_art3_floodwall"),
                          ("extras", "moonwatch_art3_extras")):
        if stage not in stages:
            continue
        m = importlib.import_module(module)
        hooks = defaultdict(lambda: None)
        report[stage] = m.apply(b, edits=edits, replaced=replaced, transforms=transforms, extra=hooks, inputs=INPUT,
                                scene_new=scene_new,
                                skip_kinds=set(sets) | {"小轿车", "观光电瓶车", "集市摊棚", "遮阳伞桌"})
        for uid, hook in hooks.items():
            extra[uid].append(hook)
        print(stage, "done", flush=True)
    inline_stats = []
    apply_edits(b, edits, changed, replaced, inline_stats, extra)
    scene_member = b.files[streams.SCENE]
    plain = streams.splice_member
    if scene_new:
        assert transforms, "new scene objects need their GameObjects updated"
        scene_new.sort(key=lambda row: row[0])

        def splice(member, table):
            return splice_with_new(member, table, scene_new) if member is scene_member else plain(member, table)

        streams.splice_member = splice
    try:
        stats, proof = art.serialize(b, out / RAID, rows, changed, replaced, transforms)
    finally:
        streams.splice_member = plain
    new_ids = {row[0] for row in scene_new}
    report["sceneNew"] = len(scene_new)
    stats = stats + inline_stats
    del b
    gc.collect()
    report["stats"] = stats
    report["proof"] = {str(k): v for k, v in proof.items()}
    report["inline"] = {str(k): streams.digest(v) for k, v in replaced.items()}
    report["scene"] = {str(k): streams.digest(v) for k, v in transforms.items()}
    before = snapshot(base / RAID, rows, set(changed), set(replaced), set(transforms))
    gc.collect()
    after = snapshot(out / RAID, rows, set(changed), set(replaced), set(transforms), new_ids)
    assert before == after, (before, after)
    report["unchanged"] = after
    report["renderTriangles"] = sum(s["added"] - s["removed"] for s in stats)
    report["renderVertices"] = sum(s["newVertices"] - s["oldVertices"] for s in stats)
    for name in ("entry", "curtains"):
        for p in (base / name).rglob("*"):
            if p.is_file():
                q = out / p.relative_to(base)
                q.parent.mkdir(parents=True, exist_ok=True)
                shutil.copy2(p, q)
                assert filecmp.cmp(p, q, shallow=False)
    facts = streams.bundle_facts(out / RAID)
    report["bundle"] = facts
    if facts["bytes"] > 458_000_000:
        # 2026-12-16 晚 owner：「超出上限也没事，质量第一」。体积只预警、不挡出包；硬线是内存与帧时间，见 HANDOFF。
        print("SIZE_WARN 出击包", facts["bytes"], "字节，超过 458 MB 参考线", flush=True)
    write(out / "changes.json", report)
    print("ART3_OK", facts["sha256"], facts["bytes"], "tris", report["renderTriangles"], flush=True)


if __name__ == "__main__":
    main()
