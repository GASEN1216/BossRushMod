// ============================================================================
// StormSurgeMapBuff.cs - 岚潮后才进地图的新 Boss 的加强（计划 6.11 加强表），与 Mod 图具名首领的登记
// ============================================================================
//   TryBuffMapBoss    三只进地图的 Boss 与钓出来的冠军之影：生命按加强表（MapBossRules.BuffTable）× 岚潮生命系数并补满，
//                     技能伤害 ×2 套单次保险（登记进本类，受伤前缀 ModeHFriendlyFireReceiverPatch 的一行 Apply）。蚀日花冠不在表里，照平时的数。
//   OnModGarrison     四张 Mod 图各自刷守备队的地方一行调：bossId 非空的是那张图的具名首领，只记下来，雨雪、暴风天可能被挑成岚化首领
//                     （StormSurgeField）；2026-12-22 起不再逐只加强，守备队员也只有岚眼附近的才沾岚染。
//   Apply             技能伤害 ×2：只放大登记过的 Boss 打到玩家方的主动技能。直达 Health 与带武器归因的实招在结算点主动接入。
// 门：世界已翻转（StormSurgeState 开图快照）+ 正常出击。出击状态还没建立（关卡刚初始化、主角未就位）时先记下，建立后的第一次 Tick 按同一个门补上；
//   换关卡清空。模式占着地图就一直不补。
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
        private struct Pending
        {
            internal CharacterMainControl Character;
            internal string BossId;
        }

        private const int PendingCap = 16;
        private static readonly List<Pending> pending = new List<Pending>(4);
        private static LevelManager pendingLevel;
        /// <summary>技能伤害 ×2 的 Boss（同时在场一般一两只）。</summary>
        private static readonly List<CharacterMainControl> skillBosses = new List<CharacterMainControl>(4);
        /// <summary>与 skillBosses 一一对应：那只 Boss 一下技能过甲后的上限。</summary>
        private static readonly List<float> skillCaps = new List<float>(4);
        /// <summary>Mod 图这一趟报进来的具名首领（换关卡清空）。</summary>
        private static readonly List<CharacterMainControl> modHeads = new List<CharacterMainControl>(16);
        private static LevelManager modHeadLevel;
        private static CharacterMainControl skillExplosionSource;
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
                if (!module.OfficialRaidNow() && !module.ModRaidNow()) { Defer(c, mark.BossId); return; }
                BuffBoss(c, mark.BossId, mark);
            }
            catch (Exception e) { WarnOnce("地图版 Boss 加强出错（这只照原数值）", e); }
        }

        /// <summary>Mod 图刷守备队的地方一行调：bossId 非空是那张图的具名首领，记下来给 StormSurgeField 挑；守备队员不用记。</summary>
        internal static void OnModGarrison(CharacterMainControl c, string bossId)
        {
            if (c == null || string.IsNullOrEmpty(bossId) || !StormSurgeState.AfterFlip) return;
            LevelManager level = LevelManager.Instance;
            if (!ReferenceEquals(level, modHeadLevel)) { modHeads.Clear(); modHeadLevel = level; }
            if (!modHeads.Contains(c)) modHeads.Add(c);
        }

        internal static bool IsModHead(CharacterMainControl c) { return modHeads.Count > 0 && modHeads.Contains(c); }

        // ---------------- 写入 ----------------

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
            if (!skillBosses.Contains(c)) { skillBosses.Add(c); skillCaps.Add(MapBossRules.SkillCapFor(bossId)); }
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
            return Record(c, bossId, ok, before, target, after);
        }

        // ---------------- 技能伤害 ×2（受伤前缀） ----------------

        /// <summary>
        /// ModeHFriendlyFireReceiverPatch 前缀里一行调（IsArmed 为真才进来）：登记过的 Boss 打到玩家方的那一下，
        /// 排除原生枪、近战与持续效果；主动爆炸仍保留官方效果归因。热路径：不分配、不打日志。
        /// </summary>
        internal static void Apply(DamageReceiver receiver, ref DamageInfo info)
        {
            if (receiver == null || info.fromWeaponItemID > 0) return;
            if (info.isFromBuffOrEffect && !(info.isExplosion && ReferenceEquals(info.fromCharacter, skillExplosionSource))) return;
            ApplySkill(receiver.Team, ref info);
        }

        /// <summary>技能直接落到 Health，或技能需要保留武器 ID 时，在原结算点调用一次。</summary>
        internal static void ApplySkill(Teams targetTeam, ref DamageInfo info)
        {
            CharacterMainControl from = info.fromCharacter;
            if (!IsArmed || from == null || targetTeam != Teams.player || !(info.damageValue > 0f)) return;
            int at = skillBosses.IndexOf(from);
            // 必杀（不看护甲也不看难度）已经按主角生命上限算好，地图和竞技场一个数
            if (at < 0 || (info.ignoreArmor && info.ignoreDifficulty)) return;
            float multiplier = MapBossRules.SkillHitMultiplier(info.damageValue, info.armorPiercing, info.ignoreArmor || info.damageType == DamageTypes.realDamage, skillCaps[at]);
            info.damageValue *= multiplier;
#if BOSSRUSH_DEV
            DevSkillHits++;
            DevLastSkillMultiplier = multiplier;
#endif
        }

        /// <summary>官方爆炸同步逐个调用 DamageReceiver.Hurt；只给这次主动技能的命中套保险。</summary>
        internal static void CreateSkillExplosion(ExplosionManager manager, Vector3 center, float radius, DamageInfo info, ExplosionFxTypes fx, float shake)
        {
            CharacterMainControl previous = skillExplosionSource;
            skillExplosionSource = info.fromCharacter;
            try { manager.CreateExplosion(center, radius, info, fx, shake, false); }
            finally { skillExplosionSource = previous; }
        }

        // ---------------- 补加强 ----------------

        private static void Defer(CharacterMainControl c, string bossId)
        {
            LevelManager level = LevelManager.Instance;
            if (pendingLevel != level) { pending.Clear(); pendingLevel = level; }
            if (pending.Count < PendingCap) pending.Add(new Pending { Character = c, BossId = bossId });
        }

        /// <summary>每秒（BestiaryRuntimeModule.Tick）：清掉倒下的技能登记；出击状态建立了就把记下的按同一个门补上。</summary>
        internal static void Tick(BestiaryRuntimeModule module)
        {
            for (int i = skillBosses.Count - 1; i >= 0; i--)
            {
                CharacterMainControl c = skillBosses[i];
                if (c == null || c.Health == null || c.Health.IsDead) { skillBosses.RemoveAt(i); skillCaps.RemoveAt(i); }
            }
            if (pending.Count == 0) return;
            if (pendingLevel != LevelManager.Instance) { pending.Clear(); pendingLevel = null; return; }
            if (module == null || !StormSurgeState.AfterFlip) return;
            if (!module.OfficialRaidNow() && !module.ModRaidNow()) return;
            for (int i = 0; i < pending.Count; i++)
            {
                Pending p = pending[i];
                if (p.Character == null || p.Character.Health == null || p.Character.Health.IsDead) continue;
                try { BuffBoss(p.Character, p.BossId, BestiaryMapBoss.MarkOf(p.Character)); }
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
            skillCaps.Clear();
            modHeads.Clear();
            modHeadLevel = null;
            skillExplosionSource = null;
            warned = false;
#if BOSSRUSH_DEV
            DevRecords.Clear();
            DevSkillHits = 0;
            DevLastSkillMultiplier = 0f;
#endif
        }

        private static bool Record(CharacterMainControl c, string bossId, bool ok, float before, float target, float after)
        {
#if BOSSRUSH_DEV
            if (DevRecords.Count >= DevRecordCap) DevRecords.RemoveAt(0);
            DevRecords.Add(new DevMapBuffRecord
            {
                Character = c, BossId = bossId, Ok = ok, Before = before, Target = target, After = after,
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
            internal bool Ok;
            internal float Before, Target, After, Health;
        }

        internal const int DevRecordCap = 32;
        internal static readonly List<DevMapBuffRecord> DevRecords = new List<DevMapBuffRecord>(DevRecordCap);
        internal static int DevSkillHits;
        internal static float DevLastSkillMultiplier;
        internal static int DevPendingCount { get { return pending.Count; } }
        internal static bool DevSkillArmedFor(CharacterMainControl c) { return c != null && skillBosses.Contains(c); }
#endif
    }
}
