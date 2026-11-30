#if BOSSRUSH_DEV
// ============================================================================
// BestiaryTestGuideJudges.cs - F3 百兽志验收引导的纯判据（只在 Dev 构建）
// ============================================================================
// 取数在 BestiaryTestGuide.Observe（只读百兽志出击状态与官方关卡），这里只吃一份观测快照、返回判定，
// 不引用 Unity 与游戏类型：执行回归 BestiaryRules 直接编这份文件跑（DebugAndTools/AGENTS.md「判据与取数分开」）。
// 2026-11-30 刷怪改成泰拉瑞亚式环带刷怪（Bestiary/BestiaryRules.cs 文件头），剧本跟着换成 11 项，对应 M_BESTIARY_01–06。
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
        internal int FamiliesTotal, FamiliesSeen;
        internal int Alive, AliveCap;    // 百兽志存活只数与本趟存活上限
        internal int Dead, Recalled, NotHostile;
        internal int LootDown, NoLootDown; // 倒下的：掉箱的、不掉箱的
        internal float LastSpawnDistance; // 最近一只出生时离玩家多远（米），还没刷过为 -1
        internal float RingMin, RingMax, RecallDistance;
        internal int LootBudget, LootUsed, NoLootSpawned;
        internal int OfficialAlive, OfficialActive, Active; // 官方存活、官方醒着的、百兽志醒着的
        internal int OfficialCeiling;    // 性能上限：原版本趟最挤处同时醒着的数
        internal int OverTicks;          // 醒着的官方 + 百兽志超过上限、又收不回的秒数
        internal int Officials, Points, SampledPoints, Unreachable;
        internal BestiarySpawnBlock Block; // 最近一秒为什么没刷
        internal bool Chinese;
        internal int NamesTotal, NamesMatch; // 家族名按当前语言查表，对得上的个数
    }

    internal struct BestiaryGuideVerdict
    {
        internal BestiaryGuideState State;
        internal string ReasonCn, ReasonEn;
    }

    internal static class BestiaryGuideJudges
    {
        /// <summary>进图后等多久才把「还没出现」判成失败。</summary>
        internal const float SettleSeconds = 10f;

        /// <summary>自动的通过 / 失败要连续几次取数一致才记。</summary>
        internal const int LatchPolls = 2;

        /// <summary>引导开着时的掉落预算：前 2 只掉箱，第 3 只起不掉（04 项要看到不掉箱的）。</summary>
        internal const int GuideLootBudget = 2;

        /// <summary>出生距离的容差：选点时在刷怪环里，官方异步创建的一两秒里玩家还在走动。</summary>
        internal const float SpawnDriftSlack = 8f;

        /// <summary>01a：进图这么久还没刷出第一只就判不通过（owner 2026-11-30：「开局一直不刷不正常」）。</summary>
        internal const float FirstSpawnSeconds = 60f;

        /// <summary>02 项至少看这么久、刷出这么多只才判通过。</summary>
        internal const float PerfWatchSeconds = 60f;
        internal const int PerfWatchSpawns = 3;

        #region 纯判据

        /// <param name="arenaLevel">引导开着时最近一次见到的零号区竞技场关卡（LevelManager 实例号），没见过为 0。</param>
        internal static BestiaryGuideVerdict Judge(BestiaryGuideStep step, BestiaryGuideSnapshot s, int arenaLevel)
        {
            switch (step)
            {
                case BestiaryGuideStep.FirstSpawn: return FirstSpawn(s);
                case BestiaryGuideStep.FamiliesMet: return FamiliesMet(s);
                case BestiaryGuideStep.LooksRight:
                    if (!s.RaidOpen) return NeedRaid();
                    if (s.Alive == 0) return V(BestiaryGuideState.Waiting, "场上现在没有活着的家族怪，等刷出来", "No family enemy alive right now; wait for one to spawn");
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
                        "本趟记到官方角色 " + s.Officials + " 个；看完商人、蘑菇和原版拾荒者，回基地看任务进度，再按 = / - 键",
                        s.Officials + " official characters recorded this raid; check the merchant, mushrooms and scavengers and the quest progress at the base, then press = / -");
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
                string d = s.LastSpawnDistance.ToString("0"), ring = s.RingMin.ToString("0") + "–" + s.RingMax.ToString("0");
                if (s.LastSpawnDistance < s.RingMin - SpawnDriftSlack || s.LastSpawnDistance > s.RingMax + SpawnDriftSlack)
                    return V(BestiaryGuideState.Fail, "最近一只出生时离你 " + d + " m，不在刷怪环 " + ring + " m 里",
                        "The latest one spawned " + d + " m away, outside the " + ring + " m ring");
                return V(BestiaryGuideState.Pass, "刷出了 " + s.Spawned + " 只，最近一只出生时离你 " + d + " m（刷怪环 " + ring + " m）",
                    s.Spawned + " spawned; the latest one " + d + " m away (ring " + ring + " m)");
            }
            if (s.RaidOpen && s.SecondsInLevel >= FirstSpawnSeconds)
            {
                BestiaryGuideVerdict why = Blocked(s);
                return V(BestiaryGuideState.Fail, "进图 60 秒了还没刷出第一只，卡在：" + why.ReasonCn,
                    "Sixty seconds into the map and nothing has spawned; stuck on: " + why.ReasonEn);
            }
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
                return V(BestiaryGuideState.Waiting, "打倒的 " + s.NoLootDown + " 只是掉落预算用完后刷出的，本来就不掉箱；再打倒一只",
                    "The " + s.NoLootDown + " taken down spawned after the loot budget ran out and drop nothing; take down another");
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
            if (s.Recalled > 0)
                return V(BestiaryGuideState.Pass, "收回了 " + s.Recalled + " 只没交手的家族怪", s.Recalled + " unengaged family enemies recalled");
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
            if (s.NoLootSpawned > 0)
                return V(BestiaryGuideState.Waiting, "预算 " + used + " 用完了，已刷出 " + s.NoLootSpawned + " 只不掉箱的，打倒一只",
                    "Budget " + used + " used up, " + s.NoLootSpawned + " no-box ones spawned; take one down");
            return V(BestiaryGuideState.Waiting, "前 2 只掉箱、之后刷出的不掉箱：继续打（预算 " + used + "）",
                "The first 2 drop a box, later ones don't: keep fighting (budget " + used + ")");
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
                    return V(BestiaryGuideState.Waiting, "附近 " + s.RingMin.ToString("0") + "–" + s.RingMax.ToString("0") + " m 里找不到走得到的刷点（站在台面、楼梯上时也这样）：四处走走",
                        "No reachable spawn point " + s.RingMin.ToString("0") + "–" + s.RingMax.ToString("0") + " m around you (also when standing on a counter or stairs): walk around");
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
