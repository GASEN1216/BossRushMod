using System;
using System.Collections.Generic;
using System.Globalization;
using HarmonyLib;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>原生联机仍负责伤害；补齐远客转发时丢失的攻击来源和房主结算的余晖。</summary>
    [BossRushAlwaysOn("武器命中与护盾伤害来源跟随已获得的装备")]
    internal sealed class ResidualSunShieldCoop : BossRushRuntimeModuleBase
    {
        private sealed class World { }
        [Serializable] private sealed class Hit
        {
            public long Id;
            public string Run, Token, Asset;
            public Vector3 Source, Point;
            public float Damage, MaxFactor;
            public int Weapon;
        }
        [Serializable] private sealed class ChargeUsed { public string Token; public long HitId; }
        private sealed class TimedHit { internal Hit Hit; internal float Until; }
        private sealed class RemoteGuard
        {
            internal string Asset, Epoch;
            internal CharacterMainControl Character;
            internal Vector3 Facing;
            internal long LastGuard, ChargeHit;
            internal float GuardUntil, NextGuard, Charge, ChargeUntil;
            internal readonly Dictionary<long, TimedHit> Hits = new Dictionary<long, TimedHit>();
        }

        private static ResidualSunShieldCoop current;
        private readonly Dictionary<string, RemoteGuard> guards = new Dictionary<string, RemoteGuard>(StringComparer.Ordinal);
        private readonly List<TimedHit> forwarded = new List<TimedHit>();
        private CoopGameplayChannel<World> commands;
        private CoopPersonalDelivery<ChargeUsed> spent;
        private IDisposable hits;
        private string run, token;
        private long nextHit, nextGuard, localChargeHit;

        public override string ModuleName { get { return "ResidualSunShieldCoop"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            current = this;
            commands = new CoopGameplayChannel<World>("residual-sun-shield", null, null, Execute);
            hits = BossRushCoop.Register("residual-sun-shield.hit", ReceiveHit);
            spent = new CoopPersonalDelivery<ChargeUsed>("residual-sun-shield", ApplyChargeUsed);
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            Refresh();
            if (!BossRushCoop.IsConnected) return;
            commands.Tick(unscaledDeltaTime);
            spent.Tick(unscaledDeltaTime);
        }

        private void Refresh()
        {
            string nextToken = BossRushCoop.HasBoundScene ? BossRushCoop.SceneToken : null;
            if (run == BossRushCoop.RunId && token == nextToken) return;
            run = BossRushCoop.RunId;
            token = nextToken;
            guards.Clear();
            forwarded.Clear();
            localChargeHit = 0;
        }

        internal static void ReportGuard(Vector3 facing)
        {
            if (current == null || !BossRushCoop.IsClient || !BossRushCoop.SessionReady || !BossRushCoop.HasBoundScene) return;
            current.Refresh();
            string value = string.Format(CultureInfo.InvariantCulture, "{0}:{1:R}:{2:R}", ++current.nextGuard, facing.x, facing.z);
            current.commands.Request("guard", 0, value);
        }

        internal static void ReportBlock(long hit, float absorbed)
        {
            if (current == null || !BossRushCoop.IsClient || !BossRushCoop.HasBoundScene || hit <= 0 || !(absorbed > 0f)) return;
            current.localChargeHit = hit;
            string value = string.Format(CultureInfo.InvariantCulture, "{0}:{1:R}", hit, absorbed);
            current.commands.Request("block", 0, value);
        }

        private void Execute(CoopGameplayCommand command)
        {
            Refresh();
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(command.PlayerId);
            if (player == null || player.IsLocal || !player.IsAlive || !IsEquipped(player.Character)
                || command.Text == null || command.Text.Length > 100) return;
            string[] values = command.Text.Split(':');
            long id;
            if (values.Length < 2 || !long.TryParse(values[0], NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0) return;
            RemoteGuard guard;
            if (!guards.TryGetValue(player.Id, out guard) || !IsCurrent(player, guard))
                guards[player.Id] = guard = new RemoteGuard { Asset = player.AssetId, Epoch = player.ReadyEpoch, Character = player.Character };
            if (command.Action == "guard" && values.Length == 3)
            {
                float x, z;
                if (id <= guard.LastGuard || Time.time < guard.NextGuard || !ParseFloat(values[1], out x) || !ParseFloat(values[2], out z)) return;
                Vector3 facing = new Vector3(x, 0f, z);
                if (facing.sqrMagnitude < 0.9f || facing.sqrMagnitude > 1.1f) return;
                guard.Facing = facing;
                guard.LastGuard = id;
                guard.GuardUntil = Time.time + ResidualSunShieldConfig.GuardSeconds;
                guard.NextGuard = Time.time + ResidualSunShieldConfig.CooldownSeconds;
                guard.Hits.Clear();
                return;
            }
            float absorbed;
            TimedHit hit;
            if (command.Action != "block" || values.Length != 2 || !ParseFloat(values[1], out absorbed)
                || !(absorbed > 0f) || absorbed > ResidualSunShieldConfig.MaximumAbsorption
                || !guard.Hits.TryGetValue(id, out hit) || Time.unscaledTime > hit.Until
                || absorbed > Mathf.Max(1f, hit.Hit.Damage * hit.Hit.MaxFactor) * ResidualSunShieldConfig.AbsorptionRatio + 0.01f) return;
            guard.Hits.Clear();
            guard.GuardUntil = 0f;
            guard.Charge = absorbed;
            guard.ChargeHit = id;
            guard.ChargeUntil = Time.time + ResidualSunShieldConfig.ChargeSeconds;
        }

        internal static void CaptureHit(DamageReceiver receiver, DamageInfo damage)
        {
            if (current == null || !BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || receiver == null || receiver.health == null
                || damage.fromCharacter == null || damage.isFromBuffOrEffect || damage.isExplosion || !(damage.damageValue > 0f)) return;
            CharacterMainControl target = receiver.health.TryGetCharacter();
            if (target == null || target == CharacterMainControl.Main || !Team.IsEnemy(target.Team, damage.fromCharacter.Team)) return;
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(BossRushCoop.GetPlayerId(target));
            if (player == null || !player.IsAlive || !IsEquipped(target)) return;
            current.Refresh();
            RemoteGuard guard;
            if (!current.guards.TryGetValue(player.Id, out guard) || !IsCurrent(player, guard) || Time.time >= guard.GuardUntil) return;
            Vector3 source = damage.fromCharacter.transform.position;
            Vector3 delta = source - target.transform.position;
            if (!ResidualSunShieldRules.IsFrontal(guard.Facing.x, guard.Facing.z, delta.x, delta.z) || guard.Hits.Count >= 24) return;
            var hit = new Hit { Id = ++current.nextHit, Run = BossRushCoop.RunId, Token = BossRushCoop.SceneToken, Asset = player.AssetId,
                Source = source, Point = damage.damagePoint, Damage = damage.damageValue, Weapon = damage.fromWeaponItemID,
                MaxFactor = Mathf.Max(1f, damage.critDamageFactor) * (damage.ignoreDifficulty ? 1f : Mathf.Max(1f, LevelManager.Rule.DamageFactor_ToPlayer)) };
            if (BossRushCoop.SendToPlayer(player.Id, "residual-sun-shield.hit", hit))
                guard.Hits.Add(hit.Id, new TimedHit { Hit = hit, Until = Time.unscaledTime + 1.5f });
        }

        private void ReceiveHit(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsClient || !message.IsFromHost || !BossRushCoop.HasBoundScene) return;
            Refresh();
            Hit value = message.Read<Hit>();
            if (value == null || value.Run != run || value.Token != token || value.Asset != BossRushCoop.LocalAssetId || value.Id <= 0) return;
            forwarded.RemoveAll(hit => hit.Until < Time.unscaledTime || hit.Hit.Asset != value.Asset);
            if (forwarded.Count < 24) forwarded.Add(new TimedHit { Hit = value, Until = Time.unscaledTime + 0.4f });
        }

        internal static bool TryGetForwardedSource(DamageInfo info, out Vector3 source, out long hitId)
        {
            source = Vector3.zero;
            hitId = 0;
            if (current == null || !BossRushCoop.IsClient || !BossRushCoop.HasBoundScene) return false;
            current.Refresh();
            for (int i = 0; i < current.forwarded.Count; i++)
            {
                TimedHit entry = current.forwarded[i];
                Hit hit = entry.Hit;
                if (entry.Until < Time.unscaledTime || hit.Asset != BossRushCoop.LocalAssetId
                    || hit.Weapon != info.fromWeaponItemID || (hit.Point - info.damagePoint).sqrMagnitude > 0.0001f) continue;
                current.forwarded.RemoveAt(i);
                source = hit.Source;
                hitId = hit.Id;
                return true;
            }
            return false;
        }

        internal static void ApplyRemoteCharge(Health health, ref DamageInfo info)
        {
            if (current == null || !BossRushCoop.HasBoundScene || info.fromCharacter == null || info.fromCharacter == CharacterMainControl.Main) return;
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(BossRushCoop.GetPlayerId(info.fromCharacter));
            RemoteGuard guard;
            if (player == null || !player.IsAlive || !current.guards.TryGetValue(player.Id, out guard) || !IsCurrent(player, guard)
                || !IsEquipped(player.Character) || guard.Charge <= 0f || Time.time >= guard.ChargeUntil) return;
            CharacterMainControl target = health.TryGetCharacter();
            if (target == null || PetNestCompanionAgent.IsCompanionHealth(health) || !Team.IsEnemy(player.Character.Team, target.Team)) return;
            if (!ResidualSunShieldRules.IsFinite(info.finalDamage + guard.Charge)) return;
            info.finalDamage += guard.Charge;
            guard.Charge = 0f;
            current.spent.Deliver(player.Id, "charge:" + guard.ChargeHit,
                new ChargeUsed { Token = BossRushCoop.SceneToken, HitId = guard.ChargeHit }, guard.Asset);
            ResidualSunShieldFx.PlayRiposte(health.transform.position + Vector3.up * 0.8f);
        }

        private static bool ApplyChargeUsed(ChargeUsed state)
        {
            if (state != null && current != null && state.Token == BossRushCoop.SceneToken && state.HitId == current.localChargeHit)
            {
                current.localChargeHit = 0;
                ResidualSunShieldRuntime.CancelCoopCharge();
            }
            return true;
        }

        private static bool IsCurrent(BossRushCoopPlayer player, RemoteGuard guard)
        { return player.Character == guard.Character && player.AssetId == guard.Asset && player.ReadyEpoch == guard.Epoch; }

        private static bool ParseFloat(string text, out float value)
        { return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && ResidualSunShieldRules.IsFinite(value); }

        private static bool IsEquipped(CharacterMainControl player)
        {
            if (player == null || player.CharacterItem == null || player.CharacterItem.Slots == null
                || LevelManager.Instance == null || LevelManager.Instance.IsBaseLevel || SceneLoader.IsSceneLoading) return false;
            foreach (Slot slot in player.CharacterItem.Slots)
                if (slot != null && slot.Content != null && slot.Content.TypeID == BossRushItemIds.ResidualSunShield
                    && slot.Key != null && slot.Key.StartsWith("Totem", StringComparison.Ordinal)) return true;
            return false;
        }

        public override void OnDestroy()
        {
            if (commands != null) commands.Dispose();
            if (hits != null) hits.Dispose();
            if (spent != null) spent.Dispose();
            guards.Clear();
            forwarded.Clear();
            if (current == this) current = null;
        }
    }

    [BossRushAlwaysOn("武器命中与护盾伤害来源跟随已获得的装备")]
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.Hurt), new Type[] { typeof(DamageInfo) })]
    internal static class ResidualSunShieldCoopDamageSourcePatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(DamageReceiver __instance, DamageInfo damageInfo)
        { ResidualSunShieldCoop.CaptureHit(__instance, damageInfo); }
    }
}
