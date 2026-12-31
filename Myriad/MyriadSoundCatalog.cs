// tools/myriad_sound_catalog.py 由 ArtSource/Myriad/Audio/clips.json 导出。
using System;
using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class MyriadSounds
    {
        private static IReadOnlyDictionary<string, Cue> BuildIndex()
        {
            var index = new Dictionary<string, Cue>(105, StringComparer.Ordinal);
            void Vibration(string id) { index.Add(id, new Cue { Silent = true }); }
            void Official(string id, string path, bool loop = false)
            {
                index.Add(id, new Cue { Event = path, Loop = loop, Seconds = 4f });
            }
            void Recording(string id, float seconds, bool loop, params string[] files)
            {
                index.Add(id, new Cue { Files = files, Loop = loop, Seconds = seconds });
            }
            Recording("D01", 4.5f, false, "d01_level_near.wav");
            Recording("D02", 4.5f, false, "d02_level_far.wav");
            Recording("D03", 3.65f, false, "d03_rush_near.wav");
            Recording("D04", 3.65f, false, "d04_rush_far.wav");
            Recording("D05", 4.5f, false, "d05_reverse_near.wav");
            Recording("D06", 4.5f, false, "d06_reverse_far.wav");
            Vibration("D07");
            Vibration("D08");
            Recording("D09", 1.15f, false, "d09_ready_one.wav");
            Recording("D10", 1.2f, false, "d10_ready_two.wav");
            Recording("D11", 1.7f, false, "d11_ready_three.wav");
            Recording("D12", 0.43f, false, "d12_command_token.wav");
            Recording("D13", 1.75f, false, "d13_command_strike.wav");
            Recording("D14", 1.75f, false, "d14_silence_bell.wav");
            Recording("D15", 3.35f, false, "d15_eaves_arrival.wav");
            Recording("D16", 1.6f, false, "d16_relief_beat.wav");
            Recording("R01", 1.63f, false, "r01_depart_near.wav");
            Recording("R02", 1.9f, false, "r02_depart_next.wav");
            Recording("R03", 0.58f, false, "r03_depart_far.wav");
            Recording("R04", 3f, false, "r04_slide_near.wav");
            Recording("R05", 3f, false, "r05_slide_next.wav");
            Recording("R06", 3f, false, "r06_slide_far.wav");
            Recording("R07", 2.38f, false, "r07_latch_near.wav");
            Recording("R08", 0.55f, false, "r08_latch_next.wav");
            Recording("R09", 0.65f, false, "r09_latch_far.wav");
            Recording("R10", 1.64f, false, "r10_flip_unlock.wav");
            Recording("R11", 1.6f, false, "r11_flip_wind.wav");
            Recording("R12", 0.48f, false, "r12_flip_dock.wav");
            Recording("R13", 3.84f, false, "r13_merge_lift.wav");
            Recording("R14", 2.15f, false, "r14_merge_lower.wav");
            Recording("R15", 0.67f, false, "r15_bridge_fold.wav");
            Recording("R16", 0.54f, false, "r16_bridge_meet.wav");
            Recording("R17", 1.45f, false, "r17_gate_drop.wav");
            Official("R18", "SFX/Actions/door_normal_open");
            Official("V01", "Char/Footstep/dash");
            Recording("V02", 1.07f, false, "v02_shaft_wind.wav");
            Recording("V03", 0.55f, false, "v03_land.wav", "v03_land_2.wav", "v03_land_3.wav");
            Recording("V04", 1.19f, false, "v04_rope_catch.wav");
            Recording("V05", 2.18f, false, "v05_lift_start.wav");
            Recording("V06", 2.4f, false, "v06_lift_stop.wav");
            Recording("V07", 0.39f, false, "v07_coin_out.wav");
            Recording("V08", 0.94f, false, "v08_coin_back.wav");
            Official("H01", "SFX/Actions/campfire_ignite");
            Official("H02", "SFX/Combat/Explosive/loop_fire", true);
            Recording("H03", 2.05f, false, "h03_drip.wav");
            Recording("H04", 1.35f, false, "h04_ladle.wav");
            Recording("H05", 0.43f, false, "h05_pot.wav");
            Recording("H06", 0.46f, false, "h06_shuttle.wav");
            Recording("H07", 0.61f, false, "h07_treadle.wav");
            Recording("H08", 2.47f, false, "h08_sparrow.wav");
            Recording("H09", 0.6f, false, "h09_wings.wav");
            Recording("H10", 5f, true, "h10_tea_loop.wav");
            Recording("H11", 0.6f, false, "h11_teacup.wav");
            Official("H12", "SFX/Map/open_chest_wood");
            Recording("H13", 0.35f, false, "h13_drawer_close.wav");
            Recording("H14", 0.4f, false, "h14_stone.wav", "h14_stone_2.wav", "h14_stone_3.wav");
            Recording("H15", 0.69f, false, "h15_stones_reset.wav");
            Recording("H16", 0.49f, false, "h16_abacus.wav");
            Recording("H17", 1.46f, false, "h17_stage_open.wav");
            Recording("H18", 1.21f, false, "h18_stage_end.wav");
            Recording("H19", 0.7f, false, "h19_cat_greet.wav");
            Recording("H20", 1.47f, false, "h20_cat_lead.wav");
            Official("W01", "SFX/Actions/machine_Toggle");
            Recording("W02", 7f, true, "w02_gear_loop.wav");
            Recording("W03", 2.53f, false, "w03_gear_brake.wav");
            Recording("W04", 0.85f, false, "w04_chain_up.wav");
            Recording("W05", 2.43f, false, "w05_chain_rattle.wav");
            Recording("W06", 3.9f, true, "w06_well_loop.wav");
            Recording("P01", 0.65f, false, "p01_watch_near.wav", "p01_watch_near_2.wav", "p01_watch_near_3.wav");
            Recording("P02", 0.6f, false, "p02_watch_next.wav", "p02_watch_next_2.wav", "p02_watch_next_3.wav");
            Recording("P03", 0.58f, false, "p03_watch_return.wav", "p03_watch_return_2.wav", "p03_watch_return_3.wav");
            Recording("P04", 1.75f, false, "p04_crank_begin.wav");
            Recording("P05", 6f, false, "p05_crank_work.wav");
            Recording("P06", 0.48f, false, "p06_crank_release.wav");
            Recording("P07", 0.65f, false, "p07_lantern_push.wav");
            Recording("P08", 0.92f, false, "p08_lantern_bridge.wav");
            Official("P09", "SFX/Combat/Hit/hit_solid");
            Recording("P10", 0.48f, false, "p10_joint.wav", "p10_joint_2.wav", "p10_joint_3.wav");
            Recording("P11", 0.56f, false, "p11_puppet_grip.wav");
            Recording("P12", 1.08f, false, "p12_tile_slip.wav");
            Recording("P13", 0.63f, false, "p13_paper_hole.wav", "p13_paper_hole_2.wav", "p13_paper_hole_3.wav");
            Recording("P14", 0.62f, false, "p14_paper_shake.wav");
            Official("B01", "SFX/Combat/Melee/attack_wood_heavy");
            Recording("B02", 0.58f, false, "b02_mallet_second.wav");
            Recording("B03", 0.76f, false, "b03_panel_unlock.wav");
            Recording("B04", 0.73f, false, "b04_panel_fall.wav");
            Recording("B05", 0.94f, false, "b05_wall_strike.wav");
            Recording("B06", 0.56f, false, "b06_shadow_raise.wav");
            Recording("B07", 0.69f, false, "b07_shadow_strike.wav");
            Recording("B08", 0.67f, false, "b08_drawer_spring.wav");
            Official("B09", "SFX/Combat/Explosive/explode_fire");
            Official("B10", "SFX/Combat/Explosive/explode_poison");
            Official("B11", "SFX/Combat/Bullet/flyby");
            Official("B12", "SFX/Combat/Explosive/explode_smoke");
            Official("B13", "SFX/Combat/Explosive/tripwireTrigger");
            Recording("B14", 0.41f, false, "b14_abacus_one.wav", "b14_abacus_one_2.wav", "b14_abacus_one_3.wav");
            Recording("B15", 0.32f, false, "b15_abacus_seven.wav");
            Official("E01", "SFX/Combat/Bullet/flyby");
            Official("E02", "SFX/Combat/Bullet/flyby");
            Recording("E03", 1.49f, false, "e03_imprint.wav");
            Recording("E04", 1.98f, false, "e04_stagger.wav");
            Recording("E05", 1.14f, false, "e05_exchange.wav");
            Recording("E06", 1.32f, false, "e06_bell.wav");
            Recording("E07", 1.32f, false, "e06_bell.wav");
            Official("E08", "SFX/Combat/Explosive/tripwireTrigger");
            return new System.Collections.ObjectModel.ReadOnlyDictionary<string, Cue>(index);
        }
    }
}
