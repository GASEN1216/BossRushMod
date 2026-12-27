// ============================================================================
// StormLairMovesB.cs - 岚化巢穴主的新招与必杀（中）：麦垛怪、淤泥鳗、漂浮培养舱
// ============================================================================
//   麦垛怪    滚草捆：三只草捆扇形滚过来，站两捆之间　　扬糠：一团糠遮住眼，看见火星一闪就砸下来　　燎原：四面起火往中间烧，只留一道口子
//   淤泥鳗    连咬：从你要去的地方咬上来三口，第三口顿半拍　　退潮：泥水全抽回去，停半拍，一堵泥浪横着掀过来
//   培养舱    小培养体：放一只小的追着你，贴上就炸　　破舱：罐上裂缝一道道亮，第五道亮完就炸，躲墙后也行
// ============================================================================

using System.Collections;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    // ======================== 麦垛怪 ========================

    /// <summary>滚草捆：身子往后一坐，拍出三只草捆，扇形滚过来，撞墙或滚到头就散。</summary>
    internal sealed class HayBales : StormBossMove
    {
        private readonly StormStroke[] lanes = new StormStroke[StormBossRules.Bales];
        private readonly Transform[] bales = new Transform[StormBossRules.Bales];
        private readonly Vector3[] ways = new Vector3[StormBossRules.Bales];
        private readonly float[] ran = new float[StormBossRules.Bales], limit = new float[StormBossRules.Bales];
        private readonly bool[] gone = new bool[StormBossRules.Bales];
        private ParticleSystem flakes, dust, flames;
        private Vector3 from, dir;
        private float releasedAt = -1f, debt;
        private bool hit;

        protected override float Safety { get { return 6f; } }

        protected override void Build()
        {
            from = A.At;
            dir = A.ToPlayer;
            // 刚推出去就被打断：草垛顺着原路再滚一小段，边滚边散没
            Fx.After = (dt, left) =>
            {
                for (int i = 0; i < bales.Length; i++)
                {
                    if (gone[i] || bales[i] == null) continue;
                    bales[i].position += ways[i] * (StormBossRules.BaleSpeed * 0.5f * left * dt);
                    StormFx.Shed(bales[i], dt, left, 3f);
                }
            };
            flakes = StormFx.Flakes(Root, A.Ink.Dust, 170, 0.9f);
            dust = StormFx.Dust(Root, A.Ink, 60);
            for (int i = 0; i < bales.Length; i++)
            {
                lanes[i] = new StormStroke(Root, A.Ink);
                Transform hub = new GameObject("Bale").transform;
                hub.SetParent(Root, false);
                GameObject copy = A.Body.CopyPart(2, hub);
                if (copy != null) copy.transform.localPosition = Vector3.down * 0.465f;
                hub.localScale = Vector3.one * 0.82f;
                hub.gameObject.SetActive(false);
                bales[i] = hub;
            }
        }

        protected override IEnumerator Run()
        {
            while (Age < StormBossRules.BaleWindup)
            {
                float k = Age / StormBossRules.BaleWindup, e = BossSignatureFx.EaseIn(k);
                if (k < 0.7f) dir = A.ToPlayer;
                from = A.At;
                for (int i = 0; i < ways.Length; i++)
                {
                    ways[i] = Quaternion.Euler(0f, (i - 1) * StormBossRules.BaleSpread, 0f) * dir;
                    limit[i] = Reach(ways[i]);
                }
                A.Face(dir);
                A.Pose(Posture(0f, -0.4f * e, -18f * e, 1f - 0.06f * e, 1f + 0.04f * e, 0.08f * e));
                yield return null;
            }
            releasedAt = Age;
            for (int i = 0; i < bales.Length; i++) if (bales[i] != null) bales[i].gameObject.SetActive(true);
            StormFx.Throw(flakes, from + Vector3.up, dir, 60f, 34, 2f, 7f, 1f, 4f, 0.2f, 0.4f, 0.9f, 1.8f);
            DragonKingFxShared.Shake(from, 0.35f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, from);
            for (float s = 0f; s < 0.45f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.45f);
                A.Face(dir);
                A.Pose(Posture(0f, 0.55f * k, 19f * k, 1f - 0.08f * k, 1f + 0.05f * k));
                yield return null;
            }
        }

        private float Reach(Vector3 way)
        {
            RaycastHit wall;
            return Physics.Raycast(from + Vector3.up * 0.6f, way, out wall, StormBossRules.BaleReach, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(1f, wall.distance - 0.4f) : StormBossRules.BaleReach;
        }

        protected override void Draw(float dt)
        {
            if (flames == null) flames = BossSignatureFx.Flames(Root, "Flames", 120, 1f, 1.3f);
            if (releasedAt < 0f)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.BaleWindup);
                for (int i = 0; i < lanes.Length; i++)
                    lanes[i].Show(from, ways[i], limit[i] * BossSignatureFx.EaseOut(k / 0.75f), StormBossRules.BaleHalf, 0.65f * BossSignatureFx.Smooth(k / 0.3f), 0.42f * k * k, 0.2f + 0.45f * k, dt);
                return;
            }
            float t = Age - releasedAt;
            int left = 0;
            for (int i = 0; i < bales.Length; i++)
            {
                lanes[i].Fade(dt);
                if (gone[i] || bales[i] == null) continue;
                left++;
                float before = ran[i];
                ran[i] += StormBossRules.BaleSpeed * Mathf.Lerp(0.5f, 1f, t / 0.3f) * dt;
                Vector3 a = from + ways[i] * before, at = from + ways[i] * ran[i], p = A.PlayerAt;
                bales[i].position = at + Vector3.up * (0.42f + 0.1f * Mathf.Abs(Mathf.Sin(ran[i] * 1.1f + i)));
                bales[i].rotation = Quaternion.AngleAxis(ran[i] / 0.42f * Mathf.Rad2Deg, StormFx.Side(ways[i])) * Quaternion.LookRotation(ways[i]);
                float reach = StormBossRules.BaleHalf * 0.75f + StormBossRules.Body;
                if (!hit && A.Boss != null && BossSignatureRules.SegmentDistanceSqr(a.x, a.z, at.x, at.z, p.x, p.z) <= reach * reach && Mathf.Abs(p.y - at.y) < 1.5f)
                {
                    hit = A.Hit(a);
                    if (hit) ran[i] = limit[i];
                }
                debt += dt * 26f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    BossSignatureFx.Put(flakes, at + UnityEngine.Random.insideUnitSphere * 0.7f + Vector3.up * 0.5f, -ways[i] * 1.5f + Vector3.up * StormFx.Rnd(0.5f, 2f), StormFx.Rnd(0.16f, 0.32f), 1.3f);
                    if (UnityEngine.Random.value < 0.4f) StormFx.Lay(dust, at + Vector3.up * 0.3f, -ways[i] + Vector3.up * 0.3f, StormFx.Rnd(0.9f, 1.5f), 0.7f);
                    if (UnityEngine.Random.value < 0.55f) BossSignatureFx.Billow(flames, at + Vector3.up * 0.5f, Vector3.up * 1.2f - ways[i] * 1.5f, StormFx.Rnd(0.5f, 0.9f), 0.4f);
                }
                if (ran[i] < limit[i]) continue;
                gone[i] = true;
                bales[i].gameObject.SetActive(false);
                StormFx.Ring(flakes, at, 0.4f, 18, 2.6f, 2.8f, 0.3f, 1.6f, 0.7f);
                StormFx.Ring(dust, at, 0.4f, 6, 2f, 0.4f, 1.5f, 0.8f);
            }
            if (left == 0 && t > 0.6f) { Land(); Close(1.8f); }
        }
    }

    /// <summary>扬糠：一把糠撒在你头上，什么都看不清；里面亮一下它的火星，跟着整垛砸下来。看见火星就走。</summary>
    internal sealed class HayChaff : StormBossMove
    {
        private StormMark mark;
        private ParticleSystem haze, veil, flakes, dust, embers;
        private SpriteRenderer glint, halo;
        private Vector3 cloud, aim, thrown;
        private float castAt = -1f, leapAt = -1f, debt;

        protected override float Safety { get { return 7f; } }

        protected override void Build()
        {
            cloud = aim = A.PlayerAt;
            thrown = A.At + Vector3.up * 1.6f;
            mark = new StormMark(Root, A.Ink);
            mark.Hide();
            haze = StormFx.Vary(BossSignatureFx.Hand(Root, "Haze", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 90, BossSignatureFx.A(new Color(0.8f, 0.66f, 0.38f), 0.62f), 0.18f, 1.5f, 10f), 0.4f);
            veil = StormFx.Vary(BossSignatureFx.Hand(Root, "Veil", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 60, BossSignatureFx.A(new Color(0.94f, 0.84f, 0.58f), 0.4f), 0.25f, 1.7f, 16f), 0.7f);
            if (veil != null) veil.GetComponent<ParticleSystemRenderer>().sortingOrder = 3;
            flakes = StormFx.Flakes(Root, new Color(0.72f, 0.6f, 0.32f), 220, 0.95f);
            dust = StormFx.Dust(Root, A.Ink, 40);
            embers = StormFx.Sparks(Root, BossSignatureFx.Ember, 80);
            Sprite soft = BossRushFxKit.GetSoftCircleSprite();
            halo = BossSignatureFx.Board(Root, "Halo", soft, BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            glint = BossSignatureFx.Board(Root, "Glint", soft, BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            if (halo != null) halo.sortingOrder = 12;
            if (glint != null) glint.sortingOrder = 13;
        }

        protected override IEnumerator Run()
        {
            while (Age < StormBossRules.ChaffWindup)
            {
                float k = BossSignatureFx.EaseIn(Age / StormBossRules.ChaffWindup);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0.15f * k, -0.35f * k, -16f * k, 1f + 0.05f * k, 1f, 0.12f * k));
                yield return null;
            }
            castAt = Age;
            cloud = A.PlayerAt + A.PlayerVelocity * 0.35f;
            thrown = A.At + Vector3.up * 1.6f;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, cloud);
            Scatter();
            while (Age - castAt < StormBossRules.ChaffHang)
            {
                float left = StormBossRules.ChaffHang - (Age - castAt), crouch = BossSignatureFx.Smooth(1f - left / 0.4f);
                A.Face(A.ToPlayer);
                A.Pose(Posture(0f, 0f, 8f * crouch, 1f - 0.2f * crouch, 1f + 0.1f * crouch));
                yield return null;
            }
            aim = StormBossActor.Ground(A.Within(A.Inside(A.PlayerAt), StormBossRules.ChaffLeapSpeed * StormBossRules.ChaffLeap * 0.92f));
            leapAt = Age;
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, A.At);
            for (float t = 0f; t < StormBossRules.ChaffLeap; t += A.Dt)
            {
                float k = Mathf.Clamp01(t / StormBossRules.ChaffLeap);
                Vector3 to = StormBossActor.Flat(aim - A.At);
                A.Go(Vector3.ClampMagnitude(to / Mathf.Max(A.Dt, StormBossRules.ChaffLeap - t), StormBossRules.ChaffLeapSpeed));
                A.Face(to.sqrMagnitude > 0.1f ? to : A.ToPlayer);
                A.Pose(Posture(2.4f * 4f * k * (1f - k), 0f, Mathf.Lerp(-14f, 20f, k), 1.06f, 0.98f, 0.18f * (1f - k)));
                yield return null;
            }
            Vector3 land = A.At;
            aim = land;
            Land();
            if (A.PlayerFrom(land) <= StormBossRules.ChaffSlam + StormBossRules.Body * 0.5f) A.Hit(land);
            StormFx.Ring(dust, land, 1f, 14, 3.6f, 0.5f, 1.9f, 0.9f);
            StormFx.Ring(flakes, land, 0.8f, 40, 5f, 3.4f, 0.3f, 1.8f, 0.6f);
            StormFx.Ring(embers, land, 0.8f, 30, 5f, 4f, 0.09f, 0.8f, 0.4f);
            StormFx.Thud(land, 3.6f, A.Ink.Main, 0.7f);
            for (float s = 0f; s < 0.45f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.45f);
                A.Pose(Posture(0f, 0f, 9f * k, 1f - 0.26f * k, 1f + 0.14f * k));
                yield return null;
            }
        }

        private void Scatter()
        {
            for (int i = 0; i < 34; i++)
            {
                Vector3 to = cloud + StormFx.AnyDir() * StormFx.Rnd(0f, StormBossRules.ChaffRadius) + Vector3.up * StormFx.Rnd(0.5f, 2.2f);
                StormFx.Lay(haze, Vector3.Lerp(thrown, to, 0.55f), (to - thrown) * 0.5f, StormFx.Rnd(1.6f, 3.4f), StormFx.Rnd(1.5f, 2.3f));
                if (i % 2 == 0) StormFx.Lay(veil, Vector3.Lerp(thrown, to, 0.6f) + Vector3.up * 0.6f, (to - thrown) * 0.45f, StormFx.Rnd(1.8f, 3f), StormFx.Rnd(1.2f, 2f));
            }
            for (int i = 0; i < 60; i++)
            {
                Vector3 to = cloud + StormFx.AnyDir() * StormFx.Rnd(0f, StormBossRules.ChaffRadius) + Vector3.up * StormFx.Rnd(0.5f, 2.6f);
                BossSignatureFx.Put(flakes, Vector3.Lerp(thrown, to, StormFx.Rnd(0.1f, 0.8f)), (to - thrown) * StormFx.Rnd(0.5f, 1f), StormFx.Rnd(0.16f, 0.34f), StormFx.Rnd(1.4f, 2.4f));
            }
        }

        protected override void Draw(float dt)
        {
            if (castAt >= 0f && Age - castAt < 1.3f)
            {
                debt += dt * 34f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 at = cloud + StormFx.AnyDir() * StormFx.Rnd(0f, StormBossRules.ChaffRadius) + Vector3.up * StormFx.Rnd(0.4f, 2f);
                    StormFx.Lay(haze, at, StormFx.AnyDir() * 0.6f, StormFx.Rnd(1.6f, 3f), StormFx.Rnd(0.9f, 1.5f));
                    if (UnityEngine.Random.value < 0.5f) StormFx.Lay(veil, at + Vector3.up * 0.7f, StormFx.AnyDir() * 0.8f + Vector3.up * 0.3f, StormFx.Rnd(1.6f, 2.8f), StormFx.Rnd(0.9f, 1.5f));
                    BossSignatureFx.Put(flakes, at + Vector3.up, StormFx.AnyDir() * 1.2f, StormFx.Rnd(0.16f, 0.3f), 1.6f);
                }
            }
            if (A.Boss != null && castAt >= 0f && !Landed)
            {
                // 糠里只看得见它这一点火：起跳前收紧、起跳那一下最亮
                float lead = leapAt < 0f ? BossSignatureFx.Smooth((Age - castAt - StormBossRules.ChaffHang + 0.42f) / 0.3f) : 1f;
                Quaternion view = BossSignatureFx.ViewRotation();
                Vector3 at = A.At + Vector3.up * 1.7f - view * Vector3.forward * 0.8f;
                if (halo != null) halo.transform.position = at;
                if (glint != null) glint.transform.position = at;
                BossSignatureFx.Face(halo, view, 2.4f, 2.4f, BossSignatureFx.Ember, 0.5f * lead);
                BossSignatureFx.Face(glint, view, 0.7f + 1.8f * lead, 0.16f, BossSignatureFx.GoldWhite, lead);
            }
            else
            {
                BossSignatureFx.Face(halo, Quaternion.identity, 1f, 1f, BossSignatureFx.Ember, 0f);
                BossSignatureFx.Face(glint, Quaternion.identity, 1f, 1f, BossSignatureFx.Ember, 0f);
            }
            if (leapAt < 0f) return;
            if (!Landed) mark.Show(aim, StormBossRules.ChaffSlam, Mathf.Clamp01((Age - leapAt) / StormBossRules.ChaffLeap), 1f);
            else { mark.Fade(Since, 1.8f); if (Since > 2.2f) Close(0.4f); }
        }
    }

    /// <summary>
    /// 燎原（必杀）：绕着你一圈草全点着，只在一处留了口子（草灰都往那边飘）；火立满以后往中间烧。
    /// 从口子跑出去，或者掐准翻过火线。
    /// </summary>
    internal sealed class HayBlaze : StormBossMove
    {
        private SpriteRenderer wash, scorch;
        private float scorchRadius;
        private StormArc rim, inner;
        private ParticleSystem flames, smokes, ash, sparks;
        private Light lamp;
        private Vector3 center;
        private float gap, before = StormBossRules.BlazeRadius, debt;

        protected override void Build()
        {
            center = A.Inside(A.PlayerAt, 1f);
            Vector3 toBoss = A.At - center;
            // 口子不开在它脸上，也不开在正背后：总在左前或右前
            gap = StormBossRules.Bearing(toBoss.x, toBoss.z) + (UnityEngine.Random.value < 0.5f ? 1f : -1f) * StormFx.Rnd(65f, 135f);
            wash = BossSignatureFx.Wash(Root, StormBossRules.BlazeRadius * 1.35f);
            scorch = BossSignatureFx.Flat(Root, "Scorch", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, StormBossRules.BlazeRadius, 0.004f, out scorchRadius);
            rim = new StormArc(Root, 1.5f, 0.5f, 90, BossRushFxKit.GainSoft);
            inner = new StormArc(Root, 0f, 0.12f, 90);
            ash = StormFx.Flakes(Root, new Color(0.62f, 0.5f, 0.28f), 200, 0.9f);
            sparks = StormFx.Sparks(Root, BossSignatureFx.Ember, 200, -0.1f, 0.04f);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 2f, BossSignatureFx.Ember, 15f);
            if (wash != null) wash.transform.position = center + Vector3.up * ArenaTrialsFx.GroundLift;
            if (scorch != null) scorch.transform.position = center + Vector3.up * (ArenaTrialsFx.GroundLift + 0.004f);
            if (lamp != null) lamp.transform.position = center + Vector3.up * 2f;
        }

        protected override IEnumerator Run()
        {
            float total = StormBossRules.BlazeRise + StormBossRules.BlazeClose;
            bool hit = false;
            while (Age < total)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.BlazeRise), now = StormBossRules.BlazeFront(Age), d = A.PlayerFrom(center);
                Vector3 p = A.PlayerAt - center;
                A.Face(A.ToPlayer);
                // 压着火往里走：越烧身子压得越低
                float press = Mathf.Clamp01((Age - StormBossRules.BlazeRise) / 0.5f);
                A.Pose(Posture(0.1f * k, -0.2f * k + 0.5f * press, Mathf.Lerp(-14f * k, 12f, press), 1f, 1f, 0.24f * k * (1f - 0.6f * press)));
                bool open = StormBossRules.AngleGap(StormBossRules.Bearing(p.x, p.z), gap) <= StormBossRules.BlazeGapHalf;
                if (!hit && !open && Age >= StormBossRules.BlazeLit && d > 0.4f && StormBossRules.ClosingRingHits(before, now, d))
                    hit = A.Ultimate(center + StormBossActor.Flat(p).normalized * (StormBossRules.BlazeRadius + 1f));
                before = now;
                yield return null;
            }
            Land();
            for (int i = 0; i < 30; i++)
                BossSignatureFx.Billow(flames, center + UnityEngine.Random.insideUnitSphere * 0.7f + Vector3.up * 0.5f, Vector3.up * StormFx.Rnd(4f, 12f) + UnityEngine.Random.insideUnitSphere * 1.5f, StormFx.Rnd(1.2f, 2.4f), StormFx.Rnd(0.4f, 0.8f));
            StormFx.Thud(center, 3.6f, BossSignatureFx.Ember, 0.7f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxEmberFlare, center);
        }

        protected override void Draw(float dt)
        {
            if (flames == null) flames = BossSignatureFx.Flames(Root, "Flames", 620, 1.3f, 1.55f);
            if (smokes == null) smokes = BossSignatureFx.Smokes(Root, "Smokes", 70, 2f, 0.36f);
            if (Landed)
            {
                float t = Since, cool = BossSignatureFx.Smooth(t / 1.8f);
                rim.Tint(BossSignatureFx.Ember, 0f, 0f);
                inner.Tint(BossSignatureFx.Ember, 0f, 0f);
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.45f * (1f - cool));
                ArenaTrialsFx.Tint(scorch, BossSignatureFx.Ink, 0.6f * (1f - BossSignatureFx.Smooth((t - 0.8f) / 1.8f)));
                if (lamp != null) lamp.intensity = 7f * Mathf.Pow(1f - Mathf.Clamp01(t / 1f), 2f);
                if (t > 2.8f) Close(0.5f);
                return;
            }
            float rise = Mathf.Clamp01(Age / StormBossRules.BlazeLit), r = StormBossRules.BlazeFront(Age), half = StormBossRules.BlazeGapHalf, sweep = (360f - half * 2f);
            // 火从口子的对面点起，两头一起烧过来，在口子两边停住
            float lit = sweep * BossSignatureFx.EaseOut(rise), begin = gap + 180f - lit * 0.5f;
            rim.Place(center, r, begin, lit);
            rim.Tint(Color.Lerp(BossSignatureFx.Coal, BossSignatureFx.Ember, 0.4f + 0.2f * Mathf.Sin(Age * 9f)), 0.8f, 0.6f * rise);
            inner.Place(center, Mathf.Max(0.2f, r - 0.5f), begin, lit);
            inner.Tint(BossSignatureFx.Cinnabar, 0f, 0.55f * rise);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * rise);
            ArenaTrialsFx.Tint(scorch, BossSignatureFx.Ink, 0.3f * rise);
            if (lamp != null) lamp.intensity = Mathf.Lerp(0.5f, 5f, rise);
            debt = Mathf.Min(70f, debt + dt * Mathf.Lerp(120f, 520f, rise) * Mathf.Lerp(0.45f, 1f, r / StormBossRules.BlazeRadius));
            while (debt >= 1f)
            {
                debt -= 1f;
                float a = begin + UnityEngine.Random.value * lit;
                Vector3 d = StormFx.Dir(a), at = center + d * (r + StormFx.Rnd(-0.35f, 0.35f)) + Vector3.up * 0.25f;
                BossSignatureFx.Billow(flames, at, Vector3.up * StormFx.Rnd(1.6f, 4.6f) - d * StormFx.Rnd(0f, 1.4f), StormFx.Rnd(0.9f, 2f), StormFx.Rnd(0.35f, 0.6f));
                float roll = UnityEngine.Random.value;
                if (roll < 0.07f) BossSignatureFx.Billow(smokes, at + Vector3.up * 1.2f, Vector3.up * 1.6f, StormFx.Rnd(1.3f, 2f), StormFx.Rnd(1f, 1.6f));
                else if (roll < 0.2f) BossSignatureFx.Put(sparks, at, Vector3.up * StormFx.Rnd(2.5f, 6f) + UnityEngine.Random.insideUnitSphere, StormFx.Rnd(0.05f, 0.09f), StormFx.Rnd(0.6f, 1.2f));
            }
            // 草灰往口子外飘：看得出往哪跑
            if (UnityEngine.Random.value < dt * 34f)
            {
                Vector3 d = StormFx.Dir(gap + StormFx.Rnd(-half * 0.7f, half * 0.7f));
                BossSignatureFx.Put(ash, center + d * StormFx.Rnd(0.5f, r) + Vector3.up * StormFx.Rnd(0.4f, 1.4f), d * StormFx.Rnd(3.5f, 7f), StormFx.Rnd(0.18f, 0.36f), StormFx.Rnd(0.9f, 1.5f));
            }
        }
    }

    // ======================== 淤泥鳗 ========================

    /// <summary>连咬：一头扎进泥里，泥线追着你走，从你要去的地方咬上来，连着三口；第三口顿半拍。变向。</summary>
    internal sealed class EelBites : StormBossMove
    {
        private readonly StormMark[] marks = new StormMark[3];
        private readonly Vector3[] aims = new Vector3[3];
        private readonly float[] warned = { -1f, -1f, -1f }, bitten = { -1f, -1f, -1f };
        private ParticleSystem splash, dust, drops;
        private int step = -1;
        private bool under;
        private float debt;

        protected override float Safety { get { return 9f; } }

        protected override void Build()
        {
            for (int i = 0; i < marks.Length; i++) { marks[i] = new StormMark(Root, A.Ink); marks[i].Hide(); }
            splash = StormFx.Splash(Root, A.Ink, 200);
            dust = StormFx.Dust(Root, A.Ink, 60);
            drops = StormFx.Sparks(Root, A.Ink.Hot, 90, 1.5f);
        }

        protected override IEnumerator Run()
        {
            const float Deep = -2.9f;
            float lift = 0f;
            for (step = 0; step < StormBossRules.BiteWarns.Length; step++)
            {
                float warn = StormBossRules.BiteWarns[step], t = 0f;
                warned[step] = Age;
                if (step == 0) { Burst(A.At, 12, 3f); BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, A.At); }
                while (t < warn)
                {
                    t += A.Dt;
                    under = lift < -1.4f;
                    lift = Mathf.MoveTowards(lift, Deep, A.Dt * 12f);
                    // 圈只画在它钻得到的地方：太远就先追一截，够不着的不算咬到
                    if (t < warn - StormBossRules.BiteLock)
                        aims[step] = StormBossActor.Ground(A.Within(A.Inside(A.PlayerAt + A.PlayerVelocity * StormBossRules.BiteLead), StormBossRules.BiteSpeed * (warn - Mathf.Max(t, step == 0 ? 0.14f : 0f))));
                    Vector3 to = StormBossActor.Flat(aims[step] - A.At);
                    if (under) A.Go(Vector3.ClampMagnitude(to / Mathf.Max(A.Dt, warn - t), StormBossRules.BiteSpeed));
                    A.Face(to.sqrMagnitude > 0.2f ? to : A.ToPlayer);
                    A.Pose(Posture(lift, 0f, 18f));
                    yield return null;
                }
                under = false;
                bitten[step] = Age;
                Vector3 at = aims[step];
                if (StormBossActor.Flat(A.At - at).magnitude <= StormBossRules.BiteRadius && A.PlayerFrom(at) <= StormBossRules.BiteRadius + StormBossRules.Body * 0.5f) A.Hit(at);
                bool last = step == StormBossRules.BiteWarns.Length - 1;
                Burst(at, last ? 40 : 26, last ? 6f : 4.5f);
                StormFx.Thud(at, last ? 3.4f : 2.4f, A.Ink.Main, last ? 0.6f : 0.4f);
                float stay = last ? 0.6f : 0.3f;
                for (float s = 0f; s < stay; s += A.Dt)
                {
                    float up = BossSignatureFx.EaseOut(s / 0.08f), settle = BossSignatureFx.Smooth((s - 0.1f) / Mathf.Max(0.1f, stay - 0.1f));
                    lift = Mathf.Lerp(Mathf.Lerp(Deep, 1f, up), 0f, settle);
                    A.Pose(Posture(lift, 0f, Mathf.Lerp(-26f, 0f, settle), Mathf.Lerp(1.22f, 1f, settle), Mathf.Lerp(0.9f, 1f, settle)));
                    yield return null;
                }
            }
            Land();
        }

        private void Burst(Vector3 at, int n, float up)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 d = StormFx.AnyDir();
                BossSignatureFx.Put(splash, at + d * StormFx.Rnd(0.2f, 1.2f) + Vector3.up * 0.2f, d * StormFx.Rnd(1f, 4f) + Vector3.up * StormFx.Rnd(0.5f, 1.3f) * up, StormFx.Rnd(0.7f, 1.7f), StormFx.Rnd(0.4f, 0.8f));
                if (i % 3 == 0) BossSignatureFx.Put(drops, at + d * 0.5f + Vector3.up * 0.5f, d * StormFx.Rnd(2f, 6f) + Vector3.up * StormFx.Rnd(4f, 9f), 0.07f, 0.8f);
            }
            StormFx.Ring(dust, at, 1f, 8, 2.4f, 0.4f, 1.7f, 0.9f);
        }

        protected override void Draw(float dt)
        {
            for (int i = 0; i < marks.Length; i++)
            {
                if (warned[i] < 0f) continue;
                if (bitten[i] < 0f) marks[i].Show(aims[i], StormBossRules.BiteRadius, Mathf.Clamp01((Age - warned[i]) / StormBossRules.BiteWarns[i]), BossSignatureFx.Smooth((Age - warned[i]) / 0.14f));
                else marks[i].Fade(Age - bitten[i], 2f);
            }
            if (under && A.Boss != null)
            {
                debt += dt * 90f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 at = A.At + StormFx.AnyDir() * StormFx.Rnd(0f, 0.7f) + Vector3.up * 0.15f;
                    BossSignatureFx.Put(splash, at, StormFx.AnyDir() * StormFx.Rnd(0.6f, 2.2f) + Vector3.up * StormFx.Rnd(1.2f, 3.2f), StormFx.Rnd(0.5f, 1.1f), 0.45f);
                    if (UnityEngine.Random.value < 0.2f) StormFx.Lay(dust, at, Vector3.up * 0.3f, 1.3f, 0.8f);
                }
            }
            if (Since > 2.2f) Close(0.4f);
        }
    }

    /// <summary>
    /// 退潮（必杀）：它沉下去，四面的泥水贴着地往它身下退，地都露出来了；忽然一点声音也没有，
    /// 半拍以后一堵十六米宽的泥浪横着掀过来。迎着浪翻过去。
    /// </summary>
    internal sealed class EelEbb : StormBossMove
    {
        private SpriteRenderer wash, pull, dry;
        private float pullRadius, dryRadius;
        private LineRenderer shade;
        // 浪身从下往上四笔：墨、泥、泥里透亮、浪尖；越往上越往前探，看着像要扣下来
        private static readonly float[] CrestHeight = { 0.25f, 0.95f, 1.65f, 2.2f }, CrestLean = { -0.7f, -0.25f, 0.35f, 0.85f };
        private readonly LineRenderer[] crest = new LineRenderer[4];
        private StormStroke lane;
        private ParticleSystem wall, spray, stream, dust, crown, foam;
        private Vector3 origin, dir;
        private float front = -1f, debt, wallDebt, rollAt;
        private int rolls;
        private bool fell;

        protected override bool Rolling { get { return front >= 0f && front < StormBossRules.EbbReach; } }

        protected override void Build()
        {
            origin = A.At;
            dir = A.ToPlayer;
            wash = BossSignatureFx.Wash(Root, StormBossRules.EbbRadius * 1.2f);
            dry = BossSignatureFx.Flat(Root, "Dry", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.004f, out dryRadius);
            pull = BossSignatureFx.Flat(Root, "Pull", BestiaryFxTex.GroundFogRing, BossRushFxBlend.Additive, BossRushFxKit.GainBright, 1f, 0.02f, out pullRadius);
            shade = StormFx.Brush(Root, "Shade", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 2.6f, 2);
            for (int i = 0; i < crest.Length; i++) crest[i] = StormFx.Brush(Root, "Crest", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, i == 3 ? 0.55f : 1.5f - 0.2f * i, 5 + i);
            crown = StormFx.Vary(BossSignatureFx.Hand(Root, "Crown", BestiaryFxTex.MudSplash, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 60,
                BossSignatureFx.A(Color.Lerp(A.Ink.Dust, A.Ink.Main, 0.6f), 0.95f), 0.1f, 1.25f, 0f), 0.6f);
            foam = StormFx.Puffs(Root, "Foam", Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.55f), 0.62f, 1.7f, 90, 10);
            lane = new StormStroke(Root, A.Ink);
            stream = BossSignatureFx.Hand(Root, "Stream", BestiaryFxTex.MistWisp, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 160, BossSignatureFx.A(Color.Lerp(A.Ink.Dust, A.Ink.Main, 0.4f), 0.6f), 0.15f, 1.3f, 0f);
            wall = StormFx.Splash(Root, A.Ink, 240, 0.95f);
            spray = StormFx.Sparks(Root, A.Ink.Hot, 220, 1.4f);
            dust = StormFx.Dust(Root, A.Ink, 60);
        }

        protected override IEnumerator Run()
        {
            float total = StormBossRules.EbbDrain + StormBossRules.EbbHush;
            while (Age < total)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.EbbDrain);
                // 停的那半拍开始就锁死方向
                if (Age < StormBossRules.EbbDrain) dir = A.ToPlayer;
                A.Face(dir);
                A.Pose(Posture(-1.7f * BossSignatureFx.Smooth(k), -0.4f * k, -16f * k, 1f - 0.08f * k, 1f + 0.12f * k));
                yield return null;
            }
            origin = A.At;
            front = 0f;
            Land();
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, origin);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, origin);
            DragonKingFxShared.Shake(origin, 0.95f);
            bool hit = false;
            float s = 0f;
            while (front < StormBossRules.EbbReach)
            {
                float before = front;
                front = Mathf.Min(StormBossRules.EbbReach, front + StormBossRules.EbbSpeed * A.Dt);
                Vector3 p = StormBossActor.Flat(A.PlayerAt - origin);
                if (!hit && StormBossRules.SweepHits(before, front, Vector3.Dot(p, dir), Vector3.Dot(p, StormFx.Side(dir)), StormBossRules.EbbHalfWidth, StormBossRules.EbbThick) && !A.Walled(origin))
                    hit = A.Ultimate(A.PlayerAt - dir * 2f);
                s += A.Dt;
                float up = BossSignatureFx.EaseOut(s / 0.12f), rest = BossSignatureFx.Smooth((s - 0.2f) / 0.5f);
                A.Face(dir);
                A.Pose(Posture(Mathf.Lerp(Mathf.Lerp(-1.7f, 1.2f, up), 0f, rest), 0.9f * up * (1f - rest), Mathf.Lerp(Mathf.Lerp(-16f, 30f, up), 0f, rest), Mathf.Lerp(1.15f, 1f, rest)));
                yield return null;
            }
            for (float t = 0f; t < 0.3f; t += A.Dt) yield return null;
        }

        protected override void Draw(float dt)
        {
            Vector3 at = Root.position;
            if (!Landed)
            {
                float k = Mathf.Clamp01(Age / StormBossRules.EbbDrain), hush = Age > StormBossRules.EbbDrain ? 1f : 0f, open = BossSignatureFx.Smooth(Age / 0.35f);
                float r = Mathf.Lerp(StormBossRules.EbbRadius, 1.6f, BossSignatureFx.EaseIn(k));
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.55f * open);
                ArenaTrialsFx.SetRadius(dry, StormBossRules.EbbRadius * 0.95f, dryRadius);
                ArenaTrialsFx.Tint(dry, A.Ink.Dust, 0.6f * open);
                ArenaTrialsFx.SetRadius(pull, r, pullRadius);
                ArenaTrialsFx.Spin(pull, dt * 60f);
                ArenaTrialsFx.Tint(pull, A.Ink.Main, (1f - hush) * open * Mathf.Lerp(0.16f, 0.5f, k));
                lane.Show(at, dir, StormBossRules.EbbReach * BossSignatureFx.EaseOut(k), StormBossRules.EbbHalfWidth, 0.42f * k, 0.06f * k, 0.25f * k + 0.45f * hush, dt);
                if (hush > 0f) return;
                debt += dt * Mathf.Lerp(50f, 130f, k);
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 d = StormFx.AnyDir();
                    float from = StormFx.Rnd(3f, StormBossRules.EbbRadius), life = StormFx.Rnd(0.45f, 0.8f);
                    BossSignatureFx.Put(stream, at + d * from + Vector3.up * 0.2f, -d * from / life, StormFx.Rnd(0.8f, 1.6f), life);
                    if (UnityEngine.Random.value < 0.3f) BossSignatureFx.Put(spray, at + d * from + Vector3.up * 0.2f, -d * from / life, 0.06f, life);
                }
                return;
            }
            lane.Fade(dt * 1.6f);
            float t = Since;
            ArenaTrialsFx.Tint(pull, A.Ink.Main, 0f);
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.55f * (1f - BossSignatureFx.Smooth(t / 1.6f)));
            ArenaTrialsFx.Tint(dry, A.Ink.Dust, 0.6f * (1f - BossSignatureFx.Smooth((t - 0.6f) / 1.8f)));
            float alive = 1f - BossSignatureFx.Smooth((front - StormBossRules.EbbReach * 0.82f) / (StormBossRules.EbbReach * 0.18f));
            if (front >= StormBossRules.EbbReach) alive = 0f;
            Vector3 side = StormFx.Side(dir), line = origin + dir * front;
            Lay(shade, line - dir * 0.6f, side, 21);
            ArenaTrialsFx.Tint(shade, BossSignatureFx.Ink, 0.7f * alive);
            float rise = BossSignatureFx.EaseOut(t / 0.14f);
            for (int i = 0; i < crest.Length; i++)
            {
                Heave(crest[i], line, side, CrestHeight[i] * rise * Mathf.Lerp(0.35f, 1f, alive), CrestLean[i], i, t);
                Color c = i == 0 ? Color.Lerp(BossSignatureFx.Ink, A.Ink.Dust, 0.35f) : i == 1 ? A.Ink.Dust : i == 2 ? Color.Lerp(A.Ink.Dust, A.Ink.Main, 0.7f) : Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.7f);
                ArenaTrialsFx.Tint(crest[i], c, 0.96f * alive);
            }
            if (alive <= 0f && !fell) { fell = true; Collapse(line, side); }
            if (alive > 0f)
            {
                Roll(line, side, dt);
                wallDebt += dt * 260f;
                while (wallDebt >= 1f)
                {
                    wallDebt -= 1f;
                    float w = StormFx.Rnd(-StormBossRules.EbbHalfWidth, StormBossRules.EbbHalfWidth), low = 1f - 0.45f * Mathf.Abs(w) / StormBossRules.EbbHalfWidth;
                    Vector3 on = line + side * w + dir * StormFx.Rnd(-1.4f, 0.3f);
                    BossSignatureFx.Put(wall, on + dir * 1.2f + Vector3.up * StormFx.Rnd(0.6f, 2.2f) * low, dir * StormFx.Rnd(14f, 26f) + Vector3.up * StormFx.Rnd(1f, 6f) * low, StormFx.Rnd(0.5f, 1.4f) * low, StormFx.Rnd(0.35f, 0.7f));
                    float roll = UnityEngine.Random.value;
                    if (roll < 0.18f) BossSignatureFx.Put(spray, on + Vector3.up * 1.8f * low, dir * StormFx.Rnd(8f, 16f) + Vector3.up * StormFx.Rnd(2f, 6f), StormFx.Rnd(0.05f, 0.1f), 0.6f);
                    else if (roll < 0.24f) StormFx.Lay(dust, on, dir * 4f + Vector3.up * 0.4f, StormFx.Rnd(1.6f, 2.4f), 1f);
                }
            }
            if (t > 2.6f) Close(0.5f);
        }

        private const float Bow = 1f;

        /// <summary>浪身的一笔：中间高两边低，自己还在一起一伏。</summary>
        private void Heave(LineRenderer l, Vector3 line, Vector3 side, float height, float lean, int seed, float t)
        {
            const int N = 25;
            if (l == null) return;
            if (l.positionCount != N) l.positionCount = N;
            for (int i = 0; i < N; i++)
            {
                float u = i / (N - 1f) * 2f - 1f, low = 1f - 0.6f * u * u, swing = Mathf.PerlinNoise(u * 3f + seed * 7.3f, t * 5f) - 0.5f;
                // 一笔总是一头浓一头枯：隔一层倒着画，浪的两边才一样厚
                l.SetPosition(seed % 2 == 0 ? i : N - 1 - i, line + side * (u * StormBossRules.EbbHalfWidth) + dir * ((lean + swing * 0.5f) * low - u * u * Bow) + Vector3.up * (0.1f + (height + swing * 0.6f) * low));
            }
        }

        /// <summary>浪尖上溅起来的：几朵泥水冠立在浪前，碎沫往后飘。</summary>
        private void Roll(Vector3 line, Vector3 side, float dt)
        {
            rollAt -= dt;
            if (rollAt > 0f) return;
            rollAt = 0.05f;
            Vector3 go = dir * StormBossRules.EbbSpeed;
            for (int i = 0; i < 4; i++)
            {
                float u = Mathf.Clamp((i + StormFx.Rnd(0.1f, 0.9f)) / 4f * 2f - 1f, -1f, 1f), low = 1f - 0.5f * u * u;
                Vector3 on = line + side * (u * StormBossRules.EbbHalfWidth * 0.94f) + dir * (0.3f - u * u * Bow);
                if ((i + rolls) % 4 == 0) BossSignatureFx.Billow(crown, on + Vector3.up * (1.8f * low), go * 0.95f, StormFx.Rnd(2.8f, 4f) * low, 0.3f);
                BossSignatureFx.Billow(foam, on - dir * 0.8f + Vector3.up * (2f * low), go * 0.55f + Vector3.up * StormFx.Rnd(0.5f, 2.5f), StormFx.Rnd(1.1f, 2f) * low, StormFx.Rnd(0.35f, 0.6f));
            }
            rolls++;
        }

        /// <summary>浪走到头：塌下来，水往前铺，泥点落一地。</summary>
        private void Collapse(Vector3 line, Vector3 side)
        {
            for (int i = 0; i < 26; i++)
            {
                float u = StormFx.Rnd(-1f, 1f), low = 1f - 0.5f * u * u;
                Vector3 on = line + side * (u * StormBossRules.EbbHalfWidth) - dir * (u * u * Bow);
                BossSignatureFx.Billow(i % 3 == 0 ? foam : dust, on + Vector3.up * low, dir * StormFx.Rnd(3f, 8f) + Vector3.up * 0.4f, StormFx.Rnd(2f, 3.2f) * low, StormFx.Rnd(0.45f, 0.8f));
                BossSignatureFx.Put(wall, on + Vector3.up * 1.6f * low, dir * StormFx.Rnd(4f, 12f) + Vector3.up * StormFx.Rnd(2f, 6f), StormFx.Rnd(0.5f, 1.2f), StormFx.Rnd(0.5f, 0.9f));
            }
        }

        private void Lay(LineRenderer l, Vector3 line, Vector3 side, int n)
        {
            if (l == null) return;
            if (l.positionCount != n) l.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float u = i / (n - 1f) * 2f - 1f;
                l.SetPosition(i, line + side * (u * StormBossRules.EbbHalfWidth) - dir * (u * u * Bow) + Vector3.up * ArenaTrialsFx.GroundLift);
            }
        }
    }

    // ======================== 漂浮培养舱 ========================

    /// <summary>小培养体：罐里挤出一只小的，认准了你飘过来，贴上顿一下就炸。它转弯慢，撞墙也会破。</summary>
    internal sealed class VatSpawnling : StormBossMove
    {
        private Transform hub;
        private StormMark mark;
        private ParticleSystem mist, drops, splash;
        private SpriteRenderer halo;
        private Light lamp;
        private Vector3 at, heading;
        private float freeAt = -1f, fuseAt = -1f, debt;
        private const float SpawnSize = 0.72f;

        protected override float Safety { get { return 9f; } }

        protected override void Build()
        {
            at = A.At;
            heading = A.ToPlayer;
            Fx.After = (dt, left) => StormFx.Shed(hub, dt, left, 5f);   // 罐子被打断或倒下：这只小的跟着瘪下去
            mark = new StormMark(Root, A.Ink);
            mark.Hide();
            hub = new GameObject("Spawnling").transform;
            hub.SetParent(Root, false);
            A.Body.CopyPart(0, hub);
            hub.localScale = Vector3.zero;
            mist = BossSignatureFx.Hand(Root, "Mist", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 90, BossSignatureFx.A(A.Ink.Main, 0.42f), 0.15f, 1.7f, 25f);
            drops = StormFx.Sparks(Root, A.Ink.Hot, 90, 0.6f);
            splash = StormFx.Splash(Root, A.Ink, 60, 0.8f);
            halo = BossSignatureFx.Board(Root, "Halo", BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up, A.Ink.Main, 5f);
        }

        protected override IEnumerator Run()
        {
            while (Age < StormBossRules.SpawnWindup)
            {
                float k = Age / StormBossRules.SpawnWindup, e = BossSignatureFx.EaseIn(k);
                heading = A.ToPlayer;
                at = A.At + heading * (0.3f + 0.9f * e) + Vector3.up * 0.7f;
                hub.localScale = Vector3.one * (SpawnSize * e);
                hub.SetPositionAndRotation(at, Quaternion.LookRotation(heading));
                A.Face(heading);
                A.Pose(Posture(0.6f + 0.35f * e, Mathf.Sin(Age * 44f) * 0.03f * k, -12f * e, 1f - 0.08f * e, 1f + 0.1f * e));
                yield return null;
            }
            freeAt = Age;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, at);
            StormFx.Throw(splash, at, heading, 50f, 12, 1.5f, 5f, 1f, 3f, 0.4f, 0.9f, 0.4f, 0.6f);
            for (float s = 0f; s < 0.35f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.35f);
                A.Pose(Posture(0.6f, 0.3f * k, 14f * k, 1f + 0.08f * k, 1f - 0.06f * k));
                yield return null;
            }
        }

        protected override void Draw(float dt)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            if (freeAt >= 0f && !Landed && A.Boss != null) Chase(dt);
            float glow = Landed ? 0f : fuseAt >= 0f ? 1f : 0.55f + 0.2f * Mathf.Sin(Age * 6f);
            if (halo != null) halo.transform.position = at + Vector3.up * 0.5f;
            BossSignatureFx.Face(halo, view, 3.4f, 3.4f, A.Ink.Main, 0.5f * glow * Mathf.Clamp01(Age / 0.5f));
            if (lamp != null) { lamp.transform.position = at + Vector3.up * 0.8f; lamp.intensity = Landed ? Mathf.MoveTowards(lamp.intensity, 0f, dt * 14f) : 1.8f * glow; }
            if (Landed) { mark.Fade(Since, 1.6f); if (Since > 1.9f) Close(0.4f); return; }
            debt += dt * 26f;
            while (debt >= 1f)
            {
                debt -= 1f;
                StormFx.Lay(mist, at + UnityEngine.Random.insideUnitSphere * 0.45f + Vector3.up * 0.3f, -heading * 0.8f + Vector3.up * 0.2f, StormFx.Rnd(0.8f, 1.6f), StormFx.Rnd(0.9f, 1.5f));
            }
        }

        private void Chase(float dt)
        {
            float t = Age - freeAt;
            if (fuseAt >= 0f)
            {
                float k = (Age - fuseAt) / StormBossRules.SpawnFuse;
                hub.localScale = Vector3.one * (SpawnSize * (1f + 0.4f * k));
                mark.Show(StormBossActor.Ground(at), StormBossRules.SpawnBlast, Mathf.Clamp01(k), 1f);
                if (k >= 1f) Pop(true);
                return;
            }
            Vector3 to = StormBossActor.Flat(A.PlayerAt - at);
            if (to.sqrMagnitude > 0.01f) heading = Vector3.RotateTowards(heading, to.normalized, StormBossRules.SpawnTurn * Mathf.Deg2Rad * dt, 0f).normalized;
            Vector3 step = heading * (StormBossRules.SpawnSpeed * Mathf.Lerp(0.35f, 1f, t / 0.7f) * dt);
            if (Physics.Raycast(at, heading, step.magnitude + 0.35f, GameplayDataSettings.Layers.wallLayerMask, QueryTriggerInteraction.Ignore)) { Pop(false); return; }
            at += step;
            at.y = Mathf.Lerp(at.y, StormBossActor.Ground(at).y + 0.75f + 0.12f * Mathf.Sin(Age * 4f), dt * 6f);
            hub.SetPositionAndRotation(at, Quaternion.LookRotation(heading) * Quaternion.Euler(12f, 0f, Mathf.Sin(Age * 5f) * 9f));
            if (to.magnitude <= StormBossRules.SpawnTouch || t > StormBossRules.SpawnSeconds)
            {
                fuseAt = Age;
                BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, at);
            }
        }

        private void Pop(bool blast)
        {
            Land();
            Vector3 foot = StormBossActor.Ground(at);
            if (blast && A.PlayerFrom(foot) <= StormBossRules.SpawnBlast + StormBossRules.Body * 0.5f) A.Hit(foot);
            hub.gameObject.SetActive(false);
            StormFx.Ring(splash, foot, 0.4f, 18, 4f, 3.4f, 1f, 0.6f, 0.8f);
            StormFx.Ring(mist, foot, 0.5f, 14, 2.4f, 0.8f, 1.6f, 1.2f, 0.7f);
            StormFx.Ring(drops, foot, 0.3f, 26, 5f, 5f, 0.08f, 0.8f, 0.8f);
            StormFx.Thud(foot, blast ? 2.6f : 1.6f, A.Ink.Main, blast ? 0.45f : 0.2f, BossRushInkSkin.SfxBellShatter);
        }
    }

    /// <summary>
    /// 破舱（必杀）：罐子发抖，裂缝一道接一道亮起来，每亮一道地上就填满一段圈；第五道亮完静一下，整罐炸开。
    /// 数着跑出圈，或者躲到墙后头。
    /// </summary>
    internal sealed class VatRupture : StormBossMove
    {
        private readonly LineRenderer[] cracks = new LineRenderer[StormBossRules.RuptureCracks];
        private readonly Vector3[][] paths = new Vector3[StormBossRules.RuptureCracks][];
        private readonly StormArc[] slices = new StormArc[StormBossRules.RuptureCracks];
        private SpriteRenderer wash, wave, pool, halo;
        private float waveRadius, poolRadius;
        private ParticleSystem mist, splash, shards, bubbles;
        private Light lamp;
        private Vector3 center;
        private float before, turn;
        private int lit;

        protected override void Build()
        {
            center = A.At;
            turn = UnityEngine.Random.Range(0f, 360f);
            float r = StormBossRules.RuptureRadius;
            wash = BossSignatureFx.Wash(Root, r * 1.25f);
            pool = BossSignatureFx.Flat(Root, "Pool", BestiaryFxTex.InkSplatter, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, r * 0.95f, 0.004f, out poolRadius);
            wave = BossSignatureFx.Flat(Root, "Wave", BestiaryFxTex.BrushRing, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 1f, 0.05f, out waveRadius);
            if (wave != null) wave.sortingOrder = 5;
            for (int i = 0; i < cracks.Length; i++)
            {
                slices[i] = new StormArc(Root, 0.75f, 0.2f, 90);
                slices[i].Place(center, r, turn + i * 72f + 2.5f, 67f);
                cracks[i] = BossSignatureFx.Line(Root, "Crack", BossRushFxBlend.Additive, BossRushFxKit.GainHot, 0.09f, 11);
                if (cracks[i] != null) cracks[i].alignment = LineAlignment.View;
                paths[i] = Jag(i);
            }
            halo = BossSignatureFx.Board(Root, "Halo", BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            mist = BossSignatureFx.Hand(Root, "Mist", BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 130, BossSignatureFx.A(A.Ink.Main, 0.5f), 0.12f, 1.9f, 20f);
            splash = StormFx.Splash(Root, A.Ink, 280);
            shards = StormFx.Sparks(Root, A.Ink.Hot, 220, 1.2f, 0.035f);
            bubbles = StormFx.Sparks(Root, A.Ink.Main, 80, -0.25f, 0.01f);
            lamp = BossSignatureFx.Lamp(Root, Vector3.up * 1.7f, A.Ink.Main, 12f);
        }

        /// <summary>罐面上一道折线（罐心坐标系）：从上沿歪歪扭扭裂到底。</summary>
        private static Vector3[] Jag(int i)
        {
            Vector3[] p = new Vector3[8];
            float a = i * 72f + StormFx.Rnd(-18f, 18f);
            for (int k = 0; k < p.Length; k++)
            {
                a += StormFx.Rnd(-24f, 24f);
                p[k] = StormFx.Dir(a) * 0.54f + Vector3.up * Mathf.Lerp(2.05f, 0.25f, k / (p.Length - 1f));
            }
            return p;
        }

        protected override IEnumerator Run()
        {
            float cracking = StormBossRules.RuptureCracks * StormBossRules.RuptureStep, total = cracking + StormBossRules.RuptureHush;
            while (Age < total)
            {
                int now = Mathf.Min(StormBossRules.RuptureCracks, Mathf.FloorToInt(Age / StormBossRules.RuptureStep) + 1);
                if (Age < cracking && now > lit)
                {
                    lit = now;
                    BossSignatureFx.Sound(BossRushInkSkin.SfxBellDing, A.At);
                    DragonKingFxShared.Shake(A.At, 0.1f + 0.05f * lit);
                    StormFx.Ring(shards, A.At, 0.5f, 7, 2.4f, 1.6f, 0.05f, 0.6f, 1.4f);
                }
                float k = Mathf.Clamp01(Age / cracking), hush = Age > cracking ? 1f : 0f;
                float shiver = Mathf.Sin(Age * 61f) * 0.05f * k * (1f - hush);
                A.Pose(Posture(0.6f + 0.5f * BossSignatureFx.Smooth(k), shiver, 0f, 1f - 0.12f * hush, 1f + 0.07f * k + 0.05f * hush, 0f, 1f, shiver * 60f));
                yield return null;
            }
            center = A.At;
            Land();
            Blow();
            bool hit = false;
            for (float t = 0f; t < StormBossRules.RuptureFront; t += A.Dt)
            {
                float now = StormBossRules.RuptureFrontAt(t + A.Dt);
                if (!hit && BossSignatureRules.RingHits(before, now, A.PlayerFrom(center), StormBossRules.RuptureRadius)
                    && !A.Walled(center)) hit = A.Ultimate(center);
                Fill(before, now);
                before = now;
                A.Pose(Posture(0.2f, 0f, 0f, 0.7f, 1.18f));
                yield return null;
            }
            for (float s = 0f; s < 0.7f; s += A.Dt)
            {
                float k = 1f - BossSignatureFx.Smooth(s / 0.7f);
                A.Pose(Posture(0.6f - 0.4f * k, 0f, 0f, 1f - 0.3f * k, 1f + 0.18f * k));
                yield return null;
            }
        }

        private void Blow()
        {
            Vector3 at = center + Vector3.up * 1.4f;
            StormFx.Crown(Root, A.Ink, center, 6f, 0.8f);
            for (int i = 0; i < 90; i++)
            {
                Vector3 d = UnityEngine.Random.onUnitSphere;
                BossSignatureFx.Put(shards, at + d * 0.5f, new Vector3(d.x, 0f, d.z) * StormFx.Rnd(7f, 20f) + Vector3.up * StormFx.Rnd(1f, 9f), StormFx.Rnd(0.05f, 0.13f), StormFx.Rnd(0.5f, 1.1f));
            }
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(A.Ink.Hot, 6f, 0.2f));
            DragonKingFxShared.Shake(center, 1f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, center);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, center);
        }

        private void Fill(float from, float to)
        {
            int n = Mathf.Min(70, Mathf.CeilToInt((to * to - from * from) * 1.3f));
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Sqrt(Mathf.Lerp(from * from, to * to, UnityEngine.Random.value));
                Vector3 way = StormFx.AnyDir(), at = center + way * d;
                BossSignatureFx.Put(splash, at + Vector3.up * 0.4f, way * StormFx.Rnd(5f, 11f) + Vector3.up * StormFx.Rnd(1.5f, 5f), StormFx.Rnd(0.9f, 2f), StormFx.Rnd(0.35f, 0.65f));
                if (i % 2 == 0) StormFx.Lay(mist, at + Vector3.up * StormFx.Rnd(0.3f, 1.2f), way * StormFx.Rnd(1.5f, 4f) + Vector3.up * 0.4f, StormFx.Rnd(1.4f, 2.6f), StormFx.Rnd(1.1f, 2.1f));
            }
        }

        protected override void Draw(float dt)
        {
            Quaternion view = BossSignatureFx.ViewRotation();
            float cracking = StormBossRules.RuptureCracks * StormBossRules.RuptureStep;
            if (!Landed && A.Boss != null)
            {
                center = A.At;
                float k = Mathf.Clamp01(Age / cracking), open = BossSignatureFx.Smooth(Age / 0.3f), hush = Age > cracking ? 0.35f : 1f;
                ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * open);
                ArenaTrialsFx.Tint(pool, BossSignatureFx.Ink, 0.35f * open);
                Quaternion turned = Quaternion.LookRotation(StormBossActor.Flat(A.Boss.CurrentAimDirection).sqrMagnitude > 0.01f ? StormBossActor.Flat(A.Boss.CurrentAimDirection) : Vector3.forward);
                float lift = 0.6f + 0.5f * BossSignatureFx.Smooth(k), wide = 1f + 0.07f * k;
                for (int i = 0; i < cracks.Length; i++)
                {
                    float shown = Mathf.Clamp01((Age - i * StormBossRules.RuptureStep) / 0.14f), flash = 1f - BossSignatureFx.Smooth((Age - i * StormBossRules.RuptureStep) / 0.3f);
                    bool on = i < lit;
                    slices[i].Place(center, StormBossRules.RuptureRadius, turn + i * 72f + 2.5f, 67f);
                    slices[i].Tint(on ? Color.Lerp(A.Ink.Main, A.Ink.Hot, flash) : A.Ink.Main, 0.55f * open, on ? (0.75f + 0.25f * flash) * hush + (1f - hush) * 0.9f : 0.1f * open);
                    Split(cracks[i], paths[i], turned, lift, wide, on ? shown : 0f, on ? (0.7f + 0.6f * flash) * hush : 0f);
                }
                if (halo != null) halo.transform.position = center + Vector3.up * (1.2f + lift);
                BossSignatureFx.Face(halo, view, 3f + k, 3.4f + k, A.Ink.Main, 0.42f * k * hush);
                if (lamp != null) lamp.intensity = 4.5f * k * hush;
                if (UnityEngine.Random.value < dt * 40f * k)
                    BossSignatureFx.Put(bubbles, center + StormFx.AnyDir() * StormFx.Rnd(0.4f, 1.2f) + Vector3.up * StormFx.Rnd(0.4f, 1.8f), Vector3.up * StormFx.Rnd(0.6f, 1.6f), StormFx.Rnd(0.06f, 0.12f), 0.9f);
                return;
            }
            float t = Since, dry = BossSignatureFx.Smooth((t - 0.8f) / 1.8f);
            for (int i = 0; i < cracks.Length; i++) { slices[i].Tint(A.Ink.Hot, 0f, 0.8f * (1f - BossSignatureFx.Smooth(t / 0.12f))); ArenaTrialsFx.Tint(cracks[i], A.Ink.Hot, 0f); }
            BossSignatureFx.Face(halo, view, 3f, 3f, A.Ink.Main, 0f);
            ArenaTrialsFx.SetRadius(wave, Mathf.Max(0.3f, before), waveRadius);
            ArenaTrialsFx.Spin(wave, dt * 180f);
            ArenaTrialsFx.Tint(wave, Color.Lerp(A.Ink.Main, A.Ink.Hot, 0.35f), 0.9f * (1f - BossSignatureFx.Smooth((t - 0.14f) / 0.3f)));
            ArenaTrialsFx.Tint(pool, Color.Lerp(BossSignatureFx.Ink, A.Ink.Dust, 0.7f), 0.75f * BossSignatureFx.Smooth(t / 0.2f) * (1f - dry));
            ArenaTrialsFx.Tint(wash, BossSignatureFx.Ink, 0.5f * (1f - dry));
            if (lamp != null) lamp.intensity = 8f * Mathf.Pow(1f - Mathf.Clamp01(t / 0.8f), 2f);
            if (t > 2.8f) Close(0.5f);
        }

        private void Split(LineRenderer line, Vector3[] path, Quaternion turned, float lift, float wide, float shown, float level)
        {
            if (line == null) return;
            int n = shown <= 0f ? 0 : Mathf.Max(2, Mathf.CeilToInt(shown * path.Length));
            if (line.positionCount != n) line.positionCount = n;
            for (int i = 0; i < n; i++) line.SetPosition(i, center + turned * new Vector3(path[i].x * wide, path[i].y + lift - 0.05f, path[i].z * wide));
            ArenaTrialsFx.Tint(line, A.Ink.Hot, level);
        }
    }
}
