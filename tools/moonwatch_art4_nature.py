"""望月川第四批美术：山石与植被的对照表。

导出里的山石植被只有三种原件：十二面体（石头、灌木、竹叶、树冠、果子）、圆锥（针叶、芦苇、枯枝）、圆柱（树干）。
生成源码（docs/design/moonwatch-dam/proto/outer-*.mjs）给每一种东西写死了颜色，所以按颜色就能认出它是什么。
这里定：换成哪个造型（moonwatch_art4_shapes）、改成什么颜色、属于材质库哪一类。
配色方向：石头从黄褐收成冷灰、按片区分冷暖；草木压深、叶尖偏黄；泥土偏红褐。每个片区一眼能分开。
"""
import numpy as np

import moonwatch_art4_shapes as S


def linear(text):
    c = np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)], "f8") / 255
    return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)


def hexes(tint):
    h = np.rint(srgb(tint) * 255).astype("i4")
    return h[:, 0] << 16 | h[:, 1] << 8 | h[:, 2]


ROCKS = {
    # 西：采石场石灰岩，灰白带一点暖
    "988674": "8a867d", "b8a38c": "9f9a8e", "766655": "67676a", "cfb697": "aea798", "8c7b69": "787774", "a28b74": "8d8579", "ad9b85": "979288", "9f907c": "858380", "736961": "606268", "bda993": "a19c92",
    # 东：高地板岩，青灰
    "a58b73": "7c8083", "d2ac79": "929392", "8c705b": "6c7074", "796759": "62666a", "b19071": "82858a", "b09a80": "87898b", "bda87b": "8d8e8c", "69615a": "5d6165", "948677": "75797d", "b09b82": "888b8d", "ab8970": "7e8184", "746a5e": "656a6e", "bd9d79": "8f908f",
    # 东南：公园页岩，灰里带一点褐
    "be9f77": "8f8b82", "926f5b": "6d6a69", "a68062": "7b7772", "836857": "625f61", "b6987d": "8a877f", "a6927b": "7e7e7a",
    # 南：河边青石
    "908366": "7c7f7b", "7b7261": "666c6e", "99856e": "7b7f7f", "c19b75": "8e8f89", "8a7870": "70767a",
}
BUSHES = {
    # 西：干燥的灌丛
    "667254": "56673a", "8d9159": "77803f", "a59860": "8f8644", "7b7749": "666a37",
    "707441": "55672f", "8e874b": "74773a", "687044": "506235", "b36d57": "a9574a",
    "706444": "545f33", "62643d": "46562d", "858739": "64772d", "896830": "7f682d", "79744a": "586634",
    "46664e": "36583a", "597349": "486a35", "758146": "5f7633", "778451": "627a3a", "586d4e": "44633b", "828047": "5f6f33", "d68168": "cf6a55", "e6b76b": "e3a94f",
    "596241": "3f5530", "655c3d": "4a5230", "9a6f43": "7c5a34", "8f914b": "6a7a35", "6b7839": "52692c", "bc873f": "a57030", "adad54": "8b9940", "959345": "738437",
}
CROWNS = {
    "65793b": "48652b", "799042": "5b7b35", "929f4b": "7a933c", "455841": "2f4a33", "58653e": "425832",
    "798a47": "567439", "9b9f50": "7d9040", "b47435": "a65a26", "e2a13d": "d48a2c",
}
LEAVES = {"929f50": "6f8138", "a1a554": "808c40", "657a40": "4b6430"}
FRUIT = {"eb8023": "e57a1c", "f2b43e": "eda92f", "e49138": "e0802a", "f6db9f": "f0dcb0"}
CLODS = {"997953": "75553a", "8b7844": "6a5838"}
CONES = {
    "51634d": "3a5838", "738052": "527043", "898c5f": "6f864c", "3b5146": "2c483b", "526956": "3e5f48", "718054": "5c794a",
    "697448": "557038", "556744": "435e37", "53664b": "425f3a", "6e8558": "587a46", "889858": "769046", "416451": "345842",
    "45573e": "33502f", "62734e": "4a693a", "7e8956": "688445",
    "455d49": "36573f", "355b45": "2c4f3a", "507245": "446a3a", "74904d": "648543", "596856": "475f3f", "959852": "7f8f3e",
}
SPIKES = {"849043": "76893a", "c8aa4b": "bd9c48", "966240": "74492f", "7c624b": "6b5442"}
TRUNKS = {k: "5e4433" for k in ("69503f", "73513e", "765136", "835235", "715139", "6c4630")}
CANES = {"b1a459": "a09a4c", "829045": "6f8438"}
STONE_ZONES = {"W": 0.0, "E": .55, "SE": .75, "S": .6, "SW": .8, "CORE": .3}      # 石头顶上长青苔的比例


def table(rows):
    return {int(k, 16): linear(v) for k, v in rows.items()}


KIND = {}
for name, rows in (("rock", ROCKS), ("bush", BUSHES), ("crown", CROWNS), ("spray", LEAVES), ("fruit", FRUIT), ("clod", CLODS)):
    for k, v in table(rows).items():
        KIND["rock", k] = (name, v)
for k, v in table(CANES).items():
    KIND["bamboo", k] = ("cane", v)
for name, rows in (("tier", CONES), ("spike", SPIKES)):
    for k, v in table(rows).items():
        KIND["cone", k] = (name, v)
for k, v in table(TRUNKS).items():
    KIND["drum", k] = ("trunk", v)


def near(kind, code):
    """颜色经过浮点往返会差一两级，取最近的登记色。"""
    best, gap = None, 7
    for (k, c), row in KIND.items():
        if k != kind:
            continue
        d = max(abs((c >> s & 255) - (code >> s & 255)) for s in (0, 8, 16))
        if d < gap:
            best, gap = row, d
    return best


def hash01(x, z, salt):
    v = np.sin(np.floor(x * 97.0) * 12.9898 + np.floor(z * 97.0) * 78.233 + salt * 37.719) * 43758.5453
    return v - np.floor(v)


def build(name, size, seed):
    """按实际大小挑造型的细致程度：小件少用面。size 是世界里的宽、高、深。"""
    wide = max(size[0], size[2])
    if name == "rock":
        return S.rock(seed % 14, 7, .8, .075) if wide > 1.35 else S.rock(40 + seed % 10, 5, .8, .10)
    if name == "clod":
        return S.pebble(seed % 6, 1)._replace(cls=np.full(42, S.CLODS, "u1"))
    if name == "bush":
        return S.bush(seed % 12, 9, 3) if wide > 1.5 else S.ball(0) if wide < .34 else S.bush(20 + seed % 12, 6, 2)
    if name == "crown":
        return S.bush(40 + seed % 10, 11, 4)
    if name == "spray":
        return S.spray(seed % 10)
    if name == "fruit":
        return S.ball(0, S.LEAVES, .8)
    if name in ("tier", "skirt"):                           # skirt：上面还压着一层，不要尖顶
        return S.tier(seed % 14, 8 if size[0] > 1.6 else 6, name == "tier")
    if name == "trunk":
        return S.trunk(seed % 8)
    if name == "cane":
        return S.cane(0)
    if name == "spike":
        return S.spike(seed % 8)
    raise KeyError(name)


def moss(pos, normal, color, zone):
    """石头朝上的面长青苔：成片，不是每块都有。"""
    share = STONE_ZONES.get(zone, .4)
    if share <= 0:
        return color
    x, z = pos[:, 0], pos[:, 2]
    patch = .5 + .25 * np.sin(x * .21 + z * .13 + 1.7) + .25 * np.sin(z * .27 - x * .11 + .6) + .16 * np.sin(x * 1.1 + 2.3 * z)
    k = np.clip((patch - (1 - share)) * 3.2, 0, 1) * np.clip((normal[:, 1] - .55) / .35, 0, 1)
    green = linear("545f2e") * (.8 + .35 * patch[:, None])
    return color * (1 - .72 * k[:, None]) + green * .72 * k[:, None]
