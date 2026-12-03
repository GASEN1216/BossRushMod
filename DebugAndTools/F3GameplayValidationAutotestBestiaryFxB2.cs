#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryFxB2.cs - 百兽志全自动验收里 FX-B2「巢穴主、世界事件、Boss 登场、小动物与钓鱼、常驻特效、水墨横幅」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（阶段 fxb2_fx，步骤 id BEST_AUTO_FXB2_，清单 M_BESTIARY_70）：
//   动词
//     fxb2_fx:<特效 id>[:<变体>]          在主角前方 3 米演一次 FX-B2 的一次性特效；同一帧前后比对新出现的粒子系统与灯（照 pc2_fx）。
//                                          巢穴主 lair_<家族> 的变体 entrance / phase / fall（默认 entrance）；critter_startle 的
//                                          normal / golden；critter_crownworm_burrow 的 up / down
//     fxb2_persist:<特效 id>:<on|off>     常驻特效挂到一个空物体（BossRush_FxB2Dummy，挪进当前关卡的场景，离图跟着卸）上，或按玩法的收法收掉：
//                                          lair_presence（巢穴主在场：拴绳边界 + 岚化光环 + 走近演登场；off = Detach）、
//                                          boss_storm_aura（地图版 Boss 岚潮光环；off = 玩法侧给的「倒下了」变真）、
//                                          critter_golden（金色小动物光点；off = 小动物的根销毁）、storm_taint_body（岚染贴身含眼光；off = Release）
//     fxb2_mark                           记下 FX-B2 各演出计数、水墨横幅演过几句、小动物受惊数（fxb2_count 与 fxb2_banner 从这里比）
//     fxb2_banner_show                    记一次 mark，再出一句水墨横幅（岚潮那一句，按当前语言）
//     fxb2_banner_hold:<on|off>           当作暂停 / 官方界面挡着（BestiaryFxInkBanner.DevHoldHidden），on 记下这一刻演到第几秒
//   断言（只读）
//     fxb2_fx:<特效 id>[:<变体>]          这一次有粒子爆发，粒子上限之和与灯数不超过预算表 BestiaryFxB2FxBudgets（与特效登记表同数）
//     fxb2_persist:<特效 id>:<on|off>     on：建出来、挂对、在画、粒子上限不超预算、没有灯；off：收干净（销毁或回池），空物体也没了
//     fxb2_count:<计数项>:<n>             自上次 fxb2_mark 这一项正好演了 n 次（走真实玩法触发）；CritterStartle 要与小动物受惊数同数
//                                          （受惊数没涨记 SKIP：上游没惊动，不算特效的错）
//     fxb2_cloud:<on|off>[:full]          岚潮后天边云光：on 建着、没在淡出、浓度不超上限（full 另要已淡入到呼吸区间）；off 场上没有
//     fxb2_banner:<shown|hidden|gone>     shown：自 mark 只演了一句、正在画、已显出；hidden：挡着时不画、计时停住；
//                                          gone：淡完自毁、没有排着的，演的秒数（挡着的不算）= 起 + 承 + 收
//     fxb2_clean                          回基地后：巢穴主在场、岚化光环、金色光点、岚染贴身、云光、横幅都不在场上，空物体都没了，挡着的开关已放开
// 写入纪律：会动场上状态的五个动词第一句过 AutotestWriteAllowed；断言只读。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>fxb2_fx 演在主角前方多远（米）；常驻特效的空物体放多远。</summary>
        private const float BestiaryFxB2Ahead = 3f, BestiaryFxB2PersistAhead = 5f;
        /// <summary>巢穴主在场：圈心在主角前方 20 米、拴绳半径 20 米（主角正踩在边界上，巢穴主在 22 米的登场距离以内）。</summary>
        private const float BestiaryFxB2LairAhead = 20f, BestiaryFxB2LairLeash = 20f;
        private const string BestiaryFxB2DummyName = "BossRush_FxB2Dummy";
        /// <summary>巢穴主在场用哪只家族演登场（农场镇自己的巢穴主）。</summary>
        private const string BestiaryFxB2LairFamily = "fm_lair_haystack";
        /// <summary>横幅演的秒数与起 + 承 + 收差多少算按时（帧长与 0.05 秒的单帧上限）。</summary>
        private const float BestiaryFxB2BannerEarly = 0.06f, BestiaryFxB2BannerLate = 0.2f;

        /// <summary>
        /// FX-B2 的特效：粒子上限之和与灯数，和 Assets/Data/BestiaryFxManifest.json 的 particles / lights 同数
        /// （BestiaryFxManifestGuard 逐条比对）。一次性的按 fxb2_fx 判，常驻的（最后六条）按 fxb2_persist 读各自的上限。
        /// </summary>
        private static readonly BestiaryFxB2FxBudget[] BestiaryFxB2FxBudgets =
        {
            new BestiaryFxB2FxBudget("lair_gz_lair_rustslime", 47, 0),
            new BestiaryFxB2FxBudget("lair_wh_lair_stackworm", 47, 0),
            new BestiaryFxB2FxBudget("lair_ls_lair_coalgolem", 47, 0),
            new BestiaryFxB2FxBudget("lair_fm_lair_haystack", 47, 0),
            new BestiaryFxB2FxBudget("lair_tg_lair_mudeel", 47, 0),
            new BestiaryFxB2FxBudget("lair_jl_lair_vat", 47, 0),
            new BestiaryFxB2FxBudget("lair_ta_lair_iceworm", 47, 0),
            new BestiaryFxB2FxBudget("lair_sz_lair_thundercloud", 47, 0),
            new BestiaryFxB2FxBudget("lair_si_lair_floatstone", 47, 0),
            new BestiaryFxB2FxBudget("event_red_moon_start", 26, 0),
            new BestiaryFxB2FxBudget("event_red_moon_end", 17, 0),
            new BestiaryFxB2FxBudget("event_horde_start", 21, 0),
            new BestiaryFxB2FxBudget("event_horde_end", 19, 0),
            new BestiaryFxB2FxBudget("event_scout_escaped", 19, 1),
            new BestiaryFxB2FxBudget("event_hunters_arrive", 12, 0),
            new BestiaryFxB2FxBudget("event_fishing_nothing", 7, 0),
            new BestiaryFxB2FxBudget("boss_entrance_dragon_descendant", 48, 1),
            new BestiaryFxB2FxBudget("boss_entrance_dragon_king", 45, 1),
            new BestiaryFxB2FxBudget("boss_entrance_phantom_witch", 23, 0),
            new BestiaryFxB2FxBudget("critter_startle", 13, 0),
            new BestiaryFxB2FxBudget("critter_crownworm_burrow", 9, 0),
            new BestiaryFxB2FxBudget("fishing_champion_rise", 38, 0),
            new BestiaryFxB2FxBudget("blueprint_drop", 4, 0),
            new BestiaryFxB2FxBudget("lair_presence", 8, 0),
            new BestiaryFxB2FxBudget("boss_storm_aura", 24, 0),
            new BestiaryFxB2FxBudget("critter_golden", 6, 0),
            new BestiaryFxB2FxBudget("storm_taint_body", 12, 0),
            new BestiaryFxB2FxBudget("surge_after_cloud", 0, 0),
            new BestiaryFxB2FxBudget("ink_banner", 0, 0),
        };

        private struct BestiaryFxB2FxBudget
        {
            internal readonly string Id;
            internal readonly int Particles, Lights;

            internal BestiaryFxB2FxBudget(string id, int particles, int lights)
            {
                Id = id;
                Particles = particles;
                Lights = lights;
            }
        }

        /// <summary>一次 fxb2_fx 的读数。</summary>
        private sealed class BestiaryFxB2Shot
        {
            internal int Bursts, Particles, Lights;
        }

        /// <summary>一份 fxb2_persist 挂上的常驻特效：空物体、玩法侧的键、特效本体（巢穴主在场另记它的光环）。</summary>
        private sealed class BestiaryFxB2Live
        {
            internal string Id;
            internal GameObject Dummy;
            internal readonly object Owner = new object();
            internal Component Fx;
            internal BestiaryFxStormAura Aura;
            internal bool Gone, Off;
            internal int BossAurasBefore;
        }

        /// <summary>fxb2_mark 记下的读数。</summary>
        private sealed class BestiaryFxB2Marks
        {
            internal readonly int[] Counts = new int[(int)BestiaryFxB2Count.Total];
            internal int Banners, Fled = -1;
        }

        private AutotestRun _bestiaryFxB2Run;
        private readonly Dictionary<string, BestiaryFxB2Shot> _bestiaryFxB2Shots = new Dictionary<string, BestiaryFxB2Shot>(StringComparer.Ordinal);
        private readonly Dictionary<string, BestiaryFxB2Live> _bestiaryFxB2Live = new Dictionary<string, BestiaryFxB2Live>(StringComparer.Ordinal);
        private BestiaryFxB2Marks _bestiaryFxB2Mark;
        /// <summary>fxb2_banner_hold:on 那一刻横幅演到第几秒（没挡着为 -1）。</summary>
        private float _bestiaryFxB2HoldAge = -1f;

        /// <summary>换了一轮就清掉上一轮的读数（断言也调，只清引用）。</summary>
        private void BestiaryFxB2Own()
        {
            if (ReferenceEquals(_bestiaryFxB2Run, _autotest)) return;
            _bestiaryFxB2Run = _autotest;
            _bestiaryFxB2Shots.Clear();
            _bestiaryFxB2Live.Clear();
            _bestiaryFxB2Mark = null;
            _bestiaryFxB2HoldAge = -1f;
        }

        /// <summary>动词用：换了一轮先收掉上一轮没收的空物体、放开挡横幅的开关（上一轮中途停下时会留着），再清读数。</summary>
        private void BestiaryFxB2OwnForWrite()
        {
            if (ReferenceEquals(_bestiaryFxB2Run, _autotest)) return;
            foreach (BestiaryFxB2Live live in _bestiaryFxB2Live.Values) BestiaryFxB2Drop(live);
            BestiaryFxInkBanner.DevHoldHidden = false;
            BestiaryFxB2Own();
        }

        #region 动词（会动场上状态的第一句过写入门）

        /// <summary>fxb2_fx:&lt;特效 id&gt;[:&lt;变体&gt;]：在主角前方演一次，同一帧前后比对新出现的粒子与灯（一次性特效当帧就建好、激活）。</summary>
        private void BestiaryFxB2Play(F3AutotestStepRecord record, string id, string variant)
        {
            string key = BestiaryFxB2Key(id, variant), label = "action:fxb2_fx:" + key, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryFxB2OwnForWrite();
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); return; }
            Vector3 forward, at;
            if (!BestiaryTryFxStage(record, player, BestiaryFxB2Ahead, out forward, out at))
            { AutotestFail(record, label, "no_clear_fx_ground", id, true); return; }
            Vector3 feet = player.transform.position;
            var systems = new HashSet<int>();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
                if (ps != null) systems.Add(ps.GetInstanceID());
            var lights = new HashSet<int>();
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null) lights.Add(light.GetInstanceID());
            string why = BestiaryFxB2Fire(id, variant, feet, forward, at);
            if (why != null) { AutotestFail(record, label, why, key, true); return; }
            var shot = new BestiaryFxB2Shot();
            foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
            {
                if (ps == null || systems.Contains(ps.GetInstanceID())) continue;
                shot.Bursts++;
                shot.Particles += ps.main.maxParticles;
            }
            foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                if (light != null && !lights.Contains(light.GetInstanceID())) shot.Lights++;
            _bestiaryFxB2Shots[key] = shot;
            record.Notes.Add("fxb2_fx:" + key + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + ",lights=" + shot.Lights);
        }

        /// <summary>按特效 id 调特效库的入口（与玩法里的调用同一个函数）；不认得返回原因。</summary>
        private static string BestiaryFxB2Fire(string id, string variant, Vector3 feet, Vector3 forward, Vector3 at)
        {
            if (id.StartsWith("lair_", StringComparison.Ordinal) && id != "lair_presence")
            {
                BestiaryLairBeat beat;
                if (variant.Length == 0 || variant == "entrance") beat = BestiaryLairBeat.Entrance;
                else if (variant == "phase") beat = BestiaryLairBeat.Phase;
                else if (variant == "fall") beat = BestiaryLairBeat.Fall;
                else return "lair_beat_must_be_entrance_phase_or_fall";
                return BestiaryAbilityFx.PlayLairBeat(id.Substring(5), at, beat, BestiaryFxLairPresence.BossScale) ? null : "lair_family_unknown";
            }
            switch (id)
            {
                case "event_red_moon_start": BestiaryAbilityFx.RedMoonOpen(at); return null;
                case "event_red_moon_end": BestiaryAbilityFx.RedMoonClose(at); return null;
                case "event_horde_start": BestiaryAbilityFx.HordeOpen(feet + forward * 8f, feet); return null;
                case "event_horde_end": BestiaryAbilityFx.HordeClose(at); return null;
                case "event_scout_escaped": BestiaryAbilityFx.ScoutEscape(feet + forward * 6f, feet); return null;
                case "event_hunters_arrive": BestiaryAbilityFx.HuntersArrive(at); return null;
                case "event_fishing_nothing": BestiaryAbilityFx.FishingEmpty(at); return null;
                case "boss_entrance_dragon_descendant":
                    return BestiaryAbilityFx.PlayBossEntrance(MapBossIds.DragonDescendant, at, -forward) ? null : "boss_entrance_not_played";
                case "boss_entrance_dragon_king":
                    return BestiaryAbilityFx.PlayBossEntrance(MapBossIds.DragonKing, at, -forward) ? null : "boss_entrance_not_played";
                case "boss_entrance_phantom_witch":
                    return BestiaryAbilityFx.PlayBossEntrance(MapBossIds.PhantomWitch, at, -forward) ? null : "boss_entrance_not_played";
                case "critter_startle":
                    if (variant.Length > 0 && variant != "normal" && variant != "golden") return "startle_variant_must_be_normal_or_golden";
                    BestiaryAbilityFx.CritterStartle(at, forward, variant == "golden");
                    return null;
                case "critter_crownworm_burrow":
                    if (variant.Length > 0 && variant != "up" && variant != "down") return "burrow_variant_must_be_up_or_down";
                    BestiaryAbilityFx.CrownwormBurrow(at, variant != "down");
                    return null;
                case "fishing_champion_rise": BestiaryAbilityFx.ChampionRise(at, at + forward * 2f); return null;
                case "blueprint_drop": BestiaryAbilityFx.BlueprintWisp(at); return null;
            }
            return "fx_not_in_fxb2_table";
        }

        /// <summary>fxb2_persist:&lt;特效 id&gt;:&lt;on|off&gt;：挂上一份常驻特效，或按玩法的收法收掉（见文件头）。</summary>
        private IEnumerator BestiaryFxB2Persist(F3AutotestStepRecord record, string id, string mode)
        {
            string label = "action:fxb2_persist:" + id + ":" + mode, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFxB2OwnForWrite();
            if (mode != "on" && mode != "off") { AutotestFail(record, label, "mode_must_be_on_or_off", mode, true); yield break; }
            if (!BestiaryFxB2IsPersistent(id)) { AutotestFail(record, label, "fx_not_persistent", id, true); yield break; }
            BestiaryFxB2Live live;
            _bestiaryFxB2Live.TryGetValue(id, out live);
            if (mode == "off")
            {
                if (live == null || live.Off) { AutotestFail(record, label, "persist_not_on", id, true); yield break; }
                live.Off = true;
                if (id == "lair_presence") BestiaryFxLairPresence.Detach(live.Owner);
                else if (id == "boss_storm_aura")
                {
                    // 玩法侧给的「倒下了」变真：光环下一帧自己停发射、走完余韵再销毁；等两帧再拆空物体，确保走的是这条路。
                    live.Gone = true;
                    yield return null;
                    yield return null;
                }
                else if (id == "storm_taint_body")
                {
                    BestiaryFxStormTaint taint = live.Fx as BestiaryFxStormTaint;
                    if (taint != null && live.Dummy != null) taint.Release(live.Dummy.transform);
                }
                // 金色光点挂在小动物的根下面：根销毁时跟着走（玩法里小动物被打倒、离图都是这条路）。
                if (live.Dummy != null) UnityEngine.Object.Destroy(live.Dummy);
                record.Notes.Add("fxb2_persist:" + id + ":off");
                yield break;
            }
            if (live != null) BestiaryFxB2Drop(live);
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            Vector3 forward = BestiaryFxB2Forward(player);
            Vector3 feet = player.transform.position;
            live = new BestiaryFxB2Live { Id = id };
            _bestiaryFxB2Live[id] = live;
            if (id == "lair_presence")
            {
                Vector3 center = feet + forward * BestiaryFxB2LairAhead;
                live.Dummy = BestiaryFxB2NewDummy(center);
                BestiaryFxLairPresence presence = BestiaryFxLairPresence.Attach(live.Owner, live.Dummy.transform, BestiaryFxB2LairFamily, true, center, BestiaryFxB2LairLeash);
                live.Fx = presence;
                if (presence != null)
                {
                    live.Aura = presence.Aura;
                    BestiaryFxLairPresence.Track(live.Owner, 1f, player.transform);
                }
            }
            else
            {
                live.Dummy = BestiaryFxB2NewDummy(feet + forward * BestiaryFxB2PersistAhead);
                if (id == "boss_storm_aura")
                {
                    live.BossAurasBefore = BestiaryFxStormAura.BossAuras;
                    BestiaryFxB2Live owner = live;
                    live.Fx = BestiaryFxStormAura.AttachBoss(live.Dummy.transform, MapBossIds.DragonKing, player.transform, () => owner.Gone);
                }
                else if (id == "critter_golden") live.Fx = BestiaryFxCritterGleam.Attach(live.Dummy.transform, player.transform);
                else live.Fx = BestiaryFxStormTaint.Attach(live.Dummy.transform, player.transform);
            }
            record.Notes.Add("fxb2_persist:" + id + ":on,built=" + (live.Fx != null) + ",dummy_scene=" + live.Dummy.scene.name);
            if (live.Fx == null) AutotestFail(record, label, "persist_not_built", id, false);
        }

        /// <summary>fxb2_mark：记下各演出计数、横幅演过几句、小动物受惊数。</summary>
        private void BestiaryFxB2Mark(F3AutotestStepRecord record)
        {
            const string label = "action:fxb2_mark";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryFxB2OwnForWrite();
            BestiaryFxB2Marks mark = BestiaryFxB2TakeMark();
            record.Notes.Add("fxb2_mark:total=" + BestiaryFxB2Sum(mark.Counts) + ",banners=" + mark.Banners + ",fled=" + mark.Fled);
        }

        /// <summary>fxb2_banner_show：记一次 mark，再出一句水墨横幅（岚潮那一句，按当前语言解析）。</summary>
        private void BestiaryFxB2BannerShow(F3AutotestStepRecord record)
        {
            const string label = "action:fxb2_banner_show";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryFxB2OwnForWrite();
            if (BestiaryFxInkBanner.Current != null)
            {
                AutotestFail(record, label, "banner_already_showing", BestiaryFxInkBanner.LastText, true);
                return;
            }
            BestiaryFxB2TakeMark();
            BestiaryFxInkBanner.Show(L10n.T(StormSurgeRuntime.BannerCN, StormSurgeRuntime.BannerEN));
            record.Notes.Add("fxb2_banner_show:shown=" + BestiaryFxInkBanner.ShownCount + ",current=" + (BestiaryFxInkBanner.Current != null));
            if (BestiaryFxInkBanner.Current == null) AutotestFail(record, label, "banner_not_opened", null, false);
        }

        /// <summary>fxb2_banner_hold:&lt;on|off&gt;：当作暂停 / 官方界面挡着；on 记下这一刻横幅演到第几秒。</summary>
        private void BestiaryFxB2BannerHold(F3AutotestStepRecord record, string mode)
        {
            string label = "action:fxb2_banner_hold:" + mode, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryFxB2OwnForWrite();
            if (mode != "on" && mode != "off") { AutotestFail(record, label, "mode_must_be_on_or_off", mode, true); return; }
            BestiaryFxInkBanner banner = BestiaryFxInkBanner.Current;
            BestiaryFxInkBanner.DevHoldHidden = mode == "on";
            _bestiaryFxB2HoldAge = mode == "on" && banner != null ? banner.Age : -1f;
            record.Notes.Add("fxb2_banner_hold:" + mode + ",age=" + BestiaryFxB2F(banner != null ? banner.Age : -1f));
            if (mode == "on" && banner == null) AutotestFail(record, label, "banner_not_showing", null, false);
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryFxB2Assert(string label, string[] args)
        {
            BestiaryFxB2Own();
            switch (Arg(args, 0))
            {
                case "fxb2_fx": return BestiaryFxB2AssertFx(label, Arg(args, 1), Arg(args, 2));
                case "fxb2_persist": return BestiaryFxB2AssertPersist(label, Arg(args, 1), Arg(args, 2));
                case "fxb2_count": return BestiaryFxB2AssertCount(label, Arg(args, 1), ArgInt(args, 2, 1));
                case "fxb2_cloud": return BestiaryFxB2AssertCloud(label, Arg(args, 1), Arg(args, 2));
                case "fxb2_banner": return BestiaryFxB2AssertBanner(label, Arg(args, 1));
                case "fxb2_clean": return BestiaryFxB2AssertClean(label);
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        /// <summary>fxb2_fx:&lt;特效 id&gt;[:&lt;变体&gt;]：这一次有粒子爆发，粒子上限之和与灯数不超过预算表。</summary>
        private F3AutotestAssertion BestiaryFxB2AssertFx(string label, string id, string variant)
        {
            BestiaryFxB2FxBudget budget;
            if (!BestiaryFxB2BudgetOf(id, out budget) || BestiaryFxB2IsPersistent(id) || id == "surge_after_cloud" || id == "ink_banner")
                return AutotestAssertion(label, "FAIL", "fx_not_in_fxb2_table", id);
            string key = BestiaryFxB2Key(id, variant);
            BestiaryFxB2Shot shot;
            if (!_bestiaryFxB2Shots.TryGetValue(key, out shot)) return AutotestAssertion(label, "FAIL", "fx_not_played", key);
            string metrics = "fx=" + key + ",bursts=" + shot.Bursts + ",particles=" + shot.Particles + "(max " + budget.Particles + "),lights=" + shot.Lights
                + "(max " + budget.Lights + ")";
            string why = shot.Bursts == 0 ? "fx_no_burst" : shot.Particles > budget.Particles ? "fx_over_particle_budget" : shot.Lights > budget.Lights ? "fx_over_light_budget" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>fxb2_persist:&lt;特效 id&gt;:&lt;on|off&gt;：on 建出来、挂对、在画、不超上限、没有灯；off 收干净。</summary>
        private F3AutotestAssertion BestiaryFxB2AssertPersist(string label, string id, string mode)
        {
            BestiaryFxB2FxBudget budget;
            if (!BestiaryFxB2IsPersistent(id) || !BestiaryFxB2BudgetOf(id, out budget)) return AutotestAssertion(label, "FAIL", "fx_not_persistent", id);
            BestiaryFxB2Live live;
            if (!_bestiaryFxB2Live.TryGetValue(id, out live)) return AutotestAssertion(label, "FAIL", "persist_never_on", id);
            if (mode == "off") return BestiaryFxB2AssertOff(label, live);
            if (mode != "on") return AutotestAssertion(label, "FAIL", "mode_must_be_on_or_off", mode);
            if (live.Off) return AutotestAssertion(label, "FAIL", "persist_already_off", id);
            Transform dummy = live.Dummy != null ? live.Dummy.transform : null;
            string metrics, why;
            if (id == "lair_presence")
            {
                BestiaryFxLairPresence fx = live.Fx as BestiaryFxLairPresence;
                BestiaryFxB2FxBudget aura;
                BestiaryFxB2BudgetOf("boss_storm_aura", out aura);
                if (fx == null) return AutotestAssertion(label, "FAIL", "lair_presence_not_built", "live=" + BestiaryFxLairPresence.Live);
                int lights = BestiaryFxB2Lights(fx) + (fx.Aura != null ? BestiaryFxB2Lights(fx.Aura) : 0);
                int auraCap = fx.Aura != null ? fx.Aura.ParticleCap : 0;
                metrics = "family=" + fx.Family + ",revealed=" + fx.Revealed + ",border=" + BestiaryFxB2F(fx.BorderAlpha) + ",rim_cap=" + fx.ParticleCap
                    + "(max " + budget.Particles + "),aura=" + (fx.Aura != null) + ",aura_cap=" + auraCap + "(max " + aura.Particles + "),lights=" + lights
                    + ",live=" + BestiaryFxLairPresence.Live + ",built=" + BestiaryFxLairPresence.Built;
                why = !fx.Revealed ? "lair_entrance_not_revealed" : fx.BorderAlpha < 0.5f ? "lair_border_not_drawn"
                    : fx.ParticleCap <= 0 || fx.ParticleCap > budget.Particles ? "lair_rim_particle_cap"
                    : fx.Aura == null ? "lair_storm_aura_missing" : auraCap <= 0 || auraCap > aura.Particles ? "lair_storm_aura_particle_cap"
                    : lights > budget.Lights ? "lair_presence_has_light" : null;
            }
            else if (id == "boss_storm_aura")
            {
                BestiaryFxStormAura fx = live.Fx as BestiaryFxStormAura;
                if (fx == null) return AutotestAssertion(label, "FAIL", "boss_storm_aura_not_built", "live=" + BestiaryFxStormAura.Live);
                int lights = BestiaryFxB2Lights(fx), boss = BestiaryFxStormAura.BossAuras - live.BossAurasBefore;
                metrics = "on_boss=" + (dummy != null && fx.Target == dummy) + ",shown=" + fx.Shown + ",draining=" + fx.Draining + ",cap=" + fx.ParticleCap
                    + "(max " + budget.Particles + "),lights=" + lights + ",boss_auras=+" + boss + ",live=" + BestiaryFxStormAura.Live;
                why = dummy == null || fx.Target != dummy ? "aura_not_on_boss" : fx.Draining ? "aura_draining" : !fx.Shown ? "aura_hidden_when_near"
                    : fx.ParticleCap <= 0 || fx.ParticleCap > budget.Particles ? "aura_particle_cap" : lights > budget.Lights ? "aura_has_light"
                    : boss != 1 ? "aura_not_counted_as_map_boss" : null;
            }
            else if (id == "critter_golden")
            {
                BestiaryFxCritterGleam fx = live.Fx as BestiaryFxCritterGleam;
                if (fx == null) return AutotestAssertion(label, "FAIL", "critter_gleam_not_built", "live=" + BestiaryFxCritterGleam.Live);
                int lights = BestiaryFxB2Lights(fx);
                metrics = "on_host=" + (dummy != null && fx.Host == dummy) + ",child=" + (dummy != null && fx.transform.parent == dummy) + ",shown=" + fx.Shown
                    + ",cap=" + fx.ParticleCap + "(max " + budget.Particles + "),lights=" + lights + ",live=" + BestiaryFxCritterGleam.Live;
                why = dummy == null || fx.Host != dummy || fx.transform.parent != dummy ? "gleam_not_under_critter" : !fx.Shown ? "gleam_hidden_when_near"
                    : fx.ParticleCap <= 0 || fx.ParticleCap > budget.Particles ? "gleam_particle_cap" : lights > budget.Lights ? "gleam_has_light" : null;
            }
            else
            {
                BestiaryFxStormTaint fx = live.Fx as BestiaryFxStormTaint;
                if (fx == null) return AutotestAssertion(label, "FAIL", "storm_taint_not_built", "live=" + BestiaryFxStormTaint.Live);
                int lights = BestiaryFxB2Lights(fx);
                metrics = "on_target=" + (dummy != null && fx.Target == dummy) + ",shown=" + fx.Shown + ",held=" + fx.Held + ",eyes=" + fx.HasEyes
                    + ",cap=" + fx.ParticleCap + "(max " + budget.Particles + "),lights=" + lights + ",live=" + BestiaryFxStormTaint.Live;
                why = dummy == null || fx.Target != dummy ? "taint_not_on_target" : !fx.Shown ? "taint_hidden_when_near" : !fx.HasEyes ? "taint_eye_glow_missing"
                    : fx.ParticleCap <= 0 || fx.ParticleCap > budget.Particles ? "taint_particle_cap" : lights > budget.Lights ? "taint_has_light" : null;
            }
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>off：特效本体销毁（岚染贴身回池也算），巢穴主在场带的光环也没了，空物体已拆。</summary>
        private static F3AutotestAssertion BestiaryFxB2AssertOff(string label, BestiaryFxB2Live live)
        {
            if (!live.Off) return AutotestAssertion(label, "FAIL", "persist_not_turned_off", live.Id);
            Component fx = live.Fx;
            bool destroyed = fx == null, parked = false;
            BestiaryFxStormTaint taint = destroyed ? null : fx as BestiaryFxStormTaint;
            if (taint != null) parked = taint.Target == null && !taint.gameObject.activeSelf;
            bool auraGone = live.Aura == null, dummyGone = live.Dummy == null;
            string metrics = "fx=" + live.Id + ",destroyed=" + destroyed + ",parked=" + parked + ",aura_gone=" + auraGone + ",dummy_gone=" + dummyGone
                + ",presence_live=" + BestiaryFxLairPresence.Live + ",aura_live=" + BestiaryFxStormAura.Live + ",gleam_live=" + BestiaryFxCritterGleam.Live
                + ",taint_live=" + BestiaryFxStormTaint.Live + ",taint_pooled=" + BestiaryFxStormTaint.Pooled;
            string why = !(destroyed || parked) ? "persist_left_on_field" : !auraGone ? "lair_storm_aura_left_on_field" : !dummyGone ? "dummy_left" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>fxb2_count:&lt;计数项&gt;:&lt;n&gt;：自上次 fxb2_mark 这一项正好演了 n 次（受惊另与小动物受惊数比）。</summary>
        private F3AutotestAssertion BestiaryFxB2AssertCount(string label, string name, int n)
        {
            BestiaryFxB2Count which;
            if (!Enum.TryParse(name, false, out which) || which == BestiaryFxB2Count.Total || !Enum.IsDefined(typeof(BestiaryFxB2Count), which))
                return AutotestAssertion(label, "FAIL", "count_name_unknown", name);
            BestiaryFxB2Marks mark = _bestiaryFxB2Mark;
            if (mark == null) return AutotestAssertion(label, "FAIL", "not_marked", name);
            int delta = BestiaryAbilityFx.Fxb2CountOf(which) - mark.Counts[(int)which];
            string metrics = "count=" + name + ",delta=" + delta + "(want " + n + ")";
            if (which == BestiaryFxB2Count.CritterStartle)
            {
                BestiaryCritterRuntime critters = BestiaryP9Critters();
                int fled = critters != null && mark.Fled >= 0 ? critters.Fled - mark.Fled : -1;
                metrics += ",fled=+" + fled;
                if (fled == 0) return AutotestAssertion(label, "SKIP", "critter_not_startled_upstream", metrics);
                string startle = delta < n ? "startle_fx_missing" : fled > 0 && delta != fled ? "startle_fx_not_once_per_flee" : null;
                return AutotestBool(label, startle == null, startle, metrics);
            }
            return AutotestBool(label, delta == n, delta < n ? "fx_count_missing" : "fx_count_too_many", metrics);
        }

        /// <summary>fxb2_cloud:&lt;on|off&gt;[:full]：岚潮后天边云光在不在、浓度在不在区间。</summary>
        private static F3AutotestAssertion BestiaryFxB2AssertCloud(string label, string mode, string full)
        {
            BestiaryFxSurgeCloud cloud = BestiaryFxSurgeCloud.Current;
            Canvas canvas = cloud != null ? cloud.GetComponent<Canvas>() : null;
            float glow = cloud != null ? cloud.GlowAlpha : 0f;
            string metrics = "after_flip=" + StormSurgeState.AfterFlip + ",current=" + (cloud != null) + ",active=" + BestiaryFxSurgeCloud.Active
                + ",fading=" + (cloud != null && cloud.Fading) + ",canvas=" + (canvas != null && canvas.enabled) + ",glow=" + BestiaryFxB2F(glow)
                + "(" + BestiaryFxB2F(BestiaryFxSurgeCloud.GlowLow) + "-" + BestiaryFxB2F(BestiaryFxSurgeCloud.GlowHigh) + "),built=" + BestiaryFxSurgeCloud.Built;
            if (mode == "off") return AutotestBool(label, cloud == null, "surge_cloud_left_on", metrics);
            if (mode != "on") return AutotestAssertion(label, "FAIL", "mode_must_be_on_or_off", mode);
            string why = !StormSurgeState.AfterFlip ? "not_after_flip" : cloud == null ? "surge_cloud_missing" : !BestiaryFxSurgeCloud.Active ? "surge_cloud_fading"
                : glow > BestiaryFxSurgeCloud.GlowHigh + 0.005f ? "surge_cloud_too_bright"
                : full == "full" && glow < BestiaryFxSurgeCloud.GlowLow - 0.005f ? "surge_cloud_not_faded_in" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>fxb2_banner:&lt;shown|hidden|gone&gt;：自 mark 只演一句、在画；挡着时不画、计时停住；淡完、按时（见文件头）。</summary>
        private F3AutotestAssertion BestiaryFxB2AssertBanner(string label, string mode)
        {
            BestiaryFxB2Marks mark = _bestiaryFxB2Mark;
            if (mark == null) return AutotestAssertion(label, "FAIL", "not_marked", mode);
            BestiaryFxInkBanner banner = BestiaryFxInkBanner.Current;
            int shown = BestiaryFxInkBanner.ShownCount - mark.Banners;
            float total = BestiaryFxInkBanner.TotalSeconds, last = BestiaryFxInkBanner.LastSeconds;
            string metrics = "mode=" + mode + ",shown=+" + shown + ",current=" + (banner != null) + ",visible=" + (banner != null && banner.CanvasVisible)
                + ",age=" + BestiaryFxB2F(banner != null ? banner.Age : -1f) + ",alpha=" + BestiaryFxB2F(banner != null ? banner.Alpha : -1f)
                + ",pending=" + BestiaryFxInkBanner.Pending + ",dropped=" + BestiaryFxInkBanner.Dropped + ",last_seconds=" + BestiaryFxB2F(last)
                + "(want " + BestiaryFxB2F(total) + "),hold=" + BestiaryFxInkBanner.DevHoldHidden + ",hold_age=" + BestiaryFxB2F(_bestiaryFxB2HoldAge)
                + ",paused=" + BossRushUI.IsGamePaused() + ",hud_hidden=" + BossRushUI.IsOfficialHudHidden() + ",text=" + BestiaryFxInkBanner.LastText;
            string why;
            if (mode == "shown")
                why = shown != 1 ? "banner_not_once" : banner == null ? "banner_missing" : !banner.CanvasVisible ? "banner_not_drawn"
                    : banner.Alpha < 0.5f ? "banner_not_revealed" : null;
            else if (mode == "hidden")
                why = banner == null ? "banner_missing" : !BestiaryFxInkBanner.DevHoldHidden ? "hold_not_on" : banner.CanvasVisible ? "banner_drawn_while_held"
                    : _bestiaryFxB2HoldAge < 0f || Mathf.Abs(banner.Age - _bestiaryFxB2HoldAge) > 0.06f ? "banner_clock_ran_while_held" : null;
            else if (mode == "gone")
                why = shown != 1 ? "banner_not_once" : banner != null || BestiaryFxInkBanner.Pending != 0 ? "banner_still_on"
                    : last < total - BestiaryFxB2BannerEarly || last > total + BestiaryFxB2BannerLate ? "banner_not_on_time" : null;
            else return AutotestAssertion(label, "FAIL", "mode_must_be_shown_hidden_or_gone", mode);
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>fxb2_clean：回基地后 FX-B2 的常驻特效都不在场上，空物体都没了，挡横幅的开关已放开。</summary>
        private F3AutotestAssertion BestiaryFxB2AssertClean(string label)
        {
            int dummies = 0;
            foreach (BestiaryFxB2Live live in _bestiaryFxB2Live.Values)
                if (live.Dummy != null) dummies++;
            bool cloud = BestiaryFxSurgeCloud.Current != null, banner = BestiaryFxInkBanner.Current != null || BestiaryFxInkBanner.Pending > 0;
            string metrics = "base=" + IsBaseScene() + ",presence=" + BestiaryFxLairPresence.Live + ",aura=" + BestiaryFxStormAura.Live
                + ",gleam=" + BestiaryFxCritterGleam.Live + ",taint=" + BestiaryFxStormTaint.Live + ",cloud=" + cloud + ",banner=" + banner
                + ",dummies=" + dummies + ",hold=" + BestiaryFxInkBanner.DevHoldHidden;
            string why = !IsBaseScene() ? "not_in_base" : BestiaryFxLairPresence.Live > 0 ? "lair_presence_left" : BestiaryFxStormAura.Live > 0 ? "storm_aura_left"
                : BestiaryFxCritterGleam.Live > 0 ? "critter_gleam_left" : BestiaryFxStormTaint.Live > 0 ? "storm_taint_left" : cloud ? "surge_cloud_left"
                : banner ? "ink_banner_left" : dummies > 0 ? "dummy_left" : BestiaryFxInkBanner.DevHoldHidden ? "banner_hold_left_on" : null;
            return AutotestBool(label, why == null, why, metrics);
        }

        #endregion

        #region 小工具

        private static string BestiaryFxB2Key(string id, string variant)
        {
            return string.IsNullOrEmpty(variant) ? id : id + ":" + variant;
        }

        // 参数叫 fxId 不叫 id：GameplayCoverageCaseRunnerGuard 把第一个参数叫 id 的私有方法当成 F3 用例外壳，这两个只是查特效表。
        private static bool BestiaryFxB2BudgetOf(string fxId, out BestiaryFxB2FxBudget budget)
        {
            for (int i = 0; i < BestiaryFxB2FxBudgets.Length; i++)
            {
                if (BestiaryFxB2FxBudgets[i].Id != fxId) continue;
                budget = BestiaryFxB2FxBudgets[i];
                return true;
            }
            budget = default(BestiaryFxB2FxBudget);
            return false;
        }

        private static bool BestiaryFxB2IsPersistent(string fxId)
        {
            return fxId == "lair_presence" || fxId == "boss_storm_aura" || fxId == "critter_golden" || fxId == "storm_taint_body";
        }

        /// <summary>记一次 mark（fxb2_mark 与 fxb2_banner_show 共用）。</summary>
        private BestiaryFxB2Marks BestiaryFxB2TakeMark()
        {
            var mark = new BestiaryFxB2Marks();
            for (int i = 0; i < mark.Counts.Length; i++) mark.Counts[i] = BestiaryAbilityFx.Fxb2CountOf((BestiaryFxB2Count)i);
            mark.Banners = BestiaryFxInkBanner.ShownCount;
            BestiaryCritterRuntime critters = BestiaryP9Critters();
            mark.Fled = critters != null ? critters.Fled : -1;
            _bestiaryFxB2Mark = mark;
            return mark;
        }

        /// <summary>上一份没收的常驻特效：按玩法的收法收掉、拆空物体（换一轮或同一条重挂时用）。</summary>
        private static void BestiaryFxB2Drop(BestiaryFxB2Live live)
        {
            if (live == null) return;
            live.Gone = true;
            live.Off = true;
            if (live.Id == "lair_presence") BestiaryFxLairPresence.Detach(live.Owner);
            BestiaryFxStormTaint taint = live.Fx as BestiaryFxStormTaint;
            if (taint != null && live.Dummy != null) taint.Release(live.Dummy.transform);
            if (live.Dummy != null) UnityEngine.Object.Destroy(live.Dummy);
        }

        /// <summary>空物体：挪进当前关卡的场景（离图跟着卸，和玩法里的怪一样）。</summary>
        private static GameObject BestiaryFxB2NewDummy(Vector3 at)
        {
            var go = new GameObject(BestiaryFxB2DummyName);
            go.transform.position = at;
            try
            {
                LevelManager level = LevelManager.Instance;
                Scene scene = level != null ? level.gameObject.scene : default(Scene);
                if (scene.IsValid() && scene.isLoaded && go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] FX-B2 空物体挪不进关卡场景，留在当前场景: " + e.Message); }
            return go;
        }

        private static Vector3 BestiaryFxB2Forward(CharacterMainControl player)
        {
            Vector3 forward = player.transform.forward;
            forward.y = 0f;
            return forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
        }

        private static int BestiaryFxB2Lights(Component fx)
        {
            return fx != null ? fx.GetComponentsInChildren<Light>(true).Length : 0;
        }

        private static int BestiaryFxB2Sum(int[] counts)
        {
            int sum = 0;
            for (int i = 0; i < counts.Length; i++) sum += counts[i];
            return sum;
        }

        private static string BestiaryFxB2F(float value)
        {
            return value.ToString("F2", CultureInfo.InvariantCulture);
        }

        #endregion
    }
}
#endif
