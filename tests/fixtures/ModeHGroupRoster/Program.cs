using System;
using System.Collections.Generic;
using BossRush;

internal static class Program
{
    private static int _failures;

    private static void Check(bool condition, string name)
    {
        if (condition) return;
        _failures++;
        Console.WriteLine("FAIL " + name);
    }

    private static int Main()
    {
        ModBehaviour host = new ModBehaviour();
        // 十二个官方 Boss：生命 400~5200、伤害倍率 0.8~2.2，另有一个目录里查不到的（不能进池）
        for (int i = 0; i < 12; i++)
        {
            string key = "Cname_Boss_" + i;
            host.BossFilterEnemyPresets.Add(new EnemyPresetInfo { name = key, displayName = "Boss" + i, baseHealth = 400 + i * 400 });
            ModeHProductionCertification.Catalog[key] = new CharacterRandomPreset
            {
                health = 400f + i * 400f, damageMultiplier = 0.8f + (i % 8) * 0.2f,
                meleeDamageMultiplier = 1f, moveSpeedFactor = 0.9f + (i % 3) * 0.1f,
            };
        }
        host.BossFilterEnemyPresets.Add(new EnemyPresetInfo { name = "Cname_Missing", baseHealth = 900 });
        // 宿主表里登记过的自定义 Boss 不能按官方口径重复进池
        host.BossFilterEnemyPresets.Add(new EnemyPresetInfo { name = DragonKingConfig.BossNameKey, baseHealth = 800 });

        host.BossFilterEnemyPresets.Add(new EnemyPresetInfo { name = SandstormChampionPoolAdapter.NameKey });
        ModeHProductionCertification.Catalog[SandstormChampionPoolAdapter.NameKey] = new CharacterRandomPreset();
        List<ModeHGroupEntry> pool = ModeHGroupPool.Build(host);
        Check(pool.Count == 15, "pool = 12 official + 3 custom (missing preset excluded)");
        int customs = 0;
        foreach (ModeHGroupEntry entry in pool)
        {
            Check(entry.Key != "Cname_Missing", "preset missing from official catalog is not spawnable");
            if (!entry.IsCustom)
            {
                Check(entry.Power >= ModeHGroupConfig.MinOfficialPower && entry.Power <= ModeHGroupConfig.MaxOfficialPower,
                    "official power clamped: " + entry.Key + "=" + entry.Power);
                continue;
            }
            customs++;
            // 2026-12-09 批量对战实测（ModeHGroupPowerTable 同一口径）
            int expected = entry.Key == DragonKingConfig.BossNameKey ? 3100
                : entry.Key == DragonDescendantConfig.BOSS_NAME_KEY ? 360
                : entry.Key == PhantomWitchConfig.BossNameKey ? 930 : -1;
            Check(entry.Power == expected, "custom boss power (Dragon King 3100, Descendant 360, Witch 930): " + entry.Key);
        }
        Check(customs == 3, "all three custom bosses join the pool once");
        // AI 互打系数：龙王留 2 倍，龙裔、女巫回到与官方 Boss 相同的 1（2026-12-09 实测重标）
        Check(ModeHGroupConfig.CustomAiCombatFactor(DragonKingConfig.BossNameKey) == 2f, "dragon king AI combat factor 2");
        Check(ModeHGroupConfig.CustomAiCombatFactor(DragonDescendantConfig.BOSS_NAME_KEY) == 1f
            && ModeHGroupConfig.CustomAiCombatFactor(PhantomWitchConfig.BossNameKey) == 1f, "descendant / witch AI combat factor 1");
        Check(ModeHGroupPool.Build(new ModBehaviour()).Count == 3, "empty host table still yields the three custom bosses");
        Check(ModeHGroupPowerTable.Resolve("Cname_NotInTable", 123) == 123, "power table falls back to the formula estimate");

        // 小明：宿主 Boss 表刻意不收，群战单独补进池；宿主表里有也只进一次
        ModeHProductionCertification.Catalog[ModeHGroupConfig.XiaoMingKey] = new CharacterRandomPreset { health = 1600f };
        Check(CountKey(ModeHGroupPool.Build(host), ModeHGroupConfig.XiaoMingKey) == 1, "xiao ming joins the pool");
        host.BossFilterEnemyPresets.Add(new EnemyPresetInfo { name = ModeHGroupConfig.XiaoMingKey });
        Check(CountKey(ModeHGroupPool.Build(host), ModeHGroupConfig.XiaoMingKey) == 1, "xiao ming listed by the host joins only once");
        host.BossFilterEnemyPresets.RemoveAt(host.BossFilterEnemyPresets.Count - 1);
        ModeHProductionCertification.Catalog.Remove(ModeHGroupConfig.XiaoMingKey);

        // 胜率模型：势均力敌五五开；强的一边胜率更高、赔得更少；夹在 80‰～900‰
        Check(ModeHGroupOdds.WinPermille(1000, 1000) == 500, "even power is a coin flip");
        Check(ModeHGroupOdds.WinPermille(1250, 1000) > 800 && ModeHGroupOdds.WinPermille(1250, 1000) < 850, "1.25x power wins about 83% (K = 7)");
        Check(ModeHGroupOdds.WinPermille(800, 1000) > 150 && ModeHGroupOdds.WinPermille(800, 1000) < 200, "0.8x power wins about 17%");
        Check(ModeHGroupOdds.WinPermille(1400, 1000) == ModeHGroupConfig.MaxWinPermille, "1.4x power already hits the 90% cap");
        Check(ModeHGroupOdds.WinPermille(1000, 1250) + ModeHGroupOdds.WinPermille(1250, 1000) == 1000, "both sides sum to 100% below the cap");
        Check(ModeHGroupOdds.WinPermille(100000, 1) == ModeHGroupConfig.MaxWinPermille
            && ModeHGroupOdds.WinPermille(1, 100000) == ModeHGroupConfig.MinWinPermille, "win chance clamped");
        Check(ModeHGroupOdds.WinPermille(0, 0) == 500, "empty sides do not divide by zero");
        int lastWin = 0;
        for (int mine = 500; mine <= 2000; mine += 50)
        {
            int win = ModeHGroupOdds.WinPermille(mine, 1000);
            Check(win >= lastWin, "win chance rises with power: " + mine);
            lastWin = win;
        }
        Check(ModeHGroupOdds.FormatPayout(500) == "x1.84", "even match pays x1.84 (8% house cut)");
        Check(ModeHGroupOdds.FormatPayout(ModeHGroupConfig.MaxWinPermille) == "x1.02", "the safest side barely pays");
        Check(ModeHGroupOdds.TierFor(1000) == ModeHConfig.MinOdds && ModeHGroupOdds.TierFor(80) == ModeHConfig.MaxOdds
            && ModeHGroupOdds.TierFor(560) == 3, "legacy tier is the nearest assumed win chance");

        float average = ModeHGroupPool.AverageOfficialPower(pool);
        int[] minPower = new int[7], maxPower = new int[7], minCount = new int[7], maxCount = new int[7];
        long[] sumPower = new long[7];
        for (int m = 1; m <= 6; m++) { minPower[m] = int.MaxValue; minCount[m] = int.MaxValue; }
        int rollFailures = 0, duplicateRosters = 0, rolls = 0, dragonMatches = 0, dragonOnRed = 0, redStronger = 0, redWeaker = 0; int[] favouriteBuckets = new int[4];
        double minRatio = double.MaxValue, maxRatio = 0d;
        int[] normalRolls = new int[7];
        const int Seeds = 1500;
        for (int seed = 0; seed < Seeds; seed++)
        {
            for (int m = 1; m <= 6; m++)
            {
                System.Random rng = new System.Random(seed * 7 + m);
                ModeHGroupRoster roster = new ModeHGroupRoster();
                if (!ModeHGroupPool.TryRollTeams(rng, pool, m, roster)) { rollFailures++; continue; }
                rolls++;
                bool dragonBlue = HasKey(roster.Allies, DragonKingConfig.BossNameKey);
                bool dragonRed = HasKey(roster.Enemies, DragonKingConfig.BossNameKey);
                if (dragonBlue || dragonRed)
                {
                    // 龙王局：龙王独自一边，另一边按龙王战力配一群；不计入场次爬升统计
                    dragonMatches++;
                    if (dragonRed) dragonOnRed++;
                    List<ModeHGroupEntry> dragonSide = dragonRed ? roster.Enemies : roster.Allies;
                    List<ModeHGroupEntry> horde = dragonRed ? roster.Allies : roster.Enemies;
                    Check(!(dragonBlue && dragonRed), "dragon king stands on one side only m" + m + " #" + seed);
                    Check(dragonSide.Count == 1, "dragon king stands alone m" + m + " #" + seed);
                    Check(horde.Count >= ModeHGroupConfig.MinAllyCount && horde.Count <= ModeHGroupConfig.MaxEnemyCount,
                        "horde count within 3~30 m" + m + " #" + seed);
                    Check(Math.Abs(roster.AllyPower - roster.EnemyPower) <= ModeHGroupPool.RedTolerance(ModeHGroupConfig.DragonKingPower),
                        "dragon match horde within 5% of the dragon king m" + m + " #" + seed);
                    Check(CustomCapHeld(horde), "horde custom cap m" + m + " #" + seed);
                    continue;
                }
                normalRolls[m]++;
                int count = roster.Allies.Count;
                Check(count >= 3 && count <= 20, "blue count within 3~20 m" + m + " #" + seed);
                Check(roster.Enemies.Count >= 1 && roster.Enemies.Count <= ModeHGroupConfig.MaxEnemyCount, "red count bounds m" + m);
                // 红队 = 蓝队 × RedPowerRatioMin～Max（±5%）：每场强弱不一，赔率才有高有低
                int low = (int)(roster.AllyPower * ModeHGroupConfig.RedPowerRatioMin);
                int high = (int)Math.Ceiling(roster.AllyPower * ModeHGroupConfig.RedPowerRatioMax);
                Check(roster.EnemyPower >= low - ModeHGroupPool.RedTolerance(low)
                    && roster.EnemyPower <= high + ModeHGroupPool.RedTolerance(high),
                    "red power within the red/blue ratio range m" + m + " #" + seed + " " + roster.AllyPower + "/" + roster.EnemyPower);
                double ratio = (double)roster.EnemyPower / Math.Max(1, roster.AllyPower);
                minRatio = Math.Min(minRatio, ratio);
                maxRatio = Math.Max(maxRatio, ratio);
                if (ratio >= 1.1d) redStronger++;
                if (ratio <= 1d / 1.1d) redWeaker++;
                // 热门一边的预测胜率分布：超过 85% 的是「没意思的局」（热门赢了几乎不赚、冷门几乎不赢）
                int blueWin = ModeHGroupOdds.WinPermille(roster.AllyPower, roster.EnemyPower);
                int favourite = Math.Max(blueWin, 1000 - blueWin);
                favouriteBuckets[favourite <= 600 ? 0 : favourite <= 750 ? 1 : favourite <= 850 ? 2 : 3]++;
                Check(CustomCapHeld(roster.Allies) && CustomCapHeld(roster.Enemies), "custom cap m" + m + " #" + seed);
                if (HasDuplicate(roster.Allies) || HasDuplicate(roster.Enemies)) duplicateRosters++;
                minPower[m] = Math.Min(minPower[m], roster.AllyPower);
                maxPower[m] = Math.Max(maxPower[m], roster.AllyPower);
                minCount[m] = Math.Min(minCount[m], count);
                maxCount[m] = Math.Max(maxCount[m], count);
                sumPower[m] += roster.AllyPower;
            }
        }
        Check(rollFailures == 0, "team roll never fails on a normal pool");
        // 每次抽取独立 1%：9000 次期望 90 次，3σ 约 ±28
        Check(dragonMatches >= 55 && dragonMatches <= 125, "dragon king match ~1% of rolls: " + dragonMatches + "/" + rolls);
        Check(dragonOnRed > 0 && dragonOnRed < dragonMatches, "dragon king may stand on either side");
        Console.WriteLine("dragon king matches " + dragonMatches + "/" + rolls + " (red side " + dragonOnRed + ")");
        Check(duplicateRosters > 0, "official bosses may repeat within a team");
        for (int m = 1; m <= 6; m++)
        {
            int target = ModeHGroupConfig.TargetPower(m, average);
            Console.WriteLine("m" + m + ": target " + target + " blue power " + minPower[m] + ".." + maxPower[m]
                + " avg " + (sumPower[m] / Math.Max(1, normalRolls[m])) + " count " + minCount[m] + ".." + maxCount[m]);
            if (m > 1)
            {
                Check(sumPower[m] / Math.Max(1, normalRolls[m]) > sumPower[m - 1] / Math.Max(1, normalRolls[m - 1]),
                    "average blue power rises every match (m" + m + ")");
                Check(minPower[m] > maxPower[m - 1] * 0.95f, "match m" + m + " is not weaker than the previous match");
            }
        }
        Check(maxCount[6] >= 16, "the last match reaches the top of the count range");
        Check(maxCount[1] <= 8, "the first match stays small");
        int normal = favouriteBuckets[0] + favouriteBuckets[1] + favouriteBuckets[2] + favouriteBuckets[3];
        Console.WriteLine("group roll: red/blue " + minRatio.ToString("0.00") + ".." + maxRatio.ToString("0.00")
            + ", red >=1.1x " + redStronger + ", red <=1/1.1x " + redWeaker + " of " + rolls
            + "; favourite <=60% " + favouriteBuckets[0] + ", 60-75% " + favouriteBuckets[1]
            + ", 75-85% " + favouriteBuckets[2] + ", >85% " + favouriteBuckets[3] + " of " + normal);
        Check(redStronger > rolls / 8 && redWeaker > rolls / 8, "both directions of a clear favourite are common");
        Check(favouriteBuckets[3] * 100 <= normal * 3, "matches with a >85% favourite stay rare (<=3%)");
        Check(favouriteBuckets[0] * 100 <= normal * 40, "not every match is a coin flip");

        // 百兽志的怪：每边最多 6 只，不拉低场次战力目标的单位（官方平均）
        for (int i = 0; i < 40; i++)
            ModeHGroupBeasts.Families.Add(new ModeHGroupEntry
            {
                Key = "BossRush_Bestiary_f" + i, DisplayNameCn = "怪" + i, DisplayNameEn = "Beast" + i, Power = 90 + i * 2, IsBeast = true,
            });
        List<ModeHGroupEntry> beastPool = ModeHGroupPool.Build(host);
        Check(beastPool.Count == 55, "pool = 12 official + 3 custom + 40 beasts");
        Check(Math.Abs(ModeHGroupPool.AverageOfficialPower(beastPool) - average) < 0.01f, "beasts do not move the official average");
        int beastRosters = 0, beastFailures = 0;
        for (int seed = 0; seed < 3000; seed++)
        {
            ModeHGroupRoster roster = new ModeHGroupRoster();
            if (!ModeHGroupPool.TryRollTeams(new System.Random(seed), beastPool, 1 + seed % 6, roster)) { beastFailures++; continue; }
            int blueBeasts = CountBeasts(roster.Allies), redBeasts = CountBeasts(roster.Enemies);
            Check(blueBeasts <= ModeHGroupConfig.MaxBeastsPerSide && redBeasts <= ModeHGroupConfig.MaxBeastsPerSide,
                "at most 6 beasts per side #" + seed + " " + blueBeasts + "/" + redBeasts);
            if (blueBeasts + redBeasts > 0) beastRosters++;
        }
        Check(beastFailures == 0, "rolls with beasts never fail");
        Check(beastRosters > 2000, "beasts show up in most matches: " + beastRosters);
        ModeHGroupBeasts.Families.Clear();

        // 名人堂：编码往返、排名、满员淘汰
        List<ModeHHallOfFameRecordDto> records = new List<ModeHHallOfFameRecordDto>
        {
            Group("a", 3, 6, 5000, "2026-01-01"), Group("b", 5, 6, -100, "2026-01-02"),
            Group("c", 5, 6, 8000, "2026-01-03"), Legacy("old", "2025-12-01"), Group("d", 3, 6, 5000, "2025-12-31"),
        };
        int wins, matches; long net;
        Check(ModeHGroupHallOfFame.TryDecodeScore(records[2], out wins, out matches, out net)
            && wins == 5 && matches == 6 && net == 8000, "score round trip");
        Check(!ModeHGroupHallOfFame.TryDecodeScore(records[3], out wins, out matches, out net), "legacy champion record is not a group score");
        List<ModeHHallOfFameRecordDto> ranked = ModeHGroupHallOfFame.Rank(records);
        Check(ranked.Count == 4, "legacy record left out of the ranking");
        Check(ranked[0].hallOfFameId == "c" && ranked[1].hallOfFameId == "b"
            && ranked[2].hallOfFameId == "d" && ranked[3].hallOfFameId == "a", "rank by wins, then net, then earlier season");
        Check(records[ModeHGroupHallOfFame.FindEvictionIndex(records)].hallOfFameId == "a", "full hall evicts the lowest-ranked season");
        Check(ModeHGroupHallOfFame.FindEvictionIndex(new List<ModeHHallOfFameRecordDto> { Legacy("x", "1"), Legacy("y", "2") }) == 0,
            "without group records the oldest (index 0) is evicted as before");

        // 2026-12-25 名人堂比筹码：筹码赛季排在押真钱的旧赛季前面，先比筹码、再比押中场数；旧赛季之间照旧
        long bestChips;
        Check(!ModeHGroupHallOfFame.TryGetBestChips(records, out bestChips), "no chip season yet: no personal best");
        records.Add(Chips("e", 1, 6, 31800, "2026-02-01")); records.Add(Chips("f", 6, 6, 9000, "2026-02-02"));
        records.Add(Chips("g", 4, 6, 31800, "2026-02-03")); records.Add(Chips("h", 4, 6, 31800, "2026-01-15"));
        records.Add(Chips("i", 0, 6, 100, "2026-02-04")); // 押中 0 场、只剩 100 筹码：仍排在每一个押真钱的旧赛季前面
        ranked = ModeHGroupHallOfFame.Rank(records);
        Check(ranked.Count == 9 && ranked[0].hallOfFameId == "h" && ranked[1].hallOfFameId == "g"
            && ranked[2].hallOfFameId == "e" && ranked[3].hallOfFameId == "f", "chip seasons rank by chips, then wins, then earlier season");
        Check(ranked[4].hallOfFameId == "i", "the weakest chip season still ranks ahead of every real-money season");
        Check(ranked[5].hallOfFameId == "c" && ranked[6].hallOfFameId == "b" && ranked[7].hallOfFameId == "d" && ranked[8].hallOfFameId == "a",
            "real-money seasons keep their old order behind every chip season");
        Check(ModeHGroupHallOfFame.TryGetBestChips(records, out bestChips) && bestChips == 31800, "personal best is the highest chip season, uncapped");
        Check(ModeHGroupHallOfFame.IsChipRecord(records[5]) && !ModeHGroupHallOfFame.IsChipRecord(records[2])
            && ModeHGroupHallOfFame.TryDecodeScore(records[5], out wins, out matches, out net) && wins == 1 && matches == 6 && net == 31800,
            "the chip tag leaves the three-part score readable");
        Check(records[ModeHGroupHallOfFame.FindEvictionIndex(records)].hallOfFameId == "a", "a full hall evicts a real-money season before any chip season");
        records.RemoveAll(r => ModeHGroupHallOfFame.IsGroupRecord(r) && !ModeHGroupHallOfFame.IsChipRecord(r));
        Check(records[ModeHGroupHallOfFame.FindEvictionIndex(records)].hallOfFameId == "i", "among chip seasons the fewest chips goes first; the best stays");

        Console.WriteLine(_failures == 0 ? "ModeHGroupRoster: PASS" : "ModeHGroupRoster: FAIL (" + _failures + ")");
        return _failures == 0 ? 0 : 1;
    }

    private static bool CustomCapHeld(List<ModeHGroupEntry> team)
    {
        Dictionary<string, int> seen = new Dictionary<string, int>();
        foreach (ModeHGroupEntry entry in team)
        {
            if (!entry.IsCustom) continue;
            int count;
            seen.TryGetValue(entry.Key, out count);
            if (++count > ModeHGroupConfig.MaxSameCustomPerSide) return false;
            seen[entry.Key] = count;
        }
        return true;
    }

    private static int CountKey(List<ModeHGroupEntry> team, string key)
    {
        int count = 0;
        foreach (ModeHGroupEntry entry in team) if (entry != null && entry.Key == key) count++;
        return count;
    }

    private static int CountBeasts(List<ModeHGroupEntry> team)
    {
        int count = 0;
        foreach (ModeHGroupEntry entry in team) if (entry != null && entry.IsBeast) count++;
        return count;
    }

    private static bool HasKey(List<ModeHGroupEntry> team, string key)
    {
        foreach (ModeHGroupEntry entry in team) if (entry != null && entry.Key == key) return true;
        return false;
    }

    private static bool HasDuplicate(List<ModeHGroupEntry> team)
    {
        HashSet<string> seen = new HashSet<string>();
        foreach (ModeHGroupEntry entry in team) if (!seen.Add(entry.Key)) return true;
        return false;
    }

    private static ModeHHallOfFameRecordDto Group(string id, int wins, int matches, long net, string created)
    {
        return new ModeHHallOfFameRecordDto
        {
            hallOfFameId = id, archetypeId = ModeHGroupHallOfFame.ArchetypeTag,
            quirkId = ModeHGroupHallOfFame.EncodeScore(wins, matches, net), createdUtc = created,
        };
    }

    private static ModeHHallOfFameRecordDto Chips(string id, int wins, int matches, long chips, string created)
    {
        ModeHHallOfFameRecordDto record = Group(id, wins, matches, chips, created);
        record.anomalyId = ModeHGroupHallOfFame.ChipTag;
        return record;
    }

    private static ModeHHallOfFameRecordDto Legacy(string id, string created)
    {
        return new ModeHHallOfFameRecordDto { hallOfFameId = id, archetypeId = "assault", quirkId = "soft_target", createdUtc = created };
    }
}
