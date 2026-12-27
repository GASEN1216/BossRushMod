// ============================================================================
// CoopEnemyExp.cs - 联机：把敌人的经验、名字、岚化标记告诉客机
// ============================================================================
// 客机打倒敌人的经验由原生联机模组发：它读复刻角色物品上的 Exp。这个数它是从客机本机找到的预设里抄来的，
// 本 Mod 的敌人用房主运行时克隆的预设，客机找不到，抄不成就是 0；岚化首领翻倍的经验也只写在房主那只身上。
// 这里由房主按联机编号把真正的数发过去，客机写到复刻的角色物品上。经验仍由原生按击杀归属发一次，这里不发经验。
// 同一张表顺带两样只有房主有的东西：名字与图标（CoopReplicaPreset），岚染的贴身雾、岚化的光环。
// 只发客机自己算不对的那几只。房主每半秒看一遍，有变化就发，没变化隔两秒重发一次，晚进来的人也能补上。
// 单机每帧只有一次比较。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal sealed class CoopEnemyExpRuntimeModule : BossRushRuntimeModuleBase
    {
        private const string Topic = "enemy.card", ExpKey = "Exp";
        private const int MostRows = 1024, MostExp = 10000000, NoLook = 0, Taint = 1, Aura = 2;
        private const float Every = 0.5f, ResendEvery = 2f;

        /// <summary>房主发的整张表：几只敌人各自的编号、经验、标记（0 无、1 雾、2 光环）与光环大小、名片。NameAt 指向 Names，-1 表示没有名片。</summary>
        [Serializable] private sealed class Table
        {
            public string Run, SceneToken; public int Scene;
            public int[] Ai, Exp, Look, NameAt, Icon, Flags, Side;
            public float[] Size;
            public string[] Names;
        }
        private struct Row
        {
            internal int Ai, Exp, Look; internal float Size; internal CoopReplicaCard Card;
            internal bool Same(Row other)
            {
                return Ai == other.Ai && Exp == other.Exp && Look == other.Look && Size == other.Size && Card.Same(other.Card);
            }
        }
        /// <summary>客机：挂在一只复刻上的雾或光环。</summary>
        private sealed class Worn
        {
            internal CharacterMainControl Who; internal Transform At; internal int Look; internal bool Failed;
            internal BestiaryFxStormTaint Mist; internal BestiaryFxStormAura Halo;
        }

        private readonly Dictionary<int, CharacterMainControl> actors = new Dictionary<int, CharacterMainControl>();
        private List<Row> rows = new List<Row>(64), sent = new List<Row>(64);
        private readonly Dictionary<int, Row> table = new Dictionary<int, Row>();
        private readonly Dictionary<int, Worn> worn = new Dictionary<int, Worn>();
        private readonly List<int> gone = new List<int>(16);
        private readonly CoopReplicaPreset presets = new CoopReplicaPreset();
        private IDisposable subscription;
        private string run, token;
        private int scene = -1;
        private float nextTick, nextSend;
        private bool subscribed;

        public override string ModuleName { get { return "CoopEnemyExp"; } }

        public override void OnAwake(ModBehaviour owner)
        {
            subscription = BossRushCoop.Register(Topic, Receive);
            if (!subscribed) { BossRushCoop.AiSpawned += OnAiSpawned; subscribed = true; }
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            if (!BossRushCoop.IsConnected) { if (run != null) Clear(); return; }
            Bind();
            float now = Time.unscaledTime;
            if (now < nextTick || !BossRushCoop.HasBoundScene || string.IsNullOrEmpty(token)) return;
            nextTick = now + Every;
            if (BossRushCoop.IsHost) Publish(now); else ApplyAll();
        }

        /// <summary>
        /// 换房间、换图之后，上一张图的全部作废。敌人名单只跟着房间与代次清：联机编号表也在那一刻清空，敌人会重新报到；
        /// 场景标记单独变的时候编号表没清，名单跟着清掉就再也补不回来。
        /// </summary>
        private void Bind()
        {
            bool here = scene == BossRushCoop.SceneGeneration && string.Equals(run, BossRushCoop.RunId, StringComparison.Ordinal);
            if (here && string.Equals(token, BossRushCoop.SceneToken, StringComparison.Ordinal)) return;
            if (!here) actors.Clear();
            ClearTables();
            run = BossRushCoop.RunId ?? string.Empty; token = BossRushCoop.SceneToken; scene = BossRushCoop.SceneGeneration;
        }

        private void OnAiSpawned(int id, CharacterMainControl who)
        {
            if (id == 0 || who == null || !BossRushCoop.IsConnected) return;
            Bind();
            if (BossRushCoop.IsHost) { actors[id] = who; return; }
            Row row;
            if (table.TryGetValue(id, out row)) Apply(row, who);
        }

        // ---------------- 房主：看一遍，有变化就发 ----------------

        private void Publish(float now)
        {
            rows.Clear(); gone.Clear();
            foreach (KeyValuePair<int, CharacterMainControl> pair in actors)
            {
                if (pair.Value == null) { gone.Add(pair.Key); continue; }
                if (rows.Count >= MostRows) continue;
                try
                {
                    Row row;
                    if (Describe(pair.Key, pair.Value, out row)) rows.Add(row);
                }
                catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 读敌人经验与名字失败: " + e.Message); }
            }
            for (int i = 0; i < gone.Count; i++) actors.Remove(gone[i]);
            bool same = rows.Count == sent.Count;
            for (int i = 0; same && i < rows.Count; i++) same = rows[i].Same(sent[i]);
            if (same && (rows.Count == 0 || now < nextSend)) return;
            nextSend = now + ResendEvery;
            BossRushCoop.Broadcast(Topic, Pack());
            List<Row> spare = sent; sent = rows; rows = spare;
        }

        /// <summary>客机自己算得对的（官方预设、经验没改过、没有标记）不发，返回 false。</summary>
        private static bool Describe(int id, CharacterMainControl who, out Row row)
        {
            row = new Row { Ai = id };
            Item item = who.CharacterItem;
            if (item == null) return false;
            CharacterRandomPreset preset = who.characterPreset;
            row.Exp = Mathf.Clamp(item.GetInt(ExpKey, 0), 0, MostExp);
            row.Card = CoopReplicaPreset.Read(who);
            row.Size = BestiaryFxStormAura.SizeOn(who.transform);
            row.Look = row.Size > 0f ? Aura : BestiaryFxStormTaint.WornBy(who.transform) ? Taint : NoLook;
            // 编号为负的预设是运行时克隆出来的，客机找不到同名的
            return preset == null || preset.GetInstanceID() < 0 || preset.exp != row.Exp || row.Look != NoLook || row.Card.Key != null;
        }

        private Table Pack()
        {
            int n = rows.Count;
            var names = new List<string>(8);
            var pack = new Table { Run = run, SceneToken = token, Scene = scene, Ai = new int[n], Exp = new int[n], Look = new int[n], NameAt = new int[n],
                Icon = new int[n], Flags = new int[n], Side = new int[n], Size = new float[n] };
            for (int i = 0; i < n; i++)
            {
                Row row = rows[i];
                pack.Ai[i] = row.Ai; pack.Exp[i] = row.Exp; pack.Look[i] = row.Look; pack.Size[i] = row.Size;
                pack.Icon[i] = row.Card.CharacterIconType; pack.Flags[i] = row.Card.Flags; pack.Side[i] = row.Card.Side;
                int at = -1;
                if (row.Card.Key != null)
                {
                    at = names.IndexOf(row.Card.Key);
                    if (at < 0) { at = names.Count; names.Add(row.Card.Key); }
                }
                pack.NameAt[i] = at;
            }
            pack.Names = names.ToArray();
            return pack;
        }

        // ---------------- 客机：记下整张表，写到复刻上 ----------------

        private void Receive(BossRushCoopMessage message)
        {
            if (!BossRushCoop.IsClient || !BossRushCoop.HasBoundScene || !message.IsFromHost) return;
            Table pack = message.Read<Table>();
            if (pack == null || pack.Scene != BossRushCoop.SceneGeneration || string.IsNullOrEmpty(pack.SceneToken)
                || !string.Equals(pack.Run, BossRushCoop.RunId, StringComparison.Ordinal)
                || !string.Equals(pack.SceneToken, BossRushCoop.SceneToken, StringComparison.Ordinal)
                || pack.Ai == null || pack.Exp == null || pack.Look == null || pack.NameAt == null || pack.Icon == null
                || pack.Flags == null || pack.Side == null || pack.Size == null || pack.Names == null) return;
            int n = pack.Ai.Length;
            if (n > MostRows || pack.Exp.Length != n || pack.Look.Length != n || pack.NameAt.Length != n || pack.Icon.Length != n
                || pack.Flags.Length != n || pack.Side.Length != n || pack.Size.Length != n || pack.Names.Length > n) return;
            Bind();
            table.Clear();
            for (int i = 0; i < n; i++)
            {
                if (pack.Ai[i] == 0) continue;
                var row = new Row { Ai = pack.Ai[i], Exp = Mathf.Clamp(pack.Exp[i], 0, MostExp),
                    Look = pack.Look[i] == Taint || pack.Look[i] == Aura ? pack.Look[i] : NoLook, Size = Mathf.Clamp(pack.Size[i], 0.8f, 3f) };
                int at = pack.NameAt[i];
                if (at >= 0 && at < pack.Names.Length)
                {
                    var card = new CoopReplicaCard { Key = pack.Names[at], CharacterIconType = pack.Icon[i], Flags = pack.Flags[i], Side = pack.Side[i] };
                    if (CoopReplicaPreset.Valid(card)) row.Card = card;
                }
                table[row.Ai] = row;
            }
            ApplyAll();
        }

        private void ApplyAll()
        {
            if (worn.Count > 0)
            {
                gone.Clear();
                foreach (int id in worn.Keys)
                {
                    Row row;
                    if (!table.TryGetValue(id, out row) || row.Look == NoLook) gone.Add(id);
                }
                for (int i = 0; i < gone.Count; i++) { TakeOff(worn[gone[i]]); worn.Remove(gone[i]); }
            }
            foreach (Row row in table.Values)
            {
                CharacterMainControl who = BossRushCoop.FindAi(row.Ai);
                if (who != null) Apply(row, who);
            }
        }

        /// <summary>可以反复做：已经一样的不再写。复刻走远会被原生收掉、走近重建，靠每半秒这一遍补上。</summary>
        private void Apply(Row row, CharacterMainControl who)
        {
            try
            {
                Item item = who.CharacterItem;
                if (item != null && item.GetInt(ExpKey, 0) != row.Exp) item.SetInt(ExpKey, row.Exp, true);
                if (presets.Apply(who, row.Card)) ArenaTrialsHealthBarName.Refresh(who.Health);
                Wear(row, who);
            }
            catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 给复刻补经验与名字失败: " + e.Message); }
        }

        private void Wear(Row row, CharacterMainControl who)
        {
            if (row.Look == NoLook) return;
            Worn state;
            if (worn.TryGetValue(row.Ai, out state) && (!ReferenceEquals(state.Who, who) || state.Look != row.Look))
            { TakeOff(state); worn.Remove(row.Ai); state = null; }
            if (state == null) worn[row.Ai] = state = new Worn { Who = who, At = who.transform, Look = row.Look };
            if (state.Failed || !who.gameObject.activeInHierarchy || who.Health == null || who.Health.IsDead) return;
            CharacterMainControl main = CharacterMainControl.Main;
            Transform ear = main != null ? main.transform : null;
            if (row.Look == Taint)
            {
                // 雾自己不去重：还跟着这一只就不重挂。它停用过一次会自己收掉，那时 Target 为空，再挂一份
                if (state.Mist != null && ReferenceEquals(state.Mist.Target, state.At)) return;
                state.Mist = BestiaryFxStormTaint.Attach(state.At, ear);
                state.Failed = state.Mist == null;
            }
            else
            {
                if (state.Halo != null && ReferenceEquals(state.Halo.Target, state.At)) return;
                state.Halo = BestiaryFxStormAura.Attach(state.At, ear, row.Size, null);
                state.Failed = state.Halo == null;
            }
        }

        private static void TakeOff(Worn state)
        {
            try
            {
                if (state.Mist != null) state.Mist.Release(state.At);
                if (state.Halo != null) state.Halo.Release();
            }
            catch (Exception e) { ModBehaviour.DevLog("[BossRush Coop] [WARNING] 收复刻上的岚染标记失败: " + e.Message); }
        }

        // ---------------- 清理 ----------------

        private void ClearTables()
        {
            foreach (Worn state in worn.Values) TakeOff(state);
            worn.Clear(); table.Clear(); rows.Clear(); sent.Clear(); gone.Clear();
            presets.Clear();
            nextTick = nextSend = 0f;
        }

        private void Clear()
        {
            ClearTables();
            actors.Clear();
            run = token = null; scene = -1;
        }

        public override void OnDestroy()
        {
            if (subscribed) { BossRushCoop.AiSpawned -= OnAiSpawned; subscribed = false; }
            if (subscription != null) subscription.Dispose();
            subscription = null;
            Clear();
        }
    }
}
