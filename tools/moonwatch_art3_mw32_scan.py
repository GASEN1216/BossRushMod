"""MW32 只读诊断：洪峰水面下超过 1 m、却不算急流的地方为什么不在导航里。

用法（仓库根目录）：
  $env:PYTHONPATH = "Build/MoonwatchArt3-1216/vendor"
  python -B -X utf8 tools/moonwatch_art3_mw32_scan.py [--tour ArtSource/Moonwatch/5.10-art-tour]

只读输入：巡图批次 export（格场、states.json、tree_48 / tree_49 / tree_21.glb）、navigation.json，
以及 docs/design/moonwatch-dam/verify/perf-kit/surge/ 下的 deep.csv、reach.csv。不写任何文件。

做的事：
1. 按 build_moonwatch_navigation 的 Conditions 编译各层条件格，与 navigation.json 的 conditionSets 逐条比对。
2. 从 States/flood/peak（tree_49.glb，材质 MW31 / MW317）与 seep/high（tree_21.glb，MW409）读水面三角，
   按格心取最高水面，与 deep.csv 里游戏显存读回的水面比对。
3. 照 MoonwatchConditions.Evaluate 求每个条件的 Open / Flooded；照 MoonwatchNavigation.InSurge
   （毫米整数、面内、1 m 高差）判 deep.csv、reach.csv 各点。
4. 全图重扫两类格：
   甲：可走、条件不算急流、洪峰水深 > 1 m —— 标进洪峰条件即可，不改平水可走性；
   乙：不可走（无导航面）、离可走格 ≤ 2 格（Unity 常驻空气墙 margin=ceil(0.30/step) 以内、没有墙的那圈）、
       洪峰水深 > 1 m —— 要让 InSurge 认，必须先在这里生出导航面。
"""
import argparse
import csv
import itertools
import json
import struct
import sys
from collections import Counter
from pathlib import Path

import numpy as np
from numba import njit
from scipy import ndimage as ndi

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT/'tools'))
import build_moonwatch_navigation as bnav  # noqa: E402
from moonwatch_conditions import Conditions  # noqa: E402

SURGE = ROOT/'docs/design/moonwatch-dam/verify/perf-kit/surge'
CT = {5120: 'i1', 5121: 'u1', 5122: '<i2', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


def glb_triangles(path, materials):
    """GLB 内选定材质的世界三角形，换成 (东, 上, 北)。"""
    blob = path.read_bytes()
    n = struct.unpack_from('<I', blob, 12)[0]
    doc = json.loads(blob[20:20+n])
    data = blob[20+n+8:20+n+8+struct.unpack_from('<I', blob, 20+n)[0]]

    def accessor(i):
        a = doc['accessors'][i]
        v = doc['bufferViews'][a['bufferView']]
        dt, nc = np.dtype(CT[a['componentType']]), NC[a['type']]
        start, stride = v.get('byteOffset', 0)+a.get('byteOffset', 0), v.get('byteStride', 0)
        if stride and stride != dt.itemsize*nc:
            raw = np.frombuffer(data, np.uint8, count=stride*a['count'], offset=start).reshape(a['count'], stride)
            return raw[:, :dt.itemsize*nc].copy().view(dt).reshape(a['count'], nc)
        return np.frombuffer(data, dt, count=a['count']*nc, offset=start).reshape(a['count'], nc)

    out = []
    for node in doc['nodes']:
        if 'mesh' not in node:
            continue
        m = np.array(node.get('matrix', np.eye(4).ravel(order='F')), float).reshape(4, 4, order='F')
        for prim in doc['meshes'][node['mesh']]['primitives']:
            if prim.get('mode', 4) != 4 or doc['materials'][prim['material']].get('name') not in materials:
                continue
            p = accessor(prim['attributes']['POSITION']).astype(float)
            p = (np.c_[p, np.ones(len(p))] @ m.T)[:, :3]
            idx = accessor(prim['indices']).ravel() if 'indices' in prim else np.arange(len(p))
            out.append(p[idx].reshape(-1, 3, 3))
    tri = np.concatenate(out)
    tri[..., 2] *= -1
    return tri


@njit
def _raster(tri, x0, z0, step, nx, nz, out):
    for k in range(tri.shape[0]):
        ax, ay, az = tri[k, 0, 0], tri[k, 0, 1], tri[k, 0, 2]
        bx, by, bz = tri[k, 1, 0], tri[k, 1, 1], tri[k, 1, 2]
        cx, cy, cz = tri[k, 2, 0], tri[k, 2, 1], tri[k, 2, 2]
        d = (bz-cz)*(ax-cx)+(cx-bx)*(az-cz)
        if abs(d) < 1e-12:
            continue
        i0 = max(0, int(np.floor((min(ax, bx, cx)-x0)/step-.5)))
        i1 = min(nx-1, int(np.ceil((max(ax, bx, cx)-x0)/step-.5)))
        j0 = max(0, int(np.floor((min(az, bz, cz)-z0)/step-.5)))
        j1 = min(nz-1, int(np.ceil((max(az, bz, cz)-z0)/step-.5)))
        for j in range(j0, j1+1):
            z = z0+(j+.5)*step
            for i in range(i0, i1+1):
                x = x0+(i+.5)*step
                u = ((bz-cz)*(x-cx)+(cx-bx)*(z-cz))/d
                v = ((cz-az)*(x-cx)+(ax-cx)*(z-cz))/d
                if u < -1e-6 or v < -1e-6 or 1-u-v < -1e-6:
                    continue
                y = u*ay+v*by+(1-u-v)*cy
                if y > out[j, i]:
                    out[j, i] = y


def water(tri, layer):
    out = np.full((layer['nz'], layer['nx']), -99.0)
    _raster(tri, float(layer['x']+layer['offset'][0]), float(layer['z']+layer['offset'][2]),
            float(layer['step']), layer['nx'], layer['nz'], out)
    return out


def evaluate(sets, selected):
    """MoonwatchConditions.Evaluate 的离线版。"""
    def matches(c, group=None, value=None):
        return any(all((value if t['group'] == group else selected[t['group']]) in t['states'] for t in b) for b in c)
    opened, flooded = np.zeros(len(sets), bool), np.zeros(len(sets), bool)
    opened[0] = True
    for i, c in enumerate(sets[1:], 1):
        groups = {t['group'] for b in c for t in b}
        base_only = all(any(t['group'] == 'flood' and 'base' in t['states'] and 'peak' not in t['states'] for t in b) for b in c)
        opened[i] = matches(c)
        flooded[i] = base_only or ('flood' in groups and matches(c, 'flood', 'base') and not matches(c, 'flood', 'peak')) \
            or ('seep' in groups and matches(c, 'seep', 'dry') and not matches(c, 'seep', 'high'))
    return opened, flooded


class Graph:
    def __init__(self, g):
        self.origin = np.array(g['origin'], float)
        self.size = g['tileSizeMM']
        self.tiles = {(t['x'], t['z']): (np.array(t['vertices'], np.int64).reshape(-1, 3),
                                         np.array(t['triangles'], np.int64).reshape(-1, 3),
                                         np.array(t['conditions'], np.int64)) for t in g['tiles']}

    def in_surge(self, x, y, z, flooded):
        """MoonwatchNavigation.InSurge：块内毫米、面内（含边）、|y·area − h| < 1000·|area|。"""
        local = np.array([x, y, z])-self.origin
        ts = self.size*.001
        tx, tz = int(np.floor(local[0]/ts)), int(np.floor(local[2]/ts))
        p = np.rint((local-np.array([tx*ts, 0, tz*ts]))*1000).astype(np.int64)
        if (tx, tz) not in self.tiles:
            return False
        v, tri, bits = self.tiles[(tx, tz)]
        a, b, c = v[tri[:, 0]], v[tri[:, 1]], v[tri[:, 2]]

        def side(q, r, s):
            return (r[..., 0]-q[..., 0])*(s[..., 2]-q[..., 2])-(r[..., 2]-q[..., 2])*(s[..., 0]-q[..., 0])
        area, u, w = side(a, b, c), side(b, c, p), side(c, a, p)
        rest = area-u-w
        inside = np.where(area > 0, (u >= 0) & (w >= 0) & (rest >= 0), (u <= 0) & (w <= 0) & (rest <= 0)) & (area != 0)
        h = a[:, 1]*u+b[:, 1]*w+c[:, 1]*rest
        hit = inside & flooded[bits] & (np.abs(p[1]*area-h) < 1000*np.abs(area))
        return bool(hit.any())


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--tour', type=Path, default=ROOT/'ArtSource/Moonwatch/5.10-art-tour')
    args = ap.parse_args()
    src = args.tour/'export'
    nav = json.loads((args.tour/'navigation.json').read_bytes())
    table = json.loads((src/'states.json').read_bytes())
    layers, _, mechanisms = bnav.load(src)
    logic = Conditions(table, mechanisms)
    for layer in layers.values():
        logic.compile(layer)
    assert json.loads(json.dumps(logic.conditions)) == nav['conditionSets'], '条件表与导航不一致'
    base = {g: next(k for k, r in opts.items() if r['default']) for g, opts in
            ((g['id'], {r['id']: r for r in g['states']}) for g in table['groups'])}
    peak = dict(base, flood='peak', seep='high')
    open_base, flooded = evaluate(nav['conditionSets'], base)
    open_peak, _ = evaluate(nav['conditionSets'], peak)
    print('条件', len(nav['conditionSets']), '算急流', np.flatnonzero(flooded).tolist(),
          '平水开、洪峰关', np.flatnonzero(open_base & ~open_peak).tolist())
    always_closed = []
    for i in np.flatnonzero(flooded):
        groups = {t['group'] for b in nav['conditionSets'][i] for t in b} - {'flood', 'seep'}
        opts = [[(g, r['id']) for r in next(x for x in table['groups'] if x['id'] == g)['states']] for g in groups]
        ever = any(evaluate(nav['conditionSets'], dict(base, **dict(combo)))[0][i] for combo in itertools.product(*opts))
        if not ever:
            always_closed.append(int(i))
    print('算急流、平水在任何组合下都关着的条件', always_closed)

    graphs = {g['id']: Graph(g) for g in nav['graphs'] if g['id'] in ('main', 'tunnel')}
    peak_tri = glb_triangles(src/'tree_49.glb', {'MW31', 'MW317'})
    seep_tri = glb_triangles(src/'tree_21.glb', {'MW409'})
    print('洪峰水面三角', len(peak_tri), '渗水高位三角', len(seep_tri))
    report = {}
    for name, tri in (('main', peak_tri), ('tunnel', seep_tri)):
        s = layers[name]
        w = water(tri, s)
        code, h = s['mask'], s['h']
        walk = code != 1
        cond = np.where(walk, code//2, 0)
        surge = walk & flooded[cond]
        depth = np.where(w > -90, w-h, -99.)
        a = walk & ~surge & (depth > 1.0)
        margin = int(np.ceil(.30/s['step']))
        near = ndi.distance_transform_edt(~walk) <= margin
        b = ~walk & near & (depth > 1.0)
        report[name] = dict(water=w, a=a, b=b, depth=depth)
        print(f'[{name}] 可走 {walk.sum()}，急流格 {surge.sum()}，洪峰有水格 {(w > -90).sum()}')
        print(f'  甲 可走、不算急流、水深>1 m：{a.sum()} 格，条件 {dict(Counter(cond[a].tolist()))}')
        lab, n = ndi.label(a, np.ones((3, 3)))
        for k in range(1, n+1):
            jj, ii = np.nonzero(lab == k)
            m = int(np.argmax(depth[jj, ii]))
            x0, z0 = s['x']+s['offset'][0], s['z']+s['offset'][2]
            print(f'    片 {k}: {len(jj)} 格，最深 {depth[jj[m], ii[m]]:.2f} m @ '
                  f'({x0+(ii[m]+.5)*s["step"]:.3f}, {z0+(jj[m]+.5)*s["step"]:.3f})')
        print(f'  乙 无导航面、离可走格 ≤{margin} 格（≤{margin*s["step"]:.3f} m）、水深>1 m：{b.sum()} 格，'
              f'{b.sum()*s["step"]**2:.1f} m²；无导航面、水深>1 m 合计 {(~walk & (depth > 1.0)).sum()} 格')
        if name == 'main':
            wb = water(glb_triangles(src/'tree_48.glb', {'MW31', 'MW317'}), s)
            dbase = np.where(wb > -90, wb-h, -99.)
            print(f'    其中平水时干地 {(b & (dbase <= 0)).sum()}、平水下 0–0.5 m {(b & (dbase > 0) & (dbase <= .5)).sum()}、'
                  f'平水下 >0.5 m {(b & (dbase > .5)).sum()}')

    s, g = layers['main'], graphs['main']
    rep = report['main']

    def cell(x, z):
        return int(np.floor((z-s['z'])/s['step'])), int(np.floor((x-s['x'])/s['step']))

    rows = list(csv.DictReader(open(SURGE/'deep.csv', encoding='utf8')))
    err, surge_hits, kinds = [], 0, Counter()
    for r in rows:
        x, z, y = float(r['x']), float(r['z']), float(r['ground'])
        j, i = cell(x, z)
        err.append(abs(rep['water'][j, i]-float(r['water'])))
        surge_hits += g.in_surge(x, y, z, flooded)
        # 格角点：取四邻格
        around = [(j-dj, i-di) for dj in (0, 1) for di in (0, 1)]
        kinds['甲' if any(rep['a'][q] for q in around) else '乙' if any(rep['b'][q] for q in around)
              else '可走' if any(s['mask'][q] != 1 for q in around) else '圈外'] += 1
    print(f'deep.csv {len(rows)} 点：水面与显存读回差 max {max(err):.3f} m；现导航 InSurge 为真 {surge_hits} 点；'
          f'归类 {dict(kinds)}')
    print('reach.csv 走到的最深点（水深 > 1 m）：')
    for r in csv.DictReader(open(SURGE/'reach.csv', encoding='utf8')):
        if not r['deepAt'] or float(r['maxDeepNonSurge']) <= 1.0:
            continue
        x, z, y = map(float, r['deepAt'].split('/'))
        j, i = cell(x, z)
        d = ndi.distance_transform_edt(s['mask'][max(0, j-20):j+21, max(0, i-20):i+21] == 1)
        dist = d[min(20, j), min(20, i)]*s['step']
        print(f'  片 {r["id"]:>2} ({x}, {z}, {y}) 水深 {float(r["maxDeepNonSurge"]):.2f}，InSurge {g.in_surge(x, y, z, flooded)}，'
              f'所在格 {"甲" if rep["a"][j, i] else "乙" if rep["b"][j, i] else "可走" if s["mask"][j, i] != 1 else "圈外"}，'
              f'离可走格 {dist:.2f} m')


if __name__ == '__main__':
    main()
