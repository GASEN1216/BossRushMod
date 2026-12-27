# -*- coding: utf-8 -*-
"""潮闸镇的合形碰撞：看得见的硬实物按它自己的样子挡人，看不见东西的地方不挡。

  python -X utf8 tools/build_tidegate_solids.py <场景包或 .pkl 缓存> [--baseline 原走格.npz] [--map 图.png]

原型的碰撞是一米一格的方盒：罐子、沉船是台阶状的，水厂院墙只有碰撞没有模型，消波块、桩子、桥墩又只有模型没有碰撞。
这里把它们换成一份数据 ArtSource/Tidegate/fit_colliders.json，三处读同一份：
  出包      作者工程 TidegateSolids.cs 照着建 COL_Wall_Fit_* / COL_Prop_Fit_*，并跳过 drop 里的旧方盒；
  走格核对  tools/audit_tidegate_clearance.py（本脚本借它的走格）；
  导航面    tools/build_tidegate_navigation.py（只看会挡住人的）。

两种来源：
  plan   人定的件（院墙、灯塔底屋、码头、踏步、闸阀、潮位站门口的石阶）。尺寸写在下面，作者工程照 plan 建模型，碰撞也从这里出。
  fit    从看得见的网格算：先按新碰撞把全图走一遍，走得到的地方身体会插进去的那些件，拆成连着的小块，
         每块取人身高度那一段的凸包（涨潮时人浮在水面上，那一段也算）；凸包要是占掉了本来站得住人的地方（船舱、桥面、斜撑底下），就对半再切。

另外写出两样给导航用：
  ramps    踏步和石阶的斜面 [x0, x1, z0, z1, 顺着哪个轴, 低头坐标, 低头高, 高头坐标, 高头高]；
  noStand  导航面以为能走、人却站不住或挤不过去的地方，一片一个多边形。

坐标一律 Unity 口径（x、高、z），米。每件碰撞是一个凸多面体的顶点表。
"""
import argparse
import json
import math
import pickle
import re
import sys
import time
from collections import Counter
from pathlib import Path

import numpy as np
from scipy import ndimage
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import ConvexHull
from scipy.spatial.transform import Rotation

sys.path.insert(0, str(Path(__file__).resolve().parent))
import audit_tidegate_clearance as audit  # noqa: E402

ROOT = audit.ROOT
OUT = ROOT / 'ArtSource/Tidegate/fit_colliders.json'

# ---------------- 人定的件 ----------------
YARD = dict(x0=-33.0, z0=43.0, x1=21.0, z1=67.0,      # 院墙内侧面，就是旧方盒的内侧面，院里能走的地方一寸不多一寸不少
            thick=.38, foot=.55, coping=3.33, top=3.45, pier=.55, pierTop=3.86,
            south=(2.0, 8.0), west=(54.0, 60.0), east=(50.0, 54.0), leaf=2.7)
LIGHT = dict(room=4.9, x=80.0, z=-57.0, inner=2.90, outer=3.20, floor=1.60, low=2.50, top=4.30, door=1.0, lintel=3.75,
             post=.24, leafIn=.98,
             generator=(82.32, -56.80, .60, 1.40, .98), bench=(79.85, -59.44, 1.50, .56, .84), lockers=(79.10, -54.62, 1.30, .46, 1.36))
QUAY = dict(top=.75, bottom=-1.20, runs=[(-90.0, -55.0), (-51.0, -42.0), (-37.0, -28.0)], front=-40.05, back=-38.50,
            east=dict(x0=-29.50, x1=-27.95, z0=-40.05, z1=-26.0),
            flights=[-77.67, -60.85], half=1.10, cheek=.25, steps=8, tread=.25, head=-39.0)
KERBS = [dict(x0=36.0, x1=56.0, z0=-16.45, z1=-16.0, gap=(36.25, 41.85)), dict(x0=68.0, x1=90.0, z0=-16.45, z1=-16.0, gap=(68.25, 73.85)),   # 海堤两边的路缘：栏杆开口的地方断开，人不用迈
         dict(x0=36.0, x1=56.0, z0=-24.0, z1=-23.55, gap=(36.25, 39.85)), dict(x0=68.0, x1=90.0, z0=-24.0, z1=-23.55, gap=(68.25, 71.85))]
KERB = dict(low=1.55, top=1.85)
# 潮位站西门外的石阶：平台和屋里地面一样高，十一级下到滩上，最底下一级和滩面差不多平，两道斜挡墙（lid 是盖石厚），南侧多垫一级。
# 主角一步只迈得上 0.25 米，每级 0.218；原件是块悬空的薄板，迎面走来迈不上去
# 海堤西北那处栏杆口：堤面比滩头高 0.4 米，主角一步只迈 0.25，补三级矮石阶
MOUTH = dict(x=(36.25, 41.85), z=-16.0, top=1.60, rise=.20, tread=.35, steps=3, bottom=.55)
# 平摆在坡上的散件（贝壳、轮胎、虾笼……）原来一头悬空一头埋土，照脚下的坡摆；数字是占地半径
SETTLE = dict(shells=.45, starfish=.18, tire=.42, lobsterTrap=1.0, pallet=.75, debris=.8)
# 原来悬在水面上、探出台沿的三件，挪回旁边的台面上，写法同 settle：[x, y, z, 法线]。netPile 由 TidegateDockGear 照着摆，另外两件是 BuildScatter
MOVED = dict(cableSpool={'1': [39.75, .738, 45.354, .0728, .9973, 0.]}, barrelRust={'1': [26.5, .8, 59.407, 0., 1., 0.]}, netPile={'3': [33.352, 1.333, -22.30, -.0995, .995, 0.]})
# 接岸处：板底下的地形挖空了、板子又只有一张面，从边上能一眼看穿到天。北桥东头砌一座桥台（顶面藏在桥板里，比桥面低 drop），
# 板子两侧各压一道边，朝水那头封一道横墙。都是一根根方料：顶面中线的两头、宽、厚。solid 的蹭得到，配碰撞；其余的外沿和板边齐平，只高出板面两厘米，挡人的还是原来那张板
LANDING = dict(abutment=dict(x=(37.9, 42.1), z=(50.06, 53.94), bottom=-2.0, drop=.30), beams=[
    {'name': n, 'from': a, 'to': b, 'wide': wide, 'deep': deep, 'wood': wood, 'solid': solid} for n, a, b, wide, deep, wood, solid in (
        ('JettyKerb_W0', (68.0, 1.630, -56.0), (68.0, 1.630, -58.9), .20, .70, False, True), ('JettyKerb_W1', (68.0, 1.630, -58.9), (68.0, 1.090, -60.0), .196, .70, False, True),
        ('JettyKerb_E0', (72.0, 1.630, -56.0), (72.0, 1.630, -59.0), .20, .70, False, True), ('JettyKerb_E1', (72.0, 1.630, -59.0), (72.0, 1.330, -60.0), .196, .70, False, True),
        ('JettyEnd', (68.1, 1.0, -59.93), (71.9, 1.0, -59.93), .12, .75, False, False),
        ('PierSide_W', (-54.93, .770, -38.0), (-54.93, 1.020, -40.0), .16, .34, True, False), ('PierSide_E', (-51.07, .770, -38.0), (-51.07, 1.020, -40.0), .16, .34, True, False),
        ('PierEnd', (-54.97, .95, -39.93), (-51.03, .95, -39.93), .12, 1.50, False, False),
        ('BridgeWest_S', (21.0, 2.020, 50.09), (22.0, 2.020, 50.09), .20, 1.00, False, False), ('BridgeWest_N', (21.0, 2.020, 53.91), (22.0, 2.020, 53.91), .20, 1.00, False, False),
        ('BridgeEast_S', (42.0, .720, 50.09), (43.0, .670, 50.09), .20, .60, False, False), ('BridgeEast_N', (42.0, .720, 53.91), (43.0, .670, 53.91), .20, .60, False, False))])
HULL = dict(x=(30.0, 42.0), keel=(30.67, 41.33), z=(-64.0, -54.0), low=-1.30, top=.70)   # 挖沙船的船壳：上宽下窄，甲板底下整块实心
STOOP = dict(wall=76.0, z=-34.0, half=1.25, top=1.60, head=75.30, steps=11, tread=.25, rise=2.4 / 11, cheek=.20, lid=.07, bottom=-1.15, toe=72.43, side=.34, sideTop=1.37, sill=77.2)
# 贴着水罐和沉淀池的短管：朝哪边伸、伸多长；末端弯下去进一口阀门井
VALVES = [dict(name='TankS', x=-21.82, z=48.0, dx=-0.0 + 1, y=2.62, r=.20, reach=1.55, wheel=True),
          dict(name='TankN', x=-21.82, z=60.0, dx=1, y=2.62, r=.20, reach=1.55, wheel=True),
          dict(name='PoolW', x=-14.0, z=50.2, dx=-1, y=2.45, r=.16, reach=1.25, wheel=False),
          dict(name='PoolE', x=-1.0, z=50.2, dx=-1, y=2.45, r=.16, reach=.55, wheel=False)]
WELL = .46       # 阀门井半边长
WELL_TOP = 2.34
# 按看得见的样子整件取凸包的：跟着房子一起被 SKIP 跳过的（金库的圆门）、北桥北侧的路缘梁、一段浮木，
# 还有四只划艇（旧方盒比船大一圈，斜着放的那两只差出半米多）。（名字, 路径, 范围 x0 x1 z0 z1, 连着的块要满足什么, 顺着长边切几段）
WHOLE = [('VaultDoor', r'/BLD_vault_(Roof|LowWalls)/', (65.3, 67.3, 7.65, 9.45), lambda size, top: size[0] > 1.4, 1),
         ('VaultWheel', r'/BLD_vault_Roof/', (66.2, 66.9, 8.0, 8.65), lambda size, top: True, 1),
         ('BridgeKerbN', r'/SET_north_bridge/Mesh_16', (21.95, 42.05, 52.95, 54.05), lambda size, top: size[2] > .9, 1),
         ('Driftwood', r'/Scatter_driftwood', (-26.6, -24.3, -19.9, -19.1), lambda size, top: size[0] > 1., 1),
         ('DriftwoodRoot', r'/Scatter_driftwood', (-26.9, -26.4, -20.0, -19.2), lambda size, top: True, 1)] + [
         ('Rowboat_%s' % n.replace('-', 'm'), r'/PROP_rowboat_%s/' % n, None, lambda size, top: max(size[0], size[2]) > 3, 3) for n in ('22_30', '-22_46', '-2_60', '42_33')] + [
         # 水罐底座高出地面 0.3 米，迈不上去；虾笼 0.35 米高，细条拼的，得按整只算
         ('TankBase' + n.upper(), r'/SET_water_tank_%s/Mesh_4[39]\b' % n, None, lambda size, top: size[0] > 5 and size[1] < .5, 1) for n in 'sn'] + [
         ('Trap%d' % n, r'/Scatter_lobsterTrap', area, lambda size, top: True, 1) for n, area in (
             (0, (79.4, 81.8, 22.3, 24.9)), (3, (29.9, 32.8, -30.6, -29.1)), (4, (-3.0, -.3, -33.4, -31.5)), (8, (-69.4, -67.3, -49.9, -47.2)), (9, (-76.0, -73.3, -56.2, -54.3)))]

# 旧方盒比现在看得见的样子胖出二十厘米以上的，换成贴着模型的外壳：那两辆车的方盒还是照开着车门的旧车量的，出生点边上就撞得到；
# 礁石堆、浮筒堆、木箱垛是一只方盒装下一整堆；半埋的箱子是歪的，方盒是正的；房里的家具换了新模型，瘦了一圈
SNUG = ['COL_Wall_13'] + ['COL_Prop_O_' + n for n in ['PROP_car_pickup_-75_2', 'PROP_car_sedan_-60_-9', 'rock2_0', 'debris_0']
                         + ['rockCluster_%d' % i for i in range(4)] + ['floatPile_%d' % i for i in range(7)] + ['crateStack_%d' % i for i in range(3)] + ['cableSpool_%d' % i for i in range(3)] + ['LOOT_buried_%d' % i for i in range(50, 56)]
                         + ['B_%s_furniture_%d' % (b, i) for b, group in dict(ctrl=(1, 3, 7, 8, 11, 14, 15), tide=(2, 7, 8), hall=(1, 3, 5, 11, 16, 17, 18), clinic=(1, 7, 15), vault=(4,), cabin=(2, 3),
                                                                             shed=(6,), wh1=(1, 7, 12), wh2=(6, 12), wh3=(5,)).items() for i in group]]
# 三道外楼梯：旧方盒把楼梯底下整条都填实了。楼梯脚都在北头，离梯脚两米七往南，楼梯底高过两米三，让开；往北照旧挡住，不让爬上房顶。
# 镇区泵站那道先改的；控制楼和西边泵房这两道 2026-12-25 owner 选了「掏空」
STAIRS = dict(pump2=((26.075, 26.925), (.77, 6.07), (-2.30, .40)), pump1=((-16.925, -16.075), (1.97, 7.27), (59.70, 62.40)), ctrl=((5.075, 5.925), (1.97, 8.87), (62.42, 65.12)))
BARE = re.compile(r'VIS_(terrain|FloorDressing|Flora|Boundary|Moving|Trim|Fx|Water|Landing|Banners)|/Sand_|/GP_exit_')   # 铺在地上的、会动的，不算这只盒子的模型

# 换掉的旧方盒（包里的名字）：水罐、沉船、暗渠、灯塔、院墙
DROP = SNUG + ['COL_Wall_O_B_%s_stair_0' % n for n in STAIRS] + ['COL_Wall_%d' % i for i in list(range(3, 13)) + [16] + list(range(19, 37)) + list(range(37, 44))] + ['COL_Prop_%d' % i for i in (0, 1, 2, 3, 6, 7, 8)] + [
    'COL_Prop_O_PROP_rowboat_' + n for n in ('22_30', '-22_46', '-2_60', '42_33')]
# 拆掉的旧模型：四条穿墙过门的输水管、沉淀池外两截没头没尾的短管、灯塔原来那个实心底座、四段码头的混凝土
GONE = re.compile(r'/SET_pipe_run(\.\d+)?/|/SET_settling_pool_[we]/Mesh_(58|63)\.|/SET_quay_edge_[^/]+/Mesh_(82|89|96|103)\.|/BLD_lighthouse/|/Lighthouse_(Stone|Shaft)$')
# 这些不从网格算：房子有自己的一套（tools/tidegate_collision_boxes.py），地面与水不算实物，边界由运行时补墙，plan 里人定的那几处照 plan 出（所以拿补过的新包重跑，出来的还是同一份）
SKIP = re.compile(r'/BLD_(?!tide_|vault_)|/BLD_(tide|vault)_[^/]*/BLD_[a-z0-9]+_(Roof|LowWalls)|/VIS_terrain|/VIS_Boundary|/VIS_Moving|/VIS_FloorDressing|/GP_exit_|/VIS_Landing|/VIS_Trim|/VIS_Banners|/VIS_Sandbags|/VIS_Landmarks/(Yard|YardValves|Quay|Kerbs|Stoop)_')


def prism(poly, y0, y1):
    return [[round(float(x), 3), round(float(y), 3), round(float(z), 3)] for y in (y0, y1) for x, z in poly]


def slab(x0, x1, y0, y1, z0, z1):
    return prism([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1)


def tilted(x, z, w, d, y0, y1, degrees):
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return prism([(x + u * c - v * s, z + u * s + v * c) for u, v in ((-w / 2, -d / 2), (w / 2, -d / 2), (w / 2, d / 2), (-w / 2, d / 2))], y0, y1)


RAMP = .08   # 斜面比踏步的棱低这么多：最高处脚离踏面 14 厘米，接到平台只剩 8 厘米的坎


def wedge(axis, foot, head, bottom, drop, top, a, b):
    """顺着踏步铺的斜面：foot、head 是最低一级外沿和平台边在 axis 上的坐标，drop 是总高差，a、b 是左右两边。
    官方走路组件迈台阶时先抬脚、再往前送满这一帧的路程；一级一级砌的话，掉到十几帧时这一步会直接顶到再上面那一级，迈不上去，下一帧还是一样
    （2026-12-25 固定步长实测：四处台阶各走、各跑三条线，每秒 20 帧以上 24 条全过，12 帧只过 4 条）。斜面在多低的帧率下都走得上去。"""
    out = []
    for at, y in ((foot, bottom), (foot, top - drop - RAMP), (head, top - RAMP), (head, bottom)):
        for side in (a, b):
            out.append([round(float(at), 3), round(float(y), 3), round(float(side), 3)] if axis == 'x' else [round(float(side), 3), round(float(y), 3), round(float(at), 3)])
    return out


def beam(b):
    """一根方料的八个角，摆法和 TidegateTraversalBuilder.CloseLandings 一致：顶面中线从 from 到 to，厚度往下。"""
    a, z = np.array(b['from'], float), np.array(b['to'], float); run = np.linalg.norm(z - a); along = (z - a) / run
    up = np.array([0, 1., 0]) - along * along[1]; up /= np.linalg.norm(up); side = np.cross(up, along)
    return [[round(float(v), 4) for v in end + side * w - up * d] for end in (a, z) for w in (-b['wide'] / 2, b['wide'] / 2) for d in (0, b['deep'])]


def planned():
    """plan 里每一件的碰撞。名字以 Wall / Prop 开头，决定放哪一层。"""
    made = {}
    # 院墙
    y, t, p = YARD, YARD['thick'], YARD['pier']
    x0, z0, x1, z1 = y['x0'], y['z0'], y['x1'], y['z1']
    lo, hi, tall = y['foot'], y['top'], y['pierTop']
    s0, s1 = y['south']; w0, w1 = y['west']; e0, e1 = y['east']
    made['Wall_Fit_Yard_S0'] = slab(x0 - t, s0 - p, lo, hi, z0 - t, z0)
    made['Wall_Fit_Yard_S1'] = slab(s1 + p, x1 + t, lo, hi, z0 - t, z0)
    made['Wall_Fit_Yard_N'] = slab(x0 - t, x1 + t, lo, hi, z1, z1 + t)
    made['Wall_Fit_Yard_W0'] = slab(x0 - t, x0, lo, hi, z0, w0 - p)
    made['Wall_Fit_Yard_W1'] = slab(x0 - t, x0, lo, hi, w1 + p, z1)
    made['Wall_Fit_Yard_E0'] = slab(x1, x1 + t, lo, hi, z0, e0 - p)
    made['Wall_Fit_Yard_E1'] = slab(x1, x1 + t, lo, hi, e1 + p, z1)
    for name, a in (('S0', s0 - p), ('S1', s1)):
        made['Wall_Fit_YardPier_' + name] = slab(a, a + p, lo, tall, z0 - p, z0)
    for name, a in (('W0', w0 - p), ('W1', w1)):
        made['Wall_Fit_YardPier_' + name] = slab(x0 - p, x0, lo, tall, a, a + p)
    for name, a in (('E0', e0 - p), ('E1', e1)):
        made['Wall_Fit_YardPier_' + name] = slab(x1, x1 + p, lo, tall, a, a + p)
    leaf = y['leaf']   # 推开的铁门停在墙外侧，贴着墙
    made['Prop_Fit_YardLeaf_S'] = slab(s0 - p - leaf, s0 - p, 1.5, 3.3, z0 - t - .16, z0 - t)
    made['Prop_Fit_YardLeaf_W'] = slab(x0 - t - .16, x0 - t, 1.5, 3.3, w1 + p, w1 + p + leaf)
    made['Prop_Fit_YardLeaf_E'] = slab(x1 + t, x1 + t + .16, 1.5, 3.3, e1 + p, e1 + p + leaf)
    # 灯塔底屋：一圈墙，西面留门
    g = LIGHT; cx, cz = g['x'], g['z']
    open_ = math.asin(g['door'] / g['outer']); count = 22; step = (2 * math.pi - 2 * open_) / count
    for i in range(count):
        a0 = math.pi + open_ + i * step; a1 = a0 + step
        ring = [(cx + r * math.cos(a), cz + r * math.sin(a)) for r, a in ((g['inner'], a0), (g['outer'], a0), (g['outer'], a1), (g['inner'], a1))]
        made['Wall_Fit_Light_%02d' % i] = prism(ring, 1.0, g['top'])
    door = cx - math.sqrt(g['inner'] ** 2 - g['door'] ** 2)
    for name, z in (('N', cz + g['door']), ('S', cz - g['door'] - .07)):
        made['Prop_Fit_LightLeaf_' + name] = slab(door, door + g['leafIn'], 1.6, 3.7, z, z + .07)
    made['Prop_Fit_LightPost'] = prism([(cx + g['post'] * math.cos(k * math.pi / 4), cz + g['post'] * math.sin(k * math.pi / 4)) for k in range(8)], 1.6, 2.95)
    for name in ('generator', 'bench', 'lockers'):
        x, z, w, d, h = g[name]
        made['Prop_Fit_Light' + name.capitalize()] = slab(x - w / 2, x + w / 2, 1.6, 1.6 + h, z - d / 2, z + d / 2)
    # 码头：直的几段，踏步处断开
    q = QUAY; cuts = sorted(q['flights'])
    pieces = []
    for a, b in q['runs']:
        at = a
        for c in cuts:
            if a < c < b:
                pieces.append((at, c - q['half'])); at = c + q['half']
        pieces.append((at, b))
    for i, (a, b) in enumerate(pieces):
        made['Wall_Fit_Quay_%d' % i] = slab(a, b, q['bottom'], q['top'], q['front'], q['back'])
    e = q['east']; made['Wall_Fit_Quay_East'] = slab(e['x0'], e['x1'], q['bottom'], q['top'], e['z0'], e['z1'])
    rise = 1.65 / q['steps']
    for n, c in enumerate(cuts):
        foot = q['head'] - q['steps'] * q['tread']
        # 最上一级和岸面齐平，从它的外沿往下接斜面
        lip = q['head'] - q['tread']
        made['Wall_Fit_Flight%d_0' % n] = slab(c - q['half'], c + q['half'], q['bottom'], q['top'], lip, q['head'] + .5)
        made['Wall_Fit_Flight%d_Ramp' % n] = wedge('z', foot, lip, q['bottom'], rise * (q['steps'] - 1), q['top'], c - q['half'], c + q['half'])
        for name, x in (('W', c - q['half'] - q['cheek']), ('E', c + q['half'])):  # 伸出岸外那一米，两边各一道矮墙
            made['Wall_Fit_Flight%d_%s' % (n, name)] = prism([(x, foot - .05), (x + q['cheek'], foot - .05), (x + q['cheek'], q['front']), (x, q['front'])], q['bottom'], .12)
    # 海堤路缘
    for n, k in enumerate(KERBS):
        for name, a, b in (('', k['x0'], k['x1']),) if not k['gap'] else (('W', k['x0'], k['gap'][0]), ('E', k['gap'][1], k['x1'])):
            made['Prop_Fit_Kerb%d%s' % (n, name)] = slab(a, b, KERB['low'], KERB['top'], k['z0'], k['z1'])
    m = MOUTH
    made['Prop_Fit_MouthRamp'] = wedge('z', m['z'] + m['tread'] * m['steps'], m['z'], m['bottom'], m['rise'] * m['steps'], m['top'], *m['x'])
    made['Prop_Fit_DredgerHull'] = [[x, y, z] for y, xs in ((HULL['low'], HULL['keel']), (HULL['top'], HULL['x'])) for x in xs for z in HULL['z']]
    # 潮位站门口的石阶
    s = STOOP; z0, z1 = s['z'] - s['half'], s['z'] + s['half']; slope = s['rise'] / s['tread']
    made['Wall_Fit_Stoop_0'] = slab(s['head'], s['wall'], s['bottom'], s['top'], z0, z1)
    # 门里头：滩坡从墙底下一直拱进屋，到这儿才和地板接平，不垫上脚会陷进地板二十多厘米
    made['Wall_Fit_StoopSill'] = slab(s['wall'], s['sill'], 1.10, s['top'], z0 - .9, z1 + .3)
    made['Wall_Fit_StoopRamp'] = wedge('x', s['head'] - s['tread'] * s['steps'], s['head'], s['bottom'], s['rise'] * s['steps'], s['top'], z0 + s['cheek'], z1 - s['cheek'])
    over = s['lid'] * math.hypot(1, slope); low = s['top'] - slope * (s['head'] - s['toe']) + over
    for name, z in (('S', z0), ('N', z1 - s['cheek'])):
        made['Wall_Fit_StoopCheek_' + name] = [[round(x, 3), round(y, 3), round(q, 3)] for x, y in ((s['toe'], s['bottom']), (s['toe'], low), (s['head'], s['top'] + over), (s['head'], s['bottom'])) for q in (z, z + s['cheek'])]
        made['Wall_Fit_StoopPost_' + name] = slab(s['toe'] - .20, s['toe'] + .10, s['bottom'], low - over + .30, z - .055, z + s['cheek'] + .055)
    # 北侧那道铁扶手：贴着盖石立一片五厘米厚的
    a, b, z, reach = s['toe'] + .06, s['head'] - .27, z1 - s['cheek'] / 2, over + .83
    made['Prop_Fit_StoopRail'] = [[round(x, 3), round(s['top'] - slope * (s['head'] - x) + up, 3), round(z + side, 3)] for x in (a, b) for up in (over, reach) for side in (-.025, .025)]
    made['Wall_Fit_StoopSide'] = slab(s['head'] + .03, s['wall'], .0, s['sideTop'], z0 - s['side'], z0)
    # 短管、闸阀、阀门井
    for v in VALVES:
        a, b = v['x'], v['x'] + v['dx'] * v['reach']; r = v['r'] + .06
        made['Prop_Fit_Pipe_' + v['name']] = slab(min(a, b), max(a, b), 2.0, v['y'] + r, v['z'] - r, v['z'] + r)
        made['Prop_Fit_Well_' + v['name']] = slab(b - WELL, b + WELL, 1.9, WELL_TOP, v['z'] - WELL, v['z'] + WELL)
        if v['wheel']:
            m = a + v['dx'] * v['reach'] * .46
            made['Prop_Fit_Valve_' + v['name']] = slab(m - .25, m + .25, 2.0, 3.36, v['z'] - .25, v['z'] + .25)
    # 接岸处蹭得到的几件：桥台、灯塔栈桥坡道两侧的边石
    q = LANDING['abutment']
    made['Wall_Fit_Abutment'] = [[x, y, z] for x in q['x'] for y in (q['bottom'], round(2 - (x - 22) * .065 - q['drop'], 4)) for z in q['z']]
    made.update(('Wall_Fit_' + b['name'], beam(b)) for b in LANDING['beams'] if b['solid'])
    return made


def wholes(looks):
    """WHOLE 里的每一件，照看得见的点取凸包；要切段的先摆正，再顺着长边切。"""
    made = {}
    for name, path, area, wanted, cuts in WHOLE:
        found = []
        for p, material, shader, tri in looks:
            if not re.search(path, p) or not hard(p, material, shader):
                continue
            tri = audit.near(tri)
            for part in islands(tri) if len(tri) else []:
                lo, hi = part.reshape(-1, 3).min(0), part.reshape(-1, 3).max(0)
                if (area is None or lo[0] > area[0] and hi[0] < area[1] and lo[2] > area[2] and hi[2] < area[3]) and wanted(hi - lo, hi[1]):
                    found.append(part)
        if not found:
            raise SystemExit('WHOLE 里的 %s 在包里找不到了' % name)
        tri = np.concatenate(found)
        flat = tri.reshape(-1, 3)[:, [0, 2]]
        middle = flat.mean(0)
        along = np.linalg.eigh(np.cov((flat - middle).T))[1][:, 1]
        turn = np.array([[along[0], 0, along[1]], [0, 1, 0], [-along[1], 0, along[0]]])   # 长边转到 x 轴
        local = (tri - [middle[0], 0, middle[1]]) @ turn.T
        edges = np.linspace(local[:, :, 0].min(), local[:, :, 0].max(), cuts + 1)
        for i in range(cuts):
            piece = local if cuts == 1 else clip(local, 0, edges[i], edges[i + 1])
            points = piece.reshape(-1, 3) @ turn + [middle[0], 0, middle[1]]
            made['Prop_Fit_' + name + ('' if cuts == 1 else '_%d' % i)] = hull(points)[0].tolist()
    return made


def ledger(name):
    """旧方盒在台账里的位置（Unity 坐标）：中心、尺寸、绕竖轴转多少度。"""
    book = json.loads((ROOT / 'ArtSource/Tidegate/collision_boxes.json').read_text(encoding='utf-8'))
    plain = re.fullmatch(r'COL_(Wall|Prop)_(\d+)', name)
    if plain:
        b = book[plain.group(1)][int(plain.group(2))]
        low, high = np.array(b['min'], float), np.array(b['max'], float)
        return (low + high) / 2 * [1, 1, -1], high - low, 0.
    b = next(b for b in book['Obb'] if b['id'] == name.split('_O_', 1)[1])
    return np.array(b['center'], float) * [1, 1, -1], np.array(b['size'], float), -math.degrees(b['yaw'])


def drift(looks, prop, label, cell=.9):
    """车脚边的积沙，半米高：旧方盒连它一起盖住了，方盒收到车身以后人会陷进沙里。沿沙面一格一格立小凸包，人能踩着沙坡走到车边。"""
    tri = [t for path, _, _, t in looks if path.endswith('/VIS_Sand/Sand_' + prop)]
    if not tri:
        return {}
    tri, made = np.concatenate(tri).astype('f8'), {}
    low, high = tri.reshape(-1, 3).min(0), tri.reshape(-1, 3).max(0)
    count = np.maximum(np.round((high - low) / cell), 1).astype(int)
    for i in range(count[0]):
        for j in range(count[2]):
            piece = tri
            for axis, k in ((0, i), (2, j)):
                step = (high[axis] - low[axis]) / count[axis]
                piece = clip(piece, axis, low[axis] + step * k, low[axis] + step * (k + 1)) if len(piece) else piece
            v = piece.reshape(-1, 3)
            if len(v) and v[:, 1].max() > low[1] + .15:
                made['%s_%d' % (label, len(made))] = hull(np.concatenate([v, v * [1, 0, 1] + [0, low[1] - .3, 0]]))[0].tolist()
    return made


def snug(looks):
    """SNUG 里的每只旧方盒，换成它里头看得见的东西的凸包。整堆一个凸包也比模型胖的（两块礁石隔着一道缝），就一块一个。"""
    import shapely
    flat = lambda tri: shapely.convex_hull(shapely.multipoints(tri.reshape(-1, 3)[:, [0, 2]]))
    made = {}
    for name in SNUG:
        centre, size, yaw = ledger(name)
        turn, half = Rotation.from_euler('y', yaw, degrees=True), size / 2
        reach = np.linalg.norm(half) + .4
        parts = []
        for path, material, shader, tri in looks:
            # 电缆盘只认两片盘沿，凸包正好裹住整只；拖在地上的那截电缆不挡人
            if BARE.search(path) or ('_PROTO_cableSpool_p0_' not in path if 'cableSpool' in name else not hard(path, material, shader)):
                continue
            tri = tri[(np.abs(tri.mean(1) - centre) < reach + 2).all(1)]
            for part in islands(tri) if len(tri) else []:
                local = turn.inv().apply(part.reshape(-1, 3) - centre)
                low, high = local.min(0), local.max(0)
                wide = (np.abs(np.r_[low, high][[0, 2, 3, 5]]) > np.r_[half, half][[0, 2, 3, 5]] + .35).any()
                if wide and 'VIS_Rocks' not in path or high[1] < -half[1] + .12:
                    continue   # 墙、整块地板、贴着地的薄片；礁石比旧方盒大的照收，裁到方盒里
                local = local.reshape(-1, 3, 3)
                spare = .35 if 'VIS_Rocks' in path else .02
                for axis in (0, 1, 2):
                    local = clip(local, axis, -half[axis] - spare, half[axis] + spare) if len(local) else local
                if len(local):
                    parts.append(turn.apply(local.reshape(-1, 3)).reshape(-1, 3, 3) + centre)
        if not parts:
            raise SystemExit('SNUG 里的 %s 那儿看不见东西' % name)
        shapes = [flat(p) for p in parts]
        spare = shapely.area(shapely.difference(flat(np.concatenate(parts)), shapely.union_all(shapely.buffer(shapes, .15))))
        groups = [parts]
        if spare > .06 and '_furniture_' not in name:   # 货架上摆的东西不拆开
            bounds = [(p.reshape(-1, 3).min(0), p.reshape(-1, 3).max(0)) for p in parts]
            wide = [i for i, (a, b) in enumerate(bounds) if max(b[0] - a[0], b[2] - a[2]) >= .3 and b[1] - a[1] >= .12]
            # 箱子外面钉的木条、礁石脚下的碎石，归到裹着它的那一大块
            size_of = lambda i: float(np.prod(bounds[i][1] - bounds[i][0]))
            held = lambda i, j: (bounds[i][0] >= bounds[j][0] - .1).all() and (bounds[i][1] <= bounds[j][1] + .1).all()
            large = [i for i in wide if not any(j != i and held(i, j) and (size_of(j), j) > (size_of(i), i) for j in wide)]
            home = [i if i in large else min(large, key=lambda j: (not held(i, j), shapely.distance(shapes[i], shapes[j]))) for i in range(len(parts))]
            groups = [[parts[i] for i in range(len(parts)) if home[i] == k] for k in large]
        label = re.sub(r'\W', 'm', name.replace('COL_Prop_O_', '').replace('COL_', ''))
        for i, group in enumerate(groups):
            made['Prop_Fit_Snug_%s%s' % (label, '' if len(groups) == 1 else '_%d' % i)] = hull(np.concatenate(group).reshape(-1, 3))[0].tolist()
        if '_debris_' in name:   # 碎料堆只有六十多厘米高，凸包的斜边走得上去，人就站到木料上方去了：四面立直
            v = np.concatenate(parts).reshape(-1, 3)
            made['Prop_Fit_Snug_' + label] = prism(list(flat(v.reshape(-1, 3, 3)).exterior.coords)[:-1], float(v[:, 1].min()), float(v[:, 1].max()))
        made.update(drift(looks, name.replace('COL_Prop_O_', ''), 'Prop_Fit_Snug_%s_sand' % label))
    for n, (x, y, z) in STAIRS.items():
        made['Wall_Fit_Stair_' + n] = slab(*x, *y, *z)
    return made


def fixtures(looks):
    """一件一件认得出来、又被 SKIP 或「太细」漏掉的：每栋楼往里敞着的门扇、金库外墙的半截石柱、码头爬梯露出岸面的扶手、撤离点的旗杆。"""
    made = {}
    layout = json.loads((ROOT / 'ArtSource/Tidegate/export/tidegate_layout.json').read_text(encoding='utf-8'))
    for b in layout['buildings']:
        x0, z1, x1, z0 = (v * s for v, s in zip(b['footprint'], (1, -1, 1, -1)))
        doors = [dict(s=(d[1], z0), n=(d[1], z1), e=(x1, -d[1]), w=(x0, -d[1]))[d[0]] for d in b['doors']]
        halves = {}
        for p, material, shader, tri in looks:
            if not re.search(r'/BLD_%s_[^/]*/BLD_[a-z0-9]+_(Roof|LowWalls)/' % re.escape(b['id']), p) or not hard(p, material, shader):
                continue
            for part in islands(tri.astype('f8')):
                v = part.reshape(-1, 3)
                flat = np.unique(np.round(v[:, [0, 2]], 3), axis=0)
                if len(flat) < 4 or np.ptp(v[:, 1]) < .5:
                    continue
                axis = np.linalg.eigh(np.cov((flat - flat.mean(0)).T))[1]
                thin, wide = np.ptp((flat - flat.mean(0)) @ axis, axis=0)
                middle = (flat.min(0) + flat.max(0)) / 2
                # 门扇：0.98 × 0.05 米，敞着一百来度，所以不和墙平行；上下两半分在矮墙和屋顶两组里
                if .93 < wide < 1.03 and .04 < thin < .06 and 4 < math.degrees(math.atan2(axis[1, 1], axis[0, 1])) % 90 < 86 and min(math.dist(middle, d) for d in doors) < 2.2:
                    halves.setdefault(tuple(np.round(middle / .3).astype(int)), []).append(v)
        for i, k in enumerate(sorted(halves)):
            v = np.concatenate(halves[k])
            if np.ptp(v[:, 1]) < 1.9:
                raise SystemExit('%s 有一扇门只找到半截' % b['id'])
            made['Prop_Fit_Leaf_%s_%d' % (b['id'], i)] = hull(v)[0].tolist()
    # 金库外墙上的五根石柱，凸出墙面四十厘米；上下两截分在两组网格里
    pillars = {}
    for p, material, shader, tri in looks:
        if re.search(r'/BLD_vault_[^/]*/BLD_vault_(Roof|LowWalls)/', p) and hard(p, material, shader):
            for part in islands(tri.astype('f8')):
                v = part.reshape(-1, 3)
                w, h, d = np.ptp(v, axis=0)
                if .60 < w < .68 and abs(w - d) < .01 and h > .3:
                    pillars.setdefault(tuple(np.round((v[:, [0, 2]].min(0) + v[:, [0, 2]].max(0)) / 2, 1)), []).append(v)
    if len(pillars) != 5:
        raise SystemExit('金库外墙的石柱应有 5 根，认出 %d 根' % len(pillars))
    for i, k in enumerate(sorted(pillars)):
        made['Prop_Fit_VaultPillar_%d' % i] = hull(np.concatenate(pillars[k]))[0].tolist()
    # 爬梯只要高出岸面的那圈扶手（底下贴着岸壁，碰不到），旗杆整根
    for path, name, low in ((r'/SET_quay_edge_([^/]+)/Mesh_(87|94|101|108)\.', 'Ladder', QUAY['top'] + .02), (r'/GP_exit_(road|ferry|drain)/Node_\d+/Mesh_(19|21|23)\.', 'FlagPole', -9.)):
        for p, material, shader, tri in looks:
            found = re.search(path, p)
            if not found:
                continue
            groups = []
            for part in islands(tri.astype('f8')):
                v = clip(part, 1, low, 99.).reshape(-1, 3)
                if len(v):
                    c = (v[:, [0, 2]].min(0) + v[:, [0, 2]].max(0)) / 2
                    home = next((g for g in groups if math.dist(g[0], c) < .8), None)
                    groups.append([c, [v]]) if home is None else home[1].append(v)
            groups = [g for g in groups if max(q[:, 1].max() for q in g[1]) - low > .5]   # 同一份网格里还有岸边的系缆环，贴着地，不挡人
            for i, (_, v) in enumerate(sorted(groups, key=lambda g: tuple(g[0]))):
                made['Prop_Fit_%s_%s_%d' % (name, found.group(1).replace('-', 'm'), i)] = hull(np.concatenate(v))[0].tolist()
    return made


# ---------------- 从网格算 ----------------
def islands(tri):
    """按共用顶点拆成一块块。"""
    q = np.round(tri.reshape(-1, 3), 3)
    u, inv = np.unique(q, axis=0, return_inverse=True)
    inv = inv.reshape(-1, 3)
    a, b = np.r_[inv[:, 0], inv[:, 1]], np.r_[inv[:, 1], inv[:, 2]]
    _, lab = connected_components(coo_matrix((np.ones(len(a)), (a, b)), shape=(len(u), len(u))), directed=False)
    lab = lab[inv[:, 0]]
    order = np.argsort(lab, kind='stable')
    return [tri[g] for g in np.split(order, np.flatnonzero(np.diff(lab[order])) + 1)]


def ends(tri):
    """暗渠那截黑管子：尽头的封板和管壁分开切。连着切，凸包会在两个角上往外垫出二十几厘米。"""
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    cap = np.abs(n[:, 2]) > .9 * np.linalg.norm(n, axis=1)
    return [q for q in (tri[cap], tri[~cap]) if len(q)]


def clip(tri, axis, low, high):
    """三角形裁到 axis 方向的一段里，返回裁剩的顶点（只用来取凸包）。"""
    out = []
    for level, sign in ((low, 1.), (high, -1.)):
        side = (tri[:, :, axis] - level) * sign
        whole = tri[(side >= 0).all(1)]
        cross = tri[(side >= 0).any(1) & (side < 0).any(1)]
        s = (cross[:, :, axis] - level) * sign
        parts = [whole]
        for t, d in zip(cross, s):
            poly = []
            for i in range(3):
                j = (i + 1) % 3
                if d[i] >= 0:
                    poly.append(t[i])
                if (d[i] >= 0) != (d[j] >= 0):
                    poly.append(t[i] + (t[j] - t[i]) * (d[i] / (d[i] - d[j])))
            if len(poly) >= 3:
                parts.append(np.array([[poly[0], poly[k], poly[k + 1]] for k in range(1, len(poly) - 1)]))
        tri = np.concatenate(parts) if parts else tri[:0]
        if not len(tri):
            break
    return tri


class Room:
    """现在站得住人、又不碰任何看得见的实物的落脚点。凸包把这些地方也占了，就说明它比实物胖。"""

    def __init__(self, H, R, everything):
        wide = audit.spread(everything, audit.BODY)
        self.floors = []
        for k in range(len(H)):
            page = R[k].copy()
            cell = np.flatnonzero(page)
            page[cell] = (wide[cell] & audit.band(H[k, cell] + audit.STEP, H[k, cell] + audit.TALL - .1)) == 0
            if page.any():
                self.floors.append((H[k].reshape(audit.NZ, audit.NX), page.reshape(audit.NZ, audit.NX), R[k].reshape(audit.NZ, audit.NX)))

    def eaten(self, points, bits):
        """这个凸包挡掉多少平方米本来站得住人的地方；bits 是实物自己的占位，矮于一步的只算凭空垫高的。"""
        v, _, planes = hull(points)
        lo, hi = v.min(0), v.max(0)
        x0, x1 = (max(0, int((lo[0] - audit.X0 - .2) / audit.CELL)), min(audit.NX, int((hi[0] - audit.X0 + .2) / audit.CELL) + 1))
        z0, z1 = (max(0, int((lo[2] - audit.Z0 - .2) / audit.CELL)), min(audit.NZ, int((hi[2] - audit.Z0 + .2) / audit.CELL) + 1))
        lost = 0
        for H, clear, reach in self.floors:
            for page, heights, margin in ((clear, (.55, .8, 1.05, 1.3), .17), (reach, (.10,), -.03)):
                z, x = np.nonzero(page[z0:z1, x0:x1])
                if not len(z):
                    continue
                h = H[z0:z1, x0:x1][z, x]
                near = (h + 1.3 > lo[1] - .2) & (h < hi[1] + .2)
                z, x, h = z[near], x[near], h[near]
                if not len(z):
                    continue
                inside = np.zeros(len(z), bool)
                for dy in heights:
                    q = np.stack([audit.X0 + (x + x0 + .5) * audit.CELL, h + dy, audit.Z0 + (z + z0 + .5) * audit.CELL], 1)
                    inside |= (q @ planes[:, :3].T + planes[:, 3]).max(1) < margin
                if margin < 0:   # 踩在矮东西上不算；实物在这儿没有、凸包却有，才是凭空垫高
                    cell = (z + z0) * audit.NX + x + x0
                    inside &= (bits[cell] & audit.band(h - .1, h + .5)) == 0
                lost += int(inside.sum())
        return lost * audit.CELL ** 2


def pieces(tri, room, bits, depth=0):
    """拆成一组「凸包不占站得住人的地方」的小块；切哪个方向，看切完两半一共还多占多少。"""
    points = tri.reshape(-1, 3)
    size = np.ptp(points, axis=0)
    if depth >= 9 or room.eaten(points, bits) < .06 or max(size[0], size[2]) < .45:
        return [tri]
    best = None
    for axis in (0, 2, 1):
        if size[axis] < .3:
            continue
        middle = (points[:, axis].min() + points[:, axis].max()) / 2
        halves = [h for h in (clip(tri, axis, -1e9, middle), clip(tri, axis, middle, 1e9)) if len(h)]
        cost = sum(room.eaten(h.reshape(-1, 3), bits) for h in halves) - .001 * size[axis]
        if best is None or cost < best[0]:
            best = cost, halves
    return [q for h in best[1] for q in pieces(h, room, bits, depth + 1)]


def spread_directions(count=44):
    """球面上大致均匀的方向，外加上下和水平八向：凸包顶点太多时每个方向只留最远的一点。"""
    k = np.arange(count) + .5
    phi, theta = np.arccos(1 - 2 * k / count), np.pi * (1 + 5 ** .5) * k
    even = np.stack([np.cos(theta) * np.sin(phi), np.cos(phi), np.sin(theta) * np.sin(phi)], 1)
    flat = np.array([[math.cos(i * math.pi / 4), 0, math.sin(i * math.pi / 4)] for i in range(8)])
    return np.concatenate([even, flat, [[0, 1, 0], [0, -1, 0]]])


DIRECTIONS = spread_directions()


def hull(points):
    """凸多面体的顶点（留 1 厘米精度），返回顶点、朝外的三角形、各面的平面方程。"""
    q = np.unique(np.round(points, 2), axis=0)
    centre = q.mean(0)
    _, _, axes = np.linalg.svd(q - centre, full_matrices=True) if len(q) < 4000 else np.linalg.svd(np.cov((q - centre).T))
    for axis in axes:   # 一张薄片、一根线：沿薄的那个方向撑出两厘米
        if np.ptp((q - centre) @ axis) < .02:
            q = np.concatenate([q - axis * .01, q + axis * .01])
    h = ConvexHull(q)
    if len(h.vertices) > 60:
        q = q[np.unique((q @ DIRECTIONS.T).argmax(0))]
        h = ConvexHull(q)
    index = {old: new for new, old in enumerate(h.vertices)}
    out = []
    for (a, b, c), eq in zip(h.simplices, h.equations):
        if np.dot(np.cross(q[b] - q[a], q[c] - q[a]), eq[:3]) < 0:
            b, c = c, b
        out.append((index[a], index[c], index[b]))   # Unity 顺时针为正面
    return np.round(q[h.vertices], 3), out, h.equations


def faces(points):
    v, f, _ = hull(np.array(points, float))
    return v[np.array(f)[:, ::-1]]   # 写给 Unity 的是顺时针；核对那边按逆时针认朝上的面，不倒过来顶面就成了底面


def volume(tri):
    """有向体积：三角形从外面看逆时针时是正的。"""
    return float(np.einsum('ij,ij->i', tri[:, 0], np.cross(tri[:, 1], tri[:, 2])).sum() / 6)


def boxed(v):
    """凸包差不多就是一个（可以绕竖轴转的）长方体时，返回 [中心, 尺寸, 朝向度]；引擎里盒子比凸包省事也稳。"""
    flat = v[:, [0, 2]]
    ring = flat[ConvexHull(flat).vertices]
    best = None
    for a, b in zip(ring, np.roll(ring, -1, 0)):
        d = (b - a) / max(np.linalg.norm(b - a), 1e-9)
        u, w = ring @ d, ring @ np.array([-d[1], d[0]])
        area = np.ptp(u) * np.ptp(w)
        if best is None or area < best[0] - 1e-9:
            best = area, d, u, w
    area, d, u, w = best
    low, high = v[:, 1].min(), v[:, 1].max()
    if ConvexHull(v).volume < .94 * area * (high - low):
        return None
    c = d * (u.min() + u.max()) / 2 + np.array([-d[1], d[0]]) * (w.min() + w.max()) / 2
    return [[round(float(c[0]), 3), round(float(low + high) / 2, 3), round(float(c[1]), 3)], [round(float(np.ptp(u)), 3), round(float(high - low), 3), round(float(np.ptp(w)), 3)], round(-math.degrees(math.atan2(d[1], d[0])), 2)]


def bitmap(groups):
    """若干组「格 × 64 + 层」合成每格一个 64 位掩码。"""
    ids = np.unique(np.concatenate(groups)) if groups else np.zeros(0, 'i8')
    page = np.zeros(audit.NX * audit.NZ, 'u8')
    if len(ids):
        cell = ids // 64
        first = np.flatnonzero(np.r_[True, np.diff(cell) != 0])
        page[cell[first]] = np.bitwise_or.reduceat(np.uint64(1) << (ids % 64).astype('u8'), first)
    return page


def scene(source):
    if source.suffix == '.pkl':
        solids, looks = pickle.loads(source.read_bytes())
        return [(p, t.astype('f8')) for p, t in solids], [(p, m, k, t.astype('f8')) for p, m, k, t in looks]
    return audit.load(source)


def low_cover(points, H, R, solid):
    """半人高（离旁边站的地方 0.8–1.4 米）、顶上又没压着别的东西：能趴在后面越过去开枪，名字里带 Low，进图时按半掩体登记。"""
    v = np.array(points, float)
    top = v[:, 1].max()
    c = np.unique(audit.fill(faces(points)) // 64)
    if not len(c) or max(np.ptp(v[:, 0]), np.ptp(v[:, 2])) > 8 or np.ptp(v[:, 1]) < .8:
        return False   # 运行时从这一件自己的底往上量，太薄的登记不上（Utilities/RaidHalfCover.cs）
    if ((solid[c] & audit.band(np.full(len(c), top + .1), np.full(len(c), top + .9))) != 0).mean() > .15:
        return False
    x, z = c % audit.NX, c // audit.NX
    page = np.zeros((audit.NZ, audit.NX), bool)
    page[max(0, z.min() - 6):z.max() + 7, max(0, x.min() - 6):x.max() + 7] = True
    ring = np.flatnonzero(page.ravel())
    under = np.where(R[:, ring] & (H[:, ring] < top - .3), H[:, ring], -np.inf).max(0)   # 每格里比它低的最高一层
    under = under[np.isfinite(under)]
    return len(under) > 0 and .8 <= top - float(np.median(under)) <= 1.4


# 躺在滩上的矮东西：比一步还矮，走得过去，上面那几遍只管挡人的，就略过了，可脚会没进去十几二十厘米。
# 沉船的龙骨板、缆绳、船壳底和埋着它的沙堆，暗渠口的底板
LYING = re.compile(r'/SET_shipwreck/Mesh_11[34]\.|/SET_culvert/Mesh_80\.|/VIS_Sand/Sand_SET_shipwreck$')


def lying(looks, H, R, everything, tile=.8):
    """看得见的顶面高出脚 8 厘米以上的，垫一层矮碰撞。整块是凸的一件立一个；船壳底那样弯的，一格一格立。"""
    room, made = Room(H, R, everything), {}
    for path, _, _, tri in looks:
        if not LYING.search(path):
            continue
        for part in islands(tri):
            flat = part[audit.upright(part) > .5]
            if not len(flat):
                continue
            p, _ = audit.sprinkle(flat, .05)
            c, ok = audit.cells(p)
            p, c = p[ok], c[ok]
            feet = np.where(R[:, c] & (H[:, c] < p[:, 1] + .02) & (H[:, c] > p[:, 1] - .4), H[:, c], -np.inf).max(0)
            sunk = p[:, 1] - feet > .08
            sunk &= np.isfinite(feet)
            if len(np.unique(c[sunk])) * audit.CELL ** 2 < .1:
                continue
            low, high = float(feet[sunk].min()) - .3, float(feet[sunk].max()) + .4
            part = clip(part, 1, -1e9, high)
            shapes = [part]
            if room.eaten(part.reshape(-1, 3), bitmap([audit.fill(part)])) >= .06:
                shapes, at = [], np.floor((p[sunk][:, [0, 2]] - part.min((0, 1))[[0, 2]]) / tile).astype(int)
                for (i, j), many in Counter(map(tuple, at)).items():
                    piece, (x, z) = part, part.min((0, 1))[[0, 2]] + np.array([i, j]) * tile
                    for axis, a in ((0, x), (2, z)):
                        piece = clip(piece, axis, a, a + tile) if len(piece) else piece
                    if len(piece) and many >= 40:
                        shapes.append(piece)
            for q in shapes:
                v = q.reshape(-1, 3)
                made['Prop_Fit_Lying_%02d' % len(made)] = hull(np.concatenate([v, v * [1, 0, 1] + [0, low, 0]]))[0].tolist()
    return made


def settle(layout, looks):
    """{种类: {第几件: [x, y, z, 法线 x, y, z]}}：脚下起伏超过 6 厘米、又是放在地上的（不是甲板上的）才动，陡过 40 度的不动。TidegateBuilder.BuildScatter 照这个摆。"""
    land = np.concatenate([t for p, _, _, t in looks if 'VIS_terrain' in p])
    low, high = land.min(1), land.max(1)
    out = {}
    for kind, reach in SETTLE.items():
        for n, spot in enumerate(layout['instances'].get(kind, ())):
            x, y, z = spot[0], spot[1], -spot[2]
            t = land[(high[:, 0] > x - reach) & (low[:, 0] < x + reach) & (high[:, 2] > z - reach) & (low[:, 2] < z + reach)]
            if not len(t):
                continue
            a, b, c = t[:, 0], t[:, 1], t[:, 2]
            d = (b[:, 2] - c[:, 2]) * (a[:, 0] - c[:, 0]) + (c[:, 0] - b[:, 0]) * (a[:, 2] - c[:, 2])
            fine = np.abs(d) > 1e-9
            a, b, c, d = a[fine], b[fine], c[fine], d[fine]
            rows = []
            for u, v in ((i * reach / 3, j * reach / 3) for i in range(-3, 4) for j in range(-3, 4) if i * i + j * j <= 10):
                p = ((b[:, 2] - c[:, 2]) * (x + u - c[:, 0]) + (c[:, 0] - b[:, 0]) * (z + v - c[:, 2])) / d
                q = ((c[:, 2] - a[:, 2]) * (x + u - c[:, 0]) + (a[:, 0] - c[:, 0]) * (z + v - c[:, 2])) / d
                on = (p > -1e-6) & (q > -1e-6) & (p + q < 1 + 1e-6)
                if on.any():
                    rows.append((u, v, (p * a[:, 1] + q * b[:, 1] + (1 - p - q) * c[:, 1])[on].max()))
            rows = np.array(rows)
            if len(rows) < 12 or np.ptp(rows[:, 2]) < .06:
                continue
            (du, dv, at), *_ = np.linalg.lstsq(np.c_[rows[:, :2], np.ones(len(rows))], rows[:, 2], rcond=None)
            if abs(at - y) > .7 or math.hypot(du, dv) > .84:
                continue
            up = np.array([-du, 1., -dv]) / math.sqrt(du * du + dv * dv + 1)
            out.setdefault(kind, {})[str(n)] = [round(float(q), 4) for q in (x, at - .01, z, *up)]
    return out


def settled(layout, looks, moves):
    """把上面那张表用到看得见的模型上，碰撞就能照摆好以后的样子拟合。拿新包重跑时里头的已经摆好了，按整件量：转回去更扁的就是摆过了。"""
    whose, tall, away = {}, {}, {}
    for page, (path, _, _, tri) in enumerate(looks):
        kind = re.search(r'/Scatter_([A-Za-z0-9]+)_PROTO', path)
        kind = kind.group(1) if kind else 'netPile' if re.search(r'/DockGear_(Net|Floats|Rope)_', path) else None   # 渔网堆由 TidegateDockGear 摆，和浮子堆合在同一张网格里
        if kind not in moves:
            continue
        spots = np.array([[q[0], q[1], -q[2]] for q in layout['instances'][kind]])
        apart = ((tri.mean(1)[:, None, [0, 2]] - spots[None, :, [0, 2]]) ** 2).sum(2)
        own = np.argmin(apart, 1)
        for n, (x, y, z, *up) in moves[kind].items():
            mine = own == int(n)
            if kind == 'netPile':   # 离得远的是别的浮子堆；已经摆到新地方的也认
                mine &= np.minimum(apart[:, int(n)], ((tri.mean(1)[:, [0, 2]] - [x, z]) ** 2).sum(1)) < 1.8 ** 2
            if not mine.any():
                continue
            axis = np.array([up[2], 0, -up[0]])   # 竖直朝上转到法线的最短转法
            skew = np.array([[0, -axis[2], axis[1]], [axis[2], 0, -axis[0]], [-axis[1], axis[0], 0]])
            turn, to = np.eye(3) + skew + skew @ skew / (1 + up[1]), np.array([x, y, z])
            whose.setdefault(page, []).append((mine, (kind, n), spots[int(n)], turn, to))
            asis, back = tri[mine][:, :, 1] - y, ((tri[mine] - to) @ turn)[:, :, 1]
            tall.setdefault((kind, n), []).append((asis.min(), asis.max(), back.min(), back.max()))
            if math.hypot(x - spots[int(n)][0], z - spots[int(n)][2]) > .3:   # 挪了地方的看离哪头近，不看扁不扁
                away.setdefault((kind, n), []).append([np.hypot(*(tri[mine].mean((0, 1)) - p)[[0, 2]]) for p in (to, spots[int(n)])])
    tall = {k: np.array(v) for k, v in tall.items()}
    laid = {k for k, v in tall.items() if v[:, 3].max() - v[:, 2].min() < v[:, 1].max() - v[:, 0].min()}
    for k, v in away.items():
        (laid.add if np.mean(v, 0)[0] < np.mean(v, 0)[1] else laid.discard)(k)
    done = []
    for page, (path, material, shader, tri) in enumerate(looks):
        if page in whose:
            tri = tri.copy()
            for mine, key, spot, turn, to in whose[page]:
                if key not in laid:
                    tri[mine] = (tri[mine] - spot) @ turn.T + to
        done.append((path, material, shader, tri))
    return done


def laid_boxes(layout, moves):
    """摆平的散件里带着旧方盒的（作者台账里的、进图时代码按表补的），盒子跟着模型一起倾斜挪位。
    名字不变：TidegateBuildingCollision.RestoreMissingParts 看见包里已经有这个名字的盒子，就不会再按旧位置补一只。"""
    book = {}
    for b in json.loads((ROOT / 'ArtSource/Tidegate/collision_boxes.json').read_text(encoding='utf-8'))['Obb']:
        (x, y, z), size = b['center'], b['size']
        book['COL_Prop_O_' + b['id']] = [x, y, -z], size, -math.degrees(b['yaw'])   # 台账是 three.js 坐标，换算和 TidegateBuilder.BuildBoxes 一致
    for name, center, size, yaw in audit.missing_parts():
        book[name] = center, size, yaw
    out = []
    for kind, rows in moves.items():
        for n, (x, y, z, *up) in rows.items():
            name = 'COL_Prop_O_%s_%s' % (kind, n)
            if name not in book or name in DROP:   # 换成贴着模型拟合的那几只不用再摆旧盒
                continue
            center, size, yaw = book[name]
            q = layout['instances'][kind][int(n)]
            axis = np.cross([0, 1, 0], up)
            tilt = Rotation.from_rotvec(axis / max(np.linalg.norm(axis), 1e-9) * math.acos(min(1, up[1])))
            at = tilt.apply(np.array(center) - [q[0], q[1], -q[2]]) + [x, y, z]
            turn = tilt * Rotation.from_euler('y', yaw, degrees=True)
            out.append(dict(name=name, center=[round(float(v), 4) for v in at], size=[round(float(v), 4) for v in size], turn=[round(float(v), 6) for v in turn.as_quat()]))
    return out


def laid_solid(row):
    v = Rotation.from_quat(row['turn']).apply(audit.BOX * row['size']) + row['center']
    return '/TidegateWorld/Collision/COL_Objects/' + row['name'], v[audit.FACES].astype('f8')


def ramps():
    """石阶和码头踏步的斜面：[x0, x1, z0, z1, 哪根轴, 低头的坐标和高, 高头的坐标和高]，高是各级踏面的平均。导航按一米格子看不出台阶，照这个铺。"""
    s, q = STOOP, QUAY
    out = [[s['toe'], s['head'], s['z'] - s['half'] + s['cheek'], s['z'] + s['half'] - s['cheek'], 'x', s['head'] - s['steps'] * s['tread'], s['top'] - (s['steps'] + .5) * s['rise'], s['head'], s['top'] - .5 * s['rise']],
           [s['head'], s['wall'], s['z'] - s['half'], s['z'] + s['half'], 'x', s['head'], s['top'], s['wall'], s['top']]]
    m = MOUTH
    out.append([*m['x'], m['z'], m['z'] + m['tread'] * m['steps'], 'z', m['z'] + m['tread'] * m['steps'], m['top'] - (m['steps'] + .5) * m['rise'], m['z'], m['top'] - .5 * m['rise']])
    rise, foot = 1.65 / q['steps'], q['head'] - q['steps'] * q['tread']
    for c in sorted(q['flights']):
        out.append([c - q['half'], c + q['half'], foot, q['head'], 'z', foot, q['top'] - (q['steps'] - .5) * rise, q['head'], q['top'] + .5 * rise])
    return [[round(v, 3) if not isinstance(v, str) else v for v in row] for row in out]


def no_stand(H, R, W):
    """导航面按一米格子认障碍，栏杆外沿、沙包墙、甲板上的机座、陡过 45 度的岸坡它看不出来：导航说能走、人却过不去的地方，按片写给导航面去挖。"""
    import shapely
    import build_tidegate_navigation as nav
    args = argparse.Namespace(max_depth=0.5, cliff=0.65, clearance=0.4)
    grid = nav.Grid(nav.DEFAULT_SRC)
    grid.no_stand = shapely.Polygon()
    walkable, _, cliffs, _ = nav.classify(grid, args)
    region = nav.mask_polygon(grid, walkable).buffer(-args.clearance, join_style='mitre', mitre_limit=2.0)
    if cliffs:
        region = region.difference(shapely.union_all([shapely.LineString(c) for c in cliffs]).buffer(args.clearance, quad_segs=2))
    region = region.difference(grid.sides.buffer(nav.SIDE, quad_segs=1, cap_style='flat'))
    x, z = np.meshgrid(audit.X0 + (np.arange(audit.NX) + .5) * audit.CELL, audit.Z0 + (np.arange(audit.NZ) + .5) * audit.CELL)
    inside = shapely.contains_xy(region, x.ravel(), -z.ravel())
    i, j = np.floor(x.ravel() - grid.OX).astype(int), np.floor(-z.ravel() - grid.OZ).astype(int)
    ok = (i >= 0) & (i < grid.W) & (j >= 0) & (j < grid.H)
    level = np.full(len(i), np.nan)
    level[ok] = grid.h[j[ok], i[ok]]
    holes = []
    # 出网格时边线会化简，往外能差一格，所以除了核对那边的判据，四十厘米宽、一米六长的也挖；窄的往外多挖一格，免得擦着坎还连着
    broad, thin = audit.severed(inside, level, H, R, W)
    broad |= audit.severed(inside, level, H, R, W, .4, .6, 1.6)[0]
    bad, trap = (inside & ~audit.standing(level, H, R, W)).reshape(audit.NZ, audit.NX), np.zeros((audit.NZ, audit.NX), bool)
    for kind, _, p, _, _ in audit.spots(json.loads((ROOT / 'ArtSource/Tidegate/export/tidegate_layout.json').read_text(encoding='utf-8'))):
        if kind in ('enemies', 'waypoints'):   # 敌人先吸到离点位最近的寻路面：那一点要是在实物里头，他会一直往里顶
            near = np.hypot(x - p[0], z - p[2]) < 1.5
            c = np.flatnonzero((inside & near.ravel()))
            if len(c) and bad.ravel()[c[np.argmin(np.hypot(x.ravel()[c] - p[0], z.ravel()[c] - p[2]))]]:
                trap |= bad & near
    return carved(broad, 0) + carved(thin | trap, 1)


def carved(page, grow):
    """一片片格子变成给寻路面去挖的多边形。"""
    import shapely
    import build_tidegate_navigation as nav
    holes = []
    if grow:
        page = ndimage.binary_dilation(page, np.ones((3, 3)))
    label, _ = ndimage.label(page)
    for n, box in enumerate(ndimage.find_objects(label), 1):
        jj, ii = np.nonzero(label[box] == n)
        shape = shapely.union_all(shapely.box(ii, jj, ii + 1, jj + 1))   # 先按格子数算，小数坐标拼不严会碎成一地
        wide = shapely.convex_hull(shape)
        for q in nav.polygons(wide if wide.area < shape.area * 1.2 else shape):
            holes.append([[round(audit.X0 + (box[1].start + a) * audit.CELL, 2), round(audit.Z0 + (box[0].start + b) * audit.CELL, 2)]
                          for a, b in shapely.simplify(q, 1.5).exterior.coords[:-1]])
    return holes


def write(data):
    OUT.write_text(json.dumps(data, ensure_ascii=False, separators=(',', ':')) + '\n', 'utf-8', newline='\n')


# 寻路面贴着边沿铺的两小条：替身实走会从沿上滑下去半截，卡住。海堤西南角路缘头上、运河西岸北段
EDGES = [[[35.0, -24.4], [36.5, -24.4], [36.5, -23.9], [36.0, -23.35], [36.0, -22.95], [35.0, -22.95]], [[26.85, 64.6], [27.6, 64.6], [27.6, 66.9], [26.85, 66.9]]]


def carve(data, H, R, W):
    """写好挖空的片，照着真出一遍寻路面；核对还挑得出人过不去的片，就补进去再出，直到挑不出来。"""
    import contextlib
    import io
    import os
    import tempfile
    import build_tidegate_navigation as nav
    write(data)   # 寻路面那边要先读到这些件，才知道还差哪几处
    data['noStand'] = no_stand(H, R, W) + EDGES
    trial = Path(tempfile.gettempdir()) / ('tidegate_nav_%d.json' % os.getpid())
    for turn in range(5):
        write(data)
        argv, sys.argv = sys.argv, ['nav', '--out', str(trial)]
        try:
            with contextlib.redirect_stdout(io.StringIO()):
                if nav.main():
                    raise SystemExit('寻路面没出来，单独跑 build_tidegate_navigation.py --check 看原因')
        finally:
            sys.argv = argv
        level = audit.mesh_level(json.loads(trial.read_text(encoding='utf-8')))
        broad, thin = audit.severed(np.isfinite(level), level, H, R, W)
        if not (broad | thin).any():
            break
        data['noStand'] += carved(broad | thin, 1)
    trial.unlink()
    print('寻路面试出 %d 遍，挖空 %d 片、%d 个顶点' % (turn + 1, len(data['noStand']), sum(len(q) for q in data['noStand'])))
    if (broad | thin).any():
        raise SystemExit('还有人过不去的片没挖干净')


def hard(path, material, shader):
    kind = shader.split('/')[-1]
    if kind in ('Water', 'Beam', 'Spill') or 'VIS_terrain' in path:
        return False
    return material == 'TG_Bark' or not (audit.SOFT.search(path) or audit.SOFT_MATERIAL.search(material))


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('source', type=Path)
    parser.add_argument('--baseline', type=Path, help='存 / 取原碰撞走得到的范围，用来比路线有没有变')
    parser.add_argument('--map', type=Path)
    args = parser.parse_args()
    solids, looks = scene(args.source)
    solids += audit.restored(solids)   # 进图时运行时会按表补上的那些（沙包墙、柜台、墙角），也是挡人的
    layout = json.loads((ROOT / 'ArtSource/Tidegate/export/tidegate_layout.json').read_text(encoding='utf-8'))
    spawn = layout['spawn']
    start = np.array([spawn['x'], spawn.get('y', 0.), -spawn['z']] if isinstance(spawn, dict) else [spawn[0], spawn[1] if len(spawn) > 2 else 0., -spawn[-1]], float)
    moves = settle(layout, looks)
    for kind, rows in MOVED.items():
        moves.setdefault(kind, {}).update(rows)
    looks = settled(layout, looks, moves)
    leaning = laid_boxes(layout, moves)
    moved = {row['name'] for row in leaning}
    solids = [(p, t) for p, t in solids if p.split('/')[-1] not in moved] + [laid_solid(row) for row in leaning]
    old = None
    if args.baseline and args.baseline.exists():
        old = np.load(args.baseline)['R']
    elif args.baseline:
        H, R, *_ = audit.walk(solids, start)
        old = R.any(0)
        np.savez_compressed(args.baseline, R=old)
        print('原碰撞走得到 %.1f 平方米' % (old.sum() * audit.CELL ** 2), flush=True)
    gone = set(DROP)
    kept = [(p, t) for p, t in solids if p.split('/')[-1] not in gone and '_Fit_' not in p.split('/')[-1]]
    lost = gone - {p.split('/')[-1] for p, _ in solids}
    if lost and not any('_Fit_' in p for p, _ in solids):
        raise SystemExit('旧方盒的编号变了，对不上：%s' % sorted(lost)[:6])
    plan = planned()
    plan.update(wholes(looks))
    plan.update(fixtures(looks))
    plan.update(snug(looks))
    fit = {}
    seen = [(p, m, k, t) for p, m, k, t in looks if hard(p, m, k) and not GONE.search(p) and not SKIP.search(p)]
    began = time.time()
    blocks = []  # 每件：来源名字、三角形、占位
    for path, material, _, tri in seen:
        tri = audit.near(tri)
        parts = islands(tri) if len(tri) else []
        for part in [q for one in parts for q in ends(one)] if path.endswith('/Culvert_Bore') else parts:
            lo, hi = part.reshape(-1, 3).min(0), part.reshape(-1, 3).max(0)
            if '/SET_seawall_' in path and hi[0] - lo[0] > 15 and abs(lo[1] - 1.6) < .02 and hi[1] - lo[1] < .3 and hi[2] - lo[2] < .5:
                continue   # 旧的整条路缘，换成 KERBS
            if '/SET_quay_edge' in path and (max(hi[0] - lo[0], hi[2] - lo[2]) > 8.5 or hi[2] < -39.7 and hi[0] - lo[0] < 2 and any(
                    hi[0] > c - QUAY['half'] - QUAY['cheek'] and lo[0] < c + QUAY['half'] + QUAY['cheek'] for c in QUAY['flights'])):
                continue   # 旧岸壁通长的条、踏步口上的护舷，TidegateQuay.cs 按同一条规矩拆
            blocks.append((path.split('/Visual/')[-1], part, audit.fill(part)))
    everything = bitmap([ids for _, _, ids in blocks] + [audit.fill(faces(v)) for v in plan.values()])
    print('看得见的硬块 %d 个（%.0f 秒）' % (len(blocks), time.time() - began), flush=True)
    done, counts = set(), Counter()
    for turn in range(4):
        now = kept + [('COL_' + n, faces(v)) for n, v in plan.items()] + [('COL_' + n, faces(v)) for n, v in fit.items()]
        H, R, free, W, who = audit.walk(now, start)
        U, T = (np.concatenate(q) for q in zip((H, R), audit.afloat(now, H, R)))   # 走着的、游着的合在一起看：涨潮时人浮着，碰到的是船壳上半截
        body = audit.bodies(U, T)
        floor = np.full(audit.NX * audit.NZ, np.inf, 'f4'); roof = np.full(audit.NX * audit.NZ, -np.inf, 'f4')
        for h, on in zip(U, T):
            floor[on] = np.minimum(floor[on], h[on]); roof[on] = np.maximum(roof[on], h[on])
        deep, room = audit.spread(body, audit.BODY - .12), Room(U, T, everything)
        touched = lambda ids: np.unique(ids[(deep[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1) != 0] // 64)
        added = 0
        for n, (name, tri, ids) in enumerate(blocks):
            if n in done:
                continue
            cells = touched(ids)
            if len(cells) * audit.CELL ** 2 < .04:
                continue
            done.add(n)
            # 只取旁边站得住人的那一段高度：从脚下到头顶
            x, z = cells % audit.NX, cells // audit.NX
            box = slice(max(0, z.min() - 4), z.max() + 5), slice(max(0, x.min() - 4), x.max() + 5)
            f = floor.reshape(audit.NZ, audit.NX)[box]; r = roof.reshape(audit.NZ, audit.NX)[box]
            low = float(f[np.isfinite(f)].min()) - .15; high = float(r[np.isfinite(r)].max()) + audit.TALL + .1
            part = clip(tri, 1, low, high)
            if not len(part):
                continue
            bits = bitmap([ids])
            for q in pieces(part, room, bits):
                if len(touched(audit.fill(q))) * audit.CELL ** 2 < .02:
                    continue   # 切下来的这块谁也碰不到：脚底下的板、泥里的根
                v = hull(q.reshape(-1, 3))[0]
                label = re.sub(r'\W+', '_', name.split('/', 1)[-1])
                fit['Prop_Fit_%s_%03d' % (label[-40:].strip('_'), len(fit))] = v.tolist()
                counts[name] += 1
                added += 1
        print('第 %d 遍：补 %d 件，累计 %d；走得到 %.1f 平方米（%.0f 秒）' % (turn + 1, added, len(fit), R.any(0).sum() * audit.CELL ** 2, time.time() - began), flush=True)
        if not added:
            break
    fit.update(lying(looks, H, R, everything))
    now = kept + [('COL_' + n, faces(v)) for n, v in plan.items()] + [('COL_' + n, faces(v)) for n, v in fit.items()]
    H, R, free, W, who = audit.walk(now, start)
    print('躺在脚边的矮东西垫 %d 件；走得到 %.1f 平方米（%.0f 秒）' % (sum('_Lying_' in n for n in fit), R.any(0).sum() * audit.CELL ** 2, time.time() - began), flush=True)
    print('件数最多的：' + '，'.join('%s %d' % (n[-34:], c) for n, c in counts.most_common(12)))
    new = R.any(0)
    if old is not None:
        for title, flags in (('原来能到、现在不能', old & ~new), ('原来不能到、现在能', new & ~old)):
            # 贴着实物让出来的一圈不算，削掉 0.25 米以后还剩的才是路线变了
            page = ndimage.binary_opening(flags.reshape(audit.NZ, audit.NX), np.ones((5, 5)))
            found, _ = audit.blobs(page.ravel(), .3)
            print('%s：%d 处' % (title, len(found)))
            for a, x, z, _, box in found[:40]:
                print('   %6.2f 平方米 (%.1f, %.1f)  %.1f × %.1f' % (a, x, z, (box[1].stop - box[1].start) * .1, (box[0].stop - box[0].start) * .1))
    made, solid = [], np.zeros(audit.NX * audit.NZ, 'u8')
    for _, tri in now:
        ids = audit.fill(tri)
        np.bitwise_or.at(solid, ids // 64, np.uint64(1) << (ids % 64).astype('u8'))
    low = 0
    for group in (plan, fit):
        for name, points in group.items():
            v, f, _ = hull(np.array(points, float))
            if not volume(v[np.array(f)]) < 0 < volume(faces(points)):
                raise SystemExit('%s 的朝向不对：写给 Unity 的要顺时针，自己走格用的要逆时针' % name)
            box = boxed(v)
            if name.startswith('Prop_Fit_') and low_cover(points, H, R, solid):
                name = 'Prop_Fit_Low_' + name[9:]; low += 1
            made.append(dict(name='COL_' + name, box=box) if box else dict(name='COL_' + name, points=v.tolist(), triangles=[int(i) for t in f for i in t]))
    data = dict(ramps=ramps(), note='tools/build_tidegate_solids.py 生成，别手改；Unity 坐标，每件是一个盒子 [中心, 尺寸, 朝向度]，或一个凸多面体（顶点和朝外的三角形）', drop=DROP,
                plan=dict(yard=YARD, light=LIGHT, quay=QUAY, kerbs=KERBS, kerb=KERB, stoop=STOOP, mouth=MOUTH, settle=moves, valves=VALVES, landing=LANDING, well=dict(half=WELL, top=WELL_TOP)), laid=leaning, solids=made)
    carve(data, H, R, W)
    print('半人高的 %d 件；导航要另外挖掉的 %d 片：%s' % (low, len(data['noStand']), '，'.join('(%.0f, %.0f)' % tuple(np.mean(q, 0)) for q in data['noStand'])))
    print('写出 %s：%d 件（人定 %d、网格 %d；其中盒子 %d），%d 字节，共 %.0f 秒' % (OUT.name, len(made), len(plan), len(fit), sum('box' in m for m in made), OUT.stat().st_size, time.time() - began))
    if args.map:
        from PIL import Image
        img = np.full((audit.NX * audit.NZ, 3), 30, 'u1')
        img[np.isfinite(H[0])] = 60
        img[new] = (95, 120, 105)
        if old is not None:
            img[old & ~new] = (230, 90, 60); img[new & ~old] = (90, 170, 255)
        for n, v in list(plan.items()) + list(fit.items()):
            c = np.unique(audit.fill(faces(v)) // 64)
            img[c] = (250, 220, 120) if n in plan else (255, 255, 255)
        Image.fromarray(img.reshape(audit.NZ, audit.NX, 3)[::-1]).save(args.map)
    return 0


if __name__ == '__main__':
    sys.exit(main())
