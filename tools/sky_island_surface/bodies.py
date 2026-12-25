"""旧屋身重做：out/mesh/{wall,stone,wood,roof,brass,pane}_<岛>_body_*.bytes。

旧房子是一块块分开的壳拼成的，减面时贴图全拉花了：石阶像泡沫块，梁像纸条，墙角粘着几片纸一样的叶子。
这里把每栋拆成壳，按贴图颜色和形状认出是什么料，再照它的平面一块块重做：
  石   台面铺石板，立面错缝砌块，后面垫一层填缝土；窄的、弯的留外形换石面
  木   方料按主轴换成倒角木枋，弯的、拼起来的留外形换木纹
  灰墙 旧墙面分细了重刷：檐下发暗、墙脚溅泥（正脸由 facade.py 另盖一层）
  砖   小砖错缝；瓦：新屋面没盖到的披檐补铺瓦
  叶   不要，由 plants.py 在原地种灌木、往墙上爬藤（greens）
  陶盆、木桶、草捆、纸灯、缆桩、烟囱、碎成几块的石台、门：整件重做，见 bodyprops.py
外形处处贴着旧件，碰撞体还是旧网格那一份。镜头永远看不到的面只留挡光的大块。圆顶工坊的圆顶和鼓墙由 dome.py 做。
在 facade.py 之后跑（facade 会清掉 wall_*，masonry、carpentry 会清掉 stone_*、wood_*）。
用法：python -X utf8 bodies.py [件名片段]
"""
import colorsys
import re
import sys
from functools import cached_property, lru_cache
from pathlib import Path

import numba
import numpy as np
import shapely
import shapely.geometry as sg
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bodyprops  # noqa: E402
import carpentry  # noqa: E402
import geo  # noqa: E402
import masonry  # noqa: E402
import roofs  # noqa: E402
from geo import unit  # noqa: E402

UP = np.array([0, 1., 0])
FORWARD, RIGHT = unit(np.array([-.287, -.819, .497])), unit(np.array([.866, 0, .5]))     # 游戏镜头：俯 55°、偏 330°
HIGH = np.cross(FORWARD, RIGHT) * (1 if np.cross(FORWARD, RIGHT)[1] > 0 else -1)
PX = 14.0
MODELS = ("CottageSmall", "CottageLarge", "CottageDormer", "VillageHouseA", "VillageHouseB", "VillageHouseC", "TeaHouse", "DockHouse", "Barn", "FarmBarn",
          "PostHouse", "WorkshopShed", "WorkshopDome", "LookoutTower", "Temple", "PavilionHall", "CherryPavilion", "ShrinePavilion", "Mill")
NUDGE = {("Mill", 13): .012}                                    # 和别的石面正好一样高的，抬一点，免得贴在一起闪
# 贴图颜色认不准的壳，逐块指明：件名 → {料: 壳号}。壳号按面积从大到小排，以 LOOK 里那一栋为准，别的栋按三角数和面积对过去
LOOK = {"CottageSmall": "B", "CottageLarge": "F", "CherryPavilion": "S1", "ShrinePavilion": "D"}
MARK = {
    "DockHouse": dict(under=(3,), wood=(10, 15, 48, 49, 50, 54, 57, 59, 68), leaf=(60, 78, 127, 141, 144), bollard=(37, 38, 41, 42), crate=(43,), rope=(70, 86), chimney=(46,), pot=(100,),
                      drop=(7, 83, 85, 97, 112, 115, 116, 125, 126, 128, 132, 142, 148)),                # 7：和正墙贴在同一个面上的另一张皮
    "CottageSmall": dict(chimney=(5,), pot=(11,), plaster=(0,), drop=(8, 77, 85, 123)),
    "TeaHouse": dict(plaster=(0, 3, 4, 23), wood=(2, 17, 19, 41, 55, 104), pot=(37,), lantern=(39, 40), drop=(78, 79, 85, 108, 109), under=(6, 8), stone=(33, 52)),
    "VillageHouseA": dict(under=(1,), chimney=(2,), pot=(33,), post=(6, 11, 16, 18), wood=(30, 49, 53, 63, 66), leaf=(73, 90, 94, 77), lantern=(43,),
                          # 67 是台阶外一张孤零零的石片，134 是灯笼顶上的薄片；其余是窗台花箱里的旧花叶碎片，plants.tubs 重新种过了
                          drop=(67, 134, 81, 91, 105, 112, 116, 124, 125, 126, 129, 131, 136, 137, 141, 142, 143, 144, 145, 146, 147, 149, 152, 153, 155)),
    "VillageHouseB": dict(under=(0,), wood=(4, 10, 34, 36, 37, 44), chimney=(9,), drop=(56, 57), quoin=(24, 30, 31, 32, 38, 40, 50, 54, 60, 69), leaf=(55, 79, 83, 87, 90, 93, 98, 105, 108, 172)),
    "VillageHouseC": dict(chimney=(5,), drop=(80,), wood=(6, 28), glass=(8,)),
    "Barn": dict(dark=(1,), straw=(29, 57, 78), hay=(42, 44, 48, 50)),
    "CottageDormer": dict(plaster=(0,), chimney=(2,), drop=(17,), under=(1,), wood=(5, 46)),
    "FarmBarn": dict(dark=(0,), under=(1, 12, 49), wood=(3, 13, 27, 28, 42, 62)),
    "ShrinePavilion": dict(podium=(1, 12, 15, 17, 20), post=(3, 5), wood=(6, 8, 11), stone=(2, 9, 13, 14), cloth=(23,), under=(0,), drop=(45,)),
    "CottageLarge": dict(under=(1,), plaster=(0, 3), deck=(6,), chimney=(7,), wood=(11, 17, 37, 49, 50, 57, 132), door=(24,), pot=(28, 158), sconce=(207,), drop=(274,), stone=(51,), quoin=(8, 40, 42, 45, 46, 93, 113, 122, 126, 127, 163)),
    "Temple": dict(under=(1, 7, 8, 69), pot=(46, 53, 55, 81, 83, 94), leaf=(93,), drop=(113, 147, 157)),
    "WorkshopShed": dict(stone=(1, 2, 12, 13, 30, 37, 59), leaf=(186, 241), drop=(228, 254)),
    "Mill": dict(chimney=(21,), drop=(2, 3, 5, 7, 12, 38, 39, 44, 45, 53, 55, 75, 78, 79, 81, 82, 83, 88, 89, 90, 94, 146, 147, 148, 165, 168, 201, 202, 205, 206, 208, 213, 217, 267, 283, 284, 286, 287, 299, 311, 312, 313)),
    "WorkshopDome": dict(stone=(7, 8, 11, 18, 24, 25, 34, 35, 40, 45, 73), clay=(19,), copper=(20,), chimney=(9,), plaster=(3,), keg=(42, 43, 65), pot=(81, 83), cloth=(39,), sconce=(156, 162, 175),
                         wood=(37, 41, 54, 55, 58, 60, 61, 63, 66, 70, 76, 84, 97, 101, 103, 107, 108, 110, 111, 112, 114, 116, 118, 119, 120, 123, 131, 133, 135, 138, 140, 141, 143, 149, 154, 161, 183),
                         drop=(15, 16, 21, 26, 27, 28, 29, 48, 52, 64, 67, 75, 77, 80, 82, 86, 91, 95, 129, 152, 187, 191, 192, 196, 201, 212)),
    "PavilionHall": dict(finial=(56,)),
    "CherryPavilion": dict(pot=(19, 20), column=(14,), finial=(26,)),
    "PostHouse": dict(plaster=(1,), under=(3,), chimney=(7,), drop=(37, 133), wood=(23,), crate=(25, 26), iron=(33, 100, 106, 134), stone=(99, 101), deck=(11,), leaf=(17,)),
    "LookoutTower": dict(keep=(0,), stone=(66,), wood=(10, 13, 20, 24, 25, 27, 35, 37, 43, 47, 52, 62, 75), deck=(7,),
                         rubble=(90, 91, 95, 99, 109, 112, 114, 122, 128, 138, 139),
                         drop=(2, 3, 4, 5, 8, 12, 16, 17, 18, 22, 23, 32, 40, 48, 55, 68, 73, 74, 86, 88, 98, 100, 130, 134, 189, 244, 272)),      # 四根石墩和背后的石阶由 bodyprops.piers 重砌

}
STEPS = {"PostHouse": 1.75, "TeaHouse": 1.75}                                     # 墙上低于这个高度的面算石头（台阶边墙、墙脚）；没写的 1.15
TIMBER = ("Barn", "FarmBarn", "WorkshopShed")                  # 整栋是木架子：灰一点的也算木头
PLASTER = {"VillageHouseA": (.80, .71, .55), "VillageHouseB": (.80, .71, .55)}
GRAIN = np.array([.540, .454, .286])                           # 石面那层颗粒贴图的平均色：要什么颜色就先除掉它
CLAY, BRICK, IRON = np.array([.46, .20, .11]) / GRAIN, np.array([.42, .185, .105]) / GRAIN, np.array([.10, .095, .09])
BASES = {"Temple": masonry.LIME * .98, "PavilionHall": masonry.LIME * .98, "ShrinePavilion": masonry.LIME * .96}


# ---------------------------------------------------------------- 拆壳、认料
def split(tri, tol=.004):
    """顶点挨着的三角算一块壳，按面积从大到小编号。"""
    q = np.round(tri.reshape(-1, 3) / tol).astype(np.int64)
    _, inv = np.unique(q, axis=0, return_inverse=True)
    inv = inv.reshape(-1, 3)
    n = inv.max() + 1
    g = coo_matrix((np.ones(len(inv) * 2), (np.r_[inv[:, 0], inv[:, 1]], np.r_[inv[:, 1], inv[:, 2]])), shape=(n, n))
    lab = connected_components(g, False)[1][inv[:, 0]]
    order = np.argsort(-np.bincount(lab, areas(tri)), kind="stable")
    back = np.empty(len(order), int)
    back[order] = np.arange(len(order))
    return back[lab]


def areas(tri):
    return np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2


def guess(color, tri, model=""):
    """贴图平均色（线性）和形状 → 料。"""
    h, s, v = colorsys.rgb_to_hsv(*np.clip(color, 0, 1) ** (1 / 2.2))
    h *= 360
    size, area = np.ptp(tri.reshape(-1, 3), axis=0), areas(tri)
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    slope = np.abs(f[:, 1]) / np.maximum(np.linalg.norm(f, axis=1), 1e-9)
    if 42 < h < 150 and s > .30:
        return "leaf"
    if area.sum() > 14 and area[(slope > .30) & (slope < .97)].sum() > area.sum() * .45 and max(size[0], size[2]) > 3.6:
        return "under"                                          # 旧瓦面：新瓦底下的衬底
    if v < .30:
        return "iron"
    if s < .42 and v < .58:
        return "glass"
    if h < 27.6 and s > .50 and v > .665:
        return "clay"
    if s > .50 or s > .455 and v < .60 or model in TIMBER and s > (.36 if model == "Barn" else .415):
        return "wood"
    if v > .715 and s < .42:
        return "plaster" if max(size[0], size[2]) > 2.7 else "column" if size[1] > .75 else "stone"
    return "stone"


@numba.njit(cache=True)
def _ids(x, y, z, dep, who, first):
    h, w = dep.shape
    for i in range(len(x)):
        ar = (x[i, 1] - x[i, 0]) * (y[i, 2] - y[i, 0]) - (x[i, 2] - x[i, 0]) * (y[i, 1] - y[i, 0])
        if abs(ar) < 1e-9:
            continue
        for r in range(max(int(y[i].min()), 0), min(int(y[i].max()) + 2, h)):
            for c in range(max(int(x[i].min()), 0), min(int(x[i].max()) + 2, w)):
                fx, fy = c + .5, r + .5
                a = ((x[i, 1] - fx) * (y[i, 2] - fy) - (x[i, 2] - fx) * (y[i, 1] - fy)) / ar
                b = ((x[i, 2] - fx) * (y[i, 0] - fy) - (x[i, 0] - fx) * (y[i, 2] - fy)) / ar
                d = 1 - a - b
                if a < -1e-6 or b < -1e-6 or d < -1e-6:
                    continue
                q = a * z[i, 0] + b * z[i, 1] + d * z[i, 2]
                if q < dep[r, c] - (.004 if first < 0 else 0):
                    dep[r, c] = q
                    who[r, c] = first + i if first >= 0 else -1


@lru_cache(None)
def cover(sid):
    """这座岛上盖在旧屋外面的新件（瓦、立面、木作、石作）。"""
    import view
    rows = []
    for kind in ("roof", "wall", "wood", "stone", "brass", "paint", "glow", "cloth", "fruit"):
        for path in sorted((geo.OUT / "mesh").glob("%s_%s_*.bytes" % (kind, sid))):
            if "_body_" in path.stem or "_dome_" in path.stem:
                continue
            v, t = view.load(path.stem)
            rows.append(v["p"].astype(float)[np.concatenate(t)])
    return np.concatenate(rows)


def seen(sid, tri):
    """每个旧三角从镜头能看到的九个方向里，最多露出多少平方米。"""
    mid, most = tri.reshape(-1, 3).mean(0), np.zeros(len(tri))
    reach = np.linalg.norm(tri.reshape(-1, 3) - mid, axis=1).max() + 1.0
    new = cover(sid)
    new = new[np.linalg.norm(new.mean(1) - mid, axis=1) < reach + 2]
    size = int(reach * 2 * PX)
    for yaw in (-17, 0, 17):
        for pitch in (-10, 0, 10):
            look = FORWARD + RIGHT * np.tan(np.radians(yaw)) + HIGH * np.tan(np.radians(pitch))
            look = unit(look)
            right = unit(np.cross(UP, look))
            up = np.cross(look, right)
            dep, who = np.full((size, size), 1e9), np.full((size, size), -1, np.int64)
            for part, first in ((tri, 0), (new, -1)):
                q = part - mid
                _ids((q @ right + reach) * PX, (q @ up + reach) * PX, q @ look, dep, who, first)
            hit = who[who >= 0]
            most = np.maximum(most, np.bincount(hit, minlength=len(tri)) / PX ** 2)
    return most


def buildings(only=None):
    """(件名, 岛, 网格名, 第几栋, 三角编号, 网格)。"""
    for name in geo.names("VIS_"):
        hit = re.fullmatch(r"VIS_([A-Z]\d?)_Tripo(\w+)", name)
        if not hit or hit[2] not in MODELS or only and only not in hit[2]:
            continue
        m = source(name)
        for k, near in enumerate(roofs.split(m)):
            yield hit[2], hit[1], name, k, np.nonzero(near)[0], m


@lru_cache(None)
def source(name):
    """旧网格。磨坊先裁掉木槽伸进水轮的那截和老虎窗探出来的前檐（waterwheel.py、facade.py 重做了）。"""
    if name != "VIS_C_TripoMill":
        return geo.load(name)
    import mend
    v, t, _ = mend.mill()
    return dict(v=v["p"].astype(float), t=t, tl=t, n=v["n"][:, :3].astype(float) / 127, uv=v["t"].astype(float), mats=geo.load(name)["mats"])


class Shell:
    def __init__(self, number, kind, tri, ids, show, color, tint=None):
        self.number, self.kind, self.tri, self.ids, self.show, self.color, self.tint = number, kind, tri, ids, show, color, tint

    @cached_property
    def parts(self):
        return faces(self.tri, self.show)

    def cut(self):
        """上半截木柱、下半截石座连成一块的：按贴图颜色找分界的高度。返回（分界以上的三角，上下饱和度差，上半截的饱和度）。"""
        mid, size = self.tri.mean(1)[:, 1], areas(self.tri)
        warm = np.array([colorsys.rgb_to_hsv(*np.clip(c, 0, 1) ** (1 / 2.2))[1] for c in self.tint]) * size
        best = (-9, None, 0)
        for c in np.linspace(self.tri[..., 1].min() + .25, self.tri[..., 1].max() - .5, 14):
            high = mid > c
            if size[high].sum() > .15 * size.sum() < size[~high].sum() * 1.0001:
                a, b = warm[high].sum() / size[high].sum(), warm[~high].sum() / max(size[~high].sum(), 1e-9)
                best = max(best, (a - b, high, a), key=lambda r: r[0])
        return best[1], best[0], best[2]


@lru_cache(None)
def shells(name, k):
    """一栋旧房子的每块壳：料、三角、露出多少、平均色。"""
    model, sid = name.split("Tripo")[1], name.split("_")[1]
    m = source(name)
    ids = np.nonzero(roofs.split(m)[k])[0]
    tri = m["v"][m["t"][ids]].astype(float)
    lab, area, color = split(tri), areas(tri), roofs.colours(m, name)[ids]
    show = seen(sid, tri)
    out = []
    for n in range(lab.max() + 1):
        q = lab == n
        if area[q].sum() < 1e-4:
            continue
        mean = (color[q] * area[q, None]).sum(0) / area[q].sum()
        out.append(Shell(n, guess(mean, tri[q], model), tri[q], ids[q], show[q], mean, color[q]))
    whole = sum(areas(s.tri).sum() for s in out)
    for s in out:
        if len(s.tri) == 1 and s.kind != "leaf":                   # 孤零零一张三角：旧模型的渣，悬在半空像根刺
            s.kind = "drop"
    known = set()
    for kind, count, share, form in marked(model, name, k, out, whole):
        for s in out:                                              # 一模一样的几块（四根柱子）一起认
            if alike(s, whole, count, share, form):
                s.kind = kind
                known.add(id(s))
    for s in out:
        size = np.ptp(s.tri.reshape(-1, 3), axis=0)
        if s.kind in ("plaster", "column", "stone", "wood") and id(s) not in known and max(size[0], size[2]) < 1.5 and size[1] > 1.9:
            high, gap, top = s.cut()
            if high is not None and gap > .075 and top > .44:
                s.kind = "post"
    for pot in [s for s in out if s.kind == "pot"]:                 # 盆里的土、枝叶：盆和土重做，花草由 plants.py 种
        q = pot.tri.reshape(-1, 3)
        low, high = q.min(0), q.max(0)
        r = max(high[0] - low[0], high[2] - low[2]) / 2
        for s in out:
            p = s.tri.reshape(-1, 3)
            c = (p.min(0) + p.max(0)) / 2
            if s.kind not in ("pot", "leaf") and np.hypot(*(c - (low + high) / 2)[[0, 2]]) < r * 1.2 and p[:, 1].min() > low[1] + .3 * (high[1] - low[1]) and p[:, 1].max() < high[1] + 1.7 and max(np.ptp(p[:, 0]), np.ptp(p[:, 2])) < r * 3.4:
                s.kind = "drop"
    return out


@lru_cache(None)
def look(model):
    """MARK 里的壳号照哪一栋数的。"""
    for name in geo.names("VIS_"):
        hit = re.fullmatch(r"VIS_([A-Z]\d?)_Tripo(\w+)", name)
        if hit and hit[2] == model and LOOK.get(model, hit[1]) == hit[1]:
            return name


SHAPES = {}
SHAPED = True                                                  # 对号时看不看外形；只有守卫做反向验证时关掉


def alike(shell, whole, count, share, form):
    """这块壳是不是表里那一件：三角数、面积、外形（高、长、宽）都要对上。只看前两样，会把五级台阶认成一根缆桩。"""
    if len(shell.tri) != count or abs(areas(shell.tri).sum() / whole / share - 1) >= .02:
        return False
    return not SHAPED or stray(shell, whole, form) is None


def stray(shell, whole, form):
    """外形差出一成（外加两厘米）就给出两边的高、长、宽，对得上给 None。"""
    size = girth(shell.tri)
    want = form * whole ** .5
    return None if np.abs(size - want).max() < .10 * want.max() + .02 else (size.round(2).tolist(), want.round(2).tolist())


def audit(only=None):
    """打包前的对号复查：每栋房子照表认出来的壳，再拿表里那一件的外形量一遍。返回（认了几块, [认错的]）。"""
    count, wrong = 0, []
    for model, _, name, k, _, _ in buildings():
        if only and model != only:
            continue
        out = shells(name, k)
        whole = sum(areas(s.tri).sum() for s in out)
        own = {n for row in MARK.get(model, {}).values() for n in row} if (name, k) == (look(model), 0) else ()
        for kind, tris, share, form in marked(model, name, k, out, whole):
            for s in out:
                if s.number in own or not alike(s, whole, tris, share, form):
                    continue
                count += 1
                off = stray(s, whole, form)
                if off:
                    wrong.append((name, k, s.number, kind, *off))
    return count, wrong


def girth(tri):
    """一块壳的高、水平最长、水平最窄（沿自己的主轴量，和朝向无关）。"""
    q = tri.reshape(-1, 3)
    low, high = np.linalg.eigvalsh(np.cov(q[:, [0, 2]].T)).clip(0)
    return np.array([np.ptp(q[:, 1]), 12 ** .5 * high ** .5, 12 ** .5 * low ** .5])


def marked(model, name, k, out, whole):
    """MARK 换成 (料, 三角数, 占整栋面积的几成, 外形除以整栋面积的平方根)。"""
    if model not in MARK:
        return ()
    if model not in SHAPES:
        base, total = out, whole
        if (name, k) != (look(model), 0):
            shells(look(model), 0)                                 # 先数那一栋，顺带把 SHAPES 填上
            return SHAPES[model]
        book = {s.number: s for s in base}
        SHAPES[model] = tuple((kind, len(book[n].tri), areas(book[n].tri).sum() / total, girth(book[n].tri) / total ** .5) for kind, row in MARK[model].items() for n in row if n in book)
    return SHAPES[model]


# ---------------------------------------------------------------- 平面
class Face:
    """一块壳里共面又相连的三角：标架 a（沿面横着）、n（朝外）、b（顺坡往下或往上），a × n = b。"""

    def __init__(self, tri, show, pick):
        self.tri, self.show, self.pick = tri, float(show.sum()), pick
        f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
        self.n = unit(f.sum(0))
        self.area = float(np.linalg.norm(f, axis=1).sum() / 2)
        q = tri.reshape(-1, 3)
        if abs(self.n[1]) > .94:
            hull = sg.MultiPoint(q[:, [0, 2]]).convex_hull
            ring = np.array(hull.minimum_rotated_rectangle.exterior.coords)[:3] if hull.area > 1e-4 else np.array([(0, 0), (1., 0), (1, 1)])
            side = np.diff(ring, axis=0)
            e = side[np.argmax(np.linalg.norm(side, axis=1))]
            a = np.array([e[0], 0, e[1]])
            a = a - self.n * (a @ self.n)
        else:
            a = np.cross(self.n, UP)
        self.a = unit(a)
        self.b = np.cross(self.a, self.n)
        self.c = q.mean(0)
        far = (q - self.c) @ self.n
        self.level, self.low, self.top = float(np.percentile(far, 65)), float(far.min()), float(far.max())

    @property
    def shape(self):
        """在 (a, b) 平面里的形状。"""
        q = np.stack([(self.tri - self.c) @ self.a, (self.tri - self.c) @ self.b], -1)
        rows = [sg.Polygon(t) for t in q]
        rows = [t.buffer(.004, join_style=2) for t in rows if t.area > 1e-5]
        return shapely.union_all(rows).buffer(-.004, join_style=2).buffer(0) if rows else sg.Polygon()


def faces(tri, show, angle=11.0, step=.05):
    """把一块壳分成一个个平面。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    size = np.linalg.norm(f, axis=1)
    good = np.nonzero(size > 1e-7)[0]
    tri, show, f, size = tri[good], show[good], f[good], size[good]
    if not len(tri):
        return []
    n = f / size[:, None]
    q = np.round(tri.reshape(-1, 3) / .004).astype(np.int64)
    _, v = np.unique(q, axis=0, return_inverse=True)
    v = v.reshape(-1, 3)
    edge = {}
    for i in range(len(tri)):
        for k in range(3):
            edge.setdefault(tuple(sorted((v[i, k], v[i, (k + 1) % 3]))), []).append(i)
    near = {i: set() for i in range(len(tri))}
    for ring in edge.values():
        for i in ring:
            near[i].update(ring)
    left, out, cosine = set(range(len(tri))), [], np.cos(np.radians(angle))
    for start in np.argsort(-size):
        if start not in left:
            continue
        left.discard(start)
        d, c, group, front = n[start], tri[start].mean(0), [start], [start]
        while front:
            i = front.pop()
            for j in near[i]:
                if j in left and n[j] @ d > cosine and np.abs((tri[j] - c) @ d).max() < step:
                    left.discard(j)
                    group.append(j)
                    front.append(j)
        out.append(Face(tri[group], show[group], good[group]))
    return out


class Tilt:
    """masonry 的铺石函数在水平面上铺；套上这一层，就铺到任意朝向的面上。"""

    def __init__(self, pile, face, level):
        self.pile, self.face, self.o = pile, face, face.c + face.n * level

    def add(self, p, n, t, tint, ao, moss=0.0):
        axes = np.stack([self.face.a, self.face.n, self.face.b])
        self.pile.add(self.o + np.asarray(p, float) @ axes, np.asarray(n, float) @ axes, t, tint, ao, moss)


def split_rows(shape, tall, long, rng, square=False):
    """错缝分块：一行行、一块块切开。"""
    x0, y0, x1, y1 = shape.bounds
    rows = max(1, int(round((y1 - y0) / tall)))
    ys = np.linspace(y0, y1, rows + 1)
    if rows > 2 and not square:
        ys[1:-1] += rng.uniform(-.10, .10, rows - 1) * (y1 - y0) / rows
    for r in range(rows):
        band = shape.intersection(sg.box(x0 - 1, ys[r], x1 + 1, ys[r + 1]))
        for g in getattr(band, "geoms", [band]):
            if g.geom_type != "Polygon" or g.area < 1e-3:
                continue
            u0, _, u1, _ = g.bounds
            count = max(1, int(round((u1 - u0) / long)))
            w = (u1 - u0) / count
            cut = np.r_[u0, u0 + w * (np.arange(count) + .5), u1] if r % 2 and w > .24 else np.linspace(u0, u1, count + 1)
            if len(cut) > 2 and not square:
                cut[1:-1] += rng.uniform(-.14, .14, len(cut) - 2) * w
            for a, b in zip(cut[:-1], cut[1:]):
                piece = g.intersection(sg.box(a, ys[r] - 1, b, ys[r + 1] + 1))
                for part in getattr(piece, "geoms", [piece]):
                    if part.geom_type == "Polygon" and part.area > 4e-4:
                        yield part


# ---------------------------------------------------------------- 各种料
def raw(pile, tri, tint, ao=.9, sink=0.0, moss=0.0, smooth=None):
    """照抄外形：一面一个法线（smooth 给了就用它）。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    size = np.linalg.norm(f, axis=1)
    good = size > 1e-8
    tri, f = tri[good], f[good] / size[good, None]
    if not len(tri):
        return
    n = np.repeat(f[:, None], 3, 1).reshape(-1, 3)
    p = (tri - f[:, None] * sink).reshape(-1, 3)
    if smooth is not None:
        n = unit(n * .35 + smooth[good].reshape(-1, 3))
    pile.add(p, n, np.arange(len(p)).reshape(-1, 3), tint, ao, moss)


def shrink(tri, push):
    """整块壳往里缩，第 i 张面缩 push[i]：同一个角点上的几张面合起来解一个位移。逐面缩的话，台阶的阴角会裂开一条能看穿的缝。"""
    d = unit(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]) + 1e-12)
    _, v = np.unique(np.round(tri.reshape(-1, 3) / .004).astype(np.int64), axis=0, return_inverse=True)
    v, n, much = v.reshape(-1), np.repeat(d, 3, 0), np.repeat(np.asarray(push, float), 3)
    a, b = np.tile(np.eye(3) * .02, (v.max() + 1, 1, 1)), np.zeros((v.max() + 1, 3))
    np.add.at(a, v, n[:, :, None] * n[:, None])
    np.add.at(b, v, -much[:, None] * n)
    move = np.linalg.solve(a, b[..., None])[..., 0]
    long = np.linalg.norm(move, axis=1, keepdims=True)
    move *= np.minimum(1, 2.2 * max(much.max(), 1e-9) / np.maximum(long, 1e-9))
    return tri + move[v].reshape(-1, 3, 3)


def soften(tri):
    """弯面的顶点法线：同一位置、夹角小的几个面取平均。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    d = unit(f + 1e-12)
    _, v = np.unique(np.round(tri.reshape(-1, 3) / .004).astype(np.int64), axis=0, return_inverse=True)
    v = v.reshape(-1, 3)
    around = {}
    for i in range(len(tri)):
        for k in range(3):
            around.setdefault(v[i, k], []).append(i)
    out = np.zeros_like(tri)
    for i in range(len(tri)):
        for k in range(3):
            ring = np.array(around[v[i, k]])
            close = d[ring] @ d[i] > .70
            out[i, k] = f[ring[close]].sum(0)
    return unit(out + 1e-12)


def stonework(piles, sid, model, shell, key, only=None):
    """石作：大面铺板、砌块，窄条和弯面留外形。only 只做挑出来的几个平面。"""
    pile, rng = piles("stone", sid), np.random.default_rng(masonry.seed("body", key))
    base = np.asarray(BASES.get(model, masonry.LIME * .93), float)
    small, curved, push = [], soften(shell.tri), np.zeros(len(shell.tri))
    for i, face in enumerate(shell.parts if only is None else only):
        if face.show < .02:
            if face.area > .35 or face.n @ FORWARD < -.12:
                raw(pile, face.tri, base * .8, .7)
            continue
        shape = face.shape
        ring = np.array(shape.minimum_rotated_rectangle.exterior.coords) if shape.area > 1e-3 else np.zeros((3, 2))
        side = np.linalg.norm(np.diff(ring, axis=0), axis=1)[:2]
        if shape.area < .07 or min(side) < .15 or shape.area < face.area * .5:
            small.append(face)
            continue
        flat = face.n[1] > .80
        big = face.area > 30
        tall, long = ((.62, 1.0) if not big else (.92, 1.45)) if flat else (.33, .66)
        lean = Tilt(pile, face, face.level + .006)
        moss = .34 if flat else .40
        for j, part in enumerate(split_rows(shape, tall, long, rng)):
            masonry.slabs(lean, part, 0.0, ("body", key, i, j), base=base, gap=.007, bevel=.030, drop=.060, moss=moss, sink=.007, spread=.085)
        push[face.pick] = face.top - face.level + .035
    if push.any():                                                 # 石缝的底子
        raw(pile, shrink(shell.tri, push)[push > 0], masonry.SOIL * 1.5, .55)
    tint = masonry.tone(rng, base, .05)
    for face in small:
        raw(pile, face.tri, tint * rng.uniform(.94, 1.06), .88, moss=.25, smooth=curved[face.pick])


def brickwork(piles, sid, model, shell, key):
    """烟囱、砖垛：小砖错缝；太小的、弯的当陶件。"""
    pile, rng = piles("stone", sid), np.random.default_rng(masonry.seed("brick", key))
    curve = soften(shell.tri)
    parts = faces(shell.tri, shell.show)
    main = [f for f in parts if f.area > .12 and f.show > .01 and abs(f.n[1]) < .5]
    if sum(f.area for f in main) < .45 * sum(f.area for f in parts):
        raw(pile, shell.tri, CLAY * rng.uniform(.90, 1.10), .85, smooth=curve)
        return
    push = np.zeros(len(shell.tri))
    for face in main:
        push[face.pick] = face.top - face.level + .012
    raw(pile, shrink(shell.tri, push)[push > 0], np.array([.62, .56, .46]), .55)
    for i, face in enumerate(parts):
        if face not in main:
            raw(pile, face.tri, CLAY * .95, .9)
            continue
        for part in split_rows(face.shape, .098, .27, rng, square=True):
            x0, y0, x1, y1 = part.bounds
            if part.area < (x1 - x0) * (y1 - y0) * .55 or min(x1 - x0, y1 - y0) < .04:
                continue
            tint = BRICK * rng.uniform(.74, 1.26) * np.array([1, rng.uniform(.88, 1.16), rng.uniform(.85, 1.25)])
            tile(Tilt(pile, face, face.level + rng.uniform(-.004, .006)), x0 + .006, x1 - .006, y0 + .006, y1 - .006, tint)


def tile(pile, x0, x1, y0, y1, tint, edge=.010, deep=.030):
    """一块砖：正面加四条倒角。"""
    low = np.array([(x0, -deep, y0), (x1, -deep, y0), (x1, -deep, y1), (x0, -deep, y1)])
    top = np.array([(x0 + edge, 0, y0 + edge), (x1 - edge, 0, y0 + edge), (x1 - edge, 0, y1 - edge), (x0 + edge, 0, y1 - edge)])
    side = np.array([(-1., 0, -1), (1, 0, -1), (1, 0, 1), (-1, 0, 1)]) * .5
    p, n = np.concatenate([top, low]), np.concatenate([np.tile(UP, (4, 1)), unit(side + UP * .5)])
    t = np.array([(0, 1, 2), (0, 2, 3)] + [q for i in range(4) for q in ((i, i + 4, (i + 1) % 4), (i + 4, (i + 1) % 4 + 4, (i + 1) % 4))])
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
    t = np.where(((f * n[t].sum(1)).sum(1) < 0)[:, None], t[:, ::-1], t)
    pile.add(p, n, t, tint, np.r_[np.full(4, .96), np.full(4, .42)])


def brace(tri):
    """方料的主轴：最大的面定一根，和它垂直的最大的面定第二根。返回中心、三根轴、尺寸、面积占满多少。"""
    f = np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0])
    size = np.linalg.norm(f, axis=1)
    d = f / np.maximum(size, 1e-12)[:, None]
    best = lambda ok: d[np.argmax([size[(np.abs(d @ q) > .985) & ok].sum() if ok[i] else 0 for i, q in enumerate(d)])]
    n = best(np.ones(len(d), bool))
    flat = np.abs(d @ n) < .20
    if not flat.any():
        return None
    b = best(flat)
    b = unit(b - n * (b @ n))
    axes = np.stack([np.cross(b, n), b, n])
    q = tri.reshape(-1, 3) @ axes.T
    low, high = q.min(0), q.max(0)
    e = np.maximum(high - low, 1e-6)
    return (low + high) / 2 @ axes, axes, e, size.sum() / 2 / (2 * (e[0] * e[1] + e[1] * e[2] + e[0] * e[2]))


def timber(pile, face, tone, key):
    """一个平面贴一块薄板（木台的侧边）。"""
    x0, y0, x1, y1 = face.shape.bounds
    if min(x1 - x0, y1 - y0) > .03:
        long = x1 - x0 >= y1 - y0
        a, b = (face.a, face.b) if long else (face.b, face.a)
        size = (x1 - x0, y1 - y0) if long else (y1 - y0, x1 - x0)
        carpentry.plank(pile, face.c + face.a * (x0 + x1) / 2 + face.b * (y0 + y1) / 2 + face.n * (face.level - .012), a, b, face.n, (*size, .035), tone, ("edge", key))


def woodwork(piles, sid, model, shell, key, m):
    """木作：像方料的换成倒角木枋，别的留外形换木纹。"""
    pile = piles("wood", sid)
    v = float(np.mean(np.clip(shell.color, 0, 1) ** (1 / 2.2)))
    tone = "Sky_WoodDark" if v < .40 else "Sky_Wood"
    box = brace(shell.tri)
    if box is not None and shell.kind != "keep":
        centre, axes, size, full = box
        thin = np.sort(size)
        if .62 < full < 1.45 and .02 < thin[0] and (thin[1] < .85 or thin[0] < .16) and thin[2] > .16:
            carpentry.slab(pile, centre, axes, size, tone, ("body", key))
            return
    big = np.unique(m["t"][shell.ids])
    carpentry.keep(pile, m, shell.ids, m["v"][big].astype(float), tone, ("body", key))


def fine(tri, most):
    """一分四，直到边长够细。"""
    while len(tri) and np.linalg.norm(tri - np.roll(tri, 1, 1), axis=2).max() > most and len(tri) < 40000:
        a, b, c = tri[:, 0], tri[:, 1], tri[:, 2]
        d, e, f = (a + b) / 2, (b + c) / 2, (c + a) / 2
        tri = np.concatenate([np.stack(q, 1) for q in ((a, d, f), (d, b, e), (f, e, c), (d, e, f))])
    return tri


def plasterwork(piles, sid, model, shell, key):
    """灰墙：露得出来的分细重刷，看不见的留大块挡光。"""
    walls = piles("wall", sid)
    tone, q = np.array(PLASTER.get(model, (.80, .71, .55))), shell.tri.reshape(-1, 3)
    stain = geo.Noise(masonry.seed("body", key, "stain"))
    foot, top = q[:, 1].min(), q[:, 1].max()
    ground, parts = geo.ISLANDS[sid][1], shell.parts
    stony = [f for f in parts if f.show > .02 and (f.n[1] > .72 or f.tri[..., 1].max() < ground + STEPS.get(model, 1.15))]      # 连在墙上的台阶、门槛、墙脚是石头
    if stony and top - foot > 1.6:
        stonework(piles, sid, model, shell, (key, "steps"), stony)
        parts = [f for f in parts if f not in stony]
    for face in parts:
        shown = face.show > .02
        if not shown and (face.area < .35 or any(face.n @ n < -.97 and abs(face.c @ n - d) < .08 and (face.c > low).all() and (face.c < high).all() for n, d, low, high in getattr(piles, "fronts", ()))):
            continue                                            # 背靠背贴着正脸的那层里皮不出，免得翻到前头来
        tri = fine(face.tri, .60) if shown else face.tri
        p = tri.reshape(-1, 3) - face.n * .022                  # 正脸那层新墙面贴在原来的位置，这一层退后，免得两张皮打架
        along = p @ face.a
        cloud = stain.at(along / 1.9, p[:, 1] / 1.3) * .6 + stain.at(along / .7 + 17, p[:, 1] / .9) * .4
        drip = np.clip(stain.at(along / .33 + 5, p[:, 1] / 3.5) + .1, 0, 1) * np.exp(-(top - p[:, 1]) / 1.1)
        splash = np.exp(-(p[:, 1] - foot) / .42) * (.65 + .5 * np.clip(stain.at(along / .5, 9), -1, 1))
        c = tone * (1 + .10 * cloud)[:, None] * (1 - .20 * drip[:, None] * np.array([.8, 1.0, 1.25]))
        c = c + (np.array([.36, .30, .19]) - c) * np.clip(splash * .55, 0, .6)[:, None]
        ao = 1 - .34 * np.exp(-np.clip(top - p[:, 1], 0, 9) / .30) - .20 * np.exp(-(p[:, 1] - foot) / .20)
        walls.append((geo.pack(p, np.tile(face.n, (len(p), 1)), np.concatenate([np.clip(c / 2, 0, 1), np.zeros((len(p), 1))], 1), np.stack([along, p[:, 1]], -1), np.clip(ao, .3, 1)),
                      np.arange(len(p)).reshape(-1, 3)))


def tilework(piles, sid, model, shell, key):
    """披檐、门罩：斜面上一行行铺瓦，底下垫深色底。"""
    rng = np.random.default_rng(masonry.seed("tiles", key))
    base = np.array([.335, .140, .065])
    for i, face in enumerate(faces(shell.tri, shell.show, 14, .08)):
        if not .30 < face.n[1] < .985 or face.area < .35 or face.show < .02:
            if face.show > .004 or face.area > .5:
                raw(piles("stone", sid), face.tri, CLAY * .8, .8)
            continue
        up = unit(UP - face.n * face.n[1])
        right = np.cross(up, face.n)
        raw(piles("stone", sid), face.tri, np.array([.20, .12, .08]), .5, sink=.02)
        shape = shapely.union_all([sg.Polygon(t).buffer(.004, join_style=2) for t in np.stack([(face.tri - face.c) @ right, (face.tri - face.c) @ up], -1) if sg.Polygon(t).area > 1e-5]).buffer(.03)
        x0, y0, x1, y1 = shape.bounds
        w, e = .40, .34
        shard = roofs.tile(w, e, .04, .060)
        for y in np.arange(y0 - .04, y1 - e * .35, e):
            xs = np.arange(x0 + w * .4, x1, w)
            xs = xs + ((x1 - x0) - (xs[-1] - x0 + w * .4)) / 2 if len(xs) else xs
            at = np.array([(x, y) for x in xs if any(shape.contains(sg.Point(x, y + e * k)) for k in (.2, .5, .8))])
            if not len(at):
                continue
            n = len(at)
            p = face.c + at[:, :1] * right + at[:, 1:] * up + face.n * (face.top + .015)
            piles("roof", sid).append(roofs.stamp(shard, p, np.tile(right, (n, 1)), np.tile(up, (n, 1)), np.tile(face.n, (n, 1)), rng.uniform(.97, 1.03, (n, 2)), roofs.shades(rng, n, base)))


# ---------------------------------------------------------------- 草木
def greens(sid):
    """这座岛上旧房子身上的叶子：墙脚的灌木 [(脚点, 半径, 高)]，墙上的藤 [(三角, 朝外)]。"""
    from themes import LEAFY                                       # 这几种的叶子 plants.leafage 照贴图颜色铺过了
    bush, vine = [], []
    for model, isle, name, k, _, _ in buildings():
        if isle != sid or model in LEAFY or model == "VillageHouseA":
            continue
        ground = geo.ISLANDS[sid][1]
        leaf = [s for s in shells(name, k) if s.kind == "leaf"]
        pots = [s for s in shells(name, k) if s.kind == "pot"]
        if not leaf:
            continue
        mid = np.array([s.tri.reshape(-1, 3).mean(0) for s in leaf])
        near = np.linalg.norm(mid[:, None, [0, 2]] - mid[None][..., [0, 2]], axis=2) < .75
        lab = connected_components(near, False)[1]
        for g in range(lab.max() + 1):
            tri = np.concatenate([s.tri for s, q in zip(leaf, lab) if q == g])
            q = tri.reshape(-1, 3)
            low, high = q.min(0), q.max(0)
            foot, wide = np.array([(low[0] + high[0]) / 2, low[1], (low[2] + high[2]) / 2]), float(max(high[0] - low[0], high[2] - low[2]) / 2)
            pot = [s.tri.reshape(-1, 3) for s in pots if np.linalg.norm(s.tri.reshape(-1, 3).mean(0)[[0, 2]] - foot[[0, 2]]) < .55 and s.tri[..., 1].max() < high[1]]
            if high[1] - low[1] > 1.5 and high[1] - ground > 1.7:
                vine.append(tri)
                if low[1] < ground + .8:
                    bush.append((np.array([foot[0], ground, foot[2]]), float(np.clip(wide * .8, .35, .75)), .75))
            elif pot:
                top = max(p[:, 1].max() for p in pot)
                bush.append((np.array([foot[0], top - .10, foot[2]]), float(np.clip(wide, .28, .80)), float(np.clip(high[1] - top + .10, .35, 1.1))))
            elif low[1] < ground + 1.0 or wide > .3:
                bush.append((np.array([foot[0], max(low[1], ground), foot[2]]), float(np.clip(wide * 1.05, .30, .95)), float(np.clip(high[1] - low[1], .40, 1.25))))
    return bush, vine


# ---------------------------------------------------------------- 出件
class Piles:
    def __init__(self):
        self.rows, self.extra = {}, {}

    def loose(self, kind, sid):
        """整件重做的小东西（lifekit 出的网格）：材质随它自己。"""
        return self.extra.setdefault((kind, sid), [])

    def __call__(self, kind, sid):
        if (kind, sid) not in self.rows:
            self.rows[kind, sid] = [] if kind in ("wall", "roof", "pane") else carpentry.Pile(sid + "_body") if kind == "wood" else masonry.Pile(sid + "_body")
        return self.rows[kind, sid]

    def chunks(self):
        out = {key: [(v, t) for v, t, _ in pile.rows] if hasattr(pile, "rows") else list(pile) for key, pile in self.rows.items()}
        for key, rows in self.extra.items():
            out.setdefault(key, []).extend(rows)
        return out


def one(piles, model, sid, shell, key, m):
    """一块壳换料；看不见又不够大（挡不了光）的不出。"""
    shown, area, kind = float(shell.show.sum()), float(areas(shell.tri).sum()), shell.kind
    if kind in ("leaf", "drop", "podium") or shown < .004 and not (kind in ("plaster", "stone", "wood", "under", "dark") and area > 1.2):
        return
    if kind == "glass" and area < .15:                              # 旧门环、铰链拆出来的黑碎片：新铁件另做了
        return
    if kind in ("pot", "crate", "hay", "straw", "lantern", "bollard", "rope", "cloth", "keg", "finial", "sconce", "rubble"):
        getattr(bodyprops, kind)(piles, sid, shell.tri, key)
    elif kind == "deck":
        bodyprops.deck(piles, sid, shell.tri, key, lean=piles.lean)
    elif kind == "chimney":
        bodyprops.chimney(piles, sid, shell.tri, key, model if model in ("VillageHouseB", "WorkshopDome") else None, 1 if model == "DockHouse" else 2)
    elif kind == "door":
        face = max(shell.parts, key=lambda f: f.area if abs(f.n[1]) < .3 and f.n @ FORWARD < 0 else 0)
        x0, y0, x1, y1 = face.shape.bounds
        up = 1 if face.b[1] > 0 else -1
        at = face.c + face.a * (x0 + x1) / 2 + face.b * (y0 if up > 0 else y1) + face.n * face.level
        bodyprops.door(piles, sid, at, unit(face.n * [1, 0, 1]), x1 - x0, y1 - y0, key)
    elif kind == "under":                                          # 瓦缝里露出来的只是一片暗，别的看不见
        top, keep = shell.tri[..., 1].max(), np.ones(len(shell.tri), bool)
        for f in shell.parts:                                      # 旧屋脊上那些竖着的小棱、一片片旧瓦的边：新瓦盖不住，会戳出来
            if abs(f.n[1]) < .45 and f.c[1] > top - .85 or f.area < .30 and f.tri[..., 1].max() > top - (9 if len(shell.tri) > 300 else .45):
                keep[f.pick] = False
        raw(piles("stone", sid), shell.tri[keep] - UP * .09, np.array([.20, .12, .08]), .55, sink=.03)
    elif kind == "dark":
        flat = [f for f in shell.parts if f.n[1] > .72 and f.show > .02]
        if flat:
            stonework(piles, sid, model, shell, (key, "ledge"), flat)
        hide = np.ones(len(shell.tri), bool)
        for f in flat:
            hide[f.pick] = False
        raw(piles("stone", sid), shell.tri[hide], np.array([.13, .10, .075]), .55, sink=.03)
    elif kind == "plaster":
        plasterwork(piles, sid, model, shell, key)
    elif kind == "stone":
        stonework(piles, sid, model, shell, key)
    elif kind in ("quoin", "column"):                              # 墙角石、带线脚的柱子：外形本来就够，换石面
        rng = np.random.default_rng(masonry.seed(kind, key))
        tint = masonry.tone(rng, masonry.LIME * (1.0 if kind == "quoin" else 1.13), .04)
        raw(piles("stone", sid), shell.tri, tint, .93, moss=.22 if kind == "quoin" else .10, smooth=soften(shell.tri) if kind == "column" else None)
    elif kind == "post":                                           # 上半截木柱、下半截石座连成一块：按贴图颜色找分界的高度
        size, high = areas(shell.tri), shell.cut()[0]
        high = np.ones(len(size), bool) if high is None else high
        for part, back in ((high, "wood"), (~high, "stone")):
            if part.any():
                half = Shell(shell.number, back, shell.tri[part], shell.ids[part], shell.show[part], (shell.tint[part] * size[part, None]).sum(0) / size[part].sum())
                (woodwork(piles, sid, model, half, (key, back), m) if back == "wood" else stonework(piles, sid, model, half, (key, back)))
    elif kind in ("wood", "keep"):
        woodwork(piles, sid, model, shell, key, m)
    elif kind == "clay":
        sloped = [f for f in faces(shell.tri, shell.show, 14, .08) if .30 < f.n[1] < .985 and f.area > .35]
        (tilework if sum(f.area for f in sloped) > area * .4 else brickwork)(piles, sid, model, shell, key)
    else:
        raw(piles("brass" if kind == "iron" else "stone", sid), shell.tri, IRON if kind == "iron" else np.array([.10, .12, .14]), .8, smooth=soften(shell.tri))


def dress(piles, model, sid, name, k, m):
    """一栋：逐块壳换料。"""
    count, slabs = {}, [s.tri for s in shells(name, k) if s.kind == "podium"]
    if slabs:
        bodyprops.podium(piles, sid, slabs, (name, k), np.asarray(BASES.get(model, masonry.LIME * .93), float))
    piles.fronts = [(f.n, f.c @ f.n, f.tri.reshape(-1, 3).min(0) - .1, f.tri.reshape(-1, 3).max(0) + .1) for s in shells(name, k) if s.kind == "plaster" for f in s.parts if f.show > .02]
    walls = [f for s in shells(name, k) if s.kind in ("plaster", "stone", "wood") for f in s.parts if abs(f.n[1]) < .2]
    piles.lean = float(np.angle(sum(f.area * np.exp(4j * np.arctan2(f.n[2], f.n[0])) for f in walls)) / 4) if walls else None       # 整栋房子的横纵方向
    for shell in shells(name, k):
        if (model, shell.number) in NUDGE:
            shell = Shell(shell.number, shell.kind, shell.tri + UP * NUDGE[model, shell.number], shell.ids, shell.show, shell.color, shell.tint)
        count[shell.kind] = count.get(shell.kind, 0) + 1
        one(piles, model, sid, shell, (name, k, shell.number), m)
    return count


def main(only=None):
    piles = Piles()
    for model, sid, name, k, _, m in buildings(only):
        if model == "WorkshopDome":
            continue
        print("%-16s %s%d" % (model, sid, k), dress(piles, model, sid, name, k, m), flush=True)
    if only in (None, "LookoutTower"):
        bodyprops.piers(piles)
    import facade
    for model, number, sid, j, front, _, place, spec, _ in facade.faces(only, "door"):      # 立面脚本做的门：铁条、门环在这里钉上
        here = facade.Placed(front, place)
        for i, box in enumerate(spec["door"]):
            level = front.fit(spec["wall"][0] if "wall" in spec else (box[0] + .1, box[1] - .1, box[2] + .3, box[3] - .5))[0]
            bodyprops.hardware(piles, sid, here.at(level, (box[0] + box[1]) / 2, box[2]), here.axes(level)[2], box[1] - box[0], box[3] - box[2], (model, number, sid, j, i))
    chunks = piles.chunks()
    for old in (geo.OUT / "mesh").glob("*_body_*.bytes"):         # 只试一种件时，别的岛留着
        if not only or old.stem.split("_")[1] in {sid for _, sid in chunks}:
            old.unlink()
    total = {}
    for (kind, sid), rows in chunks.items():
        if rows:
            total[kind] = total.get(kind, 0) + facade.split_cells(kind, sid + "_body", rows)
    print("bodies", total)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else None)
