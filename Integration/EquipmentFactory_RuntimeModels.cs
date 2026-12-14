using ItemStatsSystem;

namespace BossRush
{
    public static partial class EquipmentFactory
    {
        internal static void BindMoonwatchHand(Item item, bool blade)
        {
            var existing = GetHandheldPrefab(item);
            if (existing && existing.gameObject.name == "MoonwatchHand_" + item.TypeID) return;
            var go = new UnityEngine.GameObject("MoonwatchHand_" + item.TypeID);
            go.transform.SetParent(CollectibleShowcaseModels.TemplateRoot(), false);
            var agent = blade ? (DuckovItemAgent)go.AddComponent<ItemAgent_MeleeWeapon>() : go.AddComponent<DuckovItemAgent>();
            agent.handheldSocket = HandheldSocketTypes.normalHandheld;
            agent.handAnimationType = blade ? HandheldAnimationType.meleeWeapon : HandheldAnimationType.gun;
            SetAgentUtilityPrefab(item, HANDHELD_AGENT_KEY, agent);
        }

        // 只改穿戴代理，地上模型由物品自己的 ItemGraphic 提供。
        internal static void BindWearableAgent(Item item, ItemAgent model)
        {
            SetAgentUtilityPrefab(item, "EquipmentModel", model);
        }

        /// <summary>运行时绑定沿用装备工厂的官方装备、地面物品和可见性接线。</summary>
        internal static bool RegisterRuntimeEquipmentModel(Item item, ItemAgent model)
        {
            if (item == null || model == null) return false;
            EnsureModelSubVisuals(model.gameObject);
            SetAgentUtilityPrefab(item, "EquipmentModel", model);
            InjectItemGraphicForEquipment(item, model, true);
            if (item.ItemGraphic == null || item.ItemGraphic.gameObject != model.gameObject) return false;
            loadedModels[item.TypeID] = model;
            return true;
        }
    }
}
