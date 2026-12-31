"""F03。按画师说明检查交稿，记录每张的来源、尺寸、边距、哈希。"""
from collections import Counter
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

import numpy as np
from PIL import Image, ImageFilter

ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "docs/guides/images/myriad-rooms"
OUT = ROOT / "Build/MyriadArt"
RAW = ROOT / "ArtSource/Myriad/Illustrations"
UI = {"C": "Assets/ui/Codex", "E": "Assets/ui/Myriad", "F": "Assets/ui/Myriad", "G": "Assets/achievement"}


def catalog():
    guide = (ART / "画师说明.md").read_text(encoding="utf8")
    rows = re.findall(r"^\| ([A-G]\d\d) \| \x60([a-z0-9_]+\.png)\x60 \| ", guide, re.M)
    assert len(rows) == len(set(p for _, p in rows)) == 109
    index = dict(rows)
    assert set(index) == {
        f"{key}{i + 1:02d}" for key, n in zip("ABCDEFG", (19, 18, 12, 3, 41, 10, 6)) for i in range(n)
    }
    assert set(index.values()) == {p.name for p in ART.glob("*.png")}
    return index


def inspect(key, filename):
    kind = key[0]
    path = ART / filename
    size = {"D": 2880, "E": 96, "G": 256}.get(kind, 512)
    origin = RAW / filename if key != "A08" else RAW.parent / "Gear/RoundAgain.geom"
    assert origin.is_file(), origin
    with Image.open(path) as image:
        assert image.format == "PNG"
        image.verify()
    result = dict(file=filename, sha256=sha256(path.read_bytes()).hexdigest(),
                  source=origin.relative_to(ROOT).as_posix(), sourceSha256=sha256(origin.read_bytes()).hexdigest())
    with Image.open(path) as image:
        result.update(mode=image.mode, dimensions=image.size)
        assert image.size == (size, 1440 if kind == "D" else size), key
        assert image.mode == ("RGB" if kind in "DF" else "RGBA"), key
        if kind == "D":
            assert image.info.get("icc_profile"), key
            with Image.open(origin) as source:
                result["originalDimensions"] = source.size
            return result
        if kind == "F":
            a = np.asarray(image)
            assert (a[:, :, 0] == a[:, :, 1]).all() and (a[:, :, 1] == a[:, :, 2]).all(), key
            result["solidBW"] = float(np.mean((a[:, :, 0] == 0) | (a[:, :, 0] == 255)))
            assert result["solidBW"] > .96, key
            mask = image.convert("L").point(lambda x: 255 if x < 236 else 0)
        else:
            mask = image.getchannel("A")
            alpha = np.asarray(mask)
            outside = np.asarray(mask.filter(ImageFilter.MaxFilter(7))) < 60
            result["residualPixels"] = int((outside & (alpha > 4)).sum())
            assert result["residualPixels"] <= 20, key
        edge = {"C": 50, "E": 8, "G": 23}.get(kind, 40)
        x, y, u, v = mask.getbbox()
        result["margins"] = [x, y, size - u, size - v]
        assert min(result["margins"]) >= edge, key
        x, y, u, v = mask.point(lambda x: 255 if x > 50 else 0).getbbox()
        assert abs(x + u - size) <= 3 and abs(y + v - size) <= 3, key
        assert size - 2 * edge - (14 if kind == "F" else 6) <= max(u - x, v - y) <= size - 2 * edge, key
        return result


def audit():
    index = catalog()
    prompts = (RAW / "prompts.md").read_text(encoding="utf8")
    rows = re.findall(r"^## ([A-G]\d\d) ([a-z0-9_]+\.png)", prompts, re.M)
    assert len(rows) == 108 and dict(rows) == {k: v for k, v in index.items() if k != "A08"}
    assert {p.name for p in RAW.glob("*.png")} == set(dict(rows).values())
    report = {key: inspect(key, name) for key, name in index.items()}
    assert len(set(item["sha256"] for item in report.values())) == 109
    groups = dict(Counter(k[0] for k in report))
    summary = dict(entries=len(report), groups=groups, transparent=sum(v["mode"] == "RGBA" for v in report.values()),
                   records=report)
    OUT.mkdir(exist_ok=True, parents=True)
    (OUT / "delivery.json").write_text(json.dumps(summary, indent=2, ensure_ascii=False) + "\n", encoding="utf8")
    print("MYRIAD_ART_PASS", len(report), groups, "RGBA", summary["transparent"])



def ui_paths():
    return {key: UI[key[0]] + "/" + name for key, name in catalog().items() if key[0] in UI}


def stage():
    """只追加万间的 UI 图。保留作者文件名，立绘键在 MyriadIllustrations 适配。"""
    manifest = ROOT / "tools/production_icon_manifest.json"
    original = manifest.read_bytes()
    profile = json.loads(original)
    old = {row["path"].lower(): row for row in profile["icons"]}
    assert len(old) == len(profile["icons"])
    new = []
    for key, dest in ui_paths().items():
        target = ROOT / dest
        data = (ART / target.name).read_bytes()
        if not target.exists() or target.read_bytes() != data:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(data)
        row = {"path": dest, "maxSize": {"E": 128, "G": 256}.get(key[0], 512)}
        if dest.lower() in old:
            assert old[dest.lower()] == row, dest
        else:
            new.append(row)
    if not new:
        return
    before = OUT / "pre"
    before.mkdir(exist_ok=True)
    for asset in [manifest, ROOT / profile["bundle"]]:
        backup = before / asset.name
        if not backup.exists():
            backup.write_bytes(asset.read_bytes())
    profile["icons"].extend(new)
    end = b"\r\n" if b"\r\n" in original else b"\n"
    block = (json.dumps(new, indent=2).splitlines())[1:-1]
    add = end.join(b"  " + line.encode("utf8") for line in block)
    at = original.index(end + b"  ]," + end + b'  "legacyTextures"')
    combined = original[:at] + b"," + end + add + original[at:]
    assert json.loads(combined) == profile and manifest.read_bytes() == original
    manifest.write_bytes(combined)
    print("STAGE", len(new), "sprites added", len(old), "old sprites retained")


def verify_icons():
    from optimize_unity_resources import validate_build_receipt

    directory = OUT / "icons"
    validate_build_receipt(directory)
    imports = json.loads((directory / "icon-imports.json").read_text(encoding="utf-8-sig"))
    packed = {row["path"]: row for row in imports}
    profile = json.loads((ROOT / "tools/production_icon_manifest.json").read_bytes())
    assert len(packed) == len(imports) == len(profile["icons"])
    assert set(packed) == {row["path"] for row in profile["icons"]}
    previous = json.loads((OUT / "pre/production_icon_manifest.json").read_bytes())["icons"]
    assert previous == profile["icons"][:len(previous)]
    staged = directory / "icon-source"
    prior = ROOT / "Build/MyriadItems/icons"
    if (prior / "icon-imports.json").is_file():
        old_imports = json.loads((prior / "icon-imports.json").read_text(encoding="utf-8-sig"))
        assert len(old_imports) == len(previous) and all(packed[row["path"]] == row for row in old_imports)
        for row in old_imports:
            name = row["path"]
            assert (staged / name).read_bytes() == (prior / "icon-source" / name).read_bytes(), name
    for key, path in ui_paths().items():
        row = packed[path]
        size = {"G": 256, "E": 96}.get(key[0], 512)
        assert row["width"] == row["height"] == size and row["format"] == "BC7" and not row["isReadable"], row
        assert (ART / Path(path).name).read_bytes() == (ROOT / path).read_bytes()
        with Image.open(staged / path) as actual, Image.open(ROOT / path) as image:
            assert actual.tobytes() == image.convert("RGBA").tobytes(), path
    bundle = directory / "rebuilt/production_icons"
    print("PACKED", len(packed), "previous", len(previous), "Myriad UI", len(ui_paths()),
          bundle.stat().st_size, sha256(bundle.read_bytes()).hexdigest())


if __name__ == "__main__":
    audit()
    if "--stage" in sys.argv:
        stage()
    if "--verify-icons" in sys.argv:
        verify_icons()
