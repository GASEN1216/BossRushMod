// ============================================================================
// ZheyueHandVisual.cs - 手上的折月：剑、刃上的月光、剑背上记着几道折痕
// ============================================================================
// 模型是 Assets/Bestiary/Bodies/zheyue/part_00.brcm（照画师原画立成的，剑尖朝 +Y、刀刃朝 +X、握处在原点），
// 挂在官方手持代理下面，随换手一起销毁。
// 剑背那条金线就是计数：画一道亮一截，九道亮满。不另做界面。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class ZheyueHandVisual : MonoBehaviour
    {
        internal const string Model = "Assets/Bestiary/Bodies/zheyue/part_00.brcm";
        // 刀背和刀刃从龙口到刀尖各取九处的横坐标（tools/zheyue_sword_from_art.py 打印的 CURVE），换模型要一起换
        private const float Root = 0.291f, Tip = 1.264f;
        private static readonly float[] Back = { -0.020f, 0.078f, 0.095f, 0.097f, 0.091f, 0.081f, 0.067f, 0.048f, 0.016f };
        private static readonly float[] Keen = { 0.119f, 0.146f, 0.170f, 0.185f, 0.187f, 0.177f, 0.151f, 0.105f, 0.030f };

        private static ZheyueHandVisual current;

        private Transform sword;
        private LineRenderer edge, count;
        private TrailRenderer sweep, haze;
        private Light lamp;
        private float surge, surgeTo, filled, tremble, clock, hold;
        private int folds;
        private bool built, primed;
        private Vector3 lastTip, lastHolder;

        internal static void Surge(float amount) { if (current != null) current.surgeTo = Mathf.Max(current.surgeTo, amount); }
        internal static void Count(int folds) { if (current != null) current.folds = folds; }
        internal static void Tremble() { if (current != null) current.tremble = 0.32f; }

        internal static void Attach(GameObject holdAgent)
        {
            if (holdAgent != null && holdAgent.GetComponent<ZheyueHandVisual>() == null) holdAgent.AddComponent<ZheyueHandVisual>();
        }

        private void OnDestroy() { if (current == this) current = null; }

        private void Build()
        {
            built = true;
            GameObject template = BestiaryBodyAssets.AcquireFile(Model);
            GameObject holder;
            try
            {
                holder = new GameObject("Zheyue_Sword");
                holder.AddComponent<BestiaryPropLease>();   // 从这一行起租约跟着它走
            }
            catch
            {
                BestiaryBodyAssets.Release();
                throw;
            }
            sword = holder.transform;
            sword.SetParent(transform, false);
            GameObject copy = Instantiate(template, sword, false);
            copy.SetActive(true);
            foreach (Transform t in holder.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            // 官方通用手持件会把物品图标当一张纸片插在手上，有了模型就收起来
            foreach (SpriteRenderer card in GetComponentsInChildren<SpriteRenderer>(true)) card.enabled = false;
            Material strip = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            edge = Line("Edge", strip, 9);
            count = Line("Count", strip, 9);
            sweep = Trail("Sweep", strip, 0.30f, 0.13f, ZheyueConfig.MoonWarm, ZheyueConfig.Moon, 0.9f);
            haze = Trail("Haze", strip, 0.62f, 0.2f, ZheyueConfig.Cinnabar, ZheyueConfig.Cinnabar, 0.34f);
            lamp = BossSignatureFx.Lamp(sword, new Vector3(0f, 0.7f, 0f), ZheyueConfig.MoonWarm, 2.4f);
        }

        private LineRenderer Line(string name, Material material, int points)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sword, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = material;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 2;
            line.positionCount = points;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        private TrailRenderer Trail(string name, Material material, float width, float seconds, Color head, Color tail, float alpha)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(sword, false);
            go.transform.localPosition = Along(Keen, 0.9f);
            TrailRenderer trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = seconds;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = width;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 0.75f), new Keyframe(1f, 0f));
            Gradient gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(head, 0f), new GradientColorKey(tail, 1f) },
                new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha * 0.5f, 0.45f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;
            trail.alignment = LineAlignment.View;
            trail.textureMode = LineTextureMode.Stretch;
            trail.emitting = false;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.receiveShadows = false;
            return trail;
        }

        /// <summary>刀背或刀刃上，从龙口到刀尖第 k 成的地方。</summary>
        private static Vector3 Along(float[] side, float k)
        {
            float at = Mathf.Clamp01(k) * (side.Length - 1);
            int i = Mathf.Min((int)at, side.Length - 2);
            return new Vector3(Mathf.Lerp(side[i], side[i + 1], at - i), Mathf.Lerp(Root, Tip, k), 0f);
        }

        private void LateUpdate()
        {
            if (!built)
            {
                try { Build(); }
                catch (Exception e)
                {
                    Debug.LogError("[BossRush] [ERROR] " + ZheyueConfig.LogPrefix + "剑的模型取不到: " + e.Message);
                    enabled = false;
                    return;
                }
            }
            CharacterMainControl player = CharacterMainControl.Main;
            bool mine = player != null && player.CurrentHoldItemAgent != null && player.CurrentHoldItemAgent.gameObject == gameObject;
            if (mine) current = this;
            else if (current == this) current = null;
            float dt = Time.deltaTime;
            clock += dt;
            surge = Mathf.MoveTowards(surge, surgeTo, dt * 14f);
            surgeTo = Mathf.MoveTowards(surgeTo, 0f, dt * 3f);
            filled = Mathf.MoveTowards(filled, mine ? folds / (float)ZheyueRules.MaxFolds : 0f, dt * 3.2f);
            tremble = Mathf.MoveTowards(tremble, 0f, dt);
            sword.localRotation = Quaternion.Euler(0f, 0f, tremble > 0f ? Mathf.Sin(tremble * 95f) * 9f * (tremble / 0.32f) : 0f);
            bool full = mine && folds >= ZheyueRules.MaxFolds;
            float breath = full ? 0.75f + 0.25f * Mathf.Sin(clock * 7f) : 1f;

            for (int i = 0; i < 9; i++)
            {
                float k = i / 8f;
                edge.SetPosition(i, Along(Keen, Mathf.Lerp(0.03f, 0.985f, k)));
                count.SetPosition(i, Along(Back, k * Mathf.Max(0.001f, filled)) - new Vector3(0.004f, 0f, 0f));
            }
            edge.widthMultiplier = 0.035f + 0.075f * surge;
            ArenaTrialsFx.Tint(edge, ZheyueConfig.MoonWarm, 0.22f + 0.7f * surge + (full ? 0.25f * breath : 0f));
            count.widthMultiplier = 0.045f + (full ? 0.035f * breath : 0f);
            ArenaTrialsFx.Tint(count, full ? ZheyueConfig.MoonWarm : ZheyueConfig.Gold, filled > 0.01f ? 0.9f * breath : 0f);
            if (lamp != null) lamp.intensity = 0.15f + 0.9f * surge + (full ? 0.45f * breath : 0.2f * filled);
            Sweep(mine ? player.transform.position : transform.position, dt);
        }

        /// <summary>
        /// 剑尖挥得快才拖光，走路不拖。一剑转大半圈只有十来帧，直接连起来是个多边形：
        /// 每帧绕着人补几个点，拖出来才是一道弧。
        /// </summary>
        private void Sweep(Vector3 holder, float dt)
        {
            Vector3 tip = sweep.transform.position - holder;
            if (!primed) { sweep.Clear(); haze.Clear(); hold = 0f; }
            else if (dt > 0f)
            {
                hold = (tip - lastTip).magnitude / dt > 8f ? 0.07f : hold - dt;
                if (hold > 0f)
                {
                    Vector3 from = new Vector3(lastTip.x, 0f, lastTip.z), to = new Vector3(tip.x, 0f, tip.z);
                    int steps = Mathf.Clamp(Mathf.CeilToInt(Vector3.Angle(from, to) / 9f), 1, 12);
                    for (int i = 1; i <= steps; i++)
                    {
                        float k = i / (float)steps;
                        Vector3 at = Vector3.Lerp(lastHolder, holder, k) + Vector3.Slerp(from, to, k) + Vector3.up * Mathf.Lerp(lastTip.y, tip.y, k);
                        sweep.AddPosition(at);
                        haze.AddPosition(at);
                    }
                }
            }
            primed = true;
            lastTip = tip;
            lastHolder = holder;
        }

        private void OnDisable()
        {
            primed = false;
            if (current == this) current = null;
        }
    }
}
