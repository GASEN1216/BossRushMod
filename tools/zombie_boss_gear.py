"""丧尸模式五只 Boss 的外形部件 · 第 1 步（Blender，全程脚本建模）：网格 + 烘好的颜色贴图 + 预览图。

2026-12-03 起取代运行时拼的纯色锥体与荧光圈：部件带网格法线与贴图，进游戏用官方 SodaLit 材质受光，和场景同一套画风。
坐标：Blender 里正面 −Y、上 +Z、单位米，按官方丧尸站姿摆（导出的 DuckBody：半径约 0.28，头顶约 1.27，手在 x ±0.33、z 0.29）。
每个部件挂一个官方插槽，导出前换算到插槽空间（SOCKETS，隔离进程里读出的站姿），运行时在插槽原点不转、不缩放地挂上。

用法（后台 Blender，必须带 --python-exit-code 1 并看 GEAR_PASS）：
    D:/blender/blender.exe -b --python-exit-code 1 --python tools/zombie_boss_gear.py -- --out-dir <工作目录> [--only titan,hunter] [--body <站姿 obj>]
第 2 步：python -X utf8 tools/zombie_boss_gear_pack.py --mesh-dir <同一工作目录>
"""

import argparse
import json
import math
import random
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_mesh as csm  # noqa: E402

TEX_SIZE = 512

# 插槽在模型根空间的位置（Unity 坐标）、绕 X 的俯仰角、世界缩放：2026-12-03 隔离进程读出（站立姿势）。
SOCKETS = {
    'free': ((0.0, 0.0, 0.0), 0.0, 1.0),
    'head': ((0.0, 0.991, 0.0), 0.0, 1.218),
    'body': ((0.0, 0.469, -0.031), 1.0, 1.0),
    'rhand': ((0.334, 0.294, 0.016), 64.0, 1.0),
    'lhand': ((-0.334, 0.280, 0.022), 64.0, 1.0),
}


# ---------------------------------------------------------------- 基本形

def rgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in c) + (1.0,)


class Kit:
    """把零件攒成一组物体，每个零件一种底色（写在顶点色里，烘贴图时再加明暗、磨边与杂色）。"""

    def __init__(self, seed):
        self.parts = []
        self.rand = random.Random(seed)

    def add(self, bm, color, bevel=0.0, smooth=True, subsurf=0, tip=None, glow=0.0, rough=0.0):
        me = bpy.data.meshes.new('part')
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.to_mesh(me)
        bm.free()
        ob = bpy.data.objects.new('part', me)
        bpy.context.scene.collection.objects.link(ob)
        if bevel > 0:
            m = ob.modifiers.new('b', 'BEVEL')
            m.width, m.segments, m.limit_method, m.angle_limit = bevel, 2, 'ANGLE', math.radians(25)
        if subsurf > 0:
            m = ob.modifiers.new('s', 'SUBSURF')
            m.levels = m.render_levels = subsurf
        bpy.context.view_layer.objects.active = ob
        for x in bpy.context.selected_objects:
            x.select_set(False)
        ob.select_set(True)
        for m in list(ob.modifiers):
            bpy.ops.object.modifier_apply(modifier=m.name)
        me = ob.data
        if rough > 0:
            for v in me.vertices:
                v.co += v.normal * (noise.noise(v.co * 9.0) * rough)
        attr = me.color_attributes.new('Col', 'FLOAT_COLOR', 'POINT')
        base, end = rgb(color), rgb(tip) if tip and not callable(tip) else None
        zs = [v.co.z for v in me.vertices]
        lo, hi = min(zs), max(zs)
        for i, v in enumerate(me.vertices):
            c = base
            if callable(tip):
                c = tip(v.co)
            elif end is not None:
                t = (v.co.z - lo) / max(hi - lo, 1e-5)
                c = tuple(a + (b - a) * t for a, b in zip(base, end))
            attr.data[i].color = (c[0], c[1], c[2], 1.0 - glow)   # alpha = 1 − 自发光程度（烘贴图时跳过压暗）
        for p in me.polygons:
            p.use_smooth = smooth
        self.parts.append(ob)
        return ob

    # -- 形状 --

    def rock(self, at, size, color, tip=None, points=15, bevel=0.018, glow=0.0):
        """凸包石块：随机点撒在椭球上取凸包再倒角，棱面清楚、边缘圆润。"""
        bm = bmesh.new()
        for _ in range(points):
            while True:
                v = Vector([self.rand.uniform(-1, 1) for _ in range(3)])
                if 0.1 < v.length < 1:
                    break
            v.normalize()
            v *= self.rand.uniform(0.86, 1.06)
            bm.verts.new(Vector((v.x * size[0], v.y * size[1], v.z * size[2])) + Vector(at))
        r = bmesh.ops.convex_hull(bm, input=bm.verts[:])
        for g in set(r.get('geom_interior', []) + r.get('geom_unused', [])):
            if isinstance(g, bmesh.types.BMVert) and g.is_valid:
                bm.verts.remove(g)
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(14), verts=bm.verts[:], edges=bm.edges[:])
        return self.add(bm, color, bevel=bevel, smooth=True, tip=tip, glow=glow)

    def box(self, at, size, color, rot=(0, 0, 0), bevel=0.012, tip=None, taper=0.0, warp=0.0, cuts=0):
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        if cuts:
            bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=cuts, use_grid_fill=True)
        m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 4, 'X')
        for v in bm.verts:
            k = 1.0 - taper * (v.co.z + 0.5)
            p = Vector((v.co.x * size[0] * k, v.co.y * size[1], v.co.z * size[2]))
            if warp:
                p += Vector([self.rand.uniform(-warp, warp) for _ in range(3)])
            v.co = m @ p
        return self.add(bm, color, bevel=bevel, tip=tip)

    def ball(self, at, size, color, tip=None, seg=16, rings=10, rot=(0, 0, 0), rough=0.0, glow=0.0):
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
        s = size if isinstance(size, (tuple, list)) else (size, size, size)
        m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 4, 'X')
        for v in bm.verts:
            v.co = m @ Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
        return self.add(bm, color, tip=tip, rough=rough, glow=glow)

    def tube(self, pts, radii, color, tip=None, seg=8, flat=1.0, glow=0.0):
        """沿折线扫出来的锥管：角、爪、骨头、绳子。半径给 0 就收成尖。"""
        pts = [Vector(p) for p in pts]
        bm = bmesh.new()
        rings, up = [], Vector((0.0, 0.0, 1.0))
        for i, p in enumerate(pts):
            d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            side = d.cross(up)
            if side.length < 0.05:
                side = d.cross(Vector((1.0, 0.0, 0.0)))
            side.normalize()
            nor = side.cross(d).normalized()
            r = max(radii[i], 0.0015)
            rings.append([bm.verts.new(p + side * math.cos(a) * r + nor * math.sin(a) * r * flat)
                          for a in (2 * math.pi * j / seg for j in range(seg))])
        for a, b in zip(rings, rings[1:]):
            for j in range(seg):
                bm.faces.new((a[j], a[(j + 1) % seg], b[(j + 1) % seg], b[j]))
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
        return self.add(bm, color, tip=tip, glow=glow)

    def lathe(self, at, profile, color, seg=24, rot=(0, 0, 0), wave=0.0, waves=3, tip=None, bite=None, rough=0.0):
        """旋转体：profile = [(半径, 高)]。wave 让外缘上下起伏（帽檐、菌盖），bite = (角度, 宽度, 深度) 在外缘咬掉一口。"""
        bm = bmesh.new()
        m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 4, 'X')
        rmax = max(p[0] for p in profile)
        rings = []
        for r, z in profile:
            if r < 1e-4:
                rings.append([bm.verts.new(m @ Vector((0, 0, z)))])
                continue
            ring = []
            for j in range(seg):
                a = 2 * math.pi * j / seg
                k = r
                if bite:
                    d = abs((a - math.radians(bite[0]) + math.pi) % (2 * math.pi) - math.pi)
                    if d < math.radians(bite[1]) and r > rmax * 0.72:
                        k = r * (1 - bite[2] * (0.75 + 0.25 * math.cos(j * 2.6)))
                ring.append(bm.verts.new(m @ Vector((k * math.cos(a), k * math.sin(a), z + wave * math.sin(a * waves + 0.7) * (r / rmax) ** 3))))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            if len(a) == 1 and len(b) == 1:
                continue
            for j in range(seg):
                if len(a) == 1:
                    bm.faces.new((a[0], b[(j + 1) % seg], b[j]))
                elif len(b) == 1:
                    bm.faces.new((a[j], a[(j + 1) % seg], b[0]))
                else:
                    bm.faces.new((a[j], a[(j + 1) % seg], b[(j + 1) % seg], b[j]))
        return self.add(bm, color, tip=tip, rough=rough)

    def strip(self, pts, width, color, thick=0.014, torn=True, side=(1, 0, 0), tip=None):
        """布条：沿折线的扁带，末端撕成锯齿。"""
        pts, side = [Vector(p) for p in pts], Vector(side).normalized()
        bm = bmesh.new()
        cols = 5
        grid = []
        for i, p in enumerate(pts):
            w = width * (1.0 - 0.35 * i / (len(pts) - 1))
            row = []
            for j in range(cols):
                q = p + side * w * (j / (cols - 1) - 0.5)
                d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
                q += d.cross(side) * 0.018 * math.sin(i * 1.7 + j * 1.3)
                if torn and i == len(pts) - 1:
                    q += d * (0.09 if j % 2 else -0.05) * self.rand.uniform(0.7, 1.2)
                row.append(bm.verts.new(q))
            grid.append(row)
        for a, b in zip(grid, grid[1:]):
            for j in range(cols - 1):
                bm.faces.new((a[j], a[j + 1], b[j + 1], b[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=thick)
        return self.add(bm, color, tip=tip)

    def ring(self, at, major, minor, color, rot=(0, 0, 0), stretch=1.0, seg=14):
        bm = bmesh.new()
        m = Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(rot[2]), 4, 'Z') @ Matrix.Rotation(math.radians(rot[1]), 4, 'Y') @ Matrix.Rotation(math.radians(rot[0]), 4, 'X')
        rows = []
        for i in range(seg):
            a = 2 * math.pi * i / seg
            c = Vector((math.cos(a) * major * stretch, math.sin(a) * major, 0))
            o = Vector((math.cos(a), math.sin(a), 0))
            rows.append([bm.verts.new(m @ (c + o * math.cos(b) * minor + Vector((0, 0, math.sin(b) * minor)))) for b in (2 * math.pi * j / 6 for j in range(6))])
        for i in range(seg):
            a, b = rows[i], rows[(i + 1) % seg]
            for j in range(6):
                bm.faces.new((a[j], b[j], b[(j + 1) % 6], a[(j + 1) % 6]))
        return self.add(bm, color)

    def chain(self, pts, link, color):
        """一串链环：一环正一环侧。"""
        for i, (a, b) in enumerate(zip(pts, pts[1:])):
            a, b = Vector(a), Vector(b)
            mid, d = (a + b) / 2, (b - a)
            yaw, pitch = math.degrees(math.atan2(d.y, d.x)), -math.degrees(math.asin(max(-1, min(1, d.z / max(d.length, 1e-5)))))
            self.ring(mid, link, link * 0.30, color, rot=(90 if i % 2 else 0, pitch, yaw), stretch=d.length / link / 1.45, seg=10)

    def bone(self, a, b, r, color='D9C9A3'):
        a, b = Vector(a), Vector(b)
        self.tube([a, a.lerp(b, 0.2), a.lerp(b, 0.8), b], [r * 1.1, r * 0.78, r * 0.78, r * 1.1], color)
        d = (b - a).normalized()
        s = d.cross(Vector((0, 1, 0)))
        s = s.normalized() if s.length > 0.05 else Vector((1, 0, 0))
        for end in (a, b):
            for k in (-1, 1):
                self.ball(end + s * r * 0.85 * k, r * 1.15, color, seg=10, rings=7)

    def skull(self, at, r, face=(0, -1, 0)):
        at, f = Vector(at), Vector(face).normalized()
        s = f.cross(Vector((0, 0, 1))).normalized()
        self.ball(at, (r, r, r * 0.95), 'E2D3AE', seg=16, rings=10)
        self.ball(at + f * r * 0.62 - Vector((0, 0, r * 0.62)), (r * 0.62, r * 0.55, r * 0.42), 'D6C59C', seg=12, rings=8)
        for k in (-1, 1):
            self.ball(at + f * r * 0.80 + s * r * 0.42 * k + Vector((0, 0, r * 0.02)), r * 0.30, '1E1712', seg=10, rings=7)
        for k in (-2, -1, 0, 1, 2):
            self.box(at + f * r * 1.12 + s * r * 0.17 * k - Vector((0, 0, r * 0.82)), (r * 0.13, r * 0.10, r * 0.26), 'EDE1C2', bevel=r * 0.02)


# ---------------------------------------------------------------- 五只 Boss

ROCK, ROCK_TOP, MOSS, IRON, RUST = '5D554B', 'A79E8B', '7E8C42', '4B4A4C', '8A5434'


def titan_body(k):
    for s in (-1, 1):
        big = 1.12 if s < 0 else 1.0
        k.rock((s * 0.43, 0.02, 0.70), (0.25 * big, 0.27 * big, 0.21 * big), ROCK, tip=ROCK_TOP, points=18, bevel=0.022, glow=1.0)
        k.rock((s * 0.36, 0.10, 0.90), (0.15, 0.16, 0.13), '6A6155', tip='B3AA95', bevel=0.016)
        k.rock((s * 0.60, 0.03, 0.86), (0.10, 0.11, 0.14), ROCK, tip='9E9581', bevel=0.014)
        k.rock((s * 0.52, -0.16, 0.52), (0.12, 0.10, 0.11), '574F46', tip='8C8371', bevel=0.014)
        k.ball((s * 0.46, 0.08, 0.90), (0.15, 0.13, 0.035), MOSS, tip='A2AE58', rot=(0, s * 14, 0), rough=0.02, seg=14, rings=8)
    # 背上插着一块断碑
    k.box((0.0, 0.40, 0.78), (0.50, 0.13, 0.62), '8A857A', rot=(-13, 4, 0), bevel=0.03, tip='BDB7A7', warp=0.015)
    k.ball((0.022, 0.335, 1.09), (0.245, 0.062, 0.14), 'B7B1A1', rot=(-13, 4, 0), seg=18, rings=10)
    k.box((0.0, 0.472, 0.86), (0.045, 0.03, 0.30), '4C473F', rot=(-13, 4, 0), bevel=0.006)
    k.box((0.0, 0.480, 0.93), (0.20, 0.03, 0.045), '4C473F', rot=(-13, 4, 0), bevel=0.006)
    k.rock((0.18, 0.40, 0.42), (0.15, 0.13, 0.13), ROCK, tip=ROCK_TOP)
    k.rock((-0.16, 0.42, 0.46), (0.12, 0.11, 0.15), '665E53', tip=ROCK_TOP)
    # 胸前一道铁链，肚子上露出肋骨
    pts = [(-0.36, -0.17, 0.66), (-0.27, -0.26, 0.60), (-0.16, -0.305, 0.55), (-0.04, -0.32, 0.525), (0.08, -0.315, 0.54), (0.19, -0.295, 0.58), (0.29, -0.24, 0.64), (0.36, -0.15, 0.70)]
    k.chain(pts, 0.052, '5B5A5C')
    k.ball((0.0, -0.225, 0.33), (0.15, 0.06, 0.13), '3A1D1A', seg=16, rings=10)
    for i in range(3):
        z = 0.40 - i * 0.065
        w = 0.135 - i * 0.012
        k.tube([(-w, -0.245, z + 0.01), (-w * 0.5, -0.29, z - 0.006), (0, -0.302, z - 0.012), (w * 0.5, -0.29, z - 0.006), (w, -0.245, z + 0.01)],
               [0.012, 0.019, 0.02, 0.019, 0.012], 'DCCBA2')


def titan_head(k):
    k.rock((0.0, 0.07, 1.22), (0.29, 0.27, 0.11), ROCK, tip=ROCK_TOP, points=20, glow=0.5)
    for x, y, h, a in ((-0.20, 0.02, 0.25, -16), (-0.07, -0.10, 0.33, -5), (0.08, -0.09, 0.28, 6), (0.21, 0.04, 0.23, 18), (0.05, 0.20, 0.20, 4)):
        k.box((x, y, 1.26 + h * 0.36), (0.125, 0.10, h), '6A6155', tip='BDB49D', rot=(-6, a, a * 1.4), bevel=0.018, taper=0.34, warp=0.012)
    for s in (-1, 1):
        k.rock((s * 0.28, 0.02, 1.12), (0.075, 0.13, 0.12), ROCK, tip='9E9581')


def titan_fist(side):
    def build(k):
        x = -0.334 * side     # Unity +x（右手）= Blender −x
        k.rock((x, -0.02, 0.27), (0.215, 0.225, 0.20), ROCK, tip=ROCK_TOP, points=22, bevel=0.03, glow=0.9)
        for i, dx in enumerate((-0.105, 0.0, 0.105)):
            k.box((x + dx, -0.195, 0.25 + 0.016 * (i == 1)), (0.092, 0.13, 0.15), '6A6155', tip='C2B9A2', rot=(8, 0, dx * 60), bevel=0.026, warp=0.01)
        k.ring((x, 0.075, 0.375), 0.155, 0.034, RUST, rot=(58, 0, 0), seg=18)
    return build


def hunter_head(k):
    leather, dark = '5A3A22', '9A6A3E'
    k.lathe((0.0, 0.01, 1.06), [(0.30, 0.0), (0.40, 0.0), (0.585, -0.045), (0.60, -0.030), (0.585, -0.012), (0.42, 0.035), (0.325, 0.055),
                                (0.315, 0.16), (0.285, 0.265), (0.19, 0.325), (0.09, 0.30), (0.0, 0.285)], leather, seg=36, rot=(7, -4, 0), wave=0.038, waves=3,
            tip=dark, bite=(318, 24, 0.26), rough=0.006)
    k.lathe((0.0, 0.01, 1.06), [(0.322, 0.055), (0.345, 0.062), (0.342, 0.118), (0.316, 0.125)], '8E2A22', seg=36, rot=(7, -4, 0))
    for i in range(7):   # 帽箍上别着一圈獠牙
        a = math.radians(-90 + (i - 3) * 21)
        p = Vector((math.cos(a) * 0.35, math.sin(a) * 0.35 + 0.01, 1.125 - 0.035 * math.sin(a)))
        k.tube([p, p + Vector((math.cos(a) * 0.035, math.sin(a) * 0.035, 0.045)), p + Vector((math.cos(a) * 0.03, math.sin(a) * 0.03, 0.10))], [0.021, 0.015, 0.002], 'E6D7AF', seg=6)
    k.tube([(0.30, 0.10, 1.16), (0.40, 0.22, 1.32), (0.43, 0.36, 1.42)], [0.012, 0.01, 0.006], '3A2A1C', seg=5)
    k.strip([(0.31, 0.11, 1.17), (0.37, 0.19, 1.29), (0.42, 0.28, 1.39), (0.44, 0.42, 1.44)], 0.085, 'A93A2A', side=(0.8, -0.3, 0.4), tip='D7C39A', thick=0.008)


def hunter_body(k):
    red, light = '64211B', 'A2442F'
    k.lathe((0.0, 0.0, 0.565), [(0.235, -0.05), (0.315, -0.055), (0.345, -0.01), (0.325, 0.05), (0.265, 0.065)], red, seg=26, wave=0.012, waves=5, tip=light, rough=0.02)
    k.strip([(0.10, 0.27, 0.60), (0.15, 0.46, 0.62), (0.20, 0.66, 0.54), (0.24, 0.86, 0.50), (0.24, 1.02, 0.38)], 0.24, red, side=(1, 0.1, 0.15), tip=light)
    k.strip([(-0.06, 0.28, 0.58), (-0.11, 0.45, 0.54), (-0.19, 0.62, 0.42), (-0.24, 0.76, 0.34)], 0.19, '6A1E1A', side=(1, -0.1, -0.1), tip='A33C2A')
    # 斜挎子弹带
    n = 26
    pts = []
    for i in range(n + 1):
        a = 2 * math.pi * i / n
        pts.append(Vector((math.cos(a) * 0.305, math.sin(a) * 0.30 + 0.01, 0.36 + 0.17 * math.cos(a))))
    k.tube(pts, [0.030] * (n + 1), '4A2E1B', flat=0.42, seg=6)
    for i in range(15, 25):
        p = pts[i]
        o = Vector((p.x, p.y, 0)).normalized()
        k.tube([p + o * 0.03 - Vector((0, 0, 0.032)), p + o * 0.034 + Vector((0, 0, 0.028)), p + o * 0.034 + Vector((0, 0, 0.052))], [0.0165, 0.0165, 0.006], 'C6963F', tip='E8CB7B', seg=6)
    # 背后三根骨矛
    for i, (x, l) in enumerate(((-0.17, 0.78), (-0.05, 0.92), (0.07, 0.72))):
        a, b = Vector((x * 0.8, 0.30, 0.32)), Vector((x * 2.0, 0.44, 0.32 + l))
        k.tube([a, a.lerp(b, 0.78)], [0.017, 0.017], '6B4A2E', seg=6)
        t = a.lerp(b, 0.78)
        k.tube([t - (b - a) * 0.05, t + (b - a) * 0.06, b], [0.018, 0.045, 0.002], 'C9B88E', tip='F0E4C4', seg=5, flat=0.45)
    k.lathe((-0.04, 0.335, 0.17), [(0.0, 0.0), (0.10, 0.0), (0.115, 0.30), (0.10, 0.30), (0.09, 0.24), (0.0, 0.24)], '5B3A22', seg=14, rot=(-7, -8, 0), tip='8A5F38')


def hunter_claw(side):
    def build(k):
        x = -0.334 * side
        k.lathe((x, 0.03, 0.30), [(0.075, -0.06), (0.098, -0.05), (0.10, 0.05), (0.078, 0.07)], '6A4328', seg=14, rot=(60, 0, 0), tip='8F6240', rough=0.01)
        for i, dx in enumerate((-0.075, 0.0, 0.075)):
            o = -dx * 0.8
            k.tube([(x + dx * 0.7, -0.03, 0.30), (x + dx * 1.25, -0.17, 0.335), (x + dx * 1.45 + o * 0.2, -0.31, 0.27), (x + dx * 1.2 + o * 0.4, -0.40 - 0.03 * (i == 1), 0.14)],
                   [0.030, 0.034, 0.024, 0.002], 'B9A67D', tip=lambda c: rgb('8E2A20') if c.y < -0.33 else (rgb('D9C79C') if c.y < -0.12 else rgb('A5906A')), seg=7, flat=0.7)
    return build


def zombie_head(k, at, s, yaw, tilt, skin, top):
    """从身上长出来的一颗小丧尸头：和官方丧尸同一张脸（白眼、黑嘴）。"""
    q = Matrix.Rotation(math.radians(yaw), 3, 'Z') @ Matrix.Rotation(math.radians(tilt), 3, 'X')
    at = Vector(at)
    f, r, u = q @ Vector((0, -1, 0)), q @ Vector((1, 0, 0)), q @ Vector((0, 0, 1))
    e = (math.degrees(q.to_euler().x), math.degrees(q.to_euler().y), math.degrees(q.to_euler().z))
    k.ball(at, (0.25 * s, 0.25 * s, 0.30 * s), skin, tip=top, rot=e, seg=20, rings=14)
    for d in (-1, 1):
        k.ball(at + f * 0.205 * s + r * 0.105 * s * d + u * 0.02 * s, 0.082 * s, 'F4F0E2', seg=12, rings=8)
    k.ball(at + f * 0.215 * s - u * 0.115 * s, (0.10 * s, 0.045 * s, 0.052 * s), '1D2A18', rot=e, seg=14, rings=8)
    for d in (-1, 0, 1):
        k.box(at + f * 0.252 * s - u * 0.085 * s + r * 0.05 * s * d, (0.026 * s, 0.018 * s, 0.032 * s), 'EDE4C4', rot=e, bevel=0.003)


SKIN, SKIN_TOP, OOZE, OOZE_TOP = '62702F', '9AA358', '8F5420', 'DFA746'


def splitter_bud(side):
    def build(k):
        if side > 0:
            zombie_head(k, (0.40, -0.02, 0.83), 0.88, 26, -14, SKIN, SKIN_TOP)
            base, r = Vector((0.27, 0.0, 0.68)), 0.17
        else:
            zombie_head(k, (-0.35, 0.18, 0.98), 0.70, -42, -10, SKIN, SKIN_TOP)
            base, r = Vector((-0.24, 0.12, 0.80)), 0.14
        k.ball(base, (r, r, r * 0.9), '5A3A1C', tip='8E4F2A', rough=0.03, seg=16, rings=10)
        for i in range(7):   # 根部一圈脓泡
            a = i * 0.9 + side
            p = base + Vector((math.cos(a) * r * 0.9, math.sin(a) * r * 0.9, math.sin(i * 2.1) * r * 0.5))
            k.ball(p, r * k.rand.uniform(0.26, 0.42), OOZE, tip=OOZE_TOP, seg=10, rings=7)
    return build


def splitter_body(k):
    # 胸口到后背裂开一道口子，往外淌脓
    k.ball((0.02, -0.215, 0.42), (0.075, 0.065, 0.22), '3D1A14', rot=(0, 10, 0), seg=14, rings=10)
    for i in range(6):
        z = 0.27 + i * 0.062
        k.tube([(-0.075, -0.262, z), (0.02, -0.292, z + 0.018), (0.115, -0.255, z + 0.012)], [0.011, 0.013, 0.011], 'CDBB8E', seg=6)
    for x, y, z, r, l in ((0.0, -0.285, 0.30, 0.035, 0.16), (0.06, -0.28, 0.36, 0.026, 0.11), (-0.05, -0.272, 0.40, 0.022, 0.12)):
        k.tube([(x, y, z), (x * 1.1, y - 0.015, z - l * 0.6), (x * 1.1, y - 0.012, z - l)], [r * 0.7, r * 0.8, r * 1.1], OOZE, tip=OOZE_TOP, seg=8)
    for i in range(16):  # 背上的脓包
        a = math.radians(90 + k.rand.uniform(-62, 62))
        z = k.rand.uniform(0.30, 0.80)
        r = k.rand.uniform(0.045, 0.105)
        k.ball((math.cos(a) * 0.27, math.sin(a) * 0.28, z), (r, r, r * 0.95), OOZE, tip=OOZE_TOP if i % 3 else 'E4CF7A', seg=12, rings=8)


def splitter_head(k):
    zombie_head(k, (0.11, 0.06, 1.33), 0.52, 14, -16, SKIN, SKIN_TOP)
    k.ball((0.09, 0.05, 1.22), (0.15, 0.15, 0.075), '5A3A1C', tip='8E4F2A', rough=0.03, seg=16, rings=8)
    for i in range(6):
        a = i * 1.05
        k.ball((0.09 + math.cos(a) * 0.14, 0.05 + math.sin(a) * 0.14, 1.205), k.rand.uniform(0.03, 0.055), OOZE, tip=OOZE_TOP, seg=10, rings=7)


WOOD, WOOD_TOP, BONE = '6B4A2C', 'A67C4C', 'D9C9A3'


def shielder_body(k):
    # 身前的拒马大盾：木板、铁箍、兽骨
    c = Vector((0.06, -0.50, 0.50))
    for i in range(5):
        a = (i - 2) * 11
        x = (i - 2) * 0.162
        h = (0.74, 0.86, 0.93, 0.82, 0.70)[i]
        k.box(c + Vector((x, 0.028 * abs(i - 2) ** 1.6, (h - 0.82) * 0.5)), (0.150, 0.060, h), WOOD if i % 2 else '7A5634', rot=(0, (i % 2 - 0.5) * 3, a), bevel=0.014, tip=WOOD_TOP, warp=0.008, taper=0.06)
    for z in (0.26, 0.70):
        k.tube([c + Vector((x, -0.052 + 0.10 * (x / 0.4) ** 2, z - 0.5)) for x in (-0.41, -0.27, -0.13, 0, 0.13, 0.27, 0.41)], [0.030] * 7, IRON, tip='77767A', flat=1.5, seg=6)
        for x in (-0.32, -0.16, 0.16, 0.32):
            k.ball(c + Vector((x, -0.088 + 0.10 * (x / 0.4) ** 2, z - 0.5)), 0.026, '8D8C90', seg=8, rings=6)
    k.skull(c + Vector((0.0, -0.125, 0.02)), 0.125)
    k.bone(c + Vector((-0.27, -0.10, -0.15)), c + Vector((0.27, -0.10, 0.17)), 0.026)
    k.bone(c + Vector((0.27, -0.10, -0.15)), c + Vector((-0.27, -0.10, 0.17)), 0.026)
    for i in range(5):   # 盾顶的骨刺
        x = (i - 2) * 0.162
        z = (0.36, 0.43, 0.48, 0.41, 0.34)[i]
        k.tube([c + Vector((x, 0.02, z - 0.04)), c + Vector((x * 1.05, -0.01, z + 0.09)), c + Vector((x * 1.14, -0.05, z + 0.22))], [0.035, 0.026, 0.002], 'B9A67D', tip='EFE3C3', seg=6)
    # 肩上的骨甲与背后的木板
    for s in (-1, 1):
        k.ball((s * 0.33, 0.02, 0.66), (0.145, 0.17, 0.10), 'A8987A', tip='E2D3AE', rot=(0, s * 26, 0), seg=14, rings=9)
        for j in range(3):
            y = 0.13 - j * 0.13
            k.tube([(s * 0.36, y, 0.71), (s * 0.48, y, 0.80), (s * 0.55, y - 0.02, 0.93)], [0.036, 0.026, 0.002], 'B9A67D', tip='EFE3C3', seg=6)
    for i, (x, a) in enumerate(((-0.17, 12), (0.0, 0), (0.17, -12))):
        k.box((x * 1.25, 0.36, 0.56), (0.155, 0.055, 0.66 - 0.10 * abs(i - 1)), WOOD if i != 1 else '7A5634', rot=(-8, a, 0), bevel=0.013, tip=WOOD_TOP, warp=0.008)
    k.tube([(-0.30, 0.40, 0.52), (0.0, 0.415, 0.50), (0.30, 0.40, 0.54)], [0.026] * 3, IRON, tip='77767A', seg=6)


def shielder_head(k):
    k.lathe((0.0, 0.02, 1.04), [(0.315, 0.0), (0.37, -0.012), (0.375, 0.018), (0.325, 0.04), (0.31, 0.13), (0.245, 0.225), (0.12, 0.275), (0.0, 0.285)], '55555A', seg=28, rot=(4, 0, 0), tip='8E8D92', rough=0.008)
    k.tube([(0, -0.30, 1.08), (0, -0.23, 1.24), (0, 0.02, 1.345), (0, 0.27, 1.24), (0, 0.33, 1.07)], [0.032] * 5, RUST, tip='B3764A', seg=6)
    for s in (-1, 1):
        k.tube([(s * 0.27, 0.03, 1.18), (s * 0.42, 0.02, 1.24), (s * 0.50, -0.02, 1.38), (s * 0.46, -0.08, 1.52)], [0.070, 0.058, 0.036, 0.003], 'A08E6C', tip='F0E4C4', seg=8)
        for j in range(3):
            a = math.radians(90 + s * (40 + j * 35))
            k.ball((math.cos(a) * 0.345, math.sin(a) * 0.345 + 0.02, 1.075), 0.022, 'A9A8AC', seg=8, rings=6)


TUMOR, TUMOR_TOP, SLIME, SLIME_TOP, CAP, CAP_TOP = '2C2032', '6E4C6C', '55682A', 'A3B455', '4E2A3E', 'A06A72'


def mushroom(k, at, r, h, lean):
    at, lean = Vector(at), Vector(lean)
    top = at + lean * h
    k.tube([at - lean * 0.03, at + lean * h * 0.5 + Vector((0, 0, 0.01)), top], [r * 0.34, r * 0.24, r * 0.30], 'C9BB97', tip='E8DDBE', seg=9)
    q = Vector((0, 0, 1)).rotation_difference(lean.normalized()).to_euler()
    rot = tuple(math.degrees(v) for v in q)
    k.lathe(top, [(0.0, 0.01 * r), (r * 0.5, -r * 0.02), (r * 0.98, -r * 0.14), (r * 1.02, -r * 0.05), (r * 0.86, r * 0.26), (r * 0.50, r * 0.50), (0.0, r * 0.60)], CAP, seg=18, rot=rot, wave=r * 0.05, waves=4, tip=CAP_TOP)
    up = lean.normalized()
    side = up.cross(Vector((0.3, 1, 0.1))).normalized()
    fwd = side.cross(up)
    for a, d, s in ((0.4, 0.45, 0.17), (2.3, 0.52, 0.14), (4.1, 0.40, 0.19), (5.4, 0.66, 0.11)):
        p = top + (side * math.cos(a) + fwd * math.sin(a)) * r * d + up * r * (0.56 - d * 0.36)
        k.ball(p, (r * s, r * s, r * s * 0.6), 'D8C9A0', seg=7, rings=4)


def corruptor_body(k):
    spots = ((0.0, 0.36, 0.62, 0.22), (-0.22, 0.30, 0.72, 0.165), (0.23, 0.31, 0.68, 0.175), (0.10, 0.42, 0.88, 0.145), (-0.12, 0.41, 0.90, 0.125),
             (-0.30, 0.18, 0.54, 0.13), (0.32, 0.17, 0.52, 0.125), (0.02, 0.40, 0.38, 0.15), (-0.36, 0.06, 0.74, 0.10), (0.37, 0.05, 0.75, 0.105))
    for i, (x, y, z, r) in enumerate(spots):
        k.ball((x, y, z), (r, r, r * 0.95), TUMOR, tip=TUMOR_TOP, seg=14, rings=9, rough=0.03)
        for j in range(2):   # 瘤上渗出来的绿脓
            d = Vector((k.rand.uniform(-0.8, 0.8), k.rand.uniform(-0.1, 1), k.rand.uniform(0.1, 1))).normalized()
            k.ball(Vector((x, y, z)) + d * r * 0.93, r * k.rand.uniform(0.14, 0.24), SLIME, tip=SLIME_TOP, seg=7, rings=5)
    mushroom(k, (0.30, 0.12, 0.74), 0.15, 0.20, (0.55, 0.05, 0.85))
    mushroom(k, (-0.31, 0.15, 0.72), 0.12, 0.17, (-0.65, 0.10, 0.75))
    mushroom(k, (-0.02, 0.40, 1.00), 0.13, 0.17, (-0.10, 0.45, 0.9))
    # 胸前挂下来的黏液
    for x, z, l, r in ((-0.15, 0.60, 0.26, 0.030), (-0.05, 0.585, 0.16, 0.024), (0.06, 0.59, 0.33, 0.034), (0.16, 0.61, 0.20, 0.026)):
        y = -math.sqrt(max(0.0, 0.272 ** 2 - x * x)) - 0.012
        k.tube([(x, y, z), (x, y - 0.012, z - l * 0.5), (x, y - 0.008, z - l)], [r * 1.1, r * 0.75, r * 1.25], SLIME, tip=SLIME_TOP, seg=8)
    k.lathe((0, 0, 0.60), [(0.235, -0.03), (0.292, -0.035), (0.305, 0.0), (0.285, 0.035), (0.24, 0.04)], SLIME, seg=24, wave=0.02, waves=6, tip=SLIME_TOP, rough=0.02)


def corruptor_head(k):
    mushroom(k, (-0.05, 0.05, 1.22), 0.26, 0.15, (-0.10, 0.06, 1.0))
    mushroom(k, (0.20, 0.04, 1.16), 0.13, 0.15, (0.55, -0.05, 0.85))
    mushroom(k, (0.10, 0.22, 1.14), 0.11, 0.13, (0.30, 0.65, 0.75))
    k.ball((0.0, 0.05, 1.235), (0.19, 0.17, 0.05), SLIME, tip=SLIME_TOP, rough=0.02, seg=16, rings=8)


# 碎块：招式和死亡时崩出来的实物，按真实大小（约 0.2–0.5 米）做在原点，运行时由粒子抛出去。

def chunk_rock(k):
    k.rock((0, 0, 0), (0.13, 0.12, 0.10), '766C5E', tip=ROCK_TOP, points=13, bevel=0.012)


def chunk_bone(k):
    k.bone((-0.13, 0, 0), (0.13, 0, 0.02), 0.028)


def chunk_flesh(k):
    k.ball((0, 0, 0), (0.12, 0.10, 0.09), '5A3A1C', tip='A8641A', rough=0.05, seg=10, rings=7)
    k.ball((0.05, 0.03, 0.06), (0.055, 0.05, 0.045), OOZE, tip=OOZE_TOP, seg=8, rings=6)


def chunk_tumor(k):
    k.ball((0, 0, 0), (0.12, 0.11, 0.10), TUMOR, tip=TUMOR_TOP, rough=0.05, seg=10, rings=7)
    k.ball((0.06, 0.02, 0.06), 0.035, SLIME, tip=SLIME_TOP, seg=7, rings=5)


def chunk_cloth(k):
    k.strip([(-0.12, 0, 0), (-0.03, 0.01, 0.03), (0.06, -0.01, 0.01), (0.15, 0, 0.04)], 0.11, '7C241E', side=(0, 1, 0.1), tip='A2442F', thick=0.012)


def ward_plank(k):
    """护盾立着时绕身转的骨板：一块带铁箍的木板，顶上一颗兽骨。"""
    k.box((0, 0, 0.26), (0.20, 0.055, 0.56), WOOD, tip=WOOD_TOP, bevel=0.014, warp=0.008, taper=0.10)
    k.box((0, -0.012, 0.15), (0.23, 0.075, 0.05), IRON, tip='77767A', bevel=0.008)
    k.skull((0, -0.055, 0.40), 0.085)
    for s in (-1, 0, 1):
        k.tube([(s * 0.065, 0, 0.50), (s * 0.075, 0, 0.60), (s * 0.09, -0.01, 0.70 + 0.04 * (s == 0))], [0.026, 0.018, 0.002], 'B9A67D', tip='EFE3C3', seg=6)


def ward_rock(k):
    k.rock((0, 0, 0.18), (0.17, 0.15, 0.24), ROCK, tip=ROCK_TOP, points=18, bevel=0.02, glow=1.0)


def sprout(k):
    """腐蚀地面上冒出来的一小丛毒菇。"""
    mushroom(k, (0, 0, 0.0), 0.15, 0.24, (0.05, 0.02, 1.0))
    mushroom(k, (0.13, 0.04, 0.0), 0.09, 0.14, (0.35, 0.10, 0.9))
    mushroom(k, (-0.09, 0.08, 0.0), 0.075, 0.11, (-0.35, 0.25, 0.9))
    k.ball((0.01, 0.02, 0.0), (0.17, 0.15, 0.04), SLIME, tip=SLIME_TOP, rough=0.02, seg=12, rings=6)


# 部件键 → (插槽, 造型函数, 随机种子)。键就是 Assets/ZombieMode/BossGear/<键>.brcm 的文件名。
GEAR = {
    'titan_body': ('body', titan_body, 11), 'titan_head': ('head', titan_head, 12),
    'titan_rhand': ('rhand', titan_fist(1), 13), 'titan_lhand': ('lhand', titan_fist(-1), 14),
    'hunter_body': ('body', hunter_body, 21), 'hunter_head': ('head', hunter_head, 22),
    'hunter_rhand': ('rhand', hunter_claw(1), 23), 'hunter_lhand': ('lhand', hunter_claw(-1), 24),
    'splitter_body': ('body', splitter_body, 31), 'splitter_head': ('head', splitter_head, 32),
    'splitter_bud_a': ('body', splitter_bud(1), 33), 'splitter_bud_b': ('body', splitter_bud(-1), 34),
    'shielder_body': ('body', shielder_body, 41), 'shielder_head': ('head', shielder_head, 42),
    'corruptor_body': ('body', corruptor_body, 51), 'corruptor_head': ('head', corruptor_head, 52),
    'chunk_rock': ('free', chunk_rock, 61), 'chunk_bone': ('free', chunk_bone, 62), 'chunk_flesh': ('free', chunk_flesh, 63),
    'chunk_tumor': ('free', chunk_tumor, 64), 'chunk_cloth': ('free', chunk_cloth, 65),
    'ward_plank': ('free', ward_plank, 66), 'ward_rock': ('free', ward_rock, 67), 'sprout': ('free', sprout, 68),
}


# ---------------------------------------------------------------- 烘贴图与导出

def bake(obj, path, size):
    """底色 × 环境光遮蔽，棱上磨亮，朝上的面略提亮，再加一点手绘感的杂色。"""
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.006)
    bpy.ops.object.mode_set(mode='OBJECT')
    img = bpy.data.images.new('bake', size, size)
    mat = bpy.data.materials.new('bake')
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    L = nt.links.new

    def math_node(op, a, b=None, clamp=False):
        n = N('ShaderNodeMath')
        n.operation, n.use_clamp = op, clamp
        for i, v in enumerate((a, b)):
            if v is None:
                continue
            if isinstance(v, (int, float)):
                n.inputs[i].default_value = v
            else:
                L(v, n.inputs[i])
        return n.outputs[0]

    def dot(a, b):
        n = N('ShaderNodeVectorMath')
        n.operation = 'DOT_PRODUCT'
        L(a, n.inputs[0])
        if isinstance(b, tuple):
            n.inputs[1].default_value = b
        else:
            L(b, n.inputs[1])
        return n.outputs['Value']

    col = N('ShaderNodeAttribute')
    col.attribute_name = 'Col'
    ao = N('ShaderNodeAmbientOcclusion')
    ao.samples = 24
    ao.inputs['Distance'].default_value = 0.14
    bev = N('ShaderNodeBevel')
    bev.samples = 8
    bev.inputs['Radius'].default_value = 0.012
    geo = N('ShaderNodeNewGeometry')
    nz = N('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 16.0
    nz.inputs['Detail'].default_value = 3.0
    coord = N('ShaderNodeTexCoord')
    L(coord.outputs['Object'], nz.inputs['Vector'])
    shade = math_node('ADD', math_node('MULTIPLY', math_node('POWER', ao.outputs['AO'], 1.3), 0.62), 0.38)
    edge = math_node('MULTIPLY', math_node('SUBTRACT', 1.0, dot(bev.outputs['Normal'], geo.outputs['Normal']), True), 2.6, True)
    up = math_node('MULTIPLY', math_node('MAXIMUM', dot(geo.outputs['Normal'], (0.0, 0.0, 1.0)), 0.0), 0.22)
    big = N('ShaderNodeTexNoise')      # 大块的深浅，像刷子铺出来的底色
    big.inputs['Scale'].default_value = 4.5
    big.inputs['Detail'].default_value = 2.0
    L(coord.outputs['Object'], big.inputs['Vector'])
    stretch = N('ShaderNodeMapping')   # 竖着拉长的细笔触
    stretch.inputs['Scale'].default_value = (34.0, 34.0, 7.0)
    L(coord.outputs['Object'], stretch.inputs['Vector'])
    brush = N('ShaderNodeTexNoise')
    brush.inputs['Scale'].default_value = 1.0
    brush.inputs['Detail'].default_value = 2.0
    L(stretch.outputs[0], brush.inputs['Vector'])

    def wave(node, amount):
        return math_node('ADD', math_node('MULTIPLY', math_node('SUBTRACT', node.outputs[0], 0.5), amount), 1.0)

    gain = math_node('ADD', math_node('ADD', shade, up), math_node('MULTIPLY', edge, 0.55))
    for node, amount in ((nz, 0.42), (big, 0.95), (brush, 0.60)):
        gain = math_node('MULTIPLY', gain, wave(node, amount))
    tint = N('ShaderNodeMix')          # 暗处偏冷、亮处偏暖
    tint.data_type = 'RGBA'
    tint.blend_type = 'MULTIPLY'
    tint.inputs[0].default_value = 1.0
    cool = N('ShaderNodeMix')
    cool.data_type = 'RGBA'
    L(math_node('MULTIPLY', gain, 0.72, True), cool.inputs[0])
    cool.inputs[6].default_value, cool.inputs[7].default_value = (0.74, 0.82, 1.02, 1), (1.07, 1.0, 0.90, 1)
    L(col.outputs['Color'], tint.inputs[6])
    L(cool.outputs[2], tint.inputs[7])
    scale = N('ShaderNodeVectorMath')
    scale.operation = 'SCALE'
    L(tint.outputs[2], scale.inputs[0])
    L(gain, scale.inputs['Scale'])
    # 石缝里的余火：只有部件标了 glow 才有
    vor = N('ShaderNodeTexVoronoi')
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs['Scale'].default_value = 4.2
    L(coord.outputs['Object'], vor.inputs['Vector'])
    heat = math_node('SUBTRACT', 1.0, math_node('MULTIPLY', vor.outputs['Distance'], 17.0), True)
    heat = math_node('MULTIPLY', heat, math_node('SUBTRACT', 1.0, col.outputs['Alpha']), True)
    ramp = N('ShaderNodeValToRGB')
    el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, (0.10, 0.02, 0.01, 1)
    el[1].position, el[1].color = 1.0, (1.0, 0.62, 0.18, 1)
    m = el.new(0.45)
    m.color = (0.75, 0.14, 0.02, 1)
    L(heat, ramp.inputs[0])
    fire = N('ShaderNodeMix')
    fire.data_type = 'RGBA'
    L(math_node('MULTIPLY', heat, 3.0, True), fire.inputs[0])
    L(scale.outputs[0], fire.inputs[6])
    L(ramp.outputs[0], fire.inputs[7])
    em, out = N('ShaderNodeEmission'), N('ShaderNodeOutputMaterial')
    L(fire.outputs[2], em.inputs['Color'])
    L(em.outputs[0], out.inputs['Surface'])
    tex = N('ShaderNodeTexImage')
    tex.image = img
    nt.nodes.active = tex
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = 12
    sc.cycles.use_denoising = False
    sc.view_settings.view_transform = 'Standard'
    sc.render.bake.margin = 8
    bpy.ops.object.bake(type='EMIT')
    img.filepath_raw, img.file_format = str(path), 'PNG'
    img.save()
    # 预览材质：只贴烘好的图
    show = bpy.data.materials.new('show')
    show.use_nodes = True
    t2 = show.node_tree.nodes.new('ShaderNodeTexImage')
    t2.image = img
    show.node_tree.links.new(t2.outputs['Color'], next(n for n in show.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'])
    next(n for n in show.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Roughness'].default_value = 0.85
    obj.data.materials.clear()
    obj.data.materials.append(show)


def to_socket(p, socket, direction=False):
    """Unity 模型根空间 → 插槽空间。"""
    (px, py, pz), pitch, scale = SOCKETS[socket]
    x, y, z = p
    if not direction:
        x, y, z = x - px, y - py, z - pz
    c, s = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    y, z = y * c + z * s, -y * s + z * c
    k = 1.0 if direction else 1.0 / scale
    return (x * k, y * k, z * k)


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--out-dir', required=True)
    ap.add_argument('--only', default=None, help='部件键或 Boss 名的前缀，逗号分隔')
    ap.add_argument('--blend', action='store_true', help='另存一份 .blend 供手工改')
    args = ap.parse_args(argv)
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    only = args.only.split(',') if args.only else None
    done = 0
    csm.reset_scene()
    for key, (socket, build, seed) in GEAR.items():
        if only and not any(key.startswith(o) for o in only):
            continue
        kit = Kit(seed)
        build(kit)
        bpy.ops.object.select_all(action='DESELECT')
        for o in kit.parts:
            o.select_set(True)
        bpy.context.view_layer.objects.active = kit.parts[0]
        bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = key
        for other in bpy.context.scene.objects:
            other.hide_render = other is not obj
        bake(obj, out / (key + '.png'), TEX_SIZE if socket != 'free' else 128 if key.startswith('chunk') else 256)
        verts, normals, uvs, tris, flipped, agree = csm.build_arrays(obj)
        verts = [to_socket(v, socket) for v in verts]
        normals = [to_socket(n, socket, True) for n in normals]
        csm.write_mesh(out / (key + '.mesh.bin'), verts, normals, uvs, tris)
        done += 1
        print('GEAR_OK', key, socket, 'verts', len(verts), 'tris', len(tris))
    if args.blend:
        bpy.ops.wm.save_as_mainfile(filepath=str(out / 'zombie_boss_gear.blend'))
    (out / 'report.json').write_text(json.dumps({'parts': done}), encoding='utf-8')
    print('GEAR_PASS %d' % done if done else 'GEAR_FAIL')


if __name__ == '__main__':
    main()
