// ============================================================================
// StormSurgeMapBuff.cs - 岚潮后 Boss 与 Mod 图守备队的加强（计划 6.11 加强表、6.1 官方 Boss、6.7 三张 Mod 图）
// ============================================================================
// 五个入口，写法都复用 P6 的 StormSurgeBuff（只改这只角色自己的属性、写完读回，不换不改共享 preset、不改名字键）：
//   TryBuffMapBoss    地图版 Boss（三只进地图的、蚀日花冠、钓出来的冠军之影）：生命按加强表（MapBossRules.BuffTable）× 岚潮生命系数并补满，
//                     技能伤害 ×2 套单次保险（登记进本类，受伤前缀 ModeHFriendlyFireReceiverPatch 的一行 Apply）。
//   OnModGarrison     三张 Mod 图（潮闸镇、末班编组站、天空岛）各自刷守备队的地方一行调：bossId 非空的是那张图的 Boss（潮闸镇沙首、
//                     末班押运长、天空岛噬风 / 头目 / 岛主 / 具名对手）按加强表；空的是守备队员，照官方杂兵门槛公式（StormSurgeBuff.TryBuffGrunt）。
//   OnNamedBoss       出击里单独出现的具名 Boss（亡魂：DeathWraithSpawnFlow 一行调）：岚潮后、正常出击里按加强表，同样登记技能 ×2。
//   OnOfficialSpawned 官方刷怪根造出来的官方 Boss（isBoss）：StormSurgeBuff.OnOfficialSpawned 第一句转进来，按 P6 的 TryBuffOfficialBoss。
//   Apply             技能伤害 ×2：只放大登记过的 Boss 打到玩家方、不是枪 / 近战武器（fromWeaponItemID ≤ 0）、不是持续效果的那一下。
// 门：世界已翻转（StormSurgeState 开图快照）+ 正常出击（官方图走 OfficialRaidNow 与七图白名单，Mod 图走 ModRaidNow）。
//   出击状态还没建立（关卡刚初始化、主角未就位）时先记下，建立后的第一次 Tick 按同一个门补上；换关卡清空。模式占着地图就一直不补。
// 竞技场、各模式、征程里的同名 Boss 不经这些入口（地图版只认 BestiaryMapBossSpawn 发的请求），不加强。
// 系统关闭（翻转前）时每个入口一次 O(1) 早返；受伤前缀在没有登记 Boss 时一次计数早返。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class StormSurgeMapBuff
    {
        private enum PendingKind { MapBoss = 0, ModBoss, ModGrunt, OfficialBoss }

        private struct Pending
        {
            internal CharacterMainControl Character;
            internal string BossId;
            internal PendingKind Kind;
        }

        private const int PendingCap = 128;
        private static readonly List<Pending> pending = new List<Pending>(16);
        private static LevelManager pendingLevel;
        /// <summary>技能伤害 ×2 的 Boss（同时在场一般一两只）。</summary>
        private static readonly List<CharacterMainControl> skillBosses = new List<CharacterMainControl>(4);
        private static bool warned;

        /// <summary>受伤前缀的早返：没有登记 Boss 时为假。</summary>
        internal static bool IsArmed { get { return skillBosses.Count > 0; } }

        // ---------------- 入口 ----------------

        /// <summary>地图版 Boss（BestiaryMapBoss.Adopt 调）。翻转前 O(1) 返回。</summary>
        internal static void TryBuffMapBoss(CharacterMainControl c, BestiaryMapBossMark mark)
        {
            if (c == null || mark == null || !StormSurgeState.AfterFlip) return;
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module == null) return;
                if (!module.OfficialRaidNow() && !module.ModRaidNow()) { Defer(c, mark.BossId, PendingKind.MapBoss); return; }
                BuffBoss(c, mark.BossId, mark);
            }
            catch (Exception e) { WarnOnce("地图版 Boss 加强出错（这只照原数值）", e); }
        }

        /// <summary>三张 Mod 图刷守备队的地方一行调：bossId 非空是那张图的 Boss（按加强表），空的是守备队员（官方杂兵公式）。</summary>
        internal static void OnModGarrison(CharacterMainControl c, string bossId)
        {
            if (c == null || !StormSurgeState.AfterFlip) return;
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module == null || c.IsMainCharacter || c.Team == Teams.player) return;
                PendingKind kind = string.IsNullOrEmpty(bossId) ? PendingKind.ModGrunt : PendingKind.ModBoss;
                if (!module.ModRaidNow()) { Defer(c, bossId, kind); return; }
                Write(c, bossId, kind);
            }
            catch (Exception e) { WarnOnce("Mod 图守备队加强出错（这只照原数值）", e); }
        }

        /// <summary>出击里单独出现的具名 Boss（亡魂）一行调：岚潮后、正常出击（官方图或三张 Mod 图）里按加强表写，出击状态没建立先记下。</summary>
        internal static void OnNamedBoss(CharacterMainControl c, string bossId)
        {
            if (c == null || string.IsNullOrEmpty(bossId) || !StormSurgeState.AfterFlip) return;
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module == null || c.IsMainCharacter) return;
                if (!module.OfficialRaidNow() && !module.ModRaidNow()) { Defer(c, bossId, PendingKind.MapBoss); return; }
                BuffBoss(c, bossId, null);
            }
            catch (Exception e) { WarnOnce("具名 Boss 加强出错（这只照原数值）", e); }
        }

        /// <summary>
        /// StormSurgeBuff.OnOfficialSpawned 第一句转进来（世界已翻转才会到这里）：是官方 Boss（isBoss、不是本 Mod 的 preset、
        /// 不是百兽志成员、不是玩家方）就由这里接手并返回 true，杂兵返回 false 照 P6 的杂兵路径。
        /// </summary>
        internal static bool OnOfficialSpawned(CharacterMainControl c)
        {
            if (!IsOfficialBoss(c)) return false;
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                if (module == null) return true;
                if (!module.Surge.NormalRaid()) { Defer(c, null, PendingKind.OfficialBoss); return true; }
                Write(c, null, PendingKind.OfficialBoss);
            }
            catch (Exception e) { WarnOnce("官方 Boss 加强出错（这只照原版）", e); }
            return true;
        }

        internal static bool IsOfficialBoss(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            if (preset == null || !preset.isBoss || c.IsMainCharacter || c.Team == Teams.player) return false;
            if (c.GetComponent<BestiaryMember>() != null) return false;
            string key = preset.nameKey;
            return !string.IsNullOrEmpty(key) && !key.StartsWith("BossRush_", StringComparison.Ordinal);
        }

        // ---------------- 写入 ----------------

        private static bool Write(CharacterMainControl c, string bossId, PendingKind kind)
        {
            switch (kind)
            {
                case PendingKind.ModGrunt:
                    return Record(c, null, StormSurgeBuff.TryBuffGrunt(c, 1f), false);
                case PendingKind.OfficialBoss:
                    if (!StormSurgeBuff.InBuffRaid()) return false;
                    return Record(c, null, StormSurgeBuff.TryBuffOfficialBoss(c), false);
                default:
                    return BuffBoss(c, bossId, BestiaryMapBoss.MarkOf(c));
            }
        }

        /// <summary>按加强表写生命（× 岚潮生命系数、补满、读回），登记技能伤害 ×2。</summary>
        private static bool BuffBoss(CharacterMainControl c, string bossId, BestiaryMapBossMark mark)
        {
            Item item = c.CharacterItem;
            MapBossBuffRow row;
            if (item == null || !MapBossRules.TryRow(bossId, out row)) return false;
            float before = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);
            if (!(before > 0f)) return false;
            float target = MapBossRules.TargetLife(bossId, before, StormSurgeTuning.LifeFactor);
            bool ok = StormSurgeBuff.ScaleHealth(c, item, target / before);
            float after = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth);
            ok &= Mathf.Abs(after - target) <= 0.01f * Mathf.Max(1f, target);
            if (!skillBosses.Contains(c)) skillBosses.Add(c);
            if (mark != null)
            {
                mark.LifeBefore = before;
                mark.LifeTarget = target;
                mark.LifeAfter = after;
                mark.Buffed = ok;
                mark.SkillArmed = true;
            }
            if (ok) BestiaryFxStormAura.AttachBoss(c.transform, bossId, CharacterMainControl.Main != null ? CharacterMainControl.Main.transform : null, () => c == null || c.Health == null || c.Health.IsDead);
            if (!ok) WarnOnce("Boss 加强写完读回对不上: " + bossId, null);
            return Record(c, bossId, ok, true, before, target, after);
        }

        // ---------------- 技能伤害 ×2（受伤前缀） ----------------

        /// <summary>
        /// ModeHFriendlyFireReceiverPatch 前缀里一行调（IsArmed 为真才进来）：登记过的 Boss 打到玩家方的那一下，
        /// 不是枪 / 近战武器、不是持续效果，按 MapBossRules.SkillHitMultiplier 放大。热路径：不分配、不打日志。
        /// </summary>
        internal static void Apply(DamageReceiver receiver, ref DamageInfo info)
        {
            CharacterMainControl from = info.fromCharacter;
            if (from == null || receiver == null || info.fromWeaponItemID > 0 || info.isFromBuffOrEffect || !(info.damageValue > 0f)) return;
            if (!skillBosses.Contains(from) || receiver.Team != Teams.player) return;
            float multiplier = MapBossRules.SkillHitMultiplier(info.damageValue, info.armorPiercing, info.ignoreArmor);
            info.damageValue *= multiplier;
#if BOSSRUSH_DEV
            DevSkillHits++;
            DevLastSkillMultiplier = multiplier;
#endif
        }

        // ---------------- 补加强 ----------------

        private static void Defer(CharacterMainControl c, string bossId, PendingKind kind)
        {
            LevelManager level = LevelManager.Instance;
            if (pendingLevel != level) { pending.Clear(); pendingLevel = level; }
            if (pending.Count < PendingCap) pending.Add(new Pending { Character = c, BossId = bossId, Kind = kind });
        }

        /// <summary>每秒（BestiaryRuntimeModule.Tick）：清掉倒下的技能登记；出击状态建立了就把记下的按同一个门补上。</summary>
        internal static void Tick(BestiaryRuntimeModule module)
        {
            for (int i = skillBosses.Count - 1; i >= 0; i--)
            {
                CharacterMainControl c = skillBosses[i];
                if (c == null || c.Health == null || c.Health.IsDead) skillBosses.RemoveAt(i);
            }
            if (pending.Count == 0) return;
            if (pendingLevel != LevelManager.Instance) { pending.Clear(); pendingLevel = null; return; }
            if (module == null || !StormSurgeState.AfterFlip) return;
            bool official = module.OfficialRaidNow(), mod = !official && module.ModRaidNow();
            if (!official && !mod) return;
            for (int i = 0; i < pending.Count; i++)
            {
                Pending p = pending[i];
                if (p.Character == null || p.Character.Health == null || p.Character.Health.IsDead) continue;
                bool fits = p.Kind == PendingKind.MapBoss || (p.Kind == PendingKind.OfficialBoss ? official : mod);
                if (!fits) continue;
                try { Write(p.Character, p.BossId, p.Kind); }
                catch (Exception e) { WarnOnce("补加强出错", e); }
            }
            pending.Clear();
        }

        private static void WarnOnce(string what, Exception e)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "[岚潮·Boss] " + what + (e != null ? "：" + e.Message : string.Empty));
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy 调（静态缓存单 owner）。</summary>
        internal static void ResetStaticCaches()
        {
            pending.Clear();
            pendingLevel = null;
            skillBosses.Clear();
            warned = false;
#if BOSSRUSH_DEV
            DevRecords.Clear();
            DevSkillHits = 0;
            DevLastSkillMultiplier = 0f;
#endif
        }

        private static bool Record(CharacterMainControl c, string bossId, bool ok, bool boss, float before = -1f, float target = -1f, float after = -1f)
        {
#if BOSSRUSH_DEV
            if (DevRecords.Count >= DevRecordCap) DevRecords.RemoveAt(0);
            DevRecords.Add(new DevMapBuffRecord
            {
                Character = c, BossId = bossId, Boss = boss, Ok = ok, Before = before, Target = target, After = after,
                NameKey = c != null && c.characterPreset != null ? c.characterPreset.nameKey : null,
                Health = StormSurgeBuff.BaseValueOf(c, StormSurgeBuff.StatHealth),
            });
#endif
            return ok;
        }

#if BOSSRUSH_DEV
        // ---------------- F3 读数（Dev 构建） ----------------

        internal sealed class DevMapBuffRecord
        {
            internal CharacterMainControl Character;
            internal string BossId, NameKey;
            internal bool Boss, Ok;
            internal float Before, Target, After, Health;
        }

        internal const int DevRecordCap = 128;
        internal static readonly List<DevMapBuffRecord> DevRecords = new List<DevMapBuffRecord>(DevRecordCap);
        internal static int DevSkillHits;
        internal static float DevLastSkillMultiplier;
        internal static int DevPendingCount { get { return pending.Count; } }
        internal static bool DevSkillArmedFor(CharacterMainControl c) { return c != null && skillBosses.Contains(c); }
#endif
    }
}
