using System;
using BossRush;

// 三只岚使的判据（Integration/BossSignature/Storm/StormEnvoyRules.cs，纯函数）：
// 几匣打死它、几下打死你；每招两头都证：站着不动躲不过，照正确的办法一定躲得过，方向锁死以后至少留三成半秒。
internal static partial class Program
{
    private const float EnvoyRun = 5f, EnvoyBody = StormBossRules.Body, EnvoyReact = 0.35f;

    private static void StormEnvoyTests()
    {
        EnvoyNumbers();
        EnvoyAnchor();
        EnvoyDerail();
        EnvoyLongsail();
        EnvoyComing();
    }

    private static void EnvoyNumbers()
    {
        Check(StormEnvoyRules.Health < StormLordRules.Health && StormEnvoyRules.Health / 5000f == 3.5f, "一匣 5000 三匣半打死岚使，比岚君薄");
        Check(StormEnvoyRules.Damage >= StormLordRules.Damage && StormEnvoyRules.Damage < StormLordRules.TailDamage && StormEnvoyRules.Light * 2f == StormEnvoyRules.Damage && StormEnvoyRules.Burn < StormEnvoyRules.Light, "和岚君的普通招一样重，没有它的尾巴重；蹭着减半，火是磨的");
        Check(StormEnvoyRules.BreakDamage * 4f <= StormEnvoyRules.Health && StormEnvoyRules.DownSeconds >= 3f, "断招的门槛够低，倒得够久");
        Check(StormEnvoyRules.Gap(1f) > StormEnvoyRules.Gap(0.4f) && StormEnvoyRules.Gap(0.1f) >= 0.8f, "半血后更急，但总有喘气的空");
        Check(StormEnvoyRules.Ids.Length == StormEnvoyRules.Count && StormEnvoyRules.Casts == StormEnvoyRules.Common + 1 && StormEnvoyRules.Ultimate == StormEnvoyRules.Common, "三只，各三个普通招一个必杀");
        Check(StormEnvoyRules.WakeRange < StormEnvoyRules.LeaveRange - 10f && StormEnvoyRules.Roam < StormEnvoyRules.LeaveRange, "走进去才醒，出了场子才歇");
    }

    private static void EnvoyAnchor()
    {
        // 甩钩：直直飞，锁死以后往旁边让得开；站着必中
        float dodge = StormEnvoyRules.HookLock + 6f / StormEnvoyRules.HookLong * StormEnvoyRules.HookFlight;
        Check(dodge >= EnvoyReact && StormEnvoyRules.HookHalf + EnvoyBody * 0.5f < EnvoyRun * dodge, "六米外看见锁定再走也让得开钩子");
        Check(StormEnvoyRules.HookFront(StormEnvoyRules.HookFlight) == StormEnvoyRules.HookLong && StormEnvoyRules.HookFront(0f) == 0f, "钩子飞满十四米");
        Check(StormLordRules.Swept(6f, 0f, StormEnvoyRules.HookHalf, StormEnvoyRules.HookFront(0.1f), StormEnvoyRules.HookFront(0.2f)), "站着不动会被钩到");
        Check(StormEnvoyRules.HookSmash >= EnvoyReact && StormEnvoyRules.HookKeep < StormEnvoyRules.HookSmashRadius, "被拽过来还有工夫滚，不滚就再挨一下");
        Check(EnvoyRun * (StormEnvoyRules.HookSmash - 0.1f) + StormEnvoyRules.HookKeep > StormEnvoyRules.HookSmashRadius + EnvoyBody * 0.5f, "被拽到跟前，转身就跑也跑得出去");

        // 砸船：站着、慢走都不行，锁死后全速跑或者翻滚出得去
        float slam = StormEnvoyRules.SlamLock + StormEnvoyRules.SlamFall;
        Check(slam >= EnvoyReact, "落点锁死到砸下来留得出反应");
        Check(EnvoyRun * 0.45f * slam < StormEnvoyRules.SlamRadius, "慢走走不出船底");
        Check(EnvoyRun * slam + 2.6f > StormEnvoyRules.SlamRadius + EnvoyBody * 0.5f, "翻滚一下就出得去");

        // 矮浪：翻过去、站高了、站偏了都行，后退没用
        bool standing = false, rolled = false, high = false, back = false;
        for (float t = 0f; t < 2.2f; t += 1f / 60f)
        {
            float before = StormEnvoyRules.WaveFront(t), now = StormEnvoyRules.WaveFront(t + 1f / 60f);
            if (now >= StormEnvoyRules.WaveLong) break;
            standing |= StormEnvoyRules.WaveHits(before, now, 6f, 0f, 0f);
            back |= StormEnvoyRules.WaveHits(before, now, 6f + EnvoyRun * t, 0f, 0f);
            high |= StormEnvoyRules.WaveHits(before, now, 6f, 0f, 1f);
            // 浪到跟前一刻朝它翻：翻滚期间不算
            float roll = 6f / StormEnvoyRules.WaveSpeed - 0.12f;
            bool safe = t >= roll && t < roll + 0.4f;
            float at = t < roll ? 6f : Math.Max(6f - 7f * (t - roll), 3f);
            rolled |= !safe && StormEnvoyRules.WaveHits(before, now, at, 0f, 0f);
        }
        Check(standing && back, "浪来了站着、往后退都会挨");
        Check(!rolled && !high, "迎着浪翻过去，或者站到高处，就没事");
        Check(StormEnvoyRules.WaveHalf * 2f < 11f && 6f / StormEnvoyRules.WaveSpeed + StormEnvoyRules.WaveLock >= EnvoyReact, "浪不是整个场子那么宽，看得见它过来");

        // 起锚：两条线，站着没命，直着一直跑也没命，躲开第一条再折回来活
        Check(StormEnvoyRules.RaiseKills(0f, 0f) && !StormEnvoyRules.RaiseKills(0f, StormEnvoyRules.RaiseHalf + EnvoyBody), "站在线上没命，离开线就没事");
        for (int i = 0; i < StormEnvoyRules.RaiseLines; i++)
            Check(EnvoyRun * (StormEnvoyRules.RaiseBlast(i) - StormEnvoyRules.RaiseSet(i) - EnvoyReact) > StormEnvoyRules.RaiseHalf + EnvoyBody * 0.5f, "第 " + i + " 条画好以后跑得出去");
        Check(StormEnvoyRules.RaiseBlast(1) - StormEnvoyRules.RaiseBlast(0) >= 0.6f, "两条炸开错得开，滚完一次还滚得出第二次");
    }

    private static void EnvoyDerail()
    {
        // 甩尾：整圈里站着的都扫得到；贴着车头、站到外面、缺口里扫不到
        for (int angle = 0; angle < 360; angle += 5)
        {
            foreach (float d in new[] { 1.5f, StormEnvoyRules.SweepNear - 0.1f, 6f, 12f, StormEnvoyRules.SweepFar + 0.3f })
            {
                bool hit = false;
                for (float t = 0f; t < StormEnvoyRules.SweepSeconds; t += 1f / 60f)
                    hit |= StormEnvoyRules.SweepHits(StormEnvoyRules.SweepAngle(t), StormEnvoyRules.SweepAngle(t + 1f / 60f), angle, d);
                bool inside = d >= StormEnvoyRules.SweepNear && d <= StormEnvoyRules.SweepFar;
                if (!inside) Check(!hit, "车头跟前、够不着的地方扫不到 " + d);
                else if (angle <= StormEnvoyRules.SweepArc) Check(hit, "扇面里站着就扫得到 " + angle + "/" + d);
                else if (angle > StormEnvoyRules.SweepArc + 30f && angle < 330f) Check(!hit, "缺口里扫不到 " + angle + "/" + d);
            }
        }
        // 起手角离人约 118 度：抡过来之前跑得到车头跟前
        float reachHub = StormEnvoyRules.SweepWind - EnvoyReact;
        for (float t = 0f; t < StormEnvoyRules.SweepSeconds; t += 1f / 120f) if (StormEnvoyRules.SweepAngle(t) > 110f) { reachHub += t; break; }
        Check(EnvoyRun * reachHub > 9.5f - StormEnvoyRules.SweepNear - 0.8f - 1.2f, "平时离它九米半，看见起手就往车头跑，来得及钻进去");

        // 喷汽：每一口自己瞄；锁死以后横着让得开；三口错得开
        Check(StormEnvoyRules.SteamHits(6f, 0f) && !StormEnvoyRules.SteamHits(6f, StormEnvoyRules.SteamHalf + EnvoyBody), "站着会被喷到，让开一步就没事");
        Check(StormEnvoyRules.SteamLock >= EnvoyReact && EnvoyRun * StormEnvoyRules.SteamLock > StormEnvoyRules.SteamHalf + EnvoyBody * 0.4f - 0.1f, "看见门拉开再跑也让得开");
        Check(StormEnvoyRules.SteamFire(1) - StormEnvoyRules.SteamFire(0) > StormEnvoyRules.SteamLock, "上一口喷完，下一口才锁");
        Check(StormEnvoyRules.SteamTotal > StormEnvoyRules.SteamFire(StormEnvoyRules.Cars - 1) + StormEnvoyRules.SteamStay, "三口都喷完才收");

        // 扔车厢：锁得晚，飞得慢
        Check(StormEnvoyRules.FlingLock + StormEnvoyRules.FlingFlight >= EnvoyReact + 0.4f && EnvoyRun * (StormEnvoyRules.FlingLock + StormEnvoyRules.FlingFlight) > StormEnvoyRules.FlingRadius + EnvoyBody * 0.5f, "落点画出来以后跑得出去");
        Check(EnvoyRun * 0.45f * (StormEnvoyRules.FlingLock + StormEnvoyRules.FlingFlight) < StormEnvoyRules.FlingRadius, "慢走走不出去");
        Check(StormEnvoyRules.FlingStay >= BossSignatureRules.UltimateInterval - 1f, "扔下来的那节留得到下一次全速");

        // 全速：假起步以后才锁死，锁死以后滚得开；提早滚的那一下已经用掉了
        Check(StormEnvoyRules.RushFalse + StormEnvoyRules.RushLurch < StormEnvoyRules.RushAim && StormEnvoyRules.RushAim < StormEnvoyRules.RushGo, "先骗，再锁，再冲");
        float window = StormEnvoyRules.RushGo - StormEnvoyRules.RushAim + 6f / StormEnvoyRules.RushSpeed;
        Check(window >= EnvoyReact + 0.1f && EnvoyRun * window + 0.4f > StormEnvoyRules.RushHalf + EnvoyBody * 0.5f, "锁死以后横着跑来得及");
        Check(StormEnvoyRules.RushAim - StormEnvoyRules.RushFalse - StormEnvoyRules.RushLurch >= 0.3f, "被骗着滚了，车头还会再对准你");
        Check(Math.Abs(StormEnvoyRules.RushFront(StormEnvoyRules.RushSeconds) - StormEnvoyRules.RushLong) < 1e-3f, "冲满三十米");
        Check(StormLordRules.Swept(8f, 0f, StormEnvoyRules.RushHalf, StormEnvoyRules.RushFront(0.2f), StormEnvoyRules.RushFront(0.24f)), "站在道上没命");
    }

    private static void EnvoyLongsail()
    {
        // 拍翅：风推不动死命往前跑的人；风刃一道一道，横着让得开
        Check(StormEnvoyRules.GustPush < EnvoyRun, "顶着风还能往前挪");
        for (int i = 0; i < StormEnvoyRules.Blades; i++)
        {
            Check(StormEnvoyRules.BladeAt(i) >= StormEnvoyRules.GustWind, "风起来以后才有刃");
            if (i > 0) Check(StormEnvoyRules.BladeAt(i) - StormEnvoyRules.BladeAt(i - 1) > StormEnvoyRules.BladeLock, "上一道飞出去，下一道才锁");
        }
        float slip = StormEnvoyRules.BladeLock + 7f / StormEnvoyRules.BladeSpeed;
        Check(slip >= EnvoyReact && EnvoyRun * slip > StormEnvoyRules.BladeHalf + EnvoyBody * 0.5f, "横着跑让得开一道");
        Check(StormEnvoyRules.GustTotal > StormEnvoyRules.BladeAt(StormEnvoyRules.Blades - 1) + 0.9f, "最后一道飞完才收");

        // 丢航标：火圈铺开、烧五秒、烧完就灭
        Check(StormEnvoyRules.FireRadius(-0.1f) == 0f && Math.Abs(StormEnvoyRules.FireRadius(0f) - StormEnvoyRules.LampRadius) < 1e-3f && StormEnvoyRules.FireRadius(StormEnvoyRules.FireSeconds + 0.01f) == 0f, "落地才着，烧完就灭");
        Check(Math.Abs(StormEnvoyRules.FireRadius(StormEnvoyRules.FireSpread + 0.1f) - StormEnvoyRules.FireFar) < 1e-3f, "铺到四米多");
        for (float t = 0f; t < StormEnvoyRules.FireSpread; t += 0.02f)
            Check(StormEnvoyRules.FireRadius(t + 0.02f) >= StormEnvoyRules.FireRadius(t) - 1e-4f, "火只往外铺");
        Check(EnvoyRun * (StormEnvoyRules.FireSpread + StormEnvoyRules.FireTick) > StormEnvoyRules.FireFar - StormEnvoyRules.LampRadius, "边上的人跑得比火快");
        Check(StormEnvoyRules.LampStay > StormEnvoyRules.FireSeconds + 12f && StormEnvoyRules.LampDazzle > StormEnvoyRules.FireFar + 4f, "火灭了还有十几秒去点灯，它飘着的地方照得到");

        // 掠地：锁死以后让得开，站着躲不过
        float duck = StormEnvoyRules.SwoopLock + StormEnvoyRules.SwoopSweep * 0.5f;
        Check(Math.Abs(StormEnvoyRules.SwoopFront(0f) + StormEnvoyRules.SwoopLong * 0.5f) < 1e-3f && Math.Abs(StormEnvoyRules.SwoopFront(StormEnvoyRules.SwoopSweep) - StormEnvoyRules.SwoopLong * 0.5f) < 1e-3f, "一头掠到另一头");
        Check(duck >= EnvoyReact + 0.2f && EnvoyRun * duck > StormEnvoyRules.SwoopHalf + EnvoyBody * 0.5f, "锁死以后横着跑让得开");
        Check(EnvoyRun * 0.45f * duck < StormEnvoyRules.SwoopHalf, "慢走让不开");

        // 收帆：影子越缩越快、定住以后留得出一段；站着没命
        for (float t = StormEnvoyRules.FurlRise; t < StormEnvoyRules.FurlLock; t += 0.05f)
            Check(StormEnvoyRules.FurlShadow(t + 0.05f) <= StormEnvoyRules.FurlShadow(t) + 1e-4f, "影子只会缩");
        Check(StormEnvoyRules.FurlShadow(StormEnvoyRules.FurlLock) < 0.6f, "定住时只剩一点");
        float fall = StormEnvoyRules.FurlHit - StormEnvoyRules.FurlLock;
        Check(fall >= EnvoyReact + 0.25f && EnvoyRun * fall > StormEnvoyRules.FurlRadius + EnvoyBody * 0.5f - 0.4f, "影子定住再跑（加一个翻滚）出得去");
        Check(EnvoyRun * (fall - EnvoyReact) + 2.6f > StormEnvoyRules.FurlRadius + EnvoyBody * 0.5f, "反应过来再滚也出得去");
        Check(EnvoyRun * 0.45f * fall < StormEnvoyRules.FurlRadius, "慢走出不去");
    }

    private static void EnvoyComing()
    {
        Check(StormEnvoyRules.Due(true, StormEnvoyKind.Anchor, true, false), "岚潮后清干净一处岚眼就来");
        Check(!StormEnvoyRules.Due(false, StormEnvoyKind.Anchor, true, false) && !StormEnvoyRules.Due(true, StormEnvoyKind.None, true, false)
            && !StormEnvoyRules.Due(true, StormEnvoyKind.Anchor, false, false) && !StormEnvoyRules.Due(true, StormEnvoyKind.Anchor, true, true), "岚潮前、别的图、岚眼没清、来过了都不来");
        int mask = 0;
        Check(!StormEnvoyRules.LordDue(true, mask), "一只没打过，岚君不来");
        mask = StormEnvoyRules.Mark(mask, StormEnvoyKind.Anchor);
        mask = StormEnvoyRules.Mark(mask, StormEnvoyKind.Anchor);
        mask = StormEnvoyRules.Mark(mask, StormEnvoyKind.Longsail);
        Check(StormEnvoyRules.Beaten(mask, StormEnvoyKind.Anchor) && !StormEnvoyRules.Beaten(mask, StormEnvoyKind.Derail) && !StormEnvoyRules.LordDue(true, mask), "差一只也不来");
        mask = StormEnvoyRules.Mark(mask, StormEnvoyKind.Derail);
        Check(mask == StormEnvoyRules.AllBeaten && StormEnvoyRules.LordDue(true, mask) && !StormEnvoyRules.LordDue(false, mask), "三只都打过它才来");
        Check(!StormEnvoyRules.LordDue(true, mask | StormEnvoyRules.LordBeaten), "打赢过它以后要摇铃");
        for (int beaten = 0; beaten < 16; beaten++)
        {
            Check(!StormEnvoyRules.ShadowDue(false, beaten), "岚潮还没外溢，天上没有它的影子");
            Check(StormEnvoyRules.ShadowDue(true, beaten) == ((beaten & StormEnvoyRules.LordBeaten) == 0), "外溢以后有影子，打赢它就不再来，岚使打没打过不管");
        }
        Check(StormLordRules.ShadowWait(true, 0f) == StormLordRules.ShadowFirstMin && StormLordRules.ShadowWait(true, 1f) == StormLordRules.ShadowFirstMax && StormLordRules.ShadowWait(false, 0f) >= 120f
            && StormLordRules.ShadowWait(false, 1f) <= 360f && StormLordRules.ShadowWait(false, 0f) < StormLordRules.ShadowWait(false, 1f), "影子隔几分钟来一回，头一回早些");
        Check(StormLordRules.ShadowPast - 40.6f >= 22f && StormLordRules.ShadowLead >= 27f && StormLordRules.ShadowSideMax <= 6f, "从镜头外飞来、整条飞出镜头，从脚边过");
        Check(Math.Abs(StormLordRules.ShadowLead / StormLordRules.ShadowSpeed - StormLordRules.ShadowRoarAt) < 0.15f, "吼得最沉的时候头正好掠到脚边");
        Check(StormEnvoyRules.BreakCrystals > 0 && StormEnvoyRules.BreakCrystals < StormEnvoyRules.Crystals, "断招只给几块岚晶，大头在打死以后");
    }
}
