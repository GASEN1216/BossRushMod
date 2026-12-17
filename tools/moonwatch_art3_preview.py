"""望月川第三批美术 A 组精模的离线预览：numpy 软件光栅化，Pillow 拼图。

每类出一张「原型 vs 精模」对照（近景两侧 + 其它 variant），另按游戏距离（约 58 像素 / 米，相机俯角 52°）
渲染该类在图上最密的一簇真实实例。暖色主光俯角 55°、相对相机偏航 −30°，带阴影与天光环境光。
输出到 Build/MoonwatchArt3-1216/models/a/，并拼一张 overview.png。
"""

import argparse
from math import cos, radians, sin

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import moonwatch_art3_modelcheck as check

FONT = "C:/Windows/Fonts/msyh.ttc"
SUN = np.array([1.0, 0.86, 0.68]) * 1.2
SKY = np.array([0.46, 0.50, 0.58]) * 0.62
BOUNCE = np.array([0.46, 0.36, 0.25]) * 0.42
GROUND = 0x8E7A5A
BACK = (30, 38, 40)
GAME_SCALE = 58.0  # 相机臂长 45 m、竖直视野 23.5°、1080 像素高
SS = 2


def lin(c):
    v = np.array([c >> 16, c >> 8 & 255, c & 255]) / 255.0
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def encode(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def basis(yaw, pitch):
    # Unity 左手系：right = Cross(up, forward)，up = Cross(forward, right)。
    yaw, pitch = radians(yaw), radians(pitch)
    f = np.array([sin(yaw) * cos(pitch), -sin(pitch), cos(yaw) * cos(pitch)])
    r = np.cross([0.0, 1.0, 0.0], f)
    r /= np.linalg.norm(r)
    return r, np.cross(f, r), f


def raster(px, depth, w, h, keep):
    """逐三角形扫描。px 为 (N,3,2) 像素坐标，depth 为 (N,3)。返回三角形号与重心坐标。"""
    ids = np.full((h, w), -1, np.int32)
    zbuf = np.full((h, w), np.inf)
    bary = np.zeros((h, w, 3))
    for i in np.flatnonzero(keep):
        p = px[i]
        x0, y0 = np.floor(p.min(0)).astype(int)
        x1, y1 = np.ceil(p.max(0)).astype(int)
        x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, w - 1), min(y1, h - 1)
        if x0 > x1 or y0 > y1:
            continue
        area = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[1, 1] - p[0, 1]) * (p[2, 0] - p[0, 0])
        if abs(area) < 1e-9:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        b = np.empty(gx.shape + (3,))
        for k in range(3):
            a, c = p[(k + 1) % 3], p[(k + 2) % 3]
            b[..., k] = ((c[0] - a[0]) * (gy - a[1]) - (c[1] - a[1]) * (gx - a[0])) / area
        inside = (b >= -1e-7).all(-1)
        z = b @ depth[i]
        region = zbuf[y0 : y1 + 1, x0 : x1 + 1]
        m = inside & (z < region)
        if not m.any():
            continue
        region[m] = z[m]
        ids[y0 : y1 + 1, x0 : x1 + 1][m] = i
        bary[y0 : y1 + 1, x0 : x1 + 1][m] = b[m]
    return ids, bary


def render(tris, colors, yaw=35.0, pitch=52.0, scale=None, size=(420, 320), frame=None, ground=True):
    """tris: (N,3,3) Unity 世界坐标（地面 y=0），colors: (N,3,3) 线性。返回 PIL 图与所用比例。"""
    right, up, fwd = basis(yaw, pitch)
    normals = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
    normals /= np.maximum(np.linalg.norm(normals, axis=1), 1e-12)[:, None]
    pts = frame if frame is not None else tris.reshape(-1, 3)
    u, v = pts @ right, pts @ up
    w, h = size
    if scale is None:
        scale = min(w * 0.86 / max(np.ptp(u), 1e-3), h * 0.84 / max(np.ptp(v), 1e-3))
    cu, cv = (u.min() + u.max()) / 2, (v.min() + v.max()) / 2
    if ground:
        # 地面铺满画面：按屏幕四角反投到 y=0。
        r = max(w, h) / scale * 1.5
        lo = pts.mean(0)
        gx0, gx1, gz0, gz1 = lo[0] - r, lo[0] + r, lo[2] - r, lo[2] + r
        quad = np.array([[(gx0, 0, gz0), (gx0, 0, gz1), (gx1, 0, gz1)], [(gx0, 0, gz0), (gx1, 0, gz1), (gx1, 0, gz0)]])
        tris = np.concatenate([tris, quad])
        colors = np.concatenate([colors, np.broadcast_to(lin(GROUND), (2, 3, 3))])
        normals = np.concatenate([normals, [[0, 1, 0], [0, 1, 0]]])
    W, H = w * SS, h * SS
    s = scale * SS
    flat = tris.reshape(-1, 3)
    px = np.stack([(flat @ right - cu) * s + W / 2, (cv - flat @ up) * s + H / 2], -1).reshape(-1, 3, 2)
    depth = (flat @ fwd).reshape(-1, 3)
    keep = normals @ fwd < -1e-6
    ids, bary = raster(px, depth, W, H, keep)
    # 主光相对相机偏航 −30°，俯角 55°；朝光源的方向 L。
    lr, lu, lf = basis(yaw - 30.0 + 180.0, 55.0)
    L = -lf
    shadow = shadow_map(tris[: len(tris) - (2 if ground else 0)], lr, lu, lf)
    out = np.empty((H, W, 3))
    out[:] = np.array(BACK) / 255.0
    hit = ids >= 0
    idx = ids[hit]
    b = bary[hit]
    albedo = np.einsum("nk,nkc->nc", b, colors[idx])
    n = normals[idx]
    pos = np.einsum("nk,nkc->nc", b, tris[idx])
    lit = np.clip(n @ L, 0.0, None) * shadow(pos)
    amb = SKY * (0.5 + 0.5 * n[:, 1:2]) + BOUNCE * (0.5 - 0.5 * n[:, 1:2])
    light = lit[:, None] * SUN + amb
    out[hit] = encode(albedo * light)
    img = Image.fromarray(np.rint(out * 255).astype(np.uint8)).resize((w, h), Image.LANCZOS)
    return img, scale


def shadow_map(tris, right, up, fwd, res=1400):
    if not len(tris):
        return lambda pos: np.ones(len(pos))
    flat = tris.reshape(-1, 3)
    u, v, d = flat @ right, flat @ up, flat @ fwd
    pad = 0.5
    u0, v0 = u.min() - pad, v.min() - pad
    k = (res - 1) / max(u.max() + pad - u0, v.max() + pad - v0)
    px = np.stack([(u - u0) * k, (v.max() + pad - v) * k], -1).reshape(-1, 3, 2)
    ids, bary = raster(px, d.reshape(-1, 3), res, res, np.ones(len(tris), bool))
    depth = np.full((res, res), np.inf)
    m = ids >= 0
    depth[m] = np.einsum("nk,nk->n", bary[m], d.reshape(-1, 3)[ids[m]])
    vtop = v.max() + pad

    def lookup(pos):
        x = (pos @ right - u0) * k
        y = (vtop - pos @ up) * k
        z = pos @ fwd
        acc = np.zeros(len(pos))
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                xi = np.clip(np.floor(x).astype(int) + dx, 0, res - 1)
                yi = np.clip(np.floor(y).astype(int) + dy, 0, res - 1)
                acc += z <= depth[yi, xi] + 0.03 + 2.5 / k
        return acc / 9.0

    return lookup


def place(local, colors, A, tint, t=(0.0, 0.0, 0.0)):
    """局部 → 世界，去掉地形剪切并把底面放到 y=0。"""
    A = A.copy()
    A[1, 0] = A[1, 2] = 0.0
    world = local @ A.T + np.array(t) + (0.0, 0.5 * A[1, 1], 0.0)
    return world, colors * tint


def build(kind, proto, variant, loot):
    import moonwatch_art3_models_a as models

    if kind not in models.PARTS_A:
        return proto["tris"], proto["colors"], len(proto["tris"])
    count, pick = models.PARTS_A[kind]
    keep = np.ones(count, bool)
    keep[pick] = False
    xyz, col = models.model_a(kind, variant, loot)
    return (
        np.concatenate([proto["tris"][keep], xyz]),
        np.concatenate([proto["colors"][keep], col]),
        int(keep.sum()) + len(xyz),
    )


def median_matrix(proto):
    A = proto["A"]
    sx = np.median(np.linalg.norm(A[:, :, 0], axis=1))
    sz = np.median(np.linalg.norm(A[:, :, 2], axis=1))
    return np.diag([sx, np.median(A[:, 1, 1]), sz])


def label(img, text, sub=""):
    d = ImageDraw.Draw(img)
    d.text((10, 6), text, fill=(255, 232, 189), font=ImageFont.truetype(FONT, 18))
    if sub:
        d.text((10, 30), sub, fill=(200, 200, 190), font=ImageFont.truetype(FONT, 14))
    return img


def cluster(proto, radius=7.0):
    xz = proto["t"][:, [0, 2]]
    d = np.linalg.norm(xz[:, None] - xz[None], axis=-1)
    center = xz[np.argmax((d < radius).sum(1))]
    sel = np.flatnonzero((abs(xz[:, 0] - center[0]) < 8.0) & (abs(xz[:, 1] - center[1]) < 6.0))
    return sel, center


def kind_sheet(kind, proto, variants):
    A = median_matrix(proto)
    tint = np.array([0.95, 0.9, 0.81])
    loot = False
    base, bcol = place(proto["tris"], proto["colors"], A, tint)
    views = [(base, bcol, "原型", f"{len(proto['tris'])} 面", 35.0)]
    tiles = []
    for j, var in enumerate(variants):
        tris, cols, n = build(kind, proto, var, loot)
        w, c = place(tris, cols, A, tint)
        views.append((w, c, f"精模 v{var}", f"{n} 面", 35.0))
        if j == 0:
            views.append((w, c, f"精模 v{var} 背面", "", 215.0))
            views.insert(1, (base, bcol, "原型 背面", "", 215.0))
    frame = np.concatenate([v[0].reshape(-1, 3) for v in views])
    for w, c, name, sub, yaw in views:
        img, _ = render(w, c, yaw=yaw, frame=frame)
        tiles.append(label(img, name, sub))
    if proto["loot"].any():
        tris, cols, n = build(kind, proto, variants[0], True)
        w, c = place(tris, cols, A, np.array([1.0, 0.72, 0.33]))
        img, _ = render(w, c, frame=frame)
        tiles.append(label(img, "精模 可搜刮", f"{n} 面"))
        img, _ = render(*place(proto["tris"], proto["colors"], A, np.array([1.0, 0.72, 0.33])), frame=frame)
        tiles.insert(1, label(img, "原型 可搜刮"))
    # 游戏距离的一簇真实实例：原型与精模同一画框。
    sel, center = cluster(proto)
    games = []
    for refined in (False, True):
        ws, cs = [], []
        for i in sel:
            off = proto["t"][i] - (center[0], proto["t"][i][1], center[1])
            if refined:
                tris, cols, _ = build(kind, proto, int(proto["variant"][i]), bool(proto["loot"][i]))
            else:
                tris, cols = proto["tris"], proto["colors"]
            w, c = place(tris, cols, proto["A"][i], proto["tint"][i], (off[0], 0.0, off[2]))
            ws.append(w)
            cs.append(c)
        ws, cs = np.concatenate(ws), np.concatenate(cs)
        if not refined:
            frame = ws.reshape(-1, 3)
        img, _ = render(ws, cs, yaw=30.0, pitch=52.0, scale=GAME_SCALE, size=(840, 520), frame=frame)
        games.append(label(img, ("精模" if refined else "原型") + f" · 游戏距离 · {len(sel)} 件"))
    cols = 4
    rows = (len(tiles) + cols - 1) // cols
    tw, th = tiles[0].size
    sheet = Image.new("RGB", (max(cols * tw, 2 * 840), rows * th + 520 + 40), BACK)
    d = ImageDraw.Draw(sheet)
    d.text((10, 6), kind, fill=(245, 174, 80), font=ImageFont.truetype(FONT, 24))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * tw, 40 + (i // cols) * th))
    for i, g in enumerate(games):
        sheet.paste(g, (i * 840, 40 + rows * th))
    return sheet


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kinds", nargs="*", default=check.KINDS_A)
    parser.add_argument("--variants", type=int, nargs="+", default=[0, 7, 13])
    parser.add_argument("--no-overview", action="store_true")
    parser.add_argument("--overview-only", action="store_true", help="只用磁盘上已有的各类图拼总览")
    args = parser.parse_args()
    if args.overview_only:
        overview_from_disk()
        return
    protos = check.load_protos()
    check.OUT.mkdir(parents=True, exist_ok=True)
    sheets = []
    for kind in args.kinds:
        sheet = kind_sheet(kind, protos[kind], args.variants)
        name = f"{check.KINDS_A.index(kind):02d}_{kind}.png"
        sheet.save(check.OUT / name)
        print("wrote", name, flush=True)
        sheets.append((kind, sheet))
    if not args.no_overview and len(sheets) == len(check.KINDS_A):
        overview(sheets)


def overview(sheets):
    """每类一格：原型近景 | 精模 v0 近景 | 原型游戏距离 | 精模游戏距离。两列排布。"""
    nw, nh = 252, 192
    gw, gh = 311, 192
    pad = 8
    cell_w, cell_h = 2 * nw + 2 * gw + 5 * pad, nh + 34
    cols = 2
    rows = (len(sheets) + cols - 1) // cols
    img = Image.new("RGB", (cols * cell_w, rows * cell_h + 56), BACK)
    d = ImageDraw.Draw(img)
    d.text((14, 12), "望月川 · 物件精模 A 组 · 每格：原型近景 | 精模近景 | 原型游戏距离 | 精模游戏距离", fill=(255, 232, 189), font=ImageFont.truetype(FONT, 26))
    small = ImageFont.truetype(FONT, 18)
    for i, (kind, sheet) in enumerate(sheets):
        x0, y0 = (i % cols) * cell_w, 56 + (i // cols) * cell_h
        loot = kind in __import__("moonwatch_art3_models_a").LOOT
        def tile(k):
            tx, ty = (k % 4) * 420, 40 + (k // 4) * 320
            return sheet.crop((tx, ty, tx + 420, ty + 320)).resize((nw, int(320 * nw / 420)), Image.LANCZOS).crop((0, 0, nw, nh))
        game = sheet.crop((0, sheet.height - 520, 1680, sheet.height))
        parts = [tile(0), tile(3 if loot else 2), game.crop((0, 0, 840, 520)).resize((gw, gh), Image.LANCZOS), game.crop((840, 0, 1680, 520)).resize((gw, gh), Image.LANCZOS)]
        x = x0 + pad
        for part in parts:
            img.paste(part, (x, y0 + 28))
            x += part.width + pad
        d.text((x0 + pad, y0 + 4), kind, fill=(245, 174, 80), font=small)
    img.save(check.OUT / "overview.png")
    print("wrote overview.png", flush=True)


def overview_from_disk():
    sheets = []
    for i, kind in enumerate(check.KINDS_A):
        sheets.append((kind, Image.open(check.OUT / f"{i:02d}_{kind}.png").convert("RGB")))
    overview(sheets)


if __name__ == "__main__":
    main()
