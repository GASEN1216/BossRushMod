// ============================================================================
// BestiaryRaid.cs - 一趟官方出击里的百兽志：环带刷怪器（玩家周围、屏幕外实时刷，跑远了没交手的收回）
// ============================================================================
// 2026-11-30 owner 拍板改成泰拉瑞亚式，官方刷怪根一律不碰（判据与性能上限见 BestiaryRules.cs 文件头）。
// 生命周期：BestiaryRuntimeModule 在 FieldAdventureSupport.TryGetRaid 成立后建立，关卡换了或被销毁时 Dispose。
// 每秒 Tick 一次（游戏时间，暂停时不跑），只做距离平方比较与计数：O(官方角色数 + 百兽志存活数)，不分配；
// 能刷的那一秒才选点、挑家族、发起一只官方异步创建（一次只造一只）。
// 性能上限：官方醒着的 + 百兽志醒着的 不超过原版本趟最挤处醒着的数（BestiaryCeiling，见 BestiaryRules.cs 文件头）。
// 选点：官方普通敌人刷怪器上关卡设计放的点位与官方角色出生过的位置（BestiaryRoster），只用玩家所在子场景的、在刷怪环里的、
//   离任何存活角色 PointSpacing 以外的；能不能走到用共享判据：先 SpawnPositionHelper.TryResolveReachableFrom（A* 连通、两端都吸得上导航面），
//   同一个点第一次还要 FieldAdventureRoute.IsWalkable 真算一条路（终点落在点上、绕路不离谱、沿路用玩家碰撞层扫墙），
//   通过一次记为已核；没通过的隔 RouteRetrySeconds 再试，累计 RouteFailLimit 次本趟不再用。
//   刷怪环里没有能用的官方点位时（玩家走到官方没放怪的地方），在环上按散列取点、往下打到地面，过同一套判据，通过的记成已核刷点。
// 造怪六步照潮闸镇 TidegateEnemies.Spawn：克隆官方底模并调参（关距离休眠、按掉落预算定掉不掉箱）→ 官方 CreateCharacterAsync
//   （传点的子场景，角色归到那个子场景下，玩家离开子场景时随官方一起隐藏）→ 解除距离休眠（契约 §7.1）→ 定阵营与 §4.5 安全网
//   → 换装、体型、身份标记 → 克隆交给身份标记持有，跟着角色销毁。异步回来时出击已关、模式占了地图、或玩家已走到 25 m 内，就当场销毁。
// 克隆名保留「(Clone)」：BossRush 的 Boss 池扫描（WavesArenaRuntimeModule.IsRuntimeCharacterPresetClone）靠它跳过运行时克隆。
// 2026-11-30 铺到六张官方图：挑家族前取一份环境（时段、官方天气、室内外、本趟稀有掷骰、这一秒放得下几只），判据在 BestiaryRules.Eligible；
//   稀有每个家族开图时掷一次。精英刷出后，手下一秒一只补在领队身边（BestiaryRules.CanSpawnFollower / FollowerOffset），
//   补的那几秒普通刷怪让位；领队倒下或 PackGiveUpSeconds 内没补齐就不补了。
// 习性（逃跑、拾尸、捕猎、呼救、溃散）归 BestiaryEcology：这里每秒在点数之后调一次它的 Tick，刷出时登记、收回前注销；
//   官方角色倒下时把它最后见到的位置报给它当尸体（官方 DestroyOnDead 0.5 秒就销毁，每秒一次的点数常常只见得到上一秒的位置）。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryRaid : IDisposable
    {
        private struct Live
        {
            internal BestiaryMember Member;
            internal int Family;
            internal bool Loot;
            internal int Scene;
            internal float FarSince;
        }

        /// <summary>官方角色还没见过位置时的占位（不报尸体）。</summary>
        private static readonly Vector3 UnknownPosition = new Vector3(float.NaN, 0f, 0f);

        internal readonly LevelManager Level;
        internal readonly BestiaryBiome Biome;
        internal readonly int Seed;

        private readonly BestiaryRoster roster;
        private readonly float openedAt;
        private readonly int mainScene;
        private readonly int aliveCap;
        private readonly int lootBudget;
        private readonly List<BestiaryFamily> families = new List<BestiaryFamily>();
        private readonly List<List<CharacterRandomPreset>> basesByFamily = new List<List<CharacterRandomPreset>>();
        private readonly int[] pickWeights;
        private readonly int[] spawnedByFamily;
        private readonly int[] downByFamily;
        private readonly int[] recalledByFamily;
        /// <summary>稀有家族这一趟掷中没有（其它槽位为 false）；精英带的手下家族在 families 里的下标（找不到底模为 -1，精英就单独来）。</summary>
        private readonly bool[] rareRolled;
        private readonly int[] packIndex;
        /// <summary>各槽位刷出的只数（手下不算，单记 followersSpawned）。</summary>
        private readonly int[] slotSpawned = new int[(int)BestiarySlot.Lair + 1];
        private readonly BestiaryEcology ecology;
        private readonly List<Live> live = new List<Live>();
        /// <summary>与 roster.Officials 同下标：上一秒见到的位置（倒下后被销毁时报尸体用）。</summary>
        private readonly List<Vector3> officialLastSeen = new List<Vector3>();
        private readonly List<int> candidates = new List<int>();
        private BestiaryCensus census;
        private BestiaryPickContext context;
        /// <summary>正在补手下的精英：领队、手下家族、还差几只、子场景、补到什么时候为止。</summary>
        private BestiaryMember packLeader;
        private int packFamily = -1, packLeft, packScene;
        private float packUntil;
        private int followersSpawned;
        private BestiarySpawnBlock lastBlock = BestiarySpawnBlock.Warmup;
        private int inFlight, attempts, spawned, lootUsed, noLootSpawned, overTicks, unreachable;
        /// <summary>倒下的：掉箱的几只、不掉箱的几只（按刷出时定的掉落预算分；收回的不算倒下）。</summary>
        private int lootDown, noLootDown;
        private float lastSpawnAt = float.NegativeInfinity;
        private float lastSpawnDistance = -1f;
        private bool frozen, disposed, warned;

        internal int FamilyCount { get { return families.Count; } }

        /// <summary>本趟有没有掷中的稀有家族。</summary>
        internal bool RareHere
        {
            get
            {
                for (int i = 0; i < rareRolled.Length; i++) if (rareRolled[i]) return true;
                return false;
            }
        }

        internal BestiaryRaid(LevelManager level, BestiaryBiome biome, BestiaryCatalogData catalog, BestiaryRoster roster, int seed, float now, int lootBudget)
        {
            Level = level;
            Biome = biome;
            Seed = seed;
            this.roster = roster;
            openedAt = now;
            this.lootBudget = lootBudget;
            aliveCap = BestiaryRules.AliveCapOf(biome);
            int main = -1;
            try
            {
                UnityEngine.SceneManagement.Scene? scene = Duckov.Scenes.MultiSceneCore.MainScene;
                if (scene.HasValue) main = scene.Value.buildIndex;
            }
            catch (Exception) { main = -1; }
            mainScene = main;
            var all = new List<BestiaryFamily>();
            catalog.FamiliesOf(biome.Id, all);
            foreach (BestiaryFamily family in all)
            {
                // 巢穴主（招牌怪物）还没接入；其它槽位的出没规则在 BestiaryRules.Eligible。
                if (family.Slot == BestiarySlot.Lair) continue;
                var bases = new List<CharacterRandomPreset>();
                foreach (string name in family.Bases)
                {
                    CharacterRandomPreset preset = BestiaryData.OfficialPreset(name);
                    if (preset != null) bases.Add(preset);
                }
                // 底模一个都找不到的家族这一趟不参与（找不到的名字 OfficialPreset 已记严重日志），免得「没刷过的优先」一直挑中它。
                if (bases.Count == 0) continue;
                families.Add(family);
                basesByFamily.Add(bases);
            }
            pickWeights = new int[families.Count];
            spawnedByFamily = new int[families.Count];
            downByFamily = new int[families.Count];
            recalledByFamily = new int[families.Count];
            rareRolled = new bool[families.Count];
            packIndex = new int[families.Count];
            for (int i = 0; i < families.Count; i++)
            {
                BestiaryFamily family = families[i];
                rareRolled[i] = family.Slot == BestiarySlot.Rare && BestiaryRules.RareRolled(seed, i, family.Chance);
                packIndex[i] = -1;
                if (family.PackFamily == null) continue;
                for (int k = 0; k < families.Count; k++)
                    if (string.Equals(families[k].Id, family.PackFamily, StringComparison.Ordinal)) { packIndex[i] = k; break; }
            }
            ecology = new BestiaryEcology(families, seed, biome.Tier);
        }

        /// <summary>本趟有 BossRush 模式占了地图：之后不再刷，没交手的陆续收回，交过手的留到出图。</summary>
        internal void Freeze()
        {
            if (frozen) return;
            frozen = true;
            Debug.Log(BestiaryData.LogPrefix + "RAID_FREEZE biome=" + Biome.Id + " spawned=" + spawned);
        }

        // ---------------- 每秒一次 ----------------

        /// <summary>
        /// player 为空表示这一秒不在可玩的出击里（主角倒下、模式占图）：只在冻结时收回没交手的。
        /// 玩家所在子场景读不出来（官方正在加载子场景）时这一秒什么都不做，免得把子场景里的怪当成「不在同一子场景」收回。
        /// </summary>
        internal void Tick(CharacterMainControl player, float now)
        {
            if (disposed) return;
            int playerScene;
            if (!TryPlayerScene(out playerScene)) return;
            if (player == null)
            {
                if (frozen) RecallUnengaged(CharacterMainControl.Main, playerScene);
                return;
            }
            Vector3 at = player.transform.position;
            census = new BestiaryCensus();
            CountOfficials(at, now);
            CountMembers(at, playerScene, now);
            census.OfficialCeiling = roster.Ceiling.Value;
            census.InFlight = inFlight;
            // 玩家走进原版营地、官方补刷让醒着的超过上限：先收回没交手的；收不回（都在交手）才记一秒超出。
            while (BestiaryRules.OverCeiling(census) && RecallOneForCeiling(at, playerScene)) { }
            if (BestiaryRules.OverCeiling(census)) overTicks++;
            // 入夜狂暴读上一秒挑家族用的时段（含 Dev 场景覆盖）。
            ecology.AtNight = context.AtNight;
            ecology.Tick(player, now);
            if (frozen)
            {
                RecallUnengaged(player, playerScene);
                lastBlock = BestiarySpawnBlock.Frozen;
                return;
            }
            context = PickContext(now);
            if (ContinuePack(player, now)) return;
            lastBlock = BestiaryRules.CanSpawn(Biome, aliveCap, census, now - openedAt, now - lastSpawnAt, frozen);
            if (lastBlock == BestiarySpawnBlock.None) TrySpawn(player, playerScene, now);
        }

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）：专属招式的预警、抛物、区域、冲撞与到期；没有在跑的时只做几次整数判断。</summary>
        internal void Frame(float now)
        {
            if (!disposed) ecology.Frame(now);
        }

        private void CountOfficials(Vector3 at, float now)
        {
            List<CharacterMainControl> officials = roster.Officials;
            List<int> slots = roster.Slots;
            float near = BestiaryRules.NearbyRadius * BestiaryRules.NearbyRadius;
            float sleep = BestiaryRoster.SleepRadius();
            // 最后见到的位置与官方列表同下标：只读后置在两秒之间追加的新角色先补上一格。
            if (officialLastSeen.Count > officials.Count) officialLastSeen.RemoveRange(officials.Count, officialLastSeen.Count - officials.Count);
            while (officialLastSeen.Count < officials.Count) officialLastSeen.Add(UnknownPosition);
            int kept = 0;
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                // 倒下与被销毁的不会再起来：就地压掉，列表只剩活着的；性能上限的记账里它也不再算进别人的格。
                // 倒下处报给习性层当尸体（已被销毁的用上一秒见到的位置）。
                if (c == null || c.Health == null || c.Health.IsDead)
                {
                    Vector3 last = c != null ? c.transform.position : officialLastSeen[i];
                    if (!float.IsNaN(last.x)) ecology.OnCorpse(last, now);
                    roster.Ceiling.MarkDead(slots[i], sleep);
                    continue;
                }
                slots[kept] = slots[i];
                officialLastSeen[kept] = c.transform.position;
                officials[kept++] = c;
                census.OfficialAlive++;
                if (!c.gameObject.activeInHierarchy) continue;
                census.OfficialActive++;
                if (Team.IsEnemy(c.Team, Teams.player) && (c.transform.position - at).sqrMagnitude < near) census.NearbyHostiles++;
            }
            if (kept < officials.Count)
            {
                officials.RemoveRange(kept, officials.Count - kept);
                slots.RemoveRange(kept, slots.Count - kept);
                officialLastSeen.RemoveRange(kept, officialLastSeen.Count - kept);
            }
        }

        private void CountMembers(Vector3 at, int playerScene, float now)
        {
            float near = BestiaryRules.NearbyRadius * BestiaryRules.NearbyRadius;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live m = live[i];
                BestiaryMember member = m.Member;
                if (member == null || !member.Alive)
                {
                    downByFamily[m.Family]++;
                    if (m.Loot) lootDown++; else noLootDown++;
                    live.RemoveAt(i);
                    continue;
                }
                CharacterMainControl c = member.Character;
                float d2 = (c.transform.position - at).sqrMagnitude;
                if (BestiaryRules.FarNow(Biome, d2, FullHealth(c), SameScene(m.Scene, playerScene))) { if (m.FarSince < 0f) m.FarSince = now; }
                else m.FarSince = -1f;
                if (BestiaryRules.RecallDue(m.FarSince, now))
                {
                    Recall(i, m);
                    continue;
                }
                live[i] = m;
                census.Alive++;
                if (!c.gameObject.activeInHierarchy) continue;
                census.Active++;
                if (Team.IsEnemy(c.Team, Teams.player) && d2 < near) census.NearbyHostiles++;
            }
        }

        private bool RecallOneForCeiling(Vector3 at, int playerScene)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live m = live[i];
                CharacterMainControl c = m.Member.Character;
                float d2 = (c.transform.position - at).sqrMagnitude;
                if (!BestiaryRules.OverflowRecallable(Biome, d2, FullHealth(c), SameScene(m.Scene, playerScene))) continue;
                census.Alive--;
                if (c.gameObject.activeInHierarchy) census.Active--;
                Recall(i, m);
                return true;
            }
            return false;
        }

        private void RecallUnengaged(CharacterMainControl player, int playerScene)
        {
            if (player == null) return;
            Vector3 at = player.transform.position;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live m = live[i];
                if (m.Member == null || !m.Member.Alive) continue;
                CharacterMainControl c = m.Member.Character;
                if (BestiaryRules.OverflowRecallable(Biome, (c.transform.position - at).sqrMagnitude, FullHealth(c), SameScene(m.Scene, playerScene)))
                    Recall(i, m);
            }
        }

        /// <summary>收回：直接销毁，不掉东西、不算击杀；占用的掉落预算退回。克隆随身份标记一起销毁。</summary>
        private void Recall(int index, Live m)
        {
            live.RemoveAt(index);
            recalledByFamily[m.Family]++;
            if (m.Loot) lootUsed--;
            ecology.Forget(m.Member);
            GameObject go = m.Member.Character.gameObject;
            go.SetActive(false);
            UnityEngine.Object.Destroy(go);
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "收回 " + families[m.Family].Id);
        }

        private static bool FullHealth(CharacterMainControl c)
        {
            Health h = c.Health;
            return h != null && h.CurrentHealth >= h.MaxHealth * 0.999f;
        }

        private static bool TryPlayerScene(out int scene)
        {
            scene = -1;
            try
            {
                UnityEngine.SceneManagement.Scene? active = Duckov.Scenes.MultiSceneCore.ActiveSubScene;
                if (!active.HasValue || !active.Value.IsValid()) return false;
                scene = active.Value.buildIndex;
                return true;
            }
            catch (Exception) { return false; }
        }

        /// <summary>同一个子场景：官方刷怪根没有子场景（-1）时算主场景。</summary>
        private bool SameScene(int scene, int playerScene)
        {
            return scene == playerScene || (scene < 0 && playerScene == mainScene);
        }

        // ---------------- 刷一只 ----------------

        private void TrySpawn(CharacterMainControl player, int playerScene, float now)
        {
            attempts++;
            int pick = BestiaryRules.PickFamily(families, pickWeights, spawnedByFamily, rareRolled, context, Seed, attempts);
            if (pick < 0) { lastBlock = BestiarySpawnBlock.NoFamily; return; }
            BestiaryFamily family = families[pick];
            int packSize = 0;
            if (family.Slot == BestiarySlot.Elite && packIndex[pick] >= 0)
            {
                packSize = BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room);
                if (packSize < 0) { lastBlock = BestiarySpawnBlock.AliveCap; return; }
            }
            Vector3 at = player.transform.position, position;
            int scene;
            if (!TryPickPoint(at, playerScene, now, out position, out scene)) { lastBlock = BestiarySpawnBlock.NoPoint; return; }
            lastSpawnAt = now;
            Spawn(pick, PickSource(pick), position, scene, Facing(at, position), null, packSize);
        }

        private CharacterRandomPreset PickSource(int familyIndex)
        {
            List<CharacterRandomPreset> bases = basesByFamily[familyIndex];
            return bases[BestiaryRules.PickBase(Seed, attempts, bases.Count)];
        }

        private static Vector3 Facing(Vector3 toward, Vector3 from)
        {
            Vector3 facing = toward - from;
            facing.y = 0f;
            return facing.sqrMagnitude > 0.01f ? facing.normalized : Vector3.forward;
        }

        /// <summary>
        /// 精英的手下：领队刷出后一秒补一只在它身边。返回真表示这一秒归手下（补了一只，或还在等空位），普通刷怪让位。
        /// 领队倒下、被收回或 PackGiveUpSeconds 内没补齐就不补了。
        /// </summary>
        private bool ContinuePack(CharacterMainControl player, float now)
        {
            if (packLeft <= 0) return false;
            BestiaryMember leader = packLeader;
            if (leader == null || !leader.Alive || now > packUntil)
            {
                EndPack();
                return false;
            }
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return true;
            Vector3 at = player.transform.position, leaderAt = leader.Character.transform.position, position;
            attempts++;
            if (!TryFollowerPoint(leaderAt, at, out position))
            {
                lastBlock = BestiarySpawnBlock.NoPoint;
                return true;
            }
            packLeft--;
            lastSpawnAt = now;
            Spawn(packFamily, PickSource(packFamily), position, packScene, Facing(at, position), leader, 0);
            if (packLeft <= 0) EndPack();
            return true;
        }

        private void EndPack()
        {
            packLeader = null;
            packFamily = -1;
            packLeft = 0;
        }

        /// <summary>手下刷点：领队身边散列取几个方向，吸到可走面并与领队连通，离玩家不近于官方 25 m（领队那一点已经真算过路）。</summary>
        private bool TryFollowerPoint(Vector3 leaderAt, Vector3 playerAt, out Vector3 position)
        {
            position = Vector3.zero;
            float min = BestiaryRules.OfficialMinSpawnDistance * BestiaryRules.OfficialMinSpawnDistance;
            for (int k = 0; k < BestiaryRules.MaxFollowerTries; k++)
            {
                float dx, dz;
                BestiaryRules.FollowerOffset(Seed, attempts, k, out dx, out dz);
                Vector3 resolved;
                if (!SpawnPositionHelper.TryResolveReachableFrom(new Vector3(leaderAt.x + dx, leaderAt.y, leaderAt.z + dz), leaderAt, 1.5f, 0f, out resolved))
                {
                    unreachable++;
                    continue;
                }
                if ((resolved - playerAt).sqrMagnitude < min) continue;
                position = resolved;
                return true;
            }
            return false;
        }

        private bool TryPickPoint(Vector3 at, int playerScene, float now, out Vector3 position, out int scene)
        {
            position = Vector3.zero;
            scene = -1;
            // 整轮早退：玩家站在台面、楼梯上时锚点吸不上导航面，任何点都判不可达（与逐点调用结果相同），下一秒再试。
            if (!SpawnPositionHelper.IsReachableAnchor(at)) return false;
            List<BestiaryPoint> points = roster.Points;
            candidates.Clear();
            for (int i = 0; i < points.Count; i++)
            {
                BestiaryPoint p = points[i];
                if (!SameScene(p.Scene, playerScene)) continue;
                if (!p.Verified && !BestiaryRules.RouteRetryReady(p.Fails, p.RetryAt, now)) continue;
                if (!BestiaryRules.InRing(Biome, (p.Position - at).sqrMagnitude) || NearAnyAlive(p.Position)) continue;
                candidates.Add(i);
            }
            int start = BestiaryRules.PickStart(Seed, attempts, candidates.Count);
            bool routed = false;
            int tries = start < 0 ? 0 : Math.Min(candidates.Count, BestiaryRules.MaxPointTriesPerTick);
            for (int k = 0; k < tries; k++)
            {
                BestiaryPoint p = points[candidates[(start + k) % candidates.Count]];
                Vector3 resolved;
                // 共享判据：A* 连通、两端都吸得上导航面（玩家站在台面上时整轮不通过，下一秒再试）。
                if (!SpawnPositionHelper.TryResolveReachableFrom(p.Position, at, 1.5f, 0f, out resolved)) { unreachable++; continue; }
                if (!p.Verified)
                {
                    // 真算路是同步的：每一秒最多一次。
                    if (routed) continue;
                    routed = true;
                    if (!FieldAdventureRoute.IsWalkable(at, resolved))
                    {
                        p.Fails++;
                        p.RetryAt = now + BestiaryRules.RouteRetrySeconds;
                        unreachable++;
                        continue;
                    }
                    p.Verified = true;
                }
                if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude)) continue;
                position = resolved;
                scene = p.Scene;
                return true;
            }
            // 刷怪环里没有能用的官方点位：在环上取点兜底，同一套可达判据，真算路仍是每秒最多一次。
            if (!TrySamplePoint(at, playerScene, routed, out position)) return false;
            scene = playerScene;
            return true;
        }

        /// <summary>环上兜底取点：散列取 MaxSamplesPerTick 个方向，往下打到地面，吸到 A* 可走面并与玩家连通，再真算一条路；通过的记成已核刷点。</summary>
        private bool TrySamplePoint(Vector3 at, int playerScene, bool routed, out Vector3 position)
        {
            position = Vector3.zero;
            int ground = GameplayDataSettings.Layers.groundLayerMask;
            for (int k = 0; k < BestiaryRules.MaxSamplesPerTick; k++)
            {
                float dx, dz;
                BestiaryRules.RingOffset(Seed, attempts, k, Biome.RingMin, Biome.RingMax, out dx, out dz);
                RaycastHit hit;
                Vector3 top = new Vector3(at.x + dx, at.y + SampleRayHeight, at.z + dz);
                if (!Physics.Raycast(top, Vector3.down, out hit, SampleRayHeight * 2f, ground, QueryTriggerInteraction.Ignore)) continue;
                Vector3 resolved;
                if (!SpawnPositionHelper.TryResolveReachableFrom(hit.point, at, BestiaryRules.SampleSnap, 0f, out resolved)) { unreachable++; continue; }
                if (!BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude) || NearAnyAlive(resolved)) continue;
                if (routed) return false;
                routed = true;
                if (!FieldAdventureRoute.IsWalkable(at, resolved)) { unreachable++; continue; }
                roster.AddSampled(resolved, playerScene);
                position = resolved;
                return true;
            }
            return false;
        }

        /// <summary>环上兜底取点时从玩家头顶多高往下打（上下各这么多，覆盖坡地与台阶）。</summary>
        private const float SampleRayHeight = 20f;

        private bool NearAnyAlive(Vector3 point)
        {
            float spacing = BestiaryRules.PointSpacing * BestiaryRules.PointSpacing;
            List<CharacterMainControl> officials = roster.Officials;
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                if (c != null && (c.transform.position - point).sqrMagnitude < spacing) return true;
            }
            for (int i = 0; i < live.Count; i++)
            {
                BestiaryMember member = live[i].Member;
                if (member != null && member.Character != null && (member.Character.transform.position - point).sqrMagnitude < spacing) return true;
            }
            return false;
        }

        /// <summary>挑家族时看的环境：官方时段、官方天气（含强制天气）、玩家所在子场景是不是室内、本趟已刷的稀有与精英、这一秒放得下几只。</summary>
        private BestiaryPickContext PickContext(float now)
        {
            var ctx = new BestiaryPickContext
            {
                AtNight = AtNight(),
                Indoor = Indoor(),
                Weather = CurrentWeather(),
                SinceOpen = now - openedAt,
                RareSpawned = slotSpawned[(int)BestiarySlot.Rare],
                EliteSpawned = slotSpawned[(int)BestiarySlot.Elite],
                Room = BestiaryRules.RoomOf(aliveCap, census),
            };
#if BOSSRUSH_DEV
            BestiaryRules.ApplyDevScenario(ref ctx, BestiaryRuntimeModule.DevScenario, families);
#endif
            return ctx;
        }

        private static bool AtNight()
        {
            try { return TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight; }
            catch (Exception) { return false; }
        }

        /// <summary>玩家所在子场景是不是室内（官方 SubSceneEntry.IsInDoor，官方 AI 夜视与天气特效同一判据）。读不到按户外。</summary>
        private static bool Indoor()
        {
            try
            {
                Duckov.Scenes.MultiSceneCore core = Duckov.Scenes.MultiSceneCore.Instance;
                if (core == null) return false;
                Duckov.Scenes.SubSceneEntry info = core.GetSubSceneInfo();
                return info != null && info.IsInDoor;
            }
            catch (Exception) { return false; }
        }

        private static BestiaryWeather CurrentWeather()
        {
            try { return BestiaryRules.WeatherOf((int)Duckov.Weathers.WeatherManager.GetWeather()); }
            catch (Exception) { return BestiaryWeather.Any; }
        }

        /// <summary>造怪六步（见文件头）。一次只有一只在途：inFlight 在 CanSpawn 里挡住下一只。</summary>
        /// <param name="leader">精英带的手下才有：它跟着的领队。</param>
        /// <param name="packSize">精英才有：刷出后要补几个手下。</param>
        private async void Spawn(int familyIndex, CharacterRandomPreset source, Vector3 position, int scene, Vector3 facing, BestiaryMember leader, int packSize)
        {
            BestiaryFamily family = families[familyIndex];
            bool loot = BestiaryRules.DropsLoot(lootUsed, lootBudget);
            if (loot) lootUsed++;
            inFlight++;
            CharacterRandomPreset clone = null;
            CharacterMainControl created = null;
            bool retained = false;
            try
            {
                // 1–2. 克隆官方底模，在克隆上调参。名字里必须留着「(Clone)」：BossRush 的 Boss 池扫描靠它跳过运行时克隆（审查 B7）。
                clone = UnityEngine.Object.Instantiate(source);
                clone.name = source.name + "(Clone) BossRush_Bestiary_" + family.Id;
                clone.setActiveByPlayerDistance = false;
                clone.dropBoxOnDead = loot;
                BestiaryActors.Tune(clone, family);
                // 3. 官方创建：传点的子场景，角色归到那个子场景下。
                created = await clone.CreateCharacterAsync(position, facing, scene, null, false);
                if (disposed || frozen || Level == null || created == null) return;
                CharacterMainControl main = CharacterMainControl.Main;
                float min = BestiaryRules.OfficialMinSpawnDistance;
                if (main != null && (created.transform.position - main.transform.position).sqrMagnitude < min * min) return;
                // 4. 解除距离休眠（契约 §7.1；克隆已关 setActiveByPlayerDistance，这里兜底摘掉任何残留登记）。
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);
                // 5–6. 定阵营与 §4.5 安全网、换装、体型、身份标记（BestiaryActors.Adopt）。
                BestiaryMember member = BestiaryActors.Adopt(created, family);
                if (member == null) return;
                member.Preset = clone;
                clone = null;
                live.Add(new Live { Member = member, Family = familyIndex, Loot = loot, Scene = scene, FarSince = -1f });
                spawnedByFamily[familyIndex]++;
                spawned++;
                if (leader != null) followersSpawned++;
                else slotSpawned[(int)family.Slot]++;
                if (!loot) noLootSpawned++;
                ecology.OnSpawned(member, familyIndex, leader != null && leader.Alive ? leader : null);
                if (packSize > 0)
                {
                    packLeader = member;
                    packFamily = packIndex[familyIndex];
                    packLeft = packSize;
                    packScene = scene;
                    packUntil = Time.time + BestiaryRules.PackGiveUpSeconds;
                }
                lastSpawnDistance = main != null ? Vector3.Distance(created.transform.position, main.transform.position) : -1f;
                retained = true;
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "刷出 " + family.Id + " 底模 " + source.name + " 离玩家 " + lastSpawnDistance.ToString("0.0")
                    + " m，子场景 " + scene + (loot ? "" : "，不掉箱") + (leader != null ? "，手下" : "") + (packSize > 0 ? "，带 " + packSize + " 个手下" : ""));
            }
            catch (Exception e)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning(BestiaryData.LogPrefix + "刷怪失败 " + family.Id + "：" + e.Message);
                }
            }
            finally
            {
                if (!retained)
                {
                    if (loot) lootUsed--;
                    if (created != null) { created.gameObject.SetActive(false); UnityEngine.Object.Destroy(created.gameObject); }
                }
                if (clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f);
                inFlight--;
            }
        }

        /// <summary>RAID_CLOSE 日志的一行汇总（正式构建也写，实机复盘用）。</summary>
        internal string Summary()
        {
            int down = 0, recalled = 0;
            for (int i = 0; i < families.Count; i++) { down += downByFamily[i]; recalled += recalledByFamily[i]; }
            return "spawned=" + spawned + " down=" + down + " recalled=" + recalled + " alive=" + live.Count
                + " ceiling=" + roster.Ceiling.Value + " overTicks=" + overTicks
                + " loot=" + lootUsed + "/" + lootBudget + " lootDown=" + lootDown + " noLootDown=" + noLootDown
                + " unreachable=" + unreachable + " points=" + roster.Points.Count
                + " officialPoints=" + roster.OfficialPoints + " sampledPoints=" + roster.SampledPoints
                + " night=" + slotSpawned[(int)BestiarySlot.Night] + " weather=" + slotSpawned[(int)BestiarySlot.Weather]
                + " rare=" + slotSpawned[(int)BestiarySlot.Rare] + "(rolled=" + RareHere + ")"
                + " elite=" + slotSpawned[(int)BestiarySlot.Elite] + " followers=" + followersSpawned;
        }

#if BOSSRUSH_DEV
        // ---------------- F3 验收引导的只读观测（Dev 构建） ----------------

        /// <summary>把这一趟的点数、刷怪与预算情况填进引导快照。只读，不改任何状态。</summary>
        internal void DevObserve(ref BestiaryGuideSnapshot s)
        {
            s.RaidOpen = true;
            s.Frozen = frozen;
            s.Spawned = spawned;
            for (int i = 0; i < families.Count; i++)
            {
                // 01b 只看普通家族：夜行、天气、稀有、精英要各自的场景才出，由 07a–07d 单独验。
                if (families[i].Slot == BestiarySlot.Common)
                {
                    s.FamiliesTotal++;
                    if (spawnedByFamily[i] > 0) s.FamiliesSeen++;
                }
                s.Dead += downByFamily[i];
                s.Recalled += recalledByFamily[i];
            }
            s.LootDown = lootDown;
            s.NoLootDown = noLootDown;
            // 刚倒下、下一秒才清点的也算倒下（官方 Health.DestroyOnDead 之后身份标记可能已经是空引用）。
            foreach (Live m in live)
            {
                if (m.Member == null || !m.Member.Alive)
                {
                    s.Dead++;
                    if (m.Loot) s.LootDown++; else s.NoLootDown++;
                    continue;
                }
                s.Alive++;
                if (!Team.IsEnemy(m.Member.Character.Team, Teams.player)) s.NotHostile++;
            }
            s.AliveCap = aliveCap;
            s.LastSpawnDistance = lastSpawnDistance;
            s.RingMin = Biome.RingMin;
            s.RingMax = Biome.RingMax;
            s.RecallDistance = Biome.RecallDistance;
            s.LootBudget = lootBudget;
            s.LootUsed = lootUsed;
            s.NoLootSpawned = noLootSpawned;
            s.OfficialAlive = census.OfficialAlive;
            s.OfficialActive = census.OfficialActive;
            s.OfficialCeiling = roster.Ceiling.Value;
            s.Active = census.Active;
            s.OverTicks = overTicks;
            s.Officials = roster.Officials.Count;
            s.Points = roster.Points.Count;
            s.SampledPoints = roster.SampledPoints;
            s.Unreachable = unreachable;
            s.Block = lastBlock;
            s.BiomeId = Biome.Id;
            s.AtNight = context.AtNight;
            s.Indoor = context.Indoor;
            s.Weather = context.Weather;
            s.Scenario = BestiaryRuntimeModule.DevScenario;
            s.RareHere = RareHere || context.RareAlways;
            s.NightSpawned = slotSpawned[(int)BestiarySlot.Night];
            s.WeatherSpawned = slotSpawned[(int)BestiarySlot.Weather];
            s.RareSpawned = slotSpawned[(int)BestiarySlot.Rare];
            s.EliteSpawned = slotSpawned[(int)BestiarySlot.Elite];
            s.FollowersSpawned = followersSpawned;
            ecology.DevObserve(ref s);
        }

        /// <summary>某个家族这一趟：还活着的与已经倒下的（收回的不算倒下）。</summary>
        internal void DevCountFamily(int index, out int alive, out int dead)
        {
            alive = 0;
            dead = downByFamily[index];
            foreach (Live m in live)
            {
                if (m.Family != index) continue;
                if (m.Member != null && m.Member.Alive) alive++;
                else dead++;
            }
        }

        /// <summary>这一趟参与抽取的家族（引导按它列读数）。</summary>
        internal IList<BestiaryFamily> DevFamilies { get { return families; } }

        internal string Describe()
        {
            var sb = new StringBuilder();
            sb.Append(L10n.T("群系：", "Biome: ")).Append(L10n.T(Biome.NameCN, Biome.NameEN))
                .Append(L10n.T("　种子 ", "  seed ")).Append(Seed);
            if (BestiaryData.UsingFallback) sb.Append(L10n.T("　（数据表读取失败，用的是内置兜底）", "  (data file failed, using built-in fallback)"));
            if (frozen) sb.Append(L10n.T("　（有模式占了地图，已停止刷怪）", "  (a mode took the map, spawning stopped)"));
            sb.Append('\n').Append(context.AtNight ? L10n.T("夜里", "Night") : L10n.T("白天", "Day"))
                .Append(L10n.T("　天气 ", "  weather ")).Append(WeatherName(context.Weather))
                .Append(context.Indoor ? L10n.T("　室内", "  indoors") : L10n.T("　户外", "  outdoors"))
                .Append(L10n.T("　本趟稀有：", "  rare this raid: ")).Append(RareHere ? L10n.T("在", "yes") : L10n.T("不在", "no"));
            if (BestiaryRuntimeModule.DevScenario != BestiaryDevScenario.None)
                sb.Append(L10n.T("　引导场景：", "  guide scenario: ")).Append(ScenarioName(BestiaryRuntimeModule.DevScenario));
            sb.Append('\n').Append(L10n.T("醒着：官方 ", "Awake: official ")).Append(census.OfficialActive)
                .Append(L10n.T(" + 百兽志 ", " + Bestiary ")).Append(census.Active)
                .Append(L10n.T(" / 上限 ", " / cap ")).Append(roster.Ceiling.Value)
                .Append(L10n.T("（原版本趟最挤处）", " (vanilla's most crowded spot this raid)"))
                .Append(L10n.T("　超出 ", "  over ")).Append(overTicks).Append(L10n.T(" 秒", " s"));
            sb.Append('\n').Append(L10n.T("刷出 ", "Spawned ")).Append(spawned)
                .Append(L10n.T("　掉落预算 ", "  loot budget ")).Append(lootUsed).Append('/').Append(lootBudget)
                .Append(L10n.T("　倒下：掉箱 ", "  down: with box ")).Append(lootDown)
                .Append(L10n.T("、不掉箱 ", ", no box ")).Append(noLootDown)
                .Append(L10n.T("　刷点 ", "  points ")).Append(roster.Points.Count)
                .Append(L10n.T("（环上取的 ", " (sampled ")).Append(roster.SampledPoints).Append(L10n.T("）", ")"))
                .Append(L10n.T("　走不到 ", "  unreachable ")).Append(unreachable);
            for (int i = 0; i < families.Count; i++)
            {
                int alive, dead;
                DevCountFamily(i, out alive, out dead);
                sb.Append('\n').Append(L10n.T(families[i].NameCN, families[i].NameEN)).Append(SlotTag(families[i].Slot))
                    .Append(L10n.T("：存活 ", ": alive ")).Append(alive)
                    .Append(L10n.T("，倒下 ", ", down ")).Append(dead).Append(L10n.T("，收回 ", ", recalled ")).Append(recalledByFamily[i]);
            }
            return sb.ToString();
        }

        private static string WeatherName(BestiaryWeather weather)
        {
            switch (weather)
            {
                case BestiaryWeather.Clear: return L10n.T("晴", "clear");
                case BestiaryWeather.Wet: return L10n.T("雨雪", "rain / snow");
                case BestiaryWeather.Storm: return L10n.T("暴风", "storm");
                default: return L10n.T("读不到", "unknown");
            }
        }

        private static string ScenarioName(BestiaryDevScenario scenario)
        {
            switch (scenario)
            {
                case BestiaryDevScenario.Night: return L10n.T("当夜里", "treat as night");
                case BestiaryDevScenario.Weather: return L10n.T("按天气家族要的天气、当户外", "weather family's weather, outdoors");
                case BestiaryDevScenario.Rare: return L10n.T("稀有必在、优先刷稀有", "rare present, rare first");
                case BestiaryDevScenario.Elite: return L10n.T("优先刷精英", "elite first");
                default: return L10n.T("无", "none");
            }
        }

        private static string SlotTag(BestiarySlot slot)
        {
            switch (slot)
            {
                case BestiarySlot.Night: return L10n.T("（夜行）", " (night)");
                case BestiarySlot.Weather: return L10n.T("（天气）", " (weather)");
                case BestiarySlot.Rare: return L10n.T("（稀有）", " (rare)");
                case BestiarySlot.Elite: return L10n.T("（精英）", " (elite)");
                default: return string.Empty;
            }
        }
#endif

        /// <summary>
        /// 关闭这一趟：只清引用（习性层先把改过的官方 AI 字段还原）。场上的百兽志怪自己持有克隆，跟着角色销毁；关卡没了时它们随场景一起没了，
        /// 模组中途被卸载时留在场上当普通敌人，不在这里销毁（审查 B9）。在途的那一只回来时看到 disposed 会自己销毁。
        /// </summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            ecology.Dispose();
            EndPack();
            live.Clear();
            candidates.Clear();
            officialLastSeen.Clear();
        }
    }
}
