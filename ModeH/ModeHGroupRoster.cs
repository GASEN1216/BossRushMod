// ============================================================================
// ModeHGroupRoster.cs - 鸭王杯群战：Boss 池、战力估算与蓝红两队的抽取（2026-09-29 owner 改版）
// ============================================================================
// 玩法（owner 原话收敛）：
//   - 每场两边一起抽：蓝队（左）按本场的战力目标抽，红队（右）按蓝队战力配平，两边合计战力相差不超过 500；
//   - 战力与人数随场次爬升：第 1 场较低，第 6 场到顶；
//   - 官方 Boss 可以重复出场（可能一边 20 个都是同一只），三只自定义 Boss 每边至多一只；
//   - 玩家选押哪边赢；一季固定 6 场，打完按这一季最后的筹码、押中场数进名人堂排名。
//   - 龙王局（2026-12-09 owner）：每次抽两队有 1% 是龙王局，龙王独自一边，另一边按龙王战力配一整群；平时抽不到龙王。
//   - 强弱不一（2026-12-09 owner）：红队按蓝队战力 × 0.83～1.2 抽，赔率按预测胜率给（ModeHGroupOdds）：
//     越冷门赔得越多，越稳越拿不到多少；2026-12-25 起押的是局内筹码（ModeHCashBetService_Chips.cs），不收入场费。
// Boss 池 = BossRush 的全部 Boss（宿主 EnemyPresets，不经玩家的 Boss 池筛选）+ 小明 + 三只自定义 Boss + 百兽志的普通家族（ModeHGroupBeasts）。
// 战力是隔离副本批量对战拟合的实测值（ModeHGroupPowerTable），表里没有的按生命 × 伤害公式估。
// 纯数据与抽取逻辑，不碰场景对象；生成与战斗在 ModeHGroupBattle / ModeHRuntimeModule_GroupFlow。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace BossRush
{
    /// <summary>群战玩法常量（玩法强耦合常量，按 Config 三层归位放在模块内）。</summary>
    internal static class ModeHGroupConfig
    {
        /// <summary>鸭王杯走群战流程（owner 2026-09-29 定）；单挑版代码保留，不再走到。</summary>
        internal static readonly bool Enabled = true;
        /// <summary>蓝队人数下限。</summary>
        internal const int MinAllyCount = 3;
        /// <summary>蓝队人数上限。</summary>
        internal const int MaxAllyCount = 20;
        /// <summary>红队人数上限（战力再高也不无限往上堆人）。</summary>
        internal const int MaxEnemyCount = 30;
        /// <summary>每场选人页可以「换一批」的次数。</summary>
        internal const int RerollsPerMatch = 3;
        /// <summary>单场时长。人多血厚，比单挑版多给一分钟；到时按剩余战力判胜负。</summary>
        internal const float MatchDurationSeconds = 240f;
        /// <summary>
        /// 自定义 Boss 的战力，和官方 Boss 的实测表（ModeHGroupPowerTable）同一次批量对战拟合（2026-12-09，见 <see cref="CustomAiCombatFactor"/>）：
        /// 龙裔 58 场、女巫 42 场。原先龙裔 1500、女巫 500、龙皇 2000 是拍的数；同日单只对一群的粗测是龙裔约 600、女巫约 800。
        /// </summary>
        internal const int DragonDescendantPower = 360;
        internal const int PhantomWitchPower = 930;
        /// <summary>
        /// 焚天龙皇（系数 2、血量 ×3）：龙王局里对面合计这么多战力（按实测战力表算），一群约 13～18 只。
        /// 隔离副本 30 场龙王单挑一群：对面 2900 以下 19 胜 1 负、3000 以上 1 胜 9 负，五五开约 3100（95% 区间 2650～3700）。
        /// 同日早些时候按公式战力粗测的 4200 与此同一个强度，只是口径不同（公式高估了不少官方 Boss）。
        /// </summary>
        internal const int DragonKingPower = 3100;

        /// <summary>
        /// 龙王局的概率（‰）：每次抽两队（含「换一批」）独立掷一次。owner 2026-12-09：「龙王可以限制在 1% 的概率刷出，
        /// 并给对面加倍的敌人」。龙王局之外的抽取里没有龙王。
        /// </summary>
        internal const int DragonKingMatchPermille = 10;

        /// <summary>
        /// 胜率模型（2026-12-09 owner：「多场模拟得出大概的胜率，战力离电脑预测越远倍率越高，越近越不能得钱」）：
        /// 一边赢的概率 = 我方合计战力^K ÷（我方^K + 对方^K）。战力表由隔离副本批量对战拟合（ModeHGroupPowerTable），
        /// K 取 7（2026-12-09，三批对局定）：
        /// - 标定批次交叉验证先取 6；按旧抽队范围（0.75～1.33）另打 101 场（prod1），热门实赢 76 场，6 把热门报低了，曾改成 8。
        /// - 抽队收窄到 0.83～1.2 后按新规则再打 150 场（prod2）：强弱差这么小时，8 把强弱算大了（报 78% 的热门实赢约六成），押冷门反而小赚。
        /// - 两批合计 251 场，K = 6 与 7 一样准（logloss 0.6221 / 0.6223）；取 7 时押热门、押冷门每注都亏约 12%（已算抽水与 5% 入场费），
        ///   哪边都占不到便宜。
        /// </summary>
        internal const double WinModelExponent = 7.0;
        /// <summary>报价胜率的上下限（‰）：最稳的一边也只赔 x1.02，最冷门赔到 x11.5。</summary>
        internal const int MinWinPermille = 80;
        internal const int MaxWinPermille = 900;
        /// <summary>
        /// 红队战力 = 蓝队 × 这个范围里的随机倍率（对数均匀）：每场强弱不一，赔率有高有低。
        /// 2026-12-09 由 0.75～1.33 收窄（owner：没意思的局尽量少）：旧范围有约四分之一的局热门胜率超过 85%，
        /// 热门赢了几乎不赚、冷门几乎不赢；收窄后按 K = 7 报价，热门胜率 60% 以下约 32%、60%～75% 约 53%、75%～85% 约 15%，没有超过 85% 的。
        /// </summary>
        internal const double RedPowerRatioMin = 0.83;
        internal const double RedPowerRatioMax = 1.2;
        /// <summary>红队与龙王局那一群落在目标 ±这个比例内就算中（至少 PowerToleranceMin）。</summary>
        internal const float RedPowerBand = 0.05f;
        internal const int PowerToleranceMin = 60;

        /// <summary>每边最多几只百兽志的怪（鸭王杯仍以 Boss 为主，百兽志的怪混在里面凑数）。</summary>
        internal const int MaxBeastsPerSide = 6;
        /// <summary>小明（官方海岛 Boss）：宿主 Boss 表为了波次刷怪刻意排除它，图鉴里有，群战单独补进池。</summary>
        internal const string XiaoMingKey = "Character_Ming";

        /// <summary>
        /// 自定义 Boss 的 AI 互打系数。官方 Health.Hurt 里 AI 打 AI 的伤害乘「攻击方 ÷ 受击方」的 aiCombatFactor，
        /// 鸭王杯的官方 Boss 统一是 1（ModeHSpawnBridge）；龙王、龙裔从官方 Boss_Red 克隆来是 30，女巫是 1.2。
        /// 2026-12-09 实测：系数 30 的龙王单只 16 秒打光 25 只官方 Boss，自己只掉 14% 血——打人放大 30 倍、挨打缩到 1/30，
        /// 「龙王那边必赢」就是押注变印钞机的根源。系数 1 的龙王打不过 9 只；龙王留 2 倍（一只顶一群），其余两只回到 1。
        /// </summary>
        internal const float DragonKingAiCombatFactor = 2f;

        internal static float CustomAiCombatFactor(string key)
        {
            return string.Equals(key, DragonKingConfig.BossNameKey, StringComparison.Ordinal) ? DragonKingAiCombatFactor : 1f;
        }

        /// <summary>
        /// 鸭王杯里焚天龙皇的血量倍率（2026-09-29 第三轮）：本体 800 血，龙王局里对面是一整群官方 Boss，
        /// 一上场被集火半秒就进二阶段、一阶段技能放不出来。×3 后一阶段能放完两三个技能；其余两只不加。
        /// </summary>
        internal const float DragonKingHealthScale = 3f;

        internal static float CustomHealthScale(string key)
        {
            return string.Equals(key, DragonKingConfig.BossNameKey, StringComparison.Ordinal) ? DragonKingHealthScale : 1f;
        }

        /// <summary>同一只自定义 Boss 每边最多几只（特效与技能很重，不让一边刷一排龙王）；官方 Boss 不限。</summary>
        internal const int MaxSameCustomPerSide = 1;
        /// <summary>官方 Boss 战力下限 / 上限（防止个别预设数值异常把配平搞崩）。</summary>
        internal const int MinOfficialPower = 80;
        internal const int MaxOfficialPower = 2500;

        /// <summary>
        /// 每场蓝队的战力目标 = 官方 Boss 平均战力 × 这一档（大致等于「平均几个人」）。
        /// 第 1 场约 4 人份，第 6 场约 17.5 人份，逐场单调爬升；落在目标 ±8% 内就算中。
        /// </summary>
        internal static readonly float[] MatchPowerScale = { 4f, 6f, 8.5f, 11f, 14f, 17.5f };
        internal const float MatchPowerBand = 0.08f;

        /// <summary>第 matchIndex 场（1 起）的蓝队战力目标；池里没有官方 Boss 时按 400 一人估。</summary>
        internal static int TargetPower(int matchIndex, float averagePower)
        {
            int slot = Mathf.Clamp(matchIndex, 1, MatchPowerScale.Length) - 1;
            float average = averagePower > 0f ? averagePower : 400f;
            return Mathf.RoundToInt(average * MatchPowerScale[slot]);
        }
    }

    /// <summary>池里的一种 Boss。</summary>
    internal sealed class ModeHGroupEntry
    {
        /// <summary>preset nameKey（自定义 Boss 为其常量 key）。</summary>
        public string Key;
        /// <summary>显示名（取用时解析，玩家可能切语言）。</summary>
        public string DisplayNameCn;
        public string DisplayNameEn;
        /// <summary>估算战力。</summary>
        public int Power;
        /// <summary>是否本 Mod 的三只自定义 Boss 之一（走托管生成）。</summary>
        public bool IsCustom;
        /// <summary>是否百兽志的家族（调过数值的官方底模克隆，走官方生成事务，见 ModeHGroupBeasts）。</summary>
        public bool IsBeast;

        public string DisplayName
        {
            get
            {
                if (IsCustom || IsBeast) return L10n.T(DisplayNameCn, DisplayNameEn);
                string localized = L10n.T(Key);
                if (!string.IsNullOrEmpty(localized) && localized[0] != '*') return localized;
                return !string.IsNullOrEmpty(DisplayNameCn) ? DisplayNameCn : Key;
            }
        }
    }

    /// <summary>一场的蓝红两队（纯运行时，不落盘：中断重进回到选人页重新抽）。</summary>
    internal sealed class ModeHGroupRoster
    {
        public string RunId;
        public int MatchIndex;
        /// <summary>本场已经换过几批。</summary>
        public int RerollsUsed;
        /// <summary>蓝队（左，Teams.scav）。</summary>
        public readonly List<ModeHGroupEntry> Allies = new List<ModeHGroupEntry>();
        /// <summary>红队（右，Teams.wolf）。</summary>
        public readonly List<ModeHGroupEntry> Enemies = new List<ModeHGroupEntry>();

        public int AllyPower { get { return SumPower(Allies); } }
        public int EnemyPower { get { return SumPower(Enemies); } }

        internal static int SumPower(List<ModeHGroupEntry> list)
        {
            int sum = 0;
            for (int i = 0; i < list.Count; i++) if (list[i] != null) sum += list[i].Power;
            return sum;
        }
    }

    /// <summary>群战 Boss 池与两队抽取。</summary>
    internal static class ModeHGroupPool
    {
        /// <summary>
        /// 用宿主已初始化的 Boss 预设表建池。官方 Boss 必须能在官方目录里查到 preset（查不到就生成不了，不进池）。
        /// 三只自定义 Boss 走各自的托管生成器，战力固定（见 ModeHGroupConfig；龙皇只在龙王局里上场）。
        /// </summary>
        internal static List<ModeHGroupEntry> Build(ModBehaviour owner)
        {
            List<ModeHGroupEntry> pool = new List<ModeHGroupEntry>();
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            List<EnemyPresetInfo> presets = owner != null ? owner.BossFilterEnemyPresets : null;
            if (presets != null)
            {
                for (int i = 0; i < presets.Count; i++)
                {
                    EnemyPresetInfo info = presets[i];
                    if (info == null || string.IsNullOrEmpty(info.name) || !seen.Add(info.name)) continue;
                    // 冠军只追击主玩家，不适用于玩家旁观的两队群战。
                    if (SandstormChampionPoolAdapter.IsPreset(info)) continue;
                    if (IsCustomKey(info.name)) continue; // 自定义三只下面统一登记
                    AddOfficial(pool, info.name, info.displayName);
                }
            }
            if (seen.Add(ModeHGroupConfig.XiaoMingKey)) AddOfficial(pool, ModeHGroupConfig.XiaoMingKey, null);
            AddCustom(pool, DragonDescendantConfig.BOSS_NAME_KEY,
                DragonDescendantConfig.BOSS_NAME_CN, DragonDescendantConfig.BOSS_NAME_EN, ModeHGroupConfig.DragonDescendantPower);
            AddCustom(pool, DragonKingConfig.BossNameKey, DragonKingConfig.BossNameCN, DragonKingConfig.BossNameEN,
                ModeHGroupConfig.DragonKingPower);
            AddCustom(pool, PhantomWitchConfig.BossNameKey, PhantomWitchConfig.BossNameCN, PhantomWitchConfig.BossNameEN,
                ModeHGroupConfig.PhantomWitchPower);
            ModeHGroupBeasts.AppendTo(pool);
            return pool;
        }

        /// <summary>官方 Boss 必须能在官方目录里查到 preset（查不到就生成不了，不进池）；战力先查实测表，没有再按公式估。</summary>
        private static void AddOfficial(List<ModeHGroupEntry> pool, string key, string displayName)
        {
            CharacterRandomPreset preset = ModeHProductionCertification.ResolveAuditedPreset(key);
            if (preset == null) return;
            ModeHGroupEntry entry = new ModeHGroupEntry();
            entry.Key = key;
            entry.DisplayNameCn = !string.IsNullOrEmpty(displayName) ? displayName : key;
            entry.DisplayNameEn = entry.DisplayNameCn;
            entry.Power = ModeHGroupPowerTable.Resolve(key, ComputeOfficialPower(preset));
            pool.Add(entry);
        }

        private static void AddCustom(List<ModeHGroupEntry> pool, string key, string cn, string en, int power)
        {
            if (string.IsNullOrEmpty(key)) return;
            for (int i = 0; i < pool.Count; i++) if (string.Equals(pool[i].Key, key, StringComparison.Ordinal)) return;
            pool.Add(new ModeHGroupEntry { Key = key, DisplayNameCn = cn, DisplayNameEn = en, Power = power, IsCustom = true });
        }

        internal static bool IsCustomKey(string key)
        {
            return string.Equals(key, DragonDescendantConfig.BOSS_NAME_KEY, StringComparison.Ordinal)
                || string.Equals(key, DragonKingConfig.BossNameKey, StringComparison.Ordinal)
                || string.Equals(key, PhantomWitchConfig.BossNameKey, StringComparison.Ordinal);
        }

        /// <summary>
        /// 官方 Boss 战力：生命与伤害倍率的几何平均 ×10，再按移速小幅修正。
        /// 生命 1500、伤害 x1.2、移速 x1 ≈ 424；生命 400 ≈ 200。双方同一把尺子，只用于配平与赔率，不宣称实测胜率。
        /// </summary>
        internal static int ComputeOfficialPower(CharacterRandomPreset preset)
        {
            float health = Mathf.Max(100f, preset.health);
            float damage = Mathf.Max(0.5f, Mathf.Max(preset.damageMultiplier, preset.meleeDamageMultiplier));
            float speed = Mathf.Clamp(preset.moveSpeedFactor, 0.5f, 2f);
            float power = Mathf.Sqrt(health * damage) * 10f * (0.85f + 0.15f * speed);
            return Mathf.Clamp(Mathf.RoundToInt(power),
                ModeHGroupConfig.MinOfficialPower, ModeHGroupConfig.MaxOfficialPower);
        }

        /// <summary>官方 Boss 的平均战力（场次战力目标的单位；不算自定义 Boss 与百兽志的怪）。</summary>
        internal static float AverageOfficialPower(List<ModeHGroupEntry> pool)
        {
            float sum = 0f;
            int count = 0;
            for (int i = 0; pool != null && i < pool.Count; i++)
            {
                if (pool[i] == null || pool[i].IsCustom || pool[i].IsBeast) continue;
                sum += pool[i].Power;
                count++;
            }
            return count > 0 ? sum / count : 0f;
        }

        /// <summary>
        /// 两边一起抽：蓝队按第 matchIndex 场的战力目标（±8%，3~20 人），红队按蓝队战力 × 0.83～1.2（±5%，1~30 人）。
        /// 1% 是龙王局（<see cref="TryRollDragonMatch"/>）；其余抽取不放龙王。
        /// </summary>
        internal static bool TryRollTeams(System.Random rng, List<ModeHGroupEntry> pool, int matchIndex, ModeHGroupRoster roster)
        {
            if (rng == null || pool == null || pool.Count == 0 || roster == null) return false;
            roster.Allies.Clear();
            roster.Enemies.Clear();
            ModeHGroupEntry dragon = null;
            List<ModeHGroupEntry> draw = new List<ModeHGroupEntry>(pool.Count);
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null && string.Equals(pool[i].Key, DragonKingConfig.BossNameKey, StringComparison.Ordinal)) dragon = pool[i];
                else draw.Add(pool[i]);
            }
            if (draw.Count == 0) return false;
            if (dragon != null && rng.Next(1000) < ModeHGroupConfig.DragonKingMatchPermille)
                return TryRollDragonMatch(rng, draw, dragon, roster);
            int target = ModeHGroupConfig.TargetPower(matchIndex, AverageOfficialPower(draw));
            int band = Mathf.Max(1, Mathf.RoundToInt(target * ModeHGroupConfig.MatchPowerBand));
            List<ModeHGroupEntry> blue = RollToPower(rng, draw, target, band,
                ModeHGroupConfig.MinAllyCount, ModeHGroupConfig.MaxAllyCount);
            if (blue == null) return false;
            roster.Allies.AddRange(blue);
            double logMin = Math.Log(ModeHGroupConfig.RedPowerRatioMin);
            double ratio = Math.Exp(logMin + rng.NextDouble() * (Math.Log(ModeHGroupConfig.RedPowerRatioMax) - logMin));
            int redTarget = (int)Math.Round(roster.AllyPower * ratio, MidpointRounding.AwayFromZero);
            List<ModeHGroupEntry> red = RollToPower(rng, draw, redTarget, RedTolerance(redTarget),
                1, ModeHGroupConfig.MaxEnemyCount);
            if (red == null)
            {
                roster.Allies.Clear();
                return false;
            }
            roster.Enemies.AddRange(red);
            return true;
        }

        /// <summary>红队与龙王局那一群的配平容差：目标的 5%，至少 60。</summary>
        internal static int RedTolerance(int target)
        {
            return Math.Max(ModeHGroupConfig.PowerToleranceMin, (int)Math.Round(target * ModeHGroupConfig.RedPowerBand));
        }

        /// <summary>
        /// 龙王局：龙王独自站随机一边，另一边按龙王战力抽一群（±5%，3~30 人，龙裔 / 女巫 / 百兽志的怪照常可能混进去）。
        /// 不看场次目标，第 1 场遇上也是这一整群。
        /// </summary>
        private static bool TryRollDragonMatch(System.Random rng, List<ModeHGroupEntry> draw, ModeHGroupEntry dragon,
            ModeHGroupRoster roster)
        {
            bool dragonOnRed = rng.Next(2) == 1;
            List<ModeHGroupEntry> horde = RollToPower(rng, draw, dragon.Power, RedTolerance(dragon.Power),
                ModeHGroupConfig.MinAllyCount, ModeHGroupConfig.MaxEnemyCount);
            if (horde == null) return false;
            (dragonOnRed ? roster.Enemies : roster.Allies).Add(dragon);
            (dragonOnRed ? roster.Allies : roster.Enemies).AddRange(horde);
            return true;
        }

        /// <summary>
        /// 抽一队到目标战力：随机往里加人（官方 Boss 可重复），停在目标下方随机一点；最后一个冲过头就换成让差值最小的那一个。
        /// 多试几轮，取第一组「人数合规且差值在容差内」的；都不行取差值最小的一组再贪心修一次。
        /// </summary>
        internal static List<ModeHGroupEntry> RollToPower(System.Random rng, List<ModeHGroupEntry> pool, int target,
            int tolerance, int minCount, int maxCount)
        {
            List<ModeHGroupEntry> best = null;
            int bestDiff = int.MaxValue;
            for (int attempt = 0; attempt < 64; attempt++)
            {
                List<ModeHGroupEntry> team = new List<ModeHGroupEntry>();
                int stopAt = target - tolerance + rng.Next(0, tolerance + 1);
                int sum = 0;
                int guard = 0;
                while ((sum < stopAt || team.Count < minCount) && team.Count < maxCount && guard++ < 400)
                {
                    ModeHGroupEntry pick = pool[rng.Next(pool.Count)];
                    if (!CanAdd(team, pick)) continue;
                    team.Add(pick);
                    sum += pick.Power;
                }
                if (sum - target > tolerance && team.Count > minCount)
                {
                    // 最后一个冲过头：换成让差值最小的那一个（同样守自定义上限）
                    ModeHGroupEntry last = team[team.Count - 1];
                    team.RemoveAt(team.Count - 1);
                    int without = sum - last.Power;
                    ModeHGroupEntry replacement = null;
                    int replacementDiff = int.MaxValue;
                    int offset = rng.Next(pool.Count);
                    for (int i = 0; i < pool.Count; i++)
                    {
                        ModeHGroupEntry candidate = pool[(i + offset) % pool.Count];
                        if (!CanAdd(team, candidate)) continue;
                        int diff = Math.Abs(without + candidate.Power - target);
                        if (diff < replacementDiff) { replacementDiff = diff; replacement = candidate; }
                    }
                    if (replacement != null && (team.Count < minCount || replacementDiff < Math.Abs(without - target)))
                    {
                        team.Add(replacement);
                        sum = without + replacement.Power;
                    }
                    else sum = without;
                }
                if (team.Count < minCount) continue;
                int finalDiff = Math.Abs(sum - target);
                if (finalDiff <= tolerance)
                {
                    best = team;
                    bestDiff = finalDiff;
                    break;
                }
                if (finalDiff < bestDiff)
                {
                    best = team;
                    bestDiff = finalDiff;
                }
            }
            if (best == null) return null;
            if (bestDiff > tolerance) GreedyFix(pool, best, target, tolerance, minCount, maxCount);
            return best;
        }

        /// <summary>兜底：差太多时逐个加 / 减，直到进容差或没得改（池里最小战力远低于容差，实际总能收敛）。</summary>
        private static void GreedyFix(List<ModeHGroupEntry> pool, List<ModeHGroupEntry> team, int target, int tolerance,
            int minCount, int maxCount)
        {
            for (int step = 0; step < 64; step++)
            {
                int sum = ModeHGroupRoster.SumPower(team);
                int diff = sum - target;
                if (Math.Abs(diff) <= tolerance) return;
                if (diff < 0)
                {
                    if (team.Count >= maxCount) return;
                    ModeHGroupEntry add = null;
                    int addDiff = Math.Abs(diff);
                    for (int i = 0; i < pool.Count; i++)
                    {
                        if (!CanAdd(team, pool[i])) continue;
                        int d = Math.Abs(diff + pool[i].Power);
                        if (d < addDiff) { addDiff = d; add = pool[i]; }
                    }
                    if (add == null) return;
                    team.Add(add);
                }
                else
                {
                    if (team.Count <= minCount) return;
                    int removeIndex = -1;
                    int removeDiff = Math.Abs(diff);
                    for (int i = 0; i < team.Count; i++)
                    {
                        int d = Math.Abs(diff - team[i].Power);
                        if (d < removeDiff) { removeDiff = d; removeIndex = i; }
                    }
                    if (removeIndex < 0) return;
                    team.RemoveAt(removeIndex);
                }
            }
        }

        private static bool CanAdd(List<ModeHGroupEntry> team, ModeHGroupEntry pick)
        {
            if (pick == null) return false;
            if (!pick.IsCustom && !pick.IsBeast) return true;
            int same = 0, beasts = 0;
            for (int i = 0; i < team.Count; i++)
            {
                if (team[i] == null) continue;
                if (team[i].IsBeast) beasts++;
                if (string.Equals(team[i].Key, pick.Key, StringComparison.Ordinal)) same++;
            }
            return pick.IsBeast ? beasts < ModeHGroupConfig.MaxBeastsPerSide : same < ModeHGroupConfig.MaxSameCustomPerSide;
        }
    }

    /// <summary>
    /// 群战的预测胜率与报价：一边赢的概率 = 我方合计战力^K ÷（我方^K + 对方^K），夹在 MinWinPermille～MaxWinPermille。
    /// 赢了拿回 = 押金 ×（1000 − 抽水）÷ 预测胜率，锁盘时冻结进押注账本（ModeHCashBetService 的 quotedWinPermille）。
    /// </summary>
    internal static class ModeHGroupOdds
    {
        internal static int WinPermille(int mine, int theirs)
        {
            double m = Math.Max(1, mine);
            double t = Math.Max(1, theirs);
            double p = 1d / (1d + Math.Pow(t / m, ModeHGroupConfig.WinModelExponent));
            int permille = (int)Math.Round(p * 1000d, MidpointRounding.AwayFromZero);
            return Math.Max(ModeHGroupConfig.MinWinPermille, Math.Min(ModeHGroupConfig.MaxWinPermille, permille));
        }

        /// <summary>旧赔率档（1–5）：锁盘 DTO、分档统计与名人堂沿用，取假定胜率表里最接近的一档。</summary>
        internal static int TierFor(int winPermille)
        {
            int best = ModeHConfig.MinOdds;
            int bestDiff = int.MaxValue;
            for (int tier = ModeHConfig.MinOdds; tier <= ModeHConfig.MaxOdds; tier++)
            {
                int diff = Math.Abs(ModeHConfig.CashBetAssumedWinPermilleByOdds[tier] - winPermille);
                if (diff < bestDiff) { bestDiff = diff; best = tier; }
            }
            return best;
        }

        /// <summary>「x1.84」：押中拿回押出去的几倍。</summary>
        internal static string FormatPayout(int winPermille)
        {
            return "x" + ((1000m - ModeHConfig.CashBetHouseCutPermille) / Math.Max(1, winPermille))
                .ToString("0.00", CultureInfo.InvariantCulture);
        }
    }
}
