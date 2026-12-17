"""地底百兽厅搭景用的工具箱（Blender 内运行）：模型库、材质、摆放、合并烘焙与导出。搭景本身在 beast_hollow_scene.py。

素材全部是仓库与作者工程里已有的：天空岛的 Tripo 模型与生活件、潮闸镇的车船货箱、末班编组站的机车，地表用手绘贴图。
坐标：厅内局部 x = 画面右，z = 画面上；Blender 里是 (x, z, 高)。镜头固定，背对镜头的面直接删掉，贴图像素留给看得见的地方。
材质一律改成「发射 = 本色 × 环境遮蔽 × 顶光」，烘 EMIT 就得到带遮蔽的颜色贴图；发光件单独一块，不吃遮蔽。
"""

import json
import math
import os
import random
import struct
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'tools'))
from unity_project_path import find_unity_project  # noqa: E402

AUTHOR = str(find_unity_project()).replace('\\', '/')
TRIPO = AUTHOR + '/ArtSource/SkyIsland/tripo/'
SKYTEX = AUTHOR + '/Assets/SkyIsland/Textures/'
KIT = AUTHOR + '/Assets/SkyIsland/Models/'
TIDE = ROOT + '/ArtSource/Tidegate/export/'
LAST = ROOT + '/ArtSource/LastShiftYard/export/'

TO_CAMERA = Vector((0.0, -0.574, 0.819))

chunks, library, glb_cache = {}, {}, {}
solids, lamps = [], []
rng = random.Random(20261204)


def srgb(hex_):
    c = [((hex_ >> s) & 255) / 255 for s in (16, 8, 0)]
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c)


# ---------------- 材质 ----------------

def first(nodes, kind):
    return next((n for n in nodes if n.type == kind), None)


def link(nt, value, socket):
    """颜色口：接节点输出，或直接写 RGB。"""
    if isinstance(value, (tuple, list)):
        socket.default_value = tuple(value) + ((1.0,) if len(value) == 3 else ())
    else:
        nt.links.new(value, socket)


def link1(nt, v, socket):
    """数值口。"""
    if isinstance(v, (int, float)):
        socket.default_value = v
    else:
        nt.links.new(v, socket)


def mixnode(nt, fac, a, b, mode='MIX'):
    n = nt.nodes.new('ShaderNodeMix')
    n.data_type, n.blend_type = 'RGBA', mode
    link1(nt, fac, n.inputs['Factor'])
    i = [s for s in n.inputs if s.type == 'RGBA']
    link(nt, a, i[0])
    link(nt, b, i[1])
    return [s for s in n.outputs if s.type == 'RGBA'][0]


def finish(mat, color, glow=False):
    nt = mat.node_tree
    for n in [n for n in nt.nodes if n.type in ('OUTPUT_MATERIAL', 'BSDF_PRINCIPLED', 'EMISSION', 'BSDF_TRANSPARENT', 'MIX_SHADER')]:
        nt.nodes.remove(n)
    out, em = nt.nodes.new('ShaderNodeOutputMaterial'), nt.nodes.new('ShaderNodeEmission')
    nt.links.new(em.outputs[0], out.inputs['Surface'])
    if glow:
        link(nt, color, em.inputs['Color'])
    else:
        ao = nt.nodes.new('ShaderNodeAmbientOcclusion')
        ao.samples, ao.inputs['Distance'].default_value = 8, 1.5
        link(nt, color, ao.inputs['Color'])
        geo, sep = nt.nodes.new('ShaderNodeNewGeometry'), nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(geo.outputs['Normal'], sep.inputs[0])
        r = nt.nodes.new('ShaderNodeMapRange')
        for k, v in zip(('From Min', 'From Max', 'To Min', 'To Max'), (-0.4, 1.0, 0.72, 1.06)):
            r.inputs[k].default_value = v
        nt.links.new(sep.outputs['Z'], r.inputs['Value'])
        nt.links.new(mixnode(nt, 1.0, ao.outputs['Color'], r.outputs['Result'], 'MULTIPLY'), em.inputs['Color'])
    nt.nodes.new('ShaderNodeTexImage').name = 'BAKE'
    return mat


def image(path):
    return bpy.data.images.load(path, check_existing=True)


def flat(name, rgb, glow=False):
    m = bpy.data.materials.get('F_' + name)
    if m is None:
        m = bpy.data.materials.new('F_' + name)
        m.use_nodes = True
        finish(m, srgb(rgb), glow or name.startswith('glow'))
    return m


class Nodes:
    """写程序化地面用的小记号：所有量都按世界坐标取。"""

    def __init__(self, name):
        self.mat = bpy.data.materials.new(name)
        self.mat.use_nodes = True
        self.nt = self.mat.node_tree
        self.pos = self.nt.nodes.new('ShaderNodeNewGeometry').outputs['Position']
        s = self.nt.nodes.new('ShaderNodeSeparateXYZ')
        self.nt.links.new(self.pos, s.inputs[0])
        self.x, self.z = s.outputs['X'], s.outputs['Y']

    def math(self, op, a, b=0.0, c=0.0):
        n = self.nt.nodes.new('ShaderNodeMath')
        n.operation = op
        for s, v in zip(n.inputs, (a, b, c)):
            link1(self.nt, v, s)
        return n.outputs[0]

    def _mapped(self, scale, turn=0.0, shift=0.0):
        m = self.nt.nodes.new('ShaderNodeMapping')
        m.inputs['Scale'].default_value = (scale,) * 3
        m.inputs['Rotation'].default_value = (0, 0, turn)
        m.inputs['Location'].default_value = (shift, shift * 1.7, 0)
        self.nt.links.new(self.pos, m.inputs['Vector'])
        return m.outputs[0]

    def tex(self, path, metres, turn=0.0):
        t = self.nt.nodes.new('ShaderNodeTexImage')
        t.image = image(path)
        self.nt.links.new(self._mapped(1.0 / metres, turn), t.inputs['Vector'])
        return t.outputs['Color']

    def noise(self, scale, detail=3.0, shift=0.0):
        t = self.nt.nodes.new('ShaderNodeTexNoise')
        t.inputs['Scale'].default_value, t.inputs['Detail'].default_value = scale, detail
        self.nt.links.new(self._mapped(1.0, 0.0, shift), t.inputs['Vector'])
        return t.outputs[0]

    def cracks(self, scale, width):
        t = self.nt.nodes.new('ShaderNodeTexVoronoi')
        t.feature = 'DISTANCE_TO_EDGE'
        t.inputs['Scale'].default_value = scale
        self.nt.links.new(self.pos, t.inputs['Vector'])
        return self.step(t.outputs['Distance'], width, 0.0)

    def step(self, v, lo, hi):
        """lo → 0、hi → 1 的平滑过渡；lo > hi 就是反过来。"""
        n = self.nt.nodes.new('ShaderNodeMapRange')
        n.interpolation_type = 'SMOOTHSTEP'
        link1(self.nt, v, n.inputs['Value'])
        n.inputs['From Min'].default_value, n.inputs['From Max'].default_value = min(lo, hi), max(lo, hi)
        n.inputs['To Min'].default_value, n.inputs['To Max'].default_value = (0, 1) if lo < hi else (1, 0)
        return n.outputs['Result']

    def mix(self, fac, a, b, mode='MIX'):
        return mixnode(self.nt, fac, a, b, mode)

    def tint(self, c, rgb):
        return self.mix(1.0, c, rgb, 'MULTIPLY')


# ---------------- 模型库 ----------------

def orient(me):
    """外表面朝外：按有向体积定整件绕序。"""
    vol = 0.0
    me.calc_loop_triangles()
    c = sum((v.co for v in me.vertices), Vector()) / max(1, len(me.vertices))
    for t in me.loop_triangles:
        a, b, d = (me.vertices[i].co - c for i in t.vertices)
        vol += a.dot(b.cross(d))
    if vol < 0:
        me.flip_normals()


def bounds(me):
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get('co', co)
    co = co.reshape(-1, 3)
    return co.min(0), co.max(0)


def ground(me):
    lo, hi = bounds(me)
    me.transform(Matrix.Translation((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2])))
    return me


def decimate(me, budget):
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new('dec', me)
    bpy.context.scene.collection.objects.link(o)
    o.modifiers.new('d', 'DECIMATE').ratio = min(1.0, budget / len(me.polygons))
    out = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    out.name = me.name
    bpy.data.objects.remove(o)
    return out


def tripo(name, budget=None):
    key = 'T:' + name
    if key in library:
        return library[key]
    d = json.load(open(TRIPO + name + '.json', encoding='utf-8'))['mesh']
    me = bpy.data.meshes.new(name)
    me.from_pydata([(p[0], p[2], p[1]) for p in d['v']], [], [tuple(reversed(t)) for t in d['f']])
    uv = me.uv_layers.new(name='UVMap')
    for lp in me.loops:
        uv.data[lp.index].uv = d['uv'][lp.vertex_index]
    m = bpy.data.materials.new('T_' + name)
    m.use_nodes = True
    t = m.node_tree.nodes.new('ShaderNodeTexImage')
    t.image, t.name = image(SKYTEX + 'tripo_' + name + '.png'), 'SRC'
    finish(m, t.outputs['Color'])
    me.materials.append(m)
    orient(me)
    if budget and len(me.polygons) > budget:
        me = decimate(me, budget)
    library[key] = ground(me)
    return me


def adopt(mat):
    """外来材质改成可烘的：取它的本色口。"""
    if mat is None:
        return flat('grey', 0x8A8A84)
    nt = mat.node_tree
    if 'BAKE' in nt.nodes:
        return mat
    for n in nt.nodes:
        if n.type == 'VERTEX_COLOR':
            n.layer_name = 'Color'
    p = first(nt.nodes, 'BSDF_PRINCIPLED')
    if p is None:
        finish(mat, (0.35, 0.35, 0.35))
        return mat
    s = p.inputs['Base Color']
    if not s.links and max(s.default_value[:3]) < 0.02 and max(p.inputs['Emission Color'].default_value[:3]) > 0.1:
        s = p.inputs['Emission Color']
    finish(mat, s.links[0].from_socket if s.links else tuple(s.default_value[:3]))
    return mat


def merge(name, objs, near=None):
    """把一组对象合成一个落地、居中的网格。near：只留离第一个面这么近的部分（从合并散布件里取一个）。"""
    verts, faces, mats, matid, uvs, cols = [], [], [], [], [], []
    for o in objs:
        me, M = o.data, o.matrix_world
        uv = me.uv_layers[0] if len(me.uv_layers) else None
        flip, base = M.determinant() < 0, len(verts)
        verts += [M @ v.co for v in me.vertices]
        slots = []
        for s in (list(me.materials) or [None]):
            s = adopt(s)
            if s not in mats:
                mats.append(s)
            slots.append(mats.index(s))
        ca = me.color_attributes[0] if len(me.color_attributes) else None
        for p in me.polygons:
            idx = list(p.vertices)
            lu = [tuple(uv.data[i].uv) if uv else (0.0, 0.0) for i in p.loop_indices]
            lc = [tuple((ca.data[i] if ca.domain == 'CORNER' else ca.data[me.loops[i].vertex_index]).color) if ca else (1, 1, 1, 1) for i in p.loop_indices]
            if flip:
                idx.reverse()
                lu.reverse()
                lc.reverse()
            faces.append([base + i for i in idx])
            uvs.append(lu)
            cols.append(lc)
            matid.append(slots[min(p.material_index, len(slots) - 1)])
    if near:
        o0 = verts[faces[0][0]].copy()
        keep = [i for i, f in enumerate(faces) if (verts[f[0]] - o0).length < near]
        faces, uvs, cols, matid = ([a[i] for i in keep] for a in (faces, uvs, cols, matid))
        used = sorted({v for f in faces for v in f})
        remap = {v: i for i, v in enumerate(used)}
        verts, faces = [verts[v] for v in used], [[remap[v] for v in f] for f in faces]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new(name='UVMap')
    uv.data.foreach_set('uv', [c for lu in uvs for a in lu for c in a])
    ca = me.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER')
    ca.data.foreach_set('color', [c for lc in cols for a in lc for c in a])
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set('material_index', matid)
    return ground(me)


def glb(path, prefix, near=None, budget=None):
    key = 'G:' + path + prefix
    if key in library:
        return library[key]
    if path not in glb_cache:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        bpy.context.view_layer.update()
        glb_cache[path] = [o for o in bpy.data.objects if o not in before]
        for o in glb_cache[path]:
            o.hide_render = True
    hit = next((o for o in glb_cache[path] if o.name.startswith(prefix)), None)
    if hit is None:
        raise RuntimeError('没有这个部件：%s %s' % (path, prefix))
    me = merge(prefix, [o for o in [hit] + list(hit.children_recursive) if o.type == 'MESH'], near)
    if budget and len(me.polygons) > budget:
        me = ground(decimate(me, budget))
    library[key] = me
    return me


def kit(name):
    key = 'K:' + name
    if key in library:
        return library[key]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=KIT + 'SkyIsland_' + name + '.fbx')
    bpy.context.view_layer.update()
    new = [o for o in bpy.data.objects if o not in before]
    me = merge(name, [o for o in new if o.type == 'MESH'])
    for o in new:
        bpy.data.objects.remove(o)
    library[key] = me
    return me


# ---------------- 换色变体 ----------------

def variant(me, tag, change):
    """同一网格换一套材质。change(节点树, 原颜色口) -> 新颜色口。"""
    key = me.name + '|' + tag
    if key in library:
        return library[key]
    out = me.copy()
    out.name = key
    for i, m in enumerate(me.materials):
        c = m.copy()
        s = first(c.node_tree.nodes, 'AMBIENT_OCCLUSION')
        s = (s or first(c.node_tree.nodes, 'EMISSION')).inputs['Color']
        src = s.links[0].from_socket if s.links else tuple(s.default_value[:3])
        link(c.node_tree, change(c.node_tree, src), s)
        out.materials[i] = c
    library[key] = out
    return out


def toned(me, rgb, tag):
    return variant(me, tag, lambda nt, src: mixnode(nt, 1.0, src, srgb(rgb), 'MULTIPLY'))


def hue(me, shift, sat, val, tag):
    def change(nt, src):
        n = nt.nodes.new('ShaderNodeHueSaturation')
        n.inputs['Hue'].default_value, n.inputs['Saturation'].default_value, n.inputs['Value'].default_value = shift, sat, val
        link(nt, src, n.inputs['Color'])
        return n.outputs[0]
    return variant(me, tag, change)


def snowy(me):
    def change(nt, src):
        geo, sep = nt.nodes.new('ShaderNodeNewGeometry'), nt.nodes.new('ShaderNodeSeparateXYZ')
        nt.links.new(geo.outputs['Normal'], sep.inputs[0])
        r = nt.nodes.new('ShaderNodeMapRange')
        r.interpolation_type = 'SMOOTHSTEP'
        r.inputs['From Min'].default_value, r.inputs['From Max'].default_value = 0.35, 0.6
        nt.links.new(sep.outputs['Z'], r.inputs['Value'])
        return mixnode(nt, r.outputs['Result'], src, srgb(0xE4EEF3))
    return variant(me, 'snow', change)


# ---------------- 发光面 ----------------

def subset(me, keep):
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(f.index)], context='FACES')
    out = me.copy()
    bm.to_mesh(out)
    bm.free()
    return out


def lit(me):
    """同一网格，去掉遮蔽与顶光：发光块用。"""
    out = me.copy()
    for i, m in enumerate(me.materials):
        c = m.copy()
        nt = c.node_tree
        ao = first(nt.nodes, 'AMBIENT_OCCLUSION')
        if ao:
            s = ao.inputs['Color']
            em = first(nt.nodes, 'EMISSION').inputs['Color']
            src = s.links[0].from_socket if s.links else tuple(s.default_value[:3])
            for l in list(em.links):
                nt.links.remove(l)
            link(nt, src, em)
        out.materials[i] = c
    return out


def split_blue(me):
    """贴图里青蓝的面（水晶、水）归发光块，其余留在原处。"""
    key = 'S:' + me.name
    if key in library:
        return library[key]
    img = me.materials[0].node_tree.nodes['SRC'].image
    w, h = img.size
    px = np.array(img.pixels[:], np.float32).reshape(h, w, 4)
    uv, blue = me.uv_layers['UVMap'].data, set()
    for p in me.polygons:
        u = sum(uv[i].uv[0] for i in p.loop_indices) / p.loop_total % 1.0
        v = sum(uv[i].uv[1] for i in p.loop_indices) / p.loop_total % 1.0
        r, _, b = px[min(h - 1, int(v * h)), min(w - 1, int(u * w)), :3]
        if b > r * 1.25 and b > 0.35:
            blue.add(p.index)
    library[key] = (subset(me, lambda i: i not in blue), lit(subset(me, lambda i: i in blue)) if blue else None)
    return library[key]


# ---------------- 摆放 ----------------

def add(chunk, me, M=None, glow=False):
    o = bpy.data.objects.new(me.name, me)
    o.matrix_world = M or Matrix.Identity(4)
    chunks.setdefault('glow' if glow else chunk, []).append(o)


def put(chunk, me, x, z, yaw=0.0, h=None, w=None, y=0.0, solid=True, glow=False, shrink=0.86):
    """h / w：目标高度 / 最长水平边（米）。solid：登记一个按占地收一圈的碰撞盒。glow：青蓝的面归发光块。"""
    lo, hi = bounds(me)
    size = hi - lo
    k = float(h / size[2] if h else w / max(size[0], size[1]))
    M = Matrix.Translation((x, z, y)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Scale(k, 4)
    if glow:
        me, shine = split_blue(me)
        if shine is not None:
            add(chunk, shine, M, True)
    add(chunk, me, M)
    if solid:
        solids.append([round(float(v), 2) for v in (x, z, size[0] * k * shrink, size[2] * k + y, size[1] * k * shrink, -yaw)])


def lamp(x, z, y, size, rgb, power=1.0):
    lamps.append([round(x, 2), round(y, 2), round(z, 2), size] + [round((((rgb >> s) & 255) / 255) ** 1.6 * power, 3) for s in (16, 8, 0)])


def mesh_of(name, verts, faces, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.uv_layers.new(name='UVMap')
    me.materials.append(mat)
    me.update()
    orient(me)
    return me


def box(chunk, mat, x, z, y, sx, sy, sz, yaw=0.0, pitch=0.0, roll=0.0, solid=False):
    """sx 左右、sy 高、sz 前后；y 是底面高度。"""
    v = [(i * sx / 2, j * sz / 2, k * sy / 2) for k in (-1, 1) for j in (-1, 1) for i in (-1, 1)]
    f = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    M = Matrix.Translation((x, z, y + sy / 2)) @ Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Y')
    add(chunk, mesh_of('box', v, f, mat), M, mat.name.startswith('F_glow'))
    if solid:
        solids.append([round(float(a), 2) for a in (x, z, sx, y + sy, sz, -yaw)])


def tube(chunk, mat, pts, radii, sides=7):
    """沿折线的圆管：骨头、绳子。"""
    verts, faces = [], []
    for i, p in enumerate(pts):
        d = (Vector(pts[min(i + 1, len(pts) - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        a = d.cross(Vector((0, 0, 1)))
        a = a.normalized() if a.length > 0.05 else Vector((1, 0, 0))
        b = d.cross(a).normalized()
        r = radii[i] if isinstance(radii, (list, tuple)) else radii
        verts += [Vector(p) + (a * math.cos(t) + b * math.sin(t)) * r for t in (2 * math.pi * k / sides for k in range(sides))]
    for i in range(len(pts) - 1):
        for k in range(sides):
            a, b = i * sides + k, i * sides + (k + 1) % sides
            faces.append((a, b, b + sides, a + sides))
    faces += [tuple(range(sides)), tuple(range((len(pts) - 1) * sides, len(pts) * sides))]
    add(chunk, mesh_of('tube', verts, faces, mat))


def drum(chunk, mat, x, z, y, r, h, sides=14, top=None):
    v = [(math.cos(2 * math.pi * k / sides) * (r if j == 0 else top or r), math.sin(2 * math.pi * k / sides) * (r if j == 0 else top or r), j * h) for j in (0, 1) for k in range(sides)]
    f = [(k, (k + 1) % sides, sides + (k + 1) % sides, sides + k) for k in range(sides)] + [tuple(range(sides, 2 * sides)), tuple(range(sides))]
    add(chunk, mesh_of('drum', v, f, mat), Matrix.Translation((x, z, y)), mat.name.startswith('F_glow'))


def ball(chunk, mat, x, z, r, squash=0.62):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r)
    me = bpy.data.meshes.new('ball')
    bm.to_mesh(me)
    bm.free()
    me.uv_layers.new(name='UVMap')
    me.materials.append(mat)
    add(chunk, me, Matrix.Translation((x, z, r * 0.15)) @ Matrix.Diagonal((1.3, 1.0, squash, 1)))


# ---------------- 合并、烘焙、导出 ----------------

def join(name, objs):
    sc = bpy.context.scene
    for o in objs:
        o.data = o.data.copy()
        sc.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = name
    bm = bmesh.new()
    bm.from_mesh(o.data)
    dead = [f for f in bm.faces if f.normal.dot(TO_CAMERA) < -0.28 or f.calc_center_median().z < -0.12]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


def bake(o, size, out):
    me = o.data
    t = me.uv_layers.new(name='Bake')
    me.uv_layers['UVMap'].active_render = True
    me.uv_layers.active = t
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.0)
    bpy.ops.uv.select_all(action='SELECT')
    bpy.ops.uv.average_islands_scale()
    bpy.ops.uv.pack_islands(rotate=True, margin_method='FRACTION', margin=1.6 / size)
    bpy.ops.object.mode_set(mode='OBJECT')
    img = bpy.data.images.new('bake_' + o.name, size, size, alpha=False)
    for m in {m for m in me.materials if m}:
        nt = m.node_tree
        for n in nt.nodes:
            n.select = False
        b = nt.nodes['BAKE']
        b.image, b.select = img, True
        nt.nodes.active = b
    sc = bpy.context.scene
    sc.cycles.samples = 12
    sc.render.bake.margin = 6
    sc.render.bake.use_selected_to_active = False
    bpy.ops.object.bake(type='EMIT')
    img.filepath_raw, img.file_format = out + '/' + o.name + '.png', 'PNG'
    img.save()


def export(o, out):
    """BRMS 浮点网格：Unity 坐标 (x, 高, z)，绕序翻一次；同位置、同法线、同贴图坐标的顶点合并。"""
    me = o.data
    me.calc_loop_triangles()
    uv, seen, pos, nrm, uvs, idx = me.uv_layers['Bake'].data, {}, [], [], [], []
    for t in me.loop_triangles:
        for k in (0, 2, 1):
            li = t.loops[k]
            v, n, u = me.vertices[me.loops[li].vertex_index].co, me.corner_normals[li].vector, uv[li].uv
            key = (round(v.x, 3), round(v.y, 3), round(v.z, 3), round(n.x, 2), round(n.y, 2), round(n.z, 2), round(u.x, 5), round(u.y, 5))
            i = seen.get(key)
            if i is None:
                i = seen[key] = len(pos)
                pos.append((v.x, v.z, v.y))
                nrm.append((n.x, n.z, n.y))
                uvs.append((min(1, max(0, u.x)), min(1, max(0, u.y))))
            idx.append(i)
    p, n, u = (np.array(a, np.float32) for a in (pos, nrm, uvs))
    bits = 32 if len(pos) > 65535 else 16
    raw = b'BRMS' + struct.pack('<iiii', 1, len(pos), len(idx), bits) + p.min(0).tobytes() + p.max(0).tobytes()
    raw += p.tobytes() + n.tobytes() + u.tobytes() + np.array(idx, np.uint32 if bits == 32 else np.uint16).tobytes()
    with open(out + '/' + o.name + '.mesh.bin', 'wb') as f:
        f.write(raw)
    print('HOLLOW_MESH', o.name, 'verts', len(pos), 'tris', len(idx) // 3, flush=True)


def preview(path, x, z, span):
    sc = bpy.context.scene
    cam = bpy.data.cameras.new('c')
    o = bpy.data.objects.new('c', cam)
    sc.collection.objects.link(o)
    sc.camera = o
    cam.lens_unit, cam.angle, cam.clip_end = 'FOV', math.radians(38), 400
    o.location = Vector((x, z, 0)) + TO_CAMERA * (span / 2 / math.tan(cam.angle / 2))
    o.rotation_euler = (-TO_CAMERA).to_track_quat('-Z', 'Y').to_euler()
    sc.cycles.samples = 10
    sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
    sc.view_settings.view_transform = 'Standard'
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
