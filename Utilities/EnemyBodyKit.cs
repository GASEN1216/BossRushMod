using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Utilities;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 给刷怪用的克隆预设换一副官方身体（末班编组站、潮闸镇共用；2026-12-24 owner「确保不要都是拾荒者」）。
    /// 官方的拾荒者、雇佣兵和多数 Boss 是同一副胶囊鸭身，只差缩放，换预设名看不出区别（2026-12-24 离线出图核过）；
    /// 轮廓真正不同的是机器蛛、四旋翼无人机、壮汉鸭这几副。两条路：
    /// - 机器：整份用官方预设（身体、动画、AI、枪是配套的），再经 <see cref="TameMachine"/> 收窄；
    /// - 壮汉：近战拾荒者的预设只换身体（<see cref="SwapBody"/>），AI、刀池、掉落、经验都还是拾荒者的。
    /// 只碰本次刷怪的克隆，从不写回官方资源；预设名写死，每张图的刷怪 owner 自己缓存查到的预设，每趟最多查一次。
    /// 反射字段缺失（官方改名）时原样返回 false / 不收窄并记一次警告，调用方退回原来的拾荒者。
    /// </summary>
    internal static class EnemyBodyKit
    {
        /// <summary>近战拾荒者：壮汉岗位的 AI 与掉落底子（刀池里本来就有大锤子和铲子）。</summary>
        internal const string MeleeScav = "EnemyPreset_Scav_Melee";
        /// <summary>黄色机器蛛（炮塔 + 四足）。</summary>
        internal const string Crawler = "EnemyPreset_Spider_Rifle_Strong";
        /// <summary>四旋翼无人机，身体悬在离地约 1.17 m。</summary>
        internal const string Quadcopter = "EnemyPreset_Drone_Rifle";
        /// <summary>壮汉鸭：只借身体，不用它的 Boss 数值、掉落与任务标记。</summary>
        internal const string Brute = "EnemyPreset_Boss_Island_NPC_Mud";

        /// <summary>机器自己的枪与子弹（官方 EnemyGun_Spider_Rifle）：留着才打得响，玩家本来就搜得到。</summary>
        private const int MachineGun = 341, MachineRound = 851;
        private const string PartsTag = "Electric";
        private const string BruteFeathers = "Duck Brown";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        private static readonly FieldInfo ModelField = typeof(CharacterRandomPreset).GetField("characterModel", Private);
        private static readonly FieldInfo ItemsField = typeof(CharacterRandomPreset).GetField("itemsToGenerate", Private);
        private static readonly int FeatherTint = Shader.PropertyToID("_AlphaMaskTint");

        /// <summary>按名字取官方预设：先查官方总表，查不到再退到已加载资源；都没有返回 null，由调用方退回拾荒者。</summary>
        internal static CharacterRandomPreset Find(string presetName)
        {
            try
            {
                GameplayDataSettings.CharacterRandomPresets data = GameplayDataSettings.CharacterRandomPresetData;
                if (data != null && data.presets != null)
                    foreach (CharacterRandomPreset preset in data.presets)
                        if (preset != null && preset.name == presetName) return preset;
            }
            catch (Exception e) { Debug.LogWarning("[EnemyBody] 官方预设总表读取失败：" + e.Message); }
            return SkyIslandEnemySources.Named(presetName);
        }

        /// <summary>把克隆预设的身体换成 <paramref name="body"/> 的那副；换不了返回 false，克隆保持原样。</summary>
        internal static bool SwapBody(CharacterRandomPreset clone, CharacterRandomPreset body)
        {
            if (clone == null || body == null || body.CharacterModel == null) return false;
            try
            {
                if (ModelField == null) throw new MissingFieldException("CharacterRandomPreset.characterModel");
                ModelField.SetValue(clone, body.CharacterModel);
                return clone.CharacterModel == body.CharacterModel;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[EnemyBody] 换身体失败，沿用原身体 " + clone.name + "：" + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 把整份机器预设收窄成一名普通守备：不算 Boss、经验与现金照拾荒者、不带骇入挂件（那是官方图的玩法）、
        /// 枪械倍率归 1（官方 1.5 再乘本图 ×1.25 会比步枪还疼）、和别的阵营互打时不占便宜；
        /// 身上只留枪、枪的子弹与电子杂物，去掉显卡、计算单元等高价件，不抬整图收益。
        /// </summary>
        internal static void TameMachine(CharacterRandomPreset clone, CharacterRandomPreset scav)
        {
            if (clone == null) return;
            clone.isBoss = false;
            clone.damageMultiplier = 1f;
            clone.aiCombatFactor = 1f;
            clone.specialAttachmentBases = new List<AISpecialAttachmentBase>();
            if (scav != null)
            {
                clone.exp = scav.exp;
                clone.hasCashChance = scav.hasCashChance;
                clone.cashRange = scav.cashRange;
            }
            try
            {
                if (ItemsField == null) throw new MissingFieldException("CharacterRandomPreset.itemsToGenerate");
                var own = ItemsField.GetValue(clone) as List<RandomItemGenerateDescription>;
                if (own == null) return;
                var kept = new List<RandomItemGenerateDescription>(own.Count);
                foreach (RandomItemGenerateDescription entry in own) if (IsMachinePart(entry)) kept.Add(entry);
                // 换成新表，不改官方那份列表。
                ItemsField.SetValue(clone, kept);
            }
            catch (Exception e) { Debug.LogWarning("[EnemyBody] 机器掉落收窄失败（沿用官方掉落）" + clone.name + "：" + e.Message); }
        }

        /// <summary>
        /// 壮汉鸭的羽色：官方 SodaCharacter 按贴图 alpha 圈出羽毛区，颜色取 <c>_AlphaMaskTint</c>。写在这只的 MaterialPropertyBlock 上，不碰共享材质；
        /// 要在换装之前调（只认它自己那两种材质，不会染到帽子和手里的家伙）。返回染了几块。
        /// </summary>
        internal static int TintFeathers(CharacterModel model, int rgb)
        {
            if (model == null) return 0;
            int painted = 0;
            var block = new MaterialPropertyBlock();
            var color = new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                Material material = part.sharedMaterial;
                if (material == null || !material.name.StartsWith(BruteFeathers, StringComparison.Ordinal) || !material.HasProperty(FeatherTint)) continue;
                part.GetPropertyBlock(block);
                block.SetColor(FeatherTint, color);
                part.SetPropertyBlock(block);
                painted++;
            }
            return painted;
        }

        private static bool IsMachinePart(RandomItemGenerateDescription entry)
        {
            if (entry.randomFromPool)
            {
                if (entry.itemPool.entries == null || entry.itemPool.entries.Count == 0) return false;
                foreach (var item in entry.itemPool.entries)
                    if (item.value.itemTypeID != MachineGun && item.value.itemTypeID != MachineRound) return false;
                return true;
            }
            if (entry.tags.entries == null) return false;
            foreach (var tag in entry.tags.entries)
                if (tag.value != null && tag.value.name == PartsTag) return true;
            return false;
        }
    }
}
