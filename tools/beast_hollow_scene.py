"""地底百兽厅 · 第 1 步（Blender）：搭景、逐块烘贴图、导出网格与布局。工具箱在 beast_hollow_kit.py，第 2 步是 beast_hollow_pack.py。

用法：D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/beast_hollow_scene.py -- --out <目录>
      [--only bay0,campM] [--size 2048] [--preview <png> --at x,z,宽度] [--no-bake]
布局与 Integration/BeastHollow/BeastHollowScenery.cs 共用一套数：三排三格，每格宽 20.5、排距 17，后墙在 z = 排 + 15.4。
"""

import argparse
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from beast_hollow_kit import *  # noqa: E402,F401,F403
import beast_hollow_kit as k_  # noqa: E402

HALF, SOUTH, NORTH = 31.0, -15.0, 63.0
COL, ROW, WALL = 20.5, 17.0, 15.4
ROCK_TONE = 0xBCA9A4


# ---------------- 地面 ----------------

def cave_floor(n):
    rock = n.tint(n.tex(TIDE + 'tex/rockTex.png', 5.5), srgb(0xD4C6BB))
    soil = n.tint(n.tex(SKYTEX + 'soil_handpainted_mat.png', 3.6, 0.5), srgb(0xDED3CA))
    c = n.mix(n.step(n.noise(0.22, 4), 0.42, 0.58), rock, soil)
    # 走道：过道与每排前面踩实的浅土。
    ax = n.math('ABSOLUTE', n.math('SUBTRACT', n.math('ABSOLUTE', n.x), COL / 2))
    lane = n.math('FLOORED_MODULO', n.math('ADD', n.z, 1.0), ROW)
    lane = n.math('ABSOLUTE', n.math('SUBTRACT', lane, 2.4))
    wob = n.math('MULTIPLY', n.math('SUBTRACT', n.noise(0.45, 3, 9), 0.5), 2.6)
    path = n.step(n.math('ADD', n.math('MINIMUM', ax, lane), wob), 2.1, 0.7)
    c = n.mix(n.math('MULTIPLY', path, 0.6), c, n.tint(n.tex(TIDE + 'tex/sandTex.png', 4.0, 0.9), srgb(0xC8AE94)))
    return n.mix(n.step(n.noise(1.9, 2, 3), 0.68, 0.76), c, n.tint(rock, srgb(0xE8DDD2)))


def bay_mask(n, cx, cz):
    dx = n.math('SUBTRACT', 8.9, n.math('ABSOLUTE', n.math('SUBTRACT', n.x, cx)))
    d = n.math('MINIMUM', dx, n.math('SUBTRACT', n.z, cz + 3.3))
    d = n.math('ADD', d, n.math('MULTIPLY', n.math('SUBTRACT', n.noise(0.7, 4, cx + cz), 0.5), 2.4))
    return n.step(d, 0.0, 0.55)


def bay_ground(n, i, cx):
    soil = n.tex(SKYTEX + 'soil_handpainted_mat.png', 3.0)
    if i == 0:
        g = n.tint(n.tex(SKYTEX + 'grass_handpainted_vanilla.png', 4.5), srgb(0xB9C79C))
        return n.mix(n.step(n.noise(0.55, 3, 5), 0.56, 0.64), g, soil)
    if i == 1:
        c = n.tex(TIDE + 'tex/concrete.png', 5.0)
        stripe = n.step(n.math('ABSOLUTE', n.math('SUBTRACT', n.math('ABSOLUTE', n.math('SUBTRACT', n.x, cx)), 7.6)), 0.16, 0.1)
        c = n.mix(n.math('MULTIPLY', stripe, n.step(n.noise(1.6, 2, 2), 0.36, 0.5)), c, srgb(0xD9A63C))
        return n.mix(n.step(n.noise(0.4, 3, 8), 0.6, 0.72), c, n.tint(c, srgb(0xA8A39B)))
    if i == 2:
        c = n.mix(0.8, srgb(0x968C82), n.tex(LAST + 'tex/grit.png', 2.2), 'OVERLAY')
        return n.mix(n.step(n.noise(0.5, 3, 4), 0.52, 0.66), c, n.tint(c, srgb(0xB49A82)))
    if i == 3:
        furrow = n.step(n.math('SINE', n.math('MULTIPLY', n.x, 5.2)), -0.3, 0.6)
        c = n.mix(furrow, n.tint(soil, srgb(0xC0AA98)), soil)
        return n.mix(n.step(n.noise(0.8, 4, 6), 0.5, 0.6), c, srgb(0xC8A85C))
    if i == 4:
        pool = n.noise(0.3, 2, 14)
        c = n.mix(n.step(pool, 0.5, 0.54), n.tint(n.tex(TIDE + 'tex/mudTex.png', 4.0), srgb(0xEDE3D1)), srgb(0x8E9C86))
        return n.mix(n.step(pool, 0.535, 0.6), c, srgb(0x3F7F86))
    if i == 5:
        stain = n.math('MULTIPLY', n.step(n.noise(0.5, 4, 7), 0.5, 0.75), 0.55)
        return n.mix(stain, n.tex(TIDE + 'tex/tileWhite.png', 4.8), srgb(0x7F9A8C))
    if i == 6:
        c = n.mix(n.noise(0.35, 4, 3), srgb(0xC3D6E2), srgb(0xF0F5F7))
        return n.mix(n.step(n.noise(0.6, 3, 11), 0.62, 0.7), c, srgb(0x9CC3D6))
    if i == 7:
        c = n.tint(n.tex(TIDE + 'tex/rockTex.png', 4.5), srgb(0xB3A3D4))
        vein = n.math('MULTIPLY', n.cracks(0.42, 0.05), n.step(n.noise(0.4, 2, 5), 0.4, 0.55))
        return n.mix(vein, c, srgb(0xC9A6FF))
    c = n.tint(n.tex(SKYTEX + 'stone_handpainted_vanilla.png', 4.2), srgb(0xF2EADC))
    return n.mix(n.step(n.noise(0.45, 3, 2), 0.55, 0.64), c, n.tint(n.tex(SKYTEX + 'grass_handpainted_vanilla.png', 4.0), srgb(0xC6D2A6)))


def floor(chunk, x0, x1, z0, z1, bay_id=None, extra=None):
    n = Nodes('Floor_' + chunk)
    c = cave_floor(n)
    if bay_id is not None:
        cx, cz = center(bay_id)
        c = n.mix(bay_mask(n, cx, cz), c, bay_ground(n, bay_id, cx))
    if extra:
        c = extra(n, c)
    finish(n.mat, c)
    grid(chunk, n.mat, x0, x1, z0, z1, 0.8, lambda x, z: (noise.noise(Vector((x * 0.35, z * 0.35, 1.0))) - 0.35) * 0.07)


def grid(chunk, mat, x0, x1, z0, z1, cell, height):
    nx, nz = max(2, round((x1 - x0) / cell)), max(2, round((z1 - z0) / cell))
    v = []
    for j in range(nz + 1):
        for i in range(nx + 1):
            x, z = x0 + (x1 - x0) * i / nx, z0 + (z1 - z0) * j / nz
            v.append((x, z, height(x, z)))
    f = [(j * (nx + 1) + i, j * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i + 1, (j + 1) * (nx + 1) + i) for j in range(nz) for i in range(nx)]
    me = bpy.data.meshes.new('grid')
    me.from_pydata(v, [], f)
    me.uv_layers.new(name='UVMap')
    me.materials.append(mat)
    add(chunk, me)


# ---------------- 常用组合 ----------------

def big_rock():
    return toned(tripo('cave_rock', 620), ROCK_TONE, 'cave')


def small_rock():
    return toned(tripo('rock_b'), ROCK_TONE, 'cave')


def wall_line(chunk, x0, z0, x1, z1, height, step=2.6, solid=True, rock=None):
    n = max(1, round(math.hypot(x1 - x0, z1 - z0) / step))
    for i in range(n + 1):
        x, z = x0 + (x1 - x0) * i / n, z0 + (z1 - z0) * i / n
        put(chunk, rock or big_rock(), x + rng.uniform(-0.2, 0.2), z + rng.uniform(-0.15, 0.25), rng.uniform(0, 360),
            h=height * rng.uniform(0.82, 1.18), solid=solid, shrink=0.72)
        if rng.random() < 0.55:
            put(chunk, small_rock(), x + rng.uniform(-1.2, 1.2), z - rng.uniform(1.2, 1.7), rng.uniform(0, 360), h=rng.uniform(0.35, 0.7), solid=False)


def wall(c, x, z, gap=None, height=2.1, rock=None):
    """一格的后墙；gap 是给实景留的口（相对格心）。"""
    z += WALL + 0.3
    for a, b in ((x - 9.3, x + gap[0]), (x + gap[1], x + 9.3)) if gap else ((x - 9.3, x + 9.3),):
        if b - a > 0.8:
            wall_line(c, a, z, b, z, height, rock=rock)


def greens(c, x, z, spread, count):
    for _ in range(count):
        kind = rng.choice(('fern_clump', 'bush_a', 'cliff_shrub_cap'))
        put(c, toned(tripo(kind), 0xC4D0BC, 'dim'), x + rng.uniform(-spread, spread), z + rng.uniform(-0.4, 0.4), rng.uniform(0, 360), w=rng.uniform(0.8, 1.5), solid=False)


def shrooms(c, x, z, h, yaw=0.0, light=True):
    put(c, tripo('mushroom_cluster'), x, z, yaw, h=h, solid=h > 1.0)
    if light:
        lamp(x, z - 0.6, 1.3, 7, 0xFF9C7A, 0.8)


def crystals(c, x, z, h, yaw=0.0, kind='crystal_cluster', violet=False):
    put(c, hue(tripo(kind), 0.72, 1.35, 1.0, 'violet') if violet else tripo(kind), x, z, yaw, h=h, glow=True)
    lamp(x, z - 0.5, h * 0.6 + 0.6, 8, 0xB48CFF if violet else 0x7CD8F0, 0.9)


def post(c, x, z):
    put(c, tripo('brass_lamp_post'), x, z, 0, h=2.5, shrink=0.6)
    lamp(x, z - 0.3, 2.6, 13, 0xFFC27A, 1.25)


def plank(tex='planks.png', metres=1.6, rgb=0xE0CDB8):
    m = bpy.data.materials.get('W_%s_%x' % (tex, rgb))
    if m is None:
        n = Nodes('W_%s_%x' % (tex, rgb))
        finish(n.mat, n.tint(n.tex(TIDE + 'tex/' + tex, metres), srgb(rgb)))
        m = n.mat
    return m


def board():
    return plank('woodOld.png', 1.2, 0xC9B29A)


def fence(c, cx, z):
    """木桩加麻绳，中间留口进去看。"""
    for a, b in ((cx - 8.4, cx - 1.7), (cx + 1.7, cx + 8.4)):
        pts = []
        for i in range(5):
            x = a + (b - a) * i / 4
            box(c, plank(), x, z, 0, 0.16, 0.92, 0.16, rng.uniform(-9, 9), rng.uniform(-4, 4), rng.uniform(-4, 4))
            pts.append((x, z, 0.78))
            if i < 4:
                pts.append((x + (b - a) / 8, z - 0.02, 0.52))
        tube(c, flat('rope', 0xC9AC78), pts, 0.04, 5)


def plaque(c, x, z, w, depth=0.36):
    """斜面木牌，字由游戏里写。"""
    box(c, plank(), x, z + 0.06, 0, 0.09, 0.34, 0.09)
    box(c, board(), x, z, 0.34, w, 0.06, depth, 0, 34)


# ---------------- 九格 ----------------

def center(i):
    return (i % 3 - 1) * COL, i // 3 * ROW


def bay(i):
    c = 'bay%d' % i
    x, z = center(i)
    floor(c, x - COL / 2, x + COL / 2, z + 0.5, z + 0.5 + ROW, i)
    spots = [(-5.6, 12.3), (5.6, 12.3)] + [(-5.4 + 3.6 * k, 8.3) for k in range(4)] + [(-3.6 + 3.6 * k, 5.6) for k in range(3)]
    for a, b in spots:
        plaque(c, x + a, z + b - 1.35, 1.7)
    plaque(c, x, z + 10.3, 2.4, 0.44)
    box(c, board(), x, z + 2.3, 0.62, 5.2, 0.09, 0.95, 0, 38)
    for s in (-2.2, 2.2):
        box(c, plank(), x + s, z + 2.45, 0, 0.16, 0.8, 0.16)
    fence(c, x, z + 3.35)
    post(c, x - 8.9, z + 3.1)
    post(c, x + 8.9, z + 3.1)
    DRESS[i](c, x, z)


def props(prefix, near=None):
    return glb(TIDE + ('tidegate_scatter.glb' if near else 'tidegate_props.glb'), prefix, near)


def ground_zero(c, x, z):
    wall(c, x, z, (-1.0, 6.4))
    put(c, props('PROP_car_pickup'), x + 2.7, z + 15.5, 96, w=5.2)
    put(c, toned(tripo('tree_olive'), 0xD6DCC8, 'dim'), x - 7.9, z + 13.4, 20, h=3.2, shrink=0.3)
    put(c, props('sandbags'), x + 7.6, z + 10.2, 78, w=2.4)
    put(c, props('barrelRust', 1.2), x + 7.7, z + 13.5, h=0.95)
    put(c, props('tire', 1.2), x + 6.9, z + 14.1, w=0.9, solid=False)
    greens(c, x - 7.9, z + 9.5, 0.6, 4)
    greens(c, x + 8.0, z + 6.4, 0.5, 3)
    greens(c, x, z + 14.0, 7.0, 5)


def warehouse(c, x, z):
    wall(c, x, z, (-6.8, 6.8))
    put(c, props('PROP_container_-66'), x - 3.6, z + 15.9, 0, w=6.1)
    put(c, props('PROP_container_-80'), x + 3.6, z + 16.0, 2, w=6.1)
    put(c, props('crateStack'), x - 7.9, z + 12.2, 12, h=1.9)
    put(c, tripo('crate_barrel'), x + 7.9, z + 12.4, -14, h=1.6)
    put(c, tripo('cover_crates'), x + 8.0, z + 8.2, 88, h=1.1)
    put(c, props('drumBlue', 1.2), x - 8.1, z + 9.6, h=0.95)
    put(c, props('barrel__', 1.2), x - 7.4, z + 8.8, h=0.95)


def last_shift(c, x, z):
    wall(c, x, z, (-7.6, 7.6))
    for k in range(19):
        box(c, plank('woodOld.png', 1.2, 0xA08870), x - 9 + k, z + 15.7, 0, 0.34, 0.13, 2.5, rng.uniform(-2, 2))
    for s in (-0.72, 0.72):
        box(c, flat('rail', 0x9A887A), x, z + 15.7 + s, 0.13, 19.5, 0.13, 0.12)
    put(c, glb(LAST + 'lastshift_landmark.glb', 'Boiler, chassis', budget=4200), x - 1.6, z + 15.3, 0, w=6.8, y=0.2)
    put(c, props('pallet', 2.0), x + 7.8, z + 12.6, 8, w=1.3, solid=False)
    put(c, props('cableSpool', 1.5), x + 7.9, z + 9.2, h=1.1)
    coal = toned(tripo('rock_b'), 0x5A5250, 'coal')
    put(c, coal, x - 7.7, z + 12.8, 30, w=2.2)
    put(c, coal, x - 8.2, z + 11.4, 130, w=1.3, solid=False)


def farm(c, x, z):
    wall(c, x, z, (-3.2, 2.8))
    put(c, tripo('farm_barn', 2600), x - 0.2, z + 15.4, 0, w=4.8)
    put(c, tripo('farm_cart'), x + 7.6, z + 12.7, 25, w=2.9)
    put(c, kit('windmill_planter'), x - 7.8, z + 11.8, 80, w=2.0)
    put(c, kit('produce_stall'), x + 8.0, z + 8.4, -90, w=2.2)
    put(c, kit('compost_planter'), x - 7.9, z + 8.2, 90, w=2.2)
    greens(c, x + 5.5, z + 14.2, 1.2, 3)


def tidegate(c, x, z):
    wall(c, x, z, (-2.6, 4.2))
    put(c, props('PROP_rowboat_-22'), x + 0.8, z + 15.4, 70, w=4.6)
    put(c, props('PROP_rowboat_22'), x - 8.0, z + 11.0, 78, w=3.6)
    put(c, tripo('coral_clump'), x + 7.8, z + 13.4, 15, h=1.5)
    put(c, hue(tripo('coral_clump'), 0.62, 0.8, 1.0, 'pink'), x + 8.3, z + 11.6, 110, h=1.0, solid=False)
    put(c, props('netPile', 2.0), x + 7.9, z + 8.2, 40, w=1.7, solid=False)
    put(c, props('floatPile', 1.6), x + 7.2, z + 9.4, w=1.0, solid=False)
    for k in range(5):
        drum(c, plank('woodOld.png', 1.2, 0xB09A84), x - 8.4 + k * 0.62, z + 14.6 - (k % 2) * 0.5, 0, 0.19, 1.7 - 0.22 * k, 8)


def jlab(c, x, z):
    wall(c, x, z, (-7.4, 7.4))
    metal, dark, gel, screen = flat('lab', 0xC9D3D2), flat('labdark', 0x53616A), flat('glow_gel', 0x74E0B4), flat('glow_screen', 0x9BE4F2)
    for s in (-6.0, -3.6, 3.6, 6.0):
        drum(c, metal, x + s, z + 15.5, 0, 0.95, 0.42, 16)
        drum(c, gel, x + s, z + 15.5, 0.42, 0.72, 1.75, 16)
        drum(c, metal, x + s, z + 15.5, 2.17, 0.95, 0.3, 16, 0.7)
        solids.append([round(x + s, 2), round(z + 15.5, 2), 1.7, 2.4, 1.7, 0])
        lamp(x + s, z + 14.3, 1.6, 6, 0x7CF0BE, 0.8)
    for s in (-1.3, 0.0, 1.3):
        box(c, dark, x + s, z + 15.6, 0, 1.22, 1.9, 0.9, solid=True)
        box(c, screen, x + s, z + 15.13, 1.05, 0.9, 0.5, 0.06, 0, -18)
    put(c, props('gasCylinder', 1.2), x + 8.1, z + 12.2, h=1.3)
    put(c, props('drumBlue', 1.2), x + 7.4, z + 12.8, h=0.95)
    box(c, metal, x - 8.0, z + 10.4, 0.78, 1.1, 0.08, 3.0, 2, solid=True)
    for j in (-1.3, 1.3):
        box(c, dark, x - 8.0, z + 10.4 + j, 0, 0.9, 0.78, 0.1, 2)
    for k in range(6):
        drum(c, gel if k % 2 else screen, x - 8.2 + rng.uniform(0, 0.5), z + 9.3 + k * 0.42, 0.86, 0.1, 0.26, 8)


def test_area(c, x, z):
    wall(c, x, z, (-3.2, 3.8), rock=snowy(big_rock()))
    put(c, snowy(props('PROP_car_truck')), x + 0.3, z + 15.8, 4, w=6.2)
    crystals(c, x - 7.8, z + 13.0, 1.9, 20)
    crystals(c, x + 7.9, z + 12.6, 1.5, 70, 'glow_crystal')
    put(c, snowy(tripo('tree_green')), x + 8.1, z + 14.6, 0, h=3.0, shrink=0.3)
    put(c, snowy(props('sandbags')), x - 7.9, z + 9.4, 82, w=2.4)
    put(c, snowy(tripo('rock_b')), x + 8.1, z + 8.6, 50, w=1.8)


def storm(c, x, z):
    wall(c, x, z, (-1.8, 1.8))
    put(c, hue(tripo('wind_pillar'), 0.6, 0.6, 0.85, 'storm'), x, z + 15.6, 0, h=3.6)
    for a, b, h, yaw in ((-7.9, 13.2, 2.3, 10), (7.8, 13.6, 2.0, 80), (8.2, 10.0, 1.3, 140), (-8.2, 9.0, 1.2, 200), (-2.9, 15.0, 1.5, 60), (3.0, 15.0, 1.3, 20)):
        crystals(c, x + a, z + b, h, yaw, 'crystal_cluster' if h > 1.4 else 'glow_crystal', True)
    put(c, toned(tripo('ruined_column'), 0xA89EC0, 'storm'), x + 5.2, z + 15.0, 0, h=2.2)


def sky(c, x, z):
    wall(c, x, z + 1.4, None, 1.8)
    for s in (-8.2, 8.2):
        put(c, tripo('pavilion_pillar'), x + s, z + 14.2, 0, h=2.6)
    put(c, tripo('astrolabe', 2600), x - 4.4, z + 15.2, 0, h=2.7)
    put(c, tripo('bell_arch', 3000), x + 4.2, z + 15.3, 90, h=3.1)
    put(c, tripo('planter'), x, z + 14.8, 90, w=1.8)
    put(c, tripo('tree_blossom'), x + 8.2, z + 11.4, 0, h=2.6, shrink=0.3)
    put(c, tripo('banner_pole'), x - 8.2, z + 10.6, 0, h=2.6, shrink=0.4)
    for _ in range(16):
        ball(c, flat('cloud', 0xEFEAE2), x + rng.choice((-1, 1)) * rng.uniform(6.8, 9.2), z + rng.uniform(4.4, 14.5), rng.uniform(0.3, 0.6))


DRESS = [ground_zero, warehouse, last_shift, farm, tidegate, jlab, test_area, storm, sky]


# ---------------- 巨鸭化石、营地、水潭 ----------------

def fossil(c, x, z):
    """半埋在地里的大鸭子骨架，头朝画面右边。"""
    bone = flat('bone', 0xE2D6BC)
    spine = [(x - 6 + 0.75 * k, z + 1.1 * math.sin(k * 0.33 - 0.5), 0.35 + 0.35 * math.sin(k / 14 * math.pi)) for k in range(15)]
    tube(c, bone, spine, [0.1 + 0.17 * math.sin((k + 1) / 16 * math.pi) for k in range(15)], 7)
    for k in range(2, 12):
        sx, sz, sy = spine[k]
        r = 1.7 * math.sin((k - 1) / 11 * math.pi) + 0.35
        for side in (-1, 1):
            pts = []
            for j in range(8):
                t = 3.0 * j / 7
                pts.append((sx + 0.12 * t, sz + side * r * math.sin(t * 0.62), sy + 0.41 * math.sin(t * 0.62) * r - 0.056 * t * t))
            tube(c, bone, pts, [0.11, 0.11, 0.1, 0.1, 0.09, 0.08, 0.06, 0.03], 6)
    hx, hz, hy = spine[-1]
    tube(c, bone, [(hx, hz, hy), (hx + 0.5, hz + 0.3, hy + 0.1), (hx + 1.1, hz + 0.55, hy + 0.12), (hx + 1.8, hz + 0.8, hy)], [0.3, 0.78, 0.7, 0.34], 10)
    v = []
    for (a, b, e), w, t in zip(((1.7, 0.78, 0.0), (2.4, 1.05, -0.12), (3.2, 1.35, -0.2)), (0.42, 0.62, 0.5), (0.22, 0.16, 0.06)):
        for s, up in ((-1, 0), (1, 0), (0.6, t), (-0.6, t)):
            v.append((hx + a - 0.35 * w * s, hz + b + 0.94 * w * s, hy + e + up))
    f = [(i * 4 + a, i * 4 + (a + 1) % 4, i * 4 + 4 + (a + 1) % 4, i * 4 + 4 + a) for i in range(2) for a in range(4)] + [(0, 1, 2, 3), (8, 9, 10, 11)]
    add(c, mesh_of('bill', v, f, flat('beak', 0xD2A35E)))
    for s in (-1, 1):
        drum(c, flat('socket', 0x3A2E2A), hx + 0.95 - 0.3 * s, hz + 0.5 + 0.42 * s, hy + 0.55, 0.17, 0.14, 10)
    for k in range(26):
        a = k / 26 * 2 * math.pi
        put(c, small_rock(), x + math.cos(a) * 8.6, z + 0.4 + math.sin(a) * 3.6, rng.uniform(0, 360), w=rng.uniform(0.5, 1.1), solid=False)
    solids.append([x, z, 10.5, 0.9, 1.0, 0])
    lamp(x + 2, z - 1.5, 2.6, 13, 0xFFD39A, 0.8)


def third(side):
    """营地与最里面都按 x 分三块。"""
    x0 = {'L': -HALF, 'M': -10.5, 'R': 10.5}[side]
    return x0, x0 + (21.0 if side == 'M' else 20.5)


def camp(side):
    c = 'camp' + side
    x0, x1 = third(side)
    floor(c, x0, x1, SOUTH, 0.5)
    if side == 'L':
        fossil(c, -20.6, -6.4)
        shrooms(c, -29.2, -2.6, 1.5, 30)
        put(c, kit('supply_handcart'), -11.8, -11.6, 30, w=2.0)
        greens(c, -27, -13.6, 3, 4)
    elif side == 'M':
        put(c, kit('camp_tent'), -6.6, -9.2, -12, w=4.4, shrink=0.7)
        put(c, kit('tool_workbench'), 5.4, -5.4, -8, w=2.8)
        put(c, kit('picnic_table'), 6.8, -10.2, 14, w=2.8)
        put(c, kit('tea_stove'), -2.8, -11.4, 0, w=1.8)
        put(c, kit('wayfinding_sign'), 2.9, -1.4, 0, h=2.2, shrink=0.4)
        put(c, tripo('crate_barrel'), 9.1, -6.6, -20, h=1.5)
        put(c, kit('laundry_rack'), -9.0, -4.0, 70, w=2.6, shrink=0.7)
        post(c, 3.4, -8.0)
        post(c, -3.8, -5.4)
        paper = flat('paper', 0xEDE3CB)
        for k in range(12):
            box(c, paper, 3.4 + (k % 6) * 0.62 + rng.uniform(-0.1, 0.1), -7.9 + k // 6 * 0.8 + rng.uniform(-0.15, 0.15), 0.03, 0.34, 0.015, 0.46, rng.uniform(0, 180))
        box(c, board(), 9.0, -3.0, 0.5, 2.8, 1.5, 0.12, 16, -14, solid=True)
        box(c, flat('chalkboard', 0x3F5A4C), 8.98, -3.07, 0.6, 2.56, 1.3, 0.1, 16, -14)
        for k, (a, b) in enumerate(((-0.7, 0.3), (-0.2, 0.1), (0.3, 0.35), (0.7, 0.05), (0.1, -0.2), (-0.6, -0.25))):
            box(c, paper, 9.0 + a, -3.16 + a * 0.28 - b * 0.2, 1.25 + b, 0.3, 0.05, 0.04, 16, -14, k * 31)
    else:
        put(c, tripo('root_rock', 1200), 27.2, -4.0, 0, h=2.6)
        put(c, tripo('ruined_column'), 20.5, -4.2, 20, h=2.4)
        put(c, tripo('rune_stone'), 23.6, -10.4, -10, h=2.0)
        put(c, tripo('duck_statue', 1800), 16.4, -4.6, 0, h=2.6)
        put(c, kit('firewood_rack'), 13.0, -11.8, 0, w=2.6)
        crystals(c, 28.4, -11.0, 1.8, 40)
        shrooms(c, 18.6, -12.6, 1.2, 70)
        greens(c, 24, -13.4, 3, 4)


def pool(n, base):
    dx, dz = n.math('DIVIDE', n.x, 8.4), n.math('DIVIDE', n.math('SUBTRACT', n.z, 57.2), 4.7)
    d = n.math('ADD', n.math('MULTIPLY', dx, dx), n.math('MULTIPLY', dz, dz))
    d = n.math('ADD', d, n.math('MULTIPLY', n.math('SUBTRACT', n.noise(0.6, 3, 1), 0.5), 0.5))
    shore = n.mix(n.step(d, 1.15, 0.95), base, srgb(0xB9B199))
    return n.mix(n.step(d, 1.0, 0.94), shore, n.mix(n.step(d, 0.95, 0.3), srgb(0x5FA6A8), srgb(0x24565F)))


def deep(side):
    c = 'deep' + side
    x0, x1 = third(side)
    floor(c, x0, x1, 51.5, NORTH, None, pool if side == 'M' else None)
    if side == 'M':
        put(c, tripo('waterfall', 2600), 0, 62.4, -90, h=4.2, glow=True)
        put(c, tripo('stone_platform', 1600), 0, 56.6, 0, w=4.2, solid=False)
        for s in (-1, 1):
            crystals(c, s * 7.6, 60.6, 2.4, 30 * s)
            put(c, tripo('rune_stone'), s * 4.6, 60.9, 8 * s, h=2.1)
            shrooms(c, s * 9.0, 57.4, 1.3, 50 * s)
            greens(c, s * 8.6, 54.8, 1.0, 3)
        for k, (a, b) in enumerate(((0.3, 52.9), (-0.5, 53.8), (0.4, 54.5))):
            put(c, tripo('rock_b'), a, b, 60 * k, w=1.1, solid=False, y=-0.18)
    else:
        s = -1 if side == 'L' else 1
        crystals(c, s * 27.5, 59.6, 2.6, 15)
        shrooms(c, s * 20.5, 60.2, 1.8, 20)
        shrooms(c, s * 23.4, 61.0, 1.1, 80, False)
        put(c, tripo('ruined_column'), s * 15.4, 59.6, 40, h=2.5)
        put(c, big_rock(), s * 25.0, 55.0, 70, h=1.7)
        plaque(c, s * 14.0, 54.9, 1.7)
        greens(c, s * 18, 61.0, 4, 5)


def rim(side):
    """四周的岩体：一圈岩壁加后面的实心岩顶，往外渐黑。"""
    c, far = 'rim' + side, 26.0
    n = Nodes('Rim_' + side)
    dx = n.math('SUBTRACT', n.math('ABSOLUTE', n.x), HALF + 1.0)
    dz = n.math('MAXIMUM', n.math('SUBTRACT', n.z, NORTH + 1.0), n.math('SUBTRACT', SOUTH - 1.0, n.z))
    top = n.tint(n.tex(SKYTEX + 'geologydeep_handpainted_mat.png', 6.0), srgb(0x9A8C8A))
    finish(n.mat, n.mix(n.step(n.math('MAXIMUM', dx, dz), 1.0, 13.0), top, srgb(0x0B0A0D)))
    x0, x1, z0, z1, h = {'N': (-HALF - far, HALF + far, NORTH, NORTH + far, 4.2), 'S': (-HALF - far, HALF + far, SOUTH - far, SOUTH, 1.0),
                         'W': (-HALF - far, -HALF, SOUTH, NORTH, 3.4), 'E': (HALF, HALF + far, SOUTH, NORTH, 3.4)}[side]

    def height(x, z):
        away = max(abs(x) - HALF, z - NORTH, SOUTH - z)
        return h * min(1.0, max(0.0, away) / 1.8) + (noise.noise(Vector((x * 0.21, z * 0.21, 4.0))) * 1.1 if away > 1 else 0)
    grid(c, n.mat, x0, x1, z0, z1, 2.6, height)
    if side in 'NS':
        z = NORTH + 0.9 if side == 'N' else SOUTH - 1.1
        wall_line(c, -HALF - 1, z, HALF + 1, z, 3.6 if side == 'N' else 1.15, 3.0 if side == 'N' else 2.2, False)
    else:
        x = (HALF + 1.2) * (1 if side == 'E' else -1)
        wall_line(c, x, SOUTH + 1, x, NORTH - 1, 2.9, 2.9, False)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--out', required=True)
    ap.add_argument('--only', default=None)
    ap.add_argument('--size', type=int, default=2048)
    ap.add_argument('--preview', default=None)
    ap.add_argument('--at', default='0,24,90')
    ap.add_argument('--no-bake', action='store_true')
    args = ap.parse_args(sys.argv[sys.argv.index('--') + 1:])
    os.makedirs(args.out, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device, sc.cycles.use_denoising = 'CPU', False
    sc.world = bpy.data.worlds.new('w')
    plan = [('bay%d' % i, bay, i) for i in range(9)] + [('camp' + s, camp, s) for s in 'LMR'] + [('deep' + s, deep, s) for s in 'LMR'] + [('rim' + s, rim, s) for s in 'NSWE']
    only = set(args.only.split(',')) if args.only else None
    for name, build, a in plan:
        rng.seed('hollow-' + name)
        if only is None or name in only:
            build(a)
            print('HOLLOW_PLACED', name, len(chunks.get(name, [])), flush=True)
    for objs in k_.glb_cache.values():
        for o in objs:
            bpy.data.objects.remove(o)
    joined = [join(name, objs) for name, objs in chunks.items()]
    if args.preview:
        preview(args.preview, *(float(v) for v in args.at.split(',')))
    if not args.no_bake:
        for o in joined:
            if only and o.name not in only:
                continue
            bake(o, args.size // 2 if o.name.startswith('rim') or o.name == 'glow' else args.size, args.out)
            export(o, args.out)
    if only is None:
        with open(args.out + '/layout.json', 'w') as f:
            json.dump({'solids': solids, 'lamps': lamps}, f, separators=(',', ':'))
    print('HOLLOW_SCENE_PASS', len(joined), 'tris', sum(len(o.data.polygons) for o in joined), 'solids', len(solids), 'lamps', len(lamps))


main()
