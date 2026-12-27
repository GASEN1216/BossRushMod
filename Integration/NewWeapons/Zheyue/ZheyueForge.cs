// ============================================================================
// ZheyueForge.cs - 找叮当把一截龙脊打成折月
// ============================================================================
// 叮当身上平时没有这一项。玩家身上（或仓库、宠物背包里）有龙脊、又走到他跟前，选单里才多出「打一把剑」。
// 先把剑造出来、再收材料和钱、最后交剑：前一步没成，后一步不动，玩家不会丢东西。
// ============================================================================

using System;
using System.Collections.Generic;
using BossRush.Constants;
using BossRush.Utils;
using Cysharp.Threading.Tasks;
using Duckov.Economy;
using Duckov.UI.DialogueBubbles;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    /// <summary>材料与手工费，和「差什么」的判断。纯规则，夹具直接核。</summary>
    internal static class ZheyueForgeRules
    {
        internal const int Spines = 1, Crystals = 20;
        internal const int Fee = 30000;

        internal enum Need { Nothing, Spine, Crystal, Money }

        internal static Need Missing(int spines, int crystals, bool affordable)
        {
            if (spines < Spines) return Need.Spine;
            if (crystals < Crystals) return Need.Crystal;
            return affordable ? Need.Nothing : Need.Money;
        }
    }

    /// <summary>挂在叮当身上：玩家带着龙脊走近时把选项挂上，没有了就摘掉。</summary>
    internal sealed class ZheyueForge : MonoBehaviour
    {
        private const string OptionName = "ZheyueForgeOption", Tag = "[ZheyueForge]";
        private const float Near = 9f, Every = 0.5f;

        private GoblinInteractable goblin;
        private ZheyueForgeInteractable option;
        private float next;
        private bool talking, inspectedSpine;

        /// <summary>叮当整理选单时报到（幂等）。</summary>
        internal static void RegisterHost(GoblinInteractable host)
        {
            if (host == null || host.GetComponent<ZheyueForge>() != null || !BossRushPacks.IsItemOn(ZheyueConfig.TypeId)) return;
            host.gameObject.AddComponent<ZheyueForge>().goblin = host;
        }

        internal bool CanForge { get { return !talking && !BossRushConfirmDialog.IsOpen && ItemUtilities.GetItemCount(ZheyueConfig.SpineTypeId) > 0; } }

        private void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + Every;
            try { Sync(); }
            catch (Exception e) { ModBehaviour.DevLog(Tag + " 选项同步失败: " + e.Message); }
        }

        private void Sync()
        {
            if (goblin == null) { Destroy(this); return; }
            CharacterMainControl player = CharacterMainControl.Main;
            // 对白只禁用交互；同一主体的官方 HUD 不会在组员重新加入时刷新。
            bool wanted = player != null && (player.transform.position - transform.position).sqrMagnitude < Near * Near
                && ItemUtilities.GetItemCount(ZheyueConfig.SpineTypeId) > 0;
            if (wanted == (option != null)) return;
            List<InteractableBase> group = NPCInteractionGroupHelper.GetOrCreateGroupList(goblin, Tag);
            if (wanted)
            {
                option = NPCInteractionGroupHelper.AddSubInteractable<ZheyueForgeInteractable>(goblin.transform, OptionName, group, x => x.Owner = this);
                return;
            }
            if (group != null) group.Remove(option);
            option.Owner = null;
            Destroy(option.gameObject);
            option = null;
        }

        internal void Ask()
        {
            if (!CanForge) return;
            int crystals = ItemUtilities.GetItemCount(BestiaryItemIds.StormCrystal);
            switch (ZheyueForgeRules.Missing(ItemUtilities.GetItemCount(ZheyueConfig.SpineTypeId), crystals, Price(false).Enough))
            {
                case ZheyueForgeRules.Need.Spine: return;
                case ZheyueForgeRules.Need.Crystal:
                    Say(L10n.T("脊骨里的雷还醒着，光靠锤子压不住！要 " + ZheyueForgeRules.Crystals + " 颗岚晶，你现在有 " + crystals + " 颗。叮当等你！",
                        "The thunder in this bone is still awake, and a hammer alone won't hold it! Dingdang needs " + ZheyueForgeRules.Crystals
                        + " storm crystals. You have " + crystals + ". Dingdang will wait!"));
                    return;
                case ZheyueForgeRules.Need.Money:
                    Say(L10n.T("炭和淬火的水都要钱……叮当先记着，你凑够了再来。", "Coal and quench water cost money... Dingdang will remember. Come back when you have enough."));
                    return;
            }
            if (!inspectedSpine) { InspectAndAsk(); return; }
            ShowConfirm();
        }

        private void ShowConfirm()
        {
            if (this == null || !CanForge) return;
            BossRushConfirmDialog.Show(new BossRushConfirmDialog.Options
            {
                Title = L10n.T("让叮当打这把剑？", "Have Dingdang forge the sword?"),
                Target = L10n.T(ZheyueConfig.SpineNameCN + " → " + ZheyueConfig.NameCN, ZheyueConfig.SpineNameEN + " → " + ZheyueConfig.NameEN),
                Body = L10n.T("用掉一截龙脊、岚晶 ×" + ZheyueForgeRules.Crystals + "，手工费 " + ZheyueForgeRules.Fee.ToString("N0") + "。",
                    "Uses one Length of Dragon Spine and " + ZheyueForgeRules.Crystals + " storm crystals, plus a fee of " + ZheyueForgeRules.Fee.ToString("N0") + "."),
                ConfirmLabel = L10n.T("开炉", "Light the forge"),
                Danger = false,
                Anchor = gameObject,
                OnConfirm = Forge
            });
        }

        // 初次递上龙脊时的三屏审视反应，纯内存状态，不写存档。
        private static readonly string[][] InspectStory =
        {
            new[] { "嘶……这东西你打哪儿弄来的？三根金刺还在发抖，叮当手心都被麻了一下。", "Hiss... where did you haul this from? All three golden spines are still shivering—it just stung Dingdang's palm." },
            new[] { "拿锤背轻敲一声……听见没，里头藏着高天的风！不是死骨头，是活的雷骨。", "Hear that when Dingdang taps it with the flat of the hammer? High wind trapped inside! Not dead bone—living thunder bone." },
            new[] { "寻常铁砧压不住它，得拿岚晶把雷性拢住。你要是舍得料，叮当替你把这道风折进剑刃里！", "No ordinary anvil holds this. It'll take storm crystals to tame the thunder. Spare the stock, and Dingdang will fold that wind right into a blade!" },
        };

        private async void InspectAndAsk()
        {
            talking = true;
            GoblinNPCController controller = GetComponent<GoblinNPCController>();
            bool cancelled = false;
            try
            {
                if (Dialogues.DialogueUI.instance != null && !Dialogues.DialogueUI.Active && !DialogueManager.IsDialogueActive)
                {
                    if (controller != null) controller.StartDialogue();
                    var actor = DialogueActorFactory.CreateBilingual(gameObject, "goblin_dingdang", "叮当", "Dingdang", new Vector3(0f, 2f, 0f));
                    await DialogueManager.ShowDialogueSequenceBilingual(actor, InspectStory, "BossRush_ZheyueForge_Inspect", this.GetCancellationTokenOnDestroy());
                }
            }
            catch (OperationCanceledException) { cancelled = true; }
            catch (Exception e) { ModBehaviour.DevLog(Tag + " 审视对话失败: " + e.Message); }
            finally
            {
                if (this != null)
                {
                    talking = false;
                    if (!cancelled) inspectedSpine = true;
                    if (controller != null) controller.EndDialogueWithStay(6f);
                }
            }
            if (!cancelled && this != null) ShowConfirm();
        }

        private static Cost Price(bool withItems)
        {
            Cost cost = new Cost(ZheyueForgeRules.Fee);
            if (withItems)
            {
                cost.items = new[]
                {
                    new Cost.ItemEntry { id = ZheyueConfig.SpineTypeId, amount = ZheyueForgeRules.Spines },
                    new Cost.ItemEntry { id = BestiaryItemIds.StormCrystal, amount = ZheyueForgeRules.Crystals }
                };
            }
            return cost;
        }

        private void Forge()
        {
            if (this == null || talking) return;
            Item sword = null;
            bool paid = false;
            try
            {
                if (BossRushDynamicItemRegistry.EnsureRegistered(ZheyueConfig.TypeId) && ItemAssetsCollection.GetPrefab(ZheyueConfig.TypeId) != null)
                    sword = ItemAssetsCollection.InstantiateSync(ZheyueConfig.TypeId);
                if (sword != null && sword.TypeID == ZheyueConfig.TypeId) paid = EconomyManager.Pay(Price(true), true, true);
            }
            catch (Exception e) { Debug.LogWarning(ZheyueConfig.LogPrefix + "打造失败: " + e); }

            if (!paid)
            {
                if (sword != null) sword.DestroyTree();
                Say(L10n.T("炉子没点着，东西都还在你那儿。再来一次！", "The forge wouldn't light. Everything is still with you. Try again!"));
                return;
            }
            ItemUtilities.SendToPlayer(sword);
            NewWeaponFx.PlaySound("zheyue_sheath.wav");
            BossRushFxKit.PlayBurst(transform.position + Vector3.up * 0.9f, BossRushFxKit.Sparks(ZheyueConfig.Gold, 26));
            Tell();
        }

        // 一句一屏；叮当自称「叮当」。
        private static readonly string[][] Story =
        {
            new[] { "锤第一下的时候，它往起雾的方向飞了一尺。叮当拿脚踩着才打完的！", "On the first strike it flew a foot toward the fog. Dingdang had to stand on it to finish!" },
            new[] { "剑背那条金线就是它的脊梁，叮当没敢磨。你往哪儿走过，它都记着呢。", "The gold line down its back is its spine. Dingdang didn't dare grind it. It remembers everywhere you go." },
            new[] { "叮当管它叫折月。收剑的时候抓稳了，它要带你原路飞回去！", "Dingdang calls it Moonfold. Hold tight when you sheathe it, it means to fly you back the way you came!" },
        };

        private async void Tell()
        {
            talking = true;
            GoblinNPCController controller = GetComponent<GoblinNPCController>();
            try
            {
                if (controller != null) controller.StartDialogue();
                var actor = DialogueActorFactory.CreateBilingual(gameObject, "goblin_dingdang", "叮当", "Dingdang", new Vector3(0f, 2f, 0f));
                await DialogueManager.ShowDialogueSequenceBilingual(actor, Story, "BossRush_ZheyueForge_Story", this.GetCancellationTokenOnDestroy());
            }
            catch (OperationCanceledException) { /* 切图了，话没说完 */ }
            catch (Exception e) { ModBehaviour.DevLog(Tag + " 对话失败: " + e.Message); }
            finally
            {
                if (this != null)
                {
                    talking = false;
                    if (controller != null) controller.EndDialogueWithStay(6f);
                }
            }
        }

        private void Say(string line)
        {
            DialogueBubblesManager.Show(line, transform, GoblinNPCConstants.NAME_TAG_HEIGHT, false, false, -1f, 4.5f);
        }
    }

    /// <summary>叮当选单里的「打一把剑」。</summary>
    internal sealed class ZheyueForgeInteractable : BossRushBuildingInteractableBase
    {
        internal ZheyueForge Owner;
        private string label;

        protected override void Awake() { base.Awake(); Quiet(); }
        protected override void Start() { base.Start(); Quiet(); }

        private void Quiet()
        {
            MarkerActive = false;
            if (interactCollider != null) interactCollider.enabled = false;
        }

        protected override string InteractNameKey { get { Relabel(); return "BossRush_ZheyueForge"; } }
        protected override string LogPrefix { get { return "[ZheyueForge] "; } }
        protected override string InteractionGroupLabel { get { return "[ZheyueForge]"; } }
        protected override float InteractMarkerHeight { get { return 1.4f; } }
        protected override bool IsBuildingInteractable() { Relabel(); return Owner != null && Owner.CanForge; }
        protected override void OnInteractCompleted() { if (Owner != null) Owner.Ask(); }

        private void Relabel()
        {
            string now = L10n.T("给叮当看这截龙脊", "Show Dingdang the Dragon Spine");
            if (now == label) return;
            label = now;
            LocalizationHelper.InjectLocalization("BossRush_ZheyueForge", now);
        }
    }
}
