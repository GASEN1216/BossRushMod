using System;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;

namespace BossRush
{
    /// <summary>物品随主角跨图。只在场景和装备结构变化时读槽，背包内未佩戴的装备不参加判定。</summary>
    internal static partial class MyriadItemRuntime
    {
        private static bool subscribed, spending;
        private static CharacterMainControl player;
        private static Item held;
        private static int equipped;

        internal static void Subscribe()
        {
            if (subscribed) return;
            subscribed = true;
            CharacterMainControl.OnMainCharacterChangeHoldItemAgentEvent += OnHeld;
            CharacterMainControl.OnMainCharacterSlotContentChangedEvent += OnSlot;
            Health.OnDead += OnKilled;
            LevelManager.OnAfterLevelInitialized += OnReady;
            SceneLoader.onStartedLoadingScene += OnLoading;
            if (CharacterMainControl.Main != null && !SceneLoader.IsSceneLoading) OnReady();
        }

        internal static void Unsubscribe()
        {
            if (subscribed)
            {
                subscribed = false;
                CharacterMainControl.OnMainCharacterChangeHoldItemAgentEvent -= OnHeld;
                CharacterMainControl.OnMainCharacterSlotContentChangedEvent -= OnSlot;
                Health.OnDead -= OnKilled;
                LevelManager.OnAfterLevelInitialized -= OnReady;
                SceneLoader.onStartedLoadingScene -= OnLoading;
            }
            ResetStaticCaches();
            RemovePlans();
        }

        internal static void ResetStaticCaches()
        {
            ClearEffects();
            ClearTools();
            player = null;
            held = null;
            equipped = 0;
            spending = false;
        }

        private static void OnReady()
        {
            if (!subscribed) return;
            InjectPlans();
            var main = CharacterMainControl.Main;
            if (main != null) Refresh(main, main.CurrentHoldItemAgent);
        }

        private static void OnLoading(SceneLoadingContext context) { ResetStaticCaches(); }

        private static void OnKilled(Health who, DamageInfo info)
        {
            if (player != null && who == player.Health) ResetStaticCaches();
        }

        private static void OnHeld(CharacterMainControl who, DuckovItemAgent current)
        {
            if (who != null && who == CharacterMainControl.Main) Refresh(who, current);
        }

        private static void OnSlot(CharacterMainControl who, Slot slot)
        {
            if (who != null && who == CharacterMainControl.Main) Refresh(who, who.CurrentHoldItemAgent);
        }

        private static int Flag(int id)
        {
            int bit = id - BossRushItemIds.MyriadRoundAgain;
            return (uint)bit < 12 ? 1 << bit : 0;
        }

        private static bool CorrectSlot(int id, string key)
        {
            switch (id)
            {
                case BossRushItemIds.MyriadWoodenFace: return key == "FaceMask";
                case BossRushItemIds.MyriadPaperCoat: return key == "Armor";
                case BossRushItemIds.MyriadStuddedHelm: return key == "Helmat";
                case BossRushItemIds.MyriadEaveBell: return key == "Headset";
                case BossRushItemIds.MyriadHundredDrawers: return key == "Backpack";
                default: return id >= BossRushItemIds.MyriadSwapDrum && key != null && key.StartsWith("Totem", StringComparison.Ordinal);
            }
        }

        private static void Refresh(CharacterMainControl who, DuckovItemAgent current)
        {
            if (!subscribed || who == null || who.Health == null || who.Health.IsDead || !who.CharacterItem) return;
            if (who != player) ResetStaticCaches();
            player = who;
            Item previous = held;
            held = current == null ? null : current.Item;
            int next = held != null && (held.TypeID == BossRushItemIds.MyriadRoundAgain ||
                held.TypeID == BossRushItemIds.MyriadFinalBeat) ? Flag(held.TypeID) : 0;
            if (who.CharacterItem.Slots != null)
                foreach (Slot slot in who.CharacterItem.Slots)
                {
                    Item item = slot == null ? null : slot.Content;
                    if (item == null || Flag(item.TypeID) == 0 || !CorrectSlot(item.TypeID, slot.Key)) continue;
                    next |= Flag(item.TypeID);
                }
            int before = equipped;
            equipped = next;
            if (before != next || !ReferenceEquals(previous, held)) OnEquipmentChanged(before, previous);
        }

        internal static bool Has(int id)
        {
            return (equipped & Flag(id)) != 0 && player != null && player == CharacterMainControl.Main &&
                player.Health != null && !player.Health.IsDead;
        }

        private static Inventory Pack()
        {
            var who = CharacterMainControl.Main;
            return subscribed && who != null && who.Health != null && !who.Health.IsDead && who.CharacterItem != null
                ? who.CharacterItem.Inventory : null;
        }

        private static bool Valid(Item item, int id)
        {
            return item != null && !item.IsBeingDestroyed && item.TypeID == id &&
                (id != BossRushItemIds.MyriadDrawerKey || item.Durability >= 1);
        }

        /// <summary>主背包内实物件数。钥匙只算还有次数的原件。</summary>
        internal static int Count(int typeId)
        {
            var bag = Pack();
            int count = 0;
            if (bag != null)
                foreach (Item item in bag)
                    if (Valid(item, typeId)) count += item.StackCount;
            return count;
        }

        /// <summary>同步交互，action 只做门、鼓、灯或剧情的提交。失败、没带、并发重入都不扣物。</summary>
        internal static bool TrySpend(int typeId, Func<bool> action)
        {
            if (spending || action == null || (typeId != BossRushItemIds.MyriadDrumToken &&
                typeId != BossRushItemIds.MyriadDrawerKey && typeId != BossRushItemIds.MyriadLampOil &&
                typeId != BossRushItemIds.MyriadKuangPlaque)) return false;
            var bag = Pack();
            if (bag == null) return false;
            Item source = null;
            foreach (Item item in bag)
                if (Valid(item, typeId) && (source == null || item.Durability < source.Durability)) source = item;
            if (source == null) return false;
            spending = true;
            try
            {
                if (!action()) return false;
                if (typeId == BossRushItemIds.MyriadDrawerKey && source.Durability >= 2f) source.Durability -= 1f;
                else if (source.StackCount > 1) source.StackCount--;
                else source.DestroyTree();
                return true;
            }
            finally { spending = false; }
        }

        static partial void OnEquipmentChanged(int previousMask, Item previousWeapon);
        static partial void ClearEffects();
        static partial void InjectPlans();
        static partial void RemovePlans();
    }
}
