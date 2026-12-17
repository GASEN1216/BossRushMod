// ============================================================================
// ZombieModeHordeRules.cs - 尸团与组合技的数值与纯规则（定稿 docs/design/zombie-mode/尸团与组合技设计_2026-12-08.md）
// ============================================================================
// 这里只有常量、纯函数和尸蛇外壳转伤去重的小账本（纯数据），不碰 Unity：哪一波出尸团、出哪一种、多大、打断要杀几只、尸山怎么分层、尸蛇断在哪、
// 剥皮按多少伤害掉一只、各招伤主角最大生命的几成。运行时（ZombieModeHordeRuntime 与各形态）只读这里，
// 离线夹具 tests/fixtures/ZombieModeHordeRules 直接编译本文件逐条核对。
// 难度按 owner 2026-12-08 拍板的「明显更难」：尸团是额外压力，被碾可以致死；击溃奖励同步加重。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    internal enum ZombieModeHordeKind
    {
        None,
        Wall,
        Snake,
        Ball,
        Mountain
    }

    internal enum ZombieModeHordePhase
    {
        None,
        Gathering,
        Active,
        Ended
    }

    internal enum ZombieModeHordeEndReason
    {
        None,
        /// <summary>成型前被打散（玩家打断）。</summary>
        Interrupted,
        /// <summary>被玩家击溃（核心、剥完、塌到底、蛇头、墙破光）。</summary>
        Defeated,
        /// <summary>尸球撞墙炸散（算玩家躲出来的，照击溃给奖）。</summary>
        Crashed,
        /// <summary>尸山拖太久自己雪崩（不给奖）。</summary>
        TimedOut,
        /// <summary>这一波结束，尸团化墨散去（不给奖、不吐丧尸）。</summary>
        WaveEnded,
        /// <summary>凑不够人、找不到地方、出图清理。</summary>
        Aborted
    }

    internal enum ZombieModeHordeCombo
    {
        HumanCannonball,
        ShoulderVault,
        IgnitionChain,
        Encircle
    }

    internal static class ZombieModeHordeTuning
    {
        // ---------------- 出场节奏（递进式）----------------
        /// <summary>第 3 波固定来一团尸球当初见（owner 2026-12-08：第 7 波才见到第一团太晚）；第 7 波起照旧。</summary>
        internal const int OpenerWave = 3;
        internal const ZombieModeHordeKind OpenerKind = ZombieModeHordeKind.Ball;
        internal const int FirstEventWave = 7;
        internal const int EveryWaveFromWave = 16;
        internal const int HighCorruptionEveryWaveFromWave = 11;
        internal const float HighCorruptionLevel = 75f;
        internal const float LargeCorruptionLevel = 50f;
        internal const float LargeScale = 1.25f;
        /// <summary>开波后多久来尸团（避开开波墨书，一次只演一件事）。</summary>
        internal const float EventDelayMinSeconds = 8f;
        internal const float EventDelayMaxSeconds = 14f;
        /// <summary>第 26 波起，第一团散了之后隔这么久再来一团。</summary>
        internal const int SecondEventFromWave = 26;
        internal const float SecondEventGapSeconds = 25f;
        /// <summary>摆不下时：先隔 3 秒换一种找，三次以后每隔这么久再找，直到这一波结束（Boss 召集同样）。</summary>
        internal const float PlaceRetrySeconds = 5f;
        /// <summary>第 3 波的初见尸球还没登场时压着本波结算；连找这么多次都摆不下就放行，不把这一波卡死。</summary>
        internal const int OpenerHoldAttempts = 4;
        /// <summary>本波目标已达成、初见尸球还在等开场延时：提前到这么久以后登场。</summary>
        internal const float OpenerHurrySeconds = 1.5f;
        internal const float BossSummonFirstRatio = 0.6f;
        internal const float BossSummonSecondRatio = 0.3f;

        // ---------------- 集结与打断 ----------------
        internal const float WarnSeconds = 1.5f;
        internal const float GatherSeconds = 3f;
        internal const float GatherDistanceMin = 11f;
        internal const float GatherDistanceMax = 14f;
        /// <summary>集结点周围多大一圈不能有树（只查核心；巨型的身子盖过树冠是允许的，零号区大片空地太少）。</summary>
        internal const float GatherTreeClearance = 2.5f;
        internal const float GatherPullRadius = 26f;
        internal const float GatherSpeed = 6.5f;
        internal const float GatherArriveRadius = 3.2f;
        internal const int MinimumMembers = 6;
        /// <summary>就近抽人占一半，另一半在集结点外围新刷（额外压力）。</summary>
        internal const float PulledFraction = 0.5f;

        // ---------------- 巨型化（owner 2026-12-08：整个露出来要占屏幕八成；一屏约 28×20 米地面、高度按 0.57 投影）----------------
        /// <summary>尸球满员时的半径（直径 13 米，约占屏高八成）；剥光时缩到 BallMinRadius。</summary>
        internal const float BallGiantRadius = 6.5f;
        internal const float BallMinRadius = 2.6f;
        /// <summary>尸堆里烘焙身体的数目（外层贴满、里层填缝）。</summary>
        internal const int BallMassOuter = 170;
        internal const int BallMassInner = 40;
        /// <summary>会动、会被剥落的那几十具复制品的缩放。</summary>
        internal const float GiantCorpseScale = 1.7f;
        /// <summary>尸球成型时往背离主角的方向挪多远（直径 13 米，留出起步的距离）。</summary>
        internal const float BallFormBackoff = 2.5f;
        /// <summary>撞墙判定的探测球半径上限（整颗球去探会擦到路边每一堵墙）。</summary>
        internal const float BallCrashProbeRadius = 2.8f;
        internal const float BallCoreRadius = 2f;
        /// <summary>尸山：底层到顶层三段圆台（底半径、顶半径、底高），山主坐在顶上。</summary>
        internal const float MountainBaseRadius = 9f;
        internal const float MountainLayerHeight = 3.3f;
        internal const float MountainLordScale = 2.6f;
        internal const int MountainMassPerLayer = 95;
        internal const float MountainFormBackoff = 5f;
        /// <summary>尸墙：举盾者放大、间距拉开，盾后一垛尸浪。</summary>
        internal const float WallBearerScale = 1.8f;
        internal const float WallHeapHeight = 4.6f;
        internal const float WallHeapDepth = 3.2f;
        internal const int WallHeapBodies = 16;
        /// <summary>尸蛇：每一节一圈尸体（半径、身体数），蛇头大一圈。</summary>
        internal const float SnakeBodyRadius = 1.35f;
        internal const int SnakeBodiesPerSegment = 11;
        internal const float SnakeHeadRadius = 1.8f;
        internal const int SnakeHeadBodies = 18;
        internal const float SnakeHeadScale = 2.3f;
        /// <summary>勒紧判定：圈上各节绕主角一周，最大的缺口不超过这么多度才算真被圈住。</summary>
        internal const float SqueezeMaxGapDegrees = 75f;
        /// <summary>碾压、雪崩、冲咬的穿甲（官方减伤 ×2/(护甲−穿甲+2)，6 级头甲也挡不住一半）。</summary>
        internal const float HeavyArmorPiercing = 3f;

        // ---------------- 尸球 ----------------
        internal const int BallMembers = 24;
        internal const float BallTopSpeed = 6.8f;
        internal const float BallAccelerateSeconds = 2.2f;
        internal const float BallTurnDegreesPerSecond = 42f;
        internal const float BallCrushFraction = 0.70f;
        internal const float BallCrushKnockMeters = 8f;
        internal const float BallCrushCooldownSeconds = 1.2f;
        /// <summary>碾过去以后收不住、直冲多久才开始掉头（球直径 13 米，不冲一段就又碾上来了）。</summary>
        internal const float BallCrushCarrySeconds = 1.4f;
        internal const float BallCrashSpeed = 5f;
        internal const float BallCrashHitStopSeconds = 0.4f;
        internal const float BallCoreCycleSeconds = 4f;
        internal const float BallCoreOpenSeconds = 1.2f;
        internal const float BallCoreDamageMultiplier = 2.5f;
        internal const float BallCoreHealthFraction = 0.25f;
        internal const float BallHealthPerMemberFraction = 0.8f;
        internal const float BallLifetimeSeconds = 40f;

        // ---------------- 尸山 ----------------
        internal const int MountainMembers = 30;
        internal const float MountainFlatRadius = 6f;
        internal const float MountainLayerHealthFraction = 0.7f;
        internal const float MountainThrowEverySeconds = 3f;
        internal const float MountainSpitEverySeconds = 8f;
        internal const float MountainLifetimeSeconds = 45f;
        internal const float AvalancheWarnSeconds = 1.2f;
        internal const float AvalancheAngleDegrees = 60f;
        internal const float AvalancheReach = 20f;
        internal const float AvalancheFraction = 0.50f;
        /// <summary>每塌一层，掉下来的三分之一变真丧尸冲出。</summary>
        internal const float CollapseSpillFraction = 1f / 3f;

        // ---------------- 尸蛇 ----------------
        internal const int SnakeSegments = 14;
        internal const float SnakeSpeed = 7f;
        internal const float SnakeSpacing = 2f;
        internal const float CoilStartDistance = 12f;
        internal const float CoilRadiusStart = 10f;
        internal const float CoilRadiusEnd = 4.6f;
        internal const float CoilShrinkSeconds = 4f;
        internal const float CoilHoldSeconds = 3f;
        internal const float SqueezeFractionPerSecond = 0.25f;
        internal const float SqueezeSlowPercent = 40f;
        internal const int SnakeMinimumSegments = 4;
        internal const float BiteWindupSeconds = 0.6f;
        internal const float BiteFraction = 0.40f;
        internal const float BiteReach = 3.6f;
        internal const float BiteCooldownSeconds = 3.5f;
        internal const float SnakeLifetimeSeconds = 45f;

        // ---------------- 尸墙 ----------------
        internal const int WallBearers = 8;
        internal const int WallFollowers = 12;
        internal const float WallSpacing = 2.1f;
        internal const float WallSpeed = 2.2f;
        internal const float WallTurnDegreesPerSecond = 35f;
        internal const float WallShieldHealthPerBearerFraction = 1.6f;
        internal const float WallExplosionMultiplier = 3f;
        internal const float WallBashFraction = 0.30f;
        internal const float WallBashKnockMeters = 4f;
        internal const float WallBashReach = 2.8f;
        internal const float WallBashCooldownSeconds = 1.6f;
        internal const float WallLifetimeSeconds = 50f;

        // ---------------- 组合技 ----------------
        internal const int CannonballUnlockWave = 2;
        internal const int VaultUnlockWave = 2;
        internal const int IgnitionUnlockWave = 3;
        internal const int EncircleUnlockWave = 4;
        internal const float BruteScale = 1.35f;
        internal const float BruteHealthMultiplier = 2.5f;
        internal const float BruteSpeedMultiplier = 0.8f;
        internal const float CannonballRangeMin = 6f;
        internal const float CannonballRangeMax = 16f;
        internal const float CannonballPickRadius = 3f;
        internal const float CannonballWindupSeconds = 0.6f;
        internal const float CannonballFlightSeconds = 1.0f;
        internal const float CannonballMarkLeadSeconds = 0.8f;
        internal const float CannonballRadius = 2.5f;
        internal const float CannonballFraction = 0.25f;
        internal const float CannonballCooldownSeconds = 7f;
        internal const float VaultRangeMin = 8f;
        internal const float VaultRangeMax = 14f;
        internal const float VaultBruteRadius = 6f;
        /// <summary>冲刺者离大块头多近就一跃踩上肩、这一跃多久。</summary>
        internal const float VaultHopDistance = 3f;
        internal const float VaultHopSeconds = 0.25f;
        internal const float VaultCrouchSeconds = 0.5f;
        internal const float VaultFlightSeconds = 0.7f;
        internal const float VaultFraction = 0.30f;
        internal const float VaultSlowPercent = 60f;
        internal const float VaultSlowSeconds = 1.5f;
        internal const float VaultHitRadius = 1.6f;
        internal const float VaultCooldownSeconds = 10f;
        internal const float IgniteRadius = 6f;
        internal const float IgniteSpitSeconds = 0.8f;
        internal const float IgniteChargeSeconds = 4f;
        internal const float IgniteSpeedMultiplier = 1.8f;
        internal const float IgniteBlastRadius = 4f;
        internal const float IgniteFraction = 0.45f;
        internal const float IgniteChainDelaySeconds = 0.3f;
        internal const float IgniteZombieDamageMultiplier = 2f;
        internal const float IgniteCooldownSeconds = 12f;
        internal const float EncircleRadius = 20f;
        internal const int EncircleMinimumZombies = 9;
        internal const float EncircleRingRadius = 14f;
        internal const float EncircleSeconds = 8f;
        internal const float EncircleFlankRadius = 7f;
        internal const float EncircleFlankSeconds = 3f;
        /// <summary>绕位最多拖到几秒：满 3 秒后七成到位就收网，到这里不管到没到都收。</summary>
        internal const float EncircleFlankMaxSeconds = 5f;
        /// <summary>绕位每步最多转多少度：沿着主角外圈绕过去，不从主角身边直穿。</summary>
        internal const float EncircleFlankStepDegrees = 50f;
        internal const float EncircleSpeedMultiplier = 1.2f;
        internal const float EncircleFalterSeconds = 1f;
        internal const float EncircleCooldownSeconds = 20f;
        /// <summary>组合技扫场：隔多久看一次场上谁能配合。</summary>
        internal const float ComboScanSeconds = 0.5f;

        // ---------------- 剥落与奖励 ----------------
        /// <summary>从尸团里摔出来的丧尸掉多少血。</summary>
        internal const float EjectedHealthLoss = 0.4f;
        internal const int InterruptSurge = 30;
        internal const int InterruptRequisitions = 1;
        internal const int DefeatSurge = 70;
        internal const int DefeatRequisitions = 2;
        /// <summary>击溃一团额外多给的选卡次数（owner 要击溃奖励同步加重）。</summary>
        internal const int DefeatExtraCardPicks = 1;
        /// <summary>Boss 召集：每波最多几团、两团至少隔多久。</summary>
        internal const int BossSummonsPerWave = 3;
        internal const float BossSummonGapSeconds = 20f;
    }

    internal static class ZombieModeHordeRules
    {
        internal static bool IsBossWave(int wave)
        {
            return wave > 0 && wave % 5 == 0;
        }

        /// <summary>第 3 波的初见尸团（固定尸球、不占登场顺序）。</summary>
        internal static bool IsOpenerWave(int wave)
        {
            return wave == ZombieModeHordeTuning.OpenerWave;
        }

        /// <summary>这一波有没有尸团事件：第 3 波初见；第 2 周期起每周期第 2、4 波；第 16 波起每个普通波；腐化 ≥ 75 时第 11 波起每个普通波。</summary>
        internal static bool IsEventWave(int wave, float corruption)
        {
            if (IsOpenerWave(wave)) return true;
            if (wave < ZombieModeHordeTuning.FirstEventWave || IsBossWave(wave)) return false;
            if (wave >= ZombieModeHordeTuning.EveryWaveFromWave) return true;
            if (corruption >= ZombieModeHordeTuning.HighCorruptionLevel && wave >= ZombieModeHordeTuning.HighCorruptionEveryWaveFromWave) return true;
            int stage = (wave - 1) % 5;
            return stage == 1 || stage == 3;
        }

        /// <summary>这一波能来几团（同一时刻始终最多一团）。</summary>
        internal static int EventsForWave(int wave, float corruption)
        {
            if (!IsEventWave(wave, corruption)) return 0;
            return wave >= ZombieModeHordeTuning.SecondEventFromWave ? 2 : 1;
        }

        /// <summary>第几团出哪种：前四团按尸墙、尸蛇、尸球、尸山的顺序登场，之后四选一、不和上一团重样。</summary>
        internal static ZombieModeHordeKind KindForEvent(int eventIndex, ZombieModeHordeKind last, int roll)
        {
            switch (eventIndex)
            {
                case 0: return ZombieModeHordeKind.Wall;
                case 1: return ZombieModeHordeKind.Snake;
                case 2: return ZombieModeHordeKind.Ball;
                case 3: return ZombieModeHordeKind.Mountain;
            }
            int pick = Math.Abs(roll) % 3;
            int n = 0;
            for (int k = (int)ZombieModeHordeKind.Wall; k <= (int)ZombieModeHordeKind.Mountain; k++)
            {
                if ((ZombieModeHordeKind)k == last) continue;
                if (n == pick) return (ZombieModeHordeKind)k;
                n++;
            }
            return ZombieModeHordeKind.Ball;
        }

        /// <summary>想要的形态在附近摆不下（尸山要 6 米平地、周围没树）时换哪种：另外三种里抽一种。</summary>
        internal static ZombieModeHordeKind FallbackKind(ZombieModeHordeKind failed, int roll)
        {
            return KindForEvent(4, failed, roll);
        }

        /// <summary>Boss 召集的招牌尸团。腐化者召尸球（里面混自爆者，炸散时连锁）。</summary>
        internal static ZombieModeHordeKind SignatureOf(ZombieModeBossKind boss)
        {
            switch (boss)
            {
                case ZombieModeBossKind.Titan: return ZombieModeHordeKind.Mountain;
                case ZombieModeBossKind.Hunter: return ZombieModeHordeKind.Snake;
                case ZombieModeBossKind.Shielder: return ZombieModeHordeKind.Wall;
                default: return ZombieModeHordeKind.Ball;
            }
        }

        /// <summary>组成这团的丧尸数（尸墙是举盾的前排，后排另算；尸蛇不含蛇头）。腐化 ≥ 50 时 +25%。</summary>
        internal static int MemberCount(ZombieModeHordeKind kind, float corruption)
        {
            int baseCount;
            switch (kind)
            {
                case ZombieModeHordeKind.Wall: baseCount = ZombieModeHordeTuning.WallBearers; break;
                case ZombieModeHordeKind.Snake: baseCount = ZombieModeHordeTuning.SnakeSegments; break;
                case ZombieModeHordeKind.Ball: baseCount = ZombieModeHordeTuning.BallMembers; break;
                case ZombieModeHordeKind.Mountain: baseCount = ZombieModeHordeTuning.MountainMembers; break;
                default: return 0;
            }
            if (corruption >= ZombieModeHordeTuning.LargeCorruptionLevel)
            {
                baseCount = (int)Math.Round(baseCount * ZombieModeHordeTuning.LargeScale, MidpointRounding.AwayFromZero);
            }
            return baseCount;
        }

        /// <summary>成型前要杀掉几只才算打散：规模的三分之一（向上取整，至少 2）。</summary>
        internal static int InterruptKillTarget(int members)
        {
            if (members <= 0) return 0;
            return Math.Max(2, (members + 2) / 3);
        }

        /// <summary>到点后实际到了几只才成型；不够就不成团，人放回去各自追。</summary>
        internal static bool EnoughToForm(int arrived)
        {
            return arrived >= ZombieModeHordeTuning.MinimumMembers;
        }

        /// <summary>尸山分层：山主 1 只单列，其余按 14:10:5 分底、中、顶，每层至少 1。</summary>
        internal static void SplitMountain(int total, out int bottom, out int middle, out int top)
        {
            int climbers = Math.Max(3, total - 1);
            bottom = Math.Max(1, (int)Math.Round(climbers * 14.0 / 29.0, MidpointRounding.AwayFromZero));
            middle = Math.Max(1, (int)Math.Round(climbers * 10.0 / 29.0, MidpointRounding.AwayFromZero));
            top = climbers - bottom - middle;
            if (top < 1)
            {
                top = 1;
                if (bottom > middle) bottom--; else middle--;
            }
        }

        /// <summary>一层塌下来有几只变真丧尸冲出来（至少 1 只）。</summary>
        internal static int CollapseSpill(int layerCount)
        {
            if (layerCount <= 0) return 0;
            return Math.Max(1, (int)Math.Round(layerCount * ZombieModeHordeTuning.CollapseSpillFraction, MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// 尸蛇第 deadIndex 节死了（0 是紧跟蛇头的第一节）：前半截（蛇头 + 之前的节）继续，后半截够 4 节就由最前面那只当头另成一条，
        /// 不够就散成真丧尸。返回后半截是否另成一条。
        /// </summary>
        internal static bool SplitSnake(int segments, int deadIndex, out int frontSegments, out int rearSegments)
        {
            if (deadIndex < 0 || deadIndex >= segments)
            {
                frontSegments = segments;
                rearSegments = 0;
                return false;
            }
            frontSegments = deadIndex;
            rearSegments = segments - deadIndex - 1;
            // 后半截最前面那只当新蛇头，剩下的才是节。
            return rearSegments - 1 >= ZombieModeHordeTuning.SnakeMinimumSegments;
        }

        /// <summary>前半截太短也散：蛇头后面不足 4 节就不再是蛇。</summary>
        internal static bool SnakeStillAlive(int segments)
        {
            return segments >= ZombieModeHordeTuning.SnakeMinimumSegments;
        }

        /// <summary>剥皮：累计吃到 damageTaken，按每只 perMember 算，现在应该已经掉了几只（不超过 members）。</summary>
        internal static int PeelsDue(float damageTaken, float perMember, int members)
        {
            if (perMember <= 0f || damageTaken <= 0f || members <= 0) return 0;
            int due = (int)Math.Floor(damageTaken / perMember + 1e-4);
            return Math.Min(members, due);
        }

        /// <summary>尸球的核心露不露：每个周期最后 BallCoreOpenSeconds 秒张开。</summary>
        internal static bool BallCoreOpen(float age)
        {
            if (age <= 0f) return false;
            float cycle = ZombieModeHordeTuning.BallCoreCycleSeconds;
            float t = age % cycle;
            return t >= cycle - ZombieModeHordeTuning.BallCoreOpenSeconds;
        }

        /// <summary>尸球的速度：成型后 2 秒内从 0 加到最高速；转弯时按转了多少掉速（急弯掉一半）。</summary>
        internal static float BallSpeed(float rollingSeconds, float turnDegreesThisSecond)
        {
            float accel = Math.Min(1f, Math.Max(0f, rollingSeconds / ZombieModeHordeTuning.BallAccelerateSeconds));
            float turnPenalty = 1f - 0.5f * Math.Min(1f, Math.Max(0f, turnDegreesThisSecond / ZombieModeHordeTuning.BallTurnDegreesPerSecond));
            return ZombieModeHordeTuning.BallTopSpeed * accel * turnPenalty;
        }

        /// <summary>尸球越剥越小、越小越快：剥光时最高速 ×1.35。</summary>
        internal static float BallSpeedScale(int remaining, int initial)
        {
            if (initial <= 0) return 1f;
            float shed = 1f - Math.Min(1f, Math.Max(0f, remaining / (float)initial));
            return 1f + 0.35f * shed;
        }

        /// <summary>尸球的半径：满员 6.5 米，按剩下的外皮比例线性缩到 2.6 米（剥光时）。</summary>
        internal static float BallRadius(int remaining, int initial)
        {
            if (initial <= 0) return ZombieModeHordeTuning.BallMinRadius;
            float left = Math.Min(1f, Math.Max(0f, remaining / (float)initial));
            return ZombieModeHordeTuning.BallMinRadius + (ZombieModeHordeTuning.BallGiantRadius - ZombieModeHordeTuning.BallMinRadius) * left;
        }

        /// <summary>尸蛇缠绕的当前半径：4 秒从 10 米收到 4.6 米（缓入缓出）。</summary>
        internal static float CoilRadius(float coilSeconds)
        {
            float t = Math.Min(1f, Math.Max(0f, coilSeconds / ZombieModeHordeTuning.CoilShrinkSeconds));
            float eased = t * t * (3f - 2f * t);
            return ZombieModeHordeTuning.CoilRadiusStart + (ZombieModeHordeTuning.CoilRadiusEnd - ZombieModeHordeTuning.CoilRadiusStart) * eased;
        }

        /// <summary>扇形判定：点在 origin 朝 forward 的 angleDegrees 扇形、reach 米内（只看水平面，forward 已归一）。</summary>
        internal static bool InFan(float dx, float dz, float forwardX, float forwardZ, float angleDegrees, float reach)
        {
            float dist2 = dx * dx + dz * dz;
            if (dist2 > reach * reach) return false;
            if (dist2 < 1e-4f) return true;
            float dist = (float)Math.Sqrt(dist2);
            float cos = (dx * forwardX + dz * forwardZ) / dist;
            return cos >= (float)Math.Cos(angleDegrees * 0.5 * Math.PI / 180.0);
        }

        /// <summary>
        /// 勒紧判定：各节绕主角的方位角（度，任意顺序），最大缺口不超过 maxGap 才算圈住。
        /// 少于 3 节不算；方位角数组会被排序。
        /// </summary>
        internal static bool Encloses(float[] angles, int count, float maxGap)
        {
            if (angles == null || count < 3) return false;
            Array.Sort(angles, 0, count);
            float worst = angles[0] + 360f - angles[count - 1];
            for (int i = 1; i < count; i++) worst = Math.Max(worst, angles[i] - angles[i - 1]);
            return worst <= maxGap;
        }

        /// <summary>普通丧尸每个周期（5 波）的生命成长：第 1 周期 ×1，之后每周期 +12%，最多 ×2.2。</summary>
        internal static float NormalHealthGrowth(int wave)
        {
            int cycle = Math.Max(0, (wave - 1) / 5);
            return Math.Min(2.2f, 1f + 0.12f * cycle);
        }

        /// <summary>主角最大生命的几成（护甲照常减，不在这里算）。</summary>
        internal static float PlayerDamage(float playerMaxHealth, float fraction)
        {
            if (playerMaxHealth <= 0f || fraction <= 0f) return 0f;
            return playerMaxHealth * fraction;
        }

        /// <summary>场上同时有几只大块头：第 2 波起 1 只，每周期 +1，最多 4 只。</summary>
        internal static int BruteQuota(int wave)
        {
            if (wave < ZombieModeHordeTuning.CannonballUnlockWave) return 0;
            int cycle = Math.Max(0, (wave - 1) / 5);
            return Math.Min(4, 1 + cycle);
        }

        /// <summary>某个组合技这一波解没解锁。</summary>
        internal static bool ComboUnlocked(ZombieModeHordeCombo combo, int wave)
        {
            switch (combo)
            {
                case ZombieModeHordeCombo.HumanCannonball: return wave >= ZombieModeHordeTuning.CannonballUnlockWave;
                case ZombieModeHordeCombo.ShoulderVault: return wave >= ZombieModeHordeTuning.VaultUnlockWave;
                case ZombieModeHordeCombo.IgnitionChain: return wave >= ZombieModeHordeTuning.IgnitionUnlockWave;
                case ZombieModeHordeCombo.Encircle: return wave >= ZombieModeHordeTuning.EncircleUnlockWave;
                default: return false;
            }
        }

        /// <summary>抛物线：从 a 到 b、顶点比两端高 apex 米，t∈[0,1] 时的高度偏移。</summary>
        internal static float ArcHeight(float t, float apex)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            return 4f * apex * t * (1f - t);
        }
    }

    /// <summary>
    /// 尸蛇外壳转伤去重（2026-12-09）：一节外壳把里面那只真丧尸整个包住，一下伤害常常两个都碰得到，外壳再转一次就算了两下。
    /// 子弹按颗去重（<see cref="ForwardBulletHit"/>）；近战一刀、Mod 武器的横扫这类不是子弹的，扫范围里每个受击体各砍一次，
    /// 先砍外壳还是先砍里面那只不一定：外壳挨的先压着（<see cref="Hold"/>），这一刀扫完（下一次 Tick 的 <see cref="Flush"/>）
    /// 再看同一人、同一把武器、同一帧有没有直接打中里面那只（<see cref="NoteDirect"/>），打中过就丢掉，没有才转。
    /// </summary>
    internal sealed class ZombieModeHordeShellLedger<T>
    {
        private const int DirectSoftCap = 64;

        private struct Held
        {
            internal int Target;
            internal object From;
            internal int Weapon;
            internal int Frame;
            internal T Payload;
        }

        private struct Direct
        {
            internal int Target;
            internal object From;
            internal int Weapon;
            internal int Frame;
        }

        private readonly List<Held> held = new List<Held>();
        private readonly List<Direct> direct = new List<Direct>();
        private Held[] flushing = new Held[8];

        internal int HeldCount { get { return held.Count; } }
        internal int DirectCount { get { return direct.Count; } }

        /// <summary>外壳挨了一下不是子弹的：先压着，等这一刀扫完再定转不转。</summary>
        internal void Hold(int target, object from, int weapon, int frame, T payload)
        {
            held.Add(new Held { Target = target, From = from, Weapon = weapon, Frame = frame, Payload = payload });
        }

        /// <summary>里面那只被直接打中（外壳转过去的那下由调用方挡掉，不记）。</summary>
        internal void NoteDirect(int target, object from, int weapon, int frame)
        {
            // 平时每次 Tick 都清；万一很久没 Tick（暂停着又挨打），只留这一帧的。
            if (direct.Count >= DirectSoftCap) direct.RemoveAll(d => d.Frame < frame);
            direct.Add(new Direct { Target = target, From = from, Weapon = weapon, Frame = frame });
        }

        /// <summary>
        /// 结算压着的：同一人、同一把武器、同一帧直接打中过同一只的丢掉，其余交给 apply；结算完两张表都清空。
        /// 先拷出来再清，apply 里打出的伤害、击杀回调再记账也不会改到正在走的表。
        /// </summary>
        internal void Flush(Action<T> apply)
        {
            if (held.Count == 0)
            {
                direct.Clear();
                return;
            }
            int count = held.Count;
            if (flushing.Length < count) flushing = new Held[Math.Max(count, flushing.Length * 2)];
            int kept = 0;
            for (int i = 0; i < count; i++)
            {
                Held h = held[i];
                if (!HitDirectly(h)) flushing[kept++] = h;
            }
            held.Clear();
            direct.Clear();
            for (int i = 0; i < kept; i++)
            {
                T payload = flushing[i].Payload;
                flushing[i] = default(Held);
                if (apply != null) apply(payload);
            }
        }

        internal void Clear()
        {
            held.Clear();
            direct.Clear();
        }

        private bool HitDirectly(Held h)
        {
            for (int i = 0; i < direct.Count; i++)
            {
                Direct d = direct[i];
                if (d.Target == h.Target && d.Frame == h.Frame && d.Weapon == h.Weapon && ReferenceEquals(d.From, h.From)) return true;
            }
            return false;
        }

        /// <summary>
        /// 子弹打在外壳上要不要转给里面那只。hits 是正在打外壳的那颗子弹的已打中列表（官方先记再结算，最后一个就是外壳）。
        /// 这颗之前已经撞上里面那只（同一步里射线命中不保证由近到远）→ 不转；没撞上 → 转，并把里面那只记成已打中，穿透过去不再打一次。
        /// </summary>
        internal static bool ForwardBulletHit(IList<T> hits, T inner)
        {
            if (hits == null || inner == null) return true;
            if (hits.Contains(inner)) return false;
            hits.Add(inner);
            return true;
        }
    }
}
