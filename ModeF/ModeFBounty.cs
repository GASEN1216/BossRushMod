using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using ItemStatsSystem.Stats;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        #region Mode F 悬赏系统

        /// <summary>Mode F Boss 成长 Modifier 缓存</summary>
        private readonly Dictionary<CharacterMainControl, (Modifier hp, Modifier gunDmg, Modifier meleeDmg)> modeFBossModifiers
            = new Dictionary<CharacterMainControl, (Modifier hp, Modifier gunDmg, Modifier meleeDmg)>();
        /// <summary>
        /// 最近一次"玩家击杀带印记 Boss"的瞬时闩。
        /// 官方 Health 死亡序列先触发 OnDeadEvent（ModeF 在这里结算并移除印记），
        /// 再触发静态 Health.OnDead（战役目标采集器在这里读印记）。两者相差几行，
        /// 因此战役侧无法再从 BountyMarksByCharacterId 查到已被移除的印记。
        /// 这个闩只在同一次死亡的这两个回调之间有效，由 instanceID 配对，读取即失效。
        /// </summary>

        private bool modeFBountyLeaderDirty = false;
        private CharacterMainControl modeFBountyLeaderPreferred = null;
        private readonly HashSet<int> modeFActiveBossIdScratch = new HashSet<int>();
        private readonly List<int> modeFBountyIdScratch = new List<int>();
        private readonly Dictionary<int, int> modeFBossCarriedHighQualityLootCounts = new Dictionary<int, int>();
        private readonly Dictionary<int, int> modeFBossPendingHighQualityLootPenaltyCounts = new Dictionary<int, int>();
        private readonly HashSet<int> modeFHandledPreLootPlunderVictimIds = new HashSet<int>();
        private readonly HashSet<int> modeFPlunderSeenItemIdScratch = new HashSet<int>();
        private readonly List<Item> modeFTransferableAmmoScratch = new List<Item>();
        private readonly Dictionary<int, string> modeFBulletCaliberCache = new Dictionary<int, string>();
        private static readonly BindingFlags ModeFPrivateInstanceFlags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly FieldInfo modeFGunBulletCountCacheField =
            typeof(ItemSetting_Gun).GetField("_bulletCountCache", ModeFPrivateInstanceFlags);
        private static readonly FieldInfo modeFGunBulletCountHashField =
            typeof(ItemSetting_Gun).GetField("bulletCountHash", ModeFPrivateInstanceFlags);

        /// <summary>
        /// 记下"这一次玩家击杀的 Boss 是否带印记"，供随后的 Health.OnDead 读取。
        /// 必须在 BountyMarksByCharacterId.Remove 之前调用。
        /// </summary>
        private void LatchModeFPlayerBountyKill(int victimId, bool isBounty)
        {
            LatchPlayerBountyKill(victimId, isBounty);
        }

        internal bool HasModeFPlayerBountyKillLatch(int victimId)
        {
            return HasPlayerBountyKillLatch(victimId);
        }

        /// <summary>
        /// 读取并清掉印记闩。只有 instanceID 与闩上记录一致才算命中，
        /// 避免把上一次死亡的结果错记到另一个 Boss 身上。
        /// </summary>
        internal bool ConsumeModeFPlayerBountyKillLatch(int victimId)
        {
            return ConsumePlayerBountyKillLatch(victimId);
        }

        private void ResetModeFPlayerBountyKillLatch()
        {
            ResetPlayerBountyKillLatch();
        }

        private bool ShouldUseModeFAbstractPlunderLootTracking()
        {
            return useRandomBossLoot();
        }

        private void MarkModeFBountyLeaderDirty(CharacterMainControl preferredLeader = null)
        {
            modeFBountyLeaderDirty = true;
            if (preferredLeader != null)
            {
                modeFBountyLeaderPreferred = preferredLeader;
            }
        }

        private void RefreshModeFBountyLeaderIfDirty(CharacterMainControl victim = null)
        {
            if (!modeFBountyLeaderDirty)
            {
                return;
            }

            CharacterMainControl preferredLeader = modeFBountyLeaderPreferred;
            modeFBountyLeaderDirty = false;
            modeFBountyLeaderPreferred = null;
            CheckAndBroadcastLeaderChange(preferredLeader, victim);
        }

        /// <summary>
        /// 生成悬赏名单（第二阶段开始时调用）
        /// 当前规则：所有存活 Boss 初始都获得 1 层印记
        /// </summary>
        internal void GenerateBountyList()
        {
            try
            {
                List<CharacterMainControl> alive = modeFState.ActiveBosses;
                if (alive == null || alive.Count == 0)
                {
                    ModBehaviour.DevLog("[ModeF] GenerateBountyList: 无存活 Boss");
                    return;
                }

                // 清理无效引用
                for (int i = alive.Count - 1; i >= 0; i--)
                {
                    CharacterMainControl boss = alive[i];
                    if (boss == null || boss.gameObject == null || boss.Health == null || boss.Health.IsDead)
                    {
                        bool indexed = IsModeFBossIndexCurrent();
                        alive.RemoveAt(i);
                        if (indexed) RememberModeFBossIndex();
                        CleanupModeFBossRuntimeState(boss);
                    }
                }

                int total = alive.Count;

                modeFState.BountyMarksByCharacterId.Clear();
                MarkModeFHealthBarNamesDirty();

                for (int i = 0; i < total; i++)
                {
                    CharacterMainControl boss = alive[i];
                    int charId = boss.GetInstanceID();
                    modeFState.BountyMarksByCharacterId[charId] = 1;
                    EnsureModeFBossNameTag(boss);
                }

                // EnterModeFPhase 在名单和补位就绪后统一施压一次。
                MarkModeFBountyLeaderDirty();
                RefreshModeFBountyLeaderIfDirty();
                ModBehaviour.DevLog("[ModeF] [BOUNTY] allAliveMarked=" + total);
                ModBehaviour.DevLog("[ModeF] 悬赏名单已生成: " + total + "/" + total + " 个 Boss 被标记");
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] GenerateBountyList 失败: " + e.Message);
            }
        }

        /// <summary>
        /// Boss 被 Boss 击杀时的处理
        /// </summary>
        private void OnModeFBossKilledByBoss(CharacterMainControl killer, CharacterMainControl victim)
        {
            try
            {
                int victimId = victim.GetInstanceID();
                int killerId = killer.GetInstanceID();

                // 继承全部印记
                int victimMarks = 0;
                modeFState.BountyMarksByCharacterId.TryGetValue(victimId, out victimMarks);

                if (victimMarks > 0)
                {
                    int killerMarks = 0;
                    modeFState.BountyMarksByCharacterId.TryGetValue(killerId, out killerMarks);
                    modeFState.BountyMarksByCharacterId[killerId] = killerMarks + victimMarks;
                    modeFState.BountyMarksByCharacterId.Remove(victimId);
                    MarkModeFActorHealthBarNameDirty(killer);
                    MarkModeFActorHealthBarNameDirty(victim);

                    ModBehaviour.DevLog("[ModeF] Boss 继承印记: killer=" + killer.gameObject.name + " +" + victimMarks + " (总计=" + (killerMarks + victimMarks) + ")");

                    // Boss 成长按战胜目标的印记数结算，每层印记提供 5% 生命/伤害成长。
                    float growthPercent = 0.05f * victimMarks;
                    ApplyModeFBossGrowth(killer, growthPercent);
                    BroadcastModeFBossGrowth(killer, victim, growthPercent);
                }

                EnsureModeFBossNameTag(killer);

                MarkModeFBountyLeaderDirty(killer);
                RefreshModeFBountyLeaderIfDirty(victim);
                if (modeFState.CurrentPhase != ModeFPhase.Preparation) ApplyModeFPhasePressure();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFBossKilledByBoss 失败: " + e.Message);
            }
        }

        /// <summary>
        /// Boss 被玩家击杀时的处理
        /// </summary>
        internal void OnModeFBossKilledByPlayer(CharacterMainControl victim)
        {
            try
            {
                int victimId = victim.GetInstanceID();
                int victimMarks = 0;
                modeFState.BountyMarksByCharacterId.TryGetValue(victimId, out victimMarks);

                bool isBounty = victimMarks > 0;

                // 玩家击杀带印记 Boss 只加 1 印记
                if (isBounty)
                {
                    modeFState.PlayerBountyMarks += 1;
                    MarkModeFPlayerNameTagDirty();
                    ModBehaviour.DevLog("[ModeF] 玩家获得 +1 悬赏印记 (总计=" + modeFState.PlayerBountyMarks + ")");
                }

                // 官方死亡序列里 Health.OnDeadEvent（本函数所在链）先于 Health.OnDead 触发，
                // 而战役目标采集器挂在后者。所以印记必须在 Remove 之前落到闩上，
                // 否则战役侧永远查不到"这一杀带印记"，第 4 章的 BountyKills 恒为 0。
                LatchModeFPlayerBountyKill(victimId, isBounty);

                if (modeFState.BountyMarksByCharacterId.Remove(victimId))
                {
                    MarkModeFActorHealthBarNameDirty(victim);
                }
                modeFState.PlayerKillCount++;

                // 回血和最大生命成长
                var killReward = ApplyModeFKillReward(isBounty, victimMarks);

                // 工事补给发放
                GrantModeFKillRewards(modeFState.PlayerKillCount);

                // 击杀奖励气泡
                string killMsg = BuildModeFKillRewardBubbleText(
                    isBounty,
                    killReward.healAmount,
                    killReward.maxHealthGain,
                    killReward.bloodfireGain,
                    killReward.overloadStarted,
                    killReward.overloadExtension);
                ShowModeFRewardBubble(killMsg, killReward.overloadStarted ? 4f : 2.5f);

                CharacterMainControl mainPlayer = CharacterMainControl.Main;
                MarkModeFBountyLeaderDirty(mainPlayer);
                RefreshModeFBountyLeaderIfDirty(victim);
                if (modeFState.CurrentPhase != ModeFPhase.Preparation) ApplyModeFPhasePressure();
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [ERROR] OnModeFBossKilledByPlayer 失败: " + e.Message);
            }
        }

        /// <summary>玩家当前悬赏印记数，供 F3 验收断言赏金链真的结算了。</summary>
        internal int ModeFPlayerBountyMarksForValidation
        {
            get { return modeFState != null ? modeFState.PlayerBountyMarks : 0; }
        }

        /// <summary>
        /// Dev 验收专用：给场上一个存活 Boss 打上悬赏印记，再走既有
        /// OnModeFBossKilledByPlayer——印记结算、回血、最大生命成长、命火、
        /// 工事补给、领袖刷新整条链由产品代码自己跑完，这里只负责「击杀了一个悬赏目标」
        /// 这个前提。不直接改 PlayerBountyMarks，那样只会测到一个赋值语句。
        /// </summary>
        internal bool DebugAwardModeFBountyMarkForValidation(out string reason)
        {
            reason = null;
            if (!ModBehaviour.DevModeEnabled) { reason = "dev_mode_disabled"; return false; }
            if (!modeFActive || modeFState == null || !modeFState.IsActive)
            {
                reason = "mode_f_not_active";
                return false;
            }

            CharacterMainControl victim = null;
            for (int i = 0; i < modeFState.ActiveBosses.Count; i++)
            {
                CharacterMainControl candidate = modeFState.ActiveBosses[i];
                if (candidate == null || candidate.gameObject == null) continue;
                if (candidate.Health == null || candidate.Health.IsDead) continue;
                victim = candidate;
                break;
            }
            if (victim == null)
            {
                reason = "no_alive_registered_boss";
                return false;
            }

            try
            {
                // 悬赏印记本来由 GenerateBountyList 写入；这里补写是为了让被击杀者
                // 一定是「带印记的目标」，从而走进 isBounty 分支（+1 印记那条）。
                modeFState.BountyMarksByCharacterId[victim.GetInstanceID()] = 1;
                OnModeFBossKilledByPlayer(victim);
            }
            catch (Exception e)
            {
                reason = e.GetType().Name + ":" + e.Message;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 对 Boss 应用成长（生命+伤害）
        /// </summary>
        private void ApplyModeFBossGrowth(CharacterMainControl boss, float growthPercent)
        {
            try
            {
                var characterItem = boss.CharacterItem;
                if (characterItem == null) return;

                // 移除旧 Modifier
                bool hadOldMods = modeFBossModifiers.TryGetValue(boss, out var oldMods);
                if (hadOldMods)
                {
                    try
                    {
                        Stat oldHpStat = BossStatScaling.GetGrowthStat(characterItem, "MaxHealth");
                        if (oldHpStat != null && oldMods.hp != null) oldHpStat.RemoveModifier(oldMods.hp);
                    }
                    catch { }
                    try
                    {
                        Stat oldGunStat = BossStatScaling.GetGrowthStat(characterItem, "GunDamageMultiplier");
                        if (oldGunStat != null && oldMods.gunDmg != null) oldGunStat.RemoveModifier(oldMods.gunDmg);
                    }
                    catch { }
                    try
                    {
                        Stat oldMeleeStat = BossStatScaling.GetGrowthStat(characterItem, "MeleeDamageMultiplier");
                        if (oldMeleeStat != null && oldMods.meleeDmg != null) oldMeleeStat.RemoveModifier(oldMods.meleeDmg);
                    }
                    catch { }
                }

                // 计算累积成长倍率
                float existingGrowth = 0f;
                if (hadOldMods && oldMods.hp != null)
                {
                    Stat hpStat = BossStatScaling.GetGrowthStat(characterItem, "MaxHealth");
                    if (hpStat != null && hpStat.BaseValue > 0)
                    {
                        existingGrowth = oldMods.hp.Value / hpStat.BaseValue;
                    }
                }
                float totalGrowth = existingGrowth + growthPercent;

                Modifier newHpMod = null;
                Modifier newGunMod = null;
                Modifier newMeleeMod = null;

                // 生命值成长
                Stat maxHealthStat = BossStatScaling.GetGrowthStat(characterItem, "MaxHealth");
                if (maxHealthStat != null)
                {
                    float hpDelta = maxHealthStat.BaseValue * totalGrowth;
                    if (hpDelta > 0)
                    {
                        float oldMaxHp = maxHealthStat.Value;
                        newHpMod = new Modifier(ModifierType.Add, hpDelta, owner);
                        maxHealthStat.AddModifier(newHpMod);

                        // 当前血量同步提升
                        Health health = boss.Health;
                        if (health != null)
                        {
                            float actualIncrease = maxHealthStat.Value - oldMaxHp;
                            health.CurrentHealth = Mathf.Min(health.CurrentHealth + actualIncrease, maxHealthStat.Value);
                        }
                    }
                }

                // 伤害成长
                Stat gunDmgStat = BossStatScaling.GetGrowthStat(characterItem, "GunDamageMultiplier");
                if (gunDmgStat != null)
                {
                    float gunDelta = gunDmgStat.BaseValue * totalGrowth;
                    if (gunDelta > 0)
                    {
                        newGunMod = new Modifier(ModifierType.Add, gunDelta, owner);
                        gunDmgStat.AddModifier(newGunMod);
                    }
                }

                // 近战伤害成长
                Stat meleeDmgStat = BossStatScaling.GetGrowthStat(characterItem, "MeleeDamageMultiplier");
                if (meleeDmgStat != null)
                {
                    float meleeDelta = meleeDmgStat.BaseValue * totalGrowth;
                    if (meleeDelta > 0)
                    {
                        newMeleeMod = new Modifier(ModifierType.Add, meleeDelta, owner);
                        meleeDmgStat.AddModifier(newMeleeMod);
                    }
                }

                modeFBossModifiers[boss] = (newHpMod, newGunMod, newMeleeMod);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] ApplyModeFBossGrowth 失败: " + e.Message);
            }
        }

        private void RemoveModeFBossGrowthModifiers(CharacterMainControl boss)
        {
            if (object.ReferenceEquals(boss, null))
            {
                return;
            }

            (Modifier hp, Modifier gunDmg, Modifier meleeDmg) oldMods;
            if (!modeFBossModifiers.TryGetValue(boss, out oldMods))
            {
                return;
            }

            try
            {
                if (!(boss == null))
                {
                    Item characterItem = boss.CharacterItem;
                    if (characterItem != null)
                    {
                        Stat oldHpStat = BossStatScaling.GetGrowthStat(characterItem, "MaxHealth");
                        if (oldHpStat != null && oldMods.hp != null)
                        {
                            oldHpStat.RemoveModifier(oldMods.hp);
                        }

                        Stat oldGunStat = BossStatScaling.GetGrowthStat(characterItem, "GunDamageMultiplier");
                        if (oldGunStat != null && oldMods.gunDmg != null)
                        {
                            oldGunStat.RemoveModifier(oldMods.gunDmg);
                        }

                        Stat oldMeleeStat = BossStatScaling.GetGrowthStat(characterItem, "MeleeDamageMultiplier");
                        if (oldMeleeStat != null && oldMods.meleeDmg != null)
                        {
                            oldMeleeStat.RemoveModifier(oldMods.meleeDmg);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] RemoveModeFBossGrowthModifiers failed: " + e.Message);
            }

            modeFBossModifiers.Remove(boss);
        }

        /// <summary>
        /// 比较并交换装备（头盔/护甲/枪）
        /// </summary>
        private void CompareAndSwapEquipment(CharacterMainControl killer, CharacterMainControl victim)
        {
            try
            {
                if (killer == null || victim == null) return;
                if (killer.CharacterItem == null || victim.CharacterItem == null) return;

                Vector3 lootDropPosition = GetModeFBountyDropPosition(victim, killer);

                // 比较头盔
                TrySwapSlot(killer, victim, "Helmat", lootDropPosition);
                // 比较护甲
                TrySwapSlot(killer, victim, "Armor", lootDropPosition);
                // 比较枪
                TrySwapGun(killer, victim, lootDropPosition);
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] CompareAndSwapEquipment 失败: " + e.Message);
            }
        }

        internal bool TryHandleModeFBossPreLootPlunder(CharacterMainControl killer, CharacterMainControl victim)
        {
            try
            {
                if (!modeFActive || killer == null || victim == null || object.ReferenceEquals(killer, victim))
                {
                    return false;
                }

                int victimId = victim.GetInstanceID();
                int victimMarks;
                if (!TryGetModeFBountyMarks(victimId, out victimMarks, "TryHandleModeFBossPreLootPlunder") || victimMarks <= 0)
                {
                    return false;
                }

                if (!IsTrackedModeFBoss(killer))
                {
                    return false;
                }

                if (!modeFHandledPreLootPlunderVictimIds.Add(victimId))
                {
                    return false;
                }

                if (!ShouldUseModeFAbstractPlunderLootTracking())
                {
                    CompareAndSwapEquipment(killer, victim);
                    ModBehaviour.DevLog("[ModeF] Boss 预掠夺已执行即时换装，但当前关闭了随机掉落，跳过抽象战利品继承");
                    return true;
                }

                int physicalHighQualityCount = CountModeFPlunderableHighQualityItems(victim);
                CompareAndSwapEquipment(killer, victim);
                int carriedHighQualityCount = ConsumeModeFBossCarriedHighQualityLootCount(victim);
                int totalTransferredCount = physicalHighQualityCount + carriedHighQualityCount;

                if (physicalHighQualityCount > 0)
                {
                    AddModeFBossPendingHighQualityLootPenaltyCount(victim, physicalHighQualityCount);
                }

                if (totalTransferredCount > 0)
                {
                    AddModeFBossCarriedHighQualityLootCount(killer, totalTransferredCount);
                }

                ModBehaviour.DevLog("[ModeF] Boss 高品质战利品转移: killer="
                    + killer.gameObject.name
                    + ", victim=" + victim.gameObject.name
                    + ", physicalQ6+=" + physicalHighQualityCount
                    + ", carried+=" + carriedHighQualityCount
                    + ", transferred=" + totalTransferredCount);

                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[ModeF] [WARNING] TryHandleModeFBossPreLootPlunder 失败: " + e.Message);
                return false;
            }
        }

        private int CountModeFPlunderableHighQualityItems(CharacterMainControl character)
        {
            try
            {
                Item characterItem = character != null ? character.CharacterItem : null;
                if (characterItem == null)
                {
                    return 0;
                }

                int count = 0;
                modeFPlunderSeenItemIdScratch.Clear();

                try
                {
                    var slots = characterItem.Slots;
                    if (slots != null)
                    {
                        for (int i = 0; i < slots.Count; i++)
                        {
                            Slot slot = slots[i];
                            Item slotItem = slot != null ? slot.Content : null;
                            if (slotItem == null)
                            {
                                continue;
                            }

                            int itemId = slotItem.GetInstanceID();
                            if (!modeFPlunderSeenItemIdScratch.Add(itemId))
                            {
                                continue;
                            }

                            if (slotItem.Quality >= 6)
                            {
                                count++;
                            }
                        }
                    }
                }
                catch { }

                try
                {
                    Inventory inventory = characterItem.Inventory;
                    if (inventory != null)
                    {
                        // 原版 Inventory 只包装 Content 并过滤空项，这里仍按原顺序判空、去重。
                        foreach (Item inventoryItem in inventory.Content)
                        {
                            if (inventoryItem == null)
                            {
                                continue;
                            }

                            int itemId = inventoryItem.GetInstanceID();
                            if (!modeFPlunderSeenItemIdScratch.Add(itemId))
                            {
                                continue;
                            }

                            if (inventoryItem.Quality >= 6)
                            {
                                count++;
                            }
                        }
                    }
                }
                catch { }

                modeFPlunderSeenItemIdScratch.Clear();
                return count;
            }
            catch
            {
                modeFPlunderSeenItemIdScratch.Clear();
                return 0;
            }
        }

        private void AddModeFBossCarriedHighQualityLootCount(CharacterMainControl boss, int count)
        {
            if (boss == null || count == 0)
            {
                return;
            }

            int bossId = boss.GetInstanceID();
            int existing = 0;
            modeFBossCarriedHighQualityLootCounts.TryGetValue(bossId, out existing);
            int next = existing + count;
            if (next > 0)
            {
                modeFBossCarriedHighQualityLootCounts[bossId] = next;
            }
            else
            {
                modeFBossCarriedHighQualityLootCounts.Remove(bossId);
            }
        }

        internal int ConsumeModeFBossCarriedHighQualityLootCount(CharacterMainControl boss)
        {
            if (boss == null)
            {
                return 0;
            }

            int bossId = boss.GetInstanceID();
            int count = 0;
            if (!modeFBossCarriedHighQualityLootCounts.TryGetValue(bossId, out count))
            {
                return 0;
            }

            modeFBossCarriedHighQualityLootCounts.Remove(bossId);
            return Mathf.Max(0, count);
        }

        private void AddModeFBossPendingHighQualityLootPenaltyCount(CharacterMainControl boss, int count)
        {
            if (boss == null || count <= 0)
            {
                return;
            }

            int bossId = boss.GetInstanceID();
            int existing = 0;
            modeFBossPendingHighQualityLootPenaltyCounts.TryGetValue(bossId, out existing);
            modeFBossPendingHighQualityLootPenaltyCounts[bossId] = existing + count;
        }

        internal int ConsumeModeFBossPendingHighQualityLootPenaltyCount(CharacterMainControl boss)
        {
            if (boss == null)
            {
                return 0;
            }

            int bossId = boss.GetInstanceID();
            int count = 0;
            if (!modeFBossPendingHighQualityLootPenaltyCounts.TryGetValue(bossId, out count))
            {
                return 0;
            }

            modeFBossPendingHighQualityLootPenaltyCounts.Remove(bossId);
            return Mathf.Max(0, count);
        }

        private void ClearModeFBossPlunderLootState(CharacterMainControl boss)
        {
            if (boss == null)
            {
                return;
            }

            int bossId = boss.GetInstanceID();
            modeFBossCarriedHighQualityLootCounts.Remove(bossId);
            modeFBossPendingHighQualityLootPenaltyCounts.Remove(bossId);
            modeFHandledPreLootPlunderVictimIds.Remove(bossId);
        }

        private void ClearAllModeFBossPlunderLootState()
        {
            modeFBossCarriedHighQualityLootCounts.Clear();
            modeFBossPendingHighQualityLootPenaltyCounts.Clear();
            modeFHandledPreLootPlunderVictimIds.Clear();
            modeFPlunderSeenItemIdScratch.Clear();
            modeFTransferableAmmoScratch.Clear();
            modeFBulletCaliberCache.Clear();
        }

        private void TrySwapSlot(CharacterMainControl killer, CharacterMainControl victim, string slotTag, Vector3 lootDropPosition)
        {
            try
            {
                if (killer == null || victim == null) return;
                if (killer.CharacterItem == null || victim.CharacterItem == null) return;


                Item killerItem = GetModeFEquippedItemBySlot(killer, slotTag);
                Item victimItem = GetModeFEquippedItemBySlot(victim, slotTag);

                // 遍历 killer 的装备槽找到对应 tag 的物品

                if (victimItem == null) return;
                int victimQuality = victimItem.Quality;
                int killerQuality = killerItem != null ? killerItem.Quality : 0;

                if (victimQuality > killerQuality)
                {
                    if (TrySwapModeFItemsBetweenCharacters(killer, victim, victimItem, killerItem, lootDropPosition))
                    {
                        ModBehaviour.DevLog("[ModeF] Boss 换装 [" + slotTag + "]: Q" + killerQuality + " -> Q" + victimQuality);
                    }
                    else
                    {
                        ModBehaviour.DevLog("[ModeF] [WARNING] Boss 换装失败 [" + slotTag + "]，已保持原装备");
                    }
                }
            }
            catch { }
        }

        private void TrySwapGun(CharacterMainControl killer, CharacterMainControl victim, Vector3 lootDropPosition)
        {
            try
            {
                if (killer == null || victim == null) return;

                var killerAgent = killer.GetGun();
                Item killerGun = killerAgent != null ? killerAgent.Item : null;
                var victimAgent = victim.GetGun();
                Item victimGun = victimAgent != null ? victimAgent.Item : null;

                if (victimGun == null) return;
                int victimQuality = victimGun.Quality;
                int killerQuality = killerGun != null ? killerGun.Quality : 0;

                if (victimQuality > killerQuality)
                {
                    if (!TrySwapModeFItemsBetweenCharacters(killer, victim, victimGun, killerGun, lootDropPosition))
                    {
                        ModBehaviour.DevLog("[ModeF] [WARNING] Boss 换枪失败，已保持原装备");
                        return;
                    }

                    TransferModeFBossCompatibleAmmo(killer, victim, victimGun, lootDropPosition);
                    // 补满弹匣
                    RefillModeFBossGunAndAmmo(killer, victimGun, lootDropPosition, !HasModeFCompatibleAmmo(killer, victimGun));

                    ModBehaviour.DevLog("[ModeF] Boss 换枪: Q" + killerQuality + " -> Q" + victimQuality);
                }
            }
            catch { }
        }

        private Item GetModeFEquippedItemBySlot(CharacterMainControl character, string slotKey)
        {
            try
            {
                Item item = character != null ? character.CharacterItem : null;
                var slots = item != null ? item.Slots : null;
                if (slots == null) return null;

                // 官方字符串索引先查同一哈希表，未命中才按名称扫描。
                Slot slot = slots.GetSlot(slotKey.GetHashCode()) ?? slots.GetSlot(slotKey);
                return slot != null ? slot.Content : null;
            }
            catch
            {
                // 槽位查询或读取失败时保留原有的第二次按名尝试。
                try
                {
                    Slot slot = character.CharacterItem.Slots.GetSlot(slotKey);
                    return slot != null ? slot.Content : null;
                }
                catch { return null; }
            }
        }

        private bool TryEquipModeFLootedItem(CharacterMainControl owner, Item item)
        {
            if (owner == null || owner.CharacterItem == null || item == null)
            {
                return false;
            }

            try { item.Detach(); } catch { }

            try
            {
                return owner.CharacterItem.TryPlug(item, true, null, 0);
            }
            catch
            {
                return false;
            }
        }

        private void DropOrDestroyModeFLootedItem(CharacterMainControl owner, Item item, Vector3? preferredDropPosition = null)
        {
            if (item == null)
            {
                return;
            }

            try
            {
                Vector3 dropPosition = Vector3.zero;
                bool hasDropPosition = false;

                if (preferredDropPosition.HasValue)
                {
                    dropPosition = preferredDropPosition.Value;
                    hasDropPosition = true;
                }
                else if (owner != null && owner.transform != null)
                {
                    dropPosition = owner.transform.position + Vector3.up * 0.3f;
                    hasDropPosition = true;
                }

                if (hasDropPosition)
                {
                    item.Drop(dropPosition, true, UnityEngine.Random.insideUnitSphere.normalized, 20f);
                }
                else if (item.gameObject != null)
                {
                    item.DestroyTree();
                }
            }
            catch { }
        }

        #endregion
    }
}
