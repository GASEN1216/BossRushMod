"""岚君六件模型 · 第 1 步（Blender）：Tripo GLB → 按 StormLordBody.cs 的约定摆正、定尺寸、减面的网格 + 三视图。

约定（Unity 坐标，见 Integration/BossSignature/Storm/StormLordBody.cs 文件头）：
    head  原点在颈口断面中心、朝 +Z，颈口在 z = 0
    body  顺 Z、两头断面一样，中心在原点
    tail  +Z 那头接身子
    wing  右翅：翅根在 x = 0，往 +X 展开，前缘在 +Z
    claw  右前爪：原点在掌心贴地处，指头朝 +Z，前臂朝 −Z
    limb  一节没有骨刺的龙身，前腿、翅根的筋肉都由它变出来（粗细和弯曲在 StormLordRig.cs 里给）
Blender 里先摆好再换算：Unity (x, y, z) = Blender (−x, z, −y)，所以 Unity +Z = Blender −Y、Unity +X = Blender −X。

龙头的 Tripo 原件脸正着、脖子和角却朝一边歪（照着四分之三视角的图生成的）：先沿歪掉的中线一段一段掰直（粗细不变，不是剪切），
再切平脖子、留一半照出另一半，两支角和两边鬃毛就对称了。

用法（看最后一行 STORMLORD_MESH_PASS；后台 Blender 抛异常默认仍退 0，所以要带 --python-exit-code 1）：
    D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/stormlord_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/stormlord --out-dir <工作目录> [--only head,wing]
第 2 步：python -X utf8 tools/stormlord_pack.py（贴图统一色调、打成 .brcm）。
"""

import argparse
import json
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_mesh as csm  # noqa: E402
from bestiary_body_mesh import bounds, weld  # noqa: E402

# 件 → (GLB, 三角面预算)
PARTS = {
    'head': ('00_head', 16000),
    'body': ('01_body', 6000),
    'tail': ('02_tail', 7000),
    'wing': ('03_wing', 9000),
    'claw': ('04_claw', 7000),
    'limb': ('01_body', 1500),
}


def transform(obj, matrix):
    for v in obj.data.vertices:
        v.co = matrix @ v.co
    obj.data.update()


def turn(obj, axis, degrees):
    transform(obj, Matrix.Rotation(math.radians(degrees), 4, axis))


def move(obj, x=0.0, y=0.0, z=0.0):
    transform(obj, Matrix.Translation((x, y, z)))


def scale(obj, x, y=None, z=None):
    transform(obj, Matrix.Diagonal((x, x if y is None else y, x if z is None else z, 1.0)))


def centerline(points, samples=400):
    """歪掉的中线：几个 (x, y) 控制点 → 密采样再抹平几遍，返回 [(x, y, 方向 x, 方向 y, 弧长)]，弧长从 y = 第一个点算起。"""
    line = []
    total = points[-1][1] - points[0][1]
    for i in range(samples + 1):
        y = points[0][1] + total * i / samples
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            if y <= y1 + 1e-9:
                line.append([x0 + (x1 - x0) * (y - y0) / (y1 - y0), y])
                break
    for _ in range(3):
        soft = [p[0] for p in line]
        for i in range(len(line)):
            near = soft[max(0, i - 14):i + 15]
            line[i][0] = sum(near) / len(near) if 14 <= i < len(line) - 14 else soft[i]
    out, run = [], 0.0
    for i, (x, y) in enumerate(line):
        ax, ay = line[max(0, i - 1)]
        bx, by = line[min(len(line) - 1, i + 1)]
        d = math.hypot(bx - ax, by - ay)
        if i:
            run += math.hypot(x - line[i - 1][0], y - line[i - 1][1])
        out.append((x, y, (bx - ax) / d, (by - ay) / d, run))
    return out


def straight(line, x, y):
    """点 (x, y) 落在中线哪一处、离中线多远 → 掰直以后的 (x, y)。"""
    cx, cy, dx, dy, run = min(line, key=lambda p: (p[0] - x) ** 2 + (p[1] - y) ** 2)
    along = (x - cx) * dx + (y - cy) * dy
    side = (x - cx) * dy - (y - cy) * dx
    return side, line[0][1] + run + along


# 量自 00_head.glb（正脸朝 -Y、中线在 x = -0.12）：脖子从后脑勺起歪 35 度，两支角歪 20 度，分开掰。
NECK_LINE = [(-0.1225, -0.6), (-0.1225, -0.30), (-0.110, -0.20), (-0.090, -0.135), (-0.055, -0.062), (-0.005, 0.008),
             (0.047, 0.078), (0.097, 0.148), (0.146, 0.218), (0.301, 0.438)]
HORN_LINE = [(-0.1225, -0.6), (-0.1225, -0.32), (-0.110, -0.24), (-0.045, -0.097), (0.073, 0.218), (0.204, 0.565)]
HORN_FROM, HORN_FULL = 0.235, 0.285   # 离地这么高以上算角，以下算脖子，中间渐变
NECK_END = 0.10                       # 掰直以后脖子留到这里：再长头就显小了


def head(obj):
    neck_line, horn_line = centerline(NECK_LINE), centerline(HORN_LINE)
    for v in obj.data.vertices:
        k = min(1.0, max(0.0, (v.co.z - HORN_FROM) / (HORN_FULL - HORN_FROM)))
        k = k * k * (3 - 2 * k)
        x0, y0 = straight(neck_line, v.co.x, v.co.y)
        x1, y1 = straight(horn_line, v.co.x, v.co.y)
        v.co.x, v.co.y = x0 + (x1 - x0) * k, y0 + (y1 - y0) * k
    obj.data.update()
    cut_neck(obj)
    center_eye(obj)
    symmetric(obj)
    ring = [v.co for v in obj.data.vertices if abs(v.co.y - NECK_END) < 0.004 and v.co.z < HORN_FROM]
    cz = (min(c.z for c in ring) + max(c.z for c in ring)) * 0.5
    move(obj, 0.0, -NECK_END, -cz)
    scale(obj, 5.0 / -min(v.co.y for v in obj.data.vertices))


def center_eye(obj):
    """额头那只竖眼画得偏了一点，直接镜像会变成两只：先把留下那半的眼缝挪到正中，只动额头那一片。"""
    ring = [v.co.z for v in obj.data.vertices if abs(v.co.y - NECK_END) < 0.004 and v.co.z < HORN_FROM]
    cz, size = (min(ring) + max(ring)) * 0.5, 5.0 / (NECK_END - min(v.co.y for v in obj.data.vertices))

    def ease(a, b, x):
        k = min(1.0, max(0.0, (x - a) / (b - a)))
        return k * k * (3 - 2 * k)

    # 下面都按成品的米数算：眼缝从 (偏 0.20, 离颈口 3.8) 斜到 (0.15, 4.27)，高 0.7 到 1.25
    for v in obj.data.vertices:
        x, forward, up = v.co.x * size, (NECK_END - v.co.y) * size, (v.co.z - cz) * size
        off = 0.20 - 0.05 * min(1.0, max(0.0, (forward - 3.8) / 0.47))
        k = ease(3.3, 3.7, forward) * (1 - ease(4.32, 4.6, forward)) * ease(0.35, 0.65, up) * (1 - ease(off, 0.85, x))
        v.co.x = (x - off * k) / size
    obj.data.update()


def cut_neck(obj):
    """只在脖子那么高的地方切平（角要从断面上方伸过去），断面补上：平时埋在龙身里。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    low = [f for f in bm.faces if all(v.co.z < HORN_FROM + 0.02 for v in f.verts)]
    geom = list({v for f in low for v in f.verts}) + list({e for f in low for e in f.edges}) + low
    bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=(0, NECK_END, 0), plane_no=(0, 1, 0))
    dead = [f for f in bm.faces if f.calc_center_median().y > NECK_END and all(v.co.z < HORN_FROM + 0.02 for v in f.verts)]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    # 剩下的碎块（后颈的骨刺尖之类）整块在断面后面、又不是角的，一起去掉
    seen = set()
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
        if min(v.co.y for g in island for v in g.verts) > NECK_END - 1e-4:
            bmesh.ops.delete(bm, geom=island, context='FACES')
    cap(bm, 1, NECK_END, Vector((0, 1, 0)))
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def cap(bm, axis, value, want):
    edges = [e for e in bm.edges if e.is_boundary and all(abs(v.co[axis] - value) < 1e-4 for v in e.verts)]
    if not edges:
        return 0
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
    return len(faces)


MIRROR_KEEP = 1   # 留 +X 那半（立绘里露得多、画得细的那半），照出另一半


def symmetric(obj):
    """沿 x = 0 切开，留一半照出另一半：两支角、两边鬃毛一样，中线焊死。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=(0, 0, 0), plane_no=(1, 0, 0),
                           clear_inner=MIRROR_KEEP > 0, clear_outer=MIRROR_KEEP < 0)
    for v in bm.verts:
        if abs(v.co.x) < 0.0015:
            v.co.x = 0.0
    twin = bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']
    for g in twin:
        if isinstance(g, bmesh.types.BMVert):
            g.co.x = -g.co.x
    bmesh.ops.reverse_faces(bm, faces=[g for g in twin if isinstance(g, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.co.x == 0.0], dist=1e-5)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def body(obj):
    # 原件顺 X，骨刺往 +X 掠，所以头在 −X：转 90 度让 −X 朝 −Y。
    turn(obj, 'Z', 90)
    tube_center(obj)
    mn, mx = bounds(obj)
    # 长 6 米（四节、每节 5.6 米，略收一点让鳞片密些）；粗按左右宽 2.4 米
    s = 2.4 / (mx.x - mn.x)
    scale(obj, s, 6.0 / (mx.y - mn.y), s)


RIDGE = 0.46   # 骨刺根部连着两边翘起来的那圈，半宽


def limb(obj):
    """龙身抽掉背上那一溜骨刺：左右各切一刀，两半往中间合上，再把断面撑圆，鳞片的起伏留着。"""
    body(obj)
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for side in (1, -1):
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=(side * RIDGE, 0, 0), plane_no=(1, 0, 0))
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.calc_center_median().x) < RIDGE and f.calc_center_median().z > 0.1], context='FACES')
    for v in bm.verts:
        k = min(1.0, max(0.0, (v.co.z - 0.05) / 0.75))
        v.co.x -= math.copysign(min(abs(v.co.x), RIDGE * k * k * (3 - 2 * k)), v.co.x)
    bmesh.ops.remove_doubles(bm, verts=[v for v in bm.verts if v.is_boundary and abs(v.co.x) < 0.03], dist=0.05)
    # 按方位量平均半径，撑成半径 1 的圆管
    bins, sums = 36, {}
    where = lambda v: (math.atan2(v.co.x, v.co.z + 0.05) / (2 * math.pi) * bins) % bins
    for v in bm.verts:
        c = sums.setdefault(int(where(v)), [0.0, 0])
        c[0] += math.hypot(v.co.x, v.co.z + 0.05)
        c[1] += 1
    mean = [sums[i][0] / sums[i][1] if i in sums else 1.0 for i in range(bins)]
    for v in bm.verts:
        f = where(v) - 0.5
        i = math.floor(f)
        r = mean[i % bins] + (mean[(i + 1) % bins] - mean[i % bins]) * (f - i)
        d = math.hypot(v.co.x, v.co.z + 0.05)
        if d < 1e-4:
            continue
        g = (1.0 + (d - r) * 0.8) / d
        v.co.x, v.co.z = v.co.x * g, (v.co.z + 0.05) * g
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def tail(obj):
    turn(obj, 'Z', 90)
    mn, mx = bounds(obj)
    ring = [v.co for v in obj.data.vertices if v.co.y < mn.y + 0.04 and v.co.z < 0.24]
    cz = (min(c.z for c in ring) + max(c.z for c in ring)) * 0.5
    move(obj, -(mn.x + mx.x) * 0.5, -mn.y, -cz)
    scale(obj, 7.5 / (mx.y - mn.y))


def tube_center(obj):
    """龙身的中线：左右取包围盒中点，上下只看管子（骨刺不算）——最宽那一圈的上下中点。"""
    mn, mx = bounds(obj)
    flank = [v.co.z for v in obj.data.vertices if abs(v.co.x - (mn.x + mx.x) * 0.5) > (mx.x - mn.x) * 0.3]
    move(obj, -(mn.x + mx.x) * 0.5, -(mn.y + mx.y) * 0.5, -(min(flank) + max(flank)) * 0.5)


def wing(obj):
    # 原件在 XZ 平面上立着：翅根左下、翅尖右上，主骨是前缘。放平后让「翅根 → 翅尖」顺着 Unity +X（Blender −X）、膜在后。
    mn, mx = bounds(obj)
    pts = [v.co for v in obj.data.vertices]
    root = min(pts, key=lambda c: c.z + c.x * 0.4).copy()
    tip = max(pts, key=lambda c: c.z + c.x).copy()
    move(obj, -root.x, -(mn.y + mx.y) * 0.5, -root.z)
    dx, dz = tip.x - root.x, tip.z - root.z
    # 在自己的平面里：u 沿翅展、w 往前缘（主骨外侧 = 画面左上）
    span = math.hypot(dx, dz)
    ux, uz = dx / span, dz / span
    for v in obj.data.vertices:
        u = v.co.x * ux + v.co.z * uz
        w = -v.co.x * uz + v.co.z * ux
        thick = v.co.y
        v.co = Vector((-u, -w, thick))   # Unity：x = u（展开）、z = w（前缘朝前）、y = 厚度
    obj.data.update()
    flip_if_mirrored(obj)
    mn, mx = bounds(obj)
    scale(obj, 16.0 / -mn.x)
    mn, mx = bounds(obj)
    move(obj, -mx.x)


def flip_if_mirrored(obj):
    """换轴时若把手性翻了，面的绕序也要翻回来，不然整张膜里外颠倒。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    volume = bm.calc_volume(signed=True)
    if volume < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
        bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()


def claw(obj):
    # 原件前臂朝上、指尖朝下，像伸手去抓：往后仰一点，掌心压低、指头铺开，前臂朝后上方。
    turn(obj, 'X', -CLAW_LEAN)
    palm = Matrix.Rotation(math.radians(-CLAW_LEAN), 4, 'X') @ Vector((0.0, -0.02, 0.42))
    mn, mx = bounds(obj)
    width = mx.x - mn.x
    move(obj, -palm.x, -palm.y, -mn.z)
    scale(obj, 3.0 / width)
    far = sorted(obj.data.vertices, key=lambda v: -(v.co.z + v.co.y))[:200]
    c = sum((v.co for v in far), Vector()) / len(far)
    print('CLAW_WRIST unity', [round(-c.x, 2), round(c.z, 2), round(-c.y, 2)])
    elbow(obj)


def elbow(obj):
    """前臂那头的平切口鼓成圆肘：爪子收在身边时切口正好朝外，平着看像断肢。切口朝上，是上半截里最大的一块平面。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.normal_update()
    top = max(v.co.z for v in bm.verts)
    seen = [f for f in bm.faces if f.calc_center_median().z > top * 0.82 and f.normal.z > 0.85]
    n = Vector((0.0, 0.0, 1.0))
    for _ in range(4):
        n = sum((f.normal * f.calc_area() for f in seen if f.normal.dot(n) > 0.94), Vector()).normalized()
    bins = {}
    for f in seen:
        if f.normal.dot(n) > 0.97:
            k = round(f.calc_center_median().dot(n) / 0.03)
            bins[k] = bins.get(k, 0.0) + f.calc_area()
    level = max(bins, key=bins.get) * 0.03
    on = lambda f: f.normal.dot(n) > 0.94 and abs(f.calc_center_median().dot(n) - level) < 0.05 and f.calc_center_median().z > top * 0.82
    flat = [f for f in bm.faces if on(f)]
    for _ in range(2 if len(flat) < 200 else 0):
        bmesh.ops.subdivide_edges(bm, edges=list({e for f in flat for e in f.edges}), cuts=1, use_grid_fill=True)
        bm.normal_update()
        flat = [f for f in bm.faces if on(f)]
    verts = {v for f in flat for v in f.verts}
    area = sum(f.calc_area() for f in flat)
    mid = sum((f.calc_center_median() * f.calc_area() for f in flat), Vector()) / area
    radius = math.sqrt(area / math.pi)
    for v in verts:
        d = v.co - mid
        k = min(1.0, (d - n * d.dot(n)).length / radius)
        v.co += n * (0.7 * radius * math.sqrt(1.0 - k * k))
    print('CLAW_ELBOW faces %d verts %d radius %.2f normal %s at unity %s' % (len(flat), len(verts), radius, [round(x, 2) for x in n], [round(-mid.x, 2), round(mid.z, 2), round(-mid.y, 2)]))
    if not 0.35 < radius < 0.65:
        raise RuntimeError('没认出前臂的切口')
    bm.normal_update()
    bm.to_mesh(obj.data)
    bm.free()


CLAW_LEAN = 32
FIT = {'head': head, 'body': body, 'tail': tail, 'wing': wing, 'claw': claw, 'limb': limb}

def shrink(obj, budget, mirrored):
    tris = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    if tris <= budget or not mirrored:
        return csm.decimate(obj, budget)
    mod = obj.modifiers.new('decimate', 'DECIMATE')
    mod.ratio, mod.use_collapse_triangulate = budget / tris, True
    mod.use_symmetry, mod.symmetry_axis = True, 'X'
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


VIEWS = {
    'front': (Vector((0, -1, 0)), Euler((math.radians(90), 0, 0))),
    'left': (Vector((-1, 0, 0)), Euler((math.radians(90), 0, math.radians(-90)))),
    'top': (Vector((0, 0, 1)), Euler((0, 0, 0))),
}


def render_views(obj, name, out):
    mn, mx = bounds(obj)
    ctr, size = (mn + mx) / 2, max(mx - mn)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.view_settings.view_transform = 'Standard'
    sc.render.film_transparent = True
    sc.render.resolution_x = sc.render.resolution_y = 560
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = size * 1.1
    cam.data.clip_end = size * 20
    for view, (direction, rotation) in VIEWS.items():
        cam.location = ctr + direction * size * 4
        cam.rotation_euler = rotation
        sc.render.filepath = str(out / ('%s_%s.png' % (name, view)))
        bpy.ops.render.render(write_still=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--out-dir', required=True)
    ap.add_argument('--only', default=None)
    args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:])
    out = Path(args.out_dir).resolve()
    views = out / 'views'
    views.mkdir(parents=True, exist_ok=True)
    only = set(args.only.split(',')) if args.only else None
    report = {}
    for name, (stem, budget) in PARTS.items():
        if only and name not in only:
            continue
        csm.reset_scene()
        obj = csm.import_glb((Path(args.glb_dir) / (stem + '.glb')).resolve())
        weld(obj, 1e-4)
        FIT[name](obj)
        tris = shrink(obj, budget, name == 'head')
        bpy.ops.object.select_all(action='DESELECT')
        bpy.context.view_layer.objects.active = obj
        obj.select_set(True)
        csm.smooth(obj)
        verts, normals, uvs, tri, flipped, agree = csm.build_arrays(obj)
        mn, mx = csm.write_mesh(out / (name + '.mesh.bin'), verts, normals, uvs, tri)
        render_views(obj, name, views)
        report[name] = {'glb': stem + '.glb', 'tris': tris, 'verts': len(verts), 'flipped': flipped, 'agree': agree / max(1, len(tri)),
                        'min': [round(v, 3) for v in mn], 'max': [round(v, 3) for v in mx]}
        print('STORMLORD_OK', name, json.dumps(report[name]))
    (out / 'report.json').write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding='utf-8')
    print('STORMLORD_MESH_PASS %d' % len(report))


if __name__ == '__main__':
    main()
