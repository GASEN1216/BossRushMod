// ============================================================================
// BossKillPaceRules.cs - 自定义 Boss 的预定击杀时长：纯判据
// ============================================================================
// 2026-12-23 owner 拍板「按预定的击杀时长动态减伤」，同日补：时长按 Boss 的强度定，岚君伤害爆表也要打满三分钟。
// 近战配满每秒四千，枪每秒七百到一千一，光靠血量管不住。所以给每只一个「最快几秒」：
//   从玩家第一下打中开始计时，掉血比进度快就减伤，越超前减得越多；跟上或落后，一点不减。
//   最多只能超前一成五，进度条按这一成五放长过，所以伤害再高也打不进那个秒数（夹具逐个钉住）。
//   单下最多打掉三成血，落后很多时也不会被一刀带走。
// 参考过的做法：灾厄的 Timed DR（按预定时长和剩余血量比，逐只定秒数）、以撒的 Damage Scaling（血量 ÷ 护甲值当每秒上限）、
// 星际战甲的 Damage Attenuation（从逐只设改成跟最大生命走）。三家的共同教训：要软、要跟着强度变、不碰慢慢打的人。
// 本文件不引用 UnityEngine（夹具 BestiaryRules 直接编译）。
// ============================================================================

using System;

namespace BossRush
{
    internal static class BossKillPaceRules
    {
        /// <summary>默认时长 = 0.08 × 生命^0.7：血厚的打得久，但不是照倍数久。五百血 6 秒、七千五 41 秒、两万二 88 秒。</summary>
        internal const float Scale = 0.08f, Power = 0.7f;
        /// <summary>没单独定的，最短四秒，最长两分半（险境把血乘到几十倍的时候）。岚君和岚使单独定。</summary>
        internal const float Shortest = 4f, Longest = 150f;
        /// <summary>同样的血量，强度不同的给不同系数：焚天龙皇是压轴的；岚化的自制地图首领沿用血量曲线，巢穴主另有上限；丧尸 Boss 旁边还围着一群。</summary>
        internal const float FinalBoss = 1.4f, StormHead = 0.95f, Lair = 0.97f, Horde = 0.6f;
        /// <summary>只有临时岚化的原版首领固定八秒，险境倍率仍作用于血量。</summary>
        internal const float OfficialStormHeadSeconds = 8f;
        private const float LairCap = 10f, StormLairCap = 18f;

        /// <summary>巢穴主沿用当前生命曲线，低强度下原本更短的时长不拉长。</summary>
        internal static float LairSecondsFor(float maxHealth, bool storm)
        {
            return Math.Min(SecondsFor(maxHealth, Lair), storm ? StormLairCap : LairCap);
        }

        /// <summary>竞技场和终章的冠军之影：五千血按默认要三十一秒，终章八千血四十三秒，都定成二十二秒（owner 2026-12-23 选；竞技场一律 6–22 秒）。水边钓出来的不管，照旧八十二秒。</summary>
        internal const float ArenaChampionSeconds = 22f;
        /// <summary>最多能超前几成。</summary>
        internal const float Burst = 0.15f;
        /// <summary>单下最多打掉生命上限的几成。</summary>
        internal const float HitShare = 0.3f;
        /// <summary>没单独定时长的 Boss 按生命上限和强度系数给一个：伤害再高，最快也要打这么多秒。</summary>
        internal static float SecondsFor(float maxHealth, float strength = 1f)
        {
            if (!(maxHealth > 0f) || !(strength > 0f)) return Shortest;
            return (float)Math.Min(Longest, Math.Max(Shortest, Scale * Math.Pow(maxHealth, Power) * strength));
        }

        /// <summary>
        /// 隔这么久没打中它，表就停着等（秒）：躲起来不能把时长混过去。
        /// 跟着时长放宽到八分之一：岚君歇二十来秒，正好够下一匣打实，边躲边打的不费子弹。
        /// </summary>
        internal static float IdleFor(float seconds) { return Math.Max(5f, seconds * 0.125f); }

        /// <summary>
        /// 这一下实际打掉生命上限的几成。lead 是打之前超前了几成（负数是落后），share 是减伤前该打掉几成。
        /// 超前 x 时每一点伤害剩 (1 − x ÷ Burst)²，到顶就打不动了；按这个积分，一发重的和拆成很多发轻的结果一样，喷子、连射、重刀一视同仁。
        /// </summary>
        internal static float Pass(float share, float lead)
        {
            if (!(share > 0f)) return 0f;
            share = Math.Min(share, HitShare);
            double free = lead < 0f ? Math.Min(share, -lead) : 0f, rest = share - free;
            if (!(rest > 0.0)) return share;
            double from = Math.Max(0f, lead);
            if (from >= Burst) return (float)free;
            double to = Burst * (1.0 - 1.0 / (1.0 / (1.0 - from / Burst) + rest / Burst));
            return (float)(free + Math.Max(0.0, to - from));
        }
    }

    /// <summary>一只 Boss 的进度表。只记玩家这边打掉的；别的 Boss 帮忙打的不算玩家超前，也不减。</summary>
    internal struct BossKillClock
    {
        /// <summary>已经打了几秒；玩家这边打掉了生命上限的几成（回过血再打，接着往上加）。</summary>
        internal float Elapsed, Dealt;
        private float last, lastLife, lastShare;
        private bool running;

        /// <summary>现在超前几成，负数是落后。seconds 是最快几秒；进度条放长到「超前到顶时正好这么多秒打完」。</summary>
        internal float Lead(float seconds) { return Dealt - Elapsed * (1f - BossKillPaceRules.Burst) / seconds; }

        /// <summary>火焰吸收晚一帧到账，先记下本次实际扣掉、且确实计入进度的血。被盾挡住的部分不能再退一次。</summary>
        internal float RefundLimit(float life, float maxHealth)
        {
            if (!running || !(maxHealth > 0f) || !(life < lastLife)) return 0f;
            return Math.Min(lastShare * maxHealth, lastLife - life);
        }

        /// <summary>两击之间可能还插了别的命中。只退这次补回的份额，下一击核账时也要从同一基准比较。</summary>
        internal void Refund(float restored, float limit, float maxHealth)
        {
            if (!running || !(restored > 0f) || !(limit > 0f) || !(maxHealth > 0f)) return;
            float amount = Math.Min(limit, restored);
            Dealt = Math.Max(0f, Dealt - amount / maxHealth);
            lastLife += amount;
        }

        /// <summary>
        /// 玩家打中一下：raw 是减伤前的伤害，life 是挨打前的血，返回实际该掉的血。
        /// 上一下没真掉的不算数：被盾吃掉的、当场补回去的（龙裔和龙皇吃火伤会补回）不推进度，不会白白把人压住。
        /// </summary>
        internal float Take(float raw, float life, float maxHealth, float seconds, float now)
        {
            if (!(raw > 0f) || !(maxHealth > 0f) || !(seconds > 0f) || float.IsInfinity(raw) || float.IsInfinity(maxHealth)) return raw;
            // 血量坏成 NaN 时不记账、原样放过去：记进来进度也成 NaN，之后每一下都是 NaN，丧尸 Boss 的坏血补刀就打不死它
            if (float.IsNaN(life)) { this = new BossKillClock(); return raw; }
            if (running)
            {
                Elapsed += Math.Min(BossKillPaceRules.IdleFor(seconds), Math.Max(0f, now - last));
                Dealt -= Math.Max(0f, lastShare - Math.Max(0f, (lastLife - life) / maxHealth));
            }
            running = true;
            last = now;
            float share = BossKillPaceRules.Pass(raw / maxHealth, Lead(seconds));
            Dealt += share;
            lastLife = life;
            lastShare = share;
            return share * maxHealth;
        }
    }
}
