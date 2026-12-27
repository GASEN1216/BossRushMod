// SandstormChampionAbilityController_Presentation.cs - 岚君的转阶段咆哮与冲锋撞击表现（只有画面，不改判定与时序）
using UnityEngine;

namespace BossRush
{
    internal sealed partial class SandstormChampionController
    {
        /// <summary>
        /// 咆哮前的「吸气」：方圆数米的砂粒与火星向 Boss 收拢，眼光爆亮；与转阶段一秒无敌同起。
        /// 只是表现，不改判定与时序。
        /// </summary>
        private void PlayRoarInhale(Vector3 at)
        {
            try
            {
                if (_body != null) _body.Flare(1f);
                BossRushFxBurst grains = BossRushFxKit.Sparks(SandstormChampionConfig.EyeColor, 40);
                grains.ShapeRadius = SandstormChampionConfig.NovaRadius;
                grains.ShellOnly = true;
                grains.SpeedMin = -7.5f;
                grains.SpeedMax = -7f;
                grains.LifeMin = 0.82f;
                grains.LifeMax = 0.9f;
                grains.Drag = 0f;
                grains.Stretch = 0.05f;
                grains.GrowTo = 1f;
                grains.FadeIn = 0.25f;
                BossRushFxKit.PlayBurst(at + Vector3.up * 1.4f, grains);
                BossRushFxBurst veil = BossRushFxKit.Dust(SandstormChampionConfig.Sand, 18);
                veil.Radial = false;
                veil.FlatOnGround = false;
                veil.ShapeRadius = SandstormChampionConfig.NovaRadius * 0.8f;
                veil.ShellOnly = true;
                veil.SpeedMin = -5.6f;
                veil.SpeedMax = -5.2f;
                veil.Drag = 0f;
                veil.GrowTo = 0.4f;
                veil.LifeMin = 0.9f;
                veil.LifeMax = 1f;
                veil.FadeIn = 0.3f;
                BossRushFxKit.PlayBurst(at + Vector3.up * 1.2f, veil);
                SandstormChampionAssetManager.ShakeNear(at, 0.1f, 25f);
            }
            catch { /* 表现失败不影响转阶段 */ }
        }

        /// <summary>咆哮释放：贴地砂环推到冲击圈外、眼位一记星芒、远近都能感到的一震。三阶段多一道砂身坍落。</summary>
        private void PlayRoarRelease(Vector3 at)
        {
            try
            {
                if (_body != null) _body.Flare(1f);
                Color ring = SandstormChampionConfig.Ember;
                ring.a = 0.75f;
                SandstormChampionAssetManager.PlaySandBurst(at, SandstormChampionConfig.NovaRadius, 36, ring);
                BossRushFxKit.PlayBurst(at + Vector3.up * (2.25f * CampaignTuning.FinalBossScale),
                    BossRushFxKit.Glint(SandstormChampionConfig.EyeColor, 3.2f, 0.22f));
                if (_phase == 3)
                {
                    BossRushFxBurst fall = BossRushFxKit.Dust(SandstormChampionConfig.SandDark, 24);
                    fall.Radial = false;
                    fall.FlatOnGround = false;
                    fall.ShapeRadius = 1.2f;
                    fall.SpeedMin = 0.5f;
                    fall.SpeedMax = 2f;
                    fall.Gravity = 1.1f;
                    fall.SizeMin = 0.9f;
                    fall.SizeMax = 1.6f;
                    fall.LifeMin = 0.9f;
                    fall.LifeMax = 1.4f;
                    BossRushFxKit.PlayBurst(at + Vector3.up * 2.4f, fall);
                }
                SandstormChampionAssetManager.ShakeNear(at, 0.38f, 32f);
            }
            catch { /* 同上 */ }
        }

        /// <summary>冲锋撞上玩家：一记顺冲锋方向喷出的砂浪 + 火星亮芯 + 重震。只在真实触发伤害的那一下播放。</summary>
        private static void PlayDashImpact(Vector3 at, Vector3 direction)
        {
            try
            {
                Vector3 point = at + Vector3.up;
                BossRushFxKit.PlayBurst(point, BossRushFxKit.Glint(SandstormChampionConfig.Ember, 1.6f, 0.1f));
                BossRushFxBurst spray = BossRushFxKit.Dust(SandstormChampionConfig.Sand, 12);
                spray.Radial = false;
                spray.FlatOnGround = false;
                spray.Cone = 30f;
                spray.Direction = direction + Vector3.up * 0.35f;
                spray.SpeedMin = 5f;
                spray.SpeedMax = 10f;
                spray.Drag = 4f;
                spray.SizeMin = 0.5f;
                spray.SizeMax = 0.9f;
                BossRushFxKit.PlayBurst(point, spray);
                BossRushFxBurst sparks = BossRushFxKit.Sparks(SandstormChampionConfig.Ember, 14);
                sparks.Cone = 35f;
                sparks.Direction = direction + Vector3.up * 0.3f;
                sparks.SpeedMin = 7f;
                sparks.SpeedMax = 13f;
                sparks.Stretch = 0.06f;
                BossRushFxKit.PlayBurst(point, sparks);
                SandstormChampionAssetManager.ShakeNear(at, 0.3f, 4f);
            }
            catch { /* 同上 */ }
        }
    }
}
