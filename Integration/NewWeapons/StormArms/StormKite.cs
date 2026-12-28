using System.Collections.Generic;
using Duckov.Economy;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class StormKiteUsage : UsageBehavior
    {
        internal static void Attach(Item item)
        {
            StormKiteUsage behavior = item.GetComponent<StormKiteUsage>();
            if (behavior == null) behavior = item.gameObject.AddComponent<StormKiteUsage>();
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            usage.behaviors.Add(behavior);
            usage.useDurability = true;
            usage.durabilityUsage = 0;
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, 0.65f);
        }

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = StormEyeJourney.Tethered
                        ? L10n.T("钉住风眼，靠近列车可挂上车厢。", "Anchor the eye. Stand near a wagon to hitch it.")
                        : L10n.T("在风眼内放飞，系在腰上。", "Fly it inside a moving eye to tether the wind.")
                };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            var main = user as CharacterMainControl;
            return BossRushPacks.IsOn(BossRushPackIds.Bestiary) && main != null && main == CharacterMainControl.Main && main.Health != null && !main.Health.IsDead
                && item != null && item.TypeID == BossRushItemIds.StormKite && !item.IsBeingDestroyed
                && item.GetRoot() == main.CharacterItem && !SceneLoader.IsSceneLoading && StormEyeJourney.CanUse(item, main);
        }

        protected override void OnUse(Item item, object user)
        {
            if (CanBeUsed(item, user)) StormEyeJourney.Use(item, (CharacterMainControl)user);
        }
    }

    internal static class StormKiteFormula
    {
        internal const string Id = "BossRush_StormKite";
        // 官方 848 遮眼布。实机物品表没有叫「布料」的通用材料。
        internal const int Fabric = 848;
        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = Id, LogPrefix = StormArmsConfig.LogPrefix, Build = Build,
                IsUnlocked = () => StormSurgeState.FlippedNow, TryUnlock = null,
                UnlockFailedWarning = "岚潮初开后可以做岚鸢",
                ListMissingWarning = "工作台配方表不可用，岚鸢未登记",
                IsAvailable = () => StormArmsConfig.EnsureRegistered(BossRushItemIds.StormKite),
                BlueprintTypeId = 0, TryRegisterBlueprint = null, ResultTypeId = BossRushItemIds.StormKite
            };
        }
        private static CraftingFormula Build()
        {
            return new CraftingFormula
            {
                id = Id, result = new CraftingFormula.ItemEntry { id = BossRushItemIds.StormKite, amount = 1 },
                tags = new[] { ZhurongFormula.WorkbenchTag }, requirePerk = string.Empty,
                cost = new Cost
                {
                    money = 0L,
                    items = new[]
                    {
                        new Cost.ItemEntry { id = BestiaryItemIds.StormCrystal, amount = 3 },
                        new Cost.ItemEntry { id = Fabric, amount = 1 }
                    }
                }
            };
        }
    }
}
