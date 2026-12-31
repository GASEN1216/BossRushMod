// ============================================================================
// MyriadChiefLook.cs - 万间十二位具名头目和鼓手的外观
// ============================================================================
// 头目的底模都是官方 Boss，2026-12-31 前没有换过衣服，场上和图鉴立绘对不上（MY-046）。这里照立绘给每位一张脸、一身衣服和随身件。
// 只换外形：身上随机到的官方帽、甲、背包、面罩、耳机仍在槽里，护甲数值与掉落不变，只关模型。
// 衣帽和随身件来自 myriad_gear 包（tools/myriad_chief_wear.py、myriad_gear.py 建），挂在官方插槽下，跟身体走。
// 手里仍是真枪，随身件挂在身上，抬枪、换弹、出招时不跟着乱晃。只有三更的梆子和更夫一样贴在手边。
// ============================================================================
using System;
using UnityEngine;

namespace BossRush
{
    internal static class MyriadChiefLook
    {
        private const int White = 0xF1E6DC, Beak = 0xE8792F;

        private enum At { Head, Face, Chest, Back, Hand }

        private struct Piece
        {
            internal readonly string Model;
            internal readonly At Site;
            internal readonly Vector3 Position, Turn;
            internal readonly float Size;

            internal Piece(string model, At site, float x = 0, float y = 0, float z = 0,
                float pitch = 0, float yaw = 0, float roll = 0, float size = 1)
            {
                Model = model;
                Site = site;
                Position = new Vector3(x, y, z);
                Turn = new Vector3(pitch, yaw, roll);
                Size = size;
            }
        }

        /// <summary>给具名头目或鼓手换上行头。没换成只记日志，照常参战。别的岗位返回 true，不做事。</summary>
        internal static bool Apply(CharacterMainControl actor, MyriadSlot slot)
        {
            if (slot.Post != MyriadPost.Named && slot.Post != MyriadPost.Drummer) return true;
            if (!actor || !actor.characterModel) return false;
            var model = actor.characterModel;
            try
            {
                BestiaryAppearance.ApplyFace(model, Face(slot));
                Brows(model, slot.Chief);
                MyriadPostLook.Strip(actor);
                var head = model.CustomFace;
                if (head && head.mouthPart.socket) head.mouthPart.socket.gameObject.SetActive(true);
                if (head && head.hairSocket) head.hairSocket.gameObject.SetActive(false);
                foreach (var piece in Kit(slot))
                {
                    var part = MyriadPostLook.Add(actor, Socket(model, piece.Site), piece.Model, piece.Position, piece.Turn);
                    if (piece.Size != 1) part.transform.localScale = Vector3.one * piece.Size;
                }
                if (slot.Chief == MyriadChief.Abacus) MyriadPostLook.Wear(actor, 1251, BestiaryPropSocket.Face, 0);
                if (slot.Chief == MyriadChief.NightWatch) MyriadPostLook.HipLamp(actor);
                return true;
            }
            catch (Exception e)
            {
                ModBehaviour.CriticalLog("myriad-look-" + slot.NameKey, "[Myriad] " + slot.NameKey + " " + e.Message);
                return false;
            }
            finally { model.SyncHiddenToMainCharacter(); }
        }

        private static Transform Socket(CharacterModel model, At site)
        {
            var socket = site == At.Head ? model.HelmatSocket : site == At.Face ? model.FaceMaskSocket :
                site == At.Back ? model.BackpackSocket :
                site == At.Hand ? model.RightHandSocket : model.ArmorSocket;
            if (!socket) throw new InvalidOperationException("socket " + site);
            return socket;
        }

        // 立绘里除了掌鼓人那对愁眉，个个是压着眼睛的平眉。
        private static void Brows(CharacterModel model, MyriadChief chief)
        {
            if (chief == MyriadChief.Drum) MyriadPostLook.Settle(model, 0x77757A, 16);
            else MyriadPostLook.Settle(model, 0xC2B3A4, -12);
        }

        private static BestiaryFaceLook Face(MyriadSlot slot)
        {
            // 门神的盔檐压着眉骨，画了眉会从铁皮里穿出来。
            return new BestiaryFaceLook(0, 1, slot.Chief == MyriadChief.Gates ? 0 : 3, 2, White, White, Beak, 0f, .92f, 1.12f);
        }

        private static Piece[] Kit(MyriadSlot slot)
        {
            if (slot.Post == MyriadPost.Drummer) return new[] { new Piece("DrummerVest", At.Chest), new Piece("RedBand", At.Head) };
            switch (slot.Chief)
            {
                // 掌鼓人：藏青旧褂，腰上四十七块门牌。鼓槌只在出招时拿到手里（MyriadAnimation）。
                case MyriadChief.Drum: return new[] { new Piece("DrumCoat", At.Chest),
                    new Piece("FortySevenTags", At.Chest, 0, -.095f, .02f, size: 1.16f) };
                // 照影：青绿长衫，铜镜遮半张脸，胁下夹着换位鼓。
                case MyriadChief.Mirror: return new[] { new Piece("MirrorRobe", At.Chest), new Piece("MirrorMask", At.Face, -.01f, 0, -.03f),
                    new Piece("SwapDrum", At.Chest, -.31f, -.07f, .20f, 0, -34) };
                // 影班主：纸衣黑圆帽，背后插一对皮影签子。
                case MyriadChief.Shadow: return new[] { new Piece("PaperCoat", At.Chest), new Piece("OperaHat", At.Head),
                    new Piece("ShadowWing", At.Back, -.10f, -.09f, -.15f, 0, 180, 12) };
                // 百斗先生：瓜皮帽、灰绿短褂，背着百斗匣。
                case MyriadChief.Drawers: return new[] { new Piece("DrawersCoat", At.Chest), new Piece("Skullcap", At.Head),
                    new Piece("HundredDrawers", At.Back) };
                // 梁上客：红腰带上挂一盏宫灯，倒挂时灯跟着人翻。
                case MyriadChief.Beam: return new[] { new Piece("BeamCoat", At.Chest), new Piece("HexLantern", At.Chest, -.44f, -.06f, .10f) };
                // 门神：两位同一身甲，各扛一扇门，都在左侧，右手留给枪。
                case MyriadChief.Gates: return new[] { new Piece("GateArmor", At.Chest), new Piece("StuddedHelm_Helmet", At.Head, 0, .02f),
                    new Piece("GateShield", At.Chest, -.21f, -.12f, .24f, 0, -16) };
                // 三更：檐铃挂在耳边，右手梆子，左腰一盏灯。
                case MyriadChief.NightWatch: return new[] { new Piece("WatchCoat", At.Chest), new Piece("EaveBell", At.Head),
                    new Piece("Clapper", At.Hand, 0, 0, 0, -60) };
                // 滚地灯：白头巾、赭黄围裙，背着带轮的大灯笼。
                case MyriadChief.Lanterns: return new[] { new Piece("LanternApron", At.Chest), new Piece("WhiteBand", At.Head),
                    new Piece("LanternFrame", At.Back) };
                // 铁算盘：墨绿长衫、圆框眼镜，算盘抱在身前。
                case MyriadChief.Abacus: return new[] { new Piece("AccountGown", At.Chest), new Piece("Abacus", At.Chest, 0, -.06f, .37f, 0, 0, -14) };
                // 背枪客：绗缝棉袄，绕梁斜在背上。
                case MyriadChief.BackGunner: return new[] { new Piece("GunnerCoat", At.Chest), new Piece("BackRack", At.Back, 0, 0, -.055f) };
                // 弹线的：溅满墨点的围裙，墨斗挂右腰。
                case MyriadChief.InkLine: return new[] { new Piece("InkApron", At.Chest), new Piece("NavyWrap", At.Head),
                    new Piece("InkLine", At.Chest, .37f, -.17f, .10f) };
                // 牵木头的：绛紫袍，线板横在左肩，底下吊三个小脸。
                case MyriadChief.Strings: return new[] { new Piece("StringGown", At.Chest), new Piece("ThreadPin", At.Head),
                    new Piece("StringBoard", At.Chest, -.40f, .20f, .16f, 0, -20) };
                default: throw new ArgumentOutOfRangeException(nameof(slot));
            }
        }
    }
}
