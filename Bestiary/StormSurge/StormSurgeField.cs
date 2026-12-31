// 每趟出击保留固定岚眼和巢穴主，另有一至两只移动的风眼。
// 接触后只改这只角色的物品。离开十秒按当时的血量占比撤销，切图、死亡或模式接管时清退。
// 普通官方首领的岚潮常驻生命单独记账，避免再变成岚化首领时叠乘。
// 只读 BestiaryRoster 及百兽志活动名单，不另行搜索场景。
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

        // 只记录本次风眼实际写入的增量，离开十秒后撤回。敌人掉血、别的系统新叠的倍率均保留。
        private sealed class Exposure
        {
            private struct Stats
            {
                internal float Life, Gun, Melee;
                internal int Experience;
                internal Stats(CharacterMainControl c)
                {
                    Life = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);
                    Gun = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatGun);
                    Melee = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatMelee);
                    Experience = c.CharacterItem.GetInt(StormSurgeBuff.ExpKey, 0);
                }
            }
            internal readonly CharacterMainControl Target;
            private readonly Item item;
            private readonly Stats before;
            private Stats after;
            private readonly float start;
            private readonly BestiaryMember creature;
            internal float Left = -1f;
            internal StormHeadGale Gale;
            internal BestiaryFxStormAura Aura;
            internal Action ReleasePace;

            internal Exposure(CharacterMainControl c, BestiaryMember member = null)
            {
                Target = c;
                creature = member;
                item = c.CharacterItem;
                before = new Stats(c);
                start = StormEyeRules.HealthFraction(c.Health.CurrentHealth, c.Health.MaxHealth);
            }

            internal void Applied()
            {
                after = new Stats(Target);
                if (Target.Health != null && !Target.Health.IsDead && start > 0f)
                    Target.Health.SetHealth(start * Target.Health.MaxHealth);
            }

            private void Restore(string name, float oldValue, float written)
            {
                if (oldValue == written) return;
                Stat stat = item.GetStat(name.GetHashCode());
                if (stat != null) stat.BaseValue = StormEyeRules.Undo(stat.BaseValue, oldValue, written);
            }

            internal void Release()
            {
                if (Aura != null) Aura.Release();
                if (Gale != null) UnityEngine.Object.Destroy(Gale);
                if (ReleasePace != null) ReleasePace();
                if (Target == null || item == null || Target.CharacterItem != item) return;
                if (creature != null)
                {
                    creature.InPassingStorm = false;
                    creature.Storm = false;
                    creature.StormMight = 0f;
                    creature.StormAffix = -1;
                    creature.StormAffixReadyAt = 0f;
                    if (creature.StormFx != null) creature.StormFx.Release(Target.transform);
                    creature.StormFx = null;
                }
                Health hp = Target.Health;
                if (hp == null || hp.IsDead) return;
                float keep = StormEyeRules.HealthFraction(hp.CurrentHealth, hp.MaxHealth);
                Restore(StormSurgeBuff.StatHealth, before.Life, after.Life);
                Restore(StormSurgeBuff.StatGun, before.Gun, after.Gun);
                Restore(StormSurgeBuff.StatMelee, before.Melee, after.Melee);
                if (after.Experience != before.Experience)
                    item.SetInt(StormSurgeBuff.ExpKey, Math.Max(0, item.GetInt(StormSurgeBuff.ExpKey, 0)
                        + before.Experience - after.Experience), true);
                if (!hp.IsDead && keep > 0f) hp.SetHealth(hp.MaxHealth * keep);
            }
        }

        private readonly List<Exposure> affected = new List<Exposure>(16);
        private readonly List<StormSurgeCluster> trail = new List<StormSurgeCluster>(6);
        private readonly List<float> fadedAt = new List<float>(6);
        private StormEyeJourney journey;

        internal void Frame(float now)
        {
            if (disposed || journey == null) return;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player != null && player.Health != null && player.Health.IsDead) { Dispose(); return; }
            if (player != null) journey.Tick(now, player);
        }

        private void Leave(float now)
        {
            for (int i = affected.Count - 1; i >= 0; i--)
            {
                Exposure change = affected[i];
                CharacterMainControl c = change.Target;
                if (c != null && c.Health != null && !c.Health.IsDead &&
                    !StormEyeRules.Expired(tainted.ContainsKey(c) ? InActiveEye(c.transform.position)
                        : StormEyeJourney.Contains(c.transform.position), now, ref change.Left)) continue;
                affected.RemoveAt(i);
                BestiaryFxStormTaint fx;
                if (tainted.TryGetValue(c, out fx))
                {
                    if (c != null && fx != null && fx.Target == c.transform) fx.Release(c.transform);
                    tainted.Remove(c);
                }
                if (ReferenceEquals(c, head))
                {
                    raid.Pins.RemoveOn(c);
                    head = null;
                    HeadPicked = false;
                }
                change.Release();
            }
            for (int i = trail.Count - 1; i >= 0; i--)
            {
                if (trail[i] != null && now < fadedAt[i]) continue;
                if (trail[i] != null) UnityEngine.Object.Destroy(trail[i].gameObject);
                trail.RemoveAt(i);
                fadedAt.RemoveAt(i);
            }
        }

        private void PlantTrail(Vector3 center)
        {
            if (disposed || CharacterMainControl.Main == null) return;
            Eye trial = new Eye();
            for (int i = 0; i < 4; i++)
            {
                float angle = StormSurgeRules.Roll(seed, 743 + i + Grown) * 6.28318f;
                Vector3 raw = center + new Vector3(Mathf.Sin(angle) * 6f, 0, Mathf.Cos(angle) * 6f);
                Vector3 spot;
                if (!TrySpot(trial, raw, center, CharacterMainControl.Main.transform.position, out spot)) continue;
                var cluster = StormSurgeCluster.Create(spot, angle * Mathf.Rad2Deg, OnStruck);
                if (cluster == null) return;
                Grown++;
                trail.Add(cluster);
                fadedAt.Add(Time.time + StormEyeRules.ClusterLife);
                return;
            }
        }

        // 野外百兽志个体沿用自己的外形和预设。只在角色物品上叠加可撤销的数值。
        internal void Touch(BestiaryMember member, BestiaryFamily family, CharacterMainControl player)
        {
            if (journey == null || member == null || member.Storm || family == null || family.Slot == BestiarySlot.Event || player == null) return;
            CharacterMainControl c = member.Character;
            if (c == null || c.Health == null || c.Health.IsDead || c.CharacterItem == null ||
                !StormEyeJourney.Contains(c.transform.position)) return;
            float strength = StormSurgeBuff.Strength();
            if (!(strength > 0)) return;
            var change = new Exposure(c, member);
            bool great = StormEyeJourney.GreaterAt(c.transform.position);
            float scale = StormSurgeRules.Blend(great ? 1.5f : 1.25f, strength);
            bool ok = StormSurgeBuff.ScaleHealth(c, c.CharacterItem, scale);
            ok &= StormSurgeBuff.ScaleExp(c.CharacterItem, scale);
            change.Applied();
            if (!ok) { change.Release(); return; }
            affected.Add(change);
            member.InPassingStorm = true;
            member.Storm = true;
            member.StormAffix = StormSurgeRules.PickAffix(BestiaryAbilityRules.Find(family.Ability), seed, c.GetInstanceID());
            member.StormMight = strength;
            member.StormFx = BestiaryFxStormTaint.Attach(c.transform, player.transform);
        }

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
        private readonly Dictionary<CharacterMainControl, float> bossLife = new Dictionary<CharacterMainControl, float>();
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
            if (journey == null) journey = new StormEyeJourney(raid, habitats, roster, player, Weather, now, PlantTrail);
            journey.Tick(now, player);
            Leave(now);
            if (raid.Biome.Id == "Myriad" && !MyriadWorld.OnRoof) return;
            Vector3 at = player.transform.position;
            for (int i = 0; i < eyes.Count; i++) Tend(eyes[i], at);
            TaintNearby(player, at);
            // 晴天可主动把风眼牵到具名首领身边，未使用岚鸢时仍按天气出场。
            headDue |= journey.WasTethered;
            if (now - openedAt >= StormSurgeRules.BossPickDelay) RaiseBosses();
            if (headDue && !HeadPicked && now - openedAt >= StormSurgeRules.BossPickDelay) PickHead(player);
            call.Tick(player, Quiet() || journey.Full);
            if (journey.Full && raid.Biome.Official) raid.Lairs.WakeForEye();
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
            headDue |= raid.Biome.Official;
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
            // 房屋正跨缝或寻路尚未回写时先让本轮过去，不能把繁忙算作落点失败。
            if (raid.Biome.Id == "Myriad" && MyriadWorld.Visit?.CrystalReady != true) return;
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
            var roof = MyriadWorld.Visit;
            if (roof != null)
            {
                spot = default;
                if (!MyriadWorld.OnRoof) return false;
                center = MyriadWorld.NearestCopy(center, playerAt);
                raw = MyriadWorld.NearestCopy(raw, center);
                if (!roof.CrystalPoint(raw, center, out spot)) return false;
            }
            else if (!SpawnPositionHelper.TryResolveReachableFrom(raw, center, 1.2f, 0f, out spot)) return false;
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
                if (!(strength > 0f) || !InActiveEye(c.transform.position) || !StormSurgeBuff.IsGuard(c)) continue;
                if (c.CharacterItem == null) continue;
                var change = new Exposure(c);
                bool ok = StormSurgeBuff.TryBuffGrunt(c, strength);
                change.Applied();
                if (!ok) { change.Release(); continue; }
                affected.Add(change);
                tainted.Add(c, BestiaryFxStormTaint.Attach(c.transform, player.transform));
                Tainted++;
            }
        }

        private bool InActiveEye(Vector3 p)
        {
            if (StormEyeJourney.Contains(p)) return true;
            for (int i = 0; i < eyes.Count; i++)
            {
                Vector3 c = habitats.Center(eyes[i].Den);
                if (raid.Biome.Id == "Myriad") c = MyriadWorld.NearestCopy(c, p);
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
                if (c != null && c.Health != null && !c.Health.IsDead && c.CharacterItem != null && StormSurgeBuff.IsHead(c) && StormEyeJourney.Contains(c.transform.position)) headChoices.Add(c);
            }
            if (headChoices.Count == 0) return;
            CharacterMainControl chosen = headChoices[Mathf.Min(headChoices.Count - 1, (int)(StormSurgeRules.Roll(seed, 4211) * headChoices.Count))];
            headChoices.Clear();
            HeadPicked = true;
            raised.Add(chosen);
            float before = StormSurgeBuff.BaseValueOf(chosen, StormSurgeBuff.StatHealth);
            var change = new Exposure(chosen) { ReleasePace = BossKillPace.SaveEnrollment(chosen) };
            float baseline;
            if (bossLife.TryGetValue(chosen, out baseline) && baseline > 0f)
            {
                // 先还原生命基数，Exposure 仍持有进入前的真实值，离开时恢复常驻倍率。
                Stat stat = chosen.CharacterItem.GetStat(StormSurgeBuff.StatHealth.GetHashCode());
                if (stat != null) stat.BaseValue /= baseline;
            }
            bool ok = StormSurgeBuff.TryBuffHead(chosen, strength);
            change.Applied();
            if (!ok) { change.Release(); HeadPicked = false; return; }
            affected.Add(change);
            head = chosen;
            float after = StormSurgeBuff.BaseValueOf(chosen, StormSurgeBuff.StatHealth);
            headCrystals = BestiaryDropRules.StormedBossCrystals(after, chosen.Health.BodyArmor, NativeLootValue(chosen));
            change.Aura = BestiaryFxStormAura.Attach(chosen.transform, player.transform, 1.3f, () => chosen == null || chosen.Health == null || chosen.Health.IsDead);
            change.Gale = StormHeadGale.Attach(chosen, strength);
            raid.Pins.PinOn(chosen, chosen.gameObject.scene.buildIndex, BestiaryLocalization.PinStormHead, BestiaryPinStyle.Storm);
            Debug.Log(BestiaryData.LogPrefix + "STORM_HEAD " + chosen.characterPreset.nameKey + " life=" + before.ToString("0") + "->" + after.ToString("0")
                + " crystals=" + headCrystals);
        }

        /// <summary>建立官方首领的常驻生命基准。临时岚化时按实际倍率折回，离开后恢复同一基准。</summary>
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
                float native = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);
                if (native > 0f && StormSurgeBuff.TryRaiseBoss(c, strength))
                {
                    bossLife[c] = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth) / native;
                    Raised++;
                }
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
            if (c.IsMainCharacter) { StormEyeJourney.BeforeDeparture(raid.Level); return; }
            BestiaryMember member = c.GetComponent<BestiaryMember>();
            if (journey != null && (tainted.ContainsKey(c) || ReferenceEquals(c, head) || (member != null && member.Storm)))
            {
                journey.Feed(c.transform.position);
                if (StormEyeJourney.GreaterAt(c.transform.position))
                    BestiaryDrops.DropStack(BestiaryItemIds.StormCrystal, 1, c.transform.position);
            }
            if (ReferenceEquals(c, head))
            {
                if (StormSurgeBuff.IsOfficialBoss(c)) BestiaryDrops.DropStack(BossRushItemIds.StormHeart, 1, c.transform.position);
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
            if (journey != null) journey.Dispose();
            journey = null;
            for (int i = 0; i < affected.Count; i++) affected[i].Release();
            affected.Clear();
            for (int i = 0; i < trail.Count; i++)
                if (trail[i] != null) UnityEngine.Object.Destroy(trail[i].gameObject);
            trail.Clear();
            fadedAt.Clear();
            call.Dispose();
            for (int i = 0; i < eyes.Count; i++)
                for (int k = 0; k < eyes[i].Clusters.Count; k++)
                    if (eyes[i].Clusters[k] != null) UnityEngine.Object.Destroy(eyes[i].Clusters[k].gameObject);
            eyes.Clear();
            foreach (var entry in tainted)
                if (entry.Key != null && entry.Value != null && entry.Value.Target == entry.Key.transform)
                    entry.Value.Release(entry.Key.transform);
            if (head != null) raid.Pins.RemoveOn(head);
            tainted.Clear();
            headChoices.Clear();
            raised.Clear();
            bossLife.Clear();
            head = null;
        }
    }
}
