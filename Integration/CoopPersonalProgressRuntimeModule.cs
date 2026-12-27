using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>权威战斗事实定向结算到击杀者的个人服务；不传输个人存档。承伤与死亡各端自己记（DailyReportStatsCollector）。</summary>
    internal sealed class CoopPersonalProgressRuntimeModule : BossRushRuntimeModuleBase
    {
        [Serializable] internal sealed class Report { public int Kills, BossKills; public float Dealt, Peak; }
        [Serializable] internal sealed class Kill { public string Key, Mode, Scene; public float Seconds; public long Ticks; }
        [Serializable] internal sealed class BeastKill { public string Id; public bool Storm; }
        /// <summary>零散的个人事实：Kind 见 FactQuestBoss / FactDescendantSlain，Value 只有委托 Boss 用（NpcQuestBoss）。</summary>
        [Serializable] internal sealed class Fact { public int Kind, Value; }
        internal const int FactQuestBoss = 1, FactDescendantSlain = 2;
        private const int MostReportKills = 4096;
        [Serializable] private sealed class GardenEligibility { public string Run, Asset; public bool Unlocked; }
        private sealed class Bucket { internal string Id, Asset; internal int Kills, BossKills; internal float Dealt, Peak; }
        private readonly System.Collections.Generic.List<Bucket> buckets = new System.Collections.Generic.List<Bucket>();
        private CoopPersonalDelivery<Report> reports;
        private CoopPersonalDelivery<Kill> codex;
        private CoopPersonalDelivery<BeastKill> beasts;
        private CoopPersonalDelivery<Fact> facts;
        // 房主：这个房间里队友打倒过、没进房主自己账的百兽志首杀键（掉落的「第一次打倒」补判用）。换房间清空。
        private readonly System.Collections.Generic.HashSet<string> teamBeasts = new System.Collections.Generic.HashSet<string>(StringComparer.Ordinal);
        private const int MostTeamBeasts = 512;
        private CoopWaylayerEscrow waylayer;
        private float timer;
        private float gardenTimer;
        private IDisposable gardenSubscription;
        private readonly System.Collections.Generic.Dictionary<string, GardenEligibility> gardens = new System.Collections.Generic.Dictionary<string, GardenEligibility>(StringComparer.Ordinal);
        private string gardenRun;
        private string statsRun;
        private long sequence;
        private int generation = -1;
        internal static CoopPersonalProgressRuntimeModule Current { get; private set; }
        public override string ModuleName { get { return "CoopPersonalProgress"; } }
        public override void OnAwake(ModBehaviour owner)
        {
            Current = this;
            statsRun = BossRushCoop.RunId;
            reports = new CoopPersonalDelivery<Report>("daily", ApplyReport);
            codex = new CoopPersonalDelivery<Kill>("codex", ApplyKill);
            beasts = new CoopPersonalDelivery<BeastKill>("bestiary", ApplyBeastKill);
            facts = new CoopPersonalDelivery<Fact>("fact", ApplyFact);
            waylayer = new CoopWaylayerEscrow();
            gardenSubscription = BossRushCoop.Register("personal.garden.eligibility", OnGardenEligibility);
        }
        internal static bool AnyGardenUnlocked
        {
            get
            {
                if (BackMountainUnlocks.IsFacilityUnlocked(BackMountainFacility.Garden)) return true;
                if (Current == null || !BossRushCoop.IsHost) return false;
                foreach (BossRushCoopPlayer player in BossRushCoop.Players)
                { GardenEligibility state; if (player.IsConnected && Current.gardens.TryGetValue(player.Id, out state) && state.Asset == player.AssetId && state.Unlocked) return true; }
                return false;
            }
        }
        private void OnGardenEligibility(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsHost) return;
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(message.SenderId);
            if (player == null || !player.IsConnected) return;
            GardenEligibility state = message.Read<GardenEligibility>();
            if (state != null && state.Run == BossRushCoop.RunId && !string.IsNullOrEmpty(state.Asset) && state.Asset == player.AssetId)
                gardens[message.SenderId] = state;
        }
        private void RefreshStatsSession()
        {
            if (statsRun == BossRushCoop.RunId) return;
            statsRun = BossRushCoop.RunId;
            buckets.Clear();
            teamBeasts.Clear();
        }
        private Bucket Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            RefreshStatsSession();
            BossRushCoopPlayer player = BossRushCoop.FindPlayer(id);
            if (player == null || string.IsNullOrEmpty(player.AssetId)) return null;
            foreach (Bucket bucket in buckets) if (bucket.Id == id && bucket.Asset == player.AssetId) return bucket;
            var created = new Bucket { Id = id, Asset = player.AssetId };
            buckets.Add(created);
            return created;
        }
        internal static void Hurt(Health target, DamageInfo info)
        {
            if (Current == null || !BossRushCoop.IsHost || target == null) return;
            float damage = info.finalDamage;
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage) || ModBehaviour.IsModeHRunInProgressSafe()) return;
            CharacterMainControl victim = target.TryGetCharacter();
            // 玩家挨打由他自己的机器记：房主这边队友的代理角色收不到 Health.OnHurt，本机主角在采集器里直接记。
            if (!string.IsNullOrEmpty(BossRushCoop.GetPlayerId(victim))) return;
            if (victim == null || info.fromCharacter == null || !Team.IsEnemy(info.fromCharacter.Team, victim.Team)) return;
            Bucket dealt = Current.Get(BossRushCoop.GetPlayerId(info.fromCharacter));
            if (dealt != null) { dealt.Dealt += damage; dealt.Peak = Mathf.Max(dealt.Peak, damage); }
        }
        internal static void Dead(Health target, DamageInfo info)
        {
            if (Current == null || !BossRushCoop.IsHost || target == null || ModBehaviour.IsModeHRunInProgressSafe()) return;
            CharacterMainControl victim = target.TryGetCharacter();
            if (!string.IsNullOrEmpty(BossRushCoop.GetPlayerId(victim))) return;
            if (victim == null || info.fromCharacter == null || !Team.IsEnemy(info.fromCharacter.Team, victim.Team)) return;
            Bucket killer = Current.Get(BossRushCoop.GetPlayerId(info.fromCharacter));
            if (killer != null) { killer.Kills++; if (victim.isBossCharacter) killer.BossKills++; }
        }
        internal static void CodexKill(string player, string key, float seconds, string mode, string scene)
        {
            if (Current != null && BossRushCoop.IsHost) Current.codex.Deliver(player,
                "kill:" + (++Current.sequence), new Kill { Key = key, Seconds = seconds, Mode = mode, Scene = scene, Ticks = DateTime.UtcNow.Ticks });
        }
        /// <summary>房主把一只百兽志击杀送给打倒或打中过它的队友，由他自己的存档记（CoopBestiaryKills.Settle 调）。</summary>
        internal static void BestiaryKill(string player, string id, bool storm)
        {
            if (Current != null && BossRushCoop.IsHost) Current.beasts.Deliver(player, "beast:" + (++Current.sequence), new BeastKill { Id = id, Storm = storm });
        }
        /// <summary>房主把「你打倒了这只 Boss」送给那位玩家，由他自己的委托存档记（NpcQuestRuntimeModule.ApplyCoopKill）。</summary>
        internal static void QuestBossKill(string player, NpcQuestBoss boss)
        {
            if (Current != null && BossRushCoop.IsHost && boss != NpcQuestBoss.None) Current.facts.Deliver(player,
                "quest:" + (++Current.sequence), new Fact { Kind = FactQuestBoss, Value = (int)boss });
        }
        /// <summary>房主：地图里的龙裔遗族倒了，在线的队友各记一份「打倒过」（单机口径就不看是谁打的）。</summary>
        internal static void DescendantSlain()
        {
            if (Current == null || !BossRushCoop.IsHost) return;
            foreach (BossRushCoopPlayer player in BossRushCoop.Players)
                if (!player.IsLocal && player.IsConnected)
                    Current.facts.Deliver(player.Id, "descendant:" + (++Current.sequence), new Fact { Kind = FactDescendantSlain });
        }
        internal static void BestiaryTeamDown(string key)
        {
            if (Current == null || !BossRushCoop.IsHost || string.IsNullOrEmpty(key)) return;
            Current.RefreshStatsSession();
            if (Current.teamBeasts.Count < MostTeamBeasts) Current.teamBeasts.Add(key);
        }
        internal static bool BestiaryTeamDowned(string key)
        {
            if (Current == null || Current.teamBeasts.Count == 0 || !BossRushCoop.IsHost || string.IsNullOrEmpty(key)) return false;
            Current.RefreshStatsSession();
            return Current.teamBeasts.Contains(key);
        }
        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (waylayer != null) waylayer.Tick(unscaledDeltaTime);
            if (!BossRushCoop.IsConnected) return;
            RefreshStatsSession();
            if (gardenRun != BossRushCoop.RunId) { gardenRun = BossRushCoop.RunId; gardens.Clear(); gardenTimer = 0f; }
            if (BossRushCoop.IsClient && (gardenTimer -= unscaledDeltaTime) <= 0f)
            { gardenTimer = 1f; BossRushCoop.SendToHost("personal.garden.eligibility", new GardenEligibility
                { Run = BossRushCoop.RunId, Asset = BossRushCoop.LocalAssetId, Unlocked = BackMountainUnlocks.IsFacilityUnlocked(BackMountainFacility.Garden) }); }
            reports.Tick(unscaledDeltaTime); codex.Tick(unscaledDeltaTime); beasts.Tick(unscaledDeltaTime); facts.Tick(unscaledDeltaTime);
            if (generation != BossRushCoop.SceneGeneration)
            {
                generation = BossRushCoop.SceneGeneration;
                // 场景结束时已有结算包由个人递送服务处理；不保留上一张图角色的热路径槽位。
                Flush();
            }
            if (!BossRushCoop.IsHost || (timer -= unscaledDeltaTime) > 0f) return;
            timer = 0.25f; Flush();
        }
        private void Flush()
        {
            if (!BossRushCoop.IsHost) return;
            foreach (Bucket bucket in buckets)
            {
                if (bucket.Id == null || (bucket.Kills == 0 && bucket.Dealt == 0f)) continue;
                // 上一张还没确认就先攒着，每人最多一张在途：对方一直收不下时不越积越多、每秒整批重发。
                if (reports.HasPendingDeliveries && reports.HasPendingForPlayers(new[] { bucket.Id })) continue;
                Report report = new Report { Kills = Math.Min(bucket.Kills, MostReportKills), BossKills = Math.Min(bucket.BossKills, MostReportKills),
                    Dealt = bucket.Dealt, Peak = bucket.Peak };
                if (!reports.Deliver(bucket.Id, "stats:" + (++sequence), report, bucket.Asset)) continue;
                bucket.Kills = bucket.BossKills = 0; bucket.Dealt = bucket.Peak = 0f;
            }
            buckets.RemoveAll(bucket => bucket.Kills == 0 && bucket.Dealt == 0f);
        }
        private static bool ApplyReport(Report data)
        {
            // 返回 true 就是这张处理完了。写不了的档与单机一个口径：不记，也不让房主一直重发；只有日报还没启动时才等下一次。
            if (DailyReportPersistence.HasWriteBarrier || DailyReportPersistence.IsStoreFaulted) return true;
            if (!DailyReportStatsCollector.IsSubscribed) return false;
            if (data.Kills < 0 || data.Kills > MostReportKills || data.BossKills < 0 || data.BossKills > data.Kills) return true;
            for (int i = 0; i < data.Kills; i++) DailyReportService.ReportKill(i < data.BossKills);
            if (data.Dealt > 0f) DailyReportService.ReportCoopDamageDealt(data.Dealt, data.Peak);
            return true;
        }
        private static bool ApplyFact(Fact data)
        {
            if (data.Kind == FactQuestBoss) return NpcQuestRuntimeModule.ApplyCoopKill((NpcQuestBoss)data.Value);
            if (data.Kind == FactDescendantSlain) return CoopBestiaryKills.ApplyDescendantSlain();
            return true;
        }
        private static bool ApplyKill(Kill data) { return CodexKillCollector.ApplyCoopKill(data.Key, data.Seconds, data.Mode, data.Scene, data.Ticks); }
        private static bool ApplyBeastKill(BeastKill data) { return CoopBestiaryKills.Apply(data.Id, data.Storm); }
        public override void OnDestroy()
        {
            if (waylayer != null) waylayer.Dispose(); waylayer = null;
            if (reports != null) reports.Dispose(); if (codex != null) codex.Dispose(); if (beasts != null) beasts.Dispose(); if (facts != null) facts.Dispose();
            if (gardenSubscription != null) gardenSubscription.Dispose(); gardenSubscription = null; gardens.Clear(); buckets.Clear();
            reports = null; codex = null; beasts = null; facts = null; teamBeasts.Clear();
            if (ReferenceEquals(Current, this)) Current = null;
        }
    }
}
