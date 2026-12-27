using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 田里、井边和土地庙的小事：摘点吃的、打口水喝、给土地公供一样、碰响铁丝上的空罐头，以及成片植被与藏身的逐帧推进。
    /// 地点都是出击包里现成的小景（Markers/POI），各自一趟一次；不进存档。
    /// </summary>
    internal sealed partial class MoonwatchSession
    {
        private sealed class Crop
        {
            internal readonly string Site, Zh, En, TextZh, TextEn;
            internal readonly int Item, Count;
            internal Crop(string site, int item, int count, string zh, string en, string textZh, string textEn)
            {
                Site = site; Item = item; Count = count; Zh = zh; En = en; TextZh = textZh; TextEn = textEn;
            }
        }

        // 官方物品编号：橘子 1011、大蒜 1005、玉米 1003、辣椒 1001、蜂蜜 70（escapefromduckov.net，2026-12-22）。
        private const int Honey = 70;
        private static readonly int[] Harvest = { 1005, Honey, 1003, 1001, 1011 };
        private static readonly Crop[] Crops =
        {
            new Crop("field-fill-133", 1011, 3, "摘几个橘子", "Pick some oranges",
                "枝条一弹，掉下来的比摘到的还多。", "The branch springs back and shakes down more than you picked."),
            new Crop("field-fill-85", 1005, 2, "拔几头蒜", "Pull up some garlic",
                "拔出来一串，根上还坠着湿泥。", "A whole string of it comes up, wet mud still hanging off the roots."),
            new Crop("field-fill-112", 1003, 2, "掰玉米", "Break off some corn",
                "掰一个响一声，隔壁那排都跟着晃。", "Every ear snaps loud enough to set the next row swaying."),
            new Crop("field-fill-160", 1003, 2, "掰玉米", "Break off some corn",
                "外头的早让人掰光了，叶子底下还藏着两个。", "The outer rows were stripped long ago. Two ears are still tucked under the leaves."),
            new Crop("field-fill-197", 1001, 1, "抓把干辣椒", "Grab some dried chilies",
                "石磨晒得烫手，辣椒一捏就碎。", "The millstone is hot from the sun and the chilies crumble when squeezed."),
            new Crop("field-fill-53", Honey, 1, "端走蜂巢", "Take the honeycomb",
                "蜂子追出去老远，手背上肿了两个包。", "The bees chase you a good long way. Two welts are swelling on the back of your hand."),
        };

        // 老井和水缸：盖着石板的那口要先挪石板。
        private static readonly string[] Waters = { "field-fill-63", "field-fill-172", "field-fill-354", "field-fill-170", "field-fill-212" };
        private static readonly string[] Shrines =
        {
            "field-fill-98", "field-fill-198", "field-fill-508", "field-fill-320", "field-fill-427", "field-fill-485"
        };
        private const float WellWater = 35f, SlabSeconds = 4f, DipSeconds = 2f, OfferSeconds = 2f;
        /// <summary>每供一次，后面这么多只箱子各多出一样。</summary>
        private const int Blessed = 3;

        private MoonwatchSurface finish;
        private MoonwatchSkin skin;

        /// <summary>换上重画的地表和墙面、屋顶、地坪的质感，趁读条分帧做。</summary>
        private System.Collections.IEnumerator DressGround()
        {
            finish = new MoonwatchSurface();
            var step = finish.Prepare();
            while (step.MoveNext()) yield return step.Current;
            skin = new MoonwatchSkin(root.transform, finish);
            step = skin.Dress();
            while (step.MoveNext()) yield return step.Current;
            step = finish.Dress(root.transform);
            while (step.MoveNext()) yield return step.Current;
        }

        private MoonwatchGreens greens;
        private MoonwatchHide hide;
        private readonly HashSet<string> visitedSites = new HashSet<string>(StringComparer.Ordinal);
        private Transform cans;
        private Vector3 lastTangle;
        private int blessings, blessedSeed;
        private float cansQuiet;
        private bool hidBefore;

        private void BindCountryside()
        {
            greens = new MoonwatchGreens(root.transform, finish);
            blessedSeed = rng.Next();
            foreach (var entry in Crops)
            {
                var crop = entry;
                Roadside(crop.Site, 2f, () => L10n.T(crop.Zh, crop.En), () => Fresh(crop.Site), () => Gather(crop));
            }
            foreach (string entry in Waters)
            {
                string id = entry;
                bool slab = id == "field-fill-63";
                Roadside(id, slab ? SlabSeconds : DipSeconds, () => slab ? L10n.T("挪开石板打水", "Shift the slab and draw water") :
                    id == "field-fill-170" || id == "field-fill-212" ? L10n.T("舀瓢水喝", "Scoop a drink") : L10n.T("打桶水喝", "Draw a drink"),
                    () => Fresh(id), () => Drink(id));
            }
            foreach (string entry in Shrines)
            {
                string id = entry;
                Roadside(id, OfferSeconds, () =>
                {
                    Item gift = Gift();
                    return L10n.T("供上", "Offer ") + (gift ? gift.DisplayName : "");
                }, () => Fresh(id) && Gift(), () => Worship(id));
            }
            cans = root.transform.Find("Markers/POI/field-fill-503");
        }

        private bool Fresh(string id) { return IsReady && region == "main" && !visitedSites.Contains(id); }

        private void Roadside(string id, float seconds, Func<string> title, Func<bool> test, Action act)
        {
            var mark = root.transform.Find("Markers/POI/" + id);
            if (!mark) { Debug.LogWarning("[Moonwatch] 缺少小景 " + id); return; }
            var spot = new GameObject("Country_" + id).transform;
            spot.SetParent(mark, false);
            MoonwatchDevices.Bind(spot, seconds, title, test, act);
        }

        private void Gather(Crop crop)
        {
            int got = 0;
            for (int i = 0; i < crop.Count; i++)
            {
                Item item = ItemAssetsCollection.InstantiateSync(crop.Item);
                if (!item) break;
                // 背包满了掉在脚下，不进基地仓库。
                ItemUtilities.SendToPlayer(item, false, false);
                got++;
            }
            if (got == 0) return;
            visitedSites.Add(crop.Site);
            sounds.Play("leaves", player.transform);
            // 蜂蛰只疼一下：残血时最多蛰到剩 1 点，不会为一罐蜜把人送走。
            if (crop.Item == Honey && playerHealth && playerHealth.CurrentHealth > 1f)
                Impact(playerHealth, Mathf.Min(.08f, (playerHealth.CurrentHealth - 1f) / playerHealth.MaxHealth), player.transform.position);
            Status(L10n.T(crop.TextZh, crop.TextEn), false);
        }

        private void Drink(string id)
        {
            visitedSites.Add(id);
            player.AddWater(WellWater);
            sounds.Play("well_drink", player.transform);
            Status(id == "field-fill-212" ? L10n.T("撇开落叶，水里有股树皮味。", "You push the leaves aside. It tastes of bark.") :
                id == "field-fill-170" ? L10n.T("昨夜的雨水，凉。", "Last night's rain, still cold.") :
                L10n.T("井水凉得扎牙。", "The well water is cold enough to hurt your teeth."), false);
        }

        /// <summary>身上最便宜的一样地里的东西。只认这几样，不会误供别的吃的。</summary>
        private Item Gift()
        {
            foreach (int id in Harvest)
            {
                Item item = TidegateInventory.Find(player, id);
                if (item) return item;
            }
            return null;
        }

        private void Worship(string id)
        {
            int index = Array.IndexOf(Shrines, id);
            if (index < 0 || !Fresh(id)) return;
            int bit = 1 << index;
            bool counts = Pending(ShrineErrand) && (Zones.Current.Shrines & bit) == 0;
            TidegateInventory.Reservation offering;
            if (!TidegateInventory.Reservation.TryCreate(Gift(), false, out offering)) return;
            using (offering)
            {
                if (counts && !Zones.Change(d =>
                {
                    d.Shrines |= bit;
                    if (MoonwatchStory.Count(d.Shrines) >= ShrinesWanted) d.Goals |= 1 << ShrineErrand;
                })) return;
                offering.Commit();
            }
            visitedSites.Add(id);
            blessings += Blessed;
            sounds.Play("offering", player.transform);
            if (counts) ShowShrineProgress();
            else Status(ShrineReaction(id), false);
        }

        private static string ShrineReaction(string id)
        {
            switch (id)
            {
                case "field-fill-98":
                    return L10n.T("香炉里还压着别人留下的新灰，你的这一炷刚好接上。", "Fresh ash from someone else still lies in the censer. Your stick joins it neatly.");
                case "field-fill-198":
                    return L10n.T("庙比膝盖还矮，得蹲下来才塞得进香。", "The shrine sits lower than your knees. You have to crouch just to fit the incense in.");
                case "field-fill-508":
                    return L10n.T("檐上旧红布被山风掀了一下，像有人点了点头。", "The faded red cloth on the eaves flips once in the mountain breeze, like a quiet nod.");
                case "field-fill-320":
                    return L10n.T("只剩半面墙，风从缺口灌进来，香烟却笔直往上走。", "Only half a wall remains. Wind pours through the gap, yet the incense smoke rises straight.");
                case "field-fill-427":
                    return L10n.T("供台上早摆着块干透的月饼，不知是谁逢年过节留下的。", "A dry mooncake already sits on the ledge, left from some festival long past.");
                case "field-fill-485":
                    return L10n.T("前一根香还没烧完，火头在山雾里一明一暗。", "The last stick is still burning, its ember waxing and waning in the valley mist.");
                default:
                    return L10n.T("香灰落了一截，庙后头的草自己动了动。", "A length of ash drops from the incense. Something stirs in the grass behind the shrine.");
            }
        }

        /// <summary>供过土地公以后，接下来开的几只箱子各多一样东西，档次按本圈再高一档。</summary>
        private void Bless(Cabinet box, InteractableLootbox loot)
        {
            if (blessings <= 0 || box.Kind == Kind.Camera || box.ExhibitGrade > 0 || box.Kind == Kind.Shards) return;
            var roll = new System.Random(blessedSeed + blessings);
            int ring = MoonwatchLootRules.Ring(box.Id, box.Position.x, box.Position.z);
            int id = PickGood(SkyIslandLootCategory.General, Mathf.Min(6, MoonwatchLootRules.Grade(ring, roll.Next(100)) + 1), roll, new HashSet<int>());
            if (id == 0) return;
            if (loot.Inventory.GetFirstEmptyPosition(0) < 0) loot.Inventory.SetCapacity(loot.Inventory.Capacity + 1);
            if (!SkyIslandRewardCrate.AddOfficialStack(loot, id, 1, new System.Text.StringBuilder(), box.Id)) return;
            blessings--;
            Status(L10n.T("箱子里多压着一样东西，上头沾着香灰。", "Something extra is tucked in the box, dusted with incense ash."), false);
        }

        private void TickCountryside(float dt)
        {
            Vector3 feet = player.transform.position, focus = feet;
            var view = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            if (view)
            {
                Vector3 eye = view.transform.position, forward = view.transform.forward;
                if (forward.y < -.2f) focus = eye + forward * ((feet.y - eye.y) / forward.y);
            }
            greens.Tick(focus, region == "main");
            skin.Moonlight(region == "main" ? MoonwatchNightLamps.Night((float)GameClock.TimeOfDay.TotalHours) : 0f);
            if (dt <= 0f) return;
            if (hide == null) hide = new MoonwatchHide(player);
            bool covered = region == "main" && surface == "main" && !riding && greens.Covers(feet);
            if (hide.Tick(covered)) sounds.Play("leaves", player.transform);
            if (hide.Hidden && !hidBefore)
            {
                hidBefore = true;
                Status(L10n.T("叶子在头顶合上了，外头只剩风声。", "The leaves close overhead. Outside there is only wind."), false);
            }
            RattleCans(feet);
            Eavesdrop(dt, feet);
        }

        // 铁丝上挂的空罐头：蹭着走过去会响，半个山坡都听得见。
        private void RattleCans(Vector3 feet)
        {
            if (!cans || region != "main" || elapsed < cansQuiet || (cans.position - feet).sqrMagnitude > 2.6f * 2.6f) return;
            bool moved = (feet - lastTangle).sqrMagnitude > .25f;
            lastTangle = feet;
            if (!moved) return;
            cansQuiet = elapsed + 9f;
            sounds.Play("cans", cans);
            Noise(cans, 32f);
        }

        private void EndCountryside()
        {
            if (hide != null) hide.Dispose();
            hide = null;
            if (greens != null) greens.Dispose();
            greens = null;
        }
    }
}
