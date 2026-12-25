# -*- coding: utf-8 -*-
u"""天空岛搜刮箱的三种外观（owner 2026-09-30 方案 A；2026-12-24 起换成观感包小件架上重做的三件）。

钉住：
1. 搜刮点建好箱子、装完物资后换外观；交互、库存、鉴定仍是官方 InteractableLootbox（SkyIslandRewardCrate.Build）。
2. 三档各取小件架上的一件，名字与档次下标对得上，也都在进岛装配要核的清单里；造形脚本里三件俱在，
   尺寸上限最长边 ≤ 1.3 m、高 ≤ 1.2 m，kit.py 出小件时把它们一起出。
3. 换不成就返回 false、保留官方包，不抛；小件架是实例字段，不做静态缓存。
4. 只藏官方包的渲染器，不碰交互气泡；不加实体碰撞（落点只验过中心胶囊净空）；箱子搜空后不跟着消失。

反向检查在内存里恢复错误写法，确认每条都抓得住。
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))
from cs_source_util import clean_source  # noqa: E402

LOOK = ROOT / "SkyIsland/SkyIslandLootCrateLook.cs"
SCAV = ROOT / "SkyIsland/SkyIslandScavenging.cs"
PROPS = ROOT / "SkyIsland/SkyIslandPointProps.cs"
TIERS = ROOT / "SkyIsland/SkyIslandLootTables.cs"
SHAPE = ROOT / "tools/sky_island_surface/loot.py"
KIT = ROOT / "tools/sky_island_surface/kit.py"


def squash(text):
    return re.sub(r"\s+", "", text or "")


def check(src):
    errors = []
    look, scav, shape = src["look"], src["scav"], src["shape"]
    build = squash(scav.split("private void Build(Point point)", 1)[-1].split("private void OnStartLoot(", 1)[0])
    fill = build.find(squash("SkyIslandRewardCrate.FillScavenge(box, point.Anchor, raidSeed"))
    apply = build.find(squash("crateLook.Apply(box, point.Anchor.Tier, point.Anchor.Bearing);"))
    if fill < 0 or apply < fill:
        errors.append("搜刮点必须在装完物资之后换外观")
    if squash("crateLook = new SkyIslandLootCrateLook(sceneRoot.transform);") not in squash(scav):
        errors.append("外观由搜刮 owner 按地图根建一个实例")
    tiers = re.search(r"enum SkyIslandLootTier\s*\{(.*?)\}", src["tiers"], re.S)
    order = [name for name, _ in sorted(re.findall(r"(\w+)\s*=\s*(\d+)", tiers.group(1)), key=lambda r: int(r[1]))] if tiers else []
    names = re.search(r"static readonly string\[\] Looks = \{([^}]*)\}", look)
    names = re.findall(r'"([^"]+)"', names.group(1)) if names else []
    if not order or names != ["loot_" + name.lower() for name in order]:
        errors.append("三档外观的名字必须按档次下标排：%s 对 %s" % (names, order))
    pieces = re.search(r"static readonly string\[\] Pieces =\s*\{([^}]*)\}", src["props"])
    pieces = re.findall(r'"([^"]+)"', pieces.group(1)) if pieces else []
    models = re.search(r"^MODELS = dict\(([^)]*)\)", shape, re.M)
    models = re.findall(r"(\w+)=", models.group(1)) if models else []
    for name in names:
        if name not in pieces:
            errors.append("进岛装配没核这件：" + name)
        if name[5:] not in models:
            errors.append("造形脚本缺件：" + name)
    if "loot.main()" not in src["kit"]:
        errors.append("kit.py 出小件时必须把三种搜刮箱一起出（它会先清掉旧的 kit_* 网格）")
    if squash("kit.Take(Looks[(int)tier], box.transform,") not in squash(look):
        errors.append("外观必须按档次从小件架取")
    if re.search(r"static\s+(?:readonly\s+)?(?:Material|SkyIslandKit)\b", look):
        errors.append("场景里的材质和小件架不得做静态缓存：会话结束后引用失效")
    body = look[look.find("internal bool Apply("):look.find("private static Bounds BoundsOf(")]
    if "catch (Exception e)" not in body or "return false;" not in body.split("catch (Exception e)", 1)[-1]:
        errors.append("换不成时必须保留官方包、不抛")
    take, hide = squash(body).find("kit.Take("), squash(body).find("renderer.enabled=false")
    if take < 0 or hide < take:
        errors.append("先取到新样子再藏官方包，取不到时官方包要留着")
    if "GetComponentInParent<InteractMarker>() == null" not in look:
        errors.append("只藏官方包的渲染器，不能把交互气泡一起藏掉")
    if re.search(r"AddComponent<\w*Collider>", look):
        errors.append("外观不得加实体碰撞：搜刮点只按中心胶囊验过净空")
    if squash("if (box.hideIfEmpty == box.transform) box.hideIfEmpty = null;") not in squash(look):
        errors.append("箱子搜空后应留在原地")
    size = re.search(r"^LONG, TALL = ([\d.]+), ([\d.]+)", shape, re.M)
    if not size or float(size.group(1)) > 1.3 or float(size.group(2)) > 1.2:
        errors.append("箱子最长边 ≤ 1.3 m、高 ≤ 1.2 m")
    if "assert max(size[0], size[2]) <= LONG and size[1] <= TALL" not in shape:
        errors.append("造形脚本必须自检尺寸上限")
    return errors


def load():
    return {
        "look": clean_source(LOOK.read_text(encoding="utf-8-sig")),
        "scav": clean_source(SCAV.read_text(encoding="utf-8-sig")),
        "props": clean_source(PROPS.read_text(encoding="utf-8-sig")),
        "tiers": clean_source(TIERS.read_text(encoding="utf-8-sig")),
        "shape": SHAPE.read_text(encoding="utf-8"),
        "kit": KIT.read_text(encoding="utf-8"),
    }


def main():
    src = load()
    errors = check(src)
    probes = [
        ("scav", "crateLook.Apply(box, point.Anchor.Tier, point.Anchor.Bearing);", ""),
        ("look", "GetComponentInParent<InteractMarker>() == null", "true"),
        ("look", '"loot_supply", "loot_voyage"', '"loot_voyage", "loot_supply"'),
        ("look", "private readonly SkyIslandKit kit;", "private static readonly SkyIslandKit kit;"),
        ("look", "Bounds bounds = BoundsOf(look);", "Bounds bounds = BoundsOf(look); look.AddComponent<BoxCollider>();"),
        ("look", "if (box.hideIfEmpty == box.transform) box.hideIfEmpty = null;", ""),
        ("look", "                return false;\n", "                throw;\n"),
        ("props", '"loot_supply", ', ""),
        ("shape", "voyage=voyage, ", ""),
        ("shape", "LONG, TALL = 1.30, 1.20", "LONG, TALL = 1.90, 1.20"),
        ("kit", "loot.main()", "[]"),
    ]
    for key, old, new in probes:
        if src[key].count(old) != 1:
            errors.append("反向探针锚点不唯一：" + old)
            continue
        broken = dict(src)
        broken[key] = src[key].replace(old, new)
        if not check(broken):
            errors.append("反向探针没转红：" + old)
    if errors:
        for e in errors:
            print("FAIL " + e)
        return 1
    print("PASS SkyIslandLootCrateLookGuard: three crate looks from the surface kit, fallback, no collider, %d probes rejected" % len(probes))
    return 0


if __name__ == "__main__":
    sys.exit(main())
