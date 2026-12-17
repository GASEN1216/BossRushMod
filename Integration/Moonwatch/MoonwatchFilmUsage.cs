using System;
using System.IO;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class MoonwatchFilmUsage : UsageBehavior
    {
        private const string ShotKey = "BossRush_Moonwatch_Camera";

        internal static int Shot(Item item)
        {
            return item && item.TypeID == BossRushItemIds.MoonwatchLocationClaimSlip ? item.GetInt(ShotKey, 0) : 0;
        }

        private static string Caption(int n)
        {
            switch (n)
            {
                case 1: return L10n.T("「1 号机位柜：坝顶泄洪闸西头栏杆边。风大，压好三脚架。」",
                    "Locker #1: Dam crest, by the west railing of the spillway gates. Heavy gusts — weight the tripod.");
                case 2: return L10n.T("「2 号机位柜：河心岛主厂房西墙外、尾水平台上。拍出水口白浪用。」",
                    "Locker #2: Powerhouse Island, outer tailrace deck along the west wall. Set up for tailwater spray shots.");
                case 3: return L10n.T("「3 号机位柜：西岸下桥弯口、岗楼脚下。小心哨兵探照。」",
                    "Locker #3: West Bank bridge bend, right at the base of the watchtower. Mind the sentry's sightline.");
                case 4: return L10n.T("「4 号机位柜：东南片场实景棚里，假月亮吊架底下。」",
                    "Locker #4: Southeast film set soundstage, straight beneath the prop moon's rigging.");
                default: return "";
            }
        }

        public override DisplaySettingsData DisplaySettings
        {
            get { return new DisplaySettingsData { display = true, description = L10n.T("取景领片联", "Location Claim Slip") }; }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            return item && (item.TypeID == BossRushItemIds.MoonwatchSealedFilmCanister || Shot(item) > 0);
        }

        protected override void OnUse(Item item, object user)
        {
            var who = user as CharacterMainControl;
            if (!who || who != CharacterMainControl.Main || !item || item.IsBeingDestroyed || item.Durability <= 0) return;
            try
            {
                int shot = Shot(item);
                if (item.TypeID == BossRushItemIds.MoonwatchSealedFilmCanister)
                {
                    var slip = ItemAssetsCollection.InstantiateSync(BossRushItemIds.MoonwatchLocationClaimSlip);
                    if (!slip) return;
                    try
                    {
                        shot = UnityEngine.Random.Range(1, 5);
                        slip.SetInt(ShotKey, shot, true);
                        if (Shot(slip) != shot) return;
                        var bag = who.CharacterItem.Inventory;
                        try { bag.AddItem(slip); }
                        finally { if (slip.InInventory == bag) item.Durability = 0; }
                        if (slip.InInventory != bag) return;
                    }
                    finally
                    {
                        if (slip && !slip.InInventory && slip.PluggedIntoSlot == null) slip.DestroyTree();
                    }
                }
                if (shot < 1 || shot > 4) return;
                BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
                {
                    Title = L10n.T("取景领片联", "Location Claim Slip"),
                    Body = Caption(shot),
                    Illustration = ModSprites.Get(Path.Combine("Assets", "ui", "Moonwatch", "moonwatch_film_frame_" + shot + ".png")),
                    SingleAction = true,
                    OnConfirm = delegate { }
                });
            }
            catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] film " + e); }
        }
    }
}
