"""三只岚使的模型（Blender）：Tripo GLB → 拆成能各自转动的几件，摆正、定尺寸、减面，写网格 + 预览。

拆件只按平面切，切口当场补上；转轴（每件的原点）和它挂在哪一件的哪个位置写进 report.json，
StormEnvoyRigs.cs 里的坐标从那里抄（StormEnvoyGuard 核对两边一致）。
    anchor   hull 船身 / boom_hook 挂钩那条臂 / hook 吊钩 / boom_chain 挂锚那条臂 / chain 一段锚链 / anchor 锚
    derail   engine 车头 / tender 煤水车 / car 车厢（三节共用）
    longsail body 身子 / head 头 / wing_right / wing_left / leg_right / leg_left
Unity (x, y, z) = Blender (−x, z, −y)：正面在 Blender 朝 −Y，就是 Unity 的 +Z；Blender 画面左边（−X）是 Unity 的 +X，也就是它自己的右手边。

用法（看最后一行 STORM_ENVOY_MESH_PASS）：
    D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/storm_envoy_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/stormlord --out-dir <工作目录> [--only anchor]
第 2 步：python -X utf8 tools/storm_envoy_pack.py（贴图提亮、打成 .brcm）。
"""

import argparse
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_mesh as csm  # noqa: E402
from bestiary_body_mesh import bounds, weld  # noqa: E402
from stormlord_mesh import render_views  # noqa: E402

def box(x0=None, x1=None, y0=None, y1=None, z0=None, z1=None):
    """一块长方的地方，写成几个半空间 (法线, 上限)：点乘不超过上限就在里面。"""
    planes = []
    for axis, (lo, hi) in enumerate(((x0, x1), (y0, y1), (z0, z1))):
        n = [0.0, 0.0, 0.0]
        n[axis] = 1.0
        if hi is not None:
            planes.append((Vector(n), hi))
        if lo is not None:
            planes.append((-Vector(n), -lo))
    return planes


def past(px, pz, dx, dz):
    """过 (px, pz) 的一刀，留 (dx, dz) 指着的那一边（正视图里斜着切）。"""
    n = Vector((-dx, 0.0, -dz)).normalized()
    return [(n, n.dot(Vector((px, 0.0, pz))))]


# 坐标是原件的（宽 1、正面朝 −Y），先切后缩放。每一件：(名字, 三角面预算, 切哪几块, 转轴点, 挂在哪一件上)。
# 按先后切：切走的不会再被后面的盒子拿到；最后剩下的归第一件。
ENVOYS = {
    'anchor': {
        'glb': '05_anchor', 'size': 6.1, 'turn': 0.0,
        'root': ('hull', 9000, (-0.035, 0.0, 0.0)),
        'cut': [
            ('anchor', 3500, [box(x0=0.150, z1=0.2815)], (0.352, None, 0.2815), 'chain'),
            ('chain', 2500, [box(x0=0.300, x1=0.412, z1=0.600)], (0.352, None, 0.600), 'boom_chain'),
            ('boom_chain', 5000, [box(x0=0.150, z0=0.50, z1=0.758)], (0.150, None, 0.690), 'hull'),
            ('hook', 2500, [box(x1=-0.367, z1=0.636)], (-0.448, None, 0.636), 'boom_hook'),
            ('boom_hook', 3000, [box(x1=-0.214, z0=0.45, z1=0.80)], (-0.214, None, 0.680), 'hull'),
        ],
    },
    'derail': {
        'glb': '06_derail_head', 'size': 6.0, 'turn': 0.0,
        'root': ('engine', 12000, (0.0, -0.22, 0.0)),
        'cut': [('tender', 6000, [box(y0=0.060)], (0.0, 0.060, 0.0), 'engine')],
    },
    'derail_car': {
        'glb': '07_derail_car', 'size': 4.4, 'turn': -10.0, 'spin': 90.0,
        'root': ('car', 7000, (0.0, 0.0, 0.0)),
        'cut': [],
    },
    'longsail': {
        'glb': '08_longsail', 'size': 9.0, 'turn': 0.0,
        'root': ('body', 7000, (-0.003, 0.0, 0.40)),
        'cut': [
            # 腿从桶身斜着伸出来：钩子那一截整块切，靠近桶身的一截顺着腿斜切，帆的破口就在旁边，别带上
            ('leg_right', 2500, [box(x1=-0.070, z1=0.235), box(x0=-0.250, x1=-0.070, z1=0.360) + past(-0.135, 0.330, -0.61, -0.79)], (-0.138, None, 0.326), 'body'),
            ('leg_left', 2500, [box(x0=0.052, z1=0.235), box(x0=0.070, x1=0.212, z1=0.330) + past(0.128, 0.318, 0.54, -0.84)], (0.130, None, 0.316), 'body'),
            ('wing_right', 4500, [box(x1=-0.138, z0=0.20, z1=0.60)], (-0.138, None, 0.548), 'body'),
            ('wing_left', 4500, [box(x0=0.132, z0=0.20, z1=0.62)], (0.132, None, 0.560), 'body'),
            ('head', 6000, [box(z0=0.556)], (0.0, None, 0.556), 'body'),
        ],
    },
}


def inside(p, planes):
    return all(n.dot(p) <= limit + 1e-6 for n, limit in planes)


def reach(f, planes):
    """这个面碰没碰到这一块：只切碰到的面，别的地方不白添边。"""
    return all(min(n.dot(v.co) for v in f.verts) <= limit + 1e-6 for n, limit in planes)


def seal(bm, n, limit, want):
    """把落在这一刀上的开口补成平面，颜色沿用切口边上的。"""
    edges = [e for e in bm.edges if e.is_boundary and all(abs(n.dot(v.co) - limit) < 1e-4 for v in e.verts)]
    if not edges:
        return
    uv = bm.loops.layers.uv.active
    faces = bmesh.ops.holes_fill(bm, edges=edges, sides=0)['faces']
    for f in faces:
        f.normal_update()
        if f.normal.dot(want) < 0:
            f.normal_flip()
        for loop in f.loops:
            other = next((o for o in loop.vert.link_loops if o.face not in faces), None)
            if other is not None:
                loop[uv].uv = other[uv].uv.copy()


def carve(bm, blocks):
    """把这几块地方里的面摘出来（返回新的 bmesh），两边的切口都补上。"""
    out = bmesh.new()
    for planes in blocks:
        for n, limit in planes:
            near = [f for f in bm.faces if reach(f, planes)]
            geom = list({v for f in near for v in f.verts}) + list({e for f in near for e in f.edges}) + near
            bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=n * limit, plane_no=n)
        bm.faces.index_update()
        take = [f for f in bm.faces if inside(f.calc_center_median(), planes)]
        if len(take) < 20:
            raise RuntimeError('这一块里没切出东西: %s' % (planes,))
        mark = {f.index for f in take}
        piece = bm.copy()
        piece.faces.index_update()
        bmesh.ops.delete(piece, geom=[f for f in piece.faces if f.index not in mark], context='FACES')
        bmesh.ops.delete(bm, geom=take, context='FACES')
        for n, limit in planes:
            seal(piece, n, limit, n)
            seal(bm, n, limit, -n)
        scrap = bpy.data.meshes.new('scrap')
        piece.to_mesh(scrap)
        piece.free()
        out.from_mesh(scrap)
        bpy.data.meshes.remove(scrap)
    return out


def drop_crumbs(bm, share=0.03):
    """切下来的碎渣（一两根木刺尖）：不到总面数百分之三的小块去掉。"""
    seen, total, gone = set(), len(bm.faces), 0
    for f in list(bm.faces):
        if f in seen:
            continue
        island, stack = [], [f]
        seen.add(f)
        while stack:
            g = stack.pop()
            island.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen:
                        seen.add(h)
                        stack.append(h)
        if len(island) < max(12, total * share):
            bmesh.ops.delete(bm, geom=island, context='FACES')
            gone += len(island)
    return gone


def to_object(bm, source, name):
    mesh = source.data.copy()
    mesh.name = name
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--out-dir', required=True)
    ap.add_argument('--only', default=None)
    args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:])
    out = Path(args.out_dir).resolve()
    views = out / 'views'
    views.mkdir(parents=True, exist_ok=True)
    report = {}
    for envoy, spec in ENVOYS.items():
        if args.only and envoy not in args.only.split(','):
            continue
        csm.reset_scene()
        obj = csm.import_glb((Path(args.glb_dir) / (spec['glb'] + '.glb')).resolve())
        weld(obj, 1e-4)
        if spec['turn'] or spec.get('spin'):
            obj.data.transform(Matrix.Rotation(math.radians(spec.get('spin', 0.0) + spec['turn']), 4, 'Z'))
        size = spec['size']
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        root_name, root_budget, root_pivot = spec['root']
        pieces = []
        for name, budget, blocks, pivot, parent in spec['cut']:
            piece = carve(bm, blocks)
            crumbs = drop_crumbs(piece, 0.15 if name in ('leg_right', 'hook') else 0.03)   # 旁边的帆角、臂上的绳头
            ys = [v.co.y for v in piece.verts if abs(v.co.z - pivot[2]) < 0.05 and abs(v.co.x - pivot[0]) < 0.06]
            depth = pivot[1] if pivot[1] is not None else (min(ys) + max(ys)) * 0.5 if ys else 0.0
            pieces.append((name, budget, Vector((pivot[0], depth, pivot[2])), parent, piece, crumbs))
        drop_crumbs(bm, 0.01)
        pieces.insert(0, (root_name, root_budget, Vector(root_pivot), None, bm, 0))
        pivots = {p[0]: p[2] for p in pieces}
        rows = []
        for name, budget, pivot, parent, piece, crumbs in pieces:
            part = to_object(piece, obj, name)
            part.data.transform(Matrix.Diagonal((size, size, size, 1.0)) @ Matrix.Translation(-pivot))
            bpy.ops.object.select_all(action='DESELECT')
            bpy.context.view_layer.objects.active = part
            part.select_set(True)
            tris = csm.decimate(part, budget)
            if tris > budget:
                raise RuntimeError('减面没生效: %s %s %d > %d' % (envoy, name, tris, budget))
            if part.data.has_custom_normals:
                bpy.ops.mesh.customdata_custom_splitnormals_clear()
            csm.smooth(part)
            verts, normals, uvs, tri, flipped, agree = csm.build_arrays(part)
            stray = sum(1 for u, v in uvs if not (-0.002 <= u <= 1.002 and -0.002 <= v <= 1.002))   # 减面会把贴图坐标推出边一点
            if stray > len(uvs) * 0.01:
                raise RuntimeError('贴图坐标坏了: %s %s %d' % (envoy, name, stray))
            uvs = [(min(1.0, max(0.0, u)), min(1.0, max(0.0, v))) for u, v in uvs]
            mn, mx = csm.write_mesh(out / (envoy + '_' + name + '.mesh.bin'), verts, normals, uvs, tri)
            at = (pivot - (pivots[parent] if parent else pivot)) * size
            for o in bpy.context.scene.objects:
                o.hide_render = o is not part
            render_views(part, envoy + '_' + name, views)
            rows.append({'name': name, 'parent': parent, 'at': [round(-at.x, 3), round(at.z, 3), round(-at.y, 3)], 'tris': tris, 'verts': len(verts),
                         'flipped': flipped, 'agree': round(agree / max(1, len(tri)), 4), 'min': [round(v, 3) for v in mn], 'max': [round(v, 3) for v in mx], 'crumbs': crumbs, 'stray': stray})
            print('STORM_ENVOY_OK', envoy, json.dumps(rows[-1]))
        report[envoy] = {'glb': spec['glb'] + '.glb', 'parts': rows}
    (out / 'report.json').write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding='utf-8')
    print('STORM_ENVOY_MESH_PASS %d' % len(report))


if __name__ == '__main__':
    main()
