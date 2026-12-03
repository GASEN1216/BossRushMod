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
//   p11_thief_bait:<件>         核对包中按生产规则可被偷的官方止血绷带，补足差额，然后记录每类物品的数量供 p11_pack 对账。
//   p11_lost_pickup             走到地上那件失物旁边，经官方 CharacterMainControl.PickupItem 捡起。
//   p11_lost_recall:<米>:<秒>   跑远让揣着失物的小偷被收回（失物落在它最后的位置并标图钉）。
//   p11_lost_return:call|dead   没结的失物送回：call 照撤离同一条路；dead 调主角倒下前缀（CharacterOnDeadPatch）调的同一个入口
//                               BestiaryLostItems.OnCharacterDead（不真的打倒主角：真倒下后官方遗体箱的先后留给人工清单）。
//   p11_thief_reclaim           按本轮发放标识收回诱饵绷带，并核数量基线；取消或中断后由同一恢复入口收回。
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
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Data;
using Saves;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        /// <summary>骑乘减伤用例打的固定伤害、倍率允许的误差；盯骑乘时把主角放在坐骑多远处。</summary>
        private const float BestiaryP11ProbeDamage = 10f, BestiaryP11RatioTolerance = 0.05f, BestiaryP11ChaseMeters = 10f;

        /// <summary>最后见过的那一趟：出图后 p11_lost / p11_clean 读它（失物账与习性层对象关了还在）。</summary>
        private BestiaryRaid _bestiaryP11Raid;
        /// <summary>同一出击取样时携带与仍在外的每类总数，加上本次发的诱饵。</summary>
        private readonly Dictionary<int, int> _bestiaryP11Owned = new Dictionary<int, int>();
        private BestiaryRaid _bestiaryP11BaitRaid;
        private string _bestiaryP11BaitRun;
        /// <summary>
        /// 仓库每类件数的基线（null = 没有可用的）。生产送回先背包、满了进仓库（BestiaryLostItems.SendBack），出图回基地后
        /// p11_pack 要把仓库里多出来的算回去：2026-12-02 实机农场切图送回后背包 + 缓冲区的绷带 327→324，回收时连仓库一起数
        /// 却正好等于基准（仓库里这一类 6 件）。出击里仓库读得到就在 p11_thief_bait 当场记，读不到用进图前在基地记的那份
        /// （BestiaryEnterMap 调 BestiaryP11NoteStorage）；记的群系和本趟不同就不用。
        /// </summary>
        private Dictionary<int, int> _bestiaryP11Storage;
        private string _bestiaryP11StorageBiome;
        /// <summary>
        /// 偷东西的诱饵：官方止血绷带（物品库 #10，同 LastShiftYuXiang.BandageTypeId；价值 80，远低于小偷价值上限，不是装备、不带 Quest / Special）。
        /// 不能用本 Mod 物品：它们都带 Special 标签，按生产口径（BestiaryLostItems.Stealable）偷不走。
        /// </summary>
        private const int BestiaryP11BaitTypeId = 10;
        private const string BestiaryP11BaitTag = "BossRush_F3_P11_BaitRun";
        private static readonly int BestiaryP11BaitTagHash = BestiaryP11BaitTag.GetHashCode();
        /// <summary>背包与缓冲区的诱饵基线、用例新增件数，以及 p11_lost:ground 记下的失物图钉。</summary>
        private int _bestiaryP11BaitBaseline = -1, _bestiaryP11BaitAdded, _bestiaryP11Pin;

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
            raid.DevResetFamilyTrial();
            raid.DevHoldNatural = () => ReferenceEquals(_activeBestiaryStep, record) && !ShouldAbort();
            int before = BestiaryMembers(family).Count;
            int haunt0 = raid.SpawnedFrom(BestiaryPointSource.Haunt);
            var triedHaunts = new HashSet<int>();
            float nextHop = Time.realtimeSinceStartup;
            bool relocated = false;
            string why = raid.DevForceMimic();
            if (why != null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", why, raid.DevMimicPlan())); yield break; }
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, 5f, 590f);
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && (raid.DevMimicSpawned == 0 || BestiaryMembers(family).Count <= before))
            {
                yield return WaitAutotestReal(0.5f);
                if (!ReferenceEquals(BestiaryP11Raid(), raid)) { raid = null; break; }
                // 官方营地醒着的人占满性能上限时，拟态这一道（同普通刷怪的名额门）一秒都轮不上：离开营地一次，让距离休眠放出名额。
                if (!relocated && raid.DevMimicSpawned == 0 && !raid.Biome.UsesHaunts && raid.DevBlockNow == BestiarySpawnBlock.OfficialActive)
                {
                    relocated = true;
                    BestiaryQuietRelocate(record, raid);
                }
                if (raid.DevMimicSpawned == 0 && raid.Biome.UsesHaunts && Time.realtimeSinceStartup >= nextHop)
                {
                    string hop = BestiaryP7HauntHop(raid.Biome, triedHaunts);
                    if (hop != null) record.Notes.Add("mimic_haunt=" + hop);
                    nextHop = Time.realtimeSinceStartup + (hop != null && hop.Contains("@") ? BestiaryP7HauntHopSeconds : 0.5f);
                }
            }
            if (raid == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "raid_closed_while_waiting", null)); yield break; }
            BestiaryMember m = null;
            foreach (BestiaryMember o in BestiaryMembers(family))
                if (o.Mech != null && o.Mech.Disguised) { m = o; break; }
            int hauntDelta = raid.SpawnedFrom(BestiaryPointSource.Haunt) - haunt0;
            string metrics = "family=" + family + ",plan={" + raid.DevMimicPlan() + "},pipeline={" + raid.DevPipeline() + "},haunt_delta=" + hauntDelta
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

        // 单只拟态从靠近/受击起锁定。用步骤引用辨别「曾绑定」，Unity 销毁后的伪 null 只能导致失败。
        private bool BestiaryP11SelectMimic(F3AutotestStepRecord record, string family, List<BestiaryMember> found, ref BestiaryMember candidate)
        {
            if (record == null || !record.Id.StartsWith("BEST_AUTO_P11_MIMIC_", StringComparison.Ordinal)) return true;
            BestiaryMember target = ReferenceEquals(_shownRecord, record) ? _shownMember : candidate;
            candidate = null;
            if (target == null || !target.Alive || target.FamilyId != family) return false;
            foreach (BestiaryMember member in found)
            {
                if (!ReferenceEquals(member, target)) continue;
                _shownRecord = record;
                _shownMember = candidate = target;
                return true;
            }
            return false;
        }

        /// <summary>p11_disguised / p11_revealed：核同一只的箱子、图钉、现形与家族招式。</summary>
        private F3AutotestAssertion BestiaryP11MimicState(string label, BestiaryRaid raid, string family, bool disguised)
        {
            _shownMimicDisguised = disguised;
            List<BestiaryMember> found = BestiaryMembers(family);
            BestiaryMember m = null;
            foreach (BestiaryMember candidate in found)
                if (candidate.Mech != null && candidate.Mech.Disguised == disguised) { m = candidate; break; }
            if (!BestiaryP11SelectMimic(_activeBestiaryStep, family, found, ref m))
                return AutotestAssertion(label, "FAIL", "tracked_mimic_lost", "family=" + family);
            if (m != null && (m.Mech == null || m.Mech.Disguised != disguised))
                return AutotestAssertion(label, "FAIL", "tracked_mimic_state_mismatch", "family=" + family);
            if (m == null)
                return AutotestAssertion(label, "FAIL", found.Count == 0 ? "no_member_of_family" : disguised ? "none_disguised" : "none_revealed", "family=" + family);
            BestiaryFamily fam = null;
            foreach (BestiaryFamily f in raid.DevFamilies) if (f.Id == family) fam = f;
            _shownRecord = _activeBestiaryStep;
            _shownMember = m;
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

        private BestiaryMember _bestiaryMountRider, _bestiaryMountSteed;
        private Health _bestiaryMountRiderShield, _bestiaryMountSteedShield;

        private bool BestiaryP11RetainMount(BestiaryMember rider)
        {
            string gate;
            if (!AutotestWriteAllowed(out gate)) return false;
            BestiaryMember steed = rider != null && rider.Mech != null ? rider.Mech.Steed : null;
            if (BestiaryP11MountBreak(rider, steed) != null) return false;
            if (!ReferenceEquals(_bestiaryMountRider, null))
                return ReferenceEquals(_bestiaryMountRider, rider) && ReferenceEquals(_bestiaryMountSteed, steed);

            _bestiaryMountRider = rider;
            _bestiaryMountSteed = steed;
            // 保持这对活体完成连续验收。死亡、脱离、位移和骑手移动控制照常检查。
            Health riderHealth = rider.Character.Health, steedHealth = steed.Character.Health;
            if (!riderHealth.Invincible) { _bestiaryMountRiderShield = riderHealth; riderHealth.SetInvincible(true); }
            if (!steedHealth.Invincible) { _bestiaryMountSteedShield = steedHealth; steedHealth.SetInvincible(true); }
            return true;
        }

        private void BestiaryP11ReleaseMount()
        {
            BestiaryP11ReleaseMountShield(ref _bestiaryMountRiderShield);
            BestiaryP11ReleaseMountShield(ref _bestiaryMountSteedShield);
            _bestiaryMountRider = _bestiaryMountSteed = null;
        }

        private IEnumerator BestiaryP11VeilDown(F3AutotestStepRecord record, string family)
        {
            const string label = "kill";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember source = _shownMember;
            if (raid == null || !ReferenceEquals(_shownRecord, record) || source == null || !source.Alive || source.FamilyId != family
                || !raid.Ecology.DevLatchFrom(source, player))
            { AutotestFail(record, label, "tracked_latch_source_missing", family, true); yield break; }
            int instance = source.Character.GetInstanceID();
            // 这一只刚在触发前完成真实取景。再次找镜头会消耗吸附有效期，影响击倒清理判据。
            if (!HurtAutotestToDeath(source.Character, player)) { AutotestFail(record, label, "kill_failed", family, true); yield break; }
            _autotest.LastKilled++;
            string metrics = "source=player,family=" + family + ",instance=" + instance;
            record.Assertions.Add(AutotestAssertion(label, "PASS", null, metrics));
            AutotestLog(record.Id, "kill", metrics);
        }

        private static void BestiaryP11ReleaseMountShield(ref Health shield)
        {
            Health owned = shield;
            shield = null;
            if (owned == null) return;
            try { owned.SetInvincible(false); }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 还原骑乘对象的无敌状态失败: " + e.Message); }
        }

        private IEnumerator BestiaryP11MountWatch(F3AutotestStepRecord record, float seconds)
        {
            const string label = "p11_mount_watch";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); yield break; }
            BestiaryRaid raid = BestiaryP11Raid();
            CharacterMainControl player = CharacterMainControl.Main;
            BestiaryMember rider = _bestiaryMountRider, steed = _bestiaryMountSteed;
            string cause = BestiaryP11MountBreak(rider, steed);
            if (raid == null || player == null || cause != null || !ReferenceEquals(rider.Ecology, raid.Ecology))
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : player == null ? "no_player"
                    : cause ?? "mounted_pair_from_other_raid", null));
                BestiaryP11ReleaseMount();
                yield break;
            }
            Vector3 landed;
            string why = null, moveWhy;
            if (!BestiaryTeleportNear(steed.Character.transform.position, BestiaryP11ChaseMeters, out landed, out moveWhy)) record.Notes.Add("mount_watch_move=" + moveWhy);
            float started = Time.realtimeSinceStartup, until = started + Mathf.Clamp(seconds, BestiaryMechanicJudge.MountStuckSeconds * 2f, 120f);
            float windowAt = started, maxSlip = 0f, furthest = 0f;
            Vector3 startAt = steed.Character.transform.position, windowFrom = startAt;
            int samples = 0, stuckWindows = 0, streak = 0, windows = 0;
            // 盯的是「绑得住、追得动」，不是这一对能不能活：农场镇的守夜农夫与官方 scav 跟狼互为敌对（官方 Team.IsEnemy），
            // 2026-12-01 实机这一步 12 秒里就下了马、之后一只牧狼都不剩，而主角一枪没开。盯的这段时间这一对临时无敌
            // （官方 Health.SetInvincible，只挡伤害，AI、移动与骑乘照常），finally 还原；下马时记下是哪一头先出的事（cause）。
            try
            {
                Health shield = _bestiaryMountSteedShield;
                // 让这一次玩家来源的试探伤害照常进入官方 AI，再继续屏蔽场外伤害。
                if (shield != null) shield.SetInvincible(false);
                try { BestiaryP11Poke(steed, player, 0.03f); }
                finally { if (shield != null) shield.SetInvincible(true); }
                _autotest.PlayerExposed = true;
                RestoreProtectedPlayers();
                while (!ShouldAbort() && Time.realtimeSinceStartup < until)
                {
                    BestiaryKeepPlayerAlive();
                    cause = BestiaryP11MountBreak(rider, steed);
                    if (cause != null)
                    {
                        why = "dismounted_while_watching";
                        break;
                    }
                    Vector3 s = steed.Character.transform.position;
                    furthest = Mathf.Max(furthest, BestiaryP11D(s, startAt));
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
            finally
            {
                _autotest.PlayerExposed = false;
                BestiaryP11ReleaseMount();
            }
            string metrics = "rider=" + rider.FamilyId + ",steed=" + steed.FamilyId + ",samples=" + samples + ",windows=" + windows + ",stuck_windows=" + stuckWindows
                + ",max_slip_m=" + BestiaryP11F(maxSlip) + ",travel_m=" + BestiaryP11F(furthest)
                + ",seconds=" + (Time.realtimeSinceStartup - started).ToString("F1", CultureInfo.InvariantCulture)
                + (cause != null ? ",cause=" + cause : string.Empty);
            if (why == null && windows == 0) why = ShouldAbort() ? DescribeAbortReason() : "no_full_window";
            if (why == null && ShouldAbort()) why = DescribeAbortReason();
            if (why == null && furthest < BestiaryMechanicJudge.MountStuckMeters) why = "no_steed_travel";
            record.Assertions.Add(AutotestAssertion(label, why == null ? "PASS" : ShouldAbort() ? "SKIP" : "FAIL", why, metrics));
        }

        /// <summary>这一对还绑着返回 null；否则说明是哪一头先出的事（骑手 / 坐骑倒下、坐骑还活着骑手却落了地、换了一只坐骑）。</summary>
        private static string BestiaryP11MountBreak(BestiaryMember rider, BestiaryMember steed)
        {
            if (rider == null) return "no_tracked_rider";
            if (!rider.Alive) return "rider_dead";
            if (rider.Down) return "rider_down";
            if (steed == null) return "no_tracked_steed";
            if (!steed.Alive) return "steed_dead";
            if (steed.Down) return "steed_down";
            if (rider.Mech == null) return "rider_state_released";
            if (!rider.Mech.Mounted)
                return "alighted_steed_alive_slip_m=" + BestiaryP11F(BestiaryP11D(steed.Character.transform.position, rider.Character.transform.position));
            if (!ReferenceEquals(rider.Mech.Steed, steed)) return "steed_swapped";
            if (steed.Mech == null || !ReferenceEquals(steed.Mech.Rider, rider)) return "steed_link_missing";
            if (rider.Character.movementControl == null || rider.Character.movementControl.MovementEnabled) return "rider_moves_on_its_own";
            return null;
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
            string remount = null;
            if (raid != null && player != null && rider == null)
            {
                // 骑手骑过一次就不再自己叫坐骑（生产规则）：前一步盯着时落了地，这里经同一个 Dev 入口（bestiary_trigger:mount）再叫一只，
                // 刷出来骑上再测，不让前一步的结果连带这一步。
                yield return BestiaryP11Remount(raid, player);
                remount = _bestiaryP11Remount;
                record.Notes.Add("remount=" + remount);
                rider = BestiaryP11Rider();
            }
            if (raid == null || player == null || rider == null)
            {
                record.Assertions.Add(AutotestAssertion(label, "FAIL", raid == null ? "bestiary_raid_not_open" : player == null ? "no_player" : "no_mounted_rider",
                    remount != null ? "remount=" + remount : null));
                yield break;
            }
            BestiaryMember steed = rider.Mech.Steed;
            string why = null;
            yield return BestiaryFrameActor(record, steed.Character, label);
            if (ShouldAbort() || _autotest.StepFailed) yield break;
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
            if (why == null) { _shownMember = rider; _shownRecord = record; }
            record.Assertions.Add(AutotestAssertion(label, why == null ? "PASS" : "FAIL", why, metrics));
        }

        /// <summary>BestiaryP11Remount 的结果（null = 骑上了；否则是没骑上的原因）。</summary>
        private string _bestiaryP11Remount;

        /// <summary>最近一只走法是骑乘、还活着、没骑着的骑手：经 DevTriggerMechanic(Mount) 再叫一次坐骑，最多等 10 秒骑上。</summary>
        private IEnumerator BestiaryP11Remount(BestiaryRaid raid, CharacterMainControl player)
        {
            _bestiaryP11Remount = "no_mount_rider_alive";
            BestiaryMember rider = null;
            foreach (BestiaryMember m in BestiaryMembers("any"))
                if (!m.Down && m.Mech != null && m.Mech.BaseGait != null && m.Mech.BaseGait.Id == "mount") { rider = m; break; }
            if (rider == null) yield break;
            string why = raid.DevTriggerMechanic(BestiaryMechanic.Mount, rider, player);
            if (why != null) { _bestiaryP11Remount = "trigger_" + why; yield break; }
            float until = Time.realtimeSinceStartup + 10f;
            while (!ShouldAbort() && Time.realtimeSinceStartup < until && rider.Alive && (rider.Mech == null || !rider.Mech.Mounted))
                yield return WaitAutotestReal(0.5f);
            _bestiaryP11Remount = rider.Mech != null && rider.Mech.Mounted ? null : "steed_not_boarded_within_10s";
        }

        // ---------------- 偷东西与失物 ----------------

        /// <summary>主角背包（递归）加官方缓冲区里这一类的件数（不数仓库：出击里仓库读不到，回基地才读得到）。</summary>
        private static int BestiaryP11Owned(int typeId)
        {
            int n = 0;
            try
            {
                CharacterMainControl main = CharacterMainControl.Main;
                if (main != null && main.CharacterItem != null)
                {
                    n += CountInInventory(main.CharacterItem.Inventory, typeId, 0);
                    // 官方归还先 TryPlug；可手持物品可能在装备槽，而非原来的背包格子。
                    n += BestiaryP11Equipped(main.CharacterItem, typeId, 0);
                }
            }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 失物用例数背包失败: " + e.Message); }
            try { n += CountBufferedItems(typeId); }
            catch (Exception e) { ModBehaviour.DevLog("[Validation] 失物用例数缓冲区失败: " + e.Message); }
            return n;
        }

        private static int BestiaryP11Equipped(Item root, int typeId, int depth)
        {
            if (root == null || root.Slots == null || depth > 4) return 0;
            int count = 0;
            foreach (var slot in root.Slots)
            {
                Item piece = slot == null ? null : slot.Content;
                if (piece == null || piece.IsBeingDestroyed) continue;
                if (piece.TypeID == typeId) count += piece.Stackable ? piece.StackCount : 1;
                count += CountInInventory(piece.Inventory, typeId, 0) + BestiaryP11Equipped(piece, typeId, depth + 1);
            }
            return count;
        }

        /// <summary>进图前（还在基地）记一份仓库每类件数，给出图后的 p11_pack 当基线（BestiaryEnterMap 调；只读）。</summary>
        private void BestiaryP11NoteStorage(string biomeId)
        {
            _bestiaryP11Storage = BestiaryP11StorageCounts();
            _bestiaryP11StorageBiome = _bestiaryP11Storage != null ? biomeId : null;
        }

        /// <summary>仓库（递归，口径同 CountInInventory）每类件数；仓库读不到返回 null。</summary>
        private static Dictionary<int, int> BestiaryP11StorageCounts()
        {
            try
            {
                Inventory storage = PlayerStorage.Inventory;
                if (storage == null) return null;
                var counts = new Dictionary<int, int>();
                BestiaryP11Tally(storage, counts, 0);
                return counts;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[Validation] 失物用例数仓库失败: " + e.Message);
                return null;
            }
        }

        private static void BestiaryP11Tally(Inventory inventory, Dictionary<int, int> counts, int depth)
        {
            if (inventory == null || inventory.Content == null || depth > 4) return;
            foreach (Item item in inventory.Content)
            {
                if (item == null) continue;
                int n;
                counts.TryGetValue(item.TypeID, out n);
                counts[item.TypeID] = n + (item.Stackable ? Math.Max(1, item.StackCount) : 1);
                if (item.Inventory != null && !ReferenceEquals(item.Inventory, inventory)) BestiaryP11Tally(item.Inventory, counts, depth + 1);
            }
        }

        private void BestiaryP11SnapshotPack(Inventory pack, Dictionary<int, int> outstanding)
        {
            _bestiaryP11Owned.Clear();
            _bestiaryP11Owned[BestiaryP11BaitTypeId] = BestiaryP11Owned(BestiaryP11BaitTypeId);
            foreach (Item item in pack.Content)
                if (item != null && !_bestiaryP11Owned.ContainsKey(item.TypeID))
                    _bestiaryP11Owned[item.TypeID] = BestiaryP11Owned(item.TypeID);
            foreach (KeyValuePair<int, int> entry in outstanding)
            {
                int carried;
                if (!_bestiaryP11Owned.TryGetValue(entry.Key, out carried)) carried = BestiaryP11Owned(entry.Key);
                _bestiaryP11Owned[entry.Key] = carried + entry.Value;
            }
        }

        private void BestiaryP11ThiefBait(F3AutotestStepRecord record, int count)
        {
            const string label = "p11_thief_bait";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory pack = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (pack == null) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "no_player_pack", null)); return; }
            BestiaryRaid raid = BestiaryP11Raid();
            if (raid == null) { AutotestFail(record, label, "bestiary_raid_not_open", null, true); return; }
            Dictionary<int, int> outstanding = raid.LostItems.DevOutstandingCounts();
            if (_bestiaryP11BaitRun != _autotest.Snapshot.RunId)
            {
                // 新一轮获准开跑前，共用恢复入口已经核过上一轮。取消时跳过的动作不能阻塞新会话。
                _bestiaryP11BaitRun = _autotest.Snapshot.RunId;
                _bestiaryP11BaitBaseline = -1;
                _bestiaryP11BaitAdded = 0;
            }
            if (_bestiaryP11BaitBaseline < 0 || !ReferenceEquals(raid, _bestiaryP11BaitRaid))
            {
                if (_bestiaryP11BaitAdded != 0) { AutotestFail(record, label, "previous_bait_not_reclaimed", "added=" + _bestiaryP11BaitAdded, true); return; }
                _bestiaryP11BaitRaid = raid;
                BestiaryP11SnapshotPack(pack, outstanding);
                _bestiaryP11BaitBaseline = _bestiaryP11Owned[BestiaryP11BaitTypeId];
                Dictionary<int, int> stored = BestiaryP11StorageCounts();
                if (stored != null) { _bestiaryP11Storage = stored; _bestiaryP11StorageBiome = raid.Biome.Id; }
                else if (_bestiaryP11StorageBiome != raid.Biome.Id) _bestiaryP11Storage = null;
            }
            int tier = raid.Biome.Tier;
            int want = Mathf.Clamp(count, 1, 5), existingBait;
            BestiaryLostItems.DevStealable(player, tier, BestiaryP11BaitTypeId, out existingBait);
            string reason = null;
            if (want > existingBait && !BestiaryP11ReserveBait(want - existingBait, out reason))
            { AutotestFail(record, label, reason, null, true); return; }
            // 偷窃按整叠价值判断。AddAt 直接放入空格，避免诱饵并进已有的数百件大叠。
            for (int n = existingBait; n < want; n++)
            {
                int slot = pack.GetFirstEmptyPosition();
                if (slot < 0 || slot >= pack.Capacity) { reason = "no_empty_bait_slot"; break; }
                Item bait = ItemAssetsCollection.InstantiateSync(BestiaryP11BaitTypeId);
                if (bait != null)
                {
                    try
                    {
                        bait.StackCount = 1;
                        bait.SetString(BestiaryP11BaitTag, _autotest.Snapshot.RunId);
                        if (bait.Stackable) throw new InvalidOperationException("bait_singleton_patch_inactive");
                        pack.AddAt(bait, slot);
                    }
                    catch (Exception e) { ModBehaviour.DevLog("[Validation] 诱饵放入异常: " + e.Message); }
                    if (bait.InInventory == pack)
                    {
                        _bestiaryP11BaitAdded += bait.Stackable ? bait.StackCount : 1;
                        continue;
                    }
                }
                if (bait != null) bait.DestroyTree();
                reason = "bait_insert_failed";
                break;
            }
            _bestiaryP11Owned[BestiaryP11BaitTypeId] = _bestiaryP11BaitBaseline + _bestiaryP11BaitAdded;
            // 诱饵要按生产口径（BestiaryLostItems.Stealable）真的偷得走：本 Mod 物品都带 Special 标签，偷不走（2026-12-01 实机胶带诱饵全红）。
            int baitStealable, stealable = BestiaryLostItems.DevStealable(player, tier, BestiaryP11BaitTypeId, out baitStealable);
            int baitAway;
            outstanding.TryGetValue(BestiaryP11BaitTypeId, out baitAway);
            string metrics = "bait_type=" + BestiaryP11BaitTypeId + ",types=" + _bestiaryP11Owned.Count + ",bait_baseline=" + _bestiaryP11BaitBaseline
                + ",bait_away=" + baitAway + ",open=" + raid.LostItems.Open + ",stealable=" + stealable
                + ",bait_stealable=" + existingBait + "->" + baitStealable + ",want=" + want + ",added=" + _bestiaryP11BaitAdded;
            record.Assertions.Add(AutotestBool(label, baitStealable >= want, reason ?? "bait_not_stealable", metrics));
        }

        // 先把本轮最多会发出的单件数写入现有恢复键。即使插入失败或中途退出，只有带本轮标识的实物可以收回。
        private bool BestiaryP11ReserveBait(int count, out string reason)
        {
            if (!AutotestWriteAllowed(out reason)) return false;
            AutotestSnapshot snapshot = _autotest == null ? null : _autotest.Snapshot;
            if (snapshot == null || !snapshot.HasBestiary || string.IsNullOrEmpty(snapshot.RunId)
                || snapshot.Slot != SavesSystem.CurrentSlot || SavesSystem.IsSaving)
            { reason = "bait_snapshot_unavailable"; return false; }
            try
            {
                snapshot.BestiaryBaitLimit = checked(snapshot.BestiaryBaitLimit + count);
                string json = EncodeAutotestSnapshot(snapshot);
                SavesSystem.Save<string>(AutotestSnapshotKey, json);
                if (SavesSystem.Load<string>(AutotestSnapshotKey) != json)
                { reason = "bait_snapshot_readback_failed"; return false; }
                BossRushSaveFileThrottle.RunSaveFile(() => SavesSystem.SaveFile(false));
                return true;
            }
            catch (Exception e) { reason = "bait_snapshot_failed:" + e.GetType().Name; return false; }
        }

        private static string BestiaryP11BaitOwner(Item item)
        {
            return item != null && item.TypeID == BestiaryP11BaitTypeId && item.Variables != null
                ? item.GetString(BestiaryP11BaitTagHash, null) : null;
        }

        // 官方保存所有 Variables，加载后仍是同一轮的独立样品。AddAndMerge、TryPlug、PlayerStorage.Push
        // 都读 Stackable / MaxStackCount，原有绷带仍按官方规则合并，单件样品无法拆分。
        [HarmonyPatch(typeof(Item), "MaxStackCount", MethodType.Getter)]
        private static class BestiaryP11BaitStackLimit
        {
            [HarmonyPostfix]
            internal static void Postfix(Item __instance, ref int __result)
            {
                if (__result > 1 && !string.IsNullOrEmpty(BestiaryP11BaitOwner(__instance))) __result = 1;
            }
        }

        // Inventory.Sort 直接按 TypeID 将整组送入 TryMerge，连不能堆叠的来源也摘下来 Combine。
        // 组内有样品时用官方「不合并该组」分支，Sort 照常把本组每个原件放回库存。
        [HarmonyPatch(typeof(Inventory), "TryMerge")]
        private static class BestiaryP11BaitSort
        {
            [HarmonyPrefix]
            internal static bool Prefix(IEnumerable<Item> itemsOfSameTypeID, ref List<Item> result, ref bool __result)
            {
                foreach (Item item in itemsOfSameTypeID)
                {
                    if (item == null) continue;
                    if (item.TypeID != BestiaryP11BaitTypeId) break;
                    if (string.IsNullOrEmpty(BestiaryP11BaitOwner(item))) continue;
                    result = null;
                    __result = false;
                    return false;
                }
                return true;
            }
        }

        // 官方 Combine 只复核目标能叠，对直接传入的单件来源也会加到目标。阻止 UI 或其它调用吃掉带标识的原件。
        [HarmonyPatch(typeof(Item), "Combine")]
        private static class BestiaryP11BaitCombine
        {
            [HarmonyPrefix]
            internal static bool Prefix(Item incomingItem) { return string.IsNullOrEmpty(BestiaryP11BaitOwner(incomingItem)); }
        }

        private static bool TryRestoreBestiaryP11Bait(AutotestSnapshot snapshot, out string detail)
        {
            detail = "bait_none";
            if (snapshot == null) return false;
            if (snapshot.BestiaryBaitLimit == 0) return true;
            if (!AutotestWriteAllowed(out detail) || !snapshot.HasBestiary || string.IsNullOrEmpty(snapshot.RunId)
                || snapshot.Slot != SavesSystem.CurrentSlot || SavesSystem.IsSaving) return false;
            try
            {
                if (IsBaseScene() && _instance != null && _instance._bestiaryP11BaitRun == snapshot.RunId
                    && _instance._bestiaryP11BaitRaid != null && _instance._bestiaryP11BaitRaid.LostItems.Open != 0)
                { detail = "bait_ledger_not_settled"; return false; }
                var main = CharacterMainControl.Main;
                var storage = PlayerStorage.Inventory;
                if (main == null || main.CharacterItem == null || main.CharacterItem.Inventory == null
                    || (storage == null && IsBaseScene()) || PlayerStorageBuffer.Instance == null)
                { detail = "bait_ownership_unavailable"; return false; }
                var live = new List<Item>();
                BestiaryP11CollectBait(main.CharacterItem, snapshot.RunId, live);
                if (storage != null)
                    foreach (Item root in storage.Content) BestiaryP11CollectBait(root, snapshot.RunId, live);
                var buffered = new List<Action>();
                foreach (ItemTreeData tree in PlayerStorageBuffer.Buffer)
                {
                    if (tree == null || tree.RootData == null) { detail = "bait_buffer_unreadable"; return false; }
                    foreach (ItemTreeData.DataEntry entry in tree.entries)
                    {
                        if (entry.typeID != BestiaryP11BaitTypeId) continue;
                        var tag = entry.variables.Find(v => v != null && v.Key == BestiaryP11BaitTag);
                        if (tag == null || tag.GetString() != snapshot.RunId) continue;
                        if (entry.StackCount != 1 || entry.slotContents.Count != 0 || entry.inventory.Count != 0)
                        { detail = "bait_buffer_not_singleton"; return false; }
                        if (entry == tree.RootData)
                        {
                            if (tree.entries.Count != 1) { detail = "bait_buffer_tree_unexpected"; return false; }
                            buffered.Add(() => PlayerStorageBuffer.Buffer.Remove(tree));
                        }
                        else buffered.Add(() =>
                        {
                            foreach (ItemTreeData.DataEntry parent in tree.entries)
                            {
                                parent.slotContents.RemoveAll(v => v.instanceID == entry.instanceID);
                                parent.inventory.RemoveAll(v => v.instanceID == entry.instanceID);
                            }
                            tree.entries.Remove(entry);
                        });
                    }
                }
                if (live.Count + buffered.Count > snapshot.BestiaryBaitLimit)
                { detail = "bait_exceeds_issue_limit"; return false; }
                foreach (Item item in live)
                    if (item.GetInt("Count".GetHashCode(), 1) != 1 || item.GetAllChildren(true, true).Count != 0)
                    { detail = "bait_live_not_singleton"; return false; }
                foreach (Item item in live)
                {
                    item.Detach();
                    if (item.ParentObject != null) { detail = "bait_detach_failed"; return false; }
                    item.DestroyTree();
                }
                foreach (Action remove in buffered) remove();
                detail = "bait_reclaimed=" + (live.Count + buffered.Count) + ",issue_limit=" + snapshot.BestiaryBaitLimit;
                return true;
            }
            catch (Exception e) { detail = "bait_reclaim_failed:" + e.GetType().Name; return false; }
        }

        private static void BestiaryP11CollectBait(Item root, string runId, List<Item> found)
        {
            if (root == null) return;
            foreach (Item item in root.GetAllChildren(true, false))
                if (!item.IsBeingDestroyed && BestiaryP11BaitOwner(item) == runId) found.Add(item);
        }

        private bool BestiaryP11BaitStorageDelta(out int delta)
        {
            delta = 0;
            Dictionary<int, int> stored = BestiaryP11StorageCounts();
            if (stored == null) return !IsBaseScene();
            if (_bestiaryP11Storage == null) return false;
            int before, after;
            _bestiaryP11Storage.TryGetValue(BestiaryP11BaitTypeId, out before);
            stored.TryGetValue(BestiaryP11BaitTypeId, out after);
            delta = after - before;
            return true;
        }

        private void BestiaryP11ThiefReclaim(F3AutotestStepRecord record)
        {
            const string label = "p11_thief_reclaim";
            string gate;
            if (!AutotestWriteAllowed(out gate)) { AutotestFail(record, label, gate, null, true); return; }
            if (_bestiaryP11BaitBaseline < 0) { record.Assertions.Add(AutotestAssertion(label, "FAIL", "not_baited", null)); return; }
            int warehouseDelta;
            if (!BestiaryP11BaitStorageDelta(out warehouseDelta)) { AutotestFail(record, label, "bait_storage_unreadable", null, true); return; }
            int baseline = _bestiaryP11BaitBaseline, added = _bestiaryP11BaitAdded;
            if (_bestiaryP11BaitRaid == null || (IsBaseScene() && _bestiaryP11BaitRaid.LostItems.Open != 0))
            { AutotestFail(record, label, "bait_ledger_not_settled", null, true); return; }
            int away;
            _bestiaryP11BaitRaid.LostItems.DevOutstandingCounts().TryGetValue(BestiaryP11BaitTypeId, out away);
            int now = BestiaryP11Owned(BestiaryP11BaitTypeId) + away + warehouseDelta;
            if (now != baseline + added)
            {
                AutotestFail(record, label, "bait_total_mismatch_before_reclaim", "baseline=" + baseline + ",added=" + added + ",now=" + now, true);
                return;
            }
            string restore;
            if (!TryRestoreBestiaryP11Bait(_autotest.Snapshot, out restore))
            { AutotestFail(record, label, "bait_restore_pending", restore, true); return; }
            int afterStorage;
            bool readable = BestiaryP11BaitStorageDelta(out afterStorage);
            int left = BestiaryP11Owned(BestiaryP11BaitTypeId) + away + afterStorage;
            int removed = Math.Max(0, Math.Min(added, now - left));
            _bestiaryP11BaitAdded -= removed;
            _bestiaryP11Owned[BestiaryP11BaitTypeId] = baseline + _bestiaryP11BaitAdded;
            if (_bestiaryP11BaitAdded == 0)
            {
                _bestiaryP11BaitBaseline = -1;
                _bestiaryP11BaitRaid = null;
                _bestiaryP11Owned.Clear();
                _bestiaryP11Storage = null;
            }
            string metrics = "baseline=" + baseline + ",before=" + now + ",added=" + added + ",removed=" + removed + ",after=" + left;
            record.Assertions.Add(AutotestBool(label, readable && removed == added && left == baseline, "bait_reclaim_mismatch", metrics));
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
        /// 仓库可读时加上它较基线（_bestiaryP11Storage）的增减，与 p11_thief_bait 记下的一致——按类型与数量核每件失物要么回来了、
        /// 要么还记在账上，没有凭空少掉或多出来。
        /// </summary>
        private F3AutotestAssertion BestiaryP11AssertPack(string label)
        {
            if (_bestiaryP11Owned.Count == 0) return AutotestAssertion(label, "FAIL", "no_pack_snapshot", null);
            BestiaryRaid raid = BestiaryP11Raid();
            BestiaryRaid seen = raid ?? _bestiaryP11Raid;
            // 套用仓库基线之后的数量差。回基地后必须能读取仓库，同时失物账必须结清。
            bool inRaid = raid != null && !IsBaseScene();
            Dictionary<int, int> stored = _bestiaryP11Storage != null ? BestiaryP11StorageCounts() : null;
            string error = BestiaryGuideJudges.PackEvidenceError(inRaid, _bestiaryP11Storage != null, stored != null);
            if (error != null) return AutotestAssertion(label, "FAIL", error, "types=" + _bestiaryP11Owned.Count);
            if (seen == null || !ReferenceEquals(seen, _bestiaryP11BaitRaid)) return AutotestAssertion(label, "FAIL", "wrong_bait_raid", null);
            if (!inRaid && seen.LostItems.Open != 0) return AutotestAssertion(label, "FAIL", "outstanding_after_raid", seen.LostItems.DevDescribe());
            Dictionary<int, int> outstanding = seen.LostItems.DevOutstandingCounts();
            var wrong = new List<string>();
            foreach (KeyValuePair<int, int> kv in _bestiaryP11Owned)
            {
                int now = BestiaryP11Owned(kv.Key), away;
                outstanding.TryGetValue(kv.Key, out away);
                int then = 0, later = 0;
                if (stored != null)
                {
                    _bestiaryP11Storage.TryGetValue(kv.Key, out then);
                    stored.TryGetValue(kv.Key, out later);
                }
                if ((!inRaid && away != 0) || !BestiaryGuideJudges.PackMatches(kv.Value, now, away, then, later))
                    wrong.Add(kv.Key + ":" + kv.Value + "->" + now + "+" + away + (later != then ? "+storage" + (later - then) : string.Empty));
            }
            string storage = stored != null ? "delta" : "in_raid";
            return AutotestBool(label, wrong.Count == 0, "pack_differs", "types=" + _bestiaryP11Owned.Count + ",storage=" + storage
                + ",wrong=" + string.Join(";", wrong.ToArray()));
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
                    BestiaryMember rider = _bestiaryMountRider, steed = _bestiaryMountSteed;
                    string family = Arg(args, 1);
                    string cause = BestiaryP11MountBreak(rider, steed);
                    if (cause != null || rider.FamilyId != family || !ReferenceEquals(rider.Ecology, raid.Ecology))
                        return AutotestAssertion(label, "FAIL", cause ?? "wrong_tracked_rider", "family=" + family);
                    CharacterMainControl c = rider.Character;
                    bool frozen = c.movementControl != null && !c.movementControl.MovementEnabled;
                    float slip = steed != null && steed.Character != null ? BestiaryP11D(steed.Character.transform.position, c.transform.position) : -1f;
                    string metrics = raid.DevP11(rider) + ",steed_family=" + steed.FamilyId + ",rider_instance=" + rider.GetInstanceID()
                        + ",steed_instance=" + steed.GetInstanceID() + ",movement_off=" + frozen + ",slip_m=" + BestiaryP11F(slip);
                    if (steed == null || !steed.Alive) return AutotestAssertion(label, "FAIL", "steed_missing", metrics);
                    if (!frozen) return AutotestAssertion(label, "FAIL", "rider_moves_on_its_own", metrics);
                    _shownMember = rider;
                    _shownRecord = _activeBestiaryStep;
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
