using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossRush
{
    // 岗位只借随身件外观。枪与锤由刷怪方给真武器，装甲与掉落仍属于原来的物品。
    internal static class MyriadPostLook
    {
        private const BestiaryPropSocket Chest = BestiaryPropSocket.Chest, Head = BestiaryPropSocket.Head;
        private const BestiaryPropSocket Face = BestiaryPropSocket.Face, Back = BestiaryPropSocket.Back;

        private static BestiaryPropLook Official(int id, BestiaryPropSocket socket, float y = 0)
        {
            return BestiaryProps.Worn(BestiaryPropSource.Wear, id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                socket, 1, new Vector3(0, y, 0), Vector3.zero);
        }

        private static BestiaryPropLook Old(string model, BestiaryPropSocket socket, float size, Vector3 point,
            float yaw = 0, float roll = 0, float x = 1, float y = 1, float z = 1)
        {
            var look = BestiaryProps.Worn(BestiaryPropSource.Tripo, model, socket, size, point, new Vector3(0, yaw, roll));
            look.FitX = x;
            look.FitY = y;
            look.FitZ = z;
            return look;
        }

        private static BestiaryPropLook Lamp()
        {
            return Old("railway_hand_lamp", Chest, .38f, new Vector3(-.405f, -.412f, .16f));
        }

        /// <summary>三更和更夫腰上是同一盏灯。</summary>
        internal static void HipLamp(CharacterMainControl actor)
        {
            if (BestiaryProps.AttachAll(actor, "myriad-lamp", new[] { Lamp() }) != 1) throw new InvalidOperationException("lamp");
        }

        private static BestiaryPropLook[] Kit(MyriadPost post)
        {
            switch (post)
            {
                case MyriadPost.Guard:
                    return new[] { Official(1079, Chest) };
                case MyriadPost.Artisan:
                    return new[] { Official(27, Face, .065f),
                        Old("rancher_leather_vest", Chest, .74f, new Vector3(0, -.27f, 0), y: .78f, z: 1.55f),
                        Old("leaky_sparky_tool_pouch", Chest, .34f, new Vector3(-.34f, -.3f, .02f), -90) };
                case MyriadPost.Ranger:
                    return new[] { Official(1636, Head),
                        Old("drifter_rag_poncho", Chest, .74f, new Vector3(0, -.3f, .054f), x: 1.12f, y: .85f, z: 2.48f) };
                case MyriadPost.Watchman:
                    return new[] { Official(1312, Head, .05f), Official(33, Chest),
                        Lamp() };
                case MyriadPost.Marksman:
                    return new[] { Official(1307, Chest), Official(1635, Head) };
                case MyriadPost.Puppet:
                    return Array.Empty<BestiaryPropLook>();
                case MyriadPost.Mover:
                    return new[] { Official(1144, Head, .06f), Official(2, Chest),
                        Old("sluice_handwheel", Back, .92f, new Vector3(.12f, -.34f, -.30f), 180, -12) };
                case MyriadPost.Pusher:
                    return new[] { Official(1142, Chest),
                        Old("fisher_pole_lantern", Back, .72f, new Vector3(-.5f, .12f, -.16f), 180) };
                default: throw new ArgumentOutOfRangeException(nameof(post));
            }
        }

        private static BestiaryFaceLook Appearance(MyriadPost post)
        {
            const int orange = 0xE58C3B;
            switch (post)
            {
                case MyriadPost.Guard: return new BestiaryFaceLook(1, 1, 2, 2, 0xE2C9A5, 0x444F69, orange, .04f, 1, 1.2f);
                case MyriadPost.Artisan: return new BestiaryFaceLook(1, 1, 3, 2, 0xD19C48, 0x593728, orange, 0, 1, 1.15f);
                case MyriadPost.Ranger: return new BestiaryFaceLook(0, 2, 2, 2, 0xBA9763, 0x6A4C2B, orange, .02f, 1, 1.15f);
                case MyriadPost.Watchman: return new BestiaryFaceLook(0, 7, 3, 2, 0xCBAF94, 0x3B444F, orange, .02f, 1.1f, 1.24f);
                case MyriadPost.Marksman: return new BestiaryFaceLook(0, 2, 2, 2, 0x676D79, 0xFAF7E6, orange, .03f, .95f, 1.06f);
                case MyriadPost.Puppet: return new BestiaryFaceLook(0, 1, 2, 2, 0xAD693C, 0x76402C, 0xB45626, 0, 1, 1);
                case MyriadPost.Mover: return new BestiaryFaceLook(0, 2, 2, 2, 0xC58A49, 0x774122, orange, .06f, 1, 1.2f);
                case MyriadPost.Pusher: return new BestiaryFaceLook(1, 1, 3, 2, 0xE3AF74, 0xAC3824, orange, 0, 1, 1.15f);
                default: throw new ArgumentOutOfRangeException(nameof(post));
            }
        }

        private static void SmokeLenses(CharacterModel model)
        {
            // 只改匠兵身上的 27 号面罩副本。保留官方纹理上的边框、阴影、绑带和原始透明度。
            var root = model.FaceMaskSocket.Find(BestiaryProps.InstancePrefix + "27/Content");
            var renderer = root && root.childCount > 0 ? root.GetChild(0).GetComponent<MeshRenderer>() : null;
            var mat = renderer ? renderer.sharedMaterial : null;
            if (!mat) throw new InvalidOperationException("goggles");
            var key = mat.HasProperty("_Color") ? "_Color" : mat.HasProperty("_Tint") ? "_Tint" : "_BaseColor";
            if (!mat.HasProperty(key)) throw new InvalidOperationException("goggles " + mat.shader.name);
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            var color = mat.GetColor(key);
            block.SetColor(key, new Color(color.r * .57f, color.g * .54f, color.b * .5f, color.a));
            renderer.SetPropertyBlock(block);
        }

        /// <summary>关掉身上官方帽、甲、背包、面罩和耳机的模型。物品仍在槽里，数值与掉落不变。</summary>
        internal static void Strip(CharacterMainControl actor)
        {
            BestiaryProps.HideOfficial(actor, Chest);
            BestiaryProps.HideOfficial(actor, Back);
            BestiaryProps.HideOfficial(actor, Head);
            BestiaryProps.HideOfficial(actor, Face);
            var headset = actor.CharacterItem?.Slots?.GetSlot(CharacterEquipmentController.headsetHash)?.Content;
            var agent = headset ? headset.AgentUtilities?.ActiveAgent : null;
            if (agent && agent.Item == headset && agent.transform.parent == actor.characterModel.HelmatSocket)
                agent.gameObject.SetActive(false);
            // 急速团长一类底模头上常年冒火，还带一盏点光。
            var hair = actor.characterModel.CustomFace ? actor.characterModel.CustomFace.hairSocket : null;
            if (!hair || !hair.parent) return;
            foreach (Transform part in hair.parent)
                if (part.name == "SodaPointLight" || part.GetComponent<ParticleSystem>()) part.gameObject.SetActive(false);
        }

        // 底模各是各的脸：三枪哥只有一只红眼，Fly 的眼睛长到额头上，好几位还戴战术手套、穿军靴。
        // 眼、眉、嘴摆回官方默认鸭脸的位置，翅膀和脚换回光的，帽子、面具和衣袖才对得上。
        internal static void Settle(CharacterModel model, int brow = -1, float tilt = 0)
        {
            var face = model.CustomFace.ConvertToSaveData();
            Place(ref face.eyeInfo, .089f, 0, 49.575f, 0);
            Place(ref face.eyebrowInfo, .075f, .089f, 41.184f, tilt);
            Place(ref face.mouthInfo, .037f, 0, 0, 0);
            face.eyeInfo.color = Color.black;
            if (brow >= 0) face.eyebrowInfo.color = new Color32((byte)(brow >> 16), (byte)(brow >> 8), (byte)brow, 255);
            face.wingID = face.footID = face.tailID = 0;
            face.footInfo.color = new Color(1, .403f, .203f);
            Skin(model);
            model.SetFaceFromData(face);
        }

        private static void Place(ref CustomFacePartInfo part, float height, float offset, float apart, float twist)
        {
            part.radius = .23f;
            part.height = height;
            part.heightOffset = offset;
            part.distanceAngle = apart;
            part.leftRightAngle = 0;
            part.twist = twist;
        }

        // Killa 和 Tagilla 的运动裤画在身体贴图上。主角用的是没有花纹的官方身体材质，借来换上。
        private static void Skin(CharacterModel model)
        {
            var player = CharacterMainControl.Main;
            var from = player && player.characterModel ? Body(player.characterModel) : null;
            var to = Body(model);
            if (!from || !to || !from.sharedMaterial || !to.sharedMaterial || from.sharedMaterial == to.sharedMaterial ||
                from.sharedMaterial.shader != to.sharedMaterial.shader || from.sharedMaterial.GetTexture("_MainTex")) return;
            var layers = to.sharedMaterials;
            layers[0] = from.sharedMaterial;
            to.sharedMaterials = layers;
            // 有花纹的身体把羽色写进遮罩色，换成光身后要改写主色。随后写脸时生效。
            model.CustomFace.tintKey = "_Tint";
        }

        private static SkinnedMeshRenderer Body(CharacterModel model)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skin.name == "DuckBody") return skin;
            return null;
        }

        /// <summary>借一件官方衣帽的外形挂上去。</summary>
        internal static void Wear(CharacterMainControl actor, int id, BestiaryPropSocket socket, float lift)
        {
            if (BestiaryProps.AttachAll(actor, "myriad-wear-" + id, new[] { Official(id, socket, lift) }) != 1)
                throw new InvalidOperationException("wear " + id);
        }

        internal static GameObject Add(CharacterMainControl actor, Transform socket, string key,
            Vector3 position = default, Vector3 rotation = default)
        {
            var part = Object.Instantiate(MyriadEquipmentModels.Prefab("Myriad" + key), socket, false);
            part.name = "Myriad_" + key;
            part.transform.localPosition = position;
            part.transform.localRotation = Quaternion.Euler(rotation);
            var visuals = part.AddComponent<CharacterSubVisuals>();
            visuals.SetRenderers();
            visuals.SetCharacter(actor);
            return part;
        }

        internal static bool Apply(CharacterMainControl actor, MyriadPost post)
        {
            if (!actor || !actor.characterModel || post < MyriadPost.Guard || post > MyriadPost.Pusher) return false;
            var model = actor.characterModel;
            try
            {
                var kit = Kit(post);
                BestiaryAppearance.ApplyFace(model, Appearance(post));
                Settle(model);
                Strip(actor);
                var head = model.CustomFace;
                if (head && head.mouthPart.socket) head.mouthPart.socket.gameObject.SetActive(post != MyriadPost.Puppet);
                if (head && head.hairSocket) head.hairSocket.gameObject.SetActive(post == MyriadPost.Guard ||
                    post == MyriadPost.Artisan || post == MyriadPost.Pusher);
                int count = BestiaryProps.AttachAll(actor, "myriad-" + post, kit);
                switch (post)
                {
                    case MyriadPost.Guard:
                        Add(actor, model.ArmorSocket, "KeyRing", new Vector3(.214f, -.036f, .272f), new Vector3(0, 32, 4));
                        break;
                    case MyriadPost.Artisan:
                        SmokeLenses(model);
                        break;
                    case MyriadPost.Pusher:
                        Add(actor, model.BackpackSocket, "LanternPole");
                        break;
                    case MyriadPost.Watchman:
                        Add(actor, model.RightHandSocket, "Clapper", Vector3.zero, new Vector3(-60, 0, 0));
                        break;
                    case MyriadPost.Puppet:
                        Add(actor, model.FaceMaskSocket, "WoodenFace");
                        // 铜轴套在翅根，挂胸不挂手：手插槽离翅膀还有一截，挂上去像两只杯把。
                        Add(actor, model.ArmorSocket, "BrassJoint", new Vector3(.262f, .045f, .03f), new Vector3(0, 0, -90));
                        Add(actor, model.ArmorSocket, "BrassJoint", new Vector3(-.262f, .045f, .03f), new Vector3(0, 0, 90));
                        break;
                }
                return count == kit.Length;
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("myriad-look-" + post, "[Myriad] " + post + " " + e.Message);
                return false;
            }
            finally { model.SyncHiddenToMainCharacter(); }
        }
    }
}
