"""照官方走路组件的规矩，查两件事：人踩着矮的能不能翻上高的；翻进去的地方出不出得来。

规矩（ECM2）：抬脚一次最多 0.25 米，比的是踩到的那个点；那块面不陡于 45 度就站得住，哪怕只有圆底的边沿搭着；抬起来以后一路上身子不能碰着东西；
离脚底一米以上的不挡人。竖直方向 3 厘米一层、最高算到 1.9 米；一步最多跨 0.56 米（12 帧时跑一帧的路）。往宽里算：扫不到的一定翻不上，扫得到的再到游戏里试。
  python -X utf8 climb.py [岛…]                 整座岛从寻路网出发走一遍。大岛要三百多兆内存、半分钟，一次一座
  python -X utf8 climb.py --at 岛 x z 半宽      只看一小块，四边当成走得到
列出来的：新立的盒子（blocks.json）让人多上得去的地方；和寻路网不连着、要翻过去才到得了的平地，从哪一步进去、出不出得来。
高过 1.9 米的身子没算，列出来「从 1.7 米以上翻进去」的多半是假的，拿 --shell 岛 x z 半宽 里头x 里头z 再核：不管爬不爬得上，只看人这么大的胶囊有没有缝钻得过去。
"""
import json
import sys
import time
from pathlib import Path

import numba as nb
import numpy as np
from scipy.ndimage import binary_dilation, distance_transform_edt, label, maximum_filter1d

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import solid  # noqa: E402

CELL, ROUND, STEP, LAYER = .04, .30, .25, .03                    # 格子；圆底半径；抬脚多高；竖直方向一层多厚
AROUND = np.ones((3, 3))


def walls(sid, new=True):
    """这座岛挡人的东西：旧碰撞、新盒子、岛边护栏。"""
    rows = [(r[0], np.asarray(r[1], float).reshape(-1, 3, 3)) for r in solid.gather(sid)[0]]
    return [r for r in rows if new or not r[0].startswith("新盒")] + [("护栏", np.load(geo.GEO.parent / "col.npz")["COL_Rail_Perimeter"].astype(float).reshape(-1, 3, 3))]


def field(sid, rows, crop=None):
    """每格一条 64 位的柱子：哪几层有东西、哪几层是站得住的面。"""
    x, ground, z, wide, deep = geo.ISLANDS[sid]
    if crop:
        x, z, wide, deep = crop[0], crop[1], 2 * crop[2], 2 * crop[2]
    pad = 1. if crop else 4.
    low = np.array([x - wide / 2 - pad, z - deep / 2 - pad])
    size = int((deep + 2 * pad) / CELL), int((wide + 2 * pad) / CELL)
    occ, flat, tag, names = np.zeros(size, np.uint64), np.zeros(size, np.uint64), np.zeros(size, np.int16), [""]
    for name, tri in rows:
        k = (tri[:, :, 1].max(1) > ground + .03) & (tri[:, :, 1].min(1) < ground + 64 * LAYER)
        k &= (tri[:, :, 0].max(1) > low[0]) & (tri[:, :, 0].min(1) < low[0] + size[1] * CELL) & (tri[:, :, 2].max(1) > low[1]) & (tri[:, :, 2].min(1) < low[1] + size[0] * CELL)
        tri = tri[k]
        if not len(tri):
            continue
        n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        up = np.abs(n[:, 1]) / np.maximum(np.linalg.norm(n, axis=1), 1e-9) > .7071
        names.append(name)
        for stand in (False, True):
            t = tri[up == stand]
            if not len(t):
                continue
            p = np.concatenate([solid.scatter(t, .025)[0], t.reshape(-1, 3)])
            y = p[:, 1] - ground
            c = np.floor((p[:, [2, 0]] - low[::-1]) / CELL).astype(int)
            k = (y > .02) & (y < 64 * LAYER - .001) & (c >= 0).all(1) & (c < size).all(1)
            c, bit = c[k], np.uint64(1) << np.floor(y[k] / LAYER).astype(np.uint64)
            np.bitwise_or.at(occ, (c[:, 0], c[:, 1]), bit)
            tag[c[:, 0], c[:, 1]] = len(names) - 1
            if stand:
                np.bitwise_or.at(flat, (c[:, 0], c[:, 1]), bit)
    return occ, flat, tag, names, low


@nb.njit(cache=True)
def topbit(v):
    n = -1
    for half in (32, 16, 8, 4, 2, 1):
        if v >> np.uint64(half):
            n += half
            v = v >> np.uint64(half)
    return n + 1 if v else n


@nb.njit(cache=True)
def land(occ, flat, a, b, lift, di, dj, du):
    """人抬到脚底 lift 米高、站在这一格：碰着东西返回 -1；不碰就放下来，返回脚底高、踩着的点高、那块面站不站得住。"""
    best, touch, ok = 0., 0., 1.
    for q in range(len(di)):
        v = occ[a + di[q], b + dj[q]]
        if v == 0:
            continue
        lo, hi = int(np.ceil((lift + du[q]) / LAYER)), int((lift + 1. - du[q]) / LAYER)      # 圆底到圆顶之间这几层要空着
        if lo < 64 and hi > lo:
            m = v >> np.uint64(lo)
            if hi - lo < 64:
                m = m & ((np.uint64(1) << np.uint64(hi - lo)) - np.uint64(1))
            if m:
                return -1., 0., 0.
        w = v & ((np.uint64(1) << np.uint64(min(lo, 63))) - np.uint64(1))
        if w:
            k = topbit(w)
            y = (k + 1) * LAYER - du[q]
            if y > best:
                best, touch = y, (k + 1) * LAYER
                ok = 1. if (flat[a + di[q], b + dj[q]] >> np.uint64(k)) & np.uint64(1) else 0.
    return best, touch, ok


@nb.njit(cache=True)
def spread(occ, flat, seed, near, crowd, di, dj, du, far):
    """从 seed 那些平地格出发，一步一步往外走、往上抬，直到走不动。"""
    n, m = occ.shape
    seen, high = np.zeros((n, m), np.uint64), np.zeros((n, m), np.float32)
    way, first = np.full((n, m), -1, np.int32), np.full((n, m), -1, np.int32)      # 最高那次从哪一格来；头一回落到平地是从哪个高处来
    flat_y, flat_t, flat_ok = np.zeros((n, m), np.float32), np.zeros((n, m), np.float32), np.ones((n, m), np.uint8)
    for a in range(9, n - 9):
        for b in range(9, m - 9):
            if near[a, b]:
                y, t, ok = land(occ, flat, a, b, STEP, di, dj, du)
                flat_y[a, b], flat_t[a, b], flat_ok[a, b] = y, t, ok > 0
    queue = [(0, 0, 0., 0.)]
    queue.pop()
    for a in range(9, n - 9):
        for b in range(9, m - 9):
            if seed[a, b] and 0 <= flat_y[a, b] < .05:
                seen[a, b] = np.uint64(1)
                queue.append((a, b, 0., 0.))
    ways = [(np.cos(t), np.sin(t)) for t in np.arange(16) * np.pi / 8]
    while len(queue):
        a, b, y, t = queue.pop()
        for u, v in ways:
            for s in range(1, far if crowd[a, b] else 2):                         # 半米多以内都是空地：挨着走一格就够，走得到的地方不变
                i, j = int(round(a + u * s)), int(round(b + v * s))
                if i < 9 or j < 9 or i >= n - 9 or j >= m - 9:
                    break
                if not near[i, j]:
                    yy, tt, ok = 0., 0., 1.
                elif y < .05:
                    yy, tt, ok = flat_y[i, j], flat_t[i, j], flat_ok[i, j] * 1.
                else:
                    yy, tt, ok = land(occ, flat, i, j, y + STEP, di, dj, du)
                if yy < 0:
                    break
                if ok == 0 or tt > t + STEP + .02:
                    continue
                bit = np.uint64(1) << np.uint64(int(yy / LAYER))
                if seen[i, j] & bit:
                    continue
                if yy < LAYER <= y:
                    first[i, j] = a * m + b
                seen[i, j] |= bit
                queue.append((i, j, yy, tt))
                if yy > high[i, j]:
                    high[i, j], way[i, j] = yy, a * m + b
    return seen, high, way, first


class Walk:
    """走一遍的结果：每格能站到多高、怎么上去的。"""

    def __init__(self, sid, rows, crop=None, start=None):
        self.occ, self.flat, self.tag, self.names, self.low = field(sid, rows, crop)
        k = int(ROUND / CELL)
        off = [(i, j, ROUND - np.sqrt(ROUND ** 2 - (i * i + j * j) * CELL ** 2)) for i in range(-k, k + 1) for j in range(-k, k + 1) if (i * i + j * j) * CELL ** 2 < (ROUND - .006) ** 2]
        di, dj, du = (np.array([o[q] for o in off]) for q in range(3))
        near = binary_dilation(self.occ > 0, np.hypot(*np.mgrid[-k - 1:k + 2, -k - 1:k + 2]) * CELL < ROUND + .02)
        crowd = maximum_filter1d(maximum_filter1d(near.astype(np.uint8), 31, 0), 31, 1)
        self.start = start(self.low, self.occ.shape)
        self.seen, self.high, self.way, self.first = spread(self.occ, self.flat, self.start, near, crowd, di.astype(np.int64), dj.astype(np.int64), du.astype(float), 15)
        self.level = (self.seen & np.uint64(1)) > 0                # 走得到的平地

    def at(self, a, b):
        return self.low[0] + (b + .5) * CELL, self.low[1] + (a + .5) * CELL

    def beside(self, a, b, r=7):
        ids = np.bincount(self.tag[max(0, a - r):a + r + 1, max(0, b - r):b + r + 1].ravel(), minlength=1)
        return " ".join(self.names[k] for k in np.argsort(-ids) if k and ids[k])[:90]

    def route(self, a, b, most=12):
        """从这一格沿来路往回倒，倒到平地。"""
        m = self.high.shape[1]
        for _ in range(most):
            yield "(%.2f, %.2f) 脚底 %.2f 旁边 %s" % (*self.at(a, b), self.high[a, b], self.beside(a, b))
            if self.way[a, b] < 0 or self.high[a, b] < .03:
                break
            a, b = divmod(int(self.way[a, b]), m)


def paths(sid):
    """岛上寻路网占的格子当起点。"""
    from PIL import Image, ImageDraw
    nav = json.loads((geo.ROOT / "ArtSource/SkyIsland/collision_navigation.json").read_text(encoding="utf-8"))["navigation"]
    tri = np.array(nav["vertices"], float).reshape(-1, 3)[np.array(nav["triangles"], int).reshape(-1, 3)]
    tri = tri[np.abs(tri[:, :, 1] - geo.ISLANDS[sid][1]).max(1) < .4][:, :, [0, 2]]

    def start(low, size):
        image = Image.new("1", size[::-1])
        pen = ImageDraw.Draw(image)
        for t in tri[((tri.max(1) > low) & (tri.min(1) < low + np.array(size[::-1]) * CELL)).all(1)]:
            pen.polygon([tuple((q - low) / CELL) for q in t], fill=1)
        return np.asarray(image).copy()
    return start


def rim(low, size):
    """小块的四边。"""
    return np.pad(np.zeros((size[0] - 40, size[1] - 40), bool), 20, constant_values=True)


def heaps(mask, walk, least=.01):
    """连成片的地方：最高多少、多大、最高那格。"""
    lab, _ = label(mask, AROUND)
    for i in np.argwhere(np.bincount(lab.ravel()) * CELL ** 2 >= least)[:, 0]:
        if i:
            w = np.argwhere(lab == i)
            a, b = w[np.argmax(walk.high[w[:, 0], w[:, 1]])]
            yield float(walk.high[a, b]), len(w) * CELL ** 2, a, b


def pockets(sid, rows, walk):
    """和寻路网不连着的平地。"""
    lab, _ = label(walk.level, AROUND)
    own = np.unique(lab[walk.start & walk.level])
    home = walk.level & np.isin(lab, own[own > 0])
    lab, _ = label(walk.level & ~home, AROUND)
    for i in np.argwhere(np.bincount(lab.ravel()) * CELL ** 2 > .3)[:, 0]:
        if not i:
            continue
        w = np.argwhere(lab == i)
        lo, hi = np.array(walk.at(*w.min(0))), np.array(walk.at(*w.max(0)))
        mid, half = (lo + hi) / 2, float((hi - lo).max() / 2 + 3)
        inside, outside = lab == i, home

        def part(mask):
            def start(low, size):
                a, b = np.round((low[::-1] - walk.low[::-1]) / CELL).astype(int)
                out = np.zeros(size, bool)
                cut = mask[max(0, a):a + size[0], max(0, b):b + size[1]]
                out[max(0, -a):max(0, -a) + cut.shape[0], max(0, -b):max(0, -b) + cut.shape[1]] = cut
                return out
            return start
        back = Walk(sid, rows, (*mid, half), part(inside))
        out = (back.level & part(outside)(back.low, back.level.shape)).any()
        enter = w[walk.first[w[:, 0], w[:, 1]] >= 0]
        yield len(w) * CELL ** 2, mid, out, [divmod(int(walk.first[a, b]), walk.high.shape[1]) for a, b in enter[:1]]


def report(sid, crop=None):
    began, start = time.time(), rim if crop else paths(sid)
    old = Walk(sid, walls(sid, False), crop, start)
    was, held = binary_dilation(old.high > .30, AROUND), old.high.copy()
    del old
    rows = walls(sid)
    now = Walk(sid, rows, crop, start)
    fresh = sorted(heaps((now.high > .30) & (now.high > held + .06) & ~was, now), reverse=True) + sorted(heaps((held > .30) & (now.high > held + .12), now), reverse=True)
    fresh = [r for r in fresh if r[0] > .45]
    trap = [] if crop else list(pockets(sid, rows, now))
    print("%s 走得到 %.0f 平方米；新盒子让人多上得去的 %d 处；翻过去才到得了的平地 %d 块；%.0f 秒" % (sid, now.level.sum() * CELL ** 2, len(fresh), len(trap), time.time() - began))
    for high, area, a, b in fresh:
        print("   脚底 %.2f 面积 %.2f (%.2f, %.2f) %s" % (high, area, *now.at(a, b), now.beside(a, b)))
        if crop:
            print("     ", *now.route(a, b), sep="\n      ")
    for area, mid, out, enter in trap:
        print("   平地 %.1f 平方米 中 (%.1f, %.1f)，%s" % (area, *mid, "出得来" if out else "出不来"))
        for a, b in enter:
            print("     ", *now.route(a, b), sep="\n      ")
    sys.stdout.flush()


def shell(sid, x, z, half, ix, iz, top=6., cell=.08):
    """里头 (ix, iz) 和这块地方的角上通不通：胶囊半径 0.3、高 1 米，脚底最高放到 top 米。"""
    ground, low, size = geo.ISLANDS[sid][1], np.array([x - half, z - half]), (int((top + 1.2) / cell), int(2 * half / cell), int(2 * half / cell))
    hit = np.zeros(size, bool)
    for _, tri in walls(sid):
        k = (tri[:, :, 1].max(1) > ground + .05) & (tri[:, :, 1].min(1) < ground + top + 1.2) & (tri[:, :, [0, 2]].max(1) > low).all(1) & (tri[:, :, [0, 2]].min(1) < low + 2 * half).all(1)
        if k.any():
            p = solid.scatter(tri[k], .05)[0]
            c = np.floor((p[:, [1, 2, 0]] - [ground, low[1], low[0]]) / cell).astype(int)
            c = c[(c >= 0).all(1) & (c < size).all(1) & (p[:, 1] > ground + .05)]
            hit[tuple(c.T)] = True
    room = distance_transform_edt(~hit) * cell > ROUND
    a, b = int(.3 / cell), int(.7 / cell)
    free = np.logical_and.reduce([room[h:h + size[0] - b - 1] for h in range(a, b + 1)])
    lab, _ = label(free)
    here = lab[0, int((iz - low[1]) / cell), int((ix - low[0]) / cell)]
    there = np.unique(np.concatenate([lab[0, 2], lab[0, -3], lab[0, :, 2], lab[0, :, -3]]))
    print("%s (%.1f, %.1f) 和外头 %s" % (sid, ix, iz, "通" if here and here in there else "不通：脚底到 %.0f 米高都没有缝" % top))


if __name__ == "__main__":
    args = sys.argv[1:]
    if args[:1] == ["--at"]:
        report(args[1], tuple(map(float, args[2:5])))
    elif args[:1] == ["--shell"]:
        shell(args[1], *map(float, args[2:7]))
    else:
        for island in args or sorted(geo.ISLANDS):
            report(island)
