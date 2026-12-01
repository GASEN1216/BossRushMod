// ============================================================================
// BestiaryGearSetEffects.cs - 百兽志两件套的常驻属性与条件效果（挂在主角 CharacterItem 的属性上，脱套 / 切图 / 卸载时摘掉）
// ============================================================================
// 由 SetBonusRuntimeModule（Integration/Bonus/SetBonusManager.cs）的套装检测调用：装备槽变化与进图重建时 Refresh，
// 停用全部套装时 Clear。形态照冰霜套的电抗修饰（ThunderSetBonus：GetStat → new Modifier → AddModifier，停用时 RemoveModifier）。
// 属性表与条件表在 GearSetRegistry 的纯判据里；没有的属性键跳过（官方角色没有该属性时不加）。
//
// 条件效果（PC3，§4.12 按实际穿戴门控）：
//   Frame 由 SetBonusRuntimeModule.OnUpdate 每帧调；没穿齐时第一句 O(1) 返回。穿齐时每 0.1 秒看一次条件（不奔跑、站定、挨打后、
//   涉水、暴风天），条件翻转才换修饰（PercentageMultiply，挂在主角 CharacterItem 上，换物件 / 死亡时先摘）；天空岛的下落减速每帧判
//   （照浮石粉：BestiaryConsumableRules.ClampFall + 官方 Movement.SetYVelocity）。
//   受击类两条（仓库区近战击退、末班编组站挨打加速）不另开订阅：受击前缀的 BestiaryWeaponTraits.Apply 转到 OnMainHurt / OnMeleeHit，
//   击退经 BestiaryWeaponTraits.StartShove（官方 SetForceMoveVelocity），Boss 不吃。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using ItemStatsSystem.Stats;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryGearSetEffects
    {
        private readonly List<Stat> stats = new List<Stat>(4);
        private readonly List<Modifier> modifiers = new List<Modifier>(4);
        private readonly List<Stat> condStats = new List<Stat>(2);
        private readonly List<Modifier> condModifiers = new List<Modifier>(2);
        private Item appliedTo;
        private int activeSet = -1;
        private int condMask;
        private float nextPoll, lastMovedAt = float.MaxValue;

        /// <summary>穿着要听受击的套装（仓库区 / 末班编组站，本体或岚染）时是它的下标，否则 -1；受击前缀据此开门。</summary>
        private static int hitSet = -1;
        private static float mainHurtAt = float.NegativeInfinity;

        /// <summary>读数（F3 与全自动验收读回，不进存档）：击退次数、下落被压住的帧数、条件翻转次数；
        /// 现在穿齐的套装下标（-1 没有）、挂着的常驻属性条数、开着的条件位（套装模块只有一个实例，这里是它的镜像）。</summary>
        internal static int Knocks, FallClamps, ConditionFlips;
        internal static int WornSet = -1, WornStats, WornConditions;

        internal int ActiveSet { get { return activeSet; } }
        /// <summary>现在开着的条件位（GearSetRegistry.Cond*）。</summary>
        internal int ConditionMask { get { return condMask; } }
        internal static int HitSet { get { return hitSet; } }
        internal static bool KnockArmed { get { return GearSetRegistry.SetBiome(hitSet) == GearSetRegistry.WarehouseBiome; } }

        /// <summary>按当前头甲刷新：成套且和已挂的不同就换，不成套就摘。返回现在挂着的套装下标（-1 没有）。</summary>
        internal int Refresh(Item characterItem, int helmetId, int armorId)
        {
            int set = GearSetRegistry.BestiarySetOf(helmetId, armorId);
            if (set == activeSet && ReferenceEquals(characterItem, appliedTo)) return activeSet;
            Clear();
            if (set < 0 || characterItem == null) return activeSet;
            int biome = set % BestiaryItemIds.BiomeCount;
            bool storm = set >= BestiaryItemIds.BiomeCount;
            for (int i = 0; i < GearSetRegistry.SetStatBiome.Length; i++)
            {
                if (GearSetRegistry.SetStatBiome[i] != biome) continue;
                Add(characterItem, GearSetRegistry.SetStatKey[i], GearSetRegistry.SetStatValue[i], GearSetRegistry.SetStatPercent[i]);
            }
            if (storm) Add(characterItem, GearSetRegistry.StormSetStatKey, GearSetRegistry.StormSetStatValue, false);
            appliedTo = characterItem;
            activeSet = set;
            hitSet = GearSetRegistry.ListensToHits(set) ? set : -1;
            WornSet = set;
            WornStats = stats.Count;
            return activeSet;
        }

        private void Add(Item characterItem, string key, float value, bool percent)
        {
            try
            {
                Stat stat = characterItem.GetStat(key);
                if (stat == null) return;
                Modifier modifier = new Modifier(percent ? ModifierType.PercentageAdd : ModifierType.Add, value, this);
                stat.AddModifier(modifier);
                stats.Add(stat);
                modifiers.Add(modifier);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "套装属性挂不上 " + key + ": " + e.Message);
            }
        }

        internal void Clear()
        {
            SetConditions(0);
            for (int i = 0; i < stats.Count; i++)
            {
                try { if (stats[i] != null) stats[i].RemoveModifier(modifiers[i]); }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryItems.LogPrefix + "套装属性摘不掉: " + e.Message); }
            }
            stats.Clear();
            modifiers.Clear();
            appliedTo = null;
            activeSet = -1;
            hitSet = -1;
            WornSet = -1;
            WornStats = 0;
            mainHurtAt = float.NegativeInfinity;
            nextPoll = 0f;
            lastMovedAt = float.MaxValue;
        }

        // ---------------- 条件效果（每帧；没穿齐时第一句返回） ----------------

        internal void Frame(float now)
        {
            if (activeSet < 0) return;
            CharacterMainControl main = CharacterMainControl.Main;
            Health health = main != null ? main.Health : null;
            if (main == null || !ReferenceEquals(main.CharacterItem, appliedTo) || health == null || health.IsDead)
            {
                if (condMask != 0) SetConditions(0);
                return;
            }
            try
            {
                Movement movement = main.movementControl;
                if (GearSetRegistry.SlowsFall(activeSet) && movement != null)
                {
                    float clamped;
                    if (BestiaryConsumableRules.ClampFall(main.IsOnGround, main.Velocity.y, out clamped))
                    {
                        movement.SetYVelocity(clamped);
                        FallClamps++;
                    }
                }
                if (now < nextPoll) return;
                nextPoll = now + GearSetRegistry.ConditionPollSeconds;
                bool moving = movement != null && movement.Moving;
                bool running = movement != null && movement.Running;
                if (moving || lastMovedAt > now) lastMovedAt = now;
                int biome = GearSetRegistry.SetBiome(activeSet);
                bool wading = biome == GearSetRegistry.TidegateBiome && GearSetRegistry.Wading(main.BodyInWater, main.HeadInWater, main.Swimming);
                bool stormWeather = false;
                if (biome == GearSetRegistry.StormZoneBiome)
                {
                    TimeOfDayController time = TimeOfDayController.Instance;
                    LevelManager level = LevelManager.Instance;
                    stormWeather = time != null && level != null && GearSetRegistry.StormWeather((int)time.CurrentWeather, level.IsBaseLevel);
                }
                float sinceHurt = float.IsNegativeInfinity(mainHurtAt) ? -1f : now - mainHurtAt;
                int mask = GearSetRegistry.Conditions(activeSet, running, now - lastMovedAt, sinceHurt, wading, stormWeather);
                if (mask != condMask) SetConditions(mask);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "[WARNING] 套装条件效果失败: " + e.Message);
            }
        }

        /// <summary>换成 mask 这组条件的修饰：先全摘，再按位挂（只在条件翻转时调）。</summary>
        private void SetConditions(int mask)
        {
            for (int i = 0; i < condStats.Count; i++)
            {
                try { if (condStats[i] != null) condStats[i].RemoveModifier(condModifiers[i]); }
                catch (Exception e) { ModBehaviour.DevLog(BestiaryItems.LogPrefix + "套装条件摘不掉: " + e.Message); }
            }
            condStats.Clear();
            condModifiers.Clear();
            if (mask != condMask) ConditionFlips++;
            condMask = 0;
            WornConditions = 0;
            if (mask == 0 || appliedTo == null) return;
            for (int bit = 1; bit <= GearSetRegistry.CondStormWeather; bit <<= 1)
            {
                if ((mask & bit) == 0) continue;
                string a, b;
                float value;
                GearSetRegistry.ConditionStats(bit, out a, out b, out value);
                AddCondition(a, value);
                AddCondition(b, value);
            }
            condMask = mask;
            WornConditions = mask;
        }

        private void AddCondition(string key, float value)
        {
            if (string.IsNullOrEmpty(key)) return;
            try
            {
                Stat stat = appliedTo.GetStat(key);
                if (stat == null) return;
                Modifier modifier = new Modifier(ModifierType.PercentageMultiply, value, this);
                stat.AddModifier(modifier);
                condStats.Add(stat);
                condModifiers.Add(modifier);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(BestiaryItems.LogPrefix + "套装条件挂不上 " + key + ": " + e.Message);
            }
        }

        // ---------------- 受击前缀转来的两条（热路径：不分配、不写日志） ----------------

        /// <summary>主角挨了一下（不是效果伤害）：末班编组站那套记下时间，下一次条件判断时开加速。</summary>
        internal static void OnMainHurt(float now)
        {
            if (GearSetRegistry.SetBiome(hitSet) == GearSetRegistry.LastShiftBiome) mainHurtAt = now;
        }

        /// <summary>主角近战打中（BestiaryWeaponTraits.Frame 里转来，已在受击之后）：仓库区那套把目标往外推，Boss 不吃。</summary>
        internal static void OnMeleeHit(CharacterMainControl victim, Vector3 away, bool boss, float now)
        {
            if (victim == null || !GearSetRegistry.KnocksBack(hitSet, true, boss)) return;
            BestiaryWeaponTraits.StartShove(victim, away * GearSetRegistry.KnockSpeed, now + GearSetRegistry.KnockMeters / GearSetRegistry.KnockSpeed);
            Knocks++;
            BestiaryAbilityFx.RushDust(victim.transform.position, away, BestiaryFxStyle.Dust);
        }
    }
}
