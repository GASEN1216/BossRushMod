"""从望月川五件原稿精确提取依赖，并给万间重建可独立发布的特效包。
python -B -X utf8 tools/build_myriad_fx.py [--bundle | --verify]
"""
import argparse
from collections import Counter
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
import subprocess
import tarfile
import uuid

from unity_project_path import find_unity_editor, find_unity_project
from verify_sky_island_bundle_shaders import inspect

ROOT = Path(__file__).resolve().parents[1]
WORK = ROOT / "Build/MyriadArt/fx"
ASSETS = ROOT / "Assets/Myriad"
PACK = "myriad_fx"
SOURCES = {"4": ["baitouweng_ashbag"], "5b": ["zipline_sparks"], "6": ["scope_glint", "light_shaft", "smolder"]}
SHADOWS = ("general", "carpenter", "drummer", "slap")
GUID = re.compile(rb"guid: ([0-9a-f]{32})")


def authored():
    result = {}
    report = {}
    for batch, needed in SOURCES.items():
        source = ROOT / f"ArtSource/Moonwatch/FX/mw_fx_batch{batch}.unitypackage"
        with tarfile.open(source, "r:gz") as package:
            files = {m.name.lstrip("./"): m for m in package.getmembers() if m.isfile()}

            def read(name):
                return package.extractfile(files[name]).read()

            paths = {key.split("/")[0].encode(): Path(read(key).decode().strip())
                     for key in files if key.endswith("/pathname")}
            queue = [key for key, path in paths.items() if path.name in {f"fx_mw_{name}.prefab" for name in needed}]
            assert len(queue) == len(needed), source
            taken = []
            while queue:
                key = queue.pop()
                if key in taken:
                    continue
                taken.append(key)
                path = paths[key].relative_to("Assets/MoonwatchFX")
                assert ".." not in path.parts and path.suffix in (".png", ".mat", ".asset", ".prefab")
                content = read(key.decode() + "/asset")
                meta = read(key.decode() + "/asset.meta")
                # 原稿与作者工程可能并存。只改副本自有 GUID，URP 着色器、内置网格继续引用原 GUID。
                if path.suffix != ".png":
                    queue.extend(ref for ref in GUID.findall(content) if ref in paths)
                if key in result:
                    assert result[key][0] == path and result[key][1] == content, path
                result[key] = (path, content, meta)
            report[source.name] = {"sha256": hashlib.sha256(source.read_bytes()).hexdigest(),
                                   "assets": sorted(str(paths[k]) for k in taken)}
    names = {k: uuid.uuid5(uuid.NAMESPACE_URL, "BossRush/MyriadFX/" + k.decode()).hex.encode() for k in result}

    def replace(data):
        return GUID.sub(lambda m: b"guid: " + names.get(m[1], m[1]), data)

    exported = {}
    for path, data, meta in result.values():
        path = path.with_name(path.name.replace("_mw_", "_my_"))
        if path.suffix != ".png":
            data = replace(data).replace(b"m_Name: fx_mw_", b"m_Name: fx_my_")
        assert path not in exported, path
        exported[path] = data
        exported[Path(str(path) + ".meta")] = replace(meta)
    WORK.mkdir(exist_ok=True, parents=True)
    (WORK / "sources.json").write_text(json.dumps(report, indent=2), encoding="utf8")
    print("MYRIAD_FX_SOURCE", Counter(path.suffix for path in exported))
    return exported


def verify(path):
    import UnityPy
    kinds = Counter()
    bundle = UnityPy.load(str(path))
    names = {Path(k).stem for k in bundle.container}
    expected = {"fx_my_" + name for entries in SOURCES.values() for name in entries}
    expected.update("fx_my_shadow_" + name for name in SHADOWS)
    assert names == expected, (names - expected, expected - names)
    for obj in bundle.objects:
        kinds[obj.type.name] += 1
        if obj.type.name == "ParticleSystem":
            raw = obj.read_typetree()
            assert raw["playOnAwake"] == 0, obj.path_id
    assert kinds["ParticleSystem"] >= 25 and kinds["MonoBehaviour"] == 0 and kinds["Light"] == 0, kinds
    passes, materials, modes = inspect(path)
    assert passes and all(n > 0 for n in passes.values()), passes
    # URP 会连带打入隐藏的 FallbackError，不能有任一材质实际绑到它。
    lit, unlit = ("Universal Render Pipeline/Particles/" + name for name in ("Lit", "Unlit"))
    assert set(materials) == {lit, unlit} and sum(materials.values()) == kinds["Material"], materials
    assert {"UniversalForward", "UniversalGBuffer"} <= modes[lit] and passes[unlit] >= 3, modes
    details = {"assets": sorted(names), "objects": kinds, "shaderPasses": passes,
               "materialBindings": materials,
               "modes": {k: sorted(v) for k, v in modes.items()}, "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
               "bytes": path.stat().st_size}
    (WORK / "readback.json").write_text(json.dumps(details, indent=2), encoding="utf8")
    print("MYRIAD_FX_READBACK", details)


def bake(blobs):
    project = Path(find_unity_project())
    unity = Path(find_unity_editor())
    lock = ROOT / "Build/unity.lock"
    lock.mkdir()
    try:
        (lock / "owner.txt").write_text("Myriad FX", encoding="utf8")
        folder = project / "Assets/Myriad/FX"
        for key, blob in blobs.items():
            path = folder / key
            path.parent.mkdir(parents=True, exist_ok=True)
            if not path.exists() or path.read_bytes() != blob:
                path.write_bytes(blob)
        for name in SHADOWS:
            src = ROOT / f"Assets/ui/Myriad/myriad_shadow_{name}.png"
            shutil.copy2(src, WORK / src.name)
        shutil.copy2(ROOT / "ArtSource/Myriad/Editor/MyriadFxBuilder.cs.txt", project / "Assets/Editor/MyriadFxBuilder.cs")
        log = WORK / "build.log"
        args = [str(unity), "-batchmode", "-force-d3d11", "-projectPath", str(project), "-buildTarget",
                "StandaloneWindows64", "-executeMethod", "BossRush.MyriadFxBuilder.BakeAndExit", "-logFile", str(log)]
        code = subprocess.call(args, env=dict(os.environ, MYRIAD_FX_INPUT=str(WORK)))
        lines = log.read_text(encoding="utf8", errors="replace")
        for line in lines.splitlines():
            if "MYRIAD_FX" in line or "error CS" in line:
                print(line)
        assert code == 0 and "MYRIAD_FX_PASS" in lines, log
    finally:
        (lock / "owner.txt").unlink(missing_ok=True)
        lock.rmdir()
    path = WORK / "bundle" / PACK
    verify(path)
    shutil.copy2(path, ASSETS / PACK)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--bundle", action="store_true")
    group.add_argument("--verify", action="store_true")
    group.add_argument("--publish-local", action="store_true", help="复核本地已烘焙的包并拷入仓库")
    args = parser.parse_args()
    if args.publish_local:
        verify(WORK / "bundle" / PACK)
        shutil.copy2(WORK / "bundle" / PACK, ASSETS / PACK)
    elif args.verify:
        WORK.mkdir(exist_ok=True, parents=True)
        verify(ASSETS / PACK)
    else:
        files = authored()
        if args.bundle:
            bake(files)
