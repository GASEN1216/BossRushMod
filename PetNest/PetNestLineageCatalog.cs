// ============================================================================
// PetNestLineageCatalog.cs - 遗种巢血脉目录（实施计划 步骤 1）
// ============================================================================
// 职责：把「哪些 Boss 有幼体、幼体长什么样、属什么元素」收敛成唯一查询入口。
//
// 资格口径（与 Mode G 普通官方 Boss 同源，owner 已批准）：
//   ModBehaviour.GetFilteredEnemyPresets() 的过滤池 + 三个自定义 Boss 常量。
//   Boss 池里关掉的官方 Boss 另记一张备用表：不再掉蛋、不凝蛋、不记遗魂，但玩家已有的崽和蛋照常认
//   （2026-12-20 玩家反馈「只有基地里看得到的宝宝能跟着下图」：此前关掉一只 Boss，它的崽在出击、
//   基地闲逛和窝里都查不到血脉，静默不出现）。资格判定走 IsKnownLineage / IsBossLineage，只看过滤池。
//   **不经宿主单例**：owner 由运行时模块显式传入，避免给冻结的宿主单例
//   引用分类基线增列（tests/ModBehaviourInstanceClassificationGuard.py）。
//
// fail-closed 纪律：
//   - 血脉 nameKey 在官方 preset 里查不到 -> 不进目录（该血脉不产蛋、不可孵化），
//     不阻塞其他血脉，也不回落到"随便找一个同阵营强敌"；
//   - 目录构建异常 -> 目录为空，整个遗种巢按"无可用血脉"降级，不崩。
//
// 元素推导：官方 preset 的 elementFactor_* 是**承伤系数**，越低越抗。
//   取最低的那一项当作该血脉的自有元素；全为 1（无偏好）时回落 physics。
//   自定义 Boss 走显式覆盖表，不参与推导。
// ============================================================================

using System;
using System.Collections.Generic;

namespace BossRush
{
    /// <summary>一个血脉的目录条目。身份与数值为快照，名字在取用时按当前语言解析。</summary>
    internal sealed class PetNestLineageInfo
    {
        /// <summary>血脉 key（官方 preset nameKey 或自定义 Boss 常量）。</summary>
        internal string LineageKey;
        private string _fallbackName;
        /// <summary>名字不缓存本地化结果：目录可早于语言表建成，玩家也可以随时切换语言。</summary>
        internal string DisplayName
        {
            get { return PetNestLineageCatalog.ResolveCurrentDisplayName(LineageKey, _fallbackName); }
            set { _fallbackName = value; }
        }
        /// <summary>血脉自有元素（远征亲和判定用）。</summary>
        internal ElementTypes Element;
        /// <summary>幼体视觉缩放档（只作用于 modelRoot）。</summary>
        internal float ModelScale;
        /// <summary>是否是本 Mod 的自定义 Boss。</summary>
        internal bool IsCustomBoss;
        /// <summary>百兽志的百兽（PetNestBeasts）：能孵能养，不算 Boss，不记遗魂。</summary>
        internal bool IsBeast;
    }

    /// <summary>遗种巢血脉目录。惰性构建，只在需要时扫一次 preset 缓存。</summary>
    internal static class PetNestLineageCatalog
    {
        #region 自定义 Boss 覆盖表

        /// <summary>
        /// 三个自定义 Boss 的血脉常量。它们不在官方 preset 池里，走显式登记。
        /// 幼体 adapter 不可用时 fail-closed 为该血脉不产蛋，不阻塞其他血脉。
        /// </summary>
        private static readonly string[] CustomBossLineageKeys =
        {
            DragonDescendantConfig.BOSS_NAME_KEY,
            DragonKingConfig.BossNameKey,
            PhantomWitchConfig.BossNameKey,
        };

        private static readonly Dictionary<string, ElementTypes> CustomBossElements =
            new Dictionary<string, ElementTypes>(StringComparer.Ordinal)
            {
                { DragonDescendantConfig.BOSS_NAME_KEY, ElementTypes.fire },
                { DragonKingConfig.BossNameKey, ElementTypes.fire },
                { PhantomWitchConfig.BossNameKey, ElementTypes.ghost },
            };

        /// <summary>
        /// 体型偏大的血脉仍用略小的缩放档，让全谱系幼体在视觉体量上大致齐平。
        /// 底模实际仍是官方红鸭 / 幽灵，不套用自定义 Boss 本人的巨大缩放。
        /// 首版只覆盖自定义 Boss；官方 Boss 一律用基准档。
        /// </summary>
        private static readonly Dictionary<string, float> LineageModelScaleOverrides =
            new Dictionary<string, float>(StringComparer.Ordinal)
            {
                { DragonDescendantConfig.BOSS_NAME_KEY, 0.62f },
                { DragonKingConfig.BossNameKey, 0.64f },
                { PhantomWitchConfig.BossNameKey, 0.62f },
            };

        #endregion

        #region 状态

        private static readonly object _lock = new object();
        private static Dictionary<string, PetNestLineageInfo> _byKey;
        /// <summary>Boss 池里关掉的官方 Boss：只给已有的崽和蛋查身份，不进可产蛋目录。</summary>
        private static Dictionary<string, PetNestLineageInfo> _reserveByKey;
        private static List<PetNestLineageInfo> _ordered;
        private static bool _built;

        /// <summary>目录是否已构建。</summary>
        internal static bool IsBuilt { get { return _built; } }

        /// <summary>目录条目数（未构建返回 0）。</summary>
        internal static int Count
        {
            get { lock (_lock) { return _ordered != null ? _ordered.Count : 0; } }
        }

        #endregion

        #region 构建

        /// <summary>
        /// 幂等构建。owner 为 null 时只登记自定义 Boss（官方池不可达）。
        /// </summary>
        internal static void EnsureBuilt(ModBehaviour owner)
        {
            if (_built) return;
            lock (_lock)
            {
                if (_built) return;
                Dictionary<string, PetNestLineageInfo> byKey =
                    new Dictionary<string, PetNestLineageInfo>(StringComparer.Ordinal);
                List<PetNestLineageInfo> ordered = new List<PetNestLineageInfo>(64);
                Dictionary<string, PetNestLineageInfo> reserve =
                    new Dictionary<string, PetNestLineageInfo>(StringComparer.Ordinal);

                try
                {
                    AddOfficialLineages(owner, byKey, ordered);
                    AddCustomLineages(byKey, ordered);
                    // 百兽只进按 key 查的表：遗魂、孵化滚动与 Boss 图鉴仍只认 Boss。
                    PetNestBeasts.AddLineages(byKey);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[PetNest] 血脉目录构建失败，按无可用血脉降级: " + e.Message);
                }

                try
                {
                    AddReserveLineages(owner, byKey, reserve);
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[PetNest] 关掉的 Boss 血脉备用表构建失败: " + e.Message);
                }

                _byKey = byKey;
                _reserveByKey = reserve;
                _ordered = ordered;
                _built = true;
                ModBehaviour.DevLog("[PetNest] 血脉目录构建完成，条目数=" + ordered.Count);
            }
        }

        private static void AddOfficialLineages(
            ModBehaviour owner,
            Dictionary<string, PetNestLineageInfo> byKey,
            List<PetNestLineageInfo> ordered)
        {
            if (owner == null) return;

            List<EnemyPresetInfo> pool = null;
            try { pool = owner.GetFilteredEnemyPresets(); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 读取 Boss 过滤池失败: " + e.Message);
                return;
            }
            AddOfficialEntries(pool, byKey, ordered, null);
        }

        /// <summary>
        /// Boss 池里关掉的官方 Boss（未过滤的全池减去已进目录的）：已有的崽照常跟随、闲逛、住窝。
        /// </summary>
        private static void AddReserveLineages(
            ModBehaviour owner,
            Dictionary<string, PetNestLineageInfo> byKey,
            Dictionary<string, PetNestLineageInfo> reserve)
        {
            if (owner == null) return;
            AddOfficialEntries(owner.BossFilterEnemyPresets, reserve, null, byKey);
        }

        private static void AddOfficialEntries(
            List<EnemyPresetInfo> pool,
            Dictionary<string, PetNestLineageInfo> byKey,
            List<PetNestLineageInfo> ordered,
            Dictionary<string, PetNestLineageInfo> skip)
        {
            if (pool == null) return;

            for (int i = 0; i < pool.Count; i++)
            {
                EnemyPresetInfo info = pool[i];
                if (info == null || string.IsNullOrEmpty(info.name)) continue;
                if (SandstormChampionPoolAdapter.IsPreset(info)) continue;
                if (EclipseBloomPoolAdapter.IsPreset(info)) continue;
                if (byKey.ContainsKey(info.name)) continue;
                if (skip != null && skip.ContainsKey(info.name)) continue;

                // fail-closed：nameKey 查不到官方 preset 就不进目录
                CharacterRandomPreset preset = PetNestCompanionSpawner.ResolveSourcePreset(info.name);
                if (preset == null) continue;

                PetNestLineageInfo entry = new PetNestLineageInfo();
                entry.LineageKey = info.name;
                entry.DisplayName = info.displayName;
                entry.Element = DeriveElement(preset);
                entry.ModelScale = ResolveModelScale(info.name);
                entry.IsCustomBoss = false;

                byKey[entry.LineageKey] = entry;
                if (ordered != null) ordered.Add(entry);
            }
        }

        private static void AddCustomLineages(
            Dictionary<string, PetNestLineageInfo> byKey,
            List<PetNestLineageInfo> ordered)
        {
            for (int i = 0; i < CustomBossLineageKeys.Length; i++)
            {
                string key = CustomBossLineageKeys[i];
                if (string.IsNullOrEmpty(key) || byKey.ContainsKey(key)) continue;

                PetNestLineageInfo entry = new PetNestLineageInfo();
                entry.LineageKey = key;
                entry.DisplayName = ResolveCustomDisplayName(key);
                ElementTypes element;
                entry.Element = CustomBossElements.TryGetValue(key, out element)
                    ? element
                    : ElementTypes.physics;
                entry.ModelScale = ResolveModelScale(key);
                entry.IsCustomBoss = true;

                byKey[entry.LineageKey] = entry;
                ordered.Add(entry);
            }
        }

        /// <summary>
        /// 自定义 Boss 血脉的显示名。
        ///
        /// 不再尝试从 preset 读：这三个 Boss 的 runtime preset 是各自生成时才构造的角色属性，
        /// 目录构建期必然查不到，结果就是面板上显示 "boss_dragonking" 这类裸 key。
        /// 直接复用各 Boss Config 的双语常量（与它们注册 EnemyPresetInfo.displayName 时同源）。
        /// </summary>
        private static string ResolveCustomDisplayName(string key)
        {
            if (string.Equals(key, DragonKingConfig.BossNameKey, StringComparison.Ordinal))
            {
                return L10n.T(DragonKingConfig.BossNameCN, DragonKingConfig.BossNameEN);
            }
            if (string.Equals(key, PhantomWitchConfig.BossNameKey, StringComparison.Ordinal))
            {
                return L10n.T(PhantomWitchConfig.BossNameCN, PhantomWitchConfig.BossNameEN);
            }
            if (string.Equals(key, DragonDescendantConfig.BOSS_NAME_KEY, StringComparison.Ordinal))
            {
                return L10n.T(DragonDescendantConfig.BOSS_NAME_CN, DragonDescendantConfig.BOSS_NAME_EN);
            }
            return key;
        }

        internal static string ResolveCurrentDisplayName(string key, string fallback)
        {
            if (string.IsNullOrEmpty(key)) return fallback ?? string.Empty;
            string wind = StormEnvoyHost.DisplayName(key);
            if (!string.IsNullOrEmpty(wind)) return wind;
            for (int i = 0; i < CustomBossLineageKeys.Length; i++)
                if (string.Equals(key, CustomBossLineageKeys[i], StringComparison.Ordinal))
                    return ResolveCustomDisplayName(key);
            // 官方缺词条返回 *key*；早期目录、筛选器排除的已有崽都不能把身份 key 当名字。
            string display = LocalizationHelper.GetLocalizedText(key);
            if (IsResolvedDisplayName(display, key)) return display;
            if (IsResolvedDisplayName(fallback, key)) return fallback;
            return L10n.T("未知血脉", "Unknown bloodline");
        }

        private static bool IsResolvedDisplayName(string display, string key)
        {
            return !string.IsNullOrWhiteSpace(display)
                && !string.Equals(display, key, StringComparison.Ordinal)
                && !string.Equals(display, "*" + key + "*", StringComparison.Ordinal);
        }

        /// <summary>
        /// 从 elementFactor_*（承伤系数，越低越抗）推导血脉自有元素。
        /// 全为 1（无偏好）时回落 physics。
        /// </summary>
        internal static ElementTypes DeriveElement(CharacterRandomPreset preset)
        {
            if (preset == null) return ElementTypes.physics;
            try
            {
                ElementTypes best = ElementTypes.physics;
                float bestFactor = preset.elementFactor_Physics;

                if (preset.elementFactor_Fire < bestFactor)
                {
                    bestFactor = preset.elementFactor_Fire; best = ElementTypes.fire;
                }
                if (preset.elementFactor_Ice < bestFactor)
                {
                    bestFactor = preset.elementFactor_Ice; best = ElementTypes.ice;
                }
                if (preset.elementFactor_Poison < bestFactor)
                {
                    bestFactor = preset.elementFactor_Poison; best = ElementTypes.poison;
                }
                if (preset.elementFactor_Electricity < bestFactor)
                {
                    bestFactor = preset.elementFactor_Electricity; best = ElementTypes.electricity;
                }
                if (preset.elementFactor_Space < bestFactor)
                {
                    bestFactor = preset.elementFactor_Space; best = ElementTypes.space;
                }
                if (preset.elementFactor_Ghost < bestFactor)
                {
                    bestFactor = preset.elementFactor_Ghost; best = ElementTypes.ghost;
                }

                // 无明显抗性偏好：回落 physics
                if (bestFactor >= 1f) return ElementTypes.physics;
                return best;
            }
            catch (Exception)
            {
                return ElementTypes.physics;
            }
        }

        private static float ResolveModelScale(string lineageKey)
        {
            float scale;
            if (!string.IsNullOrEmpty(lineageKey)
                && LineageModelScaleOverrides.TryGetValue(lineageKey, out scale))
            {
                return scale;
            }
            return PetNestTuning.DefaultCubModelScale;
        }

        #endregion

        #region 查询

        /// <summary>
        /// 按血脉 key 查身份：可产蛋的血脉，加上 Boss 池里关掉的官方 Boss（已有的崽和蛋照常认）。
        /// 未构建或查不到返回 false（调用方一律 fail-closed）。能不能掉蛋 / 凝蛋走 IsKnownLineage / IsBossLineage。
        /// </summary>
        internal static bool TryGet(string lineageKey, out PetNestLineageInfo info)
        {
            info = null;
            if (string.IsNullOrEmpty(lineageKey)) return false;
            lock (_lock)
            {
                if (_byKey != null && _byKey.TryGetValue(lineageKey, out info)) return true;
                return _reserveByKey != null && _reserveByKey.TryGetValue(lineageKey, out info);
            }
        }

        /// <summary>只查可产蛋的血脉（过滤池、三个自定义 Boss 与百兽）。</summary>
        private static bool TryGetEligible(string lineageKey, out PetNestLineageInfo info)
        {
            info = null;
            if (string.IsNullOrEmpty(lineageKey)) return false;
            lock (_lock)
            {
                return _byKey != null && _byKey.TryGetValue(lineageKey, out info);
            }
        }

        /// <summary>全部血脉（构建顺序）。返回内部列表的只读视图，调用方不得修改。</summary>
        internal static IList<PetNestLineageInfo> All
        {
            get
            {
                lock (_lock)
                {
                    if (_ordered == null) return new List<PetNestLineageInfo>();
                    return _ordered;
                }
            }
        }

        /// <summary>是不是 Boss 血脉（遗魂、Boss 掉蛋与崽的庆祝只认它）。</summary>
        internal static bool IsBossLineage(string lineageKey)
        {
            PetNestLineageInfo info;
            return TryGetEligible(lineageKey, out info) && !info.IsBeast;
        }

        /// <summary>该血脉是否可产蛋 / 可凝蛋（Boss 池里关掉的不算）。</summary>
        internal static bool IsKnownLineage(string lineageKey)
        {
            PetNestLineageInfo info;
            return TryGetEligible(lineageKey, out info);
        }

        /// <summary>
        /// 目的地契合的元素，第一项是主元素（天灾本身）。2026-10-17 补齐：此前每处只认一种，
        /// 火（龙裔、龙皇）、幽灵（幽灵女巫）、空间与抗性无偏好回落的物理血脉永远拿不到加成。
        /// 现在官方七种元素各落一处，任何血脉都有一个契合的目的地：
        ///   风暴海域 电 + 空间（雷暴撕开的裂隙）
        ///   酸雨废墟 毒 + 物理（断墙钢筋，皮糙肉厚才扛得住）
        ///   极寒荒原 冰 + 火（体温高不怕冻）+ 幽灵（本来就不怕冷）
        /// </summary>
        private static readonly ElementTypes[] StormSeaElements = { ElementTypes.electricity, ElementTypes.space };
        private static readonly ElementTypes[] AcidRuinsElements = { ElementTypes.poison, ElementTypes.physics };
        private static readonly ElementTypes[] FrozenWasteElements = { ElementTypes.ice, ElementTypes.fire, ElementTypes.ghost };
        private static readonly ElementTypes[] NoElements = new ElementTypes[0];

        /// <summary>目的地契合的全部元素（只读，调用方不得修改）。未知目的地返回空表。</summary>
        internal static ElementTypes[] GetDestinationElements(string destinationId)
        {
            if (string.Equals(destinationId, PetNestTuning.DestinationStormSea, StringComparison.Ordinal))
            {
                return StormSeaElements;
            }
            if (string.Equals(destinationId, PetNestTuning.DestinationAcidRuins, StringComparison.Ordinal))
            {
                return AcidRuinsElements;
            }
            if (string.Equals(destinationId, PetNestTuning.DestinationFrozenWaste, StringComparison.Ordinal))
            {
                return FrozenWasteElements;
            }
            return NoElements;
        }

        /// <summary>目的地的主元素（天灾本身）。未知目的地回落 physics。</summary>
        internal static ElementTypes GetDestinationElement(string destinationId)
        {
            ElementTypes[] elements = GetDestinationElements(destinationId);
            return elements.Length > 0 ? elements[0] : ElementTypes.physics;
        }

        /// <summary>该元素是否契合这个目的地（远征亲和判定的唯一入口）。</summary>
        internal static bool DestinationAcceptsElement(string destinationId, ElementTypes element)
        {
            ElementTypes[] elements = GetDestinationElements(destinationId);
            for (int i = 0; i < elements.Length; i++)
            {
                if (elements[i] == element) return true;
            }
            return false;
        }

        #endregion

        #region 清理

        /// <summary>
        /// 作废目录（Boss 池筛选变化 / preset 缓存刷新时）。下次 EnsureBuilt 会重建。
        /// </summary>
        internal static void Invalidate()
        {
            lock (_lock)
            {
                _byKey = null;
                _reserveByKey = null;
                _ordered = null;
                _built = false;
            }
        }

        /// <summary>静态缓存重置（Mod 卸载 / 宿主重建）。</summary>
        internal static void ResetStaticCaches()
        {
            Invalidate();
        }

        #endregion
    }
}
