using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;
using Cat = BossRush.SkyIslandLootCategory;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private enum Kind { Outer, Supply, Med, Tool, Office, Vault, Armory, Stash, Crew, Gantry, Risk, Camera, Pile, Convoy, Swept, Shards }
        private static readonly string[] RiskIds = { "main:box:114,100", "main:box:114,108", "main:box:70,156", "main:box:197,126" };
        private static readonly string[] CameraIds = { "main:camera:100,155", "main:camera:99,129.5", "main:camera:70,101", "main:camera:206,33" };
        private static readonly string[] FilmIds =
        {
            "main:box:172,26", "main:box:193,25", "main:box:27,19", "main:box:179,87", "main:box:77,85", "main:box:72,43"
        };

        // 作者标记的 ID 不包含箱种，位置和朝向始终取现场 Transform。
        private static Kind Classify(string id)
        {
            if (id == "observatory_box5") return Kind.Office;
            if (Array.IndexOf(RiskIds, id) >= 0) return Kind.Risk;
            if (Array.IndexOf(CameraIds, id) >= 0) return Kind.Camera;
            switch (id)
            {
                case "main:box:202,67":
                case "main:box:30,122":
                case "main:box:195,83":
                case "main:box:170,30":
                case "main:box:44,24":
                case "main:box:103,105":
                case "main:box:21,17":
                case "main:box:211,35":
                case "main:box:171,86":
                case "tunnel:box:105,88":
                case "G:box:121.5,141.5":
                    return Kind.Med;
                case "main:box:66,155":
                case "main:box:26,74":
                case "main:box:75,86":
                case "main:box:162,113":
                case "main:box:122,101":
                case "main:box:190,28":
                case "main:box:74,42":
                case "main:box:31,78":
                case "main:box:72,87":
                case "main:box:191,130":
                case "main:box:44,123":
                case "main:box:106,156":
                case "main:box:122,104":
                case "main:box:182,114":
                case "main:box:49,25":
                case "tunnel:box:15,50":
                case "tunnel:box:56,74":
                case "G:box:101.6,118.6":
                case "T:box:114,119.5":
                case "D:box:118,120.5":
                    return Kind.Tool;
                case "main:box:47,122":
                case "main:box:34,124":
                case "main:box:159.5,65.5":
                case "main:box:176,83":
                case "main:box:199,85":
                case "main:box:26,18":
                case "main:box:170.5,155.5":
                case "main:box:109,156":
                case "main:box:127,8":
                case "main:box:212,30":
                case "main:box:73,155":
                case "duty_desk":
                case "main:box:61,121":
                case "main:box:69,100":
                case "barracks_locker":
                case "officer_locker":
                case "main:box:25,79":
                case "main:box:77,85":
                case "main:box:195,131":
                case "main:box:164,113":
                case "main:box:179,87":
                case "main:box:165,65":
                case "main:box:204,68":
                case "main:box:72,43":
                case "main:box:27,19":
                case "main:box:42,22":
                case "main:box:172,26":
                case "main:box:193,25":
                case "tunnel:box:15.5,55.5":
                case "tunnel:box:43.5,74":
                case "T:box:102,120.5":
                    return Kind.Supply;
                case "tunnel:box:116,58":
                case "tunnel:box:9,30":
                    return Kind.Stash;
                case "tunnel:box:12,72":
                    return Kind.Crew;
                case "main:box:104,109.5":
                    return Kind.Office;
                case "gantry_crate":
                    return Kind.Gantry;
                case "vault":
                    return Kind.Vault;
                case "armory_box":
                    return Kind.Armory;
                default: return Kind.Outer;
            }
        }

        // field-fill 同时包含小景和散件。只接受作者把 type 标为 pile 的那一部分。
        private static readonly HashSet<string> OutdoorPiles = new HashSet<string>
        {
            "field-fill-1", "field-fill-4", "field-fill-8", "field-fill-11", "field-fill-15", "field-fill-17",
            "field-fill-20", "field-fill-25", "field-fill-28", "field-fill-31", "field-fill-34", "field-fill-37",
            "field-fill-41", "field-fill-44", "field-fill-47", "field-fill-52", "field-fill-55", "field-fill-58",
            "field-fill-61", "field-fill-66", "field-fill-69", "field-fill-71", "field-fill-74", "field-fill-78",
            "field-fill-81", "field-fill-84", "field-fill-87", "field-fill-92", "field-fill-97", "field-fill-100",
            "field-fill-101", "field-fill-104", "field-fill-106", "field-fill-109", "field-fill-114", "field-fill-118",
            "field-fill-122", "field-fill-124", "field-fill-128", "field-fill-131", "field-fill-135", "field-fill-138",
            "field-fill-142", "field-fill-143", "field-fill-148", "field-fill-152", "field-fill-156", "field-fill-159",
            "field-fill-163", "field-fill-165", "field-fill-168", "field-fill-169", "field-fill-173", "field-fill-176",
            "field-fill-179", "field-fill-182", "field-fill-186", "field-fill-192", "field-fill-196", "field-fill-200",
            "field-fill-203", "field-fill-205", "field-fill-208", "field-fill-210", "field-fill-213", "field-fill-216",
            "field-fill-220", "field-fill-226", "field-fill-231", "field-fill-234", "field-fill-236", "field-fill-241",
            "field-fill-247", "field-fill-250", "field-fill-257", "field-fill-260", "field-fill-263", "field-fill-268",
            "field-fill-271", "field-fill-281", "field-fill-284", "field-fill-286", "field-fill-291", "field-fill-293",
            "field-fill-295", "field-fill-298", "field-fill-305", "field-fill-310", "field-fill-312", "field-fill-313",
            "field-fill-316", "field-fill-319", "field-fill-323", "field-fill-326", "field-fill-330", "field-fill-334",
            "field-fill-339", "field-fill-342", "field-fill-345", "field-fill-348", "field-fill-351", "field-fill-353",
            "field-fill-357", "field-fill-359", "field-fill-363", "field-fill-366", "field-fill-370", "field-fill-374",
            "field-fill-384", "field-fill-388", "field-fill-391", "field-fill-394", "field-fill-397", "field-fill-402",
            "field-fill-406", "field-fill-409", "field-fill-410", "field-fill-413", "field-fill-418", "field-fill-422",
            "field-fill-423", "field-fill-435", "field-fill-438", "field-fill-443", "field-fill-444", "field-fill-447",
            "field-fill-451", "field-fill-454", "field-fill-459", "field-fill-466", "field-fill-470", "field-fill-474",
            "field-fill-478", "field-fill-486", "field-fill-510",
        };

        // 设计里的小景车辆（Markers/POI）：大巴 43 / 123 / 279、私家车 67 / 126、越野车残骸 296 / 405 / 488、观光电瓶车 42 / 178 / 239。
        private static readonly string[] Wrecks = { "field-fill-296", "field-fill-405", "field-fill-488" };
        private static readonly string[] Carts = { "field-fill-42", "field-fill-178", "field-fill-239" };
        private static readonly string[] Vehicles =
        {
            "field-fill-43", "field-fill-123", "field-fill-279", "field-fill-67", "field-fill-126",
            "field-fill-296", "field-fill-405", "field-fill-488", "field-fill-42", "field-fill-178", "field-fill-239"
        };

        private sealed class Cabinet
        {
            internal string Id;
            internal Transform Marker;
            internal Vector3 Position;
            internal Kind Kind;
            internal int Seed, Required, Shot, ExhibitGrade;
            internal bool Red, Film, Unlocked, Opened, Sealed;
            internal InteractableLootbox Loot;
            internal float Retry;
        }

        private readonly List<Cabinet> cabinets = new List<Cabinet>();
        private readonly Dictionary<InteractableLootbox, Cabinet> knownLoot = new Dictionary<InteractableLootbox, Cabinet>();
        private Transform stagedLoot;
        private float lootDelay;
        private Cabinet sweptBag;
        private const string TreasureCase = "cabinet-se_museum-2";
        private readonly HashSet<int> displayedGoods = new HashSet<int>();

        private static Dictionary<string, int> DrawExhibits(System.Random roll)
        {
            // 北墙五个柜位。0 号留给展板，正中 2 号独立保底，其余三柜每趟随机陈列两件或三件。
            var grades = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                [TreasureCase] = MoonwatchRules.Red(roll.Next(100))
            };
            var small = new[] { "cabinet-se_museum-1", "cabinet-se_museum-3", "cabinet-se_museum-4" };
            int empty = roll.Next(2) == 0 ? roll.Next(small.Length) : -1;
            for (int i = 0; i < small.Length; i++)
                if (i != empty) grades.Add(small[i], roll.Next(3, 5));
            return grades;
        }

        private void PrepareCabinets()
        {
            var stage = new GameObject("MoonwatchUnpublished");
            stagedLoot = stage.transform;
            stagedLoot.SetParent(root.transform, false);
            stage.SetActive(false);
            var stream = new System.Random(rng.Next());
            string film = Event == MoonwatchEvent.Moon || stream.Next(100) < 60 ? FilmIds[stream.Next(FilmIds.Length)] : null;
            int pair = stream.Next(6);
            Dictionary<string, int> exhibits = null;
            foreach (Transform t in root.transform.Find("Markers/Loot"))
            {
                string id = t.name;
                if (VanCabinet(id) && states?.Current("outer.van") != "van_in") continue;
                if (id == "gantry_crate" && states != null) t.gameObject.SetActive(true);
                bool festival = id == "main:box:186,30" || id == "main:box:164,31";
                if (festival && Event != MoonwatchEvent.Moon) continue;
                var box = new Cabinet { Id = id, Kind = Classify(id), Marker = t, Position = t.position, Seed = stream.Next(), Film = id == film };
                if (id.StartsWith("cabinet-se_museum-", StringComparison.Ordinal))
                {
                    // 复用首个柜位的本趟种子，其他物资与事件的随机序列不变。
                    if (exhibits == null) exhibits = DrawExhibits(new System.Random(box.Seed));
                    if (id == "cabinet-se_museum-0")
                    {
                        // 此处没有搜刮宿主，单独发布 AtSite 登记的展板，沿用原有读过判定和笔记回调。
                        List<TaskSite> sites;
                        if (cabinetOptions.TryGetValue(t, out sites))
                            foreach (var site in sites) MoonwatchDevices.Bind(site.Spot, 1, site.Name, site.Active, site.Complete);
                        continue;
                    }
                    if (!exhibits.TryGetValue(id, out box.ExhibitGrade)) continue;
                    box.Red = id == TreasureCase;
                    cabinets.Add(box);
                    DelayedCabinet(box, false);
                    continue;
                }
                if (festival) box.Kind = Kind.Supply;
                cabinets.Add(box);
                if (id == "cabinet-w_ctrl-0")
                {
                    box.Kind = Kind.Stash;
                    box.Red = true;
                    DelayedCabinet(box, true);
                }
                if (id == "cabinet-sw_cold-0") { box.Kind = Kind.Stash; box.Red = true; }
                if (id == "soundstage_box0")
                {
                    box.Kind = Kind.Risk;
                    box.Red = stream.Next(2) == 0;
                }
                else if (id == "observatory_box5") box.Red = true;
                else if (box.Kind == Kind.Risk) box.Red = MoonwatchRules.RiskRed(pair, Array.IndexOf(RiskIds, id));
                else if (box.Kind == Kind.Armory) box.Required = BossRushItemIds.MoonwatchDamArmoryKey;
                else if (box.Kind == Kind.Vault) box.Required = BossRushItemIds.MoonwatchDamAccessCard;
                else if (box.Kind == Kind.Camera)
                {
                    box.Shot = Array.IndexOf(CameraIds, id) + 1;
                    box.Required = BossRushItemIds.MoonwatchLocationClaimSlip;
                }
                if (box.Required == 0) continue;
                string path = box.Kind == Kind.Armory ? "Interact/armory_door" : "Loot/" + id;
                MoonwatchDevices.Bind(root, path, 2, () => LockLabel(box),
                    () => IsReady && !box.Unlocked && (box.Kind != Kind.Vault || Powered) && FindKey(box) != null,
                    () => Unlock(box));
            }
            if (cabinets.FindAll(b => b.Kind == Kind.Risk && b.Id != "soundstage_box0").Count != 4 ||
                cabinets.FindAll(b => b.Kind == Kind.Camera).Count != 4 ||
                cabinets.FindAll(b => b.Required > 0).Count != 6 ||
                (film != null && cabinets.FindAll(b => b.Film).Count != 1))
                throw new InvalidOperationException("望月川箱位与作者表不符");
            foreach (Transform t in root.transform.Find("Markers/Interact"))
                if (t.name.Contains(":pile:") || OutdoorPiles.Contains(t.name))
                    cabinets.Add(new Cabinet { Id = t.name, Marker = t, Position = t.position, Kind = Kind.Pile, Seed = stream.Next() });
            if (Event == MoonwatchEvent.Moon)
            {
                MoonCabinet("main:box:186,30", new Vector3(186, 2.5f, 30));
                MoonCabinet("main:box:164,31", new Vector3(164, 2.5f, 31));
            }
            // 停在半路的车：大巴、私家车和越野车残骸当普通箱，观光电瓶车座底下按散件算。放在最后，不动前面那些箱子的随机序列。
            foreach (string id in Vehicles)
            {
                Transform t = root.transform.Find("Markers/POI/" + id);
                if (t) cabinets.Add(new Cabinet { Id = id, Marker = t, Position = t.position, Seed = stream.Next(),
                    Kind = Array.IndexOf(Carts, id) >= 0 ? Kind.Pile : Array.IndexOf(Wrecks, id) >= 0 ? Kind.Tool : Kind.Outer });
                else Debug.LogWarning("[Moonwatch] 缺少小景 " + id);
            }
            ModBehaviour.DevLog("[Moonwatch] loot markers=" + cabinets.Count);
        }

        private string LockLabel(Cabinet box)
        {
            if (box.Shot > 0) return L10n.T("取景器材柜", "Location Equipment Locker") + " " + box.Shot;
            return box.Kind == Kind.Armory ? MoonwatchDevices.Key : MoonwatchDevices.Card;
        }

        private Item FindKey(Cabinet box)
        {
            if (box.Shot == 0) return TidegateInventory.Find(player, box.Required);
            foreach (var item in player.CharacterItem.Inventory.Content)
                if (item && !item.IsBeingDestroyed && MoonwatchFilmUsage.Shot(item) == box.Shot) return item;
            return null;
        }

        private void SetArmory(bool open)
        {
            if (open) closedDoors.Remove("armory");
            else closedDoors.Add("armory");
            if (states != null)
            {
                states.Switch("armory", open ? "open" : "closed", FloodPhase == "peak", Wet, closedDoors);
                return;
            }
            world.Apply(FloodPhase == "peak", Wet, closedDoors);
            navigation.Apply(false, FloodPhase == "peak", Wet, closedDoors);
        }

        private void Unlock(Cabinet box)
        {
            if (!IsReady || box.Unlocked || (box.Kind == Kind.Vault && !Powered)) return;
            if (!box.Loot && !Stock(box)) return;
            // 行动队已经把最后一件带走时，空柜自动解锁，不消耗玩家的卡。
            if (box.Kind == Kind.Vault && taken.Contains(box.Id))
            {
                bool empty = true;
                foreach (Item item in box.Loot.Inventory.Content) if (item) { empty = false; break; }
                if (empty)
                {
                    box.Loot.transform.SetParent(root.transform, true);
                    box.Loot.gameObject.SetActive(true);
                    box.Unlocked = box.Loot.gameObject.activeInHierarchy;
                    return;
                }
            }
            TidegateInventory.Reservation hold;
            if (!TidegateInventory.Reservation.TryCreate(FindKey(box), false, out hold)) return;
            using (hold)
            {
                try
                {
                    if (!IsReady || !box.Loot || !box.Loot.Inventory) return;
                    box.Loot.transform.SetParent(root.transform, true);
                    box.Loot.gameObject.SetActive(true);
                    if (!box.Loot.gameObject.activeInHierarchy || !IsReady) return;
                    if (box.Kind == Kind.Armory) SetArmory(true);
                    hold.Commit();
                    box.Unlocked = true;
                }
                finally
                {
                    if (!box.Unlocked)
                    {
                        if (box.Loot) box.Loot.gameObject.SetActive(false);
                        if (box.Kind == Kind.Armory && IsReady) SetArmory(false);
                    }
                }
            }
        }

        private readonly Dictionary<Item, Cabinet> watchedGoods = new Dictionary<Item, Cabinet>();
        private readonly List<Item> removedGoods = new List<Item>();

        private void CheckGoods()
        {
            if (watchedGoods.Count == 0) return;
            foreach (var pair in watchedGoods)
            {
                Item item = pair.Key;
                if (!item) { removedGoods.Add(item); continue; }
                Item owner = item;
                while (owner.ParentItem) owner = owner.ParentItem;
                if (owner != player.CharacterItem) continue;
                removedGoods.Add(item);
                var box = pair.Value;
                if (box.Id == TreasureCase)
                {
                    if (!trippedWire)
                    {
                        tookTreasure = true;
                        MoonwatchHonors.Award("untouched");
                    }
                }
                else CheckStall(box);
            }
            foreach (var item in removedGoods) watchedGoods.Remove(item);
            removedGoods.Clear();
        }

        private void TickCabinets(float dt)
        {
            if (dt <= 0 || (lootDelay -= dt) > 0) return;
            Vector3 at = player.transform.position;
            CheckGoods();
            if (sweptBag != null && !sweptBag.Loot && !sweptBag.Opened) Stock(sweptBag);
            Cabinet near = null;
            float best = 42 * 42;
            for (int i = 0; i < cabinets.Count; i++)
            {
                Cabinet box = cabinets[i];
                if (!coldOpen && box.Id.StartsWith("cabinet-sw_cold-", StringComparison.Ordinal)) continue;
                if (box.Opened || box.Loot || box.Required > 0 || box.Sealed || box.Retry > Time.time ||
                    (box.Kind == Kind.Gantry && !winch.Landed)) continue;
                float score = (at - box.Position).sqrMagnitude;
                if (score >= best || box.Marker && !box.Marker.gameObject.activeInHierarchy) continue;
                best = score;
                near = box;
            }
            lootDelay = near == null ? .4f : .12f;
            if (near != null) Stock(near);
        }

        private bool Stock(Cabinet box)
        {
            if (box.Opened || box.Loot || !IsReady || box.Retry > Time.time ||
                box.Kind == Kind.Gantry && !winch.Landed) return false;
            box.Retry = Time.time + 3;
            string error;
            var loot = SkyIslandRewardCrate.Build(stagedLoot, Reachable(box.Position, box.Marker ? box.Marker.eulerAngles.y : 0), box.Marker ? box.Marker.eulerAngles.y : 0,
                "MoonwatchLoot_" + box.Id, out error, true);
            if (!loot) return false;
            try
            {
                if (box.Marker)
                    foreach (var renderer in loot.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                if (box.Kind == Kind.Convoy) DressCargo(loot);
                loot.interactMarkerOffset = Vector3.up * .85f;
                int capacity = box.Kind == Kind.Med ? 4 : box.Kind == Kind.Tool ? 6 : box.Kind == Kind.Risk ? 10 : 8;
                loot.Inventory.SetCapacity(capacity);
                if (!Fill(box, loot)) return false;
                if (box.Id == PawnRear)
                    ModeFItemConfigHelper.SetHiddenMember(loot, "interactTime", 6f);
                GroupAt(box.Marker, loot);
                if (box.Required == 0 && !box.Sealed)
                {
                    loot.transform.SetParent(root.transform, true);
                    loot.gameObject.SetActive(true);
                    if (!loot.gameObject.activeInHierarchy) return false;
                }
                knownLoot.Add(loot, box);
                box.Loot = loot;
                return true;
            }
            finally { if (!box.Loot && loot) Destroy(loot.gameObject); }
        }

        private bool Fill(Cabinet box, InteractableLootbox loot)
        {
            var log = new StringBuilder();
            var roll = new System.Random(box.Seed);
            if (box.ExhibitGrade > 0)
            {
                // 沿用官方物资池预热和 PickGood 的品质、单价、钥匙检查。成功装入后才记作已用。
                int exhibit = PickGood(Cat.Valuable, box.ExhibitGrade, roll, displayedGoods);
                if (exhibit == 0 || !SkyIslandRewardCrate.AddOfficialStack(loot, exhibit, 1, log, box.Id)) return false;
                displayedGoods.Add(exhibit);
                return true;
            }
            Kind k = box.Kind;
            if (k == Kind.Camera) return SkyIslandRewardCrate.AddOfficialStack(loot, BossRushItemIds.MoonwatchMasterNegativeReel, 1, log, box.Id);
            bool rear = box.Id == PawnRear;
            bool clinic = box.Id.StartsWith("cabinet-s_clinic-", StringComparison.Ordinal);
            bool kit = k == Kind.Tool || k == Kind.Med;
            bool premium = k == Kind.Vault || k == Kind.Stash || k == Kind.Armory || k == Kind.Office;
            // 越靠近地区中心越好：普通箱的件数与每格品质按圈层抽。特殊箱头格保底照旧，其余格不低于同圈普通格。
            // 洪水冲下的包、月亮碎片和押运箱是事件箱，照设计稿不计出红账，不吃圈层。
            int ring = MoonwatchLootRules.Ring(box.Id, box.Position.x, box.Position.z);
            MoonwatchLootRules.Box shape = k == Kind.Supply ? MoonwatchLootRules.Box.Supply : k == Kind.Med ? MoonwatchLootRules.Box.Med :
                k == Kind.Tool ? MoonwatchLootRules.Box.Tool : k == Kind.Pile ? MoonwatchLootRules.Box.Pile : MoonwatchLootRules.Box.Field;
            bool plain = !rear && (kit || k == Kind.Outer || k == Kind.Supply || k == Kind.Pile);
            bool raised = !plain && k != Kind.Swept && k != Kind.Shards && k != Kind.Convoy;
            int count;
            if (plain) count = roll.Next(MoonwatchLootRules.MinCount(shape, ring), MoonwatchLootRules.MaxCount(shape, ring) + 1);
            else
            {
                int max = k == Kind.Shards || k == Kind.Vault ? 3 : k == Kind.Armory || k == Kind.Office || k == Kind.Stash || k == Kind.Crew ? 4 : 5;
                count = roll.Next(k == Kind.Gantry || k == Kind.Armory ? 2 : 1, max + 1);
            }
            if (rear) count = roll.Next(3,6);
            if (clinic) count = Math.Max(count, 2);
            if (box.Id == "cabinet-w_ctrl-0") count = roll.Next(3, 6);
            var used = new HashSet<int>();
            for (int i = 0; i < count; i++)
            {
                Cat cat = k == Kind.Tool ? Cat.Workshop : k == Kind.Med ? Cat.Medical :
                    k == Kind.Armory ? (roll.Next(100) < 60 ? Cat.Weapon : Cat.Gear) :
                    premium || k == Kind.Risk ? Cat.Valuable : Cat.General;
                int grade = premium ? MoonwatchRules.Voyage(roll.Next(100)) : MoonwatchRules.Ordinary(roll.Next(100));
                if (k == Kind.Risk || k == Kind.Gantry) grade++;
                if (k == Kind.Swept || k == Kind.Shards || (k == Kind.Convoy && i > 0))
                    grade = Math.Min(4, grade + 1);
                // 散件堆按低一圈抽。
                if (plain) grade = MoonwatchLootRules.Grade(k == Kind.Pile ? ring - 1 : ring, roll.Next(100));
                if (kit && i < 2)
                {
                    grade = MoonwatchLootRules.Kit(ring, roll.Next(7));
                    if (i == 0 && roll.Next(100) < MoonwatchLootRules.Lucky(ring)) grade = Math.Max(grade, 4);
                }
                if (i == 0)
                {
                    if (box.Red || k == Kind.Vault) grade = MoonwatchRules.Red(roll.Next(100));
                    else if (k == Kind.Gantry || k == Kind.Convoy) grade = 5;
                    else if (premium || k == Kind.Risk || k == Kind.Crew) grade = 4;
                }
                if (rear) grade = i == 0 ? MoonwatchRules.Red(roll.Next(100)) : MoonwatchRules.Voyage(roll.Next(100));
                if (raised && i > 0) grade = Math.Max(grade, MoonwatchLootRules.Grade(ring, roll.Next(100)));
                int id = clinic && i < 2 ? (i == 0 ? 10 : 17) : PickGood(cat, grade, roll, used);
                // 子弹一格给一堆，实际堆数再被官方堆叠上限截住。
                int amount = id != 0 && Rounds(id) ? roll.Next(MoonwatchLootRules.RoundsMin, MoonwatchLootRules.RoundsMax + 1) : 1;
                if (id == 0 || !SkyIslandRewardCrate.AddOfficialStack(loot, id, amount, log, box.Id)) return false;
                used.Add(id);
            }
            if (box.Film && !SkyIslandRewardCrate.AddOfficialStack(loot, BossRushItemIds.MoonwatchSealedFilmCanister, 1, log, box.Id)) return false;
            if ((box.Id == "duty_desk" || box.Id == "officer_locker") && roll.Next(100) < 8)
                return SkyIslandRewardCrate.AddOfficialStack(loot, BossRushItemIds.MoonwatchDamAccessCard, 1, log, box.Id);
            if (box.Id == "barracks_locker")
            {
                if (roll.Next(100) < 15 && !SkyIslandRewardCrate.AddOfficialStack(loot, BossRushItemIds.MoonwatchDamArmoryKey, 1, log, box.Id)) return false;
                if (roll.Next(100) < 12 && !SkyIslandRewardCrate.AddOfficialStack(loot, BossRushItemIds.MoonwatchDutyArmband, 1, log, box.Id)) return false;
            }
            return true;
        }

        internal static int PickGood(Cat kind, int grade, System.Random stream, HashSet<int> used)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                var ids = SkyIslandLootPools.GetCategoryBand(pass == 0 ? kind : Cat.General, grade, grade);
                if (ids == null || ids.Length == 0) continue;
                int start = stream.Next(ids.Length);
                for (int i = 0; i < ids.Length; i++)
                {
                    int id = ids[(start + i) % ids.Length];
                    if (used.Contains(id)) continue;
                    Item prefab = ItemAssetsCollection.GetPrefab(id);
                    if (!prefab || prefab.TypeID != id || prefab.Quality != grade || prefab.Value > 100000) continue;
                    if (prefab.Tags != null && (prefab.Tags.Contains("Key") || prefab.Tags.Contains("SpecialKey"))) continue;
                    return id;
                }
            }
            return 0;
        }

        internal static bool Rounds(int id)
        {
            Item prefab = ItemAssetsCollection.GetPrefab(id);
            return prefab && prefab.Tags != null && prefab.Tags.Contains("Bullet");
        }

        // PickGood 按单档查类别池。圈层让 Q4–Q6 的普通格常见了，这些池趁读条每帧建一个，已缓存的跳过，
        // 免得走近第一只中心箱时现查官方物品表。天空岛的物资池仍由它自己的 Prewarm 建。
        internal static IEnumerator WarmLoot()
        {
            IEnumerator sky = SkyIslandLootPools.Prewarm();
            while (sky.MoveNext()) yield return sky.Current;
            Cat[] kinds = { Cat.General, Cat.Workshop, Cat.Medical, Cat.Valuable, Cat.Weapon, Cat.Gear };
            foreach (Cat kind in kinds)
                for (int grade = kind == Cat.Valuable || kind == Cat.Weapon || kind == Cat.Gear ? 2 : 1; grade <= 6; grade++)
                {
                    if (SkyIslandLootPools.IsCategoryCached(kind, grade, grade)) continue;
                    SkyIslandLootPools.GetCategoryBand(kind, grade, grade);
                    yield return null;
                }
        }

        private void OnCabinetOpened(InteractableLootbox loot)
        {
            Cabinet box;
            if (!IsReady || !loot || !knownLoot.TryGetValue(loot, out box) || box.Opened) return;
            box.Opened = true;
            if (box.Id == TreasureCase || box.Id.StartsWith("cabinet-s_", StringComparison.Ordinal))
            {
                // 只跟踪初始货物。打开、关上、整理、放进自己的物品均不算拿取。
                foreach (var item in loot.Inventory.Content)
                    if (item) watchedGoods[item] = box;
            }
            if (region == "main") Expose(box.Position, true);
            Safe("shrine", () => Bless(box, loot));
            // 每个展柜只摆一件，避免收藏品和难度加奖在首次开柜时再追加物品。
            if (box.Kind == Kind.Pile || box.ExhibitGrade > 0) return;
            if (box.Kind == Kind.Shards)
            {
                Safe("moon_shard", () => CollectibleLootRuntime.NotifyModBoxFirstOpened(loot, CollectibleSeries.Moonwatch,
                    CollectibleBoxTier.High, CollectibleTuning.MaxQuality));
                return;
            }
            if (box.Shot > 0) journeyDuty |= 1 << 6;
            bool high = box.Kind == Kind.Risk || box.Kind == Kind.Gantry || box.Kind == Kind.Vault;
            Safe("collectible", () => CollectibleLootRuntime.NotifyModBoxFirstOpened(loot, CollectibleSeries.Moonwatch,
                high ? CollectibleBoxTier.High : CollectibleBoxTier.Normal, CollectibleTuning.MaxQuality));
            Safe("tier", () => RaidTierLootRuntime.NotifyModBoxFirstOpened(loot, CollectibleTuning.MaxQuality));
        }
    }
}
