"""万间切图小景。用望月川的过场机位和顶点遮蔽，搭一截万间的木廊。
python -X utf8 tools/build_myriad_curtain.py [--bundle] [--preview]
"""
import argparse
import hashlib
import json
import math
import os
from pathlib import Path
import shutil
import struct
import subprocess

import numpy as np

from build_moonwatch_curtain import shade
from myriad_illustrations import ART, OUT, ROOT
from myriad_machine import BLACK, BRASS, COPPER, INK, LACQUER, RED, box, lathe
from myriad_rooms import BARK, BLOOD, TEA
from myriad_papercuts import lantern as paper_lantern
from myriad_samples import check
import moonwatch_art4_shapes as S
import moonwatch_art4_wares as W
from unity_project_path import find_unity_editor, find_unity_project

WORK = OUT / "curtain"
NAME = "myriad_curtain"
BACKDROPS = ["curtain_backdrop_myriad_" + k for k in ["go", "back", "fallen"]]


def boards(parts, rng):
    """木板横铺，门前让出空地。磨亮的铜轨只收在两端。"""
    parts.append(box((.8, -.14, .06), (12, .16, 5.8), INK))
    for j in range(19):
        z = -2.63 + j * .30
        x = -5.
        while x < 6.8:
            length = min(rng.uniform(1.1, 2.7), 6.8 - x)
            if 6.8 - x - length < .46:
                length = 6.8 - x
            wood = W.tone(rng.choice(["894c32", "844733", "804130", "824932", "8b5035"]), rng, .055)
            parts.append(box((x + length / 2, -.034, z), (length - .007, .067, .295), wood, S.WOOD, .006))
            cap = lathe([(.008, -.006), (.008, 0), (.006, .002), (0, .002)], 6, "512d22")
            for dx in (.066, length - .066):
                for dz in (-.094, .094):
                    parts.append(S.place(cap, (x + dx, 0, z + dz)))
            x += length
    # 从廊边往画中纸门伸过去的错缝木踏步。两边压铜条，远端让画里的灯影透出来。
    for j in range(7):
        z = -2.78 - j * .646
        x = .93 + (j - 3) * .067
        length = (3.28 - abs(j - 3) * .05) / 4
        for k in range(4):
            w = length - .005
            tint = ("985b35", "a7643b", "ae6a41", "b77443", "bd7c4c", "c18453", "c68c5d")[j]
            parts.append(box((x + (k - 1.5) * length, -.044, z - .32), (w, .085, .641), tint, S.WOOD, .005))
        for side in (-1, 1):
            xedge = x + side * 2 * length
            parts.append(box((xedge, .014, z - .32), (.049, .04, .64), COPPER, S.METAL, .008))
            parts.append(box((xedge, .029, z - .31), (.022, .018, .37), BRASS, S.METAL, .004))
    for side in (-1, 1):
        parts.append(box((.77 + 3.41 * side, .018, -2.744), (3.63, .041, .121), TEA, S.WOOD, .011))
    for z in (-1.42, .87):
        for dz, w, color in ((0, .14, INK), (-.057, .019, COPPER), (.057, .019, COPPER), (0, .034, BRASS)):
            parts.append(box((.86, .001 if w > .1 else .004, z + dz), (11.7, .003, w), color, S.METAL))
        for x in np.arange(-4.48, 6.15, .34):
            for side in (-1, 1):
                parts.append(box((x, .003, z + side * .033), (.019, .005, .024), COPPER, S.METAL))


def railing(parts, x, k):
    """两截齐膝的回纹栏板。右侧外挑的托臂挂一盏檐灯。"""
    z = -1.84
    for i in range(5):
        u = x + k * 1.05 * i
        for y, h, w, tint, kind in (
            (.31, .62, .132, BARK, LACQUER), (.074, .132, .178, INK, LACQUER),
            (.152, .024, .165, COPPER, S.METAL), (.598, .081, .17, RED, LACQUER),
            (.652, .041, .208, BARK, LACQUER), (.681, .022, .19, BRASS, S.METAL),
        ):
            parts.append(box((u, y, z), (w, h, w), tint, kind, .006))
        parts.append(S.place(lathe([(.086, 0), (.079, .048), (.053, .08), (0, .096)], 8, COPPER), (u, .692, z)))
        if i == 4:
            break
        mid = u + k * .525
        for y, h, width, color in ((.136, .049, .092, TEA), (.51, .073, .098, RED), (.55, .022, .124, BARK)):
            parts.append(box((mid, y, z), (.939, h, width), color, LACQUER, .007))
        for off in (-.29, 0, .29):
            for side in (-1, 1):
                parts.append(box((mid + off + side * .116, .318, z), (.035, .327, .053), BLOOD))
                parts.append(box((mid + off, .313 + side * .09, z), (.206, .032, .053), BLOOD))
                parts.append(box((mid + off + side * .05, .313 + side * .045, z), (.029, .094, .052), TEA))


def lantern(parts):
    x, z = -2.03, -1.84
    parts.append(box((x, 1.55, z), (.182, 3.1, .182), BARK, LACQUER, .012))
    for y, h, d, c, kind in (
        (.56, .106, .25, INK, LACQUER), (.64, .034, .238, COPPER, S.METAL),
        (2.12, .106, .217, RED, LACQUER), (2.29, .164, .269, BARK, LACQUER),
        (2.416, .076, .394, BLOOD, LACQUER), (2.47, .028, .415, BRASS, S.METAL)
    ):
        parts.append(box((x, y, z), (d, h, d), c, kind, .01))
    parts.append(box((x, 1.372, z + .09), (.103, 1.338, .014), BLOOD, LACQUER, .004))
    # 漆木包角、双沿护箍与铜扣；背光侧保留暖褐，别让木柱成为一整块平色。
    for side in (-1, 1):
        parts.append(box((x + side * .076, 1.373, z + .093), (.009, 1.331, .008), COPPER, S.METAL, .002))
    for y in (.768, 1.918, 2.025, 2.539):
        parts.append(box((x, y, z), (.207, .054, .209), COPPER, S.METAL, .007))
        for side in (-1, 1):
            parts.append(box((x, y + side * .023, z), (.21, .009, .213), BRASS, S.METAL, .003))
            parts.append(W.rod((x + side * .061, y, z + .101), (x + side * .061, y, z + .117),
                               .0115, BRASS, S.METAL, 7, True, .83))
    for height in (1.03, 1.66):
        parts.append(box((x, height, z + .102), (.042, .042, .014), COPPER, S.METAL, .006, roll=math.pi / 4))
        parts.append(box((x, height, z + .112), (.02, .02, .013), BRASS, S.METAL, .003))
    parts.append(box((-1.741, 2.318, z), (.918, .115, .151), BLACK, LACQUER, .015))
    parts.append(box((-1.346, 2.318, z), (.087, .121, .159), COPPER, S.METAL, .006))
    parts.append(W.rod((x + .063, 1.925, z), (-1.653, 2.264, z), .05, TEA, S.WOOD, 8))
    for t in (.23, .72):
        a = np.array([x + .063, 1.925, z])
        d = np.array([-1.653, 2.264, z]) - a
        parts.append(W.rod(a + d*t, a + d*(t+.097), .057, COPPER, S.METAL, 8))
    # 与廊间共用 F01 梧桐叶剪纸和八角灯骨。正面窗纸朝向相机，杆顶咬进托臂。
    parts.append(S.place(paper_lantern("common"), (-1.447, 1.672, z), .588, math.pi))
    for i in range(13):
        theta = i / 13 * math.tau
        a = np.array([-1.447, 1.286, z]) + [.028 * math.cos(theta), 0, .028 * math.sin(theta)]
        b = a + [.021 * math.cos(theta), -.137 + .006 * math.cos(i), .021 * math.sin(theta)]
        parts.append(W.rod(a, b, .009, RED if i % 2 == 0 else BLOOD, S.FABRIC, 5, False, 1.28))


def stage(preview):
    WORK.mkdir(exist_ok=True, parents=True)
    pieces = []
    boards(pieces, np.random.default_rng(227))
    railing(pieces, -1.092, -1)
    railing(pieces, 3.211, 1)
    lantern(pieces)
    mesh = S.join(pieces)
    mesh = mesh._replace(tri=S.outward(mesh.pos, mesh.tri, mesh.normal))
    count = check({"GalleryStage": mesh})
    ao = shade(mesh.pos, mesh.normal, mesh.tri, reach=.37, cell=.071, count=32)
    # 廊边上方有天光，柱脚和板缝压一档。纸灯靠自身透光。
    rise = np.clip(mesh.pos[:, 1] / 2.4, 0, 1)
    ambient = np.where(mesh.cls == 27, 1., .94 + rise * .23)
    mesh = mesh._replace(tint=np.clip(mesh.tint * (ambient * np.maximum(ao, .24))[:, None], 0, 1))
    assert np.isfinite(mesh.tint).all()
    with (WORK / "GalleryStage.geom").open("wb") as f:
        f.write(struct.pack("<II", len(mesh.pos), mesh.tri.size))
        f.write(np.c_[mesh.pos, mesh.normal, mesh.tint, mesh.cls].astype("<f4").tobytes())
        f.write(mesh.tri.astype("<i4").tobytes())
    summary = {"vertices": len(mesh.pos), "triangles": count["GalleryStage"], "layers": np.unique(mesh.cls).tolist()}
    (WORK / "stage.json").write_text(json.dumps(summary, indent=2), encoding="utf8")
    print("MYRIAD_STAGE", summary, flush=True)
    if preview:
        from myriad_studio import camera
        camera(mesh, WORK / "composition.png", 180, -math.degrees(math.atan(.073)), (.97, .924, 0),
               5.675, 2 * 5.675 * math.tan(math.pi / 12), 1280, 720, False, 2)

def inspect(path):
    import UnityPy

    info = json.loads((WORK / "stage.json").read_text())
    assets = UnityPy.load(str(path))
    paintings = {}
    objects = set()
    for obj in assets.objects:
        if obj.type.name == "GameObject":
            objects.add(obj.read_typetree()["m_Name"])
        if obj.type.name == "Texture2D":
            texture = obj.read()
            if texture.m_Name in BACKDROPS:
                assert (texture.m_Width, texture.m_Height) == (2880, 1440)
                assert texture.m_TextureFormat == 25 and not texture.m_IsReadable and texture.m_MipCount == 1
                # 解出已压缩的 BC7，与交图同位置逐像素对照，防止错图、翻转和色域错误。
                from PIL import Image
                with Image.open(ART / (texture.m_Name + ".png")) as source:
                    diff = np.abs(np.asarray(texture.image.convert("RGB"), dtype=np.int16) - np.asarray(source))
                    assert diff.mean() < 3 and np.percentile(diff, 99) < 16, texture.m_Name
                    paintings[texture.m_Name] = {"averageDelta": float(diff.mean()), "p99": float(np.percentile(diff, 99))}
        elif obj.type.name == "Mesh":
            mesh = obj.read_typetree()
            assert mesh["m_VertexData"]["m_VertexCount"] == info["vertices"]
            assert sum(s["indexCount"] for s in mesh["m_SubMeshes"]) == 3 * info["triangles"]
        elif obj.type.name == "Camera":
            assert obj.read_typetree()["field of view"] == 30
    assert objects == {"curtain_set_myriad", "Diorama", "DuckSpot", "Sun", "Lamp", "Camera"}, objects
    assert set(paintings) == set(BACKDROPS), paintings
    detail = dict(info, paintings=paintings, bytes=path.stat().st_size, sha256=hashlib.sha256(path.read_bytes()).hexdigest())
    (WORK / "readback.json").write_text(json.dumps(detail, indent=2), encoding="utf8")
    print("MYRIAD_CURTAIN_READBACK", detail)


def bundle():
    project = Path(find_unity_project())
    editor = Path(find_unity_editor())
    assert editor.is_file() and (project / "Assets/Myriad/Surface.mat").is_file()
    assert (WORK / "GalleryStage.geom").is_file()
    lock = ROOT / "Build/unity.lock"
    lock.mkdir()
    try:
        (lock / "owner.txt").write_text("Myriad curtain", encoding="utf8")
        dst = project / "Assets/Myriad/Curtain"
        dst.mkdir(exist_ok=True)
        for key in BACKDROPS:
            shutil.copy2(ART / (key + ".png"), dst / (key + ".png"))
        script = ROOT / "ArtSource/Myriad/Editor/MyriadCurtainBuilder.cs.txt"
        shutil.copy2(script, project / "Assets/Editor/MyriadCurtainBuilder.cs")
        log = WORK / "build.log"
        args = [str(editor), "-batchmode", "-force-d3d11", "-projectPath", str(project),
                "-buildTarget", "StandaloneWindows64", "-executeMethod", "BossRush.MyriadCurtainBuilder.BakeAndExit",
                "-logFile", str(log)]
        code = subprocess.call(args, env=dict(os.environ, MYRIAD_CURTAIN_INPUT=str(WORK)))
        lines = log.read_text(encoding="utf8", errors="replace")
        for line in lines.splitlines():
            if "MYRIAD_" in line or "error CS" in line:
                print(line)
        assert code == 0 and "MYRIAD_CURTAIN_PASS" in lines, log
    finally:
        (lock / "owner.txt").unlink(missing_ok=True)
        lock.rmdir()
    path = WORK / "bundle" / NAME
    inspect(path)
    shutil.copy2(path, ROOT / "Assets/arenas" / NAME)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview", action="store_true", help="按同一视锥生成近景试镜图")
    parser.add_argument("--bundle", action="store_true", help="占用作者工程，读取 A04 的 Surface.mat 并生成幕布包")
    parser.add_argument("--reuse-stage", action="store_true", help="复用上次导出的木廊")
    args = parser.parse_args()
    if not args.reuse_stage:
        stage(args.preview)
    if args.bundle:
        bundle()
