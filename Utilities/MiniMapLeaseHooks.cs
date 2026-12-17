// ============================================================================
// MiniMapLeaseHooks.cs - 会话借用官方地图窗口时的四个钩子
// ============================================================================
// 石堡前哨和百兽厅都不切官方场景，按 M 打开的本来还是基地那张图。两边各自租官方地图数据
// （StoneOutpostMapDataLease），这里只管官方地图窗口：同一时刻只有一个 owner；
// 打开时先让 owner 准备、再用租来的数据铺图，标题换成 owner 的，只画 owner 认领的点，右键交给 owner（不写官方地图标记）。
// owner 在 Dispose 里 Release，之后四个钩子全部原样放行。
// ============================================================================

using System;
using Duckov.MiniMaps;
using Duckov.MiniMaps.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace BossRush
{
    internal interface IMiniMapLeaseOwner
    {
        /// <summary>这块显示是不是官方地图窗口里那块；别处的小地图不接管。</summary>
        bool OwnsDisplay(MiniMapDisplay display);
        /// <summary>只画认领的点：基地里的建筑、NPC 标记坐标对不上，一律不画。</summary>
        bool OwnsPoint(MonoBehaviour point);
        /// <summary>铺图之前：刷新点的文字（玩家可能刚切了语言）。</summary>
        void BeforeOpen();
        void RefreshTitle(MiniMapView view);
        /// <summary>右键落点；不想落点的 owner 留空。</summary>
        void PlacePin(Vector3 world);
    }

    internal static class MiniMapLeaseHooks
    {
        internal static IMiniMapLeaseOwner Active { get; private set; }

        internal static void Take(IMiniMapLeaseOwner owner)
        {
            if (owner == null) throw new ArgumentNullException(nameof(owner));
            if (Active != null && !ReferenceEquals(Active, owner)) throw new InvalidOperationException("官方地图已有 owner");
            Active = owner;
        }

        internal static void Release(IMiniMapLeaseOwner owner)
        {
            if (ReferenceEquals(Active, owner)) Active = null;
        }
    }

    [HarmonyPatch(typeof(MiniMapView), "OnOpen")]
    internal static class MiniMapLeaseTitlePatch
    {
        private static void Postfix(MiniMapView __instance)
        {
            IMiniMapLeaseOwner map = MiniMapLeaseHooks.Active;
            if (map != null) map.RefreshTitle(__instance);
        }
    }

    [HarmonyPatch(typeof(MiniMapDisplay), "AutoSetup")]
    internal static class MiniMapLeaseSetupPatch
    {
        private static bool Prefix(MiniMapDisplay __instance)
        {
            IMiniMapLeaseOwner map = MiniMapLeaseHooks.Active;
            if (map == null || !map.OwnsDisplay(__instance)) return true;
            map.BeforeOpen();
            __instance.Setup(MiniMapSettings.Instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(MiniMapDisplay), "HandlePointOfInterest")]
    internal static class MiniMapLeasePointsPatch
    {
        private static bool Prefix(MiniMapDisplay __instance, MonoBehaviour poi)
        {
            IMiniMapLeaseOwner map = MiniMapLeaseHooks.Active;
            return map == null || !map.OwnsDisplay(__instance) || map.OwnsPoint(poi);
        }
    }

    [HarmonyPatch(typeof(MiniMapDisplayEntry), "OnPointerClick")]
    internal static class MiniMapLeasePinPatch
    {
        private static bool Prefix(MiniMapDisplayEntry __instance, PointerEventData eventData)
        {
            IMiniMapLeaseOwner map = MiniMapLeaseHooks.Active;
            if (map == null || !map.OwnsDisplay(__instance.Master)) return true;
            if (eventData.button == PointerEventData.InputButton.Right)
            {
                Vector3 world;
                if (__instance.Master.TryConvertToWorldPosition(eventData.position, out world)) map.PlacePin(world);
                eventData.Use();
            }
            return false;
        }
    }
}
