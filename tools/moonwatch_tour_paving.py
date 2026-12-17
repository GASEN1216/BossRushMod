"""在原地形贴图的小块区域重绘，保留所有未命中的 BC7 块。"""

import ispc_texcomp as bc
import numpy as np
from moonwatch_tour_source import BASE
from PIL import Image

ORIGINAL = BASE / "export"

# 背景田地均在界外。道路和紧靠围墙的土路留白，S1 整片不参与。
SITES = {
    "W1": (-248, 33.2, -1, 0),
    "W2": (-248, 149.6, -1, 0),
    "W3": (-248, -214, -1, 0),
    "S2": (312, -410, 0, -1),
    "E1": (472, 138.2, 1, 0),
    "E2": (472, -31, 1, 0),
    "E3": (472, -293, 1, 0),
}


def maps(art):
    uv = {"vale_2_1": (135, -219, 194, 194, ["east"])}
    for group, rec, mat, attr, f, w, c in art.geometry.batches(
        ORIGINAL, art.load(ORIGINAL / "manifest.json")
    ):
        if "界外坡岸" not in rec["path"]:
            continue
        pos, _ = art.geometry.expand(attr, f, w)
        tc = attr["TEXCOORD_0"]
        extent = np.rint(np.ptp(pos[:, :2], axis=0) / np.ptp(tc, axis=0))
        origin = np.rint(pos[0, :2] - extent * tc[0])
        assert np.max(abs(origin + extent * tc - pos[:, :2])) < 0.001
        for site, (x, z, dx, dz) in SITES.items():
            a, b = pos[:, :2].min(0), pos[:, :2].max(0)
            if np.any(b < [x - 31, z - 31]) or np.any(a > [x + 31, z + 31]):
                continue
            if np.min((pos[:, 0] - x) * dx + (pos[:, 1] - z) * dz) > 0.1:
                continue
            name = mat["map"].split("/")[-1][:-4]
            item = uv.setdefault(name, (*origin, *extent, []))
            if site not in item[-1]:
                item[-1].append(site)
    assert {site for row in uv.values() for site in row[-1]} == set(SITES) | {"east"}
    return uv


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    return a + (b - a) * t[..., None]


def junction(x, z, base, noise):
    # 末段路轴为 (1,-3)。石铺与县道共用一条直的收边线。
    q, v = (
        (3 * (x - 234) + (z + 174)) / np.sqrt(10),
        (3 * (z + 174) - (x - 234)) / np.sqrt(10),
    )
    edge = (v + 0.52 * q) / 1.115
    width = 3.48
    mask = (
        smooth(-8, -5, q)
        * (1 - smooth(4.5, 6.4, v))
        * (1 - smooth(4.5, 6, q))
        * smooth(-5.8, -4.3, v)
    )
    soil = np.array([192, 169, 133]) + (4 * np.cos(x + z * 0.41) + noise * 3)[..., None]
    road = smooth(-0.25, 0.25, width - abs(q)) * smooth(1.7, 2.0, v)
    asphalt = (
        np.array([109, 98, 91])
        + (noise * 4 + 3 * np.sin(x + z) - 7 * np.exp(-(((abs(q) - 1.0) / 0.28) ** 2)))[
            ..., None
        ]
    )
    stripe = (1 - smooth(0.052, 0.131, abs(abs(q) - 3.21))) * smooth(2, 2.3, v)
    stop = smooth(0, 0.12, 0.18 - abs(v - 2.38)) * smooth(0, 0.14, 3 - abs(q))
    tar = mix(
        asphalt,
        np.array([226, 200, 155]),
        np.maximum(stripe, stop) * (0.83 + 0.055 * noise),
    )
    # 错缝石块，侧边加单列压边石，柏油提前停在石街北侧。
    side = np.minimum(3.49 - q, 2.04 + edge)
    top = np.maximum(2.1 - v, 2.04 - edge)
    stone = np.minimum(side, top)
    row = np.floor(edge / 0.55)
    col = (q * 0.89 - v * 0.455) / 1.34 + 0.5 * (row % 2)
    mortar = np.maximum(
        1 - smooth(0.01, 0.08, abs((edge / 0.55 + 0.5) % 1 - 0.5)),
        1 - smooth(0.009, 0.05, abs((col + 0.5) % 1 - 0.5)),
    )
    key = np.sin(np.floor(col) * 57 + row * 131)
    blocks = np.array([163, 149, 129]) + (key * 9 + noise * 4 - 23 * mortar)[..., None]
    curb = (1 - smooth(0.21, 0.36, side)) * (1 - smooth(1.84, 2.15, v))
    end = np.where(side == 3.49 - q, v, q)
    blocks = mix(
        blocks,
        np.array([190, 175, 151])
        + (noise * 3 - 26 * (1 - smooth(0, 0.08, abs((end + 0.5) % 1 - 0.5))))[
            ..., None
        ],
        curb,
    )
    stones = smooth(-0.16, 0.11, stone)
    paving = mix(mix(soil, blocks, stones), tar, road)
    # 西侧的旧街头和北面的标线在原底图渐接。
    mask *= np.maximum(
        smooth(-5, -2, q), smooth(-3.4, -2.2, edge) * (1 - smooth(2, 3.1, edge))
    )
    return mix(base, paving, mask)


def fields(x, z, base, noise, site):
    px, pz, dx, dz = SITES[site]
    d = (x - px) * dx + (z - pz) * dz
    s = (x - px) * dz - (z - pz) * dx
    seed = list(SITES).index(site) + 1
    # 原柏油、标线及其路肩留空。沿缓坡划分几块不同方向的作物和泥埂。
    if site in ("W1", "E2"):
        lane = smooth(6, 7.4, abs(z - pz))
    elif site == "W2":
        lane = smooth(1.2, 1.9, abs(z - pz))
    else:
        lane = 1.0
    use = (
        smooth(1.0, 2.5, d)
        * (1 - smooth(14.5, 17.6, d))
        * (1 - smooth(19, 27, abs(s)))
        * lane
    )
    use *= smooth(133, 153, base[..., 0])
    along = s + 0.11 * d + seed * 2.7
    parcel = np.floor(along / 10)
    margin = np.minimum((along % 10), 10 - along % 10)
    kind = (parcel + seed) % 3
    u = np.where(kind == 0, d + 0.09 * s, s - 0.15 * d) + 0.08 * np.sin(
        0.61 * s + d * 0.29
    )
    bed = (u / (1.0 + 0.11 * kind)) % 1
    sprout = np.sin(np.pi * bed) ** 2
    leaves = smooth(0.36, 0.75, sprout + 0.13 * noise)
    shade = np.sin(s * 0.74 - d) * 4 + noise * 5 + 6 * np.cos(s * 0.57 + d * 0.81)
    earth = (
        np.array([149, 120, 80])
        + (shade + 17 * sprout - 14 * np.sin(bed * 6.28))[..., None]
    )
    hue = np.array([[143.0, 153.0, 78.0], [125.0, 142.0, 75.0], [182.0, 162.0, 85.0]])[
        kind.astype(int)
    ]
    plant = hue + (shade + 19 * sprout + 8 * np.sin(5.7 * d + 1.7 * s))[..., None]
    crops = mix(earth, plant, leaves)
    path = (
        np.array([180.0, 155.0, 105.0])
        + (shade - 26 * np.exp(-(((margin - 0.36) / 0.11) ** 2)))[..., None]
    )
    color = mix(path, crops, smooth(0.35, 0.65, margin))
    return mix(base, color, use * 0.9)


def paint(obj, t, params):
    assert t["m_TextureFormat"] == 25 and not t["m_StreamData"]["size"]
    w, h = t["m_Width"], t["m_Height"]
    x0, z0, sx, sz, sites = params
    rgba = np.asarray(obj.read().image.convert("RGBA"))[::-1].copy()
    old = rgba.copy()
    rng = np.random.default_rng(1216)
    for site in sites:
        px, pz, r = (234, -174, 12) if site == "east" else (*SITES[site][:2], 30)
        i, j = max(0, int((px - r - x0) * w / sx)), max(0, int((pz - r - z0) * h / sz))
        ii, jj = (
            min(w, int((px + r - x0) * w / sx)),
            min(h, int((pz + r - z0) * h / sz)),
        )
        if i >= ii or j >= jj:
            continue
        yy, xx = np.mgrid[j:jj, i:ii]
        x = x0 + (xx + 0.5) * sx / w
        z = z0 + (yy + 0.5) * sz / h
        base = rgba[j:jj, i:ii, :3].astype(float)
        noise = rng.normal(size=x.shape)
        out = (
            junction(x, z, base, noise)
            if site == "east"
            else fields(x, z, base, noise, site)
        )
        rgba[j:jj, i:ii, :3] = np.clip(out.round(), 0, 255)
    delta = rgba.astype("f4") - old
    # 只替换有变化的块。极远小图保留原字节，不重压整张图。
    offset = 0
    data = bytearray(t["image data"])
    changed = []
    settings = bc.BC7EncSettings.from_profile("basic")
    for level in range(t["m_MipCount"]):
        bw, bh = (w + 3) // 4, (h + 3) // 4
        size = bw * bh * 16
        if w >= 4 and h >= 4:
            where = (
                (np.abs(delta[:, :, :3]) >= 0.75)
                .any(axis=2)
                .reshape(bh, 4, bw, 4)
                .any(axis=(1, 3))
            )
            if where.any():
                y, x = np.where(where)
                left, right, lo, hi = x.min(), x.max() + 1, y.min(), y.max() + 1
                sub = rgba[4 * lo : 4 * hi, 4 * left : 4 * right]
                comp = bc.compress_blocks_bc7(
                    bc.RGBASurface(sub.tobytes(), sub.shape[1], sub.shape[0]), settings
                )
                blocks = np.frombuffer(data, "V16", bw * bh, offset=offset).reshape(
                    bh, bw
                )
                enc = np.frombuffer(comp, "V16").reshape(hi - lo, right - left)
                blocks[y, x] = enc[y - lo, x - left]
                changed.append(int(where.sum()))
            rgba = np.asarray(
                Image.fromarray(rgba).resize((w // 2, h // 2), Image.Resampling.BOX)
            )
            delta = delta.reshape(h // 2, 2, w // 2, 2, 4).mean(axis=(1, 3))
        offset += size
        w, h = max(1, w // 2), max(1, h // 2)
    assert offset == len(data)
    t["image data"] = bytes(data)
    return changed
