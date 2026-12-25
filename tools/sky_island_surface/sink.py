"""人走得到的地方，身子会不会陷进看得见的东西里；会陷进去的配上贴合的矮碰撞盒。

solid.py 拿新旧两层表面比距离，要靠材质和名字放过一批，放过的里头就会漏。这里换一条路，照人的胶囊走一遍：
碰撞在离地 LOW–HIGH 米之间的切面按人的半径胀开，剩下的地方从寻路网往外漫水，漫得到的就是人站得住的；
再看站在那里身子会陷进哪些看得见的面、陷多深。不按材质、大小、名单放过，只略去本来就软的（SOFT）和比手腕还细的。
  python -X utf8 sink.py fit [岛…]    陷进去 DEEP 米以上的地方配盒子，写进 out/blocks.json（owner = sink，名字 Snug##）
  python -X utf8 sink.py [岛…]        只核对，打印还陷得进去的
盒子不碰寻路网，也不碰台阶、坡道、台面这些能走上去的地方。结果按网格指纹记在 Build/sky_surface/sink.json，打包前 leftover.py 调 check()。
"""
import hashlib
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import cv2
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, distance_transform_edt, label

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import solid  # noqa: E402
import view  # noqa: E402

CELL, BODY = .05, .30                                           # 格子；人的半径
LOW, HIGH = .25, .95                                            # 抬脚跨得过 LOW；胶囊高一米，顶是圆的
STUB, DEEP, MOST = .32, .16, .24                                # 看得见的从多高算起；陷进去多深就配盒子；多深算还欠着
# 本来就软、碰不着实的：叶片草花、水、云雾、鸟；菌子踩上去会陷下去（着色器里做的）
SOFT = {"grass", "bird", "petals", "motes", "mist", "cloud", "fall", "pond", "caps", "kit", "vane", "mural"}
BOOK = geo.WORK / "sink.json"
NAV = geo.ROOT / "ArtSource/SkyIsland/collision_navigation.json"


class Isle:
    """一座岛的俯视格子图。"""

    def __init__(self, sid):
        self.sid = sid
        x, self.ground, z, wide, deep = geo.ISLANDS[sid]
        self.low = np.array([x - wide / 2 - 10, z - deep / 2 - 10])
        self.size = (int((deep + 20) / CELL), int((wide + 20) / CELL))
        book = np.load(geo.GEO.parent / "col.npz")
        near = lambda t, reach: t[(np.abs(t[:, :, 1] - self.ground).max(1) < reach) & (np.abs(t[:, :, 0].mean(1) - x) < wide) & (np.abs(t[:, :, 2].mean(1) - z) < deep)]
        self.floor = self.fill(near(np.concatenate([book[n] for n in book.files if n.startswith("COL_Ground_")]).astype(float), .4))
        nav = json.loads(NAV.read_text(encoding="utf-8"))["navigation"]
        tris = np.array(nav["vertices"], float).reshape(-1, 3)[np.array(nav["triangles"], int).reshape(-1, 3)]
        self.seed, self.trod = self.fill(near(tris, .4)), self.fill(near(tris, 4.0))       # 地面上的寻路网；连台阶、坡道、台面在内的
        self.rail = book["COL_Rail_Perimeter"].astype(float)
        self.walls, _, fresh = solid.gather(sid)
        names = {r[0] for r in fresh}
        for path in sorted((geo.OUT / "mesh").glob("*_%s_*.bytes" % sid)):
            if path.stem not in names and path.stem.split("_")[0] not in SOFT | {"wheel"}:
                v, tris = view.load(path.stem)
                fresh.append((path.stem, v["p"].astype(float)[np.concatenate(tris)]))
        self.seen = [(n, np.asarray(t, float)) for n, t in fresh if n.split("_")[0] not in SOFT and (not n.startswith("land") or solid.ROCK.match(n))]

    def fill(self, tris):
        im = Image.new("1", self.size[::-1])
        pen = ImageDraw.Draw(im)
        for t in tris:
            pen.polygon([tuple((q[[0, 2]] - self.low) / CELL) for q in t], fill=1, outline=1)
        return np.asarray(im).copy()

    def dots(self, tri, low, high, step):
        """三角面在这段高度里的点，和它们落在哪一格。"""
        tri = np.asarray(tri, float)
        tri = tri[solid.band(tri, low, high)]
        if not len(tri):
            return np.zeros((0, 3)), np.zeros((0, 2), int)
        p = solid.scatter(tri, step)[0]
        p = p[(p[:, 1] > low) & (p[:, 1] < high)]
        c = np.floor((p[:, [2, 0]] - self.low[::-1]) / CELL).astype(int)
        k = (c >= 0).all(1) & (c < self.size).all(1)
        return p[k], c[k]

    def reach(self, fitted=True):
        """每一格离人的中心能到的最近处多远。fitted = 算不算已经配上的盒子。"""
        block = np.zeros(self.size, bool)
        for name, tri in [(r[0], r[1]) for r in self.walls] + [("", self.rail)]:
            if fitted or not name.startswith("新盒 Snug"):
                c = self.dots(tri, self.ground + LOW, self.ground + HIGH, .04)[1]
                block[c[:, 0], c[:, 1]] = True
        free = (distance_transform_edt(~block) * CELL > BODY - .02) & self.floor
        lab, _ = label(free)
        good = np.unique(lab[self.seed & free])
        return distance_transform_edt(~np.isin(lab, good[good > 0])) * CELL

    def sunk(self, reach, least):
        """陷进去的点：[(件名, 点, 格子, 陷多深)]。"""
        out = []
        for name, tri in self.seen:
            p, c = self.dots(tri, self.ground + STUB, self.ground + HIGH, .05)
            deep = BODY - reach[c[:, 0], c[:, 1]]
            if (deep > least).any():
                out.append((name, p[deep > least], c[deep > least], deep[deep > least]))
        return out


def cover(cells, depth=0):
    """一团格子拿几个斜放的长方形盖住：太空就顺着长边劈开。"""
    (cx, cy), (w, h), turn = cv2.minAreaRect(cells[:, ::-1].astype(np.float32))
    w, h = w + 1, h + 1
    if len(cells) < .52 * w * h and max(w, h) > 9 and depth < 5:
        a = np.radians(turn if w >= h else turn + 90)
        s = (cells[:, 1] - cx) * np.cos(a) + (cells[:, 0] - cy) * np.sin(a)
        if (s > 0).any() and (s <= 0).any():
            return cover(cells[s > 0], depth + 1) + cover(cells[s <= 0], depth + 1)
    return [(cx, cy, w, h, turn)]


def slight(w, h):
    """比手腕细的枝条、绳头，指头大的一个角：碰着了也看不出来。"""
    long_, thin = max(w, h) * CELL, min(w, h) * CELL
    return thin < .08 or long_ < .16 or thin * long_ < .022


def fit(sid):
    """给一座岛配盒子：盒子的行，和让着寻路网没盖全的地方（x、z、少盖了多长）。"""
    isle = Isle(sid)
    rows = isle.sunk(isle.reach(False), DEEP)
    top, hit = np.zeros(isle.size), np.zeros(isle.size, bool)
    for _, p, c, _ in rows:
        np.maximum.at(top, (c[:, 0], c[:, 1]), p[:, 1] - isle.ground)
        hit[c[:, 0], c[:, 1]] = True
    lab, count = label(binary_dilation(hit, np.ones((3, 3))), np.ones((3, 3)))
    trod = distance_transform_edt(~isle.trod) * CELL
    out, lost = [], []
    for k in range(1, count + 1):
        cells = np.argwhere((lab == k) & hit)
        for cx, cy, w, h, turn in cover(cells) if len(cells) else []:
            if slight(w, h):
                continue
            if w < h:
                w, h, turn = h, w, turn + 90
            a = np.radians(turn)
            way, side = np.array([np.cos(a), np.sin(a)]), np.array([-np.sin(a), np.cos(a)])
            u, v = np.linspace(-.5, .5, int(w) + 2) * w, np.linspace(-.5, .5, int(h) + 2) * h
            q = np.round(np.array([cx, cy]) + u[:, None, None] * way + v[None, :, None] * side).astype(int).clip(0, np.array(isle.size)[::-1] - 1)
            clear = trod[q[..., 1], q[..., 0]].min(1) >= BODY + CELL            # 梢头伸到寻路网边上的，只盖够得着的那一段
            runs, many = label(clear)
            best = max(range(1, many + 1), key=lambda i: (runs == i).sum(), default=0)
            span = u[runs == best] if best else u[:0]
            if len(span) < 3 or not clear.all():
                lost.append((round(float(isle.low[0] + cx * CELL), 1), round(float(isle.low[1] + cy * CELL), 1), round((w - (np.ptp(span) if len(span) else 0)) * CELL, 2)))
            if len(span) < 3:
                continue
            cx, cy = np.array([cx, cy]) + way * (span[0] + span[-1]) / 2
            w = float(np.ptp(span))
            at = isle.low + (np.array([cx, cy]) + .5) * CELL
            inside = np.abs((cells[:, ::-1] - [cx, cy]) @ way) <= w / 2
            tall = max(.46, float(np.percentile(top[tuple(cells[inside].T)] if inside.any() else top[tuple(cells.T)], 70)))
            out.append(dict(name="Snug%02d" % len(out), at=(at[0], isle.ground + (tall - .10) / 2, at[1]), axes=((way[0], 0, way[1]), (0, 1, 0), (side[0], 0, side[1])), size=(w * CELL, tall + .10, h * CELL)))
    return out, lost


def look(sid):
    """还陷得进去的，按件和两米的格子归堆：[[件名, 几点, 陷多深, x, y, z]]。"""
    isle, heap = Isle(sid), {}
    rows, hit = isle.sunk(isle.reach(), DEEP), np.zeros(isle.size, bool)
    for _, _, c, _ in rows:
        hit[c[:, 0], c[:, 1]] = True
    lab, count = label(binary_dilation(hit, np.ones((3, 3))), np.ones((3, 3)))
    big = np.zeros(count + 1, bool)
    for k in range(1, count + 1):
        big[k] = not all(slight(w, h) for _, _, w, h, _ in cover(np.argwhere((lab == k) & hit)))
    for name, p, c, deep in rows:
        k = big[lab[c[:, 0], c[:, 1]]]
        p, deep = p[k], deep[k]
        for cell in np.unique(np.floor(p[:, [0, 2]] / 2).astype(int), axis=0):
            k = (np.floor(p[:, [0, 2]] / 2).astype(int) == cell).all(1)
            i = np.argmax(deep[k])
            heap[(name, *cell)] = [name, int(k.sum()), round(float(deep[k][i]), 2), *[round(float(x), 2) for x in p[k][i]]]
    return sorted(heap.values(), key=lambda r: (-r[2], -r[1]))


def stamp(sid):
    return hashlib.sha1((solid.stamp(sid)).encode() + Path(__file__).read_bytes()).hexdigest()


def check(only=None):
    """每座岛还陷得进去的地方；网格没动过的用上次的。"""
    book = json.loads(BOOK.read_text(encoding="utf-8")) if BOOK.exists() else {}
    marks = {sid: stamp(sid) for sid in geo.ISLANDS if not only or sid in only}
    stale = [sid for sid, mark in marks.items() if book.get(sid, {}).get("stamp") != mark]
    if stale:
        with ProcessPoolExecutor(min(3, len(stale))) as pool:
            for sid, rows in zip(stale, pool.map(look, stale)):
                book[sid] = dict(stamp=marks[sid], rows=rows)
        fresh = BOOK.with_name("sink.json.new")
        fresh.write_text(json.dumps(book, ensure_ascii=False), encoding="utf-8")
        fresh.replace(BOOK)
    return {sid: row["rows"] for sid, row in book.items() if not only or sid in only}


if __name__ == "__main__":
    args = sys.argv[1:]
    if args[:1] == ["fit"]:
        args = args[1:] or list(geo.ISLANDS)
        with ProcessPoolExecutor(min(3, len(args))) as pool:
            for sid, (rows, lost) in zip(args, pool.map(fit, args)):
                geo.blocks("sink", sid, rows)
                print(sid, len(rows), "个盒子", *lost, flush=True)
    for sid, rows in check(set(args)).items():
        print(sid, "还陷得进去 %d 处，%.2f 米以上 %d 处" % (len(rows), MOST, sum(r[2] >= MOST for r in rows)))
        for r in rows[:14]:
            print("   %-22s %4d 点 陷 %.2f (%.1f, %.1f, %.1f)" % tuple(r))
