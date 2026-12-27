using System;
using System.Collections.Generic;
using BossRush;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

internal static class Program
{
    private static int checks, failures;
    private static void Check(bool ok, string reason)
    { checks++; if (!ok) { failures++; Console.WriteLine("FAIL " + reason); } }
    private static Item Affixed(params string[] ids)
    {
        var item = new Item { TypeID = 42 };
        foreach (string id in ids) item.Affixes.Add(new AffixSlotView { AffixId = id, Tier = 1 });
        return item;
    }
    private static CharacterMainControl Reset(params string[] ids)
    {
        AffixRuntimeService.ResetStaticCaches();
        BossRushCoop.IsConnected = BossRushCoop.IsHost = false;
        BossRushCoop.RunId = BossRushCoop.SceneToken = null; BossRushCoop.Guest = BossRushCoop.Replica = null;
        BossRushUI.Paused = false;
        ModBehaviour.Instance = new ModBehaviour(); LevelManager.Instance = new LevelManager(); Time.time = 10f;
        CharacterMainControl.Main = new CharacterMainControl();
        CharacterMainControl.Main.Health.team = Teams.player;
        CharacterMainControl.Main.Armor = Affixed(ids);
        AffixRuntimeService.EnsureRuntime();
        return CharacterMainControl.Main;
    }
    private static void ForgePricingAndEligibility()
    {
        var item = new Item { Capacity = 3, ForgeBaseCost = 1000 };
        Check(AffixForgeSystem.GetStoneCost(item) == 3, "three empty slots cost three stones");
        Check(AffixForgeSystem.GetMoneyCost(item) == 30000, "initial fee uses reforge cost for every rolled slot");
        item.Affixes.Add(new AffixSlotView { AffixId = AffixDefinitions.Id_Lifesteal, Tier = 1, Locked = true });
        Check(AffixForgeSystem.GetStoneCost(item) == 2, "locking one slot removes exactly one stone");
        Check(AffixForgeSystem.GetMoneyCost(item) == 22000, "retained common affix adds its surcharge");
        item.Affixes[0] = new AffixSlotView { AffixId = AffixDefinitions.Id_DeathBurst, Tier = 3, Locked = true };
        Check(AffixForgeSystem.GetMoneyCost(item) == 25000, "rare affix adds more than common without compounding its tier");
        item.Affixes[0] = new AffixSlotView { AffixId = AffixDefinitions.Id_DeathBurst, Tier = 1, Locked = true };
        Check(AffixForgeSystem.GetMoneyCost(item) == 25000, "rarity surcharge is independent of affix tier");
        item.ForgeBaseCost = int.MaxValue;
        Check(AffixForgeSystem.GetMoneyCost(item) == int.MaxValue, "large base prices saturate without wrapping negative");
        var restored = new Item { TypeID = 500099, Quality = 0 };
        Check(AffixForgeSystem.CanAffixForge(restored) && restored.Setting is ItemSetting_MeleeWeapon,
            "restored custom weapon is configured before eligibility is evaluated");
        var armor = new Item(); armor.Tags.Add("Armor");
        Check(AffixForgeSystem.CanAffixForge(armor), "custom armor tag is accepted");
        var gun = new Item { Setting = new ItemSetting_Gun() }; gun.Tags.Add("Weapon");
        Check(AffixItemData.GetEquipMask(gun) == AffixEquipMask.Gun, "weapon component wins over generic weapon tag");
        var backpack = new Item(); backpack.Tags.Add("Backpack");
        Check(!AffixForgeSystem.CanAffixForge(backpack), "unsupported utility gear stays excluded");
    }

    private static CharacterMainControl Enemy(float hp = 1000f)
    {
        var e = new CharacterMainControl(); e.Health.CurrentHealth = hp; e.Health.MaxHealth = hp;
        e.Health.team = Teams.wolf; return e;
    }
    private static DamageInfo Hit(CharacterMainControl source, float damage = 10f)
    { return new DamageInfo(source) { damageValue = damage, fromWeaponItemID = 42 }; }
    private static void Main()
    {
        ForgePricingAndEligibility();
        AffixNameDisplay();
        ThornsFinalDamageAndCooldown();
        RuntimeModifierTracking();
        CharacterMainControl player = Reset(AffixDefinitions.Id_DeathBurst);
        CharacterMainControl first = Enemy(1f), second = Enemy(), third = Enemy(), near = Enemy();
        ExplosionManager explosions = LevelManager.Instance.ExplosionManager;
        explosions.Initial = new[] { first.Health, second.Health, third.Health };
        explosions.Secondary = new[] { first.Health, near.Health };
        explosions.CreateExplosion(new Vector3(), 10f, Hit(player));
        Check(second.Health.Hits.Count == 1 && third.Health.Hits.Count == 1,
            "original explosion must damage every original target despite first kill");
        Check(explosions.MaxDepth == 1 && explosions.Calls == 1, "death burst must leave official explosion stack before damage");
        ModBehaviour.Instance.Advance();
        Check(near.Health.Hits.Count == 1 && explosions.Calls == 2, "death burst still damages nearby enemy next frame");
        Check(!explosions.LastCanHurtSelf && explosions.Last.isFromBuffOrEffect && explosions.Last.fromWeaponItemID == 0,
            "delayed blast retains player safety and effect attribution");
        Enemy(1).Health.Hurt(Hit(player)); BossRushUI.Paused = true; ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 2 && ModBehaviour.Instance.Pending.Count == 1, "affix damage waits while game is paused");
        player.Equip(null); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 2 && ModBehaviour.Instance.Pending.Count == 0, "paused affix work cancels on unequip");
        BossRushUI.Paused = false;

        foreach (string cancellation in new[] { "unequip", "reequip", "death", "death_revive", "scene", "player", "owner", "shutdown", "destroy" })
        {
            player = Reset(AffixDefinitions.Id_DeathBurst);
            explosions = LevelManager.Instance.ExplosionManager;
            ModBehaviour host = ModBehaviour.Instance;
            Enemy(1).Health.Hurt(Hit(player));
            if (cancellation == "unequip") player.Equip(null);
            if (cancellation == "reequip") { Item armor = player.Armor; player.Equip(null); player.Equip(armor); }
            if (cancellation == "death" || cancellation == "death_revive")
            {
                player.Health.Hurt(Hit(Enemy(), 200));
                if (cancellation == "death_revive") { player.Health.IsDead = false; player.Health.CurrentHealth = 100; }
            }
            if (cancellation == "scene") { LevelManager.Instance = new LevelManager(); LevelManager.Initialize(); }
            if (cancellation == "player") CharacterMainControl.Main = new CharacterMainControl();
            if (cancellation == "owner") ModBehaviour.Instance = new ModBehaviour();
            if (cancellation == "shutdown") AffixRuntimeService.ShutdownRuntime();
            if (cancellation == "destroy") UnityEngine.Object.Destroy(player.gameObject);
            host.Advance();
            Check(explosions.Calls == 0 && LevelManager.Instance.ExplosionManager.Calls == 0,
                "obsolete delayed burst cancelled after " + cancellation);
        }

        player = Reset(AffixDefinitions.Id_DeathBurst);
        explosions = LevelManager.Instance.ExplosionManager;
        DamageInfo effect = Hit(player); effect.isFromBuffOrEffect = true;
        Enemy(1).Health.Hurt(effect); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 0, "effect kill cannot start another death burst");
        Enemy(1).Health.Hurt(Hit(Enemy())); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 0, "NPC kill cannot start player affix");
        player.Equip(null); player.Hold(Affixed(AffixDefinitions.Id_DeathBurst));
        DamageInfo otherWeapon = Hit(player); otherWeapon.fromWeaponItemID = 99;
        Enemy(1).Health.Hurt(otherWeapon); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 0, "held weapon attribution remains strict");
        Enemy(1).Health.Hurt(Hit(player)); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 1, "held affixed weapon remains playable");

        CheckTriggerFeedback();
        CheckCoopClient();

        player = Reset(AffixDefinitions.Id_Thorns, AffixDefinitions.Id_Bulwark, AffixDefinitions.Id_DeathPact);
        CharacterMainControl attacker = Enemy(); int thornsShown = AffixTriggerFeedback.ThornsHits;
        player.Health.Hurt(Hit(attacker, 200));
        Check(attacker.Health.Hits.Count == 0 && player.Buffs.Count == 0, "lethal trailing OnHurt must not reflect or grant buffs");
        Check(AffixTriggerFeedback.ThornsHits == thornsShown, "no thorns feedback when nothing was reflected");
        Check(AffixRuntimeService.ActiveAffixCount == 0 && !AffixRuntimeTicker.Active, "death releases active affixes and drain ticker");
        player.Health.IsDead = false; player.Health.CurrentHealth = 100; LevelManager.Initialize();
        Check(AffixRuntimeService.ActiveAffixCount == 3 && AffixRuntimeTicker.Active, "initialization rebuilds living player equipment after death");
        player.Health.Hurt(Hit(attacker));
        Check(attacker.Health.Hits.Count == 1 && player.Buffs.Count == 1, "nonlethal thorns and bulwark remain usable");
        Check(AffixTriggerFeedback.ThornsHits == thornsShown + 1, "reflected thorns damage shows exactly one feedback ring");
        player.Health.CurrentHealth = 1.5f; AffixRuntimeService.TickDrain(1000);
        Check(player.Health.CurrentHealth == 1f && !player.Health.IsDead, "death pact drain remains nonlethal");
        AffixRuntimeService.ShutdownRuntime();
        Check(AffixRuntimeService.ActiveAffixCount == 0 && !AffixRuntimeTicker.Active, "shutdown releases active state");
        CheckMutators();
        CheckZombieExplosions();
        Console.WriteLine("AffixCombat: " + (checks - failures) + " PASS / " + failures + " FAIL");
        if (failures > 0) Environment.Exit(1);
    }

    private static void AffixNameDisplay()
    {
        Reset();
        AffixRuntimeService.EnsureRuntime();
        Check(Duckov.UI.ItemUIUtilities.SubscriberCount == 1, "selection display hook is idempotent");
        var legacy = Affixed(AffixDefinitions.Id_Thorns, AffixDefinitions.Id_Thorns, "future_affix");
        legacy.Affixes[0] = new AffixSlotView { AffixId = AffixDefinitions.Id_Thorns, Tier = 3, Locked = true };
        legacy.Affixes[1] = new AffixSlotView { AffixId = AffixDefinitions.Id_Thorns, Tier = 2 };
        legacy.Variables.Values["AFX_NAME_1"] = "BossRush_AffixForge_Name_thorns";
        legacy.Variables.Values["AFX_NAME_3"] = "future_name";
        Duckov.UI.ItemUIUtilities.Select(legacy);
        Check(legacy.Variables.GetString("AFX_NAME_1", null) == "BossRush_AffixForge_Name_thorns_T3"
            && legacy.Variables.GetString("AFX_NAME_2", null) == "BossRush_AffixForge_Name_thorns_T2",
            "legacy item names use each saved tier independently of slot position");
        Check(legacy.Affixes[0].Locked && legacy.Affixes[0].Tier == 3
            && legacy.Variables.GetString("AFX_NAME_3", null) == "future_name",
            "display refresh preserves locked strength and unknown future affixes");
        Check(AffixRuntimeService.ActiveAffixCount == 0, "viewing unequipped gear does not activate combat effects");
        int writes = legacy.Variables.Writes;
        Duckov.UI.ItemUIUtilities.Select(legacy);
        Check(legacy.Variables.Writes == writes, "unchanged selection does not rewrite name data");
        foreach (bool english in new[] { false, true })
        {
            L10n.English = english;
            Check(AffixDefinitions.GetDisplayName(AffixDefinitions.Id_Thorns, 3)
                == (english ? "Thorns Ⅲ" : "荆棘 Ⅲ"), "tiered names resolve language at use");
        }
        L10n.English = false;
        AffixRuntimeService.ShutdownRuntime();
        Check(Duckov.UI.ItemUIUtilities.SubscriberCount == 0, "shutdown releases selection display hook");
        Duckov.UI.ItemUIUtilities.Select(null);
    }

    private static void ThornsFinalDamageAndCooldown()
    {
        float[] reflected = { 4f, 7.2f, 11.2f };
        string[] names = { "Ⅰ", "Ⅱ", "Ⅲ" };
        for (int tier = 1; tier <= 3; tier++)
        {
            CharacterMainControl player = Reset();
            Item armor = Affixed(AffixDefinitions.Id_Thorns);
            armor.Affixes[0] = new AffixSlotView { AffixId = AffixDefinitions.Id_Thorns, Tier = tier };
            player.Equip(armor);
            player.Health.MaxHealth = player.Health.CurrentHealth = 1000f;
            player.Health.DamageReceivedFactor = 0.4f;
            CharacterMainControl attacker = Enemy();
            attacker.Health.DamageReceivedFactor = 0.5f;
            player.Health.Hurt(Hit(attacker, 100f));
            Check(attacker.Health.Hits.Count == 1
                && Math.Abs(attacker.Health.Hits[0].damageValue - reflected[tier - 1]) < 0.0001f,
                "thorns tier " + tier + " uses received final damage 40 rather than raw damage 100");
            Check(Math.Abs(attacker.Health.CurrentHealth - (1000f - reflected[tier - 1] * 0.5f)) < 0.001f,
                "reflected hit still goes through attacker's Health.Hurt mitigation");
            DamageInfo hit = attacker.Health.Hits[0];
            Check(hit.fromCharacter == player && hit.isFromBuffOrEffect && !hit.ignoreArmor
                && hit.Element == ElementTypes.physics,
                "reflection retains player attribution, effect recursion marker and physical armor handling");
            player.Health.Hurt(Hit(attacker, 100f));
            Check(attacker.Health.Hits.Count == 1, "same-frame hits cannot bypass thorns cooldown");
            Time.time += 0.34f;
            player.Health.Hurt(Hit(attacker, 100f));
            Check(attacker.Health.Hits.Count == 1, "thorns cooldown remains closed before 0.35 seconds");
            Time.time += 0.02f;
            player.Health.Hurt(Hit(attacker, 100f));
            Check(attacker.Health.Hits.Count == 2, "thorns cooldown reopens after 0.35 seconds");
            Time.time += 1f;
            DamageInfo effect = Hit(attacker, 100f); effect.isFromBuffOrEffect = true;
            player.Health.Hurt(effect);
            Check(attacker.Health.Hits.Count == 2, "effect damage cannot recursively trigger thorns");
            Check(AffixDefinitions.GetDisplayName(AffixDefinitions.Id_Thorns, tier).EndsWith(" " + names[tier - 1]),
                "displayed Roman tier matches thorns strength " + tier);
        }
        AffixRuntimeService.ShutdownRuntime();
    }

    private static void RuntimeModifierTracking()
    {
        var character = new CharacterMainControl();
        var ownerA = new List<BossRushStatModifierRecord>();
        var ownerB = new List<BossRushStatModifierRecord>();
        object sourceA = new object(), sourceB = new object();
        foreach (ModifierType type in new[] { ModifierType.Add, ModifierType.PercentageAdd, ModifierType.PercentageMultiply })
            Check(RuntimeStatModifierTracker.TryAdd(character, "BodyArmor", 0.25f, sourceA,
                ownerA, "affix", type), "shared tracker accepts " + type);
        Stat stat = character.CharacterItem.GetStat("BodyArmor");
        Check(ownerA.Count == 3 && stat.Modifiers.Count == 3
            && stat.Modifiers[0].Type == ModifierType.Add
            && stat.Modifiers[1].Type == ModifierType.PercentageAdd
            && stat.Modifiers[2].Type == ModifierType.PercentageMultiply,
            "shared tracker retains all three explicit modifier types");
        Check(RuntimeStatModifierTracker.TryAdd(character, "BodyArmor", 0.5f, sourceB,
            ownerB, "other", ModifierType.Add), "second owner may attach to same stat");
        Check(!RuntimeStatModifierTracker.TryAdd(character, "__missing__", 1f, sourceA,
            ownerA, "affix", ModifierType.Add) && ownerA.Count == 3,
            "missing stat does not create an untracked record");
        Check(!RuntimeStatModifierTracker.TryAdd(character, "BodyArmor", 0f, sourceA,
            ownerA, "affix", ModifierType.Add) && ownerA.Count == 3,
            "zero value does not attach a modifier");
        bool reported = false;
        Check(!RuntimeStatModifierTracker.TryAdd(character, "__throw__", 1f, sourceA,
            ownerA, "affix", ModifierType.Add, (name, error) =>
            { reported = name == "__throw__" && error.Message.Contains("injected"); }) && reported,
            "failed lookup reaches caller's logging hook");
        RuntimeStatModifierTracker.RemoveAll(ownerA, "affix");
        Check(ownerA.Count == 0 && stat.Modifiers.Count == 1
            && ReferenceEquals(stat.Modifiers[0].Source, sourceB),
            "removal clears only its owner's records");
        RuntimeStatModifierTracker.RemoveAll(ownerB, "other");
        Check(ownerB.Count == 0 && stat.Modifiers.Count == 0,
            "second owner removes its remaining modifier");

        bool statMissing;
        Check(!RuntimeStatModifierTracker.TryAdd(character, "__missing__", 1f, sourceA,
            ownerA, "late stat", ModifierType.Add, out statMissing) && statMissing && ownerA.Count == 0,
            "late-stat caller distinguishes a missing stat from failure to attach");
        stat.AfterAdd = () => { throw new InvalidOperationException("dirty subscriber"); };
        Check(!RuntimeStatModifierTracker.TryAdd(character, "BodyArmor", 0.25f, sourceA,
            ownerA, "late stat", ModifierType.Add, out statMissing) && !statMissing
            && ownerA.Count == 1 && stat.Modifiers.Count == 1,
            "late-stat caller retains cleanup record when subscriber throws after attachment");
        RuntimeStatModifierTracker.RemoveAll(ownerA, "late stat");
        Check(ownerA.Count == 0 && stat.Modifiers.Count == 0, "cleanup removes the modifier from the throwing add");
    }

    // VA-24: lifesteal/overcharge feedback fires after the effect resolves and reports the real heal.
    private static void CheckTriggerFeedback()
    {
        CharacterMainControl player = Reset();
        player.Hold(Affixed(AffixDefinitions.Id_Lifesteal, AffixDefinitions.Id_Overcharge));
        player.Health.CurrentHealth = 50f;
        int lifesteals = AffixTriggerFeedback.Lifesteals, overcharges = AffixTriggerFeedback.Overcharges;
        // 同一发射击结算前，拿同型号武器的敌人先击中另一名敌人。
        ItemAgent_Gun.Shoot();
        Enemy().Health.Hurt(Hit(Enemy()));
        Check(player.Health.CurrentHealth == 50f && AffixTriggerFeedback.Lifesteals == lifesteals
            && AffixTriggerFeedback.Overcharges == overcharges, "NPC crossfire must not proc the player's weapon affixes");
        CharacterMainControl target = Enemy();
        target.Health.Hurt(Hit(player));
        Check(AffixTriggerFeedback.Lifesteals == lifesteals + 1 && AffixTriggerFeedback.LastHealed > 0f
            && Math.Abs(AffixTriggerFeedback.LastHealed - (player.Health.CurrentHealth - 50f)) < 0.001f,
            "lifesteal feedback receives the real healed amount");
        Check(AffixTriggerFeedback.Overcharges == overcharges + 1 && target.Health.Hits.Count == 2,
            "overcharge feedback follows its extra electric hit");
        player.Health.CurrentHealth = player.Health.MaxHealth; Time.time += 1f;
        target.Health.Hurt(Hit(player));
        Check(AffixTriggerFeedback.Lifesteals == lifesteals + 2 && AffixTriggerFeedback.LastHealed == 0f,
            "full-health lifesteal reports zero so no popup is shown");
        // 玩家反馈 2026-10-16：打死敌人的那一下也要回血；灌能仍不在尸体上补伤。
        player.Health.CurrentHealth = 50f; Time.time += 1f;
        CharacterMainControl doomed = Enemy(1f);
        doomed.Health.Hurt(Hit(player));
        Check(doomed.Health.IsDead && AffixTriggerFeedback.Lifesteals == lifesteals + 3
            && player.Health.CurrentHealth > 50f,
            "lifesteal also heals on the killing blow");
        Check(AffixTriggerFeedback.Overcharges == overcharges + 2 && doomed.Health.Hits.Count == 1,
            "overcharge still skips the killing blow");
        AffixRuntimeService.ShutdownRuntime();
    }

    // 客机：命中走 CoopCombat.Hit，击杀走原生补发的 Health.OnDead（血没清零、finalDamage 为 0），挨打分两路到。
    private static void CheckCoopClient()
    {
        CharacterMainControl player = Reset();
        BossRushCoop.IsConnected = true;
        player.Hold(Affixed(AffixDefinitions.Id_Lifesteal, AffixDefinitions.Id_Overcharge, AffixDefinitions.Id_DeathBurst));
        CharacterMainControl replica = Enemy();
        BossRushCoop.Replica = replica;
        replica.transform.position = new Vector3(5, 0, 0);
        player.Health.CurrentHealth = 50f;
        DamageInfo hit = Hit(player); hit.finalDamage = 10f;
        CoopCombat.RaiseHit(replica.Health, hit);
        Check(player.Health.CurrentHealth > 50f, "client lifesteal heals on the host's hit receipt");
        Check(replica.Health.Hits.Count == 1 && replica.Health.Hits[0].isFromBuffOrEffect
            && replica.Health.Hits[0].Element == ElementTypes.electricity, "client overcharge reports one extra effect hit");
        float healed = player.Health.CurrentHealth;
        ExplosionManager explosions = LevelManager.Instance.ExplosionManager;
        replica.Health.ReportDead(Hit(player));
        Check(player.Health.CurrentHealth == healed, "a receipt and its kill notice share one lifesteal cooldown");
        ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 1, "client death burst follows the native kill notice");
        Time.time += 1f;
        CharacterMainControl temporary = Enemy();
        temporary.Health.ReportDead(Hit(player)); ModBehaviour.Instance.Advance();
        Check(player.Health.CurrentHealth > healed, "killing blow without a receipt still heals on the client");
        Check(explosions.Calls == 1, "death burst is skipped when the kill has no real position");
        Time.time += 1f;
        DamageInfo placed = Hit(player); placed.damagePoint = new Vector3(9, 0, 0);
        temporary.Health.ReportDead(placed); ModBehaviour.Instance.Advance();
        Check(explosions.Calls == 2 && explosions.Last.damagePoint.x == 9f, "unknown replica bursts at the host's hit point");

        foreach (bool hurtFirst in new[] { true, false })
        {
            player = Reset(AffixDefinitions.Id_Thorns);
            BossRushCoop.IsConnected = true;
            player.Health.MaxHealth = player.Health.CurrentHealth = 1000f;
            player.Health.DamageReceivedFactor = 0.4f;
            CharacterMainControl attacker = Enemy();
            DamageInfo nameless = Hit(null, 100f), named = Hit(attacker, 100f);
            nameless.damagePoint = named.damagePoint = new Vector3(3, 1, 0);
            named.finalDamage = 100f;
            if (hurtFirst) player.Health.Hurt(nameless); else CoopCombat.RaiseStruck(player.Health, named);
            Check(attacker.Health.Hits.Count == 0, "client thorns waits for both halves of the blow");
            if (hurtFirst) CoopCombat.RaiseStruck(player.Health, named); else player.Health.Hurt(nameless);
            Check(attacker.Health.Hits.Count == 1 && Math.Abs(attacker.Health.Hits[0].damageValue - 4f) < 0.0001f,
                "client thorns reflects the damage actually received");
            Time.time += 1f;
            CoopCombat.RaiseStruck(player.Health, named);
            Time.time += 2f;
            player.Health.Hurt(nameless);
            Check(attacker.Health.Hits.Count == 1, "an avoided blow expires without reflecting");
        }
        AffixRuntimeService.ShutdownRuntime();
        Check(!CoopCombat.Listening, "shutdown releases client combat events");
        BossRushCoop.IsConnected = false;
    }

    private static void CheckMutators()
    {
        CharacterMainControl player = Reset();
        var context = new MutatorContext { Player = player };
        MutatorManager._currentContext = context; MutatorManager.IsActive = true;
        MutatorManager.BindVolatile(context);
        Health.OnDead += MutatorManager.Emit;
        try
        {
            CharacterMainControl first = Enemy(1), second = Enemy(), near = Enemy(1);
            var explosions = LevelManager.Instance.ExplosionManager;
            explosions.Initial = new[] { first.Health, second.Health };
            explosions.Secondary = new[] { near.Health };
            explosions.CreateExplosion(new Vector3(), 10f, Hit(player));
            Check(explosions.Calls == 1 && second.Health.Hits.Count == 1, "mutator kill callback leaves original blast untouched");
            ModBehaviour.Instance.Advance();
            Check(explosions.Calls == 2 && near.Health.IsDead && ModBehaviour.Instance.Pending.Count == 0,
                "volatile remains deals one delayed blast without recursive deaths");
            Check(explosions.LastCanHurtSelf && explosions.Last.isFromBuffOrEffect,
                "volatile remains retains self-damage risk but marks effect attribution");
            DamageInfo effect = Hit(player); effect.isFromBuffOrEffect = true;
            Enemy(1).Health.Hurt(effect); ModBehaviour.Instance.Advance();
            Check(explosions.Calls == 2, "indirect effects cannot retrigger death mutators");
            Enemy(1).Health.Hurt(Hit(player));
            BossRushUI.Paused = true; ModBehaviour.Instance.Advance();
            Check(explosions.Calls == 2 && ModBehaviour.Instance.Pending.Count == 1, "mutator damage waits while paused");
            MutatorManager._currentContext = new MutatorContext { Player = player };
            ModBehaviour.Instance.Advance();
            Check(explosions.Calls == 2, "new mutator context invalidates old delayed callback");
        }
        finally { Health.OnDead -= MutatorManager.Emit; MutatorManager.IsActive = false; MutatorManager._currentContext = null; }
    }

    private static void CheckZombieExplosions()
    {
        CharacterMainControl player = Reset();
        ModBehaviour host = ModBehaviour.Instance;
        var explosions = LevelManager.Instance.ExplosionManager;
        var first = Enemy(); var second = Enemy(); var near = Enemy();
        explosions.Initial = new[] { first.Health, second.Health };
        explosions.Secondary = new[] { near.Health };
        Action<Health, DamageInfo> hurt = (health, info) => { if (!info.isFromBuffOrEffect) host.OptionExplosion(); };
        Health.OnHurt += hurt;
        try
        {
            explosions.CreateExplosion(new Vector3(), 10f, Hit(player));
            Check(second.Health.Hits.Count == 1 && explosions.Calls == 1, "zombie reward explosion leaves original blast untouched");
            Check(host.zombieModeRunState.RunOnlyObjects.Count == 2, "pending reward blasts owned by existing run registry");
            host.Advance();
            Check(explosions.Calls == 3 && explosions.MaxDepth == 1 && !explosions.LastCanHurtSelf,
                "zombie reward blasts keep damage and player safety");
            Check(host.zombieModeRunState.RunOnlyObjects.Count == 0 && host.Pending.Count == 0,
                "completed reward explosions release coroutine records");
        }
        finally { Health.OnHurt -= hurt; }

        foreach (string cancel in new[] { "cleanup", "new_run", "scene", "death", "destroy" })
        {
            player = Reset(); host = ModBehaviour.Instance; explosions = LevelManager.Instance.ExplosionManager;
            host.OptionExplosion();
            if (cancel == "cleanup")
            {
                host.zombieModeRunState.IsCleaningUp = true;
                RunScopedRegistry.ForEachReverse(host.zombieModeRunState.RunOnlyObjects, record => record.Cleanup(true));
            }
            if (cancel == "new_run") host.zombieModeRunState.RunId = 2;
            if (cancel == "scene") LevelManager.Instance = new LevelManager();
            if (cancel == "death") player.Health.IsDead = true;
            if (cancel == "destroy") UnityEngine.Object.Destroy(player.gameObject);
            host.Advance();
            Check(explosions.Calls == 0 && host.zombieModeRunState.RunOnlyObjects.Count == 0,
                "zombie delayed explosion cancelled and record removed after " + cancel);
        }

        player = Reset(); host = ModBehaviour.Instance; explosions = LevelManager.Instance.ExplosionManager;
        host.OptionExplosion(); host.Paused = true; host.Advance();
        Check(explosions.Calls == 0 && host.Pending.Count == 1, "pause holds pending damage");
        host.Paused = false; host.Advance();
        Check(explosions.Calls == 1 && host.zombieModeRunState.RunOnlyObjects.Count == 0, "resume completes pending damage once");
        for (int i = 0; i < 200; i++) { host.OptionExplosion(); host.Advance(); }
        Check(host.zombieModeRunState.RunOnlyObjects.Count == 0 && host.Pending.Count == 0,
            "sustained reward triggers do not accumulate completed coroutine records");
        host.FailScheduling = true; host.OptionExplosion();
        Check(host.zombieModeRunState.RunOnlyObjects.Count == 0, "failed scheduling rolls back run registry record");
        host.FailScheduling = false;

        explosions.Calls = 0;
        var source = Enemy();
        host.DealZombieModeExplosionAreaDamage(1, source, new Vector3(), 4, 30);
        Check(explosions.Calls == 0, "enemy death/area explosion also defers");
        host.Advance();
        Check(explosions.Calls == 1 && !explosions.LastCanHurtSelf && explosions.Last.fromCharacter == source,
            "enemy area explosion retains source and enemy-team safety");
        explosions.Fail = true;
        host.DealZombieModeExplosionAreaDamage(1, source, new Vector3(), 4, 30); host.Advance();
        Check(host.Fallbacks == 1 && host.zombieModeRunState.RunOnlyObjects.Count == 0, "failed official explosion retains original fallback");
        explosions.Fail = false;
        host.DealZombieModeExplosionAreaDamage(1, player, new Vector3(), 4, 30); host.Advance();
        Check(explosions.Last.isFromBuffOrEffect, "player aura and projectile trail retain effect attribution");
        explosions.Fail = true;
        host.DealZombieModeExplosionAreaDamage(1, player, new Vector3(), 4, 30); host.Advance();
        Check(host.Fallbacks == 1, "player-safe area skill must not fall back to hurting its owner");
        explosions.Fail = false;
        LevelManager.Instance = null;
        host.DealZombieModeExplosionAreaDamage(1, source, new Vector3(), 4, 30); host.Advance();
        Check(host.Fallbacks == 2, "missing LevelManager still uses original area fallback");
        LevelManager.Instance = new LevelManager(); explosions = LevelManager.Instance.ExplosionManager;
        explosions.Calls = 0;
        host.DoomPulse(3); Check(explosions.Calls == 0 && host.Pending.Count == 3, "doom pulse schedules three distinct blasts");
        host.Advance();
        Check(explosions.Calls == 3 && explosions.Last.damageValue == 50,
            "doom pulse count and damage remain unchanged");
        host.DoomPulse(3);
        int otherCleanups = 0;
        host.zombieModeRunState.RunOnlyObjects.Insert(1, new ZombieModeRunOnlyRecord { CleanupAction = () => otherCleanups++ });
        RunScopedRegistry.ForEachReverse(host.zombieModeRunState.RunOnlyObjects, record => record.Cleanup(true));
        Check(host.Pending.Count == 0, "run cleanup stops pending coroutines immediately");
        host.zombieModeRunState.RunOnlyObjects.Clear(); host.Advance();
        Check(otherCleanups == 1 && explosions.Calls == 3 && host.Pending.Count == 0,
            "real reverse cleanup cancels all blasts without skipping unrelated records");
        int points = 0; bool geometry = true;
        ZombieModeRuntimeModule.TriggerDoomPulse(player, 3, (point, radius, damage) =>
        { points++; geometry &= Math.Abs(point.sqrMagnitude - 4f) < .001f && radius == 2.75f && damage == 50f; });
        Check(points == 3 && geometry, "extracted pulse geometry retains three equally distant origins");
        CheckCoopZombieExplosions();
    }

    private static void CheckCoopZombieExplosions()
    {
        foreach (string hostState in new[] { "dead", "destroyed", "replaced" })
        {
            CharacterMainControl player = Reset(); ModBehaviour host = ModBehaviour.Instance;
            BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
            BossRushCoop.RunId = "room"; BossRushCoop.SceneToken = "scene";
            BossRushCoop.Guest = new CharacterMainControl();
            var explosions = LevelManager.Instance.ExplosionManager;
            host.DealZombieModeExplosionAreaDamage(1, Enemy(), new Vector3(), 4, 30);
            if (hostState == "dead") player.Health.IsDead = true;
            if (hostState == "destroyed") UnityEngine.Object.Destroy(player.gameObject);
            if (hostState == "replaced") CharacterMainControl.Main = new CharacterMainControl();
            host.Advance();
            Check(explosions.Calls == 1 && host.Pending.Count == 0 && host.zombieModeRunState.RunOnlyObjects.Count == 0,
                "host world blast survives local host " + hostState + " while guest continues");
        }
        foreach (string cancel in new[] { "disconnect", "room", "token", "role", "solo_join" })
        {
            Reset(); ModBehaviour host = ModBehaviour.Instance;
            BossRushCoop.IsConnected = BossRushCoop.IsHost = cancel != "solo_join";
            BossRushCoop.RunId = "room"; BossRushCoop.SceneToken = "scene";
            var explosions = LevelManager.Instance.ExplosionManager;
            host.DealZombieModeExplosionAreaDamage(1, Enemy(), new Vector3(), 4, 30);
            if (cancel == "disconnect") BossRushCoop.IsConnected = BossRushCoop.IsHost = false;
            if (cancel == "room") BossRushCoop.RunId = "new-room";
            if (cancel == "token") BossRushCoop.SceneToken = "new-scene";
            if (cancel == "role") BossRushCoop.IsHost = false;
            if (cancel == "solo_join") BossRushCoop.IsConnected = BossRushCoop.IsHost = true;
            host.Advance();
            Check(explosions.Calls == 0 && host.Pending.Count == 0 && host.zombieModeRunState.RunOnlyObjects.Count == 0,
                "world blast cancels and releases old lease after " + cancel);
        }
        foreach (bool isHost in new[] { false, true })
        {
            CharacterMainControl player = Reset(); ModBehaviour host = ModBehaviour.Instance;
            BossRushCoop.IsConnected = true; BossRushCoop.IsHost = isHost;
            BossRushCoop.RunId = "room"; BossRushCoop.SceneToken = "scene";
            var explosions = LevelManager.Instance.ExplosionManager;
            host.OptionExplosion(); player.Health.IsDead = true; host.Advance();
            Check(explosions.Calls == 0 && host.zombieModeRunState.RunOnlyObjects.Count == 0,
                "personal reward blast still cancels on local death for " + (isHost ? "host" : "guest"));
        }
        Reset(); ModBehaviour current = ModBehaviour.Instance;
        BossRushCoop.Guest = new CharacterMainControl();
        var manager = LevelManager.Instance.ExplosionManager;
        current.DealZombieModeExplosionAreaDamage(1, BossRushCoop.Guest, new Vector3(), 4, 30); current.Advance();
        Check(manager.Last.isFromBuffOrEffect, "remote player explosion retains player effect recursion marker");
        manager.Fail = true;
        current.DealZombieModeExplosionAreaDamage(1, BossRushCoop.Guest, new Vector3(), 4, 30); current.Advance();
        Check(current.Fallbacks == 0, "remote player explosion failure cannot hurt party through enemy fallback");
    }
}
