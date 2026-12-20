using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Cysharp.Threading.Tasks;
using ItemStatsSystem;
using Duckov.Utilities;

namespace BossRush
{
    internal sealed partial class WavesArenaRuntimeModule
    {
        private Func<bool> hasLootBoxConfig;
        private Func<bool> getLootBoxBlocksBullets;

        internal void BindLootBoxPolicies(Func<bool> hasConfig, Func<bool> blocksBullets)
        {
            hasLootBoxConfig = hasConfig;
            getLootBoxBlocksBullets = blocksBullets;
        }

        /// <summary>
        /// 能当箱子模板的只有官方预制体本身：不在任何场景里（场景里的箱子、上一局留在地上的奖励箱、Mod 现造的箱子都不算）、
        /// 根物体本身是开着的、带模型。2026-12-20 前按 FindObjectsOfTypeAll 的顺序取第一个带掉落器的，运行时现造的
        /// 排在最前：实测在零号区连开两局，第二个通关箱抄的是第一局还躺在地上的那只（连它身上的外壳一起抄），
        /// 也可能抄到关着的、没模型的箱子，抄出来就看不见。
        /// </summary>
        private static bool IsCleanLootboxPrefab(InteractableLootbox box)
        {
            if (box == null || box.gameObject == null) return false;
            if (box.gameObject.scene.IsValid() || !box.gameObject.activeSelf) return false;
            if (box.GetComponent<PetProxy>() != null) return false;
            Renderer[] renderers = box.GetComponentsInChildren<Renderer>(true);
            return renderers != null && renderers.Length > 0;
        }

        internal static InteractableLootbox GetLootBoxTemplateWithLoader()
        {
            if (CachedLootBoxTemplateWithLoader != null)
            {
                return CachedLootBoxTemplateWithLoader;
            }

            try
            {
                var all = Resources.FindObjectsOfTypeAll<InteractableLootbox>();
                if (all != null)
                {
                    // 先只认干净的官方预制体；一个都没有时才退回旧口径（第一个带掉落器的），不比以前更差
                    for (int pass = 0; pass < 2 && CachedLootBoxTemplateWithLoader == null; pass++)
                    for (int i = 0; i < all.Length; i++)
                    {
                        var box = all[i];
                        if (box == null || (pass == 0 && !IsCleanLootboxPrefab(box)))
                        {
                            continue;
                        }

                        var loader = box.GetComponent<Duckov.Utilities.LootBoxLoader>();
                        if (loader != null)
                        {
                            CachedLootBoxTemplateWithLoader = box;
                            ModBehaviour.DevLog("[BossRush] 发现带 LootBoxLoader 的 Lootbox 模板: " + box.name);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[BossRush] 查找 LootBoxLoader 模板失败: " + ex.Message);
            }

            return CachedLootBoxTemplateWithLoader;
        }

        internal static InteractableLootbox GetDifficultyRewardLootBoxTemplate()
        {
            if (CachedDifficultyRewardLootBoxTemplate != null)
            {
                try
                {
                    ModBehaviour.DevLog("[BossRush] 使用缓存的通关奖励 Lootbox 模板: " + CachedDifficultyRewardLootBoxTemplate.name);
                }
                catch {}
                return CachedDifficultyRewardLootBoxTemplate;
            }

            try
            {
                var all = Resources.FindObjectsOfTypeAll<InteractableLootbox>();
                if (all != null)
                {
                    string mainName = null;
                    if (CachedLootBoxTemplateWithLoader != null)
                    {
                        mainName = CachedLootBoxTemplateWithLoader.name;
                        if (!string.IsNullOrEmpty(mainName) && mainName.EndsWith("(Clone)", StringComparison.Ordinal))
                        {
                            mainName = mainName.Substring(0, mainName.Length - "(Clone)".Length);
                        }
                    }

                    // 同 GetLootBoxTemplateWithLoader：先只认干净的官方预制体，没有再退回旧口径
                    for (int pass = 0; pass < 2 && CachedDifficultyRewardLootBoxTemplate == null; pass++)
                    for (int i = 0; i < all.Length; i++)
                    {
                        var box = all[i];
                        if (box == null || (pass == 0 && !IsCleanLootboxPrefab(box)))
                        {
                            continue;
                        }

                        var loader = box.GetComponent<Duckov.Utilities.LootBoxLoader>();
                        if (loader == null)
                        {
                            continue;
                        }

                        CachedDifficultyRewardLootBoxTemplate = box;
                        ModBehaviour.DevLog("[BossRush] 发现用于通关奖励的 Lootbox 模板: " + box.name);
                        break;
                    }

                    if (CachedDifficultyRewardLootBoxTemplate == null)
                    {
                        for (int i = 0; i < all.Length; i++)
                        {
                            var box = all[i];
                            if (box == null)
                            {
                                continue;
                            }

                            CachedDifficultyRewardLootBoxTemplate = box;
                            ModBehaviour.DevLog("[BossRush] 通关奖励未找到专用 Lootbox 模板，退回使用: " + box.name);
                            break;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ModBehaviour.DevLog("[BossRush] 查找通关奖励 Lootbox 模板失败: " + ex.Message);
            }

            // 如果没有找到不同的，就退回到 Boss 掉落使用的模板
            if (CachedDifficultyRewardLootBoxTemplate == null)
            {
                CachedDifficultyRewardLootBoxTemplate = GetLootBoxTemplateWithLoader();
            }

            return CachedDifficultyRewardLootBoxTemplate;
        }

        internal void ApplyLootBoxCoverSetting(InteractableLootbox lootbox, bool ignoreConfig = false)
        {
            if (lootbox == null)
            {
                return;
            }

            if (!ignoreConfig)
            {
                if (!hasLootBoxConfig() || getLootBoxBlocksBullets())
                {
                    return;
                }
            }

            try
            {
                Collider selfCol = lootbox.GetComponent<Collider>();
                if (selfCol != null && !selfCol.isTrigger)
                {
                    selfCol.isTrigger = true;
                }

                Collider[] childCols = lootbox.GetComponentsInChildren<Collider>(true);
                if (childCols != null)
                {
                    for (int i = 0; i < childCols.Length; i++)
                    {
                        Collider c = childCols[i];
                        if (c != null && !c.isTrigger)
                        {
                            c.isTrigger = true;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossRush] ApplyLootBoxCoverSetting 失败: " + e.Message);
            }
        }
    }
}
