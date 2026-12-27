"""art4 第四步：逐顶点天光遮蔽，写进 normal.w。

以前每件东西只靠屏幕空间接触暗贴地，袋子之间、檐下、箱子底和地面都一样亮，看着像浮在地上。
这里对每个顶点往上半球打 16 条短射线（2 米内），近处挡得越多越暗；地表页也算，物件脚下自然有一圈暗。
大面只有四个角有顶点，角上算出来的遮蔽会糊满整面，所以按边长减弱。
输出 light_new.bin（model_v 顺序）与 light_old.bin（scan 顺序，供没重写的贴图件和地表页）。
"""
import pickle
import time

import numba as nb
import numpy as np
from scipy import ndimage

import moonwatch_art as art
import moonwatch_art4 as art4

REACH = 2.0
TILE = 48.0
INSIDE = .95            # 筒仓、锁着的屋子：走不进去，透视圈却会照见里面的地。本来就在影子里，再压暗就是一个黑洞
CREVICE = .45           # 走得到的地面：两面高墙夹着的缝也得看得见脚下
HALL = 14.0
STACK = {"/obs2/": 1, "/obs3/": 2, "/obs4/": 3}      # 测月站四层叠着放、一次只显示一层：错开算，别把上一层的楼梯影子烤到下一层地上
RAYS = 16
LEAF = 4


def fan(n=RAYS):
    """余弦分布的半球方向（切空间）。"""
    i = np.arange(n) + .5
    r, a = np.sqrt(i / n), i * 2.399963
    return np.stack([r * np.cos(a), np.sqrt(1 - i / n), r * np.sin(a)], -1).astype("f4")


def morton(p, low, size):
    q = np.clip((p - low) / size * 1023, 0, 1023).astype("u4")
    out = np.zeros(len(p), "u4")
    for bit in range(10):
        for k in range(3):
            out |= ((q[:, k] >> bit) & 1) << (3 * bit + k)
    return out


def tree(tri):
    """按莫顿序排好的完全二叉树：叶子 4 个三角，盒子自底向上两两合并。"""
    low, high = tri.min(1), tri.max(1)
    order = np.argsort(morton((low + high) * .5, low.min(0), np.maximum(high.max(0) - low.min(0), 1e-3)), kind="stable")
    tri, low, high = tri[order], low[order], high[order]
    leaves = 1
    while leaves * LEAF < len(tri):
        leaves *= 2
    box = np.empty((2 * leaves, 6), "f4")
    box[:, :3], box[:, 3:] = 1e9, -1e9
    n = (len(tri) + LEAF - 1) // LEAF
    at = np.arange(0, len(tri), LEAF)
    box[leaves:leaves + n, :3] = np.minimum.reduceat(low, at)
    box[leaves:leaves + n, 3:] = np.maximum.reduceat(high, at)
    k = leaves
    while k > 1:
        a = box[k:2 * k]
        box[k // 2:k, :3] = np.minimum(a[0::2, :3], a[1::2, :3])
        box[k // 2:k, 3:] = np.maximum(a[0::2, 3:], a[1::2, 3:])
        k //= 2
    return np.stack([tri[:, 0], tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]], 1), box, leaves


@nb.njit(cache=True, fastmath=True)
def shade_some(first, last, pos, normal, tri, box, leaves, rays, reach, out):
    count = tri.shape[0]
    stack = np.empty(48, np.int32)
    for i in range(first, last):
        n = normal[i]
        # 切空间
        if abs(n[1]) < .9:
            tx, ty, tz = n[2], np.float32(0), -n[0]
        else:
            tx, ty, tz = np.float32(0), -n[2], n[1]
        l = 1.0 / np.sqrt(tx * tx + ty * ty + tz * tz)
        tx, ty, tz = tx * l, ty * l, tz * l
        bx, by, bz = n[1] * tz - n[2] * ty, n[2] * tx - n[0] * tz, n[0] * ty - n[1] * tx
        ox, oy, oz = pos[i, 0] + n[0] * .025, pos[i, 1] + n[1] * .025, pos[i, 2] + n[2] * .025
        blocked = 0.0
        for r in range(rays.shape[0]):
            u, v, w = rays[r, 0], rays[r, 1], rays[r, 2]
            dx, dy, dz = tx * u + n[0] * v + bx * w, ty * u + n[1] * v + by * w, tz * u + n[2] * v + bz * w
            ix = 1.0 / dx if abs(dx) > 1e-7 else 1e7
            iy = 1.0 / dy if abs(dy) > 1e-7 else 1e7
            iz = 1.0 / dz if abs(dz) > 1e-7 else 1e7
            best = reach
            top = 1
            stack[0] = 1
            while top > 0:
                top -= 1
                k = stack[top]
                b = box[k]
                if b[0] > b[3]:
                    continue
                t0, t1 = (b[0] - ox) * ix, (b[3] - ox) * ix
                lo, hi = min(t0, t1), max(t0, t1)
                t0, t1 = (b[1] - oy) * iy, (b[4] - oy) * iy
                lo, hi = max(lo, min(t0, t1)), min(hi, max(t0, t1))
                t0, t1 = (b[2] - oz) * iz, (b[5] - oz) * iz
                lo, hi = max(lo, min(t0, t1)), min(hi, max(t0, t1))
                if hi < max(lo, 0.0) or lo > best:
                    continue
                if k < leaves:
                    stack[top], stack[top + 1] = 2 * k, 2 * k + 1
                    top += 2
                    continue
                s = (k - leaves) * LEAF
                for j in range(s, min(s + LEAF, count)):
                    q = tri[j]
                    px, py, pz = dy * q[2, 2] - dz * q[2, 1], dz * q[2, 0] - dx * q[2, 2], dx * q[2, 1] - dy * q[2, 0]
                    det = q[1, 0] * px + q[1, 1] * py + q[1, 2] * pz
                    if abs(det) < 1e-12:
                        continue
                    inv = 1.0 / det
                    sx, sy, sz = ox - q[0, 0], oy - q[0, 1], oz - q[0, 2]
                    a = (sx * px + sy * py + sz * pz) * inv
                    if a < 0 or a > 1:
                        continue
                    cx, cy, cz = sy * q[1, 2] - sz * q[1, 1], sz * q[1, 0] - sx * q[1, 2], sx * q[1, 1] - sy * q[1, 0]
                    c = (dx * cx + dy * cy + dz * cz) * inv
                    if c < 0 or a + c > 1:
                        continue
                    t = (q[2, 0] * cx + q[2, 1] * cy + q[2, 2] * cz) * inv
                    if .004 < t < best:
                        best = t
            if best < reach:
                f = 1.0 - best / reach
                blocked += f * (1.5 - .5 * f)
        out[i] = max(1.0 - blocked / rays.shape[0], 0.0)


@nb.njit(cache=True, parallel=True, fastmath=True)
def shade(pos, normal, tri, box, leaves, rays, reach, out):
    n, chunk = pos.shape[0], 256
    for c in nb.prange((n + chunk - 1) // chunk):
        shade_some(c * chunk, min((c + 1) * chunk, n), pos, normal, tri, box, leaves, rays, reach, out)


@nb.njit(cache=True)
def longest(p, t, size):
    """每个顶点所在三角的最短的「最长边」：大面的角按这个减弱。"""
    for i in range(t.shape[0]):
        m = 0.0
        for k in range(3):
            a, b = p[t[i, k]], p[t[i, (k + 1) % 3]]
            m = max(m, (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2)
        for k in range(3):
            j = t[i, k]
            if m < size[j]:
                size[j] = m


def spread(p, t, tile, reach):
    """每个三角压到哪几块地（含外扩）：返回（块号, 三角号）。"""
    q = p[t][:, :, ::2]
    low, high = np.floor((q.min(1) - reach) / tile).astype("i4"), np.floor((q.max(1) + reach) / tile).astype("i4")
    ids = np.arange(len(t))
    out = []
    for dx in range(int((high[:, 0] - low[:, 0]).max(initial=0)) + 1):
        for dz in range(int((high[:, 1] - low[:, 1]).max(initial=0)) + 1):
            ok = (low[:, 0] + dx <= high[:, 0]) & (low[:, 1] + dz <= high[:, 1])
            out.append((key(low[ok, 0] + dx, low[ok, 1] + dz), ids[ok]))
    return np.concatenate([a for a, _ in out]), np.concatenate([b for _, b in out])


def key(x, z):
    return ((x + 512) * 1024 + (z + 512)).astype("i4")


def sealed(pos):
    """走不进去的地方（离能走的格子一米以上）。"""
    flag = np.fromfile(art4.ROOT / "ArtSource/Moonwatch/5.10-art-tour/export/grid_flag.u8", "u1").reshape(2400, 2880) & 1
    deep = ndimage.distance_transform_edt(flag) >= 4
    i, j = np.floor((pos[:, 2] + 410) * 4).astype(int), np.floor((pos[:, 0] + 248) * 4).astype(int)
    ok = (i >= 0) & (j >= 0) & (i < 2400) & (j < 2880)
    out = np.zeros(len(pos), bool)
    out[ok] = deep[i[ok], j[ok]]
    return out


def walkable(pos):
    """脚能踩到的地方。"""
    flag = np.fromfile(art4.ROOT / "ArtSource/Moonwatch/5.10-art-tour/export/grid_flag.u8", "u1").reshape(2400, 2880) & 1
    i, j = np.floor((pos[:, 2] + 410) * 4).astype(int), np.floor((pos[:, 0] + 248) * 4).astype(int)
    ok = (i >= 0) & (j >= 0) & (i < 2400) & (j < 2880)
    out = np.zeros(len(pos), bool)
    out[ok] = flag[i[ok], j[ok]] == 0
    return out


def closets(P, N, light, tk, tv):
    """四面和头顶都有实物、人又进不去的地面，遮蔽抬到 INSIDE。"""
    pick = np.nonzero((N[:, 1] > 90) & (light < INSIDE * 255) & (P[:, 0] < 505))[0]
    pick = pick[sealed(P[pick])]
    if not len(pick):
        return 0
    a, b = np.floor(P[pick, 0] / TILE).astype("i4"), np.floor(P[pick, 2] / TILE).astype("i4")
    k, total = key(a, b), 0
    turn = np.arange(8) / 8 * 2 * np.pi
    ways = np.concatenate([[[0, 1, 0]], np.stack([np.cos(turn), np.zeros(8), np.sin(turn)], -1)]).astype("f4")
    for tile in np.unique(k):
        i = pick[k == tile]
        x, z = a[k == tile][0], b[k == tile][0]
        near = [key(np.int32(x + dx), np.int32(z + dz)) for dx in (-1, 0, 1) for dz in (-1, 0, 1)]
        t = np.concatenate([tv[slice(*np.searchsorted(tk, [n, n + 1]))] for n in near])
        q = P[t.ravel()].reshape(-1, 3, 3)
        low, high = P[i].min(0) - HALL, P[i].max(0) + HALL
        q = q[((q.max(1) > low) & (q.min(1) < high + [0, 20, 0])).all(1)]
        if len(i) < 6 or len(q) < 12:
            continue
        packed, box, leaves = tree(q)
        at, got = np.ascontiguousarray(P[i]) + np.array([0, 1, 0], "f4"), np.empty(len(i), "f4")
        shut = np.ones(len(i), bool)
        for w in ways:
            shade(at, np.tile(w, (len(i), 1)), packed, box, leaves, np.array([[0, 1, 0]], "f4"), np.float32(HALL * (2 if w[1] else 1)), got)
            shut &= got < .9999
        light[i[shut]] = np.maximum(light[i[shut]], int(INSIDE * 255))
        total += int(shut.sum())
    return total


def placed(v, user):
    """网格自己的坐标 → 世界坐标和法线；测月站四层按 STACK 错开。"""
    p, n, a = np.ascontiguousarray(v["pos"]), np.ascontiguousarray(v["normal"][:, :3]), user["matrix"]
    if not np.allclose(a, np.eye(4), atol=1e-6):
        p = (p @ a[:3, :3].T + a[:3, 3]).astype("f4")
        w = n.astype("f4") @ np.linalg.inv(a[:3, :3])
        n = np.rint(w / np.maximum(np.linalg.norm(w, axis=1, keepdims=True), 1e-6) * 127).astype("i1")
    return p + np.float32([0, 0, 480 * next((k for name, k in STACK.items() if name in user["path"]), 0)]), n


def cell(p):
    return tuple(np.clip(np.floor((p[:, i] - low) * 2).astype("i4"), 0, 4399) for i, low in ((0, -260), (2, -420)))


def reused(work, pack_, models, mv, P):
    """和上一版造型（prev/）逐张比：没动过的顶点沿用上次的遮蔽，动过的、离变动两米以内的重算。→ (要重算的, 上次的值)"""
    prev = work / "prev"
    old = pickle.load((prev / "model.pkl").open("rb"))["meshes"]
    ov, ol = np.memmap(prev / "model_v.bin", art.RECORD, "r"), np.fromfile(prev / "light_new.bin", "u1")
    assert len(ov) == len(ol)
    kept = np.concatenate([np.zeros(len(mv), "u1"), np.fromfile(work / "light_old.bin", "u1")])
    fresh, spots = np.zeros(len(kept), bool), np.zeros((4400, 4400), bool)
    mix = lambda v: (v.view("<u8").reshape(-1, 3) * np.array([0x9E3779B97F4A7C15, 0xC2B2AE3D27D4EB4F, 0x165667B19E3779F9], "u8")).sum(1)
    for uid, m in models.items():
        a, o = np.asarray(mv[m["v0"]:m["v1"]]), old.get(uid)
        b = np.asarray(ov[o["v0"]:o["v1"]]) if o else a[:0]
        if len(a) == len(b) and a.tobytes() == b.tobytes():
            kept[m["v0"]:m["v1"]] = ol[o["v0"]:o["v1"]]
            continue
        x, y = mix(np.ascontiguousarray(a)), mix(np.ascontiguousarray(b))
        order = np.argsort(y)
        at = order[np.minimum(np.searchsorted(y[order], x), max(len(y) - 1, 0))] if len(y) else np.zeros(len(x), int)
        same = y[at] == x if len(y) else np.zeros(len(x), bool)
        i = np.arange(m["v0"], m["v1"])
        kept[i[same]], fresh[i[~same]] = ol[o["v0"] + at[same]] if o else 0, True
        spots[cell(P[i[~same]])] = True
        gone = np.ones(len(b), bool)
        gone[at[same]] = False
        if gone.any():
            spots[cell(placed(b[gone], pack_.users[uid][0])[0])] = True
    near = ndimage.distance_transform_edt(~spots) <= 2 * REACH + 1
    return fresh | near[cell(P)], kept


def run(source, work, output=None, only=None, reuse=False):
    """only：只重算这些块号，别处沿用上次的结果。reuse：和 prev/ 里的上一版比，只重算动过的地方。"""
    began = time.time()
    pack_ = art4.Pack(work)
    models = pickle.load((work / "model.pkl").open("rb"))["meshes"]
    mv, mt = np.memmap(work / "model_v.bin", art.RECORD, "r"), np.memmap(work / "model_t.bin", "<u4", "r").reshape(-1, 3)
    # 一次过一遍：世界坐标、法线、顶点大小落盘；顶点和三角按块分桶
    total = len(mv) + len(pack_.v)
    P = np.lib.format.open_memmap(work / "light_p.npy", "w+", "<f4", (total, 3))
    N = np.lib.format.open_memmap(work / "light_n.npy", "w+", "i1", (total, 3))
    Z = np.full(total, 0, "f2")
    vk, vi, tk, tv = [], [], [], []
    for uid, r in pack_.meshes.items():
        mat, user = pack_.material(uid), pack_.users[uid][0]
        if not mat or mat["ripple"] or mat["decal"]:
            continue
        new = uid in models
        m = models[uid] if new else r
        if m["v1"] == m["v0"] or m["t1"] == m["t0"]:
            continue
        v = (mv if new else pack_.v)[m["v0"]:m["v1"]]
        t = np.asarray((mt if new else pack_.t)[m["t0"]:m["t1"]]).astype("i4") - (0 if new else np.int32(m["v0"]))
        p, n = placed(v, user)
        base = m["v0"] + (0 if new else len(mv))
        P[base:base + len(p)], N[base:base + len(p)] = p, n
        size = np.full(len(p), 1e6, "f4")
        longest(p, t, size)
        Z[base:base + len(p)] = np.minimum(np.sqrt(size), 1000)
        vk.append(key(np.floor(p[:, 0] / TILE).astype("i4"), np.floor(p[:, 2] / TILE).astype("i4")))
        vi.append(np.arange(base, base + len(p), dtype="i4"))
        if all(u["active"] and u["enabled"] for u in pack_.users[uid]) and "/States/" not in user["path"]:
            k, i = spread(p, t, TILE, REACH)
            tk.append(k)
            tv.append(t[i] + np.int32(base))
    vk, vi, tk, tv = (np.concatenate(q) for q in (vk, vi, tk, tv))
    o = np.argsort(vk, kind="stable")
    vk, vi = vk[o], vi[o]
    o = np.argsort(tk, kind="stable")
    tk, tv = tk[o], tv[o]
    if reuse:
        again, kept = reused(work, pack_, models, mv, P)
        vk, vi = vk[again[vi]], vi[again[vi]]
        print("light reuse: recompute %d of %d" % (len(vi), total), flush=True)
    tiles = np.unique(vk) if only is None else np.asarray(only)
    print("light binned: vertices %d solid %d tiles %d, %.0fs" % (len(vi), len(tk), len(tiles), time.time() - began), flush=True)
    light, rays, cast = np.full(total, 255, "u1"), fan(), 0.0
    for k in tiles:
        i = vi[slice(*np.searchsorted(vk, [k, k + 1]))]
        t = tv[slice(*np.searchsorted(tk, [k, k + 1]))]
        if not len(t) or not len(i):
            continue
        packed, box, leaves = tree(P[t.ravel()].reshape(-1, 3, 3))
        n = N[i].astype("f4")
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-6)
        out = np.empty(len(i), "f4")
        q = np.ascontiguousarray(P[i])
        # 按莫顿序算，相邻顶点走同一片树，缓存命中高
        o = np.argsort(morton(q, q.min(0), np.maximum(q.max(0) - q.min(0), 1e-3)), kind="stable")
        c = time.time()
        got = np.empty(len(i), "f4")
        shade(q[o], n[o], packed, box, leaves, rays, np.float32(REACH), got)
        cast += time.time() - c
        out[o] = got
        light[i] = np.rint((1 - (1 - out) * np.clip(2.2 / np.maximum(Z[i], .01), .12, 1)) * 255)
    if reuse:
        light = np.where(again, light, kept).astype("u1")
    if only is not None:
        kept = np.concatenate([np.fromfile(work / n, "u1") for n in ("light_new.bin", "light_old.bin")])
        i = vi[np.isin(vk, tiles)]
        print("light patched %d, darker %d, lighter %d" % (len(i), (light[i] < kept[i]).sum(), (light[i] > kept[i]).sum()))
        kept[i] = light[i]
        light = kept
    lifted = closets(P, N, light, tk, tv)
    i = np.nonzero((N[:, 1] > 90) & (light < CREVICE * 255) & (P[:, 0] < 505))[0]
    i = i[walkable(P[i])]
    light[i] = int(CREVICE * 255)
    print("light crevices %d" % len(i))
    print("light closets %d, %.0fs" % (lifted, time.time() - began), flush=True)
    del P, N
    for name in ("light_p.npy", "light_n.npy"):
        (work / name).unlink()
    light[:len(mv)].tofile(work / "light_new.bin")
    light[len(mv):].tofile(work / "light_old.bin")
    h = np.histogram(light[vi], [0, 32, 64, 96, 128, 160, 192, 224, 256])[0]
    print("MOONWATCH_ART4_LIGHT_OK vertices %d tiles %d cast %.0fs, %.0fs" % (len(vi), len(tiles), cast, time.time() - began), (h / len(vi)).round(3).tolist(), flush=True)
