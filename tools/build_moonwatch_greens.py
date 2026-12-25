"""望月川成片植被的离线选位：田块、河边芦苇带、茶垄、林下蕨草、荒坡杂草。

出击包里 817 件精细模型各只摆了一件，田野、河滩和山坡的地面基本是裸的。这里只算「种在哪」：
读设计导出的地形高度、可走标志、水面、道路掩码和标记，写出一份小表，运行时由
Moonwatch/MoonwatchGreens.cs 在玩家周围按块生成网格。不改出击包、不加碰撞、不动导航。

输出 Assets/Moonwatch/moonwatch_greens.bytes（小端）：
  'MWG1' | u16 块边长米 | u16 块数 | 每块 { i16 块 x, i16 块 z, u16 株数, 株 × 10 字节 }
  株 = u8 种类, u8 朝向(/256 圈), u8 大小(0.5 + v/255), u8 色偏, u16 x, u16 z（块内 /65536）, i16 y（厘米）
田垄不放网格：每块田的方向、垄距和翻过的范围写进 ArtSource/Moonwatch/furrows.npz，由 tools/build_moonwatch_ground.py 画进地表页。
  尾部 'COVR' | i16 x0, i16 z0, u16 宽, u16 高 | 1 m 一格的位图（1 = 高秆，能藏身）

用法：python -X utf8 tools/build_moonwatch_greens.py [--preview 图.png]
"""
import argparse
import collections
import json
import struct
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
OUT = ROOT / "Assets/Moonwatch/moonwatch_greens.bytes"
W, H, STEP, OX, OZ = 2880, 2400, .25, -248, -410
CHUNK = 16
SEED = 20261222
DEBUG = False

# 种类编号与 MoonwatchGreens.Kind 一一对应，两边由 tests/MoonwatchGreensGuard.py 核对。
KINDS = ("Grass", "TallGrass", "Stubble", "Corn", "Rape", "Reed", "Tea", "Cabbage", "Garlic", "Fern", "Flower", "Shrub", "Pebble")
KIND = {name: i for i, name in enumerate(KINDS)}
TALL = {"Corn", "Rape", "Reed", "Tea"}
FURROW = {"Stubble": 1.0, "Plough": .8, "Corn": .95, "Cabbage": 1.1, "Garlic": 1.1}      # 要起垄的田：垄距（米），与行距一致
CORE, WEST, FOREST, FARM, SCENIC, EAST = 1, 2, 3, 4, 5, 6


def grid(name, kind="u1"):
    return np.fromfile(SRC / name, kind).reshape(H, W)


def layout():
    script = ("const m=require('./docs/design/moonwatch-dam/layout.js');let o=m.outer;"
              "if(!o)for(const k in m)if(m[k]&&m[k].outer)o=m[k].outer;"
              "process.stdout.write(JSON.stringify({plazas:o.plazas,buildings:m.buildings.concat(o.buildings)}))")
    return json.loads(subprocess.run(["node", "-e", script], cwd=ROOT, capture_output=True, check=True).stdout)


def noise(rng, size):
    """0..1 的平滑噪声，size 是斑块尺度（米）。"""
    n = max(2, int(W * STEP / size) + 3), max(2, int(H * STEP / size) + 3)
    small = rng.random((n[1], n[0]))
    big = nd.zoom(small, (H / (n[1] - 1) + .01, W / (n[0] - 1) + .01), order=1)[:H, :W]
    return (big - big.min()) / (big.max() - big.min())


def disc(mask, x, z, r):
    i0, i1 = int((x - r - OX) / STEP), int((x + r - OX) / STEP) + 1
    j0, j1 = int((z - r - OZ) / STEP), int((z + r - OZ) / STEP) + 1
    i0, j0 = max(i0, 0), max(j0, 0)
    part = mask[j0:j1, i0:i1]
    if part.size == 0:
        return
    jj, ii = np.mgrid[j0:j0 + part.shape[0], i0:i0 + part.shape[1]]
    # 按格子中心算，多收半个格子的对角线：株在格子里随机落点，也不会越进圈里。
    part[((ii + .5) * STEP + OX - x) ** 2 + ((jj + .5) * STEP + OZ - z) ** 2 <= (r + .18) ** 2] = True


class Field:
    def __init__(self):
        self.rows = []

    def put(self, kind, x, z, y, yaw, size, tint):
        k = np.full(len(x), KIND[kind])
        self.rows.append(np.stack([k, x, z, y, yaw % 1., np.clip(size, .5, 1.5), np.clip(tint, 0, 1)], 1))


def build():
    rng = np.random.default_rng(SEED)
    flag = grid("grid_flag.u8")
    lab, _ = nd.label((flag & 3) == 0)
    count = np.bincount(lab.ravel())
    count[0] = 0
    walk = lab == count.argmax()
    height = grid("grid_height.f32", "<f4")
    zone = grid("grid_zone.u8")
    water = grid("water_base.u8") > 0
    road = np.fromfile(SRC / "terrain_splat.u8", "u1").reshape(H, W, 4).max(2) > 24
    plan = layout()
    marks = json.loads((ROOT / "ArtSource/Moonwatch/markers.json").read_text(encoding="utf-8"))
    marks = [m for m in marks if m["layer"] == "main" and m["region"] == "main"]

    # 物件、墙脚留一格；路面、水、广场、楼里不种。
    hard = nd.binary_dilation(~walk, iterations=1)
    keep = nd.binary_dilation(road, iterations=2) | nd.binary_dilation(water, iterations=2) | grid("grid_print.u8").astype(bool)
    for p in plan["plazas"]:
        disc(keep, p["center"][0], p["center"][1], p["r"] + 1)
    for b in plan["buildings"]:
        x0, z0, x1, z1 = b["rect"]
        keep[max(0, int((z0 - 1 - OZ) / STEP)):int((z1 + 1 - OZ) / STEP), max(0, int((x0 - 1 - OX) / STEP)):int((x1 + 1 - OX) / STEP)] = True
    keep[int((143 - OZ) / STEP):int((161 - OZ) / STEP), int((14 - OX) / STEP):int((208 - OX) / STEP)] = True   # 坝顶是水泥面
    # 水泥地坪没有单独的导出层，从正射图上按颜色认：两米内发灰的不长草。
    ortho = np.asarray(Image.open(ROOT / "ArtSource/Moonwatch/minimap/moonwatch_ortho.png").convert("RGB"), "f4")[::-1]
    tone = np.stack([nd.uniform_filter(ortho[..., k], 9) for k in range(3)], -1)
    paved = (tone.max(-1) - tone.min(-1)) / tone.max(-1) < .13
    # 能摸的东西四周留空，散件堆和箱子不会埋进草里；撤离圈和头目空场只长贴地草，不长高秆。
    room = {"box": 1.5, "pile": 1.3, "device": 1.5, "clue": 1.5, "npc": 2.5, "cage": 2, "collectible": 1.2, "stall": 2.5,
            "stair": 2, "portal": 2, "link": 2, "exit": 5, "blast": 1.5, "set": 2}
    low = np.zeros_like(walk)
    for m in marks:
        r = room.get(m["type"])
        if r:
            disc(keep, m["x"], m["z"], r)
        if m["type"] in ("boss", "exit"):
            disc(low, m["x"], m["z"], 13)
        elif m["type"] in ("guard", "warden", "siege"):
            disc(low, m["x"], m["z"], 5)
    gz, gx = np.gradient(nd.uniform_filter(height, 5), STEP)
    steep = np.hypot(gx, gz)
    free = walk & ~hard & ~keep & (steep < .75)
    # 桥面、栈台、屋顶：可走面高出地形就是架空的，什么都不长。
    free &= ~nd.binary_dilation(height - grid("terrain_height.f32", "<f4") > .12, iterations=2)
    out, taken = Field(), np.zeros_like(walk)
    n_big, n_mid, n_small = noise(rng, 26), noise(rng, 9), noise(rng, 3.2)

    def cell(x, z):
        i = ((x - OX) / STEP).astype(int)
        j = ((z - OZ) / STEP).astype(int)
        ok = (i >= 1) & (j >= 1) & (i < W - 1) & (j < H - 1)
        return np.clip(i, 0, W - 1), np.clip(j, 0, H - 1), ok

    def plant(kind, x, z, mask, yaw=None, size=1., spread=.18, tint=None, bare=None):
        i, j, ok = cell(x, z)
        ok &= mask[j, i]
        if bare is not None:
            ok &= ~bare[j, i]
        x, z, i, j = x[ok], z[ok], i[ok], j[ok]
        n = len(x)
        turn = rng.random(n)
        if yaw is not None:                                  # 顺着垄：两头对调着摆，随机数照取，别的植物位置不动
            turn = yaw + np.round(turn) * .5
        shade = np.clip(.5 + (n_mid[j, i] - .5) * .9 + rng.normal(0, .12, n), 0, 1) if tint is None else np.full(n, float(tint))
        out.put(kind, x, z, height[j, i], turn, size * (1 + rng.normal(0, spread, n)), shade)
        return n

    def scatter(kind, mask, density, clump=1, reach=.3, **more):
        """density 是每平方米株数；clump > 1 时几株一簇，簇与簇之间露土，远看是一丛一丛而不是一地碎屑。"""
        j, i = np.nonzero(mask)
        take = rng.random(len(i)) < (density if np.isscalar(density) else density[j, i]) * STEP * STEP / clump
        i, j = i[take], j[take]
        x, z = OX + (i + rng.random(len(i))) * STEP, OZ + (j + rng.random(len(j))) * STEP
        if clump > 1:
            each = 1 + rng.poisson(clump - 1, len(x))
            x, z = (np.repeat(q, each) + rng.normal(0, reach, each.sum()) for q in (x, z))
        return plant(kind, x, z, mask, **more)

    # 河边芦苇：贴着常水位的岸，成丛，桥头和码头留口。
    shore = nd.distance_transform_edt(~water) * STEP
    outer = zone != CORE
    reeds = free & ~low & outer & (shore > .4) & (shore < 5.5) & (n_mid + (5.5 - shore) * .05 > .52)
    scatter("Reed", reeds, 3.1, size=1.02)
    taken |= nd.binary_dilation(reeds, iterations=2)

    parcels, furrows, tilled = [], [], np.zeros_like(walk)

    def rows(kind, u0, u1, v0, v1, ax, az, mask, pitch, step, jitter=.07, **more):
        v = np.arange(v0 + pitch / 2, v1 - pitch / 4, pitch)
        u = np.arange(u0 + step / 2, u1, step)
        uu, vv = (q.ravel() for q in np.meshgrid(u, v))
        uu = uu + rng.normal(0, step * .22, len(uu))
        vv = vv + rng.normal(0, jitter, len(vv))
        return plant(kind, uu * ax - vv * az, uu * az + vv * ax, mask, **more)

    def split(box, least, most):
        """把一整片地随机切成大小不一的田，田埂留 1.4 m。"""
        u0, u1, v0, v1 = box
        du, dv = u1 - u0, v1 - v0
        if du <= most and dv <= most * .8:
            yield u0 + .7, u1 - .7, v0 + .7, v1 - .7
            return
        cut = rng.uniform(.38, .62)
        if du > dv:
            yield from split((u0, u0 + du * cut, v0, v1), least, most)
            yield from split((u0 + du * cut, u1, v0, v1), least, most)
        else:
            yield from split((u0, u1, v0, v0 + dv * cut), least, most)
            yield from split((u0, u1, v0 + dv * cut, v1), least, most)

    def farm(area, box, angle, crops, least=10, most=24, need=.5, slope=.3, share=1.):
        soft = area & free & ~taken
        ax, az = np.cos(np.radians(angle)), np.sin(np.radians(angle))
        corners = np.array([(x, z) for x in box[:2] for z in box[2:]])
        cu, cv = corners @ (ax, az), corners @ (-az, ax)
        for u0, u1, v0, v1 in split((cu.min(), cu.max(), cv.min(), cv.max()), least, most):
            if u1 - u0 < 5 or v1 - v0 < 4 or rng.random() > share:
                continue
            uu, vv = (q.ravel() for q in np.meshgrid(np.arange(u0, u1, .5), np.arange(v0, v1, .5)))
            i, j, ok = cell(uu * ax - vv * az, uu * az + vv * ax)
            ok &= soft[j, i]
            if ok.mean() < need or steep[j, i][ok].mean() > slope:
                continue
            crop = crops[rng.choice(len(crops), p=np.array([c[1] for c in crops]) / sum(c[1] for c in crops))][0]
            tall = low
            if crop in TALL and (low[j, i][ok].mean() > .25):
                crop = "Stubble"
            box4 = (u0, u1, v0, v1)
            if crop == "Stubble":
                rows("Stubble", *box4, ax, az, soft, .5, .42, yaw=None)
            elif crop == "Plough":
                pass
            elif crop == "Corn":
                rows("Corn", *box4, ax, az, soft, .95, .55, yaw=None, bare=tall)
            elif crop == "Rape":
                rows("Rape", *box4, ax, az, soft, .62, .45, yaw=None, bare=tall)
            elif crop == "Tea":
                rows("Tea", *box4, ax, az, soft, 1.55, .62, .04, yaw=-angle / 360, spread=.1, bare=tall)
            else:
                rows(crop, *box4, ax, az, soft, 1.1, .5 if crop == "Cabbage" else .34, .1, yaw=None)
            a, b, c, d = max(j.min() - 4, 0), j.max() + 5, max(i.min() - 4, 0), i.max() + 5
            done = np.zeros((b - a, d - c), bool)
            done[j - a, i - c] = ok
            if crop in FURROW:
                furrows.append((u0, u1, v0, v1, angle, FURROW[crop]))
                tilled[a:b, c:d] |= nd.binary_closing(done, iterations=2)[:taken.shape[0] - a, :taken.shape[1] - c]
            done[j - a, i - c] = True
            done = nd.binary_dilation(done, iterations=2)
            if crop in TALL:
                done[:taken.shape[0] - a, :taken.shape[1] - c] &= ~low[a:b, c:d]      # 岗哨四周没种高秆，留给后面长草
            taken[a:b, c:d] |= done[:taken.shape[0] - a, :taken.shape[1] - c]
            soft[a:b, c:d] &= ~taken[a:b, c:d]
            parcels.append((crop, (u0 + u1) / 2 * ax - (v0 + v1) / 2 * az, (u0 + u1) / 2 * az + (v0 + v1) / 2 * ax, (u1 - u0) * (v1 - v0)))

    crops = (("Stubble", 34), ("Plough", 13), ("Corn", 21), ("Rape", 9), ("Cabbage", 12), ("Garlic", 11))
    town = np.zeros_like(walk)
    for b in plan["buildings"]:
        if b["zone"] == "S":
            x0, z0, x1, z1 = b["rect"]
            disc(town, (x0 + x1) / 2, (z0 + z1) / 2, 11)
    fields = (zone == FARM) & ~town
    farm(fields, (92, 242, -410, -222), 7, crops)
    farm(fields, (-20, 92, -410, -196), 14, crops)
    farm(fields, (0, 80, -112, 0), -8, crops)
    farm(fields, (98, 242, -160, 0), 12, crops)
    # 东山和景区缓坡上的茶垄。
    farm(zone == EAST, (232, 472, -110, 20), 20, (("Tea", 1),), 12, 22, .55, .34, .62)
    farm(zone == EAST, (405, 472, 20, 180), -24, (("Tea", 1),), 12, 20, .55, .34, .55)
    farm(zone == SCENIC, (246, 292, -250, -112), 68, (("Tea", 1),), 10, 18, .5, .36, .75)
    # 职工和厂区边上的小菜地。
    farm(zone == WEST, (-222, -128, -112, -58), 0, (("Cabbage", 2), ("Garlic", 1)), 7, 11, .7, .2)

    # 其余地面：按噪声成片长草，留出踩秃的地方。灰场不长。
    ash = np.zeros_like(walk)
    disc(ash, -168, -16, 53)
    rest = free & ~taken & ~ash & ~paved
    patch = n_big * .45 + n_mid * .35 + n_small * .2
    wear = nd.distance_transform_edt(~road) * STEP
    verge = np.clip((wear - .6) / 3, 0, 1)
    # 分区之间用 12 m 的缓坡过渡，免得草在矩形分界上一刀切。
    shape = {FARM: (.47, 3.2, .8), FOREST: (.40, 3.4, .5), SCENIC: (.42, 3.6, .25), EAST: (.47, 2.7, .95), WEST: (.55, 2.1, .75), CORE: (.51, 2.4, .7)}
    tables = [np.array([shape.get(k, (1, 0, 0))[n] for k in range(7)], "f4") for n in range(3)]
    cover, density, tall = (nd.zoom(nd.gaussian_filter(t[zone[::8, ::8]], 6), 8, order=1)[:H, :W] for t in tables)
    # 密处连片，稀处也留零星几丛，不出现十几米见方的光地皮。
    lush = np.clip((patch * (.6 + .4 * verge) - cover * .55) / (cover * .5), 0, 1)
    grass = rest & (lush > .62)
    scatter("Grass", rest, density * (.2 + 1. * lush ** 1.5), 5, .34)
    scatter("TallGrass", grass & (patch > cover + .06), tall, 3, .3)
    scatter("Fern", rest & (zone == FOREST) & (n_mid > .5), .75)
    scatter("Flower", rest & (zone == SCENIC) & (n_small > .58) & (patch > .45), 1.5, 6, .5)
    scatter("Flower", rest & (zone == FARM) & (n_small > .70), .8, 6, .5)
    scatter("Flower", rest & (zone == EAST) & (n_small > .72), .8, 6, .5)
    # 膝盖高的灌丛：坡上、田边、厂区墙根，两三棵一堆；撤离圈和头目空场不长。
    scatter("Shrub", rest & ~low & (zone != CORE) & (zone != FOREST) & (lush > .45) & (n_mid > .38), .15, 3, .75, spread=.22)
    scatter("Shrub", rest & ~low & (zone == CORE) & (lush > .7), .08, 2, .6, spread=.2)
    # 灰场：只有几丛枯死的高草从灰里戳出来，越往边上越多。
    far = np.hypot(OX + (np.arange(W) + .5)[None] * STEP + 168, OZ + (np.arange(H) + .5)[:, None] * STEP + 16)
    dead = free & ~taken & ash & (n_small * .5 + n_mid * .5 > .56 - np.clip((far - 28) / 60, 0, .3))
    scatter("TallGrass", dead, .16, 4, .28, size=.8, tint=1.)
    # 散石和土坷垃：灰场、采石场、河滩、陡坡脚下、土路两边多，别处零星；都不高过 5 厘米，踩得过去。
    rough_ = np.fromfile(SRC / "terrain_splat.u8", "u1").reshape(H, W, 4)[..., 2] > 24
    stony = .05 + .30 * (zone == WEST) + .22 * (zone == EAST) + .10 * (zone == CORE) + .35 * np.clip(1 - shore / 6, 0, 1) + .5 * np.clip((steep - .22) / .4, 0, 1)
    stony += .55 * np.clip(1 - (nd.distance_transform_edt(~rough_) * STEP) / 1.6, 0, 1) + .12 * ash
    scatter("Pebble", free & ~paved, stony * (.35 + 1.3 * n_small), 2, .5, spread=.3)
    if DEBUG:
        Image.fromarray(((paved & walk) * 255).astype("u1")[::-1]).resize((1440, 1200)).save(ROOT / "Build/mw-survey/paved.png")
    rows_all = np.concatenate(out.rows)

    # 高秆覆盖：1 m 一格，格里有够密的高秆才算藏得住；补掉行距里的小缝。
    tall_ids = [KIND[k] for k in TALL]
    pick = rows_all[np.isin(rows_all[:, 0], tall_ids)]
    gw, gh = int(W * STEP), int(H * STEP)
    hist = np.zeros((gh, gw), int)
    np.add.at(hist, ((pick[:, 2] - OZ).astype(int), (pick[:, 1] - OX).astype(int)), 1)
    cover = nd.binary_closing(hist > 0, iterations=1) & (nd.uniform_filter((hist > 0).astype(float), 3) > .5)
    return rows_all, cover, parcels, dict(furrows=np.array(furrows, "f4"), tilled=tilled)


def pack(rows, cover):
    cx = np.floor(rows[:, 1] / CHUNK).astype(int)
    cz = np.floor(rows[:, 2] / CHUNK).astype(int)
    order = np.lexsort((rows[:, 0], cx, cz))
    rows, cx, cz = rows[order], cx[order], cz[order]
    keys, start = np.unique(np.stack([cz, cx], 1), axis=0, return_index=True)
    ends = np.append(start[1:], len(rows))
    blob = bytearray(b"MWG1" + struct.pack("<HH", CHUNK, len(keys)))
    plant = np.dtype([("k", "u1"), ("a", "u1"), ("s", "u1"), ("t", "u1"), ("x", "<u2"), ("z", "<u2"), ("y", "<i2")])
    most = 0
    for (z, x), a, b in zip(keys, start, ends):
        part = rows[a:b]
        most = max(most, b - a)
        data = np.zeros(b - a, plant)
        data["k"] = part[:, 0]
        data["a"] = (part[:, 4] * 256).astype(int) & 255
        data["s"] = np.round((part[:, 5] - .5) * 255)
        data["t"] = np.round(part[:, 6] * 255)
        data["x"] = np.clip((part[:, 1] - x * CHUNK) / CHUNK * 65536, 0, 65535)
        data["z"] = np.clip((part[:, 2] - z * CHUNK) / CHUNK * 65536, 0, 65535)
        data["y"] = np.round(part[:, 3] * 100)
        blob += struct.pack("<hhH", x, z, b - a) + data.tobytes()
    blob += b"COVR" + struct.pack("<hhHH", OX, OZ, cover.shape[1], cover.shape[0]) + np.packbits(cover.ravel(), bitorder="little").tobytes()
    return bytes(blob), len(keys), most


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--preview")
    args.add_argument("--out", default=str(OUT))
    args = args.parse_args()
    global DEBUG
    DEBUG = bool(args.preview)
    rows, cover, parcels, more = build()
    blob, chunks, most = pack(rows, cover)
    Path(args.out).write_bytes(blob)
    if Path(args.out) == OUT:
        np.savez_compressed(ROOT / "ArtSource/Moonwatch/furrows.npz", parcels=more["furrows"], tilled=np.packbits(more["tilled"]))
    tally = collections.Counter(int(k) for k in rows[:, 0])
    print("株数", len(rows), {KINDS[k]: n for k, n in sorted(tally.items())})
    print("块", chunks, "单块最多", most, "字节", len(blob), "可藏身", int(cover.sum()), "m2")
    print("田块", collections.Counter(p[0] for p in parcels))
    if args.preview:
        base = ROOT / "ArtSource/Moonwatch/minimap/moonwatch_ortho.png"
        image = np.asarray(Image.open(base).convert("RGB"))[::-1].copy()
        colour = np.array([(96, 120, 52), (130, 134, 60), (196, 164, 84), (70, 128, 40), (236, 200, 40), (150, 168, 90), (40, 96, 52),
                           (120, 176, 80), (90, 150, 80), (50, 110, 40), (230, 120, 150), (60, 74, 30), (210, 205, 195)], "u1")
        i = ((rows[:, 1] - OX) / STEP).astype(int)
        j = ((rows[:, 2] - OZ) / STEP).astype(int)
        for dj, di in ((0, 0), (0, 1), (1, 0), (1, 1)):
            image[np.clip(j + dj, 0, H - 1), np.clip(i + di, 0, W - 1)] = colour[rows[:, 0].astype(int)]
        Image.fromarray(image[::-1]).save(args.preview)


if __name__ == "__main__":
    main()
