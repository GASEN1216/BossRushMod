"""每座岛的地面配方 out/themes.json（打包脚本照着建材质）和撤旧规则 RETIRED（leftover.py 清点过岛体包以后写成 out/retired.txt 随包走）。

颜色是乘在手绘贴图上的倍数（线性）。
"""
import json
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

# 草 A、草 B、土、石、崖；path = 石板从路边往里多少米开始、铺多满、边缘多碎、林下落叶；ring = 圈宽、石长、星角数、星长；blade = 草矮、草高、枯草、密
ISLAND = {
    "A": dict(a=(1.10, 1.08, .95), b=(1.55, 1.32, .85), dirt=(1.02, 1.0, .96), stone=(0.75, 0.74, 0.70), cliff=(1.05, 1.0, .94), path=(.95, .95, .75, .6), blade=(.13, .32, .10, 1)),
    "B": dict(a=(.95, 1.02, 1.0), b=(1.35, 1.22, .90), dirt=(.98, .96, .94), stone=(0.74, 0.73, 0.70), cliff=(1.0, .98, .96), path=(.45, 1.0, .55, .5), ring=(1.15, 1.05, 8, 3.0), blade=(.12, .30, .06, 1)),
    "C": dict(a=(1.20, 1.12, .80), b=(1.58, 1.36, .80), dirt=(1.02, .94, .86), stone=(0.74, 0.72, 0.67), cliff=(1.10, 1.0, .88), path=(2.1, .55, .9, .7), blade=(.14, .36, .20, 1)),
    "D": dict(a=(.68, .88, .95), b=(1.0, 1.08, .90), dirt=(.70, .66, .62), stone=(0.59, 0.62, 0.59), cliff=(.82, .86, .86), path=(1.9, .50, 1.0, 1.0), ring=(1.35, 1.25, 0, 0), blade=(.14, .38, .05, 1)),
    "E": dict(a=(1.15, 1.08, .95), b=(1.52, 1.35, .95), dirt=(1.06, 1.02, .98), stone=(0.75, 0.75, 0.74), cliff=(1.02, 1.02, 1.0), path=(1.1, .75, .9, .4), ring=(1.25, 1.15, 4, 7.2), blade=(.16, .42, .26, 1)),
    "F": dict(a=(.82, .98, 1.05), b=(1.15, 1.15, 1.0), dirt=(.90, .90, .92), stone=(0.70, 0.72, 0.74), cliff=(.92, .95, .98), path=(.40, 1.0, .45, .8), blade=(.10, .26, .03, 1)),
    "G": dict(a=(.98, .98, .92), b=(1.42, 1.20, .85), dirt=(.92, .86, .80), stone=(0.73, 0.70, 0.65), cliff=(.98, .92, .88), path=(.85, .90, .70, .6), ring=(1.10, 1.00, 5, 4.4), blade=(.13, .33, .16, 1)),
    "H": dict(a=(1.0, 1.04, 1.0), b=(1.42, 1.28, .95), dirt=(1.02, .99, .95), stone=(0.78, 0.75, 0.70), cliff=(1.05, 1.0, .95), path=(.30, 1.0, .40, .4), ring=(1.45, 1.30, 8, 11.5), blade=(.12, .30, .08, 1)),
    "S1": dict(a=(1.08, 1.10, .85), b=(1.34, 1.30, .84), dirt=(.80, .74, .66), stone=(0.68, 0.68, 0.64), cliff=(1.0, .96, .88), path=(1.6, .50, 1.0, .9), blade=(.16, .40, .08, 1)),
    "S2": dict(a=(1.0, 1.02, .95), b=(1.42, 1.25, .90), dirt=(.96, .92, .88), stone=(0.74, 0.72, 0.68), cliff=(1.0, .96, .92), path=(.85, .85, .80, .7), blade=(.13, .32, .10, 1)),
    "S3": dict(a=(.72, .88, 1.0), b=(1.0, 1.05, .95), dirt=(.74, .72, .72), stone=(0.62, 0.65, 0.67), cliff=(.80, .84, .88), path=(1.7, .50, 1.0, 1.0), blade=(.14, .36, .05, 1)),
    "S4": dict(a=(1.0, 1.0, 1.0), b=(1.48, 1.25, 1.0), dirt=(.94, .90, .88), stone=(0.73, 0.71, 0.70), cliff=(.96, .93, .92), path=(.90, .90, .80, .6), ring=(1.15, 1.05, 6, 4.2), blade=(.14, .36, .22, 1)),
}


# 进岛时拆掉的旧件：岛体包里原来看得见的八百五十件一件不留，碰撞体都在别的物件上，不受影响。
# 旧场景按材质合并，一张网格里混着好几样东西；每一样有没有新件顶上，由 leftover.py 逐零件核。
I = "(A|B|C|D|E|F|G|H|S[1-4])"
BRIDGE = "(AB|BC|BF|CD|CS1|DE|DS2|EH|FG|FS3|GE|GS4|K[1-3])"
MIXED = ("Leaf", "LeafLight", "LeafGold", "Fern", "Forest", "Blossom", "Lavender", "LilyWhite", "Flower", "Coral", "Glow", "StarGlow", "PearlGlow", "Pebble", "RockDeep", "Ivory", "BrassLight")
RESTOCKED = ("CrateBarrel", "CoverCrates", "CoverStone", "Planter", "FarmCart", "MarketStall", "BannerPole", "StreetLamp", "BrassLampPost",
             "RuneStone", "RuinedColumn", "StonePlatform", "MemorialStele", "DuckStatue", "Astrolabe", "WindBeacon", "Pergola", "ChimeRack",
             "WindPillar", "CaveRock", "HomecomingBell", "BellArch", "GlowCrystal", "CrystalCluster", "PavilionPillar", "MushroomCluster")
HOUSES = ("CottageSmall", "CottageLarge", "CottageDormer", "VillageHouse[ABC]", "TeaHouse", "DockHouse", "Barn", "FarmBarn", "PostHouse", "WorkshopShed", "WorkshopDome",
          "LookoutTower", "Temple", "PavilionHall", "CherryPavilion", "ShrinePavilion")
RETIRED = [
    "^VIS_Ground_%s$" % I,
    "^VIS_%s_(Paving|GroundDetail|Flora|Cliff)_" % I,
    "^VIS_%s_Life_Flora_" % I,
    "^VIS_%s_(Geology|Buttress\\w*_Geology)$" % I,
    "^VIS_%s_(%s)$" % (I, "|".join(MIXED)),
    "^VIS_%s_RockLight$" % I,
    # 悬根林四棵巨树的根堆、缠根石、横拱：rootwork.py、plants.py 重做
    "^VIS_D_TripoGreatTree$",
    "^VIS_%s_TripoRootRock$" % I,
    "^VIS_(C|F|S1)_Water$",
    "^VIS_Cloud(Bank|Sea)_",
    "^VIS_%s_(Life_)?Wood(Dark|Light)?$" % I,
    "^VIS_Ground_%s$" % BRIDGE,
    "^VIS_Bridge_%s_(GroundDetail_)?Wood(Dark|Light)?$" % BRIDGE,
    "^VIS_[A-H]_Waterfall_",
    # 石作（masonry.py）：桥墩、墩脚、中继平台的石盘、码头门柱、钟庭立柱与塔基、镜池石座
    "^VIS_Bridge_%s_(Limestone|Rock)$" % BRIDGE,
    "^VIS_Bridge_%s_GroundDetail_(Limestone|Chalk)$" % BRIDGE,
    "^VIS_(A|H)_Limestone$",
    # 码头的飞艇（airship.py）、门头横梁与风铃架长梁（carpentry.py）
    "^VIS_A_(Cloth|Teal)$",
    # 二十八件生活摆件（life.py）：漆件、铜件、菜土整张都是它们的
    "^VIS_%s_(PaintTeal|PaintTealLight|PaintTealDeep|Copper|Soil|Brass|Chalk)$" % I,
    # 磨坊（bodies.py；木槽、小水轮在 waterwheel.py、millwheel.py）
    "^VIS_C_TripoMill$",
    # 路口的横幅（airship.py 的 banner）
    "^VIS_B_Life_Cloth$",
    # 摊位上冒充瓜果的彩球（produce.py）
    "^VIS_B_Life_(BrassLight|Coral|LeafLight)$",
    # 生成器拼的方盒小件：石凳、石灯笼的盖、收信亭、彩旗、店招、故事墙的石座（oddments.py）。VIS_F_Teal 里还有两座亭室的旧屋面，新瓦已经全盖住
    "^VIS_(B|F)_(Limestone|Teal)$",
    "^VIS_S2_Teal$",
    "^VIS_Bridge_%s_(Brass|Glow)$" % BRIDGE,
    # 钉死在钟庭北面高空的七只鸟：镜头朝下看不见，只在草地上留一排不动的影子（gulls.py 换成会飞的白鸥）
    "^VIS_Distant_Birds_Ivory$",
    "^VIS_B_Life_(Brass|Ivory)$",
    # 硬压过面数的二十六种小件，连同两种街灯的灯玻璃（restock.py）
    "^VIS_%s_(Life_|ArenaCover\\d\\d_)?Tripo(%s)(Glass)?$" % (I, "|".join(RESTOCKED)),
    # 十八种房子的旧屋身（bodies.py、dome.py 照原位逐块重做；瓦在 roofs.py，正脸在 facade.py）
    "^VIS_%s_Tripo(%s)$" % (I, "|".join(HOUSES)),
    # 十二座远处小岛：离岛中心四百米往外，镜头最远只画三百米，从来没画出来过，白占剔除
    "^VIS_Distant_\\d+_TripoDistantIslet[ABC]$",
]
# 路口故事墙的画（oddments.py：照原比例镶在正中）
RETIRED.append("^VIS_B_Mural$")
# 还在画的旧网格，逐件写明为什么留（leftover.py 和守卫照着核：清单外多出一件就不许打包）。2026-12-25 起一件不剩
KEPT_OLD = {}
# 混材质网格里，哪几样已经有新件：三角数、至少多大（米）
CARVED = {("B", "Life_BrassLight"): ((48, 0), (80, 0)), ("B", "Life_Coral"): ((48, 0), (80, 0)), ("B", "Life_LeafLight"): (48, 0),
          ("B", "Chalk"): (60, 0), ("F", "Chalk"): ((28, 0), (60, 0)), ("A", "Brass"): (560, 0), ("E", "Brass"): (28, 12),
          ("F", "Brass"): (560, 0)}                             # 亭室屋顶里头的铜圈：外面看不见，进亭收起屋顶时却会浮在头顶
# 头顶上的大钟、拱、星环、风铃（chimes.py）：岛、材质 → 多高以上、多高以下的全是它们
CHIMED = {("H", "Limestone"): (24, 101), ("H", "Chalk"): (24, 101), ("H", "Brass"): (38, 101), ("H", "BrassLight"): (37, 101), ("H", "Ivory"): (49, 101), ("H", "StarGlow"): (55, 101),
          ("E", "Brass"): (20.7, 23.5), ("E", "BrassLight"): (20.7, 23.5)}
# 悬根林树拱上方一圈十六颗悬空的光珠：离镜头只有几米，走近就整个淡掉，没人看得见，不再重做
DROPPED = {("D", "PearlGlow"): 48}
KEPT = ("Brass", "Chalk")


def capped(tris, size):
    """护栏柱头上的八角铜帽，岛边和桥上一共一千四百多个：oddments.py 重做。"""
    return (tris == 28) & (np.abs(size[:, 0] - .48) < .04) & (np.abs(size[:, 1] - .16) < .04)


def hooped(tris, size):
    """祈愿灯、栈桥角灯身上的铜箍，跟着灯一起重做。"""
    return (tris == 96) & (size[:, 1] < .12) & (size[:, 0] < 1.5)


def carved(sid, kind, tris, span):
    """这几件有没有新的替上了：旧网格里哪些件不再留。"""
    rows = CARVED[sid, kind]
    return np.any([(tris == count) & (span > least) for count, least in (rows if isinstance(rows[0], tuple) else (rows,))], 0)
# 自带硬灌木、爬藤的模型：叶片大小（米）、色带
LEAFY = {"CottageDormer": (.36, "shrub"), "CottageLarge": (.38, "shrub"), "CottageSmall": (.32, "shrub"), "VillageHouseC": (.34, "shrub"), "TeaHouse": (.36, "ivy"),
         "FarmBarn": (.36, "shrub"), "PostHouse": (.36, "ivy"), "WorkshopDome": (.40, "ivy"), "WorkshopShed": (.36, "shrub"), "CherryPavilion": (.24, "shrub"),
         "ShrinePavilion": (.24, "ivy"), "PavilionHall": (.30, "shrub"), "LookoutTower": (.28, "ivy"), "DockHouse": (.32, "ivy"),
         "Mill": (.32, "ivy"), "Barn": (.34, "shrub"), "Temple": (.34, "shrub")}


def plaza(sid):
    if "ring" not in ISLAND[sid]:
        return (0, 0, 0, 0)
    m = geo.load("VIS_%s_GroundDetail_Limestone" % sid)
    low, high = m["v"].min(0), m["v"].max(0)
    return (float(low[0] + high[0]) / 2, float(low[2] + high[2]) / 2, float(high[0] - low[0] + high[2] - low[2]) / 4, 1)


def main():
    rows = []
    for sid, t in ISLAND.items():
        f = geo.Frame(sid)
        rows.append(dict(id=sid, rect=[f.x, f.z, 1 / f.span, f.ground], grassA=list(t["a"]), grassB=list(t["b"]), dirt=list(t["dirt"]), stone=list(t["stone"]), cliff=list(t["cliff"]),
                         path=list(t["path"]), plaza=list(plaza(sid)), ring=list(t.get("ring", (1, 1, 0, 0))), blade=list(t["blade"])))
    (geo.OUT / "themes.json").write_text(json.dumps({"islands": rows}, indent=1), encoding="utf8")
    print([(r["id"], np.round(r["plaza"], 1).tolist()) for r in rows if r["plaza"][3]], len(RETIRED), "rules")


if __name__ == "__main__":
    main()
