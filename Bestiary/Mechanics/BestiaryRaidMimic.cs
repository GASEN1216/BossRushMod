// ============================================================================
// BestiaryRaidMimic.cs - 拟态的点名刷法、失物账与封箱胶带的入口（P11，BestiaryRaid 的 partial）
// ============================================================================
// 拟态（槽位 Mimic，每群系一只，名册 2.4）环带不挑它（BestiaryRules.Eligible 对 Mimic 恒为 false）：开图后第一次轮到时
//   按种子掷一次（BestiaryMechanicJudge.MimicRolled，MimicChance 30%，同一趟结果固定），掷中的在开图后 MimicDelay 秒（20–90）起
//   点名刷一只（每趟至多 MimicPerRaid 只）。刷点与普通刷怪同一个 TryPickPoint（天空岛只认出没点、别的图环带 + 可达 + 真算路），
//   挡法同补手下（BestiaryRules.CanSpawnFollower：存活上限、性能上限 BestiaryCeiling、在途、冻结），挡住时这一秒让给普通刷怪；
//   找不到点也算一次，MimicTries 次都没刷成就这一趟作罢。岚潮后照常可能是岚染变种（Spawn 里同一个掷法），掉落照 BestiaryDrops 的
//   Mimic 来源（一份稀有材料）。不标图钉（Spawn 只给稀有和精英领队标）。装箱子、现形、扑人、胶带定身都在习性层（BestiaryEcologyMechanics*）。
// 失物账（BestiaryLostItems）归这一趟：构造时建、每秒 Tick 一开头记主角所在子场景、Dispose 时先送回没结的再关习性层；
//   习性层经 ecology.Lost 用它（习性层不引用 raid，BestiaryEcologyGuard A4）。
// 封箱胶带（BestiarySealingTapeUsage）经 CanTape / Tape 问习性层。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        /// <summary>掷中的这一趟最多试几秒（找不到点、刷到一半没成都算一次）。</summary>
        private const int MimicTries = 12;

        private BestiaryLostItems lost;
        /// <summary>这一趟的拟态家族下标：-2 还没查，-1 这个群系没有。</summary>
        private int mimicIndex = -2;
        private bool mimicRolled;
        private float mimicDelay;
        private int mimicTries;

        /// <summary>本趟的失物账（CharacterOnDeadPatch 经 BestiaryLostItems.OnCharacterDead 读它）。</summary>
        internal BestiaryLostItems LostItems { get { return lost; } }

        /// <summary>构造末尾调：建失物账、交给习性层。</summary>
        private void OpenMimics()
        {
            lost = new BestiaryLostItems(pins);
            ecology.Lost = lost;
        }

        /// <summary>
        /// 每秒（代刷、事件之后，普通刷怪之前）：掷中的、到点了、还没刷够就点名刷一只拟态。返回真表示这一秒归它（刷了一只或这一秒没找到点）。
        /// </summary>
        private bool ContinueMimic(CharacterMainControl player, int playerScene, float now)
        {
            if (mimicIndex == -2) PlanMimic();
            if (mimicIndex < 0 || !mimicRolled || mimicTries >= MimicTries) return false;
            if (slotSpawned[(int)BestiarySlot.Mimic] >= BestiaryMechanicJudge.MimicPerRaid || now - openedAt < mimicDelay) return false;
            if (BestiaryRules.CanSpawnFollower(aliveCap, census, frozen) != BestiarySpawnBlock.None) return false;
            attempts++;
            mimicTries++;
            Vector3 at = player.transform.position, position;
            int scene;
            BestiaryPointSource source;
            if (!TryPickPoint(at, playerScene, now, out position, out scene, out source))
            {
                lastBlock = BestiarySpawnBlock.NoPoint;
                return true;
            }
            lastSpawnAt = now;
            pendingSource = source;
            Spawn(mimicIndex, PickSource(mimicIndex), position, scene, Facing(at, position), null, 0);
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "拟态：点名刷 " + families[mimicIndex].Id + "（第 " + mimicTries + " 次）");
            return true;
        }

        /// <summary>查这一趟的拟态家族、掷一次、定摆出来的时刻（只做一次）。</summary>
        private void PlanMimic()
        {
            mimicIndex = -1;
            for (int i = 0; i < families.Count; i++)
                if (families[i].Slot == BestiarySlot.Mimic) { mimicIndex = i; break; }
            mimicRolled = mimicIndex >= 0 && BestiaryMechanicJudge.MimicRolled(Seed, BestiaryMechanicJudge.MimicChance);
            mimicDelay = BestiaryMechanicJudge.MimicDelay(Seed);
            if (mimicIndex >= 0)
                ModBehaviour.DevLog(BestiaryData.LogPrefix + "拟态：" + families[mimicIndex].Id + (mimicRolled ? " 这一趟在，开图 " + mimicDelay.ToString("0") + " 秒后摆出来" : " 这一趟不在"));
        }

        /// <summary>封箱胶带能不能用（主角站在 at）：身边 TapeRange 内有一只还活着的拟态。</summary>
        internal bool CanTape(Vector3 at)
        {
            return !disposed && ecology.CanTape(at);
        }

        /// <summary>封箱胶带用上：最近的拟态现形并定住。没有拟态返回 false。</summary>
        internal bool Tape(Vector3 at)
        {
            return !disposed && ecology.Tape(at, Time.time);
        }

        /// <summary>Dispose 里先于习性层调：没结的失物全部送回、退订撤离 / 切图。</summary>
        private void DisposeMimics()
        {
            if (lost != null) lost.Dispose();
        }

#if BOSSRUSH_DEV
        /// <summary>全自动验收：这一趟的拟态家族、掷没掷中、几秒后摆、试了几次、刷了几只。</summary>
        internal string DevMimicPlan()
        {
            if (mimicIndex == -2) PlanMimic();
            return "family=" + (mimicIndex >= 0 ? families[mimicIndex].Id : "none") + ",rolled=" + mimicRolled + ",delay=" + mimicDelay.ToString("0.0")
                + ",tries=" + mimicTries + ",spawned=" + slotSpawned[(int)BestiarySlot.Mimic];
        }

        /// <summary>全自动验收：把这一趟的拟态当场排上（当作掷中、到点、清零次数；刷不刷得出仍走 ContinueMimic 的同一套挡法与刷点）。</summary>
        internal string DevForceMimic()
        {
            if (disposed) return "raid_closed";
            if (mimicIndex == -2) PlanMimic();
            if (mimicIndex < 0) return "no_mimic_family";
            mimicRolled = true;
            mimicDelay = 0f;
            mimicTries = 0;
            slotSpawned[(int)BestiarySlot.Mimic] = 0;
            return null;
        }

        /// <summary>全自动验收：这一趟的拟态家族 id（没有为 null）。</summary>
        internal string DevMimicFamily()
        {
            if (mimicIndex == -2) PlanMimic();
            return mimicIndex >= 0 ? families[mimicIndex].Id : null;
        }

        /// <summary>全自动验收：这一趟拟态槽刷了几只（造出来才算）。</summary>
        internal int DevMimicSpawned { get { return slotSpawned[(int)BestiarySlot.Mimic]; } }

        /// <summary>全自动验收读回习性层的 P11 读数（拟态、胶带、骑乘、吸附遮挡）。</summary>
        internal string DevP11(BestiaryMember member) { return ecology.DevP11(member); }

        /// <summary>全自动验收：主角脸上那片墨（没有为 null）、这一趟用上过几卷胶带、P11 残留。</summary>
        internal BestiaryFxLatchVeil DevVeil { get { return ecology.DevVeil; } }
        internal int DevTapes { get { return ecology.DevTapes; } }
        internal string DevP11Residue(out int residue) { return ecology.DevP11Residue(out residue); }
#endif
    }
}
