#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestGuideJudges.cs - F3 百兽志验收引导的纯判据（只在 Dev 构建）
// ============================================================================
// 取数在 BestiaryTestGuide.Observe（只读百兽志出击状态与官方关卡），这里只吃一份观测快照、返回判定，
// 不引用 Unity 与游戏类型：执行回归 BestiaryRules 直接编这份文件跑（DebugAndTools/AGENTS.md「判据与取数分开」）。
// 2026-11-30 刷怪改成泰拉瑞亚式环带刷怪（Bestiary/BestiaryRules.cs 文件头），剧本跟着换成 11 项，对应 M_BESTIARY_01–06。
// 同日铺开到六张官方图、每图 7 个家族，加 9 项：07a–07h 在零号区看夜行、天气、稀有、精英四种槽位与带队、溃散、拾尸、捕猎、呼救
// （M_BESTIARY_07，每项让百兽志按 ScenarioFor 给的场景挑家族），08 请 owner 去别的官方图看名字与模样（M_BESTIARY_08）。
// 同日给每个家族加了专属招式，再加 07i：零号区里至少见到 GuideAbilityKinds 种不同类别的招式（M_BESTIARY_07），共 21 项。
// 判定四种：Waiting 还没到能判的时候（同时告诉 owner 该做什么、这一秒为什么没刷）；Pass / Fail 自动定论；
// Manual 自动这边没发现问题，剩下要 owner 亲眼看，看完按键记。
// 记录规则也在这里（Settle / AutoMark）：自动的通过 / 失败要连续两次取数一致才记，免得切图那一下的半截状态被记成结论；
// 自动失败可以盖掉自动通过，反过来不行；owner 手动记过的项不再被自动判定改。
// ============================================================================

namespace BossRush
{
    internal enum BestiaryGuideStep
    {
        FirstSpawn,
        FamiliesMet,
        LooksRight,
        KillOne,
        EnglishNames,
        PerfCap,
        Recall,
        LootBudget,
        ArenaSkips,
        ResumesAfterArena,
        OfficialKept,
        NightFamily,
        WeatherFamily,
        RareRunsAway,
        EliteLeadsPack,
        PackRouts,
        Scavenging,
        Hunting,
        CallsForHelp,
        FamilyAbilities,
        OtherBiomes,
        MapPins,
        Lairs,
        OfficialTradeAndQuest,
    }

    internal enum BestiaryGuideState { Waiting, Pass, Fail, Manual }

    internal enum BestiaryGuideMark { Untested, Pass, Fail }

    /// <summary>引导每 0.5 秒取一次的观测。只放基本类型，执行回归可以直接构造。百兽志的读数由 BestiaryRaid.DevObserve 填。</summary>
    internal struct BestiaryGuideSnapshot
    {
        internal int LevelId;            // 当前 LevelManager 的实例号，没有关卡时为 0
        internal float SecondsInLevel;   // 进这张图之后过了多少游戏秒
        internal bool OnGroundZero;      // 主场景是零号区
        internal bool InNormalRaid;      // 普通官方出击（FieldAdventureSupport.TryGetRaid）
        internal bool ModeActive;        // 有 BossRush 模式占着地图，或 BossRush 入场流程还没走完
        internal bool RaidOpen;          // 百兽志在当前关卡建立了出击状态
        internal bool Frozen;            // 出击状态建立后有模式占了地图，已停刷
        internal int Spawned;            // 本趟刷出的只数
        internal int FamiliesTotal, FamiliesSeen; // 本趟参与的普通家族、其中刷出过的（01b 只看普通槽位）
        internal int Alive, AliveCap;    // 百兽志存活只数（窝里出来的除外）与本趟存活上限
        internal int HabitatAlive;       // 窝里出来、还活着的（不占同时存活上限）
        internal int Dens;               // 本趟开图挑出的兽窝几处
        internal float NearestDen;       // 离玩家最近一处还没打完的窝多远（水平，米），一处都没有为 -1
        internal float DenRadius;        // 窝里成员散在中心几米内
        internal int Dead, Recalled, NotHostile;
        internal bool DistanceRecallConfirmed;
        internal int LootDown, NoLootDown; // 倒下的：掉箱的、不掉箱的
        internal float LastSpawnDistance; // 最近一只出生时离玩家多远（米），还没刷过为 -1
        internal float RingMin, RingMax, RecallDistance;
        internal int LootBudget, LootUsed;
        internal int OfficialAlive, OfficialActive, Active; // 官方存活、官方醒着的、百兽志醒着的（含窝里出来的）
        internal int OfficialCeiling;    // 性能上限：原版本趟最挤处同时醒着的数
        internal int OverTicks;          // 醒着的官方 + 百兽志超过上限、又收不回的秒数
        internal int Officials, Points, SampledPoints, Unreachable;
        internal BestiarySpawnBlock Block; // 最近一秒为什么没刷
        internal bool Chinese;
        internal int NamesTotal, NamesMatch; // 家族名按当前语言查表，对得上的个数

        // ---- 2026-11-30 六张官方图铺开：槽位、带队与习性（07a–08，对应 M_BESTIARY_07 / 08） ----
        internal string BiomeId;         // 当前主场景的群系 id，不在数据表里为 null
        internal bool AtNight, Indoor;   // 百兽志这一秒按什么时段、室内外挑家族（含 Dev 场景覆盖）
        internal BestiaryWeather Weather; // 同上，天气
        internal BestiaryDevScenario Scenario; // 引导当前让百兽志按哪个场景挑家族（只影响百兽志自己的挑选）
        internal bool RareHere;          // 本趟稀有家族在不在这张图（掷骰，或 Dev 场景 Rare）
        internal int NightSpawned, WeatherSpawned, RareSpawned, EliteSpawned, FollowersSpawned; // 各槽位本趟刷出的只数（手下单算）
        internal int PackFollowing;      // 活着、正跟着活着的领队走的手下（BestiaryEcology.DevObserve 填）
        internal int FleeStarts, RareFlees, Routs, Scavenges, Hunts, Calls; // 习性本趟触发次数（BestiaryEcology.DevObserve 填）
        internal int OtherBiomesSeen;    // 引导开着以来，零号区以外刷出过百兽志的官方群系个数（引导自己累计）
        internal int AbilityKinds, AbilityUses; // 本趟用出过几种类别的专属招式、一共几次（BestiaryEcology.DevObserve 填）
    }

    internal struct BestiaryGuideVerdict
    {
        internal BestiaryGuideState State;
        internal string ReasonCn, ReasonEn;
    }

    internal static class BestiaryGuideJudges
    {
        // 出图时必须同时有仓库两端的实测值；局内只按背包与未归还件数判。
        internal static string PackEvidenceError(bool inRaid, bool hasBaseline, bool hasFinal)
        {
            if (inRaid) return null;
            if (!hasBaseline) return "storage_no_baseline";
            return hasFinal ? null : "storage_unreadable";
        }

        internal static bool PackMatches(int expected, int carried, int away, int depotBefore, int depotAfter)
        {
            return (long)carried + away + depotAfter - depotBefore == expected;
        }

        internal static bool PropsMatch(int declared, int registeredAndShowing, int officialShowing, int wrongSlots)
        {
            return registeredAndShowing == declared && officialShowing == 0 && wrongSlots == 0;
        }

        /// <summary>进图后等多久才把「还没出现」判成失败。</summary>
        internal const float SettleSeconds = 10f;

        /// <summary>自动的通过 / 失败要连续几次取数一致才记。</summary>
        internal const int LatchPolls = 2;

        /// <summary>引导开着时的掉落预算：前 2 只掉箱，第 3 只起不掉（04 项要看到不掉箱的）。</summary>
        internal const int GuideLootBudget = 2;

        /// <summary>出生距离的容差：选点时离玩家不近于官方 25 m、不远于环外圈加窝的半径，官方异步创建的一两秒里玩家还在走动。</summary>
        internal const float SpawnDriftSlack = 8f;

        /// <summary>02 项至少看这么久、刷出这么多只才判通过。</summary>
        internal const float PerfWatchSeconds = 60f;
        internal const int PerfWatchSpawns = 3;

        /// <summary>群系表里零号区的 id：07a–07h 在零号区做，08 数零号区以外的群系。</summary>
        internal const string GroundZeroBiome = "GroundZero";

        #region 纯判据

        /// <summary>每一项让百兽志按哪个场景挑家族：引导换项时设 BestiaryRuntimeModule.DevScenario，结束时还原。</summary>
        internal static BestiaryDevScenario ScenarioFor(BestiaryGuideStep step)
        {
            switch (step)
            {
                case BestiaryGuideStep.NightFamily:
                case BestiaryGuideStep.CallsForHelp: // 零号区会呼救的提灯鸭是夜行家族
                    return BestiaryDevScenario.Night;
                case BestiaryGuideStep.WeatherFamily:
                    return BestiaryDevScenario.Weather;
                case BestiaryGuideStep.RareRunsAway:
                    return BestiaryDevScenario.Rare;
                case BestiaryGuideStep.EliteLeadsPack:
                case BestiaryGuideStep.PackRouts:
                    return BestiaryDevScenario.Elite;
                default:
                    return BestiaryDevScenario.None;
            }
        }

        /// <summary>这一次取数算不算在零号区以外的群系见到了百兽志（引导按群系 id 去重，累计成 OtherBiomesSeen）。</summary>
        internal static bool OtherBiomeSpawned(BestiaryGuideSnapshot s)
        {
            return s.RaidOpen && s.Spawned > 0 && !string.IsNullOrEmpty(s.BiomeId) && s.BiomeId != GroundZeroBiome;
        }

        /// <param name="arenaLevel">引导开着时最近一次见到的零号区竞技场关卡（LevelManager 实例号），没见过为 0。</param>
        internal static BestiaryGuideVerdict Judge(BestiaryGuideStep step, BestiaryGuideSnapshot s, int arenaLevel)
        {
            switch (step)
            {
                case BestiaryGuideStep.FirstSpawn: return FirstSpawn(s);
                case BestiaryGuideStep.FamiliesMet: return FamiliesMet(s);
                case BestiaryGuideStep.LooksRight:
                    if (!s.RaidOpen) return NeedRaid();
                    if (s.Alive + s.HabitatAlive == 0) return V(BestiaryGuideState.Waiting, "场上现在没有活着的家族怪，等刷出来", "No family enemy alive right now; wait for one to spawn");
                    return V(BestiaryGuideState.Manual, "走近看完，按 = 键记通过、- 键记不通过", "Have a close look, then press = to pass, - to fail");
                case BestiaryGuideStep.KillOne: return KillOne(s);
                case BestiaryGuideStep.EnglishNames: return EnglishNames(s);
                case BestiaryGuideStep.PerfCap: return PerfCap(s);
                case BestiaryGuideStep.Recall: return Recall(s);
                case BestiaryGuideStep.LootBudget: return LootBudget(s);
                case BestiaryGuideStep.ArenaSkips: return ArenaSkips(s);
                case BestiaryGuideStep.ResumesAfterArena: return ResumesAfterArena(s, arenaLevel);
                case BestiaryGuideStep.OfficialKept:
                    if (!s.RaidOpen) return NeedRaid();
                    return V(BestiaryGuideState.Manual,
                        "已记到官方角色 " + s.Officials + " 个；核对四类角色与商店后按 = / -",
                        s.Officials + " official characters recorded; check all four types and the shop, then press = / -");
                case BestiaryGuideStep.OfficialTradeAndQuest:
                    return V(BestiaryGuideState.Manual, "回基地核实成交和任务进度后按 = / -",
                        "Return to base, verify the trade and quest progress, then press = / -");
                case BestiaryGuideStep.NightFamily: return NightFamily(s);
                case BestiaryGuideStep.WeatherFamily: return WeatherFamily(s);
                case BestiaryGuideStep.RareRunsAway: return RareRunsAway(s);
                case BestiaryGuideStep.EliteLeadsPack: return EliteLeadsPack(s);
                case BestiaryGuideStep.PackRouts: return PackRouts(s);
                case BestiaryGuideStep.Scavenging: return Scavenging(s);
                case BestiaryGuideStep.Hunting: return Hunting(s);
                case BestiaryGuideStep.CallsForHelp: return CallsForHelp(s);
                case BestiaryGuideStep.FamilyAbilities: return FamilyAbilities(s);
                case BestiaryGuideStep.OtherBiomes: return OtherBiomes(s);
                case BestiaryGuideStep.MapPins:
                    if (!s.RaidOpen) return NeedRaid();
                    return V(BestiaryGuideState.Manual,
                        "按 M 看精英领队与稀有家族的图钉：跟着走、倒下就摘、手下不挂；看完按 = / - 键",
                        "Press M and check the pins on elite leaders and rare families: they follow, vanish on death, and followers have none; then press = / -");
                case BestiaryGuideStep.Lairs:
                    if (!s.RaidOpen) return NeedRaid();
                    return V(BestiaryGuideState.Manual,
                        "看巢穴图钉、巢穴主的身体动作、受击闪抖、拴绳回巢与倒下散架；看完按 = / - 键",
                        "Check the lair pin, the lair boss's body motion, hit flash and shake, leash and return, and the collapse on death; then press = / -");
                default:
                    return V(BestiaryGuideState.Fail, "未知步骤", "Unknown step");
            }
        }

        private static BestiaryGuideVerdict FirstSpawn(BestiaryGuideSnapshot s)
        {
            if (s.LevelId == 0 || !s.OnGroundZero)
                return V(BestiaryGuideState.Waiting, "去零号区：从基地正常出击", "Go to Ground Zero with a normal raid from the base");
            if (s.ModeActive)
                return V(BestiaryGuideState.Waiting, "这一趟有 BossRush 模式占着地图，百兽志本来就不刷；回基地正常出击",
                    "A BossRush mode holds this map, so the Bestiary stays out; go back and start a normal raid");
            if (s.RaidOpen && s.LootBudget != GuideLootBudget)
                return V(BestiaryGuideState.Waiting, "这一趟是开引导之前进的图，回基地重新出击", "This map was loaded before the guide started; go back and raid again");
            if (s.RaidOpen && s.Spawned > 0)
            {
                if (s.LastSpawnDistance < 0f)
                    return V(BestiaryGuideState.Waiting, "刷出来了，但读不到出生距离，等下一只", "One spawned but its distance was not read; wait for the next one");
                float far = s.RingMax + s.DenRadius;
                string d = s.LastSpawnDistance.ToString("0"), band = BestiaryRules.OfficialMinSpawnDistance.ToString("0") + "–" + far.ToString("0");
                if (s.LastSpawnDistance < BestiaryRules.OfficialMinSpawnDistance - SpawnDriftSlack || s.LastSpawnDistance > far + SpawnDriftSlack)
                    return V(BestiaryGuideState.Fail, "最近一只出生时离你 " + d + " m，不在 " + band + " m 里",
                        "The latest one spawned " + d + " m away, outside " + band + " m");
                return V(BestiaryGuideState.Pass, "刷出了 " + s.Spawned + " 只，最近一只出生时离你 " + d + " m（" + band + " m）",
                    s.Spawned + " spawned; the latest one " + d + " m away (" + band + " m)");
            }
            if (s.RaidOpen && s.Dens == 0)
                return V(BestiaryGuideState.Fail, "这一趟一处兽窝都没安上", "Not a single beast den was placed this raid");
            if (s.RaidOpen) return Blocked(s);
            if (s.InNormalRaid && s.SecondsInLevel >= SettleSeconds)
                return V(BestiaryGuideState.Fail, "正常出击零号区 10 秒了还没建立百兽志", "Ten seconds into a normal Ground Zero raid and the Bestiary never opened");
            return V(BestiaryGuideState.Waiting, "等关卡初始化完", "Waiting for the level to finish loading");
        }

        private static BestiaryGuideVerdict FamiliesMet(BestiaryGuideSnapshot s)
        {
            if (!s.RaidOpen) return NeedRaid();
            if (s.NotHostile > 0)
                return V(BestiaryGuideState.Fail, "有 " + s.NotHostile + " 只家族怪不与玩家敌对", s.NotHostile + " family enemies are not hostile to the player");
            if (s.FamiliesTotal > 0 && s.FamiliesSeen >= s.FamiliesTotal)
                return V(BestiaryGuideState.Pass, s.FamiliesTotal + " 个家族都刷出来了（共 " + s.Spawned + " 只），都与玩家敌对",
                    "All " + s.FamiliesTotal + " families spawned (" + s.Spawned + " in total), all hostile");
            return V(BestiaryGuideState.Waiting, "已刷出 " + s.FamiliesSeen + "/" + s.FamiliesTotal + " 个家族，四处走走",
                s.FamiliesSeen + "/" + s.FamiliesTotal + " families so far; walk around");
        }

        private static BestiaryGuideVerdict KillOne(BestiaryGuideSnapshot s)
        {
            if (!s.RaidOpen) return NeedRaid();
            if (s.LootDown > 0)
                return V(BestiaryGuideState.Pass, "打倒了 " + s.LootDown + " 只掉箱的家族怪：倒下处应有尸体箱（没有就按 - 键）",
                    s.LootDown + " box-dropping family enemies down: each should leave a loot box (none: press -)");
            if (s.NoLootDown > 0)
                return V(BestiaryGuideState.Waiting, "打倒时尸体箱名额已经用完；想看掉箱请重新出击",
                    "The loot box budget was exhausted when they died; start a new raid to check a box");
            return V(BestiaryGuideState.Waiting, "打倒任意一只家族怪", "Take down any family enemy");
        }

        private static BestiaryGuideVerdict EnglishNames(BestiaryGuideSnapshot s)
        {
            if (s.NamesTotal == 0) return V(BestiaryGuideState.Fail, "数据表里没有零号区家族", "No Ground Zero families in the data table");
            if (s.Chinese) return V(BestiaryGuideState.Waiting, "到设置里把语言切成英文", "Switch the game language to English in Settings");
            if (s.NamesMatch >= s.NamesTotal)
                return V(BestiaryGuideState.Pass, "英文下 " + s.NamesTotal + " 个家族名都查得到", "All " + s.NamesTotal + " family names resolve in English");
            return V(BestiaryGuideState.Fail, "英文下有 " + (s.NamesTotal - s.NamesMatch) + " 个家族名查表对不上",
                (s.NamesTotal - s.NamesMatch) + " family names do not resolve in English");
        }

        private static BestiaryGuideVerdict PerfCap(BestiaryGuideSnapshot s)
        {
            if (!s.RaidOpen) return NeedRaid();
            string awake = s.OfficialActive + "+" + s.Active + "/" + s.OfficialCeiling;
            if (s.OverTicks > 0)
                return V(BestiaryGuideState.Fail, "有 " + s.OverTicks + " 秒醒着的官方加百兽志超过了原版本趟最挤处的数、又收不回（都在交手）",
                    "For " + s.OverTicks + " s awake official plus Bestiary went over vanilla's most crowded spot and nothing could be recalled (all fighting)");
            if (s.Active > 0 && s.OfficialActive + s.Active > s.OfficialCeiling)
                return V(BestiaryGuideState.Fail, "现在超过上限：醒着 " + awake, "Over the cap right now: awake " + awake);
            if (s.AliveCap > 0 && s.Alive > s.AliveCap)
                return V(BestiaryGuideState.Fail, "百兽志存活 " + s.Alive + " 只，超过上限 " + s.AliveCap, s.Alive + " Bestiary enemies alive, over the cap of " + s.AliveCap);
            if (s.Spawned < PerfWatchSpawns || s.SecondsInLevel < PerfWatchSeconds)
                return V(BestiaryGuideState.Waiting, "多逛一会儿：进图满 60 秒、刷出 3 只再判（已刷出 " + s.Spawned + " 只）；醒着 " + awake,
                    "Keep exploring: judged after 60 s in the map and 3 spawns (" + s.Spawned + " so far); awake " + awake);
            return V(BestiaryGuideState.Pass, "没超过上限：醒着 " + awake + "（官方 + 百兽志 / 原版本趟最挤处）",
                "Within the cap: awake " + awake + " (official + Bestiary / vanilla's most crowded spot this raid)");
        }

        private static BestiaryGuideVerdict Recall(BestiaryGuideSnapshot s)
        {
            if (!s.RaidOpen) return NeedRaid();
            if (s.DistanceRecallConfirmed)
                return V(BestiaryGuideState.Pass, "本步登记的未交战目标已因距离被收回", "A tracked unengaged enemy was recalled for distance");
            string far = s.RecallDistance.ToString("0");
            return V(BestiaryGuideState.Waiting, "别打家族怪，跑到离它们 " + far + " m 外，等 10 秒（交过手的不收回）",
                "Leave the family enemies alone, run " + far + " m away and wait 10 s (fought ones stay)");
        }

        private static BestiaryGuideVerdict LootBudget(BestiaryGuideSnapshot s)
        {
            if (!s.RaidOpen) return NeedRaid();
            if (s.LootBudget != GuideLootBudget)
                return V(BestiaryGuideState.Waiting, "这一趟是开引导之前进的图，回基地重新出击", "This map was loaded before the guide started; go back and raid again");
            string used = s.LootUsed + "/" + s.LootBudget;
            if (s.LootUsed > s.LootBudget)
                return V(BestiaryGuideState.Fail, "掉落预算用了 " + used + "，超过了", "Loot budget at " + used + ", over the limit");
            if (s.NoLootDown > 0)
                return V(BestiaryGuideState.Pass, "打倒了 " + s.NoLootDown + " 只不掉箱的：倒下处应没有尸体箱（有就按 - 键）",
                    s.NoLootDown + " no-box family enemies down: none should leave a loot box (one does: press -)");
            return V(BestiaryGuideState.Waiting, "按倒下顺序，前 2 只掉箱；继续打（预算 " + used + "）",
                "The first 2 to die drop a box; keep fighting (budget " + used + ")");
        }

        private static BestiaryGuideVerdict ArenaSkips(BestiaryGuideSnapshot s)
        {
            if (!s.ModeActive || !s.OnGroundZero)
                return V(BestiaryGuideState.Waiting, "回基地，用 BossRush 地图选择进零号区竞技场", "Go back and enter the Ground Zero arena through the BossRush map selection");
            if (s.RaidOpen && s.Spawned > 0)
                return V(BestiaryGuideState.Fail, "竞技场里刷出了 " + s.Spawned + " 只家族怪", s.Spawned + " family enemies spawned inside the arena");
            if (s.SecondsInLevel >= SettleSeconds)
                return V(BestiaryGuideState.Pass, s.RaidOpen ? "竞技场里一只都没刷，已停刷" : "竞技场里没有建立百兽志",
                    s.RaidOpen ? "Nothing spawned inside the arena; spawning stopped" : "The Bestiary never opened inside the arena");
            return V(BestiaryGuideState.Waiting, "开打后等几秒", "Wait a few seconds after the fight starts");
        }

        private static BestiaryGuideVerdict ResumesAfterArena(BestiaryGuideSnapshot s, int arenaLevel)
        {
            if (arenaLevel == 0)
                return V(BestiaryGuideState.Waiting, "先做上一项：用 BossRush 地图选择进一次零号区竞技场", "Do the previous step first: enter the Ground Zero arena once");
            if (s.LevelId == 0 || s.LevelId == arenaLevel || !s.OnGroundZero || s.ModeActive)
                return V(BestiaryGuideState.Waiting, "打完回基地，再正常出击零号区", "Finish, go back, then start a normal Ground Zero raid");
            if (s.RaidOpen && s.Frozen)
                return V(BestiaryGuideState.Fail, "回到正常出击，百兽志却停刷了", "Back in a normal raid, yet the Bestiary stopped spawning");
            if (s.RaidOpen && s.Spawned > 0)
                return V(BestiaryGuideState.Pass, "又开始刷了（刷出 " + s.Spawned + " 只）", "Spawning again (" + s.Spawned + " so far)");
            if (s.RaidOpen) return Blocked(s);
            if (s.InNormalRaid && s.SecondsInLevel >= SettleSeconds)
                return V(BestiaryGuideState.Fail, "回到正常出击后没有建立百兽志", "Back in a normal raid the Bestiary never opened");
            return V(BestiaryGuideState.Waiting, "等关卡初始化完", "Waiting for the level to finish loading");
        }

        // ---- 07a–07h：零号区的槽位与习性 ----

        private static BestiaryGuideVerdict NightFamily(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.NightFamily, s, out wait)) return wait;
            if (s.NightSpawned > 0)
                return V(BestiaryGuideState.Pass, "夜里刷出了 " + s.NightSpawned + " 只夜行家族怪", s.NightSpawned + " night-family enemies spawned at night");
            if (!s.AtNight)
                return V(BestiaryGuideState.Waiting, "百兽志这一秒按白天挑家族，夜行家族不出", "The Bestiary is picking as if it were day right now, so the night family stays out");
            return NotYet("还没刷出夜行家族（别的已刷出 " + s.Spawned + " 只），四处走走", "No night family yet (" + s.Spawned + " others so far); walk around", s);
        }

        private static BestiaryGuideVerdict WeatherFamily(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.WeatherFamily, s, out wait)) return wait;
            if (s.WeatherSpawned > 0)
                return V(BestiaryGuideState.Pass, "刷出了 " + s.WeatherSpawned + " 只天气家族怪", s.WeatherSpawned + " weather-family enemies spawned");
            if (s.Indoor)
                return V(BestiaryGuideState.Waiting, "你在室内：天气家族只在户外出，到外面去", "You are indoors: the weather family only appears outdoors, so head outside");
            if (s.Weather != BestiaryWeather.Wet && s.Weather != BestiaryWeather.Storm)
                return V(BestiaryGuideState.Waiting, "百兽志这一秒按晴天挑家族，天气家族不出", "The Bestiary is picking as if the sky were clear right now, so the weather family stays out");
            return NotYet("还没刷出天气家族，在户外走走", "No weather family yet; walk around outdoors", s);
        }

        private static BestiaryGuideVerdict RareRunsAway(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.RareRunsAway, s, out wait)) return wait;
            if (s.RareFlees > 0)
                return V(BestiaryGuideState.Pass, "稀有家族见人就跑了 " + s.RareFlees + " 次", "The rare family ran from you " + s.RareFlees + " times");
            if (s.RareSpawned > 0)
                return V(BestiaryGuideState.Waiting, "稀有家族刷出来了：朝它走近，它应该转身跑开", "The rare family is out: walk toward it, it should turn and run");
            if (!s.RareHere)
                return V(BestiaryGuideState.Waiting, "这一趟稀有家族不在这张图（这一项本该让它必在）；一直这样就按 - 键",
                    "The rare family is not on this map this raid (this step should force it in); if it stays this way press -");
            return NotYet("还没刷出稀有家族，四处走走", "No rare family yet; walk around", s);
        }

        private static BestiaryGuideVerdict EliteLeadsPack(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.EliteLeadsPack, s, out wait)) return wait;
            if (s.EliteSpawned > 0 && s.FollowersSpawned > 0 && s.PackFollowing > 0)
                return V(BestiaryGuideState.Pass, "精英领队刷出 " + s.EliteSpawned + " 只、带来手下 " + s.FollowersSpawned + " 只，现在 " + s.PackFollowing + " 只正跟着领队走",
                    s.EliteSpawned + " elite leaders with " + s.FollowersSpawned + " followers; " + s.PackFollowing + " following their leader right now");
            if (s.EliteSpawned == 0) return NotYet("还没刷出精英领队，四处走走", "No elite leader yet; walk around", s);
            if (s.FollowersSpawned == 0)
                return V(BestiaryGuideState.Waiting, "领队刷出来了，手下还没跟上", "The leader is out; the followers have not arrived yet");
            return V(BestiaryGuideState.Waiting, "手下刷出来了 " + s.FollowersSpawned + " 只，现在没有跟着活着的领队走的；领队已经倒下就等下一队",
                s.FollowersSpawned + " followers spawned, none following a living leader right now; if the leader is down, wait for the next pack");
        }

        private static BestiaryGuideVerdict PackRouts(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.PackRouts, s, out wait)) return wait;
            if (s.Routs > 0)
                return V(BestiaryGuideState.Pass, "领队倒下后手下溃散了 " + s.Routs + " 次", "Followers broke and scattered " + s.Routs + " times after their leader fell");
            if (s.EliteSpawned == 0) return NotYet("还没刷出精英领队，四处走走", "No elite leader yet; walk around", s);
            if (s.FollowersSpawned == 0)
                return V(BestiaryGuideState.Waiting, "领队刷出来了，手下还没跟上：等手下到了再打领队", "The leader is out but the followers have not arrived; wait for them before hitting the leader");
            return V(BestiaryGuideState.Waiting, "先打倒领队，手下留着别打", "Take down the leader first and leave the followers alone");
        }

        private static BestiaryGuideVerdict Scavenging(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.Scavenging, s, out wait)) return wait;
            if (s.Scavenges > 0)
                return V(BestiaryGuideState.Pass, "家族怪去新尸体那里翻了 " + s.Scavenges + " 次", "Family enemies went to pick over a fresh body " + s.Scavenges + " times");
            return V(BestiaryGuideState.Waiting, "打倒一只敌人，在尸体旁边等一会儿：拾荒的家族怪会凑过来",
                "Take down an enemy and wait near the body: the scavenging family should come over");
        }

        private static BestiaryGuideVerdict Hunting(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.Hunting, s, out wait)) return wait;
            if (s.Hunts > 0)
                return V(BestiaryGuideState.Pass, "捕猎的家族怪对猎物下手了 " + s.Hunts + " 次", "Hunting family enemies went after their prey " + s.Hunts + " times");
            return V(BestiaryGuideState.Waiting, "四处走走，等捕猎的家族怪和它的猎物同时在附近（已刷出 " + s.Spawned + " 只）",
                "Walk around until a hunter and its prey are near each other (" + s.Spawned + " spawned so far)");
        }

        private static BestiaryGuideVerdict CallsForHelp(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.CallsForHelp, s, out wait)) return wait;
            if (s.Calls > 0)
                return V(BestiaryGuideState.Pass, "挨打的家族怪喊了 " + s.Calls + " 次同伴", "Family enemies under fire called for help " + s.Calls + " times");
            if (s.NightSpawned == 0) return NotYet("还没刷出会呼救的夜行家族，四处走走", "No night family (the one that calls for help) yet; walk around", s);
            return V(BestiaryGuideState.Waiting, "打它一下（别一下打死），看附近的同伴会不会围过来", "Hit it once without killing it and see whether nearby allies close in");
        }

        /// <summary>07i：零号区里至少见到这么多种不同类别的专属招式才算通过（白天的三个普通家族各一种：成群狂暴、扑咬、命中减速）。</summary>
        internal const int GuideAbilityKinds = 3;

        private static BestiaryGuideVerdict FamilyAbilities(BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict wait;
            if (NotReady(BestiaryGuideStep.FamilyAbilities, s, out wait)) return wait;
            if (s.AbilityKinds >= GuideAbilityKinds)
                return V(BestiaryGuideState.Pass, "家族怪用出了 " + s.AbilityKinds + " 种招式，一共 " + s.AbilityUses + " 次",
                    "Family enemies used " + s.AbilityKinds + " kinds of moves, " + s.AbilityUses + " times in all");
            if (s.Spawned == 0) return NotYet("还没刷出家族怪，四处走走", "Nothing has spawned yet; walk around", s);
            return V(BestiaryGuideState.Waiting, "见过 " + s.AbilityKinds + " 种招式，还差 " + (GuideAbilityKinds - s.AbilityKinds) + " 种：和草狼崽、弹弓顽童、扎堆的拾荒雏鸭交手",
                s.AbilityKinds + " kinds of moves seen, " + (GuideAbilityKinds - s.AbilityKinds) + " to go: fight Grass Wolf Pups, Slingshot Brats and a bunch of Scavenger Ducklings");
        }

        // ---- 08：零号区以外的官方图 ----

        private static BestiaryGuideVerdict OtherBiomes(BestiaryGuideSnapshot s)
        {
            if (s.OtherBiomesSeen > 0)
                return V(BestiaryGuideState.Manual, "在 " + s.OtherBiomesSeen + " 张零号区以外的官方图见到了家族怪：走近看血条名字和模样，按 = 键记通过、- 键记不通过",
                    "Family enemies seen on " + s.OtherBiomesSeen + " official maps besides Ground Zero: check their health bar names and looks up close, then press = to pass, - to fail");
            if (s.RaidOpen && !s.OnGroundZero) return NotYet("这张图还没刷出家族怪，四处走走", "Nothing has spawned on this map yet; walk around", s);
            return V(BestiaryGuideState.Waiting, "回基地，正常出击零号区以外的官方图（仓库区、农场镇、J-Lab、37 号实验区、风暴区任选一张）",
                "Go back and start a normal raid on an official map other than Ground Zero (Warehouse, Farm Town, J-Lab, Test Area 37 or Storm Zone)");
        }

        /// <summary>
        /// 07a–07h 的共同前提：在零号区、百兽志在刷、这一趟是开引导之后进的（槽位与习性次数按趟记），百兽志已按这一项的场景挑家族。
        /// 返回真表示还不能判，wait 是给 owner 的提示。
        /// </summary>
        private static bool NotReady(BestiaryGuideStep step, BestiaryGuideSnapshot s, out BestiaryGuideVerdict wait)
        {
            if (!s.RaidOpen || !s.OnGroundZero) wait = NeedRaid();
            else if (s.LootBudget != GuideLootBudget)
                wait = V(BestiaryGuideState.Waiting, "这一趟是开引导之前进的图，回基地重新出击", "This map was loaded before the guide started; go back and raid again");
            else if (s.Scenario != ScenarioFor(step))
                wait = V(BestiaryGuideState.Waiting, "百兽志还没按这一项的场景挑家族，等一秒", "The Bestiary has not switched to this step's scene yet; give it a second");
            else
            {
                wait = default(BestiaryGuideVerdict);
                return false;
            }
            return true;
        }

        /// <summary>要看的那一种还没刷出来：先说在等什么，再接上这一秒为什么没刷。</summary>
        private static BestiaryGuideVerdict NotYet(string cn, string en, BestiaryGuideSnapshot s)
        {
            BestiaryGuideVerdict why = Blocked(s);
            return V(BestiaryGuideState.Waiting, cn + "；这一秒：" + why.ReasonCn, en + "; this second: " + why.ReasonEn);
        }

        /// <summary>百兽志已建立、还没刷出来：告诉 owner 这一秒卡在哪条门槛上。</summary>
        internal static BestiaryGuideVerdict Blocked(BestiaryGuideSnapshot s)
        {
            switch (s.Block)
            {
                case BestiarySpawnBlock.Frozen:
                    return V(BestiaryGuideState.Waiting, "有模式占着地图，不刷", "A mode holds the map; not spawning");
                case BestiarySpawnBlock.InFlight:
                    return V(BestiaryGuideState.Waiting, "正在造一只", "One is being created");
                case BestiarySpawnBlock.Warmup:
                    return V(BestiaryGuideState.Waiting, "进图先等一会儿，让官方开局那一波先出完", "Waiting a little after loading so the official opening wave goes first");
                case BestiarySpawnBlock.Interval:
                    return V(BestiaryGuideState.Waiting, "两只之间要隔几秒", "A few seconds between spawns");
                case BestiarySpawnBlock.AliveCap:
                    return V(BestiaryGuideState.Waiting, "百兽志同时存活已到上限 " + s.Alive + "/" + s.AliveCap, "Bestiary alive cap reached: " + s.Alive + "/" + s.AliveCap);
                case BestiarySpawnBlock.OfficialActive:
                    return V(BestiaryGuideState.Waiting,
                        "醒着的官方 " + s.OfficialActive + " + 百兽志 " + s.Active + " 已到原版本趟最挤处的 " + s.OfficialCeiling + "：这里原版敌人本来就多，换个地方",
                        "Awake official " + s.OfficialActive + " + Bestiary " + s.Active + " reached vanilla's most crowded spot of " + s.OfficialCeiling + ": this area is already busy, move on");
                case BestiarySpawnBlock.Crowded:
                    return V(BestiaryGuideState.Waiting, "你附近敌人太多，先不刷", "Too many enemies near you; holding off");
                case BestiarySpawnBlock.NoFamily:
                    return V(BestiaryGuideState.Waiting, "这个时段没有能出的家族", "No family can appear at this time of day");
                case BestiarySpawnBlock.NoPoint:
                {
                    string den = s.NearestDen < 0f ? "这一趟的兽窝都打完了" : "最近一处兽窝离你 " + s.NearestDen.ToString("0") + " m";
                    string denEn = s.NearestDen < 0f ? "every beast den this raid is cleared" : "the nearest beast den is " + s.NearestDen.ToString("0") + " m away";
                    return V(BestiaryGuideState.Waiting, "附近 " + s.RingMax.ToString("0") + " m 里没有该出来的兽窝（按 M 看兽窝图钉；站在台面、楼梯上时也出不来）：" + den,
                        "No beast den due within " + s.RingMax.ToString("0") + " m (press M for the den pins; nothing comes out while you stand on a counter or stairs): " + denEn);
                }
                default:
                    return V(BestiaryGuideState.Waiting, "等下一秒刷", "Waiting for the next spawn tick");
            }
        }

        /// <summary>
        /// 这一次取数的判定接上前几次：同一个自动结论（Pass / Fail）连续 LatchPolls 次才返回真；等待与要人看的判定清零。
        /// pending / polls 由调用方按步骤保存，换步骤时清零。
        /// </summary>
        internal static bool Settle(ref BestiaryGuideState pending, ref int polls, BestiaryGuideState state)
        {
            if (state != BestiaryGuideState.Pass && state != BestiaryGuideState.Fail)
            {
                pending = BestiaryGuideState.Waiting;
                polls = 0;
                return false;
            }
            if (state == pending) polls++;
            else
            {
                pending = state;
                polls = 1;
            }
            return polls >= LatchPolls;
        }

        /// <summary>自动结论落到记录上：手动记过的不动；失败总能记上；通过只记在还没记的项上（不盖掉失败）。</summary>
        internal static BestiaryGuideMark AutoMark(BestiaryGuideMark current, bool byHand, BestiaryGuideState settled)
        {
            if (byHand) return current;
            if (settled == BestiaryGuideState.Fail) return BestiaryGuideMark.Fail;
            if (settled == BestiaryGuideState.Pass && current == BestiaryGuideMark.Untested) return BestiaryGuideMark.Pass;
            return current;
        }

        private static BestiaryGuideVerdict NeedRaid()
        {
            return V(BestiaryGuideState.Waiting, "回到百兽志在刷的零号区（引导开着时从基地正常出击）", "Be in a Ground Zero raid with the Bestiary running (a normal raid while the guide is on)");
        }

        private static BestiaryGuideVerdict V(BestiaryGuideState state, string cn, string en)
        {
            return new BestiaryGuideVerdict { State = state, ReasonCn = cn, ReasonEn = en };
        }

        #endregion
    }
}
#endif
