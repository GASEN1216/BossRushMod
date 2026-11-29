// ============================================================================
// BossRushCorpseLootboxPairing.cs - 本波 Boss 官方尸体箱按源 Item 精确配对标记
// ============================================================================
// 从 BossRushLootboxInteractables.cs 拆出（大文件行数预算），BossRushLootboxUtility 的 partial。

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static partial class BossRushLootboxUtility
    {
        // ── 本波 Boss 官方尸体箱的精确标记（CR-2026-11-29-001）──
        // 官方 CharacterMainControl.OnDead 先发 BeforeCharacterSpawnLootOnDead，再用 characterItem 调 CreateFromItem 建箱，
        // Health.OnDead 静态广播在这之后。HandleBossDeath 两头都会进（掉落漏斗在建箱前，死亡广播在建箱后），
        // 所以建箱后置记下最近几只箱子，HandleBossDeath 先查记录，查不到再挂一条待配对，谁后到谁完成配对。
        // 只认 CreateFromItem 的源 Item 与这只 Boss 的 CharacterItem 是同一个对象：旁边的原版箱、别的尸体箱、难度奖励箱一概不碰。
        private const int CorpseLootboxPairingFrames = 2;
        private const int CorpseLootboxPendingLimit = 8;

        private struct CorpseLootboxPairing
        {
            internal Item Source;
            internal InteractableLootbox Lootbox;
            internal ModBehaviour Owner;
            internal int Frame;
        }

        private static readonly CorpseLootboxPairing[] RecentCorpseLootboxes = new CorpseLootboxPairing[4];
        private static int recentCorpseLootboxCursor;
        private static readonly List<CorpseLootboxPairing> PendingCorpseLootboxPairings = new List<CorpseLootboxPairing>(4);

        /// <summary>官方 CreateFromItem 后置调：本波 Boss 已先挂了待配对就当场标记，否则记下这只箱子等 HandleBossDeath 来认。</summary>
        internal static void NoteCorpseLootboxCreated(Item source, InteractableLootbox lootbox)
        {
            if (ReferenceEquals(source, null) || lootbox == null)
            {
                return;
            }

            int frame = Time.frameCount;
            for (int i = PendingCorpseLootboxPairings.Count - 1; i >= 0; i--)
            {
                CorpseLootboxPairing pending = PendingCorpseLootboxPairings[i];
                // 先判过期再比源：过了配对窗口的待配对不再认同一个源（CR-2026-11-29-001 复审）
                if (frame - pending.Frame > CorpseLootboxPairingFrames)
                {
                    PendingCorpseLootboxPairings.RemoveAt(i);
                    continue;
                }
                if (ReferenceEquals(pending.Source, source))
                {
                    PendingCorpseLootboxPairings.RemoveAt(i);
                    DecorateLootbox(lootbox, pending.Owner, false);
                    return;
                }
            }

            RecentCorpseLootboxes[recentCorpseLootboxCursor] = new CorpseLootboxPairing { Source = source, Lootbox = lootbox, Frame = frame };
            recentCorpseLootboxCursor = (recentCorpseLootboxCursor + 1) % RecentCorpseLootboxes.Length;
        }

        /// <summary>切场景与竞技场模块卸载时清掉记录与待配对（WavesArenaRuntimeModule 调），不留旧场景的箱子与 Item 引用。</summary>
        internal static void ResetCorpseLootboxPairings()
        {
            Array.Clear(RecentCorpseLootboxes, 0, RecentCorpseLootboxes.Length);
            recentCorpseLootboxCursor = 0;
            PendingCorpseLootboxPairings.Clear();
        }

        /// <summary>
        /// 本波 Boss 死亡时调：只标记官方用它的 CharacterItem 建出的那只尸体箱。
        /// 这只 Boss 没建官方箱（随机奖励箱漏斗接管并已自行标记、无间炼狱不掉箱）就什么也不标。
        /// </summary>
        internal static void DecorateCorpseLootboxOf(ModBehaviour owner, CharacterMainControl character)
        {
            Item source = null;
            try
            {
                source = character != null ? character.CharacterItem : null;
            }
            catch {}

            if (ReferenceEquals(source, null))
            {
                return;
            }

            int frame = Time.frameCount;
            for (int i = 0; i < RecentCorpseLootboxes.Length; i++)
            {
                CorpseLootboxPairing recent = RecentCorpseLootboxes[i];
                if (!ReferenceEquals(recent.Source, source))
                {
                    continue;
                }

                RecentCorpseLootboxes[i] = default(CorpseLootboxPairing);
                if (frame - recent.Frame > CorpseLootboxPairingFrames || recent.Lootbox == null) continue;
                DecorateLootbox(recent.Lootbox, owner, false);
                return;
            }

            for (int i = PendingCorpseLootboxPairings.Count - 1; i >= 0; i--)
            {
                if (frame - PendingCorpseLootboxPairings[i].Frame > CorpseLootboxPairingFrames)
                {
                    PendingCorpseLootboxPairings.RemoveAt(i);
                }
            }
            if (PendingCorpseLootboxPairings.Count >= CorpseLootboxPendingLimit)
            {
                PendingCorpseLootboxPairings.RemoveAt(0);
            }
            PendingCorpseLootboxPairings.Add(new CorpseLootboxPairing { Source = source, Owner = owner, Frame = frame });
        }
    }
}
