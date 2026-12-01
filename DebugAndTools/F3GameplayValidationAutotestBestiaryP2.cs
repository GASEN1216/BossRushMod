#if BOSSRUSH_DEV
// ============================================================================
// F3GameplayValidationAutotestBestiaryP2.cs - 百兽志全自动验收：P2 包（地图图钉、巢穴）的断言
// ============================================================================
// 只读：不刷、不打、不改存档；刷与打用现成动作（spawn / kill）。登记在 F3GameplayValidationAutotestBestiary.cs 的断言名单与分派里。
//   pinned:<家族>:on   这个家族有一只领队（不是手下）挂着图钉，图钉跟在它身上（1.5 m 内）；记下图钉编号。
//   pinned:<家族>:off  上一次 on 记下的图钉已经摘了（倒下、被收回之后）。
//   lair_pins          这一趟在家的巢穴都标了图钉（子场景已加载时；读数带每处巢穴的状态）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class F3GameplayValidationRunner
    {
        private int bestiaryP2LastPin;

        private F3AutotestAssertion BestiaryP2AssertPinned(string label, string[] args)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            string family = Arg(args, 1);
            bool on = !string.Equals(Arg(args, 2), "off", StringComparison.Ordinal);
            if (!on)
                return AutotestBool(label, bestiaryP2LastPin != 0 && !raid.Pins.Has(bestiaryP2LastPin),
                    bestiaryP2LastPin == 0 ? "no_pin_recorded" : "pin_still_there_after_down", "pin=" + bestiaryP2LastPin + ",pins=" + raid.Pins.Count);
            List<BestiaryMember> found = BestiaryMembers(family);
            for (int i = 0; i < found.Count; i++)
            {
                BestiaryMember m = found[i];
                if (m == null || m.Leader != null || m.Character == null) continue;
                int id = raid.Pins.IdOn(m.Character);
                if (id == 0) continue;
                bestiaryP2LastPin = id;
                Vector3 at;
                float offset = raid.Pins.TryPosition(id, out at) ? Vector3.Distance(at, m.Character.transform.position) : float.MaxValue;
                return AutotestBool(label, offset < 1.5f, "pin_not_following", "pin=" + id + ",offset=" + offset.ToString("0.00"));
            }
            return AutotestAssertion(label, "FAIL", found.Count == 0 ? "no_member_of_family" : "member_has_no_pin", "family=" + family + ",members=" + found.Count);
        }

        private F3AutotestAssertion BestiaryP2AssertLairPins(string label)
        {
            BestiaryRaid raid = BestiaryRuntimeModule.Current == null ? null : BestiaryRuntimeModule.Current.Raid;
            if (raid == null) return AutotestAssertion(label, "FAIL", "bestiary_raid_not_open", null);
            BestiaryLairs lairs = raid.Lairs;
            int home = 0, pinned = 0;
            for (int i = 0; i < lairs.SiteCount; i++)
            {
                if (!lairs.HomeAt(i)) continue;
                home++;
                if (lairs.PinOfSite(i) != 0) pinned++;
            }
            return AutotestBool(label, lairs.SiteCount > 0 && home == pinned, lairs.SiteCount == 0 ? "biome_has_no_lair" : "home_lair_without_pin",
                "sites=" + lairs.SiteCount + ",home=" + home + ",pinned=" + pinned + "," + lairs.Describe());
        }
    }
}
#endif
