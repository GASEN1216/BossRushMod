"""望月川的房灯：副图各层的灯池写成 Moonwatch/MoonwatchHallTable.cs，主图九十多栋楼屋里的灯写成 Moonwatch/MoonwatchRoomTable.cs。

灯位表（MoonwatchLampTable）只记布局里写明的灯，厂房三层几乎只有柜子上的指示灯，走道和大厅没有像样的光。
这里按可走范围铺：灯落在离墙最远的中线上，一盏一盏往「离现有灯最远」的地方补，直到每个可走格子离灯都不超过本层的间距；
灯位表里已有的大灯先占位。灯池之间留出暗处，不铺成一片匀光。厂房三层另有一路电池应急灯：没合闸时亮着，合了闸就灭。
主图的楼按 moonwatch_layout.json 里的占地铺，楼上几层和坝内廊道按各自的栅格铺；放映厅不给灯，靠银幕那片光。
用法：python -X utf8 tools/build_moonwatch_lamps.py [--preview 图片目录]
"""
import argparse
import json
import re
from pathlib import Path

import numpy as np
from scipy import ndimage as nd

from build_moonwatch_surface import opened

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / "ArtSource/Moonwatch/5.10-art-tour/export"
TABLE = ROOT / "Moonwatch/MoonwatchLampTable.cs"
OUT = ROOT / "Moonwatch/MoonwatchHallTable.cs"
ROOMS = ROOT / "Moonwatch/MoonwatchRoomTable.cs"
CELL = .125
# 层 → 栅格宽高、世界原点、灯距、灯池半径、灯色（线性）、几盏里有一盏坏着闪、送电后才亮
LAYERS = {
    "tunnel": (1296, 768, 520, -240, 11.0, 8.5, (.50, .64, .60), 5, False),
    "G": (256, 304, 520, 0, 7.5, 7.5, (.80, .76, .65), 0, True),
    "T": (256, 304, 600, 0, 7.5, 7.0, (.73, .73, .61), 5, True),
    "D": (256, 304, 680, 0, 8.0, 6.5, (.62, .82, .70), 4, True),
    "archive": (560, 400, 1240, 0, 12.5, 7.0, (.96, .86, .62), 6, False),
    "observatory": (368, 288, 1360, 0, 9.0, 7.0, (.72, .88, 1.0), 0, False),
    "obs2": (368, 288, 1360, 0, 9.5, 6.5, (.62, .82, .86), 5, False),
    "obs3": (368, 288, 1360, 0, 10.5, 6.0, (.55, .72, .82), 4, False),
    "obs4": (368, 288, 1360, 0, 11.5, 5.5, (.40, .62, .66), 3, False),
    "conveyor": (800, 320, 1450, 0, 10.5, 7.0, (1.0, .74, .42), 4, False),
    "soundstage": (480, 320, 1620, 0, 14.0, 8.0, (.92, .84, .78), 6, False),
}
BIG = ("Ceiling", "WorkLamp", "Shaft", "Opening", "Backdrop", "Darkroom")
HEIGHT = 2.6
# 厂房三层的电池应急灯：灯距、灯池半径、灯色
BACKUP = {"G": (12.5, 6.0), "T": (12.0, 5.5), "D": (12.0, 5.5)}
BACKUP_COLOUR = (.30, .58, .45)
# 主图屋里的灯：各区灯色（线性）、有没有跟主闸走。坝区是日光灯，水泥厂偏绿，林场点马灯，老街是钨丝灯，景区暖白，测月站冷白
ZONES = {"CORE": ((1.34, 1.14, .82), True), "W": ((1.28, 1.16, .80), False), "SW": ((1.46, 1.00, .54), False),
         "S": ((1.50, 1.06, .62), False), "SE": ((1.42, 1.18, .84), False), "E": ((1.10, 1.18, 1.22), False)}
ROOM_EACH, ROOM_HEIGHT, DARK_ROOMS = 7.5, 2.5, ("cinema",)


def known():
    """灯位表里照得开的灯：层 → [(x, z)]。"""
    out = {}
    for m in re.finditer(r'new Row\("(\w+)", ([-\d.]+)f, [-\d.]+f, ([-\d.]+)f, Kind\.(\w+), Driver\.(\w+)', TABLE.read_text(encoding="utf-8")):
        if m[4] in BIG and m[5] not in ("Off", "Pending"):
            out.setdefault(m[1], []).append((float(m[2]), float(m[3])))
    return out


def grid(name, w, h):
    end = "" if name == "main" else "_" + name
    flag, height = np.fromfile(SRC / ("grid%s_flag.u8" % end), "u1"), np.fromfile(SRC / ("grid%s_height.f32" % end), "<f4")
    return opened(name, (flag.reshape(h, w) & 1) == 0), height.reshape(h, w)


def spread(x, z, room, each, near):
    """一盏一盏往离现有灯最远、又宽敞的地方补，直到每个可走处离灯都不超过 each；返回选中的下标。"""
    chosen = []
    while near.max() > each:
        # 离现有灯越远越该补；同样远时挑宽敞处的正中
        score = np.minimum(near, each * 1.7) + room * 1.1
        score[(near < each * .72) | (room < .7)] = -1
        k = int(score.argmax())
        if score[k] < 0:
            break
        chosen.append(k)
        near = np.minimum(near, np.hypot(x - x[k], z - z[k]))
    return chosen, near.max()


def place(name, taken, each=None):
    w, h, ox, oz, gap, *_ = LAYERS[name]
    each = each or gap
    free, height = grid(name, w, h)
    label, n = nd.label(free)
    size = np.bincount(label.ravel(), minlength=n + 1)
    size[0] = 0
    free = np.isin(label, np.flatnonzero(size > 64 * 6))                    # 六平方米以下的死角不管
    gap = nd.distance_transform_edt(free) * CELL
    zs, xs = np.nonzero(free)
    keep = (xs % 4 == 1) & (zs % 4 == 1)
    xs, zs = xs[keep], zs[keep]
    x, z, room = ox + (xs + .5) * CELL, oz + (zs + .5) * CELL, np.minimum(gap[zs, xs], 4.5)
    near = np.full(len(x), 99.)
    for a, b in taken:
        near = np.minimum(near, np.hypot(x - a, z - b))
    chosen, worst = spread(x, z, room, each, near)
    return [(x[k], float(height[zs[k], xs[k]]), z[k]) for k in chosen], free, worst


def lit(free, cell, ox, oz, area, each=ROOM_EACH):
    """一间屋子里的灯位：从一盏起，不够就加，每次按走得到的地方摊匀，直到九成五的地方离灯都近。"""
    zs, xs = np.nonzero(area & free)
    x, z = ox + (xs + .5) * cell, oz + (zs + .5) * cell
    for count in range(1, 16):
        at = [int(np.hypot(x - x.mean(), z - z.mean()).argmin())]
        while len(at) < count:
            at.append(int(np.min([np.hypot(x - x[k], z - z[k]) for k in at], 0).argmax()))
        spots = np.stack([x[at], z[at]], 1)
        for _ in range(12):
            owner = np.hypot(x[:, None] - spots[:, 0], z[:, None] - spots[:, 1]).argmin(1)
            spots = np.array([[x[owner == k].mean(), z[owner == k].mean()] if (owner == k).any() else spots[k] for k in range(count)])
        away = np.hypot(x[:, None] - spots[:, 0], z[:, None] - spots[:, 1]).min(1)
        if np.percentile(away, 95) <= each * .72:
            break
    return [tuple(p) for p in spots]


def buildings():
    """主图屋里的灯：占地、地面高、要不要头顶有盖才亮、灯色、灯距半径、灯位。"""
    layout = json.loads((SRC / "moonwatch_layout.json").read_text(encoding="utf-8"))
    layers = {v["id"]: v for v in layout["layers"]}
    out = []
    free, height = grid("main", 2880, 2400)
    label, n = nd.label(free)
    size = np.bincount(label.ravel(), minlength=n + 1)
    size[0] = 0
    free = label == size.argmax()
    for b in layout["buildings"]:
        x0, z0, x1, z1 = b["rect"]
        i0, i1, j0, j1 = int((x0 + 248) * 4), int((x1 + 248) * 4) + 1, int((z0 + 410) * 4), int((z1 + 410) * 4) + 1
        part = np.s_[j0:j1, i0:i1]
        xs, zs = -248 + (np.arange(i0, i1) + .5) * .25, -410 + (np.arange(j0, j1) + .5) * .25
        area = (np.abs(height[part] - b["y"]) < .6) & (xs > x0 + .4) & (xs < x1 - .4) & (zs[:, None] > z0 + .4) & (zs[:, None] < z1 - .4)
        if b["id"] in DARK_ROOMS or (area & free[part]).sum() < 5 * 16:
            continue
        spots = lit(free[part], .25, -248 + i0 * .25, -410 + j0 * .25, area)
        out.append((b["id"], (x0, z0, x1, z1), b["y"], True, b["zone"], 5.8 if len(spots) == 1 and (x1 - x0) * (z1 - z0) < 70 else 7.6, spots))
    for name, each, radius in (("upper", ROOM_EACH, 7.6), ("tower", ROOM_EACH, 6.), ("gallery", 9., 5.5)):
        v = layers[name]
        free, height = grid(name, v["nx"], v["nz"])
        label, n = nd.label(nd.binary_closing(free, iterations=2))
        for i, box in enumerate(nd.find_objects(label), 1):
            area = label[box] == i
            if (area & free[box]).sum() < 8 * 64:
                continue
            ox, oz = v["x"] + box[1].start * .125, v["z"] + box[0].start * .125
            floor = float(np.median(height[box][area & free[box]]))
            spots = lit(free[box], .125, ox, oz, area, each)
            owner = [b["zone"] for b in layout["buildings"] if b["rect"][0] - 1 < spots[0][0] < b["rect"][2] + 1 and b["rect"][1] - 1 < spots[0][1] < b["rect"][3] + 1]
            out.append(("%s_%d" % (name, i), (ox, oz, ox + area.shape[1] * .125, oz + area.shape[0] * .125), floor, False, owner[0] if owner else "CORE", radius, spots))
    return out


def rows():
    taken = known()
    out = {}
    for name in LAYERS:
        lamps, free, worst = place(name, taken.get(name, []))
        out[name] = (sorted(lamps, key=lambda p: (round(p[0] / 6), p[2])), free, taken.get(name, []), worst)
    return out


def write_rooms(data):
    lines = []
    for name, (x0, z0, x1, z1), floor, roofed, zone, radius, spots in data:
        (r, g, b), mains = ZONES[zone]
        lines.append('            new Room("%s", %.1ff, %.1ff, %.1ff, %.1ff, %.2ff, %s, %s, new Color(%.2ff, %.2ff, %.2ff, 0f), %.1ff, %s),' % (
            name, x0, z0, x1, z1, floor, "true" if roofed else "false", "true" if mains else "false", r, g, b, radius,
            ", ".join("new Vector2(%.2ff, %.2ff)" % p for p in spots)))
    ROOMS.write_text("""// 生成文件，不手改：python -X utf8 tools/build_moonwatch_lamps.py
using UnityEngine;

namespace BossRush
{
    /// <summary>主图屋里、楼上和坝内廊道的灯位。人走进哪一间，哪一间才亮（<see cref="MoonwatchRoomLamps"/>）。</summary>
    internal static class MoonwatchRoomTable
    {
        internal struct Room
        {
            internal readonly string Id;
            internal readonly float West, South, East, North, Floor, Radius;
            /// <summary>头顶有盖才算在屋里（露天院子不亮灯）；跟坝上的主闸走。</summary>
            internal readonly bool Roofed, Mains;
            internal readonly Color Rgb;
            internal readonly Vector2[] Lamps;

            internal Room(string id, float west, float south, float east, float north, float floor, bool roofed, bool mains, Color rgb, float radius, params Vector2[] lamps)
            {
                Id = id;
                West = west;
                South = south;
                East = east;
                North = north;
                Floor = floor;
                Roofed = roofed;
                Mains = mains;
                Rgb = rgb;
                Radius = radius;
                Lamps = lamps;
            }
        }

        internal const float Height = %.1ff;

        internal static readonly Room[] Rows =
        {
%s
        };
    }
}
""" % (ROOM_HEIGHT, "\n".join(lines)), encoding="utf-8", newline="\n")
    return len(lines), sum(len(r[-1]) for r in data)


def write(data):
    lines = []
    for name, (lamps, _, _, _) in data.items():
        _, _, _, _, _, radius, (r, g, b), broken, powered = LAYERS[name]
        for i, (x, y, z) in enumerate(lamps):
            flicker = broken and i % broken == broken - 1
            lines.append('            new Row("%s", %.2ff, %.2ff, %.2ff, %.1ff, %.2ff, %.2ff, %.2ff, Driver.%s, %s),' % (
                name, x, y + HEIGHT, z, radius, r, g, b, "Powered" if powered else "Always", "true" if flicker else "false"))
    for name, (each, radius) in BACKUP.items():
        for x, y, z in sorted(place(name, [], each)[0]):
            lines.append('            new Row("%s", %.2ff, %.2ff, %.2ff, %.1ff, %.2ff, %.2ff, %.2ff, Driver.Backup, false),' % ((name, x, y + HEIGHT - .3, z, radius) + BACKUP_COLOUR))
    text = """// 生成文件，不手改：python -X utf8 tools/build_moonwatch_lamps.py
using UnityEngine;
using Driver = BossRush.MoonwatchLampTable.Driver;

namespace BossRush
{
    /// <summary>副图各层铺的房灯：照得开的那几盏在 <see cref="MoonwatchLampTable"/>，这里补齐大厅与走道，灯池之间留着暗处。</summary>
    internal static class MoonwatchHallTable
    {
        internal struct Row
        {
            internal readonly string Layer;
            internal readonly Vector3 At, Rgb;
            internal readonly float Radius;
            internal readonly Driver Driver;
            /// <summary>灯管接触不良，时亮时灭。</summary>
            internal readonly bool Broken;

            internal Row(string layer, float x, float y, float z, float radius, float r, float g, float b, Driver driver, bool broken)
            {
                Layer = layer;
                At = new Vector3(x, y, z);
                Radius = radius;
                Rgb = new Vector3(r, g, b);
                Driver = driver;
                Broken = broken;
            }
        }

        internal static readonly Row[] Rows =
        {
%s
        };
    }
}
""" % "\n".join(lines)
    OUT.write_text(text, encoding="utf-8", newline="\n")
    return len(lines)


def preview(data, folder):
    from PIL import Image, ImageDraw
    folder.mkdir(parents=True, exist_ok=True)
    for name, (lamps, free, taken, _) in data.items():
        w, h, ox, oz, _, radius, colour, _, _ = LAYERS[name]
        yy, xx = np.mgrid[0:h, 0:w]
        glow = np.zeros((h, w))
        for x, z in [(p[0], p[2]) for p in lamps] + taken:
            d = np.hypot((xx + .5) * CELL + ox - x, (yy + .5) * CELL + oz - z) / radius
            glow += np.clip(1 - d, 0, 1) ** 1.5
        image = (np.where(free, .25, .06) + glow * np.where(free, .6, .2))[..., None] * np.array(colour)
        picture = Image.fromarray((np.clip(image[::-1], 0, 1) * 255).astype("u1"))
        draw = ImageDraw.Draw(picture)
        for x, z, c in [(p[0], p[2], "#ffffff") for p in lamps] + [(a, b, "#ff5030") for a, b in taken]:
            u, v = (x - ox) / CELL, h - (z - oz) / CELL
            draw.ellipse([u - 4, v - 4, u + 4, v + 4], outline=c, width=2)
        picture.save(folder / ("lamps_%s.png" % name))


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--preview")
    args = parser.parse_args()
    data = rows()
    for name, (lamps, free, taken, worst) in data.items():
        print("%-12s 可走 %5.0f m2  表里 %2d 盏  补 %2d 盏  最远 %.1f m" % (name, free.sum() * CELL ** 2, len(taken), len(lamps), worst))
    print("MOONWATCH_LAMPS_OK", write(data), "主图屋里 %d 间 %d 盏" % write_rooms(buildings()))
    if args.preview:
        preview(data, Path(args.preview))


if __name__ == "__main__":
    main()
