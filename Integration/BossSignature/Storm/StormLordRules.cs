// ============================================================================
// StormLordRules.cs - 岚君（自由飞翔的风暴龙）：强度、阶段、十六招的时序与判定的纯判据
// ============================================================================
// 设计稿 docs/design/bestiary/岚君-风暴龙-2026-12-22.md（owner 2026-12-22：自由飞翔、不固定场景、招式全 Mod 最多）。
//   普通招吃护甲和难度，两个必杀可致命；断招整条摔在地上躺六秒，那时打额头那只眼多疼一半。
// 没有场地坐标：招式都写成「顺着一条线走了几米（along）、离线多远（across）」，线怎么摆由出招的一方按主角和龙当时的位置定。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）；画面与判定用同一份函数，画到哪就打到哪。
// ============================================================================

using System;

namespace BossRush
{
    /// <summary>岚君身上亮金光的地方：一处对应几招，也对应断下来掉的那一件。</summary>
    internal enum StormLordPart { None = -1, Ridge = 0, Eye = 1, Claw = 2 }

    /// <summary>打死后掉的那一件：望月、月岚盔、月岚甲、一截龙脊。</summary>
    internal enum StormLordPrize { Moonwatcher = 0, Helm = 1, Armor = 2, Spine = 3 }

    /// <summary>岚君的招式编号：十四个普通招在前，两个必杀在后。</summary>
    internal enum StormLordCast { Pass = 0, Throw, Rain, Claw, Pearl, Whip, Chase, Strings, Shade, Sail, Furrow, Decoy, Flood, Cyclone, Eye, Nine }

    internal static class StormLordRules
    {
        internal const int Common = (int)StormLordCast.Eye, Casts = (int)StormLordCast.Nine + 1;

        // ---------------- 强度 ----------------

        /// <summary>基础生命。实际耗弹还取决于命中率和限时减伤。</summary>
        internal const float Health = 20000f;
        /// <summary>伤害再高也要打满的秒数（owner 2026-12-23：伤害爆表也要三分钟），见 BossKillPaceRules。</summary>
        internal const float KillSeconds = 180f;
        /// <summary>生存难度下满铸龙皇套（身甲 8、物理承伤 0.4）普通命中扣 15.6，重击扣 22.4。</summary>
        internal const float Damage = 195f, TailDamage = 280f, WindDamage = 110f, TrenchDamage = 60f;

        // 只给直接重击部分穿甲。用官方物理公式反推普通招在 1 倍难度下打掉 22% 生命时的护甲。
        // 超出部分仍有四分之一生效。难度、抗性、盾和保命继续由官方同一次命中结算。
        internal static float Pierce(float raw, float maxHealth, float armor, float physical)
        {
            if (raw < Damage || !(maxHealth > 0f && armor > 0f && physical > 0f)) return 0f;
            float threshold = Math.Max(0f, 2f * (Damage * physical / (0.22f * maxHealth) - 1f));
            return Math.Max(0f, armor - threshold) * 0.75f;
        }

        /// <summary>挨了一下以后多久才会再挨一下（秒）。</summary>
        internal const float Spare = 0.45f;

        // ---------------- 阶段 ----------------

        /// <summary>七成血鸢线绷断，四成血进狂岚；半血后有合眼，三成血后有九折。</summary>
        internal const float SecondLife = 0.7f, ThirdLife = 0.4f, EyeLife = 0.5f, NineLife = 0.3f;

        internal static int Phase(float life) { return life > SecondLife ? 0 : life > ThirdLife ? 1 : 2; }

        /// <summary>到了哪一段才会用这一招。</summary>
        internal static int PhaseOf(int move)
        {
            if (move <= (int)StormLordCast.Whip) return 0;
            return move <= (int)StormLordCast.Sail || move == (int)StormLordCast.Flood ? 1 : 2;
        }

        /// <summary>轮到哪个必杀：两个都开了就换着来。都没开返回 −1。</summary>
        internal static int Ultimate(float life, int last)
        {
            if (life > EyeLife) return -1;
            if (life > NineLife) return (int)StormLordCast.Eye;
            return last == (int)StormLordCast.Nine ? (int)StormLordCast.Eye : (int)StormLordCast.Nine;
        }

        /// <summary>主角躲进屋里它就在外面盘旋，躲这么久它自己飞走。</summary>
        internal const float LeaveSeconds = 20f, HideSeconds = 0.8f;

        /// <summary>离主角 far 米的响动，挪到主角跟前几米处放。官方的自定义音效 20 米外就没声了，它常在三十米外出招。</summary>
        internal static float Hear(float far) { return Math.Min(far, 1.2f + 5.3f * (1f - (float)Math.Exp(-far / 22f))); }

        // ---------------- 节奏 ----------------

        internal const float EnterSeconds = 5.6f, FirstMove = 1.4f, MoveRest = 0.55f, DeathSeconds = 6.5f, UltimateRest = 1.5f;
        /// <summary>两组连携之间盘旋多久（哪几招一组见 StormLordChain）。</summary>
        internal static float Gap(int phase) { return phase == 0 ? 1.3f : phase == 1 ? 1f : 0.8f; }
        /// <summary>线绷断以后有时不歇，两组连着放；最后一段一半的时候都这样。</summary>
        internal static float ComboChance(int phase) { return phase == 0 ? 0f : phase == 1 ? 0.25f : 0.5f; }
        /// <summary>这一招这会儿放得出来吗，near 是你身边 DebrisNear 米里有几件大件：够三件就不甩；一件都没有就不下雨，总得有地方躲。</summary>
        internal static bool CanCast(int move, int near)
        {
            if (move == (int)StormLordCast.Throw) return near < MaxDebris;
            return move != (int)StormLordCast.Rain || near > 0;
        }

        // ---------------- 断招 ----------------

        internal const float BreakDamage = 3000f, DownSeconds = 6f, DownRise = 0.9f, EyeFactor = 1.5f, GlowFactor = 1.3f, StareSeconds = 3f;
        /// <summary>打在金光边上半米也算打中；刀的话，够得着那一块就算。</summary>
        internal const float SpotLean = 0.5f, BladeLean = 0.6f;

        /// <summary>打没打中亮着的那一块。toSpot、toAny：弹着点（用刀时是人）离那一块、离整条龙各几米；reach 是刀长，用枪填 0。</summary>
        internal static bool Lands(float toSpot, float toAny, float reach)
        {
            return reach > 0f ? toSpot <= reach + BladeLean : toSpot <= toAny + SpotLean;
        }

        // ---------------- 打死后掉哪一件 ----------------

        /// <summary>弹着点（用刀时是人）离额头、离近的那只爪子、离背脊各几米：算打在哪一处。</summary>
        internal static StormLordPart PartAt(float eye, float claw, float ridge)
        {
            return eye <= claw && eye <= ridge ? StormLordPart.Eye : claw <= ridge ? StormLordPart.Claw : StormLordPart.Ridge;
        }

        /// <summary>四件里掉一件。最后打在额头，望月机会大些；爪子是月岚盔；背脊是月岚甲和一截龙脊。</summary>
        internal static StormLordPrize PrizeOf(StormLordPart last, float roll)
        {
            int favored = last == StormLordPart.Eye ? 1 << (int)StormLordPrize.Moonwatcher : last == StormLordPart.Claw ? 1 << (int)StormLordPrize.Helm
                : last == StormLordPart.Ridge ? 1 << (int)StormLordPrize.Armor | 1 << (int)StormLordPrize.Spine : 0;
            return (StormLordPrize)StormBossRules.PickPrize(4, favored, roll);
        }

        /// <summary>这一招亮在哪：甩件、抽鞭、挂线、暴洪亮背脊，悬雨、影雷、犁风、狂风龙卷亮额头，双爪亮爪子，别的不亮。</summary>
        internal static StormLordPart PartOf(int move)
        {
            switch ((StormLordCast)move)
            {
                case StormLordCast.Throw:
                case StormLordCast.Whip:
                case StormLordCast.Flood:
                case StormLordCast.Strings: return StormLordPart.Ridge;
                case StormLordCast.Rain:
                case StormLordCast.Shade:
                case StormLordCast.Cyclone:
                case StormLordCast.Furrow: return StormLordPart.Eye;
                case StormLordCast.Claw: return StormLordPart.Claw;
                default: return StormLordPart.None;
            }
        }

        // ---------------- 一条线上的判定 ----------------

        /// <summary>(px, pz) 顺着从 (ox, oz) 起、朝 (dx, dz) 的线走了几米、偏右几米。</summary>
        internal static void Project(float px, float pz, float ox, float oz, float dx, float dz, out float along, out float across)
        {
            float x = px - ox, z = pz - oz;
            along = x * dx + z * dz;
            across = x * dz - z * dx;
        }

        /// <summary>前沿这一帧从 before 推到 now，扫没扫到半宽 half 的道里那个人。</summary>
        internal static bool Swept(float along, float across, float half, float before, float now)
        {
            return Math.Abs(across) <= half && along >= before - StormBossRules.Body && along <= now + StormBossRules.Body;
        }

        /// <summary>离一段线多远。</summary>
        internal static float FromSegment(float px, float pz, float ax, float az, float bx, float bz)
        {
            float x = bx - ax, z = bz - az, long2 = x * x + z * z;
            float k = long2 > 1e-6f ? Clamp01(((px - ax) * x + (pz - az) * z) / long2) : 0f;
            float ex = px - ax - x * k, ez = pz - az - z * k;
            return (float)Math.Sqrt(ex * ex + ez * ez);
        }

        // ---------------- 掠顶 ----------------

        /// <summary>从起手到头压过头顶、翅膀底下的风压过、尾巴抽下来各隔多久。</summary>
        internal const float PassHead = 2.35f, PassWings = PassHead + 0.5f, PassTail = PassHead + 1.8f, PassTotal = PassTail + 0.8f;
        internal const float PassLock = 0.65f, PassHeadHalf = 1.9f, PassWingHalf = 11f, PassTailHalf = 2.4f, PassTailReach = 6f, PassSweep = 0.62f, PassTailLock = 0.8f;
        /// <summary>一拍从头顶扫过去的那段路，前后各这么长；飞多快。</summary>
        internal const float PassReach = 8f, PassSpeed = 2f * PassReach / PassSweep, PassEase = 0.66f;

        /// <summary>头压过去以后飞出去几米：先快，再拔起来收住，等尾巴抽下来时正好在尾巴够得着的地方。</summary>
        internal static float PassRun(float t)
        {
            return t <= PassSweep ? PassSpeed * t : 2f * PassReach + PassSpeed * PassEase * (t - PassSweep);
        }

        internal static float PassFront(float t) { return -PassReach + 2f * PassReach * Clamp01(t / PassSweep); }

        // ---------------- 甩件 ----------------

        internal const int MaxDebris = 3;
        /// <summary>雨挂起来以后跑得到的才算身边有掩体；离你太远的（早出了画面）就收掉。</summary>
        internal const float DebrisNear = 9f, DebrisFar = 24f;
        internal const float ThrowDip = 0.8f, ThrowSwing = 1.55f, ThrowLock = 1.35f, ThrowFlight = 0.7f, ThrowRadius = 2.8f, ThrowArc = 6f, ThrowSkid = 0.42f;
        internal const float DebrisSpacing = 5.5f;

        /// <summary>飞到第几成时离地多高（起点比地面高 lift 米）。</summary>
        internal static float ThrowHeight(float k, float lift)
        {
            k = Clamp01(k);
            return lift * (1f - k * k) + ThrowArc * 4f * k * (1f - k) * 0.5f;
        }

        // ---------------- 悬雨 ----------------

        internal const float RainGather = 1.15f, RainTurn = 0.5f, RainHold = 0.5f, RainFlight = 0.3f, RainGap = 1.15f;
        /// <summary>一丛雨里锁住方向到射出去隔多久：这半拍就是给你挪到掩体后面的。</summary>
        internal const float RainLock = RainHold + 0.12f;
        internal const float RainReach = 7.5f;

        internal static int RainVolleys(int phase) { return StormLordChain.RainLead(phase) + 2; }
        /// <summary>第 i 丛什么时候射出去。</summary>
        internal static float RainFire(int i) { return RainGather + RainTurn + RainHold + i * RainGap; }

        /// <summary>第 i 丛比「从龙头指着你」偏多少度：头一丛正对着，后面左右换边，掩体的哪一面安全也跟着变。</summary>
        internal static float RainBend(int i, bool mirrored)
        {
            float bend = i == 0 ? 0f : i == 1 ? 46f : i == 2 ? -52f : 40f;
            return mirrored ? -bend : bend;
        }

        /// <summary>
        /// 雨沿 (dx, dz) 横着扫过来，(px, pz) 的人有没有被 (cx, cz) 那件东西挡住。half 是它垂直于雨那一侧的半宽，deep 是顺着雨的半厚。
        /// </summary>
        internal static bool Sheltered(float px, float pz, float dx, float dz, float cx, float cz, float half, float deep)
        {
            float along, across;
            Project(px, pz, cx, cz, dx, dz, out along, out across);
            return along > deep * 0.4f && along < deep + RainReach && Math.Abs(across) < half;
        }

        // ---------------- 双爪 ----------------

        internal const float ClawFirst = 1.15f, ClawSecond = 2.2f, ClawLock = 0.36f, ClawRadius = 2.5f, ClawHold = 0.5f, ClawDrag = 0.6f, ClawHalf = 1.75f, ClawPullLong = 8.5f;
        internal const float ClawPull = ClawSecond + ClawHold;
        /// <summary>两只爪子落点至少隔这么开。</summary>
        internal const float ClawSpacing = 4.6f;

        /// <summary>往回犁的爪子第 t 秒往它那边走了几米：先咬住再一把拽回去。</summary>
        internal static float ClawFront(float t)
        {
            float k = Clamp01(t / ClawDrag);
            return ClawPullLong * k * k * (1.6f - 0.6f * k);
        }

        /// <summary>犁的这一帧扫没扫到人（along、across 从爪子落点量）。</summary>
        internal static bool ClawHits(float along, float across, float before, float now)
        {
            return Math.Abs(across) <= ClawHalf + StormBossRules.Body * 0.5f && along >= before - 0.9f && along <= now + 1f;
        }

        // ---------------- 戏珠 ----------------

        /// <summary>珠子离嘴的时刻、每跳多久、龙比珠子晚多久到同一个落点。晚的那一截要比一跳长，龙拐弯时下一个落点已经定了。</summary>
        internal const float PearlSpit = 1.15f, PearlHop = 0.78f, PearlLag = 0.9f, PearlStep = 8f, PearlHigh = 3.6f, PearlRadius = 1.4f, PearlBite = 1.7f;
        /// <summary>落点提前多少秒的脚程：一直往前跑正好撞上，看见落点再拐弯就躲得开。</summary>
        internal const float PearlLead = 0.55f;

        /// <summary>龙中途撒手去出爪，珠子自己接着跳到爪子犁完。</summary>
        internal static int PearlHops(int phase) { return 7 + phase; }
        /// <summary>第 i 跳落地的时刻。</summary>
        internal static float PearlLand(int i) { return PearlSpit + PearlHop * (i + 1); }
        internal static float PearlTotal(int hops) { return PearlLand(hops - 1) + PearlLag + 0.55f; }

        // ---------------- 抽鞭 ----------------

        internal const float WhipRise = 1.4f, WhipLock = 1.3f, WhipHang = 0.28f, WhipFall = 0.34f, WhipLag = 0.1f, WhipHalf = 2.1f;
        internal const float WhipStart = WhipRise + WhipHang;
        /// <summary>根部落在主角身前几米；整条身子搭下去这么长。</summary>
        internal const float WhipBack = 10f, WhipLong = 30f, WhipFrom = -1f, WhipTo = WhipLong + 3f;
        /// <summary>砸实以后多久沟里的风往两边推开；推多快、推到多远。</summary>
        internal const float WhipVent = 0.55f, WhipVentSpeed = 14f, WhipVentFar = 10f, WhipLie = 1.85f;

        /// <summary>整条身子从竖着到搭在地上，离根部 high 米的那一节这会儿倒了几度（0 竖着，90 贴地）：越靠上越晚，像鞭子。</summary>
        internal static float WhipAngle(float t, float high)
        {
            float k = Clamp01((t - WhipLag * high / WhipLong) / WhipFall);
            return 90f * k * k * (1.35f - 0.35f * k);
        }

        /// <summary>沟里的风推到离沟几米；还没起风是 −1。t 从砸实算。</summary>
        internal static float WhipGust(float t)
        {
            float d = (t - WhipVent) * WhipVentSpeed;
            return t < WhipVent || d > WhipVentFar ? -1f : d;
        }

        internal static bool WhipGustHits(float front, float along, float across)
        {
            return front >= 0f && along > -1f && along < WhipLong && Math.Abs(Math.Abs(across) - front) < 0.75f;
        }

        // ---------------- 游龙 ----------------

        /// <summary>落到你跟前、贴地追你多久、多快、每秒最多拐几度。</summary>
        internal const float ChaseDrop = 1.35f, ChaseSeconds = 4.6f, ChaseSpeed = 9.6f, ChaseTurn = 116f, ChaseBite = 1.6f, ChaseStun = 0.8f;
        /// <summary>嘴在颈口前面几米；咬到第几节往后的身子才算咬着自己。</summary>
        internal const float ChaseMouth = 3f, ChaseSelf = 1.7f;
        internal const int ChaseSelfNode = 9;
        /// <summary>落在离人 ChaseFar 米处，嘴离人不到 ChaseLunge 米就扑出去：方向定死 ChaseHold 秒、快 ChaseDash，隔 ChaseAgain 秒才扑下一口。从扑出来到咬着人约 0.45 秒，看准了侧着滚开它就扑空了。</summary>
        internal const float ChaseFar = 11.5f, ChaseWarm = 0.3f, ChaseLunge = 6.2f, ChaseHold = 0.62f, ChaseDash = 10.5f, ChaseAgain = 1.5f;

        /// <summary>游龙这一刻转不转弯：扑出去的时候不转；咬到过人就直着冲过去，离远了才掉头。</summary>
        internal static bool ChaseTurns(float sinceLunge, bool bitten, float far, float ahead)
        {
            return sinceLunge >= ChaseHold && !(bitten && far < 8f && ahead < 0.35f);
        }

        internal static bool ChaseLunges(float sinceLunge, float mouthToPlayer, float ahead) { return sinceLunge > ChaseAgain && mouthToPlayer < ChaseLunge && ahead > 0.8f; }

        // ---------------- 挂线 ----------------

        internal const int Spikes = 5;
        internal const float StringRing = 6.3f, StringShoot = 0.35f, StringFlight = 0.45f, StringEach = 0.09f, StringCut = 2.2f, StringAgain = 1.25f, StringHalf = 0.6f;
        internal const float StringTotal = StringCut + StringAgain + 0.4f;

        /// <summary>第几次拽、第几根线连着哪两根骨刺；5 号是正中那根。返回假就是没有这一根。</summary>
        internal static bool StringPair(int pull, int i, out int a, out int b)
        {
            a = i % Spikes;
            b = pull == 0 ? (a + 2) % Spikes : i < Spikes ? (a + 1) % Spikes : Spikes;
            return i < (pull == 0 ? Spikes : Spikes * 2);
        }

        // ---------------- 影雷 ----------------

        internal const float ShadeRise = 0.7f, ShadeSeconds = 4f, ShadeSpeed = 12f, ShadeTurn = 125f, ShadeEvery = 2.1f, ShadeDelay = 0.8f, ShadeRadius = 1.6f, ShadeHigh = 7.5f;
        internal const int ShadeMax = 24;

        // ---------------- 破帆 ----------------

        internal const float SailSet = 1.6f, SailSpeed = 10.8f, SailBack = 13f, SailRun = 25f, SailHalf = 13f, SailHole = 1.4f, SailThick = 0.7f;
        internal const float SailTotal = SailSet + SailRun / SailSpeed + 0.2f;

        /// <summary>这一处在不在帆面上：离正中 across 米，两个洞的中心在 left、right。</summary>
        internal static bool SailCloth(float across, float left, float right)
        {
            return Math.Abs(across) <= SailHalf && Math.Abs(across - left) > SailHole && Math.Abs(across - right) > SailHole;
        }

        // ---------------- 犁风 ----------------

        internal const int FurrowRuns = 3;
        internal const float FurrowEvery = 1.7f, FurrowLock = 0.8f, FurrowAt = 1.2f, FurrowSweep = 0.4f, FurrowReach = 10f, FurrowHalf = 1.2f, FurrowStay = 7.2f, FurrowTick = 0.6f, FurrowTurn = 61f;
        internal const float FurrowTotal = FurrowEvery * (FurrowRuns - 1) + FurrowAt + FurrowSweep + 0.45f;

        internal static float FurrowFront(float t) { return -FurrowReach + 2f * FurrowReach * Clamp01(t / FurrowSweep); }

        // ---------------- 疑影 ----------------

        internal const int Shadows = 4;
        internal const float DecoyRise = 0.95f, DecoyCircle = 2.3f, DecoyAim = 0.72f, DecoySweep = 0.36f, DecoyRing = 7.5f, DecoySpin = 74f, DecoyHalf = 2.2f, DecoyReach = 10f;
        internal const float DecoyLock = DecoyRise + DecoyCircle, DecoyStrike = DecoyLock + DecoyAim, DecoyTotal = DecoyStrike + DecoySweep + 0.6f;

        internal static float DecoyFront(float t) { return -DecoyReach + 2f * DecoyReach * Clamp01(t / DecoySweep); }

        // ---------------- 合眼 ----------------

        internal const float EyeRise = 1.9f, EyeHold = 1.45f, EyeFall = 0.3f;
        internal const float EyeOpen = 6f, EyeShut = 1.6f;
        internal const float EyeFallAt = EyeRise + EyeHold, EyeTotal = EyeFallAt + EyeFall;
        /// <summary>那块月光离你多远：远到不动就没命，近到跑得进去。</summary>
        internal const float EyeAway = 6f;

        /// <summary>月光第 t 秒多大（从起手算）：升起来时 6 米，承的 1.45 秒里缩到 1.6 米，先慢后快。</summary>
        internal static float EyeRadius(float t)
        {
            float k = Clamp01((t - EyeRise) / EyeHold);
            return EyeOpen + (EyeShut - EyeOpen) * (0.35f * k + 0.65f * k * k);
        }

        internal static bool EyeKills(float t, float d)
        {
            return t >= EyeFallAt && t <= EyeTotal && d > EyeShut + StormBossRules.Body * 0.5f;
        }

        // ---------------- 暴洪、狂风龙卷 ----------------

        internal const float FloodAhead = 5.5f, FloodLock = 0.85f, FloodImpact = 2.15f, FloodRadius = 26f, FloodSpeed = 14f;
        internal const float FloodInner = 2.4f, FloodGapHalf = 26f, FloodGapOffset = 55f, FloodHalf = 0.85f, FloodFade = 0.65f;
        private static readonly float FloodGapCos = (float)Math.Cos(FloodGapHalf * Math.PI / 180.0);

        internal static float FloodFront(float ageAfterImpact)
        {
            return Clamp(FloodInner + ageAfterImpact * FloodSpeed, FloodInner, FloodRadius);
        }

        internal static bool FloodGap(float dot) { return dot >= FloodGapCos; }

        // 在随浪锋移动的坐标中求交。跨过整个浪锋时，用交点检查缺口和遮挡。
        // 上帧已在浪内、本帧已离开的玩家不补算一次伤害，保留翻滚的无敌帧。
        internal static float WaveContact(float before, float now, float last, float distance, float half)
        {
            float from = last - before, to = distance - now;
            if (Math.Abs(to) <= half) return 1f;
            if ((from > half && to < -half) || (from < -half && to > half)) return from / (from - to);
            return -1f;
        }

        internal const float CycloneWarn = 2f, CycloneSpin = 4f, CycloneBurst = 0.65f, CycloneTick = 0.7f;
        /// <summary>转起来以后跟着人挪，比走路慢；停下来躲龙头的那半步它追得上来。炸开前这么久定住。</summary>
        internal const float CycloneDrift = 3.4f, CycloneSettle = 0.6f;
        internal const float CycloneFoot = 4.4f, CycloneReach = 8.2f, CycloneHeight = 12.5f, CycloneMouth = 9f;

        internal static float CycloneShock(float elapsed)
        {
            float k = Clamp01(elapsed / CycloneBurst);
            return CycloneReach * k * (2f - k);
        }

        internal static float CycloneContact(float before, float now, float last, float distance)
        {
            return distance > CycloneReach ? -1f : WaveContact(before, now, last, distance, 0.55f);
        }

        // ---------------- 九折 ----------------

        internal const int Folds = 5;
        /// <summary>天黑下来、一道道划线、停一停、再照着先后飞过来。</summary>
        internal const float NineRise = 1f, NineShow = 0.36f, NinePause = 0.5f, NineEvery = 0.62f, NineSweep = 0.22f, NineHalf = 3f, NineRing = 6.2f;
        internal const float NineFirst = NineRise + NineShow * Folds + NinePause, NineTotal = NineFirst + NineEvery * (Folds - 1) + NineSweep + 0.5f;

        /// <summary>第 i 道什么时候划出来、什么时候飞过来（刀口正压在圆心那一刻）。</summary>
        internal static float NineShown(int i) { return NineRise + NineShow * i; }
        internal static float NinePass(int i) { return NineFirst + NineEvery * i; }

        /// <summary>
        /// 五道线怎么摆：三道并排把圆铺满，两道斜着压过去。seed 决定转多少度、谁先谁后。angle 是朝哪（度），offset 是偏右几米。
        /// </summary>
        internal static void NineLines(int seed, float[] angle, float[] offset)
        {
            var random = new Random(seed);
            float turn = (float)random.NextDouble() * 360f, lean = 58f + (float)random.NextDouble() * 14f;
            var a = new float[] { turn, turn + 180f, turn, turn + lean, turn - lean };
            // 外道盖住圈沿，和中道之间要横移超过 1.65 米，轻装从静止起跑也赶得上。
            var o = new float[] { -3.9f, 0f, 3.9f, 2.1f, -2.1f };
            for (int i = Folds - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                float t = a[i]; a[i] = a[j]; a[j] = t;
                t = o[i]; o[i] = o[j]; o[j] = t;
            }
            for (int i = 0; i < Folds; i++) { angle[i] = a[i]; offset[i] = o[i]; }
        }

        /// <summary>离圆心 (x, z) 的人偏出第 i 道线几米。</summary>
        internal static float NineAcross(float x, float z, float angle, float offset)
        {
            double r = angle * Math.PI / 180.0;
            return x * (float)Math.Cos(r) - z * (float)Math.Sin(r) - offset;
        }

        /// <summary>这一道飞过来的时候没命吗：在线上，或者在圆外面的风里。</summary>
        internal static bool NineKills(float x, float z, float angle, float offset)
        {
            float body = StormBossRules.Body * 0.5f;
            return x * x + z * z > (NineRing + body) * (NineRing + body) || Math.Abs(NineAcross(x, z, angle, offset)) <= NineHalf - body;
        }

        // ---------------- 没打赢之前，出击时掠过去的影子 ----------------

        /// <summary>一趟里头一回隔多久来，之后每回隔多久（秒）；头顶有遮挡或场上有真的它，过几秒再看。</summary>
        internal const float ShadowFirstMin = 60f, ShadowFirstMax = 150f, ShadowGapMin = 180f, ShadowGapMax = 300f, ShadowRetry = 5f;
        /// <summary>每秒掠多少米；从多远飞来、飞过去多远才算走完（身子连尾绸有四十米）；离主角偏几米。</summary>
        internal const float ShadowSpeed = 15f, ShadowLead = 32f, ShadowPast = 70f, ShadowSideMin = 1.5f, ShadowSideMax = 5f;
        /// <summary>那声吼悬在头顶多高、最多往旁边偏多少，米；头掠到脚边正好是那条录音最沉的一刻，秒。</summary>
        internal const float ShadowHigh = 4f, ShadowSway = 0.8f, ShadowRoarAt = 2.1f;
        internal static float ShadowWait(bool first, float roll)
        {
            float min = first ? ShadowFirstMin : ShadowGapMin, max = first ? ShadowFirstMax : ShadowGapMax;
            return min + (max - min) * Clamp01(roll);
        }

        // ---------------- 通用 ----------------

        internal static float Clamp(float v, float min, float max) { return v < min ? min : v > max ? max : v; }
        internal static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
    }
}
