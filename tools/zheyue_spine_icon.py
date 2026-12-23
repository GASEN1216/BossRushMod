"""一截龙脊（500523）的物品图标：Blender 全程脚本建模，2026-12-22。画师图到位之前先用这一张，换的时候只换 Assets/Items/dragon_spine.png。

折月那把剑不在这里：剑照画师原画立成，见 tools/zheyue_sword_from_art.py。
配色照岚君定稿：墨绿鳞、鎏金骨刺、骨白（docs/guides/images/zheyue-2026-12-22/）。

用法：D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/zheyue_spine_icon.py -- [--out <png>]
最后一行打印 ZHEYUE_SPINE_ICON_PASS。
"""

import argparse
import math
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
sys.path.insert(0, str(Path(__file__).resolve().parent))

GREEN, GREEN_TOP, DARK = '28402F', '54785C', '1B2A22'
GOLD, GOLD_TOP = 'A8701A', 'F2B94E'
BONE, MOON = 'CDBE9F', 'EEF0E8'
HEMP, HEMP_TOP = '8D7550', 'C6AC7C'
RED = 'A92A18'


import bmesh  # noqa: E402
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

import collectible_showcase_mesh as csm  # noqa: E402
import zhurong_gun_import as studio  # noqa: E402
import zombie_boss_gear as gear  # noqa: E402


def thorn(kit, at, run, rise, r, sweep=(0, 0, 1), out=(1, 0, 0), flat=2.0):
    """往剑尖掠的骨刺：侧面看是一弯月牙，根宽尖细，横着看是薄片。"""
    at, s, o = Vector(at), Vector(sweep), Vector(out)
    a, b, c = at - o * r * 0.8 - s * run * 0.10, at + o * rise * 0.80 + s * run * 0.02, at + o * rise + s * run
    pts, fat = [], []
    for i in range(8):
        k = i / 7
        pts.append(a * (1 - k) ** 2 + b * 2 * k * (1 - k) + c * k * k)
        fat.append(max(0.0015, r * 0.62 * (1 - k) ** 0.8))
    # tube 的断面：side 横着、nor 顺着剑身；flat 大于 1 就是顺着剑身宽、侧面薄
    kit.tube(pts, fat, GOLD, tip=lambda co: blend(GOLD, GOLD_TOP, (co - at).dot(o) / rise), seg=8, flat=flat)


def scale(kit, at, long, wide, thick, face, lean=0.0):
    """一片鳞：尖朝剑尖的叶子，中间起棱。face 是朝外的方向（±Y），lean 往外翘几成。"""
    at = Vector(at)
    outline = [(0.0, -0.42), (0.40, -0.26), (0.50, 0.08), (0.30, 0.38), (0.0, 0.62), (-0.30, 0.38), (-0.50, 0.08), (-0.40, -0.26)]
    bm = bmesh.new()
    low = [bm.verts.new(at + Vector((x * wide, face * lean * (z + 0.42) * long, z * long))) for x, z in outline]
    up = [bm.verts.new(at + Vector((x * wide * 0.90, face * (thick * 0.55 + lean * (z + 0.42) * long), z * long * 0.93))) for x, z in outline]
    ridge = [bm.verts.new(at + Vector((0.0, face * (thick + lean * (z + 0.42) * long), z * long))) for z in (-0.30, 0.10, 0.50)]
    n = len(outline)
    for j in range(n):
        bm.faces.new((low[j], low[(j + 1) % n], up[(j + 1) % n], up[j]))
    bm.faces.new(low[::-1])
    a, b, c = ridge
    for tri in ((up[0], up[1], a), (up[1], up[2], b, a), (up[2], up[3], c, b), (up[3], up[4], c), (up[4], up[5], c), (up[5], up[6], b, c), (up[6], up[7], a, b), (up[7], up[0], a)):
        bm.faces.new(tri)
    kit.add(bm, GREEN, smooth=False, tip=lambda co: blend(GREEN, GREEN_TOP, 0.10 + 0.85 * (co.z - at.z) / long), bevel=thick * 0.12)


def blend(a, b, k):
    a, b, k = gear.rgb(a), gear.rgb(b), max(0.0, min(1.0, k))
    return tuple(x + (y - x) * k for x, y in zip(a, b))


def spine_scale(kit, at, side):
    """同一片鳞放倒：尖朝 -X，贴着脊背两边往下垂。"""
    from mathutils import Matrix
    scale(kit, (0, 0, 0), 0.165, 0.120, 0.024, -1, 0.05)
    part = kit.parts[-1]
    part.data.transform(Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(-62 * side), 4, 'X') @ Matrix.Rotation(math.radians(-90), 4, 'Y') @ Matrix.Rotation(math.radians(90), 4, 'Z'))


def spine(kit):
    for i in range(3):
        x = (i - 1) * 0.30
        y = 0.05 * (1 - abs(i - 1) * 1.6)
        size = 1.0 if i == 1 else 0.88
        kit.lathe((x, 0, y), [(0.0, -0.135), (0.105 * size, -0.130), (0.135 * size, -0.090), (0.098 * size, -0.02), (0.098 * size, 0.03), (0.135 * size, 0.095), (0.100 * size, 0.132), (0.0, 0.136)],
                  BONE, seg=18, rot=(0, 90, 0), tip=lambda co: blend('A8956E', 'EADFC4', (co.z + 0.12) / 0.26), rough=0.012)
        for side in (-1, 1):   # 两侧横突
            kit.tube([(x, side * 0.07, y - 0.02), (x + 0.02, side * 0.17, y - 0.05), (x + 0.07, side * 0.235, y - 0.11)], [0.046, 0.034, 0.010], 'BBA984', tip='E2D5B4', seg=8)
        thorn(kit, (x - 0.02, 0, y + 0.11), 0.34 * size, (0.42 if i == 1 else 0.32), 0.100 * size, sweep=(1, 0, 0), out=(0, 0, 1), flat=1.7)
        for side in (-1, 1):   # 背上还挂着的几片鳞
            for j in range(3):
                spine_scale(kit, (x + 0.085 - j * 0.085, side * 0.055, y + 0.128 - 0.006 * j), side)
        if i < 2:              # 骨缝里那点琥珀光
            kit.rock((x + 0.15, 0, y * 0.5 + 0.02), (0.045, 0.082, 0.082), 'C8791F', tip='FFC766', points=12, bevel=0.008)
    for end in (-1, 1):        # 两头的断口
        for j in range(5):
            a = j * 1.26 + end
            kit.rock((end * 0.435, math.cos(a) * 0.062, -0.035 + math.sin(a) * 0.062), (0.035, 0.034, 0.034), 'D8CAA8', points=10, bevel=0.006)


def icon(obj, path, view, roll):
    studio.clear_cameras_lights()
    studio.setup_render(512, 160)
    studio.frame_camera(obj, view, (0, 0, 1), roll, 1.13)
    m = bpy.context.scene.camera.rotation_euler.to_matrix()
    right, up, near = m @ Vector((1, 0, 0)), m @ Vector((0, 1, 0)), m @ Vector((0, 0, 1))
    studio.add_light('Key', 'SUN', 3.4, (1.0, 0.86, 0.68), -(-right * 0.8 + up + near * 0.9), 3.0)
    studio.add_light('Fill', 'SUN', 0.9, (0.70, 0.80, 0.92), -(right * 0.9 - up * 0.3 + near * 0.6), 8.0)
    studio.add_light('Rim', 'SUN', 2.4, (1.0, 0.72, 0.42), -(up * 0.9 - near + right * 0.2), 2.0)
    studio.render_to(path)


def main():
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', default=str(ROOT / 'Assets/Items/dragon_spine.png'))
    args = ap.parse_args(argv)
    csm.reset_scene()
    kit = gear.Kit(47)
    spine(kit)
    bpy.ops.object.select_all(action='DESELECT')
    for part in kit.parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = kit.parts[0]
    bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    with tempfile.TemporaryDirectory() as work:
        gear.bake(obj, Path(work) / 'spine.png', 1024)
        icon(obj, Path(args.out), Vector((0.30, -1.0, 0.55)), -20.0)
    print('ZHEYUE_SPINE_ICON_PASS')


if __name__ == '__main__':
    main()
