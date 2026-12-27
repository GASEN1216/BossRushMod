"""二十八件生活摆件（摊位、手推车、帐篷、茶灶……）由哪些零件拼成：照原来的建模脚本录一遍，认出旧网格里的每一件。

tools/sky_island_life_models.py 拿方块、棱柱、旋转体拼摆件，再按材质并进各岛的大网格，运行时拆不开。
这里换一套只记不画的零件函数把它跑一遍，得到每个零件的摆件、材质、所属的小组（麻袋、杯子、木箱……）和世界包围盒；
life.py 照着重做，carpentry.py 照着把重做过的旧件让开。码头大货箱、市集货台桌凳（yard.py）也在这里从旧网格里认出来。
"""
import functools
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

sys.path.insert(0, str(geo.ROOT / "tools"))
import sky_island_life_models as models  # noqa: E402

GROUPS = ("_rope", "_prism", "_sheet", "_leaf", "_sprout", "_cabbage", "_carrot", "_crate", "_sack", "_mug", "_jug", "_stool", "_log")
TAU = 2 * np.pi


class Recorder:
    """零件函数的替身：每次 addmesh 记一件。顶点公式和 generate_sky_island.py 一致，只为拿包围盒。"""

    def __init__(self):
        self.rows, self.within = [], []

    def note(self, material, v, shape, **more):
        self.rows.append(dict(material=material, v=np.asarray(v, float), shape=shape, within=tuple(self.within), **more))

    def addmesh(self, mat, verts, faces, uv=None, smooth=False, group=None, corner_normals=None):
        self.note(mat, verts, "mesh", faces=faces)

    def box(self, center, size, mat, bevel=.12, yaw=0, group=None):
        x, y, z = center
        w, h, d = size
        r = min(bevel, w * .18, h * .18, d * .18)
        foot = [(-w / 2 + r, -d / 2), (w / 2 - r, -d / 2), (w / 2, -d / 2 + r), (w / 2, d / 2 - r), (w / 2 - r, d / 2), (-w / 2 + r, d / 2), (-w / 2, d / 2 - r), (-w / 2, -d / 2 + r)]
        c, s = np.cos(yaw), np.sin(yaw)
        v = [(x + a * f * c + b * f * s, y + t, z - a * f * s + b * f * c) for t, f in ((-h / 2, .98), (-h / 2 + r, 1), (h / 2 - r, 1), (h / 2, .98)) for a, b in foot]
        self.note(mat, v, "box", at=center, size=size, yaw=yaw)

    def cylinder(self, center, radius, height, mat, sides=12, radius_top=None):
        x, y, z = center
        top = radius if radius_top is None else radius_top
        self.note(mat, [(x + r * np.cos(i * TAU / sides), y + t, z + r * np.sin(i * TAU / sides)) for t, r in ((-height / 2, radius), (height / 2, top)) for i in range(sides)], "cylinder", at=center, r=(radius, top), h=height)

    def beam(self, a, b, r, mat, sides=8, r_end=None):
        a, b = np.asarray(a, float), np.asarray(b, float)
        d = geo.unit(b - a)
        u = np.cross(d, (0, 1, 0))
        u = np.cross(d, (1, 0, 0)) if np.linalg.norm(u) < .01 else u
        u = geo.unit(u)
        w = geo.unit(np.cross(d, u))
        end = r if r_end is None else r_end
        self.note(mat, [p + k * (np.cos(i * TAU / sides) * u + np.sin(i * TAU / sides) * w) for p, k in ((a, r), (b, end)) for i in range(sides)], "beam", a=a, b=b, r=(r, end))

    def sphere(self, center, scale, mat, segments=12, rings=7, smooth=True):
        f, a = np.meshgrid(np.pi * np.arange(rings + 1) / rings, TAU * np.arange(segments) / segments, indexing="ij")
        self.note(mat, np.asarray(center) + np.stack([np.sin(f) * np.cos(a), np.cos(f), np.sin(f) * np.sin(a)], -1).reshape(-1, 3) * scale, "sphere", at=center, size=scale)

    def torus(self, center, major, minor, mat, axis="y", segments=40, sides=7, tilt=0):
        a, b = np.meshgrid(TAU * np.arange(segments) / segments, TAU * np.arange(sides) / sides, indexing="ij")
        x, y, z = (major + minor * np.cos(b)) * np.cos(a), minor * np.sin(b), (major + minor * np.cos(b)) * np.sin(a)
        if axis == "z":
            y, z = z, y
        if axis == "x":
            x, y = y, x
        self.note(mat, np.asarray(center) + np.stack([x, y, z], -1).reshape(-1, 3), "torus", at=center, r=(major, minor), axis=axis)

    def lathe(self, center, profile, mat, sides=24):
        self.note(mat, [(center[0] + r * np.cos(i * TAU / sides), center[1] + y, center[2] + r * np.sin(i * TAU / sides)) for y, r in profile for i in range(sides)], "lathe", at=center, profile=profile)

    def pot(self, x, y, z, scale=1, plant=True):
        self.within.append("pot")
        self.lathe((x, y, z), [(0, .3 * scale), (.12 * scale, .48 * scale), (.9 * scale, .6 * scale), (1.05 * scale, .65 * scale), (1.12 * scale, .52 * scale)], "Coral", 10)
        self.within.pop()


@functools.lru_cache(None)
def pieces(model):
    """一件摆件的零件表（局部坐标）。"""
    g, kept = Recorder(), {}
    for name in GROUPS:
        kept[name] = getattr(models, name)

        def hook(g, *a, _real=kept[name], _name=name.strip("_"), **k):
            g.within.append(_name)
            _real(g, *a, **k)
            g.within.pop()
        setattr(models, name, hook)
    try:
        models._BUILDERS[model](g)
    finally:
        for name, real in kept.items():
            setattr(models, name, real)
    return g.rows


@functools.lru_cache(None)
def props():
    """二十八件摆件：岛、款式、位置、朝向、缩放。"""
    return [dict(id=o["id"], island=o["island"], model=o["model"], at=np.array(o["position"], float), yaw=float(o["modelYaw"]), scale=float(o["modelScale"])) for o in geo.layout()["obstacles"] if o.get("kind") == "life_prop"]


def place(prop, v):
    """局部坐标 → 世界坐标，与 sky_island_life_models.stamp 同一条公式。"""
    v = np.asarray(v, float)
    c, s, k = np.cos(prop["yaw"]), np.sin(prop["yaw"]), prop["scale"]
    return np.stack([prop["at"][0] + k * (v[..., 0] * c + v[..., 2] * s), prop["at"][1] + k * v[..., 1], prop["at"][2] + k * (-v[..., 0] * s + v[..., 2] * c)], -1)


@functools.lru_cache(None)
def boxes(sid, material):
    """这座岛这种材质的旧网格里，属于生活摆件的零件：每件的世界包围盒 (n, 2, 3) 与说明。"""
    out, rows = [], []
    for prop in props():
        if prop["island"] != sid:
            continue
        for row in pieces(prop["model"]):
            if row["material"] == material:
                v = place(prop, row["v"])
                out.append((v.min(0), v.max(0)))
                rows.append((prop, row))
    return np.array(out).reshape(-1, 2, 3), rows


def claimed(sid, material, low, high, slack=.004):
    """旧网格的哪些件（按包围盒）是生活摆件上的零件：返回零件号，不是的给 -1。"""
    want, _ = boxes(sid, material)
    out = np.full(len(low), -1)
    if len(want):
        gap = np.maximum(np.abs(want[None, :, 0] - low[:, None]).max(-1), np.abs(want[None, :, 1] - high[:, None]).max(-1))
        best = gap.argmin(1)
        out = np.where(gap[np.arange(len(low)), best] < slack, best, -1)
    return out


def owned(sid, material, m):
    """这张旧网格（VIS_<岛>_<材质>）里，哪些三角是生活摆件的零件。"""
    out = np.zeros(len(m["t"]), bool)
    if len(boxes(sid, material)[0]):
        found = geo.prims(m)
        hit = claimed(sid, material, np.array([v.min(0) for _, v in found]), np.array([v.max(0) for _, v in found]))
        for (tri, _), k in zip(found, hit):
            out[tri] = k >= 0
    return out


# 码头的大货箱、市集的货台桌凳桶（yard.py 整件重做）：主体在哪张旧网格里、长高宽多少，连脚带靠背一共多高
YARD = {"Cargo": ("A", "WoodLight", (2.80, 2.20, 2.70), 2.20), "Counter": ("B", "Life_Wood", (4.80, 1.70, 1.25), 1.70), "Settle": ("B", "Life_WoodLight", (3.70, .23, 1.15), 1.65),
        "Cask": ("B", "Life_WoodLight", (1.08, 1.28, 1.08), 1.30), "RoundTable": ("B", "WoodLight", (3.20, .16, 3.20), .90), "Stool": ("B", "Wood", (1.18, .90, 1.18), .97)}
SETTLE_BACK = (3.70, .75, .18)
FACING = np.array([.499, -.867])                              # 镜头在玩家的哪一边（俯视 x、z）


def footing(v):
    """一件旧零件俯视的中心、两条轴（长的在前）、长高宽。"""
    q = v[:, [0, 2]].astype(float)
    axes = np.linalg.eigh(np.cov((q - q.mean(0)).T))[1].T[::-1]
    p = q @ axes.T
    wide = np.ptp(p, axis=0)
    return (p.min(0) + wide / 2) @ axes, axes, (wide[0], float(np.ptp(v[:, 1])), wide[1])


@functools.lru_cache(None)
def yard(sid):
    """这座岛上要整件重做的货箱与家具：种类、落点、朝向（local -z 在世界里的方向取反）、占地。"""
    out, floor = [], geo.ISLANDS[sid][1] if sid in geo.ISLANDS else 0
    alike = lambda a, b: np.abs(np.subtract(a, b)).max() < .07
    for kind, (home, material, size, tall) in YARD.items():
        if home != sid:
            continue
        for _, v in geo.prims(geo.load("VIS_%s_%s" % (sid, material))):
            mid, axes, real = footing(v)
            if alike(real, size):
                out.append(dict(kind=kind, island=sid, mid=mid, axes=axes, half=np.array([real[0], real[2]]) / 2, top=floor + tall, floor=floor, back=axes[1]))
    for row in out:
        if row["kind"] == "Settle":                          # 靠背在哪边，哪边是背面
            backs = [footing(v)[0] for _, v in geo.prims(geo.load("VIS_%s_Life_Wood" % sid)) if alike(footing(v)[2], SETTLE_BACK)]
            row["back"] = geo.unit(min((b - row["mid"] for b in backs), key=np.linalg.norm))
        elif row["kind"] == "Counter":                       # 货台的晾杆放在背着镜头的一边，不挡台上的瓜果
            row["back"] = -row["back"] * np.sign(row["back"] @ FACING)
        else:
            row["back"] = np.array([0.0, 1.0])
        row["yaw"] = float(np.arctan2(row["back"][0], row["back"][1]))
    return out


def stored(sid, m):
    """这张旧木件网格里，哪些三角是 yard.py 重做的货箱和家具（主体、角柱、脚、箍、靠背、桌腿）。"""
    out = np.zeros(len(m["t"]), bool)
    for tri, v in geo.prims(m) if sid in geo.ISLANDS and yard(sid) else ():
        for row in yard(sid):
            if v[:, 1].min() > row["floor"] - .1 and v[:, 1].max() < row["top"] + .06 and (np.abs((v[:, [0, 2]] - row["mid"]) @ row["axes"].T) < row["half"] + .12).all():
                out[tri] = True
                break
    return out


if __name__ == "__main__":
    for sid in geo.ISLANDS:
        for material in sorted({r["material"] for p in props() if p["island"] == sid for r in pieces(p["model"])}):
            want, rows = boxes(sid, material)
            name = "VIS_%s_%s" % (sid, material)
            if name not in geo.index():
                print(sid, material, "没有旧网格", len(want))
                continue
            m = geo.load(name)
            found = geo.prims(m)
            low, high = np.array([v.min(0) for _, v in found]), np.array([v.max(0) for _, v in found])
            hit = claimed(sid, material, low, high)
            lost = set(range(len(want))) - set(hit.tolist())
            print(sid, material, "零件", len(want), "认出", len(want) - len(lost), "旧件", len(found), "剩下", int((hit < 0).sum()), "没认出:", [(rows[k][0]["model"], rows[k][1]["within"], rows[k][1]["shape"]) for k in sorted(lost)][:4])
