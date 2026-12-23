"""岚君五件模型 · 第 2 步（CPython）：第 1 步的网格 + Tripo 颜色贴图 → Assets/Bestiary/Bodies/stormlord/*.brcm，飘带用画师那张。

五张图是分开生成的，鳞色各差一点（头偏灰、尾偏深、爪偏亮），接在一条龙上会看出接缝：
只对「暗色的鳞」这一类像素做统一：把它们的平均色挪到同一个墨绿，骨刺、肚皮、帆布、眼睛不动。
墨绿本身也比原图提亮一档：官方摆件材质还会再压一道，原样进游戏是一团黑。

用法：python -X utf8 tools/stormlord_pack.py --glb-dir ArtSource/Bestiary/tripo/stormlord --mesh-dir <第 1 步的输出目录> [--out-dir ...]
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

TEX = {'head': 1024, 'body': 1024, 'tail': 1024, 'wing': 1024, 'claw': 1024}
SCALE = np.array([88.0, 112.0, 98.0])       # 五件统一的鳞色（sRGB）；河谷里永远是夜，低于这个数就糊成一团黑
RIBBON = 'docs/guides/images/bestiary-art/14/stormlord_ribbon.png'
SCALED = ('head', 'body', 'tail', 'claw')   # 翅膀没有鳞


def unify(img):
    """暗且不鲜艳的像素算鳞；按暗的程度给权重，边上不出硬印。"""
    a = np.asarray(img, np.float32)
    top, low = a.max(-1), a.min(-1)
    k = np.clip((105.0 - top) / 30.0, 0, 1) * np.clip((38.0 - (top - low)) / 14.0, 0, 1)
    if k.sum() < 100:
        return img, None
    mean = (a * k[..., None]).sum((0, 1)) / k.sum()
    fixed = a * (SCALE / np.maximum(mean, 1.0))
    out = a + (fixed - a) * k[..., None]
    return Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)), mean


def ribbon(path):
    """尾梢的五条飘带和两根须共用画师那张：根在左、梢在右，裁掉四周空白再缩小。"""
    img = Image.open(RIBBON).convert('RGBA')
    img.crop(img.getbbox()).resize((1024, 112), Image.LANCZOS).save(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--mesh-dir', required=True)
    ap.add_argument('--out-dir', default='Assets/Bestiary/Bodies/stormlord')
    args = ap.parse_args()
    report = json.loads((Path(args.mesh_dir) / 'report.json').read_text(encoding='utf-8'))
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    for name, size in TEX.items():
        img = csp.glb_base_color(Path(args.glb_dir) / report[name]['glb'])
        was = None
        if name in SCALED:
            img, was = unify(img)
        mesh = csp.quantize_mesh((Path(args.mesh_dir) / (name + '.mesh.bin')).read_bytes())
        n = write_brcm(out / (name + '.brcm'), mesh, csp.build_texture(img, size), size)
        print('STORMLORD_PACK', name, n, '鳞色原来', None if was is None else [round(float(v)) for v in was])
    ribbon(out / 'ribbon.png')
    print('STORMLORD_PACK_PASS')


if __name__ == '__main__':
    main()
