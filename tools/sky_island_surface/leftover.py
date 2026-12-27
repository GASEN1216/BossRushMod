"""岛上还有没有旧网格：打包前后各清一遍，有一件说不出理由就不许打。
写 out/leftover.json（守卫 SkyIslandSurfaceGuard 照着核）和随包走的撤旧清单 out/retired.txt（头一行是件数，运行时少一件多一件都不进岛）。

2026-12-25 的教训：撤旧清单是照“哪些件难看”一件件加的，没有反过来问“还剩哪些”，圆顶工坊整栋漏到第五趟才发现；
后来按名字反查，又漏掉五件裁过一刀、换了名字存回去的旧墙。所以现在不看名字，分四步查：
  1 岛体包里每个会画的部件（直接翻场景包，不只看导出过的那些）都要被撤旧清单认领，或在 themes.KEPT_OLD 里写明为什么留；
  2 旧场景按材质合并，一张网格混着好几样东西：拆成零件逐个问有没有新件顶上；
  3 新网格逐三角和旧网格比外形：一张里三成以上的三角原样照抄旧件，就要在 COPIED 里说明为什么；
  4 打完包（--bundle）翻观感包：不许有旧贴图、旧材质，网格不许留 CPU 副本。
换皮时还会出三种错，同样在这里拦：
  5 对错号：旧件按表换料，高、长、宽要和表里那一件对得上（bodies.audit；光看三角数和面积，五级台阶被换成过一根缆桩）；
  6 看得见的和撞得到的对不上：碰撞还是旧件的，新件不许比它缩进去或伸出来半米，不到膝盖高的木石件不许让人踩进去（solid.check），差得多的要在 solid.KNOWN 里写明理由。
  7 第 6 条按材质和名字放过了一批，另走一条路：照人的胶囊从寻路网漫水，人站得到的地方身子不许陷进看得见的东西里（sink.check）。
用法：python -X utf8 leftover.py [--look 另外量没撤的露出多少平方米] [--bundle 观感包]
"""
import hashlib
import json
import re
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import lifeparts  # noqa: E402
import sink  # noqa: E402
import solid  # noqa: E402
import themes  # noqa: E402
import view  # noqa: E402

SCENE = geo.ROOT / "Assets/arenas/sky_island_raid"
PX = 20.0
FORWARD, RIGHT = np.array([-.287, -.819, .497]) / np.linalg.norm([.287, .819, .497]), np.array([.866, 0, .5])
HIGH = np.cross(FORWARD, RIGHT)
SOFT = ("kit", "cloud", "fall", "mist", "grass", "bird", "petals", "motes", "pond", "plants", "vane")
# 照抄旧外形的新网格（名字里的岛换成 *）→ 一张里最多抄几个三角、为什么。整面旧墙、整件旧物都超得过这个数
COPIED = {
    "pond_*": (40, "水面就是水潭的形状，料子是新的水"),
    "wood_*_body": (1000, "窗棂、栏杆、檐下小撑这些一拃宽的木条：外形就是个方条，换了木纹、颜色和明暗"),
    "stone_*_body": (1000, "瓦缝和檐下背光处的暗底、墙角石：外形够用，换了石面"),
    "brass_*_body": (40, "门环、铰链这些小铁件"),
}


# ---------------------------------------------------------------- 1 岛体包里会画的部件
def renderers():
    """场景包里每个会画的部件的名字。包没变就用上次的结果。"""
    book, digest = geo.WORK / "scene.json", hashlib.sha256(SCENE.read_bytes()).hexdigest()
    if book.exists():
        old = json.loads(book.read_text(encoding="utf-8"))
        if old["sha256"] == digest:
            return old["renderers"]
    import UnityPy
    env, names, out = UnityPy.load(str(SCENE)), {}, []
    for o in env.objects:
        if o.type.name == "GameObject":
            names[o.assets_file.name, o.path_id] = o.read_typetree()["m_Name"]
    for o in env.objects:
        if o.type.name.endswith("Renderer") or o.type.name == "Terrain":
            out.append([o.type.name, names[o.assets_file.name, o.read_typetree()["m_GameObject"]["m_PathID"]]])
    book.with_suffix(".json.new").write_text(json.dumps(dict(sha256=digest, renderers=sorted(out)), ensure_ascii=False), encoding="utf-8")
    book.with_suffix(".json.new").replace(book)
    return sorted(out)


def left():
    """（会画的部件数，没撤的）。官方地图的底图是十三张 SpriteRenderer，只在地图界面里用，SkyIslandMapFog 会换成新图。"""
    gone = [re.compile(rule) for rule in themes.RETIRED]
    rows = [name for kind, name in renderers() if not (kind == "SpriteRenderer" and name.startswith("MiniMapOffset"))]
    lost = set(geo.names("VIS_")) ^ set(rows)
    assert not lost, "场景包和导出的旧网格对不上：%s" % sorted(lost)[:6]
    return len(rows), sorted({name for name in rows if not any(rule.search(name) for rule in gone)})


# ---------------------------------------------------------------- 2 合并网格里的零件
PLANTS = {"Leaf", "LeafLight", "LeafGold", "Fern", "Forest", "Blossom", "Lavender", "LilyWhite", "Flower", "Pebble", "RockDeep"}      # 草木、石头、崖外小花园的锥底：全都重做了


def keep(sid, kind, low, high, tris):
    """哪些零件还没有新件顶上。"""
    size = high - low
    up = low[:, 1] - geo.ISLANDS[sid][1]
    if kind in PLANTS:
        return np.zeros(len(tris), bool)
    if kind == "Coral":
        # 草丛里的花、树上的花走；一面旗只有一个三角的彩旗、祈愿灯的飘带由 oddments.py 重做
        loose = np.isin(tris, (12, 24, 20, 32, 28)) & (size.max(1) < .8) | (tris == 1) | (tris == 20)
        bush = (tris == 48) & (size.max(1) < 1.0) & (up < .1)
        lily = (tris == 44) & (size[:, 1] < .12)            # 旧睡莲
        return ~(loose | bush | lily)
    if kind in ("Glow", "StarGlow"):
        return ~np.isin(tris, (24, 60)) & ~((tris == 64) & (size.max(1) < .6))      # 60 三角是石灯笼、祈愿灯的旧灯罩，64 是星环当中的星
    if kind == "PearlGlow":
        return tris != 42
    if kind == "BrassLight":
        # 归航钟庭地上那颗星改成地面里的嵌铜；崖外小花园上的星环、彩旗由 oddments.py 重做
        return ~((size[:, 1] < .1) & (size[:, 0] > 20)) & (tris != 1) & ~((tris == 192) & (size[:, 0] > 5.5))
    if kind == "Ivory":
        # 水面上画的白圈走；池沿一整条由 masonry.py 重砌，飞艇的气囊由 airship.py 重做；立柱、招牌留下
        return ~((tris == 288) & (size[:, 1] < .2)) & (tris != 240) & (tris != 448)
    raise KeyError(kind)


def orphans():
    """旧混材质网格里没有新件顶上的零件：[(网格, 几件, 第一件在哪)]。"""
    out = []
    for sid in geo.ISLANDS:
        for kind in themes.MIXED + themes.KEPT + tuple(k for who, k in tuple(themes.CARVED) + tuple(themes.CHIMED) if who == sid and k not in themes.KEPT + themes.MIXED):
            name = "VIS_%s_%s" % (sid, kind)
            if name not in geo.index():
                continue
            m = geo.load(name)
            rest = np.nonzero(~lifeparts.owned(sid, kind, m))[0]      # 生活摆件以外的三角
            if not len(rest):
                continue
            part = dict(m, t=m["t"][rest])
            label, count = geo.parts(part)
            low, high, tris = geo.boxes(part, label, count)
            size = high - low
            still = keep(sid, kind, low, high, tris) if kind in themes.MIXED else np.ones(count, bool)
            if (sid, kind) in themes.CARVED:
                still &= ~themes.carved(sid, kind, tris, size.max(1))
            if (sid, kind) in themes.CHIMED:
                y0, y1 = themes.CHIMED[sid, kind]
                still &= ~((low[:, 1] > y0) & (high[:, 1] < y1))
            if (sid, kind) in themes.DROPPED:
                still &= tris != themes.DROPPED[sid, kind]
            if kind == "Brass":
                still &= ~themes.capped(tris, size) & ~themes.hooped(tris, size)
            if still.any():
                k = np.nonzero(still)[0]
                out.append((name, len(k), [int(tris[k[0]])] + ((low[k[0]] + high[k[0]]) / 2).round(1).tolist()))
    return out


# ---------------------------------------------------------------- 3 照抄旧外形的新网格
def keys(v, t):
    """每个三角一个号：三个角点（两毫米一格）的散列相加，和绕序无关。"""
    q = np.round(np.asarray(v, float) * 500).astype(np.int64).astype(np.uint64)
    h = q[:, 0] * np.uint64(0x9E3779B97F4A7C15) ^ q[:, 1] * np.uint64(0xC2B2AE3D27D4EB4F) ^ q[:, 2] * np.uint64(0x165667B19E3779F9)
    h ^= h >> np.uint64(29)
    h *= np.uint64(0xBF58476D1CE4E5B9)
    h ^= h >> np.uint64(32)
    return h[np.asarray(t).reshape(-1, 3)].sum(1)


def family(name):
    return re.sub(r"_(?:S?\d|[A-H])(?=_|$)", "_*", re.sub(r"_\d+$", "", name), count=1)


def overlap(v, t, old):
    """（几个三角和旧件一模一样, 一共几个）。old 是旧三角的号，从小到大。"""
    k = keys(v, t)
    return int((old[np.minimum(np.searchsorted(old, k), len(old) - 1)] == k).sum()), len(k)


def judge(name, same, total, least=.30):
    """None = 不算照抄；否则（照抄几个三角, 一共几个, 说不说得过去）。"""
    return None if same <= least * total else (same, total, same <= COPIED.get(family(name), (0,))[0])


def prints():
    """眼下每张网格的指纹。"""
    return {path.stem: hashlib.sha1(path.read_bytes()).hexdigest() for path in sorted((geo.OUT / "mesh").glob("*.bytes"))}


def shelf():
    """整架网格的指纹：清点过以后又动了哪张都看得出来。"""
    return hashlib.sha1("\n".join("%s %s" % row for row in prints().items()).encode()).hexdigest()


def copied():
    """[(网格, 照抄几个三角, 一共几个, 说不说得过去)]，按占比从高到低。比过的网格记着，没变就不再比。"""
    cache, made, old = geo.WORK / "copied.json", prints(), None
    known, out = json.loads(cache.read_text(encoding="utf-8")) if cache.exists() else {}, []
    for name, stamp in made.items():
        if name.split("_")[0] in ("grass", "motes", "petals", "cloud", "mist"):
            continue
        if stamp not in known:
            if old is None:
                old = np.unique(np.concatenate([keys(m["v"], m["t"]) for m in map(geo.load, geo.names("VIS_"))]))
            v, t = view.load(name)
            known[stamp] = overlap(v["p"], np.concatenate(t), old)
        row = judge(name, *known[stamp])
        if row:
            out.append((name, *row))
    cache.parent.mkdir(parents=True, exist_ok=True)
    cache.write_text(json.dumps({stamp: known[stamp] for stamp in made.values() if stamp in known}), encoding="utf-8")
    return sorted(out, key=lambda r: -r[1] / r[2])


# ---------------------------------------------------------------- 5 对号
def matched():
    """换皮时照表认了几块壳、认错几块。脚本和场景都没变就用上次的结果。"""
    import bodies
    book = geo.WORK / "matched.json"
    mark = hashlib.sha1(Path(bodies.__file__).read_bytes() + hashlib.sha256(SCENE.read_bytes()).digest()).hexdigest()
    old = json.loads(book.read_text(encoding="utf-8")) if book.exists() else {}
    if old.get("mark") != mark:
        count, wrong = bodies.audit()
        old = dict(mark=mark, count=count, wrong=wrong)
        book.write_text(json.dumps(old, ensure_ascii=False), encoding="utf-8")
    return old["count"], old["wrong"]


# ---------------------------------------------------------------- 4 打好的包
def packed(path):
    """观感包里不该有的东西。"""
    import UnityPy
    old, bad, meshes = set(), [], 0
    for o in UnityPy.load(str(SCENE)).objects:
        if o.type.name in ("Texture2D", "Material"):
            old.add((o.type.name, o.peek_name()))
    maps = re.compile(r"^sky_island_minimap")                    # 新画的地图沿用旧名字，运行时按名字换
    for o in UnityPy.load(str(path)).objects:
        kind = o.type.name
        if kind in ("Texture2D", "Material"):
            name = o.peek_name()
            if (kind, name) in old and not maps.match(name):
                bad.append("%s %s 是旧场景里的" % (kind, name))
        elif kind == "Mesh":
            meshes += 1
            if o.read_typetree()["m_IsReadable"]:
                bad.append("网格 %s 留着 CPU 副本" % o.peek_name())
    assert meshes > 1000, "包里只有 %d 张网格" % meshes
    return meshes, bad


def shown(names):
    """每件旧网格露出来多少：新件一起画上，旧的还在最前面的像素算露着。"""
    out, fresh = {}, {}
    for name in names:
        sid = name.split("_")[1]
        if sid not in fresh:
            rows = []
            for path in sorted((geo.OUT / "mesh").glob("*_%s_*.bytes" % sid)):
                if path.stem.split("_")[0] not in SOFT:
                    v, t = view.load(path.stem)
                    rows.append(v["p"].astype(float)[np.concatenate(t)])
            fresh[sid] = np.concatenate(rows) if rows else np.zeros((0, 3, 3))
        m = geo.load(name)
        tri, new = m["v"][m["t"]].astype(float), fresh[sid]
        q = tri.reshape(-1, 3)
        s = np.stack([q @ RIGHT, q @ HIGH], -1)
        low = s.min(0) - .3
        size = tuple(((s.max(0) + .3 - low) * PX).astype(int)[::-1])
        if min(size) < 1 or size[0] * size[1] > 4e7:
            continue
        reach = np.linalg.norm(q - q.mean(0), axis=1).max() + 14
        new = new[np.linalg.norm(new.mean(1) - q.mean(0), axis=1) < reach]
        deep = []
        for part in (tri, new):
            buf = np.full(size, -1e9)
            if len(part):
                geo._raster((part @ RIGHT - low[0]) * PX, (part @ HIGH - low[1]) * PX, -(part @ FORWARD), buf, 0)
            deep.append(buf)
        out[name] = round(float(((deep[0] > deep[1] + .004) & (deep[0] > -1e8)).sum() / PX ** 2), 1)
    return out


def main():
    if "--bundle" in sys.argv:
        meshes, bad = packed(sys.argv[sys.argv.index("--bundle") + 1])
        print("观感包 %d 张网格，不该有的 %d 件" % (meshes, len(bad)), *bad[:20], sep="\n  ")
        return 1 if bad else 0
    total, names = left()
    odd = [name for name in names if name not in themes.KEPT_OLD]
    ghost = [name for name in themes.KEPT_OLD if name not in names]
    area = shown(names) if "--look" in sys.argv or odd else {}
    for name in names:
        print("%-40s %s  %s" % (name, "" if name not in area else "露 %.1f ㎡" % area[name], themes.KEPT_OLD.get(name, "！没有理由")))
    lone, same = orphans(), copied()
    for row in lone:
        print("！没有新件顶上的零件", *row)
    strange = [row for row in same if not row[3]]
    for name, k, n, fair in same:
        print("%s照抄旧外形 %-24s %d / %d  %s" % ("  " if fair else "！", name, k, n, COPIED.get(family(name), (0, "没有理由"))[1]))
    print("旧网格 %d 件，还在画 %d 件，说不出理由 %d 件；没新件顶上的零件 %d 处；照抄旧外形的新网格 %d 张，说不出理由 %d 张" % (total, len(names), len(odd), len(lone), len(same), len(strange)))
    count, wrong = matched()
    print("旧屋身照表换料 %d 块，高长宽对不上 %d 块" % (count, len(wrong)), *wrong, sep="\n  ")
    found = solid.check()
    debt = [row for sid, rows in found.items() for row in solid.owed(sid, rows)]
    tally = {key: sum(len(rows[key]) for rows in found.values()) for key in ("空", "没", "矮", "草木里", "挡在后面")}
    print("碰撞对账", tally, "差得多又说不出理由 %d 处" % len(debt), *debt, sep="\n  ")
    deep = [(sid, *row) for sid, rows in sink.check().items() for row in rows if row[2] >= sink.MOST]
    print("漫水核对 人走得到、身子陷进去 %d 厘米以上的 %d 处" % (sink.MOST * 100, len(deep)), *deep, sep="\n  ")
    if odd or ghost or lone or strange or wrong or debt or deep:
        print("留用名单里已经没有的：", ghost)
        return 1
    book = dict(meshes=total, scene=hashlib.sha256(SCENE.read_bytes()).hexdigest(), drawn=[dict(name=name, why=themes.KEPT_OLD[name], shown=area.get(name)) for name in names],
                copied=sorted({family(row[0]) for row in same}), matched=dict(count=count, wrong=len(wrong)), solid=dict(tally, owed=len(debt)), sink=len(deep), shelf=shelf(), rules=hashlib.sha256("\n".join(themes.RETIRED).encode()).hexdigest())
    for name, text in (("leftover.json", json.dumps(book, ensure_ascii=False, indent=1)), ("retired.txt", "\n".join([str(total)] + themes.RETIRED))):
        fresh = geo.OUT / (name + ".new")
        fresh.write_text(text, encoding="utf-8", newline="\n")
        fresh.replace(geo.OUT / name)
    return 0


if __name__ == "__main__":
    sys.exit(main())
