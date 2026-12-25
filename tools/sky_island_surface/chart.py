"""官方地图（M 键）的底图与 12 张分区图：正上方俯拍收成一张淡彩手绘图，和现场一致。

输入：Build/sky_surface/chart/<区域>.png，由 ArtSource/SkyIsland/surface/run_surface.py --chart 拍（12 像素一米、透明底、北在上）。
范围：中心照 Validation/sky_island_minimap.json 的分区图层，四周各放宽 MARGIN 米，给崖边的淡墨晕留地方。
处理：按地面多边形只留本岛和它两头的桥 → 小笔触抹平碎草 → 暖纸色 → 走得到的边描一道墨线、外侧崖壁晕开 → 缩到 6 像素一米。
输出：out/map/sky_island_minimap[_<区域>].png 与 map.json（每张盖多少米、按哪版地面拍的）。
导入时 pixelsPerUnit = 每米像素，运行时按它反推世界边长（SkyIslandMapFog.Repaint）。

用法：python -X utf8 tools/sky_island_surface/chart.py [区域 …]
"""
import json
import os
import sys
from pathlib import Path

import cv2
import numpy as np

os.environ.setdefault("NUMBA_NUM_THREADS", "3")      # 机器上常有别的会话在编译，别把核占满
from numba import njit, prange  # noqa: E402

ROOT = Path(__file__).resolve().parents[2]
sys.path[:0] = [str(ROOT / "tools"), str(Path(__file__).resolve().parent)]
import geo  # noqa: E402
import view  # noqa: E402
from build_sky_island_minimap import BASE_GROUND, bridge_endpoints, geometry_digest, regions_for  # noqa: E402

RECORD = ROOT / "ArtSource/SkyIsland/Validation/sky_island_minimap.json"
SHOTS = geo.WORK / "chart"
OUT = ROOT / "ArtSource/SkyIsland/surface/out/map"
SHOT, SCALE, WHOLE = 12, 6, 2048        # 底稿每米像素、成图每米至少多少像素；全图底图边长
MARGIN, WIDER = 6.0, {"A": 16.0}        # 分区图四周放宽多少米；码头要装下泊在崖外的飞船
MOORED = {"A": (-70.0, -246.5, -53.0, -218.0)}      # 崖外也要画的东西：西、南、东、北（世界米）
INK, PAPER = np.array((.20, .155, .12)), np.array((1.035, 1.0, .90))
TILE, DEEP, SHOAL = np.array((.70, .34, .19)), np.array((.15, .46, .52)), np.array((.33, .62, .62))     # 红瓦；池心；池边
NAME = "sky_island_minimap"


def side_of(row):
    """一张分区图盖多少米。"""
    return round((row["imageWorldSize"] + WIDER.get(row["region"], MARGIN) * 2) * SCALE / 4) * 4 / SCALE


def pixels(side):
    """成图边长取 2 的幂：别的边长带着各级小图就压不成 BC7，引擎不声不响存成没压缩的，十二张要占八十兆。"""
    return 1024 if side * SCALE <= 1024 else 2048


@njit(cache=True, parallel=True)
def dab(c, r):
    """四象限取最平的一格：碎草抹成小笔触，物件的边留得住。"""
    h, w = c.shape[:2]
    out = np.empty_like(c)
    n = 1.0 / ((r + 1) * (r + 1))
    for y in prange(h):
        for x in range(w):
            best = 1e9
            for sy, sx in ((-1, -1), (-1, 1), (1, -1), (1, 1)):
                a = b = g = l1 = l2 = 0.0
                for j in range(r + 1):
                    yy = min(max(y + sy * j, 0), h - 1)
                    for i in range(r + 1):
                        xx = min(max(x + sx * i, 0), w - 1)
                        p, q, s = c[yy, xx, 0], c[yy, xx, 1], c[yy, xx, 2]
                        a += p
                        b += q
                        g += s
                        l = .3 * p + .6 * q + .1 * s
                        l1 += l
                        l2 += l * l
                v = l2 * n - (l1 * n) ** 2
                if v < best:
                    best = v
                    out[y, x, 0], out[y, x, 1], out[y, x, 2] = a * n, b * n, g * n
    return out


def step(a, b, x):
    x = np.clip((x - a) / (b - a), 0, 1)
    return x * x * (3 - 2 * x)


def dye(paint, c, gray, name, west, north):
    """红瓦和池水照现场的颜色上。底稿提亮、官方地图界面再压一层灰以后，瓦成了浅棕、分不出坡面，池子只剩一片片云影，和站在现场看到的对不上。"""
    size, r, g, b = len(paint), c[..., 0], c[..., 1], c[..., 2]
    lean, pool = np.zeros((size, size, 3), np.float32), np.zeros((size, size), np.uint8)
    at = lambda q: np.round(np.stack([(q[..., 0] - west) * SHOT, (north - q[..., 2]) * SHOT], -1) * 16).astype(np.int32)
    faces = []
    for path in sorted((geo.OUT / "mesh").glob("roof_%s_*.bytes" % name)):
        v, tris = view.load(path.stem)
        faces.append(v["p"].astype(np.float32)[np.concatenate(tris)])
    if faces:                                                                           # 低的先画，高的盖上去；记下每一点朝哪边斜
        q = np.concatenate(faces)
        n = np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        n *= np.where(n[:, 1:2] < 0, -1, 1)
        k = np.nonzero(n[:, 1] > .3)[0]
        k = k[np.argsort(q[k, :, 1].max(1))]
        for p, m in zip(at(q[k]), n[k].tolist()):
            cv2.fillConvexPoly(lean, p, (m[0], m[2], 1.), cv2.LINE_8, 4)
        slope = cv2.GaussianBlur(lean, (0, 0), 4)
        lit = (slope[..., 1] - slope[..., 0]) * .707 / np.maximum(slope[..., 2], 1e-3)      # 底稿的日头在西北，向阳的一坡亮
        grain = np.clip(gray / np.maximum(cv2.GaussianBlur(gray, (0, 0), 10), 1e-3), .7, 1.3)
        roof = (lean[..., 2] > .5) & (r > g * 1.10) & (g > b)
        paint[roof] = ((1 + .62 * lit) * grain)[roof][:, None] * TILE.astype(np.float32)
    path = geo.OUT / "mesh" / ("pond_%s.bytes" % name)
    if path.exists():
        v, tris = view.load(path.stem)
        for p in at(v["p"].astype(np.float32)[np.concatenate(tris)]):
            cv2.fillConvexPoly(pool, p, 1, cv2.LINE_8, 4)
        depth = step(0, 3.0, cv2.distanceTransform(pool, cv2.DIST_L2, 5) / SHOT)[..., None]
        ripple = 1 + .35 * np.clip(gray - cv2.GaussianBlur(gray, (0, 0), 40), -.2, .2)[..., None]
        water = (pool > 0) & (lean[..., 2] < .5) & (r < b * 1.12) & (g < np.maximum(r, b) * 1.10)        # 荷叶、伸到水面上的东西照旧
        paint[water] = ((SHOAL * (1 - depth) + DEEP * depth) * ripple).astype(np.float32)[water]


def region(row):
    layout = json.loads((ROOT / "ArtSource/SkyIsland/layout.json").read_text(encoding="utf8"))
    middle = json.loads(RECORD.read_text(encoding="utf8"))["mapWorldCenter"]
    side = side_of(row)
    shot = cv2.imread(str(SHOTS / (row["region"] + ".png")), cv2.IMREAD_UNCHANGED)
    size = round(side * SHOT)
    if shot is None or shot.shape[:2] != (size, size):
        raise SystemExit("底稿不对：%s 要 %d 像素，拿到 %s" % (row["region"], size, None if shot is None else shot.shape))
    west, north = middle[0] + row["offset"][0] - side / 2, middle[2] + row["offset"][1] + side / 2
    bridges, ground = bridge_endpoints(layout), layout["ground"]
    v = np.array(ground["vertices"])[:, [0, 2]]
    at = np.stack([(v[:, 0] - west) * SHOT, (north - v[:, 1]) * SHOT], 1)
    mine, land = np.zeros((size, size), np.uint8), np.zeros((size, size), np.uint8)
    for t, name in zip(ground["triangles"], ground["triangleRegions"]):
        p = np.round(at[t] * 16).astype(np.int32)
        cv2.fillConvexPoly(land, p, 1, cv2.LINE_8, 4)
        if row["region"] in regions_for(name, bridges):
            cv2.fillConvexPoly(mine, p, 1, cv2.LINE_8, 4)
    # 房子、水池、田埂在地面网格里是洞，先补上，墨线只走岛的外缘
    walk = mine.copy()
    cv2.drawContours(mine, cv2.findContours(mine, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_NONE)[0], -1, 1, cv2.FILLED)
    land |= mine
    far = cv2.distanceTransform(1 - mine, cv2.DIST_L2, 5) / SHOT                     # 离本岛多远
    other = cv2.distanceTransform(1 - np.where(mine > 0, 0, land).astype(np.uint8), cv2.DIST_L2, 5) / SHOT
    deep = cv2.distanceTransform(land, cv2.DIST_L2, 5) / SHOT                        # 往里多深

    c = shot[:, :, 2::-1].astype(np.float32) / 255
    cover = shot[:, :, 3].astype(np.float32) / 255
    c = c * cover[..., None] + (1 - cover[..., None]) * (INK * 1.6).astype(np.float32)      # 桥板缝里透出来的是影子
    paint = dab(c, 3) * .62 + c * .38                                                       # 留一点底稿，铺石和星盘才看得清
    gray = paint @ np.array((.3, .6, .1), np.float32)
    line = cv2.GaussianBlur(gray, (0, 0), 1.3) - cv2.GaussianBlur(gray, (0, 0), 3.2)
    line = step(.016, .075, -line)                                                          # 物件的暗边勾一道细线
    # 官方的地图界面会把整张图压暗约两成、压灰一些，这里先补回来
    paint = np.clip(paint, 0, 1) ** .78 * PAPER.astype(np.float32)
    paint = paint * .95 + .035
    dye(paint, c, gray, row["region"], west, north)
    rng = np.random.default_rng(7)
    grain = cv2.resize(rng.normal(0, 1, (size // 9 + 2, size // 9 + 2)).astype(np.float32), (size, size), interpolation=cv2.INTER_CUBIC)
    paint *= (1 + grain * .022)[..., None]
    paint *= (1 - line * .34)[..., None]
    # 岛的体积：贴边往里压一层影，走得到的边上一道墨线（粗细跟着纸纹变），外头是崖
    paint *= (1 - .20 * (1 - step(0, 3.4, deep)) * (deep > 0))[..., None]
    edge = np.where(land > 0, deep, np.minimum(far, other))
    stroke = 1 - step(.16, .42, np.abs(edge - .02) / (1 + grain * .22))
    ink = INK.astype(np.float32)
    cliff = step(0, .6, far) * (1 - mine)
    if row["region"] in MOORED:
        cliff = cliff * (1 - .8 * cover)
    paint = paint * (1 - .42 * cliff[..., None]) + ink * .42 * cliff[..., None]
    paint = paint * (1 - .82 * stroke[..., None]) + ink * .82 * stroke[..., None]
    alpha = np.maximum(cover * (1 - step(1.2, MARGIN - 1.0, far)), .55 * (1 - step(.2, 3.2, far))) * step(0, 2.0, other - far)
    alpha = np.where(mine > 0, np.maximum(walk, cover), alpha).astype(np.float32)
    if row["region"] in MOORED:
        w, s, e, n = MOORED[row["region"]]
        spot = np.zeros((size, size), np.float32)
        spot[round((north - n) * SHOT):round((north - s) * SHOT), round((w - west) * SHOT):round((e - west) * SHOT)] = 1
        alpha = np.maximum(alpha, cover * cv2.GaussianBlur(spot, (0, 0), 6))

    small = pixels(side)
    flat = cv2.resize(np.dstack([paint * alpha[..., None], alpha]).astype(np.float32), (small, small), interpolation=cv2.INTER_AREA)
    a = flat[..., 3:]
    rgb = np.clip(flat[..., :3] / np.maximum(a, 1e-4), 0, 1)
    return row["region"], side, rgb.astype(np.float32), a[..., 0]


def save(name, rgb, a):
    OUT.mkdir(parents=True, exist_ok=True)
    rgb = np.round(np.clip(rgb, 0, 1) * 255).astype(np.uint8)
    cv2.imwrite(str(OUT / (name + ".png")), np.dstack([rgb[..., ::-1], np.round(np.clip(a, 0, 1) * 255).astype(np.uint8)]))


def main():
    record = json.loads(RECORD.read_text(encoding="utf8"))
    rows = [r for r in record["regionLayers"] if len(sys.argv) < 2 or r["region"] in sys.argv[1:]]
    whole = record["imageWorldSize"]
    base, seen, rec = np.zeros((WHOLE, WHOLE, 3), np.float32), np.zeros((WHOLE, WHOLE), np.float32), []
    k = WHOLE / whole
    for row in rows:
        name, side, rgb, a = region(row)
        save(NAME + "_" + name, rgb, a)
        rec.append({"name": NAME + "_" + name, "metres": side})
        # 拼进全图：图上 +y 朝南
        dense = rgb.shape[0] / side
        move = np.array([[k / dense, 0, WHOLE / 2 + (row["offset"][0] - side / 2) * k], [0, k / dense, WHOLE / 2 - (row["offset"][1] + side / 2) * k]])
        soft = cv2.GaussianBlur(np.dstack([rgb * a[..., None], a]), (0, 0), .5 * dense / k)
        put = cv2.warpAffine(soft, move, (WHOLE, WHOLE), flags=cv2.INTER_LINEAR)
        base = base * (1 - put[..., 3:]) + put[..., :3]
        seen = seen * (1 - put[..., 3]) + put[..., 3]
        print("%-3s %4d 像素  %.2f 米" % (name, rgb.shape[0], side), flush=True)
    if len(rows) < 12:
        return
    gray = (base / np.maximum(seen, 1e-3)[..., None]) @ np.array((.3, .6, .1), np.float32)
    mean = gray[seen > .9].mean()
    fog = np.array(BASE_GROUND[:3], np.float32) / 255 * np.clip(.72 + .55 * (gray - mean) * 1.25, .2, 1.4)[..., None]
    save(NAME, fog, seen)
    layout = json.loads((ROOT / "ArtSource/SkyIsland/layout.json").read_text(encoding="utf8"))
    rec.insert(0, {"name": NAME, "metres": whole})
    (OUT / "map.json").write_text(json.dumps({"geometrySha256": geometry_digest(layout), "rows": rec}, ensure_ascii=False, indent=1) + "\n", encoding="utf8", newline="\n")
    print("底图 %d 像素  %.1f 米  平均亮度 %.3f" % (WHOLE, whole, mean))


if __name__ == "__main__":
    main()
