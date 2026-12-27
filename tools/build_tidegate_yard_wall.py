# -*- coding: utf-8 -*-
"""潮闸镇水厂院墙与灯塔底屋的墙面贴图，写到 ArtSource/Tidegate/surface/yard/，同步脚本拷进作者工程的 Textures/Surface/。

  yardwall_a   反照率
  yardwall_s   法线 xy、粗糙度、凹处遮蔽（口径与 build_tidegate_surface.py 相同）
  yardplate_a  南门右边门垛上竖挂的厂牌「第三水厂」，白搪瓷底黑字，.335 × 1.34 米

一张图横着 12 米、竖着分六条，每条 2 米高，都能左右接着铺：
  0 平常的一段；1 返潮掉灰露砖；2 后来补过水泥；3 刷着「水源重地 闲人免进」；4 潮位线与青苔；5 灯塔底屋的白墙（没有墙裙）。
院墙那几条：条底对着 y 1.40，院里地面在 .60、墙外坡面在 .35 左右，压顶底在 1.93。墙裙到 1.06（有标语的那条矮一点）。
改条的高度、墙裙高或条数，要连着作者工程 TidegateYard.cs 里的 Strip 一起改。

用法：python -X utf8 tools/build_tidegate_yard_wall.py [--sheet 预览图.jpg]（约 25 秒）
"""
import argparse
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_tidegate_curtain_textures import Near  # noqa: E402
from build_tidegate_lighthouse import runs  # noqa: E402
from build_tidegate_surface import F, mix, save, srgb, step, to_linear, to_srgb  # noqa: E402

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "ArtSource/Tidegate/surface/yard"
STRIPS, TALL, LONG = 6, 2.0, 12.0
DADO = np.array([1.06, 1.06, 1.06, .84, 1.06, -1.], F)                                # 每条的墙裙顶
GROUND = np.array([.52, .52, .52, .38, .52, .0], F)                                   # 每条的地面线，返潮从这里往上
# 剥落的大块：条、横向几米、高、半径、掉到多深（1 = 见砖）
PATCHES = ((0, 2.3, .62, .34, .8), (0, 8.6, 1.52, .22, .6), (0, 10.9, .70, .30, 1.),
           (1, 1.2, .72, .62, 1.), (1, 2.5, 1.25, .34, .9), (1, 5.4, .60, .74, 1.), (1, 7.3, 1.66, .30, .7), (1, 9.6, .82, .56, 1.), (1, 11.3, 1.45, .26, .8),
           (2, 4.1, .62, .30, .8), (2, 10.2, .74, .40, 1.),
           (3, .5, .60, .30, .9), (3, 7.1, .52, .34, 1.), (3, 11.6, 1.55, .20, .6),
           (4, 3.2, .66, .46, 1.), (4, 6.8, 1.40, .24, .7), (4, 9.9, .62, .36, .9),
           (5, 1.4, .30, .40, 1.), (5, 4.9, 1.05, .30, .8), (5, 7.7, .22, .52, 1.), (5, 10.4, 1.62, .24, .7))
MENDED = ((2, 1.7, .95, .62, .50), (2, 6.6, 1.22, .90, .38), (2, 8.4, .66, .42, .34), (0, 5.5, .80, .40, .30), (4, 1.0, 1.30, .36, .42))  # 补过的水泥：条、横向、高、半宽、半高
SLOGAN, SLOGAN_ROW = "水源重地 闲人免进", 3
SIZE, FINE = (2048, 1024), 2048


def font(px):
    for name in ("simhei.ttf", "msyhbd.ttc"):
        path = Path("C:/Windows/Fonts") / name
        if path.exists():
            return ImageFont.truetype(str(path), px)
    raise SystemExit("找不到黑体，标语画不了")


def lettering(t):
    """标语：一个字一个字排开，字高约九十五厘米。返回整张画布上的 0–1。"""
    px = t.n / t.m
    page = Image.new("L", (t.n, t.n), 0)
    draw = ImageDraw.Draw(page)
    face = font(int(.97 * px))
    x, base = 1.02, SLOGAN_ROW * TALL + .92
    for ch in SLOGAN:
        if ch != " ":
            box = draw.textbbox((0, 0), ch, font=face)
            draw.text((x * px - (box[0] + box[2]) / 2, t.n - (base + .47) * px - (box[1] + box[3]) / 2), ch, font=face, fill=255, stroke_width=max(1, round(.011 * px)), stroke_fill=255)
        x += 1.26 if ch != " " else .62
    return np.asarray(page, F)[::-1] / 255


def paint(t):
    px, rng = t.n / t.m, np.random.default_rng(5203)
    row = np.floor(t.V * STRIPS).astype(int)
    y = (t.V * STRIPS % 1) * TALL
    house = row == 5

    # ---- 底子：抹灰，再往里是砖
    trowel, fine = t.band(.95, .22, (1.5, .8)), t.band(.05, .014)
    lap = t.band(.26, .06, (9, 1))                                                     # 刷子横着走
    plaster = srgb("#9c9484") * (.80 + .30 * t.cloud(.7, .03))[..., None]
    cols, rows = 48, int(round(LONG / .0625))
    u, v = (t.U + .003 * t.band(.4, .08) / t.m) * cols, (t.V + .0025 * t.band(.4, .08) / t.m) * rows
    course = np.floor(v).astype(int)
    u = u + (course % 2) * .5
    bx, by = u % 1, v % 1
    one = t.pick(np.floor(u).astype(int) % cols, course % rows, cols, rows, 3)
    joint = np.minimum(np.minimum(bx, 1 - bx) * .25, np.minimum(by, 1 - by) * .0625) + .0018 * fine
    mortar = step(.0085, .0045, joint)
    brick = mix(srgb("#874a37"), srgb("#a2664b"), one[..., 0]) * (.78 + .34 * one[..., 1])[..., None]
    brick = mix(brick, srgb("#6a584b"), .6 * (one[..., 2] > .90))
    brick = mix(brick * (.90 + .16 * t.cloud(.2, .02))[..., None], srgb("#958b7b") * (.80 + .3 * t.cloud(.16, .02))[..., None], mortar)

    # ---- 粉刷：上半截石灰水，下半截一人高不到的墙裙，漆是调得发灰的湖绿
    white = srgb("#cdc3ab") * (.92 + .10 * t.cloud(1.5, .12) + .014 * lap)[..., None]
    white = mix(white, srgb("#bba982"), .45 * step(.50, .92, t.cloud(1.9, .3)))         # 发黄
    white = mix(white, srgb("#a7a294"), .42 * step(.55, .95, t.cloud(1.2, .10)))        # 发灰
    green = mix(srgb("#61756a"), srgb("#7b8f84"), t.cloud(1.3, .2)) * (.95 + .018 * lap)[..., None]
    green = mix(green, srgb("#a3ada0"), .10 + .34 * step(.45, .95, t.cloud(1.6, .14)))  # 晒得起粉
    line = y + .0050 * t.band(1.6, .45) + .0016 * t.band(.16, .04)
    is_green = step(.003, -.003, line - DADO[row])
    c = mix(white, green, is_green)
    c = mix(c, srgb("#46594f"), step(.017, .012, np.abs(line - DADO[row] + .010)) * .85)  # 收口那道深线
    old = mix(srgb("#bfb393"), srgb("#a9ae9b"), is_green) * (.92 + .12 * t.cloud(.3, .03))[..., None]

    # ---- 标语与潮位线：和墙裙同一拨人刷的，也一样掉
    ink = lettering(t)
    ink = np.maximum(ink, 0)
    for at in (2.35, 8.35):                                                             # 每隔一截画一道潮位线：一个倒三角、一道横线
        far = ((t.X - at + t.m / 2) % t.m - t.m / 2)
        here = (row == 4) & (np.abs(far) < .95)
        ink = np.maximum(ink, here * step(.016, .011, np.abs(line - 1.30)))
        ink = np.maximum(ink, (row == 4) * (np.abs(far + .70) < (line - 1.31) * .62) * (line > 1.31) * (line < 1.47))
    weak = t.cloud(.60, .02, .68)
    ink = ink * step(.02, .30, .86 - weak * .72 + .05 * lap)                            # 褪得一块一块的
    c = mix(c, mix(srgb("#8e2f22"), srgb("#a85343"), t.cloud(.9, .1)), ink * .86)

    # ---- 后补的水泥
    mend = np.zeros((t.n, t.n), F)
    for r, at, high, w, h in MENDED:
        far = np.abs((t.X - at + t.m / 2) % t.m - t.m / 2) + .05 * t.band(.5, .12)
        mend = np.maximum(mend, (row == r) * step(1.03, .99, np.maximum(far / w, (np.abs(y - high) + .03 * t.band(.4, .1)) / h)))
    c = mix(c, srgb("#8c877b") * (.86 + .22 * t.cloud(.5, .03) + .035 * trowel)[..., None], mend)

    # ---- 剥落
    ragged = t.cloud(.55, .012, .70) - .5
    big = np.full((t.n, t.n), -1., F)
    for r, at, high, size, depth in PATCHES:
        far = (t.X - at + t.m / 2) % t.m - t.m / 2
        d = np.hypot(far * .82, (y - high) * 1.15) / size
        big = np.maximum(big, np.where(row == r, (1 - d) * (.75 + .25 * depth), -1.))
    big = big + ragged * 1.15
    foot = GROUND[row]
    crumbs = t.cloud(.15, .012, .70) + .27 * step(-.70, .1, big) + .34 * (t.cloud(1.5, .22, .7) - .5) + .16 * step(foot + .34, foot + .04, y) + .07 * step(1.86, 1.95, y) - .30 * mend
    skin = np.maximum(step(.20, .235, big), step(1.035, 1.065, crumbs))
    under = np.maximum(step(.30, .335, big), step(1.115, 1.145, crumbs))
    bare = step(.585, .615, big + .10 * (t.cloud(.12, .03) - .5))
    curl = np.clip((nd.gaussian_filter(skin, .010 * px, mode="wrap") - skin) * 2.4, 0, 1) * step(-.4, .8, t.band(.14, .04))
    crack = t.cracks(1.15, .0065, .30) * (1 - bare)

    # ---- 压顶一块一缝，水从缝里往下淌；墙头的铁件再带点锈
    breaks = step(-1.2, 1.0, t.band(.30, .05, (1, 5)))
    streaks, iron = [], []
    for r in range(STRIPS):
        top = r * TALL + 1.96
        for k in range(10):
            streaks.append((k / 10 + rng.normal(0, .03) / t.m, top, rng.uniform(.5, 1.5), rng.uniform(.018, .045), rng.uniform(.55, 1.)))
        for _ in range(30):
            streaks.append((rng.random(), top - rng.uniform(0, .2), rng.uniform(.3, 1.3), rng.uniform(.010, .060), rng.uniform(.25, .7)))
        for k in range(4):
            iron.append(((k + .5) / 4 + rng.normal(0, .05) / t.m, top, rng.uniform(.4, 1.1), rng.uniform(.012, .028), rng.uniform(.35, .75)))
    grime, rust = runs(t, rng, streaks, breaks), runs(t, rng, iron, breaks)

    c = mix(c, old, skin)
    c = mix(c, plaster, under)
    c = mix(c, brick, bare)
    c = mix(c, srgb("#ddd3bb"), curl * .40)
    c = mix(c, c * .52, crack * .75)
    c = mix(c, c * srgb("#857c6b"), grime * .78)
    c = mix(c, mix(srgb("#7d4425"), srgb("#a2643a"), t.cloud(.25, .03)), np.clip(rust * .8, 0, .7))
    # 墙脚：溅起来的泥、返潮、青苔；再上头一道盐霜
    rise = y - foot + .07 * t.band(.6, .10) + .16 * (t.cloud(1.1, .12) - .5)
    damp = step(.46, .04, rise)
    mossy = np.where(row == 4, 1., .55).astype(F)
    c = c * (1 - .30 * damp)[..., None]
    c = mix(c, srgb("#6b5a45"), step(.20, .02, rise) * (.30 + .35 * t.cloud(.12, .02)))
    c = mix(c, srgb("#4d5537") * (.8 + .4 * t.cloud(.2, .02))[..., None], damp * step(.38, .95, t.cloud(.42, .03, .6)) * mossy)
    c = mix(c, srgb("#565a45"), step(1.80, 1.96, y) * step(.45, .9, t.cloud(.5, .05)) * .45 * ~house)
    salt = step(.34, .56, rise) * step(.92, .60, rise) * step(.50, .82, t.cloud(.5, .02, .7))
    c = mix(c, srgb("#dcd4c2"), salt * .34)
    c = c * (1 + .022 * t.band(.05, .012) + .018 * t.band(.16, .04))[..., None]

    h = .0036 * trowel + .0004 * t.band(.16, .06) + .00012 * lap + .0006 * is_green + .0040 * mend - .0011 * skin - .0009 * under - .013 * bare - .0035 * mortar * bare + .0012 * curl - .004 * crack
    rough = .72 - .10 * is_green * (1 - skin) + .10 * t.cloud(.9, .08) + .08 * skin + .10 * under + .08 * np.clip(rust + grime, 0, 1)
    return c, h.astype(F), np.clip(rough, 0, .95)


def plate(seed=77):
    """厂牌：搪瓷板四边一道黑线，四个字竖着写；磕掉瓷的地方露铁，锈水往下挂。"""
    w, h, k = 128, 512, 4
    page = Image.new("L", (w * k, h * k), 0)
    draw = ImageDraw.Draw(page)
    draw.rectangle((9 * k, 9 * k, (w - 9) * k - 1, (h - 9) * k - 1), outline=255, width=2 * k)
    face = font(92 * k)
    for i, ch in enumerate("第三水厂"):
        box = draw.textbbox((0, 0), ch, font=face)
        draw.text((w * k / 2 - (box[0] + box[2]) / 2, (74 + i * 121) * k - (box[1] + box[3]) / 2), ch, font=face, fill=255, stroke_width=k, stroke_fill=255)
    ink = np.asarray(page.resize((w, h), Image.LANCZOS), F) / 255
    rng = np.random.default_rng(seed)
    blur = lambda s: (lambda m: (m - m.min()) / (m.max() - m.min()))(nd.gaussian_filter(rng.standard_normal((h, w)).astype(F), s, mode="reflect"))
    broad, spots = blur(26), blur(3.2)
    c = np.broadcast_to(srgb("#cdc6b4"), (h, w, 3)).astype(F) * (.90 + .14 * broad)[..., None]
    yy, xx = np.mgrid[0:h, 0:w].astype(F)
    rim = np.minimum(np.minimum(xx, w - 1 - xx), np.minimum(yy, h - 1 - yy))
    c = mix(c, srgb("#a89772"), .45 * step(26, 2, rim + 14 * broad))
    c = mix(c, srgb("#24231f"), ink * step(.93, .80, spots) * .92)
    chip = step(.70, .74, spots * .62 + .40 * step(15, 1, rim))
    drip = np.zeros((h, w), F)
    for x, y0, long, half, dose in ((13, 14, 150, 2.6, .8), (w - 14, 14, 210, 3.0, .9), (w - 20, 330, 120, 2.2, .6), (22, 410, 90, 2.4, .7), (64, 16, 70, 1.8, .4)):
        fall = np.clip((yy - y0) / long, 0, 1)
        drip = np.maximum(drip, dose * (1 - fall) * (yy >= y0) * np.exp(-((xx - x - 1.6 * np.sin(yy / 23 + x)) / (half * (1 - .5 * fall))) ** 2))
    c = mix(c, srgb("#7a4a2c"), np.clip(drip * .75, 0, 1))
    c = mix(c, mix(srgb("#4a3226"), srgb("#744228"), blur(2)), chip)
    return np.clip(c, 0, 1)[::-1]


def crop(image, order=1):
    """2048 见方缩到成品：横向一像素对一像素，竖向减半（镜头俯 55 度，竖面本来就压掉近一半）。"""
    half = nd.gaussian_filter1d(image, .6, axis=0, mode="wrap")
    return ((half[0::2] + half[1::2]) * .5).astype(F)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", default=str(OUT))
    ap.add_argument("--sheet")
    a = ap.parse_args()
    t = Near(FINE, LONG, 91)
    c, h, rough = paint(t)
    ao = t.cavity(h, .05, .012) * (.35 + .65 * t.cavity(h, .015, .007))
    nx, ny = t.normal(h, 1.25)
    base = to_srgb(crop(to_linear(np.clip(c, 0, 1))))
    face = np.clip(crop(np.stack([nx * .5 + .5, ny * .5 + .5, rough, ao], -1)), 0, 1)
    out = Path(a.out)
    save(out / "yardwall_a.png", base)
    save(out / "yardwall_s.png", face)
    save(out / "yardplate_a.png", plate())
    if a.sheet:
        Image.fromarray((np.clip(base[::-1], 0, 1) * 255).astype("u1")).resize((SIZE[0], SIZE[1] * 2)).save(a.sheet, quality=92)
    print("TIDEGATE_YARD_WALL_OK", base.shape, "mean", np.round(to_linear(base).reshape(-1, 3).mean(0), 3))
    return 0


if __name__ == "__main__":
    sys.exit(main())
