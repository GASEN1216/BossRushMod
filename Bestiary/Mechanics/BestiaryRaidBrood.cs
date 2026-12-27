// ============================================================================
// BestiaryRaidBrood.cs - 机制库的代刷：分裂、下蛋、召唤要刷的幼体经同一个 Spawn 刷出（BestiaryRaid 的 partial）
// ============================================================================
// 习性层（BestiaryEcologyMechanics）把要刷的排进它的定长队列；这里每秒（Tick 里补手下之后、普通刷怪之前）取一只：
//   挡法与补手下相同（BestiaryRules.CanSpawnFollower：存活上限、性能上限 BestiaryCeiling、在途、冻结），一秒最多一只，
//   刷点在本体身边吸到可走面并连通；不要求离玩家 25 m（就是在你眼前裂开 / 孵出来的），Spawn 里按 brood 放过那道距离复核。
// 代刷的一只：不掉箱、不占掉落预算（Spawn 里 loot 强制为假）、克隆按幼体倍率缩生命与经验（TuneMechanics），
//   登记前标记它是哪一种（ecology.MarkBrood），之后不再分裂 / 下蛋 / 召唤（BestiaryMechanicJudge.MayBreed）。
// 召唤出来的跟着本体走（Spawn 的 leader）；本体倒下或被收回就散：DismissOrphans 当场收回（直接销毁、不掉东西、不算击杀，同 Recall）。
// 盲听只改克隆 preset 的视距与听力（TuneMechanics，在官方创建之前；克隆跟着角色销毁，不用还原）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    /// <summary>代刷队列的一项（值类型，不分配）。</summary>
    internal struct BestiaryBroodRequest
    {
        internal BestiaryBroodKind Kind;
        internal int Family;
        internal Vector3 At;
        internal BestiaryMember Parent;
        /// <summary>幼体相对本家族的体型与生命倍率。</summary>
        internal float Scale, Health;
        /// <summary>巢穴主裂出来的第几代。</summary>
        internal int Generation;
        internal float Until;
    }

    internal sealed partial class BestiaryRaid
    {
        /// <summary>
        /// 代刷：队列里有要刷的就归它（补了一只、或还在等空位 / 刷点）；返回真表示这一秒普通刷怪让位。
        /// 取出来没刷成的不回队（过一会儿就过期，不阻塞）。
        /// </summary>
        private bool ContinueBrood(CharacterMainControl player, int playerScene, float now)
        {
            if (!ecology.BroodPending) return false;
            lastBlock = BestiaryRules.CanSpawnFollower(aliveCap, census, frozen);
            if (lastBlock != BestiarySpawnBlock.None) return true;
            BestiaryBroodRequest brood;
            if (!ecology.TakeBrood(out brood)) return false;
            attempts++;
            Vector3 position;
            if (!TryBroodPoint(brood.At, out position))
            {
                lastBlock = BestiarySpawnBlock.NoPoint;
                return true;
            }
            lastSpawnAt = now;
            BestiaryMember leader = brood.Kind == BestiaryBroodKind.Summon && brood.Parent != null && brood.Parent.Alive ? brood.Parent : null;
            Spawn(brood.Family, PickSource(brood.Family), position, playerScene, Facing(player.transform.position, position), leader, 0, brood);
            if (brood.Kind == BestiaryBroodKind.Summon) BestiaryAbilityFx.AffixSummon(position, false);
            return true;
        }

        /// <summary>幼体刷点：本体身边按补手下的散列方向取，吸到可走面、从本体那里真走得到（不隔墙）；都不行就本体脚下。</summary>
        private bool TryBroodPoint(Vector3 at, out Vector3 position)
        {
            for (int k = 0; k < BestiaryRules.MaxFollowerTries; k++)
            {
                float dx, dz;
                BestiaryRules.FollowerOffset(Seed, attempts, k, out dx, out dz);
                float scale = BestiaryMechanicJudge.BroodSpread / Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz));
                if (SpawnPositionHelper.TryResolveReachableFrom(new Vector3(at.x + dx * scale, at.y, at.z + dz * scale), at, 1.5f, 0f, out position)
                    && FieldAdventureRoute.IsWalkable(at, position))
                    return true;
                unreachable++;
            }
            return SpawnPositionHelper.TryResolveReachableFrom(at, at, 1.5f, 0f, out position);
        }

        /// <summary>造怪第 1–2 步的补充（在 BestiaryActors.Tune 之后、官方创建之前）：盲听改视距与听力；代刷的按幼体倍率缩生命与经验。</summary>
        private static void TuneMechanics(CharacterRandomPreset clone, BestiaryFamily family, BestiaryBroodRequest brood)
        {
            BestiaryGait gait = BestiaryMechanicRules.FindGait(family.Gait);
            if (gait != null && gait.Id == "blind_hearing")
            {
                clone.sightDistance = BestiaryMechanicJudge.BlindSight(gait, clone.sightDistance);
                clone.hearingAbility = BestiaryMechanicJudge.BlindHearing(gait, clone.hearingAbility);
            }
            if (brood.Kind == BestiaryBroodKind.None || !(brood.Health > 0f)) return;
            clone.health *= brood.Health;
            clone.exp = Mathf.Max(1, Mathf.RoundToInt(clone.exp * brood.Health));
        }

        /// <summary>召唤出来的：本体倒下或被收回就散（当场收回）。每秒 Tick 调，O(存活数)。</summary>
        private void DismissOrphans()
        {
            for (int i = live.Count - 1; i >= 0; i--)
            {
                Live m = live[i];
                BestiaryMember member = m.Member;
                if (member == null || !member.Alive || !BestiaryEcology.Orphaned(member)) continue;
                BestiaryAbilityFx.Puff(member.Character.transform.position, BestiaryFxStyle.Ink);
                Recall(i, m);
            }
        }

#if BOSSRUSH_DEV
        /// <summary>只读：这一趟某个机制生效过几次（全自动验收 assert:mech_ge）。</summary>
        internal int DevMechanicUses(BestiaryMechanic mechanic) { return ecology.DevMechanicUses(mechanic); }

        /// <summary>只读：机制库的清理残留（全自动验收 assert:mech_clean；出击关了也读得到，习性层对象还在）。</summary>
        internal string DevMechanicResidue(out int states, out bool playerEffects, out bool listening)
        {
            return ecology.DevMechanicResidue(out states, out playerEffects, out listening);
        }

        /// <summary>全自动验收 bestiary_trigger：把这只的这条机制当场触发一次（只改这一趟的内存）。</summary>
        internal string DevTriggerMechanic(BestiaryMechanic mechanic, BestiaryMember member, CharacterMainControl player)
        {
            return disposed ? "raid_closed" : ecology.DevTrigger(mechanic, member, player);
        }

        /// <summary>F3 百兽志测试台：不看仇恨、距离、冷却，让这只冲着主角把专属招式放一次（只改这一趟的内存）。</summary>
        internal string DevCastAbility(BestiaryMember member, CharacterMainControl player)
        {
            return disposed ? "raid_closed" : ecology.DevCastAbility(member, player);
        }

        /// <summary>全自动验收 ability：伏击型已在镜头外现过身的再潜下去，等主角走近照常现身（只改这一趟的内存）。</summary>
        internal string DevRearmAmbush(BestiaryMember member)
        {
            return disposed ? "raid_closed" : ecology.DevRearmAmbush(member);
        }
#endif
    }
}
