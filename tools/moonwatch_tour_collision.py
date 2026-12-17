"""巡图修订。保留 5.10 的盒编号，把桥上新增的静态实体并入同区实心网格。"""

import sys
from pathlib import Path

import moonwatch_art as art
import moonwatch_geometry as geometry
from moonwatch_tour_source import BASE, TOUR, sha

BRIDGE = (36, 37, 38, 42, 43, 44, 46, 47, 48, 52, 53, 54, 58, 59, 60, 61, 63, 64)
HAY = (26489, 34661)


def run(work):
    src = work / "export"
    if (
        work.resolve() in (BASE, TOUR, TOUR.parent)
        or (work / "collision_boxes.json").exists()
        or (work / "collision_detail.bin").exists()
    ):
        raise FileExistsError("请使用只含新导出的独立重放目录")
    if sha(src / "manifest.json") != sha(TOUR / "export/manifest.json"):
        raise ValueError("碰撞重放只接受已验收的巡图版导出")
    raw = work / "raw"
    raw.mkdir()
    geometry.audit_collision(
        src,
        raw,
        art.load(src / "moonwatch_layout.json"),
        art.load(src / "manifest.json"),
    )
    baseline = art.load(BASE / "collision_boxes.json")
    c = art.load(raw / "collision_boxes.json")
    solids = art.load(src / "solids.json")["data"]
    old = art.load(BASE / "export/solids.json")["data"]
    original = [r for i, r in enumerate(solids) if i not in BRIDGE]
    assert len(original) == len(old)
    delta = [(x, y) for x, y in zip(old, original) if x != y]
    assert len(delta) == 12
    for x, y in delta:
        assert (
            x[12] in (2367, 5076)
            and x[3:] == y[3:]
            and abs(y[0] - x[0] - 0.5) < 1e-6
            and y[1] == x[1]
        )
    mesh = c["staticMesh"]
    parts = mesh["chunks"]
    extra = [
        i for i, ids in enumerate(c["ObbSources"]) if len(ids) == 1 and ids[0] in BRIDGE
    ]
    assert len(extra) == 10
    for i in reversed(extra):
        idx = c["ObbSources"].pop(i)
        row = c["Obb"].pop(i)
        assert row == solids[idx[0]] and row[10:12] == [3, 3] and row[8] == 0
        (part,) = (
            p
            for p in parts
            if p["zone"] == "CORE" and p["x"] == int(row[0] // 48) and p["z"] == 2
        )
        part["sources"].append(idx)
    assert len(c["Obb"]) == len(baseline["Obb"])
    for i, (a, b) in enumerate(zip(baseline["Obb"], c["Obb"])):
        if i not in HAY:
            assert (
                a[:12] == b[:12]
                and a[13:] == b[13:]
                and (a[12] == b[12] or b[14] != "main")
            ), i
    before = (BASE / "collision_detail.bin").read_bytes()
    changes = []
    with (work / mesh["file"]).open("wb") as f:
        for i, p in enumerate(parts):
            points, tri = geometry.detail_batch(
                [geometry.rebuild_shell(solids, ids) for ids in p["sources"]]
            )
            p.update(offset=f.tell(), vertices=len(points), triangles=len(tri))
            data = points.tobytes() + tri.tobytes()
            oldpart = baseline["staticMesh"]["chunks"][i]
            start = oldpart["offset"]
            if (
                before[
                    start : start + 12 * (oldpart["vertices"] + oldpart["triangles"])
                ]
                != data
            ):
                changes.append(i)
            f.write(data)
    assert changes == [8, 13, 93, 115], changes
    mesh.update(sha256=art.digest(work / mesh["file"]))
    stats = c["stats"]
    stats.update(
        boxes=len(c["Obb"]),
        meshVertices=sum(p["vertices"] for p in parts),
        meshTriangles=sum(p["triangles"] for p in parts),
        meshShells=sum(len(p["sources"]) for p in parts),
    )
    counts = stats["groups"]["CORE/structure"]
    counts[0] -= len(extra)
    counts[2] += len(extra)
    geometry.write(work / "collision_boxes.json", c)
    for name in ("collision_boxes.json", "collision_detail.bin"):
        if sha(work / name) != sha(TOUR / name):
            raise ValueError(f"重放碰撞与验收版本不符，文件 {name}")
    print("COLLISION_OK", changes, stats["addedCells"], stats["leaks"])


if __name__ == "__main__":
    run(Path(sys.argv[1]))
