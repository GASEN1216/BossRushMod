"""运行时摆的小件：白鸽、航路图架、五种采集物、灶火、风晶灯、头目立的两种桩、桥口大牌、见闻点小牌、纪念物木桩、剧情木栅。

这些原来是运行时拿方块和圆球拼的。这里做成真网格，out/mesh/kit_<件>__<材质>.bytes，进预制体里一个不激活的 Kit 节点，
运行时按名字克隆（SkyIslandPointProps / SkyIslandGates）。坐标是件自己的：原点在脚下正中，牌面类原点在牌心、正面朝 -Z。
外形不超出原来登记的占地（tools/sky_island_runtime_placements.py 的 PROP_FOOTPRINT）。
材质：wood 木面、plant 叶簇、stuff 哑光（色调在顶点）、metal 铜、gem 晶体、paper 海图、fire 火苗、ghost 倒影、flow 流光；
三种搜刮箱（loot.py，由这里一起出）另用 cloth 布、fruit 光面、paint 漆木。
"""
import json
import sys
from pathlib import Path

import cv2
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import plants  # noqa: E402
from carpentry import Pile, plank, rope, seed, sweep  # noqa: E402
from geo import unit  # noqa: E402
from terrain import boulder  # noqa: E402

X, Y, Z = np.eye(3)
CHART_AT, CHART_LEAN = 1.02, 42.0        # 图板中心高、后仰角，与 SkyIslandPointProps.ChartStand 同一组数
WOOD = {"dark": (.62, .52, .44), "oak": (1.10, .95, .78), "light": (1.42, 1.30, 1.12), "bleached": (1.80, 1.70, 1.52)}


# ---------------------------------------------------------------- 造形
def skin(f, low, high, cell):
    """隐式曲面变网格（surface nets）：f((n, 3)) 给到表面的距离，里面为负。返回位置、法线、三角。"""
    low, high = np.asarray(low, float), np.asarray(high, float)
    n = np.ceil((high - low) / cell).astype(int) + 1
    grid = np.stack(np.meshgrid(*(low[k] + np.arange(n[k]) * cell for k in range(3)), indexing="ij"), -1)
    inside = f(grid.reshape(-1, 3)).reshape(n) < 0
    corner = np.stack([inside[i:n[0] - 1 + i, j:n[1] - 1 + j, k:n[2] - 1 + k] for i in (0, 1) for j in (0, 1) for k in (0, 1)], -1)
    live = corner.any(-1) & ~corner.all(-1)
    index = np.full(live.shape, -1)
    index[live] = np.arange(live.sum())
    slope = lambda p: np.stack([(f(p + e) - f(p - e)) for e in np.eye(3) * cell * .4], -1)
    v = low + (np.argwhere(live) + .5) * cell
    for _ in range(5):
        v = v - unit(slope(v)) * np.clip(f(v), -cell * .5, cell * .5)[:, None]
    tris = []
    for a in range(3):
        b, c = (a + 1) % 3, (a + 2) % 3
        first, second = [slice(None)] * 3, [slice(None)] * 3
        first[a], second[a] = slice(0, -1), slice(1, None)
        here, there = inside[tuple(first)], inside[tuple(second)]
        at = np.argwhere(here != there)
        ok = (at[:, b] > 0) & (at[:, c] > 0) & (at[:, b] < n[b] - 1) & (at[:, c] < n[c] - 1)
        at = at[ok]
        quad = []
        for db, dc in ((0, 0), (-1, 0), (-1, -1), (0, -1)):
            q = at.copy()
            q[:, b] += db
            q[:, c] += dc
            quad.append(index[q[:, 0], q[:, 1], q[:, 2]])
        quad = np.stack(quad, -1)
        out = here[at[:, 0], at[:, 1], at[:, 2]]
        quad[~out] = quad[~out][:, ::-1]
        tris.append(np.concatenate([quad[:, [0, 1, 2]], quad[:, [0, 2, 3]]]))
    t = np.concatenate(tris)
    normal = unit(slope(v))
    face = np.cross(v[t[:, 1]] - v[t[:, 0]], v[t[:, 2]] - v[t[:, 0]])
    if (face * normal[t].mean(1)).sum() < 0:
        t = t[:, ::-1]
    return v, normal, t


def ball(p, c, r, turn=None):
    """椭球的近似距离；turn 是局部到世界的旋转。"""
    q = p - np.asarray(c, float)
    q = q if turn is None else q @ turn
    r = np.asarray(r, float)
    k = np.linalg.norm(q / r, axis=1)
    g = np.linalg.norm(q / r ** 2, axis=1)
    return k * (k - 1) / np.maximum(g, 1e-6)


def limb(p, a, b, ra, rb):
    """两头粗细不同的胶囊。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    t = np.clip((p - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
    return np.linalg.norm(p - a - t[:, None] * (b - a), axis=1) - (ra + (rb - ra) * t)


def blend(a, b, k):
    h = np.clip(.5 + .5 * (b - a) / k, 0, 1)
    return b * (1 - h) + a * h - k * h * (1 - h)


def turned(x=0, y=0, z=0):
    x, y, z = np.radians([x, y, z])
    rx = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    ry = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    rz = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return ry @ rx @ rz


class Kit:
    """一件东西：按材质攒网格。"""

    made = []

    def __init__(self, name):
        self.name, self.parts = name, {}
        self.rng = np.random.default_rng(seed("kit", name))
        self.pile = Pile("kit")
        self.bag = plants.Bag("A")
        self.bag.ground, self.bag.rng = 0.0, self.rng

    def add(self, material, p, n, t, color, ao=1.0, glow=0.0, uv=None):
        p = np.asarray(p, float)
        c = np.concatenate([np.clip(np.broadcast_to(np.asarray(color, float), (len(p), 3)) / 2, 0, 1), np.full((len(p), 1), glow)], 1)
        self.parts.setdefault(material, []).append((geo.pack(p, n, c, np.zeros((len(p), 2)) if uv is None else uv, ao), np.asarray(t)))

    def flat(self, material, p, t, color, ao=1.0, glow=0.0):
        """棱角分明的件：每个三角自己的法线。"""
        q = np.asarray(p, float)[np.asarray(t)]
        n = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
        color = np.asarray(color, float)
        color = color if color.ndim == 1 else np.repeat(color, 3, 0)
        ao = np.repeat(ao, 3) if np.ndim(ao) else ao
        self.add(material, q.reshape(-1, 3), np.repeat(n, 3, 0), np.arange(len(q) * 3).reshape(-1, 3), color, ao, glow)

    def save(self):
        if self.pile.rows:
            self.parts["wood"] = [geo.merge([(v, t) for v, t, _ in self.pile.rows])]
        if self.bag.cards:
            at, p, n, c, t, shade = (np.concatenate(k) for k in zip(*self.bag.cards))
            pick = np.argsort(p[:, :, 1].mean(1))[::-1]
            base = np.arange(len(pick))[:, None] * 4
            v = geo.pack(p[pick].reshape(-1, 3), n[pick].reshape(-1, 3), c[pick].reshape(-1, 4), t[pick].reshape(-1, 2), shade[pick].reshape(-1))
            self.parts["plant"] = [(v, np.concatenate([base + [0, 2, 1], base + [0, 3, 2]], 1).reshape(-1, 3))]
        total = 0
        for material, chunks in self.parts.items():
            v, t = geo.merge(chunks)
            total += geo.save("kit_%s__%s" % (self.name, material), v, [t])[1]
        reach = max(np.abs(np.concatenate([v["p"] for v, _ in chunk])[:, [0, 2]]).max() for chunk in self.parts.values())
        Kit.made.append((self.name, sorted(self.parts), total, round(float(reach), 2)))


def stone(kit, at, size, color, moss=.35, material="stuff"):
    """一块石头：朝上的面带苔色，底边发暗。"""
    p, t = boulder(kit.rng, size)
    p = p + np.asarray(at, float)
    q = p[t]
    n = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
    shade = np.exp(kit.rng.normal(0, .10, len(t)))[:, None] * np.asarray(color)
    green = np.clip((n[:, 1] - .45) * 2.2, 0, 1)[:, None] * moss
    low = np.clip((q[..., 1].mean(1) - p[:, 1].min()) / max(size * .5, .01), 0, 1)
    kit.flat(material, p, t, shade * (1 - green) + np.array((.42, .52, .16)) * green, .55 + .45 * low)


# ---------------------------------------------------------------- 白鸽
def pigeon():
    """蹲着的白鸽：胸高尾低，翅尖搭在尾上，颈上一圈虹彩，背上绑一卷信。朝 +Z。"""
    k = Kit("pigeon")
    back = turned(x=-16)
    wing = {s: turned(x=-9, y=s * 7, z=s * 16) for s in (-1, 1)}

    def body(p):
        d = ball(p, (0, .265, -.01), (.130, .128, .225), back)
        d = blend(d, limb(p, (0, .32, .12), (0, .455, .185), .088, .056), .06)
        d = blend(d, ball(p, (0, .492, .205), (.056, .055, .066)), .025)
        d = blend(d, limb(p, (0, .235, -.17), (0, .215, -.27), .062, .040), .05)
        for s in (-1, 1):
            d = blend(d, ball(p, (s * .108, .287, -.055), (.036, .088, .205), wing[s]), .018)
        return d

    p, n, t = skin(body, (-.22, .08, -.42), (.22, .60, .32), .0165)
    color = np.tile((1.72, 1.70, 1.66), (len(p), 1))
    side = np.abs(p[:, 0])
    on = (side > .095) & (p[:, 2] < .10) & (p[:, 1] > .19)                                          # 翅：浅灰，两道深斑
    color[on] = (1.36, 1.38, 1.44)
    for z in (-.115, -.185):
        color[on & (np.abs(p[:, 2] - z + (p[:, 1] - .28) * .35) < .017)] = (.52, .54, .60)
    neck = np.clip(1 - np.abs(p[:, 1] - .405) / .045, 0, 1) * np.clip((p[:, 2] - .08) / .05, 0, 1)
    sheen = np.where((p[:, 0] * 9 + p[:, 1] * 14) % 1 < .5, 1, 0)[:, None] * np.array((.62, 1.05, .88)) + np.where((p[:, 0] * 9 + p[:, 1] * 14) % 1 < .5, 0, 1)[:, None] * np.array((1.02, .74, 1.02))
    color = color * (1 - neck[:, None] * .75) + sheen * neck[:, None] * .75
    k.add("stuff", p, n, t, color, np.clip(.62 + (p[:, 1] - .12) * 2.2, .5, 1))
    # 尾羽：七片略错开的长羽
    for i in range(7):
        a = np.radians((i - 3) * 6.5)
        d = np.array([np.sin(a), -.10, -np.cos(a)])
        w = np.array([np.cos(a), 0, np.sin(a)])
        root = np.array([0, .235 + .004 * (3 - abs(i - 3)), -.20])
        q = np.stack([root - w * .016, root + w * .016, root + d * .17 + w * .026, root + d * .205, root + d * .17 - w * .026])
        k.add("stuff", q, np.tile(Y, (5, 1)), [(0, 2, 1), (0, 4, 2), (4, 3, 2)], np.array([(1.55, 1.56, 1.60)] * 2 + [(1.30, 1.32, 1.38), (.70, .72, .78), (1.30, 1.32, 1.38)]), .9)
    # 喙、眼、脚
    tip = np.array([[-.013, .492, .262], [.013, .492, .262], [0, .506, .260], [0, .480, .262], [0, .484, .302]])
    k.flat("stuff", tip, [(0, 4, 2), (2, 4, 1), (1, 4, 3), (3, 4, 0)], (1.25, .62, .46))
    for s in (-1, 1):
        q, m, r = skin(lambda p, s=s: ball(p, (s * .046, .503, .228), (.013, .013, .013)), (s * .046 - .03, .47, .20), (s * .046 + .03, .54, .26), .009)
        k.add("stuff", q, m, r, (.10, .06, .05))
        for a, b in (((s * .05, .165, .01), (s * .055, .012, .03)), ((s * .055, .012, .03), (s * .055, .010, .095)), ((s * .055, .012, .03), (s * .092, .010, .075)), ((s * .055, .012, .03), (s * .018, .010, .078))):
            limbs(k, a, b, .0095, .0065, (1.30, .52, .44))
    # 信：一卷纸，红绳扎腰
    roll(k, (-.085, .418, -.075), (.085, .418, -.075), .027, (1.62, 1.50, 1.22))
    limbs(k, (-.008, .418, -.075), (.008, .418, -.075), .031, .031, (1.30, .22, .18))
    k.save()


def limbs(k, a, b, ra, rb, color, sides=7, material="stuff"):
    """一截细杆。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = unit(b - a)
    s = unit(np.cross(d, X if abs(d[0]) < .8 else Y))
    u = np.cross(d, s)
    ang = np.arange(sides) / sides * 2 * np.pi
    out = np.cos(ang)[:, None] * s + np.sin(ang)[:, None] * u
    p = np.concatenate([a + out * ra, b + out * rb, [a, b]])
    n = np.concatenate([out, out, [-d, d]])
    i = np.arange(sides)
    j = (i + 1) % sides
    t = np.concatenate([np.stack([i, j, i + sides], -1), np.stack([j, j + sides, i + sides], -1), np.stack([np.full(sides, 2 * sides), j, i], -1), np.stack([np.full(sides, 2 * sides + 1), i + sides, j + sides], -1)])
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ out[0] < 0:
        t = t[:, ::-1]
    k.add(material, p, n, t, color)


def roll(k, a, b, r, color):
    """纸卷：两头看得见一圈圈的边。"""
    a, b = np.asarray(a, float), np.asarray(b, float)
    limbs(k, a, b, r, r, color, 12)
    d = unit(b - a)
    for end, face in ((a, -d), (b, d)):
        limbs(k, end, end + face * .003, r * .70, r * .70, np.array(color) * .62, 10)
        limbs(k, end, end + face * .005, r * .40, r * .40, np.array(color) * .95, 10)


# ---------------------------------------------------------------- 航路图架
def chart():
    """三脚图架，图板像斜面桌一样搁在三条腿顶上；图板是另一件（运行时放在 (0, CHART_AT, 0)、往后仰 CHART_LEAN 度）。"""
    k = Kit("chart_legs")
    lean = np.radians(CHART_LEAN)
    along, out = np.array([0, np.cos(lean), np.sin(lean)]), np.array([0, np.sin(lean), -np.cos(lean)])
    under = lambda x, s: np.array([0, CHART_AT, 0]) + X * x + along * s - out * .062      # 板背后 s 处，留出腿的半径
    for s in (-1, 1):
        sweep(k.pile, [(s * .47, 0, -.26), tuple(under(s * .37, -.20))], (.044, .036), "Sky_WoodDark", "chart%d" % s, 7, bow=.006, tint=np.array(WOOD["dark"]) * 1.15)
    sweep(k.pile, [(0, 0, .50), tuple(under(0, .24))], (.042, .034), "Sky_WoodDark", "chart rear", 7, tint=np.array(WOOD["dark"]))
    plank(k.pile, np.array([0, .42, -.18]), X, Z, Y, (.88, .055, .045), "Sky_Wood", "chart tie", tint=np.array(WOOD["oak"]))
    for s in (-1, 1):
        rope(k.pile, np.array([s * .42, .43, -.18]), Y, .042, "chart rope%d" % s)
    k.save()
    k = Kit("chart_board")
    for i in range(3):                                    # 三条木板拼的背板
        plank(k.pile, np.array([0, (i - 1) * .236, .004]), X, Y, -Z, (1.02, .232, .030), "Sky_Wood", "chart board%d" % i, tint=np.array(WOOD["oak"]) * (.92, 1.0, .96)[i])
    for s in (-1, 1):
        plank(k.pile, np.array([s * .52, 0, -.004]), Y, X, -Z, (.80, .050, .056), "Sky_WoodDark", "chart side%d" % s, tint=np.array(WOOD["dark"]))
    plank(k.pile, np.array([0, .382, -.004]), X, Y, -Z, (1.13, .046, .060), "Sky_WoodDark", "chart top", tint=np.array(WOOD["dark"]))
    plank(k.pile, np.array([0, -.386, -.018]), X, Y, -Z, (1.13, .040, .090), "Sky_WoodDark", "chart shelf", tint=np.array(WOOD["dark"]))
    # 图纸：四角略翘，贴图在 chart.png
    u, v = np.meshgrid(np.linspace(0, 1, 13), np.linspace(0, 1, 9))
    lift = (np.abs(u - .5) * 2) ** 6 * (np.abs(v - .5) * 2) ** 3 * .035 + .0035 * np.sin(u * 9 + v * 4)
    p = np.stack([(u - .5) * .94, (v - .5) * .665, -.0165 - np.maximum(lift, 0)], -1).reshape(-1, 3)
    i = (np.arange(8)[:, None] * 13 + np.arange(12)[None]).reshape(-1)
    t = np.concatenate([np.stack([i, i + 13, i + 1], -1), np.stack([i + 1, i + 13, i + 14], -1)])
    k.add("paper", p, np.tile(-Z, (len(p), 1)), t, (1, 1, 1), 1.0, 0, np.stack([u, v], -1).reshape(-1, 2))
    for a, b in ((-.43, .29), (.43, .29), (-.43, -.29), (.43, -.29)):
        q, m, r = skin(lambda p: ball(p, (a, b, -.030), (.017, .017, .012)), (a - .03, b - .03, -.05), (a + .03, b + .03, -.01), .008)
        k.add("metal", q, m, r, (1.55, 1.02, .42))
    k.save()


def chart_picture():
    """架上那张海图：十二座岛的真轮廓、索桥、岚气等高线、罗盘。程序画的，和 M 图同一份几何。"""
    w, h = 1024, 724
    rng = np.random.default_rng(seed("chart picture"))
    grain = cv2.resize(rng.normal(0, 1, (h // 4, w // 4)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)
    blot = cv2.GaussianBlur(cv2.resize(rng.normal(0, 1, (12, 17)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC), (0, 0), 14)
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    edge = np.minimum(np.minimum(x, w - x), np.minimum(y, h - y))
    paper = np.array((236, 219, 178), np.float32)[None, None] * (1 + grain * .018 + blot * .045)[..., None]
    paper *= (1 - .34 * np.exp(-edge / 26) - .05 * np.exp(-np.abs(x - w * .335) / 3) - .05 * np.exp(-np.abs(x - w * .665) / 3) - .04 * np.exp(-np.abs(y - h * .5) / 3))[..., None]
    ink, wash = np.zeros((h, w), np.float32), np.zeros((h, w), np.float32)
    scale = 1.36
    at = lambda q: np.stack([w * .5 + (np.asarray(q, float)[..., 0] - 6) * scale, h * .5 - (np.asarray(q, float)[..., -1] - 6) * scale], -1)
    shift = 4
    fix = lambda q: np.round(at(q) * (1 << shift)).astype(np.int32)
    lay = json.loads((geo.ROOT / "ArtSource/SkyIsland/layout.json").read_text(encoding="utf-8"))
    for bridge in lay["bridges"]:
        mid = np.array(bridge["crossSections"], float).mean(1)
        run = np.r_[0, np.cumsum(np.linalg.norm(np.diff(mid, axis=0), axis=1))]
        for a in np.arange(0, run[-1], 11.0):                       # 桥画成断续的线
            q = np.stack([np.interp((a, min(a + 6.5, run[-1])), run, mid[:, k]) for k in range(3)], -1)
            cv2.line(ink, tuple(fix(q[0])), tuple(fix(q[1])), .85, 2, cv2.LINE_AA, shift)
    for island in lay["islands"]:
        rim = np.insert(np.array(island["outline"], float), 1, 0, 1)
        cv2.fillPoly(wash, [fix(rim)], 1.0, cv2.LINE_AA, shift)
        centre = rim.mean(0)
        for grow, dark, thick in ((1.0, 1.0, 3), (1.10, .34, 1), (1.20, .20, 1)):
            cv2.polylines(ink, [fix(centre + (rim - centre) * grow)], True, dark, thick, cv2.LINE_AA, shift)
    # 岛上的草皴
    for sid, (cx, _, cz, sw, sd) in geo.ISLANDS.items():
        for _ in range(int(sw * sd / 420)):
            q = np.array([cx + rng.uniform(-.38, .38) * sw, 0, cz + rng.uniform(-.36, .36) * sd])
            for j in (-1, 0, 1):
                cv2.line(ink, tuple(fix(q + [j * 1.8, 0, 0])), tuple(fix(q + [j * 2.6, 0, 4.2])), .42, 1, cv2.LINE_AA, shift)
    # 罗盘
    c, r = np.array([w * .885, h * .80]), 58
    for i in range(16):
        a = i * np.pi / 8
        d = np.array([np.sin(a), -np.cos(a)])
        cv2.line(ink, tuple(np.int32((c + d * r * .16) * 16)), tuple(np.int32((c + d * r * (1 if i % 4 == 0 else .62 if i % 2 == 0 else .40)) * 16)), .9, 2 if i % 4 == 0 else 1, cv2.LINE_AA, shift)
    for q in (r * .30, r * .72):
        cv2.circle(ink, tuple(np.int32(c * 16)), int(q * 16), .8, 1, cv2.LINE_AA, shift)
    ink = np.clip(ink * (1 + grain * .20), 0, 1)
    teal, sepia = np.array((122, 158, 140), np.float32), np.array((58, 44, 34), np.float32)
    out = paper * (1 - .42 * wash[..., None]) + teal * (paper / 236) * .42 * wash[..., None]
    out = out * (1 - ink[..., None] * .86) + sepia * ink[..., None] * .86
    # 朱线：从码头出发的一圈航线
    route = [geo.ISLANDS[s][0::2][:2] for s in ("A", "B", "E", "H")]
    red = np.zeros((h, w), np.float32)
    line = np.array([(q[0], 0, q[1]) for q in route], float)
    cv2.polylines(red, [fix(line)], False, 1.0, 3, cv2.LINE_AA, shift)
    for q in line:
        cv2.circle(red, tuple(fix(q)), 6 * 16, 1.0, -1, cv2.LINE_AA, shift)
    out = out * (1 - red[..., None] * .80) + np.array((168, 52, 38), np.float32) * red[..., None] * .80
    cv2.imwrite(str(geo.OUT / "chart.png"), cv2.cvtColor(np.clip(out, 0, 255).astype(np.uint8), cv2.COLOR_RGB2BGR))


# ---------------------------------------------------------------- 采集物
def grass():
    """青穗草丛：一丛齐腰的青穗，外圈矮草，比旁边的草高、亮。"""
    k = Kit("grass")
    n = 26
    a = np.arange(n) * 2.39996
    r = .34 * np.sqrt((np.arange(n) + .5) / n)
    at = np.stack([np.cos(a) * r, np.zeros(n), np.sin(a) * r], -1)
    right, up, normal = plants.stand(k.rng, n, .30, .42)
    s = k.rng.uniform(.84, 1.16, (n, 1))
    k.bag.card(at, right * .52 * s, up * .98 * s, ("wheat0", "wheat1"), normal, "barley", np.clip(1.05 - r * .5, .7, 1), .9)
    ring = np.stack([np.cos(a), np.zeros(n), np.sin(a)], -1)[::2] * k.rng.uniform(.26, .42, (13, 1))
    plants.clumps(k.bag, ring, .34, .52, "fern")
    plants.flowers(k.bag, ring[::3] * .8, "five", "blue", .9)
    k.save()


def driftwood():
    """搁浅的浮木：被云风刷白的弯木，断枝、裂口，缝里长了草。"""
    k = Kit("driftwood")
    pale = np.array(WOOD["bleached"])
    sweep(k.pile, [(-.70, .13, -.03), (-.35, .155, .05), (.05, .150, .03), (.42, .135, -.06), (.68, .115, -.02)], (.150, .158, .140, .118, .080), "Sky_WoodLight", "drift trunk", 11, tint=pale)
    sweep(k.pile, [(.10, .20, .05), (.24, .37, .16), (.31, .52, .20)], (.062, .044, .022), "Sky_WoodLight", "drift arm", 7, tint=pale * 1.04)
    sweep(k.pile, [(.24, .36, .155), (.36, .40, .26)], (.030, .012), "Sky_WoodLight", "drift twig", 6, tint=pale)
    sweep(k.pile, [(-.36, .22, .03), (-.42, .34, -.06)], (.052, .034), "Sky_WoodLight", "drift stub", 7, tint=pale * .94)
    sweep(k.pile, [(-.22, .065, .30), (.20, .070, .36), (.50, .060, .30)], (.052, .058, .034), "Sky_WoodLight", "drift second", 8, tint=pale * .86)
    q = np.array([(-.55, 0, .20), (-.12, 0, .22), (.46, 0, .12), (.30, 0, -.22), (-.40, 0, -.22)])
    plants.clumps(k.bag, q, .22, .38, "sedge")
    e = plants.ring_of(k.rng, 5)
    top = np.array([(-.50, .285, .02), (-.18, .300, .04), (.12, .285, .03), (.36, .250, -.03), (-.36, .295, .05)])
    k.bag.card(top, e * .34, np.cross(e, Y) * .30, "moss", Y, "moss", .95, 0, foot=.5)
    k.save()


def moss():
    """云苔：石头上一垫一垫鼓起来的苔，浅得发白，开着米粒大的花。"""
    k = Kit("moss")
    for at, size in (((.02, .02, .02), .34), ((-.30, .0, .20), .16), ((.33, .0, -.16), .15)):
        stone(k, at, size, (.50, .47, .42), .7)
    pads = [((0, .15, 0), (.33, .13, .28)), ((.24, .09, .19), (.20, .10, .18)), ((-.25, .08, -.15), (.18, .09, .17)), ((-.13, .19, .11), (.19, .10, .17)), ((.17, .17, -.13), (.17, .10, .15))]

    def pad(p):
        d = np.full(len(p), 9.0)
        for c, r in pads:
            d = blend(d, ball(p, c, r), .028)
        return d

    p, n, t = skin(pad, (-.52, -.03, -.45), (.52, .36, .48), .030)
    keep = p[t][..., 1].max(1) > .0
    k.add("stuff", p, n, t[keep], np.array((.34, .50, .20)) * (.72 + .5 * np.clip(n[:, 1:2], 0, 1)), np.clip(.50 + p[:, 1] * 2.2, .4, 1))
    pick = np.nonzero((n[:, 1] > .15) & (p[:, 1] > .05))[0]
    pick = k.rng.choice(pick, min(150, len(pick)), replace=False)
    d = n[pick]
    e = unit(np.cross(d, k.rng.normal(0, 1, d.shape)))
    s = k.rng.uniform(.10, .19, (len(pick), 1))
    k.bag.card(p[pick] + d * .018, e * s, np.cross(d, e) * s, "clover", unit(d + Y * .4), "moss", np.clip(.62 + p[pick, 1] * 1.6, .5, 1), .05, foot=.5)
    q = p[pick[::9]]
    plants.flowers(k.bag, q, "five", "daisy", .55)
    k.save()


def split(p, t, times):
    """每个三角一分为四，折面不变。"""
    for _ in range(times):
        q = p[t]
        m = (q + np.roll(q, -1, 1)) / 2
        p = np.concatenate([q, m], 1).reshape(-1, 3)
        i = np.arange(len(q))[:, None] * 6
        t = np.concatenate([i + [0, 3, 5], i + [3, 1, 4], i + [5, 4, 2], i + [3, 4, 5]])
    return p, t


def seam(k, p, t, m, off, wide, drift):
    """石头上的一道铜脉：平面切过石头，每个折面上留一截；中间起一条棱，两边是铜绿和水渍。"""
    q = p[t]
    f = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
    d = q @ m - off
    ends, face = [], []
    for i in np.nonzero((d.max(1) > 0) & (d.min(1) < 0) & (f[:, 1] > -.35))[0]:
        hit = [q[i, a] + (q[i, b] - q[i, a]) * d[i, a] / (d[i, a] - d[i, b]) for a, b in ((0, 1), (1, 2), (2, 0)) if d[i, a] * d[i, b] < 0]
        if len(hit) == 2 and np.linalg.norm(hit[1] - hit[0]) > .004:
            ends.append(hit)
            face.append(f[i])
    if not ends:
        return
    e, f = np.array(ends), np.array(face)
    side = unit(np.cross(f, e[:, 1] - e[:, 0]))[:, None]
    swell = lambda add: (wide * np.clip(.70 + drift.at(e[..., 0] * 13 + e[..., 1] * 8, e[..., 2] * 13 + off * 9) * 1.1, .10, 1.7) + add)[..., None]

    def ribbon(material, half, lift, ridge, color):
        left, right, mid = e - side * half + f[:, None] * lift, e + side * half + f[:, None] * lift, e + f[:, None] * (lift + ridge)
        v = np.stack([left[:, 0], left[:, 1], mid[:, 0], mid[:, 1], right[:, 0], right[:, 1]], 1)
        w = np.array([(0, 2, 1), (1, 2, 3), (2, 4, 3), (3, 4, 5)])
        n = np.cross(v[:, w[:, 1]] - v[:, w[:, 0]], v[:, w[:, 2]] - v[:, w[:, 0]])
        flip = (n * f[:, None]).sum(-1).sum(1) < 0
        tri = (np.where(flip[:, None, None], w[None, :, ::-1], w[None]) + np.arange(len(v))[:, None, None] * 6).reshape(-1, 3)
        tone = np.repeat(np.exp(k.rng.normal(0, .12, (len(v), 1))), 4, 0)
        k.flat(material, v.reshape(-1, 3), tri, np.array(color) * tone, .95)

    ribbon("stuff", swell(.022), .0015, 0, (.24, .23, .24))
    some = drift.at(e[..., 0] * 17 + 5, e[..., 2] * 17)
    ribbon("stuff", swell(.011) * (some > .05).any(1)[:, None, None], .003, 0, (.26, .62, .52))
    ribbon("metal", swell(0), .004, .008, (1.20, .64, .36))


def ore():
    """残铜矿脉：暗青的岩石，铜脉一道道嵌在石头里，露头处长了铜绿，边上撒几粒碎铜。"""
    k = Kit("ore")
    drift = geo.Noise(seed("ore vein"))
    rocks = (((-.05, .06, .0), .40, (.42, .43, .47), (((.86, .24, .45), .045, .015), ((.70, .42, .58), -.050, .008), ((-.30, .30, .90), .120, .007))),
             ((.34, .02, .19), .24, (.38, .39, .42), (((-.62, .28, .73), .02, .010), ((-.80, .30, .52), .070, .005))),
             ((-.32, .0, -.20), .20, (.46, .45, .46), ()), ((.18, .0, -.32), .13, (.40, .40, .43), ()))
    for at, size, color, veins in rocks:
        rock, face = boulder(k.rng, size)
        rock = rock + np.asarray(at)
        for m, off, wide in veins:
            m = unit(np.array(m))
            seam(k, rock, face, m, off + np.asarray(at) @ m, wide, drift)
        p, t = split(rock, face, 1)
        q = p[t]
        flat, c = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])), q.mean(1)
        wave = drift.at(c[:, 0] * 9 + c[:, 1] * 5, c[:, 2] * 9 - c[:, 1] * 4) * .5
        shade = np.asarray(color)[None] * np.exp(wave * .40 + k.rng.normal(0, .06, len(t)))[:, None]
        low = np.clip((c[:, 1] - p[:, 1].min()) / (size * .5), 0, 1)
        green = np.clip((flat[:, 1] - .55) * 2.2, 0, 1)[:, None] * np.clip(wave * 4 + .2, 0, 1)[:, None] * .5
        k.flat("stuff", p, t, shade * (1 - green) + np.array((.34, .42, .14)) * green, .50 + .50 * low)
    for at in ((.02, .0, .44), (.14, .0, .40), (.52, .0, .02), (-.46, .0, .10), (-.06, .0, -.42)):
        v, t = boulder(k.rng, k.rng.uniform(.026, .044))
        k.flat("metal", v + np.array(at) + (0, .010, 0), t, np.array((.95, .52, .31)) * k.rng.uniform(.85, 1.1), .85)
    plants.clumps(k.bag, np.array([(-.42, 0, .22), (.46, 0, -.10), (-.05, 0, .42)]), .18, .30, "sedge")
    k.save()


def crystal():
    """风晶簇：六棱柱从底石里斜着长出来，尖头，大小错落。"""
    k = Kit("crystal")
    for at, size in (((0, .0, 0), .27), ((.225, .0, .13), .15), ((-.225, .0, -.11), .145)):
        stone(k, at, size, (.42, .44, .50), .35)
    rods = [((0, .02, 0), (5, 10, 4), .90, .088), ((.13, .02, .05), (6, 0, -25), .60, .066), ((-.13, .02, .06), (16, 0, 23), .54, .062), ((.02, .02, -.15), (-27, 0, -4), .44, .056),
            ((.10, .02, -.10), (-20, 0, -22), .34, .042), ((-.09, .02, -.10), (-18, 0, 26), .36, .044), ((.04, .02, .16), (30, 0, -6), .32, .040)]
    for i, (at, turn, length, r) in enumerate(rods):
        spin = turned(*turn)
        a = np.arange(6) / 6 * 2 * np.pi + k.rng.random()
        wide = r * k.rng.uniform(.82, 1.14, 6)
        ring = np.stack([np.cos(a) * wide, np.zeros(6), np.sin(a) * wide], -1)
        shoulder = length * k.rng.uniform(.70, .80, 6)[:, None] * Y
        tip = np.array([k.rng.normal(0, r * .25), length, k.rng.normal(0, r * .25)])
        p = np.concatenate([ring * .80, ring + shoulder, [tip]]) @ spin.T + np.asarray(at)
        t = [q for j in range(6) for q in ((j, (j + 1) % 6, 6 + j), ((j + 1) % 6, 6 + (j + 1) % 6, 6 + j), (6 + j, 6 + (j + 1) % 6, 12))]
        q = p[np.array(t)]
        c = p[:6].mean(0) * .5 + p[6:12].mean(0) * .5
        t = np.array(t)
        if (np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]) * (q.mean(1) - c)).sum() < 0:
            t = t[:, ::-1]
        q, w = split(p, t, 2)
        high = np.clip((q[w].mean(1) - np.asarray(at)) @ spin[:, 1] / length, 0, 1)[:, None]        # 0 根 1 尖
        face = np.repeat(k.rng.uniform(.82, 1.16, len(t)), 1)[np.tile(np.arange(len(t)), 16)][:, None]
        base, tip_ = np.array((.10, .36, .52)), np.array((.52, .98, 1.04)) if i % 2 == 0 else np.array((.66, .92, 1.08))
        k.flat("gem", q, w, (base + (tip_ - base) * high ** 1.25) * face, .72 + .28 * high[:, 0])
    plants.clumps(k.bag, np.array([(.36, 0, -.14), (-.32, 0, .20)]), .18, .28, "fern")
    k.save()


# ---------------------------------------------------------------- 灶火、风晶灯、头目立的桩
def prism(k, at, turn, low, high, r, base, tip, glow=0.0, sides=6):
    """两头尖的晶体：at 是粗腰处，low / high 是往下、往上各多长。"""
    spin = turned(*turn)
    a = np.arange(sides) / sides * 2 * np.pi + k.rng.random()
    wide = r * k.rng.uniform(.86, 1.12, sides)
    ring = np.stack([np.cos(a) * wide, np.zeros(sides), np.sin(a) * wide], -1)
    up, down = high * k.rng.uniform(.50, .64, sides)[:, None] * Y, low * k.rng.uniform(.40, .55, sides)[:, None] * Y
    p = np.concatenate([[(0, -low, 0)], ring * .92 - down, ring * .84 + up, [(k.rng.normal(0, r * .2), high, k.rng.normal(0, r * .2))]]) @ spin.T + np.asarray(at, float)
    n = sides
    t = np.array([q for j in range(n) for q in ((0, 1 + j, 1 + (j + 1) % n), (1 + j, 1 + n + j, 1 + (j + 1) % n), (1 + (j + 1) % n, 1 + n + j, 1 + n + (j + 1) % n), (1 + n + j, 1 + 2 * n, 1 + n + (j + 1) % n))])
    f = p[t]
    out = np.cross(f[:, 1] - f[:, 0], f[:, 2] - f[:, 0])
    t[(out * (f.mean(1) - np.asarray(at))).sum(1) < 0] = t[(out * (f.mean(1) - np.asarray(at))).sum(1) < 0][:, ::-1]
    q, w = split(p, t, 2)
    along = np.clip(((q[w].mean(1) - np.asarray(at)) @ spin[:, 1] + low) / (low + high), 0, 1)[:, None]
    face = k.rng.uniform(.84, 1.16, len(t))[np.tile(np.arange(len(t)), 16)][:, None]
    k.flat("gem", q, w, (np.asarray(base) + (np.asarray(tip) - np.asarray(base)) * along ** 1.2) * face, .80 + .20 * along[:, 0], glow)


def tube(k, points, radii, color, sides=8, material="metal"):
    """折线走的圆管：节点处压一段重叠，弯处不露缝。"""
    points = np.asarray(points, float)
    radii = np.broadcast_to(np.asarray(radii, float), (len(points),))
    for i in range(len(points) - 1):
        d = unit(points[i + 1] - points[i]) * radii[i + 1] * .35
        limbs(k, points[i] - (d if i else 0), points[i + 1] + (d if i + 2 < len(points) else 0), radii[i], radii[i + 1], color, sides, material)


def hearth():
    """灶火：一圈熏黑的石头，灰堆里几根烧透的木头还红着，边上搁一只铁壶。火苗是几张立着的片子（SkyFire.shader），烟和火星由运行时放。"""
    k = Kit("hearth")
    n = 9
    for i in range(n):
        a = i / n * 2 * np.pi + k.rng.normal(0, .07)
        at = np.array([np.cos(a), 0, np.sin(a)]) * k.rng.uniform(.385, .425)
        p, t = boulder(k.rng, k.rng.uniform(.105, .140))
        p = p * (1, .82, 1) + at + (0, .012, 0)
        q = p[t]
        f = unit(np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0]))
        soot = np.clip(f @ -unit(at) * .9 + .25, 0, .92)[:, None]                          # 朝火的一面熏黑
        shade = np.array((.52, .49, .45)) * np.exp(k.rng.normal(0, .12, (len(t), 1))) * k.rng.uniform(.86, 1.14)
        low = np.clip((q[..., 1].mean(1) + .02) / .09, 0, 1)
        k.flat("stuff", p, t, shade * (1 - soot) + np.array((.075, .066, .060)) * soot, .50 + .50 * low)
    drift = geo.Noise(seed("hearth ash"))
    rows, m = np.linspace(0, .37, 11), 34
    a = np.arange(m) / m * 2 * np.pi
    r, b = np.meshgrid(rows, a, indexing="ij")
    x, z = np.cos(b) * r, np.sin(b) * r
    wave = drift.at(x * 9, z * 9)
    p = np.stack([x, .052 * np.clip(1 - r / .37, 0, 1) ** .7 + wave * .016 + .006, z], -1).reshape(-1, 3)
    j = (np.arange(10)[:, None] * m + np.arange(m)[None]).reshape(-1)
    j2 = (np.arange(10)[:, None] * m + (np.arange(m)[None] + 1) % m).reshape(-1)
    t = np.concatenate([np.stack([j, j2, j + m], -1), np.stack([j2, j2 + m, j + m], -1)])
    if np.cross(p[t[400, 1]] - p[t[400, 0]], p[t[400, 2]] - p[t[400, 0]])[1] < 0:
        t = t[:, ::-1]
    q = p[t]
    live = q[..., 1].mean(1) * 0 + np.hypot(q[..., 0].mean(1), q[..., 2].mean(1))
    vein = drift.at(q[..., 0].mean(1) * 26 + 40, q[..., 2].mean(1) * 26)
    hot = np.clip((vein + .10) * 5, 0, 1) * np.clip(1.25 - live / .20, 0, 1)
    gray = np.array((.46, .43, .41)) * (.62 + .55 * np.clip(drift.at(q[..., 0].mean(1) * 15, q[..., 2].mean(1) * 15 + 9) * 2 + .5, 0, 1))[:, None]
    k.flat("stuff", p, t, gray * (1 - hot[:, None]) + np.array((1.70, .46, .10)) * hot[:, None], .85, np.repeat(hot, 3)[:, None] * .85)
    for i, (turn, start, end, lift, fat) in enumerate(((.35, .37, .02, .060, .042), (2.45, .35, .00, .085, .038), (4.30, .36, .03, .070, .045), (5.45, .30, -.04, .120, .034))):
        d = np.array([np.cos(turn), 0, np.sin(turn)])
        far, near = d * start + (0, .055, 0), d * end + (0, lift + .035, 0)
        mid = far + (near - far) * .52
        sweep(k.pile, [tuple(far), tuple(mid)], (fat, fat * .96), "Sky_WoodDark", "hearth log%d" % i, 9, tint=np.array(WOOD["dark"]) * .62)
        steps = 5                                                                              # 烧着的半截：由黑到红，头上一截是亮的
        for h in range(steps):
            a0, a1 = mid + (near - mid) * h / steps, mid + (near - mid) * (h + 1.12) / steps
            w = (h / (steps - 1)) ** 2.2
            c = np.array((.060, .050, .046)) * (1 - w) + np.array((1.55, .40, .09)) * w
            before = len(k.parts.get("stuff", ()))
            limbs(k, a0, a1, fat * (1 - .05 * h), fat * (.95 - .05 * h), c, 9)
            for v, _ in k.parts["stuff"][before:]:
                v["c"][:, 3] = np.round(255 * w * .9).astype(v["c"].dtype) if v["c"].dtype.kind in "ui" else w * .9
    # 铁壶：矮胖的身子、鼓盖、提梁、短嘴
    pot, iron = np.array([-.19, .195, .37]), (.115, .115, .125)
    body = lambda p: blend(blend(ball(p, pot, (.122, .098, .122)), ball(p, pot + (0, .085, 0), (.080, .032, .080)), .02), ball(p, pot + (0, .128, 0), (.017, .017, .017)), .006)
    q, m2, t2 = skin(body, pot - (.16, .13, .16), pot + (.16, .19, .16), .0165)
    k.add("stuff", q, m2, t2, np.array(iron) * (1 + .5 * np.clip(m2[:, 1:2], 0, 1)), np.clip(.55 + (q[:, 1] - pot[1] + .1) * 3, .5, 1))
    tube(k, [pot + (.10, .02, -.02), pot + (.155, .06, -.035), pot + (.178, .105, -.04)], (.024, .018, .013), np.array(iron) * 1.15, 7, "stuff")
    arc = np.linspace(0, np.pi, 9)
    tube(k, [pot + np.array([0, .055 + np.sin(b) * .155, np.cos(b) * .112]) for b in arc], .0085, np.array(iron) * 1.5, 6, "stuff")
    # 火苗：后面一片大而红，前面一片小而烫；镜头方位固定，片子朝着它、顶上略往后仰
    toward, right = np.array([.5, 0, -.8660254]), np.array([.8660254, 0, .5])
    lean = Y * np.cos(np.radians(24)) - toward * np.sin(np.radians(24))
    for step, (code, side, wide, tall, hot) in enumerate(((.13, -.02, .68, 1.06, .30), (.57, .06, .54, .82, .50), (.86, -.01, .37, .58, .78))):
        h, u = np.meshgrid(np.linspace(0, 1, 7), (0., 1.), indexing="ij")
        p = np.array([0, .045, 0]) + toward * (step * .035 - .02) + right * ((u - .5) * wide + side)[..., None] + lean * (h * tall)[..., None]
        v = geo.pack(p.reshape(-1, 3), np.tile(toward, (14, 1)), (code, hot, 0, 1), np.stack([u, h], -1).reshape(-1, 2))
        i = np.arange(6)[:, None] * 2
        k.parts.setdefault("fire", []).append((v, np.concatenate([i + [0, 2, 1], i + [1, 2, 3]], 1).reshape(-1, 3)))
    k.save()


def windlamp():
    """风晶灯：三根白浮木扎成架，云苔拧的绳吊着一枚晴岚风晶。就是点灯要的那三样东西。"""
    k = Kit("windlamp")
    pale, apex = np.array(WOOD["bleached"]), np.array([0, 1.16, 0])
    for i in range(3):
        a = np.radians((0, 120, 240)[i])                      # 缺口朝镜头，晶体露得出来
        foot = np.array([np.cos(a), 0, np.sin(a)]) * .345
        d = unit(apex - foot)
        side = np.cross(d, Y) * .022
        sweep(k.pile, [tuple(foot - d * .05), tuple(foot + (apex - foot) * .5 + side + (0, .012, 0)), tuple(apex + d * (.13 + .03 * i) + side)], (.036, .031, .021), "Sky_WoodLight", "lamp leg%d" % i, 8, bow=.012, tint=pale * (.92, 1.0, .96)[i], every=.20)
        if i != 1:
            sweep(k.pile, [tuple(foot + (apex - foot) * .56), tuple(foot + (apex - foot) * .56 + np.array([np.cos(a), .9, np.sin(a)]) * .085)], (.016, .008), "Sky_WoodLight", "lamp twig%d" % i, 6, tint=pale)
    rope(k.pile, np.array([0, 1.145, 0]), Y, .038, "lamp lash")
    core = np.array([0, .66, 0])
    prism(k, core, (4, 0, -3), .170, .250, .088, (1.18, .92, .46), (1.72, 1.50, 1.02), .95)
    prism(k, core + (.062, -.050, .034), (16, 0, -24), .080, .125, .041, (1.10, .86, .42), (1.62, 1.38, .92), .80)
    prism(k, core + (-.054, -.058, -.036), (-18, 0, 22), .075, .115, .038, (1.10, .86, .42), (1.62, 1.38, .92), .80)
    green = np.array((.44, .56, .26))
    for i in range(4):                                   # 苔绳网兜：从扎口垂下来，兜住晶体的腰
        a = i * np.pi / 2 + .5
        out = np.array([np.cos(a), 0, np.sin(a)])
        tube(k, [apex + out * .016, core + (0, .24, 0) + out * .034, core + (0, .06, 0) + out * .106, core + (0, -.09, 0) + out * .084, core + (0, -.190, 0)], (.0075, .0075, .0085, .0085, .0100), green * (1.0, .88, 1.08, .94)[i], 6, "stuff")
    ring = np.linspace(0, 2 * np.pi, 13)
    tube(k, [core + np.array([np.cos(b) * .106, .06, np.sin(b) * .106]) for b in ring], .0080, green * .92, 6, "stuff")
    for a, r, size in ((.62, .33, .085), (2.75, .31, .075), (4.60, .34, .080)):
        stone(k, (np.cos(a) * r, -.012, np.sin(a) * r), size, (.50, .48, .43), .55)
    plants.clumps(k.bag, np.array([(.24, 0, -.10), (-.22, 0, -.14), (.02, 0, .30)]), .18, .30, "sedge")
    plants.flowers(k.bag, np.array([(.16, 0, -.20), (-.26, 0, .10), (.10, 0, .26), (-.12, 0, -.26)]), "five", "daisy", .55)
    k.save()


def pylon():
    """星炉供能桩：三只铜爪扎进地里，铜柱顶上的爪托住一枚青晶，外面两道铜环由运行时转。晶体中心在 1.1 m。"""
    k = Kit("pylon")
    brass, dark = np.array((1.34, .98, .46)), np.array((.86, .60, .30))
    a = np.arange(3) * 2 * np.pi / 3 + .35
    for i, b in enumerate(a):
        out = np.array([np.cos(b), 0, np.sin(b)])
        tube(k, [out * .10 + (0, .30, 0), out * .27 + (0, .34, 0), out * .385 + (0, .17, 0), out * .42 + (0, -.05, 0)], (.034, .036, .030, .012), brass, 8)
        nail_at = out * .27 + (0, .34, 0)
        q, m, t = skin(lambda p: ball(p, nail_at, (.047, .047, .047)), nail_at - .07, nail_at + .07, .017)
        k.add("metal", q, m, t, dark * 1.2)
    tube(k, [(0, .04, 0), (0, .16, 0), (0, .24, 0), (0, .44, 0), (0, .52, 0), (0, .80, 0)], (.055, .120, .105, .062, .058, .046), brass, 12)
    for y, r, high in ((.33, .118, .050), (.50, .083, .032), (.66, .072, .026), (.80, .092, .040)):
        limbs(k, (0, y - high / 2, 0), (0, y + high / 2, 0), r, r, dark, 14, "metal")
    for i, b in enumerate(a + np.pi / 3):
        out = np.array([np.cos(b), 0, np.sin(b)])
        tube(k, [out * .050 + (0, .81, 0), out * .175 + (0, .90, 0), out * .205 + (0, 1.06, 0), out * .165 + (0, 1.24, 0), out * .085 + (0, 1.345, 0)], (.024, .023, .020, .016, .007), brass * 1.04, 7)
    prism(k, (0, 1.10, 0), (0, 0, 0), .235, .340, .100, (.16, .62, .78), (.66, 1.42, 1.50), .85)
    for i, (at, turn) in enumerate((((.075, .94, .02), (12, 0, -20)), ((-.045, .93, .062), (20, 0, 15)), ((-.030, .94, -.070), (-22, 0, 10)))):
        prism(k, at, turn, .055, .115, .034, (.14, .54, .70), (.56, 1.24, 1.34), .70)
    for b in (.9, 2.6, 4.5):
        p, t = boulder(k.rng, k.rng.uniform(.055, .085))
        k.flat("stuff", p + np.array([np.cos(b) * .30, .0, np.sin(b) * .30]), t, np.array((.44, .42, .40)) * k.rng.uniform(.85, 1.15), .8)
    k.save()
    k = Kit("pylon_ring")                                 # 单独一道环：原点在环心，躺平，运行时克隆两道、斜着转
    ring = np.linspace(0, 2 * np.pi, 33)
    tube(k, [np.array([np.cos(b), 0, np.sin(b)]) * .300 for b in ring], .0135, brass * 1.06, 8)
    for b in np.arange(4) * np.pi / 2:
        at = np.array([np.cos(b), 0, np.sin(b)]) * .300
        q, m, t = skin(lambda p: ball(p, at, (.032, .024, .032)), at - .05, at + .05, .013)
        k.add("metal", q, m, t, dark * 1.3)
    k.save()


def stake():
    """悬根猎首立的根桩：从地里拧出来的一股老根，须根缠着往上爬，绊索系在 0.35 m 处，节上渗着琥珀。"""
    k = Kit("stake")
    dark, oak = np.array(WOOD["dark"]), np.array(WOOD["oak"])
    spine = np.array([(0, -.06, 0), (.045, .22, .02), (-.015, .50, -.035), (-.050, .78, .015), (.020, 1.04, .045), (.085, 1.24, .030), (.120, 1.36, -.010)])
    sweep(k.pile, [tuple(q) for q in spine], (.112, .092, .080, .068, .054, .034, .010), "Sky_WoodDark", "stake spine", 10, tint=dark * .92, every=.08)
    run = np.linspace(0, 1, len(spine))
    for i, (start, top, wind, r) in enumerate(((.0, .94, 1.35, .030), (2.1, .78, -1.10, .026), (4.0, .62, 1.60, .022))):
        s = np.linspace(0, 1, 12)
        core = np.stack([np.interp(s * top, run, spine[:, c]) for c in range(3)], -1)
        fat = np.interp(s * top, run, (.112, .092, .080, .068, .054, .034, .010)) + r * .45
        b = start + s * wind * 2 * np.pi
        path = core + np.stack([np.cos(b) * fat, np.zeros(12), np.sin(b) * fat], -1)
        sweep(k.pile, [tuple(q) for q in path], tuple(np.linspace(r, r * .35, 12)), "Sky_Wood", "stake vine%d" % i, 7, tint=oak * (.80, .70, .62)[i], every=.05)
    for i, b in enumerate((.5, 1.9, 3.3, 4.9)):
        out = np.array([np.cos(b), 0, np.sin(b)])
        turn = np.array([-np.sin(b), 0, np.cos(b)]) * k.rng.uniform(-.08, .08)
        long = k.rng.uniform(.36, .46)
        sweep(k.pile, [tuple(out * .03 + (0, .15, 0)), tuple(out * .17 + (0, .075, 0) + turn), tuple(out * long * .8 + (0, .020, 0)), tuple(out * long + (0, -.05, 0) - turn)], (.052, .042, .026, .012), "Sky_WoodDark", "stake foot%d" % i, 7, tint=dark * .86, every=.09)
    for y in (.325, .352, .379):
        rope(k.pile, np.array([.022, y, -.006]), Y, .112, "stake tie%.3f" % y)
    for at, r in (((.030, .56, -.112), .034), ((-.120, .74, .010), .028), ((.066, .93, -.028), .026), ((.050, .30, -.110), .022)):
        q, m, t = skin(lambda p: ball(p, at, (r, r * 1.3, r)), np.asarray(at) - r * 1.8, np.asarray(at) + r * 1.8, r * .46)
        k.add("stuff", q, m, t, (1.50, .74, .20), 1.0, .62)
    plants.clumps(k.bag, np.array([(.20, 0, -.10), (-.18, 0, -.12), (.04, 0, .22)]), .20, .34, "fern")
    k.save()


def samples():
    """两种只借材质的样板：倒影（SkyGhost）和流光（SkyFlow）。各一片看不见的小三角，只为把材质带进包里。"""
    v = geo.pack(np.array([(0, 0, 0), (0, .001, 0), (.001, 0, 0)], float), np.tile(-Z, (3, 1)), (0, 0, 0, 0), np.zeros((3, 2)))
    for name in ("ghost", "flow"):
        print(name, geo.save("kit_%s__%s" % (name, name), v, [np.array([(0, 1, 2)])]))


# ---------------------------------------------------------------- 牌子、木桩、栅门
def planks(k, wide, high, thick, front, rows, tone, key):
    """横拼的牌面：正面朝 -Z，front 是正面的 z。"""
    each = high / rows
    for i in range(rows):
        out = k.rng.uniform(-.02, .05, 2) if wide > 2 else (0, 0)
        plank(k.pile, np.array([0, (i - (rows - 1) / 2) * each, front + thick / 2]), X, Y, -Z, (wide, each - .012, thick), "Sky_Wood", "%s/%d" % (key, i),
              tint=np.array(tone) * k.rng.uniform(.90, 1.08), ends=tuple(np.maximum(out, 0)), warp=.012)


def nail(k, x, y, z, r=.028):
    q, m, t = skin(lambda p: ball(p, (x, y, z), (r, r, r * .6)), (x - r * 1.4, y - r * 1.4, z - r), (x + r * 1.4, y + r * 1.4, z + r), r * .45)
    k.add("metal", q, m, t, (1.30, .92, .44))


def signs():
    """桥口大牌、见闻点小牌（双桩、单桩）、纪念物木桩。牌心是原点，字写在 z = -牌厚/2 之前。"""
    k = Kit("bridge_board")
    planks(k, 7.2, 2.62, .10, -.115, 5, WOOD["dark"], "bridge face")
    for s in (-1, 1):                                     # 两侧竖边、背后两道托
        plank(k.pile, np.array([s * 3.62, 0, -.02]), Y, X, -Z, (2.90, .26, .24), "Sky_Wood", "bridge side%d" % s, tint=np.array(WOOD["oak"]))
        plank(k.pile, np.array([s * 2.0, 0, .07]), Y, X, -Z, (2.60, .20, .12), "Sky_WoodDark", "bridge rib%d" % s, tint=np.array(WOOD["dark"]))
        for y in (-1.15, 1.15):
            nail(k, s * 3.62, y, -.145, .045)
            nail(k, s * 3.18, y * .92, -.118, .030)
    sweep(k.pile, [(-4.05, 1.60, -.02), (-3.70, 1.47, -.02), (0, 1.44, -.02), (3.70, 1.47, -.02), (4.05, 1.60, -.02)], (.075, .125, .130, .125, .075), "Sky_Wood", "bridge head", 10, tint=np.array(WOOD["oak"]) * 1.05)
    sweep(k.pile, [(-3.72, -1.42, -.02), (3.72, -1.42, -.02)], (.10, .10), "Sky_Wood", "bridge foot", 9, tint=np.array(WOOD["oak"]) * .92)
    for s in (-1, 1):
        rope(k.pile, np.array([s * 3.45, 1.465, -.02]), X, .128, "bridge rope%d" % s)
        rope(k.pile, np.array([s * 3.62, -1.42, -.02]), X, .102, "bridge rope low%d" % s)
    # 右上角垂一串藤花
    drop = np.array([(3.30, 1.40, -.14), (3.02, 1.42, -.14), (2.80, 1.42, -.14), (-3.42, 1.42, -.14)])
    for i, q in enumerate(drop):
        long = (.62, .46, .30, .36)[i]
        k.bag.hang(q, X * .24 * (1 if i % 2 else -1), np.array([.0, -1, -.04]) * long, ("wisteria0", "wisteria1") if i % 2 else ("ivy0", "ivy1"), unit(np.array([0, .4, -1])), "wisteria" if i % 2 else "ivy")
    k.save()
    k = Kit("bridge_posts")                               # 与牌面平行：两根桩都在牌背后，不再穿到字上
    for s in (-1, 1):
        sweep(k.pile, [(s * 2.4, -.05, .16), (s * 2.4, 2.88, .16)], (.125, .105), "Sky_WoodDark", "bridge post%d" % s, 9, tint=np.array(WOOD["dark"]) * 1.1)
        sweep(k.pile, [(s * 2.4, .02, .58), (s * 2.4, 1.36, .22)], (.065, .055), "Sky_WoodDark", "bridge prop%d" % s, 7, tint=np.array(WOOD["dark"]))
        rope(k.pile, np.array([s * 2.4, 1.28, .18]), Y, .118, "bridge post rope%d" % s)
        plants.clumps(k.bag, np.array([(s * 2.4 + .18, 0, -.10), (s * 2.4 - .20, 0, .05), (s * 2.4 + .05, 0, .34)]), .26, .46)
    k.save()

    for name, wide, high, rows in (("point_board", 2.8, 1.1, 3), ("narrow_board", 1.9, .95, 3)):
        k = Kit(name)
        planks(k, wide - .16, high - .06, .050, -.050, rows, WOOD["dark"], name)
        for s in (-1, 1):
            plank(k.pile, np.array([s * (wide / 2 - .05), 0, -.005]), Y, X, -Z, (high + .08, .10, .11), "Sky_Wood", "%s side%d" % (name, s), tint=np.array(WOOD["oak"]))
            for y in (-.32, .32):
                nail(k, s * (wide / 2 - .05), y * high, -.062, .020)
        sweep(k.pile, [(-wide / 2 - .12, high / 2 + .07, 0), (-wide / 2, high / 2 + .035, 0), (wide / 2, high / 2 + .035, 0), (wide / 2 + .12, high / 2 + .07, 0)], (.030, .052, .052, .030), "Sky_Wood", name + " head", 8, tint=np.array(WOOD["oak"]) * 1.05)
        k.save()
    k = Kit("point_posts")
    for s in (-1, 1):
        sweep(k.pile, [(s * .9, -.04, .06), (s * .9, 1.98, .06)], (.078, .066), "Sky_WoodDark", "point post%d" % s, 8, tint=np.array(WOOD["dark"]) * 1.1)
        plants.clumps(k.bag, np.array([(s * .9 + .12, 0, -.06), (s * .9 - .10, 0, .10)]), .20, .34)
    k.save()
    k = Kit("narrow_post")
    sweep(k.pile, [(0, -.04, .06), (0, 1.92, .06)], (.085, .070), "Sky_WoodDark", "narrow post", 8, tint=np.array(WOOD["dark"]) * 1.1)
    k.save()

    k = Kit("memorial_post")
    sweep(k.pile, [(0, -.04, 0), (0, 1.24, 0)], (.078, .062), "Sky_WoodDark", "memorial post", 8, tint=np.array(WOOD["dark"]) * 1.1)
    rope(k.pile, np.array([0, .86, 0]), Y, .070, "memorial rope")
    plants.flowers(k.bag, np.array([(.12, 0, -.10), (-.14, 0, -.02), (.02, 0, .15), (.16, 0, .06), (-.06, 0, -.16)]), "five", "daisy", 1.1)
    plants.clumps(k.bag, np.array([(.10, 0, .10), (-.12, 0, .08), (0, 0, -.13)]), .20, .32)
    k.save()
    k = Kit("memorial_board")
    planks(k, .86, .44, .040, -.032, 2, WOOD["oak"], "memorial face")
    for s in (-1, 1):
        plank(k.pile, np.array([s * .43, 0, .0]), Y, X, -Z, (.50, .055, .075), "Sky_WoodDark", "memorial side%d" % s, tint=np.array(WOOD["dark"]))
        nail(k, s * .36, .0, -.036, .014)
    k.save()


def gates():
    """剧情木栅：削尖的原木一根挨一根，两道横木、一道斜撑，绳子扎牢，挂几条褪色的布。"""
    for wide in (7, 8, 9):
        k = Kit("gate_%d" % wide)
        for i in range(9):
            x = (i / 8 - .5) * wide
            high = 4.2 + k.rng.uniform(-.28, .22)
            lean = k.rng.normal(0, .035, 2)
            r = k.rng.uniform(.150, .182)
            sweep(k.pile, [(x, -.05, 0), (x + lean[0], high - .46, lean[1]), (x + lean[0] * 1.1, high, lean[1])], (r, r * .92, .022), "Sky_WoodDark" if i % 3 == 1 else "Sky_Wood", "gate%d/%d" % (wide, i), 9, bow=.02)
            for y in (1.0, 3.0):
                rope(k.pile, np.array([x + lean[0] * y / 4, y, -.02]), Y, r + .012, "gate%d rope%d/%d" % (wide, i, y))
        for y in (1.0, 3.0):
            sweep(k.pile, [(-wide / 2 - .5, y + k.rng.normal(0, .04), -.24), (wide / 2 + .5, y + k.rng.normal(0, .04), -.24)], (.135, .120), "Sky_Wood", "gate%d rail%d" % (wide, y), 9, bow=.03)
        sweep(k.pile, [(-wide / 2 + .1, .55, .26), (wide / 2 - .1, 3.35, .26)], (.105, .095), "Sky_WoodDark", "gate%d brace" % wide, 8)
        for i, x in enumerate(np.linspace(-.36, .36, 5) * wide):    # 布条：两面都看得见
            long, half = k.rng.uniform(.75, 1.25), k.rng.uniform(.09, .14)
            s = np.linspace(0, 1, 6)
            sway = np.sin(s * 3 + i) * .07 * s
            left = np.stack([x - half * (1 - s * .25) + sway, 2.92 - s * long, -.39 - .05 * np.sin(s * 5 + i)], -1)
            right = left + np.stack([2 * half * (1 - s * .25), np.zeros(6), .03 * np.sin(s * 7)], -1)
            p = np.stack([left, right], 1).reshape(-1, 3)
            j = np.arange(5) * 2
            t = np.concatenate([np.stack([j, j + 2, j + 1], -1), np.stack([j + 1, j + 2, j + 3], -1)])
            tone = ((1.34, .30, .22), (1.55, 1.46, 1.22), (.34, .66, .70))[i % 3]
            k.add("stuff", p, np.tile(unit(np.array([0, .35, -1])), (12, 1)), t, np.repeat(np.array(tone)[None] * (1.0 - .25 * s[:, None]), 2, 0))
        k.save()


def homing():
    """归航阵的网格：地面一片极坐标盘、边上一圈矮光幕、几十粒光点。画法在 SkyHoming.shader。"""
    n, rows = 120, np.array([0, .24, .5, .9, 1.3, 1.6, 1.9, 2.1, 2.25, 2.4, 2.5, 2.6, 2.8, 3.05])
    a = np.arange(n + 1) / n * 2 * np.pi
    r, b = np.meshgrid(rows, a, indexing="ij")
    p = np.stack([np.sin(b) * r, np.zeros_like(r), np.cos(b) * r], -1).reshape(-1, 3)
    k = (np.arange(len(rows) - 1)[:, None] * (n + 1) + np.arange(n)[None]).reshape(-1)
    grid = lambda k: np.concatenate([np.stack([k, k + n + 1, k + 1], -1), np.stack([k + 1, k + n + 1, k + n + 2], -1)])
    chunks = [(geo.pack(p, np.tile(Y, (len(p), 1)), (0, 0, 0, 0), np.stack([r, b / (2 * np.pi)], -1).reshape(-1, 2)), grid(k))]
    h, b = np.meshgrid(np.linspace(0, 1, 6), a, indexing="ij")
    p = np.stack([np.sin(b) * 2.5, h * 1.5, np.cos(b) * 2.5], -1).reshape(-1, 3)
    k = (np.arange(5)[:, None] * (n + 1) + np.arange(n)[None]).reshape(-1)
    chunks.append((geo.pack(p, np.tile(Y, (len(p), 1)), (0, 0, 0, .5), np.stack([h, b / (2 * np.pi)], -1).reshape(-1, 2)), grid(k)))
    rng = np.random.default_rng(seed("homing"))
    m = 42
    a, r = rng.random(m) * 2 * np.pi, np.sqrt(rng.uniform(.25, 1.02, m)) * 2.5
    p = np.repeat(np.stack([np.sin(a) * r, np.full(m, .05), np.cos(a) * r], -1), 4, 0)
    c = np.repeat(np.concatenate([rng.random((m, 3)), np.ones((m, 1))], 1), 4, 0)
    i = np.arange(m)[:, None] * 4
    chunks.append((geo.pack(p, np.tile(Y, (len(p), 1)), c, np.tile([(0, 0), (1, 0), (1, 1), (0, 1)], (m, 1))), np.concatenate([i + [0, 2, 1], i + [0, 3, 2]], 1).reshape(-1, 3)))
    v, t = geo.merge(chunks)
    print("homing", geo.save("kit_homing__homing", v, [t]))


def main():
    for old in (geo.OUT / "mesh").glob("kit_*.bytes"):
        old.unlink()
    pigeon()
    chart()
    chart_picture()
    grass()
    driftwood()
    moss()
    ore()
    crystal()
    hearth()
    windlamp()
    pylon()
    stake()
    samples()
    signs()
    gates()
    homing()
    import loot                                              # 三种搜刮箱
    for row in Kit.made + loot.main():
        print("%-16s %-28s %6d tris  reach %.2f" % (row[0], ",".join(row[1]), row[2], row[3]))


if __name__ == "__main__":
    main()
