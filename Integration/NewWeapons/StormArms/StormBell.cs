// ============================================================================
// StormBell.cs - 召岚铃：三样信物和岚晶打成，在望月川露天的地方摇响，岚君就来
// ============================================================================
// 三只岚使都打倒过，工作台才有这条配方。第一次的岚君自己会来（坝那边的风柱，StormSurgeCall），打赢以后靠它再请。
// 摇响就用掉；岚君没请来（刷不出来、已经离开）把铃还给你。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.Economy;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class StormBellUsage : UsageBehavior
    {
        internal const float UseSeconds = 2.4f;
        private const float Sky = 40f;

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                return new DisplaySettingsData
                {
                    display = true,
                    description = L10n.T("使用：在望月川露天的地方摇响，岚君会来。", "Use: ring it under open sky in Moonwatch Vale, and the Stormlord comes.")
                };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            return item != null && main != null && user as CharacterMainControl == main && main.Health != null && !main.Health.IsDead && Welcome(main);
        }

        /// <summary>在望月川、头顶没有东西、它还没来、坝那边也没有风柱等着。</summary>
        internal static bool Welcome(CharacterMainControl main)
        {
            LevelManager level = LevelManager.Instance;
            if (level == null || level.IsBaseLevel || SceneLoader.IsSceneLoading) return false;
            if (!BossRushPacks.IsOn(BossRushPackIds.Bestiary)) return false; // 用了就没，包没生效时在这里就不让用
            if (StormLord.Active != null || StormLordGate.Standing || !MoonwatchRaidScene.IsActiveScene) return false;
            int roof = GameplayDataSettings.Layers.wallLayerMask.value | GameplayDataSettings.Layers.groundLayerMask.value;
            return !Physics.Raycast(main.transform.position + Vector3.up * 1.8f, Vector3.up, Sky, roof, QueryTriggerInteraction.Ignore);
        }

        /// <summary>克隆源带来的行为先清掉，再挂铃铛自己的；重复调用结果一致。</summary>
        internal static void Attach(Item item)
        {
            StormBellUsage behavior = item.GetComponent<StormBellUsage>();
            if (behavior == null) behavior = item.gameObject.AddComponent<StormBellUsage>();
            UsageUtilities usage = item.GetComponent<UsageUtilities>();
            if (usage == null) usage = item.gameObject.AddComponent<UsageUtilities>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            else usage.behaviors.Clear();
            usage.behaviors.Add(behavior);
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage, UseSeconds);
        }

        protected override void OnUse(Item item, object user)
        {
            if (!CanBeUsed(item, user)) return;
            Ring(CharacterMainControl.Main).Forget();
        }

        private static async UniTaskVoid Ring(CharacterMainControl player)
        {
            Vector3 at = player.transform.position;
            LevelManager level = LevelManager.Instance;
            Func<bool> here = () => ReferenceEquals(level, LevelManager.Instance) && player != null && player.Health != null && !player.Health.IsDead;
            BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, at);
            BossFxBrushWave.Launch(at, 14f, StormLord.Ink.Main, 1.6f);
            DragonKingFxShared.Shake(at, 0.3f);
            NotificationText.Push(L10n.T("铃声散进风里。水面上有什么翻了个身。", "The bell thins out into the wind. Something turns over beneath the water."));
            await UniTask.Delay(1600);
            if (!here()) return;
            StormLord lord = await StormLordHost.SpawnHereAsync(here);
            if (lord != null || !here()) return;
            Item back = BossRushDynamicItemRegistry.EnsureRegistered(BossRushItemIds.StormBell) ? await ItemAssetsCollection.InstantiateAsync(BossRushItemIds.StormBell) : null;
            if (back != null && player != null) ItemUtilities.SendToPlayer(back, false, false);
        }
    }

    /// <summary>工作台配方：三样信物各一件、岚晶 20。三只岚使都打倒过才解锁，不写官方存档键。</summary>
    internal static class StormBellFormula
    {
        internal const string FormulaId = "BossRush_StormBell";
        internal const int Crystals = 20;

        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = FormulaId,
                LogPrefix = StormArmsConfig.LogPrefix,
                Build = Build,
                IsUnlocked = Unlocked,
                TryUnlock = null,
                UnlockFailedWarning = "召岚铃的配方要三只岚使都打倒过才有",
                ListMissingWarning = "官方配方表字段 list 不在了，召岚铃配方未登记",
                IsAvailable = () => BossRushPacks.IsItemOn(BossRushItemIds.StormBell) && StormArmsConfig.EnsureRegistered(BossRushItemIds.StormBell),
                BlueprintTypeId = 0,
                TryRegisterBlueprint = null,
                ResultTypeId = BossRushItemIds.StormBell,
            };
        }

        internal static bool Unlocked() { return (StormEnvoyHost.Beaten() & StormEnvoyRules.AllBeaten) == StormEnvoyRules.AllBeaten; }

        internal static CraftingFormula Build()
        {
            var formula = new CraftingFormula();
            formula.id = FormulaId;
            formula.result = new CraftingFormula.ItemEntry { id = BossRushItemIds.StormBell, amount = 1 };
            formula.tags = new[] { ZhurongFormula.WorkbenchTag };
            formula.cost = new Cost
            {
                money = 0L,
                items = new[]
                {
                    new Cost.ItemEntry { id = BossRushItemIds.EnvoyTokenTide, amount = 1 },
                    new Cost.ItemEntry { id = BossRushItemIds.EnvoyTokenIron, amount = 1 },
                    new Cost.ItemEntry { id = BossRushItemIds.EnvoyTokenCloud, amount = 1 },
                    new Cost.ItemEntry { id = BestiaryItemIds.StormCrystal, amount = Crystals },
                }
            };
            formula.unlockByDefault = false;
            formula.lockInDemo = false;
            formula.requirePerk = string.Empty;
            formula.hideInIndex = false;
            return formula;
        }

        internal static void EnsureInjected() { if (!CraftingRecipeRegistry.IsInjected(FormulaId)) CraftingRecipeRegistry.EnsureInjected(FormulaId); }
        internal static void Remove() { CraftingRecipeRegistry.Remove(FormulaId); }
    }
}
