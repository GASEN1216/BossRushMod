"""从作者 5.10 和巡图双端导出生成独立候选。先执行源导出、碰撞与导航脚本。"""

import csv
import filecmp
import gc
import json
import re
import shutil
import struct
import sys
from pathlib import Path

import moonwatch_art as a
import moonwatch_streams as s
import moonwatch_tour_paving as paving
import moonwatch_tour_visual as vis
import numpy as np
from moonwatch_tour_collision import HAY
from moonwatch_tour_source import BASE, TOUR, sha

ORIGINAL = BASE / "export"


def read_rows():
    proof = a.load(BASE / "proof.json")
    with (BASE / "payloads.tsv").open(encoding="utf-8-sig") as f:
        rows = sorted(csv.DictReader(f, delimiter="\t"), key=lambda r: int(r["offset"]))
    assert (
        proof["candidate"]["sha256"] == a.BASE
        and len(rows) == proof["relocatedObjects"]
    )
    return rows


def private_mesh(obj, pts, ix):
    t = obj.read_typetree()
    assert t["m_IsReadable"] and not t["m_StreamData"]["size"]
    v = t["m_VertexData"]
    assert len(v["m_DataSize"]) == 12 * v["m_VertexCount"]
    vis.set_geometry(t, pts, ix)
    v["m_DataSize"] = pts.tobytes()
    return obj.save_typetree(t)


def resync(work, shared, scene, replaced):
    meshes = {
        o.peek_name(): o for o in shared.objects.values() if o.type.name == "Mesh"
    }
    nav = a.load(work / "navigation.json")
    prev = a.load(BASE / "navigation.json")
    assert all(
        prev[k] == nav[k]
        for k in (
            "hops",
            "conditionSets",
            "groupTiles",
            "transferCheck",
            "strict",
            "isolated",
        )
    )
    assert all(
        nav["summary"][k] == v
        for k, v in prev["summary"].items()
        if k not in ("vertices", "triangles")
    )
    tiles = []
    for go, gn in zip(prev["graphs"], nav["graphs"], strict=True):
        for old, new in zip(go["tiles"], gn["tiles"], strict=True):
            if old == new:
                continue
            assert gn["id"] == "main" and (old["x"], old["z"]) == (new["x"], new["z"])
            name = f"MoonwatchNavigation_main_{new['x']}_{new['z']}"
            obj = meshes[name]
            pts = np.asarray(new["vertices"], "<f4") * 0.001
            ix = np.asarray(new["triangles"]).reshape(-1, 3)
            tri = pts[ix]
            assert (
                np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])[:, 1] > 0
            ).all()
            replaced[obj.path_id] = private_mesh(obj, pts, ix)
            tiles.append(name)
    assert len(tiles) == 3
    boxes = a.load(work / "collision_boxes.json")
    chunks = boxes["staticMesh"]["chunks"]
    detail = (work / "collision_detail.bin").read_bytes()
    prev_boxes = a.load(BASE / "collision_boxes.json")
    old_data = (BASE / "collision_detail.bin").read_bytes()
    changes = []
    for i, (c, d) in enumerate(
        zip(chunks, prev_boxes["staticMesh"]["chunks"], strict=True)
    ):
        v, n, off = c["vertices"], c["triangles"], c["offset"]
        if (
            detail[off : off + 12 * (v + n)]
            == old_data[
                d["offset"] : d["offset"] + 12 * (d["vertices"] + d["triangles"])
            ]
        ):
            continue
        pts = np.frombuffer(detail, "<f4", v * 3, off).reshape(-1, 3)[:, [0, 2, 1]]
        ix = np.frombuffer(detail, "<u4", n * 3, off + v * 12).reshape(-1, 3)[
            :, [0, 2, 1]
        ]
        obj = meshes["COL_Prop_O_Detail_" + str(i)]
        replaced[obj.path_id] = private_mesh(obj, pts, ix)
        changes.append(i)
    assert changes == [8, 13, 93, 115]
    transforms = {}
    for i, uid in zip(HAY, [81710, 95147]):
        row = boxes["Obb"][i]
        pre = prev_boxes["Obb"][i]
        assert row[3:] == pre[3:]
        obj = scene.objects[uid]
        t = obj.read_typetree()
        go = scene.objects[t["m_GameObject"]["m_PathID"]]
        assert go.peek_name() == "COL_Cover_M_" + str(i)
        assert np.allclose(
            list(t["m_LocalPosition"].values()),
            [pre[0], pre[2] + pre[5] / 2, pre[1]],
            atol=0.00002,
            rtol=0,
        )
        t["m_LocalPosition"].update(x=row[0], y=row[2] + row[5] / 2, z=row[1])
        transforms[uid] = obj.save_typetree(t)
    return transforms, tiles, changes


def encode(src, work, out, rows, meta):
    b = s.load_bundle(src / a.RAID, True)
    shared, scene = b.files[s.SHARED], b.files[s.SCENE]
    replaced = {}
    transforms, tiles, chunks = resync(work, shared, scene, replaced)
    print("geometry", tiles, chunks, flush=True)
    uv = paving.maps(a)
    painted = {}
    for uid, obj in shared.objects.items():
        if obj.type.name == "Texture2D" and obj.peek_name() in uv:
            name = obj.peek_name()
            t = obj.read_typetree()
            blocks = paving.paint(obj, t, uv[name])
            if blocks:
                replaced[uid] = obj.save_typetree(t)
                painted[name] = blocks
        if obj.type.name == "TextAsset":
            name = obj.peek_name()
            if name not in ("navigation", "states"):
                continue
            blob = (
                work
                / ("navigation.json" if name == "navigation" else "export/states.json")
            ).read_bytes()
            t = obj.read_typetree()
            assert (
                s.digest(t["m_Script"].encode()) == meta["textAssets"][name]["sha256"]
            )
            t["m_Script"] = blob.decode()
            replaced[uid] = obj.save_typetree(t)
    print("painted", painted.keys(), flush=True)
    assert "vale_2_1" in painted and len(painted) == 10
    more = vis.visuals(b, work)
    details = [r[2] for r in more.values()]
    inline = []
    for uid, (t, buf, _) in tuple(more.items()):
        if not t["m_StreamData"]["size"]:
            t["m_VertexData"]["m_DataSize"] = buf
            replaced[uid] = shared.objects[uid].save_typetree(t)
            inline.append(more.pop(uid)[2])
    objs, expected, counts = a.targets(a.load(ORIGINAL / "manifest.json"), ORIGINAL)
    source, additions = a.locate(b, rows, objs, expected)
    assert not source.keys() & more.keys()
    more.update(
        {
            uid: a.assemble(*args, np.concatenate(additions[uid]))
            for uid, args in source.items()
        }
    )
    del source, additions
    fixed = {uid: s.digest(raw) for uid, raw in replaced.items()}
    edits = {uid: s.digest(raw) for uid, raw in transforms.items()}
    stats, proof = a.serialize(b, out / a.RAID, rows, more, replaced, transforms)
    return {
        "stats": stats + inline,
        "proof": proof,
        "inline": fixed,
        "scene": edits,
        "tiles": tiles,
        "details": chunks,
        "paint": painted,
        "instances": counts,
        "tour": details,
    }


def snapshot(pack, rows, changes, meta, after):
    b = s.load_bundle(pack, True)
    shared, scene, res = (b.files[k] for k in (s.SHARED, s.SCENE, s.RESOURCE))
    fixed = {}
    edits = changes["inline"]
    proof = changes["proof"]
    info = {int(r["pathId"]): r for r in rows}
    texts = {}
    for uid, obj in shared.objects.items():
        raw = obj.get_raw_data()
        if obj.type.name == "TextAsset":
            t = obj.read_typetree()
            payload = t["m_Script"].encode()
            name = t["m_Name"]
            row = meta["textAssets"][name]
            assert (
                payload == (a.ROOT / row["source"]).read_bytes()
                and s.digest(payload) == row["sha256"]
            )
            texts[name] = s.digest(payload)
        if uid in edits or uid in proof:
            if after:
                assert s.digest(raw) == (edits[uid] if uid in edits else proof[uid][0])
            continue
        if uid in info:
            row = info[uid]
            raw = raw[
                : -len(
                    s.stream_record(
                        s.RESOURCE_PATH, int(row["offset"]), int(row["payloadBytes"])
                    )
                )
            ]
        fixed[uid] = s.digest(raw)
    assert texts.keys() == meta["textAssets"].keys()
    scene_proof = {}
    for uid, obj in scene.objects.items():
        if uid in changes["scene"]:
            if after:
                assert s.digest(obj.get_raw_data()) == changes["scene"][uid]
            continue
        scene_proof[uid] = s.digest(obj.get_raw_data())
    prefix = int(rows[0]["offset"])
    cursor = prefix
    for row in rows:
        uid = int(row["pathId"])
        offset = (cursor + 15) & ~15
        sha, size = row["payloadSHA256"], int(row["payloadBytes"])
        if after and uid in proof:
            _, sha, start, size = proof[uid]
            assert start == offset
        res.Position = offset
        assert (
            shared.objects[uid]
            .get_raw_data()
            .endswith(s.stream_record(s.RESOURCE_PATH, offset, size))
        )
        assert s.digest(res.read_bytes(size)) == sha
        cursor = offset + size
    assert res.Length == cursor
    return {
        "metadata": s.normalized_metadata(shared),
        "sceneMetadata": s.normalized_metadata(scene),
        "sceneFixed": s.digest(json.dumps(scene_proof, sort_keys=True).encode()),
        "sceneObjects": len(scene_proof),
        "sharedFixed": s.digest(json.dumps(fixed, sort_keys=True).encode()),
        "sharedObjects": len(fixed),
        "prefix": s.hash_range(res, prefix),
        "streams": len(rows) - len(proof),
    }, texts


def tree_index(src, work, out):
    """重新关联同一组状态实体。导出节点序号顺延，逐 GLB 对比二进制及除序号以外的节点数据。"""

    def normalized(path):
        blob = path.read_bytes()
        end = 20 + struct.unpack_from("<I", blob, 12)[0]
        tree = json.loads(blob[20:end])
        for n in tree["nodes"]:
            n["name"] = re.sub(r"^M\d+$", "M", n["name"])
            extra = n["extras"]
            extra["label"] = re.sub(r"^M\d+$", "M", extra["label"])
            extra["path"] = re.sub(r"/M\d+$", "/M", extra["path"])
        return tree, blob[end:]

    def states(root):
        t = a.load(root / "states.json")
        t.pop("baseSha256")
        rows = t["movers"] + [r for g in t["groups"] for r in g["states"]]
        hashes = {}
        for row in rows:
            assert row.pop("geometrySha256") == a.digest(root / row["file"])
            hashes[row["path"]] = row.pop("sha256")
        return t, hashes

    old, previous = states(ORIGINAL)
    new, current = states(work / "export")
    assert old == new
    for file in ORIGINAL.glob("tree_*.glb"):
        assert normalized(file) == normalized(work / "export" / file.name), file
    report = a.load(src / "trees.json")
    assert len(report) == len(previous) == len(current)
    for row in report:
        assert row["sha256"] == previous[row["path"]]
        row["sha256"] = current[row["path"]]
    a.write(out / "trees.json", report)


def main(work, out):
    expected = a.load(TOUR / "stage6.json")
    for name in (
        "export/manifest.json",
        "collision_boxes.json",
        "collision_detail.bin",
        "navigation.json",
    ):
        if sha(work / name) != sha(TOUR / name):
            raise ValueError(f"候选输入与归档不同，文件 {name}")
    meta = a.load(BASE / "stage6.json")
    src = Path(a.find_unity_project()) / "MoonwatchRaidExport"
    assert a.digest(src / a.RAID) == meta["packages"][a.RAID]["sha256"] == a.BASE
    assert a.digest(ORIGINAL / "manifest.json") == meta["exportManifest"]
    assert s.UnityPy.__version__ == s.UNITYPY_VERSION
    rows = read_rows()
    out.mkdir(parents=True)
    tree_index(src, work, out)
    changes = encode(src, work, out, rows, meta)
    a.write(out / "changes.json", changes)
    gc.collect()
    before, _ = snapshot(src / a.RAID, rows, changes, meta, False)
    gc.collect()
    for name, row in meta["packages"].items():
        assert a.digest(src / name) == row["sha256"]
        if name != a.RAID:
            (out / name).parent.mkdir()
            shutil.copy2(src / name, out / name)
            assert filecmp.cmp(src / name, out / name, shallow=False)
        row.update(s.bundle_facts(out / name))
        row["path"] = (out / name).as_posix()
    assert meta["packages"][a.RAID]["bytes"] <= 450000000
    for key, row in meta["packages"].items():
        if row["sha256"] != expected["packages"][key]["sha256"]:
            raise ValueError(f"重放包与验收版本不同，包名 {key}")
    for name, ref in expected["textAssets"].items():
        source = a.ROOT / ref["source"]
        candidate = work / source.relative_to(TOUR)
        if sha(candidate) != ref["sha256"] or not filecmp.cmp(
            source, candidate, shallow=False
        ):
            raise ValueError(f"文本输入与验收版本不同，资源 {name}")
        if name in ("navigation", "states"):
            shutil.copy2(candidate, out / candidate.name)
    meta["textAssets"] = expected["textAssets"]
    after, texts = snapshot(out / a.RAID, rows, changes, meta, True)
    assert before == after
    a.write(out / "verified.json", dict(texts=texts, **after))
    nav = a.load(work / "navigation.json")
    build = a.load(src / "build.json")
    assert build["sha256"] == a.BASE
    build.update(
        sha256=a.digest(out / a.RAID),
        bytes=(out / a.RAID).stat().st_size,
        artBaseSha256=a.BASE,
    )
    build["navigation"].update(
        sha256=texts["navigation"], triangles=nav["summary"]["triangles"]
    )
    build["collision"]["detailFaces"] = a.load(work / "collision_boxes.json")["stats"][
        "meshTriangles"
    ]
    build["inheritedChecks"] = (
        "5.10 Unity build. Read verified.json and HANDOFF.md for candidate checks."
    )
    a.write(out / "build.json", build)
    (out / "review/55").mkdir(parents=True)
    handoff(work, out, meta, changes, nav)


def handoff(work, out, meta, changes, nav):
    base = a.load(BASE / "stage6.json")
    meta.pop("vs59")
    meta.update(
        version="5.10-art-tour",
        exportManifest=a.digest(work / "export/manifest.json"),
        triangles=nav["summary"]["triangles"],
    )
    diff = {k: meta[k] if meta[k] != base[k] else "未变" for k in a.STATS}
    for key in ("packages", "textAssets"):
        for name, v in meta[key].items():
            diff[key + "." + name] = (
                "未变" if v["sha256"] == base[key][name]["sha256"] else v["sha256"]
            )
    diff.update(
        baseSha256=a.BASE,
        baseManifest=base["exportManifest"],
        packageBytes=meta["packages"][a.RAID]["bytes"]
        - base["packages"][a.RAID]["bytes"],
        renderTriangles=sum(r["added"] - r["removed"] for r in changes["stats"]),
        renderVertices=sum(
            r["newVertices"] - r["oldVertices"] for r in changes["stats"]
        ),
        changedTiles=changes["tiles"],
        changedCollisionChunks=changes["details"],
        coverTransforms=list(HAY),
        textures=list(changes["paint"]),
        inheritedArt=changes["instances"],
    )
    meta.update(
        vs510=diff,
        stage6Notes={
            "walkable": [
                "厂西桥补上两端护栏、下横杆和两侧桥台。两处草垛各向东移 0.50 米，重算贴地、碰撞与导航。",
                "原型主层 286 格变化，只重算出 3 个不同的主图分块。8 个出生点的默认与压力可达性统计不变。",
            ],
            "extraction": "保留 5.10 的出生、撤离、搜刮和交互。S1 不改。",
            "code": [
                "两支 ReviewedNavigation、ReviewedStates 及测试守卫使用本清单的值。三角数 267591 → 267601。机制与留印不变。",
                "状态差异仅为导出几何和关联摘要，条件、状态实体和可动件逻辑均与 5.10 相同。",
            ],
            "ingame": [
                "复查桥头两向和侧栏、坝区东端沟岸、东街石铺、83 和 278 的贴边通行及七处界外田地。",
                "保留 5.10 的漫水桥、西沟口洪峰及尾水栈道验收，另做内存和帧时配对复测。",
            ],
        },
    )
    a.write(out / "stage6.json", meta)
    print("TOUR_OK", diff)


if __name__ == "__main__":
    main(*(Path(p).resolve() for p in sys.argv[1:]))
