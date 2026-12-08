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
// 造怪六步照潮闸镇 TidegateEnemies.Spawn：克隆官方底模并调参（关距离休眠、尸体箱等死亡结算再开）→ 官方 CreateCharacterAsync
//   （传点的子场景，角色归到那个子场景下，玩家离开子场景时随官方一起隐藏）→ 解除距离休眠（契约 §7.1）→ 定阵营与 §4.5 安全网
//   → 换装、体型、身份标记 → 克隆交给身份标记持有，跟着角色销毁。异步回来时出击已关、模式占了地图、或玩家已走到 25 m 内，就当场销毁。
// 克隆名保留「(Clone)」：BossRush 的 Boss 池扫描（WavesArenaRuntimeModule.IsRuntimeCharacterPresetClone）靠它跳过运行时克隆。
// 2026-11-30 铺到六张官方图：挑家族前取一份环境（时段、官方天气、室内外、本趟稀有掷骰、这一秒放得下几只），判据在 BestiaryRules.Eligible；
//   稀有每个家族开图时掷一次。精英刷出后，手下一秒一只补在领队身边（BestiaryRules.CanSpawnFollower / FollowerOffset），
//   补的那几秒普通刷怪让位；领队倒下或 PackGiveUpSeconds 内没补齐就不补了。
// 习性（逃跑、拾尸、捕猎、呼救、溃散）归 BestiaryEcology：这里每秒在点数之后调一次它的 Tick，刷出时登记、收回前注销；
//   官方角色倒下时把它最后见到的位置报给它当尸体（官方 DestroyOnDead 0.5 秒就销毁，每秒一次的点数常常只见得到上一秒的位置）。
// 2026-12-01 P7（计划 6.7）三张 Mod 图：潮闸镇、末班编组站的刷点是各图开局报进 BestiaryRoster 的守备槽位，加环上兜底；
//   天空岛只认数据表的固定出没点（haunts），玩家走到环的内外圈之间才刷、不在环上兜底；三张图判夜读 SkyIslandNight（和画面同一个口径）。
//   每只刷出来的记下刷点来源（官方 / 守备槽位 / 环上 / 出没点），RAID_CLOSE 与全自动验收读回。
// 世界事件（赤月夜、斥候逃脱、兽潮，P8）在 Events/BestiaryRaidEvents.cs（partial）：这里各一行接点，挡法与造怪六步同上，事件只加快、只换家族、不加上限。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Text;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    /// <summary>刷点来源（P7 读数）：官方关卡点位与官方角色出生处、Mod 图开局报的守备槽位、环上兜底取的、天空岛固定出没点。</summary>
    internal enum BestiaryPointSource { None = 0, Official, Garrison, Ring, Haunt }

    internal sealed partial class BestiaryRaid : IDisposable
    {
        private struct Live
        {
            internal BestiaryMember Member;
            internal int Family;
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
        /// <summary>岚染比例（数据表 stormVariant；P6 StormSurgeVariants.Roll 读）。</summary>
        private readonly BestiaryStormRatios stormRatios;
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
        private readonly int[] slotSpawned = new int[(int)BestiarySlot.Mimic + 1];
        private readonly BestiaryEcology ecology;
        /// <summary>地图图钉（计划 6.12）：稀有、精英领队刷出来就标，巢穴、Boss 遭遇与事件也挂在这一份上，出图随本趟一起摘。</summary>
        private readonly BestiaryMapPins pins = new BestiaryMapPins();
        private readonly BestiaryLairs lairs;
        private readonly List<Live> live = new List<Live>();
        /// <summary>与 roster.Officials 同下标：上一秒见到的位置（倒下后被销毁时报尸体用）。</summary>
        private readonly List<Vector3> officialLastSeen = new List<Vector3>();
        private readonly List<int> candidates = new List<int>();
        /// <summary>只认固定出没点的群系（天空岛）的刷点；别的群系为 null，刷点用 roster.Points。</summary>
        private readonly List<BestiaryPoint> haunts;
        /// <summary>按来源分的刷出只数（下标是 BestiaryPointSource）；TrySpawn 选好点后交给 Spawn 的那一只的来源。</summary>
        private readonly int[] sourceSpawned = new int[(int)BestiaryPointSource.Haunt + 1];
        private BestiaryPointSource pendingSource, firstSource;
        private BestiaryCensus census;
        private BestiaryPickContext context;
        /// <summary>正在补手下的精英：领队、手下家族、还差几只、子场景、补到什么时候为止。</summary>
        private BestiaryMember packLeader;
        private int packFamily = -1, packLeft, packScene;
        private float packUntil;
        private int followersSpawned;
        private BestiarySpawnBlock lastBlock = BestiarySpawnBlock.Warmup;
        private int inFlight, attempts, spawned, overTicks, unreachable;
        /// <summary>按实际死亡顺序记箱子配额与超额的有效死亡。收回和幼体都不计。</summary>
        private int lootUsed, noLootDown;
        private float lastSpawnAt = float.NegativeInfinity;
        private float lastSpawnDistance = -1f;
        private bool frozen, disposed, warned;

        internal int FamilyCount { get { return families.Count; } }

        /// <summary>本趟的地图图钉（P2 的小工具；别的包挂图钉都经它）。</summary>
        internal BestiaryMapPins Pins { get { return pins; } }
        /// <summary>上一秒挑家族用的时段（官方 TimeOfDayController.AtNight / Mod 图 SkyIslandNight，含 Dev 场景覆盖）：地图 Boss 遭遇的「只在夜里」读它（P10）。</summary>
        internal bool AtNightNow { get { return context.AtNight; } }
        internal BestiaryLairs Lairs { get { return lairs; } }

        /// <summary>本趟有没有掷中的稀有家族。</summary>
        internal bool RareHere
        {
            get
            {
                for (int i = 0; i < rareRolled.Length; i++) if (rareRolled[i]) return true;
                return false;
            }
        }

        internal BestiaryRaid(LevelManager level, BestiaryBiome biome, BestiaryCatalogData catalog, BestiaryRoster roster, int seed, float now, int lootBudget,
            BestiaryLairMemory lairMemory)
        {
            Level = level;
            Biome = biome;
            Seed = seed;
            this.roster = roster;
            openedAt = now;
            this.lootBudget = lootBudget;
            // 岚潮后（开图快照）各图 +2、风暴区 +3，仍不超过硬顶，也仍在 BestiaryCeiling 之下（P6）。
            aliveCap = StormSurgeRules.AliveCapOf(biome, StormSurgeState.AfterFlip);
            stormRatios = catalog.StormRatios;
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
            AppendSharedFamilies(catalog, all);
            LocalizeWindscar(all, biome.Id);
            foreach (BestiaryFamily family in all)
            {
                // 巢穴主也进家族表（造怪、招式、计数共用），但不走环带挑选：BestiaryRules.Eligible 对 Lair 恒为 false，由 BestiaryLairs 定点刷。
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
            if (biome.UsesHaunts)
            {
                // Mod 图的角色都建在场景包那张场景里（子场景 -1，和守备队的 CreateCharacterAsync 同一口径）。
                haunts = new List<BestiaryPoint>(biome.Haunts.Count);
                foreach (BestiaryHauntSite h in biome.Haunts) haunts.Add(new BestiaryPoint { Position = new Vector3(h.X, h.Y, h.Z), Scene = -1 });
            }
            ecology = new BestiaryEcology(families, seed, biome.Tier);
            int bossIndex = -1;
            for (int i = 0; i < families.Count; i++) if (families[i].Slot == BestiarySlot.Lair) { bossIndex = i; break; }
            lairs = new BestiaryLairs(biome, bossIndex >= 0 ? families[bossIndex] : null, bossIndex, seed, lairMemory, pins);
            OpenMimics();
        }

        /// <summary>本趟有 BossRush 模式占了地图：之后不再刷，没交手的陆续收回，交过手的留到出图。</summary>
        internal void Freeze()
        {
            if (frozen) return;
            frozen = true;
            EndEvents();
            Debug.Log(BestiaryData.LogPrefix + "RAID_FREEZE biome=" + Biome.Id + " spawned=" + spawned);
        }

        // ---------------- 每秒一次 ----------------

        /// <summary>
        /// player 为空表示这一秒不在可玩的出击里（主角倒下、模式占图）：只在冻结时收回没交手的。
        /// 玩家所在子场景读不出来（官方正在加载子场景）时这一秒什么都不做，免得把子场景里的怪当成「不在同一子场景」收回。
        /// </summary>
        internal void Tick(CharacterMainControl player, float now, float density)
        {
            if (disposed) return;
            pins.Tick();
            int playerScene;
            if (!TryPlayerScene(out playerScene)) return;
            lost.Tick(playerScene);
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
            lairs.Tick(player, playerScene);
            DismissOrphans();
            if (frozen)
            {
                RecallUnengaged(player, playerScene);
                lastBlock = BestiarySpawnBlock.Frozen;
                return;
            }
            context = PickContext(now);
            TickEvents(player, playerScene, now);
            // 兽潮至少要有一只能打。第一只优先使用自己腾出的格子；已有目标后仍按原顺序补手下、巢穴和斥候。
            if (horde && hordeMembers.Count == 0 && ContinueHorde(player, playerScene, now)) return;
            if (ContinuePack(player, now)) return;
            int lair = lairs.Due(player, playerScene);
#if BOSSRUSH_DEV
            // 全自动独立家族展示期间（DevHoldNatural）巢穴补刷与普通刷怪让位；补手下、代刷、事件与拟态照常（各自一次性、由各自阶段验）。
            bool hold = DevHolding();
            if (hold) lair = -1;
            ecology.ScenesHeld = hold;
#endif
            if (lair >= 0) { TrySpawnLair(lair, player, playerScene); return; }
            if (ContinueBrood(player, playerScene, now)) return;
            if (ContinueEvents(player, playerScene, now)) return;
            if (ContinueMimic(player, playerScene, now)) return;
            if (ContinueScene(player, playerScene, now)) return;
            lastBlock = BestiaryRules.CanSpawn(Biome, aliveCap, census, now - openedAt,
                BestiaryEventRules.SinceLastSpawn(now - lastSpawnAt, redMoon), frozen, redMoon ? BestiaryRules.DefaultSpawnDensity : density);
#if BOSSRUSH_DEV
            if (hold) return;
#endif
            if (lastBlock == BestiarySpawnBlock.None) TrySpawn(player, playerScene, now);
        }

        /// <summary>每帧（BestiaryRuntimeModule.OnUpdate）：专属招式的预警、抛物、区域、冲撞与到期；没有在跑的时只做几次整数判断。</summary>
        internal void Frame(float now)
        {
            if (disposed) return;
            if (!frozen && Time.deltaTime > 0f) BestiaryFxPreparation.PrepareNextLayer();
            ecology.Frame(now);
            lairs.Frame(now, Time.deltaTime);
            pins.Frame();
            FrameEvents(now);
        }

        /// <summary>巢穴主（6.2）：不走环带，在巢穴中心定点刷，带手下；上限满了先收回一只没交手的，下一秒再刷。</summary>
        private void TrySpawnLair(int site, CharacterMainControl player, int playerScene)
        {
            int pick = lairs.BossIndex;
            if (pick < 0 || basesByFamily[pick].Count == 0) return;
            if (!lairs.PrepareBody()) return;
            Vector3 at = player.transform.position;
            if (BestiaryRules.CanSpawnFollower(aliveCap, census, frozen) != BestiarySpawnBlock.None)
            {
                RecallOneForCeiling(at, playerScene);
                return;
            }
            Vector3 center = lairs.Center(site), position;
            if (!SpawnPositionHelper.TryResolveReachableFrom(center, at, 1.5f, 0f, out position)) position = center;
            attempts++;
            BestiaryFamily family = families[pick];
            int packSize = packIndex[pick] >= 0 ? Math.Max(0, BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room)) : 0;
            lairs.BeginSpawn(site);
            Spawn(pick, PickSource(pick), position, playerScene, Facing(at, position), null, packSize);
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
                if (!BestiaryRoster.Awake(c, at, sleep)) continue;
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

        /// <summary>官方 OnDead 前缀使用这一趟的顺序结算。只接管已登记的成员。</summary>
        internal void SettleMemberLoot(CharacterMainControl character, DamageInfo info)
        {
            if (disposed || character == null || character.IsMainCharacter) return;
            BestiaryMember member = character.GetComponent<BestiaryMember>();
            if (member == null) return;
            for (int i = 0; i < live.Count; i++)
            {
                if (!ReferenceEquals(live[i].Member, member)) continue;
                bool eligible = !BestiaryEcology.IsBrood(member);
                if (!member.LootDeath.TrySettle(eligible, lootBudget, ref lootUsed)) return;
                character.dropBoxOnDead = member.LootDeath.WithBox;
#if BOSSRUSH_DEV
                member.DevDropEligible = eligible;
#endif
                if (eligible)
                {
                    if (!character.dropBoxOnDead) noLootDown++;
                    BestiaryDrops.OnMemberDown(families[live[i].Family], character, info, member);
                }
                else if (live[i].Family == redMoonFamily && member.LootDeath.WithBox) redMoonBroodLoot++;
                return;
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
                    live.RemoveAt(i);
                    continue;
                }
                CharacterMainControl c = member.Character;
                float d2 = (c.transform.position - at).sqrMagnitude;
                if (BestiaryRules.FarNow(Biome, d2, FullHealth(c), SameScene(m.Scene, playerScene))) { if (m.FarSince < 0f) m.FarSince = now; }
                else m.FarSince = -1f;
                if (BestiaryRules.RecallDue(m.FarSince, now))
                {
#if BOSSRUSH_DEV
                    // FarNow 同时处理跨子场景；03 只认本子场景仍满血、真正跑远的目标。
                    member.DevRecalledForDistance = SameScene(m.Scene, playerScene) && FullHealth(c)
                        && d2 > Biome.RecallDistance * Biome.RecallDistance;
#endif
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

        private bool RecallOneForCeiling(Vector3 at, int playerScene, BestiaryMember keep = null)
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live m = live[i];
                if (ReferenceEquals(m.Member, keep)) continue;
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

        /// <summary>收回：直接销毁，不掉东西、不算击杀；不占尸体箱配额。克隆随身份标记一起销毁。</summary>
        private void Recall(int index, Live m)
        {
            live.RemoveAt(index);
            recalledByFamily[m.Family]++;
            ecology.Forget(m.Member);
            lairs.Forget(m.Member);
            pins.RemoveOn(m.Member.Character);
            ForgetEvent(m.Member);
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

        /// <summary>跨帧入口和异步回收时按当前角色点数；不修改每秒清点的尸体、收回或选怪状态。</summary>
        private BestiarySpawnBlock SpawnBlockNow(bool completing = false)
        {
            if (disposed || frozen) return BestiarySpawnBlock.Frozen;
            if (!completing && inFlight > 0) return BestiarySpawnBlock.InFlight;
            var current = new BestiaryCensus { OfficialCeiling = roster.Ceiling.Value };
            for (int i = 0; i < live.Count; i++)
            {
                BestiaryMember member = live[i].Member;
                if (member == null || !member.Alive) continue;
                current.Alive++;
                if (member.Character.gameObject.activeInHierarchy) current.Active++;
            }
            List<CharacterMainControl> officials = roster.Officials;
            CharacterMainControl player = CharacterMainControl.Main;
            float sleep = player == null ? float.PositiveInfinity : BestiaryRoster.SleepRadius();
            Vector3 at = player == null ? Vector3.zero : player.transform.position;
            for (int i = 0; i < officials.Count; i++)
            {
                CharacterMainControl c = officials[i];
                if (c != null && BestiaryRoster.Awake(c, at, sleep) && c.Health != null && !c.Health.IsDead) current.OfficialActive++;
            }
            return BestiaryRules.CanSpawnFollower(aliveCap, current, false);
        }

        private bool TrySpawnPlayer(int scene, out CharacterMainControl player)
        {
            player = null;
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            UnityEngine.SceneManagement.Scene current;
            string modScene;
            int playerScene;
            return module != null && LevelManager.Instance == Level && ReferenceEquals(module.Raid, this) && !BossRushMapSelectionHelper.HasPendingEntryFlow
                && module.RaidNow(out player, out current, out modScene) && TryPlayerScene(out playerScene) && SameScene(scene, playerScene);
        }

        // ---------------- 刷一只 ----------------

        private void TrySpawn(CharacterMainControl player, int playerScene, float now)
        {
            attempts++;
            int pick = RedMoonPick(BestiaryRules.PickFamily(families, pickWeights, spawnedByFamily, rareRolled, context, Seed, attempts));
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
            BestiaryPointSource source;
            if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return; }
            lastSpawnAt = now;
            pendingSource = source;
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
                return !ecology.BroodPending; // 贴脸打时手下补不出来：先让裂开的小块出来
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

        private bool TryPickPoint(Vector3 at, int playerScene, float now, out Vector3 position, out int scene, out BestiaryPointSource source)
        {
            position = Vector3.zero;
            scene = -1;
            source = BestiaryPointSource.None;
            // 整轮早退：玩家站在台面、楼梯上时锚点吸不上导航面，任何点都判不可达（与逐点调用结果相同），下一秒再试。
            if (!SpawnPositionHelper.IsReachableAnchor(at)) return false;
            // 天空岛（计划 6.7）只认固定出没点：不用守备槽位，环的内外圈当走近触发带，判据与别的图同一套。
            List<BestiaryPoint> points = haunts ?? roster.Points;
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
                float snap = haunts != null ? 4f : 1.5f;
                if (!SpawnPositionHelper.TryResolveReachableFrom(p.Position, at, snap, 0f, out resolved)) { unreachable++; continue; }
                if (haunts != null && (Mathf.Abs(resolved.y - p.Position.y) > 2.5f || !BestiaryRules.InRing(Biome, (resolved - at).sqrMagnitude)
                    || NearAnyAlive(resolved))) continue;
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
                source = haunts != null ? BestiaryPointSource.Haunt : p.Sampled ? BestiaryPointSource.Ring
                    : Biome.Official ? BestiaryPointSource.Official : BestiaryPointSource.Garrison;
                return true;
            }
            // 天空岛不在环上兜底：浮岛之间不连通，环上取点大多落在空处。
            if (haunts != null || routed) return false;
            // 刷怪环里没有能用的官方点位：在环上取点兜底，同一套可达判据，真算路仍是每秒最多一次。
            if (!TrySamplePoint(at, playerScene, out position)) return false;
            scene = playerScene;
            source = BestiaryPointSource.Ring;
            return true;
        }

        /// <summary>环上兜底取点：散列取 MaxSamplesPerTick 个方向，往下打到地面，吸到 A* 可走面并与玩家连通，再真算一条路；通过的记成已核刷点。</summary>
        private bool TrySamplePoint(Vector3 at, int playerScene, out Vector3 position)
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
                if (!FieldAdventureRoute.IsWalkable(at, resolved)) { unreachable++; return false; }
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

        /// <summary>官方图读官方 TimeOfDayController.AtNight；三张 Mod 图读 SkyIslandNight（和它们的光照同一个钟、同一个口径，计划 6.7）。</summary>
        private bool AtNight()
        {
            try
            {
                if (!Biome.Official) return SkyIslandNight.IsNight(SkyIslandLighting.ClockHours());
                return TimeOfDayController.Instance != null && TimeOfDayController.Instance.AtNight;
            }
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
        /// <param name="brood">机制库代刷的幼体才有（分裂 / 蛋 / 召唤，见 Mechanics/BestiaryRaidBrood.cs）：不掉箱、不占掉落预算、不复核 25 m。</param>
        private async void Spawn(int familyIndex, CharacterRandomPreset source, Vector3 position, int scene, Vector3 facing, BestiaryMember leader, int packSize,
            BestiaryBroodRequest brood = default(BestiaryBroodRequest), BestiaryEventTag tag = BestiaryEventTag.None,
            float minimumDistance = BestiaryRules.OfficialMinSpawnDistance, Action<bool> completed = null, Func<bool> stillRequested = null)
        {
            BestiaryFamily family = families[familyIndex];
            // 刷点来源只属于 TrySpawn 发起的那一只（同步段里取走，手下、巢穴主、幼体都是 None）。
            BestiaryPointSource pointSource = pendingSource;
            pendingSource = BestiaryPointSource.None;
            CharacterRandomPreset clone = null;
            CharacterMainControl created = null;
            // 巢穴主裂出来的小块不是巢穴主：不归巢穴登记，走官方 AI，身体照装。
            bool retained = false, reserved = false, boss = family.Slot == BestiarySlot.Lair && brood.Kind == BestiaryBroodKind.None;
            try
            {
                lastBlock = SpawnBlockNow();
                CharacterMainControl main;
                if (lastBlock != BestiarySpawnBlock.None || !TrySpawnPlayer(scene, out main)) return;
                // P6 岚潮：精英的手下跟着领队，代刷的不另掷。
                bool storm = StormSurgeVariants.Roll(stormRatios, family, leader, brood.Kind != BestiaryBroodKind.None, Seed, 7919 + spawned * 31 + inFlight);
                inFlight++;
                reserved = true;
                // 1–2. 克隆官方底模，在克隆上调参。名字里必须留着「(Clone)」：BossRush 的 Boss 池扫描靠它跳过运行时克隆（审查 B7）。
                clone = UnityEngine.Object.Instantiate(source);
                clone.name = source.name + "(Clone) BossRush_Bestiary_" + family.Id;
                clone.setActiveByPlayerDistance = false;
                clone.dropBoxOnDead = false;
                BestiaryActors.Tune(clone, family, storm);
                if (boss) lairs.TuneBoss(clone);
                StormSurgeVariants.TuneClone(clone, family, storm, Biome.Tier);
                TuneMechanics(clone, family, brood);
                // 3. 官方创建：传点的子场景，角色归到那个子场景下。
                created = await clone.CreateCharacterAsync(position, facing, scene, null, false);
                if (created == null || created.Health == null || created.Health.IsDead || !TrySpawnPlayer(scene, out main)
                    || (stillRequested != null && !stillRequested())) return;
                lastBlock = SpawnBlockNow(completing: true);
                if (lastBlock != BestiarySpawnBlock.None) return;
                float min = brood.Kind == BestiaryBroodKind.None ? minimumDistance : 0f;
                if ((created.transform.position - main.transform.position).sqrMagnitude < min * min) return;
                // 4. 解除距离休眠（契约 §7.1；克隆已关 setActiveByPlayerDistance，这里兜底摘掉任何残留登记）。
                SpawnedEnemyActivationHelper.ReleaseFromPlayerDistanceSleep(created);
                // 5–6. 定阵营与 §4.5 安全网、换装、体型、身份标记（BestiaryActors.Adopt）。
                BestiaryMember member = BestiaryActors.Adopt(created, family);
                if (member == null) return;
                StormSurgeVariants.OnCreated(created, member, family, source, storm, leader == null, brood.Kind != BestiaryBroodKind.None, Seed, spawned);
                // 巢穴主：停官方 AI、装自制身体；缺资源硬失败，这只不刷（finally 里销毁）。
                if (boss && !lairs.OnBossCreated(member, created.transform.position)) return;
                if (!boss && !OnEventCreated(member, family, brood)) return;
                if (stillRequested != null && !stillRequested()) return;
                // 险境倍率、词缀与护卫放在确认刷成之后：硬失败销毁的这只不留挂件。
                RaidTierEnemyScaling.OnBestiaryMember(created, boss);
                member.Preset = clone;
                clone = null;
                live.Add(new Live { Member = member, Family = familyIndex, Scene = scene, FarSince = -1f });
                retained = true;
                spawnedByFamily[familyIndex]++;
                spawned++;
                if (pointSource != BestiaryPointSource.None)
                {
                    sourceSpawned[(int)pointSource]++;
                    if (firstSource == BestiaryPointSource.None) firstSource = pointSource;
                }
                if (leader != null) followersSpawned++;
                else if (brood.Kind == BestiaryBroodKind.None) slotSpawned[(int)family.Slot]++;
                if (brood.Kind != BestiaryBroodKind.None) ecology.MarkBrood(member, brood);
                ecology.OnSpawned(member, familyIndex, leader != null && leader.Alive ? leader : null);
                // 6.12：稀有家族和精英领队刷出来就标在地图上，跟着走（手下不标）。
                if (leader == null && (family.Slot == BestiarySlot.Rare || family.Slot == BestiarySlot.Elite))
                    pins.PinOn(created, scene, family.NameKey, family.Slot == BestiarySlot.Rare ? BestiaryPinStyle.Rare : BestiaryPinStyle.Other);
                OnEventSpawned(member, familyIndex, created, scene, leader, brood, tag);
                if (packSize > 0)
                {
                    packLeader = member;
                    packFamily = packIndex[familyIndex];
                    packLeft = packSize;
                    packScene = scene;
                    packUntil = Time.time + BestiaryRules.PackGiveUpSeconds;
                }
                lastSpawnDistance = main != null ? Vector3.Distance(created.transform.position, main.transform.position) : -1f;
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "刷出 " + family.Id + " 底模 " + source.name + " 离玩家 " + lastSpawnDistance.ToString("0.0")
                    + " m，子场景 " + scene + (leader != null ? "，手下" : "") + (packSize > 0 ? "，带 " + packSize + " 个手下" : ""));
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
                    if (boss) lairs.SpawnFailed();
                    if (created != null) { created.gameObject.SetActive(false); UnityEngine.Object.Destroy(created.gameObject); }
                }
                if (clone != null) UnityEngine.Object.Destroy(clone, created != null ? 0.1f : 0f);
                if (reserved) inFlight--;
                if (completed != null)
                {
                    try { completed(retained); }
                    catch (Exception e) { Debug.LogWarning(BestiaryData.LogPrefix + "刷怪结果回报失败 " + family.Id + "：" + e.Message); }
                }
            }
        }

        /// <summary>RAID_CLOSE 日志的一行汇总（正式构建也写，实机复盘用）。</summary>
        internal string Summary()
        {
            int down = 0, recalled = 0;
            for (int i = 0; i < families.Count; i++) { down += downByFamily[i]; recalled += recalledByFamily[i]; }
            return "spawned=" + spawned + " down=" + down + " recalled=" + recalled + " alive=" + live.Count
                + " ceiling=" + roster.Ceiling.Value + " overTicks=" + overTicks
                + " loot=" + lootUsed + "/" + lootBudget + " lootDown=" + lootUsed + " noLootDown=" + noLootDown
                + " unreachable=" + unreachable + " points=" + roster.Points.Count
                + " officialPoints=" + roster.OfficialPoints + " sampledPoints=" + roster.SampledPoints
                + " night=" + slotSpawned[(int)BestiarySlot.Night] + " weather=" + slotSpawned[(int)BestiarySlot.Weather]
                + " rare=" + slotSpawned[(int)BestiarySlot.Rare] + "(rolled=" + RareHere + ")"
                + " elite=" + slotSpawned[(int)BestiarySlot.Elite] + " followers=" + followersSpawned
                + " garrisonSlots=" + roster.GarrisonSlots + " fromOfficial=" + sourceSpawned[(int)BestiaryPointSource.Official]
                + " fromGarrison=" + sourceSpawned[(int)BestiaryPointSource.Garrison] + " fromRing=" + sourceSpawned[(int)BestiaryPointSource.Ring]
                + " fromHaunt=" + sourceSpawned[(int)BestiaryPointSource.Haunt] + " first=" + firstSource;
        }

#if BOSSRUSH_DEV
        // ---------------- F3 验收引导的只读观测（Dev 构建） ----------------

        /// <summary>只读（P7 全自动验收读回）：本趟第一只按刷点刷出来的从哪来；某一来源刷出了几只；性能上限；Mod 图报进来的守备槽位数；出没点数。</summary>
        internal BestiaryPointSource FirstSource { get { return firstSource; } }
        internal int SpawnedFrom(BestiaryPointSource source) { return sourceSpawned[(int)source]; }
        internal int CeilingValue { get { return roster.Ceiling.Value; } }
        internal int GarrisonSlots { get { return roster.GarrisonSlots; } }
        // 独立家族用例从空的百兽志名额开始。只收本出击管理的活体，官方角色与正常刷怪上限保留。
        internal void DevResetFamilyTrial()
        {
            for (int i = live.Count - 1; i >= 0; i--)
                if (live[i].Member != null && live[i].Member.Alive) Recall(i, live[i]);
        }

        internal IList<CharacterMainControl> DevOfficials { get { return roster.Officials; } }
        internal int DevSpawnedCount { get { return spawned; } }
        internal void DevCollectRecallTargets(List<BestiaryMember> targets)
        {
            int scene;
            CharacterMainControl player = CharacterMainControl.Main;
            if (player == null || !TryPlayerScene(out scene)) return;
            foreach (Live m in live)
            {
                if (m.FarSince >= 0f || m.Member == null || !m.Member.Alive || !FullHealth(m.Member.Character) || !SameScene(m.Scene, scene)) continue;
                if (Vector3.Distance(m.Member.Character.transform.position, player.transform.position) < Biome.RecallDistance)
                    targets.Add(m.Member);
            }
        }
        internal int HauntCount { get { return haunts != null ? haunts.Count : 0; } }

        /// <summary>某处离本趟活着的百兽志怪最近有多远；一只都没有时是 float.MaxValue。只读。</summary>
        internal float DevClearance(Vector3 at)
        {
            float nearest = float.MaxValue;
            foreach (Live m in live)
                if (m.Member != null && m.Member.Alive) nearest = Mathf.Min(nearest, Vector3.Distance(m.Member.Character.transform.position, at));
            return nearest;
        }

        /// <summary>
        /// 全自动「跑远」找落点（只读）：候选是调用方给的几处，再追加本趟玩家所在子场景的刷点；先只看和 from 连通的（A* 同一连通区），
        /// 挑离活着的百兽志怪最远的一处；都不连通（主角站在台面上，吸不上导航面）时不看连通再挑一遍。
        /// </summary>
        internal void DevFarthestLanding(Vector3 from, List<Vector3> candidates, out Vector3 best, out float clearance, Vector3? subject = null)
        {
            int scene;
            if (TryPlayerScene(out scene))
                foreach (BestiaryPoint p in haunts ?? roster.Points)
                    if (SameScene(p.Scene, scene)) candidates.Add(p.Position);
            best = from;
            clearance = -1f;
            for (int pass = 0; pass < (subject.HasValue ? 1 : 2) && clearance < 0f; pass++)
                foreach (Vector3 at in candidates)
                {
                    Vector3 landed = at;
                    if (pass == 0 && !SpawnPositionHelper.TryResolveReachableFrom(at, from, 3f, 0f, out landed)) continue;
                    float c = subject.HasValue ? Vector3.Distance(subject.Value, landed) : DevClearance(landed);
                    if (c <= clearance) continue;
                    clearance = c;
                    best = landed;
                }
        }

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
            s.LootDown = lootUsed;
            s.NoLootDown = noLootDown;
            // 刚倒下、下一秒才清点的也算倒下（官方 Health.DestroyOnDead 之后身份标记可能已经是空引用）。
            foreach (Live m in live)
            {
                if (m.Member == null || !m.Member.Alive)
                {
                    s.Dead++;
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

        /// <summary>
        /// 百兽志全自动验收 spawn：在主角前方约 <paramref name="meters"/> 米刷一只指定家族，跳过挑家族的概率、槽位与环带；
        /// 普通试刷与编队遵守官方起刷距离；仅持有验收写门的展示步骤可在近景创建单体，仍检查预算和在途。
        /// 发起了返回 null，没发起返回原因。精英照常带手下。
        /// </summary>
        internal string DevSpawnFamily(string familyId, float meters, bool showcase = false,
            Func<bool> currentTrial = null, Action<bool> completed = null, Vector3? trialPosition = null)
        {
            if (disposed) return "raid_closed";
            int pick = -1;
            for (int i = 0; i < families.Count; i++)
                if (string.Equals(families[i].Id, familyId, StringComparison.Ordinal)) { pick = i; break; }
            if (pick < 0) return "family_not_in_this_biome";
            if (basesByFamily[pick].Count == 0) return "family_has_no_base";
            CharacterMainControl player = CharacterMainControl.Main;
            int playerScene;
            if (player == null || !TryPlayerScene(out playerScene)) return "no_player_scene";
            // 主角倒下后 Spawn 的 TrySpawnPlayer 必然失败、当场丢弃：直接报出来，不再让调用方等成 spawn_discarded。
            if (player.Health == null || player.Health.IsDead) return "player_dead";
            BestiarySpawnBlock block = SpawnBlockNow();
            if (block != BestiarySpawnBlock.None) return "blocked_" + block;
            Vector3 at = player.transform.position, forward = player.transform.forward;
            // 锚点吸不上导航面时下面每个候选都判不可达；单独报出来，调用方把主角挪回可走面再试。
            if (!SpawnPositionHelper.IsReachableAnchor(at)) return "player_off_navmesh";
            forward.y = 0f;
            forward = forward.sqrMagnitude > 0.01f ? forward.normalized : Vector3.forward;
            string gate;
            if (showcase && !F3GameplayValidationRunner.AutotestWriteAllowed(out gate)) return gate;
            if (showcase && (currentTrial == null || !currentTrial())) return "showcase_ended";
            if (trialPosition.HasValue && (currentTrial == null || !currentTrial()
                || !F3GameplayValidationRunner.AutotestWriteAllowed(out gate))) return "trial_ended";
            // 领队先在通常距离等生产管线补齐手下。普通展示目标就近刷；首刷、性能、自然生态仍用原距离。
            bool close = showcase && families[pick].PackFamily == null;
            Camera camera = !close ? null : GameCamera.Instance != null ? GameCamera.Instance.renderCamera : Camera.main;
            if (close && camera != null)
            {
                Vector3 heading = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
                if (heading.sqrMagnitude > 0.01f) forward = heading.normalized;
            }
            float minimum = close ? 3f : BestiaryRules.OfficialMinSpawnDistance;
            float distance = close ? 6f : Mathf.Max(meters, minimum + 2f);
            float min = minimum * minimum;
            // 候选：整圈八个方向（每 45°，前方优先、左右交替，连续展示多个演员时错开首选方位），每个方向先试主角同高的点，
            // 再试从上方往下打到地面的点（坡地、台阶上同高点吸不上导航面）；之后是本趟同子场景的刷点，按离要的距离远近排。
            // 2026-12-01 实机：普通试刷只试前方 ±140° 同高点，室内与坡地 11 步 no_reachable_point，同时自然刷怪在官方刷点照常刷出。
            var candidates = new List<Vector3>(24);
            if (trialPosition.HasValue) candidates.Add(trialPosition.Value);
            int ground = GameplayDataSettings.Layers.groundLayerMask;
            for (int k = 0; k < 8; k++)
            {
                int direction = close ? (k + attempts % 3) % 8 : k;
                float angle = ((direction + 1) / 2) * (direction % 2 == 0 ? 1f : -1f) * 45f;
                Vector3 raw = at + Quaternion.Euler(0f, angle, 0f) * forward * distance;
                candidates.Add(raw);
                RaycastHit hit;
                if (Physics.Raycast(raw + Vector3.up * SampleRayHeight, Vector3.down, out hit, SampleRayHeight * 2f, ground, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(hit.point.y - raw.y) > 0.5f) candidates.Add(hit.point);
            }
            int directional = candidates.Count;
            var points = new List<Vector3>();
            foreach (BestiaryPoint p in haunts ?? roster.Points)
            {
                float d2 = (p.Position - at).sqrMagnitude;
                if (SameScene(p.Scene, playerScene) && d2 >= min && (!close || d2 <= 81f)) points.Add(p.Position);
            }
            points.Sort((a, b) => Mathf.Abs(Vector3.Distance(a, at) - distance).CompareTo(Mathf.Abs(Vector3.Distance(b, at) - distance)));
            for (int i = 0; i < points.Count && i < 16; i++) candidates.Add(points[i]);
            for (int k = 0; k < candidates.Count; k++)
            {
                Vector3 position;
                if (!SpawnPositionHelper.TryResolveReachableFrom(candidates[k], at, 1.5f, 0f, out position)
                    || (position - at).sqrMagnitude < min) continue;
                if (close && (Vector3.Distance(position, at) > 9f || Mathf.Abs(position.y - at.y) > 2f)) continue;
                // 刷点兜底不在画面里也收：取景由执行器移动主角完成。
                if (close && k < directional && !F3GameplayValidationRunner.BestiaryPointInView(camera, position + Vector3.up * 0.8f)) continue;
                attempts++;
                BestiaryFamily family = families[pick];
                int packSize = (family.Slot == BestiarySlot.Elite || family.Slot == BestiarySlot.Lair) && packIndex[pick] >= 0
                    ? Math.Max(0, BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room)) : 0;
                if (showcase && family.PackFamily != null && packSize < 1) return "blocked_pack_room";
                if (family.Slot == BestiarySlot.Lair)
                {
                    if (!lairs.PrepareBody()) return lairs.LastFailure ?? "lair_retry_pending";
                    lairs.BeginSpawn(-1);
                }
                Spawn(pick, PickSource(pick), position, playerScene, Facing(at, position), null, packSize,
                    minimumDistance: minimum, completed: completed, stillRequested: currentTrial);
                return null;
            }
            return "no_reachable_point";
        }

        /// <summary>只读：这一趟某一类招式放过几次（全自动验收判「这个家族的招式放出来了」）。</summary>
        internal int DevAbilityUses(BestiaryAbilityKind kind) { return ecology.DevAbilityUses(kind); }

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
                .Append(L10n.T("　倒下：掉箱 ", "  down: with box ")).Append(lootUsed)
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
                case BestiarySlot.Mimic: return L10n.T("（拟态）", " (mimic)");
                default: return string.Empty;
            }
        }
#endif

        /// <summary>
        /// 关闭这一趟：只清引用（习性层先把改过的官方 AI 字段还原）。场上的百兽志怪自己持有克隆，跟着角色销毁；关卡没了时它们随场景一起没了，
        /// 模组中途卸载时普通敌人留场；停用了官方 AI 的巢穴主随驱动退场。在途的角色回来时看到 disposed 会自己销毁。
        /// </summary>
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            DisposeMimics();
            ecology.Dispose();
            lairs.Dispose();
            DisposeEvents();
            pins.Dispose();
            EndPack();
            live.Clear();
            candidates.Clear();
            officialLastSeen.Clear();
            BestiaryFxPreparation.Release();
        }
    }
}
