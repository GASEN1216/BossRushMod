#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP5.cs - 百兽志全自动验收：机制库 A 档（P5）的动作与断言（Dev 构建专用）
// ============================================================================
// 口径、会话与通用动作在 F3GameplayValidationAutotestBestiary.cs；那边的名单与分派各加了一行转到这里。
// 动作 bestiary_trigger:<机制 id>[:<家族>]：在已刷出的这个家族里挑一只（包抄、治疗挑离主角最远的，其余挑最近的），
//   经 BestiaryRaid.DevTriggerMechanic 把这条机制当场发起一次（只改这一趟的内存）；
//   分裂 / 自爆 / 亡语留场挂上后以主角为来源打倒它，缩壳挂上后连打四下小伤，闻声先经官方 AIMainBrain.MakeSound 在它旁边放一声枪响，
//   击杀方式以主角为来源打一下必暴击（官方 Health.Hurt 按 critRate 定 crit）的致死伤害；
//   骨折核到官方 BoneCrackBuff 挂在主角身上后当场摘掉（测试角色不带着骨折回基地），糊泥与吸附到点自己摘、关出击时兜底摘。
// 冲锋 / 高跳起手要距离在走法表 [RangeMin, RangeMax] 里：摆好镜头后它多半已追到跟前，发起前把主角挪到射程中段（见 BestiaryP5StrikeSpacing）。
// 啃耐久只啃身上头甲的官方耐久：两槽都没有可啃的就临时戴一顶本群系百兽志头盔，同一帧发起、读回、换回（见 BestiaryP5Gnaw）。
// 断言 mech_ge:<机制 id>:<次数>：这一趟这条机制生效过的次数（习性层的计数，只读）。
// 断言 mech_clean：机制库没有残留——池子里没有主人已注销的状态、玩家身上没挂着吸附 / 糊泥；出击关了以后另要求枪声已退订
//   （读最后见过的那一趟，习性层对象关了还在）。
// 会写状态的入口第一句过 AutotestWriteAllowed（专用测试档门，F3AutotestOrchestratorGuard 的 MUST_GATE）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>机制库验收最后见过的出击：出图后 mech_clean 读它的残留（习性层对象关了还在）。</summary>
        private BestiaryRaid _bestiaryP5Raid;
        private int _healUsesBeforeInjury;
        private float _injuredFollowerHp;

        /// <summary>取景时离还装着箱子的拟态至少这么远：现形距离（走法表 RangeMax，水平）再加 1 m。</summary>
        private static float BestiaryMimicFrameMin
        {
            get { BestiaryGait gait = BestiaryMechanicRules.FindGait("mimic"); return (gait != null ? gait.RangeMax : 3f) + 1f; }
        }

        private static bool BestiaryP5Observed(BestiaryMember member, BestiaryMechanic mechanism, int before)
        {
            if (mechanism == BestiaryMechanic.Mount)
                return member != null && member.Mech != null && BestiaryP11MountBreak(member, member.Mech.Steed) == null;
            if (member.DevMechanicUses(mechanism) > before) return true;
            // 盲听没有主动发起事件，DevTrigger 已核本实例视距。骑上后再试仍读同一只的骑乘状态。
            return mechanism == BestiaryMechanic.BlindHearing;
        }

        private IEnumerator BestiaryTriggerMechanic(F3AutotestStepRecord record, string id, string selector)
        {
            string label = "action:bestiary_trigger:" + id, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            _bestiaryP5Raid = raid;
            BestiaryMechanic mechanic = BestiaryMechanicJudge.Parse(id);
            if (mechanic == BestiaryMechanic.None) { AutotestFail(record, label, "unknown_mechanic", id, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            List<BestiaryMember> found = BestiaryMembers(string.IsNullOrEmpty(selector) ? "any" : selector);
            if (player == null || found.Count == 0)
            {
                AutotestFail(record, label, player == null ? "no_player" : "no_member_of_" + selector, null, true);
                yield break;
            }
            // 包抄要「后面那只」、治疗要「没挨打的那只」：挑离主角最远的（最近的那只正面咬 / 是 hurt 打过的那只）。
            BestiaryMember m = mechanic == BestiaryMechanic.Flank || mechanic == BestiaryMechanic.Heal ? found[found.Count - 1] : found[0];
            bool trackedHeal = record.Id == "BEST_AUTO_P5_HEAL" && mechanic == BestiaryMechanic.Heal;
            if (trackedHeal)
            {
                if (!ReferenceEquals(_shownRecord, record) || _shownMember == null || !found.Contains(_shownMember)
                    || _shownFollower == null || !_shownFollower.Alive || !ReferenceEquals(_shownFollower.Leader, _shownMember))
                { AutotestFail(record, label, "injured_follower_or_leader_lost", selector, true); yield break; }
                m = _shownMember;
            }
            if (mechanic == BestiaryMechanic.Mimic && !BestiaryP11SelectMimic(record, selector, found, ref m))
            { AutotestFail(record, label, "tracked_mimic_lost", selector, true); yield break; }
            bool watchMount = mechanic == BestiaryMechanic.Mount && record.Id == "BEST_AUTO_P11_MOUNT";
            if (watchMount) BestiaryP11RetainMount(m);
            float stand = Mathf.Clamp(Vector3.Distance(player.transform.position, m.Character.transform.position), 3f, 9f);
            // 还装着箱子的拟态：主角水平走近到 3 m 它就现形（走法表 RangeMax），取景挪位不能替它掀箱子（2026-12-02 实机仓库拟态
            // 取景后 uses_before=1、not_disguised）。站位至少隔 RangeMax + 1 m（取景限高差 2 m，水平仍 ≥ 3.4 m），并在取景前后各核一次，
            // 提前现形时报出血量与距离，分得清是挨了打还是被走近。
            bool lurking = mechanic == BestiaryMechanic.Mimic && m.Mech != null && m.Mech.Disguised;
            int usesBeforeFraming = m.DevMechanicUses(mechanic);
            float hpBeforeFraming = m.Character.Health != null ? m.Character.Health.CurrentHealth : 0f;
            if (mechanic == BestiaryMechanic.Mimic && m.Mech != null && !lurking)
            {
                AutotestFail(record, label, "revealed_before_trigger", string.Format(CultureInfo.InvariantCulture,
                    "member={0},uses={1},hp={2:F1}/{3:F1},distance_m={4:F1}", m.FamilyId, usesBeforeFraming, hpBeforeFraming,
                    m.Character.Health != null ? m.Character.Health.MaxHealth : 0f, Vector3.Distance(player.transform.position, m.Character.transform.position)), true);
                yield break;
            }
            if (lurking) stand = Mathf.Max(stand, BestiaryMimicFrameMin + 1f);
            bool verifyLatchSource = mechanic == BestiaryMechanic.Latch && record.Id == "BEST_AUTO_P11_VEIL_DOWN";
            if (verifyLatchSource) yield return BestiaryFrameMovingActor(record, m.Character, m.FamilyId, 4.5f);
            else yield return BestiaryFrameActor(record, m.Character, m.FamilyId, stand, lurking ? BestiaryMimicFrameMin : 0f, stand + 2f, abilityOwnerOnly: trackedHeal);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            if (m == null || !m.Alive) { AutotestFail(record, label, "subject_lost", selector, true); yield break; }
            if (lurking && (m.Mech == null || !m.Mech.Disguised))
            {
                AutotestFail(record, label, "revealed_while_framing", string.Format(CultureInfo.InvariantCulture,
                    "member={0},uses={1}->{2},hp={3:F1}->{4:F1},distance_m={5:F1}", m.FamilyId, usesBeforeFraming, m.DevMechanicUses(mechanic),
                    hpBeforeFraming, m.Character.Health != null ? m.Character.Health.CurrentHealth : 0f,
                    Vector3.Distance(player.transform.position, m.Character.transform.position)), true);
                yield break;
            }
            if (mechanic == BestiaryMechanic.Charge || mechanic == BestiaryMechanic.Leap)
            {
                string spaced = null;
                for (int tries = 0; tries < 3; tries++)
                {
                    spaced = BestiaryP5StrikeSpacing(m, player, mechanic, record.Notes);
                    if (spaced != "out_of_range") break;
                    yield return null;
                    if (m == null || !m.Alive) { spaced = "subject_lost"; break; }
                }
                if (spaced != null) { AutotestFail(record, label, spaced, null, true); yield break; }
            }
            if (mechanic == BestiaryMechanic.Flank)
            {
                BestiaryMember partner = found[0];
                if (ReferenceEquals(partner, m) || partner == null || !partner.Alive || partner.Down)
                { AutotestFail(record, label, "need_flank_partner", selector, true); yield break; }
                if (!BestiaryP5PlaceFlank(player, partner, m, record))
                { AutotestFail(record, label, "no_flank_stand", selector, true); yield break; }
            }
            if (mechanic == BestiaryMechanic.Tether || mechanic == BestiaryMechanic.Turret)
            {
                // 这两种计数都在 Disengage 增加。取景会移动主角，必须在取景完毕后摆到触发边界外。
                var gait = BestiaryMechanicRules.FindGait(id);
                Vector3 center = mechanic == BestiaryMechanic.Tether ? m.Home : m.Character.transform.position;
                Vector3 landed;
                string miss;
                bool placed = false;
                landed = player.transform.position;
                // 炮台近身绕背，仍处在 AI 索敌范围内；拴桩按出生点算，不移动出生锚点。
                if (gait != null && mechanic == BestiaryMechanic.Turret && m.Mech != null)
                {
                    Vector3 facing = m.Mech.Facing;
                    for (int k = 0; k < 8 && !placed; k++)
                    {
                        Vector3 raw = center + Quaternion.Euler(0f, k * 45f, 0f) * -facing * 5f;
                        if (!SpawnPositionHelper.TryResolveReachableFrom(raw, center, 2f, 0f, out landed)) continue;
                        Vector3 delta = landed - center;
                        if (BestiaryP5Flat(landed, center) < 2f || BestiaryMechanicJudge.TurretCovers(gait, facing.x, facing.z, delta.x, delta.z)) continue;
                        player.SetPosition(landed);
                        if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                        placed = true;
                    }
                }
                if (!placed && gait != null) placed = BestiaryTeleportNear(center, gait.RangeMax + 3f, out landed, out miss);
                if (!placed) { AutotestFail(record, label, "no_stand_outside_" + id, selector, true); yield break; }
                record.Notes.Add("outside_" + id + "=" + BestiaryP5Flat(landed, center).ToString("F1", CultureInfo.InvariantCulture));
            }
            int before = trackedHeal ? _healUsesBeforeInjury : m.DevMechanicUses(mechanic);
            if (mechanic == BestiaryMechanic.Leap && record.Id == "BEST_AUTO_FXB1_REAL_LEAP")
                BestiaryFxB1WatchLeap(record, m);
            // 自然摸走与主动试招走同一失物账本。只认本次生成的原角色正在持有的那一格。
            bool naturalTheft = mechanic == BestiaryMechanic.Thief && before > 0 && m.Mech != null
                && raid.LostItems != null && raid.LostItems.Holding(m.Mech.Loot, m.Character)
                && _priorTrialResidents != null && !_priorTrialResidents.Contains(m);
            string why;
            bool killed = false;
            switch (mechanic)
            {
                case BestiaryMechanic.Heal:
                    if (trackedHeal && _shownFollower != null && _shownFollower.Alive)
                    {
                        if (m.DevMechanicUses(mechanic) > before && _shownFollower.Character.Health.CurrentHealth > _injuredFollowerHp)
                        { why = null; break; }
                        Vector3 origin = m.Character.transform.position, landed;
                        if (SpawnPositionHelper.TryResolveReachableFrom(origin + Vector3.right * 1.5f, origin, 2f, 0f, out landed)
                            && FieldAdventureRoute.IsWalkable(origin, landed)) _shownFollower.Character.SetPosition(landed);
                    }
                    why = raid.DevTriggerMechanic(mechanic, m, player);
                    break;
                case BestiaryMechanic.Thief:
                    why = naturalTheft ? null : raid.DevTriggerMechanic(mechanic, m, player);
                    break;
                case BestiaryMechanic.Headshot:
                    why = BestiaryHeadshotKill(m, player);
                    killed = why == null;
                    break;
                case BestiaryMechanic.ArmorGnaw:
                    why = BestiaryP5Gnaw(raid, m, player, record.Notes);
                    break;
                case BestiaryMechanic.Hear:
                {
                    Vector3 at = m.Character.transform.position + Vector3.right * 8f;
                    AIMainBrain.MakeSound(new AISound { pos = at, radius = 30f, fromTeam = player.Team, soundType = SoundTypes.combatSound, fromCharacter = player });
                    why = raid.DevTriggerMechanic(mechanic, m, player);
                    break;
                }
                case BestiaryMechanic.Charge:
                case BestiaryMechanic.Leap:
                    float untilReady = Time.realtimeSinceStartup + 10f;
                    why = id + "_not_ready";
                    do
                    {
                        if (!AutotestWriteAllowed(out gate) || ShouldAbort() || m == null || !m.Alive) break;
                        if (m.DevMechanicUses(mechanic) > before) { why = null; break; }
                        if (m.RushPhase == 0 && m.ShieldUntil <= 0f && m.Mech != null && !m.Mech.Leaping
                            && BestiaryP5StrikeSpacing(m, player, mechanic, record.Notes) == null)
                            why = raid.DevTriggerMechanic(mechanic, m, player);
                        if (why == null) break;
                        yield return WaitAutotestReal(0.25f);
                    } while (Time.realtimeSinceStartup < untilReady);
                    break;
                default:
                    why = raid.DevTriggerMechanic(mechanic, m, player);
                    if (why != null) break;
                    if (mechanic == BestiaryMechanic.Split || mechanic == BestiaryMechanic.Explode || mechanic == BestiaryMechanic.DeathField)
                    {
                        killed = HurtAutotestToDeath(m.Character, player);
                        if (!killed) why = "kill_failed";
                    }
                    else if (mechanic == BestiaryMechanic.Shell) why = BestiaryShellHits(m, player);
                    else if (mechanic == BestiaryMechanic.BoneCrack) why = BestiaryClearBoneCrack(record, player);
                    break;
            }
            if (killed) _autotest.LastKilled++;
            string metrics = "member=" + m.FamilyId + ",mechanic=" + id + ",uses_before=" + before;
            record.Notes.Add("trigger:" + metrics);
            if (why != null) { AutotestFail(record, label, why, metrics, true); yield break; }
            float until = Time.realtimeSinceStartup + (mechanic == BestiaryMechanic.Mount ? 15f : 3f);
            if (naturalTheft) record.Notes.Add("natural_theft:holder=" + m.Character.GetInstanceID() + ",slot=" + m.Mech.Loot);
            while (!naturalTheft && !BestiaryP5Observed(m, mechanic, before) && !ShouldAbort() && Time.realtimeSinceStartup < until) yield return null;
            bool observed = naturalTheft || BestiaryP5Observed(m, mechanic, before)
                || (mechanic == BestiaryMechanic.Summon && before > 0 && raid.Ecology.DevSummonFull(m));
            if (trackedHeal)
            {
                float healedHp = _shownFollower != null && _shownFollower.Alive ? _shownFollower.Character.Health.CurrentHealth : 0f;
                metrics += ",follower_hp=" + _injuredFollowerHp.ToString("F1", CultureInfo.InvariantCulture) + "->" + healedHp.ToString("F1", CultureInfo.InvariantCulture);
                observed &= healedHp > _injuredFollowerHp;
            }
            if (observed && watchMount) observed = BestiaryP11RetainMount(m);
            if (observed && verifyLatchSource)
            {
                observed = raid.Ecology.DevLatchFrom(m, player);
                if (observed) { _shownMember = m; _shownRecord = record; }
            }
            if (!observed && !ShouldAbort())
                AutotestFail(record, label, "target_mechanic_not_seen", metrics + ",uses_after=" + m.DevMechanicUses(mechanic), true);
            else if (observed)
            {
                if (BestiaryNeedsMechanicPhoto(record))
                {
                    _shownRecord = record;
                    _shownMember = m;
                    // 已从原角色读到机制回执。保护这只角色直到拍完，避免等截图时被附近另一营地击倒。
                    if (m != null && m.Alive) BestiaryProtectView(m.Character.Health);
                }
                record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics + ",uses_after=" + m.DevMechanicUses(mechanic)));
            }
            yield return WaitAutotestReal(0.6f);
        }

        private static bool BestiaryP5PlaceFlank(CharacterMainControl player, BestiaryMember front, BestiaryMember flanker, F3AutotestStepRecord record)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) return false;
            if (front.Character == null || flanker.Character == null || flanker.Down || front.FamilyIndex != flanker.FamilyIndex) return false;
            Vector3 origin = player.transform.position;
            Vector3 facing = Vector3.ProjectOnPlane(player.CurrentAimDirection, Vector3.up).normalized;
            if (facing.sqrMagnitude < 0.01f) return false;
            Vector3 right = Vector3.Cross(Vector3.up, facing);
            for (int i = 0; i <= 16; i++)
            {
                Vector3 stand = origin;
                if (i != 0 && !SpawnPositionHelper.TryResolveReachableFrom(origin + Quaternion.Euler(0f, (i - 1) * 45f, 0f)
                    * facing * (i <= 8 ? 10f : 18f), origin, 2f, 0f, out stand)) continue;
                Vector3 first;
                if (!SpawnPositionHelper.TryResolveReachableFrom(stand + facing * 2.5f, stand, 1.5f, 0f, out first)
                    || Vector3.Dot(first - stand, facing) < 1f) continue;
                float x, z;
                BestiaryMechanicJudge.FlankPoint(stand.x, stand.z, facing.x, facing.z, 0, out x, out z);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 second, behind;
                    if (!SpawnPositionHelper.TryResolveReachableFrom(stand + right * (side * 5f), stand, 1.5f, 0f, out second)
                        || BestiaryP5Flat(second, stand) < BestiaryP5Flat(first, stand) + 1f
                        || !SpawnPositionHelper.TryResolveReachableFrom(new Vector3(x, stand.y, z), second, 2f, 0f, out behind)) continue;
                    // 同一帧提交三处站位和生产包抄入口，避免取景再移动玩家或让狼走掉。
                    if (i != 0) player.SetPosition(stand);
                    front.Character.SetPosition(first);
                    flanker.Character.SetPosition(second);
                    if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                    record.Notes.Add("flank_stand:front=" + front.GetInstanceID() + ",flanker=" + flanker.GetInstanceID()
                        + ",front_m=" + BestiaryP11F(BestiaryP5Flat(first, stand)) + ",flanker_m=" + BestiaryP11F(BestiaryP5Flat(second, stand))
                        + ",destination=" + behind);
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 冲锋 / 高跳起手的距离门（生产 GaitStrikeReady：[RangeMin, RangeMax]，冲锋 6–25 m、高跳 4–12 m）。摆镜头要稳住 0.8 秒，
        /// 这期间它一直往主角跟前追（实机发起时 d=1.3 / 0.8，not_fired）。距离不在射程里（两头各留 1 m）就把主角挪到离它
        /// RangeMin + 3 m（不超过 RangeMax − 1 m）、和主角连通、同一层的点上，先沿镜头左右（一屏横向约 28 m，放得下），再试别的方向。
        /// 返回 null = 距离已在射程里；"out_of_range" = 挪过了，等一帧再核；其余是失败原因。
        /// </summary>
        private static string BestiaryP5StrikeSpacing(BestiaryMember m, CharacterMainControl player, BestiaryMechanic mechanic, List<string> notes)
        {
            BestiaryGait g = BestiaryMechanicRules.FindGait(BestiaryMechanicJudge.IdOf(mechanic));
            if (g == null) return "gait_missing";
            Vector3 at = m.Character.transform.position, from = player.transform.position;
            float lo = g.RangeMin + 1f, hi = g.RangeMax - 1f, d = BestiaryP5Flat(at, from);
            if (d >= lo && d <= hi)
            {
                notes.Add("strike_distance=" + d.ToString("F1", CultureInfo.InvariantCulture) + ",range=" + g.RangeMin.ToString("F0", CultureInfo.InvariantCulture)
                    + "-" + g.RangeMax.ToString("F0", CultureInfo.InvariantCulture));
                return null;
            }
            float want = Mathf.Min(hi, g.RangeMin + 3f);
            Camera camera = GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
            Vector3 right = camera != null ? Vector3.ProjectOnPlane(camera.transform.right, Vector3.up) : Vector3.right;
            if (right.sqrMagnitude < 0.01f) right = Vector3.right;
            right.Normalize();
            for (int k = 0; k < BestiaryP5SpacingYaw.Length; k++)
            {
                Vector3 landed;
                Vector3 dir = Quaternion.Euler(0f, BestiaryP5SpacingYaw[k], 0f) * right;
                if (!SpawnPositionHelper.TryResolveReachableFrom(at + dir * want, from, 1.5f, 0f, out landed)) continue;
                float landedD = BestiaryP5Flat(landed, at);
                if (Mathf.Abs(landed.y - at.y) > 2f || landedD < lo || landedD > hi) continue;
                player.SetPosition(landed);
                if (GameCamera.Instance != null) GameCamera.Instance.ForceSyncPos();
                notes.Add("strike_spacing=" + d.ToString("F1", CultureInfo.InvariantCulture) + "->" + landedD.ToString("F1", CultureInfo.InvariantCulture));
                return "out_of_range";
            }
            return "no_strike_range_point:d=" + d.ToString("F1", CultureInfo.InvariantCulture);
        }

        /// <summary>挪位方向（相对镜头右方的偏航角，度）：先左右，再斜着，最后前后（一屏纵向只有约 20 m）。</summary>
        private static readonly float[] BestiaryP5SpacingYaw = { 0f, 180f, 30f, -30f, 150f, -150f, 90f, -90f };

        private static float BestiaryP5Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        /// <summary>
        /// 啃耐久：生产 Gnaw 只啃主角身上护甲 / 头盔的官方耐久，两槽都没有可啃的就不记数（实机测试角色没穿头甲：d=3.8 仍 not_fired）。
        /// 有可啃的就照常发起；没有就临时插一顶本群系的百兽志头盔（ConfigureGear 给满耐久），同一帧内发起、读回耐久掉没掉、
        /// 插回原件（没有原件就拔掉）并销毁测试件。归还失败由会话退出与主角序列化前再试。
        /// </summary>
        private string BestiaryP5Gnaw(BestiaryRaid raid, BestiaryMember m, CharacterMainControl player, List<string> notes)
        {
            string pending = BestiaryP5RestoreHelmet();
            if (pending != null) return "test_helmet_restore:" + pending;
            Slot armorSlot = player.ArmorSlot(), helmSlot = player.HelmatSlot();
            if (BestiaryP5Gnawable(armorSlot) || BestiaryP5Gnawable(helmSlot))
            {
                notes.Add("gnaw_on=worn_gear");
                return raid.DevTriggerMechanic(BestiaryMechanic.ArmorGnaw, m, player);
            }
            if (helmSlot == null) return "no_helmet_slot";
            string prefix = m.FamilyId;
            int cut = prefix != null ? prefix.IndexOf('_') : -1;
            int biome = cut > 0 ? BestiaryItemIds.BiomeIndex(prefix.Substring(0, cut)) : -1;
            int helmId = BestiaryItemIds.Gear(biome >= 0 ? biome : 0, BestiaryItemIds.GearHead, false);
            if (!BossRushDynamicItemRegistry.EnsureRegistered(helmId)) return "test_helmet_not_registered:" + helmId;
            Item test;
            try { test = ItemAssetsCollection.InstantiateSync(helmId); }
            catch (Exception e) { return "test_helmet_threw:" + e.GetType().Name; }
            if (test == null) return "test_helmet_instantiate_failed:" + helmId;
            return BestiaryP5WithHelmet(helmSlot, test, delegate
            {
                float before = test.Durability;
                string why = raid.DevTriggerMechanic(BestiaryMechanic.ArmorGnaw, m, player);
                float after = test.Durability;
                notes.Add("gnaw_on=test_helmet:" + helmId + ",durability=" + before.ToString("F1", CultureInfo.InvariantCulture) + "->"
                    + after.ToString("F1", CultureInfo.InvariantCulture) + ",max=" + test.MaxDurability.ToString("F0", CultureInfo.InvariantCulture));
                if (why == null && !(after < before)) why = "test_helmet_not_gnawed";
                return why;
            });
        }

        private Slot _bestiaryP5HelmetSlot;
        private Item _bestiaryP5OriginalHelmet, _bestiaryP5TestHelmet;

        private string BestiaryP5WithHelmet(Slot slot, Item test, Func<string> exercise)
        {
            _bestiaryP5HelmetSlot = slot;
            _bestiaryP5OriginalHelmet = slot.Content;
            _bestiaryP5TestHelmet = test;
            string result, restore;
            try
            {
                Item unplugged;
                result = slot.Plug(test, out unplugged) && slot.Content == test ? exercise() : "helmet_slot_rejected";
            }
            catch (Exception e) { result = "test_helmet_threw:" + e.GetType().Name; }
            finally
            {
                restore = BestiaryP5RestoreHelmet();
            }
            return restore == null ? result : "test_helmet_restore:" + restore + (result == null ? string.Empty : ",exercise=" + result);
        }

        private string BestiaryP5RestoreHelmet()
        {
            if (_bestiaryP5HelmetSlot == null) return null;
            string problem = BestiaryPC3PutBack(_bestiaryP5HelmetSlot, _bestiaryP5OriginalHelmet, _bestiaryP5TestHelmet);
            if (problem != null) return problem;
            _bestiaryP5HelmetSlot = null;
            _bestiaryP5OriginalHelmet = _bestiaryP5TestHelmet = null;
            return null;
        }

        private static bool BestiaryP5Gnawable(Slot slot)
        {
            Item item = slot != null ? slot.Content : null;
            return item != null && item.MaxDurability > 0f && item.Durability > 0f;
        }

        /// <summary>以主角为来源打一下致死伤害、暴击率拉满（官方 Health.Hurt 按 critRate 定 crit，与枪械爆头同一个字段）。</summary>
        private static string BestiaryHeadshotKill(BestiaryMember m, CharacterMainControl player)
        {
            Health health = m.Character.Health;
            if (health == null || health.IsDead) return "member_dead";
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = health.CurrentHealth + health.MaxHealth;
                damage.damageType = DamageTypes.realDamage;
                damage.critRate = 1f;
                damage.toDamageReceiver = m.Character.mainDamageReceiver;
                damage.damagePoint = m.Character.transform.position + Vector3.up * 1.4f;
                health.Hurt(damage);
            }
            catch (Exception e) { return "hurt_threw:" + e.GetType().Name; }
            return health.IsDead ? null : "not_dead";
        }

        /// <summary>缩壳：以主角为来源连打四下小伤（每下生命上限的 2%），连着挨够数就该缩。</summary>
        private static string BestiaryShellHits(BestiaryMember m, CharacterMainControl player)
        {
            Health health = m.Character.Health;
            for (int k = 0; k < 4 && health != null && !health.IsDead; k++)
            {
                try
                {
                    DamageInfo damage = new DamageInfo(player);
                    damage.damageValue = Mathf.Max(1f, health.MaxHealth * 0.02f);
                    damage.ignoreArmor = true;
                    damage.toDamageReceiver = m.Character.mainDamageReceiver;
                    damage.damagePoint = m.Character.transform.position + Vector3.up;
                    health.Hurt(damage);
                }
                catch (Exception e) { return "hurt_threw:" + e.GetType().Name; }
            }
            return health == null ? "no_health" : null;
        }

        /// <summary>
        /// 骨折挂的是官方 BoneCrackBuff（真实状态）：核到挂上了就当场摘掉，测试角色不带着骨折回基地。
        /// 计数由 mech_ge 核；这里只核官方状态确实在主角身上。
        /// </summary>
        private static string BestiaryClearBoneCrack(F3AutotestStepRecord record, CharacterMainControl player)
        {
            Duckov.Buffs.Buff crack = Duckov.Utilities.GameplayDataSettings.Buffs.BoneCrackBuff;
            if (crack == null) return "no_bone_crack_buff";
            bool had = player.HasBuff(crack.ID);
            if (had) player.RemoveBuff(crack.ID, false);
            record.Notes.Add("bone_crack_buff=" + (had ? "present,removed" : "missing"));
            return had ? null : "bone_crack_buff_missing";
        }

        /// <summary>mech_ge / mech_clean（只读）。</summary>
        private F3AutotestAssertion EvaluateBestiaryP5Assert(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid != null) _bestiaryP5Raid = raid;
            switch (Arg(args, 0))
            {
                case "mech_ge":
                {
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    string id = Arg(args, 1);
                    BestiaryMechanic mechanic = BestiaryMechanicJudge.Parse(id);
                    if (mechanic == BestiaryMechanic.None) return AutotestAssertion(label, "FAIL", "unknown_mechanic", id);
                    int uses = raid.DevMechanicUses(mechanic), want = ArgInt(args, 2, 1);
                    return AutotestBool(label, uses >= want, "mechanic_not_seen", "mechanic=" + id + ",uses=" + uses + ",want=" + want);
                }
                case "mech_clean":
                {
                    BestiaryRaid seen = raid != null ? raid : _bestiaryP5Raid;
                    if (seen == null) return AutotestAssertion(label, "FAIL", "no_bestiary_raid_seen", null);
                    int states;
                    bool effects, listening;
                    string metrics = seen.DevMechanicResidue(out states, out effects, out listening);
                    bool closed = !ReferenceEquals(raid, seen);
                    bool clean = states == 0 && !effects && (!closed || !listening);
                    return AutotestBool(label, clean, "mechanic_residue", metrics + ",raid_closed=" + closed);
                }
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }
    }
}
#endif
