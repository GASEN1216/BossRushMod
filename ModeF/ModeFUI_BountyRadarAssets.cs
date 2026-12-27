using System;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class ModeFRuntimeModule
    {
        private static Sprite GetModeFBountyRadarRegularSprite()
        {
            if (modeFBountyRadarRegularSprite == null)
            {
                modeFBountyRadarRegularSprite = LoadModeFBountyRadarSprite(MODEF_BOUNTY_RADAR_REGULAR_SPRITE_PATH);
                if (modeFBountyRadarRegularSprite == null)
                {
                    // 找不到贴图时的程序化兜底也走 token（B-31）：普通悬赏 DangerText、榜首 WarningText。
                    modeFBountyRadarRegularSprite = CreateModeFBountyRadarSprite(
                        new Color(BossRushHudColors.DangerText.r, BossRushHudColors.DangerText.g, BossRushHudColors.DangerText.b, 0.18f),
                        new Color(BossRushHudColors.DangerText.r, BossRushHudColors.DangerText.g, BossRushHudColors.DangerText.b, 0.95f),
                        0.22f,
                        0.40f);
                }
            }

            return modeFBountyRadarRegularSprite;
        }

        private static Sprite GetModeFBountyRadarLeaderSprite()
        {
            if (modeFBountyRadarLeaderSprite == null)
            {
                modeFBountyRadarLeaderSprite = LoadModeFBountyRadarSprite(MODEF_BOUNTY_RADAR_LEADER_SPRITE_PATH);
                if (modeFBountyRadarLeaderSprite == null)
                {
                    modeFBountyRadarLeaderSprite = CreateModeFBountyRadarSprite(
                        new Color(BossRushHudColors.WarningText.r, BossRushHudColors.WarningText.g, BossRushHudColors.WarningText.b, 0.20f),
                        BossRushHudColors.WarningText,
                        0.18f,
                        0.44f);
                }
            }

            return modeFBountyRadarLeaderSprite;
        }

        private static Sprite GetModeFBountyRadarGuideSprite()
        {
            if (modeFBountyRadarGuideSprite == null)
            {
                modeFBountyRadarGuideSprite = CreateModeFBountyRadarSprite(
                    new Color(1f, 1f, 1f, 0f),
                    new Color(1f, 1f, 1f, 0.20f),
                    0.47f,
                    0.50f);
            }

            return modeFBountyRadarGuideSprite;
        }

        private static Sprite GetModeFBountyRadarArrowSprite()
        {
            if (modeFBountyRadarArrowSprite != null)
            {
                return modeFBountyRadarArrowSprite;
            }

            const int width = 32;
            const int height = 24;
            Texture2D texture = new Texture2D(width, height, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            Color clear = new Color(0f, 0f, 0f, 0f);
            for (int y = 0; y < height; y++)
            {
                float normalizedY = y / (height - 1f);
                float allowedHalfWidth = (1f - normalizedY) * (width - 2f) * 0.5f;
                for (int x = 0; x < width; x++)
                {
                    float offset = Mathf.Abs(x - (width - 1f) * 0.5f);
                    texture.SetPixel(x, y, offset <= allowedHalfWidth ? Color.white : clear);
                }
            }

            texture.Apply();
            modeFBountyRadarArrowSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                texture.width);
            return modeFBountyRadarArrowSprite;
        }

        private static Sprite CreateModeFBountyRadarSprite(Color fillColor, Color ringColor, float fillRadius, float ringRadius)
        {
            const int textureSize = 128;
            Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.ARGB32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;

            float halfSize = (textureSize - 1) * 0.5f;
            Color clear = new Color(0f, 0f, 0f, 0f);
            Color[] row = new Color[textureSize];
            for (int y = 0; y < textureSize; y++)
            {
                float normalizedY = (y - halfSize) / halfSize;
                for (int x = 0; x < textureSize; x++)
                {
                    float normalizedX = (x - halfSize) / halfSize;
                    float distance = Mathf.Sqrt(normalizedX * normalizedX + normalizedY * normalizedY);

                    Color pixel = clear;
                    if (distance <= ringRadius)
                    {
                        if (distance <= fillRadius)
                        {
                            pixel = fillColor;
                        }
                        else
                        {
                            float ringBlend = Mathf.InverseLerp(fillRadius, ringRadius, distance);
                            pixel = Color.Lerp(fillColor, ringColor, Mathf.Clamp01(ringBlend));
                        }
                    }

                    row[x] = pixel;
                }
                texture.SetPixels(0, y, textureSize, 1, row);
            }

            texture.Apply();
            return Sprite.Create(
                texture,
                new Rect(0f, 0f, texture.width, texture.height),
                new Vector2(0.5f, 0.5f),
                texture.width);
        }

        /// <summary>借自 ModSprites（生产图标包优先，Dev 或缺包读散图）；取不到时调用方画程序化兜底。</summary>
        private static Sprite LoadModeFBountyRadarSprite(string relativePath)
        {
            Sprite sprite = ModSprites.Get(relativePath);
            if (sprite != null)
            {
                ModBehaviour.DevLog("[ModeF] 已加载悬赏雷达贴图: " + relativePath);
            }
            return sprite;
        }
    }
}
