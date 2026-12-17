using System;
using System.Collections.Generic;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class TaskSite
        {
            internal Transform Spot;
            internal Func<string> Name;
            internal Func<bool> Active;
            internal Action Complete;
            internal GameObject Option;
        }

        private const string ParcelKey = "BossRush_Moonwatch_Parcel";
        private const int ParcelBox = 881;
        private readonly List<TaskSite> errands = new List<TaskSite>();
        private readonly Dictionary<Transform, List<TaskSite>> cabinetOptions = new Dictionary<Transform, List<TaskSite>>();
        private readonly List<TaskSite> groupedSites = new List<TaskSite>();
        private int handedOut;
        private static readonly string[] Packages = { "扎口麻袋", "铝饭盒", "", "", "", "布钱袋", "", "", "", "", "加急包裹", "半本话本", "", "", "", "", "一盒保险丝" };
        private static readonly string[] PackagesEn = { "Tied Sack", "Lunch Tin", "", "", "", "Purse", "", "", "", "", "Express Parcel", "Half a Storybook", "", "", "", "", "Box of Fuses" };

        private static string ParcelName(int n) { return L10n.T(Packages[n], PackagesEn[n]); }
        private static bool Pending(int n)
        {
            return NpcQuestRuntimeModule.Tracking(MoonwatchContracts.Start + n) && !Zones.Completed(n);
        }

        private void MarkErrands(Action<string, Vector3, string> mark)
        {
            foreach (var e in errands)
                if (e.Spot && e.Active()) mark(e.Spot.name, e.Spot.position, e.Name());
        }

        private void AtSite(string path, string key, Func<string> title, Func<bool> test, Action act, string layer = "main", bool pin = true)
        {
            Transform original = root.transform.Find("Markers/" + path);
            if (!original)
            {
                Debug.LogWarning("[Moonwatch] 缺少现场点 " + path);
                return;
            }
            // 同一只柜还会承担搜刮。交互探头独立命名，不改作者物件的碰撞和父级。
            Transform point = new GameObject("Watch_" + key).transform;
            point.SetParent(original, false);
            Func<bool> active = () => IsReady && region == layer && test();
            var site = new TaskSite { Spot = point, Name = title, Active = active, Complete = act };
            if (pin) errands.Add(site);
            int field;
            bool pen = path.StartsWith("Interact/field-", StringComparison.Ordinal) &&
                int.TryParse(original.name.Substring("field-".Length), out field) && field >= 48 && field <= 53;
            if (path.StartsWith("Loot/", StringComparison.Ordinal) || pen)
            {
                List<TaskSite> options;
                if (!cabinetOptions.TryGetValue(original, out options)) cabinetOptions.Add(original, options = new List<TaskSite>());
                options.Add(site);
            }
            else MoonwatchDevices.Bind(point, 1, title, active, act);
        }

        // 交互组在宿主启用前准备。两个同位置的独立探头会让官方搜刮入口一直抢到焦点。
        private void GroupAt(Transform marker, InteractableBase host)
        {
            List<TaskSite> sites;
            if (!marker || !cabinetOptions.TryGetValue(marker, out sites)) return;
            var group = NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(host, MoonwatchRaidScene.LogTag);
            foreach (var e in sites)
            {
                var child = NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(host.transform,
                    e.Spot.name, group, x => x.Bind(e.Spot.name, 1, e.Name, e.Active, e.Complete));
                if (!child) throw new InvalidOperationException(e.Spot.name);
                e.Option = child.gameObject;
                e.Option.SetActive(e.Active());
                if (!groupedSites.Contains(e)) groupedSites.Add(e);
            }
        }

        private void RefreshOptions()
        {
            foreach (var e in groupedSites)
            {
                if (!e.Option || !e.Spot || (player.transform.position - e.Spot.position).sqrMagnitude > 64) continue;
                bool active = e.Active();
                if (e.Option.activeSelf != active) e.Option.SetActive(active);
            }
        }

        private void BindErrands()
        {
            AtSite("Loot/cabinet-s_pawn-0", "Sack", () => L10n.T("把麻袋交给朝奉", "Hand over the sack"),
                () => Pending(0) && Parcel(0), () =>
                {
                    HandOver(0);
                    if (!Pending(0)) Status(L10n.T("朝奉捏了捏绳结没解，挑眉把麻袋顺手扫进了柜台里边。",
                        "Pawnbroker pinches the untouched knot, raises a brow, and sweeps the sack under his counter."), false);
                });
            AtSite("Loot/cabinet-e_dorm-2", "Tin", () => L10n.T("放下饭盒", "Leave the lunch tin"),
                () => Pending(1) && Parcel(1), () =>
                {
                    HandOver(1);
                    if (!Pending(1)) Status(L10n.T("铝饭盒放进三号柜了。里面那双旧筷子果然擦得干干净净。",
                        "Left the lunch tin in locker three. That pair of old chopsticks inside really is scrubbed spotless."), false);
                });
            PickThree(2, 0, "旧生产记录", "Production Sheet", new[] {
                "Loot/cabinet-w_lab-0", "Loot/cabinet-w_lab-1", "Loot/cabinet-w_lab-2",
                "Loot/cabinet-w_ctrl-0", "Loot/cabinet-w_ctrl-1", "Loot/cabinet-w_ctrl-2" });
            PickThree(3, 3, "档案卡", "Index Card", new[] { "Interact/field-48", "Interact/field-49",
                "Interact/field-50", "Interact/field-51", "Interact/field-52", "Interact/field-53" });
            for (int i = 0; i < 2; i++)
            {
                int part = 6 + i;
                Piece(6, part, "Loot/cabinet-w_weigh-" + i, "弹药箱", "Ammo Crate", 192);
            }
            AtSite("Loot/cabinet-sw_vet-1", "Chest", () => L10n.T("取出旧药箱", "Take the old medicine chest"),
                () => Pending(7), () =>
                {
                    if (Goal(7)) Status(L10n.T("拧开灰尘厚的药柜门，拎出那只磨秃齿的黄铜锁旧药箱。",
                        "Pulled the dusty cabinet open and lifted out the old medicine chest with its worn brass lock."), false);
                });
            AtSite("Loot/cabinet-s_clinic-0", "Book", () => L10n.T("翻开方子本", "Read the prescription book"),
                () => Pending(8), () =>
                {
                    if (Goal(8)) Status(L10n.T("抽屉最里层压着本蓝皮方子，最后两页全是用墨笔划掉的旧欠账。",
                        "Found the blue notebook pressed at the back of the drawer — the last two pages are all lined-through tallies."), false);
                });
            PickThree(9, 8, "没寄出的信", "Unsent Letter", new[] { "Loot/cabinet-s_yard1-0", "Loot/cabinet-s_yard2-0",
                "Loot/cabinet-s_yard3-0", "Loot/cabinet-s_yard4-0", "Loot/cabinet-s_court1-0", "Loot/cabinet-s_court2-0",
                "Loot/cabinet-s_court3-0", "Loot/cabinet-s_court4-0" });
            AtSite("POI/field-88", "Letters", () => L10n.T("投进老邮筒", "Post the letters"),
                () => Pending(9) && (Zones.Current.Pieces & 1792) == 1792, () =>
                {
                    if (Goal(9)) Status(L10n.T("三封发黄的老信顺着绿铁箱口掉进去，空箱底清脆地响了一声。",
                        "All three yellowed envelopes drop through the rusty iron slot with a hollow ring inside."), false);
                });
            string[] stamps = { "Loot/cabinet-se_overlook-0", "POI/field-91", "POI/field-19", "Loot/cabinet-sw_tower-0", "Loot/cabinet-e_kiosk-0" };
            for (int i = 0; i < stamps.Length; i++)
            {
                int bit = 1 << i;
                var pad = root.transform.Find("Markers/" + stamps[i]);
                AtSite(stamps[i], "Stamp" + i, () => L10n.T("盖章", "Stamp the book"),
                    () => Pending(12) && (Zones.Current.Stamps & bit) == 0, () =>
                    {
                        if (Zones.Change(d => { d.Stamps |= bit; if (d.Stamps == 31) d.Goals |= 1 << 12; }))
                    {
                        sounds.Play("stamp", pad);
                        map?.Invalidate();
                    }
                    });
            }
            AtSite("Interact/guide_draft", "Draft", () => L10n.T("取讲解词底稿", "Take the guide’s draft"),
                () => Pending(13), () =>
                {
                    if (Goal(13)) Status(L10n.T("抽出一卷泛黄的铅笔底稿，边栏涂红改过两行，署名写着「小马」。",
                        "Pulled out a yellowed pencil draft; two lines in the margin are circled in red beside the name 'Young Ma'."), false);
                }, "archive");
            for (int i = 0; i < 3; i++)
                Piece(14, i + 11, "Loot/field-box-141-" + (2 * i), "仪表读数", "Meter reading", 14336);
            AtSite("Interact/last_page", "Page", () => L10n.T("取最后一页", "Take the last page"),
                () => Pending(15), () => { ReadFinding(19); Goal(15); }, "obs4");
        }

        private void PickThree(int id, int start, string zh, string en, string[] sites)
        {
            for (int i = 0; i < 3; i++)
            {
                int j = rng.Next(i, sites.Length);
                string selected = sites[j];
                sites[j] = sites[i];
                Piece(id, start + i, selected, zh, en, 7 << start);
            }
        }

        private void Piece(int n, int index, string path, string zh, string en, int mask)
        {
            int bit = 1 << index;
            AtSite(path, "Piece" + index, () => L10n.T(zh, en),
                () => Pending(n) && (Zones.Current.Pieces & bit) == 0 && (n != 14 || SkyIslandNight.IsNight(SkyIslandLighting.ClockHours())),
                () =>
                {
                    if (!Zones.Change(d =>
                    {
                        d.Pieces |= bit;
                        if (n != 9 && (d.Pieces & mask) == mask) d.Goals |= 1 << n;
                    })) return;
                    map?.Invalidate();
                    int done = MoonwatchStory.Count(Zones.Current.Pieces & mask);
                    int total = n == 6 ? 2 : 3;
                    string hint = n == 9 && done == total
                        ? L10n.T("三封老信凑齐了，拿去移民纪念碑旁的老邮筒投进去。", "All three old letters gathered — drop them in the green mailbox by the memorial.")
                        : L10n.T(string.Format("{0}（{1}/{2}）", zh, done, total), string.Format("{0} ({1}/{2})", en, done, total));
                    Status(hint, false);
                });
        }

        private bool Goal(int n)
        {
            if (!Pending(n) || !Zones.Change(d => d.Goals |= 1 << n)) return false;
            map?.Invalidate();
            return true;
        }

        private Item Parcel(int n)
        {
            if (!player || !player.CharacterItem || !player.CharacterItem.Inventory) return null;
            foreach (var item in player.CharacterItem.Inventory.Content)
                if (item && !item.IsBeingDestroyed && item.TypeID == ParcelBox && item.StackCount == 1 &&
                    item.GetInt(ParcelKey, 0) == MoonwatchContracts.Start + n) return item;
            return null;
        }

        private void Take(int n)
        {
            var bag = player.CharacterItem.Inventory;
            int slot = bag.GetFirstEmptyPosition();
            if (slot < 0) { Status(L10n.T("背包满了。", "Backpack full."), true); return; }
            if (!Pending(n) || Parcel(n) || (handedOut & (1 << n)) != 0) return;
            var box = ItemAssetsCollection.InstantiateSync(ParcelBox);
            if (!box) return;
            try
            {
                box.MaxStackCount = 1;
                box.Value = 0;
                box.SetInt(ParcelKey, MoonwatchContracts.Start + n, true);
                box.DisplayNameRaw = ParcelKey + n;
                bag.AddAt(box, slot);
                if (box.InInventory == bag)
                {
                    handedOut |= 1 << n;
                    map?.Invalidate();
                }
            }
            finally { if (box && box.InInventory != bag) box.DestroyTree(); }
        }

        private void HandOver(int n)
        {
            TidegateInventory.Reservation receipt;
            if (!Pending(n) || !TidegateInventory.Reservation.TryCreate(Parcel(n), true, out receipt)) return;
            using (receipt)
            {
                if (Goal(n)) receipt.Commit();
            }
        }

        internal static void LocalizeParcels()
        {
            for (int n = 0; n < Packages.Length; n++)
                if (Packages[n].Length > 0) LocalizationHelper.InjectLocalization(ParcelKey + n, ParcelName(n));
        }

        private void OfferErrands(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group)
        {
            int take = v.Number == 0 ? 0 : v.Number == 1 ? 1 : v.Number == 3 ? 5 :
                v.Number == 6 ? 10 : v.Number == 8 ? 11 : -1;
            if (take >= 0) OfferPickup(v, talk, group, take);
            if (v.Number == 1) OfferPickup(v, talk, group, 16);
            int hand = v.Number == 5 ? 5 : v.Number == 10 ? 10 : v.Number == 7 ? 11 : v.Number == 11 ? 16 : -1;
            if (hand >= 0)
                Choice(v, talk, group, "Hand", () => L10n.T("把", "Give the ") + ParcelName(hand) + L10n.T("交给", " to ") + v.Label,
                    () => Pending(hand) && Parcel(hand), () => HandOver(hand));
            if (v.Number == 0)
                Choice(v, talk, group, "Open", () => L10n.T("拆开麻袋", "Untie the sack"),
                    () => Pending(0) && Parcel(0), () =>
                    {
                        TidegateInventory.Consume(Parcel(0));
                        Status(L10n.T("绳结一松，里头滚出半块沾满窑灰的断砖，拿草绳捆得严严实实——沉甸甸的手感全是装出来的。",
                            "The knot slips loose and out tumbles half an ash-caked brick wrapped tight in twine — all that weight was a sham."), false);
                    });
        }

        private void OfferPickup(Resident v, MoonwatchDeviceInteractable talk, List<InteractableBase> group, int n)
        {
            Choice(v, talk, group, "Take" + n, () => L10n.T("拿上", "Take the ") + ParcelName(n),
                () => Pending(n) && !Parcel(n) && (handedOut & (1 << n)) == 0, () => Take(n));
        }
    }
}
