"""切图过场的登云码头小景：石板路走到尽头，边上一溜压边石，草和花往外探；右边一根系缆桩，绳子牵向画面外的船，桩上蹲着白鸽，脚边搁一盏风晶灯笼。

过场镜头离鸭子只有 5.66 m、贴着地看（岛上的镜头在 45 m 外俯视），岛上那套地皮近看不够用，这里单独造一小块：石板、草叶都是真网格。
坐标以鸭子脚下为原点、镜头在 +z：画面右边是 -x，云海在 -z。16:9 能看到 z 从 -1.1 到 2.1；更宽的屏两边接栏杆。
产物 out/curtain/curtain__<材质>.bytes，由 run_surface.py --curtain 打成 Assets/arenas/skyisland_curtain。
"""
import sys
from pathlib import Path

import numpy as np
import shapely.geometry as sg
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import kit  # noqa: E402
import leaves  # noqa: E402
import masonry  # noqa: E402
import plants  # noqa: E402
from carpentry import seed, sweep  # noqa: E402
from geo import unit  # noqa: E402

FOLDER = geo.OUT / "curtain"
X, Y, Z = np.eye(3)
WAVE = geo.Noise(seed("curtain edge"))


def lip(x):
    """岛沿：路尽头最靠外，两边往回收。"""
    x = np.asarray(x, float)
    return -1.06 + .040 * np.abs(x - .1) ** 1.35 + .10 * WAVE.at(x / 1.3, 3.0) + .035 * WAVE.at(x / .31, 9.0)


def side(x):
    """离石板路多远（米），路里是负的。"""
    x = np.asarray(x, float)
    return np.maximum(-1.62 - x, x - 2.02)


def stand(rng, n, lean=.45, sway=.35):
    """站着的草：过场镜头是平视的，叶片直立、面朝镜头，左右前后都有点歪。"""
    turn = rng.normal(0, .50, n)
    right = np.stack([-np.cos(turn), np.zeros(n), np.sin(turn)], -1)
    up = unit(Y + right * np.sin(rng.normal(0, sway * .62, n))[:, None] + Z * rng.normal(-.03, .16, n)[:, None])
    right = unit(right - up * (right * up).sum(1, keepdims=True))
    return right, up, unit(Y * .9 + Z * .35 + rng.normal(0, .14, (n, 3)))


plants.stand, plants.EAST, plants.EYE = stand, -X, unit(np.array([0, .35, 1.])) * 3.0

# 近看用的叶片图集：只画用到的几格，每格比岛上那张大一倍
SHEET, SIZE = {"clump0": (0, 0, 1), "clump1": (1, 0, 1), "clump2": (2, 0, 1), "five": (0, 1, 1), "daisy": (1, 1, 1), "fern0": (2, 1, 1), "spike": (3, 0, 2)}, 512


def sheet():
    full = np.zeros((SIZE * 2, SIZE * 4, 4))
    for name, (c, r, h) in SHEET.items():
        buf = leaves.cell(name)
        step = buf.shape[1] // SIZE
        assert buf.shape[:2] == (SIZE * step * h, SIZE * step), name
        alpha = buf[..., 3:4]
        small = np.concatenate([buf[..., :3] * alpha, alpha], -1).reshape(SIZE * h, step, SIZE, step, 4).mean((1, 3))
        small[..., :3] /= np.maximum(small[..., 3:4], 1e-4)
        full[r * SIZE:(r + h) * SIZE, c * SIZE:(c + 1) * SIZE] = leaves.bleed(small)
    Image.fromarray((np.clip(full, 0, 1) * 255 + .5).astype(np.uint8)).save(FOLDER / "atlas.png")


def box(name):
    c, r, h = SHEET[name]
    p = 3 / SIZE
    return (c + p) / 4, 1 - (r + h - p) / 2, (c + 1 - p) / 4, 1 - (r + p) / 2


leaves.uv = box


def ground(k):
    """石板底下的土和两边的草皮：草丛之间露得出来的只有一点。"""
    x, z = np.meshgrid(np.arange(-9, 10.01, .14), np.linspace(0, 1, 46) ** 1.25, indexing="ij")
    z = lip(x) + z * (5.6 - lip(x))
    grass = np.clip(side(x) / .35, 0, 1)
    y = -.055 + grass * (.070 + .030 * WAVE.at(x / .9, z / .9)) + .012 * WAVE.at(x / .2, z / .2)
    y = y + (1 - grass) * .074 * np.clip((-.58 - z) / .10, 0, 1)      # 压边石底下的土垫高：石缝里看见的是土，不是天
    y = y - .22 * np.exp(-(z - lip(x)) / .045)                      # 沿口往下圆过去
    p = np.stack([x, y, z], -1)
    n = np.cross(np.gradient(p, axis=1), np.gradient(p, axis=0))
    n = unit(n * np.sign(n[..., 1:2]))
    i = (np.arange(x.shape[0] - 1)[:, None] * x.shape[1] + np.arange(x.shape[1] - 1)).reshape(-1)
    w = x.shape[1]
    t = np.concatenate([np.stack([i, i + 1, i + w], -1), np.stack([i + 1, i + w + 1, i + w], -1)])
    q = p.reshape(-1, 3)
    if np.cross(q[t[0, 1]] - q[t[0, 0]], q[t[0, 2]] - q[t[0, 0]])[1] < 0:
        t = t[:, ::-1]
    tint = np.array((.92, .84, .74)) * (1 - grass[..., None]) + np.array((.46, .62, .26)) * grass[..., None]
    k.add("soil", q, n.reshape(-1, 3), t, tint.reshape(-1, 3), (.62 + .25 * (1 - grass)).reshape(-1), uv=q[:, [0, 2]] / 2.4)


def paving(k):
    """路面散铺大石板；尽头横着一溜压边石，高出半掌，角上缺了一块。"""
    pile = masonry.Pile("curtain")
    zs = np.linspace(5.4, -.66, 26)
    left, right = 2.02 + .11 * WAVE.at(zs / .8, 21.0), -1.62 + .11 * WAVE.at(zs / .8, 33.0)
    area = sg.Polygon(list(zip(left, zs)) + list(zip(right[::-1], zs[::-1]))).buffer(0)
    masonry.crazy(pile, area, 0.0, .66, "curtain path", base=(1.04, 1.0, .92), gap=.014, bevel=.026, drop=.050, moss=.34, sink=.010, spread=.13)
    k.joints = np.concatenate([v["p"][: (len(v) - 1) // 2].astype(float) for v, _, _ in pile.rows])         # 石板外缘的角点：缝都在这儿
    rng = np.random.default_rng(seed("curtain kerb"))
    x = -2.02
    row = 0
    while x < 2.30:
        long = rng.uniform(.56, .92)
        z0 = float(lip(x + long / 2)) + .02
        top = .058 + rng.normal(0, .009)
        ring = [(x + .012, z0 + rng.normal(0, .012)), (x + long - .012, z0 + rng.normal(0, .012)), (x + long - .012, -.665 + rng.normal(0, .010)), (x + .012, -.665 + rng.normal(0, .010))]
        if row == 4:                                                # 缺角的一块
            ring = [ring[0], (ring[1][0] - .19, ring[1][1]), (ring[1][0], ring[1][1] + .15), ring[2], ring[3]]
        masonry.slabs(pile, sg.Polygon(ring), top, ("curtain kerb", row), base=(1.12, 1.08, .99), gap=.004, bevel=.038, drop=.20, moss=.42, sink=.0, spread=.09)
        x += long
        row += 1
    k.parts.setdefault("stone", []).extend((v, t) for v, t, _ in pile.rows)
    for at, size, color in (((2.44, .0, -.50), .17, (.62, .57, .47)), ((2.72, .0, -.30), .11, (.56, .52, .44)), ((3.34, .02, .10), .25, (.60, .55, .45)), ((-2.02, .0, .30), .15, (.62, .57, .47)), ((-2.30, .02, 1.05), .21, (.58, .54, .45)), ((2.30, .0, 1.25), .10, (.62, .57, .47))):
        kit.stone(k, at, size, color, .62)


def meadow(k):
    """两边的草：外沿一排最高，逆着光；花成片，不均匀撒。"""
    rng = np.random.default_rng(seed("curtain meadow"))
    n = 15000
    at = np.stack([rng.uniform(-8.6, 9.6, n), np.full(n, .0), rng.uniform(-1.3, 4.6, n)], -1)
    back = at[:, 2] - lip(at[:, 0])
    s = side(at[:, 0])
    thick = np.clip(s / .30 + .25, 0, 1) * np.clip(1.2 - np.maximum(at[:, 2] - 2.4, 0) / 2.2, .15, 1)
    ok = (back > -.02) & (s > -.06) & (rng.random(n) < thick * .62)
    ok &= ~((np.abs(at[:, 0] - BOLLARD[0]) < .24) & (at[:, 2] > BOLLARD[2] - .22) & (at[:, 2] < BOLLARD[2] + .50))
    at, back, s = at[ok], back[ok], s[ok]
    at[:, 1] = .010 * np.clip(s / .35, 0, 1) - .015
    edge = back < .26
    tall = np.clip(s / 1.1, .35, 1)
    for low, high, pick in ((.12, .22, tall < .55), (.20, .36, (tall >= .55) & ~edge), (.26, .50, (tall >= .55) & edge)):
        plants.clumps(k.bag, at[pick], low, high, "sedge", .13)
    # 石板缝和压边石脚下冒出来的几撮
    q = k.joints[rng.permutation(len(k.joints))[:120]] * (1, 0, 1) + (0, -.030, 0)
    q = q[(np.hypot(q[:, 0], q[:, 2]) > .62) & (np.hypot(q[:, 0] - LANTERN[0], q[:, 2] - LANTERN[2] - .25) > .34) & (q[:, 2] < 3.2)]
    gone = np.array([(np.linalg.norm(q[:i, [0, 2]] - q[i, [0, 2]], axis=1) < .34).any() for i in range(len(q))])
    q = q[~gone][:17]
    for spread, share, low, high in (((0, 0, 0), 1, .035, .125), ((.05, 0, .02), .7, .03, .10), ((-.045, 0, -.02), .45, .03, .075)):
        plants.clumps(k.bag, (q + spread)[rng.random(len(q)) < share], low, high, "sedge", 0)
    q = np.stack([rng.uniform(-2.0, 2.3, 44), np.full(44, .0), np.zeros(44)], -1)
    q[:, 2] = lip(q[:, 0]) + rng.uniform(-.02, .05, 44)
    plants.clumps(k.bag, q[rng.random(44) < .60], .10, .20, "sedge", .06)
    patch = geo.Noise(seed("curtain flowers"))
    for cell, palette, many, size, cut, shift in (("five", "daisy", 900, .40, .02, 0.0), ("five", "yellow", 420, .36, .14, 7.0), ("daisy", "daisy", 520, .44, .06, 15.0), ("spike", "lavender", 420, .60, .04, 23.0)):
        q = np.stack([rng.uniform(-8, 9, many), np.full(many, .0), rng.uniform(-1.1, 2.6, many)], -1)
        good = (side(q[:, 0]) > (.55 if cell == "spike" else .10)) & (q[:, 2] - lip(q[:, 0]) > .02) & (patch.at(q[:, 0] / .85 + shift, q[:, 2] / .85) > cut)
        good &= np.hypot(q[:, 0] - BOLLARD[0], q[:, 2] - BOLLARD[2]) > .32
        plants.flowers(k.bag, q[good], cell, palette, size)


BOLLARD, LANTERN = np.array([-1.50, .0, -.44]), np.array([-.96, .004, -.50])


def line(k, path, r, key, lay=.15):
    """三股拧成的缆绳：每股绕着芯子走螺旋。"""
    path = np.asarray(path, float)
    along = np.r_[0, np.cumsum(np.linalg.norm(np.diff(path, axis=0), axis=1))]
    s = np.arange(0, along[-1], lay / 7)
    c = np.stack([np.interp(s, along, path[:, i]) for i in range(3)], -1)
    d = unit(np.gradient(c, axis=0))
    a = unit(np.cross(d, np.where(np.abs(d[:, 1:2]) > .9, X, Y)))
    b = np.cross(d, a)
    rng = np.random.default_rng(seed(key))
    for j in range(3):
        turn = s / lay * 2 * np.pi + j * 2 * np.pi / 3
        strand = c + (a * np.cos(turn)[:, None] + b * np.sin(turn)[:, None]) * r * .50
        sweep(k.pile, strand, r * .60, "rope", (key, j), 6, tint=np.array((1.62, 1.44, 1.02)) * rng.uniform(.90, 1.06), every=lay / 7)


def mooring(k):
    """系缆桩：矮墩墩一截老木头，顶上包铜；缆绳绕五圈，一头牵出画面，剩下的盘在地上。"""
    dark = np.array(kit.WOOD["dark"])
    at = BOLLARD
    sweep(k.pile, [tuple(at + (0, -.12, 0)), tuple(at + (0, .10, 0)), tuple(at + (0, .35, 0))], (.150, .138, .128), "Sky_WoodDark", "curtain bollard", 16, tint=dark * 1.12, every=.09)
    brass, deep = np.array((1.34, .98, .46)), np.array((.86, .60, .30))
    kit.limbs(k, at + (0, .345, 0), at + (0, .385, 0), .146, .138, brass, 22, "metal")
    kit.limbs(k, at + (0, .385, 0), at + (0, .400, 0), .138, .104, brass * 1.06, 22, "metal")
    for i in range(8):
        a = i / 8 * 2 * np.pi + .2
        spot = at + np.array([np.cos(a) * .146, .365, np.sin(a) * .146])
        q, m, t = kit.skin(lambda p: kit.ball(p, spot, (.012, .012, .012)), spot - .02, spot + .02, .006)
        k.add("metal", q, m, t, deep)
    turn = np.linspace(0, 5.35 * 2 * np.pi, 150)                      # 绕桩
    y = .085 + turn / (2 * np.pi) * .041
    coil = np.stack([at[0] + np.cos(turn + 1.2) * .163, y, at[2] + np.sin(turn + 1.2) * .163], -1)
    line(k, coil, .021, "curtain wrap")
    start = coil[-1]
    end = np.array([-5.4, .62, -2.9])
    u = np.linspace(0, 1, 60)[:, None]
    line(k, start + (end - start) * u - Y * (4 * u * (1 - u) * .34), .021, "curtain mooring")
    ring = np.linspace(0, 3.6 * 2 * np.pi, 170)                       # 盘在地上的一圈圈
    r = .115 + ring / ring[-1] * .125
    here = np.array([-1.34, .022, .34])
    flat = np.stack([here[0] + np.cos(ring) * r, np.full(170, here[1]) + .004 * np.sin(ring * 3), here[2] + np.sin(ring) * r * .96], -1)
    top = np.linspace(0, 2.3 * 2 * np.pi, 110)
    r2 = .215 - top / top[-1] * .085
    upper = np.stack([here[0] + .012 + np.cos(top + 1) * r2, np.full(110, here[1] + .040), here[2] + np.sin(top + 1) * r2 * .96], -1)
    line(k, flat, .021, "curtain coil")
    line(k, upper, .021, "curtain coil top")
    tail = np.stack([upper[-1], upper[-1] + (.06, -.030, .13), upper[-1] + (.20, -.042, .20), upper[-1] + (.33, -.045, .16)])
    line(k, np.stack([np.interp(np.linspace(0, 3, 24), np.arange(4), tail[:, i]) for i in range(3)], -1), .021, "curtain tail")


def lantern(k):
    """搁在地上的灯笼：铜底座、四根细柱、斗笠似的盖，里面一枚亮着的风晶。"""
    at = LANTERN
    brass, deep = np.array((1.30, .94, .44)), np.array((.84, .58, .28))
    for y0, y1, r0, r1, c in ((.000, .022, .108, .108, deep), (.022, .046, .108, .088, brass), (.300, .314, .100, .112, brass), (.314, .322, .112, .112, deep), (.322, .352, .112, .062, brass), (.352, .372, .062, .030, brass * 1.05), (.372, .392, .022, .020, deep)):
        kit.limbs(k, at + (0, y0, 0), at + (0, y1, 0), r0, r1, c, 20, "metal")
    for i in range(6):
        a = i / 6 * 2 * np.pi + .30
        out = np.array([np.cos(a), 0, np.sin(a)])
        kit.tube(k, [at + out * .086 + (0, .040, 0), at + out * .094 + (0, .170, 0), at + out * .086 + (0, .305, 0)], .0068, deep * 1.1, 6)
    hoop = np.linspace(0, 2 * np.pi, 25)
    kit.tube(k, [at + np.array([np.cos(b) * .095, .172, np.sin(b) * .095]) for b in hoop], .0052, deep * 1.1, 6)
    kit.tube(k, [at + np.array([np.cos(b) * .040, .425 + np.sin(b) * .040, 0]) for b in hoop], .0065, brass, 7)
    kit.prism(k, at + (0, .150, 0), (3, 10, -4), .088, .128, .040, (1.22, .92, .44), (1.80, 1.54, 1.02), 1.0)
    kit.prism(k, at + (.030, .108, .018), (14, 0, -22), .046, .070, .020, (1.12, .84, .40), (1.66, 1.38, .90), .85)
    kit.prism(k, at + (-.028, .106, -.014), (-16, 0, 20), .042, .064, .019, (1.12, .84, .40), (1.66, 1.38, .90), .85)


def pigeon(k):
    """桩上蹲着的白鸽：借小件里那只，缩一点，望着云海。"""
    folder = geo.OUT / "mesh"
    turn, scale = kit.turned(y=196), .80
    for path in sorted(folder.glob("kit_pigeon__*.bytes")):
        v, subs = load(path)
        v = v.copy()
        v["p"] = (v["p"].astype(float) * scale) @ turn.T + BOLLARD + (0, .398, 0)
        v["n"][:, :3] = np.round(np.clip(v["n"][:, :3] / 127. @ turn.T, -1, 1) * 127)
        name = path.stem.split("__")[1]
        k.parts.setdefault("feather" if name == "stuff" else name, []).append((v, subs[0]))


def load(path):
    raw = path.read_bytes()
    count, subs = np.frombuffer(raw, "<i4", 2, 4)
    sizes = np.frombuffer(raw, "<i4", subs, 12)
    v = np.frombuffer(raw, geo.VERTEX, count, 12 + 4 * subs)
    t = np.frombuffer(raw, "<i4", sizes.sum(), 12 + 4 * subs + geo.VERTEX.itemsize * count)
    return v, [q.reshape(-1, 3) for q in np.split(t, np.cumsum(sizes)[:-1])]


def rails(k):
    """路口两边的栏杆：16:9 的画面里看不到，更宽的屏上接得住。"""
    oak = np.array(kit.WOOD["oak"])
    for way, first in ((-1, -2.62), (1, 4.52)):
        spots = [first + way * 1.55 * i for i in range(4)]
        posts = [np.array([x, 0, float(lip(x)) + .16]) for x in spots]
        for i, q in enumerate(posts):
            sweep(k.pile, [tuple(q - (0, .1, 0)), tuple(q + (0, .98, 0))], (.070, .060), "Sky_Wood", "curtain post%d%d" % (way, i), 10, tint=oak * (.94, 1.03, .90, 1.0)[i], every=.3)
            wind = np.linspace(0, 4.3 * 2 * np.pi, 110)
            if i > 1:
                continue
            line(k, q + np.stack([np.cos(wind) * .075, .735 + wind / (2 * np.pi) * .029, np.sin(wind) * .075], -1), .014, "curtain lash%d%d" % (way, i), .10)
        for high in (.42, .80):
            sweep(k.pile, [tuple(q + (0, high, 0)) for q in posts], (.040, .036, .040, .034), "Sky_Wood", "curtain rail%d%.1f" % (way, high), 8, tint=oak * .98, every=.4)


def main():
    k = kit.Kit("curtain")
    k.bag.rng = np.random.default_rng(seed("curtain bag"))
    ground(k)
    paving(k)
    mooring(k)
    lantern(k)
    rails(k)
    meadow(k)
    pigeon(k)
    k.parts["wood"] = [geo.merge([(v, t) for v, t, _ in k.pile.rows])] + k.parts.get("wood", [])
    k.pile.rows = []
    at, p, n, c, t, shade = (np.concatenate(q) for q in zip(*k.bag.cards))
    pick = np.argsort(-p[:, :, 2].mean(1))                            # 近的先画
    base = np.arange(len(pick))[:, None] * 4
    v = geo.pack(p[pick].reshape(-1, 3), n[pick].reshape(-1, 3), c[pick].reshape(-1, 4), t[pick].reshape(-1, 2), shade[pick].reshape(-1))
    k.parts["plant"] = [(v, np.concatenate([base + [0, 2, 1], base + [0, 3, 2]], 1).reshape(-1, 3))]
    FOLDER.mkdir(parents=True, exist_ok=True)
    sheet()
    for old in FOLDER.glob("*.bytes"):
        old.unlink()
    for name, chunks in sorted(k.parts.items()):
        v, t = geo.merge(chunks)
        print(name, geo.save("curtain__" + name, v, [t], FOLDER))


if __name__ == "__main__":
    main()
