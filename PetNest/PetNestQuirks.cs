// ============================================================================
// PetNestQuirks.cs - 什么系的崽有什么小癖好；记忆里的地名、物品名在这里查
// ============================================================================
// 2026-12-09 生态优化：136 种血脉日常一个样，元素只用来选外出目的地。照《洛克王国：世界》的做法，
// 让同一个系的崽有同一种小毛病——不加按键、不给数值，只换它闲下来时做什么：
//   冰：下雪天打滚；火：下雪挨到你身边发抖、下雨抖水生气；电：暴风天转圈；毒：下雨跺脚踩水；
//   幽灵：白天犯困、夜里醒着张望；空间：在天空岛上蹦。物理系没有。
// 基地在地下，窝边的崽不看天气，只做各系的招牌小动作（DenFlourish）。
// 天气读官方 WeatherManager.GetWeather()（静态、无分配）；只在它闲下来挑小动作时读一次。
// ============================================================================

using System;
using Duckov.Weathers;
using ItemStatsSystem;

namespace BossRush
{
    /// <summary>崽的小癖好，按血脉元素分。</summary>
    internal enum PetNestQuirk
    {
        Plain,
        Frost,
        Ember,
        Spark,
        Toxic,
        Ghost,
        Space,
    }

    internal static class PetNestQuirks
    {
        internal static PetNestQuirk Of(string lineageKey)
        {
            PetNestLineageInfo lineage;
            if (string.IsNullOrEmpty(lineageKey) || !PetNestLineageCatalog.TryGet(lineageKey, out lineage) || lineage == null)
                return PetNestQuirk.Plain;
            switch (lineage.Element)
            {
                case ElementTypes.ice: return PetNestQuirk.Frost;
                case ElementTypes.fire: return PetNestQuirk.Ember;
                case ElementTypes.electricity: return PetNestQuirk.Spark;
                case ElementTypes.poison: return PetNestQuirk.Toxic;
                case ElementTypes.ghost: return PetNestQuirk.Ghost;
                case ElementTypes.space: return PetNestQuirk.Space;
                default: return PetNestQuirk.Plain;
            }
        }

        /// <summary>
        /// 局内闲下来时，天气或地方让它想做点什么：返回 true 并给出动作、表情；huddle 为 true 时先挨到你身边。
        /// </summary>
        internal static bool OutdoorMoment(PetNestQuirk quirk, bool night, out PetNestGesture gesture, out PetNestMood mood, out bool huddle)
        {
            gesture = PetNestGesture.None;
            mood = PetNestMood.Note;
            huddle = false;
            if (quirk == PetNestQuirk.Plain) return false;
            if (quirk == PetNestQuirk.Space)
            {
                if (!OnSkyIsland()) return false;
                gesture = PetNestGesture.Hop;
                return true;
            }
            if (quirk == PetNestQuirk.Ghost)
            {
                if (!night) return false;
                gesture = PetNestGesture.Look;
                mood = PetNestMood.Ask;
                return true;
            }

            Weather weather;
            if (!TryWeather(out weather)) return false;
            bool snow = weather == Weather.Snow;
            bool rain = weather == Weather.Rainy;
            bool storm = weather == Weather.Stormy_I || weather == Weather.Stormy_II;
            switch (quirk)
            {
                case PetNestQuirk.Frost:
                    if (!snow) return false;
                    gesture = PetNestGesture.Roll;
                    mood = PetNestMood.Heart;
                    return true;
                case PetNestQuirk.Ember:
                    if (snow)
                    {
                        gesture = PetNestGesture.Shake;
                        mood = PetNestMood.Sweat;
                        huddle = true;
                        return true;
                    }
                    if (!rain) return false;
                    gesture = PetNestGesture.Shake;
                    mood = PetNestMood.Angry;
                    return true;
                case PetNestQuirk.Spark:
                    if (!storm) return false;
                    gesture = PetNestGesture.Spin;
                    mood = PetNestMood.Star;
                    return true;
                case PetNestQuirk.Toxic:
                    if (!rain) return false;
                    gesture = PetNestGesture.Stomp;
                    mood = PetNestMood.Note;
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>睡意：普通的夜里更快犯困；幽灵系反过来，白天犯困、夜里精神。</summary>
        internal static float SleepFactor(PetNestQuirk quirk, bool night)
        {
            if (quirk == PetNestQuirk.Ghost) return night ? 1.8f : 0.7f;
            return night ? 0.6f : 1f;
        }

        /// <summary>窝边的崽爱不爱睡：懒散的、夜里的爱睡；幽灵系白天爱睡、夜里不睡。</summary>
        internal static bool DenSleepy(PetNestQuirk quirk, bool lazy, bool night)
        {
            if (quirk == PetNestQuirk.Ghost) return !night;
            return lazy || night;
        }

        /// <summary>窝边闲着时各系的招牌小动作；物理系没有。</summary>
        internal static PetNestGesture DenFlourish(PetNestQuirk quirk)
        {
            switch (quirk)
            {
                case PetNestQuirk.Frost: return PetNestGesture.Roll;
                case PetNestQuirk.Ember: return PetNestGesture.Stretch;
                case PetNestQuirk.Spark: return PetNestGesture.Spin;
                case PetNestQuirk.Toxic: return PetNestGesture.Sniff;
                case PetNestQuirk.Ghost: return PetNestGesture.Look;
                case PetNestQuirk.Space: return PetNestGesture.Hop;
                default: return PetNestGesture.None;
            }
        }

        private static bool TryWeather(out Weather weather)
        {
            weather = Weather.Sunny;
            try
            {
                if (WeatherManager.Instance == null) return false;
                weather = WeatherManager.GetWeather();
                return true;
            }
            catch (Exception)
            {
                // 天气没就绪：今天就当没有天气
                return false;
            }
        }

        private static bool OnSkyIsland()
        {
            try { return SkyIslandSceneReferenceBridge.IsActiveScene; }
            catch (Exception) { return false; }
        }
    }

    /// <summary>记忆里要显示的地名、目的地名、物品名。查不到返回 null，那条回忆就不说。</summary>
    internal static class PetNestLookups
    {
        internal static string PlaceName(string sceneId)
        {
            if (string.IsNullOrEmpty(sceneId)) return null;
            string name = CodexSceneNames.Resolve(sceneId);
            return string.IsNullOrEmpty(name) ? null : name;
        }

        internal static string DestinationName(string destinationId)
        {
            if (string.IsNullOrEmpty(destinationId)) return null;
            // 缺词条时官方入口回落成裸 id，裸 id 不给玩家看
            string name = PetNestLocalization.DescribeDestination(destinationId);
            return string.IsNullOrEmpty(name) || name == destinationId || name.StartsWith("*", StringComparison.Ordinal) ? null : name;
        }

        internal static string ItemName(int typeId)
        {
            if (typeId <= 0) return null;
            try
            {
                Item prefab = ItemAssetsCollection.GetPrefab(typeId);
                string name = prefab != null ? prefab.DisplayName : null;
                return string.IsNullOrEmpty(name) ? null : name;
            }
            catch (Exception)
            {
                // 物品表没就绪：这条回忆只说去了哪
                return null;
            }
        }
    }
}
