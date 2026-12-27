using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Utilities;
using UnityEngine;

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

        /// <summary>
        /// 合龙班三位地盘头目的身份（图鉴收录、锁定卡与立绘按这一行认；招式与配装在 <see cref="MoonwatchCrewRules"/>）。
        /// 不进 <see cref="Bosses"/>：那张表是 16 位具名头目，带地图 Boss 号、奖励序号与专属配乐。
        /// </summary>
        internal static readonly Identity[] Crew =
        {
            new Identity("mixing", "CrewRammer", "合龙班 · 夯", "Closure Crew · Rammer", 1000, null),
            new Identity("village", "CrewCloser", "合龙班 · 合", "Closure Crew · Closer", 1000, null),
            new Identity("w_silo", "CrewBrace", "合龙班 · 顶", "Closure Crew · Brace", 1000, null),
        };

        internal static Identity ByKey(string key)
        {
            if (!MoonwatchRaidScene.Enabled || key == null || !key.StartsWith("BossRush_Moonwatch_", StringComparison.Ordinal)) return null;
            foreach (var row in Bosses) if (row.Key == key) return row;
            foreach (var row in Crew) if (row.Key == key) return row;
            return null;
        }

        internal static Identity ByMarker(string marker)
        {
            foreach (var row in Bosses) if (row.Marker == marker) return row;
            return null;
        }

        /// <summary>
        /// 地盘表（owner 2026-12-17「一小片地盘都要有头目」）。片区按设计稿 layout.js 与各区建筑表划分，避开出生点、撤离点、
        /// 居民家门口、集市和救助站。Holder 是 16 位具名头目的点位名：那片由他守着，本表不再刷人；卫队长那一行例外，
        /// 他不在的那 40% 由本行 Preset 顶上。其余每片每趟刷一位，带 Escorts 名手下。
        /// Preset 是官方 Boss preset（保留官方名字、外形与图鉴立绘，Boss 池准入同天空岛），或望月川原创头目「合龙班」的档案
        /// Crew_Rammer / Crew_Closer / Crew_Brace（owner 2026-12-18：照断风游猎的板子新做，见 <see cref="MoonwatchCrewRules"/>）。
        /// </summary>
        internal sealed class Turf
        {
            internal readonly string Id, Layer, Holder, Preset;
            internal readonly Vector3 At;
            internal readonly int Escorts;

            internal Turf(string id, string layer, string holder, string preset, Vector3 at, int escorts)
            {
                Id = id;
                Layer = layer;
                Holder = holder;
                Preset = preset;
                At = at;
                Escorts = escorts;
            }
        }

        private static Turf Held(string id, string layer, string holder) { return new Turf(id, layer, holder, null, Vector3.zero, 0); }

        private static Turf Chief(string id, string layer, string preset, float x, float y, float z, int escorts)
        {
            return new Turf(id, layer, null, preset, new Vector3(x, y, z), escorts);
        }

        internal static readonly Turf[] Turfs =
        {
            // 坝区核心
            Chief("crest_west", "main", "EnemyPreset_Boss_Shot", 70, 10, 150.4f, 2),          // 坝顶西 · 启闭机房
            Chief("crest_east", "main", "EnemyPreset_Boss_3Shot", 173.5f, 10, 154, 2),        // 坝顶东 · 值班亭
            Chief("island", "main", "EnemyPreset_Boss_ServerGuardian", 108, 2.5f, 103, 2),    // 河心岛 · 中控楼
            Chief("barracks", "main", "EnemyPreset_Boss_Grenade", 42, 5, 107, 2),             // 守备营与岗楼
            Chief("mixing", "main", "Crew_Rammer", 36.7f, 3, 75, 2),                           // 拌合站：合龙班 · 夯
            Chief("switchyard", "main", "EnemyPreset_Boss_SenorEngineer", 175, 6, 124, 2),    // 开关站
            Chief("village", "main", "Crew_Closer", 162, 4.2f, 58.5f, 2),                      // 职工村：合龙班 · 合
            Chief("beach", "main", "EnemyPreset_Boss_RPG", 60, 1.7f, 36, 2),                  // 河滩
            Chief("tollgate", "main", "EnemyPreset_Boss_Roadblock", 24, 2.5f, 12, 2),          // 收费站
            Chief("filmset", "main", "EnemyPreset_Boss_LionHead", 186, 2.5f, 19, 2),           // 片场
            // 西区 · 水泥厂
            Held("kiln", "main", "baitouweng"), Held("ash_yard", "main", "genjiao"), Held("quarry", "main", "baopo"),
            Chief("w_dorm", "main", "EnemyPreset_Boss_ShortEagle", -172, 5, -90, 2),           // 职工宿舍与食堂、磅房
            Chief("w_silo", "main", "Crew_Brace", -40, 7.5f, 107, 2),                          // 筒仓与管道区：合龙班 · 顶
            Chief("w_raw", "main", "EnemyPreset_Boss_Tagilla", -44, 4.6f, 24, 2),             // 原料仓
            // 西南 · 林场与救助站（救助站门房是居民的家，不放）
            Held("sawmill", "main", "taosuo"), Held("sawmill_yard", "main", "jugong"), Held("pens", "main", "shaozi"),
            Chief("sw_camp", "main", "EnemyPreset_Boss_Hunter", -185, 7.5f, -182, 2),         // 营地与赃物冷库
            Chief("sw_tower", "main", "EnemyPreset_Boss_Deng", -76, 6.1f, -240, 2),            // 了望塔与林道
            // 南区 · 老街（集市是中立地带，不放）
            Held("teahouse", "main", "zuodihu"), Held("west_roofs", "main", "feimao"), Held("pawnshop", "main", "chaofeng"),
            Chief("s_stilt", "main", "EnemyPreset_Boss_Speedy", 99, 2.3f, -226, 2),           // 吊脚楼河岸
            Chief("s_school", "main", "EnemyPreset_Boss_Island_SchoolBully", 168, 2.5f, -151, 2), // 小学与祠堂
            Chief("s_winery", "main", "EnemyPreset_Boss_Snow_Igny", 64, 2, -293, 2),          // 酒坊与天井院
            Chief("s_grain", "main", "EnemyPreset_Boss_Fly", 45, 2.5f, -82, 2),                // 粮站
            // 东南 · 景区
            Held("hall", "main", "jinlaba"), Held("museum", "main", "buxian"), Held("coach", "main", "dabasiji"),
            Chief("se_overlook", "main", "EnemyPreset_Boss_Alex", 266, 12, -126, 2),          // 观景台与索道下站
            Chief("se_depot", "main", "EnemyPreset_Boss_XING", 415, 6.5f, -330, 2),           // 停车场、电瓶车库与员工宿舍
            // 东区 · 测月站
            Held("main_control", "main", "wangshu"), Held("watchtower", "main", "tashao"), Held("radar", "main", "xinhao"),
            Chief("e_antenna", "main", "EnemyPreset_Boss_SnowMan", 384, 14, 120, 2),          // 天线阵与圆顶
            Chief("e_weather", "main", "EnemyPreset_Boss_Vida", 410, 13.6f, 160, 2),          // 站墙外气象小屋
            // 地下与室内各层
            new Turf("plant", "G", "watch-49", "EnemyPreset_Boss_PMCLeader", new Vector3(535, 2.5f, 24), 0), // 发电厂房：卫队长不在时
            Chief("tunnel", "tunnel", "EnemyPreset_Prison_Boss", 562, -5.1f, -168, 1),            // 导流洞主洞交汇口
            Chief("turbine", "T", "EnemyPreset_Boss_BALeader", 617, -2.5f, 24.5f, 1),            // 水轮机层
            Chief("air_raid", "air_raid", "EnemyPreset_Boss_Killa", 1144, 0, 40, 1),          // 人防地道
            Chief("archive", "archive", "EnemyPreset_Boss_Island_SnowMan", 1273, 0, 39, 1),   // 坝史馆地下库房
            Chief("observatory", "observatory", "EnemyPreset_Boss_Island_UltraMan", 1372, 0, 18, 1),  // 测月站地下观测室
            Chief("conveyor", "conveyor", "EnemyPreset_Boss_Hunter", 1501, -7.2f, 18, 1),    // 输料廊道
            Chief("soundstage", "soundstage", "EnemyPreset_Boss_Arcade", 1651, 0, 20, 1),     // 片场地下摄影棚
        };

        /// <summary>地盘头目的名字：合龙班按自己的档案，官方 Boss 按官方名字。</summary>
        internal static string TurfName(Turf turf)
        {
            MoonwatchCrewRules.Profile crew = MoonwatchCrewRules.Find(turf.Preset);
            if (crew != null) return MoonwatchCrewRules.Name(crew);
            CharacterRandomPreset preset = BestiaryData.OfficialPreset(turf.Preset);
            return preset ? preset.DisplayName : L10n.T("头目", "Boss");
        }

        internal enum Role { Patrol, Trooper, Sentry, Repair, Plant, Escort, Transport, TaskForce, Warden, Gang, Ash, Poacher, VisitorGuard, Museum, Observatory, Retinue, Turf }
        internal static void Localize()
        {
            foreach (var row in Bosses) LocalizationHelper.InjectLocalization(row.Key, row.Name);
            foreach (var row in Crew) LocalizationHelper.InjectLocalization(row.Key, row.Name);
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
            LocalizationHelper.InjectLocalization("BossRush_Moonwatch_Retinue", L10n.T("头目手下", "Henchman"));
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

        /// <summary>
        /// 强度与天空岛一致（owner 2026-12-17）：普通守备 = 岛上小兵档，重岗（厂房、卫队、集市保安、测月站卫队、岗楼哨兵、行动队、头目手下）
        /// = 精英档，700 血的具名头目与地盘头目 = 头目档，1400 血以上的具名头目与卫队长 = 岛主档。
        /// </summary>
        internal static SkyIslandEnemyTier Tier(Identity boss, Role role)
        {
            if (boss != null) return boss.Life >= 1400 ? SkyIslandEnemyTier.Lord : SkyIslandEnemyTier.Chief;
            if (role == Role.Turf) return SkyIslandEnemyTier.Chief;
            return role == Role.Plant || role == Role.Escort || role == Role.Warden || role == Role.Observatory ||
                role == Role.Sentry || role == Role.TaskForce || role == Role.Retinue ? SkyIslandEnemyTier.Elite : SkyIslandEnemyTier.Scav;
        }

        /// <summary>
        /// 生成前改克隆：数值走天空岛同一个入口（SkyIslandCombatPreset，×1.5、感知 ×1.5、头目档生命保底 1000 后乘难度），
        /// 从未改动的 source 取基准，重试不会复利。普通守备的底模是官方 Boss 池里按岗位固定抽的一位，掉落与经验换回拾荒者口径；
        /// 行动队保留官方 USEC 身份，地盘头目保留官方 Boss 的身份与掉落（合龙班的名字与专属装备由 MoonwatchCrewChief 装配时换上）。
        /// </summary>
        internal static void Tune(CharacterRandomPreset clone, CharacterRandomPreset source, SkyIslandCombatBaseline baseline,
            Identity boss, Role role, CharacterRandomPreset scav, float bossHealth)
        {
            SkyIslandCombatPreset.Apply(clone, source, baseline, Tier(boss, role), bossHealth);
            clone.dropBoxOnDead = true;
            clone.setActiveByPlayerDistance = false;
            clone.team = role == Role.TaskForce ? Teams.usec : Teams.scav;
            if (role == Role.TaskForce) return;
            // 守在自己的地盘上：不按官方 Boss 的强制追踪距离满图追人（站岗、打盹、行军照旧）。
            clone.forceTracePlayerDistance = 0;
            if (role == Role.Turf) return;
            if (boss == null) SkyIslandMinionKit.UseScavLoot(clone, scav);
            clone.isBoss = boss != null;
            // 守备和手下借的是官方首领的身子，血条名字前不带首领的骷髅、星标；具名头目留着自己的标。
            if (boss == null && BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType != null)
                BossRushEagerReflectionCache.CharacterRandomPreset_CharacterIconType.SetValue(clone, CharacterIconTypes.none);
            clone.nameKey = boss != null ? boss.Key : "BossRush_Moonwatch_" + role;
            clone.showName = clone.showHealthBar = true;
            clone.patrolRange = 3f;
            // 官方精英的底模带着一圈整屏调色（红、蓝）和头目地图标记，守备借的只是身子，不能走近一个站岗的整片地图就变红。
            clone.specialAttachmentBases = new List<AISpecialAttachmentBase>();
            if (boss == null) return;
            // 具名头目的生命是设计值：不低于天空岛专属 Boss 的保底，再乘难度。
            clone.health = Math.Max(boss.Life, SkyIslandCombatBalance.BossHealthFloor) * bossHealth;
            if (boss.Marker == "watch-49") TrimCaptainLoot(clone);
        }
    }
}
