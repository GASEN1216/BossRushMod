// ============================================================================
// CoopEnemyStatus.cs - 联机客机给敌人减速、定身、打湿：由房主落到真身上
// ============================================================================
// 敌人的走动和行为树归房主。客机给复刻挂移速修饰、停它的 AI 都没有作用，所以这里补两条路：
//   1. 望月川的四件道具（水枪、破闸刀、捕兽夹、喇叭）：客机把「定住谁几秒、停手几秒、打湿没有」攒起来报给房主。
//      房主核对后用单机同一套 MoonwatchTools.Hold / MoonwatchAbilities.Soak 执行，到点也由它们自己摘。
//      用的是本模块自己的两份实例，不借主角装备那份（MoonwatchGear 在房主倒地时会整个清掉，队友定住的怪就提前松开了）。
//   2. 百兽志钉枪、冰霜狙：不用上报。房主替队友结算那一下时武器编号还在，直接按单机的叠层、冷却、Boss 折扣算。
// 单机与客机都不订受击；没有要报的、没有挂着的，每帧只是几次比较。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>上报节奏与房主那头的上限。</summary>
    internal static class CoopEnemyStatusRules
    {
        internal const int MostPerMessage = 24, MostWishes = 48;
        /// <summary>最快多久报一次；攒着没报出去的多久作废。</summary>
        internal const float SendEvery = 0.05f, StaleAfter = 0.5f;
        /// <summary>最长的一次：捕兽夹定 2 秒，喇叭停手 1 秒。湿身多久由单机那套自己定。</summary>
        internal const float LongestHold = 2f, LongestStun = 1f;
        /// <summary>捕兽夹放下以后人可以走远，所以比推怪放得宽，约等于客机还看得见复刻的距离。</summary>
        internal const float FarthestMeters = 280f;
        /// <summary>每位客机每秒最多处理这么多条（一条消息算一条，里面每只敌人再各算一条），另给一点突发余量。</summary>
        internal const float EntriesPerSecond = 90f, Burst = 48f;

        /// <summary>房主收一条：数不对的不要，太久的压到上限，什么都没要的不要。</summary>
        internal static bool Accept(ref float hold, ref float stun, bool soak)
        {
            if (float.IsNaN(hold) || float.IsInfinity(hold) || float.IsNaN(stun) || float.IsInfinity(stun)) return false;
            hold = Mathf.Clamp(hold, 0f, LongestHold);
            stun = Mathf.Clamp(stun, 0f, LongestStun);
            return hold > 0f || stun > 0f || soak;
        }

        /// <summary>令牌桶：先按过去的时间补，再看够不够付这一次。</summary>
        internal static bool Spend(ref float tokens, float elapsed, float cost)
        {
            tokens = Mathf.Min(Burst, tokens + Mathf.Max(0f, elapsed) * EntriesPerSecond);
            if (tokens < cost) return false;
            tokens -= cost;
            return true;
        }
    }

    /// <summary>调用方只认这两个入口。</summary>
    internal static class CoopEnemyStatus
    {
        /// <summary>客机上把「定住这只 seconds 秒」交给房主，stun 表示连 AI 一起停；返回 true 表示已接手，调用方不要再本地挂。</summary>
        internal static bool Hold(CharacterMainControl who, float seconds, bool stun)
        {
            return BossRushCoop.IsClient && CoopEnemyStatusRuntimeModule.Want(who, stun ? 0f : seconds, stun ? seconds : 0f, false);
        }

        /// <summary>客机上请房主把这只打湿。本机那份照旧留着：水滴特效和「湿的多跳一次」要看它。</summary>
        internal static void Soak(CharacterMainControl who)
        {
            if (BossRushCoop.IsClient) CoopEnemyStatusRuntimeModule.Want(who, 0f, 0f, true);
        }
    }

    internal sealed class CoopEnemyStatusRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string Topic = "enemy.status";

        /// <summary>一次上报：几只敌人各自的联机编号、定住几秒、停手几秒、打湿没有（1 / 0）。</summary>
        [Serializable] private sealed class Batch { public string Run, SceneToken; public int Scene; public int[] Ai, Soak; public float[] Hold, Stun; }
        /// <summary>客机：想让房主办的一只。同一只的几样合成一条。</summary>
        private struct Wish { internal CharacterMainControl Who; internal int Ai; internal float Hold, Stun, At; internal bool Soak; }
        private sealed class Meter { internal float Tokens, At; }

        private static CoopEnemyStatusRuntimeModule active;
        private readonly List<Wish> wishes = new List<Wish>(16);
        private readonly Dictionary<string, Meter> meters = new Dictionary<string, Meter>(StringComparer.Ordinal);
        /// <summary>房主替队友挂着的：定住与湿身各一份，和房主自己手里的道具分开记。</summary>
        private readonly MoonwatchTools holds = new MoonwatchTools();
        private readonly MoonwatchAbilities soaks = new MoonwatchAbilities();
        private IDisposable subscription;
        private string run, token;
        private int scene = -1;
        private float nextSend;
        private bool subscribed, hostListening;

        public override string ModuleName { get { return "CoopEnemyStatus"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            active = this;
            subscription = BossRushCoop.Register(Topic, Receive);
            if (!subscribed) { BossRushCoop.SessionChanged += Clear; BossRushCoop.PlayerDisconnected += Forget; subscribed = true; }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            bool host = BossRushCoop.IsHost;
            if (host != hostListening) Listen(host);
            if (wishes.Count == 0 && !holds.Busy && !soaks.Active) return;
            if (!BossRushCoop.IsConnected || !BossRushCoop.HasBoundScene || !SameWorld()) { Clear(); return; }
            if (holds.Busy || soaks.Active) Expire();
            if (wishes.Count > 0 && Time.unscaledTime >= nextSend) Flush(Time.unscaledTime);
        }

        /// <summary>到点、倒下的由单机那套自己摘。没有主角、没有夹子时它们只做这一件事，用不到装备那一层。</summary>
        private void Expire()
        {
            try
            {
                if (holds.Busy) holds.Tick(null);
                if (soaks.Active) soaks.Tick(null);
            }
            catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 收队友挂的状态失败: " + e.Message); }
        }

        /// <summary>换房间、换图之后，上一张图里攒的、挂的全部作废。</summary>
        private bool SameWorld()
        {
            return scene == BossRushCoop.SceneGeneration && string.Equals(run, BossRushCoop.RunId, StringComparison.Ordinal)
                && string.Equals(token, BossRushCoop.SceneToken, StringComparison.Ordinal);
        }

        private void Bind()
        {
            if (SameWorld()) return;
            Clear();
            run = BossRushCoop.RunId; token = BossRushCoop.SceneToken; scene = BossRushCoop.SceneGeneration;
        }

        // ---------------- 客机：攒着，按节奏报 ----------------

        internal static bool Want(CharacterMainControl who, float hold, float stun, bool soak)
        {
            CoopEnemyStatusRuntimeModule module = active;
            if (module == null || who == null || !BossRushCoop.HasBoundScene || string.IsNullOrEmpty(BossRushCoop.SceneToken)) return false;
            return module.Note(who, hold, stun, soak);
        }

        private bool Note(CharacterMainControl who, float hold, float stun, bool soak)
        {
            Bind();
            float now = Time.unscaledTime;
            for (int i = 0; i < wishes.Count; i++)
            {
                if (!ReferenceEquals(wishes[i].Who, who)) continue;
                Wish w = wishes[i];
                w.Hold = Mathf.Max(w.Hold, hold); w.Stun = Mathf.Max(w.Stun, stun); w.Soak |= soak; w.At = now;
                wishes[i] = w;
                return true;
            }
            // 没有联机编号的（本机主角、只在本机有的东西）不归房主管，让调用方照旧本地办
            int ai = BossRushCoop.GetAiId(who);
            if (ai == 0) return false;
            if (wishes.Count < CoopEnemyStatusRules.MostWishes)
                wishes.Add(new Wish { Who = who, Ai = ai, Hold = hold, Stun = stun, Soak = soak, At = now });
            return true;
        }

        private void Flush(float now)
        {
            for (int i = wishes.Count - 1; i >= 0; i--)
                if (now - wishes[i].At > CoopEnemyStatusRules.StaleAfter) wishes.RemoveAt(i);
            int n = Mathf.Min(wishes.Count, CoopEnemyStatusRules.MostPerMessage);
            if (n == 0) return;
            nextSend = now + CoopEnemyStatusRules.SendEvery;
            var batch = new Batch { Run = run, SceneToken = token, Scene = scene, Ai = new int[n], Soak = new int[n], Hold = new float[n], Stun = new float[n] };
            for (int i = 0; i < n; i++)
            {
                Wish w = wishes[i];
                batch.Ai[i] = w.Ai; batch.Soak[i] = w.Soak ? 1 : 0; batch.Hold[i] = w.Hold; batch.Stun[i] = w.Stun;
            }
            wishes.RemoveRange(0, n);
            BossRushCoop.SendToHost(Topic, batch);
        }

        // ---------------- 房主：核对，落到真身上 ----------------

        private void Receive(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || message.IsFromHost) return;
            BossRushCoopPlayer sender = BossRushCoop.FindPlayer(message.SenderId);
            if (sender == null || sender.IsLocal || !sender.IsAlive || sender.Character == null || !Allow(sender.Id, 1)) return;
            Batch batch = message.Read<Batch>();
            if (batch == null || batch.Scene != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(batch.SceneToken)
                || !string.Equals(batch.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(batch.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)
                || batch.Ai == null || batch.Soak == null || batch.Hold == null || batch.Stun == null) return;
            int n = batch.Ai.Length;
            if (n == 0 || n > CoopEnemyStatusRules.MostPerMessage || batch.Soak.Length != n || batch.Hold.Length != n || batch.Stun.Length != n
                || !Allow(sender.Id, n)) return;
            Bind();
            for (int i = 0; i < n; i++)
            {
                float hold = batch.Hold[i], stun = batch.Stun[i];
                bool soak = batch.Soak[i] != 0;
                if (!CoopEnemyStatusRules.Accept(ref hold, ref stun, soak)) continue;
                CharacterMainControl who = BossRushCoop.FindAi(batch.Ai[i]);
                if (!Foe(sender.Character, who)) continue;
                try
                {
                    if (hold > 0f) holds.Hold(who, hold, false);
                    if (stun > 0f) holds.Hold(who, stun, true);
                    if (soak) soaks.Soak(who);
                }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 替队友定住敌人失败: " + e.Message); }
            }
        }

        /// <summary>每位客机一只令牌桶：发得再密，房主每秒也只处理固定条数。</summary>
        private bool Allow(string player, int cost)
        {
            float now = Time.unscaledTime;
            Meter meter;
            if (!meters.TryGetValue(player, out meter)) meters[player] = meter = new Meter { Tokens = CoopEnemyStatusRules.Burst, At = now };
            float elapsed = now - meter.At;
            meter.At = now;
            return CoopEnemyStatusRules.Spend(ref meter.Tokens, elapsed, cost);
        }

        /// <summary>只动活着的敌人：队友、宠物、商人都不动。阵营以房主本人为准（全队同一边），房主不在场时才看那位玩家的代理角色。</summary>
        private static bool Foe(CharacterMainControl by, CharacterMainControl who)
        {
            if (who == null || who.Health == null || who.Health.IsDead || !who.gameObject.activeInHierarchy) return false;
            CharacterMainControl main = CharacterMainControl.Main;
            if (BossRushCoop.IsPlayer(who) || !Team.IsEnemy(main != null ? main.Team : by.Team, who.Team)) return false;
            Vector3 gap = who.transform.position - by.transform.position;
            gap.y = 0f;
            return gap.sqrMagnitude <= CoopEnemyStatusRules.FarthestMeters * CoopEnemyStatusRules.FarthestMeters;
        }

        private void Listen(bool on)
        {
            if (on == hostListening) return;
            if (on) Health.OnHurt += OnHostHurt; else Health.OnHurt -= OnHostHurt;
            hostListening = on;
        }

        /// <summary>房主照原流程结算完队友的一下（攻击者是他的代理角色，不经受击体，特性那条前缀看不见）：钉枪、冰霜狙补上减速与钉住。</summary>
        private void OnHostHurt(Health target, DamageInfo info)
        {
            CharacterMainControl by = info.fromCharacter;
            if (by == null || by.IsMainCharacter || info.isFromBuffOrEffect || !(info.damageValue > 0f)
                || !BestiaryWeaponTraits.Hampers(info.fromWeaponItemID) || target == null || !BossRushCoop.IsPlayer(by)) return;
            CharacterMainControl who = target.TryGetCharacter();
            if (Foe(by, who)) BestiaryWeaponTraits.TeammateHit(who, info.fromWeaponItemID, info.damagePoint);
        }

        // ---------------- 清理 ----------------

        private void Forget(string player) { if (player != null) meters.Remove(player); }

        private void Clear()
        {
            try { holds.Clear(); soaks.Dispose(); }
            catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 清队友挂的状态失败: " + e.Message); }
            wishes.Clear(); meters.Clear();
            run = token = null; scene = -1; nextSend = 0f;
        }

        public override void OnDestroy()
        {
            Listen(false);
            if (subscribed) { BossRushCoop.SessionChanged -= Clear; BossRushCoop.PlayerDisconnected -= Forget; subscribed = false; }
            if (subscription != null) subscription.Dispose();
            subscription = null;
            Clear();
            if (active == this) active = null;
        }
    }
}
