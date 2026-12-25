# -*- coding: utf-8 -*-
"""成品（LastShiftRaidExport/art）+ 中间产物（Build/lastshift-art）→ 网页预览目录 Build/lastshift-art/look。

不开 Unity 就能按游戏镜头看末班编组站：着色核心与 Unity 着色器是同一份文件，光照、雾、调色按仓库区实拍校过。
M 键地图的底图也从这里拍（见 look.js 末尾的 mapShot）。

    python -X utf8 tools/lastshift_art/look/prepare.py
    python -X utf8 tools/lastshift_art/look/prepare.py curtain                # 只备切图过场的小景，打开 /curtain.html，占用小得多
    python tools/tidegate_dev_server.py 5496 Build/lastshift-art/look Build/lastshift-art/look/out     # 打开 http://localhost:5496/

页面加载后要占几 GB 内存，看完关掉标签页。大图用硬链接，不多占磁盘。
"""
from __future__ import annotations

import json
import os
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
sys.path.insert(0, str(ROOT / 'tools'))
from lastshift_art import detail, entry, export, ground, materials, signs  # noqa: E402
from unity_project_path import find_unity_project  # noqa: E402

RAW = ROOT / 'Build/lastshift-art'
OUT = RAW / 'look'
SHARED = ('g_color.rgb', 'g_splat.rgba', 'g_occ.rg', 'o_color.rgb', 'o_splat.rgba', 'o_occ.rg', 'ao.bin', *('detail_%s.npy' % n for n in detail.LAYERS))
LIFT = 60.                                                                   # 剪票处小包摆在站场上空，按仓库区里的朝向（转 90°）
LEAF, SOIL = 15.5, 12.5                                                      # 植被、地坪顶点流里没有材质类别，按这两类补
GROUND = '''uniform vec4 uGRect;
LSMaterial groundSurface(vec3 p, vec3 n) {
  vec2 q = (p.xz - uGRect.xy) / uGRect.zw;
  return LSGround(p, n, pow(texture(uGMap, q).rgb, vec3(2.2)), texture(uGSplat, q), texture(uGOcc, q).rg, uWet, uRain, uTime);
}
'''


def link(source, target):
    target.unlink(missing_ok=True)
    try:
        os.link(source, target)
    except OSError:
        shutil.copyfile(source, target)


def floor():
    """剪票处脚下垫一块水泥地，看影子和接触。"""
    v = np.zeros(4, export.SOLID)
    v['p'] = [(-14, LIFT, -14), (-14, LIFT, 14), (14, LIFT, 14), (14, LIFT, -14)]
    v['n'], v['e'], v['c'] = (0, 127, 0, 0), 60, (128, 122, 108, 255)
    v['s'][:, :2], v['s'][:, 2], v['s'][:, 3] = v['p'][:, [0, 2]], materials.CONCRETE + .5, 1
    return v, np.array([0, 1, 2, 0, 2, 3], '<u4')


def scene(art, book, stand=None):
    """各种顶点流统一成实心件那一种，网页只写一套顶点输入。灯晕、光束不进预览。"""
    kinds = dict(solid=export.SOLID, plant=export.PLANT, ground=export.GROUND)
    draws, base, first = [], 0, 0
    pool = [(art, book, m) for m in book['meshes']] + ([(stand[0], stand[1], m) for m in stand[1]['meshes']] if stand else [])
    maps = {}
    with open(OUT / 'scene.vtx', 'wb') as fv, open(OUT / 'scene.idx', 'wb') as fi:
        if stand:
            v, index = floor()
            fv.write(v.tobytes())
            fi.write(index.tobytes())
            draws.append(dict(first=0, count=6, tex=None, emis=[0, 0, 0, 1], night=0, day=0, ripple=0, cut=0, ground=False, outer=False, vehicle=False, shadow=True, only=False, path='/Entry/floor'))
            base, first = 4, 6
        for home, book, m in pool:
            if m['fmt'] not in kinds:
                continue
            if home not in maps:
                maps[home] = np.memmap(home / 'art.vtx', np.uint8, 'r'), np.memmap(home / 'art.idx', '<u4', 'r')
            vb, ib = maps[home]
            kind, mat = kinds[m['fmt']], book['materials'][m['mat']]
            v = np.frombuffer(vb[m['vo']:m['vo'] + m['vn'] * kind.itemsize].tobytes(), kind).copy()
            if m.get('pivot'):
                v['p'] += np.array(m['pivot'], np.float32)
            o = v
            if home != art:
                v['p'], v['n'][:, :3] = v['p'][:, [2, 1, 0]] * (1, 1, -1) + (0, LIFT, 0), v['n'][:, [2, 1, 0]] * (1, 1, -1)
            if m['fmt'] != 'solid':
                o = np.zeros(len(v), export.SOLID)
                o['p'], o['n'], o['e'], o['c'] = v['p'], v['n'], 60, 255
                o['s'][:, :2], o['s'][:, 2], o['s'][:, 3] = v['p'][:, [0, 2]], LEAF if m['fmt'] == 'plant' else SOIL, 1
                if m['fmt'] == 'plant':
                    o['c'][:, :3] = v['c'][:, :3]
            index = (ib[m['io']:m['io'] + m['tn'] * 3] + base).astype('<u4')
            fv.write(o.tobytes())
            fi.write(index.tobytes())
            draws.append(dict(first=first, count=len(index), tex=mat.get('tex') or None, emis=[*mat.get('emission', [0, 0, 0]), 1], night=mat.get('night', 0), day=mat.get('day', 0),
                              ripple=mat.get('ripple', 0), cut=mat.get('cutoff', 0) or 0, ground=m['fmt'] == 'ground', outer=bool(mat.get('outer', 0)),
                              vehicle=bool(m.get('vehicle')), shadow=bool(m['shadow']), only=bool(m.get('only')), path=('/Entry/' if home != art else '/' + m['path'] + '/') + m['name']))
            base += len(o)
            first += len(index)
    book = json.loads((art / 'art.json').read_text(encoding='utf-8'))
    volume = next(t for t in book['textures'] if t['name'] == 'ls_occlusion')
    json.dump(dict(stride=export.SOLID.itemsize, verts=base, draws=draws, layers=list(detail.LAYERS), rects=book['rects'], lift=LIFT,
                   volume=dict(size=[volume['w'], volume['h'], volume['depth']], min=volume['min'], span=volume['span']),
                   maps={k: [d.w, d.h] for k, d in (('g', ground.INNER), ('o', ground.OUTER))}), open(OUT / 'scene.json', 'w'))
    return base, first // 3, len(draws)


def shaders():
    layers = ''.join('#define LS_LAYER_%s %d.0\n' % (n.upper(), k) for k, n in enumerate(detail.LAYERS))
    (OUT / 'classes.glsl').write_text(layers + materials.table_source(detail.LAYERS, True), encoding='utf-8')
    shutil.copyfile(HERE.parent / 'LastShiftSurfaceCore.hlsl', OUT / 'core.glsl')


def curtain_page(art):
    """切图过场的小景：成品加两张远景画。"""
    from lastshift_art import curtain
    home = OUT / 'curtain'
    home.mkdir(parents=True, exist_ok=True)
    for name in ('art.vtx', 'art.idx', 'art.json'):
        shutil.copyfile(art / name, home / name)
    for name in detail.LAYERS:
        a = np.load(RAW / ('detail_%s.npy' % name))
        a.reshape(512, 2, 512, 2, 4).mean((1, 3)).round().astype('u1').tofile(home / ('d_%s.raw' % name))
    (home / 'layers.json').write_text(json.dumps(list(detail.LAYERS)))
    Image.fromarray(curtain.sheet()).convert('RGBA').save(home / 'lastshift_curtain_signs.png')
    Image.fromarray(curtain.floor_sheet()).convert('RGBA').save(home / 'lastshift_curtain_floor.png')
    for v in ('go', 'back'):
        Image.open(ROOT / ('docs/guides/images/curtain-backdrops/curtain_backdrop_lastshift_%s.png' % v)).convert('RGB').resize((2048, 1024), Image.LANCZOS).save(home / ('backdrop_%s.jpg' % v), quality=95)
    (OUT / 'curtain.html').write_text((HERE / 'index.html').read_text(encoding='utf-8').replace('look.js', 'curtain.js'), encoding='utf-8')
    shutil.copyfile(HERE / 'curtain.js', OUT / 'curtain.js')
    shaders()
    print('LASTSHIFT_LOOK_OK curtain')


def main():
    project = find_unity_project()
    art = Path(project) / 'LastShiftRaidExport/art' if project else None
    if art is None or not (art / 'art.json').is_file():
        print('缺成品：先跑 tools/build_lastshift_art.py')
        return 2
    (OUT / 'out').mkdir(parents=True, exist_ok=True)
    if sys.argv[1:] == ['curtain']:
        curtain_page(art.parent / 'art_curtain')
        return 0
    book = json.loads((art / 'art.json').read_text(encoding='utf-8'))
    desk = art.parent / 'art_entry'                                         # 仓库区剪票处：build_lastshift_art.py entry
    stats = scene(art, book, (desk, json.loads((desk / 'art.json').read_text(encoding='utf-8'))) if (desk / 'art.json').is_file() else None)
    for name in SHARED:
        link(RAW / name, OUT / name)
    for name in ('index.html', 'look.js'):
        shutil.copyfile(HERE / name, OUT / name)
    (OUT / 'tex').mkdir(exist_ok=True)
    signs.build().convert('RGBA').save(OUT / 'tex/lastshift_signs.png')
    Image.fromarray(entry.sheet()).convert('RGBA').save(OUT / 'tex/lastshift_entry_signs.png')
    for name in {m['tex'] for m in book['materials'].values() if m.get('tex')} - {'lastshift_signs'}:
        shutil.copyfile(Path(project) / 'Assets/LastShiftYard/Textures/Materials' / (name + '.png'), OUT / 'tex' / (name + '.png'))
    shaders()
    (OUT / 'ground.glsl').write_text(ground.GLSL + GROUND, encoding='utf-8')
    print('LASTSHIFT_LOOK_OK', *stats)
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
