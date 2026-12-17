// ============================================================================
// PetNestCompanionCare.cs - 随从行动方式、喂食与互动反应
// ============================================================================
// 玩家反馈：宠物感应范围比人大，常常是「它拽着我打」；没有正经养成，带出去打一架也看不出变化。
// 本文件只放与随从互动有关的状态与入口：
//   - 行动方式：跟随（默认）/ 主动 / 回避。状态存在崽的记录里（SCHEMA+ behaviour），
//     执行交给 PetNestCompanionAgent；交战触发复用 PetNestDownedHandler 已有的全场受伤订阅（只在带崽时存在）。
//   - 喂食：从随身背包挑最便宜的一份食物，给经验并回血，走现有 AddExp 与等级成长；同一只崽 10 分钟冷却。
//   - 摸摸、打招呼、要东西这些互动在 PetNestLife。
// 2026-12-03 起崽身上只剩「背包」一个交互；行动方式与喂食都在伙伴面板里（局内走 Tab 菜单的「伙伴」页签）。
// ============================================================================

using System;
using System.Collections.Generic;
using Duckov.Buffs;
using Duckov.ItemUsage;
using ItemStatsSystem;
using Saves;
using UnityEngine;

namespace BossRush
{
    /// <summary>随从行动方式。数值写进存档，不得改序。</summary>
    internal enum PetNestBehaviour
    {
        /// <summary>跟着主人；主人或崽交战后才出手，脱战 10 秒收手。</summary>
        Follow = 0,
        /// <summary>主动索敌（加入行动方式之前的老行为）。</summary>
        Active = 1,
        /// <summary>不出手、贴身跟随、无敌，并定时清掉流血中毒等负面状态。</summary>
        Avoid = 2,
    }

    internal static class PetNestCareService
    {
        /// <summary>回避档清理的负面状态。只认官方互斥标签，正面、未知的状态一律不动。</summary>
        internal static readonly Buff.BuffExclusiveTags[] AvoidCleansedTags =
        {
            Buff.BuffExclusiveTags.Bleeding,
            Buff.BuffExclusiveTags.Poison,
            Buff.BuffExclusiveTags.Nauseous,
            Buff.BuffExclusiveTags.Pain,
            Buff.BuffExclusiveTags.Burning,
            Buff.BuffExclusiveTags.Electric,
            Buff.BuffExclusiveTags.Freeze,
            Buff.BuffExclusiveTags.Stun,
        };

        internal static PetNestBehaviour Resolve(PetNestPetRecord pet)
        {
            int value = pet != null ? pet.behaviour : 0;
            return value >= 0 && value <= 2 ? (PetNestBehaviour)value : PetNestBehaviour.Follow;
        }

        internal static string Describe(PetNestBehaviour behaviour)
        {
            switch (behaviour)
            {
                case PetNestBehaviour.Active: return L10n.T("主动", "Aggressive");
                case PetNestBehaviour.Avoid: return L10n.T("回避", "Evasive");
                default: return L10n.T("跟随", "Follow");
            }
        }

        internal static string DescribeEffect(PetNestBehaviour behaviour)
        {
            switch (behaviour)
            {
                case PetNestBehaviour.Active: return L10n.T("看到敌人就上", "Engages any enemy it sees");
                case PetNestBehaviour.Avoid: return L10n.T("不出手、不掉血，定时清掉流血中毒", "Won't fight, takes no damage, shakes off bleeding and poison");
                default: return L10n.T("你开打它才帮忙，脱战就回来", "Only fights when you do, then comes back");
            }
        }

        /// <summary>设成某一种行动方式并落档；在场的随从立刻按新方式行动。</summary>
        internal static bool TrySetBehaviour(string petId, PetNestBehaviour target)
        {
            string error;
            if (string.IsNullOrEmpty(petId) || !PetNestPersistenceAccess.BeginTransaction(out error)) return false;
            try
            {
                PetNestPetRecord pet = PetNestService.TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                PetNestBehaviour now = target;
                pet.behaviour = (int)now;
                if (!PetNestService.StageCommit()) return false;
                PetNestCompanionRuntime.ApplyBehaviour(petId, now);
                return true;
            }
            catch (Exception e)
            {
                PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 切换行动方式失败: " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// 喂一份食物：挑随身背包里最便宜的一份（只认可堆叠或不按次数计的食物，避免吞掉多次用量的整件），
        /// 给 <see cref="PetNestTuning.FeedExp"/> 经验并回 10% 生命。经验与冷却先进候选事务，扣掉食物才提交；
        /// 提交失败把食物原样退回背包。companion 是它此刻在场的身体（不在场传 null，只长经验）；
        /// message 是给玩家看的结果，成败都有。
        /// </summary>
        internal static bool TryFeed(string petId, CharacterMainControl companion, out string message)
        {
            message = L10n.T("这会儿喂不了，稍后再试", "Can't feed it right now. Try again later");
            PetNestPetRecord live = PetNestService.TryGetPet(petId);
            if (live == null) return false;
            int minutes = FeedCooldownMinutesLeft(live);
            if (minutes > 0)
            {
                message = L10n.T("还饱着呢，" + minutes + " 分钟后再喂", "Still full. Try again in " + minutes + " min");
                return false;
            }

            Item food = FindCheapestFood();
            if (food == null)
            {
                message = L10n.T("背包里没有能吃的东西", "Nothing edible in your pack");
                return false;
            }
            string foodName = food.DisplayName;

            string error;
            if (!PetNestPersistenceAccess.BeginTransaction(out error)) return false;
            SkyIslandInventoryTransaction meal = null;
            bool accepted = false;
            PetNestPetRecord pet = null;
            int oldLevel = 0;
            try
            {
                pet = PetNestService.TryGetPet(petId);
                if (pet == null)
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                // 喂食会改变主角物品；任何后续落盘都必须把食物与成长放在同一批。
                // 复用背包的局内资产闸，无需等待基地仓库初始化。
                if (!PetNestSaveCoordinator.RequireBackpackAssetSnapshot(out error)
                    || !SkyIslandInventoryTransaction.TryReserve(CharacterMainControl.Main,
                        new[] { new SkyIslandIngredient(food.TypeID, 1) }, out meal))
                {
                    PetNestPersistenceAccess.AbortTransaction();
                    return false;
                }
                oldLevel = pet.level;
                PetNestProgressionService.AddExp(pet, PetNestTuning.FeedExp);
                pet.lastFeedUtcTicks = DateTime.UtcNow.Ticks;
                PetNestBond.Add(pet, 3);
                if (!PetNestService.StageCommit()) return false;
                // 候选包一旦接纳就不能退款；Commit/Dispose 只处置实际预留的原食物。
                accepted = true;
                meal.Commit();
            }
            catch (Exception e)
            {
                if (!accepted) PetNestPersistenceAccess.AbortTransaction();
                ModBehaviour.DevLog("[PetNest] 喂食失败: " + e.Message);
            }
            finally
            {
                if (meal != null) meal.Dispose();
            }
            if (!accepted) return false;

            // 物理写失败保留资产义务，交给已有协调器重试；不返食物、不撤已接纳的成长。
            if (!PetNestSaveCoordinator.RequestAssetFlush(out error))
                ModBehaviour.DevLog("[PetNest] 喂食保存待重试: " + error);
            HealCompanion(companion);
            PetNestLife life = PetNestLife.For(companion);
            if (life != null) life.Fed();
            message = L10n.T("吃掉了" + foodName + "，经验 +" + PetNestTuning.FeedExp,
                "Ate the " + foodName + ". +" + PetNestTuning.FeedExp + " exp");
            if (pet.level != oldLevel)
            {
                try
                {
                    PetNestCompanionRuntime.RefreshProgression(pet);
                    PetNestBaseIdleSpawner.RefreshProgression(companion, pet);
                }
                catch (Exception e) { ModBehaviour.DevLog("[PetNest] 喂食升级表现刷新失败: " + e.Message); }
                message += L10n.T("，升到 Lv" + pet.level + " 了！", ". Reached Lv" + pet.level + "!");
            }
            return true;
        }

        /// <summary>喂食冷却还剩几分钟（向上取整）；0 = 现在就能喂。面板与喂食本身共用。</summary>
        internal static int FeedCooldownMinutesLeft(PetNestPetRecord pet)
        {
            if (pet == null || pet.lastFeedUtcTicks <= 0) return 0;
            long cooldown = TimeSpan.FromMinutes(PetNestTuning.FeedCooldownMinutes).Ticks;
            long remaining = pet.lastFeedUtcTicks + cooldown - DateTime.UtcNow.Ticks;
            // 剩得比整个冷却还长，只能是系统时间被拨回来过：当作能喂
            return remaining > 0 && remaining <= cooldown ? Math.Max(1, (int)Math.Ceiling(TimeSpan.FromTicks(remaining).TotalMinutes)) : 0;
        }

        /// <summary>现在喂会喂掉哪份食物；随身背包里没有能吃的返回 null。</summary>
        internal static string NextFoodName()
        {
            Item food = FindCheapestFood();
            if (food == null) return null;
            try { return food.DisplayName; }
            catch (Exception) { return null; }
        }

        /// <summary>这只崽此刻在场的身体：局内是随从，基地是跟着走的那只；不在场返回 null。</summary>
        internal static CharacterMainControl FindOnField(string petId)
        {
            if (string.IsNullOrEmpty(petId)) return null;
            if (string.Equals(PetNestCompanionRuntime.ActiveCompanionPetId, petId, StringComparison.Ordinal))
                return PetNestCompanionRuntime.CompanionCharacter;
            return string.Equals(PetNestService.Nest.deployedPetId, petId, StringComparison.Ordinal)
                ? PetNestBaseIdleSpawner.ActiveCharacter : null;
        }

        /// <summary>
        /// 全场受伤回调里的交战判定（PetNestDownedHandler 只在带崽时订阅，O(1)，零分配）：
        /// 主人打了敌人、敌人打了主人或崽，都算交战，跟随档的崽据此出手。
        /// </summary>
        internal static void NotifyHurt(Health victim, DamageInfo info)
        {
            PetNestCompanionAgent followAgent = PetNestCompanionRuntime.CompanionAgent;
            if (followAgent == null || followAgent.Behaviour != PetNestBehaviour.Follow) return;
            CharacterMainControl companion = followAgent.Self;
            if (companion == null || victim == null) return;
            CharacterMainControl attacker = info.fromCharacter;
            if (attacker == null || attacker == companion) return;
            CharacterMainControl master = CharacterMainControl.Main;
            CharacterMainControl enemy = null;
            if (attacker == master)
            {
                CharacterMainControl target = victim.TryGetCharacter();
                if (target != null && target != companion && Team.IsEnemy(companion.Team, target.Team)) enemy = target;
            }
            else if ((victim == companion.Health || (master != null && victim == master.Health))
                && Team.IsEnemy(companion.Team, attacker.Team))
            {
                enemy = attacker;
            }
            if (enemy == null) return;
            PetNestCompanionAgent agent = PetNestCompanionRuntime.CompanionAgent;
            if (agent != null && agent.Behaviour == PetNestBehaviour.Follow) agent.NotifyEngaged(enemy);
        }

        private static Item FindCheapestFood()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            Inventory inventory = player != null && player.CharacterItem != null ? player.CharacterItem.Inventory : null;
            if (inventory == null || inventory.Content == null) return null;
            Item best = null;
            for (int i = 0; i < inventory.Content.Count; i++)
            {
                Item item = inventory.Content[i];
                if (item == null) continue;
                try
                {
                    if (!item.Stackable && item.MaxDurability > 0f) continue;
                    FoodDrink food = item.GetComponent<FoodDrink>();
                    if (food == null || food.energyValue <= 0f) continue;
                    // 崽爱吃百兽志小动物掉的生肉（2026-12-09）：包里有就先喂它，没有再挑最便宜的吃的。
                    if (item.TypeID == BestiaryItemIds.RawMeat) return item;
                    if (best == null || item.Value < best.Value) best = item;
                }
                catch (Exception) { /* 单件读取失败跳过 */ }
            }
            return best;
        }

        private static void HealCompanion(CharacterMainControl companion)
        {
            if (BossRushCoop.IsClient)
            {
                PetNestCoopRuntimeModule.RequestLocalDeployment(PetNestService.DeployedPet);
                return;
            }
            try
            {
                Health health = companion != null ? companion.Health : null;
                if (health == null || health.IsDead || health.MaxHealth <= 0f) return;
                health.SetHealth(Mathf.Min(health.MaxHealth, health.CurrentHealth + health.MaxHealth * PetNestTuning.FeedHealRatio));
            }
            catch (Exception) { /* 回血失败不影响经验 */ }
        }
    }
}
