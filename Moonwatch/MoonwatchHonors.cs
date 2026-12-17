using System;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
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

        private static void LastWords(CharacterMainControl actor, string line)
        {
            if (actor == null || string.IsNullOrEmpty(line)) return;
            DialogueBubblesManager.Show(line, actor.transform, 2.8f, false, false, -1f, 1.2f).Forget();
        }

        private void OnValeDeath(Health target, DamageInfo damage)
        {
            if (!IsReady || !target || damage.fromCharacter != player) return;
            CharacterMainControl actor = target.TryGetCharacter();
            if (!actor || actor == player) return;
            Post chief;
            if (chiefs.TryGetValue("baitouweng", out chief) && chief.Actor == actor)
                LastWords(actor, L10n.T("这把窑灰……算我最后一把……", "That last handful of kiln ash... is mine..."));
            if (chiefs.TryGetValue("taosuo", out chief) && chief.Actor == actor)
                LastWords(actor, L10n.T("栏里的还拴着……算了……", "The ones in the pens are still chained... forget it..."));
            if (chiefs.TryGetValue("zuodihu", out chief) && chief.Actor == actor)
            {
                LastWords(actor, L10n.T("老街这条街，今儿散市了……", "Old Street's closing early today..."));
                if (!paidOnce) MoonwatchHonors.Award("no_toll");
            }
            if (chiefs.TryGetValue("jinlaba", out chief) && chief.Actor == actor)
                LastWords(actor, L10n.T("各位游客，今晚的夜游……到此结束……", "Visitors... tonight's tour... concludes here..."));
            if (chiefs.TryGetValue("wangshu", out chief) && chief.Actor == actor)
            {
                LastWords(actor, ((Zones?.Current.Notes ?? 0) & 32) != 0 ?
                    L10n.T("你下过井了？……可我还得把这盏灯测到第二十年……", "You went down the shaft? ...I still have to finish year twenty on that lamp...") :
                    L10n.T("表还没对完……别停我的表……", "Readings aren't balanced... don't stop my clock..."));
                if (domeOpen && NightShift() && MoonwatchFieldRules.UnderDome(actor.transform.position.x, actor.transform.position.z))
                    MoonwatchHonors.Award("face_moon");
            }
            if (captain != null && captain.Actor == actor)
            {
                LastWords(actor, MoonwatchText.Line(((Story?.Current.Pages ?? 0) & 16) != 0 ? "BS-15" : "BS-11"));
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
