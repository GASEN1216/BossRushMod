"""离线看一眼网格：软件光栅化，用真实镜头的俯仰和视角，不进游戏、不开 Unity。只用来查形状、尺度、方向，不代表最终光照。

用法：python -X utf8 view.py 输出.jpg x,z[,岛] [x,z,岛 …] [--wide 倍数]
"""
import re
import sys
from pathlib import Path

import numba
import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
import themes  # noqa: E402

W, H = 960, 640


def camera(target, back=45.0, fov=23.5, wide=1.0):
    p, y = np.radians(55), np.radians(330)
    f = np.array([np.sin(y) * np.cos(p), -np.sin(p), np.cos(y) * np.cos(p)])
    r = np.array([np.cos(y), 0, -np.sin(y)])
    u = np.cross(f, r)
    return np.asarray(target) - f * back, r, u, f, H / 2 / np.tan(np.radians(fov * wide) / 2)


@numba.njit(cache=True)
def draw(px, py, pz, nor, uv, col, mode, tex, pal, depth, out, light):
    h, w = depth.shape
    for i in range(px.shape[0]):
        if pz[i].min() < 1:
            continue
        x0, x1, x2, y0, y1, y2 = px[i, 0], px[i, 1], px[i, 2], py[i, 0], py[i, 1], py[i, 2]
        a, b = max(int(min(x0, x1, x2)), 0), min(int(max(x0, x1, x2)) + 1, w - 1)
        c, d = max(int(min(y0, y1, y2)), 0), min(int(max(y0, y1, y2)) + 1, h - 1)
        area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(area) < 1e-9:
            continue
        for y in range(c, d + 1):
            for x in range(a, b + 1):
                fx, fy = x + .5, y + .5
                w0 = ((x1 - fx) * (y2 - fy) - (x2 - fx) * (y1 - fy)) / area
                w1 = ((x2 - fx) * (y0 - fy) - (x0 - fx) * (y2 - fy)) / area
                w2 = 1 - w0 - w1
                if w0 < 0 or w1 < 0 or w2 < 0:
                    continue
                z = 1 / (w0 / pz[i, 0] + w1 / pz[i, 1] + w2 / pz[i, 2])
                if z >= depth[y, x]:
                    continue
                n = nor[i, 0] * w0 + nor[i, 1] * w1 + nor[i, 2] * w2
                q = col[i, 0] * w0 + col[i, 1] * w1 + col[i, 2] * w2
                ao = n[3]
                l = np.sqrt(n[0] ** 2 + n[1] ** 2 + n[2] ** 2) + 1e-6
                lit = max((n[0] * light[0] + n[1] * light[1] + n[2] * light[2]) / l, 0.0)
                if mode == 1:
                    s, t = uv[i, 0, 0] * w0 + uv[i, 1, 0] * w1 + uv[i, 2, 0] * w2, uv[i, 0, 1] * w0 + uv[i, 1, 1] * w1 + uv[i, 2, 1] * w2
                    k = tex[min(int((1 - t) * tex.shape[0]), tex.shape[0] - 1), min(int(s * tex.shape[1]), tex.shape[1] - 1)]
                    if k[3] < .42:
                        continue
                    r = int(col[i, 0, 3] * 255 + .5)
                    leaf = pal[0, r] * (1 - k[0]) + pal[1, r] * k[0]
                    pet = pal[2, r] * (1 - k[0]) + pal[3, r] * k[0]
                    base = leaf * (1 - k[2]) + pet * k[2]
                elif mode == 2:
                    s, t = uv[i, 0, 0] * w0 + uv[i, 1, 0] * w1 + uv[i, 2, 0] * w2, uv[i, 0, 1] * w0 + uv[i, 1, 1] * w1 + uv[i, 2, 1] * w2
                    k = tex[int((1 - t % 1) * tex.shape[0]) % tex.shape[0], int((s % 1) * tex.shape[1]) % tex.shape[1]]
                    base = k[:3] * q[:3] * 2
                else:
                    rock = q[0]
                    base = np.array([.16, .27, .07]) * (1 - rock) + np.array([.52, .39, .24]) * rock * (.75 + .5 * q[2])
                depth[y, x] = z
                out[y, x] = base * (lit * 1.15 + .42) * (.35 + .65 * ao)


def load(name):
    raw = (geo.OUT / "mesh" / (name + ".bytes")).read_bytes()
    n, subs = np.frombuffer(raw, "<i4", 2, 4)
    counts = np.frombuffer(raw, "<i4", subs, 12)
    at = 12 + 4 * subs
    v = np.frombuffer(raw, geo.VERTEX, n, at)
    at += n * 28
    tris = []
    for c in counts:
        tris.append(np.frombuffer(raw, "<u4", c, at).reshape(-1, 3))
        at += 4 * c
    return v, tris


def shot(x, z, sid, wide=1.0):
    ground = geo.ISLANDS[sid][1]
    eye, r, u, f, scale = camera((x, ground, z), wide=wide)
    depth, out = np.full((H, W), 1e9), np.ones((H, W, 3)) * (.62, .74, .84)
    lin = lambda c: np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    tex = np.asarray(Image.open(geo.OUT / "atlas.png"), float) / 255
    layer = lambda k: lin(np.asarray(Image.open(next((geo.OUT / "layers").glob("%d_*_c.png" % k))).convert("RGB").resize((256, 256), Image.BOX), float) / 255)
    bark, wood, grain = layer(7), layer(8), layer(5)
    pal = lin(np.asarray(Image.open(geo.OUT / "palette.png"), float)[::-1] / 255)
    a, e = np.radians(-35), np.radians(48)
    light = np.array([-np.sin(a) * np.cos(e), np.sin(e), -np.cos(a) * np.cos(e)])

    def put(v, tris, mode, tex=tex):
        q = v["p"].astype(float) - eye
        cz = q @ f
        s = np.stack([W / 2 + q @ r / cz * scale, H / 2 - q @ u / cz * scale, cz], -1)[tris]
        keep = (s[..., 0].max(1) > 0) & (s[..., 0].min(1) < W) & (s[..., 1].max(1) > 0) & (s[..., 1].min(1) < H) & (s[..., 2].min(1) > 1)
        s, t = s[keep], tris[keep]
        if len(t):
            draw(s[..., 0], s[..., 1], s[..., 2], v["n"][t].astype(float) / 127, v["t"][t].astype(float), v["c"][t].astype(float) / 255, mode, tex, pal, depth, out, light)
    for path in sorted((geo.OUT / "mesh").glob("land_%s_*.bytes" % sid)) + sorted((geo.OUT / "mesh").glob("land_bridge_*.bytes")):
        v, t = load(path.stem)
        put(v, t[0], 0)
    for path in sorted((geo.OUT / "mesh").glob("plants_%s_*.bytes" % sid)):
        v, t = load(path.stem)
        put(v, t[0], 1)
        put(v, t[1], 2, bark)
    plain = np.ones((4, 4, 3)) * .5
    for kind, skin in (("wood", wood), ("stone", grain * (.98, .98, 1.02)), ("cloth", layer(9)), ("brass", plain * (1.1, 1, .8)), ("glow", plain * 2), ("crystal", plain * 2), ("log", bark), ("roof", plain)):
        for path in sorted((geo.OUT / "mesh").glob("%s_%s_*.bytes" % (kind, sid))) + sorted((geo.OUT / "mesh").glob("%s_bridge_*.bytes" % kind)):
            v, t = load(path.stem)
            if kind == "stone":                              # 石面在着色器里按世界坐标铺，这里挑最正对的那个面
                v, p, n = v.copy(), v["p"], np.abs(v["n"][:, :3].astype(float))
                flat, x = n[:, 1] > np.maximum(n[:, 0], n[:, 2]), n[:, 0] > n[:, 2]
                v["t"] = np.where(flat[:, None], p[:, [0, 2]], np.where(x[:, None], p[:, [2, 1]], p[:, [0, 1]])) / 2.1
            put(v, t[0], 2, skin)
    # 现有实物按灰模摆上，看比例
    for name in geo.names("VIS_%s_" % sid):
        rest = name[len("VIS_%s_" % sid):]
        if any(re.search(k, name) for k in themes.RETIRED) or rest.startswith(("Flora", "Cliff", "Buttress", "Geology", "GroundDetail", "Paving", "Life_Flora")) or rest in ("Leaf", "LeafLight", "LeafGold", "Blossom", "Forest", "Fern", "Lavender", "LilyWhite", "Flower", "Water", "Coral"):
            continue
        m = geo.load(name)
        g = np.zeros(len(m["v"]), geo.VERTEX)
        g["p"] = m["v"]
        nn = geo.normals(m["v"], m["t"])
        g["n"][:, :3], g["n"][:, 3], g["c"] = nn * 127, 127, (255, 0, 100, 0)
        put(g, m["t"], 0)
    c = np.clip(out, 0, 1)
    c = np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
    return (c * 255).astype(np.uint8)


if __name__ == "__main__":
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    wide = float(sys.argv[sys.argv.index("--wide") + 1]) if "--wide" in sys.argv else 1.0
    if "--wide" in sys.argv:
        args.remove(sys.argv[sys.argv.index("--wide") + 1])
    tiles = [shot(float(a.split(",")[0]), float(a.split(",")[1]), a.split(",")[2], wide) for a in args[1:]]
    cols = 2 if len(tiles) > 1 else 1
    while len(tiles) % cols:
        tiles.append(np.zeros_like(tiles[0]))
    Image.fromarray(np.vstack([np.hstack(tiles[i:i + cols]) for i in range(0, len(tiles), cols)])).save(args[0], quality=88)
