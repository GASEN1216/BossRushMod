#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP11.cs - 百兽志全自动验收：拟态与补做机制（P11 拟态、封箱胶带、骑乘、偷东西、吸附遮视野）
// ============================================================================
// 步骤在 Assets/Data/BestiaryAutotest.json 的 p11_* 阶段（BEST_AUTO_P11_*，清单 M_BESTIARY_13–20），排在 p1_ledger 之前：
// 本段打倒的怪会记进百兽志统计，P1 的 ledger_restore 按开跑前的原文整份换回。名单与分派各加一行在
// F3GameplayValidationAutotestBestiary.cs（tests/BestiaryAutotestTableGuard.py 核三方一致）。
// 拟态现形、叫坐骑、摸东西照旧走 P5 的 bestiary_trigger:mimic / mount / thief（BestiaryRaid.DevTriggerMechanic），这里补：
//   p11_mimic_force:<秒>        把这一趟的拟态当场排上（当作掷中、到点），等普通刷怪那一路（ContinueMimic）自己把它刷出来，
//                               核家族、装着箱子、沉着、没有图钉；天空岛核这一只出自固定出没点。
//   p11_tape:mimic|box          造一卷封箱胶带，经官方 Item.IsUsable / Use：拟态旁边能用、现形并定住；普通官方箱子旁边不能用，
//                               再经官方 CharacterMainControl.UseItem 走一遍「无法使用」提示，核没扣、没生效。看完就销毁。
//   p11_mount_watch:<秒>        盯着骑着的那一对：每 0.5 秒采样，骑手离坐骑超过 MountSlip、或连着两个 MountStuckSeconds 窗口
//                               坐骑没挪动而你还没贴身（判据 BestiaryMechanicJudge.MountStuck）就记卡住。
//   p11_mount_drop              先核骑着时骑手挨打只吃 MountGuard 倍（经官方受击入口打固定伤害），再打倒坐骑：骑手活着落地、能走、
//                               模型根回原位、落在坐骑旁边，落地后挨打照常。
//   p11_thief_bait:<件>         记下主角背包（含官方缓冲区）里每类物品的件数，再给几卷胶带当诱饵；p11_pack 按这份记录核失物回来了。
//   p11_lost_pickup             走到地上那件失物旁边，经官方 CharacterMainControl.PickupItem 捡起。
//   p11_lost_recall:<米>:<秒>   跑远让揣着失物的小偷被收回（失物落在它最后的位置并标图钉）。
//   p11_lost_return:call|dead   没结的失物送回：call 照撤离同一条路；dead 调主角倒下前缀（CharacterOnDeadPatch）调的同一个入口
//                               BestiaryLostItems.OnCharacterDead（不真的打倒主角：真倒下后官方遗体箱的先后留给人工清单）。
//   p11_thief_reclaim           按 p11_thief_bait 的基准收回诱饵胶带。
//   p11_dodge                   经官方 CharacterMainControl.Dash 翻滚一下（吸附该当场甩掉、墨当场撤）。
// 断言（只读）：p11_disguised:<家族>、p11_revealed:<家族>、p11_mounted:<家族>、p11_lost:held|ground|recovered|returned:<件>[:call|dead|scene]、
//   p11_pack、p11_veil:on|off、p11_clean（出图后读最后见过的那一趟）。
// 会写状态的入口第一句过 AutotestWriteAllowed（专用测试档门，F3AutotestOrchestratorGuard 的 MUST_GATE）。
// 拟态扑人、胶带、下马、被偷时的手感与声音只能人看（覆盖表 M_BESTIARY_20 是人工行）。
// ============================================================================

using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>骑乘减伤用例打的固定伤害、倍率允许的误差；盯骑乘时把主角放在坐骑多远处。</summary>
        private const float BestiaryP11ProbeDamage = 10f, BestiaryP11RatioTolerance = 0.05f, BestiaryP11ChaseMeters = 10f;

        /// <summary>最后见过的那一趟：出图后 p11_lost / p11_clean 读它（失物账与习性层对象关了还在）。</summary>
        private BestiaryRaid _bestiaryP11Raid;
        /// <summary>p11_thief_bait 记下的主角背包（含官方缓冲区）每类件数；p11_pack 按它核。</summary>
        private readonly Dictionary<int, int> _bestiaryP11Owned = new Dictionary<int, int>();
        /// <summary>诱饵胶带的基准件数（-1 = 没发过）；p11_lost:ground 记下的失物图钉（recovered 核它摘了）。</summary>
        private int _bestiaryP11BaitBaseline = -1, _bestiaryP11Pin;

        private BestiaryRaid BestiaryP11Raid()
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid != null) _bestiaryP11Raid = raid;
            return raid;
        }

        private static float BestiaryP11D(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        private static string BestiaryP11F(float value)
        {
            return value.ToString("F2", CultureInfo.InvariantCulture);
        }

        /// <summary>最近一只还活着、走法是拟态的百兽志怪（disguisedOnly 只挑还装着的）。</summary>
        private static BestiaryMember BestiaryP11NearestMimic(bool disguisedOnly)
        {
            foreach (BestiaryMember m in BestiaryMembers("any"))
            {
                BestiaryMechanicState st = m.Mech;
                if (st == null || st.BaseGait == null || st.BaseGait.Id != "mimic") continue;
                if (disguisedOnly && !st.Disguised) continue;
                return m;
            }
            return null;
        }

        /// <summary>最近一只骑着坐骑的骑手。</summary>
        private static BestiaryMember BestiaryP11Rider()
        {
            foreach (BestiaryMember m in BestiaryMembers("any"))
                if (m.Mech != null && m.Mech.Mounted && !ReferenceEquals(m.Mech.Steed, null)) return m;
            return null;
        }

        // ---------------- 拟态 ----------------

        private IEnumerator BestiaryP11MimicForce(F3AutotestStepRecord record, float seconds)
        {
            const string label = "p11_mimic_force";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null)); yield break; }
            string family = raid.DevMimicFamily();
            if (family == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_mimic_family", raid.DevMimicPlan())); yield break; }
            int before = BestiaryMembers(family).Count;
            int haunt0 = raid.SpawnedFrom(BestiaryPointSource.Haunt);
            string why = raid.DevForceMimic();
            if (why != null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", why, raid.DevMimicPlan())); yield break; }
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && (raid.DevMimicSpawned == 0 || BestiaryMembers(family).Count <= before))
            {
                yield return WaitAutotestReal(0.5f);
                if (!ReferenceEquals(BestiaryP11Raid(), raid)) { raid = null; break; }
            }
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "raid_closed_while_waiting", null)); yield break; }
            BestiaryMember m = null;
            foreach (BestiaryMember o in BestiaryMembers(family))
                if (o.Mech != null && o.Mech.Disguised) { m = o; break; }
            int hauntDelta = raid.SpawnedFrom(BestiaryPointSource.Haunt) - haunt0;
            string metrics = "family=" + family + ",plan={" + raid.DevMimicPlan() + "},haunt_delta=" + hauntDelta
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture)
                + (m != null ? ",member={" + raid.DevP11(m) + "},pin=" + raid.Pins.IdOn(m.Character) : string.Empty);
            string reason = null;
            if (raid.DevMimicSpawned == 0 || BestiaryMembers(family).Count <= before)
                reason = ShouldAbort() ? DescribeAbortReason() : "no_mimic_within_" + seconds.ToString("F0", CultureInfo.InvariantCulture) + "s";
            else if (m == null) reason = "mimic_not_disguised";
            else if (m.Mech.Box == null) reason = "mimic_has_no_crate";
            else if (!m.Dormant) reason = "mimic_not_lurking";
            else if (raid.Pins.IdOn(m.Character) != 0) reason = "mimic_has_map_pin";
            else if (raid.Biome.UsesHaunts && hauntDelta <= 0) reason = "mimic_not_from_haunt";
            record.Assertions.Add(AutotestAssertion(label, reason == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL", reason, metrics));
        }

        /// <summary>p11_disguised / p11_revealed：这个家族最近的一只装着（有箱子、沉着、没有图钉）或已现形（箱子没了、换回本家族招式）。</summary>
        private F3AutotestAssertion BestiaryP11MimicState(string label, BestiaryRaid raid, string family, bool disguised)
        {
            List<BestiaryMember> found = BestiaryMembers(family);
            BestiaryMember m = null;
            foreach (BestiaryMember o in found)
                if (o.Mech != null && o.Mech.Disguised == disguised) { m = o; break; }
            if (m == null)
                return AutotestAssertion(label, "FAIL", found.Count == 0 ? "no_member_of_family" : disguised ? "none_disguised" : "none_revealed", "family=" + family);
            BestiaryFamily fam = null;
            foreach (BestiaryFamily f in raid.DevFamilies) if (f.Id == family) fam = f;
            GameObject box = m.Mech.Box;
            string metrics = raid.DevP11(m) + ",pin=" + raid.Pins.IdOn(m.Character) + ",box_active=" + (box != null && box.activeInHierarchy);
            if (disguised)
            {
                if (box == null || !box.activeInHierarchy) return AutotestAssertion(label, "FAIL", "mimic_has_no_crate", metrics);
                if (!m.Dormant) return AutotestAssertion(label, "FAIL", "mimic_not_lurking", metrics);
                return AutotestBool(label, raid.Pins.IdOn(m.Character) == 0, "mimic_has_map_pin", metrics);
            }
            if (box != null) return AutotestAssertion(label, "FAIL", "crate_left_after_reveal", metrics);
            bool own = m.Ability != null && fam != null && m.Ability.Id == fam.Ability;
            return AutotestBool(label, own, "ability_not_switched_back", metrics + ",want=" + (fam != null ? fam.Ability : "?"));
        }

        // ---------------- 封箱胶带 ----------------

        private IEnumerator BestiaryP11Tape(F3AutotestStepRecord record, string target)
        {
            string label = "p11_tape:" + target, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            Item item = null;
            string metrics = "type=" + BestiaryItemIds.SealingTape, why;
            try
            {
                if (!BossRushDynamicItemRegistry.EnsureRegistered(BestiaryItemIds.SealingTape)) why = "tape_not_registered";
                else if ((item = ItemAssetsCollection.InstantiateSync(BestiaryItemIds.SealingTape)) == null) why = "tape_instantiate_failed";
                else if (item.GetComponent<BestiarySealingTapeUsage>() == null) why = "tape_has_no_usage_behavior";
                else
                {
                    string detail;
                    why = target == "box" ? BestiaryP11TapeBox(raid, player, item, out detail) : BestiaryP11TapeMimic(raid, player, item, out detail);
                    metrics += "," + detail;
                }
            }
            catch (Exception e) { why = "tape_threw:" + e.GetType().Name + ":" + e.Message; }
            finally
            {
                if (item != null)
                {
                    try { item.DestroyTree(); }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 封箱胶带用例销毁样品失败: " + e.Message); }
                }
            }
            record.Assertions.Add(AutotestAssertion(label, why == null ? "PASS" : "FAIL", why, metrics));
            yield return WaitAutotestReal(0.6f);
        }

        /// <summary>拟态旁边：经官方 IsUsable / Use 用上，最近那只现形（不扑）、定住、胶带计数涨。</summary>
        private static string BestiaryP11TapeMimic(BestiaryRaid raid, CharacterMainControl player, Item item, out string metrics)
        {
            metrics = "target=mimic";
            BestiaryMember m = BestiaryP11NearestMimic(true) ?? BestiaryP11NearestMimic(false);
            if (m == null) return "no_mimic_alive";
            bool wasDisguised = m.Mech.Disguised;
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(m.Character.transform.position, BestiaryMechanicJudge.TapeRange - 1.5f, out landed, out why)) return "teleport_" + why;
            int tapes0 = raid.DevTapes, reveals0 = raid.DevMechanicUses(BestiaryMechanic.Mimic);
            bool usable = item.IsUsable(player);
            metrics += ",family=" + m.FamilyId + ",was_disguised=" + wasDisguised + ",d=" + BestiaryP11F(BestiaryP11D(landed, m.Character.transform.position))
                + ",usable=" + usable;
            if (!usable) return "tape_not_usable_next_to_mimic";
            item.Use(player);
            bool rooted = m.Boosted && m.BoostSpeed < 0f;
            metrics += ",tapes=" + tapes0 + "->" + raid.DevTapes + ",reveals=" + reveals0 + "->" + raid.DevMechanicUses(BestiaryMechanic.Mimic)
                + ",after={" + raid.DevP11(m) + "},rush=" + m.RushPhase;
            if (raid.DevTapes != tapes0 + 1) return "tape_not_applied";
            if (m.Mech.Disguised || m.Mech.Box != null) return "mimic_not_revealed";
            if (wasDisguised && raid.DevMechanicUses(BestiaryMechanic.Mimic) <= reveals0) return "reveal_not_counted";
            if (!rooted) return "mimic_not_rooted";
            return m.RushPhase != 0 ? "mimic_still_pouncing" : null;
        }

        /// <summary>
        /// 普通官方箱子旁边（离每只拟态都超出 TapeRange + 2 米）：官方 IsUsable 说不能用；再经官方 UseItem 走一遍（只推「无法使用」提示就返回），
        /// 胶带还在、件数没变、胶带计数没涨。
        /// </summary>
        private static string BestiaryP11TapeBox(BestiaryRaid raid, CharacterMainControl player, Item item, out string metrics)
        {
            metrics = "target=box";
            var mimics = new List<Vector3>();
            foreach (BestiaryMember m in BestiaryMembers("any"))
                if (m.Mech != null && m.Mech.BaseGait != null && m.Mech.BaseGait.Id == "mimic") mimics.Add(m.Character.transform.position);
            InteractableLootbox best = null;
            float bestD = BestiarySearchRadius, clear = BestiaryMechanicJudge.TapeRange + 2f;
            foreach (InteractableLootbox box in UnityEngine.Object.FindObjectsOfType<InteractableLootbox>())
            {
                if (box == null || !box.isActiveAndEnabled || box.GetComponentInParent<BestiaryMember>() != null) continue;
                Vector3 at = box.transform.position;
                bool nearMimic = false;
                foreach (Vector3 p in mimics) if (BestiaryP11D(p, at) <= clear) nearMimic = true;
                float d = Vector3.Distance(at, player.transform.position);
                if (nearMimic || d >= bestD) continue;
                best = box;
                bestD = d;
            }
            if (best == null) return "no_official_box_within_" + BestiarySearchRadius.ToString("F0", CultureInfo.InvariantCulture) + "m";
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(best.transform.position, 1.5f, out landed, out why)) return "teleport_" + why;
            int tapes0 = raid.DevTapes, stack0 = item.StackCount;
            bool usable = item.IsUsable(player), can = raid.CanTape(player.transform.position);
            metrics += ",box=" + best.name + ",d=" + BestiaryP11F(BestiaryP11D(landed, best.transform.position)) + ",usable=" + usable + ",can_tape=" + can;
            if (usable || can) return "tape_usable_next_to_ordinary_box";
            player.UseItem(item);
            metrics += ",tapes=" + tapes0 + "->" + raid.DevTapes + ",stack=" + stack0 + "->" + (item != null && !item.IsBeingDestroyed ? item.StackCount : -1);
            if (item == null || item.IsBeingDestroyed) return "tape_consumed_by_refused_use";
            if (item.StackCount != stack0) return "tape_stack_changed";
            return raid.DevTapes != tapes0 ? "tape_applied_without_mimic" : null;
        }

        // ---------------- 骑乘 ----------------

        private IEnumerator BestiaryP11MountWatch(F3AutotestStepRecord record, float seconds)
        {
            const string label = "p11_mount_watch";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember rider = BestiaryP11Rider();
            if (raid == null || player == null || rider == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : player == null ? "no_player" : "no_mounted_rider", null));
                yield break;
            }
            BestiaryMember steed = rider.Mech.Steed;
            Vector3 landed;
            string why = null, moveWhy;
            if (!BestiaryTeleportNear(steed.Character.transform.position, BestiaryP11ChaseMeters, out landed, out moveWhy)) record.Notes.Add("mount_watch_move=" + moveWhy);
            BestiaryP11Poke(steed, player, 0.03f);
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, BestiaryMechanicJudge.MountStuckSeconds * 2f, 120f);
            float windowAt = started, maxSlip = 0f;
            Vector3 windowFrom = steed.Character.transform.position;
            int samples = 0, stuckWindows = 0, streak = 0, windows = 0;
            try
            {
                _autotest.PlayerExposed = true;
                RestoreProtectedPlayers();
                while (!ShouldAbort() && Time.realtimeSinceStartup < until)
                {
                    BestiaryKeepPlayerAlive();
                    if (!rider.Alive || rider.Mech == null || !rider.Mech.Mounted || !ReferenceEquals(rider.Mech.Steed, steed) || !steed.Alive)
                    {
                        why = "dismounted_while_watching";
                        break;
                    }
                    Vector3 s = steed.Character.transform.position;
                    float slip = BestiaryP11D(s, rider.Character.transform.position);
                    if (slip > maxSlip) maxSlip = slip;
                    if (slip > BestiaryMechanicJudge.MountSlip) { why = "rider_left_behind"; break; }
                    samples++;
                    float elapsed = Time.realtimeSinceStartup - windowAt;
                    if (elapsed >= BestiaryMechanicJudge.MountStuckSeconds)
                    {
                        windows++;
                        Vector3 moved = s - windowFrom, toPlayer = s - player.transform.position;
                        moved.y = 0f;
                        toPlayer.y = 0f;
                        if (BestiaryMechanicJudge.MountStuck(moved.sqrMagnitude, elapsed, toPlayer.sqrMagnitude)) { stuckWindows++; streak++; }
                        else streak = 0;
                        if (streak >= 2) { why = "pair_stuck"; break; }
                        windowAt = Time.realtimeSinceStartup;
                        windowFrom = s;
                        // 跑丢了就把主角放回追得到的距离，让这一对接着追。
                        if (toPlayer.magnitude > BestiaryP11ChaseMeters * 1.6f && !BestiaryTeleportNear(s, BestiaryP11ChaseMeters, out landed, out moveWhy))
                            record.Notes.Add("mount_watch_move=" + moveWhy);
                    }
                    yield return WaitAutotestReal(0.5f);
                }
            }
            finally { _autotest.PlayerExposed = false; }
            string metrics = "rider=" + rider.FamilyId + ",steed=" + steed.FamilyId + ",samples=" + samples + ",windows=" + windows + ",stuck_windows=" + stuckWindows
                + ",max_slip_m=" + BestiaryP11F(maxSlip) + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture);
            if (why == null && windows == 0) why = ShouldAbort() ? DescribeAbortReason() : "no_full_window";
            record.Assertions.Add(AutotestAssertion(label, why == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL", why, metrics));
        }

        /// <summary>打一下不打死（生命上限的 fraction），伤害来源是主角：让官方 AI 盯上主角。</summary>
        private static void BestiaryP11Poke(BestiaryMember m, CharacterMainControl player, float fraction)
        {
            Health health = m.Character == null ? null : m.Character.Health;
            if (health == null || health.IsDead) return;
            try
            {
                DamageInfo damage = new DamageInfo(player);
                damage.damageValue = Mathf.Max(1f, health.MaxHealth * fraction);
                damage.ignoreArmor = true;
                damage.toDamageReceiver = m.Character.mainDamageReceiver;
                damage.damagePoint = m.Character.transform.position;
                health.Hurt(damage);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 骑乘用例挑衅失败: " + e.Message); }
        }

        /// <summary>经官方受击入口（DamageReceiver.Hurt，减伤登记在它的前缀里）打一下固定伤害，量掉了多少血，量完回满。</summary>
        private static float BestiaryP11Lost(BestiaryMember m, CharacterMainControl source)
        {
            Health health = m.Character.Health;
            DamageReceiver receiver = m.Character.mainDamageReceiver;
            health.SetHealth(health.MaxHealth);
            float before = health.CurrentHealth;
            DamageInfo info = new DamageInfo(source);
            info.damageValue = BestiaryP11ProbeDamage;
            info.ignoreArmor = true;
            info.ignoreDifficulty = true;
            info.critRate = 0f;
            info.damagePoint = receiver.transform.position;
            receiver.Hurt(info);
            float lost = before - health.CurrentHealth;
            health.SetHealth(health.MaxHealth);
            return lost;
        }

        private IEnumerator BestiaryP11MountDrop(F3AutotestStepRecord record)
        {
            const string label = "p11_mount_drop";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember rider = BestiaryP11Rider();
            if (raid == null || player == null || rider == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : player == null ? "no_player" : "no_mounted_rider", null));
                yield break;
            }
            BestiaryMember steed = rider.Mech.Steed;
            string why = null;
            float mounted = -1f, onFoot = -1f;
            try { mounted = BestiaryP11Lost(rider, player); }
            catch (Exception e) { why = "probe_threw:" + e.GetType().Name; }
            Vector3 at = steed.Character.transform.position;
            bool killed = why == null && HurtAutotestToDeath(steed.Character, player);
            if (killed) _autotest.LastKilled++;
            yield return WaitAutotestReal(0.8f);
            CharacterMainControl c = rider.Character;
            bool moving = c != null && c.movementControl != null && c.movementControl.MovementEnabled;
            float lift = c != null && c.characterModel != null ? c.characterModel.transform.localPosition.magnitude : -1f;
            float off = c != null ? BestiaryP11D(c.transform.position, at) : -1f;
            if (why == null && rider.Alive)
            {
                try { onFoot = BestiaryP11Lost(rider, player); }
                catch (Exception e) { why = "probe_threw:" + e.GetType().Name; }
            }
            float ratio = onFoot > 0f ? mounted / onFoot : -1f;
            string metrics = "rider=" + rider.FamilyId + ",steed=" + steed.FamilyId + ",steed_killed=" + killed + ",lost_mounted=" + BestiaryP11F(mounted)
                + ",lost_on_foot=" + BestiaryP11F(onFoot) + ",ratio=" + BestiaryP11F(ratio) + ",want=" + BestiaryP11F(BestiaryMechanicJudge.MountGuard)
                + ",movement=" + moving + ",model_lift=" + BestiaryP11F(lift) + ",off_steed_m=" + BestiaryP11F(off) + ",state={" + raid.DevP11(rider) + "}";
            if (why == null)
            {
                if (!killed) why = "steed_not_killed";
                else if (!rider.Alive) why = "rider_died_with_steed";
                else if (rider.Mech == null || rider.Mech.Mounted || !ReferenceEquals(rider.Mech.Steed, null)) why = "rider_still_mounted";
                else if (!moving) why = "rider_cannot_move";
                else if (lift > 0.05f) why = "model_still_lifted";
                else if (off > 3f) why = "rider_landed_far_from_steed";
                else if (onFoot <= 0f) why = "on_foot_probe_did_nothing";
                else if (Math.Abs(ratio - BestiaryMechanicJudge.MountGuard) > BestiaryP11RatioTolerance) why = "mounted_guard_ratio_off";
            }
            record.Assertions.Add(AutotestAssertion(label, why == null ? "PASS" : "FAIL", why, metrics));
        }

        // ---------------- 偷东西与失物 ----------------

        /// <summary>主角背包（递归）加官方缓冲区里这一类的件数（不数仓库：出击里仓库读不到，回基地才读得到）。</summary>
        private static int BestiaryP11Owned(int typeId)
        {
            int n = 0;
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null && main.CharacterItem != null && main.CharacterItem.Inventory != null)
                    n += CountInInventory(main.CharacterItem.Inventory, typeId, 0);
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 失物用例数背包失败: " + e.Message); }
            try { n += CountBufferedItems(typeId); }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 失物用例数缓冲区失败: " + e.Message); }
            return n;
        }

        private void BestiaryP11ThiefBait(F3AutotestStepRecord record, int count)
        {
            const string label = "p11_thief_bait";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_player_pack", null)); return; }
            if (!BossRushDynamicItemRegistry.EnsureRegistered(BestiaryItemIds.SealingTape)) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "tape_not_registered", null)); return; }
            string where, reason;
            if (_bestiaryP11BaitBaseline < 0) _bestiaryP11BaitBaseline = CountOwnedItems(BestiaryItemIds.SealingTape, out where);
            bool given = GiveAutotestItems(BestiaryItemIds.SealingTape, Mathf.Clamp(count, 1, 5), out reason);
            _bestiaryP11Owned.Clear();
            for (int i = 0; i < pack.Content.Count; i++)
            {
                Item it = pack.Content[i];
                if (it != null && !_bestiaryP11Owned.ContainsKey(it.TypeID)) _bestiaryP11Owned[it.TypeID] = BestiaryP11Owned(it.TypeID);
            }
            string metrics = "given=" + given + ",types=" + _bestiaryP11Owned.Count + ",bait_baseline=" + _bestiaryP11BaitBaseline;
            record.Assertions.Add(AutotestAssertion(label, given ? "PASS" : "FAIL", given ? null : reason, metrics));
        }

        private void BestiaryP11ThiefReclaim(F3AutotestStepRecord record)
        {
            const string label = "p11_thief_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            if (_bestiaryP11BaitBaseline < 0) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "not_baited", null)); return; }
            string where, after;
            int baseline = _bestiaryP11BaitBaseline, now = CountOwnedItems(BestiaryItemIds.SealingTape, out where), removed = 0;
            if (now > baseline) removed = RemoveOwnedItems(BestiaryItemIds.SealingTape, now - baseline);
            int left = CountOwnedItems(BestiaryItemIds.SealingTape, out after);
            _bestiaryP11BaitBaseline = -1;
            _bestiaryP11Owned.Clear();
            string metrics = "baseline=" + baseline + ",before=" + now + "(" + where + "),removed=" + removed + ",after=" + left + "(" + after + ")";
            record.Assertions.Add(AutotestBool(label, left == baseline, left > baseline ? "bait_not_reclaimed" : "below_baseline", metrics));
        }

        private IEnumerator BestiaryP11LostPickup(F3AutotestStepRecord record)
        {
            const string label = "action:p11_lost_pickup";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); yield break; }
            Vector3 at;
            int pin;
            Item item;
            if (raid.LostItems.DevFind(BestiaryLostState.Ground, out at, out pin, out item) < 0 || item == null)
            {
                AutotestFail(record, label, "nothing_on_ground", raid.LostItems.DevDescribe(), true);
                yield break;
            }
            Vector3 landed;
            string why;
            if (!BestiaryTeleportNear(item.transform.position, 1.2f, out landed, out why)) record.Notes.Add("lost_pickup_move=" + why);
            bool picked = false;
            string threw = null;
            try { picked = player.PickupItem(item); }
            catch (Exception e) { threw = "pickup_threw:" + e.GetType().Name; }
            record.Notes.Add("lost_pickup=" + picked + ",type=" + (item != null ? item.TypeID : 0));
            if (!picked) { AutotestFail(record, label, threw ?? "pickup_refused", raid.LostItems.DevDescribe(), true); yield break; }
            // 失物账每秒对一次账（BestiaryRaid.Tick → lost.Tick）。
            yield return WaitAutotestReal(BestiaryRules.TickSeconds + 0.6f);
        }

        private IEnumerator BestiaryP11LostRecall(F3AutotestStepRecord record, float meters, float seconds)
        {
            const string label = "action:p11_lost_recall";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); yield break; }
            Vector3 at;
            int pin;
            Item item;
            if (raid.LostItems.DevFind(BestiaryLostState.Held, out at, out pin, out item) < 0) { AutotestFail(record, label, "nothing_held", raid.LostItems.DevDescribe(), true); yield break; }
            BestiaryFar(record, meters);
            if (_autotest.StepFailed) yield break;
            float until = Time.realtimeSinceStartup + Mathf.Clamp(seconds, 10f, 120f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && raid.LostItems.DevFind(BestiaryLostState.Held, out at, out pin, out item) >= 0)
                yield return WaitAutotestReal(1f);
            record.Notes.Add("lost_recall:" + raid.LostItems.DevDescribe());
            if (raid.LostItems.DevFind(BestiaryLostState.Held, out at, out pin, out item) >= 0)
                AutotestFail(record, label, "thief_not_recalled_within_" + seconds.ToString("F0", CultureInfo.InvariantCulture) + "s", raid.LostItems.DevDescribe(), true);
        }

        private void BestiaryP11LostReturn(F3AutotestStepRecord record, string cause)
        {
            string label = "action:p11_lost_return:" + cause, gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            if (raid == null || player == null) { AutotestFail(record, label, raid == null ? "bestiary_raid_not_open" : "no_player", null, true); return; }
            if (raid.LostItems.Open == 0) { AutotestFail(record, label, "nothing_open", raid.LostItems.DevDescribe(), true); return; }
            // dead：主角倒下前缀（Patches/Combat/CharacterOnDeadPatch）调的就是这一个入口；不真的打倒主角。
            if (cause == "dead") BestiaryLostItems.OnCharacterDead(player);
            else raid.LostItems.DevReturnAll();
            record.Notes.Add("lost_return:" + raid.LostItems.DevDescribe());
        }

        /// <summary>p11_lost:&lt;状态&gt;:&lt;件&gt;[:call|dead|scene]：失物账读数；每件只结一次（摸走 = 捡回 + 送回 + 还在外）。</summary>
        private F3AutotestAssertion BestiaryP11AssertLost(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryP11Raid();
            BestiaryRaid seen = raid ?? _bestiaryP11Raid;
            if (seen == null) return AutotestAssertion(label, "FAIL", "no_bestiary_raid_seen", null);
            BestiaryLostItems lost = seen.LostItems;
            string state = Arg(args, 1);
            int want = ArgInt(args, 2, 1);
            string metrics = lost.DevDescribe() + ",raid_closed=" + (raid == null);
            if (lost.DevStolen != lost.DevRecovered + lost.DevReturned + lost.Open) return AutotestAssertion(label, "FAIL", "settled_twice_or_lost", metrics);
            Vector3 at;
            int pin;
            Item item;
            switch (state)
            {
                case "held":
                    if (lost.DevFind(BestiaryLostState.Held, out at, out pin, out item) < 0 || item == null) return AutotestAssertion(label, "FAIL", "nothing_held", metrics);
                    if (item.InInventory != null || item.PluggedIntoSlot != null) return AutotestAssertion(label, "FAIL", "stolen_item_still_in_a_pack", metrics);
                    return AutotestBool(label, lost.DevStolen >= want && lost.DevListening, lost.DevListening ? "too_few_stolen" : "not_listening_for_evac", metrics);
                case "ground":
                {
                    if (lost.DevFind(BestiaryLostState.Ground, out at, out pin, out item) < 0) return AutotestAssertion(label, "FAIL", "nothing_on_ground", metrics);
                    Vector3 pinAt;
                    bool pinned = pin != 0 && seen.Pins.TryPosition(pin, out pinAt) && BestiaryP11D(pinAt, at) < 1.5f;
                    _bestiaryP11Pin = pin;
                    metrics += ",pin=" + pin + ",item_free=" + (item != null && item.InInventory == null);
                    if (item == null || item.InInventory != null) return AutotestAssertion(label, "FAIL", "ground_item_missing", metrics);
                    if (!pinned) return AutotestAssertion(label, "FAIL", "lost_item_not_pinned", metrics);
                    return AutotestBool(label, lost.DevDropped >= want, "too_few_dropped", metrics);
                }
                case "recovered":
                    metrics += ",pin=" + _bestiaryP11Pin;
                    if (_bestiaryP11Pin != 0 && seen.Pins.Has(_bestiaryP11Pin)) return AutotestAssertion(label, "FAIL", "pin_left_after_pickup", metrics);
                    return AutotestBool(label, lost.DevRecovered >= want, "not_recovered", metrics);
                case "returned":
                {
                    if (lost.DevUnverified > 0) return AutotestAssertion(label, "FAIL", "return_not_verified", metrics);
                    string cause = Arg(args, 3);
                    BestiaryLostEvent last = lost.DevLastReturn;
                    bool causeOk = string.IsNullOrEmpty(cause)
                        || (cause == "call" && last == BestiaryLostEvent.ReturnCall)
                        || (cause == "dead" && last == BestiaryLostEvent.PlayerDead)
                        || (cause == "scene" && (last == BestiaryLostEvent.SceneChange || last == BestiaryLostEvent.Evacuated));
                    if (!causeOk) return AutotestAssertion(label, "FAIL", "returned_by_wrong_path", metrics);
                    if (raid == null && (lost.Open != 0 || lost.DevListening)) return AutotestAssertion(label, "FAIL", "ledger_open_after_raid", metrics);
                    return AutotestBool(label, lost.DevReturned >= want, "not_returned", metrics);
                }
            }
            return AutotestAssertion(label, "FAIL", "unknown_lost_state:" + state, metrics);
        }

        /// <summary>
        /// p11_pack：主角背包（含官方缓冲区）每类件数加上这一类还在外的失物（环带自己刷来的小偷也可能摸走一件），
        /// 与 p11_thief_bait 记下的一致——按类型与数量核每件失物要么回来了、要么还记在账上，没有凭空少掉或多出来。
        /// </summary>
        private F3AutotestAssertion BestiaryP11AssertPack(string label)
        {
            if (_bestiaryP11Owned.Count == 0) return AutotestAssertion(label, "FAIL", "no_pack_snapshot", null);
            BestiaryRaid raid = BestiaryP11Raid();
            BestiaryRaid seen = raid ?? _bestiaryP11Raid;
            var wrong = new List<string>();
            foreach (KeyValuePair<int, int> kv in _bestiaryP11Owned)
            {
                int now = BestiaryP11Owned(kv.Key), away = seen != null ? seen.LostItems.DevOutstanding(kv.Key) : 0;
                if (now + away != kv.Value) wrong.Add(kv.Key + ":" + kv.Value + "->" + now + "+" + away);
            }
            return AutotestBool(label, wrong.Count == 0, "pack_differs", "types=" + _bestiaryP11Owned.Count + ",wrong=" + string.Join(";", wrong.ToArray()));
        }

        // ---------------- 吸附遮视野 ----------------

        private IEnumerator BestiaryP11Dodge(F3AutotestStepRecord record)
        {
            const string label = "action:p11_dodge";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null) { AutotestFail(record, label, "no_player", null, true); yield break; }
            bool dashed = false;
            string threw = null;
            try { player.Dash(); }
            catch (Exception e) { threw = "dash_threw:" + e.GetType().Name; }
            if (threw != null) { AutotestFail(record, label, threw, null, true); yield break; }
            float until = Time.realtimeSinceStartup + 1f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until)
            {
                if (player.Dashing) dashed = true;
                if (dashed && !player.Dashing) break;
                yield return null;
            }
            record.Notes.Add("dodge=" + dashed);
            if (!dashed) AutotestFail(record, label, "dash_not_started", null, true);
            else yield return WaitAutotestReal(0.2f);
        }

        // ---------------- 只读断言 ----------------

        private F3AutotestAssertion EvaluateBestiaryP11Assert(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryP11Raid();
            switch (Arg(args, 0))
            {
                case "p11_disguised":
                case "p11_revealed":
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    return BestiaryP11MimicState(label, raid, Arg(args, 1), Arg(args, 0) == "p11_disguised");
                case "p11_mounted":
                {
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    BestiaryMember rider = null;
                    foreach (BestiaryMember m in BestiaryMembers(Arg(args, 1))) if (m.Mech != null && m.Mech.Mounted) { rider = m; break; }
                    if (rider == null) return AutotestAssertion(label, "FAIL", "no_rider_mounted", "family=" + Arg(args, 1));
                    BestiaryMember steed = rider.Mech.Steed;
                    CharacterMainControl c = rider.Character;
                    bool frozen = c.movementControl != null && !c.movementControl.MovementEnabled;
                    float slip = steed != null && steed.Character != null ? BestiaryP11D(steed.Character.transform.position, c.transform.position) : -1f;
                    string metrics = raid.DevP11(rider) + ",steed_family=" + (steed != null ? steed.FamilyId : "none") + ",movement_off=" + frozen + ",slip_m=" + BestiaryP11F(slip);
                    if (steed == null || !steed.Alive) return AutotestAssertion(label, "FAIL", "steed_missing", metrics);
                    if (!frozen) return AutotestAssertion(label, "FAIL", "rider_moves_on_its_own", metrics);
                    return AutotestBool(label, slip >= 0f && slip <= BestiaryMechanicJudge.MountSlip, "rider_not_on_steed", metrics);
                }
                case "p11_lost": return BestiaryP11AssertLost(label, args);
                case "p11_pack": return BestiaryP11AssertPack(label);
                case "p11_veil":
                {
                    if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
                    BestiaryFxLatchVeil veil = raid.DevVeil;
                    bool on = Arg(args, 1) != "off";
                    string metrics = "veil=" + (veil != null ? BestiaryP11F(veil.Fraction) : "none");
                    if (!on) return AutotestBool(label, veil == null, "veil_still_on", metrics);
                    if (veil == null) return AutotestAssertion(label, "FAIL", "no_veil", metrics);
                    return AutotestBool(label, veil.Fraction >= BestiaryMechanicJudge.VeilMin - 1e-4f && veil.Fraction <= BestiaryMechanicJudge.VeilMax + 1e-4f,
                        "veil_fraction_out_of_range", metrics);
                }
                case "p11_clean":
                {
                    BestiaryRaid seen = raid ?? _bestiaryP11Raid;
                    if (seen == null) return AutotestAssertion(label, "FAIL", "no_bestiary_raid_seen", null);
                    int residue;
                    string metrics = seen.DevP11Residue(out residue) + ",lost={" + seen.LostItems.DevDescribe() + "},raid_closed=" + (raid == null);
                    BestiaryLostItems lost = seen.LostItems;
                    bool ledger = lost.DevStolen == lost.DevRecovered + lost.DevReturned + lost.Open && lost.DevUnverified == 0
                        && (raid != null || (lost.Open == 0 && !lost.DevListening));
                    return AutotestBool(label, residue == 0 && ledger, residue != 0 ? "p11_residue" : "lost_ledger_not_settled", metrics);
                }
            }
            return AutotestAssertion(label, "FAIL", "assert_not_implemented", null);
        }
    }
}
#endif
