// ============================================================================
// StormStoryQuests.cs - 岚潮终局接力主线 590350–590356（owner 2026-12-23 授权，AGENTS.md §10）
// ============================================================================
// 登记共享 OfficialQuestProjection，复用已有 5 位给予者（5910 考古学家、5914 闸伯、5915 余响、5902 浮舟、5930 老观测员）。
// 旧档已击倒岚使 / 岚君 / 岚染野兽直接满足目标；无提交物扣除，死亡不撤销接取。
// 奖励：岚晶 + 金钱（补偿式事务）+ 经验（EXPManager.AddExp）；地图 NPC 交付时物品自动寄往基地自提点。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov;
using Duckov.Quests;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormStoryQuests : IOfficialQuestClient
    {
        internal const int FirstQuestId = 590350;
        internal const int MaxAuthorizedQuestId = 590369;

        private const int ArchaeologistGiver = ArchaeologistQuests.GiverId; // 5910
        private static readonly int ZhaboGiver = NpcQuestCatalog.GiverIds[NpcQuestCatalog.Zhabo]; // 5914
        private static readonly int YuXiangGiver = NpcQuestCatalog.GiverIds[NpcQuestCatalog.YuXiang]; // 5915
        private static readonly int FuzhouGiver = NpcQuestCatalog.GiverIds[NpcQuestCatalog.Fuzhou]; // 5902
        private static readonly int ObserverGiver = NpcQuestCatalog.GiverIds[NpcQuestCatalog.FirstMoonwatchChain + 10]; // 5930

        private static readonly int[] QuestGivers =
        {
            ArchaeologistGiver, ZhaboGiver, YuXiangGiver, FuzhouGiver,
            ArchaeologistGiver, ObserverGiver, ArchaeologistGiver
        };
        private static readonly int[] UniqueGivers = { ArchaeologistGiver, ZhaboGiver, YuXiangGiver, FuzhouGiver, ObserverGiver };
        // 拆分版：每条除了百兽志，还要目标或交接人所在的那张图（岚君在望月川）。缺哪张就不登记哪条，别的照常接得上。
        private static readonly string[] QuestMapPacks =
        {
            BossRushPackIds.Bestiary, BossRushPackIds.Tidegate, BossRushPackIds.LastShift, BossRushPackIds.SkyIsland,
            BossRushPackIds.Moonwatch, BossRushPackIds.Moonwatch, BossRushPackIds.Moonwatch
        };
        private static readonly int[] CrystalRewards = { 5, 6, 6, 6, 15, 10, 10 };
        private static readonly int[] MoneyRewards = { 2500, 4000, 4000, 4000, 10000, 6000, 8000 };
        private static readonly int[] ExpRewards = { 400, 600, 600, 600, 1200, 800, 1000 };

        private readonly StormStoryRuntimeModule owner;
        private readonly OfficialQuestProjection projection;
        private readonly HashSet<int> pendingPayments = new HashSet<int>();
        private bool deliveryActive;

        internal StormStoryQuests(StormStoryRuntimeModule owner, OfficialQuestProjection projection)
        {
            this.owner = owner;
            this.projection = projection;
            if (projection == null)
            {
                Debug.LogWarning(StormStoryRuntimeModule.LogTag + " 官方任务核心尚未就绪，岚潮接力主线未注册");
                return;
            }
            for (int i = 0; i < StormStoryData.QuestCount; i++) projection.Register(Build(i));
        }

        private OfficialQuestBinding Build(int i)
        {
            int questId = FirstQuestId + i;
            return new OfficialQuestBinding
            {
                QuestId = questId,
                GiverId = QuestGivers[i],
                ObjectName = "BossRush_StormStory_OfficialQuest" + (i + 1),
                NameKey = StormStoryText.NameKey(i),
                DescriptionKey = StormStoryText.BodyKey(i),
                Client = this,
                Packs = new[] { BossRushPackIds.Bestiary, QuestMapPacks[i] },
                CanOffer = () => CanOffer(i),
                CanDeliver = () => CanDeliver(i),
                IsAccepted = () => owner.Data != null && owner.Data.IsAccepted(i),
                IsDelivered = () => owner.Data != null && owner.Data.IsDone(i),
                RewardPaid = () => owner.Data != null && owner.Data.IsDone(i),
                RewardsToInbox = () => !InBase(),
                StateStamp = () => Stamp(i),
                Accept = (out string message) => Accept(i, out message),
                Deliver = (out string message) => Deliver(i, out message),
                BeginDelivery = (Func<bool> collect, out string message) => BeginDelivery(i, collect, out message),
                EndDelivery = EndDelivery,
                PayReward = () => PayExp(i),
                DeliverBlocked = () => StormStoryText.QuestNotYet,
                RewardMoney = MoneyRewards[i],
                RewardExp = ExpRewards[i],
                RewardItems = new[] { new OfficialQuestItemStack(BestiaryItemIds.StormCrystal, CrystalRewards[i]) },
                Tasks = new[]
                {
                    new OfficialQuestTaskBinding
                    {
                        TaskId = 1,
                        Done = () => Done(i),
                        Description = () => TaskDescription(i),
                        ExtraHint = () => StormStoryText.QuestHint(i)
                    }
                }
            };
        }

        private bool CanOffer(int i)
        {
            StormStoryData d = owner.Data;
            if (d == null || !owner.Writable || deliveryActive || d.IsAccepted(i) || d.IsDone(i) || !PlayerAlive()) return false;
            if (!InLevel()) return false;
            switch (i)
            {
                case 0: return InBase() && StormSurgeState.FlippedNow;
                case 1: return d.IsDone(0) && TidegateStory.RouteUnlocked;
                case 2: return d.IsDone(0);
                case 3: return d.IsDone(0) && IsSkyIslandUnlocked();
                case 4: return InBase() && MoonwatchRaidScene.Enabled && d.IsDone(0) && AllEnvoysBeaten();
                case 5: return MoonwatchRaidScene.Enabled && AllEnvoysBeaten();
                case 6: return InBase() && d.IsDone(4) && LordBeaten();
                default: return false;
            }
        }

        private bool CanDeliver(int i)
        {
            StormStoryData d = owner.Data;
            if (d == null || !owner.Writable || !d.IsAccepted(i) || d.IsDone(i) || !PlayerAlive()) return false;
            if (ExpRewards[i] > 0 && EXPManager.Instance == null) return false;
            bool baseOnly = i == 0 || i == 4 || i == 6;
            if (baseOnly ? !InBase() : !InLevel()) return false;
            return Done(i);
        }

        private static bool Done(int i)
        {
            switch (i)
            {
                case 0: return StormTouchedProgress() >= 3 || AnyStormLairSlain();
                case 1: return BestiaryLedger.Kills(StormEnvoyRules.Ids[(int)StormEnvoyKind.Anchor]) > 0;
                case 2: return BestiaryLedger.Kills(StormEnvoyRules.Ids[(int)StormEnvoyKind.Derail]) > 0;
                case 3: return BestiaryLedger.Kills(StormEnvoyRules.Ids[(int)StormEnvoyKind.Longsail]) > 0;
                case 4:
                case 5: return LordBeaten();
                case 6:
                    return BestiaryLedger.Kills(StormEnvoyHost.LordId) >= 2
                        || HasEquippedZheyue()
                        || ItemUtilities.GetItemCount(BossRushItemIds.StormBell) > 0
                        || ItemUtilities.GetItemCount(BossRushItemIds.Zheyue) > 0;
                default: return false;
            }
        }

        // 官方 GetItemCount 只查仓库、背包和宠物栏，装备后折月会离开背包。
        private static bool HasEquippedZheyue()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            var slot = player != null ? player.MeleeWeaponSlot() : null;
            var weapon = slot != null ? slot.Content : null;
            return weapon != null && weapon.TypeID == BossRushItemIds.Zheyue;
        }

        private static string TaskDescription(int i)
        {
            if (i == 0 && !AnyStormLairSlain())
                return StormStoryText.QuestGoal(i) + " " + Math.Min(StormTouchedProgress(), 3) + "/3";
            return StormStoryText.QuestGoal(i);
        }

        private int Stamp(int i)
        {
            StormStoryData d = owner.Data;
            if (d == null) return 0;
            if (d.IsDone(i)) return 1000;
            if (d.IsAccepted(i)) return Done(i) ? 20 : 1 + Math.Min(i == 0 ? StormTouchedProgress() : 0, 3);
            return CanOffer(i) ? 2000 : 0;
        }

        private bool Accept(int i, out string message)
        {
            message = StormStoryText.QuestLater;
            if (!CanOffer(i) || !owner.Commit(d => d.Accepted |= 1 << i)) return false;
            message = StormStoryText.QuestAccept(i);
            Changed();
            return true;
        }

        /// <summary>先发钱、再写完成事实；写入失败则退款，无法退回时防重付。</summary>
        private bool Deliver(int i, out string message)
        {
            message = StormStoryText.QuestNotYet;
            if (!CanDeliver(i)) return false;
            int questId = FirstQuestId + i;
            int money = MoneyRewards[i];
            bool paidNow = false;
            if (money > 0 && !pendingPayments.Contains(questId))
            {
                if (!BossRushMoneyTransfer.TryAdd(money, "StormStory")) { message = StormStoryText.QuestLater; return false; }
                paidNow = true;
                pendingPayments.Add(questId);
            }
            if (!owner.Commit(d => { d.Accepted &= ~(1 << i); d.Done |= 1 << i; }))
            {
                if (paidNow && BossRushMoneyTransfer.TryDebit(money, true, true, "StormStory"))
                {
                    pendingPayments.Remove(questId);
                    message = L10n.T("这笔没记上，钱先收回了，过会儿再来交。", "That didn't get recorded, so the money was taken back. Hand it in again shortly.");
                }
                else if (pendingPayments.Contains(questId))
                {
                    message = L10n.T("钱已经给你了，这笔还没记上。过会儿再交一次，不会再给钱。", "You've already been paid, but it wasn't recorded. Hand it in again shortly; you won't be paid twice.");
                }
                return false;
            }
            pendingPayments.Remove(questId);
            message = StormStoryText.QuestFinish(i);
            Changed();
            return true;
        }

        private bool BeginDelivery(int i, Func<bool> collect, out string message)
        {
            message = StormStoryText.QuestLater;
            if (deliveryActive || !CanDeliver(i) || !owner.Persistence.BeginDelivery(collect, !InBase())) return false;
            deliveryActive = true;
            message = null;
            return true;
        }

        private void EndDelivery(bool committed)
        {
            deliveryActive = false;
            if (owner.Persistence != null) owner.Persistence.EndDelivery(committed);
        }

        private void PayExp(int i)
        {
            int exp = ExpRewards[i];
            if (exp <= 0) return;
            try
            {
                if (!EXPManager.AddExp(exp))
                    Debug.LogWarning(StormStoryRuntimeModule.LogTag + " 经验未发放 quest=" + (FirstQuestId + i));
            }
            catch (Exception e) { Debug.LogWarning(StormStoryRuntimeModule.LogTag + " 发放经验失败: " + e.Message); }
        }

        private bool IsSkyIslandUnlocked()
        {
            bool onIsland;
            SkyIslandStoryService story = SkyIslandOfficialQuestStory.Resolve(owner.Host, out onIsland);
            return story != null && story.Current != null && story.Current.SkyIslandRouteUnlocked;
        }

        private static bool AllEnvoysBeaten()
        {
            return (StormEnvoyHost.Beaten() & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten;
        }

        private static bool LordBeaten()
        {
            return (StormEnvoyHost.Beaten() & StormEnvoyRules.LordBeaten) != 0;
        }

        private static int StormTouchedProgress()
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null || catalog.Families == null) return 0;
            int total = 0;
            for (int i = 0; i < catalog.Families.Count; i++)
            {
                BestiaryFamily f = catalog.Families[i];
                if (f != null) total += BestiaryLedger.StormKills(f.Id);
            }
            return total;
        }

        private static bool AnyStormLairSlain()
        {
            BestiaryCatalogData catalog = BestiaryData.Catalog;
            if (catalog == null || catalog.Families == null) return false;
            for (int i = 0; i < catalog.Families.Count; i++)
            {
                BestiaryFamily f = catalog.Families[i];
                if (f != null && f.Slot == BestiarySlot.Lair && BestiaryLedger.StormKills(f.Id) > 0) return true;
            }
            return false;
        }

        private static bool InBase()
        {
            LevelManager level = LevelManager.Instance;
            return level != null && level.IsBaseLevel && !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
        }

        private static bool InLevel()
        {
            return LevelManager.Instance != null && !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
        }

        private static bool PlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead;
        }

        internal void Changed() { if (projection != null) projection.NotifyProgressChanged(this); }
        internal void OnSlotChanged() { deliveryActive = false; pendingPayments.Clear(); }
        internal void RefreshAllMarkers()
        {
            for (int i = 0; i < UniqueGivers.Length; i++) OfficialQuestGiverLocator.RefreshMarkerFor(UniqueGivers[i]);
        }

        string IOfficialQuestClient.LogTag { get { return StormStoryRuntimeModule.LogTag; } }
        bool IOfficialQuestClient.Ready { get { return owner.Data != null; } }
        int IOfficialQuestClient.Slot { get { return owner.Slot; } }
        void IOfficialQuestClient.BeginTick() { }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) RefreshAllMarkers(); }
        void IOfficialQuestClient.RefreshMarkers() { RefreshAllMarkers(); }

        internal void Dispose() { if (projection != null) projection.UnregisterClient(this); }
    }
}
