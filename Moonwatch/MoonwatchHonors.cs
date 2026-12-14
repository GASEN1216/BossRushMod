using System;
using UnityEngine;

namespace BossRush
{
    internal static class MoonwatchHonors
    {
        internal static void Award(string id)
        {
            if (!MoonwatchRaidScene.Enabled) return;
            try { BossRushAchievementManager.TryUnlock("ach_moonwatch_" + id); }
            catch (Exception e) { Debug.LogWarning("[Moonwatch] achievement " + id + " " + e.Message); }
        }
    }

    internal sealed partial class MoonwatchSession
    {
        private bool domeOpen;

        private void OnValeDeath(Health target, DamageInfo damage)
        {
            if (!IsReady || !target || damage.fromCharacter != player) return;
            CharacterMainControl actor = target.TryGetCharacter();
            if (!actor || actor == player) return;
            Post chief;
            if (chiefs.TryGetValue("zuodihu", out chief) && chief.Actor == actor && !paidOnce)
                MoonwatchHonors.Award("no_toll");
            if (chiefs.TryGetValue("wangshu", out chief) && chief.Actor == actor && domeOpen && NightShift() &&
                MoonwatchFieldRules.UnderDome(actor.transform.position.x, actor.transform.position.z)) MoonwatchHonors.Award("face_moon");
            if (captain != null && captain.Actor == actor)
            {
                journeyDuty |= 1 << 4;
                MoonwatchHonors.Award("breaker");
            }
            var guest = actor.GetComponent<BestiaryMember>();
            if (!guest || visitorCatalog == null || visitorCatalog.Visiting != visitorMap) return;
            foreach (var family in visitorCatalog.Visitors)
                if (family.Id == guest.FamilyId && family.Slot == BestiarySlot.Elite)
                {
                    journeyDuty |= 1 << 7;
                    return;
                }
        }
    }
}
