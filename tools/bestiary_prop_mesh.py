"""百兽志家族招牌件 · 第 1 步（Blender）：Tripo GLB → 一整块的规范化网格 + 预览图（2026-12-02 第四批 75–102、105、106，第五批 107–139）。

直接复用巢穴主的 tools/bestiary_body_mesh.py（导入、焊点、减面、平滑、坐标换算、写网格），只把清单换成招牌件：
招牌件一律一整块，原点在底面中心，正面朝 Unity +Z、上朝 +Y（同官方装备模型的挂点约定），最长边统一 1 米。
挂到哪个插槽、摆在哪、多大由 Assets/Data/Bestiary.json 家族的 props 写（size = 插槽空间里的最长边），所以这里不定尺寸。
输出目录名是 prop_<键>，与家族 props[].model 的 <键> 对应；运行时由 Bestiary/Body/BestiaryProps.cs 经 BestiaryBodyAssets 读。

转角：Tripo 图生件已立正、只带立绘的偏航（第四、五批的输入图都是正面单件，正面已朝 Blender −Y），只有蒙眼布的结在正面，转 180° 让结落到脑后；
第五批白鸽的输入图是侧身朝左（头朝 −X），转 90° 让头朝前，挂法同小动物云雀（小动物朝 Unity +Z）。

用法（后台 Blender，必须带 --python-exit-code 1 并看 BODY_PASS）：
    D:/blender/blender.exe -b --python-exit-code 1 --python tools/bestiary_prop_mesh.py -- \
        --glb-dir ArtSource/Bestiary/tripo/glb_img --out-dir <工作目录> [--only prop_<键>]
第 2 步：python -X utf8 tools/bestiary_prop_pack.py --glb-dir ... --mesh-dir <同一工作目录>
"""

import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bestiary_body_mesh as bbm  # noqa: E402

BUDGET = 5000

# 模型 id → (GLB 文件名, 运动原型, 量哪一边, 米数, 三角面预算, 绕 Z 转几度)；一律 bounce（不切块）、最长边 1 米。
PROPS = {
    'prop_' + key: (stem, 'bounce', 'max', 1.0, BUDGET, turn)
    for key, stem, turn in (
        ('leaky_sparky_tool_pouch', '75_leaky_sparky_tool_pouch', 0),
        ('beekeeper_veil_hat', '76_beekeeper_veil_hat', 0),
        ('beekeeper_hive_box', '77_beekeeper_hive_box', 0),
        ('grain_thief_sack', '78_grain_thief_sack', 0),
        ('paddy_seedling_bundle', '79_paddy_seedling_bundle', 0),
        ('golden_hen_brass_crest', '80_golden_hen_brass_crest', 0),
        ('rancher_leather_vest', '81_rancher_leather_vest', 0),
        ('containment_riot_shield', '82_containment_riot_shield', 0),
        ('frostbitten_blanket', '83_frostbitten_blanket', 0),
        ('snowball_red_scarf', '84_snowball_red_scarf', 0),
        ('escort_tin_safe', '85_escort_tin_safe', 0),
        ('shell_picker_creel', '86_shell_picker_creel', 0),
        ('pearl_diver_net_bag', '87_pearl_diver_net_bag', 0),
        ('sluice_handwheel', '88_sluice_handwheel', 0),
        ('night_subject_blindfold', '89_night_subject_blindfold', 180),
        ('drowned_fishing_net', '90_drowned_fishing_net', 0),
        ('warden_door_chains', '91_warden_door_chains', 0),
        ('grass_pup_grass_stalk', '92_grass_pup_grass_stalk', 0),
        ('herd_wolf_collar', '93_herd_wolf_collar', 0),
        ('tide_hound_seaweed_barnacles', '94_tide_hound_seaweed_barnacles', 0),
        ('boxcar_bear_cinder_tarp', '95_boxcar_bear_cinder_tarp', 0),
        ('frozen_corpse_ice_shell', '96_frozen_corpse_ice_shell', 0),
        ('packing_spider_strapper', '97_packing_spider_strapper', 0),
        ('sweeper_spider_brush', '98_sweeper_spider_brush', 0),
        ('storm_spider_coil_antennas', '99_storm_spider_coil_antennas', 0),
        ('porter_wooden_crate', '100_porter_wooden_crate', 0),
        ('corpse_hooker_rain_hood', '101_corpse_hooker_rain_hood', 0),
        ('spitter_acid_sac', '102_spitter_acid_sac', 0),
        ('gz_mimic_crate', '105_gz_mimic_crate', 0),
        ('wh_mimic_cargo_box', '106_wh_mimic_cargo_box', 0),
        # 2026-12-02 第五批（107–139）：官方没有模型的物品、七个群系的拟态外壳、对照立绘补做的件
        ('kerosene_lantern', '107_kerosene_lantern', 0),
        ('railway_hand_lamp', '108_railway_hand_lamp', 0),
        ('platform_dead_lamp', '109_platform_dead_lamp', 0),
        ('fisher_pole_lantern', '110_fisher_pole_lantern', 0),
        ('night_guard_radio', '111_night_guard_radio', 0),
        ('sparky_cable_coil', '112_sparky_cable_coil', 0),
        ('rod_duck_copper_reel', '113_rod_duck_copper_reel', 0),
        ('static_torn_cables', '114_static_torn_cables', 0),
        ('escaped_restraints', '115_escaped_restraints', 0),
        ('packing_tape_roll', '116_packing_tape_roll', 0),
        ('newspaper_hat', '117_newspaper_hat', 0),
        ('golden_egg_clutch', '118_golden_egg_clutch', 0),
        ('golden_feathers', '119_golden_feathers', 0),
        ('sniper_binoculars', '120_sniper_binoculars', 0),
        ('frostbitten_kettle', '121_frostbitten_kettle', 0),
        ('sweeper_fuel_tank', '122_sweeper_fuel_tank', 0),
        ('beekeeper_honey_jar', '123_beekeeper_honey_jar', 0),
        ('ls_mimic_suitcase', '124_ls_mimic_suitcase', 0),
        ('fm_mimic_grain_chest', '125_fm_mimic_grain_chest', 0),
        ('tg_mimic_fish_crate', '126_tg_mimic_fish_crate', 0),
        ('jl_mimic_equipment_case', '127_jl_mimic_equipment_case', 0),
        ('ta_mimic_supply_crate', '128_ta_mimic_supply_crate', 0),
        ('sz_mimic_electric_box', '129_sz_mimic_electric_box', 0),
        ('si_mimic_cloud_box', '130_si_mimic_cloud_box', 0),
        ('scav_canvas_pack', '131_scav_canvas_pack', 0),
        ('slingshot_pebble_pouch', '132_slingshot_pebble_pouch', 0),
        ('white_dove', '133_white_dove', 90),
        ('lantern_duck_bedroll', '134_lantern_duck_bedroll', 0),
        ('ambusher_cardboard_box', '135_ambusher_cardboard_box', 0),
        ('drifter_rag_poncho', '136_drifter_rag_poncho', 0),
        ('puddle_lotus_leaf_hat', '137_puddle_lotus_leaf_hat', 0),
        ('foreman_hard_hat', '138_foreman_hard_hat', 0),
        ('shell_picker_scallop', '139_shell_picker_scallop', 0),
    )
}

if __name__ == '__main__':
    bbm.BODIES = PROPS
    bbm.main()
