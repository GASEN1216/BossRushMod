"""潮闸镇地面图：按 11 厘米一格的布局分区画「哪儿是什么地」和「地面被用旧的样子」。

输入：tools/export_tidegate_fine_grid.mjs 导出的 fine_*.bin（布局唯一数据源 layout.js 的高清版）、
      ArtSource/Tidegate/export/tidegate_layout.json 里的树和杂物位置。
输出（ArtSource/Tidegate/surface/ground/）：
  zone_a.png   草 沙 泥 岩 的权重；zone_b.png  铺石 沥青 水泥 人行道 的权重，余量 = 干土
  tone.png     RGB 大尺度明暗与色差（128 = 不变）：补丁、车辙、油渍、灌缝、落叶；A = 路面标线（128 = 边缘，每米 1.4）
  ground.png   G 油泥、B 洼地（积水处）；R 接触遮蔽与 A 头顶遮挡由 Unity 构建时射线烘焙补上
  walk.bin     可走面高度，半精度 1024 × 844，第 0 行是 Unity z 最小一侧
  trim.json    路缘石、井盖、雨水篦子的摆放（three.js 坐标，只是可见几何，不加碰撞）
用法：python -X utf8 tools/build_tidegate_ground.py [--preview 预览.jpg]      标记 TIDEGATE_GROUND_OK
只画地面，不改布局、不改碰撞：人行道、散水、小路都落在原来就能走的地上。
"""
import argparse, json, math, sys
from pathlib import Path

import cv2
import numpy as np
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parent.parent
DIR = ROOT / "ArtSource/Tidegate/surface/ground"
F = np.float32
META = json.loads((DIR / "fine.json").read_text(encoding="utf-8"))
# 车侧有沙堆的三辆废车：x、z（three 坐标）、yaw、沙堆沿车身的偏移。来自 collision_boxes.json 的 PROP_car_*
CAR_SAND = ((-75.372, 2.001, .05, -.36), (-60.025, -8.637, 1.55, .36), (-35.01, 10.499, 1.5, .36))
W, H, S = META["cols"], META["rows"], META["cellsPerMetre"]
X0, Z0 = META["x0"], META["z0"]
X = (X0 + (np.arange(W, dtype=F) + .5) / S)[None, :].astype(F)
Zc = (Z0 + (np.arange(H, dtype=F) + .5) / S)[:, None].astype(F)              # three.js 的 z，向南为正；两条轴靠广播，省内存
ZN = META["zones"]


def load(name, dtype):
    return np.fromfile(DIR / name, dtype).reshape(H, W)


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return (t * t * (3 - 2 * t)).astype(F)


def noise(metres, seed, stretch=(1, 1)):
    """平滑噪声，0–1，均值约 .5。metres = 一团多大，stretch = 沿 x / z 拉长几倍。"""
    rng = np.random.default_rng(seed)
    w, h = int(np.ceil(W / S / metres / stretch[0])) + 4, int(np.ceil(H / S / metres / stretch[1])) + 4
    g = rng.random((h, w), F)
    px, py = metres * stretch[0] * S, metres * stretch[1] * S
    big = cv2.resize(g, (int(w * px), int(h * py)), interpolation=cv2.INTER_CUBIC)
    ox, oy = int(px * 1.3), int(py * 1.3)
    return np.clip((big[oy:oy + H, ox:ox + W] - .5) * 1.25 + .5, 0, 1)


def cloud(metres, seed, floor=.25, stretch=(1, 1), rough=.55):
    """多级噪声：从大团到细碎。"""
    total, amp, out, k = 0., 1., np.zeros((H, W), F), 0
    while metres > floor:
        out += amp * noise(metres, seed * 31 + k, stretch); total += amp
        metres, amp, k = metres / 2.1, amp * rough, k + 1
    return out / total


def sdf(mask):
    """到边界的有符号距离（米），里面为正。"""
    m = mask.astype(np.uint8)
    inside = cv2.distanceTransform(m, cv2.DIST_L2, 5)
    outside = cv2.distanceTransform(1 - m, cv2.DIST_L2, 5)
    inside -= outside; inside /= S
    return inside


def blur(a, metres):
    return cv2.GaussianBlur(a.astype(F), (0, 0), metres * S)


def rect(x0, z0, x1, z1):
    return (X >= x0) & (X < x1) & (Zc >= z0) & (Zc < z1)


def line(points, width, soft=0):
    """折线，返回到中线的距离是否在半宽内；soft > 0 时返回 0–1 的渐变。"""
    im = np.zeros((H, W), np.uint8)
    pts = np.array([[(x - X0) * S * 16, (z - Z0) * S * 16] for x, z in points], np.int32)
    cv2.polylines(im, [pts.reshape(-1, 1, 2)], False, 255, max(1, int(round(width * S))), cv2.LINE_AA, 4)
    a = im.astype(F) / 255
    return blur(a, soft) if soft else a


def quad(cx, cz, w, d, yaw, soft=0):
    im = np.zeros((H, W), np.uint8)
    c, s = np.cos(yaw), np.sin(yaw)
    p = [(cx + u * c - v * s, cz + u * s + v * c) for u, v in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))]
    cv2.fillPoly(im, [np.array([[(x - X0) * S * 16, (z - Z0) * S * 16] for x, z in p], np.int32)], 255, cv2.LINE_AA, 4)
    a = im.astype(F) / 255
    return blur(a, soft) if soft else a


def blots(places, rng, seed, ragged=.35):
    """不规则的一摊：places = [(x, z, 半径)]。"""
    n, out = noise(.45, seed) - .5, np.zeros((H, W), F)
    for x, z, r in places:
        k = int((r * 1.8 + .3) * S)
        i, j = int((x - X0) * S), int((z - Z0) * S)
        i0, i1, j0, j1 = max(0, i - k), min(W, i + k + 1), max(0, j - k), min(H, j + k + 1)
        if i0 >= i1 or j0 >= j1:
            continue
        e = rng.uniform(.65, 1); a = rng.uniform(0, np.pi)
        dx, dz = X[:, i0:i1] - x, Zc[j0:j1] - z
        d = np.hypot(dx * np.cos(a) + dz * np.sin(a), (dz * np.cos(a) - dx * np.sin(a)) / e) / r + n[j0:j1, i0:i1] * 2 * ragged
        out[j0:j1, i0:i1] = np.maximum(out[j0:j1, i0:i1], step(1., .45, d) * rng.uniform(.6, 1))
    return out


def drainage(surface, wet, outlet):
    """退潮以后水往哪儿流：半分辨率上从出水口往高处灌一遍（优先队列），灌满的坑就是水洼，回流的路就是沟汊。
    surface 地面高度（含小起伏，米），wet 会存水的滩，outlet 水的去处。返回 (水洼深度米, 沟汊 0–1)，都是全分辨率。"""
    from numba import njit
    import heapq

    @njit(cache=False)
    def flood(z, inside, out):
        h, w = z.shape
        level, parent = np.full(h * w, np.float32(1e9)), np.full(h * w, -1, np.int32)
        order, n, seen = np.empty(h * w, np.int32), 0, np.zeros(h * w, np.uint8)
        heap = [(np.float32(-1e9), np.int32(0))]
        for j in range(h):
            for i in range(w):
                if out[j, i]:
                    k = j * w + i; seen[k] = 1; level[k] = z[j, i]; heapq.heappush(heap, (np.float32(z[j, i]), np.int32(k)))
        while len(heap) > 0:
            lv, k = heapq.heappop(heap)
            if lv < -1e8:
                continue
            order[n] = k; n += 1
            j, i = k // w, k % w
            for dj in range(-1, 2):
                for di in range(-1, 2):
                    a, b = j + dj, i + di
                    if (dj == 0 and di == 0) or a < 0 or b < 0 or a >= h or b >= w or not inside[a, b]:
                        continue
                    q = a * w + b
                    if seen[q]:
                        continue
                    seen[q] = 1; parent[q] = k; level[q] = max(z[a, b], lv + np.float32(2e-5)); heapq.heappush(heap, (level[q], np.int32(q)))
        flow = np.ones(h * w, np.float32)
        for t in range(n - 1, -1, -1):
            if parent[order[t]] >= 0:
                flow[parent[order[t]]] += flow[order[t]]
        return level.reshape(h, w), parent, flow

    z, inside, out = cv2.resize(surface, (W // 2, H // 2), interpolation=cv2.INTER_AREA), wet[::2, ::2][:H // 2, :W // 2], outlet[::2, ::2][:H // 2, :W // 2]
    level, parent, flow = flood(z, inside | out, out)
    level = np.where(level > 1e8, z, level)
    depth = cv2.resize(np.maximum(level - z, 0) * inside, (W, H), interpolation=cv2.INTER_LINEAR)
    cell = 2. / S                                                                                # 半分辨率一格几米
    area = flow * cell * cell                                                                    # 汇水面积，平方米
    run = np.flatnonzero((area > 7.) & inside.reshape(-1) & (parent >= 0))
    fed = np.zeros(len(area), bool); fed[parent[run]] = True
    done, rills = np.zeros(len(area), bool), [np.zeros((H, W), np.uint8) for _ in range(3)]
    for head in sorted((k for k in run if not fed[k]), key=lambda k: -area[k]):
        path, k = [], head
        while k >= 0:
            path.append(k)
            if done[k]:
                break
            done[k] = True; k = parent[k]
        if len(path) < 5:
            continue
        pts, size = np.stack([np.array(path) % (W // 2), np.array(path) // (W // 2)], 1).astype(F) * 2 + 1, area[path]
        soft = nd.gaussian_filter1d(pts, 2.6, axis=0, mode="nearest"); soft[0], soft[-1] = pts[0], pts[-1]
        for q in range(len(soft) - 1):
            wide = min(.13 + .030 * float(size[q]) ** .45, .62) * S * min(1., .35 + q * .06)       # 源头细、越往下游越宽
            u, v = (int(c * 16) for c in soft[q]), (int(c * 16) for c in soft[q + 1])
            u, v = tuple(u), tuple(v)
            for ring, part in zip(rills, (1.5, .95, .5)):
                cv2.line(ring, u, v, 255, max(1, int(round(wide * part))), cv2.LINE_AA, 4)
    rill = sum(blur(r.astype(F) / 255, .05) for r in rills) / 3
    return depth, rill


GRASS, SAND, MUD, ROCK, DIRT = range(5)
ROADS = [(-90, -12, 34, -6), (-88, 8, 30, 13), (-78, -36, -72, 13), (-38, -36, -32, 13), (2, -36, 8, 13)]      # 镇里的路，两侧有人行道
DEAD_ENDS = (((-35, -36), (0, -1), 3.), ((30, 10.5), (1, 0), 2.5))                                                 # 断头路：路端中点、朝外的方向、半宽
CHECKPOINT = (-78, -114, -72, -36)                                                                              # 检查站公路：土路肩


def ends():
    """断头路的局部坐标：顺着路朝外量 u（路里是负的），横着量 v。逐个给出 u、v、半宽、附近。"""
    for (x, z), (ox, oz), half in DEAD_ENDS:
        u, v = (X - x) * ox + (Zc - z) * oz, (X - x) * oz + (Zc - z) * ox
        yield u, v, half, (np.abs(u) < 7) & (np.abs(v) < half + 4)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--preview"); a = ap.parse_args()
    zone, outer = load("fine_zone.bin", np.uint8), load("fine_outer.bin", np.uint8)
    walk, ground, deck = load("fine_walk.bin", F), load("fine_ground.bin", F), load("fine_deck.bin", np.uint8) > 0
    rng = np.random.default_rng(1224)

    # ---------------- 分区：可玩区内是布局原样，外圈 8 米里碎着过渡到外圈公式
    cx, cz = np.clip(X, -89.95, 89.95), np.clip(Zc, -69.95, 69.95)
    ii, jj = ((cx - X0) * S).astype(int), ((cz - Z0) * S).astype(int)
    away = np.hypot(X - cx, Zc - cz)
    edge = zone[jj[:, 0]][:, ii[0]]
    outside = (np.abs(X) > 90) | (np.abs(Zc) > 70)
    zone = np.where(outside, np.where(step(0, 8, away) > .15 + .7 * cloud(3.5, 5), outer, edge), zone)
    zone = np.where(outside & (outer == ZN["ROAD"]), outer, zone)
    # 暗渠口：布局里撤离点脚下是个正圆的水泥台，像块饼。画成两道翼墙之间的梯形护坦，外沿年久断成几块，长短不齐
    wing = (np.abs(X + 18.) < 2.75 + np.clip(Zc - 33.1, 0, 2.7) * .63) & (Zc > 32.9) & (Zc < 37.5 + (cloud(1.8, 103) - .5) * 3.)
    zone = np.where(wing, ZN["CONC"], np.where(rect(-24, 32, -12, 42) & (zone == ZN["CONC"]), ZN["MUD"], zone))

    built = np.zeros((H, W), bool)
    for b in META["buildings"]:
        built |= rect(b["x0"], b["z0"], b["x1"], b["z1"])
    away_built = -sdf(built)                                                       # 到最近建筑外墙的距离

    # ---------------- 硬地面
    road, plaza = zone == ZN["ROAD"], zone == ZN["PLAZA"]
    paving, slab = plaza | (zone == ZN["PAVE"]), (zone == ZN["CONC"]) | (zone == ZN["FLOOR"])
    green = (zone == ZN["GRASS"])
    walkway = np.zeros((H, W), bool)
    for x0, z0, x1, z1 in ROADS:
        walkway |= rect(x0 - 1.8, z0 - 1.8, x1 + 1.8, z1 + 1.8)
    walkway &= green & (Zc > -37.5) & (Zc < 15) & (X < 33) & (X > -90)
    apron = (away_built < .72) & (away_built > -.3) & green & (Zc < 14) & (X < 40)                       # 散水
    apron |= (away_built < .8) & (away_built > -.3) & (zone != ZN["SEABED"]) & (zone != ZN["ROAD"]) & (X > 60) & ((Zc < -50) | (Zc > 28)) & (zone != ZN["MUD"])
    doorways = np.zeros((H, W), F)
    for pts, w in ((((-84, -27.5), (-84, -25), (-79, -25)), 1.5), (((-63, -24.5), (-63, -22.5)), 1.5), (((-71, -22.5), (-54, -22.5), (-54, -28), (-56.5, -28)), 1.3),
                   (((-54, -22.7), (-46, -22.7), (-39, -22.7)), 1.3), (((-46, -26.5), (-46, -22.7)), 1.5), (((-18, -29.5), (-18, -25.5)), 3.2),
                   (((16, -25.5), (16, -23.5), (9, -23.5)), 1.5), (((76.5, 34), (73, 34), (73, 24)), 1.5)):
        doorways = np.maximum(doorways, line(pts, w))
    slab |= apron | ((doorways > .5) & (green | (zone == ZN["ROCK"]))) | rect(57.9, 23.9, 66.1, 25.06)                 # 大闸靠海那面陡坡是水泥护坡，泥只到坡脚
    walkway &= ~slab
    # 断头路：两条路的尽头原先是刀切的直角，还包着一圈人行道。改成年久碎掉的沥青，一块块啃进去，前面是车掉头碾出来的土场；人行道停在路端，头上也缺几块
    square, turned = (road.copy(), walkway.copy()), np.zeros((H, W), F)
    for end, (u, v, half, near) in zip(DEAD_ENDS, ends()):
        bite = .25 + 3.4 * np.clip(cloud(1.7, 111) - .22, 0, 1)
        crumbs = (u < 1.3 - bite) & (cloud(.46, 113, .1) > .60)                                                         # 边上还剩几块没碎完的
        road &= ~(near & (np.abs(v) < half + .1) & (u > -bite) & ~crumbs)
        walkway &= ~(near & (np.abs(v) < half + 2.2) & (u > .9 - 3.2 * cloud(1.1, 112)))
        shape = np.hypot((u - .3) / 3.7, v / (half + .7))
        if end[1] == (1, 0):
            # 顺着车辙拉长；让旧车辙在泥地边缘散开。北侧路端沿用原轮廓。
            shape = np.hypot((u - .72) / 4.55, (v + .13 * u) / (half + .46))
            shape += (cloud(1.4, 114) - .5) * .34 + (cloud(.42, 115) - .5) * .14
        turned = np.maximum(turned, near * step(1.12, .50, shape))

    # ---------------- 软地：草 沙 泥 岩 干土
    n4, n12 = cloud(4., 11), cloud(1.2, 12)
    soft = np.full((H, W), GRASS, np.uint8)
    soft[zone == ZN["SAND"]] = SAND
    soft[(zone == ZN["MUD"]) | (zone == ZN["SEABED"]) | (zone == ZN["WOOD"])] = MUD
    soft[zone == ZN["ROCK"]] = ROCK
    marsh = zone == ZN["REED"]
    soft[marsh] = np.where(.6 * n4 + .4 * n12 > .52, GRASS, MUD)[marsh]
    # 硬地面底下是什么：用最近的软地补，碎边处才露得出来
    hard = road | paving | slab
    idx = nd.distance_transform_edt(hard, return_distances=False, return_indices=True)
    soft = soft[idx[0], idx[1]]
    grass_here = soft == GRASS
    trails = np.zeros((H, W), F)
    for pts, w in ((((68, -51.5), (66, -44), (57, -40), (47, -50), (41.5, -52)), 1.3), (((66, -44), (80, -40), (86, -30)), 1.0), (((57, -40), (50.5, -40.5)), .9), (((68, -51.5), (72, -66)), .9),
                   (((78, 57), (73.5, 57.5), (70, 58)), 1.4), (((78, 55), (74, 45), (73.4, 34)), 1.3), (((73.4, 34), (73, 24)), 1.2), (((74, 45), (64.5, 50)), .8), (((74, 45), (85, 44)), .8),
                   (((-41, -40), (-55, -45), (-71.5, -50)), 1.0), (((-55, -45), (-60, -36)), .8), (((-40.5, -57), (-55, -56), (-71.5, -60)), 1.0), (((24, 0), (29, -3), (34, -4)), 1.2), (((8, -23.5), (0, -25), (-6, -24)), .9),
                   (((22.5, -18), (27, -20), (30, -24)), .9), (((-20, 14), (-22, 22), (-20, 33)), 1.1), (((-6, 14), (-2, 24), (4, 40)), 1.0), (((24, 13), (24, 20), (20, 28)), 1.0)):
        trails = np.maximum(trails, line(pts, w, .28))
    bare = trails * 1.25 + .42 * step(2.6, .4, away_built) * step(.3, .7, n4) + .75 * step(.70, .86, cloud(7., 13))
    bare = np.maximum(bare, step(2.4, .3, -sdf(rect(*CHECKPOINT))) * 1.05)
    bare = np.maximum(bare, step(1.3, .1, -sdf(road)) * .55)
    bare = np.maximum(bare, turned * 1.25)
    layout = json.loads((ROOT / "ArtSource/Tidegate/export/tidegate_layout.json").read_text(encoding="utf-8"))
    trees = [(k, *t) for k in ("pine", "broadleaf") for t in layout["instances"][k] if abs(t[0]) < 112 and abs(t[2]) < 92]
    for k, x, _, z, _, sx, *_ in trees:
        i, j, r = int((x - X0) * S), int((z - Z0) * S), int(1.6 * sx * S)
        sl = np.s_[max(0, j - r):j + r + 1, max(0, i - r):i + r + 1]
        bare[sl] = np.maximum(bare[sl], step(1.5 * sx, .3 * sx, np.hypot(X[:, sl[1]] - x, Zc[sl[0]] - z)) * (.95 if k == "pine" else .8))
    soft = np.where(grass_here & (bare > .30 + .5 * (.5 * n12 + .5 * n4)), DIRT, soft)
    # 天然交界：位置抖一抖再取，边界成碎舌头；沙和泥之间留得宽一些
    wx, wz = (cloud(3., 21) - .5) * 2.4 + (cloud(.7, 22, .12) - .5) * .8, (cloud(3., 23) - .5) * 2.4 + (cloud(.7, 24, .12) - .5) * .8
    mi, mj = np.clip(((X + wx - X0) * S).astype(np.int32), 0, W - 1), np.clip(((Zc + wz - Z0) * S).astype(np.int32), 0, H - 1)
    soft = soft[mj, mi]
    del wx, wz, mi, mj, idx

    # ---------------- 硬地面压上去，边缘按各自的旧法碎
    chew, fine = cloud(.9, 31, .12), cloud(.4, 32, .1)
    def over(mask, ragged, soft_edge):
        return step(-soft_edge, soft_edge, sdf(mask) + (chew - .5) * ragged + (fine - .5) * ragged * .6)
    layers = [None] * 9
    for k, at in ((GRASS, 0), (SAND, 1), (MUD, 2), (ROCK, 3), (DIRT, 8)):
        layers[at] = blur(soft == k, .16)
    for k in (4, 5, 6, 7):
        layers[k] = np.zeros((H, W), F)
    def cover(amount, k):
        rest = 1 - amount
        for q in range(9):
            layers[q] *= rest
        layers[k] += amount
    in_town = (Zc > -37) & (Zc < 14) & (X > -90) & (X < 34)
    slab_mask = over(slab, .40, .07)
    walk_mask = over(walkway, .22, .06)
    pave_mask = over(paving, .26, .07)
    road_mask = over(road, np.where(in_town, .10, .75).astype(F), .07)
    # 人行道和路面共享的一条边不碎（路缘石压着）
    for mask, k in ((slab_mask, 6), (walk_mask, 7), (pave_mask, 4), (road_mask, 5)):
        cover(mask, k)
    # 风刮来的沙、溅上来的泥、缝里长出来的草：薄薄一层盖在硬地上
    sandy = step(4.5, .2, -sdf(zone == ZN["SAND"])) * step(.44, .74, cloud(2.2, 41)) * (1 - slab_mask * .25)
    bare_ground = ~(hard | walkway)                                                          # 露在外面的软地；硬地底下的不算
    muddy = step(2.2, .0, -sdf((soft == MUD) & bare_ground)) * step(.5, .8, cloud(1.4, 42)) * .7
    soil = step(1.1, .0, -sdf((soft == DIRT) & bare_ground)) * step(.46, .78, cloud(1.0, 43)) * .75 + .5 * step(.72, .9, cloud(2.4, 44))
    weeds = step(.9, .0, -sdf((soft == GRASS) & bare_ground)) * step(.50, .76, cloud(.8, 45)) * .7
    for amount, k in ((sandy * .72, 1), (muddy, 2), (soil * .6, 8), (weeds, 0)):
        cover(np.clip(amount, 0, .85) * (~built), k)
    # 沙子靠着废车积起来：构建器在车侧堆沙（TidegateVehicles），这里把沙堆脚下摊开的那一层铺出来，边缘才不是切的
    grit = step(.30, .72, cloud(1.2, 47))
    for x, z, yaw, along in CAR_SAND:
        c, sn = math.cos(yaw), math.sin(yaw)                                                   # 车头方向在 three 坐标里是 (sin, cos)
        hx, hz = x - c * 1.05 - sn * along, z + sn * 1.05 - c * along
        near = np.hypot((X - hx) * c - (Zc - hz) * sn, ((X - hx) * sn + (Zc - hz) * c) * .52)   # 顺着车身拉长的椭圆
        cover(np.clip(step(2.3, .7, near) * (.25 + .85 * grit), 0, .88) * (~built), 1)
    # 暗渠带出来的淤泥：在洞口外的水泥护坦上摊一片，靠洞口最厚，外沿碎成一摊一摊，水泥从缝里露出来
    silt = step(3.9, 1.6, np.hypot((X + 17.9) / 1.15, (Zc - 36.) / 1.10)) * (.12 + 1.05 * step(.36, .60, .6 * cloud(1.3, 48) + .4 * cloud(.45, 49, .1)))
    cover(np.clip(silt, 0, .92) * (~built), 2)
    total = sum(layers) + 1e-6
    for q in range(9):
        layers[q] /= total
    del total, slab_mask, walk_mask, pave_mask, sandy, muddy, soil, weeds, bare, trails

    # ---------------- 明暗：补丁、车辙、油渍、灌缝、踩白的道、落叶
    tone = [np.ones((H, W), F) for _ in range(3)]
    def tint(mask, rgb, amount=1.):
        m = np.clip(mask, 0, 1) * F(amount)
        for c in range(3):
            if rgb[c] != 1:
                tone[c] *= 1 + F(rgb[c] - 1) * m
    asphalt, concrete, brick, foot = layers[5], layers[6], layers[4], layers[7]
    broad = 1 + .26 * (cloud(9., 51) - .5) * asphalt + .22 * (cloud(6., 52) - .5) * (concrete + foot + brick)
    for c in range(3):
        tone[c] *= broad
    wheels, middles, border = np.zeros((H, W), F), np.zeros((H, W), F), step(.75, .05, sdf(road)) * road_mask
    for x0, z0, x1, z1 in ROADS + [CHECKPOINT]:
        x0, z0, x1, z1 = (x0 - (24 if x0 <= -88 else 0), z0, x1, z1)
        along = (x1 - x0) > (z1 - z0)
        mid = (z0 + z1) / 2 if along else (x0 + x1) / 2
        across = np.abs((Zc if along else X) - mid)
        here = rect(x0, z0, x1, z1)
        wob = (cloud(8., 53) - .5) * .5
        for lane in (.72, 2.2):
            wheels = np.maximum(wheels, np.exp(-((across + wob - lane) / .30) ** 2) * here)
        middles = np.maximum(middles, np.exp(-((across + wob - 1.45) / .34) ** 2) * here)
    tint(wheels * asphalt, (.86, .86, .87)); tint(middles * asphalt * step(.3, .7, cloud(5., 54)), (.80, .79, .78))
    tint(border * step(.25, .7, cloud(1.8, 55)), (1.22, 1.13, .98))
    patches = [(-52, -10.4, 2.6, 1.5, 0), (-21.5, -7.6, 3.4, 1.7, 0), (12, -10.2, 4.4, 2.0, 0), (-75.6, -22, 1.8, 3.4, 0), (-36.4, 3, 1.7, 2.8, 0), (4, -17, 2.2, 3.0, 0), (-60, 9.2, 3.2, 1.6, 0), (-8, 11.6, 4.2, 1.7, 0), (20, 9.4, 2.4, 1.4, 0),
               (-73.4, -48, 1.6, 4.0, 0), (-76.5, -58, 1.8, 2.2, 0), (-70, -7.4, 1.6, 1.2, 0), (6.6, 2, 1.4, 2.4, 0), (-34, -28, 1.8, 2.0, 0)]
    for n, (x, z, wd, dp, yaw) in enumerate(patches):
        q = quad(x, z, wd, dp, yaw + rng.uniform(-.03, .03)) * asphalt
        dark = (.70, .71, .73) if n % 3 else (1.30, 1.27, 1.20)
        tint(q, dark, .8 + .2 * rng.random())
        rim = np.clip(quad(x, z, wd + .16, dp + .16, yaw) - quad(x, z, wd - .1, dp - .1, yaw), 0, 1) * asphalt
        tint(rim, (.52, .52, .54), .8)
    for pts in (((-66.2, -12), (-66.2, -6)), ((-13, -12), (-13, -6)), ((25.4, -12), (25.4, -6)), ((-78, -31), (-72, -31)), ((-38, -13), (-32, -13)), ((2, 5), (8, 5)), ((-47, 8), (-47, 13)), ((14, 8), (14, 13))):       # 挖开又填上的管沟
        t = line(pts, .62) * asphalt
        tint(t, (.74, .74, .76)); tint(np.clip(line(pts, .80) - line(pts, .5), 0, 1) * asphalt, (.62, .62, .63), .7)
    seams = np.zeros((H, W), F)                                                                                                        # 灌缝：沥青路上一道道黑亮的补缝
    for _ in range(74):
        x0, z0, x1, z1 = (ROADS + [(-78, -70, -72, -36)])[rng.choice(6, p=[.30, .27, .13, .10, .10, .10])]
        x, z = rng.uniform(x0 + .3, x1 - .3), rng.uniform(z0 + .3, z1 - .3)
        ang = rng.choice([0, np.pi / 2]) + rng.normal(0, .25); pts = [(x, z)]
        for _ in range(int(rng.integers(5, 16))):
            ang += rng.normal(0, .32); x, z = x + np.cos(ang) * .42, z + np.sin(ang) * .42
            if not (x0 < x < x1 and z0 < z < z1):
                break
            pts.append((x, z))
        if len(pts) > 3:
            seams = np.maximum(seams, line(pts, .10))
    tint(seams * asphalt, (.50, .50, .52), .85)
    spots = [(rng.uniform(x0, x1), rng.uniform(z0, z1), rng.uniform(.12, .42)) for x0, z0, x1, z1 in ROADS for _ in range(16)]
    for p in META["props"]:
        if p["kind"].startswith(("car", "container", "dockCrane")):
            spots += [(p["x"] + rng.normal(0, .8), p["z"] + rng.normal(0, .8), rng.uniform(.25, .75)) for _ in range(5)]
    tint(blots(spots, rng, 61) * (asphalt + concrete * .8), (.50, .49, .48), .75)
    skid = np.maximum(line([(-9, -8.3), (-14.5, -8.1), (-19, -7.4)], .20, .04), line([(-9, -7.0), (-14.5, -6.9), (-19, -6.3)], .20, .04))
    skid = np.maximum(skid, np.maximum(line([(-74, -40), (-74.3, -48), (-73.6, -56)], .20, .04), line([(-72.7, -40), (-73, -48), (-72.4, -56)], .20, .04)))
    tint(skid * asphalt, (.60, .60, .61), .8)
    ruts = np.zeros((H, W), F)                                                                                             # 断头路外面掉头的车辙：从一边出去，绕半圈，从另一边回来
    for (x, z), (ox, oz), half in DEAD_ENDS:
        for off in (-.62, .62):
            loop = np.array([(-3., 1.15), (-.6, 1.25), (1.3, 1.3), (2.5, .55), (2.6, -.6), (1.4, -1.35), (-.6, -1.25), (-3., -1.15)], F)
            t = np.gradient(loop, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True); loop = loop + np.stack([-t[:, 1], t[:, 0]], 1) * off
            n = np.linspace(0, len(loop) - 1, 48); q = np.stack([nd.gaussian_filter1d(np.interp(n, range(len(loop)), loop[:, k]), 3., mode="nearest") for k in (0, 1)], 1)
            ruts = np.maximum(ruts, line([(x + a * ox + b * oz, z + a * oz + b * ox) for a, b in q], .30, .07))
    tint(ruts * layers[8] * step(.22, .58, cloud(1.4, 114)), (.74, .72, .70), .85)
    # 码头、水厂：叉车碾出来的弯道、铁件淌的锈、鱼水泡黑的岸边
    lanes = np.zeros((H, W), F)
    for pts in (((-81, 29), (-80, 32), (-72, 35), (-58, 36), (-53, 40)), ((-60, 28), (-59, 32), (-55, 36), (-53, 40)), ((-39, 29), (-40, 32), (-47, 35), (-52, 39)), ((-39, 15), (-36, 11)), ((5, -36), (4.5, -43), (0, -45), (-16, -44)), ((5, -43), (13, -45), (14, -54)), ((-16, -44), (-20, -52), (-18, -64))):
        for off in (-.55, .55):
            p = np.array(pts, F); t = np.gradient(p, axis=0); t /= np.linalg.norm(t, axis=1, keepdims=True)
            q = p + np.stack([-t[:, 1], t[:, 0]], 1) * off
            u = np.linspace(0, len(q) - 1, 40); s = np.stack([np.interp(u, range(len(q)), q[:, k]) for k in (0, 1)], 1); s = nd.gaussian_filter1d(s, 2.5, axis=0, mode="nearest")
            lanes = np.maximum(lanes, line(s, .26, .06))
    tint(lanes * concrete * step(.2, .6, cloud(1.6, 62)), (.80, .78, .76), .75)
    quay = step(5.5, .4, -sdf(zone == ZN["MUD"])) * concrete * (X < -26) * (Zc > 26)
    tint(quay * step(.40, .72, cloud(2.6, 63)), (.74, .73, .70), .85)
    rusty = [(rng.uniform(-88, -30), rng.uniform(29, 39), rng.uniform(.2, .8)) for _ in range(34)] + [(rng.uniform(-33, 21), rng.uniform(-66, -43), rng.uniform(.2, .9)) for _ in range(40)]
    tint(blots(rusty, rng, 64) * concrete, (.98, .72, .50), .55)
    dark = [(rng.uniform(-88, -30), rng.uniform(14, 39), rng.uniform(.4, 1.5)) for _ in range(30)] + [(rng.uniform(-33, 21), rng.uniform(-66, -43), rng.uniform(.4, 1.6)) for _ in range(30)] + [(rng.uniform(30, 88), rng.uniform(17, 23), rng.uniform(.3, 1.0)) for _ in range(26)]
    tint(blots(dark, rng, 65, .5) * concrete, (.76, .75, .72), .65)
    trodden = np.zeros((H, W), F)
    for pts in (((-60, -13), (-40, -13), (-18, -13), (-17, -24), (-18, -28)), ((-26, -20), (-10, -21)), ((-8, -56), (-8, -44), (3, -44), (5, -38)), ((13, -57), (12, -44))):
        trodden = np.maximum(trodden, line(pts, 1.5, .5))
    tint(trodden * (concrete + foot + brick), (1.13, 1.11, 1.07))
    # 草：干湿浓淡；墙根水边长得绿，路边踩得黄
    g = layers[0]
    tint(g * step(.46, .78, cloud(8., 71)), (1.16, 1.04, .72)); tint(g * step(.52, .80, cloud(5., 72)), (.72, .84, .74))
    tint(g * step(3., .5, away_built), (.80, .92, .78)); tint(g * step(1.8, .1, -sdf(road | walkway)), (1.14, 1.02, .78))
    # 树下：落叶、松针和常年背阴
    litter, shade, needles = np.zeros((H, W), F), np.zeros((H, W), F), np.zeros((H, W), F)
    bits = cloud(.55, 73, .1)
    for k, x, _, z, _, sx, *_ in trees:
        r = (2.7 if k == "broadleaf" else 2.0) * sx; i, j, q = int((x - X0) * S), int((z - Z0) * S), int(r * 1.5 * S)
        sl = np.s_[max(0, j - q):j + q + 1, max(0, i - q):i + q + 1]
        d = np.hypot(X[:, sl[1]] - x, Zc[sl[0]] - z) / r
        shade[sl] = np.maximum(shade[sl], step(1.2, .2, d))
        (litter if k == "broadleaf" else needles)[sl] = np.maximum((litter if k == "broadleaf" else needles)[sl], step(1.45, .3, d) * step(.40, .62, bits[sl] + .12 * (1 - d)))
    outdoors = (~built).astype(F)
    tint(shade * outdoors, (.80, .82, .80), .7); tint(litter * outdoors, (1.18, .82, .46), .72); tint(needles * outdoors, (1.08, .74, .46), .6)
    # 泥滩：先算退潮以后水怎么走，颜色跟着水走——沟边洼边又湿又暗，高处干了发灰，中间一带长一层绿藻
    m = layers[2]
    tidal = ((zone == ZN["MUD"]) | (zone == ZN["SEABED"])) & ~built
    under = tidal | (zone == ZN["WOOD"])                                                                                  # 沉船和栈桥底下照样走水，只是不画
    lake = (X > 28) & (Zc < 21)
    out = under & np.where(lake, (ground < -1.7) | ((np.abs(X - 62) < 4) & (Zc > 13.5)), ground < -1.42)                 # 潮沟、海、河和大闸口
    away = cv2.distanceTransform((~out).astype(np.uint8), cv2.DIST_L2, 5) / S
    relief = .215 * (cloud(6., 98, stretch=(1.5, 1)) - .5) + .070 * (cloud(2.4, 99, stretch=(1.2, 1)) - .5) + .018 * (cloud(.9, 100) - .5)
    deep_, rill = drainage(np.minimum(away, 26) * .0022 + relief, under, out)
    # 深浅拉开到七八厘米：洼边才有一圈浅水，不是一刀剪出来的边；沟汊本来就浅，按六成算
    pond, rill = step(.001, .078, deep_) * tidal, rill * (1 - step(.001, .010, deep_)) * tidal
    tideland = np.maximum(pond, rill * .66) * (m + layers[1] * .4)
    scour = step(1.25, .55, np.hypot((X - 62.4) / 2.7, (Zc - 25.9) / 1.5) + (cloud(1.1, 101) - .5) * .7)                   # 涵洞口外常年被水冲着的一摊
    tideland = np.maximum(tideland, scour * .8 * m)
    # 暗渠口常年淌出来的一股细水：拐着弯过水泥、散进泥里，两边长一溜青苔
    seep = ((-17.95, 34.0), (-17.78, 35.0), (-18.16, 35.9), (-17.74, 36.8), (-18.06, 37.7), (-18.78, 38.6), (-18.58, 39.7), (-19.30, 40.9), (-19.05, 42.3))
    ragged = cloud(.42, 102, .1)
    tideland = np.maximum(tideland, line(seep, .36, .10) * step(.05, .40, ragged) * step(43.2, 38.4, Zc) * .74)
    tint(line(seep, .95, .32) * step(.30, .62, ragged) * step(43.5, 39., Zc), (.60, .82, .46), .8)
    near_water = np.clip(blur(np.maximum(pond, rill), .55) * 1.5 + blur(np.maximum(pond, rill), 2.2) * .8, 0, 1)
    shore = step(7., 1., sdf(tidal)) * tidal                                                                              # 靠岸的高滩
    tint(m * near_water, (.76, .78, .80)); tint(m * (1 - near_water) * (.35 + .65 * shore) * step(.35, .7, cloud(3.2, 76)), (1.20, 1.17, 1.12))
    tint(m * step(.52, .80, cloud(5.5, 74, stretch=(1.6, 1))) * (.35 + .65 * step(.40, .62, cloud(.8, 75))) * (1 - pond), (.80, .98, .62), .8)
    tint(layers[1] * step(.5, .8, cloud(5., 77)), (.88, .86, .82))
    broad = 1 + .10 * (cloud(26., 78, 6) - .5)
    for c in range(3):
        tone[c] *= broad

    # ---------------- 标线：原来的虚线和斑马线，改成画在路面里、会磨掉的一层
    paint = np.full((H, W), -9., F)
    def mark_near(cx_, cz_, wd, dp):
        i0, i1 = int((cx_ - wd / 2 - .6 - X0) * S), int((cx_ + wd / 2 + .6 - X0) * S) + 1
        j0, j1 = int((cz_ - dp / 2 - .6 - Z0) * S), int((cz_ + dp / 2 + .6 - Z0) * S) + 1
        i0, i1, j0, j1 = max(i0, 0), min(i1, W), max(j0, 0), min(j1, H)
        if i0 >= i1 or j0 >= j1:
            return
        d = np.minimum(wd / 2 - np.abs(X[:, i0:i1] - cx_), dp / 2 - np.abs(Zc[j0:j1] - cz_))
        paint[j0:j1, i0:i1] = np.maximum(paint[j0:j1, i0:i1], d)
    for x in np.arange(-111.6, 33, 3.2):
        mark_near(x, -9, 1.6, .17)
    for x in np.arange(-86, 29, 3.2):
        mark_near(x, 10.5, 1.6, .17)
    for xr in (-75, -35, 5):
        for z in np.arange(-34, 12, 3.2):
            if abs(z + 9) > 4 and abs(z - 10.5) > 4:
                mark_near(xr, z, .17, 1.6)
    for z in np.arange(-93, -38, 3.2):
        mark_near(-75, z, .17, 1.6)
    for i in range(6):
        mark_near(-20.5 + i * .9, -9, .5, 5)
    for x0, x1, z in ((-23.4, -22.2, -7.5), (-14.6, -13.4, -10.5)):                                                        # 斑马线前的停止线
        mark_near(x0 if z > -9 else x1, z, .3, 2.7)
    for xr in (-75, -35, 5):                                                                                                # 路口停止线
        mark_near(xr - 1.5, -13.2, 2.7, .3); mark_near(xr + 1.5, -4.8, 2.7, .3)
    mark_near(-73.5, -63.4, 2.7, .35); mark_near(-76.5, -57.6, 2.7, .35)
    # 漆是拿样板刷的，边是直的；磨损靠着色器让漆变淡、露出底下的石子，这里只让车轮压过的地方窄一点点
    worn = .014 * (cloud(.5, 81) - .5) + .028 * wheels
    alpha = np.clip(.5 + (paint - worn) * 1.4, 0, 1) * (road_mask > .5)

    # ---------------- 油泥、洼地
    grime = .62 * step(.55, .05, sdf(road)) * road_mask * (.5 + .8 * cloud(1.2, 91)) + .75 * step(.95, .05, away_built) * outdoors * (.35 + .9 * cloud(1., 92))
    grime += .30 * step(.60, .85, cloud(3., 93)) * (concrete + brick + foot + asphalt)
    # 海堤五十米铺的是一样的砖：陆侧矮墙脚下积泥，靠海那侧被浪打湿的一条忽宽忽窄，中间几处踩脏的
    wall = (X > 36.4) & (X < 88) & (Zc > 16.3) & (Zc < 23.5)
    spray = step(1, 0, (23.4 - Zc) / (.5 + 3.4 * np.clip(cloud(2.6, 121) - .25, 0, 1))) * (.35 + .65 * cloud(.9, 122))
    silt = step(.80, .05, Zc - 16.4) * (.30 + .75 * cloud(1.1, 123))
    grime = np.maximum(grime, wall * np.maximum(np.maximum(spray, silt), .42 * step(.52, .80, cloud(3.4, 124))))
    # 屋里：墙角积灰、从门口带进来的泥脚印、随处洒的渍；仓库和泵房多几摊油和叉车轮印
    inside_built, (dust, spill, drip, prints, tyre) = sdf(built), [cloud(k, 101 + i) for i, k in enumerate((.9, 1.7, .62, .45, .8))]
    for b in layout["buildings"]:
        x0, z0, x1, z1 = b["footprint"]
        box = np.s_[max(0, int((z0 - Z0) * S)):int((z1 - Z0) * S) + 1, max(0, int((x0 - X0) * S)):int((x1 - X0) * S) + 1]
        cx_, cz_ = (x0 + x1) / 2, (z0 + z1) / 2
        works = b["style"] in ("warehouse", "pumphouse", "boathouse")
        deep = inside_built[box]
        dirt = .85 * step(1.05, .22, deep) * (.30 + .9 * dust[box]) + .55 * step(.56, .80, spill[box])
        dirt += (.80 if works else .42) * step(.80, .97, drip[box])
        for side, at, *_ in b["doors"]:
            door = {"s": (at, z1), "n": (at, z0), "w": (x0, at), "e": (x1, at)}[side]
            step_in = {"s": (0, -1), "n": (0, 1), "w": (1, 0), "e": (-1, 0)}[side]
            near = (door[0] + step_in[0] * 2.2, door[1] + step_in[1] * 2.2)
            dirt = np.maximum(dirt, line((door, near, (cx_, cz_)), 1.5, .8)[box] * (.35 + .95 * prints[box]))
            if works:                                                                                                    # 两道轮印，从门口拐进去
                for off in (-.55, .55):
                    ox, oz = (off, 0) if step_in[0] == 0 else (0, off)
                    dirt = np.maximum(dirt, line(((door[0] + ox, door[1] + oz), (near[0] + ox, near[1] + oz), (cx_ + ox * 3.2, cz_ + oz * 3.2 + off)), .22, .1)[box] * (.55 + .5 * tyre[box]))
        grime[box] = np.where(deep > .12, np.clip(dirt, 0, 1), grime[box])
    flat = ~deck
    along_kerb = step(1.0, .1, sdf(road)) * road_mask
    basin = asphalt * np.maximum(along_kerb * step(.50, .78, cloud(2.2, 94)), step(.66, .84, cloud(1.8, 95)) * .8)
    basin = np.maximum(basin, (concrete + brick * .6 + foot * .5) * step(.60, .82, cloud(3.2, 96)))
    basin = np.maximum(basin, layers[8] * step(.52, .80, cloud(1.6, 97)) * .9)
    basin *= np.where(ground < -.3, F(.25), F(1))                                                                         # 潮线以下的水泥（暗渠口前那块）只留一点潮印，水由那股细流给
    # 滩涂：水顺着小起伏流，坑里积成水洼、之间连成沟汊，都通到潮沟和海里（着色器按这个深浅出湿痕、浅水、水面三段）
    basin = np.maximum(basin, tideland)
    basin *= outdoors * flat

    # ---------------- 存图
    def png(name, planes):
        a8 = np.empty((H, W, 4), np.uint8)
        for c, at in enumerate((2, 1, 0, 3)):
            a8[..., at] = np.clip(planes[c], 0, 1) * 255 + .5
        cv2.imwrite(str(DIR / name), a8, [cv2.IMWRITE_PNG_COMPRESSION, 6])
    png("zone_a.png", layers[:4]); png("zone_b.png", layers[4:8])
    png("tone.png", [np.clip(t, .05, 1.99) * .5 for t in tone] + [alpha])
    png("ground.png", [np.ones((H, W), F), grime, basin, np.zeros((H, W), F)])
    small = np.where(deck, walk, ground)[::2, ::2][:H // 2, :W // 2]
    small[::-1].astype(np.float16).tofile(DIR / "walk.bin")

    # ---------------- 路缘石、井盖、雨水篦子
    kerbs, lids, drains = [], [], []
    road, walkway = square                                                                                                 # 按原来的边排一遍，随机数的次序不变；断头那几块最后再拿掉
    def class_at(x, z):
        i, j = int((x - X0) * S), int((z - Z0) * S)
        return ("road" if road[j, i] else "walk" if walkway[j, i] else "plaza" if plaza[j, i] else "slab" if slab[j, i] else "soft") if 0 <= i < W and 0 <= j < H else "soft"
    for x0, z0, x1, z1 in ROADS:
        for side in ("n", "s", "w", "e"):
            ns = side in "ns"; lo, hi = (x0, x1) if ns else (z0, z1)
            at = {"n": z0, "s": z1, "w": x0, "e": x1}[side]; out = -1 if side in "nw" else 1
            u = lo + .5
            while u < hi:
                p_in, p_out = ((u, at - out * .3), (u, at + out * .45)) if ns else ((at - out * .3, u), (at + out * .45, u))
                if class_at(*p_in) == "road" and class_at(*p_out) in ("walk", "plaza", "slab") and all(class_at(*(((u + e, at + out * .45)) if ns else ((at + out * .45, u + e)))) != "road" for e in (-.49, .49)):
                    gone = rng.random() < .035
                    if not gone:
                        c = at + out * .075
                        kerbs.append([round(v, 3) for v in ((u, c) if ns else (c, u))] + [0 if ns else 1, round(float(rng.normal(0, .012)), 4), round(float(rng.uniform(.045, .075)), 4), round(float(rng.random()), 3), out])
                    if rng.random() < .028:
                        drains.append([round(v, 3) for v in ((u, at - out * .24) if ns else (at - out * .24, u))] + [0 if ns else 1])
                u += 1.
    for x, z in ((-66, -7.9), (-44.5, -10.2), (-28, -7.8), (-3, -10.1), (17, -7.9), (-75.9, -26), (-73.6, 1.6), (-36.4, -19), (3.5, -26), (6.4, 4.5), (-55, 11.8), (-22, 9.2), (9.5, 11.7), (-75.8, -52), (-71.2, 20), (-49, 31), (-12, -53.6), (17.6, -52.6)):
        lids.append([x, z, round(float(rng.uniform(0, 6.28)), 3)])
    # 完全一样的位置只留一块（两条路的边重合时）
    kerbs = list({(k[0], k[1]): k for k in kerbs}.values())
    def lost(x, z):
        return any((x - ex) * ox + (z - ez) * oz > -1.6 and abs((x - ex) * oz + (z - ez) * ox) < half + 1 and (x - ex) * ox + (z - ez) * oz < 3 for (ex, ez), (ox, oz), half in DEAD_ENDS)
    kerbs, drains = [k for k in kerbs if not lost(k[0], k[1])], [k for k in drains if not lost(k[0], k[1])]
    (DIR / "trim.json").write_text(json.dumps({"kerbs": kerbs, "lids": lids, "drains": drains}), encoding="utf-8")

    if a.preview:
        col = json.loads((ROOT / "ArtSource/Tidegate/surface/out/surface.json").read_text(encoding="utf-8"))
        names = ["grassTex", "sandTex", "mudTex", "rockTex", "paving", "asphalt", "slab", "sidewalk", "dirt"]
        base = np.stack([sum(layers[k] * F(col[n]["mean"][c]) for k, n in enumerate(names)) * tone[c] for c in range(3)], -1)
        base *= (1 - .35 * np.clip(grime, 0, 1))[..., None]
        base = base * (1 - .45 * np.clip(basin, 0, 1))[..., None] + np.array([.02, .04, .05], F) * np.clip(basin, 0, 1)[..., None]
        on = step(.47, .55, alpha)
        base = base * (1 - on[..., None] * .85) + np.array([.55, .52, .44], F) * on[..., None] * .85
        im = np.clip(np.where(base < .0031308, base * 12.92, 1.055 * np.maximum(base, 1e-6) ** (1 / 2.4) - .055), 0, 1)
        cv2.imwrite(a.preview, (im[..., ::-1] * 255).astype(np.uint8), [cv2.IMWRITE_JPEG_QUALITY, 90])
    print("TIDEGATE_GROUND_OK", W, H, "kerbs", len(kerbs), "lids", len(lids), "drains", len(drains), "layers", [round(float(q.mean()), 3) for q in layers])
    return 0


if __name__ == "__main__":
    sys.exit(main())
