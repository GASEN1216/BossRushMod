"""鸣风栈道两处半身掩体的局部烘焙。只裁与退距八边形相交的旧三角形，原先共享的桥头边不动。
输入是已验过的全岛实体避让网。新网在同一个 Build 中生成，供观感包的 footholds.py 取空圈。
已出包的旧场景可用 --bundle 更新可读导航网，并逐项确认只改动这一件。
"""
import argparse
import json
from collections import defaultdict
from pathlib import Path

import shapely as sh

CENTERS = ((5, 74), (-24, 48))
RADIUS = 1.44  # 八边形内切圆 1.33 米；再扣 42 厘米给人，石头足迹半径约 90 厘米。


def bake(report):
    nav = report["navigation"]
    vertices = nav["vertices"]
    triangles, regions = nav["triangles"], nav["triangleRegions"]
    height = report["planarRegions"]["E"]
    index = {(x, z): i for i, (x, y, z) in enumerate(vertices) if y == height}
    blocked = sh.from_geojson(json.dumps(report["blockedFootprints"]["E"]))
    for center in CENTERS:
        hole = sh.set_precision(sh.Point(center).buffer(RADIUS, quad_segs=2), 1e-6)
        removed = {}
        for i, (face, region) in enumerate(zip(triangles, regions)):
            if region != "E":
                continue
            poly = sh.Polygon([(vertices[k][0], vertices[k][2]) for k in face])
            if poly.intersects(hole):
                removed[i] = poly
        whole = sh.union_all(list(removed.values()))
        if not whole.contains(hole) or blocked.intersects(hole):
            raise ValueError(f"{center} 与已有障碍相交，重新评估后才能开圈")
        cut = whole.difference(hole)
        faces = []
        for tri in sh.constrained_delaunay_triangles(cut).geoms:
            face = []
            for x, z in list(sh.orient_polygons(tri, exterior_cw=True).exterior.coords)[:3]:
                point = (round(x, 6), round(z, 6))
                if point not in index:
                    index[point] = len(vertices)
                    vertices.append([point[0], height, point[1]])
                face.append(index[point])
            faces.append(face)
        if len(faces) != len(removed) + 10:
            raise ValueError(f"{center} 局部拓扑发生额外变化")
        for i in removed:
            triangles[i] = faces.pop()
        triangles.extend(faces)
        regions.extend(["E"] * len(faces))
        blocked = blocked.union(hole)
    report["blockedFootprints"]["E"] = json.loads(sh.to_geojson(blocked))
    edges = defaultdict(list)
    for i, face in enumerate(triangles):
        for a, b in zip(face, face[1:] + face[:1]):
            edges[tuple(sorted((a, b)))].append(i)
    nav["boundaryEdges"] = [list(edge) for edge, uses in edges.items() if len(uses) == 1]
    graph = defaultdict(list)
    for uses in edges.values():
        if len(uses) > 2:
            raise ValueError("导航交叠")
        if len(uses) == 2:
            a, b = uses
            graph[a].append(b)
            graph[b].append(a)
    queue, seen = [0], {0}
    while queue:
        for adj in graph[queue.pop()]:
            if adj not in seen:
                seen.add(adj)
                queue.append(adj)
    if len(vertices) >= 4095 or len(seen) != len(triangles):
        raise ValueError("导航超预算或不连通")
    report["connectedTriangles"] = len(seen)
    print("E_COVER_PASS", len(vertices), len(seen))
    return report


def bundle_update(source, target, old, new):
    """沿用同一版场景和碰撞，只烘焙内嵌的可读导航 Mesh。读回时检查其余每件原始数据。"""
    import numpy as np
    from scipy.spatial import cKDTree
    from lastshift_streams import LAYOUTS, load, splice_member, normalized_metadata, hash_range

    layout = LAYOUTS["sky_island"]
    first = load(source, True, layout)
    shared = first.files[layout.shared]
    obj, = (o for o in shared.objects.values() if o.type.name == "Mesh" and o.peek_name() == "SkyIslandNavigation")
    tree = obj.read_typetree()
    assert tree["m_IsReadable"] and not tree["m_MeshCompression"] and not tree["m_IndexFormat"]
    assert not tree["m_BakedTriangleCollisionMesh"] and not tree["m_StreamData"]["size"]
    vertex_data = tree["m_VertexData"]
    sub, = tree["m_SubMeshes"]
    assert [(r["stream"], r["offset"], r["dimension"], r["format"]) for r in vertex_data["m_Channels"]
            if r["dimension"]] == [(0, 0, 3, 0), (0, 12, 3, 0)]
    # Unity 导入时按缓存局部性重排了索引。保留 FBX 已有顶点、法线和未改面，只替换裁开的三片。
    def mapping(meta, nav):
        v = np.frombuffer(bytes(meta["m_VertexData"]["m_DataSize"]), "<f4").reshape(-1, 6)
        t = np.frombuffer(bytes(meta["m_IndexBuffer"]), "<u2").reshape(-1, 3)
        dist, ids = cKDTree(nav["vertices"]).query(v[:, :3])
        assert dist.max() < .0001 and len(set(ids)) == len(ids) == len(nav["vertices"])
        assert len(t) == len(nav["triangles"]) and {tuple(sorted(f)) for f in ids[t]} == {tuple(sorted(f)) for f in nav["triangles"]}
        points = v[t, :3]
        assert (np.cross(points[:, 1] - points[:, 0], points[:, 2] - points[:, 0])[:, 1] > 0).all()
        return v, t, ids

    v, t, ids = mapping(tree, old)
    assert old["vertices"] == new["vertices"][:len(v)] and len(new["vertices"]) == len(v) + 16
    changed = [i for i, face in enumerate(old["triangles"]) if face != new["triangles"][i]]
    replaced = {tuple(sorted(old["triangles"][i])) for i in changed}
    keep = [tuple(sorted(f)) not in replaced for f in ids[t]]
    assert keep.count(False) == len(changed)
    extra = np.array(new["vertices"][len(v):], "<f4")
    v = np.vstack([v, np.hstack([extra, np.tile([0., 1., 0.], (len(extra), 1))])]).astype("<f4")
    add = [new["triangles"][i] for i in changed] + new["triangles"][len(t):]
    reverse = np.r_[np.argsort(ids), np.arange(len(ids), len(v))]
    t = np.vstack([t[keep], reverse[add]]).astype("<u2")
    sub["vertexCount"] = vertex_data["m_VertexCount"] = len(v)
    sub["indexCount"] = t.size
    tree["m_IndexBuffer"] = t.tobytes()
    vertex_data["m_DataSize"] = v.tobytes()
    obj.save_typetree(tree)
    first.files[layout.shared] = splice_member(shared, {obj.path_id: obj.data})
    scene = first.files[layout.scene]
    scene.reader.flags = scene.flags
    first.files[layout.scene] = scene.reader
    with target.open("xb") as file:
        file.write(first.save(packer="original"))
    second = load(target, True, layout)
    other = second.files[layout.shared]
    assert list(shared.objects) == list(other.objects) and normalized_metadata(other) == normalized_metadata(shared)
    for k in shared.objects:
        if k != obj.path_id:
            assert shared.objects[k].get_raw_data() == other.objects[k].get_raw_data()
    for k in (layout.scene, layout.resource):
        reader = second.files[k].reader if k == layout.scene else second.files[k]
        a = first.files[k]
        assert a.Length == reader.Length and hash_range(a, a.Length) == hash_range(reader, reader.Length)
    out = other.objects[obj.path_id].read_typetree()
    out_v, out_t, _ = mapping(out, new)
    assert np.array_equal(v, out_v) and np.array_equal(t, out_t)
    print("SKY_NAV_BUNDLE_PASS", len(shared.objects), "unchanged scene + resource, replaced faces", len(changed))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("--bundle", type=Path, nargs=2, metavar=("SOURCE", "TARGET"))
    args = parser.parse_args()
    before = json.loads(args.before.read_text(encoding="utf8"))
    old = json.loads(json.dumps(before["navigation"]))
    baked = bake(before)
    if args.bundle:
        if baked != json.loads(args.after.read_text(encoding="utf8")):
            raise ValueError("当前导航与重烘结果不一致")
        bundle_update(*args.bundle, old, baked["navigation"])
    else:
        with args.after.open("x", encoding="utf8") as file:
            json.dump(baked, file, separators=(",", ":"))
