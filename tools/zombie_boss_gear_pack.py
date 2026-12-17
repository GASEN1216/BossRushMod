"""丧尸 Boss 外形部件 · 第 2 步（CPython）：第 1 步的网格与颜色贴图 → Assets/ZombieMode/BossGear/<键>.brcm。

文件格式与收集品陈列模型相同，运行时经 BestiaryBodyAssets.AcquireFile 借模板（官方 SodaLit 材质）。
用法：python -X utf8 tools/zombie_boss_gear_pack.py --mesh-dir <第 1 步的输出目录> [--out-dir Assets/ZombieMode/BossGear]
"""

import argparse
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_pack as bbp  # noqa: E402
import collectible_showcase_pack as csp  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--mesh-dir', required=True)
    ap.add_argument('--out-dir', default='Assets/ZombieMode/BossGear')
    args = ap.parse_args()
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    total = 0
    meshes = sorted(Path(args.mesh_dir).glob('*.mesh.bin'))
    for path in meshes:
        key = path.name[:-len('.mesh.bin')]
        image = Image.open(path.with_name(key + '.png')).convert('RGB')
        levels = csp.build_texture(image, image.width)
        total += bbp.write_brcm(out / (key + '.brcm'), csp.quantize_mesh(path.read_bytes()), levels, image.width)
    print('GEAR_PACK_PASS %d parts %d bytes' % (len(meshes), total) if meshes else 'GEAR_PACK_FAIL')


if __name__ == '__main__':
    main()
