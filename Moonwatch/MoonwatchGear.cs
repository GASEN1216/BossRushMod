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
        private readonly HashSet<CharacterMainControl> apart = new HashSet<CharacterMainControl>();

        private void Consider(CharacterMainControl who, Vector3 at, float radius, List<CharacterMainControl> result, Vector3? body = null)
        {
            if (!who || who == main || !who.gameObject.activeInHierarchy || !who.Health || who.Health.IsDead ||
                !Team.IsEnemy(main.Team, who.Team) || ((body ?? who.transform.position) - at).sqrMagnitude > radius * radius ||
                !counted.Add(who.Health)) return;
            result?.Add(who);
        }

        // 百兽志的出击清点同时覆盖官方与 Mod 驻军。没有这份清点的模式才做有界物理查询。
        // 岚君、岚使、险境的追猎者和侍从、仓库区的断风游猎、玩家亡魂都不进清点：主角手上的家伙（direct：水枪、闸刀、喇叭、捕兽夹）
        // 和只数人头的到站铃，看完清点再补这次查询，按生命去重，一个人只算一回。192 格装不下时漏的也只会是没进清点的。
        // 落箱、涨水和掉月亮照旧只认清点：后两样按生命上限扣真伤，压不进岚君的最快击杀时长。
        internal int Nearby(Vector3 at, float radius, List<CharacterMainControl> result, bool direct = false)
        {
            result?.Clear();
            apart.Clear();
            if (!main) return 0;
            int n = 0;
            try
            {
                var raid = BestiaryRuntimeModule.Current?.Raid;
                bool listed = raid != null && raid.Level == LevelManager.Instance;
                if (listed)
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
                if (!listed || direct)
                {
                    n = Physics.OverlapSphereNonAlloc(at, radius, hits, FenHuangHalberdRuntime.DamageReceiverLayerMask,
                        QueryTriggerInteraction.Collide);
                    for (int i = 0; i < n; i++)
                    {
                        var receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(hits[i]);
                        if (!receiver || receiver.useSimpleHealth || !receiver.health) continue;
                        var who = receiver.health.TryGetCharacter();
                        if (!who) continue;
                        bool big = !receiver.transform.IsChildOf(who.transform);
                        if (big) apart.Add(who);
                        Consider(who, at, radius, result, big ? hits[i].ClosestPoint(at) : who.transform.position);
                    }
                }
                return counted.Count;
            }
            finally { Array.Clear(hits, 0, n); counted.Clear(); }
        }

        // 岚君和岚使挨打的是另外摆着的一串球，角色那一点悬在头底下，按它量打不着身子。刚才那次查询里碰到的这种大家伙记在 apart 里。
        internal bool Apart(CharacterMainControl who) { return apart.Contains(who); }

        // 从 from 到 to、粗 thick 的一段碰着它哪颗球，就打在哪儿。钻进云里、登场和必杀时那些球关着，碰不着。
        internal bool Touches(CharacterMainControl who, Vector3 from, Vector3 to, float thick, out Vector3 spot)
        {
            spot = from;
            float best = float.MaxValue;
            int n = Physics.OverlapCapsuleNonAlloc(from, to, thick, hits, FenHuangHalberdRuntime.DamageReceiverLayerMask,
                QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var receiver = FenHuangHalberdRuntime.TryGetDamageReceiver(hits[i]);
                if (!receiver || receiver.useSimpleHealth || receiver.health != who.Health) continue;
                Vector3 near = hits[i].ClosestPoint(from);
                float far = (near - from).sqrMagnitude;
                if (far >= best) continue;
                best = far;
                spot = near;
            }
            Array.Clear(hits, 0, n);
            return best < float.MaxValue;
        }

        internal int CountNearby()
        {
            return main ? Math.Min(5, Nearby(main.transform.position, 25, null, true)) : 0;
        }

        private readonly MoonwatchAbilities abilities = new MoonwatchAbilities();
        internal bool Soaked(CharacterMainControl who) { return abilities.Soaked(who); }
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
            apart.Clear();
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
