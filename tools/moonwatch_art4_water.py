"""art4：洪峰时闸口的落水、导流洞里的积水，换成和河面同一套水。

旧版这两处是没有流向、没有波纹的纯色面：洞里那层是半透明贴花，像铺了块蓝绿塑料板；
闸口那片水面顶到 4.56 米，而闸门抬满后门底只有 2.0 米，水从门板中间穿出来。
- 落水：三孔从门底出水，孔间墩尾两股水撞起一道脊，往下游落到河面翻一道水跃，再和河面接平。
- 洞里：流向顺着主洞中线，贴洞壁的地方起一圈沫；边线仍是原来的边线。

顶点编码同 moonwatch_art3_water.py：uv0.x = 流向 0..63 × 32 + 流速，uv0.y = 离岸 × 32 + 白水；颜色是线性水色。
单独看：python -X utf8 tools/moonwatch_art4_water.py
"""
import math

import numpy as np

import moonwatch_art as art

CHUTE = "States/flood/peak/Visual/main/VIS_Vertex_Two_"
POOL = "/Visual/tunnel/VIS_MW409_Two_"
RIVER = "Vertex_One_Water"
# 闸口：门背面、河面起点；三扇门的门心与半宽；门底抬满后的高度与洪峰河面
Z0, Z1 = 146.28, 139.0
DOORS, HALF = (129.333, 132.0, 134.667), 1.02
LIP, LEVEL = 1.93, .5
STEP = .13
# 主洞中线（世界坐标 x, z），从堵头往出口
BORE = np.array([[546, -162], [558, -163], [569.9, -164.1], [577.6, -165.4], [585, -168.1], [591.8, -172], [597.8, -177.1], [602.9, -183.1],
                 [609.2, -192.1], [615.5, -201.1], [620.6, -207.1], [626.6, -212.2], [633.4, -216.1], [640.5, -219], [652, -223.2], [665, -228]], float)


def smooth(low, high, x):
    t = np.clip((x - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def ripple(x, z, seed):
    """几道错开的正弦叠成的不规则起伏，-1..1。"""
    rng = np.random.default_rng(seed)
    out, total = 0, 0
    for k in range(6):
        a, f, p = rng.uniform(0, math.tau), rng.uniform(.7, 1.2) * 1.55 ** k, rng.uniform(0, math.tau)
        out = out + np.sin((x * math.cos(a) + z * math.sin(a)) * f + p) / 1.35 ** k
        total += 1 / 1.35 ** k
    return out / total * 1.5


def encode(direction, speed, shore, white):
    """direction 是 (x, z)，不必归一；speed 米 / 秒；shore、white 0..1。"""
    angle = np.arctan2(direction[..., 1], direction[..., 0]) % math.tau
    heading = np.rint(angle / math.tau * 64).astype(int) % 64
    pace = np.rint(np.sqrt(np.clip(speed, 0, 5) / 5) * 31).astype(int)
    edge, foam = np.rint(np.clip(shore, 0, 1) * 63).astype(int), np.rint(np.clip(white, 0, 1) * 31).astype(int)
    return np.stack([heading * 32 + pace, edge * 32 + foam], -1).astype("f4")


def chute():
    """闸口落水：一张规则网格，返回 (顶点, 三角)。"""
    nx, nz = int(round(8.7 / STEP)) + 1, int(round((Z0 - Z1) / STEP)) + 1
    s = np.linspace(0, 1, nz)[:, None]
    width = 3.86 + .42 * smooth(.3, 1, s)                                    # 出闸墩以后往两边散一点
    across = np.linspace(-1, 1, nx)[None]
    x, z = 132.0 + across * width, np.broadcast_to(Z0 + (Z1 - Z0) * s, (nz, nx))
    noise, fine = ripple(x * 1.1, z * .8, 7), ripple(x * 2.6, z * 2.1, 19)
    # 出闸的三股：门宽内是平的水舌，越往下游越宽，最后并成一片
    reach = HALF + .75 * smooth(.05, .55, s)
    jet = np.max([1 - smooth(reach - .16, reach + .10, np.abs(x - c)) for c in DOORS], 0)
    fall = LEVEL + .03 + (LIP - LEVEL - .03) * (1 - smooth(.10, .74, s))
    wake = LEVEL + .10 + .55 * (LIP - LEVEL) * (1 - smooth(.0, .6, s)) * smooth(.0, .22, s)
    y = wake + (fall - wake) * np.maximum(jet, smooth(.42, .62, s))
    # 墩尾：两股水斜着撞到一起，隆起一道脊，往下游慢慢散开
    piers = [(DOORS[0] + DOORS[1]) / 2, (DOORS[1] + DOORS[2]) / 2]
    ridge = np.max([np.exp(-((x - p) / (.13 + .34 * s)) ** 2) for p in piers], 0) * smooth(.10, .26, s) * (1 - smooth(.50, .82, s))
    y = y + .42 * ridge * (1 + .35 * fine)
    # 立波一道道往下游走，水跃翻在落到河面的地方
    body = smooth(.08, .3, s) * (1 - smooth(.84, 1, s))
    y = y + body * (.075 * np.sin((Z0 - z) * 5.2 + across * 1.7 + noise * 1.9) + .07 * noise + .035 * fine)
    roll = np.exp(-((s - .775 - .035 * noise) / .055) ** 2)
    y = y + roll * (.27 + .12 * noise + .06 * fine)
    # 两侧和下游端收到河面以下，和河面自然相交，看不见边
    rim = np.minimum(smooth(1.0, .90, np.abs(across)) * (1 - s) + smooth(1.0, .72, np.abs(across)) * s, 1 - smooth(.90, 1, s))
    y = (LEVEL - .10) + (y - LEVEL + .10) * rim
    # 刚出门底的水舌是整的、发绿发亮；往下撕开、撞脊、水跃处全白
    tongue = jet * (1 - smooth(.10, .42, s))
    white = np.clip(.40 + .22 * noise + .16 * fine + .55 * ridge + .75 * roll + .25 * (1 - jet) * (1 - smooth(.3, .6, s)), 0, 1)
    white = white * (1 - .82 * tongue) * (1 - .45 * smooth(.86, 1, s)) + .05
    speed = 1.25 - .35 * smooth(.7, 1, s) + .15 * tongue
    lean = np.stack([(x - 132) * .06 + .10 * noise, np.full_like(x, -1.0)], -1)
    colour = np.array([33, 47, 39]) + np.array([14, 32, 26]) * tongue[..., None]
    # 法线按高度差算
    gx = np.gradient(y, axis=1) / np.gradient(x, axis=1)
    gz = np.gradient(y, axis=0) / np.gradient(z, axis=0)
    normal = np.stack([-gx, np.ones_like(y), -gz], -1)
    normal /= np.linalg.norm(normal, axis=-1, keepdims=True)
    v = np.zeros(nx * nz, art.RECORD)
    v["pos"] = np.stack([x, y, z], -1).reshape(-1, 3)
    v["normal"][:, :3] = np.rint(normal.reshape(-1, 3) * 127)
    v["color"][:, :3] = np.clip(np.rint(colour.reshape(-1, 3)), 0, 255)
    v["color"][:, 3] = 255
    v["uv"] = encode(lean, speed * np.ones_like(x), np.zeros_like(x), white).reshape(-1, 2)
    a = (np.arange(nz - 1)[:, None] * nx + np.arange(nx - 1)[None]).ravel()
    # z 往下游减小、x 往东增大：这个绕序朝上（Unity 左手系顺时针为正面）
    tri = np.concatenate([np.stack([a, a + 1, a + nx], -1), np.stack([a + 1, a + nx + 1, a + nx], -1)]).astype("<u4")
    p = v["pos"].astype(float)
    up = np.cross(p[tri[:, 1]] - p[tri[:, 0]], p[tri[:, 2]] - p[tri[:, 0]])[:, 1]
    assert (up > 0).all() or (up < 0).all()
    return v, tri if (up > 0).all() else tri[:, ::-1]


def pool(v, tri, walls, high):
    """洞里的积水：点位不动，写上流向、离壁和白水。walls 是 (x0, z0, 步长, 离壁距离图)。"""
    out = np.zeros(len(v), art.RECORD)
    out["pos"] = v["pos"]
    p = v["pos"][:, [0, 2]].astype(float)
    a, b = BORE[:-1], BORE[1:]
    d = b - a
    t = np.clip(((p[:, None] - a) * d).sum(-1) / (d * d).sum(-1), 0, 1)
    away = np.linalg.norm(p[:, None] - (a + d * t[..., None]), axis=-1)
    near = away.argmin(1)
    off = away[np.arange(len(p)), near]
    # 拐弯处按左右两段的比例过渡，流向不突然折
    way = d / np.linalg.norm(d, axis=1, keepdims=True)
    w = 1 / (away + .6) ** 4
    flow = (way[None] * w[..., None]).sum(1)
    main = 1 - smooth(3.4, 5.2, off)
    x0, z0, step, far = walls
    c = np.clip(((p[:, 0] - x0) / step).astype(int), 0, far.shape[1] - 1)
    r = np.clip(((p[:, 1] - z0) / step).astype(int), 0, far.shape[0] - 1)
    wall = far[r, c]
    noise = ripple(p[:, 0], p[:, 1], 31)
    speed = (.22 + (1.45 if high else .16) * main) * (1 + .25 * noise)
    white = (.20 * main * smooth(1.4, .2, wall) + .16 * main * smooth(.25, .9, noise)) * (1 if high else .15)
    out["normal"][:, 1] = 127
    out["color"] = [26, 45, 41, 255]
    out["uv"] = encode(flow, speed, 1 - np.clip(wall / 3, 0, 1), white)
    a, b, c = (out["pos"][tri[:, i]].astype(float) for i in range(3))
    up = np.cross(b - a, c - a)[:, 1]
    return out, np.where((up < 0)[:, None], tri[:, ::-1], tri).astype("<u4")


def surge(river, fall, tri, level):
    """洪峰漫过跌坎以后，溪水在哪儿撞上抬高的河面，白沫就从哪儿起，顺着水往下游散开。
    原来那片白沫还留在平时跌坎的脚下，隔着两米多深的水，成了河心一块直边的碎白。"""
    p = fall["pos"].astype(float)
    line = []
    for a, b in ((0, 1), (1, 2), (2, 0)):
        u, w = p[tri[:, a]], p[tri[:, b]]
        k = (u[:, 1] - level) * (w[:, 1] - level) < 0
        line.append(u[k] + (w[k] - u[k]) * ((level - u[k, 1]) / (w[k, 1] - u[k, 1]))[:, None])
    line = np.concatenate(line)[:, [0, 2]]
    code = np.clip(np.rint(river["uv"].astype(float)), 0, 2047)
    q = river["pos"][:, [0, 2]].astype(float)
    away = np.linalg.norm(q[:, None] - line[None], axis=-1).min(1)
    middle = line.mean(0)
    noise, fine = ripple(q[:, 0] * .9, q[:, 1] * .9, 41), ripple(q[:, 0] * 2.3, q[:, 1] * 2.3, 43)
    # 出溪口先顺着溪水冲，再被河水带着拐弯
    along = (q - middle) @ np.array([.55, -.83])
    bend = middle + np.outer(np.clip(along, 0, 9), [.55, -.83]) + np.outer(np.clip(along, 0, 9) ** 2 * .045, [-.83, -.55])
    aside = np.linalg.norm(q - bend, axis=1)
    plume = .82 * np.exp(-(aside / (2.2 + .30 * np.clip(along, 0, 9))) ** 2) * np.exp(-np.clip(along, 0, 30) / 7.0) * (along > -1)
    foam = np.clip((.85 * np.exp(-(away / 1.5) ** 2) + plume) * (1 + .35 * noise + .25 * fine), 0, 1)
    old = code[:, 1] % 32
    near = smooth(24, 13, np.linalg.norm(q - middle, axis=1))              # 只管溪口这一片，桥下那道白水不动
    new = np.rint(old * (1 - near) + np.maximum(np.minimum(old, 4), foam * 31) * near)
    out = river.copy()
    out["uv"][:, 1] = code[:, 1] - old + new
    return out


def walls(export):
    """导流洞里每格离最近洞壁多远（米）。"""
    import json

    from scipy.ndimage import distance_transform_edt
    layer = next(q for q in json.loads((export / "moonwatch_layout.json").read_text(encoding="utf8"))["layers"] if q["id"] == "tunnel")
    nx, nz, step = layer["nx"], layer["nz"], layer["step"]
    height = np.fromfile(export / "grid_tunnel_height.f32", "<f4").reshape(nz, nx)
    room = np.isfinite(height) & (height > -50) & (height < 50)
    return 520.0, -240.0, step, distance_transform_edt(room) * step


def main():
    v, tri = chute()
    p = v["pos"]
    print("闸口落水 顶点 %d 三角 %d  y %.2f..%.2f" % (len(v), len(tri), p[:, 1].min(), p[:, 1].max()))
    white = v["uv"][:, 1] % 32
    for z in np.linspace(Z0, Z1, 9):
        k = np.abs(p[:, 2] - z) < STEP * .6
        print("  z %.1f  y %.2f..%.2f  白水 %.0f..%.0f" % (z, p[k, 1].min(), p[k, 1].max(), white[k].min(), white[k].max()))


if __name__ == "__main__":
    main()
