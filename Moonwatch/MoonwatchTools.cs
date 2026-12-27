using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    // 场景内的捕兽夹与讲解喇叭共用一个主角 owner。伤害、使用和移动修饰都只在主线程执行。
    internal sealed class MoonwatchTools
    {
        private sealed class Trap
        {
            internal GameObject Root, Open, Shut;
            internal float RemoveAt;
            internal bool Wild;
        }

        private sealed class Held
        {
            internal CharacterMainControl Who;
            internal float Until, StunnedUntil;
            internal BossAIController Pause;
            internal readonly List<BossRushStatModifierRecord> Records = new List<BossRushStatModifierRecord>(2);
        }

        private readonly List<CharacterMainControl> targets = new List<CharacterMainControl>();
        private readonly List<Trap> traps = new List<Trap>();
        private readonly List<Held> held = new List<Held>();
        private float hornReady, nextScan;
        private MoonwatchSounds sounds;
        private MoonwatchShow effects;
        private float releaseAt;

        private void Burst(string key, Transform at)
        {
            if (effects == null) effects = new MoonwatchShow(CharacterMainControl.Main.transform);
            var fx = effects.Cue(key, 0, at.position, 2);
            if (fx) fx.transform.rotation = at.rotation;
            releaseAt = Time.time + 2.2f;
        }

        internal bool Busy { get { return traps.Count > 0 || held.Count > 0 || effects != null; } }

        internal bool CanUse(int id)
        {
            return id == BossRushItemIds.MoonwatchBearTrap ||
                id == BossRushItemIds.MoonwatchGuideBullhorn && Time.time >= hornReady;
        }

        private void Play(string sound, Transform at)
        {
            if (sounds == null) sounds = new MoonwatchSounds(CharacterMainControl.Main.transform);
            sounds.Play(sound, at);
        }

        internal void Shout(MoonwatchGear gear, CharacterMainControl who)
        {
            if (Time.time < hornReady) return;
            hornReady = Time.time + 60;
            Play("guide_horn", who.transform);
            Burst("items_megaphone", who.transform);
            var prop = MoonwatchModels.Copy("mw_guide_bullhorn", who.RightHandSocket, who);
            if (prop) UnityEngine.Object.Destroy(prop, .8f);
            gear.Nearby(who.transform.position, 5, targets, true);
            foreach (var victim in targets)
                if (!BestiaryWeaponTraits.ImmuneToPlayerDisplacement(victim)) Hold(victim, 1, true);     // Boss 震不住（owner 2026-12-25 选）
            targets.Clear();
        }

        internal bool Place(CharacterMainControl player)
        {
            var origin = player.transform.position;
            var at = origin + player.transform.forward * .95f;
            RaycastHit hit;
            if (!Physics.Raycast(at + Vector3.up * .6f, Vector3.down, out hit, 1.15f,
                GameplayDataSettings.Layers.groundLayerMask.value, QueryTriggerInteraction.Ignore) || hit.normal.y < .8f ||
                Physics.Linecast(origin + Vector3.up * .4f, at + Vector3.up * .4f,
                    GameplayDataSettings.Layers.wallLayerMask.value, QueryTriggerInteraction.Ignore)) return false;
            return Deploy(hit.point, player.transform.eulerAngles.y, false);
        }

        internal bool Deploy(Vector3 at, float yaw, bool wild)
        {
            if (Physics.CheckBox(at + Vector3.up * .24f, new Vector3(.31f, .21f, .31f), Quaternion.Euler(0, yaw, 0),
                GameplayDataSettings.Layers.wallLayerMask.value, QueryTriggerInteraction.Ignore)) return false;
            foreach (var existing in traps)
                if (existing.Root && (at - existing.Root.transform.position).sqrMagnitude < .49f) return false;
            var trap = new Trap { Root = new GameObject("MoonwatchTrap"), Wild = wild };
            trap.Root.transform.SetPositionAndRotation(at, Quaternion.Euler(0, yaw, 0));
            bool keep = false;
            try
            {
                trap.Open = Jaw(trap.Root.transform, "mw_bear_trap_open");
                trap.Shut = Jaw(trap.Root.transform, "mw_bear_trap_closed");
                if (!trap.Open || !trap.Shut) return false;
                trap.Shut.SetActive(false);
                ModEntityFogVisibility.Attach(trap.Root, trap.Root.transform);
                traps.Add(trap);
                return keep = true;
            }
            finally { if (!keep) UnityEngine.Object.Destroy(trap.Root); }
        }

        private static GameObject Jaw(Transform parent, string key)
        {
            var part = MoonwatchModels.Copy(key, parent);
            if (!part) return null;
            var filter = part.GetComponentInChildren<MeshFilter>(true);
            if (!filter || !filter.sharedMesh) return null;
            // 识别踩中只用距离。可见的钢夹两态都用各自静态的真实网格挡碰撞。
            var shape = filter.gameObject.AddComponent<MeshCollider>();
            shape.sharedMesh = filter.sharedMesh;
            filter.gameObject.layer = MoonwatchWorld.WallLayer;
            return part;
        }

        internal void Hold(CharacterMainControl who, float seconds, bool stun)
        {
            if (!who || !who.Health || who.Health.IsDead) return;
            // 联机客机：敌人的走动归房主，本地定不住，交给房主定（独立联机版）
            if (CoopEnemyStatus.Hold(who, seconds, stun)) return;
            Held slot = null;
            foreach (var h in held) if (h.Who == who) { slot = h; break; }
            if (slot == null)
            {
                slot = new Held { Who = who };
                held.Add(slot);
                RuntimeStatModifierTracker.TryAdd(who, "WalkSpeed", -1, slot, slot.Records, "Moonwatch", ModifierType.PercentageMultiply);
                RuntimeStatModifierTracker.TryAdd(who, "RunSpeed", -1, slot, slot.Records, "Moonwatch", ModifierType.PercentageMultiply);
            }
            slot.Until = Mathf.Max(slot.Until, Time.time + seconds);
            if (!stun) return;
            slot.StunnedUntil = Mathf.Max(slot.StunnedUntil, Time.time + seconds);
            if (slot.Pause == null && who.aiCharacterController && who.aiCharacterController.enabled)
            {
                slot.Pause = new BossAIController(who, "Moonwatch");
                slot.Pause.Pause();
            }
            var ecology = BestiaryRuntimeModule.Current?.Raid?.Ecology;
            for (int i = 0; ecology != null && i < ecology.MemberCount; i++)
            {
                var member = ecology.MemberAt(i);
                if (member != null && member.Character == who) { member.Body?.Stagger(seconds); break; }
            }
        }

        private void Expire(bool clear)
        {
            for (int i = held.Count - 1; i >= 0; i--)
            {
                Held h = held[i];
                bool alive = h.Who && h.Who.Health && !h.Who.Health.IsDead;
                if (h.Pause != null && (clear || Time.time >= h.StunnedUntil || !alive))
                {
                    // 活着就松开（和头目自己的出招停手按角色计数，最后一个松手才真放开）；倒下的只收尾、退订。
                    if (alive) h.Pause.Resume();
                    else h.Pause.Cleanup();
                    h.Pause = null;
                }
                if (!clear && alive && Time.time < h.Until) continue;
                RuntimeStatModifierTracker.RemoveAll(h.Records, "Moonwatch");
                held.RemoveAt(i);
            }
        }

        internal void Tick(MoonwatchGear gear)
        {
            if (effects != null && Time.time >= releaseAt) { effects.Dispose(); effects = null; }
            if (held.Count != 0) Expire(false);
            if (traps.Count == 0 || Time.time < nextScan) return;
            nextScan = Time.time + .08f;
            var main = CharacterMainControl.Main;
            for (int i = traps.Count - 1; i >= 0; i--)
            {
                var trap = traps[i];
                if (!trap.Root) { traps.RemoveAt(i); continue; }
                if (trap.RemoveAt > 0)
                {
                    if (Time.time < trap.RemoveAt) continue;
                    UnityEngine.Object.Destroy(trap.Root);
                    traps.RemoveAt(i);
                    continue;
                }
                Vector3 at = trap.Root.transform.position;
                CharacterMainControl who;
                if (trap.Wild)
                {
                    if ((main.transform.position - at).sqrMagnitude > .49f) continue;
                    who = main;
                }
                else
                {
                    // Boss 踩上不触发，夹子留着（owner 2026-12-25 选）；岚君从上头扫过、蚀日花冠的花心悬着，也不算踩。
                    gear.Nearby(at, .7f, targets, true);
                    who = null;
                    foreach (var near in targets)
                        if (!gear.Apart(near) && !BestiaryWeaponTraits.ImmuneToPlayerDisplacement(near)) { who = near; break; }
                    targets.Clear();
                    if (!who) continue;
                }
                trap.RemoveAt = Time.time + 2;
                trap.Open.SetActive(false);
                trap.Shut.SetActive(true);
                Hold(who, 2, false);
                Play("trap_snap", trap.Root.transform);
                Burst("items_beartrap", trap.Root.transform);
                if (trap.Wild && !who.Health.Invincible)
                    who.Health.Hurt(new DamageInfo(null) { damageType = DamageTypes.realDamage, damageValue = 5, damagePoint = at });
            }
        }

        internal void Clear()
        {
            effects?.Dispose();
            effects = null;
            Expire(true);
            foreach (var trap in traps) if (trap.Root) UnityEngine.Object.Destroy(trap.Root);
            traps.Clear();
            targets.Clear();
            nextScan = hornReady = 0;
            sounds?.Dispose();
            sounds = null;
        }
    }
}
