// ============================================================================
// CoopReplicaPreset.cs - 联机客机：给本 Mod 敌人的复刻补一份「名片」（官方血条读的预设）
// ============================================================================
// 原生联机模组只把预设的资源名发给客机，客机按名字去找。本 Mod 的敌人用的是房主运行时克隆出来的预设，
// 客机找不到，复刻的 characterPreset 就是空的，官方血条因此把名字和 Boss 图标一起藏掉。
// 房主把真正的名字键、图标、是不是 Boss 跟经验同一张表发过来（CoopEnemyExp.cs），这里照着做一份只带这几样的预设挂上去。
//   - 只补空的（或原生退而用了主角预设的）；原生已经找到预设的一律不动。
//   - 只认本 Mod 自己的名字键；本机没有这条文字时不补，免得血条上出现星号包着的键名。
//   - 名字里带「(Clone)」：Boss 池扫描靠它跳过运行时预设。不带模型，不能拿去生成角色。
// ============================================================================

using System;
using System.Collections.Generic;
using SodaCraft.Localizations;
using UnityEngine;

namespace BossRush
{
    /// <summary>一张名片：名字键、图标类型、标记位、阵营。Key 为空表示没有。</summary>
    internal struct CoopReplicaCard
    {
        internal const int ShowName = 1, Boss = 2;
        internal string Key;
        internal int CharacterIconType, Flags, Side;

        internal bool Same(CoopReplicaCard other)
        {
            return CharacterIconType == other.CharacterIconType && Flags == other.Flags && Side == other.Side && string.Equals(Key, other.Key, StringComparison.Ordinal);
        }
    }

    internal sealed class CoopReplicaPreset
    {
        private const int LongestKey = 96, MostPresets = 256;
        private readonly Dictionary<string, CharacterRandomPreset> made = new Dictionary<string, CharacterRandomPreset>(StringComparer.Ordinal);

        /// <summary>本 Mod 起的名字键（含三只老 Boss 的旧键）。官方预设的克隆不在内，那些照原生的来。</summary>
        internal static bool Ours(string key)
        {
            return !string.IsNullOrEmpty(key) && key.Length <= LongestKey
                && (key.StartsWith("BossRush_", StringComparison.Ordinal) || CodexBossCatalog.IsCustomBossKey(key));
        }

        /// <summary>房主：读这只敌人的名片。自己人、官方名字的返回空名片。</summary>
        internal static CoopReplicaCard Read(CharacterMainControl who)
        {
            var card = new CoopReplicaCard();
            CharacterRandomPreset preset = who.characterPreset;
            if (preset == null || who.Team == Teams.player || !Ours(preset.nameKey)) return card;
            card.Key = preset.nameKey;
            card.Flags = (preset.showName ? CoopReplicaCard.ShowName : 0) | (preset.isBoss ? CoopReplicaCard.Boss : 0);
            card.Side = (int)who.Team;
            if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                card.CharacterIconType = (int)(CharacterIconTypes)BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.GetValue(preset);
            return card;
        }

        /// <summary>网络来的名片：图标、阵营不认识的不要。</summary>
        internal static bool Valid(CoopReplicaCard card)
        {
            return Ours(card.Key) && Enum.IsDefined(typeof(CharacterIconTypes), card.CharacterIconType) && Enum.IsDefined(typeof(Teams), card.Side);
        }

        /// <summary>客机：复刻没有预设时挂上名片。返回 true 表示这一次刚换上，血条要重写一次名字。</summary>
        internal bool Apply(CharacterMainControl who, CoopReplicaCard card)
        {
            if (string.IsNullOrEmpty(card.Key)) return false;
            string id = card.Key + "|" + card.CharacterIconType + "|" + card.Flags + "|" + card.Side;
            CharacterRandomPreset preset;
            made.TryGetValue(id, out preset);
            CharacterRandomPreset current = who.characterPreset;
            if (current != null)
            {
                if (ReferenceEquals(current, preset)) return false;
                CharacterMainControl main = CharacterMainControl.Main;
                bool borrowed = main != null && ReferenceEquals(current, main.characterPreset);
                if (!borrowed && !made.ContainsValue(current)) return false;
            }
            if (preset == null)
            {
                if (made.Count >= MostPresets && !made.ContainsKey(id)) return false;
                // 自定义敌人仅使用本模组注入的本地化键。文本还没有注入时等下一次快照。
                string text;
                if (!LocalizationManager.TryGetOverrideText(card.Key, out text) || string.IsNullOrEmpty(text)) return false;
                preset = Make(card);
                made[id] = preset;
            }
            who.characterPreset = preset;
            return true;
        }

        private static CharacterRandomPreset Make(CoopReplicaCard card)
        {
            CharacterRandomPreset preset = ScriptableObject.CreateInstance<CharacterRandomPreset>();
            preset.name = "BossRush_CoopReplica(Clone) " + card.Key;
            preset.nameKey = card.Key;
            preset.showName = (card.Flags & CoopReplicaCard.ShowName) != 0;
            preset.isBoss = (card.Flags & CoopReplicaCard.Boss) != 0;
            preset.team = (Teams)card.Side;
            if (BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(preset, (CharacterIconTypes)card.CharacterIconType);
            return preset;
        }

        /// <summary>换图、断线、卸载：做过的全部销毁。</summary>
        internal void Clear()
        {
            foreach (CharacterRandomPreset preset in made.Values)
                if (preset != null) UnityEngine.Object.Destroy(preset);
            made.Clear();
        }
    }
}
