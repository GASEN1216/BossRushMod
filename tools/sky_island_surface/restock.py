"""旧小件整批换新：out/mesh/<材质>_<岛>_ware_<格>.bytes、叶片 plants_<岛>_ware_<格>.bytes、会转的风杯 vane_D_beacon.bytes，清单 out/wares.json。

wares.py（货箱、沙袋掩体、矮石墙、花箱、板车、货摊、旗杆、街灯）、relics.py（晶簇、断柱、石台、石碑、鸭像、符文石、镜水寺亭柱、崖边的大菌子）、landmarks.py（星盘、风标、花架、
风铃架、风柱、听雨洞石、返航钟、钟拱）只管造形；落点、朝向、大小照旧模型一只只对出来（warekit.places）。oddments.py 是生成器直接拼的方盒小件
（石灯笼、石凳、收信亭、彩旗、店招……），落点写在它自己的 PLACES 里；yard.py 是码头的大货箱和市集的货台桌凳桶。这里按岛、按 34 m 一格、按材质并网写盘。
carpentry、masonry、plants、dressing 全量重出会清掉同名前缀，所以排在它们和 life.py 之后跑。用法：python -X utf8 restock.py [岛…]
"""
import json
import re
import sys
import time
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import footholds  # noqa: E402
import geo  # noqa: E402
import landmarks  # noqa: E402
import oddments  # noqa: E402
import plants  # noqa: E402
import relics  # noqa: E402
import wares  # noqa: E402
import yard  # noqa: E402
from warekit import BASE, CELL, Ware, places  # noqa: E402

MODELS = {**wares.MODELS, **relics.MODELS, **landmarks.MODELS, **oddments.MODELS, **yard.MODELS, **footholds.KINDS}
WANTED = set(BASE) | set(oddments.PLACES) | set(oddments.MEASURED) | set(yard.KINDS) | set(footholds.KINDS)
assert set(MODELS) == WANTED, set(MODELS) ^ WANTED


def save_spin(s, name, rows):
    """会转的部分单独存：原点在轴心，网格的 z 轴就是转轴（竖直朝上，摆进场景时俯仰 -90°）。"""
    hub, label, make = s.spin
    part = Ware(s.prop)
    make(part, hub)
    at = part.to(hub)
    (skin, chunks), = part.gather().items()
    v, t = geo.merge(chunks)
    lay = lambda q: np.stack([q[:, 0], -q[:, 2], q[:, 1]], -1)
    v["p"] = lay(v["p"].astype(float) - at).astype("f4")
    n = v["n"].copy()
    n[:, :3] = lay(v["n"][:, :3].astype(int))
    v["n"] = n
    rows[name] = dict(name=name, island=s.prop["island"], at=[round(float(q), 4) for q in at], yaw=0.0, pitch=-90.0, skin=skin)
    return geo.save(name, v, [t])[1]


def main(only=None):
    folder = geo.OUT / "mesh"
    began = time.time()
    book = geo.OUT / "vanes.json"
    vanes = {row["name"]: row for row in json.loads(book.read_text(encoding="utf-8"))["rows"]}      # 小风车的几行是 life.py 写的，留着
    rows = [row for kind in BASE for row in places(kind)] + oddments.rows() + yard.rows() + footholds.rows()
    total = 0
    for sid in geo.ISLANDS:
        if only and sid not in only:
            continue
        for old in folder.iterdir():
            if re.fullmatch(r"[a-z]+_%s_ware_\d\d\.bytes" % sid, old.name):
                old.unlink()
        vanes = {k: row for k, row in vanes.items() if row["island"] != sid or "pitch" not in row}
        x, _, z, _, _ = geo.ISLANDS[sid]
        bag, piles, count, rocks = plants.Bag(sid), {}, {}, {}
        for row in rows:
            if row["island"] != sid:
                continue
            s = Ware(row, bag)
            MODELS[row["kind"]](s)
            if row["kind"] == "HalfStone":
                v, t = s.rows["land"][0]
                rocks[row["id"]] = v["p"][t].astype(float)
            cell = tuple(int(np.floor((q - c) / CELL + .5)) + 4 for q, c in ((row["at"][0], x), (row["at"][2], z)))
            assert 0 <= min(cell) and max(cell) <= 9, row
            for skin, chunks in s.gather().items():
                piles.setdefault((skin,) + cell, []).extend(chunks)
                count[row["kind"]] = count.get(row["kind"], 0) + sum(len(t) for _, t in chunks)
            if getattr(s, "spin", None):
                save_spin(s, "vane_%s_%s" % (sid, s.spin[1]), vanes)
        geo.blocks("oddments", sid, oddments.solids(sid))
        geo.blocks("footholds", sid, footholds.solids(sid, rocks))
        made = 0
        for (skin, i, j), chunks in sorted(piles.items()):
            v, t = geo.merge(chunks)
            made += geo.save("%s_%s_ware_%d%d" % (skin, sid, i, j), v, [t])[1]
        leaf = bag.write("ware_") if bag.cards else (0, 0, 0)
        total += made
        print("%s %d 件 %d 张网格 %d 三角，叶片 %d 三角；%s" % (sid, sum(r["island"] == sid for r in rows), len(piles), made, leaf[2], ", ".join("%s %dk" % (k, n // 1000) for k, n in sorted(count.items(), key=lambda q: -q[1])[:6])), flush=True)
    book.write_text(json.dumps({"rows": [vanes[k] for k in sorted(vanes)]}, ensure_ascii=False, indent=1) + "\n", encoding="utf-8", newline="\n")
    listed = [dict(id=r["id"], kind=r["kind"], island=r["island"], at=[round(float(q), 3) for q in r["at"]], yaw=round(float(np.degrees(r["yaw"])) % 360, 2), scale=round(r["scale"], 4)) for r in rows]
    (geo.OUT / "wares.json").write_text(json.dumps({"rows": listed}, ensure_ascii=False, indent=0) + "\n", encoding="utf-8", newline="\n")
    print("wares", len(rows), "pieces", total, "triangles", "%.0fs" % (time.time() - began))


if __name__ == "__main__":
    main(sys.argv[1:] or None)
