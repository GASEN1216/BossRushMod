using System;
using System.Collections.Generic;
using Duckov.MiniMaps;
using Duckov.UI;
using Duckov.Utilities;
using HarmonyLib;
using ItemStatsSystem;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BossRush
{
    /// <summary>三个单次用品。官方完成动作时检查耐久，只在实际生效后把耐久置零。</summary>
    public sealed class MyriadToolUsage : UsageBehavior
    {
        internal static void Attach(Item item)
        {
            int id = item.TypeID;
            if (id < BossRushItemIds.MyriadHotMeal || id > BossRushItemIds.MyriadRouteChalk) return;
            var usage = item.GetComponent<UsageUtilities>() ?? item.gameObject.AddComponent<UsageUtilities>();
            var action = item.GetComponent<MyriadToolUsage>() ?? item.gameObject.AddComponent<MyriadToolUsage>();
            if (usage.behaviors == null) usage.behaviors = new List<UsageBehavior>();
            usage.behaviors.Clear();
            usage.behaviors.Add(action);
            usage.useDurability = false;
            usage.durabilityUsage = 0;
            ModeFItemConfigHelper.BindUsageUtilitiesToItem(item, usage,
                id == BossRushItemIds.MyriadHotMeal ? 1.5f : id == BossRushItemIds.MyriadRestoringTea ? 1f : .5f);
        }

        public override DisplaySettingsData DisplaySettings
        {
            get
            {
                var item = GetComponent<Item>();
                string label = item && item.TypeID == BossRushItemIds.MyriadHotMeal ? L10n.T("趁热吃", "Eat while hot") :
                    item && item.TypeID == BossRushItemIds.MyriadRestoringTea ? L10n.T("喝茶", "Drink tea") :
                    L10n.T("画记号", "Mark the floor");
                return new DisplaySettingsData { display = true, description = label };
            }
        }

        public override bool CanBeUsed(Item item, object user)
        {
            return item && !item.IsBeingDestroyed && item.Durability > 0 && !SceneLoader.IsSceneLoading &&
                MyriadItemRuntime.CanUse(item.TypeID, user as CharacterMainControl);
        }

        protected override void OnUse(Item item, object user)
        {
            if (CanBeUsed(item, user) && MyriadItemRuntime.UseTool(item.TypeID, (CharacterMainControl)user))
                item.Durability = 0;
        }
    }

    internal static partial class MyriadItemRuntime
    {
        private static readonly AccessTools.FieldRef<CharacterMainControl,float> Stamina =
            AccessTools.FieldRefAccess<CharacterMainControl,float>("currentStamina");
        private static readonly List<Transform> chalk = new List<Transform>();
        internal static IReadOnlyList<Transform> ChalkMarks { get { return chalk; } }
        private static float teaEnd;
        private static CharacterMainControl teaOwner;

        private static void ClearTools()
        {
            teaOwner = null;
            teaEnd = 0f;
            foreach (var mark in chalk)
                if (mark) { mark.gameObject.SetActive(false); UnityEngine.Object.Destroy(mark.gameObject); }
            chalk.Clear();
        }

        internal static bool CanUse(int id, CharacterMainControl who)
        {
            if (!subscribed || !who || who != CharacterMainControl.Main || !who.Health || who.Health.IsDead ||
                !LevelManager.Instance || LevelManager.Instance.IsBaseLevel) return false;
            switch (id)
            {
                case BossRushItemIds.MyriadHotMeal:
                    return who.Health.CurrentHealth < who.Health.MaxHealth || who.CurrentStamina < who.MaxStamina;
                case BossRushItemIds.MyriadRestoringTea: return true;
                case BossRushItemIds.MyriadRouteChalk:
                    RaycastHit ground;
                    return Ground(who, out ground);
                default: return false;
            }
        }

        private static bool Ground(CharacterMainControl who, out RaycastHit hit)
        {
            return Physics.Raycast(who.transform.position + Vector3.up * .6f, Vector3.down, out hit, 2.5f,
                GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore);
        }

        internal static bool UseTool(int id, CharacterMainControl who)
        {
            if (!CanUse(id, who)) return false;
            if (id == BossRushItemIds.MyriadHotMeal)
            {
                Stamina(who) = Mathf.Min(who.MaxStamina, who.CurrentStamina + 40f);
                who.Health.AddHealth(35f);
                return true;
            }
            if (id == BossRushItemIds.MyriadRestoringTea)
            {
                teaOwner = who;
                teaEnd = Time.time + 90f;
                return true;
            }
            return PlaceChalk(who);
        }

        internal static void AdjustStamina(CharacterMainControl who, ref float value)
        {
            if (ReferenceEquals(who, teaOwner) && value > 0f && teaEnd > Time.time && who == CharacterMainControl.Main) value *= .75f;
        }

        private static bool PlaceChalk(CharacterMainControl who)
        {
            RaycastHit hit;
            if (!Ground(who, out hit)) return false;
            var go = new GameObject("MyriadChalk");
            try
            {
                go.transform.SetParent(hit.collider.transform, true);
                Vector3 facing = Vector3.ProjectOnPlane(who.CurrentAimDirection,hit.normal).normalized;
                if (facing.sqrMagnitude < .5f) facing = Vector3.forward;
                go.transform.SetPositionAndRotation(hit.point + hit.normal * .032f, Quaternion.LookRotation(facing,hit.normal));
                // 一杆两翼分三笔画，箭头的角才是尖的。
                Vector3 tip = new Vector3(0,0,.56f);
                MyriadGearMark.On(go.transform, float.PositiveInfinity, false).Lines("Arrow", BossRushFxBlend.Alpha,
                    new Color(1f,.94f,.79f,.96f), .15f, new Vector3(0,0,-.64f), tip,
                    tip, new Vector3(-.37f,0,.14f), tip, new Vector3(.37f,0,.14f));
                var poi = go.AddComponent<SimplePointOfInterest>();
                poi.Color = new Color(1f,.9f,.66f);
                poi.ScaleFactor = .8f;
                poi.Setup(ModItemIcons.ForType(BossRushItemIds.MyriadRouteChalk), "BossRush_Myriad_ChalkMark");
                chalk.Add(go.transform);
                return true;
            }
            catch (Exception ex)
            {
                go.SetActive(false);
                UnityEngine.Object.Destroy(go);
                ModBehaviour.DevLog("[MyriadTools] 粉笔印未落地 " + ex.Message);
                return false;
            }
        }

        internal static bool CanTake(Inventory target, Item incoming, Item outgoing = null)
        {
            if (!incoming || incoming.TypeID != BossRushItemIds.MyriadDrumToken || target == null ||
                target != Pack() || incoming.InInventory == target ||
                (outgoing && outgoing.TypeID == incoming.TypeID)) return true;
            var history = MyriadRuntimeModule.Persistence;
            int lights = history == null ? 0 : history.Load().LightCount;
            return Count(incoming.TypeID) + incoming.StackCount <= MyriadRules.TokenLimit(lights);
        }
    }

    [BossRushAlwaysOn("万间已有物品的使用和持有上限随物品生效")]
    [HarmonyPatch(typeof(CharacterMainControl), nameof(CharacterMainControl.UseStamina), new Type[] { typeof(float) })]
    internal static class MyriadTeaPatch
    {
        [HarmonyPrefix]
        internal static void Prefix(CharacterMainControl __instance, ref float value)
        {
            MyriadItemRuntime.AdjustStamina(__instance, ref value);
        }
    }

    // 限额判断放在 Detach 之前。官方 AddAndMerge 与格子拖放在分离原物后忽略 AddAt 的返回值。
    [BossRushAlwaysOn("万间已有物品的使用和持有上限随物品生效")]
    [HarmonyPatch(typeof(ItemUtilities), nameof(ItemUtilities.AddAndMerge), new Type[] { typeof(Inventory), typeof(Item), typeof(int) })]
    internal static class MyriadTokenMergePatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Inventory inventory, Item item, ref bool __result)
        {
            if (MyriadItemRuntime.CanTake(inventory, item)) return true;
            __result = false;
            return false;
        }
    }

    [BossRushAlwaysOn("万间已有物品的使用和持有上限随物品生效")]
    [HarmonyPatch(typeof(Inventory), nameof(Inventory.AddItem), new Type[] { typeof(Item) })]
    internal static class MyriadTokenAddPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(Inventory __instance, Item item, ref bool __result)
        {
            if (MyriadItemRuntime.CanTake(__instance, item)) return true;
            __result = false;
            return false;
        }
    }

    [BossRushAlwaysOn("万间已有物品的使用和持有上限随物品生效")]
    [HarmonyPatch(typeof(InventoryEntry), nameof(InventoryEntry.OnPointerClick), new Type[] { typeof(PointerEventData) })]
    internal static class MyriadTokenClickPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(InventoryEntry __instance, PointerEventData eventData)
        {
            return eventData == null || eventData.button != PointerEventData.InputButton.Left || !__instance.Master ||
                MyriadItemRuntime.CanTake(__instance.Master.Target, ItemUIUtilities.SelectedItem);
        }
    }

    [BossRushAlwaysOn("万间已有物品的使用和持有上限随物品生效")]
    [HarmonyPatch(typeof(InventoryEntry), nameof(InventoryEntry.OnDrop), new Type[] { typeof(PointerEventData) })]
    internal static class MyriadTokenDropPatch
    {
        [HarmonyPrefix]
        internal static bool Prefix(InventoryEntry __instance, PointerEventData eventData)
        {
            if (eventData == null || eventData.used || !eventData.pointerDrag || !__instance.Master) return true;
            var drag = eventData.pointerDrag.GetComponent<IItemDragSource>();
            Item incoming = drag == null ? null : drag.GetItem();
            if (!incoming) return true;
            Item other = __instance.Content;
            return MyriadItemRuntime.CanTake(__instance.Master.Target, incoming, other)
                && MyriadItemRuntime.CanTake(incoming.InInventory, other, incoming);
        }
    }
}
