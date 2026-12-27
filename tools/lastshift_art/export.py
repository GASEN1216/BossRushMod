# -*- coding: utf-8 -*-
"""把总装结果写成 Unity 构建器直接读的文件：网格按（节点、材质、分块）合并成少量大件，贴图离线压好连同 mip。

构建器（作者工程 Assets/Editor/LastShiftArt.cs）只管搬字节，不再算任何东西；网页预览读的也是这一份。
"""
from __future__ import annotations

import json
import re
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import cv2
import numpy as np

from . import assemble as am
from . import detail as dt
from . import fx
from . import ground as gd
from . import materials as mt
from . import occlusion as oc

SOLID = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4), ('t', '<f2', 2), ('e', '<f2', 4), ('s', '<f4', 4)])     # 48 字节
PLANT = np.dtype([('p', '<f4', 3), ('n', 'i1', 4), ('c', 'u1', 4)])                                                      # 20 字节
GROUND = np.dtype([('p', '<f4', 3), ('n', 'i1', 4)])                                                                    # 16 字节
CELL = 28.
# 这几件有人按名字取（LastShiftWorld 的水池、LastShiftCollisionPropertyTest 的对照面），不并进大块
KEEP = re.compile(r'walls-and-doorheads|platform stock and ink/Node_57|Inst_PROTO_yard_00_0_-1$')
BASIN = 'VIS_props/Sediment and wash basins'


# ---------------------------------------------------------------- 贴图
def _mips(a, srgb):
    """逐级减半；带颜色的在线性光里平均。"""
    out = [a]
    f = a.astype('f4') / 255
    if srgb:
        f = np.where(f <= .04045, f / 12.92, ((f + .055) / 1.055) ** 2.4).astype('f4')
    h, w = a.shape[:2]
    while max(h, w) > 1:
        h, w = max(1, h // 2), max(1, w // 2)
        f = cv2.resize(f, (w, h), interpolation=cv2.INTER_AREA)
        if f.ndim == 2:
            f = f[..., None]
        g = np.where(f <= .0031308, f * 12.92, 1.055 * np.maximum(f, 1e-9) ** (1 / 2.4) - .055) if srgb else f
        out.append(np.rint(np.clip(g, 0, 1) * 255).astype('u1'))
    return out


def _blocks(a, fmt):
    """一级 mip → 压缩块。边长不是 4 的倍数时补边（Unity 按 ceil(n/4) 块算）。"""
    import etcpak
    h, w = a.shape[:2]
    H, W = max(4, (h + 3) // 4 * 4), max(4, (w + 3) // 4 * 4)
    q = np.zeros((H, W, 4), 'u1')
    q[..., 3] = 255
    q[:h, :w, :a.shape[2]] = a
    q[h:, :w] = q[h - 1:h, :w]
    q[:, w:] = q[:, w - 1:w]
    if fmt == 'BC7':
        p = etcpak.BC7CompressBlockParams()
        p.init_linear_weights()
        p.m_perceptual = False
        n = max(4, H // 16 // 4 * 4)
        rows = [q[y:y + n] for y in range(0, H, n)]
        with ThreadPoolExecutor(4) as pool:
            return b''.join(pool.map(lambda r: etcpak.compress_bc7(np.ascontiguousarray(r).tobytes(), W, r.shape[0], p), rows))
    data = np.ascontiguousarray(q).tobytes()
    return {'DXT1': etcpak.compress_bc1, 'BC5': etcpak.compress_bc5}[fmt](data, W, H)


def texture(out, name, a, fmt, srgb=False, **more):
    """a (h, w, c) uint8，行 0 在下（Unity 的内存次序）。"""
    a = a if a.ndim == 3 else a[..., None]
    levels = _mips(a, srgb)
    with open(out / (name + '.tex'), 'wb') as f:
        for m in levels:
            f.write(_blocks(m, fmt))
    return dict(name=name, w=a.shape[1], h=a.shape[0], fmt=fmt, mips=len(levels), srgb=srgb, **more)


def detail_array(out, folder):
    """细节层数组：Unity 的次序是先层后 mip（一层的全部 mip 连着放）。"""
    w = 1024
    n = 0
    with open(out / 'ls_detail.tex', 'wb') as f:
        for name in dt.LAYERS:
            levels = _mips(np.load(folder / ('detail_%s.npy' % name)), False)
            n = len(levels)
            for m in levels:
                f.write(_blocks(m, 'BC7'))
    return dict(name='ls_detail', w=w, h=w, depth=len(dt.LAYERS), fmt='BC7', mips=n, srgb=False, dim='array', wrap='repeat', aniso=2)


# ---------------------------------------------------------------- 网格
def cutouts(folder):
    """旧贴图里真有镂空像素的那几张。只有它们需要裁剪：带裁剪的着色器用不上显卡的提前深度剔除，不该让全图的物件都背着。"""
    out = set()
    for p in Path(folder).glob('*.png'):
        a = cv2.imread(str(p), cv2.IMREAD_UNCHANGED)
        if a is None or a.ndim == 3 and a.shape[2] == 4 and (a[..., 3] < 90).any():
            out.add(p.stem)
    return out


def _material(i, holes):
    """物件材质收成几种：普通物件共用一种，带图的、发光的、水面各自一种。返回 (键, 参数)。"""
    f, c = i['info']['floats'], i['info']['colors']
    lamp = i['mat'] == 'kit:lamp'
    emission = [1.6, 1.25, .72] if lamp else [round(float(v), 4) for v in c.get('_EmissionColor', [0, 0, 0])[:3]]
    glow = max(emission) > .004
    cut = round(float(f.get('_Cutoff', .35)), 3) if i['tex'] and Path(i['tex']).stem in holes else 0.
    d = dict(shader='SurfaceCut' if cut > 0 else 'Surface', tex=i['tex'] or '', cutoff=cut, emission=emission if glow else [0, 0, 0],
             night=(1. if lamp else round(float(f.get('_NightGlow', 0)), 3)) if glow else 0., day=(.25 if lamp else round(float(f.get('_DayGlow', 0)), 3)) if glow else 0.,
             ripple=1. if Path(i['tex'] or '').stem == 'Image_5' else 0., local=1. if i['vehicle'] or 'part' in i else 0.)
    if d['ripple']:                                                          # 两池水：旧贴图不用了，水色和波纹都由着色器算
        d.update(tex='', cutoff=0., shader='Surface')
    parts = (['Veh'] if i['vehicle'] else ['Arm'] if 'part' in i else []) + (['Water'] if d['ripple'] else []) + ([Path(d['tex']).stem] if d['tex'] else []) + (['Glow_%02x%02x%02x_%d%d' % (*(int(min(v / 4, 1) * 255) for v in emission), d['night'] * 9, d['day'] * 9)] if glow else [])
    return 'LS_A_' + ('_'.join(parts) or 'Object'), d


def _home(i):
    """这一件归到哪个节点；第二个值 = 要不要再按地块切开。"""
    node = i['node']
    if 'part' in i and not i['vehicle'] and '_Roof' not in node:             # 会动的件不进大块；挂在屋顶组里的仍跟屋顶一起收
        return 'Visual/VIS_fx', False
    if i['vehicle']:
        return '/'.join(node.split('/')[:3]), False                         # Templates/VIS_vehicles/<车>
    if node.startswith(BASIN):
        return 'Visual/' + BASIN, False
    if KEEP.search(node):
        return 'Visual/' + node, False
    m = re.match(r'(VIS_buildings/(BLD_\w+?))/(BLD_\w+?_Roof)(/|$)', node)
    if m:
        return 'Visual/%s/%s' % (m[1], m[3]), False
    m = re.match(r'(VIS_buildings/(BLD_\w+))/', node)
    if m:
        return 'Visual/%s/%s_Body' % (m[1], m[2]), False
    if node.endswith(am.SKYLINE):
        return 'Visual/VIS_site' + am.SKYLINE, True
    return 'Visual/VIS_site', True


class Writer:
    def __init__(self, out):
        self.out, self.meshes, self.materials = out, [], {}
        self.vtx, self.idx, self.vo, self.io = open(out / 'art.vtx', 'wb'), open(out / 'art.idx', 'wb'), 0, 0

    def add(self, path, name, mat, fmt, buf, I, pivot=None, box=None, **more):
        """buf 是这一种格式的整池顶点，I 引用池里的编号；这里抽出用到的那部分单独成件。pivot：顶点改成相对转轴的坐标，构建器把节点摆到转轴上。"""
        used, inv = np.unique(I, return_inverse=True)
        if len(used) < len(I) * 3:                                          # 共用顶点：按第一次出现的次序排，缓存命中好些
            first = np.full(len(used), len(I) * 3, 'i8')
            np.minimum.at(first, inv.reshape(-1), np.arange(inv.size))
            order = np.argsort(first)
            rank = np.empty(len(used), 'i8')
            rank[order] = np.arange(len(used))
            used, inv = used[order], rank[inv]
        v = buf[used]
        if pivot is not None:
            v['p'] -= np.asarray(pivot, 'f4')
            more['pivot'] = [float(a) for a in pivot]
        lo, hi = box if box is not None else (v['p'].min(0), v['p'].max(0))
        self.vtx.write(v.tobytes())
        self.idx.write(inv.reshape(-1).astype('<u4').tobytes())
        self.meshes.append(dict(path=path, name=name, mat=mat, fmt=fmt, vo=self.vo, vn=len(v), io=self.io, tn=len(I), min=[float(a) for a in lo], max=[float(a) for a in hi], **more))
        self.vo += v.nbytes
        self.io += inv.size

    def close(self):
        self.vtx.close()
        self.idx.close()


def _cells(P, I):
    """按三角形重心分到 28 m 的地块。"""
    c = P[I].mean(1)
    q = np.floor((c[:, [0, 2]] + CELL / 2) / CELL).astype('i4')
    for k in np.unique(q, axis=0):
        yield 'C_%d_%d' % tuple(k), (q == k).all(1)


def _i8(N):
    out = np.zeros((len(N), 4), 'i1')
    out[:, :3] = np.rint(np.clip(N, -1, 1) * 127)
    return out


def meshes(out, R, log=print):
    w = Writer(out)
    items = R['items']
    R['cover'] = oc.cover(np.concatenate([i['P'] for i in items if '_Roof' in i['node']]))
    S, I, which, cls = am.finish(items, log)
    names = np.array(['/'.join(i['node'].split('/')[:3]) for i in items])
    for n in np.unique(names[[k for k, i in enumerate(items) if i['vehicle']]]):
        m = np.isin(which, np.flatnonzero(names == n))
        v = np.unique(I[m])
        S['S'][v, 3] = oc.vertices(S['P'][I[m]], S['P'][v], S['N'][v])
    for name in {(i['node'].split('/')[2], i['part']['name']) for i in items if i['vehicle'] and i.get('part', {}).get('spin')}:       # 轮子会转，明暗取整件平均，不然阴影跟着转
        v = np.unique(I[np.isin(which, [k for k, i in enumerate(items) if i['vehicle'] and 'part' in i and (i['node'].split('/')[2], i['part']['name']) == name])])
        S['S'][v, 3] = S['S'][v, 3].mean()
    b = np.zeros(len(S['P']), SOLID)
    b['p'], b['n'], b['c'], b['t'], b['e'], b['s'] = S['P'], _i8(S['N']), np.rint(np.clip(S['C'], 0, 1) * 255), S['T'], np.clip(S['E'], -60, 60), S['S']
    v = np.unique(I[~np.isin(which, [k for k, i in enumerate(items) if i['vehicle']])])                                           # 法线的第四个分量空着：放「淋不淋得到雨」，1 = 淋不到
    b['n'][v, 3] = np.rint(oc.sheltered(R['cover'], S['P'][v], S['N'][v]) * 127)
    groups = defaultdict(list)
    for k, i in enumerate(items):
        key, d = _material(i, R['holes'])
        w.materials[key] = d
        path, split = _home(i)
        groups[(path, split, key, i['part']['name'] if 'part' in i else '')].append(k)
    basin = 0
    for (path, split, key, part), ks in groups.items():
        T = I[np.isin(which, ks)]
        shadow = not w.materials[key]['ripple']
        if part:                                                            # 会动的件：轮对、连杆、信号臂
            w.add(path, key[5:], key, 'solid', b, T, pivot=items[ks[0]]['part']['pivot'], part=part, shadow=not path.startswith('Templates'), vehicle=path.startswith('Templates'))
        elif path.endswith(BASIN):                                            # 水面要是「直接子节点里的薄平面」，LastShiftWorld 按这个认水池
            if w.materials[key]['ripple']:
                for k in ks:
                    w.add(path, 'Water %d' % basin, key, 'solid', b, I[which == k], shadow=False)
                    basin += 1
            else:
                w.add(path + '/Stonework', key[5:], key, 'solid', b, T, shadow=True)
        elif split:
            for cell, m in _cells(S['P'], T):
                w.add(path + '/' + cell, key[5:], key, 'solid', b, T[m], shadow=shadow and not path.endswith(am.SKYLINE))
        elif KEEP.search(path):
            head, tail = path.rsplit('/', 1)
            w.add(head, tail if len({k2 for (p2, _, k2, _) in groups if p2 == path}) == 1 else tail + '/' + key[5:], key, 'solid', b, T, shadow=True)
        else:
            w.add(path, key[5:], key, 'solid', b, T, shadow=shadow, vehicle=path.startswith('Templates'))
    # 植被：树冠和草自己不投影；树影由一份只投影的轮廓代劳。布料、菜叶照常投影
    w.materials['LS_A_Plant'] = dict(shader='Plant')
    for leafy, only in ((R['leafy'], False), (R['shade'], True)):
        S, I, casts = am.finish_leaves(leafy)
        b = np.zeros(len(S['P']), PLANT)
        b['p'], b['n'], b['c'] = S['P'], _i8(S['N']), np.rint(np.clip(S['C'], 0, 1) * 255)
        for tag, m0 in ((('Crown shade', ~casts),) if only else (('Growth', ~casts), ('Cloth', casts))):
            for cell, m in _cells(S['P'], I[m0]):
                w.add('Visual/VIS_plants/' + cell, tag, 'LS_A_Plant', 'plant', b, I[m0][m], shadow=tag != 'Growth', only=only)
    # 地坪：站内、站外各一套图
    w.materials['LS_A_Ground'], w.materials['LS_A_GroundOuter'] = dict(shader='Ground', outer=0), dict(shader='Ground', outer=1)
    for mat, T, folder in (('LS_A_Ground', np.concatenate(list(R['ground'].values())), 'Visual/VIS_terrain/'), ('LS_A_GroundOuter', R['outer'], 'Visual/VIS_terrain/Outer ')):
        S, I = am.finish_ground(T)
        b = np.zeros(len(S['P']), GROUND)
        b['p'], b['n'] = S['P'], _i8(S['N'])
        for cell, m in _cells(S['P'], I):
            w.add(folder + cell, 'Ground', mat, 'ground', b, I[m], shadow=False)
    # 光晕、光束；烟团只放一片小四边形，运行时借它的材质
    w.materials['LS_A_Glow'], w.materials['LS_A_Smoke'] = dict(shader='Glow'), dict(shader='Smoke')
    for path, name, q, pivot in fx.build(R['points'], R['layout']):
        v, I, lo, hi = q.done()
        more = dict(part=name, pivot=pivot, box=(lo - pivot, hi - pivot)) if pivot is not None else dict(box=(lo, hi))
        w.add(path, 'Glow' if pivot is not None else name, 'LS_A_Glow', 'glow', v, I, shadow=False, vehicle='VIS_vehicles' in path, **more)
    q = fx.Quads()
    q.sprite((0, 0, 0), 1., (1, 1, 1), 1.)
    v, I, lo, hi = q.done()
    w.add('Templates/VIS_fx', 'Smoke', 'LS_A_Smoke', 'glow', v, I, box=(lo, hi), shadow=False)
    w.close()
    tri = defaultdict(int)
    for m in w.meshes:
        tri[m['fmt']] += m['tn']
    log('meshes %d 件，材质 %d，三角 %s，顶点 %.1f MB' % (len(w.meshes), len(w.materials), dict(tri), w.vo / 1e6))
    log({mt.NAMES[c]: int((cls == c).sum()) for c in np.unique(cls)})
    return w


def occlusion(out, R, raw, log=print):
    """三维遮蔽体积 + 两张地坪图的（洼地、接触阴影）。"""
    items = R['items']
    dec = lambda i: i['info']['floats'].get('_Decal', 0) > .5 or Path(i['tex'] or '').stem == 'Image_5'
    solid = np.concatenate([i['P'] for i in items if not i['vehicle'] and '_Roof' not in i['node'] and not dec(i)])
    roofs = np.concatenate([i['P'] for i in items if '_Roof' in i['node']])
    leaves = np.concatenate([q[0][:, [0, 1, 2]] for q in R['leafy']])
    v = oc.volume(solid, roofs, log)
    v.tofile(out / 'ls_occlusion.tex')
    v.tofile(raw / 'ao.bin')
    rec = [dict(name='ls_occlusion', w=v.shape[2], h=v.shape[1], depth=v.shape[0], fmt='R8', mips=1, srgb=False, dim='3d', wrap='clamp', aniso=0, min=list(oc.BOX[:3]), span=list(oc.BOX[3:]))]
    for tag, dom, name in (('g', gd.INNER, 'ls_ground_extra'), ('o', gd.OUTER, 'ls_outer_extra')):
        w, h = dom.w // 2, dom.h // 2
        wet = np.fromfile(raw / (tag + '_wet.r'), 'u1').reshape(h, w)
        under = 1 - oc.sheltered_ground(R['cover'], dom, w, h)                 # 洼地图：0 = 头顶有遮挡淋不到，31 = 露天平地，再往上才是洼地
        wet = np.rint(under * (31 + wet * (224 / 255))).astype('u1')
        c = np.stack([wet, oc.contact(solid, leaves, dom, w, h)], -1)
        c.tofile(raw / (tag + '_occ.rg'))
        rec.append(texture(out, name, c, 'BC5', wrap='clamp', aniso=0))
    return rec


def core(folder):
    """着色核心、类别表、地坪函数：Unity 着色器 include 的三份生成件。"""
    here = Path(__file__).parent
    head = '// tools/build_lastshift_art.py 生成，不要手改；源头在 BossRushMod 仓库的 tools/lastshift_art/\n'
    layers = ''.join('#define LS_LAYER_%s %d.0\n' % (n.upper(), k) for k, n in enumerate(dt.LAYERS))
    text = head + '#ifndef LASTSHIFT_ART_CORE_INCLUDED\n#define LASTSHIFT_ART_CORE_INCLUDED\n' + layers + mt.table_source(dt.LAYERS) + (here / 'LastShiftSurfaceCore.hlsl').read_text(encoding='utf-8') + gd.GLSL + '#endif\n'
    path = Path(folder) / 'LastShiftArtCore.hlsl'
    if not path.exists() or path.read_text(encoding='utf-8') != text:
        path.write_text(text, encoding='utf-8', newline='\n')
    return path


def write(out, w, textures, source):
    json.dump(dict(source=source, strides=dict(solid=SOLID.itemsize, plant=PLANT.itemsize, ground=GROUND.itemsize, glow=fx.GLOW.itemsize), vertexBytes=w.vo, indexCount=w.io,
                   rects=dict(inner=[gd.X0, gd.Z0, gd.SX, gd.SZ], outer=[gd.OUTER.x0, gd.OUTER.z0, gd.OUTER.sx, gd.OUTER.sz]),
                   materials=w.materials, textures=textures, meshes=w.meshes), open(out / 'art.json', 'w', encoding='utf-8'), ensure_ascii=False)
