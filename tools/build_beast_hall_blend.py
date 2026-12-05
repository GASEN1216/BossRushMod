"""把百兽厅组装成可编辑的 Blender 场景，并导出给打包脚本的网格。

  D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/build_beast_hall_blend.py -- [--skip-render] [--only 机位]
  ... -- --map      只从现有 .blend 渲 M 图原图（正上方正交，图片上方 = 厅内 +z = 天空岛那头），再跑 tools/beast_hall_map.py

输入是 ArtSource/BeastHall/export/（原型导出的件、展开好的贴图坐标、烘好的贴图、碰撞）。成功标记 BEAST_HALL_BLEND_OK。
改东西：在 .blend 里挪、删、改摆件，再用 --pack 从现有 .blend 重新导网格；改布局要回原型的 layout.js。
"""
import json
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'tools'))
from build_beast_hall_uv import SCENE, TO_CAMERA, load  # noqa: E402

OUT = os.path.join(ROOT, 'ArtSource', 'BeastHall')
BAKE = os.path.join(OUT, 'export', 'bake')
PACK = os.path.join(OUT, 'export', 'pack')
WEST, SOUTH = 1.1, 3.0        # 高过这个的西壁、南壁用正对着烘的贴图
AXES = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))        # three.js (x, y, z) → Blender (x, -z, y)
BACK = AXES.inverted()


def swap(p):
    return np.stack([p[..., 0], -p[..., 2], p[..., 1]], -1)


def collection(name, parent=None):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    if c.name not in [k.name for k in (parent or bpy.context.scene.collection).children]:
        (parent or bpy.context.scene.collection).children.link(c)
    return c


def material(atlas, sky=0.75):
    """本色 × 天光遮蔽，加自发光。和游戏里的材质同一份贴图。"""
    name = 'BH_' + atlas
    if name in bpy.data.materials: return bpy.data.materials[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    nodes, links = m.node_tree.nodes, m.node_tree.links
    bsdf = next(n for n in nodes if n.type == 'BSDF_PRINCIPLED')
    bsdf.inputs['Roughness'].default_value = 0.9

    def image(kind, data=False):
        path = os.path.join(BAKE, '%s_%s.png' % (atlas, kind))
        if not os.path.exists(path): return None
        n = nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(path, check_existing=True)
        if data: n.image.colorspace_settings.name = 'Non-Color'
        return n
    color, shade, glow = image('color'), image('sky', True), image('glow')
    if shade:
        mix = nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs[0].default_value = sky
        links.new(color.outputs['Color'], mix.inputs[6]); links.new(shade.outputs['Color'], mix.inputs[7]); links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    else: links.new(color.outputs['Color'], bsdf.inputs['Base Color'])
    if glow:
        links.new(glow.outputs['Color'], bsdf.inputs['Emission Color']); bsdf.inputs['Emission Strength'].default_value = 1.0
    return m


def mesh_of(name, P, N, uv, mat):
    """一件的网格：同位置的角合成一个顶点，法线按角保留。"""
    q = np.round(P / 1e-5).astype(np.int64)
    _, first, inverse = np.unique(q, axis=0, return_index=True, return_inverse=True)
    faces = inverse.reshape(-1, 3)
    m = bpy.data.meshes.new(name)
    m.vertices.add(len(first)); m.vertices.foreach_set('co', swap(P[first]).astype(np.float32).ravel())
    m.loops.add(faces.size); m.loops.foreach_set('vertex_index', faces.astype(np.int32).ravel())
    m.polygons.add(len(faces)); m.polygons.foreach_set('loop_start', np.arange(len(faces), dtype=np.int32) * 3)
    m.polygons.foreach_set('use_smooth', np.ones(len(faces), bool))
    m.update(calc_edges=True)
    m.uv_layers.new(name='UV').data.foreach_set('uv', np.asarray(uv, np.float32).ravel())
    length = np.linalg.norm(N, axis=1, keepdims=True)
    m.normals_split_custom_set((swap(N) / np.maximum(length, 1e-9)).tolist())
    m.materials.append(mat)
    return m


def place(name, mesh, matrix, where, parent=None):
    o = bpy.data.objects.new(name, mesh)
    o.matrix_world = AXES @ Matrix([list(r) for r in matrix]) @ BACK
    where.objects.link(o)
    if parent is not None:
        o.parent = parent; o.matrix_parent_inverse = parent.matrix_world.inverted()
    return o


def ground_uv(g, P, col, row):
    """顺着镜头方向压到 y=0，再落进这一格。和 bake-atlas.js 同一条公式。"""
    face = -1 if col == -2 else 1
    if col < 0: s, left, top = (g['back' if face < 0 else 'deep'][k] for k in ('size', 'x', 'z'))
    else: s, left, top = g['size'] + 2 * g['pad'], g['x'] + col * g['size'] - g['pad'], g['z'] + row * g['size'] - g['pad']
    u = (P[:, 0] - P[:, 1] * g['kx'] * face - left) / s
    v = (P[:, 2] - P[:, 1] * g['kz'] * face - top) / s
    return np.clip(np.stack([u, v], 1), 0.001, 0.999)


def cut_level(P, N, y):
    """跨过这个高度的三角形沿着它切开：上下两层贴图各烘各的，分界要齐。"""
    T, M = P.reshape(-1, 3, 3), N.reshape(-1, 3, 3)
    up = T[:, :, 1] >= y
    mixed = up.any(1) & ~up.all(1)
    out_p, out_n = [T[~mixed]], [M[~mixed]]
    for t, m, u in zip(T[mixed], M[mixed], up[mixed]):
        lone = int(np.flatnonzero(u == (u.sum() == 1))[0])              # 单独在一边的那个角
        a, b, c = lone, (lone + 1) % 3, (lone + 2) % 3
        kb, kc = (y - t[a, 1]) / (t[b, 1] - t[a, 1]), (y - t[a, 1]) / (t[c, 1] - t[a, 1])
        pb, pc = t[a] + (t[b] - t[a]) * kb, t[a] + (t[c] - t[a]) * kc
        nb, nc = m[a] + (m[b] - m[a]) * kb, m[a] + (m[c] - m[a]) * kc
        out_p.append(np.array([[t[a], pb, pc], [pb, t[b], t[c]], [pb, t[c], pc]]))
        out_n.append(np.array([[m[a], nb, nc], [nb, m[b], m[c]], [nb, m[c], nc]]))
    return np.concatenate(out_p).reshape(-1, 3), np.concatenate(out_n).reshape(-1, 3)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    doc = load()
    layout = json.load(open(os.path.join(SCENE, 'layout.json'), encoding='utf-8'))
    report = {'objects': 0, 'triangles': 0}
    props = collection('BH_Props'); moving = collection('BH_Moving'); terrain = collection('BH_Ground'); marks = collection('BH_Markers'); lights = collection('BH_Lights'); walls = collection('BH_Collision')

    pivots = []
    for i, r in enumerate(doc['moving']):
        e = bpy.data.objects.new('Pivot_%02d' % i, None); e.empty_display_size = 0.3
        e.matrix_world = AXES @ Matrix([r['matrix'][k::4] for k in range(4)]) @ BACK
        for k in ('amp', 'mid', 'speed', 'travel'): e[k] = r[k]
        moving.objects.link(e); pivots.append(e)
    bpy.context.view_layer.update()

    cursor, uv = {}, {}
    for u in doc['units']:
        if u['kind'] not in ('static', 'moving'): continue
        zone = u['zone']
        if zone not in uv: uv[zone], cursor[zone] = np.fromfile(os.path.join(SCENE, 'uv_%s.bin' % zone), np.float32).reshape(-1, 2), 0
        part = uv[zone][cursor[zone]:cursor[zone] + u['corners']]; cursor[zone] += u['corners']
        mesh = mesh_of('%s_%03d' % (zone, u['id']), u['P'], u['N'], part, material(zone))
        mesh['double'] = bool(u['double'])
        where = moving if u['kind'] == 'moving' else collection('BH_' + zone, props)
        label = u['name'].split('/')[-1] if u['name'].split('/')[-1] not in ('Mesh', 'Group') else u['material'].split('{')[0] or zone
        for k, m in enumerate(u['M']):
            place('%s_%d_%d' % (label[:28], u['id'], k), mesh, m, where, pivots[u['root']] if u['root'] >= 0 else None)
            report['objects'] += 1; report['triangles'] += u['corners'] // 3
    for zone in uv: assert cursor[zone] == len(uv[zone]), zone

    g, P, N = doc['ground'], [], []
    for u in doc['units']:
        if u['kind'] in ('ground', 'cloud'):
            m = u['M'][0]; P.append(u['P'] @ m[:3, :3].T + m[:3, 3]); N.append(u['N'] @ m[:3, :3].T)
    sea = np.concatenate([p for u, p in zip([u for u in doc['units'] if u['kind'] in ('ground', 'cloud')], P) if u['kind'] == 'cloud'])
    floor = float(sea[:, 1].min()) - 0.4
    print('云海最低', round(floor, 2))
    P, N = cut_level(*cut_level(np.concatenate(P), np.concatenate(N), g['deep']['below']), floor)
    for side, level in ((lambda m: (m[:, 0] < -26) & (m[:, 2] > -70), WEST), (lambda m: m[:, 2] > 63, SOUTH)):
        near = np.repeat(side(P.reshape(-1, 3, 3).mean(1)), 3)
        p, n = cut_level(P[near], N[near], level)
        P, N = np.concatenate([P[~near], p]), np.concatenate([N[~near], n])
    mid = P.reshape(-1, 3, 3).mean(1)
    keep = mid[:, 1] > floor                                    # 云海底下的坑底看不见
    P, N, mid = P[np.repeat(keep, 3)], N[np.repeat(keep, 3)], mid[keep]
    deep = mid[:, 1] < g['deep']['below']
    # 西壁和南壁差不多顺着镜头，照样烘会拉成一条条，各自正对着烘。颜色同一套算法，接缝对得上。
    south = ~deep & (mid[:, 2] > 63) & (mid[:, 1] > SOUTH) & (mid[:, 2] - 64 > np.abs(mid[:, 0]) - 27)
    west = ~deep & ~south & (mid[:, 0] < -26) & (mid[:, 1] > WEST) & (mid[:, 2] > -70)
    w = np.repeat(west, 3)
    N[w, 0] *= 1 - 2 * np.clip((P[w, 1] - WEST) / 1.6, 0, 1)      # 太阳在西边，西壁本来全黑：受光也照东壁
    cliff = np.where(west, np.clip((mid[:, 2] + 70) // 38, 0, 3), np.where(south, 4 + np.clip((mid[:, 0] + 38) // 38, 0, 1), -1)).astype(int)
    for i, c in enumerate(g['cliffs']):
        mine = np.repeat(cliff == i, 3); p = P[mine]; view = np.array(c['view'], float); name = 'Cliff_%d' % i
        at = p[:, [0, 2]] - p[:, 1:2] * view[[0, 2]] / view[1]
        place(name, mesh_of(name, p, N[mine], np.clip((at - [c['x'], c['z']]) / [c['wide'], c['size']], 0.001, 0.999), material(name)), np.eye(4), terrain)
        report['triangles'] += int(mine.sum()) // 3
    col = np.floor((mid[:, 0] - mid[:, 1] * g['kx'] - g['x']) / g['size']).astype(int)
    row = np.floor((mid[:, 2] - mid[:, 1] * g['kz'] - g['z']) / g['size']).astype(int)
    # 外圈岩壁已经沉进黑里，并到最近的一格，取边上的像素。
    col, row = np.clip(col, 0, g['cols'] - 1), np.clip(row, 0, g['rows'] - 1)
    # 裂口里背着镜头的崖壁，画面边上还是看得见，用从对面烘的那张。
    T = P.reshape(-1, 3, 3); face = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    back = deep & (face @ (np.array(TO_CAMERA) * [1, 0, 1]) < 0)
    for c, r in [(-2, 0), (-1, 0)] + [(c, r) for c in range(g['cols']) for r in range(g['rows'])]:
        mine = np.repeat(back if c == -2 else deep & ~back if c == -1 else (col == c) & (row == r) & ~deep & (cliff < 0), 3)
        name = 'Back' if c == -2 else 'Deep' if c == -1 else 'Ground_%d%d' % (c, r)
        place(name, mesh_of(name, P[mine], N[mine], ground_uv(g, P[mine], c, r), material(name)), np.eye(4), terrain)
        report['triangles'] += int(mine.sum()) // 3

    eye = next(u for u in doc['units'] if u['kind'] == 'eye')
    for k, m in enumerate(eye['M']):
        p = eye['P'] @ m[:3, :3].T + m[:3, 3]
        n = eye['N'] @ np.linalg.inv(m[:3, :3])
        cell = np.stack([(p[:, 0] - p[:, 1] * g['kx'] - (m[0, 3] - m[1, 3] * g['kx'] - 1.35)) / 2.7, (p[:, 2] - p[:, 1] * g['kz'] - (m[2, 3] - m[1, 3] * g['kz'] - 1.35)) / 2.7], 1)
        place('Eye_%d' % k, mesh_of('Eye_%d' % k, p, n, np.clip(cell, 0.004, 0.996) * [0.25, 0.25] + [0, 0.25 * k], material('Eyes')), np.eye(4), moving)

    def empty(name, x, y, z, yaw=0.0, kind='SINGLE_ARROW', size=1.0, **extra):
        e = bpy.data.objects.new(name, None); e.empty_display_type = kind; e.empty_display_size = size
        e.location = (x, -z, y); e.rotation_euler = (0, 0, yaw)
        for k, v in extra.items(): e[k] = v
        marks.objects.link(e)
    empty('Spawn/Player', layout['spawn']['x'], 0, layout['spawn']['z'], kind='ARROWS')
    empty('Spawn/Archaeologist', layout['guide']['x'], 0, layout['guide']['z'], kind='ARROWS')
    for b in layout['beasts']: empty('Beast/' + b['id'], b['x'], b['y'], b['z'], b['yaw'], slot=b['slot'], biome=b['biome'], hover=b['hover'])
    for i, l in enumerate(layout['lamps']):
        d = bpy.data.lights.new('Lamp_%02d' % i, 'POINT'); d.color = l['color'][:3]; d.energy = l['power'] * 12; d.shadow_soft_size = 0.4; d.use_shadow = False
        o = bpy.data.objects.new(d.name, d); x, y, z = l['at']; o.location = (x, -z, y); lights.objects.link(o)
    sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sun.data.energy = 3.2; sun.data.color = (1, 0.9, 0.77); sun.data.angle = 0.03
    sun.rotation_euler = Vector(swap(np.array([-0.42, 0.82, 0.38]))).to_track_quat('Z', 'Y').to_euler(); lights.objects.link(sun)
    beast_proxies()

    c = np.load(os.path.join(SCENE, 'collision.npz'))
    for name in ('ground', 'wall'):
        m = bpy.data.meshes.new('Collision_' + name); m.from_pydata(swap(c[name + '_v']).tolist(), [], c[name + '_t'].tolist())
        o = bpy.data.objects.new(m.name, m); o.display_type = 'WIRE'; o.hide_render = True; walls.objects.link(o)
    walls.hide_render = True
    world = bpy.data.worlds.new('Hall'); bpy.context.scene.world = world; world.use_nodes = True
    back = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND'); back.inputs[0].default_value = (0.42, 0.52, 0.56, 1); back.inputs[1].default_value = 0.75
    return report


def beast_proxies():
    """百兽只作站位和大小的参照，不导出。"""
    data = os.path.join(ROOT, 'docs/design/beast-hall/v3/data')
    rows = json.load(open(os.path.join(data, 'beasts.json'), encoding='utf-8'))
    raw = open(os.path.join(data, 'beasts.bin'), 'rb').read()
    spots = {b['id']: b for b in json.load(open(os.path.join(SCENE, 'layout.json'), encoding='utf-8'))['beasts']}
    where = collection('BH_Beasts_reference')
    m = bpy.data.materials.new('BH_Beast'); m.use_nodes = True
    attr = m.node_tree.nodes.new('ShaderNodeVertexColor'); attr.layer_name = 'Col'
    m.node_tree.links.new(attr.outputs['Color'], next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    for b in rows:
        s = spots.get(b['id'])
        if not s: continue
        q = np.frombuffer(raw, np.uint16, b['n'] * 3, b['at']).reshape(-1, 3) / 65535 * np.array(b['size']) + np.array(b['lo'])
        c = np.frombuffer(raw, np.uint8, b['n'] * 4, b['at'] + b['n'] * 9).reshape(-1, 4) / 255
        mesh = bpy.data.meshes.new('Beast_' + b['id']); faces = np.arange(len(q)).reshape(-1, 3)
        mesh.from_pydata(swap(q).tolist(), [], faces.tolist())
        mesh.color_attributes.new('Col', 'BYTE_COLOR', 'POINT').data.foreach_set('color_srgb', c.astype(np.float32).ravel())
        mesh.materials.append(m)
        o = bpy.data.objects.new(mesh.name, mesh); o.location = (s['x'], -s['z'], s['y'] + s['hover']); o.rotation_euler = (0, 0, s['yaw']); o.scale = (s['scale'],) * 3
        where.objects.link(o)


VIEWS = {'camp': (0, 47.6), 'skull': (0, 40), 'wing_w': (-16, 29.5), 'wing_e': (15.4, 29.2), 'zero': (-15, 9), 'warehouse': (15, 9), 'farm': (-15, -8), 'station': (15, -8), 'tide': (-15, -25), 'lab': (15, -25), 'snow': (-15, -42), 'storm': (15, -42), 'sky': (0, -66)}


def render(only=None):
    s = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: s.render.engine = engine; break
        except TypeError: pass
    s.render.resolution_x, s.render.resolution_y = 1600, 900
    s.view_settings.view_transform = 'Standard'
    try: s.eevee.taa_render_samples = 16
    except AttributeError: pass
    cam = bpy.data.objects.new('GameCamera', bpy.data.cameras.new('GameCamera')); collection('BH_Cameras').objects.link(cam)
    cam.data.sensor_fit = 'VERTICAL'; cam.data.angle_y = math.radians(20); cam.data.clip_end = 400; s.camera = cam
    cam.rotation_euler = Vector(swap(TO_CAMERA)).to_track_quat('Z', 'Y').to_euler()
    os.makedirs(os.path.join(OUT, 'previews'), exist_ok=True)
    for name, (x, z) in VIEWS.items():
        if only and name not in only: continue
        cam.location = Vector((x, -z, 0.6)) + Vector(swap(TO_CAMERA)) * 45
        s.render.image_settings.file_format = 'JPEG'; s.render.filepath = os.path.join(OUT, 'previews', name + '.jpg')
        bpy.ops.render.render(write_still=True)


MAP = {'x': (-40, 40), 'z': (-70, 90), 'px': 16}       # M 图原图覆盖的厅内范围（米）和每米像素


def render_map():
    """正上方正交原图，厅内坐标对齐（Blender y = 厅内 z）。转成世界北向、羽化、画边界由 beast_hall_map.py 做。"""
    s = bpy.context.scene
    for engine in ('BLENDER_EEVEE_NEXT', 'BLENDER_EEVEE'):
        try: s.render.engine = engine; break
        except TypeError: pass
    s.view_settings.view_transform = 'Standard'
    try: s.eevee.taa_render_samples = 32
    except AttributeError: pass
    (x0, x1), (z0, z1) = MAP['x'], MAP['z']
    s.render.resolution_x, s.render.resolution_y = (x1 - x0) * MAP['px'], (z1 - z0) * MAP['px']
    cam = bpy.data.objects.new('MapCamera', bpy.data.cameras.new('MapCamera')); collection('BH_Cameras').objects.link(cam)
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(x1 - x0, z1 - z0); cam.data.clip_end = 300
    cam.location = ((x0 + x1) / 2, (z0 + z1) / 2, 120); cam.rotation_euler = (0, 0, 0); s.camera = cam
    os.makedirs(os.path.join(OUT, 'map'), exist_ok=True)
    s.render.image_settings.file_format = 'PNG'; s.render.filepath = os.path.join(OUT, 'map', 'hall_ortho.png')
    bpy.ops.render.render(write_still=True)
    json.dump(MAP, open(os.path.join(OUT, 'map', 'hall_ortho.json'), 'w', encoding='utf-8'))


def export_pack():
    """按贴图把网格摊开，交给 tools/beast_hall_pack.py 打包。坐标换回原型的。"""
    os.makedirs(PACK, exist_ok=True)
    groups = {}
    for o in bpy.data.objects:
        if o.type != 'MESH' or not any(c.name.startswith(('BH_Ground', 'BH_Moving')) or c.name in [k.name for k in bpy.data.collections['BH_Props'].children] for c in o.users_collection): continue
        atlas = o.data.materials[0].name[3:]
        groups.setdefault((atlas, int(o.parent.name[-2:]) if o.parent else -1), []).append(o)
    cache, out = {}, {}
    for (atlas, root), objects in sorted(groups.items()):
        rows = {'P': [], 'N': [], 'UV': [], 'D': []}
        for o in objects:
            m = o.data
            if m.name not in cache:
                n = len(m.loops)
                v = np.empty(len(m.vertices) * 3, np.float32); m.vertices.foreach_get('co', v)
                i = np.empty(n, np.int32); m.loops.foreach_get('vertex_index', i)
                c = np.empty(n * 3, np.float32); m.corner_normals.foreach_get('vector', c)
                t = np.empty(n * 2, np.float32); m.uv_layers[0].data.foreach_get('uv', t)
                cache[m.name] = v.reshape(-1, 3)[i].astype(float), c.reshape(-1, 3).astype(float), t.reshape(-1, 2), np.full(n // 3, bool(m.get('double')))
            p, c, t, d = cache[m.name]
            w = np.array(o.matrix_world); a = w[:3, :3]
            p = p @ a.T + w[:3, 3]
            if np.linalg.det(a) < 0:
                order = np.arange(len(p)).reshape(-1, 3)[:, ::-1].ravel(); p, c, t = p[order], c[order], t[order]
            c = c @ np.linalg.inv(a); c /= np.maximum(np.linalg.norm(c, axis=1, keepdims=True), 1e-9)
            rows['P'].append(np.stack([p[:, 0], p[:, 2], -p[:, 1]], 1)); rows['N'].append(np.stack([c[:, 0], c[:, 2], -c[:, 1]], 1)); rows['UV'].append(t); rows['D'].append(d)
        out[atlas, root] = {k: np.concatenate(v).astype(np.float32 if k != 'D' else bool) for k, v in rows.items()}
    turned = open_backs(out)
    for (atlas, root), rows in out.items(): np.savez(os.path.join(PACK, '%s.%d.npz' % (atlas, root)), **rows)
    return {'groups': len(groups), 'turned': turned}


def open_backs(out):
    """镜头从开口里看得见的背面（桶里壁、船舱、叶子背面）标成两面，打包时翻过来。"""
    solid = np.concatenate([r['P'].reshape(-1, 3, 3)[~r['D']] for (_, root), r in out.items() if root < 0])
    tree = BVHTree.FromPolygons(solid.reshape(-1, 3).tolist(), np.arange(len(solid) * 3).reshape(-1, 3).tolist())
    toward, turned = Vector(TO_CAMERA), 0
    for (_, root), r in out.items():
        if root >= 0: continue
        P = r['P'].reshape(-1, 3, 3)
        n = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0])
        size = np.linalg.norm(n, axis=1)
        for i in np.flatnonzero(~r['D'] & (size > 1e-7) & (n @ TO_CAMERA < -0.03 * size)):
            mid = P[i].mean(0)
            if tree.ray_cast(Vector(mid) - toward * 2e-4, -toward, 0.02)[0] is None and any(tree.ray_cast(Vector(q) + toward * 2e-4, toward, 60)[0] is None for q in (mid, *(mid + (P[i] - mid) * 0.7))):
                r['D'][i] = True; turned += 1
    return turned


def main():
    args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    path = os.path.join(OUT, 'BeastHall.blend')
    if '--map' in args:
        bpy.ops.wm.open_mainfile(filepath=path); render_map()
        print('BEAST_HALL_MAP_RENDER_OK', flush=True)
        if bpy.app.background: os._exit(0)
        return
    if '--pack' in args:
        bpy.ops.wm.open_mainfile(filepath=path); report = {}
    else:
        report = build()
        bpy.context.view_layer.update()
        bpy.ops.wm.save_as_mainfile(filepath=path, compress=True)
    report['pack'] = export_pack()
    if '--skip-render' not in args: render(args[args.index('--only') + 1].split(',') if '--only' in args else None)
    print('BEAST_HALL_BLEND_OK ' + json.dumps(report), flush=True)
    if bpy.app.background: os._exit(0)


if __name__ == '__main__': main()
