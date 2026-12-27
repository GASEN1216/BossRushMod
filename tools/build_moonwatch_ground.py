"""望月川地表重绘：写出 ArtSource/Moonwatch/ground/ 下的地表页（vale_*.jpg、core.jpg）、材质分布图 splat.png 和坝区地皮高度 core.bytes。

包里的外区地表每米只有十个像素，分区是直边矩形，林地边缘是一米一格的锯齿；坝区只有半米一格的顶点色，没有贴图。
这里沿用原来的底色和路网，按语义重画一遍：分区和林地边界用噪声打散，田里换成翻过的土，林下铺落叶，水边压成湿泥，
墙脚和物件根上补一圈暗边，路面加磨损和裂纹。厘米级的细节交给材质库平铺：splat.png 记每处铺的是草皮、翻土、碎石还是硬化路面
（四个通道，都不沾 = 压实的土），着色器照它挑纹样，两种之间按颗粒高低咬合。
ArtSource/Moonwatch/surface/run_surface.py 把它们压成带 mip 的贴图打进 moonwatch_surface 包，运行时由 MoonwatchSkin 换上去。

依赖：本机作者工程里的原地表页、docs/design/moonwatch-dam/layout.js、ArtSource/Moonwatch 的导出栅格、
ArtSource/Moonwatch/core_ground.npz（tools/export_moonwatch_core_ground.py 从 FBX 导出）、Assets/Moonwatch/moonwatch_greens.bytes
与 ArtSource/Moonwatch/furrows.npz（tools/build_moonwatch_greens.py 写出，先跑它）。
车辙存在 ArtSource/Moonwatch/tracks.npz：每辆车身后拖一段、灰场里几条运灰的老路。摆件挪过才要重算，
先跑 tools/moonwatch_art4.py scan 和 locate，再带 --tracks。
图外一圈边环（vale_rim_*）走不到但看得见，同样重画：语义从边界往外延伸，过了边界颜色和颗粒都不断。
边环的地形高低和水面存在 ArtSource/Moonwatch/outskirts.npz，地形动过才要带 --outskirts 重算（也要先 scan）。
用法：python -X utf8 tools/build_moonwatch_ground.py [--only 1_1,core,rim_0_1] [--out 目录] [--tracks] [--outskirts]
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
from scipy.special import ndtr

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
LAID = ROOT / "ArtSource/Moonwatch/ground/laid.npz"      # 哪里另铺了路面网格（tools/build_moonwatch_roads.py 写），那底下只画路肩
TRACKS = ROOT / "ArtSource/Moonwatch/tracks.npz"
OUTSKIRTS = ROOT / "ArtSource/Moonwatch/outskirts.npz"
FX0, FZ0, FW, FH = -344, -506, 912, 792                 # 连边环在内的范围（米），一米一格
EDGE = (-248, 472, -410, 190)                            # 走得到的范围：西、东、南、北
# 边环各页的左下角和大小（米），贴图坐标就按它铺
RIMS = {"0_0": (-341, -503, 158, 108), "0_1": (-341, -439, 94, 246), "0_2": (-341, -227, 94, 226), "0_3": (-341, -35, 94, 202), "0_4": (-341, 125, 110, 158),
        "1_0": (-267, -503, 212, 94), "1_4": (-303, 189, 264, 94), "2_0": (-57, -503, 194, 94), "2_4": (-73, 189, 226, 94), "3_0": (135, -503, 194, 94),
        "3_4": (119, 189, 226, 94), "4_0": (327, -503, 238, 94), "4_1": (471, -429, 20, 212), "4_2": (471, -219, 20, 194), "4_3": (471, -27, 20, 204),
        "4_4": (311, 165, 254, 118), "5_0": (489, -503, 76, 158), "5_1": (489, -347, 76, 130), "5_2": (489, -219, 76, 194), "5_3": (489, -27, 76, 246), "5_4": (489, 175, 76, 108)}
ASH = (-166, -12, 47)                                  # 灰场：圆心、半径
WIND = np.array([.95, .31])                            # 灰顺着山口的风走，条纹和灰垄都按它摆
# 灰场里运灰的老路（拐点，米）：从水泥路和县道岔进来，绕到各个灰堆前头
HAUL = (((-121, -34), (-146, -14), (-172, 6), (-204, 10)), ((-121, -34), (-150, -6), (-141, 16), (-166, 30)),
        ((-121, -37), (-150, -49), (-197, -45)))
VEHICLES = {"观光电瓶车": (1.15, .17), "小轿车": (1.45, .20), "废弃轿车": (1.45, .20), "牛车": (1.35, .12), "板车": (1.2, .10), "卖竹器的板车": (1.2, .10), "三轮车": (.9, .09),
            "兽医推车": (.5, .07), "叉车": (1.0, .22), "运兽笼车": (1.7, .26), "油罐拖车": (1.7, .26), "翻斗车": (1.75, .32), "运材卡车": (1.95, .34)}      # 轮距、轮宽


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


_cloth = []


def cloth():
    """一张四方连续、各个方向都一样的噪声：2048 见方，每 16 格一个大起伏，上面再叠三层一层比一层细的。
    方格插值的噪声一切阈值就露出横平竖直的马赛克，放大到游戏里像数码迷彩；只有一层起伏又成了奶牛斑。"""
    if not _cloth:
        dice, total = np.random.default_rng(SEED), 0
        for octave in range(4):
            grain = nd.gaussian_filter(dice.standard_normal((2048, 2048)).astype("f4"), 6.6 / 2 ** octave, mode="wrap")
            total = total + grain / grain.std() * .55 ** octave
        _cloth.append(ndtr(total / total.std() * .68).astype("f4"))
        _cloth.append(np.ascontiguousarray(_cloth[0].T[::-1]))
    return _cloth


def noise(seed, scale, xs, zs):
    """xs、zs 是行列坐标（可分离）。返回 0–1，起伏大约 scale 米一个；四方连续，图外照样取得到。"""
    table = cloth()[int(seed) & 1]
    u, v = (xs + 252) * 16 / scale + seed * 773.27 % 2048, (zs + 414) * 16 / scale + seed * 583.51 % 2048
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = (u - i).astype("f4"), (v - j).astype("f4")
    right, below, i, j = (i + 1) & 2047, (j + 1) & 2047, i & 2047, j & 2047
    top, low = table[j], table[below]
    a = top[:, i] + (top[:, right] - top[:, i]) * fu
    b = low[:, i] + (low[:, right] - low[:, i]) * fu
    return a + (b - a) * fv[:, None]


GRASS, CLODS, SHINGLE, PAVED, LITTER = range(5)         # 前四层是 splat.png 的通道，落叶单独一张 litter.png；次序与 MoonwatchSurface.shader 的 ids 一致
SPLAT = 2048
RIM_PX = 6.5                                             # 边环每米几个像素：只在镜头边上露一截


def lay(kind, index, amount):
    """材质分布：这一层盖上多少，底下的就少多少；index 为 None = 压实的土。"""
    if kind is None:
        return
    kind *= (1 - amount)[..., None]
    if index is not None:
        kind[..., index] += amount


def redden(base):
    """外区原来的土是一片黄赭，正午尤其像刷了一层漆：往红褐里带、降一点彩度，和官方农场镇的土色对齐。"""
    grey = base.mean(-1, keepdims=True)
    warm = grey + (base - grey) * .86
    return warm * np.array([.975, .912, .868], "f4")


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(base, colour, amount):
    base += (np.asarray(colour, "f4") - base) * amount[..., None]


def streak(seed, u, v, scale):
    """任意坐标上的平滑噪声；u、v 是同形的二维数组（米），拿来画顺风的长条。"""
    table = lattice(seed, scale)
    at = np.stack([(v + 800) / scale % (table.shape[0] - 2), (u + 800) / scale % (table.shape[1] - 2)]).astype("f4")
    return nd.map_coordinates(table, at, order=1, mode="nearest")


# ---------------------------------------------------------------- 车辙（只在摆件挪过之后重算）
def trails():
    """每段 = x0 z0 x1 z1、起点里程、轮距、轮宽、起止浓淡。车屁股后面拖一段，拐向最近的路；灰场的老路绕着障碍走。"""
    import heapq
    import pickle
    flag = grid("grid_flag.u8")
    lab, _ = nd.label((flag & 3) == 0)
    count = np.bincount(lab.ravel())
    count[0] = 0
    clear = nd.distance_transform_edt(lab == count.argmax()) * G
    road = np.fromfile(SRC / "terrain_splat.u8", "u1").reshape(H, W, 4).max(2) > 24
    off, near = nd.distance_transform_edt(~road, return_indices=True)
    cell = lambda x, z: (min(max(int((z - OZ) / G), 0), H - 1), min(max(int((x - OX) / G), 0), W - 1))
    rng, rows, seen = np.random.default_rng(SEED), [], set()

    def lay_down(points, gauge, width, strong, head):
        gone = np.r_[0, np.cumsum(np.hypot(*np.diff(points, axis=0).T))]
        fade = np.clip((gone[-1] - gone) / 2.2, 0, 1) * strong
        if head:
            fade *= np.clip(gone / 2.2, 0, 1)
        for k in range(len(points) - 1):
            rows.append((*points[k], *points[k + 1], gone[k], gauge, width, fade[k], fade[k + 1]))

    with open(ROOT / "Build/mw-art4/locate.pkl", "rb") as f:
        inst = pickle.load(f)
    for r in inst:
        if r["hits"] == 0 or r["kind"] not in VEHICLES:
            continue
        x, y, z = r["matrix"][:3, 3]
        key = r["kind"], round(float(x), 1), round(float(z), 1)
        if x > 474 or key in seen:
            continue
        seen.add(key)
        gauge, width = VEHICLES[r["kind"]]
        lean = r["matrix"][[0, 2], 0]
        lean = lean / np.hypot(*lean)
        best = None
        for sign in (1, -1):
            at, way, line = np.array([x, z], "f8"), lean * sign, []
            for k in range(int(rng.uniform(9, 17) / .5)):
                j, i = cell(*at)
                if k * .5 > 2.6 and clear[j, i] < gauge * .5 + .15:        # 头两米多还在车底下
                    break
                line.append(at.copy())
                if k * .5 > 2 and road[j, i]:
                    break
                if off[j, i] * G < 16:
                    goal = np.array([near[1, j, i] * G + OX, near[0, j, i] * G + OZ]) - at
                    turn = way[0] * goal[1] - way[1] * goal[0]
                    a = np.clip(turn / max(np.hypot(*goal), .5), -1, 1) * np.radians(5.5) * (np.dot(way, goal) > -.4 * np.hypot(*goal))
                    way = np.array([way[0] * np.cos(a) - way[1] * np.sin(a), way[1] * np.cos(a) + way[0] * np.sin(a)])
                at = at + way * .5
            if len(line) > 9 and (best is None or len(line) > len(best)):
                best = line
        if best is not None:
            lay_down(np.array(best), gauge, width, rng.uniform(.55, 1), False)
    def settle(x, z):
        """拐点压在障碍上就挪到旁边最近的空地。"""
        around = [(abs(dx) + abs(dz), int(x) + dx, int(z) + dz) for dx in range(-9, 10) for dz in range(-9, 10)]
        return next((a, b) for _, a, b in sorted(around) if clear[cell(a, b)] > 1.3)

    for stops in HAUL:
        path, stops = [], [settle(*p) for p in stops]
        for a, b in zip(stops, stops[1:]):
            start, goal = a, b
            cost, back, heap = {start: 0}, {}, [(0, start)]
            while heap:
                c, p = heapq.heappop(heap)
                if p == goal:
                    break
                for dx in (-1, 0, 1):
                    for dz in (-1, 0, 1):
                        q = p[0] + dx, p[1] + dz
                        free = clear[cell(*q)]
                        if q == p or not (-215 < q[0] < -95 and -65 < q[1] < 45) or free < .6 and q != goal:
                            continue
                        d = c + np.hypot(dx, dz) * (1 + 5 * max(0, 2.6 - free))
                        if d < cost.get(q, 1e9):
                            cost[q], back[q] = d, p
                            heapq.heappush(heap, (d, q))
            leg = [goal]
            while leg[-1] != start and leg[-1] in back:
                leg.append(back[leg[-1]])
            assert leg[-1] == start, "灰场的路走不通 %s %s" % (a, b)
            path += leg[::-1]
        line = np.array(path, "f8") + .5
        line = np.stack([nd.gaussian_filter1d(line[:, k], 3.5, mode="nearest") for k in range(2)], 1)
        lay_down(line, 1.95, .38, 1, True)
    np.savez_compressed(TRACKS, rows=np.array(rows, "f4"))
    print("tracks", len(seen), "vehicles", len(rows), "pieces")


def treads(rows, xs, zs):
    """（车轮压过的地方，轮边挤起来的土埂），都是 0–1。"""
    rut, lip = (np.zeros((len(zs), len(xs)), "f4") for _ in range(2))
    for x0, z0, x1, z1, gone, gauge, width, a, b in rows:
        reach = gauge / 2 + width + .35
        cols = slice(*np.searchsorted(xs, (min(x0, x1) - reach, max(x0, x1) + reach)))
        lines = slice(*np.searchsorted(zs, (min(z0, z1) - reach, max(z0, z1) + reach)))
        if cols.start >= cols.stop or lines.start >= lines.stop:
            continue
        x, z = np.meshgrid(xs[cols] - x0, zs[lines] - z0)
        long_ = np.hypot(x1 - x0, z1 - z0) + 1e-6
        dx, dz = (x1 - x0) / long_, (z1 - z0) / long_
        t, side = x * dx + z * dz, x * dz - z * dx
        off = np.abs(np.abs(side) - gauge / 2)
        inside = (t > -.08) & (t < long_ + .08)
        strong = (a + (b - a) * np.clip(t / long_, 0, 1)) * inside
        bar = .78 + .22 * np.sin((gone + t) / .55 * 2 * np.pi + np.sign(side) * off / width * 2)
        rut[lines, cols] = np.maximum(rut[lines, cols], step(width * .5 + .07, width * .5 - .06, off) * bar * strong)
        lip[lines, cols] = np.maximum(lip[lines, cols], np.exp(-((off - width * .5 - .13) / .09) ** 2) * strong)
    return rut, lip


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


SCENIC = (290, -302, 446, -140)                          # 景区：步道是暖色的砖，不是灰的
LOT = (352, -366, 424, -318)                             # 景区停车场：柏油一直铺到围栏，车位线照原样
AISLES = ((-120, 104, -55, 131),)                        # 磨机车间里画着黄线的运料道


def within(xs, zs, box, soft=.5):
    """方框里 1，框外 0。"""
    x0, z0, x1, z1 = box
    return (step(-soft, 0, np.minimum(xs - x0, x1 - xs))[None] * step(-soft, 0, np.minimum(zs - z0, z1 - zs))[:, None]).astype("f4")


def brick(page, xs, zs):
    """景区步道的砖和砖边那道青瓷色路沿。"""
    top = page.max(-1)
    dull = (top - page.min(-1)) / np.maximum(top, 1e-3)
    laid = (1 - step(.315, .345, dull)) * step(.035, .06, page[..., 0] - page[..., 1]) * step(.58, .64, top)
    return np.maximum(laid, step(.0, .05, page[..., 2] - page[..., 0])) * within(xs, zs, SCENIC)


def paving(page, xs, zs, reach, plazas, px):
    """原来那一页上哪些像素是铺过的：发灰的石板、水泥、柏油，和画在上面的浅线、红圈。路边照它走，和纹样严丝合缝。
    广场临河那一角原来一格一格缺着，抹开半米当塌口。px 是每米几个像素。"""
    top = page.max(-1)
    grey = 1 - step(.17, .23, (top - page.min(-1)) / np.maximum(top, 1e-3))
    stone = np.maximum(np.maximum(grey, step(.80, .88, top)), brick(page, xs, zs)) * reach
    stone = np.maximum(stone, within(xs, zs, LOT, .3))
    soft = nd.gaussian_filter(stone.astype("f4"), .14 * px)
    for x, z, r in plazas:
        far = np.hypot(xs[None] - x, zs[:, None] - z)
        if far.min() > r + 1:
            continue
        broken = nd.gaussian_filter(np.where(far < r, grey, 1).astype("f4"), .5 * px)
        soft = np.where(far < r - .9, np.minimum(soft + .25, broken * 1.1), soft)
        soft = np.where((np.abs(far - r + .2) < .75) & (page[..., 0] - page[..., 1] > .12), 1, soft)
    return soft.astype("f4")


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
    # 路网一米一格，格里存的是盖住几成：按格心插值取半，路边就是一条顺的线，不是一级级台阶。柏油和水泥算硬路，其余是土路
    def smooth(cells):
        j, i = np.meshgrid((np.arange(H) - 1.5) / 4, (np.arange(W) - 1.5) / 4, indexing="ij")
        return nd.map_coordinates(cells[1::4, 1::4].astype("f4") / 255, np.stack([j, i]).astype("f4"), order=1, mode="nearest").astype("f4")
    firm, lane = smooth(splat[..., :2].max(2)), smooth(splat[..., 2:].max(2))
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
    lots[int((LOT[1] - OZ) / G):int((LOT[3] - OZ) / G), int((LOT[0] - OX) / G):int((LOT[2] - OX) / G)] = True
    for k in floor:
        floor[k] &= ~lots & ~core
        mass |= nd.binary_dilation(floor[k][::4, ::4], iterations=5).repeat(4, 0).repeat(4, 1)
    keep = np.zeros((H, W), bool)
    for p in plan["plazas"]:
        x, z = p["center"]
        keep |= (xs[None] - x) ** 2 + (zs[:, None] - z) ** 2 <= (p["r"] + .4) ** 2
    keep |= lots
    keep |= water & (zs[:, None] > 150)
    known = ~nd.binary_dilation(keep | road & ~core, iterations=5) & ~mass & ~core & ~water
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
    # 坝区和外区拼接的那几列格子、最外一圈都不在可走图里：不是有东西压着，别描出一条笔直的暗线
    for view, at, low, high in ((solid.T, -OX, -OZ, CORE_D - OZ), (solid.T, CORE_W - OX, -OZ, CORE_D - OZ), (solid, -OZ, -OX, CORE_W - OX), (solid, CORE_D - OZ, -OX, CORE_W - OX)):
        at, along_it = int(at / G), slice(int(low / G) - 4, int(high / G) + 4)
        view[at - 4:at + 4, along_it] = view[at - 5, along_it] & view[at + 4, along_it]
    solid[:6] = solid[-6:] = False
    solid[:, :6] = solid[:, -6:] = False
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
    firm[core] = lane[core] = 0
    plazas = np.array([(*p["center"], p["r"]) for p in plan["plazas"]], "f4")
    reach = np.maximum(step(.08, .40, nd.gaussian_filter(firm, 2)), lots)      # 比路面宽出半米，边是顺的
    # 门口的台阶和垫板、景区窄步道、车间运料道也是铺出来的：从路面往外认，隔着土就停
    top = colour.max(-1)
    dull = (top - colour.min(-1)) / np.maximum(top, 1e-3)
    aisle = np.maximum.reduce([within(xs, zs, box) for box in AISLES]) > .5
    laid = (dull < .225) | (top > .78) | (brick(colour, xs, zs) > .5) | aisle & (colour[..., 0] - colour[..., 2] > .30) & (top > .8)
    seed = (reach > .9) | aisle & (dull < .19)
    near = nd.distance_transform_edt(~(reach > .9)) * G < 6
    narrow = (lane > .3) & (within(xs, zs, SCENIC) > .5)
    laid &= ~mass & (near | aisle | nd.binary_dilation(narrow, iterations=8))
    grown = nd.binary_propagation(seed & laid | narrow & laid, mask=laid)
    reach = np.maximum(reach, step(.2, .5, nd.gaussian_filter(nd.binary_closing(grown, iterations=2).astype("f4"), 1)))
    lane = lane * (1 - step(.2, .6, nd.gaussian_filter((narrow & grown).astype("f4"), 2)))
    for x, z, r in plazas:
        reach[(xs[None] - x) ** 2 + (zs[:, None] - z) ** 2 <= (r + .4) ** 2] = 1
    keep = water & (zs[:, None] > 150) & ~core                              # 水库面照原样；路和广场另按像素认
    return {"soil": soil, "colour": colour, "keep": keep, "reach": reach.astype("f4"), "plazas": plazas, "stone": paving(colour, xs, zs, reach, plazas, 4), "lane": lane, "inner": nd.gaussian_filter(nd.distance_transform_edt(lane > .5) * G, 1).astype("f4"), "core": core,
            "trod": (walk & (nd.distance_transform_edt(walk) * G > .7)).astype("f4"),
            "wood": floor["wood"], "scree": floor["scree"], "slag": floor["slag"], "pond": floor["pond"], "field": field, "plough": plough, "parcels": furrow["parcels"], "row": np.minimum(1, nd.gaussian_filter(crop, 1) * 3),
            "grass": np.clip(nd.gaussian_filter(grass, 2.2) * 3.4, 0, 1), "reed": np.clip(nd.gaussian_filter(reed, 4) * 5, 0, 1),
            "foot": nd.gaussian_filter(solid.astype("f4"), 1.1), "scarp": np.clip(nd.gaussian_filter(scarp, 1.2), 0, 2), "dry": dry.astype("f4"), "level": level.astype("f4"), "water": water}


def outskirts():
    """边环的地形高低和水面，一米一格，从拆开的出击包里取。"""
    from PIL import ImageDraw
    from scipy.interpolate import LinearNDInterpolator
    import moonwatch_art4 as art
    pack, dots, lake = art.Pack(art.WORK), [], Image.new("F", (FW, FH), -99)
    pen = ImageDraw.Draw(lake)
    for row in pack.rows:
        material = pack.materials[row["materials"][0]] if row["materials"] else {}
        wet = material.get("name") == "Vertex_One_Water"
        if not wet and not material.get("map", "").startswith("vale_rim_"):
            continue
        mesh = pack.meshes[row["mesh"]]
        points = np.asarray(pack.v[mesh["v0"]:mesh["v1"]]["pos"], "f8")
        if not wet:
            dots.append(points)
            continue
        for face in points[np.asarray(pack.t[mesh["t0"]:mesh["t1"]], "i8") - mesh["v0"]]:
            if face[:, 0].max() > FX0 and face[:, 0].min() < FX0 + FW and face[:, 2].max() > FZ0 and face[:, 2].min() < FZ0 + FH:
                pen.polygon([(x - FX0, z - FZ0) for x, _, z in face], fill=float(face[:, 1].mean()))
    dots = np.unique(np.concatenate(dots).round(2), axis=0)
    X, Z = np.meshgrid(FX0 + np.arange(FW) + .5, FZ0 + np.arange(FH) + .5)
    height = LinearNDInterpolator(dots[:, [0, 2]], dots[:, 1])(X, Z)
    known = np.isfinite(height)
    near = nd.distance_transform_edt(~known, return_distances=False, return_indices=True)
    np.savez_compressed(OUTSKIRTS, height=height[tuple(near)].astype("f2"), water=np.asarray(lake).astype("f2"))
    print("OUTSKIRTS_OK", len(dots), "地形点，水面", int((np.asarray(lake) > -50).sum()), "平方米")


def beyond(sem):
    """图外那一圈的高低、离水多远、高出水面多少，一米一格；图内这几项用原来的细格子。"""
    data = np.load(OUTSKIRTS)
    height, lake = data["height"].astype("f4"), data["water"].astype("f4")
    row, col = int(EDGE[2] - FZ0), int(EDGE[0] - FX0)
    inner = (slice(row, row + int(EDGE[3] - EDGE[2])), slice(col, col + int(EDGE[1] - EDGE[0])))
    j, i = int((EDGE[2] - OZ) / G), int((EDGE[0] - OX) / G)
    cells = lambda field: np.asarray(field)[j:j + 2400, i:i + 2880][2::4, 2::4]
    height[inner] = cells(grid("terrain_height.f32", "<f4"))
    water = lake > height + .02
    water[inner] = cells(sem["water"])
    dry, nearest = nd.distance_transform_edt(~water, return_indices=True)
    level = np.where(water, lake, 0)[tuple(nearest)]
    fall_z, fall_x = np.gradient(height)
    scarp = np.where(water, 0, np.clip(nd.gaussian_filter(np.hypot(fall_x, fall_z), .7), 0, 2))
    return {"rim_dry": dry.astype("f4"), "rim_level": np.where(water, 0, height - level).astype("f4"), "rim_scarp": scarp.astype("f4"), "rim_water": water}


def window(sem, x0, z0, wide, deep, pad=14):
    """一页连四周一圈的语义。图外照着图内翻过去：边界两边的土色、草、林子、碎石全接得上；离边界越远翻得越乱，看不出对称。
    没有摆件的地方不画物件的根，庄稼到边界为止，土路走出去三四十米就埋进草里。"""
    at = x0 - pad, z0 - pad
    xs, zs = (o + (np.arange(int((s + 2 * pad) / G)) + .5) * G for o, s in zip(at, (wide, deep)))
    X, Z = np.meshgrid(xs, zs)
    out = np.maximum(np.maximum(np.maximum(EDGE[0] - X, X - EDGE[1]), np.maximum(EDGE[2] - Z, Z - EDGE[3])), 0)
    stray = np.minimum(out * .35, 15) * 2
    fold = lambda v, lo, hi: np.where(v < lo, 2 * lo - v, np.where(v > hi, 2 * hi - v, v))
    U = fold(X + (noise(120, 33, xs, zs) - .5) * stray, EDGE[0], EDGE[1])
    V = fold(Z + (noise(121, 33, xs, zs) - .5) * stray, EDGE[2], EDGE[3])
    i, j = np.clip(((U - OX) / G).astype(int), 0, W - 1), np.clip(((V - OZ) / G).astype(int), 0, H - 1)
    own = {name: np.asarray(sem[name])[j, i] for name in ("soil", "wood", "wood_soft", "scree_soft", "slag_soft", "field_soft", "plough_soft", "row", "grass", "reed", "lane", "inner",
                                                           "trod_soft", "pond_soft", "water_soft", "keep_soft", "stone", "foot", "scarp", "dry", "level")}
    outside = out > 0
    if outside.any():
        tame = 1 - step(0, 5, out)
        for name in ("field_soft", "plough_soft", "row", "trod_soft", "pond_soft", "keep_soft", "foot", "stone", "reed"):
            own[name] = own[name] * tame
        own["lane"] = own["lane"] * (1 - step(24, 46, out + (noise(122, 9, xs, zs) - .5) * 16))
        # 图外没有一株株的草，草皮画得比图内密一点才不显秃
        thick = step(.30, .62, noise(123, 14, xs, zs) * .6 + noise(124, 3.5, xs, zs) * .4) * .75 * step(0, 6, out)
        own["grass"] = np.maximum(own["grass"], thick * (1 - own["scree_soft"]) * (1 - own["slag_soft"]) * (1 - .6 * own["wood_soft"]))
        v, u = Z - FZ0 - .5, X - FX0 - .5
        for name in ("dry", "level", "scarp"):
            ours = nd.map_coordinates(np.asarray(sem["rim_" + name]), np.stack([v, u]).astype("f4"), order=1, mode="nearest")
            own[name] = np.where(outside, ours, own[name])
        wet = nd.map_coordinates(np.asarray(sem["rim_water"]).astype("f4"), np.stack([v, u]).astype("f4"), order=1, mode="nearest")
        own["water_soft"] = np.where(outside, wet, own["water_soft"])
    return dict(sem, at=at, **own)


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
    classes["yard"][:, gx > 204.4] = False                    # 开关站场坪到东边坎脚为止，坎上那一小撮是错色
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


def pick(seed, scale, xs, zs):
    """每个像素落在哪一格，那一格的随机数。"""
    table = lattice(seed, scale)
    return table[np.floor((zs + 414) / scale).astype(int) % len(table)][:, np.floor((xs + 252) / scale).astype(int) % len(table)]


def sampler(xs, zs, wx=None, wz=None, at=(OX, OZ)):
    u, v = np.meshgrid((xs - at[0]) / G - .5, (zs - at[1]) / G - .5)
    if wx is not None:
        u, v = u + wx / G, v + wz / G
    where = np.stack([v, u]).astype("f4")
    return lambda field, order=1: nd.map_coordinates(np.asarray(field, "f4"), where, order=order, mode="nearest", prefilter=False)


def cracks(xs, zs, seed, scale, width):
    """路面裂纹：不规则的大板块沿着边裂开，缝歪歪扭扭，裂一截就断了。width 是缝宽（米）。"""
    n = lambda k, size: noise(seed + k, size, xs, zs)
    u = xs[None] + (n(1, scale * .5) - .5) * scale * .3 + (n(2, 1.1) - .5) * .3
    v = zs[:, None] + (n(3, scale * .5) - .5) * scale * .3 + (n(4, 1.1) - .5) * .3
    gap = plates(u / scale, v / scale, seed) * scale
    return (1 - step(width * .35, width * 1.3, gap)) * step(.42, .58, n(5, scale * .8))


def plates(u, v, seed):
    """不规则的板块，坐标按块的大小算。返回离最近一条分界线多远（真距离：板块交点上才不会糊成一团）。"""
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    odds = np.random.default_rng(SEED + 100 + seed).random((64, 64, 2), "f4")
    near, next_ = (np.full(u.shape + (3,), 9, "f4") for _ in range(2))      # 最近、次近的板块心：平方距离、x、z
    for di in (-1, 0, 1):
        for dj in (-1, 0, 1):
            luck = odds[(j + dj) & 63, (i + di) & 63]
            x, z = i + di + .1 + .8 * luck[..., 0], j + dj + .1 + .8 * luck[..., 1]
            here = np.stack([(x - u) ** 2 + (z - v) ** 2, x - u, z - v], -1).astype("f4")
            closer, second = here[..., :1] < near[..., :1], here[..., :1] < next_[..., :1]
            next_ = np.where(closer, near, np.where(second, here, next_))
            near = np.where(closer, here, near)
    return (next_[..., 0] - near[..., 0]) / (2 * np.maximum(np.hypot(next_[..., 1] - near[..., 1], next_[..., 2] - near[..., 2]), 1e-3))


def specks(xs, zs, seed, size, chance):
    """小石子：每格最多一颗，圆的，朝太阳一侧亮、背着的一侧暗，脚下带一点影。返回 -1–1。"""
    u, v = (xs + 252) / size, (zs + 414) / size
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    luck = (pick(seed, size, xs, zs) - (1 - chance)) / chance              # 这一格的随机数同时定下位置和大小
    out = np.zeros(luck.shape, "f4")
    at = np.nonzero(luck > 0)
    luck = luck[at]
    fat = .24 + .13 * (luck * 113.7 % 1)
    dx = (u - i)[at[1]] - (fat + (1 - 2 * fat) * (luck * 7.13 % 1))
    dz = (v - j)[at[0]] - (fat + (1 - 2 * fat) * (luck * 31.7 % 1))
    body = 1 - step(.7, 1.2, np.hypot(dx, dz) / fat)
    shade = 1 - step(.7, 1.5, np.hypot(dx - fat * .55, dz + fat * .4) / fat)
    out[at] = body * (.45 + .75 * (dz * .55 - dx * .8) / fat) - (1 - body) * shade * .6
    return out


def ground(sem, xs, zs, core=None, kind=None):
    """返回 (高, 宽, 3) 的 sRGB 0–1，行随 z 增大。kind 给 (高, 宽, 5) 的零数组就顺手记下材质分布。"""
    n = lambda seed, scale: noise(seed, scale, xs, zs)
    wx = (n(1, 24) - .5) * 9 + (n(2, 7) - .5) * 4 + (n(3, 2.2) - .5) * 1.5 + (n(4, .7) - .5) * .6
    wz = (n(5, 24) - .5) * 9 + (n(6, 7) - .5) * 4 + (n(7, 2.2) - .5) * 1.5 + (n(8, .7) - .5) * .6
    at = sem.get("at", (OX, OZ))
    wide = sampler(xs, zs, wx * .9, wz * .9, at)
    far, near, still = sampler(xs, zs, wx * 1.5, wz * 1.5, at), sampler(xs, zs, wx * .33, wz * .33, at), sampler(xs, zs, at=at)
    base = np.stack([far(sem["soil"][..., k]) for k in range(3)], -1)
    # 正午太阳下原来的土色发白：整体压一档，越亮压得越多
    glare = base.max(-1, keepdims=True)
    base *= .88 * np.minimum(1, (.60 + .35 * np.maximum(glare - .60, 0)) / np.maximum(glare, 1e-3))
    base = redden(base)
    fine, mid, big = n(11, .35), n(12, 2.6), n(13, 11)
    rough = fine * .4 + n(14, .9) * .35 + mid * .25

    # 土：干湿两档，薄薄一层砂，碎石子交给 grit
    mix(base, base * 1.13 + .012, step(.55, .8, big * .6 + mid * .4) * .8)
    mix(base, base * np.array([.80, .78, .74], "f4"), step(.52, .78, n(15, 9) * .62 + rough * .38) * .75)
    base *= (.93 + .14 * rough)[..., None]

    # 草皮：跟着植被表的疏密走，边缘碎
    turf = near(sem["grass"])
    # 坝区走人走车的地方多，草长得薄：没有一株株的草，地皮上也有几片贴地的短草和苔；出了坝区十来米慢慢收掉，拼接处不断
    out = np.maximum(np.maximum(-xs, xs - CORE_W)[None], np.maximum(-zs, zs - CORE_D)[:, None])
    if out.min() < 20:
        turf = np.maximum(turf, .66 * step(.47, .70, n(125, 12) * .55 + n(126, 3.2) * .45) * (1 - step(2, 15, out + (mid - .5) * 8)))
    ragged = (n(16, .5) - .5) * .5 + (n(82, .22) - .5) * .35 + (n(83, 1.3) - .5) * .45
    bite = step(.22, .92, turf * .9 + ragged)
    mix(base, srgb("#6a7238"), bite * .8)
    mix(base, srgb("#55622f"), step(.55, 1.15, turf * .8 + ragged * 1.2 + (mid - .5) * .3) * .62)
    lay(kind, GRASS, step(.1, .8, bite))

    # 林下落叶与乱石坡
    trod = .55 * near(sem["trod_soft"]) if sem["wood"].any() else 0
    region = lambda name: step(.3, .7, wide(sem[name + "_soft"]) + (rough - .5) * .6)
    wood = step(.3, .7, sampler(xs, zs, wx * 1.7, wz * 1.7, at)(sem["wood_soft"]) + (rough - .5) * .6)
    if wood.max() > 0:
        # 一片片的陈叶、腐土和苔，叶子的纹样由落叶那一层材质给；别再撒单个像素的彩点，放大了就是马赛克
        litter = np.empty_like(base)
        litter[:] = srgb("#6b6142")
        mix(litter, srgb("#4b4430"), step(.42, .66, n(31, 1.3) * .5 + rough * .5) * .8)
        mix(litter, srgb("#86693f"), step(.48, .70, n(32, .9) * .45 + n(33, 4.5) * .55) * .6)
        mix(litter, srgb("#646b3b"), step(.54, .72, n(34, 2.4) * .6 + rough * .4) * .6)
        litter *= (1 + .10 * specks(xs, zs, 31, .3, .3))[..., None]
        base += (litter - base) * (wood * (.92 - trod))[..., None]
        lay(kind, LITTER, wood * (.86 - trod))
        lay(kind, GRASS, wood * step(.56, .74, n(34, 2.4) * .6 + rough * .4) * .5)
    for name, colour, dark in (("scree", "#7f776a", "#645c51"), ("slag", "#736a60", "#5a514a")):
        scree = region(name)
        if scree.max() > 0:
            rock = np.empty_like(base)
            rock[:] = srgb(colour)
            mix(rock, srgb(dark), step(.45, .7, n(17, 1.4) * .6 + rough * .4))
            rock *= (1 + .15 * specks(xs, zs, 23, .4, .05) + .11 * specks(xs, zs, 24, .2, .04))[..., None]
            base += (rock - base) * (scree * (.85 - trod))[..., None]
            lay(kind, SHINGLE, scree * (.95 - trod))
    # 鱼塘底整片画满，水面透下去才是一个色
    pond = step(.05, .3, still(sem["pond_soft"]))
    if pond.max() > 0:
        silt = np.empty_like(base)
        silt[:] = srgb("#5f5a46")
        silt *= (.96 + .08 * mid)[..., None]
        base += (silt - base) * (pond * step(.4, .8, still(sem["water_soft"])))[..., None]
        lay(kind, None, pond)

    if core is None and xs[0] < ASH[0] + ASH[2] + 14 and xs[-1] > ASH[0] - ASH[2] - 14 and zs[0] < ASH[1] + ASH[2] + 14 and zs[-1] > ASH[1] - ASH[2] - 14:
        ashes(base, xs, zs, wx, wz, rough, mid, n, kind)
    if core is None:
        rut, lip = treads(sem["tracks"], xs, zs)
        if rut.max() > 0:
            base *= (1 - .30 * rut * (1 - .25 * rough))[..., None]
            base *= (1 + .13 * lip * (1 - rut))[..., None]
            lay(kind, None, rut * .8)

    # 翻过的地：深色湿土，根边更深
    field = step(.35, .65, np.maximum(near(sem["field_soft"]), still(sem["plough_soft"])) + (rough - .5) * .3)
    if field.max() > 0:
        earth = np.empty_like(base)
        earth[:] = srgb("#7a5a40")
        mix(earth, srgb("#5c432f"), step(.4, .72, rough))
        lay(kind, CLODS, field)
        earth *= (1 + .2 * specks(xs, zs, 25, .2, .1))[..., None]
        base += (earth - base) * (field * .82)[..., None]
        base *= (1 - .2 * still(sem["row"]) * field)[..., None]
        furrow(base, sem, xs, zs, still, rough, fine)

    # 路面另有一层网格铺着：底下和路边一溜画成压实的土夹碎石，路边碎口露出来的就是它
    laid = nd.map_coordinates(sem["laid"], np.stack(np.meshgrid((zs - FZ0) / G - .5, (xs - FX0) / G - .5, indexing="ij")).astype("f4"), order=1, mode="nearest") / 60.
    made = step(-1.1, -.45, laid + (rough - .5) * .5)

    # 陡坎：雨水冲出来的黄土面，碎石多，上沿草根发暗
    bluff = step(.36, .86, still(sem["scarp"]) + (rough - .5) * .5 + (mid - .5) * .35)
    if bluff.max() > 0:
        clay = base * .84
        mix(clay, srgb("#866a4b"), np.full(rough.shape, .55, "f4"))
        mix(clay, srgb("#64503c"), step(.42, .72, mid * .35 + rough * .65))
        mix(clay, srgb("#6b6a3f"), step(.58, .8, n(105, 1.6) * .6 + rough * .4) * .6)
        lay(kind, CLODS, bluff * (1 - .8 * wood) * .8)
        clay *= (1 + .16 * specks(xs, zs, 26, .2, .08))[..., None]
        base += (clay - base) * (bluff * (1 - .8 * wood) * .75)[..., None]

    if core is None:
        shore(base, sem, xs, zs, still, near, rough, n, kind)
    if core is not None:
        paint_core(base, core, xs, zs, rough, mid, n, kind, 1 - made)
        firm = nd.gaussian_filter(np.maximum.reduce([core[k] for k in ("yard", "street", "gravel", "plant", "county")]).astype("f4"), 1.)
        u, v = np.meshgrid(xs * 2, zs * 2)
        built = nd.map_coordinates(firm, np.stack([v, u]).astype("f4"), order=1, mode="nearest")
        shore(base, sem, xs, zs, still, near, rough, n, kind, 1 - step(.3, .6, built))
    else:
        # 土路：车压人走出来的一条，比两边实、浅，两道车辙印，当中和路边长着草
        lane = step(.22, .80, near(sem["lane"]) + (rough - .5) * .75)
        if xs[0] < CORE_W + 8 and xs[-1] > CORE_W and zs[0] < CORE_D and zs[-1] > 0:      # 东边两条土路进坝区就没有了：到拼接线前散进土里
            lane = lane * np.where((xs > CORE_W)[None] & ((zs > 0) & (zs < CORE_D))[:, None], step(.5, 7, xs[None] - CORE_W + (rough - .5) * 3), 1)
        if lane.max() > 0:
            packed = base * np.array([1.12, 1.10, 1.06], "f4") + .02
            mix(packed, srgb("#a3937a"), np.full(rough.shape, .5, "f4"))
            inner = near(sem["inner"]) + (mid - .5) * .25
            wheel = np.exp(-((inner - .72) / .20) ** 2)
            packed *= (1 - .24 * wheel * (.6 + .4 * rough))[..., None]
            mix(packed, srgb("#6f7142"), step(.55, .9, step(1.15, 1.5, inner) * .6 + ragged + .12) * .55)
            packed *= (1 + .12 * specks(xs, zs, 29, .25, .05))[..., None]
            base += (packed - base) * (lane * (.45 + .5 * step(0, .55, inner)))[..., None]
            lay(kind, None, lane * .9)
            lay(kind, SHINGLE, lane * .5 * (1 - wheel))
        # 路、广场：保留原像素，只在边上让土和草啃进来，路面加磨损裂纹
        hold = still(sem["keep_soft"])
        stone = sem["paved"] if "paved" in sem else still(sem["stone"])
        mask = np.maximum(step(.28, .72, hold), step(.34, .66, stone + (rough - .5) * .3))
        mask *= step(1.3, 1.95, -laid) * step(35.5, 37, np.hypot(xs[None] - 44, zs[:, None] + 170))      # 旧贴图里的路面、红圈，新路旁边一点不留
        origin = sem["page"]
        # 灰场和浅色广场在正午太阳下白得没有层次：三米见方的平均亮度越高压得越多，柏油和标线不动
        bright = sem["glow"][..., None]
        origin = nd.gaussian_filter(origin, (.85, .85, 0))                                       # 原贴图的白线是一格一格的台阶，抹顺
        worn = origin * np.minimum(1, (.56 + .3 * np.maximum(bright - .56, 0)) / np.maximum(bright, 1e-3))
        worn = worn * (.95 + .1 * rough)[..., None]
        glaze = step(0, .06, worn[..., 2] - worn[..., 0])                                        # 青瓷色的路沿和车位：露天多少年，釉色早褪了
        mix(worn, worn.mean(-1, keepdims=True) * np.array([.88, 1.0, .98], "f4") * .92, glaze * .62)
        mix(worn, worn * .62, cracks(xs, zs, 41, 5.5, .068) * step(.45, .6, n(19, 14)) * .8)
        mix(worn, worn * .84, step(.62, .75, n(20, 5) * .7 + rough * .3) * .7)
        mix(worn, base, step(.6, .82, n(26, 3.3) * .55 + rough * .45) * .35)
        base += (worn - base) * mask[..., None]
        # 灰的是柏油、水泥，带黄的是土路
        hard = np.maximum(1 - step(.14, .26, (origin.max(-1) - origin.min(-1)) / np.maximum(origin.max(-1), 1e-3)), np.maximum(brick(origin, xs, zs), within(xs, zs, LOT)))
        lay(kind, None, mask * (1 - hard))
        lay(kind, PAVED, mask * hard)
    if made.max() > 0:
        shoulder = base * np.array([1.05, 1.04, 1.03], "f4")
        mix(shoulder, srgb("#8a7a62"), np.full(rough.shape, .55, "f4"))
        mix(shoulder, srgb("#6c5f4d"), step(.46, .74, n(131, 1.7) * .5 + rough * .5) * .6)
        shoulder *= (1 + .16 * specks(xs, zs, 132, .3, .10) + .12 * specks(xs, zs, 133, .2, .12))[..., None]
        base += (shoulder - base) * (made * .82)[..., None]
        lay(kind, SHINGLE, made * .75)

    # 墙脚、物件根上的暗边：把东西压在地上
    solid = still(sem["foot"])
    base *= (1 - .26 * step(.08, .8, solid))[..., None]
    return np.clip(base, 0, 1)


def shore(base, sem, xs, zs, still, near, rough, n, kind, natural=1.):
    """岸边：贴着水线是发绿的湿泥，往上一截冲刷出来的卵石，再往上是涨水时留下的一线枯枝败叶和泛白的水渍。"""
    dry = np.maximum(still(sem["dry"]) + (n(18, 3) - .5) * 1.6 + (rough - .5) * .7, 0)
    low = (1 - step(1.2, 2.6, still(sem["level"]))) * natural
    damp = (1 - step(.3, 3.2, dry)) * low
    mix(base, srgb("#665947"), damp * .8)
    mix(base, srgb("#565a3c"), (1 - step(.15, 1.1, dry)) * low * .55)
    lay(kind, None, damp * .85)
    wash = step(.5, 1.3, dry) * (1 - step(2.4, 4.4, dry)) * low * step(.40, .60, n(110, 5) * .6 + rough * .4)
    if wash.max() > 0:
        shingle = np.empty_like(base)
        shingle[:] = srgb("#81786a")
        mix(shingle, srgb("#5f584c"), step(.45, .7, rough))
        shingle *= (1 + .26 * specks(xs, zs, 111, .42, .10) + .18 * specks(xs, zs, 112, .24, .10))[..., None]
        base += (shingle - base) * (wash * .62)[..., None]
        lay(kind, SHINGLE, wash * .85)
    mix(base, srgb("#cbb78d"), np.exp(-((dry - 3.6) / .5) ** 2) * low * .34 * step(.38, .66, n(115, 3.2) * .7 + rough * .3))
    drift = np.exp(-((dry - 2.7 - (n(113, 4) - .5) * 1.5) / .15) ** 2) * low * step(.46, .60, n(114, 2.4) * .7 + rough * .3)
    mix(base, srgb("#4a4030"), drift * .60)
    reeds = step(.35, .7, near(sem["reed"]) + (rough - .5) * .4)
    mix(base, srgb("#56603a"), reeds * .65)
    lay(kind, GRASS, reeds * .7)


def pitching(xs, zs, wide, tall, seed):
    """浆砌块石：错开缝的不规则石块。返回（离缝多远，这块石头的随机数）。"""
    u, v = np.meshgrid((xs + 252) / wide, (zs + 414) / tall)
    cx, cz = np.floor(u).astype(int), np.floor(v).astype(int)
    jitter = np.random.default_rng(SEED + seed).random((64, 64, 3), "f4")
    first, second, tone = np.full(u.shape, 9, "f4"), np.full(u.shape, 9, "f4"), np.zeros(u.shape, "f4")
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            odds = jitter[(cz + dz) & 63, (cx + dx) & 63]
            d = np.hypot((cx + dx + .18 + .64 * odds[..., 0] + .5 * ((cz + dz) & 1) - .25 - u) * wide, (cz + dz + .22 + .56 * odds[..., 1] - v) * tall)
            closer = d < first
            second = np.where(closer, first, np.minimum(second, d))
            tone = np.where(closer, odds[..., 2], tone)
            first = np.where(closer, d, first)
    return second - first, tone


def ashes(base, xs, zs, wx, wz, rough, mid, n, kind):
    """灰场：几十年倒下来的水泥窑灰。底下是结过壳、裂成块的老灰，上面盖着顺风拖开的浮灰，浮灰上有风吹出来的细垄。"""
    X, Z = np.meshgrid(xs, zs)
    far = np.hypot(X - ASH[0], Z - ASH[1]) + wx * .9 + wz * .6
    u, v = X * WIND[0] + Z * WIND[1], Z * WIND[0] - X * WIND[1]
    # 边上不是一圈圆：浮灰顺风伸出一条条舌头
    tongue = streak(91, u / 5.5, v, 3.4) * .6 + streak(92, u / 4, v, 1.3) * .4
    area = 1 - step(-7, 5, far - ASH[2] - (tongue - .5) * 26)
    if area.max() <= 0:
        return
    # 老灰壳：两米来宽的板块，缝里发黑
    grid_x, grid_z = (X + wx * .22) / 1.5, (Z + wz * .22) / 1.5
    cx, cz = np.floor(grid_x).astype(int), np.floor(grid_z).astype(int)
    jitter = np.random.default_rng(SEED + 5).random((64, 64, 3), "f4")
    first, second, tone = np.full(X.shape, 9, "f4"), np.full(X.shape, 9, "f4"), np.zeros(X.shape, "f4")
    for dx in (-1, 0, 1):
        for dz in (-1, 0, 1):
            pick = jitter[(cz + dz) & 63, (cx + dx) & 63]
            d = np.hypot(cx + dx + pick[..., 0] - grid_x, cz + dz + pick[..., 1] - grid_z)
            closer = d < first
            second = np.where(closer, first, np.minimum(second, d))
            tone = np.where(closer, pick[..., 2], tone)
            first = np.where(closer, d, first)
    gap = 1 - step(.02, .05 + .09 * n(104, 2.2), second - first)
    crust = np.empty_like(base)
    crust[:] = srgb("#827a6d")
    crust *= (.93 + .15 * tone + .08 * (rough - .5))[..., None]
    mix(crust, srgb("#5a5349"), step(.52, .74, n(94, 7) * .6 + mid * .4) * .55)          # 积过水的洼处
    mix(crust, srgb("#544d44"), gap * step(.42, .64, n(95, 5) * .7 + mid * .3) * .8)
    mix(crust, srgb("#8d6f4e"), step(.66, .82, n(96, 6) * .6 + rough * .4) * .5)          # 灰薄的地方露出底下的黄土
    # 浮灰：顺风的长条，迎风一侧厚而亮
    drift = streak(97, u / 6.5, v, 2.6) * .55 + streak(98, u / 3.5, v, .9) * .25 + n(99, 12) * .35
    loose = step(.50, .66, drift)
    edge = np.exp(-((drift - .515) / .022) ** 2)
    dust = np.empty_like(base)
    dust[:] = srgb("#aea593")
    mix(dust, srgb("#9a9180"), step(.35, .7, streak(100, u / 9, v, 1.7)))
    ripple = np.sin((u + .5 * np.sin(v * .8) + (streak(101, u, v, 2.4) - .5) * 1.6) / .95 * 2 * np.pi)
    dust *= (1 + .034 * ripple * step(.48, .74, n(102, 8)))[..., None]
    dust *= (.96 + .08 * rough)[..., None]
    mix(crust, dust, loose)
    mix(crust, srgb("#5f584e"), edge * (1 - loose) * .38)                                 # 浮灰脚下一线阴影，看得出有厚度
    # 炉渣和没磨碎的熟料
    slag = step(.60, .74, n(103, 4.5) * .6 + rough * .4)
    crust *= (1 + (.16 * specks(xs, zs, 27, .25, .07) - .20 * (specks(xs, zs, 28, .3, .05) > .3)) * slag)[..., None]
    base += (crust - base) * (area * .96)[..., None]
    if kind is not None:
        lay(kind, None, area)
        lay(kind, SHINGLE, area * slag * .8 * (1 - loose))
        lay(kind, CLODS, area * loose * .45)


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


def paint_core(base, core, xs, zs, rough, mid, n, kind=None, bare=1.):
    classes = core
    u, v = np.meshgrid(xs * 2, zs * 2)
    wx, wz = (n(51, 1.7) - .5) * 1.1 + (n(52, .5) - .5) * .5, (n(53, 1.7) - .5) * 1.1 + (n(54, .5) - .5) * .5
    # 土路、碎石、地坪到了坝区边上散进土里：外区没有接着的那一截，不能顺着拼接线齐齐切断
    inner = np.minimum(np.minimum(xs, CORE_W - xs)[None], np.minimum(zs, CORE_D - zs)[:, None])
    rim = step(.4, 3.4, inner + (rough - .5) * 3 + (mid - .5) * 4)
    joined = (1 - step(3.2, 4.6, np.abs(zs - 88.6)))[:, None] * (1 - step(5, 8, xs))[None]                    # 西边这条碎石路外头接着土路：只在线上咬几十厘米
    rim = np.maximum(rim, joined * step(.05, 1.1, inner + (rough - .5) * 1.5))
    calm, wild = np.stack([v, u]).astype("f4"), np.stack([v + wz * 2.4, u + wx * 2.4]).astype("f4")

    def cover(name, soft=.16, loose=False, blur=1.15):
        field = nd.gaussian_filter(classes[name].astype("f4"), blur)
        value = nd.map_coordinates(field, wild if loose else calm, order=1, mode="nearest")
        value = step(.5 - soft, .5 + soft, value + (rough - .5) * (.5 if loose else .22))
        if name in ("yard", "plant", "county"):
            value = value * bare                              # 这几样另铺了路面网格
        return value * rim if name in ("street", "gravel", "yard", "plant", "rock") else value

    def coated(name, colour, dark, **how):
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
        coat, area = coated(name, colour, dark, loose=True, soft=.22, blur=2.2)
        if coat is not None:
            if dots:
                coat *= (1 + .15 * specks(xs, zs, 61, .3, dots * .6) + .12 * specks(xs, zs, 62, .2, dots * .6))[..., None]
            put(coat, area, .88)
            lay(kind, SHINGLE if dots else None, area * (.7 if name == "rock" else .9))
    # 尾水渠两岸和厂房四周那圈直边是人砌的：浆砌块石护坡，勾缝发白，近水长青苔
    gx, gz = np.arange(classes["bank"].shape[1]) * .5, np.arange(classes["bank"].shape[0]) * .5
    built = classes["bank"] & (gz > 71)[:, None] & ((gx > 80) & (gx < 143))[None]
    area = step(.42, .62, nd.map_coordinates(nd.gaussian_filter(built.astype("f4"), 1.), calm, order=1, mode="nearest") + (rough - .5) * .10)
    if area.max() > 0:
        gap, tone = pitching(xs, zs, 1.05, .72, 9)
        stone = np.empty_like(base)
        stone[:] = srgb("#847b6c")
        stone *= (.80 + .40 * tone + .16 * (rough - .5))[..., None]
        mix(stone, srgb("#75654f"), step(.74, .86, tone) * .6)
        joint = 1 - step(.03, .13, gap)
        mix(stone, srgb("#a39b89"), joint * .62)
        stone *= (1 - .30 * np.exp(-((gap - .16) / .05) ** 2))[..., None]
        mix(stone, srgb("#5d6340"), step(.58, .78, n(68, 3.4) * .55 + rough * .45) * .55)      # 青苔
        mix(stone, srgb("#6f7244"), joint * step(.55, .7, n(69, 1.3)) * .6)                    # 缝里长草
        fallen = step(.76, .84, n(70, 6) * .7 + rough * .3)                                    # 塌掉一两处，露出土
        put(stone, area * (1 - fallen))
        lay(kind, PAVED, area * (1 - fallen) * .55)
    crack = cracks(xs, zs, 41, 5.5, .068) * step(.42, .58, n(19, 14))
    stain = step(.62, .75, n(20, 5) * .7 + rough * .3)
    # 压实的土路、碎石路：两边散进土里
    for name, colour, dark in (("street", "#957e5e", "#7a654a"), ("gravel", "#857a68", "#6b6256")):
        coat, area = coated(name, colour, dark, soft=.26, blur=1.5)
        if coat is not None:
            coat *= (1 + .14 * specks(xs, zs, 63, .2, .04) + .12 * specks(xs, zs, 64, .3, .012))[..., None]
            # 两道车辙顺着路走，当中一溜压不到的地方长草
            inside = nd.gaussian_filter(nd.distance_transform_edt(classes[name]) * .5, 1.2)
            ridge = nd.gaussian_filter(nd.maximum_filter(inside, 11), 1.5)
            off, half = (nd.map_coordinates(f.astype("f4"), calm, order=1, mode="nearest") + (rough - .5) * .16 for f in (ridge - inside, ridge))
            lane = step(1.0, 1.5, half) * step(.6, .95, area)
            wheel = np.exp(-((off - .82) / .26) ** 2) * lane
            coat *= (1 - .27 * wheel * (.55 + .45 * step(.3, .7, n(66, 5))))[..., None]
            mix(coat, srgb("#6d7043"), (1 - step(.05, .5, off)) * lane * step(.46, .66, n(67, 2.4) * .6 + rough * .4) * .55)
            put(coat, area, .92)
            lay(kind, SHINGLE if name == "gravel" else None, area * .95)
    # 水泥地坪：四米一块的分缝，缝里长草
    coat, area = coated("yard", "#8c887a", "#7e786a", soft=.12, blur=.9)      # 官方的水泥就是一片素灰，斑只有一点点
    if coat is not None:
        joint = np.minimum(np.abs((xs + 2) % 4 - 2)[None], np.abs((zs + 2) % 4 - 2)[:, None])
        # 窄条子和碎边上不分缝，只有六米见方以上的地坪才有
        apron = nd.binary_dilation(nd.binary_opening(classes["yard"], np.ones((3, 3)), iterations=6), iterations=1)
        whole = nd.map_coordinates(apron.astype("f4"), calm, order=1, mode="nearest")
        seam = (1 - step(.02, .09, joint + (rough - .5) * .05)) * step(.5, .95, whole)
        slab = pick(71, 4., xs, zs)
        coat *= (1 + .09 * (slab - .5) * step(.5, .95, whole))[..., None]
        mix(coat, srgb("#645d4c"), seam * .62)
        weed = np.exp(-(joint / .16) ** 2) * step(.5, .95, whole) * step(.60, .74, n(72, 1.1) * .55 + n(73, 6) * .45)      # 缝里东一簇西一簇的草
        mix(coat, srgb("#686b45"), weed * .55)
        mix(coat, coat * .66, crack * .8)
        mix(coat, coat * .88, stain * .5)
        put(coat, area)
        lay(kind, PAVED, area * (1 - .8 * seam))
    # 沥青：路肩让土啃进来，轮迹磨亮，裂缝
    for name, colour, dark in (("plant", "#77706a", "#625b55"), ("county", "#635c57", "#514b47")):
        coat, area = coated(name, colour, dark, soft=.1, blur=1.2)
        if coat is not None:
            shoulder = cover(name, soft=.34, blur=2.6)
            put(np.broadcast_to(srgb("#8f7f66"), base.shape), shoulder * (1 - area), .5)
            mix(coat, coat * .55, crack * .85)
            mix(coat, coat * .86, stain * .6)
            mix(coat, coat * 1.10, step(.6, .8, n(27, 4) * .7 + rough * .3) * .6)
            mix(coat, srgb("#8f7b60"), step(.62, .85, n(26, 3.3) * .55 + rough * .45) * .32)
            put(coat, area)
            lay(kind, PAVED, area)


def cached():
    """映射同一份语义栅格，几个进程不各占一份内存。"""
    return dict({f.stem: np.load(f, mmap_mode="r") for f in CACHE.glob("*.npy")}, tracks=np.load(TRACKS)["rows"], laid=np.load(LAID)["far"].astype("f4"))


def splat(out):
    """整张主图 720 × 600 m 的材质分布图，2048 见方；坝区那块按自己的路面分类画。"""
    sem = cached()
    xs, zs = OX + (np.arange(SPLAT) + .5) * W * G / SPLAT, OZ + (np.arange(SPLAT) + .5) * H * G / SPLAT
    result = np.zeros((SPLAT, SPLAT, 5), "f4")

    def fill(rows, cols, kinds=None):
        x, z = xs[cols], zs[rows]
        kind = np.zeros((len(z), len(x), 5), "f4")
        still = sampler(x, z)
        page = np.stack([still(sem["colour"][..., k]) for k in range(3)], -1)
        ground(dict(sem, page=page, glow=page.max(-1)), x, z, kinds, kind)
        result[rows, cols] = kind

    half = SPLAT // 4
    for j in range(0, SPLAT, half):
        for i in range(0, SPLAT, half):
            fill(slice(j, j + half), slice(i, i + half))
    fill(slice(*np.searchsorted(zs, (0, CORE_D))), slice(*np.searchsorted(xs, (0, CORE_W))), core_classes()[0])
    result = nd.gaussian_filter(result, (.7, .7, 0))      # 一像素 35 cm：单个亮点抹开一点，咬边交给着色器
    result = (np.clip(result[::-1], 0, 1) * 255 + .5).astype("u1")
    Image.fromarray(result[..., :4].copy(), "RGBA").save(Path(out) / "splat.png")
    Image.fromarray(result[..., LITTER].copy(), "L").resize((SPLAT // 2, SPLAT // 2), Image.BOX).save(Path(out) / "litter.png")
    return "splat.png 草 %.2f 翻土 %.2f 碎石 %.2f 硬化 %.2f 落叶 %.2f" % tuple(result.mean((0, 1)) / 255)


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


def spill(xs, zs, margin):
    """外区页里坝区占着的那块，照着边上最近的颜色往里推：返回取像素用的下标，页里没有坝区就返回空。"""
    under = ((xs > -margin) & (xs < CORE_W + margin))[None] & ((zs > -margin) & (zs < CORE_D + margin))[:, None]
    return tuple(nd.distance_transform_edt(under, return_distances=False, return_indices=True)) if under.any() else None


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
    if name == "splat":
        return splat(out)
    sem = cached()
    if name == "core":
        xs, zs = (np.arange(CORE_W * PX) + .5) / PX, (np.arange(CORE_D * PX) + .5) / PX
        kinds = core_classes()[0]
        image = tiles(xs, zs, lambda x, z, _: ground(sem, x, z, kinds))
    else:
        pages = Path(find_unity_project()) / "Assets/Moonwatch/Textures/Materials"
        picture = Image.open(pages / ("vale_%s.png" % name)).convert("RGB")
        if name.startswith("rim_"):
            x0, z0, wide, deep = RIMS[name[4:]]
            size = [1 << int(round(np.log2(span * RIM_PX))) for span in (wide, deep)]        # 2 的幂，打包时不再放大
            xs, zs = x0 + (np.arange(size[0]) + .5) * wide / size[0], z0 + (np.arange(size[1]) + .5) * deep / size[1]
            old = np.asarray(picture.resize(size, Image.BOX), "f4")[::-1] / 255
            # 三条公路从图里一直画出去：原图上只有路面是发灰的
            top = old.max(-1)
            paved = nd.gaussian_filter(((top - old.min(-1)) / np.maximum(top, 1e-3) < .16).astype("f4"), .8)
        else:
            a, b = map(int, name.split("_"))
            xs, zs = page_axes(a, b)
            x0, z0, wide, deep = xs[0], zs[0], SPAN + 2, SPAN + 2
            old = np.asarray(picture, "f4")[::-1] / 255
            hollow = spill(xs, zs, .16)
            old = old[hollow] if hollow else old               # 原贴图里坝区这块是死黑，别让它从拼接线渗出来
            paved = paving(old, xs, zs, np.asarray(sampler(xs, zs)(sem["reach"])), sem["plazas"], PX)
        glow = nd.uniform_filter(old.max(-1), 31, mode="nearest")
        near = window(sem, np.floor(x0), np.floor(z0), wide, deep)
        image = tiles(xs, zs, lambda x, z, part: ground(dict(near, page=old[part], glow=glow[part], paved=paved[part]), x, z))
        hollow = spill(xs, zs, 0)
        image = image[hollow] if hollow else image             # 坝区底下这块看不见，但压缩和 mip 会把它的颜色带到拼接线上
    path = Path(out) / (("core" if name == "core" else "vale_" + name) + ".jpg")
    Image.fromarray((image[::-1] * 255 + .5).astype("u1")).save(path, quality=95, subsampling=0)
    return "%s %d KB" % (path.name, path.stat().st_size // 1024)


def hem(out, reach=10., look=12):
    """坝区和外圈是分开画的两套页图，边上底色差一点，就在地上连成一条直线。量两边贴着边线那一米多的平均色，坝区这边十米内慢慢靠过去；
    水库那一段在水底，不管。靠齐以后再跑一遍，差值近于零，不会越改越多。"""
    path = Path(out) / "core.jpg"
    pages = {(a, b): Path(out) / ("vale_%d_%d.jpg" % (a, b)) for a in range(4) for b in range(4)}
    if not path.exists() or not all(page.exists() for page in pages.values()):
        return "core.jpg 的边没有对：外圈页图不齐"
    core = np.asarray(Image.open(path), "f4")[::-1]
    deep, wide = core.shape[:2]
    xs, zs = (np.arange(wide) + .5) / PX, (np.arange(deep) + .5) / PX
    opened = {}

    def outer(x, z):
        x, z = np.broadcast_arrays(x, z)
        a, b = np.floor((x + 248) / SPAN).astype(int), np.floor((z + 410) / SPAN).astype(int)
        colour = np.zeros(x.shape + (3,), "f4")
        for key in set(zip(a.ravel().tolist(), b.ravel().tolist())):
            if key not in opened:
                opened[key] = np.asarray(Image.open(pages[key]), "f4")[::-1]
            here = (a == key[0]) & (b == key[1])
            i, j = ((x[here] + 249 - SPAN * key[0]) * PX).astype(int), ((z[here] + 411 - SPAN * key[1]) * PX).astype(int)
            colour[here] = opened[key][np.clip(j, 0, PAGE - 1), np.clip(i, 0, PAGE - 1)]
        return colour.mean(1)

    away = (np.arange(look) + .5) / PX
    dry = 1 - step(150, 157, zs)
    level = lambda gap: nd.gaussian_filter1d(gap, 1.5 * PX, axis=0, mode="nearest")
    west = level(outer(-away[None], zs[:, None]) - core[:, :look].mean(1)) * dry[:, None]
    east = level(outer(CORE_W + away[None], zs[:, None]) - core[:, -look:].mean(1)) * dry[:, None]
    south = level(outer(xs[:, None], -away[None]) - core[:look].mean(0))
    near = lambda d: 1 - step(0, reach, d)
    sides = [(near(xs)[None, :], west[:, None]), (near(CORE_W - xs)[None, :], east[:, None]), (near(zs)[:, None], south[None])]
    if max(np.abs(gap).max() for _, gap in sides) < 1.5:
        return "core.jpg 的边已经对齐"
    total = sum(np.broadcast_to(weight, (deep, wide)) for weight, _ in sides)
    for weight, gap in sides:
        core = core + (weight / np.maximum(total, 1))[..., None] * gap
    Image.fromarray(np.clip(core[::-1] + .5, 0, 255).astype("u1")).save(path, quality=95, subsampling=0)
    return "core.jpg 的边对齐：西 %.0f、东 %.0f、南 %.0f 级" % (np.abs(west).max(), np.abs(east).max(), np.abs(south).max())


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--only")
    args.add_argument("--out", default=str(OUT))
    args.add_argument("--jobs", type=int, default=2)
    args.add_argument("--resume", action="store_true", help="接着上次没画完的画，已有的页跳过")
    args.add_argument("--reuse", action="store_true", help="沿用上次的语义栅格")
    args.add_argument("--tracks", action="store_true", help="按摆件现在的位置重算车辙")
    args.add_argument("--outskirts", action="store_true", help="按现在的网格重取图外地形")
    args = args.parse_args()
    if args.tracks or not TRACKS.exists():
        trails()
    if args.outskirts or not OUTSKIRTS.exists():
        outskirts()
    CACHE.mkdir(parents=True, exist_ok=True)
    Path(args.out).mkdir(parents=True, exist_ok=True)
    if not args.reuse or not (CACHE / "soil.npy").exists():
        fields = semantics()
        for name, field in {**fields, **soften(fields)}.items():
            np.save(CACHE / (name + ".npy"), field)
        del fields
    for name, field in beyond(cached()).items():
        np.save(CACHE / (name + ".npy"), field)
    (Path(args.out) / "core.bytes").write_bytes(core_bytes())
    names = args.only.split(",") if args.only else ["splat", "core"] + ["%d_%d" % (a, b) for b in range(4) for a in range(4)] + ["rim_" + n for n in RIMS]
    if args.resume:
        names = [n for n in names if not (Path(args.out) / ("splat.png" if n == "splat" else ("core" if n == "core" else "vale_" + n) + ".jpg")).exists()]
    if not names:
        return
    with ProcessPoolExecutor(min(args.jobs, len(names))) as pool:
        for line in pool.map(work, [(n, args.out) for n in names]):
            print(line, flush=True)
    print(hem(args.out))


if __name__ == "__main__":
    main()
