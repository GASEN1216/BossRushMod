// ============================================================================
// CoopCombat.cs - 联机里「谁打中了谁」：原生联机模组不告诉本 Mod 的三件事
// ============================================================================
// 原生联机模组（1.4.x）把结算全放在房主：
//   1. 客机打敌人只上报，本机不掉血，Health.OnHurt 永远不来（打死倒是会由原生补一声 Health.OnDead）。
//      订 Health.OnHurt 的本机效果（武器、套装、词缀、局内强化）在客机手里就一个都不触发。
//   2. 房主端的东西打队友，只有经受击体那条路会转到他本人的机器，直调 Health.Hurt 被整个吞掉。
//   3. 转到客机的伤害不带攻击者，「谁打了我就还谁一下」的效果找不到人。
// 这里各补一条路：
//   Hit    房主照原流程结算后，把「你打中了哪只、打了多少」回给出手的人；客机收到后发 Hit。
//   Struck 房主在队友挨打的那一刻把「打你的是哪只」告诉他本人；客机收到后发 Struck。
//   HurtPlayer 世界里的东西打玩家统一走这里，队友的代理改经受击体。
// 单机不发任何消息，两个事件不会响，HurtPlayer 等于直调 Health.Hurt。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Buffs;
using HarmonyLib;
using UnityEngine;

namespace BossRush
{
    internal static class CoopCombatRules
    {
        /// <summary>一帧里回给同一个人的命中 / 挨打条数上限，多的丢掉（都是当场有效的事，补发没有意义）。</summary>
        internal const int MostHitsPerFrame = 32, MostStrikesPerFrame = 12, MostElements = 4;
        /// <summary>一次伤害按这个数封顶，免得对端拿到离谱的数。</summary>
        internal const float MostDamage = 1e7f;

        internal static bool Sane(float value) { return !float.IsNaN(value) && !float.IsInfinity(value); }
        internal static float Clamp(float value) { return Sane(value) ? Mathf.Clamp(value, 0f, MostDamage) : 0f; }
    }

    /// <summary>调用方只认这几个入口。</summary>
    internal static class CoopCombat
    {
        private static readonly List<Action<Health, DamageInfo>> hitHandlers = new List<Action<Health, DamageInfo>>(8);
        private static readonly List<Action<Health, DamageInfo>> struckHandlers = new List<Action<Health, DamageInfo>>(4);

        /// <summary>
        /// 客机专用：房主确认本机主角打中了一只敌人。参数形状与 Health.OnHurt 一致：
        /// 第一个是那只敌人在本机的复刻的 Health，DamageInfo 的 fromCharacter 是本机主角，finalDamage、crit 是房主算出来的。
        /// 只回非效果伤害（isFromBuffOrEffect 的不回），所以效果自己追加的那一下不会再绕回来触发自己。
        /// 单机与房主本人不会响，照旧听 Health.OnHurt。重复订同一个方法只算一次。
        /// </summary>
        internal static event Action<Health, DamageInfo> Hit
        {
            add { if (value != null && !hitHandlers.Contains(value)) hitHandlers.Add(value); }
            remove { hitHandlers.Remove(value); }
        }

        /// <summary>
        /// 客机专用：房主端的一只敌人打中了本机主角。第一个参数是本机主角的 Health，
        /// DamageInfo 的 fromCharacter 是那只敌人在本机的复刻；finalDamage 只是出手时的数（护甲、难度还没算）。
        /// 原生转来的那一下照旧会让 Health.OnHurt 响一次，但不带攻击者；要找人算账的效果听这个。
        /// </summary>
        internal static event Action<Health, DamageInfo> Struck
        {
            add { if (value != null && !struckHandlers.Contains(value)) struckHandlers.Add(value); }
            remove { struckHandlers.Remove(value); }
        }

        /// <summary>别人的主角在房主这台机器上的代理：看得见，直调 Health.Hurt 打不动。只在房主上为真。</summary>
        internal static bool IsTeammate(CharacterMainControl character)
        {
            return character != null && BossRushCoop.IsHost && !character.IsMainCharacter && BossRushCoop.IsPlayer(character);
        }

        /// <summary>
        /// 世界里的东西打玩家：队友的代理经受击体（原生只转发这条路），其余照旧直进 Health。
        /// 客机不结算别人的伤害，所以只有房主会走受击体那一支。
        /// </summary>
        internal static bool HurtPlayer(CharacterMainControl victim, DamageInfo info)
        {
            if (victim == null) return false;
            if (IsTeammate(victim))
            {
                DamageReceiver body = victim.mainDamageReceiver;
                return body != null && body.Hurt(info);
            }
            Health health = victim.Health;
            return health != null && health.Hurt(info);
        }

        /// <summary>
        /// 客机给敌人上持续伤害类 Buff（灼烧、中毒）：不要直调 AddBuff，把它挂在紧邻的那一下伤害上。
        /// 直调的话本机复刻上先多出一份来源是本机主角的 Buff，它每跳又被原生当成一次命中上报，和房主那份叠成两份；
        /// 房主那份的来源还是空的，没有击杀归属。挂在伤害上则由房主在结算那一下时以出手者的名义加，只有一份。
        /// 返回 true 表示已挂上，调用方跳过自己的 AddBuff；单机与房主返回 false，照原样加。
        /// </summary>
        internal static bool CarryBuff(ref DamageInfo info, Buff buff)
        {
            if (!BossRushCoop.IsClient || buff == null) return false;
            info.buff = buff;
            info.buffChance = 1f;
            return true;
        }

        internal static void RaiseHit(Health health, DamageInfo info) { Raise(hitHandlers, health, info); }
        internal static void RaiseStruck(Health health, DamageInfo info) { Raise(struckHandlers, health, info); }

        /// <summary>一个订户出错不连累后面的；回调里退订也不会跳过别人。</summary>
        private static void Raise(List<Action<Health, DamageInfo>> handlers, Health health, DamageInfo info)
        {
            for (int i = handlers.Count - 1; i >= 0; i--)
            {
                if (i >= handlers.Count) continue;
                try { handlers[i](health, info); }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 命中回执的订户出错: " + e.Message); }
            }
        }
    }

    internal sealed class CoopCombatRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string HitTopic = "combat.hit", StruckTopic = "combat.struck";
        private const int ExplosionFlag = 1, RealDamageFlag = 2;

        /// <summary>房主回给出手的人：几下命中各自的敌人编号、数值、暴击、武器、标记位、落点；元素占比另排一列。</summary>
        [Serializable] private sealed class HitBatch
        {
            public string Run, SceneToken; public int Scene;
            public int[] Ai, Crit, Weapon, Flags, ElementAt, ElementType;
            public float[] Value, Final, X, Y, Z, ElementShare;
        }
        /// <summary>房主告诉挨打的人：打他的是哪几只、出手时的数值、武器、标记位、落点。</summary>
        [Serializable] private sealed class StruckBatch
        {
            public string Run, SceneToken; public int Scene;
            public int[] Ai, Weapon, Flags;
            public float[] Value, X, Y, Z;
        }
        private struct Note { internal int Ai, Crit, Weapon, Flags, Elements; internal float Value, Final; internal Vector3 Point; }
        private struct Element { internal int At, Type; internal float Factor; }
        private sealed class Outbox
        {
            internal readonly List<Note> Hits = new List<Note>(8), Strikes = new List<Note>(4);
            internal readonly List<Element> Elements = new List<Element>(4);
        }

        private static CoopCombatRuntimeModule active;
        private readonly Dictionary<string, Outbox> outboxes = new Dictionary<string, Outbox>(StringComparer.Ordinal);
        private readonly List<string> dirty = new List<string>(4);
        private IDisposable hitSubscription, struckSubscription;
        private bool subscribed, hostListening;

        public override string ModuleName { get { return "CoopCombat"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            active = this;
            hitSubscription = BossRushCoop.Register(HitTopic, ReceiveHits);
            struckSubscription = BossRushCoop.Register(StruckTopic, ReceiveStrikes);
            if (!subscribed) { BossRushCoop.SessionChanged += Clear; BossRushCoop.PlayerDisconnected += Forget; subscribed = true; }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            // 只有房主要听全场的受击；不是房主时这一帧只是一次比较
            bool host = BossRushCoop.IsHost;
            if (host != hostListening) Listen(host);
            if (dirty.Count > 0) Flush();
        }

        private void Listen(bool on)
        {
            if (on == hostListening) return;
            if (on) Health.OnHurt += OnHostHurt; else Health.OnHurt -= OnHostHurt;
            hostListening = on;
            if (!on) Clear();
        }

        // ---------------- 房主：记下来，这一帧末发出去 ----------------

        /// <summary>房主照原流程结算完队友上报的一下（攻击者是他的代理角色）：记给他本人。</summary>
        private void OnHostHurt(Health target, DamageInfo info)
        {
            CharacterMainControl by = info.fromCharacter;
            if (by == null || by.IsMainCharacter || info.isFromBuffOrEffect || target == null || !BossRushCoop.HasBoundScene) return;
            string player = BossRushCoop.GetPlayerId(by);
            if (string.IsNullOrEmpty(player)) return;
            CharacterMainControl who = target.TryGetCharacter();
            int ai = who != null ? BossRushCoop.GetAiId(who) : 0;
            if (ai == 0) return;
            Outbox box = BoxFor(player);
            if (box.Hits.Count >= CoopCombatRules.MostHitsPerFrame) return;
            var note = new Note { Ai = ai, Crit = info.crit, Weapon = info.fromWeaponItemID, Flags = FlagsOf(info), Point = info.damagePoint,
                Value = CoopCombatRules.Clamp(info.damageValue), Final = CoopCombatRules.Clamp(info.finalDamage) };
            List<ElementFactor> factors = info.elementFactors;
            if (factors != null)
                for (int i = 0; i < factors.Count && note.Elements < CoopCombatRules.MostElements; i++)
                {
                    if (!(factors[i].factor > 0f) || !CoopCombatRules.Sane(factors[i].factor)) continue;
                    box.Elements.Add(new Element { At = box.Hits.Count, Type = (int)factors[i].elementType, Factor = factors[i].factor });
                    note.Elements++;
                }
            box.Hits.Add(note);
        }

        /// <summary>房主端的一只敌人经受击体打队友的代理：原生把伤害转给他本人，这里另告诉他是谁打的。</summary>
        internal static void CaptureStruck(DamageReceiver receiver, DamageInfo info)
        {
            CoopCombatRuntimeModule module = active;
            if (module == null || !module.hostListening || receiver == null || info.fromCharacter == null || info.isFromBuffOrEffect
                || !(info.damageValue > 0f) || !BossRushCoop.HasBoundScene) return;
            Health health = receiver.health;
            CharacterMainControl target = health != null ? health.TryGetCharacter() : null;
            if (!CoopCombat.IsTeammate(target) || !Team.IsEnemy(target.Team, info.fromCharacter.Team)) return;
            int ai = BossRushCoop.GetAiId(info.fromCharacter);
            string player = ai != 0 ? BossRushCoop.GetPlayerId(target) : null;
            if (string.IsNullOrEmpty(player)) return;
            Outbox box = module.BoxFor(player);
            if (box.Strikes.Count >= CoopCombatRules.MostStrikesPerFrame) return;
            box.Strikes.Add(new Note { Ai = ai, Weapon = info.fromWeaponItemID, Flags = FlagsOf(info), Point = info.damagePoint,
                Value = CoopCombatRules.Clamp(info.damageValue) });
        }

        private static int FlagsOf(DamageInfo info)
        {
            return (info.isExplosion ? ExplosionFlag : 0) | (info.damageType == DamageTypes.realDamage ? RealDamageFlag : 0);
        }

        private Outbox BoxFor(string player)
        {
            Outbox box;
            if (!outboxes.TryGetValue(player, out box)) outboxes[player] = box = new Outbox();
            if (box.Hits.Count == 0 && box.Strikes.Count == 0) dirty.Add(player);
            return box;
        }

        private void Flush()
        {
            string run = BossRushCoop.RunId, token = BossRushCoop.SceneToken;
            int scene = BossRushCoop.SceneGeneration;
            bool live = BossRushCoop.IsHost && BossRushCoop.HasBoundScene && !string.IsNullOrEmpty(token);
            for (int p = 0; p < dirty.Count; p++)
            {
                Outbox box;
                if (!outboxes.TryGetValue(dirty[p], out box)) continue;
                try
                {
                    if (live && box.Hits.Count > 0) BossRushCoop.SendToPlayer(dirty[p], HitTopic, Pack(box, run, token, scene));
                    if (live && box.Strikes.Count > 0) BossRushCoop.SendToPlayer(dirty[p], StruckTopic, PackStrikes(box, run, token, scene));
                }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 命中回执没发出去: " + e.Message); }
                box.Hits.Clear(); box.Strikes.Clear(); box.Elements.Clear();
            }
            dirty.Clear();
        }

        private static HitBatch Pack(Outbox box, string run, string token, int scene)
        {
            int n = box.Hits.Count, m = box.Elements.Count;
            var batch = new HitBatch { Run = run, SceneToken = token, Scene = scene, Ai = new int[n], Crit = new int[n], Weapon = new int[n], Flags = new int[n],
                Value = new float[n], Final = new float[n], X = new float[n], Y = new float[n], Z = new float[n],
                ElementAt = new int[m], ElementType = new int[m], ElementShare = new float[m] };
            for (int i = 0; i < n; i++)
            {
                Note note = box.Hits[i];
                batch.Ai[i] = note.Ai; batch.Crit[i] = note.Crit; batch.Weapon[i] = note.Weapon; batch.Flags[i] = note.Flags;
                batch.Value[i] = note.Value; batch.Final[i] = note.Final; batch.X[i] = note.Point.x; batch.Y[i] = note.Point.y; batch.Z[i] = note.Point.z;
            }
            for (int i = 0; i < m; i++)
            { batch.ElementAt[i] = box.Elements[i].At; batch.ElementType[i] = box.Elements[i].Type; batch.ElementShare[i] = box.Elements[i].Factor; }
            return batch;
        }

        private static StruckBatch PackStrikes(Outbox box, string run, string token, int scene)
        {
            int n = box.Strikes.Count;
            var batch = new StruckBatch { Run = run, SceneToken = token, Scene = scene, Ai = new int[n], Weapon = new int[n], Flags = new int[n],
                Value = new float[n], X = new float[n], Y = new float[n], Z = new float[n] };
            for (int i = 0; i < n; i++)
            {
                Note note = box.Strikes[i];
                batch.Ai[i] = note.Ai; batch.Weapon[i] = note.Weapon; batch.Flags[i] = note.Flags;
                batch.Value[i] = note.Value; batch.X[i] = note.Point.x; batch.Y[i] = note.Point.y; batch.Z[i] = note.Point.z;
            }
            return batch;
        }

        // ---------------- 客机：收下，分发给本机的效果 ----------------

        private static bool FromCurrentHost(BossRushCoopMessage message, string run, string token, int scene)
        {
            return BossRushCoop.IsClient && message.IsFromHost && BossRushCoop.HasBoundScene && !string.IsNullOrEmpty(token)
                && scene == BossRushCoop.SceneGeneration && string.Equals(run, BossRushCoop.RunId, StringComparison.Ordinal)
                && string.Equals(token, BossRushCoop.SceneToken, StringComparison.Ordinal);
        }

        private void ReceiveHits(BossRushCoopMessage message)
        {
            HitBatch batch = message.Read<HitBatch>();
            if (batch == null || !FromCurrentHost(message, batch.Run, batch.SceneToken, batch.Scene) || batch.Ai == null) return;
            int n = batch.Ai.Length;
            if (n == 0 || n > CoopCombatRules.MostHitsPerFrame || !Sized(n, batch.Crit, batch.Weapon, batch.Flags)
                || !Sized(n, batch.Value, batch.Final, batch.X, batch.Y, batch.Z)) return;
            int m = batch.ElementAt != null ? batch.ElementAt.Length : 0;
            if (m > n * CoopCombatRules.MostElements || (m > 0 && (batch.ElementType == null || batch.ElementType.Length != m
                || batch.ElementShare == null || batch.ElementShare.Length != m))) return;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null || main.Health == null || main.Health.IsDead) return;
            for (int i = 0; i < n; i++)
            {
                CharacterMainControl who = BossRushCoop.FindAi(batch.Ai[i]);
                if (who == null || who.Health == null || !who.gameObject.activeInHierarchy || !Sane(batch, i)) continue;
                DamageInfo info = new DamageInfo(main);
                info.damageValue = CoopCombatRules.Clamp(batch.Value[i]);
                info.finalDamage = CoopCombatRules.Clamp(batch.Final[i]);
                info.crit = batch.Crit[i] > 0 ? 1 : 0;
                info.fromWeaponItemID = batch.Weapon[i];
                info.isExplosion = (batch.Flags[i] & ExplosionFlag) != 0;
                if ((batch.Flags[i] & RealDamageFlag) != 0) info.damageType = DamageTypes.realDamage;
                info.damagePoint = new Vector3(batch.X[i], batch.Y[i], batch.Z[i]);
                info.toDamageReceiver = who.mainDamageReceiver;
                for (int k = 0; k < m; k++)
                    if (batch.ElementAt[k] == i && Enum.IsDefined(typeof(ElementTypes), batch.ElementType[k]) && batch.ElementShare[k] > 0f
                        && CoopCombatRules.Sane(batch.ElementShare[k]))
                        info.AddElementFactor((ElementTypes)batch.ElementType[k], batch.ElementShare[k]);
                CoopCombat.RaiseHit(who.Health, info);
            }
        }

        private void ReceiveStrikes(BossRushCoopMessage message)
        {
            StruckBatch batch = message.Read<StruckBatch>();
            if (batch == null || !FromCurrentHost(message, batch.Run, batch.SceneToken, batch.Scene) || batch.Ai == null) return;
            int n = batch.Ai.Length;
            if (n == 0 || n > CoopCombatRules.MostStrikesPerFrame || !Sized(n, batch.Weapon, batch.Flags, batch.Flags)
                || !Sized(n, batch.Value, batch.Value, batch.X, batch.Y, batch.Z)) return;
            CharacterMainControl main = CharacterMainControl.Main;
            if (main == null || main.Health == null || main.Health.IsDead) return;
            for (int i = 0; i < n; i++)
            {
                CharacterMainControl by = BossRushCoop.FindAi(batch.Ai[i]);
                if (by == null || by.Health == null || by.Health.IsDead || !by.gameObject.activeInHierarchy
                    || !CoopCombatRules.Sane(batch.Value[i]) || !CoopCombatRules.Sane(batch.X[i]) || !CoopCombatRules.Sane(batch.Y[i])
                    || !CoopCombatRules.Sane(batch.Z[i]) || !Team.IsEnemy(main.Team, by.Team)) continue;
                DamageInfo info = new DamageInfo(by);
                info.damageValue = info.finalDamage = CoopCombatRules.Clamp(batch.Value[i]);
                info.crit = 0;
                info.fromWeaponItemID = batch.Weapon[i];
                info.isExplosion = (batch.Flags[i] & ExplosionFlag) != 0;
                if ((batch.Flags[i] & RealDamageFlag) != 0) info.damageType = DamageTypes.realDamage;
                info.damagePoint = new Vector3(batch.X[i], batch.Y[i], batch.Z[i]);
                info.toDamageReceiver = main.mainDamageReceiver;
                CoopCombat.RaiseStruck(main.Health, info);
            }
        }

        private static bool Sized(int n, int[] a, int[] b, int[] c)
        {
            return a != null && b != null && c != null && a.Length == n && b.Length == n && c.Length == n;
        }

        private static bool Sized(int n, float[] a, float[] b, float[] c, float[] d, float[] e)
        {
            return a != null && b != null && c != null && d != null && e != null
                && a.Length == n && b.Length == n && c.Length == n && d.Length == n && e.Length == n;
        }

        private static bool Sane(HitBatch batch, int i)
        {
            return CoopCombatRules.Sane(batch.Value[i]) && CoopCombatRules.Sane(batch.Final[i]) && CoopCombatRules.Sane(batch.X[i])
                && CoopCombatRules.Sane(batch.Y[i]) && CoopCombatRules.Sane(batch.Z[i]);
        }

        // ---------------- 清理 ----------------

        private void Forget(string player) { if (player != null) outboxes.Remove(player); }

        private void Clear() { outboxes.Clear(); dirty.Clear(); }

        public override void OnDestroy()
        {
            Listen(false);
            if (subscribed) { BossRushCoop.SessionChanged -= Clear; BossRushCoop.PlayerDisconnected -= Forget; subscribed = false; }
            if (hitSubscription != null) hitSubscription.Dispose();
            if (struckSubscription != null) struckSubscription.Dispose();
            hitSubscription = struckSubscription = null;
            Clear();
            if (active == this) active = null;
        }
    }

    /// <summary>抢在原生转发（High）之前看一眼攻击者；不带返回值、不改参数，别的前缀跳过原方法时也照跑。</summary>
    [HarmonyPatch(typeof(DamageReceiver), nameof(DamageReceiver.Hurt), new Type[] { typeof(DamageInfo) })]
    internal static class CoopCombatStruckPatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void Prefix(DamageReceiver __instance, DamageInfo damageInfo)
        { CoopCombatRuntimeModule.CaptureStruck(__instance, damageInfo); }
    }
}
