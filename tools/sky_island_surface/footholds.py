"""旧图上没有、后来新立的三样硬件：

HalfStone / HalfHay  鸣风栈道、悬根林、青穗梯田空地上的半身掩体（苔石、草垛），一米二到一米四高。
        鸣风栈道 E7、E8 用专门烘的两圈，其余落在原来的散石处：寻路网给每块石头留了一圈空，新石头整个待在这圈里，离寻路网边至少 GAP 米，敌人照样绕得开。旧散石正好被包在里头。
StairDock     码头屋侧面的五级台阶，每级高 35 到 51 厘米，人抬脚只够 25：每级前头加半高的垫脚石，再压一块看不见的斜面（和 steps.py 的门阶同一个做法）。
StairLookout  残星瞭台背后的石阶太陡（两米六的高差只有一米七的进深），前头接出一段缓的石阶，盖住旧的，上半截补两块木踏板。

落点在 cover.json 和下面的表里；造形进 restock.py 一并写盘，碰撞盒由 solids() 给。改了落点跑：restock.py → ground.py → climb.py。"""
import functools
import json
import sys
from pathlib import Path

import numpy as np
import shapely
import shapely.affinity
import shapely.geometry as sg
from shapely.ops import unary_union

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import plants  # noqa: E402
import steps  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import TAU, Y  # noqa: E402
from warekit import DARK, LIGHT, SAND, WOOD  # noqa: E402
from wares import haymow  # noqa: E402

GAP, SKIN = .42, .03                                         # 石头离寻路网边多远；碰撞盒比石头缩进多少
# 岛 → [(空圈中心 x, z, 种类, 顶多高)]：中心写大概的就行，落到最近的一圈空里
COVER = {
    "E": [(-7.4, 54.9, "Stone", 1.34), (0.1, 113.9, "Stone", 1.30), (56.6, 81.5, "Stone", 1.38), (51.1, 92.4, "Stone", 1.26), (12.1, 117.0, "Stone", 1.24), (64.1, 83.7, "Stone", 1.22), (3.8, 49.0, "Stone", 1.24),
          (5., 74., "Stone", 1.34), (-24., 48., "Stone", 1.30)],
    "D": [(-113.4, 77.7, "Stone", 1.34), (-112.8, 64.5, "Stone", 1.26), (-123.0, 71.7, "Stone", 1.30), (-116.2, 47.6, "Stone", 1.38), (-166.1, 29.9, "Stone", 1.32), (-213.8, 93.0, "Stone", 1.24), (-213.1, 106.4, "Stone", 1.34),
          (-147.9, 81.9, "Stone", 1.28), (-212.3, 72.6, "Stone", 1.30), (-170.2, 53.1, "Stone", 1.24), (-102.2, 56.4, "Stone", 1.30)],
    "C": [(-168.2, -72.6, "Hay", 1.36), (-209.2, -103.8, "Stone", 1.28), (-138.8, -94.9, "Hay", 1.30), (-148.1, -78.0, "Stone", 1.26), (-191.4, -94.5, "Hay", 1.34), (-215.8, -93.2, "Stone", 1.34), (-168.4, -47.4, "Stone", 1.30),
          (-127.0, -92.2, "Hay", 1.38), (-222.3, -106.5, "Stone", 1.24), (-194.4, -82.2, "Hay", 1.30), (-125.8, -79.8, "Stone", 1.30)],
}
# 石头脚边盒子没盖严、人还会陷进去的几处（sink.py 的配法量出来的）：岛、中心 x、z、两边长、转角、多高
TOES = [("E", 4.06, 49.83, .54, .09, 153, .50), ("E", -6.37, 54.72, .35, .11, 81, .46), ("E", -6.48, 54.36, .39, .09, 63, .46), ("E", .84, 114.32, .24, .13, 124, .46), ("E", .91, 114.11, .30, .15, 76, .46),
        ("C", -216.65, -93.55, .41, .14, 127, .46), ("C", -215.09, -92.47, .30, .11, 143, .92), ("C", -148.97, -77.83, .27, .09, 63, .46), ("D", -167.12, 30.23, .26, .09, 76, .46)]
DOCK, LOOKOUT = "A", "S4"


# ================================================================ 掩体
@functools.lru_cache(None)
def rings(sid):
    """寻路网在这座岛上留的小空圈（俯视多边形）。"""
    nav = json.loads((geo.ROOT / "ArtSource/SkyIsland/collision_navigation.json").read_text(encoding="utf-8"))["navigation"]
    tri = np.array(nav["vertices"], float).reshape(-1, 3)[np.array(nav["triangles"], int).reshape(-1, 3)]
    x, ground, z, wide, deep = geo.ISLANDS[sid]
    mid = tri.mean(1)
    tri = tri[(np.abs(tri[:, :, 1] - ground).max(1) < 4) & (np.abs(mid[:, 0] - x) < wide / 2 + 4) & (np.abs(mid[:, 2] - z) < deep / 2 + 4)]
    walk = unary_union([sg.Polygon(t[:, [0, 2]]).buffer(1e-4, join_style=2) for t in tri])
    return [sg.Polygon(r) for part in getattr(walk, "geoms", [walk]) for r in part.interiors]


def footprint(sid, x, z):
    """这一处最多能占多大：空圈往里收 GAP 米。"""
    ring = min(rings(sid), key=lambda r: r.distance(sg.Point(x, z)))
    assert ring.distance(sg.Point(x, z)) < .3 and ring.area < 30, "%s (%.1f, %.1f) 附近没有散石的空圈" % (sid, x, z)
    room = ring.buffer(-GAP)
    if ring.area > 12:                                       # 两块散石连成的一圈：只用这一头
        room = room.intersection(sg.Point(x, z).buffer(1.25))
    assert room.geom_type == "Polygon", (sid, x, z)
    return room


def cover_rows():
    out = []
    for sid, spots in COVER.items():
        for k, (x, z, kind, tall) in enumerate(spots):
            room = footprint(sid, x, z)
            c = shapely.maximum_inscribed_circle(room).coords[0]
            out.append(dict(id="Half%s_%s%d" % (kind, sid, k), kind="Half" + kind, island=sid, at=np.array([c[0], geo.ISLANDS[sid][1], c[1]]), yaw=0.0, scale=1.0, tall=tall, room=room))
    return out


def reach(room, at, a):
    """从中心朝 a 方向走多远出圈。"""
    ray = sg.LineString([(at[0], at[2]), (at[0] + 5 * np.cos(a), at[2] + 5 * np.sin(a))]).intersection(room)
    return ray.length


@functools.lru_cache(None)
def shape(name):
    """石头的外轮廓点（局部坐标，凸包就是石头还没雕的样子）。"""
    row = next(r for r in cover_rows() if r["id"] == name)
    rng = np.random.default_rng(plants.seed(name, "shape"))
    n = 11
    a = (np.arange(n) + rng.uniform(-.25, .25, n)) / n * TAU
    far = np.array([reach(row["room"], row["at"], t) for t in a]) * rng.uniform(.90, 1.0, n)
    far = np.minimum(far, 1.32)
    lean = rng.uniform(-.16, .16, 2)
    flat = lambda k, y, slip: np.stack([np.cos(a) * far * k + lean[0] * slip, np.full(n, y), np.sin(a) * far * k + lean[1] * slip], -1)
    tall = row["tall"] * 1.12                                # 顶上要被雕掉一截
    top = flat(.62, tall, 1.0)
    top[:, 1] -= .20 * rng.random(n)
    return np.concatenate([flat(.95, -.18, 0), flat(1.0, .22, .1), flat(.98, .60, .4), flat(.86, tall * .80, .8), top])


def cover_stone(s):
    """半身高的一块苔石：几个大面、一层层的岩理，朝天的面长苔和蕨，脚下一圈草。"""
    s.rock(shape(s.id), "cover", 4)
    v, t = s.rows["land"][-1]
    p = v["p"].astype(float)
    plants.overgrow(s.bag, p, t, geo.normals(p, t), .34 if s.prop["island"] == "C" else .55)
    ring = shape(s.id)[11:22:2]
    s.tufts(ring * [1.02, 0, 1.02], .20, .42)
    s.fern(ring[s.rng.permutation(len(ring))[:2]] * [1.04, 0, 1.04])
    for a in s.rng.uniform(0, TAU, 2):                       # 脚边两块碎石，挨着它，不出圈
        r = min(reach(s.prop["room"], s.prop["at"], a), 1.25) * .93
        k = s.rng.uniform(.12, .19)
        s.boulder((np.cos(a) * r, .03, np.sin(a) * r), (k * 1.2, k, k), a, "chip", 2)


def cover_hay(s):
    """一垛稻草：当中一根竖杆，草一层层捋下来，顶上收成小帽；垛脚散着几把。"""
    tall, r = s.prop["tall"], .90
    haymow(s, (0, tall * .36, 0), (r, r), tall * .42, 300)
    haymow(s, (.02, tall * .70, .01), (r * .74, r * .74), tall * .30, 170)
    haymow(s, (.03, tall * .92, .02), (r * .34, r * .34), tall * .14, 60)
    s.rod([(.02, tall * .80, .01), (.05, tall + .34, .03)], .032, DARK, 8)
    for k in range(3):                                       # 杆头缠的一圈草绳
        s.tube("fruit", [(.047 + .040 * np.cos(q), tall + .14 + .026 * k, .026 + .040 * np.sin(q)) for q in np.arange(10) / 10 * TAU], .013, (.62, .43, .15), 6, .03, loop=True)
    a = s.rng.uniform(0, TAU, 7)
    d = np.stack([np.cos(a), 0 * a, np.sin(a)], -1)
    s.thatch(d * (r + .04) + [0, .06, 0], d, .26)


def boxes(name, tri, ground):
    """照新石头的表面分三层配盒子，每块都是那一层截面里放得下的长方形，挑能多盖住地方的先放；不露到石头外面。"""
    top = tri[:, :, 1].max() - ground
    out = []
    for part, low, high, many in (("L", -.10, .60, 5), ("M", .58, top * .74, 4), ("H", top * .72, top - .05, 2)):
        at = lambda y: sg.MultiPoint(section(tri, ground + y)).convex_hull
        room = at(max(low, .24)).intersection(at((max(low, .24) + high) / 2)).intersection(at(high - .03)).buffer(-SKIN)
        for k, (c, half, a) in enumerate(widest(room, many)):
            out.append(dict(name="%s%s%d" % (name, part, k), at=(c[0], ground + (low + high) / 2, c[1]), axes=((np.cos(a), 0, np.sin(a)), (0, 1, 0), (-np.sin(a), 0, np.cos(a))), size=(2 * half[0], high - low, 2 * half[1])))
    return out


def section(tri, y):
    """三角面和一层水平面的交点（俯视）。"""
    out = []
    for i in range(3):
        a, b = tri[:, i], tri[:, (i + 1) % 3]
        k = (a[:, 1] - y) * (b[:, 1] - y) < 0
        f = ((y - a[k, 1]) / (b[k, 1] - a[k, 1]))[:, None]
        out.append((a[k] + (b[k] - a[k]) * f)[:, [0, 2]])
    return np.concatenate(out)


def widest(room, many):
    """凸多边形里放 many 个长方形，一个个挑最能多盖住地方的：[(中心, 半长宽, 转角)]。"""
    q = np.array(room.exterior.coords)[:-1]
    q = q if room.exterior.is_ccw else q[::-1]
    d = np.roll(q, -1, 0) - q
    n = np.stack([d[:, 1], -d[:, 0]], -1) / np.linalg.norm(d, axis=1, keepdims=True)
    far = (n * q).sum(1)                                     # 每条边的外法线、离原点多远
    lo, hi = q.min(0), q.max(0)
    seat = np.stack(np.meshgrid(*(np.linspace(l, h, 13) for l, h in zip(lo, hi)), indexing="ij"), -1).reshape(-1, 2)
    seat = seat[(seat @ n.T < far).all(1)]
    dots = np.stack(np.meshgrid(*(np.linspace(l, h, 41) for l, h in zip(lo, hi)), indexing="ij"), -1).reshape(-1, 2)
    dots = dots[(dots @ n.T < far).all(1)]
    rows = []
    for a in np.arange(24) / 24 * np.pi:
        u, v = np.array([np.cos(a), np.sin(a)]), np.array([-np.sin(a), np.cos(a)])
        for ratio in (.30, .42, .58, .78, 1.0, 1.3, 1.75, 2.4, 3.3):
            w = ((far - seat @ n.T) / (np.abs(n @ u) * ratio + np.abs(n @ v))).min(1)
            best = np.argsort(-w)[:14]
            rows += [(seat[i], np.array([w[i] * ratio, w[i]]), a) for i in best if w[i] > .10 and w[i] * ratio > .10]
    inside = np.array([(np.abs((dots - c) @ [np.cos(a), np.sin(a)]) < h[0]) & (np.abs((dots - c) @ [-np.sin(a), np.cos(a)]) < h[1]) for c, h, a in rows])
    left, out = np.ones(len(dots), bool), []
    for _ in range(many):
        i = int((inside & left).sum(1).argmax())
        out.append(rows[i])
        left &= ~inside[i]
    return out


# ================================================================ 台阶
# 码头屋：最低一级踏面的中心（x z）、往上走的方向；四级踏面多高、外棱在哪（从中心沿往上走的方向量），平台多高
TREAD, UP, DEEP, WIDE = (-23.674, -231.741), (-.3007, .9536), .775, 1.37
RISE, TERRACE = (.528, .871, 1.267, 1.611), 2.02
# 垫脚石：[(外棱在哪, 里头到哪, 底多高, 顶多高)]，头两块落在地上，后三块各垫在一级踏面的里半截
KERBS = [(-1.108, -.36, 0, .185), (-.748, -.36, .16, .345), (.048, .40, RISE[0], .700), (.823, 1.175, RISE[1], 1.070), (1.598, 1.95, RISE[2], 1.440)]
SIDE = .36, 1.80                                             # 最高一级上靠平台那边再横着垫一条：多宽、顶多高
# 瞭台：石阶中线 x、宽，两根望柱当中的 x；新石阶每级外棱的 z 和顶高；接到旧石台的 z；补的木踏板（z 从哪到哪、顶高）；旧木踏步和平台的棱
AXIS, SPAN, GATE, BACK = 294.86, 1.31, 295.0, 86.40
COURSES = [(88.02, .25), (87.72, .50), (87.42, .75), (87.12, 1.00), (86.82, 1.25)]
BOARD = 86.18, 85.84, 1.80
NOSES = [(86.41, 1.49), (86.18, 1.80), (85.80, 2.12), (85.60, 2.28), (85.50, 2.345), (85.30, 2.55)]
# 两边的扶手：左右各从哪到哪（x）；扶手顶的斜线（在哪 z、多高、朝里一米升多少）；望柱从哪到哪（z）、顶多高；要垫高多少
RAILS, SLOPE, POST, LIFT = ((293.84, 294.28), (295.52, 295.96)), (85.75, 2.65, .933), (86.28, 85.84, 2.47), .36


def old_tint(sid, x, z, y, r=.8):
    """旁边那座房子的石头是什么色：新石头照它调。"""
    out = []
    for path in sorted((geo.OUT / "mesh").glob("stone_%s_body_*.bytes" % sid)):
        raw = path.read_bytes()
        count, subs = np.frombuffer(raw, "<i4", 2, 4)
        v = np.frombuffer(raw, geo.VERTEX, count, 12 + 4 * subs)
        k = np.linalg.norm(v["p"].astype(float) - (x, y, z), axis=1) < r
        out.append(v["c"][k][:, :3] / 255. * 2)
    out = np.concatenate(out)
    assert len(out) > 40, (sid, x, z)
    return np.median(out, axis=0)


def stair_rows():
    x, _, z = TREAD[0], 0, TREAD[1]
    return [dict(id="StairDock_A0", kind="StairDock", island=DOCK, at=np.array([x, geo.ISLANDS[DOCK][1], z]), yaw=float(np.arctan2(UP[0], UP[1])), scale=1.0),
            dict(id="StairLookout_S40", kind="StairLookout", island=LOOKOUT, at=np.array([AXIS, geo.ISLANDS[LOOKOUT][1], BACK]), yaw=np.pi, scale=1.0)]


def stair_dock(s):
    """局部坐标：+z 是往上走的方向，原点在最低一级踏面中心正下方的地面。"""
    tint = old_tint(DOCK, TREAD[0], TREAD[1], RISE[0])
    for k, (a, b, low, top) in enumerate(KERBS):
        joint = (.18, -.12, .10, -.16, .06)[k]
        for x0, x1 in ((-WIDE / 2 + .02, joint - .006), (joint + .006, WIDE / 2 - .02)):
            s.hewn(((x0 + x1) / 2, (low + top) / 2 - .01, (a + b) / 2), (x1 - x0, top - low + .02, b - a), tint, edge=.030, rough=.010, chips=3, moss=.40)
    a, b = 3 * DEEP - DEEP / 2 + .02, 3 * DEEP + DEEP / 2 - .02
    west = s.way(np.array([1., 0, 0])) @ np.array([-.9536, 0, -.3007]) > 0      # 平台在哪一边
    x = (WIDE / 2 - SIDE[0] / 2) * (1 if west else -1)
    s.hewn((x, (RISE[3] + SIDE[1]) / 2 - .01, (a + b) / 2), (SIDE[0], SIDE[1] - RISE[3] + .02, b - a), tint, edge=.030, rough=.010, chips=3, moss=.40)


def stair_lookout(s):
    """局部坐标：-z 朝外（世界的 +z），原点在旧石台前沿。每一级是一整层条石，从外棱铺到旧石台里头。"""
    tint = old_tint(LOOKOUT, AXIS, 86.6, geo.ISLANDS[LOOKOUT][1] + .9)
    low = -.12
    for k, (front, top) in enumerate(COURSES):
        deep = front - BACK
        cut = [-deep] + [-deep + .42] * (deep > .60) + ([-deep / 2 + .20] if deep > 1.2 else []) + [.10]
        for i, (z0, z1) in enumerate(zip(cut[:-1], cut[1:])):
            joint = (.16, -.20, .05, -.11, .22)[(k + 2 * i) % 5]
            for x0, x1 in ((-SPAN / 2, joint - .006), (joint + .006, SPAN / 2)):
                s.hewn(((x0 + x1) / 2, (low + top) / 2, (z0 + z1) / 2), (x1 - x0, top - low, z1 - z0 - .010), tint, edge=.032, rough=.012, chips=3, moss=.42)
        low = top - .004
    z0, z1, top = BACK - BOARD[0], BACK - BOARD[1], BOARD[2]
    s.plank((AXIS - GATE, top - .030, (z0 + z1) / 2), (1.06, .060, z1 - z0), WOOD, split=True)
    for x in (AXIS - GATE - .44, AXIS - GATE + .44):                                    # 踏板底下两截木墩，立在石台上
        s.plank((x, (1.47 + top - .06) / 2, (z0 + z1) / 2 + .02), (.13, top - .06 - 1.47, .20), DARK)


def stair_solids(sid):
    if sid == DOCK:
        way, out = np.array([UP[0], 0, UP[1]]), []
        side = np.array([UP[1], 0, -UP[0]])
        side = side if side @ np.array([-.9536, 0, -.3007]) > 0 else -side      # 朝平台那边
        noses = [(KERBS[0][0], .245)] + [(a, top) for a, _, _, top in KERBS[1:]] + [(k * DEEP - DEEP / 2, h) for k, h in enumerate(RISE)]      # 头一块抬高六厘米：第三级旧踏面偏高，斜面要从它上头过
        out.append(steps.ramp("StairDockRamp", geo.ISLANDS[sid][1], TREAD, UP, WIDE / 2 - .03, tuple(sorted(noses))))
        last = np.array([TREAD[0], 0, TREAD[1]]) + way * 3 * DEEP
        out.append(steps.ramp("StairDockTurn", geo.ISLANDS[sid][1] + RISE[3], last[[0, 2]], side[[0, 2]], DEEP / 2 - .03, ((WIDE / 2 - SIDE[0], SIDE[1] - RISE[3]), (WIDE / 2, TERRACE - RISE[3]))))
        return out
    if sid == LOOKOUT:
        ground, out, low = geo.ISLANDS[sid][1], [], -.10
        noses = tuple((BACK - z, h) for z, h in COURSES + NOSES)
        out.append(steps.ramp("StairLookoutRamp", ground, (GATE, BACK), (0, -1), .51, noses))
        for k, (front, top) in enumerate(COURSES):           # 石阶本身：斜面只有一米宽，两边和侧面照样挡人
            out.append(dict(name="StairLookout%d" % k, at=(AXIS, ground + (low + top) / 2, (front + BACK - .05) / 2), axes=np.eye(3), size=(SPAN, top - low, front - BACK + .05)))
            low = top - .02
        # 人站在上头几级能横着踩上扶手，顺着扶手爬过栏杆，掉进瞭台里就出不来：扶手和望柱上头各垫高一截，够不着
        z, high, rise = SLOPE
        long = np.hypot(1, rise)
        up, back = np.array([0, 1, rise]) / long, np.array([0, -rise, 1]) / long
        for k, (x0, x1) in enumerate(RAILS):
            mid = np.array([(x0 + x1) / 2, ground + high + LIFT + rise * (z - 85.42), 85.42]) - up * .25
            out.append(dict(name="StairLookoutRail%d" % k, at=tuple(mid), axes=((1, 0, 0), tuple(up), tuple(back)), size=(x1 - x0, .50, .92 * long)))
            out.append(dict(name="StairLookoutPost%d" % k, at=((x0 + x1) / 2, ground + (1.7 + POST[2] + LIFT) / 2, (POST[0] + POST[1]) / 2), axes=np.eye(3), size=(x1 - x0, POST[2] + LIFT - 1.7, POST[0] - POST[1])))
        return out
    return []


# ================================================================ 给 restock.py 的
KINDS = {"HalfStone": cover_stone, "HalfHay": cover_hay, "StairDock": stair_dock, "StairLookout": stair_lookout}


def rows():
    return cover_rows() + stair_rows()


def solids(sid, made):
    """这座岛新立硬件的碰撞盒。made：件名 → 石头造好以后的三角 (n, 3, 3)。"""
    out, ground = stair_solids(sid), geo.ISLANDS[sid][1]
    for row in cover_rows():
        if row["island"] != sid:
            continue
        if row["kind"] == "HalfHay":
            # 用实测切面收肩。三层共九盒，末尾必须恰好一位数字，RegisterCovers 才能按垛分组。
            tall = row["tall"]
            bottom = ground
            for layer, (width, top) in enumerate(((1.74, tall * .56), (1.36, tall * .77), (1.12, tall - .10))):
                for k, box in enumerate(steps.column("", bottom, row["at"][[0, 2]], width, ground + top - bottom)):
                    out.append(dict(box, name=row["id"] + str(layer * 3 + k)))
                bottom = ground + top
        else:
            out += boxes(row["id"], made[row["id"]], ground)
    for k, (isle, x, z, long, deep, turn, tall) in enumerate(TOES):
        if isle == sid:
            a = np.radians(turn)
            out.append(dict(name="HalfToe%d" % k, at=(x, ground + (tall - .10) / 2, z), axes=((np.cos(a), 0, np.sin(a)), (0, 1, 0), (-np.sin(a), 0, np.cos(a))), size=(long, tall + .10, deep)))
    return out


if __name__ == "__main__":                                   # 只重配碰撞盒，不重出网格：python -X utf8 footholds.py [岛…]
    from warekit import Ware
    for sid in sys.argv[1:] or sorted({r["island"] for r in rows()}):
        stones = {}
        for row in cover_rows():
            if row["island"] == sid and row["kind"] == "HalfStone":
                s = Ware(row)
                s.rock(shape(s.id), "cover", 4)
                v, t = s.rows["land"][0]
                stones[row["id"]] = v["p"][t].astype(float)
        geo.blocks("footholds", sid, solids(sid, stones))
        print(sid, len(solids(sid, stones)), "个盒子")
