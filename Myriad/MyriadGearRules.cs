using System;

namespace BossRush
{
    /// <summary>装备规则不依赖 Unity。所有时间点均为局内时钟，卸下后只保留已经开始的冷却。</summary>
    internal static class MyriadGearRules
    {
        internal const float ReturnScale = .70f, SeventhScale = 1.60f;
        internal const float SwapRange = 15f, SwapCooldown = 25f, CoatDelay = 12f, HelmScale = .85f;
        internal const float BellRange = 25f, InkLength = 8f, InkTime = 10f, DecoyTime = 1.5f, DecoyCooldown = 8f;

        internal static float Stun(bool boss) { return boss ? .4f : .8f; }

        internal static bool OnRing(float squaredDistance, float radius, float width)
        {
            float half = width * .5f;
            return squaredDistance >= (radius - half) * (radius - half) &&
                squaredDistance <= (radius + half) * (radius + half);
        }

        internal static bool CanSwap(float distanceSquared, bool boss, bool hostile, bool clear, float now, float ready)
        {
            return !boss && hostile && clear && now >= ready && distanceSquared >= 0 && distanceSquared <= SwapRange * SwapRange;
        }

        internal static bool AlongInk(float along, float offset, float dot, float width, float minDot)
        {
            return along >= 0 && along <= InkLength && Math.Abs(offset) <= width && dot >= minDot;
        }

        internal static bool Bell(bool visible, bool aimedAtPlayer, float distanceSquared)
        {
            return !visible && aimedAtPlayer && distanceSquared >= 0 && distanceSquared <= BellRange * BellRange;
        }

        internal static int StackLimit(int original, int existing, bool backpack, bool medicine)
        {
            if (!medicine || original < 2) return original;
            // 取下背包或挪到仓库时不删超额的药，超额时只出不进。
            int ceiling = backpack ? Math.Min(int.MaxValue / 2, original) * 2 : original;
            return Math.Max(ceiling, existing);
        }

        // 按连续线段找先穿过的屏幕边缘。只跨出界的那条边，恰好穿过角点则同时跨两条边。
        internal static bool Opposite(float x, float y, float u, float v, out float toX, out float toY)
        {
            toX = toY = 0;
            if (!(x >= 0 && x <= 1 && y >= 0 && y <= 1) ||
                !(u < 0 || u > 1 || v < 0 || v > 1)) return false;
            float dx = u - x, dy = v - y;
            float tx = u < 0 ? -x / dx : u > 1 ? (1f - x) / dx : 2f;
            float ty = v < 0 ? -y / dy : v > 1 ? (1f - y) / dy : 2f;
            float time = Math.Min(tx, ty);
            toX = tx <= ty + .00001f ? (dx > 0 ? 0f : 1f) : x + dx * time;
            toY = ty <= tx + .00001f ? (dy > 0 ? 0f : 1f) : y + dy * time;
            return toX >= 0 && toX <= 1 && toY >= 0 && toY <= 1;
        }
    }

    // 一次实际扣弹对应一次开火。弹丸、子弹穿透、回程和开火失败不会各算一发。
    internal struct MyriadBead
    {
        private int paid;
        internal bool Ready { get { return paid == 6; } }
        internal bool Fire()
        {
            bool free = Ready;
            paid = free ? 0 : paid + 1;
            return free;
        }
        internal void Reset() { paid = 0; }
    }

    internal struct MyriadCoat
    {
        private bool worn, charged;
        private float chargeAt;

        internal void Wear(float now)
        {
            worn = true;
            charged = false;
            chargeAt = now + MyriadGearRules.CoatDelay;
        }

        // 脱战攒好的那次机会要留给下一颗子弹。开火、近战或持续伤害都只推迟尚未充好的机会。
        internal bool Combat(float now, bool bullet)
        {
            if (!worn) return false;
            charged |= now >= chargeAt;
            chargeAt = now + MyriadGearRules.CoatDelay;
            if (!bullet || !charged) return false;
            charged = false;
            return true;
        }

        internal void Remove() { worn = charged = false; }
    }
}
