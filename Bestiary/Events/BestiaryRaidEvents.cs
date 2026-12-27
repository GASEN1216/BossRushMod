// ============================================================================
// BestiaryRaidEvents.cs - 百兽志世界事件的运行时（P8）：赤月夜、斥候逃脱、兽潮（BestiaryRaid 的 partial）
// ============================================================================
// 判据都在 BestiaryEventRules.cs（纯函数，回归夹具 BestiaryRules 逐条执行）；这里只记账与接线，BestiaryRaid.cs 里各一行：
//   构造：全图共用的家族（斥候无人机）也进本趟家族表（AppendSharedFamilies）；
//   每秒（Tick 里挑环境之后、补手下之前）记账 TickEvents：开图第一秒掷骰、天亮收赤月夜、黎明掷兽潮、破门、斥候逃没逃、猎杀队与兽潮盯人、兽潮计数；
//   空场兽潮优先取首个可用名额，其余事件在代刷之后调度；栖息地的窝醒来挑家族时经 RedMoonPick（赤月夜每两只换一只赤月夜家族；
//   2026-12-19 改固定栖息地后没有刷新间隔了，原「刷新 ×2」随之取消）；Spawn 造好后 OnEventCreated（事件家族装身体，装不上这只不刷）、
//   入列后 OnEventSpawned（记账、图钉）；Recall 前 ForgetEvent；每帧 FrameEvents（画事件身体、判斥候被打下）；Dispose 里 DisposeEvents。
// 刷怪一律经同一个 Spawn，挡法一律 CanSpawnFollower（存活上限、性能上限 BestiaryCeiling、在途、冻结）：事件只换家族，不加上限。
//   斥候：开图 ScoutDelay 秒后在刷怪环里刷一只、标稀有图钉；见人就逃（数据表 flee 特质，习性层管）；惊动过、跑出 60 m 就收回并记时，
//     60 秒后在刷怪环里刷本群系精英带手下（猎杀队，朱砂图钉），每秒盯上玩家（BestiaryEcology.Engage）直到打完；打下斥候就不来，重击手感。
//   兽潮：号角（BestiaryBeastTideHornUsage）或黎明掷中开；来向按种子取一个落脚点（朱砂图钉 + 扬尘），按空出来的名额一批批在落脚点身边补，
//     打倒满 24 只收场，多掉一份巢穴核（BestiaryDrops.Grant，HordeReward）、重击手感；期间普通刷怪让位；进度条 BestiaryHordeHud。
//     打倒按每秒清点（成员活不活着）记，不订全局死亡事件；被收回的不算打倒，下一批补回来。
//   赤月夜：开图时夜里、打过巢穴主、掷中约 1/9 才开；天色 BestiaryFxRedMoonSky、横幅；丧尸类在追人时开 2 m 内的普通门（BestiaryRedMoonDoors），
//     收场时复核钥匙门 / 任务门的关卡数据没变；天亮或出图收场。
// 只在正常出击里、只存在这一趟的内存（Q21），不写存档；不加 Harmony。没有事件时：每秒几次布尔判断，每帧一次计数判断（O(1)）。
// 已知取舍（交付说明第 7 节）：猎杀队被玩家甩开（换子场景、跑出收回距离且满血）时照环带规则收回；兽潮期间栖息地的窝让位；
//   赤月夜家族的身体只画动作（移动是官方狼 AI 的追咬）。
// ============================================================================

using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>事件刷出来的这一只归哪个事件（Spawn 的最后一个参数；普通刷怪、补手下、代刷都是 None）。风痕（PC2）由岚潮发起。</summary>
    internal enum BestiaryEventTag { None = 0, Scout, Hunter, Horde, Windscar }

    internal sealed partial class BestiaryRaid
    {
        /// <summary>斥候到点后多久还刷不出来就作罢、猎杀队到点后多久还刷不出来就作罢（秒）。</summary>
        private const float ScoutGiveUpSeconds = 60f, HunterGiveUpSeconds = 120f;
        /// <summary>兽潮来向的落脚点吸附到导航面的搜索半径（米）。</summary>
        private const float HordeAnchorSnap = 6f;

        // ---- 掷骰与下标 ----
        private bool eventsReady, eventsRolled, lairKilled;
        private bool[] zombieFamily;
        private int[] hordeWeights;
        private int hordeWeightTotal;
        // ---- 赤月夜 ----
        private bool redMoon, redMoonForced;
        private int redMoonFamily = -1, redMoonSince, redMoonFamilySpawned, redMoonNights, redMoonBrood, redMoonBroodLoot, doorChanged = -1;
        private BestiaryFxRedMoonSky sky;
        private readonly BestiaryRedMoonDoors doors = new BestiaryRedMoonDoors();
        // ---- 斥候与猎杀队 ----
        private BestiaryScoutPhase scoutPhase;
        private int scoutFamily = -1, eliteFamily = -1, huntersSpawned;
        private float scoutDueAt, scoutEscapedAt = float.NaN, huntersAt = float.NaN;
        private bool scoutAlerted;
        private BestiaryMember scout, hunterLeader;
        private Vector3 scoutLastAt;
        private readonly List<BestiaryMember> hunters = new List<BestiaryMember>();
        // ---- 兽潮 ----
        private bool horde, hordeAnchored, hordeWon;
        private int hordeKilled, hordeIndex, hordeCount, hordeBatchLeft, hordeSpawned, hordeAnchors, hordePin, hordeScene, hordeRewards, hordeRoomYields;
        private float hordeBatchAt = float.NegativeInfinity;
        private Vector3 hordeAnchor;
        private readonly List<BestiaryMember> hordeMembers = new List<BestiaryMember>();
        private BestiaryHordeHud hordeHud;
        // ---- 时钟与共用 ----
        private float lastClock = float.NaN;
        private int dawns, eventAliveOver;
        private readonly BestiaryEventBodies eventBodies = new BestiaryEventBodies();
        private string lastBanner;

        /// <summary>号角能不能吹：这一趟开着、没被模式冻结、这一刻没有兽潮、本群系有普通家族。</summary>
        internal bool CanStartHorde
        {
            get
            {
                if (disposed || frozen || horde) return false;
                InitEvents();
                return hordeWeightTotal > 0;
            }
        }

        /// <summary>构造时：全图共用的事件家族（群系 all，斥候无人机）也进本趟家族表（造怪、招式、计数共用）；Event 槽位不走环带挑选。</summary>
        private static void AppendSharedFamilies(BestiaryCatalogData catalog, List<BestiaryFamily> all)
        {
            for (int i = 0; i < catalog.Families.Count; i++)
            {
                BestiaryFamily f = catalog.Families[i];
                if (string.Equals(f.Biome, BestiaryCatalog.SharedBiome, StringComparison.Ordinal) && !all.Contains(f)) all.Add(f);
            }
        }

        // ---------------- 开图 ----------------

        /// <summary>事件要的家族下标、丧尸类标记、兽潮权重、掉落群系、巢穴主门槛（一趟一次，幂等）。</summary>
        private void InitEvents()
        {
            if (eventsReady) return;
            eventsReady = true;
            zombieFamily = new bool[families.Count];
            hordeWeights = new int[families.Count];
            string redMoonId = BestiaryRedMoon.FamilyFor(Biome.Id);
            int dropBiome = -1;
            for (int i = 0; i < families.Count; i++)
            {
                BestiaryFamily f = families[i];
                foreach (string name in f.Bases) if (BestiaryEventRules.ZombieBase(name)) zombieFamily[i] = true;
                if (f.Slot == BestiarySlot.Common && f.Weight > 0) { hordeWeights[i] = f.Weight; hordeWeightTotal += f.Weight; }
                if (redMoonId != null && string.Equals(f.Id, redMoonId, StringComparison.Ordinal)) redMoonFamily = i;
                if (string.Equals(f.Id, BestiaryEventRules.ScoutFamily, StringComparison.Ordinal)) scoutFamily = i;
                if (eliteFamily < 0 && f.Slot == BestiarySlot.Elite) eliteFamily = i;
                if (dropBiome < 0 && string.Equals(f.Biome, Biome.Id, StringComparison.Ordinal)) dropBiome = BestiaryDropRules.BiomeOfFamily(f.Id);
            }
            BestiaryRedMoon.SetDropBiome(dropBiome);
            lairKilled = LairKilledInSave();
        }

        /// <summary>三个事件共同的门槛：本存档打过任一巢穴主（P1 的击杀统计，岚化合计进本体）。一趟读一次。</summary>
        private static bool LairKilledInSave()
        {
            try
            {
                List<BestiaryFamily> all = BestiaryData.Catalog.Families;
                int n = 0;
                for (int i = 0; i < all.Count; i++) if (all[i].Slot == BestiarySlot.Lair) n++;
                var kills = new int[n];
                n = 0;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].Slot == BestiarySlot.Lair) kills[n++] = BestiaryLedger.Kills(all[i].Id) + BestiaryLedger.StormKills(all[i].Id);
                return BestiaryEventRules.LairKilled(kills);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 读巢穴主击杀失败，本趟不开事件: " + e.Message);
                return false;
            }
        }

        /// <summary>开图第一秒：赤月夜（夜里才掷）与斥候各掷一次；兽潮在黎明时掷。</summary>
        private void RollEvents()
        {
            InitEvents();
            eventsRolled = true;
            if (redMoonFamily >= 0 && BestiaryEventRules.RedMoonRolled(Seed, lairKilled, AtNight())) StartRedMoon(false);
            if (scoutFamily >= 0 && BestiaryEventRules.ScoutRolled(Seed, lairKilled, Biome.Id, BestiaryEventRules.ScoutBiomes))
            {
                scoutPhase = BestiaryScoutPhase.Pending;
                scoutDueAt = openedAt + BestiaryEventRules.ScoutDelay;
            }
            Debug.Log(BestiaryData.LogPrefix + "EVENTS biome=" + Biome.Id + " lairKilled=" + lairKilled + " redMoon=" + redMoon
                + " scout=" + (scoutPhase == BestiaryScoutPhase.Pending) + " redMoonFamily=" + (redMoonFamily >= 0) + " hordeFamilies=" + (hordeWeightTotal > 0));
        }

        // ---------------- 每秒记账 ----------------

        private void TickEvents(CharacterMainControl player, int playerScene, float now)
        {
            if (!eventsRolled) RollEvents();
            if ((redMoon || horde) && census.Alive > aliveCap) eventAliveOver++;
            float clock = Clock();
            if (BestiaryEventRules.Crossed(lastClock, clock, BestiaryEventRules.DawnHour))
            {
                int dawn = dawns++;
                if (!horde && StormLord.Active == null && BestiaryEventRules.HordeDawnRolled(Seed, lairKilled, dawn)) StartHorde(player, playerScene, now, false);
            }
            lastClock = clock;
            if (redMoon && !redMoonForced && !AtNight()) EndRedMoon();
            if (redMoon) SweepDoors(player);
            if (StormLord.Active != null) HushScout();
            if (scoutPhase != BestiaryScoutPhase.None) TickScout(player, now);
            if (horde) TickHorde(player);
        }

        /// <summary>岚君在场：还没到的斥候这一趟不来了；到了没惊动的，等它出了画面再收回。</summary>
        private void HushScout()
        {
            if (scoutPhase == BestiaryScoutPhase.Pending) { scoutPhase = BestiaryScoutPhase.Gone; return; }
            if (scoutPhase != BestiaryScoutPhase.Out || scoutAlerted || scout == null || !scout.Alive || scout.Mode == BestiaryEcoMode.Flee) return;
            Camera camera = GameCamera.Instance == null ? null : GameCamera.Instance.renderCamera;
            if (camera == null) return;
            Vector3 view = camera.WorldToViewportPoint(scout.Character.transform.position + Vector3.up);
            if (view.z > 0f && view.x >= -0.1f && view.x <= 1.1f && view.y >= -0.1f && view.y <= 1.1f) return;
            scoutPhase = BestiaryScoutPhase.Gone;
            RecallScout();
        }

        private void RecallScout()
        {
            BestiaryMember gone = scout;
            scout = null;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                if (!ReferenceEquals(live[i].Member, gone)) continue;
                Recall(i, live[i]);
                break;
            }
        }

        /// <summary>官方时钟（0–24 时）；读不到为 NaN（Crossed 对 NaN 不算走过）。</summary>
        private static float Clock()
        {
            try { return TimeOfDayController.Instance != null ? TimeOfDayController.Instance.Time : float.NaN; }
            catch (Exception) { return float.NaN; }
        }

        /// <summary>赤月夜里：离玩家 DoorWatchRadius 内、正在追人的丧尸类成员，开它身边 2 m 内的普通门。</summary>
        private void SweepDoors(CharacterMainControl player)
        {
            if (zombieFamily == null) return;
            Vector3 at = player.transform.position;
            float watch = BestiaryEventRules.DoorWatchRadius * BestiaryEventRules.DoorWatchRadius;
            for (int i = 0; i < live.Count; i++)
            {
                Live m = live[i];
                BestiaryMember member = m.Member;
                if (!zombieFamily[m.Family] || member == null || !member.Alive) continue;
                Vector3 p = member.Character.transform.position;
                if ((p - at).sqrMagnitude > watch || !ecology.Chasing(member)) continue;
                doors.Sweep(p);
            }
        }

        private void TickScout(CharacterMainControl player, float now)
        {
            switch (scoutPhase)
            {
                case BestiaryScoutPhase.Pending:
                    if (now > scoutDueAt + ScoutGiveUpSeconds) scoutPhase = BestiaryScoutPhase.Gone;
                    return;
                case BestiaryScoutPhase.Out:
                    if (scout == null || !scout.Alive) return;   // 打下了：FrameEvents 当帧就判
                    if (scout.Mode == BestiaryEcoMode.Flee) scoutAlerted = true;
                    scoutLastAt = scout.Character.transform.position;
                    if (BestiaryEventRules.ScoutEscaped(scoutAlerted, (scoutLastAt - NearestPlayer(scoutLastAt, player).transform.position).sqrMagnitude)) EscapeScout(now);
                    return;
                case BestiaryScoutPhase.Escaped:
                    if (now - scoutEscapedAt > BestiaryEventRules.HuntersDelay + HunterGiveUpSeconds) scoutPhase = BestiaryScoutPhase.Gone;
                    return;
                case BestiaryScoutPhase.Hunting:
                    for (int i = hunters.Count - 1; i >= 0; i--)
                    {
                        BestiaryMember h = hunters[i];
                        if (h == null || !h.Alive) { hunters.RemoveAt(i); continue; }
                        EngagePlayers(h, player);
                    }
                    if (hunters.Count == 0 && !(packLeft > 0 && ReferenceEquals(packLeader, hunterLeader)))
                    {
                        scoutPhase = BestiaryScoutPhase.Gone;
                        hunterLeader = null;
                    }
                    return;
            }
        }

        /// <summary>斥候逃掉：横幅、收回（不掉东西、不算击杀）、记下时刻（HuntersDelay 秒后猎杀队到）。</summary>
        private void EscapeScout(float now)
        {
            scoutPhase = eliteFamily >= 0 ? BestiaryScoutPhase.Escaped : BestiaryScoutPhase.Gone;
            scoutEscapedAt = now;
            BestiaryAbilityFx.ScoutEscape(scoutLastAt, CharacterMainControl.Main != null ? CharacterMainControl.Main.transform.position : scoutLastAt);
            Banner(BestiaryLocalization.EventScoutEscaped);
            RecallScout();
            Debug.Log(BestiaryData.LogPrefix + "SCOUT_ESCAPED biome=" + Biome.Id + " hunters=" + (scoutPhase == BestiaryScoutPhase.Escaped));
        }

        /// <summary>离 at 最近的活着的玩家；单机就是 player 本人，联机时找不到也用他。</summary>
        private static CharacterMainControl NearestPlayer(Vector3 at, CharacterMainControl player)
        {
            if (!BossRushCoop.IsConnected) return player;
            CharacterMainControl near = BossRushCoop.GetCombatTarget(at);
            return near != null && near.gameObject.activeInHierarchy ? near : player;
        }

        /// <summary>猎杀队与兽潮盯人：单机盯 player；联机盯离它最近的玩家，已经追着某个玩家的不改，免得每秒把队友拉走的仇恨拨回来。</summary>
        private void EngagePlayers(BestiaryMember m, CharacterMainControl player)
        {
            if (BossRushCoop.IsConnected && ecology.ChasingAnyPlayer(m)) return;
            ecology.Engage(m, NearestPlayer(m.Character.transform.position, player));
        }

        /// <summary>
        /// 联机房主倒下、队友还在打（DriveForTeammates 每秒调）：只收尾，不补怪（造怪要按房主的位置核对）。天亮收赤月夜；
        /// 兽潮照常清点，场上那几只打完就收场，打倒过至少一只就照发巢穴核（号角已经用掉了），落在 mate 脚下。
        /// </summary>
        private void SettleEventsForTeammates(CharacterMainControl mate)
        {
            if (redMoon && !redMoonForced && !AtNight()) EndRedMoon();
            if (!horde) return;
            TickHorde(mate);
            if (horde && hordeMembers.Count == 0 && inFlight == 0) EndHorde(hordeKilled > 0, mate);
        }

        /// <summary>给联机队友看的事件现态（Integration/Coop/BestiaryEventCoop.cs 每秒读一次）。</summary>
        internal void ReadEvents(out bool moon, out bool tide, out int killed, out bool won)
        {
            moon = redMoon;
            tide = horde;
            killed = hordeKilled;
            won = hordeWon;
        }

        private void TickHorde(CharacterMainControl player)
        {
            for (int i = hordeMembers.Count - 1; i >= 0; i--)
            {
                BestiaryMember m = hordeMembers[i];
                if (m != null && m.Alive) { EngagePlayers(m, player); continue; }
                hordeMembers.RemoveAt(i);
                // 官方死亡先写结算，再停用并延迟销毁。Unity 对已销毁组件返回 == null，托管字段仍保留这次结算。
                if (!ReferenceEquals(m, null)) hordeKilled = BestiaryEventRules.HordeKillsAfterExit(hordeKilled, m.LootDeath);
            }
            if (hordeHud != null) hordeHud.Set(hordeKilled, BestiaryEventRules.HordeTotal);
            if (BestiaryEventRules.HordeDone(hordeKilled, BestiaryEventRules.HordeTotal)) EndHorde(true, player);
        }

        // ---------------- 每秒刷一只（补手下、巢穴、代刷之后，普通刷怪之前） ----------------

        /// <summary>返回真表示这一秒归事件（刷了一只，或在等空位 / 刷点），普通刷怪让位。</summary>
        private bool ContinueEvents(CharacterMainControl player, int playerScene, float now)
        {
            if (scoutPhase == BestiaryScoutPhase.Pending && now >= scoutDueAt) return SpawnScout(player, playerScene, now);
            if (scoutPhase == BestiaryScoutPhase.Escaped && BestiaryEventRules.HuntersDue(scoutEscapedAt, now)) return SpawnHunters(player, playerScene, now);
            if (horde && hordeMembers.Count > 0) ContinueHorde(player, playerScene, now);
            return horde;
        }

        private bool SpawnScout(CharacterMainControl player, int playerScene, float now)
        {
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return true;
            Vector3 at = player.transform.position, position;
            int scene;
            BestiaryPointSource source;
            attempts++;
            if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return true; }
            lastSpawnAt = now;
            pendingSource = source;
            Spawn(scoutFamily, PickSource(scoutFamily), position, scene, Facing(at, position), null, 0, default(BestiaryBroodRequest), BestiaryEventTag.Scout);
            return true;
        }

        private bool SpawnHunters(CharacterMainControl player, int playerScene, float now)
        {
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return true;
            Vector3 at = player.transform.position, position;
            int scene;
            BestiaryPointSource source;
            attempts++;
            if (!TryPickPoint(at, playerScene, now, out position, out scene, out source)) { lastBlock = BestiarySpawnBlock.NoPoint; return true; }
            BestiaryFamily family = families[eliteFamily];
            int packSize = packIndex[eliteFamily] >= 0 ? Math.Max(0, BestiaryRules.PackSize(Seed, attempts, family.PackMin, family.PackMax, context.Room)) : 0;
            lastSpawnAt = now;
            pendingSource = source;
            Spawn(eliteFamily, PickSource(eliteFamily), position, scene, Facing(at, position), null, packSize, default(BestiaryBroodRequest), BestiaryEventTag.Hunter);
            return true;
        }

        /// <summary>
        /// 钓鱼第 2 档（P9，计划 6.10）：赤月夜里挂普通饵钓出本群系赤月夜家族一只，落在浮标旁、和玩家连通的岸上。
        /// 挡法同补手下（CanSpawnFollower：存活上限、性能上限、在途、冻结），走同一个 Spawn（装身体、记账、分裂照旧）。
        /// 返回真表示交给 Spawn；实际留场结果通过 completed 回报。赤月夜已收场、名额满或岸上没地方时返回假。
        /// </summary>
        internal bool TrySpawnFished(Vector3 bobber, Vector3 playerAt, Action<bool> completed, Func<bool> stillRequested)
        {
            if (disposed || !redMoon || redMoonFamily < 0) return false;
            int playerScene;
            if (!TryPlayerScene(out playerScene)) return false;
            float now = Time.time;
            lastBlock = SpawnBlockNow();
            if (lastBlock != BestiarySpawnBlock.None) return false;
            Vector3 position;
            // 落钩点在水面上（比岸低，农场镇 FishingPoint_7 低约 3.5 m），按它的高度直接吸附超出 2 m 高差：和冠军之影同一套岸上选点。
            if (!BestiaryMapChampion.TryRiseAt(bobber, playerAt, 0f, out position)) { lastBlock = BestiarySpawnBlock.NoPoint; return false; }
            attempts++;
            lastSpawnAt = now;
            Spawn(redMoonFamily, PickSource(redMoonFamily), position, playerScene, Facing(playerAt, position), null, 0,
                minimumDistance: 0f, completed: completed, stillRequested: stillRequested);
            return true;
        }

        /// <summary>兽潮：一批的只数在名额空出来时定（HordeBatch），批里一秒一只在落脚点身边补；批与批之间至少隔 HordeBatchGap 秒。</summary>
        private bool ContinueHorde(CharacterMainControl player, int playerScene, float now)
        {
            if (hordeBatchLeft <= 0 && now - hordeBatchAt < BestiaryEventRules.HordeBatchGap) return false;
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (hordeMembers.Count == 0 && (lastBlock == BestiarySpawnBlock.AliveCap || lastBlock == BestiarySpawnBlock.OfficialActive))
                YieldRoomForHorde(player.transform.position, playerScene);
            if (lastBlock != BestiarySpawnBlock.None) return true;
            if (hordeBatchLeft <= 0)
            {
                // 在途为 0 时才定批（CanSpawnFollower 已挡住在途）：场上的兽潮成员就是全部还没打倒的。
                int batch = BestiaryEventRules.HordeBatch(BestiaryRules.RoomOf(aliveCap, census), hordeKilled, hordeMembers.Count,
                    BestiaryEventRules.HordeTotal, BestiaryEventRules.HordeBatchMax);
                if (batch <= 0) return true;
                hordeBatchLeft = batch;
                hordeBatchAt = now;
            }
            Vector3 at = player.transform.position, position;
            if (!EnsureHordeAnchor(at, playerScene, now)) { lastBlock = BestiarySpawnBlock.NoPoint; return false; }
            int pick = BestiaryEventRules.HordePick(Seed, hordeIndex, hordeWeights);
            if (pick < 0) { EndHorde(false, player); return false; }
            attempts++;
            if (!TryFollowerPoint(hordeAnchor, at, out position))
            {
                hordeAnchored = false;
                lastBlock = BestiarySpawnBlock.NoPoint;
                return false;
            }
            hordeIndex++;
            hordeBatchLeft--;
            lastSpawnAt = now;
            int generation = hordeCount;
            Spawn(pick, PickSource(pick), position, hordeScene, Facing(at, position), null, 0, default(BestiaryBroodRequest), BestiaryEventTag.Horde,
                stillRequested: () => horde && hordeCount == generation);
            return true;
        }

        // 领队、事件成员、幼体、坐骑和带着失物的小偷各有自己的结算或同伴，不能拿来腾位。
        private bool AmbientRoomMember(BestiaryMember m)
        {
            if (m == null || !m.Alive || m.Ecology != ecology || m.FamilyIndex < 0 || m.FamilyIndex >= families.Count
                || !BestiaryRules.Regular(families[m.FamilyIndex]) || m.Leader != null || BestiaryEcology.IsBrood(m)) return false;
            if (m.Mech != null && (m.Mech.Mounted || m.Mech.Rider != null || m.Mech.Loot >= 0)) return false;
            return !ReferenceEquals(scout, m) && !hunters.Contains(m) && !hordeMembers.Contains(m);
        }

        // 没有兽潮成员可打时，从刷怪环以外的闲置成员中选最远的一只。下一秒重新点数后才允许补刷。
        private void YieldRoomForHorde(Vector3 at, int playerScene)
        {
            int index = -1;
            float farthest = -1f;
            Camera camera = GameCamera.Instance == null ? null : GameCamera.Instance.renderCamera;
            for (int i = 0; i < live.Count; i++)
            {
                Live entry = live[i];
                BestiaryMember m = entry.Member;
                if (!AmbientRoomMember(m) || m.Mode != BestiaryEcoMode.Normal || ecology.Chasing(m)) continue;
                CharacterMainControl c = m.Character;
                if (!FullHealth(c) || c.Health.Invincible || !BestiaryEventRules.OpensHordeSlot(census, aliveCap, c.gameObject.activeInHierarchy)) continue;
                float distance = (c.transform.position - at).sqrMagnitude;
                if (distance <= farthest || !BestiaryRules.OverflowRecallable(Biome, distance, true, SameScene(entry.Scene, playerScene))) continue;
                if (c.gameObject.activeInHierarchy && SameScene(entry.Scene, playerScene))
                {
                    if (camera == null) continue;
                    Vector3 view = camera.WorldToViewportPoint(c.transform.position + Vector3.up);
                    if (view.z > 0f && view.x >= -0.1f && view.x <= 1.1f && view.y >= -0.1f && view.y <= 1.1f) continue;
                }
                index = i;
                farthest = distance;
            }
            if (index < 0) return;
            Recall(index, live[index]);
            hordeRoomYields++;
        }

        /// <summary>兽潮来向的落脚点：按种子取方向、刷怪环中间的距离，吸到导航面、从玩家那里真走得到；不行就用刷怪环的选点。图钉与扬尘跟着换。</summary>
        private bool EnsureHordeAnchor(Vector3 at, int playerScene, float now)
        {
            if (hordeAnchored && BestiaryEventRules.ReuseHordeAnchor(SameScene(hordeScene, playerScene), (hordeAnchor - at).sqrMagnitude)) return true;
            if (!SpawnPositionHelper.IsReachableAnchor(at)) return false;
            float side = BestiaryEventRules.HordeSide(Seed, hordeCount * 64 + hordeAnchors) * Mathf.Deg2Rad;
            hordeAnchors++;
            float r = (Biome.RingMin + Biome.RingMax) * 0.5f;
            Vector3 raw = at + new Vector3(Mathf.Sin(side), 0f, Mathf.Cos(side)) * r, p = Vector3.zero;
            int scene = playerScene;
            // 天空岛只认固定出没点（计划 6.7、6.9）：兽潮的来向也落在出没点上，不按环带方向取点。
            bool onRing = haunts == null && SpawnPositionHelper.TryResolveReachableFrom(raw, at, HordeAnchorSnap, 0f, out p)
                && FieldAdventureRoute.IsWalkable(at, p);
            BestiaryPointSource ignored;
            if (!onRing && !TryPickPoint(at, playerScene, now, out p, out scene, out ignored))
                return false;
            hordeAnchor = p;
            hordeScene = scene;
            hordeAnchored = true;
            if (hordePin != 0) pins.Remove(hordePin);
            hordePin = pins.PinAt(p, scene, BestiaryLocalization.PinHorde, BestiaryPinStyle.Head);
            BestiaryAbilityFx.Emerge(p, BestiaryFxStyle.Dust);
            return true;
        }

        // ---------------- 挑家族、造好、入列、收回 ----------------

        /// <summary>赤月夜里普通刷怪挑出的家族：每两只换一只本群系的赤月夜家族（RedMoonTurn）。没有赤月夜原样返回。</summary>
        private int RedMoonPick(int pick)
        {
            if (!redMoon || pick < 0 || redMoonFamily < 0) return pick;
            return BestiaryEventRules.RedMoonTurn(redMoonSince, redMoonFamilySpawned) ? redMoonFamily : pick;
        }

        /// <summary>
        /// Spawn 造好、Adopt 之后（巢穴主以外都过这里）：写了 body 的家族装自制身体（事件家族、PC2 起群飞走法的家族；代刷的按幼体倍率缩）；
        /// 装不上返回 false，这只不刷（Spawn 的 finally 销毁）。没写 body 的直接放行。
        /// </summary>
        private bool OnEventCreated(BestiaryMember member, BestiaryFamily family, BestiaryBroodRequest brood)
        {
            if (family.Body == BestiaryBodyKind.None) return true;
            return eventBodies.Attach(member, family, brood.Kind != BestiaryBroodKind.None ? brood.Scale : 1f);
        }

        /// <summary>Spawn 入列之后：赤月夜计数、斥候与猎杀队、兽潮成员与图钉。</summary>
        private void OnEventSpawned(BestiaryMember member, int familyIndex, CharacterMainControl created, int scene, BestiaryMember leader,
            BestiaryBroodRequest brood, BestiaryEventTag tag)
        {
            BestiaryFamily family = families[familyIndex];
            if (brood.Kind != BestiaryBroodKind.None)
            {
                if (familyIndex == redMoonFamily) redMoonBrood++;
            }
            else if (redMoon && tag == BestiaryEventTag.None && leader == null)
            {
                redMoonSince++;
                if (familyIndex == redMoonFamily) redMoonFamilySpawned++;
            }
            switch (tag)
            {
                case BestiaryEventTag.Scout:
                    scout = member;
                    scoutPhase = BestiaryScoutPhase.Out;
                    scoutAlerted = false;
                    scoutLastAt = created.transform.position;
                    pins.PinOn(created, scene, family.NameKey, BestiaryPinStyle.Rare);
                    break;
                case BestiaryEventTag.Hunter:
                {
                    hunterLeader = member;
                    hunters.Add(member);
                    huntersSpawned++;
                    huntersAt = Time.time;
                    scoutPhase = BestiaryScoutPhase.Hunting;
                    int id = pins.IdOn(created);
                    if (id != 0) pins.Restyle(id, BestiaryPinStyle.Head);
                    else pins.PinOn(created, scene, family.NameKey, BestiaryPinStyle.Head);
                    BestiaryAbilityFx.HuntersArrive(created.transform.position);
                    Banner(BestiaryLocalization.EventHuntersArrive);
                    break;
                }
                case BestiaryEventTag.Horde:
                    hordeMembers.Add(member);
                    hordeSpawned++;
                    break;
                case BestiaryEventTag.Windscar:
                    OnWindscarSpawned(member, created, scene, family);
                    break;
                default:
                    if (leader != null && hunterLeader != null && ReferenceEquals(leader, hunterLeader)) { hunters.Add(member); huntersSpawned++; }
                    break;
            }
        }

        /// <summary>Recall 销毁前：撤事件身体、从事件名单里拿掉（被收回的兽潮成员不算打倒）；没惊动过就被收回的斥候不触发猎杀队。</summary>
        private void ForgetEvent(BestiaryMember member)
        {
            eventBodies.Forget(member);
            hordeMembers.Remove(member);
            hunters.Remove(member);
            if (ReferenceEquals(member, hunterLeader)) hunterLeader = null;
            if (!ReferenceEquals(member, scout)) return;
            scout = null;
            if (scoutPhase != BestiaryScoutPhase.Out) return;
            if (scoutAlerted && eliteFamily >= 0)
            {
                scoutPhase = BestiaryScoutPhase.Escaped;
                scoutEscapedAt = Time.time;
                BestiaryAbilityFx.ScoutEscape(scoutLastAt, CharacterMainControl.Main != null ? CharacterMainControl.Main.transform.position : scoutLastAt);
                Banner(BestiaryLocalization.EventScoutEscaped);
            }
            else scoutPhase = BestiaryScoutPhase.Gone;
        }

        // ---------------- 每帧 ----------------

        /// <summary>每帧：事件身体（没有时一次计数判断）；斥候在外时判一次被打下没有（当帧给重击手感、摘图钉）。</summary>
        private void FrameEvents(float now)
        {
            eventBodies.Frame(now, Time.deltaTime);
            // 斥候被打下：官方 DestroyOnDead 约 0.5 秒后才销毁，每帧判得到倒下那一刻；销毁了（Unity 判空）也按打下算。
            if (ReferenceEquals(scout, null) || (scout != null && scout.Alive)) return;
            Vector3 at = scout.Character != null ? scout.Character.transform.position : scoutLastAt;
            if (scout.Character != null) pins.RemoveOn(scout.Character);
            scout = null;
            scoutPhase = BestiaryScoutPhase.Down;
            CharacterMainControl main = CharacterMainControl.Main;
            BestiaryHitFeel.Play(BestiaryHitScene.WorldNodes, BestiaryHitTier.Heavy, at, main != null ? at - main.transform.position : Vector3.forward,
                BestiaryHitMaterial.Metal, main, null, null);
            Debug.Log(BestiaryData.LogPrefix + "SCOUT_DOWN biome=" + Biome.Id);
        }

        // ---------------- 开始与收场 ----------------

        private void StartRedMoon(bool forced)
        {
            if (redMoon || redMoonFamily < 0) return;
            redMoon = true;
            redMoonForced = forced;
            redMoonSince = 0;
            redMoonFamilySpawned = 0;
            redMoonNights++;
            doorChanged = -1;
            BestiaryRedMoon.SetActive(true);
            doors.Begin();
            sky = BestiaryFxRedMoonSky.Show();
            if (CharacterMainControl.Main != null) BestiaryAbilityFx.RedMoonOpen(CharacterMainControl.Main.transform.position);
            Banner(BestiaryLocalization.EventRedMoonStart);
            Debug.Log(BestiaryData.LogPrefix + "RED_MOON_START biome=" + Biome.Id + " forced=" + forced);
        }

        private void EndRedMoon()
        {
            if (!redMoon) return;
            redMoon = false;
            redMoonForced = false;
#if BOSSRUSH_DEV
            devRedMoonOwner = null;
#endif
            BestiaryRedMoon.SetActive(false);
            doorChanged = doors.Verify();
            if (doorChanged >= 0)
                ModBehaviour.CriticalLog("bestiary-redmoon-door", BestiaryData.LogPrefix + "[ERROR] 赤月夜之后钥匙门 / 任务门的关卡数据变了（记录第 " + doorChanged + " 扇）");
            if (sky != null) sky.FadeOut();
            sky = null;
            if (!disposed && CharacterMainControl.Main != null) BestiaryAbilityFx.RedMoonClose(CharacterMainControl.Main.transform.position);
            if (!disposed) Banner(BestiaryLocalization.EventRedMoonEnd);
            Debug.Log(BestiaryData.LogPrefix + "RED_MOON_END biome=" + Biome.Id + " spawned=" + redMoonSince + " redMoonFamily=" + redMoonFamilySpawned
                + " doors=" + doors.Count + " opened=" + doors.Opened + " refused=" + doors.Refused + " changed=" + doorChanged);
        }

        /// <summary>号角（BestiaryBeastTideHornUsage）：不看巢穴主门槛与掷骰，这一刻能开就开。</summary>
        internal bool StartHornHorde()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            int playerScene;
            if (player == null || !TryPlayerScene(out playerScene)) return false;
            return StartHorde(player, playerScene, Time.time, true);
        }

        private bool StartHorde(CharacterMainControl player, int playerScene, float now, bool horn)
        {
            if (disposed || frozen || horde || player == null) return false;
            InitEvents();
            if (hordeWeightTotal <= 0) return false;
            horde = true;
            hordeWon = false;
            hordeCount++;
            hordeKilled = 0;
            hordeSpawned = 0;
            hordeRewards = 0;
            hordeRoomYields = 0;
            hordeBatchLeft = 0;
            hordeBatchAt = float.NegativeInfinity;
            hordeAnchored = false;
            hordeAnchors = 0;
            hordeMembers.Clear();
            try { EnsureHordeAnchor(player.transform.position, playerScene, now); }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "兽潮首个落脚点不可用，下批重新选：" + e.Message); }
            BestiaryAbilityFx.HordeOpen(hordeAnchored ? hordeAnchor : player.transform.position, player.transform.position);
            hordeHud = BestiaryHordeHud.Show(BestiaryEventRules.HordeTotal);
            Banner(BestiaryLocalization.EventHordeStart);
            Debug.Log(BestiaryData.LogPrefix + "HORDE_START biome=" + Biome.Id + " horn=" + horn + " anchored=" + hordeAnchored);
            return true;
        }

        /// <summary>兽潮收场：摘图钉、收进度条；打满了多掉一份巢穴核（玩家脚下）、重击手感。场上剩下的照普通成员留着。</summary>
        private void EndHorde(bool reward, CharacterMainControl player)
        {
            if (!horde) return;
            horde = false;
            hordeWon = reward;
            hordeBatchLeft = 0;
            hordeAnchored = false;
            if (hordePin != 0) pins.Remove(hordePin);
            hordePin = 0;
            if (hordeHud != null) { hordeHud.Set(hordeKilled, BestiaryEventRules.HordeTotal); hordeHud.Close(); }
            hordeHud = null;
            hordeMembers.Clear();
            Debug.Log(BestiaryData.LogPrefix + "HORDE_END biome=" + Biome.Id + " reward=" + reward + " killed=" + hordeKilled + " spawned=" + hordeSpawned);
            if (!reward) return;
            Vector3 at = player != null ? player.transform.position : hordeAnchor;
            try
            {
                var c = new BestiaryDropContext
                {
                    Source = BestiaryDropSource.HordeReward,
                    Biome = BestiaryRedMoon.DropBiome,
                    AfterFlip = BestiaryItemFacts.AfterFlip,
                };
                hordeRewards += BestiaryDrops.Grant(c, at);
            }
            catch (Exception e)
            {
                Debug.LogWarning(BestiaryData.LogPrefix + "兽潮奖励掉落失败: " + e.Message);
            }
            BestiaryHitFeel.Play(BestiaryHitScene.WorldNodes, BestiaryHitTier.Heavy, at, Vector3.forward, BestiaryHitMaterial.Flesh, null, null, null);
            BestiaryAbilityFx.HordeClose(at);
            Banner(BestiaryLocalization.EventHordeEnd);
        }

        /// <summary>事件横幅：画面上方一道水墨横幅，一句见闻（BestiaryFxInkBanner；取用时按当前语言解析）。</summary>
        private void Banner(string key)
        {
            lastBanner = key;
            try { BestiaryFxInkBanner.Show(LocalizationHelper.GetLocalizedText(key)); }
            catch (Exception e) { ModBehaviour.DevLog(BestiaryData.LogPrefix + "[WARNING] 事件横幅失败 " + key + ": " + e.Message); }
        }

        /// <summary>有模式占了地图（Freeze）与关闭时：收掉赤月夜（复核门）、兽潮（不给奖励）、斥候与猎杀队的记账。场上的成员照留。</summary>
        private void EndEvents()
        {
            EndRedMoon();
            EndHorde(false, null);
            if (scoutPhase != BestiaryScoutPhase.None && scoutPhase != BestiaryScoutPhase.Down) scoutPhase = BestiaryScoutPhase.Gone;
            scout = null;
            hunterLeader = null;
            hunters.Clear();
        }

        /// <summary>Dispose 里：收掉事件、撤事件身体（还原壳的外形、还租约）、清只读口子。场上的成员照 B9 留着。</summary>
        private void DisposeEvents()
        {
            EndEvents();
            eventBodies.Dispose();
            BestiaryRedMoon.SetActive(false);
            BestiaryRedMoon.SetDropBiome(-1);
        }

#if BOSSRUSH_DEV
        // ---------------- 全自动验收与 F3（Dev 构建）：强制事件只改这一趟的内存 ----------------

        private object devRedMoonOwner;

        /// <summary>测试台只撤掉自己开出的事件。原有自然事件或其他测试的事件保持原样。</summary>
        internal string DevSetOwnedRedMoon(object owner, bool on, out bool started)
        {
            started = false;
            if (owner == null || disposed) return "raid_closed";
            if (!on)
            {
                if (ReferenceEquals(devRedMoonOwner, owner)) EndRedMoon();
                else if (redMoon) return "red_moon_not_owned";
                return null;
            }
            if (redMoon) return null;
            string why = DevForceRedMoon(true);
            if (why == null && redMoon)
            {
                devRedMoonOwner = owner;
                started = true;
            }
            return why;
        }

        /// <summary>收掉这一趟还开着的赤月夜（复核门）、兽潮（不给奖励）、斥候与猎杀队的记账（同 EndEvents，场上成员照留）。</summary>
        internal string DevEndEvents()
        {
            if (disposed) return "raid_closed";
            EndEvents();
            return null;
        }

        /// <summary>开 / 关赤月夜（不看夜里与门槛；开着时不按天亮收场）。返回原因，成功为 null。</summary>
        internal string DevForceRedMoon(bool on)
        {
            if (disposed) return "raid_closed";
            InitEvents();
            if (!on) { EndRedMoon(); return null; }
            if (redMoonFamily < 0) return "no_red_moon_family_here";
            if (redMoon) { redMoonForced = true; return null; }
            StartRedMoon(true);
            return redMoon ? null : "red_moon_not_started";
        }

        /// <summary>放一只斥候（下一秒在刷怪环里刷，不看门槛与掷骰；白名单照看）。</summary>
        internal string DevForceScout()
        {
            if (disposed) return "raid_closed";
            InitEvents();
            if (scoutFamily < 0) return "no_scout_family";
            if (!BestiaryEventRules.ScoutAllowed(Biome.Id, BestiaryEventRules.ScoutBiomes)) return "biome_not_in_scout_list";
            if (scout != null) return "scout_already_out";
            scoutPhase = BestiaryScoutPhase.Pending;
            scoutDueAt = Time.time;
            scoutAlerted = false;
            scoutEscapedAt = float.NaN;
            huntersAt = float.NaN;
            huntersSpawned = 0;
            hunters.Clear();
            hunterLeader = null;
            return null;
        }

        /// <summary>当作斥候逃掉（惊动过、跑远了）；skip 秒当作已经过去（猎杀队按 HuntersDelay 照常判，验收不用干等一分钟）。</summary>
        internal string DevEscapeScout(float skip)
        {
            if (disposed) return "raid_closed";
            if (scoutPhase != BestiaryScoutPhase.Out || scout == null) return "scout_not_out";
            scoutAlerted = true;
            float now = Time.time;
            EscapeScout(now);
            scoutEscapedAt = now - Mathf.Clamp(skip, 0f, BestiaryEventRules.HuntersDelay);
            return null;
        }

        /// <summary>开一场兽潮（同号角，不看门槛与掷骰）。</summary>
        internal string DevForceHorde()
        {
            if (disposed) return "raid_closed";
            if (horde) return "horde_already_running";
            return StartHornHorde() ? null : "horde_not_started";
        }

        /// <summary>赤月夜破门的同一条路：对这扇门按官方 DoorTrigger 的条件处理一次（全自动验收在 DebugAndTools 里找门，这里不查找）。</summary>
        internal string DevRedMoonDoor(Door door, out BestiaryDoorKind kind)
        {
            kind = BestiaryDoorKind.AlreadyOpen;
            if (disposed) return "raid_closed";
            if (!redMoon) return "red_moon_not_active";
            if (door == null) return "no_door";
            kind = doors.Handle(door);
            return null;
        }

        /// <summary>只读：兽潮这一刻的成员（全自动验收逐只打倒）。</summary>
        internal void DevHordeMembers(List<BestiaryMember> into)
        {
            into.Clear();
            for (int i = 0; i < hordeMembers.Count; i++) if (hordeMembers[i] != null && hordeMembers[i].Alive) into.Add(hordeMembers[i]);
        }

        /// <summary>只读：猎杀队这一刻活着的成员（全自动验收逐只打倒）。</summary>
        internal void DevHunterMembers(List<BestiaryMember> into)
        {
            into.Clear();
            for (int i = 0; i < hunters.Count; i++) if (hunters[i] != null && hunters[i].Alive) into.Add(hunters[i]);
        }

        /// <summary>只读：这些成员里有几只正盯着人（官方 AI 有目标，Engage 生效）。</summary>
        internal int DevChasing(List<BestiaryMember> members)
        {
            int n = 0;
            for (int i = 0; i < members.Count; i++) if (ecology.Chasing(members[i])) n++;
            return n;
        }

        /// <summary>只读：事件读数一行（全自动验收的 metrics 与 F3 显示）。</summary>
        internal string DevEventSummary()
        {
            return "lair_killed=" + lairKilled + ",red_moon=" + redMoon + ",red_moon_family=" + (redMoonFamily >= 0 ? families[redMoonFamily].Id : "none")
                + ",red_moon_since=" + redMoonSince + ",red_moon_family_spawned=" + redMoonFamilySpawned
                + ",red_moon_brood=" + redMoonBrood + ",red_moon_brood_loot=" + redMoonBroodLoot
                + ",doors=" + doors.Count + ",doors_opened=" + doors.Opened + ",doors_refused=" + doors.Refused + ",doors_keyed=" + doors.KeyedOrLocked
                + ",door_changed=" + doorChanged + ",sky=" + (sky != null)
                + ",scout=" + scoutPhase + ",scout_pinned=" + (scout != null && pins.IdOn(scout.Character) != 0)
                + ",hunters=" + hunters.Count + ",hunters_spawned=" + huntersSpawned
                + ",hunter_delay=" + (float.IsNaN(huntersAt) || float.IsNaN(scoutEscapedAt) ? -1f : huntersAt - scoutEscapedAt).ToString("0.0")
                + ",hunter_pinned=" + (hunterLeader != null && hunterLeader.Character != null && pins.IdOn(hunterLeader.Character) != 0)
                + ",horde=" + horde + ",horde_killed=" + hordeKilled + ",horde_alive=" + hordeMembers.Count + ",horde_spawned=" + hordeSpawned
                + ",horde_room_yields=" + hordeRoomYields + ",horde_pin=" + (hordePin != 0 && pins.Has(hordePin)) + ",horde_hud=" + (hordeHud != null)
                + ",horde_hud_killed=" + (hordeHud != null ? hordeHud.ShownKilled : -1) + ",horde_rewards=" + hordeRewards
                + ",event_alive_over=" + eventAliveOver + ",over_ticks=" + overTicks + ",alive=" + census.Alive + "/" + aliveCap
                + ",bodies=" + eventBodies.Count + ",bodies_attached=" + eventBodies.Attached + ",body_failures=" + eventBodies.Failures
                + ",banner=" + (lastBanner ?? "none");
        }

        internal bool DevRedMoonActive { get { return redMoon; } }
        /// <summary>赤月夜开始以后普通刷怪刷了几只、其中几只换成了赤月夜家族。</summary>
        internal int DevRedMoonSince { get { return redMoonSince; } }
        internal int DevRedMoonFamilySpawned { get { return redMoonFamilySpawned; } }
        internal string DevRedMoonFamilyId { get { InitEvents(); return redMoonFamily >= 0 ? families[redMoonFamily].Id : null; } }
        internal int DevRedMoonBrood { get { return redMoonBrood; } }
        internal int DevRedMoonBroodLoot { get { return redMoonBroodLoot; } }
        internal int DevDoorChanged { get { return doorChanged; } }
        internal int DevDoorCount { get { return doors.Count; } }
        internal bool DevSkyShown { get { return sky != null; } }
        internal BestiaryScoutPhase DevScoutPhase { get { return scoutPhase; } }
        internal BestiaryMember DevScout { get { return scout; } }
        internal bool DevScoutPinned { get { return scout != null && scout.Character != null && pins.IdOn(scout.Character) != 0; } }
        internal int DevHuntersSpawned { get { return huntersSpawned; } }
        internal int DevHuntersAlive { get { return hunters.Count; } }
        internal bool DevHunterPinned { get { return hunterLeader != null && hunterLeader.Character != null && pins.IdOn(hunterLeader.Character) != 0; } }
        /// <summary>猎杀队刷出时刻离斥候逃掉过了几秒（没刷出为 -1）。</summary>
        internal float DevHunterDelay { get { return float.IsNaN(huntersAt) || float.IsNaN(scoutEscapedAt) ? -1f : huntersAt - scoutEscapedAt; } }
        // 复用本趟名册与常规家族判据。夜行/天气也占存活名额。
        internal BestiaryMember DevAmbientRoomTarget(CharacterMainControl player)
        {
            int scene;
            if (player == null || !TryPlayerScene(out scene)) return null;
            float nearest = float.PositiveInfinity;
            BestiaryMember target = null;
            foreach (Live entry in live)
            {
                BestiaryMember m = entry.Member;
                if (!SameScene(entry.Scene, scene) || !AmbientRoomMember(m)) continue;
                CharacterMainControl c = m.Character;
                if (!c.gameObject.activeInHierarchy || c.Health.Invincible || !Team.IsEnemy(c.Team, player.Team)) continue;
                float distance = (c.transform.position - player.transform.position).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                target = m;
            }
            return target;
        }

        internal bool DevAmbientRoomMember(BestiaryMember member) { return AmbientRoomMember(member); }

        internal bool DevHordeActive { get { return horde; } }
        internal int DevHordeKilled { get { return hordeKilled; } }
        internal int DevHordeSpawned { get { return hordeSpawned; } }
        internal int DevHordeRoomYields { get { return hordeRoomYields; } }
        internal bool DevHordePinned { get { return hordePin != 0 && pins.Has(hordePin); } }
        internal BestiaryHordeHud DevHordeHud { get { return hordeHud; } }
        internal int DevHordeRewards { get { return hordeRewards; } }
        internal int DevEventAliveOver { get { return eventAliveOver; } }
        internal int DevEventBodies { get { return eventBodies.Attached; } }
        internal int DevEventBodyFailures { get { return eventBodies.Failures; } }
#endif
    }
}
