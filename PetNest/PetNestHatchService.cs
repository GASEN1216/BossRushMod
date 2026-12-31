// ============================================================================
// PetNestHatchService.cs - 遗种巢孵化、凝蛋与命名（实施计划 步骤 5）
// ============================================================================
// 硬约束（tests/PetNestHatchCommitGuard.py 守卫）：
//   - **commit-before-reveal**：roll 出来的结果必须先落档，再交给演出层回放。
//     本文件因此**不得** import 任何 View 符号——孵化演出只读已 commit 的结果，
//     一次孵化在任何时点断电/崩溃都不会出现"演出播了但崽没进巢"。
//   - **fail-closed 不消耗蛋**：血脉损坏、或已有血脉不在目录里时，提示并
//     原样保留蛋（官方 preset 改名会让老蛋漂移，绝不能把玩家的蛋吞掉）。
//   - 孵化 roll 三层（出身天赋 ×2 / 性格 ×1 / 异色）**孵化即锁定**，不可洗。
//   - 凝蛋从玩家背包与仓库扫 500059 与遗魂账本扣减，两侧都走事务式检查。
// ============================================================================

using System;
using System.Collections.Generic;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>一次孵化的结果快照。演出层只读它，不参与 roll，也不写档。</summary>
    internal sealed class PetNestHatchResult
    {
        /// <summary>孵出的崽（已在巢内、已落档）。</summary>
        internal PetNestPetRecord Pet;
        /// <summary>血脉显示名。</summary>
        internal string LineageDisplayName;
        /// <summary>是否异色。</summary>
        internal bool Shiny;
        /// <summary>本次是否由遗魂凝蛋而来。</summary>
        internal bool FromCondense;
    }

    /// <summary>遗种巢孵化服务。数据层，无任何演出与 UI 依赖。</summary>
    internal static class PetNestHatchService
    {
        #region 出身天赋表（数值草案，待 owner 审定）

        /// <summary>
        /// 出身天赋候选。数据形态镜像官方 EndowmentEntry 的 ModifierDescription：
        /// statKey + 数值 + 是否百分比。
        /// 注意 PetCapcity 是**格子数**（官方 Mathf.RoundToInt），必须用常量加而不是百分比。
        ///
        /// 两条硬约束：
        /// 1) statKey 必须是**角色 Item** 上真实存在的 stat。"Damage" 是武器 Item 的
        ///    stat，"SightDistance"/"DodgeChance" 在角色 Item 上不存在——挂上去
        ///    Item.AddModifier 会直接返回 false，天赋静默失效。
        /// 2) 百分比值的单位是**小数**（0.08 = +8%）：官方 ModifierType.PercentageAdd 走
        ///    `result *= Mathf.Max(0f, 1f + 累加值)`，写成 8f 会变成 +800%。
        /// </summary>
        private static readonly PetNestTalentEntry[] TalentPool =
        {
            MakeTalent("swift", "WalkSpeed", 0.08f, true),
            MakeTalent("sprinter", "RunSpeed", 0.08f, true),
            MakeTalent("tough", "MaxHealth", 0.12f, true),
            MakeTalent("fierce", "GunDamageMultiplier", 0.05f, true),
            MakeTalent("packmule", "PetCapcity", 2f, false),
            MakeTalent("brawler", "MeleeDamageMultiplier", 0.05f, true),
            MakeTalent("thickhide", "BodyArmor", 0.06f, true),
            MakeTalent("steady", "GunScatterMultiplier", -0.06f, true),
        };

        private static PetNestTalentEntry MakeTalent(string id, string statKey, float value, bool percentage)
        {
            PetNestTalentEntry entry = new PetNestTalentEntry();
            entry.id = id;
            entry.statKey = statKey;
            entry.value = value;
            entry.percentage = percentage;
            return entry;
        }

        #endregion

        #region 孵化

        // 杰夫在鸭王杯后送第一枚蛋。固定优先用杯赛的喷子，关掉它时按当前可产蛋的
        // Boss 目录取第一只。新蛋在投递前写入，旧蛋只读预览，翻页不会改背包或重抽。
        private static string QuestEggLineage()
        {
            const string starter = "Cname_Boss_Shot";
            // 关闭巢时目录不初始化。任务仍可发固定血脉的蛋，等玩家开启后再按已有蛋查目录。
            if (!PetNestLineageCatalog.IsBuilt || PetNestLineageCatalog.IsBossLineage(starter)) return starter;
            IList<PetNestLineageInfo> bosses = PetNestLineageCatalog.All;
            return bosses.Count > 0 ? bosses[0].LineageKey : null;
        }

        internal static bool TryStampQuestEgg(Item egg)
        {
            string key = QuestEggLineage();
            return egg != null && egg.TypeID == RelicEggConfig.TYPE_ID && !string.IsNullOrEmpty(key)
                && RelicEggConfig.TryStampLineage(egg, key) && RelicEggConfig.ReadLineage(egg) == key;
        }

        /// <summary>旧任务只按物品编号发蛋。仅兼容确实没有血脉键的蛋，已有值不猜测、不覆盖。</summary>
        internal static bool TryResolveEgg(Item egg, out string key, out PetNestLineageInfo lineage)
        {
            key = null;
            lineage = null;
            if (egg == null || egg.TypeID != RelicEggConfig.TYPE_ID) return false;
            key = RelicEggConfig.ReadLineage(egg);
            if (string.IsNullOrEmpty(key))
            {
                // ReadLineage 也会在读异常时返回 null。必须确认键不存在，保留空值、损坏数据和未知血脉。
                try
                {
                    if (egg.Variables == null || egg.Variables.GetEntry(RelicEggConfig.VAR_LINEAGE) != null) return false;
                }
                catch (Exception e)
                {
                    ModBehaviour.DevLog("[PetNest] 检查遗种蛋血脉失败: " + e.Message);
                    return false;
                }
                key = QuestEggLineage();
            }
            return !string.IsNullOrEmpty(key) && PetNestLineageCatalog.TryGet(key, out lineage) && lineage != null;
        }

        /// <summary>
        /// 孵化一枚遗种蛋。成功时蛋被消耗、崽已入巢并落档，result 非 null。
        ///
        /// fail-closed：无法确认血脉时返回 false 且**不消耗蛋**。
        /// </summary>
        internal static bool TryHatchEgg(Item egg, out PetNestHatchResult result, out string failureReasonId)
        {
            return TryHatchEggCore(egg, true, out result, out failureReasonId);
        }

        /// <param name="flush">false 时只提交候选、不落盘（全部孵化整批最后落一次）；提交成功即返回结果。</param>
        private static bool TryHatchEggCore(Item egg, bool flush, out PetNestHatchResult result, out string failureReasonId)
        {
            result = null;
            failureReasonId = null;

            if (egg == null)
            {
                failureReasonId = "egg_missing";
                return false;
            }

            string lineageKey;
            PetNestLineageInfo lineage;
            if (!TryResolveEgg(egg, out lineageKey, out lineage))
            {
                failureReasonId = "lineage_unknown";
                return false;
            }

            if (PetNestService.IsFull)
            {
                failureReasonId = "nest_full";
                return false;
            }

            PetNestPetRecord pet = RollNewPet(lineageKey);
            if (pet == null)
            {
                failureReasonId = "roll_failed";
                return false;
            }

            // 先可逆摘取蛋，再把新崽与原容器一起提交；销毁只发生在候选包已接管之后。
            Inventory origin = egg.InInventory;
            int position = origin != null ? origin.GetIndex(egg) : -1;
            if (position < 0) { failureReasonId = "egg_owner_missing"; return false; }
            PetNestSaveCoordinator.AssetSnapshotToken unusedSnapshot;
            if (!PetNestSaveCoordinator.RequireAssetSnapshot(out failureReasonId, out unusedSnapshot)) return false;
            Item removed;
            if (!origin.RemoveAt(position, out removed) || !ReferenceEquals(removed, egg))
            {
                if (removed == null && ReferenceEquals(egg.InInventory, origin) && ReferenceEquals(origin.GetItemAt(position), egg))
                    PetNestSaveCoordinator.ReleaseUnusedAssetSnapshot(unusedSnapshot);
                failureReasonId = "egg_detach_failed";
                return false;
            }
            if (!PetNestService.TryCommitHatch(pet, 0, out failureReasonId, false))
            {
                // 官方 AddAt 会覆盖非空槽位；只在原槽空闲时尝试归还，并核对通知后的真实归属。
                bool restored = ReferenceEquals(egg.InInventory, origin) && ReferenceEquals(origin.GetItemAt(position), egg);
                if (!restored && egg.InInventory == null && origin.GetItemAt(position) == null)
                    restored = origin.AddAt(egg, position) && ReferenceEquals(egg.InInventory, origin)
                        && ReferenceEquals(origin.GetItemAt(position), egg);
                if (restored) PetNestSaveCoordinator.ReleaseUnusedAssetSnapshot(unusedSnapshot);
                else
                    ModBehaviour.CriticalLog("[PetNest] 孵化回滚无法恢复蛋的原槽位");
                return false;
            }
            TryConsumeEgg(egg);
            // 文件写失败时完整候选与实物欠账一起保留，不能把旧蛋放回造成重复孵化。
            if (flush && !PetNestSaveCoordinator.RequestAssetFlush(out failureReasonId)) return false;

            result = new PetNestHatchResult();
            result.Pet = pet;
            result.LineageDisplayName = lineage.DisplayName;
            result.Shiny = pet.shiny;
            result.FromCondense = false;
            return true;
        }

        /// <summary>
        /// 全部孵化（审查 C-2，抽卡游戏的「十连」口径）：逐枚走与单枚相同的事务，每枚一次独立提交，
        /// 巢满或任何一枚失败就停下，已经孵出的照常保留。整批只在最后落一次盘（审查 CR-2026-10-18-006：
        /// 每枚都绕过节流同步写整档，一次点击会写 N 次）；落盘失败时已提交的崽仍在结果里，
        /// 候选与实物欠账由保存协调器保留重试，failureReasonId 带出写盘原因。
        /// 识别不了血脉的蛋跳过、原样保留，不拦后面的蛋。
        /// </summary>
        internal static List<PetNestHatchResult> TryHatchAll(IList<Item> eggs, out string failureReasonId)
        {
            failureReasonId = null;
            List<PetNestHatchResult> results = new List<PetNestHatchResult>();
            if (eggs == null) return results;
            bool committed = false;
            for (int i = 0; i < eggs.Count; i++)
            {
                if (PetNestService.IsFull)
                {
                    failureReasonId = "nest_full";
                    break;
                }
                PetNestHatchResult result;
                string reason;
                if (TryHatchEggCore(eggs[i], false, out result, out reason))
                {
                    committed = true;
                    if (result != null) results.Add(result);
                    continue;
                }
                if (reason == "lineage_unknown") continue;
                failureReasonId = reason;
                break;
            }

            string flushError;
            if (committed && !PetNestSaveCoordinator.RequestAssetFlush(out flushError) && failureReasonId == null)
            {
                failureReasonId = flushError;
            }
            return results;
        }

        /// <summary>
        /// 四层 roll：出身天赋 ×2（不重复）/ 性格 ×1 / 异色 / 炫彩。孵化即锁定，不可洗。
        /// </summary>

        internal static PetNestPetRecord RollNewPet(string lineageKey)
        {
            try
            {
                PetNestPetRecord pet = new PetNestPetRecord();
                pet.id = PetNestService.AllocatePetId();
                pet.lineageKey = lineageKey;
                pet.displayName = null;
                pet.birthTicks = DateTime.UtcNow.Ticks;
                pet.level = 1;
                pet.exp = 0;
                pet.state = (int)PetNestPetState.InNest;
                pet.talents = new List<PetNestTalentEntry>();
                pet.scars = new List<PetNestScarRecord>();

                // 异色（极为稀有）与炫彩（任意两色搭配）。两者独立 roll：
                // 异色的炫彩崽是双稀有，名字与光环都会同时体现。
                // 保底读已提交的计数；计数本身只在孵化事务里推进（PetNestService.TryCommitHatch）。
                PetNestNestData committed = PetNestService.Nest;
                pet.shiny = PetNestPity.ForceShiny(committed.hatchesSinceShiny)
                    || UnityEngine.Random.value < PetNestTuning.ShinyChance;
                if (PetNestPity.ForceChroma(committed.hatchesSinceChroma)
                    || UnityEngine.Random.value < PetNestTuning.ChromaChance)
                {
                    PetNestChroma.RollPair(
                        UnityEngine.Random.value, UnityEngine.Random.value,
                        out pet.chromaA, out pet.chromaB);
                }

                // 性格
                string[] personalities = PetNestTuning.AllPersonalityIds;
                if (personalities != null && personalities.Length > 0)
                {
                    pet.personalityId = personalities[UnityEngine.Random.Range(0, personalities.Length)];
                }

                // 出身天赋：不重复抽 TalentRollCount 条
                RollTalents(pet);

                pet.Normalize();
                return pet;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 孵化 roll 失败: " + e.Message);
                return null;
            }
        }

        private static void RollTalents(PetNestPetRecord pet)
        {
            if (TalentPool.Length == 0) return;
            int want = Mathf.Min(PetNestTuning.TalentRollCount, TalentPool.Length);

            List<int> indices = new List<int>(TalentPool.Length);
            for (int i = 0; i < TalentPool.Length; i++) indices.Add(i);

            for (int picked = 0; picked < want && indices.Count > 0; picked++)
            {
                int slot = UnityEngine.Random.Range(0, indices.Count);
                PetNestTalentEntry template = TalentPool[indices[slot]];
                indices.RemoveAt(slot);

                PetNestTalentEntry copy = new PetNestTalentEntry();
                copy.id = template.id;
                copy.statKey = template.statKey;
                copy.value = template.value;
                copy.percentage = template.percentage;
                pet.talents.Add(copy);
            }
        }

        private static bool TryConsumeEgg(Item egg)
        {
            try
            {
                egg.DestroyTree();
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 消耗遗种蛋失败: " + e.Message);
                return false;
            }
        }

        #endregion

        #region 凝蛋（遗魂定向兑换）

        /// <summary>该血脉当前是否够凝一枚蛋。</summary>
        internal static bool CanCondense(string lineageKey)
        {
            if (string.IsNullOrEmpty(lineageKey)) return false;
            if (!PetNestLineageCatalog.IsKnownLineage(lineageKey)) return false;
            return PetNestService.GetSouls(lineageKey) >= PetNestTuning.SoulsPerCondensedEgg;
        }

        /// <summary>遗魂够数、能直接凝蛋的血脉条数（孵化页签徽标、交互菜单「孵化」项的显隐共用）。</summary>
        internal static int CountCondensable()
        {
            int count = 0;
            IList<PetNestLineageInfo> lineages = PetNestLineageCatalog.All;
            for (int i = 0; i < lineages.Count; i++)
            {
                if (lineages[i] != null && CanCondense(lineages[i].LineageKey)) count++;
            }
            return count;
        }

        /// <summary>
        /// 用遗魂定向凝成一枚该血脉的遗种蛋，直接孵化入巢（不产出实体蛋，
        /// 避免"凝出来的蛋放不进背包"这种半成品状态）。
        ///
        /// 扣魂、入巢、孵化统计在同一份候选 Bundle 内一次提交，拒绝时整包不变。
        /// </summary>
        internal static bool TryCondenseAndHatch(
            string lineageKey, out PetNestHatchResult result, out string failureReasonId)
        {
            result = null;
            failureReasonId = null;

            if (string.IsNullOrEmpty(lineageKey))
            {
                failureReasonId = "lineage_unknown";
                return false;
            }

            PetNestLineageInfo lineage;
            if (!PetNestLineageCatalog.TryGet(lineageKey, out lineage) || lineage == null)
            {
                failureReasonId = "lineage_unknown";
                return false;
            }
            if (PetNestService.IsFull)
            {
                failureReasonId = "nest_full";
                return false;
            }
            if (!CanCondense(lineageKey))
            {
                failureReasonId = "souls_insufficient";
                return false;
            }

            PetNestPetRecord pet = RollNewPet(lineageKey);
            if (pet == null)
            {
                failureReasonId = "roll_failed";
                return false;
            }
            if (!PetNestService.TryCommitHatch(pet, PetNestTuning.SoulsPerCondensedEgg, out failureReasonId))
                return false;

            result = new PetNestHatchResult();
            result.Pet = pet;
            result.LineageDisplayName = lineage.DisplayName;
            result.Shiny = pet.shiny;
            result.FromCondense = true;
            return true;
        }

        #endregion

        #region 蛋的收集（玩家背包 + 仓库）

        /// <summary>
        /// 扫玩家背包与仓库里的遗种蛋。结果按血脉分组返回，供孵化面板列表使用。
        /// 惰性调用：只在打开面板时扫一次，不常驻、不每帧扫。
        /// </summary>
        internal static List<Item> CollectAvailableEggs()
        {
            List<Item> found = new List<Item>();
            try
            {
                CharacterMainControl player = CharacterMainControl.Main;
                if (player != null && player.CharacterItem != null)
                {
                    ScanInventoryForEggs(player.CharacterItem.Inventory, found);
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 扫描玩家背包遗种蛋失败: " + e.Message);
            }

            try
            {
                ScanInventoryForEggs(PlayerStorage.Inventory, found);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[PetNest] 扫描仓库遗种蛋失败: " + e.Message);
            }

            return found;
        }

        /// <summary>嵌套容器的下钻深度上限（结构安全阈值，防畸形数据造成的环）。</summary>
        private const int MaxEggScanDepth = 16;

        private static void ScanInventoryForEggs(Inventory inventory, List<Item> found)
        {
            if (inventory == null || found == null) return;
            foreach (Item item in inventory)
            {
                if (item == null) continue;
                ScanItemForEggs(item, found, 0);
            }
        }

        /// <summary>
        /// 递归找蛋：蛋可能被玩家塞在背包件、箱子这类容器里。
        /// 此前只扫顶层，放在容器里的蛋在孵化页直接看不见（蛋没丢，但玩家无从得知
        /// 要先把它拿出来）。深度限 16，每层独立 try/catch，单个物品读失败不影响其余。
        /// 只在打开孵化页时扫一次，非热路径。
        /// </summary>
        private static void ScanItemForEggs(Item item, List<Item> found, int depth)
        {
            if (item == null || found == null || depth > MaxEggScanDepth) return;

            try
            {
                if (item.TypeID == RelicEggConfig.TYPE_ID)
                {
                    // 蛋本身不是容器，命中即收，不再下钻
                    found.Add(item);
                    return;
                }
            }
            catch (Exception)
            {
                // 读 TypeID 失败：仍尝试下钻，容器坏掉不代表里面的蛋读不到
            }

            try
            {
                if (item.Slots != null)
                {
                    foreach (var slot in item.Slots)
                    {
                        if (slot == null || slot.Content == null) continue;
                        ScanItemForEggs(slot.Content, found, depth + 1);
                    }
                }
            }
            catch (Exception)
            {
                // 插槽不可枚举：继续试内部背包
            }

            try
            {
                if (item.Inventory != null)
                {
                    foreach (Item child in item.Inventory)
                    {
                        if (child == null) continue;
                        ScanItemForEggs(child, found, depth + 1);
                    }
                }
            }
            catch (Exception)
            {
                // 内部背包不可枚举：本条到此为止，不影响外层继续扫
            }
        }

        #endregion

        #region 命名（数据层）

        /// <summary>
        /// 给崽起名。空名恢复血脉默认名。名字只存在巢档里，不动本地化表。
        /// </summary>
        internal static bool TryRename(string petId, string displayName, out string failureReasonId)
        {
            return PetNestService.TryRenamePet(petId, SanitizeName(displayName), out failureReasonId);
        }

        /// <summary>
        /// 名字清洗：去首尾空白、限长。空串按"恢复默认名"处理。
        /// </summary>
        internal static string SanitizeName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string trimmed = raw.Trim();
            if (trimmed.Length == 0) return null;
            // 与输入框的 characterLimit 用同一个常量，避免数据层与 UI 层两套上限
            if (trimmed.Length > PetNestTuning.MaxPetNameLength)
            {
                trimmed = trimmed.Substring(0, PetNestTuning.MaxPetNameLength);
            }
            return trimmed;
        }

        #endregion
    }

    /// <summary>
    /// 炫彩 / 异色保底（纯规则，无状态）。计数存在巢数据里，孵化事务里推进；
    /// roll 前读已提交的计数判断「这一枚是不是保底枚」。
    /// </summary>
    internal static class PetNestPity
    {
        /// <summary>已经连续 N-1 枚不是炫彩，这一枚就是第 N 枚：必出。</summary>
        internal static bool ForceChroma(int hatchesSinceChroma)
        {
            return hatchesSinceChroma >= PetNestTuning.ChromaPityHatches - 1;
        }

        internal static bool ForceShiny(int hatchesSinceShiny)
        {
            return hatchesSinceShiny >= PetNestTuning.ShinyPityHatches - 1;
        }

        /// <summary>最多再孵几枚必出（含必出的那一枚），至少 1。</summary>
        internal static int RemainingUntilGuaranteed(int hatchesSince, int pityHatches)
        {
            return Math.Max(1, pityHatches - Math.Max(0, hatchesSince));
        }

        /// <summary>新崽入巢后推进计数：出了就清零，没出就 +1。</summary>
        internal static void Advance(PetNestNestData nest, PetNestPetRecord pet)
        {
            if (nest == null || pet == null) return;
            nest.hatchesSinceChroma = PetNestChroma.HasChroma(pet) ? 0 : nest.hatchesSinceChroma + 1;
            nest.hatchesSinceShiny = pet.shiny ? 0 : nest.hatchesSinceShiny + 1;
        }
    }
}
