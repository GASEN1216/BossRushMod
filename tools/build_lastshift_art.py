#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""末班编组站美术：从 Blender 组装出来的基础几何，生成游戏里真正看见的那一套模型、地坪和贴图。

流程（改了模型或布局才要全跑）：
    Unity -executeMethod BossRush.LastShiftBuilder.ExportSourceAndExit   # 基础世界 → LastShiftRaidExport/source
    python tools/build_lastshift_art.py                                  # 约 1.5 分钟 → LastShiftRaidExport/art
    Unity -executeMethod BossRush.LastShiftBuilder.BuildAndExit          # 搬进场景、打包

用法：python tools/build_lastshift_art.py [detail|smoke|ground|scene ...]   不带参数 = 全部；中间产物在 Build/lastshift-art，随时可以重生
      python tools/build_lastshift_art.py entry                            只重出仓库区剪票处的小包 → LastShiftRaidExport/art_entry，再跑 Unity 的 BossRush.LastShiftBuilder.BuildEntryAndExit
      python tools/build_lastshift_art.py curtain                          只重出切图过场的小景 → LastShiftRaidExport/art_curtain，再跑 BossRush.LastShiftBuilder.BuildCurtainAndExit
      python tools/build_lastshift_art.py layout                           只动了原型布局里的实心体时：布局、碰撞盒、寻路一次重出（再跑 sync_lastshift_to_unity.py）
"""
from __future__ import annotations

import argparse
import hashlib
import os
import subprocess
import sys
import time
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / 'tools'))
from unity_project_path import describe_missing, find_unity_project  # noqa: E402

LAYOUT = ROOT / 'ArtSource/LastShiftYard/export/lastshift_layout.json'
RAW = ROOT / 'Build/lastshift-art'
T0 = time.time()


def log(*a):
    print('%6.1fs' % (time.time() - T0), *a, flush=True)


def one_detail(name):
    import numpy as np
    from lastshift_art import detail
    np.save(RAW / ('detail_%s.npy' % name), np.rint(detail.build([name])[name] * 255).astype('u1'))
    return name


def step_detail(out):
    """细节层很少动：源码没变就沿用上一次的。"""
    import json
    from lastshift_art import detail, export
    stamp = hashlib.sha256((ROOT / 'tools/lastshift_art/detail.py').read_bytes()).hexdigest()
    mark = out / 'ls_detail.json'
    if mark.is_file() and (out / 'ls_detail.tex').is_file() and json.loads(mark.read_text())['stamp'] == stamp:
        log('detail 没变')
        return
    with ProcessPoolExecutor(2) as pool:
        for n in pool.map(one_detail, detail.LAYERS):
            log('detail', n)
    rec = export.detail_array(out, RAW)
    mark.write_text(json.dumps(dict(stamp=stamp, rec=rec)))
    log('detail 压好')


def step_ground(source, out, which):
    import json
    import numpy as np
    from lastshift_art import assemble, export, ground
    dom, tag, name = (ground.INNER, 'g', 'ls_ground') if which == 'inner' else (ground.OUTER, 'o', 'ls_outer')
    marks = assemble.marks(assemble.read(source))
    colour, splat, wet = ground.paint(LAYOUT, marks, lambda *a: log(which, *a), dom)
    if not (RAW / 'detail_macro.npy').is_file():
        one_detail('macro')
    ground.weather(colour, np.load(RAW / 'detail_macro.npy')[..., 0], dom)
    colour.tofile(RAW / (tag + '_color.rgb'))
    splat.tofile(RAW / (tag + '_splat.rgba'))
    wet.tofile(RAW / (tag + '_wet.r'))
    recs = [export.texture(out, name + '_color', colour, 'DXT1', True, wrap='clamp', aniso=0), export.texture(out, name + '_weight', np.ascontiguousarray(splat), 'BC7', wrap='clamp', aniso=0)]
    (out / (name + '.json')).write_text(json.dumps(recs))
    log(which, '压好')


def step_smoke(out):
    import json
    from lastshift_art import export, smoke
    stamp = hashlib.sha256((ROOT / 'tools/lastshift_art/smoke.py').read_bytes()).hexdigest()
    mark = out / 'ls_smoke.json'
    if mark.is_file() and json.loads(mark.read_text())['stamp'] == stamp and all((out / n).is_file() for n in ('ls_smoke_a.tex', 'ls_smoke_b.tex')):
        log('smoke 没变')
        return
    recs = [export.texture(out, name, a, 'BC7', wrap='clamp', aniso=1) for name, a in zip(('ls_smoke_a', 'ls_smoke_b'), smoke.build())]
    mark.write_text(json.dumps(dict(stamp=stamp, recs=recs)))
    log('smoke 写完')


def step_layout():
    """原型布局 proto/layout.mjs → 导出布局的实心体与逻辑网格 → 碰撞盒 → 寻路。碰撞盒走组装脚本的同一个函数，只是不开 Blender。"""
    import json
    from types import SimpleNamespace as NS
    from unittest.mock import patch
    import build_lastshift_blend as blend
    art = ROOT / 'ArtSource/LastShiftYard'
    subprocess.run(['node', str(ROOT / 'docs/design/last-shift-yard/checks/export-layout.mjs'), '--write'], check=True)
    bpy = NS(data=NS(meshes=NS(new=lambda n: NS(from_pydata=lambda *a: None)), objects=NS(new=lambda n, m: NS())))
    with patch.object(blend, 'bpy', bpy), patch.object(blend, 'T', lambda *p: p):
        boxes = blend.build_collision(json.loads(LAYOUT.read_text(encoding='utf-8')), NS(objects=NS(link=lambda o: None)), art / 'export')
    was = json.loads((art / 'collision_boxes.json').read_text(encoding='utf-8'))
    old = {b['id']: b for v in was.values() if isinstance(v, list) for b in v}
    new = {b['id']: b for v in boxes.values() for b in v}
    log('碰撞盒', len(old), '→', len(new), '；少了', sorted(set(old) - set(new)), '；动了', sorted(k for k in set(old) & set(new) if old[k] != new[k]))
    (art / 'collision_boxes.json').write_text(json.dumps(boxes, ensure_ascii=False), encoding='utf-8')
    subprocess.run([sys.executable, '-X', 'utf8', str(ROOT / 'tools/build_lastshift_navigation.py')], check=True)


def step_scene(source, out, shaders):
    import json
    import numpy as np
    from lastshift_art import assemble, export, flicker, ground, signs
    D, Z = assemble.load(source)
    splat = np.fromfile(RAW / 'g_splat.rgba', 'u1').reshape(ground.H // 2, ground.W // 2, 4)
    R = assemble.build(source, LAYOUT, splat, log)
    flicker.check(R['items'], np.concatenate(list(R['ground'].values())), log)
    R['holes'] = export.cutouts(shaders.parent / 'Textures/Materials')
    log('要裁剪的旧贴图', sorted(R['holes']))
    w = export.meshes(out, R, log)
    recs = export.occlusion(out, R, RAW, log)
    recs += json.loads((out / 'ls_ground.json').read_text()) + json.loads((out / 'ls_outer.json').read_text()) + [json.loads((out / 'ls_detail.json').read_text())['rec']] + json.loads((out / 'ls_smoke.json').read_text())['recs']
    recs.append(export.texture(out, 'lastshift_signs', np.asarray(signs.build().convert('RGB'))[::-1], 'BC7', True, wrap='clamp', aniso=8))
    export.core(shaders)
    (out / 'ls_walk.bytes').write_bytes(R['walk'].astype('<f4').tobytes())
    export.write(out, w, recs, assemble.fingerprint(D, Z))
    log('scene 写完')


def step_entry(out):
    """仓库区剪票处的小包：检票桌、站牌、接驳车。细节层取自 step_detail 的中间产物。"""
    from lastshift_art import detail, entry
    for name in detail.LAYERS:
        if not (RAW / ('detail_%s.npy' % name)).is_file():
            one_detail(name)
    entry.build(out, RAW, log)
    log('entry 写完')


def step_curtain(out):
    """切图过场里的编组站小景。"""
    from lastshift_art import curtain, detail
    for name in detail.LAYERS:
        if not (RAW / ('detail_%s.npy' % name)).is_file():
            one_detail(name)
    curtain.build(out, RAW, log)
    log('curtain 写完')


def main():
    p = argparse.ArgumentParser()
    p.add_argument('steps', nargs='*', choices=['layout', 'detail', 'smoke', 'ground', 'inner', 'outer', 'scene', 'entry', 'curtain', []])
    p.add_argument('--source', help='基础几何目录，默认作者工程的 LastShiftRaidExport/source')
    a = p.parse_args()
    unity = find_unity_project()
    if unity is None:
        print(describe_missing())
        return 2
    source = Path(a.source) if a.source else Path(unity) / 'LastShiftRaidExport/source'
    out, shaders = Path(unity) / 'LastShiftRaidExport/art', Path(unity) / 'Assets/LastShiftYard/Shaders'
    if not (source / 'source.json').is_file() and not (source / 'scene.npz').is_file():
        print('缺基础几何：' + str(source) + '；先跑 Unity 的 BossRush.LastShiftBuilder.ExportSourceAndExit')
        return 2
    RAW.mkdir(parents=True, exist_ok=True)
    out.mkdir(parents=True, exist_ok=True)
    steps = a.steps or ['detail', 'smoke', 'ground', 'scene', 'entry', 'curtain']
    if 'layout' in steps:
        step_layout()
    if 'detail' in steps:
        step_detail(out)
    if 'smoke' in steps:
        step_smoke(out)
    if 'ground' in steps:                                                   # 站内、站外互不相干，两个进程一起画
        jobs = [subprocess.Popen([sys.executable, '-X', 'utf8', __file__, w, '--source', str(source)]) for w in ('inner', 'outer')]
        if any([j.wait() for j in jobs]):
            print('地坪生成失败')
            return 1
    for w in ('inner', 'outer'):
        if w in steps:
            step_ground(source, out, w)
    if 'scene' in steps:
        step_scene(source, out, shaders)
    if 'entry' in steps:
        step_entry(out.parent / 'art_entry')
    if 'curtain' in steps:
        step_curtain(out.parent / 'art_curtain')
    print('LASTSHIFT_ART_OK')
    return 0


if __name__ == '__main__':
    os.environ.setdefault('NUMBA_NUM_THREADS', '6')
    raise SystemExit(main())
