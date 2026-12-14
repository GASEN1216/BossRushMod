using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    public sealed class MoonwatchToolUsage : UsageBehavior
    {
        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                var item = GetComponent<Item>();
                return new DisplaySettingsData { display = true, description = item ? item.DisplayName : "" };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            var who = user as CharacterMainControl;
            return item && !item.IsBeingDestroyed && item.Durability > 0 && who && who == CharacterMainControl.Main &&
                who.Health && !who.Health.IsDead && LevelManager.Instance && !LevelManager.Instance.IsBaseLevel &&
                !SceneLoader.IsSceneLoading && MoonwatchRuntimeModule.Gear?.Tools.CanUse(item.TypeID) == true;
        }

        protected override void OnUse(Item item, object user)
        {
            if (!CanBeUsed(item, user)) return;
            var gear = MoonwatchRuntimeModule.Gear;
            if (item.TypeID == BossRushItemIds.MoonwatchBearTrap)
            {
                if (gear.Tools.Place(CharacterMainControl.Main)) item.Durability = 0;
            }
            else gear.Tools.Shout(gear, CharacterMainControl.Main);
        }
    }
}
