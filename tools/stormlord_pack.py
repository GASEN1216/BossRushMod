"""岚君六件模型 · 第 2 步（CPython）：第 1 步的网格 + Tripo 颜色贴图 → Assets/Bestiary/Bodies/stormlord/*.brcm，另画一张尾绸和须的布纹。

五张图是分开生成的，鳞色各差一点（头偏灰、尾偏深、爪偏亮），接在一条龙上会看出接缝：
只对「暗色的鳞」这一类像素做统一：把它们的平均色挪到同一个墨绿，骨刺、肚皮、帆布、眼睛不动。
墨绿本身也比原图提亮一档：官方摆件材质还会再压一道，原样进游戏是一团黑。

用法：python -X utf8 tools/stormlord_pack.py --glb-dir ArtSource/Bestiary/tripo/stormlord --mesh-dir <第 1 步的输出目录> [--out-dir ...] [--only limb,ribbon]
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

TEX = {'head': 1024, 'body': 1024, 'tail': 1024, 'wing': 1024, 'claw': 1024, 'limb': 64}   # limb 用龙身那张贴图，自己这份只占位
SCALE = np.array([88.0, 112.0, 98.0])       # 五件统一的鳞色（sRGB）；河谷里永远是夜，低于这个数就糊成一团黑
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


def ribbon(path, w=512, h=128):
    """尾绸和须的布纹：根在左、梢在右。下面四分之一是须（素的），上面是绸：米白的丝，正中一道金脊，两边压金线，根上染一截鳞色接住尾尖。"""
    rng = np.random.default_rng(7)
    u, v = np.meshgrid(np.linspace(0, 1, w), np.linspace(1, 0, h))   # v 从下往上
    cream, tip, gold, scale = (np.array(c, np.float32) for c in ((188, 172, 142), (206, 203, 194), (178, 124, 48), (62, 98, 86)))
    a = cream + (tip - cream) * (u ** 1.6)[..., None]
    # 顺着带子走的丝：几层粗细不同的横条，越往梢越乱
    thread = np.zeros((h, w), np.float32)
    for rows, depth in ((8, 11.0), (22, 8.0), (64, 6.0)):
        knots = rng.normal(0, 1, (rows + 1, 9))
        y, x = v * rows, u * 8
        yi, xi = np.minimum(y.astype(int), rows - 1), np.minimum(x.astype(int), 7)
        fy, fx = y - yi, x - xi
        fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
        thread += depth * ((knots[yi, xi] * (1 - fx) + knots[yi, xi + 1] * fx) * (1 - fy) + (knots[yi + 1, xi] * (1 - fx) + knots[yi + 1, xi + 1] * fx) * fy)
    a += thread[..., None]
    k = np.clip((v - 0.3) / 0.68, 0, 1)            # 绸面上从左边到右边
    silk = (v > 0.27).astype(np.float32)
    rib = np.exp(-((k - 0.5) / (0.055 - 0.035 * u)) ** 2) * silk * np.clip(1.15 - u, 0, 1)
    edge = (np.exp(-(k / 0.05) ** 2) + np.exp(-((1 - k) / 0.05) ** 2)) * silk * 0.55 * np.clip(1.1 - u, 0, 1)
    a = a * (1 - 0.16 * np.exp(-((np.abs(k - 0.5) - 0.13) / 0.07) ** 2) * silk)[..., None]   # 金脊两侧压暗一点，脊才立得起来
    a += (gold - a) * np.clip(rib + edge, 0, 1)[..., None]
    a += (scale - a) * (np.clip((0.085 - u) / 0.06, 0, 1) * silk)[..., None]
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), 'RGB').convert('RGBA').save(path)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--glb-dir', required=True)
    ap.add_argument('--mesh-dir', required=True)
    ap.add_argument('--out-dir', default='Assets/Bestiary/Bodies/stormlord')
    ap.add_argument('--only', help='只打指定资源（逗号分隔，ribbon 指尾绸贴图）')
    args = ap.parse_args()
    valid = set(TEX) | {'ribbon'}
    only = valid if args.only is None else {name.strip() for name in args.only.split(',')}
    unknown = only - valid
    if unknown:
        ap.error('--only 含未知资源：' + ', '.join(repr(name) for name in sorted(unknown)))
    parts = [name for name in TEX if name in only]
    mesh_dir = Path(args.mesh_dir)
    if parts:
        report = json.loads((mesh_dir / 'report.json').read_text(encoding='utf-8'))
        missing = set(parts) - report.keys()
        if missing:
            ap.error('网格报告缺少部件：' + ', '.join(sorted(missing)))
    out = Path(args.out_dir)
    out.mkdir(parents=True, exist_ok=True)
    for name in parts:
        size = TEX[name]
        img = csp.glb_base_color(Path(args.glb_dir) / report[name]['glb'])
        was = None
        if name in SCALED:
            img, was = unify(img)
        mesh = csp.quantize_mesh((mesh_dir / (name + '.mesh.bin')).read_bytes())
        n = write_brcm(out / (name + '.brcm'), mesh, csp.build_texture(img, size), size)
        print('STORMLORD_PACK', name, n, '鳞色原来', None if was is None else [round(float(v)) for v in was])
    if 'ribbon' in only:
        ribbon(out / 'ribbon.png')
    print('STORMLORD_PACK_PASS')


if __name__ == '__main__':
    main()
