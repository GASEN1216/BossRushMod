// ============================================================================
// BestiaryFxSwarm.cs - 百兽志特效库：群飞身体（养蜂鸭放出的蜂群，P8）
// ============================================================================
// 把地面区域（BestiaryFxField，Bees 风格）里那层粒子黑点换成真模型：蜂群 .brcm（BestiaryBodyAssets，按 SwarmAsset 的家族键取，
//   tools/bestiary_body_mesh.py 切成一整块，最长边约 0.9 m），复制 Clumps 团挂在区域下，绕区域中心慢慢打转、上下起伏、自转。
// 起：0.4 秒从小长到原大；承：各团转速、半径、起伏用不同相位的正弦（不回弹、不弹跳）；收：区域退场（Retire 把它的 enabled 关掉）后
//   0.6 秒缩没，区域销毁时一起销毁并还身体模板的租约（与巢穴主身体同一套租约，最后一具撤掉后模板全部销毁）。
// 装不上（缺 .brcm、格式不对、拿不到官方材质）：记一次严重日志、这一片只剩区域自己的蜜色反光，不退回黑点或简化外形。
// 群飞走法的家族（岚雀群 si_mist_sparrows、星屑萤群 si_stardust_swarm，PC2）：身体由 BestiaryBody 的 Swarm 原型画（受击闪、抖、散架
//   都在那里），每团的摆法调这里的 PoseClump，和蜂群同一套绕法；.brcm 各自登进 tools/bestiary_body_mesh.py 的 BODIES，BestiaryLairGuard 逐只核文件。
// 不在运行时查找；每帧只摆几个变换。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxSwarm : MonoBehaviour
    {
        /// <summary>养蜂鸭蜂群的身体取哪只家族的 .brcm（BestiaryLairGuard 按它核资源）。</summary>
        internal const string SwarmAsset = "fm_beekeeper";
        internal const int Clumps = 3;
        internal const float ClumpScale = 0.6f;
        private const float GrowSeconds = 0.4f, ShrinkSeconds = 0.6f, Height = 1.05f, Bob = 0.22f;

        private static bool warned;
        /// <summary>读数（全自动验收与 F3）：装上过几片蜂群、装不上几次。</summary>
        internal static int Attached, Failures;

        private readonly Transform[] clumps = new Transform[Clumps];
        private BestiaryFxField owner;
        private float radius, age, shrinkFrom = -1f;
        private bool leased;

        internal static BestiaryFxSwarm Attach(BestiaryFxField owner, float radius)
        {
            return Attach(owner, radius, SwarmAsset);
        }

        /// <summary>给一片地面区域挂群飞身体；装不上返回 null（记一次严重日志）。</summary>
        internal static BestiaryFxSwarm Attach(BestiaryFxField owner, float radius, string asset)
        {
            if (owner == null) return null;
            GameObject template;
            try { template = BestiaryBodyAssets.Acquire(asset, BestiaryBodyKind.Swarm); }
            catch (Exception e)
            {
                Failures++;
                if (!warned)
                {
                    warned = true;
                    ModBehaviour.CriticalLog("bestiary-swarm-body", BestiaryData.LogPrefix + "[ERROR] 群飞身体装不上（" + asset + "）：" + e.Message);
                }
                return null;
            }
            GameObject root = null;
            BestiaryFxSwarm swarm = null;
            try
            {
                root = new GameObject("Swarm");
                root.transform.SetParent(owner.transform, false);
                swarm = root.AddComponent<BestiaryFxSwarm>();
                swarm.leased = true;
                swarm.owner = owner;
                swarm.radius = Mathf.Clamp(radius, 0.4f, 12f);
                for (int i = 0; i < Clumps; i++)
                {
                    GameObject clump = Instantiate(template, root.transform, false);
                    clump.name = "Clump";
                    swarm.clumps[i] = clump.transform;
                }
                swarm.Pose(0f);
                Attached++;
                return swarm;
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("群飞身体", e);
                if (swarm == null) BestiaryBodyAssets.Release();   // 组件没建起来：它的 OnDestroy 不会还租约
                if (root != null) Destroy(root);
                return null;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            try
            {
                age += dt;
                if (shrinkFrom < 0f && (owner == null || !owner.enabled)) shrinkFrom = age;
                Pose(age);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("群飞身体", e);
                enabled = false;
            }
        }

        /// <summary>各团：绕中心转（转速、半径、起伏各取不同相位的正弦），自转；整体按长出 / 缩没缩放。</summary>
        private void Pose(float t)
        {
            float grow = BossRushUI.SmoothStep(Mathf.Clamp01(t / GrowSeconds));
            if (shrinkFrom >= 0f) grow *= 1f - BossRushUI.SmoothStep(Mathf.Clamp01((t - shrinkFrom) / ShrinkSeconds));
            float scale = ClumpScale * Mathf.Max(0.001f, grow);
            for (int i = 0; i < Clumps; i++)
                if (clumps[i] != null) PoseClump(clumps[i], i, Clumps, t, radius, Height, scale);
        }

        /// <summary>第 i 团（共 count 团）在 t 时刻的摆法（局部坐标）；蜂群与群飞走法家族的身体（BestiaryBody）共用。</summary>
        internal static void PoseClump(Transform c, int i, int count, float t, float radius, float height, float scale)
        {
            float phase = i * (Mathf.PI * 2f / Mathf.Max(1, count));
            float speed = (i % 2 == 0 ? 1f : -1f) * (0.9f + 0.25f * i);
            float angle = phase + t * speed;
            float r = radius * (0.5f + 0.18f * Mathf.Sin(t * 0.7f + phase * 1.3f));
            float y = height + Bob * Mathf.Sin(t * 2.1f + phase * 1.7f);
            c.localPosition = new Vector3(Mathf.Cos(angle) * r, y, Mathf.Sin(angle) * r);
            c.localRotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + t * 40f, 8f * Mathf.Sin(t * 1.6f + phase));
            c.localScale = new Vector3(scale, scale, scale);
        }

        private void OnDestroy()
        {
            if (!leased) return;
            leased = false;
            BestiaryBodyAssets.Release();
        }
    }
}
