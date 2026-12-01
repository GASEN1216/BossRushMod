// ============================================================================
// BestiaryEcologyWards.cs - 习性层给消耗品开的口子（PC1；BestiaryEcology 的 partial）
// ============================================================================
// 运行时在 BestiaryConsumables.cs。这里只做三件事，都复用习性层现成的私有状态与方法，不另起第二套：
//   1. WardClear：潮苔膏 / 暖炉贴用掉时摘主角身上的糊泥（ClearMud）、吸附（松开）、百兽志减速（ClearSlow）。
//   2. WardRepel：每秒处理成员（TickMember）时一行调；蜂蜡烛 / 驱兽烟在生效、这个家族该怕、在圈里，就背着蜡烛 / 主角跑一段
//      （BestiaryFleeCause.Ward，RepelFleeSeconds 秒；跑完还在圈里就再赶一次）。逃跑就是 StartFlee（压感知、清目标、挑一段背离的
//      目的地、发寻路、跑步），之后由 HoldFlee 每秒压住（官方 AI 每 0.15 秒重寻路也压得住，同其它逃跑）。烟的来处是主角（威胁角色），
//      蜡烛没有威胁角色：先把蜡烛位置写进 ThreatPosition，StartFlee 对 Ward 且没有威胁角色时就背着它跑。本文件不碰官方 AI 字段。
//   3. 道钉夹要的成员只读访问（MemberCount / MemberAt / FamilyOf）。
// Dev 区块：全自动验收经真实的施加入口（ApplyMud、ApplyHitAffixes 的吸附、ApplySlow、AddBuff）试一次「中没中招」。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryEcology
    {
        /// <summary>被蜡烛 / 烟赶开的次数（F3 读数）。</summary>
        private int wardRepels;
        internal int WardRepels { get { return wardRepels; } }

        internal int MemberCount { get { return members.Count; } }

        internal BestiaryMember MemberAt(int i) { return i >= 0 && i < members.Count ? members[i] : null; }

        internal BestiaryFamily FamilyOf(BestiaryMember m)
        {
            return m != null && m.FamilyIndex >= 0 && m.FamilyIndex < families.Count ? families[m.FamilyIndex] : null;
        }

        /// <summary>摘掉 who 身上的糊泥 / 吸附 / 百兽志减速（按 wards 选）。吸附连同主角脸上那片墨一起撤（P11 的遮视野）。幂等。</summary>
        internal void WardClear(CharacterMainControl who, BestiaryWard wards)
        {
            if (who == null || disposed) return;
            if ((wards & BestiaryWard.Mud) != 0 && ReferenceEquals(mudOn, who)) ClearMud();
            if ((wards & BestiaryWard.Latch) != 0 && ReferenceEquals(latchOn, who))
            {
                BestiaryAbilityFx.Puff(who.transform.position, BestiaryFxStyle.Aurora);
                latchBy = null;
                latchOn = null;
                CloseVeil();
            }
            if ((wards & BestiaryWard.Slow) != 0)
                for (int i = 0; i < slows.Length; i++)
                    if (ReferenceEquals(slows[i].Who, who)) ClearSlow(slows[i]);
        }

        /// <summary>TickMember 一行调：该被蜡烛 / 烟赶开就开跑并返回 true（这一秒不再起别的习性）。都没生效时一次判断返回。</summary>
        private bool WardRepel(BestiaryMember m, BestiaryFamily family, Vector3 pos, float now)
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            BestiaryConsumableRuntime wards = module != null ? module.Consumables : null;
            if (wards == null || !wards.Repelling(now)) return false;
            Vector3 from;
            CharacterMainControl threat;
            if (!wards.RepelSource(family, pos, now, out from, out threat)) return false;
            if (threat == null) m.ThreatPosition = from;
            StartFlee(m, BestiaryFleeCause.Ward, threat, now);
            if (m.Mode != BestiaryEcoMode.Flee) return false;
            wardRepels++;
            return true;
        }

#if BOSSRUSH_DEV
        /// <summary>
        /// F3 全自动：经真实的施加入口对 p 试一次 ward 对应的那种状态，返回中没中招。糊泥走 ApplyMud；吸附走 ApplyHitAffixes
        /// （by 当咬人的那只，只带吸附一条词条、必中）；减速走 ApplySlow；毒走 AddBuff。试完由 DevWardCleanup 摘掉。
        /// </summary>
        internal bool DevWardTry(CharacterMainControl p, BestiaryMember by, BestiaryWard ward, float now)
        {
            if (p == null) return false;
            switch (ward)
            {
                case BestiaryWard.Mud:
                    ApplyMud(by, p, BestiaryMechanicRules.FindAffix("mud"), now);
                    return ReferenceEquals(mudOn, p) && mudRecords.Count > 0;
                case BestiaryWard.Latch:
                    if (by == null) return false;
                    if (!ReferenceEquals(latchBy, null)) { latchBy = null; latchOn = null; CloseVeil(); }
                    ApplyHitAffixes(by, new BestiaryMechanicState { Latch = BestiaryMechanicRules.FindAffix("latch") }, p, now, true);
                    return ReferenceEquals(latchOn, p);
                case BestiaryWard.Slow:
                    ApplySlow(p, 0.3f, now + 2f, now);
                    for (int i = 0; i < slows.Length; i++) if (ReferenceEquals(slows[i].Who, p)) return true;
                    return false;
                case BestiaryWard.Poison:
                {
                    Duckov.Buffs.Buff poison = Duckov.Utilities.GameplayDataSettings.Buffs.Poison;
                    if (poison == null) return false;
                    AddBuff(p, BestiaryAbilityBuff.Poison, null);
                    return p.HasBuff(poison.ID);
                }
                default:
                    return false;
            }
        }

        /// <summary>F3 全自动：把试出来的状态摘干净（不论 ward 在不在）。</summary>
        internal void DevWardCleanup(CharacterMainControl p)
        {
            WardClear(p, BestiaryWard.Mud | BestiaryWard.Latch | BestiaryWard.Slow);
            Duckov.Buffs.Buff poison = Duckov.Utilities.GameplayDataSettings.Buffs.Poison;
            if (p != null && poison != null && p.HasBuff(poison.ID)) p.RemoveBuff(poison.ID, false);
        }

        /// <summary>F3 全自动：p 身上现在有没有这种状态（不施加）。</summary>
        internal bool DevWardOn(CharacterMainControl p, BestiaryWard ward)
        {
            if (p == null) return false;
            switch (ward)
            {
                case BestiaryWard.Mud: return ReferenceEquals(mudOn, p) && mudRecords.Count > 0;
                case BestiaryWard.Latch: return ReferenceEquals(latchOn, p);
                case BestiaryWard.Slow:
                    for (int i = 0; i < slows.Length; i++) if (ReferenceEquals(slows[i].Who, p)) return true;
                    return false;
                case BestiaryWard.Poison:
                {
                    Duckov.Buffs.Buff poison = Duckov.Utilities.GameplayDataSettings.Buffs.Poison;
                    return poison != null && p.HasBuff(poison.ID);
                }
                default: return false;
            }
        }
#endif
    }
}
