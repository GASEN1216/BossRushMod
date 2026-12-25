"""立面翻新：旧房子朝镜头的那几面墙。out/mesh/wall_<岛>_*.bytes（灰墙、露砖）、pane_<岛>_*.bytes（窗玻璃）、wood_<岛>_facade_*、stone_<岛>_facade_*。

旧模型减面时把墙面贴图拉花了：黑杠横穿整面墙，窗户糊成斜条，有的连山墙三角和底层墙都没有。
这里照旧墙拟合出一个平面，往外贴两三厘米盖一层新灰墙；旧的窗框、窗扇、花箱、藤蔓、立柱都凸在外面，照样露着。
窗洞里换上真玻璃（夜里屋里点灯），缺窗框的补窗框窗棂，墙脚砌石脚，磨坊底层整面砌石。都贴着旧墙，不碰碰撞体。
坐标一律是“站在外面正看这面墙”：x 往右（以整栋的中心为 0），y 是世界高度。
在 walls.py 之后跑（carpentry、masonry 会清掉同前缀的网格）。用法：python -X utf8 facade.py [件名片段]
"""
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import barns  # noqa: E402
import carpentry  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import roofs  # noqa: E402
from geo import unit  # noqa: E402

UP = np.array([0, 1., 0])
CAMERA = np.array([.5, 0, -.866])                              # 从房子看向镜头的水平方向
SCALE = 30.0                                                   # 量深度用的格子：每米几格
LIME, OCHRE, ROSE = np.array([.80, .71, .55]), np.array([.78, .62, .40]), np.array([.80, .64, .52])
BRICK = np.array([.42, .185, .105])
SOOT = np.array([.060, .046, .034])                              # 仓房板缝里的黑
TEAL, OLIVE, RUST = (.42, .72, .74), (.62, .70, .42), (.98, .52, .36)     # 窗扇的漆色（乘在木纹上）

# 件名（不带岛）：墙色，[墙]。墙 = 参照件（岛, 第几栋）、朝向（度），再写这面墙上有什么：
#   wall 灰墙 (x0, x1, y0, y1)，gable 山尖 (左, 尖, 右, 肩高, 尖高)，plane 没有旧墙可贴时墙面离中心多远
#   pane 只换玻璃 (x0, x1, y0, y1[, 几列, 几行])，window 连框带窗扇 (…, 窗扇漆色或 None)
#   glass 旧窗框窗棂都是好的，只换后面那层玻璃：旧玻璃中心的世界坐标，照旧玻璃的形状出（拱顶也对得上）
#   tub 窗台花箱 (x0, x1, 槽口高, 往外多深, 槽多高)：旧花是一团碎纸片，里面的花叶由 plants.py 种；槽高 0 = 旧槽是好的，只种花
#   door 木板门 (x0, x1, y0, y1)，foot 石脚 (x0, x1, y0, y1)（flush 直接贴灰墙的面：门口有石阶、花盆，量出来的是它们），stone 整面砌石 (x0, x1, y0, y1)
#   dormer 老虎窗的正脸：墙面离中心多远、山尖（同 gable）、墙脚高、小窗 (x0, x1, y0, y1)
#   barn 仓房的木板墙（barns.py）：paint 是各栋门扇的漆色，back 是垫在板缝后面的深色底 (x0, x1, y0, y1)
#   bush 墙脚的灌木 (x, 往外多远, 半径, 高)：旧模型墙角粘着几片纸一样的叶子，拆不下来，由 plants.py 种一丛真的把它包住
HOUSES = {
    "VillageHouseA": (LIME, [
        dict(ref=("B", 1), az=148, wall=[(-5.72, 5.88, 5.05, 8.50)], pane=[(-4.82, -3.83, 6.66, 7.66), (3.40, 4.40, 6.60, 7.62)], tub=[(-4.78, -4.02, 6.42, .34, 0)], door=[(-1.24, .24, 5.62, 7.80)]),
        dict(ref=("B", 0), az=117, wall=[(-4.46, 4.16, 5.05, 8.48)], pane=[(-1.07, -.30, 6.62, 7.64)], window=[(2.62, 3.62, 6.55, 7.60, None)], tub=[(-.98, -.24, 6.42, .34, 0)]),
        dict(ref=("B", 0), az=207, wall=[(-6.20, 5.55, 5.05, 8.48)], pane=[(-3.42, -2.48, 6.46, 7.60), (1.88, 2.88, 6.46, 7.60)]),
    ]),
    "VillageHouseB": (OCHRE, [
        dict(ref=("B", 0), az=134, wall=[(-6.95, 7.12, 5.60, 8.78)], window=[(3.76, 5.30, 6.60, 7.96, None), (-4.30, -2.80, 6.60, 7.96, TEAL), (-.55, .55, 6.60, 7.96, TEAL)], tub=[(3.58, 5.48, 6.36, .60, .36)], foot=[(-7.35, 7.50, 5.0, 5.74)]),
        dict(ref=("B", 1), az=144, wall=[(-4.16, 4.16, 5.60, 9.12)], gable=(-4.62, -.10, 4.42, 9.40, 11.34), window=[(-.72, .94, 6.62, 7.98, None), (-.52, .32, 9.82, 10.54, None)], tub=[(-.88, 1.10, 6.38, .62, .36)], foot=[(-4.62, 4.98, 5.0, 5.76)]),
    ]),
    "VillageHouseC": (LIME, [
        dict(ref=("B", 0), az=116, wall=[(-4.02, 3.62, 5.62, 8.62)], pane=[(-2.72, -1.08, 6.40, 7.74, 3, 2)], door=[(.20, 1.96, 5.65, 7.96)], foot=[(-4.18, .02, 5.0, 5.64), (2.74, 3.86, 5.0, 5.64)]),
        dict(ref=("B", 0), az=206, wall=[(-3.0, 3.0, 5.62, 9.02)], gable=(-2.86, 0, 2.86, 9.0, 10.82), pane=[(-1.18, 1.17, 6.55, 7.83, 4, 2), (-.38, .18, 9.40, 9.78, 1, 1)], foot=[(-3.12, 3.12, 5.0, 5.64)]),
    ]),
    "CottageDormer": (ROSE, [
        dict(ref=("C", 0), az=109, wall=[(-2.98, 3.08, 10.86, 13.56)], window=[(.42, 1.88, 11.76, 12.92, None), (-2.02, -.86, 11.80, 12.86, OLIVE)], foot=[(-3.08, 3.14, 9.96, 10.92)]),
        dict(ref=("C", 0), az=199, wall=[(-2.34, 2.56, 10.86, 13.76)], gable=(-2.26, .10, 2.50, 13.74, 16.58), window=[(-.66, .86, 11.80, 12.92, None), (-.28, .46, 14.40, 15.16, None)], foot=[(-2.54, 2.64, 9.96, 10.92)]),
    ]),
    "CottageLarge": (LIME, [
        dict(ref=("C", 0), az=149, wall=[(-2.96, 3.10, 14.22, 17.80)], pane=[(.84, 1.98, 15.22, 16.52)]),
        dict(ref=("C", 0), az=149, plane="farm", wall=[(None, None, 9.96, 14.30)], pane=[(.72, 1.98, 11.86, 13.08)], foot=[(-3.50, 3.66, 9.92, 10.58)]),
        dict(ref=("F", 0), az=154, wall=[(-2.72, 2.72, 19.10, 22.82)], pane=[(-.98, .90, 19.50, 21.62, 3, 3)]),
        dict(ref=("F", 0), az=154, plane="farm", wall=[(None, -1.66, 14.96, 19.30), (1.16, None, 14.96, 19.30)], foot=[(-3.44, -1.74, 14.92, 15.58), (1.30, 3.38, 14.92, 15.58)]),
    ]),
    "CottageSmall": (LIME, [
        dict(ref=("A", 0), az=129, wall=[(-2.0, 2.16, .56, 2.74)], pane=[(-.52, .36, 1.42, 2.42)], foot=[(-2.10, 2.24, -.04, .62)]),
        dict(ref=("F", 0), az=132, wall=[(-2.20, 2.06, 15.56, 17.74)], pane=[(-.36, .56, 16.42, 17.42)], foot=[(-2.26, 2.12, 14.96, 15.62)]),
        dict(ref=("B", 0), az=117, wall=[(-1.99, 2.0, 5.58, 7.98)], door=[(-.76, .74, 5.62, 7.98)], flush=True, foot=[(-2.08, -1.0, 4.96, 5.62), (1.04, 2.08, 4.96, 5.62)]),
        dict(ref=("C", 0), az=110, wall=[(-2.02, 1.97, 10.56, 12.92)], gable=(-2.02, -.02, 1.97, 12.90, 15.16), window=[(-.42, .38, 13.10, 13.92, RUST)], foot=[(-2.06, 2.0, 9.96, 10.62)]),
    ]),
    "PostHouse": (LIME, [
        dict(ref=("S2", 0), az=145, door=[(.14, 2.52, 14.0, 17.16)]),
    ]),
    "TeaHouse": (LIME, [
        dict(ref=("B", 0), az=144, wall=[(-5.12, 1.52, 5.38, 10.16)], pane=[(-3.16, -.70, 7.72, 9.52, 4, 3)]),
    ]),
    "DockHouse": (LIME, [
        dict(ref=("A", 0), az=163, pane=[(-2.42, -1.24, 5.14, 6.06), (-1.68, -.52, 3.16, 4.04)], stone=[(-4.62, 5.02, -.04, 1.93)]),
    ]),
    "Mill": (ROSE, [
        dict(ref=("C", 0), az=112, wall=[(-2.52, .40, 16.56, 18.74), (.86, 4.40, 16.56, 18.74)], pane=[(-1.64, -.72, 17.40, 18.12), (2.56, 3.46, 17.12, 18.02)], stone=[(-2.62, 4.66, 9.96, 16.10)],
             dormer=(2.06, (-.10, .95, 2.00, 20.58, 21.28), 19.72, (.56, 1.34, 20.14, 20.84))),
        dict(ref=("C", 0), az=202, wall=[(-3.40, .78, 16.56, 18.74)], pane=[(-1.86, -.76, 17.16, 18.02)], stone=[(-3.62, 1.0, 9.96, 16.22)]),
    ]),
    "FarmBarn": (SOOT, [
        dict(ref=("C", 0), az=125, barn="farm", paint=[(.70, .27, .20), (.34, .62, .66)], back=[(-2.70, 3.80, 11.20, 14.58)], foot=[(-3.35, 4.35, 9.96, 11.08)]),
        dict(ref=("C", 0), az=125, barn="shed_end", back=[(-5.40, -3.28, 10.02, 11.46)], bush=[(-5.22, 3.00, .66, .85), (-4.62, 3.00, .70, 1.08)]),
        dict(ref=("C", 0), az=215, barn="shed_side", back=[(-2.50, 2.20, 10.02, 11.46)], foot=[(2.56, 3.92, 9.96, 11.08)], bush=[(-3.24, 4.75, .72, 1.05)]),
    ]),
    "Barn": (SOOT, [
        dict(ref=("C", 0), az=132, barn="barn", fit=(-6.6, 6.6, 11.3, 13.2), paint=[(.70, .28, .20)], back=[(-6.90, 6.95, 10.02, 13.00)],
             window=[(-5.30, -4.02, 11.42, 12.56, (.70, .28, .20)), (3.86, 5.14, 11.42, 12.56, (.70, .28, .20))]),
    ]),
    "WorkshopDome": (LIME, [
        dict(ref=("G", 0), az=185, glass=[(185.7, 25.7, 77.3)]),
    ]),
}
FARM = [np.array(p) for p in ((-157.84, -98.54), (-152.27, -95.14), (-155.21, -90.06), (-160.85, -93.32))]      # 大农舍底层四角（青穗梯田那栋）


def turn(tri):
    """墙面朝向（模 90°）：竖直面按面积投票。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    a = np.linalg.norm(f, axis=1)
    n = f / np.maximum(a, 1e-9)[:, None]
    w = np.abs(n[:, 1]) < .15
    h = np.zeros(180)
    np.add.at(h, ((np.degrees(np.arctan2(n[w, 0], n[w, 2])) % 90) * 2).astype(int) % 180, a[w])
    return np.convolve(np.concatenate([h[-4:], h, h[:4]]), np.ones(5), "same")[4:-4].argmax() / 2


class Front:
    """正对着一面墙：right 往右、out 往外；depth 是旧模型最靠外的那一层离中心多远。"""

    def __init__(self, tri, az):
        q = tri.reshape(-1, 3)
        self.centre = (q.min(0) + q.max(0)) / 2
        base = turn(tri)
        yaw = np.radians(min((base + 90 * k for k in range(4)), key=lambda a: abs((a - az + 180) % 360 - 180)))
        self.out = np.array([np.sin(yaw), 0, np.cos(yaw)])
        self.right = np.array([-self.out[2], 0, self.out[0]])
        p = tri - self.centre
        self.low = np.array([(p @ self.right).min() - .2, q[:, 1].min() - .2])
        wide = np.array([(p @ self.right).max() + .2, q[:, 1].max() + .2]) - self.low
        self.depth = np.full((int(wide[1] * SCALE) + 2, int(wide[0] * SCALE) + 2), -1e9)
        geo._raster((p @ self.right - self.low[0]) * SCALE, (tri[..., 1] - self.low[1]) * SCALE, (p @ self.out).copy(), self.depth, 0)

    def patch(self, box):
        x0, x1, y0, y1 = box[:4]
        a, b = (int((v - self.low[0]) * SCALE) for v in (x0, x1))
        c, d = (int((v - self.low[1]) * SCALE) for v in (y0, y1))
        yy, xx = np.mgrid[max(c, 0):min(d + 1, self.depth.shape[0]), max(a, 0):min(b + 1, self.depth.shape[1])]
        return (xx + .5) / SCALE + self.low[0], (yy + .5) / SCALE + self.low[1], self.depth[yy, xx]

    def fit(self, box):
        """这块地方的主墙面：z = a + b x + c y，外加盖得住起伏的一点点余量。墙可以和整栋的朝向差几度（码头的石基就是）。"""
        x, y, z = (v.ravel() for v in self.patch(box))
        on = z > -1e8
        x, y, z = x[on], y[on], z[on]
        best = (0, None)
        for tilt in np.linspace(-.40, .40, 81):
            h = np.histogram(z - tilt * x, np.arange((z - tilt * x).min() - .05, (z - tilt * x).max() + .1, .04))
            smooth = np.convolve(h[0], np.ones(3), "same")
            if smooth.max() * (1.08 - abs(tilt) * .4) > best[0]:
                best = smooth.max() * (1.08 - abs(tilt) * .4), np.array([h[1][smooth.argmax()] + .02, tilt, 0])
        level = best[1]
        for reach in (.10, .06, .05):
            near = np.abs(z - np.stack([np.ones(len(x)), x, y], -1) @ level) < reach
            level = np.linalg.lstsq(np.stack([np.ones(near.sum()), x[near], y[near]], -1), z[near], rcond=None)[0]
        rest = z - np.stack([np.ones(len(x)), x, y], -1) @ level
        near = np.abs(rest) < .05
        level = level + np.array([np.percentile(rest[near], 99) + .014, 0, 0])
        return level, near.mean()

    def rise(self, plane, box):
        """窗洞里的旧玻璃比墙面还凸出多少：新玻璃要盖在它前面。花箱、藤蔓那种凸得多的不算。"""
        w, h = (box[1] - box[0]) * .12, (box[3] - box[2]) * .12
        x, y, z = (v.ravel() for v in self.patch((box[0] + w, box[1] - w, box[2] + h, box[3] - h)))
        rest = z - (plane[0] + plane[1] * x + plane[2] * y)
        flat = rest[(rest > -1) & (rest < .20)]
        return float(np.percentile(flat, 70)) if len(flat) > len(rest) * .4 else 0.0

    def at(self, plane, x, y, z=0.0):
        x, y, z = np.broadcast_arrays(np.asarray(x, float), np.asarray(y, float), np.asarray(z, float))
        far = plane[0] + plane[1] * x + plane[2] * y + z
        p = self.centre + x[..., None] * self.right + far[..., None] * self.out
        p[..., 1] = y
        return p

    def axes(self, plane):
        n = unit(self.out - plane[1] * self.right - plane[2] * UP)
        a = unit(self.right + plane[1] * self.out)
        return a, unit(np.cross(n, a) * np.sign(np.cross(n, a)[1])), n


def rng_of(*key):
    return np.random.default_rng(masonry.seed("facade", *key))


def plaster(front, plane, box, tone, key, tops, gable=None, bricks=2):
    """一块灰墙。tops：檐口高度（往下一截发暗）；gable 给了就是山尖那块三角。"""
    rng = rng_of(key, "plaster")
    stain = geo.Noise(masonry.seed("facade", key, "stain"))
    _, _, n = front.axes(plane)
    x0, x1, y0, y1 = box
    xs = np.linspace(x0, x1, max(2, int((x1 - x0) / .30) + 1))
    rows = max(2, int((y1 - y0) / .30) + 1)
    if gable:
        xs = np.unique(np.r_[xs, gable[1]])
        top = np.interp(xs, [gable[0], gable[1], gable[2]], [gable[3] + .02, gable[4], gable[3] + .02])
    else:
        top = np.full(len(xs), y1)
    f = np.linspace(0, 1, rows)[:, None]
    y = y0 + (top[None] - y0) * f
    x = np.broadcast_to(xs[None], y.shape)
    q, w = x.ravel(), y.ravel()
    p = front.at(plane, q, w)
    cloud = stain.at(q / 1.9, w / 1.3) * .6 + stain.at(q / .7 + 17, w / .9) * .4
    drip = np.clip(stain.at(q / .33 + 5, w / 3.5) + .1, 0, 1) * np.exp(-(tops - w) / 1.1)
    splash = np.exp(-(w - y0) / .42) * (.65 + .5 * np.clip(stain.at(q / .5, 9), -1, 1)) if not gable else np.zeros(len(q))
    c = tone * (1 + .10 * cloud)[:, None]
    c = c * (1 - .20 * drip[:, None] * np.array([.8, 1.0, 1.25]))
    c = c + (np.array([.36, .30, .19]) - c) * np.clip(splash * .55, 0, .6)[:, None]
    ao = 1 - .38 * np.exp(-np.clip(tops - w, 0, 9) / .30) - .20 * np.exp(-(w - y0) / .20)
    m = len(xs)
    t = []
    for r in range(rows - 1):
        i = r * m + np.arange(m - 1)
        t += [np.stack([i, i + 1, i + m + 1], -1), np.stack([i, i + m + 1, i + m], -1)]
    t = np.concatenate(t)
    if np.cross(p[t[0, 1]] - p[t[0, 0]], p[t[0, 2]] - p[t[0, 0]]) @ n < 0:
        t = t[:, ::-1]
    chunks = [(geo.pack(p, np.tile(n, (len(p), 1)), np.concatenate([np.clip(c / 2, 0, 1), np.zeros((len(p), 1))], 1), np.stack([q, w], -1), np.clip(ao, .3, 1)), t)]
    # 灰皮掉了的地方露砖：靠墙角、靠墙脚，一小簇错缝的砖
    if not gable:
        for _ in range(bricks if x1 - x0 > 3 else max(bricks - 1, 0)):
            cx, cy = (x0 + rng.uniform(.4, .9) if rng.random() < .5 else x1 - rng.uniform(.4, .9)), rng.uniform(y0 + .15, y0 + (y1 - y0) * .55)
            chunks += peel(front, plane, cx, cy, rng.uniform(.42, .72), rng.uniform(.26, .46), (x0 + .02, x1 - .02, y0 + .02), rng)
    return chunks


def peel(front, plane, cx, cy, rx, ry, limit, rng):
    long, tall, joint = .25, .085, .016
    a, b, n = front.axes(plane)
    out = []
    for r in range(int(-ry / tall) - 1, int(ry / tall) + 2):
        for k in range(int(-rx / long) - 1, int(rx / long) + 2):
            x, y = cx + (k + (r % 2) * .5) * long, cy + r * tall
            if ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2 > rng.uniform(.55, 1.15) or not (limit[0] + long / 2 < x < limit[1] - long / 2 and y - tall / 2 > limit[2]):
                continue
            hx, hy, lift = long / 2 - joint / 2, tall / 2 - joint / 2, .012 + rng.uniform(0, .006)
            ring = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
            top = np.array([front.at(plane, x + u * .94, y + v * .86, lift) for u, v in ring])
            low = np.array([front.at(plane, x + u, y + v, .001) for u, v in ring])
            p = np.concatenate([top, low])
            nn = np.concatenate([np.tile(n, (4, 1)), [unit(n * .4 + a * np.sign(u) + b * np.sign(v)) for u, v in ring]])
            t = [(0, 1, 2), (0, 2, 3)] + [q for i in range(4) for q in ((i, i + 4, (i + 1) % 4), (i + 4, (i + 1) % 4 + 4, (i + 1) % 4))]
            t = np.array(t)
            for i, tri in enumerate(t):
                if np.cross(p[tri[1]] - p[tri[0]], p[tri[2]] - p[tri[0]]) @ nn[tri].sum(0) < 0:
                    t[i] = tri[::-1]
            tint = BRICK * rng.uniform(.72, 1.28) * np.array([1, rng.uniform(.86, 1.2), rng.uniform(.8, 1.3)])
            c = np.concatenate([np.clip(np.tile(tint, (8, 1)) / 2, 0, 1), np.zeros((8, 1))], 1)
            out.append((geo.pack(p, nn, c, np.zeros((8, 2)), np.r_[np.full(4, .95), np.full(4, .45)]), t))
    return out


def reglaze(front, tri, spot, key):
    """照旧玻璃的三角原样再出一层，往外挪一点：形状、拱顶都对得上，旧窗棂还在它前面。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    area = np.linalg.norm(f, axis=1) / 2
    n = f / np.maximum(area * 2, 1e-9)[:, None]
    near = (np.linalg.norm(tri.mean(1) - np.array(spot), axis=1) < 1.8) & (area > 4) & (np.abs(n[:, 1]) < .25)
    assert near.any(), "没找到旧玻璃 %s" % (key,)
    out = (n[near] * np.sign(n[near] @ CAMERA)[:, None] * area[near, None]).sum(0) * np.array([1, 0, 1.])
    out = unit(out)
    p = tri[near].reshape(-1, 3)
    along, tall = p @ np.array([-out[2], 0, out[0]]), p[:, 1]
    uv = np.stack([(along - along.min()) / np.ptp(along), (tall - tall.min()) / np.ptp(tall)], -1)
    t = np.arange(len(p)).reshape(-1, 3)
    n = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = np.where(((n @ out) < 0)[:, None], t[:, ::-1], t)
    turned = front.place(p + out * .012)
    c = np.tile([rng_of(key, "pane").random(), np.clip(np.ptp(along) / 8, 0, 1), np.clip(np.ptp(tall) / 8, 0, 1), .92], (len(p), 1))      # 窗大，灯光也按大一倍铺开
    return geo.pack(turned, np.tile(front.turn(out), (len(p), 1)), c, uv, np.ones(len(p))), t


def pane(front, plane, box, key, z=.010, dim=1.0):
    """一扇窗的玻璃：UV 铺满 0–1；顶点色 r = 这扇窗自己的随机数，a = 屋里点没点灯。"""
    x0, x1, y0, y1 = box[:4]
    rng = rng_of(key, "pane")
    _, _, n = front.axes(plane)
    p = front.at(plane, [x0, x1, x1, x0], [y0, y0, y1, y1], z)
    t = np.array([(0, 1, 2), (0, 2, 3)])
    if np.cross(p[1] - p[0], p[2] - p[0]) @ n < 0:
        t = t[:, ::-1]
    lit = rng.uniform(.62, 1.0) * dim
    c = np.tile([rng.random(), np.clip((x1 - x0) / 4, 0, 1), np.clip((y1 - y0) / 4, 0, 1), lit], (4, 1))
    return geo.pack(p, np.tile(n, (4, 1)), c, np.array([(0, 0), (1, 0), (1, 1), (0, 1)], float), np.ones(4)), t


def bars(front, plane, pile, box, key, z=.028, frame=False, wide=.050, thick=.044):
    """窗棂；frame 时再加一圈窗框和窗台。"""
    x0, x1, y0, y1 = box[:4]
    a, b, n = front.axes(plane)
    cols, rows = (box[4], box[5]) if len(box) > 5 and not isinstance(box[4], tuple) and box[4] is not None else (max(1, int(round((x1 - x0) / .52))), max(1, int(round((y1 - y0) / .56))))
    mid = lambda x, y, lift: front.at(plane, x, y, lift)
    dark = "Sky_WoodDark"
    for i in range(1, cols):
        carpentry.plank(pile, mid(x0 + (x1 - x0) * i / cols, (y0 + y1) / 2, z), b, a, n, (y1 - y0, wide, thick), dark, (key, "v", i))
    for i in range(1, rows):
        carpentry.plank(pile, mid((x0 + x1) / 2, y0 + (y1 - y0) * i / rows, z - .004), a, b, n, (x1 - x0, wide, thick), dark, (key, "h", i))
    if not frame:
        return
    edge = .105
    for i, x in enumerate((x0 - edge / 2 + .01, x1 + edge / 2 - .01)):
        carpentry.plank(pile, mid(x, (y0 + y1) / 2, .036), b, a, n, (y1 - y0 + .02, edge, .072), "Sky_Wood", (key, "side", i))
    carpentry.plank(pile, mid((x0 + x1) / 2, y1 + edge / 2 - .01, .044), a, b, n, (x1 - x0 + edge * 2 + .10, edge * 1.15, .090), "Sky_Wood", (key, "head"))
    carpentry.plank(pile, mid((x0 + x1) / 2, y0 - .045, .075), a, b, n, (x1 - x0 + edge * 2 + .16, .085, .16), "Sky_Wood", (key, "sill"))


def shutters(front, plane, pile, box, paint, key, proud=0.0):
    """窗两边的板窗。proud：墙面另外钉过一层竖板的，要再垫出来这么多，不然两层板贴在一个面上会闪。"""
    x0, x1, y0, y1 = box[:4]
    a, b, n = front.axes(plane)
    wide = min((x1 - x0) * .48, .62)
    for side, edge in ((-1, x0 - .11), (1, x1 + .11)):
        for k in range(3):
            x = edge + side * wide * (k + .5) / 3
            carpentry.plank(pile, front.at(plane, x, (y0 + y1) / 2, .030 + proud), b, a, n, (y1 - y0 + .04, wide / 3 - .010, .036), "Sky_Wood", (key, "leaf", side, k), tint=np.array(paint) * rng_of(key, side, k).uniform(.86, 1.12))
        for k, y in enumerate((y0 + (y1 - y0) * .20, y0 + (y1 - y0) * .80)):
            carpentry.plank(pile, front.at(plane, edge + side * wide / 2, y, .058 + proud), a, b, n, (wide * .92, .085, .026), "Sky_Wood", (key, "batten", side, k), tint=np.array(paint) * .80)


def trough(front, plane, pile, box, key):
    """窗台花箱的木槽：前板两道、两头堵板、底板，下面两个托架。"""
    x0, x1, top, deep, tall = box
    a, b, n = front.axes(plane)
    wide, mid = x1 - x0, (x0 + x1) / 2
    for i in range(2):
        carpentry.plank(pile, front.at(plane, mid, top - tall * (.25 + .5 * i), deep), a, b, n, (wide, tall / 2 - .012, .045), "Sky_Wood", (key, "face", i))
    for i, x in enumerate((x0 + .02, x1 - .02)):
        carpentry.plank(pile, front.at(plane, x, top - tall / 2, deep / 2), n, b, a, (deep - .02, tall - .02, .045), "Sky_Wood", (key, "end", i))
        carpentry.plank(pile, front.at(plane, x + (.20 if i == 0 else -.20), top - tall - .05, deep * .46), n, b, a, (deep * .86, .10, .075), "Sky_WoodDark", (key, "arm", i))
    carpentry.plank(pile, front.at(plane, mid, top - tall + .02, deep / 2), a, n, b, (wide - .04, deep, .04), "Sky_WoodDark", (key, "floor"))
    carpentry.plank(pile, front.at(plane, mid, top + .008, deep + .004), a, n, b, (wide + .06, .075, .035), "Sky_WoodDark", (key, "rim"))


def door(front, plane, pile, box, key):
    """木板门；铁条、门环由 bodies.py 钉（那边才有铜铁那一批）。"""
    x0, x1, y0, y1 = box
    a, b, n = front.axes(plane)
    count = max(4, int(round((x1 - x0) / .27)))
    w = (x1 - x0) / count
    for k in range(count):
        carpentry.plank(pile, front.at(plane, x0 + w * (k + .5), (y0 + y1) / 2, .040), b, a, n, (y1 - y0, w - .012, .05), "Sky_Wood", (key, "door", k))


def stones(front, plane, pile, box, key, course, length, moss, base):
    """石脚或整面石墙：借 masonry.wall 砌一圈，只留朝外的那一面。"""
    x0, x1, y0, y1 = box
    ring = [front.at(plane, x, y0, z)[[0, 2]] for x, z in ((x0, .045), (x1, .045), (x1, -.8), (x0, -.8))]
    seen = len(pile.rows)
    low, high = (float(front.at(plane, x0, y)[1]) for y in (y0, y1))     # 摆在别的岛上的，高度跟着走
    masonry.wall(pile, ring, ring, low, high, course, length, ("facade", key), base=base, edge=.045, depth=.05, moss=moss)
    keep, out = [], front.axes(plane)[2]
    for row in pile.rows[seen:]:
        z = (row[0]["p"].mean(0) - front.at(plane, 0.0, (y0 + y1) / 2)) @ out
        if z > -.22:
            keep.append(row)
    pile.rows[seen:] = keep


def split_cells(kind, sid, chunks, size=34.0):
    """按格子写盘，一格一个网格。"""
    cells = {}
    for v, t in chunks:
        c = v["p"].mean(0)
        cells.setdefault((int(np.floor(c[0] / size)), int(np.floor(c[2] / size))), []).append((v, t))
    total = 0
    for i, key in enumerate(sorted(cells)):
        v, t = geo.merge(cells[key])
        total += geo.save("%s_%s_%02d" % (kind, sid, i), v, [t])[1]
    geo.trim("%s_%s" % (kind, sid), len(cells))
    return total


def faces(only=None, wants=None):
    """一面面墙：(件名, 第几面, 岛, 第几栋, 参照件量出来的 Front, 它的三角, 换到这一栋的变换, 规格, 墙色)。镜头永远看不到的面跳过。"""
    for model, (tone, fronts) in HOUSES.items():
        if only and only not in model:
            continue
        homes = [(name, k) for name in geo.names("VIS_") if name.endswith("_Tripo" + model) for k in range(len(roofs.split(geo.load(name))))]
        for number, spec in enumerate(fronts):
            if wants and wants not in spec:
                continue
            sid, k = spec["ref"]
            name = "VIS_%s_Tripo%s" % (sid, model)
            m = geo.load(name)
            near = roofs.split(m)[k]
            tri = m["v"][m["t"][near]].astype(float)
            front = Front(tri, spec["az"])
            source = m["v"][np.unique(m["t"][near])]
            for other, j in homes:
                q = geo.load(other)
                target = q["v"][np.unique(q["t"][roofs.split(q)[j]])]
                place = roofs.register(source, target)
                out = unit(place(front.centre + front.out) - place(front.centre))
                if out @ CAMERA < .18:
                    continue                                          # 镜头永远看不到这一面
                yield model, number, other.split("_")[1], j, front, tri, place, spec, tone


def bushes(sid):
    """这座岛上要种在墙脚的灌木：脚下的世界坐标、半径、高。"""
    out = []
    for model, number, isle, j, front, tri, place, spec, _ in faces(wants="bush"):
        if isle == sid:
            here = Placed(front, place)
            out += [(here.at(np.array([far, 0, 0]), x, geo.ISLANDS[isle][1]), r, tall) for x, far, r, tall in spec["bush"]]
    return out


def tubs(sid):
    """这座岛上的窗台花箱：槽口中点（世界坐标，贴着墙）、沿墙往右、往外、半长、多深。"""
    out = []
    for model, number, isle, j, front, tri, place, spec, _ in faces(wants="tub"):
        if isle != sid:
            continue
        here = Placed(front, place)
        plane = front.fit(spec["wall"][0])[0]
        a, b, n = here.axes(plane)
        out += [(here.at(plane, (box[0] + box[1]) / 2, box[2]), a, n, (box[1] - box[0]) / 2, box[3]) for box in spec["tub"]]
    return out


def main(only=None):
    walls, panes, wood, stone = {}, {}, {}, {}
    for model, number, isle, j, front, tri, place, spec, tone in faces(only):
        build(front, tri, place, spec, tone, (model, number, isle, j), walls.setdefault(isle, []), panes.setdefault(isle, []),
              wood.setdefault(isle, carpentry.Pile(isle + "_facade")), stone.setdefault(isle, masonry.Pile(isle + "_facade")))
        print("%-14s %d → %s%d" % (model, spec["az"], isle, j), flush=True)
    if only:
        return walls, panes, wood, stone
    folder = geo.OUT / "mesh"
    for old in [p for kind in ("wall_*", "pane_*", "wood_*_facade_*", "stone_*_facade_*") for p in folder.glob(kind + ".bytes")]:
        if not any(k in old.stem for k in ("_body_", "_dome_", "_walls_")):      # 那几批归 bodies.py、dome.py、walls.py
            old.unlink()
    total = dict(wall=sum(split_cells("wall", s, c) for s, c in walls.items() if c), pane=sum(split_cells("pane", s, c) for s, c in panes.items() if c),
                 wood=sum(p.write()[1] for p in wood.values() if p.rows), stone=sum(p.write() for p in stone.values() if p.rows))
    print("facade", total)


class Placed:
    """同一个模型摆在别处：照参照件量，落点换过去。"""

    def __init__(self, front, place):
        self.front, self.place = front, place

    def fit(self, *a, **k):
        return self.front.fit(*a, **k)

    def at(self, *a, **k):
        p = self.front.at(*a, **k)
        return self.place(p.reshape(-1, 3)).reshape(p.shape)

    def turn(self, v):
        return unit(self.place(v) - self.place(np.zeros(3)))

    def axes(self, plane):
        return tuple(self.turn(v) for v in self.front.axes(plane))

    @property
    def out(self):
        return self.turn(self.front.out)


def build(front, tri, place, spec, tone, key, walls, panes, wood, stone):
    here = Placed(front, place)
    boxes = list(spec.get("wall", []))
    if spec.get("plane") == "farm":
        home = roofs.register(*(geo.load("VIS_%s_TripoCottageLarge" % s)["v"] for s in ("C", spec["ref"][0])))
        corner = [home(np.r_[c[0], 12.0, c[1]]) for c in FARM]
        corner = sorted(corner, key=lambda c: -(c - front.centre) @ front.out)[:2]
        plane = np.array([max((c - front.centre) @ front.out for c in corner) + .02, 0, 0])
        x0, x1 = sorted((c - front.centre) @ front.right for c in corner)
        boxes = [(x0 - .01 if b[0] is None else b[0], x1 + .01 if b[1] is None else b[1], *b[2:]) for b in boxes]
    elif "barn" in spec:
        plane = barns.dress(here, front, spec, key, wood, rng_of(key, "barn"))
        walls += plaster(here, plane, spec["back"][0], tone, (key, "back"), 99, bricks=0)
    elif boxes:
        x = [min(b[0] for b in boxes), max(b[1] for b in boxes), min(b[2] for b in boxes), max(b[3] for b in boxes)]
        plane, share = front.fit(x)
        if share < .30:
            print("  ！%s 贴得住的只有 %.0f%%" % (key, share * 100))
    else:
        plane = None
    eave = max((b[3] for b in boxes), default=0)
    for i, box in enumerate(boxes):
        walls += plaster(here, plane, box, tone, (key, i), eave)
    if "gable" in spec:
        g = spec["gable"]
        peak, share = front.fit((g[0] + .6, g[2] - .6, g[3] + .05, g[3] + (g[4] - g[3]) * .5))
        if share < .30:
            peak = plane
        walls += plaster(here, peak, (g[0], g[2], g[3], g[4]), tone, (key, "gable"), g[4], gable=g)
    for i, box in enumerate(spec.get("pane", [])):
        base = plane if plane is not None else front.fit((box[0] + .08, box[1] - .08, box[2] + .08, box[3] - .08))[0]
        up = max(0.0, front.rise(base, box))
        panes.append(pane(here, base, box, (key, "pane", i), z=.010 + up))
        bars(here, base, wood, box, (*key, "pane", i), z=.028 + up)
    for i, box in enumerate(spec.get("window", [])):
        base = peak if "gable" in spec and box[2] > spec["gable"][3] else plane
        panes.append(pane(here, base, box, (key, "window", i), dim=.5 if base is not plane else 1.0))      # 阁楼的灯暗一半
        bars(here, base, wood, box, (*key, "window", i), frame=True)
        if box[4]:
            shutters(here, base, wood, box, box[4], (*key, "window", i), .030 if "barn" in spec else 0.0)
    for i, spot in enumerate(spec.get("glass", [])):
        panes.append(reglaze(here, tri, spot, (key, "glass", i)))
    for i, box in enumerate(spec.get("tub", [])):
        if box[4]:
            trough(here, plane, wood, box, (*key, "tub", i))
    for i, box in enumerate(spec.get("door", [])):
        base = plane if plane is not None else front.fit((box[0] + .1, box[1] - .1, box[2] + .3, box[3] - .5))[0]
        door(here, base, wood, box, (*key, "door", i))
    for i, box in enumerate(spec.get("foot", [])):
        base = plane if spec.get("plane") or spec.get("flush") else front.fit(box)[0]
        stones(here, base, stone, (box[0], box[1], box[2], box[3]), (*key, "foot", i), .34, .62, .55, masonry.LIME * .92)
    for i, box in enumerate(spec.get("stone", [])):
        stones(here, front.fit(box)[0], stone, box, (*key, "stone", i), .46, .92, .45, masonry.LIME * .88)
    if "dormer" in spec:
        far, g, low, hole = spec["dormer"]
        face = np.array([far, 0, 0])
        walls += plaster(here, face, (g[0], g[2], low, g[4]), tone, (key, "dormer"), g[4], gable=g)
        panes.append(pane(here, face, hole, (key, "dormer"), dim=.6))
        bars(here, face, wood, hole, (*key, "dormer"), frame=True)
    if spec.get("plane") == "farm":                                   # 两层之间压一道木梁
        a, b, n = here.axes(plane)
        carpentry.plank(wood, here.at(plane, (x0 + x1) / 2, spec["wall"][0][3] - .06, .05), a, b, n, (x1 - x0 + .12, .30, .16), "Sky_WoodDark", (*key, "beam"))


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
