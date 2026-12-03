"""百兽志布置物模型 · 第 1 步（Blender）：Tripo GLB → 一整块的规范化网格 + 预览图（2026-12-02）。

蜂蜡蜡烛、地刺两种消耗品用了以后摆在地上：照小动物（tools/bestiary_critter_mesh.py）复用巢穴主的 tools/bestiary_body_mesh.py，
一整块（bounce：不切），原点在底面中心；第 2 步同小动物用 tools/bestiary_critter_pack.py 打成
Assets/Bestiary/Bodies/<布置物 id>/part_00.brcm，运行时 Bestiary/Consumables/BestiaryConsumables.cs 经 BestiaryBodyAssets 读。
GLB 在 ArtSource/Bestiary/tripo/glb_img（103、104，按物品图标图生）。

用法（后台 Blender，必须带 --python-exit-code 1 并看 BODY_PASS）：
    D:/blender/blender.exe -b --python-exit-code 1 --python tools/bestiary_deployable_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/glb_img --out-dir <工作目录> [--only <布置物 id>]
第 2 步：python -X utf8 tools/bestiary_critter_pack.py --glb-dir ... --mesh-dir <同一工作目录>
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_mesh as bbm  # noqa: E402

# 布置物 id（= BestiaryConsumables 里的常量）→ (GLB 文件名, 运动原型, 量哪一边, 米数, 三角面预算, 绕 Z 转几度)
# 蜡烛按高（手掌大，镜头里看得出一根蜡烛）；地刺按最长边（比夹子范围小一圈，踩上去的地方一眼看得到）。
DEPLOYABLES = {
    'deploy_beeswax_candle': ('103_beeswax_candle', 'bounce', 'height', 0.3, 3000, 0),
    'deploy_spike_trap': ('104_spike_trap', 'bounce', 'max', 0.75, 4000, 0),
}

if __name__ == '__main__':
    bbm.BODIES = DEPLOYABLES
    bbm.main()
