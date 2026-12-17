using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Utilities;

namespace BossRush
{
    internal static class MoonwatchCombatTuning
    {
        internal sealed class Identity
        {
            internal readonly string Marker, Key, NameCN, NameEN, BossId, Music;
            internal readonly int Life;
            internal string Name { get { return L10n.T(NameCN, NameEN); } }

            internal Identity(string marker, string id, string cn, string en, int life, string bossId)
            {
                Marker = marker;
                Key = "BossRush_Moonwatch_" + id;
                NameCN = cn;
                NameEN = en;
                Life = life;
                BossId = bossId;
                Music = life >= 1400 ? "Moonwatch" + id : null;
            }
        }

        internal static readonly Identity[] Bosses =
        {
            new Identity("watch-49", "Captain", "卫队长 · 闸刀", "Captain Breaker", 1800, MapBossIds.MoonwatchCaptain),
            new Identity("baitouweng", "Baitouweng", "白头翁", "Old Greyhead", 1400, MapBossIds.MoonwatchBaitouweng),
            new Identity("taosuo", "Lasso", "套索", "Lasso", 1400, MapBossIds.MoonwatchLasso),
            new Identity("zuodihu", "Zuodihu", "坐地虎", "Racketeer", 1400, MapBossIds.MoonwatchZuodihu),
            new Identity("jinlaba", "Jinlaba", "金喇叭", "Golden Horn", 1400, MapBossIds.MoonwatchJinlaba),
            new Identity("wangshu", "Wangshu", "望舒", "Wangshu", 1600, MapBossIds.MoonwatchWangshu),
            new Identity("genjiao", "Tailer", "跟脚", "Tailer", 700, MapBossIds.MoonwatchTailer),
            new Identity("baopo", "Blaster", "爆破手", "Blaster", 700, MapBossIds.MoonwatchBlaster),
            new Identity("jugong", "Sawyer", "锯工", "Sawyer", 700, MapBossIds.MoonwatchSawyer),
            new Identity("shaozi", "Whistler", "哨子", "Whistler", 700, MapBossIds.MoonwatchWhistler),
            new Identity("feimao", "Roofcat", "飞猫", "Roof Cat", 700, MapBossIds.MoonwatchRoofcat),
            new Identity("chaofeng", "Pawnbroker", "朝奉", "Pawnbroker", 700, MapBossIds.MoonwatchPawnbroker),
            new Identity("buxian", "Wirer", "布线师傅", "Wirer", 700, MapBossIds.MoonwatchWirer),
            new Identity("dabasiji", "Busdriver", "大巴司机", "Coach Driver", 700, MapBossIds.MoonwatchBusdriver),
            new Identity("tashao", "Towerscope", "塔哨", "Tower Scope", 700, MapBossIds.MoonwatchTowerscope),
            new Identity("xinhao", "Signalman", "信号员", "Signalman", 700, MapBossIds.MoonwatchSignalman),
        };

        internal static Identity ByKey(string key)
        {
            if (!MoonwatchRaidScene.Enabled || key == null || !key.StartsWith("BossRush_Moonwatch_", StringComparison.Ordinal)) return null;
            foreach (var row in Bosses) if (row.Key == key) return row;
            return null;
        }

        internal static Identity ByMarker(string marker)
        {
            foreach (var row in Bosses) if (row.Marker == marker) return row;
            return null;
        }

        internal enum Role { Patrol, Trooper, Sentry, Repair, Plant, Escort, Transport, TaskForce, Warden, Gang, Ash, Poacher, VisitorGuard, Museum, Observatory }
        internal static void Localize()
        {
            foreach (var row in Bosses) LocalizationHelper.InjectLocalization(row.Key, row.Name);
            string[] names = { L10n.T("巡坝员","Dam Patroller"), L10n.T("守备兵","Garrison Trooper"),
                L10n.T("岗楼哨兵","Tower Sentry"), L10n.T("抢修工","Repair Crew"),
                L10n.T("厂房警卫","Plant Guard"), L10n.T("卫队","Captain's Escort"), L10n.T("押运员","Escort Guard") };
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Warden", L10n.T("集市保安", "Market Warden"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Gang", L10n.T("老街散兵", "Street Gang"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Ash", L10n.T("灰场巡查员", "Ash Patrol"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Poacher", L10n.T("盗猎团伙", "Poachers"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_VisitorGuard", L10n.T("休班守备", "Off-Duty Guard"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Museum", L10n.T("景区保安", "Scenic Security"));
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Observatory", L10n.T("测月站卫队", "Station Guard"));
            for (int i = 0; i < names.Length; i++)
                LocalizationHelper.InjectLocalization("BossRush_Moonwatch_" + (Role)i, names[i]);
        }

        internal static Role Post(int index)
        {
            if (index == 7 || index == 24) return Role.Sentry;
            if (index == 14 || index == 25 || index == 26 || index == 30 || index == 40 || index == 41 || index == 53) return Role.Repair;
            if (index >= 50 && index <= 52) return Role.Escort;
            if (index >= 8 && index <= 10 || index >= 45 && index <= 48) return Role.Plant;
            if (index >= 1 && index <= 3 || index >= 31 && index <= 35 || index == 38 || index == 39) return Role.Patrol;
            return Role.Trooper;
        }

        internal static string Source(Identity boss, Role role)
        {
            if (role == Role.TaskForce) return "EnemyPreset_USEC_HiddenWareHouse";
            if (boss != null && boss.Marker == "watch-49") return "EnemyPreset_Boss_PMCLeader";
            if (role == Role.Museum) return "EnemyPreset_Scav_Melee";
            if (role == Role.Repair) return "EnemyPreset_Scav_Melee";
            if (role == Role.Patrol || role == Role.Gang) return "EnemyPreset_Scav_low";
            if (role == Role.Trooper && boss == null) return "EnemyPreset_Scav_low_ak74";
            return "EnemyPreset_Scav";
        }

        // 隔离进程读回 1482、1511、1366 的品质为 4、9、4。只排除 1511，不改官方表。
        private static void TrimCaptainLoot(CharacterRandomPreset clone)
        {
            var field = typeof(CharacterRandomPreset).GetField("itemsToGenerate", BindingFlags.Instance | BindingFlags.NonPublic);
            var source = field?.GetValue(clone) as List<RandomItemGenerateDescription>;
            if (source == null) throw new MissingFieldException("CharacterRandomPreset.itemsToGenerate");
            var filtered = new List<RandomItemGenerateDescription>(source.Count);
            foreach (var group in source)
            {
                var row = group;
                if (row.randomFromPool && row.itemPool?.entries != null && row.itemPool.entries.Exists(e => e.value.itemTypeID == 1511))
                {
                    var pool = new RandomContainer<RandomItemGenerateDescription.Entry>();
                    foreach (var e in row.itemPool.entries)
                        if (e.value.itemTypeID != 1511) pool.entries.Add(e);
                    if (pool.entries.Count == 0) continue;
                    pool.RefreshPercent();
                    row.itemPool = pool;
                }
                filtered.Add(row);
            }
            field.SetValue(clone, filtered);
        }

        internal static void Tune(CharacterRandomPreset clone, Identity boss, Role role)
        {
            clone.dropBoxOnDead = true;
            clone.setActiveByPlayerDistance = false;
            clone.team = role == Role.TaskForce ? Teams.usec : Teams.scav;
            if (role == Role.TaskForce) return;
            clone.isBoss = boss != null;
            clone.nameKey = boss != null ? boss.Key : "BossRush_Moonwatch_" + role;
            clone.showName = clone.showHealthBar = true;
            clone.patrolRange = 3f;
            bool plant = role == Role.Plant || role == Role.Escort || role == Role.Warden || role == Role.Observatory;
            if (boss != null)
            {
                clone.health = boss.Life;
                if (boss.Marker == "watch-49") TrimCaptainLoot(clone);
                clone.forceTracePlayerDistance = 0;
                clone.specialAttachmentBases = new System.Collections.Generic.List<AISpecialAttachmentBase>();
            }
            else clone.health *= plant ? 2.6f : role == Role.Trooper ? 2.2f : 1.8f;
            float strength = plant || boss != null ? 1.45f : 1.4f;
            clone.damageMultiplier *= strength;
            clone.setMeleeDamageMultiplier = true;
            clone.meleeDamageMultiplier *= strength;
            clone.reactionTime /= 1.4f;
            clone.shootDelay /= 1.4f;
            clone.gunScatterMultiplier /= 1.3f;
        }
    }
}
