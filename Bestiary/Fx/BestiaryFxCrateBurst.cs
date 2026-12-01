// ============================================================================
// BestiaryFxCrateBurst.cs - 百兽志特效库：拟态现形时箱子裂开（木屑、纸屑，演完自毁）
// ============================================================================
// P11（2026-12-01，登记表 fx 的 gait_mimic）。库的总约定（质感口径、位置约定、资源、灯、声音、退场、预算）见同目录 BestiaryAbilityFx.cs 文件头。
// 起（0 秒）：一声闷响，木屑往上崩、一圈贴地尘；承（0.12 秒）：纸屑翻飞着慢慢落，翻纸声；收（1.3 秒）：自毁。
// 峰值粒子 14 + 6 + 12 = 32（杂兵档 60 以内），不出灯，不碰角色。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    internal sealed class BestiaryFxCrateBurst : MonoBehaviour
    {
        private const float PaperAt = 0.12f, Seconds = 1.3f;
        private Vector3 at;
        private float age;
        private bool paper;

        internal static void Launch(Vector3 at)
        {
            GameObject go = new GameObject("BossRush_BestiaryCrateBurst");
            go.transform.position = at;
            try
            {
                go.AddComponent<BestiaryFxCrateBurst>().Begin(at);
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("箱子裂开", e);
                Destroy(go);
            }
        }

        private void Begin(Vector3 position)
        {
            at = position;
            Vector3 ground = at + Vector3.up * ArenaTrialsFx.GroundLift;
            BossRushFxBurst chips = BestiaryAbilityFx.Bits(BestiaryFxStyle.Dust, 14);
            chips.Upward = true;
            chips.SpeedMin = 3f;
            chips.SpeedMax = 5.5f;
            chips.ShapeRadius = 0.45f;
            chips.SizeMin = 0.09f;
            chips.SizeMax = 0.17f;
            BestiaryAbilityFx.Play(ground + Vector3.up * 0.5f, chips);
            BossRushFxBurst skirt = BestiaryAbilityFx.Haze(BestiaryFxStyle.Dust, 6);
            skirt.SpeedMin = 1.8f;
            skirt.SpeedMax = 3f;
            BestiaryAbilityFx.Play(ground, skirt);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxWarDrum, at);
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (!paper && age >= PaperAt)
            {
                paper = true;
                try { Scraps(); }
                catch (Exception e) { BestiaryAbilityFx.Warn("纸屑", e); }
            }
            if (age >= Seconds) Destroy(gameObject);
        }

        /// <summary>纸屑：宣纸米色的细碎片，往上一抛、翻着慢慢落（轻重力、大阻力）。</summary>
        private void Scraps()
        {
            Color paperColor = BestiaryAbilityFx.Paper;
            BossRushFxBurst scraps = BestiaryAbilityFx.Bits(BestiaryFxStyle.Dust, 12);
            scraps.Shape = BossRushParticleShape.Shard;
            scraps.Upward = true;
            scraps.SpeedMin = 1.6f;
            scraps.SpeedMax = 3.2f;
            scraps.Gravity = 0.25f;
            scraps.Drag = 3f;
            scraps.Spin = 420f;
            scraps.SizeMin = 0.1f;
            scraps.SizeMax = 0.18f;
            scraps.LifeMin = 0.8f;
            scraps.LifeMax = 1.1f;
            scraps.ShapeRadius = 0.4f;
            scraps.Core = BestiaryAbilityFx.A(paperColor, 0.95f);
            scraps.Main = BestiaryAbilityFx.A(paperColor, 0.9f);
            scraps.End = BestiaryAbilityFx.A(paperColor, 0f);
            BestiaryAbilityFx.Play(at + Vector3.up * 0.8f, scraps);
            ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxPaperTurn, at);
        }
    }
}
