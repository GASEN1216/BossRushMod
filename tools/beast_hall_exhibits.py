"""百兽厅展品：把局内采来的原网格、原贴图拼成一只一份的网格加一张贴图（系统 Python，给 beast_hall_pack.py 用）。

采集：docs/design/beast-hall/live/exhibits.cs.txt（隔离副本里跑，写 ArtSource/BeastHall/exhibits/）。
单独看一只：python -X utf8 tools/beast_hall_exhibits.py fm_beekeeper 出图.png
"""
import json
import struct
import sys
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
SRC = ROOT / 'ArtSource/BeastHall/exhibits'
DENSITY = 190           # 展品放大到厅里以后每米最多几个像素：4K 下镜头一米约 134


def linear(c): c = np.asarray(c, float); return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, None); return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


@lru_cache(64)
def image(name):
    return np.asarray(Image.open(SRC / 'tex' / (name + '.png')).convert('RGB'))[::-1] if name else None     # 行序同贴图坐标：v 往上


def load(ident):
    raw = (SRC / (ident + '.bin')).read_bytes(); nv, ni = struct.unpack_from('<ii', raw); at = 8
    P = np.frombuffer(raw, '<f4', nv * 3, at).reshape(-1, 3); at += nv * 12
    N = np.frombuffer(raw, '<f4', nv * 3, at).reshape(-1, 3); at += nv * 12
    UV = np.frombuffer(raw, '<f4', nv * 2, at).reshape(-1, 2); at += nv * 8
    T = np.frombuffer(raw, '<i4', ni, at).reshape(-1, 3)
    # 局内是左手系，打包用原型的右手系：z 取反，三角形换向。
    flip = np.array([1, 1, -1], float)
    return (P[T] * flip)[:, ::-1], (N[T] * flip)[:, ::-1], UV[T].astype(float)[:, ::-1], json.loads((SRC / (ident + '.json')).read_text(encoding='utf-8'))


# ---------------- 定稿时对几只的调色（同 v3/js/beasts.js 的 RETOUCH，线性色） ----------------

def grey(c): return c @ [0.3, 0.59, 0.11]


def stormy(c, g):
    spark = np.minimum(c[..., 0], c[..., 1]) > 0.6
    out = (c * 0.38 + grey(c)[..., None] * 0.62) * 0.52 * [.37, .43, .75]     # 风暴室的环境光会把云身提成粉色，按实拍校过的比例压回灰
    return np.where(spark[..., None], c, out), np.where(spark, 1.0, g)


def sparrow(c, g):
    beak = (c[..., 0] > 0.3) & (c[..., 2] < c[..., 0] * 0.16); y = grey(c); k = (y / 0.14) ** 0.7
    return np.where(beak[..., None], c, (c * 0.55 + y[..., None] * 0.45) * k[..., None]), g


def firefly(c, g):
    tail = (c[..., 0] > 0.4) & (c[..., 2] < c[..., 0] * 0.16)
    return np.where(tail[..., None], c * [1.4, 1.25, 1], np.where(c[..., :1] < 0.4, c * 0.5, c)), np.where(tail, 1.0, g)


def lift(tone, below=0.06):
    rgb = linear([int(tone[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    def run(c, g):
        y = grey(c); dark = (y <= below) & (g <= 0.5)
        return np.where(dark[..., None], rgb * (0.62 + 0.75 * y / below)[..., None], c), g
    return run


RETOUCH = {'sz_lair_thundercloud': stormy, 'si_mist_sparrows': sparrow, 'si_stardust_swarm': firefly, 'sz_storm_spider': lift('#8a6a50'), 'sz_storm_hound': lift('#857a78')}


# ---------------- 拼贴图 ----------------

def fold(uv):
    """平铺的贴图：按三角形挪回一格里；跨格的整个收进来。"""
    base = np.floor(uv.min(1) + 1e-4); uv = uv - base[:, None]
    return uv / np.maximum(1.0, uv.max(axis=(1, 2)) - 1e-3)[:, None, None]


def build(ident, scale=1.42):
    """返回 三角形位置、法线、贴图坐标（拼好的那张）、底色图、发光图或 None。底色 sRGB uint8，行序 v 往上。"""
    P, N, UV, parts = load(ident); groups = {}
    for part in parts:
        a, b = part['from'] // 3, (part['from'] + part['count']) // 3
        key = (part['tex'], tuple(part['tint']), tuple(part['glow']), part['glowTex'])
        groups.setdefault(key, []).append((a, b, part.get('cull', 2)))
    cells, outP, outN = [], [], []
    for (tex, tint, glow, glow_tex), spans in groups.items():
        p, n, uv = [np.concatenate([a[s:e] for s, e, _ in spans]) for a in (P, N, UV)]
        both = np.concatenate([np.full(e - s, c == 0) for s, e, c in spans])
        if both.any(): p, n, uv = np.concatenate([p, p[both][:, ::-1]]), np.concatenate([n, -n[both][:, ::-1]]), np.concatenate([uv, uv[both][:, ::-1]])
        art = image(tex); uv = fold(uv) if art is not None else np.full_like(uv, .5)
        if art is None: art = np.full((4, 4, 3), 255, np.uint8)
        h, w = art.shape[:2]; lo, hi = uv.min((0, 1)), uv.max((0, 1))
        x0, y0 = max(0, int(lo[0] * w) - 2), max(0, int(lo[1] * h) - 2); x1, y1 = min(w, int(np.ceil(hi[0] * w)) + 2), min(h, int(np.ceil(hi[1] * h)) + 2)
        c = linear(art[y0:y1, x0:x1] / 255.) * linear(tint)
        shine = linear(np.clip(glow, 0, None)) if max(glow) > 0.03 else np.zeros(3); lamp = image(glow_tex)
        if lamp is not None and shine.any():
            lh, lw = lamp.shape[:2]; jj, ii = (np.arange(y0, y1) * lh // h)[:, None], (np.arange(x0, x1) * lw // w)[None]
            e = linear(lamp[jj, ii] / 255.) * shine
        else: e = np.broadcast_to(shine, c.shape) if glow_tex or shine.max() > .04 else np.zeros_like(c)
        g = np.clip(e.max(-1), 0, 1)
        if ident in RETOUCH:
            c, g2 = RETOUCH[ident](c, g); e = np.where((g2 > g)[..., None], c, e)
        # 像素密度：每米贴图多少个像素，太细的缩掉。
        area = np.linalg.norm(np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0]), axis=1).sum() / 2 * scale ** 2
        d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; texels = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]).sum() / 2 * w * h
        dense = np.sqrt(texels / max(area, 1e-6)); ch, cw = c.shape[:2]
        if max(w, h) <= 64: k = 8.0                                                    # 官方的色板小图：放大成色块，边上不串色
        else: k = float(np.clip(DENSITY / max(dense, 1e-3), 8 / min(cw, ch), 1.0))
        size = (max(4, round(cw * k)), max(4, round(ch * k)))
        def fit(a):
            if k == 1: return np.asarray(a, float)
            how = Image.NEAREST if k > 1 else Image.BOX
            return np.dstack([np.asarray(Image.fromarray(np.ascontiguousarray(a[..., i], np.float32)).resize(size, how)) for i in range(3)])
        cells.append({'c': fit(c), 'e': fit(e), 'uv': (uv * [w, h] - [x0, y0]) / [cw, ch], 'size': size}); outP.append(p); outN.append(n)
    # 装箱：高的先放，一层一层排；装不下就换大一号，最大 1024，还不行就整体缩。
    pad, shrink = 4, 1.0
    while True:
        done = None
        for side in (128, 256, 512, 1024):
            x = y = row = pad; spots, ok = {}, True
            for i in sorted(range(len(cells)), key=lambda i: -cells[i]['size'][1]):
                cw, ch = [max(4, int(v * shrink)) for v in cells[i]['size']]
                if x + cw + pad > side: x, y, row = pad, y + row + pad, 0
                if x + cw + pad > side or y + ch + pad > side: ok = False; break
                spots[i] = (x, y, cw, ch); x += cw + pad; row = max(row, ch)
            if ok: done = side; break
        if done: break
        shrink *= 0.85
    colour, light = np.zeros((done, done, 3)), np.zeros((done, done, 3)); uvs = []
    for i, cell in enumerate(cells):
        x, y, cw, ch = spots[i]
        for atlas, key in ((colour, 'c'), (light, 'e')):
            a = cell[key]
            if a.shape[:2] != (ch, cw): a = np.dstack([np.asarray(Image.fromarray(np.ascontiguousarray(a[..., k], np.float32)).resize((cw, ch), Image.BOX)) for k in range(3)])
            atlas[y - pad:y + ch + pad, x - pad:x + cw + pad] = np.pad(a, ((pad, pad), (pad, pad), (0, 0)), 'edge')
        uvs.append((cell['uv'] * [cw, ch] + [x, y]) / done)
    to8 = lambda a: np.clip(srgb(a) * 255 + .5, 0, 255).astype(np.uint8)
    return np.concatenate(outP), np.concatenate(outN), np.concatenate(uvs), to8(colour), to8(np.minimum(light, 1)) if light.max() > .05 else None


if __name__ == '__main__':
    p, n, uv, colour, light = build(sys.argv[1]); print(len(p), colour.shape, light is not None, p.min((0, 1)), p.max((0, 1)))
    Image.fromarray(np.concatenate([colour] + ([light] if light is not None else []), 1)[::-1]).save(sys.argv[2])
