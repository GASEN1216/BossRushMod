"""望月川第三批美术 B 组精模的离线预览。A 组预览（moonwatch_art3_preview）的薄封装：换成 B 组的类表、模型与输出目录。

每类出一张「原型 vs 精模」对照（近景两侧 + 其它 variant），另按游戏距离渲染该类在图上最密的一簇真实实例。
输出到 Build/MoonwatchArt3-1216/models/b/NN_类名.png，全部类都出图时另拼 overview.png。
"""

import argparse

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import moonwatch_art3_modelcheck_b as check
import moonwatch_art3_preview as pv


def build(kind, proto, variant, loot):
    import moonwatch_art3_models_b as models

    if kind not in models.PARTS_B:
        return proto["tris"], proto["colors"], len(proto["tris"])
    count, pick = models.PARTS_B[kind]
    keep = np.ones(count, bool)
    keep[pick] = False
    xyz, col = models.model_b(kind, variant, loot)
    return (
        np.concatenate([proto["tris"][keep], xyz]),
        np.concatenate([proto["colors"][keep], col]),
        int(keep.sum()) + len(xyz),
    )


def kind_sheet(kind, proto, variants, game=True):
    A = pv.median_matrix(proto)
    tint = np.array([0.95, 0.9, 0.81])
    base, bcol = pv.place(proto["tris"], proto["colors"], A, tint)
    views = [(base, bcol, "原型", f"{len(proto['tris'])} 面", 35.0)]
    tiles = []
    for j, var in enumerate(variants):
        tris, cols, n = build(kind, proto, var, False)
        w, c = pv.place(tris, cols, A, tint)
        views.append((w, c, f"精模 v{var}", f"{n} 面", 35.0))
        if j == 0:
            views.append((w, c, f"精模 v{var} 背面", "", 215.0))
            views.insert(1, (base, bcol, "原型 背面", "", 215.0))
    frame = np.concatenate([v[0].reshape(-1, 3) for v in views])
    for w, c, name, sub, yaw in views:
        img, _ = pv.render(w, c, yaw=yaw, frame=frame)
        tiles.append(pv.label(img, name, sub))
    if proto["loot"].any():
        tris, cols, n = build(kind, proto, variants[0], True)
        w, c = pv.place(tris, cols, A, np.array([1.0, 0.72, 0.33]))
        img, _ = pv.render(w, c, frame=frame)
        tiles.append(pv.label(img, "精模 可搜刮", f"{n} 面"))
        img, _ = pv.render(*pv.place(proto["tris"], proto["colors"], A, np.array([1.0, 0.72, 0.33])), frame=frame)
        tiles.insert(1, pv.label(img, "原型 可搜刮"))
    games = []
    if game:
        sel, center = pv.cluster(proto)
        for refined in (False, True):
            ws, cs = [], []
            for i in sel:
                off = proto["t"][i] - (center[0], proto["t"][i][1], center[1])
                if refined:
                    tris, cols, _ = build(kind, proto, int(proto["variant"][i]), bool(proto["loot"][i]))
                else:
                    tris, cols = proto["tris"], proto["colors"]
                w, c = pv.place(tris, cols, proto["A"][i], proto["tint"][i], (off[0], 0.0, off[2]))
                ws.append(w)
                cs.append(c)
            ws, cs = np.concatenate(ws), np.concatenate(cs)
            if not refined:
                frame = ws.reshape(-1, 3)
            img, _ = pv.render(ws, cs, yaw=30.0, pitch=52.0, scale=pv.GAME_SCALE, size=(840, 520), frame=frame)
            games.append(pv.label(img, ("精模" if refined else "原型") + f" · 游戏距离 · {len(sel)} 件"))
    cols = 4
    rows = (len(tiles) + cols - 1) // cols
    tw, th = tiles[0].size
    gh = 520 if games else 0
    sheet = Image.new("RGB", (max(cols * tw, 2 * 840), rows * th + gh + 40), pv.BACK)
    d = ImageDraw.Draw(sheet)
    d.text((10, 6), kind, fill=(245, 174, 80), font=ImageFont.truetype(pv.FONT, 24))
    for i, t in enumerate(tiles):
        sheet.paste(t, ((i % cols) * tw, 40 + (i // cols) * th))
    for i, g in enumerate(games):
        sheet.paste(g, (i * 840, 40 + rows * th))
    return sheet


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("kinds", nargs="*", default=check.KINDS_B)
    parser.add_argument("--variants", type=int, nargs="+", default=[0, 7, 13])
    parser.add_argument("--no-game", action="store_true", help="跳过游戏距离一簇（试看用）")
    parser.add_argument("--no-overview", action="store_true")
    args = parser.parse_args()
    protos = check.load_protos()
    check.OUT.mkdir(parents=True, exist_ok=True)
    sheets = []
    for kind in args.kinds:
        sheet = kind_sheet(kind, protos[kind], args.variants, game=not args.no_game)
        name = f"{check.KINDS_B.index(kind):02d}_{kind}.png"
        sheet.save(check.OUT / name)
        print("wrote", name, flush=True)
        sheets.append((kind, sheet))
    if not args.no_overview and not args.no_game and len(sheets) == len(check.KINDS_B):
        overview(sheets)


def overview(sheets):
    # 每类取原型、精模近景各一格与游戏距离一行，缩成一格，两列排布。
    cell_w, cell_h = 900, 330
    cols = 2
    rows = (len(sheets) + 1) // cols
    img = Image.new("RGB", (cols * cell_w, rows * cell_h + 50), pv.BACK)
    d = ImageDraw.Draw(img)
    d.text((14, 10), "望月川 · 第三批精模 B 组 · 原型（左）/ 精模（右）", fill=(255, 232, 189),
           font=ImageFont.truetype(pv.FONT, 26))
    for i, (kind, sheet) in enumerate(sheets):
        x, y = (i % cols) * cell_w, 50 + (i // cols) * cell_h
        game = sheet.crop((0, sheet.height - 520, 1680, sheet.height))
        tiles = sheet.crop((0, 40, sheet.width, sheet.height - 520))
        near = Image.new("RGB", (840, 320), pv.BACK)
        near.paste(tiles.crop((0, 0, 420, 320)), (0, 0))
        near.paste(tiles.crop((840, 0, 1260, 320)), (420, 0))
        cell = Image.new("RGB", (cell_w, cell_h), pv.BACK)
        cell.paste(near.resize((440, 168), Image.LANCZOS), (0, 30))
        cell.paste(game.crop((0, 0, 840, 520)).resize((220, 136), Image.LANCZOS), (450, 30))
        cell.paste(game.crop((840, 0, 1680, 520)).resize((220, 136), Image.LANCZOS), (675, 30))
        dd = ImageDraw.Draw(cell)
        dd.text((6, 2), kind, fill=(245, 174, 80), font=ImageFont.truetype(pv.FONT, 20))
        img.paste(cell, (x, y))
    img.save(check.OUT / "overview.png")
    print("wrote overview.png", flush=True)


if __name__ == "__main__":
    main()
