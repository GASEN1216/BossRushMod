// ============================================================================
// CoopEnemyShove.cs - 联机客机推、拉、击退敌人：交给房主推
// ============================================================================
// 敌人的位置归房主。客机每帧把复刻摆回房主报来的位置，本机用 SetForceMoveVelocity 推了也白推，
// 所以客机手里的武器要推谁，就把「推谁、往哪、多快、多久」报给房主；房主核对后在自己那只身上推，位置照常同步回来。
// 只转发位移；伤害走联机模组自己的上报。单机与房主本人不经过这里（Relay 返回 false，调用方照旧本地推）。
// 没人推的时候两头每帧都只是一次空表判断。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>上报节奏与房主那头的上限。</summary>
    internal static class CoopEnemyShoveRules
    {
        internal const int MostPerMessage = 24, MostWishes = 48, MostPushes = 64;
        /// <summary>整体最快多久报一次、同一只最快多久报一次、攒着没报出去的多久作废。</summary>
        internal const float SendEvery = 0.05f, PerTargetEvery = 0.1f, StaleAfter = 0.3f;
        /// <summary>逐帧续推的（钩索、风眼）每次报这么久，撑到下一次上报，房主那头才不会一顿一顿。</summary>
        internal const float HoldSeconds = 0.16f;
        internal const float FastestSpeed = 40f, LongestSeconds = 1f, FarthestMeters = 80f;
        /// <summary>每位客机每秒最多收这么多条，另给一点突发余量。</summary>
        internal const float MessagesPerSecond = 25f, Burst = 10f;

        /// <summary>房主收一条：数不对的不要，太快太久的压到上限。</summary>
        internal static bool Accept(ref float x, ref float z, ref float seconds)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z)
                || float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return false;
            float speed = Mathf.Sqrt(x * x + z * z);
            if (speed > FastestSpeed) { float k = FastestSpeed / speed; x *= k; z *= k; }
            if (seconds > LongestSeconds) seconds = LongestSeconds;
            return true;
        }

        /// <summary>方向或快慢变了很多（比如要它停下）：不等同一只的间隔，尽快补报。</summary>
        internal static bool Turned(Vector3 sent, Vector3 now)
        {
            return (now - sent).sqrMagnitude > 0.25f * Mathf.Max(1f, sent.sqrMagnitude);
        }
    }

    /// <summary>调用方只认这一个入口。</summary>
    internal static class CoopEnemyShove
    {
        /// <summary>
        /// 客机上把这一下交给房主；返回 true 表示已经接手，调用方不要再本地推。
        /// seconds 是从现在起推多久；fade 为 true 时速度随时间线性减到零（击退），false 时匀速（拉拽）。
        /// </summary>
        internal static bool Relay(CharacterMainControl who, Vector3 velocity, float seconds, bool fade)
        {
            return BossRushCoop.IsClient && CoopEnemyShoveRuntimeModule.Want(who, velocity, seconds, fade);
        }
    }

    internal sealed class CoopEnemyShoveRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string Topic = "enemy.shove";

        /// <summary>一次上报：几只敌人各自的联机编号、平面速度、时长、是否渐弱（1 / 0）。</summary>
        [Serializable] private sealed class Batch { public string Run, SceneToken; public int Scene; public int[] Ai, Fade; public float[] X, Z, Seconds; }
        /// <summary>客机：想让房主推的一只。Held 表示调用方在逐帧续推。</summary>
        private struct Wish
        {
            internal CharacterMainControl Who; internal int Ai; internal Vector3 Velocity, SentVelocity;
            internal float Seconds, At, Sent; internal int Frame; internal bool Fade, Waiting, Held;
        }
        /// <summary>房主：正在替客机推的一只。</summary>
        private struct Push { internal CharacterMainControl Who; internal Vector3 Velocity; internal float From, Until; internal bool Fade; }
        private sealed class Meter { internal float Tokens, At; }

        private static CoopEnemyShoveRuntimeModule active;
        private readonly List<Wish> wishes = new List<Wish>(16);
        private readonly List<Push> pushes = new List<Push>(16);
        private readonly Dictionary<string, Meter> meters = new Dictionary<string, Meter>(StringComparer.Ordinal);
        private readonly int[] ids = new int[CoopEnemyShoveRules.MostPerMessage], fades = new int[CoopEnemyShoveRules.MostPerMessage];
        private readonly float[] xs = new float[CoopEnemyShoveRules.MostPerMessage], zs = new float[CoopEnemyShoveRules.MostPerMessage],
            lasts = new float[CoopEnemyShoveRules.MostPerMessage];
        private IDisposable subscription;
        private string run, token;
        private int scene = -1;
        private float nextSend;
        private bool subscribed;

        public override string ModuleName { get { return "CoopEnemyShove"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            active = this;
            subscription = BossRushCoop.Register(Topic, Receive);
            if (!subscribed) { BossRushCoop.SessionChanged += Clear; BossRushCoop.PlayerDisconnected += Forget; subscribed = true; }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (wishes.Count == 0 && pushes.Count == 0) return;
            if (!BossRushCoop.IsConnected || !BossRushCoop.HasBoundScene || !SameWorld()) { Clear(); return; }
            if (pushes.Count > 0) Drive(Time.time);
            if (wishes.Count > 0 && Time.unscaledTime >= nextSend) Flush(Time.unscaledTime);
        }

        /// <summary>换房间、换图之后，上一张图里攒的全部作废。</summary>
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

        internal static bool Want(CharacterMainControl who, Vector3 velocity, float seconds, bool fade)
        {
            CoopEnemyShoveRuntimeModule module = active;
            if (module == null || who == null || !BossRushCoop.HasBoundScene || string.IsNullOrEmpty(BossRushCoop.SceneToken)) return false;
            return module.Note(who, velocity, seconds, fade);
        }

        private bool Note(CharacterMainControl who, Vector3 velocity, float seconds, bool fade)
        {
            Bind();
            velocity.y = 0f;
            float now = Time.unscaledTime;
            int frame = Time.frameCount;
            for (int i = 0; i < wishes.Count; i++)
            {
                if (!ReferenceEquals(wishes[i].Who, who)) continue;
                Wish w = wishes[i];
                // 隔一两帧又来推同一只，就是在逐帧续推
                w.Held = !fade && frame != w.Frame && now - w.At < 0.08f;
                w.Velocity = velocity; w.Seconds = seconds; w.Fade = fade; w.At = now; w.Frame = frame; w.Waiting = true;
                wishes[i] = w;
                return true;
            }
            // 没有联机编号的（只在本机有的东西）不归房主管，让调用方照旧本地推
            int ai = BossRushCoop.GetAiId(who);
            if (ai == 0) return false;
            if (wishes.Count < CoopEnemyShoveRules.MostWishes)
                wishes.Add(new Wish { Who = who, Ai = ai, Velocity = velocity, Seconds = seconds, Fade = fade, At = now, Frame = frame, Waiting = true, Sent = -1f });
            return true;
        }

        private void Flush(float now)
        {
            int n = 0;
            for (int i = wishes.Count - 1; i >= 0; i--)
            {
                Wish w = wishes[i];
                float since = now - w.Sent;
                // 报完留一个间隔用来限速；攒着太久没报出去的不再补报，免得敌人过一会儿才被莫名推一下
                if (w.Who == null || (w.Waiting ? now - w.At > CoopEnemyShoveRules.StaleAfter : since > CoopEnemyShoveRules.PerTargetEvery))
                { wishes.RemoveAt(i); continue; }
                if (!w.Waiting || n >= CoopEnemyShoveRules.MostPerMessage) continue;
                bool due = w.Sent < 0f || since >= CoopEnemyShoveRules.PerTargetEvery
                    || since >= CoopEnemyShoveRules.SendEvery && CoopEnemyShoveRules.Turned(w.SentVelocity, w.Velocity);
                if (!due) continue;
                ids[n] = w.Ai; xs[n] = w.Velocity.x; zs[n] = w.Velocity.z; fades[n] = w.Fade ? 1 : 0;
                lasts[n] = w.Held ? Mathf.Max(w.Seconds, CoopEnemyShoveRules.HoldSeconds) : w.Seconds;
                n++;
                w.Waiting = false; w.Sent = now; w.SentVelocity = w.Velocity;
                wishes[i] = w;
            }
            if (n == 0) return;
            nextSend = now + CoopEnemyShoveRules.SendEvery;
            var batch = new Batch { Run = run, SceneToken = token, Scene = scene, Ai = new int[n], Fade = new int[n], X = new float[n], Z = new float[n], Seconds = new float[n] };
            Array.Copy(ids, batch.Ai, n); Array.Copy(fades, batch.Fade, n);
            Array.Copy(xs, batch.X, n); Array.Copy(zs, batch.Z, n); Array.Copy(lasts, batch.Seconds, n);
            BossRushCoop.SendToHost(Topic, batch);
        }

        // ---------------- 房主：核对，替他推 ----------------

        private void Receive(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost || !BossRushCoop.HasBoundScene || message.IsFromHost) return;
            BossRushCoopPlayer sender = BossRushCoop.FindPlayer(message.SenderId);
            if (sender == null || sender.IsLocal || !sender.IsAlive || sender.Character == null || !Allow(sender.Id)) return;
            Batch batch = message.Read<Batch>();
            if (batch == null || batch.Scene != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(batch.SceneToken)
                || !string.Equals(batch.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(batch.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)
                || batch.Ai == null || batch.Fade == null || batch.X == null || batch.Z == null || batch.Seconds == null) return;
            int n = batch.Ai.Length;
            if (n == 0 || n > CoopEnemyShoveRules.MostPerMessage || batch.Fade.Length != n || batch.X.Length != n || batch.Z.Length != n || batch.Seconds.Length != n) return;
            Bind();
            Vector3 from = sender.Character.transform.position;
            float now = Time.time;
            for (int i = 0; i < n; i++)
            {
                float x = batch.X[i], z = batch.Z[i], seconds = batch.Seconds[i];
                bool fade = batch.Fade[i] != 0;
                if (!CoopEnemyShoveRules.Accept(ref x, ref z, ref seconds)) continue;
                CharacterMainControl who = BossRushCoop.FindAi(batch.Ai[i]);
                if (Pushable(sender.Character, who, from, fade)) Begin(who, new Vector3(x, 0f, z), now, seconds, fade);
            }
        }

        /// <summary>每位客机一只令牌桶：发得再密，房主每秒也只处理固定条数。</summary>
        private bool Allow(string player)
        {
            float now = Time.unscaledTime;
            Meter meter;
            if (!meters.TryGetValue(player, out meter)) meters[player] = meter = new Meter { Tokens = CoopEnemyShoveRules.Burst, At = now };
            meter.Tokens = Mathf.Min(CoopEnemyShoveRules.Burst, meter.Tokens + (now - meter.At) * CoopEnemyShoveRules.MessagesPerSecond);
            meter.At = now;
            if (meter.Tokens < 1f) return false;
            meter.Tokens -= 1f;
            return true;
        }

        private static bool Pushable(CharacterMainControl by, CharacterMainControl who, Vector3 from, bool fade)
        {
            if (who == null || who.Health == null || who.Health.IsDead || who.movementControl == null) return false;
            // 只推敌人：队友、宠物、商人这些自己人不动。阵营以房主本人为准（全队同一边），房主不在场时才看那位玩家的代理角色
            CharacterMainControl main = CharacterMainControl.Main;
            if (BossRushCoop.IsPlayer(who) || !Team.IsEnemy(main != null ? main.Team : by.Team, who.Team)) return false;
            // 匀速拉拽不动 Boss。客机复刻上认不全谁是 Boss（巢穴主的标记只在房主有），以房主这头为准；击退的三成折扣客机已经算过
            if (!fade && BestiaryWeaponTraits.IsBoss(who)) return false;
            Vector3 gap = who.transform.position - from;
            gap.y = 0f;
            return gap.sqrMagnitude <= CoopEnemyShoveRules.FarthestMeters * CoopEnemyShoveRules.FarthestMeters;
        }

        private void Begin(CharacterMainControl who, Vector3 velocity, float now, float seconds, bool fade)
        {
            var push = new Push { Who = who, Velocity = velocity, From = now, Until = now + seconds, Fade = fade };
            for (int i = 0; i < pushes.Count; i++)
                if (ReferenceEquals(pushes[i].Who, who)) { pushes[i] = push; return; }
            if (pushes.Count < CoopEnemyShoveRules.MostPushes) pushes.Add(push);
        }

        /// <summary>官方 Movement 每帧用一次强制速度就清掉，所以推的那几帧每帧写；到点写一次零速收住。</summary>
        private void Drive(float now)
        {
            for (int i = pushes.Count - 1; i >= 0; i--)
            {
                Push p = pushes[i];
                bool keep = false;
                try
                {
                    CharacterMainControl who = p.Who;
                    bool live = who != null && who.Health != null && !who.Health.IsDead && who.movementControl != null;
                    if (live && now < p.Until)
                    {
                        who.SetForceMoveVelocity(p.Fade ? p.Velocity * Mathf.Clamp01((p.Until - now) / (p.Until - p.From)) : p.Velocity);
                        keep = true;
                    }
                    else if (live) who.SetForceMoveVelocity(Vector3.zero);
                }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 替客机推敌人失败: " + e.Message); }
                if (!keep) pushes.RemoveAt(i);
            }
        }

        // ---------------- 清理 ----------------

        private void Forget(string player) { if (player != null) meters.Remove(player); }

        private void Clear()
        {
            for (int i = 0; i < pushes.Count; i++)
            {
                CharacterMainControl who = pushes[i].Who;
                try { if (who != null && who.movementControl != null) who.SetForceMoveVelocity(Vector3.zero); }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 收推动失败: " + e.Message); }
            }
            pushes.Clear(); wishes.Clear(); meters.Clear();
            run = token = null; scene = -1; nextSend = 0f;
        }

        public override void OnDestroy()
        {
            if (subscribed) { BossRushCoop.SessionChanged -= Clear; BossRushCoop.PlayerDisconnected -= Forget; subscribed = false; }
            if (subscription != null) subscription.Dispose();
            subscription = null;
            Clear();
            if (active == this) active = null;
        }
    }
}
