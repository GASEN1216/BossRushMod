"""art4：每个部件属于材质库哪一类、底色怎么调。

出击包里的件只有一个顶点色材质，靠颜色分不出木头和铁皮。这里按「是什么东西 + 部件是什么颜色」定类别：
先认东西（车辆、铁活、水泥件、石件、木活……），再在这一族里按色相和明暗分到具体材质。
底色只做整体收敛：以前木头、竹席、土墙全挤在一段黄橙里，画面一片黄；把这一段降饱和、略压暗，红蓝绿的点缀不动。
"""
import functools

import numpy as np

import moonwatch_art4_shapes as S

FAMILY = {}
for family, names in {
    "vehicle": "观光电瓶车 小轿车 运材卡车 翻斗车 叉车 油罐拖车 兽医推车 三轮车 轨道车 废弃轿车 钢模台车 自动售货机 配电箱 变压器 焊机柜 带轮器材柜 垃圾桶 器材箱 消防沙箱 隔离水马 路锥组 一排路锥 旧冰柜 "
               "售货亭 广告灯箱 导览牌 油锯箱 旧路牌 厂区限速牌 步道指示牌 收费道闸 塑料凳一摞 浮筒 露天展板 宣传栏（保护动物） 禁猎告示牌 布景板（画着月亮） 月亮雕塑 篮球架 工具箱 遮阳伞桌 自行车 黑板报架 灯光架 反光板 导演椅一排 摄影轨道",
    "rusty": "料车 翻在灰里的料车 运兽笼车 油桶垒的掩体 加油站废油桶 报废油罐 生锈的旧料斗 半埋的钢管 破碎机斗 废钢丝绳卷 钢筋笼 翻扣的铁皮船 打谷机 饲料桶 钢模板垛 大电缆盘 线缆盘 线缆卷",
    "metal": "空兽笼 防兽网卷 脚手管捆 钢管捆 拒马 隔离护栏 排队栏杆 单杠 天线基座 测绘三角架 探照灯架 钎杆捆 倒伏的信号杆 被风吹倒的气象杆 接地桩 隔离开关支架 护栏桩 水文标尺架 饮水槽",
    "sheet": "铁皮营区围挡 铁皮工棚板",
    "concrete": "预制涵管 水泥电杆垛 废电线杆 营区水泥墩 水泥洗衣台 混凝土试块堆 半截预制板墙 观测水泥墩 路缘石垛 旗杆台 水泥乒乓球台 吊车配重块 系船石墩 断墙",
    "earth": "基脚box 基脚round",
    "stone": "石桌石凳 观景石凳 洗衣石 石磨 石碾 景石（刻着「望月」） 景区界碑 山路里程碑 护坡石笼 田边土地庙",
    "brick": "砖垛 废窑砖堆",
    "tile": "青瓦垛",
    "ceramic": "水缸 腌菜缸 瓷瓶堆 绝缘子箱",
    "wicker": "竹篓摞 渔具篓 菜筐摞 猎人背篓 竹编粮囤 晒菜竹匾架 鸡笼 鸡鸭笼摞 晒谷竹席卷 竹席 干草捆 晒面架 稻草人 货郎担 卖竹器的板车 扬谷风车 竹筏 竹椅一摞",
    "fabric": "军用帐篷 猎人帐篷 职工的帆布包 码成墙的成品水泥 晾衣绳架 晾衣竿 警戒彩旗桩 游客的行李箱堆 戏服箱 集市摊棚 摊位棚架",
}.items():
    for name in names.split():
        FAMILY[name] = family


def hsv(c):
    """sRGB 0..1 → 色相 0..360、饱和、明度。"""
    r, g, b = c
    v, low = max(c), min(c)
    d = v - low
    s = d / v if v > 0 else 0
    if d < 1e-6:
        return 0.0, s, v
    h = (g - b) / d % 6 if v == r else (b - r) / d + 2 if v == g else (r - g) / d + 4
    return h * 60, s, v


def by_family(family, h, s, v):
    warm, cool, green = 12 <= h <= 58, 150 <= h <= 265, 62 <= h < 150
    if family == "vehicle":
        if v < .30 and s < .45:
            return S.RUBBER
        if cool and v > .55 and s < .36:
            return S.GLASS
        if h < 40 and .30 < v < .62 and s > .42:
            return S.WOOD if h > 24 else S.RUST
        if s < .16 and v < .72:
            return S.METAL
        return S.PAINT
    if family == "rusty":
        if h < 34 and s > .30 and v < .72:
            return S.RUST
        if warm and s > .42 and v >= .55:
            return S.WOOD
        return S.METAL if s < .25 or v < .3 else S.PAINT
    if family == "metal":
        if warm and s > .42:
            return S.WOOD if h > 25 and v > .5 else S.RUST
        return S.METAL if s < .4 else S.PAINT
    if family == "sheet":
        return S.WOOD if warm and s > .42 else S.SHEET
    if family == "concrete":
        return S.WOOD if warm and s > .46 else S.METAL if cool and s > .2 else S.CONCRETE
    if family == "earth":                                 # 坡上垫脚的：碎石夹土
        return S.RUBBLE
    if family == "stone":
        return S.WOOD if warm and s > .5 else S.PAINT if s > .5 else S.METAL if cool and s > .3 else S.ROCK
    if family == "brick":
        return S.WOOD if warm and s > .55 and v > .5 else S.BRICK
    if family == "tile":
        return S.WOOD if warm and s > .4 else S.ROOFTILE
    if family == "ceramic":
        return S.WOOD if h > 24 and warm and s > .5 and v > .5 else S.PAINT
    if family == "wicker":
        if warm and v > .62 and s > .3:
            return S.STRAW
        return S.WOOD if warm and s > .25 else S.LEAVES if green and s > .3 else S.METAL if v < .4 else S.FABRIC
    if family == "fabric":
        if warm and s > .5 and v < .8:
            return S.WOOD
        return S.METAL if s < .15 and v < .5 else S.FABRIC
    # 其余多是木活：棕黄 = 木头，灰 = 铁件，绿 = 叶子或漆
    if warm and s > .30:
        return S.STRAW if h > 36 and v > .82 and s > .35 else S.WOOD
    if s < .20:
        return S.METAL if v < .55 else S.CONCRETE
    if green:
        return S.LEAVES if s > .35 else S.PAINT
    return S.PAINT


def by_place(place, h, s, v):
    """不成件的几何。place = (semantic, 片区, 是否山林)。"""
    semantic, zone, wild = place
    warm, cool, green = 12 <= h <= 58, 150 <= h <= 265, 62 <= h < 150
    if semantic == "void":                                  # 副图墙顶与外侧：全黑、不反光
        return S.PLASTER
    if semantic == "grate":
        return S.METAL
    if semantic == "shelf":
        return S.WOOD if warm and s > .42 and v < .5 else S.METAL
    if wild:
        if green or 50 < h <= 62 and s > .35:
            return S.LEAVES
        if warm and s > .42 and v < .62:
            return S.BARK if v < .5 else S.WOOD
        if cool and s > .15:
            return S.METAL if v < .6 else S.PAINT
        return S.CONCRETE if s < .28 else S.DIRT
    if semantic in ("wall", "front", "upper"):
        if cool and .08 < s < .4 and v > .48:
            return S.GLASS
        if warm and s > .42:
            return S.BOARD
        if s < .30 and v > .74:
            return S.PLASTER
        if warm and v > .5:
            return S.BRICK if zone in ("S", "SE", "SW", "W", "E") else S.CONCRETE
        if v < .42:
            return S.METAL if s < .2 or cool else S.BOARD
        return S.CONCRETE if s < .3 else S.PAINT
    if semantic == "roof":
        if zone in ("S", "SE", "E") and s < .30 and v < .66:
            return S.ROOFTILE
        if warm and s > .42:
            return S.PLANKS if zone in ("SW", "S") else S.SHEET
        if cool and s > .1:
            return S.SHEET
        if s < .12 and v < .72 or v > .66:
            return S.SHEET
        return S.CONCRETE
    if semantic == "floor":
        if zone and warm and s > .25 and v < .46 or zone and v < .32 or zone and warm and .27 < s < .36 and .60 < v < .68:
            return S.PLANKS
        if cool and s > .12 and v < .66:
            return S.METAL
        if s < .12 and v > .56:
            return S.TILE
        if warm and s > .5:
            return S.PAINT if v > .75 else S.WOOD
        return S.CONCRETE
    if warm and s > .45:
        return S.WOOD
    if s < .16:
        return S.METAL if v < .56 else S.CONCRETE
    if cool:
        return S.METAL if s < .34 else S.PAINT
    return S.CONCRETE if s < .34 else S.PAINT


@functools.lru_cache(None)
def pick(rule, code):
    """rule：族名或场所三元组；code：每通道 5 位的 sRGB。"""
    c = tuple((code >> k & 31) / 31 for k in (10, 5, 0))
    return by_place(rule, *hsv(c)) if isinstance(rule, tuple) else by_family(rule, *hsv(c))


@functools.lru_cache(None)
def tone(rule, code):
    """按场所再乘一道颜色：奶白的气楼顶、雨棚顶是全图最像泡沫板的地方，压成旧镀锌板；青砖去一点蓝绿。"""
    h, s, v = hsv(tuple((code >> k & 31) / 31 for k in (10, 5, 0)))
    if isinstance(rule, tuple):
        if rule[0] == "shelf" and s > .35 and v > .6:       # 密集架的顶板：一大片橙色，换成落灰的钢板色
            return (.36, .66, 1.35)
        if rule[0] == "grate":                              # 格栅底下
            return (.035, .032, .028)
        if rule[0] == "roof" and v > .66 and s < .45:
            return (.44, .49, .55) if s > .16 else (.50, .53, .55)
        return (1, 1, 1)
    if rule == "brick" and 150 <= h <= 265:
        return (1.35, .95, .82)
    if rule == "earth":                                   # 原来跟着上面那件的颜色走，红的橙的都有，像塑料垫板；一律土石色
        low = [max(((code >> k & 31) / 31 + .055) / 1.055, 0) ** 2.4 for k in (10, 5, 0)]
        return tuple(t / max(x, .02) for t, x in zip((.205, .165, .120), low))
    return (1, 1, 1)


LMS = np.array([[.4122214708, .5363325363, .0514459929], [.2119034982, .6806995451, .1073969566], [.0883024619, .2817188376, .6299787005]])
LAB = np.array([[.2104542553, .7936177850, -.0040720468], [1.9779984951, -2.4285922050, .4505937099], [.0259040371, .7827717662, -.8086757660]])


def grade(rgb, keep=None):
    """线性色 → 线性色。黄橙一段降饱和略压暗，奶白压成旧灰白；红、蓝、绿的点缀基本不动。"""
    lab = np.cbrt(np.maximum(rgb, 0) @ LMS.T) @ LAB.T
    L, a, b = lab[:, 0], lab[:, 1], lab[:, 2]
    chroma = np.hypot(a, b)
    hue = np.degrees(np.arctan2(b, a)) % 360
    # 40°（橙）到 105°（黄）是全图最挤的一段
    warm = np.clip((hue - 28) / 18, 0, 1) * np.clip((118 - hue) / 16, 0, 1) * np.clip(chroma / .03, 0, 1)
    k = 1 - .36 * warm
    dark = 1 - .07 * warm * np.clip(chroma / .07, .5, 1) - .09 * np.clip((L - .80) / .12, 0, 1)
    # 灰粉色的土墙往黄土偏一点，官方暖阳下才不发粉
    turn = np.radians(9) * np.clip((hue - 20) / 15, 0, 1) * np.clip((62 - hue) / 12, 0, 1) * np.clip((.075 - chroma) / .03, 0, 1)
    a, b = a * np.cos(turn) - b * np.sin(turn), a * np.sin(turn) + b * np.cos(turn)
    if keep is not None:
        k, dark = 1 + (k - 1) * (1 - keep), 1 + (dark - 1) * (1 - keep)
    out = np.stack([L * dark, a * k, b * k], -1) @ np.linalg.inv(LAB).T
    return np.clip(out ** 3 @ np.linalg.inv(LMS).T, 0, 1)
