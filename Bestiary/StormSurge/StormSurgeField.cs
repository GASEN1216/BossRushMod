// ============================================================================
// StormSurgeField.cs - 岚潮在一趟出击里的落点：岚眼、岚晶簇、沾上岚染的原版敌人、岚化首领（BestiaryRaid 持有的普通 C# 对象）
// ============================================================================
// 2026-12-22 重新设计（owner：「很多人喷岚潮外溢……如果有必要允许你重新设计一下」）。原先岚潮后所有图、所有原版敌人都被抬血抬伤害，
//   玩家的老装备一夜之间打不动老图，换来的却是每只多一两颗岚晶。现在原来的小怪全部照旧，岚潮只占几处地方，想去才去：
//   岚眼      开图时按这会儿的天气从本趟兽窝里挑几处（晴约一处、雨雪约一半、暴风全部；StormSurgeRules.EyeCount / IsEye），
//             地图上单独标出来。这几处窝整窝岚染（StormSurgeVariants.Roll）。
//   岚晶簇    窝醒来以后，窝中心旁边长出两簇，按住敲碎：岚晶加本地岚染材料。窝打完、晶簇敲完，图钉才摘。
//   沾岚染    岚眼 40 m 内的原版敌人与 Mod 图守备队员也沾上（StormSurgeBuff.TryBuffGrunt），倒下必掉一颗岚晶；这处岚眼清干净以后不再沾。
//   岚化首领  雨雪、暴风天每趟至多一位：出击建立几秒后从在场的官方首领与 Mod 图具名首领里按种子挑，没有就给之后出生的第一位；跟着走的图钉，
//             倒下按加强后的生命补岚晶。
//   官方首领  其余在场的官方首领血 ×2（RaiseBosses，2026-12-23 owner 选），排在挑岚化首领之后，一只只加一次。
// 谁沾、谁当首领都从 BestiaryRoster 的只读名单里每秒看一遍（官方刷怪根与 Mod 图守备队都记在里面），不另开 Harmony 写入点。
// 只改这一只自己的属性，不碰共享 preset 与名字键：官方击杀任务照常计数。已经挨过打的不沾、不当首领，免得打到一半突然回满。
// 岚潮前（开图快照）每秒一次早返；模式占了图以后 BestiaryRaid 不再调 Tick。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormSurgeField : IDisposable
    {
        private sealed class Eye
        {
            internal int Den;
            /// <summary>晶簇摆完了（或者试够次数放弃了）。</summary>
            internal bool Planted;
            internal int Tries, Grown;
            internal readonly List<StormSurgeCluster> Clusters = new List<StormSurgeCluster>(StormSurgeRules.ClustersPerEye);
        }

        /// <summary>晶簇离窝中心的远近（米）、两簇之间至少隔多远、离玩家至少多远；一处岚眼最多试几个位置、每秒试几个。</summary>
        private const float ClusterNear = 3f, ClusterFar = 7f, ClusterGap = 4f, ClusterFromPlayer = 9f, ClusterRise = 1.5f;
        private const int ClusterTries = 32, ClusterTriesPerTick = 4;
        /// <summary>岚眼周围这么高差以内的才沾得上（隔一层楼的不算）。</summary>
        private const float EyeHeight = 8f;

        private readonly BestiaryRaid raid;
        private readonly BestiaryHabitats habitats;
        private readonly BestiaryRoster roster;
        private readonly BestiaryStormRatios ratios;
        private readonly int seed;
        private readonly float openedAt;
        private readonly List<Eye> eyes = new List<Eye>(4);
        /// <summary>沾上岚染的原版敌人 → 贴身雾（离远休眠时雾会自己收，醒了再挂）。</summary>
        private readonly Dictionary<CharacterMainControl, BestiaryFxStormTaint> tainted = new Dictionary<CharacterMainControl, BestiaryFxStormTaint>();
        /// <summary>血已经动过的官方首领（含这一趟的岚化首领），一只只加一次。</summary>
        private readonly HashSet<CharacterMainControl> raised = new HashSet<CharacterMainControl>();
        private readonly List<CharacterMainControl> headChoices = new List<CharacterMainControl>(8);
        private readonly StormSurgeCall call;
        private bool planned, headDue, disposed;
        private CharacterMainControl head;
        private int headCrystals;

        /// <summary>读数（RAID_CLOSE 与 F3）：岚眼处数、长出 / 敲掉的晶簇、沾过岚染的原版敌人、倒下几只、岚化首领。</summary>
        internal int EyeCount { get { return eyes.Count; } }
        internal int Grown, Struck, Tainted, TaintedDown, Raised;
        internal bool HeadPicked { get; private set; }
        internal bool HeadDown { get; private set; }
        internal bool HeadDue { get { return headDue; } }
        internal CharacterMainControl Head { get { return head; } }
        internal int HeadCrystals { get { return headCrystals; } }
        internal BestiaryWeather Weather { get; private set; }

        internal StormSurgeField(BestiaryRaid raid, BestiaryHabitats habitats, BestiaryRoster roster, BestiaryStormRatios ratios, int seed, float now)
        {
            this.raid = raid;
            this.habitats = habitats;
            this.roster = roster;
            this.ratios = ratios;
            this.seed = seed;
            openedAt = now;
            call = new StormSurgeCall(raid);
        }

        /// <summary>每秒（BestiaryRaid.Tick，模式没占图、主角在时）。</summary>
        internal void Tick(CharacterMainControl player, float now)
        {
            if (disposed || player == null || !StormSurgeState.AfterFlip) return;
            if (!planned) Plan();
            Vector3 at = player.transform.position;
            for (int i = 0; i < eyes.Count; i++) Tend(eyes[i], at);
            TaintNearby(player, at);
            if (headDue && !HeadPicked && now - openedAt >= StormSurgeRules.BossPickDelay) PickHead(player);
            if (now - openedAt >= StormSurgeRules.BossPickDelay) RaiseBosses();
            call.Tick(player, Quiet());
        }

        /// <summary>这一趟的岚眼与有没有岚化首领：按这会儿的天气定一次，之后变天不改。</summary>
        private void Plan()
        {
            planned = true;
            Weather = StormSurgeVariants.CurrentWeather();
            int count = StormSurgeRules.EyeCount(StormSurgeRules.StormChance(Weather, ratios), habitats.Count);
            for (int i = 0; i < habitats.Count; i++)
            {
                if (!StormSurgeRules.IsEye(i, habitats.Count, count, seed)) continue;
                habitats.MarkEye(i);
                eyes.Add(new Eye { Den = i });
            }
            headDue = StormSurgeRules.BossDue(true, Weather);
            Debug.Log(BestiaryData.LogPrefix + "STORM_FIELD weather=" + Weather + " eyes=" + eyes.Count + "/" + habitats.Count + " head=" + headDue);
        }

        // ---------------- 岚晶簇 ----------------

        private void Tend(Eye eye, Vector3 playerAt)
        {
            if (!eye.Planted && habitats.NestOf(eye.Den).Woken) Plant(eye, playerAt);
            habitats.HoldPin(eye.Den, Standing(eye) > 0);
        }

        private static int Standing(Eye eye)
        {
            int count = 0;
            for (int i = 0; i < eye.Clusters.Count; i++) if (eye.Clusters[i] != null && eye.Clusters[i].Standing) count++;
            return count;
        }

        /// <summary>这处岚眼还算不算数：窝没打完，或者还有晶簇立着。</summary>
        private bool Active(Eye eye)
        {
            return !habitats.NestOf(eye.Den).Cleared || Standing(eye) > 0;
        }

        /// <summary>已经清干净了一处岚眼：窝打完，长出来的晶簇也都敲掉了。</summary>
        private bool Quiet()
        {
            for (int i = 0; i < eyes.Count; i++) if (eyes[i].Planted && !Active(eyes[i])) return true;
            return false;
        }

        private void Plant(Eye eye, Vector3 playerAt)
        {
            Vector3 center = habitats.Center(eye.Den);
            for (int k = 0; k < ClusterTriesPerTick && !eye.Planted; k++)
            {
                int salt = 5003 + eye.Den * 997 + eye.Tries;
                if (eye.Tries++ >= ClusterTries) { eye.Planted = true; return; }
                float angle = StormSurgeRules.Roll(seed, salt) * Mathf.PI * 2f;
                float reach = Mathf.Lerp(ClusterNear, ClusterFar, StormSurgeRules.Roll(seed, salt + 71));
                Vector3 raw = center + new Vector3(Mathf.Sin(angle) * reach, 0f, Mathf.Cos(angle) * reach), spot;
                if (!TrySpot(eye, raw, center, playerAt, out spot)) continue;
                StormSurgeCluster cluster = StormSurgeCluster.Create(spot, StormSurgeRules.Roll(seed, salt + 143) * 360f, OnStruck);
                // 模型缺了就硬失败（Create 里记过严重日志），这一趟不再试。
                if (cluster == null) { eye.Planted = true; return; }
                eye.Clusters.Add(cluster);
                Grown++;
                if (++eye.Grown >= StormSurgeRules.ClustersPerEye) eye.Planted = true;
            }
        }

        /// <summary>晶簇落点：从窝中心真走得到、旁边没贴墙、和另一簇隔开、不长在玩家脚边，落在真实地面上。</summary>
        private static bool TrySpot(Eye eye, Vector3 raw, Vector3 center, Vector3 playerAt, out Vector3 spot)
        {
            if (!SpawnPositionHelper.TryResolveReachableFrom(raw, center, 1.2f, 0f, out spot)) return false;
            if (Mathf.Abs(spot.y - center.y) > ClusterRise || (spot - playerAt).sqrMagnitude < ClusterFromPlayer * ClusterFromPlayer) return false;
            for (int i = 0; i < eye.Clusters.Count; i++)
                if (eye.Clusters[i] != null && (eye.Clusters[i].transform.position - spot).sqrMagnitude < ClusterGap * ClusterGap) return false;
            RaycastHit ground;
            if (!Physics.Raycast(spot + Vector3.up * ClusterRise, Vector3.down, out ground, ClusterRise * 2f,
                    GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return false;
            spot = ground.point;
            if (Physics.CheckSphere(spot + Vector3.up * 1.3f, 1.1f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) return false;
            return FieldAdventureRoute.IsWalkable(center, spot);
        }

        /// <summary>敲碎一簇：岚晶与本地岚染材料落在脚边。</summary>
        private void OnStruck(StormSurgeCluster cluster)
        {
            if (disposed || cluster == null) return;
            Struck++;
            CharacterMainControl player = CharacterMainControl.Main;
            Vector3 at = cluster.transform.position;
            Vector3 toward = player != null ? player.transform.position - at : Vector3.forward;
            toward.y = 0f;
            Vector3 drop = at + toward.normalized * 1.2f + Vector3.up * 0.4f;
            BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, StormSurgeRules.ClusterCrystals, drop);
            int biome = BestiaryRedMoon.DropBiome;
            if (biome >= 0) BestiaryDrops.DropStack(BestiaryItemIds.StormMaterial(biome), StormSurgeRules.ClusterMaterials, drop);
            BestiaryHitFeel.Play(BestiaryHitScene.WorldNodes, BestiaryHitTier.Heavy, at + Vector3.up * 0.7f, -toward.normalized,
                BestiaryHitMaterial.Electric, null, null, null);
        }

        // ---------------- 岚眼附近的原版敌人与守备队员 ----------------

        private void TaintNearby(CharacterMainControl player, Vector3 playerAt)
        {
            float strength = StormSurgeBuff.Strength();
            List<CharacterMainControl> officials = roster.Officials;
            float sleep = BestiaryRoster.SleepRadius();
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                if (c == null || c.Health == null || c.Health.IsDead || !BestiaryRoster.Awake(c, playerAt, sleep)) continue;
                BestiaryFxStormTaint fx;
                if (tainted.TryGetValue(c, out fx))
                {
                    if (fx == null || fx.Target != c.transform) tainted[c] = BestiaryFxStormTaint.Attach(c.transform, player.transform);
                    continue;
                }
                if (!(strength > 0f) || !InActiveEye(c.transform.position) || !Untouched(c) || !StormSurgeBuff.IsGuard(c)) continue;
                // 写没写全都只写一次：失败时加强处已经记过警告，重来会把已经写上的那几样再乘一遍。
                StormSurgeBuff.TryBuffGrunt(c, strength);
                tainted.Add(c, BestiaryFxStormTaint.Attach(c.transform, player.transform));
                Tainted++;
            }
        }

        private bool InActiveEye(Vector3 p)
        {
            for (int i = 0; i < eyes.Count; i++)
            {
                Vector3 c = habitats.Center(eyes[i].Den);
                if (Mathf.Abs(p.y - c.y) < EyeHeight && BestiaryHabitatRules.Within(p.x - c.x, p.z - c.z, StormSurgeRules.EyeRadius)
                    && Active(eyes[i])) return true;
            }
            return false;
        }

        /// <summary>还没挨过打（生命是满的）。</summary>
        private static bool Untouched(CharacterMainControl c)
        {
            return c.Health.CurrentHealth >= c.Health.MaxHealth * 0.99f;
        }

        // ---------------- 岚化首领 ----------------

        private void PickHead(CharacterMainControl player)
        {
            float strength = StormSurgeBuff.Strength();
            if (!(strength > 0f)) return;
            headChoices.Clear();
            List<CharacterMainControl> officials = roster.Officials;
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                if (c != null && c.Health != null && !c.Health.IsDead && StormSurgeBuff.IsHead(c) && Untouched(c)) headChoices.Add(c);
            }
            if (headChoices.Count == 0) return;
            CharacterMainControl chosen = headChoices[Mathf.Min(headChoices.Count - 1, (int)(StormSurgeRules.Roll(seed, 4211) * headChoices.Count))];
            headChoices.Clear();
            HeadPicked = true;
            raised.Add(chosen);
            float before = StormSurgeBuff.BaseValueOf(chosen, StormSurgeBuff.StatHealth);
            if (!StormSurgeBuff.TryBuffHead(chosen, strength)) return;
            head = chosen;
            float after = StormSurgeBuff.BaseValueOf(chosen, StormSurgeBuff.StatHealth);
            headCrystals = BestiaryDropRules.StormedBossCrystals(after, chosen.Health.BodyArmor, NativeLootValue(chosen));
            BestiaryFxStormAura.Attach(chosen.transform, player.transform, 1.3f, () => chosen == null || chosen.Health == null || chosen.Health.IsDead);
            StormHeadGale.Attach(chosen, strength);
            raid.Pins.PinOn(chosen, chosen.gameObject.scene.buildIndex, BestiaryLocalization.PinStormHead, BestiaryPinStyle.Storm);
            Debug.Log(BestiaryData.LogPrefix + "STORM_HEAD " + chosen.characterPreset.nameKey + " life=" + before.ToString("0") + "->" + after.ToString("0")
                + " crystals=" + headCrystals);
        }

        /// <summary>其余官方首领血 ×2。排在 PickHead 后面：岚化首领按原来的血算，不会乘两遍。</summary>
        private void RaiseBosses()
        {
            float strength = StormSurgeBuff.Strength();
            if (!(strength > 0f)) return;
            List<CharacterMainControl> officials = roster.Officials;
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                if (c == null || raised.Contains(c) || c.Health == null || c.Health.IsDead || !StormSurgeBuff.IsOfficialBoss(c) || !Untouched(c)) continue;
                raised.Add(c);
                if (StormSurgeBuff.TryRaiseBoss(c, strength)) Raised++;
            }
        }

        // 官方尸体箱收角色槽位和背包。这里读官方刚配好的物品价值，先于击杀加奖与交战消耗。
        private static float NativeLootValue(CharacterMainControl c)
        {
            Item root = c.CharacterItem;
            if (root == null || !c.dropBoxOnDead) return 0f;
            float value = 0f;
            if (root.Slots != null)
                foreach (Slot slot in root.Slots) value += NativeRewardValue(slot != null ? slot.Content : null);
            if (root.Inventory != null)
                foreach (Item item in root.Inventory) value += NativeRewardValue(item);
            return value;
        }

        private static int NativeRewardValue(Item item)
        {
            if (item == null || BossRushDynamicItemRegistry.IsBossRushDynamicItemType(item.TypeID)
                || item.Tags.Contains(GameplayDataSettings.Tags.DestroyOnLootBox)) return 0;
            return Math.Max(0, item.GetTotalRawValue());
        }

        // ---------------- 倒下（官方 OnDead 前缀经 StormSurgeRuntime.OnCharacterDead 转来，谁打倒的都掉） ----------------

        internal void OnDown(CharacterMainControl c)
        {
            if (disposed || c == null) return;
            if (ReferenceEquals(c, head))
            {
                head = null;
                HeadDown = true;
                if (headCrystals > 0) BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, headCrystals, c.transform.position);
                return;
            }
            BestiaryFxStormTaint fx;
            if (!tainted.TryGetValue(c, out fx)) return;
            tainted.Remove(c);
            TaintedDown++;
            if (fx != null && fx.Target == c.transform) fx.Release(c.transform);
            BestiaryDrops.Grant(new BestiaryDropContext { Source = BestiaryDropSource.StormGuard, Biome = -1, AfterFlip = true }, c.transform.position);
        }

        internal bool IsTainted(CharacterMainControl c) { return c != null && tainted.ContainsKey(c); }

        internal string Summary()
        {
            return " stormEyes=" + eyes.Count + " clusters=" + Struck + "/" + Grown + " stormGuards=" + TaintedDown + "/" + Tainted
                + " stormHead=" + (!headDue ? "none" : HeadDown ? "down" : HeadPicked ? "alive" : "waiting") + " stormBosses=" + Raised + call.Summary();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            call.Dispose();
            for (int i = 0; i < eyes.Count; i++)
                for (int k = 0; k < eyes[i].Clusters.Count; k++)
                    if (eyes[i].Clusters[k] != null) UnityEngine.Object.Destroy(eyes[i].Clusters[k].gameObject);
            eyes.Clear();
            tainted.Clear();
            headChoices.Clear();
            raised.Clear();
            head = null;
        }
    }
}
