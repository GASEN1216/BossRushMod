"""岛与岛之间盘旋的白鸥：out/mesh/bird_<岛>_<号>.bytes（一群一张），清单 out/birds.json。

旧场景把七只鸟钉死在归航钟庭北面三四十米高的地方，镜头永远朝下，看不见鸟，只看见草地上一排不动的影子。
换成一群群贴着桥边、崖边绕圈的白鸥：整群绕圈由运行时转网格（SkyIslandSurface.Tick），隔一阵扇几下翅膀写在 SkySolid 的 Place 里：
顶点透明度 = 离身子多远（扇起来多高），UV 横坐标的整数位 = 第几只（各扇各的拍子）。
圈都在岛缘和桥外头的空当里，离任何东西至少一米二，不会从崖壁或桥板里穿过去。用法：python -X utf8 gulls.py
"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402
from geo import unit  # noqa: E402

# 岛（只是归谁名下）、圈心、半径、几只
FLOCKS = [("A", (15.0, 0.2, -163.0), 7.6, 5), ("C", (-186.0, 11.4, -8.0), 7.2, 4), ("B", (87.0, 8.6, -98.0), 7.6, 5), ("F", (204.0, 16.6, 9.0), 7.2, 4), ("G", (97.0, 16.4, 71.6), 7.6, 4), ("E", (19.8, 20.6, 152.0), 7.4, 5),
          ("D", (-38.0, 10.4, 10.0), 7.2, 4), ("B", (13.4, 8.4, -9.0), 7.4, 5), ("H", (-9.0, 25.4, 291.0), 7.8, 5), ("S1", (-245.0, 6.4, -113.0), 7.0, 3), ("S2", (-240.0, 12.4, 87.0), 7.0, 3), ("S3", (255.0, 10.4, -77.8), 7.0, 4),
          ("S4", (247.0, 21.4, 62.4), 7.0, 3)]
WHITE, GREY, INK, BEAK = np.array([.76, .76, .73]), np.array([.30, .36, .42]), np.array([.055, .058, .07]), np.array([.86, .42, .07])
SPAN = .98                                                     # 半边翅膀多长（米）


class Bird:
    """一只鸥，局部坐标：头朝 +z、背朝 +y、右翅朝 +x。"""

    def __init__(self, rng, number):
        self.rng, self.number, self.rows = rng, number, []

    def face(self, p, tint, flap=0.0, ao=1.0):
        """一张格子面 (行, 列, 3)：翻正朝外的一面，双面都看得见。"""
        r, c = p.shape[:2]
        i, j = np.meshgrid(np.arange(r - 1), np.arange(c - 1), indexing="ij")
        q = (i * c + j).reshape(-1)
        t = np.concatenate([np.stack([q, q + 1, q + c], -1), np.stack([q + 1, q + c + 1, q + c], -1)])
        n = np.cross(np.gradient(p, axis=1), np.gradient(p, axis=0)).reshape(-1, 3)
        v = p.reshape(-1, 3)
        closed = np.linalg.norm(p[:, 0] - p[:, -1], axis=1).max() < 1e-6                          # 身子、喙是一圈一圈合上的，朝外；翅膀、尾巴朝上
        n = -n if ((n * (v - v.mean(0))).sum() if closed else n[:, 1].sum()) < 0 else n
        color = np.concatenate([np.clip(np.broadcast_to(tint, p.shape).reshape(-1, 3) / 2, 0, 1), np.broadcast_to(np.asarray(flap, float), p.shape[:2]).reshape(-1, 1)], 1)
        self.rows.append([v, n, t, color, np.stack([v[:, 0] * .4 + .5 + self.number, v[:, 2] * .4 + .5], -1), np.broadcast_to(ao, p.shape[:2]).reshape(-1)])

    def body(self):
        a = np.arange(11) / 10 * 2 * np.pi
        # 从喙根到尾根：离中心多远、多粗、压扁多少
        z, r, y = np.array([[.47, .012, .030], [.43, .058, .036], [.36, .080, .040], [.28, .076, .022], [.18, .112, .0], [.0, .140, -.012], [-.18, .118, -.006], [-.34, .066, .010], [-.44, .024, .016]]).T
        p = np.stack([r[:, None] * np.cos(a), y[:, None] + r[:, None] * np.sin(a) * .88, np.broadcast_to(z[:, None], (9, 11))], -1)
        back = np.clip(np.sin(a), 0, 1) * np.clip((.20 - z[:, None]) * 6, 0, 1)
        self.face(p, WHITE + (GREY * 1.25 - WHITE) * back[..., None], 0.0, .80 + .20 * np.sin(a))
        b = np.linspace(0, 1, 4)[:, None]
        k = np.arange(6) / 5 * 2 * np.pi
        self.face(np.stack(np.broadcast_arrays((1 - b) * .026 * np.cos(k), .026 - b * .022 + (1 - b) * .022 * np.sin(k), .455 + b * .125), -1), np.where(b[..., None] > .7, INK * 2, BEAK))
        for s in (-1, 1):                                       # 眼睛
            e = np.arange(6) / 5 * 2 * np.pi
            c = np.array([s * .070, .066, .385])
            self.face(np.stack([c + np.stack([np.full(6, s * .010), .014 * np.sin(e) * q, .014 * np.cos(e) * q], -1) for q in (1.0, .01)]), INK)
        u, w = np.meshgrid(np.linspace(-1, 1, 7), np.linspace(0, 1, 4), indexing="ij")          # 尾扇
        self.face(np.stack([u * (.040 + .105 * w), .022 + .012 * (1 - u ** 2) - .010 * w, -.38 - .25 * w - .030 * np.cos(u * 1.4) * w], -1), np.where((w > .80)[..., None], GREY * .55, WHITE), 0.0, .92)

    def wings(self):
        """两边翅膀：到肘先抬起来、再往外落，翼尖后掠；灰背、白后缘、黑翼尖。"""
        s = np.linspace(0, 1, 9)
        lift = np.interp(s, [0, .22, .42, .70, 1], [.030, .105, .135, .105, .050])
        lead = np.interp(s, [0, .20, .42, .72, 1], [.155, .215, .235, .120, -.120])
        chord = np.interp(s, [0, .20, .42, .72, .92, 1], [.300, .290, .250, .185, .095, .020])
        c = np.linspace(0, 1, 6)
        q, w = np.meshgrid(s, c, indexing="ij")
        camber = .030 * np.sin(np.pi * np.sqrt(w)) * (1 - .6 * q)
        tone = GREY + (WHITE - GREY) * np.clip((w - .70) * 6, 0, 1)[..., None]
        tone = tone + (WHITE * .96 - tone) * np.clip(1 - w * 9, 0, 1)[..., None]                    # 前缘一线白
        tone = tone * (1 - .10 * (np.arange(9) % 2)[:, None, None])                                # 一道道覆羽
        tip = np.clip((q - .80) * 9, 0, 1)[..., None]
        spot = ((np.abs(q - .94) < .03) & (np.abs(w - .5) < .25))[..., None]
        tone = np.where(spot, WHITE, tone + (INK - tone) * tip)
        for side in (-1, 1):
            p = np.stack([side * (.070 + q * SPAN), lift[:, None] + camber, lead[:, None] - w * chord[:, None]], -1)
            self.face(p, tone, q ** 1.35, .90 + .10 * w)

    def place(self, at, heading, bank, pitch, size):
        """摆到圈上：朝前、往圈里侧身。"""
        f = unit(np.asarray(heading, float))
        up = np.array([0, 1.0, 0])
        right = unit(np.cross(up, f))
        f, up2 = f * np.cos(pitch) + up * np.sin(pitch), up * np.cos(pitch) - f * np.sin(pitch)
        r, u = right * np.cos(bank) + up2 * np.sin(bank), up2 * np.cos(bank) - right * np.sin(bank)
        basis = np.stack([r, u, f])
        out = []
        for v, n, t, color, uv, ao in self.rows:
            p, m = v * size @ basis + at, n @ basis
            face = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]])
            flip = (face * m[t[:, 0]]).sum(1) < 0
            t = np.where(flip[:, None], t[:, ::-1], t)
            out.append((geo.pack(p, m, color, uv, ao), t))
        return out


def flock(row, first):
    """一群：前前后后散在圈上，高低、里外都错开。圈照着绕竖轴的正转走（Unity 里从上往下看顺时针）。"""
    sid, centre, radius, count = row
    rng = np.random.default_rng(int(abs(centre[0]) * 97 + abs(centre[2]) * 31) + 5)
    a, chunks, spots = rng.random() * 6.28, [], []
    for i in range(count):
        a += rng.uniform(.34, .72) if i % 3 else rng.uniform(1.5, 2.2)
        r, h = radius * rng.uniform(.74, 1.0), rng.uniform(-1.6, 1.9)
        bird = Bird(rng, first + i)
        bird.body()
        bird.wings()
        at = np.array([np.cos(a) * r, h, np.sin(a) * r])
        # 正转时 (x, z) → (z, -x) 是前进方向；右手边朝着圈心
        ahead = np.array([np.sin(a), 0, -np.cos(a)])
        inward = np.sign(np.cross([0, 1, 0], ahead) @ -at)
        chunks += bird.place(at, ahead, -inward * rng.uniform(.24, .42), rng.normal(0, .05), rng.uniform(.92, 1.10))
        spots.append((r, h))
    return chunks, spots


def clearance(row):
    """圈扫过的那个环离新旧模型最近多少米（新出的网格都算，不算云、雾、水沫）。"""
    import view
    from scipy.spatial import cKDTree
    sid, centre, radius, _ = row
    near, c = 99.0, np.asarray(centre, float)
    t = np.linspace(0, 2 * np.pi, 97)[:-1]
    ring = np.concatenate([np.stack([np.cos(t) * r, np.full(96, h), np.sin(t) * r], -1) for r in (radius * .74 - 1.0, radius * .74, radius * .87, radius, radius + 1.0) for h in (-1.8, 0.0, 2.2)]) + c
    for f in (geo.OUT / "mesh").glob("*.bytes"):
        if f.stem.split("_")[0] in ("bird", "kit", "cloud", "mist", "fall", "grass", "props", "curtain"):
            continue
        v, tris = view.load(f.stem)
        p = v["p"].astype(float)
        if (p.max(0) < c - radius - 4).any() or (p.min(0) > c + radius + 4).any():
            continue
        t_ = np.concatenate([np.asarray(q).reshape(-1, 3) for q in tris])
        tri = p[t_]
        keep = ~((tri.max(1) < c - radius - 4).any(1) | (tri.min(1) > c + radius + 4).any(1))
        tri = tri[keep]
        if not len(tri):
            continue
        rng = np.random.default_rng(3)
        area = np.linalg.norm(np.cross(tri[:, 1] - tri[:, 0], tri[:, 2] - tri[:, 0]), axis=1) / 2
        i = np.repeat(np.arange(len(tri)), np.clip(np.ceil(area / .06), 1, 4000).astype(int))
        q = rng.random((len(i), 2))
        q = np.where(q.sum(1, keepdims=True) > 1, 1 - q, q)
        s = tri[i, 0] + (tri[i, 1] - tri[i, 0]) * q[:, :1] + (tri[i, 2] - tri[i, 0]) * q[:, 1:]
        d = cKDTree(s).query(ring)[0].min()
        if d < near:
            near, who = d, f.stem
    return near, who if near < 99 else ""


def main(check=False):
    for old in (geo.OUT / "mesh").glob("bird_*.bytes"):
        old.unlink()
    seen, listed, first, total = {}, [], 0, 0
    for row in FLOCKS:
        sid, centre, radius, count = row
        seen[sid] = seen.get(sid, 0) + 1
        name = "bird_%s_%d" % (sid, seen[sid])
        chunks, spots = flock(row, first)
        first += count
        v, t = geo.merge(chunks)
        total += geo.save(name, v, [t])[1]
        listed.append(dict(name=name, island=sid, at=[round(q, 3) for q in centre], radius=radius, count=count))
        if check:
            print(name, count, "离最近的东西 %.1f 米 %s" % clearance(row))
    (geo.OUT / "birds.json").write_text(json.dumps({"rows": listed}, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    print("gulls", first, "flocks", len(FLOCKS), "triangles", total)


if __name__ == "__main__":
    main("--check" in sys.argv)
