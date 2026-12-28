"""用两张地图的真实地形核验风桥端点、收桥自救、货箱区水深和首采收集品。"""
from pathlib import Path
import json
import math
import os
import re
import struct
import sys

ROOT = Path(__file__).resolve().parents[1]
SRC = (ROOT / "Bestiary/StormSurge/StormEyeIslands.cs").read_text("utf-8-sig")
NUM = r"(-?[\d.]+)f"
GROUND = ROOT / "ArtSource/Tidegate/surface/ground"
SEA_GRID = GROUND / "fine.json"
SEA_HEIGHTS = GROUND / "fine_walk.bin"


def values(text, pattern):
    row = re.search(pattern, text)
    assert row, "无法从生产代码取得参数 " + pattern
    return tuple(map(float, row.groups()))


def xyz(key):
    return values(SRC, key + r" = new Vector3\(" + ", ".join([NUM] * 3) + r"\)")


def bridge():
    nav = json.loads((ROOT / "ArtSource/SkyIsland/collision_navigation.json").read_text("utf-8"))["navigation"]
    x, h, z = xyz("WindBridge")
    offset, run, rise = values(SRC, "LandingInset = " + NUM + ", RampRun = " + NUM + ", RampRise = " + NUM)
    z += offset
    # 隔离副本 bridge-ramp.cs.txt 按 X 每 4 m、Z 每 15 cm 从上往下打射线。记录每处栏杆顶的最北端，
    # 再为采样间隙及桥宽留出余量。旧碰撞底稿 col.npz 只有地面与 Tripo，不含木栏，不能仅用它验桥。
    north = {23: 28.35, 27: 28.20, 31: 28.20, 35: 28.05, 39: 27.90, 43: 27.90, 47: 27.90}
    def margin(entry, incline):
        return min(h + incline * min(1, (entry - (edge + .20)) / run) - 19.70 for edge in north.values())
    assert margin(z, rise) > .16 and 0 < rise / run < .45, "坡面碰到木栏或超过可步行坡度"
    assert margin(z, 0) < 0 and margin(z - offset, rise) < 0, "水平桥与旧桥头两个反例必须碰栏"
    faces = [[nav["vertices"][i] for i in tri] for tri, region in zip(nav["triangles"], nav["triangleRegions"]) if region == "E"]

    def grounded(px, pz):
        for abc in faces:
            signs = [(b[0] - a[0]) * (pz - a[2]) - (b[2] - a[2]) * (px - a[0]) for a, b in zip(abc, abc[1:] + abc[:1])]
            if (min(signs) >= -1e-5 or max(signs) <= 1e-5) and all(abs(v[1] - h) < .12 for v in abc):
                return True
        return False

    distance, = values(SRC, r"hub = mouth \+ Vector3.back \* " + NUM)
    radius, notch = values(SRC, r"rim\[i\] = side \* \(" + NUM + r" \+ " + NUM)
    center, width, thickness, length = values(SRC, r'Plate\("WindDeck", mouth \+ Vector3.back \* ' + NUM + r" \+ Vector3.up \* RampRise, new Vector3\(" + ", ".join([NUM] * 3))
    assert 0 < center - length * .5 <= run and center + length * .5 > distance - (radius - notch) + .5, "桥与坡或云台没有足够重叠"
    assert "mouth + Vector3.back * 23f + Vector3.up * RampRise" in SRC
    assert "RampDelta.magnitude + .12f" in SRC and "BridgeBlocked(q)" in SRC
    assert width >= 2 and thickness > .05
    rescue_x, rescue_z = values(SRC, r"Abs\(p.x - start.x\) < " + NUM + r".*?p.z >= start.z - " + NUM)
    assert rescue_x > radius + notch and rescue_z > distance + radius + notch, "收桥自救范围小于平台"
    count = 0
    for offset in re.search(r"foreach \(float dx in new\[\] \{([^}]+)\}", SRC).group(1).split(","):
        base = x + float(offset.strip().rstrip("f"))
        assert base in north, "新桥头需复量木栏"
        assert all(grounded(base + delta, z) for delta in (-.55, 0, .55)), ("无登桥口", base, z)
        assert not any(grounded(base + dx, z - distance + dz) for dx in range(-5, 6) for dz in range(-5, 6)), "云台覆盖鸣风栈道"
        count += 1
    assert count > 0
    return count


def sea_parameters():
    tide = (ROOT / "Tidegate/TidegateTide.cs").read_text("utf-8-sig")
    natural = (ROOT / "Tidegate/TidegateTideRules.cs").read_text("utf-8-sig")
    low, high = values(natural, "LowLevel = " + NUM + ", HighLevel = " + NUM)
    dry, = values(tide, r"Lerp\(astronomical, " + NUM)
    assert dry + .10 < low - .50 < high, "极低潮货箱滩面的水位区间不存在"
    xs = values(SRC, r"float x = \(i == 0 \? " + NUM + " : " + NUM)
    zs = values(SRC, r"k < 4 \? " + NUM + " : " + NUM)
    return xyz("Shipwreck"), low, high, dry, xs, zs


def sea(grid, raw, parameters):
    assert len(raw) == grid["cols"] * grid["rows"] * 4

    def ground(x, z):
        i = math.floor((x - grid["x0"]) * grid["cellsPerMetre"])
        j = math.floor((-z - grid["z0"]) * grid["cellsPerMetre"])
        assert 0 <= i < grid["cols"] and 0 <= j < grid["rows"]
        return struct.unpack_from("<f", raw, 4 * (j * grid["cols"] + i))[0]

    (x, y, z), low, high, dry, xs, zs = parameters
    assert abs(ground(x, z) - y) < .10, "风眼锚点偏离沉船"
    assert ground(0, -17) > high + .15, "回水时码头落脚点被淹"
    out = []
    for xx in xs:
        candidates = [ground(xx, zz) for zz in zs]
        assert any(dry + .10 < depth < low - .50 for depth in candidates), ("货箱点不在极低潮专属滩面", xx, candidates)
        out.append([round(d, 2) for d in candidates])
    return out


def finds():
    catalog = (ROOT / "Integration/Collectibles/CollectibleCatalog.cs").read_text("utf-8-sig")
    a, b = re.search(r"prior == 0\) BestiaryDrops.DropStack\(island != null \? (\d+) : (\d+), 1,", SRC).groups()
    for i, area in ((a, "SkyIsland"), (b, "Tidegate")):
        assert re.search(r'new CollectibleDefinition\(' + i + r', "\w+", CollectibleSeries\.' + area + ',', catalog), (i, area)
    assert "island.LeaveWindBridge(shore, OnShelf(p, shore))" in SRC and "Rescue();" in SRC
    session = (ROOT / "Tidegate/TidegateSession.cs").read_text("utf-8-sig")
    assert "town.ReturnFromStorm(shore)" in SRC and "town.Tide.StormEbb = 0f;" in SRC
    assert re.search(r"safePosition = shore [^;]+;\s*Rescue\(\);", session)
    return a, b


def main():
    approaches = bridge()
    parameters = sea_parameters()
    local_finds = finds()
    grid = None
    if SEA_GRID.exists():
        grid = json.loads(SEA_GRID.read_text("utf-8"))
        assert isinstance(grid, dict) and grid["cols"] > 0 and grid["rows"] > 0 and grid["cellsPerMetre"] > 0, "潮闸镇地形格网无效"
    missing = [path.relative_to(ROOT).as_posix() for path in (SEA_GRID, SEA_HEIGHTS) if not path.exists()]
    if missing:
        source_only = os.environ.get("BOSSRUSH_GUARD_SOURCE_ONLY") == "1"
        status = "PARTIAL" if source_only else "FAIL"
        print(f"StormEyeIslandsPropertyTest: {status} 缺 {', '.join(missing)}。已检查 {approaches} 个桥头、潮位区间与首采藏品 {local_finds}")
        return 2 if source_only else 1
    wreck = sea(grid, SEA_HEIGHTS.read_bytes(), parameters)
    print("StormEyeIslandsPropertyTest: PASS", approaches, "approaches, wreck", wreck, "local finds", local_finds)
    return 0


if __name__ == "__main__":
    sys.exit(main())
