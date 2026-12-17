"""百兽志小动物身体 · 第 2 步（CPython）：第 1 步（tools/bestiary_critter_mesh.py）的网格 + Tripo 颜色贴图
→ Assets/Bestiary/Bodies/<小动物 id>/part_00.brcm（P9）。

直接复用巢穴主的 tools/bestiary_body_pack.py，只把贴图边长从 1024 降到 512（小动物在镜头里只有拇指大，省一半显存）。
运行时同一个 BestiaryBodyAssets 读（一整块、恰好 1 个部件）；该目录不进公开仓库，由 compile_official.bat 的 xcopy /E 部署。

用法：python -X utf8 tools/bestiary_critter_pack.py --glb-dir <Tripo GLB 目录> --mesh-dir <第 1 步的输出目录> [--out-dir Assets/Bestiary/Bodies] [--only <id>]
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_pack as bbp  # noqa: E402

if __name__ == '__main__':
    bbp.TEX_SIZE = 512
    bbp.main()
