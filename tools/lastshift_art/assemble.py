# -*- coding: utf-8 -*-
"""末班编组站美术装配：现行几何（dump）→ 剔掉要重做的件 → 接上 kit.py 的新几何 → 归类、烘磨损边距 → 合并成少量网格。

输出一个 dict：每个网格 = 节点路径 + 材质名 + 顶点流 + 索引。preview（网页）和 Unity 构建器用同一份结果。
"""
from __future__ import annotations

import json
import re
import time
from collections import defaultdict
from pathlib import Path

import cv2
import numpy as np
from numba import njit, prange
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

from . import bridge, cuts
from . import ground as gd
from . import materials as mt
from . import moving as mv
from . import surface as sf
from .kit import Kit, up

s2l = lambda c: np.where(c <= .04045, c / 12.92, ((np.maximum(c, 0) + .055) / 1.055) ** 2.4)
l2s = lambda c: np.where(c <= .0031308, c * 12.92, 1.055 * np.maximum(c, 1e-9) ** (1 / 2.4) - .055)
VISUAL = re.compile(r'^.*?LastShiftYardWorld/(Visual/)?')
SLABS = {0x666a5d, 0x878273, 0x7d7e6b, 0x8c8a6f, 0x7d887b, 0x7a8071, 0x727c70, 0xa09a7e, 0x6f6f62}
EXITS = {'north': (0, 57), 'west': (-74, 2), 'east': (69, 31), 'bell': (33, -45)}
LOST_SIGNS = re.compile(r'VIS_yard/Mesh_(3\.1060|5\.224|6\.381|7\.192|8\.004|9\.004|10\.004|15\.004)$')
SKYLINE = '/Skyline'                                                 # 场外高件的节点尾巴：不投影
FLOOR = .15                                                          # 旧屋内地板顶面
RECOLOUR = {0x7dba83: 0x4b665a, 0xa8a391: 0x7d7a63, 0x877969: 0x8f6c58}      # 候车小屋的薄荷绿顶；两垛盖布的货（原来白得像一块黄油）；西库房的砖墙


# ---------------------------------------------------------------- 读入
def load(folder):
    """源几何：LastShiftArt.Export 写的 source.json + 原始数组；没有就读旧包倒出来的 scene.npz。"""
    folder = Path(folder)
    if (folder / 'source.json').is_file():
        D = json.load(open(folder / 'source.json', encoding='utf-8-sig'))
        raw = lambda name, t, k: np.fromfile(folder / name, t).reshape(-1, k)
        return D, dict(P=raw('source_P.f32', '<f4', 3), T=raw('source_T.f32', '<f4', 2), C=raw('source_C.u8', 'u1', 4).astype('f4') / 255, I=raw('source_I.i32', '<i4', 3))
    D = json.load(open(folder / 'scene.json', encoding='utf-8'))
    return D, {k: v for k, v in np.load(folder / 'scene.npz').items()}


def fingerprint(D, Z):
    """源几何的指纹：渲染件数、三角数、包围盒。构建器套用美术前拿现场的世界对一遍，过期的数据不许上。"""
    tris = sum(t for r in D['recs'] for _, t in r['subs'])
    lo, hi = np.full(3, 1e9), np.full(3, -1e9)
    for r in D['recs']:
        M = np.array(r['matrix'], 'f8')
        v0, n = r['v']
        if n:
            P = Z['P'][v0:v0 + n] @ M[:3, :3].T + M[:3, 3]
            lo, hi = np.minimum(lo, P.min(0)), np.maximum(hi, P.max(0))
    return dict(renderers=len(D['recs']), triangles=int(tris), min=[round(float(v), 3) for v in lo], max=[round(float(v), 3) for v in hi])


def read(folder):
    D, Z = load(folder)
    items = []
    for k, r in enumerate(D['recs']):
        vehicle = 'VIS_vehicles' in r['path']
        if not r['active'] and not vehicle:
            continue
        v0, n = r['v']
        M = np.array(r['matrix'], 'f8')
        P = Z['P'][v0:v0 + n].astype('f8') @ M[:3, :3].T + M[:3, 3]
        flip = np.linalg.det(M[:3, :3]) < 0
        for (s0, tn), m in zip(r['subs'], r['mats']):
            I = Z['I'][s0:s0 + tn]
            if flip:
                I = I[:, [0, 2, 1]]
            mat = D['mats'][m]
            st = mat['st']['_BaseMap']
            vc = bool(mat['floats'].get('_UseVertexColor', 0)) and r['hasColor']
            C = Z['C'][v0:v0 + n][I]
            base = np.array(mat['colors']['_BaseColor'][:3])
            code = mt.colour_code(C[:, 0, :3]) if vc else np.repeat(mt.colour_code(base[None]), tn)
            items.append(dict(node=VISUAL.sub('', r['path']), rec=k, mat=m, info=mat, tex=mat['tex'].get('_BaseMap'), P=P[I], T=Z['T'][v0:v0 + n][I] * st[:2] + st[2:],
                              lin=(s2l(C[:, :, :3]) if vc else np.ones((tn, 3, 3))) * s2l(base), alpha=C[:, :, 3], code=code, vehicle=vehicle, matrix=M))
    return items


STENCILS = {0xa64832: 'red', 0x41666a: 'green', 0x273537: 'black', 0xeeb149: 'yellow', 0xe9d291: 'cream', 0xd8a34d: 'yellow', 0xe8b958: 'yellow', 0x3a4546: 'black', 0xffe6a0: 'cream'}
POOLS = [(-72.6, 23.9, -63.4, 36.1), (62.4, -4.6, 69.6, 4.6)]        # 西沉砂池、东洗车池（x0 z0 x1 z1）：散件和草不往里摆


def stencils(it, L, lo, hi):
    """站台边一格格的警示块、进路箭头：旧场景拿薄板摆在地上，看着像散落的砖。认出来改画进地坪图。"""
    node, code = it['node'], it['code']
    if it['vehicle'] or not re.search('Node_57|PROTO_yard_00', node):
        return np.zeros(len(L), bool)
    s, h = (hi - lo)[L], hi[L][:, 1]
    long, short = np.maximum(s[:, 0], s[:, 2]), np.minimum(s[:, 0], s[:, 2])
    if 'PROTO_yard_00' in node:
        return (np.isin(code, (0xd8a34d, 0xe8b958, 0x3a4546)) & (h < .1) & (s[:, 1] < .075) & (long < 1.6) & (short > .25)) | (code == 0xffe6a0) & (h < .07) & (short < .2) & (long > 5)
    return (np.isin(code, (0xa64832, 0x41666a, 0x273537, 0xeeb149, 0xe9d291)) & (long < 1.6) & (short > .25) & (lo[L][:, 1] > -.12) & ((h < .14) | (long > 1.2) & (h < .19))) | \
        np.isin(code, (0xa64832, 0x41666a)) & (long > 15) & (h < .05) | np.isin(code, (0xeeb149, 0x273537)) & (h < .035) & (long < .7)


def edging(lo, hi):
    """两座货台临轨那条长黑垫：不是电缆槽，是站台边警示带的底，地坪图里只画黄格子。"""
    c = (lo + hi) / 2
    return abs(abs(c[0]) - 27.36) < .6 and c[2] > 20


def marks(items):
    """旧场景里用薄片拼的地面标线：抠出轮廓交给地坪图去画（会磨损、不会和地面抢深度），薄片本身在 cull 里删掉。"""
    out = defaultdict(list)
    lab, lo, hi = components(items)
    mats = [(lo[k], hi[k]) for k in np.unique(np.concatenate([lab[a:a + len(i['P'])][(i['code'] == 0x273537)] for i, a in zip(items, np.cumsum([0] + [len(i['P']) for i in items[:-1]])) if 'Node_57/Mesh_50' in i['node']]))]
    mats = [(a, b) for a, b in mats if max(b[0] - a[0], b[2] - a[2]) > 1.5 and b[1] < .12]       # 电缆槽底下压着的那些不画
    mats = [q for q in mats if not edging(*q)]
    a = 0
    for it in items:
        L = lab[a:a + len(it['P'])]
        a += len(it['P'])
        m = stencils(it, L, lo, hi)
        if m.any():
            g = np.cross(it['P'][:, 1] - it['P'][:, 0], it['P'][:, 2] - it['P'][:, 0])
            m &= g[:, 1] > .9 * np.linalg.norm(g, axis=1)
            c = it['P'].mean(1)
            for q0, q1 in mats:
                m &= ~((c[:, 0] > q0[0] - .3) & (c[:, 0] < q1[0] + .3) & (c[:, 2] > q0[2] - .3) & (c[:, 2] < q1[2] + .3))
            m &= ~((np.abs(np.abs(c[:, 0]) - 2.14) < .5) & (c[:, 2] < -37.) & (c[:, 2] > -44.5))                                    # 轨道边那排黑黄小块画在煤渣上还是像碎屑，不画
            size = (hi - lo)[L]
            m &= ~(np.isin(it['code'], (0x273537, 0x3a4546)) & (np.maximum(size[:, 0], size[:, 2]) > .7))        # 大块的黑漆磨旧了就像脏斑，只留小格边框里的黑
            for k, kind in STENCILS.items():
                if (m & (it['code'] == k)).any():
                    out[kind].append(it['P'][m & (it['code'] == k)][:, :, [0, 2]])
    kinds = {0xd9b44a: 'yellow', 0xd9c69a: 'cream', 0x4f7c63: 'green', 0x5c8a70: 'green', 0x606d60: 'green', 0x394946: 'dark', 0x2e3431: 'dark'}
    for it in items:
        if it['vehicle'] or not re.search(r'Floor paint|Yard pocket ground', it['node']):
            continue
        g = np.cross(it['P'][:, 1] - it['P'][:, 0], it['P'][:, 2] - it['P'][:, 0])
        flat = (np.abs(g[:, 1]) > 1e-5) & (np.ptp(it['P'][:, :, 1], axis=1) < .004) & (it['P'][:, :, 1].max(1) < .18)
        for c, kind in kinds.items():
            if kind == 'dark':                                       # 整块的暗条没有来由，像没有主人的影子；维修棚里那条画成钢盖板（ground.DRAINS）
                continue
            m = flat & (it['code'] == c)
            if m.any():
                out[kind].append(it['P'][m][:, :, [0, 2]])
    return {k: np.concatenate(v) for k, v in out.items()}


def components(items):
    P = np.concatenate([i['P'] for i in items])
    w = sf._weld(P, np.repeat([i['rec'] for i in items], [len(i['P']) for i in items]))
    n = int(w.max()) + 1
    g = coo_matrix((np.ones(len(w) * 2, 'i1'), (np.r_[w[:, 0], w[:, 1]], np.r_[w[:, 1], w[:, 2]])), shape=(n, n))
    lab = connected_components(g, False)[1][w[:, 0]]
    _, lab = np.unique(lab, return_inverse=True)
    lo = np.full((lab.max() + 1, 3), 1e9)
    hi = -lo
    np.minimum.at(lo, lab, P.min(1))
    np.maximum.at(hi, lab, P.max(1))
    return lab, lo, hi


def settle(T, land):
    """站外地形：贴着站界和铁路线的一圈抬到和站内齐平，压在站内地坪底下的部分沉下去。"""
    q = np.rint(T.reshape(-1, 3) * 1e4).astype('i8')
    _, first, inv = np.unique(q, axis=0, return_index=True, return_inverse=True)
    p = T.reshape(-1, 3)[first].copy()
    poly = land.astype('f4').reshape(-1, 1, 2)
    d = -np.array([cv2.pointPolygonTest(poly, (float(x), float(z)), True) for x, _, z in p])
    rail = np.minimum(np.abs(p[:, 0] - gd.rail_x(-p[:, 2], 'W')), np.abs(p[:, 0] - gd.rail_x(-p[:, 2], 'E')))
    ease = lambda v: (lambda t: t * t * (3 - 2 * t))(np.clip(v, 0, 1))
    k = np.maximum(1 - ease(np.maximum(d, 0) / 8), np.where(np.abs(p[:, 2]) < 110, 1 - ease((rail - 3.6) / 7), 0))
    k = np.maximum(k, 1 - ease((gd.off_relief(p[:, 0], -p[:, 2]) - 2.6) / 6))
    p[:, 1] += (-.025 - p[:, 1]) * k
    p[d < -5, 1] = -.45
    return p[inv.reshape(-1)].reshape(-1, 3, 3)


# ---------------------------------------------------------------- 剔除
def relocate(items):
    """西边那座库房原来有近三米伸进站界，围栏从它墙角里穿过去：整座往外挪。另有三处小件互相插着，也在这里挪开。"""
    n = 0
    for it in items:
        if 'PROTO_scatter_01' not in it['node']:
            continue
        P = it['P']
        m = ((P[:, :, 0] > -99.2) & (P[:, :, 0] < -79) & (P[:, :, 2] > -28) & (P[:, :, 2] < -18)).all(1)
        P[m, :, 0] -= 4.8
        n += int(m.sum())
    if not n:
        raise RuntimeError('没找到西库房：源场景变了，核对 relocate 的范围')
    # 两样东西插在一起的，整件挪开（布局里的灯位和碰撞盒同步改过）：八号灯的灯头从押运库南墙穿出去，九号灯的灯杆嵌在旧货柜端面里，空托盘垛的角顶着围栏桩
    for name, lo, hi, d in (('PROTO_yard', (43.4, -.1, 7.8), (44.6, 4.5, 9.3), (0, 0, .8)), ('PROTO_yard', (59.4, -.1, 27.8), (60.6, 4.5, 29.3), (0, 0, -.5)),
                            ('Yard pocket / 东北退件堆场', (67.9, -.1, 46.2), (73.5, 1.6, 49.8), (-.6, 0, 0))):
        n = 0
        for it in items:
            if name in it['node']:
                m = ((it['P'] > lo) & (it['P'] < hi)).all((1, 2))
                it['P'][m] += np.array(d, it['P'].dtype)
                n += int(m.sum())
        if n < 60:
            raise RuntimeError('挪开 %s 时只找到 %d 个三角：源场景变了，核对范围' % (name, n))


def plaques(items):
    """牌子让开挡着它的东西。源场景里外墙名牌贴得比窗框还靠里，窗棂从字里穿出来；机车顶那块底边插进烟囱口，上半截又被灯珠挡着；班房后檐那块被披檐的屋面拦腰切断。
    名牌整块挪到门头檐口（位置在 kit.NAMES，牌身也在那边补），其余各挪开一截。每条找不到就停下来。"""
    from .kit import NAMES
    n = {}

    def take(tag, rule, lo, hi, old, new, k=1., code=None, want=2):
        for i in items:
            if i['vehicle'] or not re.search(rule, i['node']):
                continue
            m = ((i['P'] > lo) & (i['P'] < hi)).all((1, 2))
            if code is not None:
                m &= i['code'] == code
            i['P'][m] = (i['P'][m] - np.array(old, 'f4')) * k + np.array(new, 'f4')
            n[tag] = n.get(tag, 0) + int(m.sum())
        if n.get(tag, 0) < want:
            raise RuntimeError('没找到牌子 %s：源场景变了，核对 plaques' % tag)
    for home, name, old, w, h, new, k in NAMES:
        a = np.array(old)
        take(name, r'YardKit/%s/station-name' % home, a - (w / 2 + .05, h / 2 + .05, .05), a + (w / 2 + .05, h / 2 + .05, .05), old, new, k)
    far = 99.
    take('机车顶指路牌', r'loco017_Roof/Mesh_1[23]\.001_', (-far,) * 3, (far,) * 3, (2.9, 11.24, -8.2), (2.9, 11.40, -8.2), .9, want=4)
    take('机车顶灯珠', r'loco017_Roof/Mesh_16\.00[12]_', (-far,) * 3, (far,) * 3, (0, 0, 0), (0, .49, .05), want=200)                       # 收进信号臂的转轴里，不再挡牌上的字
    take('机车顶灯珠背面', r'loco017_Roof/Mesh_16\.00[34]_', (-far,) * 3, (far,) * 3, (0, 0, 0), (0, .49, -.05), want=200)
    take('东装卸台', r'east/freight-marks', (37.9, 6.95, 40.2), (40.9, 7.9, 40.5), (0, 0, 0), (.45, 0, 0))                                     # 左边一截压在吊机立柱后面
    take('东装卸台牌身', r'stiff-leg-derrick', (37.9, 6.95, 40.3), (40.9, 7.9, 40.5), (0, 0, 0), (.45, 0, 0), code=0x355854, want=12)
    take('017', r'Enamel number & carriage plates_loco017Roof', (2.5, 7.6, -10.95), (4.45, 8.2, -10.8), (0, 0, 0), (.40, 0, 0))              # 左边一截压在吊架腿后面
    take('017 牌身', r'loco017_Roof/Mesh_0\.002_', (2.5, 7.55, -10.9), (4.45, 8.25, -10.7), (0, 0, 0), (.40, 0, 0), code=0x20292b, want=12)
    take('南班房', r'BLD_crewLeanTo_Roof/Mesh_(9\.002|13\.004|5\.003)_', (-22.9, 2.55, -50.78), (-19.1, 3.45, -50.6), (-21., 3.01, -50.75), (-21., 2.77, -50.88), .62, want=16)
    take('工具墙标签', r'repair / printed work', (-51.7, 2.25, 12.98), (-49.3, 2.6, 13.06), (-50.5, 2.415, 13.02), (-50.5, 2.392, 13.015), .7)          # 上半截压在压顶板底下
    take('料架标签', r'repair / printed work', (-56.56, 1.6, .5), (-56.46, 2.1, 3.3), (0, 0, 0), (.03, 0, 0))                                  # 和隔板边缘贴在一个面上
    for i in items:                                                 # 原来吊着它的三只挂钩
        if 'BLD_crewLeanTo_Roof/Mesh_5.003_' in i['node']:
            m = ((i['P'] > (-23., 3.05, -50.82)) & (i['P'] < (-19., 3.52, -50.45))).all((1, 2))
            n['挂钩'] = int(m.sum())
            for q in ('P', 'T', 'lin', 'alpha', 'code'):
                i[q] = i[q][~m]
    # 维修棚的窗：中间那根竖档是奶油色的抹灰，单根戳在黑框外头；改成和横档一样的漆
    for i in items:
        if i['node'].endswith('YardKit/repair/walls-and-doorheads') and (i['code'] == 0xebd7ac).any():
            lab, lo, hi = components([i])
            s = hi - lo
            m = ((s[:, 1] > .9) & (s[:, 1] < 1.1) & (np.maximum(s[:, 0], s[:, 2]) < .15))[lab] & (i['code'] == 0xebd7ac)
            i['code'][m], i['lin'][m] = 0x72837d, s2l(np.array([0x72, 0x83, 0x7d]) / 255.)
            n['窗棂'] = n.get('窗棂', 0) + int(m.sum()) // 12
    if n.get('挂钩', 0) != 36 or n.get('窗棂', 0) < 10:
        raise RuntimeError('班房挂钩 %s、维修棚窗棂 %s：源场景变了，核对 plaques' % (n.get('挂钩'), n.get('窗棂')))


def outset(items, land, by=.35, log=print):
    """站界老围栏整圈往外挪。空气墙的里侧面在站界线内 30 厘米，围栏的横杆却伸到线内 49、桩子伸到 65：人贴着走，肩膀就从栏杆里穿出去。
    沿每条边的外法线平移，转角按两条边的斜接向量收放：桩子、桩帽整件平移；长横杆两端各走各的，顺带把转角拉齐。
    进出站口的限界门架跟着一起挪，横梁和梁上的黑条按离两根立柱的远近分。"""
    pick = [i for i in items if 'station boundary fence' in i['node']]
    lab, lo, hi = components(pick)
    code = np.concatenate([i['code'] for i in pick])[np.unique(lab, return_index=True)[1]]
    c, size = (lo + hi)[:, [0, 2]] / 2, (hi - lo)[:, [0, 2]].max(1)
    shift = gd.miter(land, by)
    move, edge = shift(c)
    who = np.repeat(lab, 3)
    P = np.concatenate([i['P'] for i in pick]).reshape(-1, 3)
    D = np.where((size > 1.)[who][:, None], shift(P[:, [0, 2]], edge[who])[0], move[who])
    posts, beams = np.flatnonzero(code == 0x4f5a55), np.flatnonzero((code == 0xc3a04f) & (size > 6))
    if len(posts) != 6 or len(beams) != 3:
        raise RuntimeError('进出站口的限界门架应该有 6 根立柱、3 根横梁，认出 %d、%d：源场景变了，核对 outset' % (len(posts), len(beams)))
    for b in beams:
        p, q = posts[np.argsort(np.linalg.norm(c[posts] - c[b], axis=1))[:2]]
        d = c[q] - c[p]
        for k in np.flatnonzero((code == 0xc3a04f) | (code == 0x2b2f2c)):
            if (lo[k] > lo[b] - .05).all() and (hi[k] < hi[b] + .05).all():
                m = who == k
                t = np.clip((((P[m][:, [0, 2]] if k == b else c[k][None]) - c[p]) @ d) / (d @ d), 0, 1)[:, None]
                D[m] = move[p] * (1 - t) + move[q] * t
    P[:, [0, 2]] += D
    a = 0
    for i in pick:
        i['P'] = P[a:a + len(i['P']) * 3].reshape(-1, 3, 3)
        a += len(i['P']) * 3
    log('outset: 围栏外移 %.2f 米，%d 件' % (by, len(lo)))


LIFT = .85                                                           # 西台信号杆接高多少：两只臂原来从雨棚瓦面里戳出来，抬到瓦面以上


def mast(items):
    """西台信号杆从雨棚顶穿出去：杆身接高，信号臂抬过瓦面（转轴在 moving.ARMS，一起抬）。那块丢了贴图的白牌删掉，新牌在 kit.repeaters。"""
    n = [0, 0, 0]
    for i in items:
        if i['vehicle']:
            continue
        P = i['P']
        if re.search(mv.WEST_ARMS, i['node']):
            P[:, :, 1] += LIFT
            n[0] += len(P)
        elif i['node'].endswith('Beside canopies/Mesh_4.1399'):
            for k in ('P', 'T', 'lin', 'alpha', 'code'):
                i[k] = i[k][:0]
            n[1] += 1
        elif 'PROTO_yard_00_-1_0' in i['node']:
            m = (i['code'] == 0x3a4546) & (np.abs(P[:, :, 0] + 38.2) < .22).all(1) & (np.abs(P[:, :, 2] - 40.4) < .22).all(1)
            up = m[:, None] & (P[:, :, 1] > 4.2)
            P[up, 1] += LIFT
            n[2] += int(up.sum())
    if n[0] < 40 or n[1] != 1 or not n[2]:
        raise RuntimeError('没认全西台信号杆（臂 %d 个三角、白牌 %d、杆身顶点 %d）：核对 mast' % tuple(n))
    return [i for i in items if len(i['P'])]


def skyline(items, log=print):
    """不投影的一组（export._home 认节点尾巴），两种东西归进来：
    场外的水塔、烟囱、圆仓：局内镜头照不到本体，黄昏日头一低，影子却能盖掉西北角半个屏幕。只挑 15 米以上的，贴着站界的库房玩家走近看得见，影子得留着；
    塔架、罐体、支腿分在四组原件里，要一起挑，漏一组就剩半截影子。
    架空电线：八米高、六厘米粗，真太阳底下落不出清楚的影子，阴影图里却是一节一节的锯齿，像地上拉了几条拉链。
    押运库东边那几段先被棚子的方框圈走，cuts.regroup 还回来时换了名字，也要一起挑；它们原地切开，三角的先后不动：
    每件木纹、锈斑的随机起点按先后编号（surface.metric），次序一挪，全站的花纹都跟着变。"""
    pick = [i for i in items if not i['vehicle'] and re.search(r'PROTO_scatter_0[0-3]|^VIS_scatter/|^VIS_yard/Beside canopies/', i['node'])]
    lab, lo, hi = components(pick)
    c = (lo + hi) / 2
    beyond = (np.abs(c[:, 0]) > 76) | (np.abs(c[:, 2]) > 62)
    far = np.zeros(len(lo), bool)
    for k in np.flatnonzero(beyond & (hi[:, 1] > 15)):
        far |= beyond & (c[:, 0] > lo[k, 0] - .3) & (c[:, 0] < hi[k, 0] + .3) & (c[:, 2] > lo[k, 2] - .3) & (c[:, 2] < hi[k, 2] + .3)
    P = np.concatenate([i['P'] for i in pick])
    skin = np.bincount(lab, np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / 2)
    span = np.linalg.norm(hi - lo, axis=1)
    wires = (lo[:, 1] > 4.2) & (span > 3) & (skin < span * .08 * np.pi)       # 表面积折算出来的粗细不到 8 厘米
    if not far.any() or not wires.any():
        raise RuntimeError('没找到场外的高件或电线：源场景变了，核对 skyline 的范围')
    hide = np.split((far | wires)[lab], np.cumsum([len(i['P']) for i in pick])[:-1])
    hide = {id(i): m for i, m in zip(pick, hide)}
    part = lambda it, sel, off: {**it, 'node': it['node'] + SKYLINE * bool(off), **{k: it[k][sel] for k in cuts.FIELDS if k in it}}
    out, last = [], []
    for it in items:
        m = hide.get(id(it))
        if m is None or not m.any() and 'Beside canopies' in it['node']:
            out.append(it)
        elif 'Beside canopies' in it['node']:
            ends = [0, *(np.flatnonzero(np.diff(m)) + 1), len(m)]
            out += [part(it, slice(b, e), m[b]) for b, e in zip(ends, ends[1:])]
        else:
            last += [part(it, sel, off) for sel, off in ((~m, False), (m, True)) if sel.any()]
    out += last
    log('skyline: 场外高件 %d 个三角、电线 %d 段不投影' % (int(far[lab].sum()), int(wires.sum())))
    return out


def screens(layout):
    """场内七段矮挡板（原型里叫某某 Fence）：中心、尺寸，三维坐标。"""
    return [(q['center'], q['size']) for q in layout['solids'] if re.fullmatch(r'yard:\w+Fence', q['id'])]


def slim(P, m, c, k):
    """柱脚按整件中心收窄：原来比柱子的碰撞宽出三十公分，鞋子和小腿会陷进水泥里。"""
    for a in (0, 2):
        P[m, :, a] = c[m][:, a:a + 1] + (P[m, :, a] - c[m][:, a:a + 1]) * k


def cull(items, land, fences, log=print):
    """返回保留的物件、改走地坪着色的面、要原位重做的石头 / 灌木 / 松树。"""
    lab, lo, hi = components(items)
    keep, ground = [], defaultdict(list)
    rocks, bushes, pines, troughs, crates, bays, feet = {}, {}, {}, {}, {}, [], set()
    a, gone = 0, 0
    for it in items:
        n = len(it['P'])
        L, code, node = lab[a:a + n], it['code'], it['node']
        a += n
        l, h = lo[L], hi[L]
        s, c = h - l, (l + h) / 2
        long = np.maximum(s[:, 0], s[:, 2])
        dead = np.zeros(n, bool)
        flat = np.zeros(n, bool)                                     # 改走地坪着色
        isin = lambda *q: np.isin(code, q)
        if it['vehicle']:
            keep.append(it)
            continue
        if node.startswith('VIS_terrain'):
            # 站内只有一个地面高度 0：摆件的脚、寻路网格、货台都在 0，旧地坪却在 -0.11，水泥台 0.05、屋内 0.15，人踩上去不是悬着就是陷着
            if node.endswith('Yard_land'):
                it['P'][:, :, 1] = 0.
                ground[node].append(it['P'])
            elif 'beyond the fence' in node:
                ground[node].append(settle(it['P'], land))
            continue
        if 'PROTO_structures' in node:                                # 北跨线桥整座重做（bridge.py），旧件只留十二只桥墩的水泥脚
            old = h[:, 2] > 28.5
            foot = old & isin(0xad9e87) & (s.max(1) < 1.3) & (s[:, 0] > 1.)
            feet.update(L[foot])
            dead |= old & ~foot
            slim(it['P'], foot, c, .68 / 1.17)
        if 'BLD_signal_LowWalls' in node:                             # 司机室四根立柱的水泥脚
            slim(it['P'], isin(0xad9e87) & (h[:, 1] < .5) & (long < 1.3), c, .74 / 1.05)
        if (it['tex'] or '').endswith('Image_3'):                     # 司机室的进路盘：贴图是空的（kit.board）
            dead[:] = True
        if 'switch motor' in node:                                    # 七十公分高的旧转辙机（kit.lever）
            dead |= isin(0x283335, 0x526f63, 0x3e6063, 0xacafa0) & (np.abs(c[:, 0] - 2.45) < .6) & (np.abs(c[:, 2] + 7.0) < .8) & (h[:, 1] > .3)
        if re.search(r'worn ground|grass ribbons|low objects|switch lever|VIS_gameplay/Exit|stub sidings|PROTO_track_|PROTO_scatter_0[0234 5]', node) or LOST_SIGNS.search(node):
            dead[:] = True
            far = np.hypot(np.maximum(np.abs(c[:, 0]) - 60, 0), np.maximum(np.abs(c[:, 2]) - 45, 0)) > 62
            if 'scatter_00' in node:                                  # 树干删掉，电杆瓷瓶、水塔、烟囱留下
                dead[:] = isin(0x5b6155, 0xa49d85) | far
            if 'scatter_03' in node:
                dead[:] = ~isin(0x78776a, 0x706c61) | far
            if 'scatter_04' in node:
                for k in np.unique(L):
                    rocks[k] = ((lo[k] + hi[k]) / 2, hi[k] - lo[k])
            if 'scatter_05' in node:
                for k in np.unique(L):
                    bushes[k] = ((lo[k] + hi[k]) / 2, hi[k] - lo[k])
        if 'PROTO_scatter_01' in node:
            line = np.minimum(np.abs(c[:, 0] - gd.rail_x(-c[:, 2], 'W')), np.abs(c[:, 0] - gd.rail_x(-c[:, 2], 'E')))
            dead |= isin(0x656657, 0xaaa590, 0x785c41) | (h[:, 1] < .5) & (line < 1.6) & (s[:, 0] < 3.2)
            dead |= isin(0x415957, 0xaaa795, 0xa09e8b) & (h[:, 0] < -88) & (l[:, 0] > -95.3) & (np.abs(c[:, 2] + 27.6) < .4) & (l[:, 1] > 5.3) & (h[:, 1] < 7.2)      # 旧西库房剩下的一排窗：墙已经换成矮的，窗还挂在半空
        if 'PROTO_yard_01' in node:
            dead |= isin(0x926f4c)
            for k in np.unique(L[isin(0x926f4c)]):
                q = (lo[k] + hi[k]) / 2
                pines[k] = (q[0], q[2], (hi[k][1] - lo[k][1]) * 1.55)
        if 'PROTO_yard_03' in node:
            dead |= isin(0x536651, 0x617259)
        if 'PROTO_yard_00_-1_-1' in node:                             # 上司机室的坡道整个重做（kit.ramp）
            dead |= isin(0x3a4546) & (np.abs(l[:, 2] + 32.04) < .03) & (np.abs(h[:, 2] + 13.96) < .03)
        if 'PROTO_yard_00' in node:
            dead |= isin(0x897c65) & (h[:, 1] < .31)                    # 站界旧挡土块：站内站外接平以后只露出一条木板似的边
            dead |= isin(0x7c7568, 0x695b4f, 0x826e58, 0x66594f, 0x655e53, 0x756351, 0x776b59, 0x846955) & (h[:, 1] < .31)
            dead |= isin(0xcabd96) & (h[:, 1] < .1) & (long < 1.2) | isin(0xd8a34d) & (h[:, 1] < .06) & (long > 10)   # 地上的短棍和长条：改画成标线
            flat |= isin(0xb4aa93) & (h[:, 1] < .06) & (long > 10)
            for k in np.unique(L[isin(0x897c65) & (l[:, 1] < .05) & (h[:, 1] > .8) & (h[:, 1] < 2.) & (long < 3.)]):      # 一整块的素木箱：换成钉板条的货箱（kit.crates）
                crates[k] = (lo[k], hi[k])
                dead |= (np.abs(c[:, 0] - (lo[k] + hi[k])[0] / 2) < (hi[k] - lo[k])[0] / 2) & (np.abs(c[:, 2] - (lo[k] + hi[k])[2] / 2) < (hi[k] - lo[k])[2] / 2) & isin(0x897c65, 0xffe6a0, 0x3a4546)
        if re.search('PROTO_yard|VIS_gameplay|VIS_yard|PROTO_structures', node):   # 旧门架
            for x, z in EXITS.values():
                dead |= (np.abs(c[:, 0] - x) < 2.6) & (np.abs(c[:, 2] - z) < .8) & (h[:, 1] < 3.9) & (h[:, 1] > .3) & (long < 4.4) & (s[:, 2] < 1.1)
        if 'station boundary fence' in node:                          # 车道口让给栏木
            for k in np.unique(L):
                q = (lo[k] + hi[k]) / 2
                for a_, b_ in gd.BOOMS:
                    t_, d_ = gd.along(q[[0, 2]], a_, b_)
                    if d_ < 1.2 and -.5 < t_ < np.hypot(b_[0] - a_[0], b_[1] - a_[1]) + .5:
                        dead |= L == k
        if 'VIS_landmark' in node:
            dead |= (long > 4) & (h[:, 1] < .32) & (s[:, 0] > 1.2) & isin(0x82908b, 0xacafa0) | isin(0x455052) & (h[:, 1] < .3) | isin(0xf2dcac) & (h[:, 1] < .32) & (long > 3)
            dead |= isin(0x897c65) & (h[:, 1] < .3) | isin(0x577878) & (h[:, 1] < .03)        # 旧挡土块、旧池底：地坪抬平以后都在地下
            it['P'][(l[:, 1] > .03) & (l[:, 1] < .075) & (h[:, 1] < .12), :, 1] -= .03      # 原来搁在 5 cm 水泥台上的薄边条
        if 'PROTO_yard_00' in node:                                   # 候车小屋、职工院南楼的窗台板伸出墙面 27 公分，墙只挡到墙面：收一半，人贴墙走不再穿过去
            m = isin(0xffe6a0) & (l[:, 1] > .85) & (h[:, 1] < 1.2) & (np.abs(long - 1.28) < .1)
            it['P'][m, :, 2] = h[m][:, 2:] - (h[m][:, 2:] - it['P'][m, :, 2]) * .48
            m = isin(0xd8a34d) & (np.abs(s - (.23, .92, .23)) < .02).all(1) & (np.abs(np.abs(c[:, 0] + 10) - 2.55) < .02)      # 引坡墙脚两排黄柱：往墙里收 7 公分
            it['P'][m, :, 0] -= np.sign(c[m][:, :1] + 10) * .07
        if '/Node_17/' in node:                                       # 南楼东西两面墙的窗：整扇连窗台往墙面收四成，前后次序不变
            for wall, out in ((-25.5, -1), (-16.5, 1)):
                m = (np.minimum((l[:, 0] - wall) * out, (h[:, 0] - wall) * out) > 0) & (np.maximum((l[:, 0] - wall) * out, (h[:, 0] - wall) * out) < .22) & (l[:, 1] > 1.2) & (h[:, 1] < 2.45) & (l[:, 2] > -50.3) & (h[:, 2] < -43.7)
                it['P'][m, :, 0] = wall + (it['P'][m, :, 0] - wall) * .6
        if 'Sediment and wash basins' in node:                        # 两处水池的铁篦子原来悬在水面上、比池沿还高：放到比池沿矮 3 公分，横条两头插进池沿，里侧那根边框坐到池底
            it['P'][isin(0x4d5552, 0x5d5a50), :, 1] -= .125
        if '/repair/fixtures_' in node:                               # 维修棚北墙那排挂钩板：离墙悬着 4 公分，贴回墙上
            m = (l[:, 0] > -51.2) & (h[:, 0] < -46.8) & (l[:, 1] > .3) & (h[:, 1] < 1.1) & (l[:, 2] > 13.58) & (h[:, 2] < 13.79)
            it['P'][m, :, 2] += .04
        if node.endswith('Node_17/Mesh_8.002'):                       # 售货亭两侧的窗台板，同上
            wall = np.where(c[:, 0] < 10, h[:, 0], l[:, 0])[:, None]
            it['P'][:, :, 0] = wall + (it['P'][:, :, 0] - wall) * .68
        dead |= stencils(it, L, lo, hi)
        if 'Node_57/Mesh_50' in node:                                 # 轨道边的长条黑垫：换成一块块盖板拼的电缆槽
            m = (long > 1.5) & (h[:, 1] < .12)
            for k in np.unique(L[m]):
                if not edging(lo[k], hi[k]):
                    troughs[k] = (lo[k], hi[k])
            dead |= m
        if 'work traces' in node:                                     # 屋里的椭圆磨痕：现在地面自己会磨
            dead |= isin(0x8c8a76, 0x9c9982, 0x676e5d, 0x8b8c77, 0xa09e85, 0x555e51)
        if node.endswith('Node_57/Mesh_49'):                          # 喷在地上的站台号：贴回新地坪上
            it['P'][h[:, 1] < .03, :, 1] = .012
        if 'Node_57' in node:
            it['P'][(l[:, 1] > .03) & (l[:, 1] < .075) & (h[:, 1] < .12), :, 1] -= .055
        if '西场煤灰与地磅' in node:
            dead |= isin(0x303e3a, 0x48534a) & (np.abs(c[:, 0] + 74) < 4.6) & (np.abs(c[:, 2] - 17) < 3.2) & (s.max(1) < 2.2)     # 煤仓里的圆球：换成一堆碎煤（kit.coal）
            dead |= isin(0x253834, 0x8a8c78) & (np.abs(c[:, 0] + 75) < 3.2) & (np.abs(c[:, 2] - 9) < 1.9) & (s.max(1) < .6)       # 煤灰池里的圆球：换成灰堆和炉渣（kit.coal）
        if 'Yard pocket ground' in node:
            dead |= (h[:, 1] < .058) & isin(0xd9c69a, 0x606d60, 0x394946)
            flat |= np.isin(code, list(SLABS)) & (h[:, 1] < .04)
        if 'broken fences and parked carts' in node:                  # 两头悬空的木栏杆：换成旧轨打桩、枕木和铁皮围的挡板（kit.screens）
            for (x, z), (w, _, d) in fences:
                dead |= (np.abs(c[:, 0] - x) < w / 2 + .4) & (np.abs(c[:, 2] + z) < d / 2 + .4)
        if 'Trackside maintenance walk' in node:                      # 浮在半空的短条去掉，格栅板落到地上
            dead |= isin(0xc4a85f)
            it['P'][(l[:, 1] > .05) & (h[:, 1] < .13), :, 1] -= .06
        if 'PROTO_yard_00' in node:
            dead |= isin(0xd8a34d) & (h[:, 1] < .06) & (long > .5)
        if re.search('(Bay|LeanTo)_Roof/', node):                     # 凉棚的透光板只盖住半截洞口：拆掉，按左右两张瓦的长短补齐（kit.fibre）
            m = (s[:, 1] < .12) & (s[:, 2] > 4.5) & (s[:, 0] > .5) & (s[:, 0] < 1.6)
            q = sorted((tuple(lo[k]), tuple(hi[k])) for k in np.unique(L[m]))
            for (_, a_), (b_, e_) in zip(q, q[1:]):
                if .4 < b_[0] - a_[0] < 1.6:
                    bays.append((node.split('/Connected')[0], a_[0], b_[0], b_[2], e_[2], e_[1]))
            if len(q) > 3:
                dead |= isin(0x597c81) & (s[:, 1] < .12)
        if '夜班职工小院' in node:                                    # 菜地：铁板似的土和插着的短棍（kit.garden）
            dead |= isin(0x8b9b64) | isin(0x253834) & (s[:, 2] > 4) & (h[:, 1] < .5)
        if 'Yard pocket ground / workers' in node:                    # 晾衣绳和衣裳（kit.laundry）
            dead |= l[:, 1] > 2.3
        if 'graded ballast shoulder' in node:                         # 06 支线那块光滑的灰坡：换成道砟（kit.relief）
            dead[:] = True
        if 'Relief line' in node:
            m = (h[:, 1] < .17) & (c[:, 2] > -51.8) & isin(0x89765b, 0xa18660, 0x303a37, 0xd5ad60)      # 接客亭木台：板面高出地面 13 公分，人是踩着地面走的，脚会陷进板子里
            it['P'][m, :, 1] -= .10
            it['P'][m, :, 2] += .006                                 # 板头和底下的水泥边同面，错开一线
            bed = isin(0x666e62) & (h[:, 1] < .04) & (long > 5)      # 板面落低以后板缝只剩一公分深：缝底那块水泥板涂黑，才看得出是一条条的板
            it['lin'][bed] = s2l(np.array([.12, .10, .085]))
            dead |= isin(0x777b71, 0xb2ac95, 0x696f65, 0x989587) & (long < .5)
            dead |= isin(0x737e75) | isin(0x8f7354) & (h[:, 1] < .15) & (long > .9)      # 旧钢轨、旧枕木
        if re.search(r'BLD_(repair|bond)/', node):
            # 旧地板是一只顶在 15 cm 高的薄盒子，家具却从 0 起：拆掉盒子，屋里和屋外同一块地坪，家具不再埋着一截
            slab = isin(0xae9e84) & (h[:, 1] < .17) & (l[:, 1] < .01)
            dead |= slab | bool(re.search('Floor paint', node)) | (it['info']['floats'].get('_Decal', 0) > .5)
            loose = ~slab & (l[:, 1] > .135) & (l[:, 1] < .2) & (h[:, 1] < .40) & ~(isin(0x926a47) & (long > 2))      # 摊在旧地板上的小件跟着落下来；货架的底板不算，架子是从 0 起的
            it['P'][loose, :, 1] -= FLOOR
        dead |= flat                                                  # 旧浇筑块的样子已经画在地坪图里
        gone += int(dead.sum())
        ok = ~dead
        if ok.any():
            keep.append({**it, **{k: it[k][ok] for k in ('P', 'T', 'lin', 'alpha', 'code')}})
    if len(feet) != 12:
        raise RuntimeError('跨线桥的墩脚应该剩 12 只，认出 %d 只：源场景变了，核对 cull 里的规则' % len(feet))
    log('cull: 留', sum(len(i['P']) for i in keep), '删', gone, '石', len(rocks), '灌木', len(bushes), '松', len(pines))
    return keep, ground, list(rocks.values()), list(bushes.values()), list(pines.values()), list(troughs.values()), list(crates.values()), bays


CAB = .141                                                          # 司机室：看得见的木地板比人踩的楼面高 15 公分，压到只差 1.5 公分（柜脚离地两三公分的也就着地了）
SEATS = [                                                            # 落座：悬着的放到底下那件上，高出踩面的压平。节点、范围 x0 x1 z0 z1、底面高度范围、顶面上限、颜色、放低多少（三个数的是整件平移）、至少几件
    ('司机室地板', 'BLD_signal_Contents/Mesh_32$', None, (5.3, 5.4), 5.4, (), CAB, 1),
    ('司机室门槛条', 'BLD_signal_LowWalls/YardKit/signal/fixtures_Low', None, (5.3, 5.35), 5.38, (), CAB, 1),
    ('司机室门槛', 'PROTO_yard_00_-1_-1', (-13, -7, -14.2, -13.8), (5.1, 5.25), 5.4, (0xe8b958,), CAB, 1),
    ('司机室地上小件', 'Yard interiors / signal / work traces', None, (5.34, 5.46), 5.6, (), CAB, 15),
    ('坡道横档', 'PROTO_yard_00_-1_-1', (-13, -7, -31.1, -14.9), (.2, 5.), 5.1, (0x926f4c,), .065, 15),
    ('坡道脚', 'PROTO_yard_00_-1_-1', (-13, -7, -32.2, -31.8), (-.05, .05), .2, (0xe8b958,), .070, 1),
    ('屋门槛条', 'BLD_(repair|bond)_LowWalls/YardKit', None, (.12, .14), .17, (0xd5a84e,), .125, 4),
    ('屋里的纸笔', 'Yard interiors / (repair|bond) / work traces', None, (.2, .24), .40, (0xc7b18a, 0x4d3d2f), .15, 2),
    ('维修棚爬梯', 'BLD_repair', (-56., -54.2, -.7, 1.95), (.14, 2.7), 2.8, (), .15, 6),
    ('地磅', 'Yard pocket ground / coal', (-72.6, -65.8, 8.2, 11.8), (-.01, .17), .2, (0x84988d, 0x394946, 0xc3a04f), .135, 25),
    ('排水沟盖', 'gutters drains and joints', None, (0., .12), .14, (), .085, 32),
    ('检修点警示条', 'Yard pocket ground / drain', (-60, 60, 40.8, 41.2), (.06, .08), .1, (0xd9c69a, 0xc3a04f), .06, 1),
    ('检修点货箱', '北桥下排水检修点', (-17.6, -14.4, 41.4, 44.5), (.06, 3.), 3.5, (), .07, 3),
    ('钢卷一', 'bonded steel & fork slots', (6.5, 7.7, 18.1, 19.5), (.65, 1.7), 1.9, (), .45, 1),
    ('钢卷二', 'bonded steel & fork slots', (6.5, 7.7, 20.5, 21.9), (.75, 1.7), 1.8, (), .53, 1),
    ('货箱上的灯牌', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (-33.2, -30.8, 31.7, 34.3), (1.395, 3.), 3.3, (), .15, 7),
    ('货箱上的灯牌', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (30.8, 33.2, 31.7, 34.3), (1.395, 3.), 3.3, (), .15, 7),
    ('货箱', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (-61.4, -58.6, 32.6, 35.4), (.35, 1.395), 1.5, (), .08, 10),
    ('货箱', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (-33.2, -30.8, 31.7, 34.3), (.35, 1.395), 1.5, (), .08, 10),
    ('货箱', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (30.8, 33.2, 31.7, 34.3), (.35, 1.395), 1.5, (), .08, 10),
    ('货箱', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (54.6, 57.4, 19.6, 22.4), (.35, 1.395), 1.5, (), .08, 10),
    ('货箱', r'Node_57/Mesh_|Sealed freight|physical cargo classes|awning\w_Roof/Mesh_4', (59.6, 62.4, 41.6, 44.4), (.35, 1.395), 1.5, (), .08, 10),
    ('司机室的床铺', 'Yard interiors / signal / (furniture and work|work traces)', (-14.9, -13.5, -12.5, -10.6), (5.5, 6.), 6.3, (), .14, 4),
    ('布包上的木箱', r'Node_57/Mesh_', (-46.6, -44.3, 40.2, 41.6), (2.3, 2.8), 2.9, (), .02, 9),
    ('布包上的写字板', r'Node_57/Mesh_', (-44.1, -43.2, 40.4, 41.6), (2.35, 2.45), 2.6, (), .10, 1),
    ('洗手间的名牌', 'shelves sinks and pressure equipment', (-62.1, -59.5, -20.5, -20.35), (1.6, 1.9), 2.1, (), (0, 0, .07), 2),
    ('抽屉上的标签和拉手', 'Yard interiors / signal / furniture and work', (-6.30, -6.25, -4.85, -4.40), (5.4, 6.95), 7., (), (.08, 0, 0), 16),
    ('工具箱上的圆钮', r'Node_57/Mesh_43', (53.3, 53.5, -7.3, -7.1), (.85, .92), 1., (), .165, 1),
    ('布包上的标签', 'dunnage & wrapped bales', (-33.6, -32.4, 19.38, 19.42), (.7, .8), 1.2, (), (0, 0, .055), 1),
    ('车棚横梁', 'PROTO_scatter_01', None, (5.5, 5.6), 5.7, (0x5b6256,), .125, 21),
]


def seat(items, log=print):
    """源场景里有一批件悬着几公分到几十公分，有一批地面件比人踩的面高出一截，脚会陷进去。按上面那张表落座，哪条认不全就停下来。"""
    n = [0] * len(SEATS)
    for i in items:
        if i['vehicle']:
            continue
        todo = [k for k, q in enumerate(SEATS) if re.search(q[1], i['node'])]
        if 'BLD_signal_LowWalls/Mesh_4_Low' in i['node']:             # 楼板：顶面跟着地板压下来，底面不动
            P = i['P']
            P[(P[:, :, 1] > 5.30) & (P[:, :, 1] < 5.36) & (i['code'] == 0x926f4c)[:, None], 1] -= CAB
        if not todo:
            continue
        lab, lo, hi = components([i])
        first = np.zeros(len(lo), 'i8')
        first[lab] = i['code']
        moved = np.zeros(len(lo), bool)
        for k in todo:
            _, _, box, (y0, y1), top, codes, drop, _ = SEATS[k]
            m = (lo[:, 1] > y0) & (lo[:, 1] < y1) & (hi[:, 1] < top) & ~moved
            if box:
                m &= (lo[:, 0] > box[0]) & (hi[:, 0] < box[1]) & (lo[:, 2] > box[2]) & (hi[:, 2] < box[3])
            if codes:
                m &= np.isin(first, codes)
            i['P'][m[lab]] += np.array(drop if isinstance(drop, tuple) else (0., -drop, 0.))
            moved |= m
            n[k] += int(m.sum())
    bad = ['%s（要 %d 认出 %d）' % (q[0], q[7], c) for q, c in zip(SEATS, n) if c < q[7]]
    if bad:
        raise RuntimeError('落座表没认全：源场景变了，核对 SEATS：' + '、'.join(bad))
    log('seat: ' + '、'.join('%s %d' % (q[0], c) for q, c in zip(SEATS, n)))


def containers(items):
    """东北角的保税集装箱：旧贴图把箱顶印成了带缝线的篷布。箱体大面拆出来不贴图，按瓦楞钢板走，箱顶颜色提到晒旧的铁路绿。"""
    out = []
    for i in items:
        if 'bonded steel' not in i['node'] or not (i['tex'] or '').endswith('Image_2_002'):
            out.append(i)
            continue
        lab, lo, hi = components([i])
        s = (hi - lo)[lab]
        m = np.isin(i['code'], (0x374749, 0x577578)) & (np.maximum(s[:, 0], s[:, 2]) > 4)
        if not m.any():
            out.append(i)
            continue
        cut = lambda q: {k: i[k][q] for k in ('P', 'T', 'lin', 'alpha', 'code')}
        steel = {**i, **cut(m), 'tex': None, 'mat': 'container'}
        steel['lin'] = np.repeat(s2l(np.where((steel['code'] == 0x374749)[:, None], [.365, .455, .400], [.341, .459, .470]))[:, None], 3, 1)
        steel['cls'] = np.full(int(m.sum()), mt.SHEET, 'i8')
        out += [{**i, **cut(~m)}, steel]
    return out


# ---------------------------------------------------------------- 栅格
@njit(cache=True)
def _raster(T, x0, z0, cell, nx, nz, H, ymin, ymax):
    """三角形顶面最高点落到格子上。"""
    for k in range(len(T)):
        ax, ay, az = T[k, 0]
        bx, by, bz = T[k, 1]
        cx, cy, cz = T[k, 2]
        d = (bz - cz) * (ax - cx) + (cx - bx) * (az - cz)
        i0, i1 = int((min(ax, bx, cx) - x0) / cell), int((max(ax, bx, cx) - x0) / cell)
        j0, j1 = int((min(az, bz, cz) - z0) / cell), int((max(az, bz, cz) - z0) / cell)
        thin = abs(d) < 1e-9
        for j in range(max(j0, 0), min(j1, nz - 1) + 1):
            for i in range(max(i0, 0), min(i1, nx - 1) + 1):
                px, pz = x0 + (i + .5) * cell, z0 + (j + .5) * cell
                if thin:
                    y = max(ay, by, cy)
                else:
                    u = ((bz - cz) * (px - cx) + (cx - bx) * (pz - cz)) / d
                    v = ((cz - az) * (px - cx) + (ax - cx) * (pz - cz)) / d
                    e = -.35 * cell / (abs(d) ** .5 + cell)
                    if u < e or v < e or 1 - u - v < e:
                        continue
                    y = u * ay + v * by + (1 - u - v) * cy
                if ymin <= y <= ymax and y > H[j, i]:
                    H[j, i] = y


class Field:
    def __init__(self, T, box=(-128, -112, 128, 112), cell=.25, ymin=-9., ymax=1e3, empty=np.nan):
        self.x0, self.z0, self.cell = box[0], box[1], cell
        self.nx, self.nz = int((box[2] - box[0]) / cell), int((box[3] - box[1]) / cell)
        self.H = np.full((self.nz, self.nx), -1e9, 'f4')
        _raster(np.ascontiguousarray(T, 'f8'), self.x0, self.z0, cell, self.nx, self.nz, self.H, ymin, ymax)
        self.empty = empty

    def at(self, x, z):
        i, j = int((x - self.x0) / self.cell), int((z - self.z0) / self.cell)
        if not (0 <= i < self.nx and 0 <= j < self.nz) or self.H[j, i] < -1e8:
            return self.empty
        return float(self.H[j, i])


# ---------------------------------------------------------------- 归类、磨损边距、顶点流
def finish(items, log=print):
    """物件走棱边分析。返回顶点流、索引、每个三角形所属 item 下标。"""
    t = time.time()
    P = np.concatenate([i['P'] for i in items])
    n = np.array([len(i['P']) for i in items])
    owner = np.repeat(np.array([i['rec'] for i in items], 'i8'), n)
    which = np.repeat(np.arange(len(items)), n)
    code = np.concatenate([i['code'] for i in items])
    keys = np.unique([i['mat'] for i in items], return_inverse=True)[1]
    info = sf.analyse(P, owner, code * 4096 + keys[which])
    fa = info['farea'][info['face']]
    cls = np.empty(len(P), 'i8')
    a = 0
    for i in items:
        b = a + len(i['P'])
        cls[a:b] = i['cls'] if 'cls' in i else mt.classify(i['node'], i['info'], i['tex'], code[a:b], info['g'][a:b, 1], info['area'][a:b], fa[a:b], None if i['vehicle'] else i['P'][:, :, 1].mean(1))
        if 'window' in i:
            cls[a:b][i['window']] = mt.WINDOW
        a = b
    uvm, seed = sf.metric(P, info, mt.uv_mode(cls), 0)
    lo = np.full((len(info['farea']), 2), 1e9)
    np.minimum.at(lo[:, 0], info['face'], uvm[:, :, 0].min(1))
    np.minimum.at(lo[:, 1], info['face'], uvm[:, :, 1].min(1))
    uvm = uvm - (np.floor(lo / 5.12) * 5.12)[info['face']][:, None]
    lin = np.concatenate([i['lin'] for i in items])
    textured = np.repeat(np.array([bool(i['tex']) for i in items]), n)
    tamed = mt.tame(lin.reshape(-1, 3).astype('f4'), np.repeat(cls, 3)).reshape(-1, 3, 3)
    C = np.concatenate([l2s(np.where(textured[:, None, None], lin, tamed)), np.concatenate([i['alpha'] for i in items])[:, :, None]], -1)
    S, I = sf.pack(P, info['normal'], np.concatenate([i['T'] for i in items]), C, info, uvm, cls, seed, np.ones((len(P), 3)))
    log('finish: %d 三角 %d 顶点 %.1fs' % (len(P), len(S['P']), time.time() - t))
    return S, I, which, cls


def finish_leaves(leafy):
    """植被：一片叶子四个点，法线朝外圆，顶点色 alpha 存随风幅度。返回顶点流、索引、每个三角形自己投不投影（草不投，树冠有专门的影子轮廓）。"""
    Q = np.concatenate([q[0] for q in leafy])
    m = len(Q)
    N = np.concatenate([q[1] for q in leafy])
    tone = np.concatenate([q[2] for q in leafy])
    light = np.concatenate([q[3] for q in leafy])
    casts = np.concatenate([np.full(len(q[0]), q[4] == mt.LEAF) for q in leafy])
    sway = np.concatenate([q[5] if q[5].ndim == 2 else np.repeat(q[5][:, None], 4, 1) for q in leafy])      # 布料按顶点给，草叶按片给
    rgb = np.stack([(tone >> 16) & 255, (tone >> 8) & 255, tone & 255], 1) / 255.
    c = np.clip(l2s(s2l(rgb) * light[:, None]), 0, 1)
    C = np.concatenate([np.repeat(c, 4, 0), np.clip(sway, 0, 1).reshape(-1, 1)], 1)
    I = (np.arange(m)[:, None] * 4 + np.array([[0, 2, 1, 0, 3, 2]])).reshape(-1, 3)
    P = Q.reshape(-1, 3)
    good = np.linalg.norm(np.cross(P[I[:, 1]] - P[I[:, 0]], P[I[:, 2]] - P[I[:, 0]]), axis=1) > 1e-8        # 叶尖收成一点的那半片
    return dict(P=P.astype('f4'), N=N.reshape(-1, 3).astype('f4'), C=C.astype('f4')), I.astype('i4')[good], np.repeat(casts, 2)[good]


def divide(T, x0, x1, z0, z1):
    """沿一个矩形把地坪三角切成里外两份。整块站场只有十来个大三角，顶点正好落在图幅边上：按「整个三角在不在里面」分，会全部归到站外那张粗图。"""
    away = []
    for axis, value, sign in ((0, x0, 1.), (0, x1, -1.), (2, z0, 1.), (2, z1, -1.)):
        d = sign * (T[:, :, axis] - value)
        whole, none = (d >= -1e-6).all(1), (d <= 1e-6).all(1)
        away.append(T[none & ~whole])
        kept = [T[whole]]
        for t, q in zip(T[~whole & ~none], d[~whole & ~none]):
            near, far = [], []
            for k in range(3):
                a, b, u, v = t[k], t[(k + 1) % 3], q[k], q[(k + 1) % 3]
                (near if u >= 0 else far).append(a)
                if (u > 0) != (v > 0) and u != v:
                    p = a + (b - a) * (u / (u - v))
                    near.append(p)
                    far.append(p)
            for part, into in ((near, kept), (far, away)):
                if len(part) > 2:
                    into.append(np.array([[part[0], part[i], part[i + 1]] for i in range(1, len(part) - 1)]))
        T = np.concatenate(kept)
    area = lambda P: np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / 2
    T, away = (P[area(P) > 1e-7] for P in (T, np.concatenate(away)))
    return T, away


def finish_ground(T):
    """地坪面：按位置合点、面积加权平滑法线（夹角 40° 以内）。"""
    g = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    a = np.linalg.norm(g, axis=1)
    T, g = T[a > 1e-9], g[a > 1e-9]
    n = g / np.linalg.norm(g, axis=1)[:, None]
    tilt = np.rint(n[:, 1] * 2)                                      # 立面和平面分开平滑
    q = np.rint(np.concatenate([T.reshape(-1, 3) * 500, np.repeat(tilt, 3)[:, None]], 1)).astype('i8')
    _, first, inv = np.unique(q, axis=0, return_index=True, return_inverse=True)
    inv = inv.reshape(-1)
    N = np.zeros((len(first), 3))
    np.add.at(N, inv, np.repeat(g, 3, 0))
    N /= np.maximum(np.linalg.norm(N, axis=1), 1e-9)[:, None]
    return dict(P=T.reshape(-1, 3)[first].astype('f4'), N=N.astype('f4')), inv.reshape(-1, 3).astype('i4')


def underfoot(T, X=100, Z=84):
    """看得见的地面每格一米的平均高度（没有地面的格是 NaN），行按构建器的走法排：第 j 行是 Unity 的 z = Z - j。地面碰撞照它抬，脚才不会陷进道砟。"""
    F = Field(T, box=(-X - .5, -Z - .5, X + .5, Z + .5), cell=.125, ymax=60.)
    H = F.H.reshape(2 * Z + 1, 8, 2 * X + 1, 8).transpose(0, 2, 1, 3).reshape(2 * Z + 1, 2 * X + 1, 64)
    seen = H > -1e8
    n = seen.sum(2)
    return np.where(n > 32, np.where(seen, H, 0.).sum(2) / np.maximum(n, 1), np.nan)[::-1].astype('f4')


# ---------------------------------------------------------------- 总装
def build(dump, layout_path, splat, log=print):
    t = time.time()
    layout = json.load(open(layout_path, encoding='utf-8'))
    items = read(dump)
    relocate(items)
    plaques(items)
    yard = np.array([(q[0], -q[-1]) for q in layout['land']])
    fences = screens(layout)
    keep, ground, rocks, bushes, pines, troughs, crates, bays = cull(items, yard, fences, log)
    keep = containers(keep)
    seat(keep, log)
    outset(keep, yard, log=log)
    keep = cuts.rooms(keep, log)
    keep = cuts.regroup(keep, log)
    keep = mast(keep)
    cuts.seal(keep, log)
    keep = mv.cars(keep, components)
    mv.arms(keep)
    points = mv.lenses(keep)
    keep = skyline(keep, log)
    static = np.concatenate([i['P'] for i in keep if not i['vehicle']])
    land = Field(np.concatenate(sum(ground.values(), [])), ymax=60., empty=0.)
    top = static[:, :, 1].max(1)
    low = static[:, :, 1].min(1)
    tall = Field(static[(top > .7) & (low < 2.2)], cell=.25, ymin=.55, ymax=3.2)
    body = Field(static[(top > .07) & (low < 2.4)], cell=.125, ymin=-3., ymax=1e3)
    ground_h = Field(np.concatenate(sum(ground.values(), [])), cell=.125, ymax=60., empty=0.)
    occupied = (body.H > np.maximum(ground_h.H, -8) + .06).astype('u1')
    free = cv2.distanceTransform(1 - occupied, cv2.DIST_L2, 5) * .125
    wall = cv2.distanceTransform((tall.H < -1e8).astype('u1'), cv2.DIST_L2, 5) * .25

    def look(F, G, x, z, empty):
        i, j = int((x - F.x0) / F.cell), int((z - F.z0) / F.cell)
        return G[j, i] if 0 <= i < F.nx and 0 <= j < F.nz else empty
    blocked = lambda x, z, r: look(body, free, x, z, 0.) < r or any(a - r < x < c + r and b - r < z < d + r for a, b, c, d in POOLS) or gd.off_relief(x, -z) < 1.7 + r
    covered = lambda x, z: look(tall, wall, x, z, 9.) < 1.15
    HH, HW = splat.shape[:2]

    def splat_at(x, z):
        i, j = int((x - gd.X0) / gd.SX * HW), int((z - gd.Z0) / gd.SZ * HH)
        return splat[min(max(j, 0), HH - 1), min(max(i, 0), HW - 1)].astype('f4') / 255
    roofs = np.concatenate([i['P'] for i in keep if 'BLD_bond_Roof' in i['node']])
    roof = Field(roofs, box=(36, 4, 66, 30), cell=.1, empty=5.)
    kit = Kit(layout, None)
    kit.tracks()
    kit.lever()
    kit.board()
    kit.relief()
    kit.crossings()
    spans = kit.boundary(covered)
    kit.booms()
    kit.chain([(29.75, -52.79), (31., -51.), (39.9, -49.33)])       # 接客亭木台：沿站界线拦，人停在哪儿链条就在哪儿
    points += kit.gates()
    kit.repeaters()
    kit.rocks(rocks)
    kit.troughs(troughs)
    kit.ramp()
    bridge.build(kit)
    kit.coal()
    kit.old()
    kit.screens(fences)
    kit.garden()
    kit.laundry()
    kit.warehouse()
    covers = [dict(rec=i['rec'], P=i['P'][i['code'] == 0xa8a391]) for i in keep if (i['code'] == 0xa8a391).any() and not i['vehicle']]
    kit.lash([(a, b) for a, b in zip(*components(covers)[1:]) if max(b[0] - a[0], b[2] - a[2]) > 2.])
    kit.crates(crates)
    kit.fibre(bays)
    kit.skylights()
    kit.rivets()
    kit.debris(splat_at, blocked)
    kit.roofs(roof.at)
    kit.supports(land.at)
    grown = kit.plants(bushes, pines, splat_at, land.at, blocked)
    kit.clear_deck()
    log('kit: 补边界 %d 段 %.0f m；树 %d 灌木 %d 草丛 %d；%.1fs' % (len(spans), sum(np.linalg.norm(b - a) for a, b, _ in spans), *grown, time.time() - t))
    plain = dict(floats={}, colors={}, tex={}, st={})
    for k, ((node, mat), parts) in enumerate(kit.solid.items()):
        P = np.concatenate([p[0] for p in parts])
        code = np.concatenate([p[1] for p in parts])
        rgb = np.stack([(code >> 16) & 255, (code >> 8) & 255, code & 255], 1) / 255.
        keep.append(dict(node=node, rec=100000 + k, mat='kit:' + mat, info=plain, tex='lastshift_signs' if mat == 'signs' else None, P=P, T=np.concatenate([p[3] for p in parts]),
                         lin=np.repeat(s2l(rgb)[:, None], 3, 1), alpha=np.ones((len(P), 3)), code=code, cls=np.concatenate([p[2] for p in parts]), vehicle=False, matrix=np.eye(4)))
    for i in keep:
        for a, b in RECOLOUR.items():
            m = i['code'] == a
            if m.any():
                i['lin'][m] = s2l(np.array([(b >> 16) & 255, (b >> 8) & 255, b & 255]) / 255.)
    for node, T in kit.ground.items():
        ground[node] += T
    ties = [i['P'][i['cls'] == mt.TIMBER] for i in keep if 'Permanent way' in i['node'] and 'cls' in i]                      # 枕木露出道砟 6 cm，算进平均高度，踩哪儿都只差三四公分
    walk = underfoot(np.concatenate(sum(ground.values(), []) + ties))
    # 地坪按图分两份：落在站内那张图里的用 2 cm 的，其余用站外 8 cm 的
    inner, outer = defaultdict(list), []
    for node, parts in ground.items():
        T = np.concatenate(parts)
        near, far = divide(T, gd.X0 + .06, gd.X0 + gd.SX - .06, gd.Z0 + .06, gd.Z0 + gd.SZ - .06)
        if len(near):
            inner[node].append(near)
        if len(far):
            outer.append(far)
    plan = lambda P: np.abs(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])[:, 1]).sum() / 2
    fine, want = sum(plan(p) for v in inner.values() for p in v), cv2.contourArea(yard.astype('f4').reshape(-1, 1, 2))
    if fine < want * .98:
        raise RuntimeError('站场地坪没用上细图：%.0f / %.0f 平方米' % (fine, want))
    return dict(items=keep, points=points, layout=layout, leafy=kit.leafy, shade=kit.shade, ground={k: np.concatenate(v) for k, v in inner.items()}, outer=np.concatenate(outer), spans=spans, walk=walk)
