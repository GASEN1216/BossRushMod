// ============================================================================
// ZhurongMingQuest.cs - 小明的任务 590218「龙鳞里的火」：交一枚逆鳞，换祝融喷火器和它的蓝图
// ============================================================================
// owner 2026-11-28 授权的官方任务（AGENTS.md §10 例外清单），登记共享 OfficialQuestProjection，Mod 分槽事实为权威：
//   - 可接：本槽没接过、没交过，人在基地，且至少击败过一次龙皇（成就统计的累计击杀，旧档打过的直接可接）；
//   - 提交：背包里一枚逆鳞（核心生成「身上 x/1」目标，交付时先预留、提交成功才收走）；
//   - 奖励：祝融喷火器一把 + 蓝图一张，背包放不下进仓库；「已交」事实与背包、仓库同批落盘；
//   - 交过之后、蓝图还没登记时，小明货架上补一张蓝图（ZhurongBlueprintShop），登记后撤下；
//   - 工作台配方的解锁事实也记在这里（formulaUnlocked），不写官方存档键（ZhurongFormulaPatches）。
// 小明的话只说见闻和来由，不报数值；没有局内目标，死亡不撤销接取。
// ============================================================================

using System;
using Duckov.Quests;
using Duckov.UI;
using Duckov.Utilities;
using ItemStatsSystem;
using ItemStatsSystem.Items;
using Saves;
using UnityEngine;

namespace BossRush
{
    [BossRushAlwaysOn("蓝图配方的解锁事实存在这里；接任务的入口在数据层按包门控")]
    internal sealed class ZhurongMingQuest : BossRushRuntimeModuleBase, IOfficialQuestClient
    {
        internal const int QuestId = 590218;
        private const string NameKey = "BossRush_Zhurong_MingQuest_Name";
        private const string DescriptionKey = "BossRush_Zhurong_MingQuest_Description";
        private const string LogTag = "[ZhurongMingQuest]";
        private const float FormulaRetryInterval = 2f;

        private static ZhurongMingQuest current;
        private OfficialQuestProjection projection;
        private ZhurongAcquisitionPersistence persistence;
        private ZhurongAcquisitionData data;
        private QuestGiver ming;
        private int openedSlot = -1;
        private bool committing, deliveryActive;
        private float nextMingAttempt, nextFormulaAttempt;

        public override string ModuleName { get { return "ZhurongMingQuest"; } }

        /// <summary>工作台配方是否已在本槽登记（官方 IsFormulaUnlocked 后置读它）。</summary>
        internal static bool FormulaUnlocked
        {
            get { return current != null && current.EnsureData() && current.data.FormulaUnlocked; }
        }

        /// <summary>交过任务、蓝图还没登记：打开小明的商店时摆一张补货蓝图。</summary>
        internal static bool WantsBlueprintRestock
        {
            get { return current != null && current.EnsureData() && current.data.Completed && !current.data.FormulaUnlocked; }
        }

        /// <summary>此刻能不能把「配方已登记」写进本槽：写不进去时登记按钮先拦下，蓝图不被官方收走。</summary>
        internal static bool CanUnlockFormulaNow
        {
            get
            {
                return current != null && current.EnsureData() && current.persistence.Writable
                    && !current.deliveryActive && !current.committing;
            }
        }

        public override void OnAwake(ModBehaviour host)
        {
            current = this;
            persistence = new ZhurongAcquisitionPersistence(OnSlotChanged);
            projection = host != null && host.OfficialQuestRuntime != null ? host.OfficialQuestRuntime.Projection : null;
            InjectLocalizations();
            ZhurongFormula.EnsureInjected();
            if (projection != null) projection.Register(BuildBinding());
            else Debug.LogWarning(LogTag + " 官方任务核心尚未准备，小明的喷火器任务未注册");
        }

        /// <summary>切语言时随 ZhurongWeaponConfig.InjectLocalization 重注入。</summary>
        internal static void InjectLocalizations()
        {
            LocalizationHelper.InjectLocalization(NameKey, L10n.T("龙鳞里的火", "Fire in the Scale"));
            LocalizationHelper.InjectLocalization(DescriptionKey, L10n.T(
                "听说龙皇倒在你手里了？它脖子底下那片逆鳞，离了身子还烫手。我画了好几年的喷火器，一直缺个压得住火的芯子，就差这一片。给我带一枚来，做出来的枪归你，图纸也抄一份给你。",
                "Word is the Dragon Lord went down by your hand? That reverse scale under its throat stays hot even off the body. I've been drawing up a flamethrower for years, and the one thing I never had was a core that could hold the fire. Bring me one. The gun I build is yours, and I'll copy the plans for you too."));
        }

        private OfficialQuestBinding BuildBinding()
        {
            return new OfficialQuestBinding
            {
                QuestId = QuestId, GiverId = (int)QuestGiverID.Ming,
                ObjectName = "BossRush_Zhurong_MingQuest_OfficialQuest",
                NameKey = NameKey, DescriptionKey = DescriptionKey, Client = this,
                CanOffer = CanOffer, CanDeliver = CanDeliver,
                IsAccepted = () => data != null && data.Accepted,
                IsDelivered = () => data != null && data.Completed,
                RewardPaid = () => data != null && data.Completed,
                StateStamp = () => data == null ? 0 : (data.Accepted ? 1 : 0) | (data.Completed ? 2 : 0) | (data.FormulaUnlocked ? 4 : 0),
                Accept = Accept, Deliver = Deliver, BeginDelivery = BeginDelivery, EndDelivery = EndDelivery,
                DeliverBlocked = () => L10n.T("身上带一枚逆鳞再来。", "Come back with a reverse scale on you."),
                Submissions = new[]
                {
                    new OfficialQuestSubmission
                    {
                        TypeIds = new[] { ReverseScaleConfig.TotemTypeId }, Count = 1,
                        Description = () => L10n.T("带一枚逆鳞给小明", "Bring Ming a Reverse Scale")
                    }
                },
                RewardItems = new[]
                {
                    new OfficialQuestItemStack(ZhurongConfig.TypeId, 1),
                    new OfficialQuestItemStack(ZhurongBlueprint.TypeId, 1)
                }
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

        private bool CanOffer()
        {
            return EnsureData() && persistence.Writable && !data.Accepted && !data.Completed
                && AchievementTracker.TotalDragonKingKills > 0 && InBase() && PlayerAlive();
        }

        private bool CanDeliver()
        {
            return EnsureData() && persistence.Writable && data.Accepted && !data.Completed && InBase() && PlayerAlive();
        }

        private bool Accept(out string message)
        {
            message = L10n.T("这事待会儿再说。", "Let's talk about this later.");
            if (!CanOffer() || !Commit(data.With(true, false, data.FormulaUnlocked))) return false;
            message = L10n.T("鳞放背包里带来就成。枪管和罐子我先备着。", "Just bring the scale along in your pack. I'll get the barrel and the canister ready.");
            return true;
        }

        private bool Deliver(out string message)
        {
            message = L10n.T("鳞呢？", "Where's the scale?");
            if (!CanDeliver() || !Commit(data.With(false, true, data.FormulaUnlocked))) return false;
            message = L10n.T("就是这股热乎劲儿。枪拿去，图纸你也收着，想再做一把就用得上。图纸要是弄丢了，来找我，底稿我还留着。",
                "That's the heat I was after. Take the gun, and keep the plans; you'll want them if you ever build another. Lose them and come see me. I kept the original draft.");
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

        private bool Commit(ZhurongAcquisitionData value)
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

        /// <summary>
        /// 按工作台槽里的确切物品预留整张蓝图。同步保存成功才消费原件，失败归还同一件物品。
        /// </summary>
        internal static bool TryRegisterBlueprint(FormulasRegisterView view, Slot submitSlot, Item blueprint)
        {
            ZhurongMingQuest value = current;
            if (!CanUnlockFormulaNow || !InBase() || !PlayerAlive() || !value.persistence.CanRegisterBlueprint
                || value.data.FormulaUnlocked || view == null || blueprint == null || submitSlot == null || submitSlot.Content != blueprint
                || blueprint.TypeID != ZhurongBlueprint.TypeId || !OfficialQuestItems.CanCollectAssets(false)) return false;

            int slot = value.openedSlot;
            Func<bool> collectAssets = OfficialQuestItems.AssetCollector(false);
            ZhurongAcquisitionData registered = value.data.With(value.data.Accepted, value.data.Completed, true);
            bool saved = false;
            value.committing = true;
            try
            {
                // 官方先移除槽内容，后通知 UI。通知抛错时仍以物品实际归属判断。
                try { submitSlot.Unplug(); }
                catch (Exception e) { ModBehaviour.DevLog(LogTag + " 蓝图脱槽通知失败：" + e.Message); }
                if (submitSlot.Content == blueprint || SkyIslandInventoryTransaction.HasOwner(blueprint)
                    || blueprint == null || blueprint.IsBeingDestroyed || slot != SavesSystem.CurrentSlot
                    || current != value || value.persistence == null || !InBase() || !PlayerAlive()) return false;

                saved = value.persistence.TryCommitBlueprint(registered, collectAssets);
                if (!saved) return false;
                value.data = registered;
                SkyIslandInventoryTransaction.DestroyUnowned(blueprint);
            }
            finally
            {
                if (!saved) RestoreBlueprint(view, submitSlot, blueprint, slot);
                value.committing = false;
            }

            ZhurongBlueprintShop.ResetStaticCaches();
            try { if (value.projection != null) value.projection.NotifyProgressChanged(value); }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 蓝图登记后标记刷新失败：" + e.Message); }
            return true;
        }

        private static void RestoreBlueprint(FormulasRegisterView view, Slot submitSlot, Item blueprint, int slot)
        {
            if (slot != SavesSystem.CurrentSlot || blueprint == null || blueprint.IsBeingDestroyed
                || submitSlot.Content == blueprint || SkyIslandInventoryTransaction.HasOwner(blueprint)) return;
            try
            {
                if (View.ActiveView == view && submitSlot.Content == null)
                {
                    Item displaced;
                    submitSlot.Plug(blueprint, out displaced);
                }
            }
            catch (Exception e) { ModBehaviour.DevLog(LogTag + " 蓝图回槽通知失败：" + e.Message); }
            if (submitSlot.Content == blueprint || SkyIslandInventoryTransaction.HasOwner(blueprint) || slot != SavesSystem.CurrentSlot) return;
            try { ItemUtilities.SendToPlayer(blueprint, false, true); }
            catch (Exception e) { Debug.LogWarning(LogTag + " 归还原蓝图失败：" + e.Message); }
        }

        /// <summary>绕开登记按钮的 UnlockFormula 调用方（别的 Mod、官方以后的新入口）：写进本槽事实，小明的补货随之撤下。</summary>
        internal static bool TryUnlockFormula()
        {
            ZhurongMingQuest value = current;
            if (!CanUnlockFormulaNow) return false;
            if (value.data.FormulaUnlocked) return true;
            if (!value.Commit(value.data.With(value.data.Accepted, value.data.Completed, true))) return false;
            ZhurongBlueprintShop.ResetStaticCaches();
            return true;
        }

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
            ming = null;
            nextMingAttempt = 0f;
            ZhurongBlueprintShop.ResetStaticCaches();
        }

        public override void OnSceneLoaded(SceneRuntimeContext context)
        {
            ming = null;
            nextMingAttempt = 0f;
            ZhurongBlueprintShop.ResetStaticCaches();
        }

        public override void OnUpdate(float deltaTime, float unscaledDeltaTime)
        {
            float now = Time.unscaledTime;
            if (!ZhurongFormula.IsInjected && now >= nextFormulaAttempt)
            {
                nextFormulaAttempt = now + FormulaRetryInterval;
                ZhurongFormula.EnsureInjected();
            }
            if (persistence != null && !deliveryActive) persistence.Tick();
            if (!InBase() || !EnsureData()) return;
            if (ming == null && now >= nextMingAttempt)
            {
                nextMingAttempt = now + 1f;
                if (OfficialQuestGiverLocator.TryFind(QuestGiverID.Ming, out ming) && projection != null) projection.PrepareGiver(ming);
            }
        }

        string IOfficialQuestClient.LogTag { get { return LogTag; } }
        bool IOfficialQuestClient.Ready { get { return EnsureData(); } }
        int IOfficialQuestClient.Slot { get { return openedSlot; } }
        void IOfficialQuestClient.BeginTick() { }
        void IOfficialQuestClient.EndTick(bool dirty) { if (dirty) OfficialQuestGiverLocator.RefreshMarker(ming); }
        void IOfficialQuestClient.RefreshMarkers() { OfficialQuestGiverLocator.RefreshMarker(ming); }

        public override void OnDestroy()
        {
            if (projection != null) projection.UnregisterClient(this);
            ZhurongBlueprintShop.ResetStaticCaches();
            ZhurongFormula.Remove();
            if (persistence != null) persistence.Dispose();
            persistence = null;
            projection = null;
            data = null;
            ming = null;
            if (current == this) current = null;
        }
    }
}
