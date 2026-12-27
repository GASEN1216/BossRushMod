"""art4 第五步：把重写的网格、遮蔽和材质标记写回出击包，逐项核对其余对象没变。

只动：显示网格的顶点 / 索引 / 包围盒，材质里新增的 _Packed 标记，给了 --minimap 时再换主图底图。
  _Packed 1 = 顶点里有类别、走向、随机数、棱边坐标，颜色存平方根（不带贴图的件）
  _Packed 2 = 只有 normal.w 的天光遮蔽（带贴图的件、地表页）
  闸口落水与洞里积水换成河面那套水（形状和流向见 moonwatch_art4_water.py），渲染器改指河面的材质。
  CUTS 里的件只去掉显示：孤零零悬在黑里的一块竖板，碰撞照旧。
  LIDS 是蜗壳盖板中间的漏光缝，垫一片同色圆板。
  RETIRED 里的旧图缩成 4×4：运行时认的是名字，图本身早就换掉了。
  摊棚按碰撞转过来：长案原先摆在人能走的那一侧；只剩架子的摊位中间本来就能穿过去，案板改成躺在地上。
  模型早就没了、盒子还挡着人的碰撞盒停用，名单见 moonwatch_art4_ghost；其余碰撞一个不动。
场景层级、碰撞体、导航、文本、贴图逐项回读，和原包一致才算成。
"""
import gc
import json
import pickle
import re
import time
from pathlib import Path

import etcpak
import numpy as np
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

import moonwatch_art as art
import moonwatch_art3 as art3
import moonwatch_art4 as art4
import moonwatch_art4_water as water
import build_moonwatch_roads as roads
import moonwatch_streams as streams
from moonwatch_mesh_streams import PREFIXES

EXPORT = art4.ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
# 读条时整张换掉的旧地表页，见 MoonwatchSkin.Dress；更远的 vale_horizon 还在用
RETIRED = re.compile(r"vale_(\d_\d|rim_.+)")
# 没开的那两台机组，尾水闸板孤零零一块立在黑里：(状态路径, 世界坐标盒子下角, 上角)
CUTS = [("States/maint/U%d/Visual/D/" % n, (680.7, -8.15, z - 1.6), (681.1, -5.8, z + 1.6)) for n in (1, 2, 3) for m, z in ((1, 14.5), (2, 21.5), (3, 28.5)) if m != n]
# 早先画在驾驶室里的司机假人和座椅：大巴后来往北挪了 3.2 米，它留在原地悬在半空，司机现在是真人
CUTS.append(("States/outer.bus/bus_on/Visual/main/VIS_Vertex_One_2832", (395.1, 10.4, -195.8), (396.7, 12.0, -194.3)))
# 模型没了、盒子还在的（悬空假人的盒子、换掉的摆件剩下的切片、没开那两台机组的闸板），一起停用；名单由 moonwatch_art4_ghost 照新模型重算
GHOST = Path(__file__).with_name("moonwatch_art4_ghost.json")
# 车头朝反了的两辆车，车身掉个头：大巴往西开，运兽车的笼门在西北头、往东南开
BACKWARD = {"VIS_Prop_p008": "bus", "VIS_Prop_p007": "van"}
# 没开的两台机组，盖板中间的缝在哪（x, z）
LIDS = {"VIS_Vertex_Two_%d" % name: [(691.95, z + .03) for m, z in ((1, 14.5), (2, 21.5), (3, 28.5)) if m != n] for n, name in ((1, 2779), (2, 2788), (3, 2797))}

STALLS = [p for p in json.loads((EXPORT / "moonwatch_layout.json").read_text(encoding="utf8"))["props"] if p["k"] in ("集市摊棚", "摊位棚架")]
WOOD, FABRIC, STRAW, PLANKS = 3, 8, 9, 23


def mark(tree, value):
    rows = tree["m_SavedProperties"]["m_Floats"]
    rows = [r for r in rows if r[0] != "_Packed"] + [("_Packed", float(value))]
    tree["m_SavedProperties"]["m_Floats"] = sorted(rows, key=lambda r: r[0])


def lid(v, tri, spots):
    """蜗壳没开的机组，盖板绕到中间差半圈接不上，底下的灯从缝里漏出来：缝底下垫一片同色圆板。"""
    like = v[np.argmin(np.abs(v["pos"] - [691.3, -5.88, 11.73]).sum(1))]
    for x, z in spots:
        disc = np.repeat(like[None], 13, 0)
        turn = np.arange(12) / 12 * 2 * np.pi
        disc["pos"][0] = x, -6.1, z
        disc["pos"][1:] = np.stack([x + np.cos(turn), np.full(12, -6.1), z + np.sin(turn)], -1)
        disc["normal"] = 0, 127, 0, 127
        ring = np.arange(12)
        fan = np.stack([np.zeros(12, int), 1 + (ring + 1) % 12, 1 + ring], -1) + len(v)
        v, tri = np.concatenate([v, disc]), np.concatenate([tri, fan.astype(tri.dtype)])
    return v, tri


def pieces(v, tri):
    """每个顶点属于哪一块（按位置并点、按三角形相连）。"""
    _, spot = np.unique(np.round(v["pos"], 3), axis=0, return_inverse=True)
    spot = spot.ravel()
    a, b = spot[tri[:, [0, 1]].T.reshape(2, -1)], spot[tri[:, [1, 2]].T.reshape(2, -1)]
    n = spot.max() + 1
    links = coo_matrix((np.ones(a.size, "i1"), (a.ravel(), b.ravel())), (n, n))
    return connected_components(links, directed=False)[1][spot]


def stalls(v, tri, floor):
    """集市的摊子。碰撞里长案在里侧，新做的长案朝了外：整件转半圈，棚布收起一半，让里侧的货露出来。
    只剩架子的摊位中间本来就能走人：案板躺到地上，竹筐和席卷靠到柱脚。"""
    done, gone = 0, np.zeros(len(tri), bool)
    low, high = v["pos"].min(0) - 2, v["pos"].max(0) + 2
    for p in STALLS:
        if not (low[0] < p["x"] < high[0] and low[2] < p["z"] < high[2]):
            continue
        c, s = np.cos(np.radians(p["rot"])), np.sin(np.radians(p["rot"]))
        dx, dz = v["pos"][:, 0] - p["x"], v["pos"][:, 2] - p["z"]
        x, z = c * dx + s * dz, c * dz - s * dx
        X, Y, Z = p["w"], p["h"], p["d"]
        box = (np.abs(x) < X / 2 + .12) & (np.abs(z) < Z / 2 + .12)
        if box.sum() < 1500:
            continue
        near = np.flatnonzero(box[tri].any(1))
        used, small = np.unique(tri[near], return_inverse=True)
        group = pieces(v[used], small.reshape(-1, 3))
        out = np.unique(group[~box[used]])                         # 伸出外框的是隔壁的件，不动
        kind = (v["uv"][used, 0] // 4).astype(int) & 31
        parts = [(used[group == g], kind[group == g][0]) for g in np.setdiff1d(np.unique(group), out)]
        base = max(np.concatenate([v["pos"][k, 1] for k, _ in parts]).max() - Y * (1.0 if p["k"] == "集市摊棚" else 1.01), min(v["pos"][k, 1].min() for k, _ in parts))
        cloth = [np.sign(x[k].mean()) for k, sort in parts if sort == FABRIC and np.ptp(x[k]) > X * .3 and v["pos"][k, 1].min() > base + Y * .5]
        for k, sort in parts:
            under, top = v["pos"][k, 1].min() - base, v["pos"][k, 1].max() - base
            u, w, h = x[k], z[k], v["pos"][k, 1].astype("f8")
            if p["k"] == "集市摊棚":
                u, w = -u, -w
                if top < Y * .54 and np.abs(u).max() < X * .455:
                    w = w + .10                                    # 长案和上面的货正好落在挡住的那一条里
                elif sort == FABRIC and under > Y * .5 and np.ptp(u) > X * .05:
                    t = -Z * .5 + (w + Z * .5) * .42               # 棚布只罩后半边，沿着竹竿收
                    h, w = h + (w - t) * Y * .135 / (Z * .91), t
                v["normal"][k, 0], v["normal"][k, 2] = -np.maximum(v["normal"][k, 0], -127), -np.maximum(v["normal"][k, 2], -127)
            elif top < Y * .54:
                if sort == PLANKS:
                    h = floor(p["x"] + c * u - s * w, p["z"] + s * u + c * w) + h - base - under + .004
                elif under > Y * .3 and sort != WOOD:
                    side = np.sign(u.mean())
                    h = h - Y * .33
                    if side == cloth[0]:
                        u, w = side * X * .39 + w + Z * .12, Z * .34 + (u - side * X * .16) * .6
                    else:
                        u, w = u + side * X * .15, w + Z * .40
                elif sort in (STRAW, FABRIC) and top < .15:
                    h = base + (h - base) * .6
                elif sort == WOOD:
                    gone |= np.isin(tri, k).all(1)                 # 案板的交叉腿
                    continue
            v["pos"][k] = np.stack([p["x"] + c * u - s * w, h, p["z"] + s * u + c * w], -1)
        done += 1
    if gone.any():
        tri = tri[~gone]
        used, tri = np.unique(tri, return_inverse=True)
        v, tri = v[used], tri.reshape(-1, 3).astype("<u4")
    return v, tri, done


def rewrite(tree, vertices, tri):
    """换掉一张网格的内容；顶点格式沿用原来的（24 / 28 字节）。"""
    old = tree["m_VertexData"]
    stride = 28 if [c for c in old["m_Channels"] if c["offset"] == 20 and c["dimension"]][0]["format"] == 0 else 24
    vertices = art3.as_dtype(vertices, art3.DECK if stride == 28 else art.RECORD)
    old["m_VertexCount"] = len(vertices)
    tree["m_IndexFormat"] = int(len(vertices) > 65535)
    tree["m_IndexBuffer"] = tri.astype("<u4" if tree["m_IndexFormat"] else "<u2").tobytes()
    (sub,) = tree["m_SubMeshes"]
    sub.update(indexCount=int(tri.size), vertexCount=len(vertices))
    low, high = vertices["pos"].min(0), vertices["pos"].max(0)
    centre = (low + high) * .5
    extent = np.maximum(high - centre, centre - low)
    tree["m_LocalAABB"] = sub["localAABB"] = {"m_Center": dict(zip("xyz", centre.tolist())), "m_Extent": dict(zip("xyz", extent.tolist()))}
    return vertices


def plate(tree, picture):
    """主图底图：不透明的 BC1 加整套缩小层，缩到全图时不闪，内存也比原来带空透明通道的单层小。"""
    image = Image.open(picture).convert("RGBA")
    size = tree["m_Width"], tree["m_Height"]
    assert image.size == size, (image.size, size)
    image = image.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    data, levels = b"", max(size).bit_length()
    for level in range(levels):
        w, h = max(size[0] >> level, 1), max(size[1] >> level, 1)
        pixels = np.asarray(image if not level else image.resize((w, h), Image.LANCZOS))
        # 压缩按 4×4 一块，凑不满的边照抄最后一行一列
        pixels = np.pad(pixels, ((0, -h % 4), (0, -w % 4), (0, 0)), mode="edge")
        data += etcpak.compress_bc1(pixels.tobytes(), pixels.shape[1], pixels.shape[0])
    tree.update({"m_TextureFormat": 10, "m_MipCount": levels, "m_CompleteImageSize": len(data), "image data": data})
    tree["m_TextureSettings"]["m_FilterMode"] = 2
    return data


def estuary(pack_):
    """溪水跌进大河的那一片：跌坎和河面并在一张网格里，涨水时一个抬 0.13 米、一个抬 2 米。
    运行时按整片抬水，所以把跌坎挪给上游那片溪水，平时和洪峰两套同样分。"""
    def take(uid):
        r = pack_.meshes[uid]
        return np.array(pack_.v[r["v0"]:r["v1"]]), np.array(pack_.t[r["t0"]:r["t1"]]) - r["v0"]

    def part(v, tri, keep):
        tri = tri[keep]
        used = np.zeros(len(v), bool)
        used[tri] = True
        return v[used], (np.cumsum(used) - 1)[tri]

    def twin(uid):
        (hit,) = [u for u, (v, _) in high.items() if len(v) == len(low[uid][0]) and np.abs(v["pos"][:, [0, 2]] - low[uid][0]["pos"][:, [0, 2]]).max() < .001]
        return hit

    low, high = ({u: take(u) for u, rs in pack_.users.items() if "/States/flood/%s/" % k in rs[0]["path"]} for k in ("base", "peak"))
    (mouth,) = [u for u, (v, _) in low.items() if np.ptp(v["pos"][:, 1]) > 5]
    v, tri = low[mouth]
    fall = high[twin(mouth)][0]["pos"][:, 1] - v["pos"][:, 1] < 1
    keep = fall[tri].all(1)
    assert (keep | ~fall[tri].any(1)).all() and 0 < keep.sum() < len(tri), "跌坎和河面连着，分不开"
    edge = {tuple(q) for q in np.round(v["pos"][fall], 2).tolist()}
    (stream,) = [u for u, (w, _) in low.items() if u != mouth and np.ptp(w["pos"][:, 1]) > 1 and edge & {tuple(q) for q in np.round(w["pos"], 2).tolist()}]
    shapes = {}
    for bag, m, s in ((low, mouth, stream), (high, twin(mouth), twin(stream))):
        a, b, c = part(*bag[m], ~keep), bag[s], part(*bag[m], keep)
        if bag is high:
            a = water.surge(a[0], *c, float(np.median(a[0]["pos"][:, 1]))), a[1]
        shapes[m] = a
        shapes[s] = np.concatenate((b[0], c[0])), np.concatenate((b[1], c[1] + len(b[0])))
    print("build estuary: fall", int(keep.sum()), "river", int((~keep).sum()), "->", [pack_.meshes[u]["name"] for u in shapes], flush=True)
    return shapes


def flood(bundle, pack_, res, changed, moved, replaced):
    """闸口落水和洞里积水换成河面那套水。返回改过的场景对象（渲染器换材质）。"""
    shared, scene = bundle.files[streams.SHARED], bundle.files[streams.SCENE]
    (river,) = [k for k, m in pack_.materials.items() if m["name"] == water.RIVER]
    chute = sorted(u for u, rs in pack_.users.items() if water.CHUTE in rs[0]["path"])
    pools = sorted(u for u, rs in pack_.users.items() if water.POOL in rs[0]["path"])
    assert len(chute) == 2 and len(pools) == 6, (chute, pools)
    walls = water.walls(EXPORT)
    shapes = {}
    for uid in chute:
        shapes[uid] = water.chute()
    r = pack_.meshes[chute[0]]
    # 两张合成一张：头一张留一个压成点的三角，渲染器和层级不动
    dot = np.zeros(3, art.RECORD)
    dot["pos"], dot["normal"], dot["color"] = pack_.v["pos"][r["v0"]], (0, 127, 0, 0), 255
    shapes[chute[0]] = dot, np.arange(3).reshape(1, 3)
    for uid in pools:
        r = pack_.meshes[uid]
        v = np.array(pack_.v[r["v0"]:r["v1"]])
        shapes[uid] = water.pool(v, np.array(pack_.t[r["t0"]:r["t1"]]) - r["v0"], walls, "/high/" in pack_.users[uid][0]["path"])
    skins = set(shapes)
    shapes.update(estuary(pack_))
    for uid, (v, tri) in shapes.items():
        tree, _, _ = art3.read_mesh(shared.objects[uid], res)
        v = rewrite(tree, v, tri)
        for bag in (changed, moved, replaced):
            bag.pop(uid, None)
        if pack_.meshes[uid]["stream"]:
            changed[uid] = (tree, v.tobytes(), None)
        else:
            tree["m_VertexData"]["m_DataSize"] = v.tobytes()
            replaced[uid] = shared.objects[uid].save_typetree(tree)
    owners = {t["m_GameObject"]["m_PathID"] for t in (o.read_typetree() for o in scene.objects.values() if o.type.name == "MeshFilter") if t["m_Mesh"]["m_PathID"] in skins}
    scenes = {}
    for uid, o in scene.objects.items():
        if o.type.name != "MeshRenderer":
            continue
        t = o.read_typetree()
        if t["m_GameObject"]["m_PathID"] in owners:
            (slot,) = t["m_Materials"]
            slot["m_PathID"] = river
            t["m_CastShadows"] = 0
            scenes[uid] = o.save_typetree(t)
    assert len(scenes) == 8, len(scenes)
    print("build flood: chute", len(shapes[chute[1]][0]), "pools", len(pools), "renderers", len(scenes), flush=True)
    return scenes


def retire(scene, names):
    """挡着却看不见的碰撞盒，整件停用。"""
    off, names = {}, set(names)
    for uid, o in scene.objects.items():
        if o.type.name == "GameObject" and o.peek_name() in names:
            t = o.read_typetree()
            t["m_IsActive"] = False
            off[uid] = o.save_typetree(t)
    assert len(off) == len(names), (len(off), len(names))
    return off


def run(source, work, output=None, minimap=None):
    began = time.time()
    assert output, "--output 写到哪"
    pack_ = art4.Pack(work)
    assert streams.bundle_facts(source)["sha256"] == pack_.source["sha256"], "出击包和扫描时不是同一份"
    models = pickle.load((work / "model.pkl").open("rb"))["meshes"]
    mv, mt = np.memmap(work / "model_v.bin", art.RECORD, "r"), np.memmap(work / "model_t.bin", "<u4", "r").reshape(-1, 3)
    fresh, old = np.memmap(work / "light_new.bin", "u1", "r"), np.memmap(work / "light_old.bin", "u1", "r")
    assert len(fresh) == len(mv) and len(old) == len(pack_.v), "遮蔽和模型对不上，先跑 light"
    ghost = json.loads(GHOST.read_text(encoding="utf8"))
    assert ghost["vertices"] == len(mv), "空盒名单是旧模型的，先跑 moonwatch_art4_ghost"
    bundle = streams.load_bundle(source, True)
    shared, res = bundle.files[streams.SHARED], bundle.files[streams.RESOURCE]
    rows = art3.stream_rows(shared)
    changed, moved, replaced, packed, shaded, empty = {}, {}, {}, set(), set(), []
    count = dict(oldVertices=0, newVertices=0, oldTriangles=0, newTriangles=0)
    cut, lids, market, turned, floor = {}, 0, 0, 0, roads.Floor()
    for uid, r in pack_.meshes.items():
        mat = pack_.material(uid)
        if not mat or mat["ripple"] or mat["decal"]:
            continue
        obj = shared.objects[uid]
        if uid in models:
            m = models[uid]
            tree = obj.read_typetree()
            v, tri = np.array(mv[m["v0"]:m["v1"]]), mt[m["t0"]:m["t1"]]
            v["normal"][:, 3] = fresh[m["v0"]:m["v1"]] >> 1
            for place, low, high in CUTS:
                if place not in pack_.users[uid][0]["path"]:
                    continue
                inside = ((v["pos"] >= low) & (v["pos"] <= high)).all(1)
                gone = inside[tri].all(1)
                if gone.any():
                    cut[place] = cut.get(place, 0) + int(gone.sum())
                    tri = tri[~gone]
                    used, tri = np.unique(tri, return_inverse=True)
                    v, tri = v[used], tri.reshape(-1, 3).astype("<u4")
            if r["name"] in LIDS:
                v, tri = lid(v, tri, LIDS[r["name"]])
                lids += 1
            if len(v) and "VIS_scatter" in pack_.users[uid][0]["path"]:
                v, tri, n = stalls(v, tri, floor)
                market += n
            if not len(v):
                # 整张都并进别的件了：留一个压成点的三角，渲染器和层级不动
                empty.append(r["name"])
                v, tri = np.zeros(3, art.RECORD), np.arange(3).reshape(1, 3)
                centre = tree["m_LocalAABB"]["m_Center"]
                v["pos"] = [centre[k] for k in "xyz"]
                v["normal"] = (0, 127, 0, 127)
                v["color"] = 255
            v = rewrite(tree, v, tri)
            packed.update(x for u in pack_.users[uid] for x in u["materials"])
            count["oldTriangles"] += r["t1"] - r["t0"]
            count["newTriangles"] += len(tri)
        else:
            tree, v, _ = art3.read_mesh(obj, res)
            if r["name"] in BACKWARD:
                assert all(BACKWARD[r["name"]] in u["path"] for u in pack_.users[uid]) and np.abs(v["pos"].min(0) + v["pos"].max(0))[[0, 2]].max() < .02
                v["pos"][:, [0, 2]] *= -1
                v["normal"][:, [0, 2]] = -np.maximum(v["normal"][:, [0, 2]], -127)
                turned += 1
            v["normal"][:, 3] = old[r["v0"]:r["v1"]] >> 1
            shaded.update(x for u in pack_.users[uid] for x in u["materials"])
        count["oldVertices"] += r["v1"] - r["v0"]
        count["newVertices"] += len(v)
        if r["stream"]:
            changed[uid] = (tree, v.tobytes(), None)
        elif len(v) > 300 and r["name"].startswith(PREFIXES):
            moved[uid] = (tree, v.tobytes())                       # 长过门槛的内嵌网格也挪出去，免得内存里留两份
        else:
            tree["m_VertexData"]["m_DataSize"] = v.tobytes()
            replaced[uid] = obj.save_typetree(tree)
    assert len(cut) == 4 and lids == 3 and market == 27 and turned == 2, (cut, lids, market, turned)
    scenes = flood(bundle, pack_, res, changed, moved, replaced)
    scenes.update(retire(bundle.files[streams.SCENE], ghost["boxes"]))
    assert not packed & shaded, "同一材质既有重写的又有没重写的网格"
    for uid in packed | shaded:
        obj = shared.objects[uid]
        tree = obj.read_typetree()
        mark(tree, 1 if uid in packed else 2)
        replaced[uid] = obj.save_typetree(tree)
    # 旧地表页和图外边环：读条时整张换成表面包里的新图，这里只靠名字认页。图缩成一格，包小一百多兆，也少读一遍
    stub = etcpak.compress_bc1(bytes((96, 84, 62, 255)) * 16, 4, 4)
    pages = [k for k, o in shared.objects.items() if o.type.name == "Texture2D" and RETIRED.fullmatch(o.peek_name())]
    assert len(pages) == 37, len(pages)
    for uid in pages:
        tree = shared.objects[uid].read_typetree()
        tree.update({"m_Width": 4, "m_Height": 4, "m_TextureFormat": 10, "m_MipCount": 1, "m_CompleteImageSize": len(stub), "image data": stub})
        replaced[uid] = shared.objects[uid].save_typetree(tree)
    if minimap:
        (uid,) = [k for k, o in shared.objects.items() if o.type.name == "Texture2D" and o.peek_name() == "moonwatch_minimap"]
        obj = shared.objects[uid]
        tree = obj.read_typetree()
        plate(tree, minimap)
        replaced[uid] = obj.save_typetree(tree)
    print("build edits: streamed", len(changed), "+", len(moved), "inline", len(replaced), "empty", empty, round(time.time() - began, 1), flush=True)
    touched, inline = set(changed), set(replaced) | set(moved)
    before = art3.snapshot(source, rows, touched, inline, set(scenes))
    _, proof = art.serialize(bundle, output, rows, changed, replaced, scenes, moved)
    del bundle, shared, res, changed, moved, replaced
    gc.collect()
    after = art3.snapshot(output, rows, touched, inline, set(scenes))
    assert before == after, (before, after)
    facts = streams.bundle_facts(output)
    (output.parent / (output.name + ".json")).write_text(json.dumps(dict(source=pack_.source, bundle=facts, count=count, unchanged=after, empty=empty), ensure_ascii=False, indent=1), encoding="utf8", newline="\n")
    print("MOONWATCH_ART4_BUILD_OK", facts["sha256"][:16], facts["bytes"], count, "%.0fs" % (time.time() - began), flush=True)
