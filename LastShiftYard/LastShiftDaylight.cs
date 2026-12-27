using System;
using SodaCraft;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 编组站晴天三个时段的光（2026-12-24）。天气副本从出发地克隆：剪票口进来的是仓库区那一套，快速出发从基地进来的是地堡室内那一套——
    /// 后者晴天正午也像深夜。先照其它 Mod 地图把室内 Volume 换成官方户外的；基地里没加载晴天黄昏和夜里那两份，换上来的是雨天的，
    /// 描边、灯色、阴影软硬和夜间视野都跟着雨天走。所以两条路的晴天再统一成同一份站场光：
    /// 白天是仓库区原来的上午，黄昏低斜的橙光配淡紫的远雾，夜里冷月光压着暖工灯。
    /// 太阳、三色天光和雾是站场自己定的；描边、灯色、视野迷雾颜色与夜间视野系数一律抄仓库区那套官方晴天，不另定数值。雨、阴、暴风照官方。
    /// </summary>
    internal sealed class LastShiftDaylight : IDisposable
    {
        private readonly RaidClearSky sky = new RaidClearSky(TryLook);

        /// <summary>租约克隆好天气副本之后调用一次；每一项怎么覆盖见 <see cref="RaidClearSky"/>。</summary>
        internal void Apply(TimeOfDayConfig clone)
        {
            sky.Apply(clone);
        }

        public void Dispose()
        {
            sky.Dispose();
        }

        private static bool TryLook(TimePhaseTags time, out RaidClearSky.Look look)
        {
            switch (time)
            {
                case TimePhaseTags.day:
                    look = new RaidClearSky.Look
                    {
                        Sun = new Color(1f, 0.902f, 0.797f), Intensity = 2.5f, Rotation = new Vector3(59f, 121f, 0f),
                        Sky = new Color(0.682f, 0.768f, 0.887f), Equator = new Color(0.887f, 0.774f, 0.749f), Ground = new Color(0.679f, 0.395f, 0.266f),
                        Fog = new Color(0.469f, 1.027f, 1.442f, 1f), Glow = new Color(4.382f, 3.404f, 2.914f, 1f), FogRange = new Vector2(41f, 86.84f),
                        Unseen = new Color(0.333f, 0.352f, 0.377f, 0.788f), LampTint = Color.white, Edge = new Color(1.498f, 1.364f, 1.364f), EdgeFrom = new Vector2(-1f, 1f),
                        GlowPoint = new Vector2(-2.63f, 1.23f), GlowPower = 2f, GlowGain = 0.1139f, Sight = Vector3.one,
                    };
                    return true;
                case TimePhaseTags.dawn:
                    look = new RaidClearSky.Look
                    {
                        Sun = new Color(1f, 0.70f, 0.42f), Intensity = 3.3f, Rotation = new Vector3(28f, 128f, 0f),
                        Sky = new Color(0.58f, 0.62f, 0.78f), Equator = new Color(0.92f, 0.68f, 0.56f), Ground = new Color(0.52f, 0.32f, 0.25f),
                        Fog = new Color(0.62f, 0.56f, 0.78f, 0.7f), Glow = new Color(4.6f, 2.5f, 1.3f, 0.6f), FogRange = new Vector2(42f, 92f),
                        Unseen = new Color(0.453f, 0.266f, 0.207f, 0.835f), LampTint = new Color(0.941f, 0.522f, 0.306f), Edge = new Color(2.455f, 0.821f, 0.058f), EdgeFrom = new Vector2(-0.5f, 1f),
                        GlowPoint = new Vector2(-1.54f, 2.25f), GlowPower = 1f, GlowGain = 0.001f, Sight = Vector3.one,
                    };
                    return true;
                case TimePhaseTags.night:
                    look = new RaidClearSky.Look
                    {
                        Sun = new Color(0.42f, 0.55f, 0.86f), Intensity = 1.35f, Rotation = new Vector3(52f, 140f, 0f),
                        Sky = new Color(0.29f, 0.37f, 0.52f), Equator = new Color(0.52f, 0.58f, 0.70f), Ground = new Color(0.17f, 0.20f, 0.27f),
                        Fog = new Color(0.22f, 0.33f, 0.46f, 0.65f), Glow = new Color(0.36f, 0.50f, 0.70f, 0.65f), FogRange = new Vector2(43f, 88f),
                        Unseen = new Color(0f, 0.063f, 0.208f), LampTint = new Color(0.206f, 0.391f, 0.632f), Edge = new Color(0.554f, 1.758f, 3.358f), EdgeFrom = new Vector2(0f, 1f),
                        GlowPoint = new Vector2(0.20f, 2.41f), GlowPower = 0.84f, GlowGain = 0.1697f, Sight = new Vector3(0.4f, 0.4f, 0.5f),
                    };
                    return true;
                default:
                    look = default(RaidClearSky.Look);
                    return false;
            }
        }
    }
}
