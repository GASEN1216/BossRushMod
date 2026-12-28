// ============================================================================
// StormArmsController.cs - 岚使三把武器与望月：谁拿在手里、这一发该放什么
// ============================================================================
// 常驻一个物体；四把都没拿、也没有正在演的东西时，每帧看一眼就返回（AGENTS §4.12）。
// 枪接官方「主角开了一枪」的事件，帆刃接官方挥砍起手（StormArmsAttackPatch）；官方那一下照旧，这里只加各自那一招。
// 借来的模型拿到手里才借，放下、最后一段特效也收了才还。
// ============================================================================

using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsController : MonoBehaviour
    {
        private static StormArmsController instance;
        internal static StormArmsController Instance { get { return instance; } }

        private static AccessTools.FieldRef<ItemAgent_Gun, Projectile> flown;
        private readonly List<StormArmsChain> chains = new List<StormArmsChain>(4);
        private readonly List<StormArmsEye> eyes = new List<StormArmsEye>(2);
        private StormArmsSail sail;
        private StormArmsRail rail;
        private StormArmsParts anchor, train;
        private bool listening, warned;
        private int held, fired, was = -1, magazine;
        private float nextRecipe, lent;

        /// <summary>给实测和 F3 读的：各演过几回。</summary>
        internal int Chains, Rails, Runs, Eyes, Swings;
        internal int BulletsBlown { get { return sail != null ? sail.Blown : 0; } }

        internal static void EnsureCreated()
        {
            if (instance != null) return;
            var go = new GameObject("BossRush_StormArms");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<StormArmsController>();
        }

        internal static void DestroyInstance()
        {
            StormArmsController it = instance;
            instance = null;
            if (it == null) return;
            it.Listen(false);
            it.Quiet();
            StormBellFormula.Remove();
            CraftingRecipeRegistry.Remove(StormKiteFormula.Id);
            Destroy(it.gameObject);
        }

        private void Awake()
        {
            sail = new StormArmsSail(this);
            Listen(true);
        }

        private void OnDestroy()
        {
            Listen(false);
            Quiet();
            if (instance == this) instance = null;
        }

        private void Listen(bool on)
        {
            if (listening == on) return;
            listening = on;
            if (on) ItemAgent_Gun.OnMainCharacterShootEvent += OnShot;
            else ItemAgent_Gun.OnMainCharacterShootEvent -= OnShot;
        }

        internal void OnSceneChanged() { Quiet(); }

        /// <summary>切图、卸载：演到一半的都不管了（台子自己会跟着场景收掉），借的还回去。</summary>
        private void Quiet()
        {
            foreach (var chain in chains) chain.StopFollowing();
            foreach (var eye in eyes) eye.StopFollowing();
            chains.Clear();
            eyes.Clear();
            rail = null;
            if (sail != null) sail.Drop();
            held = 0;
            was = -1;
            fired = 0;
            Return();
        }

        private void Return()
        {
            if (anchor != null) { anchor.Dispose(); anchor = null; }
            if (train != null) { train.Dispose(); train = null; }
        }

        // ---------------- 每帧 ----------------

        private void Update()
        {
            if (Time.unscaledTime >= nextRecipe)
            {
                nextRecipe = Time.unscaledTime + 2f;
                StormBellFormula.EnsureInjected();
                if (!CraftingRecipeRegistry.IsInjected(StormKiteFormula.Id)) CraftingRecipeRegistry.EnsureInjected(StormKiteFormula.Id);
            }
            int now = NewWeaponEquipState.HeldWeaponTypeId;
            if (now != held) Switch(now);
            bool playing = chains.Count > 0 || eyes.Count > 0 || rail != null || sail.Busy;
            if (!playing)
            {
                if ((anchor != null || train != null) && !Mine(held) && Time.time > lent) Return();
                return;
            }
            lent = Time.time + 3f;   // 台子淡出那一会儿还看得见借来的网格
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || player.Health == null || player.Health.IsDead) { Quiet(); return; }
            float dt = Time.deltaTime;
            for (int i = chains.Count - 1; i >= 0; i--) if (chains[i].Done) chains.RemoveAt(i);
            for (int i = eyes.Count - 1; i >= 0; i--)
            {
                eyes[i].Follow(dt);
                if (eyes[i].Done) eyes.RemoveAt(i);
            }
            if (rail != null && !rail.Open) rail = null;
            if (sail.Busy) sail.Frame(player, dt);
        }

        private static bool Mine(int typeId)
        {
            return typeId == BossRushItemIds.AnchorChainCannon || typeId == BossRushItemIds.SpikeRepeater;
        }

        private void Switch(int typeId)
        {
            held = typeId;
            sail.Drop();
            if (typeId == BossRushItemIds.AnchorChainCannon) Borrow(ref anchor, StormEnvoyKind.Anchor, "hull", "chain", "hook");
            else if (typeId == BossRushItemIds.SpikeRepeater) Borrow(ref train, StormEnvoyKind.Derail, "engine", "engine");
        }

        private void Borrow(ref StormArmsParts parts, StormEnvoyKind kind, string skin, params string[] files)
        {
            if (parts != null) return;
            try { parts = new StormArmsParts(kind, skin, files); }
            catch (Exception e) { Warn("模型借不出来: " + e.Message); }
        }

        private void Warn(string what)
        {
            if (warned) return;
            warned = true;
            Debug.LogError("[StormArms] " + what);
        }

        // ---------------- 开枪 ----------------

        private void OnShot(ItemAgent_Gun gun)
        {
            if (gun == null || gun.Item == null) return;
            int id = gun.Item.TypeID;
            if (id != BossRushItemIds.AnchorChainCannon && id != BossRushItemIds.SpikeRepeater && id != BossRushItemIds.Moonwatcher) return;
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player == null) return;
                if (held != id) Switch(id);
                Projectile bullet = Flown(gun);
                if (id == BossRushItemIds.AnchorChainCannon) Chain(player, gun, bullet);
                else if (id == BossRushItemIds.SpikeRepeater) Spike(player, gun);
                else Moon(player, gun, bullet);
            }
            catch (Exception e) { Warn("出手时出错: " + e.Message); }
        }

        /// <summary>刚打出去的那颗。</summary>
        private static Projectile Flown(ItemAgent_Gun gun)
        {
            if (flown == null) flown = AccessTools.FieldRefAccess<ItemAgent_Gun, Projectile>("projInst");
            return flown(gun);
        }

        private void Chain(CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet)
        {
            if (anchor == null || bullet == null) return;
            chains.Add(new StormArmsChain(this, player, gun, bullet, anchor));
            Chains++;
        }

        private void Spike(CharacterMainControl player, ItemAgent_Gun gun)
        {
            if (train == null) return;
            if (rail != null && rail.Open)
            {
                rail.Run(StormArmsShot.Of(gun));
                rail = null;
                lent = Time.time + 4f;
                Runs++;
                return;
            }
            rail = StormArmsRail.Lay(this, player, player.CurrentAimDirection, train);   // 轨道照准星铺，不跟着箭的散布歪
            if (rail != null) Rails++;
        }

        private void Moon(CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet)
        {
            int left = gun.BulletCount, me = gun.Item.GetInstanceID();
            if (me != magazine) { magazine = me; was = -1; }
            fired = StormArmsRules.Fired(fired, was, left);
            was = left;
            if (left > 0 || bullet == null) return;
            was = -1;
            eyes.Add(new StormArmsEye(this, player, gun, bullet, fired));
            Eyes++;
        }

        // ---------------- 挥砍 ----------------

        internal static void Swing(CharacterMainControl player, ItemAgent_MeleeWeapon blade)
        {
            StormArmsController it = instance;
            if (it == null) return;
            it.Swings++;
            it.sail.Swing(player, blade);
        }

        internal static void ResetStaticCaches() { StormArmsCombat.ResetStaticCaches(); }
    }

    /// <summary>官方挥砍起手：主角拿着帆刃时，风跟着这一刀走。伤害、动作、冷却都还是官方的。</summary>
    [BossRushAlwaysOn("帆刃的行为跟着物品走")]
    [HarmonyPatch(typeof(CA_Attack), "OnStart")]
    public static class StormArmsAttackPatch
    {
        [HarmonyPostfix]
        public static void Postfix(CA_Attack __instance, bool __result)
        {
            if (!__result) return;
            try
            {
                CharacterMainControl player = __instance.characterController;
                if (player == null || player != CharacterMainControl.Main) return;
                ItemAgent_MeleeWeapon blade = player.GetMeleeWeapon();
                if (blade == null || blade.Item == null || blade.Item.TypeID != BossRushItemIds.Sailblade) return;
                StormArmsController.Swing(player, blade);
            }
            catch (Exception e) { ModBehaviour.DevLog("[StormArms] [WARNING] 帆刃: " + e.Message); }
        }
    }
}
