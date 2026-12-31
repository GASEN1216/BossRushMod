using System;
using System.Collections.Generic;

namespace BossRush
{
    internal enum MyriadPost { Guard, Artisan, Ranger, Watchman, Marksman, Puppet, Mover, Pusher,
        Drummer, Escort, Turf, Named }
    internal enum MyriadChief { None, Drum, Mirror, Shadow, Drawers, Beam, Gates, NightWatch,
        Lanterns, Abacus, BackGunner, InkLine, Strings }
    internal enum MyriadTurf { None, EastTiles, WestTiles, SunDeck, Weaving, Dyeing, School,
        SouthStore, NorthStore }

    /// <summary>一个名额对应一个可死亡的身体。搬屋、休眠和恢复时按 Id 对账，不按当前所在格重算。</summary>
    internal sealed class MyriadSlot
    {
        internal readonly int Id;
        internal readonly MyriadDeck Deck;
        internal readonly MyriadPost Post;
        internal readonly MyriadChief Chief;
        internal readonly MyriadTurf Turf;
        internal readonly int Member;
        internal readonly string Preset, NameKey;
        internal readonly SkyIslandEnemyTier Tier;
        internal readonly SkyIslandCombatBaseline Baseline;

        // 木头人与鼓手由原名额派出。门神共用一个头目身份、两个身体，击杀奖励按整组算。
        internal bool VaultGuard { get { return Post == MyriadPost.Puppet && Deck == MyriadDeck.Gallery; } }

        internal MyriadChief Follows
        {
            get
            {
                if (Post == MyriadPost.Puppet && Deck == MyriadDeck.Well) return MyriadChief.Strings;
                if (Post == MyriadPost.Drummer) return MyriadChief.Drum;
                return MyriadChief.None;
            }
        }

        internal MyriadSlot(int id, MyriadDeck deck, MyriadPost post, int member, string preset,
            MyriadChief chief, MyriadTurf turf)
        {
            Id = id;
            Deck = deck;
            Post = post;
            Chief = chief;
            Turf = turf;
            Member = member;
            Preset = "EnemyPreset_" + preset;
            if (post == MyriadPost.Turf)
            {
                Tier = SkyIslandEnemyTier.Chief;
                return; // 地盘头目用原版预设的属性和名字。
            }
            Baseline = SkyIslandCombatBalance.Find(Preset);
            if (post == MyriadPost.Named)
            {
                NameKey = "BossRush_Myriad_" + chief;
                Tier = MyriadCombatTuning.Life(chief) >= 1400 ? SkyIslandEnemyTier.Lord : SkyIslandEnemyTier.Chief;
                return;
            }
            NameKey = "BossRush_Myriad_" + post;
            Tier = post == MyriadPost.Marksman || post == MyriadPost.Mover || post == MyriadPost.Ranger ||
                post == MyriadPost.Drummer || post == MyriadPost.Escort ? SkyIslandEnemyTier.Elite : SkyIslandEnemyTier.Scav;
        }
    }

    /// <summary>内容规划 §4、§5。仅建一次固定名册，开局不抽第二份；不存活人或 Unity 引用。</summary>
    internal static class MyriadCombatTuning
    {
        internal const int ActiveLimit = 16;
        internal static readonly IReadOnlyList<MyriadSlot> Roster = BuildRoster();

        // 假金库的三具木人不能因满员而缺席。只预留还活着、尚未登场或已离场的身体。
        // 同趟重返用原实例，死亡立即归还名额。井底木人跟牵木头的同行，不受开门条件限制。
        internal static int Available(MyriadDeck current, int pendingVault, MyriadSlot next)
        {
            return current == MyriadDeck.Gallery && !next.VaultGuard ? ActiveLimit - pendingVault : ActiveLimit;
        }

        // ST-05 与 ST-09 用互不重叠的守屋人名额。水房、戏台、更房及三处双人闲谈保留原岗。
        private static readonly int[] Guards = {0,2,3,4,5,6,7,8,9,10,11,2,11,14,15,17,17,22};
        internal static int GuardStation(int member, bool halfRack, bool tea, out int seat)
        {
            seat = -1;
            if (halfRack && member >= 3 && member <= 6)
            {
                seat = member - 3;
                return 4;
            }
            if (tea)
            {
                if (member == 7) seat = 0;
                if (member == 13 || member == 14) seat = member - 12;
                if (member == 17) seat = 3;
                if (seat >= 0) return 19;
            }
            return Guards[member];
        }

        internal static int Life(MyriadChief chief)
        {
            switch (chief)
            {
                case MyriadChief.Drum: return 1800;
                case MyriadChief.Mirror:
                case MyriadChief.Shadow:
                case MyriadChief.Drawers:
                case MyriadChief.Beam:
                case MyriadChief.Gates: return 1400;
                case MyriadChief.NightWatch:
                case MyriadChief.Lanterns:
                case MyriadChief.Abacus:
                case MyriadChief.BackGunner:
                case MyriadChief.InkLine:
                case MyriadChief.Strings: return 1000;
                default: throw new ArgumentOutOfRangeException(nameof(chief));
            }
        }

        private static IReadOnlyList<MyriadSlot> BuildRoster()
        {
            var slots = new List<MyriadSlot>(111);
            void Add(MyriadDeck deck, MyriadPost post, int count, string preset,
                MyriadChief chief = MyriadChief.None, MyriadTurf turf = MyriadTurf.None)
            {
                for (int i = 0; i < count; i++)
                    slots.Add(new MyriadSlot(slots.Count, deck, post, i, preset, chief, turf));
            }
            void Turf(MyriadDeck deck, MyriadTurf turf, string preset)
            {
                Add(deck, MyriadPost.Turf, 1, preset, turf: turf);
                Add(deck, MyriadPost.Escort, 1, "Boss_Grenade", turf: turf);
            }

            Add(MyriadDeck.Eaves, MyriadPost.Ranger, 10, "Boss_Hunter");
            Add(MyriadDeck.Eaves, MyriadPost.Named, 1, "Boss_3Shot", MyriadChief.BackGunner);
            Turf(MyriadDeck.Eaves, MyriadTurf.EastTiles, "Boss_Speedy_Ice");
            Turf(MyriadDeck.Eaves, MyriadTurf.WestTiles, "Boss_Snow_Fleeze");
            Turf(MyriadDeck.Eaves, MyriadTurf.SunDeck, "Boss_PMCLeader");

            Add(MyriadDeck.Gallery, MyriadPost.Guard, 18, "Boss_Vida");
            Add(MyriadDeck.Gallery, MyriadPost.Watchman, 8, "Boss_Speedy");
            Add(MyriadDeck.Gallery, MyriadPost.Marksman, 8, "Boss_3Shot");
            Add(MyriadDeck.Gallery, MyriadPost.Puppet, 3, "Boss_Fly");
            Add(MyriadDeck.Gallery, MyriadPost.Mover, 3, "Boss_Killa");
            Add(MyriadDeck.Gallery, MyriadPost.Pusher, 3, "Boss_BALeader");
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_Vida", MyriadChief.Mirror);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_3Shot", MyriadChief.Shadow);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_Grenade", MyriadChief.Drawers);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_Hunter", MyriadChief.Beam);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 2, "Boss_Killa", MyriadChief.Gates);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_Speedy", MyriadChief.NightWatch);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_BALeader", MyriadChief.Lanterns);
            Add(MyriadDeck.Gallery, MyriadPost.Named, 1, "Boss_Vida", MyriadChief.Abacus);
            Turf(MyriadDeck.Gallery, MyriadTurf.Weaving, "Boss_BALeader");
            Turf(MyriadDeck.Gallery, MyriadTurf.Dyeing, "Boss_Snow_BigIce");
            Turf(MyriadDeck.Gallery, MyriadTurf.School, "Boss_Island_UltraMan");

            Add(MyriadDeck.Well, MyriadPost.Guard, 8, "Boss_Vida");
            Add(MyriadDeck.Well, MyriadPost.Artisan, 12, "Boss_Grenade");
            Add(MyriadDeck.Well, MyriadPost.Puppet, 3, "Boss_Fly");
            Add(MyriadDeck.Well, MyriadPost.Mover, 2, "Boss_Killa");
            Add(MyriadDeck.Well, MyriadPost.Named, 1, "Boss_Grenade", MyriadChief.InkLine);
            Add(MyriadDeck.Well, MyriadPost.Named, 1, "Boss_Vida", MyriadChief.Strings);
            Turf(MyriadDeck.Well, MyriadTurf.SouthStore, "Boss_Killa");
            Turf(MyriadDeck.Well, MyriadTurf.NorthStore, "Prison_Boss");

            Add(MyriadDeck.Tower, MyriadPost.Named, 1, "Boss_Tagilla", MyriadChief.Drum);
            Add(MyriadDeck.Tower, MyriadPost.Drummer, 4, "Boss_Grenade");
            return slots.AsReadOnly();
        }

        // COMPAT：只写本次生成的独立克隆。先按共享档位算感知和战斗参数，再按具名头目的总血量分身。
        internal static void Tune(CharacterRandomPreset clone, CharacterRandomPreset source, MyriadSlot slot, float bossHealth)
        {
            if (slot == null) throw new ArgumentNullException(nameof(slot));
            if (!(bossHealth > 0f) || float.IsInfinity(bossHealth)) throw new ArgumentOutOfRangeException(nameof(bossHealth));
            if (source == null || source.name != slot.Preset) throw new ArgumentException("Myriad preset mismatch");
            SkyIslandCombatPreset.Apply(clone, source, slot.Baseline, slot.Tier, bossHealth);
            clone.setActiveByPlayerDistance = false;
            clone.forceTracePlayerDistance = 0f;
            clone.dropBoxOnDead = true;
            if (slot.Post == MyriadPost.Turf) return;
            clone.nameKey = slot.NameKey;
            clone.isBoss = slot.Post == MyriadPost.Named;
            if (clone.isBoss)
            {
                int bodies = slot.Chief == MyriadChief.Gates ? 2 : 1;
                clone.health = (Life(slot.Chief) / bodies) * bossHealth;
            }
        }
    }
}
