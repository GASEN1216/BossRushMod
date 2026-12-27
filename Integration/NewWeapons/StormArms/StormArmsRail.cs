// ============================================================================
// StormArmsRail.cs - 道钉连弩：一发钉出一段轨道，下一发就有一节车头沿着它冲过去
// ============================================================================
// 官方那支箭照飞、照算伤害，两发都一样。轨道顺着地面铺，遇墙、遇坎就停；太短铺不成就只是一支箭。
// 车头撞到谁谁往两边飞；Boss 挨撞但撞不动。冲过一次，轨道就散了。
// ============================================================================

using System.Collections.Generic;
using Duckov.Utilities;
using UnityEngine;

namespace BossRush
{
    internal sealed class StormArmsRail
    {
        private const float Step = 0.75f, Gauge = 0.62f, Size = 0.6f;
        private static readonly Color Wood = new Color(0.17f, 0.12f, 0.09f), Steel = new Color(0.3f, 0.29f, 0.3f);

        private readonly CharacterMainControl player;
        private readonly StormBossStage stage;
        private readonly StormArmsParts parts;
        private readonly StormInk ink;
        private readonly Vector3 dir, side;
        private readonly List<Vector3> path = new List<Vector3>(20);
        private readonly LineRenderer[] rails = new LineRenderer[4];
        private readonly List<LineRenderer> ties = new List<LineRenderer>(18);
        private readonly ParticleSystem sparks, smoke, dust;
        private readonly HashSet<int> struck = new HashSet<int>();
        private readonly List<StormArmsTarget> near = new List<StormArmsTarget>(24);
        private StormArmsShot shot;
        private Transform engine;
        private SpriteRenderer lamp;
        private Light glow;
        private float age, run = -1f, gone, debt;
        private int nailed, rammed;

        /// <summary>还等着下一发吗。</summary>
        internal bool Open { get { return stage != null && run < 0f && age < StormArmsRules.RailStay; } }
        internal float Length { get { return (path.Count - 1) * Step; } }

        /// <summary>从脚前沿 dir 铺；铺不出 RailShort 米返回 null。</summary>
        internal static StormArmsRail Lay(MonoBehaviour owner, CharacterMainControl player, Vector3 dir, StormArmsParts parts)
        {
            dir = StormArmsCombat.Flat(dir).normalized;
            if (dir.sqrMagnitude < 0.5f) return null;
            var path = new List<Vector3>(20);
            Vector3 at = player.transform.position + dir * StormArmsRules.RailFirst;
            float reach = StormArmsRules.RailLong;
            RaycastHit wall;
            if (Physics.SphereCast(player.transform.position + Vector3.up * 0.8f, 0.3f, dir, out wall, StormArmsRules.RailFirst + reach, FenHuangHalberdRuntime.WallLayerMask, QueryTriggerInteraction.Ignore))
                reach = wall.distance - StormArmsRules.RailFirst;
            float y = player.transform.position.y;
            for (float d = 0f; d <= reach + 0.01f; d += Step)
            {
                Vector3 p = at + dir * d;
                RaycastHit ground;
                if (!Physics.Raycast(new Vector3(p.x, y + 1.1f, p.z), Vector3.down, out ground, 1.8f, GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) break;
                y = ground.point.y;
                path.Add(ground.point);
            }
            return (path.Count - 1) * Step < StormArmsRules.RailShort ? null : new StormArmsRail(owner, player, dir, path, parts);
        }

        private StormArmsRail(MonoBehaviour owner, CharacterMainControl player, Vector3 dir, List<Vector3> path, StormArmsParts parts)
        {
            this.player = player;
            this.parts = parts;
            this.dir = dir;
            this.path = path;
            side = StormFx.Side(dir);
            ink = StormEnvoy.InkOf(StormEnvoyKind.Derail);
            stage = StormBossStage.Create("StormArmsRail", path[0], owner, player, StormArmsRules.RailStay + 3f);
            for (int i = 0; i < rails.Length; i++)
            {
                bool bright = i >= 2;
                rails[i] = BossSignatureFx.Line(stage.transform, "Rail" + i, bright ? BossRushFxBlend.Additive : BossRushFxBlend.Alpha, bright ? BossRushFxKit.GainBright : BossRushFxKit.GainSoft, bright ? 0.05f : 0.22f, bright ? 4 : 3);
                rails[i].positionCount = 0;
            }
            sparks = StormFx.Sparks(stage.transform, ink.Hot, 160);
            smoke = StormFx.Puffs(stage.transform, "Smoke", ink.Dust, 0.6f, 2.1f, 70, 5);
            dust = StormFx.Dust(stage.transform, ink, 50);
            stage.Draw = Draw;
            StormArmsSound.Play(StormArmsSound.RailLay, path[0]);
        }

        private Vector3 At(float along)
        {
            float k = Mathf.Clamp(along / Step, 0f, path.Count - 1.001f);
            int i = (int)k;
            return Vector3.Lerp(path[i], path[i + 1], k - i);
        }

        /// <summary>下一发到了：车头从轨道这头冲出去。</summary>
        internal void Run(StormArmsShot shot)
        {
            this.shot = shot;
            run = 0f;
            gone = 0f;
            Nail(path.Count);
            engine = parts.Put(stage.transform, 0, "Engine");
            lamp = BossSignatureFx.Board(stage.transform, "Lamp", BossRushFxKit.GetSoftCircleSprite(), BossRushFxBlend.Additive, BossRushFxKit.GainHot);
            glow = BossSignatureFx.Lamp(stage.transform, Vector3.zero, ink.Main, 7f);
            StormFx.Ring(smoke, path[0], 0.5f, 9, 2.4f, 1.2f, 1.1f, 0.8f);
            StormArmsSound.Play(StormArmsSound.RailRun, path[0]);
        }

        private void Draw(float dt)
        {
            age += dt;
            if (run < 0f)
            {
                Nail(1 + Mathf.CeilToInt((path.Count - 1) * Mathf.Clamp01(age / StormArmsRules.RailLay)));
                float left = StormArmsRules.RailStay - age;
                Shade(left < 0.8f ? Mathf.Clamp01(left / 0.8f) : 1f, 0.16f + 0.5f * Mathf.Clamp01(1f - age / 0.5f));
                if (left > 0f) return;
                stage.Land();
                stage.End(0.2f);
                return;
            }
            float before = gone, length = Length;
            run += dt;
            gone = length * StormArmsRules.RailFront(run);
            if (engine != null) Ride(before, dt, length);
            float after = run - StormArmsRules.RailRun;
            Shade(Mathf.Clamp01(1f - after / 0.6f), 0.85f * Mathf.Clamp01(1f - after / 0.35f));
            if (after < 0.7f) return;
            stage.Land();
            stage.End(0.5f);
        }

        private void Ride(float before, float dt, float length)
        {
            Vector3 p = At(gone), ahead = At(Mathf.Min(length, gone + 0.6f)) - At(Mathf.Max(0f, gone - 0.6f));
            Vector3 heading = ahead.sqrMagnitude > 1e-4f ? ahead.normalized : dir;
            float grow = Mathf.Clamp01(0.35f + run / 0.1f);
            engine.SetPositionAndRotation(p + Vector3.up * (0.1f + 0.035f * Mathf.Sin(run * 90f)), Quaternion.LookRotation(heading) * Quaternion.Euler(0f, 0f, 1.6f * Mathf.Sin(run * 61f)));
            engine.localScale = Vector3.one * (Size * grow);
            Vector3 front = p + heading * 0.95f + Vector3.up * 0.95f;
            BossSignatureFx.Face(lamp, BossSignatureFx.ViewRotation(), 1.7f, 1.7f, BossSignatureFx.GoldWhite, 0.85f);
            lamp.transform.position = front;
            glow.transform.position = front + heading;
            glow.intensity = 2.6f;

            debt += dt * 90f;
            while (debt >= 1f)
            {
                debt -= 1f;
                Vector3 wheel = p + side * (Random.value < 0.5f ? Gauge : -Gauge) + Vector3.up * 0.12f;
                BossSignatureFx.Put(sparks, wheel, -heading * StormFx.Rnd(3f, 9f) + StormFx.Side(heading) * StormFx.Rnd(-3f, 3f) + Vector3.up * StormFx.Rnd(0.5f, 3f), StormFx.Rnd(0.03f, 0.07f), StormFx.Rnd(0.2f, 0.45f));
                if (Random.value < 0.65f) StormFx.Lay(smoke, p + heading * 0.6f + Vector3.up * 1.7f, -heading * StormFx.Rnd(1f, 3f) + Vector3.up * StormFx.Rnd(0.8f, 2f), StormFx.Rnd(0.9f, 1.9f), StormFx.Rnd(0.6f, 1.15f));
            }
            Ram(before);
            if (run < StormArmsRules.RailRun) return;

            // 到头：一声闷响，车头撞成一团黑烟
            Vector3 last = path[path.Count - 1];
            Object.Destroy(engine.gameObject);
            engine = null;
            lamp.color = Color.clear;
            glow.intensity = 0f;
            StormFx.Throw(smoke, last + Vector3.up * 0.8f, dir, 60f, 14, 1f, 5f, 0.6f, 2.4f, 0.9f, 1.7f, 0.5f, 1f);
            StormFx.Throw(sparks, last + Vector3.up * 0.5f, dir, 50f, 26, 4f, 12f, 1f, 5f, 0.04f, 0.09f, 0.3f, 0.6f);
            DragonKingFxShared.Shake(last, 0.35f);
        }

        private void Ram(float before)
        {
            Vector3 mid = At((before + gone) * 0.5f);
            StormArmsCombat.Around(player, mid, (gone - before) * 0.5f + 1.8f, near);
            for (int i = 0; i < near.Count; i++)
            {
                StormArmsTarget t = near[i];
                if (struck.Contains(t.Id) || Mathf.Abs(t.Middle.y - mid.y) > 3.5f) continue;
                Vector3 to = StormArmsCombat.Flat(t.At - path[0]);
                float along = Vector3.Dot(to, dir), across = Vector3.Dot(to, side);
                if (!StormArmsRules.RailHits(before, gone, along, across) || StormArmsCombat.Walled(At(Mathf.Clamp(along, 0f, Length)), t.Middle)) continue;
                struck.Add(t.Id);
                float way = Mathf.Abs(across) > 0.12f ? Mathf.Sign(across) : rammed % 2 == 0 ? 1f : -1f;
                if (!StormArmsCombat.Hurt(player, shot, t, StormArmsRules.RailRam, At(gone) - dir)) continue;
                rammed++;
                StormArmsCombat.Shove(t, side * (way * StormArmsRules.RailAside) + dir * StormArmsRules.RailAhead, StormArmsRules.RailThrow);
                StormFx.Throw(sparks, t.Middle, dir, 55f, 10, 4f, 11f, 1f, 5f, 0.04f, 0.08f, 0.25f, 0.5f);
                if (rammed == 1) { StormArmsSound.Play(StormArmsSound.RailRam, t.Middle); DragonKingFxShared.Shake(t.Middle, 0.4f); }
            }
        }

        /// <summary>钉到第 count 个点：枕木一根根落下来，两条轨跟着接过去。</summary>
        private void Nail(int count)
        {
            count = Mathf.Min(count, path.Count);
            while (nailed < count)
            {
                Vector3 p = path[nailed] + Vector3.up * (ArenaTrialsFx.GroundLift + 0.01f);
                LineRenderer tie = StormFx.Brush(stage.transform, "Tie" + nailed, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft, 0.3f, 2);
                tie.positionCount = 2;
                Vector3 off = side * (Gauge * 1.75f), skew = dir * StormFx.Rnd(-0.06f, 0.06f);
                tie.SetPosition(0, p - off - skew);
                tie.SetPosition(1, p + off + skew);
                ties.Add(tie);
                for (int i = 0; i < rails.Length; i++)
                {
                    rails[i].positionCount = nailed + 1;
                    rails[i].SetPosition(nailed, p + side * (i % 2 == 0 ? Gauge : -Gauge) + Vector3.up * (i < 2 ? 0.03f : 0.05f));
                }
                if (run < 0f)
                {
                    Vector3 nail = p + side * (nailed % 2 == 0 ? Gauge : -Gauge);
                    StormFx.Throw(sparks, nail, dir, 90f, 4, 1f, 4f, 1.5f, 4f, 0.03f, 0.06f, 0.15f, 0.35f);
                    StormFx.Lay(dust, nail, dir * 1.4f + Vector3.up * 0.5f, 0.5f, 0.5f);
                }
                nailed++;
            }
        }

        private void Shade(float level, float hot)
        {
            for (int i = 0; i < rails.Length; i++) ArenaTrialsFx.Tint(rails[i], i < 2 ? Steel : Color.Lerp(ink.Main, ink.Hot, hot), (i < 2 ? 0.95f : hot) * level);
            for (int i = 0; i < ties.Count; i++) ArenaTrialsFx.Tint(ties[i], Wood, 0.9f * level);
        }
    }
}
