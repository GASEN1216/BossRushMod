// ============================================================================
// StormSurgeState.cs - 岚潮世界阶段的唯一读点（开图快照 + Dev 内存覆盖）
// ============================================================================
// 计划 6.1「生效」：击杀那一趟只有演出，下一趟起生效。所以玩法一律读「这张图打开时」的世界阶段：
//   每个关卡（LevelManager 实例）第一次被问到时，读一次存档里的世界阶段记成快照，之后这一趟都按快照算；
//   翻转判据在写存档之前先 Observe()，保证击杀那一趟的快照仍是翻转前。回基地是新关卡，重新读，下一趟起就是岚潮后。
// 读 BestiaryLedger.WorldStage 的只有本文件（守卫 StormSurgeGuard 钉）：
//   AfterFlip   玩法读点（掉落、巢穴、岚染、同时在场 / 掉落预算、官方敌人加强），按快照，Dev 覆盖优先。
//   FlippedNow  只给翻转判据看「存档里是不是已经是 1」（不吃快照、不吃 Dev 覆盖）；日报头条与 NPC 见闻（BestiaryNews）
//               说的是存档里已经发生的事，也读它。
// 拆分版：百兽志包没生效时两处都读作「没有岚潮」（竞技场、亡魂、险境档位、各 Mod 图、NPC 见闻读到的都是翻转前），
//   存档里的世界阶段原样留着，装回包接着算。
// Dev 覆盖（F3 全自动验收 bestiary_phase:<0|1>，计划 13.9）：只在内存，不写存档，立即生效；验收结束由 F3 还原成 -1。
// ============================================================================

namespace BossRush
{
    internal static class StormSurgeState
    {
        private static LevelManager snapshotLevel;
        private static bool snapshotTaken;
        private static bool snapshotFlipped;

#if BOSSRUSH_DEV
        /// <summary>-1 不覆盖；0 当作翻转前；1 当作翻转后。只在内存。</summary>
        private static int devPhase = -1;

        internal static int DevPhase { get { return devPhase; } }

        /// <summary>F3：临时切世界阶段（只改内存里的读点，不写存档）；负数撤销覆盖。</summary>
        internal static void DevForcePhase(int phase)
        {
            devPhase = phase < 0 ? -1 : (phase >= 1 ? 1 : 0);
        }
#endif

        /// <summary>这一趟按岚潮后算没有（开图快照；Dev 覆盖优先）。</summary>
        internal static bool AfterFlip
        {
            get
            {
#if BOSSRUSH_DEV
                if (devPhase >= 0) return devPhase >= 1;
#endif
                Observe();
                return snapshotFlipped;
            }
        }

        /// <summary>存档里的世界阶段此刻是不是已经是 1（翻转判据；BestiaryNews 的见闻也读它，不跟开图快照）。</summary>
        internal static bool FlippedNow { get { return BossRushPacks.IsOn(BossRushPackIds.Bestiary) && BestiaryLedger.WorldStage >= 1; } }

        /// <summary>这个关卡还没记快照就记一次（O(1)；换关卡才重读）。</summary>
        internal static void Observe()
        {
            LevelManager level = LevelManager.Instance;
            if (snapshotTaken && ReferenceEquals(level, snapshotLevel)) return;
            snapshotLevel = level;
            snapshotTaken = true;
            snapshotFlipped = BossRushPacks.IsOn(BossRushPackIds.Bestiary) && BestiaryLedger.WorldStage >= 1;
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy 调（静态缓存单 owner）。</summary>
        internal static void ResetStaticCaches()
        {
            snapshotLevel = null;
            snapshotTaken = false;
            snapshotFlipped = false;
#if BOSSRUSH_DEV
            devPhase = -1;
#endif
        }

        internal static string Describe()
        {
            string text = "snapshot=" + (snapshotTaken ? (snapshotFlipped ? "1" : "0") : "none") + " saved=" + (FlippedNow ? "1" : "0");
#if BOSSRUSH_DEV
            text += " dev=" + devPhase;
#endif
            return text;
        }
    }
}
