"""用青漆版手作 GLB 生成怪件台的六个标准 BRCM 分件。
glTF 色表为线性空间。跟实拍一样每个三角面取三顶点平均色，一种颜色一个整 DXT1 块。
局部原点保留翅膀铰链、印章底心。只支持无缩放、无旋转的这两份作者模型。
"""
import argparse
import hashlib
import json
import struct
from pathlib import Path

import numpy as np
from collectible_showcase_pack import quantize_mesh, to565

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "docs/reports/sky-island/live-2026-12-27/parcel"
OUTPUT = ROOT / "Assets/FieldAdventures"
PIVOTS = {
    "WingedDispatchBox": [0, 0, 0], "Counter": [0, 0, 0],
    "DispatchWingLeft": [-.59, 1.59, .04], "DispatchWingRight": [.59, 1.59, .04],
    "GiantReceiptStamp": [.27, 1.2765, -.015],
}


def parts(path):
    with path.open("rb") as file:
        assert file.read(4) == b"glTF"
        file.seek(12)
        count, kind = struct.unpack("<II", file.read(8))
        doc = json.loads(file.read(count))
        count, kind = struct.unpack("<II", file.read(8))
        blob = file.read(count)

    def attr(key, dim):
        a = doc["accessors"][key]
        view = doc["bufferViews"][a["bufferView"]]
        assert "byteStride" not in view
        dtype = {5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]
        return np.frombuffer(blob, dtype, count=a["count"] * dim, offset=view.get("byteOffset", 0)
                             + a.get("byteOffset", 0)).reshape(-1, dim)

    sign = np.array([1, 1, -1])
    for root in doc["scenes"][0]["nodes"]:
        node = doc["nodes"][root]
        name = node["name"]
        assert not {"rotation", "scale", "matrix"} & node.keys()
        assert np.allclose(sign * node.get("translation", [0, 0, 0]), PIVOTS[name], atol=1e-6)
        rows = {}
        for child in node["children"]:
            part = doc["nodes"][child]
            assert not {"rotation", "scale", "matrix", "translation"} & part.keys()
            label = name
            if part["name"] in ("WingedDispatchBox_stone", "WingedDispatchBox_wood"):
                label = "DispatchPedestal"
            for primitive in doc["meshes"][part["mesh"]]["primitives"]:
                a = primitive["attributes"]
                t = attr(primitive["indices"], 1).reshape(-1, 3)[:, ::-1]
                p = attr(a["POSITION"], 3)[t] * sign
                n = attr(a["NORMAL"], 3)[t] * sign
                c = attr(a["COLOR_0"], 3)[t].mean(axis=1)
                assert np.isfinite([p, n]).all() and np.isfinite(c).all()
                rows.setdefault(label, []).append((p, n, c))
        for key, chunks in rows.items():
            yield key, [np.concatenate(values) for values in zip(*chunks)]


def encode(p, n, color):
    srgb = np.where(color < .0031308, 12.92 * color, 1.055 * color ** (1 / 2.4) - .055)
    palette, indices = np.unique(to565(srgb * 255.), return_inverse=True)
    blocks = 1 << ((len(palette) - 1).bit_length() + 1 >> 1)
    pixels = blocks * 4
    texture = np.zeros((blocks * blocks, 4), "<u2")
    texture[:len(palette), :2] = palette[:, None]
    uv = (np.stack([indices % blocks, indices // blocks], axis=1) + .5) / blocks
    rows = np.concatenate([p.reshape(-1, 3), n.reshape(-1, 3), uv.repeat(3, axis=0)], axis=1)
    v, t = np.unique(rows.astype("<f4"), axis=0, return_inverse=True)
    assert 3 <= len(v) <= 65535 and pixels <= 2048
    header = struct.pack("<4s4i6f", b"BRMS", 1, len(v), t.size, 16,
                         *v[:, :3].min(axis=0), *v[:, :3].max(axis=0))
    mesh = quantize_mesh(header + v[:, :3].tobytes() + v[:, 3:6].tobytes() + v[:, 6:].tobytes() + t.astype("<u2").tobytes())
    return b"BRCM\x01\0\0\0" + mesh + struct.pack("<5i", pixels, pixels, 1, 1, texture.nbytes) + texture.tobytes()


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    if not args.check:
        OUTPUT.mkdir(exist_ok=True)
    for station, expected in (("dispatch", 27148), ("receipt", 8084)):
        count = 0
        for name, (p, n, color) in parts(SOURCE / (station + ".glb")):
            count += len(p)
            packed = encode(p, n, color)
            target = OUTPUT / (name + ".brcm")
            if args.check:
                if target.read_bytes() != packed:
                    raise ValueError("分件与原画不一致 " + name)
            else:
                target.write_bytes(packed)
            print(name, len(p), len(packed), hashlib.sha256(packed).hexdigest()[:12],
                  p.min(axis=(0, 1)).round(3), p.max(axis=(0, 1)).round(3))
        assert count == expected, (station, count)
    print("PARCEL_STATION_OK")


if __name__ == "__main__":
    main()
