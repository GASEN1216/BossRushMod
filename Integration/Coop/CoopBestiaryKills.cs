// ============================================================================
// CoopBestiaryKills.cs - 联机：百兽志击杀按人记账
// ============================================================================
// 百兽志的怪只在房主这台机器上带 BestiaryMember，客机的复刻体认不出是哪一家，所以击杀一律由房主分账：
// BestiaryLedger.CollectKill 过完全部过滤后问 Settle，打倒它的人和打中过它的人各记一只。
// 房主自己的那一只照旧记本机；队友的经 CoopPersonalProgressRuntimeModule 的个人收据送过去，由他们各自的 BestiaryLedger.RecordKill 记，
// 图鉴、旗帜进度、岚染计数和读这些数的任务都跟着各人自己的存档走。
// 单机时 Settle 恒为「记本机」，Touch 一次判断就返回，不分配。
// 掉落是全队共享的地上物：房主没出手的家族不进房主的账，「第一次打倒必掉蓝图」就由 TeamDowned 记住这个房间里已经掉过一次。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class CoopBestiaryKills
    {
        /// <summary>一只怪最多记这么多位打中过它的人（比联机房间的人数上限宽）。</summary>
        internal const int MostTouchers = 8;
        /// <summary>家族 id 最长这么多字；收到更长的当坏包。</summary>
        private const int LongestId = 64;

        /// <summary>联机房主：这一下是队友打的（别的玩家在这台机器上的代理角色）。单机与客机恒为假。</summary>
        internal static bool ByTeammate(CharacterMainControl killer)
        {
            return killer != null && BossRushCoop.IsHost && !killer.IsMainCharacter && BossRushCoop.IsPlayer(killer);
        }

        /// <summary>
        /// 联机房主：记下谁打中过这只（BestiaryEcology.ReactToHurt 每次挨打调一次）。伙伴打中的算它主人的。
        /// 第一次建表时已经在更早的时候被打中过（FirstPlayerHitAt 不是这一下）的，只可能是开房之前房主自己打的：先把房主补进去。
        /// </summary>
        internal static void Touch(BestiaryMember member, CharacterMainControl attacker)
        {
            if (!BossRushCoop.IsHost || member == null) return;
            string who = OwnerOf(attacker);
            if (who == null) return;
            List<string> touchers = member.Touchers;
            if (touchers == null)
            {
                member.Touchers = touchers = new List<string>(2);
                if (member.PlayerTouched && member.FirstPlayerHitAt < Time.time) touchers.Add(BossRushCoop.LocalPlayerId);
            }
            if (touchers.Count >= MostTouchers || touchers.Contains(who)) return;
            touchers.Add(who);
        }

        /// <summary>
        /// CollectKill 过完过滤、要记一只时调。返回本机要不要记这一只。
        /// 单机恒为真。客机恒为假：客机的账只收房主分来的，免得本机的死亡事件再记一遍。
        /// 房主：打倒它的和打中过它的各分一只；没有人认领（只被认不出主人的东西打过）时照旧记房主。
        /// </summary>
        internal static bool Settle(BestiaryMember member, CharacterMainControl killer, string id, bool storm)
        {
            if (!BossRushCoop.IsConnected) return true;
            if (!BossRushCoop.IsHost) return false;
            string local = BossRushCoop.LocalPlayerId, by = OwnerOf(killer);
            List<string> touchers = member != null ? member.Touchers : null;
            int count = touchers != null ? touchers.Count : 0;
            // 打中过却没有表：是开房之前房主自己打的（开房后每一下都会建表），队友进来一击补刀时房主那一只照记。
            bool mine = member != null && member.PlayerTouched && touchers == null, claimed = mine;
            for (int i = -1; i < count; i++)
            {
                string who = i < 0 ? by : touchers[i];
                if (who == null || (i >= 0 && who == by)) continue;
                claimed = true;
                if (who == local) mine = true;
                else CoopPersonalProgressRuntimeModule.BestiaryKill(who, id, storm);
            }
            if (mine || !claimed) return true;
            CoopPersonalProgressRuntimeModule.BestiaryTeamDown(BestiaryLedgerRules.FirstKillKey(id, storm));
            return false;
        }

        /// <summary>
        /// 联机房主：这个房间里队友打倒过这一种、但没进房主自己的账（key 是 BestiaryLedgerRules.FirstKillKey）。
        /// 掉落的「第一次打倒」据此补判，免得房主没出手的家族每一只都按第一次掉蓝图。
        /// </summary>
        internal static bool TeamDowned(string key)
        {
            return CoopPersonalProgressRuntimeModule.BestiaryTeamDowned(key);
        }

        /// <summary>
        /// 队友这头收到房主分来的一只。返回 true 表示这张收据处理完了（记上了，或者这一只本来就记不了）；
        /// 返回 false 让房主过会儿重发，只用在百兽志统计还没读进来的时候。
        /// 读不动的档、不认识的家族与单机一个口径：这一只不记，也不让房主一直重发。
        /// 只加击杀数，不动「第一次打倒」：地上掉不掉蓝图是按房主的存档算的，队友自己那次必掉要留给他自己的档。
        /// </summary>
        internal static bool Apply(string id, bool storm)
        {
            if (string.IsNullOrEmpty(id) || id.Length > LongestId) return true;
            BestiarySlot slot = BestiarySlot.Common;
            if (id == BestiaryMapChampion.BossId) storm = false;
            else
            {
                BestiaryFamily family = BestiaryData.Catalog != null ? BestiaryData.Catalog.Family(id) : null;
                if (family == null) return true;
                slot = family.Slot;
            }
            if (BestiaryLedger.Data == null) return false;
            BestiaryLedger.RecordKill(id, storm, slot, false);
            return true;
        }

        /// <summary>
        /// 队友这头收到「地图里的龙裔遗族倒了」：记进自己的档（焚天龙皇进风暴区的前置）。返回值口径同 Apply：
        /// 已经记过的、写不了的档都算处理完，这一次没写进去的等房主重发。
        /// </summary>
        internal static bool ApplyDescendantSlain()
        {
            BestiarySaveData data = BestiaryLedger.Data;
            if (data == null) return false;
            if (data.DescendantSlainInMap || BestiaryLedger.HasWriteBarrier || BestiaryLedger.IsStoreFaulted) return true;
            return BestiaryLedger.MarkDescendantSlain();
        }

        /// <summary>
        /// 这个角色的账记在哪位玩家头上：房主本人是房主，队友的代理角色是那位队友，伙伴是它的主人，其余为空。
        /// 联机时每位玩家的伙伴真身都在房主这台机器上，不能一见伙伴就算房主的。
        /// </summary>
        private static string OwnerOf(CharacterMainControl c)
        {
            if (c == null) return null;
            if (c.IsMainCharacter) return BossRushCoop.LocalPlayerId;
            if (PetNestCompanionAgent.IsCompanionHealth(c.Health))
            {
                PetNestCompanionAgent pet = c.GetComponent<PetNestCompanionAgent>();
                return pet != null ? BossRushCoop.GetPlayerId(pet.Master) : null;
            }
            return BossRushCoop.GetPlayerId(c);
        }
    }
}
