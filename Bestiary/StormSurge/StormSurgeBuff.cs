// ============================================================================
// StormSurgeBuff.cs - 给一只原版敌人（或 Mod 图守备队员、具名首领）写岚潮加强的唯一写法
// ============================================================================
// 2026-12-22 起不再对整张图的官方小怪动手：谁沾岚染、谁是岚化首领由 StormSurgeField 从只读名单里挑，这里只管写数。
// 2026-12-23 owner 选：岚潮后其余官方首领血 ×2（TryRaiseBoss），伤害、经验、掉落不动。
// 只改这只角色自己的角色物品，不换、不改共享的官方 preset，也不改名字键：官方击杀任务按 characterPreset.nameKey 计数
//   （QuestTask_KillCount.cs:408），加强后照常计数。三处落点（11-30 用 il_refs 核过官方 CreateCharacterAsync 的状态机）：
//   生命      角色物品 MaxHealth 的 BaseValue（官方写入时已乘难度规则 EnemyHealthFactor）再乘一次，补满。
//   伤害      GunDamageMultiplier / MeleeDamageMultiplier 两个属性的 BaseValue 再乘一次，枪伤新增部分套单次扣扳机保险。
//   经验      角色物品的 Exp（官方创建时 SetInt("Exp")，主角打倒时 EXPManager.AddExp 读它）重写一次。
//   每样写完都读回核对，对不上记一次警告。
// 玩家旋钮「岚潮强度」（StormSurgeStrengthConfig，0–100%）：岚染怪、岚化巢穴主、沾岚染的原版敌人、岚化首领、其余官方首领多出来的血和伤害
//   都按 StormSurgeRules.Blend / Toward 收回。新刷出的生效，已在场的不回改。
// ============================================================================

using System;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using UnityEngine;

namespace BossRush
{
    /// <summary>加强的读写口（StormSurgeField 与地图版 Boss 的 StormSurgeMapBuff 共用）。</summary>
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

        /// <summary>岚潮强度（ModConfig 滑条，0–1）。读不到按设计值 1。</summary>
        internal static float Strength()
        {
            return StormSurgeStrengthConfig.Current;
        }

        /// <summary>能沾上岚染的：和玩家敌对的原版敌人或 Mod 图守备队员；首领、百兽志成员、地图版 Boss 不算。</summary>
        internal static bool IsGuard(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            return preset != null && !OfficialHead(preset) && Hostile(c) && !StormSurgeMapBuff.IsModHead(c);
        }

        /// <summary>能当岚化首领的：和玩家敌对的官方首领（OfficialHead），或 Mod 图报进来的具名首领。</summary>
        internal static bool IsHead(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            return preset != null && (OfficialHead(preset) || StormSurgeMapBuff.IsModHead(c)) && Hostile(c);
        }

        /// <summary>岚潮后血 ×2 的：和玩家敌对的官方首领。Mod 图的具名首领和自己的 Boss 不算。</summary>
        internal static bool IsOfficialBoss(CharacterMainControl c)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            return preset != null && OfficialHead(preset) && Hostile(c) && !StormSurgeMapBuff.IsModHead(c) && !CodexBossCatalog.IsCustomBossKey(preset.nameKey);
        }

        /// <summary>官方首领：预设标了 isBoss，或在官方 Boss 名单里。冰原掠夺者的预设没标，只认标记会把它当小怪沾上岚染（和图鉴同一口径）。</summary>
        private static bool OfficialHead(CharacterRandomPreset preset)
        {
            return preset.isBoss || CodexOfficialBossRegistry.IsOfficialBoss(preset.nameKey);
        }

        private static bool Hostile(CharacterMainControl c)
        {
            return !c.IsMainCharacter && Team.IsEnemy(c.Team, Teams.player)
                && c.GetComponent<BestiaryMember>() == null && BestiaryMapBoss.MarkOf(c) == null;
        }

        /// <summary>险境加血前，巢穴主按生成时的强度折算，表内地图版 Boss 始终按满强度折算。</summary>
        internal static float RaidHealthMultiplier(CharacterMainControl c, float tierMultiplier)
        {
            if (c == null || !StormSurgeState.AfterFlip) return tierMultiplier;
            BestiaryMember member = c.GetComponent<BestiaryMember>();
            if (member != null)
                return member.Storm && c.characterPreset != null
                    ? StormSurgeRules.LairTierMultiplier(tierMultiplier, c.characterPreset.health, member.StormMight)
                    : tierMultiplier;
            BestiaryMapBossMark mark = BestiaryMapBoss.MarkOf(c);
            MapBossBuffRow row;
            return mark != null && MapBossRules.TryRow(mark.BossId, out row) ? StormSurgeRules.DampedTier(tierMultiplier) : tierMultiplier;
        }

        /// <summary>险境加血后，岚化首领和其余官方首领按这只角色实际挂上的生命倍率补差。</summary>
        private static float BossLifeOverTier(CharacterMainControl c, float lifeFactor)
        {
            RaidTierScaledMark mark = c.GetComponent<RaidTierScaledMark>();
            if (mark == null) return lifeFactor;
            return StormSurgeRules.BossLifeOverTier(lifeFactor, RaidTierConfig.BossHealthMultiplier(mark.TierApplied), mark.HealthMultiplier);
        }

        /// <summary>
        /// 门槛公式（StormSurgeRules.GruntBuff）写进这只角色：生命 × 系数并保留血量比例，枪伤新增部分套单次扣扳机保险，近战伤害与经验照门槛公式。
        /// 近战怪（手上没枪）的强度按近战倍率。strength 是玩家旋钮（Strength()）。
        /// </summary>
        internal static bool TryBuffGrunt(CharacterMainControl c, float strength)
        {
            CharacterRandomPreset preset = c != null ? c.characterPreset : null;
            Item item = c != null ? c.CharacterItem : null;
            if (preset == null || item == null) return false;
            bool melee = !HasGun(c);
            float strengthMul = melee ? (preset.setMeleeDamageMultiplier ? preset.meleeDamageMultiplier : 1f) : preset.damageMultiplier;
            StormGruntBuff b = StormSurgeRules.GruntBuff(preset.health, strengthMul, StormSurgeTuning.LifeFactor);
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
            float healthFactor = StormSurgeRules.Blend(b.HealthFactor, strength);
#if BOSSRUSH_DEV
            DevBuffRecord record = DevBegin(c, preset, item, b, gunPull);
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
        /// 岚化首领（StormSurgeRules.BossBuff）：生命 ×6、夹在 7750–12000 之间并保留血量比例，险境倍率已经乘上的按折算后的数补差；
        /// 伤害 ×1.3 套单次扣扳机保险（高伤害首领 ×1.15 不套），经验 ×2。返回是否写成并读回一致。
        /// </summary>
        internal static bool TryBuffHead(CharacterMainControl c, float strength)
        {
            Item item = c != null ? c.CharacterItem : null;
            float native = BaseValueOf(c, StatHealth);
            if (item == null || !(native > 0f)) return false;
            float gun = BaseValueOf(c, StatGun);
            StormBossBuff b = StormSurgeRules.BossBuff(native, gun, StormSurgeTuning.LifeFactor);
            bool ok = ScaleHealth(c, item, StormSurgeRules.Blend(BossLifeOverTier(c, b.Health / native), strength));
            float target = b.Insured ? StormSurgeRules.InsuredMultiplier(gun, b.DamageTarget, PullPerMultiplier(c)) : b.DamageTarget;
            if (gun > 0f) ok &= ScaleStat(item, GunHash, StormSurgeRules.Blend(target / gun, strength));
            ok &= ScaleStat(item, MeleeHash, StormSurgeRules.Blend(b.Insured ? StormSurgeRules.BossDamageFactor : StormSurgeRules.BossHeavyDamageFactor, strength));
            ok &= ScaleExp(item, StormSurgeRules.Blend(b.ExpFactor, strength));
            // 未登记的第三方首领也可能带 isBoss 标记，只有原版名单里的首领使用短时长。
            if (IsOfficialBoss(c) && CodexOfficialBossRegistry.IsOfficialBoss(c.characterPreset.nameKey))
                BossKillPace.Enroll(c, seconds: BossKillPaceRules.OfficialStormHeadSeconds);
            else
                BossKillPace.Enroll(c, BossKillPaceRules.StormHead);
            if (!ok) WarnOnce("岚化首领写完读回对不上: " + (c.characterPreset != null ? c.characterPreset.nameKey : c.name), null);
            return ok;
        }

        /// <summary>其余官方首领：只把血 ×2 并保留血量比例。已经乘着险境倍率的，和岚化首领一样折算后补差。</summary>
        internal static bool TryRaiseBoss(CharacterMainControl c, float strength)
        {
            Item item = c != null ? c.CharacterItem : null;
            if (item == null) return false;
            bool ok = ScaleHealth(c, item, StormSurgeRules.Blend(BossLifeOverTier(c, StormSurgeRules.OfficialBossLife), strength));
            if (!ok) WarnOnce("官方首领加血写完读回对不上: " + (c.characterPreset != null ? c.characterPreset.nameKey : c.name), null);
            return ok;
        }

        // ---------------- 读写这只角色自己的属性（写完读回） ----------------

        internal static bool ScaleHealth(CharacterMainControl c, Item item, float factor)
        {
            if (!(factor > 0f) || float.IsInfinity(factor)) return false;
            if (factor == 1f) return true;
            Stat stat = item.GetStat(HealthHash);
            if (stat == null) return false;
            Health h = c.Health;
            float fraction = h == null ? 0f : StormEyeRules.HealthFraction(h.CurrentHealth, h.MaxHealth);
            float want = stat.BaseValue * factor;
            stat.BaseValue = want;
            if (h != null && !h.IsDead && fraction > 0f) h.SetHealth(h.MaxHealth * fraction);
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
            internal float GunPull;
            internal float HealthBefore, HealthAfter, GunBefore, GunAfter, MeleeBefore, MeleeAfter;
            internal int ExpBefore, ExpAfter;
            internal bool Ok;
        }

        internal const int DevRecordCap = 256;
        internal static readonly System.Collections.Generic.List<DevBuffRecord> DevRecords = new System.Collections.Generic.List<DevBuffRecord>(DevRecordCap);

        private static DevBuffRecord DevBegin(CharacterMainControl c, CharacterRandomPreset preset, Item item, StormGruntBuff b, float gunPull)
        {
            var r = new DevBuffRecord
            {
                Character = c, Preset = preset, NameKey = preset.nameKey, Buff = b, GunPull = gunPull,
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
