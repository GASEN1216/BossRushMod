"""核对发布的编组站场景包：旧的脏地皮没有混回来，地坪用的就是刚烘好的那一份。

2026-11-13 owner 嫌地面脏，四片磨损地皮（worn ground）清成了全透明。2026-12-24 重做美术以后，场景包里不再有这四片
网格，也不再用旧的 yard_ground_atlas；地坪是 `tools/build_lastshift_art.py` 按布局重新烘的分层贴图。这里钉四件事：
包里没有旧地皮和旧图集；包里的地坪、站外地面贴图与离线成品逐字节一致（忘了重打包、打了旧成品都会红）；站界以内铺的
是 2 cm 一像素的细图，不是站外那张 8 cm 的粗图（同日出过一次：整个站场都用了粗图，地面发糊，肉眼看不出是哪张）；
作者源文件（FBX、旧图集）仍是清干净的那一份，重新导出不会把脏地皮带回来。
"""
import argparse
import json
from pathlib import Path
import sys


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from clean_lastshift_ground import ART, ATLAS, BUNDLE, ORIGINAL_ATLAS_SHA256, PROPS, fbx_colors, sha  # noqa: E402
from lastshift_ground_finish import WORN_GROUND_MESHES  # noqa: E402
from unity_project_path import find_unity_project  # noqa: E402

LAYOUT = ROOT / 'ArtSource/LastShiftYard/export/lastshift_layout.json'
FINE, COARSE = 'LS_A_Ground', 'LS_A_GroundOuter'
GROUND_TEXTURES = ('ls_ground_color', 'ls_ground_weight', 'ls_ground_extra', 'ls_outer_color', 'ls_outer_weight', 'ls_outer_extra')


def scene_errors(names, textures, baked):
    """names：包里全部物体名；textures：包里贴图名 → 原始数据；baked：离线成品名 → 原始数据。"""
    errors = ['旧的磨损地皮又进包了：' + n for n in sorted(WORN_GROUND_MESHES & set(names))]
    if 'yard_ground_atlas' in textures:
        errors.append('包里还带着旧地坪图集 yard_ground_atlas')
    for name in GROUND_TEXTURES:
        if name not in textures:
            errors.append('包里缺地坪贴图 ' + name)
        elif name not in baked:
            errors.append('离线成品缺 ' + name)
        elif textures[name] != baked[name]:
            errors.append('包里的 ' + name + ' 不是当前这份离线成品（改完美术没重打包）')
    return errors


def coverage_errors(sheets, land):
    """sheets：地坪材质名 → 三角形平面坐标 (n,3,2)；land：站界多边形（Unity 的 x、z）。"""
    import numpy as np
    from PIL import Image, ImageDraw

    scale, half, size = 4, 128, 1024                                        # 25 cm 一格

    def mask(polygons):
        image = Image.new('1', (size, size))
        draw = ImageDraw.Draw(image)
        for polygon in polygons:
            draw.polygon([((x + half) * scale, (z + half) * scale) for x, z in polygon], fill=1)
        return np.asarray(image)

    yard = mask([land])
    fine, coarse = ((mask(sheets.get(name, ())) & yard).sum() / yard.sum() for name in (FINE, COARSE))
    errors = []
    if fine < .985:
        errors.append('站界以内只有 %.1f%% 铺着细图' % (fine * 100))
    if coarse > .02:
        errors.append('站界以内有 %.1f%% 铺的是站外粗图' % (coarse * 100))
    return errors


def self_check():
    """判据自检：每条都要能转红。"""
    land = [(-20, -20), (20, -20), (20, 20), (-20, 20)]
    whole, half = [[(-30, -30), (30, -30), (30, 30)], [(-30, -30), (30, 30), (-30, 30)]], [[(-30, -30), (30, -30), (30, 30)]]
    if coverage_errors({FINE: whole}, land) or not all(coverage_errors(q, land) for q in ({FINE: half}, {COARSE: whole}, {FINE: whole, COARSE: half})):
        return False
    good = {n: n.encode() for n in GROUND_TEXTURES}
    stale, short = dict(good), dict(good)
    stale['ls_ground_color'] = b'old'
    del short['ls_outer_color']
    return (not scene_errors(['Ground'], good, good)
            and scene_errors([next(iter(WORN_GROUND_MESHES))], good, good)
            and scene_errors([], dict(good, yard_ground_atlas=b''), good)
            and scene_errors([], stale, good) and scene_errors([], short, good))


def read_bundle(path):
    import UnityPy

    import numpy as np
    from UnityPy.helpers.MeshHelper import MeshHandler

    names, textures, sheets, wanted, renderers = [], {}, {FINE: [], COARSE: []}, {}, []
    for obj in UnityPy.load(str(path)).objects:
        kind = obj.type.name
        if kind in ('GameObject', 'Mesh'):
            names.append(obj.peek_name())
        elif kind == 'Texture2D':
            texture = obj.read()
            if texture.m_Name in GROUND_TEXTURES or texture.m_Name == 'yard_ground_atlas':
                textures[texture.m_Name] = bytes(texture.get_image_data())
        elif kind == 'Material' and obj.peek_name() in sheets:
            wanted[obj.path_id] = obj.peek_name()
        elif kind == 'MeshRenderer':
            renderers.append(obj)
    for obj in renderers:
        renderer = obj.read()
        ids = [m.path_id for m in renderer.m_Materials]
        if not ids or ids[0] not in wanted:
            continue
        for part in renderer.m_GameObject.read().m_Component:
            pointer = getattr(part, 'component', part)
            if pointer.type.name != 'MeshFilter':
                continue
            handler = MeshHandler(pointer.read().m_Mesh.read())
            handler.process()
            points = np.asarray(handler.m_Vertices, 'f8').reshape(-1, 3)[:, [0, 2]]
            sheets[wanted[ids[0]]].extend(points[np.asarray(handler.m_IndexBuffer, 'i8').reshape(-1, 3)])
    return names, textures, sheets


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--bundle', type=Path, default=ROOT / 'Assets/arenas' / BUNDLE)
    parser.add_argument('--art', type=Path, default=None, help='离线成品目录，默认作者工程的 LastShiftRaidExport/art')
    parser.add_argument('--atlas', type=Path, default=ART / 'export/tex' / ATLAS)
    parser.add_argument('--fbx', type=Path, default=ART / 'fbx' / PROPS)
    parser.add_argument('--fbx-addon', type=Path, default=Path('D:/blender/5.2/scripts/addons_core/io_scene_fbx'))
    args = parser.parse_args()
    if not self_check():
        print('LastShiftGroundFinishPropertyTest: FAIL 判据自检没转红')
        return 1
    if args.art is None:
        project = find_unity_project()
        args.art = Path(project) / 'LastShiftRaidExport/art' if project else Path('missing')
    baked = {n: args.art / (n + '.tex') for n in GROUND_TEXTURES}
    if not all(p.is_file() for p in (args.bundle, args.atlas, args.fbx, LAYOUT, *baked.values())):
        print('LastShiftGroundFinishPropertyTest: PARTIAL 缺发布包、离线成品或作者源文件')
        return 2
    import numpy as np
    from rebuild_lastshift_fbx_layers import Group, load_blender_tools

    try:
        names, textures, sheets = read_bundle(args.bundle)
        errors = scene_errors(names, textures, {n: p.read_bytes() for n, p in baked.items()})
        land = [(x, -z) for x, *_, z in json.loads(LAYOUT.read_text(encoding='utf-8'))['land']]
        errors += coverage_errors(sheets, land)
        if sha(args.atlas.read_bytes()) == ORIGINAL_ATLAS_SHA256:
            errors.append('作者的旧图集又带回了退役的脏地皮')
        if not args.fbx_addon.is_dir():
            print('LastShiftGroundFinishPropertyTest: PARTIAL 本机没有 Blender 的 FBX 编解码')
            return 2
        _, codec = load_blender_tools(args.fbx_addon)
        for name, data in fbx_colors(Group(args.fbx, codec)).items():
            if np.any(np.asarray(data)[3::4]):
                errors.append('作者 FBX 里还有看得见的脏地皮：' + name)
    except (ValueError, OSError) as error:
        errors = [str(error)]
    for error in errors:
        print('  [FAIL] ' + error)
    print('LastShiftGroundFinishPropertyTest: ' + ('FAIL' if errors else 'PASS（场景包、离线成品与作者源文件）'))
    return 1 if errors else 0


if __name__ == '__main__':
    raise SystemExit(main())
