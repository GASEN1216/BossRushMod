// ============================================================================
// ZhurongFlameProjectile.cs - 祝融喷火器的「火焰弹」模板：官方默认子弹的隐形副本
// ============================================================================
// 伤害、穿透、燃烧、半掩体、命中判定全部交给官方 Projectile；这里只把它变成看不见的判定体：
//   - 关掉子弹自身的网格、拖尾、粒子（火焰画面由 ZhurongFlameFx 的喷流负责）；
//   - 清掉命中火花 hitFx（金属弹的火星打在人身上不像火）。
// 模板失活常驻（HideAndDontSave），官方 BulletPool 按模板实例化、取用时自己激活。
// 生命周期：懒建一次；ResetStaticCaches 在 Mod 卸载路径销毁。
// ============================================================================

using System;
using System.Reflection;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal static class ZhurongFlameProjectile
    {
        private static Projectile template;

        internal static Projectile GetTemplate()
        {
            if (template != null) return template;
            try
            {
                Projectile source = GameplayDataSettings.Prefabs != null ? GameplayDataSettings.Prefabs.DefaultBullet : null;
                if (source == null) return null;

                GameObject holder = new GameObject("BossRush_ZhurongFlameTemplateHolder");
                holder.SetActive(false);
                holder.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(holder);

                Projectile copy = UnityEngine.Object.Instantiate(source, holder.transform);
                copy.name = "BossRush_ZhurongFlame";
                // 先失活再脱离失活的父物体，避免模板自己跑一遍 Awake / Init。
                copy.gameObject.SetActive(false);
                copy.transform.SetParent(null, false);
                copy.gameObject.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(copy.gameObject);
                UnityEngine.Object.Destroy(holder);

                foreach (Renderer renderer in copy.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
                foreach (ParticleSystem particles in copy.GetComponentsInChildren<ParticleSystem>(true))
                {
                    ParticleSystem.EmissionModule emission = particles.emission;
                    emission.enabled = false;
                }
                FieldInfo hitFx = typeof(Projectile).GetField("hitFx", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (hitFx != null) hitFx.SetValue(copy, null);

                template = copy;
                return template;
            }
            catch (Exception e)
            {
                Debug.LogWarning(ZhurongConfig.LogPrefix + " 火焰弹模板创建失败（退回默认子弹）: " + e.Message);
                return null;
            }
        }

        internal static void ResetStaticCaches()
        {
            if (template != null) UnityEngine.Object.Destroy(template.gameObject);
            template = null;
        }
    }
}
