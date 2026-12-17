"""地底百兽厅 · 第 2 步（CPython）：第 1 步烘好的贴图与网格 → Assets/Bestiary/Hollow/<块>.brcm，布局 → Assets/Data/BeastHollow.json。

文件格式与收集品陈列模型相同，运行时 Integration/BeastHollow/BeastHollowScenery.cs 用同一个 CollectibleShowcaseModels.Parse 读。

用法：python -X utf8 tools/beast_hollow_pack.py --src <第 1 步的输出目录>
"""

import argparse
import json
import sys
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).resolve().parent))
import collectible_showcase_pack as csp  # noqa: E402
from bestiary_body_pack import write_brcm  # noqa: E402

ROOT = Path(__file__).resolve().parent.parent


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--src', required=True)
    args = ap.parse_args()
    src, out = Path(args.src), ROOT / 'Assets/Bestiary/Hollow'
    out.mkdir(parents=True, exist_ok=True)
    layout = json.loads((src / 'layout.json').read_text(encoding='utf-8'))
    names, total = [], 0
    for png in sorted(src.glob('*.png')):
        name = png.stem
        img = Image.open(png).convert('RGB')
        size = write_brcm(out / (name + '.brcm'), csp.quantize_mesh((src / (name + '.mesh.bin')).read_bytes()), csp.build_texture(img, img.size[0]), img.size[0])
        names.append(name)
        total += size
        print('HOLLOW_PACK_OK', name, size, flush=True)
    if len(names) != 20:
        raise SystemExit('HOLLOW_PACK_FAIL 应有 20 块，现在 %d 块' % len(names))
    for old in out.glob('*.brcm'):
        if old.stem not in names:
            old.unlink()
    rows = lambda key: ',\n    '.join(json.dumps(r, separators=(',', ':')) for r in layout[key])  # noqa: E731
    text = '{\n  "chunks": %s,\n  "solids": [\n    %s\n  ],\n  "lamps": [\n    %s\n  ]\n}\n' % (json.dumps(names), rows('solids'), rows('lamps'))
    (ROOT / 'Assets/Data/BeastHollow.json').write_text(text, encoding='utf-8', newline='\n')
    print('HOLLOW_PACK_PASS', len(names), total)


if __name__ == '__main__':
    main()
