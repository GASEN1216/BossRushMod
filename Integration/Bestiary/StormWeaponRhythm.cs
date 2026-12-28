// 岚染武器的连击、开镜与换弹只看手里这一件。换枪、换图时整段节奏作废。
namespace BossRush
{
    internal struct StormWeaponRhythm
    {
        internal const float ComboGap = 1.45f, FocusSeconds = 1.05f, HookWindow = 1.3f;
        internal const int MaxStones = 3;
        private bool empty, focusing;
        private float lastStab, aimStart;
        private int count;

        // Projectile.Init 在 UseABullet 之前。只有发射时真的剩最后一发才算打空。
        internal static bool LastRound(int before) { return before == 1; }
        internal void Shot(int before) { empty = LastRound(before); }
        internal bool Refilled(int current)
        {
            if (!empty || current <= 0) return false;
            empty = false;
            return true;
        }

        internal bool Stab(float now)
        {
            if (now < lastStab || now - lastStab > ComboGap) count = 0;
            lastStab = now;
            if (++count < 3) return false;
            count = 0;
            return true;
        }

        internal bool Aim(bool scoped, bool stationary, bool fired, float now)
        {
            if (!scoped || !stationary)
            {
                focusing = false;
                return false;
            }
            if (!focusing) { aimStart = now; focusing = true; }
            if (!fired) return false;
            focusing = false;
            return now - aimStart >= FocusSeconds;
        }

        internal static bool Hoist(bool immune, float travel, float pulledAt, float releasedAt, float now)
        {
            // 轻点时松手可能先于命中。等原本的牵引走完再起泥柱。
            return !immune && travel > .05f && releasedAt >= pulledAt - .35f
                && releasedAt <= pulledAt + HookWindow && now >= releasedAt
                && now >= pulledAt + travel / BestiaryItemCatalog.PullSpeed && now - pulledAt <= HookWindow;
        }

        internal static bool Conducts(bool wet, bool electric) { return wet || electric; }
    }
}
