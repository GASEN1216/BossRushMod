using System;
using ItemStatsSystem;
using UnityEngine;

namespace BossRush
{
    internal static class MoonwatchModels
    {
        internal const string Folder = "Assets/Moonwatch/Models/";

        // 作者 FBX 的挂点到网格底面中心。地上掉落使用底面原点，穿戴和动作恢复挂点。
        private static Vector3? Anchor(string part)
        {
            switch (part)
            {
                case "mw_breaker_blade": return new Vector3(-0.00003f, -0.20007f, 0.06283f);
                case "mw_pressure_lance": return new Vector3(0.00027f, -0.09614f, 0.26134f);
                case "mw_arrival_bell": return new Vector3(0.00000f, -0.00000f, 0.00000f);
                case "mw_lift_crank": return new Vector3(0.00073f, -0.04996f, -0.00914f);
                case "mw_baitouweng_outfit": return new Vector3(-0.00053f, -0.24960f, -0.00021f);
                case "mw_lasso_outfit": return new Vector3(-0.00005f, -0.25056f, -0.00021f);
                case "mw_zuodihu_outfit": return new Vector3(0.00017f, -0.24985f, -0.00050f);
                case "mw_jinlaba_outfit": return new Vector3(0.00008f, -0.24976f, -0.00028f);
                case "mw_wangshu_outfit": return new Vector3(0.00026f, -0.24972f, -0.00015f);
                // 可选救生衣按护甲插槽中心、模型高半米约定交付。未到件不借穿其它护甲。
                case "mw_flood_vest": return new Vector3(0, -.25f, 0);
                case "mw_ash_treads": return new Vector3(0.00015f, 0.00000f, 0.00034f);
                case "mw_bear_trap_closed": return new Vector3(-0.00002f, 0.00000f, 0.00026f);
                case "mw_bear_trap_open": return new Vector3(0.00024f, 0.00000f, 0.00005f);
                case "mw_bamboo_basket": return new Vector3(0.00009f, -0.23256f, -0.33182f);
                case "mw_guide_bullhorn": return new Vector3(-0.00017f, -0.14095f, 0.04371f);
                case "mw_lunar_goggles": return new Vector3(-0.00001f, -0.09673f, 0.01991f);
                case "mw_cement_sack": return new Vector3(-0.00018f, -0.29866f, -0.00015f);
                case "mw_gong_mallet": return new Vector3(0.00002f, -0.07999f, 0.09225f);
                case "mw_road_flare": return new Vector3(0.00001f, -0.05995f, 0.00002f);
                case "mw_two_man_saw": return new Vector3(0.00006f, -0.19152f, 0.00008f);
                case "mw_bone_whistle": return new Vector3(-0.00004f, -0.01854f, 0.00001f);
                case "mw_dynamite_bundle": return new Vector3(-0.00005f, -0.00000f, -0.00005f);
                case "mw_wood_chunk": return new Vector3(0.00111f, -0.11647f, 0.00009f);
                case "mw_ir_tripod_emitter": return new Vector3(-0.00003f, -0.00000f, -0.00039f);
                default: return null;
            }
        }

        internal static bool IsFullSize(string part) { return Anchor(part).HasValue; }

        internal static GameObject Copy(string part, Transform parent, CharacterMainControl actor = null)
        {
            Vector3? offset = Anchor(part);
            if (!MoonwatchRaidScene.Enabled || !parent || !offset.HasValue) return null;
            GameObject copy = null;
            try
            {
                string file = Folder + part + ".brcm";
                if (part == "mw_flood_vest" && !System.IO.File.Exists(
                    System.IO.Path.Combine(ModBehaviour.GetModPath(), file))) return null;
                GameObject template = part == "mw_bear_trap_open" || part == "mw_bear_trap_closed"
                    ? BestiaryBodyAssets.AcquireColliderFile(file) : BestiaryBodyAssets.AcquireFile(file);
                try
                {
                    copy = UnityEngine.Object.Instantiate(template, parent, false);
                    copy.AddComponent<BestiaryPropLease>();
                }
                catch { BestiaryBodyAssets.Release(); throw; }
                copy.name = part;
                copy.transform.localPosition = offset.Value;
                if (actor)
                {
                    var visuals = copy.AddComponent<CharacterSubVisuals>();
                    visuals.SetRenderers();
                    visuals.SetCharacter(actor);
                    actor.characterModel.SyncHiddenToMainCharacter();
                }
                return copy;
            }
            catch (Exception e)
            {
                if (copy) UnityEngine.Object.Destroy(copy);
                ModBehaviour.DevLog("[Moonwatch] " + part + " " + e.Message);
                return null;
            }
        }

        internal static void Dress(CharacterMainControl actor, string marker)
        {
            var model = actor.characterModel;
            if (!model || !model.ArmorSocket) return;
            string part;
            switch (marker)
            {
                case "baitouweng": part = "mw_baitouweng_outfit"; break;
                case "taosuo": part = "mw_lasso_outfit"; break;
                case "zuodihu": part = "mw_zuodihu_outfit"; break;
                case "jinlaba": part = "mw_jinlaba_outfit"; break;
                case "wangshu": part = "mw_wangshu_outfit"; break;
                default: return;
            }
            if (!Copy(part, model.ArmorSocket, actor)) return;
            foreach (var agent in model.ArmorSocket.GetComponentsInChildren<ItemAgent>(true))
                agent.gameObject.SetActive(false);
            if (marker == "baitouweng" && model.CustomFace)
            {
                var face = model.CustomFace.ConvertToSaveData();
                face.savedSetting = true;
                face.headSetting.mainColor = Color.white;
                model.SetFaceFromData(face);
            }
            if (marker == "wangshu" && model.FaceMaskSocket)
                Copy("mw_lunar_goggles", model.FaceMaskSocket, actor);
        }
    }

    // 装备控制器实例化后才读网格。官方 ItemAgent 在卸装时销毁，租约在子树销毁时归还。
    internal sealed class MoonwatchWearable : DuckovItemAgent
    {
        private void Start()
        {
            if (!Item || AgentType != AgentTypes.equipment) return;
            var actor = GetComponentInParent<CharacterMainControl>();
            if (actor && actor.characterModel)
                MoonwatchModels.Copy(CollectibleShowcaseModels.ExtraModel(Item.TypeID), transform, actor);
        }
    }
}
