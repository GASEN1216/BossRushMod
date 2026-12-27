// ============================================================================
// DeagleSpinQuest.cs - 老吴的任务 590370「掌心转一圈」：沙漠之鹰爆头打倒农场镇的神秘商人，换「沙鹰刺客模组」转枪模组
// ============================================================================
// owner 2026-12-22 授权的官方任务（AGENTS.md §10 例外清单），登记共享 OfficialQuestProjection，Mod 分槽事实为权威：
//   - 可接：本槽没接过、没交过，人在基地，去过农场镇（官方到访记录，旧档去过的直接可接）；
//   - 目标：在农场镇，主角用沙漠之鹰一枪爆头打倒神秘商人。口径同官方 QuestTask_KillCount：只看最后一枪，
//     打中当场记进存档，这一趟死了也算数；
//   - 奖励：转枪模组一个；交过之后工作台多一条配方（三种武器零件各 3 个），丢了能自己再做；
//   - 解锁事实就是「已交」，不写官方存档键，没有蓝图物品（CraftingRecipeRegistry 按 IsUnlocked 回答官方）。
// 老吴的话只说来由和见闻，不报数值。
// ============================================================================

using System;
using Duckov.Economy;
using Duckov.Quests;
using Duckov.Scenes;
using ItemStatsSystem;
using Saves;
using UnityEngine;

namespace BossRush
{
    [BossRushAlwaysOn("模组配方的解锁事实存在这里；接任务的入口在数据层按包门控")]
    internal sealed class DeagleSpinQuest : BossRushRuntimeModuleBase, IOfficialQuestClient
    {
        internal const int QuestId = 590370;
        /// <summary>官方神秘商人的名字键。</summary>
        internal const string MerchantNameKey = "MerchantName_Myst";
        internal const string FarmMainScene = "Level_Farm_Main";
        internal const string FarmScene = "Level_Farm_01";
        private const string NameKey = "BossRush_DeagleSpin_Quest_Name";
        private const string DescriptionKey = "BossRush_DeagleSpin_Quest_Description";
        private const string LogTag = "[DeagleSpinQuest]";
        private const float RetryInterval = 2f;

        private static DeagleSpinQuest current;
        private OfficialQuestProjection projection;
        private DeagleSpinPersistence persistence;
        private DeagleSpinQuestData data;
        private QuestGiver xavier;
        private int openedSlot = -1;
        private bool committing, deliveryActive, deathSubscribed;
        private float nextGiverAttempt, nextSetupAttempt;

        public override string ModuleName { get { return "DeagleSpinQuest"; } }

        /// <summary>工作台配方是否已在本槽解锁（官方 IsFormulaUnlocked 后置读它）。</summary>
        internal static bool FormulaUnlocked
        {
            get { return current != null && current.EnsureData() && current.data.Completed; }
        }

        public override void OnAwake(ModBehaviour host)
        {
            current = this;
            // 读档会按槽名把配件插回枪上，槽必须先补好
            DeagleSpinItem.EnsureDeagleSlot();
            persistence = new DeagleSpinPersistence(OnSlotChanged);
            projection = host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null;
            InjectLocalizations();
            DeagleSpinFormula.EnsureInjected();
            SubscribeDeath();
            if (projection != null) projection.Register(BuildBinding());
            else Debug.LogWarning(LogTag + " 官方任务核心尚未准备，老吴的沙漠之鹰任务未注册");
        }

        /// <summary>切语言时随 DeagleSpinConfig.InjectLocalization 重注入。</summary>
        internal static void InjectLocalizations()
        {
            LocalizationHelper.InjectLocalization(NameKey, L10n.T("掌心转一圈", "Once Round the Palm"));
            LocalizationHelper.InjectLocalization(DescriptionKey, L10n.T(
                "农场镇你去过了吧？碰没碰见一个神神秘秘做买卖的？他摊上的货，有一半是从我库房里顺走的。里头有套改件我最心疼，是老友卢敖托我照看的手艺，叫「沙鹰刺客模组」——装在沙漠之鹰上，打一枪，枪在手心里转一圈，下一发就上了膛。你拿把沙漠之鹰去找他，最后那枪打在脑门上，替我把这笔账结了，也算没辱没卢敖的名头。我手里还留着最后一套，归你。",
                "You've been out to Farm Town, right? Ever run into a cagey fellow with something to sell? Half of what he's got walked out of my storeroom. The piece I miss most is a kit my old friend Lu Ao entrusted to me—he called it the Desert Eagle Assassin Module. Fit it to a Desert Eagle: fire, spin it once round your palm, and the next round is in. Take a Desert Eagle and settle my account with him, finishing with a clean shot to the forehead. Do Lu Ao's work justice, and the last kit I've got is yours."));
        }

        private OfficialQuestBinding BuildBinding()
        {
            return new OfficialQuestBinding
            {
                QuestId = QuestId, GiverId = (int)QuestGiverID.Xavier,
                ObjectName = "BossRush_DeagleSpin_OfficialQuest",
                NameKey = NameKey, DescriptionKey = DescriptionKey, Client = this,
                RequiredItemId = 0, RequiredItemCount = 0,
                CanOffer = CanOffer, CanDeliver = CanDeliver,
                IsAccepted = () => data != null && data.Accepted,
                IsDelivered = () => data != null && data.Completed,
                RewardPaid = () => data != null && data.Completed,
                StateStamp = () => data == null ? 0 : (data.Accepted ? 1 : 0) | (data.Killed ? 2 : 0) | (data.Completed ? 4 : 0),
                Accept = Accept, Deliver = Deliver, BeginDelivery = BeginDelivery, EndDelivery = EndDelivery,
                DeliverBlocked = () => L10n.T("他还在农场镇摆摊呢。", "He's still doing business in Farm Town."),
                Tasks = new[]
                {
                    new OfficialQuestTaskBinding
                    {
                        TaskId = 1,
                        Done = () => data != null && (data.Killed || data.Completed),
                        Description = () => L10n.T("在农场镇击杀神秘商人，最后一枪用沙漠之鹰爆头", "Kill the Mysterious Merchant in Farm Town, finishing with a Desert Eagle headshot")
                    }
                },
                RewardItems = new[] { new OfficialQuestItemStack(DeagleSpinConfig.TypeId, 1) }
            };
        }

        private static bool InBase()
        {
            LevelManager level = LevelManager.Instance;
            return level != null && level.IsBaseLevel && !SceneLoader.IsSceneLoading && LevelManager.AfterInit;
        }

        private static bool PlayerAlive()
        {
            CharacterMainControl player = CharacterMainControl.Main;
            return player != null && player.Health != null && !player.Health.IsDead;
        }

        private static bool FarmVisited()
        {
            return MultiSceneCore.GetVisited(FarmScene) || MultiSceneCore.GetVisited(FarmMainScene);
        }

        private bool CanOffer()
        {
            return EnsureData() && persistence.Writable && !data.Accepted && !data.Completed
                && InBase() && PlayerAlive() && FarmVisited();
        }

        private bool CanDeliver()
        {
            return EnsureData() && persistence.Writable && data.Accepted && data.Killed && !data.Completed
                && InBase() && PlayerAlive() && DeagleSpinItem.EnsureRuntimeRegistration();
        }

        private bool Accept(out string message)
        {
            message = L10n.T("这事待会儿再说。", "Let's talk about this later.");
            if (!CanOffer() || !Commit(DeagleSpinQuestData.Of(true, false, false))) return false;
            message = L10n.T("最后那枪，要沙漠之鹰，要打脑门。别的打法，我心里那口气顺不了。", "The last shot has to be a Desert Eagle, right in the forehead. Anything else and I won't sleep any better.");
            return true;
        }

        private bool Deliver(out string message)
        {
            message = L10n.T("我先把手头这把擦完。", "Let me finish cleaning this one first.");
            if (!CanDeliver() || !Commit(DeagleSpinQuestData.Of(false, false, true))) return false;
            message = L10n.T("听说最后那枪正中脑门？痛快。这套沙鹰刺客模组你拿去装上，多转两回手就熟了。哪天丢了，备齐零件上工作台，做法我给你留那儿了。",
                "Last one right in the forehead, I hear? Good. The Desert Eagle Assassin Module is yours. Fit it and spin the gun a few times till your hand learns it. If you ever lose it, gather the parts and use the workbench. I left the plans there for you.");
            return true;
        }

        private bool BeginDelivery(Func<bool> collectAssets, out string message)
        {
            message = L10n.T("这会儿腾不出手，过一会儿再来。", "My hands are full right now. Come back in a bit.");
            if (deliveryActive || !CanDeliver() || !persistence.BeginDelivery(collectAssets)) return false;
            deliveryActive = true;
            message = null;
            return true;
        }

        private void EndDelivery(bool committed)
        {
            deliveryActive = false;
            if (persistence != null) persistence.EndDelivery(committed);
        }

        private bool Commit(DeagleSpinQuestData value)
        {
            if (persistence == null || committing) return false;
            bool stored;
            committing = true;
            try { stored = persistence.Store(value); }
            finally { committing = false; }
            if (!stored) return false;
            data = value;
            if (projection != null) projection.NotifyProgressChanged(this);
            return true;
        }

        // ---------------- 目标：一枪爆头 ----------------

        private void SubscribeDeath()
        {
            if (deathSubscribed) return;
            Health.OnDead += OnAnyDead;
            deathSubscribed = true;
        }

        private void UnsubscribeDeath()
        {
            if (!deathSubscribed) return;
            Health.OnDead -= OnAnyDead;
            deathSubscribed = false;
        }

        private void OnAnyDead(Health health, DamageInfo info)
        {
            // 没接、已经打成、已经交过：每次死亡只有这一句
            if (data == null || !data.Accepted || data.Killed) return;
            try
            {
                if (health == null || info.fromCharacter == null || !info.fromCharacter.IsMainCharacter) return;
                CharacterMainControl victim = health.TryGetCharacter();
                string victimKey = victim != null && victim.characterPreset != null ? victim.characterPreset.nameKey : null;
                string scene = CurrentScene();
                bool headshot = info.crit > 0;
                if (!CountsAsKill(victimKey, info.fromWeaponItemID, headshot, scene))
                {
                    if (victimKey == MerchantNameKey && (scene == FarmScene || scene == FarmMainScene))
                    {
                        string miss = info.fromWeaponItemID != DeagleSpinConfig.OfficialDeagleTypeId
                            ? L10n.T("老吴要的是沙漠之鹰——这把不算。", "Xavier asked for a Desert Eagle—that one doesn't count.")
                            : L10n.T("差一点，老吴要的是爆头一击。", "Close—Xavier wanted a clean headshot.");
                        Duckov.UI.NotificationText.Push(miss);
                    }
                    return;
                }
                if (!EnsureData() || !data.Accepted || data.Killed) return;
                if (!Commit(DeagleSpinQuestData.Of(true, true, false)))
                    Debug.LogWarning(LogTag + " 打倒神秘商人没写进本槽存档");
                else
                    Duckov.UI.NotificationText.Push(L10n.T("漂亮的一枪！回基地找老吴交差吧。", "Clean shot! Head back to base and report to Xavier."));
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog(LogTag + " 击杀判定失败：" + e.Message);
            }
        }

        /// <summary>这一枪算不算：对的人、对的枪、打的头、在农场镇。</summary>
        internal static bool CountsAsKill(string victimKey, int weaponTypeId, bool headshot, string scene)
        {
            return victimKey == MerchantNameKey && weaponTypeId == DeagleSpinConfig.OfficialDeagleTypeId && headshot
                && (scene == FarmScene || scene == FarmMainScene);
        }

        private static string CurrentScene()
        {
            string sub = MultiSceneCore.ActiveSubSceneID;
            if (!string.IsNullOrEmpty(sub)) return sub;
            return MultiSceneCore.MainScene.HasValue ? MultiSceneCore.MainSceneID : null;
        }

        // ---------------- 生命周期 ----------------

        private bool EnsureData()
        {
            if (persistence == null || !LevelManager.AfterInit) return false;
            int slot;
            try { slot = SavesSystem.CurrentSlot; }
            catch (Exception) { return false; }
            if (slot < 0) return false;
            if (data == null || openedSlot != slot)
            {
                data = persistence.Load();
                openedSlot = slot;
            }
            return data != null && !persistence.HasWriteBarrier;
        }

        private void OnSlotChanged()
        {
            data = null;
            openedSlot = -1;
            deliveryActive = false;
            xavier = null;
            nextGiverAttempt = 0f;
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            xavier = null;
            nextGiverAttempt = 0f;
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            float now = Time.unscaledTime;
            if (now >= nextSetupAttempt)
            {
                nextSetupAttempt = now + RetryInterval;
                if (!DeagleSpinItem.SlotReady) DeagleSpinItem.EnsureDeagleSlot();
                if (!DeagleSpinFormula.IsInjected) DeagleSpinFormula.EnsureInjected();
                // 出击中也要先把本槽事实读进来，击杀判定才有得比
                EnsureData();
            }
            if (persistence != null && !deliveryActive) persistence.Tick();
            if (xavier != null || now < nextGiverAttempt || !InBase() || !EnsureData()) return;
            nextGiverAttempt = now + 1f;
            if (OfficialQuestGiverLocator.TryFind(QuestGiverID.Xavier, out xavier) && projection != null) projection.PrepareGiver(xavier);
        }

        string IOfficialQuestClient.LogTag { get { return LogTag; } }
        bool IOfficialQuestClient.Ready { get { return EnsureData(); } }
        int IOfficialQuestClient.Slot { get { return openedSlot; } }
        void IOfficialQuestClient.BeginTick() { }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) OfficialQuestGiverLocator.RefreshMarker(xavier); }
        void IOfficialQuestClient.RefreshMarkers() { OfficialQuestGiverLocator.RefreshMarker(xavier); }

        public override void OnDestroy()
        {
            UnsubscribeDeath();
            if (projection != null) projection.UnregisterClient(this);
            DeagleSpinFormula.Remove();
            DeagleSpinItem.ResetStaticCaches();
            if (persistence != null) persistence.Dispose();
            persistence = null;
            projection = null;
            data = null;
            xavier = null;
            if (current == this) current = null;
        }
    }

    /// <summary>工作台配方：三种武器零件各 3 个，不要钱；交过老吴的任务才解锁。追加、去重、撤回由配方注册表做。</summary>
    internal static class DeagleSpinFormula
    {
        internal const string FormulaId = "BossRush_DeagleSpin";
        /// <summary>官方武器零件 / 中级武器零件 / 高级武器零件。</summary>
        internal const int PartsTypeId = 367;
        internal const int MidPartsTypeId = 662;
        internal const int AdvancedPartsTypeId = 663;
        internal const int PartsCount = 3;

        internal static bool IsInjected { get { return CraftingRecipeRegistry.IsInjected(FormulaId); } }

        internal static CraftingRecipe Entry()
        {
            return new CraftingRecipe
            {
                Id = FormulaId,
                LogPrefix = DeagleSpinConfig.LogPrefix,
                Build = Build,
                IsUnlocked = () => DeagleSpinQuest.FormulaUnlocked,
                TryUnlock = null,
                UnlockFailedWarning = "转枪模组的配方只随老吴的任务解锁",
                ListMissingWarning = "官方配方表字段 list 不在了，转枪模组配方未登记",
                IsAvailable = DeagleSpinItem.EnsureRuntimeRegistration,
                BlueprintTypeId = 0,
                TryRegisterBlueprint = null,
                ResultTypeId = DeagleSpinConfig.TypeId,
            };
        }

        internal static CraftingFormula Build()
        {
            CraftingFormula formula = new CraftingFormula();
            formula.id = FormulaId;
            formula.result = new CraftingFormula.ItemEntry { id = DeagleSpinConfig.TypeId, amount = 1 };
            formula.tags = new[] { ZhurongFormula.WorkbenchTag };
            formula.cost = new Cost
            {
                money = 0L,
                items = new[]
                {
                    new Cost.ItemEntry { id = PartsTypeId, amount = PartsCount },
                    new Cost.ItemEntry { id = MidPartsTypeId, amount = PartsCount },
                    new Cost.ItemEntry { id = AdvancedPartsTypeId, amount = PartsCount },
                }
            };
            formula.unlockByDefault = false;
            formula.lockInDemo = false;
            formula.requirePerk = string.Empty;
            formula.hideInIndex = false;
            return formula;
        }

        internal static void EnsureInjected() { CraftingRecipeRegistry.EnsureInjected(FormulaId); }
        internal static void Remove() { CraftingRecipeRegistry.Remove(FormulaId); }
    }
}
