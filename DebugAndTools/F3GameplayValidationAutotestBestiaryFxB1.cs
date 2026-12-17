#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryFxB1.cs - 百兽志全自动验收里 FX-B1「12 种走法 + 13 种被动词条特效」的用例（Dev 构建）
// ============================================================================
// 由 F3GameplayValidationAutotestBestiary.cs 的动词 / 断言分派转进来（步骤 id BEST_AUTO_FXB1_，清单 M_BESTIARY_60）：
//   动词
//     fxb1_fx:<特效 id>[:<变体>]   在主角前方 4 米按下面的编排演一遍（一次性入口按时刻调；持续对象挂在一个临时锚点上，锚点按编排挪动、
//                                   到点经 BestiaryFxShared.Release 收回），演出在后台协程里一直走到「收」；这个动词在「起」后拍一张
//                                   fxb1_<id>_rise、等到「承」就返回，表里紧跟的 shot:fxb1_<id>_peak 拍峰值那一帧。
//                                   变体：affix_death_field 是 fire / acid / lightning（亡语留场按家族的风格换色），gait_swarm 可写 fireflies（星屑萤群）。
//     fxb1_fall                    等这一次演到「收」前（承 + 六成），拍 fxb1_<id>_fall，再等演出走完、记下读数
//     fxb1_mark                    记下 25 条特效此刻各演过几次（BestiaryFxShared.Plays），真实玩法触发前用
//     fxb1_real_summon:<家族>       刷出并取景，记录首次真实召唤和号令特效，代刷幼体由生产队列处理
//   断言（只读）
//     fxb1_fx:<特效 id>[:<变体>]   这一次演完了、计数 +1、有粒子；新出现的粒子系统（演出点 16 米内）的粒子上限之和 + 用到的共享发射器层与
//                                   群飞微尘池的上限 ≤ 预算表，新出现的灯 ≤ 预算表（预算表与 Assets/Data/BestiaryFxManifest.json 同数，
//                                   BestiaryFxManifestGuard 第 10 条逐条比对）
//     fxb1_plays:<特效 id>:<次数>  fxb1_mark 之后这条特效至少又演了这么多次（真实玩法触发：刷家族、bestiary_trigger，不经这个文件调特效）
// 读数口径：粒子上限按「这一次演出里出现过的每个粒子系统各算一次」累加，和库里写的预算同一个算法（例如高跳 = 起跳 13 + 落地 18）；
//   池化的东西（物体名带 BestiaryFxShared.PooledPrefix）跳过，改按 BestiaryFxShared.SlotCapSince（只圈这条特效自己的那几层）与 TouchedCap 计。
// 截图由 owner 看（M_BESTIARY_60：每条起 / 峰 / 收三帧拼图），AI 只读文字报告。
// 写入纪律：fxb1_fx 会在场上演特效、建临时锚点，第一句过 AutotestWriteAllowed；fxb1_fall / fxb1_mark 与断言只读。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>演在主角前方多远（米）；新粒子系统 / 灯离演出点多远以内才算这一次的（米，水平距离）；多久采一次（秒，真实时间）。</summary>
        private const float BestiaryFxB1Ahead = 4f, BestiaryFxB1Radius = 16f, BestiaryFxB1SampleGap = 0.05f;
        /// <summary>亡语留场的半径（同词条表 death_field 的 Radius）。</summary>
        private const float BestiaryFxB1FieldRadius = 3f;
        private const string BestiaryFxB1AnchorName = "BossRush_FxB1Anchor";

        /// <summary>
        /// FX-B1 的 25 条特效：峰值粒子上限与灯数，和 Assets/Data/BestiaryFxManifest.json 的 particles / lights 同数
        /// （BestiaryFxManifestGuard 逐条比对）。
        /// </summary>
        private static readonly BestiaryFxB1FxBudget[] BestiaryFxB1FxBudgets =
        {
            new BestiaryFxB1FxBudget("gait_charge", 41, 0),
            new BestiaryFxB1FxBudget("gait_leap", 31, 0),
            new BestiaryFxB1FxBudget("gait_caster_blink", 27, 0),
            new BestiaryFxB1FxBudget("gait_orbit", 38, 0),
            new BestiaryFxB1FxBudget("gait_tether", 8, 0),
            new BestiaryFxB1FxBudget("gait_turret", 6, 0),
            new BestiaryFxB1FxBudget("gait_blind_hearing", 8, 0),
            new BestiaryFxB1FxBudget("gait_mount", 30, 0),
            new BestiaryFxB1FxBudget("gait_swarm", 12, 0),
            new BestiaryFxB1FxBudget("gait_bounce", 40, 0),
            new BestiaryFxB1FxBudget("gait_burrow", 43, 0),
            new BestiaryFxB1FxBudget("gait_phase", 21, 0),
            new BestiaryFxB1FxBudget("affix_split", 38, 0),
            new BestiaryFxB1FxBudget("affix_explode", 35, 1),
            new BestiaryFxB1FxBudget("affix_death_field", 20, 0),
            new BestiaryFxB1FxBudget("affix_half_morph", 35, 0),
            new BestiaryFxB1FxBudget("affix_night_morph", 17, 0),
            new BestiaryFxB1FxBudget("affix_shell", 24, 0),
            new BestiaryFxB1FxBudget("affix_egg", 31, 0),
            new BestiaryFxB1FxBudget("affix_heal", 13, 0),
            new BestiaryFxB1FxBudget("affix_summon", 17, 0),
            new BestiaryFxB1FxBudget("affix_bone_crack", 14, 0),
            new BestiaryFxB1FxBudget("affix_mud", 15, 0),
            new BestiaryFxB1FxBudget("affix_armor_gnaw", 20, 0),
            new BestiaryFxB1FxBudget("affix_thief", 22, 0),
        };

        /// <summary>
        /// 编排的「承」与「收」（从开演起算的秒数，「起」都是 0）：截图时刻按它取——起 = min(0.3, 承 / 2)，峰 = 承，收前 = 承 + (收 − 承) × 0.6。
        /// 一次性的几条同登记表；持续对象与多段的几条含编排里的挪动 / 收回时刻：
        ///   冲锋 蓄力 1.5 秒后锚点以 4 米/秒横移 2.5 秒、冲满撞停在 4.0；拴桩 0.3–2.0 秒锚点横移到 9 米（拴绳 10 米的九成）、2.4 收回；
        ///   炮台 3.8 收回；群飞 2.0 收回；穿墙 0.6 锚点一帧跳 4 米、1.2 收回；绕圈 0 / 0.6 / 1.2 各一步；上下坐骑 0 骑上、0.7 落地；
        ///   弹跳 0 / 0.5 / 1.0 各一跳；钻地 0–0.9 犁四次、1.2 冒头；缩壳 1.2 被打断碎壳；蛋 3 秒倒计时、3.0 孵化；
        ///   召唤 0 号令、0.5 出来一只；偷东西 2.0 小偷被收回。
        /// </summary>
        private static readonly BestiaryFxB1Beat[] BestiaryFxB1Beats =
        {
            new BestiaryFxB1Beat("gait_charge", 4.0f, 5.2f),
            new BestiaryFxB1Beat("gait_leap", 0.8f, 1.9f),
            new BestiaryFxB1Beat("gait_caster_blink", 0.35f, 1.1f),
            new BestiaryFxB1Beat("gait_orbit", 1.35f, 2.4f),
            new BestiaryFxB1Beat("gait_tether", 2.0f, 3.2f),
            new BestiaryFxB1Beat("gait_turret", 3.5f, 4.6f),
            new BestiaryFxB1Beat("gait_blind_hearing", 0.25f, 1.2f),
            new BestiaryFxB1Beat("gait_mount", 0.8f, 2.0f),
            new BestiaryFxB1Beat("gait_swarm", 1.6f, 3.6f),
            new BestiaryFxB1Beat("gait_bounce", 1.12f, 1.8f),
            new BestiaryFxB1Beat("gait_burrow", 1.4f, 2.5f),
            new BestiaryFxB1Beat("gait_phase", 0.95f, 2.7f),
            new BestiaryFxB1Beat("affix_split", 0.15f, 1.2f),
            new BestiaryFxB1Beat("affix_explode", 1.0f, 1.8f),
            new BestiaryFxB1Beat("affix_death_field", 0.3f, 2.4f),
            new BestiaryFxB1Beat("affix_half_morph", 0.25f, 1.6f),
            new BestiaryFxB1Beat("affix_night_morph", 0.4f, 1.6f),
            new BestiaryFxB1Beat("affix_shell", 1.3f, 2.3f),
            new BestiaryFxB1Beat("affix_egg", 3.2f, 4.3f),
            new BestiaryFxB1Beat("affix_heal", 0.3f, 1.1f),
            new BestiaryFxB1Beat("affix_summon", 0.5f, 1.9f),
            new BestiaryFxB1Beat("affix_bone_crack", 0.08f, 0.6f),
            new BestiaryFxB1Beat("affix_mud", 0.15f, 2.2f),
            new BestiaryFxB1Beat("affix_armor_gnaw", 0.1f, 0.7f),
            new BestiaryFxB1Beat("affix_thief", 0.45f, 3.0f),
        };

        private struct BestiaryFxB1FxBudget
        {
            internal readonly string Id;
            internal readonly int Particles, Lights;

            internal BestiaryFxB1FxBudget(string id, int particles, int lights)
            {
                Id = id;
                Particles = particles;
                Lights = lights;
            }
        }

        private struct BestiaryFxB1Beat
        {
            internal readonly string Id;
            internal readonly float Peak, End;

            internal BestiaryFxB1Beat(string id, float peak, float end)
            {
                Id = id;
                Peak = peak;
                End = end;
            }
        }

        /// <summary>一次 fxb1_fx 的编排状态与读数。</summary>
        private sealed class BestiaryFxB1Play
        {
            internal string Id, Variant, Key, File, Error;
            internal BestiaryFxB1 Which;
            internal float Peak, End, Born, Clock, NextAnchorSample, FirstSeen = -1f;
            internal Vector3 At, Ahead, Right, From;
            internal GameObject Anchor;
            internal int Step, Bursts, Particles, Pooled, Lights, TouchMark, CapMark, PlaysBefore, PlaysAfter;
            internal BestiaryFxShared.Slot SlotFirst = BestiaryFxShared.Slot.Count, SlotLast = BestiaryFxShared.Slot.Count;
            internal bool Done, Aborted;
            internal int CueFrame = -1;
            internal readonly HashSet<int> Skip = new HashSet<int>(), Seen = new HashSet<int>(), LightSkip = new HashSet<int>(), LightSeen = new HashSet<int>();
        }

        private AutotestRun _bestiaryFxB1Run;
        private BestiaryFxB1Play _bestiaryFxB1Live;
        private int[] _bestiaryFxB1Marks;
        private BestiaryMember _bestiaryFxB1Summoner;
        private BestiaryMember _bestiaryFxB1Leaper;
        private F3AutotestStepRecord _bestiaryFxB1LeapStep;
        private int _bestiaryFxB1ExpectedLeap;
        private readonly Dictionary<string, BestiaryFxB1Play> _bestiaryFxB1 = new Dictionary<string, BestiaryFxB1Play>(StringComparer.Ordinal);

        private void BestiaryFxB1Own()
        {
            if (ReferenceEquals(_bestiaryFxB1Run, _autotest)) return;
            _bestiaryFxB1Run = _autotest;
            _bestiaryFxB1Live = null;
            _bestiaryFxB1Marks = null;
            _bestiaryFxB1Summoner = null;
            _bestiaryFxB1Leaper = null;
            _bestiaryFxB1LeapStep = null;
            _bestiaryFxB1.Clear();
        }

        #region 动词

        /// <summary>fxb1_fx:&lt;特效 id&gt;[:&lt;变体&gt;]：在主角前方按编排演一遍（后台协程走到「收」），拍「起」那一帧，等到「承」返回。</summary>
        private IEnumerator BestiaryFxB1Fx(F3AutotestStepRecord record, string id, string variant)
        {
            string key = string.IsNullOrEmpty(variant) ? id : id + ":" + variant;
            string label = "action:fxb1_fx:" + key, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryFxB1Own();
            BestiaryFxB1Beat beat;
            BestiaryFxB1 which;
            if (!BestiaryFxB1FindBeat(id, out beat) || !BestiaryFxB1Parse(id, out which))
            {
                AutotestFail(record, label, "fx_not_in_fxb1_table", id, true);
                yield break;
            }
            if (!BestiaryFxB1VariantOk(id, variant)) { AutotestFail(record, label, "fx_variant_unknown", key, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            if (_bestiaryFxB1Live != null && !_bestiaryFxB1Live.Done)
            {
                AutotestFail(record, label, "fx_previous_still_running", _bestiaryFxB1Live.Key, true);
                yield break;
            }
            BestiaryFxB1Sweep();

            Vector3 ahead, floor;
            if (!BestiaryTryFxStage(record, player, BestiaryFxB1Ahead, out ahead, out floor))
            { AutotestFail(record, label, "no_clear_fx_ground", id, true); yield break; }
            var play = new BestiaryFxB1Play
            {
                Id = id, Variant = variant ?? string.Empty, Key = key, File = key.Replace(':', '_'), Which = which, Peak = beat.Peak, End = beat.End,
                Ahead = ahead, Right = Vector3.Cross(Vector3.up, ahead).normalized,
                At = floor, From = player.transform.position + Vector3.up,
            };
            BestiaryFxB1Slots(play);
            BestiaryFxShared.Ear = player.transform;
            play.TouchMark = BestiaryFxShared.Touches;
            play.CapMark = BestiaryFxShared.TouchedCap;
            play.PlaysBefore = BestiaryFxShared.Plays(which);
            play.Anchor = new GameObject(BestiaryFxB1AnchorName);
            play.Anchor.transform.position = BestiaryFxB1AnchorStart(play);
            play.Anchor.transform.rotation = Quaternion.LookRotation(id == "gait_charge" ? play.Right : play.Ahead, Vector3.up);
            play.Born = Time.time;
            _bestiaryFxB1[key] = play;
            _bestiaryFxB1Live = play;
            StartCoroutine(BestiaryFxB1Direct(play));

            yield return BestiaryFxB1WaitClock(play, Mathf.Min(0.3f, play.Peak * 0.5f));
            yield return CaptureAutotestShot(record, "fxb1_" + play.File + "_rise", "world", null, null, null);
            yield return BestiaryFxB1WaitClock(play, play.Peak);
            record.Notes.Add("fxb1_fx:" + key + ",peak_at=" + play.Clock.ToString("0.00") + "(beat " + play.Peak.ToString("0.00") + ")");
        }

        /// <summary>fxb1_fall：等这一次演到「收」前拍一帧，再等演出走完，记下读数。</summary>
        private IEnumerator BestiaryFxB1Fall(F3AutotestStepRecord record)
        {
            BestiaryFxB1Own();
            BestiaryFxB1Play play = _bestiaryFxB1Live;
            if (play == null) { AutotestFail(record, "action:fxb1_fall", "fx_not_played", null, true); yield break; }
            yield return BestiaryFxB1WaitClock(play, play.Peak + (play.End - play.Peak) * 0.6f);
            yield return CaptureAutotestShot(record, "fxb1_" + play.File + "_fall", "world", null, null, null);
            float until = Time.realtimeSinceStartup + play.End + 10f;
            while (!play.Done && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
            record.Notes.Add("fxb1_fx:" + play.Key + ",done=" + play.Done + ",bursts=" + play.Bursts + ",particles=" + play.Particles + ",pooled=" + play.Pooled
                + ",lights=" + play.Lights + ",first_seen=" + play.FirstSeen.ToString("0.00") + ",plays=+" + (play.PlaysAfter - play.PlaysBefore)
                + ",live_roots=" + BestiaryFxShared.LiveRoots + (play.Error != null ? ",error=" + play.Error : string.Empty));
        }

        /// <summary>fxb1_mark：记下 25 条特效此刻各演过几次（只读）。</summary>
        private void BestiaryFxB1Mark(F3AutotestStepRecord record)
        {
            BestiaryFxB1Own();
            int n = (int)BestiaryFxB1.Count;
            _bestiaryFxB1Marks = new int[n];
            for (int i = 0; i < n; i++) _bestiaryFxB1Marks[i] = BestiaryFxShared.Plays((BestiaryFxB1)i);
            record.Notes.Add("fxb1_mark");
        }

        private IEnumerator BestiaryFxB1RealSummon(F3AutotestStepRecord record, string familyId)
        {
            const string label = "action:fxb1_real_summon";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP7Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            BestiaryFxB1Own();
            _bestiaryFxB1Summoner = null;
            BestiaryMember summoner = null;
            Func<BestiaryMember, bool> defer = m => ReferenceEquals(_activeBestiaryStep, record) && m.FamilyId == familyId;
            raid.Ecology.DevDeferSummon = defer;
            try
            {
                yield return BestiarySpawn(record, familyId, 30f, 1);
                if (ShouldAbort() || _autotest.StepFailed) yield break;
                foreach (BestiaryMember candidate in BestiaryMembers(familyId))
                {
                    if (_priorTrialResidents.Contains(candidate)) continue;
                    summoner = candidate;
                    break;
                }
                if (summoner == null) { AutotestFail(record, label, "new_summoner_not_found", familyId, true); yield break; }
                // 领队发令后还要等子代真正落地。外部交火可以杀死领队；只保护该实例至本步 finally。
                BestiaryProtectView(summoner.Character.Health);
                // 精英原配的手下优先于召唤代刷。先在通常距离等它们补齐或到期，再走到领队面前。
                float packDeadline = Time.realtimeSinceStartup + BestiaryRules.PackGiveUpSeconds + 2f;
                while (!ShouldAbort() && Time.realtimeSinceStartup < packDeadline && raid.DevPackPending(summoner))
                    yield return WaitAutotestReal(0.25f);
                if (ShouldAbort()) yield break;
                if (raid.DevPackPending(summoner)) { AutotestFail(record, label, "authored_pack_still_pending", raid.DevPipeline(), true); yield break; }
                yield return BestiaryFrameActor(record, summoner.Character, familyId);
            }
            finally
            {
                if (ReferenceEquals(raid.Ecology.DevDeferSummon, defer)) raid.Ecology.DevDeferSummon = null;
            }
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            if (summoner == null || !summoner.Alive) { AutotestFail(record, label, "summoner_lost", familyId, true); yield break; }

            int usesBefore = summoner.DevMechanicUses(BestiaryMechanic.Summon);
            if (usesBefore != 0 || summoner.Mech == null || summoner.Mech.Summon == null)
            { AutotestFail(record, label, "summoner_not_ready_for_first_call", "uses=" + usesBefore, true); yield break; }
            // 同一帧记基线并走生产词条，避免取景时已把召唤名额占满，也不会把别只怪的计数当成号令。
            BestiaryFxB1Mark(record);
            int fxBefore = BestiaryFxShared.Plays(BestiaryFxB1.AffixSummon);
            string why = raid.DevTriggerMechanic(BestiaryMechanic.Summon, summoner, CharacterMainControl.Main);
            int usesAfter = summoner.DevMechanicUses(BestiaryMechanic.Summon);
            int fxAfter = BestiaryFxShared.Plays(BestiaryFxB1.AffixSummon);
            string metrics = "family=" + familyId + ",instance=" + summoner.Character.GetInstanceID()
                + ",uses=" + usesBefore + "->" + usesAfter + ",caller_fx=" + fxBefore + "->" + fxAfter;
            if (why == null && usesAfter <= usesBefore) why = "summon_use_not_recorded";
            if (why == null && fxAfter <= fxBefore) why = "summon_caller_fx_missing";
            if (why != null) { AutotestFail(record, label, why, metrics, true); yield break; }
            _bestiaryFxB1Summoner = summoner;
            record.Assertions.Add(AutotestBool(label, true, null, metrics));
        }

        private F3AutotestAssertion BestiaryFxB1AssertSummoned(string label)
        {
            BestiaryFxB1Own();
            BestiaryMember summoner = _bestiaryFxB1Summoner;
            if (summoner == null || !summoner.Alive) return AutotestAssertion(label, "FAIL", "summoner_lost", null);
            int children = 0;
            foreach (BestiaryMember child in BestiaryMembers("follower"))
                if (child.Mech != null && child.Mech.Brood == BestiaryBroodKind.Summon && ReferenceEquals(child.Mech.Parent, summoner)) children++;
            BestiaryRaid raid = BestiaryP7Raid();
            return AutotestBool(label, children > 0, "summoned_follower_missing", "instance=" + summoner.Character.GetInstanceID()
                + ",summoned=" + children + ",pipeline=" + (raid != null ? raid.DevPipeline() : "no_raid"));
        }

        private void BestiaryFxB1WatchLeap(F3AutotestStepRecord record, BestiaryMember member)
        {
            BestiaryFxB1Own();
            _bestiaryFxB1LeapStep = record;
            _bestiaryFxB1Leaper = member;
            _bestiaryFxB1ExpectedLeap = member.DevLeapFx.Sequence + 1;
        }

        private F3AutotestAssertion BestiaryFxB1AssertLeap(string label)
        {
            BestiaryMember subject = _bestiaryFxB1Leaper;
            if (!ReferenceEquals(_bestiaryFxB1LeapStep, _activeBestiaryStep) || subject == null || !subject.Alive)
                return AutotestAssertion(label, "FAIL", "tracked_leaper_lost", null);
            BestiaryLeapFxReceipt fx = subject.DevLeapFx;
            return AutotestBool(label, fx.Complete(_bestiaryFxB1ExpectedLeap), "leap_visual_pair_incomplete",
                "instance=" + subject.GetInstanceID() + ",expected=" + _bestiaryFxB1ExpectedLeap + ",takeoff=" + fx.Takeoff + ",landing=" + fx.Landing);
        }

        #endregion

        #region 编排（后台协程，fxb1_fx 起）

        private IEnumerator BestiaryFxB1Direct(BestiaryFxB1Play play)
        {

            while (true)
            {
                if (ShouldAbort()) { play.Aborted = true; break; }
                float t = Time.time - play.Born;
                play.Clock = t;
                try
                {
                    int priorStep = play.Step;
                    BestiaryFxB1Cue(play, t);
                    bool cue = play.Step != priorStep;
                    if (cue || t >= play.NextAnchorSample)
                    {
                        BestiaryFxB1Sample(play, t, cue);
                        play.NextAnchorSample = t + BestiaryFxB1SampleGap;
                    }
                }
                catch (Exception e)
                {
                    play.Error = e.GetType().Name + ":" + e.Message;
                    break;
                }
                if (t >= play.End + 0.2f) break;
                yield return null;
            }
            play.Pooled = BestiaryFxShared.TouchedCap - play.CapMark + BestiaryFxShared.SlotCapSince(play.TouchMark, play.SlotFirst, play.SlotLast);
            play.PlaysAfter = BestiaryFxShared.Plays(play.Which);
            if (play.Anchor != null)
            {
                BestiaryFxShared.Release(play.Anchor.transform);
                UnityEngine.Object.Destroy(play.Anchor);
                play.Anchor = null;
            }
            play.Done = true;
        }

        /// <summary>按时刻往下走编排：每一拍只走一次（Step 记到第几拍），同一帧里到点的几拍依次走。</summary>
        private static void BestiaryFxB1Cue(BestiaryFxB1Play p, float t)
        {
            Transform a = p.Anchor != null ? p.Anchor.transform : null;
            Vector3 at = p.At, r = p.Right;
            switch (p.Id)
            {
                case "gait_charge":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxChargeTrail.Launch(a, 1.5f, 2.5f);
                    if (a != null) a.position = BestiaryFxB1AnchorStart(p) + r * (4f * Mathf.Clamp(t - 1.5f, 0f, 2.5f));
                    break;
                case "gait_leap":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.GaitLeap(at, 1.8f, false);
                    if (BestiaryFxB1Due(p, 1, t, 0.8f)) BestiaryAbilityFx.GaitLeap(at + r * 3f, 1.8f, true);
                    break;
                case "gait_caster_blink":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.GaitCasterBlink(at - r * 2f, at + r * 2f);
                    break;
                case "gait_orbit":
                    for (int i = 0; i < 3; i++)
                        if (BestiaryFxB1Due(p, i, t, 0.6f * i))
                            BestiaryAbilityFx.GaitOrbit(BestiaryFxB1OrbitPoint(p, i), BestiaryFxB1OrbitPoint(p, i + 1));
                    break;
                case "gait_tether":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxTetherLine.Attach(a, at, 10f);
                    if (a != null && p.Step <= 1) a.position = at + r * (9f * BossRushUI.SmoothStep(Mathf.Clamp01((t - 0.3f) / 1.7f)));
                    if (BestiaryFxB1Due(p, 1, t, 2.4f)) BestiaryFxShared.Release(a);
                    break;
                case "gait_turret":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxTurretCone.Attach(a, p.Ahead, 60f, 30f);
                    if (BestiaryFxB1Due(p, 1, t, 3.8f)) BestiaryFxShared.Release(a);
                    break;
                case "gait_blind_hearing":
                    if (BestiaryFxB1Due(p, 0, t, 0f) && a != null)
                    {
                        int owner = p.Anchor.GetInstanceID();
                        BestiaryAbilityFx.GaitBlindHearing(at, false, owner);
                        BestiaryAbilityFx.GaitBlindHearing(at, true, owner);
                        BestiaryAbilityFx.GaitBlindHearing(at, false, owner);
                    }
                    break;
                case "gait_mount":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.GaitMount(at, true);
                    if (BestiaryFxB1Due(p, 1, t, 0.7f)) BestiaryAbilityFx.GaitMount(at + r * 1.5f, false);
                    break;
                case "gait_swarm":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxSwarmMotes.Attach(a, p.Variant == "fireflies");
                    if (BestiaryFxB1Due(p, 1, t, 2.0f)) BestiaryFxShared.Release(a);
                    break;
                case "gait_bounce":
                    for (int i = 0; i < 3; i++)
                        if (BestiaryFxB1Due(p, i, t, 0.5f * i)) BestiaryAbilityFx.GaitBounce(at + r * (1.2f * (i - 1)));
                    break;
                case "gait_burrow":
                    for (int i = 0; i < 4; i++)
                        if (BestiaryFxB1Due(p, i, t, 0.3f * i)) BestiaryAbilityFx.GaitBurrow(at + r * (0.6f * i - 2f), r, false);
                    if (BestiaryFxB1Due(p, 4, t, 1.2f)) BestiaryAbilityFx.GaitBurrow(at + r * 0.6f, r, true);
                    break;
                case "gait_phase":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxPhaseVeil.Attach(a);
                    if (BestiaryFxB1Due(p, 1, t, 0.6f) && a != null) a.position = at + r * 2f;
                    if (BestiaryFxB1Due(p, 2, t, 1.2f)) BestiaryFxShared.Release(a);
                    break;
                case "affix_split":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixSplit(at, BestiaryFxStyle.Acid);
                    break;
                case "affix_explode":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxFuseSwell.Launch(a, at, 1.0f);
                    break;
                case "affix_death_field":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixDeathField(at, BestiaryFxB1FieldRadius, BestiaryFxB1FieldStyle(p.Variant));
                    break;
                case "affix_half_morph":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixHalfMorph(at);
                    break;
                case "affix_night_morph":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixNightMorph(at);
                    break;
                case "affix_shell":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxShellGlow.Attach(a, 2.0f);
                    if (BestiaryFxB1Due(p, 1, t, 1.2f)) BestiaryFxShellGlow.End(a, true);
                    break;
                case "affix_egg":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxEggPulse.Attach(a, 3.0f);
                    if (BestiaryFxB1Due(p, 1, t, 3.0f)) BestiaryFxEggPulse.Hatch(a, at);
                    break;
                case "affix_heal":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixHeal(at - r * 2f, at + r * 2f);
                    break;
                case "affix_summon":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixSummon(at, true);
                    if (BestiaryFxB1Due(p, 1, t, 0.5f)) BestiaryAbilityFx.AffixSummon(at + r * 2f, false);
                    break;
                case "affix_bone_crack":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixBoneCrack(at + Vector3.up * 0.6f);
                    break;
                case "affix_mud":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixMud(at);
                    break;
                case "affix_armor_gnaw":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryAbilityFx.AffixArmorGnaw(at + Vector3.up * 1.2f);
                    break;
                case "affix_thief":
                    if (BestiaryFxB1Due(p, 0, t, 0f)) BestiaryFxThiefBundle.Steal(p.From, a);
                    if (BestiaryFxB1Due(p, 1, t, 2.0f)) BestiaryFxShared.Release(a);
                    break;
            }
        }

        /// <summary>第 step 拍到点了没有：到了就记下、往下一拍走。</summary>
        private static bool BestiaryFxB1Due(BestiaryFxB1Play p, int step, float t, float at)
        {
            if (p.Step != step || t < at) return false;
            // 同一个同步 Cue 前后比较，避免把其它帧的环境、脚步和枪火记入特效预算。
            if (p.CueFrame != Time.frameCount)
            {
                p.CueFrame = Time.frameCount;
                p.Skip.Clear();
                p.LightSkip.Clear();
                foreach (ParticleSystem ps in UnityEngine.Object.FindObjectsOfType<ParticleSystem>())
                    if (ps != null) p.Skip.Add(ps.GetInstanceID());
                foreach (Light light in UnityEngine.Object.FindObjectsOfType<Light>())
                    if (light != null) p.LightSkip.Add(light.GetInstanceID());
            }
            p.Step = step + 1;
            return true;
        }

        private static Vector3 BestiaryFxB1AnchorStart(BestiaryFxB1Play p)
        {
            switch (p.Id)
            {
                case "gait_charge": return p.At - p.Right * 5f;
                case "gait_phase": return p.At - p.Right * 2f;
                default: return p.At;
            }
        }

        /// <summary>绕圈的路点：演出点前后 3 米的一段弧（i = 0..3）。</summary>
        private static Vector3 BestiaryFxB1OrbitPoint(BestiaryFxB1Play p, int i)
        {
            float angle = (i - 1.5f) * 40f * Mathf.Deg2Rad;
            return p.At + (p.Right * Mathf.Sin(angle) - p.Ahead * Mathf.Cos(angle)) * 3f + p.Ahead * 3f;
        }

        private static BestiaryFxStyle BestiaryFxB1FieldStyle(string variant)
        {
            switch (variant)
            {
                case "acid": return BestiaryFxStyle.Acid;
                case "lightning": return BestiaryFxStyle.Lightning;
                default: return BestiaryFxStyle.Fire;
            }
        }

        /// <summary>这条特效走哪几层共享发射器（读数只圈这几层）。</summary>
        private static void BestiaryFxB1Slots(BestiaryFxB1Play p)
        {
            switch (p.Id)
            {
                case "gait_orbit": p.SlotFirst = BestiaryFxShared.Slot.OrbitDust; p.SlotLast = BestiaryFxShared.Slot.OrbitArc; break;
                case "gait_bounce": p.SlotFirst = BestiaryFxShared.Slot.BounceSplash; p.SlotLast = BestiaryFxShared.Slot.BounceRing; break;
                case "gait_burrow": p.SlotFirst = BestiaryFxShared.Slot.BurrowClods; p.SlotLast = BestiaryFxShared.Slot.BurrowDust; break;
                case "affix_split": p.SlotFirst = BestiaryFxShared.Slot.SplitBlobs; p.SlotLast = BestiaryFxShared.Slot.SplitSplat; break;
            }
        }

        /// <summary>同步拍读本拍新增的组件，拍间只读演出锚点下的组件；池化粒子由池自身的计数结算。</summary>
        private static void BestiaryFxB1Sample(BestiaryFxB1Play p, float t, bool cue)
        {
            foreach (ParticleSystem ps in cue ? UnityEngine.Object.FindObjectsOfType<ParticleSystem>() : p.Anchor.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (ps == null) continue;
                int id = ps.GetInstanceID();
                if (p.Seen.Contains(id) || (cue && p.Skip.Contains(id) && !ps.transform.IsChildOf(p.Anchor.transform))) continue;
                if (BestiaryFxB1Pooled(ps.transform) || !BestiaryFxB1Within(p.At, ps.transform.position))
                {
                    p.Skip.Add(id);
                    continue;
                }
                p.Seen.Add(id);
                p.Bursts++;
                p.Particles += ps.main.maxParticles;
                if (p.FirstSeen < 0f) p.FirstSeen = t;
            }
            foreach (Light light in cue ? UnityEngine.Object.FindObjectsOfType<Light>() : p.Anchor.GetComponentsInChildren<Light>(true))
            {
                if (light == null) continue;
                int id = light.GetInstanceID();
                if (p.LightSeen.Contains(id) || (cue && p.LightSkip.Contains(id) && !light.transform.IsChildOf(p.Anchor.transform))) continue;
                if (!BestiaryFxB1Within(p.At, light.transform.position))
                {
                    p.LightSkip.Add(id);
                    continue;
                }
                p.LightSeen.Add(id);
                p.Lights++;
            }
        }

        private static bool BestiaryFxB1Within(Vector3 center, Vector3 pos)
        {
            float dx = pos.x - center.x, dz = pos.z - center.z;
            return dx * dx + dz * dz <= BestiaryFxB1Radius * BestiaryFxB1Radius;
        }

        private static bool BestiaryFxB1Pooled(Transform t)
        {
            for (; t != null; t = t.parent)
                if (t.name.StartsWith(BestiaryFxShared.PooledPrefix, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>等编排走到 clock 秒（演完 / 中止 / 超时也返回）。</summary>
        private IEnumerator BestiaryFxB1WaitClock(BestiaryFxB1Play play, float clock)
        {
            float until = Time.realtimeSinceStartup + clock + 10f;
            while (!play.Done && play.Clock < clock && Time.realtimeSinceStartup < until && !ShouldAbort()) yield return null;
        }

        /// <summary>上一轮中途被停掉时留下的临时锚点：挂在上面的持续特效收回、锚点销毁。</summary>
        private static void BestiaryFxB1Sweep()
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>())
            {
                if (t == null || t.parent != null || t.name != BestiaryFxB1AnchorName) continue;
                BestiaryFxShared.Release(t);
                UnityEngine.Object.Destroy(t.gameObject);
            }
        }

        private static bool BestiaryFxB1FindBeat(string fxId, out BestiaryFxB1Beat beat)
        {
            for (int i = 0; i < BestiaryFxB1Beats.Length; i++)
                if (BestiaryFxB1Beats[i].Id == fxId) { beat = BestiaryFxB1Beats[i]; return true; }
            beat = default(BestiaryFxB1Beat);
            return false;
        }

        /// <summary>特效 id（gait_caster_blink）→ 读数下标（BestiaryFxB1.GaitCasterBlink）。</summary>
        private static bool BestiaryFxB1Parse(string fxId, out BestiaryFxB1 which)
        {
            which = BestiaryFxB1.Count;
            if (string.IsNullOrEmpty(fxId) || fxId.IndexOf('_') < 0) return false;
            return Enum.TryParse(fxId.Replace("_", string.Empty), true, out which) && which != BestiaryFxB1.Count;
        }

        private static bool BestiaryFxB1VariantOk(string fxId, string variant)
        {
            if (string.IsNullOrEmpty(variant)) return true;
            if (fxId == "affix_death_field") return variant == "fire" || variant == "acid" || variant == "lightning";
            if (fxId == "gait_swarm") return variant == "fireflies";
            return false;
        }

        #endregion

        #region 断言（只读）

        private F3AutotestAssertion EvaluateBestiaryFxB1Assert(string label, string[] args)
        {
            BestiaryFxB1Own();
            switch (Arg(args, 0))
            {
                case "fxb1_fx": return BestiaryFxB1AssertFx(label, Arg(args, 1), Arg(args, 2));
                case "fxb1_plays": return BestiaryFxB1AssertPlays(label, Arg(args, 1), ArgInt(args, 2, 1));
                case "fxb1_leap": return BestiaryFxB1AssertLeap(label);
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }

        /// <summary>fxb1_fx:&lt;特效 id&gt;[:&lt;变体&gt;]：演完了、计数 +1、有粒子，粒子上限之和与灯数不超过预算表。</summary>
        private F3AutotestAssertion BestiaryFxB1AssertFx(string label, string id, string variant)
        {
            BestiaryFxB1FxBudget budget = default(BestiaryFxB1FxBudget);
            bool known = false;
            for (int i = 0; i < BestiaryFxB1FxBudgets.Length; i++)
                if (BestiaryFxB1FxBudgets[i].Id == id) { budget = BestiaryFxB1FxBudgets[i]; known = true; }
            if (!known) return AutotestAssertion(label, "FAIL", "fx_not_in_fxb1_table", id);
            string key = string.IsNullOrEmpty(variant) ? id : id + ":" + variant;
            BestiaryFxB1Play p;
            if (!_bestiaryFxB1.TryGetValue(key, out p)) return AutotestAssertion(label, "FAIL", "fx_not_played", key);
            int total = p.Particles + p.Pooled;
            string metrics = "fx=" + key + ",bursts=" + p.Bursts + ",particles=" + p.Particles + "+pooled " + p.Pooled + "(max " + budget.Particles + "),lights="
                + p.Lights + "(max " + budget.Lights + "),plays=+" + (p.PlaysAfter - p.PlaysBefore) + ",first_seen=" + p.FirstSeen.ToString("0.00");
            string why = !p.Done ? "fx_not_finished"
                : p.Aborted ? "fx_aborted"
                : p.Error != null ? "fx_threw"
                : p.PlaysAfter - p.PlaysBefore < 1 ? "fx_not_counted"
                : total == 0 ? "fx_no_burst"
                : total > budget.Particles ? "fx_over_particle_budget"
                : p.Lights > budget.Lights ? "fx_over_light_budget"
                : null;
            if (p.Error != null) metrics += ",error=" + p.Error;
            return AutotestBool(label, why == null, why, metrics);
        }

        /// <summary>fxb1_plays:&lt;特效 id&gt;:&lt;次数&gt;：fxb1_mark 之后这条特效至少又演了这么多次。</summary>
        private F3AutotestAssertion BestiaryFxB1AssertPlays(string label, string id, int atLeast)
        {
            BestiaryFxB1 which;
            if (!BestiaryFxB1Parse(id, out which)) return AutotestAssertion(label, "FAIL", "fx_not_in_fxb1_table", id);
            if (_bestiaryFxB1Marks == null) return AutotestAssertion(label, "FAIL", "fxb1_mark_missing", id);
            int now = BestiaryFxShared.Plays(which), before = _bestiaryFxB1Marks[(int)which];
            return AutotestBool(label, now - before >= atLeast, "fx_not_played_by_gameplay",
                "fx=" + id + ",plays=" + before + "->" + now + "(want +" + atLeast + ")");
        }

        #endregion
    }
}
#endif
