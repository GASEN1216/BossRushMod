# -*- coding: utf-8 -*-
"""把潮闸镇 Blender 阶段的产物同步进 Unity 作者工程的 Assets/Tidegate/（只增改这一个目录，不删任何文件）。

来源是 ArtSource/Tidegate/（tools/build_tidegate_blend.py 的输出）。内容没变的文件不覆盖，免得 Unity 白白重新导入。
二进制数据改成 .bytes 扩展名，Unity 才会当 TextAsset 导入。

用法：python tools/sync_tidegate_to_unity.py [--project <Unity 工程根目录>]
"""
from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import unity_project_path  # noqa: E402

REPO = Path(__file__).resolve().parent.parent
SRC = REPO / 'ArtSource' / 'Tidegate'
TERRAIN_LAYERS = ['grassTex', 'sandTex', 'mudTex', 'rockTex', 'paving', 'asphalt', 'concrete']


def plan():
    """(来源, 作者工程里 Assets/Tidegate 下的相对路径)。"""
    items = []
    for f in sorted((SRC / 'fbx').glob('*.fbx')):
        items.append((f, 'Models/' + f.name))
    for f in sorted((SRC / 'fbx' / 'textures').glob('*.png')):
        items.append((f, 'Textures/Materials/' + f.name))
    for k in TERRAIN_LAYERS:
        items.append((SRC / 'export' / 'tex' / (k + '.png'), 'Textures/Terrain/' + k + '.png'))
    for n in ('tidegate_splat_A.png', 'tidegate_splat_B.png', 'tidegate_lagoon_mask.png'):
        items.append((SRC / 'textures' / n, 'Textures/Terrain/' + n))
    items += [
        (SRC / 'fbx' / 'materials.json', 'Data/materials.json'),
        (SRC / 'fbx' / 'tidegate_roof_faces.json', 'Data/tidegate_roof_faces.json'),
        (SRC / 'fbx' / 'tidegate_stair_rails.json', 'Data/tidegate_stair_rails.json'),
        (SRC / 'export' / 'tidegate_layout.json', 'Data/tidegate_layout.json'),
        (SRC / 'export' / 'manifest.json', 'Data/export_manifest.json'),
        (SRC / 'collision_boxes.json', 'Data/collision_boxes.json'),
        (SRC / 'fit_colliders.json', 'Data/fit_colliders.json'),  # tools/build_tidegate_solids.py：合形碰撞，院墙、码头、灯塔底屋的尺寸也在里面
        (SRC / 'export' / 'terrain_height.f32', 'Data/terrain_height.bytes'),
        (SRC / 'export' / 'terrain_lagoon.u8', 'Data/terrain_lagoon.bytes'),
        (SRC / 'export' / 'grid_height.f32', 'Data/grid_height.bytes'),
        (SRC / 'export' / 'grid_flag.u8', 'Data/grid_flag.bytes'),
        (SRC / 'export' / 'grid_zone.u8', 'Data/grid_zone.bytes'),  # TidegateBoundaryBuilder 按地块选边界实物
        (SRC / 'navigation.json', 'Data/navigation.json'),  # tools/build_tidegate_navigation.py
        # M 图底图三张（高潮、低潮、低潮放干泻湖）：tools/build_tidegate_minimap.py 从实景俯拍出图
        (SRC / 'minimap' / 'tidegate_minimap.png', 'Minimap/tidegate_minimap.png'),
        (SRC / 'minimap' / 'tidegate_minimap_low.png', 'Minimap/tidegate_minimap_low.png'),
        (SRC / 'minimap' / 'tidegate_minimap_drained.png', 'Minimap/tidegate_minimap_drained.png'),
        (SRC / 'minimap' / 'tidegate_minimap.json', 'Minimap/tidegate_minimap.json'),
        (SRC / 'raft' / 'TidegateRaft.fbx', 'Entry/TidegateRaft.fbx'),  # tools/build_tidegate_raft.py：基地入口竹筏，单独打 tidegate_entry 包
    ]
    # 表面贴图（build_tidegate_surface.py）、高清地面图与路边件（export_tidegate_fine_grid.mjs → build_tidegate_ground.py）、植被图集（build_tidegate_flora_atlas.py）
    surface = SRC / 'surface'
    for f in sorted((surface / 'out').glob('*.png')) + [surface / 'out' / 'surface.json']:
        items.append((f, 'Textures/Surface/' + f.name))
    for n in ('zone_a.png', 'zone_b.png', 'tone.png', 'ground.png', 'fine.json'):
        items.append((surface / 'ground' / n, 'Textures/Ground/' + n))
    # 切图幕布的近景贴图（build_tidegate_curtain_textures.py），只给 TidegateCurtain.cs 用
    for n in ('deck_a.png', 'deck_s.png', 'iron_a.png', 'iron_s.png'):
        items.append((surface / 'near' / n, 'Textures/Curtain/' + n))
    # 灯塔塔身整圈展开图（build_tidegate_lighthouse.py）
    for n in ('lighthouse_a.png', 'lighthouse_s.png'):
        items.append((surface / 'lighthouse' / n, 'Textures/Surface/' + n))
    # 水厂院墙、灯塔底屋的墙面和厂牌（build_tidegate_yard_wall.py）
    for n in ('yardwall_a.png', 'yardwall_s.png', 'yardplate_a.png'):
        items.append((surface / 'yard' / n, 'Textures/Surface/' + n))
    items += [
        (surface / 'ground' / 'walk.bin', 'Textures/Ground/walk.bytes'),
        (surface / 'ground' / 'trim.json', 'Data/trim.json'),
        (surface / 'flora' / 'tidegate_flora.png', 'Textures/Flora/tidegate_flora.png'),
        (surface / 'flora' / 'tidegate_flora.json', 'Textures/Flora/tidegate_flora.json'),
        (surface / 'surface_lift.json', 'Data/surface_lift.json'),
    ]
    return items


def export_surface_lift(src: Path) -> None:
    """共面抬高的目标只在 repair_tidegate_surfaces.py 里写一份；导出给 Unity 构建器，重建时直接抬好。"""
    import repair_tidegate_surfaces as repair
    targets = [{'path': path, 'y': list(y) if isinstance(y, tuple) else [y], 'region': list(region) if region else None, 'kind': kind}
               for path, y, region, kind in repair.TARGETS]
    out = src / 'surface' / 'surface_lift.json'
    out.write_text(json.dumps({'delta': repair.DELTA, 'targets': targets}, ensure_ascii=False, indent=1), encoding='utf-8')


def digest(p: Path) -> str:
    h = hashlib.sha256()
    with p.open('rb') as f:
        for chunk in iter(lambda: f.read(1 << 20), b''):
            h.update(chunk)
    return h.hexdigest()


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument('--project')
    args = ap.parse_args()
    project = Path(args.project) if args.project else (Path(p) if (p := unity_project_path.find_unity_project()) else None)
    if project is None or not (project / 'Assets').is_dir():
        print('找不到 Unity 作者工程：' + unity_project_path.describe_missing() if hasattr(unity_project_path, 'describe_missing') else '找不到 Unity 作者工程')
        return 2
    dest_root = project / 'Assets' / 'Tidegate'
    export_surface_lift(SRC)
    missing, copied, same = [], 0, 0
    for src, rel in plan():
        if not src.is_file():
            missing.append(str(src)); continue
        dst = dest_root / rel
        if dst.is_file() and digest(dst) == digest(src):
            same += 1; continue
        dst.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(src, dst); copied += 1
    if missing:
        print('缺少来源文件（先跑 tools/build_tidegate_blend.py --fbx；navigation.json 由 tools/build_tidegate_navigation.py --check 生成；竹筏由 tools/build_tidegate_raft.py 生成）：\n  '
              + '\n  '.join(missing))
        return 1
    print(f'TIDEGATE_SYNC_OK 复制 {copied} 个，未变 {same} 个 → {dest_root}')
    return 0


if __name__ == '__main__':
    sys.exit(main())
