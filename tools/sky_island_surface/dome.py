"""残星工坊的圆顶（旧件 VIS_G_TripoWorkshopDome）：out/mesh/{brass,stone,wall,pane,wood,…}_G_dome_*.bytes。

旧圆顶的铜皮是一张张歪三角，贴图上还露着大块褐色断面。这里照旧件量出鼓墙的外圈和穹顶的母线，重新出：
  鼓墙 弧面灰墙，墙脚错缝石脚；窗洞照旧墙的洞留；檐口一圈石线脚加铜檐沟，底下一排石齿
  穹顶 十六瓣，每瓣一排排搭接的铜皮，长着铜绿、顺着雨水往下挂；十六道鎏金铜肋；顶上灯亭、宝珠和一颗八角星
  大窗 旧玻璃原位换真玻璃，加石券和窗棂
门廊、台阶、壁柱、披檐、烟囱和藤叶走 bodies.py 那一套。
在 bodies.py 之后跑。用法：python -X utf8 dome.py
"""
import sys
from pathlib import Path

import numpy as np
import shapely.affinity
import shapely.geometry as sg
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bodies  # noqa: E402
import bodyprops  # noqa: E402
import carpentry  # noqa: E402
import facade  # noqa: E402
import geo  # noqa: E402
import lifekit  # noqa: E402
import masonry  # noqa: E402
import wares  # noqa: E402
from geo import unit  # noqa: E402
from lifekit import GOLD, IRON, TAU, TEAL, Y  # noqa: E402
from warekit import Ware  # noqa: E402

NAME = "VIS_G_TripoWorkshopDome"
AT = np.array([186.4, 21.0, 87.2])
GORES = 16
FINE = 360                                                     # 外圈一度一格
VERDIGRIS, DEEP, RAW = np.array([.215, .500, .415]), np.array([.085, .225, .190]), np.array([.56, .27, .135])     # 顶点色 1 = 反照率一半
BRONZE = np.array([1.05, .66, .235])
PLASTER = np.array([.80, .70, .54])


def polar(p):
    d = np.asarray(p, float) - AT
    return np.arctan2(d[..., 0], d[..., 2]) % TAU, np.hypot(d[..., 0], d[..., 2]), d[..., 1]


def ring(a, r, y):
    a, r, y = np.broadcast_arrays(a, r, y)
    return np.stack([np.sin(a) * r, y, np.cos(a) * r], -1)


def survey(shell, y0, y1):
    """旧件在某段高度里每一度最外面的半径；没有的地方（窗洞、门洞）插过去，再抹平小棱。"""
    tri = bodies.fine(shell, .35)
    a, r, y = polar(tri.reshape(-1, 3))
    on = (y > y0) & (y < y1)
    out = np.zeros(FINE)
    np.maximum.at(out, (a[on] / TAU * FINE).astype(int) % FINE, r[on])
    good = out > 0
    k = np.arange(FINE)
    out = np.interp(k, np.r_[k[good] - FINE, k[good], k[good] + FINE], np.tile(out[good], 3))
    return nd.gaussian_filter1d(out, 5, mode="wrap")


def around(row, a):
    return np.interp(np.asarray(a) / TAU * FINE % FINE, np.arange(FINE + 1), np.r_[row, row[0]])


def holes(tri, rim, ys, cols):
    """旧墙在哪些格子里是空的（窗洞、门洞）：从圆心往外打一条线，碰不到墙就算。"""
    a, r, y = polar(tri)
    a = a[:, :1] + (a - a[:, :1] + np.pi) % TAU - np.pi
    on = np.zeros((len(ys) - 1, cols), bool)
    cy, ca = (ys[1:] + ys[:-1]) / 2, (np.arange(cols) + .5) / cols * TAU
    for i in range(len(tri)):
        if r[i].min() < rim.min() - 1.2:
            continue
        for turn in (-TAU, 0, TAU):
            p = np.stack([a[i] + turn, y[i]], -1)
            ar = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[2, 0] - p[0, 0]) * (p[1, 1] - p[0, 1])
            if abs(ar) < 1e-9:
                continue
            x, z = ca[None], cy[:, None]
            u = ((p[1, 0] - x) * (p[2, 1] - z) - (p[2, 0] - x) * (p[1, 1] - z)) / ar
            v = ((p[2, 0] - x) * (p[0, 1] - z) - (p[0, 0] - x) * (p[2, 1] - z)) / ar
            on |= (u >= -.002) & (v >= -.002) & (1 - u - v >= -.002)
    return ~on


def patina(s, a, t, r, rng=None, fresh=0.0):
    """铜皮一处一个颜色：绿锈一团团，雨水往下挂；fresh 是新换的铜皮。a 角、t 离檐口多远（米）、r 半径。"""
    x = a * 9.0
    cloud = s.noise.at(x / 2.3, t / 1.9) * .6 + s.noise.at(x / .8 + 31, t / .7) * .4
    run = np.clip(s.noise.at(x / .22 + 7, t / 4.0) * 1.1 + .15, 0, 1)
    c = VERDIGRIS * np.exp(.17 * cloud)[..., None]
    c = c + (DEEP - c) * (.55 * run * np.clip(.75 - .25 * cloud, 0, 1))[..., None]
    brown = np.clip(fresh + .9 * np.clip(-cloud - .62, 0, 1), 0, 1)[..., None]
    return c + (RAW - c) * brown


def cupola(s, eave, line):
    """穹顶。eave：檐口每一度的半径；line：母线 [(高, 半径)] 从檐口到灯亭脚。"""
    line = np.asarray(line, float)
    line = np.concatenate([[line[0] + (-.26, .10)], line])                                   # 檐口伸进铜檐沟里
    run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(line, axis=0), axis=1))]
    tall, mean = run[-1], eave.mean()

    def at(a, d, lift=0.0):
        """角 a、顺坡离檐口 d 米、离面 lift。"""
        a, d, lift = np.broadcast_arrays(np.asarray(a, float), np.asarray(d, float), np.asarray(lift, float))
        y, r = np.interp(d, run, line[:, 0]), np.interp(d, run, line[:, 1])
        e = np.clip(d, .08, tall - .08)
        dy, dr = (np.interp(e + .07, run, line[:, k]) - np.interp(e - .07, run, line[:, k]) for k in (0, 1))
        far = np.hypot(dy, dr) + 1e-9
        r = r * (1 + (around(eave, a) / mean - 1) * np.clip(1 - d / tall, 0, 1) ** .7)
        n = ring(a, dy / far, -dr / far)
        return ring(a, r, y) + n * lift[..., None], n
    aa, dd = np.meshgrid(np.linspace(0, TAU, 65), np.linspace(-.02, tall + .02, 13))         # 垫层：板缝里看见的是暗铜，不透光
    p, n = at(aa, dd, -.022)
    s.face("brass", p, np.broadcast_to(VERDIGRIS * .16, p.shape), None, np.full(aa.shape, .5), out=n)
    rows = 8
    cut = tall * np.linspace(0, 1, rows + 1)
    half = .15
    for g in range(GORES):
        a0, a1 = TAU * g / GORES, TAU * (g + 1) / GORES
        for k in range(rows):
            d0, d1 = cut[k] - (.05 if k else .10), cut[k + 1] + .06
            r = np.interp((d0 + d1) / 2, run, line[:, 1])
            e0, e1 = a0 + half / r, a1 - half / r
            count = max(1, int(round((e1 - e0) * r / 1.10)))
            w = (e1 - e0) / count
            edge = np.r_[e0, e0 + w * (np.arange(count) + .5), e1] if k % 2 and count > 1 else np.linspace(e0, e1, count + 1)
            for i, (b0, b1) in enumerate(zip(edge[:-1], edge[1:])):
                gap = .008 / r
                b0, b1 = b0 + gap, b1 - gap
                aa = np.linspace(b0, b1, 5)[None] + 0 * np.zeros((4, 1))
                q = np.linspace(0, 1, 4)[:, None]
                dd = d0 + (d1 - d0) * q + 0 * aa
                wave = .5 - .5 * np.cos((aa - b0) / (b1 - b0) * TAU)
                lift = .050 * (1 - q) + .006 + .010 * wave + s.rng.uniform(0, .006)
                p, n = at(aa, dd, lift)
                fresh = s.rng.uniform(.20, .42) if s.rng.random() < .05 else 0.0
                c = patina(s, aa, dd, r, fresh=fresh) * np.exp(s.rng.normal(0, .075))
                c = c * (1 - .30 * np.exp(-q * 9))[..., None]                                # 压着下一排的那道边最旧
                ao = .62 + .38 * np.clip(1.35 - q * 1.1, 0, 1)
                s.face("brass", p, c, np.stack([aa * r, dd], -1), np.broadcast_to(ao, aa.shape), out=n)
                foot, n0 = at(aa[0], d0, lift[0])
                low, _ = at(aa[0], d0 + .01, -.03)
                s.face("brass", np.stack([foot, low]), np.stack([c[0] * .8, c[0] * .35]), None, np.stack([np.full(5, .8), np.full(5, .3)]), out=np.stack([n0 * .2 - unit(at(aa[0], d0 + .1)[0] - at(aa[0], d0)[0])] * 2))
                for j in (.16, .5, .84):
                    a = b0 + (b1 - b0) * j
                    v, m = at(a, d0 + .055, .052)
                    s.stud(v, m, .016, np.clip(VERDIGRIS * .55, 0, 2))
    for g in range(GORES):                                                                   # 铜肋
        a = np.full(18, TAU * g / GORES)
        d = np.linspace(-.05, tall + .02, 18)
        p, n = at(a, d, .035)
        side = ring(a[:1] + np.pi / 2, 1.0, 0.0)[0]
        shape = [(-.150, -.03), (-.150, .055), (-.105, .100), (-.045, .118), (.045, .118), (.105, .100), (.150, .055), (.150, -.03)]
        grid = np.stack([p + side * x + n * y for x, y in shape], 1)
        wet = np.clip(s.noise.at(d / .9 + g * 7, 3.0) - .35, 0, 1)[:, None, None]
        c = np.broadcast_to(BRONZE * np.array([.62, .82, 1.0, 1.12, 1.12, 1.0, .82, .62])[None, :, None], grid.shape)
        c = c + (VERDIGRIS * .9 - c) * wet
        out = np.stack([side * x * 3 + n * (y + .05) * 2 for x, y in shape], 1)
        s.face("brass", grid, c, np.stack([np.broadcast_to(d[:, None], grid.shape[:2]), np.broadcast_to(np.linspace(0, .4, 8)[None], grid.shape[:2])], -1), np.tile([.45, .8, .95, 1, 1, .95, .8, .45], (18, 1)), out=out)
        for x in np.arange(.35, tall - .3, .62):
            v, m = at(TAU * g / GORES, x, .150)
            s.stud(v, m, .034, BRONZE * 1.25)
        v, m = at(TAU * g / GORES, .10, .10)
        s.puff("brass", v, (.20, .13, .20), BRONZE * 1.05, e=(.7, .7), yaw=TAU * g / GORES, rows=9, cols=16)
    return at, tall


def crowning(s, piles, y, r):
    """灯亭：石座、八面亮窗、小铜顶、宝珠、八角星。"""
    s.lathe("stone", (0, 0, 0), [(y - .30, r - .05), (y - .02, r + .10), (y + .10, r + .12), (y + .16, r + .02), (y + .22, r - .14)], masonry.CHALK * .92, 48, fine=2)
    s.lathe("brass", (0, 0, 0), [(y - .34, r + .02), (y - .26, r + .17), (y - .12, r + .19), (y - .04, r + .08)], BRONZE, 48, fine=3)
    s.lathe("stone", (0, 0, 0), [(y + .10, r - .10), (y + .14, r - .60), (y + .18, r - 1.0)], masonry.SOIL, 48, fine=2)
    pile, count = Mossy(piles, .12), 26                                                         # 灯亭脚下一圈扇形石板
    for k in range(count):
        a = TAU * (np.array([k, k + 1]) + [.03, -.03]) / count
        for j, (q0, q1) in enumerate(((r - .60, r - .10), (r - 1.05, r - .62))):
            w = a + (TAU / count / 2 if j else 0)
            low, high = y + .10 + .02 * j, y + .245 + .03 * j
            wedge = lambda q, h: [ring(w[0], q[0], h), ring(w[1], q[0], h), ring(w[1], q[1], h), ring(w[0], q[1], h)]
            chip(pile, s, wedge((q0, q1), low), wedge((q0 + .02, q1 - .02), high), masonry.tone(s.rng, masonry.CHALK * .95, .07))
    high, wide = y + .26, r - 1.0
    top = high + 1.18
    for k in range(8):
        a = TAU * (k + .5) / 8
        out, side = ring(a, 1.0, 0.0), ring(a + np.pi / 2, 1.0, 0.0)
        s.plank(ring(a, wide, (high + top) / 2), (.26, top - high, .24), kind="stone", tint=masonry.CHALK, axes=np.stack([side, Y, out]), warp=.002)
        a = TAU * k / 8
        out, side = ring(a, 1.0, 0.0), ring(a + np.pi / 2, 1.0, 0.0)
        mid, w = ring(a, wide * np.cos(TAU / 16) - .02, (high + top) / 2), wide * np.sin(TAU / 16) * 2 - .22
        h = top - high - .16
        glaze(s, mid, side, out, w, h, 1.0)
        for x in (-w / 6, w / 6):
            s.plank(mid + side * x + out * .03, (.035, h, .04), kind="brass", tint=BRONZE * .7, axes=np.stack([side, Y, out]), warp=.001)
        s.plank(mid + out * .03, (w, .035, .04), kind="brass", tint=BRONZE * .7, axes=np.stack([side, Y, out]), warp=.001)
        s.plank(ring(a, wide * np.cos(TAU / 16) + .02, high + .05), (w + .1, .14, .26), kind="stone", tint=masonry.CHALK * .96, axes=np.stack([side, Y, out]), warp=.002)
    s.lathe("stone", (0, 0, 0), [(top - .06, wide - .02), (top + .02, wide + .20), (top + .12, wide + .26), (top + .18, wide + .16)], masonry.CHALK, 48, fine=2)
    s.lathe("brass", (0, 0, 0), [(top + .14, wide + .22), (top + .20, wide + .32), (top + .27, wide + .33), (top + .31, wide + .22)], BRONZE, 48, fine=3)
    dome = [(top + .28, wide + .24), (top + .62, wide + .04), (top + .98, wide - .44), (top + 1.22, wide - .98), (top + 1.36, .30)]
    s.lathe("brass", (0, 0, 0), dome, lambda h, a: patina(s, a, h * 1.6 + 40, 2.0), 48, fine=6, wave=lambda h, a: 1 + .012 * np.abs(np.cos(a * 4)) ** .5)
    for k in range(8):
        a = TAU * k / 8
        s.tube("brass", [ring(a, q + .02, h) for h, q in dome], .055, BRONZE, 7, .14, flat=.8)
    peak = top + 1.34
    s.lathe("brass", (0, 0, 0), [(peak - .04, .34), (peak + .06, .36), (peak + .13, .20), (peak + .20, .13), (peak + .30, .22), (peak + .46, .30), (peak + .62, .22), (peak + .70, .10), (peak + .84, .055), (peak + 1.30, .040)], GOLD * .95, 28, fine=4)
    star(s, np.array([0, peak + 1.30, 0]), -bodies.FORWARD * np.array([1, 0, 1]))             # 顶上的八角星正对镜头


class Mossy:
    """把料石并进砌体那一堆：跟别的屋身同一种石色、同样长苔。"""

    def __init__(self, piles, moss=.24, sid="G"):
        self.pile, self.moss = piles("stone", sid), moss

    def add(self, p, n, t, tint, uv, ao):
        self.pile.add(p, n, t, tint, ao, self.moss)


def chip(pile, s, low, high, tint):
    """一块料石：上下两圈角点，一面一个法线。"""
    tri = bodyprops.hewn(low, high)
    n = np.repeat(unit(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]))[:, None], 3, 1).reshape(-1, 3)
    p = tri.reshape(-1, 3)
    pile.add(s.to(p), s.way(n), np.arange(len(p)).reshape(-1, 3), tint, np.zeros((len(p), 2)), .62 + .36 * (p[:, 1] - p[:, 1].min()) / max(np.ptp(p[:, 1]), 1e-6))


def banner(s):
    """西南门楣上的青旗：两根铁撑挑出一根车木横杆，燕尾旗锁金边、绣一颗八角星，下半截随风摆。"""
    a = np.radians(222)
    out, side = ring(a, 1.0, 0.0), ring(a + np.pi / 2, 1.0, 0.0)
    mid = ring(a, 11.06, 7.06)
    s.rod([mid - side * 1.46, mid, mid + side * 1.46], .068, "Sky_WoodDark", sides=11)
    for e in (-1, 1):
        s.lathe("brass", mid + side * e * 1.44, [(-.05, .080), (0, .105), (.03, .085), (.06, .060), (.10, .105), (.17, .135), (.25, .115), (.31, .050), (.35, .004)], GOLD * .80, 18, axis=side * e, fine=2)
        root = ring(a, 10.26, 7.02) + side * e * 1.12
        s.tube("brass", [root - Y * .42, root + out * .30 - Y * .34, root + out * .62 - Y * .14, root + out * .80], .030, IRON * 1.5, 7, .10)
        s.tube("brass", [root, root + out * .80], .030, IRON * 1.5, 7, .20)
        s.plank(root - Y * .20 - out * .01, (.13, .62, .040), kind="brass", tint=IRON * 1.4, axes=np.stack([side, Y, out]), warp=.001)
    top, half, drop = mid[1] - .08, 1.14, 2.50
    u, q = np.meshgrid(np.linspace(-1, 1, 45), np.linspace(0, 1, 56))
    low = drop - .46 * (1 - np.abs(u))                                                         # 燕尾：中间缺一块
    y = q * low
    ripple = .035 * np.sin(u * 5.2 + 1.0) * q + .020 * np.sin(q * 7) * q
    p = mid + side * (u * half)[..., None] + out * (.075 + ripple)[..., None] - Y * (y + .08)[..., None]
    x, h = u * half, 1.02 - y                                                                  # 星心在旗面上部
    r, w = np.hypot(x, h), np.arctan2(x, h)
    point = np.abs((w / (TAU / 8) + .5) % 1 - .5) * 2
    long = np.abs((w / (TAU / 4) + .5) % 1 - .5) < .25
    gilt = (r < np.where(long, .52, .36) * (1 - point) + .115 * point + .02) & (r > .05) | (np.abs(r - .66) < .022)
    edge = (np.abs(u) > .925) | (q < .035) | (low - y < .085)
    tint = np.where((gilt | edge)[..., None], np.array([.92, .70, .36]), np.array([.105, .270, .262]) * (1 - .16 * q[..., None]))
    with s.flutter(top - .30, drop, .16):
        s.sheet(p, tint, .014)
    for k in np.linspace(-1.02, 1.02, 9):                                                       # 穿在杆上的布襻
        at = mid + side * k
        w = np.linspace(0, TAU, 13)[:-1]
        s.tube("cloth", at + (np.cos(w) * .082)[:, None] * out + (np.sin(w) * .082)[:, None] * Y, .016, np.array([.92, .70, .36]), 5, .05, loop=True, flat=2.6)


def star(s, centre, look, size=1.0):
    """八角星：长短两组尖，中间厚、四边薄，两面都起脊。"""
    look = unit(look)
    side = np.cross(Y, look)
    spike = [np.array([np.sin(TAU * k / 16), np.cos(TAU * k / 16)]) * size * ((.62 if k % 4 == 0 else .40) if k % 2 == 0 else .165) for k in range(16)]
    for z in (1, -1):
        for k in range(16):
            p, q = spike[k], spike[(k + 1) % 16]
            v = np.array([centre + look * .10 * size * z, centre + side * p[0] + Y * p[1], centre + side * q[0] + Y * q[1]])
            n = unit(np.cross(v[1] - v[0], v[2] - v[0]))
            n = n * np.sign(n @ look * z)
            t = np.array([[0, 1, 2]]) if np.cross(v[1] - v[0], v[2] - v[0]) @ n > 0 else np.array([[0, 2, 1]])
            s.add("brass", v, np.tile(n, (3, 1)), t, GOLD * (1.12 if k % 2 else .92))


def compass(deg):
    """朝某个方位的标架：朝外、沿墙。"""
    a = np.radians(deg)
    out = np.array([np.sin(a), 0, np.cos(a)])
    return out, np.cross(Y, out)


def built(piles, kind, deg, low, high, y0, y1, key):
    """鼓墙外头的一块砌体：low、high 是上下两头的 (里, 外, 左, 右)。kind：stone 料石、clay 小砖、plaster 灰墙。"""
    out, side = compass(deg)
    ring4 = lambda q, y: [AT + out * a + side * b + Y * y for a, b in ((q[0], q[2]), (q[1], q[2]), (q[1], q[3]), (q[0], q[3]))]
    tri = bodyprops.hewn(ring4(low, y0), ring4(high, y1))
    shell = bodies.Shell(0, kind, tri, None, np.full(len(tri), 9.0), np.ones(3))
    dict(stone=bodies.stonework, clay=bodies.brickwork, plaster=bodies.plasterwork)[kind](piles, "G", "WorkshopDome", shell, ("built", key))


def pilasters(piles, rim):
    """七根壁柱：料石脚、一截清水砖、石腰线、灰墙柱身，顶上砖帽。尺寸照旧件逐段量的。"""
    for deg in (160.0, 104.4, 284.1, 203.5, 240.1):
        r = float(around(rim, np.radians(deg)))
        for i, (kind, low, high, y0, y1) in enumerate((("stone", (-.2, 1.14, -.97, .97), (-.2, .93, -.76, .76), -.05, 1.50), ("clay", (-.2, .60, -.50, .50), (-.2, .58, -.49, .49), 1.50, 4.30),
                                                       ("stone", (-.2, .66, -.56, .56), (-.2, .64, -.55, .55), 4.30, 4.66), ("plaster", (-.2, .38, -.38, .38), (-.2, .38, -.38, .38), 4.66, 7.62),
                                                       ("stone", (-.2, .46, -.46, .46), (-.2, .50, -.50, .50), 7.62, 7.84), ("clay", (-.2, .46, -.46, .46), (-.2, .46, -.46, .46), 7.84, 8.50))):
            built(piles, kind, deg, np.add(low, (r, r, 0, 0)), np.add(high, (r, r, 0, 0)), y0, y1, (deg, i))
    for deg in (21.6, 62.5):                                                                 # 东北面两根矮墩粗脚的
        r = float(around(rim, np.radians(deg)))
        for i, (kind, low, high, y0, y1) in enumerate((("stone", (-.2, 1.68, -1.16, 1.15), (-.2, 1.20, -1.04, 1.05), -.05, 1.38), ("plaster", (-.2, .78, -.48, .48), (-.2, .56, -.40, .40), 1.38, 7.62),
                                                       ("stone", (-.2, .64, -.48, .48), (-.2, .66, -.52, .52), 7.62, 7.84), ("clay", (-.2, .60, -.50, .50), (-.2, .60, -.50, .50), 7.84, 8.50))):
            built(piles, kind, deg, np.add(low, (r, r, 0, 0)), np.add(high, (r, r, 0, 0)), y0, y1, (deg, i))


def plinth(s, piles, rim, gone, shell):
    """墙脚：三皮料石一层比一层收进去，顶上压一圈盖石，门洞处断开。每一皮的外沿都照旧件在那个高度的半径走——旧墙脚比墙身多伸出半米多，做窄了人会撞在空气上。"""
    pile, cols = Mossy(piles, .34), gone.shape[1]
    foot = [survey(shell, y0, y1) for y0, y1 in ((.02, .46), (.58, .94), (1.02, 1.40))]
    for k, (y0, y1, path, lip, size) in enumerate(((-.06, .49, foot[0], 0.0, 1.10), (.50, .96, foot[1], 0.0, .96), (.97, 1.33, foot[2], -.03, 1.02), (1.335, 1.47, foot[2], .035, 1.55))):
        count = int(round(TAU * 10.9 / size))
        edge = (np.arange(count) + s.rng.uniform(-.17, .17, count) + .5 * (k % 2)) * TAU / count
        for i in range(count):
            a0, a1 = edge[i] + .0012, (edge[i + 1] if i + 1 < count else edge[0] + TAU) - .0012
            j = np.arange(int(a0 / TAU * cols), int(a1 / TAU * cols) + 1) % cols
            if gone[:2][:, j].mean() > .5:
                continue
            out = s.rng.uniform(-.014, .014) + lip
            quad = lambda more, y, rise=0.0: [ring(a0, float(around(rim, a0 % TAU)) - .12, y + rise), ring(a0, float(around(path, a0 % TAU)) + more, y),
                                              ring(a1, float(around(path, a1 % TAU)) + more, y), ring(a1, float(around(rim, a1 % TAU)) - .12, y + rise)]
            chip(pile, s, quad(out, y0), quad(out - (.045 if k == 3 else .022), y1, .05 if k == 3 else 0.0), masonry.tone(s.rng, masonry.LIME * (.97 if k == 3 else .90), .08))


def portals(s, piles, old, m):
    """东南的拱门廊、西南的大门：石拱照旧件砌，门扇重做。"""
    for number, deg, plane, wide, tall, spring, sill in ((7, 132, 11.295, 2.62, 3.62, 3.05, .91), (8, 222, 9.965, 2.62, 3.34, 2.74, .95)):
        out, side = compass(deg)
        arch = old[number]
        front = max(float(((f.c - AT) @ out)) for f in arch.parts if f.n @ out > .9)
        bodies.stonework(piles, "G", "WorkshopDome", arch, ("portal", number), [f for f in arch.parts if not (f.n @ out > .9 and (f.c - AT) @ out < front - .25)])
        bodyprops.door(piles, "G", AT + out * plane + side * .04 + Y * sill, out, wide, tall, ("portal", number), spring, 2)
    out, side = compass(132)
    for x in (-2.62, 2.78):                                                                  # 门两边各一盏铁灯，从墙上挑出来
        c = AT + out * 10.46 + side * x + Y * 3.42
        bodyprops.sconce(piles, "G", bodyprops.hewn(*[[c + Y * y + np.array([i, 0, j]) * .15 for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for y in (0, .4)]), ("portal", "lamp", x))
        s.tube("brass", [c - AT - out * .60 + Y * .34, c - AT - out * .34 + Y * .64, c - AT + Y * .68, c - AT + Y * .50], .022, IRON * 1.7, 7, .06)
        s.plank(c - AT - out * .53 + Y * .36, (.15, .30, .05), kind="brass", tint=IRON * 1.6, axes=np.stack([side, Y, out]), warp=.001)
    step = old[6]                                                                            # 门前的石台、旁边的矮墩
    bodies.stonework(piles, "G", "WorkshopDome", step, ("portal", 6), [f for f in step.parts if f.tri[..., 1].max() < AT[1] + 1.5 and -1.6 < ((f.c - AT) @ side) < 1.8])
    for i, (r1, x0, x1) in enumerate(((11.25, -3.09, -1.42), (12.56, 1.58, 2.93))):          # 门两边的石墩，压一块盖石
        built(piles, "stone", 132, (9.6, r1, x0, x1), (9.6, r1 - .10, x0 + .03, x1 - .03), -.05, 1.20, ("pier", i))
        built(piles, "stone", 132, (9.6, r1 + .02, x0 - .05, x1 + .05), (9.6, r1 - .01, x0 - .03, x1 + .03), 1.20, 1.36, ("pier", "cap", i))


def stairs(s, piles, shell, deg=222):
    """西南门前的圆弧台阶：最上一层铺石板，下面两级一块块弧形踏步石，立面砌到底。"""
    out, side = compass(deg)
    flat = [f for f in shell.parts if f.n[1] > .9 and f.area > .3]
    hulls = []
    for y in (.95, .63, .33):
        q = np.concatenate([(f.tri.reshape(-1, 3) - AT)[:, [0, 2]] for f in flat if abs(f.tri[..., 1].mean() - AT[1] - y) < .07])
        hulls.append(sg.MultiPoint(q).convex_hull if not hulls else sg.MultiPoint(np.concatenate([q, np.array(hulls[-1].exterior.coords)])).convex_hull)
    heart = out[[0, 2]] * 9.3
    pile = Mossy(piles, .24)

    def reach(shape, a):
        d = np.array([np.sin(a) * side[0] + np.cos(a) * out[0], np.sin(a) * side[2] + np.cos(a) * out[2]])
        hit = shape.exterior.intersection(sg.LineString([heart, heart + d * 9]))
        far = max((np.hypot(*(np.array(p.coords[0]) - heart)) for p in getattr(hit, "geoms", [hit]) if not p.is_empty), default=1.0)
        return heart + d * far, d
    for k in range(3):
        y, count = (.95, .63, .33)[k], (0, 9, 11)[k]
        low = -.06 if k == 2 else (.95, .63, .33)[k] - .36
        if not count:
            continue
        cut = np.linspace(-1.46, 1.46, count + 1)
        for a0, a1 in zip(cut[:-1] + .008, cut[1:] - .008):
            (p0, d0), (p1, d1) = reach(hulls[k], a0), reach(hulls[k], a1)
            (q0, _), (q1, _) = reach(hulls[k - 1], a0), reach(hulls[k - 1], a1)
            foot = [q0 - d0 * .10, p0, p1, q1 - d1 * .10]
            top = [q0 - d0 * .10, p0 - d0 * .028, p1 - d1 * .028, q1 - d1 * .10]
            chip(pile, s, [np.array([v[0], low, v[1]]) for v in foot], [np.array([v[0], y + s.rng.uniform(-.006, .006), v[1]]) for v in top], masonry.tone(s.rng, masonry.CHALK * .92, .07))
    count = 8                                                                                # 平台的边石和立面
    cut = np.linspace(-1.46, 1.46, count + 1)
    for a0, a1 in zip(cut[:-1] + .008, cut[1:] - .008):
        (p0, d0), (p1, d1) = reach(hulls[0], a0), reach(hulls[0], a1)
        foot = [p0 - d0 * .42, p0, p1, p1 - d1 * .42]
        top = [p0 - d0 * .42, p0 - d0 * .028, p1 - d1 * .028, p1 - d1 * .42]
        chip(pile, s, [np.array([v[0], .58, v[1]]) for v in foot], [np.array([v[0], .955, v[1]]) for v in top], masonry.tone(s.rng, masonry.CHALK * .92, .07))
    inner = sg.Polygon([reach(hulls[0], a)[0] - reach(hulls[0], a)[1] * .43 for a in np.linspace(-1.46, 1.46, 25)] + [heart - out[[0, 2]] * .6]).buffer(0)
    move = shapely.affinity.translate(inner, AT[0], AT[2])
    masonry.floor(piles("stone", "G"), shapely.affinity.translate(hulls[0].buffer(-.05), AT[0], AT[2]), AT[1] + .90)          # 石缝的底子，不然能从缝里看穿
    for i, piece in enumerate(flagstones(move, side[[0, 2]], .74, s.rng)):
        masonry.slabs(piles("stone", "G"), piece, AT[1] + .95, ("dome", "landing", i), base=masonry.CHALK * .92, gap=.012, bevel=.022, drop=.10, moss=.22, sink=.008, spread=.07)


def flagstones(shape, along, size, rng):
    """把一块台面切成错缝的方石板。"""
    along = np.asarray(along, float) / np.linalg.norm(along)
    across = np.array([-along[1], along[0]])
    c = np.array(shape.exterior.coords)
    u, v = c @ along, c @ across
    rows, y, k = [], v.min(), 0
    while y < v.max():
        h = size * rng.uniform(.82, 1.12)
        x = u.min() - rng.uniform(.1, .9) * size
        while x < u.max():
            w = size * rng.uniform(.9, 1.55)
            cell = sg.Polygon([along * a + across * b for a, b in ((x, y), (x + w, y), (x + w, y + h), (x, y + h))]).intersection(shape)
            rows += [g for g in getattr(cell, "geoms", [cell]) if g.geom_type == "Polygon" and g.area > .02]
            x += w
        y, k = y + h, k + 1
    return rows


def canopy(s, piles):
    """南边的披檐工棚：一面坡瓦顶、三根柱子、横梁和椽子，底下一张工作台、一只桶、一口箱子、一盏挂灯。"""
    w = lambda x, z, y: np.array([x - AT[0], y, z - AT[2]])                                   # 旧件的世界位置换成局部
    low, high = 3.36, 4.38
    a, b, c, d = w(186.26, 73.10, low), w(191.56, 74.22, low), w(190.84, 77.62, high), w(188.16, 77.06, high)
    n = unit(np.cross(c - a, b - a))
    n = n if n[1] > 0 else -n
    b, c, d = (q - n * ((q - a) @ n) for q in (b, c, d))                                      # 四个角压到一个平面上
    run, fall = unit(b - a), unit(np.cross(n, b - a))
    fall = fall if fall[1] > 0 else -fall
    tri = np.array([[a, b, c], [a, c, d]]) + AT
    tri = tri if np.cross(tri[0, 1] - tri[0, 0], tri[0, 2] - tri[0, 0]) @ n > 0 else tri[:, ::-1]
    bodies.tilework(piles, "G", "WorkshopDome", bodies.Shell(0, "clay", tri, None, np.full(2, 9.0), np.ones(3)), ("canopy", 0))
    axes = np.stack([run, n, fall])
    edge = lambda u, v, lift: a + run * u + fall * v + n * lift
    wide, deep = float((b - a) @ run), float((c - a) @ fall)
    lean = float((d - a) @ run)                                                              # 左边是斜切的
    for q in np.arange(.12, deep, .52):                                                      # 望板
        x0 = lean * (q + .26) / deep
        s.plank(edge((x0 + wide) / 2, q + .22, -.075), (wide - x0, .045, .50), "Sky_WoodDark", axes=axes, warp=.003)
    for u in np.linspace(.35, wide - .16, 8):                                                # 椽子
        v1 = deep if u > lean else deep * u / max(lean, 1e-6)
        if v1 < .6:
            continue
        s.plank(edge(u, v1 / 2 - .10, -.155), (v1 + .20, .12, .095), "Sky_Wood", axes=np.stack([fall, n, run]), warp=.003)
    for p, q in ((edge(-.02, -.02, -.02), edge(lean - .02, deep, -.02)), (edge(wide + .02, -.02, -.02), edge(wide + .02, deep, -.02))):       # 两边的封檐板
        t = unit(q - p)
        s.plank((p + q) / 2, (float(np.linalg.norm(q - p)), .21, .05), "Sky_Wood", axes=np.stack([t, n, np.cross(t, n)]), warp=.003)
        for k in np.arange(.14, float(np.linalg.norm(q - p)) - .05, .34):                    # 压边的筒瓦
            m = p + t * k + n * .115
            s.lathe("fruit", m - t * .19, [(0, .085), (.02, .105), (.33, .088), (.35, .070)], np.array([.335, .140, .065]) * s.rng.uniform(.82, 1.2), 12, axis=t, fine=1)
    posts = ((187.05, 73.69, .0, .36), (188.75, 73.97, 1.20, .33), (190.65, 74.44, .0, .36))
    top = low - .30
    beam = [w(x, z, top) for x, z, _, _ in posts]
    t = unit(beam[-1] - beam[0])
    s.plank((beam[0] + beam[-1]) / 2, (float(np.linalg.norm(beam[-1] - beam[0])) + .95, .24, .22), "Sky_Wood", axes=np.stack([t, Y, np.cross(t, Y)]), warp=.005)
    for x, z, y0, k in posts:
        s.plank(w(x, z, (y0 + top - .12) / 2), (k, top - .12 - y0, k), "Sky_WoodDark", axes=np.stack([t, Y, np.cross(t, Y)]), warp=.005)
        if y0 < .5:
            s.plank(w(x, z, .10), (k + .26, .30, k + .26), kind="stone", tint=masonry.LIME * .96, axes=np.stack([t, Y, np.cross(t, Y)]), warp=.006)
        for e in (-1, 1):
            p, q = w(x, z, top - .95) + t * e * (k / 2 - .02), w(x, z, top - .06) + t * e * .78
            r = unit(q - p)
            s.plank((p + q) / 2, (float(np.linalg.norm(q - p)), .12, .11), "Sky_Wood", axes=np.stack([r, np.cross(np.cross(t, Y), r), np.cross(t, Y)]), warp=.003)
    # 桌：两块厚板、四条腿、一层搁板，台面上一盘绳、一只罐、一把锤
    f = np.stack([t, Y, np.cross(t, Y)])
    m = w(186.20, 74.78, 0)
    for e in (-1, 1):
        s.plank(m + f[2] * e * .30 + Y * 1.18, (1.62, .09, .58), "Sky_WoodLight", axes=f, warp=.006)
        for k in (-1, 1):
            s.plank(m + t * k * .68 + f[2] * e * .46 + Y * .57, (.13, 1.14, .13), "Sky_WoodDark", axes=f, warp=.004)
    s.plank(m + Y * .40, (1.42, .05, .86), "Sky_Wood", axes=f, warp=.005)
    wares.rope_coil(s, m + t * -.42 + f[2] * .12 + Y * 1.225, .24)
    s.lathe("fruit", m + t * .10 + f[2] * -.20 + Y * 1.225, [(0, .02), (0, .085), (.10, .125), (.20, .10), (.25, .062), (.29, .075), (.285, .058), (.22, .05)], np.array([.20, .30, .31]), 20)
    s.plank(m + t * .52 + f[2] * .10 + Y * 1.262, (.46, .045, .045), "Sky_WoodLight", axes=np.stack([unit(t + f[2] * .5), Y, unit(f[2] - t * .5)]), warp=.002)
    h = m + t * .52 + f[2] * .10 + unit(t + f[2] * .5) * .23 + Y * 1.272
    s.plank(h, (.20, .085, .085), kind="brass", tint=IRON * 2.0, axes=np.stack([unit(f[2] - t * .5), Y, unit(t + f[2] * .5)]), warp=.001)
    wares.keg(s, w(190.30, 74.98, 0), .80, 1.17, count=22, lid=.05)                           # 旧件是一只一米七宽的大桶，做小了人会撞在桶外的空气上
    # 挂灯
    c = w(189.70, 74.20, 0)
    s.tube("brass", [c + Y * (top - .10), c + Y * (top - .52)], .014, IRON * 1.7, 6, .1)
    bodyprops.sconce(piles, "G", bodyprops.hewn(*[[c + AT + Y * y + np.array([i, 0, j]) * .15 for i, j in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for y in (top - 1.04, top - .60)]), ("canopy", "lamp"))


def lumber(s):
    """东南门边一垛木料：三层，往上一层比一层短。"""
    out, side = compass(132)
    axes = np.stack([side, Y, out])
    for k, (y0, y1, far) in enumerate(((.0, .56, 12.98), (.56, .90, 12.50), (.90, 1.25, 11.93))):
        rows = 2 if k == 0 else 1
        n = max(2, int(round((far - 11.20) / .30)))
        cut = np.linspace(11.20, far, n + 1)
        for r in range(rows):
            h = (y1 - y0) / rows
            for x0, x1 in zip(cut[:-1], cut[1:]):
                slip = s.rng.uniform(-.06, .06)
                s.plank(out * (x0 + x1) / 2 + side * (-2.05 + slip) + Y * (y0 + h * (r + .5)), (1.50, h - .014, x1 - x0 - .016), ("Sky_Wood", "Sky_WoodLight", "Sky_WoodDark")[int(s.rng.integers(0, 3))], axes=axes, warp=.006)
    for x in (-2.55, -1.55):                                                                 # 垫木与绑绳
        s.plank(out * 12.1 + side * x + Y * .02, (1.7, .08, .12), "Sky_WoodDark", axes=np.stack([out, Y, side]), warp=.003)


def signboard(s):
    """东南门廊顶上伸出来的招牌：木杆斜撑，底下吊一块星牌。"""
    out, side = compass(132)
    axes = np.stack([out, Y, side])
    s.plank(out * 10.73 + side * .45 + Y * 6.26, (.42, 2.86, .27), "Sky_WoodDark", axes=axes, warp=.004)
    s.plank(out * 11.40 + side * .45 + Y * 7.56, (3.70, .22, .20), "Sky_Wood", axes=axes, warp=.006)
    a, b = out * 10.92 + side * .45 + Y * 5.75, out * 12.15 + side * .45 + Y * 7.46
    run = unit(b - a)
    s.plank((a + b) / 2, (float(np.linalg.norm(b - a)), .16, .13), "Sky_Wood", axes=np.stack([run, np.cross(side, run), side]), warp=.004)
    for x in (10.75, 12.10):
        s.plank(out * x + side * .45 + Y * 7.56, (.09, .245, .225), kind="brass", tint=IRON * 1.6, axes=axes, warp=.001)
    c = out * 12.98 + side * .45
    s.plank(c + Y * 7.40, (1.24, .09, .09), kind="brass", tint=IRON * 1.7, axes=np.stack([side, Y, out]), warp=.002)
    for x in (-.46, .46):
        s.tube("brass", [c + side * x + Y * 7.38, c + side * x + Y * 7.02], .018, IRON * 1.9, 6, .10)
    face = np.stack([side, Y, out])
    for k in range(5):                                                                       # 八角牌：五条竖板，外圈一道铜边
        x = (k - 2) * .27
        high = 1.32 if abs(k - 2) < 2 else .86
        s.plank(c + side * x + Y * 6.34, (.262, high, .07), "Sky_Wood", tint=.92 + .05 * (k % 2), axes=face, warp=.002)
    edge = [np.array(q) for q in ((-.40, .67), (.40, .67), (.68, .44), (.68, -.44), (.40, -.67), (-.40, -.67), (-.68, -.44), (-.68, .44), (-.40, .67))]
    for z in (.045, -.045):
        s.tube("brass", [c + side * q[0] + Y * (6.34 + q[1]) + out * z for q in edge], .030, BRONZE * .95, 6, .3, straight=True)
    star(s, c + Y * 6.34 + out * .05, out, .86)


def glaze(s, mid, side, out, w, h, lit):
    """一块平玻璃（材质 pane：uv 铺满，顶点色 r 随机、gb 宽高、a 屋里的灯）。"""
    p = np.array([mid + side * x * w / 2 + Y * y * h / 2 for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
    t = np.array([(0, 1, 2), (0, 2, 3)])
    t = t if np.cross(p[1] - p[0], p[2] - p[0]) @ out > 0 else t[:, ::-1]
    c = np.tile([s.rng.random(), np.clip(w / 4, 0, 1), np.clip(h / 4, 0, 1), lit], (4, 1))
    s.rows.setdefault("pane", []).append((geo.pack(s.to(p), np.tile(s.way(out), (4, 1)), c, np.array([(0, 0), (1, 0), (1, 1), (0, 1.)]), np.ones(4)), t))


def drum(s, wall, tri, y1, frames=()):
    """鼓墙：弧面灰墙（窗洞照旧墙留空），墙脚一圈石脚。"""
    ys = np.r_[0, np.linspace(.9, y1, 34)]
    cols = 360
    gone = holes(tri, wall, ys, cols)
    ca, cy = np.meshgrid(np.arange(cols + 1) / cols * TAU, ys)
    spot = ring(ca, around(wall, ca), cy)
    for f in frames:                                                                          # 大窗的洞照新窗开，正好让石框盖住边
        near = np.abs((ca[0, :-1] - np.arctan2(f.out[0], f.out[2]) + np.pi) % TAU - np.pi) < .42
        u, v = spot @ f.side - f.mid, spot[..., 1]
        inside = (np.abs(u) < f.w + .02) & (v > f.low - .02) & (v < f.arch(u) + .02)
        inside = inside[:-1, :-1] | inside[1:, :-1] | inside[:-1, 1:] | inside[1:, 1:]
        gone = np.where(near[None], inside, gone)
    a = np.arange(cols + 1) / cols * TAU
    aa, yy = np.meshgrid(a, ys)
    p = ring(aa, around(wall, aa) + .012, yy)
    n = unit(ring(aa, 1.0, 0.0))
    along = aa * wall.mean()
    cloud = s.noise.at(along / 1.9, yy / 1.3) * .6 + s.noise.at(along / .7 + 17, yy / .9) * .4
    drip = np.clip(s.noise.at(along / .33 + 5, yy / 3.5) + .12, 0, 1) * np.exp(-(y1 - yy) / 1.6)
    splash = np.exp(-np.clip(yy - .8, 0, 9) / .55)
    c = PLASTER * (1 + .11 * cloud)[..., None] * (1 - .24 * drip[..., None] * np.array([.8, 1.0, 1.25]))
    c = c + (np.array([.36, .30, .19]) - c) * np.clip(splash * .5, 0, .6)[..., None]
    ao = np.clip(1 - .45 * np.exp(-(y1 - yy) / .45) - .18 * splash, .3, 1)
    i, j = np.nonzero(~gone)
    q = i * (cols + 1) + j
    t = np.concatenate([np.stack([q, q + 1, q + cols + 1], -1), np.stack([q + 1, q + cols + 2, q + cols + 1], -1)])
    p, n = p.reshape(-1, 3), n.reshape(-1, 3)
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ n[t[0, 0]] < 0:
        t = t[:, ::-1]
    used, back = np.unique(t, return_inverse=True)
    v = geo.pack(s.to(p[used]), s.way(n[used]), np.concatenate([np.clip(c.reshape(-1, 3)[used] / 2, 0, 1), np.zeros((len(used), 1))], 1), np.stack([along.reshape(-1)[used], yy.reshape(-1)[used]], -1), ao.reshape(-1)[used])
    s.rows.setdefault("wall", []).append((v, back.reshape(-1, 3)))
    return gone, ys


def moulding(s, kind, path, shape, tint, shade=1.0):
    """沿檐口一圈的线脚：path 每一度的半径，shape [(离墙多远, 高)] 从下往上。"""
    a = np.arange(0, FINE + 1, 3) / FINE * TAU
    shape = np.asarray(shape, float)
    p = np.stack([ring(a, around(path, a) + x, y) for x, y in shape])
    d = np.gradient(shape, axis=0)
    n = np.stack([ring(a, v[1], 0.0) - Y * v[0] for v in d])
    grime = 1 + .10 * s.noise.at(a[None] * 9 / .8, shape[:, 1:2] * 3.0)
    c = np.asarray(tint, float) * (grime * shade)[..., None]
    ao = np.linspace(.62, 1.0, len(shape))[:, None] * np.ones((1, len(a)))
    s.face(kind, p, c, np.stack(np.broadcast_arrays(a[None] * path.mean(), np.r_[0, np.cumsum(np.linalg.norm(np.diff(shape, axis=0), axis=1))][:, None]), -1), ao, out=n, wrap=True)


class Frame:
    """一扇大拱窗的标架：朝外、沿墙、窗心、半宽、上下沿、起拱。"""

    def __init__(self, shell):
        tri = shell.tri
        f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        f = f[np.argmax(np.linalg.norm(f, axis=1))]                                           # 正反两张贴在一起，加起来会抵消
        q = tri.reshape(-1, 3) - AT
        out = unit(f * np.array([1, 0, 1]))
        self.out = out if out @ (q.mean(0) * np.array([1, 0, 1])) > 0 else -out
        self.side = np.cross(Y, self.out)
        x, y, self.z = q @ self.side, q[:, 1], float((q @ self.out).max())
        self.mid = (x.min() + x.max()) / 2
        self.w, self.low, self.high = float(np.ptp(x)) / 2, float(y.min()), float(y.max())
        self.rise = min(self.w, (self.high - self.low) * .45)
        self.spring = self.high - self.rise

    def arch(self, u):
        return self.spring + self.rise * np.sqrt(np.clip(1 - (np.asarray(u) / self.w) ** 2, 0, 1))


def windows(s, piles, f, rim, wide=.36):
    """大拱窗：旧玻璃原位换真玻璃，外面一圈券石、窗台，窗棂重做。石框从玻璃一直做到墙面外头。"""
    out, side, mid, w, low, high, rise, spring, arch = f.out, f.side, f.mid, f.w, f.low, f.high, f.rise, f.spring, f.arch
    base = out * f.z + side * mid

    def proud(corner, more):
        """石头朝外伸到墙面外头 more 米：墙是弧的，每块不一样。"""
        u = np.array([c[0] for c in corner]) + mid
        r = float(around(rim, np.arctan2(out[0], out[2])))
        return float(np.sqrt(r * r - u * u).max()) - f.z + more
    u = np.linspace(-w, w, 25)
    ys = np.stack([np.full(25, low), np.maximum(arch(u), spring)], 0)
    p = np.stack([base + side * u[:, None] + Y * ys[k][:, None] + out * .012 for k in range(2)])
    v = np.stack([(u + w) / (2 * w), np.zeros(25)], -1), np.stack([(u + w) / (2 * w), (ys[1] - low) / (high - low)], -1)
    n = np.tile(out, (50, 1))
    i = np.arange(24)
    t = np.concatenate([np.stack([i, i + 1, i + 25], -1), np.stack([i + 1, i + 26, i + 25], -1)])
    pts = p.reshape(-1, 3)
    t = t if np.cross(pts[1] - pts[0], pts[25] - pts[0]) @ out > 0 else t[:, ::-1]
    c = np.tile([s.rng.random(), np.clip(w / 4, 0, 1), np.clip((high - low) / 8, 0, 1), .95], (50, 1))
    s.rows.setdefault("pane", []).append((geo.pack(s.to(pts), s.way(n), c, np.concatenate(v), np.ones(50)), t))
    axes = np.stack([side, Y, out])
    for k in range(1, 4):                                                                    # 三竖四横
        x0 = -w + 2 * w * k / 4
        top = arch(x0) - .02
        s.plank(base + side * x0 + Y * (low + top) / 2 + out * .05, (.075, top - low, .085), "Sky_WoodDark", axes=axes, warp=.003)
    for k in range(1, 5):
        y0 = low + (spring + rise * .30 - low) * k / 4
        reach = w * np.sqrt(np.clip(1 - max(y0 - spring, 0) ** 2 / rise ** 2, 0, 1)) - .02
        s.plank(base + Y * y0 + out * .045, (reach * 2, .070, .080), "Sky_WoodDark", axes=axes, warp=.003)
    pile = Mossy(piles, .20)
    rng = s.rng
    count = 13                                                                               # 券石
    for k in range(count):
        a0, a1 = np.pi * k / count, np.pi * (k + 1) / count
        key = k == count // 2
        r0, r1, more = 1.0, 1.0 + (wide + (.12 if key else rng.uniform(-.03, .03))) / w, .10 + (.06 if key else rng.uniform(-.02, .02))
        corner = []
        for a, r in ((a0 + .012, r0), (a1 - .012, r0), (a1 - .012, r1), (a0 + .012, r1)):
            corner.append((np.cos(a) * w * r, spring + np.sin(a) * rise * r + (np.sin(a) * (r - 1) * (w - rise))))
        block(pile, s, base, axes, corner, -.05, proud(corner, more), masonry.tone(rng, masonry.LIME * (1.02 if key else .94), .07))
    for e in (-1, 1):                                                                        # 两边的框石
        n = 5
        cut = np.linspace(low - .02, spring, n + 1)
        for k in range(n):
            far = wide + (.10 if k % 2 else -.02)
            x0, x1 = sorted((e * w, e * (w + far)))
            corner = [(x0, cut[k] + .01), (x1, cut[k] + .01), (x1, cut[k + 1] - .01), (x0, cut[k + 1] - .01)]
            block(pile, s, base, axes, corner, -.05, proud(corner, .08 + rng.uniform(-.02, .02)), masonry.tone(rng, masonry.LIME * .94, .07))
    cut = np.linspace(-w - wide - .16, w + wide + .16, 4)                                     # 窗台三块
    for x0, x1 in zip(cut[:-1] + .008, cut[1:] - .008):
        corner = [(x0, low - .24), (x1, low - .24), (x1, low), (x0, low)]
        block(pile, s, base, axes, corner, -.05, proud(corner, .22), masonry.tone(rng, masonry.LIME, .04))


def block(pile, s, base, axes, corner, z0, z1, tint, edge=.028):
    """窗边一块料石：四个角（横、高），从 z0 拉到 z1，朝外那面倒角。"""
    q = np.asarray(corner, float)
    c = q.mean(0)
    small = c + (q - c) * (1 - edge * 2 / np.maximum(np.linalg.norm(q - c, axis=1), .1))[:, None]
    place = lambda xy, z: base * np.array([1, 0, 1]) + xy[:, :1] * axes[0] + np.stack([np.zeros(4), xy[:, 1], np.zeros(4)], -1) + axes[2] * z
    p = np.concatenate([place(small, z1), place(q, z1 - edge), place(q, z0)])
    e = np.roll(q, -1, 0) - np.roll(q, 1, 0)
    side = unit(np.stack([e[:, 1], -e[:, 0]], -1))
    side = side * np.sign(((q - c) * side).sum(1, keepdims=True))
    flat = side[:, :1] * axes[0] + side[:, 1:] * axes[1]
    n = np.concatenate([unit(axes[2] + flat * .15), unit(axes[2] * .6 + flat), flat])
    i, j = np.arange(4), (np.arange(4) + 1) % 4
    t = np.concatenate([[(0, 1, 2), (0, 2, 3)]] + [np.concatenate([np.stack([i + o, i + 4 + o, j + o], -1), np.stack([i + 4 + o, j + 4 + o, j + o], -1)]) for o in (0, 4)])
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = np.where(((f * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)
    pile.add(s.to(p), s.way(n), t, tint, np.zeros((12, 2)), np.r_[np.full(4, .97), np.full(4, .80), np.full(4, .42)])


def main():
    m = geo.load(NAME)
    old = bodies.shells(NAME, 0)
    box = lambda q: (q.tri.reshape(-1, 3).min(0), q.tri.reshape(-1, 3).max(0))
    wall, eave, dome = old[0], old[1], old[2]
    s = Ware(dict(id="WorkshopDome", kind="WorkshopDome", island="G", at=AT, yaw=0.0, scale=1.0))
    rim = survey(wall.tri, 3.0, 8.0)
    edge = survey(eave.tri, 8.4, 9.5)
    # 母线：旧铜皮在各个高度的平均半径
    a, r, y = polar(bodies.fine(dome.tri, .4).reshape(-1, 3))
    top = y.max()
    levels = np.linspace(9.35, top - .25, 9)
    line = [(h, float(np.nanmean([r[(np.abs(y - h) < .22) & (np.abs((a - b + np.pi) % TAU - np.pi) < .2)].max(initial=0) or np.nan for b in np.arange(0, TAU, .4)]))) for h in levels]
    line = [(h, q) for h, q in line if np.isfinite(q)]
    print("鼓墙半径 %.2f–%.2f，檐口 %.2f–%.2f，母线" % (rim.min(), rim.max(), edge.min(), edge.max()), [(round(h, 2), round(q, 2)) for h, q in line])
    span = survey(dome.tri, 9.2, 9.9)
    line[0] = (line[0][0], float(span.mean()))
    piles = bodies.Piles()
    at, tall = cupola(s, span, line)
    crowning(s, piles, line[-1][0] + .10, line[-1][1] + .04)
    glass = [q for q in old if len(q.tri) <= 6 and np.ptp(q.tri.reshape(-1, 3)[:, 1]) > 4 and areas_of(q) > 20]
    assert len(glass) == 2, "两扇大拱窗没认全"
    old[11].kind = "stone"                                                                   # 后屋的石脚，三角数和大小碰巧跟烟囱一样
    for q in old:                                                                            # 贴图太暗被认成玻璃、铁的小件：桌腿、架子
        if q.kind in ("glass", "iron") and q not in glass:
            q.kind = "wood" if areas_of(q) > .5 else "drop"
    frames = [Frame(q) for q in glass]
    gone, ys = drum(s, rim, wall.tri, 8.75, frames)
    plinth(s, piles, rim, gone, wall.tri)
    lip = np.maximum(edge, rim + .25)
    moulding(s, "stone", rim, [(-.02, 8.02), (.05, 8.05), (.08, 8.16), (.05, 8.24), (-.02, 8.27)], masonry.LIME * .96)
    gap = lip - rim
    moulding(s, "stone", rim + gap * .0, [(-.02, 8.46), (.06, 8.50), (.10, 8.62), (.22, 8.74), (.30, 8.86), (.30, 8.96)], masonry.LIME * 1.0)
    moulding(s, "brass", lip, [(-.20, 8.94), (.04, 8.98), (.13, 9.08), (.16, 9.22), (.13, 9.33), (.05, 9.36), (.02, 9.28), (-.10, 9.18), (-.40, 9.16), (-.70, 9.30)], BRONZE * .92)
    for k in range(72):                                                                      # 檐下石齿
        b = TAU * (k + .5) / 72
        out, side = ring(b, 1.0, 0.0), ring(b + np.pi / 2, 1.0, 0.0)
        s.plank(ring(b, around(rim, b) + .10, 8.40), (.26, .22, .20), kind="stone", tint=masonry.LIME * .95, axes=np.stack([side, Y, out]), warp=.002)
    for f in frames:
        windows(s, piles, f, rim)
    signboard(s)
    pilasters(piles, rim)
    portals(s, piles, old, m)
    stairs(s, piles, old[18])
    canopy(s, piles)
    lumber(s)
    banner(s)
    skip = {6, 7, 8, 18, 34, 39, 41, 63, 66} | CANOPY | SCRAPS | {old[0].number, old[1].number, old[2].number} | {q.number for q in glass}
    count = {}
    for q in old:
        low, high = box(q)
        mid = (low + high) / 2
        far = np.hypot(mid[0] - AT[0], mid[2] - AT[2])
        annex = mid[0] < 182 and mid[2] > 92
        if q.number in skip or mid[1] > 29.3 and not annex or q.number in FRAMES:
            continue
        count[q.kind] = count.get(q.kind, 0) + 1
        if annex and high[1] > 27.6 and high[1] < 30 and q.kind != "plaster":                # 后面小屋的铜顶
            c = q.tri.reshape(-1, 3) - AT
            tint = patina(s, np.arctan2(c[:, 0], c[:, 2]), c[:, 1], 3.0) if q.kind != "wood" else np.tile(BRONZE * .9, (len(c), 1))
            s.rows.setdefault("brass", []).append((geo.pack(c + AT, bodies.soften(q.tri).reshape(-1, 3), np.concatenate([np.clip(tint / 2, 0, 1), np.zeros((len(c), 1))], 1), c[:, [0, 2]], np.full(len(c), .9)), np.arange(len(c)).reshape(-1, 3)))
            continue
        if q.kind == "cloth":
            bodyprops.cloth(piles, "G", q.tri, (NAME, 0, q.number), TEAL)
            continue
        bodies.one(piles, "WorkshopDome", "G", q, (NAME, 0, q.number), m)
    print("其余的壳", count)
    rows = {k: list(v) for k, v in s.gather().items()}
    for (kind, _), chunk in piles.chunks().items():
        rows.setdefault(kind, []).extend(chunk)
    for path in (geo.OUT / "mesh").glob("*_G_dome_*.bytes"):
        path.unlink()
    print("dome", {kind: facade.split_cells(kind, "G_dome", chunk) for kind, chunk in rows.items() if chunk})


SCRAPS = {54, 151, 159, 184, 186, 188, 190, 194, 200, 213, 221, 227}                 # 西南门旁旧桶、旧门扇的碎片
CANOPY = {19, 33, 38, 45, 50, 55, 70, 75, 84, 97, 101, 103, 109, 110, 117, 133, 138, 142, 149, 150, 154, 183, 193, 251, 258, 261}   # 披檐底下的零碎：整处重摆
FRAMES = {10, 12, 69, 72, 87, 93}                              # 旧窗框、旧窗棂的壳号：由 windows 重做


def areas_of(shell):
    return float(bodies.areas(shell.tri).sum())


if __name__ == "__main__":
    main()
