// ============================================================================
// ZhurongFlameProjectile.cs - 祝融喷火器的「火焰弹」模板：官方默认子弹的隐形副本 + 撞墙转发体
// ============================================================================
// 伤害、穿透、燃烧、半掩体、命中判定全部交给官方 Projectile；这里只把它变成看不见的判定体：
//   - 关掉子弹自身的网格、拖尾、粒子（火焰画面由 ZhurongFlameFx 的喷流负责）；
//   - hitFx 换成「撞墙转发体」：官方子弹打在墙上时，hitFx 为空会退回 GameplayDataSettings.Prefabs.BulletHitObsticleFx
//     （金属弹的火星与碎屑，官方反编译源 Projectile.cs 第 394–399 行），喷火时每秒几十份、而且不像火。
//     转发体被官方实例化后在 Awake 里把撞墙点交给 ZhurongRuntime（画一簇顺墙溅开的火，限频），随即销毁自己。
// 模板失活常驻（HideAndDontSave），官方 BulletPool 按模板实例化、取用时自己激活。
// 转发体挂在一个失活的常驻父物体下，所以模板自己的 Awake 不会跑；官方 Instantiate 出来的副本在场景根上、是激活的。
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
        private static GameObject impactHolder;
        private static GameObject impactTemplate;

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
                // 不能清成 null：官方撞墙时 hitFx 为空就退回金属弹的 BulletHitObsticleFx。
                FieldInfo hitFx = typeof(Projectile).GetField("hitFx", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (hitFx != null) hitFx.SetValue(copy, GetImpactTemplate());

                template = copy;
                return template;
            }
            catch (Exception e)
            {
                Debug.LogWarning(ZhurongConfig.LogPrefix + " 火焰弹模板创建失败（退回默认子弹）: " + e.Message);
                return null;
            }
        }

        /// <summary>撞墙转发体模板：失活父物体下的一个空物体 + ZhurongFlameImpact。</summary>
        private static GameObject GetImpactTemplate()
        {
            if (impactTemplate != null) return impactTemplate;
            if (impactHolder == null)
            {
                impactHolder = new GameObject("BossRush_ZhurongImpactHolder");
                impactHolder.SetActive(false);
                impactHolder.hideFlags = HideFlags.HideAndDontSave;
                UnityEngine.Object.DontDestroyOnLoad(impactHolder);
            }
            impactTemplate = new GameObject("BossRush_ZhurongFlameImpact");
            impactTemplate.hideFlags = HideFlags.HideAndDontSave;
            impactTemplate.transform.SetParent(impactHolder.transform, false);
            impactTemplate.AddComponent<ZhurongFlameImpact>();
            return impactTemplate;
        }

        internal static void ResetStaticCaches()
        {
            if (template != null) UnityEngine.Object.Destroy(template.gameObject);
            template = null;
            if (impactHolder != null) UnityEngine.Object.Destroy(impactHolder);
            impactHolder = null;
            impactTemplate = null;
        }
    }

    /// <summary>
    /// 官方 Projectile 撞墙时按 hitFx 实例化的转发体：位置是撞墙点，朝向是墙面法线（官方用 LookRotation(normal)）。
    /// 只转发一次就销毁；喷火时每秒可能几十个，所以这里不打日志。
    /// </summary>
    internal sealed class ZhurongFlameImpact : MonoBehaviour
    {
        private void Awake()
        {
            try
            {
                ZhurongRuntime.OnFlameImpact(transform.position, transform.forward);
            }
            catch
            {
                // 宿主防崩：画不出火不影响官方子弹结算
            }
            Destroy(gameObject);
        }
    }
}
