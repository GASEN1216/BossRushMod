// ============================================================================
// MoonwatchChiefLook.cs - 望月川十五位具名头目的常驻外观
// ============================================================================
// 跟脚、爆破手、锯工、哨子、飞猫、朝奉、布线师傅、大巴司机、塔哨、信号员的底模都是官方拾荒者，此前没有专属衣服，
//   在场上和路边杂兵一个样，图鉴立绘也对不上（2026-12-24）。这里照立绘给每位一身行头、一张脸和随身家伙。
// 只换外形：官方帽甲借网格（BestiaryPropSource.Wear），背上、腰间挂望月川道具和收集品的陈列模型。
//   身上随机到的官方帽、甲、背包仍在槽里，护甲数值与掉落不变，只关模型；面罩和耳机两个槽清空
//   （防毒面具一类会把喙藏掉，耳机和头盔挂在同一处，会叠在借来的帽子上；末班、潮闸镇也是这样清的）。
// 另外五位（白头翁、套索、坐地虎、金喇叭、望舒）有专属衣服，走 MoonwatchModels.Dress，这里只给脸和羽色、关掉随机头盔的外观：
//   原来衣服上面露着的还是拾荒者那张默认蓝脸。卫队长是官方卫队底模，不在这里。
// 插槽与头身尺寸见 Bestiary/BestiaryCatalogProps.cs；数值离线照官方模型网格拼图核过。
// 锯子、三脚架出招时会拿到手里（MoonwatchShow.HandProp），那几秒背上那件先收起，见 Unsling。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal static class MoonwatchChiefLook
    {
        private static readonly string[] Markers =
            { "genjiao", "baopo", "jugong", "shaozi", "feimao", "chaofeng", "buxian", "dabasiji", "tashao", "xinhao" };
        private const int Orange = 0xE07A35;

        private static readonly string[] Outfits =
            { "mw_baitouweng_outfit", "mw_lasso_outfit", "mw_zuodihu_outfit", "mw_jinlaba_outfit", "mw_wangshu_outfit" };

        /// <summary>读条时把随身件和五件专属衣服的模型读进来，免得出击中头目现身那一帧读盘。先 <see cref="BestiaryBodyAssets.Hold"/>。</summary>
        internal static void Preload()
        {
            foreach (string marker in Markers) BestiaryProps.Preload(Kit(marker));
            foreach (string outfit in Outfits)
                BestiaryProps.Preload(new[] { Tool(outfit, BestiaryPropSocket.Chest, 1f, Vector3.zero, Vector3.zero) });
        }

        /// <summary>给具名头目换上行头和脸。卫队长不归这里；哪一件没挂上只记日志，头目照常参战。</summary>
        internal static void Apply(CharacterMainControl actor, string marker)
        {
            BestiaryFaceLook face = Face(marker);
            if (face == null || !actor || !actor.characterModel) return;
            BestiaryPropLook[] kit = Kit(marker);
            try { EnemyOutfitKit.Equip(actor, "FaceMask", 0); }
            catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] 头目面罩没摘下 " + marker + " " + e.Message); }
            try { EnemyOutfitKit.Equip(actor, "Headset", 0); }
            catch (Exception e) { ModBehaviour.DevLog("[Moonwatch] 头目耳机没摘下 " + marker + " " + e.Message); }
            BestiaryProps.HideOfficial(actor, BestiaryPropSocket.Head);
            if (kit != null)
            {
                BestiaryProps.HideOfficial(actor, BestiaryPropSocket.Chest);
                BestiaryProps.HideOfficial(actor, BestiaryPropSocket.Back);
                BestiaryProps.AttachAll(actor, "moonwatch-" + marker, kit);
            }
            try { BestiaryAppearance.ApplyFace(actor.characterModel, face); }
            catch (Exception e) { ModBehaviour.CriticalLog("moonwatch-face-" + marker, "[Moonwatch] 头目的脸没换上 " + marker + "：" + e.Message); }
            // 头盔还在槽里，官方就把头发一起收着（没写 ShowHair 的头盔都这样），有几顶连嘴也收；它的模型上面已经关了，都放出来。
            CustomFaceInstance head = actor.characterModel.CustomFace;
            if (face.Hair > 0 && head && head.hairSocket) head.hairSocket.gameObject.SetActive(true);
            if (head && head.mouthPart.socket) head.mouthPart.socket.gameObject.SetActive(true);
        }

        /// <summary>这件家伙拿到手里了：背上那件收起 seconds 秒。没背着就什么也不做。</summary>
        internal static void Unsling(CharacterMainControl actor, string model, float seconds)
        {
            Transform back = actor ? BestiaryProps.Socket(actor.characterModel, BestiaryPropSocket.Back) : null;
            Transform slung = back ? back.Find(BestiaryProps.InstancePrefix + model) : null;
            if (!slung || slung.childCount == 0) return;
            var sling = slung.GetComponent<MoonwatchSling>();
            if (!sling) sling = slung.gameObject.AddComponent<MoonwatchSling>();
            sling.Away(seconds);
        }

        private static BestiaryPropLook Wear(int typeId, BestiaryPropSocket at, float lift = 0f)
        {
            return BestiaryProps.Worn(BestiaryPropSource.Wear, typeId.ToString(System.Globalization.CultureInfo.InvariantCulture), at, 1f,
                new Vector3(0f, lift, 0f), Vector3.zero);
        }

        private static BestiaryPropLook Tool(string model, BestiaryPropSocket at, float size, Vector3 position, Vector3 rotation)
        {
            return BestiaryProps.Worn(BestiaryPropSource.Moonwatch, model, at, size, position, rotation);
        }

        private static BestiaryPropLook Piece(string model, BestiaryPropSocket at, float size, Vector3 position, Vector3 rotation)
        {
            return BestiaryProps.Worn(BestiaryPropSource.Collectible, model, at, size, position, rotation);
        }

        private static BestiaryPropLook[] Kit(string marker)
        {
            const BestiaryPropSocket Head = BestiaryPropSocket.Head, Face = BestiaryPropSocket.Face,
                Chest = BestiaryPropSocket.Chest, Back = BestiaryPropSocket.Back;
            switch (marker)
            {
                // 跟脚：光头、防弹背心，背后别着那双踩灰的布底鞋。
                case "genjiao": return new[] { Wear(33, Chest),
                    Tool("mw_ash_treads", Back, .46f, new Vector3(0f, -.34f, -.29f), new Vector3(0f, 180f, 0f)) };
                // 爆破手：黄安全盔、棉大衣，背上一捆、腰里一捆。
                case "baopo": return new[] { Wear(41, Head), Wear(1307, Chest),
                    Tool("mw_dynamite_bundle", Back, .5f, new Vector3(0f, -.12f, -.33f), new Vector3(0f, 0f, 90f)),
                    Tool("mw_dynamite_bundle", Chest, .24f, new Vector3(.36f, -.22f, .05f), new Vector3(0f, 90f, 0f)) };
                // 锯工：绿钢盔、林工马甲，双人锯斜背在身后。
                case "jugong": return new[] { Wear(42, Head), Wear(1139, Chest),
                    Tool("mw_two_man_saw", Back, 1.2f, new Vector3(0f, -.12f, -.27f), new Vector3(0f, 180f, -14f)) };
                // 哨子：毛线帽、迷彩马甲，骨哨挂在胸前。
                case "shaozi": return new[] { Wear(1312, Head), Wear(1142, Chest),
                    Tool("mw_bone_whistle", Chest, .24f, new Vector3(0f, -.02f, .36f), new Vector3(0f, 90f, -20f)) };
                // 飞猫：官方那顶黑猫头套，一身黑。
                case "feimao": return new[] { Wear(1368, Head), Wear(33, Chest) };
                // 朝奉：圆框眼镜架在眼睛上，背一把算盘、腰里一只老秤砣。
                case "chaofeng": return new[] { Wear(1251, Face, .1f), Wear(33, Chest),
                    Piece("mw_abacus", Back, .56f, new Vector3(0f, .02f, -.3f), new Vector3(90f, 0f, 0f)),
                    Piece("wh_antique_weight", Chest, .24f, new Vector3(.37f, -.24f, .04f), Vector3.zero) };
                // 布线师傅：橙安全盔、工具马甲，背着红外对射的三脚架。
                case "buxian": return new[] { Wear(1144, Head), Wear(2, Chest),
                    Tool("mw_ir_tripod_emitter", Back, .86f, new Vector3(0f, -.42f, -.33f), new Vector3(0f, 180f, -14f)) };
                // 大巴司机：鸭舌帽、工作服，胸前门禁卡、腰里一沓通勤票。
                case "dabasiji": return new[] { Wear(1136, Head), Wear(1079, Chest),
                    Piece("mw_access_card", Chest, .2f, new Vector3(0f, -.05f, .31f), new Vector3(0f, 90f, 90f)),
                    Piece("mw_commuter_ticket", Chest, .26f, new Vector3(.36f, -.24f, .05f), new Vector3(0f, 90f, 0f)) };
                // 塔哨：黑盔黑甲。
                case "tashao": return new[] { Wear(43, Head), Wear(1367, Chest) };
                // 信号员：耳机、防弹背心，背上一架风速仪。
                case "xinhao": return new[] { Wear(679, Head), Wear(33, Chest),
                    Piece("storm_anemometer", Back, .46f, new Vector3(.1f, .06f, -.28f), new Vector3(0f, 20f, 0f)) };
                default: return null;
            }
        }

        // 立绘的共同长相：平板重眉压着眼睛、橙扁嘴。发、眼、眉、嘴只用自然的几款官方部件（守卫 MapEnemyVarietyGuard）。
        private static BestiaryFaceLook Face(string marker)
        {
            switch (marker)
            {
                case "genjiao": return new BestiaryFaceLook(0, 1, 2, 2, 0xA8A196, 0x8C857A, Orange, .04f, 1f, 1.12f);
                case "baopo": return new BestiaryFaceLook(0, 1, 2, 2, 0xBDB3A8, 0x8E857A, Orange, .04f, 1f, 1.12f);
                case "jugong": return new BestiaryFaceLook(0, 2, 2, 2, 0xD9C4A9, 0xA98F72, Orange, 0f, 1.05f, 1.5f);
                case "shaozi": return new BestiaryFaceLook(0, 1, 2, 2, 0xD8C6AE, 0xA8927A, Orange, .03f, 1f, 1.1f);
                case "feimao": return new BestiaryFaceLook(0, 7, 2, 2, 0x3A3840, 0x2A2830, Orange, .05f, .98f, 1.12f);
                case "chaofeng": return new BestiaryFaceLook(1, 1, 2, 2, 0xEAD2B6, 0xC3A78A, Orange, .03f, 1f, 1.1f);
                case "buxian": return new BestiaryFaceLook(0, 1, 2, 2, 0xE6D0B5, 0xB49A7E, Orange, .02f, 1f, 1.12f);
                case "dabasiji": return new BestiaryFaceLook(0, 2, 4, 2, 0xEBD5BA, 0xC0A184, Orange, .03f, 1f, 1.55f);
                case "tashao": return new BestiaryFaceLook(0, 1, 2, 2, 0xB3B0B8, 0x86838C, Orange, 0f, 1f, 1.1f);
                case "xinhao": return new BestiaryFaceLook(1, 1, 2, 2, 0xB9B5BC, 0x918D97, Orange, .02f, 1f, 1.12f);
                // 有专属衣服的五位。
                case "baitouweng": return new BestiaryFaceLook(0, 1, 2, 2, 0xE4DED3, 0xC9C1B4, Orange, .03f, 1f, 1.12f);
                case "taosuo": return new BestiaryFaceLook(1, 1, 2, 2, 0xC98F55, 0x8E5E33, Orange, .02f, 1f, 1.12f);
                case "zuodihu": return new BestiaryFaceLook(0, 2, 2, 2, 0xE6C9AC, 0xF0E0CC, Orange, .1f, 1f, 1.5f);
                case "jinlaba": return new BestiaryFaceLook(1, 1, 1, 2, 0xEFD3B4, 0xF6E9D8, Orange, .05f, 1.05f, 1.12f);
                case "wangshu": return new BestiaryFaceLook(1, 1, 2, 2, 0xC4C6CE, 0xA3A6B2, Orange, 0f, 1f, 1.12f);
                default: return null;
            }
        }
    }

    /// <summary>背上的家伙：拿到手里的那几秒收起来，到点放回。只在收起期间跑 Update。</summary>
    internal sealed class MoonwatchSling : MonoBehaviour
    {
        private float until;

        internal void Away(float seconds)
        {
            until = Time.time + seconds;
            transform.GetChild(0).gameObject.SetActive(false);
            enabled = true;
        }

        private void Update()
        {
            if (Time.time < until) return;
            transform.GetChild(0).gameObject.SetActive(true);
            enabled = false;
        }
    }
}
