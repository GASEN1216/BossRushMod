"""离线出夜景用：岛上夜灯的位置和亮度，写进 Build/sky_surface/lamps.json（不进包，run_surface.py 出图前会跑）。"""
import json
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import geo  # noqa: E402

# 照抄 SkyIslandStreetLampRules.Profile：照多远、多亮、影子多重
POWER = {"glass_street_lamp": (13, 26, .7), "glass_brass_lamp_post": (12, 24, .7), "lantern": (12, 24, .7), "stone": (7.5, 8, .5), "rail": (6, 4.5, .4)}


def main():
    source = json.loads((geo.ROOT / "ArtSource/SkyIsland/Validation/sky_island_geometry.json").read_text(encoding="utf8"))["nightLamps"]
    rows = [dict(at=x["position"], look=list(POWER.get(x["kind"], (8, 10, .5)))) for x in source]
    folder = geo.WORK
    folder.mkdir(parents=True, exist_ok=True)
    (folder / "lamps.json").write_text(json.dumps(dict(rows=rows)), encoding="utf8")
    print(len(rows), "lamps")


if __name__ == "__main__":
    main()
