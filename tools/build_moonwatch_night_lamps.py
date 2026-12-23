"""望月川主图夜灯的离线选位，写出 Moonwatch/MoonwatchNightLampTable.cs。

出击包里会亮的灯具各只有一件，两百多米坝顶和六条路夜里全黑。这里沿坝顶、公路和街巷按间距挑点，
运行时（MoonwatchNightLamps）复制包里现成的灯具模型摆上去，光走环境着色器的灯池。
只挑「紧挨着能走的地方、但人本来就站不进去」的格子：灯杆不占路、不动导航。

用法：python -X utf8 tools/build_moonwatch_night_lamps.py [--preview 图.png]
"""
import argparse
import json
import math
import subprocess
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
OUT = ROOT / "Moonwatch/MoonwatchNightLampTable.cs"
W, H, STEP, OX, OZ = 2880, 2400, .25, -248, -410

# 路 → (灯具, 间距米)。小路和栈道留着黑；老街两条街用灯笼，厂区、测月站和公路用水泥杆。
ROADS = {
    "w_county": ("Pole", 34), "s_prov": ("Pole", 30), "e_county": ("Pole", 36), "e_county_s": ("Pole", 32),
    "w_plant": ("Pole", 30), "w_row": ("Pole", 30), "w_dorm": ("Pole", 26), "e_ring": ("Pole", 34), "e_gate": ("Pole", 28), "se_main": ("Pole", 32),
    "s_dongjie": ("Lantern", 15), "s_dongback": ("Lantern", 17), "s_hebian": ("Lantern", 18), "s_north_lane": ("Lantern", 16),
    "se_east": ("Moon", 24), "se_south": ("Moon", 26), "se_museum": ("Moon", 24), "se_museum_lane": ("Moon", 24), "se_plaza": ("Moon", 26),
    "sw_rescue": ("Pole", 40), "sw_station": ("Pole", 24), "sw_log": ("Pole", 48),
}
CREST = (30, 55, 79, 102, 130, 154, 178.5, 198)   # 对着逐杆送电的电杆（Markers/PowerLine），南侧护栏上
# 包里本来就摆着的灯具，只补光：x, y（灯头高度）, z, 灯具。
STANDING = (
    (185.9, 12.2, 157.4, "Globe"), (-158.9, 8.1, -341.1, "Pole"), (406.6, 11.8, -194.4, "Moon"), (-10.7, 5.6, -406.8, "Moon"),
    (-107.1, 10.1, 95.3, "Lantern"), (-163.7, 8.7, -341.6, "Door"), (-57.4, 4.8, -5.6, "Door"), (326.9, 9.1, -254.4, "Door"),
    (374.4, 17.4, 64.1, "Flood"), (349.5, 17.4, 131.1, "Flood"), (196.5, 5.4, 9, "Flood"), (31.1, 3.8, 33.2, "Sign"),
    (-90.4, 6.2, -295.2, "Ember"), (-147.1, 5.7, -101.4, "Ember"),
)


def main():
    args = argparse.ArgumentParser()
    args.add_argument("--preview")
    args = args.parse_args()
    grid = lambda name, kind="u1": np.fromfile(SRC / name, kind).reshape(H, W)
    lab, _ = nd.label((grid("grid_flag.u8") & 3) == 0)
    size = np.bincount(lab.ravel())
    size[0] = 0
    walk = lab == size.argmax()
    height, water = grid("grid_height.f32", "<f4"), grid("water_base.u8") > 0
    road = np.fromfile(SRC / "terrain_splat.u8", "u1").reshape(H, W, 4).max(2) > 24
    ground, (nj, ni) = nd.distance_transform_edt(~walk, return_indices=True)
    level = np.abs(height - height[nj, ni]) < .12
    spots = ~walk & (ground * STEP <= .4) & level & ~water & ~road
    off = nd.distance_transform_edt(~road) * STEP
    plan = json.loads(subprocess.run(["node", "-e", (
        "const m=require('./docs/design/moonwatch-dam/layout.js');process.stdout.write(JSON.stringify("
        "{roads:m.outer.roads,buildings:m.buildings.concat(m.outer.buildings)}))")], cwd=ROOT, capture_output=True, check=True).stdout)
    for b in plan["buildings"]:   # 屋里不立杆
        x0, z0, x1, z1 = b["rect"]
        spots[max(0, int((z0 - OZ) / STEP)):int((z1 - OZ) / STEP), max(0, int((x0 - OX) / STEP)):int((x1 - OX) / STEP)] = False
    marks = json.loads((ROOT / "ArtSource/Moonwatch/markers.json").read_text(encoding="utf-8"))
    busy = np.array([(m["x"], m["z"]) for m in marks if m["layer"] == "main" and m["region"] == "main"
                     and m["type"] in ("box", "pile", "device", "npc", "exit", "clue", "stair", "link", "portal")])
    rows, missed = [], []
    for road_row in plan["roads"]:
        if road_row["id"] not in ROADS:
            continue
        kind, gap = ROADS[road_row["id"]]
        points = np.array(road_row["pts"], float)
        length = np.append(0, np.cumsum(np.hypot(*np.diff(points, axis=0).T)))
        side = 1
        for at in np.arange(gap / 2, length[-1], gap):
            px, pz = np.interp(at, length, points[:, 0]), np.interp(at, length, points[:, 1])
            qx, qz = np.interp(at + 1, length, points[:, 0]), np.interp(at + 1, length, points[:, 1])
            along = np.array([qx - px, qz - pz])
            along /= max(1e-6, np.hypot(*along))
            best = None
            i0, j0 = int((px - OX) / STEP), int((pz - OZ) / STEP)
            r = 48
            window = np.argwhere(spots[max(0, j0 - r):j0 + r, max(0, i0 - r):i0 + r]) + (max(0, j0 - r), max(0, i0 - r))
            for j, i in window:
                x, z = OX + (i + .5) * STEP, OZ + (j + .5) * STEP
                d = np.array([x - px, z - pz])
                lateral = along[0] * d[1] - along[1] * d[0]
                if not .4 <= off[j, i] <= 4.5 or abs(d @ along) > gap * .3:
                    continue
                cost = off[j, i] + abs(d @ along) * .5 + (0 if lateral * side > 0 else 2.5)
                if (best is None or cost < best[0]) and np.hypot(*(busy - (x, z)).T).min() > 1.6 and all(
                        math.hypot(x - q[0], z - q[2]) > gap * .5 for q in rows):
                    best = cost, x, z, height[nj[j, i], ni[j, i]], math.degrees(math.atan2(px - x, pz - z))
            if best is None:
                missed.append((road_row["id"], round(float(px)), round(float(pz))))
                continue
            rows.append((best[1], best[3], best[2], best[4], kind, "false", road_row["id"]))
            side = -side
    crest = [(x, 10., 147.12, 0., "Globe", "true", "坝顶") for x in CREST]
    lines = ["            new Row(%sf, %sf, %sf, %sf, Body.%s, %s), // %s" % (
        round(float(x), 2), round(float(y), 3), round(float(z), 2), round(float(yaw), 1), kind, power, note)
        for x, y, z, yaw, kind, power, note in crest + rows]
    lines += ["            new Row(%sf, %sf, %sf, Body.%s)," % (x, y, z, kind) for x, y, z, kind in STANDING]
    text = HEAD % (len(crest) + len(rows), len(STANDING)) + "\n".join(lines) + "\n        };\n    }\n}\n"
    OUT.write_text(text, encoding="utf-8", newline="\n")
    print("坝顶", len(crest), "路灯", len(rows), "原有灯具补光", len(STANDING), "没位置", len(missed), missed[:12])
    if args.preview:
        image = Image.open(ROOT / "ArtSource/Moonwatch/minimap/moonwatch_ortho.png").convert("RGB")
        draw = ImageDraw.Draw(image, "RGBA")
        colour = {"Globe": (255, 230, 170), "Pole": (255, 190, 90), "Lantern": (255, 90, 60), "Moon": (190, 220, 255)}
        spread = {"Globe": 9, "Pole": 10, "Lantern": 5, "Moon": 6}
        for x, y, z, yaw, kind, *_ in crest + rows:
            u, v, r = (x - OX) / STEP, H - (z - OZ) / STEP, spread[kind] / STEP
            draw.ellipse((u - r, v - r, u + r, v + r), fill=colour[kind] + (110,))
            draw.ellipse((u - 4, v - 4, u + 4, v + 4), fill=(255, 0, 0, 255))
        image.resize((1440, 1200)).save(args.preview, quality=88)


HEAD = '''// 生成文件，不手改：python -X utf8 tools/build_moonwatch_night_lamps.py。立杆 %d 盏，包里原有灯具补光 %d 处。
using UnityEngine;

namespace BossRush
{
    /// <summary>望月川主图的夜灯。立杆的几种复制包里现成的灯具；原有灯具只给灯头位置，不再摆模型。</summary>
    internal static class MoonwatchNightLampTable
    {
        /// <summary>Globe 坝顶双球灯、Pole 水泥灯杆、Lantern 一对红灯笼、Moon 月亮景观灯；其余只有光。</summary>
        internal enum Body { Globe, Pole, Lantern, Moon, Door, Flood, Sign, Ember }

        internal struct Row
        {
            internal readonly Vector3 At;
            internal readonly float Yaw;
            internal readonly Body Body;
            /// <summary>Powered：合上主闸才亮（坝顶一排跟着逐杆送电依次亮）。Stand：要在这儿立一盏。</summary>
            internal readonly bool Powered, Stand;

            internal Row(float x, float y, float z, float yaw, Body body, bool powered)
            {
                At = new Vector3(x, y, z); Yaw = yaw; Body = body; Powered = powered; Stand = true;
            }

            internal Row(float x, float y, float z, Body body)
            {
                At = new Vector3(x, y, z); Yaw = 0f; Body = body; Powered = false; Stand = false;
            }
        }

        internal static readonly Row[] Rows =
        {
'''

if __name__ == "__main__":
    main()
