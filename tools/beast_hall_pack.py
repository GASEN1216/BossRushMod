"""百兽厅：把 Blender 里组装好的场景打成游戏读的文件（系统 Python）。

  python -X utf8 tools/beast_hall_pack.py            网格、贴图、布局全出
  python -X utf8 tools/beast_hall_pack.py --layout   重写布局、碰撞、展品和可动件
  python -X utf8 tools/beast_hall_pack.py --paint <目录> Ground_02 …   只重出这几块的底色，写进那个目录

全出或 --layout 之后，再跑 docs/design/beast-hall/tools/settle.py fix 和 round_floats.py：火堆石头、大蛤、软泥会变回悬着的，泡沫浮球会变回 7 边。

读 ArtSource/BeastHall/export/{pack,bake,scene}，写 Assets/Bestiary/Hollow/*.brcm 和 Assets/Data/BeastHollow.json。
运行时由 Integration/BeastHollow/BeastHollowScenery.cs 读。坐标从原型的 (x, y, z) 换成 (x, y, -z)。
"""
import io
import json
import math
import os
import struct
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage
from scipy.interpolate import LinearNDInterpolator
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_pack as csp  # noqa: E402
import beast_hall_exhibits as models  # noqa: E402
import beast_hall_looks as looks  # noqa: E402
import beast_hall_fx as effects  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent
SRC, OUT = ROOT / 'ArtSource/BeastHall/export', ROOT / 'Assets/Bestiary/Hollow'
YAW, PITCH = math.radians(-18), math.radians(55)
TO_CAMERA = np.array([math.sin(YAW) * math.cos(PITCH), math.sin(PITCH), math.cos(YAW) * math.cos(PITCH)])
TO_SUN = np.array([-0.42, 0.82, 0.38]) / np.linalg.norm([-0.42, 0.82, 0.38])
MOST = 60000            # 一份网格最多这么多顶点，超了就从中间切开
SHADE = 0.6             # 天光遮蔽压多深


# ---------------- 网格 ----------------

def triangles(path):
    z = np.load(path)
    P, N, UV, D = z['P'].reshape(-1, 3, 3).astype(float), z['N'].reshape(-1, 3, 3).astype(float), z['UV'].reshape(-1, 3, 2), z['D']
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    size = np.linalg.norm(n, axis=1)
    keep = size > 1e-7
    P, N, UV, D, n = P[keep], N[keep], UV[keep], D[keep], n[keep] / size[keep][:, None]
    # 两面都画的：镜头固定，翻到朝镜头的那一面就够了。法线本来就竖直向上的草不动。
    turn = D & (n @ TO_CAMERA < 0)
    with_face = (np.einsum('ijk,ik->ij', N, n) > 0.3).all(1)
    P[turn], UV[turn], N[turn] = P[turn][:, ::-1], UV[turn][:, ::-1], N[turn][:, ::-1]
    N[turn & with_face] *= -1
    n[turn] *= -1
    # 既背着镜头又背着太阳的面永远用不上。
    seen = (n @ TO_CAMERA > -0.4) | (n @ TO_SUN > 0.0)
    return P[seen], N[seen], UV[seen]


def split(P, N, UV):
    """切到每份都装得进 16 位索引。"""
    flat = np.concatenate([np.round(P.reshape(-1, 3) / 5e-4), np.round(N.reshape(-1, 3) * 60), np.round(UV.reshape(-1, 2) * 8192)], 1).astype(np.int32)
    _, first, index = np.unique(flat, axis=0, return_index=True, return_inverse=True)
    if len(first) <= MOST: return [(P.reshape(-1, 3)[first], N.reshape(-1, 3)[first], UV.reshape(-1, 2)[first], index.reshape(-1, 3))]
    mid = P.mean(1); axis = int(np.ptp(mid[:, [0, 2]], axis=0).argmax()) * 2
    low = mid[:, axis] < np.median(mid[:, axis])
    return split(P[low], N[low], UV[low]) + split(P[~low], N[~low], UV[~low])


def mesh_bytes(v, n, uv, tri):
    """原型右手系换到游戏左手系：z 取反，三角形换向。"""
    v, n, tri = v * [1, 1, -1], n * [1, 1, -1], tri[:, ::-1]
    n = n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
    bits = 16 if len(v) <= 65535 else 32
    raw = b'BRMS' + struct.pack('<iiii', 1, len(v), tri.size, bits) + struct.pack('<6f', *v.min(0), *v.max(0))
    raw += v.astype('<f4').tobytes() + n.astype('<f4').tobytes() + np.clip(uv, 0, 1).astype('<f4').tobytes() + tri.astype('<u2' if bits == 16 else '<u4').tobytes()
    return csp.quantize_mesh(raw)


def blank():
    return csp.build_texture(Image.new('RGB', (4, 4)), 4)


def write_brcm(path, mesh, levels, size, fmt=1):
    """fmt：1 DXT1（底色），2 DXT5（金属度与光滑度），3 BC5（法线）。"""
    data = b''.join(levels)
    path.write_bytes(b'BRCM' + struct.pack('<i', 1) + mesh + struct.pack('<iiiii', size, size, len(levels), fmt, len(data)) + data)


def carrier():
    """只带贴图的文件也要有一个三角形。"""
    return mesh_bytes(np.eye(3), np.tile([0.0, 1.0, 0.0], (3, 1)), np.zeros((3, 2)), np.array([[0, 1, 2]]))


# ---------------- 贴图 ----------------

def fill(a):
    """没画到的黑边补上旁边的颜色，缩小看时不会渗黑。"""
    empty = a.max(2) == 0
    if not empty.any() or empty.all(): return a
    j, i = ndimage.distance_transform_edt(empty, return_distances=False, return_indices=True)
    return a[j, i]


# 退潮滩跨着四块地面：第几列（x 往大）、第几行（z 往大）。
SANDY = {'Ground_02': (0, 0), 'Ground_12': (1, 0), 'Ground_03': (0, 1), 'Ground_13': (1, 1)}


def calm_sand(name, color, dark=1.0, bright=0.8):
    """沙地上一块块灰黑斑拉平（2026-12-25：实机俯看像奶牛花纹）。沙纹、贝壳、碎石、水洼、别的地面不碰。

    四块地面拼成一张小图一起算，分开算接缝上会露一条直线。
    周围 2.7 米里偏亮那部分当作沙子本来的颜色。只动粗的一层（半米以上的色块）：比它暗的拉回去几成是 dark，比它亮的是 bright。
    石渣地比沙子红，按绿比红分得开；水面偏蓝，也不碰。
    """
    size, step, rim, n = 507, 455, 26, 964        # 一张贴图盖 31.2 米，格子是 28 米，四周各多画 1.6 米
    small = np.zeros((n, n, 3), np.float32)
    for other, (col, row) in SANDY.items():
        whole = color if other == name else fill(np.asarray(Image.open(SRC / 'bake' / (other + '_color.png')).convert('RGB')))
        part = np.asarray(Image.fromarray(whole).resize((size, size), Image.BOX), np.float32)
        y0, y1, x0, x1 = 0 if row else rim, size - rim if row else size, rim if col else 0, size if col else size - rim
        small[(1 - row) * step + y0:(1 - row) * step + y1, col * step + x0:col * step + x1] = part[y0:y1, x0:x1]
    edge = step + size; small[edge:] = small[edge - 1]; small[:, edge:] = small[:, edge - 1:edge]
    grey = np.float32([.299, .587, .114])
    rough = small.reshape(n // 4, 4, n // 4, 4, 3).mean((1, 3))
    grow = lambda a, to: np.asarray(Image.fromarray(a.astype(np.float32)).resize((to, to), Image.BICUBIC))
    level = lambda a, q: grow(ndimage.gaussian_filter(ndimage.percentile_filter(a, q, size=13), 2), n)
    here, tone = level(rough @ grey, 75), np.dstack([level(rough[..., c], 70) for c in range(3)])
    hue = np.dstack([ndimage.gaussian_filter(small[..., c], 1.5) for c in range(3)])
    is_sand = (np.clip((here - 138) / 16, 0, 1) * np.clip((tone[..., 0] - tone[..., 2] - 38) / 12, 0, 1)
               * np.clip((hue[..., 0] - hue[..., 2] - 6) / 10, 0, 1) * np.clip((hue[..., 1] / np.maximum(hue[..., 0], 1) - 0.815) / 0.03, 0, 1))
    weight = np.maximum(ndimage.gaussian_filter(is_sand, 2.2), 1e-3)
    low = np.dstack([ndimage.gaussian_filter(small[..., c] * is_sand, 2.2) for c in range(3)]) / weight[..., None]
    pull = np.where(low @ grey < here, dark, bright)[..., None] * is_sand[..., None]
    gain = np.clip(tone / np.maximum(low, 1), 0.6, 3.5) ** pull
    col, row = SANDY[name]; top, left = (1 - row) * step, col * step
    gain = np.dstack([grow(gain[top:top + size, left:left + size, c], len(color)) for c in range(3)])
    return np.clip(color * gain + .5, 0, 255).astype(np.uint8)


def halve(a): return (a[::2, ::2] + a[1::2, ::2] + a[::2, 1::2] + a[1::2, 1::2]) / 4


def blocks(a, kind):
    """逐级缩小并压块。a 是 0–1 的数据图，行序从上往下；每 4 行 4 列一块。"""
    levels, size = [], len(a)
    while True:
        px = np.clip(a[::-1] * 255 + 0.5, 0, 255).astype(np.uint8)
        if size < 4: px = np.pad(px, ((0, 4 - size), (0, 4 - size), (0, 0)), 'edge')
        f = io.BytesIO(); Image.fromarray(px).save(f, 'DDS', pixel_format=kind)
        raw = f.getvalue(); need = max(1, (size + 3) // 4) ** 2 * 16
        levels.append(raw[-need:]); assert len(raw) - need in (128, 148), (kind, size, len(raw))
        if size == 1: return levels
        a = halve(a); size //= 2
        if kind == 'BC5': a = upright(a)


def upright(a):
    """平均过的法线重新拉回单位长。"""
    v = a * 2 - 1; return v / np.maximum(np.linalg.norm(v, axis=2, keepdims=True), 1e-6) * 0.5 + 0.5


SKYLIGHT = 0.55         # 太阳全照为 1 时，天光算多少


def texture(name):
    """一块地景的四张图：本色（乘上天光遮蔽和细一级的受光）、自发光、半尺寸法线、半尺寸金属度与光滑度。

    厅里太阳方向固定，法线细到一个像素的那部分受光直接乘进本色，法线贴图只管一半尺寸看得见的起伏，省下一多半显存。
    """
    made, bake = [], SRC / 'bake'
    read = lambda key, mode='RGB': np.asarray(Image.open(bake / ('%s_%s.png' % (name, key))).convert(mode))
    color = fill(read('color'))
    if name in SANDY: color = calm_sand(name, color)
    c = color / 255.0
    c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    detail = name not in ('Deep', 'Back', 'Eyes')
    # 烘焙中途断过会少图。少一张不报错的话，这块地面会比隔壁亮一截，拼出一条直缝。
    lost = [key for key in ('sun', 'sky', 'nrm', 'msk') if detail and not (bake / ('%s_%s.png' % (name, key))).exists()]
    if lost: raise SystemExit('%s 缺烘焙图 %s，重烘：node docs/design/beast-hall/v3/tools/bake.cjs bake %s' % (name, lost, name))
    if detail:
        sun = read('sun', 'L').astype(np.float32) / 255 * 2 - 1
        rough = np.asarray(Image.fromarray(halve(sun)).resize(sun.shape, Image.BILINEAR))
        c = c * np.clip((SKYLIGHT + np.maximum(sun, 0)) / (SKYLIGHT + np.maximum(rough, 0)), 0.5, 1.7)[..., None]
    if detail: c = c * (1 - SHADE + SHADE * read('sky', 'L')[..., None] / 255.0)
    color = np.clip(np.where(c <= 0.0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - 0.055) * 255 + 0.5, 0, 255).astype(np.uint8)
    shade = None
    if name.startswith(('Ground_', 'Cliff_')):
        shade = cave_shade(name)
        if shade is not None:
            made.append((name + '_rim', 1024, np.asarray(Image.fromarray(color).resize((1024, 1024), Image.BOX))[::-1], 0))
            color = np.round(color * wide(shade, len(color))).astype(np.uint8)
    size = 1024 if name in ('Eyes', 'Ground_00', 'Ground_20', 'Ground_10') else 2048
    made.append((name, size, csp.build_texture(Image.fromarray(color), size), 1))
    if (bake / (name + '_glow.png')).exists():
        img = Image.fromarray(read('glow')).resize((1024, 1024), Image.LANCZOS)
        if shade is not None: img = Image.fromarray(np.round(np.asarray(img) * wide(shade, 1024)).astype(np.uint8))
        soft = img.resize((512, 512), Image.LANCZOS)
        loss = np.abs(np.asarray(soft.resize((1024, 1024), Image.BILINEAR), float) - np.asarray(img, float)).mean()
        size = 1024 if loss > 0.6 else 512
        made.append((name + '_glow', size, csp.build_texture(img, size), 1))
    if detail:
        nrm = read('nrm').astype(np.float32) / 255; nrm = np.where(nrm.max(2, keepdims=True) == 0, np.float32([.5, .5, 1]), nrm)
        nrm = upright(halve(nrm)); made.append((name + '_nrm', len(nrm), blocks(nrm, 'BC5'), 3))
        msk = halve(read('msk').astype(np.float32) / 255); pair = np.dstack([msk[..., 0], msk[..., 0] * 0, msk[..., 0] * 0, msk[..., 1]])
        made.append((name + '_msk', len(pair), blocks(pair, 'DXT5'), 2))
    return made


# ---------------- 布局 ----------------

def flip(v): return [round(float(v[0]), 3), round(float(v[1]), 3), round(-float(v[2]), 3)]


def moving(doc):
    """会动的件：支点、绕哪根轴、怎么动。"""
    rows = []
    for i, m in enumerate(doc['moving']):
        M = np.array(m['matrix']).reshape(4, 4).T
        parts = [u for u in doc['units'] if u['root'] == i and u['kind'] == 'moving']
        if not parts: continue
        axis = int(np.argmax(m['amp'])); a = M[:3, axis] / np.linalg.norm(M[:3, axis])
        row = {'root': i, 'at': M[:3, 3], 'axis': a, 'how': 'sway', 'amp': 4.0, 'speed': 0.9}
        if max(m['travel']) > 1: row.update(how='orbit', axis=np.array([0, 1, 0]), speed=12.0)
        elif max(m['amp']) > 3: row.update(how='spin', speed=109.0)
        elif i == len(doc['moving']) - 1: row.update(how='egg', amp=1.6, speed=0.94)
        elif m['amp'][axis] > 0.1: row.update(amp=math.degrees(m['amp'][axis]), speed=max(0.6, m['speed'][axis]))
        rows.append(row)
    centre = np.mean([r['at'] for r in rows if r['how'] == 'orbit'], 0)
    for r in rows:
        if r['how'] == 'orbit': r['at'] = centre
    return rows


def clear(layout):
    """光柱、极光、车头灯、培养舱、火：全部加色。颜色和浓淡写进一张小图。"""
    cells, P, UV, rows = 8, [], [], []
    art = np.zeros((256, 256, 3))
    for k, c in enumerate(layout['clear']):
        p = np.array(c['points'], float).reshape(-1, 3, 3); M = np.array(c['matrix']).reshape(4, 4).T
        uv = np.array(c['uv'], float).reshape(-1, 3, 2)
        w = p @ M[:3, :3].T + M[:3, 3]
        aurora = bool(c.get('shader')) and c['zone'] == 'TestArea37'
        if aurora:                                                  # 原型里是一张平板，朝向只有一种，局内就是一块灰雾：打上褶，朝向跟着变，才有一道道竖光
            u = uv[..., 0]
            w[..., 2] += 0.42 * np.sin(u * 13.0) + 0.2 * np.sin(u * 29.0 + 1.3)
            w[..., 1] += 0.22 * np.sin(u * 8.0 + 0.6) * (0.4 + 0.6 * uv[..., 1])
        smooth = {}                                                 # 共用的角取平均法线，边缘才淡得匀
        n = np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0])
        for t in range(len(w)):
            for q in range(3): smooth.setdefault(tuple(np.round(w[t, q], 2)), []).append(n[t])
        e = np.array([[abs(np.sum(smooth[tuple(np.round(w[t, q], 2))], 0) @ TO_CAMERA) / max(1e-9, np.linalg.norm(np.sum(smooth[tuple(np.round(w[t, q], 2))], 0))) for q in range(3)] for t in range(len(w))])
        if aurora: e = e * (np.clip(uv[..., 0] / 0.22, 0, 1) * np.clip((1 - uv[..., 0]) / 0.22, 0, 1)) ** 0.8      # 两侧收没，不留竖边
        fire = bool(c.get('glow')) and not c.get('shader')
        x, y = np.meshgrid((np.arange(32) + 0.5) / 32, (np.arange(32) + 0.5) / 32)
        step = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
        color = np.array(c['color'], float)
        if fire: level, color = (0.35 + 0.65 * x ** 1.5) * (1 - 0.75 * y), np.minimum(color, 1.0)
        elif c.get('shader') and c['zone'] == 'LastShift': level, color = 0.4 * x ** 1.3 * y ** 1.7, np.array([0.96, 0.72, 0.41])      # 车头灯：近处亮，越远越淡
        elif aurora:                                                # 下沿亮绿，往上转紫淡掉
            level = 0.9 * x ** 1.6 * step(0, 0.16, y) * (1 - step(0.3, 1.0, y))
            color = np.array([0.16, 0.95, 0.6]) * (1 - y[..., None]) + np.array([0.5, 0.3, 1.0]) * y[..., None]
        elif c.get('shader'): level = np.sqrt(c['alpha']) * x ** 2.2 * step(0, 0.22, y) * (1 - step(0.45, 1.0, y)); level = level * (1.6 if k == 0 else 1.0)
        else: level = c['alpha'] * (0.25 + 0.5 * (1 - x) ** 2)        # 玻璃边上亮，中间透
        cx, cy = k % cells, k // cells
        art[cy * 32:cy * 32 + 32, cx * 32:cx * 32 + 32] = level[..., None] * color
        at = M[:3, 3] if fire else np.zeros(3)
        P.append(w - at); UV.append(np.stack([(cx + 0.03 + 0.94 * e) / cells, (cy + 0.03 + 0.94 * uv[..., 1]) / cells], 2))
        rows.append({'n': len(w), 'fire': fire, 'at': at})
    art = np.clip(art, 0, 1); art = np.where(art <= 0.0031308, art * 12.92, 1.055 * art ** (1 / 2.4) - 0.055)
    img = Image.fromarray((art[::-1] * 255 + 0.5).astype(np.uint8))
    return np.concatenate(P), np.concatenate(UV), rows, img


def parted(name, pieces, levels, size):
    """几份各自会动的网格装进一个文件，按三角形先后切开。"""
    P = np.concatenate([p for p, _, _ in pieces]); N = np.concatenate([n for _, n, _ in pieces]); UV = np.concatenate([u for _, _, u in pieces])
    # 各份之间不共用顶点。
    tag = np.repeat(np.arange(len(pieces)), [len(p) * 3 for p, _, _ in pieces])
    flat = np.concatenate([tag[:, None], np.round(P.reshape(-1, 3) / 5e-4), np.round(N.reshape(-1, 3) * 60), np.round(UV.reshape(-1, 2) * 8192)], 1).astype(np.int32)
    _, first, index = np.unique(flat, axis=0, return_index=True, return_inverse=True)
    write_brcm(OUT / (name + '.brcm'), mesh_bytes(P.reshape(-1, 3)[first], N.reshape(-1, 3)[first], UV.reshape(-1, 2)[first], index.reshape(-1, 3)), levels, size)
    return np.cumsum([0] + [len(p) for p, _, _ in pieces]).tolist()


def thin(p, n, cell=0.025):
    """并点减面：同一个小格里的点并成一个，塌掉的和重复的面不要。黑影只看轮廓，2.5 厘米在屏幕上不到两像素。"""
    q = np.round(p.reshape(-1, 3) / cell).astype(np.int64); q -= q.min(0)
    _, at = np.unique((q[:, 0] << 42) | (q[:, 1] << 21) | q[:, 2], return_inverse=True); at = at.reshape(-1); count = np.bincount(at)
    centre = np.stack([np.bincount(at, p.reshape(-1, 3)[:, k]) for k in range(3)], 1) / count[:, None]
    t = at.reshape(-1, 3); keep = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2]); t, n = t[keep], n[keep]
    turned = np.take_along_axis(t, (t.argmin(1)[:, None] + np.arange(3)) % 3, 1)
    _, first = np.unique(turned, axis=0, return_index=True)
    return centre[t[first]], n[first]


def shadow_display(job):
    """还没认识的那一只：和认识了的用同一份采集，轮廓才对得上。"""
    ident, resting = job
    p, normals = models.build(ident)[:2]; forms = []
    for matrix in resting:
        m = np.asarray(matrix).reshape(4, 4).T
        points = p.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]; normal = normals.reshape(-1, 3) @ np.linalg.inv(m[:3, :3])
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
        points, normal = thin(points.reshape(-1, 3, 3), normal.reshape(-1, 3, 3))
        # 官方俯视厅里的视向固定。沿法线角度采样边光曲线，轮廓可读且不泄露已知配色。
        edge = 1 - np.clip(normal @ TO_CAMERA, 0, 1)
        forms.append((points, normal, np.dstack([edge, np.full(edge.shape, .5)])))
    parted('Shadow_' + ident, forms, blank(), 4)
    return sum(len(f[0]) for f in forms)


def pack_exhibits(resting):
    catalog = json.loads((ROOT / 'Assets/Data/Bestiary.json').read_text(encoding='utf-8'))
    if set(resting) != {f['id'] for f in catalog['families']}: raise ValueError('百兽定格布局与图鉴不符')
    with ProcessPoolExecutor(4) as pool: print('黑影三角形', sum(pool.map(shadow_display, resting.items(), chunksize=4)))


def known_display(job):
    """认识了的展品：原网格、原贴图。网格相对脚下支点，运行时可以转头、跳跃和呼吸。"""
    ident, style, resting = job
    p, normals, uv, colour, light = models.build(ident)
    p, normals = p.reshape(-1, 3), normals.reshape(-1, 3)
    if 'spark' in style:
        # 风痕正中那道电光：借贴图里新添的一格亮色。
        spark = np.asarray(style['spark']).reshape(-1, 3)
        face = np.cross(spark[1::3] - spark[::3], spark[2::3] - spark[::3]); face /= np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-10)
        side = len(colour); tile = lambda a, v: np.concatenate([a, np.full((side, side, 3), v, np.uint8)], 1)
        colour, light = tile(colour, [255, 238, 147]), tile(light if light is not None else np.zeros_like(colour), [255, 238, 147])
        colour, light = [np.concatenate([a, np.zeros_like(a)], 0) for a in (colour, light)]
        p, normals = np.vstack((p, spark)), np.vstack((normals, np.repeat(face, 3, axis=0)))
        uv = np.concatenate([uv * 0.5, np.tile([0.75, 0.25], (len(spark) // 3, 3, 1))])
    matrix = np.asarray(resting).reshape(-1, 4, 4).transpose(0, 2, 1); pivot = matrix[0, :3, 3]
    parts = []
    for m in matrix:
        points = p @ m[:3, :3].T + (m[:3, 3] - pivot); normal = normals @ np.linalg.inv(m[:3, :3])
        normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
        parts.append((points.reshape(-1, 3, 3), normal.reshape(-1, 3, 3), uv))
    pack = lambda a: (csp.build_texture(Image.fromarray(a[::-1]), len(a)), len(a))      # 拼图的行序是 v 往上，存盘按图片从上往下
    parted('Known_' + ident, parts, *pack(colour))
    if light is not None: write_brcm(OUT / ('Known_%s_glow.brcm' % ident), carrier(), *pack(light))
    return ident, [*flip(pivot), style['motion'], round(style['phase'], 5), style['hover'], light is not None], len(p) // 3 * len(matrix)


def known_displays(layout):
    jobs = [(k, layout['exhibits'][k], layout['resting'][k]) for k in layout['resting']]
    with ProcessPoolExecutor(4) as pool: rows = list(pool.map(known_display, jobs, chunksize=4))
    print('展品三角形', sum(r[2] for r in rows), '最多', max((r[2], r[0]) for r in rows))
    record = looks.read(looks.CAPTURED)
    if set(record) != set(layout['resting']): raise SystemExit('采集清单和布局不符：%s' % sorted(set(record) ^ set(layout['resting'])))
    looks.write(looks.RECORD, record)                                   # 厅里照的是哪一版样子，tests/BeastHollowGuard.py 拿它和图鉴比
    return {k: row for k, row, _ in rows}


def cave_edge(points):
    d = np.abs(points[:, [0, 2]] + [0, 10]) - [30.5, 74]
    d[(points[:, 2] > 0) & (d[:, 1] > 0), 1] *= 1.5
    return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(axis=1), 0)


def cave_gain(xz):
    """外圈岩壁越往外越暗，最后沉进洞色。xz 是原型坐标。"""
    smooth = lambda t: (lambda t: t * t * (3. - 2. * t))(np.clip(t, 0., 1.))
    edge = cave_edge(np.column_stack((xz[:, 0], np.zeros(len(xz)), xz[:, 1])))
    fade = np.maximum(.74 * smooth((edge - 2.5) / 12.5), smooth((edge - 13) / 4.5))
    # 西壁背阳。运行时不让高崖在自己身上投出阶梯影，改用一段连续的山阴，压到还认得出岩层为止（乘在显示值上，0.76 约等于少一半光）。
    west = -xz[:, 0] - 30.5
    end = np.abs(xz[:, 1] + 10) - 74
    west_shade = smooth((west + 3) / 4.3) * smooth((west - end + 3) / 6)
    others = smooth((edge + 3) / 4) * (1 - smooth((edge - 4) / 4))
    return (1 - fade) * (1 - .24 * west_shade) * (1 - .18 * others * (1 - west_shade))


def outside(uv):
    """贴图坐标被夹在投影边上的三角形：自己那张图里没有它，只能取边上的像素。"""
    return ((uv <= .0012) | (uv >= .9988)).any((1, 2))


def cave_shade(name, size=512):
    """每个像素落在哪块岩壁上，就按那里离洞口多远取明暗；整块都在厅里就不用。行序同 PNG。"""
    p, _, uv = triangles(SRC / 'pack' / (name + '.-1.npz'))
    if not (cave_edge(p.mean(1)) > -3.0).any(): return None
    keep = ~outside(uv); p, uv = p[keep], uv[keep]
    view = np.array([[1, 1, 0], [0, 1, -1]][int(name[-1]) > 3], float) if name.startswith('Cliff_') else np.array(TO_CAMERA)
    order = np.argsort((p.mean(1) @ view)); p, uv = p[order], uv[order]      # 近镜头的后画，盖住后面的
    canvas = Image.new('I', (size, size), -1); pen = ImageDraw.Draw(canvas)
    for k, t in enumerate(uv * size): pen.polygon([tuple(q) for q in t], fill=k)
    hit = np.asarray(canvas); y, x = np.nonzero(hit >= 0); k = hit[y, x]
    a, b = uv[k, 1] - uv[k, 0], uv[k, 2] - uv[k, 0]; q = np.stack([(x + .5) / size, (y + .5) / size], 1) - uv[k, 0]
    cross = lambda a, b: a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
    det = cross(a, b); det[np.abs(det) < 1e-12] = 1e-12
    u = np.clip(cross(q, b) / det, 0, 1); v = np.clip(cross(a, q) / det, 0, 1 - u)
    flat = p[:, :, [0, 2]]
    shade = np.zeros((size, size)); shade[y, x] = cave_gain((1 - u - v)[:, None] * flat[k, 0] + u[:, None] * flat[k, 1] + v[:, None] * flat[k, 2])
    j, i = ndimage.distance_transform_edt(hit < 0, return_distances=False, return_indices=True)
    return shade[j, i][::-1].astype(np.float32)


def wide(shade, size):
    return np.asarray(Image.fromarray(shade.copy()).resize((size, size), Image.BILINEAR))[..., None]


def tail_of(chunk):
    """网格后面那一段贴图数据，原样接回去。"""
    data = (OUT / (chunk + '.brcm')).read_bytes()
    v, i, bits = struct.unpack_from('<iii', data, 8)
    return data[44 + 14 * v + i * (bits // 8) + (2 if bits == 16 and i % 2 else 0):]


def pack_cave_rim(chunks, sources):
    """外崖超出自己那张投影图的部分按厅内坐标展开，并成一张。它们都在渐暗深处，粗一点看不出来。"""
    pieces, charts, surfaces, cliffs = [], [], [], []
    for row in chunks:
        name = row['files'][0]
        if not name.startswith(('Ground_', 'Cliff_')): continue
        p, n, uv = triangles(SRC / 'pack' / (name + '.-1.npz'))
        if name + '_rim' not in sources or not outside(uv).any(): continue
        charts.append(sources[name + '_rim'])
        for fn, (verts, norms, tex, idx) in zip(row['files'], split(p, n, uv)):
            pick = outside(tex[idx]) & (cave_edge(verts[idx].mean(1)) > -3.0)
            if not pick.any(): continue
            tail = tail_of(fn)
            keep = idx[~pick] if not pick.all() else np.zeros((1, 3), dtype=int)
            (OUT / (fn + '.brcm')).write_bytes(b'BRCM' + struct.pack('<i', 1) + mesh_bytes(verts, norms, tex, keep) + tail)
            tri = idx[pick]
            pieces.append((verts[tri], norms[tri], tex[tri]))
            surfaces.extend([len(charts) - 1] * len(tri))
            cliffs.extend([name.startswith('Cliff_')] * len(tri))
    p, n, uv = [np.concatenate(a) for a in zip(*pieces)]
    region = np.asarray(surfaces)
    origin = p.min((0, 1))[[0, 2]] - .2
    size = p.max((0, 1))[[0, 2]] - origin + .2
    uv_rim = (p[:, :, [0, 2]] - origin) / size
    tri = p[:, :, [0, 2]]
    tree = cKDTree(tri.mean(1))
    resolution = 2048
    atlas = np.zeros((resolution, resolution, 3), np.uint8)
    for y in range(0, resolution, 32):
        xz = np.stack(np.meshgrid(np.arange(resolution) + .5, np.arange(y, y + 32) + .5), -1).reshape(-1, 2)
        xz = origin + xz * size / resolution
        indices = tree.query(xz)[1]
        corners = tri[indices]
        a, b, q = corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0], xz - corners[:, 0]
        cross = lambda a, b: a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
        det = cross(a, b); det[np.abs(det) < 1e-9] = 1
        u = np.clip(cross(q, b) / det, 0, 1); v = np.clip(cross(a, q) / det, 0, 1-u)
        sample = (1-u-v)[:, None]*uv[indices, 0] + u[:, None]*uv[indices, 1] + v[:, None]*uv[indices, 2]
        colors = np.zeros((len(xz), 3))
        for k in np.unique(region[indices]):
            select = region[indices] == k
            image = charts[k]
            pixel = np.clip(sample[select] * [image.shape[1], image.shape[0]], [0, 0], [image.shape[1]-1, image.shape[0]-1]).astype(int)
            colors[select] = image[pixel[:, 1], pixel[:, 0]]
        gain = cave_gain(xz)
        atlas[y:y+32] = np.round(colors * gain[:, None]).reshape(32, resolution, 3)
    image = Image.fromarray(atlas[::-1])
    cliffs = np.asarray(cliffs)
    parted('Cliff_Rim', [(p[cliffs], n[cliffs], uv_rim[cliffs])], csp.build_texture(image, resolution), resolution)
    parted('Ground_Rim', [(p[~cliffs], n[~cliffs], uv_rim[~cliffs])], blank(), 4)


def pack_grove(doc, layout, wing_texture):
    """按导出的实例归还菌盖和菌柄的原三角。每片面只属于静态翼骨或一朵蘑菇。"""
    source = np.memmap(SRC / 'scene/units.bin', dtype='<f4', mode='r')
    centres, owners, spots = [], [], {}
    for unit_id in layout['groveUnits']:
        unit = doc['units'][unit_id]
        start = unit['at'] // 4
        vertices = source[start:start + unit['corners'] * 3].reshape(-1, 3, 3)
        mid = vertices.mean(axis=1)
        for matrix in unit['mats']:
            transform = np.array(matrix).reshape(4, 4).T
            point = tuple(transform[:3, 3])
            owner = spots.setdefault(point, len(spots))
            centres.append(mid @ transform[:3, :3].T + point)
            owners.extend([owner] * len(mid))
    p, n, uv = triangles(SRC / 'pack/Wing.-1.npz')
    distance, index = cKDTree(np.concatenate(centres)).query(p.mean(axis=1))
    labels = np.where(distance < 0.002, np.asarray(owners)[index], -1)
    static = labels < 0
    files = []
    for k, piece in enumerate(split(p[static], n[static], uv[static])):
        name = 'Wing' if k == 0 else 'Wing_' + str(k)
        write_brcm(OUT / (name + '.brcm'), mesh_bytes(*piece), *(wing_texture if k == 0 else (blank(), 4)))
        files.append(name)
    parts = []
    for point, owner in spots.items():
        m = labels == owner
        if m.sum() < 100: raise ValueError('缺少菌盖或菌柄 ' + str(point))
        parts.append((p[m] - point, n[m], uv[m]))
    cut = parted('Grove', parts, blank(), 4)
    return files, [[*flip(point), cut[i], cut[i + 1]] for point, i in spots.items()]


def layout_files(textures, doc, layout):
    out = {}
    parts, rows = [], moving(doc)
    for r in rows:
        P, N, UV = triangles(SRC / 'pack' / ('Moving.%d.npz' % r['root'])); parts.append((P - r['at'], N, UV))
    cut = parted('Moving', parts, *textures['Moving'])
    out['moving'] = [{'from': cut[i], 'to': cut[i + 1], 'at': flip(r['at']), 'axis': flip(r['axis']), 'how': r['how'], 'amp': round(r['amp'], 2), 'speed': round(r['speed'], 2)} for i, r in enumerate(rows)]
    # 眼睛：四种睁法各一份。
    P, N, UV = triangles(SRC / 'pack' / 'Eyes.-1.npz'); faces = [(P + TO_CAMERA * 0.01, N, UV + [0.25 * k, 0]) for k in range(4)]
    out['eyes'] = parted('Eyes', faces, *textures['Eyes'])
    P, UV, rows, img = clear(layout)
    parts, at = [], 0
    for r in rows:
        up = np.tile(np.array([0.0, 1.0, 0.0]), (r['n'], 3, 1)); parts.append((P[at:at + r['n']], up, UV[at:at + r['n']])); at += r['n']
    cut = parted('Light', parts, csp.build_texture(img, 256), 256)
    out['lights'] = [{'from': cut[i], 'to': cut[i + 1], 'at': flip(r['at']), 'fire': r['fire']} for i, r in enumerate(rows)]
    c = np.load(SRC / 'scene/collision.npz')
    box = c['wall_box'].reshape(-1, 3)                          # 三个点一个盒子，游戏里按点的顺序读，不看三角形
    out['walls'] = len(box) // 3                                 # 游戏里拿它核对 Solid_boxes 是不是同一版，对不上就不开厅
    for name, v, t in (('ground', c['ground_v'], c['ground_t']), ('wall', c['sheet_v'], c['wall_t']), ('boxes', box, np.arange(len(box)).reshape(-1, 3))):
        write_brcm(OUT / ('Solid_%s.brcm' % name), mesh_bytes(v.astype(float), np.tile([0.0, 1.0, 0.0], (len(v), 1)), np.zeros((len(v), 2)), t), blank(), 4)
    out['spawn'] = [flip([layout[k]['x'], 0, layout[k]['z']]) for k in ('spawn', 'guide')]
    height = LinearNDInterpolator(c['ground_v'][:, [0, 2]], c['ground_v'][:, 1])
    # 站在石台、桥面、骨头上的百兽，脚下的地面碰撞比它低，最后一个数是要垫的高度。
    out['beasts'] = [[b['id']] + flip([b['x'], b['y'], b['z']]) + [round(math.degrees(b['yaw']), 1), round(max(0.0, float(b['y'] - height(b['x'], b['z']))), 2)] for b in layout['beasts']]
    pack_exhibits(layout['resting'])
    out['silhouettes'] = True
    out['displays'] = known_displays(layout)
    stone = next(u for u in doc['units'] if u['zone'] == 'SkyIsland' and u['name'].endswith('stone_platform'))['mats'][0]
    out['mirror'] = flip([stone[12], float(height(stone[12], stone[14])), stone[14]])
    out['nostrils'] = [flip(n) for n in layout['nostrils']]
    out['gems'] = [[round(v, 3) for v in flip(m[12:15]) + flip(m[0:3]) + flip(m[4:7]) + flip(m[8:11])] for m in layout['gems']]
    out['lamps'] = [flip(l['at']) + [round(v, 3) for v in l['color']] + [l['power'], l['reach']] for l in layout['lamps']]
    out['motes'] = [flip([m['at'][0] + m['box'][0] / 2, m['at'][1] + m['box'][1] / 2, m['at'][2] + m['box'][2] / 2]) + m['box'] + flip(m['speed']) + m['color'] + [m['size'], m['count'], int(m['streak']), int(m['glow'])] for m in layout['motes']]
    # 会动的水光和云层；岚使站哪；雷劈在雷暴区哪几处。
    waves = np.repeat(effects.caustics()[..., None], 3, 2)
    parts, out['pools'] = effects.water(layout['pools'], height)
    out['water'] = parted('Water', parts, csp.build_texture(Image.fromarray((waves * 255).astype(np.uint8)[::-1]), 1024), 1024)
    light, thick = effects.cloud()
    write_brcm(OUT / 'Cloud.brcm', carrier(), blocks(np.dstack([light, light, light, thick]), 'DXT5'), 1024, 2)
    out['storm'] = [[k, *flip([x, float(height(x, z)), z]), round(math.degrees(yaw), 1), up] for k, (x, z, yaw, up) in layout['storm'].items()]
    out['strikes'] = [flip([m[12], float(height(m[12], m[14])) + 1.1, m[14]]) for u in doc['units'] if u['zone'] == 'StormZone' and u['name'].split('/')[-1] in ('crystal_cluster', 'glow_crystal', 'deadTree', 'rune_stone', 'cableSpool') for m in u['mats']][:12]
    out['arcs'] = [flip(a[:3]) + flip(a[3:6]) + a[6:] for a in layout['arcs']]
    out['bays'] = [b['id'] for b in layout['bays']]      # 前九盏灯照这个顺序各管一处
    # 按 M 的地图：底图边长与中心（厅内坐标，tools/beast_hall_map.py 出），九处群系的标签放在各处百兽的正中。
    frame = json.loads((SRC.parent / 'map/hall_map.json').read_text(encoding='utf-8'))
    out['map'] = [frame['size'], *frame['centre'], *frame['rect']]     # 边长、中心 x z、外框 x0 x1 z0 z1
    out['zones'] = []
    for bay in layout['bays']:
        at = [flip([b['x'], 0, b['z']]) for b in layout['beasts'] if b['biome'] == bay['id']]
        if at: out['zones'].append([bay['id'], round(sum(p[0] for p in at) / len(at), 2), round(sum(p[2] for p in at) / len(at), 2)])
    return out


def repaint(names, folder):
    """只重出这几块的底色，网格原样。写进 folder，看过再拷回去。"""
    for name in names:
        old = (OUT / (name + '.brcm')).read_bytes()
        _, size, levels, fmt = next(row for row in texture(name) if row[0] == name)
        data = b''.join(levels)
        fresh = old[:len(old) - len(tail_of(name))] + struct.pack('<iiiii', size, size, len(levels), fmt, len(data)) + data
        (folder / (name + '.brcm')).write_bytes(fresh)
        print(name, '和现有的一样' if fresh == old else '底色变了', len(old) == len(fresh))


def main():
    if '--paint' in sys.argv:
        at = sys.argv.index('--paint')
        return repaint(sys.argv[at + 2:], Path(sys.argv[at + 1]))
    OUT.mkdir(parents=True, exist_ok=True)
    only = '--layout' in sys.argv
    names = sorted({p.name.split('.')[0] for p in (SRC / 'pack').glob('*.npz')})
    with ProcessPoolExecutor(int(os.environ.get('BEAST_HALL_WORKERS', 3))) as pool: made = {n: (l, s, f) for rows in pool.map(texture, ['Moving', 'Eyes', 'Wing'] if only else names) for n, s, l, f in rows}
    textures = {k: v[:2] for k, v in made.items()}
    old = json.loads((ROOT / 'Assets/Data/BeastHollow.json').read_text(encoding='utf-8')) if only else {}
    chunks, stats = old.get('chunks', []), {'triangles': 0, 'vertices': 0}
    if not only:
        for p in OUT.glob('*.brcm'): p.unlink()
        for n in names:
            if n in ('Moving', 'Eyes', 'Wing'): continue
            tri = triangles(SRC / 'pack' / (n + '.-1.npz')); pieces = split(*tri); files = []
            for k, piece in enumerate(pieces):
                name = n if k == 0 else '%s_%d' % (n, k)
                write_brcm(OUT / (name + '.brcm'), mesh_bytes(*piece), *(textures[n] if k == 0 else (blank(), 4))); files.append(name)
                stats['triangles'] += len(piece[3]); stats['vertices'] += len(piece[0])
            chunks.append({'files': files, 'glow': n + '_glow' if n + '_glow' in made else None, 'detail': n + '_nrm' in made})
        for n in made:
            if n.endswith(('_glow', '_nrm', '_msk')): write_brcm(OUT / (n + '.brcm'), carrier(), *made[n])
    units = json.loads((SRC / 'scene/units.json').read_text(encoding='utf-8'))
    layout = json.loads((SRC / 'scene/layout.json').read_text(encoding='utf-8'))
    wing, grove = pack_grove(units, layout, textures['Wing'])
    chunks = [row for row in chunks if row['files'][0] != 'Wing']
    chunks.append({'files': wing, 'glow': 'Wing_glow', 'detail': True})
    chunks = [r for r in chunks if r['files'][0] != 'Cliff_Rim']
    if not only: pack_cave_rim(chunks, {k: v[0] for k, v in made.items() if k.endswith('_rim')})
    chunks.append({'files': ['Cliff_Rim', 'Ground_Rim'], 'glow': None})
    data = {'chunks': chunks, 'grove': grove, 'movingGlow': 'Moving_glow' if (OUT / 'Moving_glow.brcm').exists() else None, 'movingDetail': (OUT / 'Moving_nrm.brcm').exists(), **layout_files(textures, units, layout)}
    body = ',\n'.join('  %s: %s' % (json.dumps(k), ('[\n    ' + ',\n    '.join(json.dumps(r, separators=(',', ':')) for r in v) + '\n  ]') if isinstance(v, list) and v and isinstance(v[0], (list, dict)) else json.dumps(v, separators=(',', ':'))) for k, v in data.items())
    (ROOT / 'Assets/Data/BeastHollow.json').write_text('{\n' + body + '\n}\n', encoding='utf-8', newline='\n')
    files = list(OUT.rglob('*.brcm'))
    print('BEAST_HALL_PACK_OK', json.dumps({'files': len(files), 'mb': round(sum(f.stat().st_size for f in files) / 1e6, 1), **stats}))


if __name__ == '__main__': main()
