// ============================================================================
// StormLordRules.cs - 岚君（自由飞翔的风暴龙）：强度、阶段、十四招的时序与判定的纯判据
// ============================================================================
// 设计稿 docs/design/bestiary/岚君-风暴龙-2026-12-22.md（owner 2026-12-22：自由飞翔、不固定场景、招式全 Mod 最多）。
//   普通招三下倒，两个必杀一下倒；断招整条摔在地上躺六秒，那时打额头那只眼多疼一半。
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

    /// <summary>岚君的招式编号：十二个普通招在前，两个必杀在后。</summary>
    internal enum StormLordCast { Pass = 0, Throw, Rain, Claw, Pearl, Whip, Chase, Strings, Shade, Sail, Furrow, Decoy, Eye, Nine }

    internal static class StormLordRules
    {
        internal const int Common = 12, Casts = 14;

        // ---------------- 强度 ----------------

        /// <summary>生命：当期最好的装备约四匣。</summary>
        internal const float Health = 20000f;
        /// <summary>伤害再高也要打满的秒数（owner 2026-12-23：伤害爆表也要三分钟），见 BossKillPaceRules。</summary>
        internal const float KillSeconds = 180f;
        /// <summary>普通招的原始伤害：当期最好的甲三下。尾巴和抽下来的整条身子更疼，风轻一点，站在风沟里一下下地磨。</summary>
        internal const float Damage = 130f, TailDamage = 180f, WindDamage = 78f, TrenchDamage = 45f;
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
            return move <= (int)StormLordCast.Sail ? 1 : 2;
        }

        /// <summary>这一段的袋子里有哪几招。</summary>
        internal static int[] Bag(int phase)
        {
            int n = 0;
            for (int i = 0; i < Common; i++) if (PhaseOf(i) <= phase) n++;
            var bag = new int[n];
            n = 0;
            for (int i = 0; i < Common; i++) if (PhaseOf(i) <= phase) bag[n++] = i;
            return bag;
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

        // ---------------- 节奏 ----------------

        internal const float EnterSeconds = 5.6f, FirstMove = 1.4f, MoveRest = 0.7f, DeathSeconds = 6.5f, UltimateRest = 1.5f;
        /// <summary>两招之间盘旋多久；最后一段有时不歇，两招连着放。</summary>
        internal static float Gap(int phase) { return phase == 0 ? 1.7f : phase == 1 ? 1.3f : 1f; }
        internal const float ComboChance = 0.35f;
        /// <summary>开场必放的顺序：先从头顶掠过去亮相，再甩一件下来当掩体，再下雨。之后从袋子里抽。</summary>
        internal static readonly int[] Opening = { (int)StormLordCast.Pass, (int)StormLordCast.Throw, (int)StormLordCast.Rain };

        /// <summary>这一招这会儿放得出来吗，near 是你身边 DebrisNear 米里有几件大件：够三件就不甩；一件都没有就不下雨，总得有地方躲。</summary>
        internal static bool CanCast(int move, int near)
        {
            if (move == (int)StormLordCast.Throw) return near < MaxDebris;
            return move != (int)StormLordCast.Rain || near > 0;
        }

        // ---------------- 断招 ----------------

        internal const float BreakDamage = 3000f, DownSeconds = 6f, DownRise = 0.9f, EyeFactor = 1.5f, StareSeconds = 3f;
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

        /// <summary>这一招亮在哪：甩件、抽鞭、挂线亮背脊，悬雨、影雷、犁风亮额头，双爪亮爪子，别的不亮。</summary>
        internal static StormLordPart PartOf(int move)
        {
            switch ((StormLordCast)move)
            {
                case StormLordCast.Throw:
                case StormLordCast.Whip:
                case StormLordCast.Strings: return StormLordPart.Ridge;
                case StormLordCast.Rain:
                case StormLordCast.Shade:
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
        internal const float PassHead = 2.35f, PassWings = PassHead + 0.5f, PassTail = PassHead + 1.4f, PassTotal = PassTail + 0.8f;
        internal const float PassLock = 0.55f, PassHeadHalf = 1.9f, PassWingHalf = 11f, PassTailHalf = 2.4f, PassTailReach = 6f, PassSweep = 0.62f, PassTailLock = 0.62f;
        /// <summary>一拍从头顶扫过去的那段路，前后各这么长；飞多快。</summary>
        internal const float PassReach = 8f, PassSpeed = 2f * PassReach / PassSweep;

        internal static float PassFront(float t) { return -PassReach + 2f * PassReach * Clamp01(t / PassSweep); }

        // ---------------- 甩件 ----------------

        internal const int MaxDebris = 3;
        /// <summary>雨挂起来以后跑得到的才算身边有掩体；离你太远的（早出了画面）就收掉。</summary>
        internal const float DebrisNear = 9f, DebrisFar = 24f;
        internal const float ThrowDip = 0.8f, ThrowSwing = 1.55f, ThrowLock = 1.35f, ThrowFlight = 0.7f, ThrowRadius = 2.5f, ThrowArc = 6f, ThrowSkid = 0.42f;
        internal const float DebrisSpacing = 5.5f;

        /// <summary>飞到第几成时离地多高（起点比地面高 lift 米）。</summary>
        internal static float ThrowHeight(float k, float lift)
        {
            k = Clamp01(k);
            return lift * (1f - k * k) + ThrowArc * 4f * k * (1f - k) * 0.5f;
        }

        // ---------------- 悬雨 ----------------

        internal const float RainGather = 1.15f, RainTurn = 0.5f, RainHold = 0.5f, RainFlight = 0.3f, RainGap = 1.2f;
        /// <summary>一丛雨里锁住方向到射出去隔多久：这半拍就是给你挪到掩体后面的。</summary>
        internal const float RainLock = RainHold + 0.12f;
        internal const float RainReach = 7.5f;

        internal static int RainVolleys(int phase) { return phase == 0 ? 2 : 3; }
        /// <summary>第 i 丛什么时候射出去。</summary>
        internal static float RainFire(int i) { return RainGather + RainTurn + RainHold + i * RainGap; }
        internal static float RainTotal(int volleys) { return RainFire(volleys - 1) + RainFlight + 0.4f; }

        /// <summary>第 i 丛比「从龙头指着你」偏多少度：头一丛正对着，后面左右换边，掩体的哪一面安全也跟着变。</summary>
        internal static float RainBend(int i, bool mirrored)
        {
            float bend = i == 0 ? 0f : i == 1 ? 46f : -52f;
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

        internal const float ClawFirst = 1.15f, ClawSecond = 2.1f, ClawLock = 0.32f, ClawRadius = 2.3f, ClawHold = 0.5f, ClawDrag = 0.6f, ClawHalf = 1.75f, ClawPullLong = 8.5f;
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
        internal const float PearlSpit = 1.15f, PearlHop = 0.62f, PearlLag = 0.8f, PearlStep = 8f, PearlHigh = 3.6f, PearlRadius = 1.7f, PearlBite = 1.7f;

        internal static int PearlHops(int phase) { return phase == 0 ? 5 : 6; }
        /// <summary>第 i 跳落地的时刻。</summary>
        internal static float PearlLand(int i) { return PearlSpit + PearlHop * (i + 1); }
        internal static float PearlTotal(int hops) { return PearlLand(hops - 1) + PearlLag + 0.55f; }

        // ---------------- 抽鞭 ----------------

        internal const float WhipRise = 1.4f, WhipLock = 1.3f, WhipHang = 0.28f, WhipFall = 0.34f, WhipLag = 0.1f, WhipHalf = 1.9f;
        internal const float WhipStart = WhipRise + WhipHang;
        /// <summary>根部落在主角身前几米；整条身子搭下去这么长。</summary>
        internal const float WhipBack = 10f, WhipLong = 30f;
        /// <summary>砸实以后多久沟里的风往两边推开；推多快、推到多远。</summary>
        internal const float WhipVent = 0.62f, WhipVentSpeed = 14f, WhipVentFar = 8.5f, WhipLie = 1.5f;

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
        internal const float ChaseDrop = 1.35f, ChaseSeconds = 4.6f, ChaseSpeed = 9.2f, ChaseTurn = 116f, ChaseBite = 1.6f, ChaseStun = 0.8f;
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
        internal const float StringRing = 6.3f, StringShoot = 0.35f, StringFlight = 0.45f, StringEach = 0.09f, StringCut = 2.35f, StringAgain = 1.2f, StringHalf = 0.55f;
        internal const float StringTotal = StringCut + StringAgain + 0.4f;

        /// <summary>第几次拽、第几根线连着哪两根骨刺；5 号是正中那根。返回假就是没有这一根。</summary>
        internal static bool StringPair(int pull, int i, out int a, out int b)
        {
            a = i % Spikes;
            b = pull == 0 ? (a + 2) % Spikes : i < Spikes ? (a + 1) % Spikes : Spikes;
            return i < (pull == 0 ? Spikes : Spikes * 2);
        }

        // ---------------- 影雷 ----------------

        internal const float ShadeRise = 0.7f, ShadeSeconds = 3.4f, ShadeSpeed = 12f, ShadeTurn = 125f, ShadeEvery = 2.3f, ShadeDelay = 0.9f, ShadeRadius = 1.6f, ShadeHigh = 7.5f;
        internal const int ShadeMax = 20;

        // ---------------- 破帆 ----------------

        internal const float SailSet = 1.6f, SailSpeed = 9.5f, SailBack = 13f, SailRun = 25f, SailHalf = 13f, SailHole = 1.55f, SailThick = 0.7f;
        internal const float SailTotal = SailSet + SailRun / SailSpeed + 0.2f;

        /// <summary>这一处在不在帆面上：离正中 across 米，两个洞的中心在 left、right。</summary>
        internal static bool SailCloth(float across, float left, float right)
        {
            return Math.Abs(across) <= SailHalf && Math.Abs(across - left) > SailHole && Math.Abs(across - right) > SailHole;
        }

        // ---------------- 犁风 ----------------

        internal const int FurrowRuns = 3;
        internal const float FurrowEvery = 1.7f, FurrowLock = 0.8f, FurrowAt = 1.2f, FurrowSweep = 0.4f, FurrowReach = 10f, FurrowHalf = 1.1f, FurrowStay = 6.5f, FurrowTick = 0.6f, FurrowTurn = 61f;
        internal const float FurrowTotal = FurrowEvery * (FurrowRuns - 1) + FurrowAt + FurrowSweep + 0.45f;

        internal static float FurrowFront(float t) { return -FurrowReach + 2f * FurrowReach * Clamp01(t / FurrowSweep); }

        // ---------------- 疑影 ----------------

        internal const int Shadows = 4;
        internal const float DecoyRise = 0.95f, DecoyCircle = 2.3f, DecoyAim = 0.85f, DecoySweep = 0.36f, DecoyRing = 7.5f, DecoySpin = 74f, DecoyHalf = 2.2f, DecoyReach = 10f;
        internal const float DecoyLock = DecoyRise + DecoyCircle, DecoyStrike = DecoyLock + DecoyAim, DecoyTotal = DecoyStrike + DecoySweep + 0.6f;

        internal static float DecoyFront(float t) { return -DecoyReach + 2f * DecoyReach * Clamp01(t / DecoySweep); }

        // ---------------- 合眼 ----------------

        internal const float EyeRise = 1.9f, EyeHold = 1.6f, EyeFall = 0.3f;
        internal const float EyeOpen = 6f, EyeShut = 1.8f;
        internal const float EyeFallAt = EyeRise + EyeHold, EyeTotal = EyeFallAt + EyeFall;
        /// <summary>那块月光离你多远：远到不动就没命，近到跑得进去。</summary>
        internal const float EyeAway = 5.5f;

        /// <summary>月光第 t 秒多大（从起手算）：升起来时 6 米，承的 1.6 秒里缩到 1.8 米，先慢后快。</summary>
        internal static float EyeRadius(float t)
        {
            float k = Clamp01((t - EyeRise) / EyeHold);
            return EyeOpen + (EyeShut - EyeOpen) * (0.35f * k + 0.65f * k * k);
        }

        internal static bool EyeKills(float t, float d)
        {
            return t >= EyeFallAt && t <= EyeTotal && d > EyeShut + StormBossRules.Body * 0.5f;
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
            var o = new float[] { -3.6f, 0f, 3.6f, 2.1f, -2.1f };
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

        // ---------------- 通用 ----------------

        internal static float Clamp(float v, float min, float max) { return v < min ? min : v > max ? max : v; }
        internal static float Clamp01(float v) { return Clamp(v, 0f, 1f); }
    }
}
