using System;
using System.Threading;
using UnityEngine;

namespace BossRush
{
    /// <summary>出击中的首发粒子、点光、音效和线条；未用的对象在结束出击或卸载时回收。</summary>
    internal static class BestiaryFxPreparation
    {
        private static int preparedImpactLayers;
        private static ParticleSystem stagedEmbers;
        private static readonly ParticleSystem[] stagedFire = new ParticleSystem[ArenaTrialsFx.ImpactLayerCount];
        private static GameObject stagedSound;
        private static Light stagedFlash;
        private static string firePath;
        private static int preparationOwner;
        private static int methodsReady;
        private static BestiaryFxRingWave stagedInkRing;
        private static BestiaryFxBeamFade stagedFlareBeam;

        internal static void FireImpact(Vector3 at, float radius)
        {
            var light = stagedFlash;
            stagedFlash = null;
            try
            {
                ArenaTrialsFx.PlayImpact(at, ArenaTrialsFx.EmberDeep, radius, 16, BestiaryAbilityFx.HazeColor(BestiaryFxStyle.Fire), stagedFire, light);
            }
            finally
            {
                if (light != null && !light.gameObject.activeSelf) UnityEngine.Object.Destroy(light.gameObject);
            }
        }

        internal static void FireSound(Vector3 at)
        {
            var emitter = stagedSound;
            stagedSound = null;
            if (emitter == null)
            {
                ArenaTrialsFx.SoundAt(BossRushInkSkin.SfxEmberFlare, at);
                return;
            }
            emitter.transform.position = at;
            emitter.SetActive(true);
            try { BossRushInkSkin.PlaySfxAtPath(BossRushInkSkin.SfxEmberFlare, emitter, firePath); }
            finally { UnityEngine.Object.Destroy(emitter, 8f); }
        }

        internal static BestiaryFxRingWave TakeInkRing()
        {
            var ring = stagedInkRing;
            stagedInkRing = null;
            return ring;
        }

        internal static BestiaryFxBeamFade TakeFlareBeam()
        {
            var beam = stagedFlareBeam;
            stagedFlareBeam = null;
            return beam;
        }

        // Mono 首次调用的编译也占用游戏线程。工作线程只处理托管方法句柄，不访问场景、材质或音频实例。
        private static void StartMethodPreparation()
        {
            if (Volatile.Read(ref methodsReady) != 0) return;
            int owner = Interlocked.Increment(ref preparationOwner);
            ThreadPool.QueueUserWorkItem(_ => PrepareManagedMethods(owner));
        }

        private static void PrepareManagedMethods(int owner)
        {
            try
            {
                Func<bool> active = () => owner == Volatile.Read(ref preparationOwner);
                if (!active()) return;
                BossRushFxKit.PrepareBurstCode();
                // 用已知的委托指向 Mod 自己的生产方法，改签名时编译器会指出对应入口。
                var methods = new Delegate[]
                {
                    (Action<Vector3, float>)FireImpact, (Action<Vector3>)FireSound, (Action<Vector3, float>)PlayFireEmbers,
                    (Action<Vector3, Color, float, int, Color>)ArenaTrialsFx.Impact,
                    (Action<Vector3, Color, float, int, Color, ParticleSystem[], Light>)ArenaTrialsFx.PlayImpact,
                    (Action<Vector3, Color, float, float, float>)ArenaTrialsFx.Flash,
                    (Action<Light, Vector3, Color, float, float, float>)ArenaTrialsFx.PlayFlash,
                    (Action<string, Vector3>)ArenaTrialsFx.SoundAt,
                    (Action<ParticleSystem, Vector3>)BossRushFxKit.StartBurst,
                    (Func<Vector3, BossRushFxBurst, ParticleSystem>)BossRushFxKit.PlayBurst,
                    (Func<Light, float, float, float, float, float, BossRushFxLightFade>)BossRushFxLightFade.Attach,
                    (Action<string, GameObject>)BossRushInkSkin.PlaySfxAt,
                    (Action<string, GameObject, string>)BossRushInkSkin.PlaySfxAtPath
                };
                foreach (Delegate method in methods)
                {
                    if (!active()) return;
                    method.Method.MethodHandle.GetFunctionPointer();
                }
                if (!active()) return;
                foreach (Delegate method in BestiaryAbilityFx.ShotMethods())
                {
                    if (!active()) return;
                    method.Method.MethodHandle.GetFunctionPointer();
                }
                if (active()) BossRushOfficialAudio.PrepareCustomSfxMethods(active);
                if (active()) Volatile.Write(ref methodsReady, 1);
            }
            catch (Exception) { } // 不能提前编译的运行时仍可在真正出招时正常执行。
        }

        /// <summary>第 0 步是方法预编译，后面 31 项一帧一项。</summary>
        private const int PreparedLayers = 32;

        // 活动出击每帧准备一项。位置、半径、播放与随机光效均留到实际触发时。
        internal static void PrepareNextLayer()
        {
            if (preparedImpactLayers >= PreparedLayers) return;
            try
            {
                int layer = preparedImpactLayers++ - 1;
                if (layer < 0)
                {
                    StartMethodPreparation();
                    return;
                }
                switch (layer)
                {
                    case 0: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright); break;
                    case 1: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 2: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Wisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 3: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Star, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 4: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.Ash2x2, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 5: stagedEmbers = BossRushFxKit.CreateInactiveBurst(BestiaryAbilityFx.FireEmbers(1f)); break;
                    case 6: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 7: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.TrailStrip, BossRushFxBlend.Additive, BossRushFxKit.GainBright); break;
                    case 8: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Shard, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 9: stagedInkRing = BestiaryFxRingWave.PrepareInk(); break;
                    case 10: stagedFlareBeam = BestiaryFxBeamFade.PrepareFlare(); break;
                    case 11:
                    case 12:
                    case 13:
                    case 14:
                        int index = layer - 11;
                        stagedFire[index] = BossRushFxKit.CreateInactiveBurst(ArenaTrialsFx.ImpactLayer(index, ArenaTrialsFx.EmberDeep,
                            1f, 16, BestiaryAbilityFx.HazeColor(BestiaryFxStyle.Fire)));
                        break;
                    case 15:
                        stagedSound = new GameObject("BossRush_TrialSfx");
                        stagedSound.SetActive(false);
                        stagedSound.AddComponent<Duckov.AudioObject>();
                        break;
                    case 16:
                        stagedFlash = ArenaTrialsFx.PrepareFlash();
                        break;
                    case 17:
                        if (BossRushOfficialAudio.HasPostCustomSfx) firePath = BossRushInkSkin.ResolveSfxFile(BossRushInkSkin.SfxEmberFlare);
                        break;
                    // 各种材质落地时才用到的图：不提前做好，第一次出招那一帧要现画、现读，卡一下看得出来。
                    case 18: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.GroundFogRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 19: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, BossRushFxKit.GainSoft); break;
                    case 20: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.ArcSpark, BossRushFxBlend.Additive, BossRushFxKit.GainHot); break;
                    case 21: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 22: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 23: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Snowflake, BossRushFxBlend.Additive, BossRushFxKit.GainBright); break;
                    case 24: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Leaf, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 25: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Bubble, BossRushFxBlend.Additive, BossRushFxKit.GainSoft); break;
                    case 26: BossRushFxKit.GetShapeMaterial(BossRushParticleShape.Ripple, BossRushFxBlend.Additive, BossRushFxKit.GainSoft); break;
                    // 每一个预警都要的刻度符环、底晕和墨底，加上震地、落雷留下的焦土印。
                    case 27: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.RuneRingTicks, BossRushFxBlend.Additive, BossRushFxKit.GainBright); break;
                    case 28: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainSoft); break;
                    case 29: BossRushFxKit.GetSpriteMaterial(BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                    case 30: BestiaryFxAtlas.MaterialOf(BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft); break;
                }
            }
            catch (Exception e)
            {
                BestiaryAbilityFx.Warn("准备出击特效", e);
            }
        }

        internal static void PlayFireEmbers(Vector3 at, float spread)
        {
            ParticleSystem ps = stagedEmbers;
            if (ps == null)
            {
                BestiaryAbilityFx.Play(at, BestiaryAbilityFx.FireEmbers(spread));
                return;
            }
            stagedEmbers = null;
            try
            {
                var shape = ps.shape;
                shape.radius = Mathf.Max(0.05f, spread);
                BossRushFxKit.StartBurst(ps, at);
            }
            catch (Exception e)
            {
                if (ps != null) UnityEngine.Object.Destroy(ps.gameObject);
                BestiaryAbilityFx.Warn("发射灰烬", e);
            }
        }

        internal static void Release()
        {
            Interlocked.Increment(ref preparationOwner);
            firePath = null;
            if (stagedFlash != null) UnityEngine.Object.Destroy(stagedFlash.gameObject);
            stagedFlash = null;
            if (stagedSound != null) UnityEngine.Object.Destroy(stagedSound);
            stagedSound = null;
            for (int i = 0; i < stagedFire.Length; i++)
            {
                if (stagedFire[i] != null) UnityEngine.Object.Destroy(stagedFire[i].gameObject);
                stagedFire[i] = null;
            }
            if (stagedInkRing != null) UnityEngine.Object.Destroy(stagedInkRing.gameObject);
            if (stagedFlareBeam != null) UnityEngine.Object.Destroy(stagedFlareBeam.gameObject);
            stagedInkRing = null;
            stagedFlareBeam = null;
            if (stagedEmbers != null) UnityEngine.Object.Destroy(stagedEmbers.gameObject);
            stagedEmbers = null;
            preparedImpactLayers = 0;
        }
    }

    internal static partial class BestiaryAbilityFx
    {
        internal static Delegate[] ShotMethods()
        {
            return new Delegate[]
            {
                (Action<Vector3, BestiaryFxStyle, float, bool>)Impact, (Action<Vector3, BestiaryFxStyle>)HitPuff,
                (Action<Vector3, BestiaryFxStyle>)Emerge, (Action<Vector3, float, BestiaryFxStyle>)Whistle,
                (Action<Vector3, Vector3, BestiaryFxStyle>)Blink,
                (Func<Vector3, Vector3, BestiaryFxStyle, ParticleSystem>)BlinkWithDeparture,
                (Action<Vector3>)Spill, (Action<Vector3, Vector3, BestiaryFxStyle>)Beam,
                (Action<Vector3, Vector3, BestiaryFxStyle>)RushDust, (Action<Vector3, BestiaryFxStyle>)FrenzyFlare,
                (Action<Vector3, BestiaryFxStyle>)Splash, (Action<Vector3, BestiaryFxStyle>)Puff,
                (Func<BestiaryFxStyle, int, BossRushFxBurst>)Bits, (Func<BestiaryFxStyle, int, BossRushFxBurst>)Haze,
                (Func<BestiaryFxStyle, int, BossRushFxBurst>)Plume,
                (Func<Color, float, float, float, bool, BossRushFxBurst>)Wave,
                (Action<Vector3, BossRushFxBurst>)Play, (Func<Vector3, BossRushFxBurst, ParticleSystem>)TryPlayBurst
            };
        }
    }
}
