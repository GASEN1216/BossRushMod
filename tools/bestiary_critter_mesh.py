"""百兽志小动物身体 · 第 1 步（Blender）：Tripo GLB → 一整块的规范化网格 + 预览图（P9，计划 6.9）。

直接复用巢穴主的 tools/bestiary_body_mesh.py（导入、减面、平滑、坐标换算、写网格都在那里），只把要处理的清单换成小动物：
小动物一律一整块（运动原型按 bounce 切：不切），原点在底面中心，正面朝 Unity +Z（受惊往 +Z 跑）。
巢穴主脚本的 BODIES 由 BestiaryLairGuard 钉着「恰好是巢穴主」，所以小动物清单写在本文件，不往那张表里加。
金色版不另做模型（计划 Q23）：运行时同一网格换金色调（Bestiary/Critters/BestiaryCritters.cs）。

尺寸与 Assets/Data/Bestiary.json 的 critters[].size 一致（最长边米数）；三角面预算 3000（小东西，镜头里只有拇指大）。

用法（后台 Blender，必须带 --python-exit-code 1 并看 BODY_PASS）：
    D:/blender/blender.exe -b --python-exit-code 1 --python tools/bestiary_critter_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/glb_img --out-dir <工作目录> [--only <小动物 id>]
第 2 步：python -X utf8 tools/bestiary_critter_pack.py --glb-dir ... --mesh-dir <同一工作目录>
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_mesh as bbm  # noqa: E402

BUDGET = 3000

# 小动物 id → (GLB 文件名, 运动原型, 量哪一边, 米数, 三角面预算, 绕 Z 转几度)
# GLB 在 ArtSource/Bestiary/tripo/glb_img：拿画师立绘做的图生模型（2026-12-01）；立绘里带道具的六只（壁虎、冠冕蚯蚓、麻雀、
# 雀鸟、蜥蜴、老鼠）先去掉道具再图生（65–70）。转角按俯视预览定：头朝 +X 的转负、朝 −X 的转正，让头朝 Blender −Y（Unity +Z，逃跑方向）。
CRITTERS = {
    'gz_critter_hare': ('56_gz_critter_hare', 'bounce', 'max', 0.45, BUDGET, 90),
    'gz_critter_vole': ('57_gz_critter_vole', 'bounce', 'max', 0.22, BUDGET, 0),
    'wh_critter_rat': ('70_wh_critter_rat', 'bounce', 'max', 0.3, BUDGET, 0),
    'wh_critter_cat': ('19_wh_critter_cat', 'bounce', 'max', 0.5, BUDGET, 0),
    'ls_critter_sparrow': ('67_ls_critter_sparrow', 'bounce', 'max', 0.22, BUDGET, -10),
    'ls_critter_sootmouse': ('58_ls_critter_sootmouse', 'bounce', 'max', 0.22, BUDGET, 0),
    'fm_critter_finch': ('68_fm_critter_finch', 'bounce', 'max', 0.2, BUDGET, -90),
    'fm_critter_frog': ('17_fm_critter_frog', 'bounce', 'max', 0.25, BUDGET, 80),
    'fm_critter_crownworm': ('66_fm_critter_crownworm', 'bounce', 'max', 0.3, BUDGET, 0),
    'tg_critter_crab': ('59_tg_critter_crab', 'bounce', 'max', 0.32, BUDGET, 0),
    'tg_critter_gull': ('60_tg_critter_gull', 'bounce', 'max', 0.45, BUDGET, -90),
    'jl_critter_labmouse': ('61_jl_critter_labmouse', 'bounce', 'max', 0.2, BUDGET, -90),
    'jl_critter_gecko': ('65_jl_critter_gecko', 'bounce', 'max', 0.25, BUDGET, 100),
    'ta_critter_snowhare': ('22_ta_critter_snowhare', 'bounce', 'max', 0.45, BUDGET, 85),
    'ta_critter_ermine': ('62_ta_critter_ermine', 'bounce', 'max', 0.4, BUDGET, -80),
    'sz_critter_lizard': ('69_sz_critter_lizard', 'bounce', 'max', 0.4, BUDGET, 90),
    'sz_critter_scorpion': ('63_sz_critter_scorpion', 'bounce', 'max', 0.35, BUDGET, 0),
    'si_critter_skylark': ('21_si_critter_skylark', 'bounce', 'max', 0.22, BUDGET, 0),
    'si_critter_snail': ('64_si_critter_snail', 'bounce', 'max', 0.3, BUDGET, 90),
}

if __name__ == '__main__':
    bbm.BODIES = CRITTERS
    bbm.main()
