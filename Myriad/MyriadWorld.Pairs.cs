using System;
using System.Collections.Generic;
using System.Threading;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private readonly int[] openSides = new int[8];
        private readonly MyriadPairInteractable[] stations = new MyriadPairInteractable[4];
        private MyriadRoomRewards rewards;
        private MyriadHouse sunlit;
        private int sunBeam, pairedMask;
        private bool claiming;
        internal bool InCloset { get; private set; }
        private CancellationTokenSource pairMenu;
        private DuckovDialogueActor pairHost;
        internal event Action<MyriadPair, bool> PairJoined;
        internal event Action<int, bool> SunReached;
        internal event Action ShowOver;
        internal int Showing { get { return showUntil > Time.time ? 1 : -1; } }
        internal MyriadRoomRewards Rewards { get { return rewards; } }

        internal void InstallPairs()
        {
            if (disposed || rewards != null) return;
            rewards = new MyriadRoomRewards(Story.Seams);
            Vector3[] offsets = { new Vector3(-3, .85f, .64f), new Vector3(-2.3f, .85f, 4.9f),
                new Vector3(4.15f, .85f, 1.18f), new Vector3(-4.1f, .85f, 1.4f) };
            for (int i = 0; i < offsets.Length; ++i)
            {
                string key = "BossRush_Myriad_P0" + (i + 1) + ".action";
                Sign(key, "P0" + (i + 1) + ".action");
                var home = ById[(int)MyriadDeck.Gallery, i * 2];
                var site = NPCInteractionGroupHelper.GetOrCreateStandaloneInteractable<MyriadPairInteractable>(
                    home.Root, "PairReward", offsets[i], marker =>
                    {
                        marker.World = this;
                        marker.Pair = (MyriadPair)i;
                        marker.Key = key;
                        var sensor = marker.GetComponent<SphereCollider>();
                        sensor.radius = 1.73f;
                        sensor.isTrigger = true;
                    });
                if (!site) throw new InvalidOperationException("Missing pair interaction " + i);
                site.gameObject.SetActive(false);
                stations[i] = site;
            }
            InstallPharmacyParcel();
            InstallPassages();
            InstallDepartures();
            InstallRollers();
            InstallChai();
            InstallLodgers();
            InstallPages();
            InstallMoments();
            PairsShifted(false);
        }

        private int SideForPair(int i)
        {
            int a = Gallery.CellOf(2 * i), b = Gallery.CellOf(2 * i + 1);
            for (int side = MyriadGrid.North; side <= MyriadGrid.West; side <<= 1)
                if (MyriadGrid.Neighbor(a, side) == b) return side;
            return 0;
        }

        private void PairWall(int pair, int side, bool open)
        {
            var a = ById[(int)MyriadDeck.Gallery, 2 * pair];
            var b = ById[(int)MyriadDeck.Gallery, 2 * pair + 1];
            SetPairWall(a, b, side, open);
            Vector3 direction = side == MyriadGrid.North ? Vector3.forward : side == MyriadGrid.East ? Vector3.right :
                side == MyriadGrid.South ? Vector3.back : Vector3.left;
            Vector3 mid = a.Position + 12f * direction;
            sounds.Play(open ? "R13" : "R14", mid);
            if (open) fx.Play(MyriadFx.Join, a.Root, mid, Vector3.Cross(Vector3.up, direction), 1.37f, false, 17f);
        }

        // 只在生成和挪排落锁时核对。开过的墙仍会再次开，奖励只按真实交付记一次。
        internal void PairsShifted(bool manual)
        {
            if (rewards == null || disposed) return;
            pairMenu?.Cancel();
            if (sunlit == null || sunlit.Id != Gallery.SunRoom)
            {
                if (sunBeam != 0) fx.Cancel(sunBeam);
                sunBeam = 0;
                sunlit = ById[(int)MyriadDeck.Gallery, Gallery.SunRoom];
                if ((rewards.Sunned & (1UL << sunlit.Id)) == 0 && Loot.OnSun(sunlit.Id))
                {
                    rewards.TakeSun(Gallery, sunlit.Id);
                    sunlit.CheckChests();
                }
                SunReached?.Invoke(sunlit.Id, manual);
            }
            BeamAtSun();
            CornersShifted();
            for (int i = 0; i < 8; ++i)
            {
                int before = openSides[i], next = SideForPair(i);
                if (before == next) continue;
                var pair = (MyriadPair)i;
                if (before != 0) PairWall(i, before, false);
                openSides[i] = next;
                if (next != 0) PairWall(i, next, true);
                if (i < stations.Length) stations[i].gameObject.SetActive(next != 0 && Unclaimed(pair));
                if (next == 0)
                {
                    if (pair == MyriadPair.StageInn) EndPlay();
                    continue;
                }
                if (before != 0) continue;
                pairedMask |= 1 << i;
                int rest = pairedMask & (pairedMask - 1);
                bool third = (rest & (rest - 1)) != 0;
                MyriadRuntimeModule.Persistence?.Stage(lights: 1 << (6 + i), book: third ? 1 << 2 : 0);
                if (Unclaimed(pair))
                {
                    switch (pair)
                    {
                        case MyriadPair.StageInn:
                            StartPlay();
                            rewards.TakePair(Gallery, pair);
                            break;
                        case MyriadPair.StudyStudio:
                            studied = true;
                            rewards.TakePair(Gallery, pair);
                            break;
                        case MyriadPair.BellBird:
                            MapPauseUntil(Time.time + 180f);
                            sounds.Play("D14", ById[(int)MyriadDeck.Gallery, 14].Root);
                            rewards.TakePair(Gallery, pair);
                            break;
                        case MyriadPair.JailWatch:
                            FreeChai();
                            break;
                    }
                }
                else if (pair == MyriadPair.StageInn && manual && showUntil <= 0 && Quests?.WantsShow == true) StartPlay();
                PairJoined?.Invoke(pair, manual);
            }
        }

        private void BeamAtSun()
        {
            if (sunlit == LowHome && Story.Rested) return;
            if (sunBeam == 0 && sunlit != null && Current != MyriadDeck.Tower && Current != MyriadDeck.Well)
                sunBeam = fx.Play(MyriadFx.Sun, sunlit.Root, sunlit.Position + Vector3.up * .06f, Vector3.forward,
                    float.PositiveInfinity, false, 3f);
        }

        private bool Unclaimed(MyriadPair pair)
        {
            return rewards != null && (rewards.Pairs & (1 << (int)pair)) == 0;
        }

        internal bool CanClaim(MyriadPairInteractable site)
        {
            if (!CanUseSite() || !site || !site.isActiveAndEnabled || (uint)site.Pair >= stations.Length ||
                site != stations[(int)site.Pair] || FloorMoving || TokenBusy || Current != MyriadDeck.Gallery ||
                !Unclaimed(site.Pair) || !Gallery.Joined(site.Pair)) return false;
            var who = CharacterMainControl.Main;
            return who && who.Health && !who.Health.IsDead && who.CharacterItem && who.CharacterItem.Inventory &&
                (site.transform.position - who.transform.position).sqrMagnitude <= 6.25f;
        }

        private static bool Worn(Item item)
        {
            return item && !item.IsBeingDestroyed && item.UseDurability && item.Repairable &&
                item.Durability + .001f < item.MaxDurabilityWithLoss;
        }

        private static List<Item> Damaged(CharacterMainControl who)
        {
            var list = new List<Item>();
            foreach (var slot in who.CharacterItem.Slots)
                if (slot != null && Worn(slot.Content)) list.Add(slot.Content);
            foreach (var item in who.CharacterItem.Inventory) if (Worn(item)) list.Add(item);
            return list;
        }

        private int[] medicines;

        // 在本趟第一次配药时从官方医疗池固定三种不同的针剂。取消重开不能刷新。
        private int[] Doses()
        {
            if (medicines != null) return medicines;
            var choices = new List<int>();
            for (int grade = 5; grade >= 1; --grade)
            {
                var candidates = SkyIslandLootPools.GetCategoryBand(SkyIslandLootCategory.Medical, grade, grade);
                if (candidates == null) continue;
                foreach (int id in candidates)
                {
                    var item = ItemAssetsCollection.GetPrefab(id);
                    if (!item || item.TypeID != id || item.Tags == null || !item.Tags.Contains("Injector") ||
                        !MyriadLootRules.Allowed(item.Value) || choices.Contains(id)) continue;
                    choices.Add(id);
                }
            }
            if (choices.Count < 3) throw new InvalidOperationException("Myriad injector count " + choices.Count);
            medicines = new int[3];
            for (int i = 0; i < medicines.Length; ++i)
            {
                int index = Rng.Next(choices.Count);
                medicines[i] = choices[index];
                choices.RemoveAt(index);
            }
            return medicines;
        }

        private static bool GrantDoseOrMeal(int id, CharacterMainControl who)
        {
            var bag = who.CharacterItem.Inventory;
            int slot = bag.GetFirstEmptyPosition();
            if (slot < 0)
            {
                Duckov.UI.NotificationText.Push(MyriadLines.Text("UI.full"));
                return false;
            }
            var item = ItemAssetsCollection.InstantiateSync(id);
            if (!item) return false;
            try { bag.AddAt(item, slot); }
            catch (Exception e) { Debug.LogWarning("[Myriad] item transfer " + id + " " + e.Message); }
            if (item && item.InInventory == bag) return true;
            if (item && !item.InInventory && !item.IsBeingDestroyed) item.DestroyTree();
            return false;
        }

        private bool CommitReward(MyriadPairInteractable site, CharacterMainControl who, Item repair = null, int dose = 0)
        {
            if (claiming || who != CharacterMainControl.Main || !CanClaim(site)) return false;
            claiming = true;
            bool delivered = false;
            try
            {
                switch (site.Pair)
                {
                    case MyriadPair.ForgeCoal:
                        if (!repair || !Damaged(who).Contains(repair)) return false;
                        float before = repair.Durability;
                        repair.Durability = repair.MaxDurabilityWithLoss;
                        delivered = repair.Durability > before;
                        break;
                    case MyriadPair.KitchenWater:
                        delivered = GrantDoseOrMeal(BossRushItemIds.MyriadHotMeal, who);
                        if (delivered) MyriadItemRuntime.UseTool(BossRushItemIds.MyriadHotMeal, who);
                        break;
                    case MyriadPair.ArmoryLedger:
                        delivered = Loot.OnArmory();
                        if (delivered) ById[(int)MyriadDeck.Gallery, 4].CheckChests();
                        break;
                    case MyriadPair.PharmacyFlowers:
                        if (dose <= 0 || Array.IndexOf(Doses(), dose) < 0) return false;
                        delivered = GrantDoseOrMeal(dose, who);
                        break;
                }
                return delivered;
            }
            finally
            {
                claiming = false;
                if (delivered && rewards.TakePair(Gallery, site.Pair)) site.gameObject.SetActive(false);
            }
        }

        internal void PairUse(MyriadPairInteractable site)
        {
            if (!CanClaim(site) || pairMenu != null || claiming || DialogueManager.IsDialogueActive || Dialogues.DialogueUI.Active) return;
            var who = CharacterMainControl.Main;
            if (site.Pair == MyriadPair.ForgeCoal || site.Pair == MyriadPair.PharmacyFlowers)
                ChooseReward(site, who).Forget();
            else CommitReward(site, who);
        }

        private void ExitPairMenu(UIInputEventData input)
        {
            if (input == null || input.Used || !pairHost || !DialogueManager.IsDialogueActiveFor(pairHost)) return;
            input.Use();
            pairMenu?.Cancel();
        }

        private async UniTaskVoid ChooseReward(MyriadPairInteractable site, CharacterMainControl who)
        {
            var line = new CancellationTokenSource();
            pairMenu = line;
            bool repair = site.Pair == MyriadPair.ForgeCoal;
            Item selected = null;
            int dose = 0;
            UIInputManager.OnCancelEarly += ExitPairMenu;
            try
            {
                var items = repair ? Damaged(who) : null;
                if (repair && items.Count == 0)
                {
                    Duckov.UI.NotificationText.Push(MyriadLines.Text("P01.fail"));
                    return;
                }
                var options = repair ? null : Doses();
                int length = repair ? items.Count : options.Length;
                int failures = DialogueManager.SequenceFailureSerial;
                // 名牌写人在哪间屋，不写按键上的动作。
                string seat = "BossRush_Myriad_Room_P0" + ((int)site.Pair + 1);
                Sign(seat, mapNames[(int)MyriadDeck.Gallery][(int)site.Pair * 2]);
                pairHost = DialogueActorFactory.Create(site.gameObject, "myriad_" + site.Pair, seat, Vector3.up);
                if (!pairHost) return;
                var help = MyriadLines.Pair(repair ? "P01.info" : "P04.info");
                await DialogueManager.ShowDialogueSequenceBilingual(pairHost, new[] { help }, site.Key + "_Help", line.Token);
                int from = 0;
                while (CanClaim(site) && failures == DialogueManager.SequenceFailureSerial && !line.IsCancellationRequested)
                {
                    int shown = Math.Min(4, length - from);
                    var choices = new List<string[]>();
                    for (int i = 0; i < shown; ++i)
                    {
                        int k = i + from;
                        var item = repair ? items[k] : ItemAssetsCollection.GetPrefab(options[k]);
                        if (!item) return;
                        string caption = item.DisplayName;
                        if (repair) caption += "  " + item.Durability.ToString("0.#") + " / " + item.MaxDurabilityWithLoss.ToString("0.#");
                        choices.Add(new[] { caption, caption });
                    }
                    if (length > 4) choices.Add(TurnPage(from / 4 + 1, (length + 3) / 4));
                    choices.Add(MyriadLines.Pair("UI.no"));
                    int clicked = await MyriadChoiceFit.Show(pairHost, choices.ToArray(), 0,
                        site.Key + "_Option", line.Token);
                    if (clicked < 0 || clicked >= choices.Count - 1 || line.IsCancellationRequested ||
                        failures != DialogueManager.SequenceFailureSerial) return;
                    if (clicked < shown)
                    {
                        if (repair) selected = items[from + clicked];
                        else dose = options[from + clicked];
                        break;
                    }
                    from = (from + shown) % length;
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception e) { Debug.LogWarning("[Myriad] selection " + e); return; }
            finally
            {
                UIInputManager.OnCancelEarly -= ExitPairMenu;
                if (pairHost && site) DialogueActorFactory.Remove(site.gameObject);
                pairHost = null;
                pairMenu = null;
                line.Dispose();
            }
            if (selected || dose != 0) CommitReward(site, who, selected, dose);
        }

        private sealed class Spectator
        {
            internal MyriadRoster.Post Post;
            internal MyriadHouse Home;
            internal Vector3 Patrol;
        }
        private readonly List<Spectator> spectators = new List<Spectator>();
        private readonly int[] stageRange = new int[48];
        private float showUntil, nextCall;

        private void StartPlay()
        {
            showUntil = Time.time + 90f;
            nextCall = 0;
            sounds.Stage(ById[(int)MyriadDeck.Gallery, 10].Root);
        }

        private void RestorePatrol(int i)
        {
            var entry = spectators[i];
            spectators.RemoveAt(i);
            var p = entry.Post;
            if (!p.AI) return;
            p.AI.patrolPosition = entry.Home.Position + entry.Patrol;
            if (p.Alive && !p.Away && !p.AI.searchedEnemy) p.AI.MoveToPos(p.AI.patrolPosition);
        }

        private void EndPlay()
        {
            if (showUntil == 0) return;
            showUntil = 0;
            for (int i = spectators.Count - 1; i >= 0; --i) RestorePatrol(i);
            // 正常散场留给 M5 的尾帧发锣。中途拆开直接落幕。
            if (!disposed && !Gallery.Joined(MyriadPair.StageInn))
            {
                sounds.Stage(null);
                sounds.Play("H18", ById[(int)MyriadDeck.Gallery, 10].Root);
            }
            ShowOver?.Invoke();
        }

        private void Audience()
        {
            if (Enemies == null || !Navigation.Ready) return;
            Gallery.Flood(10, stageRange);
            for (int i = spectators.Count - 1; i >= 0; --i)
            {
                var p = spectators[i].Post;
                if (!p.Alive || p.Away || !p.AI || p.AI.searchedEnemy) RestorePatrol(i);
            }
            var play = ById[(int)MyriadDeck.Gallery, 10];
            foreach (var p in Enemies.Posts)
            {
                if (p.Slot.Post != MyriadPost.Guard || p.Home.Deck != MyriadDeck.Gallery ||
                    !p.Alive || p.Away || !p.AI || p.AI.searchedEnemy) continue;
                bool known = false;
                foreach (var guest in spectators) if (guest.Post == p) { known = true; break; }
                if (!known)
                {
                    var house = Find(MyriadDeck.Gallery, p.Actor.transform.position);
                    if (house == null || (uint)stageRange[house.Id] > 3) continue;
                    // 下一次招呼再领他进戏台，别让看戏的路径盖掉正在走的取枪路径。
                    if (FetchingGun(p.Actor)) { teaAwake = true; continue; }
                    var home = Find(MyriadDeck.Gallery, p.AI.patrolPosition) ?? p.Home;
                    spectators.Add(new Spectator { Post = p, Home = home, Patrol = p.AI.patrolPosition - home.Position });
                }
                var seat = play.Position + new Vector3((p.Slot.Id % 5 - 2) * 1.42f, 0, 1.65f - p.Slot.Id / 5 % 3 * 1.65f);
                p.AI.patrolPosition = seat;
                if ((p.Actor.transform.position - seat).sqrMagnitude > 2.25f) p.AI.MoveToPos(seat);
            }
        }

        internal void TickPairs()
        {
            if (disposed || rewards == null) return;
            bool fading = shifting && moving == MyriadDeck.Gallery || Current == MyriadDeck.Well || Current == MyriadDeck.Tower;
            if (fading)
            {
                if (sunBeam != 0) { fx.Cancel(sunBeam); sunBeam = 0; }
                if (pairMenu != null && !pairMenu.IsCancellationRequested) pairMenu.Cancel();
            }
            else BeamAtSun();
            if (!shifting && showUntil > 0)
            {
                if (Time.time >= showUntil) EndPlay();
                else if (Time.time >= nextCall)
                {
                    nextCall = Time.time + .72f;
                    Audience();
                }
            }
            TickPassages();
            TickChai();
            QuestFeet();
            TickLodgers();
            TickPages();
            TickMoments();
        }

        internal void DisposePairs()
        {
            PairJoined = null;
            SunReached = null;
            ShowOver = null;
            pairMenu?.Cancel();
            foreach (var station in stations) if (station) station.World = null;
            if (sunBeam != 0) fx?.Cancel(sunBeam);
            sunBeam = 0;
            EndPlay();
            UnbindObjectives();
            DisposePages();
            DisposeMoments();
            DisposeLodgers();
            DisposePassages();
            DisposeDepartures();
            DisposeChai();
        }
    }

    public sealed class MyriadPairInteractable : BossRushBuildingInteractableBase
    {
        internal string Key;
        internal MyriadPair Pair;
        internal MyriadWorld World;
        protected override string InteractNameKey { get { return Key; } }
        protected override string LogPrefix { get { return "[Myriad] "; } }
        protected override bool IsBuildingInteractable() { return World != null && World.CanClaim(this); }
        protected override void OnInteractCompleted() { World?.PairUse(this); }
    }
}
