using System;
using System.Globalization;
using UnityEngine;

namespace BossRush
{
    /// <summary>岗位捏脸只应用到刚创建的 Scav 实例；不改共享 preset、材质或玩家捏脸。</summary>
    internal static class TidegateEnemyAppearance
    {
        private sealed class Look
        {
            internal string Id;
            internal int Hair, Eye, Brow, Mouth;
            internal int Feather, Accent, Beak, Iris = 0x1E1A18;
            internal float Body = 1f, Head = .05f, Forehead = .08f, Round = .8f;
            internal float EyeScale = 1.15f, EyeDistance = 30f, BrowTwist = -8f;
            internal float MouthScale = 1f;
            internal float WingScale = 1.1f, TailScale = 1.1f;
        }

        // ID 已核对 resources.assets / CustomFaceData 76353；每种嘴/眼均有官方可染色 renderer。
        // 头盔仍按岗位穿戴，辨识依靠体羽 / 翼尾、眉眼、喙形和身材，而非只靠帽下的头发。
        // 2026-12-24 起只用自然的几款部件：黑圆点眼、半睁眼、带眼白的圆眼，短眉、浓眉、平板重眉，扁嘴和长鸭喙。
        // 旧脸里的爱心眼、花朵眼、竹管嘴、畸形巨喙凑近看都是怪脸（离线按官方网格拼图核过；守卫 MapEnemyVarietyGuard）。
        private static readonly Look Trooper = new Look { Id = "brass_ducktrooper", Hair = 0, Eye = 9, Brow = 3, Mouth = 20,
            Feather = 0xA4AE64, Accent = 0x293E32, Beak = 0xDDC16C, Head = .08f, Forehead = .02f, Round = .6f };
        private static readonly Look Captain = new Look { Id = "burgundy_captain", Hair = 0, Eye = 2, Brow = 2, Mouth = 2,
            Feather = 0x8E4659, Accent = 0xE5CB9A, Beak = 0xD7943F, Body = 1.08f, Head = .2f, Forehead = .16f, Round = .6f, EyeScale = 1.5f, BrowTwist = -18f };
        private static readonly Look Dockhand = new Look { Id = "blue_pelican", Hair = 0, Eye = 3, Brow = 1, Mouth = 28,
            Feather = 0x4385A2, Accent = 0xDCE2CF, Beak = 0xDEA25C, Body = 1.04f, Head = .2f, Forehead = .02f, Round = .75f, EyeScale = 1.45f };
        private static readonly Look Ambusher = new Look { Id = "reed_spoonbill", Hair = 0, Eye = 7, Brow = 3, Mouth = 23,
            Feather = 0x8BB556, Accent = 0x594E73, Beak = 0x51445A, Body = .96f, Head = -.06f, Forehead = .2f, Round = .55f };
        private static readonly Look Digger = new Look { Id = "sand_digger", Hair = 0, Eye = 1, Brow = 9, Mouth = 28,
            Feather = 0xC78369, Accent = 0xF0D3A2, Beak = 0x637487, Body = 1.06f, Head = .2f, Forehead = .03f, Round = .65f };
        private static readonly Look Grenadier = new Look { Id = "ember_toucan", Hair = 0, Eye = 1, Brow = 5, Mouth = 20,
            Feather = 0xD76235, Accent = 0x402D49, Beak = 0xEDC755, Body = .98f, Head = .02f, Forehead = .14f, Round = .6f, EyeScale = 1f };
        private static readonly Look Guard = new Look { Id = "mint_guard", Hair = 0, Eye = 9, Brow = 1, Mouth = 2,
            Feather = 0xB9DDD4, Accent = 0x3D697E, Beak = 0xE0A050, Head = .12f, Forehead = .16f, Round = .5f };
        private static readonly Look CapeGuard = new Look { Id = "midnight_keeper", Hair = 0, Eye = 1, Brow = 2, Mouth = 27,
            Feather = 0x30465F, Accent = 0xDCE9DE, Beak = 0xD9C9A1, Body = 1.07f, Head = .1f, Forehead = .14f, Round = .65f };
        private static readonly Look Marksman = new Look { Id = "lilac_crow", Hair = 1, Eye = 2, Brow = 8, Mouth = 23,
            Feather = 0xA797BB, Accent = 0x443653, Beak = 0x433A54, Body = .97f, Head = -.02f, Forehead = .22f, Round = .5f, EyeScale = 1.5f };
        private static readonly Look CapeScout = new Look { Id = "turquoise_scout", Hair = 0, Eye = 7, Brow = 5, Mouth = 20,
            Feather = 0x5BBFB1, Accent = 0xE0D997, Beak = 0xE79791, Body = .95f, Head = .06f, Forehead = .1f, Round = .65f };
        private static readonly Look Boss = new Look { Id = "rust_king", Hair = 3, Eye = 2, Brow = 2, Mouth = 2,
            Feather = 0x8E4134, Accent = 0xD9C8A7, Beak = 0xDAC76F, Body = TidegateSandBoss.ModelScale, WingScale = 1.35f, TailScale = 1.4f, Head = .3f, Forehead = .14f, Round = .9f, EyeScale = 1.7f, BrowTwist = -16f, MouthScale = 1.1f };

        // 同岗的另外两张脸（2026-12-24）：镇街八个、渔港六个，不能是同一个人。
        private static readonly Look TrooperTawny = new Look { Id = "tawny_ducktrooper", Hair = 0, Eye = 1, Brow = 9, Mouth = 27,
            Feather = 0xC08A4E, Accent = 0x4A3527, Beak = 0xE0B25A, Body = 1.03f, Head = .12f, Forehead = .1f, Round = .55f };
        private static readonly Look TrooperSlate = new Look { Id = "slate_drake", Hair = 0, Eye = 7, Brow = 5, Mouth = 2,
            Feather = 0x7F8A93, Accent = 0xB3472F, Beak = 0xD9A84C, Body = .97f, Head = 0f, Forehead = .14f, Round = .7f };
        private static readonly Look DockhandCoral = new Look { Id = "coral_gull", Hair = 0, Eye = 1, Brow = 8, Mouth = 2,
            Feather = 0xD9836A, Accent = 0x3C5566, Beak = 0xE8C56A, Body = 1.02f, Head = .14f, Forehead = .06f, Round = .7f };
        private static readonly Look DockhandBone = new Look { Id = "bone_heron", Hair = 0, Eye = 9, Brow = 5, Mouth = 23,
            Feather = 0xD8CDB4, Accent = 0x5F7F86, Beak = 0xC98A45, Body = .98f, Head = .02f, Forehead = .16f, Round = .6f };
        // 两两成对的岗位和一起上岸的三个伙计也各有各的脸（2026-12-25 逐席对账时补：原来海堤增援是三胞胎）。
        private static readonly Look GuardSlate = new Look { Id = "slate_guard", Hair = 0, Eye = 7, Brow = 5, Mouth = 20,
            Feather = 0x7C98A6, Accent = 0xE2D3A8, Beak = 0xD9A24E, Body = 1.02f, Head = .06f, Forehead = .1f, Round = .65f };
        private static readonly Look CapeGuardRust = new Look { Id = "rust_keeper", Hair = 0, Eye = 9, Brow = 1, Mouth = 2,
            Feather = 0x767E86, Accent = 0xB5523B, Beak = 0xE0B25A, Body = 1.05f, Head = .16f, Forehead = .08f, Round = .55f };
        private static readonly Look AmbusherMud = new Look { Id = "mud_bittern", Hair = 0, Eye = 1, Brow = 8, Mouth = 27,
            Feather = 0x7F7A4A, Accent = 0xCDBB84, Beak = 0xB9803F, Body = .98f, Head = .04f, Forehead = .12f, Round = .7f };
        private static readonly Look DiggerDune = new Look { Id = "dune_digger", Hair = 0, Eye = 9, Brow = 3, Mouth = 2,
            Feather = 0xC2A878, Accent = 0x55707C, Beak = 0xD08A3E, Body = 1.04f, Head = .12f, Forehead = .1f, Round = .6f };
        private static readonly Look DiggerSilt = new Look { Id = "silt_digger", Hair = 0, Eye = 7, Brow = 1, Mouth = 27,
            Feather = 0x7A6558, Accent = 0xD9B36C, Beak = 0xCB8F46, Body = 1.02f, Head = .06f, Forehead = .14f, Round = .7f };
        private static readonly Look[] Troopers = { Trooper, TrooperTawny, TrooperSlate }, Dockhands = { Dockhand, DockhandCoral, DockhandBone };
        private static readonly Look[] Diggers = { Digger, DiggerDune, DiggerSilt };
        private static readonly Look[] Guards = { Guard, GuardSlate }, CapeGuards = { CapeGuard, CapeGuardRust }, Ambushers = { Ambusher, AmbusherMud };

        /// <summary>同一岗位有几张脸；只有一张的返回 null。</summary>
        private static Look[] Variants(string key)
        {
            switch (key)
            {
                case "BossRush_TidegateEnemy_Trooper": return Troopers;
                case "BossRush_TidegateEnemy_Dockhand": return Dockhands;
                case "BossRush_TidegateEnemy_Digger": return Diggers;
                case "BossRush_TidegateEnemy_Guard": return Guards;
                case "BossRush_TidegateEnemy_CapeGuard": return CapeGuards;
                case "BossRush_TidegateEnemy_Ambusher": return Ambushers;
                default: return null;
            }
        }

        private static Look For(string key, int index)
        {
            Look[] several = Variants(key);
            return several != null ? several[(index & 0x7fffffff) % several.Length] : For(key);
        }

        private static Look For(string key)
        {
            switch (key)
            {
                case "BossRush_TidegateEnemy_Trooper": return Trooper;
                case "BossRush_TidegateEnemy_Captain": return Captain;
                case "BossRush_TidegateEnemy_Dockhand": return Dockhand;
                case "BossRush_TidegateEnemy_Ambusher": return Ambusher;
                case "BossRush_TidegateEnemy_Digger": return Digger;
                case "BossRush_TidegateEnemy_Grenadier": return Grenadier;
                case "BossRush_TidegateEnemy_Guard": return Guard;
                case "BossRush_TidegateEnemy_CapeGuard": return CapeGuard;
                case "BossRush_TidegateEnemy_Marksman": return Marksman;
                case "BossRush_TidegateEnemy_CapeScout": return CapeScout;
                case TidegateText.MapBossKey: return Boss;
                default: throw new InvalidOperationException("Unknown tidegate appearance " + key);
            }
        }

        internal static bool Apply(CharacterMainControl character, string identityKey, int index = 0)
        {
            if (character == null || character.characterModel == null || character.characterModel.CustomFace == null)
            {
                Debug.LogWarning(TidegateRaidScene.LogTag + " 敌人底模缺少官方捏脸组件：" + identityKey);
                return false;
            }
            CharacterModel model = character.characterModel;
            CustomFaceSettingData before = default(CustomFaceSettingData);
            Vector3 oldScale = model.transform.localScale;
            bool changed = false;
            try
            {
                before = model.CustomFace.ConvertToSaveData();
                Look look = For(identityKey, index);
                // 从角色实例完整值复制起步；radius/heightOffset 和脚/翼挂点不可清零。
                CustomFaceSettingData face = Design(before, look);
                CheckParts(face);
                changed = true; // LoadFromData 可能在改完部分五官后抛错，仍须回滚。
                model.SetFaceFromData(face);
                model.transform.localScale = Vector3.one * look.Body;
                string details;
                if (!ReadMatch(character, look, out details)) throw new InvalidOperationException("Face readback mismatch: " + details);
                return true;
            }
            catch (Exception e)
            {
                if (changed)
                {
                    try { model.SetFaceFromData(before); }
                    catch (Exception restore) { Debug.LogWarning(TidegateRaidScene.LogTag + " 敌人原脸恢复失败：" + restore.Message); }
                    model.transform.localScale = oldScale;
                }
                Debug.LogWarning(TidegateRaidScene.LogTag + " 敌人捏脸未应用 " + identityKey + "：" + e.Message);
                return false;
            }
        }

        private static CustomFaceSettingData Design(CustomFaceSettingData face, Look look)
        {
            face.savedSetting = true;
            face.headSetting.mainColor = ColorOf(look.Feather); face.headSetting.headScaleOffset = look.Head;
            face.headSetting.foreheadHeight = look.Forehead; face.headSetting.foreheadRound = look.Round;
            face.hairID = look.Hair; face.hairInfo.color = ColorOf(look.Accent);
            face.eyeID = look.Eye; face.eyeInfo.color = ColorOf(look.Iris); face.eyeInfo.scale = look.EyeScale;
            face.eyeInfo.distanceAngle = look.EyeDistance; face.eyeInfo.height = 0f; face.eyeInfo.twist = 0f;
            face.eyebrowID = look.Brow; face.eyebrowInfo.color = ColorOf(look.Accent); face.eyebrowInfo.scale = EnemyOutfitKit.BrowScale(look.Brow);
            face.eyebrowInfo.distanceAngle = look.EyeDistance; face.eyebrowInfo.height = .085f; face.eyebrowInfo.twist = look.BrowTwist;
            face.mouthID = look.Mouth; face.mouthInfo.color = ColorOf(look.Beak); face.mouthInfo.scale = look.MouthScale;
            face.mouthInfo.height = -.02f; face.mouthInfo.twist = 0f; face.mouthInfo.leftRightAngle = 0f;
            face.wingInfo.color = ColorOf(look.Accent); face.wingInfo.scale = look.WingScale;
            face.tailInfo.color = ColorOf(look.Accent); face.tailInfo.scale = look.TailScale;
            return face;
        }

        private static void CheckParts(CustomFaceSettingData face)
        {
            CustomFaceData data = Duckov.Utilities.GameplayDataSettings.CustomFaceData;
            if (data == null) throw new InvalidOperationException("Official CustomFaceData missing");
            CheckPart(data.Hairs, face.hairID); CheckPart(data.Eyes, face.eyeID); CheckPart(data.Eyebrows, face.eyebrowID);
            CheckPart(data.Mouths, face.mouthID); CheckPart(data.Tails, face.tailID); CheckPart(data.Wings, face.wingID); CheckPart(data.Foots, face.footID);
        }
        private static void CheckPart(CustomFacePartCollection collection, int id)
        {
            // 官方 GetPartPrefab 找不到 id 会静默返回首项，必须对照实际 id。
            CustomFacePart part = collection == null || collection.totalCount == 0 ? null : collection.GetPartPrefab(id);
            if (part == null || part.id != id) throw new InvalidOperationException("Official face part missing " + id);
        }

        internal static bool Matches(CharacterMainControl character, string identityKey, out string details)
        {
            try
            {
                // 同岗有几张脸时，和其中任意一张逐项对得上就算数；都对不上时报第一张的差别。
                Look[] several = Variants(identityKey);
                if (several == null) return ReadMatch(character, For(identityKey), out details);
                foreach (Look look in several) if (ReadMatch(character, look, out details)) return true;
                return ReadMatch(character, several[0], out details);
            }
            catch (Exception e) { details = "custom_face_read_failed:" + e.Message; return false; }
        }
        private static bool ReadMatch(CharacterMainControl character, Look look, out string details)
        {
            details = "custom_face_missing";
            if (character == null || character.characterModel == null || character.characterModel.CustomFace == null) return false;
            CustomFaceSettingData actual = character.characterModel.CustomFace.ConvertToSaveData();
            CustomFaceSettingData expected = Design(actual, look);
            Vector3 scale = character.characterModel.transform.localScale;
            bool match = Same(actual.headSetting.mainColor, expected.headSetting.mainColor)
                && Close(actual.headSetting.headScaleOffset, look.Head) && Close(actual.headSetting.foreheadHeight, look.Forehead)
                && Close(actual.headSetting.foreheadRound, look.Round) && actual.hairID == look.Hair && Same(actual.hairInfo.color, expected.hairInfo.color)
                && actual.eyeID == look.Eye && SameFeature(actual.eyeInfo, expected.eyeInfo)
                && actual.eyebrowID == look.Brow && SameFeature(actual.eyebrowInfo, expected.eyebrowInfo)
                && actual.mouthID == look.Mouth && SameFeature(actual.mouthInfo, expected.mouthInfo)
                && Same(actual.wingInfo.color, expected.wingInfo.color) && Close(actual.wingInfo.scale, look.WingScale)
                && Same(actual.tailInfo.color, expected.tailInfo.color) && Close(actual.tailInfo.scale, look.TailScale)
                && Close(scale.x, look.Body) && Close(scale.y, look.Body) && Close(scale.z, look.Body);
            details = "profile=" + look.Id + ",match=" + match + ",feather=" + Hex(actual.headSetting.mainColor)
                + ",head=" + F(actual.headSetting.headScaleOffset + 1f) + "/" + F(actual.headSetting.foreheadHeight) + "/" + F(actual.headSetting.foreheadRound)
                + ",eye=" + actual.eyeID + "/" + F(actual.eyeInfo.scale) + "/" + Hex(actual.eyeInfo.color)
                + ",mouth=" + actual.mouthID + "/" + F(actual.mouthInfo.scale) + "/" + F(actual.mouthInfo.twist) + "/" + Hex(actual.mouthInfo.color)
                + ",hair=" + actual.hairID + ",wing=" + Hex(actual.wingInfo.color) + ",body=" + F(scale.x);
            return match;
        }
        private static bool SameFeature(CustomFacePartInfo a, CustomFacePartInfo b)
        { return Same(a.color,b.color) && Close(a.scale,b.scale) && Close(a.height,b.height) && Close(a.twist,b.twist)
            && Close(a.distanceAngle,b.distanceAngle) && Close(a.leftRightAngle,b.leftRightAngle); }
        private static bool Close(float a, float b) { return Math.Abs(a-b) < .001f; }
        private static bool Same(Color a, Color b) { return Close(a.r,b.r) && Close(a.g,b.g) && Close(a.b,b.b) && Close(a.a,b.a); }
        private static Color ColorOf(int rgb) { return new Color(((rgb >> 16) & 255)/255f, ((rgb >> 8) & 255)/255f, (rgb & 255)/255f, 1f); }
        private static string F(float value) { return value.ToString("0.###", CultureInfo.InvariantCulture); }
        private static string Hex(Color color) { return "#" + ((int)Math.Round(color.r*255f)).ToString("X2") + ((int)Math.Round(color.g*255f)).ToString("X2") + ((int)Math.Round(color.b*255f)).ToString("X2"); }
    }
}
