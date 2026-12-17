"""百兽厅：把 Blender 里组装好的场景打成游戏读的文件（系统 Python）。

  python -X utf8 tools/beast_hall_pack.py            网格、贴图、布局全出
  python -X utf8 tools/beast_hall_pack.py --layout   重写布局、碰撞、展品和可动件

读 ArtSource/BeastHall/export/{pack,bake,scene}，写 Assets/Bestiary/Hollow/*.brcm 和 Assets/Data/BeastHollow.json。
运行时由 Integration/BeastHollow/BeastHollowScenery.cs 读。坐标从原型的 (x, y, z) 换成 (x, y, -z)。
"""
import json
import math
import struct
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.interpolate import LinearNDInterpolator
from scipy.spatial import cKDTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_pack as csp  # noqa: E402
from bestiary_body_pack import write_brcm  # noqa: E402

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


# ---------------- 贴图 ----------------

def fill(a):
    """没画到的黑边补上旁边的颜色，缩小看时不会渗黑。"""
    empty = a.max(2) == 0
    if not empty.any() or empty.all(): return a
    j, i = ndimage.distance_transform_edt(empty, return_distances=False, return_indices=True)
    return a[j, i]


def texture(name):
    """一张图：本色乘上天光遮蔽。有自发光的另出一张。"""
    made = []
    color = fill(np.asarray(Image.open(SRC / 'bake' / (name + '_color.png')).convert('RGB')))
    sky = SRC / 'bake' / (name + '_sky.png')
    if sky.exists():
        c = color / 255.0
        c = np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
        c *= 1 - SHADE + SHADE * np.asarray(Image.open(sky).convert('L'))[..., None] / 255.0
        color = np.clip(np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055) * 255 + 0.5, 0, 255).astype(np.uint8)
    size = 1024 if name in ('Eyes', 'Ground_00', 'Ground_20', 'Ground_10') else 2048
    made.append((name, size, csp.build_texture(Image.fromarray(color), size)))
    glow = SRC / 'bake' / (name + '_glow.png')
    if glow.exists():
        img = Image.open(glow).convert('RGB').resize((1024, 1024), Image.LANCZOS)
        soft = img.resize((512, 512), Image.LANCZOS)
        loss = np.abs(np.asarray(soft.resize((1024, 1024), Image.BILINEAR), float) - np.asarray(img, float)).mean()
        size = 1024 if loss > 0.6 else 512
        made.append((name + '_glow', size, csp.build_texture(img, size)))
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
        smooth = {}                                                 # 共用的角取平均法线，边缘才淡得匀
        n = np.cross(w[:, 1] - w[:, 0], w[:, 2] - w[:, 0])
        for t in range(len(w)):
            for q in range(3): smooth.setdefault(tuple(np.round(w[t, q], 2)), []).append(n[t])
        e = np.array([[abs(np.sum(smooth[tuple(np.round(w[t, q], 2))], 0) @ TO_CAMERA) / max(1e-9, np.linalg.norm(np.sum(smooth[tuple(np.round(w[t, q], 2))], 0))) for q in range(3)] for t in range(len(w))])
        fire = bool(c.get('glow')) and not c.get('shader')
        x, y = np.meshgrid((np.arange(32) + 0.5) / 32, (np.arange(32) + 0.5) / 32)
        step = lambda a, b, v: (lambda t: t * t * (3 - 2 * t))(np.clip((v - a) / (b - a), 0, 1))
        color = np.array(c['color'], float)
        if fire: level, color = (0.35 + 0.65 * x ** 1.5) * (1 - 0.75 * y), np.minimum(color, 1.0)
        elif c.get('shader'): level = np.sqrt(c['alpha']) * x ** 2.2 * step(0, 0.22, y) * (1 - step(0.45, 1.0, y)); level = level * (1.6 if k in (0, 10) else 1.0)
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


def pack_exhibits(resting):
    """只在厅内使用的定格轮廓，每种独立读取。认识后的长虫沿用定稿的四节摆放。"""
    data = ROOT / 'docs/design/beast-hall/v3/data'
    catalog = json.loads((data / 'beasts.json').read_text(encoding='utf-8'))
    if set(resting) != {b['id'] for b in catalog}: raise ValueError('百兽定格布局与图鉴不符')
    with (data / 'beasts.bin').open('rb') as stream:
        for row in catalog:
            name, count = row['id'], row['n']
            stream.seek(row['at'])
            positions = np.frombuffer(stream.read(count * 6), '<u2').reshape(-1, 3) / 65535 * row['size'] + row['lo']
            normals = np.frombuffer(stream.read(count * 3), 'i1').reshape(-1, 3) / 127
            forms = []
            for matrix in resting[name]:
                transform = np.asarray(matrix).reshape(4, 4).T
                points = positions @ transform[:3, :3].T + transform[:3, 3]
                normal = normals @ np.linalg.inv(transform[:3, :3])
                normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
                # 官方俯视厅里的视向固定。沿法线角度采样边光曲线，轮廓可读且不泄露已知配色。
                edge = 1 - np.clip(normal @ TO_CAMERA, 0, 1)
                uv = np.column_stack([edge, np.full(len(edge), .5)])
                forms.append((points.reshape(-1, 3, 3), normal.reshape(-1, 3, 3), uv.reshape(-1, 3, 2)))
            parted('Shadow_' + name, forms, blank(), 4)
            if name == 'wh_lair_stackworm':
                colors = np.frombuffer(stream.read(count * 4), 'u1').reshape(-1, 3, 4)[:, :, :3]
                pack_stackworm(forms, colors)


def pack_stackworm(forms, colors):
    # 每个面取自身的顶点色，共用不串色的色格。展品仍使用厅内同一套光照。
    palette, indices = np.unique(np.round(colors.mean(1) / 4).astype(np.uint8), axis=0, return_inverse=True)
    width = 1 << math.ceil(math.log2(math.ceil(math.sqrt(len(palette)))))
    atlas = np.zeros((width * width, 3), np.uint8)
    atlas[:len(palette)] = np.minimum(255, palette.astype(int) * 4)
    tile = np.repeat(np.repeat(atlas.reshape(width, width, 3), 8, axis=0), 8, axis=1)
    uv = np.repeat(np.column_stack(((indices % width + 0.5) / width, 1 - (indices // width + 0.5) / width)), 3, axis=0)
    parts = [(points, normals, uv.reshape(-1, 3, 2)) for points, normals, _ in forms]
    parted('Stackworm', parts, csp.build_texture(Image.fromarray(tile), len(tile)), len(tile))


def known_displays(layout):
    """定稿着色器实际使用的顶点色与发光通道。网格相对脚下支点，运行时可以转头、跳跃和呼吸。"""
    data = ROOT / 'docs/design/beast-hall/v3/data'
    positions_raw = (data / 'beasts.bin').read_bytes()
    pigments = (SRC / 'scene/exhibit-colors.bin').read_bytes()
    rows = {}
    for b in json.loads((data / 'beasts.json').read_text(encoding='utf-8')):
        ident, n = b['id'], b['n']
        style = layout['exhibits'][ident]
        rgba = np.frombuffer(pigments, 'u1', n * 4, style['at']).reshape(-1, 3, 4)
        p = np.frombuffer(positions_raw, '<u2', n * 3, b['at']).reshape(-1, 3) / 65535 * b['size'] + b['lo']
        normals = np.frombuffer(positions_raw, 'i1', n * 3, b['at'] + n * 6).reshape(-1, 3) / 127
        if 'spark' in style:
            spark = np.asarray(style['spark']).reshape(-1, 3)
            face = np.cross(spark[1::3] - spark[::3], spark[2::3] - spark[::3])
            face /= np.maximum(np.linalg.norm(face, axis=1, keepdims=True), 1e-10)
            p = np.vstack((p, spark))
            normals = np.vstack((normals, np.repeat(face, 3, axis=0)))
            rgba = np.concatenate((rgba, np.tile([255, 238, 147, 255], (len(spark) // 3, 3, 1))))
        matrix = np.asarray(layout['resting'][ident]).reshape(-1, 4, 4).transpose(0, 2, 1)
        pivot = matrix[0, :3, 3]
        # 每个面有独立色格，避免不相邻的面在线性采样或缩图时渗色。
        palette, indices = np.unique(np.round(rgba.mean(axis=1) / 3).astype(np.uint8), axis=0, return_inverse=True)
        width = 1 << math.ceil(math.log2(math.ceil(math.sqrt(len(palette)))))
        palette = np.minimum(255, palette.astype(int) * 3).astype(np.uint8)
        if ident == 'sz_lair_thundercloud':
            # 风暴室的 SodaLit 环境光会把云体提成粉色。按两套渲染实拍的云身亮部校色，保留电光本色。
            body = palette[:, 3] == 0
            palette[body, :3] = np.rint(palette[body, :3] * [.64, .68, .88]).astype(np.uint8)
        def atlas(colors):
            tile = np.zeros((width * width, 3), np.uint8)
            tile[:len(colors)] = colors
            image = Image.fromarray(np.repeat(np.repeat(tile.reshape(width, width, 3), 8, axis=0), 8, axis=1))
            return csp.build_texture(image, image.width), image.width
        uv = np.repeat(np.column_stack(((indices % width + .5) / width, 1 - (indices // width + .5) / width)), 3, axis=0)
        parts = []
        for m in matrix:
            points = p @ m[:3, :3].T + (m[:3, 3] - pivot)
            normal = normals @ np.linalg.inv(m[:3, :3])
            normal /= np.maximum(np.linalg.norm(normal, axis=1, keepdims=True), 1e-9)
            parts.append((points.reshape(-1, 3, 3), normal.reshape(-1, 3, 3), uv.reshape(-1, 3, 2)))
        name = 'Known_' + ident
        parted(name, parts, *atlas(palette[:, :3]))
        glow = bool(palette[:, 3].any())
        if glow:
            intensity = (palette[:, 3:4] / 255.) ** (1 / 2.2)
            write_brcm(OUT / (name + '_glow.brcm'), mesh_bytes(np.eye(3), np.eye(3), np.zeros((3, 2)), np.array([[0, 1, 2]])), *atlas(np.round(palette[:, :3] * intensity).astype(np.uint8)))
        rows[ident] = [*flip(pivot), style['motion'], round(style['phase'], 5), style['hover'], glow]
    return rows


def cave_edge(points):
    d = np.abs(points[:, [0, 2]] + [0, 10]) - [30.5, 74]
    d[(points[:, 2] > 0) & (d[:, 1] > 0), 1] *= 1.5
    return np.linalg.norm(np.maximum(d, 0), axis=1) + np.minimum(d.max(axis=1), 0)


def rim_texture(chunk):
    """复用每块已烘好的实际色图，连同遮蔽、压缩和接缝填色一起取样。"""
    data = (OUT / (chunk + '.brcm')).read_bytes()
    v, i, bits = struct.unpack_from('<iii', data, 8)
    offset = 44 + 14 * v + i * (bits // 8) + (2 if bits == 16 and i % 2 else 0)
    width, height = struct.unpack_from('<ii', data, offset)
    pixels = Image.frombytes('RGBA', (width, height), data[offset + 20:], 'bcn', (1,))
    return np.asarray(pixels.convert('RGB')), data[offset:]


def pack_cave_rim(chunks):
    """外崖超过原投影贴图边界的部分按厅内坐标展开，再烘定稿的洞壁渐暗。"""
    pieces, charts, surfaces, cliffs = [], [], [], []
    for row in chunks:
        name = row['files'][0]
        if not name.startswith(('Ground_', 'Cliff_')): continue
        p, n, uv = triangles(SRC / 'pack' / (name + '.-1.npz'))
        if not (cave_edge(p.mean(1)) > -3.0).any(): continue
        source, _ = rim_texture(name)
        charts.append(source)
        for fn, (verts, norms, tex, idx) in zip(row['files'], split(p, n, uv)):
            pick = cave_edge(verts[idx].mean(1)) > -3.0
            if not pick.any(): continue
            _, tail = rim_texture(fn)
            # 用原始网格重建，每次 --layout 可重复执行，保留原贴图本身。
            # 整块属于外崖时只留原图作为下一次重打的输入；格式要求至少三个索引。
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
    def smooth(t):
        t = np.clip(t, 0., 1.)
        return t * t * (3. - 2. * t)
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
        # 定稿在照明后混到洞色；将同一世界距离的曲线烘进颜色，避免投影 UV 被夹紧后重复边缘的亮像素。
        point = np.column_stack((xz[:, 0], np.zeros(len(xz)), xz[:, 1]))
        edge = cave_edge(point)
        fade = np.maximum(.74*smooth((edge-2.5)/12.5), smooth((edge-13)/4.5))
        # 西壁背阳。运行时不让高崖在自己身上投出阶梯影，改用同机位测得的连续山阴。
        west = -xz[:, 0] - 30.5
        end = np.abs(xz[:, 1] + 10) - 74
        west_shade = smooth((west + 3) / 4.3) * smooth((west - end + 3) / 6)
        others = smooth((edge + 3) / 4) * (1 - smooth((edge - 4) / 4))
        gain = (1 - fade) * (1 - .79 * west_shade) * (1 - .18 * others * (1 - west_shade))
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
    for name in ('ground', 'wall'):
        v = c[name + '_v'].astype(float)
        write_brcm(OUT / ('Solid_%s.brcm' % name), mesh_bytes(v, np.tile([0.0, 1.0, 0.0], (len(v), 1)), np.zeros((len(v), 2)), c[name + '_t']), blank(), 4)
    out['spawn'] = [flip([layout[k]['x'], 0, layout[k]['z']]) for k in ('spawn', 'guide')]
    height = LinearNDInterpolator(c['ground_v'][:, [0, 2]], c['ground_v'][:, 1])
    # 站在石台、桥面、骨头上的百兽，脚下的地面碰撞比它低，最后一个数是要垫的高度。
    out['beasts'] = [[b['id']] + flip([b['x'], b['y'], b['z']]) + [round(math.degrees(b['yaw']), 1), round(max(0.0, float(b['y'] - height(b['x'], b['z']))), 2)] for b in layout['beasts']]
    pack_exhibits(layout['resting'])
    out['silhouettes'] = True
    out['stackworm'] = 'Stackworm'
    out['displays'] = known_displays(layout)
    stone = next(u for u in doc['units'] if u['zone'] == 'SkyIsland' and u['name'].endswith('stone_platform'))['mats'][0]
    out['mirror'] = flip([stone[12], float(height(stone[12], stone[14])), stone[14]])
    out['nostrils'] = [flip(n) for n in layout['nostrils']]
    out['gems'] = [[round(v, 3) for v in flip(m[12:15]) + flip(m[0:3]) + flip(m[4:7]) + flip(m[8:11])] for m in layout['gems']]
    out['lamps'] = [flip(l['at']) + [round(v, 3) for v in l['color']] + [l['power'], l['reach']] for l in layout['lamps']]
    out['motes'] = [flip([m['at'][0] + m['box'][0] / 2, m['at'][1] + m['box'][1] / 2, m['at'][2] + m['box'][2] / 2]) + m['box'] + flip(m['speed']) + m['color'] + [m['size'], m['count'], int(m['streak']), int(m['glow'])] for m in layout['motes']]
    out['bays'] = [b['id'] for b in layout['bays']]      # 前九盏灯照这个顺序各管一处
    # 按 M 的地图：底图边长与中心（厅内坐标，tools/beast_hall_map.py 出），九处群系的标签放在各处百兽的正中。
    frame = json.loads((SRC.parent / 'map/hall_map.json').read_text(encoding='utf-8'))
    out['map'] = [frame['size'], *frame['centre'], *frame['rect']]     # 边长、中心 x z、外框 x0 x1 z0 z1
    out['zones'] = []
    for bay in layout['bays']:
        at = [flip([b['x'], 0, b['z']]) for b in layout['beasts'] if b['biome'] == bay['id']]
        if at: out['zones'].append([bay['id'], round(sum(p[0] for p in at) / len(at), 2), round(sum(p[2] for p in at) / len(at), 2)])
    return out


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    only = '--layout' in sys.argv
    names = sorted({p.name.split('.')[0] for p in (SRC / 'pack').glob('*.npz')})
    with ProcessPoolExecutor(6) as pool: made = {n: (s, l) for rows in pool.map(texture, ['Moving', 'Eyes', 'Wing'] if only else names) for n, s, l in rows}
    textures = {k: (made[k][1], made[k][0]) for k in made}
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
            chunks.append({'files': files, 'glow': n + '_glow' if n + '_glow' in made else None})
        for n in made:
            if n.endswith('_glow'): write_brcm(OUT / (n + '.brcm'), mesh_bytes(np.eye(3), np.tile([0.0, 1.0, 0.0], (3, 1)), np.zeros((3, 2)), np.array([[0, 1, 2]])), *textures[n])
    units = json.loads((SRC / 'scene/units.json').read_text(encoding='utf-8'))
    layout = json.loads((SRC / 'scene/layout.json').read_text(encoding='utf-8'))
    wing, grove = pack_grove(units, layout, textures['Wing'])
    chunks = [row for row in chunks if row['files'][0] != 'Wing']
    chunks.append({'files': wing, 'glow': 'Wing_glow'})
    chunks = [r for r in chunks if r['files'][0] != 'Cliff_Rim']
    pack_cave_rim(chunks)
    chunks.append({'files': ['Cliff_Rim', 'Ground_Rim'], 'glow': None})
    data = {'chunks': chunks, 'grove': grove, 'movingGlow': 'Moving_glow' if (OUT / 'Moving_glow.brcm').exists() else None, **layout_files(textures, units, layout)}
    body = ',\n'.join('  %s: %s' % (json.dumps(k), ('[\n    ' + ',\n    '.join(json.dumps(r, separators=(',', ':')) for r in v) + '\n  ]') if isinstance(v, list) and v and isinstance(v[0], (list, dict)) else json.dumps(v, separators=(',', ':'))) for k, v in data.items())
    (ROOT / 'Assets/Data/BeastHollow.json').write_text('{\n' + body + '\n}\n', encoding='utf-8', newline='\n')
    files = list(OUT.rglob('*.brcm'))
    print('BEAST_HALL_PACK_OK', json.dumps({'files': len(files), 'mb': round(sum(f.stat().st_size for f in files) / 1e6, 1), **stats}))


if __name__ == '__main__': main()
