"""望月川第三批美术：列出 tour2 出击包场景里每个 MeshFilter 的路径、网格与材质，写成 pickle。

cull、shade、terrain、water、topdown 各阶段按它找网格所在的物体与材质。只读包。
用法：python -B -X utf8 tools/moonwatch_art3_scenemap.py <tour2 出击包> <输出 scenemap.pkl>
"""

import pickle
import sys
from pathlib import Path

import moonwatch_streams as streams

TOUR2 = "405853f55adaa1ff2537a7be51f26f17267db44454d5f74de4184859d2643184"


def scene_rows(bundle):
    shared, scene = bundle.files[streams.SHARED], bundle.files[streams.SCENE]
    transforms, objects, filters, renderers = {}, {}, {}, {}
    for uid, o in scene.objects.items():
        name = o.type.name
        if name == "Transform":
            t = o.read_typetree()
            transforms[uid] = (t["m_GameObject"]["m_PathID"], t["m_Father"]["m_PathID"])
        elif name == "GameObject":
            t = o.read_typetree()
            objects[uid] = (t["m_Name"], t["m_IsActive"])
        elif name == "MeshFilter":
            t = o.read_typetree()
            filters[t["m_GameObject"]["m_PathID"]] = (t["m_Mesh"]["m_FileID"], t["m_Mesh"]["m_PathID"])
        elif name == "MeshRenderer":
            t = o.read_typetree()
            renderers[t["m_GameObject"]["m_PathID"]] = ([(m["m_FileID"], m["m_PathID"]) for m in t["m_Materials"]],
                                                        t["m_Enabled"])
    go_transform = {g: u for u, (g, _) in transforms.items()}

    def path(g):
        parts = []
        while g:
            parts.append(objects[g][0])
            parent = transforms[go_transform[g]][1]
            g = transforms[parent][0] if parent else 0
        return "/".join(reversed(parts))

    materials = {uid: o.peek_name() for uid, o in shared.objects.items() if o.type.name == "Material"}
    meshes = {uid: o.peek_name() for uid, o in shared.objects.items() if o.type.name == "Mesh"}
    rows = []
    for g, (fid, mid) in filters.items():
        mats, enabled = renderers.get(g, ([], None))
        rows.append(dict(go=g, path=path(g), active=objects[g][1], mesh=mid, meshName=meshes.get(mid), fid=fid,
                         mats=[materials.get(m[1], m) for m in mats], enabled=enabled))
    return rows


def main():
    src, out = Path(sys.argv[1]), Path(sys.argv[2])
    assert streams.bundle_facts(src)["sha256"] == TOUR2
    rows = scene_rows(streams.load_bundle(src, True))
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_bytes(pickle.dumps(rows))
    print("SCENEMAP_OK", len(rows))


if __name__ == "__main__":
    main()
