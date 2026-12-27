// ============================================================================
// StormArmsEye.cs - 望月：一匣的最后一发，在落点睁一次眼，把周围的怪吸过去，再炸开
// ============================================================================
// 眼睛画在地上：上下两道眼皮慢慢撑开，中间一轮月，一道竖瞳。外圈就是炸得到的范围。
// 这一匣打了几发，炸开就算几发的六成；中途换过弹就从头数，只压一发进去没有便宜占。
// ============================================================================

using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsEye
    {
        private const float Half = 3.3f, Tall = 1.75f;

        private readonly CharacterMainControl player;
        private readonly StormArmsShot shot;
        private readonly MonoBehaviour owner;
        private readonly int fired;
        private readonly List<StormArmsTarget> near = new List<StormArmsTarget>(32);
        private StormArmsProjectileEnd flight;
        private StormBossStage stage;
        private StormMark ground;
        private StormArc upper, lower, iris, ring;
        private SpriteRenderer glow, slit, core;
        private ParticleSystem drawn, dust, sparks;
        private Light lamp;
        private Vector3 at, across;
        private Vector3 last;
        private float t, debt;
        private bool burst, resolved;

        internal bool Done { get { return resolved && stage == null; } }

        internal StormArmsEye(MonoBehaviour owner, CharacterMainControl player, ItemAgent_Gun gun, Projectile bullet, int fired)
        {
            this.owner = owner;
            this.player = player;
            this.fired = fired;
            shot = StormArmsShot.Of(gun);
            last = bullet.transform.position;
            flight = StormArmsProjectileEnd.Watch(bullet, AtRelease);
        }

        private void AtRelease(Transform projectile)
        {
            last = projectile.position;
            flight = null;
        }

        internal void StopFollowing()
        {
            if (flight != null) flight.Forget(AtRelease);
            flight = null;
        }

        /// <summary>子弹还在飞的时候每帧看一眼；停了就在那儿睁眼。</summary>
        internal void Follow(float dt)
        {
            if (resolved) return;
            t += dt;
            if (flight != null)
            {
                last = flight.transform.position;
                if (t < 1.2f) return;
                StopFollowing();
            }
            resolved = true;
            RaycastHit floor;
            if (!Physics.Raycast(last + Vector3.up * 0.4f, Vector3.down, out floor, 14f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return;
            at = floor.point;
            t = 0f;
            Open();
        }

        private void Open()
        {
            StormInk ink = StormLord.Ink;
            across = StormArmsCombat.Flat(BossSignatureFx.ViewRotation() * Vector3.right).normalized;
            stage = StormBossStage.Create("StormArmsEye", at, owner, player, 4f);
            ground = new StormMark(stage.transform, ink, false);
            ring = new StormArc(stage.transform, 0.5f, 0.12f, 60);
            upper = new StormArc(stage.transform, 0.75f, 0.16f, 40);
            lower = new StormArc(stage.transform, 0.75f, 0.16f, 40);
            iris = new StormArc(stage.transform, 0.5f, 0.2f, 40);
            glow = ArenaTrialsFx.FlatSoft(stage.transform, "Glow", BossRushFxBlend.Additive, BossRushFxKit.GainSoft);
            core = ArenaTrialsFx.FlatSoft(stage.transform, "Core", BossRushFxBlend.Additive, BossRushFxKit.GainBright);
            slit = ArenaTrialsFx.FlatSoft(stage.transform, "Slit", BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            if (slit != null) slit.sortingOrder = 8;
            drawn = BossSignatureFx.Streaks(stage.transform, "Drawn", 160, ink.Hot, 0.06f);
            dust = StormFx.Dust(stage.transform, ink, 60);
            sparks = StormFx.Sparks(stage.transform, BossSignatureFx.MoonWhite, 120);
            lamp = BossSignatureFx.Lamp(stage.transform, Vector3.up * 1.6f, ink.Hot, 9f);
            stage.Draw = Draw;
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellHum, at);
            BossSignatureFx.Sound(BossRushInkSkin.SfxSoulRise, at);
        }

        private void Draw(float dt)
        {
            t += dt;
            float pop = StormArmsRules.EyeOpen + StormArmsRules.EyePull, after = t - pop;
            float open = BossSignatureFx.Smooth(t / StormArmsRules.EyeOpen), pull = Mathf.Clamp01((t - StormArmsRules.EyeOpen * 0.5f) / StormArmsRules.EyePull);
            if (!burst)
            {
                ground.Show(at, StormArmsRules.EyeRadius, 0.35f + 0.65f * pull, 0.95f);
                ring.Place(at, StormArmsRules.EyeRadius, 0f, 360f);
                ring.Tint(StormLord.Ink.Main, 0.45f, 0.25f + 0.5f * pull * pull);
                Look(open, 1f - 0.45f * pull * pull, 1f);
                if (lamp != null) lamp.intensity = 1.2f + 3f * pull;
                Draw(pull, dt);
                if (after >= 0f) Burst();
                return;
            }
            float gone = Mathf.Clamp01(after / 0.5f);
            ground.Fade(after, 1.1f);
            ring.Tint(StormLord.Ink.Main, 0.45f * (1f - gone), 0f);
            Look(1f - BossSignatureFx.Smooth(after / 0.3f), 0.55f, 1f - gone);
            if (lamp != null) lamp.intensity = 6f * (1f - gone) * (1f - gone);
            if (after < 1.1f) return;
            stage.End(0.4f);
        }

        /// <summary>睁到几成、瞳孔多大、整体多浓。</summary>
        private void Look(float open, float pupil, float level)
        {
            float tall = Mathf.Max(0.06f, Tall * open), radius = (Half * Half + tall * tall) / (2f * tall), lean = 2f * Mathf.Asin(Mathf.Clamp01(Half / radius)) * Mathf.Rad2Deg;
            Vector3 up = new Vector3(-across.z, 0f, across.x);
            float yaw = Mathf.Atan2(up.x, up.z) * Mathf.Rad2Deg;
            upper.Place(at + up * (tall - radius), radius, yaw - lean * 0.5f, lean);
            lower.Place(at - up * (tall - radius), radius, yaw + 180f - lean * 0.5f, lean);
            upper.Tint(StormLord.Ink.Hot, 0.95f * level, 0.8f * level);
            lower.Tint(StormLord.Ink.Hot, 0.95f * level, 0.8f * level);
            float moon = 1.25f * Mathf.Clamp01(open * 1.2f);
            iris.Place(at, Mathf.Max(0.05f, moon), 0f, 360f);
            iris.Tint(BossSignatureFx.MoonWhite, 0.5f * level * open, 0.95f * level * open);
            Blob(glow, 2.6f * open, 2.6f * open, 0.05f, StormLord.Ink.Main, 0.4f * level * open);
            Blob(core, moon * 0.95f, moon * 0.95f, 0.06f, BossSignatureFx.MoonWhite, 0.75f * level * open);
            Blob(slit, 0.34f * pupil + 0.06f, moon * 0.92f, 0.08f, BossSignatureFx.Ink, 0.95f * level * open);
        }

        private void Blob(SpriteRenderer r, float wide, float tall, float lift, Color color, float alpha)
        {
            if (r == null) return;
            r.transform.position = at + Vector3.up * (ArenaTrialsFx.GroundLift + lift);
            r.transform.rotation = Quaternion.LookRotation(Vector3.down, new Vector3(-across.z, 0f, across.x));
            float unit = Mathf.Max(0.01f, r.sprite.bounds.extents.x);
            r.transform.localScale = new Vector3(Mathf.Max(0.001f, wide) / unit, Mathf.Max(0.001f, tall) / unit, 1f);
            ArenaTrialsFx.Tint(r, color, alpha);
        }

        /// <summary>吸：风贴着地往眼里卷，小个子跟着滑过去。</summary>
        private void Draw(float pull, float dt)
        {
            debt += dt * 150f * (0.4f + pull);
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 d = StormFx.AnyDir(), p = at + d * StormFx.Rnd(2.8f, StormArmsRules.EyeDraw);
                Vector3 inward = (-d * 0.85f + StormFx.Side(d) * 0.5f).normalized;
                BossSignatureFx.Put(drawn, p + Vector3.up * StormFx.Rnd(0.15f, 1.3f), inward * StormFx.Rnd(9f, 16f), StormFx.Rnd(0.04f, 0.08f), StormFx.Rnd(0.22f, 0.36f));
                if (Random.value < 0.35f) StormFx.Lay(dust, p + Vector3.up * 0.2f, inward * StormFx.Rnd(4f, 8f), StormFx.Rnd(0.6f, 1.3f), StormFx.Rnd(0.35f, 0.6f));
            }
            if (t < StormArmsRules.EyeOpen * 0.5f) return;
            StormArmsCombat.Around(player, at, StormArmsRules.EyeDraw, near);
            for (int i = 0; i < near.Count; i++)
            {
                if (!StormArmsCombat.Light(near[i]) || StormArmsCombat.Walled(at, near[i].Middle)) continue;
                Vector3 to = StormArmsCombat.Flat(at - near[i].At);
                float d = to.magnitude;
                if (d <= StormArmsRules.EyeNear) { StormArmsCombat.Shove(near[i], Vector3.zero, 0.1f); continue; }
                float left = Mathf.Max(0.1f, StormArmsRules.EyeOpen + StormArmsRules.EyePull - t);
                StormArmsCombat.Shove(near[i], to / d * Mathf.Min(StormArmsRules.EyeFastest, (d - StormArmsRules.EyeNear) / left), 0.1f);
            }
        }

        private void Burst()
        {
            burst = true;
            stage.Land();
            StormArmsCombat.Around(player, at, StormArmsRules.EyeRadius, near);
            for (int i = 0; i < near.Count; i++)
            {
                if (StormArmsCombat.Flat(near[i].At - at).magnitude > StormArmsRules.EyeRadius || Mathf.Abs(near[i].Middle.y - at.y) > 5f || StormArmsCombat.Walled(at, near[i].Middle)) continue;
                StormArmsCombat.Hurt(player, shot, near[i], fired * StormArmsRules.EyeShare, at);
                Vector3 away = StormArmsCombat.Flat(near[i].At - at);
                StormArmsCombat.Shove(near[i], (away.sqrMagnitude > 0.02f ? away.normalized : StormFx.AnyDir()) * 7f, 0.22f);
            }
            BossFxBrushWave.Launch(at, StormArmsRules.EyeRadius, BossSignatureFx.MoonWhite, 0.85f);
            BossRushFxKit.PlayBurst(at + Vector3.up, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 6.5f, 0.24f));
            StormFx.Ring(dust, at, 1.2f, 18, 9f, 1.6f, 1.5f, 0.9f);
            StormFx.Ring(sparks, at, 0.6f, 60, 13f, 5f, 0.06f, 0.5f);
            StormFx.Crown(stage.transform, StormLord.Ink, at, 3.2f, 0.7f);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBellShatter, at);
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, at);
            DragonKingFxShared.Shake(at, 0.7f);
        }
    }
}
