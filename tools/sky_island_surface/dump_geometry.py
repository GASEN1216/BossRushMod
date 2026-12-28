'''无界面 Blender 用：把 SkyIslandWorld.blend 的可见件拆成 .npz，碰撞三角形写到上一级 col.npz（世界坐标、逐角 UV 与法线、材质名），给 tools/sky_island_surface 离线读。
用法：blender -b <作者工程>/ArtSource/SkyIsland/SkyIslandWorld.blend --python-exit-code 1 --python dump_geometry.py -- <SKY_WORK>/geo
'''
import json
import os
import sys
import time

import bpy
import numpy as np
out = sys.argv[sys.argv.index('--') + 1]
t0 = time.time()
os.makedirs(out, exist_ok=True)
colliders = {}
index = []
for o in bpy.data.objects:
    is_collision = o.name.startswith(('COL_Ground_', 'COL_Rail_', 'COL_Wall_'))
    if o.type != 'MESH' or not (is_collision or o.name.startswith('VIS_')):
        if o.type == 'MESH': index.append({'name': o.name, 'skip': True, 'v': len(o.data.vertices)})
        continue
    me = o.data
    me.calc_loop_triangles()
    nv, nl, nt = len(me.vertices), len(me.loops), len(me.loop_triangles)
    co = np.empty(nv * 3, np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    M = np.array(o.matrix_world, np.float32); co = co @ M[:3, :3].T + M[:3, 3]
    # Blender (x, y, z) -> Unity (x, z, y)：生成器口径，后面用标记核对
    tri_v = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get('vertices', tri_v)
    if is_collision:
        colliders[o.name] = co[tri_v][:, (0, 2, 1)].reshape(-1, 3, 3)
        index.append({'name': o.name, 'skip': True, 'v': nv})
        continue
    tri_l = np.empty(nt * 3, np.int32); me.loop_triangles.foreach_get('loops', tri_l)
    mat = np.empty(nt, np.int32); me.loop_triangles.foreach_get('material_index', mat)
    uv = np.zeros((nl, 2), np.float32)
    if me.uv_layers.active:
        buf = np.empty(nl * 2, np.float32); me.uv_layers.active.data.foreach_get('uv', buf); uv = buf.reshape(-1, 2)
    try: me.calc_normals_split()
    except Exception: pass
    no = np.empty(nl * 3, np.float32)
    try: me.loops.foreach_get('normal', no)
    except Exception: no[:] = 0
    no = no.reshape(-1, 3) @ M[:3, :3].T
    np.savez(os.path.join(out, o.name + '.npz'), v=co, tv=tri_v.reshape(-1, 3), tl=tri_l.reshape(-1, 3), m=mat.astype(np.int16), uv=uv, n=no.astype(np.float32),
             mats=np.array([s.material.name if s.material else '' for s in o.material_slots]))
    index.append({'name': o.name, 'v': nv, 't': nt, 'mats': [s.material.name if s.material else '' for s in o.material_slots], 'min': co.min(0).tolist() if nv else None, 'max': co.max(0).tolist() if nv else None})
if 'COL_Rail_Perimeter' not in colliders or 'COL_Ground_A' not in colliders:
    raise ValueError('缺少岛边护栏或登云码头地面，核对 SkyIslandWorld.blend')
archive = os.path.join(os.path.dirname(os.path.abspath(out)), 'col.npz')
np.savez_compressed(archive, **colliders)
print('COLLISION_DUMP', len(colliders), archive)
json.dump(index, open(os.path.join(out, 'index.json'), 'w'), ensure_ascii=False)
print('DUMP_PASS', len(index), 'objects', round(time.time() - t0, 1), 's')
