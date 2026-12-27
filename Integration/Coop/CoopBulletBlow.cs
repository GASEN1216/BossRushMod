// ============================================================================
// CoopBulletBlow.cs - 联机客机的帆刃刀风、月岚套满月吹偏子弹：请房主吹那边的真子弹
// ============================================================================
// 敌人的真子弹在房主那台机器上飞，客机看到的只是影子：本机吹歪了影子，真子弹照样打在身上。
// 客机挥刀、满月时本机照旧吹（画面），另告诉房主「我吹了一下、朝哪边」；房主核对后以他的角色为圆心吹真子弹。
// 半径、角度、多久都取 StormArmsRules，不听客机报的。单机与房主本人不发消息（Ask 直接返回）。
// 没人吹的时候每帧只是一次空表判断。路上那一个来回里已经打中的子弹救不回来。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>调用方只认这一个入口。</summary>
    internal static class CoopBulletBlow
    {
        /// <summary>哪一种风：帆刃一刀（朝前一扇，吹一小会儿）、月岚套满月（一圈，吹一下）。</summary>
        internal const int Sail = 0, Moon = 1;

        /// <summary>客机：请房主照样吹一次。dir 是水平朝向，满月用不上，给个非零的就行。</summary>
        internal static void Ask(int kind, Vector3 dir)
        {
            if (BossRushCoop.IsClient) CoopBulletBlowRuntimeModule.Send(kind, dir);
        }
    }

    internal sealed class CoopBulletBlowRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string Topic = "storm.blow";
        /// <summary>每位客机每秒最多收这么多条，另给一点突发余量；帆刃一秒两刀多，够用。</summary>
        private const float MessagesPerSecond = 6f, Spare = 4f;

        [Serializable] private sealed class Gust { public string Run, SceneToken; public int Scene, Kind; public float X, Z; }
        /// <summary>房主：正替客机吹着的一刀。</summary>
        private struct Wind { internal CharacterMainControl Who; internal Vector3 Dir; internal float Until; }
        private sealed class Meter { internal float Tokens, At; }

        private readonly List<Wind> winds = new List<Wind>(4);
        private readonly Dictionary<string, Meter> meters = new Dictionary<string, Meter>(StringComparer.Ordinal);
        private IDisposable subscription;
        private string token;
        private int scene = -1;
        private bool subscribed;

        public override string ModuleName { get { return "CoopBulletBlow"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            subscription = BossRushCoop.Register(Topic, Receive);
            if (!subscribed) { BossRushCoop.SessionChanged += Clear; BossRushCoop.PlayerDisconnected += Forget; subscribed = true; }
        }

        // ---------------- 客机 ----------------

        internal static void Send(int kind, Vector3 dir)
        {
            if (!BossRushCoop.HasBoundScene || string.IsNullOrEmpty(BossRushCoop.SceneToken)) return;
            BossRushCoop.SendToHost(Topic, new Gust { Run = BossRushCoop.RunId, SceneToken = BossRushCoop.SceneToken, Scene = BossRushCoop.SceneGeneration,
                Kind = kind, X = dir.x, Z = dir.z });
        }

        // ---------------- 房主：核对，替他吹 ----------------

        private void Receive(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || message.IsFromHost) return;
            BossRushCoopPlayer sender = BossRushCoop.FindPlayer(message.SenderId);
            if (sender == null || sender.IsLocal || !sender.IsAlive || sender.Character == null || !Allow(sender.Id)) return;
            Gust gust = message.Read<Gust>();
            if (gust == null || gust.Scene != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(gust.SceneToken)
                || !string.Equals(gust.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(gust.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)) return;
            if (gust.Kind == CoopBulletBlow.Moon) { Blow(sender.Character, StormArmsRules.MoonBurst, Vector3.forward, 180f); return; }
            if (gust.Kind != CoopBulletBlow.Sail || !CoopCombatRules.Sane(gust.X) || !CoopCombatRules.Sane(gust.Z)) return;
            Vector3 dir = new Vector3(gust.X, 0f, gust.Z).normalized;
            if (dir.sqrMagnitude < 0.5f) return;
            if (!SameScene())
            {
                winds.Clear();
                scene = BossRushCoop.SceneGeneration;
                token = BossRushCoop.SceneToken;
            }
            var wind = new Wind { Who = sender.Character, Dir = dir, Until = Time.time + StormArmsRules.SailWindSeconds };
            for (int i = 0; i < winds.Count; i++)
                if (ReferenceEquals(winds[i].Who, wind.Who)) { winds[i] = wind; return; }
            winds.Add(wind);
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (winds.Count == 0) return;
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || !SameScene()) { winds.Clear(); return; }
            for (int i = winds.Count - 1; i >= 0; i--)
            {
                Wind w = winds[i];
                bool keep = false;
                try
                {
                    if (w.Who != null && w.Who.Health != null && !w.Who.Health.IsDead && Time.time < w.Until)
                    {
                        Blow(w.Who, StormArmsRules.SailWind, w.Dir, StormArmsRules.SailWindHalf);
                        keep = true;
                    }
                }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 替客机吹子弹失败: " + e.Message); }
                if (!keep) winds.RemoveAt(i);
            }
        }

        /// <summary>圆心是他的代理角色；哪些算敌方子弹以房主本人的阵营为准（全队同一边），房主不在场时才看代理角色。</summary>
        private static void Blow(CharacterMainControl who, float radius, Vector3 dir, float half)
        {
            CharacterMainControl main = CharacterMainControl.Main;
            StormArmsCombat.Blow(main != null ? main : who, who.transform.position, radius, dir, half, null);
        }

        private bool SameScene()
        {
            return scene == BossRushCoop.SceneGeneration && string.Equals(token, BossRushCoop.SceneToken, StringComparison.Ordinal);
        }

        /// <summary>每位客机一只令牌桶：发得再密，房主每秒也只处理固定条数。</summary>
        private bool Allow(string player)
        {
            float now = Time.unscaledTime;
            Meter meter;
            if (!meters.TryGetValue(player, out meter)) meters[player] = meter = new Meter { Tokens = Spare, At = now };
            meter.Tokens = Mathf.Min(Spare, meter.Tokens + (now - meter.At) * MessagesPerSecond);
            meter.At = now;
            if (meter.Tokens < 1f) return false;
            meter.Tokens -= 1f;
            return true;
        }

        // ---------------- 清理 ----------------

        private void Forget(string player) { if (player != null) meters.Remove(player); }

        private void Clear()
        {
            winds.Clear(); meters.Clear();
            token = null; scene = -1;
        }

        public override void OnDestroy()
        {
            if (subscribed) { BossRushCoop.SessionChanged -= Clear; BossRushCoop.PlayerDisconnected -= Forget; subscribed = false; }
            if (subscription != null) subscription.Dispose();
            subscription = null;
            Clear();
        }
    }
}
