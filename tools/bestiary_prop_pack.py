"""百兽志家族招牌件 · 第 2 步（CPython）：第 1 步（tools/bestiary_prop_mesh.py）的网格 + Tripo 颜色贴图
→ Assets/Bestiary/Bodies/prop_<键>/part_00.brcm。

直接复用巢穴主的 tools/bestiary_body_pack.py，贴图边长同小动物降到 512（招牌件在镜头里只占角色的一小块）。
运行时由 BestiaryBodyAssets 读（一整块、恰好 1 个部件）；该目录不进公开仓库，由 compile_official.bat 经 tools/Deploy-BestiaryBodies.ps1 部署并逐件核对哈希。

用法：python -X utf8 tools/bestiary_prop_pack.py --glb-dir <Tripo GLB 目录> --mesh-dir <第 1 步的输出目录> [--out-dir Assets/Bestiary/Bodies] [--only prop_<键>]
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_pack as bbp  # noqa: E402

if __name__ == '__main__':
    bbp.TEX_SIZE = 512
    bbp.main()
