# -*- coding: utf-8 -*-
"""潮闸镇最终包的离线核对：看得见的模型对碰撞。不开游戏，约一分钟，结果和机器忙不忙无关（L2）。

  python -X utf8 tools/audit_tidegate_clearance.py <场景包> [--report 输出.json] [--map 输出.png] [--list]

把碰撞和可见网格都撒成 0.1 米一格的点，按人的尺寸（半径 0.3、能迈 0.25、高 1.45，坡陡过 45 度就上不去）从出生点走遍全图（潮水退到最低、泻湖放干，陡坡只能往下滑），再查十二样：
  穿过    走得到的地方，身体会插进看得见的硬实物 0.12 米以上；
  游进去  同上，换成浮在水面上的人：海面涨满、落到底、泻湖满着各游一遍；
  空气墙  被碰撞挡住，可离身体 0.45 米以内看不见任何东西；
  踩空    脚下有碰撞、附近却没有看得见的地面；
  脚陷    看得见的地面比脚底高 0.12 米以上；悬空则相反；
  凭空挡  单独一件碰撞，人碰得到，它旁边和里头却一点看得见的都没有；
  比模型胖 单独一件碰撞，人碰得到的地方离最近的看得见的东西两成米以上（换过模型、碰撞还是旧的）；
  进不了门 从屋外两米多朝门里直走，左中右三条线全被顶住（绕到边上才上得去的门槛也算）；
  到不了  箱子、阀门、撤离点、灯塔、地名、刷怪点、巡逻点旁边没有走得到的落脚处（敌人的点位另外要落在导航面上）；
  踏步    碰撞做成一级一级的台阶（掉帧时迈不上去，该铺斜面）；
  导航    导航面说能走、人却过不去：身子放不进、坡太陡，连成 0.5 平方米、1.35 米长以上的一片；或者一道窄坎、一段栏杆把两边隔断。
叶子、布、绳、水、光和贴纸不算硬实物。运行时才摆出来的船、吊货、浮筒不在里面。

运行时按 Tidegate/TidegateBuildingCollision.cs 的表补上去的碰撞件也算进来。

查不出的：门、机关、敌人这些运行时生成的东西，斜着贴墙走的走走停停，涨落途中半高不低的水面。
出新包以后跑一次 --report ArtSource/Tidegate/tidegate_clearance.json，tests/TidegateClearancePropertyTest.py 认这份结果。
"""
import argparse
import hashlib
import json
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage
from scipy.spatial.transform import Rotation

ROOT = Path(__file__).resolve().parent.parent
CELL, RISE, BODY, STEP, TALL = 0.1, 0.125, 0.30, 0.25, 1.45   # 后三个是主角 CharacterMovement 的实测：半径 0.3、台阶 0.25、身高按连帽算
CLIMB = 0.705                                    # 脚下法线的竖直分量，低于它（陡过 45 度）站不住
SHIN = 0.45                                      # 胶囊底是圆的，小腿以下收进去：这一截只算半个身子宽，踏步才上得去
WATER = (.45, -1.5, .62)                         # 海面涨到头、落到底，泻湖满着；游着的人脚在水面下半米（官方 UpdateSwim）
X0, Z0, NX, NZ = -90.03, -70.03, 1801, 1401      # 可玩区，和 TidegateWorld.PlayArea 一致。错开三厘米：墙面、窗台多半落在整分米上，格子线压着它们时读数会跟着浮点尾数跳
Y0 = -3.6                                        # 64 层，每层 0.125 米，到 4.4 米
SOFT = re.compile(r'/VIS_(Flora|Fx|Banners|Water)(/|$)|Rope|Cable|Wire|Net\b|Creeper|Greens|Laundry|Cloth|Tarp|Curtain|Flag|Halo|Beam|Spill|Grass|Reed|Puddle|Decal', re.I)
SOFT_MATERIAL = re.compile(r'Leaf|Flora|Reed|Grass|Rope|Cable|Decal|Water|Beam|Spill|Halo|Glow|Cloth|Banner|Net$', re.I)


def node(ref, cache):
    """世界矩阵、路径、在层级里是不是亮着。"""
    if not ref:
        return np.eye(4), '', True
    obj = ref.deref()
    key = obj.assets_file.name, obj.path_id
    if key not in cache:
        t = obj.read()
        parent, name, alive = node(t.m_Father, cache)
        go = t.m_GameObject.read()
        p, q, s = t.m_LocalPosition, t.m_LocalRotation, t.m_LocalScale
        m = np.eye(4)
        m[:3, :3] = Rotation.from_quat([q.x, q.y, q.z, q.w]).as_matrix() * [s.x, s.y, s.z]
        m[:3, 3] = (p.x, p.y, p.z)
        cache[key] = parent @ m, name + '/' + go.m_Name, alive and bool(go.m_IsActive)
    return cache[key]


BOX = np.array([[-1, -1, -1], [1, -1, -1], [1, 1, -1], [-1, 1, -1], [-1, -1, 1], [1, -1, 1], [1, 1, 1], [-1, 1, 1]]) * .5
FACES = np.array([[0, 2, 1], [0, 3, 2], [4, 5, 6], [4, 6, 7], [0, 1, 5], [0, 5, 4], [3, 7, 6], [3, 6, 2], [0, 4, 7], [0, 7, 3], [1, 2, 6], [1, 6, 5]])


def outward(tri):
    """凸的网格碰撞，物理引擎只拿顶点重新包一遍，三角形朝哪边都一样挡人、一样能站；这里认地面要看朝向，先统一摆成朝外。"""
    return tri[:, ::-1] if np.einsum('ij,ij->', tri[:, 0], np.cross(tri[:, 1], tri[:, 2])) < 0 else tri


def load(bundle):
    # 只有实包校验需要 UnityPy，源码检查直接使用构造的碰撞体。
    import UnityPy
    from UnityPy.helpers.MeshHelper import MeshHandler

    env = UnityPy.load(str(bundle))
    nodes, meshes, solids, looks = {}, {}, [], []

    def mesh(ref):
        key = ref.deref().assets_file.name, ref.path_id
        if key not in meshes:
            source = ref.read()
            handler = MeshHandler(source)
            handler.process()
            meshes[key] = np.asarray(handler.m_Vertices, 'f8')[:, :3], [np.asarray(t, 'i8').reshape(-1, 3) + sub.baseVertex for t, sub in zip(handler.get_triangles(), source.m_SubMeshes)]
        return meshes[key]

    for obj in env.objects:
        kind = obj.type.name
        if kind not in ('MeshRenderer', 'BoxCollider', 'MeshCollider', 'CapsuleCollider', 'SphereCollider'):
            continue
        part = obj.read()
        if not part.m_Enabled:
            continue
        go = part.m_GameObject.read()
        parts = {p.component.type.name: p.component for p in go.m_Component}
        matrix, path, alive = node(parts['Transform'], nodes)
        if not alive:
            continue
        place = lambda p: p @ matrix[:3, :3].T + matrix[:3, 3]
        if kind == 'MeshRenderer':
            if 'MeshFilter' not in parts or '/Visual/' not in path:
                continue
            ref = parts['MeshFilter'].read().m_Mesh
            if not ref:
                continue
            points, pieces = mesh(ref)
            world = place(points)
            for tri, material in zip(pieces, part.m_Materials):
                if material and len(tri):
                    mat = material.read()
                    looks.append((path, mat.m_Name, mat.m_Shader.read().m_ParsedForm.m_Name, world[tri]))
            continue
        if part.m_IsTrigger:
            continue
        if kind == 'BoxCollider':
            c, s = part.m_Center, part.m_Size
            solids.append((path, place(BOX * [s.x, s.y, s.z] + [c.x, c.y, c.z])[FACES]))
        elif kind == 'MeshCollider':
            if part.m_Mesh:
                points, pieces = mesh(part.m_Mesh)
                tri = place(points)[np.concatenate(pieces)]
                solids.append((path, outward(tri) if part.m_Convex else tri))
        else:
            raise ValueError('没写过这种碰撞：%s %s' % (kind, path))
    return solids, looks


def sprinkle(tri, gap=.07):
    """把三角形撒成点。返回点和每点来自第几个三角形。"""
    e = np.stack([tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 1], tri[:, 0] - tri[:, 2]], 1)
    side = np.linalg.norm(e, axis=2)
    first = side.argmax(1)
    rows = np.arange(len(tri))
    a, b, c = tri[rows, first], tri[rows, (first + 1) % 3], tri[rows, (first + 2) % 3]
    base = np.maximum(side[rows, first], 1e-9)
    high = np.linalg.norm(np.cross(b - a, c - a), axis=1) / base
    nu, nv = np.maximum(np.ceil(base / gap), 1).astype(int), np.maximum(np.ceil(high / gap), 1).astype(int)
    points, owner = [], []
    code = nu * 100000 + nv
    order = np.argsort(code, kind='stable')
    cuts = np.flatnonzero(np.diff(code[order])) + 1
    for group in np.split(order, cuts):
        if not len(group):
            continue
        u, v = np.meshgrid(np.linspace(0, 1, nu[group[0]] + 1), np.linspace(0, 1, nv[group[0]] + 1))
        u, v = (u * (1 - v)).ravel(), v.ravel()
        for part in np.array_split(group, max(1, len(group) * len(u) // 2000000)):
            points.append((a[part, None] + (b - a)[part, None] * u[:, None] + (c - a)[part, None] * v[:, None]).reshape(-1, 3))
            owner.append(np.repeat(part, len(u)))
    return np.concatenate(points), np.concatenate(owner)


def batches(tri, gap, most=1200000):
    """按撒出来的点数分批：地形一整块撒下去，中间量要占一个多 GB。"""
    count = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / gap ** 2 + 4
    return np.split(tri, np.flatnonzero(np.diff((np.cumsum(count) // most).astype(int))) + 1)


def near(tri, low=Y0, high=Y0 + 64 * RISE):
    lo, hi = tri.min(1), tri.max(1)
    return tri[(hi[:, 0] > X0) & (lo[:, 0] < X0 + NX * CELL) & (hi[:, 2] > Z0) & (lo[:, 2] < Z0 + NZ * CELL) & (hi[:, 1] > low) & (lo[:, 1] < high)]


def cells(p):
    ix, iz = np.floor((p[:, 0] - X0) / CELL).astype('i8'), np.floor((p[:, 2] - Z0) / CELL).astype('i8')
    ok = (ix >= 0) & (ix < NX) & (iz >= 0) & (iz < NZ)
    return iz * NX + ix, ok


def upright(tri):
    n = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    return n[:, 1] / np.maximum(np.linalg.norm(n, axis=1), 1e-12)


def spread(mask, radius):
    """每格的层掩码往四周摊开 radius 米。"""
    r = int(np.floor(radius / CELL + 1e-6))
    page = mask.reshape(NZ, NX)
    out = page.copy()
    for dz in range(-r, r + 1):
        for dx in range(-r, r + 1):
            if (dx or dz) and (dx * dx + dz * dz) * CELL * CELL <= radius * radius + 1e-9:
                a = page[max(0, -dz):NZ - max(0, dz), max(0, -dx):NX - max(0, dx)]
                out[max(0, dz):NZ - max(0, -dz), max(0, dx):NX - max(0, -dx)] |= a
    return out.ravel()


def band(low, high):
    """从 low 到 high（米）之间各层的掩码。"""
    a = np.clip(np.ceil((low - Y0) / RISE), 0, 64).astype('u8')
    b = np.clip(np.floor((high - Y0) / RISE), 0, 64).astype('u8')
    full = np.uint64(0xFFFFFFFFFFFFFFFF)
    up = np.where(a >= 64, np.uint64(0), full << np.minimum(a, np.uint64(63)))
    down = np.where(b >= 64, full, (np.uint64(1) << np.minimum(b, np.uint64(63))) - np.uint64(1))
    return np.where(b > a, up & down, np.uint64(0))


def lifted(mask):
    """往上多认一层：头顶同一块板、同一根梁，碰撞和模型各自取整会差一层，不认就成了「碰得到、看不见」。"""
    return mask | (mask << np.uint64(1))


def fill(tri):
    """这些三角形占了哪些格、哪些层。"""
    tri = near(tri)
    if not len(tri):
        return np.zeros(0, 'i8')
    out = []
    for part in batches(tri, .07):
        p, _ = sprinkle(part)
        c, ok = cells(p)
        j = np.floor((p[:, 1] - Y0) / RISE).astype('i8')
        ok &= (j >= 0) & (j < 64)
        out.append(np.unique(c[ok] * 64 + j[ok]))
    return out[0] if len(out) == 1 else np.unique(np.concatenate(out))


def walk(solids, start):
    """返回每层落脚高度 H[k, 格]、走得到的 R[k, 格]、碰撞占位。"""
    solid = np.zeros(NX * NZ, 'u8')
    who = []
    tops_c, tops_y, tops_w = [], [], []
    for index, (path, raw) in enumerate(solids):
        tri = near(raw)
        if not len(tri):
            continue
        ids = fill(tri)
        np.bitwise_or.at(solid, ids // 64, np.uint64(1) << (ids % 64).astype('u8'))
        if not path.split('/')[-1].startswith('COL_Ground'):
            who.append((index, np.unique(ids // 64).astype('i4')))
        up = upright(tri)
        slope = up > (.05 if path.split('/')[-1].startswith('COL_Ground') else CLIMB)
        for part in batches(tri[slope], .06) if slope.any() else ():
            p, by = sprinkle(part, .06)
            c, ok = cells(p)
            c, y, w = c[ok], p[ok, 1], (upright(part) > CLIMB)[by[ok]]
            tier = c * 256 + np.clip((y - Y0) // .05, 0, 255).astype('i8')   # 同一格里每 5 厘米高只留最高的一点
            order = np.lexsort((-y, tier))
            order = order[np.concatenate([[True], np.diff(tier[order]) != 0])] if len(order) else order
            tops_c.append(c[order].astype('i4')); tops_y.append(y[order].astype('f4')); tops_w.append(w[order])
    c, y, w = np.concatenate(tops_c).astype('i8'), np.concatenate(tops_y), np.concatenate(tops_w)
    order = np.lexsort((-y, c))
    c, y, w = c[order], y[order], w[order]
    new = np.concatenate([[True], (np.diff(c) != 0) | (-np.diff(y) > .15)])  # 同一格里从高到低，隔 15 厘米算另一层
    c, y, w = c[new], y[new], w[new]
    rank = np.arange(len(c)) - np.maximum.accumulate(np.where(np.concatenate([[True], np.diff(c) != 0]), np.arange(len(c)), 0))
    layers = min(int(rank.max()) + 1, 8)
    H = np.full((layers, NX * NZ), np.nan, 'f4')
    keep = rank < layers
    H[rank[keep], c[keep]] = y[keep]
    W = np.zeros(H.shape, bool)
    W[rank[keep], c[keep]] = w[keep]
    wide, slim = spread(solid, BODY), spread(solid, BODY - .15)
    free = np.zeros(H.shape, bool)
    for k in range(layers):
        has = np.isfinite(H[k])
        # 半个身子宽的从脚面一直查到头顶：只查到小腿的话，两段各自取整，中间会漏掉一层薄板
        free[k, has] = ((wide[has] & band(H[k, has] + SHIN, H[k, has] + TALL)) | (slim[has] & band(H[k, has] + STEP, H[k, has] + TALL))) == 0
        if k:
            free[k] &= ~(H[k - 1] - H[k] <= STEP + RISE)   # 头顶一步以内还有一层面，脚踩的是上面那层；多让一层高，占位是按层取整的
    R = np.zeros(H.shape, bool)
    at = int((start[2] - Z0) / CELL) * NX + int((start[0] - X0) / CELL)
    k0 = int(np.nanargmin(np.abs(H[:, at] - start[1])))
    assert free[k0, at], '出生点站不住人'
    R[k0, at] = True
    cell, high, firm = np.array([at]), H[k0, [at]], W[k0, [at]]
    while len(cell):
        nc, nh, nf = [], [], []
        x, z = cell % NX, cell // NX
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ok = (x + dx >= 0) & (x + dx < NX) & (z + dz >= 0) & (z + dz < NZ)
            nc.append(cell[ok] + dz * NX + dx); nh.append(high[ok]); nf.append(firm[ok])
        nc, nh, nf = np.concatenate(nc), np.concatenate(nh), np.concatenate(nf)
        under = np.where(H[:, nc] <= nh + STEP, H[:, nc], -np.inf)  # 往前一步落在够得着的最高一层上，不会穿过桥面掉下去
        k = under.argmax(0)
        to = under[k, np.arange(len(nc))]
        go = np.isfinite(to) & free[k, nc] & ~R[k, nc] & ((nf & W[k, nc]) | (to <= nh + .02))  # 陡坡站不住：只许往下，不许往上爬
        ids = np.unique(k[go] * (NX * NZ) + nc[go])
        k, cell = ids // (NX * NZ), ids % (NX * NZ)
        R[k, cell] = True
        high, firm = H[k, cell], W[k, cell]
    return H, R, free, W, who


def filled(solids):
    """所有碰撞占着哪些层。"""
    solid = np.zeros(NX * NZ, 'u8')
    for _, raw in solids:
        ids = fill(raw)
        np.bitwise_or.at(solid, ids // 64, np.uint64(1) << (ids % 64).astype('u8'))
    return solid


def afloat(solids, H, R):
    """游得到的地方，写成和 walk 一样的两张表：三种水位各漂一遍，从走得到的水底往四周漂，只有碰撞拦得住。"""
    wide = spread(filled(solids), BODY)
    bed, high, on = np.where(np.isfinite(H), H, np.inf), [], []
    for level in WATER:
        feet = level - .5
        clear = (bed.min(0) < feet) & ((wide & band(feet, feet + TALL)) == 0)
        label = ndimage.label(clear.reshape(NZ, NX))[0].ravel()
        met = np.unique(label[clear & (R & (bed < feet)).any(0)])
        on.append(np.isin(label, met[met > 0]))
        high.append(np.where(on[-1], np.float32(feet), np.float32(np.nan)))
    return np.array(high), np.array(on)


def bodies(H, R, foot=STEP):
    """这些落脚处站着的人占着哪些层，从脚面往上 foot 米算起。"""
    body = np.zeros(NX * NZ, 'u8')
    for k in range(len(H)):
        body[R[k]] |= band(H[k, R[k]] + foot, H[k, R[k]] + TALL - .1)
    return body


def pressed(H, R, ids, by, looks, skip=np.uint64(0)):
    """站在这些地方的人，身子往外 0.18 米压进了哪些看得见的硬块：一处一行，深度是最深的那一点；skip 是不用再报的层。
    小腿那一截走格时只算半个身子宽（见 SHIN），贴着矮坎站本来就会搭上去一点，所以那一截只认身子正中压进去的。"""
    body, legs = bodies(H, R, SHIN) & ~skip, bodies(H, R) & ~skip
    deep = spread(body, BODY - .12) | legs
    hit = (deep[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1) != 0
    through = np.zeros(NX * NZ, bool)
    through[ids[hit] // 64] = True
    names, press = defaultdict(Counter), defaultdict(float)
    found, label = blobs(through, .03)
    page = label.ravel()
    away = np.full(int(hit.sum()), BODY, 'f4')   # 这一格离最近的身子中心多远
    for r in sorted({(dx * dx + dz * dz) for dx in range(3) for dz in range(3)}):
        near_enough = spread(body, r ** .5 * CELL + 1e-4) if r else body | legs
        inside = (near_enough[ids[hit] // 64] >> (ids[hit] % 64).astype('u8')) & np.uint64(1) != 0
        away[inside & (away >= BODY)] = r ** .5 * CELL
    for cell, owner, gap in zip(ids[hit] // 64, by[hit], away):
        names[page[cell]][owner] += 1
        press[page[cell]] = max(press[page[cell]], BODY - gap)
    rows = [dict(area=round(a, 2), depth=round(float(press[i]), 2), x=round(x, 1), z=round(z, 1), what=[looks[o][0].split('/Visual/')[-1] + ' | ' + looks[o][1] for o, _ in names[i].most_common(3)]) for a, x, z, i, _ in found]
    return rows, through


def blobs(flags, least):
    """一格一格的标记连成片，按面积从大到小。"""
    label, count = ndimage.label(flags.reshape(NZ, NX), np.ones((3, 3)))
    out = []
    size = np.bincount(label.ravel())
    for i, box in enumerate(ndimage.find_objects(label), 1):
        if size[i] * CELL * CELL >= least:
            z, x = np.nonzero(label[box] == i)
            out.append((size[i] * CELL * CELL, X0 + (box[1].start + x.mean()) * CELL, Z0 + (box[0].start + z.mean()) * CELL, i, box))
    out.sort(key=lambda b: -b[0])
    return out, label


def missing_parts():
    """TidegateBuildingCollision 里那张补盒表：（名字, 中心, 尺寸, 朝向度），Unity 坐标。"""
    number = r'(-?[\d.]+)f'
    rows = re.findall(r'new Part\("(\w+)", ' + ', '.join([number] * 7) + r'\)', (ROOT / 'Tidegate/TidegateBuildingCollision.cs').read_text(encoding='utf-8'))
    return [(name, [float(n) for n in v[:3]], [float(n) for n in v[3:6]], float(v[6])) for name, *v in rows]


def restored(solids):
    """TidegateBuildingCollision.RestoreMissingParts：包里没有的，运行时照表补一块盒子。"""
    have = {path.split('/')[-1] for path, _ in solids}
    return [('/TidegateWorld/Collision/COL_Objects/' + name, ((BOX * size) @ Rotation.from_euler('y', yaw, degrees=True).as_matrix().T + center)[FACES])
            for name, center, size, yaw in missing_parts() if name not in have]


def spots(layout):
    """布局里要走到跟前的点：（类别, 名字, Unity 坐标, 容许离多远, 归不归导航面管）。箱子和阀门自己占地方，人站在旁边，放宽到一米三。
    敌人生成和巡逻都先吸到最近的寻路面（TidegateEnemies.Spawn），所以布局里的点落在机座、沙堆上不要紧：从吸过去的那一点起算，半米以内要有落脚处。"""
    at = lambda p: np.array([p[0], p[1], -p[2]] if len(p) > 2 else [p[0], np.nan, -p[1]], float)
    yield 'spawn', 'PlayerSpawn', at([layout['spawn']['x'], layout['spawn'].get('y', np.nan), layout['spawn']['z']]), .3, True
    if 'lighthouse' in layout:
        yield 'lighthouse', 'Lighthouse', at([layout['lighthouse']['x'], 1.6, layout['lighthouse']['z']]), .8, True
        yield 'enemies', 'BossDigSpot', np.array([4.5, np.nan, -50.5]), .6, True  # Tidegate/TidegateEnemies.cs
        for i, (x, z) in enumerate(((82., -20.), (85., -21.), (79., -22.))):
            yield 'enemies', 'Reinforcement_%d' % i, np.array([x, np.nan, z]), .6, True  # Tidegate/TidegateDevices.cs
    for kind, near_enough, nav in (('exits', .3, False), ('containers', 1.3, False), ('valves', 1.3, False), ('pois', 2.5, False), ('enemies', .5, True)):
        for p in layout.get(kind, ()):
            yield kind, p.get('id') or p['name'], at(p['position']), near_enough, nav
    for group, points in layout.get('waypoints', {}).items():
        for i, p in enumerate(points):
            yield 'waypoints', '%s_%d' % (group, i), at(p['position'] if isinstance(p, dict) else p), .5, True


def entries(layout):
    """每扇门：（名字, 门心的 Unity x、z, 朝屋外的方向）。"""
    for b in layout.get('buildings', ()):
        x0, z0, x1, z1 = b['footprint']
        for d in b['doors']:
            x, z, ox, oz = dict(w=(x0, d[1], -1, 0), e=(x1, d[1], 1, 0), n=(d[1], z0, 0, -1), s=(d[1], z1, 0, 1))[d[0]]
            yield '%s_%s' % (b['id'], d[0]), x, -z, ox, -oz
    if 'lighthouse' in layout:
        yield 'lighthouse_w', layout['lighthouse']['x'] - 3.05, -layout['lighthouse']['z'], -1, 0


def straight(H, R, free, W, x, z, ox, oz, far=2.4, deep=1.0):
    """从门外朝里直走，一格一格地迈。走通了返回 None；顶住了返回（离门心多远, 那儿多高, 前面多高），离门心为正是还在屋外。"""
    at = lambda d: int((z + oz * d - Z0) / CELL) * NX + int((x + ox * d - X0) / CELL)
    stuck = (far, None, None)
    for begin in np.arange(far, .75, -.2):   # 远处站不了人（栏杆、深水、树）就从近一点起步
        here = [k for k in range(len(H)) if R[k, at(begin)]]
        for k in here:
            y, firm, d = float(H[k, at(begin)]), W[k, at(begin)], begin
            while True:
                d -= CELL
                if d < -deep:
                    return None
                n = at(d)
                under = np.where(H[:, n] <= y + STEP, H[:, n], -np.inf)
                j = int(under.argmax())
                if not np.isfinite(under[j]) or not free[j, n] or not (firm and W[j, n] or under[j] <= y + .02):
                    ahead = H[:, n][np.isfinite(H[:, n]) & (H[:, n] > y - .5)]
                    stuck = round(float(d), 1), round(y, 2), round(float(ahead.min()), 2) if len(ahead) else None
                    break
                y, firm = float(under[j]), W[j, n]
        if here:
            break
    return stuck


def standing(level, H, R, W):
    """这一格、寻路面这么高的地方，人站得住也走得到。"""
    return (R & W & (np.abs(np.where(np.isfinite(H), H, 1e9) - np.nan_to_num(level, nan=-1e9)) < 1.7)).any(0)


def severed(on, level, H, R, W, width=.5, area=.5, length=1.25):
    """导航面上人过不去的格子，两类：站不住或站不进去、连成半米宽一米二长以上、或者 1.4 平方米以上的一片（一根路灯柱连人让开的一圈是 1.2，绕得过去）；
    再窄的（陡坎、栏杆、两丛灌木之间的缝），把两边隔断了才算，柱子那种绕得过去的不算。"""
    inside = on.reshape(NZ, NX)
    bad = (on & ~standing(level, H, R, W)).reshape(NZ, NX)
    broad = np.zeros_like(bad)
    label, _ = ndimage.label(ndimage.binary_opening(bad, np.ones((round(width / CELL),) * 2)))
    for n, box in enumerate(ndimage.find_objects(label), 1):
        m = label[box] == n
        if m.sum() * CELL ** 2 >= area and max(m.shape) * CELL >= length or m.sum() * CELL ** 2 >= 1.4:
            broad[box] |= m
    label, _ = ndimage.label(bad, np.ones((3, 3)))
    thin = np.zeros_like(bad)
    for n, box in enumerate(ndimage.find_objects(label), 1):
        near = tuple(slice(max(0, b.start - 10), b.stop + 10) for b in box)
        mine = label[near] == n
        parts, count = ndimage.label(inside[near] & ~bad[near])
        if count < 2:
            continue
        big = np.bincount(parts.ravel())[1:] >= 20
        beside = np.unique(parts[ndimage.binary_dilation(mine, np.ones((3, 3))) & (parts > 0)])
        if sum(big[i - 1] for i in beside) >= 2:
            thin[near] |= mine
    return broad, thin


def stairs(H, R, W):
    """一级一级的踏步：站得稳的面上往上迈一级，往前半米以内又要迈一级。官方走路组件掉到十几帧时迈不上去，要铺成斜面（见 build_tidegate_solids.wedge）。"""
    firm, twice = R & W, np.zeros(NX * NZ, bool)
    for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        rise = np.zeros(NX * NZ, bool)
        for reach, page in [(1, None)] + [(n, rise) for n in range(2, 6)]:
            for k in range(len(H)) if page is None else (0,):
                c = np.flatnonzero(firm[k] if page is None else rise)
                x, z = c % NX + dx * reach, c // NX + dz * reach
                c = c[(x >= 0) & (x < NX) & (z >= 0) & (z < NZ)]
                to = c + (dz * NX + dx) * reach
                if page is None:
                    up = np.nan_to_num(H[:, to], nan=-99.) - H[k, c]
                    rise[c[((up > .12) & (up <= STEP + .01) & firm[:, to]).any(0)]] = True   # 45 度的坡一格只高一分米，不会算进来
                else:
                    twice[c[rise[to]]] = True
    return [dict(area=round(a, 2), x=round(x, 1), z=round(z, 1)) for a, x, z, _, _ in blobs(twice, .04)[0]]


def mesh_level(mesh):
    """寻路面铺到的格子，和它在那儿的高度；没铺到的是空。"""
    v, level = np.array(mesh['vertices'], float), np.full(NX * NZ, np.nan)
    for a, b, c in v[np.array(mesh['triangles'])]:
        i0, i1 = max(0, int((min(a[0], b[0], c[0]) - X0) / CELL)), min(NX, int((max(a[0], b[0], c[0]) - X0) / CELL) + 1)
        j0, j1 = max(0, int((min(a[2], b[2], c[2]) - Z0) / CELL)), min(NZ, int((max(a[2], b[2], c[2]) - Z0) / CELL) + 1)
        d = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
        if i1 <= i0 or j1 <= j0 or abs(d) < 1e-9:
            continue
        j, i = np.mgrid[j0:j1, i0:i1]
        x, z = X0 + (i + .5) * CELL - c[0], Z0 + (j + .5) * CELL - c[2]
        p, q = ((b[2] - c[2]) * x + (c[0] - b[0]) * z) / d, ((c[2] - a[2]) * x + (a[0] - c[0]) * z) / d
        inside = (p >= -1e-6) & (q >= -1e-6) & (p + q <= 1 + 1e-6)
        level[(j * NX + i)[inside]] = (p * a[1] + q * b[1] + (1 - p - q) * c[1])[inside]
    return level


def off_limits(H, R, W, mesh):
    """导航面说能走、人却过不去的地方。"""
    level, rows = mesh_level(mesh), []
    for kind, page in zip(('成片', '隔断'), severed(np.isfinite(level), level, H, R, W)):
        for a, x, z, i, box in blobs(page, .04)[0]:
            size = max(box[0].stop - box[0].start, box[1].stop - box[1].start) * CELL
            rows.append(dict(kind=kind, area=round(a, 2), x=round(x, 1), z=round(z, 1), length=round(size, 1)))
    return rows


def examine(solids, looks, layout, mesh=None):
    """逐样查一遍，返回结果和画图用的标记。mesh 是导航面，不给就不查跟它有关的两样。"""
    spawn = layout['spawn']
    start = np.array([spawn['x'], spawn.get('y', 0.), -spawn['z']] if isinstance(spawn, dict) else [spawn[0], spawn[1] if len(spawn) > 2 else 0., -spawn[-1]], float)
    H, R, free, W, who = walk(solids, start)
    result = dict(reachableSquareMetres=round(float(R.any(0).sum()) * CELL * CELL, 1), layers=len(H),
                  lowest=round(float(H[R].min()), 2), highest=round(float(H[R].max()), 2), steps=stairs(H, R, W))

    # 0. 到得了吗：离最近的落脚处多远；敌人的点位再量离导航面多远
    if mesh:
        import shapely
        v = np.array(mesh['vertices'])[:, [0, 2]]
        nav = shapely.STRtree(shapely.polygons(v[np.array(mesh['triangles'])]))
    result['unreachable'], total, farthest = [], 0, {}
    for kind, name, p, limit, on_nav in spots(layout):
        total += 1
        off = 0.
        if on_nav and mesh:
            here = shapely.Point(p[0], p[2])
            face = nav.geometries[nav.nearest(here)]
            off = float(shapely.distance(face, here))
            if kind in ('enemies', 'waypoints'):   # 他真正去的是寻路面上最近的那一点
                to = shapely.get_coordinates(shapely.shortest_line(face, here))[0]
                p = np.array([to[0], p[1], to[1]])
        i, j, r = int((p[0] - X0) / CELL), int((p[2] - Z0) / CELL), int(3.2 / CELL)
        jj, ii = np.mgrid[max(0, j - r):min(NZ, j + r + 1), max(0, i - r):min(NX, i + r + 1)]
        window = (jj * NX + ii).ravel()
        away = np.hypot(X0 + (ii.ravel() + .5) * CELL - p[0], Z0 + (jj.ravel() + .5) * CELL - p[2])
        ok = R[:, window] & (np.isnan(p[1]) | (np.abs(H[:, window] - np.nan_to_num(p[1])) < 1.3))
        gap = float(np.where(ok.any(0), away, 9.9).min())
        farthest[kind] = max(farthest.get(kind, 0.), round(gap, 2))
        if gap > limit or off > (4. if kind in ('enemies', 'waypoints') else 2.):   # 敌人那两样照 TidegateSquadPatrols.StartPatrolLeg：离寻路面四米以内都会自己走过去
            result['unreachable'].append(dict(kind=kind, name=name, x=round(p[0], 1), z=round(p[2], 1), away=round(gap, 2), offNavigation=round(off, 2)))
    result['spots'] = dict(checked=total, farthest=farthest)
    result['doors'] = []
    for name, x, z, ox, oz in entries(layout):
        lanes = [straight(H, R, free, W, x + oz * side, z + ox * side, ox, oz) for side in (0., -.3, .3)]
        if all(lanes):
            result['doors'].append(dict(name=name, x=round(x, 1), z=round(z, 1), stuck=lanes))
    if mesh:
        result['navigation'] = off_limits(H, R, W, mesh)

    # 看得见的硬实物占位，记下每格是谁
    seen, everything = np.zeros(NX * NZ, 'u8'), np.zeros(NX * NZ, 'u8')
    owners, floor_c, floor_y, floor_o = [], [], [], []
    swim, trod = afloat(solids, H, R), R.any(0)
    close = spread(bodies(H, R) | bodies(*swim), .3)   # 只有身子够得着的格子才要记是谁的，全图记下来要两个多 GB
    for index, (path, material, shader, raw) in enumerate(looks):
        kind = shader.split('/')[-1]
        if kind in ('Water', 'Beam', 'Spill'):
            continue
        tri = near(raw)
        if not len(tri):
            continue
        flat = tri[upright(tri) > .5]
        if len(flat) and 'VIS_Flora' not in path:
            for part in batches(flat, .08):
                p, _ = sprinkle(part, .08)
                c, ok = cells(p)
                ok &= trod[np.where(ok, c, 0)]
                floor_c.append(c[ok].astype('i4')); floor_y.append(p[ok, 1].astype('f4')); floor_o.append(np.full(int(ok.sum()), index, 'i4'))
        if 'VIS_terrain' not in path:
            ids = fill(tri)
            np.bitwise_or.at(everything, ids // 64, np.uint64(1) << (ids % 64).astype('u8'))
        if material != 'TG_Bark' and (SOFT.search(path) or SOFT_MATERIAL.search(material) or 'VIS_terrain' in path):
            continue
        np.bitwise_or.at(seen, ids // 64, np.uint64(1) << (ids % 64).astype('u8'))
        ids = ids[(close[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1) != 0].astype('i4')
        owners.append((ids, np.full(len(ids), index, 'i4')))
    ids, by = np.concatenate([a for a, _ in owners]), np.concatenate([b for _, b in owners])

    # 1. 穿过：人能站到的位置往外 0.18 米，已经压进实物
    result['through'], through = pressed(H, R, ids, by, looks)
    # 1b. 游着的人同样量一遍，走着已经报过的不重复
    result['swim'], _ = pressed(*swim, ids, by, looks, spread(bodies(H, R), .3))

    # 2. 空气墙：旁边那格被碰撞挡住，0.75 米内这个高度又什么都看不见。陡坡走不上去是地形，不算
    air = np.zeros(NX * NZ, bool)
    around, beside = spread(everything, .75), spread(filled(solids), BODY - .15)
    for k in range(len(H)):
        cell = np.flatnonzero(R[k])
        x, z = cell % NX, cell // NX
        blocked = np.zeros(len(cell), bool)
        for dx, dz in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            ok = (x + dx >= 0) & (x + dx < NX) & (z + dz >= 0) & (z + dz < NZ)
            n = np.where(ok, cell + dz * NX + dx, cell)
            under = np.where(H[:, n] <= H[k, cell] + STEP, H[:, n], -np.inf)
            j = under.argmax(0)
            to = under[j, np.arange(len(n))]
            edge = (to < H[k, cell] - STEP) & ((beside[n] & band(H[k, cell] + STEP, H[k, cell] + TALL)) == 0)   # 台沿：前面是往下掉，身子这么高的地方没东西拦
            blocked |= ok & np.isfinite(to) & ~free[j, n] & ~edge
        nothing = (around[cell] & band(H[k, cell] + .15, H[k, cell] + TALL)) == 0
        air[cell[blocked & nothing]] = True
    found, label = blobs(air, .08)
    result['airWalls'] = []
    for a, x, z, i, box in found:
        grown = (slice(max(0, box[0].start - 6), box[0].stop + 6), slice(max(0, box[1].start - 6), box[1].stop + 6))
        spot = np.zeros((NZ, NX), bool); spot[grown] = True
        spot = np.flatnonzero(spot.ravel())
        result['airWalls'].append(dict(area=round(a, 2), x=round(x, 1), z=round(z, 1), length=round(max(box[0].stop - box[0].start, box[1].stop - box[1].start) * CELL, 1),
                                       by=[solids[o][0].split('/')[-1] for o, c in who if np.isin(c, spot, assume_unique=True).any()][:4]))

    # 2b. 逐件看：站在旁边的人碰得到，可是碰得到的那一截往外 0.15 米、和它占的那块地方里头，都没有看得见的东西，就是凭空挡人。
    # 只算高出落脚面两成米的：东西都坐在地上，脚底那圈永远挨着看得见的地面，算进去就一件也查不出来。
    # 要看里头：网堆、杂物堆是馒头形的，方盒的侧面离斜着的堆面不止 0.15 米，人其实是撞在堆脚上
    # 2c. 比模型胖：同样只看人碰得到的那一截（迈不上去的高度往上），离最近的看得见的东西水平多远。换过模型、碰撞还是旧的，就在这里露出来
    result['blind'], result['wide'] = [], []
    shown = (everything & spread(lifted(bodies(H, R, .07)), .6)) != 0
    away = ndimage.distance_transform_edt(~shown.reshape(NZ, NX)).ravel() * CELL
    reach = spread(bodies(H, R), BODY + .1)
    knee, shin = np.zeros(NX * NZ, 'u8'), np.zeros(NX * NZ, 'u8')
    for k in range(len(H)):
        knee[R[k]] |= band(H[k, R[k]] + .2, H[k, R[k]] + TALL - .1)
        shin[R[k]] |= band(H[k, R[k]] + .2 - RISE, H[k, R[k]] + TALL - .1)   # 看得见的往下多认一层，道理和 lifted 一样
    tall = everything & spread(lifted(shin), 1.2)
    around = spread(tall, .15)
    around |= (around << np.uint64(1)) | (around >> np.uint64(1))
    touch = spread(knee, BODY + .1)
    for path, raw in solids:
        name = path.split('/')[-1]
        if name.startswith('COL_Ground') or name.startswith('COL_Wall_Boundary'):
            continue
        ids, p = fill(raw), raw.reshape(-1, 3)
        whole = np.unique(ids // 64)
        bumped = np.unique(ids[(reach[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1) != 0] // 64)
        fat = bumped[away[bumped] > .21]
        if len(fat) >= 3:
            i = fat[away[fat].argmax()]
            result['wide'].append(dict(name=name, away=round(float(away[i]), 2), area=round(len(fat) * CELL * CELL, 2), x=round(X0 + (i % NX + .5) * CELL, 1), z=round(Z0 + (i // NX + .5) * CELL, 1)))
        ids = ids[(touch[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1) != 0]
        if len(ids) and not ((around[ids // 64] >> (ids % 64).astype('u8')) & np.uint64(1)).any() and not (tall[whole] & band(p[:, 1].min(), p[:, 1].max())).any():
            result['blind'].append(dict(name=name, low=[round(float(v), 2) for v in p.min(0)], high=[round(float(v), 2) for v in p.max(0)]))

    result['wide'].sort(key=lambda r: -r['away'])

    # 3. 脚下：看得见的地面和落脚面差多少
    c, y, o = np.concatenate(floor_c), np.concatenate(floor_y), np.concatenate(floor_o)
    result['floor'] = {}
    sink, hover, void = (np.zeros(NX * NZ, bool) for _ in range(3))
    under_name = defaultdict(Counter)
    for k in range(len(H)):
        buried = (np.isfinite(H) & (H > np.nan_to_num(H[k], nan=1e9) + .02) & (H <= np.nan_to_num(H[k], nan=-1e9) + STEP)).any(0)
        stood = R[k] & ~buried   # 往上一步之内还有别的落脚面（桥面上的路缘梁），人踩的是上面那层，下面这层不评
        ok = stood[c] & (np.abs(y - H[k, c]) < .40)
        top = np.full(NX * NZ, -np.inf, 'f4')
        np.maximum.at(top, c[ok], y[ok])
        have = stood & np.isfinite(top)
        gap = np.where(have, top - np.nan_to_num(H[k]), 0)
        sink |= have & (gap > .12); hover |= have & (gap < -.12)
        # 撒点间隔比格子小一点点，零星漏格不算；连成 0.3 米见方才算没有地面
        void |= ndimage.binary_opening((stood & ~np.isfinite(top)).reshape(NZ, NX), np.ones((3, 3))).ravel()
        result['floor']['layer%d' % k] = dict(cells=int(have.sum()), p50=round(float(np.percentile(np.abs(gap[have]), 50)), 3) if have.any() else None, p99=round(float(np.percentile(np.abs(gap[have]), 99)), 3) if have.any() else None)
        high = ok & (y - H[k, c] > .12)
        for cell, owner in zip(c[high][::7], o[high][::7]):
            under_name[int(cell)][int(owner)] += 1
    for key, flags, least in (('sink', sink, .25), ('hover', hover, .25), ('noFloor', void, .15)):
        found, label = blobs(flags, least)
        rows = []
        for a, x, z, i, box in found:
            what = Counter()
            if key == 'sink':
                zz, xx = np.nonzero(label[box] == i)
                for cell in (zz + box[0].start) * NX + xx + box[1].start:
                    what.update(under_name.get(int(cell), {}))
            rows.append(dict(area=round(a, 2), x=round(x, 1), z=round(z, 1), what=[looks[q][0].split('/Visual/')[-1] for q, _ in what.most_common(2)]))
        result[key] = rows
    return result, dict(ground=np.isfinite(H[0]), reached=R.any(0), through=through, air=air, void=void, sink=sink, hover=hover)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('bundle', type=Path)
    parser.add_argument('--report', type=Path)
    parser.add_argument('--map', type=Path)
    parser.add_argument('--cache', type=Path, help='把读出来的三角形存成 .pkl，下次第一个参数直接给它，省一分多钟')
    parser.add_argument('--list', action='store_true', help='只列出可见件和碰撞的分组')
    parser.add_argument('--all', action='store_true', help='逐处全列，不只列前 14 处')
    args = parser.parse_args()
    if args.bundle.suffix == '.pkl':  # load() 的结果存成的缓存，反复查时省半分钟
        import pickle
        solids, looks = pickle.loads(args.bundle.read_bytes())
        solids, looks = [(p, t.astype('f8')) for p, t in solids], [(p, m, k, t.astype('f8')) for p, m, k, t in looks]
    else:
        solids, looks = load(args.bundle)
        if args.cache:
            import pickle
            args.cache.write_bytes(pickle.dumps(([(p, t.astype('f4')) for p, t in solids], [(p, m, k, t.astype('f4')) for p, m, k, t in looks]), protocol=4))
    solids += restored(solids)
    if args.list:
        for title, rows in (('碰撞', Counter('/'.join(p.split('/')[2:4])[:44] for p, _ in solids)),
                            ('可见', Counter('/'.join(p.split('/')[3:4]) + ' | ' + m + ' | ' + s.split('/')[-1] + (' | 软' if SOFT.search(p) or SOFT_MATERIAL.search(m) else '') for p, m, s, _ in looks))):
            print(title)
            for name, n in sorted(rows.items()):
                print('  %5d %s' % (n, name))
        return 0
    layout = json.loads((ROOT / 'ArtSource/Tidegate/export/tidegate_layout.json').read_text(encoding='utf-8'))
    result, marks = examine(solids, looks, layout, json.loads((ROOT / 'ArtSource/Tidegate/navigation.json').read_text(encoding='utf-8')))
    print('到不了 %d 处（查了 %d 个点位，各类离落脚处最远 %s）' % (len(result['unreachable']), result['spots']['checked'], result['spots']['farthest']))
    for r in result['unreachable']:
        print('   ', json.dumps(r, ensure_ascii=False))
    print('迎面走不进的门 %d 扇（共 %d 扇）' % (len(result['doors']), sum(1 for _ in entries(layout))))
    for r in result['doors']:
        print('   ', json.dumps(r, ensure_ascii=False))
    print('凭空挡人的碰撞件 %d 件' % len(result['blind']))
    for r in result['blind']:
        print('   ', json.dumps(r, ensure_ascii=False))
    print('比模型胖的碰撞件 %d 件（人碰得到的地方离看得见的东西超过两成米）' % len(result['wide']))
    for r in result['wide'] if args.all else result['wide'][:14]:
        print('   ', json.dumps(r, ensure_ascii=False))
    for key in ('through', 'swim', 'airWalls', 'sink', 'hover', 'noFloor', 'navigation', 'steps'):
        print('%-9s %3d 处 %7.2f 平方米' % (key, len(result[key]), sum(r['area'] for r in result[key])))
        for r in result[key] if args.all else result[key][:14]:
            print('   ', json.dumps(r, ensure_ascii=False)[:230])
    print({k: result[k] for k in ('reachableSquareMetres', 'layers', 'lowest', 'highest', 'floor')})
    if args.map:
        img = np.full((NX * NZ, 3), 30, 'u1')
        img[marks['ground']] = 60
        img[marks['reached']] = (95, 120, 105)
        for flags, colour in (('through', (255, 60, 60)), ('air', (255, 210, 60)), ('void', (80, 170, 255)), ('sink', (220, 120, 255)), ('hover', (120, 255, 235))):
            img[ndimage.binary_dilation(marks[flags].reshape(NZ, NX), iterations=2).ravel()] = colour
        Image.fromarray(img.reshape(NZ, NX, 3)[::-1]).save(args.map)
    if args.report:
        result = dict(bundle=hashlib.sha256(args.bundle.read_bytes()).hexdigest(), **result)
        args.report.write_text(json.dumps(result, ensure_ascii=False, indent=1) + '\n', 'utf-8')
    return 0


if __name__ == '__main__':
    sys.exit(main())
