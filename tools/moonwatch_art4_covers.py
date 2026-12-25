"""art4：大平面上真的铺一层东西。

平屋顶、坝顶、楼面原来是一整块长方体的顶面，纹理再好也像糊了牛皮纸的板。这里把顶面换成一条条、一格格铺上去的料：
卷材、石棉瓦、立边铁皮、碎石压顶、地板格、木地板、坝面板缝。走不上去的屋顶另加通风帽、水箱、空调外机、管线，只看不碰。
能走到的面（坝顶、室内、楼上）只放贴地薄件，外形盒与碰撞一律不变。
"""
import math

import numpy as np

import moonwatch_art4_kinds as kinds
import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear

TAU = 2 * math.pi


class Top:
    """一块平板的顶面。坐标：x z 是沿板边的米数，原点在顶面正中，y 从顶面往上。"""

    def __init__(self, m, low, high, seed, busy=None, inner=(False,) * 4):
        a = np.asarray(m, "f8")[:3, :3]
        size = np.linalg.norm(a, axis=0)
        self.turn = a / size
        self.w, self.t, self.d = (np.asarray(high, "f8") - low) * size
        self.o = a @ np.array([(low[0] + high[0]) / 2, high[1], (low[2] + high[2]) / 2]) + np.asarray(m, "f8")[:3, 3]
        self.grid = float(self.o @ self.turn[:, 0]), float(self.o @ self.turn[:, 2])
        self.rng = np.random.default_rng(seed)
        self.salt = float(self.rng.uniform(0, 50))
        self.quads, self.parts, self.taken = [], [], []
        self.busy = np.zeros((0, 2)) if busy is None else busy
        self.inner = inner                                  # -x +x -z +z 四条边是否接着同一屋面的另一块

    @property
    def area(self):
        return self.w * self.d

    def slope(self):
        """坡向哪条轴、往哪边低：('x' | 'z' | '', ±1)。"""
        x, z = self.turn[1, 0], self.turn[1, 2]
        if max(abs(x), abs(z)) < .012:
            return "", 1
        return ("x", -1 if x > 0 else 1) if abs(x) > abs(z) else ("z", -1 if z > 0 else 1)

    def stain(self, x, z):
        """日晒、积水留下的大块深浅，跨板连续。"""
        x, z = x + self.grid[0], z + self.grid[1]
        s = self.salt * .13
        return 1 + .075 * (math.sin(x * .31 + s) * math.sin(z * .27 - s * 1.7) + .6 * math.sin(x * .83 + z * .57 + s * 2.3) + .4 * math.sin(x * 1.9 - z * 1.6 + s))

    # ---- 铺
    def panel(self, x0, z0, x1, z1, color, cls, along="x", y=0.0, h=0.0, vary=.05, lift=(0, 0, 0, 0), yaw=0.0, edge=True, ends=None, side=.6):
        """一块板：顶面带棱边坐标，h > 0 时补四个侧面。lift 是四角另加的高度，ends 是四角的颜色（按角给就能画出渐变）。"""
        if x1 - x0 < .012 or z1 - z0 < .012:
            return
        c = np.array([(x0, z0), (x0, z1), (x1, z1), (x1, z0)], "f8")
        if yaw:
            mid = c.mean(0)
            r = np.array([[math.cos(yaw), -math.sin(yaw)], [math.sin(yaw), math.cos(yaw)]])
            c = (c - mid) @ r.T + mid
        k = (1 + self.rng.uniform(-vary, vary)) * np.array([self.stain(*p) for p in c])
        base = np.broadcast_to(np.asarray(linear(color) if isinstance(color, str) else color), (4, 3)) if ends is None else np.array([linear(q) if isinstance(q, str) else q for q in ends])
        tint = base * k[:, None]
        top = np.column_stack([c[:, 0], y + h + np.asarray(lift, "f8"), c[:, 1]])
        n = np.cross(top[1] - top[0], top[2] - top[0])
        axis = np.array([math.cos(yaw), math.sin(yaw)]) if along == "x" else np.array([-math.sin(yaw), math.cos(yaw)])
        seed = int(self.rng.integers(32))
        e = np.array([(0, 0), (0, 1), (1, 1), (1, 0)], "f4") if edge else np.full((4, 2), .5, "f4")
        self.quads.append((top, n / np.linalg.norm(n), tint, cls, axis, seed, e))
        if h <= 0:
            return
        low = np.column_stack([c[:, 0], np.full(4, y), c[:, 1]])
        for i in range(4):
            j = (i + 1) % 4
            q = np.array([top[i], low[i], low[j], top[j]])
            n = np.cross(q[1] - q[0], q[2] - q[0])
            self.quads.append((q, n / max(np.linalg.norm(n), 1e-9), tint[[i, i, j, j]] * np.array([side, side * .6, side * .6, side])[:, None], cls, axis, seed, np.full((4, 2), .5, "f4")))

    def under(self, color="2b2927", y=-.012):
        """板缝底下的黑底。"""
        self.panel(-self.w / 2, -self.d / 2, self.w / 2, self.d / 2, color, S.CONCRETE, y=y, vary=0, edge=False)

    def lines(self, axis, step, shift=0.0):
        """世界对齐的分格线 → 本地坐标的分段端点。"""
        half, at = (self.w / 2, self.grid[0]) if axis == "x" else (self.d / 2, self.grid[1])
        first = math.ceil((at - half - shift) / step + 1e-6)
        q = [-half] + [k * step + shift - at for k in range(first, first + int(2 * half / step) + 2) if -half + .06 < k * step + shift - at < half - .06] + [half]
        return q

    def cells(self, sx, sz, gap=.012, stagger=0.0):
        """铺格子：→ (x0, z0, x1, z1, 列号, 行号)。"""
        zs = self.lines("z", sz)
        for j in range(len(zs) - 1):
            row = int(round((zs[j + 1] + self.grid[1]) / sz)) if j < len(zs) - 2 else int(round((zs[j] + self.grid[1]) / sz)) + 1
            xs = self.lines("x", sx, stagger * sx * (row % 2))
            for i in range(len(xs) - 1):
                col = int(round((xs[i + 1] + self.grid[0]) / sx)) if i < len(xs) - 2 else int(round((xs[i] + self.grid[0]) / sx)) + 1
                g = gap / 2
                yield xs[i] + g, zs[j] + g, xs[i + 1] - g, zs[j + 1] - g, col, row

    def blob(self, x, z, r, color, cls, y=.03, points=8, flat=.55, puff=1.0, turn=None):
        """贴地的一小团（苔、积灰、油渍）：边上碎，中间略鼓。puff=0 就是平平一层。"""
        a = np.arange(points) / points * TAU + self.rng.uniform(0, 1)
        k = self.rng.uniform(.55, 1.15, points)
        ring = np.column_stack([np.cos(a) * r * k, np.zeros(points), np.sin(a) * r * k * (self.rng.uniform(flat, 1) if puff else flat)])
        if turn == "z":
            ring = ring[:, ::-1]
        pos = np.concatenate([ring, [[0, min(.02, r * .08) * puff, 0]]]) + [x, y, z]
        nor = np.concatenate([np.column_stack([np.cos(a) * .25 * puff, np.ones(points), np.sin(a) * .25 * puff]), [[0, 1, 0]]])
        tri = np.array([(points, (i + 1) % points, i) for i in range(points)])
        c = np.asarray(linear(color)) * self.stain(x, z)
        tone = np.concatenate([self.rng.uniform(.72, .95, points), [1.08]]) if puff else np.concatenate([self.rng.uniform(.94, 1.03, points), [1.02]])
        self.parts.append((S.shape(pos, nor, tone[:, None] * c, S.outward(pos, tri, S.unit(nor)), cls), None))

    # ---- 摆
    def add(self, p, x=0.0, z=0.0, y=0.0, yaw=0.0, scale=1.0, long_=None):
        """long_：这一件的长轴（本地偏航），决定木纹、管线纹理的走向。"""
        self.parts.append((S.place(p, (x, y, z), scale, yaw), yaw if long_ is None else long_))

    def free(self, x, z, r):
        if abs(x) > self.w / 2 - r - .12 or abs(z) > self.d / 2 - r - .12:
            return False
        if len(self.busy) and (np.hypot(self.busy[:, 0] - x, self.busy[:, 1] - z) < r + .22).any():
            return False
        return all(math.hypot(x - a, z - b) > r + c + .18 for a, b, c in self.taken)

    def spot(self, r, tries=40, near=None):
        for _ in range(tries):
            x, z = self.rng.uniform(-.5, .5) * (self.w - 2 * r), self.rng.uniform(-.5, .5) * (self.d - 2 * r)
            if near is not None:
                x, z = near(x, z)
            if self.free(x, z, r):
                self.taken.append((x, z, r))
                return x, z
        return None

    # ---- 收
    def faces(self):
        import moonwatch_art4_model as model
        flip = np.linalg.det(self.turn) < 0
        out = []
        if self.quads:
            pos = np.array([q[0] for q in self.quads]) @ self.turn.T + self.o
            nor = np.array([q[1] for q in self.quads]) @ np.linalg.inv(self.turn)
            nor /= np.linalg.norm(nor, axis=1, keepdims=True)
            tint = np.array([q[2] for q in self.quads])
            cls = np.array([q[3] for q in self.quads], "u1")
            axis = np.array([(q[4][0], 0, q[4][1]) for q in self.quads]) @ self.turn.T
            angle = model.heading(axis[:, 0], axis[:, 2])
            seed = np.array([q[5] for q in self.quads], "u1")
            e = np.array([q[6] for q in self.quads])
            for tri in ((0, 2, 1), (0, 3, 2)) if flip else ((0, 1, 2), (0, 2, 3)):
                t = list(tri)
                out.append(model.pack(pos[:, t].astype("f4"), np.repeat(nor[:, None], 3, 1), tint[:, t], np.full(len(pos), 255, "u1"), cls, angle, seed, e[:, t]))
        for p, yaw in self.parts:
            world = p.pos @ self.turn.T + self.o
            normal = S.unit(p.normal @ np.linalg.inv(self.turn))
            q = p._replace(pos=world, normal=normal, tri=S.outward(world, p.tri, normal))
            a = self.turn @ np.array([math.cos(yaw or 0), 0, -math.sin(yaw or 0)])
            out.append(model.pack_shape(q, int(self.rng.integers(32)), int(model.heading(a[0], a[2]))))
        return np.concatenate(out) if out else None


# ---------------------------------------------------------------- 屋面
def strips(t, wide, long_, colors, cls, h, vary=.06, gap=.0):
    """顺着屋脊方向一条条铺。→ 每条的 (起, 止, 横向中线)。"""
    axis, down = t.slope()
    along = "z" if axis == "x" or not axis and t.d > t.w else "x"
    span, run = (t.w, t.d) if along == "z" else (t.d, t.w)
    n = max(int(round(span / wide)), 1)
    laps = []
    for i in range(n):
        a, b = -span / 2 + span * i / n + gap / 2, -span / 2 + span * (i + 1) / n - gap / 2
        at, first = -run / 2, True
        while at < run / 2 - .01:
            length = t.rng.uniform(*long_) * (t.rng.uniform(.25, 1) if first else 1)
            end = min(at + length, run / 2)
            if run / 2 - end < 1.2:
                end = run / 2
            color = t.rng.choice(colors)
            up = .012 if (down > 0) == (i % 2 == 0) else 0
            if along == "z":
                t.panel(a, at, b, end - .012, str(color), cls, "z", h=h, vary=vary, lift=(up, up, .012 - up, .012 - up))
            else:
                t.panel(at, a, end - .012, b, str(color), cls, "x", h=h, vary=vary, lift=(up, .012 - up, .012 - up, up))
            at, first = end, False
        laps.append(b + gap / 2)
    return along, laps[:-1], run


def tar(t, along, laps, run, share=.3, color="262423", y=.03):
    """补过的搭接缝：一段段沥青。"""
    for at in laps:
        p = -run / 2
        while p < run / 2:
            length = t.rng.uniform(1.0, 4.5)
            if t.rng.random() < share:
                w, a, b = t.rng.uniform(.035, .065), p, min(p + length, run / 2)
                q = (at - w, a, at + w, b) if along == "z" else (a, at - w, b, at + w)
                t.panel(*q, color, S.RUBBER, along, y=y, h=.006, vary=.12)
            p += length


def patches(t, count, colors, cls, y=.03, size=(.5, 1.6)):
    for _ in range(int(count)):
        w, d = t.rng.uniform(*size), t.rng.uniform(*size)
        if w > t.w - .3 or d > t.d - .3:
            continue
        x, z = t.rng.uniform(-.5, .5) * (t.w - w - .2), t.rng.uniform(-.5, .5) * (t.d - d - .2)
        t.panel(x - w / 2, z - d / 2, x + w / 2, z + d / 2, str(t.rng.choice(colors)), cls, "x" if t.rng.random() < .5 else "z", y=y, h=.012, yaw=t.rng.normal(0, .05))


def moss(t, count, y=.035, colors=("5c6a36", "6a713c", "4c5a30")):
    """苔长在低处和边角，一窝一窝。"""
    axis, down = t.slope()
    for _ in range(int(count)):
        u, v = t.rng.uniform(-.5, .5) * t.w * .94, t.rng.uniform(-.5, .5) * t.d * .94
        if axis == "x":
            u = down * (t.w / 2 - abs(t.rng.normal(0, .16)) * t.w - .2)
        elif axis == "z":
            v = down * (t.d / 2 - abs(t.rng.normal(0, .16)) * t.d - .2)
        elif t.rng.random() < .7:
            if t.rng.random() < .5:
                u = math.copysign(t.w / 2 - .25 - abs(t.rng.normal(0, .25)), u)
            else:
                v = math.copysign(t.d / 2 - .25 - abs(t.rng.normal(0, .25)), v)
        c = str(t.rng.choice(colors))
        for _ in range(int(t.rng.integers(3, 8))):
            x, z = u + t.rng.normal(0, .28), v + t.rng.normal(0, .28)
            r = t.rng.uniform(.05, .20)
            if abs(x) < t.w / 2 - r and abs(z) < t.d / 2 - r:
                t.blob(x, z, r, c, S.MOSS, y + t.rng.uniform(0, .006), 7)


def rim(t, color="6a6c69", w=.15, h=.07, cls=S.METAL):
    """外沿一圈压边；接着另一块屋面的那边不做，已有女儿墙的边也不做。"""
    for i, (x0, z0, x1, z1) in enumerate(((-t.w / 2, -t.d / 2, -t.w / 2 + w, t.d / 2), (t.w / 2 - w, -t.d / 2, t.w / 2, t.d / 2), (-t.w / 2, -t.d / 2, t.w / 2, -t.d / 2 + w), (-t.w / 2, t.d / 2 - w, t.w / 2, t.d / 2))):
        if t.inner[i]:
            continue
        if len(t.busy):
            near = np.abs(t.busy[:, 0] - (x0 + x1) / 2) if i < 2 else np.abs(t.busy[:, 1] - (z0 + z1) / 2)
            if (near < .3).sum() > 8:
                continue
        n = max(int(round((z1 - z0 if i < 2 else x1 - x0) / 2.4)), 1)
        for k in range(n):
            a, b = k / n, (k + 1) / n
            q = (x0, z0 + (z1 - z0) * a, x1, z0 + (z1 - z0) * b - .008) if i < 2 else (x0 + (x1 - x0) * a, z0, x0 + (x1 - x0) * b - .008, z1)
            t.panel(*q, color, cls, "z" if i < 2 else "x", h=h, vary=.10)


def ridge(t, color, w=.34, h=.075, cls=S.SHEET):
    """屋脊盖瓦：接着另一半屋面的那条高边。"""
    axis, down = t.slope()
    if not axis:
        return
    i = {("x", 1): 0, ("x", -1): 1, ("z", 1): 2, ("z", -1): 3}[axis, down]
    if not t.inner[i]:
        return
    run = t.d if i < 2 else t.w
    n = max(int(round(run / 1.1)), 1)
    s = -1 if i % 2 == 0 else 1
    edge = s * (t.w if i < 2 else t.d) / 2
    a, b = sorted((edge, edge - s * w / 2))
    for k in range(n):
        p, q = -run / 2 + run * k / n, -run / 2 + run * (k + 1) / n - .015
        t.panel(*((a, p, b, q) if i < 2 else (p, a, q, b)), color, cls, "x" if i < 2 else "z", y=.02, h=h, vary=.10)


def felt(t, colors=("54504a", "5a554e", "4f4b45", "5f594f")):
    t.under()
    along, laps, run = strips(t, 1.0, (6.0, 9.5), colors, S.RUBBER, .02, .05)
    tar(t, along, laps, run)
    patches(t, t.area / 40, ("403c38", "67605a", "46413c", "6d655a"), S.RUBBER)
    moss(t, t.area / 16)
    rim(t)


def asbestos(t, colors=("8a8880", "7c7c76", "979489", "83847a", "8f8b7e")):
    """石棉瓦：一张压一张，坏了的换成别的颜色，低处长苔。"""
    t.under("241f1c", -.02)
    axis, down = t.slope()
    axis = axis or ("x" if t.w <= t.d else "z")
    fall, run = (t.w, t.d) if axis == "x" else (t.d, t.w)
    rows, cols = max(int(round(fall / 1.55)), 1), max(int(round(run / .92)), 1)
    for r in range(rows):
        for c in range(cols):
            a, b = fall * r / rows, fall * (r + 1) / rows + (.10 if r < rows - 1 else 0)
            p, q = -run / 2 + run * c / cols, -run / 2 + run * (c + 1) / cols + (.05 if c < cols - 1 else 0)
            dice = t.rng.random()
            if dice < .012:
                for k in (.3, .75):                         # 缺一张，露出檩条
                    u = down * (-fall / 2 + a + (b - a) * k)
                    t.panel(*((u - .04, p, u + .04, q) if axis == "x" else (p, u - .04, q, u + .04)), "6e5540", S.WOOD, "z" if axis == "x" else "x", y=-.015, h=.02)
                continue
            color = "b0ab9d" if dice < .05 else "6f7360" if dice < .13 else "86705c" if dice < .16 else str(t.rng.choice(colors))
            u0, u1 = sorted((down * (-fall / 2 + a), down * (-fall / 2 + b)))
            low, high = (.034, .006) if down > 0 else (.006, .034)
            low, high = low + (c % 2) * .006, high + (c % 2) * .006
            side = t.rng.normal(0, .006)
            if axis == "x":
                t.panel(u0, p, u1, q, color, S.SHEET, "x", h=.008, lift=(high, high + side, low + side, low) if down > 0 else (high, high + side, low + side, low), vary=.06)
            else:
                t.panel(p, u0, q, u1, color, S.SHEET, "z", h=.008, lift=(high, low, low + side, high + side), vary=.06)
    ridge(t, "7f7d75")
    moss(t, t.area / 9, .05)


def seam(t, color="7b4a3b", rust="5c3c2c", pitch=.62):
    """立边铁皮：一垄一条立边，漆晒花了，檐口先锈。"""
    t.under("2a2422")
    axis, down = t.slope()
    axis = axis or ("x" if t.w <= t.d else "z")
    fall, run = (t.w, t.d) if axis == "x" else (t.d, t.w)
    n = max(int(round(run / pitch)), 1)
    base, rust = np.asarray(linear(color)), np.asarray(linear(rust))
    pale = np.clip(base * 1.25 + .035, 0, 1)
    for i in range(n):
        p, q = -run / 2 + run * i / n, -run / 2 + run * (i + 1) / n
        k = max(int(round(fall / 2.5)), 1)
        for j in range(k):
            a, b = down * (-fall / 2 + fall * j / k), down * (-fall / 2 + fall * (j + 1) / k)
            fade = t.rng.uniform(0, .55)
            eat = t.rng.uniform(.25, .85) if j == k - 1 else t.rng.uniform(0, .18)
            up, low = base * (1 - fade) + pale * fade, base * (1 - eat) + rust * eat
            c = [up if u == a else low for u in ((min(a, b),) * 2 + (max(a, b),) * 2)]
            u0, u1 = min(a, b), max(a, b)
            if axis == "x":
                t.panel(u0, p, u1 - .006, q, "", S.PAINT, "x", ends=c, vary=.05)
            else:
                t.panel(p, u0, q, u1 - .006, "", S.PAINT, "z", ends=[c[0], c[2], c[2], c[0]], vary=.05)
        if i:
            r = (-fall / 2, p - .016, fall / 2, p + .016) if axis == "x" else (p - .016, -fall / 2, p + .016, fall / 2)
            t.panel(*r, base * .92, S.PAINT, axis, h=.045, vary=.10, side=.5)
    ridge(t, base * .9, .30, .06, S.PAINT)
    rim(t, base * .8, .07, .05, S.PAINT)


def gravel(t, stone="b4ae9f", slab_="958f83"):
    """碎石压顶：石子有深有浅，设备之间铺一趟垫脚板。"""
    t.under("5a554d", -.004)
    for x0, z0, x1, z1, i, j in t.cells(1.3, 1.3, 0):
        t.panel(x0, z0, x1, z1, stone, S.RUBBLE, "x" if (i + j) % 2 else "z", vary=.02, edge=False)
    if t.w > 5 and t.d > 5:
        x, z = -t.w / 2 + 1.1, -t.d / 2 + 1.1
        path = []
        while x < t.w / 2 - 1.0:
            path.append((x, z))
            x += .62
        while z < t.d / 2 - 1.0:
            path.append((x, z))
            z += .62
        for x, z in path:
            if t.rng.random() > .05 and t.free(x, z, .30):
                t.panel(x - .28, z - .28, x + .28, z + .28, slab_, S.CONCRETE, "x", h=.045, yaw=t.rng.normal(0, .035), vary=.08)
    moss(t, t.area / 26, .02)
    rim(t, "77766f", .18, .10)


def membrane(t, colors=("979b98", "8f9391", "9fa29d")):
    """防水卷材：浅灰一幅幅焊起来，焊缝发黑，走道贴防滑垫。"""
    t.under()
    along, laps, run = strips(t, 1.7, (8.0, 14.0), colors, S.PLASTER, .012, .035)
    tar(t, along, laps, run, .85, "6d716f", .02)
    patches(t, t.area / 60, ("a9aba5", "7f8381"), S.PLASTER, .02, (.4, 1.1))
    moss(t, t.area / 40, .024)
    rim(t, "6f7473", .16, .09)


def deck(t, color="9a978c", odd="7b8a86"):
    """雨棚铁皮顶：一张张压型板，雨水槽那头发黑。"""
    axis, down = t.slope()
    axis = axis or ("x" if t.w <= t.d else "z")
    fall, run = (t.w, t.d) if axis == "x" else (t.d, t.w)
    n = max(int(round(run / .86)), 1)
    for i in range(n):
        p, q = -run / 2 + run * i / n, -run / 2 + run * (i + 1) / n
        c = odd if t.rng.random() < .08 else color
        a = np.asarray(linear(c))
        dark = a * np.array([.62, .55, .46])
        ends = [a, a, dark, dark] if axis == "x" else [a, dark, dark, a]
        r = (-fall / 2, p, fall / 2, q - .01) if axis == "x" else (p, -fall / 2, q - .01, fall / 2)
        t.panel(*r, "", S.SHEET, axis, ends=ends, vary=.07)
        if i:
            r = (-fall / 2, p - .02, fall / 2, p + .02) if axis == "x" else (p - .02, -fall / 2, p + .02, fall / 2)
            t.panel(*r, a * .86, S.METAL, axis, h=.03, vary=.08)
    rim(t, "6b6a64", .10, .06)


def shingles(t, colors=("6a5a49", "716050", "63543f", "776853", "6b5f4f")):
    """木瓦：一排压一排，长短不齐。"""
    t.under("231d19")
    axis, down = t.slope()
    axis = axis or ("x" if t.w <= t.d else "z")
    fall, run = (t.w, t.d) if axis == "x" else (t.d, t.w)
    rows = max(int(round(fall / .34)), 1)
    for r in range(rows):
        p = -run / 2
        while p < run / 2 - .02:
            w = min(t.rng.uniform(.16, .34), run / 2 - p)
            if run / 2 - p - w < .1:
                w = run / 2 - p
            a, b = -fall / 2 + fall * r / rows, -fall / 2 + fall * (r + 1) / rows + (t.rng.uniform(.03, .11) if r < rows - 1 else 0)
            u0, u1 = sorted((down * a, down * b))
            hi, lo = .008, .045
            c = str(t.rng.choice(colors))
            if axis == "x":
                l = (hi, hi, lo, lo) if down > 0 else (lo, lo, hi, hi)
                t.panel(u0, p, u1, p + w - .012, c, S.WOOD, "x", h=.006, lift=l, vary=.09)
            else:
                l = (hi, lo, lo, hi) if down > 0 else (lo, hi, hi, lo)
                t.panel(p, u0, p + w - .012, u1, c, S.WOOD, "z", h=.006, lift=l, vary=.09)
            p += w
    ridge(t, "5a493b", .30, .06, S.WOOD)
    moss(t, t.area / 6, .05)


# ---------------------------------------------------------------- 屋顶设备（只看不碰）
def box(rng, x, y, z, color, cls=S.PAINT, bevel=.02, vary=.06):
    """底面落在 y=0 的倒角箱体。"""
    return S.place(kinds.paint(kinds.slab(bevel, round(x, 2), round(y, 2), round(z, 2), cls), color, vary, rng), (0, y / 2, 0))


def cowl(rng, r=.24, h=.62, color="7f827e"):
    """蘑菇风帽。"""
    return S.join([box(rng, r * 3, .10, r * 3, "8a857a", S.CONCRETE),
                   kinds.turned([(r, .06, .55), (r, h * .72, .85)], 10, color, S.METAL),
                   kinds.turned([(r * 1.55, h * .74, .50), (r * 1.62, h * .80, .95), (r * 1.05, h * .97, 1.05), (r * .25, h * 1.04, 1.1)], 10, color, S.METAL)])


def turbine(rng, r=.30):
    """球形风帽：一圈竖叶片，明暗相间。"""
    n = 14
    ball = kinds.turned([(r * .55, .30, .5), (r * .95, .40, .9), (r * 1.08, .56, 1.1), (r * .95, .72, 1.05), (r * .45, .86, 1.1)], n, "9a9d9b", S.METAL)
    k = np.where(np.arange(len(ball.pos)) % n % 2 == 0, 1.18, .46)
    k[-n - 1:] = 1.0
    return S.join([box(rng, r * 2.4, .10, r * 2.4, "837e74", S.CONCRETE), kinds.turned([(r * .62, .06, .5), (r * .62, .30, .8)], 10, "85888a", S.METAL), ball._replace(tint=ball.tint * k[:, None])])


def outdoor(rng, color=None):
    """空调外机：机壳、风扇罩、垫脚。"""
    c = color or str(rng.choice(["a8a498", "989a92", "a39a86"]))
    fan = S.place(kinds.turned([(.25, 0, .35), (.25, .012, .55), (.235, .015, .22), (.07, .02, .30)], 12, "3d4143", S.METAL), (-.13, .33, -.182), 1.0, 0, -math.pi / 2)
    grille = S.place(kinds.turned([(.275, 0, .8), (.262, .02, 1.05)], 12, "6d706d", S.METAL), (-.13, .33, -.172), 1.0, 0, -math.pi / 2)
    feet = [S.place(box(rng, .10, .08, .42, "4e4b47", S.CONCRETE, .01), (s * .30, 0, 0)) for s in (-1, 1)]
    body = S.place(box(rng, .88, .60, .34, c, S.PAINT, .025), (0, .07, 0))
    pipe = S.place(kinds.bar(rng, .7, .022, "c9c2b0", S.FABRIC), (.55, .04, .10), 1.0, .35)
    return S.join([body, grille, fan, *feet, pipe])


def tank(rng, r=.62, h=1.25):
    """不锈钢水箱：鼓肚、加强箍、小盖、支墩、一根水管。"""
    rows = [(r * .92, .30, .48), (r, .38, .72)]
    for i in range(4):
        y = .38 + (h - .38) * (i + .5) / 4
        rows += [(r, y - .02, .92), (r * 1.025, y, 1.14), (r, y + .02, .84)]
    rows += [(r, h, 1.0), (r * .82, h + .12, 1.08), (r * .30, h + .19, 1.12)]
    body = kinds.turned(rows, 16, str(rng.choice(["8d9493", "7f8a8c", "95938a"])), S.METAL)
    lid = S.place(kinds.turned([(r * .26, 0, .7), (r * .28, .06, 1.05)], 10, "6b6f70", S.METAL), (0, h + .17, 0))
    base = [S.place(box(rng, .26, .32, r * 1.7, "7e786d", S.BRICK), (s * r * .52, 0, 0)) for s in (-1, 1)]
    pipe = [S.place(kinds.bar(rng, h * .8, .03, "6a6d6c"), (r * 1.10, h * .42, .1), 1.0, 0, 0, math.pi / 2), S.place(kinds.bar(rng, 1.1, .03, "6a6d6c"), (r * 1.10 + .5, .05, .1))]
    return S.join([body, lid, *base, *pipe])


def flue(rng, h=1.35):
    """砖烟囱：抹灰压顶、两只陶管。"""
    parts = [box(rng, .72, h, .52, "7d5a49", S.BRICK, .015), S.place(box(rng, .86, .10, .66, "8d877b", S.CONCRETE), (0, h, 0))]
    parts += [S.place(kinds.turned([(.11, 0, .6), (.12, .26, 1.0), (.135, .28, 1.1), (.135, .33, 1.05)], 8, "9a5f45", S.PAINT), (s * .17, h + .09, 0)) for s in (-1, 1)]
    return S.join(parts + [S.place(box(rng, 1.0, .05, .80, "4a4642", S.RUBBER, .01), (0, .005, 0))])


def glazing(rng, w=2.2, d=1.2):
    """老虎天窗：砖座、斜玻璃、铁棂。"""
    parts = [box(rng, w, .26, d, "85807a", S.CONCRETE)]
    n = max(int(round(w / .55)), 2)
    for i in range(n):
        x = ((i + .5) / n - .5) * (w - .10)
        parts.append(S.place(kinds.paint(kinds.slab(.008, round((w - .10) / n - .05, 2), .03, round(d - .12, 2), S.GLASS), str(rng.choice(["6f8c90", "7d979a", "5f7d84", "8a9a94"])), .1, rng), (x, .33, 0), 1.0, 0, .10))
    for i in range(n + 1):
        parts.append(S.place(box(rng, .045, .06, d - .04, "4d5355", S.METAL, .008), ((i / n - .5) * (w - .08), .31, 0), 1.0, 0, .10))
    return S.join(parts)


def hatch(rng):
    """检修口：水泥圈、铁盖、把手。"""
    return S.join([box(rng, .95, .24, .95, "8a857a", S.CONCRETE), S.place(box(rng, 1.02, .05, 1.02, "5d6a66", S.PAINT, .012), (0, .24, 0)), S.place(box(rng, .26, .04, .04, "a08a4e", S.PAINT, .008), (0, .29, -.34))])


def aerial(rng, h=2.6):
    """天线杆：一根主杆、几道横杆、三条拉线。"""
    parts = [box(rng, .36, .12, .36, "837e74", S.CONCRETE), S.place(kinds.bar(rng, h, .028, "70716e"), (0, h / 2 + .06, 0), 1.0, 0, 0, math.pi / 2)]
    for i in range(5):
        parts.append(S.place(kinds.bar(rng, 1.0 - .14 * i, .012, "8b8c88"), (0, h * (.72 + .055 * i), 0), 1.0, .5))
    for i in range(3):
        a = i * TAU / 3 + .4
        length = math.hypot(1.1, h * .7)
        parts.append(S.place(kinds.bar(rng, length, .008, "55544f"), (math.cos(a) * .55, h * .35, -math.sin(a) * .55), 1.0, a, 0, -math.atan2(h * .7, 1.1)))
    return S.join(parts)


def dish(rng, r=.46):
    """锅盖天线。"""
    bowl = kinds.turned([(r * .18, 0, .62), (r * .62, .05, .78), (r, .17, 1.0), (r * .96, .165, .72), (r * .5, .06, .52)], 14, "a7a69d", S.PAINT)
    arm = S.place(kinds.bar(rng, r * 1.1, .014, "5d5f5d"), (r * .30, .22, 0), 1.0, 0, 0, .75)
    top = S.place(S.join([bowl, arm]), (0, .62, -.10), 1.0, 0, -.72)
    return S.join([box(rng, .40, .10, .40, "837e74", S.CONCRETE), S.place(kinds.bar(rng, .62, .03, "6a6c69"), (0, .36, 0), 1.0, 0, 0, math.pi / 2), top])


def tarpaulin(rng, w=2.3, d=1.7):
    """漏雨处盖的油布，拿砖头和旧轮胎压着。"""
    nx, nz = 9, 7
    x, z = np.meshgrid(np.linspace(-.5, .5, nx), np.linspace(-.5, .5, nz), indexing="ij")
    ph = rng.uniform(0, 6, 4)
    y = .06 + .022 * np.sin(x * 11 + ph[0] + z * 3) + .018 * np.sin(z * 13 + ph[1]) + .012 * np.sin((x + z) * 23 + ph[2])
    edge = np.maximum(abs(x), abs(z)) > .49
    y = np.where(edge, .035, np.maximum(y, .042))
    pos = np.stack([x * w + .05 * np.sin(z * 9 + ph[3]), y, z * d + .05 * np.sin(x * 8 + ph[0])], -1)
    gx, gz = np.gradient(y, w / (nx - 1), axis=0), np.gradient(y, d / (nz - 1), axis=1)
    nor = np.stack([-gx * 1.6, np.ones_like(y), -gz * 1.6], -1)
    i = np.arange(nx * nz).reshape(nx, nz)
    a, b, c, e = i[:-1, :-1].ravel(), i[:-1, 1:].ravel(), i[1:, 1:].ravel(), i[1:, :-1].ravel()
    tri = np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, e], 1)])
    tone = .80 + 6.5 * (y - .055) + rng.uniform(-.05, .05, y.shape)
    p = S.shape(pos.reshape(-1, 3), nor.reshape(-1, 3), tone.ravel(), tri, S.FABRIC)
    sheet = kinds.paint(p._replace(tri=S.outward(p.pos, p.tri, p.normal)), str(rng.choice(["55707e", "6f7455", "7e6b56", "8b8a80"])), .06, rng)
    parts = [sheet]
    for sx, sz in ((-.44, -.42), (.43, -.44), (.45, .41), (-.42, .43), (0, .45)):
        if rng.random() < .28:
            parts.append(S.place(kinds.paint(kinds.tyre(9), "3b3a39", .1, rng), (sx * w, .10, sz * d), (.52, .52, .52), rng.uniform(0, 6)))
        else:
            parts.append(S.place(box(rng, .24, .07, .115, str(rng.choice(["8f5341", "7f4a3b", "9a6a50"])), S.BRICK, .008), (sx * w, .03, sz * d), 1.0, rng.uniform(-1.5, 1.5)))
    return S.join(parts)


def heap(rng):
    """修屋顶剩下的一摞料：瓦、板条、半袋灰。"""
    parts = []
    for i in range(int(rng.integers(3, 6))):
        parts.append(S.place(box(rng, 1.15, .035, .62, str(rng.choice(["86837a", "7a776f", "94907f"])), S.SHEET, .006), (rng.normal(0, .03), i * .04, rng.normal(0, .03)), 1.0, rng.normal(0, .05)))
    for i in range(3):
        parts.append(S.place(box(rng, 1.6, .045, .10, str(rng.choice(["7d6248", "8d7052"])), S.WOOD, .006), (.1, 0, .46 + i * .12), 1.0, rng.normal(0, .06)))
    return S.join(parts)


def pipes(t, color="7c7a72", count=2):
    """沿长边走的一组管子：垫块、弯头、包着保温棉。"""
    along = "x" if t.w > t.d else "z"
    run, span = (t.w, t.d) if along == "x" else (t.d, t.w)
    length = run * t.rng.uniform(.45, .8)
    for _ in range(20):
        at, mid = t.rng.uniform(-.38, .38) * span, t.rng.uniform(-.5, .5) * (run - length - .6)
        pts = [(mid + (k / 8 - .5) * length, at) for k in range(9)]
        if all(t.free(*(p if along == "x" else p[::-1]), .22) for p in pts):
            break
    else:
        return
    parts = []
    for i in range(count):
        off = (i - (count - 1) / 2) * .19
        r = .055 if i == 0 else .035
        parts.append(S.place(kinds.bar(t.rng, length, r, color if i else "a39c8b", S.METAL if i else S.FABRIC), (0, .15, off)))
        parts.append(S.place(kinds.bar(t.rng, .20, r, color if i else "a39c8b", S.METAL if i else S.FABRIC), (length / 2, .07, off), 1.0, 0, 0, math.pi / 2))
    for k in range(max(int(length / 1.7), 2)):
        parts.append(S.place(box(t.rng, .14, .11, .46, "837d72", S.CONCRETE, .012), ((k + .5) / max(int(length / 1.7), 2) * length - length / 2, 0, 0)))
    x, z = (mid, at) if along == "x" else (at, mid)
    t.add(S.join(parts), x, z, .015, 0 if along == "x" else -math.pi / 2)
    t.taken += [((p, q, .24) if along == "x" else (q, p, .24)) for p, q in pts]


KIT = {                                                     # 设备 → (占地半径, 造法)
    "cowl": (.38, lambda t: cowl(t.rng)), "smallcowl": (.28, lambda t: cowl(t.rng, .15, .48, "6f6a60")), "turbine": (.40, lambda t: turbine(t.rng)), "outdoor": (.58, lambda t: outdoor(t.rng)),
    "tank": (.95, lambda t: tank(t.rng)), "flue": (.55, lambda t: flue(t.rng)), "glazing": (1.20, lambda t: glazing(t.rng)), "hatch": (.72, lambda t: hatch(t.rng)), "aerial": (.42, lambda t: aerial(t.rng)),
    "dish": (.50, lambda t: dish(t.rng)), "tarp": (1.35, lambda t: tarpaulin(t.rng)), "heap": (.95, lambda t: heap(t.rng))}


def furnish(t, wish, most=9):
    """按清单往空处摆，摆不下就算了。"""
    n = 0
    for name in wish:
        if n >= most:
            break
        r, make = KIT[name]
        at = t.spot(r)
        if at is None:
            continue
        yaw = 0 if name in ("outdoor", "glazing", "hatch", "flue") else t.rng.uniform(0, TAU)
        if name in ("outdoor",) and t.rng.random() < .4:
            yaw = -math.pi / 2                              # 风扇朝镜头两侧
        t.add(make(t), *at, .02, yaw + t.rng.normal(0, .03))
        n += 1


# ---------------------------------------------------------------- 楼面与坝面（走得到，只放薄件）
def tiles(t, step, colors, cls=S.TILE, check=False, vary=.04, worn=.0, stagger=0.0, gap=.012, sz=None):
    t.under("34312d")
    pale = np.asarray(linear("8d867a"))
    for x0, z0, x1, z1, i, j in t.cells(step, sz or step, gap, stagger):
        c = np.asarray(linear(colors[(i + j) % 2] if check else str(t.rng.choice(colors))))
        if worn and t.rng.random() < worn:
            k = t.rng.uniform(.25, .7)
            c = c * (1 - k) + pale * k * .8
        t.panel(x0, z0, x1, z1, c, cls, "x" if t.rng.random() < .5 else "z", vary=vary)


def boards(t, colors, wide=.17, length=(2.0, 3.8), vary=.10, along=None):
    """木地板：一块块错缝，深浅各不相同。"""
    t.under("241d18")
    along = along or ("x" if t.w >= t.d else "z")
    run, span = (t.w, t.d) if along == "x" else (t.d, t.w)
    n = max(int(round(span / wide)), 1)
    for i in range(n):
        a, b = -span / 2 + span * i / n + .004, -span / 2 + span * (i + 1) / n - .004
        p = -run / 2
        first = True
        while p < run / 2 - .02:
            q = p + t.rng.uniform(*length) * (t.rng.uniform(.2, 1) if first else 1)
            q = run / 2 if run / 2 - q < .5 else q
            t.panel(*((p, a, q - .006, b) if along == "x" else (a, p, b, q - .006)), str(t.rng.choice(colors)), S.WOOD, along, vary=vary)
            p, first = q, False


def cement(t, step=2.4, colors=("8a857b", "827d74", "918b80"), oil=True):
    """水泥地坪：两米来方的分缝、油渍、补疤。"""
    t.under("3d3934")
    for x0, z0, x1, z1, *_ in t.cells(step, step, .02):
        t.panel(x0, z0, x1, z1, str(t.rng.choice(colors)), S.CONCRETE, "x" if t.rng.random() < .5 else "z", vary=.05)
    patches(t, t.area / 60, ("9b9589", "716c64"), S.CONCRETE, .0, (.5, 1.4))
    for _ in range(int(t.area / 22) if oil else 0):
        t.blob(t.rng.uniform(-.45, .45) * t.w, t.rng.uniform(-.45, .45) * t.d, t.rng.uniform(.12, .45), str(t.rng.choice(["4b443c", "564e44", "3f3a35"])), S.CONCRETE, .004, 10)


def terrace(t):
    """能走的平屋顶：隔热砖架空铺，缺角、松动、缝里长苔，女儿墙根积着落叶。"""
    t.under("2f2c28", -.01)
    for x0, z0, x1, z1, i, j in t.cells(.66, .66, .022, .5):
        dice = t.rng.random()
        if dice < .022 and x1 - x0 > .4:
            t.blob((x0 + x1) / 2, (z0 + z1) / 2, .2, "5a6337", S.MOSS, -.004, 8)
            continue
        c = "6c6c55" if dice < .08 else "9a9488" if dice < .13 else str(t.rng.choice(["857f74", "7d776d", "8b8579", "817b72"]))
        t.panel(x0, z0, x1, z1, c, S.CONCRETE, "x" if t.rng.random() < .5 else "z", y=-.004, h=.014, vary=.05, yaw=t.rng.normal(0, .022) if dice > .93 else 0, lift=t.rng.uniform(0, .008, 4))
    for _ in range(int(t.area / 5)):
        x, z = t.rng.uniform(-.5, .5) * t.w, t.rng.uniform(-.5, .5) * t.d
        if t.rng.random() < .75:
            if t.rng.random() < .5:
                x = math.copysign(t.w / 2 - .42 - abs(t.rng.normal(0, .22)), x)
            else:
                z = math.copysign(t.d / 2 - .42 - abs(t.rng.normal(0, .22)), z)
        c, leaf = (str(t.rng.choice(["5c6a36", "6a713c"])), S.MOSS) if t.rng.random() < .5 else (str(t.rng.choice(["7d5f3c", "8d7345", "6b5137"])), S.LEAVES)
        for _ in range(int(t.rng.integers(3, 9))):
            a, b = x + t.rng.normal(0, .25), z + t.rng.normal(0, .25)
            if abs(a) < t.w / 2 - .3 and abs(b) < t.d / 2 - .3:
                t.blob(a, b, t.rng.uniform(.035, .12), c, leaf, .014, 6)


def papers(t, count):
    """散落的纸、图纸。"""
    for _ in range(int(count)):
        u, v = t.rng.uniform(-.42, .42) * t.w, t.rng.uniform(-.42, .42) * t.d
        for _ in range(int(t.rng.integers(1, 5))):
            x, z = u + t.rng.normal(0, .35), v + t.rng.normal(0, .35)
            t.panel(x - .105, z - .15, x + .105, z + .15, str(t.rng.choice(["b9b3a2", "a9a28f", "c2bcab", "8f9aa0"])), S.FABRIC, y=.006 + t.rng.uniform(0, .006), yaw=t.rng.uniform(0, 3), vary=.06, edge=False, lift=t.rng.uniform(0, .012, 4))


def raised(t):
    """控制室的活动地板：六十公分一块，掀开几块露出线缆，走熟的地方发亮。"""
    t.under("1d1e1f", -.02)
    for x0, z0, x1, z1, i, j in t.cells(.6, .6, .012):
        dice = t.rng.random()
        if dice < .010 and x1 - x0 > .5 and z1 - z0 > .5:
            t.panel(x0 - .006, z0 - .006, x1 + .006, z1 + .006, "161718", S.RUBBER, y=.002, vary=0, edge=False)
            for k in range(4):
                c = ("4b4f52", "6c5a42", "3a4a55", "70453a")[k]
                t.panel(x0 + .03, z0 + .08 + k * .11, x1 - .03, z0 + .11 + k * .11, c, S.RUBBER, "x", y=.006, yaw=t.rng.normal(0, .06), vary=.1, edge=False)
            continue
        c = "5f6c70" if dice < .06 else str(t.rng.choice(["737f82", "6c787c", "7a8586"]))
        t.panel(x0, z0, x1, z1, c, S.SHEET if dice < .04 else S.TILE, "x" if (i + j) % 2 else "z", vary=.045)
    papers(t, t.area / 30)


def crest(t, road):
    """坝顶：路面有接缝、灌缝和补丁；人行侧是一块块混凝土板，带起重机轨道、电缆沟盖和排水篦子。"""
    long_x = t.w >= t.d
    run, span = (t.w, t.d) if long_x else (t.d, t.w)
    put = lambda a, b, c, d, color, cls, along="x", **k: t.panel(*((a, b, c, d) if long_x else (b, a, d, c)), color, cls, along if long_x else {"x": "z", "z": "x"}[along], **k)
    if road:
        t.under("262524")
        cut = t.lines("x" if long_x else "z", 9.0)
        for i in range(len(cut) - 1):
            for a, b in ((-span / 2, -.02), (-.0, span / 2)) if span > 3 else ((-span / 2, span / 2),):
                put(cut[i] + .008, a, cut[i + 1] - .008, b, str(t.rng.choice(["55524e", "4f4c49", "5a5751"])), S.PLASTER, vary=.03)
        for _ in range(int(run / 9)):                       # 灌缝：黑色沥青顺着裂缝弯弯曲曲走
            x, z, a = t.rng.uniform(-.48, .48) * run, t.rng.uniform(-.4, .4) * span, t.rng.uniform(0, TAU)
            for _ in range(int(t.rng.integers(4, 10))):
                step = t.rng.uniform(.35, .8)
                nx, nz = x + math.cos(a) * step, z + math.sin(a) * step
                if abs(nz) > span / 2 - .08 or abs(nx) > run / 2 - .1:
                    break
                w = t.rng.uniform(.018, .032)
                mx, mz = (x + nx) / 2, (z + nz) / 2
                put(mx - step / 2 - .015, mz - w, mx + step / 2 + .015, mz + w, "292726", S.RUBBER, y=.004, yaw=a if long_x else -a, vary=.1, edge=False)
                x, z, a = nx, nz, a + t.rng.normal(0, .55)
        for _ in range(int(run / 22)):
            w, d = t.rng.uniform(1.2, 3.2), t.rng.uniform(.7, 1.5)
            x, z = t.rng.uniform(-.45, .45) * run, t.rng.uniform(-.5, .5) * (span - d - .4)
            put(x - w / 2, z - d / 2, x + w / 2, z + d / 2, str(t.rng.choice(["3f3d3b", "474441"])), S.PLASTER, y=.003, vary=.04)
        for _ in range(int(run / 30)):
            t.add(kinds.turned([(.36, 0, .6), (.36, .012, .9), (.30, .014, .55), (.28, .014, 1.0)], 14, "4d4b48", S.METAL), *((t.rng.uniform(-.45, .45) * run, t.rng.uniform(-.3, .3) * span)[::1 if long_x else -1]))
        for s in (-1, 1):                                   # 路边积的沙土
            for _ in range(int(run / 1.6)):
                x, r = t.rng.uniform(-.49, .49) * run, t.rng.uniform(.35, 1.3)
                t.blob(*((x, s * (span / 2 - t.rng.uniform(.03, .10)))[::1 if long_x else -1]), r, str(t.rng.choice(["625a4e", "696053", "5d564b"])), S.DIRT, .003, 12, t.rng.uniform(.10, .22), 0, None if long_x else "z")
        return
    t.under("3a3732")
    wide = span > 5
    zs = [-span / 2, -span / 2 + .34, -.15, span / 2 - .62, span / 2] if wide else [-span / 2, span / 2]
    cut = t.lines("x" if long_x else "z", 4.0)
    tones = ("8f8a7f", "8a857a", "959085", "858076")
    for i in range(len(cut) - 1):
        joint = abs((cut[i] + t.grid[0 if long_x else 1]) / 12 - round((cut[i] + t.grid[0 if long_x else 1]) / 12)) < .02
        for a, b in zip(zs[1:-2] if wide else zs[:1], zs[2:-1] if wide else zs[1:]):
            put(cut[i] + (.03 if joint else .008), a + .008, cut[i + 1] - .008, b - .008, str(t.rng.choice(tones)), S.CONCRETE, vary=.045)
    if wide:
        for a, b, step, color, cls, tall in ((zs[0], zs[1], 1.0, "4d4f4f", S.SHEET, 0), (zs[3], zs[4], .5, "837d73", S.CONCRETE, .0)):
            p = -run / 2
            while p < run / 2 - .02:
                q = min(p + step, run / 2)
                c = "5d6163" if cls == S.CONCRETE and t.rng.random() < .05 else color
                put(p + .01, a + .02, q - .01, b - .02, c, S.METAL if c == "5d6163" else cls, "z" if cls == S.SHEET else "x", vary=.10, yaw=t.rng.normal(0, .012) if cls == S.CONCRETE else 0)
                p = q
        for z in (-span * .26, span * .24):                 # 门机轨道
            p = -run / 2
            while p < run / 2 - .02:
                q = min(p + 6.0, run / 2)
                put(p, z - .13, q, z + .13, "3b3733", S.CONCRETE, y=.003, vary=.06, edge=False)
                put(p + .01, z - .035, q - .01, z + .035, "8a857c", S.METAL, y=.004, h=.022, vary=.08)
                p = q
    patches(t, t.area / 48, ("9c968a", "7b766c", "736e65"), S.CONCRETE, .002, (.4, 1.5))
    for _ in range(int(t.area / 9)):                        # 缝里冒的苔和草
        x = float(t.rng.choice(cut)) + t.rng.normal(0, .05)
        z = t.rng.uniform(-.5, .5) * span
        for _ in range(int(t.rng.integers(2, 5))):
            a, b = x + t.rng.normal(0, .06), z + t.rng.normal(0, .30)
            if abs(a) < run / 2 - .1 and abs(b) < span / 2 - .1:
                t.blob(*((a, b)[::1 if long_x else -1]), t.rng.uniform(.03, .10), str(t.rng.choice(["5f6b38", "6d7140", "53602f"])), S.MOSS, .006, 6)


# ---------------------------------------------------------------- 哪块板铺什么
OAK, WALNUT, PINE, RED = ("836a4d", "765d43", "8f7657", "6d563f"), ("5d4735", "694f3b", "523e2f", "71583f"), ("9a835f", "8b7452", "a58e69", "7f6a4c"), ("6f4a3e", "644238", "7a5648", "5c3f35")
ROOF = {                                                    # 坝区房子：屋面 → (做法, 设备)
    "hall": (felt, "turbine turbine turbine outdoor hatch pipes tarp smallcowl smallcowl heap"), "control": (felt, "outdoor outdoor dish aerial hatch smallcowl"), "pump": (felt, "cowl smallcowl"),
    "armory": (asbestos, "smallcowl flue"), "barrack1": (asbestos, "flue smallcowl tarp"), "barrack2": (asbestos, "flue smallcowl"), "tower": (asbestos, "aerial"), "batching": (asbestos, "turbine turbine tarp"), "shed": (asbestos, "smallcowl"),
    "canteen": (seam, "flue flue cowl outdoor"), "clinic": (seam, "tank smallcowl outdoor"), "dorm1": (seam, "tank flue smallcowl dish"), "dorm2": (seam, "tank tank flue aerial"), "relay": (seam, "outdoor dish cowl aerial"),
    "xfmr_room": (seam, "turbine turbine"), "gas": (deck, ""), "toll": (seam, "outdoor aerial"), "cinema": (felt, "outdoor outdoor cowl hatch tarp"), "props": (asbestos, "turbine smallcowl heap"), "stage": (felt, "cowl"),
    "hoist": (felt, "cowl hatch"), "lift_top": (felt, "turbine outdoor"), "booth": (felt, "outdoor aerial"), "tackle": (shingles, "smallcowl"), "ferry_hut": (shingles, "smallcowl")}
SEAM = {"canteen": ("745649", "553f33"), "clinic": ("6b7a76", "5b4738"), "dorm1": ("6f5146", "523c31"), "dorm2": ("5f6c70", "5b4738"), "relay": ("6d7266", "554334"), "xfmr_room": ("6a6961", "5a4433"), "toll": ("7a5648", "573f32")}
FLOOR = {                                                   # 房子 → 地面
    "hall": lambda t: tiles(t, 1.2, ("8a9088", "7f867f", "949890"), S.PAVING, vary=.04, worn=.10), "control": lambda t: tiles(t, .8, ("8c867a", "7d8a86"), check=True, worn=.12), "cinema": lambda t: boards(t, RED),
    "stage": lambda t: boards(t, WALNUT, .22), "dorm1": lambda t: tiles(t, .5, ("978d7c", "7e6153"), check=True, worn=.15), "dorm2": lambda t: tiles(t, .5, ("8f9384", "6f7f76"), check=True, worn=.15),
    "clinic": lambda t: tiles(t, .45, ("a7a598", "7d918b"), check=True, worn=.10), "canteen": lambda t: tiles(t, .5, ("a49a86", "8a5a48"), check=True, worn=.18), "tackle": lambda t: boards(t, OAK, .2), "ferry_hut": lambda t: boards(t, OAK, .2),
    "props": lambda t: boards(t, PINE, .24), "relay": raised, "toll": lambda t: tiles(t, .6, ("8d877a", "837d72")), "booth": lambda t: tiles(t, .6, ("8d877a", "837d72")),
    "s_school": lambda t: boards(t, RED, .15), "s_coop": lambda t: tiles(t, .5, ("9a8f7d", "7d6a58"), check=True, worn=.2), "s_grain": cement, "se_museum": lambda t: tiles(t, 1.2, ("8f887b", "857e72", "989184"), S.PAVING, worn=.08),
    "se_hall": lambda t: tiles(t, 1.2, ("877f74", "7a746b", "918a7d"), S.PAVING, worn=.08), "se_canteen": lambda t: tiles(t, .6, ("a49a86", "84564a"), check=True, worn=.15), "se_dorm": lambda t: tiles(t, .5, ("9a917f", "72837d"), check=True, worn=.15),
    "se_gift": lambda t: boards(t, PINE), "se_sand": lambda t: boards(t, PINE, .22), "se_cable": cement, "se_cart": cement, "e_main": lambda t: tiles(t, 1.0, ("878b89", "7d8281", "91938e"), S.PAVING, worn=.08), "e_dorm": lambda t: boards(t, OAK),
    "e_canteen": lambda t: tiles(t, .5, ("9c988b", "6f8488"), check=True, worn=.15), "w_canteen": lambda t: tiles(t, .5, ("9a8f7d", "7c6650"), check=True, worn=.25), "w_ctrl": lambda t: tiles(t, .6, ("85837a", "7a7a73")), "w_dorm": lambda t: tiles(t, .5, ("968c7a", "7f6d5a"), check=True, worn=.2),
    "sw_mill": lambda t: boards(t, PINE, .30, (2.6, 5.0)), "sw_ranger": lambda t: boards(t, OAK, .2)}
UPPER = {"control": raised, "tower": lambda t: tiles(t, 1.0, ("5f6668", "666c6d"), S.SHEET, vary=.05), "dorm2": lambda t: boards(t, RED)}


def building(path):
    p = path.split("/")
    for i, q in enumerate(p):
        if q == "Buildings" and i + 1 < len(p):
            return p[i + 1], ""
        if q == "片区" and i + 2 < len(p):
            return p[i + 2].split(".")[0], p[i + 1]
    return "", ""


def style(r):
    """这块板要不要重铺；要就返回 (类别, 房子, 片区)。"""
    if r["kind"] or r["model"] or not r["path"].endswith(".box") or r["semantic"] not in ("roof", "upper", "floor", "structure"):
        return None
    a = r["matrix"][:3, :3]
    size = np.linalg.norm(a, axis=0) * (np.asarray(r["high"]) - np.asarray(r["low"]))
    up = a[:, 1] / np.linalg.norm(a[:, 1])
    if ".platform" in r["path"] and size[1] < .03 and .5 < size[0] * size[2] < 1.4:
        return "drop", "", ""
    if up[1] < .97 or not .05 < size[1] < .6 or min(size[0], size[2]) < .6 or size[0] * size[2] < 4:
        return None
    name, zone = building(r["path"])
    where = r["path"].split("/")
    big = size[0] * size[2] > 26 and min(size[0], size[2]) > 3.5
    if "GravityDam" in where[1:2] or "Gallery.cutaway" in r["path"]:
        code = np.asarray(r["color"])[:3]
        return ("crest", "road" if code.mean() < .2 else "walk", "") if r["matrix"][1, 3] > 9.5 and max(size[0], size[2]) > 1.7 else None
    if r["path"].endswith("Plant/Plant.box"):
        return ("deck", "plant", "") if size[1] < .12 and size[0] * size[2] > 30 and r["matrix"][1, 3] > 5.5 else None
    if ".platform" in r["path"] and r["semantic"] == "roof":
        # 西街能走的屋顶：底板重铺，原来那层色块砖不要了
        return ("terrace", name, zone) if size[0] * size[2] > 60 else None
    if r["semantic"] == "roof":
        if not zone:
            return ("roof", name, "") if name in ROOF and size[1] < .2 and size[0] * size[2] > 9 and min(size[0], size[2]) > 1.8 else None
        return ("roof", name, zone) if big and .15 < size[1] < .25 and ".platform" not in r["path"] and r["matrix"][1, 3] > 8 and size[0] * size[2] > 30 else None
    if r["semantic"] == "floor":
        return ("floor", name, zone) if big and r["matrix"][0, 3] < 500 and (zone and ".hall" in r["path"] or not zone and ".floor" in r["path"]) else None
    if r["semantic"] == "upper" and not zone:
        return ("upper", name, "") if name in UPPER else None
    return None


def survey(pack_, todo):
    """给每块屋面补两样：屋面上已有的东西占了哪些位置，四条边哪条接着另一块。"""
    rows = [k for k, j in enumerate(todo) if j[0] == "cover" and j[1][0] == "roof"]
    tops = {k: Top(*todo[k][2:3], *todo[k][3], 0) for k in rows}
    found = {k: [np.zeros((0, 2))] for k in rows}
    bary = np.array([(1, 0, 0), (0, 1, 0), (0, 0, 1), (.5, .5, 0), (0, .5, .5), (.5, 0, .5), (.34, .33, .33), (.6, .2, .2), (.2, .6, .2), (.2, .2, .6)])
    reach = {k: math.hypot(t.w, t.d) / 2 for k, t in tops.items()}
    for r in pack_.rows:
        q = pack_.meshes[r["mesh"]]
        v = np.asarray(pack_.v["pos"][q["v0"]:q["v1"]], "f8") @ r["matrix"][:3, :3].T + r["matrix"][:3, 3]
        if not len(v):
            continue
        low, high = v.min(0), v.max(0)
        hit = [k for k in rows if (np.abs(np.clip(tops[k].o, low, high) - tops[k].o)[[0, 2]] < reach[k]).all() and high[1] > tops[k].o[1] and low[1] < tops[k].o[1] + 3]
        if not hit:
            continue
        p = v[np.asarray(pack_.t[q["t0"]:q["t1"]]).astype("i8") - q["v0"]]
        for k in hit:
            t = tops[k]
            local = (p - t.o) @ t.turn
            a, b = local.min(1), local.max(1)
            ok = (b[:, 0] > -t.w / 2) & (a[:, 0] < t.w / 2) & (b[:, 2] > -t.d / 2) & (a[:, 2] < t.d / 2) & (b[:, 1] > .05) & (a[:, 1] < 2.5)
            if ok.any():
                s = np.einsum("bk,tkc->tbc", bary, local[ok]).reshape(-1, 3)
                s = s[(s[:, 1] > .04) & (s[:, 1] < 2.5) & (np.abs(s[:, 0]) < t.w / 2 + .1) & (np.abs(s[:, 2]) < t.d / 2 + .1)]
                found[k].append(np.unique(np.round(s[:, [0, 2]] * 8) / 8, axis=0))
    for k in rows:
        t, inner = tops[k], []
        for x, z in ((-t.w / 2 - .15, 0), (t.w / 2 + .15, 0), (0, -t.d / 2 - .15), (0, t.d / 2 + .15)):
            p = t.o + t.turn @ np.array([x, 0, z])
            q = [(o.turn.T @ (p - o.o), o) for j, o in tops.items() if j != k and todo[j][1] == todo[k][1]]
            inner.append(any(abs(a[0]) < o.w / 2 + .05 and abs(a[2]) < o.d / 2 + .05 and abs(a[1]) < .8 for a, o in q))
        todo[k] = todo[k][:4] + (np.unique(np.concatenate(found[k]), axis=0), tuple(inner))
    return todo


def top_of(job):
    _, what, m, box_, busy, inner = job
    seed = int(abs(m[0, 3] * 131.7 + m[2, 3] * 71.3 + m[1, 3] * 17.9)) % (1 << 31)
    return Top(m, *box_, seed, busy, inner)


def lay_top(t, what):
    """铺一块板。"""
    sort, name, zone = what
    if sort == "crest":
        crest(t, name == "road")
    elif sort == "deck":
        deck(t)
    elif sort == "terrace":
        terrace(t)
    elif sort == "upper":
        UPPER[name](t)
    elif sort == "floor":
        FLOOR.get(name, (lambda q: boards(q, {"S": OAK, "SE": PINE, "SW": OAK}.get(zone, OAK))) if zone in ("S", "SE", "SW") else (lambda q: tiles(q, .8, ("868a87", "7c807d"))) if zone == "E" else cement)(t)
    elif not zone:
        make, wish = ROOF[name]
        if make is seam:
            seam(t, *SEAM.get(name, ()))
        else:
            make(t)
        gear(t, wish)
    else:
        make = {"E": membrane, "SE": gravel, "W": felt, "SW": felt, "S": felt}[zone]
        make(t)
        gear(t, {"E": "outdoor outdoor dish aerial hatch smallcowl cowl pipes", "SE": "outdoor outdoor glazing hatch cowl smallcowl pipes turbine outdoor", "W": "turbine cowl smallcowl hatch flue tarp"}.get(zone, "cowl smallcowl flue"))


def gear(t, wish):
    wish = wish.split()
    if "pipes" in wish and t.area > 60:
        pipes(t)
    furnish(t, [w for w in wish if w != "pipes"], max(2, int(t.area / 13)))


def build(job):
    """→ 这块板的新三角（出击包的顶点格式）；底面和四边一并补上。"""
    t = top_of(job)
    lay_top(t, job[1])
    # 板的四边和底：照原尺寸
    c = np.array([(-t.w / 2, -t.d / 2), (-t.w / 2, t.d / 2), (t.w / 2, t.d / 2), (t.w / 2, -t.d / 2)])
    color = {"crest": "85807a", "roof": "6f6a62", "deck": "6b6a64"}.get(job[1][0], "6a6258")
    tint = np.tile(np.asarray(linear(color)), (4, 1))
    for i in range(4):
        j = (i + 1) % 4
        q = np.array([(c[i, 0], 0, c[i, 1]), (c[i, 0], -t.t, c[i, 1]), (c[j, 0], -t.t, c[j, 1]), (c[j, 0], 0, c[j, 1])])
        n = np.cross(q[1] - q[0], q[2] - q[0])
        t.quads.append((q, n / np.linalg.norm(n), tint * np.array([1, .75, .75, 1])[:, None], S.CONCRETE, np.array([1.0, 0]) if i % 2 else np.array([0, 1.0]), 5, np.full((4, 2), .5, "f4")))
    q = np.array([(x, -t.t, z) for x, z in c[::-1]])
    t.quads.append((q, np.array([0, -1.0, 0]), tint * .6, S.CONCRETE, np.array([1.0, 0]), 5, np.full((4, 2), .5, "f4")))
    return t.faces()
