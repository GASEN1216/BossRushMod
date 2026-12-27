# -*- coding: utf-8 -*-
"""潮闸镇灯塔塔身的贴图：整圈展开画一张，写到 ArtSource/Tidegate/surface/lighthouse/，同步脚本拷进作者工程的 Textures/Surface/。

  lighthouse_a   反照率
  lighthouse_s   法线 xy、粗糙度、凹处遮蔽（口径与 build_tidegate_surface.py 相同）

u = 绕塔一圈的角度（Unity 里 x = cos、z = sin，从 0 度起算），v = 塔身从 4.70 米高到走廊底 7.10 米：再往下是底屋，看不见塔身（作者工程 TidegateLightRoom.cs）。
原型的塔身是两种纯色的圆筒，离近了像塑料玩具。这里画成海边刷过好几遍漆的抹灰砖塔：
  漆晒褪了色、起皮剥落露出旧漆和灰泥，几处灰泥也掉了露出砖；走廊的铁托架往下淌锈，红漆化开的粉水染到下面的白漆上；
  窗台两角、裙顶泛水上头各有各的脏法。画痕迹的位置对着模型：窗、十二个托架在哪，水就从哪往下流。

用法：python -X utf8 tools/build_tidegate_lighthouse.py [--sheet 预览图.jpg]（约 25 秒）
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tidegate_curtain_textures import Near  # noqa: E402
from build_tidegate_surface import F, mix, save, srgb, step, to_linear, to_srgb  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Tidegate/surface/lighthouse"
FOOT, TOP, TALL = 2.0, 1.45, 4.88                                                     # 塔身下、上半径与高（米），与原型 makeLighthouse 一致
ROUND = 2 * np.pi * (FOOT + TOP) / 2                                                   # 半高处的周长
LOW = 2.48                                                                             # 图从这里开始（离塔脚几米），下面让底屋的裙顶挡着
BAND = .70                                                                             # 从走廊底往下数：白、红、白；最上头一段让走廊挡住，镜头里看得见的是红和白各一段
WINDOWS = ((.75, 3.335), (.0, 3.68))                                                   # 窗中心（一圈里的位置，离塔脚几米）：南、东
WINDOW = (.275, .425)                                                                  # 窗框半宽、半高
PATCHES = ((.700, 3.12, .30, 1.), (.850, 2.98, .34, 1.), (.930, 3.78, .25, .9), (.800, 3.80, .17, .6), (.610, 3.52, .27, .8), (.045, 3.06, .30, .9),  # 剥落的大块：位置、高、半径、掉到多深
           (.330, 3.22, .36, .8), (.215, 3.95, .30, .6), (.460, 3.30, .30, 1.))
SIZE, FINE = (1024, 256), 1280


def around(t, at):
    """离一圈里某个位置多远（米，带正负）。"""
    return ((t.U - at + .5) % 1 - .5) * t.m


def runs(t, rng, sources, colour_break):
    """一缕一缕往下淌的水痕：上头重、越往下越淡越细，走着走着会歪一点、断一截。sources = (位置, 起点高, 长, 半宽, 浓)。"""
    out = np.zeros((t.n, t.n), F)
    px = t.n / t.m
    for at, top, length, half, dose in sources:
        rows = slice(max(0, int((top - length) * px)), int(top * px) + 1)
        fall = np.clip((top - t.Y[rows]) / length, 0, 1)
        bend = .018 * np.sin(t.Y[rows] * rng.uniform(1.6, 3.4) + rng.uniform(0, 6.3)) + .006 * np.sin(t.Y[rows] * rng.uniform(9, 15) + rng.uniform(0, 6.3))
        d = ((t.U[rows] - at + .5) % 1 - .5) * t.m + bend * fall
        wide = half * (1.15 - .55 * fall)
        out[rows] = np.maximum(out[rows], dose * np.exp(-(d / wide) ** 2) * (1 - fall) ** 1.15 * step(0, .03, fall))
    return out * (.55 + .45 * colour_break)


def paint(t):
    px, rng = t.n / t.m, np.random.default_rng(8157)
    y = t.Y
    seen = step(.42, .20, np.abs((t.U - .83 + .5) % 1 - .5))                          # 朝着镜头和海的那半边，风吹雨打更狠

    # ---- 底子：抹灰，再往里是砖
    trowel, fine = t.band(.95, .22, (1.5, .8)), t.band(.05, .014)
    plaster = srgb("#a99f8e") * (.80 + .30 * t.cloud(.7, .03))[..., None]
    cols, rows = 45, 144
    u, v = (t.U + .003 * t.band(.4, .08) / t.m) * cols, (t.V + .0025 * t.band(.4, .08) / t.m) * rows
    course = np.floor(v).astype(int)
    u = u + (course % 2) * .5
    bx, by = u % 1, v % 1
    one = t.pick(np.floor(u).astype(int) % cols, course % rows, cols, rows, 3)
    joint = np.minimum(np.minimum(bx, 1 - bx) * .24, np.minimum(by, 1 - by) * .075) + .0018 * fine
    mortar = step(.0085, .0045, joint)
    brick = mix(srgb("#8d4c37"), srgb("#a8694c"), one[..., 0]) * (.78 + .34 * one[..., 1])[..., None]
    brick = mix(brick, srgb("#6d5a4c"), .6 * (one[..., 2] > .90))
    brick = mix(brick * (.90 + .16 * t.cloud(.2, .02))[..., None], srgb("#9d9382") * (.80 + .3 * t.cloud(.16, .02))[..., None], mortar)

    # ---- 漆：白底上刷红，红的边是人手刷的
    lap = t.band(.24, .05, (1, 9))                                                     # 刷子竖着走，一道深一道浅
    white = srgb("#ddd4c1") * (.93 + .09 * t.cloud(1.5, .12) + .012 * lap)[..., None]
    white = mix(white, srgb("#cbb993"), .42 * step(.52, .92, t.cloud(1.9, .3)))         # 发黄
    white = mix(white, srgb("#b9b4a7"), .38 * step(.55, .95, t.cloud(1.2, .10)))        # 发灰
    red = mix(srgb("#98301f"), srgb("#a94734"), t.cloud(1.4, .2))
    red = mix(red, srgb("#bd735d"), (.16 + .30 * seen) * step(.42, .95, t.cloud(1.7, .14)) + .10 * step(.6, 2.0, lap))  # 晒褪了、起粉
    red = red * (.95 + .016 * lap)[..., None]
    line = y + .0050 * t.band(1.6, .45) + .0016 * t.band(.16, .04)
    down = (TALL - line) / BAND
    which = np.clip(np.floor(down), 0, 8)
    cut = np.abs(down - np.round(down)) * BAND                                         # 离最近一条分色线多远
    is_red = np.where(which.astype(int) % 2 == 1, step(0, .004, cut), 0).astype(F)
    c = mix(white, red, is_red)
    old = mix(srgb("#cfc3a4"), srgb("#c98d6e"), is_red) * (.92 + .12 * t.cloud(.3, .03))[..., None]  # 上一遍漆

    # ---- 剥落：几大块有主有次，边上跟着一圈碎的；裙顶上沿溅水的地方掉得多
    splash = step(3.24, 2.90, y + .06 * t.band(.6, .10))
    ragged = t.cloud(.55, .012, .70) - .5
    big = np.full((t.n, t.n), -1., F)
    for at, high, r, depth in PATCHES:
        d = np.hypot(around(t, at) * .92, (y - high) * 1.08) / r
        big = np.maximum(big, (1 - d) * (.75 + .25 * depth))
    big = big + ragged * 1.15
    crumbs = t.cloud(.15, .012, .70) + .27 * step(-.70, .1, big) + .34 * (t.cloud(1.5, .22, .7) - .5) + .10 * splash + .08 * step(.07, .0, cut) + .04 * seen
    skin = np.maximum(step(.20, .235, big), step(1.035, 1.065, crumbs))                   # 面漆没了
    under = np.maximum(step(.30, .335, big), step(1.115, 1.145, crumbs))                # 旧漆也没了，见灰泥
    bare = step(.585, .615, big + .10 * (t.cloud(.12, .03) - .5))                       # 灰泥也掉了，见砖
    curl = np.clip((nd.gaussian_filter(skin, .010 * px, mode="wrap") - skin) * 2.4, 0, 1) * step(-.4, .8, t.band(.14, .04))  # 漆皮翘起来，边上发白
    crack = t.cracks(1.05, .0065, .30) * (1 - bare)

    # ---- 水往下带的脏
    breaks = step(-1.2, 1.0, t.band(.30, .05, (1, 5)))
    iron = []
    for k in range(12):                                                                # 走廊挑出去七十厘米，镜头里最上头一米看不见，水痕得够长
        iron.append((k / 12 + rng.normal(0, .03) / t.m, 4.66, rng.uniform(1.5, 3.7), rng.uniform(.024, .050), rng.uniform(.70, 1.)))
        for _ in range(rng.integers(2, 5)):
            iron.append((k / 12 + rng.normal(0, .075) / t.m, rng.uniform(4.45, 4.66), rng.uniform(.8, 2.4), rng.uniform(.008, .024), rng.uniform(.40, .9)))
    rust = runs(t, rng, iron, breaks)
    grime = [(rng.random(), rng.uniform(4.55, 4.85), rng.uniform(1.2, 4.2), rng.uniform(.014, .075), rng.uniform(.25, .75)) for _ in range(54)]
    for at, high in WINDOWS:
        for side in (-1, 1):
            grime += [(at + side * (WINDOW[0] + rng.uniform(-.04, .02)) / t.m, high - WINDOW[1] + .02, rng.uniform(.7, 1.3), rng.uniform(.020, .038), 1.) for _ in range(2)]
        grime += [(at + rng.uniform(-.2, .2) / t.m, high - WINDOW[1] + .02, rng.uniform(.25, .7), rng.uniform(.02, .05), .55) for _ in range(3)]
    grime = runs(t, rng, grime, breaks)
    bleed = [(rng.random(), TALL - 2 * BAND + rng.uniform(-.02, .03), rng.uniform(.10, .55), rng.uniform(.012, .050), rng.uniform(.35, .95)) for _ in range(74)]
    bleed = runs(t, rng, bleed, breaks) * (1 - is_red)                                 # 红漆化开的粉水，只染得到下面的白漆

    c = mix(c, c * srgb("#e3a08a"), bleed * .80)
    c = mix(c, old, skin)
    c = mix(c, plaster, under)
    c = mix(c, brick, bare)
    c = mix(c, srgb("#ece3d0"), curl * .42 * (1 - is_red * .35))
    c = mix(c, c * .52, crack * .75)
    c = mix(c, c * srgb("#8b8272"), grime * .72)
    c = mix(c, mix(srgb("#7d4425"), srgb("#a2643a"), t.cloud(.25, .03)), np.clip(rust * 1.05, 0, .86))
    # 贴着泛水那一圈：雨点溅起来的泥水，背阴处带点青苔
    north = step(.30, .05, np.abs((t.U - .25 + .5) % 1 - .5))
    c = c * (1 - .22 * splash)[..., None]
    c = mix(c, srgb("#7b6a52"), splash * (.16 + .26 * t.cloud(.12, .02)))
    c = mix(c, srgb("#5b6140") * (.8 + .4 * t.cloud(.2, .02))[..., None], splash * step(.40, .95, t.cloud(.42, .03, .6) + .16 * north) * (.22 + .3 * north))
    c = c * (1 + .022 * t.band(.05, .012) + .018 * t.band(.16, .04))[..., None]

    h = .0032 * trowel + .0004 * t.band(.16, .06) + .00012 * lap + .0006 * is_red - .0011 * skin - .0009 * under - .013 * bare - .0035 * mortar * bare + .0012 * curl - .004 * crack
    rough = .56 + .10 * t.cloud(.9, .08) + .16 * skin + .18 * under + .10 * np.clip(rust + grime, 0, 1) + .08 * splash
    return c, h.astype(F), np.clip(rough, 0, .95)


def crop(image, order=2):
    """从正方画布上切下塔身看得见的那一截，缩到成品尺寸。"""
    rows, first = image.shape[0] * (TALL - LOW) / ROUND, image.shape[0] * LOW / ROUND
    yy = first + (np.arange(SIZE[1], dtype=F) + .5) / SIZE[1] * rows - .5
    soft = nd.gaussian_filter1d(nd.gaussian_filter1d(image, .42 * image.shape[1] / SIZE[0], axis=1, mode="wrap"), .42 * rows / SIZE[1], axis=0, mode="nearest")
    xx = (np.arange(SIZE[0], dtype=F) + .5) / SIZE[0] * image.shape[1] - .5
    grid = np.meshgrid(yy, xx, indexing="ij")
    if image.ndim == 2:
        return nd.map_coordinates(soft, grid, order=order, mode="grid-wrap").astype(F)
    return np.stack([nd.map_coordinates(soft[..., k], grid, order=order, mode="grid-wrap") for k in range(image.shape[2])], -1).astype(F)


def view(a, s, metre=1 / .015, turn=0.):
    """按游戏镜头摆一座塔：俯 55 度、一像素 1.5 厘米；太阳从西北照来，朝镜头的一面背光。turn 把塔转个角度看背面。"""
    d, right = np.array([-.287, -.819, .497]), np.array([.866, 0, .5])
    up = np.cross(d, right) if np.cross(d, right)[1] > 0 else np.cross(right, d)
    w, tall = int(5.2 * metre), int(5.6 * metre)
    sx, sy = np.meshgrid((np.arange(w) - w / 2) / metre, (tall / 2 - np.arange(tall)) / metre)
    o = sx[..., None] * right + sy[..., None] * up - d * 20 + np.array([0, TALL / 2, 0])
    k = (FOOT - TOP) / TALL
    A = d[0] ** 2 + d[2] ** 2 - (k * d[1]) ** 2
    R = FOOT - k * o[..., 1]
    B = o[..., 0] * d[0] + o[..., 2] * d[2] + R * k * d[1]
    C = o[..., 0] ** 2 + o[..., 2] ** 2 - R * R
    disc = B * B - A * C
    hit = -(B + np.sqrt(np.maximum(disc, 0))) / A
    p = o + hit[..., None] * d
    ok = (disc > 0) & (p[..., 1] > LOW) & (p[..., 1] < TALL)
    ang = np.arctan2(p[..., 2], p[..., 0])
    at = [np.clip((p[..., 1] - LOW) / (TALL - LOW), 0, 1) * SIZE[1] - .5, ((ang + turn) / (2 * np.pi) % 1) * SIZE[0] - .5]
    take = lambda m: np.stack([nd.map_coordinates(m[..., i], at, order=1, mode="grid-wrap") for i in range(m.shape[2])], -1)
    c, n = to_linear(take(a)), take(s)
    out, side = np.stack([np.cos(ang), np.full_like(ang, k), np.sin(ang)], -1), np.stack([-np.sin(ang), np.zeros_like(ang), np.cos(ang)], -1)
    N = out + side * (n[..., :1] * 2 - 1) + np.array([0, 1., 0]) * (n[..., 1:2] * 2 - 1)
    N /= np.linalg.norm(N, axis=-1, keepdims=True)
    sun = np.clip(N @ np.array([-.441, .857, .265]), 0, 1)[..., None] * np.array([1, .80, .60]) * 2.1
    sky = np.array([.78, .60, .55]) * (.42 + .20 * N[..., 1:2]) + np.array([.30, .23, .15]) * np.clip(-N[..., 1:2] * .5 + .5, 0, 1)
    lit = c * (sun + sky) * (.4 + .6 * n[..., 3:4])
    lit = lit / (1 + lit * .55) * 1.25
    return np.where(ok[..., None], to_srgb(lit), np.array([.42, .42, .20]))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(OUT))
    ap.add_argument("--sheet")
    a = ap.parse_args()
    t = Near(FINE, ROUND, 88)
    c, h, rough = paint(t)
    ao = t.cavity(h, .05, .012) * (.35 + .65 * t.cavity(h, .015, .007))
    nx, ny = t.normal(h, 1.25)
    base = to_srgb(crop(to_linear(np.clip(c, 0, 1))))
    face = np.clip(crop(np.stack([nx * .5 + .5, ny * .5 + .5, rough, ao], -1)), 0, 1)
    out = Path(a.out)
    save(out / "lighthouse_a.png", base)
    save(out / "lighthouse_s.png", face)
    if a.sheet:
        flat = np.clip(base[::-1], 0, 1)
        tower = np.concatenate([view(base, face), view(base, face, turn=np.pi)], 1)
        wide = max(flat.shape[1], tower.shape[1])
        fit = lambda m: np.pad(m, ((0, 0), (0, wide - m.shape[1]), (0, 0)))
        Image.fromarray((np.concatenate([fit(flat), fit(tower)], 0).clip(0, 1) * 255).astype("u1")).save(a.sheet, quality=93)
    print("TIDEGATE_LIGHTHOUSE_OK", base.shape, "mean", np.round(to_linear(base).reshape(-1, 3).mean(0), 3))
    return 0


if __name__ == "__main__":
    sys.exit(main())
