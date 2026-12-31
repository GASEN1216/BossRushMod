using System;
using BossRush.Utils;
using ItemStatsSystem;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    internal static partial class MyriadEquipment
    {
        static partial void ConfigureModel(Item item)
        {
            MyriadEquipmentModels.Configure(item);
        }
    }

    // 只按名字取模型。装备随物品跨图，独立持有共享材质，地图入口和现场各自释放时不影响它。
    internal static class MyriadEquipmentModels
    {
        internal const string GearPath = "Assets/Myriad/myriad_gear";
        private static MyriadSurface surface;
        private static AssetBundle gear;

        internal static string ModelName(int id)
        {
            switch (id)
            {
                case BossRushItemIds.MyriadRoundAgain: return "MyriadRoundAgain";
                case BossRushItemIds.MyriadFinalBeat: return "MyriadFinalBeat";
                case BossRushItemIds.MyriadWoodenFace: return "MyriadWoodenFace";
                case BossRushItemIds.MyriadPaperCoat: return "MyriadPaperCoat";
                case BossRushItemIds.MyriadStuddedHelm: return "MyriadStuddedHelm_Helmet";
                case BossRushItemIds.MyriadEaveBell: return "MyriadEaveBell";
                case BossRushItemIds.MyriadHundredDrawers: return "MyriadHundredDrawers";
                default: return null;
            }
        }

        // 装备包兼供岗位和首领使用。复用已经持有的包，只查目录，保持角色模型按需实例化。
        internal static void VerifyRaidModels()
        {
            EnsureGear();
            foreach (string key in new[] {
                "RoundAgain", "FinalBeat", "WoodenFace", "PaperCoat", "StuddedHelm_Helmet", "EaveBell",
                "HundredDrawers", "FortySevenTags", "KeyRing", "Clapper", "BrassJoint", "InkLine",
                "MirrorMask", "ShadowWing", "GateArmor", "GateShield", "LanternPole", "LanternFrame",
                "BackRack", "StringBoard", "DrumCoat", "MirrorRobe", "DrawersCoat", "BeamCoat", "WatchCoat", "LanternApron",
                "AccountGown", "GunnerCoat", "InkApron", "StringGown", "DrummerVest", "OperaHat", "Skullcap", "WhiteBand",
                "NavyWrap", "RedBand", "ThreadPin", "Abacus", "HexLantern", "SwapDrum" })
                if (!gear.Contains("assets/myriad/myriad" + key.ToLowerInvariant() + "_model.prefab"))
                    throw new InvalidOperationException(GearPath + " missing " + key);
        }

        private static void EnsureGear()
        {
            if (!gear)
            {
                try
                {
                    surface = new MyriadSurface();
                    gear = ResourceBundleLoader.LoadFromFile(BossRushPacks.AssetPath(GearPath));
                    if (!gear) throw new InvalidOperationException(GearPath);
                }
                catch { ResetStaticCaches(); throw; }
            }
        }

        internal static GameObject Prefab(string modelName)
        {
            EnsureGear();
            var root = gear.LoadAsset<GameObject>("Assets/Myriad/" + modelName + "_Model.prefab");
            if (!root || root.name != modelName + "_Model") throw new InvalidOperationException(modelName);
            surface.Check(root);
            return root;
        }

        internal static void Configure(Item item)
        {
            string name = ModelName(item.TypeID);
            if (name == null) return;
            // 官方 CharacterModel 读取 Constants。重写克隆上的 Bool，防止源预制体保留空的序列化字节。
            if (item.TypeID == BossRushItemIds.MyriadStuddedHelm || item.TypeID == BossRushItemIds.MyriadWoodenFace)
            {
                bool helm = item.TypeID == BossRushItemIds.MyriadStuddedHelm;
                item.Constants.SetBool("ShowHair", !helm);
                item.Constants.SetBool("ShowMouth", helm);
            }
            try
            {
                EquipmentFactory.BindMyriadModel(item, name);
            }
            catch (Exception e)
            {
                // 缺私有资源仍允许物品注册和读档。不能把克隆源外形计为已经绑好。
                Debug.LogWarning("[MyriadEquipmentModels] " + name + " " + e.Message);
            }
        }

        internal static void ResetStaticCaches()
        {
            if (gear) gear.Unload(true);
            gear = null;
            if (surface != null) surface.Dispose();
            surface = null;
        }

        // 官方假人近战挂点按薄刃贴身摆放，槌头的半径比挂点留量大。
        // 只平移这一次陈列生成的子网格，挂点、手持代理、地面支点和角色攻击范围不变。
        internal static void HangMallet(GameObject graphic)
        {
            if (!graphic || !graphic.transform.parent || graphic.transform.parent.name != "MeleeWeapon") return;
            var stand = graphic.GetComponentInParent<Duckov.Buildings.Building>();
            var shape = graphic.GetComponentInChildren<MeshFilter>(true);
            if (!stand || !shape || !shape.sharedMesh || shape.name != "FinalBeat") return;
            Vector3 axis = Vector3.ProjectOnPlane(shape.transform.forward, Vector3.up).normalized;
            if (axis.sqrMagnitude < .9f) return;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            float d = Vector3.Dot(side, graphic.transform.position - stand.transform.position);
            if (Mathf.Abs(d) < .1f) return;
            if (d < 0) side = -side;
            var center = shape.transform.TransformPoint(shape.sharedMesh.bounds.center);
            float gap = Vector3.Dot(center - stand.transform.position, side);
            if (gap < .365f) shape.transform.position += side * (.365f - gap);
        }
    }

    public static partial class EquipmentFactory
    {
        internal static void BindMyriadModel(Item item, string name)
        {
            bool gun = item.TypeID == BossRushItemIds.MyriadRoundAgain;
            bool mallet = item.TypeID == BossRushItemIds.MyriadFinalBeat;
            ItemAgent agent;
            if (!TryGetLoadedModel(name, out agent) || !agent)
            {
                var model = MyriadEquipmentModels.Prefab(name);
                MeshFilter shape = model.GetComponentInChildren<MeshFilter>(true);
                Bounds b = shape.sharedMesh.bounds;
                agent = CreateModelWrapper(model, model.name);
                if (!agent) throw new InvalidOperationException("wrapper");
                var ground = new GameObject("GroundPoint").transform;
                ground.SetParent(agent.transform, false);
                ground.localPosition = shape.transform.localPosition + shape.transform.localRotation *
                    Vector3.Scale(shape.transform.localScale, new Vector3(b.center.x, b.min.y, b.center.z));
                if (gun)
                {
                    var tec = new GameObject("Tec").transform;
                    tec.SetParent(agent.transform, false);
                    tec.localPosition = new Vector3(.034f, .048f, .222f);
                }
                loadedModelsByBaseName[name] = agent;
            }
            bool bound = gun ? TryBindLoadedGunModel(item, name) :
                mallet ? TryBindLoadedMeleeModel(item, name, name) :
                (HasBoundEquipmentModel(item, agent) && HasBoundGunModel(item, agent)) || TryBindLoadedEquipmentModel(item, name);
            if (!bound || !HasBoundGunModel(item, agent) ||
                (!gun && !mallet && !HasBoundEquipmentModel(item, agent)))
                throw new InvalidOperationException("item binding");
            if (mallet) ShortenGrip();
            item.useSpriteForPickup = false;
        }

        // 槌头又大又沉，握在柄尾时垂手就戳进地面。手持时握到柄的中段，掉在地上和陈列用的模型不动。
        private static void ShortenGrip()
        {
            ItemAgent_MeleeWeapon held;
            if (!meleeHandheldsByType.TryGetValue(BossRushItemIds.MyriadFinalBeat, out held) || !held) return;
            foreach (var mesh in held.GetComponentsInChildren<MeshFilter>(true))
                if (mesh.name == "FinalBeat") mesh.transform.localPosition = new Vector3(0, 0, -.26f);
        }

        static partial void ReleaseMyriadModels()
        {
            ItemAgent_MeleeWeapon handheld;
            if (meleeHandheldsByType.TryGetValue(BossRushItemIds.MyriadFinalBeat, out handheld) && handheld)
                Object.Destroy(handheld.gameObject);
            for (int id = BossRushItemIds.MyriadRoundAgain; id <= BossRushItemIds.MyriadHundredDrawers; id++)
            {
                ItemAgent model;
                if (TryGetLoadedModel(MyriadEquipmentModels.ModelName(id), out model) && model) Object.Destroy(model.gameObject);
            }
            MyriadEquipmentModels.ResetStaticCaches();
            if (CollectiblesRuntimeModule.Current == null) CollectibleShowcaseModels.ResetStaticCaches();
        }
    }
}
