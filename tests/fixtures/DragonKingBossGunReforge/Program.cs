using System;
using ItemStatsSystem;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal static class Regression
    {
        private static void Main()
        {
            var cannon = new Item(DragonKingBossGunConfig.WeaponTypeId);
            Stat damage = cannon.Stats.Add("Damage", 26f);
            Stat capacity = cannon.Stats.Add("Capacity", 17f);
            var attachment = new object();
            damage.AddModifier(new Modifier(ModifierType.Add, 2f, attachment));
            damage.AddModifier(new Modifier(ModifierType.PercentageMultiply, 0.2f, attachment));
            capacity.AddModifier(new Modifier(ModifierType.PercentageMultiply, 0.5f, attachment));
            var gun = new ItemSetting_Gun(cannon) { Loaded = new Item(603), TargetBulletID = 603 };

            DragonKingBossGunRuntime.RefreshAmmoProfileAfterRuntimeRestore(cannon);
            Check(damage.Value, 25.8f, "assault damage applies before attachments");

            // Reforge writes a permanent basis before dispatching the weapon's registered callback.
            damage.BaseValue = 39f;
            DragonKingBossGunRuntime.RefreshAmmoProfileAfterRuntimeRestore(cannon);
            Check(damage.BaseValue, 39f, "reforging and refreshing preserve the saved basis");
            Check(damage.Value, 37.5f, "reforged damage immediately uses the same ammo and attachments");

            gun.Loaded = null;
            gun.TargetBulletID = 630;
            DragonKingBossGunRuntime.TryApplyAmmoProfileFromTargetType(gun, 630, "select shotgun");
            Check(capacity.BaseValue, 17f, "profile does not rewrite capacity");
            Check(capacity.Value, 16.5f, "magazine rounds before the attachment multiplier");
            Check(damage.Value, 79.62f, "switching replaces the assault modifier");
            DragonKingBossGunRuntime.RefreshAmmoProfileAfterRuntimeRestore(cannon);
            Check(capacity.Value, 16.5f, "refresh uses selected ammo even if the magazine is empty");
            Check(damage.Modifiers.Count, 3, "reapplying the same profile cannot stack");

            var reloaded = new Item(cannon.TypeID);
            Stat reloadedDamage = reloaded.Stats.Add("Damage", 39f);
            var reloadedGun = new ItemSetting_Gun(reloaded) { Loaded = new Item(603), TargetBulletID = -1 };
            DragonKingBossGunRuntime.RefreshAmmoProfileAfterRuntimeRestore(reloaded);
            Check(reloadedDamage.Value, 29.25f, "fresh instance restores the saved basis and loaded ammo");
            Check(damage.Value, 79.62f, "loading another gun does not replace the original profile");

            gun.TargetBulletID = -1;
            DragonKingBossGunRuntime.TryApplyAmmoProfileFromTargetType(gun, -1, "clear selection");
            Check(damage.Value, 49.2f, "clearing the selection preserves accessories and the reforge");
            Check(capacity.Value, 25.5f, "clearing the selection restores attachment-adjusted magazine capacity");
            Check(damage.Modifiers.Count, 2, "clearing removes only the ammo modifier");

            reloaded.Destroy();
            Check(reloadedDamage.Modifiers.Count, 0, "destroying the item detaches its modifier");
            Check(reloadedDamage.BaseValue, 39f, "lifecycle cleanup preserves the saved basis");
            Console.WriteLine("DragonKingBossGunReforge: PASS");
        }

        private static void Check(float actual, float expected, string description)
        {
            if (!float.IsFinite(actual) || Math.Abs(actual - expected) > 0.0001f)
                throw new InvalidOperationException($"{description}: expected {expected}, got {actual}");
        }
    }
}
