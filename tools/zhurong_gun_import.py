"""祝融喷火器（500221）：把 Tripo3D 回收的龙头喷火器 GLB 规范化成作者工程能直接做枪械预制体的 FBX + 贴图 + 挂点，
顺带按原版画风渲染物品图标。

输入：ArtSource/Zhurong/Z2.glb（Tripo 网页版文生 3D，任务清单见 ArtSource/Zhurong/tripo_tasks.json）。
输出（作者工程 Assets/Zhurong/Models/）：
    Zhurong_Gun.fbx             网格（握把顶为原点，枪口朝 Unity +Z、上为 +Y）
    Zhurong_Gun_Albedo.png      颜色贴图（1024）
    Zhurong_Gun_sockets.json    Muzzle / Tec 挂点（Unity 坐标）与包围盒，构建器按它摆挂点并核对朝向
另出（--icon）：512×512 透明 PNG 物品图标，--preview-dir 下出侧视与俯视预览图。

处理步骤与理由：
1. 切掉龙口前面那片火焰平面。Tripo 把「喷着火」画成了一张双面薄片（两块 y 向厚约 1 厘米的连通块，
   整块落在龙口之前）。游戏里的火由 ZhurongFlameFx 喷，模型自带一片静止的火会和粒子打架，也会让枪看着永远在喷。
   判据：连通块最大 x 在龙口之前，且 y 向厚度 < 3 厘米（原始单位）。龙口里那条发光的舌头是另外的块，保留。
2. 原始朝向：Blender 里枪管朝 -X、上为 +Z。绕 Z 转 +90° 让枪管朝 -Y（FBX 按 axis_forward='-Z' 导出后即 Unity +Z）。
   不在这里换成 Y-up：导出器按 axis_up='Y' 统一换轴，手工换一次再让导出器换一次会躺倒（同天空岛装备导入）。
3. 原点放在握把正上方、比枪口低一点的位置，与焚皇铳（Muzzle 高出原点约 5 厘米）同一口径；
   等比缩放让枪口在握把前 MuzzleForward 米处。
4. 不减面：原件约 3 万三角面，只有主角手上一把，减面会沿 UV 缝裂口。贴图从 2048 缩到 1024。

用法（Blender 后台模式抛异常默认仍退出 0：必须同时查退出码与最后一行的 PASS 标记）：
    D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/zhurong_gun_import.py -- \
        --glb ArtSource/Zhurong/Z2.glb --icon Assets/Items/zhurong_flamethrower.png --preview-dir Build/zhurong_preview
成功时最后一行打印 ZHURONG_GUN_IMPORT_OK。作者工程默认由 unity_project_path.py 解析，也可显式传 --project。
"""

import argparse
import json
import math
from pathlib import Path
import sys

import bpy
import bmesh
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sky_island_tripo_import as tripo  # noqa: E402
from unity_project_path import find_unity_project  # noqa: E402

PASS_MARKER = 'ZHURONG_GUN_IMPORT_OK'
BASE_NAME = 'Zhurong_Gun'
TEXTURE_LIMIT = 1024
# 枪口在握把前多少米：焚皇铳 0.45，喷火器更长更沉，取 0.58（整枪约 0.72 米）
MUZZLE_FORWARD = 0.58
# 原点比枪口低多少（原始单位，缩放前），对应焚皇铳 Muzzle 高出原点约 5 厘米
ORIGIN_BELOW_MUZZLE = 0.06
# 火焰薄片判据（原始单位）：y 向厚度上限；整块落在最前端这一段长度比例以内
FLAME_MAX_THICKNESS = 0.03
FLAME_FRONT_SPAN = 0.15


def components(bm):
    seen = set()
    for start in bm.verts:
        if start.index in seen:
            continue
        seen.add(start.index)
        stack = [start]
        comp = []
        while stack:
            a = stack.pop()
            comp.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index)
                    stack.append(b)
        yield comp


def cut_flame(obj):
    """删掉龙口前的火焰薄片，返回 (删掉的顶点数, 龙口中心的原始坐标)。"""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    lo_x = min(v.co.x for v in bm.verts)
    hi_x = max(v.co.x for v in bm.verts)
    length = hi_x - lo_x
    doomed = []
    thin_parts = []
    for comp in components(bm):
        xs = [v.co.x for v in comp]
        ys = [v.co.y for v in comp]
        if max(ys) - min(ys) >= FLAME_MAX_THICKNESS:
            continue
        if min(xs) <= lo_x + 1e-3 and max(xs) < lo_x + length * FLAME_FRONT_SPAN:
            doomed.extend(comp)
        else:
            thin_parts.append((max(xs), comp))
    if not doomed:
        raise RuntimeError('没找到龙口前的火焰薄片：Tripo 原件换了？先用 inspect 看连通块')
    root_x = max(v.co.x for v in doomed)
    root = [v for v in doomed if v.co.x > root_x - 0.02]
    mouth = Vector((root_x, sum(v.co.y for v in root) / len(root), sum(v.co.z for v in root) / len(root)))
    # 第二遍：火焰尖上不碰最前沿的碎片。龙头最前只比火焰根部靠前约 1 厘米，整块在根部 2 厘米以外的薄片都是火
    for max_x, comp in thin_parts:
        if max_x < root_x - 0.02:
            doomed.extend(comp)
    count = len(doomed)
    bmesh.ops.delete(bm, geom=doomed, context='VERTS')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return count, mouth


def bounds(mesh):
    coords = [v.co for v in mesh.vertices]
    return ([min(c[i] for c in coords) for i in range(3)], [max(c[i] for c in coords) for i in range(3)])


def grip_x(mesh):
    """握把：整枪最低处（底面 3% 高度以内）的顶点 x 均值。"""
    lo, hi = bounds(mesh)
    cut = lo[2] + (hi[2] - lo[2]) * 0.03
    low = [v.co.x for v in mesh.vertices if v.co.z <= cut]
    return sum(low) / len(low)


def normalise(obj):
    mesh = obj.data
    mesh.transform(obj.matrix_world)
    obj.matrix_world = Matrix.Identity(4)
    removed, mouth = cut_flame(obj)
    gx = grip_x(mesh)
    if gx <= mouth.x:
        raise RuntimeError('握把不在龙口后面：原件朝向变了')
    origin = Vector((gx, 0.0, mouth.z - ORIGIN_BELOW_MUZZLE))
    scale = MUZZLE_FORWARD / (gx - mouth.x)
    # 原点挪到握把，等比缩放，绕 Z 转 +90°：枪管 -X → -Y
    mesh.transform(Matrix.Rotation(math.radians(90.0), 4, 'Z') @ Matrix.Scale(scale, 4) @ Matrix.Translation(-origin))
    mesh.update()
    muzzle_b = Matrix.Rotation(math.radians(90.0), 4, 'Z') @ (scale * (mouth - origin))
    lo, hi = bounds(mesh)
    # Unity (x, y, z) = Blender (x, z, -y)
    to_unity = lambda p: [round(p[0], 4), round(p[2], 4), round(-p[1], 4)]
    muzzle_u = to_unity(muzzle_b)
    muzzle_u[0] = 0.0
    return {
        'removedFlameVertices': removed,
        'scale': round(scale, 5),
        'muzzle': muzzle_u,
        'tec': [0.0, round(muzzle_u[1] + 0.07, 4), round(muzzle_u[2] * 0.15, 4)],
        'boundsMin': to_unity((lo[0], hi[1], lo[2])),
        'boundsMax': to_unity((hi[0], lo[1], hi[2])),
    }


def export_fbx(obj, target):
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    obj.name = target.stem
    bpy.ops.export_scene.fbx(
        filepath=str(target), use_selection=True, object_types={'MESH'},
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
        axis_forward='-Z', axis_up='Y', bake_space_transform=True,
        use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False,
        path_mode='RELATIVE', embed_textures=False)


# ---------------------------------------------------------------------------
# 图标与预览
# ---------------------------------------------------------------------------

def set_enum(owner, prop, wanted):
    items = [i.identifier for i in owner.bl_rna.properties[prop].enum_items]
    for w in wanted:
        if w in items:
            setattr(owner, prop, w)
            return w
    return getattr(owner, prop)


def setup_render(size, samples):
    scene = bpy.context.scene
    try:
        scene.render.engine = 'CYCLES'
    except TypeError:
        pass
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.cycles.device = 'CPU'
    scene.render.film_transparent = True
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    set_enum(scene.view_settings, 'view_transform', ['Standard'])
    scene.view_settings.exposure = -0.15
    world = bpy.data.worlds.new('IconWorld') if scene.world is None else scene.world
    scene.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == 'BACKGROUND')
    bg.inputs[0].default_value = (0.20, 0.19, 0.18, 1.0)
    bg.inputs[1].default_value = 0.35


def add_light(name, kind, energy, color, direction, size=None):
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if size is not None and hasattr(data, 'angle'):
        data.angle = math.radians(size)
    light = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(light)
    light.rotation_euler = Vector(direction).to_track_quat('-Z', 'Y').to_euler()
    return light


def clear_cameras_lights():
    for o in list(bpy.data.objects):
        if o.type in {'CAMERA', 'LIGHT'}:
            bpy.data.objects.remove(o, do_unlink=True)


def frame_camera(obj, view_dir, up, roll_deg, margin):
    """正交相机：从 view_dir 看向物体，按屏幕内的投影包围盒取景。"""
    cam_data = bpy.data.cameras.new('IconCam')
    cam_data.type = 'ORTHO'
    cam = bpy.data.objects.new('IconCam', cam_data)
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam
    forward = (-Vector(view_dir)).normalized()
    rot = forward.to_track_quat('-Z', 'Y')
    # 让「up」在画面里朝上，再绕视线滚转
    cam.rotation_euler = rot.to_euler()
    upv = cam.rotation_euler.to_matrix() @ Vector((0, 1, 0))
    if upv.dot(Vector(up)) < 0:
        cam.rotation_euler = (rot @ Matrix.Rotation(math.pi, 4, 'Z').to_quaternion()).to_euler()
    cam.rotation_euler = (cam.rotation_euler.to_quaternion() @ Matrix.Rotation(math.radians(roll_deg), 4, 'Z').to_quaternion()).to_euler()
    m = cam.rotation_euler.to_matrix()
    right = m @ Vector((1, 0, 0))
    upv = m @ Vector((0, 1, 0))
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    xs = [p.dot(right) for p in pts]
    ys = [p.dot(upv) for p in pts]
    zs = [p.dot(forward) for p in pts]
    cx = (min(xs) + max(xs)) / 2
    cy = (min(ys) + max(ys)) / 2
    span = max(max(xs) - min(xs), max(ys) - min(ys))
    cam_data.ortho_scale = span * margin
    # 把相机放到物体前方足够远
    center = right * cx + upv * cy + forward * ((min(zs) + max(zs)) / 2)
    cam.location = center - forward * 3.0
    cam_data.clip_end = 10.0
    return cam


def render_to(path):
    bpy.context.scene.render.filepath = str(path)
    bpy.ops.render.render(write_still=True)


def render_icon(obj, path, side_sign):
    """原版画风：玩具感 3D 渲染，侧视略俯，枪口朝右上约 32°，左上暖色主光，透明底、无描边无光晕无投影。"""
    clear_cameras_lights()
    setup_render(512, 96)
    # 侧面朝 ±X；略俯 22°
    view = Vector((side_sign * math.cos(math.radians(22)), 0.0, math.sin(math.radians(22))))
    # 枪口在 -Y：从 -X 看时 -Y 在画面右边；从 +X 看时需要滚转半圈再镜像不可取，改由 side_sign 选边
    frame_camera(obj, view, (0, 0, 1), -32.0 if side_sign < 0 else 32.0, 1.14)
    cam = bpy.context.scene.camera
    m = cam.rotation_euler.to_matrix()
    right = m @ Vector((1, 0, 0))
    upv = m @ Vector((0, 1, 0))
    toward_cam = -(m @ Vector((0, 0, -1)))
    # 主光：画面左上、偏前，暖色
    key_dir = -(-right * 0.8 + upv * 1.0 + toward_cam * 0.9)
    add_light('Key', 'SUN', 3.2, (1.0, 0.84, 0.66), key_dir, 3.0)
    # 补光：画面右下、偏冷、弱
    fill_dir = -(right * 0.9 - upv * 0.3 + toward_cam * 0.6)
    add_light('Fill', 'SUN', 0.7, (0.70, 0.78, 1.0), fill_dir, 8.0)
    # 轮廓光：背后上方，暖，压暗底上把边勾出来
    rim_dir = -(upv * 0.9 - toward_cam * 1.0 + right * 0.2)
    add_light('Rim', 'SUN', 2.2, (1.0, 0.66, 0.38), rim_dir, 2.0)
    render_to(path)


def render_preview(obj, path, view, roll=0.0):
    clear_cameras_lights()
    setup_render(768, 32)
    frame_camera(obj, view, (0, 0, 1), roll, 1.15)
    add_light('Key', 'SUN', 3.5, (1.0, 0.95, 0.9), (-0.4, 0.3, -1.0), 5.0)
    add_light('Fill', 'SUN', 1.2, (0.9, 0.95, 1.0), (0.6, -0.5, -0.3), 10.0)
    render_to(path)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--glb', required=True)
    parser.add_argument('--project', help='默认使用 BOSSRUSH_UNITY_PROJECT / unity_project_path.py')
    parser.add_argument('--icon', help='物品图标输出路径（512 透明 PNG）')
    parser.add_argument('--icon-side', type=int, default=-1, help='-1 从 -X 侧看，1 从 +X 侧看')
    parser.add_argument('--preview-dir')
    parser.add_argument('--no-export', action='store_true', help='只出预览与图标，不写作者工程')
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    args = parser.parse_args(argv)

    source = Path(args.glb).resolve()
    if not source.is_file():
        raise RuntimeError('缺少 Tripo 模型：' + str(source))
    tripo.clear_scene()
    obj = tripo.import_model(source)
    before = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    info = normalise(obj)
    after = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    info.update({'source': source.name, 'trianglesBefore': before, 'triangles': after})
    print('切掉火焰薄片 %d 顶点；三角面 %d -> %d；缩放 %.4f；枪口 %s；包围盒 %s ~ %s'
          % (info['removedFlameVertices'], before, after, info['scale'], info['muzzle'], info['boundsMin'], info['boundsMax']))

    if args.preview_dir:
        out = Path(args.preview_dir).resolve()
        out.mkdir(parents=True, exist_ok=True)
        render_preview(obj, out / 'side_minusX.png', (-1, 0, 0.15))
        render_preview(obj, out / 'side_plusX.png', (1, 0, 0.15))
        render_preview(obj, out / 'top.png', (0, 0, 1))
        render_preview(obj, out / 'front.png', (0, -1, 0.1))

    if args.icon:
        icon = Path(args.icon).resolve()
        icon.parent.mkdir(parents=True, exist_ok=True)
        render_icon(obj, icon, args.icon_side)
        print('图标 ->', icon)

    if not args.no_export:
        project = args.project or find_unity_project()
        if not project:
            raise SystemExit('找不到 Unity 作者工程，请设置 BOSSRUSH_UNITY_PROJECT')
        out_dir = Path(project).resolve() / 'Assets' / 'Zhurong' / 'Models'
        out_dir.mkdir(parents=True, exist_ok=True)
        texture = tripo.save_texture(obj, out_dir / (BASE_NAME + '_Albedo.png'), TEXTURE_LIMIT)
        if texture is None:
            raise RuntimeError('没有 base color 贴图：Tripo 要选带贴图的输出，白模不打包')
        export_fbx(obj, out_dir / (BASE_NAME + '.fbx'))
        info['texture'] = texture
        (out_dir / (BASE_NAME + '_sockets.json')).write_text(json.dumps(info, indent=2, ensure_ascii=False), encoding='utf-8')
        print('导出 ->', out_dir)
    print(PASS_MARKER)


if __name__ == '__main__':
    main()
