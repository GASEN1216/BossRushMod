# -*- coding: utf-8 -*-
"""末班编组站材质归类：场景里的件只有顶点色，这里按「哪一组、什么件、什么颜色」认出它是什么材料。

类别号写进顶点流，着色器按 TABLE 取这一类的细节层、起伏、光泽和磨损。TABLE 同时生成 HLSL 与预览页用的 GLSL，两边不会走样。
"""
from __future__ import annotations

import re

import numpy as np

(PLAIN, PAINT, IRON, RUST, SHEET, ZINC, CONCRETE, TIMBER, BOARD, BRICK, PLASTER, CLOTH, RUBBER, RUBBLE, ROCK, LEAF, GLASS, STEEL, GRASS, PLATE, WINDOW) = range(21)
NAMES = ['plain', 'paint', 'iron', 'rust', 'sheet', 'zinc', 'concrete', 'timber', 'board', 'brick', 'plaster', 'cloth', 'rubber', 'rubble', 'rock',
         'leaf', 'glass', 'steel', 'grass', 'plate', 'window']

# 细节层名、明暗强度、法线强度、光滑度、镜面强度、磨损露底量（负数 = 细节层的 G 就是锈 / 灰缝蒙版）、磨损带宽（米）、积尘、露底色（线性）
#            layer        tone  bump  gloss spec  wear  width dust  under(rgb)
TABLE = {
    PLAIN:    ('plain',    .55,  .30,  .30, .035, .10, .006, .10, (.30, .26, .20)),
    PAINT:    ('paint',   1.00,  .90,  .46, .050, .55, .016, .34, (.105, .068, .048)),
    IRON:     ('iron',    1.00,  .90,  .42, .095, .75, .014, .22, (.150, .125, .105)),
    RUST:     ('rust',    1.00,  .85,  .16, .030, .30, .012, .16, (.200, .110, .060)),
    SHEET:    ('sheet',   1.00, 1.00,  .40, .060, -1., .020, .30, (.115, .058, .032)),
    ZINC:     ('zinc',    1.00,  .80,  .44, .080, .40, .012, .26, (.120, .085, .060)),
    CONCRETE: ('concrete', 1.00, 1.00, .14, .030, .34, .030, .26, (.360, .335, .285)),
    TIMBER:   ('timber',  1.00,  .85,  .14, .026, .50, .014, .22, (.330, .255, .180)),
    BOARD:    ('board',   1.00,  .85,  .26, .035, .55, .014, .26, (.235, .175, .115)),
    BRICK:    ('brick',   1.00,  .90,  .12, .026, -1., .022, .18, (.360, .315, .255)),
    PLASTER:  ('plaster', 1.00,  .90,  .12, .026, .30, .028, .20, (.300, .165, .105)),
    CLOTH:    ('cloth',   1.00, 1.00,  .10, .020, .14, .010, .24, (.300, .285, .230)),
    RUBBER:   ('rubber',  1.00,  .80,  .26, .040, .20, .010, .30, (.085, .080, .072)),
    RUBBLE:   ('rubble',  1.10, 1.00,  .16, .035, .00, .010, .10, (.200, .180, .150)),
    ROCK:     ('rock',    1.00, 1.00,  .16, .032, .42, .060, .24, (.330, .320, .270)),
    LEAF:     ('leaf',     .80,  .80,  .22, .040, .00, .010, .00, (.200, .230, .090)),
    GLASS:    ('macro',    .05,  .00,  .88, .060, .00, .010, .20, (.200, .200, .180)),
    STEEL:    ('iron',     .60,  .55,  .66, .240, .10, .010, .00, (.300, .285, .260)),
    GRASS:    ('macro',    .20,  .00,  .16, .030, .00, .010, .00, (.200, .230, .090)),
    PLATE:    ('iron',     .85,  .70,  .30, .060, .30, .012, .30, (.120, .080, .055)),
    WINDOW:   ('macro',    .05,  .00,  .88, .060, .00, .010, .20, (.200, .200, .180)),               # 与玻璃相同，夜里透出屋里的灯光
}
BLEACH = {PAINT: 1., SHEET: 1., BOARD: .8, TIMBER: .7, CLOTH: .7, PLASTER: .3, ZINC: .3, RUST: .3}
FAMILY = {'timber': 0, 'board': 0, 'sheet': 1, 'plaster': 1, 'zinc': 1, 'paint': 1, 'rust': 1, 'brick': 2, 'concrete': 2, 'rubble': 2, 'cloth': 0}


def uv_mode(cls):
    lut = np.array([FAMILY.get(n, 0) for n in NAMES])
    return lut[cls]


def _hex(text):
    return {int(t, 16): None for t in text.split()}


def _table(**kw):
    out = {}
    for name, text in kw.items():
        c = NAMES.index(name.lower())
        for k in _hex(text):
            out[k] = c
    return out


# 颜色 → 材料（各套件自己的调色板，组内含义一致）
COLOURS = _table(
    IRON='293939 3a4546 394946 35423d 34443e 344441 3e4e4b 253834 272d29 26312d 273537 303a37 283335 20292b 455052 414c46 52605c 38564e 374749 2e3a3b',
    PAINT='72837d 75807b 355854 8e4a39 a2503c 874430 57766a 597c81 a64832 a45139 456861 d8a34d d5a84e e8b958 c3a04f b7523c c34d34 a1533c b45d42 526b5a 668485 4d6659 '
          '718e85 577878 7dba83 aa4936 c15b40 79382d cc7954 526f63 4a7375 3e6063 737e75 e2ba73 f2dcac b66a4c d9c69a e4cf9e 4e5c56',
    RUST='9d5843 744b37 7a4a36 776b59 846955 4f4941 594c43 8f6e5a',
    ZINC='96a298 84938a 9ca59c 84988d 8a8c78 89928a bbc0ab 88b0a6',
    STEEL='a4aba4 82908b acafa0 cda464 bc9855',
    TIMBER='9a7954 97734b b09264 926a47 926f4c 997245 71583b 73543d a97d50 8f7354 a18660 89765b 695b4f 826e58 66594f 655e53 756351 6a5a49 7d6a51 785c41 4d3d2f 6f6c62 957865',
    BOARD='705340 8b765a cabd96 e5ce99 e9d291',
    BRICK='877969 a56b51 9a644f ac7155 8e5849 714d43',
    PLASTER='988b76 729079 ebd7ac',
    CONCRETE='ae9e84 b5a78c ad9e87 b4aa93 8e8b80 666a5d 878273 8c8a6f 7d887b 6f6f62 55574d 7a8071 a09a7e 7d7e6b 4a4c45 727c70 716f60 908b6a 666e62 4f5a55',
    CLOTH='8b9270 ddd3bb eadcb9',
    GLASS='557c81 86a19a a4b9a0',
    RUBBLE='7c7568 303e3a 4c5148 48534a',
    PLATE='697c72 727e77 606d60 8c8068',
)
_KEYS = np.array(sorted(COLOURS), 'i8')
_VALS = np.array([COLOURS[k] for k in sorted(COLOURS)], 'i8')


def guess(code):
    """表里没有的颜色按色相猜：偏绿的漆、偏褐的木、灰的水泥。"""
    r, g, b = (code >> 16) & 255, (code >> 8) & 255, code & 255
    hi, lo = np.maximum(np.maximum(r, g), b), np.minimum(np.minimum(r, g), b)
    sat = (hi - lo) / np.maximum(hi, 1)
    warm = r - b
    out = np.full(len(code), PAINT)
    out[(sat < .16)] = CONCRETE
    out[(sat < .22) & (hi < 96)] = IRON
    out[(warm > 30) & (r > g) & (g > b) & (sat > .22) & (sat < .6)] = TIMBER
    return out


def by_colour(code):
    i = np.clip(np.searchsorted(_KEYS, code), 0, len(_KEYS) - 1)
    hit = _KEYS[i] == code
    return np.where(hit, _VALS[i], guess(code)), hit


def classify(path, mat, tex, code, ny, area, facearea, y=None):
    """一个子网格里各三角形的类别。path 节点路径，mat 材质参数，tex 贴图名，y 三角形高度（车辆不传）。"""
    name = path.split('/')[-1]
    out, _ = by_colour(code)
    if tex and re.search(r'Image_(0_001|0_003|0_004|1_001|1_002|1_003|1_004|1_006|2_001|3|3_001|4|6|7)$', tex):
        out[:] = PLAIN                                                      # 招牌、票据、钟面
        return out
    if mat['colors'].get('_EmissionColor', [0])[0] > .05 or mat['floats'].get('_NightGlow', 0) > .01:
        out[:] = PLAIN
        return out
    if tex and tex.endswith('Image_2_002'):                                 # 货包：木箱、篷布、纸包共用一张图
        cloth = np.isin(code, [0x577365, 0x577578, 0x7d8173, 0x636b61, 0xa8a391, 0x374749])
        out[:] = np.where(np.isin(code, [0xc9985c, 0x9c7850, 0xf2dba8, 0xaa925c, 0x9c8253]), TIMBER, np.where(cloth, CLOTH, BOARD))
        return out
    if tex and tex.endswith('Image_2'):                                     # 司机室地板
        out[:] = TIMBER
        return out
    if 'loco017' in path:                                                   # 悬在岔心上的旧机车：锅炉、大梁是铆接钢板，不是瓦楞铁皮
        return out
    big_up = (np.abs(ny) > .45) & (facearea > 2.2)
    if re.search(r'roof|awning|canopy|LeanTo|Bay', name, re.I):
        out[big_up & np.isin(out, [PAINT, IRON, ZINC, RUST, BOARD])] = SHEET
    if y is None and re.search('van|sundries', path):                        # 篷车、守车的车顶
        out[(ny > .6) & (facearea > 2.2) & np.isin(out, [STEEL, ZINC, IRON, RUST, PAINT])] = SHEET
    if y is not None and 'bridge' not in path and 'signal' not in path:              # 头顶上的大片坡面都是瓦楞板
        out[(ny > .45) & (facearea > 2.2) & (y > 2.1) & np.isin(out, [PAINT, RUST, BOARD, CONCRETE, PLASTER] + ([PLATE] if 'Bay_Roof' in path else []))] = SHEET
    return out


def tame(rgb, cls):
    """大太阳下浅色面会顶到全白、看不出材质：按类别把线性亮度的高段压下来，色相不动。"""
    lum = rgb @ np.array([.30, .59, .11], 'f4')
    knee, slope = np.full(len(cls), .17, 'f4'), np.full(len(cls), .42, 'f4')
    free = np.isin(cls, [GLASS, WINDOW, LEAF, GRASS])
    knee[cls == PLAIN], slope[cls == PLAIN] = .40, .45                  # 招牌、标签要认得清，只压最顶上那一段
    want = np.where((lum > knee) & ~free, knee + (lum - knee) * slope, lum)
    return rgb * (want / np.maximum(lum, 1e-4))[:, None]


def colour_code(rgb):
    h = np.rint(np.clip(rgb, 0, 1) * 255).astype('i8')
    return h[:, 0] * 65536 + h[:, 1] * 256 + h[:, 2]


def table_source(layers, glsl=False):
    """着色器里的常量表。A = 层, 明暗, 法线, 光滑；B = 镜面, 磨损, 1/带宽, 积尘；C = 露底色。"""
    n = len(TABLE)
    rows = [[], [], []]
    for c in range(n):
        layer, tone, bump, gloss, spec, wear, width, dust, under = TABLE[c]
        rows[0].append((layers.index(layer), tone, bump, gloss))
        rows[1].append((spec, wear, 1 / width, dust))
        rows[2].append((*under, BLEACH.get(c, 0)))
    text = '// tools/lastshift_art/materials.py 生成，不要手改\n#define LS_CLASS_COUNT %d\n' % n
    for tag, r in zip('ABC', rows):
        body = ', '.join(('vec4(%s)' if glsl else 'float4(%s)') % ', '.join('%.4g' % v if '.' in '%.4g' % v or 'e' in '%.4g' % v else '%.4g.0' % v for v in row) for row in r)
        text += ('const vec4 LSClass%s[%d] = vec4[%d](%s);\n' % (tag, n, n, body)) if glsl else ('static const float4 LSClass%s[%d] = { %s };\n' % (tag, n, body))
    return text
