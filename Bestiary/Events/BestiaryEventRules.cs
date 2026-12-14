// ============================================================================
// BestiaryEventRules.cs - 百兽志世界事件的纯判据（赤月夜、斥候逃脱、兽潮；计划 6.9，P8 包）
// ============================================================================
// 不引用 Unity：回归夹具 tests/fixtures/BestiaryRules 直接编译这份并逐条执行（13.9 第 1 档）。
// 运行时在 BestiaryRaidEvents.cs（BestiaryRaid 的 partial），表现在特效库 Bestiary/Fx/。
// 三个事件都只在正常出击里、只存在这一趟的内存里，不写存档（Q21）。
// 起始值（6.9 起始值总表）：
//   赤月夜：打过第一只巢穴主后，夜里开图掷一次，约 1/9；天亮（官方时钟走出夜里）或这趟撤离就收场。
//     刷新速度 ×2：只把「离上一只过了几秒」放大一倍，间隔、存活上限、性能上限 BestiaryCeiling 的挡法一条不改（事件只加快，不加上限）。
//     刷出来的一半换成本群系的赤月夜家族；丧尸类追人时开路上 2 m 内的普通门（只开官方 DoorTrigger 同条件的门，钥匙门、任务门一律不碰）。
//   斥候逃脱：打过第一只巢穴主后，每趟开图单独掷一次 25%，一趟最多 1 只；六张官方图和潮闸镇、末班编组站，天空岛不刷（白名单可调）。
//     它看见你就跑（复用稀有家族的见人就逃）；跑出 60 m 算逃掉，60 秒后来一支猎杀队（本群系精英带手下，复用精英带队），打完为止；打下它就没事。
//   兽潮：兽潮号角必开；自然的：打过第一只巢穴主后，正常出击里官方时钟走过 6:00 时掷一次 20%。
//     一场 24 只本群系普通家族，按存活上限与性能上限空出来的名额一批批补（一批最多 4 只、批与批之间至少隔几秒），不突破上限；
//     被收回的不算打倒、会补回来；打倒满 24 只收场，多掉一份巢穴核（BestiaryDropRules.HordeReward）。
// 掷骰都用出击种子散列（同一趟结果固定、夹具可复现），不读 UnityEngine.Random。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>斥候这一趟走到哪一步。</summary>
    internal enum BestiaryScoutPhase { None = 0, Pending, Out, Escaped, Hunting, Down, Gone }

    /// <summary>门在官方 DoorTrigger 眼里是哪一类（只有 Normal 会被赤月夜的丧尸打开）。</summary>
    internal enum BestiaryDoorKind { Normal = 0, AlreadyOpen, Keyed, Locked }

    internal static class BestiaryEventRules
    {
        #region 纯判据

        /// <summary>赤月夜：夜里开图时的概率（约 1/9）。</summary>
        internal const float RedMoonChance = 1f / 9f;
        /// <summary>赤月夜里「离上一只过了几秒」放大几倍（刷新 ×2）。</summary>
        internal const float RedMoonRate = 2f;
        /// <summary>赤月夜里刷出来的，每几只里有一只是本群系的赤月夜家族（2 = 一半）。</summary>
        internal const int RedMoonShare = 2;
        /// <summary>斥候：每趟开图的概率、开图后多久放出来（让官方开局那一波先出完）。</summary>
        internal const float ScoutChance = 0.25f, ScoutDelay = 20f;
        /// <summary>斥候跑出多远算逃掉（米）、逃掉后多久来猎杀队（秒）。</summary>
        internal const float ScoutEscapeDistance = 60f, HuntersDelay = 60f;
        /// <summary>兽潮：自然掷中的概率、一场几只、一批最多几只、批与批之间至少隔几秒。</summary>
        internal const float HordeDawnChance = 0.2f;
        internal const int HordeTotal = 24, HordeBatchMax = 4;
        internal const float HordeBatchGap = 4f;
        /// <summary>兽潮来向距玩家最多这么远（米），换子场景或走得太近也会换。</summary>
        internal const float HordeAnchorDrift = 90f;
        /// <summary>天亮：官方时钟走过的那个钟点（自然兽潮在这一刻掷）。</summary>
        internal const float DawnHour = 6f;
        /// <summary>破门：丧尸身边多远的门会被它打开（米）；只看离玩家这么近以内、正在追人的丧尸。</summary>
        internal const float DoorReach = 2f, DoorWatchRadius = 40f;
        /// <summary>一趟最多记几扇碰到过的门（破门的复核读数，定长不扩容）。</summary>
        internal const int MaxDoorRecords = 48;

        /// <summary>斥候能刷的群系（六张官方图 + 潮闸镇 + 末班编组站；天空岛浮岛不连通，逃跑距离与猎杀队都走不通，不刷）。</summary>
        internal static readonly string[] ScoutBiomes = { "GroundZero", "Warehouse", "Farm", "JLab", "TestArea37", "StormZone", "Tidegate", "LastShift", "Moonwatch" };

        private const int SaltRedMoon = 0x52E4D00, SaltScout = 0x5C0A7, SaltHorde = 0x4D0EDE, SaltHordeFamily = 0x4D0EDF, SaltHordeSide = 0x4D0EE0;

        /// <summary>同一趟、同一个盐，结果固定的 [0, 1)。</summary>
        internal static double Roll(int seed, int salt)
        {
            return (BestiaryRules.Mix(seed ^ 0x6A09E667, salt) & 0xFFFFFF) / 16777216.0;
        }

        /// <summary>三个事件共同的门槛：打过第一只巢穴主（存档里任一巢穴主的击杀数大于 0，岚化合计进本体）。</summary>
        internal static bool LairKilled(int[] lairKills)
        {
            if (lairKills == null) return false;
            for (int i = 0; i < lairKills.Length; i++) if (lairKills[i] > 0) return true;
            return false;
        }

        /// <summary>赤月夜：打过巢穴主、开图那一刻是夜里，按 RedMoonChance 掷一次。</summary>
        internal static bool RedMoonRolled(int seed, bool lairKilled, bool nightAtOpen)
        {
            return lairKilled && nightAtOpen && Roll(seed, SaltRedMoon) < RedMoonChance;
        }

        /// <summary>斥候：打过巢穴主、群系在白名单里，按 ScoutChance 掷一次（不占本图稀有那一掷，盐不同）。</summary>
        internal static bool ScoutRolled(int seed, bool lairKilled, string biomeId, string[] allowed)
        {
            return lairKilled && ScoutAllowed(biomeId, allowed) && Roll(seed, SaltScout) < ScoutChance;
        }

        internal static bool ScoutAllowed(string biomeId, string[] allowed)
        {
            if (string.IsNullOrEmpty(biomeId) || allowed == null) return false;
            for (int i = 0; i < allowed.Length; i++) if (string.Equals(allowed[i], biomeId, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// 官方时钟（0–24 时）从上一秒走到这一秒，有没有走过 hour 这个钟点（跨午夜也认：23.9 → 0.1）。
        /// 往回走不到 12 小时的（读数抖动、官方回拨）不算走过，免得同一个黎明掷两次。
        /// </summary>
        internal static bool Crossed(float previousHour, float nowHour, float hour)
        {
            if (float.IsNaN(previousHour) || float.IsNaN(nowHour) || previousHour == nowHour) return false;
            if (nowHour > previousHour) return previousHour < hour && nowHour >= hour;
            if (previousHour - nowHour < 12f) return false;
            return previousHour < hour || nowHour >= hour;
        }

        /// <summary>自然兽潮：打过巢穴主、时钟这一秒走过 6:00，按 HordeDawnChance 掷（第 n 次走过用不同的盐，一趟里每个黎明各掷一次）。</summary>
        internal static bool HordeDawnRolled(int seed, bool lairKilled, int dawnIndex)
        {
            return lairKilled && Roll(seed, SaltHorde + dawnIndex * 7919) < HordeDawnChance;
        }

        /// <summary>刷新 ×2 的算术：只放大「离上一只过了几秒」，CanSpawn 的间隔门照旧比较，存活上限、性能上限、附近敌对上限都不动。</summary>
        internal static float SinceLastSpawn(float since, bool redMoon)
        {
            return redMoon ? since * RedMoonRate : since;
        }

        /// <summary>赤月夜里这一只该不该换成赤月夜家族：赤月夜开始以后刷出来的，每 RedMoonShare 只里一只。</summary>
        internal static bool RedMoonTurn(int spawnedDuringRedMoon, int redMoonSpawned)
        {
            return redMoonSpawned * RedMoonShare <= spawnedDuringRedMoon;
        }

        /// <summary>
        /// 兽潮这一批补几只：放得下的名额（RoomOf）、离 24 只还差的（总数 − 已打倒 − 场上活着与在途的）、一批的上限，三者取小，不小于 0。
        /// 被收回的不算打倒，下一批补回来；打倒满了就是 0。
        /// </summary>
        internal static int HordeBatch(int room, int killed, int alive, int total, int batchMax)
        {
            int left = total - killed - alive;
            int n = room < left ? room : left;
            if (batchMax < n) n = batchMax;
            return n > 0 ? n : 0;
        }

        /// <summary>仅官方死亡路径留下的结算计入进度，即使这只没领到尸体箱。回收和纯销毁没有结算。</summary>
        internal static int HordeKillsAfterExit(int killed, BestiaryLootDeath death)
        {
            return death.Settled ? killed + 1 : killed;
        }

        /// <summary>试算一个常规成员离场后是否真能放下下一只兽潮怪。两个上限必须同时有空位。</summary>
        internal static bool OpensHordeSlot(BestiaryCensus census, int aliveCap, bool awake)
        {
            if (census.Alive <= 0 || (awake && census.Active <= 0) || BestiaryRules.RoomOf(aliveCap, census) > 0)
                return false;
            census.Alive--;
            if (awake) census.Active--;
            return BestiaryRules.CanSpawnFollower(aliveCap, census, false) == BestiarySpawnBlock.None;
        }

        internal static bool HordeDone(int killed, int total) { return killed >= total; }

        internal static bool ReuseHordeAnchor(bool sameScene, float distanceSquared)
        {
            float min = BestiaryRules.OfficialMinSpawnDistance;
            return sameScene && distanceSquared >= min * min && distanceSquared <= HordeAnchorDrift * HordeAnchorDrift;
        }

        /// <summary>兽潮的第 n 只挑哪个普通家族：按权重散列（weights 是这一趟普通家族的权重，≤0 的不参与）；全为 0 返回 -1。</summary>
        internal static int HordePick(int seed, int n, int[] weights)
        {
            if (weights == null) return -1;
            int total = 0;
            for (int i = 0; i < weights.Length; i++) if (weights[i] > 0) total += weights[i];
            if (total <= 0) return -1;
            int r = (int)(BestiaryRules.Mix(seed ^ SaltHordeFamily, n) % (uint)total);
            for (int i = 0; i < weights.Length; i++)
            {
                if (weights[i] <= 0) continue;
                if (r < weights[i]) return i;
                r -= weights[i];
            }
            return -1;
        }

        /// <summary>兽潮来向（第几场换一个方向）：0–360 度。</summary>
        internal static float HordeSide(int seed, int horde)
        {
            return (BestiaryRules.Mix(seed ^ SaltHordeSide, horde) % 3600u) / 10f;
        }

        /// <summary>
        /// 斥候逃掉没有：它已经被惊动过（见人就逃跑起来过），而且离玩家不近于 ScoutEscapeDistance。没被惊动就一直不算逃
        /// （玩家没看见它、它也没看见玩家，跑远了由环带的收回处理，不触发猎杀队）。
        /// </summary>
        internal static bool ScoutEscaped(bool alerted, float distanceSqr)
        {
            return alerted && distanceSqr >= ScoutEscapeDistance * ScoutEscapeDistance;
        }

        /// <summary>猎杀队到点没有。</summary>
        internal static bool HuntersDue(float escapedAt, float now)
        {
            return !float.IsNaN(escapedAt) && now - escapedAt >= HuntersDelay;
        }

        /// <summary>
        /// 门的分类，与官方 DoorTrigger.OnTriggerEnter 同一套条件（鸭科夫源码/TeamSoda.Duckov.Core/DoorTrigger.cs，2026-12-01 离线核）：
        /// 已经开着的不动；要钥匙的（Door.NoRequireItem 为假：有交互体且 requireItem）不动；交互体在但没启用的（任务门）不动；其余是普通门。
        /// 官方 Door.Open() 不看钥匙也不看任务、直接写进这一趟的关卡数据（Door.cs SetClosed），所以只许对 Normal 调。
        /// </summary>
        internal static BestiaryDoorKind ClassifyDoor(bool isOpen, bool noRequireItem, bool hasInteract, bool interactActive)
        {
            if (isOpen) return BestiaryDoorKind.AlreadyOpen;
            if (!noRequireItem) return BestiaryDoorKind.Keyed;
            if (hasInteract && !interactActive) return BestiaryDoorKind.Locked;
            return BestiaryDoorKind.Normal;
        }

        /// <summary>官方门在关卡数据里的键（Door.GetKey 的写法：位置 ×10 四舍五入成整数三元组，「Door_(x, y, z)」的字符串散列）。</summary>
        internal static string DoorKeyText(int x10, int y10, int z10)
        {
            return "Door_(" + x10 + ", " + y10 + ", " + z10 + ")";
        }

        /// <summary>
        /// 破门的复核：事件结束时，钥匙门、任务门在关卡数据里的值要和事件开始前一样（before / after 为 -1 表示没有这一项，1 关、0 开：官方存的是 closed）；
        /// 普通门不在乎。返回第一扇不一样的下标，全一样为 -1。
        /// </summary>
        internal static int DoorStateChanged(BestiaryDoorKind[] kinds, int[] before, int[] after, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (kinds[i] != BestiaryDoorKind.Keyed && kinds[i] != BestiaryDoorKind.Locked) continue;
                if (before[i] != after[i]) return i;
            }
            return -1;
        }

        /// <summary>丧尸类家族：底模是官方丧尸 preset（EnemyPreset_Zombie*，数据表里写死的底模名）。</summary>
        internal static bool ZombieBase(string presetName)
        {
            return presetName != null && presetName.StartsWith("EnemyPreset_Zombie", StringComparison.Ordinal);
        }

        /// <summary>赤月夜家族的 id 样式：&lt;群系前缀&gt;_redmoon_&lt;名&gt;（名册 1.4）。</summary>
        internal static bool IsRedMoonFamily(string familyId)
        {
            return familyId != null && familyId.IndexOf("_redmoon_", StringComparison.Ordinal) == 2;
        }

        /// <summary>斥候无人机（名册 1.2，全图共用一种）。</summary>
        internal const string ScoutFamily = "all_scout_drone";

        /// <summary>本群系的赤月夜家族 id（数据表里 slot 为 event、id 是赤月夜样式、群系对得上的第一个）；没有返回 null。</summary>
        internal static string RedMoonFamilyOf(BestiaryCatalogData catalog, string biomeId)
        {
            if (catalog == null || string.IsNullOrEmpty(biomeId)) return null;
            for (int i = 0; i < catalog.Families.Count; i++)
            {
                BestiaryFamily f = catalog.Families[i];
                if (f.Slot == BestiarySlot.Event && IsRedMoonFamily(f.Id) && string.Equals(f.Biome, biomeId, StringComparison.Ordinal))
                    return f.Id;
            }
            return null;
        }

        #endregion
    }
}
