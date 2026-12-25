"""生活摆件的造形工具：罐、布、绳、板、木箱、麻袋、杯壶、叶子、原木、车轮……

零件都按摆件自己的坐标造（米，y 朝上，正面朝 -z），由 Set 落到世界里，按材质攒成网格：
wood 木面 / paint 旧漆木（顶点色 = 线性反照率）/ cloth 帆布 / brass 金属 / fruit 釉面与瓜果（反照率）/ stone 石 / soil 园土 / log 树皮 / glow 发光。
镜头里一米约六十像素：一厘米以下的细节看不见，力气花在轮廓、弧面、厚度、缝和深浅上。
"""
import sys
from contextlib import contextmanager
from pathlib import Path

import numpy as np
from scipy.interpolate import RegularGridInterpolator

sys.path.insert(0, str(Path(__file__).resolve().parent))
import carpentry  # noqa: E402
import geo  # noqa: E402
from carpentry import TILE, seed  # noqa: E402
from geo import unit  # noqa: E402
from lifeparts import place  # noqa: E402

X, Y, Z = np.eye(3)
TAU = 2 * np.pi
CANVAS = np.array([.549, .501, .396])                        # 帆布层的平均反照率
# 线性反照率。漆色沿用旧色板的色相，压深一点
TEAL, PALE, DEEP = np.array([.055, .200, .182]), np.array([.190, .385, .345]), np.array([.030, .095, .092])
CORAL, IVORY, LINEN, AMBER = np.array([.500, .125, .070]), np.array([.800, .705, .500]), np.array([.620, .480, .280]), np.array([.780, .430, .095])
INK, TEA = np.array([.030, .022, .018]), np.array([.130, .050, .018])
IRON, STEEL, GOLD, COPPER = np.array([.20, .20, .21]), np.array([.80, .80, .78]), np.array([1.42, .95, .36]), np.array([1.38, .62, .30])


def mix(a, b, k):
    k = np.asarray(k, float)[..., None]
    return np.asarray(a) * (1 - k) + np.asarray(b) * k


def spine(points, step, loop=False, straight=False):
    """过这些点的光滑曲线（向心 Catmull-Rom），按弧长等分；straight 保留折角。返回 (n, 3)，闭合的首尾重合。"""
    p = np.asarray(points, float)
    if len(p) > 2 and not straight:
        q = np.concatenate([p[-1:], p, p[:2]]) if loop else np.concatenate([2 * p[:1] - p[1:2], p, 2 * p[-1:] - p[-2:-1]])
        rows = []
        for a, b, c, d in zip(q, q[1:], q[2:], q[3:]):
            k = np.maximum([np.linalg.norm(b - a) ** .5, np.linalg.norm(c - b) ** .5, np.linalg.norm(d - c) ** .5], 1e-4)
            t0, t1, t2, t3 = 0, k[0], k[0] + k[1], k.sum()
            t = np.linspace(t1, t2, 17)[:-1, None]
            a1, a2, a3 = ((t1 - t) * a + (t - t0) * b) / k[0], ((t2 - t) * b + (t - t1) * c) / k[1], ((t3 - t) * c + (t - t2) * d) / k[2]
            b1, b2 = ((t2 - t) * a1 + (t - t0) * a2) / (t2 - t0), ((t3 - t) * a2 + (t - t1) * a3) / (t3 - t1)
            rows.append(((t2 - t) * b1 + (t - t1) * b2) / k[1])
        p = np.concatenate(rows + [p[:1] if loop else p[-1:]])
    elif loop:
        p = np.concatenate([p, p[:1]])
    at = np.r_[0, np.cumsum(np.linalg.norm(np.diff(p, axis=0), axis=1))]
    n = max(2, int(np.ceil(at[-1] / step)) + 1)
    s = np.linspace(0, at[-1], n)
    if straight:                                             # 折角处的点不能漏
        s = np.unique(np.r_[s, at])
    return np.stack([np.interp(s, at, p[:, k]) for k in range(3)], -1)


def frames(c, loop=False):
    """沿曲线平移的标架：切向、侧、上。"""
    d = np.gradient(c, axis=0)
    if loop:
        d[0] = d[-1] = c[1] - c[-2]
    d = unit(d)
    side = np.zeros_like(c)
    side[0] = unit(np.cross(d[0], X if abs(d[0][1]) > .9 else Y))
    for i in range(1, len(c)):
        side[i] = unit(side[i - 1] - d[i] * (side[i - 1] @ d[i]))
    if loop:                                                 # 转一圈回来对不上的那点角度摊到全程
        a = np.arctan2(np.cross(side[-1], side[0]) @ d[0], side[-1] @ side[0])
        k = (np.arange(len(c)) / (len(c) - 1) * a)[:, None]
        side = side * np.cos(k) + np.cross(d, side) * np.sin(k)
    return d, side, np.cross(d, side)


def lattice(p, wrap=False, loop=False):
    """(行, 列, 3) 的网格面 → 顶点、法线、三角。wrap：首列和末列重合；loop：首行和末行重合。"""
    r, c = p.shape[:2]
    i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing="ij")
    q = (i * c + j).reshape(-1)
    t = np.concatenate([np.stack([q, q + 1, q + c], -1), np.stack([q + 1, q + c + 1, q + c], -1)])
    v = p.reshape(-1, 3)
    f = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    n = np.zeros((r * c, 3))
    for k in range(3):
        np.add.at(n, t[:, k], f)
    n = n.reshape(r, c, 3)
    if wrap:
        n[:, 0] = n[:, -1] = n[:, 0] + n[:, -1]
    if loop:
        n[0] = n[-1] = n[0] + n[-1]
    size = np.linalg.norm(f, axis=1)
    return v, unit(n.reshape(-1, 3)), t[size > 1e-9]


def curve(points, fine=5, sharp=40.0):
    """旋转体的母线 [(高, 半径)]：平滑地加密，转角大于 sharp 度的地方保留棱（那一点写两遍）。返回 [(m, 2)] 各段。"""
    p = np.asarray(points, float)
    d = unit(np.diff(p, axis=0))
    corner = [0] + [i for i in range(1, len(p) - 1) if np.degrees(np.arccos(np.clip(d[i - 1] @ d[i], -1, 1))) > sharp] + [len(p) - 1]
    out = []
    for a, b in zip(corner[:-1], corner[1:]):
        q = p[a:b + 1]
        if len(q) > 2:
            q = np.c_[q, np.zeros(len(q))]
            length = np.linalg.norm(np.diff(q, axis=0), axis=1).sum()
            q = spine(q, length / ((len(q) - 1) * fine))[:, :2]
        out.append(q)
    return out


def spin(v, yaw=0.0, tilt=(0.0, 0.0)):
    """先前后歪、左右歪，再绕竖轴转。"""
    a, b = tilt
    r = np.array([[1, 0, 0], [0, np.cos(a), -np.sin(a)], [0, np.sin(a), np.cos(a)]])
    r = np.array([[np.cos(b), -np.sin(b), 0], [np.sin(b), np.cos(b), 0], [0, 0, 1]]) @ r
    return np.asarray(v, float) @ (np.array([[np.cos(yaw), 0, np.sin(yaw)], [0, 1, 0], [-np.sin(yaw), 0, np.cos(yaw)]]) @ r).T


def ears(q):
    """剪耳朵：把一圈逆时针的轮廓（可以往里凹，不自交）切成三角。"""
    left, out = list(range(len(q))), []
    turn = lambda a, b, c: (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    while len(left) > 3:
        best = None
        for i in range(len(left)):
            a, b, c = left[i - 1], left[i], left[(i + 1) % len(left)]
            if turn(q[a], q[b], q[c]) <= 1e-12 or any(min(turn(q[a], q[b], q[k]), turn(q[b], q[c], q[k]), turn(q[c], q[a], q[k])) > -1e-12 for k in left if k not in (a, b, c)):
                continue
            long = np.linalg.norm(q[c] - q[a])
            if best is None or long < best[0]:
                best = long, i, (a, b, c)
        assert best is not None, "轮廓自己打结了"
        out.append(best[2])
        left.pop(best[1])
    return np.array(out + [left])


class Set:
    """一件摆件。"""

    def __init__(self, prop):
        self.prop, self.id, self.k, self.ground = prop, prop["id"], prop["scale"], prop["at"][1]
        self.rng, self.noise = np.random.default_rng(seed("life", prop["id"])), geo.Noise(seed("noise", prop["id"]))
        self.rows, self.piles, self.count, self.sway = {}, {}, 0, None

    @contextmanager
    def flutter(self, top, drop, most=.5):
        """这一段里做的布会随风摆：高过 top 的地方拴着不动，往下 drop 米摆到 most（1 = 0.3 米上下）。top 也可以是函数 p → 0..1。"""
        old = self.sway
        self.sway = (lambda p: most * np.clip(top(p), 0, 1) ** 1.25) if callable(top) else (lambda p: most * np.clip((top - p[:, 1]) / drop, 0, 1) ** 1.25)
        yield self
        self.sway = old

    # ------------------------------------------------ 落位
    def to(self, p):
        return place(self.prop, p)

    def way(self, d):
        return (place(self.prop, d) - self.prop["at"]) / self.k

    def key(self, *more):
        self.count += 1
        return "/".join(map(str, (self.id, self.count) + more))

    def add(self, kind, p, n, t, tint, uv=None, ao=1.0, glow=0.0):
        """局部坐标的一块网格；uv 按局部的米数给。贴地的一截压暗。"""
        p = np.asarray(p, float)
        q = self.to(p)
        if kind == "cloth" and self.sway is not None:         # 布不发光，发光那一格改记随风摆多少
            glow = self.sway(p)
        ao = np.clip(np.broadcast_to(ao, len(p)) * (.62 + .38 * np.clip((q[:, 1] - self.ground) / .40, 0, 1)), 0, 1)
        c = np.concatenate([np.clip(np.broadcast_to(np.asarray(tint, float), (len(p), 3)) / 2, 0, 1), np.broadcast_to(np.asarray(glow, float).reshape(-1, 1), (len(p), 1))], 1)
        if kind != "mural":                                   # 画按画面铺满，别的按米数铺、每件错开
            uv = np.zeros((len(p), 2)) if uv is None else np.asarray(uv, float) * self.k / TILE + self.rng.random(2) * 4
        if kind == "crystal":                                 # 晶体不铺贴图：UV 空着，留给 gem() 记棱在哪
            uv = np.zeros((len(p), 2))
        self.rows.setdefault(kind, []).append((geo.pack(q, self.way(n), c, uv, ao), np.asarray(t)))

    def face(self, kind, p, tint, uv=None, ao=1.0, out=None, wrap=False, loop=False, glow=0.0):
        """一张网格面。out 给大致朝外的方向；不给就当它是合拢的，按体积定正反。"""
        v, n, t = lattice(p, wrap, loop)
        if out is None:
            c = v.mean(0)
            a, b, e = v[t[:, 0]] - c, v[t[:, 1]] - c, v[t[:, 2]] - c
            flip = (a * np.cross(b, e)).sum() < 0
        else:
            flip = (n * np.broadcast_to(out, p.shape).reshape(-1, 3)).sum() < 0
        if flip:
            t, n = t[:, ::-1], -n
        flat = lambda x, k: np.broadcast_to(np.asarray(x, float), p.shape[:2] + k).reshape((-1,) + k)
        self.add(kind, v, n, t, flat(tint, (3,)), None if uv is None else np.asarray(uv).reshape(-1, 2), flat(ao, ()), flat(glow, ()))

    # ------------------------------------------------ 直料
    def pile(self, kind):
        if kind not in self.piles:
            self.piles[kind] = carpentry.Pile(kind, self.ground if kind in ("wood", "paint", "log") else None)
        return self.piles[kind]

    def plank(self, at, size, tone="Sky_Wood", kind="wood", tint=None, yaw=0.0, axes=None, worn=None, warp=.006, split=False):
        """一块板或一根条：最长的一边顺木纹。kind 换成 paint / brass / stone 就是漆板、铁条、条石。worn：棱上磨出来的颜色。"""
        size = np.asarray(size, float) * self.k
        axes = self.way(axes if axes is not None else np.array([[np.cos(yaw), 0, -np.sin(yaw)], [0, 1, 0], [np.sin(yaw), 0, np.cos(yaw)]]))
        centre, pile = self.to(at), self.pile(kind)
        if split:
            return carpentry.slab(pile, centre, axes, size, tone, self.key())
        order = np.argsort(-size)
        a, b, c = (axes[k] for k in order)
        c = -c if c[1] < -.5 else c
        b = -b if np.dot(np.cross(a, b), c) < 0 else b
        if tint is not None:
            tint = np.asarray(tint, float) * np.exp(self.rng.normal(0, .06))
        carpentry.plank(pile, centre, a, b, c, tuple(size[order]), tone, self.key(), tint=tint, warp=warp * self.k)
        if worn is not None:                                 # 八条倒角和两个端头露出底色
            body, first, last = pile.rows[-3:]
            n = len(body[0]) // 8
            for f in range(1, 8, 2):
                part = body[0]["c"][f * n:(f + 1) * n]
                part[:, :3] = np.round(part[:, :3] * .35 + np.asarray(worn) / 2 * 255 * .65)
            for v, _, _ in (first, last):
                v["c"][:, :3] = np.round(v["c"][:, :3] * .5 + np.asarray(worn) / 2 * 255 * .5)

    def rod(self, points, r, tone="Sky_Wood", sides=9, bow=0.0, caps=(True, True), every=.62, tint=None):
        """一根圆木或木杆（可弯）。"""
        carpentry.sweep(self.pile("wood"), self.to(points), np.atleast_1d(r) * self.k, tone, self.key(), sides, caps, bow * self.k, tint, every)

    # ------------------------------------------------ 弯料
    def tube(self, kind, points, r, tint, sides=10, step=.10, loop=False, straight=False, flat=1.0, ends=True, ao=1.0, up=None, glow=0.0):
        """沿曲线的管子、铁条、把手。r 可以给一串（沿程插值）；flat 压扁断面；ends 两头收圆。"""
        c = spine(points, step, loop, straight)
        d, side, high = frames(c, loop)
        if up is not None:                                   # 扁断面要指定朝上的方向
            high = unit(np.asarray(up, float) - d * (d @ np.asarray(up, float))[:, None])
            side = np.cross(high, d)
        at = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
        rr = np.interp(at / max(at[-1], 1e-9), np.linspace(0, 1, len(np.atleast_1d(r))), np.atleast_1d(r))
        if ends and not loop:                                # 两头各加两圈收成半球
            k = np.array([.55, .90])
            head = [(c[0] - d[0] * rr[0] * .45 * b, rr[0] * a, 0) for a, b in zip(k, (1.0, .55))]
            tail = [(c[-1] + d[-1] * rr[-1] * .45 * b, rr[-1] * a, -1) for a, b in zip(k[::-1], (.55, 1.0))]
            c = np.concatenate([[q[0] for q in head], c, [q[0] for q in tail]])
            rr = np.r_[[q[1] for q in head], rr, [q[1] for q in tail]]
            side, high, at = (np.concatenate([np.repeat(k[:1], 2, 0), k, np.repeat(k[-1:], 2, 0)]) for k in (side, high, at))
        a = np.arange(sides + 1) / sides * TAU
        out = np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * high[:, None] * flat
        p = c[:, None] + out * rr[:, None, None]
        uv = np.stack(np.broadcast_arrays(at[:, None], a[None] * rr.mean()), -1)
        if np.ndim(tint) == 2:
            tint = np.stack([np.interp(at / max(at[-1], 1e-9), np.linspace(0, 1, len(tint)), np.asarray(tint)[:, k]) for k in range(3)], -1)[:, None]
        self.face(kind, p, tint, uv, ao, out=out, wrap=True, loop=loop, glow=glow)
        if ends and not loop:
            for end, look in ((0, -d[0]), (-1, d[-1])):
                q = np.concatenate([[c[end]], p[end, :-1]])
                t = np.stack([np.zeros(sides, int), np.arange(sides) + 1, (np.arange(sides) + 1) % sides + 1], -1)
                t = t if np.cross(q[t[0, 1]] - q[0], q[t[0, 2]] - q[0]) @ look > 0 else t[:, ::-1]
                self.add(kind, q, np.tile(look, (len(q), 1)), t, np.asarray(tint).reshape(-1, 3)[0 if end == 0 else -1], None, ao if np.ndim(ao) == 0 else 1.0)
        return c

    def cord(self, points, r=.032, loop=False, straight=False, tone=1.0, ends=True):
        """麻绳：粗的看得出三股拧着，细的就是一根线。"""
        tint = np.array(carpentry.TONE["rope"]) * tone * np.exp(self.rng.normal(0, .07))
        if r * self.k < .050:
            return self.tube("wood", points, r, tint, 5, .22, loop, straight, ends=ends, ao=.92)
        pitch = r * 6.5
        c = spine(points, pitch / 7, loop, straight)
        d, side, high = frames(c, loop)
        at = np.r_[0, np.cumsum(np.linalg.norm(np.diff(c, axis=0), axis=1))]
        turns = at / pitch * TAU if not loop else np.round(at[-1] / pitch) * TAU * at / at[-1]
        a = np.arange(10) / 9 * TAU
        lobe = np.cos(3 * a[None] - turns[:, None])
        out = np.cos(a)[None, :, None] * side[:, None] + np.sin(a)[None, :, None] * high[:, None]
        p = c[:, None] + out * (r * (.90 + .14 * lobe))[..., None]
        uv = np.stack(np.broadcast_arrays(at[:, None], a[None] * r), -1)
        self.face("wood", p, tint * (.86 + .20 * lobe[..., None]), uv, .62 + .38 * (lobe * .5 + .5), out=out, wrap=True, loop=loop)
        return c

    def lash(self, at, axis, r, turns=3, thick=.030, tone=1.0):
        """在杆上绕几圈绳。"""
        axis = unit(np.asarray(axis, float))
        side = unit(np.cross(axis, X if abs(axis[1]) > .9 else Y))
        high = np.cross(axis, side)
        a = np.linspace(0, TAU * turns, turns * 9 + 1)
        lift = (a / TAU - turns / 2) * thick * 1.9
        self.cord(np.asarray(at, float) + np.cos(a)[:, None] * side * (r + thick * .7) + np.sin(a)[:, None] * high * (r + thick * .7) + lift[:, None] * axis, thick, straight=True, tone=tone)

    # ------------------------------------------------ 圆料
    def lathe(self, kind, at, profile, tint, sides=30, wave=None, axis=None, ao=None, sharp=40.0, fine=5, squash=1.0, shade=None, turns=None, upright=False):
        """旋转体：profile 是 [(高, 半径)]，从外面底下往上走，翻进里面再往下。tint 给一个颜色，或 f(高, 角) → 颜色；wave 给 f(高, 角) → 半径倍数；axis 不给就是竖的；turns 直接给一圈的角度（桶板缝要窄）；upright 让木纹顺着轴走（柱子、桶板）。"""
        at = np.asarray(at, float)
        a = np.arange(sides + 1) / sides * TAU if turns is None else np.asarray(turns, float)
        sides = len(a) - 1
        profile = [(h, 5e-4 if r < .0125 and i in (0, len(profile) - 1) else r) for i, (h, r) in enumerate(profile)]
        up = Y if axis is None else unit(np.asarray(axis, float))
        side = X if axis is None else unit(np.cross(up, Y if abs(up[1]) < .9 else X))
        far = np.cross(side, up)
        ring = np.cos(a)[:, None] * side + np.sin(a)[:, None] * far * squash
        run, top = 0.0, max(r for _, r in profile)
        for q in curve(profile, fine, sharp):
            h, r = q[:, :1], q[:, 1:]
            k = np.ones((len(q), sides + 1)) if wave is None else wave(h, a[None])
            p = at + ring[None] * (r * k)[..., None] + up * h[..., None]
            step = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
            uv = np.stack(np.broadcast_arrays(a[None] * top, (run + step)[:, None])[::-1 if upright else 1], -1)
            run += step[-1]
            slope = np.gradient(q, axis=0) if len(q) > 1 else np.zeros_like(q)
            out = ring[None] * slope[:, None, :1] - up * slope[:, None, 1:]
            color = np.asarray(tint(*np.broadcast_arrays(h, a[None])) if callable(tint) else tint, float)
            dark = 1.0 if ao is None else ao(h, a[None])
            self.face(kind, p, color if shade is None else color * shade, uv, dark, out=out, wrap=True)

    def disc(self, kind, at, r, tint, axis=None, sides=30, dome=0.0, rings=4, uv=True, ao=1.0, glow=0.0):
        """一张圆面（水面、桌面、断口）：木纹、布纹平着铺过去。tint 可以是 f(离心, 角)。"""
        up = Y if axis is None else unit(np.asarray(axis, float))
        side = X if axis is None else unit(np.cross(up, Y if abs(up[1]) < .9 else X))
        far = np.cross(side, up)
        a, s = np.arange(sides + 1) / sides * TAU, np.linspace(1e-3, 1, rings + 1)
        p = np.asarray(at, float) + (np.cos(a)[None, :, None] * side + np.sin(a)[None, :, None] * far) * (s * r)[:, None, None] + up * (dome * (1 - s ** 2))[:, None, None]
        flat = np.stack([np.cos(a)[None] * s[:, None] * r, np.sin(a)[None] * s[:, None] * r], -1)
        color = np.asarray(tint(*np.broadcast_arrays(s[:, None], a[None])) if callable(tint) else tint, float)
        self.face(kind, p, color, flat if uv else None, ao, out=up, wrap=True, glow=glow)

    def puff(self, kind, at, size, tint, e=(1.0, 1.0), yaw=0.0, tilt=(0.0, 0.0), rows=13, cols=24, bump=0.0, ao=None, flat=0.0, glow=0.0):
        """椭球到圆角方块之间的团（e = 1 是椭球，越小越方）：靠垫、包袱、石头、鹅卵石。size 是三个半轴；flat 把底压平。"""
        f, a = np.meshgrid(np.linspace(1e-7, np.pi - 1e-7, rows), np.arange(cols + 1) / cols * TAU, indexing="ij")
        bend = lambda v, k: np.sign(v) * np.abs(v) ** k
        q = np.stack([bend(np.sin(f), e[0]) * bend(np.cos(a), e[1]), bend(np.cos(f), e[0]), bend(np.sin(f), e[0]) * bend(np.sin(a), e[1])], -1)
        if flat:
            q[..., 1] = np.where(q[..., 1] < 0, q[..., 1] * (1 - flat), q[..., 1])
        if bump:
            b = np.arange(cols + 1) % cols / cols * TAU
            q = q * (1 + bump * self.noise.at(np.cos(b) * np.sin(f) * 1.7 + 40 + self.count * 3.1, np.sin(b) * np.sin(f) * 1.7 + np.cos(f) * 1.9))[..., None]
        self.count += 1
        p = np.asarray(at, float) + spin(q * np.asarray(size, float), yaw, tilt)
        color = tint(q) if callable(tint) else tint
        uv = np.stack([q[..., 0] * size[0] + q[..., 1] * size[1], q[..., 2] * size[2]], -1)
        self.face(kind, p, color, uv, np.clip(.58 + .42 * (q[..., 1] * .5 + .5) * 1.3, 0, 1) if ao is None else ao, wrap=True, glow=glow)

    def sheet(self, p, tint, thick=.022, kind="cloth", ao=1.0, up=None):
        """一块布：正反两面加一圈锁边。p 是 (行, 列, 3)。"""
        v, n, t = lattice(p)
        r, c = p.shape[:2]
        if up is not None and (n * up).sum() < 0:
            n, t = -n, t[:, ::-1]
        n = n.reshape(r, c, 3)
        far = lambda q, axis: np.concatenate([np.zeros_like(np.take(q, [0], axis)[..., 0]), np.cumsum(np.linalg.norm(np.diff(q, axis=axis), axis=-1), axis)], axis)
        uv = np.stack([far(p, 0), far(p, 1)], -1)
        tint = np.broadcast_to(np.asarray(tint, float), p.shape)
        ao = np.broadcast_to(ao, (r, c))
        self.face(kind, p + n * thick / 2, tint, uv, ao, out=n)
        self.face(kind, p - n * thick / 2, tint * .92, uv, ao * .80, out=-n)
        rim = lambda q: np.concatenate([q[0], q[1:, -1], q[-1, -2::-1], q[-2::-1, 0]])
        e, m, k, a = rim(p), rim(n), rim(tint), rim(ao[..., None])[:, 0]
        out = unit(e - p.reshape(-1, 3).mean(0))
        self.face(kind, np.stack([e + m * thick / 2, e - m * thick / 2]), np.stack([k, k]) * .90, None, np.stack([a, a]) * .9, out=np.stack([out, out]))

    def plate(self, kind, outline, z0, z1, tint, bevel=.018, worn=None, axes=None, at=(0, 0, 0), ao=1.0, hollow=False):
        """多边形的板（路牌、风叶、旗）：xy 平面里的轮廓沿 z 拉厚，前后棱倒角。axes 换一组朝向（行：x、y、z）；轮廓往里凹的（剪影）要给 hollow。"""
        q = np.asarray(outline, float)
        area = np.sum(q[:, 0] * np.roll(q[:, 1], -1) - np.roll(q[:, 0], -1) * q[:, 1])
        q = q if area > 0 else q[::-1]
        d = unit(np.roll(q, -1, 0) - q)
        nx = np.stack([d[:, 1], -d[:, 0]], -1)
        m = unit(nx + np.roll(nx, 1, 0))
        small = q - m * (bevel / np.maximum((m * nx).sum(-1), .4))[:, None]
        base = np.eye(3) if axes is None else np.asarray(axes, float)
        lift = lambda xy, z: np.asarray(at, float) + np.c_[xy, np.full(len(xy), z)] @ base
        worn = np.asarray(tint, float) if worn is None else np.asarray(worn, float) * .65 + np.asarray(tint, float) * .35
        rings = [(small, z0, -1), (q, z0 + bevel, 0), (q, z1 - bevel, 0), (small, z1, 1)]
        n = len(q)
        for z, ring, look in ((z0, small, -Z), (z1, small, Z)):
            v = lift(ring, z)
            t = ears(q) if hollow else np.stack([np.zeros(n - 2, int), np.arange(1, n - 1), np.arange(2, n)], -1)
            face = look @ base
            t = t if np.cross(v[1] - v[0], v[2] - v[0]) @ face > 0 else t[:, ::-1]
            self.add(kind, v, np.tile(face, (n, 1)), t, tint, ring, ao)
        for (a, za, ka), (b, zb, kb) in zip(rings, rings[1:]):
            va, vb = lift(a, za), lift(b, zb)
            i, j = np.arange(n), (np.arange(n) + 1) % n
            v = np.stack([va[i], va[j], vb[j], vb[i]], 1)
            face = unit(np.c_[nx, np.full(n, float(ka + kb))]) @ base
            t = np.concatenate([np.stack([i * 4, i * 4 + 1, i * 4 + 2], -1), np.stack([i * 4, i * 4 + 2, i * 4 + 3], -1)])
            t = t if np.cross(v[0, 1] - v[0, 0], v[0, 2] - v[0, 0]) @ face[0] > 0 else t[:, ::-1]
            self.add(kind, v.reshape(-1, 3), np.repeat(face, 4, 0), t, worn if ka or kb else tint, np.stack([np.tile([0, 1, 1, 0], n) * .3, np.tile([za, za, zb, zb], n)], -1), ao)

    def stud(self, at, look, r=.030, tint=GOLD, kind="brass"):
        """钉头。"""
        look = unit(np.asarray(look, float))
        side = unit(np.cross(look, X if abs(look[1]) > .7 else Y))
        a = np.arange(8) / 8 * TAU
        ring = np.cos(a)[:, None] * side + np.sin(a)[:, None] * np.cross(look, side)
        p = np.concatenate([np.asarray(at, float) + ring * r, np.asarray(at, float) + ring * r * .62 + look * r * .42, [np.asarray(at, float) + look * r * .55]])
        i, j = np.arange(8), (np.arange(8) + 1) % 8
        t = np.concatenate([np.stack([i, j, i + 8], -1), np.stack([j, j + 8, i + 8], -1), np.stack([i + 8, j + 8, np.full(8, 16)], -1)])
        t = t if np.cross(p[t[-1, 1]] - p[t[-1, 0]], p[t[-1, 2]] - p[t[-1, 0]]) @ look > 0 else t[:, ::-1]
        self.add(kind, p, np.concatenate([unit(ring + look * .4), unit(ring * .5 + look), [look]]), t, tint)

    def crop(self, make, *a, at=(0, 0, 0), size=1.0, **k):
        """借 produce.py 的瓜果面包：它的盘面坐标按 size 缩放后落在 at。"""
        make(Tray(self, np.asarray(at, float), size), *a, **k)

    def write(self):
        for kind, pile in self.piles.items():
            self.rows.setdefault(kind, []).extend((v, t) for v, t, _ in pile.rows)
        total = {}
        for kind, chunks in self.rows.items():
            v, t = geo.merge(chunks)
            total[kind] = geo.save("%s_%s_life_%s" % (kind, self.prop["island"], self.id.split("_Life", 1)[1][:2]), v, [t])[1]
        return total


class Tray:
    """给 produce.py 的函数当盘子用：同样的 rng 和 add。"""

    def __init__(self, owner, at, size):
        self.owner, self.at, self.size, self.rng = owner, at, size, owner.rng

    def add(self, p, t, tint, ao, turn=0.0, tilt=(0.0, 0.0), move=(0, 0, 0)):
        p = np.asarray(p, float)
        n = geo.normals(p, t)
        if ((p - p.mean(0)) * n).sum() < 0 and len(p) > 40:
            t, n = np.asarray(t)[:, ::-1], -n
        c, s = np.cos(turn), np.sin(turn)
        r = np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
        for k, a in enumerate(tilt):
            c, s = np.cos(a), np.sin(a)
            r = (np.array([[1, 0, 0], [0, c, -s], [0, s, c]]) if k == 0 else np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])) @ r
        self.owner.add("fruit", self.at + (p @ r.T + np.asarray(move, float)) * self.size, n @ r.T, t, np.clip(tint, 0, 1), None, ao)


# ================================================================ 常用的整件
def crate(s, x, y, z, w=1.2, h=.65, d=.95, lid=False):
    """木箱：两层宽板、四角包铁、钉头；带盖的再捆两道漆铁带。外形和旧件一样大。"""
    s.plank((x, y + .065, z), (w - .04, .13, d - .04), "Sky_WoodDark", split=True)
    for k in (-1, 1):
        for level in (.30, .77):
            s.plank((x, y + h * level, z + k * (d / 2 - .045)), (w, h * .44, .09), "Sky_WoodLight")
            s.plank((x + k * (w / 2 - .045), y + h * level, z), (.09, h * .42, d - .19), "Sky_Wood")
        for e in (-1, 1):
            for at, size, look in (((x + k * (w / 2 - .055), y + h * .52, z + e * (d / 2 + .006)), (.11, h * .94, .016), Z * e), ((x + k * (w / 2 + .006), y + h * .52, z + e * (d / 2 - .055)), (.016, h * .94, .11), X * k)):
                s.plank(at, size, kind="brass", tint=IRON * 1.5, warp=.001)
                for t in (.18, .82):
                    s.stud(np.array(at) + look * .010 + Y * h * .94 * (t - .5), look, .024)
    if lid:
        for i in range(4):
            s.plank((x + (i - 1.5) * w / 4, y + h + .035, z), (w / 4 - .014, .10, d), "Sky_WoodLight")
        for k in (-1, 1):
            u = x + k * w * .28
            s.plank((u, y + h + .094, z), (.10, .018, d + .036), kind="brass", tint=(.16, .46, .44), warp=.001)
            s.plank((u, y + h * .52 + .03, z - d / 2 - .014), (.10, h * 1.06, .018), kind="brass", tint=(.16, .46, .44), warp=.001)
            for t in (.22, .62):
                s.stud((u, y + h * t, z - d / 2 - .022), -Z, .026)
            s.stud((u, y + h + .102, z - d * .32), Y, .026)
        s.plank((x, y + h * .86, z - d / 2 - .020), (.16, .20, .030), kind="brass", tint=GOLD, warp=.001)


def sack(s, x, y, z, k=1.0, tint=LINEN, patch=CORAL):
    """麻袋：底下坠着，颈子扎紧起褶，袋口软软翻开；正面缝一块补丁，针脚一圈。"""
    rng, n = s.rng, 36
    rows = np.array([(-.005, .20, 0), (.0, .33, 0), (.05, .41, .1), (.16, .465, .15), (.30, .475, .2), (.45, .455, .3), (.60, .405, .55), (.73, .325, .85), (.84, .220, 1.0), (.91, .150, 1.0), (.95, .142, 1.0), (.985, .160, .9), (1.03, .205, .62), (1.065, .235, .50), (1.075, .232, .45), (1.05, .200, .45), (.99, .125, .4), (.965, .060, .2)])
    top, turn, seed = 11, rng.random() * 6, 9 + s.count * 1.7
    s.count += 1

    def skin(a, h, r, pleat, tail):
        b = np.mod(a, TAU)
        lump = s.noise.at(np.cos(b) * 1.3 + seed, np.sin(b) * 1.3 + h * 2.2)
        fold = .62 * np.cos(b * 9 + 1.6 * np.sin(b * 2 + turn)) + .38 * np.cos(b * 14 + turn * 2)
        r = r * (1 + .055 * lump * (h < .8) + .105 * fold * pleat ** 2)
        return np.stack([x + k * r * np.cos(a), y + k * (h + .020 * lump + tail * (.026 * np.cos(b * 3 + turn) + .012 * fold)), z + k * r * np.sin(a)], -1), lump, fold

    a = np.arange(n + 1) / n * TAU
    g = np.linspace(0, 1, 36)
    h, r, pleat = (np.interp(g, np.linspace(0, 1, len(rows)), rows[:, i])[:, None] for i in range(3))
    tail = np.clip((g[:, None] * (len(rows) - 1) - top) / 2, 0, 1)
    p, lump, fold = skin(a[None], h, r, pleat, tail)
    cloth = tint / CANVAS * np.exp(rng.normal(0, .05))
    dark = np.clip((g[:, None] * (len(rows) - 1) - 14.2) / 2, 0, 1)
    color = cloth * ((.94 + .10 * lump + .10 * fold * pleat) * (1 - .72 * dark))[..., None]
    s.face("cloth", p, color, np.stack(np.broadcast_arrays(a[None] * .46 * k, h * k), -1), np.clip(.82 + .20 * fold * pleat - .12 * (h < .1) - .35 * dark, .35, 1), out=np.stack([np.cos(a), np.zeros(n + 1), np.sin(a)], -1)[None] * (1 - 2 * (dark > .5))[..., None], wrap=True)
    s.lash((x, y + .945 * k, z), Y, .146 * k, 2, .026 * k)
    s.cord([(x + .13 * k, y + .94 * k, z - .06 * k), (x + .24 * k, y + .90 * k, z - .17 * k), (x + .30 * k, y + .74 * k, z - .26 * k), (x + .30 * k, y + .60 * k, z - .35 * k)], .022 * k)
    if patch is not None:
        u, v = np.meshgrid(np.linspace(-.40, .32, 10), np.linspace(.30, .60, 7))
        at = lambda u, v, lift: skin(u - np.pi / 2 + .10 * (v - .45), v, np.interp(v, rows[:9, 0], rows[:9, 1]) + lift, np.interp(v, rows[:9, 0], rows[:9, 2]), 0)[0]
        s.sheet(at(u, v, .016), patch / CANVAS * 1.05, .014 * k, up=-Z)
        edge = [(e, f) for e in np.linspace(-.36, .28, 6) for f in (.318, .582)] + [(e, f) for f in np.linspace(.36, .54, 4) for e in (-.385, .305)]
        for e, f in edge:                                    # 针脚
            d = np.array([.0, .020]) if abs(f - .45) > .12 else np.array([.045, 0])
            q = at(np.array([e - d[0], e + d[0]]), np.array([f - d[1], f + d[1]]), .032)
            s.tube("cloth", q, .008 * k, INK / CANVAS * 2.2, 5, .03, ends=False)


def handle(s, points, r, tint, kind="fruit"):
    s.tube(kind, points, r, tint, 9, .03)


def mug(s, x, y, z, k=1.0, tint=IVORY, turn=0.0, drink=TEA):
    """搪瓷缸：厚口、弯把，里头有茶。"""
    rim = np.asarray(tint) * .45
    look = lambda h, a: np.where((h > .262 * k)[..., None], rim, np.asarray(tint) * (.90 + .10 * np.clip(h / (.2 * k), 0, 1))[..., None])
    s.lathe("fruit", (x, y, z), [(0, .02 * k), (0, .125 * k), (.018 * k, .152 * k), (.10 * k, .160 * k), (.20 * k, .164 * k), (.262 * k, .167 * k), (.284 * k, .170 * k), (.290 * k, .160 * k), (.278 * k, .148 * k), (.20 * k, .144 * k)], look, 20, fine=3)
    s.disc("fruit", (x, y + .228 * k, z), .147 * k, lambda q, a: mix(drink, np.asarray(drink) * 2.4 + .05, np.clip((q - .78) * 5, 0, 1)), rings=5, sides=22, uv=False, ao=.80)
    c, e = np.cos(turn), -np.sin(turn)
    handle(s, [(x + c * q * k, y + h * k, z + e * q * k) for q, h in ((.150, .235), (.225, .250), (.290, .205), (.292, .130), (.235, .075), (.150, .065))], .026 * k, tint)


def jug(s, x, y, z, k=1.0, tint=PALE, band=IVORY, turn=0.0, cover=None):
    """陶罐：鼓腹细颈，肩上一道浅色釉带、几圈拉坯纹。"""
    def look(h, a):
        q = h / k
        ring = .5 + .5 * np.sin(q * 62)
        c = mix(np.asarray(tint) * (.92 + .10 * ring)[..., None], band, np.clip(1 - np.abs(q - .47) / .035, 0, 1) ** .5)
        return mix(c, np.asarray(tint) * .55, np.clip((q - .87) * 40, 0, 1))
    s.lathe("fruit", (x, y, z), [(0, .02 * k), (0, .20 * k), (.03 * k, .235 * k), (.12 * k, .300 * k), (.28 * k, .342 * k), (.44 * k, .330 * k), (.58 * k, .262 * k), (.68 * k, .182 * k), (.76 * k, .148 * k), (.84 * k, .158 * k), (.895 * k, .186 * k), (.910 * k, .176 * k), (.895 * k, .150 * k), (.80 * k, .120 * k)], look, 22, fine=4)
    if cover is None:
        s.disc("fruit", (x, y + .835 * k, z), .140 * k, INK * 1.5, rings=2, sides=20, uv=False, ao=.45)
    else:                                                    # 蒙一块布，颈上扎绳
        n = 26
        a, b = np.arange(n + 1) / n * TAU, np.arange(n + 1) % n / n * TAU
        rows = np.array([(.932, 5e-4), (.934, .10), (.925, .165), (.895, .198), (.835, .186), (.785, .172), (.730, .215), (.700, .250)])
        q = np.cos(b * 9 + 1)[None] * np.clip((np.arange(8) - 2) / 5, 0, 1)[:, None]
        r = rows[:, 1:] * (1 + .10 * q)
        p = np.stack([x + k * r * np.cos(a), y + k * (rows[:, :1] + .012 * q), z + k * r * np.sin(a)], -1)
        s.face("cloth", p, np.asarray(cover) / CANVAS * (.95 + .10 * q[..., None]), np.stack(np.broadcast_arrays(a[None] * .2 * k, rows[:, :1] * k), -1), .85 + .15 * q, out=np.stack([np.cos(a), np.full(n + 1, .6), np.sin(a)], -1)[None], wrap=True)
        s.lash((x, y + .782 * k, z), Y, .165 * k, 2, .018 * k)
    c, e = np.cos(turn), -np.sin(turn)
    handle(s, [(x + c * q * k, y + h * k, z + e * q * k) for q, h in ((.150, .800), (.300, .840), (.445, .720), (.455, .520), (.340, .400))], np.array([.046, .040, .040, .050]) * k, tint)


def leaf(s, at, way, length, wide, tint=(.115, .235, .050), droop=.35, fold=.25, twist=0.0):
    """一片叶子：中脉凹、边缘起伏、叶尖下垂。way 是叶柄伸出去的方向。"""
    way = unit(np.asarray(way, float))
    side = unit(np.cross(Y, way)) if abs(way[1]) < .98 else X
    side = spin_about(side, way, twist)
    up = np.cross(way, side)
    u, v = np.meshgrid(np.linspace(0, 1, 9), np.linspace(-1, 1, 5), indexing="ij")
    half = wide * np.sin(np.pi * np.clip(u, 0, 1) ** .72) ** .85 + wide * .05
    line = np.asarray(at, float) + way * (u * length)[..., None] - Y * (droop * length * u ** 2.2)[..., None]
    p = line + side * (v * half)[..., None] + up * ((np.abs(v) ** 1.4 * fold - .04 * np.cos(u * 19) * np.abs(v)) * half)[..., None]
    vein = np.clip(1 - np.abs(v) / .28, 0, 1) + .35 * np.clip(np.cos((u * 5.5 - np.abs(v) * .9) * TAU), 0, 1) ** 4
    color = mix(np.asarray(tint) * (.72 + .45 * u)[..., None], (.42, .50, .20), np.clip(vein, 0, 1) * .45) * np.exp(s.rng.normal(0, .10))
    q, n, t = lattice(p)
    flip = (n * up).sum() < 0
    n, t = (-n, t[:, ::-1]) if flip else (n, t)
    shade = np.clip(.55 + .50 * u, 0, 1).reshape(-1)
    for look, dim in ((1, 1.0), (-1, .75)):
        s.add("fruit", q + n * .0015 * look, n * look, t if look > 0 else t[:, ::-1], color.reshape(-1, 3) * dim, None, shade * dim)


def spin_about(v, axis, angle):
    return v * np.cos(angle) + np.cross(axis, v) * np.sin(angle) + axis * (axis @ v) * (1 - np.cos(angle))


def bloom(s, at, r, petal=(.80, .72, .52), heart=AMBER, look=Y, count=9):
    """一朵小花：一圈花瓣兜着花心。"""
    look = unit(np.asarray(look, float))
    side = unit(np.cross(look, X if abs(look[1]) > .7 else Y))
    far = np.cross(look, side)
    for i in range(count):
        a = i / count * TAU + s.rng.normal(0, .06)
        d, w = np.cos(a) * side + np.sin(a) * far, np.cos(a) * far - np.sin(a) * side
        u, v = np.meshgrid(np.linspace(.18, 1, 4), np.linspace(-1, 1, 3), indexing="ij")
        p = np.asarray(at, float) + d * (u * r)[..., None] + w * (v * r * .30 * np.sin(np.pi * u ** .8) ** .7)[..., None] + look * (r * (.10 + .16 * u ** 2 - .05 * np.abs(v)))[..., None]
        s.face("fruit", p, np.asarray(petal) * (.75 + .3 * u)[..., None], None, .9, out=look)
    s.puff("fruit", np.asarray(at, float) + look * r * .10, (r * .24, r * .16, r * .24), heart, rows=6, cols=10)


def bush(s, at, size, flowers=0, petal=(.80, .72, .52), tint=(.105, .225, .048)):
    """盆里、墙脚的一丛：两层宽叶，中间冒几枝花。"""
    at = np.asarray(at, float)
    for ring, (count, lift, far, droop) in enumerate(((8, .55, 1.0, .75), (7, 1.05, .86, .45), (5, 2.1, .66, .12))):
        for i in range(count):
            a = (i + ring * .5) / count * TAU + s.rng.normal(0, .16)
            leaf(s, at + np.array([np.cos(a), 0, np.sin(a)]) * size * .05, (np.cos(a), lift + s.rng.normal(0, .12), np.sin(a)), size * far * s.rng.uniform(.85, 1.12), size * .19, tint, droop, twist=s.rng.normal(0, .25))
    for i in range(flowers):
        a = i / max(flowers, 1) * TAU + s.rng.random()
        tip = at + np.array([np.cos(a) * size * .42, size * s.rng.uniform(.80, 1.05), np.sin(a) * size * .42])
        s.tube("fruit", [at, (at + tip) / 2 + Y * size * .10, tip], size * .018, (.13, .24, .06), 5, .08, ends=False)
        bloom(s, tip, size * .20, petal, look=(np.cos(a) * .5, 1, np.sin(a) * .5 - .25))


def pot(s, x, y, z, k=1.0, tint=(.46, .175, .085), flowers=3, petal=(.80, .72, .52)):
    """陶盆：宽沿、盆身几道拉坯纹，里头是土和一丛花草。"""
    look = lambda h, a: np.asarray(tint) * (.88 + .12 * np.sin(h / k * 34) + .10 * np.sin(a * 2 + h * 5))[..., None]
    s.lathe("fruit", (x, y, z), [(0, .02 * k), (0, .32 * k), (.04 * k, .37 * k), (.45 * k, .485 * k), (.80 * k, .565 * k), (.86 * k, .580 * k), (.88 * k, .640 * k), (1.06 * k, .655 * k), (1.09 * k, .640 * k), (1.09 * k, .575 * k), (.95 * k, .550 * k)], look, 30)
    soil(s, (x, y + .98 * k, z), .56 * k, .06 * k)
    bush(s, (x, y + 1.0 * k, z), .78 * k, flowers, petal)


def planted(bed, at, xs, zs):
    """种在箱里的菜叶落在哪：不沉进土里，碰到箱板就顺着板立起来。"""
    at = np.asarray(at, float)

    def settle(p, clear):
        q = p + at
        x, z = np.clip(q[:, 0], *xs), np.clip(q[:, 2], *zs)
        y = np.maximum(q[:, 1], bed((x, z)) + clear) + .9 * np.hypot(q[:, 0] - x, q[:, 2] - z)
        return np.stack([x, y, z], -1) - at
    return settle


def soil(s, at, r, high, square=None, lumps=.030):
    """一片松过的园土：圆的（盆里）或长方的（菜圃，square 给半长、半宽）。长方的还给出某处土面多高。"""
    if square is None:
        q, a = np.meshgrid(np.linspace(.02, 1, 7), np.arange(23) / 22 * TAU, indexing="ij")
        x, z, edge = q * np.cos(a) * r, q * np.sin(a) * r, 1 - q ** 2
        wrap = True
    else:
        n, m = (max(6, int(k * 2 / .085)) for k in square)
        x, z = np.meshgrid(np.linspace(-square[0], square[0], n), np.linspace(-square[1], square[1], m), indexing="ij")
        edge = np.clip(np.minimum(square[0] - np.abs(x), square[1] - np.abs(z)) / .20, 0, 1) ** .6
        wrap = False
    clod = s.noise.at(x * 9 + 3, z * 9 + 8) * .6 + s.noise.at(x * 17 + 30, z * 17) * .4
    y = high * edge + lumps * clod
    p = np.asarray(at, float) + np.stack([x, y, z], -1)
    tint = np.array([.40, .33, .30]) * (.84 + .26 * clod)[..., None]
    s.face("soil", p, tint, np.stack([x, z], -1), np.clip(.72 + .30 * clod + .10 * edge, .3, 1), out=Y, wrap=wrap)
    if square is not None:
        return RegularGridInterpolator((x[:, 0] + at[0], z[0] + at[2]), y + at[1], bounds_error=False, fill_value=None)


def carrot(s, x, y, z, k=1.0, whole=None):
    """胡萝卜。种在土里：露一截橙肩和一把羽叶；whole 给出躺着的朝向（弧度），整根画出来。"""
    rng = s.rng
    if whole is None:
        root, way = np.array([x, y, z]), np.array([rng.normal(0, .10), 1, rng.normal(0, .10)])
        body = [(-.05 * k, .085 * k), (.01 * k, .095 * k), (.045 * k, .088 * k), (.066 * k, .055 * k), (.058 * k, .02 * k)]
    else:
        way = np.array([np.cos(whole), .06, np.sin(whole)])
        root = np.array([x, y, z])
        body = [(-.62 * k, .004 * k), (-.52 * k, .026 * k), (-.30 * k, .058 * k), (-.08 * k, .080 * k), (.01 * k, .084 * k), (.045 * k, .066 * k), (.052 * k, .02 * k)]
    way = unit(way)
    look = lambda h, a: np.array([.74, .225, .030]) * (.84 + .20 * np.clip(np.sin(h / k * 88 + 2 * np.sin(a)), -.4, 1))[..., None]
    s.lathe("fruit", root, body, look, 10, axis=way, fine=2, sharp=75)
    for i in range(9 if whole is None else 6):               # 羽叶：一根弯梗，两边一对对小叶
        a = i / 9 * TAU + rng.normal(0, .25)
        lean = rng.uniform(.25, .75) if whole is None else rng.uniform(.10, .40)
        d = unit(way + lean * unit(np.cross(way, [np.cos(a), .3, np.sin(a)])))
        frond(s, root + way * .05 * k, d, k * rng.uniform(.34, .48), (.125, .27, .055))


def frond(s, at, way, length, tint):
    """羽状复叶：锯齿形的一片，梗在中间。"""
    side = unit(np.cross(Y, way)) if abs(way[1]) < .98 else X
    n = 11
    u = np.linspace(0, 1, n)
    line = np.asarray(at, float) + way * (u * length)[:, None] - Y * (.42 * length * u ** 2.4)[:, None]
    half = length * (.045 + .24 * np.sin(np.pi * np.clip((u - .10) / .9, 0, 1)) ** .8) * np.where(np.arange(n) % 2 == 1, 1.0, .30) * (u > .12)
    lift = np.cross(way, side)
    p = np.stack([line - side * half[:, None] - lift * half[:, None] * .3, line, line + side * half[:, None] - lift * half[:, None] * .3], 1)
    q, m, t = lattice(p)
    m, t = (-m, t[:, ::-1]) if (m @ (lift if lift[1] > 0 else -lift)).sum() < 0 else (m, t)
    color = np.asarray(tint) * (.70 + .65 * u)[:, None, None] * np.exp(s.rng.normal(0, .10))
    color = np.broadcast_to(color, p.shape).reshape(-1, 3)
    for look, dim in ((1, 1.0), (-1, .75)):
        s.add("fruit", q + m * .0015 * look, m * look, t if look > 0 else t[:, ::-1], color * dim, None, np.repeat(np.clip(.5 + .6 * u, 0, 1), 3) * dim)


def log(s, a, b, r, bark=True, half=False):
    """一段劈柴用的圆木：树皮一棱一棱，断口有年轮和裂纹。half：劈开的半根。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    side = unit(np.cross(d, Y if abs(d[1]) < .9 else X))
    up = np.cross(side, d)
    up = up if up[1] > 0 else -up
    n, rows = 20, max(3, int(np.linalg.norm(b - a) / .22) + 1)
    roll = s.rng.uniform(-.5, .5)
    c = np.arange(n + 1) / n * TAU
    e = np.arange(n + 1) % n / n * TAU
    h = np.linspace(0, 1, rows)[:, None]
    ridge = np.abs(s.noise.at(np.cos(e)[None] * 4.6 + s.count * 5, np.sin(e)[None] * 4.6 + h * 1.1))
    far = r * (1 - .10 * np.clip(ridge, 0, 1) + .03 * np.cos(e * 2 + roll * 9)[None])
    x, y = np.cos(c)[None] * far, np.sin(c)[None] * far
    if half:                                                 # 劈面朝上偏一点
        y = np.where(y > r * .08, r * .08 + (y - r * .08) * .06, y)
    co, si = np.cos(roll), np.sin(roll)
    x, y = x * co - y * si, x * si + y * co
    p = a + (b - a) * h[..., None] + side * x[..., None] + up * y[..., None]
    length = np.linalg.norm(b - a)
    uv = np.stack(np.broadcast_arrays(h * length, c[None] * r), -1)
    tone = np.exp(s.rng.normal(0, .12))
    kind = "log" if bark else "wood"
    base = np.array([1.35, 1.25, 1.20]) if bark else np.array(carpentry.TONE["Sky_WoodLight"])
    s.face(kind, p, base * tone * (1.05 - .35 * np.clip(ridge, 0, 1))[..., None], uv, np.clip(.92 - .30 * ridge, .4, 1), out=side * np.cos(c)[None, :, None] + up * np.sin(c)[None, :, None], wrap=True)
    s.count += 1
    for end, look in ((0, -d), (-1, d)):
        q = np.linspace(.02, 1, 8)
        middle = a if end == 0 else b
        ring = middle + (p[end][None] - middle) * q[:, None, None] + look * (.012 * r * (1 - q))[:, None, None]
        tree = np.where(np.arange(8) % 2 == 0, 1.0, .72)[:, None] * np.where(q > .93, .55, 1)[:, None]
        crack = 1 - .45 * (np.abs(np.sin((c + roll) * 1.5)) < .10)[None] * (q[:, None] > .25)
        flat = np.stack([(ring - middle) @ side, (ring - middle) @ up], -1)
        s.face("wood", ring, np.array([1.62, 1.36, 1.02]) * (tree * crack)[..., None] * tone ** .5, flat * .5, .92, out=look, wrap=True)


def wheel(s, at, r, wide, spokes=10, axis=X):
    """木轮：八段弯木拼成的轮圈、铁箍、车出来的辐条和毂。"""
    at, axis = np.asarray(at, float), unit(np.asarray(axis, float))
    u = unit(np.cross(axis, Y))
    v = np.cross(axis, u)
    ring = lambda a, q: np.cos(a)[..., None] * u * q + np.sin(a)[..., None] * v * q
    count, inner, outer = 8, r * .755, r * .965
    for i in range(count):                                   # 轮圈的一段：断面是倒了角的方
        a = np.linspace(i, i + 1, 7) / count * TAU + np.r_[.022, np.zeros(5), -.022]
        ch = wide * .12
        sect = [(-wide / 2, inner + ch), (-wide / 2, outer), (wide / 2, outer), (wide / 2, inner + ch), (wide / 2 - ch, inner), (-wide / 2 + ch, inner)]
        tone = carpentry.shade(s.rng, "Sky_Wood", .10)
        for (h0, q0), (h1, q1) in zip(sect, sect[1:] + sect[:1]):
            p = np.stack([at + axis * h0 + ring(a, q0), at + axis * h1 + ring(a, q1)])
            mid = ring(a, 1.0) * ((q0 + q1) / 2 - (inner + outer) / 2) / (outer - inner) * 2 + axis * (h0 + h1) / wide
            run = np.broadcast_to(a * (inner + outer) / 2, (2, 7))
            s.face("wood", p, tone, np.stack([run, np.broadcast_to([[h0 + q0], [h1 + q1]], (2, 7))], -1), .92, out=np.broadcast_to(mid, p.shape))
    s.lathe("brass", at - axis * wide * .56, [(0, outer - .004), (0, r - .006), (wide * .06, r), (wide * 1.06, r), (wide * 1.12, r - .006), (wide * 1.12, outer - .004)], IRON * 1.25, 48, axis=axis, fine=1, sharp=10)
    for i in range(spokes):
        a = np.array((i + .5) / spokes * TAU)
        d = ring(a, 1.0)
        s.tube("wood", [at + d * r * .16, at + d * r * .40, at + d * r * .60, at + d * r * .78], np.array([.052, .060, .042, .046]) * r / .72, carpentry.shade(s.rng, "Sky_WoodLight", .08), 8, .10, ends=False)
    s.lathe("wood", at - axis * wide * .95, [(0, .02), (0, r * .115), (wide * .2, r * .165), (wide * .7, r * .205), (wide * 1.2, r * .205), (wide * 1.7, r * .165), (wide * 1.9, r * .115), (wide * 1.9, .02)], np.array(carpentry.TONE["Sky_Wood"]) * .92, 20, axis=axis, fine=3)
    for h in (-.62, .62):
        s.tube("brass", [at + axis * wide * h + ring(np.array(k / 16 * TAU), r * .180) for k in range(16)], .016, IRON * 1.4, 6, .05, loop=True)
    s.lathe("brass", at + axis * wide * .92, [(0, r * .095), (.05, r * .090), (.075, r * .055), (.080, .004)], GOLD, 16, axis=axis)


def pennant(s, corner, along, down, wide, high, tint=CORAL, edge=IVORY, notch=.0, wave=.05, across=None):
    """小旗：从杆上往外飘，边上一道浅色滚边；notch 尾巴开叉。"""
    corner, along, down = np.asarray(corner, float), unit(np.asarray(along, float)), unit(np.asarray(down, float))
    out = unit(np.cross(along, down)) if across is None else unit(np.asarray(across, float))
    u, v = np.meshgrid(np.linspace(0, 1, 15), np.linspace(0, 1, 8), indexing="ij")
    taper = 1 - u * (1 - .12) if notch == 0 else np.ones_like(u)
    reach = u * wide * (1 - notch * u ** 4 * (1 - np.abs(v * 2 - 1)))
    p = corner + along * reach[..., None] + down * ((v - .5) * high * taper + high / 2 + .06 * high * u)[..., None] + out * (wave * np.sin(u * 7 + v * 1.3) * u ** .7)[..., None]
    rim = (np.minimum(v, 1 - v) < .11) | (u > .94)
    with s.flutter(lambda q: ((q - corner) @ along) / wide, 1, .42):
        s.sheet(p, np.where(rim[..., None], np.asarray(edge), np.asarray(tint) * (.92 + .12 * np.cos(u * 7 + v * 1.3))[..., None]) / CANVAS, .012)
