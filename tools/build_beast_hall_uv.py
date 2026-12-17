"""百兽厅：给每个片区的件展开贴图坐标，装进同一张贴图（Blender 后台运行）。

  D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/build_beast_hall_uv.py -- [片区...]

读 ArtSource/BeastHall/export/scene/units.*（docs/design/beast-hall/v3/tools/scene-units.js 导出），写 uv_<片区>.bin。
镜头方向固定，看不见的面只留一点贴图；同一件东西摆很多份，共用一块。
"""
import json
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCENE = os.path.join(ROOT, 'ArtSource', 'BeastHall', 'export', 'scene')
YAW, PITCH = math.radians(-18), math.radians(55)
TO_CAMERA = np.array([math.sin(YAW) * math.cos(PITCH), math.sin(PITCH), math.cos(YAW) * math.cos(PITCH)])
TO_SUN = np.array([-0.42, 0.82, 0.38]) / np.linalg.norm([-0.42, 0.82, 0.38])


def load():
    doc = json.load(open(os.path.join(SCENE, 'units.json'), encoding='utf-8'))
    raw = np.fromfile(os.path.join(SCENE, 'units.bin'), np.float32)
    for u in doc['units']:
        n, at = u['corners'] * 3, u['at'] // 4
        u['P'] = raw[at:at + n].reshape(-1, 3).astype(np.float64)
        u['N'] = raw[at + n:at + 2 * n].reshape(-1, 3).astype(np.float64)
        if u['kind'] == 'cloud':                                 # 云海只有几块大三角，切碎了才分得进贴图格
            for _ in range(3): u['P'], u['N'] = quarter(u['P']), quarter(u['N'])
        u['M'] = np.array(u['mats'], np.float64).reshape(-1, 4, 4).transpose(0, 2, 1)
    return doc


def quarter(p):
    a, b, c = p.reshape(-1, 3, 3).transpose(1, 0, 2)
    d, e, f = (a + b) / 2, (b + c) / 2, (c + a) / 2
    return np.stack([a, d, f, d, b, e, f, e, c, d, e, f], 1).reshape(-1, 3)


def facing(u, direction):
    """每个三角形在所有摆放里，最朝着某个方向的一次有多正。"""
    p = u['P'].reshape(-1, 3, 3)
    n = np.cross(p[:, 1] - p[:, 0], p[:, 2] - p[:, 0])
    best = np.full(len(n), -1.0)
    mats = u['M'][np.linspace(0, len(u['M']) - 1, min(48, len(u['M']))).astype(int)]
    for m in mats:
        a = m[:3, :3]
        w = n @ np.linalg.inv(a) * np.sign(np.linalg.det(a))
        d = (w @ direction) / np.maximum(np.linalg.norm(w, axis=1), 1e-12)
        best = np.maximum(best, np.abs(d) if u['double'] else d)
    return best


def unwrap(zone, units):
    """一个片区合成一张网格来展。返回每件每角的贴图坐标。"""
    points, faces, view, spans, base = [], [], [], [], 0
    for u in units:
        size = np.abs(np.linalg.det(u['M'][:, :3, :3])) ** (1 / 3)
        m = u['M'][0]
        p = u['P'] @ m[:3, :3].T * (size.max() / size[0])
        key, first, inverse = np.unique(np.round(p / 1e-4).astype(np.int64), axis=0, return_index=True, return_inverse=True)
        points.append(p[first])
        faces.append(inverse.reshape(-1, 3) + base)
        base += len(first)
        view.append(facing(u, TO_CAMERA))
        spans.append(len(u['P']) // 3)
    points, faces, view = np.concatenate(points), np.concatenate(faces), np.concatenate(view)
    mesh = bpy.data.meshes.new(zone)
    mesh.vertices.add(len(points)); mesh.vertices.foreach_set('co', points.ravel())
    mesh.loops.add(faces.size); mesh.loops.foreach_set('vertex_index', faces.ravel())
    mesh.polygons.add(len(faces)); mesh.polygons.foreach_set('loop_start', np.arange(len(faces)) * 3)
    mesh.update(calc_edges=True)
    mesh.uv_layers.new(name='UV')
    obj = bpy.data.objects.new(zone, mesh)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(72), island_margin=0.0, area_weight=0.0, correct_aspect=False, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')

    # 按岛收缩：整岛都背对镜头的只留一成半。
    uv = np.empty(len(mesh.loops) * 2, np.float32); mesh.uv_layers[0].data.foreach_get('uv', uv)
    uv = uv.reshape(-1, 3, 2).astype(np.float64)
    edges = np.sort(np.stack([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]], 1), axis=2)
    q = np.round(uv / 2e-6).astype(np.int64)
    ends = [(0, 1), (1, 2), (2, 0)]
    records = []
    for k, (a, b) in enumerate(ends):
        swap = faces[:, a] > faces[:, b]
        ua = np.where(swap[:, None], q[:, b], q[:, a]); ub = np.where(swap[:, None], q[:, a], q[:, b])
        records.append(np.concatenate([edges[:, k], ua, ub], 1))
    records = np.concatenate(records)
    _, group = np.unique(records, axis=0, return_inverse=True)
    owner = np.tile(np.arange(len(faces)), 3)
    parent = np.arange(len(faces))

    def find(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i
    order = np.argsort(group, kind='stable')
    g, o = group[order], owner[order]
    for i in np.nonzero(g[1:] == g[:-1])[0]:
        a, b = find(o[i]), find(o[i + 1])
        if a != b: parent[a] = b
    island = np.array([find(i) for i in range(len(faces))])
    _, island = np.unique(island, return_inverse=True)
    count = island.max() + 1
    best = np.full(count, -1.0); np.maximum.at(best, island, view)
    world = points[faces]
    area3 = np.bincount(island, np.linalg.norm(np.cross(world[:, 1] - world[:, 0], world[:, 2] - world[:, 0]), axis=1) / 2, count)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    area2 = np.bincount(island, np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2, count)
    uv *= np.sqrt(area3 / np.maximum(area2, 1e-14))[island][:, None, None]   # 1 单位 = 1 米
    # 长条（肋骨、栏杆）按长度切段，不然一根就占满整张图的宽。
    mid = uv.mean(1)
    for i in range(count):
        mine = np.nonzero(island == i)[0]
        if len(mine) < 2: continue
        c = mid[mine] - mid[mine].mean(0)
        along = c @ np.linalg.svd(c.T @ c)[0][:, 0]
        long = np.ptp(along)
        if long > 6:
            part = np.floor((along - along.min()) / (long + 1e-6) * math.ceil(long / 4.5)).astype(int)
            for k in range(1, part.max() + 1):
                island[mine[part == k]] = len(best); best = np.append(best, best[i])
    used, island = np.unique(island, return_inverse=True)
    best, count = best[used], len(used)
    t, seen = time.time(), np.nonzero(best > -0.42)[0]
    uv = pack(uv, island, count, seen, np.where(best > -0.05, 1.0, 0.6))
    # 永远看不见的面不占贴图，落在同一件看得见的地方。
    unit = np.repeat(np.arange(len(units)), spans)
    shown = np.isin(island, seen)
    for k in range(len(units)):
        mine = unit == k
        if (mine & ~shown).any() and (mine & shown).any(): uv[mine & ~shown] = uv[np.nonzero(mine & shown)[0][0]].mean(0)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    tri2 = np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]) / 2
    tri3 = np.linalg.norm(np.cross(world[:, 1] - world[:, 0], world[:, 2] - world[:, 0]), axis=1) / 2
    front = view > 0.2
    density = 2048 * math.sqrt(tri2[front].sum() / tri3[front].sum())
    uv.astype(np.float32).tofile(os.path.join(SCENE, 'uv_%s.bin' % zone))     # 按件的编号顺序，每角两个数
    print('UV %-11s 件 %3d 三角 %6d 岛 %5d 占用 %.2f 每米像素 %.0f 装箱 %.0fs 越界 %d' % (zone, len(units), len(faces), count, tri2.sum(), density, time.time() - t, int((uv.min() < -1e-4) or (uv.max() > 1.0001))), flush=True)
    bpy.data.objects.remove(obj); bpy.data.meshes.remove(mesh)


def pack(uv, island, count, seen, weight, size=2048, gap=3):
    """把岛转到最省的角度，从高到矮沿天际线摆进一张方图，二分出最大的比例。"""
    corners, owner = uv.reshape(-1, 2), np.repeat(island, 3)
    turn, lo, span = np.zeros(count), np.zeros((count, 2)), np.full((count, 2), np.inf)
    for k in range(24):
        a = math.pi / 2 * k / 24
        x, y = corners[:, 0] * math.cos(a) - corners[:, 1] * math.sin(a), corners[:, 0] * math.sin(a) + corners[:, 1] * math.cos(a)
        box = np.empty((count, 4))
        for i, v in enumerate((x, y)):
            box[:, i] = np.inf; box[:, i + 2] = -np.inf
            np.minimum.at(box[:, i], owner, v); np.maximum.at(box[:, i + 2], owner, v)
        wide = box[:, 2:] - box[:, :2]
        better = wide.prod(1) < span.prod(1) - 1e-12
        turn[better], lo[better], span[better] = a, box[better, :2], wide[better]
    flip = span[:, 0] < span[:, 1]          # 一律躺着放

    def place(scale):
        w = np.ceil(np.maximum(span[:, 0], span[:, 1]) * weight * scale).astype(int) + gap
        h = np.ceil(np.minimum(span[:, 0], span[:, 1]) * weight * scale).astype(int) + gap
        if (w[seen] * h[seen]).sum() > size * size or w[seen].max() > size: return None
        sky, at = np.zeros(size, int), np.zeros((count, 2))
        for i in seen[np.lexsort((-w[seen], -h[seen]))]:
            # 每段连续宽度里最高处就是能放的高度，取最低的一处。
            tops = np.lib.stride_tricks.sliding_window_view(sky, w[i])[::1 if w[i] < 24 else 2].max(1)
            x = int(tops.argmin()) * (1 if w[i] < 24 else 2); y = int(tops.min())
            if y + h[i] > size: return None
            at[i] = x, y
            sky[x:x + w[i]] = y + h[i]
        return at
    low, high, found = 4.0, 260.0, None
    for _ in range(9):
        mid = math.sqrt(low * high)
        at = place(mid)
        if at is None: high = mid
        else: low, found = mid, (mid, at)
        if high / low < 1.015: break
    scale, at = found
    if os.environ.get('UVDBG'):
        r = span.prod(1) * weight ** 2; print('矩形总占', round(r[seen].sum() * scale ** 2 / size ** 2, 2), '比例', round(scale), '最大', [(int(i), np.round(span[i], 2).tolist()) for i in seen[np.argsort(-r[seen])][:14]], '平均像素', round(float((np.minimum(span[seen,0],span[seen,1])*scale).mean()),1))
    c, s = np.cos(turn[owner]), np.sin(turn[owner])
    p = np.stack([corners[:, 0] * c - corners[:, 1] * s, corners[:, 0] * s + corners[:, 1] * c], 1) - lo[owner]
    p = np.where(flip[owner][:, None], np.stack([p[:, 1], span[owner, 0] - p[:, 0]], 1), p)
    return ((p * weight[owner][:, None] * scale + at[owner] + gap / 2) / size).reshape(-1, 3, 2)


def main():
    doc, want = load(), sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    zones = {}
    for u in doc['units']:
        if u['kind'] in ('static', 'moving'): zones.setdefault(u['zone'], []).append(u)
    for zone in want or sorted(zones): unwrap(zone, zones[zone])
    print('BEAST_HALL_UV_OK', flush=True)
    os._exit(0)


if __name__ == '__main__': main()
