"""百兽志装备包 bestiary_gear：把画师图生的 Tripo GLB 规范化成作者工程能直接做模型预制体的 FBX + 贴图。

输入：ArtSource/Bestiary/tripo/glb_img/（local-only，编号与任务清单见那里的 README.md）。
    头 23–39 的奇数号与 39；甲 24、28、30、36、38、40 与只到上身的 71–73（换下全身连体的 26、32、34）；武器 41–49。
输出（作者工程 Assets/BestiaryGear/Models/）：
    Bestiary<键>_<类型>.fbx       网格；<类型> 是 Helmet / Armor / Gun / Melee，与 BestiaryItems.ModelBaseName 一一对应
    Bestiary<键>_<类型>_Albedo.png 颜色贴图（512）
    Bestiary<键>_Gun_sockets.json  枪的 Muzzle / Tec 挂点与包围盒（Unity 坐标），构建器按它摆挂点并核对朝向
    manifest.json                 每件的源文件、面数、包围盒
另出（--preview-dir）：每件正面 / 侧面 / 俯视三张预览（核朝向用；枪口与握把各放一个小球）：
    正面图镜头在 -Y；侧面图镜头在 -X、正面在画面右边；俯视图画面上方是 +Y、正面在下方。

坐标约定（与天空岛装备、祝融喷火器同一口径，见 tools/sky_island_boss_gear_import.py 文件头）：
在 Blender 的 Z-up 空间里把正面转到 -Y、上方转到 +Z，FBX 按 axis_forward='-Z'、axis_up='Y' 导出后即 Unity +Z 朝前、+Y 朝上。
Unity 导入 FBX 时镜像 X（左手系；模型外观不镜像）：Unity (x, y, z) = Blender (-x, z, -y)，写进 sockets.json 的包围盒与头盔中心按这个换
（2026-12-01 用 UnityPy 读天空岛包的观星镜盔顶点核过：Blender 均值 x -0.069，包里 +0.069）。

- 头 / 甲：Tripo 出的模型已经按重力摆正（立绘的俯视角不会带进来），但保留立绘的水平朝向：3/4 视角的帽子正面偏向画面左边。
  每件给「方位角」（俯视原件时正面从正前方往画面左边偏几度；2026-12-01 按原件俯视 / 侧视量角图读出）与「前倾角」
  （转正后正面再往下压几度，只有帽檐上翘的叉车帽要），摆正后交给 sky_island_boss_gear_import.normalise_equipment
  缩到目标盒、居中（头盔佩戴偏移由 Editor 按 helmet_fit_profiles.json 绝对赋值）。
  头盔只按宽度等比缩放，宽度对照官方同类头盔（2026-12-01 UnityPy 读 resources.assets，挂点空间）：鸭舌帽 0.60、棉帽 0.70、
  草帽 0.80、全盔 0.57–0.68、狮头 0.79、马头 0.64；斗笠、兜帽带帽檐的取 0.85–0.95，帽子、头巾贴头取 0.62–0.66。
  护甲按轴拉伸到目标盒：高、深取官方护甲（高 0.41–0.62、深 0.60–0.76），宽把袖子 / 斗篷下摆算进去取 1.02–1.06（天空岛护甲同口径）。
  头盔登记的 meshCenter / meshSize 是减面、平滑之后的网格包围盒（Unity 打包时按导入网格的 Mesh.bounds 以 0.2% 容差核对），
  不是归一化那一刻的包围盒：减面会挪动极端顶点。
- 枪：在正视或侧视图里读三样（源坐标）：枪管朝向角、枪口点、握把点（手握的位置）。枪管转到 -Y、握把下方朝 -Z，
  原点放在握把点，等比缩放到「枪口在握把前 N 米」。N 按克隆源官方枪量出来的口径（2026-12-01 UnityPy 读 resources.assets）：
  格洛克枪口在握把前 0.29、沙漠之鹰 0.39、AK-103 0.73、SV98 0.97，枪口比握把高 0.12–0.16。
- 弹弓（500448，号段外的单件，同进 bestiary_gear）：Tripo 原件 Y 形正对镜头、叉口朝上。叉口朝前放平（俯视镜头里看得出是个 Y），
  再把叉口抬起 tilt 度；原点在握柄上离柄尾 grip 比例处，等比缩放到柄尾到叉尖全长 length 米；枪口放在两叉之间（离叉尖一成处）。
  构建器要求枪口在握把前至少 0.2 米，全长 0.36、握点 0.2 时枪口约在前 0.27。
- 草叉（近战）：照官方球棒（MeleeWeaponAgent_Bat：杆沿 +Y，原点在握处，下端只露 0.22）：杆转到 Unity +Y、叉尖朝上，
  叉齿所在的面朝前，全长 1.5 米（官方钉棒 1.46），原点在离杆尾 0.25 米处。

剪块：立绘里信号枪枪口冒的烟、电弧手枪枪口的电火花被 Tripo 做成了实体。游戏里开火特效另有，静止的一缕烟会让枪看着永远在冒。
焊点后按「整个连通块落在视图的某个框里」删掉；一个框什么也没删到就报错（Tripo 原件换了或烟和枪身连成一块，要先 --inspect 看连通块）。

用法（Blender 后台模式抛异常默认仍退出 0：必须同时查退出码与最后一行的 PASS 标记）：
    D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/bestiary_gear_import.py -- \
        --glb-dir ArtSource/Bestiary/tripo/glb_img [--only ReedHat,NailGun] [--preview-dir Build/bestiary_gear_preview] [--no-export] [--inspect]
成功时最后一行打印 BESTIARY_GEAR_IMPORT_OK。作者工程默认由 unity_project_path.py 解析，也可显式传 --project。
"""

import argparse
import json
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_mesh as csm  # noqa: E402
import sky_island_boss_gear_import as gear  # noqa: E402
import sky_island_tripo_import as tripo  # noqa: E402
from bestiary_body_mesh import weld  # noqa: E402
from helmet_fit import load_profiles, validate_staging_bounds  # noqa: E402
from unity_project_path import find_unity_project  # noqa: E402

PASS_MARKER = 'BESTIARY_GEAR_IMPORT_OK'
TEXTURE_LIMIT = 512
HELMET_BOX = (1.0, 0.8, 1.0)       # 不拉伸：只按宽度等比缩放，高、深跟着模型走
CAPE_BOX = (1.06, 0.60, 0.72)      # 斗篷 / 披风 / 蓑衣：同天空岛蓑衣甲
COAT_BOX = (1.02, 0.62, 0.66)      # 上衣 / 外套：同天空岛星炉背甲

# 头 / 甲：键（BestiaryItemIds.GearKeys）-> (GLB, 槽位, 目标盒, 是否按轴拉伸, 三角面预算, 方位角, 前倾角)
# 保暖雨帽原件侧对镜头（后披片在 +X），方位角 90；云丝头巾原件的环在后、两条尾巴朝前，转 180 让尾巴拖在脑后。
WEARABLES = {
    'ReedHat':              ('23_reed_hat',                'Helmat', (0.9, 0.8, 1.0), False, 8000, 0, 0),
    'ForkliftCap':          ('25_forklift_cap',            'Helmat', (0.66, 0.8, 1.0), False, 8000, 78, 8),
    'TrackwalkerCap':       ('27_trackwalker_cap',         'Helmat', (0.62, 0.8, 1.0), False, 8000, 0, 0),
    'ScarecrowHood':        ('29_scarecrow_hood',          'Helmat', (0.95, 0.8, 1.0), False, 8000, 8, 0),
    'FrogmanMask':          ('31_frogman_mask',            'Helmat', (0.85, 0.8, 1.0), False, 8000, 5, 0),
    'HazmatMask':           ('33_hazmat_mask',             'Helmat', (0.72, 0.8, 1.0), False, 8000, 0, 0),
    'WhiteBearHood':        ('35_white_bear_hood',         'Helmat', (0.85, 0.8, 1.0), False, 8000, 0, 0),
    'InsulatedRainHat':     ('37_insulated_rain_hat',      'Helmat', (0.78, 0.8, 1.0), False, 8000, 90, 0),
    'CloudSilkHeadscarf':   ('39_cloud_silk_headscarf',    'Helmat', (0.66, 0.8, 1.0), False, 8000, 180, 0),
    'ReedRaincoat':         ('24_reed_raincoat',           'Armor', CAPE_BOX, True, 10000, 0, 0),
    'ForkliftCoveralls':    ('71_forklift_coveralls_top',  'Armor', COAT_BOX, True, 10000, 0, 0),
    'TrackwalkerHiVisCoat': ('28_trackwalker_hi_vis_coat', 'Armor', COAT_BOX, True, 10000, 0, 0),
    'ScarecrowCloak':       ('30_scarecrow_cloak',         'Armor', CAPE_BOX, True, 10000, 0, 0),
    'TidalFrogmanSuit':     ('72_tidal_frogman_suit_top',  'Armor', COAT_BOX, True, 10000, 0, 0),
    'HazmatSuit':           ('73_hazmat_suit_top',         'Armor', COAT_BOX, True, 10000, 0, 0),
    'WhiteBearCloak':       ('36_white_bear_cloak',        'Armor', CAPE_BOX, True, 10000, 0, 0),
    'InsulatedRaincoat':    ('38_insulated_raincoat',      'Armor', COAT_BOX, True, 10000, 0, 0),
    'CloudSilkCape':        ('40_cloud_silk_cape',         'Armor', CAPE_BOX, True, 10000, 0, 0),
    # 岚君的头甲（2026-12-22）：盔的宽度算上两只角
    'MoonsquallHelm':       ('../stormlord/12_moon_helm',  'Helmat', (0.78, 1.0, 1.0), False, 12000, 0, 0),
    'MoonsquallArmor':      ('../stormlord/13_moon_armor', 'Armor', COAT_BOX, True, 12000, 0, 0),
}

# 枪：键 -> (GLB, 视图, 枪管朝向角, 枪口 (横, 竖), 握把 (横, 竖), 枪口在握把前几米, 三角面预算, 剪块 [(方式, 横下, 横上, 竖下, 竖上)])
# 剪块方式 part：删掉整个落在框里的连通块；bright：删掉框里贴图偏白（亮且不饱和）的面，用于和枪身连成一块的电火花。
# 视图 front：相机在 -Y，横 = X、竖 = Z；left：相机在 -X，横 = -Y、竖 = Z（鱼叉枪、浮石投掷器的 Tripo 原件侧着放）。
# 朝向角按画面算：0 朝右、180 朝左、逆时针为正。
GUNS = {
    'RustyNailShotgun':   ('41_rusty_nail_shotgun',   'front', 41, (0.25, 0.84), (-0.22, 0.32), 0.36, 10000, []),
    'NailGun':            ('42_nail_gun',             'front', 168, (-0.50, 0.90), (0.15, 0.52), 0.42, 10000, []),
    'FlareGun':           ('43_flare_gun',            'front', 176, (-0.37, 0.69), (0.18, 0.47), 0.26, 8000,
                           [('part', -0.60, -0.20, 0.60, 1.05)]),
    'HarpoonGun':         ('45_harpoon_gun',          'left', 162, (-0.33, 0.50), (0.24, 0.24), 0.80, 10000, []),
    'InjectorGun':        ('46_injector_gun',         'front', 157, (-0.47, 0.90), (0.10, 0.42), 0.32, 8000, []),
    'FrostSniper':        ('47_frost_sniper',         'front', 0, (0.49, 0.21), (-0.28, 0.13), 0.95, 12000, []),
    'ArcPistol':          ('48_arc_pistol',           'front', 160, (-0.43, 0.80), (0.12, 0.42), 0.30, 8000,
                           [('bright', -0.50, -0.36, 0.70, 0.90)]),
    'FloatstoneLauncher': ('49_floatstone_launcher',  'left', 164, (-0.45, 0.66), (0.13, 0.33), 0.50, 10000, []),
}

# 岚使与岚君的枪（2026-12-22）：Tripo 原件往纵深斜着，按画面平面读点会歪，直接给三维点（Blender 源坐标，正 / 左 / 俯三张视图各量一次）。
# 键 -> (GLB, 枪管轴上靠后一点, 枪口, 握把, 枪口在握把前几米, 三角面预算)。画面上方取世界 +Z 在枪管法平面里的分量。
AXIS_GUNS = {
    'AnchorChainCannon': ('../stormlord/09_chain_cannon', (-0.096, 0.01, 0.4545), (0.275, 0.0, 0.735), (-0.261, 0.03, 0.2675), 0.55, 12000),
    'SpikeRepeater':     ('../stormlord/10_spike_repeater', (-0.4125, 0.0, 0.1127), (0.385, 0.0, 0.154), (-0.3025, 0.0, 0.085), 0.62, 12000),
    'Moonwatcher':       ('../stormlord/14_moonwatcher', (-0.44, -0.13, 0.121), (0.42, 0.12, 0.809), (-0.151, -0.045, 0.259), 0.75, 14000),
}

# 帆刃：刃只在杆的一侧，主成分会被刃带歪，同样直接给杆的两头。键 -> (GLB, 杆尾, 杆头, 刃所在的一侧, 全长米, 原点离杆尾米, 三角面预算)
AXIS_MELEE = {
    'Sailblade': ('../stormlord/11_sailblade', (-0.44, -0.096, 0.0655), (0.4455, 0.1375, 0.9675), (1.0, 0.0, -1.0), 1.5, 0.25, 12000),
}

# 草叉：键 -> (GLB, 视图, 杆朝向角（杆尾指向叉尖，只用来定正负）, 杆尾 (横, 竖)（只作记录）, 全长米, 原点离杆尾米, 三角面预算)
MELEE = {
    'Pitchfork': ('44_pitchfork', 'front', 47, (-0.47, 0.05), 1.5, 0.25, 8000),
}

# 弹弓：键 -> (GLB, 全长米, 握点离柄尾的比例, 叉口抬起度数, 三角面预算)。见文件头。
SLINGS = {
    'Slingshot': ('74_slingshot', 0.36, 0.2, 15, 6000),
}

SLOT_SUFFIX = {'Helmat': '_Helmet', 'Armor': '_Armor'}


def base_name(key):
    if key in GUNS or key in SLINGS or key in AXIS_GUNS:
        return 'Bestiary' + key + '_Gun'
    if key in MELEE or key in AXIS_MELEE:
        return 'Bestiary' + key + '_Melee'
    return 'Bestiary' + key + SLOT_SUFFIX[WEARABLES[key][1]]


def basis_rotation(src, dst):
    """src、dst 各是三条单位正交向量（同手性）：返回把 src[i] 转到 dst[i] 的 4x4 旋转。"""
    s = Matrix((src[0], src[1], src[2])).transposed()
    t = Matrix((dst[0], dst[1], dst[2])).transposed()
    return (t @ s.transposed()).to_4x4()


def view_point(view, h, v, depth):
    return Vector((h, depth, v)) if view == 'front' else Vector((depth, -h, v))


def view_dir(view, angle):
    c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    return Vector((c, 0.0, s)) if view == 'front' else Vector((0.0, -c, s))


def view_up(view, angle):
    """画面里与枪管垂直、竖分量为正的方向（握把在枪管下方）。"""
    c, s = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    h, v = (-s, c) if c > 0 else (s, -c)
    if abs(c) < 1e-6:
        raise SystemExit('枪管竖直时分不出上下：%s' % angle)
    return view_dir(view, math.degrees(math.atan2(v, h)))


def view_coords(view, co):
    return (co.x, co.z) if view == 'front' else (-co.y, co.z)


def bounds(mesh):
    coords = [v.co for v in mesh.vertices]
    return (Vector([min(c[i] for c in coords) for i in range(3)]), Vector([max(c[i] for c in coords) for i in range(3)]))


def components(bm):
    seen = set()
    for start in bm.verts:
        if start.index in seen:
            continue
        seen.add(start.index)
        stack, comp = [start], []
        while stack:
            a = stack.pop()
            comp.append(a)
            for e in a.link_edges:
                b = e.other_vert(a)
                if b.index not in seen:
                    seen.add(b.index)
                    stack.append(b)
        yield comp


def inspect(obj, view):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    rows = []
    for comp in components(bm):
        hv = [view_coords(view, v.co) for v in comp]
        rows.append((len(comp), min(p[0] for p in hv), max(p[0] for p in hv), min(p[1] for p in hv), max(p[1] for p in hv)))
    bm.free()
    rows.sort(reverse=True)
    for n, h0, h1, v0, v1 in rows[:40]:
        print('  块 %6d 顶点  横 %+.3f ~ %+.3f  竖 %+.3f ~ %+.3f' % (n, h0, h1, v0, v1))
    print('  共 %d 块' % len(rows))


def base_color_pixels(obj):
    """第一张 base color 贴图的像素（numpy，高 × 宽 × 4，线性值）。"""
    import numpy as np
    for slot in obj.material_slots:
        material = slot.material
        if material is None or not material.use_nodes:
            continue
        for node in material.node_tree.nodes:
            if node.type == 'TEX_IMAGE' and node.image is not None:
                w, h = node.image.size
                px = np.empty(w * h * 4, dtype=np.float32)
                node.image.pixels.foreach_get(px)
                return px.reshape(h, w, 4)
    raise RuntimeError('没有 base color 贴图，按颜色剪不了')


def cut_parts(obj, view, boxes):
    """part：删掉整个落在框里的连通块（烟）。bright：删掉框里贴图偏白的面（电火花）。
    任何一个框什么也没删到就失败：Tripo 原件换了，或烟和枪身连成了一块，要先 --inspect 看连通块。"""
    if not boxes:
        return 0
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    doomed_verts, doomed_faces, hit = [], [], [0] * len(boxes)
    inside = lambda hv, b: b[1] <= hv[0] <= b[2] and b[3] <= hv[1] <= b[4]
    if any(b[0] == 'part' for b in boxes):
        for comp in components(bm):
            hv = [view_coords(view, v.co) for v in comp]
            for i, b in enumerate(boxes):
                if b[0] == 'part' and all(inside(p, b) for p in hv):
                    doomed_verts.extend(comp)
                    hit[i] += len(comp)
                    break
    if any(b[0] == 'bright' for b in boxes):
        px = base_color_pixels(obj)
        h, w = px.shape[:2]
        uv_layer = bm.loops.layers.uv.active
        for f in bm.faces:
            c = view_coords(view, f.calc_center_median())
            for i, b in enumerate(boxes):
                if b[0] != 'bright' or not inside(c, b):
                    continue
                u = sum(l[uv_layer].uv.x for l in f.loops) / len(f.loops)
                v = sum(l[uv_layer].uv.y for l in f.loops) / len(f.loops)
                r, g, bl = px[min(h - 1, max(0, int(v * h))), min(w - 1, max(0, int((u % 1.0) * w)))][:3]
                hi, lo = max(r, g, bl), min(r, g, bl)
                if hi > 0.55 and (hi - lo) / max(hi, 1e-6) < 0.35:
                    doomed_faces.append(f)
                    hit[i] += 1
                break
    if not all(hit):
        bm.free()
        raise RuntimeError('剪块框没删到东西（先 --inspect 看连通块）：%s' % [b for b, n in zip(boxes, hit) if not n])
    if doomed_verts:
        bmesh.ops.delete(bm, geom=doomed_verts, context='VERTS')
    if doomed_faces:
        alive = [f for f in doomed_faces if f.is_valid]
        bmesh.ops.delete(bm, geom=alive, context='FACES')
    bm.to_mesh(obj.data)
    bm.free()
    obj.data.update()
    return sum(hit)


def stand_upright(obj, azimuth, pitch):
    """绕 Z 转 azimuth 度把正面转到 -Y（原件正面从 -Y 往 -X 偏 azimuth 度），再绕 X 转 pitch 度让正面往下压（见文件头）。"""
    rot = Matrix.Rotation(math.radians(pitch), 4, 'X') @ Matrix.Rotation(math.radians(azimuth), 4, 'Z')
    obj.data.transform(rot)
    obj.data.update()


def place_gun(obj, spec):
    """枪管转到 -Y、握把在下；原点放到握把点，等比缩放到枪口在握把前 N 米。返回挂点（Unity 坐标）。"""
    _, view, angle, muzzle_hv, grip_hv, forward, _, _ = spec
    mesh = obj.data
    lo, hi = bounds(mesh)
    depth = (lo.y + hi.y) / 2 if view == 'front' else (lo.x + hi.x) / 2
    d = view_dir(view, angle)
    up = view_up(view, angle)
    muzzle = view_point(view, muzzle_hv[0], muzzle_hv[1], depth)
    grip = view_point(view, grip_hv[0], grip_hv[1], depth)
    along = (muzzle - grip).dot(d)
    if along <= 0:
        raise RuntimeError('枪口不在握把前面：朝向角或两个点读错了')
    scale = forward / along
    rot = basis_rotation((d.cross(up), d, up), (Vector((-1, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, 1))))
    mesh.transform(Matrix.Scale(scale, 4) @ rot @ Matrix.Translation(-grip))
    mesh.update()
    muzzle_b = scale * (rot @ (muzzle - grip))
    lo, hi = bounds(mesh)
    to_unity = lambda p: [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]
    muzzle_u = [0.0, round(muzzle_b.z, 4), round(-muzzle_b.y, 4)]
    return {
        'scale': round(scale, 5),
        'muzzle': muzzle_u,
        # Tec（战术配件）：照官方口径放在枪口后方、略低于枪管（格洛克 0.8 / 0.5，AK-103 0.55 / 1.0）
        'tec': [0.0, round(muzzle_u[1] * 0.7, 4), round(muzzle_u[2] * 0.6, 4)],
        'boundsMin': to_unity((hi.x, hi.y, lo.z)),
        'boundsMax': to_unity((lo.x, lo.y, hi.z)),
    }


def place_sling(obj, spec):
    """弹弓：叉口朝 -Y（Unity 前）放平再抬 tilt 度，原点在握点，全长缩到 length 米。返回挂点（Unity 坐标，同 place_gun）。"""
    _, length, grip_frac, tilt, _ = spec
    mesh = obj.data
    lo, hi = bounds(mesh)
    height = hi.z - lo.z
    if height <= 0:
        raise RuntimeError('弹弓原件没有高度')
    cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
    grip = Vector((cx, cy, lo.z + grip_frac * height))
    muzzle = Vector((cx, cy, hi.z - 0.1 * height))
    scale = length / height
    rot = Matrix.Rotation(math.radians(90 - tilt), 4, 'X')
    mesh.transform(Matrix.Scale(scale, 4) @ rot @ Matrix.Translation(-grip))
    mesh.update()
    muzzle_b = scale * (rot.to_3x3() @ (muzzle - grip))
    lo, hi = bounds(mesh)
    to_unity = lambda p: [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]
    muzzle_u = [0.0, round(muzzle_b.z, 4), round(-muzzle_b.y, 4)]
    return {
        'scale': round(scale, 5),
        'muzzle': muzzle_u,
        'tec': [0.0, round(muzzle_u[1] * 0.7, 4), round(muzzle_u[2] * 0.6, 4)],
        'boundsMin': to_unity((hi.x, hi.y, lo.z)),
        'boundsMax': to_unity((lo.x, lo.y, hi.z)),
    }


def sockets_of(mesh, scale, muzzle_b):
    lo, hi = bounds(mesh)
    to_unity = lambda p: [round(-p[0], 4), round(p[2], 4), round(-p[1], 4)]
    muzzle_u = to_unity(muzzle_b)
    return {
        'scale': round(scale, 5),
        'muzzle': muzzle_u,
        'tec': [muzzle_u[0], round(muzzle_u[1] * 0.7, 4), round(muzzle_u[2] * 0.6, 4)],
        'boundsMin': to_unity((hi.x, hi.y, lo.z)),
        'boundsMax': to_unity((lo.x, lo.y, hi.z)),
    }


def place_axis_gun(obj, spec):
    """按三维点摆枪：枪管轴转到 -Y，原点放在握把，等比缩放到枪口在握把前 N 米。返回挂点（Unity 坐标，同 place_gun）。"""
    _, rear, muzzle, grip, forward, _ = spec
    rear, muzzle, grip = Vector(rear), Vector(muzzle), Vector(grip)
    d = (muzzle - rear).normalized()
    up = (Vector((0, 0, 1)) - d * d.z).normalized()
    along = (muzzle - grip).dot(d)
    if along <= 0:
        raise RuntimeError('枪口不在握把前面：三个点读错了')
    scale = forward / along
    rot = basis_rotation((d.cross(up), d, up), (Vector((-1, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, 1))))
    # 握把点挪到枪管所在的竖直面里，枪不会偏在手的一侧
    side = d.cross(up)
    grip = grip + side * (muzzle - grip).dot(side)
    obj.data.transform(Matrix.Scale(scale, 4) @ rot @ Matrix.Translation(-grip))
    obj.data.update()
    return sockets_of(obj.data, scale, scale * (rot.to_3x3() @ (muzzle - grip)))


def place_axis_melee(obj, spec):
    """按杆的两头摆：杆转到 +Z（Unity +Y），刃所在的一侧朝 -Y（Unity 前），原点在离杆尾 grip 米处，全长 length 米。"""
    _, tail, tip, blade, length, grip, _ = spec
    tail, tip = Vector(tail), Vector(tip)
    d = (tip - tail).normalized()
    face = (Vector(blade) - d * Vector(blade).dot(d)).normalized()
    up, front = Vector((0, 0, 1)), Vector((0, -1, 0))
    rot = basis_rotation((d, face, d.cross(face)), (up, front, up.cross(front)))
    mesh = obj.data
    mesh.transform(rot @ Matrix.Translation(-tail))
    lo, hi = bounds(mesh)
    scale = length / (hi.z - lo.z)
    mesh.transform(Matrix.Translation((0, 0, -grip)) @ Matrix.Scale(scale, 4) @ Matrix.Translation((0, 0, -lo.z)))
    mesh.update()
    lo, hi = bounds(mesh)
    return {'scale': round(scale, 5), 'boundsMin': [round(-hi.x, 4), round(lo.z, 4), round(-hi.y, 4)],
            'boundsMax': [round(-lo.x, 4), round(hi.z, 4), round(-lo.y, 4)]}


def place_melee(obj, spec):
    """杆转到 +Z（Unity +Y），叉齿展开的那一面朝 -Y（Unity 前），原点在离杆尾 grip 米处，全长 length 米。

    原件不一定躺在画面平面里（草叉往纵深斜了约 10°），按画面读点会歪：杆的方向取顶点的第一主轴、叉齿展开方向取第二主轴，
    画面里的朝向角只用来定正负（叉尖那头为正）。杆线过杆尾一段（全长最后 8%）的顶点重心。"""
    import numpy as np
    _, view, angle, _, length, grip, _ = spec
    mesh = obj.data
    co = np.array([tuple(v.co) for v in mesh.vertices])
    center = co.mean(axis=0)
    _, vecs = np.linalg.eigh(np.cov((co - center).T))
    d = Vector(vecs[:, 2]).normalized()
    if d.dot(view_dir(view, angle)) < 0:
        d = -d
    toward_camera = Vector((0, -1, 0)) if view == 'front' else Vector((-1, 0, 0))
    face = d.cross(Vector(vecs[:, 1])).normalized()
    if face.dot(toward_camera) < 0:
        face = -face
    proj = (co - center) @ np.array(d)
    lo_p, hi_p = proj.min(), proj.max()
    tail = co[proj <= lo_p + (hi_p - lo_p) * 0.08].mean(axis=0)
    start = Vector(tail) + d * (lo_p - float((tail - center) @ np.array(d)))
    scale = length / (hi_p - lo_p)
    rot = basis_rotation((d, face, d.cross(face)),
                         (Vector((0, 0, 1)), Vector((0, -1, 0)), Vector((0, 0, 1)).cross(Vector((0, -1, 0)))))
    mesh.transform(Matrix.Translation((0, 0, -grip)) @ Matrix.Scale(scale, 4) @ rot @ Matrix.Translation(-start))
    mesh.update()
    lo, hi = bounds(mesh)
    return {'scale': round(scale, 5), 'boundsMin': [round(-hi.x, 4), round(lo.z, 4), round(-hi.y, 4)],
            'boundsMax': [round(-lo.x, 4), round(hi.z, 4), round(-lo.y, 4)]}


def finish_surface(obj):
    """拉伸、旋转后自定义法线不再可信：清掉，按角度重算平滑（同百兽志身体）。"""
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    if obj.data.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    csm.smooth(obj)


def render_preview(obj, out_dir, key, markers):
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'TEXTURE'
    sc.render.resolution_x = 320
    sc.render.resolution_y = 320
    if sc.world is None:
        sc.world = bpy.data.worlds.new('w')
    extra = []
    for name, p in markers:
        bpy.ops.mesh.primitive_uv_sphere_add(radius=0.025, location=p)
        ball = bpy.context.active_object
        ball.name = name
        extra.append(ball)
    lo, hi = bounds(obj.data)
    for b in extra:
        lo = Vector(map(min, lo, b.location))
        hi = Vector(map(max, hi, b.location))
    ctr = (lo + hi) / 2
    size = max(hi - lo) * 1.15
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    sc.collection.objects.link(cam)
    sc.camera = cam
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = size
    # 俯视不用 to_track_quat：视线几乎竖直时跟踪解不稳定，画面可能整个转半圈。单位旋转的相机朝 -Z 看、画面上方 = +Y。
    # 所以三张图里：正面图镜头在 -Y；侧面图镜头在 -X，正面在画面右边；俯视图正面在画面下方。
    for name, d in (('front', Vector((0, -1, 0))), ('left', Vector((-1, 0, 0))), ('top', Vector((0, 0, 1)))):
        cam.location = ctr + d * size * 3
        cam.rotation_euler = (0, 0, 0) if name == 'top' else (-d).to_track_quat('-Z', 'Y').to_euler()
        sc.render.filepath = str(out_dir / ('%s_%s.png' % (key, name)))
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(cam, do_unlink=True)
    for b in extra:
        bpy.data.objects.remove(b, do_unlink=True)
    bpy.context.view_layer.objects.active = obj


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--glb-dir', required=True)
    parser.add_argument('--project', help='默认使用 BOSSRUSH_UNITY_PROJECT / unity_project_path.py')
    parser.add_argument('--only')
    parser.add_argument('--preview-dir')
    parser.add_argument('--no-export', action='store_true', help='只出预览，不写作者工程，也不核头盔校准表')
    parser.add_argument('--inspect', action='store_true', help='列出枪的连通块（定剪块框用）')
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
    args = parser.parse_args(argv)

    every = list(WEARABLES) + list(GUNS) + list(MELEE) + list(SLINGS) + list(AXIS_GUNS) + list(AXIS_MELEE)
    wanted = args.only.split(',') if args.only else every
    unknown = set(wanted) - set(every)
    if unknown:
        raise SystemExit('未知装备件：' + ', '.join(sorted(unknown)))
    glb_dir = Path(args.glb_dir).resolve()
    out_dir = None
    if not args.no_export:
        project = args.project or find_unity_project()
        if not project:
            raise SystemExit('找不到 Unity 作者工程，请设置 BOSSRUSH_UNITY_PROJECT')
        out_dir = Path(project).resolve() / 'Assets' / 'BestiaryGear' / 'Models'
        out_dir.mkdir(parents=True, exist_ok=True)
    preview = Path(args.preview_dir).resolve() if args.preview_dir else None
    if preview:
        preview.mkdir(parents=True, exist_ok=True)
    fit_profiles = load_profiles()

    manifest = []
    for key in wanted:
        base = base_name(key)
        spec = WEARABLES.get(key) or GUNS.get(key) or MELEE.get(key) or SLINGS.get(key) or AXIS_GUNS.get(key) or AXIS_MELEE.get(key)
        source = glb_dir / (spec[0] + '.glb')
        if not source.is_file():
            # 缺件直接失败：owner 否决「资源不对就降级」，缺一件就不该继续打包。
            raise RuntimeError('缺少 Tripo 模型：' + str(source))
        tripo.clear_scene()
        obj = tripo.import_model(source)
        before = sum(len(p.vertices) - 2 for p in obj.data.polygons)
        record = {'key': key, 'base': base, 'source': source.name, 'trianglesBefore': before}
        markers = []
        if key in WEARABLES:
            _, slot, box, stretch, budget, azimuth, pitch = spec
            stand_upright(obj, azimuth, pitch)
            welded = weld(obj, 1e-4)
            staged = gear.normalise_equipment(obj, box, stretch, 0.0, slot)
            record.update({'slot': slot, 'box': list(box), 'stretch': stretch, 'azimuth': azimuth, 'pitch': pitch, 'bounds': staged})
        elif key in GUNS:
            budget = spec[6]
            # 先焊：GLB 沿 UV 缝拆开了顶点，不焊的话连通块只是 UV 岛，分不出烟和枪身
            welded = weld(obj, 1e-4)
            if args.inspect:
                print('==', key, spec[1])
                inspect(obj, spec[1])
            record['cut'] = cut_parts(obj, spec[1], spec[7])
            sockets = place_gun(obj, spec)
            record['sockets'] = sockets
            mu = sockets['muzzle']
            markers = [('muzzle', Vector((0, -mu[2], mu[1]))), ('grip', Vector((0, 0, 0)))]
        elif key in SLINGS:
            budget = spec[4]
            welded = weld(obj, 1e-4)
            sockets = place_sling(obj, spec)
            record['sockets'] = sockets
            mu = sockets['muzzle']
            markers = [('muzzle', Vector((0, -mu[2], mu[1]))), ('grip', Vector((0, 0, 0)))]
        elif key in AXIS_GUNS:
            budget = spec[5]
            welded = weld(obj, 1e-4)
            sockets = place_axis_gun(obj, spec)
            record['sockets'] = sockets
            mu = sockets['muzzle']
            markers = [('muzzle', Vector((-mu[0], -mu[2], mu[1]))), ('grip', Vector((0, 0, 0)))]
        elif key in AXIS_MELEE:
            budget = spec[6]
            welded = weld(obj, 1e-4)
            record['bounds'] = place_axis_melee(obj, spec)
            markers = [('grip', Vector((0, 0, 0)))]
        else:
            budget = spec[6]
            welded = weld(obj, 1e-4)
            record['bounds'] = place_melee(obj, spec)
            markers = [('grip', Vector((0, 0, 0)))]
        after = tripo.decimate(obj, budget)
        if after > budget:
            raise RuntimeError('%s 减面后仍超预算：%d > %d' % (key, after, budget))
        finish_surface(obj)
        record.update({'welded': welded, 'triangles': after})
        if key in WEARABLES and spec[1] == 'Helmat':
            # 头盔校准表核对的是最终网格（见文件头）：减面、平滑之后再量，Unity 坐标 (x, y, z) = Blender (-x, z, -y)
            lo, hi = bounds(obj.data)
            final = {'min': [lo.x, lo.y, lo.z], 'max': [hi.x, hi.y, hi.z],
                     'widthHeightDepth': [hi.x - lo.x, hi.z - lo.z, hi.y - lo.y]}
            record['unityMesh'] = {
                'meshCenter': [round(-(lo.x + hi.x) / 2, 7), round((lo.z + hi.z) / 2, 7), round(-(lo.y + hi.y) / 2, 7)],
                'meshSize': [round(v, 7) for v in final['widthHeightDepth']]}
            print('HELMET_MESH', base, json.dumps(record['unityMesh']))
            if out_dir is not None:
                validate_staging_bounds(base, spec[1], final, fit_profiles)
        lo, hi = bounds(obj.data)
        size_u = [round(hi.x - lo.x, 3), round(hi.z - lo.z, 3), round(hi.y - lo.y, 3)]
        print('%-22s -> %-36s %6d -> %5d 面  宽高深 %s' % (key, base, before, after, size_u))
        if preview:
            render_preview(obj, preview, key, markers)
        if out_dir is not None:
            unwrapped = tripo.ensure_uv(obj)
            texture = tripo.save_texture(obj, out_dir / (base + '_Albedo.png'), TEXTURE_LIMIT)
            if texture is None:
                raise RuntimeError(key + ' 没有 base color 贴图：Tripo 要选带贴图的输出，白模不打包')
            gear.export_fbx(obj, out_dir / (base + '.fbx'))
            if key in GUNS or key in SLINGS or key in AXIS_GUNS:
                (out_dir / (base + '_sockets.json')).write_text(json.dumps(record['sockets'], indent=2), encoding='utf-8')
            record.update({'uvGenerated': unwrapped, 'texture': texture})
        manifest.append(record)

    if out_dir is not None:
        manifest_path = out_dir / 'manifest.json'
        merged = {}
        if manifest_path.is_file():
            try:
                merged = {m['key']: m for m in json.loads(manifest_path.read_text(encoding='utf-8'))}
            except (ValueError, KeyError, TypeError):
                merged = {}
        merged.update({m['key']: m for m in manifest})
        manifest_path.write_text(json.dumps([merged[k] for k in every if k in merged], indent=2, ensure_ascii=False), encoding='utf-8')
    print('%s 本次 %d 件  合计 %d 面' % (PASS_MARKER, len(manifest), sum(m['triangles'] for m in manifest)))


if __name__ == '__main__':
    main()
