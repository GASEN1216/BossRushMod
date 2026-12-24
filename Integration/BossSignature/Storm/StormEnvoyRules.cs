// ============================================================================
// StormEnvoyRules.cs - 三只岚使（沉锚、脱轨、长帆）：强度、招式时序与判定的纯判据
// ============================================================================
// 设计稿 docs/design/bestiary/岚潮-岚阶与风眼-2026-12-22.md 第 5、7 节。
//   普通招两下倒；必杀一个，半血后才有，扣七成、不能打断；三招普通招都亮金光，攒满 BreakDamage 就断，倒地三秒。
//   各有一样自己图里的东西能替你断一招：码头吊机的落货、进站的货列、它自己丢下来的航标。
// 每招的动词不一样：沉锚拽人、砸地、推浪；脱轨甩尾、喷汽、扔车厢；长帆吹人、放火、掠地。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）；画到哪就打到哪，画面与判定用同一份函数。
// ============================================================================

using System;

namespace BossRush
{
    internal enum StormEnvoyKind { None = -1, Anchor = 0, Derail = 1, Longsail = 2 }

    internal static class StormEnvoyRules
    {
        internal const int Count = 3;
        /// <summary>每只三个普通招（0、1、2）和一个必杀（3）。</summary>
        internal const int Common = 3, Ultimate = 3, Casts = 4;
        /// <summary>模型文件夹、图鉴立绘用的编号。</summary>
        internal static readonly string[] Ids = { "tg_envoy_anchor", "ls_envoy_derail", "si_envoy_longsail" };

        // ---------------- 强度 ----------------

        internal const float Health = 17500f;
        /// <summary>伤害再高也要打满的秒数（owner 2026-12-23 选），见 BossKillPaceRules。</summary>
        internal const float KillSeconds = 89f;
        /// <summary>普通招两下倒；蹭一下、烫一下的是轻的。</summary>
        internal const float Damage = 196f, Light = 98f, Burn = 60f;
        internal const float BreakDamage = 2500f, DownSeconds = 3f, UltimateLife = 0.5f;
        /// <summary>挨了一下以后多久才会再挨一下（秒）。</summary>
        internal const float Spare = 0.5f;

        // ---------------- 节奏 ----------------

        internal const float FirstMove = 1.1f, MoveRest = 0.75f, WakeSeconds = 2.1f, DeathSeconds = 2.8f;
        internal static float Gap(float life) { return life > UltimateLife ? 1.5f : 1.05f; }

        /// <summary>码头吊机的货落下来，离它这么近就砸得着。</summary>
        internal const float CargoReach = 2.4f;

        /// <summary>走到这么近它才醒；离它的场子中心这么远就算走了，它停手、也打不动；回来接着打。</summary>
        internal const float WakeRange = 15f, LeaveRange = 34f, Roam = 13f;

        // ---------------- 沉锚 · 甩钩 ----------------

        /// <summary>钩子抡起来、方向锁死、飞出去、把人拽到跟前、锚再砸一下。没钩着人钩子就扎在地里，拔出来要一秒。</summary>
        internal const float HookWind = 0.95f, HookLock = 0.32f, HookFlight = 0.34f, HookLong = 14f, HookHalf = 0.95f, HookPull = 0.45f, HookKeep = 3f, HookSmash = 0.66f, HookSmashRadius = 3.2f, HookStuck = 1f;

        /// <summary>钩子飞了几米。</summary>
        internal static float HookFront(float t) { return HookLong * Clamp01(t / HookFlight); }

        // ---------------- 沉锚 · 砸船 ----------------

        internal const float SlamWind = 0.95f, SlamLock = 0.4f, SlamFall = 0.2f, SlamRadius = 3.6f, SlamReach = 12f, PuddleSeconds = 8f, PuddleOwn = 0.55f;

        // ---------------- 沉锚 · 矮浪 ----------------

        /// <summary>浪只有半人高：脚下比浪高出这么多就从脚底过去；翻滚也穿得过。</summary>
        internal const float WaveWind = 0.95f, WaveLock = 0.3f, WaveSpeed = 11f, WaveLong = 16f, WaveHalf = 4.8f, WaveThick = 0.8f, WaveHigh = 0.7f;

        internal static float WaveFront(float t) { return Math.Min(WaveLong, WaveSpeed * Math.Max(0f, t)); }

        internal static bool WaveHits(float before, float now, float along, float across, float high)
        {
            return high < WaveHigh && Math.Abs(across) <= WaveHalf && along >= before - WaveThick && along <= now + WaveThick * 0.5f;
        }

        // ---------------- 沉锚 · 起锚（必杀） ----------------

        /// <summary>
        /// 锚甩到你身后，贴着地往回犁，犁出一条线；慢半拍，整条线炸开。两条：第二条横在你正跑着的前面，一直往一个方向跑也没命。
        /// </summary>
        internal const float RaiseWind = 1f, RaiseRip = 0.42f, RaiseHold = 0.62f, RaiseSecond = 0.66f, RaiseKill = 0.24f, RaiseHalf = 2.3f, RaiseLong = 22f;
        internal const int RaiseLines = 2;
        /// <summary>第 i 条什么时候定死、什么时候炸。</summary>
        internal static float RaiseSet(int i) { return RaiseWind + RaiseSecond * i; }
        internal static float RaiseBlast(int i) { return RaiseSet(i) + RaiseRip + RaiseHold; }

        /// <summary>顺着线走了 along 米（中点是 0）、偏了 across 米，炸开时没命吗。</summary>
        internal static bool RaiseKills(float along, float across) { return Math.Abs(along) <= RaiseLong * 0.5f && Math.Abs(across) <= RaiseHalf + StormBossRules.Body * 0.5f; }

        // ---------------- 脱轨 · 甩尾 ----------------

        /// <summary>车头刹住，一串车厢绕着它抡过来：贴着车头扫不着，太远也够不着；也可以掐着翻滚穿过去。</summary>
        internal const float SweepWind = 1f, SweepSeconds = 0.6f, SweepArc = 230f, SweepNear = 3.6f, SweepFar = 15.5f, SweepHalf = 1.15f;

        /// <summary>抡到第几度（从起手那一侧量）：先沉后快。</summary>
        internal static float SweepAngle(float t)
        {
            float k = Clamp01(t / SweepSeconds);
            return SweepArc * k * k * (1.8f - 0.8f * k);
        }

        /// <summary>车厢这一帧从 before 度抡到 now 度，扫没扫到离车头 d 米、在 angle 度上的人（都从起手那一侧、顺着抡的方向量，0–360）。</summary>
        internal static bool SweepHits(float before, float now, float angle, float d)
        {
            if (d < SweepNear || d > SweepFar) return false;
            float lean = (float)(Math.Asin(Math.Min(1.0, SweepHalf / d)) * 180.0 / Math.PI);
            return angle >= before - lean && angle <= now + lean;
        }

        // ---------------- 脱轨 · 喷汽 ----------------

        /// <summary>三节车厢挨个拉开门喷：每一口自己瞄、自己锁。躲开这一口别停，下一口又冲着你来。</summary>
        internal const float SteamWind = 0.95f, SteamEvery = 0.5f, SteamLock = 0.38f, SteamStay = 0.4f, SteamLong = 11f, SteamHalf = 1.25f;
        internal const int Cars = 3;

        internal static float SteamFire(int i) { return SteamWind + SteamEvery * i; }
        internal static float SteamTotal { get { return SteamFire(Cars - 1) + SteamStay + 0.25f; } }

        internal static bool SteamHits(float along, float across) { return along > 0.4f && along < SteamLong && Math.Abs(across) <= SteamHalf + StormBossRules.Body * 0.4f; }

        // ---------------- 脱轨 · 扔车厢 ----------------

        /// <summary>尾巴上那节甩到你头上，落地就留在那当路障，也是掩体；十来秒后散掉，车尾再长回来。</summary>
        internal const float FlingWind = 1.05f, FlingLock = 0.12f, FlingFlight = 0.72f, FlingRadius = 2.8f, FlingArc = 6f, FlingStay = 12f;

        // ---------------- 脱轨 · 全速（必杀） ----------------

        /// <summary>
        /// 一声长笛，往前一蹿又刹住（假起步，骗你先滚）；车头重新对准你，锁死，再真冲过来。
        /// </summary>
        internal const float RushFalse = 0.95f, RushLurch = 0.3f, RushAim = 1.6f, RushGo = 2.05f, RushSpeed = 36f, RushHalf = 2.05f, RushLong = 30f;
        internal static float RushSeconds { get { return RushLong / RushSpeed; } }
        internal static float RushFront(float t) { return Math.Min(RushLong, RushSpeed * Math.Max(0f, t)); }

        // ---------------- 长帆 · 拍翅 ----------------

        /// <summary>对着你扇：风一直把你往后推，风里夹着三道风刃，一道一道飞过来。站在墙后面风和刃都吹不着。</summary>
        internal const float GustWind = 0.8f, GustSeconds = 2.1f, GustPush = 4.4f, BladeFirst = 1f, BladeEvery = 0.52f, BladeLock = 0.36f, BladeSpeed = 17f, BladeHalf = 1.7f, BladeLong = 17f, BladeThick = 0.6f;
        internal const int Blades = 3;

        internal static float BladeAt(int i) { return BladeFirst + BladeEvery * i; }
        internal static float GustTotal { get { return BladeAt(Blades - 1) + BladeLong / BladeSpeed; } }

        // ---------------- 长帆 · 丢航标 ----------------

        /// <summary>砸一下，火从中间往外铺成一圈，烧五秒。烧完灯还在，点亮它就能晃它的眼。</summary>
        internal const float LampWind = 0.75f, LampFlight = 0.62f, LampRadius = 1.8f, FireFar = 4.3f, FireSpread = 0.9f, FireSeconds = 5f, FireTick = 0.6f, LampStay = 24f, LampDazzle = 10f;
        internal const int MaxLamps = 2;

        /// <summary>火烧到离灯几米；落地前和烧完以后是 0。</summary>
        internal static float FireRadius(float sinceLanding)
        {
            if (sinceLanding < 0f || sinceLanding > FireSeconds) return 0f;
            float k = Clamp01(sinceLanding / FireSpread), gone = Clamp01((sinceLanding - FireSeconds + 0.6f) / 0.6f);
            return (LampRadius + (FireFar - LampRadius) * (1f - (1f - k) * (1f - k))) * (1f - gone * gone);
        }

        // ---------------- 长帆 · 掠地 ----------------

        /// <summary>退到画面边上压低身子，贴着地抓过来；抓着了拖你一段再扔下。</summary>
        internal const float SwoopWind = 1.15f, SwoopLock = 0.36f, SwoopSweep = 0.6f, SwoopLong = 24f, SwoopHalf = 1.75f, SwoopCarry = 0.4f;

        internal static float SwoopFront(float t) { return -SwoopLong * 0.5f + SwoopLong * Clamp01(t / SwoopSweep); }

        // ---------------- 长帆 · 收帆（必杀） ----------------

        /// <summary>收起帆窜上天看不见了，影子跟着你越缩越小；缩成一点就定住，停半拍，它砸下来。</summary>
        internal const float FurlRise = 0.75f, FurlTrack = 1.15f, FurlHold = 0.5f, FurlFall = 0.16f, FurlKill = 0.2f, FurlRadius = 2.9f, FurlWide = 5.5f;
        internal const float FurlLock = FurlRise + FurlTrack, FurlHit = FurlLock + FurlHold + FurlFall;

        /// <summary>影子第 t 秒多大：越缩越快，定住时只剩一点。</summary>
        internal static float FurlShadow(float t)
        {
            float k = Clamp01((t - FurlRise) / FurlTrack);
            return FurlWide + (0.5f - FurlWide) * k * k;
        }

        // ---------------- 出场 ----------------

        /// <summary>
        /// 这一趟该不该让它出来：岚潮后、这张图有一只、清干净了一处岚眼、这趟还没来过。
        /// </summary>
        internal static bool Due(bool afterFlip, StormEnvoyKind here, bool eyeCleared, bool cameAlready)
        {
            return afterFlip && here != StormEnvoyKind.None && eyeCleared && !cameAlready;
        }

        /// <summary>存档里三只各打倒过没有：一位一只。</summary>
        internal static int Mark(int beaten, StormEnvoyKind kind) { return kind == StormEnvoyKind.None ? beaten : beaten | 1 << (int)kind; }
        internal static bool Beaten(int beaten, StormEnvoyKind kind) { return kind != StormEnvoyKind.None && (beaten & 1 << (int)kind) != 0; }
        internal const int AllBeaten = 7, LordBeaten = 8;

        /// <summary>岚君自己来：三只都打倒过、它还没被打赢过。打赢以后要摇召岚铃。</summary>
        internal static bool LordDue(bool afterFlip, int beaten) { return afterFlip && (beaten & AllBeaten) == AllBeaten && (beaten & LordBeaten) == 0; }

        /// <summary>它的影子还掠不掠：岚潮外溢以后，到打赢它为止，岚使打没打过不管。</summary>
        internal static bool ShadowDue(bool afterFlip, int beaten) { return afterFlip && (beaten & LordBeaten) == 0; }

        /// <summary>打死后掉几块岚晶；断它一招掉几块。兵器和信物都只在打死后掉。</summary>
        internal const int Crystals = 10, BreakCrystals = 2;

        // ---------------- 通用 ----------------

        internal static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
    }
}
