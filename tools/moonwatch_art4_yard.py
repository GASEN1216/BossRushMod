"""望月川第四批美术：场院里的大件——管材、桶缸、石笼、柜子、布景板、竹筏和几种卡车。

写法同 moonwatch_art4_wares：收 (宽, 高, 深) 米和种子，返回以底面中心为原点的 Shape；正面朝 −z，车头朝 +x。
"""
import functools
import math

import numpy as np

import moonwatch_art4_shapes as S
from moonwatch_art4_nature import linear
from moonwatch_art4_wares import RUSTY, TAU, WANG, YUE, box, chip, crease, grime, lathe, pick, pipe, plate, rod, skin, stroke, tidy, tone, tyre_wheel, vessel


def sheet(grid, color, cls, away=None, up=None, angle=45, around=False):
    """网格面：away = 法线背离这一点，up = 法线朝这个方向。"""
    p, f = skin(np.asarray(grid, "f8"), around)
    n = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
    k = (n * (p[f].mean(1) - np.asarray(away, "f8"))).sum() if up is None else (n @ np.asarray(up, "f8")).sum()
    c = np.asarray(tone(color) if isinstance(color, str) else color, "f8")
    return crease(p, f if k > 0 else f[:, ::-1], c.reshape(-1, 3) if c.ndim == 3 else c, cls, angle)


def glyphs(at, right, up, out, size, color, gap=1.16, seed=0):
    """在一张平面上写「望月」。at 是字的左下角。"""
    at, right, up, out = (np.asarray(v, "f8") for v in (at, right, up, out))
    parts = []
    for i, glyph in enumerate((WANG, YUE)):
        for pts, w in glyph:
            v, t = stroke(pts, w)
            p = at + (v[:, :1] + i * gap) * size * right + v[:, 1:] * size * up + out * .006
            n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]) @ out
            parts.append(crease(p, np.where(n[:, None] < 0, t[:, ::-1], t), tone(color), S.PAINT, 30, False))
    return S.join(parts)


def crescent(at, right, up, out, r, ground, gold="c79b40"):
    """圆底月牙徽。"""
    at, right, up, out = (np.asarray(v, "f8") for v in (at, right, up, out))
    parts = []
    for dx, dy, k, c, lift in ((0, 0, 1.0, ground, .006), (0, 0, .80, gold, .010), (.27, .16, .67, ground, .014)):
        a = np.arange(16) / 16 * TAU
        p = np.concatenate([np.stack([np.cos(a) * k + dx, np.sin(a) * k + dy], -1), [[dx, dy]]]) * r
        p = at + p[:, :1] * right + p[:, 1:] * up + out * lift
        t = np.array([(16, i, (i + 1) % 16) for i in range(16)])
        n = np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ out
        parts.append(crease(p, t if n > 0 else t[:, ::-1], tone(c), S.PAINT, 30, False))
    return S.join(parts)


def rust(p, seed, amount=.5, cls=None):
    """一片片的锈。"""
    q = p.pos
    k = np.clip(np.sin(q[:, 0] * 3.3 + seed) * np.cos(q[:, 2] * 4.1 + q[:, 1] * 3.7 + seed * 1.7) * .6 + .3, 0, 1) * amount
    if cls is not None:
        k = k * (p.cls == cls)
    return p._replace(tint=np.clip(p.tint * (1 - k[:, None]) + RUSTY * k[:, None], 0, 1))


def bed(rng, x, z, color="6d5742", at=(-.32, .32), h=.10):
    """垫在底下的两根方木。"""
    return [box(.14, h, z * .98, tone(color, rng, .1), S.WOOD, (u * x, h / 2, 0), .012, rng.normal(0, .02)) for u in at]


def stacked(z, y, r, base, lift=.985):
    """捆扎的圆管截面：六角密排，(z, y, 是否在外圈)。"""
    out, k = [], 0
    n = max(int((z + 1e-6) / (2 * r)), 1)
    h = base + r
    while h + r <= y * 1.02 + 1e-6:
        m = n - k % 2
        for i in range(m):
            out.append(((i - (m - 1) / 2) * 2 * r, h, i in (0, m - 1), k))
        h += r * math.sqrt(3) * lift
        k += 1
    top = max(o[3] for o in out)
    return [(a, b, c or d in (0, top)) for a, b, c, d in out]


def strap(spots, r, x, color="3a3632"):
    """绕着一捆管子勒一道。"""
    from scipy.spatial import ConvexHull
    a = np.arange(8) / 8 * TAU
    p = np.concatenate([np.stack([z + np.cos(a) * (r + .012), y + np.sin(a) * (r + .012)], -1) for z, y, *_ in spots])
    q = p[ConvexHull(p).vertices]
    keep = [0]
    for i in range(1, len(q)):
        if np.linalg.norm(q[i] - q[keep[-1]]) > .05:
            keep.append(i)
    q = q[keep]
    c = q.mean(0)
    ring = np.stack([np.stack([np.full(len(q), x + s * .022), q[:, 1], q[:, 0]], -1) for s in (-1, 1)])
    return sheet(ring, color, S.METAL, away=(x, c[1], c[0]), angle=60, around=True)


# ---------------------------------------------------------------- 管材
def culvert(size, seed):
    """混凝土涵管：一头承口粗一圈，两头打着十字撑木、垫着木楔，顶上长苔，管口往下淌水渍。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(y, z) / 2 * .985
    ri, col = r * .77, tone(pick(rng, ("9d978a", "938e83", "a59c8a")), rng, .05)
    h = x / 2
    rows = [(ri, -h + .75), (ri, -h + .02), (ri + .03, -h), (r - .03, -h), (r, -h + .03), (r, -h + .36), (r * .92, -h + .48), (r * .92, h - .03), (r * .90, h), (ri, h), (ri, h - .75)]
    q = lathe(rows, 24, col, S.CONCRETE, axis="x", angle=50, shade=(.10, .62, .95, 1.08, 1.0, .98, .94, .98, 1.08, .8, .10))
    a = np.arctan2(q.pos[:, 1], q.pos[:, 2])
    ring = np.hypot(q.pos[:, 1], q.pos[:, 2]) > r * .86
    moss = np.clip(np.sin(a) * 1.4 - .55, 0, 1) * np.clip(np.sin(q.pos[:, 0] * 2.3 + seed) * .7 + .55, 0, 1) * ring
    wet = np.clip(np.cos(a * 7 + seed) * .7 + np.cos(a * 13 + 2 * seed) * .5 - .1, 0, 1) * (np.sin(a) < .75) * ring * .38
    t = q.tint * (1 - wet[:, None]) + q.tint * [.45, .43, .38] * wet[:, None]
    t = t * (1 - moss[:, None] * .8) + linear("5b6a3c") * moss[:, None] * .8
    parts = [S.place(q._replace(tint=t, cls=np.where(moss > .5, S.MOSS, q.cls).astype("u1")), (0, r, 0))]
    a = np.arange(24) / 24 * TAU
    for s in (-1, 1):
        d = np.concatenate([np.stack([np.full(24, s * (h - .74)), np.sin(a) * ri + r, np.cos(a) * ri], -1), [[s * (h - .74), r, 0]]])
        t = np.array([(24, i, (i + 1) % 24) for i in range(24)])
        n = np.cross(d[t[0, 1]] - d[t[0, 0]], d[t[0, 2]] - d[t[0, 0]])
        parts.append(crease(d, t if n[0] * s > 0 else t[:, ::-1], tone("14110e"), S.RUBBER))
        turn = rng.uniform(-.12, .12)
        for k, w in ((0, 0), (math.pi / 2, .06)):
            parts.append(box(.07, ri * 1.94, .15, tone(pick(rng, ("8b6d49", "7a5f44")), rng, .08), S.WOOD, (s * (h - .16 - w), r, 0), .01, 0, k + turn, 0, False))
    for u in (-.30, .30):
        for s in (-1, 1):
            parts.append(box(.16, .13, .30, tone("77603f", rng, .1), S.WOOD, (u * x, .055, s * r * .50), .012, 0, s * .35))
    if rng.random() < .55:                                           # 出厂的蓝漆环与月徽
        w = lathe([(r * .92 + .004, -.055), (r * .92 + .004, .055)], 24, tone("4f6b78"), S.PAINT, axis="x", angle=50)
        parts.append(S.place(w, (h * .66, r, 0)))
    parts.append(crescent((h * .12, r + r * .92 * .57, -r * .92 * .82), (1, 0, 0), (0, .82, .57), (0, .57, -.82), .15, "4f6b78", "c9bc9a"))
    return tidy(grime(S.join(parts), .55, .45), size, 1.02)


def pipes(r, colors, cls, sides, odd=0.0, clamps=False):
    def make(size, seed):
        rng = np.random.default_rng(seed)
        x, y, z = size
        spots = stacked(z, y, r, .10)
        main = tone(pick(rng, colors), rng, .06)
        parts = bed(rng, x, z)
        for a, b, outer in spots:
            c = tone(pick(rng, colors), rng, .1) if rng.random() < odd else main * rng.uniform(.82, 1.14)
            e = rng.normal(0, .035, 2)
            p, q = (-x / 2 + .06 + abs(e[0]), b, a), (x / 2 - .06 - abs(e[1]), b, a)
            t = pipe(p, q, r, c, cls, sides, .20)
            if not outer:                                            # 里面的管子只看得见两头
                f = np.abs(t.pos[t.tri][:, :, 0]).min(1) > x / 2 - .3
                k, i = np.unique(t.tri[f], return_inverse=True)
                t = S.Shape(t.pos[k], t.normal[k], t.tint[k], i.reshape(-1, 3).astype("i4"), t.cls[k])
            parts.append(t)
        for u in (-.34, 0, .34):
            parts.append(strap(spots, r, u * x))
        if clamps:                                                   # 顶上撂着几只扣件
            top = max(b for _, b, _ in spots) + r
            for _ in range(7):
                parts.append(box(.10, .07, .07, tone("7c4a32", rng, .15), S.RUST, (rng.uniform(-.2, .3) * x, top + .02, rng.uniform(-.2, .2) * z), .012, rng.uniform(0, 3)))
        return tidy(rust(S.join(parts), seed % 50, .35), size, 1.02)
    return make


steel_pipes = pipes(.115, ("80604a", "75675a", "8c6a50"), S.RUST, 10)
scaffold_pipes = pipes(.066, ("8a8d88", "7f7a70", "86806a"), S.METAL, 6, .25, True)


def wood_(rng):
    return tone(pick(rng, ("7a5f42", "6d5742", "86694a")), rng, .1)


def poles(size, seed):
    """水泥电杆垛：一头粗一头细，颠倒着码，层间垫木条。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    k = min(z / 1.2, y / .9)                                        # 四三二一码成一垛，和原碰撞一样；两头各一道木桩拦着
    r, col, parts = .125 * k, tone("a19b8e", rng, .05), bed(rng, x, z, at=(-.33, .33), h=.12 * k)
    parts += [box(.09, y * .99, .05, wood_(rng), S.WOOD, (u * x, y * .495, s * (z / 2 + .005)), .010) for u in (-.33, .33) for s in (-1, 1)]
    for a, b in [((i - (n - 1) / 2) * .285 * k, (.248 + row * .205) * k) for row, n in enumerate((4, 3, 2, 1)) for i in range(n)]:
        s = rng.choice((-1, 1))
        l = x / 2 - rng.uniform(.03, .16)
        q = lathe([(r * .55, -l + .35), (r * .55, -l), (r * .97, -l), (r, -l + .04), (r * .93, 0), (r * .80, l - .02), (r * .76, l), (0, l)], 12, col * rng.uniform(.86, 1.1), S.CONCRETE, axis="x", angle=50, shade=(.12, .5, 1.05, 1, .96, 1, 1.05, 1.0))
        parts.append(S.place(q, (0, b - (r * .1 if s > 0 else 0), a), 1.0, 0 if s > 0 else math.pi))
        for u in (-.2, .25):
            parts.append(chip(.10, .004, r * .9, "5b5b58", S.PAINT, (u * x, b + r * .955, a)))
    return tidy(grime(S.join(parts), .3, .35), size, 1.02)


def buried_pipe(size, seed):
    """半截埋在土里的钢管：露着的一面起锈皮，中间一道法兰，土顺着管身拱起来。"""
    from moonwatch_art4_kinds import mound
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = y * .60
    c = y - r
    col = tone(pick(rng, ("7d5a43", "6f6257", "85664c")), rng, .06)
    q = lathe([(r * .80, -x / 2 + .5), (r * .80, -x / 2), (r, -x / 2), (r, -x * .02 - .05), (r * 1.18, -x * .02 - .045), (r * 1.18, -x * .02 + .045), (r, -x * .02 + .05), (r, x / 2), (r * .80, x / 2), (r * .80, x / 2 - .5)], 16, col, S.RUST, axis="x", angle=50,
              shade=(.12, .5, 1.1, 1, .95, 1.1, .95, 1, 1.1, .12))
    keep = q.pos[q.tri][:, :, 1].max(1) > -c - .02
    parts = [S.place(rust(q._replace(tri=q.tri[keep]), seed % 40, .4), (0, c, 0))]
    a = np.arange(7) / 7 * TAU
    for s in (-1, 1):
        d = np.concatenate([np.stack([np.full(7, s * (x / 2 - .3)), np.sin(a) * r * .8 + c, np.cos(a) * r * .8], -1), [[s * (x / 2 - .3), c, 0]]])
        t = np.array([(7, i, (i + 1) % 7) for i in range(7)])
        n = np.cross(d[t[0, 1]] - d[t[0, 0]], d[t[0, 2]] - d[t[0, 0]])
        parts.append(crease(d, t if n[0] * s > 0 else t[:, ::-1], tone("120f0c"), S.RUBBER))
    for u, k in ((-.33, .30), (.05, .24), (.40, .34)):
        m = mound(int(rng.integers(6)), S.DIRT)
        m = S.place(m, (u * x + rng.normal(0, .1), -.02, rng.choice((-1, 1)) * z * .10), (rng.uniform(1.0, 1.6), y * (.42 + k), z * 1.9))
        parts.append(m._replace(tint=np.clip(m.tint * tone("77695a", rng, .06), 0, 1)))
    return tidy(S.join(parts), size, (1.02, 1.06, 1.9))


def insulator(color="6b4a38"):
    return lathe([(.02, -.05), (.02, 0), (.055, .01), (.05, .035), (.03, .04), (.045, .05), (.04, .075), (0, .09)], 8, tone(color), S.PAINT, shade=(.7, .7, .8, 1.1, .7, 1.1, 1.2, 1.2))


def fallen_pole(size, seed):
    """倒在地上的木电杆：杆身开裂、抹过沥青的一头发黑，横担折了，几只瓷瓶还拧在上面，拖着一段旧线。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(z * .36, y * .34)
    col = tone(pick(rng, ("6d5a47", "77634c", "625245")), rng, .06)
    q = lathe([(0, -x / 2), (r, -x / 2), (r * 1.02, -x * .32), (r * .93, 0), (r * .82, x * .3), (r * .74, x / 2 - .05), (0, x / 2)], 11, col, S.WOOD, axis="x", angle=45, shade=(1.5, 1, .9, 1, .95, 1, 1.5))
    k = np.clip((-q.pos[:, 0] / x - .20) / .06, 0, 1)[:, None]
    parts = [S.place(q._replace(tint=q.tint * (1 - k) + linear("2a2622") * k), (0, r, 0), 1.0, 0, 0, 0)]
    for u in (.22, .31, .40):                                       # 抱箍
        parts.append(S.place(lathe([(r * .9, -.03), (r * .9 + .012, -.026), (r * .9 + .012, .026), (r * .9, .03)], 11, tone("5b4a3e"), S.RUST, axis="x"), (u * x, r, 0)))
    t = rng.uniform(.10, .22) * rng.choice((-1, 1))
    arm = [box(1.35, .09, .09, tone("6a5540", rng, .1), S.WOOD, (0, 0, 0), .01, floor=False)]
    for u in (-.52, -.18, .20, .54):
        if rng.random() < .8:
            arm.append(S.place(insulator(pick(rng, ("6b4a38", "8f9a94"))), (u, .06, 0)))
    parts.append(S.place(S.join(arm), (x * .34, r * 2 + .02, 0), 1.0, t))
    # 拖着的线
    u = np.linspace(-.42, .30, 9) * x
    w = np.clip(z * .36 * np.sin(u * 1.1 + rng.uniform(0, 6)), -z * .48, z * .48)
    h = np.where(np.abs(w) < r * 1.05, r * 2 - .01, .015)
    for i in range(8):
        parts.append(rod((u[i], h[i], w[i]), (u[i + 1], h[i + 1], w[i + 1]), .010, "26241f", S.RUBBER, 4, False))
    return tidy(S.join(parts), size, 1.08)


def signal_pole(size, seed):
    """吹倒的风情信号杆：白漆杆身刷着红圈，灯头两只圆玻璃，脚上还连着拔出来的水泥墩。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, h = .068, y * .52
    white, red, parts = tone("b9b4a4", rng, .05), tone("9a4335", rng, .05), []
    a, b = -x / 2 + .34, x / 2 - .62
    cut = np.linspace(a, b, 10)
    for i in range(9):
        parts.append(S.place(lathe([(r, cut[i]), (r, cut[i + 1])], 10, red if i in (4, 6, 8) else white, S.PAINT, axis="x"), (0, h, 0)))
    parts.append(S.place(S.rock(int(rng.integers(20)), 7, .8, .06), (-x / 2 + .26, y * .42, 0), (.52, y * .84, z * .98), 0))
    parts[-1] = parts[-1]._replace(tint=np.clip(parts[-1].tint * tone("8f897c"), 0, 1), cls=np.full(len(parts[-1].pos), S.CONCRETE, "u1"))
    parts.append(S.place(lathe([(.15, 0), (.15, .03), (r, .05)], 8, tone("6a5a4c"), S.RUST, axis="x"), (a - .02, h, 0)))
    parts.append(box(.50, .24, .20, "4b5456", S.PAINT, (b + .26, h, 0), .03, floor=False))
    for u, c in ((b + .15, "b0503c"), (b + .37, "c79a3e")):
        parts.append(S.place(lathe([(.075, 0), (.08, .05), (.062, .055), (0, .035)], 10, np.array([tone("3b4244")] * 2 + [tone(c)] * 2), S.GLASS), (u, h + .115, 0)))
        parts.append(chip(.17, .012, .20, "3b4244", S.METAL, (u, h + .19, .0), 0, 0, .10))
    for u in (-.10, .16):                                           # 爬梯脚钉
        for i in range(3):
            parts.append(rod(((u + i * .06) * x, h, -.17), ((u + i * .06) * x, h, .17), .012, "5f5b54", S.METAL, 4, False))
    parts.append(chip(.10, h - r, .16, "6a5743", S.WOOD, (x * .18, (h - r) / 2, 0)))
    return tidy(grime(rust(S.join(parts), seed % 30, .25), .3, .35), size, 1.04)


def weather_mast(size, seed):
    """吹倒的测风杆：细杆压着断了的拉线，头上三只风杯和一片风向标。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    h, parts = .12, []
    parts.append(rod((-x / 2 + .10, .07, 0), (x / 2 - .42, h + .08, 0), .034, "a6a294", S.METAL, 8))
    parts.append(box(.05, .24, .26, "6f6a60", S.RUST, (-x / 2 + .07, .12, 0), .01, floor=False))
    for u in (-.18, .16):
        parts.append(rod((u * x, .06, 0), ((u + .012) * x, .19, 0), .046, "8f3f33" if u > 0 else "6f6a60", S.PAINT, 8))
    hub = np.array([x / 2 - .36, .21, 0])
    parts.append(rod(hub - [.05, .05, 0], hub + [.03, .06, 0], .022, "55524b", S.METAL, 6))
    for i in range(3):
        a = i * TAU / 3 + rng.uniform(0, 1)
        e = hub + [math.cos(a) * .21, .03 + .05 * math.sin(a), math.sin(a) * .115]
        parts.append(rod(hub + [0, .03, 0], e, .008, "55524b", S.METAL, 4, False))
        parts.append(S.place(lathe([(0, 0), (.045, .012), (.062, .05), (.052, .05), (0, .02)], 8, tone("b8b2a0"), S.METAL, shade=(1, 1, 1.1, .5, .3)), e - [0, .02, 0]))
    parts.append(plate([(x / 2 - .62, .22, -.02), (x / 2 - .40, .30, -.02), (x / 2 - .40, .16, -.02)], "9a4335", S.PAINT, up=(0, 0, -1)))
    parts.append(plate([(x / 2 - .62, .22, -.018), (x / 2 - .40, .30, -.018), (x / 2 - .40, .16, -.018)], "9a4335", S.PAINT, up=(0, 0, 1)))
    parts.append(box(.30, .22, .20, "c2bca9", S.PAINT, (-x * .02, .13, .02), .02))
    for i in range(3):
        parts.append(chip(.24, .012, .012, "7d7868", S.PAINT, (-x * .02, .08 + .05 * i, -.088)))
    for s in (-1, 1):
        u = np.linspace(-.40, .28, 6) * x
        w = s * (.05 + .08 * np.abs(np.sin(u * 1.4 + rng.uniform(0, 5))))
        for i in range(5):
            parts.append(rod((u[i], .02, w[i]), (u[i + 1], .02, w[i + 1]), .006, "3a3733", S.METAL, 3, False))
    return tidy(grime(S.join(parts), .25, .3), size, 1.10)


# ---------------------------------------------------------------- 石笼、网卷
@functools.lru_cache(None)
def _ico(seed):
    g = (1 + 5 ** .5) / 2
    v = np.array([(-1, g, 0), (1, g, 0), (-1, -g, 0), (1, -g, 0), (0, -1, g), (0, 1, g), (0, -1, -g), (0, 1, -g), (g, 0, -1), (g, 0, 1), (-g, 0, -1), (-g, 0, 1)], "f8")
    f = np.array([(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)])
    v = v / np.linalg.norm(v, axis=1, keepdims=True) * .56
    rng = np.random.default_rng(seed + 900)
    v = v * rng.uniform(.84, 1.10, (12, 1))
    n = np.cross(v[f[:, 1]] - v[f[:, 0]], v[f[:, 2]] - v[f[:, 0]])
    f = np.where(((n * v[f].mean(1)).sum(1) < 0)[:, None], f[:, ::-1], f)
    return v, f


def cobble(rng, at, size, color, hide=None):
    """石笼里的一块石头。hide：背着看的那面不要。"""
    v, f = _ico(int(rng.integers(12)))
    a, b = rng.uniform(0, TAU), rng.uniform(-.4, .4)
    p = S.place(crease(v, f, np.clip(1.0 + .25 * v[:, 1:2] + .05, 0, 2) * np.ones(3), S.ROCK, 42), (0, 0, 0), 1.0, a, b)
    p = p._replace(pos=p.pos * size + at)
    n = S.unit(np.cross(p.pos[p.tri[:, 1]] - p.pos[p.tri[:, 0]], p.pos[p.tri[:, 2]] - p.pos[p.tri[:, 0]]))
    keep = n @ np.asarray(hide, "f8") < .35 if hide is not None else n[:, 1] > -.6
    k, i = np.unique(p.tri[keep], return_inverse=True)
    return S.Shape(p.pos[k], p.normal[k], np.clip(p.tint[k] * color, 0, 1), i.reshape(-1, 3).astype("i4"), p.cls[k])


def gabion(size, seed):
    """铁丝石笼：笼格撑得微微鼓，里面一块块大小不一的河石，脚下积泥、缝里长草。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    greys = ("8d877a", "7c786f", "9a917f", "6f6d69", "877d6c")
    a, b, h = x / 2 - .05, z / 2 - .05, y * .96
    parts = [chip(2 * a - .34, h - .20, 2 * b - .34, "2b2722", S.DIRT, (0, (h - .2) / 2, 0))]
    nx, ny, nz = int(round(x / .40)), 3, 2
    for s in (-1, 1):
        for i in range(nx):
            for j in range(ny):
                u = ((i + .5 + (.25 if j % 2 else -.0) + rng.uniform(-.1, .1)) / nx - .5) * 2 * a
                parts.append(cobble(rng, (np.clip(u, -a + .16, a - .16), (j + .5) / ny * h, s * (b - .13)), (.48 * rng.uniform(.9, 1.1), h / ny * rng.uniform(1.12, 1.32), .32), tone(pick(rng, greys), rng, .08), (0, 0, -s)))
        for i in range(nz):
            for j in range(ny):
                parts.append(cobble(rng, (s * (a - .13), (j + .5) / ny * h, ((i + .5) / nz - .5) * 2 * b * .86), (.32, h / ny * 1.15, .44), tone(pick(rng, greys), rng, .08), (-s, 0, 0)))
    for i in range(nx - 1):
        for j in range(nz):
            parts.append(cobble(rng, (((i + .5 + .3 * (j % 2)) / (nx - 1) - .5) * 1.86 * a, h - .10, ((j + .5) / nz - .5) * 2 * b * .84), (.46, .26, .44), tone(pick(rng, greys), rng, .08), (0, -1, 0)))
    wire = lambda p, q, r=.009: parts.append(rod(p, q, r, "8d8f8a", S.METAL, 3, False))
    bulge = lambda t: .025 * math.sin(t * math.pi)
    for s in (-1, 1):
        for i in range(13):
            u = (i / 12 - .5) * 2 * a
            e = .018 if i in (0, 4, 8, 12) else .008
            wire((u, 0, s * (b + bulge(0))), (u, h * .5, s * (b + .03)), e)
            wire((u, h * .5, s * (b + .03)), (u, h + .02, s * b), e)
        for j in range(5):
            t = j / 4
            wire((-a, t * h + .01, s * (b + bulge(t))), (a, t * h + .01, s * (b + bulge(t))), .014 if j in (0, 4) else .008)
            wire((s * (a + bulge(t)), t * h + .01, -b), (s * (a + bulge(t)), t * h + .01, b), .014 if j in (0, 4) else .008)
        for i in range(1, 4):
            v = (i / 4 - .5) * 2 * b
            wire((s * (a + .02), 0, v), (s * (a + .02), h, v))
    for i in range(1, 12):
        u = (i / 12 - .5) * 2 * a
        wire((u, h + .02, -b), (u, h + .02, b), .018 if i in (4, 8) else .008)
    for i in range(1, 4):
        v = (i / 4 - .5) * 2 * b
        wire((-a, h + .02, v), (a, h + .02, v))
    for _ in range(6):                                              # 缝里的草
        u, s = rng.uniform(-a, a), rng.choice((-1, 1))
        for _ in range(3):
            q = S.blade(rng, (u + rng.normal(0, .03), 0, s * b), rng.uniform(0, TAU), rng.uniform(.08, .16), .028, rng.uniform(.12, .24), .05)
            parts.append(q._replace(tint=np.clip(q.tint * linear(pick(rng, ("66763a", "7b7f42"))), 0, 1)))
    return tidy(grime(S.join(parts), .32, .45), size, 1.05)


def net_roll(size, seed):
    """成卷的铁丝网：横躺在垫木上，一圈圈的网眼，扎着三道铁丝，外头的网边散下来搭到地上。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, col = min(z / 2, (y - .10) / 2) * .985, tone(pick(rng, ("7d8a80", "8a8c84", "6f7d74")), rng, .05)
    c = .10 + r
    l = x / 2 - .08
    parts = [box(.16, .10, z * .96, tone("6d5742", rng, .1), S.WOOD, (u * x, .05, 0), .012) for u in (-.32, .32)]
    n = 13
    rows = [(0, -l), (r * .34, -l), (r * .36, -l + .05), (r * .98, -l + .05)]
    for i in range(n):                                              # 一格格网眼的横丝
        u = -l + .05 + (2 * l - .1) * (i + .5) / n
        rows += [(r * .955, u - .035), (r, u), (r * .955, u + .035)]
    rows += [(r * .98, l - .05), (r * .36, l - .05), (r * .34, l), (0, l)]
    shade = [.10, .10, .5, .55] + [.42, 1.12, .42] * n + [.55, .5, .10, .10]
    q = lathe(rows, 16, col, S.METAL, axis="x", angle=60, shade=shade)
    parts.append(S.place(q, (0, c, 0)))
    for s in (-1, 1):                                               # 端头一圈圈
        for k in (.52, .68, .84):
            a = np.arange(16) / 16 * TAU
            ring = np.stack([np.stack([np.full(16, s * (l - .045 + e)), np.sin(a) * r * (k + d) + c, np.cos(a) * r * (k + d)], -1) for d, e in ((-.03, 0), (0, .012), (.03, 0))])
            parts.append(sheet(ring, col * 1.15, S.METAL, up=(s, 0, 0), around=True))
    for u in (-.30, .02, .33):
        parts.append(S.place(lathe([(r, -.018), (r + .016, -.012), (r + .016, .012), (r, .018)], 16, tone("4e463c"), S.RUST, axis="x"), (u * x, c, 0)))
    m = 11
    u = np.linspace(-l + .1, l - .1, m)
    s = rng.choice((-1, 1))
    for i in range(m):
        parts.append(rod((u[i], c - r * .55, s * r * .86), (u[i], .02, s * (z / 2 + .0)), .008, col, S.METAL, 3, False))
    for t in (.33, .66, 1.0):
        parts.append(rod((u[0], c - r * .55 + (.02 - c + r * .55) * t, s * (r * .86 + (z / 2 - r * .86) * t)), (u[-1], c - r * .55 + (.02 - c + r * .55) * t, s * (r * .86 + (z / 2 - r * .86) * t)), .008, col, S.METAL, 3, False))
    return tidy(rust(S.join(parts), seed % 30, .25), size, 1.05)


# ---------------------------------------------------------------- 桶、缸
def drum_wall(size, seed):
    """三只灌了沙的油桶并排挡着，桶上压一块厚板，板上撂两只沙袋；桶身歪歪扭扭刷着白杠。"""
    from moonwatch_art4_kinds import DRUMS, drum, paint, sack
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, h, parts = min(x / 6, z / 2) * .955, y * .78, []
    for i in range(3):
        q = drum(rng, pick(rng, DRUMS), r, h * rng.uniform(.98, 1.0))
        band = (np.abs(q.pos[:, 1] - h * .5) < h * .14)[:, None] * (.75 if rng.random() < .75 else 0)
        q = q._replace(tint=q.tint * (1 - band) + linear("bfb8a4") * band)
        parts.append(S.place(q, ((i - 1) * x / 3 * .985 + rng.normal(0, .008), 0, rng.normal(0, .02)), 1.0, rng.uniform(0, TAU)))
    parts.append(box(x * .97, .055, z * .42, tone("7d6448", rng, .1), S.PLANKS, (0, h + .028, rng.uniform(-.06, .06) * z), .012, rng.normal(0, .012)))
    n = int(rng.integers(2, 4))
    for i in range(n):
        q = paint(sack(int(rng.integers(8))), pick(rng, ("8f8260", "7f7a5c", "958a6e")), .08, rng)
        parts.append(S.place(q, (((i + .5) / n - .5) * x * .92 + rng.normal(0, .03), h + .055 + y * .075, 0), (x * .86 / n, y * .17, z * .40), rng.normal(0, .08)))
    for _ in range(3):                                              # 桶脚漏出来的沙
        from moonwatch_art4_kinds import mound
        m = mound(int(rng.integers(6)), S.DIRT)
        parts.append(S.place(m._replace(tint=np.clip(m.tint * tone("93815f", rng, .08), 0, 1)), (rng.uniform(-.42, .42) * x, -.01, rng.choice((-1, 1)) * z * .36), (.5, .10, .30), rng.uniform(-.4, .4)))
    return tidy(S.join(parts), size, 1.03)


GLAZE = ("5f4030", "4c5a4c", "6b4a30", "50443a")


def urn(size, seed):
    """接水的大陶缸：鼓腹、厚沿，釉从缸口挂下来停在半腰；有的盛着水，有的扣着草编盖。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r = min(x, z) / 2 * .985
    clay, glaze = tone("8e6a4e", rng, .06), tone(pick(rng, GLAZE), rng, .08)
    lid = rng.random() < .30
    top = y * (.88 if lid else .985)
    rows = [(r * .66, 0), (r * .70, top * .06), (r * .90, top * .34), (r, top * .62), (r * .985, top * .78), (r * .90, top * .90), (r * .90, top * .925), (r * .985, top * .945), (r * .985, top * .985), (r * .93, top), (r * .85, top * .985), (r * .84, top * .90), (r * .92, top * .72)]
    q = lathe(rows, 20, glaze, S.PAINT, angle=48, shade=(.62, .74, .9, 1.05, 1.1, 1.05, .7, 1.05, 1.2, 1.3, .9, .5, .3))
    a = np.arctan2(q.pos[:, 2], q.pos[:, 0])
    line = top * (.30 + .07 * np.sin(a * 5 + seed) + .05 * np.sin(a * 9 + 2 * seed))
    k = np.clip((line - q.pos[:, 1]) / .03 + .5, 0, 1)[:, None]
    q = q._replace(tint=q.tint * (1 - k) + clay * k * (.55 + .6 * q.pos[:, 1:2] / top))
    belt = (np.abs(q.pos[:, 1] - top * .62) < .02)[:, None] * .5
    parts = [q._replace(tint=np.clip(q.tint * (1 + belt), 0, 1))]
    a = np.arange(20) / 20 * TAU
    level = top * rng.uniform(.80, .90)
    d = np.concatenate([np.stack([np.cos(a) * r * .87, np.full(20, level), np.sin(a) * r * .87], -1), [[0, level, 0]]])
    t = np.array([(20, (i + 1) % 20, i) for i in range(20)])
    water = np.concatenate([np.tile(tone("26352f"), (20, 1)), [tone("4f6b62")]])
    parts.append(crease(d, t, water, S.GLASS, 40, False))
    if lid:
        c = lathe([(r * 1.0, top - .02), (r * 1.02, top + .02), (r * .66, top + .075), (r * .22, top + .115), (0, top + .12)], 18, tone(pick(rng, ("a48c5a", "93804f")), rng, .06), S.STRAW, angle=50, shade=(.5, .9, 1.05, .95, 1.15))
        parts += [c, S.place(lathe([(.05, 0), (.06, .03), (0, .05)], 8, tone("6d5640"), S.WOOD), (0, top + .11, 0))]
    elif rng.random() < .5:                                         # 缸沿搭着水瓢
        g = lathe([(0, 0), (.07, .015), (.10, .06), (.088, .06), (0, .03)], 10, tone("b08d55"), S.WOOD, shade=(1, .9, 1.1, .6, .4))
        w = rng.uniform(0, TAU)
        parts.append(S.place(g, (math.cos(w) * r * .45, level + .0, math.sin(w) * r * .45)))
        parts.append(rod((math.cos(w) * r * .52, level + .05, math.sin(w) * r * .52), (math.cos(w) * r * .98, top + .05, math.sin(w) * r * .98), .014, "b08d55", S.WOOD, 5))
    return tidy(grime(S.join(parts), .22, .5), size, 1.02)


def pickle_jar(size, seed):
    """腌菜坛子：酱釉、收口，坛沿一圈水槽，扣着碗盖，压一块青石；坛身贴着一张褪色的红纸。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    r, glaze = min(x, z) / 2 * .985, tone(pick(rng, ("7a3f2c", "5b3a2a", "6d4a2c", "4e4336")), rng, .07)
    rows = [(r * .62, 0), (r * .66, y * .04), (r * .90, y * .24), (r, y * .42), (r * .95, y * .56), (r * .74, y * .68), (r * .66, y * .71), (r * .84, y * .725), (r * .86, y * .765), (r * .78, y * .765), (r * .66, y * .735), (r * .62, y * .78), (r * .55, y * .86), (r * .28, y * .90), (0, y * .905)]
    q = lathe(rows, 18, glaze, S.PAINT, angle=48, shade=(.6, .75, .95, 1.1, 1.15, 1.05, .7, .95, 1.25, .9, .35, 1.1, 1.3, 1.35, 1.2))
    a = np.arctan2(q.pos[:, 2], q.pos[:, 0])
    k = (np.clip((y * (.16 + .05 * np.sin(a * 4 + seed)) - q.pos[:, 1]) / .03 + .5, 0, 1))[:, None]
    parts = [q._replace(tint=q.tint * (1 - k) + tone("8e6a4e") * k * .8)]
    for u in np.arange(4) / 4 * TAU + rng.uniform(0, 1):            # 坛耳
        parts.append(S.place(box(.05, .035, .12, glaze * 1.1, S.PAINT, (0, 0, 0), .012, floor=False), (math.cos(u) * r * .90, y * .625, math.sin(u) * r * .90), 1.0, -u))
    st = S.place(S.rock(int(rng.integers(20)), 6, .7, .10), (rng.normal(0, .02), y * .935, rng.normal(0, .02)), (.26, y * .13, .21), rng.uniform(0, TAU))
    parts.append(st._replace(tint=np.clip(st.tint * tone("7d7b73"), 0, 1)))
    b = np.linspace(-.24, .24, 4) - math.pi / 2 + rng.uniform(-.5, .5)
    paper = np.stack([np.stack([np.cos(b) * rr, np.full(4, h), np.sin(b) * rr], -1) for rr, h in ((r * .965 + .008, y * .30), (r * 1.0 + .006, y * .42), (r * .955 + .008, y * .555))])
    parts.append(sheet(paper, tone("a23c2c", rng, .1), S.FABRIC, away=(0, y * .42, 0)))
    return tidy(grime(S.join(parts), .2, .5), size, 1.02)


# ---------------------------------------------------------------- 柜子
def vending(size, seed):
    """景区的自动售货机：圆角机身，大玻璃橱窗里一排排饮料，投币口、取货口、褪色的月亮招牌。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    col = tone(pick(rng, ("8f3f35", "3f6470", "55704e")), rng, .05)
    f = -z / 2 + .03
    parts = [box(x * .98, y * .955, z * .94, col, S.PAINT, (0, y * .04 + y * .4775, .01), .045), box(x * .92, y * .05, z * .86, "26282a", S.METAL, (0, y * .025, .01), .01)]
    parts.append(chip(x * .90, y * .155, .02, "cfc6ac", S.PAINT, (0, y * .885, f - .012)))
    parts.append(crescent((-x * .28, y * .885, f - .022), (1, 0, 0), (0, 1, 0), (0, 0, -1), y * .058, "3f5a66"))
    parts.append(glyphs((-x * .14, y * .845, f - .022), (1, 0, 0), (0, 1, 0), (0, 0, -1), y * .082, "8f3f35", 1.3))
    gx, gw, g0, g1 = -x * .125, x * .60, y * .33, y * .785
    parts.append(chip(gw + .06, g1 - g0 + .06, .018, "2b2f30", S.METAL, (gx, (g0 + g1) / 2, f - .010)))
    parts.append(chip(gw, g1 - g0, .010, "1b2628", S.PAINT, (gx, (g0 + g1) / 2, f - .020)))
    cans = ("b0523f", "c49a4a", "5f8a78", "c9c0a6", "496a86", "7f8f4a")
    for j in range(4):
        h = g0 + (g1 - g0) * (j + .12) / 4
        parts.append(chip(gw * .97, .012, .02, "8f938e", S.METAL, (gx, h, f - .030)))
        for i in range(6):
            if rng.random() < .22:
                continue
            parts.append(chip(gw * .10, (g1 - g0) * .155, .014, cans[(i + 2 * j) % 6], S.PAINT, (gx + ((i + .5) / 6 - .5) * gw * .92, h + (g1 - g0) * .088, f - .030)))
    parts.append(plate([(gx - gw * .42, g0 + .04, f - .042), (gx - gw * .20, g0 + .04, f - .042), (gx + gw * .22, g1 - .03, f - .042), (gx + gw * .02, g1 - .03, f - .042)], "5d7478", S.GLASS, up=(0, 0, -1)))
    px = x * .355
    parts.append(chip(x * .19, y * .44, .016, "3a4042", S.METAL, (px, y * .56, f - .010)))
    for j in range(5):
        for i in range(2):
            parts.append(chip(.032, .026, .014, "c9c0a6" if rng.random() < .8 else "b0523f", S.PAINT, (px - .035 + .07 * i, y * (.72 - .035 * j), f - .022)))
    parts += [chip(.09, .05, .014, "121414", S.RUBBER, (px, y * .50, f - .022)), chip(.012, .05, .016, "8f938e", S.METAL, (px + .03, y * .44, f - .022))]
    parts += [box(x * .62, y * .145, .03, "2b2f30", S.METAL, (gx, y * .20, f - .008), .012, floor=False), chip(x * .54, y * .095, .012, "0f1112", S.RUBBER, (gx, y * .195, f - .026))]
    for s in (-1, 1):                                               # 侧面压筋与散热口
        for h in (.35, .55, .75):
            parts.append(chip(.010, .02, z * .74, col * .8, S.PAINT, (s * x * .492, y * h, .01)))
        for i in range(5):
            parts.append(chip(.010, .014, z * .30, "26282a", S.METAL, (s * x * .492, y * (.10 + .022 * i), .12)))
    parts.append(box(x * .80, .02, z * .66, col * 1.05, S.PAINT, (0, y * .992, .02), .008))
    return tidy(grime(rust(S.join(parts), seed % 30, .22, S.PAINT), .45, .5), size, 1.03)


def freezer(size, seed):
    """小卖部的旧冰柜：圆角白漆，推拉玻璃盖，磨花的包角和一道蓝腰线，脚下锈了。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    f, w = -z / 2 + .02, tone("c3bfae", rng, .04)
    parts = [box(x * .985, y * .80, z * .96, w, S.PAINT, (0, y * .08 + y * .40, 0), .06), box(x * .90, y * .085, z * .84, "33342f", S.METAL, (0, y * .043, 0), .01)]
    parts.append(box(x * .995, y * .055, z * .985, "8f938e", S.METAL, (0, y * .905, 0), .02))
    parts.append(chip(x * .90, .012, z * .84, "20292b", S.PAINT, (0, y * .935, 0)))
    for i in range(9):                                              # 柜里的雪糕
        parts.append(chip(x * .13, .012, z * .11, pick(rng, ("c9774a", "d8cba4", "8f4038", "6f93a0", "c4a24a")), S.PAINT, (rng.uniform(-.38, .38) * x, y * .942, rng.uniform(-.32, .32) * z), rng.uniform(-.6, .6)))
    for s in (-1, 1):
        parts.append(box(x * .47, .020, z * .88, "3e5358", S.GLASS, (s * x * .225, y * (.962 if s < 0 else .975), 0), .006))
        parts.append(chip(.028, .026, z * .88, "8f938e", S.METAL, (s * x * .225 - s * x * .225, y * (.966 if s < 0 else .980), 0)))
        parts.append(chip(.028, .026, z * .88, "8f938e", S.METAL, (s * x * .455, y * (.966 if s < 0 else .980), 0)))
    parts.append(chip(x * .97, y * .075, .010, "44647a", S.PAINT, (0, y * .66, f - .004)))
    parts.append(glyphs((-x * .30, y * .69, f - .004), (1, 0, 0), (0, 1, 0), (0, 0, -1), y * .13, "44647a", 1.3))
    parts.append(crescent((x * .30, y * .755, f - .004), (1, 0, 0), (0, 1, 0), (0, 0, -1), y * .06, "44647a"))
    for i in range(6):
        parts.append(chip(x * .24, .014, .012, "4a4d49", S.METAL, (x * .32, y * (.18 + .035 * i), f - .004)))
    parts.append(box(.05, .09, .03, "5b5e59", S.METAL, (x * .44, y * .80, f - .01), .01))
    for s in (-1, 1):
        for q in (-1, 1):
            parts.append(chip(.07, y * .10, .07, "7d5a43", S.RUST, (s * x * .445, y * .13, q * z * .43)))
    return tidy(grime(rust(S.join(parts), seed % 30, .3, S.PAINT), .4, .5), size, 1.02)


def locker(size, seed):
    """带轮子的器材柜：铁皮抽屉、角铁包边、推把，台面上摊着工具和图纸。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    col, f, top = tone(pick(rng, ("4a5d63", "5f6a55", "7a5a44")), rng, .06), -z / 2 + .05, y * .90
    parts = [box(x * .95, top - .20, z * .90, col, S.PAINT, (0, .18 + (top - .20) / 2, 0), .03), box(x * .99, .05, z * .97, "a9a596", S.METAL, (0, top, 0), .014)]
    for u in (-1, 1):
        for q in (-1, 1):
            parts.append(chip(.05, top - .2, .05, col * .7, S.PAINT, (u * x * .462, .18 + (top - .2) / 2, q * z * .438)))
            parts.append(S.place(tyre_wheel(.085, .06, 10), (u * x * .38, .085, q * z * .36), 1.0, 0 if q > 0 else math.pi))
            parts.append(chip(.08, .07, .09, "3a3d3e", S.METAL, (u * x * .38, .165, q * z * .34)))
    for c in range(3):
        rows = 3 if c < 2 else 1
        for j in range(rows):
            h0, h1 = .24 + (top - .30) * j / rows, .24 + (top - .30) * (j + 1) / rows
            u = ((c + .5) / 3 - .5) * x * .90
            parts.append(box(x * .275, h1 - h0 - .025, .022, col * 1.14, S.PAINT, (u, (h0 + h1) / 2, f - .004), .008, floor=False))
            parts.append(rod((u - .09, (h0 + h1) / 2 + .02, f - .035), (u + .09, (h0 + h1) / 2 + .02, f - .035), .010, "a9a596", S.METAL, 5) if rows > 1 else rod((u - x * .10, .45, f - .035), (u - x * .10, .62, f - .035), .010, "a9a596", S.METAL, 5))
            parts.append(chip(.07, .035, .006, "cfc6ac", S.PAINT, (u + x * .08, (h0 + h1) / 2 - .02, f - .018)))
    for q in (-.35, .35):
        parts.append(rod((x * .475, top * .80, q * z), (x * .497, top * .92, q * z), .014, "8d8f8a", S.METAL, 5))
    t = top + .025
    parts.append(chip(.55, .006, .40, "c8bd9c", S.FABRIC, (-x * .24, t + .004, z * .08), rng.uniform(-.3, .3)))
    parts.append(chip(.42, .006, .30, "7f98a4", S.FABRIC, (-x * .20, t + .008, z * .05), rng.uniform(-.5, .2)))
    parts.append(box(.34, .13, .20, "8f3f33", S.PAINT, (x * .28, t + .065, z * .18), .02, rng.uniform(-.3, .3)))
    parts.append(rod((x * .20, t + .15, z * .18), (x * .36, t + .15, z * .18), .012, "2f3133", S.METAL, 5))
    for i in range(4):
        a = rng.uniform(-.5, .5)
        c = np.array([x * (.05 + .08 * i), t + .014, -z * .22])
        d = np.array([math.sin(a), 0, math.cos(a)]) * .13
        parts.append(rod(c - d, c + d, .012, pick(rng, ("8d8f8a", "6d6f6b")), S.METAL, 5))
        parts.append(rod(c - d * 1.0, c - d * .35, .017, pick(rng, ("a8473a", "b8933f", "3f6470")), S.PAINT, 6))
    parts.append(S.place(lathe([(.05, 0), (.055, .10), (.048, .10), (0, .02)], 10, tone("b9b4a4"), S.PAINT, shade=(.9, 1.1, .7, .3)), (x * .42, t, -z * .25)))
    return tidy(grime(rust(S.join(parts), seed % 30, .3, S.PAINT), .35, .45), size, 1.02)


def bark_heap(size, seed):
    """一堆剥下来的树皮：翘着边的长条，外面粗、里面浅，底下垫着碎屑。"""
    from moonwatch_art4_kinds import lie, pile_shape
    rng = np.random.default_rng(seed)
    x, y, z = size
    m = pile_shape("树皮堆", S.LEAVES, seed % 5)
    parts = [S.place(m._replace(tint=np.clip(m.tint * tone("5e4532", rng, .08), 0, 1)), scale=np.asarray(size, "f8") * [1, .94, 1] / (2, .8, 2))]
    for i in range(26):
        a, k = i * 2.4 + rng.uniform(-.3, .3), math.sqrt((i + .5) / 26)
        c = np.array([math.cos(a) * k * x * .36, 0, math.sin(a) * k * z * .36])
        c[1] = lie("树皮堆", seed % 5, c[0] / x * 2, c[2] / z * 2)[0] * y / .8 * .94 - .01
        l, w, turn = rng.uniform(.55, .95), rng.uniform(.16, .27), a + math.pi / 2 + rng.normal(0, .5)
        u, v = np.linspace(-1, 1, 5), np.linspace(-1, 1, 4)
        U, Vv = np.meshgrid(u, v, indexing="ij")
        curl = rng.uniform(.22, .42) * w
        bark = np.stack([U * l / 2, curl * (1 - Vv ** 2) + .03 * U ** 2, Vv * w / 2 * (1 - .15 * U ** 2)], -1)
        g = sheet(bark, tone(pick(rng, ("6b4b36", "7a5539", "5d4433")), rng, .1), S.BARK, up=(0, 1, 0), angle=70)
        h = sheet(bark - [0, .022, 0], tone(pick(rng, ("a8825a", "9a734e"))), S.WOOD, up=(0, -1, 0), angle=70)
        inside = rng.random() < .3                                    # 有的翻过来，露着浅色的里子
        parts.append(S.place(S.join([g, h]), c + [0, curl if inside else 0, 0], 1.0, turn, rng.normal(0, .10) + .30 * k, rng.normal(0, .10) + (math.pi if inside else 0)))
    return tidy(S.join(parts), size, 1.04)


def raft(size, seed):
    """竹排：十来根粗竹并着，竹节一圈圈，前头烤弯翘起来，三道横档用藤条捆死。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    n = 11
    r = z / n / 2 * .985
    parts = []
    for i in range(n):
        c = tone(pick(rng, ("a8925a", "9c8a52", "b39d66", "8f8350")), rng, .07)
        a, b = -x / 2 + rng.uniform(.02, .18), x / 2 - rng.uniform(.02, .10)
        v = ((i + .5) / n - .5) * z
        u = np.linspace(a, b, 9)
        lift = np.clip((u - x * .26) / (x * .24), 0, 1.2) ** 2 * (y - 2 * r) * .98
        t = np.arange(8) / 8 * TAU
        rows, sh = [], []
        for k in range(9):
            kk = r * (.94 if k in (0, 8) else 1)
            ring = np.stack([np.full(8, u[k]), np.sin(t) * kk + r + lift[k], np.cos(t) * kk + v], -1)
            rows.append(ring)
            sh.append(1.0 if k % 2 else .86)
        g = np.array(rows)
        p, f = skin(g, True)
        ax = np.stack([u, r + lift, np.full(9, v)], -1)
        ce = np.repeat(ax, 8, 0)
        nn = np.cross(p[f[:, 1]] - p[f[:, 0]], p[f[:, 2]] - p[f[:, 0]])
        if (nn * (p[f].mean(1) - ce[f].mean(1))).sum() < 0:
            f = f[:, ::-1]
        parts.append(crease(p, f, c * np.repeat(sh, 8)[:, None], S.STRAW, 60))
        for k in range(1, 8):                                       # 竹节
            q = lathe([(r * 1.0, -.012), (r * 1.09, 0), (r * 1.0, .012)], 8, c * .72, S.STRAW, axis="x", angle=80)
            parts.append(S.place(q, (u[k] + rng.normal(0, .05), r + lift[k], v)))
        for e, s in ((0, -1), (8, 1)):
            d = np.concatenate([g[e], [ax[e]]])
            tt = np.array([(j, (j + 1) % 8, 8) for j in range(8)])
            m = np.cross(d[tt[0, 1]] - d[tt[0, 0]], d[tt[0, 2]] - d[tt[0, 0]])
            parts.append(crease(d, tt if m[0] * s > 0 else tt[:, ::-1], tone("3a3022"), S.WOOD))
    for u in (-.36, -.02, .27):
        h = 2 * r + max((u * x - x * .26) / (x * .24), 0) ** 2 * (y - 2 * r) + .035
        parts.append(rod((u * x, h, -z * .495), (u * x, h, z * .495), .042, "7d6a45", S.WOOD, 7))
        for i in range(n):
            v = ((i + .5) / n - .5) * z
            parts.append(box(.11, .035, .045, "6b5a3c", S.STRAW, (u * x, h + .034, v), .008))
    parts.append(rod((-x * .30, 2 * r + .03, -z * .22), (x * .16, 2 * r + .04, z * .10), .022, "8a7648", S.STRAW, 6))      # 撑竿
    return tidy(grime(S.join(parts), .16, .35), size, 1.02)


# ---------------------------------------------------------------- 布景板
def backdrop(size, seed):
    """影楼的布景：木框绷着一幅画布，画的是坝上的月夜；后面斜撑，脚下压着沙袋。"""
    from moonwatch_art4_kinds import paint, sack
    rng = np.random.default_rng(seed)
    x, y, z = size
    f = -z * .10
    w, h0, h1 = x * .955, y * .06, y * .965
    nx, ny = 31, 19
    U, Vv = np.meshgrid(np.linspace(-1, 1, nx), np.linspace(0, 1, ny))
    g = np.stack([U * w / 2, h0 + Vv * (h1 - h0), np.full(U.shape, f) - .012 * np.sin(U * 5 + seed) * np.sin(Vv * 4)], -1)
    sky = [(0, "50616a"), (.30, "6f7f7e"), (.42, "56707c"), (.70, "2f4a5e"), (1.0, "22344a")]
    c = np.stack([np.interp(Vv, [a for a, _ in sky], [linear(b)[k] for _, b in sky]) for k in range(3)], -1)
    ar = (h1 - h0) / (w / 2)
    d = np.hypot(U - .24, (Vv - .66) * ar)
    glow = np.clip(1 - d / .62, 0, 1) ** 2
    c = c + glow[..., None] * linear("8f9a86") * .7
    c = c * (1 + .06 * np.sin(U * 17 + Vv * 9)[..., None])
    parts = [sheet(g, c, S.FABRIC, up=(0, 0, -1), angle=60)]
    out = lambda u, v, lift: np.stack([np.asarray(u) * w / 2, h0 + np.asarray(v) * (h1 - h0), np.full(np.shape(u), f - lift)], -1)
    def paintin(u, v, color, lift):
        p = out(np.asarray(u, "f8"), np.asarray(v, "f8"), lift)
        t = np.array([(0, i, i + 1) for i in range(1, len(p) - 1)])
        n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])[:, 2]
        parts.append(crease(p, np.where(n[:, None] > 0, t[:, ::-1], t), tone(color) if isinstance(color, str) else color, S.FABRIC, 30, False))
    a = np.arange(28) / 28 * TAU
    for r, col, lift in ((.215, "a89f7c", .018), (.190, "d9cfa6", .022)):
        paintin(np.r_[.24, .24 + np.cos(np.r_[a, 0]) * r], np.r_[.66, .66 + np.sin(np.r_[a, 0]) * r / ar], col, lift)
    for u, v, r in ((.18, .70, .035), (.30, .62, .05), (.27, .73, .024)):
        paintin(np.r_[u, u + np.cos(np.r_[a[::3], 0]) * r], np.r_[v, v + np.sin(np.r_[a[::3], 0]) * r / ar], "c0b58c", .026)
    ridge = lambda s, b, k: b + k * (np.sin(np.linspace(0, 9, 26) + s) * .5 + np.sin(np.linspace(0, 23, 26) + 2 * s) * .28)
    for s, b, k, lo, col, lift in ((1.0, .36, .075, .20, "465a63", .016), (3.1, .28, .055, .10, "33464d", .020)):
        u = np.linspace(-1, 1, 26)
        strip = np.stack([out(u, np.full(26, lo), lift), out(u, ridge(s, b, k), lift)])
        parts.append(sheet(strip, col, S.FABRIC, up=(0, 0, -1)))
    paintin([-.98, .52, .52, -.98], [.13, .13, .255, .255], "6d7470", .026)       # 坝
    for i in range(7):
        u = -.88 + i * .20
        paintin([u, u + .05, u + .05, u], [.13, .13, .235, .235], "4c5656", .030)
    paintin([-1, 1, 1, -1], [.0, .0, .13, .13], "2c4450", .024)                    # 水里的倒影
    for i in range(5):
        k = .20 - .028 * i
        v = .115 - .022 * i
        paintin([.24 - k, .24 + k, .24 + k * .8, .24 - k * .8], [v, v, v + .009, v + .009], "a89f7c", .028)
    for u, v, k in ((-.55, .80, .24), (-.18, .53, .30), (.70, .47, .22)):          # 云
        t = np.linspace(-1, 1, 9)
        strip = np.stack([out(u + t * k, v - .012 * (1 - t ** 2), .020), out(u + t * k, v + .030 * (1 - t ** 2) * (1 + .4 * np.sin(t * 7)), .020)])
        parts.append(sheet(strip, "7d8d8d", S.FABRIC, up=(0, 0, -1)))
    wood = tone("6d5137", rng, .06)
    for s in (-1, 1):
        parts.append(box(.13, y * .99, .13, wood, S.WOOD, (s * (x / 2 - .07), y * .495, f), .015))
        parts.append(rod((s * x * .36, y * .72, f + .06), (s * x * .36, .03, z / 2 - .04), .032, wood * 1.1, S.WOOD, 4))
        q = paint(sack(int(rng.integers(8))), "8f8260", .08, rng)
        parts.append(S.place(q, (s * x * .36, .09, z / 2 - .16), (.42, .18, .28), rng.normal(0, .2)))
    parts += [box(x * .98, .11, .10, wood, S.WOOD, (0, y * .965, f), .012), box(x * .98, .13, .12, wood * .9, S.WOOD, (0, .07, f), .012)]
    parts.append(plate([(-w / 2, h0, f + .02), (w / 2, h0, f + .02), (w / 2, h1, f + .02), (-w / 2, h1, f + .02)], "a59b80", S.FABRIC, up=(0, 0, 1)))
    for u in (-.25, .25):
        parts.append(chip(.07, h1 - h0, .05, wood, S.WOOD, (u * x, (h0 + h1) / 2, f + .045)))
    return tidy(S.join(parts), size, 1.05)


def scallions(size, seed):
    """砖砌的小菜池：矮砖沿、黑土，几行葱，间着两棵白菜。"""
    rng = np.random.default_rng(seed)
    x, y, z = size
    h, t, parts = y * .55, .13, []
    for r in range(3):
        for s in (-1, 1):
            n = int(round(x / .26))
            for i in range(n):
                u = ((i + .5 + (.25 if r % 2 else -.0)) / n - .5) * (x - .02)
                parts.append(box(x / n * .95, h / 3 * .92, t, tone(pick(rng, ("8c5644", "7d5142", "96614c")), rng, .1), S.BRICK, (np.clip(u, -x / 2 + .12, x / 2 - .12), (r + .5) * h / 3, s * (z / 2 - t / 2)), .008))
            m = int(round((z - 2 * t) / .26))
            for i in range(m):
                parts.append(box(t, h / 3 * .92, (z - 2 * t) / m * .95, tone(pick(rng, ("8c5644", "7d5142", "96614c")), rng, .1), S.BRICK, (s * (x / 2 - t / 2), (r + .5) * h / 3, ((i + .5) / m - .5) * (z - 2 * t)), .008))
    U, Vv = np.meshgrid(np.linspace(-1, 1, 13), np.linspace(-1, 1, 7))
    soil = np.stack([U * (x / 2 - t), h * .84 + .02 * np.cos(Vv * 9.4) + .008 * np.sin(U * 13), Vv * (z / 2 - t)], -1)
    parts.append(sheet(soil, tone("4a3a2c", rng, .05), S.CLODS, up=(0, 1, 0), angle=60))
    for j in (-1, 0, 1):
        for i in range(15):
            u, v = ((i + .5) / 15 - .5) * (x - .5) + rng.normal(0, .02), j * (z - .4) * .32 + rng.normal(0, .015)
            for _ in range(4):
                q = S.blade(rng, (u, h * .84, v), rng.uniform(0, TAU), rng.uniform(.06, .15), .050, rng.uniform(.7, 1.1) * (y - h * .84), .01)
                parts.append(q._replace(tint=np.clip(q.tint * linear(pick(rng, ("5f7f42", "6f8a48", "4f7140"))), 0, 1)))
    return tidy(S.join(parts), size, 1.02)


# ---------------------------------------------------------------- 卡车
def cab(l, w, h, color, trim, seed, sign=None):
    """平头驾驶室：前风挡后仰，四角收圆，带格栅、保险杠、车灯、倒车镜和门缝。原点在后下边中点，车头朝 +x。"""
    side = np.array([(0, 0), (l * .97, 0), (l, .05), (l, .44 * h), (l - .05, .50 * h), (l - .17, .90 * h), (l - .24, .97 * h), (l - .34, h), (.06, h), (0, .97 * h)])
    mid = np.array([l * .5, h * .5])
    rows = []
    for z, k in ((-w / 2, .055), (-w / 2 + .055, .0), (w / 2 - .055, .0), (w / 2, .055)):
        p = side + (mid - side) / np.linalg.norm(mid - side, axis=1, keepdims=True) * k
        lean = np.clip((p[:, 1] / h - .5) / .5, 0, 1) * .05
        rows.append(np.stack([p[:, 0], p[:, 1], np.full(len(p), z) * (1 - lean)], -1))
    g = np.array(rows)
    shade = np.clip(.72 + .32 * g[..., 1] / h, 0, 1.05)[..., None]
    parts = [sheet(g, color * shade, S.PAINT, away=(l / 2, h / 2, 0), around=True, angle=38)]
    for i, s in ((0, -1), (3, 1)):
        parts.append(plate(g[i], color * .9, S.PAINT, up=(0, 0, s)))
    zz = lambda y: (w / 2) * (1 - np.clip((y / h - .5) / .5, 0, 1) * .05)
    # 风挡：略低于窗框
    a, b = np.array([l - .05, .50 * h]), np.array([l - .17, .90 * h])
    n = np.array([b[1] - a[1], -(b[0] - a[0])]) / np.linalg.norm(b - a)
    def pane(t0, t1, z0, z1, col, lift, cls):
        p, q = a + (b - a) * t0 + n * lift, a + (b - a) * t1 + n * lift
        parts.append(plate([(p[0], p[1], z0), (p[0], p[1], z1), (q[0], q[1], z1 * .97), (q[0], q[1], z0 * .97)], col, cls, up=(n[0], n[1], 0)))
    pane(.04, .97, -w * .445, w * .445, "20282a", .004, S.RUBBER)
    pane(.09, .92, -w * .425, -w * .015, "2b3f46", .008, S.GLASS)
    pane(.09, .92, w * .015, w * .425, "2b3f46", .008, S.GLASS)
    for z in (-w * .22, w * .22):
        p, q = a + (b - a) * .10 + n * .02, a + (b - a) * .62 + n * .02
        parts.append(rod((p[0], p[1], z), (q[0], q[1], z + .16), .008, "17181a", S.RUBBER, 4, False))
    for s in (-1, 1):
        y0, y1 = .52 * h, .88 * h
        win = [(l * .20, y0), (l - .16, y0), (l - .26, y1), (l * .20, y1)]
        for grow, col, lift, cls in ((1.0, "20282a", .004, S.RUBBER), (.88, "2b3f46", .008, S.GLASS)):
            c = np.mean(win, 0)
            q = [c + (np.array(v) - c) * grow for v in win]
            parts.append(plate([(v[0], v[1], s * (zz(v[1]) + lift)) for v in q], col, cls, up=(0, 0, s)))
        for u in (l * .15, l - .09):
            parts.append(chip(.012, h * .86, .006, color * .3, S.RUBBER, (u, h * .47, s * (w / 2 + .001))))
        parts.append(chip(.12, .025, .025, "9a9a92", S.METAL, (l * .27, .43 * h, s * (w / 2 + .012))))
        parts.append(rod((l - .10, .82 * h, s * (w / 2 - .02)), (l + .05, .80 * h, s * (w / 2 + .10)), .012, "2b2d2e", S.METAL, 4, False))
        parts.append(box(.05, .26, .14, "2b2d2e", S.RUBBER, (l + .05, .72 * h, s * (w / 2 + .09)), .015, floor=False))
        parts.append(chip(.45, .03, .16, "3a3d3e", S.METAL, (l * .45, -.12, s * (w / 2 - .10))))
        parts.append(S.place(lathe([(.10, 0), (.105, .03), (.085, .04), (0, .02)], 12, np.array([tone("8e8f88")] * 2 + [tone("e2dac2")] * 2), S.GLASS, axis="x"), (l - .012, .17 * h, s * w * .36)))
        parts.append(chip(.02, .06, .10, "b8702c", S.PAINT, (l + .004, .27 * h, s * w * .40)))
    parts.append(chip(.014, .16 * h, w * .52, "1d2022", S.RUBBER, (l + .004, .20 * h, 0)))
    parts += [chip(.02, .014, w * .52, "8e8f88", S.METAL, (l + .010, (.145 + .037 * i) * h, 0)) for i in range(4)]
    parts.append(chip(.014, .05 * h, w * .80, trim, S.PAINT, (l + .004, .36 * h, 0)))
    parts.append(box(.16, .17, w * .99, "3b3f40", S.METAL, (l + .04, -.05, 0), .03, floor=False))
    parts.append(chip(.012, .10, .42, "4a5f7a", S.PAINT, (l + .126, -.05, 0)))
    parts.append(box(.16, .035, w * .84, color * .8, S.PAINT, (l - .22, h + .005, 0), .012, 0, 0, -.12, False))
    if sign:
        for s in (-1, 1):
            parts.append(glyphs((l * (.29 if s < 0 else .29 + .42), h * .20, s * (w / 2)), (-s, 0, 0) if s > 0 else (1, 0, 0), (0, 1, 0), (0, 0, s), .19, sign, 1.25))
    return S.join(parts)


def running(x, w, axles, r, deck, seed):
    """大梁、轮子、挡泥板、备胎、油箱。"""
    rng = np.random.default_rng(seed + 5)
    parts = [chip(x * .97, .14, .10, "2f3233", S.METAL, (0, deck - .10, s * w * .22), floor=False) for s in (-1, 1)]
    for u in np.linspace(-.42, .38, 5):
        parts.append(chip(.08, .10, w * .62, "2f3233", S.METAL, (u * x, deck - .11, 0), floor=False))
    wheel = tyre_wheel(r, .26)
    for u in axles:
        parts.append(rod((u, r, -w * .40), (u, r, w * .40), .05, "26282a", S.METAL, 6, False))
        for s in (-1, 1):
            parts.append(S.place(S.place(wheel, roll=rng.uniform(0, TAU)), (u, r, s * (w / 2 - .15)), 1.0, 0 if s > 0 else math.pi))
            if deck - r * 2 > .02:
                parts.append(chip(.05, deck - r * .9, .26, "202224", S.RUBBER, (u - r - .06, r * .9 + (deck - r * .9) / 2, s * (w / 2 - .15)), floor=False))
    parts.append(box(.62, .30, .30, "4a4f50", S.METAL, (axles[-1] - (axles[-1] - axles[0]) * .42, deck - .28, -(w / 2 - .22)), .05, floor=False))
    return parts


def tanker(size, seed):
    """油罐车：圆罐上带走道和三只人孔，侧面盘着管子，罐尾一圈反光漆。"""
    x, y, z = size
    rng = np.random.default_rng(seed)
    deck, col = .82, tone("b58a45", rng, .04)
    parts = running(x, z, (-x * .33, x * .30), .42, deck, seed)
    parts.append(S.place(cab(1.32, z * .97, y * .97 - .62, col, "9a4335", seed, "7a3a2e"), (x / 2 - 1.42, .62, 0)))
    r = (y - deck - .10) / 2 * .97
    l = x - 1.62
    for q in vessel(l, r, tone("a8764a", rng, .04), seed % 40, 22, 3):
        q = S.place(q, (0, 0, 0), (1, 1, min(z * .485 / r, 1.18)))
        parts.append(S.place(q, (-x / 2 + l / 2 + .04, deck + .04 + r, 0)))
    top, c = deck + .04 + 2 * r, -x / 2 + l / 2 + .04
    parts.append(chip(l * .84, .03, .52, "6b6d69", S.METAL, (c, top + .005, 0)))
    for u in (-.30, 0, .30):
        parts.append(S.place(lathe([(.19, 0), (.19, .07), (.21, .07), (.21, .10), (0, .115)], 14, tone("5f6a68"), S.METAL), (c + u * l, top - .02, 0)))
    for u in (-.36, 0, .36):
        parts.append(box(.16, .16, z * .72, "3a3d3e", S.METAL, (c + u * l, deck + .02, 0), .02))
    for s in (-1, 1):
        parts.append(rod((c - l * .40, deck + .10, s * (z / 2 - .07)), (c + l * .30, deck + .10, s * (z / 2 - .07)), .045, "3a3d3e", S.RUBBER, 7))
    parts.append(glyphs((c - l * .16, deck + r * .72, -(z * .487)), (1, 0, 0), (0, 1, .0), (0, 0, -1), .52, "ddd0ac", 1.2))
    for q in (-.18, .18):                                           # 罐尾爬梯
        parts.append(rod((-x / 2 + .06, deck - .1, q), (-x / 2 + .10, top, q), .016, "6b6d69", S.METAL, 5))
    for i in range(6):
        parts.append(rod((-x / 2 + .07, deck + .05 + i * r * .36, -.18), (-x / 2 + .07, deck + .05 + i * r * .36, .18), .012, "6b6d69", S.METAL, 4, False))
    return tidy(grime(rust(S.join(parts), seed % 30, .3, S.PAINT), .9, .55), size, 1.03)


def cage_truck(size, seed):
    """运兽的笼车：铁栏厢子，厢顶横梁上卷着篷布，栏里垫着草。"""
    from moonwatch_art4_kinds import mound
    x, y, z = size
    rng = np.random.default_rng(seed)
    deck, col = .78, tone("4c6860", rng, .05)
    parts = running(x, z, (-x * .32, x * .31), .38, deck, seed)
    parts.append(S.place(cab(1.25, z * .97, y * .97 - .58, tone("b3a184", rng, .04), "4c6860", seed, "4c6860"), (x / 2 - 1.35, .58, 0)))
    l = x - 1.55
    c, top = -x / 2 + l / 2 + .03, y * .965
    parts.append(box(l, .12, z * .985, col * .7, S.PAINT, (c, deck, 0), .015))
    parts.append(chip(l * .95, top - deck - .30, z * .82, "151a19", S.RUBBER, (c, deck + (top - deck) * .46, 0)))
    for s in (-1, 1):
        for u in np.linspace(-.485, .485, 5):
            parts.append(box(.075, top - deck, .075, col, S.PAINT, (c + u * l, deck + (top - deck) / 2, s * z * .46), .012))
        for u in np.linspace(-.44, .44, 14):
            parts.append(rod((c + u * l, deck + .05, s * z * .462), (c + u * l, top - .06, s * z * .462), .014, "8d938c", S.METAL, 5, False))
        for h in (.30, .66):
            parts.append(chip(l, .05, .035, col, S.PAINT, (c, deck + (top - deck) * h, s * z * .47)))
        parts.append(chip(l, .20, .03, col * .9, S.PAINT, (c, deck + .14, s * z * .475)))
        parts.append(chip(l * 1.0, .08, .08, col, S.PAINT, (c, top - .04, s * z * .46)))
        q = mound(int(rng.integers(6)), S.STRAW)
        parts.append(S.place(q._replace(tint=np.clip(q.tint * tone("a3905f"), 0, 1)), (c - l * .1, deck + .05, s * z * .40), (l * .8, .16, .28)))
    for u in np.linspace(-.485, .485, 5):
        parts.append(box(.075, .07, z * .96, col, S.PAINT, (c + u * l, top - .03, 0), .012))
    for q in np.linspace(-.40, .40, 9):
        parts.append(rod((-x / 2 + .05, deck + .05, q * z), (-x / 2 + .05, top - .06, q * z), .014, "8d938c", S.METAL, 5, False))
    parts.append(chip(l * .97, .015, z * .52, tone("77704f", rng, .05), S.FABRIC, (c, top + .015, -z * .16)))
    roll = lathe([(0, -l * .49), (.10, -l * .485), (.115, -l * .3), (.105, 0), (.115, l * .3), (.10, l * .485), (0, l * .49)], 10, tone("77704f", rng, .05), S.FABRIC, axis="x", angle=60, shade=(.5, 1, 1.05, .9, 1.05, 1, .5))
    parts.append(S.place(roll, (c, top - .01, z * .12)))
    for u in (-.3, .02, .32):
        parts.append(S.place(lathe([(.118, -.016), (.128, 0), (.118, .016)], 10, tone("4a4336"), S.STRAW, axis="x"), (c + u * l, top - .01, z * .12)))
    return tidy(grime(rust(S.join(parts), seed % 30, .28, S.PAINT), .85, .5), size, 1.03)


def dump_truck(size, seed):
    """装满熟料、盖平篷布的翻斗车。顶面是能站人的平台，高度和范围照原样。"""
    x, y, z = size
    rng = np.random.default_rng(seed)
    deck, col = .84, tone("9a5a38", rng, .04)
    parts = running(x, z, (-x * .34, -x * .10, x * .32), .42, deck, seed)
    parts.append(S.place(cab(1.18, z * .95, y - .62 - .06, col, "c79b40", seed), (x / 2 - 1.26, .60, 0)))
    l = x - 1.36
    c = -x / 2 + l / 2 + .02
    h = y - .07
    side = np.stack([np.stack([[-l / 2 + .10, deck, s * z * .44], [l / 2 - .02, deck, s * z * .44]]) + [c, 0, 0] for s in (-1, 1)])
    for s in (-1, 1):
        parts.append(sheet(np.stack([side[(s + 1) // 2], side[(s + 1) // 2] * [1, 0, 1] + [0, h, s * z * .05]]), col * .95, S.PAINT, up=(0, 0, s)))
        for u in np.linspace(-.46, .46, 7):
            parts.append(chip(.07, h - deck, .06, col * .78, S.PAINT, (c + u * l, (h + deck) / 2, s * z * .478), 0, s * .046, 0, False))
        parts.append(chip(l, .09, .09, col * .86, S.PAINT, (c, deck + .04, s * z * .45), floor=False))
    for e in (-1, 1):
        parts.append(plate([(c + e * (l / 2 - .02), deck, -z * .44), (c + e * (l / 2 - .02), deck, z * .44), (c + e * (l / 2 - .02), h, z * .49), (c + e * (l / 2 - .02), h, -z * .49)], col * .85, S.PAINT, up=(e, 0, 0)))
    # 篷布：顶面平整，四周垂下一截、打褶
    can = tone("6d8086", rng, .04)
    a = np.array([(-x / 2, -z / 2), (x / 2, -z / 2), (x / 2, z / 2), (-x / 2, z / 2)])
    per = np.concatenate([a[i] + (a[(i + 1) % 4] - a[i]) * np.linspace(0, 1, (22 if i % 2 == 0 else 11), endpoint=False)[:, None] for i in range(4)])
    k = np.arange(len(per))
    fold = .5 + .5 * np.sin(k * 1.9 + seed)
    ring = lambda drop, inset: np.stack([per[:, 0] * (1 - inset * fold), y - drop, per[:, 1] * (1 - inset * 2 * fold)], -1)
    rim = np.stack([ring(np.zeros(len(k)), 0), ring(np.full(len(k), .05), -.002), ring(.20 + .06 * fold, .012)])
    parts.append(sheet(rim, can * np.stack([np.ones(len(k)), .85 + .2 * fold, .6 + .3 * fold])[..., None], S.FABRIC, away=(0, y - .1, 0), around=True, angle=50))
    U, Vv = np.meshgrid(np.linspace(-1, 1, 12), np.linspace(-1, 1, 7))
    top = np.stack([U * x / 2, np.full(U.shape, y), Vv * z / 2], -1)
    patch = .92 + .10 * np.sin(U * 6 + seed) * np.cos(Vv * 4)
    parts.append(sheet(top, can * patch[..., None], S.FABRIC, up=(0, 1, 0)))
    for u in (-.30, .05, .36):
        parts.append(chip(.03, .006, z * .99, "b7a988", S.STRAW, (u * x, y + .003, 0)))
    for q in (-.17, .17):                                           # 上车顶的梯子
        parts.append(rod((q - .1, .05, -z / 2 - .0), (q - .1, y - .02, -z / 2 + .0), .020, "8a6a48", S.WOOD, 5))
    for i in range(7):
        parts.append(rod((-.27, .22 + i * .31, -z / 2), (.07, .22 + i * .31, -z / 2), .016, "8a6a48", S.WOOD, 5, False))
    return tidy(grime(rust(S.join(parts), seed % 30, .25, S.PAINT), .95, .55), size, (1.02, 1.004, 1.03))


def log_truck(size, seed):
    """拉木头的卡车：三层原木用铁链勒着，两侧立着粗木桩。"""
    from moonwatch_art4_kinds import log, paint
    x, y, z = size
    rng = np.random.default_rng(seed)
    deck, col = 1.02, tone("b58a45", rng, .04)
    parts = running(x, z, (-x * .36, -x * .235, x * .36), .48, deck, seed)
    parts.append(S.place(cab(1.62, z * .95, y * .955 - .72, col, "55704e", seed, "4e5a3c"), (x / 2 - 1.74, .72, 0)))
    l = x - 2.0
    c = -x / 2 + l / 2 + .02
    parts.append(box(l, .12, z * .95, "4a3a2c", S.PLANKS, (c, deck, 0), .015))
    r = (y - deck - .10) / 5.6
    k = 0
    for row, n in enumerate((4, 3, 2)):
        for i in range(n):
            q = paint(log(int(rng.integers(10)), 10, 4), pick(rng, ("6a5140", "755a44", "5d4a3b")), .08, rng)
            d = 2 * r * rng.uniform(.95, 1.0)
            parts.append(S.place(q, (c + rng.normal(0, .08), deck + .07 + r + row * r * 1.74, (i - (n - 1) / 2) * 2 * r), (l * rng.uniform(.95, .99), d, d)))
    for u in (-.36, 0, .36):
        for s in (-1, 1):
            parts.append(box(.13, y - deck - .22, .13, "6d4a34", S.WOOD, (c + u * l, deck + (y - deck - .22) / 2, s * z * .455), .015, 0, 0, 0))
        spots = [((i - (n - 1) / 2) * 2 * r, deck + .07 + r + row * r * 1.74, True) for row, n in enumerate((4, 3, 2)) for i in range(n)]
        parts.append(strap(spots, r, c + (u + .10) * l, "4a4744"))
    parts.append(chip(.08, y * .30, z * .80, "3f4a40", S.METAL, (x / 2 - 1.86, deck + y * .15 + .1, 0)))
    return tidy(grime(rust(S.join(parts), seed % 30, .25, S.PAINT), 1.0, .55), size, 1.03)


def form_truck(size, seed):
    """衬砌用的钢模台车：弧形钢模板一格格的加劲肋，底下门架、丝杠撑和小铁轮。"""
    x, y, z = size
    rng = np.random.default_rng(seed)
    steel, frame, parts = tone("7c8a80", rng, .05), tone("8a4a35", rng, .05), []
    a = np.linspace(math.radians(8), math.radians(172), 15)
    rz, ry, cy = z / 2 * .985, y * .40, y * .59
    for k, col, cls, s in ((1.0, steel, S.METAL, 1), (.95, steel * .35, S.RUST, -1)):
        u = np.linspace(-x / 2 + .04, x / 2 - .04, 9)
        g = np.stack([np.stack([np.full(15, v), cy + np.sin(a) * ry * k, np.cos(a) * rz * k], -1) for v in u])
        parts.append(sheet(g, col, cls, away=(0, cy, 0), angle=30) if s > 0 else sheet(g, col, cls, up=(0, -1, 0), angle=30))
    for v in np.linspace(-x / 2 + .06, x / 2 - .06, 7):              # 环向肋
        g = np.stack([np.stack([np.full(15, v + e), cy + np.sin(a) * (ry + d), np.cos(a) * (rz * .985 + d)], -1) for e, d in ((-.035, 0), (-.035, .03), (.035, .03), (.035, 0))])
        parts.append(sheet(g, steel * 1.12, S.METAL, away=(v, cy, 0), angle=40))
    for t in a[1:-1:3]:
        parts.append(chip(x * .97, .03, .05, steel * .9, S.METAL, (0, cy + math.sin(t) * (ry + .012), math.cos(t) * (rz * .985 + .012)), 0, math.pi / 2 - t))
    deck = .42
    parts.append(chip(x * .94, .05, z * .60, "6d5742", S.PLANKS, (0, deck + .08, 0)))
    for s in (-1, 1):
        parts.append(box(x * .97, .14, .12, frame, S.PAINT, (0, deck, s * z * .33), .015, floor=False))
        for u in (-.42, 0, .42):
            parts.append(box(.13, cy - deck + .10, .11, frame, S.PAINT, (u * x, deck + (cy - deck) / 2, s * z * .33), .015))
            parts.append(rod((u * x + .12, deck + .20, s * z * .33), (u * x + .12, cy + ry * .28, s * z * .455), .028, "9a8a4a", S.METAL, 6))
            parts.append(rod((u * x, cy - .02, s * z * .33), (u * x, cy + ry * .80, s * z * .14), .032, frame, S.PAINT, 6))
        for u in (-.40, .40):
            parts.append(S.place(tyre_wheel(.16, .10, 12), (u * x, .16, s * z * .36), 1.0, 0 if s > 0 else math.pi))
            parts.append(box(.26, .16, .14, frame * .8, S.PAINT, (u * x, .30, s * z * .335), .015, floor=False))
    for u in (-.42, 0, .42):
        parts.append(box(.12, .12, z * .66, frame, S.PAINT, (u * x, cy, 0), .015, floor=False))
    return tidy(grime(rust(S.join(parts), seed % 30, .35), .5, .5), size, 1.02)


BUILD = {
    "预制涵管": culvert, "钢管捆": steel_pipes, "脚手管捆": scaffold_pipes, "水泥电杆垛": poles, "半埋的钢管": buried_pipe, "废电线杆": fallen_pole, "倒伏的信号杆": signal_pole, "被风吹倒的气象杆": weather_mast,
    "护坡石笼": gabion, "防兽网卷": net_roll, "油桶垒的掩体": drum_wall, "水缸": urn, "腌菜缸": pickle_jar, "自动售货机": vending, "旧冰柜": freezer, "带轮器材柜": locker, "树皮堆": bark_heap, "竹筏": raft,
    "布景板（画着月亮）": backdrop, "花池（种着葱）": scallions, "油罐拖车": tanker, "运兽笼车": cage_truck, "翻斗车": dump_truck, "运材卡车": log_truck, "钢模台车": form_truck,
}
