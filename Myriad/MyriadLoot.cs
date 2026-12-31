using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;
using Cat = BossRush.SkyIslandLootCategory;
using Random = System.Random;
using Ring = BossRush.MoonwatchLootRules;

namespace BossRush
{
    /// <summary>每趟一份。库存跟着箱位，不能因挪排、换边、重新走近或翻面重建。</summary>
    internal sealed class MyriadLoot : IDisposable
    {
        private sealed class Slot
        {
            internal MyriadCabinet Box;
            internal Transform Marker;
            internal InteractableLootbox Loot;
            internal float Retry;
            internal string Name;
        }

        private readonly MyriadLootRules plan;
        private readonly CollectibleLootRuntime materials = CollectibleLootRuntime.MaterialsWhenAlbumOff(MyriadLootSources.IsCraftingMaterial);
        private readonly SortedDictionary<int,string>[] kits = new SortedDictionary<int,string>[4];
        private readonly Transform[,] homes = new Transform[4,48];
        private readonly bool[] flipped = new bool[48];
        private readonly List<Slot> slots = new List<Slot>(MyriadLootRules.Total);
        private readonly Dictionary<InteractableLootbox,Slot> byLoot = new Dictionary<InteractableLootbox,Slot>();
        private bool attached, ready, disposed;
        private int firstRoom = -1;

        internal void SetLessonRoom(int room) { firstRoom = room; }
        private int cursor;
        internal event Action<MyriadDeck,int,int> Opened;
        internal MyriadPrize Prize { get { return plan.Prize; } }
        internal int Count { get { return slots.Count; } }

        internal int ParcelContents()
        {
            // 不消耗下一拍或其他柜子的随机数。散货走望月川普通池，不参与日照暗格和收藏品抽签。
            foreach (var s in slots)
                if (s.Box.Kit == "hall06" && s.Box.Corner == 1 && s.Box.Latch == MyriadLatch.Open)
                {
                    var roll = new Random(s.Box.Seed ^ 0x54be7);
                    var used = new HashSet<int>();
                    for (int i=0; i<16; ++i)
                    {
                        int id = MoonwatchSession.PickGood(Cat.General, Ring.Grade(Ring.Inner,roll.Next(100)),roll,used);
                        if (id==0 || !used.Add(id)) continue;
                        var item = ItemAssetsCollection.GetPrefab(id);
                        if (item && MyriadLootRules.Allowed(item.Value) && !MoonwatchSession.Rounds(id) &&
                            (item.useSpriteForPickup || item.ItemGraphic)) return id;
                    }
                    break;
                }
            throw new InvalidOperationException("Myriad pharmacy loose goods");
        }
        internal int Loaded { get { return byLoot.Count; } }

        internal MyriadLoot(int seed, bool courtyardUnlocked, MyriadPattern beat, MyriadStates states)
        {
            plan = new MyriadLootRules(seed, courtyardUnlocked, beat, states);
            for (int i = 0; i < kits.Length; i++) kits[i] = new SortedDictionary<int,string>();
        }

        internal void Register(MyriadDeck deck, int roomId, string kit, Transform root)
        {
            if (disposed || attached || !root || string.IsNullOrEmpty(kit) || (uint)deck >= 4 ||
                (uint)roomId >= (deck == MyriadDeck.Tower ? 16u : 48u)) throw new ArgumentException("Myriad chest registration");
            kits[(int)deck].Add(roomId, kit);
            homes[(int)deck,roomId] = root;
        }

        internal void Seal()
        {
            if (disposed || attached || plan.Boxes.Count != 0) throw new InvalidOperationException("Myriad chest layout already fixed");
            for (int i=0; i<kits.Length; ++i) plan.Plan((MyriadDeck)i,kits[i]);
            foreach (var box in plan.Boxes)
            {
                var marker = homes[(int)box.Deck,box.Room].Find("Chest"+box.Corner);
                string id = "MyriadLoot_"+box.Deck+"_"+box.Room+"_"+box.Corner;
                if (!marker) throw new InvalidOperationException("Myriad missing anchor "+id+" "+box.Kit);
                slots.Add(new Slot { Box=box, Marker=marker, Name=id });
            }
            if (slots.Count != MyriadLootRules.Total) throw new InvalidOperationException("Myriad chest count");
            foreach (var s in slots) s.Marker.gameObject.SetActive(s.Box.Visible);
            InteractableLootbox.OnStartLoot += OnStartLoot;
            Health.OnDead += OnDead;
            attached = true;
        }

        internal IEnumerator Prepare()
        {
            if (!attached || disposed) throw new InvalidOperationException("Myriad chests not registered");
            if (ready) yield break;
            IEnumerator warm = MoonwatchSession.WarmLoot();
            while (!disposed && warm.MoveNext()) yield return warm.Current;
            if (disposed) yield break;
            ready = true;
            // 首屋在读条末尾准备好。搬去另一格仍沿用同一个子树。
            var main = CharacterMainControl.Main;
            if (!main) yield break;
            Vector3 start = main.transform.position;
            foreach (var s in slots)
            {
                if (disposed) yield break;
                if (!Near(s,start,16f)) continue;
                Attach(s);
                yield return null;
            }
        }

        private static bool Near(Slot s, Vector3 player, float radius)
        {
            if (s.Box.Opened || s.Loot || !s.Box.Visible || !s.Marker || !s.Marker.gameObject.activeInHierarchy ||
                s.Retry > Time.time) return false;
            Vector3 d = s.Marker.position - player;
            return Mathf.Abs(d.y) < 8f && d.x*d.x + d.z*d.z <= radius*radius;
        }

        internal void Tick(Vector3 player)
        {
            if (!ready) return;
            // 走近 32 米才建官方库存。每帧至多建一只，空闲时分十帧看完整张表。
            for (int i=0; i<24; ++i)
            {
                Slot s = slots[cursor];
                cursor = (cursor+1) % slots.Count;
                if (!Near(s,player,32f)) continue;
                Attach(s);
                break;
            }
        }

        private void Attach(Slot s)
        {
            s.Retry = Time.time + 3f;
            string error;
            var loot = SkyIslandRewardCrate.Build(s.Marker, s.Marker.position, s.Marker.eulerAngles.y, s.Name, out error, true);
            if (!loot)
            {
                Debug.LogWarning("[Myriad] "+s.Name+" "+error);
                return;
            }
            try
            {
                // 实体碰撞与模型都在 ChestN；只接入官方的搜索触发区与库存。
                foreach (var renderer in loot.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (var collider in loot.GetComponentsInChildren<Collider>(true))
                    if (!collider.isTrigger && collider != loot.interactCollider) collider.enabled = false;
                loot.interactMarkerOffset = Vector3.up * .85f;
                loot.Inventory.SetCapacity(8);
                Fill(s,loot);
                byLoot.Add(loot,s);
                s.Loot = loot;
            }
            catch (Exception ex) { Debug.LogError("[Myriad] "+s.Name+" "+ex); }
            finally
            {
                if (!s.Loot && loot)
                {
                    loot.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(loot.gameObject);
                }
            }
        }

        private void Fill(Slot s, InteractableLootbox loot)
        {
            var box=s.Box;
            var roll = new Random(box.Seed);
            var log = new StringBuilder();
            void Add(int id, int stack = 1)
            {
                var prefab = id > 0 ? ItemAssetsCollection.GetPrefab(id) : null;
                if (!prefab || prefab.TypeID != id || !MyriadLootRules.Allowed(prefab.Value) ||
                    !SkyIslandRewardCrate.AddOfficialStack(loot,id,stack,log,s.Name))
                    throw new InvalidOperationException("Invalid chest item "+id+" after "+log);
            }
            var used = new HashSet<int>();
            int count = plan.Stock(box,roll);
            for (int i=0; i<count; ++i)
            {
                int grade = box.Quality(i,roll.Next(100), firstRoom);
                bool armory = box.Latch == MyriadLatch.Armory && i==0;
                Cat kind = armory ? (roll.Next(2)==0 ? Cat.Weapon : Cat.Gear) :
                    box.Prize && i==0 ? Cat.Valuable : box.Kit == "hall06" ? Cat.Medical :
                    box.Kit == "hall21" || box.Kit == "hall00" ? Cat.Workshop : Cat.General;
                if (armory) grade=Math.Max(4,grade);
                int id = armory ? Arm(kind,grade,roll) : MoonwatchSession.PickGood(kind,grade,roll,used);
                Add(id,id>0 && MoonwatchSession.Rounds(id) ? roll.Next(Ring.RoundsMin,Ring.RoundsMax+1) : 1);
                used.Add(id);
            }
            for (int i=0; i<box.Tokens; ++i) Add(BossRushItemIds.MyriadDrumToken);
            if (box.Corner!=0 || box.Latch!=MyriadLatch.Open) return;
            if (box.Deck==MyriadDeck.Eaves || box.Kit=="hall02") Add(BossRushItemIds.MyriadLampOil);
            if (box.Kit=="hall11" || box.Kit=="hall23") Add(BossRushItemIds.MyriadRouteChalk);
            if (box.Kit=="hall19") Add(BossRushItemIds.MyriadRestoringTea);
        }

        // 兵器柜的第一件必须是枪或甲。官方两类池还包括近战、头盔和背包，不能取随机一件就交付。
        private static int Arm(Cat first, int grade, Random stream)
        {
            Cat second = first==Cat.Weapon ? Cat.Gear : Cat.Weapon;
            for (int q=grade; q>=4; --q)
            {
                for (int p=0; p<2; ++p)
                {
                    Cat kind=p==0 ? first : second;
                    int[] ids=SkyIslandLootPools.GetCategoryBand(kind,q,q);
                    if (ids==null || ids.Length==0) continue;
                    int start=stream.Next(ids.Length);
                    for (int i=0; i<ids.Length; ++i)
                    {
                        int id=ids[(start+i)%ids.Length];
                        var item=ItemAssetsCollection.GetPrefab(id);
                        if (!item || item.TypeID!=id || item.Quality!=q || !MyriadLootRules.Allowed(item.Value) ||
                            item.Tags==null || item.Tags.Contains("Key") || item.Tags.Contains("SpecialKey")) continue;
                        if (item.Tags.Contains(kind==Cat.Weapon ? "Gun" : "Armor")) return id;
                    }
                }
            }
            return 0;
        }

        private void OnStartLoot(InteractableLootbox loot)
        {
            Slot s;
            if (!ready || !loot || !byLoot.TryGetValue(loot,out s) || !s.Box.TryOpen()) return;
            var box=s.Box;
            bool center=box.RingId==Ring.Heart;
            string kit=box.Kit;
            if (box.Deck==MyriadDeck.Gallery && flipped[box.Room]) kit="hall"+(33+(box.Room-24)%3);
            CollectibleLootRuntime.NotifyModBoxFirstOpened(loot, CollectibleSeries.Myriad,
                center ? CollectibleBoxTier.High : CollectibleBoxTier.Normal, CollectibleTuning.MaxQuality,
                id => MyriadLootSources.Eligible(kit,center,id), materials);
            RaidTierLootRuntime.NotifyModBoxFirstOpened(loot, CollectibleTuning.MaxQuality);
            try { Opened?.Invoke(box.Deck,box.Room,box.Corner); }
            catch (Exception ex) { Debug.LogError("[Myriad] chest observer "+s.Name+" "+ex); }
        }

        // 秋娘只要求搜遍当面明箱。物品可留在原处，不要求像熄灯那样清空库存。
        internal bool AllVisibleOpened(MyriadDeck deck, int room)
        {
            bool found = false;
            foreach (var slot in slots)
            {
                var box = slot.Box;
                if (box.Deck != deck || box.Room != room || !box.Visible) continue;
                if (!box.Opened) return false;
                found = true;
            }
            return found;
        }

        // 一只柜子一份，只列还没认出来的药。背面的箱子和没露出的暗格不算。
        internal List<List<Item>> Unlabelled(MyriadDeck deck, int room, Func<Item,bool> medicine)
        {
            var shelves = new List<List<Item>>();
            foreach (var slot in slots)
            {
                if (slot.Box.Deck != deck || slot.Box.Room != room || !slot.Box.Visible || !slot.Loot || !slot.Loot.Inventory) continue;
                var shelf = new List<Item>();
                foreach (var item in slot.Loot.Inventory)
                    if (item && !item.Inspected && medicine(item)) shelf.Add(item);
                if (shelf.Count != 0) shelves.Add(shelf);
            }
            return shelves;
        }

        // 地图只认当前面上已经出现的箱子。翻面或暗格开启会使未搜箱重新出现。
        internal Transform CalicoGoal(int room, Vector3 from)
        {
            Transform best=null;
            float longest=0;
            foreach (var slot in slots)
            {
                var box=slot.Box;
                if (box.Deck!=MyriadDeck.Gallery || box.Room!=room || !box.Visible || box.Opened ||
                    !slot.Marker || !slot.Marker.gameObject.activeSelf) continue;
                float d=(slot.Marker.position-from).sqrMagnitude;
                if (d>longest) { longest=d; best=slot.Marker; }
            }
            return best;
        }

        // 暗格没开、翻到背面的箱子和已被取空的箱子，都不从门灯泄露储藏。
        internal ulong Rich(MyriadDeck deck)
        {
            ulong rooms = 0;
            foreach (var s in slots)
            {
                var box = s.Box;
                if (box.Deck != deck || !box.Visible || !box.Prize && box.RingId != Ring.Heart) continue;
                if (!box.Opened || s.Loot && s.Loot.Inventory && !s.Loot.Inventory.IsEmpty()) rooms |= 1UL << box.Room;
            }
            return rooms;
        }

        internal ulong Searched(MyriadDeck deck)
        {
            ulong visible=0, remaining=0;
            foreach (var s in slots)
            {
                var box=s.Box;
                if (box.Deck!=deck || !box.Visible) continue;
                ulong bit=1UL<<box.Room;
                visible|=bit;
                if (!box.Opened || s.Loot && s.Loot.Inventory && !s.Loot.Inventory.IsEmpty()) remaining|=bit;
            }
            return visible & ~remaining;
        }

        // LootView 在 Close 和 OnDisable 中都会访问目标箱。只通知箱子 StopInteract，
        // 不能保证结算开窗前已清空界面里的引用，必须趁库存和箱子还在时同步收起。
        internal void CloseView(InteractableLootbox only = null)
        {
            try
            {
                var view = Duckov.UI.LootView.Instance;
                if (!view) return;
                var target = view.TargetInventory;
                if (!target) return;
                if (only)
                {
                    if (target != only.Inventory) return;
                }
                else if (target.gameObject.scene.name != MyriadRaidScene.SceneName)
                {
                    var box = target.GetComponent<InteractableLootbox>();
                    if (!box || !byLoot.ContainsKey(box)) return;
                }
                view.Close();
            }
            catch (Exception e) { Debug.LogException(e); }
        }

        private void OnDead(Health health, DamageInfo info)
        {
            var main = CharacterMainControl.Main;
            if (main && main.Health == health) CloseView();
        }

        internal void SetFlipped(int roomId, bool back)
        {
            if (!attached || roomId<24 || roomId>=30 || flipped[roomId]==back) return;
            flipped[roomId]=back;
            foreach (var s in slots)
            {
                if (s.Box.Deck!=MyriadDeck.Gallery || s.Box.Room!=roomId) continue;
                s.Box.Flip(back);
                if (!s.Box.Visible && s.Loot) CloseView(s.Loot);
                s.Marker.gameObject.SetActive(s.Box.Visible);
            }
        }

        internal bool OnSun(int roomId) { return Reveal(MyriadLatch.Sun,roomId); }
        internal bool OnGearStopped() { return Reveal(MyriadLatch.Gear,0); }
        internal bool OnCourtyard() { return Reveal(MyriadLatch.Courtyard,0); }
        internal bool OnStore() { return Reveal(MyriadLatch.Store,0); }
        internal bool OnArmory() { return Reveal(MyriadLatch.Armory,0); }

        private bool Reveal(MyriadLatch latch, int room)
        {
            if (!attached || !plan.Reveal(latch,room)) return false;
            foreach (var s in slots)
            {
                if (s.Box.Latch!=latch || (latch==MyriadLatch.Sun && s.Box.Room!=room)) continue;
                s.Marker.gameObject.SetActive(true);
                return true;
            }
            throw new InvalidOperationException("Myriad reward missing: "+latch);
        }

        public void Dispose()
        {
            if (disposed) return;
            if (attached)
            {
                Health.OnDead -= OnDead;
                InteractableLootbox.OnStartLoot -= OnStartLoot;
                CloseView();
            }
            ready = attached = false;
            disposed = true;
            materials?.Dispose();
            Opened = null;
            foreach (var s in slots)
            {
                if (s.Loot) UnityEngine.Object.Destroy(s.Loot.gameObject);
                if (s.Marker) s.Marker.gameObject.SetActive(false);
            }
            byLoot.Clear();
            slots.Clear();
            Array.Clear(homes,0,homes.Length);
        }
    }
}
