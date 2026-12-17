"""百兽志巢穴主身体 · 第 1 步（Blender）：Tripo GLB → 按运动原型切块的规范化网格（Unity 坐标）+ 预览图。

为什么不打 AssetBundle：照收集品陈列模型（tools/collectible_showcase_mesh.py）的做法，离线把网格与 DXT1 贴图写成 .brcm，
运行时 Bestiary/Body/BestiaryBodyAssets.cs 用 CollectibleShowcaseModels.Parse 读、材质复制官方奖杯的 SodaLit，
不经 Unity 批处理、不碰 URP 变体剥离（owner 已实机确认过收集品这条路）。导入、减面、平滑、坐标换算、绕序与写网格
直接 import 收集品脚本复用，这里只加「按运动原型切块」：

- 弹跳 / 悬浮 / 钻地 / 群飞：一整块，原点在底面中心（群飞的一团蜂运行时复制几团绕着转）。
- 分节：沿身长切成 SEGMENTS 节，每节长 SEGMENT_SPACING（= BestiaryBodyGaits.SegmentSpacing），part_00 是头（最前面），
  每节原点在自己底面中心；运行时头挂在受击壳上，其余节初始排在头后面 i × 间距、之后一节追一节。
- 叠罗汉：按高度切成 LAYERS 层，每层原点在整只的水平中心、自己那一层的底面；运行时按下层高度往上叠，每层绕自己的底面晃。
切口用补面封上（不然晃起来能看见里面），补面的 UV 取同一顶点在原表面上的 UV，法线朝切面外侧。

坐标：收集品脚本的 to_unity（x_u = −x_b, y_u = z_b, z_u = −y_b），Tripo 正面落在 Unity +Z，也就是受击壳的前进方向。

用法（后台 Blender，必须带 --python-exit-code 1 并看 BODY_PASS）：
    D:/blender/blender.exe -b --python-exit-code 1 --python tools/bestiary_body_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/glb_img --out-dir <工作目录> [--only <家族 id>]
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

SEGMENT_SPACING = 0.9   # 与 Bestiary/Body/BestiaryBodyGaits.cs 的 SegmentSpacing 一致
SEGMENTS = 5
LAYERS = 3

# 家族 → (GLB 文件名, 运动原型, 量哪一边, 米数, 三角面预算, 绕 Z 转几度)
# 量哪一边：max 最长边、height 高、length 身长（分节，转完后沿 Blender Y）。
# 尺寸参照：官方熊受击体约 1.5 m 宽；巢穴主看着要比熊大一圈，但别大到子弹总从身体边上穿过去。
# GLB 在 ArtSource/Bestiary/tripo/glb_img：拿画师立绘做的图生模型（2026-12-01，编号与任务清单见那里的 README.md）。
# Tripo 正面 = 立绘的视角；转角按俯视预览定：头朝 +X 的转负、朝 −X 的转正，让头朝 Blender −Y（Unity +Z，前进方向）。
BODIES = {
    'gz_lair_rustslime': ('01_gz_lair_rustslime', 'bounce', 'max', 2.4, 16000, 0),
    # 箱子长虫沿 Blender Y 弯成一道 S，箱嘴（头）已在 −Y 端，不用转；part_00 是 −Y 那一节。
    'wh_lair_stackworm': ('50_wh_lair_stackworm', 'segmented', 'length', SEGMENT_SPACING * SEGMENTS, 20000, 0),
    'ls_lair_coalgolem': ('02_ls_lair_coalgolem', 'stack', 'height', 2.8, 20000, 0),
    'fm_lair_haystack': ('51_fm_lair_haystack', 'stack', 'height', 2.8, 20000, 0),
    # 泥鳗立绘张嘴朝右（+X），转 −80 让嘴朝前。
    'tg_lair_mudeel': ('52_tg_lair_mudeel', 'burrow', 'height', 2.8, 16000, -80),
    'jl_lair_vat': ('03_jl_lair_vat', 'float', 'height', 2.2, 16000, 0),
    'ta_lair_iceworm': ('04_ta_lair_iceworm', 'burrow', 'height', 2.8, 16000, 0),
    'sz_lair_thundercloud': ('05_sz_lair_thundercloud', 'float', 'max', 2.4, 16000, 0),
    'si_lair_floatstone': ('06_si_lair_floatstone', 'stack', 'height', 3.0, 20000, 0),
    # ---- P8（2026-12-01）：赤月夜九种团、斥候无人机、养蜂鸭的蜂群 ----
    # 九种团各按自己的立绘图生一件，颜色就在贴图里（不再三个灰白团形按群系换色）。
    # 团比巢穴主锈泥团小一半多：官方狼受击体约 1 m，团看着和狼差不多大。
    'gz_redmoon_bloodmud': ('08_gz_redmoon_bloodmud', 'bounce', 'max', 1.2, 6000, 0),
    'wh_redmoon_rustwater': ('09_wh_redmoon_rustwater', 'bounce', 'max', 1.2, 6000, 0),
    'ls_redmoon_coalslurry': ('10_ls_redmoon_coalslurry', 'bounce', 'max', 1.2, 6000, 0),
    'fm_redmoon_wheatmash': ('11_fm_redmoon_wheatmash', 'bounce', 'max', 1.2, 6000, 0),
    'tg_redmoon_tidefoam': ('12_tg_redmoon_tidefoam', 'bounce', 'max', 1.2, 6000, 0),
    'jl_redmoon_gel': ('13_jl_redmoon_gel', 'bounce', 'max', 1.2, 6000, 0),
    'ta_redmoon_frostslush': ('14_ta_redmoon_frostslush', 'bounce', 'max', 1.2, 6000, 0),
    'sz_redmoon_thunderslush': ('15_sz_redmoon_thunderslush', 'bounce', 'max', 1.2, 6000, 0),
    'si_redmoon_cloudfluff': ('16_si_redmoon_cloudfluff', 'bounce', 'max', 1.2, 6000, 0),
    # 斥候无人机悬在受击壳上方（悬浮原型），一整块；镜头朝立绘视角，即前方。
    'all_scout_drone': ('55_all_scout_drone', 'float', 'max', 1.1, 8000, 0),
    # 养蜂鸭放出来的蜂群：一团蜂（一整块），运行时复制几团绕着转（群飞原型，BestiaryFxSwarm）。目录名用放蜂的家族 id。
    # 仍用旧的文字生成版（养蜂鸭身体是官方鸭子底模，蜂群只是技能特效，没有立绘可对）。
    'fm_beekeeper': ('old_38_body_bee_swarm', 'swarm', 'max', 0.9, 12000, 0),
    # ---- PC2（2026-12-01）：风痕、天空岛两种群飞 ----
    # 风痕悬在受击壳上方（悬浮原型），一整块。最长边 1.8 m（竖着的一道裂口）：比熊受击体（约 1.5 m）高一截，
    # 读得出是精英级（生命和岚染精英一样 1800）；比悬浮巢穴主（2.2–2.4 m）小，不会被当成巢穴主。九个群系共用这一个模型，换色在运行时。
    'all_windscar': ('07_all_windscar', 'float', 'max', 1.8, 12000, 0),
    # 岚雀群、星屑萤群：一团（一整块），运行时复制几团绕受击壳转（群飞原型，和养蜂鸭的蜂群同一套绕转，自转着，不用定朝向）。
    # 同蜂群 0.9 m：它们是夜行杂兵（官方幽灵底模），体型系数 0.6 再乘在上面，不比狼大。
    'si_mist_sparrows': ('53_si_mist_sparrows', 'swarm', 'max', 0.9, 12000, 0),
    'si_stardust_swarm': ('54_si_stardust_swarm', 'swarm', 'max', 0.9, 12000, 0),
}


def parse_args():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--out-dir', required=True)
    ap.add_argument('--only', default=None, help='只做这几只（逗号分隔的家族 id）')
    return ap.parse_args(argv)


def bounds(obj):
    co = [v.co for v in obj.data.vertices]
    mn = Vector((min(c.x for c in co), min(c.y for c in co), min(c.z for c in co)))
    mx = Vector((max(c.x for c in co), max(c.y for c in co), max(c.z for c in co)))
    return mn, mx


def weld(obj, dist):
    """GLB 导入时顶点沿 UV 缝 / 硬边拆开；不先焊上再减面，缝两边各自坍缩到不同位置、裂开，之后切出来的边界圈补不上。
    焊点只并顶点，UV 存在面角（loop）上不受影响；法线由后面的自动平滑重算。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    before = len(bm.verts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=dist)
    after = len(bm.verts)
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return before - after


def rotate_z(obj, degrees):
    if not degrees:
        return
    m = Matrix.Rotation(math.radians(degrees), 4, 'Z')
    for v in obj.data.vertices:
        v.co = m @ v.co
    obj.data.update()


def normalize_by(obj, mode, target):
    """水平居中、最低点放到 z=0，按指定的那一边缩放到 target 米。"""
    mn, mx = bounds(obj)
    dims = mx - mn
    measure = {'max': max(dims.x, dims.y, dims.z), 'height': dims.z, 'length': dims.y}[mode]
    scale = target / max(measure, 1e-6)
    offset = Vector(((mn.x + mx.x) * 0.5, (mn.y + mx.y) * 0.5, mn.z))
    for v in obj.data.vertices:
        v.co = (v.co - offset) * scale
    obj.data.update()
    return dims * scale


def slab(src, axis, lo, hi, name):
    """复制 src，只留 axis 方向 [lo, hi] 之间的部分（None 表示那一侧不切），切口补面、补 UV、法线朝外。"""
    o = src.copy()
    o.data = src.data.copy()
    o.name = name
    bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new()
    bm.from_mesh(o.data)
    uv = bm.loops.layers.uv.active
    normal = Vector((0.0, 0.0, 0.0))
    normal[axis] = 1.0
    caps = {}
    for value, keep_above in ((lo, True), (hi, False)):
        if value is None:
            continue
        co = Vector((0.0, 0.0, 0.0))
        co[axis] = value
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=normal,
                               clear_inner=keep_above, clear_outer=not keep_above)
        edges = [e for e in bm.edges if e.is_boundary and all(abs(v.co[axis] - value) < 1e-4 for v in e.verts)]
        if not edges:
            continue
        filled = bmesh.ops.holes_fill(bm, edges=edges, sides=0)['faces']
        want = -normal if keep_above else normal
        for f in filled:
            f.normal_update()
            if f.normal.dot(want) < 0:
                f.normal_flip()
            caps[f] = True
    if uv is not None:
        for f in caps:
            for loop in f.loops:
                for other in loop.vert.link_loops:
                    if other.face not in caps:
                        loop[uv].uv = other[uv].uv.copy()
                        break
    # 补完还开着的切口边（原模型本身在那儿就有破洞时会剩下）：只报数，不硬失败，看预览决定要不要换模型。
    open_edges = 0
    for value in (lo, hi):
        if value is not None:
            open_edges += sum(1 for e in bm.edges if e.is_boundary and all(abs(v.co[axis] - value) < 1e-4 for v in e.verts))
    bm.to_mesh(o.data)
    bm.free()
    o.data.update()
    if len(o.data.polygons) == 0:
        raise RuntimeError('%s 切出来是空的' % name)
    return o, len(caps), open_edges


def shift(obj, pivot):
    for v in obj.data.vertices:
        v.co = v.co - pivot
    obj.data.update()


def split(obj, kind):
    """返回 [(部件, 原点, 补面数, 没补上的切口边数)]，原点是 Blender 坐标（切块前的整体坐标）。

    原点要和运行时 BestiaryBodyAssets 的摆法一致（运行时不读额外的布局文件，按原型推）：
    分节第 i 节在身长方向的中点（整体已按身长居中，所以 Unity z = ((节数 − 1) / 2 − i) × 间距），横向取中点 x = 0；
    叠罗汉第 i 层在整只水平中心、本层底面（Unity y = 下面各层网格包围盒顶的累加，切口正好落在切面上）；一整块的在原点。"""
    mn, mx = bounds(obj)
    if kind == 'segmented':
        out = []
        for i in range(SEGMENTS):
            lo = None if i == 0 else mn.y + i * SEGMENT_SPACING
            hi = None if i == SEGMENTS - 1 else mn.y + (i + 1) * SEGMENT_SPACING
            part, caps, open_edges = slab(obj, 1, lo, hi, 'part_%02d' % i)
            out.append((part, Vector((0.0, mn.y + (i + 0.5) * SEGMENT_SPACING, 0.0)), caps, open_edges))
        return out
    if kind == 'stack':
        out = []
        height = mx.z - mn.z
        for i in range(LAYERS):
            lo = None if i == 0 else mn.z + height * i / LAYERS
            hi = None if i == LAYERS - 1 else mn.z + height * (i + 1) / LAYERS
            part, caps, open_edges = slab(obj, 2, lo, hi, 'part_%02d' % i)
            out.append((part, Vector((0.0, 0.0, mn.z + height * i / LAYERS)), caps, open_edges))
        return out
    obj.name = 'part_00'
    return [(obj, Vector((0.0, 0.0, 0.0)), 0, 0)]


def render_exploded(parts, kind, path):
    """切好的部件按原点摆回去、沿切开的方向拉开 0.35 m，渲一张图看切口补得怎样。"""
    gap = 0.35
    for o in bpy.context.scene.objects:
        if o.type == 'MESH':
            o.hide_render = True
    temps = []
    for i, (part, pivot) in enumerate(parts):
        t = part.copy()
        t.data = part.data.copy()
        bpy.context.scene.collection.objects.link(t)
        t.location = pivot + (Vector((0.0, 0.0, gap * i)) if kind == 'stack' else Vector((0.0, gap * i, 0.0)))
        t.hide_render = False
        temps.append(t)
    bpy.ops.object.select_all(action='DESELECT')
    for t in temps:
        t.select_set(True)
    bpy.context.view_layer.objects.active = temps[0]
    if len(temps) > 1:
        bpy.ops.object.join()
    joined = bpy.context.view_layer.objects.active
    csm.render_preview(joined, path)
    bpy.data.objects.remove(joined, do_unlink=True)


def main():
    args = parse_args()
    glb_dir, out_dir = Path(args.glb_dir), Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    (out_dir / 'preview').mkdir(exist_ok=True)
    report = []
    only = set(args.only.split(',')) if args.only else None
    for fid, (stem, kind, mode, size, budget, turn) in BODIES.items():
        if only and fid not in only:
            continue
        glb = glb_dir / (stem + '.glb')
        if not glb.exists():
            report.append({'family': fid, 'status': 'missing', 'glb': glb.name})
            print('BODY_ERR', fid, 'GLB 不在', glb)
            continue
        try:
            csm.reset_scene()
            obj = csm.import_glb(glb)
            rotate_z(obj, turn)
            dims = normalize_by(obj, mode, size)
            welded = weld(obj, 1e-4)
            tris = csm.decimate(obj, budget)
            csm.reanchor(obj)
            bpy.context.view_layer.objects.active = obj
            obj.select_set(True)
            csm.smooth(obj)
            csm.render_preview(obj, out_dir / 'preview' / (fid + '.png'))
            fam_dir = out_dir / fid
            fam_dir.mkdir(exist_ok=True)
            for old in fam_dir.glob('part_*.mesh.bin'):
                old.unlink()
            parts, placed = [], []
            for i, (part, pivot, caps, open_edges) in enumerate(split(obj, kind)):
                shift(part, pivot)
                placed.append((part, pivot))
                bpy.ops.object.select_all(action='DESELECT')
                bpy.context.view_layer.objects.active = part
                part.select_set(True)
                csm.smooth(part)
                verts, normals, uvs, tri_list, flipped, agree = csm.build_arrays(part)
                mn, mx = csm.write_mesh(fam_dir / ('part_%02d.mesh.bin' % i), verts, normals, uvs, tri_list)
                parts.append({'part': i, 'tris': len(tri_list), 'verts': len(verts), 'caps': caps, 'open_cut_edges': open_edges,
                              'flipped': flipped, 'agree': agree, 'pivot_blender': [round(c, 3) for c in pivot],
                              'min': [round(v, 3) for v in mn], 'max': [round(v, 3) for v in mx]})
            if len(placed) > 1:
                render_exploded(placed, kind, out_dir / 'preview' / (fid + '_parts.png'))
            report.append({'family': fid, 'status': 'ok', 'kind': kind, 'glb': glb.name, 'tris_total': tris, 'welded': welded,
                           'dims': [round(d, 3) for d in dims], 'parts': parts})
            print('BODY_OK', fid, kind, len(parts), 'parts', tris, 'tris',
                  'open', sum(p['open_cut_edges'] for p in parts), 'caps', sum(p['caps'] for p in parts))
        except Exception as e:
            report.append({'family': fid, 'status': 'error', 'error': str(e)})
            print('BODY_ERR', fid, e)
    (out_dir / 'body_report.json').write_text(json.dumps(report, ensure_ascii=False, indent=1), encoding='utf-8')
    errors = [r for r in report if r['status'] != 'ok']
    print('BODY_PASS' if not errors and report else 'BODY_FAIL %d' % len(errors))


if __name__ == '__main__':
    main()
