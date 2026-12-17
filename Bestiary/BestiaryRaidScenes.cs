// ============================================================================
// BestiaryRaidScenes.cs - 追猎要开场了现场却凑不齐角色时，把猎手和猎物补在一处
// ============================================================================
// 演什么、什么时候演归 BestiaryEcologyScenes。这里只管补刷：先猎手（普通刷点），下一秒猎物刷在它身边，离玩家仍不近于官方 25 m。
// 存活上限满了就先收回没交手的普通成员腾格子，所以场上总数不变；挡法、造怪、名额与掉落都和别的补刷共用一套。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        /// <summary>返回真表示这一秒补了一只，普通刷怪让位。</summary>
        private bool ContinueScene(CharacterMainControl player, int playerScene, float now)
        {
            BestiaryMember hunter;
            int pick = ecology.SceneCast(context, now, out hunter);
            if (pick < 0 || basesByFamily[pick].Count == 0) return false;
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock == BestiarySpawnBlock.Frozen || lastBlock == BestiarySpawnBlock.InFlight) return false;
            Vector3 at = player.transform.position, position;
            int scene = playerScene;
            BestiaryPointSource source = BestiaryPointSource.None;
            attempts++;
            if (hunter == null ? !TryPickPoint(at, playerScene, now, out position, out scene, out source)
                : !TryFollowerPoint(hunter.Character.transform.position, at, out position))
            {
                lastBlock = BestiarySpawnBlock.NoPoint;
                return false;
            }
            // 刷点确认后再腾位。正在等猎物的猎手也是满血的屏外成员，要显式保留。
            int need = hunter == null ? 2 : 1;
            while (aliveCap - census.Alive < need && RecallOneForCeiling(at, playerScene, hunter)) { }
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return false;

            lastSpawnAt = now;
            pendingSource = source;
            Spawn(pick, PickSource(pick), position, scene, Facing(at, position), null, 0,
                completed: kept => { if (kept) ecology.SceneCastMade(); },
                stillRequested: hunter == null ? (System.Func<bool>)null
                    : () => hunter != null && hunter.Alive && hunter.Ecology == ecology);
            return true;
        }
    }
}
