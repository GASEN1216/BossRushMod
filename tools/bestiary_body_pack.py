"""百兽志巢穴主身体 · 第 2 步（CPython）：第 1 步切好的部件网格 + Tripo 颜色贴图 → Assets/Bestiary/Bodies/<家族 id>/part_NN.brcm。

文件格式与收集品陈列模型相同（布局见 tools/collectible_showcase_pack.py 开头），运行时 Bestiary/Body/BestiaryBodyAssets.cs
用同一个 CollectibleShowcaseModels.Parse 读。一只巢穴主的几个部件共用一张贴图：
- part_00 带整张 1024 DXT1 贴图（含 mip 链）；
- part_01 起只带 4×4 的灰色占位贴图（Parse 要求每个文件都有合法贴图段），运行时读完就销毁，材质用 part_00 那张。
这样分节虫五节不必存五份 1024 贴图。

用法：python -X utf8 tools/bestiary_body_pack.py --glb-dir <Tripo GLB 目录> --mesh-dir <第 1 步的输出目录> [--out-dir Assets/Bestiary/Bodies] [--only <家族 id>]
"""

import argparse
import json
import struct
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_pack as csp  # noqa: E402

TEX_SIZE = 1024
PLACEHOLDER_SIZE = 4

# 贴图整体偏黑的件：暗部抬成本色的烟灰，免得被官方摆件材质（_Color 0.59）再压一道后在地图上糊成一团黑。
# (阈值 V, 烟色 RGB 0..1, 混合强度)，同收集品的 TEX_LIFT_DARK。
TEX_LIFT_DARK = {
    'ls_lair_coalgolem': (0.30, (0.30, 0.28, 0.27), 0.55),
}


def write_brcm(path, mesh_bytes, levels, size):
    tex_bytes = b''.join(levels)
    with open(path, 'wb') as f:
        f.write(b'BRCM')
        f.write(struct.pack('<i', 1))
        f.write(mesh_bytes)
        f.write(struct.pack('<iiiii', size, size, len(levels), 1, len(tex_bytes)))
        f.write(tex_bytes)
    return path.stat().st_size


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--mesh-dir', required=True)
    ap.add_argument('--out-dir', default='Assets/Bestiary/Bodies')
    ap.add_argument('--only', default=None, help='只打这几只（逗号分隔的家族 id）')
    args = ap.parse_args()
    only = set(args.only.split(',')) if args.only else None
    mesh_dir, out_root = Path(args.mesh_dir), Path(args.out_dir)
    report = json.loads((mesh_dir / 'body_report.json').read_text(encoding='utf-8'))
    placeholder = csp.build_texture(Image.new('RGB', (PLACEHOLDER_SIZE, PLACEHOLDER_SIZE), (128, 128, 128)), PLACEHOLDER_SIZE)
    failures, packed = 0, 0
    for row in report:
        fid = row['family']
        if only and fid not in only:
            continue
        if row.get('status') != 'ok':
            failures += 1
            print('BODY_PACK_ERR', fid, '第 1 步没出这只：', row.get('status'))
            continue
        try:
            base = csp.glb_base_color(Path(args.glb_dir) / row['glb'])
            if fid in TEX_LIFT_DARK:
                base = csp.lift_dark(base, *TEX_LIFT_DARK[fid])
            levels = csp.build_texture(base, TEX_SIZE)
            out_dir = out_root / fid
            out_dir.mkdir(parents=True, exist_ok=True)
            for old in out_dir.glob('part_*.brcm'):
                old.unlink()
            sizes = []
            for part in row['parts']:
                i = part['part']
                mesh_bytes = csp.quantize_mesh((mesh_dir / fid / ('part_%02d.mesh.bin' % i)).read_bytes())
                if i == 0:
                    sizes.append(write_brcm(out_dir / ('part_%02d.brcm' % i), mesh_bytes, levels, TEX_SIZE))
                else:
                    sizes.append(write_brcm(out_dir / ('part_%02d.brcm' % i), mesh_bytes, placeholder, PLACEHOLDER_SIZE))
            packed += 1
            print('BODY_PACK_OK', fid, len(sizes), 'parts', sum(sizes), 'bytes')
        except Exception as e:
            failures += 1
            print('BODY_PACK_ERR', fid, e)
    print('BODY_PACK_PASS %d' % packed if not failures and packed else 'BODY_PACK_FAIL %d' % failures)


if __name__ == '__main__':
    main()
