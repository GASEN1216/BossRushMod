# -*- coding: utf-8 -*-
"""会动、会亮的件：进路信号臂、机车和车皮的轮对、机车连杆、各处信号灯珠。

原型里信号臂随道岔抬落、灯珠随状态变色，导出成场景包以后全冻在一个姿势上。这里把它们从大块网格里摘出来：
带转轴的单独成件（item['part'] = 名字 + 转轴），运行时按名字取；灯珠改成熄着的暗玻璃，位置记进 points，由运行时点亮。
"""
from __future__ import annotations

import re

import numpy as np

from . import materials as mt

s2l = lambda c: np.where(np.asarray(c) <= .04045, np.asarray(c) / 12.92, ((np.asarray(c) + .055) / 1.055) ** 2.4)

WEST_ARMS = r'repeater platformW [01]|Beside canopies/(Mesh_0\.162[45]|Mesh_1\.00[78])$'       # 西台那两只：杆子接高时要一起抬（assemble.mast）
# 名字 _W 是西线那只，_E 是东线那只；导出时的姿势 = 西线放行（_W 抬 0.62 弧度，_E 垂 0.12 弧度）
ARMS = [
    ('Arm top_W', r'raised route arm 0', (1.35, 12.15, -8.24)), ('Arm top_E', r'raised route arm 1', (4.45, 12.15, -8.24)),
    ('Arm nose_W', r'loco017_Roof/(Mesh_0\.1618|Mesh_0\.1619|Mesh_1\.006)_', (.25, 6.08, -10.58)), ('Arm nose_E', r'loco017_Roof/(Mesh_0\.1620|Mesh_0\.1621|Mesh_1\.001)_', (3.35, 6.08, -10.58)),
    ('Arm south_W', r'South repeater 0', (-7.49, 3.13, -44.43)), ('Arm south_E', r'South repeater 1', (-7.11, 3.13, -44.43)),
    ('Arm platE_W', r'repeater platformE 0', (38.0, 5.75, 40.27)), ('Arm platE_E', r'repeater platformE 1', (38.4, 5.75, 40.27)),
    ('Arm platW_W', r'repeater platformW 0|Beside canopies/(Mesh_0\.1624|Mesh_1\.007)$', (-38.4, 6.60, 40.27)), ('Arm platW_E', r'repeater platformW 1|Beside canopies/(Mesh_0\.1625|Mesh_1\.008)$', (-38.0, 6.60, 40.27)),
]
# 灯珠：旧包里全是白塑料球
LENSES = [(r'loco017_Roof/Mesh_16\.00[1-4]_', 'route'), (r'loco017_Roof/Mesh_5\.00[12]_', 'route'), (r'buzzer and service steam/LSYI_17/Mesh_68', 'device'), (r'VIS_yard/LSYI_89/Mesh_12\.004$', 'cab')]
CARS = ('31 hood shunter', 'Sealed sundries', 'Twin coil bolster', 'Green brake van', 'Twin coil bolster.001')


def arms(items):
    for i in items:
        if i['vehicle']:
            continue
        for name, rule, pivot in ARMS:
            if re.search(rule, i['node']):
                i['part'] = dict(name=name, pivot=pivot)


def lenses(items):
    """灯珠改成暗玻璃；返回 [(名字, 中心, 半径)]。"""
    out = []
    for i in items:
        if 'PROTO_yard_02' in i['node'] and (i['code'] == 0xfff0b1).all():             # 工灯灯罩底下的灯片：旧包里从来不亮
            i['mat'], i['cls'] = 'kit:lamp', np.full(len(i['P']), mt.PLAIN, 'i8')
        if re.search(r'BLD_(bond|repair|signal)', i['node']) and not i['vehicle']:       # 三栋屋的窗玻璃夜里透出灯光
            m = i['code'] == 0x557c81
            if m.any():
                i['window'] = m
        for rule, kind in LENSES:
            if not re.search(rule, i['node']):
                continue
            q = i['P'].reshape(-1, 3)
            c, r = (q.min(0) + q.max(0)) / 2, float(np.ptp(q, axis=0).max() / 2)
            i['cls'] = np.full(len(i['P']), mt.GLASS, 'i8')
            i['lin'] = np.full_like(i['lin'], .022)
            name = dict(route='route_%s_%d' % ('W' if c[0] < 2.9 - (1.1 if c[1] < 9 else 0) else 'E', len(out)), device='steam' if abs(c[0] + 31.65) < .3 else 'buzzer' if c[1] > 1.2 else 'panel', cab='cab')[kind]
            out.append((name, c, r))
    return out


def _split(i, m, **more):
    q = {**i, **{k: i[k][m] for k in ('P', 'T', 'lin', 'alpha', 'code')}, **more}
    if 'cls' in i:
        q['cls'] = i['cls'][m]
    return q


def _ribs(x, y, z, r):
    """车皮的轮子是光盘，转起来看不出：轮辐面上加六道筋。"""
    from .kit import box, rot
    parts = []
    for s in (-1, 1):
        for k in range(6):
            a = k * np.pi / 3
            parts.append(box((s * x, y + np.cos(a) * r * .60, z + np.sin(a) * r * .60), (.035, r * .52, .055), rot(0, a)))
    return np.concatenate(parts)


def _digits(text, x, y, z, high, wide, stroke, thick):
    """车顶上刷的大号码：七段字形，读的方向朝车头。"""
    from .kit import box
    bars = dict(t=(0, 1, 1, 0), m=(0, 0, 1, 0), b=(0, -1, 1, 0), p=(1, .5, 0, 1), q=(1, -.5, 0, 1), r=(-1, .5, 0, 1), s=(-1, -.5, 0, 1))
    shape = {'0': 'tbpqrs', '1': 'pq', '2': 'tmbps', '3': 'tmbpq', '7': 'tpq'}
    out = []
    for k, ch in enumerate(text):
        cx = x + k * (wide + stroke * 1.5)
        for name in shape[ch]:
            u, v, flat, _ = bars[name]
            u = 0 if ch == '1' else u
            span = wide * .62 if ch == '3' and name == 'm' else wide                                    # 3 中间那一横短一截，不然像倒过来的 E
            at = (cx + u * (wide - stroke) / 2 + (wide - span) / 2, y + thick / 2, z + v * (high - stroke) / 2)
            out.append(box(at, (span if flat else stroke, thick, stroke if flat else high / 2 + stroke / 2 - .002)))
    return np.concatenate(out)


def _engine_top(item, make):
    """机车是全图最常看的活物，镜头又从上往下：发动机罩顶和司机室顶原来各是一整块平面，补上检修门、铆边、喇叭、通风箱和排烟熏黑的漆。"""
    from .kit import box, cyl
    P, code = item['P'], item['code']
    n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
    top = (code == 0xc15b40) & (P[:, :, 1].min(1) > 2.47) & (n[:, 1] > 0)
    if top.sum() != 2:
        raise RuntimeError('机车罩顶没认出来：%d' % top.sum())
    for k in ('P', 'T', 'lin', 'alpha', 'code'):
        item[k] = item[k][~top]
    if 'cls' in item:
        item['cls'] = item['cls'][~top]
    roof = item['code'] == 0x744b37
    roof &= item['P'][:, :, 1].min(1) > 3.6
    item['lin'][roof] = s2l(np.array([.255, .305, .290]))
    item['code'][roof] = 0x414e4a

    # 罩顶：一格一格的漆面，烟囱后面熏黑、两边沾灰、中间晒旧
    xs, zs = np.linspace(-1.34, 1.34, 13), np.linspace(-1.21, 4.48, 27)
    X, Z = np.meshgrid(xs, zs)
    r = np.random.default_rng(31)
    noise = r.normal(0, 1, X.shape)
    dz = Z - 1.15
    soot = .88 * np.exp(-((X + .43) / np.where(dz < 0, .42 - .10 * dz, .40)) ** 2 - (dz / np.where(dz < 0, 1.75, .48)) ** 2)
    edge = np.clip((np.abs(X) - .95) / .40, 0, 1) ** 2 * .34 + np.clip((Z - 3.9) / .6, 0, 1) * .10
    base = np.array([.640, .235, .165]) * (1 + .055 * noise)[..., None]
    c = base + (np.array([.50, .40, .29]) - base) * np.clip(edge + .05 * noise, 0, 1)[..., None]
    c = c + (np.array([.105, .098, .092]) - c) * np.clip(soot + .04 * noise * (soot > .05), 0, 1)[..., None]
    G = np.stack([X, np.full_like(X, 2.48), Z], -1)
    a, b, d, e = G[:-1, :-1].reshape(-1, 3), G[:-1, 1:].reshape(-1, 3), G[1:, 1:].reshape(-1, 3), G[1:, :-1].reshape(-1, 3)
    ca, cb, cd, ce = c[:-1, :-1].reshape(-1, 3), c[:-1, 1:].reshape(-1, 3), c[1:, 1:].reshape(-1, 3), c[1:, :-1].reshape(-1, 3)
    skin = np.concatenate([np.stack([a, e, d], 1), np.stack([a, d, b], 1)])
    tint = np.concatenate([np.stack([ca, ce, cd], 1), np.stack([ca, cd, cb], 1)])
    out = [make(skin, 0xa33c2a, mt.PAINT, s2l(np.clip(tint, 0, 1)))]
    add = lambda T, code, cls: out.append(make(T, code, cls))
    for s in (-1, 1):
        add(box((s * .60, 2.490, 2.66), (1.02, .026, 1.62)), 0x9c3d2b, mt.PAINT)                         # 检修门
        add(box((s * .60, 2.505, 2.66), (.80, .016, 1.38)), 0xa94631, mt.PAINT)
        for z in (2.12, 2.66, 3.20):
            add(cyl((s * 1.135, 2.505, z - .10), (s * 1.135, 2.505, z + .10), .026, n=7), 0x3a4243, mt.IRON)
        add(box((s * .145, 2.52, 2.66), (.035, .035, .30)), 0xc9a86a, mt.STEEL)
        add(cyl((s * 1.02, 2.48, .62), (s * 1.02, 2.56, .62), .13, .12, 12), 0x3a4243, mt.IRON)            # 砂箱口
        add(cyl((s * 1.02, 2.48, -.72), (s * 1.02, 2.56, -.72), .13, .12, 12), 0x3a4243, mt.IRON)
        add(box((s * 1.30, 2.50, 1.64), (.045, .05, 5.6)), 0x7f3324, mt.PAINT)                            # 罩边压条
    add(box((0, 2.505, 2.66), (.10, .05, 1.70)), 0x5a2a20, mt.PAINT)
    for z in (1.70, 3.56, -.42 - .6):
        add(box((0, 2.492, z), (2.56, .024, .055)), 0x7f3324, mt.PAINT)
    add(cyl((-.43, 2.48, 1.15), (-.43, 2.53, 1.15), .36, .33, 18), 0x2b2f30, mt.IRON)                     # 排气管座
    add(cyl((.55, 2.48, 1.15), (.55, 2.70, 1.15), .15, .15, 14), 0x4a5552, mt.IRON)                       # 进气蘑菇头
    add(cyl((.55, 2.70, 1.15), (.55, 2.77, 1.15), .27, .15, 14), 0x59655f, mt.IRON)
    for x, z, w, d in ((0, 3.645, 1.66, .06), (0, 4.415, 1.66, .06), (-.80, 4.03, .06, .83), (.80, 4.03, .06, .83)):
        add(box((x, 2.575, z), (w, .05, d)), 0x3a4243, mt.IRON)                                             # 散热栅的框
    # 司机室顶：两道压条、通风箱、风喇叭、警示灯、车号
    for z in (-3.72, -1.30):
        add(box((0, 3.797, z), (2.84, .036, .08)), 0x36423f, mt.PAINT)
    add(box((.82, 3.86, -2.52), (.78, .16, .96)), 0x6f7a72, mt.ZINC)
    add(box((.82, 3.955, -2.52), (.90, .035, 1.08)), 0x7e8a81, mt.ZINC)
    for s in (-1, 1):
        add(cyl((-.95 + s * .12, 3.90, -1.62), (-.95 + s * .12, 3.93, -1.12 + s * .05), .035, .095, 12), 0xb89352, mt.STEEL)
    add(box((-.95, 3.83, -1.52), (.36, .10, .12)), 0x3a4243, mt.IRON)
    add(cyl((0, 3.78, -1.52), (0, 3.84, -1.52), .13, .13, 12), 0x3a4243, mt.IRON)
    add(cyl((0, 3.84, -1.52), (0, 3.97, -1.52), .10, .055, 12), 0xd58a2c, mt.PLAIN)
    add(_digits('31', -1.02, 3.781, -2.52, 1.16, .60, .155, .012), 0xd9c08a, mt.PAINT)
    return out


def cars(items, components):
    """列车五节车：轮对、连杆从车身里分出来。轮对绕车轴转；连杆只平移，转轴记的是曲柄销的位置。"""
    out = []
    for car in CARS:
        mine = [i for i in items if i['vehicle'] and i['node'].split('/')[2] == car]
        lab, lo, hi = components(mine)
        size, mid, n = hi - lo, (lo + hi) / 2, np.bincount(lab)
        engine = car == CARS[0]
        axles = []
        for k in sorted(np.flatnonzero((n >= 40) & (size[:, 1] > (.9 if engine else .25)) & (np.abs(size[:, 1] - size[:, 2]) < .06 * size[:, 1]) & (size[:, 0] < .35) & (mid[:, 1] < 1.2)), key=lambda k: -size[k, 1]):
            if not any(abs(a[0] - mid[k, 1]) < .06 and abs(a[1] - mid[k, 2]) < .06 for a in axles):
                axles.append((mid[k, 1], mid[k, 2], size[k, 1] / 2))
        axles.sort(key=lambda a: a[1])
        if len(axles) != (3 if engine else 4):
            raise RuntimeError('轮对没认全：%s %s' % (car, axles))
        owner = np.full(len(lo), -1)
        for k, (y, z, r) in enumerate(axles):
            m = np.maximum(np.abs(lo[:, 1] - y), np.abs(hi[:, 1] - y)) <= r * 1.03
            m &= np.maximum(np.abs(lo[:, 2] - z), np.abs(hi[:, 2] - z)) <= r * 1.03
            owner[m] = k
        a = 0
        for i in mine:
            L = lab[a:a + len(i['P'])]
            a += len(i['P'])
            if engine and 'LSYI_93' in i['node']:                       # 连杆连同曲柄销：整件跟着销子画圆
                s = 1 if i['P'][:, :, 0].mean() > 0 else -1
                y, z = (axles[1][0] + .156, .256) if s > 0 else (axles[1][0] - .256, .156)
                out.append({**i, 'part': dict(name='Rod %s' % ('R' if s > 0 else 'L'), pivot=(0., y, z))})
                continue
            own = np.full(len(L), -1) if engine and 'LSYI_92' not in i['node'] else owner[L]
            for k in np.unique(own):
                m = own == k
                out.append(_split(i, m) if k < 0 else _split(i, m, part=dict(name='Axle %d' % k, pivot=(0., axles[k][0], axles[k][1]), spin=True)))
        if engine:
            hood = next(i for i in out if i.get('part') is None and i['node'].split('/')[2] == car and ((i['code'] == 0xc15b40) & (i['P'][:, :, 1].min(1) > 2.47)).any())
            blank = dict(floats={}, colors={}, tex={}, st={})
            out += _engine_top(hood, lambda P, code, cls, lin=None: dict(node=hood['node'], rec=hood['rec'], mat='kit:obj', info=blank, tex=None, P=P, T=np.zeros((len(P), 3, 2)),
                                                                         lin=np.broadcast_to(s2l(np.array([code >> 16 & 255, code >> 8 & 255, code & 255]) / 255.), (len(P), 3, 3)).copy() if lin is None else lin,
                                                                         alpha=np.ones((len(P), 3)), code=np.full(len(P), code), cls=np.full(len(P), cls, 'i8'), vehicle=True, matrix=np.eye(4)))
        if not engine:
            base = next(i for i in mine if i['tex'] and len(i['P']) > 100)
            face = max(hi[k][0] for k in np.flatnonzero(owner >= 0) if size[k, 1] > axles[0][2] * 1.4)
            for k, (y, z, r) in enumerate(axles):
                P = _ribs(face + .005, y, z, r * .78)
                t = len(P)
                out.append(dict(node=base['node'], rec=base['rec'], mat='kit:obj', info=dict(floats={}, colors={}, tex={}, st={}), tex=None, P=P, T=np.zeros((t, 3, 2)), lin=np.full((t, 3, 3), .11), alpha=np.ones((t, 3)),
                                code=np.full(t, 0x5c6a66), cls=np.full(t, mt.IRON, 'i8'), vehicle=True, matrix=np.eye(4), part=dict(name='Axle %d' % k, pivot=(0., y, z), spin=True)))
    names = set(CARS)
    return [i for i in items if not (i['vehicle'] and i['node'].split('/')[2] in names)] + out
