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
        internal sealed class Adjustment
        {
            private Stat stat;
            private Modifier modifier;

            internal void Apply(Item character, string key, float amount, bool active)
            {
                if (!active) { Remove(); return; }
                if (modifier != null) { modifier.Value = amount; return; }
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
            if (who != main)
            {
                Clear();
                main = who;
                if (main) abilities.Listen(main);
            }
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

        private void Consider(CharacterMainControl who, Vector3 at, float radius, List<CharacterMainControl> result)
        {
            if (!who || who == main || !who.gameObject.activeInHierarchy || !who.Health || who.Health.IsDead ||
                !Team.IsEnemy(main.Team, who.Team) || (who.transform.position - at).sqrMagnitude > radius * radius ||
                !counted.Add(who.Health)) return;
            result?.Add(who);
        }

        // 百兽志的出击清点同时覆盖官方与 Mod 驻军。没有这份清点的模式才做有界物理查询。
        internal int Nearby(Vector3 at, float radius, List<CharacterMainControl> result)
        {
            result?.Clear();
            if (!main) return 0;
            int n = 0;
            try
            {
                var raid = BestiaryRuntimeModule.Current?.Raid;
                if (raid != null && raid.Level == LevelManager.Instance)
                {
                    var ecology = raid.Ecology;
                    for (int i = 0; ecology != null && i < ecology.MemberCount; i++)
                    {
                        var creature = ecology.MemberAt(i);
                        if (creature != null && !creature.Down && creature.Alive)
                            Consider(creature.Character, at, radius, result);
                    }
                    var people = raid.OfficialCharacters;
                    for (int i = 0; people != null && i < people.Count; i++)
                        Consider(people[i], at, radius, result);
                }
                else
                {
                    n = Physics.OverlapSphereNonAlloc(at, radius, hits, FenHuangHalberdRuntime.DamageReceiverLayerMask,
                        QueryTriggerInteraction.Collide);
                    for (int i = 0; i < n; i++)
                    {
                        var receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(hits[i]);
                        if (receiver && !receiver.useSimpleHealth && receiver.health)
                            Consider(receiver.health.TryGetCharacter(), at, radius, result);
                    }
                }
                return counted.Count;
            }
            finally { Array.Clear(hits, 0, n); counted.Clear(); }
        }

        internal int CountNearby()
        {
            return main ? Math.Min(5, Nearby(main.transform.position, 25, null)) : 0;
        }

        private readonly MoonwatchAbilities abilities = new MoonwatchAbilities();
        internal void Soak(CharacterMainControl who) { abilities.Soak(who); }

        internal readonly MoonwatchTools Tools = new MoonwatchTools();

        internal void Tick()
        {
            if (!bell && !goggles && !Tools.Busy && !abilities.Active) return;
            if (!main || main != CharacterMainControl.Main || !main.Health || main.Health.IsDead) { Clear(); return; }
            if (Time.deltaTime <= 0) return;
            if (Tools.Busy) Tools.Tick(this);
            if (abilities.Active) abilities.Tick(this);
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
                bool many = chimes >= 5;
                chimes = many ? 0 : chimes - 1;
                nextSound = Time.time + .28f;
                if (sounds == null) sounds = new MoonwatchSounds(main.transform);
                sounds.Play(many ? "arrival_peal" : "arrival_bell", main.transform);
            }
        }

        internal void Clear()
        {
            abilities.Dispose();
            Tools.Clear();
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
