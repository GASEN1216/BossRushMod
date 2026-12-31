"""只重烘万间共享材质。结果及校验单在 Build/MyriadArt，交付包保持不变。

python -B -X utf8 tools/build_myriad_surface.py --bake
python -B -X utf8 tools/build_myriad_surface.py --verify Build/MyriadArt/<目录>/bundle/myriad_surface
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

import UnityPy
from unity_project_path import find_unity_editor, find_unity_project


ROOT = Path(__file__).resolve().parents[1]
ART = ROOT / "ArtSource/Myriad"
SHADER = ART / "Surface/MyriadSurface.shader"
DELIVERY = ROOT / "Assets/Myriad/myriad_surface"
WORK = ROOT / "Build/MyriadArt"


def digest(data):
    return hashlib.sha256(data).hexdigest()


def require(value, error):
    if not value:
        raise ValueError(error)


def readback(path):
    raw = path.read_bytes()
    require(raw.startswith(b"UnityFS\0\0\0\0\x085.x.x\0" + b"2022.3.") and
            b"CAB-58aa2ecccfa4ef1c" in raw[64:4096], "raid preflight identity")
    env = UnityPy.load(str(path))
    require(len(env.assets) == 1 and not env.assets[0].externals, "standalone surface expected")
    cab = env.assets[0].name
    require(list(env.container) == ["assets/myriad/surface.mat"], "unexpected asset names")
    info = {"cab": cab}
    for obj in env.objects:
        kind = obj.type.name
        if kind == "AssetBundle":
            continue
        require(kind not in info, "duplicate " + kind)
        m = obj.read()
        info[kind] = {"id": obj.path_id, "sha256": digest(obj.get_raw_data())}
        if kind == "Shader":
            form = m.m_ParsedForm
            passes = form.m_SubShaders[0].m_Passes
            require(form.m_Name == "BossRush/Myriad/Surface" and len(passes) == 5, "shader passes")
            info[kind]["passes"] = len(passes)
        elif kind == "Material":
            info["shaderRef"] = m.m_Shader.m_PathID
            info["textures"] = {key: val.m_Texture.m_PathID for key, val in m.m_SavedProperties.m_TexEnvs
                                if val.m_Texture.m_PathID}
        elif kind == "Texture2DArray":
            require((m.m_Width, m.m_Height, m.m_Depth) == (512, 512, 28), "grain array")
            resource = next(f for f in env.files.values() if hasattr(f, "files")).files[cab + ".resS"]
            resource.Position = m.m_StreamData.offset
            data = resource.read(m.m_StreamData.size)
            require(len(data) == m.m_StreamData.size > 0, "truncated grain")
            info[kind]["pixels"] = digest(data)
        elif kind == "Texture2D":
            require((m.m_Width, m.m_Height) == (3, 28), "recipe LUT")
    require(info["shaderRef"] == info["Shader"]["id"] and info["textures"] == {
        "_Grain": info["Texture2DArray"]["id"], "_Recipes": info["Texture2D"]["id"]}, "broken references")
    return info


def check_focus_default(old_path, candidate_path):
    # 旧共享材质升级只允许新增默认关闭的越层、视线、鼓楼、檐隙天光、断木反光和前景遮挡属性。其余序列化属性与引用须逐项相同。
    def material(file):
        found = [o.read_typetree() for o in UnityPy.load(str(file)).objects if o.type.name == "Material"]
        require(len(found) == 1, "shared material count")
        return found[0]
    original, candidate = material(old_path), material(candidate_path)
    old = original["m_SavedProperties"]["m_Colors"]
    new = candidate["m_SavedProperties"]["m_Colors"]
    for name in ("_MyriadDepthFocus", "_MyriadPeel", "_MyriadBreach", "_MyriadSunShaft"):
        zero = (name, {k:0.0 for k in "rgba"})
        require(new.count(zero) == 1, name + " must be off outside the raid")
        if not any(k == name for k, _ in old):
            new.remove(zero)
    old_float = original["m_SavedProperties"]["m_Floats"]
    new_float = candidate["m_SavedProperties"]["m_Floats"]
    for name in ("_MyriadCradle", "_MyriadDrumView", "_MyriadSplinterGlow", "_MyriadCover"):
        zero = (name, 0.0)
        require(new_float.count(zero) == 1, name + " must be off outside the tower")
        if not any(k == name for k, _ in old_float):
            new_float.remove(zero)
    require(candidate == original, "unexpected change to serialized material values or references")


def audit(path):
    before = readback(DELIVERY)
    after = readback(path)
    for key, value in before.items():
        if key == "Material" and value != after.get(key):
            require(value["id"] == after[key]["id"], "material id changed")
            check_focus_default(DELIVERY, path)
        elif key != "Shader":
            require(value == after.get(key), "unexpected change to " + key)
    require(after["Shader"]["id"] == before["Shader"]["id"], "shader id changed")
    links = {}
    for pack in ("Assets/arenas/myriad_entry", "Assets/Myriad/myriad_gear"):
        env = UnityPy.load(str(ROOT / pack))
        count = 0
        for obj in env.objects:
            if obj.type.name != "MeshRenderer":
                continue
            for material in obj.read().m_Materials:
                require(material.m_FileID > 0 and
                        obj.assets_file.externals[material.m_FileID - 1].name == after["cab"] and
                        material.m_PathID == after["Material"]["id"], "missing surface in " + pack)
                count += 1
        require(count, "no renderers " + pack)
        links[pack] = count
    return {"candidate": digest(path.read_bytes()), "installed": digest(DELIVERY.read_bytes()),
            "shaderChanged": after["Shader"] != before["Shader"], "references": links, "readback": after}


def bake():
    unity, project = find_unity_editor(), find_unity_project()
    require(unity and project, "Unity 2022.3.62f3 and author project required")
    project = Path(project).resolve()
    builder = project / "Assets/Editor/MyriadSurfaceBuilder.cs"
    script_meta = builder.with_suffix(".cs.meta")
    shader = project / "Assets/Myriad/Shaders/MyriadSurface.shader"
    require((project / "Assets/Editor/MyriadBuilder.cs").is_file() and shader.is_file() and
            (project / "Assets/Myriad/Surface.mat").is_file(), "need the initialized Myriad author project")
    WORK.mkdir(exist_ok=True, parents=True)
    lock = ROOT / "Build/unity.lock"
    lock.mkdir()
    owner = lock / "owner.txt"
    try:
        owner.write_text("Myriad Surface", encoding="utf8")
        require(not (project / "Temp/UnityLockfile").exists(), "author project already open")
        require(not builder.exists() and not script_meta.exists(), "temporary editor script already exists")
        tasklist = subprocess.check_output(["tasklist", "/fi", "imagename eq Unity.exe", "/fo", "csv", "/nh"])
        require(b"unity.exe" not in tasklist.lower(), "Unity already active")
        out = Path(tempfile.mkdtemp(prefix="surface-", dir=WORK))
        bundle = out / "bundle"
        bundle.mkdir()
        log = out / "unity.log"
        backup = out / "author-before.shader"
        shutil.copy2(shader, backup)
        print("WORK", out, flush=True)
        try:
            source = digest(SHADER.read_bytes())
            shutil.copy2(SHADER, shader)
            require(digest(shader.read_bytes()) == source, "surface source changed while copying")
            shutil.copy2(ART / "Editor/MyriadSurfaceBuilder.cs.txt", builder)
            code = subprocess.call([str(unity), "-batchmode", "-nographics", "-projectPath", str(project),
                                    "-buildTarget", "StandaloneWindows64", "-executeMethod",
                                    "BossRush.MyriadBuilder.BakeSurfaceAndExit", "-logFile", str(log)],
                                   env=dict(os.environ, MYRIAD_SURFACE_OUTPUT=bundle.as_posix()))
            messages = log.read_text(encoding="utf8", errors="replace")
            require(not code and "MYRIAD_SURFACE_PASS" in messages and "Shader error in" not in messages, str(log))
            result = audit(bundle / DELIVERY.name)
            require(source == digest(SHADER.read_bytes()), "surface source changed during bake")
            result["source"] = source
            (out / "readback.json").write_text(json.dumps(result, indent=2) + "\n", encoding="utf8")
            print("MYRIAD_SURFACE_PASS", result["candidate"], result["references"])
        except BaseException:
            shutil.copy2(backup, shader)
            raise
        finally:
            builder.unlink(missing_ok=True)
            script_meta.unlink(missing_ok=True)
    finally:
        owner.unlink(missing_ok=True)
        lock.rmdir()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--bake", action="store_true")
    mode.add_argument("--verify", type=Path)
    args = parser.parse_args()
    if args.bake:
        bake()
    else:
        print(json.dumps(audit(args.verify), indent=2))
