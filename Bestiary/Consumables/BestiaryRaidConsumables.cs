// ============================================================================
// BestiaryRaidConsumables.cs - 消耗品要的出击读数与诱饵的改判（PC1；BestiaryRaid 的 partial，BestiaryRaid.cs 本身一行不改）
// ============================================================================
// 诱饵（计划 6.3、名册 2.2）：开图时每个稀有家族按 chance（35%）掷一次（BestiaryRaid 构造里的 rareRolled）。用了诱饵，
//   同一个种子、同一个家族下标、同一个随机数改按 70% 判（BestiaryConsumableRules.LureRolls）：开图掷中的保持掷中，没中的看同一个数
//   是否落在 70% 以内；不重掷（重掷会变成 1 − 0.65 × 0.3 = 80.5%）。只改这一趟的内存，不写存档；一趟只认一个。
// 其余是只读访问器：消耗品运行时（BestiaryConsumables.cs）要的本趟成员、官方角色清点与家族表。
// ============================================================================

using System.Collections.Generic;

namespace BossRush
{
    internal sealed partial class BestiaryRaid
    {
        /// <summary>本趟用过诱饵没有（一趟只认一个；第二个判成不能用、不扣）。</summary>
        private bool lureUsed;

        internal bool LureUsed { get { return lureUsed; } }

        /// <summary>本趟稀有已经刷出的只数（与 BestiaryRules.Eligible 的 RareSpawned 同一个数）。</summary>
        internal int RareOut { get { return slotSpawned[(int)BestiarySlot.Rare]; } }

        /// <summary>本趟参与的稀有家族数（底模都找不到的家族不在 families 里）。</summary>
        internal int RareFamilies
        {
            get
            {
                int n = 0;
                for (int i = 0; i < families.Count; i++) if (families[i].Slot == BestiarySlot.Rare) n++;
                return n;
            }
        }

        /// <summary>消耗品读本趟的习性层（蜡烛 / 烟赶怪、潮苔膏 / 暖炉贴解除、道钉夹找脚底下的怪）。</summary>
        internal BestiaryEcology Ecology { get { return ecology; } }

        /// <summary>官方角色清点（含 Mod 图守备队与地图版 Boss）：道钉夹也夹官方敌人。</summary>
        internal IList<CharacterMainControl> OfficialCharacters { get { return roster.Officials; } }

        /// <summary>
        /// 用诱饵：每个稀有家族按同一个数改判 70%（BestiaryConsumableRules.AfterLure），记「本趟已用」。返回因此新掷中的家族数。
        /// 能不能用由 BestiaryConsumableRules.Judge 先判（稀有已出、已用过都到不了这里）。
        /// </summary>
        internal int ApplyLure()
        {
            lureUsed = true;
            int gained = 0;
            for (int i = 0; i < families.Count; i++)
            {
                BestiaryFamily family = families[i];
                if (family.Slot != BestiarySlot.Rare) continue;
                bool after = BestiaryConsumableRules.AfterLure(rareRolled[i], Seed, i, family.Chance);
                if (after && !rareRolled[i]) gained++;
                rareRolled[i] = after;
            }
            ModBehaviour.DevLog(BestiaryData.LogPrefix + "诱饵：稀有改按 70% 判，新掷中 " + gained + " 个家族，rare=" + RareHere);
            return gained;
        }

#if BOSSRUSH_DEV
        /// <summary>F3 全自动：诱饵用例前后存取「本趟稀有掷中」与「已用诱饵」「稀有已出」，跑完按原样写回（只改这一趟的内存）。</summary>
        internal bool[] DevRareRolled() { return (bool[])rareRolled.Clone(); }

        internal void DevRestoreLure(bool[] rolled, bool used, int rareOut)
        {
            if (rolled != null && rolled.Length == rareRolled.Length) System.Array.Copy(rolled, rareRolled, rolled.Length);
            lureUsed = used;
            slotSpawned[(int)BestiarySlot.Rare] = rareOut;
        }

        /// <summary>F3 全自动：把「本趟稀有已出」临时写成 n（诱饵的「稀有已出时用不了」那一条）。</summary>
        internal void DevSetRareOut(int n) { slotSpawned[(int)BestiarySlot.Rare] = n; }

        internal void DevSetLureUsed(bool used) { lureUsed = used; }
#endif
    }
}
