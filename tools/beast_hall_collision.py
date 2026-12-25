"""百兽厅的碰撞：把原型的可走高度做成地面网格；岩壁、深渊和所有实物合成一套连续的挡墙。

读 ArtSource/BeastHall/export/scene/（layout.json、height.bin、reach.bin、walk.bin），写同目录 collision.npz。
地面越平三角形越大；台阶处压成 35 度左右的缓坡，走上去不磕脚。
挡墙只沿人真正走得到的范围立：进不去的缝直接封平，不会卡在里面。最后和原型的可达点逐个对照。
挡墙做成一个个实心盒子，不用一张网格：网格是单面的薄片，每秒十几帧时人一步就能迈过去（见 boxes）。
墙线从栅格里描出来是锯齿（0.125 米一级台阶，九成折角超过 10 度），贴墙斜着走会被一个个小折角绊住：
按 5 厘米重采样、沿线高斯磨平再精简，直墙就是直的，拐角磨成圆角。
两块实物之间比人窄、两头又都站得下人的缝填平（见 narrow、bridge），人贴着滑过去，不会楔进去。
原型没登记的小实物（散石头、编号牌、骨板、绳盘）照看得见的网格补：矮的把脚下地面抬到它顶上，高的立墙。
"""
import importlib
import json
import sys
import types
from pathlib import Path

import contourpy
import numpy as np
from scipy import ndimage
from scipy.ndimage import gaussian_filter1d
from scipy.spatial import Delaunay, cKDTree

SCENE = Path(__file__).resolve().parent.parent / 'ArtSource/BeastHall/export/scene'
BODY = 0.3          # 官方角色半径
SKIN = 0.1          # 原型按 0.42 米的身位验过，实物往外垫这么多，画面上的间隙才一样
WALL = 2.6          # 整张墙面网格的高度，挡子弹和投掷物
CURB = 0.7          # 挡人的盒子只到这么高：人的抬脚是 0.25 米，迷雾的射线离地 1 米，盒子高过它就要逐个去查
BEHIND = 0.06       # 整张墙面网格从墙线往实物里退这么多，人贴着盒子时碰不到它
ROUND = 0.25        # 墙线沿线磨平的尺度（米）：盖过栅格锯齿，拐角磨成这么大的圆角
THICK = 2.5         # 挡墙做成实心盒子，往实物里最多这么厚（米）。每秒 12 帧时一帧走 0.7 米，5 帧时 1.7 米，都得留在墙里才顶得回来
CHORD = 0.006       # 几小段墙线并成一个盒子时，正面最多往人这边鼓出这么多
INNER = 0.05        # 里层盒子的正面往实物里退这么多
PLUG = 0.45         # 比人窄的缝，缝口两边这么大的范围里连成一块
BURIED = 1.0         # 离可走范围这么远的地面全在实心墙里或墙后面，不要：人万一到了那儿，脚下是空的才会掉下去、被送回基地
NOTCH = 0.19        # 人中心能到的范围里，比两倍这个还窄的尖角磨掉：墙上的 V 形小凹口斜着一顶就卡住


SINK = 0.08         # 脚陷进去不到这么多，游戏镜头下看不出，不垫
STEP_UP = 0.28      # 比脚面高出这么多以内的实物踩上去，再高就挡住
SOFT = ('fern', 'flower', 'reed', 'wind field', 'grass', 'mushroom', 'bush', 'Foliage')     # 软的、人本来就能蹚过去的；树干另有登记

# 登记的方框或圆比看得见的实物大一圈，或者底下根本没有看得见的东西，人就像撞在空气上。登记的中心（导出坐标，取一位小数）→ 换成哪几个贴身的形状（写法同 solids，空的就是撤掉）。
REFIT = {
    (-19.6, -54.9): [(-20.25, -55.8, 1.0, 0.05, 0.707, 0.707)],      # 西北角：岩块埋在脚下 2.9 米。只留岩壁尖到崖边这一道：再往北是贴着深渊的窄边，一直绕到浮岛后头
    (19.6, -54.9): [(19.37, -55.17, 0.35, 0.33, 1, 0), (18.75, -55.75, 0.64, 0.05, 0.707, -0.707)],      # 东北角：露头的石头只有 0.7 米见方，和崖边之间留一道，道理同上
    (19.5, -53.0): [],
    (-27.2, -22.7): [],                                             # 退潮滩栈桥西头的桩子，顶和桥面差不多平
    (-27.6, -25.6): [(-27.569, -25.428, 0.805, 1.693, 0.995, -0.1), (-27.19, -27.27, 0.612, 0.195, 0.995, -0.1)],      # 小船：船头是圆的，方框的西北角没有东西
    (17.1, -42.9): [],                                              # 雷云飘在头顶
    (28.1, -38.2): [(27.66, -38.0, 0.17)], (29.0, -38.6): [], (29.1, -36.7): [(29.0, -36.68, 0.5)],      # 东边肋骨尖、尖外的空地、石笋
    (-28.1, 12.6): [(-27.48, 12.95, 0.17)], (-29.0, 12.2): [],      # 西边肋骨尖、尖外的空地
    (25.6, 13.0): [(25.6, 13.0, 0.307, 0.307, 0.925, 0.38)], (24.2, 12.2): [],      # 托盘一脚就踩上去，只挡上面的箱子
    (-23.1, 52.6): [(-23.32, 52.52, 1.67, 0.05, 0.454, 0.891), (-22.531, 50.976, 0.5, 0.045, 0.891, -0.454), (-24.056, 54.009, 0.52, 0.05, 0.891, -0.454), (-23.24, 53.774, 0.4)],      # 晾衣架：衣服、两只脚、木盆
    (-9.9, -19.3): [(-10.124, -19.838, 0.573, 0.62, 0.921, 0.389)],      # 拾贝鸭：身前那片贝壳踩得过去
    (15.9, -37.6): [(15.929, -38.17, 0.726, 0.477, 1, 0)], (18.4, -3.8): [(18.35, -4.171, 0.529, 0.565, 0.98, 0.199)],      # 两只展品身前的浅水
}
# 上面放开以后多出来的空地，原型没走过。每块一个凸多边形（导出坐标），只有这里面才许比原型多走。
OPENED = [
    [(-22.6, -52.4), (-17.6, -52.3), (-17.9, -56.0), (-20.2, -56.9), (-22.6, -55.2)],
    [(16.9, -52.0), (19.5, -52.4), (28.0, -55.0), (20.0, -55.4), (18.2, -56.6), (16.9, -55.4)],
    [(-29.4, -20.6), (-26.9, -20.6), (-26.9, -24.3), (-29.4, -24.3)], [(-29.5, -25.9), (-27.4, -25.9), (-27.4, -28.6), (-29.5, -28.6)],
    [(15.2, -41.8), (18.9, -41.8), (18.9, -44.3), (15.2, -44.3)],
    [(27.0, -36.8), (29.5, -36.8), (29.5, -39.9), (27.0, -39.9)], [(-29.5, 11.2), (-26.8, 11.2), (-26.8, 14.4), (-29.5, 14.4)],
    [(23.9, 11.2), (26.9, 11.2), (26.9, 14.2), (23.9, 14.2)], [(-25.2, 50.0), (-21.3, 50.0), (-21.3, 55.0), (-25.2, 55.0)], [(-11.2, -17.7), (-8.6, -17.7), (-8.6, -19.9), (-11.2, -19.9)],
    [(14.7, -35.9), (17.2, -35.9), (17.2, -37.8), (14.7, -37.8)], [(17.3, -2.4), (19.6, -2.4), (19.6, -3.9), (17.3, -3.9)],
]


def scatter(P, gap):
    """三角形面上撒点，相邻不超过 gap 米。"""
    n = np.maximum(np.ceil(np.linalg.norm(P - np.roll(P, 1, 1), axis=2).max(1) / gap).astype(int), 1)
    out = []
    for k in np.unique(n):
        i, j = np.array([(i, j) for i in range(k + 1) for j in range(k + 1 - i)]).T / k
        out.append((P[n == k][:, None] * np.stack([1 - i - j, i, j], 1)[None, :, :, None]).sum(2).reshape(-1, 3))
    return np.concatenate(out)


def seen(xs, zs, floor, body):
    """照看得见的网格：人走得到的地方，脚下该抬多高、哪些格子该挡。"""
    for name in ('bmesh', 'bpy', 'mathutils'): sys.modules.setdefault(name, types.ModuleType(name))
    units = importlib.import_module('build_beast_hall_uv').load()['units']
    step, near = xs[1] - xs[0], ndimage.binary_dilation(body, iterations=6)
    lift, tall, stopped = np.zeros(body.shape), np.zeros(body.shape, bool), []
    for u in units:
        if u['kind'] in ('decal', 'water', 'cloud', 'eye', 'clear') or any(k in u['name'] for k in SOFT): continue
        for m in u['M']:
            P = (u['P'] @ m[:3, :3].T + m[:3, 3]).reshape(-1, 3, 3)
            a, b = (np.round((f(P, 1) - [xs[0], 0, zs[0]]) / step).astype(int) for f in (np.min, np.max))
            a, b = np.clip(a, 0, [len(xs) - 1, 0, len(zs) - 1]), np.clip(b, 0, [len(xs) - 1, 0, len(zs) - 1])
            mid = (a + b) // 2
            keep = near[mid[:, 2], mid[:, 0]] | near[a[:, 2], a[:, 0]] | near[b[:, 2], b[:, 0]]
            if not keep.any(): continue
            q = scatter(P[keep], 0.05)
            i, j = np.round((q[:, 0] - xs[0]) / step).astype(int), np.round((q[:, 2] - zs[0]) / step).astype(int)
            ok = (i >= 0) & (j >= 0) & (i < len(xs)) & (j < len(zs))
            i, j, up = i[ok], j[ok], q[ok, 1] - floor[j[ok], i[ok]]
            ok = near[j, i] & (up > -0.3) & (up < 0.8)
            i, j, up = i[ok], j[ok], up[ok]
            if not len(i): continue
            i0, j0 = i.min(), j.min()
            top, low = (np.full((j.max() - j0 + 1, i.max() - i0 + 1), v) for v in (-9.0, 9.0))
            np.maximum.at(top, (j - j0, i - i0), up); np.minimum.at(low, (j - j0, i - i0), up)
            here = np.s_[j0:j0 + top.shape[0], i0:i0 + top.shape[1]]
            # 身子高的地方有东西就算挡路，不管它连不连着地：编号牌的牌面和细杆在两份网格里。
            label, count = ndimage.label(top > STEP_UP, np.ones((3, 3)))
            for k in range(1, count + 1):
                part = label == k
                inside = part & body[here]
                if inside.sum() < 4: continue
                tall[here] |= part
                stopped.append((u['zone'] + '/' + u['name'], round(float(inside.sum() * step ** 2), 2), round(float(xs[i0 + np.nonzero(inside)[1][0]]), 1), round(float(zs[j0 + np.nonzero(inside)[0][0]]), 1)))
            lift[here] = np.maximum(lift[here], np.where((top > SINK) & (top <= STEP_UP) & (low < 0.12), top, 0))
    return lift, tall, stopped


def simplify(p, tol):
    """首尾相接的折线去掉不影响形状的点。"""
    keep, stack = np.zeros(len(p), bool), [(0, len(p) // 2), (len(p) // 2, len(p) - 1)]
    keep[[0, len(p) // 2, -1]] = True
    while stack:
        a, b = stack.pop()
        if b - a < 2: continue
        d, q = p[b] - p[a], p[a + 1:b] - p[a]
        n = np.hypot(*d)
        dist = np.hypot(q[:, 0], q[:, 1]) if n < 1e-9 else np.abs(q[:, 0] * d[1] - q[:, 1] * d[0]) / n
        k = int(dist.argmax())
        if dist[k] > tol:
            keep[a + 1 + k] = True
            stack += [(a, a + 1 + k), (a + 1 + k, b)]
    return p[keep]


def smooth(line):
    """墙线去锯齿：等距重采样，沿线高斯平滑（闭合环首尾相接），再精简。"""
    closed = np.hypot(*(line[0] - line[-1])) < 1e-6
    if closed: line = line[:-1]
    ring = np.vstack([line, line[:1]]) if closed else line
    s = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(ring, axis=0).T))])
    n = max(int(s[-1] / 0.05), 8)
    u = np.linspace(0, s[-1], n, endpoint=not closed)
    p = np.stack([np.interp(u, s, ring[:, 0]), np.interp(u, s, ring[:, 1])], 1)
    # 小环（柱子、石墩）磨狠了会整圈往里缩，人就贴进实物里：尺度不超过周长的 1/25。
    p = gaussian_filter1d(p, min(ROUND, s[-1] / 25) / (s[-1] / n), axis=0, mode='wrap' if closed else 'nearest')
    if closed: p = np.vstack([p, p[:1]])
    return simplify(p, 0.012)


class Rock:
    """磨平后的全部墙线围出来的实物。depth(p)：离墙线多远，实物里为正，人待的一侧为负。"""
    def __init__(self, lines):
        at, out = [], []
        for line in lines:
            d = np.diff(line, axis=0); l = np.hypot(*d.T); back = np.stack([d[:, 1], -d[:, 0]], 1) / l[:, None]
            corner = back + np.roll(back, 1, 0)                # 拐角上取两边法线的平均，最近点落在尖角时正负才不会判反
            for k in range(len(d)):
                u = np.arange(0.005, l[k], 0.005) / l[k]
                at += [line[k:k + 1], line[k] + u[:, None] * d[k]]; out += [corner[k:k + 1], np.repeat(back[k:k + 1], len(u), 0)]
        self.out, self.tree = np.concatenate(out), cKDTree(np.concatenate(at))

    def depth(self, p):
        away, k = self.tree.query(p.reshape(-1, 2), workers=4)
        side = ((p.reshape(-1, 2) - self.tree.data[k]) * self.out[k]).sum(1)
        return (away * np.sign(side)).reshape(p.shape[:-1])


def boxes(lines, lows):
    """墙线 → 实心盒子。每个盒子三个点：正面一角的底、另一角的顶、第一角往实物里退到底的那点。

    盒子哪一面都不许露到墙线外面：露出几厘米就是一道绊脚的小台阶，薄石头背面还会多出一块看不见的墙。
    里外两层：官方移动组件贴着一个面时偶尔查不到它（人已经和它叠上一丝），那一步就迈进去了；
    里层往实物里退 5 厘米，平时碰不着，外层漏了由它接住。
    """
    rock = Rock(lines)
    return [b for line, low in zip(lines, lows) for back_off, room, slack in ((0.0, CHORD, 0.03), (INNER, INNER - 0.005, 0.1)) for b in layer(line, low, rock, back_off, room, slack)]


def layer(line, low, rock, back_off, room, slack):
    """正面最多往人这边鼓出墙线 room（凹湾里弦比弧靠外），往实物里最多缩 slack（凸石头上弦比弧靠里）。"""
    cuts, i = [0], 0
    while i < len(line) - 1:
        j = i + 1
        while j + 1 < len(line):
            d = line[j + 1] - line[i]; l = np.hypot(*d)
            if l < 1e-6 or l > 2.5: break
            q = line[i + 1:j + 1] - line[i]; deep = (q[:, 0] * d[1] - q[:, 1] * d[0]) / l
            if deep.max() > room or deep.min() < -slack: break
            j += 1
        cuts.append(j); i = j
    ways = [(line[j] - line[i]) / np.hypot(*(line[j] - line[i])) for i, j in zip(cuts, cuts[1:])]
    out = []
    for k, (i, j) in enumerate(zip(cuts, cuts[1:])):
        a, b, d = line[i], line[j], ways[k]; l = np.hypot(*(b - a)); y0, y1 = low[i:j + 1].min(), low[i:j + 1].max() + 0.8 + CURB
        back = np.array([d[1], -d[0]])                         # 往实物里
        t = np.arange(0.04, THICK + 0.001, 0.03); u = np.linspace(0, l, max(3, int(l / 0.06) + 1))
        bare = np.nonzero((rock.depth(a + u[:, None, None] * d + t[None, :, None] * back) < 0.005).any(0))[0]
        thick = t[bare[0]] - 0.03 if len(bare) else THICK
        if back_off and thick < back_off + 0.03: continue
        # 朝人凹进去的拐角（房间的角），相邻两个盒子往后是散开的，中间留一道楔形缝，冲进去就困在里面：顺着墙面往实物里再伸一截，
        # 正好把缝补上。朝人凸出来的拐角不用伸。
        longer = []
        for end, go, other in ((b, d, ways[(k + 1) % len(ways)]), (a, -d, -ways[k - 1])):
            turn = -float(other @ back)                        # 正的是拐向人这边
            if turn < 0.005: longer.append(end); continue
            e = np.arange(0.01, min(THICK, thick * turn / max(0.05, 1 + float(other @ go)) + 0.01) + 0.01, 0.01); t = np.linspace(0.004, thick, max(3, int(thick / 0.1) + 1))
            bare = np.nonzero((rock.depth(end + e[:, None, None] * go + t[None, :, None] * back) < 0.0).any(1))[0]
            longer.append(end + go * (e[-1] if not len(bare) else e[bare[0] - 1] if bare[0] else 0))
        b, a = longer
        a, b, c = a + back * back_off, b + back * back_off, a + back * thick
        out.append([(a[0], y0, a[1]), (b[0], y1, b[1]), (c[0], y0, c[1])])
    return out


def sheet(v, t):
    """墙线正面那张网格整个往实物里退 BEHIND：一根根柱子沿两边墙面法线的平均走。"""
    v = np.array(v, float); p = v[::2][:, [0, 2]]; quads = np.asarray(t).reshape(-1, 2, 3); a, b = quads[:, 0, 0] // 2, quads[:, 0, 1] // 2
    d = p[b] - p[a]; n = np.stack([d[:, 1], -d[:, 0]], 1) / np.maximum(np.hypot(*d.T), 1e-9)[:, None]; way = np.zeros_like(p)
    np.add.at(way, a, n); np.add.at(way, b, n)
    way = np.array([way[k].sum(0) for k in cKDTree(p).query_ball_point(p, 1e-5)])      # 闭合环首尾是同一处的两根柱子
    way /= np.maximum(np.hypot(*way.T), 1e-9)[:, None]
    for k in (0, 1): v[k::2, 0] += way[:, 0] * BEHIND; v[k::2, 2] += way[:, 1] * BEHIND
    return v


def outline(body, xs, zs):
    """人中心到得了的范围 → 一圈圈墙线（往外让一个身位再磨平）。"""
    free = ndimage.gaussian_filter(BODY - np.where(body, -ndimage.distance_transform_edt(body), ndimage.distance_transform_edt(~body)) * (xs[1] - xs[0]), 1.0)
    out = []
    for line in contourpy.contour_generator(xs, zs, free).lines(0.0):
        if len(line) < 8: continue
        # 墙面朝着人：网格碰撞体是单面的，反了就从背面穿进去、再从里面出不来。
        # 在磨平前的原线上逐段看左手边 10 厘米是不是人待的地方，按多数定（只看一段的话，磨平后小环一缩就判反）。
        d = np.diff(line, axis=0); k = np.hypot(*d.T) > 1e-9
        side = (line[:-1] + line[1:])[k] / 2 + np.stack([-d[k, 1], d[k, 0]], 1) / np.hypot(*d[k].T)[:, None] * 0.1
        inside = free[np.clip(np.searchsorted(zs, side[:, 1]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, side[:, 0]), 0, len(xs) - 1)] < 0
        out.append(smooth(line[::-1] if inside.mean() > 0.5 else line))
    return out


def narrow(body, xs, zs):
    """两块实物之间比人窄的缝：两边都站得下人，中间过不去，近处也绕不通。返回 (x, z, 缝宽)。"""
    fine = 2; s = (xs[1] - xs[0]) / fine
    big = np.repeat(np.repeat(body, fine, 0), fine, 1)
    at = lambda j, i: np.stack([xs[0] + (i - (fine - 1) / 2) * s, zs[0] + (j - (fine - 1) / 2) * s], 1)
    edge = np.where(big, ndimage.distance_transform_edt(big), ndimage.distance_transform_edt(~big)) * s
    d = np.where(big, 1.0, -1.0); j, i = np.nonzero(edge < 2 * BODY + 0.02)
    d[j, i] = -Rock(outline(body, xs, zs)).depth(at(j, i))          # 离墙线多远，人待的一侧为正
    can = d >= BODY + 0.01
    away, (jj, ii) = ndimage.distance_transform_edt(~can, return_indices=True); away *= s
    # 相邻两格最近的落脚点分在两头，这里就是缝的中线。
    mid = np.zeros_like(can)
    for dj, di in ((0, 1), (1, 0), (1, 1), (1, -1)):
        a = slice(0, -dj or None), slice(max(0, -di), -di if di > 0 else None)
        b = slice(dj, None), slice(max(0, di), di if di < 0 else None)
        hit = ~can[a] & ~can[b] & (d[a] > 0) & (d[b] > 0) & (np.maximum(away[a], away[b]) < 0.45)
        hit &= np.hypot(jj[a] - jj[b], ii[a] - ii[b]) * s > np.maximum(4 * s, 0.9 * (away[a] + away[b]))
        mid[a] |= hit; mid[b] |= hit
    part, _ = ndimage.label(mid, np.ones((3, 3))); out, w = [], int(0.9 / s)
    for k, box in enumerate(ndimage.find_objects(part), 1):
        y, x = np.nonzero(part[box] == k); y += box[0].start; x += box[1].start
        c = d[y, x].argmax(); j, i = y[c], x[c]
        win = slice(max(0, j - w), j + w + 1), slice(max(0, i - w), i + w + 1)
        side, _ = ndimage.label(can[win]); y, x = jj[y, x] - win[0].start, ii[y, x] - win[1].start
        ok = (y >= 0) & (x >= 0) & (y < side.shape[0]) & (x < side.shape[1])
        if len(set(side[y[ok], x[ok]]) - {0}) > 1: out.append((*at(np.array([j]), np.array([i]))[0], 2 * d[j, i]))
    return out


def bridge(body, xs, zs):
    """比人窄的缝填平：缝口两边的实物在 PLUG 半径里连成一块，正面是平的，人贴着滑过去，不会楔进去。"""
    step, done = xs[1] - xs[0], []
    for _ in range(3):
        found = narrow(body, xs, zs)
        if not found: break
        rock = Rock(outline(body, xs, zs)); fill = np.zeros_like(body); X, Z = np.meshgrid(xs, zs)
        for x, z, wide in found:
            sl = np.s_[np.searchsorted(zs, z - 1):np.searchsorted(zs, z + 1), np.searchsorted(xs, x - 1):np.searchsorted(xs, x + 1)]
            u = np.arange(-PLUG, PLUG + 0.001, 0.02); p = np.stack(np.meshgrid(x + u, z + u), -1).reshape(-1, 2)
            p = p[np.hypot(*(p - (x, z)).T) <= PLUG]; p = p[rock.depth(p) > 0]
            fill[sl] |= Delaunay(p).find_simplex(np.stack([X[sl], Z[sl]], -1)) >= 0
        done += found; body = body & (ndimage.distance_transform_edt(~fill) * step > BODY)
    return body, done


def unburied(verts, tris, body, xs, zs):
    """有任何一处离可走范围不到 BURIED 的地面三角才留。"""
    step, pad = xs[1] - xs[0], 200
    far = ndimage.distance_transform_edt(~np.pad(body, pad)) * step
    p, low = verts[tris], np.full(len(tris), np.inf)
    for a in np.linspace(0, 1, 17):
        for b in np.linspace(0, 1 - a, max(2, int(17 * (1 - a)) + 1)):
            q = p[:, 0] * (1 - a - b) + p[:, 1] * a + p[:, 2] * b
            j, i = (np.round((q[:, 2] - zs[0]) / step).astype(int) + pad, np.round((q[:, 0] - xs[0]) / step).astype(int) + pad)
            low = np.minimum(low, far[np.clip(j, 0, far.shape[0] - 1), np.clip(i, 0, far.shape[1] - 1)])
    return tris[low <= BURIED]


def build():
    doc = json.loads((SCENE / 'layout.json').read_text(encoding='utf-8'))
    g = doc['grid']
    w, h, step = g['w'], g['h'], g['step']
    height = np.fromfile(SCENE / 'height.bin', np.float32).reshape(h, w).astype(float)
    reach = np.fromfile(SCENE / 'reach.bin', np.uint8).reshape(h, w) > 0
    away, (nj, ni) = ndimage.distance_transform_edt(~reach, return_indices=True)
    away *= step
    ground = height[nj, ni]
    # 有台阶的地方磨圆，平地不动。
    rough = ndimage.maximum_filter(ground, 5) - ndimage.minimum_filter(ground, 5)
    soft = ndimage.gaussian_filter(ground, 2.0)
    ground = ground + (soft - ground) * np.clip((rough - 0.10) / 0.12, 0, 1)
    # 离最近的实物或岩壁多远。岩壁给一个身位，实物只垫 SKIN。
    fine = 2; step2 = step / fine
    xs, zs = g['x'] + np.arange((w - 1) * fine + 1) * step2, g['z'] + np.arange((h - 1) * fine + 1) * step2
    edge = ndimage.gaussian_filter(np.where(reach, -ndimage.distance_transform_edt(reach) * step, away), 1.4)
    grid = ndimage.map_coordinates(edge, np.meshgrid(np.arange(len(zs)) / fine, np.arange(len(xs)) / fine, indexing='ij'), order=1)
    room = BODY - grid
    for q in [s for q in doc['solids'] for s in REFIT.get((round(q[0], 1), round(q[1], 1)), [q])]:
        r = (q[2] if len(q) == 3 else np.hypot(q[2], q[3])) + 1.2
        i0, i1 = np.searchsorted(xs, (q[0] - r, q[0] + r)); j0, j1 = np.searchsorted(zs, (q[1] - r, q[1] + r))
        dx, dz = np.meshgrid(xs[i0:i1] - q[0], zs[j0:j1] - q[1])
        if len(q) == 3: d = np.hypot(dx, dz) - q[2]
        else:
            ox, oz = np.abs(dx * q[4] - dz * q[5]) - q[2], np.abs(dx * q[5] + dz * q[4]) - q[3]
            d = np.hypot(np.maximum(ox, 0), np.maximum(oz, 0)) + np.minimum(np.maximum(ox, oz), 0)
        room[j0:j1, i0:i1] = np.minimum(room[j0:j1, i0:i1], d - SKIN)

    def reachable(room):
        areas, _ = ndimage.label(room > BODY)
        spawn = areas[np.searchsorted(zs, doc['spawn']['z']), np.searchsorted(xs, doc['spawn']['x'])]
        body = areas == spawn                                             # 人的中心到得了的地方
        # 原型里进不去的小缝照样封掉：留着的话，人硬挤进去就出不来。
        walk = np.fromfile(SCENE / 'walk.bin', np.float32).reshape(-1, 2)
        was = np.zeros_like(body); was[np.clip(np.searchsorted(zs, walk[:, 1]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, walk[:, 0]), 0, len(xs) - 1)] = True
        gap = np.median(np.diff(np.unique(np.round(walk[:, 0], 3)))) / step2
        was = ndimage.binary_closing(np.pad(was, 8), iterations=max(1, int(np.ceil(gap))))[8:-8, 8:-8]
        for p in OPENED: was |= Delaunay(np.array(p)).find_simplex(np.stack(np.meshgrid(xs, zs), -1)) >= 0
        body &= ndimage.distance_transform_edt(~was) * step2 < 0.28
        # 开运算：中心范围里窄于 2×NOTCH 的尖、内角都磨圆，墙上对应的 V 形凹口没了；磨断的小块不再连着出生点，一并封掉。
        r = int(round(NOTCH / step2)); jj, ii = np.mgrid[-r:r + 1, -r:r + 1]
        body = ndimage.binary_opening(body, structure=ii ** 2 + jj ** 2 <= r * r)
        parts, _ = ndimage.label(body)
        return was, parts == parts[np.searchsorted(zs, doc['spawn']['z']), np.searchsorted(xs, doc['spawn']['x'])]
    was, body = reachable(room)
    floor = ndimage.map_coordinates(ground, np.meshgrid(np.arange(len(zs)) / fine, np.arange(len(xs)) / fine, indexing='ij'), order=1)
    lift, tall, stopped = seen(xs, zs, floor, body)
    for q in doc['solids']:                              # 撤掉的就是不挡：栈桥桩子比桥面高不到 15 厘米，桥头的脚面磨低以后会被当成挡路的
        if REFIT.get((round(q[0], 1), round(q[1], 1))) == []: tall &= np.hypot(xs[None] - q[0], zs[:, None] - q[1]) > q[2] + 0.15
    if tall.any(): _, body = reachable(np.minimum(room, ndimage.distance_transform_edt(~tall) * step2 - SKIN))
    print('照看得见的网格补挡墙', len(stopped), sorted(stopped, key=lambda r: -r[1])[:60])
    lift[~ndimage.binary_dilation(body, iterations=5)] = 0
    print('抬脚下地面 %.1f 平方米，最多 %.2f 米' % ((lift > 0).sum() * step2 ** 2, lift.max()))
    ground = ground + ndimage.maximum_filter(lift, 3)[::fine, ::fine]
    ground = ndimage.gaussian_filter(ground, 0.6) * (ndimage.maximum_filter(lift, 7)[::fine, ::fine] > 0) + ground * (ndimage.maximum_filter(lift, 7)[::fine, ::fine] <= 0)
    # 剩下的陡边再垫一道坡，哪儿都不超过 38 度。
    j, i = np.mgrid[-6:7, -6:7]
    ground = ndimage.grey_dilation(ground, footprint=np.ones((13, 13), bool), structure=-0.78 * step * np.hypot(i, j))

    need = away < 1.3
    verts, tris, index = [], [], {}

    def vertex(i, j):
        if (i, j) not in index:
            index[i, j] = len(verts)
            verts.append((g['x'] + i * step, ground[j, i], g['z'] + j * step))
        return index[i, j]

    def cell(i, j, n):
        if i + n >= w or j + n >= h: return
        part = need[j:j + n + 1, i:i + n + 1]
        if not part.any(): return
        block = ground[j:j + n + 1, i:i + n + 1]
        t = np.linspace(0, 1, n + 1)
        u, v = np.meshgrid(t, t)
        a, b, c, d = block[0, 0], block[0, -1], block[-1, 0], block[-1, -1]
        plane = np.where(u + v <= 1, a + (b - a) * u + (c - a) * v, d + (c - d) * (1 - u) + (b - d) * (1 - v))
        if n > 1 and np.abs(plane - block).max() > 0.03:
            for dj in (0, n // 2):
                for di in (0, n // 2): cell(i + di, j + dj, n // 2)
            return
        p = [vertex(i, j), vertex(i + n, j), vertex(i, j + n), vertex(i + n, j + n)]
        tris.append((p[0], p[2], p[1]))
        tris.append((p[1], p[2], p[3]))
    for j in range(0, h - 1, 16):
        for i in range(0, w - 1, 16): cell(i, j, 16)

    body, gaps = bridge(body, xs, zs)
    kept = unburied(np.array(verts), np.array(tris), body, xs, zs)
    print('地面三角 %d，去掉埋在墙里和墙后面的剩 %d' % (len(tris), len(kept)))
    used, kept = np.unique(kept, return_inverse=True); verts, tris = [verts[k] for k in used], kept.reshape(-1, 3)
    print('填平比人窄的缝', len(gaps), [tuple(round(float(q), 2) for q in p) for p in gaps])
    wall_v, wall_t, lines, lows, length = [], [], outline(body, xs, zs), [], 0.0
    for line in lines:
        length += np.hypot(*np.diff(line, axis=0).T).sum()
        first = len(wall_v)
        for k, (x, z) in enumerate(line):
            j, i = int(np.clip(round((z - g['z']) / step), 0, h - 1)), int(np.clip(round((x - g['x']) / step), 0, w - 1))
            y = ground[j, i]
            wall_v += [(x, y - 0.8, z), (x, y + WALL, z)]
            if k:
                n = len(wall_v)
                wall_t += [(n - 4, n - 2, n - 3), (n - 3, n - 2, n - 1)]
        lows.append(np.array([p[1] for p in wall_v[first::2]]))
    solid = boxes(lines, lows)
    out = dict(ground_v=np.array(verts, np.float32), ground_t=np.array(tris, np.int32), wall_v=np.array(wall_v, np.float32), wall_t=np.array(wall_t, np.int32),
               wall_box=np.array(solid, np.float32),      # 游戏里真正挡人的；wall_v / wall_t 是同一条墙线的正面，离线检查用
               sheet_v=np.array(sheet(wall_v, wall_t), np.float32),      # 上半截挡子弹的整张墙面，三角形用 wall_t
               body=np.packbits(body), body_shape=np.array(body.shape), body_origin=np.array([xs[0], zs[0], step2]))   # 人中心真正到得了的范围，局内自审拿它挑起点
    np.savez_compressed(SCENE / 'collision.npz', **out)
    v = out['ground_v'][out['ground_t']]
    n = np.cross(v[:, 1] - v[:, 0], v[:, 2] - v[:, 0])
    slope = np.degrees(np.arccos(np.abs(n[:, 1]) / np.linalg.norm(n, axis=1)))
    up = float((n[:, 1] > 0).mean())
    turn = []
    for k in range(2, len(wall_v) // 2):
        a, b, c = (np.array(wall_v[2 * q])[[0, 2]] for q in (k - 2, k - 1, k))
        if np.hypot(*(b - a)) < 1e-6 or np.hypot(*(c - b)) < 1e-6: continue
        d0, d1 = (b - a) / np.hypot(*(b - a)), (c - b) / np.hypot(*(c - b))
        turn.append(np.degrees(np.arccos(np.clip(d0 @ d1, -1, 1))))
    turn = np.array(turn)
    print('墙线折角 >10° %.1f%%，>20° %.1f%%，>35° %.1f%%' % tuple(100 * (turn > a).mean() for a in (10, 20, 35)))
    print('HALL_COLLISION_OK', json.dumps({'ground': len(tris), 'up': round(up, 3), 'steepest': round(float(slope.max()), 1), 'over45': int((slope > 45).sum()), 'wallRings': len(lines), 'wallMetres': round(length), 'wallTris': len(wall_t), 'wallBoxes': len(solid)}))
    mid = v.mean(1)
    here = body[np.clip(np.searchsorted(zs, mid[:, 2]), 0, len(zs) - 1), np.clip(np.searchsorted(xs, mid[:, 0]), 0, len(xs) - 1)]
    over = np.round(mid[(slope > 45) & here], 1)
    print('人能踩到、又陡于 45 度的', len(over), sorted({(int(x // 2 * 2), int(z // 2 * 2)) for x, _, z in over})[:60])
    # 和原型的可达点对照：少了是堵住，多了是漏了边界。
    for label, lost in (('原型走得到、这里走不到', was & ~body), ('原型走不到、这里走得到', body & ~was)):
        core, n = ndimage.label(ndimage.binary_opening(lost, iterations=3))
        spots = sorted(((int((core == k).sum()), k) for k in range(1, n + 1)), reverse=True)[:12]
        print(label, '%.1f 平方米' % (lost.sum() * step2 ** 2), [(round(c * step2 ** 2, 2), [round(float(t), 1) for t in (xs[int(m[1])], zs[int(m[0])])]) for c, k in spots for m in [ndimage.center_of_mass(core == k)]])
    print('可走面积 %.0f / 原型 %.0f 平方米' % (body.sum() * step2 ** 2, was.sum() * step2 ** 2))


if __name__ == '__main__': build()
