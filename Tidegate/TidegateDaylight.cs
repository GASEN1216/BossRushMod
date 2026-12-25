using SodaCraft;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇晴天黄昏与夜里的光（2026-12-24）。从基地竹筏出发时，官方晴天黄昏、晴夜两份 Volume 没有加载，换上来的是雨天那份：
    /// 傍晚灰蒙蒙，看不出太阳要落。白天那份基地里有，照官方不动；雨、阴、暴风也照官方。
    /// 太阳、三色天光和雾是这张图定的，其余抄官方晴天同一时段；每一项怎么覆盖见 <see cref="RaidClearSky"/>。
    /// 镜头只看得到房子的南面和东面，官方黄昏的太阳在西北，看得见的墙全背光；这里挪到正西略偏南，影子横着拉长，正面墙擦上一层暖光。
    /// </summary>
    internal static class TidegateDaylight
    {
        internal static bool TryLook(TimePhaseTags time, out RaidClearSky.Look look)
        {
            switch (time)
            {
                case TimePhaseTags.dawn: // 官方管这一段叫 dawn，其实是傍晚
                    look = new RaidClearSky.Look
                    {
                        Sun = new Color(1f, 0.69f, 0.425f), Intensity = 3.1f, Rotation = new Vector3(28f, 74f, 0f),
                        Sky = new Color(0.61f, 0.62f, 0.79f), Equator = new Color(0.89f, 0.67f, 0.58f), Ground = new Color(0.49f, 0.325f, 0.26f),
                        Fog = new Color(0.72f, 0.55f, 0.68f, 0.7f), Glow = new Color(4.7f, 2.5f, 1.25f, 0.65f), FogRange = new Vector2(44f, 96f),
                        Unseen = new Color(0.453f, 0.266f, 0.207f, 0.835f), LampTint = new Color(0.941f, 0.522f, 0.306f), Edge = new Color(2.455f, 0.821f, 0.058f), EdgeFrom = new Vector2(-0.5f, 1f),
                        GlowPoint = new Vector2(-1.54f, 2.25f), GlowPower = 1f, GlowGain = 0.001f, Sight = Vector3.one,
                    };
                    return true;
                case TimePhaseTags.night:
                    look = new RaidClearSky.Look
                    {
                        Sun = new Color(0.50f, 0.66f, 0.92f), Intensity = 1.4f, Rotation = new Vector3(47f, 132f, 0f),
                        Sky = new Color(0.34f, 0.44f, 0.60f), Equator = new Color(0.48f, 0.57f, 0.70f), Ground = new Color(0.13f, 0.17f, 0.25f),
                        Fog = new Color(0.10f, 0.19f, 0.28f, 0.75f), Glow = new Color(0.30f, 0.80f, 1.20f, 0.8f), FogRange = new Vector2(42f, 88f),
                        Unseen = new Color(0f, 0.063f, 0.208f), LampTint = new Color(0.206f, 0.391f, 0.632f), Edge = new Color(0.554f, 1.758f, 3.358f), EdgeFrom = new Vector2(0f, 1f),
                        GlowPoint = new Vector2(0.20f, 2.41f), GlowPower = 0.84f, GlowGain = 0.17f, Sight = new Vector3(0.4f, 0.4f, 0.5f),
                    };
                    return true;
                default:
                    look = default(RaidClearSky.Look);
                    return false;
            }
        }
    }
}
