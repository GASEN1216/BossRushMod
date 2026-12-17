// ============================================================================
// PetNestUISoulFeed.cs - 伙伴页「献魂」：落档与魂火演出
// ============================================================================
// 2026-11-24 玩家许愿第 5 项；2026-12-03 改成属性卡里的一格，花多少写在格子上，点了就献，不再弹确认。
// 演出（水墨东方）：几缕魂火从立绘脚下升起，绕身三圈没入；随后外散一圈金环与一圈余烬环，响一声磬，
// 右下角落一枚朱印「Lv.N」，停一会儿淡去。演出挂在立绘节点下，换一只崽、关面板就随它一起销毁。
// ============================================================================

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    internal sealed partial class PetNestUI
    {
        private void FeedSouls(string petId)
        {
            string reason;
            bool ok = PetNestService.TryFeedSouls(petId, out reason);
            ReportAction(ok, reason, null);
            PetNestPetRecord pet = PetNestService.TryGetPet(petId);
            if (ok && pet != null)
            {
                // 正跟着你的那只立刻换上新等级的血量、伤害与体型（同击杀升级的接法）
                try { PetNestCompanionRuntime.RefreshProgression(pet); }
                catch (Exception e) { ModBehaviour.DevLog("[PetNest] 献魂升级表现刷新失败: " + e.Message); }
                if (_stagePortrait != null) PetNestSoulFeedFx.Play(_stagePortrait, StagePortraitSize * 0.72f, pet.level);
            }
            Refresh();
        }
    }

    /// <summary>魂火演出：只做表现，挂在调用方给的界面节点下，节点销毁演出就停。</summary>
    internal static class PetNestSoulFeedFx
    {
        private const int MoteCount = 5;
        private const float MoteSeconds = 1.1f;
        private const float MoteStagger = 0.09f;
        /// <summary>绕圈的纵向压扁比：立绘中心离视口顶边只有半个立绘高，圈不能竖着画满。</summary>
        private const float OrbitSquash = 0.42f;
        private static readonly Color SoulFire = new Color(1f, 0.78f, 0.45f, 1f);
        private static readonly Color SoulCore = new Color(1f, 0.96f, 0.84f, 1f);

        /// <summary>在 <paramref name="portrait"/> 中心播一次魂火入体 + 升级落印。</summary>
        internal static void Play(RectTransform portrait, float portraitSize, int level)
        {
            if (portrait == null) return;
            GameObject root = ZombieModeUIHelper.CreateRect("SoulFeedFx", portrait, new Vector2(0.5f, 0.5f), Vector2.zero);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchoredPosition = Vector2.zero;
            rootRect.SetAsLastSibling();
            Vector2 center = Vector2.zero;
            BossRushInkMotion motion = BossRushInkMotion.For(root);
            BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxSoulRise);

            System.Random random = new System.Random();
            float radius = portraitSize * 0.62f;
            for (int i = 0; i < MoteCount; i++)
            {
                float size = 16f + 6f * (float)random.NextDouble();
                Image mote = CreateGlow(rootRect, "Mote" + i, size, i % 2 == 0 ? SoulFire : SoulCore);
                RectTransform moteRect = mote.rectTransform;
                // 从立绘下方升起：起点在正下方一段弧上，先往上浮、同时绕三圈收进立绘中心
                float startAngle = -Mathf.PI * 0.5f + ((float)random.NextDouble() - 0.5f) * 1.6f;
                float startRadius = radius * (1.35f + 0.25f * (float)random.NextDouble());
                float rise = portraitSize * (0.55f + 0.2f * (float)random.NextDouble());
                float delay = i * MoteStagger;
                motion.Add(delay, MoteSeconds, false, t =>
                {
                    if (moteRect == null) return;
                    float angle = startAngle + t * Mathf.PI * 6f;
                    float r = startRadius * Mathf.Pow(1f - t, 0.8f);
                    float lift = (1f - t) * (1f - t) * (1f - t) * rise;
                    moteRect.anchoredPosition = center + new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r * OrbitSquash - lift);
                    float alpha = Mathf.Min(1f, t * 5f) * (t > 0.85f ? (1f - t) / 0.15f : 1f);
                    Color c = mote.color;
                    c.a = alpha;
                    mote.color = c;
                    moteRect.localScale = Vector3.one * Mathf.Lerp(1f, 0.55f, t);
                }, () => { if (mote != null) UnityEngine.Object.Destroy(mote.gameObject); });
            }

            float bloomAt = (MoteCount - 1) * MoteStagger + MoteSeconds;
            Image flash = CreateGlow(rootRect, "Bloom", portraitSize * 1.2f, SoulFire);
            flash.rectTransform.anchoredPosition = center;
            Color flashColor = flash.color;
            flashColor.a = 0f;
            flash.color = flashColor;
            motion.Add(bloomAt, 0.8f, true, t =>
            {
                if (flash == null) return;
                Color c = flash.color;
                c.a = 0.55f * (1f - t);
                flash.color = c;
                flash.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.15f, t);
            }, () =>
            {
                if (flash != null) UnityEngine.Object.Destroy(flash.gameObject);
            });
            motion.Add(bloomAt, 0.01f, true, t => { }, () =>
            {
                if (rootRect == null) return;
                // 环长到比立绘大一圈就淡尽：再大顶上会被滚动视口裁掉
                BossRushInkSkin.SpawnRing(rootRect, center, portraitSize * 0.95f, BossRushUIColors.Accent, 0.85f, 1.45f, 0.75f);
                BossRushInkSkin.SpawnRing(rootRect, center, portraitSize * 0.7f, BossRushInkColors.Ember, 0.5f, 1.5f, 0.55f);
                BossRushInkSkin.PlaySfx(BossRushInkSkin.SfxChimeStone);
                StampLevelSeal(rootRect, center + new Vector2(portraitSize * 0.40f, -portraitSize * 0.36f), level);
            });
            motion.Add(bloomAt + 3.2f, 0.01f, true, t => { }, () =>
            {
                if (root != null) UnityEngine.Object.Destroy(root);
            });
        }

        /// <summary>朱印「Lv.N」：落印后停 1.6 秒再淡去。</summary>
        private static void StampLevelSeal(RectTransform parent, Vector2 position, int level)
        {
            RectTransform seal = BossRushInkSkin.CreateSeal(parent, string.Empty, 52f);
            seal.anchoredPosition = position;
            seal.localRotation = Quaternion.Euler(0f, 0f, -6f);
            TextMeshProUGUI label = ZombieModeUIHelper.CreateText("Level", seal, "Lv." + level, 17f,
                Vector2.zero, new Vector2(48f, 30f), TextAlignmentOptions.Center, BossRushUIColors.TextOnAccent);
            label.fontStyle = FontStyles.Bold;
            label.enableWordWrapping = false;
            BossRushUI.ApplyGameFont(label);
            BossRushInkSkin.StampSeal(seal, null, 0f);
            CanvasGroup group = seal.GetComponent<CanvasGroup>();
            BossRushInkMotion.For(seal.gameObject).Add(1.8f, 0.6f, false, t =>
            {
                if (group != null) group.alpha = 1f - t;
            });
        }

        private static Image CreateGlow(RectTransform parent, string name, float size, Color color)
        {
            GameObject glow = ZombieModeUIHelper.CreateRect(name, parent, new Vector2(0.5f, 0.5f), new Vector2(size, size));
            Image image = glow.AddComponent<Image>();
            image.sprite = BossRushInkSkin.GetGlowSprite();
            image.raycastTarget = false;
            image.color = new Color(color.r, color.g, color.b, 0f);
            return image;
        }
    }
}
