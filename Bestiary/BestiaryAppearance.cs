using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 生成时只改眼前这只角色。受击、迷雾和穿戴仍由官方模型处理。
    /// 三种外形各认一类官方模型（BestiaryCatalog.ValidateLook 把关）：捏脸（拾荒者、USEC、丧尸、幽灵），
    /// 毛皮（熊、狼的 16 × 4 调色板贴图），机身换色（机器蛛材质的 _Tint）。
    /// </summary>
    internal static class BestiaryAppearance
    {
        internal const string WhiteBear = "ta_white_bear";
        private const string BearMeshPath = "Bear_LOD1/Mesh", WolfMeshPath = "Wolf/Mesh_LOD1";
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int MaterialColor = Shader.PropertyToID("_Color");
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        /// <summary>每个家族 × 官方贴图一张换好的毛皮（场景切换不销毁，ResetStaticCaches 收）。</summary>
        private static readonly Dictionary<string, Texture2D> furTextures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);

        internal static bool Has(BestiaryFamily family)
        {
            return family.Face != null || family.Fur != null || family.Tint >= 0;
        }

        internal static void Apply(CharacterModel model, BestiaryFamily family)
        {
            if (!Has(family)) return;
            try
            {
                if (model == null) throw new InvalidOperationException("characterModel missing");
                if (family.Face != null) ApplyFace(model, family.Face);
                if (family.Fur != null) ApplyFur(model, family);
                if (family.Tint >= 0) ApplyTint(model, family.Tint);
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("bestiary-look-" + family.Id,
                    BestiaryData.LogPrefix + "家族外观未应用 " + family.Id + "：" + e.Message);
            }
        }

        private static Color32 Rgb(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        // ---------------- 捏脸 ----------------

        /// <summary>只改这一只的捏脸，读回不一致就还原并抛错（望月川的具名头目也用这一条）。</summary>
        internal static void ApplyFace(CharacterModel model, BestiaryFaceLook look)
        {
            CustomFaceInstance instance = model.CustomFace;
            if (instance == null) throw new InvalidOperationException("CustomFace missing");
            CustomFaceSettingData original = instance.ConvertToSaveData();
            CustomFaceSettingData face = original;
            // 保留当只角色已有的五官挂点及翼尾、脚的型号；没写的部件、颜色和比例沿用官方原样（丧尸、幽灵只换羽色）。
            // 受头盔遮挡时，体羽与翼尾仍能辨认。
            face.savedSetting = true;
            face.headSetting.mainColor = Rgb(look.Feather);
            if (!BestiaryFaceLook.Keep(look.Head)) face.headSetting.headScaleOffset = look.Head;
            if (look.Hair >= 0) face.hairID = look.Hair;
            if (look.Accent >= 0) face.hairInfo.color = Rgb(look.Accent);
            if (look.Eye >= 0) face.eyeID = look.Eye;
            if (!BestiaryFaceLook.Keep(look.EyeScale)) face.eyeInfo.scale = look.EyeScale;
            if (look.Brow >= 0)
            {
                face.eyebrowID = look.Brow;
                face.eyebrowInfo.scale = EnemyOutfitKit.BrowScale(look.Brow);
            }
            if (look.Accent >= 0) face.eyebrowInfo.color = Rgb(look.Accent);
            if (look.Bill >= 0) face.mouthID = look.Bill;
            if (look.Beak >= 0) face.mouthInfo.color = Rgb(look.Beak);
            if (!BestiaryFaceLook.Keep(look.BillScale)) face.mouthInfo.scale = look.BillScale;
            if (look.Accent >= 0)
            {
                face.wingInfo.color = Rgb(look.Accent);
                face.tailInfo.color = Rgb(look.Accent);
            }
            try
            {
                model.SetFaceFromData(face);
                // 官方遇到缺失的部件 ID 会静默换成首项。
                if (!MatchesFace(instance.ConvertToSaveData(), look)) throw new InvalidOperationException("face readback mismatch");
                model.SyncHiddenToMainCharacter();
            }
            catch
            {
                model.SetFaceFromData(original);
                model.SyncHiddenToMainCharacter();
                throw;
            }
        }

        private static bool MatchesFace(CustomFaceSettingData actual, BestiaryFaceLook look)
        {
            if (actual.headSetting.mainColor != (Color)Rgb(look.Feather)) return false;
            if (look.Hair >= 0 && actual.hairID != look.Hair) return false;
            if (look.Eye >= 0 && actual.eyeID != look.Eye) return false;
            if (look.Brow >= 0 && actual.eyebrowID != look.Brow) return false;
            if (look.Bill >= 0 && actual.mouthID != look.Bill) return false;
            if (look.Accent >= 0 && (actual.hairInfo.color != (Color)Rgb(look.Accent) || actual.eyebrowInfo.color != (Color)Rgb(look.Accent)
                || actual.wingInfo.color != (Color)Rgb(look.Accent) || actual.tailInfo.color != (Color)Rgb(look.Accent))) return false;
            if (look.Beak >= 0 && actual.mouthInfo.color != (Color)Rgb(look.Beak)) return false;
            if (!BestiaryFaceLook.Keep(look.Head) && !Mathf.Approximately(actual.headSetting.headScaleOffset, look.Head)) return false;
            if (!BestiaryFaceLook.Keep(look.EyeScale) && !Mathf.Approximately(actual.eyeInfo.scale, look.EyeScale)) return false;
            if (!BestiaryFaceLook.Keep(look.BillScale) && !Mathf.Approximately(actual.mouthInfo.scale, look.BillScale)) return false;
            return true;
        }

        // ---------------- 熊、狼的毛皮 ----------------

        // 官方毛皮贴图是 8 列 × 2 行色块（16 × 4 点采样），网格 UV 几乎全落在上排。2026-12-02 按三角面积量过：
        //   熊（Bear_LOD1/Mesh）第二列约 60%（身体主毛）、第三列约 34%、第一列约 4%；
        //   狼（Wolf/Mesh_LOD1，普通狼与冰狼同一网格）第三列约 64%（身体主毛）、第二列约 26%、第一列约 6%、第四列约 3%。
        // 家族给前 4 列，两行同色；后 4 列（嘴、牙、眼）照官方原色抄在下面，按 Unity 的行序（先下排、后上排）。
        // 用原 shader 受环境光，原材质与 FakeAO 都不动；材质主色（官方熊、狼约 0.49 灰）换成白，调色板里写的就是看到的底色。
        private static Color32[] OfficialTail(string textureName)
        {
            switch (textureName)
            {
                case "T_Bear_Black":
                    return new[] { Rgb(0xF27271), Rgb(0xCB7E97), Rgb(0xFDF164), Rgb(0x63CFFE), Rgb(0xF27271), Rgb(0x633640), Rgb(0xF9FDFD), Rgb(0xFFFFFB) };
                case "T_Wolf":
                    return new[] { Rgb(0xFE8484), Rgb(0xCD7D95), Rgb(0xFEF264), Rgb(0x63CDFF), Rgb(0xFE8484), Rgb(0xFFB3DB), Rgb(0xFAF8F2), Rgb(0x292939) };
                case "T_WolfIce":
                    return new[] { Rgb(0xDCDCDC), Rgb(0xFCFCFC), Rgb(0xFCFCFC), Rgb(0xDEDEDF), Rgb(0xDCDCDC), Rgb(0xFEFEFE), Rgb(0xFCFCFC), Rgb(0x2A2A2C) };
                default:
                    return null;
            }
        }

        private static SkinnedMeshRenderer FurSkin(CharacterModel model)
        {
            Transform mesh = model.transform.Find(BearMeshPath);
            if (mesh == null) mesh = model.transform.Find(WolfMeshPath);
            return mesh != null ? mesh.GetComponent<SkinnedMeshRenderer>() : null;
        }

        private static void ApplyFur(CharacterModel model, BestiaryFamily family)
        {
            SkinnedMeshRenderer skin = FurSkin(model);
            Material material = skin != null ? skin.sharedMaterial : null;
            Texture original = material != null && material.HasProperty(MainTex) ? material.GetTexture(MainTex) : null;
            Color32[] tail = original != null ? OfficialTail(original.name) : null;
            if (tail == null || original.width != 16 || original.height != 4)
                throw new InvalidOperationException("official fur palette missing");
            string key = family.Id + "|" + original.name;
            Texture2D fur;
            if (!furTextures.TryGetValue(key, out fur) || fur == null)
            {
                fur = MakeFur(family.Fur, tail, "BossRush_Fur_" + family.Id);
                furTextures[key] = fur;
            }
            var block = new MaterialPropertyBlock();
            skin.GetPropertyBlock(block);
            block.SetTexture(MainTex, fur);
            if (material.HasProperty(MaterialColor)) block.SetColor(MaterialColor, Color.white);
            skin.SetPropertyBlock(block);
        }

        private static Texture2D MakeFur(BestiaryFurLook look, Color32[] tail, string name)
        {
            var colors = new Color32[16];
            for (int row = 0; row < 2; row++)
            {
                for (int i = 0; i < BestiaryFurLook.Cells; i++) colors[row * 8 + i] = Rgb(look.Colors[i]);
                for (int i = 0; i < 4; i++) colors[row * 8 + 4 + i] = tail[row * 4 + i];
            }
            var texture = new Texture2D(8, 2, TextureFormat.RGBA32, false);
            try
            {
                texture.name = name;
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Repeat;
                texture.SetPixels32(colors);
                texture.Apply(false, true);
                return texture;
            }
            catch
            {
                UnityEngine.Object.Destroy(texture);
                throw;
            }
        }

        // ---------------- 机器蛛机身换色 ----------------

        // 官方机器蛛（0_CharacterModel_Spider 与 J-Lab 的 _Dark 层级相同）机身三块：腿、躯干、中心球。
        // 官方 J-Lab 暗色蛛只把腿和躯干材质的 _Tint 压到 0.349；两根枪管与红眼（SpiderEye）、脚下 FakeAO 不动。alpha 沿用材质原值。
        private static readonly string[] SpiderHullPaths =
        {
            "robot_CylinderGunTower_skin/Leg_3_B_L",
            "robot_CylinderGunTower_skin/SpiderGunTower/Root/Bottom/Body/Body 1",
            "robot_CylinderGunTower_skin/SpiderBody/default",
        };

        private static Renderer SpiderHull(CharacterModel model, int index)
        {
            Transform part = model.transform.Find(SpiderHullPaths[index]);
            Renderer renderer = part != null ? part.GetComponent<Renderer>() : null;
            return renderer != null && renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty(TintId) ? renderer : null;
        }

        private static void ApplyTint(CharacterModel model, int rgb)
        {
            var hull = new Renderer[SpiderHullPaths.Length];
            for (int i = 0; i < hull.Length; i++)
                if ((hull[i] = SpiderHull(model, i)) == null) throw new InvalidOperationException("spider hull missing: " + SpiderHullPaths[i]);
            Color32 c = Rgb(rgb);
            var block = new MaterialPropertyBlock();
            foreach (Renderer renderer in hull)
            {
                Color tint = c;
                tint.a = renderer.sharedMaterial.GetColor(TintId).a;
                renderer.GetPropertyBlock(block);
                block.SetColor(TintId, tint);
                renderer.SetPropertyBlock(block);
            }
        }

        internal static void ResetStaticCaches()
        {
            foreach (Texture2D texture in furTextures.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            furTextures.Clear();
        }

#if BOSSRUSH_DEV
        internal static bool DevMatches(CharacterModel model, BestiaryFamily family)
        {
            if (model == null || !Has(family)) return false;
            var block = new MaterialPropertyBlock();
            if (family.Fur != null)
            {
                SkinnedMeshRenderer skin = FurSkin(model);
                Texture original = skin != null && skin.sharedMaterial != null && skin.sharedMaterial.HasProperty(MainTex) ? skin.sharedMaterial.GetTexture(MainTex) : null;
                Texture2D fur;
                if (original == null || !skin.enabled || !furTextures.TryGetValue(family.Id + "|" + original.name, out fur) || fur == null) return false;
                skin.GetPropertyBlock(block);
                if (block.GetTexture(MainTex) != fur || skin.sharedMaterial.HasProperty(MaterialColor) && block.GetColor(MaterialColor) != Color.white) return false;
            }
            if (family.Tint >= 0)
            {
                Color want = Rgb(family.Tint);
                for (int i = 0; i < SpiderHullPaths.Length; i++)
                {
                    Renderer renderer = SpiderHull(model, i);
                    if (renderer == null) return false;
                    renderer.GetPropertyBlock(block);
                    Color got = block.GetColor(TintId);
                    if (!Mathf.Approximately(got.r, want.r) || !Mathf.Approximately(got.g, want.g) || !Mathf.Approximately(got.b, want.b)) return false;
                }
            }
            if (family.Face != null)
            {
                CustomFaceInstance face = model.CustomFace;
                if (face == null || face.mainRenderers == null || !MatchesFace(face.ConvertToSaveData(), family.Face)) return false;
                bool tinted = false;
                foreach (Renderer renderer in face.mainRenderers)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    renderer.GetPropertyBlock(block);
                    if (block.GetColor(face.tintKey) == (Color)Rgb(family.Face.Feather)) { tinted = true; break; }
                }
                if (!tinted) return false;
            }
            return true;
        }
#endif
    }
}
