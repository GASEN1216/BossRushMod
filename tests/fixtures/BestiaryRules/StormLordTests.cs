using System;
using BossRush;

// 岚君的判据（Integration/BossSignature/Storm/StormLordRules.cs，纯函数）：
// 几匣打死它、几下打死你、十四招各在哪一段出、每招都留得出活路、九折站着不动没命而照着先后走一定走得出来。
internal static partial class Program
{
    /// <summary>主角跑多快（米每秒）：官方不负重时约 5–6，活路按慢的算。</summary>
    private const float LordRun = 5f, LordBody = StormBossRules.Body;

    private static void StormLordTests()
    {
        LordNumbers();
        LordPrize();
        LordPhases();
        LordLine();
        LordOpeners();
        LordChasers();
        LordWild();
        LordEye();
        LordNine();
    }

    private static void LordNumbers()
    {
        Check(StormLordRules.Health / 5000f == 4f, "第四阶装备（一匣 5000）四匣打死岚君");
        Check(StormLordRules.TailDamage > StormLordRules.Damage && StormLordRules.WindDamage < StormLordRules.Damage && StormLordRules.TrenchDamage < StormLordRules.WindDamage, "尾巴最疼，风轻，风沟是磨的");
        Check(StormLordRules.DownSeconds == 6f && StormLordRules.EyeFactor == 1.5f && StormLordRules.StareSeconds == 3f, "摔下来躺六秒，打头多疼一半，纸月亮愣三秒");
        Check(StormLordRules.Casts == 14 && StormLordRules.Common == 12 && (int)StormLordCast.Nine == StormLordRules.Casts - 1 && (int)StormLordCast.Eye == StormLordRules.Common, "十四招：十二个普通招在前，两个必杀在后");
        var lit = new int[3];
        for (int i = 0; i < StormLordRules.Casts; i++) if (StormLordRules.PartOf(i) != StormLordPart.None) lit[(int)StormLordRules.PartOf(i)]++;
        Check(lit[(int)StormLordPart.Ridge] == 3 && lit[(int)StormLordPart.Eye] == 3 && lit[(int)StormLordPart.Claw] == 1, "背脊、额眼各亮三招，爪子一招");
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
        Check(StormLordRules.Bag(0).Length == 6 && StormLordRules.Bag(1).Length == 10 && StormLordRules.Bag(2).Length == 12, "越打招越多：六、十、十二");
        for (int phase = 0; phase < 3; phase++)
        {
            int[] bag = StormLordRules.Bag(phase);
            for (int i = 0; i < bag.Length; i++) Check(bag[i] < StormLordRules.Common && (i == 0 || bag[i] > bag[i - 1]), "袋子里没有必杀，也没有重复");
        }
        Check(StormLordRules.Opening[0] == (int)StormLordCast.Pass && StormLordRules.Opening[1] == (int)StormLordCast.Throw && StormLordRules.Opening[2] == (int)StormLordCast.Rain, "开场先掠顶亮相，甩一件下来，再下雨");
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
        Check(StormLordRules.PassWings - StormLordRules.PassHead >= 0.5f && StormLordRules.PassTail - StormLordRules.PassWings >= 0.8f, "三拍分得开，滚完一次还滚得出第二次");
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
        Check(StormLordRules.ClawPull - StormLordRules.ClawFirst > 1.2f, "第一只按住以后，金光亮得够久");

        Check(StormLordRules.PearlLag > StormLordRules.PearlHop, "龙拐弯时下一个落点已经定了");
        Check(StormLordRules.PearlRadius + LordBody * 0.5f < LordRun * StormLordRules.PearlHop, "珠子落下来之前走得出去");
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
        Check(StormLordRules.RainBend(0, false) == 0f && StormLordRules.RainBend(1, false) * StormLordRules.RainBend(2, false) < 0f && StormLordRules.RainBend(1, true) == -StormLordRules.RainBend(1, false), "后两丛左右换边");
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
        Check(StormLordRules.FurrowStay > StormLordRules.FurrowEvery * StormLordRules.FurrowRuns, "三道沟会同时在地上");
        Check(StormLordRules.FurrowEvery > StormLordRules.FurrowAt + StormLordRules.FurrowSweep, "一趟飞完才起下一趟");
        Check(Math.Abs(StormLordRules.FurrowFront(StormLordRules.FurrowSweep) - StormLordRules.FurrowReach) < 1e-3f, "一趟犁到头");
        Check(StormLordRules.DecoyHalf + LordBody < LordRun * StormLordRules.DecoyAim, "认出真身以后让得开");
        Check(StormLordRules.DecoyCircle * StormLordRules.DecoySpin < 180f && StormLordRules.DecoyCircle >= 2f, "影子转得慢，认得出哪片带金光");
        Check(Math.Abs(StormLordRules.DecoyFront(StormLordRules.DecoySweep) - StormLordRules.DecoyReach) < 1e-3f, "真身从这头穿到那头");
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
        Check(Math.Abs(last - StormLordRules.EyeShut) < 1e-3f, "最后剩 1.8 米");
        float mid = StormLordRules.EyeFallAt + 0.1f;
        Check(!StormLordRules.EyeKills(mid, StormLordRules.EyeShut) && StormLordRules.EyeKills(mid, StormLordRules.EyeShut + 1f), "圈里活、圈外没命");
        Check(!StormLordRules.EyeKills(StormLordRules.EyeFallAt - 0.05f, 9f) && !StormLordRules.EyeKills(StormLordRules.EyeTotal + 0.05f, 9f), "只有闭上那一下算");
    }

    /// <summary>九折：没有一处站着不动能躲过五道；在缝里蹭半步也不行；照着先后跑起来，总有一条走得通的路。</summary>
    private static void LordNine()
    {
        Check(StormLordRules.NineSweep >= 0.2f && StormLordRules.NineSweep <= 0.35f && StormLordRules.NineFirst > 3f, "判定掐得准能滚过去，前面五道看得完");
        const float grid = 0.3f;
        const int n = 23;
        var angle = new float[StormLordRules.Folds];
        var offset = new float[StormLordRules.Folds];
        // 一道停下到下一道打过来之间真能挪的时间；跑得动的是不负重的主角，半步是只在缝里蹭一蹭
        float free = StormLordRules.NineEvery - StormLordRules.NineSweep;
        Check(StormLordRules.NineEvery <= 0.7f && free <= 0.45f, "一道接一道不给喘气：每一拍都得真跑");
        int run = (int)Math.Round(5.6f * free / grid), lazy = 0;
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
            if (NineWalk(angle, offset, grid, n, 1, out dead)) lazy++;
        }
        Check(lazy < seeds / 5, "只在缝里蹭半步就能躲过去的太多了：" + lazy + "/" + seeds);
    }

    /// <summary>五道按次序打过来，每两道之间最多挪 reach 格，走不走得出来。</summary>
    private static bool NineWalk(float[] angle, float[] offset, float grid, int n, int reach, out int dead)
    {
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
                    for (int a = -reach; a <= reach && !from; a++)
                        for (int b = -reach; b <= reach && !from; b++)
                            if (a * a + b * b <= reach * reach && Math.Abs(x + a) <= n && Math.Abs(z + b) <= n) from = now[x + a + n, z + b + n];
                    next[x + n, z + n] = from;
                    any |= from;
                }
            if (!any) return false;
            now = next;
        }
        return true;
    }
}
