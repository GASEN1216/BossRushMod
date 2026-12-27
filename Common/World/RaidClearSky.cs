using System;
using System.Collections.Generic;
using System.Reflection;
using Duckov.Weathers;
using SodaCraft;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace BossRush
{
    /// <summary>
    /// 一张图晴天各时段自己的光（2026-12-24 从末班编组站提出来，潮闸镇也用）。
    /// 从基地直接出发时，天气副本克隆自地堡室内那一套，得先换成官方户外的 Volume；而基地里没加载晴天黄昏和夜里那两份，
    /// 换上来的是雨天的：晴天傍晚灰蒙蒙，描边、灯色、阴影软硬和夜间视野也都跟着雨天走。
    /// 所以各图把晴天时段的数值写成一张表交进来，照表把每一项都覆盖掉。表里没有的时段照官方不动；雨、阴、暴风也照官方。
    /// 只改自己拷贝的 Volume，官方共用的那份一个字不碰；拷贝随会话 Dispose 销毁。
    /// </summary>
    internal sealed class RaidClearSky : IDisposable
    {
        /// <summary>各图的数值表：这个时段要自己定就填好 look 返回真，照官方就返回假。</summary>
        internal delegate bool Table(TimePhaseTags time, out Look look);

        internal struct Look
        {
            internal Color Sun, Sky, Equator, Ground, Fog, Glow;
            internal float Intensity;
            internal Vector3 Rotation;
            internal Vector2 FogRange;
            /// <summary>以下抄官方晴天同一时段：视野迷雾颜色、点光染色、描边；雾里太阳的位置、收束、增益；夜间视角、视距、感知系数。</summary>
            internal Color Unseen, LampTint, Edge;
            internal Vector2 EdgeFrom, GlowPoint;
            internal float GlowPower, GlowGain;
            internal Vector3 Sight;
        }

        /// <summary>官方晴天三个时段共用的阴影贴合强度与雾里太阳的大小。</summary>
        private const float ShadowHardness = 0.96f, GlowSize = 1.85f;

        private static readonly FieldInfo Phases = typeof(TimeOfDayEntry).GetField("phases", BindingFlags.Instance | BindingFlags.NonPublic);
        private readonly List<Object> copies = new List<Object>();
        private readonly Table table;
        private bool disposed;

        internal RaidClearSky(Table table)
        {
            this.table = table;
        }

        /// <summary>租约克隆好天气副本之后调用一次。</summary>
        internal void Apply(TimeOfDayConfig clone)
        {
            RaidOfficialLighting.ApplyOutdoorWeather(clone);
            if (disposed) return;
            if (Phases == null) throw new MissingFieldException(nameof(TimeOfDayEntry), "phases");
            var phases = Phases.GetValue(clone.GetCurrentEntry(Weather.Sunny)) as List<TimeOfDayPhase>;
            if (phases == null) throw new InvalidOperationException("官方晴天时段缺失");
            for (int i = 0; i < phases.Count; i++)
            {
                TimeOfDayPhase phase = phases[i];
                Look look;
                if (phase.volumeProfile == null || !table(phase.timePhaseTag, out look)) continue;
                phase.volumeProfile = Tuned(phase.volumeProfile, look);
                phases[i] = phase;
            }
        }

        /// <summary>整份 Volume 深拷贝再改；官方那份是全游戏共用的资源，一个字都不碰。每一项都写成「覆盖」，不管副本原来是晴天还是雨天那份，出来都一样。</summary>
        private VolumeProfile Tuned(VolumeProfile source, Look look)
        {
            VolumeProfile copy = ScriptableObject.CreateInstance<VolumeProfile>();
            copy.name = source.name;
            copies.Add(copy);
            foreach (VolumeComponent component in source.components)
            {
                if (component == null) continue;
                VolumeComponent own = Object.Instantiate(component);
                own.name = component.name;
                copies.Add(own);
                copy.components.Add(own);
                var light = own as LightControl;
                if (light != null)
                {
                    Set(light.sunColor, look.Sun);
                    Set(light.sunIntensity, look.Intensity);
                    Set(light.sunRotation, look.Rotation);
                    Set(light.skyColor, look.Sky);
                    Set(light.equatorColor, look.Equator);
                    Set(light.groundColor, look.Ground);
                    Set(light.sunShadowHardness, ShadowHardness);
                    Set(light.fowColor, look.Unseen);
                    Set(light.SodaLightTint, look.LampTint);
                }
                var fog = own as SunFogTD;
                if (fog != null)
                {
                    Set(fog.enable, true);
                    Set(fog.fogColor, look.Fog);                         // 第四个分量是雾的浓淡：写成 0 就整片没有雾
                    Set(fog.sunColor, look.Glow);
                    Set(fog.clipPlanes, look.FogRange);
                    Set(fog.sunPoint, look.GlowPoint);
                    Set(fog.sunSize, GlowSize);
                    Set(fog.sunPower, look.GlowPower);
                    Set(fog.sunAlphaGain, look.GlowGain);
                }
                var edge = own as EdgeLight;
                if (edge != null)
                {
                    Set(edge.enable, true);
                    Set(edge.direction, look.EdgeFrom);
                    Set(edge.edgeLightColor, look.Edge);
                }
                var sight = own as TimeOfDayPost;
                if (sight != null)
                {
                    Set(sight.nightViewAngleFactor, look.Sight.x);
                    Set(sight.nightViewDistanceFactor, look.Sight.y);
                    Set(sight.nightSenseRangeFactor, look.Sight.z);
                }
            }
            return copy;
        }

        private static void Set<T>(VolumeParameter<T> parameter, T value)
        {
            parameter.overrideState = true;
            parameter.value = value;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (Object copy in copies) if (copy != null) Object.Destroy(copy);
            copies.Clear();
        }
    }
}
