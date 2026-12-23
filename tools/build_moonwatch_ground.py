"""望月川地表重绘：写出 ArtSource/Moonwatch/ground/ 下的地表页（vale_*.jpg、core.jpg）、平铺细节 grit.png 和坝区地皮高度 core.bytes。

包里的外区地表每米只有十个像素，分区是直边矩形，林地边缘是一米一格的锯齿；坝区只有半米一格的顶点色，没有贴图。
这里沿用原来的底色和路网，按语义重画一遍：分区和林地边界用噪声打散，田里换成翻过的土，林下铺落叶，水边压成湿泥，
墙脚和物件根上补一圈暗边，路面加磨损和裂纹。高频细节交给 grit.png 平铺。
ArtSource/Moonwatch/surface/run_surface.py 把它们压成带 mip 的贴图打进 moonwatch_surface 包，运行时由 MoonwatchSkin 换上去。

依赖：本机作者工程里的原地表页、docs/design/moonwatch-dam/layout.js、ArtSource/Moonwatch 的导出栅格、
ArtSource/Moonwatch/core_ground.npz（tools/export_moonwatch_core_ground.py 从 FBX 导出）、Assets/Moonwatch/moonwatch_greens.bytes
与 ArtSource/Moonwatch/furrows.npz（tools/build_moonwatch_greens.py 写出，先跑它）。
用法：python -X utf8 tools/build_moonwatch_ground.py [--only 1_1,core] [--out 目录]
"""
import argparse
import json
import struct
import subprocess
import time
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from unity_project_path import find_unity_project  # noqa: E402

SRC = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
OUT = ROOT / "ArtSource/Moonwatch/ground"
CACHE = ROOT / "Build/moonwatch-ground"
CORE = ROOT / "ArtSource/Moonwatch/core_ground.npz"
W, H, G, OX, OZ = 2880, 2400, .25, -248, -410          # 导出栅格：0.25 m 一格
PX, PAGE, SPAN = 10, 1940, 192                          # 地表页：每米 10 像素，每页 194 m（四周各留 1 m）
SEED = 41
CORE_W, CORE_D = 224, 180


def srgb(text):
    return np.array([int(text[i:i + 2], 16) for i in (1, 3, 5)], "f4") / 255


def grid(name, kind="u1"):
    return np.fromfile(SRC / name, kind).reshape(H, W)


# ---------------------------------------------------------------- 全图共用的噪声，跨页连续
_lattices = {}


def lattice(seed, scale):
    key = seed, scale
    if key not in _lattices:
        n = int(790 / scale) + 5
        _lattices[key] = np.random.default_rng(SEED * 7919 + seed).random((n, n), "f4")
    return _lattices[key]


def noise(seed, scale, xs, zs, smooth=True):
    """xs、zs 是行列坐标（可分离）。返回 0–1。"""
    table = lattice(seed, scale)
    u, v = (xs + 252) / scale, (zs + 414) / scale
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = (u - i).astype("f4"), (v - j).astype("f4")
    if smooth:
        fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    top, low = table[j][:, i], table[j + 1][:, i]
    a = top + (table[j][:, i + 1] - top) * fu
    b = low + (table[j + 1][:, i + 1] - low) * fu
    return a + (b - a) * fv[:, None]


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(base, colour, amount):
    base += (np.asarray(colour, "f4") - base) * amount[..., None]


# ---------------------------------------------------------------- 语义栅格（全图 0.25 m）
def smear(colour, known, sizes=(1, 3, 8, 22)):
    """把 known 之外的格子用周围的颜色填平。底色是低频的，在一米精度上算。"""
    full, share = colour.shape[:2], nd.zoom(nd.uniform_filter(known.astype("f4"), 4)[2::4, 2::4], 1, order=0)
    colour = np.stack([nd.uniform_filter(colour[..., k] * known, 4)[2::4, 2::4] / np.maximum(share, 1e-3) for k in range(3)], -1)
    known = share > .5
    out, left = colour * known[..., None], ~known
    for s in sizes:
        weight = nd.gaussian_filter(known.astype("f4"), s)
        fill = np.stack([nd.gaussian_filter(colour[..., k] * known, s) for k in range(3)], -1) / np.maximum(weight, 1e-5)[..., None]
        ready = left & (weight > .02)
        out[ready] = fill[ready]
        left &= ~ready
    out[left] = srgb("#a89578")
    out = np.stack([nd.gaussian_filter(out[..., k], 1) for k in range(3)], -1)
    j, i = np.meshgrid((np.arange(full[0]) - 2) / 4, (np.arange(full[1]) - 2) / 4, indexing="ij")
    where = np.stack([j, i]).astype("f4")
    return np.stack([nd.map_coordinates(out[..., k], where, order=1, mode="nearest") for k in range(3)], -1)


def semantics():
    plan = json.loads(subprocess.run(["node", "-e", (
        "const m=require('./docs/design/moonwatch-dam/layout.js'),d=m.outer.dressing;process.stdout.write(JSON.stringify("
        "{masses:d.masses,plazas:m.outer.plazas,buildings:m.buildings.concat(m.outer.buildings)}))")],
        cwd=ROOT, capture_output=True, check=True).stdout)
    pages = Path(find_unity_project()) / "Assets/Moonwatch/Textures/Materials"
    colour = np.zeros((H, W, 3), "f4")
    for a in range(4):
        for b in range(4):
            image = Image.open(pages / ("vale_%d_%d.png" % (a, b))).convert("RGB").resize((776, 776), Image.BOX)
            data = np.asarray(image, "f4")[::-1] / 255
            x0, z0 = -249 + SPAN * a, -411 + SPAN * b
            i, j = int((x0 - OX) / G), int((z0 - OZ) / G)
            i1, j1 = min(W, i + 776), min(H, j + 776)
            colour[max(0, j):j1, max(0, i):i1] = data[max(0, -j):j1 - j, max(0, -i):i1 - i]
    water, height = grid("water_base.u8") > 0, grid("grid_height.f32", "<f4")
    splat = np.fromfile(SRC / "terrain_splat.u8", "u1").reshape(H, W, 4)
    road = splat.max(2) > 24
    xs, zs = OX + (np.arange(W) + .5) * G, OZ + (np.arange(H) + .5) * G
    core = np.zeros((H, W), bool)
    core[int(-OZ / G):int((CORE_D - OZ) / G), int(-OX / G):int((CORE_W - OX) / G)] = True

    # 林地、乱石、渣山、鱼塘按设计的地块多边形画，边界在上色时打散。
    from PIL import ImageDraw
    kinds = {"wood": ("forest", "bamboo", "thorns", "brush", "grove", "orchard", "hillwood", "hillwood2", "ridge", "hollow"),
             "scree": ("rocks", "rocks2", "scree", "crag", "cliff", "shoal"), "slag": ("spoil",), "pond": ("pond",)}
    floor = {}
    for name, group in kinds.items():
        layer = Image.new("L", (W, H))
        for m in plan["masses"]:
            if m["kind"] in group:
                ImageDraw.Draw(layer).polygon([((x - OX) / G, (z - OZ) / G) for x, z in m["poly"]], fill=1)
        floor[name] = np.asarray(layer) > 0
    mass = np.zeros((H, W), bool)
    lots = np.zeros((H, W), bool)
    lots[int((-345 - OZ) / G):int((-288 - OZ) / G), int((330 - OX) / G):int((402 - OX) / G)] = True     # 景区停车场
    for k in floor:
        floor[k] &= ~lots & ~core
        mass |= nd.binary_dilation(floor[k][::4, ::4], iterations=5).repeat(4, 0).repeat(4, 1)
    keep = np.zeros((H, W), bool)
    for p in plan["plazas"]:
        x, z = p["center"]
        keep |= (xs[None] - x) ** 2 + (zs[:, None] - z) ** 2 <= (p["r"] + .4) ** 2
    keep |= road & ~core
    keep |= lots & (colour.max(-1) < .52)
    keep |= water & (zs[:, None] > 150)
    known = ~nd.binary_dilation(keep, iterations=5) & ~mass & ~core & ~water
    soil = smear(colour, known)
    # 坝区：同一套底色里偏暖一档，靠近边界回到外区的颜色，不再一刀切。
    edge = nd.distance_transform_edt(core) * G
    inner = step(0, 26, edge)[..., None]
    lime = np.clip((soil[..., 1] - soil[..., 0]) / .06, 0, 1)[..., None]     # 景区草坪原来是荧光绿，压回旧草的颜色
    soil = soil * (1 - lime * .75) + srgb("#75804a") * lime * .75
    soil = soil * (1 - inner * core[..., None]) + srgb("#ae9a74") * inner * core[..., None]

    flag = grid("grid_flag.u8")
    lab, _ = nd.label((flag & 3) == 0)
    size = np.bincount(lab.ravel())
    size[0] = 0
    walk = lab == size.argmax()
    solid = ~walk & ~water & ((flag & 1) > 0)
    # 走不上去的陡坎也算在标志里，但那是地形：露黄土，不描物件根上的暗边
    fall_z, fall_x = np.gradient(nd.uniform_filter(grid("terrain_height.f32", "<f4"), 3), G)
    scarp = np.where(core | water, 0, np.hypot(fall_x, fall_z)).astype("f4")
    scarp[nd.binary_dilation(floor["pond"], iterations=14)] = 0
    solid &= ~nd.binary_dilation(nd.binary_opening(solid[::2, ::2], iterations=5), iterations=6).repeat(2, 0).repeat(2, 1)
    solid &= scarp < .45
    dry = nd.distance_transform_edt(~water) * G
    level = height - nd.minimum_filter(np.where(water, height, 99), 41)
    # 植被表：草密的地方地皮也绿；庄稼底下是翻过的土。
    blob = (ROOT / "Assets/Moonwatch/moonwatch_greens.bytes").read_bytes()
    _, chunk, count = struct.unpack_from("<4sHH", blob)
    plant = np.dtype([("k", "u1"), ("a", "u1"), ("s", "u1"), ("t", "u1"), ("x", "<u2"), ("z", "<u2"), ("y", "<i2")])
    grass, crop, reed = (np.zeros((H, W), "f4") for _ in range(3))
    at = 8
    for _ in range(count):
        cx, cz, n = struct.unpack_from("<hhH", blob, at)
        rows = np.frombuffer(blob, plant, n, at + 6)
        i = (((cx + rows["x"] / 65536) * chunk - OX) / G).astype(int)
        j = (((cz + rows["z"] / 65536) * chunk - OZ) / G).astype(int)
        k = rows["k"]
        np.add.at(grass, (j[k < 2], i[k < 2]), 1)
        np.add.at(grass, (j[k == 11], i[k == 11]), 2)                       # 灌丛脚下
        np.add.at(reed, (j[k == 5], i[k == 5]), 1)
        tilled = np.isin(k, (3, 4, 6, 7, 8))
        np.add.at(crop, (j[tilled], i[tilled]), 1)
        at += 6 + n * plant.itemsize
    furrow = np.load(ROOT / "ArtSource/Moonwatch/furrows.npz")
    plough = nd.binary_closing(np.unpackbits(furrow["tilled"])[:W * H].reshape(H, W) > 0, iterations=4)      # 小物件底下也是翻过的土
    field = nd.binary_closing(nd.gaussian_filter(crop, 3) > .035, iterations=6) | plough
    return {"soil": soil, "colour": colour, "keep": keep, "road": road & ~core, "core": core,
            "trod": (walk & (nd.distance_transform_edt(walk) * G > .7)).astype("f4"),
            "wood": floor["wood"], "scree": floor["scree"], "slag": floor["slag"], "pond": floor["pond"], "field": field, "plough": plough, "parcels": furrow["parcels"], "row": np.minimum(1, nd.gaussian_filter(crop, 1) * 3),
            "grass": np.clip(nd.gaussian_filter(grass, 2.2) * 3.4, 0, 1), "reed": np.clip(nd.gaussian_filter(reed, 4) * 5, 0, 1),
            "foot": nd.gaussian_filter(solid.astype("f4"), 1.1), "scarp": np.clip(nd.gaussian_filter(scarp, 1.2), 0, 2), "dry": dry.astype("f4"), "level": level.astype("f4"), "water": water}


def core_classes():
    """坝区顶点色 → 每类路面的格子。颜色取自原网格（线性）。"""
    data = np.load(CORE)
    linear, face = data["C"][..., :3], data["C"][..., 3] > .1
    tone = np.where(linear <= .0031308, linear * 12.92, 1.055 * np.clip(linear, 1e-6, None) ** (1 / 2.4) - .055)
    palette = {"soil": "#a88c5f", "rock": "#9a7f65", "county": "#6b5b4d", "plant": "#83716a", "gravel": "#8f816d", "street": "#a3896d",
               "yard": "#b0977d", "bed": "#8f8a6d", "bank": "#a9a888", "creek": "#969577", "lake": "#82937a"}
    names = list(palette)
    table = np.stack([srgb(c) for c in palette.values()])
    pick = np.argmin(((tone[..., None, :] - table) ** 2).sum(-1), -1)
    classes = {n: (pick == k) & face for k, n in enumerate(names)}
    gx, gz = np.arange(linear.shape[1]) * .5, np.arange(linear.shape[0]) * .5
    link = np.minimum(*(along(gx, gz, *s) for s in LINKS))[tuple(slice(0, k) for k in face.shape)] < ROAD_HALF
    for n in names:
        classes[n] = (classes[n] | link) & face if n == "county" else classes[n] & ~link
    return classes, face


# 县道与省道各在坝区边上断了一截：西界外那段停在界线前一米，省道到了南界没接上县道。补成连续的路。
LINKS = (((-6, 6.1), (3, 7.4)), ((66, -6), (66, 14)))
ROAD_HALF = 3.5


def along(xs, zs, a, b):
    """每格到线段的距离。"""
    (ax, az), (bx, bz) = a, b
    dx, dz = bx - ax, bz - az
    px, pz = xs[None] - ax, zs[:, None] - az
    t = np.clip((px * dx + pz * dz) / (dx * dx + dz * dz), 0, 1)
    return np.hypot(px - t * dx, pz - t * dz)


# ---------------------------------------------------------------- 逐页上色
_sem = None


def sampler(xs, zs, wx=None, wz=None):
    u, v = np.meshgrid((xs - OX) / G - .5, (zs - OZ) / G - .5)
    if wx is not None:
        u, v = u + wx / G, v + wz / G
    where = np.stack([v, u]).astype("f4")
    return lambda field, order=1: nd.map_coordinates(np.asarray(field, "f4"), where, order=order, mode="nearest", prefilter=False)


def cracks(xs, zs, seed, scale, width):
    """细裂纹：两层噪声的等值线。"""
    a = noise(seed, scale, xs, zs) + (noise(seed + 1, scale / 3.1, xs, zs) - .5) * .35 + (noise(seed + 2, scale / 9, xs, zs) - .5) * .12
    return 1 - step(0, width, np.abs(a - .5))


def specks(xs, zs, seed, size, chance):
    """小石子：上沿亮、下沿暗，返回 -1–1。"""
    dot = (lattice(seed, size) > 1 - chance)
    u, v = ((xs + 252) / size).astype(int), ((zs + 414) / size).astype(int)
    here = dot[v][:, u].astype("f4")
    below = dot[np.maximum(v - 1, 0)][:, u].astype("f4")
    return (here - below * (1 - here) * .7) * (.35 + .65 * lattice(seed + 50, size)[v][:, u])


def ground(sem, xs, zs, core=None):
    """返回 (高, 宽, 3) 的 sRGB 0–1，行随 z 增大。"""
    n = lambda seed, scale: noise(seed, scale, xs, zs)
    wx = (n(1, 24) - .5) * 9 + (n(2, 7) - .5) * 4 + (n(3, 2.2) - .5) * 1.5 + (n(4, .7) - .5) * .6
    wz = (n(5, 24) - .5) * 9 + (n(6, 7) - .5) * 4 + (n(7, 2.2) - .5) * 1.5 + (n(8, .7) - .5) * .6
    wide = sampler(xs, zs, wx * .9, wz * .9)
    far, near, still = sampler(xs, zs, wx * 1.5, wz * 1.5), sampler(xs, zs, wx * .33, wz * .33), sampler(xs, zs)
    base = np.stack([far(sem["soil"][..., k]) for k in range(3)], -1)
    # 正午太阳下原来的土色发白：整体压一档，越亮压得越多
    glare = base.max(-1, keepdims=True)
    base *= .88 * np.minimum(1, (.60 + .35 * np.maximum(glare - .60, 0)) / np.maximum(glare, 1e-3))
    fine, mid, big = n(11, .35), n(12, 2.6), n(13, 11)
    rough = fine * .4 + n(14, .9) * .35 + mid * .25

    # 土：干湿两档，薄薄一层砂，碎石子交给 grit
    mix(base, base * 1.13 + .012, step(.55, .8, big * .6 + mid * .4) * .8)
    mix(base, base * np.array([.80, .78, .74], "f4"), step(.52, .78, n(15, 9) * .62 + rough * .38) * .75)
    base *= (.93 + .14 * rough)[..., None]

    # 草皮：跟着植被表的疏密走，边缘碎
    turf = near(sem["grass"])
    ragged = (n(16, .5) - .5) * .5 + (n(82, .22) - .5) * .35 + (n(83, 1.3) - .5) * .45
    bite = step(.22, .92, turf * .9 + ragged)
    mix(base, srgb("#77763f"), bite * .66)
    mix(base, srgb("#646a37"), step(.55, 1.15, turf * .8 + ragged * 1.2 + (mid - .5) * .3) * .5)

    # 林下落叶与乱石坡
    trod = .55 * near(sem["trod_soft"]) if sem["wood"].any() else 0
    region = lambda name: step(.3, .7, wide(sem[name + "_soft"]) + (rough - .5) * .6)
    wood = region("wood")
    if wood.max() > 0:
        litter = np.empty_like(base)
        litter[:] = srgb("#74704c")
        mix(litter, srgb("#5c5e3e"), step(.4, .7, mid * .5 + rough * .5))
        leaf = lattice(31, .18)[((zs + 414) / .18).astype(int)][:, ((xs + 252) / .18).astype(int)]
        mix(litter, srgb("#9a7f45"), (leaf > .84).astype("f4") * .5)
        mix(litter, srgb("#7f8a48"), (leaf < .14).astype("f4") * .45)
        mix(litter, srgb("#4f4d34"), ((leaf > .5) & (leaf < .57)).astype("f4") * .4)
        base += (litter - base) * (wood * (.92 - trod))[..., None]
    for name, colour, dark in (("scree", "#867c6d", "#6d655a"), ("slag", "#766e67", "#5d5651")):
        scree = region(name)
        if scree.max() > 0:
            rock = np.empty_like(base)
            rock[:] = srgb(colour)
            mix(rock, srgb(dark), step(.45, .7, n(17, 1.4) * .6 + rough * .4))
            rock *= (1 + .15 * specks(xs, zs, 23, .4, .05) + .11 * specks(xs, zs, 24, .2, .04))[..., None]
            base += (rock - base) * (scree * (.85 - trod))[..., None]
    # 鱼塘底整片画满，水面透下去才是一个色
    pond = step(.05, .3, still(sem["pond_soft"]))
    if pond.max() > 0:
        silt = np.empty_like(base)
        silt[:] = srgb("#5f5a46")
        silt *= (.96 + .08 * mid)[..., None]
        base += (silt - base) * (pond * step(.4, .8, still(sem["water_soft"])))[..., None]

    # 翻过的地：深色湿土，根边更深
    field = step(.35, .65, np.maximum(near(sem["field_soft"]), still(sem["plough_soft"])) + (rough - .5) * .3)
    if field.max() > 0:
        earth = np.empty_like(base)
        earth[:] = srgb("#86694a")
        mix(earth, srgb("#6b523a"), step(.4, .72, rough))
        earth *= (1 + .2 * specks(xs, zs, 25, .2, .1))[..., None]
        base += (earth - base) * (field * .82)[..., None]
        base *= (1 - .2 * still(sem["row"]) * field)[..., None]
        furrow(base, sem, xs, zs, still, rough, fine)

    # 陡坎：雨水冲出来的黄土面，碎石多，上沿草根发暗
    bluff = step(.38, .75, still(sem["scarp"]) + (rough - .5) * .3)
    if bluff.max() > 0:
        clay = np.empty_like(base)
        clay[:] = srgb("#91764f")
        mix(clay, srgb("#745a3c"), step(.42, .72, mid * .35 + rough * .65))
        clay *= (1 + .16 * specks(xs, zs, 26, .2, .08))[..., None]
        base += (clay - base) * (bluff * (1 - .8 * wood) * .75)[..., None]

    # 岸边：近水是湿泥，外缘一线水渍
    dry = np.maximum(still(sem["dry"]) + (n(18, 3) - .5) * 1.6 + (rough - .5) * .7, 0)
    low = 1 - step(1.2, 2.6, still(sem["level"]))
    damp = (1 - step(.3, 3.2, dry)) * low
    mix(base, srgb("#6c5f49"), damp * .8)
    mix(base, srgb("#cbb78d"), np.exp(-((dry - 3.6) / .5) ** 2) * low * .35)
    mix(base, srgb("#5f6440"), step(.35, .7, near(sem["reed"]) + (rough - .5) * .4) * .6)

    if core is not None:
        paint_core(base, core, xs, zs, rough, mid, n)
    else:
        # 路、广场：保留原像素，只在边上让土和草啃进来，路面加磨损裂纹
        hold = still(sem["keep_soft"])
        mask = step(.28, .72, hold + (rough - .5) * .55)
        origin = sem["page"]
        # 灰场和浅色广场在正午太阳下白得没有层次：三米见方的平均亮度越高压得越多，柏油和标线不动
        bright = sem["glow"][..., None]
        worn = origin * np.minimum(1, (.56 + .3 * np.maximum(bright - .56, 0)) / np.maximum(bright, 1e-3))
        worn = worn * (.95 + .1 * rough)[..., None]
        mix(worn, worn * .62, cracks(xs, zs, 41, 6.5, .018) * step(.45, .6, n(19, 14)) * .8)
        mix(worn, worn * .84, step(.62, .75, n(20, 5) * .7 + rough * .3) * .7)
        mix(worn, base, step(.6, .82, n(26, 3.3) * .55 + rough * .45) * .35)
        base += (worn - base) * mask[..., None]
        for link in LINKS:
            gap = along(xs, zs, *link) + (rough - .5) * .5
            if gap.min() < ROAD_HALF:
                tar = np.empty_like(base)
                tar[:] = srgb("#6c655f")
                tar *= (.95 + .1 * rough)[..., None]
                mix(tar, tar * .82, step(.62, .75, n(20, 5) * .7 + rough * .3) * .7)
                base += (tar - base) * ((1 - step(ROAD_HALF - .5, ROAD_HALF, gap)) * (1 - mask * .7))[..., None]

    # 墙脚、物件根上的暗边：把东西压在地上
    solid = still(sem["foot"])
    base *= (1 - .26 * step(.08, .8, solid))[..., None]
    return np.clip(base, 0, 1)


def furrow(base, sem, xs, zs, still, rough, fine):
    """垄沟：垄背干、垄沟湿，两侧一明一暗；垄线略微走弯，偶尔塌一截。"""
    worked = step(.35, .7, still(sem["plough_soft"]) + (rough - .5) * .3)
    if worked.max() <= 0:
        return
    for u0, u1, v0, v1, angle, pitch in sem["parcels"]:
        ax, az = np.cos(np.radians(angle)), np.sin(np.radians(angle))
        cx, cz = [u * ax - v * az for u in (u0, u1) for v in (v0, v1)], [u * az + v * ax for u in (u0, u1) for v in (v0, v1)]
        cols = slice(*np.searchsorted(xs, (min(cx) - 1, max(cx) + 1)))
        rows = slice(*np.searchsorted(zs, (min(cz) - 1, max(cz) + 1)))
        if cols.start >= cols.stop or rows.start >= rows.stop:
            continue
        X, Z = np.meshgrid(xs[cols], zs[rows])
        u, v = X * ax + Z * az, Z * ax - X * az
        inside = (u > u0 - .3) & (u < u1 + .3) & (v > v0 - .1) & (v < v1 + .1)
        if not inside.any():
            continue
        wave = v - v0 + .05 * np.sin(u * .55 + v0) + (fine[rows, cols] - .5) * .16
        phase = wave / pitch * 2 * np.pi                       # 行在 v0 + 垄距 / 2 上：那里是垄背
        back, side = -np.cos(phase), np.sin(phase)
        fall = step(.72, .82, noise(81, 1.9, xs[cols], zs[rows]) * .7 + rough[rows, cols] * .3)
        value = 1 + (.13 * np.clip(back, -.7, 1) - .11 * step(.35, 1, -back) + .09 * side) * (1 - .6 * fall)
        base[rows, cols] *= np.where(inside, 1 + (value - 1) * worked[rows, cols], 1)[..., None]


def paint_core(base, core, xs, zs, rough, mid, n):
    classes = core
    u, v = np.meshgrid(xs * 2, zs * 2)
    wx, wz = (n(51, 1.7) - .5) * 1.1 + (n(52, .5) - .5) * .5, (n(53, 1.7) - .5) * 1.1 + (n(54, .5) - .5) * .5
    calm, wild = np.stack([v, u]).astype("f4"), np.stack([v + wz * 2.4, u + wx * 2.4]).astype("f4")

    def cover(name, soft=.16, loose=False, blur=1.15):
        field = nd.gaussian_filter(classes[name].astype("f4"), blur)
        value = nd.map_coordinates(field, wild if loose else calm, order=1, mode="nearest")
        return step(.5 - soft, .5 + soft, value + (rough - .5) * (.5 if loose else .22))

    def lay(name, colour, dark, **how):
        area = cover(name, **how)
        if area.max() <= 0:
            return None, area
        coat = np.empty_like(base)
        coat[:] = srgb(colour)
        mix(coat, srgb(dark), step(.4, .75, mid * .45 + rough * .55))
        return coat, area

    def put(coat, area, amount=1.):
        base[...] += (coat - base) * (area * amount)[..., None]

    # 自然地面：岩坡、河床、溪床、岸线，边界打散
    for name, colour, dark, dots in (("rock", "#8a765c", "#6f5e4a", .07), ("bed", "#837b60", "#696450", .1), ("creek", "#8b8266", "#6f6a52", .1),
                                     ("bank", "#948868", "#776c51", .06), ("lake", "#82937a", "#75866f", 0)):
        coat, area = lay(name, colour, dark, loose=True, soft=.22, blur=2.2)
        if coat is not None:
            if dots:
                coat *= (1 + .15 * specks(xs, zs, 61, .3, dots * .6) + .12 * specks(xs, zs, 62, .2, dots * .6))[..., None]
            put(coat, area, .88)
    crack = cracks(xs, zs, 41, 6.5, .018) * step(.42, .58, n(19, 14))
    stain = step(.62, .75, n(20, 5) * .7 + rough * .3)
    # 压实的土路、碎石路：两边散进土里
    for name, colour, dark in (("street", "#957e5e", "#7a654a"), ("gravel", "#857a68", "#6b6256")):
        coat, area = lay(name, colour, dark, soft=.26, blur=1.5)
        if coat is not None:
            coat *= (1 + .14 * specks(xs, zs, 63, .2, .04) + .12 * specks(xs, zs, 64, .3, .012))[..., None]
            put(coat, area, .92)
    # 水泥地坪：四米一块的分缝，缝里长草
    coat, area = lay("yard", "#9c907b", "#81755f", soft=.12, blur=.9)
    if coat is not None:
        joint = np.minimum(np.abs((xs + 2) % 4 - 2)[None], np.abs((zs + 2) % 4 - 2)[:, None])
        # 窄条子和碎边上不分缝，只有六米见方以上的地坪才有
        apron = nd.binary_dilation(nd.binary_opening(classes["yard"], np.ones((3, 3)), iterations=6), iterations=1)
        whole = nd.map_coordinates(apron.astype("f4"), calm, order=1, mode="nearest")
        seam = (1 - step(.03, .14, joint + (rough - .5) * .06)) * step(.5, .95, whole)
        slab = lattice(71, 4.)[((zs + 414) / 4).astype(int)][:, ((xs + 252) / 4).astype(int)]
        coat *= (1 + .12 * (slab - .5) * step(.5, .95, whole))[..., None]
        mix(coat, srgb("#5f5a44"), seam * .75)
        mix(coat, srgb("#7c8248"), step(.62, .8, seam * .5 + rough * .6) * .6)
        mix(coat, coat * .6, crack * .8)
        mix(coat, coat * .8, stain * .8)
        put(coat, area)
    # 沥青：路肩让土啃进来，轮迹磨亮，裂缝
    for name, colour, dark in (("plant", "#7d746d", "#6a625c"), ("county", "#6a625d", "#57504c")):
        coat, area = lay(name, colour, dark, soft=.1, blur=1.2)
        if coat is not None:
            shoulder = cover(name, soft=.34, blur=2.6)
            put(np.broadcast_to(srgb("#8f7f66"), base.shape), shoulder * (1 - area), .5)
            mix(coat, coat * .55, crack * .85)
            mix(coat, coat * .82, stain * .75)
            mix(coat, coat * 1.14, step(.6, .8, n(27, 4) * .7 + rough * .3) * .6)
            mix(coat, srgb("#a08a68"), step(.62, .85, n(26, 3.3) * .55 + rough * .45) * .4)
            put(coat, area)


def grit():
    """四米八一循环的细节图：砂、碎石、草梗。灰度，均值 0.491（着色器按 0.72 + 0.57 × 灰度 乘到底色上，均值处不改明暗）。"""
    size = 1024
    rng = np.random.default_rng(SEED)
    freq = np.hypot(*np.meshgrid(np.fft.fftfreq(size) * size, np.fft.fftfreq(size) * size))
    out = np.zeros((size, size), "f4")
    for low, high, amount in ((3, 14, .05), (14, 60, .075), (60, 240, .085), (240, 512, .05)):
        band = np.fft.ifft2(np.fft.fft2(rng.standard_normal((size, size))) * ((freq >= low) & (freq < high))).real
        out += (band / band.std() * amount).astype("f4")
    yy, xx = np.mgrid[-24:25, -24:25].astype("f4")
    for _ in range(620):                                  # 碎石：上亮下暗，根上一圈影
        a, b, t = rng.uniform(2.5, 9) , rng.uniform(.55, 1), rng.uniform(0, np.pi)
        u, v = xx * np.cos(t) + yy * np.sin(t), (yy * np.cos(t) - xx * np.sin(t)) / b
        d = np.hypot(u, v) / a
        body, ring = np.clip((1.05 - d) * 4, 0, 1), np.clip(1 - np.abs(d - 1.15) * 3, 0, 1)
        i, j = rng.integers(0, size, 2)
        jj, ii = (j + np.arange(-24, 25)) % size, (i + np.arange(-24, 25)) % size
        out[np.ix_(jj, ii)] += body * (rng.uniform(.0, .2) - yy / a * .1) - ring * (1 - body) * .16
    for _ in range(420):                                  # 草梗
        x, y, t, n = rng.uniform(0, size), rng.uniform(0, size), rng.uniform(0, 2 * np.pi), rng.integers(10, 34)
        bend, tone = rng.uniform(-.03, .03), rng.choice((-.2, .22))
        for k in range(n):
            t += bend
            x, y = (x + np.cos(t)) % size, (y + np.sin(t)) % size
            out[int(y), int(x)] += tone
            out[(int(y) + 1) % size, int(x)] += tone * .5
    out = np.clip(out, -.4, .42)
    return np.clip(out - out.mean() + .491, 0, 1)


def core_bytes():
    """坝区地皮：高度（毫米，int16）加每格两个三角在不在。"""
    data = np.load(CORE)
    height, face = data["H"], data["F"]
    assert height.shape == (CORE_D * 2 + 1, CORE_W * 2 + 1)
    return struct.pack("<4sHH", b"MWGC", height.shape[1], height.shape[0]) + np.round(height * 1000).astype("<i2").tobytes() + \
        np.packbits(face.reshape(-1), bitorder="little").tobytes()


def page_axes(a, b):
    xs = -249 + SPAN * a + (np.arange(PAGE) + .5) / PX
    zs = -411 + SPAN * b + (np.arange(PAGE) + .5) / PX
    return xs, zs


def tiles(xs, zs, draw):
    """一页拆成四块画，峰值内存只要四分之一；纹样按世界坐标取，块间不露缝。"""
    image = np.empty((len(zs), len(xs), 3), "f4")
    for rows in (slice(0, len(zs) // 2), slice(len(zs) // 2, None)):
        for cols in (slice(0, len(xs) // 2), slice(len(xs) // 2, None)):
            for chance in range(30):
                try:
                    image[rows, cols] = draw(xs[cols], zs[rows], (rows, cols))
                    break
                except MemoryError:                       # 别的程序把内存占满时等一等再画这一块
                    if chance == 29:
                        raise
                    time.sleep(10)
    return image


def soften(sem):
    """几层要先抹开边的语义；一次算好存下，免得每块重算整张图。"""
    out = {name + "_soft": nd.uniform_filter(sem[name].astype("f4"), size)
           for name, size in (("wood", 7), ("scree", 7), ("slag", 7), ("water", 5), ("field", 5), ("keep", 3), ("plough", 3))}
    out["trod_soft"] = nd.gaussian_filter(sem["trod"], 2)
    out["pond_soft"] = nd.uniform_filter(nd.binary_dilation(sem["pond"], iterations=10).astype("f4"), 9)
    return out


def work(job):
    name, out = job
    sem = {f.stem: np.load(f, mmap_mode="r") for f in CACHE.glob("*.npy")}      # 映射同一份，几个进程不各占一份内存
    if name == "core":
        xs, zs = (np.arange(CORE_W * PX) + .5) / PX, (np.arange(CORE_D * PX) + .5) / PX
        kinds = core_classes()[0]
        image = tiles(xs, zs, lambda x, z, _: ground(sem, x, z, kinds))
    else:
        a, b = map(int, name.split("_"))
        xs, zs = page_axes(a, b)
        pages = Path(find_unity_project()) / "Assets/Moonwatch/Textures/Materials"
        old = np.asarray(Image.open(pages / ("vale_%s.png" % name)).convert("RGB"), "f4")[::-1] / 255
        glow = nd.uniform_filter(old.max(-1), 31, mode="nearest")
        image = tiles(xs, zs, lambda x, z, part: ground(dict(sem, page=old[part], glow=glow[part]), x, z))
        # 图外是远景边环，最外三米回到原像素，接缝不露；水库面不动。
        inside = np.minimum(np.minimum(xs + 248, 472 - xs)[None], np.minimum(zs + 410, 190 - zs)[:, None])
        fade = step(0, 3, inside)
        lake = np.asarray(sampler(xs, zs)(sem["water"] & (np.arange(H)[:, None] * G + OZ > 150)))
        fade = fade * (1 - step(.4, .6, lake))
        image = old + (image - old) * fade[..., None]
    path = Path(out) / (("core" if name == "core" else "vale_" + name) + ".jpg")
    Image.fromarray((image[::-1] * 255 + .5).astype("u1")).save(path, quality=95, subsampling=0)
    return "%s %d KB" % (path.name, path.stat().st_size // 1024)


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--only")
    args.add_argument("--out", default=str(OUT))
    args.add_argument("--jobs", type=int, default=2)
    args.add_argument("--resume", action="store_true", help="接着上次没画完的画，已有的页跳过")
    args.add_argument("--reuse", action="store_true", help="沿用上次的语义栅格")
    args = args.parse_args()
    CACHE.mkdir(parents=True, exist_ok=True)
    Path(args.out).mkdir(parents=True, exist_ok=True)
    if not args.reuse or not (CACHE / "soil.npy").exists():
        fields = semantics()
        for name, field in {**fields, **soften(fields)}.items():
            np.save(CACHE / (name + ".npy"), field)
        del fields
    Image.fromarray((grit() * 255 + .5).astype("u1")).save(Path(args.out) / "grit.png")
    (Path(args.out) / "core.bytes").write_bytes(core_bytes())
    names = args.only.split(",") if args.only else ["core"] + ["%d_%d" % (a, b) for b in range(4) for a in range(4)]
    if args.resume:
        names = [n for n in names if not (Path(args.out) / (("core" if n == "core" else "vale_" + n) + ".jpg")).exists()]
    if not names:
        return
    with ProcessPoolExecutor(min(args.jobs, len(names))) as pool:
        for line in pool.map(work, [(n, args.out) for n in names]):
            print(line, flush=True)


if __name__ == "__main__":
    main()
