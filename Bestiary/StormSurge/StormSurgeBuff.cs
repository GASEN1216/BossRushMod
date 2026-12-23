// ============================================================================
// StormSurgeBuff.cs - 岚潮后的官方敌人加强写入点（计划 6.1「实现」、13.4：两处新 Harmony 之一）
// ============================================================================
// 现有记录官方角色的后置（BestiarySpawnerPatches.cs）被守卫钉成只读；加强另开这一个写入点、单独守卫（tests/StormSurgeGuard.py）：
//   CharacterSpawnerRoot.AddCreatedCharacter 后置 → StormSurgeBuff.OnOfficialSpawned。官方每创建一个角色都经这里。
// 只改这只角色自己的角色物品，不换、不改共享的官方 preset，也不改名字键：官方击杀任务按 characterPreset.nameKey 计数
//   （QuestTask_KillCount.cs:408），加强后照常计数。三处落点（11-30 用 il_refs 核过官方 CreateCharacterAsync 的状态机）：
//   生命      角色物品 MaxHealth 的 BaseValue（官方写入时已乘难度规则 EnemyHealthFactor）再乘一次，补满。
//   伤害      GunDamageMultiplier / MeleeDamageMultiplier 两个属性的 BaseValue 再乘一次，枪伤新增部分套单次扣扳机保险。
//   经验      角色物品的 Exp（官方创建时 SetInt("Exp")，主角打倒时 EXPManager.AddExp 读它）重写一次。
//   每样写完都读回核对，对不上记一次警告。
// 门：世界已翻转（StormSurgeState 开图快照）+ 正常出击（FieldAdventureSupport.TryGetRaid 的口径）+ 主场景在七张图的白名单里。
// 跳过：官方 Boss（isBoss，由 P10 的 StormSurgeMapBuff.OnOfficialSpawned 接手、按 BossBuff 调 TryBuffOfficialBoss）、百兽志成员（不走官方刷怪根）、本 Mod 自己的 preset（名字键
//   BossRush_ 开头）、队伍是玩家的、主角。Boss 带的手下不是 Boss，照杂兵公式走。
// 系统关闭（翻转前）时每个新角色只多一次 O(1) 早返。
// 玩家旋钮（2026-12-20，owner 转玩家反馈「原版装备打不动图」）：ModConfig「岚潮外溢：原版地图敌人加强」0–100%，
//   只作用于这里的官方杂兵与 TryBuffOfficialBoss 的区域首领，按 StormSurgeRules.Blend 收回加强多出来的部分；
//   百兽志岚染、巢穴主、风痕、Mod 图头目与守备队不看它。新刷出的生效，已在场的不回改。
// 同日 owner 拍板「按方案改」：原版图官方杂兵的门槛公式不乘专家 ×2（StormSurgeRules.OfficialGruntExpert，225–308 血），
//   官方 Boss ×30 → ×14；伤害不动。都走 TryBuffOfficialGrunt / TryBuffOfficialBoss 这两个口。
// ============================================================================

using System;
using Duckov.Scenes;
using HarmonyLib;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    [HarmonyPatch(typeof(CharacterSpawnerRoot), nameof(CharacterSpawnerRoot.AddCreatedCharacter))]
    [BossRushPack(BossRushPackIds.Bestiary)]
    internal static class StormSurgeOfficialBuffPatch
    {
        [HarmonyPostfix]
        private static void Postfix(CharacterMainControl c)
        {
            StormSurgeBuff.OnOfficialSpawned(c);
        }
    }

    /// <summary>官方角色加强的读写口（也给 P10：官方 Boss、本 Mod Boss、Mod 图守备队调同一套写法）。</summary>
    internal static class StormSurgeBuff
    {
        internal const string StatHealth = "MaxHealth", StatGun = "GunDamageMultiplier", StatMelee = "MeleeDamageMultiplier", ExpKey = "Exp";
        private static readonly int HealthHash = StatHealth.GetHashCode(), GunHash = StatGun.GetHashCode(), MeleeHash = StatMelee.GetHashCode();
        private static readonly int GunDamageHash = "Damage".GetHashCode(), ShotCountHash = "ShotCount".GetHashCode(), BurstCountHash = "BurstCount".GetHashCode();
        private static readonly int CritFactorHash = "CritDamageFactor".GetHashCode(), ArmorPiercingHash = "ArmorPiercing".GetHashCode();
        private static readonly int ExplosionMulHash = "ExplosionDamageMultiplier".GetHashCode(), GunCritGainHash = "GunCritDamageGain".GetHashCode();
        private static readonly int BulletDamageHash = "damageMultiplier".GetHashCode(), BulletPiercingHash = "ArmorPiercingGain".GetHashCode();
        private static readonly int BulletCritHash = "CritDamageFactorGain".GetHashCode(), BulletExplosionHash = "ExplosionDamage".GetHashCode();
        private static bool warned;

        /// <summary>
        /// 写入点：官方刷怪根登记了一个新角色。翻转前 O(1) 早返。官方刷怪根在关卡初始化时就开刷，早于出击状态建立
        /// （FieldAdventureSupport.TryGetRaid 要关卡初始化完、主角就位）：那时造出来的先记进岚潮运行时，出击状态建立后的第一次 Tick 补上
        /// （StormSurgeRuntime.DrainPendingBuff，换关卡清空）。
        /// </summary>
        internal static void OnOfficialSpawned(CharacterMainControl c)
        {
            if (c == null || !StormSurgeState.AfterFlip) return;
            try
            {
                BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
                // 官方 Boss（isBoss）归 P10：StormSurgeMapBuff 接手按 TryBuffOfficialBoss 写（出击状态没建立时它自己记下补）。
                if (module == null || StormSurgeMapBuff.OnOfficialSpawned(c) || !Eligible(c)) return;
                if (!module.Surge.NormalRaid()) { module.Surge.DeferBuff(c); return; }
                if (!InBuffRaid()) return;
                TryBuffOfficialGrunt(c);
            }
            catch (Exception e) { WarnOnce("官方杂兵加强出错（这只照原版）", e); }
        }

        /// <summary>这一趟加不加强：正常出击、主场景在白名单里（世界阶段由调用方先看）。</summary>
        internal static bool InBuffRaid()
        {
            BestiaryRuntimeModule module = BestiaryRuntimeModule.Current;
            bool raid = module != null && module.Surge.NormalRaid();
            return StormSurgeRules.ShouldBuff(true, raid, MultiSceneCore.MainSceneID);
        }

        /// <summary>
        /// 原版七张图官方杂兵与区域首领的加强留几成（ModConfig「岚潮外溢：原版地图敌人加强」，0–1）。读不到按设计值 1。
        /// </summary>
        internal static float OfficialStrength()
        {
            return StormSurgeStrengthConfig.Current;
        }

        /// <summary>
        /// 原版七张图的官方杂兵（写入点与 DrainPendingBuff 两处调，调用方先过 InBuffRaid）：门槛公式按经典模式
        /// （StormSurgeRules.OfficialGruntExpert，不乘专家 ×2），再按玩家旋钮 OfficialStrength() 收回。
        /// </summary>
        internal static bool TryBuffOfficialGrunt(CharacterMainControl c)
        {
            return TryBuffGrunt(c, 1f, OfficialStrength(), StormSurgeRules.OfficialGruntExpert);
        }

        /// <summary>官方杂兵：不是 Boss、不是百兽志成员、不是本 Mod 的 preset、不是玩家方。</summary>
        internal static bool Eligible(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c.characterPreset;
            if (preset == null || preset.isBoss || c.IsMainCharacter || c.Team == Teams.player) return false;
            if (c.GetComponent<BestiaryMember>() != null) return false;
            string key = preset.nameKey;
            return !string.IsNullOrEmpty(key) && !key.StartsWith("BossRush_", StringComparison.Ordinal);
        }

        /// <summary>
        /// 门槛公式（StormSurgeRules.GruntBuff）写进这只角色：生命 × 系数 × extra（百兽志本体精英传 2）并补满，
        /// 枪伤新增部分套单次扣扳机保险，近战伤害与经验照门槛公式。近战怪（手上没枪）的强度按近战倍率。
        /// strength：原版图的官方杂兵传 OfficialStrength()（玩家旋钮），其余（Mod 图守备队、百兽志）用默认 1。
        /// expert：门槛公式最后的专家系数，原版图官方杂兵经 TryBuffOfficialGrunt 传 1，其余用默认 GruntExpert（×2）。
        /// </summary>
        internal static bool TryBuffGrunt(CharacterMainControl c, float extra, float strength = 1f, float expert = StormSurgeRules.GruntExpert)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            Item item = c != null ? c.CharacterItem : null;
            if (preset == null || item == null) return false;
            bool melee = !HasGun(c);
            float strengthMul = melee ? (preset.setMeleeDamageMultiplier ? preset.meleeDamageMultiplier : 1f) : preset.damageMultiplier;
            StormGruntBuff b = StormSurgeRules.GruntBuff(preset.health, strengthMul, StormSurgeTuning.LifeFactor, expert);
            float gunPull = 0f, gunFactor = b.DamageFactor;
            if (!melee && b.DamageFactor > 1f)
            {
                float original = BaseValueOf(c, StatGun);
                if (original > 0f)
                {
                    gunPull = PullPerMultiplier(c);
                    float target = StormSurgeRules.InsuredMultiplier(original, original * b.DamageFactor, gunPull);
                    gunFactor = target / original;
                }
            }
            // 玩家旋钮：只收回加强多出来的那部分（保险压过的枪伤也按同一比例往原样收）
            gunFactor = StormSurgeRules.Blend(gunFactor, strength);
            float healthFactor = StormSurgeRules.Blend(b.HealthFactor * (extra > 0f ? extra : 1f), strength);
#if BOSSRUSH_DEV
            DevBuffRecord record = DevBegin(c, preset, item, b, extra, gunPull);
#endif
            bool ok = ScaleHealth(c, item, healthFactor);
            if (b.DamageFactor != 1f)
            {
                ok &= ScaleStat(item, GunHash, gunFactor);
                ok &= ScaleStat(item, MeleeHash, StormSurgeRules.Blend(b.DamageFactor, strength));
            }
            ok &= ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength));
#if BOSSRUSH_DEV
            DevEnd(record, item, ok);
#endif
            if (!ok) WarnOnce("加强写完读回对不上: " + preset.nameKey, null);
            return ok;
        }

        /// <summary>
        /// 官方 Boss（P10 调；计划 6.1 Q31、Q33）：生命 ×14（2026-12-20 由 ×30 改）× 生命系数并补满；伤害 ×1.3 套单次扣扳机保险（高伤害 Boss ×1.15 不套）；经验 ×2。
        /// 只看「正常出击、世界阶段为 1」，不读官方任务状态（Q40）。返回是否写成并读回一致。
        /// 只有原版七张图上的区域首领走这里（调用方先过 InBuffRaid），按玩家旋钮 OfficialStrength() 收回加强。
        /// </summary>
        internal static bool TryBuffOfficialBoss(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            Item item = c != null ? c.CharacterItem : null;
            if (preset == null || item == null) return false;
            float strength = OfficialStrength();
            StormBossBuff b = StormSurgeRules.BossBuff(preset.health, preset.damageMultiplier, StormSurgeTuning.LifeFactor);
            bool ok = ScaleHealth(c, item, StormSurgeRules.Blend(b.Health / preset.health, strength));
            float target = b.DamageTarget;
            if (b.Insured) target = StormSurgeRules.InsuredMultiplier(preset.damageMultiplier, target, PullPerMultiplier(c));
            if (preset.damageMultiplier > 0f) ok &= ScaleStat(item, GunHash, StormSurgeRules.Blend(target / preset.damageMultiplier, strength));
            ok &= ScaleStat(item, MeleeHash, StormSurgeRules.Blend(b.Insured ? StormSurgeRules.BossDamageFactor : StormSurgeRules.BossHeavyDamageFactor, strength));
            ok &= ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength));
            return ok;
        }

        // ---------------- 读写这只角色自己的属性（写完读回） ----------------

        internal static bool ScaleHealth(CharacterMainControl c, Item item, float factor)
        {
            if (!(factor > 0f) || float.IsInfinity(factor)) return false;
            if (factor == 1f) return true;
            Stat stat = item.GetStat(HealthHash);
            if (stat == null) return false;
            float want = stat.BaseValue * factor;
            stat.BaseValue = want;
            Health h = c.Health;
            if (h != null) h.SetHealth(h.MaxHealth);
            return Mathf.Abs(stat.BaseValue - want) <= 0.01f * Mathf.Max(1f, want);
        }

        internal static bool ScaleStat(Item item, int hash, float factor)
        {
            if (!(factor > 0f) || float.IsInfinity(factor)) return false;
            if (factor == 1f) return true;
            Stat stat = item.GetStat(hash);
            if (stat == null) return false;
            float want = stat.BaseValue * factor;
            stat.BaseValue = want;
            return Mathf.Abs(stat.BaseValue - want) <= 0.0001f * Mathf.Max(1f, want);
        }

        internal static bool ScaleExp(Item item, float factor)
        {
            if (!(factor > 0f)) return false;
            int exp = item.GetInt(ExpKey, 0);
            int want = Mathf.Max(exp, Mathf.RoundToInt(exp * factor));
            if (want == exp) return true;
            item.SetInt(ExpKey, want, true);
            return item.GetInt(ExpKey, 0) == want;
        }

        internal static float BaseValueOf(CharacterMainControl c, string stat)
        {
            Item item = c != null ? c.CharacterItem : null;
            Stat s = item != null ? item.GetStat(stat.GetHashCode()) : null;
            return s != null ? s.BaseValue : -1f;
        }

        // ---------------- 单次扣扳机（读这只实际拿的枪和带的子弹） ----------------

        internal static bool HasGun(CharacterMainControl c)
        {
            return GunOf(c, true) != null || GunOf(c, false) != null;
        }

        private static Item GunOf(CharacterMainControl c, bool primary)
        {
            Slot slot = primary ? c.PrimWeaponSlot() : c.SecWeaponSlot();
            Item gun = slot != null ? slot.Content : null;
            return gun != null && gun.GetComponent<ItemSetting_Gun>() != null ? gun : null;
        }

        /// <summary>
        /// 角色倍率为 1 时一次扣扳机过 6 级头甲的伤害，取主副两把枪、身上和枪里各种子弹里最狠的组合（保守）。没有枪返回 0（不套保险）。
        /// </summary>
        internal static float PullPerMultiplier(CharacterMainControl c)
        {
            if (c == null) return 0f;
            float worst = 0f;
            for (int g = 0; g < 2; g++)
            {
                Item gun = GunOf(c, g == 0);
                if (gun == null) continue;
                StormTriggerPull best = GunPull(c, gun);
                float bulletDamage = 1f, bulletPiercing = 0f, bulletCrit = 0f, bulletBoom = 0f;
                WorstBullet(gun.Inventory, ref bulletDamage, ref bulletPiercing, ref bulletCrit, ref bulletBoom);
                Item body = c.CharacterItem;
                if (body != null) WorstBullet(body.Inventory, ref bulletDamage, ref bulletPiercing, ref bulletCrit, ref bulletBoom);
                best.BulletDamageMultiplier = bulletDamage;
                best.ArmorPiercing += bulletPiercing;
                best.CritDamageFactor += bulletCrit;
                best.CritDamageFactor *= 1f + Mathf.Max(0f, body != null ? body.GetStatValue(GunCritGainHash) : 0f);
                best.ExplosionDamage = bulletBoom * Mathf.Max(0f, gun.GetStatValue(ExplosionMulHash));
                worst = Mathf.Max(worst, StormSurgeRules.PullDamagePerMultiplier(best, 1f));
            }
            return worst;
        }

        private static StormTriggerPull GunPull(CharacterMainControl c, Item gun)
        {
            return new StormTriggerPull
            {
                GunDamage = gun.GetStatValue(GunDamageHash),
                ShotCount = Mathf.Max(1, Mathf.RoundToInt(gun.GetStatValue(ShotCountHash))),
                BurstCount = Mathf.Max(1, Mathf.RoundToInt(gun.GetStatValue(BurstCountHash))),
                CritDamageFactor = gun.GetStatValue(CritFactorHash),
                ArmorPiercing = gun.GetStatValue(ArmorPiercingHash),
            };
        }

        /// <summary>子弹按常量 damageMultiplier 认（官方 ItemAgent_Gun.BulletDamageMultiplier 读的就是它）；各项分别取最大。</summary>
        private static void WorstBullet(Inventory inventory, ref float damage, ref float piercing, ref float crit, ref float boom)
        {
            if (inventory == null) return;
            foreach (Item item in inventory)
            {
                if (item == null || item.Constants == null) continue;
                float mul = item.Constants.GetFloat(BulletDamageHash, -1f);
                if (mul < 0f) continue;
                damage = Mathf.Max(damage, mul);
                piercing = Mathf.Max(piercing, item.Constants.GetFloat(BulletPiercingHash, 0f));
                crit = Mathf.Max(crit, item.Constants.GetFloat(BulletCritHash, 0f));
                boom = Mathf.Max(boom, item.Constants.GetFloat(BulletExplosionHash, 0f));
            }
        }

        private static void WarnOnce(string what, Exception e)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning(BestiaryData.LogPrefix + "[岚潮] " + what + (e != null ? "：" + e.Message : string.Empty));
        }

        /// <summary>BestiaryRuntimeModule.OnDestroy 调（静态缓存单 owner）。</summary>
        internal static void ResetStaticCaches()
        {
            warned = false;
#if BOSSRUSH_DEV
            DevRecords.Clear();
#endif
        }

#if BOSSRUSH_DEV
        // ---------------- F3 读数（Dev 构建）：最近几次杂兵加强写前写后的原值，验收核比例、核 preset 没换 ----------------

        internal sealed class DevBuffRecord
        {
            internal CharacterMainControl Character;
            internal CharacterRandomPreset Preset;
            internal string NameKey;
            internal StormGruntBuff Buff;
            internal float Extra, GunPull;
            internal float HealthBefore, HealthAfter, GunBefore, GunAfter, MeleeBefore, MeleeAfter;
            internal int ExpBefore, ExpAfter;
            internal bool Ok;
        }

        /// <summary>一趟风暴区的官方杂兵一百来只，留够整趟的（Dev 构建，验收核漏没漏）。</summary>
        internal const int DevRecordCap = 256;
        internal static readonly System.Collections.Generic.List<DevBuffRecord> DevRecords = new System.Collections.Generic.List<DevBuffRecord>(DevRecordCap);

        private static DevBuffRecord DevBegin(CharacterMainControl c, CharacterRandomPreset preset, Item item, StormGruntBuff b, float extra, float gunPull)
        {
            var r = new DevBuffRecord
            {
                Character = c, Preset = preset, NameKey = preset.nameKey, Buff = b, Extra = extra, GunPull = gunPull,
                HealthBefore = StatBase(item, HealthHash), GunBefore = StatBase(item, GunHash), MeleeBefore = StatBase(item, MeleeHash),
                ExpBefore = item.GetInt(ExpKey, 0),
            };
            if (DevRecords.Count >= DevRecordCap) DevRecords.RemoveAt(0);
            DevRecords.Add(r);
            return r;
        }

        private static void DevEnd(DevBuffRecord r, Item item, bool ok)
        {
            r.HealthAfter = StatBase(item, HealthHash);
            r.GunAfter = StatBase(item, GunHash);
            r.MeleeAfter = StatBase(item, MeleeHash);
            r.ExpAfter = item.GetInt(ExpKey, 0);
            r.Ok = ok;
        }

        private static float StatBase(Item item, int hash)
        {
            Stat s = item.GetStat(hash);
            return s != null ? s.BaseValue : -1f;
        }
#endif
    }
}
