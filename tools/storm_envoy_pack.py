"""三只岚使的模型 · 第 2 步（CPython）：第 1 步的网格 + Tripo 颜色贴图 → Assets/Bestiary/Bodies/<编号>/<件>.brcm。

一只身上拆出来的几件共用原件那一张贴图：贴图只放在主件里，其余放一张 4×4 的占位（运行时换成主件的材质）。
暗处提亮一档：码头、站场、岛上都是岚潮天，官方摆件材质还会再压一道。

用法：python -X utf8 tools/storm_envoy_pack.py --glb-dir ArtSource/Bestiary/tripo/stormlord --mesh-dir <第 1 步的输出目录>
"""

import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_pack as csp  # noqa: E402
from bestiary_body_pack import write_brcm  # noqa: E402

# 第 1 步的名字 → 部件目录（编号同 StormEnvoyRules.Ids）
FOLDERS = {'anchor': 'tg_envoy_anchor', 'derail': 'ls_envoy_derail', 'derail_car': 'ls_envoy_derail', 'longsail': 'si_envoy_longsail'}
SIZE = 1024
GAMMA = 0.80


def lift(img):
    a = np.asarray(img.convert('RGB'), np.float32) / 255.0
    return Image.fromarray(np.clip(np.power(a, GAMMA) * 255.0, 0, 255).astype(np.uint8))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--mesh-dir', required=True)
    ap.add_argument('--out-dir', default='Assets/Bestiary/Bodies')
    args = ap.parse_args()
    report = json.loads((Path(args.mesh_dir) / 'report.json').read_text(encoding='utf-8'))
    if set(report) != set(FOLDERS):
        raise SystemExit('四个模型要一起打：%s' % sorted(report))
    placeholder = csp.build_texture(Image.new('RGB', (4, 4), (128, 128, 128)), 4)
    total = 0
    for envoy, row in report.items():
        out = Path(args.out_dir) / FOLDERS[envoy]
        out.mkdir(parents=True, exist_ok=True)
        full = csp.build_texture(lift(csp.glb_base_color(Path(args.glb_dir) / row['glb'])), SIZE)
        for i, part in enumerate(row['parts']):
            mesh = csp.quantize_mesh((Path(args.mesh_dir) / ('%s_%s.mesh.bin' % (envoy, part['name']))).read_bytes())
            n = write_brcm(out / (part['name'] + '.brcm'), mesh, full if i == 0 else placeholder, SIZE if i == 0 else 4)
            total += n
            print('STORM_ENVOY_PACK', FOLDERS[envoy], part['name'], n)
    print('STORM_ENVOY_PACK_PASS', total)


if __name__ == '__main__':
    main()
