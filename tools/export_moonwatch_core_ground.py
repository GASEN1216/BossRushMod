"""把坝区地形从作者工程的 Moonwatch_CORE_ground.fbx 导成 ArtSource/Moonwatch/core_ground.npz（半米一格的高度、顶点色、三角是否存在）。

用法：D:/blender/blender.exe -b --factory-startup --python-exit-code 1 --python tools/export_moonwatch_core_ground.py
给 tools/build_moonwatch_ground.py 用；坝区地形重导过才需要再跑。
"""
import sys
from pathlib import Path

import bpy
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tools"))
from unity_project_path import find_unity_project  # noqa: E402

NX, NZ = 449, 361
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(Path(find_unity_project()) / "Assets/Moonwatch/Models/Moonwatch_CORE_ground.fbx"), colors_type="LINEAR")
height = np.full((NZ, NX), np.nan, "f4")
colour = np.zeros((NZ, NX, 4), "f4")
face = np.zeros((NZ - 1, NX - 1, 2), "u1")
for item in bpy.data.objects:
    if item.type != "MESH" or len(item.data.vertices) not in (2401, 1225, 833, 425):
        continue
    if [slot.material.name for slot in item.material_slots if slot.material] != ["MW28"]:
        continue
    mesh = item.data
    at = np.empty(len(mesh.vertices) * 3, "f4")
    mesh.vertices.foreach_get("co", at)
    turn = np.array(item.matrix_world, "f4")
    at = at.reshape(-1, 3) @ turn[:3, :3].T + turn[:3, 3]
    i, j = np.round(at[:, 0] * 2).astype(int), np.round(at[:, 1] * 2).astype(int)
    if np.abs(at[:, 0] * 2 - i).max() > .02 or np.abs(at[:, 1] * 2 - j).max() > .02:
        continue
    height[j, i] = at[:, 2]
    layer = mesh.color_attributes[0]
    tint = np.empty(len(layer.data) * 4, "f4")
    layer.data.foreach_get("color", tint)
    if layer.domain == "CORNER":
        corner = np.empty(len(mesh.loops), "i4")
        mesh.loops.foreach_get("vertex_index", corner)
        colour[j[corner], i[corner]] = tint.reshape(-1, 4)
    else:
        colour[j, i] = tint.reshape(-1, 4)
    for polygon in mesh.polygons:
        v = list(polygon.vertices)
        a, b = i[v].min(), j[v].min()
        face[b, a, 0 if ((i[v] == a) & (j[v] == b)).any() else 1] = 1   # 0 含左下角，1 含右上角
assert np.isfinite(height).all(), "坝区地形有缺块"
np.savez_compressed(ROOT / "ArtSource/Moonwatch/core_ground.npz", H=height, C=colour, F=face)
print("MOONWATCH_CORE_GROUND_OK", height.shape, float(face.mean()))
