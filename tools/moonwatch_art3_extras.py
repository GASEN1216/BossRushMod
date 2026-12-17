"""望月川第三批美术：副图缺件 62–64（Tripo 清单），程序化建模，替换占位件，不加渲染器和材质。

- 62 斗提机短机脚：输料廊道一号转运站，替下 p196 线缆盘（占地同为 0.96 × 1.2 m）。机身碰撞盒加高到 2.75 m。
- 63 熟料散粒：一号转运站溜槽边，替下找平座上的 p170 蛇皮袋。机身碰撞盒压到 0.16 m 高；找平座原样。
- 64 考勤板：导流洞洞口考勤室西墙，替下锯木厂考勤板 p186。新板整个落在 p186 原有的四个碰撞盒里，碰撞不动。

做法：占位件的 MeshRenderer 关掉（m_Enabled=0，不删对象，网格共用不动）；新面按 Unity 世界坐标追加到同一房间的
Vertex_One 合批网格（渲染器在世界原点、单位变换，下面会断言）。新面的叉积朝外，颜色为线性色，与 moonwatch_art3 一致。
"""

import copy
from math import cos, pi, sin

import moonwatch_art as art
import moonwatch_streams as streams
import numpy as np

# (占位件 GameObject, 精确世界坐标, 新模偏航度, 追加到的网格 GameObject（包围盒含此处）, 碰撞改动)
# 62 的检修门朝世界 -x（转运站里侧）；碰撞盒对称，原件的 180° 转角不影响。
SLOTS = {
    "62_斗提机短机脚": dict(go=15128, kind="VIS_Prop_p196", at=(1477.5, -3.36, 26.0), yaw=0.0, target=51666,
                       colliders={1688: dict(size_y=2.75, base=-3.36)}),
    "64_考勤板": dict(go=4692, kind="VIS_Prop_p186", at=(527.91, 0.32, -185.0), yaw=-90.0, target=29356, colliders={}),
}
# 63 暂不接（2026-12-16）：白模导出里 sub_conveyor_024 是 1.0 × 0.7 × 0.55 m 的硬质槽，导航按它绕行；
# 换成 ≤ 0.25 m 的散粒、把碰撞压到 0.16 m 后，验包 5b / 5c 判这个槽无碰撞覆盖；保留 0.55 m 碰撞又成了看不见的墙。
# 要接得先改导出这一行并重算导航（阶段 6 的范围），再把这一项挪回 SLOTS。模型 model_63 与预览照旧可用。
PARKED = {
    "63_熟料散粒": dict(go=34868, kind="VIS_Prop_p170", at=(1476.0, -3.118, 25.0), yaw=180.0, target=51666,
                     colliders={23897: dict(size_y=0.16, base=-3.118)}),
}


def rgb(h):
    """sRGB 十六进制转线性。"""
    c = np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)]) / 255.0
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


class Mesh:
    """凸件拼装：每个凸件给中心，三角形按「叉积朝外」自动定向。颜色每顶点给。"""

    def __init__(self, seed):
        self.tri, self.col = [], []
        self.rng = np.random.default_rng(seed)

    def _add(self, tris, cols, center):
        tris = np.asarray(tris, float)
        cols = np.asarray(cols, float)
        n = np.cross(tris[:, 1] - tris[:, 0], tris[:, 2] - tris[:, 0])
        flip = ((tris.mean(1) - center) * n).sum(1) < 0
        tris[flip] = tris[flip][:, ::-1]
        cols[flip] = cols[flip][:, ::-1]
        self.tri.append(tris)
        self.col.append(cols)

    def prism(self, ring, y0, y1, color, top=None, bottom=False, shade=(0.78, 1.0), top_ring=None):
        """竖直棱柱 / 棱台：ring 为 (n,2) 的 xz 凸多边形（任一绕向）。"""
        ring = np.asarray(ring, float)
        tr = ring if top_ring is None else np.asarray(top_ring, float)
        n = len(ring)
        lo = np.c_[ring[:, 0], np.full(n, y0), ring[:, 1]]
        hi = np.c_[tr[:, 0], np.full(n, y1), tr[:, 1]]
        center = np.r_[ring.mean(0)[0], (y0 + y1) / 2, ring.mean(0)[1]]
        c = np.asarray(color, float)
        tris, cols = [], []
        for j in range(n):
            k = (j + 1) % n
            tris += [[lo[j], lo[k], hi[k]], [lo[j], hi[k], hi[j]]]
            cols += [[c * shade[0], c * shade[0], c * shade[1]], [c * shade[0], c * shade[1], c * shade[1]]]
        ct = c if top is None else np.asarray(top, float)
        for j in range(1, n - 1):
            tris.append([hi[0], hi[j], hi[j + 1]])
            cols.append([ct * 1.04] * 3)
            if bottom:
                tris.append([lo[0], lo[j], lo[j + 1]])
                cols.append([c * shade[0] * 0.9] * 3)
        self._add(tris, cols, center)

    def box(self, x0, x1, y0, y1, z0, z1, color, top=None, bottom=False, shade=(0.78, 1.0)):
        self.prism([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], y0, y1, color, top, bottom, shade)

    def cyl(self, cx, cz, r, y0, y1, color, n=8, top=None, shade=(0.8, 1.0)):
        ring = [(cx + r * cos(2 * pi * (k + 0.5) / n), cz + r * sin(2 * pi * (k + 0.5) / n)) for k in range(n)]
        self.prism(ring, y0, y1, color, top, False, shade)

    def xbox(self, x0, x1, y0, y1, z0, z1, color, shade=0.9):
        """任意朝向都可见的小盒子（含底面），用于挂件。"""
        self.box(x0, x1, y0, y1, z0, z1, np.asarray(color) * shade, bottom=True, shade=(0.92, 1.0))

    def hull(self, pts, color, shade):
        from scipy.spatial import ConvexHull
        pts = np.asarray(pts, float)
        h = ConvexHull(pts)
        center = pts.mean(0)
        tris = pts[h.simplices]
        ys = tris[:, :, 1]
        lo, hi = pts[:, 1].min(), pts[:, 1].max()
        t = (ys - lo) / max(hi - lo, 1e-6)
        cols = np.asarray(color)[None, None, :] * (shade[0] + (shade[1] - shade[0]) * t)[:, :, None]
        self._add(tris, cols, center)

    def done(self):
        return np.concatenate(self.tri), np.concatenate(self.col)


# ---- 62 斗提机短机脚：铸铁底座 + 机靴（检修门、张紧丝杆）+ 两根链斗外壳（升 / 降）截断在法兰处 ----

IRON = rgb("4a4541")
PRIMER = rgb("8a4a2c")  # 铁红底漆
PAINT = rgb("6f7a62")  # 旧机器灰绿
RUST = rgb("7a4a2a")
BOLT = rgb("2f2c2a")
BRASS = rgb("a8803e")


def model_62():
    m = Mesh(62)
    # 局部：x 为短边（0.957 盒），z 为长边（1.2 盒），y 从找平座顶 0 起；全部收在 ±0.47 × ±0.59 × [0, 2.75]。
    m.box(-0.47, 0.47, 0.0, 0.14, -0.59, 0.59, IRON, top=IRON * 1.1, shade=(0.7, 0.9))  # 铸铁底座
    for sx in (-1, 1):
        for sz in (-1, 1):
            m.cyl(sx * 0.38, sz * 0.5, 0.035, 0.14, 0.175, BOLT, n=6)  # 地脚螺栓
    m.box(-0.42, 0.42, 0.14, 1.02, -0.56, 0.56, PAINT, top=PAINT * 0.95, shade=(0.62, 0.95))  # 机靴
    m.box(-0.44, 0.44, 0.98, 1.06, -0.58, 0.58, PAINT * 0.85, shade=(0.9, 1.0))  # 机靴上沿法兰
    # 检修门（朝 -x，即朝房间里）：门框 + 门板 + 两个把手
    m.box(-0.45, -0.42, 0.30, 0.86, -0.40, 0.40, PAINT * 0.78, shade=(0.9, 1.0))
    m.box(-0.465, -0.45, 0.34, 0.82, -0.36, 0.36, PRIMER, shade=(0.85, 1.0))
    for z in (-0.2, 0.2):
        m.box(-0.47, -0.465, 0.56, 0.62, z - 0.05, z + 0.05, BOLT)
    # 张紧丝杆（两侧 ±z）：竖导轨 + 螺杆
    for sz in (-1, 1):
        m.box(-0.16, 0.16, 0.22, 0.98, sz * 0.56, sz * 0.585, IRON * 1.15, shade=(0.8, 1.0))
        m.cyl(0.0, sz * 0.574, 0.012, 0.98, 1.24, BOLT, n=6)
    # 两根外壳：升料侧（-z）和降料侧（+z），截面 0.62 × 0.46，中间留 0.08 缝
    for zc, tone in ((-0.27, 1.0), (0.27, 0.92)):
        z0, z1 = zc - 0.23, zc + 0.23
        m.box(-0.31, 0.31, 1.06, 2.62, z0, z1, PAINT * tone, top=IRON, shade=(0.82, 1.02))
        for y in (1.06, 1.84, 2.58):  # 法兰环
            m.box(-0.35, 0.35, y, y + 0.05, z0 - 0.04, z1 + 0.04, PAINT * tone * 0.8, shade=(0.9, 1.0))
        m.box(-0.33, 0.33, 2.62, 2.75, z0 - 0.02, z1 + 0.02, RUST, top=RUST * 0.8, shade=(0.9, 1.0))  # 截断口盖板
        m.box(-0.315, -0.31, 1.32, 1.70, z0 + 0.06, z1 - 0.06, PRIMER * 0.9)  # 外壳观察窗盖
    # 进料斜溜口（降料侧朝 +x 伸出，收在盒内）
    m.prism([(0.30, 0.05), (0.46, 0.05), (0.46, 0.45), (0.30, 0.45)], 0.62, 0.92, PAINT * 0.85,
            top_ring=[(0.30, 0.12), (0.42, 0.12), (0.42, 0.38), (0.30, 0.38)])
    xyz, col = m.done()
    lo, hi = xyz.reshape(-1, 3).min(0), xyz.reshape(-1, 3).max(0)
    assert lo[0] >= -0.4785 and hi[0] <= 0.4785 and lo[2] >= -0.6004 and hi[2] <= 0.6004 and hi[1] <= 2.75, (lo, hi)
    return xyz, col


# ---- 63 熟料散粒：找平座顶上一层灰黑熟料，中间略鼓，散着核桃大小的颗粒 ----

CLINKER = rgb("3b3835")
CLINKER2 = rgb("57514a")


def model_63():
    m = Mesh(63)
    rng = m.rng
    # 底层：不规则低台（顶面略鼓），收在 ±0.47 × ±0.33，高 0.03–0.09
    n = 14
    ring = []
    for k in range(n):
        a = 2 * pi * k / n
        r = 1.0 + rng.uniform(-0.06, 0.04)
        ring.append((0.45 * r * cos(a), 0.31 * r * sin(a)))
    ring = np.array(ring)
    top_ring = ring * 0.82
    m.prism(ring, 0.0, 0.05, CLINKER, top=CLINKER * 1.1, top_ring=top_ring, shade=(0.6, 0.85))
    m.hull(np.r_[np.c_[top_ring[:, 0], np.full(n, 0.05), top_ring[:, 1]],
                 [[rng.uniform(-0.05, 0.05), 0.11, rng.uniform(-0.03, 0.03)],
                  [0.18, 0.08, 0.05], [-0.2, 0.075, -0.06], [0.05, 0.09, -0.12], [-0.08, 0.085, 0.12]]],
           CLINKER, (0.85, 1.05))
    # 颗粒：凸多面体，边长 0.035–0.06
    placed = 0
    while placed < 34:
        x, z = rng.uniform(-0.44, 0.44), rng.uniform(-0.3, 0.3)
        if (x / 0.46) ** 2 + (z / 0.32) ** 2 > 1.0:
            continue
        base = 0.05 + 0.055 * max(0.0, 1 - (x / 0.4) ** 2 - (z / 0.28) ** 2)
        s = rng.uniform(0.02, 0.032)
        # 圆钝的颗粒：八面体加一点抖动，随机偏航，压扁一些
        a = rng.uniform(0, pi)
        oct_ = np.array([[1, 0, 0], [-1, 0, 0], [0, 0.75, 0], [0, -0.3, 0], [0, 0, 1], [0, 0, -1],
                         [0.6, 0.45, 0.6], [-0.6, 0.45, -0.6]], float)
        oct_ *= rng.uniform(0.8, 1.2, (8, 1))
        R = np.array([[cos(a), 0, sin(a)], [0, 1, 0], [-sin(a), 0, cos(a)]])
        pts = np.array([x, base + 0.3 * s, z]) + (oct_ @ R.T) * np.array([s, s, s * rng.uniform(0.7, 1.0)])
        tone = CLINKER if rng.random() < 0.7 else CLINKER2
        m.hull(pts, tone * rng.uniform(0.9, 1.15), (0.75, 1.1))
        placed += 1
    xyz, col = m.done()
    lo, hi = xyz.reshape(-1, 3).min(0), xyz.reshape(-1, 3).max(0)
    assert lo[0] >= -0.5432 and hi[0] <= 0.5432 and lo[2] >= -0.4032 and hi[2] <= 0.4032 and hi[1] <= 0.16 and lo[1] >= -1e-6, (lo, hi)
    return xyz, col


# ---- 64 考勤板：两根立柱 + 木框挂板（1.2 × 0.9 × 0.08）+ 六排铜牌挂钩、牌面空白 + 两根回墙撑 ----

WOOD = rgb("7b5534")
WOOD_DK = rgb("4f3622")
PANEL = rgb("5d6a55")  # 刷过的灰绿漆底板
TAG = rgb("b08a45")


def model_64():
    """直接给世界坐标（墙在 x=527.0，板面朝 +x）；全部落在 p186 四个碰撞盒里。"""
    m = Mesh(64)
    rng = m.rng
    zc = -185.0
    for sz in (-1, 1):  # 立柱：0.08 × 0.08，从找平座顶 0.32 到 1.84
        m.box(527.66, 527.74, 0.32, 1.84, zc + sz * 0.70 - 0.04, zc + sz * 0.70 + 0.04, WOOD_DK, shade=(0.7, 1.0))
    m.box(527.67, 527.73, 0.50, 0.56, zc - 0.66, zc + 0.66, WOOD_DK * 0.9)  # 下横撑
    # 挂板：外框 0.06 宽、0.08 厚；底板缩进 0.02
    x0, x1 = 527.70, 527.78
    y0, y1, z0, z1 = 0.86, 1.76, zc - 0.60, zc + 0.60
    m.box(x0, x1 - 0.02, y0, y1, z0, z1, PANEL, shade=(0.85, 1.0))
    for a, b, c, d in ((y0, y0 + 0.06, z0, z1), (y1 - 0.06, y1, z0, z1), (y0 + 0.06, y1 - 0.06, z0, z0 + 0.06),
                       (y0 + 0.06, y1 - 0.06, z1 - 0.06, z1)):
        m.box(x0, x1, a, b, c, d, WOOD, top=WOOD * 1.12, shade=(0.88, 1.0))
    m.box(x1 - 0.02, x1, 1.60, 1.68, zc - 0.36, zc + 0.36, WOOD * 1.1, shade=(0.95, 1.0))  # 抬头空白木条
    # 铜牌：6 排 × 9 列，约一成空钩（只剩钩）
    for r in range(6):
        y = 0.98 + r * 0.103
        for c in range(9):
            z = zc - 0.48 + c * 0.12
            m.xbox(x1 - 0.02, x1 - 0.005, y + 0.052, y + 0.062, z - 0.006, z + 0.006, rgb("2f2a24"))  # 钩
            if rng.random() < 0.1:
                continue
            tone = TAG * rng.uniform(0.8, 1.12)
            m.xbox(x1 - 0.02, x1 - 0.008, y, y + 0.05, z - 0.038, z + 0.038, tone, shade=1.0)
    for sz in (-1, 1):  # 回墙撑（落在两个 0.71 × 0.11 × 0.095 的盒里）
        m.box(527.0, 527.70, 1.565, 1.625, zc + sz * 0.55 - 0.03, zc + sz * 0.55 + 0.03, WOOD_DK * 0.85)
    xyz, col = m.done()
    p = xyz.reshape(-1, 3)
    body = (p[:, 0] >= 527.62) & (p[:, 0] <= 528.20) & (p[:, 2] >= -185.75) & (p[:, 2] <= -184.25) & (p[:, 1] >= 0.32 - 1e-6) & (p[:, 1] <= 1.846)
    arm = (p[:, 0] >= 527.0 - 1e-6) & (p[:, 0] <= 527.71) & (np.abs(np.abs(p[:, 2] - zc) - 0.55) <= 0.0475 + 1e-6) & (p[:, 1] >= 1.54) & (p[:, 1] <= 1.65)
    assert (body | arm).all(), p[~(body | arm)][:5]
    return xyz, col


def place(xyz, at, yaw):
    """局部（y 向上）→ 世界：绕 y 转 yaw 度（Unity 约定）再平移。"""
    t = np.radians(yaw)
    R = np.array([[cos(t), 0, sin(t)], [0, 1, 0], [-sin(t), 0, cos(t)]])
    return xyz @ R.T + np.asarray(at)


def records(xyz, col):
    n = np.cross(xyz[:, 1] - xyz[:, 0], xyz[:, 2] - xyz[:, 0])
    length = np.linalg.norm(n, axis=1)
    assert length.min() > 1e-10
    out = np.zeros(xyz.shape[:2], art.RECORD)
    out["pos"] = xyz.astype("<f4")
    out["normal"][:, :, :3] = np.rint(n / length[:, None] * 127)[:, None, :]
    out["color"][:, :, :3] = np.rint(np.clip(col, 0, 1) * 255)
    out["color"][:, :, 3] = 255
    return out


def world_matrix(sc, go_id):
    tf = next(sc.objects[c["component"]["m_PathID"]] for c in sc.objects[go_id].read_typetree()["m_Component"]
              if sc.objects[c["component"]["m_PathID"]].type.name == "Transform")
    M = np.eye(4)
    while tf is not None:
        t = tf.read_typetree()
        q = t["m_LocalRotation"]
        x, y, z, w = q["x"], q["y"], q["z"], q["w"]
        R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                      [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                      [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
        L = np.eye(4)
        L[:3, :3] = R * np.array([t["m_LocalScale"][k] for k in "xyz"])
        L[:3, 3] = [t["m_LocalPosition"][k] for k in "xyz"]
        M = L @ M
        f = t["m_Father"]["m_PathID"]
        tf = sc.objects[f] if f else None
    return M


def components(sc, go_id):
    return {sc.objects[c["component"]["m_PathID"]].type.name: sc.objects[c["component"]["m_PathID"]]
            for c in sc.objects[go_id].read_typetree()["m_Component"]}


def apply(b, edits, transforms, **_):
    sc = b.files[streams.SCENE]
    shared = b.files[streams.SHARED]
    models = {"62_斗提机短机脚": model_62, "63_熟料散粒": model_63, "64_考勤板": model_64}
    report = {}
    for name, slot in SLOTS.items():
        comps = components(sc, slot["go"])
        go = sc.objects[slot["go"]].read_typetree()
        assert go["m_Name"] == slot["kind"], (name, go["m_Name"])
        M = world_matrix(sc, slot["go"])
        assert np.allclose(M[:3, 3], slot["at"], atol=2e-3), (name, M[:3, 3])
        # 关占位件的渲染器
        r = comps["MeshRenderer"]
        rt = r.read_typetree()
        assert rt["m_Enabled"] == 1
        rt["m_Enabled"] = 0
        transforms[r.path_id] = r.save_typetree(rt)
        # 新面追加到同房间的 Vertex_One 合批网格（渲染器在原点、单位变换）
        tc = components(sc, slot["target"])
        assert np.allclose(world_matrix(sc, slot["target"]), np.eye(4)), name
        mats = tc["MeshRenderer"].read_typetree()["m_Materials"]
        assert len(mats) == 1 and shared.objects[mats[0]["m_PathID"]].read_typetree()["m_Name"] == "Vertex_One", name
        mesh = tc["MeshFilter"].read_typetree()["m_Mesh"]
        assert mesh["m_FileID"] == 1, name
        xyz, col = models[name]()
        if name != "64_考勤板":
            xyz = place(xyz, slot["at"], slot["yaw"])
        recs = records(xyz, col)
        edits[mesh["m_PathID"]][1].append(recs)
        # 碰撞盒：只改尺寸与中心（局部 y 与世界 y 同向，转角只绕 y）
        cols = {}
        for gid, spec in slot["colliders"].items():
            box = components(sc, gid)["BoxCollider"]
            bt = box.read_typetree()
            My = world_matrix(sc, gid)
            assert np.allclose(My[:3, 1], (0, 1, 0), atol=1e-4), name
            y_now = My[1, 3]
            before = copy.deepcopy((bt["m_Size"], bt["m_Center"]))
            bt["m_Size"]["y"] = spec["size_y"]
            bt["m_Center"]["y"] = spec["base"] + spec["size_y"] / 2 - y_now
            transforms[box.path_id] = box.save_typetree(bt)
            cols[str(box.path_id)] = dict(before=before, after=(bt["m_Size"], bt["m_Center"]))
        report[name] = dict(faces=len(recs), uniqueVertices=int(len(np.unique(recs.reshape(-1).view("V24")))),
                            hidden=r.path_id, mesh=mesh["m_PathID"], colliders=cols,
                            bounds=[xyz.reshape(-1, 3).min(0).round(3).tolist(), xyz.reshape(-1, 3).max(0).round(3).tolist()])
        print("extras", name, report[name]["faces"], "faces", report[name]["bounds"], flush=True)
    return report
