"""从作者工程的 5.10 流送包生成独立美术候选。只写新目录，不打开 Unity 工程。"""

import argparse
import csv
import filecmp
import gc
import json
import shutil
from collections import Counter, defaultdict
from pathlib import Path
from struct import unpack_from

import moonwatch_geometry as geometry
import moonwatch_streams as streams
import numpy as np
from moonwatch_art_models import PARTS, model
from unity_project_path import find_unity_project

BASE = "f6b0be53864960a9bd5f57b920181d058a86f01392cfea4ab9853e0f1e55d4c5"
ROOT = Path(__file__).resolve().parents[1]
EXPORT = ROOT / "ArtSource/Moonwatch/export"
RAID = "moonwatch_raid"
STATS = ("graphs", "hops", "tiles", "triangles", "conditions")
RECORD = np.dtype([("pos", "<f4", 3), ("normal", "i1", 4), ("color", "u1", 4), ("uv", "<f2", 2)])


def load(path):
    return json.loads(path.read_bytes())


def write(path, data):
    with path.open("x", encoding="utf8") as f:
        json.dump(data, f, indent=1, ensure_ascii=False)
        f.write("\n")


def digest(path):
    return streams.bundle_facts(path)["sha256"]


def targets(manifest, export=EXPORT):
    """用原型原面在世界坐标的三点定位。面心只作索引，命中后还要逐角比对。"""
    expected, objects, counts = {}, [], Counter()
    for group, rec, mat, attr, faces, world, tint in geometry.batches(export, manifest):
        kind = rec["kind"]
        if kind not in PARTS:
            continue
        count, pick = PARTS[kind]
        assert len(faces) == count and group in ("S_props", "SE_props")
        assert mat["rgb"] == [1, 1, 1] and not mat.get("map") and not rec["hard"]
        pts, ix = geometry.expand(attr, faces[pick], world)
        old = pts[:, [0, 2, 1]][ix[:, [0, 2, 1]]].reshape(len(world), len(pick), 3, 3)
        for i, matrix in enumerate(world):
            for tri in old[i]:
                key = tri.sum(0, dtype="f8").tobytes()
                assert key not in expected
                expected[key] = len(objects), tri
            objects.append((kind, matrix, tint[i]))
            counts[kind] += 1
    assert counts == {"小轿车": 147, "观光电瓶车": 172, "集市摊棚": 14, "遮阳伞桌": 190}, counts
    return objects, expected, counts


def make_faces(kind, matrix, tint):
    # 三维轴转换与 sync_moonwatch_to_unity 相同。模型已经按 Unity 的法线方向排面。
    scale = np.diag([1.0, 1.0, -1.0])
    translation = scale @ matrix[:3, 3]
    transform = scale @ matrix[:3, :3] @ scale
    assert np.linalg.det(transform) > 0
    seed = streams.digest(np.round(translation * 100).astype("<i4").tobytes())
    variant = int(seed[:8], 16) % 24
    local, colors = model(kind, variant, tint[2] < 0.5)
    p = (local @ transform.T + translation).astype("<f4")
    normals = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    length = np.linalg.norm(normals, axis=1)
    assert np.min(length) > 1e-7, (kind, translation)
    result = np.zeros(p.shape[:2], RECORD)
    result["pos"] = p
    result["normal"][:, :, :3] = np.rint(normals / length[:, None] * 127)[:, None, :]
    result["color"][:, :, :3] = np.rint(np.clip(colors * tint, 0.0, 1.0) * 255)
    result["color"][:, :, 3] = 255
    return result


def read_mesh(obj, resource, row):
    assert obj.type.name == "Mesh" and obj.peek_name() == row["name"]
    data = obj.read_typetree()
    v, st = data["m_VertexData"], data["m_StreamData"]
    assert st["path"] == streams.RESOURCE_PATH and st["offset"] == int(row["offset"])
    assert st["size"] == int(row["payloadBytes"]) == RECORD.itemsize * v["m_VertexCount"]
    assert not v["m_DataSize"] and not data["m_IsReadable"] and not data["m_MeshCompression"]
    assert [(c["offset"], c["format"], c["dimension"]) for c in v["m_Channels"][:5]] == [
        (0, 0, 3),
        (12, 3, 4),
        (0, 0, 0),
        (16, 2, 4),
        (20, 1, 2),
    ]
    resource.Position = st["offset"]
    payload = resource.read_bytes(st["size"])
    assert streams.digest(payload) == row["payloadSHA256"]
    vertices = np.frombuffer(payload, RECORD)
    ix = np.frombuffer(bytes(data["m_IndexBuffer"]), "<u4" if data["m_IndexFormat"] else "<u2").reshape(-1, 3)
    (sub,) = data["m_SubMeshes"]
    assert sub["topology"] == sub["baseVertex"] == sub["firstVertex"] == sub["firstByte"] == 0
    assert sub["indexCount"] == ix.size and sub["vertexCount"] == len(vertices)
    return data, vertices, ix


def locate(bundle, rows, objects, expected):
    source, owners = {}, defaultdict(Counter)
    shared, resource = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    for row in rows:
        if row["paths"] != "MoonwatchWorld/Visual/VIS_scatter/" + row["name"]:
            continue
        uid = int(row["pathId"])
        obj = shared.objects[uid]
        # 先读唯一 submesh 的 AABB。精确坐标区间之外的合批直接跳过。
        raw = obj.get_raw_data()
        head = (4 + len(row["name"].encode()) + 3) & ~3
        assert unpack_from("<I", raw, head) == (1,)
        x, y, z, dx, _dy, dz = unpack_from("<6f", raw, head + 28)
        if z - dz > -130 or x + dx < 10 or x - dx > 70 and x + dx < 290:
            continue
        data, vertices, ix = read_mesh(obj, resource, row)
        assert tuple(data["m_LocalAABB"]["m_Center"].values()) == (x, y, z)
        positions = vertices["pos"][ix]
        remove = np.zeros(len(ix), bool)
        for j, value in enumerate(positions.sum(1, dtype="f8")):
            entry = expected.pop(value.tobytes(), None)
            if entry is None:
                continue
            i, tri = entry
            assert any(np.array_equal(positions[j], np.roll(tri, n, axis=0)) for n in range(3))
            owners[i][uid] += 1
            remove[j] = True
        if remove.any():
            source[uid] = data, vertices, ix, remove
    assert not expected and len(owners) == len(objects), len(expected)
    # 若同一物件横跨 48 米合批边界，按原面所在的格子分给同一物件的原渲染器。
    tiles = {}
    for uid, (_, vertices, ix, remove) in source.items():
        centers = vertices["pos"][ix[remove]].mean(1)[:, [0, 2]]
        (tile,) = np.unique(np.floor(centers / 48), axis=0)
        tiles[uid] = tile
    additions = defaultdict(list)
    for i, instance in enumerate(objects):
        new = make_faces(*instance)
        coords = np.floor(new["pos"].mean(1)[:, [0, 2]] / 48)
        default = owners[i].most_common(1)[0][0]
        dst = np.full(len(new), default)
        for uid in owners[i]:
            dst[(coords == tiles[uid]).all(1)] = uid
        for uid in np.unique(dst):
            additions[int(uid)].append(new[dst == uid])
    print(
        "matched",
        len(objects),
        "split",
        sum(len(s) > 1 for s in owners.values()),
        "batches",
        len(source),
        flush=True,
    )
    return source, additions


def assemble(data, vertices, ix, remove, new):
    # 未选中的三角形保留完整顶点属性和绕序，逐角回查，包括原深度层、UV 和法线。
    keep, remap = np.unique(ix[~remove], return_inverse=True)
    values, added = np.unique(new.view("V24"), return_inverse=True)
    out = np.concatenate((vertices[keep], values.view(RECORD)))
    indices = np.concatenate((remap.ravel(), len(keep) + added.ravel())).reshape(-1, 3)
    assert out[indices[: len(ix) - remove.sum()]].tobytes() == vertices[ix[~remove]].tobytes()
    assert out[indices[-len(new) :]].tobytes() == new.tobytes()
    data["m_IndexFormat"] = int(len(out) > 65535)
    data["m_IndexBuffer"] = indices.astype("<u4" if data["m_IndexFormat"] else "<u2").tobytes()
    data["m_VertexData"]["m_VertexCount"] = len(out)
    (sub,) = data["m_SubMeshes"]
    sub.update(indexCount=indices.size, vertexCount=len(out))
    lo, hi = out["pos"].min(0), out["pos"].max(0)
    c = (hi + lo) * 0.5
    ext = np.maximum(hi - c, c - lo)
    bounds = {"m_Center": dict(zip("xyz", c.tolist())), "m_Extent": dict(zip("xyz", ext.tolist()))}
    data["m_LocalAABB"] = sub["localAABB"] = bounds
    stats = {
        "name": data["m_Name"],
        "oldVertices": len(vertices),
        "newVertices": len(out),
        "retained": int((~remove).sum()),
        "removed": int(remove.sum()),
        "added": len(new),
    }
    return data, out.tobytes(), stats


def rebuild(pack, output, rows, objects, expected):
    b = streams.load_bundle(pack, True)
    source, additions = locate(b, rows, objects, expected)
    changed = {uid: assemble(*args, np.concatenate(additions[uid])) for uid, args in source.items()}
    del source, additions
    return serialize(b, output, rows, changed, {}, {})


def serialize(b, output, rows, changed, replaced, transforms, moved=None):
    """moved：原来内嵌、现在长到该外置的网格 {编号: (typetree, 顶点字节)}，接在外置流末尾。"""
    shared, scene, res = (b.files[k] for k in (streams.SHARED, streams.SCENE, streams.RESOURCE))
    stats = [part[2] for part in changed.values()]
    # 依照原顺序紧密重排 resS，保存所有纹理前缀，未改模型只移动偏移指针。
    writer = streams.EndianBinaryWriter()
    writer.flags = 0
    streams.transfer(res, 0, int(rows[0]["offset"]), writer.write_bytes)
    proof = {}
    for row in rows:
        uid, start, size = (int(row[k]) for k in ("pathId", "offset", "payloadBytes"))
        writer.align_stream(16)
        offset = writer.Position
        obj = shared.objects[uid]
        raw = obj.get_raw_data()
        tail = streams.stream_record(streams.RESOURCE_PATH, start, size)
        assert raw.endswith(tail) and row["name"] == obj.peek_name()
        if uid in changed:
            data, payload, _ = changed[uid]
            data["m_StreamData"].update(offset=offset, size=len(payload))
            replaced[uid] = obj.save_typetree(data)
            writer.write_bytes(payload)
            proof[uid] = (streams.digest(replaced[uid]), streams.digest(payload), offset, len(payload))
        else:
            streams.transfer(res, start, start + size, writer.write_bytes)
            if start != offset:
                replaced[uid] = raw[: -len(tail)] + streams.stream_record(streams.RESOURCE_PATH, offset, size)
    assert start + size == res.Length and len(proof) == len(changed)
    for uid, (tree, payload) in (moved or {}).items():
        writer.align_stream(16)
        tree["m_VertexData"]["m_DataSize"] = b""
        tree["m_StreamData"].update(offset=writer.Position, size=len(payload), path=streams.RESOURCE_PATH)
        writer.write_bytes(payload)
        replaced[uid] = shared.objects[uid].save_typetree(tree)
    b.files[streams.SHARED] = streams.splice_member(shared, replaced)
    scene.reader.flags = scene.flags
    b.files[streams.SCENE] = streams.splice_member(scene, transforms) if transforms else scene.reader
    b.files[streams.RESOURCE] = writer
    del shared, scene, res, changed, replaced, obj, data
    gc.collect()
    with output.open("xb") as out:
        out.write(b.save(packer="original"))
    print("wrote", streams.bundle_facts(output), flush=True)
    return stats, proof


def snapshot(path, rows, proof, meta, candidate):
    b = streams.load_bundle(path, True)
    shared, scene, res = (b.files[k] for k in (streams.SHARED, streams.SCENE, streams.RESOURCE))
    fixed = {}
    moved = {int(row["pathId"]): row for row in rows}
    texts = {}
    for uid, obj in shared.objects.items():
        raw = obj.get_raw_data()
        if uid in proof:
            if candidate:
                assert streams.digest(raw) == proof[uid][0]
                tree = obj.read_typetree()
                assert tree["m_Name"] == moved[uid]["name"] and tree["m_StreamData"]["offset"] == proof[uid][2]
                assert tree["m_VertexData"]["m_VertexCount"] * 24 == proof[uid][3]
            continue
        if uid in moved:
            row = moved[uid]
            tail = streams.stream_record(streams.RESOURCE_PATH, int(row["offset"]), int(row["payloadBytes"]))
            raw = raw[: -len(tail)]
        if obj.type.name == "TextAsset":
            name = obj.peek_name()
            count = (len(name.encode()) + 7) & ~3
            (size,) = unpack_from("<I", raw, count)
            payload = raw[count + 4 : count + 4 + size]
            entry = meta["textAssets"][name]
            assert len(payload) == entry["bytes"] and streams.digest(payload) == entry["sha256"]
            assert payload == (ROOT / entry["source"]).read_bytes()
            texts[name] = streams.digest(payload)
        fixed[uid] = streams.digest(raw)
    assert texts.keys() == meta["textAssets"].keys()
    prefix = int(rows[0]["offset"])
    cursor = prefix
    for row in rows:
        uid = int(row["pathId"])
        if uid in proof and candidate:
            _, sha, offset, size = proof[uid]
        else:
            sha, size = row["payloadSHA256"], int(row["payloadBytes"])
            offset = (cursor + 15) & ~15
        assert offset == (cursor + 15) & ~15
        tail = streams.stream_record(streams.RESOURCE_PATH, offset, size)
        assert shared.objects[uid].get_raw_data().endswith(tail)
        res.Position = offset
        assert streams.digest(res.read_bytes(size)) == sha
        cursor = offset + size
    assert cursor == res.Length
    return {
        "scene": streams.hash_range(scene.reader, scene.reader.Length),
        "metadata": streams.normalized_metadata(shared),
        "texturePrefix": streams.hash_range(res, prefix),
        "unchangedStreams": len(moved) - len(proof),
        "fixed": len(fixed),
        "texts": texts,
        "fixedSHA256": streams.digest(json.dumps(fixed, sort_keys=True).encode()),
    }


def verify(src, out, meta, rows, stats, proof):
    assert digest(src / RAID) == BASE
    before = snapshot(src / RAID, rows, proof, meta, False)
    gc.collect()
    after = snapshot(out / RAID, rows, proof, meta, True)
    assert before == after, (before, after)
    write(out / "verified.json", after)
    delta = {k: "未变" for k in STATS}
    delta.update({"textAssets." + k: "未变" for k in meta["textAssets"]})
    delta.update({"packages." + k: "未变" if k != RAID else v["sha256"] for k, v in meta["packages"].items()})
    delta.update(
        baseSha256=BASE,
        displayMeshes=len(stats),
        renderTriangles=sum(x["added"] - x["removed"] for x in stats),
        renderVertices=sum(x["newVertices"] - x["oldVertices"] for x in stats),
        packageBytes=(out / RAID).stat().st_size - (src / RAID).stat().st_size,
    )
    meta.pop("vs59")
    meta.update(
        version="5.10-art",
        vs510=delta,
        stage6Notes={
            "walkable": ["与 5.10 相同。导航、状态、机制、地表、碰撞及场景记录未变。"],
            "extraction": "撤离、出生、搜刮及交互未变。保留 26 台可搜刮轿车的原乘色。",
            "code": ["沿用 5.10 的四个摘要和 267591 个导航三角形。仅显示三角形数有变化。"],
            "ingame": ["复核东南停车场的车辆、游客中心伞桌、南集市布棚，复测内存和帧时。"],
        },
    )
    write(out / "stage6.json", meta)
    print("ART_OK", delta, flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("out", type=Path, help="新的独立输出目录")
    parser.add_argument("--baseline", type=Path, default=ROOT / "Build/mw510")
    args = parser.parse_args()
    base = args.baseline
    meta = load(base / "stage6.json")
    src = Path(find_unity_project()) / "MoonwatchRaidExport"
    out = args.out.resolve()
    assert meta["version"] == "5.10" and digest(src / RAID) == meta["packages"][RAID]["sha256"] == BASE
    assert digest(EXPORT / "manifest.json") == meta["exportManifest"]
    manifest = load(EXPORT / "manifest.json")
    for group in ("SE_props", "S_props"):
        path = manifest["groups"][group]["file"]
        assert digest(EXPORT / path) == manifest["files"][path]["sha256"]
    assert streams.UnityPy.__version__ == streams.UNITYPY_VERSION
    stream = base / "stream-tool/mesh"
    assert load(stream / "proof.json")["candidate"]["sha256"] == BASE
    with (stream / "payloads.tsv").open(encoding="utf-8-sig") as f:
        rows = sorted(csv.DictReader(f, delimiter="\t"), key=lambda r: int(r["offset"]))
    assert len(rows) == load(stream / "proof.json")["relocatedObjects"]
    out.mkdir(parents=True, exist_ok=False)
    objects, expected, counts = targets(manifest)
    print("baseline", BASE, "instances", counts, flush=True)
    stats, proof = rebuild(src / RAID, out / RAID, rows, objects, expected)
    gc.collect()
    write(out / "changes.json", {"stats": stats, "proof": proof, "instances": counts})
    for key, row in meta["packages"].items():
        assert digest(src / key) == row["sha256"]
        if key != RAID:
            (out / key).parent.mkdir()
            shutil.copy2(src / key, out / key)
            assert filecmp.cmp(src / key, out / key, shallow=False)
        row.update(streams.bundle_facts(out / key))
        row["path"] = (out / key).as_posix()
    assert (out / RAID).stat().st_size <= 450000000
    for name in ("navigation.json", "trees.json"):
        shutil.copy2(src / name, out / name)
    build = load(src / "build.json")
    assert build["sha256"] == BASE
    build.update(sha256=digest(out / RAID), bytes=(out / RAID).stat().st_size, artBaseSha256=BASE)
    write(out / "build.json", build)
    (out / "review/55").mkdir(parents=True)
    verify(src, out, meta, rows, stats, proof)


if __name__ == "__main__":
    main()
