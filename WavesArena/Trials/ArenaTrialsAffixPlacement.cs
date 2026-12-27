using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ArenaTrialsAffixes
    {
        /// <summary>闪现条件：离玩家至少这么远才闪（贴脸了不必闪），太远（不在一个战场上）也不闪。</summary>
        private const float BlinkMinDistance = 4.5f, BlinkMaxDistance = 40f;

        /// <summary>
        /// 发出一次刷怪；返回 false 表示根本没发（预设丢了、战规已收）。share 是占首领生命上限的几成，
        /// 到身体真正落地登记时才按首领当时的上限折算（入场那刻变异词条还没挂上）。
        /// </summary>
        private bool Spawn(ArenaAffixBearer bearer, ArenaAffixRole role, Vector3 at, float share, float scale, float healthFraction, Vector3? origin = null)
        {
            if (closed || bearer == null || bearer.Template == null) return false;
            if (Trials.IsRaidMode ? ArenaTrials.RaidSpawnBodyAsync == null : (bearer.Preset == null || Trials.Arena == null)) return false;
            // 死亡分裂、双生复活也要重验。失败时尚未增加压波计数，复活调用方会取消倒计时。
            ArenaBossPlacement placement = Trials.IsRaidMode ? null : Trials.Arena.Placement;
            if (!Trials.IsRaidMode)
            {
                if (placement == null) return false;
                // 需要打完才能收波的身体，附近完全无处落脚时仍可回到已验证的主波点。
                bool holds = role == ArenaAffixRole.Twin || role == ArenaAffixRole.Shard;
                if (!placement.TryFindAffix(at, out at, origin) && (!holds ||
                    !placement.TryFindBoss(Trials.Arena.GetCurrentSpawnPoints(), out at))) return false;
            }
            if (role == ArenaAffixRole.Twin && bearer.Twin != null && !bearer.Twin.Reviving) ArenaAffixFx.TwinEmerge(at);
            else if (role == ArenaAffixRole.Guard) ArenaAffixFx.GuardArrive(at);
            else if (role == ArenaAffixRole.Shade) ArenaAffixFx.ShadeRise(at);
            SpawnAsync(bearer, role, at, share, scale, healthFraction, placement).Forget();
            return true;
        }

        /// <summary>玩家身后（相对首领来的方向）BlinkBehind 米、与玩家同层；落不下就不闪。</summary>
        private bool TryBlinkTarget(CharacterMainControl body, out Vector3 target)
        {
            target = Vector3.zero;
            if (body == null) return false;
            CharacterMainControl player = BossRushCoop.GetCombatTarget(body.transform.position);
            if (player == null || player.Health == null || player.Health.IsDead) return false;
            Vector3 p = player.transform.position;
            Vector3 away = p - body.transform.position;
            away.y = 0f;
            float distance = away.magnitude;
            if (distance < BlinkMinDistance || distance > BlinkMaxDistance) return false;
            Vector3 dir = away / Mathf.Max(0.01f, distance);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                Vector3 side = attempt == 0 ? Vector3.zero : Vector3.Cross(Vector3.up, dir) * (attempt == 1 ? 1.4f : -1.4f);
                Vector3 raw = p + dir * ArenaTrialsTuning.BlinkBehind + side;
                Vector3 resolved;
                bool landed = Trials.IsRaidMode
                    ? SpawnPositionHelper.TrySampleNavMesh(raw, out resolved, 0f, 1.5f)
                    : Trials.Arena.Placement.TryBlink(body, raw, out resolved);
                if (landed && Mathf.Abs(resolved.y - p.y) < 2.5f
                    && ArenaTrials.FlatSqr(resolved, p) > 1.2f
                    && (!Trials.IsRaidMode || FieldAdventureRoute.IsWalkable(body.transform.position, resolved)))
                {
                    target = resolved;
                    return true;
                }
            }
            return false;
        }

        /// <summary>竞技场只在此生成意向点，实际落点由 Spawn 统一验证。野外仍按各自的行走路线采样。</summary>
        private Vector3 PlaceNear(Vector3 center, float min, float max)
        {
            for (int attempt = 0; attempt < 6; attempt++)
            {
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float radius = UnityEngine.Random.Range(min, max);
                Vector3 raw = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
                if (!Trials.IsRaidMode) return raw;
                Vector3 resolved;
                if (SpawnPositionHelper.TrySampleNavMesh(raw, out resolved, 0f, 1.5f) && Mathf.Abs(resolved.y - center.y) < 2.5f
                    && FieldAdventureRoute.IsWalkable(center, resolved))
                {
                    return resolved;
                }
            }
            return center;
        }

        private Vector3 Snap(Vector3 raw, Vector3 fallback)
        {
            if (!Trials.IsRaidMode) return raw;
            Vector3 resolved;
            if (SpawnPositionHelper.TrySampleNavMesh(raw, out resolved, 0f, 1.5f) && Mathf.Abs(resolved.y - fallback.y) < 2.5f)
            {
                return resolved;
            }
            return fallback;
        }
    }
}
