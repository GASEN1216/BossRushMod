using System;
using BossRush;

// 岚君的判据（Integration/BossSignature/Storm/StormLordRules.cs，纯函数）：
// 限时减伤、各招轻重、十六招各在哪一段出、每招都留得出活路、九折站着不动没命而照着先后走一定走得出来。
internal static partial class Program
{
    /// <summary>主角跑多快（米每秒）：官方不负重时约 5–6，活路按慢的算。</summary>
    private const float LordRun = 5f, LordBody = StormBossRules.Body;
    /// <summary>隔离副本实测：不负重走路 4.6、跑起来 6.9。</summary>
    private const float LordWalk = 4.6f, LordSprint = 6.9f;
    /// <summary>官方翻滚 0.5 秒、再歇 0.5 秒才滚得出下一次（隔离副本实测）。</summary>
    private const float LordRoll = 1f;

    private static void StormLordTests()
    {
        LordNumbers();
        LordPrize();
        LordPhases();
        LordLine();
        LordOpeners();
        LordChasers();
        LordWild();
        LordWeather();
        LordEye();
        LordNine();
        LordChains();
        LordFloodWay();
        LordCycloneWay();
        LordStringsWay();
    }

    private static void LordNumbers()
    {
        // 四匣面板伤害即使正好等于生命值，也不能跳过限时减伤。
        float seconds = PaceFight(StormLordRules.Health, 5000f, 2f, 600f, 0f, StormLordRules.KillSeconds);
        Check(seconds >= StormLordRules.KillSeconds && seconds < 600f, "连续高伤应能击杀岚君，且不能提前");
        Check(StormLordRules.TailDamage > StormLordRules.Damage && StormLordRules.WindDamage < StormLordRules.Damage && StormLordRules.TrenchDamage < StormLordRules.WindDamage, "尾巴最疼，风轻，风沟是磨的");
        // 以游戏内实测的满铸装备为锚点。穿甲仍走官方护甲曲线，比较升级护甲前后的整次命中。
        float Hit(float raw, float hp, float armor, float factor)
        {
            float pierce = StormLordRules.Pierce(raw, hp, armor, factor);
            return raw * 2f / (armor - pierce + 2f) * factor;
        }
        Check(Math.Abs(Hit(195f, 40f, 8f, 0.4f) - 15.6f) < 0.001f && Math.Abs(Hit(280f, 40f, 8f, 0.4f) - 22.4f) < 0.001f, "满铸龙皇套的普通与尾击不变");
        Check(Math.Abs(Hit(195f, 62f, 9f, 0.4f) - 14.182f) < 0.001f, "单穿满铸月岚套不受穿甲影响");
        Check(Math.Abs(Hit(195f, 40f, 14f, 0.4f) - 9.75f) < 0.001f, "龙皇磐石两层仍有 14 身甲的全额减伤");
        float high = Hit(195f, 62f, 18f, 0.4f);
        Check(high > 10f && high < Hit(195f, 62f, 14f, 0.4f) && high < Hit(280f, 62f, 18f, 0.4f), "高甲月岚承伤不能太低，额外护甲仍有收益，尾击仍更重");
        foreach (float raw in new[] { StormLordRules.WindDamage, StormLordRules.TrenchDamage })
            Check(StormLordRules.Pierce(raw, 100f, 24f, 0.2f) == 0f, "风和风沟不穿甲");
        for (int armor = 1; armor <= 32; armor++)
            Check(Hit(195f, 62f, armor, 0.4f) < Hit(195f, 62f, armor - 1, 0.4f) && Hit(195f, 62f, armor, 0.3f) < Hit(195f, 62f, armor, 0.4f), "护甲或物抗增加时承伤严格下降");
        for (float far = 0.5f; far < 120f; far += 0.5f)
            Check(StormLordRules.Hear(far) <= far && StormLordRules.Hear(far) < 7f && StormLordRules.Hear(far) >= StormLordRules.Hear(far - 0.5f), "声音只会挪近，越远越轻，百米外也在听得见的七米内");
        Check(StormLordRules.Hear(30f) - StormLordRules.Hear(5f) > 1.5f, "近处和远处听得出差别");
        Check(StormLordRules.DownSeconds == 6f && StormLordRules.EyeFactor == 1.5f && StormLordRules.StareSeconds == 3f, "摔下来躺六秒，打头多疼一半，纸月亮愣三秒");
        Check(StormLordRules.Casts == 16 && StormLordRules.Common == 14 && (int)StormLordCast.Nine == StormLordRules.Casts - 1 && (int)StormLordCast.Eye == StormLordRules.Common, "十六招：十四个普通招在前，两个必杀在后");
        var lit = new int[3];
        for (int i = 0; i < StormLordRules.Casts; i++) if (StormLordRules.PartOf(i) != StormLordPart.None) lit[(int)StormLordRules.PartOf(i)]++;
        Check(lit[(int)StormLordPart.Ridge] == 4 && lit[(int)StormLordPart.Eye] == 4 && lit[(int)StormLordPart.Claw] == 1, "背脊、额眼各亮四招，爪子一招");
        Check(StormLordRules.PartOf((int)StormLordCast.Eye) == StormLordPart.None && StormLordRules.PartOf((int)StormLordCast.Nine) == StormLordPart.None, "必杀不亮、断不了");
    }

    /// <summary>打死后四件里掉一件，最后打在哪一处，那一处的机会大些。</summary>
    private static void LordPrize()
    {
        Check(StormLordRules.PartAt(0f, 2f, 1f) == StormLordPart.Eye && StormLordRules.PartAt(2f, 0f, 1f) == StormLordPart.Claw && StormLordRules.PartAt(2f, 1f, 0f) == StormLordPart.Ridge, "离哪一处近就算打在哪一处");
        var parts = new[] { StormLordPart.None, StormLordPart.Eye, StormLordPart.Claw, StormLordPart.Ridge };
        var want = new[] { new[] { 150, 150, 150, 150 }, new[] { 300, 100, 100, 100 }, new[] { 100, 300, 100, 100 }, new[] { 75, 75, 225, 225 } };
        for (int p = 0; p < parts.Length; p++)
        {
            var got = new int[4];
            for (int i = 0; i < 600; i++) got[(int)StormLordRules.PrizeOf(parts[p], (i + 0.5f) / 600f)]++;
            for (int k = 0; k < 4; k++) Check(got[k] == want[p][k], "最后打在 " + parts[p] + "，" + (StormLordPrize)k + " 的机会不对：" + got[k]);
        }
    }

    private static void LordPhases()
    {
        Check(StormLordRules.Phase(1f) == 0 && StormLordRules.Phase(0.71f) == 0 && StormLordRules.Phase(0.7f) == 1 && StormLordRules.Phase(0.4f) == 2 && StormLordRules.Phase(0.01f) == 2, "七成、四成两道坎");
        Check(LordMoves(0).Count == 6 && LordMoves(1).Count == 11 && LordMoves(2).Count == 14, "越打招越多：六、十一、十四");
        Check(!StormLordRules.CanCast((int)StormLordCast.Throw, StormLordRules.MaxDebris) && StormLordRules.CanCast((int)StormLordCast.Throw, 2), "场上最多三件");
        Check(!StormLordRules.CanCast((int)StormLordCast.Rain, 0) && StormLordRules.CanCast((int)StormLordCast.Rain, 1), "没有地方躲就不下雨");
        Check((StormLordRules.RainFire(0) - 0.4f) * 5.8f >= StormLordRules.DebrisNear + 1f, "雨挂起来再跑，身边那件掩体跑得到");
        Check(StormLordRules.DebrisFar >= StormLordRules.DebrisNear + 8f && StormLordRules.DebrisFar >= 18f, "收掉的那件早就出了画面");
        // 打没打中亮着的那块：枪看弹着点，刀看够不够得着
        Check(StormLordRules.Lands(0f, 0f, 0f) && StormLordRules.Lands(0.3f, 0f, 0f) && !StormLordRules.Lands(1.2f, 0f, 0f), "枪要打在金光上，擦边半米算中");
        Check(StormLordRules.Lands(2f, 0.2f, 2f) && !StormLordRules.Lands(3.5f, 0.2f, 2f), "刀够得着金光那一块就算，够不着不算");
        Check(StormLordRules.Ultimate(0.51f, -1) == -1 && StormLordRules.Ultimate(0.5f, -1) == (int)StormLordCast.Eye, "半血后才有合眼");
        Check(StormLordRules.Ultimate(0.3f, (int)StormLordCast.Eye) == (int)StormLordCast.Nine && StormLordRules.Ultimate(0.3f, (int)StormLordCast.Nine) == (int)StormLordCast.Eye, "三成血后两个必杀换着来");
        Check(StormLordRules.Gap(0) > StormLordRules.Gap(1) && StormLordRules.Gap(1) > StormLordRules.Gap(2) && StormLordRules.Gap(2) >= 0.8f, "越打越急，但总有喘气的空");
        Check(StormLordRules.ComboChance(0) == 0f && StormLordRules.ComboChance(1) < StormLordRules.ComboChance(2) && StormLordRules.ComboChance(2) <= 0.5f, "头一段不连招，越往后越容易连着来");
    }

    private static void LordLine()
    {
        for (int a = 0; a < 360; a += 15)
        {
            double r = a * Math.PI / 180.0;
            float dx = (float)Math.Sin(r), dz = (float)Math.Cos(r), along, across;
            StormLordRules.Project(3f + dx * 4f + dz * 2f, 7f + dz * 4f - dx * 2f, 3f, 7f, dx, dz, out along, out across);
            Check(Math.Abs(along - 4f) < 1e-3f && Math.Abs(across - 2f) < 1e-3f, "沿线走四米、偏右两米");
            Check(Math.Abs(StormLordRules.FromSegment(3f + dz * 2f, 7f - dx * 2f, 3f - dx * 5f, 7f - dz * 5f, 3f + dx * 5f, 7f + dz * 5f) - 2f) < 1e-3f, "离线两米");
            Check(Math.Abs(StormLordRules.FromSegment(3f + dx * 8f, 7f + dz * 8f, 3f - dx * 5f, 7f - dz * 5f, 3f + dx * 5f, 7f + dz * 5f) - 3f) < 1e-3f, "过了线头就按线头算");
        }
        Check(StormLordRules.Swept(1f, 1f, 2f, 0f, 2f) && !StormLordRules.Swept(1f, 2.5f, 2f, 0f, 2f) && !StormLordRules.Swept(6f, 0f, 2f, 0f, 2f), "只扫前沿经过的地方");
    }

    /// <summary>第一段就有的六招。</summary>
    private static void LordOpeners()
    {
        Check(StormLordRules.PassFront(0f) == -StormLordRules.PassReach && Math.Abs(StormLordRules.PassFront(StormLordRules.PassSweep) - StormLordRules.PassReach) < 1e-3f, "掠顶一拍扫完整条");
        Check(StormLordRules.PassHeadHalf + LordBody < LordRun * (StormLordRules.PassLock + 0.15f), "头那一条锁住以后让得开");
        Check(StormLordRules.PassTailHalf < LordRun * StormLordRules.PassTailLock, "尾巴那一条锁住以后让得开");
        Check(StormLordRules.PassWings - StormLordRules.PassHead >= 0.5f && StormLordRules.PassTail - (StormLordRules.PassWings + StormLordRules.PassSweep * 0.5f) >= LordRoll - 0.05f, "三拍分得开：滚过翼风，尾巴下来之前又滚得出一次");
        Check(StormLordRules.PassRun(0f) == 0f && Math.Abs(StormLordRules.PassRun(StormLordRules.PassSweep) - StormLordRules.PassReach * 2f) < 1e-3f && StormLordRules.PassRun(StormLordRules.PassTail - StormLordRules.PassHead) < 37f, "头压过去以后收得住，尾巴够得着");
        Check(StormLordRules.PassSpeed > 20f && StormLordRules.PassSpeed < 32f, "掠过去够快又看得清");

        Check(StormLordRules.ThrowRadius + LordBody < LordRun * (StormLordRules.ThrowSwing + StormLordRules.ThrowFlight - StormLordRules.ThrowLock), "甩件锁住落点以后走得出去");
        for (float k = 0f; k <= 1f; k += 0.02f) Check(StormLordRules.ThrowHeight(k, 7f) >= -1e-3f, "半路不扎进地里");
        Check(Math.Abs(StormLordRules.ThrowHeight(0f, 7f) - 7f) < 1e-3f && Math.Abs(StormLordRules.ThrowHeight(1f, 7f)) < 1e-3f, "从尾巴尖飞到地上");

        LordRain();

        float last = 0f;
        for (float t = 0f; t <= StormLordRules.ClawDrag + 0.01f; t += 0.02f)
        {
            float now = StormLordRules.ClawFront(t);
            Check(now >= last - 1e-4f, "爪子只往回拽");
            last = now;
        }
        Check(Math.Abs(last - StormLordRules.ClawPullLong) < 0.01f, "拽到底");
        Check(StormLordRules.ClawHits(0.5f, 0f, 0f, 1f) && !StormLordRules.ClawHits(0.5f, 3f, 0f, 1f) && !StormLordRules.ClawHits(-3f, 0f, 0f, 1f), "只扫沟里、爪子前面的人");
        Check(StormLordRules.ClawSpacing > StormLordRules.ClawHalf * 2f + LordBody, "两条沟中间站得下人");
        Check(StormLordRules.ClawRadius + LordBody * 0.5f < LordRun * (StormLordRules.ClawLock + 0.3f), "拍下来之前走得出去");
        Check(StormLordRules.ClawSecond - StormLordRules.ClawFirst >= LordRoll, "滚过第一爪，还滚得出第二爪");
        Check(StormLordRules.ClawPull - StormLordRules.ClawFirst > 1.2f, "第一只按住以后，金光亮得够久");

        Check(StormLordRules.PearlLag > StormLordRules.PearlHop, "龙拐弯时下一个落点已经定了");
        Check(StormLordRules.PearlRadius + LordBody * 0.5f < LordRun * StormLordRules.PearlHop, "珠子落下来之前走得出去");
        // 落点定死以后：接着往前跑正好撞上；0.35 秒看清再往旁边拐，躲得开
        const float react = 0.35f;
        float bite = StormLordRules.PearlRadius + LordBody * 0.5f, hop = StormLordRules.PearlHop, lead = StormLordRules.PearlLead;
        Check((hop - lead) * LordSprint < bite, "一直往前跑，跑多快都挨珠子");
        Check(Math.Sqrt((lead - react) * (lead - react) + (hop - react) * (hop - react)) * LordRun > bite, "看清落点再拐弯，躲得开珠子");
        Check(StormLordRules.PearlStep / StormLordRules.PearlHop < 15f && StormLordRules.PearlHops(0) >= 5 && StormLordRules.PearlHops(0) < StormLordRules.PearlHops(1), "追珠子追得上，后面多跳一下");

        for (float high = 0f; high <= StormLordRules.WhipLong; high += 1f)
        {
            float was = -1f;
            for (float t = 0f; t <= StormLordRules.WhipFall + StormLordRules.WhipLag; t += 0.01f)
            {
                float a = StormLordRules.WhipAngle(t, high);
                Check(a >= was - 1e-3f && a >= 0f && a <= 90.01f, "抽下来只会越倒越低");
                was = a;
            }
            Check(StormLordRules.WhipAngle(StormLordRules.WhipFall + StormLordRules.WhipLag, high) > 89.9f, "最后整条贴地");
            Check(high < 1f || StormLordRules.WhipAngle(0.2f, high) < StormLordRules.WhipAngle(0.2f, high - 1f), "越靠头倒得越晚");
        }
        Check(StormLordRules.WhipHalf + LordBody < LordRun * (StormLordRules.WhipStart - StormLordRules.WhipLock + StormLordRules.WhipFall * 0.7f), "锁住以后让得开");
        Check(StormLordRules.WhipGust(0f) == -1f && StormLordRules.WhipGust(StormLordRules.WhipVent + 0.1f) > 0f && StormLordRules.WhipGust(StormLordRules.WhipVent + 2f) == -1f, "砸实以后隔一拍起风，推远就散");
        Check(StormLordRules.WhipGustHits(3f, 10f, 3f) && StormLordRules.WhipGustHits(3f, 10f, -3f) && !StormLordRules.WhipGustHits(3f, 10f, 0.5f) && !StormLordRules.WhipGustHits(-1f, 10f, 0f), "风往两边都推，过去了就没事");
    }

    private static void LordRain()
    {
        for (int v = 1; v < 3; v++) Check(StormLordRules.RainFire(v) - StormLordRules.RainFire(v - 1) >= 1.1f, "两丛雨隔得开");
        Check(StormLordRules.RainReach >= 6f, "掩体后面那一长条都是干的，不用贴着站");
        Check(StormLordRules.RainGather + StormLordRules.RainTurn >= 1.4f && StormLordRules.RainLock >= 0.6f, "起手看得清，锁住以后还有半拍");
        // 掩体的安全条：正背后安全，两侧露出去就挨，迎着雨的一面挨
        const float half = 1.4f, deep = 1f;
        for (int a = 0; a < 360; a += 5)
        {
            double r = a * Math.PI / 180.0;
            float dx = (float)Math.Sin(r), dz = (float)Math.Cos(r), sx = dz, sz = -dx;
            Check(StormLordRules.Sheltered(90f + dx * 2f, 152f + dz * 2f, dx, dz, 90f, 152f, half, deep), "背后安全");
            Check(!StormLordRules.Sheltered(90f - dx * 2f, 152f - dz * 2f, dx, dz, 90f, 152f, half, deep), "迎雨的一面不安全");
            Check(!StormLordRules.Sheltered(90f + dx * 2f + sx * 2f, 152f + dz * 2f + sz * 2f, dx, dz, 90f, 152f, half, deep), "露到侧面不安全");
            Check(!StormLordRules.Sheltered(90f + dx * 11f, 152f + dz * 11f, dx, dz, 90f, 152f, half, deep), "离远了挡不住");
        }
        Check(StormLordRules.RainBend(0, false) == 0f && StormLordRules.RainBend(1, false) * StormLordRules.RainBend(2, false) < 0f && StormLordRules.RainBend(1, true) == -StormLordRules.RainBend(1, false), "后几丛左右换边");
        for (int v = 1; v + 1 < StormLordRules.RainVolleys(2); v++) Check(StormLordRules.RainBend(v, false) * StormLordRules.RainBend(v + 1, false) < 0f, "每一丛都换到另一边来");
        float arc = (deep + 1f) * (StormLordRules.RainBend(1, false) - StormLordRules.RainBend(2, false)) * (float)Math.PI / 180f;
        Check(arc < LordRun * StormLordRules.RainGap, "两丛之间从掩体这面绕得到那面，要走 " + arc);
    }

    /// <summary>七成血以后的四招。</summary>
    private static void LordChasers()
    {
        // 游龙：直着跑跑不过它，绕小圈它追不上，绕得回来咬到自己
        float turn = StormLordRules.ChaseSpeed / (StormLordRules.ChaseTurn * (float)Math.PI / 180f);
        Check(StormLordRules.ChaseSpeed > LordRun * 1.4f && turn > 3.5f && turn < 5.5f, "追得比你快，转弯半径 " + turn);
        Check(turn * 2f * (float)Math.PI < (30f + StormLordRules.ChaseMouth) && StormLordRules.ChaseSeconds * StormLordRules.ChaseSpeed > turn * 2f * (float)Math.PI, "一圈比身子短、比追的路短：绕得回来咬到自己");
        Check(StormLordRules.ChaseSelfNode * 1.2f > turn, "正常拐弯不会误判成咬到自己");
        Check(!StormLordRules.ChaseTurns(5f, true, 3f, 0f) && StormLordRules.ChaseTurns(5f, true, 9f, 0f) && StormLordRules.ChaseTurns(5f, false, 3f, 0f), "咬到你就直着冲过去、离远了再掉头；扑空才绕着你转");
        for (int seed = 0; seed < 24; seed++)
        {
            float aim = -0.6f + seed * 0.05f;
            int bites;
            Check(!ChaseTangles(aim, 0, out bites) && bites > 0, "站着不动：挨咬，它不会自己把自己绕倒");
            Check(!ChaseTangles(aim, 1, out bites) && bites > 0, "一条直线跑：跑不掉");
            Check(!ChaseTangles(aim, 4, out bites) && bites > 0, "只往旁边跑两步：躲不掉这一扑");
            Check(ChaseTangles(aim, seed % 2 == 0 ? 2 : 3, out bites) && bites == 0, "它扑出来那一下侧着滚开、再往里绕：它咬到自己，朝向 " + aim);
        }

        // 挂线：两次收线各自都有站得下人的空，而且第一次安全的地方第二次不一定安全
        var sx = new float[StormLordRules.Spikes + 1];
        var sz = new float[StormLordRules.Spikes + 1];
        for (int i = 0; i < StormLordRules.Spikes; i++) { sx[i] = StormLordRules.StringRing * (float)Math.Sin(i * 72 * Math.PI / 180); sz[i] = StormLordRules.StringRing * (float)Math.Cos(i * 72 * Math.PI / 180); }
        int calm = 0, all = 0, stay = 0;
        var room = new bool[2];
        for (float x = -StormLordRules.StringRing; x <= StormLordRules.StringRing; x += 0.2f)
            for (float z = -StormLordRules.StringRing; z <= StormLordRules.StringRing; z += 0.2f)
            {
                if (x * x + z * z > 25f) continue;
                all++;
                bool both = true;
                for (int pull = 0; pull < 2; pull++)
                {
                    float near = 99f;
                    int a, b;
                    for (int i = 0; i < StormLordRules.Spikes * 2; i++)
                        if (StormLordRules.StringPair(pull, i, out a, out b)) near = Math.Min(near, StormLordRules.FromSegment(x, z, sx[a], sz[a], sx[b], sz[b]));
                    if (near > StormLordRules.StringHalf + LordBody) room[pull] = true;
                    both &= near > StormLordRules.StringHalf;
                    if (pull == 0 && near > StormLordRules.StringHalf) calm++;
                }
                if (both) stay++;
            }
        Check(room[0] && room[1], "两次收线都有站得下人的空");
        Check(calm > all * 0.4f && stay < calm, "第一次安全的地方，第二次有的就不安全了：" + calm + "/" + all + " → " + stay);
        Check(StormLordRules.StringCut - StormLordRules.StringShoot - StormLordRules.StringFlight > 1.2f && StormLordRules.StringAgain >= 1.1f, "线绷紧之前看得清、走得开");

        // 影雷：垂直着跑甩得开，站着不动会被影子追上
        Check(StormLordRules.ShadeRadius + LordBody < LordRun * StormLordRules.ShadeDelay && StormLordRules.ShadeSpeed > LordRun * 1.8f, "影子追得上你，雷落之前走得出去");
        Check(StormLordRules.ShadeSpeed * StormLordRules.ShadeSeconds / StormLordRules.ShadeEvery < StormLordRules.ShadeMax, "落点的数装得下");

        // 破帆：最偏的两个洞也走得到，洞里站得下
        for (float hole = 3.4f; hole <= 6.8f; hole += 0.2f)
        {
            Check(!StormLordRules.SailCloth(-hole, -hole, hole) && !StormLordRules.SailCloth(hole, -hole, hole) && StormLordRules.SailCloth(0f, -hole, hole) && !StormLordRules.SailCloth(20f, -hole, hole), "洞里没有帆，正中有");
            Check(hole - StormLordRules.SailHole + LordBody < LordRun * (StormLordRules.SailSet + StormLordRules.SailBack / StormLordRules.SailSpeed) * 0.6f, "从正中走得到洞口");
        }
        Check(StormLordRules.SailHole > LordBody * 2f, "洞里站得下人");
        Check(StormLordRules.SailBack / StormLordRules.SailSpeed >= 1.2f, "帆升起来以后还要推一会儿才到你跟前");
    }

    /// <summary>照着真招的转弯、扑咬规矩走一遍游龙。how：0 站着，1 直跑，2 / 3 看见它扑出来 0.3 秒后往右 / 往左滚开再贴着里侧绕，4 看见它扑出来 0.25 秒后只往旁边跑。</summary>
    private static bool ChaseTangles(float aim, int how, out int bites)
    {
        const float dt = 1f / 60f;
        double f = Math.PI + aim, px = 0, pz = 0, x = 0, z = StormLordRules.ChaseFar, speed = 5, bitAt = -9, lunge = -9, side = how == 2 ? 1 : -1;
        var tx = new System.Collections.Generic.List<double>();
        var tz = new System.Collections.Generic.List<double>();
        for (int i = 400; i > 0; i--) { tx.Add(x); tz.Add(z + i * 0.1); }
        bites = 0;
        for (double t = dt; t < StormLordRules.ChaseSeconds; t += dt)
        {
            double dx = px - x, dz = pz - z, far = Math.Sqrt(dx * dx + dz * dz), ahead = (dx * Math.Sin(f) + dz * Math.Cos(f)) / Math.Max(far, 0.01);
            double mx = x + Math.Sin(f) * StormLordRules.ChaseMouth, mz = z + Math.Cos(f) * StormLordRules.ChaseMouth;
            if (t > StormLordRules.ChaseWarm && StormLordRules.ChaseLunges((float)(t - lunge), (float)Math.Sqrt((px - mx) * (px - mx) + (pz - mz) * (pz - mz)), (float)ahead)) lunge = t;
            bool lunging = t - lunge < StormLordRules.ChaseHold;
            if (StormLordRules.ChaseTurns((float)(t - lunge), bitAt > 0, (float)far, (float)ahead))
            {
                double d = Math.IEEERemainder(Math.Atan2(dx, dz) - f, Math.PI * 2), most = StormLordRules.ChaseTurn * Math.PI / 180 * dt;
                f += Math.Max(-most, Math.Min(most, d));
            }
            speed = Math.Min(lunging ? StormLordRules.ChaseDash : StormLordRules.ChaseSpeed, speed + (lunging ? 20 : 9) * dt);
            x += Math.Sin(f) * speed * dt;
            z += Math.Cos(f) * speed * dt;
            tx.Add(x);
            tz.Add(z);
            mx = x + Math.Sin(f) * StormLordRules.ChaseMouth;
            mz = z + Math.Cos(f) * StormLordRules.ChaseMouth;
            double on = t - lunge, ax = (px - x) / Math.Max(far, 0.01), az = (pz - z) / Math.Max(far, 0.01);
            bool roll = (how == 2 || how == 3) && on > 0.3 && on < 0.6;
            if (roll) { px += Math.Cos(f) * side * 10 * dt; pz -= Math.Sin(f) * side * 10 * dt; }
            else if (how == 1) { px += ax * LordRun * dt; pz += az * LordRun * dt; }
            else if (how == 4 && lunging && on > 0.25) { px += Math.Cos(f) * LordRun * dt; pz -= Math.Sin(f) * LordRun * dt; }
            else if ((how == 2 || how == 3) && lunge > 0 && !lunging) { px += (az * side * 0.9 + ax * 0.3) * LordRun * dt; pz += (-ax * side * 0.9 + az * 0.3) * LordRun * dt; }
            double bite = StormLordRules.ChaseBite, nx = x + Math.Sin(f), nz = z + Math.Cos(f);
            if (!roll && t - bitAt > 1.1 && ((px - mx) * (px - mx) + (pz - mz) * (pz - mz) < bite * bite || (px - nx) * (px - nx) + (pz - nz) * (pz - nz) < bite * bite)) { bitAt = t; bites++; }
            if (bitAt > 0 || t < StormLordRules.ChaseStun) continue;
            double run = 0;
            for (int i = tx.Count - 2; i >= 0 && run < 28; i--)
            {
                run += Math.Sqrt((tx[i] - tx[i + 1]) * (tx[i] - tx[i + 1]) + (tz[i] - tz[i + 1]) * (tz[i] - tz[i + 1]));
                if (run > StormLordRules.ChaseSelfNode * 1.2 && (tx[i] - mx) * (tx[i] - mx) + (tz[i] - mz) * (tz[i] - mz) < StormLordRules.ChaseSelf * StormLordRules.ChaseSelf) return true;
            }
        }
        return false;
    }

    /// <summary>四成血以后的两招。</summary>
    private static void LordWild()
    {
        Check(StormLordRules.FurrowHalf + 0.5f + LordBody < LordRun * (StormLordRules.FurrowAt - StormLordRules.FurrowLock + StormLordRules.FurrowSweep * 0.4f), "犁风锁住以后让得开");
        Check(StormLordRules.FurrowStay > StormLordRules.FurrowEvery * StormLordRules.FurrowRuns, "几道沟会同时在地上");
        Check(StormLordRules.FurrowEvery > StormLordRules.FurrowAt + StormLordRules.FurrowSweep, "一趟飞完才起下一趟");
        Check(Math.Abs(StormLordRules.FurrowFront(StormLordRules.FurrowSweep) - StormLordRules.FurrowReach) < 1e-3f, "一趟犁到头");
        Check(StormLordRules.DecoyHalf + LordBody < LordRun * StormLordRules.DecoyAim, "认出真身以后让得开");
        Check(StormLordRules.DecoyCircle * StormLordRules.DecoySpin < 180f && StormLordRules.DecoyCircle >= 2f, "影子转得慢，认得出哪片带金光");
        Check(Math.Abs(StormLordRules.DecoyFront(StormLordRules.DecoySweep) - StormLordRules.DecoyReach) < 1e-3f, "真身从这头穿到那头");
    }

    // 从锁定时站的位置出发，留 0.4 秒反应。以实机疼痛减速后的跑速估计最短出路。
    private static void LordWeather()
    {
        const float slowed = 3.57f;
        int flood = (int)StormLordCast.Flood, cyclone = (int)StormLordCast.Cyclone;
        Check(!LordMoves(0).Contains(flood) && !LordMoves(0).Contains(cyclone) && LordMoves(1).Contains(flood) && !LordMoves(1).Contains(cyclone)
            && LordMoves(2).Contains(cyclone), "暴洪从七成血解锁，龙卷从四成血解锁");
        Check(StormLordRules.PartOf(flood) == StormLordPart.Ridge && StormLordRules.PartOf(cyclone) == StormLordPart.Eye, "暴洪亮背，龙卷亮额眼");
        float room = StormLordRules.FloodImpact - StormLordRules.FloodLock - 0.4f;
        double across = StormLordRules.FloodAhead * Math.Sin((StormLordRules.FloodGapOffset - StormLordRules.FloodGapHalf) * Math.PI / 180);
        Check(across > LordBody && across + LordBody < slowed * room, "暴洪需要横移，看到缺口后能跑进去");
        Check(StormLordRules.CycloneFoot + LordBody <= slowed * (StormLordRules.CycloneWarn - 0.4f)
            && StormLordRules.CycloneReach + LordBody < slowed * (StormLordRules.CycloneWarn + StormLordRules.CycloneSpin - 0.4f), "龙卷锁在脚下也留得出逃生距离");
        // 风柱跟着人挪：看清以后跑得出去，停下来让龙头的那两回也算在里头
        Func<float, float> clear = speed => speed * (StormLordRules.CycloneWarn + StormLordRules.CycloneSpin - 0.4f) - StormLordRules.CycloneDrift * (StormLordRules.CycloneSpin - StormLordRules.CycloneSettle);
        Check(clear(LordRun) - LordRun * 0.8f * StormLordChain.Dashes > StormLordRules.CycloneReach, "龙卷：跑 " + clear(LordRun));
        Check(StormLordRules.CycloneDrift < LordWalk, "风柱挪得没有人快");
        // 刻意跨过整段，慢帧不能漏过玩家；同一个点在缺口里必须安全。
        float start = StormLordRules.FloodFront(-0.1f), end = StormLordRules.FloodFront(8f);
        float facing = (float)Math.Cos(StormLordRules.FloodGapOffset * Math.PI / 180);
        Check(start == StormLordRules.FloodInner && end == StormLordRules.FloodRadius
            && !StormLordRules.FloodGap(facing) && StormLordRules.FloodGap(1f)
            && StormLordRules.WaveContact(start, end, 5.5f, 5.5f, StormLordRules.FloodHalf) > 0f
            && StormLordRules.WaveContact(start, end, end + 1f, end + 1f, StormLordRules.FloodHalf) < 0f, "暴洪前沿不能漏判、越过外沿或扫到缺口内");
        float rim = StormLordRules.CycloneShock(StormLordRules.CycloneBurst);
        Check(StormLordRules.CycloneShock(0f) == 0f && rim == StormLordRules.CycloneReach
            && StormLordRules.CycloneContact(0f, rim, rim / 2f, rim / 2f) > 0f && StormLordRules.CycloneContact(0f, rim, rim + 0.1f, rim + 0.1f) < 0f
            && StormLordRules.CycloneContact(rim - 1f, rim, 0f, 0f) < 0f, "余风不漏掉中段，不伤外圈和已过的位置");
        float floodAt = StormLordRules.WaveContact(5f, 8.15f, 5.9f, 4.1f, StormLordRules.FloodHalf);
        float windAt = StormLordRules.CycloneContact(5f, 7.02f, 5.6f, 4.36f);
        Check(floodAt > 0f && floodAt < 1f && windAt > 0f && windAt < 1f, "帧间跑入已越过的区域也应在波面相交");
        Check(StormLordRules.CycloneContact(5f, 7.02f, 5f, 4.36f) < 0f, "翻滚后已经离开风圈不补判");
    }

    private static void LordEye()
    {
        Check(StormLordRules.EyeRise >= 1.5f && StormLordRules.EyeShut >= LordBody * 3f, "升月亮的时候来得及抬头找，最后那一小圈站得下人");
        Check(StormLordRules.EyeHold >= 1f && StormLordRules.EyeHold <= 1.8f && StormLordRules.EyeFall >= 0.2f && StormLordRules.EyeFall <= 0.35f, "前摇和判定在必杀的口径里");
        Check(StormLordRules.EyeAway > StormLordRules.EyeShut + 0.6f && StormLordRules.EyeAway - StormLordRules.EyeShut < LordRun * (StormLordRules.EyeFallAt - 0.9f), "站着不动要没命，看清以后跑得进月光");
        float last = StormLordRules.EyeRadius(0f);
        Check(last == StormLordRules.EyeOpen, "升起来的时候是六米");
        for (float t = 0f; t <= StormLordRules.EyeTotal; t += 0.02f)
        {
            float r = StormLordRules.EyeRadius(t);
            Check(r <= last + 1e-4f && r >= StormLordRules.EyeShut - 1e-4f, "月光只会越缩越小");
            last = r;
        }
        Check(Math.Abs(last - StormLordRules.EyeShut) < 1e-3f, "最后剩 1.6 米");
        float mid = StormLordRules.EyeFallAt + 0.1f;
        Check(!StormLordRules.EyeKills(mid, StormLordRules.EyeShut) && StormLordRules.EyeKills(mid, StormLordRules.EyeShut + 1f), "圈里活、圈外没命");
        Check(!StormLordRules.EyeKills(StormLordRules.EyeFallAt - 0.05f, 9f) && !StormLordRules.EyeKills(StormLordRules.EyeTotal + 0.05f, 9f), "只有闭上那一下算");
    }

    /// <summary>九折：没有一处站着不动能躲过五道；在缝里蹭半步也不行；照着先后跑起来，总有一条走得通的路。</summary>
    private static void LordNine()
    {
        Check(StormLordRules.NineSweep >= 0.2f && StormLordRules.NineSweep <= 0.35f && StormLordRules.NineFirst > 3f, "判定掐得准能滚过去，前面五道看得完");
        const float grid = 0.2f;
        const int n = 33;
        var angle = new float[StormLordRules.Folds];
        var offset = new float[StormLordRules.Folds];
        // 一道停下到下一道打过来之间真能挪的时间；跑得动的是不负重的主角，半步是只在缝里蹭一蹭
        float free = StormLordRules.NineEvery - StormLordRules.NineSweep;
        Check(StormLordRules.NineEvery <= 0.7f && free <= 0.45f, "一道接一道不给喘气：每一拍都得真跑");
        // 实机持 AK 的起跑加速度为 70 m/s²。按静止起跑计，不能把位移向上取整到下一格。
        const float acceleration = 70f;
        float run = LordRun * (free - LordRun / (2f * acceleration)) / grid;
        int lazy = 0;
        const int seeds = 120;
        for (int seed = 0; seed < seeds; seed++)
        {
            StormLordRules.NineLines(seed, angle, offset);
            int still = 0;
            for (int x = -n; x <= n; x++)
                for (int z = -n; z <= n; z++)
                {
                    bool alive = true;
                    for (int i = 0; i < StormLordRules.Folds && alive; i++) alive = !StormLordRules.NineKills(x * grid, z * grid, angle[i], offset[i]);
                    if (alive) still++;
                }
            Check(still * grid * grid < 0.3f, "九折里找得到站着不动的地方，种子 " + seed + "，" + still * grid * grid + " 平方米");
            int dead;
            Check(NineWalk(angle, offset, grid, n, run, out dead), "九折跑着也走不出来，种子 " + seed + " 第 " + dead + " 道");
            if (NineWalk(angle, offset, grid, n, 0.3f / grid, out dead)) lazy++;
        }
        Check(lazy < seeds / 5, "只在缝里蹭半步就能躲过去的太多了：" + lazy + "/" + seeds);
    }

    /// <summary>五道按次序打过来，每两道之间最多挪 reach 格，走不走得出来。</summary>
    private static bool NineWalk(float[] angle, float[] offset, float grid, int n, float reach, out int dead)
    {
        int steps = (int)reach;
        bool[,] now = null;
        for (dead = 1; dead <= StormLordRules.Folds; dead++)
        {
            var next = new bool[n * 2 + 1, n * 2 + 1];
            bool any = false;
            for (int x = -n; x <= n; x++)
                for (int z = -n; z <= n; z++)
                {
                    if (StormLordRules.NineKills(x * grid, z * grid, angle[dead - 1], offset[dead - 1])) continue;
                    bool from = now == null;
                    for (int a = -steps; a <= steps && !from; a++)
                        for (int b = -steps; b <= steps && !from; b++)
                            if (a * a + b * b <= reach * reach && Math.Abs(x + a) <= n && Math.Abs(z + b) <= n) from = now[x + a + n, z + b + n];
                    next[x + n, z + n] = from;
                    any |= from;
                }
            if (!any) return false;
            now = next;
        }
        return true;
    }

    // ---------------- 连携（StormLordChain）：每一组都留得出活路，偷懒的都会挨 ----------------

    private static System.Collections.Generic.HashSet<int> LordMoves(int phase)
    {
        var moves = new System.Collections.Generic.HashSet<int>();
        foreach (int[] set in StormLordChain.Sets(phase)) moves.UnionWith(set);
        return moves;
    }

    private static void LordChains()
    {
        const int pass = (int)StormLordCast.Pass, thrown = (int)StormLordCast.Throw, rain = (int)StormLordCast.Rain, claw = (int)StormLordCast.Claw, pearl = (int)StormLordCast.Pearl,
            whip = (int)StormLordCast.Whip, strings = (int)StormLordCast.Strings, shade = (int)StormLordCast.Shade, sail = (int)StormLordCast.Sail;
        Check(StormLordChain.Opening[0][0] == pass && StormLordChain.Opening[1][0] == thrown && StormLordChain.Opening[1][1] == rain, "开场先掠顶亮相，甩一件下来，再下雨");
        for (int phase = 0; phase < 3; phase++)
        {
            int[][] sets = StormLordChain.Sets(phase);
            Check(StormLordChain.Bag(phase).Length == sets.Length, "一组不落地进袋子");
            int single = 0;
            foreach (int[] set in sets)
            {
                if (set.Length == 1) single++;
                for (int i = 0; i < set.Length; i++) Check(set[i] < StormLordRules.Common && Array.IndexOf(set, set[i]) == i, "一组里没有必杀，也没有重复");
                for (int near = 0; near <= StormLordRules.MaxDebris; near++)
                {
                    int[] fit = StormLordChain.Fit(set, near);
                    Check(fit.Length > 0 && StormLordRules.CanCast(fit[0], near) && Array.IndexOf(fit, set[set.Length - 1]) >= 0, "照场上的大件改完，头一招放得出、最后一招还在");
                    int at = Array.IndexOf(fit, rain);
                    Check(at < 0 || near > 0 || at > 0 && fit[at - 1] == thrown, "没有地方躲就先甩一件再下雨");
                }
            }
            Check(single <= phase, "绝大多数都是几招连着放");
            for (int last = -1; last < StormLordRules.Casts; last++) Check(Array.FindAll(sets, set => StormLordChain.Follows(set, last)).Length >= 2, "上一组不管收在哪一招，都还有两组可接");

            // 让出身子的时候前一招还没演完，才叫咬在一起
            Check(StormLordChain.Handoff(thrown, pass, phase) < StormLordRules.ThrowSwing + StormLordRules.ThrowFlight, "大件还在天上就掉头");
            Check(StormLordChain.Handoff(pearl, claw, phase) < StormLordRules.PearlLand(StormLordRules.PearlHops(phase) - 3), "珠子还要跳好几下，爪子就来了");
            Check(StormLordChain.RainLead(phase) + 2 == StormLordRules.RainVolleys(phase) && StormLordChain.Handoff(rain, whip, phase) > StormLordRules.RainFire(StormLordChain.RainLead(phase) - 1), "先落完几丛才起鞭，留两丛给它");
        }
        Check(StormLordChain.Handoff(strings, claw, 1) < StormLordRules.StringCut && StormLordChain.Handoff(shade, sail, 1) < StormLordRules.ShadeRise + StormLordRules.ShadeSeconds, "线还没割，爪子已经在路上；影子没追完就去张帆");
        Check(float.IsPositiveInfinity(StormLordChain.Handoff(whip, (int)StormLordCast.Chase, 1)) && float.IsPositiveInfinity(StormLordChain.Handoff(pearl, -1, 1)), "没写咬合的放完再接");

        // 抽鞭 + 最后一丛雨：先放过沟里的风，再贴回身子背后
        Check(StormLordChain.RainLast - (StormLordRules.WhipVent + StormLordChain.DamReach / StormLordRules.WhipVentSpeed) >= 0.4f, "风推过去以后来得及贴回身子边上");
        Check(StormLordRules.WhipLie >= StormLordChain.RainLast + StormLordRules.RainFlight && StormLordChain.RainLast > StormLordRules.RainLock + 0.35f, "雨落完身子才起来，锁死之前看得见");
        for (int a = 0; a < 360; a += 30)
        {
            double r = a * Math.PI / 180;
            float lx = (float)Math.Sin(r), lz = (float)Math.Cos(r), sx = lz, sz = -lx;   // 身子朝 l 躺，雨往 s 那边扫
            Func<float, float, bool> dry = (along, across) => StormLordChain.Dammed(4f + lx * along + sx * across, 9f + lz * along + sz * across, sx, sz, 4f, 9f, lx, lz);
            Check(dry(10f, 2f) && dry(10f, StormLordChain.DamReach - 0.1f), "贴在身子背后淋不着");
            Check(!dry(10f, -2f) && !dry(10f, StormLordChain.DamReach + 0.5f) && !dry(StormLordRules.WhipLong + 4f, 2f), "站错了边、离远了、过了头都会淋着");
        }

        // 影雷 + 破帆：近的洞被雷占住，远的那个走得到
        for (float hole = 3.4f; hole <= 6.8f; hole += 0.2f)
        {
            Check(StormLordChain.RodRight(1f, -hole, hole) && !StormLordChain.RodRight(-1f, -hole, hole), "雷占离人近的那个洞");
            Check(hole - StormLordRules.SailHole + LordBody + LordRun * StormLordChain.RodAt < LordRun * (StormLordChain.SailAt(0f) - StormLordChain.RodAt - 0.35f), "看见雷往哪落，另一个洞还走得到");
        }
        Check(StormLordChain.RodStep < StormLordRules.ShadeRadius * 2f && StormLordChain.SailAt(-(StormLordChain.Rods - 1) * 0.5f * StormLordChain.RodStep) > StormLordChain.RodAt + StormLordRules.ShadeDelay, "雷连成一条不留缝，最早那道也看得清");
        Check(StormLordChain.SailAt(5f) - StormLordChain.SailAt(0f) - 5f / StormLordRules.SailSpeed < 1e-3f, "帆推到哪雷劈到哪");
    }

    private const float LordCell = 0.25f, LordTick = 0.1f;

    /// <summary>
    /// 从 (sx, sz) 出发，前 react 秒站着不动，此后随便走、最多翻滚一次，撑到 until 秒有没有活路。hit(t0, t1, x, z) 是这一拍里这一处挨不挨打。
    /// </summary>
    private static bool LordWay(float until, float sx, float sz, float reach, bool roll, Func<float, float, float, float, bool> hit, float react = 0.35f)
    {
        int n = (int)(reach / LordCell), w = 2 * n + 1, step = (int)Math.Round(LordRun * LordTick / LordCell), last = (int)Math.Ceiling(until / LordTick), roll5 = 5;
        var at = new bool[2][,,];
        for (int u = 0; u < 2; u++) at[u] = new bool[last + roll5 + 2, w, w];
        at[0][0, n + (int)Math.Round(sx / LordCell), n + (int)Math.Round(sz / LordCell)] = true;
        for (int s = 0; s < last; s++)
        {
            int far = s * LordTick < react ? 0 : step;
            for (int x = 0; x < w; x++) for (int z = 0; z < w; z++)
            {
                bool fresh = at[0][s, x, z], used = at[1][s, x, z];
                if (!fresh && !used) continue;
                for (int a = -far; a <= far; a++) for (int b = -far; b <= far; b++)
                {
                    int i = x + a, j = z + b;
                    if (a * a + b * b > far * far || i < 0 || j < 0 || i >= w || j >= w) continue;
                    if (fresh && at[0][s + 1, i, j] && (!used || at[1][s + 1, i, j])) continue;
                    if (hit(s * LordTick, (s + 1) * LordTick, (i - n) * LordCell, (j - n) * LordCell)) continue;
                    at[0][s + 1, i, j] |= fresh;
                    at[1][s + 1, i, j] |= used;
                }
                if (!roll || !fresh || far == 0) continue;
                for (int a = -17; a <= 17; a++) for (int b = -17; b <= 17; b++)
                {
                    int d = a * a + b * b, i = x + a, j = z + b;
                    if (d >= 225 && d <= 296 && i >= 0 && j >= 0 && i < w && j < w) at[1][s + roll5, i, j] = true;
                }
            }
        }
        for (int x = 0; x < w; x++) for (int z = 0; z < w; z++) if (at[0][last, x, z] || at[1][last, x, z]) return true;
        return false;
    }

    /// <summary>暴洪整套：第一圈、从缺口撞进来（道偏离缺口 aim 度）、第二圈。t 从锁住缺口算，缺口朝 +z。</summary>
    private static bool FloodHits(float t0, float t1, float x, float z, float aim)
    {
        const float first = StormLordRules.FloodImpact - StormLordRules.FloodLock, again = first + StormLordChain.AgainAt;
        float r = (float)Math.Sqrt(x * x + z * z);
        bool open = StormLordRules.FloodGap(r > 0.01f ? z / r : 1f);
        for (int k = 0; k < 2; k++)
        {
            float at = k == 0 ? first : again;
            if (t0 <= at && at < t1 && r <= StormLordRules.FloodInner) return true;
            float a = StormLordRules.FloodFront(t0 - at), b = StormLordRules.FloodFront(t1 - at);
            if (t1 > at && a < StormLordRules.FloodRadius && !open && r >= a - StormLordRules.FloodHalf && r <= b + StormLordRules.FloodHalf) return true;
        }
        float rush = first + StormLordChain.RushAt, over = StormLordChain.RushFar / StormLordChain.RushSpeed;
        double turn = aim / StormLordChain.Degrees;
        float along = (float)(x * Math.Sin(turn) + z * Math.Cos(turn)), across = (float)(x * Math.Cos(turn) - z * Math.Sin(turn));
        return t1 > rush && t0 < rush + over
            && StormLordRules.Swept(StormLordChain.RushFar - along, across, StormLordChain.RushHalf, StormLordChain.RushFar - StormLordChain.RushFront(t0 - first) - 1.2f, StormLordChain.RushFar - StormLordChain.RushFront(t1 - first));
    }

    private const float FloodAimed = StormLordRules.FloodImpact - StormLordRules.FloodLock + StormLordChain.RushWarn;

    private static int FloodRun(float until, Func<float, float[]> where)
    {
        int hits = 0;
        float sore = -9f;
        // 道亮起来那一刻，照人当时的位置和速度瞄
        float[] here = where(FloodAimed), next = where(FloodAimed + 0.02f);
        float lead = StormLordChain.RushLead / 0.02f, aim = StormLordChain.RushAim(here[1] + (next[1] - here[1]) * lead, here[0] + (next[0] - here[0]) * lead);
        for (float t = 0f; t < until; t += 0.02f)
        {
            float[] p = where(t);
            if (t - sore < StormLordRules.Spare || !FloodHits(t, t + 0.02f, p[0], p[1], aim)) continue;
            hits++;
            sore = t;
        }
        return hits;
    }

    private static void LordFloodWay()
    {
        const float end = StormLordRules.FloodImpact - StormLordRules.FloodLock + StormLordChain.AgainAt + 1.9f;
        double off = StormLordRules.FloodGapOffset * Math.PI / 180;
        float sx = StormLordRules.FloodAhead * (float)Math.Sin(off), sz = StormLordRules.FloodAhead * (float)Math.Cos(off);
        // 看清缺口就跑进去站住；道亮起来那一刻从这里接着找路
        const float inside = 6.5f;
        Func<float, float[]> enter = t =>
        {
            float k = Math.Min(1f, Math.Max(0f, t - 0.35f) * LordRun / (float)Math.Sqrt(sx * sx + (inside - sz) * (inside - sz)));
            return new[] { sx * (1f - k), sz + (inside - sz) * k };
        };
        Check(FloodRun(FloodAimed, enter) == 0 && enter(FloodAimed)[0] == 0f, "暴洪：看清缺口再跑，第一圈浪过来之前进得去");
        Check(LordWay(end - FloodAimed, 0f, inside, 27f, false, (t0, t1, x, z) => FloodHits(t0 + FloodAimed, t1 + FloodAimed, x, z, 0f)), "暴洪：让过龙头、再回缺口，不用滚也走得通");
        Check(FloodRun(end, t => new[] { sx, sz }) >= 2, "暴洪：站着不动挨两下");
        Check(FloodRun(end, t => t < 1.2f ? new[] { sx * (1f - t / 1.2f), sz } : new[] { 0f, sz + 1f }) == 1, "暴洪：躲在缺口里不动会被撞");
        int free = 0, tried = 0;
        for (float speed = LordWalk; speed <= LordSprint + 0.01f; speed += 0.1f)
            for (int a = 0; a < 360; a += 5)
            {
                float dx = (float)Math.Sin(a * Math.PI / 180), dz = (float)Math.Cos(a * Math.PI / 180);
                tried++;
                if (FloodRun(end, t => new[] { sx + dx * speed * Math.Max(0f, t - 0.35f), sz + dz * speed * Math.Max(0f, t - 0.35f) }) == 0) free++;
            }
        Check(free * 50 <= tried, "暴洪：往一个方向一直跑，一百回最多溜掉两回：" + free + "/" + tried);
        Check(StormLordChain.RushWarn + 0.35f < StormLordChain.RushAt && (StormLordChain.RushAt - StormLordChain.RushWarn - 0.35f) * LordRun + LordRun * 0.3f > StormLordChain.RushHalf + LordBody, "看见那条道亮起来，让得开");
        Check(StormLordChain.AgainAt > StormLordChain.RushAt + StormLordChain.RushFar / StormLordChain.RushSpeed + 0.35f, "龙头过去以后还来得及回缺口");
        Check(StormLordRules.FloodRadius / StormLordRules.FloodSpeed < StormLordChain.AgainAt, "第一圈散了才起第二圈");
    }

    /// <summary>龙卷里照规矩走一遍。how：0 站着，1 一直背着风柱跑，2 听见钟响 0.35 秒后收住脚、等龙头过去再跑。返回被龙头撞几次；swept 是被风柱卷进去或者炸到了没有。</summary>
    private static int CycloneRun(int how, float speed, out bool swept)
    {
        const float dt = 0.01f, release = StormLordRules.CycloneWarn + StormLordRules.CycloneSpin;
        double cx = 0, cz = 0, px = 0, pz = 0.3, vx = 0, vz = 0;
        var aim = new double[4];
        int hits = 0, taken = -1;
        swept = false;
        for (float t = 0f; t < release + StormLordRules.CycloneBurst; t += dt)
        {
            double ox = px - cx, oz = pz - cz, far = Math.Sqrt(ox * ox + oz * oz);
            bool wait = false;
            for (int i = 0; i < StormLordChain.Dashes; i++)
            {
                float since = t - StormLordChain.DashAt(i);
                if (how == 2 && since > 0.35f - StormLordChain.DashLock && since < StormLordChain.DashSweep * 0.7f) wait = true;
                if (since < -StormLordChain.DashLock)
                {
                    if (since < -StormLordChain.DashAim) continue;
                    aim[0] = px + vx * StormLordChain.DashLead;
                    aim[1] = pz + vz * StormLordChain.DashLead;
                    double d = Math.Sqrt((aim[0] - cx) * (aim[0] - cx) + (aim[1] - cz) * (aim[1] - cz));
                    aim[2] = (aim[1] - cz) / d;
                    aim[3] = -(aim[0] - cx) / d;
                }
                else if (since >= 0f && since < StormLordChain.DashSweep && taken != i)
                {
                    double qx = px - aim[0], qz = pz - aim[1];
                    if (!StormLordRules.Swept((float)(qx * aim[2] + qz * aim[3]), (float)(qx * aim[3] - qz * aim[2]), StormLordChain.DashHalf, StormLordChain.DashFront(since - dt) - 1.2f, StormLordChain.DashFront(since))) continue;
                    taken = i;
                    hits++;
                }
            }
            bool go = how > 0 && t > 0.4f && !wait;
            vx = go ? ox / far * speed : 0;
            vz = go ? oz / far * speed : 0;
            px += vx * dt;
            pz += vz * dt;
            if (t > StormLordRules.CycloneWarn && t < release - StormLordRules.CycloneSettle && far > 0.05)
            {
                cx += ox / far * StormLordRules.CycloneDrift * dt;
                cz += oz / far * StormLordRules.CycloneDrift * dt;
            }
            if (t >= StormLordRules.CycloneWarn && t < release && far <= StormLordRules.CycloneFoot + LordBody || t >= release && far <= StormLordRules.CycloneReach) swept = true;
        }
        return hits;
    }

    private static void LordCycloneWay()
    {
        bool swept;
        CycloneRun(0, 0f, out swept);
        Check(swept, "龙卷：站着不动会被卷进去");
        for (float speed = LordWalk; speed <= LordSprint + 0.01f; speed += 0.1f)
            Check(CycloneRun(1, speed, out swept) == StormLordChain.Dashes, "龙卷：每秒 " + speed + " 米一直跑，每一趟都该撞上");
        for (float speed = LordRun; speed <= LordSprint + 0.01f; speed += 0.1f)
            Check(CycloneRun(2, speed, out swept) == 0 && !swept, "龙卷：每秒 " + speed + " 米跑，听见钟响收住脚，让得过龙头也不被风柱追上");
        Check(StormLordChain.DashAt(0) - StormLordChain.DashAim > StormLordRules.CycloneWarn && StormLordChain.DashEvery > StormLordChain.DashAim + StormLordChain.DashSweep, "一趟过去才瞄下一趟");
        Check(StormLordChain.DashAt(StormLordChain.Dashes - 1) + StormLordChain.DashSweep < StormLordRules.CycloneWarn + StormLordRules.CycloneSpin, "截完了风柱才炸");
    }

    /// <summary>挂线 + 双爪：第一刀割完、爪子锁在脚下、第二刀的线已经亮着。光跑出不去，滚一次就出得去。</summary>
    private static void LordStringsWay()
    {
        const float claw = StormLordChain.StringHand + StormLordRules.ClawFirst, cut = StormLordRules.StringCut + StormLordRules.StringAgain, from = StormLordRules.StringCut + 0.14f;
        var x = new float[StormLordRules.Spikes + 1];
        var z = new float[x.Length];
        for (int i = 0; i < StormLordRules.Spikes; i++)
        {
            x[i] = StormLordRules.StringRing * (float)Math.Sin(i * Math.PI * 2 / StormLordRules.Spikes);
            z[i] = StormLordRules.StringRing * (float)Math.Cos(i * Math.PI * 2 / StormLordRules.Spikes);
        }
        Func<int, float, float, float> off = (pull, px, pz) =>
        {
            float near = 99f;
            int a, b;
            for (int i = 0; i < StormLordRules.Spikes * 2; i++) if (StormLordRules.StringPair(pull, i, out a, out b)) near = Math.Min(near, StormLordRules.FromSegment(px, pz, x[a], z[a], x[b], z[b]));
            return near;
        };
        var random = new Random(7);
        int run = 0, rolled = 0, all = 0;
        while (all < 12)
        {
            float px = (float)random.NextDouble() * 9f - 4.5f, pz = (float)random.NextDouble() * 9f - 4.5f;
            if (px * px + pz * pz > 21f || off(0, px, pz) < 0.75f) continue;
            all++;
            Func<float, float, float, float, bool> hit = (t0, t1, qx, qz) =>
            {
                t0 += from;
                t1 += from;
                if (t0 <= claw && claw < t1 && (qx - px) * (qx - px) + (qz - pz) * (qz - pz) <= (StormLordRules.ClawRadius + LordBody * 0.5f) * (StormLordRules.ClawRadius + LordBody * 0.5f)) return true;
                return t1 >= cut && t0 <= cut + 0.14f && off(1, qx, qz) <= StormLordRules.StringHalf;
            };
            if (LordWay(cut + 0.2f - from, px, pz, 9f, false, hit)) run++;
            if (LordWay(cut + 0.2f - from, px, pz, 9f, true, hit)) rolled++;
        }
        Check(rolled == all, "挂线接双爪：会滚就有路，" + rolled + "/" + all);
        Check(run * 4 <= all, "挂线接双爪：光跑多半出不去，" + run + "/" + all);
    }
}
