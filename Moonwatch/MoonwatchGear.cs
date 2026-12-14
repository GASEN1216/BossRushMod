using System;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal sealed class MoonwatchGear : IDisposable
    {
        private sealed class Adjustment
        {
            private Stat stat;
            private Modifier modifier;

            internal void Apply(Item character, string key, float amount, bool active)
            {
                if (!active) { Remove(); return; }
                if (modifier != null) return;
                stat = character.GetStat(key);
                if (stat == null) return;
                modifier = new Modifier(ModifierType.PercentageMultiply, amount, this);
                stat.AddModifier(modifier);
            }

            internal void Remove()
            {
                if (modifier != null && stat != null) stat.RemoveModifier(modifier);
                stat = null;
                modifier = null;
            }
        }

        private readonly Adjustment sight = new Adjustment(), step = new Adjustment(), run = new Adjustment();
        private CharacterMainControl main;
        private bool bell, goggles, ash, subscribed;
        private int chimes;
        private float checkNight, checkBell, nextSound;
        private MoonwatchSounds sounds;
        internal bool Armband { get; private set; }
        internal bool NoPrint { get { return ash && InVale; } }
        internal bool Buoyant { get; private set; }
        private static bool InVale { get { return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MoonwatchRaidScene.SceneName; } }

        internal void Listen()
        {
            if (subscribed) return;
            CharacterMainControl.OnMainCharacterSlotContentChangedEvent += SlotChanged;
            Health.OnDead += Died;
            subscribed = true;
        }

        private void Died(Health health, DamageInfo info)
        {
            if (health && health.IsMainCharacterHealth) Clear();
        }

        private void SlotChanged(CharacterMainControl who, Slot slot)
        {
            if (who && who == main) Refresh();
        }

        internal void Ready()
        {
            var who = CharacterMainControl.Main;
            if (who != main) Clear();
            main = who;
            Refresh();
        }

        private void Refresh()
        {
            if (!main || !main.CharacterItem || !main.Health || main.Health.IsDead) { Clear(); return; }
            bool hasBell = false;
            Armband = Buoyant = ash = goggles = false;
            foreach (Slot slot in main.CharacterItem.Slots)
            {
                if (slot == null || !slot.Content) continue;
                int id = slot.Content.TypeID;
                if (slot.Key.StartsWith("Totem", StringComparison.Ordinal))
                {
                    hasBell |= id == BossRushItemIds.MoonwatchArrivalBell;
                    Armband |= id == BossRushItemIds.MoonwatchDutyArmband;
                    ash |= id == BossRushItemIds.MoonwatchAshTreads;
                }
                else if (slot.Key == "Armor") Buoyant = id == BossRushItemIds.MoonwatchFloodLifeVest;
                else if (slot.Key == "FaceMask") goggles = id == BossRushItemIds.MoonwatchLunarGoggles;
            }
            step.Apply(main.CharacterItem, "WalkSoundRange", -.2f, ash && !InVale);
            run.Apply(main.CharacterItem, "RunSoundRange", -.2f, ash && !InVale);
            Sight();
            if (bell != hasBell)
            {
                bell = hasBell;
                chimes = 0;
                checkBell = Time.time + 12;
                if (!bell) { sounds?.Dispose(); sounds = null; }
            }
        }

        private void Sight()
        {
            checkNight = Time.time + 1;
            sight.Apply(main.CharacterItem, "ViewDistance", .2f, goggles && SkyIslandNight.IsNight(SkyIslandLighting.ClockHours()));
        }

        private readonly Collider[] hits = new Collider[192];
        private readonly HashSet<Health> counted = new HashSet<Health>();

        internal int CountNearby()
        {
            if (!main) return 0;
            var at = main.transform.position;
            int n = Physics.OverlapSphereNonAlloc(at, 25, hits, FenHuangHalberdRuntime.DamageReceiverLayerMask,
                QueryTriggerInteraction.Collide);
            try
            {
                for (int i = 0; i < n && counted.Count < 5; i++)
                {
                    var receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(hits[i]);
                    if (!receiver || receiver.useSimpleHealth || !receiver.health || receiver.health.IsDead ||
                        !Team.IsEnemy(main.Team, receiver.Team)) continue;
                    var actor = receiver.health.TryGetCharacter();
                    if (actor && (actor.transform.position - at).sqrMagnitude <= 625) counted.Add(receiver.health);
                }
                return counted.Count;
            }
            finally { Array.Clear(hits, 0, n); counted.Clear(); }
        }

        internal void Tick()
        {
            if (!bell && !goggles) return;
            if (!main || main != CharacterMainControl.Main || !main.Health || main.Health.IsDead) { Clear(); return; }
            if (Time.deltaTime <= 0) return;
            if (goggles && Time.time >= checkNight) Sight();
            if (!bell || !LevelManager.Instance || LevelManager.Instance.IsBaseLevel) return;
            if (Time.time >= checkBell)
            {
                checkBell = Time.time + 12;
                chimes = CountNearby();
                nextSound = Time.time;
            }
            if (chimes > 0 && Time.time >= nextSound)
            {
                chimes--;
                nextSound = Time.time + .28f;
                if (sounds == null) sounds = new MoonwatchSounds(main.transform);
                sounds.Play("arrival_bell", main.transform);
            }
        }

        internal void Clear()
        {
            step.Remove();
            run.Remove();
            sight.Remove();
            bell = ash = Armband = Buoyant = goggles = false;
            chimes = 0;
            main = null;
            sounds?.Dispose();
            sounds = null;
        }

        public void Dispose()
        {
            if (subscribed)
            {
                Health.OnDead -= Died;
                CharacterMainControl.OnMainCharacterSlotContentChangedEvent -= SlotChanged;
                subscribed = false;
            }
            Clear();
        }
    }
}
