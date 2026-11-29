// ============================================================================
// ZhurongCombat.cs - 祝融喷火器的弹种判定、弹种档切换与每股火的伤害结算
// ============================================================================
// 纯规则层，不持有 Unity 对象（只缓存两个从官方小能量弹预制体读出的系数）：
//   - IsCompatibleBullet：口径 PWS / PWL 的弹药都能装；
//   - ApplyAmmoProfile：按装着的弹改 ShotCount 的基础值（小能量弹 3 股，大型能量弹 5 股）。ShotCount 不在重铸池里，改基础值安全；
//   - AdjustStream：把「一发伤害平分到每股」改回「每股完整伤害」，统一弹药系数与点燃几率，按弹种与瞄准放大射程。
// 结算时机：ShootOneBullet 前置登记这一股（BeginStream），官方 Projectile.Init 前置按引用改好 context（AdjustPendingStream），
// 所以 Init 之后的各个后置（丧尸模式的穿甲 / 元素奖励、天空岛云蚋的弹道预判、半掩体修复）看到的都是最终值，
// 叠上去的加成不会被这里覆盖掉。一股只结算一次；武器编号与枪设置对不上的弹（别的枪、异常残留）原样放行。
// 射程不改基础值：BulletDistance 在重铸池里，重铸直接写它的基础值；换弹时改它会冲掉重铸结果。
// 面板射程就是小能量弹射程，大型能量弹在出弹时按 LargeProfile.Range / SmallProfile.Range 放大，重铸增减两种弹都吃得到。
// 股数被别的系统加过（如丧尸模式散射奖励）时，多出的股只分摊伤害、不加总伤，与官方加股的语义一致。
// 弹药系数：小能量弹与大型能量弹都按官方小能量弹（650）的伤害系数与穿甲加成算，两种弹每股伤害、穿甲相同；
// 强化小能量弹（1162）用它自己的系数，保留官方「强化穿甲」的意义。
// 点燃：官方按弹药的 buffChanceMultiplier 打折（2026-11-28 离线读官方表：650 为 0.6，918、1162 为 1.0），
// 小能量弹原本只有 21%；这里统一按枪面板的点燃几率（说明写的 35%），只往上补、不压低别处加的。
// ============================================================================

using System;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal static class ZhurongCombat
    {
        private const string DamageMultiplierKey = "damageMultiplier";
        private const string ArmorPiercingGainKey = "ArmorPiercingGain";

        private static bool baselineResolved;
        private static float baselineDamageMultiplier = 1f;
        private static float baselineArmorPiercingGain;
        /// <summary>ShootOneBullet 里正要打出去的那一股的枪；只在主线程、一次出弹之内有效。</summary>
        private static ItemAgent_Gun pendingShooter;

        internal static void ResetStaticCaches()
        {
            baselineResolved = false;
            baselineDamageMultiplier = 1f;
            baselineArmorPiercingGain = 0f;
            pendingShooter = null;
        }

        /// <summary>Projectile.Init 前置每发子弹都会问一次：没有登记时只做一次引用判空。</summary>
        internal static bool HasPendingStream { get { return !ReferenceEquals(pendingShooter, null); } }

        /// <summary>ShootOneBullet 前置：这一股确定会打出去，登记它的枪，等官方 Init 时结算。</summary>
        internal static void BeginStream(ItemAgent_Gun agent) { pendingShooter = agent; }

        /// <summary>ShootOneBullet 后置：清登记（Init 已经消费过时这里是空操作）。</summary>
        internal static void EndStream() { pendingShooter = null; }

        /// <summary>
        /// Projectile.Init 前置：只认刚由祝融登记的这一股（武器编号与枪设置都对得上），结算一次就清掉登记。
        /// 对不上的弹（别的枪；ShootOneBullet 半路抛异常留下的旧登记）原样放行。
        /// </summary>
        internal static void AdjustPendingStream(ref ProjectileContext context)
        {
            ItemAgent_Gun agent = pendingShooter;
            pendingShooter = null;
            if (agent == null || context.fromWeaponItemID != ZhurongConfig.TypeId
                || !ReferenceEquals(context.fromGunItemSetting, agent.GunItemSetting)) return;
            AdjustStream(agent, ref context);
        }

        internal static bool IsZhurong(Item item)
        {
            return item != null && item.TypeID == ZhurongConfig.TypeId;
        }

        internal static bool IsCompatibleBullet(Item bullet)
        {
            if (bullet == null || !DragonKingBossGunProfiles.IsBulletLike(bullet)) return false;
            string caliber = bullet.Constants != null ? bullet.Constants.GetString("Caliber", null) : null;
            return ZhurongConfig.IsAcceptedCaliber(caliber);
        }

        /// <summary>按弹种改每发股数的基础值（射程不动基础值，在 AdjustStream 里按弹种缩放，免得冲掉重铸过的射程）。值没变就不写，避免反复刷新面板。</summary>
        internal static void ApplyAmmoProfile(Item gunItem, int bulletTypeId)
        {
            if (!IsZhurong(gunItem) || gunItem.Stats == null || bulletTypeId <= 0) return;
            Stat shotCount = gunItem.Stats.GetStat("ShotCount");
            float streams = ZhurongConfig.ProfileFor(bulletTypeId).Streams;
            if (shotCount == null || Mathf.Approximately(shotCount.BaseValue, streams)) return;
            shotCount.BaseValue = streams;
            // 丧尸散射卡按「目标股数 − 当时的股数」固化了增量；基础股数一变（换弹 3 ↔ 5）就请它按现有入口重算，
            // 否则小弹领卡换大弹会变 7 股、大弹领卡换小弹只剩 3 股（CR-2026-11-29-004）
            ZombieModeRuntimeModule.RequestProjectileSpreadRebuild(gunItem);
        }

        /// <summary>官方 ShootOneBullet 给主角的每股射程是 BulletDistance + 0.4 米（ItemAgent_Gun，主角不乘 1.05）。</summary>
        internal const float OfficialPlayerDistancePadding = 0.4f;

        /// <summary>弹种与瞄准对射程的放大倍数（小弹腰射为 1）。判定（AdjustStream）与画面（StreamReach）共用。</summary>
        internal static float RangeScale(ZhurongAmmoProfile profile, bool inAds)
        {
            float rangeScale = profile.Range / ZhurongConfig.SmallProfile.Range;
            if (inAds) rangeScale *= ZhurongConfig.AdsRangeMultiplier;
            return rangeScale;
        }

        /// <summary>每股火实际飞多远：与官方 ShootOneBullet + AdjustStream 拼出的 context.distance 一致，画面按它画火头（CR-2026-11-29-005）。</summary>
        internal static float StreamReach(ItemAgent_Gun agent, ZhurongAmmoProfile profile)
        {
            float distance = agent.BulletDistance + OfficialPlayerDistancePadding;
            float rangeScale = RangeScale(profile, agent.IsInAds);
            return rangeScale > 1.001f ? distance * rangeScale : distance;
        }

        /// <summary>当前该按哪种弹显示与结算：优先已装进弹仓的弹，其次目标弹种。</summary>
        internal static int ResolveLoadedBulletType(ItemSetting_Gun gunSetting)
        {
            if (gunSetting == null) return 0;
            Item loaded = gunSetting.GetCurrentLoadedBullet();
            if (loaded != null) return loaded.TypeID;
            return gunSetting.TargetBulletID;
        }

        /// <summary>官方 ShootOneBullet 刚拼好、还没交给 Init 的这一股火：改成每股完整伤害、统一弹药系数与点燃几率、瞄准拉长射程。</summary>
        internal static void AdjustStream(ItemAgent_Gun agent, ref ProjectileContext context)
        {
            if (agent == null) return;

            Item bullet = agent.BulletItem;
            ZhurongAmmoProfile profile = ZhurongConfig.ProfileFor(bullet != null ? bullet.TypeID : 0);

            float damageMultiplier;
            float armorPiercingGain;
            ResolveAmmoFactors(bullet, out damageMultiplier, out armorPiercingGain);

            int streams = agent.ShotCount;
            float share = streams > profile.Streams ? (float)profile.Streams / streams : 1f;
            float damage = agent.Damage * damageMultiplier * agent.CharacterDamageMultiplier * share;
            if (agent.Damage > 1f && damage < 1f) damage = 1f;
            context.damage = damage;
            context.armorPiercing = agent.ArmorPiercing + armorPiercingGain;
            // 官方只有带了燃烧效果、且弹药是真子弹时才给几率（>0）；这里沿用这道门，只把弹药折扣补回枪面板的几率
            float igniteChance = agent.BuffChance;
            if (context.buff != null && context.buffChance > 0f && context.buffChance < igniteChance) context.buffChance = igniteChance;

            float rangeScale = RangeScale(profile, agent.IsInAds);
            if (rangeScale > 1.001f)
            {
                context.distance *= rangeScale;
                context.halfDamageDistance = context.distance * 0.5f;
            }
        }

        private static void ResolveAmmoFactors(Item bullet, out float damageMultiplier, out float armorPiercingGain)
        {
            if (bullet != null && bullet.TypeID == ZhurongConfig.EnhancedSmallCellTypeId && bullet.Constants != null)
            {
                damageMultiplier = bullet.Constants.GetFloat(DamageMultiplierKey, 1f);
                armorPiercingGain = bullet.Constants.GetFloat(ArmorPiercingGainKey, 0f);
                return;
            }
            EnsureBaseline();
            damageMultiplier = baselineDamageMultiplier;
            armorPiercingGain = baselineArmorPiercingGain;
        }

        /// <summary>官方小能量弹（650）预制体上的伤害系数与穿甲加成。官方编号写死，只读一次。</summary>
        private static void EnsureBaseline()
        {
            if (baselineResolved) return;
            baselineResolved = true;
            try
            {
                Item smallCell = ItemAssetsCollection.GetPrefab(ZhurongConfig.SmallCellTypeId);
                if (smallCell == null || smallCell.Constants == null) return;
                float multiplier = smallCell.Constants.GetFloat(DamageMultiplierKey, 1f);
                baselineDamageMultiplier = multiplier > 0f ? multiplier : 1f;
                baselineArmorPiercingGain = smallCell.Constants.GetFloat(ArmorPiercingGainKey, 0f);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(ZhurongConfig.LogPrefix + " 读官方小能量弹系数失败，按 1 倍结算: " + e.Message);
            }
        }
    }
}
