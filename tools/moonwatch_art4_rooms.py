"""望月川第四批美术：副图墙上的管线、壁灯和墙脚的盖板沟。

副图远侧的墙从地面到墙顶一片光，是全图最像搭积木的地方。这里沿看得见的墙面取离地一定高度的等高线，
按场所扫出水管、线槽、挂缆，灯表里靠墙的灯补上搪瓷罩；墙脚铺一条钢格盖板沟。
管线都在人头以上、只挂在镜头看得见的墙上，不用碰撞；盖板高出地面一厘米，踩上去不影响走路。

survey() 由 moonwatch_art4_model.prepare 调用，返回 [(归哪张网格, 造型, 随机数, 走向)]。
"""
import re
from pathlib import Path

import numba as nb
import numpy as np
from scipy.spatial import cKDTree

import moonwatch_art4_nature as nature
import moonwatch_art4_shapes as S

ROOT = Path(__file__).resolve().parents[1]
CELL, WEST, SOUTH = .25, 500.0, -250.0
SIGHT = np.array([.287, -.497]) / .574                   # 镜头在东南上方：法线朝这边的墙才看得见
UP = np.array([0., 1., 0.])

# 场所：范围、墙上走什么（离地高度从低到高）、墙脚有没有沟
ROOMS = {
    "tunnel": dict(box=(518, -242, 684, -142), runs=(("cable", 2.05, 3), ("duct", 2.70, .19)), gutter=False),
    "G": dict(box=(518, -2, 554, 40), runs=(("pipe", 2.35, .075, "8a4334", 3.2), ("tray", 2.95)), gutter=True),
    "T": dict(box=(598, -2, 634, 42), runs=(("pipe", 2.12, .055, "6d5440", 2.6), ("pipe", 2.42, .095, "4a6a5c", 3.0)), gutter=True),
    "D": dict(box=(678, -6, 717, 44), runs=(("pipe", 1.98, .085, "6b5140", 2.8),), gutter=True),
    "air_raid": dict(box=(1098, -2, 1192, 62), runs=(("pipe", 1.95, .035, "5e6260", 1.9), ("cable", 2.10, 1)), gutter=True),
    "archive": dict(box=(1238, -2, 1312, 52), runs=(("pipe", 2.38, .032, "7d7f78", 1.8), ("pipe", 2.50, .032, "7d7f78", 1.8)), gutter=False),
    "conveyor": dict(box=(1448, -2, 1552, 42), runs=(("pipe", 1.86, .05, "6e4f3a", 2.6), ("cable", 2.15, 2)), gutter=False),
    "soundstage": dict(box=(1618, -2, 1682, 42), runs=(("tray", 2.42),), gutter=False),
}


def linear(code):
    c = np.array([int(code[i:i + 2], 16) for i in (0, 2, 4)]) / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


# ---------------------------------------------------------------- 地面高度
@nb.njit(cache=True)
def lay(p, height, cell, west, south):
    """每格地面的高度：三角压到的格子按平面取高，叠着的取高的那层。"""
    for t in range(p.shape[0]):
        x, z, y = (p[t, :, 0] - west) / cell, (p[t, :, 2] - south) / cell, p[t, :, 1]
        area = (x[1] - x[0]) * (z[2] - z[0]) - (x[2] - x[0]) * (z[1] - z[0])
        if abs(area) < 1e-9:
            continue
        for i in range(max(int(x.min() - .5), 0), min(int(x.max() + .5) + 1, height.shape[0])):
            for j in range(max(int(z.min() - .5), 0), min(int(z.max() + .5) + 1, height.shape[1])):
                u, v = i + .5, j + .5
                a = ((x[1] - u) * (z[2] - v) - (x[2] - u) * (z[1] - v)) / area
                b = ((x[2] - u) * (z[0] - v) - (x[0] - u) * (z[2] - v)) / area
                if min(a, b, 1 - a - b) >= -.02:
                    h = a * y[0] + b * y[1] + (1 - a - b) * y[2]
                    if not height[i, j] >= h:
                        height[i, j] = h


def floor_at(height, x, z):
    i, j = np.floor((x - WEST) / CELL).astype(int), np.floor((z - SOUTH) / CELL).astype(int)
    ok = (i >= 0) & (j >= 0) & (i < height.shape[0]) & (j < height.shape[1])
    out = np.full(np.shape(x), np.nan)
    out[ok] = height[i[ok], j[ok]]
    return out


# ---------------------------------------------------------------- 等高线
def contour(p, n, floor, level, uid):
    """墙面与「离地 level 米」这一层的交线。返回起点、终点、法线、网格号；沿 up × n 走，房间在左手边。"""
    f = p[:, :, 1] - floor[:, None] - level
    rows = []
    for a, b, c in ((0, 1, 2), (1, 2, 0), (2, 0, 1)):                      # 顶点 a 独自在一侧
        k = (f[:, a] > 0) & (f[:, b] <= 0) & (f[:, c] <= 0) | (f[:, a] <= 0) & (f[:, b] > 0) & (f[:, c] > 0)
        if k.any():
            q, g = p[k], f[k]
            s = (g[:, a] / (g[:, a] - g[:, b]))[:, None]
            t = (g[:, a] / (g[:, a] - g[:, c]))[:, None]
            rows.append((q[:, a] + (q[:, b] - q[:, a]) * s, q[:, a] + (q[:, c] - q[:, a]) * t, n[k], uid[k]))
    if not rows:
        return None
    a, b, n, uid = (np.concatenate(r) for r in zip(*rows))
    along = np.cross(UP, n)
    turn = ((b - a) * along).sum(1) < 0
    a, b = np.where(turn[:, None], b, a), np.where(turn[:, None], a, b)
    long_ = np.linalg.norm(b - a, axis=1) > .01
    a, b, n, uid = a[long_], b[long_], n[long_], uid[long_]
    _, once = np.unique(np.round(np.concatenate([a, b], 1) * 50).astype("i8"), axis=0, return_index=True)
    return a[once], b[once], n[once], uid[once]


def chain(a, b, n, uid, reach=.12):
    """首尾相接的线段串成折线。返回 [(点, 每段法线, 网格号)]。"""
    if not len(a):
        return []
    tree = cKDTree(a)
    after = np.full(len(a), -1)
    way = (b - a) / np.maximum(np.linalg.norm(b - a, axis=1, keepdims=True), 1e-9)
    taken = np.zeros(len(a), bool)
    for i in np.argsort(-np.linalg.norm(b - a, axis=1)):
        best, score = -1, -.4
        for j in tree.query_ball_point(b[i], reach):
            if j != i and not taken[j] and way[i] @ way[j] > score:
                best, score = j, way[i] @ way[j]
        if best >= 0:
            after[i], taken[best] = best, True
    seen, lines = np.zeros(len(a), bool), []
    for start in list(np.nonzero(~taken)[0]) + list(range(len(a))):
        if seen[start]:
            continue
        points, normals, k = [a[start]], [], start
        while k >= 0 and not seen[k]:
            seen[k] = True
            points.append(b[k])
            normals.append(n[k])
            k = after[k]
        lines.append((np.array(points), np.array(normals), int(uid[start])))
    return [tidy(*line) for line in lines]


def tidy(points, normals, uid):
    """并掉太短的和一条直线上的段。"""
    keep, faces = [0], []
    for k in range(1, len(points)):
        here = normals[k - 1]
        if faces and here @ faces[-1] > .9994 and k > 1:
            keep[-1] = k
        elif np.linalg.norm(points[k] - points[keep[-1]]) < .06 and faces:
            keep[-1] = k
        else:
            keep.append(k)
            faces.append(here)
    return points[keep], np.array(faces), uid


def split(points, normals, step):
    """按 step 加密，长直段中间也有顶点：明暗、锈迹才有地方落。返回点、每点的斜接向量、走过的长度。"""
    rows, mitre = [], []
    for k in range(len(normals)):
        a, b = points[k], points[k + 1]
        n = max(int(np.ceil(np.linalg.norm(b - a) / step)), 1)
        before = normals[k - 1] if k else normals[k]
        rows.append(a)
        dot = before @ normals[k]
        mitre.append((before + normals[k]) / (1 + dot) if dot > -.5 else normals[k])
        for t in range(1, n):
            rows.append(a + (b - a) * t / n)
            mitre.append(normals[k])
    rows.append(points[-1])
    mitre.append(normals[-1])
    rows = np.array(rows)
    return rows, np.array(mitre), np.concatenate([[0], np.cumsum(np.linalg.norm(np.diff(rows, axis=0), axis=1))])


# ---------------------------------------------------------------- 造型
def sweep(at, mitre, profile, smooth, tint, cls, close=True):
    """沿折线扫一个截面。profile (m,2)：离墙多远、比线高多少，逆时针（从走的方向看，墙在右手）。"""
    m, k = len(profile), len(at)
    ring = at[:, None] + mitre[:, None] * profile[None, :, :1] + UP * profile[None, :, 1:]
    edge = np.roll(profile, -1, 0) - profile
    face = np.stack([edge[:, 1], -edge[:, 0]], -1) / np.maximum(np.linalg.norm(edge, axis=1), 1e-9)[:, None]
    flat = S.unit(mitre)
    tint = np.broadcast_to(np.asarray(tint, "f8"), (k, 3)) if np.ndim(tint) == 1 else np.asarray(tint)
    pos, normal, colour, tri = [], [], [], []
    base = 0
    if smooth:
        out = S.unit(face + np.roll(face, 1, 0))
        pos.append(ring.reshape(-1, 3))
        normal.append((flat[:, None] * out[None, :, :1] + UP * out[None, :, 1:]).reshape(-1, 3))
        colour.append(np.repeat(tint, m, 0))
        i, j = np.meshgrid(np.arange(k - 1), np.arange(m), indexing="ij")
        a, b = (i * m + j).ravel(), (i * m + (j + 1) % m).ravel()
        tri.append(np.concatenate([np.stack([a, b, a + m], 1), np.stack([b, b + m, a + m], 1)]))
        base = k * m
    else:
        for j in range(m):
            pos.append(ring[:, [j, (j + 1) % m]].reshape(-1, 3))
            normal.append(np.repeat(flat * face[j, 0] + UP * face[j, 1], 2, 0))
            colour.append(np.repeat(tint, 2, 0))
            a = base + np.arange(k - 1) * 2
            tri.append(np.concatenate([np.stack([a, a + 1, a + 2], 1), np.stack([a + 1, a + 3, a + 2], 1)]))
            base += k * 2
    if close:
        for e, sign in ((0, -1), (k - 1, 1)):
            forward = np.cross(UP, flat[e]) * sign
            pos.append(ring[e])
            normal.append(np.repeat(forward[None], m, 0))
            colour.append(np.repeat(tint[e][None] * .8, m, 0))
            fan = np.stack([np.zeros(m - 2, int), np.arange(1, m - 1), np.arange(2, m)], 1) + base
            tri.append(fan)
            base += m
    pos, normal, tri = np.concatenate(pos), np.concatenate(normal), np.concatenate(tri)
    return S.shape(pos, normal, np.concatenate(colour), S.outward(pos, tri, normal), cls)


def round_(r, sides, out, up):
    a = np.arange(sides) / sides * 2 * np.pi
    return np.stack([out + r * np.cos(a), up + r * np.sin(a)], -1)


def square(x0, x1, y0, y1):
    return np.array([[x0, y0], [x1, y0], [x1, y1], [x0, y1]], "f8")


def block(at, n, x0, x1, y0, y1, half, tint, cls=S.METAL):
    """贴墙的小方块：离墙 x0–x1，高 y0–y1，沿墙宽 2 * half。"""
    along = np.cross(UP, n)
    ends = np.array([at - along * half, at + along * half])
    return sweep(ends, np.array([n, n]), square(x0, x1, y0, y1), False, np.asarray(tint, "f8"), cls)


def aged(at, colour, seed, rust="5b3b28", much=.55):
    """旧漆：一段深一段浅，几处锈穿。"""
    wave = nature.hash01(np.floor(at[:, 0] / 1.3), np.floor(at[:, 2] / 1.3), seed)
    speck = nature.hash01(at[:, 0] * 3.1, at[:, 2] * 2.7, seed + 1)
    mix = np.clip((wave - .55) / .3, 0, 1)[:, None] * much
    return (linear(colour) * (1 - mix) + linear(rust) * mix) * (.80 + .34 * speck)[:, None]


def pipe(line, r, colour, every, seed):
    at, mitre, far = split(line[0], line[1], .9)
    out = r + .055
    parts = [sweep(at, mitre, round_(r, 8, out, 0), True, aged(at, colour, seed), S.PAINT)]
    k = 0
    for s in np.arange(every * .35, far[-1], every):
        i = min(int(np.searchsorted(far, s)), len(at) - 1)
        i = max(i, 1)
        t = (s - far[i - 1]) / max(far[i] - far[i - 1], 1e-6)
        p, n = at[i - 1] + (at[i] - at[i - 1]) * t, S.unit(mitre[i - 1] + mitre[i])
        along = np.cross(UP, n) * .022
        if k % 2 == 0:                                   # 法兰一圈
            parts.append(sweep(np.array([p - along, p + along]), np.array([n, n]), round_(r * 1.42 + .008, 8, out, 0), True, linear(colour) * .62, S.METAL))
        parts.append(block(p + np.cross(UP, n) * .16, n, 0, out, -r - .035, -r, .016, linear("3a3d3c")))      # 托架
        k += 1
    return parts


def tray(line, seed):
    at, mitre, far = split(line[0], line[1], .8)
    parts = [sweep(at, mitre, square(.03, .33, 0, .045), False, aged(at, "5c625f", seed, much=.35), S.METAL)]
    for x, r, colour in ((.09, .022, "1d1f20"), (.16, .030, "26221f"), (.235, .018, "4a2420"), (.285, .024, "1b1d1e")):
        sway = (nature.hash01(at[:, 0], at[:, 2], seed + int(x * 1000)) - .5) * .035
        parts.append(sweep(at + mitre * sway[:, None], mitre, round_(r, 5, x, .045 + r * .9), True, linear(colour), S.RUBBER))
    for s in np.arange(.6, far[-1], 1.9):
        i = max(min(int(np.searchsorted(far, s)), len(at) - 1), 1)
        t = (s - far[i - 1]) / max(far[i] - far[i - 1], 1e-6)
        parts.append(block(at[i - 1] + (at[i] - at[i - 1]) * t, S.unit(mitre[i - 1] + mitre[i]), 0, .35, -.04, 0, .018, linear("3b3f3e")))
    return parts


def cable(line, count, seed):
    """钩子上挂的电缆，两钩之间垂一截。"""
    at, mitre, far = split(line[0], line[1], .36)
    pitch = 1.75
    phase = far / pitch % 1
    parts = []
    for c in range(count):
        sag = (.10 + .05 * c) * (.75 + .5 * nature.hash01(np.floor(far / pitch), np.full(len(far), 3.1 * c), seed + c))
        drop = sag * 4 * phase * (1 - phase)
        r = (.024, .018, .021)[c % 3]
        parts.append(sweep(at - UP * (drop + .06 * c)[:, None], mitre, round_(r, 5, .07 + .02 * c, 0), True, linear(("1c1e1f", "3b2620", "232019")[c % 3]), S.RUBBER))
    for s in np.arange(0, far[-1], pitch):
        i = max(min(int(np.searchsorted(far, s)), len(at) - 1), 1)
        t = (s - far[i - 1]) / max(far[i] - far[i - 1], 1e-6)
        parts.append(block(at[i - 1] + (at[i] - at[i - 1]) * t, S.unit(mitre[i - 1] + mitre[i]), 0, .13, -.06 * count, .03, .014, linear("4a3a2e"), S.RUST))
    return parts


def duct(line, r, seed):
    """通风筒：一节一节的帆布筒，箍圈处收紧，中间略鼓。"""
    at, mitre, far = split(line[0], line[1], .42)
    swell = 1 - .13 * np.exp(-((far % 1.26 - .63) / .11) ** 2) + .03 * np.sin(far * 1.7)
    droop = .03 * np.sin(far * .8 + seed % 7)
    parts, ring = [], round_(1, 9, 0, 0)
    tint = aged(at, "8f7a4c", seed, "4f4536", .7)
    out = r + .08
    # 每一圈半径不同，按单位圆逐圈缩放
    body = sweep(at, mitre, ring, True, tint, S.FABRIC, close=False)
    wheel = np.repeat(swell * r, 9)[:, None]
    local = (body.pos.reshape(len(at), 9, 3) - at[:, None]).reshape(-1, 3) * wheel
    pos = np.repeat(at + S.unit(mitre) * out - UP * droop[:, None], 9, 0) + local
    parts.append(body._replace(pos=pos))
    for s in np.arange(.63, far[-1], 1.26):
        i = max(min(int(np.searchsorted(far, s)), len(at) - 1), 1)
        t = (s - far[i - 1]) / max(far[i] - far[i - 1], 1e-6)
        p, n = at[i - 1] + (at[i] - at[i - 1]) * t, S.unit(mitre[i - 1] + mitre[i])
        along = np.cross(UP, n) * .02
        parts.append(sweep(np.array([p - along, p + along]), np.array([n, n]), round_(r * .93, 9, out, 0), True, linear("3f3a30"), S.METAL))
        parts.append(block(p, n, 0, out, r * .8, r * .8 + .02, .012, linear("3a3d3c")))
    return parts


def gutter(line, height):
    """墙脚的盖板沟：两条边框夹着一格一格的扁钢，底下发黑。"""
    at, mitre, far = split(line[0], line[1], .5)
    spot = at + mitre * .33
    level = floor_at(height, spot[:, 0], spot[:, 2])
    if np.isnan(level).mean() > .2:
        return []
    level = np.where(np.isnan(level), np.nanmedian(level), level)
    at = np.stack([at[:, 0], level, at[:, 2]], -1)
    parts = [sweep(at, mitre, square(.17, .49, .001, .005), False, np.array([.012, .013, .013]), S.METAL, close=False)]
    for x in (.17, .465):
        parts.append(sweep(at, mitre, square(x, x + .025, .001, .013), False, linear("55524a"), S.METAL, close=False))
    s = np.arange(.06, far[-1], .11)
    i = np.clip(np.searchsorted(far, s), 1, len(at) - 1)
    t = ((s - far[i - 1]) / np.maximum(far[i] - far[i - 1], 1e-6))[:, None]
    p, n = at[i - 1] + (at[i] - at[i - 1]) * t, S.unit(mitre[i - 1] + mitre[i])
    along = np.cross(np.broadcast_to(UP, n.shape), n) * .024
    y = UP * .011
    q = np.stack([p + n * .19 - along + y, p + n * .47 - along + y, p + n * .47 + along + y, p + n * .19 + along + y], 1).reshape(-1, 3)
    normal = np.broadcast_to(UP, q.shape)
    b = np.arange(len(p))[:, None] * 4
    tri = np.concatenate([b + [0, 1, 2], b + [0, 2, 3]])
    tone = linear("5d5a52") * (.7 + .5 * nature.hash01(p[:, 0], p[:, 2], 77))[:, None]
    parts.append(S.shape(q, normal, np.repeat(tone, 4, 0), S.outward(q, tri, normal), S.METAL))
    return parts


def lamp(at, n):
    """搪瓷罩壁灯：一根弯管挑出来，罩子扣着。"""
    way = np.array([[0, 0], [.10, .10], [.24, .17], [.38, .155], [.46, .09]], "f8")
    along = np.cross(UP, n)
    parts = [block(at, n, 0, .03, -.07, .07, .05, linear("2f4a40"), S.PAINT)]
    for (x0, y0), (x1, y1) in zip(way[:-1], way[1:]):
        for side, turn in (((along * .014), n), ((UP * .014), UP)):
            a, b = at + n * x0 + UP * y0, at + n * x1 + UP * y1
            q = np.array([a - side, a + side, b + side, b - side])
            face = S.unit(np.cross(q[1] - q[0], q[2] - q[0]))
            face = face if face @ (UP + n * .3) > 0 else -face
            normal = np.repeat(face[None], 4, 0)
            parts.append(S.shape(q, normal, linear("33473f"), S.outward(q, np.array([[0, 1, 2], [0, 2, 3]]), normal), S.PAINT))
    tip, sides = at + n * .46 + UP * .09, 12
    a = np.arange(sides) / sides * 2 * np.pi
    around = np.stack([np.cos(a), np.zeros(sides), np.sin(a)], -1)
    rows = ((.035, .0, "2c463c"), (.05, -.035, "2c463c"), (.17, -.085, "35574a"), (.235, -.135, "35574a"), (.245, -.150, "b9b6a4"))
    pos = np.concatenate([tip + around * r + UP * y for r, y, _ in rows])
    normal = np.concatenate([S.unit(around * .55 + UP * .8)] * len(rows))
    colour = np.concatenate([np.repeat(linear(c)[None], sides, 0) for _, _, c in rows])
    i, j = np.meshgrid(np.arange(len(rows) - 1), np.arange(sides), indexing="ij")
    p, q = (i * sides + j).ravel(), (i * sides + (j + 1) % sides).ravel()
    tri = np.concatenate([np.stack([p, q, p + sides], 1), np.stack([q, q + sides, p + sides], 1), np.stack([np.zeros(sides - 2, int), np.arange(1, sides - 1), np.arange(2, sides)], 1)])
    parts.append(S.shape(pos, normal, colour, S.outward(pos, tri, normal), S.PAINT))
    return parts


# ---------------------------------------------------------------- 汇总
def lamps():
    code = (ROOT / "Moonwatch/MoonwatchHallTable.cs").read_text(encoding="utf-8")
    rows = re.findall(r'new Row\("(\w+)", ([\d.-]+)f, ([\d.-]+)f, ([\d.-]+)f', code)
    assert len(rows) > 80, "室内灯表读不出来"
    return [(r[0], np.array([float(v) for v in r[1:]])) for r in rows]


def survey(pack_, inst, owner, wall, ground, uids):
    height = np.full((int(1200 / CELL), int(320 / CELL)), np.nan)
    faces, normals, home = [], [], []
    for uid in uids:
        r = pack_.meshes[uid]
        o = np.asarray(owner[r["t0"]:r["t1"]])
        p = np.asarray(pack_.v["pos"][r["v0"]:r["v1"]], "f8")
        if not len(p) or p[:, 0].max() < 505 or not pack_.users[uid][0]["active"]:
            continue
        p = p[np.asarray(pack_.t[r["t0"]:r["t1"]]).astype("i8") - r["v0"]]
        n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
        size = np.linalg.norm(n, axis=1)
        n = n / np.maximum(size, 1e-12)[:, None]
        k = ground[o] & (n[:, 1] > .7) & (size > 1e-8)
        if k.any():
            lay(p[k], height, CELL, WEST, SOUTH)
        # 人防整圈侧墙和输料廊道那段弯墙是切好的整张网格，认不出是哪一件：按网格名认
        loose = (o < 0) & any(k in pack_.users[uid][0]["path"] for k in ("_LowWalls/", "_Roof/"))
        k = ((wall[o] == 1) & (o >= 0) | loose) & (np.abs(n[:, 1]) < .35) & (size > 1e-6) & (p[:, :, 0].min(1) > 505)
        if k.any():
            faces.append(p[k])
            normals.append(n[k])
            home.append(np.full(int(k.sum()), uid))
    p, n, uid = np.concatenate(faces), np.concatenate(normals), np.concatenate(home)
    n = S.unit(n * [1, 0, 1])
    mid = p.mean(1)
    floor = np.full(len(p), np.nan)
    for reach in (.35, .6, .9):
        here = floor_at(height, mid[:, 0] + n[:, 0] * reach, mid[:, 2] + n[:, 2] * reach)
        floor = np.where(np.isnan(floor), here, floor)
    ok = np.isfinite(floor)
    p, n, uid, floor, mid = p[ok], n[ok], uid[ok], floor[ok], mid[ok]
    seen = n[:, [0, 2]] @ SIGHT > .10
    bulbs, out, report = lamps(), [], {}
    for name, room in ROOMS.items():
        x0, z0, x1, z1 = room["box"]
        inside = (mid[:, 0] > x0) & (mid[:, 0] < x1) & (mid[:, 2] > z0) & (mid[:, 2] < z1)
        total = {}

        def lines(level, mask, least):
            made = contour(p[inside & mask], n[inside & mask], floor[inside & mask], level, uid[inside & mask])
            return [q for q in chain(*made) if np.linalg.norm(np.diff(q[0], axis=0), axis=1).sum() > least] if made else []

        def add(kind, line, parts, seed):
            if parts:
                d = line[0][-1] - line[0][0]
                out.append((line[2], S.join(parts), seed % 32, int(np.rint((np.arctan2(d[2], d[0]) % np.pi) / np.pi * 62) % 62)))
                total[kind] = total.get(kind, 0) + np.linalg.norm(np.diff(line[0], axis=0), axis=1).sum()

        def reach(level, mask):
            """离地 level 米还有墙的地方：管线要挂得住，墙脚的沟也只沿真墙走，不绕着桌子柜子转。"""
            above = contour(p[inside & mask], n[inside & mask], floor[inside & mask], level, uid[inside & mask])
            return above and cKDTree(np.concatenate([a + (b - a) * np.linspace(0, 1, int(np.linalg.norm(b - a) / .3) + 2)[:, None] for a, b in zip(*above[:2])])[:, [0, 2]])

        for kind, level, *how in room["runs"]:
            crown = reach(level + {"pipe": .16, "tray": .14, "cable": .08, "duct": .36}[kind], seen)
            if not crown:
                continue
            for line in lines(level, seen, 1.6 if kind != "duct" else 12):
                piece = clip(line, crown, 1.6)
                for part in piece:
                    seed = int(abs(part[0][0][0] * 31 + part[0][0][2] * 17 + level * 101)) % 997
                    if kind == "duct" and seed % 5 > 2:
                        continue
                    add(kind, part, {"pipe": lambda: pipe(part, how[0], how[1], how[2], seed), "tray": lambda: tray(part, seed),
                                     "cable": lambda: cable(part, how[0], seed), "duct": lambda: duct(part, how[0], seed)}[kind](), seed)
        if room["gutter"]:
            crown = reach(1.9, np.ones(len(p), bool))
            for line in lines(.3, np.ones(len(p), bool), 1.2):
                for part in clip(line, crown, 1.2):
                    add("gutter", part, gutter(part, height), 5)
        # 灯表里靠墙的灯：挂在最近的看得见的墙上
        for level in (2.5, 2.0):
            wall_line = contour(p[inside & seen], n[inside & seen], floor[inside & seen], level, uid[inside & seen])
            if not wall_line:
                continue
            a, b, face, where = wall_line
            for bulb in [q for q in bulbs if q[0] == name and not q[1][0] == 0]:
                d = b - a
                t = np.clip(((bulb[1] - a) * d).sum(1) / np.maximum((d * d).sum(1), 1e-9), 0, 1)
                spot = a + d * t[:, None]
                gap = np.hypot(spot[:, 0] - bulb[1][0], spot[:, 2] - bulb[1][2])
                k = int(gap.argmin())
                if gap[k] < 2.6 and all(np.linalg.norm(spot[k] - q) > 2.2 for q in total.get("spots", [])):
                    total.setdefault("spots", []).append(spot[k])
                    out.append((int(where[k]), S.join(lamp(spot[k], face[k])), 3, 63))
        report[name] = {k: (len(v) if k == "spots" else int(v)) for k, v in total.items()}
    print("rooms", report, "triangles", sum(len(q[1].tri) for q in out), flush=True)
    return out


def clip(line, crown, least):
    """墙顶不够高的那几截去掉，剩下的分段。"""
    points, normals, uid = line
    rows, keep = [], []
    for k in range(len(normals)):
        a, b = points[k], points[k + 1]
        m = max(int(np.ceil(np.linalg.norm(b - a) / .5)), 1)
        for t in range(m):
            rows.append((a + (b - a) * t / m, a + (b - a) * (t + 1) / m, normals[k]))
            c = (rows[-1][0] + rows[-1][1]) / 2
            keep.append(crown.query(c[[0, 2]])[0] < .4)
    out, now = [], []
    for row, ok in zip(rows + [None], keep + [False]):
        if ok:
            now.append(row)
        elif now:
            q = tidy(np.array([now[0][0]] + [r[1] for r in now]), np.array([r[2] for r in now]), uid)
            if np.linalg.norm(np.diff(q[0], axis=0), axis=1).sum() > least:
                out.append(q)
            now = []
    return out
