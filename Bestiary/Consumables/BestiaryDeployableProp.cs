// ============================================================================
// BestiaryDeployableProp.cs - 摆在地上的消耗品模型（蜂蜡蜡烛、道钉夹，2026-12-02）
// ============================================================================
// 模型：<Mod 根>/Assets/Bestiary/Bodies/<布置物 id>/part_00.brcm（tools/bestiary_deployable_mesh.py + bestiary_critter_pack.py，
//   GLB 是 ArtSource 的 103、104），同小动物经 BestiaryBodyAssets 借模板、复制一份摆上，撤掉时销毁并退租约。
// 只是表现：效果、判定与倒计时都在 BestiaryConsumables；模型缺失或摆放失败只记一次警告、不摆，
//   效果照常（不拿别的模型顶替）。接官方战争迷雾（ModEntityFogVisibility），同小动物。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryDeployableProp
    {
        internal const string CandleId = "deploy_beeswax_candle";
        internal const string TrapId = "deploy_spike_trap";
        private const string LogPrefix = "[BestiaryConsumables] ";

        private static bool warned;
        private GameObject root;
        private bool leased;

        /// <summary>在 at（地面）摆一份。拿不到模型返回 null（记一次警告）。</summary>
        internal static BestiaryDeployableProp Place(string id, Vector3 at, float yaw)
        {
            GameObject template;
            try { template = BestiaryBodyAssets.Acquire(id, BestiaryBodyKind.Bounce); }
            catch (Exception e)
            {
                if (!warned) { warned = true; Debug.LogWarning(LogPrefix + "布置物缺模型，不摆（效果照常） " + id + ": " + e.Message); }
                return null;
            }
            var prop = new BestiaryDeployableProp { leased = true };
            try
            {
                GameObject go = new GameObject("BossRush_BestiaryDeployable_" + id);
                prop.root = go;
                go.SetActive(false);
                go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                GameObject body = UnityEngine.Object.Instantiate(template, go.transform, false);
                body.name = "Body";
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                go.SetActive(true);
                ModEntityFogVisibility.Attach(go, go.transform);
                return prop;
            }
            catch (Exception e)
            {
                if (!warned) { warned = true; Debug.LogWarning(LogPrefix + "摆布置物失败 " + id + ": " + e.Message); }
                prop.Remove();
                return null;
            }
        }

        /// <summary>销毁并退租约（幂等）。</summary>
        internal void Remove()
        {
            if (root != null) UnityEngine.Object.Destroy(root);
            root = null;
            if (!leased) return;
            leased = false;
            BestiaryBodyAssets.Release();
        }

        /// <summary>撤掉并清空引用（字段为空时什么都不做）。</summary>
        internal static void Remove(ref BestiaryDeployableProp prop)
        {
            if (prop != null) prop.Remove();
            prop = null;
        }
    }
}
