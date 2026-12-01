#!/usr/bin/env python3
"""百兽志三张 Mod 图的固定出没点与巢穴点离线验收（计划 6.7，2026-12-01 P7）。

坐标都是离线写死在 Assets/Data/Bestiary.json 里的（不许运行时查找），这里用各图发布导航独立复算「落在玩家走得到的地面上」：
导航包含与高度由重心坐标复算，连通由三角形共边 BFS 从玩家出生点算起，不调用选点脚本。运行时同一个点还要过
SpawnPositionHelper.TryResolveReachableFrom（吸附 1.5 m）与 FieldAdventureRoute.IsWalkable，这里管的是数据别写到空处、墙角或孤岛上。

天空岛（导航与布局在公开仓库里，每次都跑）：
- 每处出没点落在本岛（triangleRegions）的导航面上、从出生点连得过去，导航高度与写的 y 相差 ≤ 0.5 m；
- 单点判据照搬巡守站位（SkyIslandPatrolPlacementPropertyTest.point_failures，不另写一份）：离出生点 14 m、居民 35 m（码头 45 m，
  剧情写盘要附近无敌）、交互点 4 m，离岛缘 12 / 10 m、离路网地标 ≤ 20 m、离导航边界 ≥ 2 m；
- 同岛两处出没点相距 ≥ 30 m，离巢穴中心 ≥ 30 m（环带刷的不往巢穴里堆）；
- 每座从出生点走得到的岛至少一处出没点（计划 6.7）；
- 巢穴中心同样落在连得过去的导航面上，过除「离路网 ≤ 20 m」以外的单点判据（巢穴就该在路外，地图上有图钉），
  半径 12 m 内 ≥ 85% 是连得过去的导航面（巢穴主拴在 18 m 内追人，不能一半悬在空处）。
潮闸镇、末班编组站（导航与布局在 local-only 的 ArtSource 下，缺了这一段记 SKIP，不记 PASS；--art-root 指到有证据的 ArtSource）：
- 潮闸镇按满潮判可走（导航 floodRule：水位 − minY[t] > maxDepth 不可走；外海用 highTide、泻湖用 lagoonFull），巢穴在满潮也连得过去，
  半径 12 m 内 ≥ 80% 可走，离出生点 ≥ 60 m、离撤离点 ≥ 25 m；
- 末班编组站去掉列车占线的三角形（train 掩码非 0）再算连通，巢穴离列车占线 ≥ 8 m，半径 12 m 内 ≥ 60% 可走，离出生点 ≥ 45 m、离撤离点 ≥ 20 m。
反向自检（只改 deepcopy 的数据）：出没点挪到空处、标错岛、贴到居民跟前、拿掉一座岛的全部出没点、巢穴挪到空处，判据都必须转红。
证明不了：Unity 里 A* 图与这份导航一致、实机刷出来站得住——留给全自动验收 M_BESTIARY_71–79 与实机。
"""
import argparse
import copy
import json
import math
import sys
from collections import defaultdict, deque
from pathlib import Path

sys.dont_write_bytecode = True
ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
from SkyIslandPatrolPlacementPropertyTest import context as patrol_context, horizontal, point_failures

DATA = ROOT / "Assets/Data/Bestiary.json"
SKY_NAV = ROOT / "ArtSource/SkyIsland/collision_navigation.json"
SKY_LAYOUT = ROOT / "ArtSource/SkyIsland/layout.json"
HEIGHT_TOLERANCE = 0.5   # 写的 y 与导航高度之差；运行时吸附半径 1.5 m，留足余量
HAUNT_SPACING = 30.0     # 同岛两处出没点的水平间距下限
LAIR_GAP = 30.0          # 出没点离巢穴中心的下限
COVER_RADIUS = 12.0      # 巢穴周围取样半径
COVER_MIN = {"SkyIsland": 0.85, "Tidegate": 0.8, "LastShift": 0.6}
LAIR_SPAWN_GAP = {"Tidegate": 60.0, "LastShift": 45.0}
LAIR_EXIT_GAP = {"Tidegate": 25.0, "LastShift": 20.0}
TRAIN_GAP = 8.0


def load(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


class Nav:
    """导航三角形的包含 / 高度 / 连通复算；walk 为 False 的三角形既不能站也不导通。"""

    def __init__(self, vertices, triangles, walk=None):
        self.v = vertices
        self.t = triangles
        self.walk = walk if walk is not None else [True] * len(triangles)
        self.grid = defaultdict(list)
        for i, tri in enumerate(triangles):
            xs = [vertices[k][0] for k in tri]
            zs = [vertices[k][2] for k in tri]
            for gx in range(math.floor(min(xs) / 4), math.floor(max(xs) / 4) + 1):
                for gz in range(math.floor(min(zs) / 4), math.floor(max(zs) / 4) + 1):
                    self.grid[(gx, gz)].append(i)
        edges = defaultdict(list)
        for i, tri in enumerate(triangles):
            if self.walk[i]:
                for a, b in ((tri[0], tri[1]), (tri[1], tri[2]), (tri[2], tri[0])):
                    edges[(min(a, b), max(a, b))].append(i)
        self.adj = defaultdict(list)
        for uses in edges.values():
            if len(uses) == 2:
                self.adj[uses[0]].append(uses[1])
                self.adj[uses[1]].append(uses[0])

    def locate(self, x, z):
        """(三角形下标, 导航高度)；不在可走导航面上返回 (None, None)。"""
        for i in self.grid.get((math.floor(x / 4), math.floor(z / 4)), ()):
            if not self.walk[i]:
                continue
            a, b, c = (self.v[k] for k in self.t[i])
            d = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
            if abs(d) < 1e-12:
                continue
            u = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / d
            v = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / d
            w = 1 - u - v
            if min(u, v, w) >= -1e-6:
                return i, u * a[1] + v * b[1] + w * c[1]
        return None, None

    def reach(self, x, z):
        start, _ = self.locate(x, z)
        if start is None:
            return set()
        seen = {start}
        queue = deque(seen)
        while queue:
            for n in self.adj[queue.popleft()]:
                if n not in seen:
                    seen.add(n)
                    queue.append(n)
        return seen

    def coverage(self, x, z, radius, reach):
        hit = total = 0
        for i in range(-6, 7):
            for j in range(-6, 7):
                dx, dz = i * radius / 6, j * radius / 6
                if dx * dx + dz * dz > radius * radius:
                    continue
                total += 1
                t, _ = self.locate(x + dx, z + dz)
                hit += t is not None and t in reach
        return hit / total


def on_reachable(nav, reach, p, label, errors):
    """p = (x, y, z)；落在连得过去的导航面上、高度对得上。返回三角形下标或 None。"""
    t, y = nav.locate(p[0], p[2])
    if t is None:
        errors.append("%s 不在可走导航面上（%.2f, %.2f）" % (label, p[0], p[2]))
        return None
    if t not in reach:
        errors.append("%s 所在导航面从出生点连不过去" % label)
    if abs(y - p[1]) > HEIGHT_TOLERANCE:
        errors.append("%s 写的 y=%.2f 与导航高度 %.2f 相差超过 %.1f m" % (label, p[1], y, HEIGHT_TOLERANCE))
    return t


def biome(data, bid):
    return next(b for b in data["biomes"] if b["id"] == bid)


def lair_point(b):
    lair = b["lairs"][0]
    return lair["id"], (lair["x"], lair["y"], lair["z"])


# ---------------- 天空岛 ----------------

def sky_evidence():
    navigation = load(SKY_NAV)["navigation"]
    layout = load(SKY_LAYOUT)
    nav = Nav(navigation["vertices"], navigation["triangles"])
    spawn = next(m for m in layout["markers"] if m["id"] == "PlayerSpawn")["position"]
    reach = nav.reach(spawn[0], spawn[2])
    regions = navigation["triangleRegions"]
    # 导航区域里还有桥（AB、K1 这类），「岛」只认布局 islands 里的那 12 座。
    named = {island["id"] for island in layout["islands"]}
    islands = sorted({regions[t] for t in reach} & named)
    return {"nav": nav, "reach": reach, "regions": regions, "islands": islands, "patrol": patrol_context()}


def check_sky(data, ev):
    errors = []
    sky = biome(data, "SkyIsland")
    nav, reach, regions, ctx = ev["nav"], ev["reach"], ev["regions"], ev["patrol"]
    lair_id, lair = lair_point(sky)
    seen = defaultdict(list)
    for h in sky.get("haunts", []):
        p, label = (h["x"], h["y"], h["z"]), "天空岛出没点 " + h["id"]
        t = on_reachable(nav, reach, p, label, errors)
        if t is not None and regions[t] != h["island"]:
            errors.append("%s 标的岛是 %s，导航面属于 %s" % (label, h["island"], regions[t]))
        failures = point_failures(p, h["island"], ctx)
        if failures:
            errors.append("%s 没过巡守站位的单点判据：%s" % (label, ", ".join(failures)))
        if horizontal(p, lair) < LAIR_GAP:
            errors.append("%s 离巢穴 %s 不到 %d m" % (label, lair_id, LAIR_GAP))
        for other in seen[h["island"]]:
            if horizontal(p, other[1]) < HAUNT_SPACING:
                errors.append("%s 与同岛的 %s 相距不到 %d m" % (label, other[0], HAUNT_SPACING))
        seen[h["island"]].append((h["id"], p))
    for island in ev["islands"]:
        if not seen.get(island):
            errors.append("天空岛 %s 岛走得到却没有出没点（计划 6.7：每座走得到的岛至少一处）" % island)
    label = "天空岛巢穴 " + lair_id
    t = on_reachable(nav, reach, lair, label, errors)
    if t is not None:
        failures = [f for f in point_failures(lair, regions[t], ctx) if f != "traffic_reach"]
        if failures:
            errors.append("%s 没过单点判据：%s" % (label, ", ".join(failures)))
        cover = nav.coverage(lair[0], lair[2], COVER_RADIUS, reach)
        if cover < COVER_MIN["SkyIsland"]:
            errors.append("%s 半径 %d m 内只有 %.0f%% 走得到（至少 %.0f%%）" % (label, COVER_RADIUS, cover * 100, COVER_MIN["SkyIsland"] * 100))
    return errors


def sky_probes(data, ev):
    """反向自检：每个探针都必须让 check_sky 转红，而且红在预期那一条上。"""
    missed = []

    def expect(name, mutate, needle):
        d = copy.deepcopy(data)
        mutate(biome(d, "SkyIsland"))
        if not any(needle in e for e in check_sky(d, ev)):
            missed.append(name)

    def off_nav(b):
        b["haunts"][0]["x"] += 2000

    def wrong_island(b):
        b["haunts"][0]["island"] = "S4" if b["haunts"][0]["island"] != "S4" else "A"

    def resident(b):
        h, spot = b["haunts"][0], ev["patrol"][1]["POI_A"]
        h["x"], h["y"], h["z"] = spot[0] + 3, spot[1], spot[2]

    def drop_island(b):
        b["haunts"] = [h for h in b["haunts"] if h["island"] != "S4"]

    def lair_void(b):
        b["lairs"][0]["x"] += 2000

    expect("出没点挪到空处", off_nav, "不在可走导航面上")
    expect("出没点标错岛", wrong_island, "导航面属于")
    expect("出没点贴到码头居民跟前", resident, "单点判据")
    expect("拿掉 S4 的出没点", drop_island, "S4 岛走得到却没有出没点")
    expect("巢穴挪到空处", lair_void, "天空岛巢穴 si_lair_rootwood 不在可走导航面上")
    return missed


# ---------------- 潮闸镇 / 末班编组站（local-only 证据） ----------------

def tidegate_evidence(art):
    nv = load(art / "Tidegate/navigation.json")
    layout = load(art / "Tidegate/export/tidegate_layout.json")
    p = nv["params"]
    walk = [(p["highTide"] if nv["water"][t] == 0 else p["lagoonFull"]) - nv["minY"][t] <= p["maxDepth"]
            for t in range(len(nv["triangles"]))]
    nav = Nav(nv["vertices"], nv["triangles"], walk)
    spawn = (layout["spawn"]["x"], -layout["spawn"]["z"])  # 布局是 three.js 坐标，Unity = (x, y, -z)
    exits = [(e["position"][0], -e["position"][2]) for e in layout["exits"]]
    return {"nav": nav, "reach": nav.reach(*spawn), "spawn": spawn, "exits": exits, "blocked": []}


def lastshift_evidence(art):
    nv = load(art / "LastShiftYard/navigation.json")
    layout = load(art / "LastShiftYard/export/lastshift_layout.json")
    nav = Nav(nv["vertices"], nv["triangles"], [m == 0 for m in nv["train"]])
    sp = layout["spawn"]["position"]
    spawn = (sp[0], -sp[2])
    exits = [(e["position"][0], -e["position"][2]) for e in layout["exits"]]
    blocked = []
    for i, m in enumerate(nv["train"]):
        if m != 0:
            a, b, c = (nv["vertices"][k] for k in nv["triangles"][i])
            blocked.append(((a[0] + b[0] + c[0]) / 3, (a[2] + b[2] + c[2]) / 3))
    return {"nav": nav, "reach": nav.reach(*spawn), "spawn": spawn, "exits": exits, "blocked": blocked}


def check_lair(data, bid, ev):
    errors = []
    lair_id, p = lair_point(biome(data, bid))
    label = "%s巢穴 %s" % ({"Tidegate": "潮闸镇", "LastShift": "末班编组站"}[bid], lair_id)
    if not ev["reach"]:
        return [label + "：出生点不在可走导航面上，证据不对"]
    if on_reachable(ev["nav"], ev["reach"], p, label, errors) is None:
        return errors
    cover = ev["nav"].coverage(p[0], p[2], COVER_RADIUS, ev["reach"])
    if cover < COVER_MIN[bid]:
        errors.append("%s 半径 %d m 内只有 %.0f%% 走得到（至少 %.0f%%）" % (label, COVER_RADIUS, cover * 100, COVER_MIN[bid] * 100))
    if math.hypot(p[0] - ev["spawn"][0], p[2] - ev["spawn"][1]) < LAIR_SPAWN_GAP[bid]:
        errors.append("%s 离出生点不到 %d m" % (label, LAIR_SPAWN_GAP[bid]))
    if any(math.hypot(p[0] - e[0], p[2] - e[1]) < LAIR_EXIT_GAP[bid] for e in ev["exits"]):
        errors.append("%s 离撤离点不到 %d m" % (label, LAIR_EXIT_GAP[bid]))
    if any(math.hypot(p[0] - c[0], p[2] - c[1]) < TRAIN_GAP for c in ev["blocked"]):
        errors.append("%s 离列车占线不到 %d m" % (label, TRAIN_GAP))
    return errors


def lair_probe(data, bid, ev):
    d = copy.deepcopy(data)
    biome(d, bid)["lairs"][0]["x"] += 2000
    return any("不在可走导航面上" in e for e in check_lair(d, bid, ev))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--art-root", type=Path, default=ROOT / "ArtSource",
                        help="潮闸镇 / 末班编组站的 local-only 证据所在的 ArtSource（默认本仓库）")
    args = parser.parse_args()
    data = load(DATA)
    errors, lines = [], []

    ev = sky_evidence()
    errors += check_sky(data, ev)
    missed = sky_probes(data, ev)
    lines.append("天空岛 %d 处出没点、%d 座走得到的岛" % (len(biome(data, "SkyIsland").get("haunts", [])), len(ev["islands"])))

    local = {
        "Tidegate": (("Tidegate/navigation.json", "Tidegate/export/tidegate_layout.json"), tidegate_evidence),
        "LastShift": (("LastShiftYard/navigation.json", "LastShiftYard/export/lastshift_layout.json"), lastshift_evidence),
    }
    for bid, (files, build) in local.items():
        if not all((args.art_root / rel).is_file() for rel in files):
            print("  [SKIP] %s 巢穴：缺 local-only 证据 %s（--art-root 指到有证据的 ArtSource）" % (bid, ", ".join(files)))
            continue
        lev = build(args.art_root)
        errors += check_lair(data, bid, lev)
        if not lair_probe(data, bid, lev):
            missed.append(bid + " 巢穴挪到空处")
        lines.append("%s 巢穴已复算" % bid)

    if missed:
        errors.append("判据自检没转红：" + "、".join(missed))
    for e in errors:
        print("  [FAIL] " + e)
    print("BestiaryModMapPointsPropertyTest: " + ("FAIL" if errors else "PASS（" + "；".join(lines) + "）"))
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main())
