// ============================================================================
// StormArmsSail.cs - 帆刃：挥一刀，风把人往走的方向带一段，也把飞来的子弹吹偏；连着第三刀整面帆张开
// ============================================================================
// 那一刀砍中多少还是官方近战结算；这里只管风：带人、吹子弹、第三刀的大风。
// 带人只走真站得住的地（同折月的探路），不会冲进墙里、冲下悬崖；翻滚时不带。
// ============================================================================

using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsSail
    {
        private readonly MonoBehaviour owner;
        private readonly List<Vector3> path = new List<Vector3>(16);
        private Vector3 drift, aim;
        private float driftFor, speed, windFor, last = -99f;
        private int count;
        private bool rang;

        internal StormArmsSail(MonoBehaviour owner) { this.owner = owner; }

        internal bool Busy { get { return driftFor > 0f || windFor > 0f; } }
        /// <summary>给实测读的：连着第几刀、吹偏过几颗。</summary>
        internal int Count { get { return count; } }
        internal int Blown;

        internal void Swing(CharacterMainControl player, ItemAgent_MeleeWeapon blade)
        {
            count = StormArmsRules.SailCount(count, Time.time - last);
            last = Time.time;
            aim = StormArmsCombat.Flat(player.CurrentAimDirection).normalized;
            if (aim.sqrMagnitude < 0.5f) aim = player.transform.forward;
            Vector3 move = StormArmsCombat.Flat(player.MoveInput);
            bool going = move.sqrMagnitude > 0.05f;
            windFor = StormArmsRules.SailWindSeconds;
            rang = false;
            driftFor = 0f;
            if (!player.Dashing && player.ridingVehicleType == 0 && player.movementControl.MovementEnabled)
            {
                drift = going ? move.normalized : aim;
                ZheyueGround.Probe(player, drift, going ? StormArmsRules.SailDrift : StormArmsRules.SailStep, path);
                float room = path.Count > 1 ? StormArmsCombat.Flat(path[path.Count - 1] - path[0]).magnitude : 0f;
                if (room > 0.15f)
                {
                    driftFor = StormArmsRules.SailDriftSeconds;
                    speed = room / driftFor;
                }
            }
            bool full = count == StormArmsRules.SailFull;
            StormArmsSound.Play(StormArmsSound.SailSwing, player.transform.position);
            if (full) StormArmsGust.Launch(owner, player, StormArmsShot.Of(blade), aim);
            else Puff(player);
        }

        internal void Frame(CharacterMainControl player, float dt)
        {
            if (driftFor > 0f)
            {
                driftFor -= dt;
                if (player.Dashing) driftFor = 0f;
                else
                {
                    MyriadItemRuntime.Stride(player);
                    player.SetForceMoveVelocity(driftFor > 0f ? drift * speed : Vector3.zero);
                }
            }
            if (windFor <= 0f) return;
            windFor -= dt;
            int n = StormArmsCombat.Blow(player, player.transform.position, StormArmsRules.SailWind, aim, StormArmsRules.SailWindHalf, Glance);
            Blown += n;
            if (n > 0 && !rang) { rang = true; BossSignatureFx.Sound(BossRushInkSkin.SfxChimeStone, player.transform.position); }
        }

        internal void Drop() { driftFor = windFor = 0f; count = 0; }

        private static void Glance(Vector3 at, Vector3 dir)
        {
            BossRushFxKit.PlayBurst(at, BossRushFxKit.Glint(BossSignatureFx.MoonWhite, 0.9f, 0.14f));
        }

        /// <summary>平常一刀：一片风刃从身前推出去，带起几片碎帆布。</summary>
        private void Puff(CharacterMainControl player)
        {
            StormInk ink = StormEnvoy.InkOf(StormEnvoyKind.Longsail);
            Vector3 from = player.transform.position + Vector3.up * 0.9f, dir = aim;
            StormBossStage stage = StormBossStage.Create("StormArmsSail", from, owner, player, 2f);
            var wind = new StormCrescent(stage.transform, ink);
            ParticleSystem mist = StormFx.Puffs(stage.transform, "Mist", ink.Main, 0.3f, 1.8f, 10, 3), cloth = StormFx.Flakes(stage.transform, ink.Hot, 8, 0.7f);
            StormFx.Throw(mist, from + dir * 1.2f, dir, 42f, 6, 2f, 6f, 0f, 0.6f, 0.6f, 1.1f, 0.25f, 0.5f);
            StormFx.Throw(cloth, from + dir * 1.4f, dir, 38f, 5, 3f, 7f, 0.4f, 1.6f, 0.1f, 0.2f, 0.4f, 0.8f);
            float t = 0f;
            stage.Draw = dt =>
            {
                t += dt;
                float k = Mathf.Clamp01(t / 0.24f);
                wind.Show(from + dir * Mathf.Lerp(1.3f, 3.3f, BossSignatureFx.EaseOut(k)), dir, Mathf.Lerp(1.1f, 1.7f, k), 0.85f * (1f - k * k));
                if (k < 1f) return;
                stage.Land();
                stage.End(0.1f);
            };
        }
    }

    /// <summary>第三刀：整面帆张开，一扇大风推出去。画到哪，推到哪。</summary>
    internal sealed class StormArmsGust
    {
        private readonly CharacterMainControl player;
        private readonly StormArmsShot shot;
        private readonly StormBossStage stage;
        private readonly StormCrescent first, second;
        private readonly StormArc rim;
        private readonly ParticleSystem mist, cloth, dust;
        private readonly Vector3 from, dir;
        private readonly HashSet<int> struck = new HashSet<int>();
        private readonly List<StormArmsTarget> near = new List<StormArmsTarget>(24);
        private float t, front, debt;

        internal static void Launch(MonoBehaviour owner, CharacterMainControl player, StormArmsShot shot, Vector3 dir) { new StormArmsGust(owner, player, shot, dir); }

        private StormArmsGust(MonoBehaviour owner, CharacterMainControl player, StormArmsShot shot, Vector3 dir)
        {
            this.player = player;
            this.shot = shot;
            this.dir = dir;
            from = player.transform.position;
            StormInk ink = StormEnvoy.InkOf(StormEnvoyKind.Longsail);
            stage = StormBossStage.Create("StormArmsGust", from, owner, player, 3f);
            first = new StormCrescent(stage.transform, ink);
            second = new StormCrescent(stage.transform, ink);
            rim = new StormArc(stage.transform, 0.9f, 0.12f, 40);
            mist = StormFx.Puffs(stage.transform, "Mist", ink.Main, 0.42f, 2.2f, 60, 2);
            cloth = StormFx.Flakes(stage.transform, ink.Hot, 40, 0.85f);
            dust = StormFx.Dust(stage.transform, ink, 50);
            StormFx.Throw(cloth, from + dir + Vector3.up, dir, StormArmsRules.GustHalf, 22, 5f, 15f, 0.5f, 3f, 0.12f, 0.3f, 0.5f, 1.1f);
            stage.Draw = Draw;
            BossSignatureFx.Sound(BossRushInkSkin.SfxWarDrum, from);
            BossSignatureFx.Sound(BossRushInkSkin.SfxBrushSweep, from);
            DragonKingFxShared.Shake(from + dir * 2f, 0.4f);
        }

        private void Draw(float dt)
        {
            t += dt;
            float before = front, k = Mathf.Clamp01(t / StormArmsRules.GustSeconds);
            front = StormArmsRules.GustLong * BossSignatureFx.EaseOut(k);
            float fade = 1f - BossSignatureFx.Smooth((t - StormArmsRules.GustSeconds * 0.6f) / 0.32f), yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float chord = Mathf.Sin(StormArmsRules.GustHalf * Mathf.Deg2Rad);
            first.Show(from + dir * front + Vector3.up * 0.7f, dir, Mathf.Max(0.8f, front * chord), 0.95f * fade);
            second.Show(from + dir * (front * 0.68f) + Vector3.up * 1.1f, dir, Mathf.Max(0.6f, front * 0.7f * chord), 0.6f * fade);
            rim.Place(from, Mathf.Max(0.5f, front), yaw - StormArmsRules.GustHalf, StormArmsRules.GustHalf * 2f);
            rim.Tint(BossSignatureFx.MoonWhite, 0.5f * fade, 0.55f * fade);
            if (k < 1f)
            {
                debt += dt * 170f;
                while (debt >= 1f)
                {
                    debt -= 1f;
                    Vector3 d = StormFx.Dir(yaw + StormFx.Rnd(-StormArmsRules.GustHalf, StormArmsRules.GustHalf));
                    StormFx.Lay(Random.value < 0.5f ? mist : dust, from + d * (front * StormFx.Rnd(0.6f, 1f)) + Vector3.up * StormFx.Rnd(0.2f, 1.1f), d * StormFx.Rnd(3f, 9f) + Vector3.up * StormFx.Rnd(0f, 1f), StormFx.Rnd(0.7f, 1.6f), StormFx.Rnd(0.35f, 0.8f));
                }
                Hit(before);
            }
            if (t < StormArmsRules.GustSeconds + 0.4f) return;
            stage.Land();
            stage.End(0.3f);
        }

        private void Hit(float before)
        {
            StormArmsCombat.Around(player, from, front + 0.8f, near);
            for (int i = 0; i < near.Count; i++)
            {
                StormArmsTarget it = near[i];
                if (struck.Contains(it.Id) || Mathf.Abs(it.Middle.y - from.y) > 4f) continue;
                Vector3 to = StormArmsCombat.Flat(it.At - from);
                float d = to.magnitude;
                if (!StormArmsRules.GustHits(before, front, d, d < 0.6f ? 0f : Vector3.Angle(dir, to)) || StormArmsCombat.Walled(from, it.Middle)) continue;
                struck.Add(it.Id);
                Vector3 away = d > 0.1f ? to / d : dir;
                if (StormArmsCombat.Hurt(player, shot, it, StormArmsRules.GustShare, from)) StormArmsCombat.Shove(it, away * StormArmsRules.GustPush, StormArmsRules.GustThrow);
            }
        }
    }
}
