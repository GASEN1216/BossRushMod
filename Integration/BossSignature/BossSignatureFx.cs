// ============================================================================
// BossSignatureFx.cs - 三只自定义 Boss 招牌打法的共用特效底子
// ============================================================================
// 口径（owner 2026-12-22：「特效一定要高级高端大气」）：
//   慢、沉、有重量。底下一层墨把地面压暗，光只在墨上走；颜色只用墨、朱砂、余烬金、金白、月白。
//   每个必杀都有起、承、落、余：起手时声光一起到，落地前全场暗一拍，落地后灰和余温再留两三秒。
//   画面的前沿就是判定的前沿（BossSignatureRules 同一份函数），地上的线画到哪就打到哪。
// 结构：
//   BossSignatureStage  一段演出的根：Boss 倒下、停用、换关时自己淡出；落地以后（Landed）不再看 Boss，把余韵演完。
//   BossSignatureTell   三只共用的必杀提示：眼里一道横着的朱砂光 + 一声钟。看见它就准备躲。
//   BossFxFan           贴地扇面（顶点色），龙息和谢幕的刀路用。
//   BossFxCrack         地上的裂纹：墨底 + 余温。
// 贴图借百兽志手绘图集（BestiaryFxAtlas）与祝融喷火的序列帧（ZhurongFlameTextures），取不到的那一层不画。
// ============================================================================

using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace BossRush
{
    internal abstract class BossSignatureStage : MonoBehaviour
    {
        /// <summary>演出最长多久（秒）：调用方中途断了也会自己收掉。</summary>
        protected float SafetySeconds = 14f;
        protected float Age;
        /// <summary>这一下已经落地：Boss 倒了也把余韵演完。</summary>
        protected bool Landed;

        private MonoBehaviour owner;
        private Health health;
        private LevelManager level;
        private bool ended;

        internal static T Open<T>(string name, Vector3 at, MonoBehaviour owner, CharacterMainControl boss) where T : BossSignatureStage
        {
            GameObject go = new GameObject("BossRush_" + name);
            go.transform.position = at;
            T stage = go.AddComponent<T>();
            stage.owner = owner;
            stage.health = boss != null ? boss.Health : null;
            stage.level = LevelManager.Instance;
            return stage;
        }

        /// <summary>收掉：正在演的部分在 seconds 内淡尽，粒子走完自己的寿命。</summary>
        internal void End(float seconds)
        {
            if (ended || this == null) return;
            ended = true;
            enabled = false;
            OnEnding();
            ArenaTrialsFx.Retire(gameObject, seconds);
        }

        protected virtual void OnEnding() { }
        protected abstract void Tick(float dt);

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || ended) return;
            if (!ReferenceEquals(level, LevelManager.Instance) || SceneLoader.IsSceneLoading) { Destroy(gameObject); return; }
            if (!Landed && (owner == null || !owner.isActiveAndEnabled || health == null || health.IsDead)) { End(0.4f); return; }
            Age += dt;
            try { Tick(dt); }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] " + name + " 演出出错: " + e.Message);
                End(0.2f);
                return;
            }
            if (Age > SafetySeconds) End(0.5f);
        }
    }

    internal static class BossSignatureFx
    {
        internal static readonly Color Ink = new Color(0.045f, 0.035f, 0.035f, 1f);
        internal static readonly Color Cinnabar = new Color(0.92f, 0.17f, 0.07f, 1f);
        /// <summary>烧红的地面：比朱砂更深更纯，铺大面积时不会被场上的偏色压成土黄。</summary>
        internal static readonly Color Coal = new Color(0.8f, 0.05f, 0.06f, 1f);
        internal static readonly Color Ember = new Color(1f, 0.46f, 0.13f, 1f);
        internal static readonly Color Gold = new Color(1f, 0.74f, 0.36f, 1f);
        internal static readonly Color GoldWhite = new Color(1f, 0.93f, 0.8f, 1f);
        internal static readonly Color MoonWhite = new Color(0.84f, 0.88f, 0.94f, 1f);
        /// <summary>女巫的冷灰紫，压得很暗，只做晕。</summary>
        internal static readonly Color Dusk = new Color(0.42f, 0.36f, 0.5f, 1f);
        internal static readonly Color Smoke = new Color(0.16f, 0.13f, 0.12f, 1f);

        internal static Color A(Color c, float alpha) { return new Color(c.r, c.g, c.b, Mathf.Clamp01(alpha)); }

        internal static float Smooth(float k) { return BossRushUI.SmoothStep(Mathf.Clamp01(k)); }
        internal static float EaseOut(float k) { k = Mathf.Clamp01(k); return 1f - (1f - k) * (1f - k); }
        internal static float EaseIn(float k) { k = Mathf.Clamp01(k); return k * k; }

        // ---------------- 贴图预热 ----------------

        /// <summary>火焰序列帧推进一步（按帧分摊）。进入能放必杀的阶段才调；返回好了没有。</summary>
        internal static bool Warm()
        {
            return ZhurongFlameTextures.Ready || ZhurongFlameTextures.Build(ZhurongFlameTextures.BuildBudgetMilliseconds);
        }

        /// <summary>一帧推一步直到好了为止；进入能放必杀的阶段时由 Boss 自己挂上。</summary>
        internal static System.Collections.IEnumerator WarmUp()
        {
            while (!Warm()) yield return null;
        }

        // ---------------- 命中 ----------------

        /// <summary>打在身上的那一下：一道短亮光加一把迸开的火星，不画球也不画圈。</summary>
        internal static void Hit(Vector3 at, Color color)
        {
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(color, 2.4f, 0.14f));
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(color, 14));
        }

        // ---------------- 贴地 ----------------

        /// <summary>地上的墨晕：把地面压暗，上面的光才亮得起来。</summary>
        internal static SpriteRenderer Wash(Transform parent, float radius)
        {
            SpriteRenderer r = ArenaTrialsFx.FlatSoft(parent, "InkWash", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            ArenaTrialsFx.SetRadius(r, radius, ArenaTrialsFx.SoftRadius);
            return r;
        }

        internal static SpriteRenderer Flat(Transform parent, string name, BestiaryFxTex tex, BossRushFxBlend blend, float gain, float radius, float lift, out float visible)
        {
            SpriteRenderer r = BestiaryFxAtlas.Flat(parent, name, tex, blend, gain, out visible);
            if (r == null) return null;
            ArenaTrialsFx.SetRadius(r, radius, visible);
            Vector3 p = r.transform.localPosition;
            r.transform.localPosition = new Vector3(p.x, p.y + lift, p.z);
            return r;
        }

        /// <summary>地上的线：points 首尾相接，墨底在下、光在上由 order 定。</summary>
        internal static LineRenderer Line(Transform parent, string name, BossRushFxBlend blend, float gain, float width, int order)
        {
            LineRenderer line = ArenaTrialsFx.GroundLine(parent, name, blend, gain, width, order);
            return line;
        }

        /// <summary>把一条闭合的线摆成半径 radius 的圆。</summary>
        internal static void Circle(LineRenderer line, Vector3 center, float radius, int segments, float lift)
        {
            if (line == null) return;
            if (line.positionCount != segments) { line.loop = true; line.positionCount = segments; }
            float y = center.y + ArenaTrialsFx.GroundLift + lift;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                line.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * radius, y, center.z + Mathf.Sin(a) * radius));
            }
        }

        // ---------------- 朝镜头 ----------------

        /// <summary>朝镜头的精灵（眼光、亮芯），每帧由调用方 Face。</summary>
        internal static SpriteRenderer Board(Transform parent, string name, Sprite sprite, BossRushFxBlend blend, float gain)
        {
            Material material = sprite != null ? BossRushFxKit.GetSpriteMaterial(sprite, blend, gain) : null;
            if (material == null) return null;
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            SpriteRenderer r = go.AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sharedMaterial = material;
            r.color = Color.clear;
            r.sortingOrder = 6;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        internal static void Face(SpriteRenderer r, Quaternion view, float width, float height, Color color, float alpha)
        {
            if (r == null) return;
            r.transform.rotation = view;
            r.transform.localScale = new Vector3(Mathf.Max(0.001f, width), Mathf.Max(0.001f, height), 1f);
            r.color = A(color, alpha);
        }

        internal static Quaternion ViewRotation()
        {
            GameCamera camera = GameCamera.Instance;
            return camera != null && camera.renderCamera != null ? camera.renderCamera.transform.rotation : Quaternion.Euler(50f, 0f, 0f);
        }

        // ---------------- 火与烟（祝融那套序列帧，预乘混合：同一颗又发光又挡光） ----------------

        /// <summary>
        /// 世界空间的火团发射器：调用方逐颗 Emit。gain 是火的亮度；烧到后半段发暗成烟。
        /// 序列帧还没好时返回 null（这一层不画）。
        /// </summary>
        internal static ParticleSystem Flames(Transform parent, string name, int max, float gain, float growTo)
        {
            if (ZhurongFlameTextures.Flame == null) return null;
            ParticleSystem ps = Sheet(parent, name, ZhurongFlameTextures.Flame, gain, max, growTo, 20f);
            Envelope(ps, Color.white, new[] { 0f, 1f, 0.4f, 0.85f, 0.7f, 0.3f, 1f, 0f }, new[] { 0f, 0f, 0.07f, 0.5f, 0.6f, 0.46f, 1f, 0f });
            return ps;
        }

        /// <summary>火烧过之后的烟：几乎不发光，主要挡光。</summary>
        internal static ParticleSystem Smokes(Transform parent, string name, int max, float growTo, float density)
        {
            if (ZhurongFlameTextures.Smoke == null) return null;
            ParticleSystem ps = Sheet(parent, name, ZhurongFlameTextures.Smoke, 1f, max, growTo, 12f);
            Envelope(ps, new Color(0.06f, 0.047f, 0.04f, 1f), new[] { 0f, 0.6f, 0.4f, 1f, 1f, 0f }, new[] { 0f, 0f, 0.2f, density, 0.6f, density * 0.7f, 1f, 0f });
            return ps;
        }

        internal const float FireDrag = 2.4f;

        private static ParticleSystem Sheet(Transform parent, string name, Texture texture, float gain, int max, float growTo, float fps)
        {
            Material material = BossRushFxKit.GetMaterial(BossRushFxBlend.Premultiplied, texture, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, Vector3.zero, material, max, true);
            if (ps == null) return null;
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder = 7;
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = sheet.numTilesY = ZhurongFlameTextures.Tiles;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.timeMode = ParticleSystemAnimationTimeMode.FPS;
            sheet.fps = fps;
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f);
            Grow(ps, growTo);
            Turn(ps, 35f);
            Drag(ps, FireDrag);
            ps.Play(true);
            return ps;
        }

        /// <summary>手绘贴图的世界空间发射器（灰片、尘团、雾）。</summary>
        internal static ParticleSystem Hand(Transform parent, string name, BestiaryFxTex tex, BossRushFxBlend blend, float gain, int max,
            Color main, float fadeIn, float growTo, float spin)
        {
            Material material = BestiaryFxAtlas.MaterialOf(tex, blend, gain);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, Vector3.zero, material, max, true);
            if (ps == null) return null;
            BossRushFxKit.ApplyTileSheet(ps, BestiaryFxAtlas.TilesOf(tex));
            Tint(ps, main, main, A(main, 0f), fadeIn);
            Grow(ps, growTo);
            if (spin > 0f) Turn(ps, spin);
            ps.Play(true);
            return ps;
        }

        /// <summary>拉长的火星：亮芯，沿飞行方向拖成一道。</summary>
        internal static ParticleSystem Streaks(Transform parent, string name, int max, Color main, float stretch)
        {
            Material material = BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, parent, Vector3.zero, material, max, true);
            if (ps == null) return null;
            Tint(ps, GoldWhite, main, A(main, 0f), 0f);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = stretch;
            renderer.lengthScale = 1f;
            renderer.cameraVelocityScale = 0f;
            ps.Play(true);
            return ps;
        }

        internal static void Put(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life)
        {
            if (ps == null) return;
            ParticleSystem.EmitParams p = new ParticleSystem.EmitParams();
            p.position = at;
            p.velocity = velocity;
            p.startSize = size;
            p.startLifetime = life;
            ps.Emit(p, 1);
        }

        /// <summary>一团火或烟：朝镜头挪开半个身位再放，大团贴着地也不会被地面齐齐切掉一截。</summary>
        internal static void Billow(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life)
        {
            if (ps == null) return;
            if (viewFrame != Time.frameCount) { viewFrame = Time.frameCount; viewForward = ViewRotation() * Vector3.forward; }
            Put(ps, at - viewForward * (size * 1.3f), velocity, size, life);
        }

        private static int viewFrame = -1;
        private static Vector3 viewForward = Vector3.down;

        internal static void Tint(ParticleSystem ps, Color core, Color main, Color end, float fadeIn)
        {
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = BossRushFxKit.FadeGradient(core, main, end, fadeIn);
        }

        internal static void Grow(ParticleSystem ps, float to)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f, 0f, (to - 1f) * 2f), new Keyframe(1f, to, 0f, 0f)));
        }

        internal static void Turn(ParticleSystem ps, float degrees)
        {
            ParticleSystem.MainModule main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.RotationOverLifetimeModule rotation = ps.rotationOverLifetime;
            rotation.enabled = true;
            rotation.z = new ParticleSystem.MinMaxCurve(-degrees * Mathf.Deg2Rad, degrees * Mathf.Deg2Rad);
        }

        internal static void Drag(ParticleSystem ps, float drag)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = new ParticleSystem.MinMaxCurve(1000f);
            limit.dampen = 0f;
            limit.drag = new ParticleSystem.MinMaxCurve(drag);
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }

        /// <summary>飘：慢慢左右晃着落（灰片）。</summary>
        internal static void Flutter(ParticleSystem ps, float strength, float frequency)
        {
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = strength;
            noise.frequency = frequency;
            noise.quality = ParticleSystemNoiseQuality.Medium;
        }

        /// <summary>亮度与挡光各走各的包络（时间, 值）；亮度是线性倍数，写进渐变前换成 sRGB。</summary>
        private static void Envelope(ParticleSystem ps, Color tint, float[] brightness, float[] alpha)
        {
            if (ps == null) return;
            GradientColorKey[] colors = new GradientColorKey[brightness.Length / 2];
            for (int i = 0; i < colors.Length; i++)
            {
                float k = brightness[i * 2 + 1];
                colors[i] = new GradientColorKey(new Color(Mathf.LinearToGammaSpace(tint.r * k), Mathf.LinearToGammaSpace(tint.g * k),
                    Mathf.LinearToGammaSpace(tint.b * k)), brightness[i * 2]);
            }
            GradientAlphaKey[] alphas = new GradientAlphaKey[alpha.Length / 2];
            for (int i = 0; i < alphas.Length; i++) alphas[i] = new GradientAlphaKey(alpha[i * 2 + 1], alpha[i * 2]);
            Gradient gradient = new Gradient();
            gradient.SetKeys(colors, alphas);
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(gradient);
        }

        /// <summary>这个渲染器是不是身体或手里的东西：光环、暗场罩这类套在身上的大网格不算。</summary>
        internal static bool IsBody(Renderer renderer, bool hiddenToo = false)
        {
            if (renderer == null || !hiddenToo && !renderer.enabled || renderer is ParticleSystemRenderer) return false;
            Vector3 e = renderer.bounds.extents;
            return e.x < 2.8f && e.y < 2.8f && e.z < 2.8f;
        }

        /// <summary>官方画角色的那一层。真身被视野遮住时官方把她的渲染器挪到不画的层，照抄会连影子一起没了。</summary>
        internal static int CharacterLayer { get { return LayerMask.NameToLayer("Character"); } }

        // ---------------- 灯与声 ----------------

        internal static Light Lamp(Transform parent, Vector3 local, Color color, float range)
        {
            GameObject go = new GameObject("Lamp");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        /// <summary>新武器那一套火焰音效里的一条，在 at 处放一声。</summary>
        internal static void WeaponSound(string file, Vector3 at)
        {
            try
            {
                GameObject emitter = new GameObject("BossRush_SignatureSfx");
                emitter.transform.position = at;
                BossRushInkSkin.PlaySfxAtPath(file, emitter, NewWeaponSfx.ResolvePath(file));
                UnityEngine.Object.Destroy(emitter, 8f);
            }
            catch (Exception e) { ModBehaviour.DevLog("[BossSignature] [WARNING] 声音: " + e.Message); }
        }

        internal static void Sound(string inkSfx, Vector3 at)
        {
            try { ArenaTrialsFx.SoundAt(inkSfx, at); }
            catch (Exception e) { ModBehaviour.DevLog("[BossSignature] [WARNING] 声音: " + e.Message); }
        }
    }

    /// <summary>
    /// 三只共用的必杀提示：Boss 眼里一道横着的朱砂光。0.08 秒内拉满再收短，一直亮到出手，最后一拍收成一点。
    /// 起的时候一声钟；哪只 Boss 都是同一种光、同一声钟，看见就准备躲。
    /// </summary>
    internal sealed class BossSignatureTell : BossSignatureStage
    {
        private CharacterMainControl boss;
        private Transform head;
        private SpriteRenderer streak, core, halo, star;
        private Light lamp;
        private float seconds;

        internal static void Say(CharacterMainControl boss, string line, float duration = 2.2f)
        {
            if (boss == null) return;
            try { Duckov.UI.DialogueBubbles.DialogueBubblesManager.Show(line, boss.transform, 2.2f, false, false, -1f, duration).Forget(); }
            catch (Exception e) { ModBehaviour.DevLog("[BossSignature] [WARNING] 首领台词显示失败: " + e.Message); }
        }

        internal static BossSignatureTell Begin(CharacterMainControl boss, MonoBehaviour owner, float seconds)
        {
            if (boss == null) return null;
            try
            {
                BossSignatureTell tell = Open<BossSignatureTell>("SignatureTell", boss.transform.position, owner, boss);
                tell.Build(boss, seconds);
                BossSignatureFx.Sound(BossRushInkSkin.SfxTempleBell, boss.transform.position);
                return tell;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[BossSignature] [WARNING] 必杀提示: " + e.Message);
                return null;
            }
        }

        private void Build(CharacterMainControl target, float windup)
        {
            boss = target;
            seconds = Mathf.Max(0.3f, windup);
            SafetySeconds = seconds + 1f;
            head = target.characterModel != null ? target.characterModel.HelmatSocket : null;
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            streak = BossSignatureFx.Board(transform, "Streak", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            core = BossSignatureFx.Board(transform, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            star = BossSignatureFx.Board(transform, "Star", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            lamp = BossSignatureFx.Lamp(transform, Vector3.zero, BossSignatureFx.Cinnabar, 3.6f);
            Follow();
        }

        private void Follow()
        {
            if (boss == null) return;
            Vector3 at = head != null ? head.position : boss.transform.position + Vector3.up * 1.6f;
            Vector3 toward = boss.CurrentAimDirection;
            toward.y = 0f;
            // 往镜头那边提一点，别埋进头盔里
            transform.position = at + toward.normalized * 0.22f - BossSignatureFx.ViewRotation() * Vector3.forward * 0.35f;
        }

        protected override void Tick(float dt)
        {
            Follow();
            float k = Age / seconds;
            if (k >= 1f) { End(0.12f); return; }
            Quaternion view = BossSignatureFx.ViewRotation();
            float open = Age < 0.08f ? Age / 0.08f : 1f;
            float settle = Mathf.Lerp(1f, 0.52f, BossSignatureFx.EaseOut((Age - 0.08f) / 0.35f));
            float close = 1f - BossSignatureFx.EaseIn((k - 0.86f) / 0.14f);
            float breathe = 0.86f + 0.14f * Mathf.Sin(Age * 11f);
            float width = 4.6f * open * settle * close;
            BossSignatureFx.Face(streak, view, width, 0.085f * (0.6f + 0.4f * close), Color.Lerp(BossSignatureFx.Cinnabar, BossSignatureFx.Gold, 0.18f), open * breathe);
            BossSignatureFx.Face(core, view, 0.34f, 0.2f, BossSignatureFx.GoldWhite, open * breathe);
            BossSignatureFx.Face(halo, view, 1.7f * settle + 0.4f, 1.1f * settle + 0.3f, BossSignatureFx.Cinnabar, 0.4f * open * breathe);
            BossSignatureFx.Face(star, view, 0.9f * settle * close, 0.9f * settle * close, BossSignatureFx.Cinnabar, 0.5f * open * close);
            if (lamp != null) lamp.intensity = 2.4f * open * settle * breathe;
        }
    }

    /// <summary>贴地扇面：顶点色控制每一处多亮，边沿两道线。龙息扫过哪、刀会落到哪。</summary>
    internal sealed class BossFxFan
    {
        private const int Segments = 36, Rings = 5;
        private static readonly float[] RingAt = { 0.06f, 0.3f, 0.62f, 0.9f, 1f };
        private static readonly float[] RingAlpha = { 0f, 0.32f, 0.62f, 1f, 0f };
        private readonly Color32[] colors = new Color32[(Segments + 1) * Rings];
        private readonly Mesh mesh;
        private readonly MeshRenderer renderer;
        internal readonly Transform Root;

        /// <summary>tex 给一张环形手绘图（笔刷圈、雾圈）时，扇面顺着它的笔势取样：亮面有丝有断，不是一块平涂。</summary>
        internal BossFxFan(Transform parent, string name, float radius, float halfAngle, BossRushFxBlend blend, float gain, float lift, int order, BestiaryFxTex? tex = null)
        {
            GameObject go = new GameObject(name);
            Root = go.transform;
            Root.SetParent(parent, false);
            Root.localPosition = new Vector3(0f, ArenaTrialsFx.GroundLift + lift, 0f);
            mesh = new Mesh { name = "BossFxFan", hideFlags = HideFlags.HideAndDontSave };
            Vector3[] vertices = new Vector3[colors.Length];
            Vector2[] uv = new Vector2[colors.Length];
            int[] triangles = new int[Segments * (Rings - 1) * 6];
            int t = 0;
            for (int s = 0; s <= Segments; s++)
            {
                float a = Mathf.Lerp(-halfAngle, halfAngle, s / (float)Segments) * Mathf.Deg2Rad, grain = Mathf.Lerp(-82f, 82f, s / (float)Segments) - 135f;
                Vector2 along = new Vector2(Mathf.Cos(grain * Mathf.Deg2Rad), Mathf.Sin(grain * Mathf.Deg2Rad));
                for (int r = 0; r < Rings; r++)
                {
                    int v = s * Rings + r;
                    vertices[v] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (RingAt[r] * radius);
                    uv[v] = tex.HasValue ? new Vector2(0.5f, 0.5f) + along * Mathf.Lerp(0.275f, 0.425f, RingAt[r]) : new Vector2(0.5f, 0.5f);
                    if (s == Segments || r == Rings - 1) continue;
                    triangles[t++] = v; triangles[t++] = v + 1; triangles[t++] = v + Rings;
                    triangles[t++] = v + 1; triangles[t++] = v + Rings + 1; triangles[t++] = v + Rings;
                }
            }
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(radius * 2f, 2f, radius * 2f));
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = tex.HasValue ? BestiaryFxAtlas.MaterialOf(tex.Value, blend, gain) : BossRushFxKit.GetMaterial(blend, Texture2D.whiteTexture, gain);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingOrder = order;
            Paint(Color.clear, 0f, 1f, 0f);
        }

        /// <summary>
        /// 上色：alpha 是整体不透明度；head（0–1）是亮边走到扇面的几成处，走过的地方按 tail 留多少；
        /// head ≥ 1 时整面一样亮。side 是从左往右（1）还是反过来（−1）。
        /// </summary>
        internal void Paint(Color color, float alpha, float head, float tail, float side = 1f)
        {
            for (int s = 0; s <= Segments; s++)
            {
                float u = s / (float)Segments;
                if (side < 0f) u = 1f - u;
                float level = 1f;
                if (head < 1f)
                {
                    float d = head - u;
                    level = d < 0f ? Mathf.Clamp01(1f + d * 9f) : Mathf.Lerp(tail, 1f, Mathf.Clamp01(1f - d * 4f));
                }
                float edge = Mathf.Clamp01(Mathf.Min(s, Segments - s) / 2.5f);
                for (int r = 0; r < Rings; r++)
                    colors[s * Rings + r] = BossSignatureFx.A(color, alpha * level * RingAlpha[r] * (0.35f + 0.65f * edge));
            }
            mesh.colors32 = colors;
            renderer.enabled = alpha > 0.004f;
        }

        internal void Release() { if (mesh != null) UnityEngine.Object.Destroy(mesh); }
    }

    /// <summary>一圈笔触从脚下甩开：手绘的边有浓有淡，收得比冲得慢。</summary>
    internal sealed class BossFxBrushWave : MonoBehaviour
    {
        private SpriteRenderer light, ink;
        private float lightRadius, inkRadius, radius, seconds, age, turn;
        private Color color;

        internal static void Launch(Vector3 at, float radius, Color color, float seconds)
        {
            GameObject go = new GameObject("BossRush_BrushWave");
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            BossFxBrushWave wave = go.AddComponent<BossFxBrushWave>();
            wave.radius = radius;
            wave.color = color;
            wave.seconds = Mathf.Max(0.1f, seconds);
            wave.turn = UnityEngine.Random.value < 0.5f ? -140f : 140f;
            wave.ink = BossSignatureFx.Flat(go.transform, "Ink", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.2f, 0.01f, out wave.inkRadius);
            wave.light = BossSignatureFx.Flat(go.transform, "Light", BestiaryFxTex.BrushRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.2f, 0.03f, out wave.lightRadius);
            wave.Paint(0f);
        }

        private void Paint(float dt)
        {
            float k = age / seconds, r = Mathf.Lerp(0.3f, radius, BossSignatureFx.EaseOut(k / 0.55f));
            ArenaTrialsFx.SetRadius(ink, r, inkRadius);
            ArenaTrialsFx.SetRadius(light, r * 0.97f, lightRadius);
            ArenaTrialsFx.Spin(light, turn * dt * (1f - k));
            ArenaTrialsFx.Spin(ink, turn * 0.6f * dt * (1f - k));
            ArenaTrialsFx.Tint(ink, BossSignatureFx.Ink, 0.7f * (1f - BossSignatureFx.Smooth((k - 0.35f) / 0.65f)));
            ArenaTrialsFx.Tint(light, color, 0.45f * (1f - BossSignatureFx.Smooth((k - 0.12f) / 0.5f)));
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= seconds) { Destroy(gameObject); return; }
            Paint(Time.deltaTime);
        }
    }

    /// <summary>地上的一道裂纹：墨底撑开、余温在里面走。点从外往里排，Reveal 从外往里长。</summary>
    internal sealed class BossFxCrack
    {
        private readonly Vector3[] points;
        private readonly LineRenderer dark, hot;
        private readonly float width;

        internal BossFxCrack(Transform parent, Vector3 outer, Vector3 inner, float jitter, float width, int count)
        {
            this.width = width;
            points = new Vector3[Mathf.Max(3, count)];
            Vector3 along = inner - outer;
            Vector3 side = Vector3.Cross(Vector3.up, along.normalized);
            float lean = 0f;
            for (int i = 0; i < points.Length; i++)
            {
                float k = i / (float)(points.Length - 1);
                lean = Mathf.Lerp(lean, UnityEngine.Random.Range(-jitter, jitter), 0.45f);
                points[i] = outer + along * k + side * (lean * Mathf.Sin(k * Mathf.PI));
            }
            dark = BossSignatureFx.Line(parent, "CrackInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, width * 3.4f, 1);
            hot = BossSignatureFx.Line(parent, "CrackHeat", BossRushFxBlend.Additive, BossRushFxKit.GainBright, width, 3);
            Taper(dark);
            Taper(hot);
        }

        private static void Taper(LineRenderer line)
        {
            if (line != null) line.widthCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(0.35f, 0.7f), new Keyframe(0.75f, 1f), new Keyframe(1f, 0.8f));
        }

        /// <summary>长到几成（0–1）。</summary>
        internal void Reveal(float k)
        {
            float f = Mathf.Clamp01(k) * (points.Length - 1);
            int whole = Mathf.FloorToInt(f), n = Mathf.Min(points.Length, whole + 2);
            Grow(dark, n, whole, f - whole);
            Grow(hot, n, whole, f - whole);
        }

        private void Grow(LineRenderer line, int n, int whole, float rest)
        {
            if (line == null) return;
            line.positionCount = n;
            for (int i = 0; i < n; i++)
                line.SetPosition(i, i <= whole ? points[i] : Vector3.Lerp(points[whole], points[i], rest));
        }

        internal void Show(float ink, Color heat, float level, float swell)
        {
            ArenaTrialsFx.Tint(dark, BossSignatureFx.Ink, ink);
            ArenaTrialsFx.Tint(hot, heat, level);
            if (hot != null) hot.widthMultiplier = width * swell;
        }
    }
}
