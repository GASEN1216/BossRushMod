// ============================================================================
// StormBossFx.cs - 岚化 Boss 新招的共用特效底子（在 BossSignatureFx 之上）
// ============================================================================
// 口径同三只自定义 Boss：慢、沉、有重量；墨把地面压暗，光只在墨上走；颜色按各家的料（锈、纸、炭、草、泥、药、冰、云、石），都压得暗。
//   StormBossStage   一招的演出根：招式自己画（Draw），Boss 倒下或招被打断时淡出，落地以后把余韵演完。
//   StormStroke      地上的一笔：墨打底、同一笔叠一层亮的，两侧细线是真实判定宽度。
//   StormArc         地上的一段弧或整圈：墨底 + 亮边，可以只画一段（留口子、慢慢围上）。
//   StormWeakSpot    断招的金光：亮在身前 / 身侧 / 脑后，脚下同一侧一道金弧告诉你站哪；攒得越满越亮。
// ============================================================================

using System;
using UnityEngine;

namespace BossRush
{
    /// <summary>一只 Boss 的料色：主色、亮色、尘色、溅起来的那张手绘图。</summary>
    internal struct StormInk
    {
        internal Color Main, Hot, Dust;
        internal BestiaryFxTex Splash;
        internal BestiaryFxStyle Style;

        internal StormInk(Color main, Color hot, Color dust, BestiaryFxTex splash, BestiaryFxStyle style)
        {
            Main = main; Hot = hot; Dust = dust; Splash = splash; Style = style;
        }

        internal static StormInk Of(string familyId)
        {
            switch (familyId)
            {
                case "gz_lair_rustslime": return new StormInk(new Color(0.8f, 0.34f, 0.12f), new Color(1f, 0.68f, 0.34f), new Color(0.3f, 0.17f, 0.1f), BestiaryFxTex.MudSplash, BestiaryFxStyle.Mud);
                case "wh_lair_stackworm": return new StormInk(new Color(0.86f, 0.62f, 0.32f), BossSignatureFx.GoldWhite, new Color(0.42f, 0.33f, 0.24f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);
                case "ls_lair_coalgolem": return new StormInk(BossSignatureFx.Ember, BossSignatureFx.Gold, new Color(0.14f, 0.12f, 0.12f), BestiaryFxTex.InkSplatter, BestiaryFxStyle.Fire);
                case "fm_lair_haystack": return new StormInk(BossSignatureFx.Ember, BossSignatureFx.Gold, new Color(0.52f, 0.42f, 0.2f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Fire);
                case "tg_lair_mudeel": return new StormInk(new Color(0.5f, 0.56f, 0.56f), BossSignatureFx.MoonWhite, new Color(0.22f, 0.19f, 0.16f), BestiaryFxTex.MudSplash, BestiaryFxStyle.Mud);
                case "jl_lair_vat": return new StormInk(new Color(0.46f, 0.7f, 0.5f), new Color(0.86f, 0.96f, 0.82f), new Color(0.2f, 0.26f, 0.22f), BestiaryFxTex.WaterSplash, BestiaryFxStyle.Acid);
                case "ta_lair_iceworm": return new StormInk(new Color(0.56f, 0.76f, 0.9f), new Color(0.93f, 0.97f, 1f), new Color(0.62f, 0.68f, 0.74f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Frost);
                case "sz_lair_thundercloud": return new StormInk(new Color(0.66f, 0.66f, 0.86f), BossSignatureFx.GoldWhite, new Color(0.2f, 0.2f, 0.26f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Lightning);
                case "si_lair_floatstone": return new StormInk(new Color(0.68f, 0.74f, 0.78f), BossSignatureFx.MoonWhite, new Color(0.44f, 0.42f, 0.38f), BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);
                default: return new StormInk(BossSignatureFx.Gold, BossSignatureFx.GoldWhite, BossSignatureFx.Smoke, BestiaryFxTex.MistPuff, BestiaryFxStyle.Dust);
            }
        }
    }

    /// <summary>一招的演出根：画法由招式自己给，寿命规矩同 BossSignatureStage。</summary>
    internal sealed class StormBossStage : BossSignatureStage
    {
        internal Action<float> Draw;
        /// <summary>收掉以后那零点几秒接着画：这一帧多久、还剩几成。统一的淡出只管图片、线、粒子和灯，自己建的网格不接着画就会定在原地，再一帧没掉。</summary>
        internal Action<float, float> After;
        /// <summary>收尾时招式要还的东西（借来的碰撞体、网格副本）。</summary>
        internal Action Closing;

        internal static StormBossStage Create(string name, Vector3 at, MonoBehaviour owner, CharacterMainControl boss, float safety)
        {
            StormBossStage stage = Open<StormBossStage>(name, at, owner, boss);
            stage.SafetySeconds = safety;
            return stage;
        }

        internal bool Done { get { return Landed; } }
        /// <summary>已经落地：Boss 倒了也把余韵演完。</summary>
        internal void Land() { Landed = true; }

        protected override void Tick(float dt) { if (Draw != null) Draw(dt); }
        protected override void OnEnding()
        {
            // 撤离、换图那一刻身上可能已经挂不上东西：挂不上就照旧直接收，别挡住后面的收场
            try { if (After != null) gameObject.AddComponent<StormBossAfter>().Draw = After; }
            catch (Exception) { }
        }

        // 淡出时还看得见借来的网格，真销毁那一刻才还。
        private void OnDestroy()
        {
            Action closing = Closing;
            Closing = null;
            if (closing != null) closing();
        }
    }

    /// <summary>演出收掉以后接着画几帧，快慢同 StormLordPane，两样一起淡干净。</summary>
    internal sealed class StormBossAfter : MonoBehaviour
    {
        internal const float Rate = 3.4f;
        internal Action<float, float> Draw;
        private float left = 1f;

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || left <= 0f) return;
            left = Mathf.MoveTowards(left, 0f, dt * Rate);
            try { Draw(dt, left); }
            catch (Exception e)
            {
                // 画不下去就当场收掉，别留半截在半空
                ModBehaviour.DevLog("[StormBoss] [WARNING] " + name + " 淡出出错: " + e.Message);
                Destroy(gameObject);
            }
        }
    }

    internal static class StormFx
    {
        internal static float Rnd(float a, float b) { return UnityEngine.Random.Range(a, b); }
        internal static Vector3 Dir(float degrees) { return Quaternion.Euler(0f, degrees, 0f) * Vector3.forward; }
        internal static Vector3 AnyDir() { return Dir(UnityEngine.Random.Range(0f, 360f)); }
        internal static Vector3 Side(Vector3 dir) { return new Vector3(dir.z, 0f, -dir.x); }

        /// <summary>招被打断，手里的石头、货箱松了劲：越掉越快，边掉边缩没。left 是还剩几成（见 StormBossAfter）。</summary>
        internal static void Shed(Transform thing, float dt, float left, float fall)
        {
            if (thing == null) return;
            thing.position += Vector3.down * (fall * (1f - left) * dt);
            thing.localScale *= left / (left + dt * StormBossAfter.Rate);
        }

        /// <summary>同一张手绘图撒一大把时，每颗深浅不同、左右随机翻，叠起来才有层次。</summary>
        internal static ParticleSystem Vary(ParticleSystem ps, float darkest)
        {
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(darkest, darkest, darkest, 1f), Color.white);
            ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
            if (renderer != null) renderer.flip = new Vector3(0.5f, 0f, 0f);
            return ps;
        }

        /// <summary>尘团发射器：贴着地滚的那一层。</summary>
        internal static ParticleSystem Dust(Transform root, StormInk ink, int max, float alpha = 0.5f, float grow = 1.7f)
        {
            return Puffs(root, "Dust", ink.Dust, Mathf.Min(0.95f, alpha * 1.25f), grow, max, 0);
        }

        /// <summary>
        /// 飘在空中的圆团：每颗转个随机角度。DustCloud 那张图底边是平的，只能贴着地单颗用，叠成一堆就成了一摞横木板。
        /// </summary>
        internal static ParticleSystem Puffs(Transform root, string name, Color color, float alpha, float grow, int max, int order)
        {
            ParticleSystem ps = Vary(BossSignatureFx.Hand(root, name, BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, max,
                BossSignatureFx.A(color, alpha), 0.12f, grow, 26f), 0.55f);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ps.GetComponent<ParticleSystemRenderer>().sortingOrder = order;
            return ps;
        }

        /// <summary>一笔长线：干笔贴图顺着线走，起笔重、收笔干，两头不是切断的。width 是笔画看得见的宽。</summary>
        internal static LineRenderer Brush(Transform parent, string name, BossRushFxBlend blend, float gain, float width, int order)
        {
            LineRenderer line = BossSignatureFx.Line(parent, name, blend, gain, width * 4.1f, order);
            Material material = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.BrushDryStroke, blend, gain);
            if (line == null || material == null) return line;
            line.sharedMaterial = material;
            line.numCapVertices = 0;
            return line;
        }

        /// <summary>溅起来的那一层：锈水、泥、药液甩成一团团墨点（各转各的），别的家族用自己的手绘图。落得快。</summary>
        internal static ParticleSystem Splash(Transform root, StormInk ink, int max, float alpha = 0.85f)
        {
            bool liquid = ink.Splash == BestiaryFxTex.MudSplash || ink.Splash == BestiaryFxTex.WaterSplash;
            ParticleSystem ps = Vary(BossSignatureFx.Hand(root, "Splash", liquid ? BestiaryFxTex.InkDrops2x2 : ink.Splash, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, max,
                BossSignatureFx.A(Color.Lerp(ink.Dust, ink.Main, 0.55f), alpha), 0.03f, 1.35f, liquid ? 220f : 0f), 0.45f);
            if (ps != null) { ParticleSystem.MainModule main = ps.main; main.gravityModifier = 1.6f; }
            return ps;
        }

        /// <summary>整朵溅起来的水冠，一次只放一两朵大的。</summary>
        internal static void Crown(Transform root, StormInk ink, Vector3 at, float size, float life)
        {
            ParticleSystem ps = BossSignatureFx.Hand(root, "Crown", ink.Splash, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 4,
                BossSignatureFx.A(Color.Lerp(ink.Dust, ink.Main, 0.45f), 0.95f), 0.05f, 1.5f, 0f);
            BossSignatureFx.Put(ps, at + Vector3.up * size * 0.32f, Vector3.up * 0.6f, size, life);
            BossSignatureFx.Put(ps, at + Vector3.up * size * 0.5f, Vector3.up * 1.6f, size * 0.62f, life * 0.8f);
        }

        /// <summary>拖成一道的火星 / 冰星 / 石屑。</summary>
        internal static ParticleSystem Sparks(Transform root, Color main, int max, float gravity = 0.9f, float stretch = 0.05f)
        {
            ParticleSystem ps = BossSignatureFx.Streaks(root, "Sparks", max, main, stretch);
            if (ps != null) { ParticleSystem.MainModule module = ps.main; module.gravityModifier = gravity; }
            return ps;
        }

        /// <summary>飘的碎片（灰、草屑、纸片）。</summary>
        internal static ParticleSystem Flakes(Transform root, Color color, int max, float alpha = 0.8f)
        {
            ParticleSystem ps = Vary(BossSignatureFx.Hand(root, "Flakes", BestiaryFxTex.Ash2x2, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, max,
                BossSignatureFx.A(color, alpha), 0.1f, 0.75f, 90f), 0.5f);
            if (ps != null) BossSignatureFx.Flutter(ps, 0.6f, 0.35f);
            return ps;
        }

        /// <summary>放一颗；大团的朝镜头挪开一点，贴着地也不会被地面切出一道道横线。</summary>
        internal static void Lay(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life)
        {
            if (size >= 0.9f) BossSignatureFx.Billow(ps, at, velocity, size, life);
            else BossSignatureFx.Put(ps, at, velocity, size, life);
        }

        /// <summary>从 at 朝 dir 左右 spread 度泼出去 n 颗。</summary>
        internal static void Throw(ParticleSystem ps, Vector3 at, Vector3 dir, float spread, int n, float speedMin, float speedMax, float upMin, float upMax,
            float sizeMin, float sizeMax, float lifeMin, float lifeMax)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Quaternion.Euler(0f, Rnd(-spread, spread), 0f) * dir;
                Lay(ps, at + d * Rnd(0f, 0.5f), d * Rnd(speedMin, speedMax) + Vector3.up * Rnd(upMin, upMax), Rnd(sizeMin, sizeMax), Rnd(lifeMin, lifeMax));
            }
        }

        /// <summary>沿半径 r 的一圈撒 n 颗，往外（out 为负则往里）走。</summary>
        internal static void Ring(ParticleSystem ps, Vector3 center, float r, int n, float outward, float up, float size, float life, float height = 0.35f, Vector3 gap = default(Vector3), float gapCos = 2f)
        {
            float turn = Rnd(0f, 360f);
            for (int i = 0; i < n; i++)
            {
                Vector3 d = Dir(turn + (i + Rnd(-0.35f, 0.35f)) * 360f / n);
                if (Vector3.Dot(d, gap) > gapCos) continue;   // 朝 gap 留着缺口的，那一扇不放
                Lay(ps, center + d * r + Vector3.up * height * Rnd(0.5f, 1.5f), d * outward * Rnd(0.6f, 1.2f) + Vector3.up * up * Rnd(0.5f, 1.3f), size * Rnd(0.75f, 1.25f), life * Rnd(0.75f, 1.2f));
            }
        }

        /// <summary>重物落地：一道短亮、一圈笔触甩开、一声鼓、震一下。</summary>
        internal static void Thud(Vector3 at, float radius, Color color, float shake, string sound = BossRushInkSkin.SfxWarDrum)
        {
            BossFxBrushWave.Launch(at, radius, color, 0.75f);
            DragonKingFxShared.Shake(at, shake);
            if (sound != null) BossSignatureFx.Sound(sound, at);
        }

        internal static void Shadow(MeshRenderer renderer)
        {
            if (renderer == null) return;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            renderer.receiveShadows = true;
        }
    }

    /// <summary>地上的一笔：干笔墨打底，上面压一层颜料色，锁死那一下才透出一点光；两侧细线是真实判定宽度。亮得快、褪得慢。</summary>
    internal sealed class StormStroke
    {
        private readonly SpriteRenderer ink, heat, gleam;
        private readonly LineRenderer left, right;
        private readonly Color main, hot;

        internal StormStroke(Transform parent, StormInk palette, float lift = 0f)
        {
            main = palette.Main;
            hot = palette.Hot;
            float visible;
            ink = BossSignatureFx.Flat(parent, "StrokeInk", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, lift, out visible);
            heat = BossSignatureFx.Flat(parent, "StrokeHeat", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, lift + 0.01f, out visible);
            gleam = BossSignatureFx.Flat(parent, "StrokeGleam", BestiaryFxTex.BrushDryStroke, BossRushFxBlend.Additive, BossRushFxKit.GainSoft, 1f, lift + 0.02f, out visible);
            if (heat != null) heat.sortingOrder = 2;
            if (gleam != null) gleam.sortingOrder = 3;
            left = BossSignatureFx.Line(parent, "StrokeLeft", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.08f, 3);
            right = BossSignatureFx.Line(parent, "StrokeRight", BossRushFxBlend.Additive, BossRushFxKit.GainBright, 0.08f, 3);
        }

        /// <summary>从 from 沿 dir 画 run 米、半宽 half；三个量是墨、热、边线各多浓。</summary>
        internal void Show(Vector3 from, Vector3 dir, float run, float half, float inkLevel, float heatLevel, float edge, float dt)
        {
            Vector3 a = from + Vector3.up * ArenaTrialsFx.GroundLift;
            Vector3 b = a + dir * run, side = StormFx.Side(dir) * half;
            Paint(ink, a, dir, run, half, BossSignatureFx.Ink, inkLevel, dt);
            Paint(heat, a + Vector3.up * 0.01f, dir, run * 0.97f, half * 0.82f, Color.Lerp(main, hot, heatLevel * heatLevel * 0.5f), heatLevel, dt);
            Paint(gleam, a + Vector3.up * 0.02f, dir, run * 0.92f, half * 0.6f, main, heatLevel * heatLevel * 0.45f, dt);
            Edge(left, a + side, b + side, edge);
            Edge(right, a - side, b - side, edge);
        }

        internal void Fade(float dt)
        {
            Drop(ink, dt);
            Drop(heat, dt * 1.6f);
            Drop(gleam, dt * 3f);
            Dim(left, dt);
            Dim(right, dt);
        }

        private static void Paint(SpriteRenderer r, Vector3 start, Vector3 dir, float run, float half, Color color, float level, float dt)
        {
            if (r == null) return;
            Vector3 size = r.sprite.bounds.size;
            r.transform.position = start + dir * (run * 0.5f);
            r.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(Vector3.down, dir));
            // 干笔贴图的笔画高约占整张的两成，拉到真实判定宽度
            r.transform.localScale = new Vector3(run * 1.16f / Mathf.Max(0.01f, size.x), half * 2f / Mathf.Max(0.01f, size.y * 0.21f), 1f);
            float shown = r.color.a;
            r.color = BossSignatureFx.A(color, Mathf.MoveTowards(shown, level, dt * (level > shown ? 6f : 1.6f)));
        }

        private static void Drop(SpriteRenderer r, float dt)
        {
            if (r != null) r.color = BossSignatureFx.A(r.color, Mathf.MoveTowards(r.color.a, 0f, dt * 0.9f));
        }

        private void Edge(LineRenderer line, Vector3 a, Vector3 b, float level)
        {
            if (line == null) return;
            if (line.positionCount != 2) line.positionCount = 2;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
            line.startColor = BossSignatureFx.A(main, 0f);
            line.endColor = BossSignatureFx.A(Color.Lerp(main, hot, 0.5f), level);
        }

        private static void Dim(LineRenderer line, float dt)
        {
            if (line != null) line.endColor = BossSignatureFx.A(line.endColor, Mathf.MoveTowards(line.endColor.a, 0f, dt * 3f));
        }
    }

    /// <summary>地上的一段弧（或整圈）：一笔干墨压着地，墨上叠一层颜料色，细的亮边走在正中，粗细像运笔。</summary>
    internal sealed class StormArc
    {
        private readonly LineRenderer ink, gild, edge;
        private readonly int segments;

        internal StormArc(Transform parent, float inkWidth, float edgeWidth, int segments = 72, float gain = BossRushFxKit.GainBright)
        {
            this.segments = Mathf.Max(8, segments);
            if (inkWidth > 0f)
            {
                ink = StormFx.Brush(parent, "ArcInk", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, inkWidth, 1);
                gild = StormFx.Brush(parent, "ArcGild", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, Mathf.Max(edgeWidth * 1.8f, inkWidth * 0.42f), 3);
            }
            // 宽的那种是一股亮色，走干笔；细的是判定边线，中段压笔、两头提起来
            if (edgeWidth > 0.3f) edge = StormFx.Brush(parent, "ArcEdge", BossRushFxBlend.Additive, gain, edgeWidth, 4);
            else edge = BossSignatureFx.Line(parent, "ArcEdge", BossRushFxBlend.Additive, gain, edgeWidth, 4);
            if (edge != null && edgeWidth <= 0.3f)
                edge.widthCurve = new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.18f, 1f), new Keyframe(0.55f, 0.6f), new Keyframe(0.8f, 0.9f), new Keyframe(1f, 0.45f));
        }

        /// <summary>从 from 度起顺时针（sweep 为负则逆时针）画 sweep 度。</summary>
        internal void Place(Vector3 center, float radius, float from, float sweep)
        {
            Set(ink, center, radius, from, sweep, 0f);
            Set(gild, center, radius, from, sweep, 0.006f);
            Set(edge, center, radius, from, sweep, 0.012f);
        }

        /// <summary>按调用方缓存的地面坐标画整圈，三层沿用同一组高度。</summary>
        internal void PlaceRing(Vector3[] points, float lift = 0f)
        {
            SetRing(ink, points, lift);
            SetRing(gild, points, lift + 0.006f);
            SetRing(edge, points, lift + 0.012f);
        }

        private static void SetRing(LineRenderer line, Vector3[] points, float lift)
        {
            if (line == null) return;
            if (!line.loop) line.loop = true;
            if (line.positionCount != points.Length) line.positionCount = points.Length;
            Vector3 offset = Vector3.up * (ArenaTrialsFx.GroundLift + lift);
            for (int i = 0; i < points.Length; i++) line.SetPosition(i, points[i] + offset);
        }

        private void Set(LineRenderer line, Vector3 center, float radius, float from, float sweep, float lift)
        {
            if (line == null) return;
            bool whole = Mathf.Abs(sweep) >= 359.9f;
            int n = whole ? segments : Mathf.Max(2, Mathf.CeilToInt(segments * Mathf.Abs(sweep) / 360f) + 1);
            if (line.loop != whole) line.loop = whole;
            if (line.positionCount != n) line.positionCount = n;
            float y = center.y + ArenaTrialsFx.GroundLift + lift, step = whole ? 360f / n : sweep / (n - 1);
            for (int i = 0; i < n; i++)
            {
                float a = (from + step * i) * Mathf.Deg2Rad;
                line.SetPosition(i, new Vector3(center.x + Mathf.Sin(a) * radius, y, center.z + Mathf.Cos(a) * radius));
            }
        }

        internal void Tint(Color color, float inkLevel, float edgeLevel)
        {
            ArenaTrialsFx.Tint(ink, BossSignatureFx.Ink, inkLevel);
            ArenaTrialsFx.Tint(gild, color, edgeLevel * 0.8f);
            ArenaTrialsFx.Tint(edge, color, edgeLevel * 0.75f);
        }

        /// <summary>亮边两头渐隐：围到一半的弧看得出哪头是新的。</summary>
        internal void Taper(Color color, float tail, float head)
        {
            if (gild != null)
            {
                gild.startColor = BossSignatureFx.A(color, tail * 0.8f);
                gild.endColor = BossSignatureFx.A(color, head);
            }
            if (edge == null) return;
            edge.startColor = BossSignatureFx.A(color, tail);
            edge.endColor = BossSignatureFx.A(color, head);
        }
    }

    /// <summary>一道风刃：画师那笔弧形飞白，墨在底、颜料在上、刃口透一点光，身后再拖一层淡的。两个尖之间就是真实判定的宽。</summary>
    internal sealed class StormCrescent
    {
        // 弧形飞白原图（512 像素）拟合出来的圆：弧心离图心 (27.4, -89.4)、半径 204，弧的正中朝 128.5 度，两尖相距 376
        private const float Pixels = 512f, Turn = -38.5f, HalfChord = 188f, ApexX = -34.3f, ApexY = 117f, Squash = 0.66f;
        private readonly Transform root;
        private readonly SpriteRenderer[] layers = new SpriteRenderer[4];
        private readonly StormInk palette;

        internal StormCrescent(Transform parent, StormInk ink)
        {
            palette = ink;
            root = new GameObject("Crescent").transform;
            root.SetParent(parent, false);
            for (int i = 0; i < layers.Length; i++)
            {
                float visible;
                bool light = i == 3;
                layers[i] = BossSignatureFx.Flat(root, "Layer" + i, BestiaryFxTex.BrushArc, light ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, light ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft, 1f, 0f, out visible);
                if (layers[i] == null) continue;
                layers[i].transform.localRotation = Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 0f, Turn);
                layers[i].sortingOrder = 4 + i;
            }
        }

        /// <summary>刃尖正中摆在 apex，朝 dir 飞；half 是真实判定的半宽。</summary>
        internal void Show(Vector3 apex, Vector3 dir, float half, float level)
        {
            root.SetPositionAndRotation(apex, Quaternion.LookRotation(dir));
            root.localScale = new Vector3(1f, 1f, Squash);
            Put(0, half * 1.02f, -1.5f, palette.Main, 0.3f * level);
            Put(1, half * 1.1f, -0.12f, BossSignatureFx.Ink, 0.85f * level);
            Put(2, half, 0f, palette.Main, 0.95f * level);
            Put(3, half * 0.98f, 0.05f, palette.Hot, 0.3f * level);
        }

        private void Put(int i, float half, float ahead, Color color, float alpha)
        {
            SpriteRenderer r = layers[i];
            if (r == null) return;
            float unit = r.sprite.bounds.size.x / Pixels, k = half / (HalfChord * unit);
            r.transform.localScale = new Vector3(k, k, 1f);
            r.transform.localPosition = new Vector3(-ApexX * unit * k, 0.01f * i, ahead - ApexY * unit * k);
            ArenaTrialsFx.Tint(r, color, alpha);
        }
    }

    /// <summary>
    /// 要落东西的一小块地：墨团从中间往外洇，圈边是真实判定的大小，越临近越亮。
    /// 石头的影子、咬上来的口子、带电的云、甩过来的货箱都用它。
    /// </summary>
    internal sealed class StormMark
    {
        private readonly SpriteRenderer blot, glow;
        private readonly StormArc ring;
        private readonly float blotRadius;
        private readonly Color main;

        /// <summary>rim 为假时不画圈边：好几块连成一条的（冰棱），边线由那一条自己画。</summary>
        internal StormMark(Transform parent, StormInk ink, bool rim = true)
        {
            main = ink.Main;
            blot = BossSignatureFx.Flat(parent, "MarkInk", BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.004f, out blotRadius);
            if (blot != null) blot.transform.Rotate(0f, 0f, UnityEngine.Random.Range(0f, 360f), Space.Self);
            glow = ArenaTrialsFx.FlatSoft(parent, "MarkGlow", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            if (rim) ring = new StormArc(parent, 0.42f, 0.1f, 40);
        }

        /// <summary>k 是临近程度 0–1；level 是整体浓淡。</summary>
        internal void Show(Vector3 at, float radius, float k, float level)
        {
            float lift = ArenaTrialsFx.GroundLift;
            if (blot != null) blot.transform.position = at + Vector3.up * (lift + 0.004f);
            if (glow != null) glow.transform.position = at + Vector3.up * (lift + 0.02f);
            ArenaTrialsFx.SetRadius(blot, radius * Mathf.Lerp(0.55f, 1.08f, BossSignatureFx.EaseOut(k)), blotRadius);
            ArenaTrialsFx.SetRadius(glow, radius * 1.05f, ArenaTrialsFx.SoftRadius);
            ArenaTrialsFx.Tint(blot, BossSignatureFx.Ink, 0.78f * level * Mathf.Lerp(0.45f, 1f, k));
            ArenaTrialsFx.Tint(glow, main, 0.34f * level * k * k);
            if (ring == null) return;
            ring.Place(at, radius, 0f, 360f);
            ring.Tint(main, 0.5f * level, Mathf.Lerp(0.18f, 0.75f, k * k) * level);
        }

        internal void Hide()
        {
            ArenaTrialsFx.Tint(glow, main, 0f);
            ArenaTrialsFx.Tint(blot, BossSignatureFx.Ink, 0f);
            if (ring != null) ring.Tint(main, 0f, 0f);
        }

        /// <summary>落完以后：圈边先灭，墨慢慢干。</summary>
        internal void Fade(float t, float seconds)
        {
            if (ring != null) ring.Tint(main, 0f, 0f);
            ArenaTrialsFx.Tint(glow, main, 0.5f * (1f - BossSignatureFx.Smooth(t / 0.3f)));
            ArenaTrialsFx.Tint(blot, BossSignatureFx.Ink, 0.78f * (1f - BossSignatureFx.Smooth((t - seconds * 0.35f) / (seconds * 0.65f))));
        }
    }

    /// <summary>
    /// 断招的金光：普通招起手时亮在身前 / 身侧 / 脑后，脚下同一侧一道金弧告诉你该站哪。攒得越满越亮，打满就碎。
    /// 和必杀的朱砂眼光不混用：金光是「打这里」，朱砂光是「快躲」。
    /// </summary>
    internal sealed class StormWeakSpot : BossSignatureStage
    {
        private BestiaryBody body;
        private CharacterMainControl boss;
        private StormBossSite site;
        private SpriteRenderer halo, core, star, haloB, coreB;
        private StormArc arc, arcB;
        private ParticleSystem motes;
        private float pulse, filled, reach, height, debt;

        internal static StormWeakSpot Begin(CharacterMainControl boss, BestiaryBody body, MonoBehaviour owner, StormBossSite site, float filled)
        {
            if (boss == null) return null;
            try
            {
                StormWeakSpot spot = Open<StormWeakSpot>("StormWeakSpot", boss.transform.position, owner, boss);
                spot.Build(boss, body, site, filled);
                return spot;
            }
            catch (Exception e)
            {
                ModBehaviour.DevLog("[StormBoss] [WARNING] 断招金光: " + e.Message);
                return null;
            }
        }

        private void Build(CharacterMainControl target, BestiaryBody look, StormBossSite where, float share)
        {
            boss = target;
            body = look;
            site = where;
            filled = share;
            SafetySeconds = 12f;
            Bounds size = look != null ? look.Size : new Bounds(target.transform.position + Vector3.up * 0.9f, new Vector3(1f, 1.8f, 1f));
            reach = Mathf.Clamp(Mathf.Min(size.extents.x, size.extents.z), 0.35f, 1.3f);
            height = Mathf.Clamp(size.size.y * 0.55f, 0.8f, 1.5f);
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(transform, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            core = BossSignatureFx.Board(transform, "Core", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            star = BossSignatureFx.Board(transform, "Star", BossRushFxKit.GetShapeSprite(BossRushParticleShape.Star), BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            arc = new StormArc(transform, 0.7f, 0.2f, 40);
            if (where == StormBossSite.Side)
            {
                haloB = BossSignatureFx.Board(transform, "HaloB", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
                coreB = BossSignatureFx.Board(transform, "CoreB", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
                arcB = new StormArc(transform, 0.7f, 0.2f, 40);
            }
            motes = StormFx.Sparks(transform, BossSignatureFx.Gold, 40, -0.12f, 0.03f);
        }

        /// <summary>打中亮处：亮一下，攒到几成。</summary>
        internal void Feed(float share)
        {
            if (this == null) return;
            filled = Mathf.Clamp01(share);
            pulse = 1f;
        }

        /// <summary>打满了：金光碎开。</summary>
        internal void Shatter()
        {
            if (this == null) return;
            Vector3 at = Spot(1f);
            StormLordBurst.Glint(at, BossSignatureFx.GoldWhite, 4.2f, 0.22f);
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Sparks(BossSignatureFx.Gold, 34));
            BossFxBrushWave.Launch(boss.transform.position, 3.6f, BossSignatureFx.Gold, 0.8f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, at);
            DragonKingFxShared.Shake(at, 0.55f);
            Landed = true;
            End(0.25f);
        }

        private Vector3 Facing()
        {
            Vector3 f = boss.CurrentAimDirection;
            f.y = 0f;
            return f.sqrMagnitude > 0.01f ? f.normalized : boss.transform.forward;
        }

        private Vector3 Spot(float side)
        {
            Vector3 f = Facing(), d = site == StormBossSite.Front ? f : site == StormBossSite.Back ? -f : StormFx.Side(f) * side;
            return boss.transform.position + d * reach + Vector3.up * height;
        }

        protected override void Tick(float dt)
        {
            if (boss == null) { End(0.1f); return; }
            pulse = Mathf.MoveTowards(pulse, 0f, dt / 0.18f);
            float open = BossSignatureFx.Smooth(Age / 0.16f), breathe = 0.82f + 0.18f * Mathf.Sin(Age * 9f), level = open * (breathe + pulse * 0.6f);
            Quaternion view = BossSignatureFx.ViewRotation();
            Vector3 near = view * Vector3.forward * -0.45f;
            float yaw = StormBossRules.Bearing(Facing().x, Facing().z), foot = reach + 0.75f;
            Lit(halo, core, view, Spot(1f) + near, level);
            if (star != null)
            {
                star.transform.position = Spot(1f) + near;
                BossSignatureFx.Face(star, view, 0.8f + pulse * 0.9f, 0.8f + pulse * 0.9f, BossSignatureFx.Gold, 0.35f * level);
            }
            float center = site == StormBossSite.Front ? yaw : site == StormBossSite.Back ? yaw + 180f : yaw + 90f;
            float half = site == StormBossSite.Front ? StormBossRules.FrontHalfAngle : site == StormBossSite.Back ? StormBossRules.BackHalfAngle : 30f;
            Ground(arc, center, half, foot, level);
            if (arcB != null)
            {
                Lit(haloB, coreB, view, Spot(-1f) + near, level);
                Ground(arcB, yaw - 90f, half, foot, level);
            }
            debt += dt * (8f + 26f * filled);
            while (debt >= 1f)
            {
                debt -= 1f;
                BossSignatureFx.Put(motes, Spot(UnityEngine.Random.value < 0.5f ? 1f : -1f) + UnityEngine.Random.insideUnitSphere * 0.25f, Vector3.up * StormFx.Rnd(0.5f, 1.4f), 0.06f, 0.6f);
            }
        }

        private void Lit(SpriteRenderer soft, SpriteRenderer hot, Quaternion view, Vector3 at, float level)
        {
            if (soft != null) soft.transform.position = at;
            if (hot != null) hot.transform.position = at;
            float size = 0.95f + 0.7f * filled + pulse * 0.5f;
            BossSignatureFx.Face(soft, view, size * 1.5f, size * 1.5f, BossSignatureFx.Gold, 0.42f * level);
            BossSignatureFx.Face(hot, view, 0.3f + 0.22f * filled + pulse * 0.2f, 0.3f + 0.22f * filled + pulse * 0.2f, BossSignatureFx.GoldWhite, 0.95f * level);
        }

        private void Ground(StormArc line, float center, float half, float radius, float level)
        {
            // 金弧随攒的伤害从中间往两头填满
            line.Place(boss.transform.position, radius, center - half, half * 2f);
            line.Tint(BossSignatureFx.Gold, 0.5f * level, (0.35f + 0.6f * filled) * level);
        }
    }
}
