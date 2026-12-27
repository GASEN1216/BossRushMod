// ============================================================================
// ZheyueGround.cs - 突进落在哪：沿线一步一步探，走得过去才算
// ============================================================================
// 用主角自己的碰撞层：人走不过去的东西（墙、箱子、看不见的边界、关着的门），突进也过不去；敌人不算，从身上穿过去。
// 地面从胸口高度往下探，不从天上往下打，免得落到屋顶。连着悬空或高差太大，就停在最后一处站得住的地方。
// ============================================================================

using System.Collections.Generic;
using ECM2;
using UnityEngine;

namespace BossRush
{
    internal static class ZheyueGround
    {
        /// <summary>StepUp 是 45 度坡走一步的高差；Clear 是身子离地多高开始算挡：官方一步只跨 0.25 米，矮墙走不过去，突进也过不去。</summary>
        private const float Step = 0.4f, StepUp = 0.42f, Clear = 0.3f, StepDown = 0.75f, Chest = 1.15f;
        /// <summary>容得下多宽的缝：连着这么多步没有地还能接上，就跨过去。</summary>
        private const int GapSteps = 2;

        private static readonly RaycastHit[] Hits = new RaycastHit[24];
        private static readonly Collider[] Touching = new Collider[24];

        internal static CharacterMovement MoverOf(CharacterMainControl player)
        {
            return player != null && player.movementControl != null ? player.movementControl.GetComponent<CharacterMovement>() : null;
        }

        /// <summary>
        /// 把人搬到 at。官方的 SetPosition 每搬一次都把整个角色物体关掉再打开：那一帧的角色更新整个丢掉，动画也打回起点。
        /// 每帧都要搬的只能用这一个。
        /// </summary>
        internal static void Put(CharacterMovement mover, Vector3 at) { mover.SetPositionAndRotation(at, mover.transform.rotation, false); }

        private static int Solid(CharacterMovement mover)
        {
            int mask = mover != null ? (int)mover.collisionLayers : 0;
            return mask != 0 ? mask : FenHuangHalberdRuntime.WallLayerMask | FenHuangHalberdRuntime.GroundLayerMask;
        }

        /// <summary>从脚下沿 dir 探到 length，把真正站得住的点写进 path（第一个点就是起点）。</summary>
        internal static void Probe(CharacterMainControl player, Vector3 dir, float length, List<Vector3> path)
        {
            path.Clear();
            CharacterMovement mover = MoverOf(player);
            int mask = Solid(mover);
            float radius = mover != null ? Mathf.Clamp(mover.radius * 0.92f, 0.2f, 0.6f) : 0.3f;
            Vector3 cur = player.transform.position, ground;
            if (Floor(cur, cur.y, mask, out ground)) cur = ground;
            path.Add(cur);
            Vector3 at = cur;
            int gap = 0, good = 1;
            int steps = Mathf.CeilToInt(length / Step);
            for (int i = 1; i <= steps; i++)
            {
                float leg = i == steps ? length - Step * (steps - 1) : Step;
                if (leg < 0.02f) break;
                Vector3 next = at + dir * leg;
                bool footing = Floor(next, at.y, mask, out ground);
                if (footing) next = ground;
                if (Blocked(at, next, radius, mask)) break;
                at = next;
                path.Add(at);
                if (!footing)
                {
                    if (++gap > GapSteps) break;
                    continue;
                }
                gap = 0;
                good = path.Count;
            }
            if (path.Count > good) path.RemoveRange(good, path.Count - good);
        }

        /// <summary>这一段现在还走得通吗（画完以后门关上了、箱子推过来了）。走不通时给出还能走到第几成。</summary>
        internal static float Reach(CharacterMainControl player, ZheyueFold fold)
        {
            int mask = Solid(MoverOf(player));
            float total = Mathf.Max(0.01f, fold.Length), gone = 0f;
            for (int i = 1; i < fold.Points.Count; i++)
            {
                Vector3 a = fold.Points[i - 1], b = fold.Points[i];
                if (Blocked(a, b, 0.2f, mask)) return Mathf.Clamp01(gone / total);
                gone += Vector3.Distance(a, b);
            }
            return 1f;
        }

        private static bool Floor(Vector3 at, float from, int mask, out Vector3 point)
        {
            Vector3 top = new Vector3(at.x, from + Chest, at.z);
            int count = Physics.RaycastNonAlloc(top, Vector3.down, Hits, Chest + StepDown, mask | FenHuangHalberdRuntime.GroundLayerMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            point = at;
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].distance >= best || Someone(Hits[i].collider)) continue;
                best = Hits[i].distance;
                point = Hits[i].point;
            }
            return best < float.MaxValue && point.y - from <= StepUp;
        }

        private static bool Blocked(Vector3 a, Vector3 b, float radius, int mask)
        {
            Vector3 way = b - a;
            float length = way.magnitude;
            if (length < 1e-3f) return false;
            // 胶囊下沿抬到一步高：台阶和缓坡交给地面那一步管
            Vector3 low = Vector3.up * (Clear + radius), high = Vector3.up * Mathf.Max(Clear + radius + 0.05f, 1.55f - radius);
            int count = Physics.CapsuleCastNonAlloc(a + low, a + high, radius, way / length, Hits, length, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (Hits[i].distance > 0f && !Someone(Hits[i].collider)) return true;
            // 贴着墙起步时胶囊扫会略过已经碰着的那面：再补一条细线，和落点站不站得下
            count = Physics.RaycastNonAlloc(a + Vector3.up * Chest, way / length, Hits, length + radius * 0.5f, mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++) if (!Someone(Hits[i].collider)) return true;
            count = Physics.OverlapCapsuleNonAlloc(b + low, b + high, radius * 0.9f, Touching, mask, QueryTriggerInteraction.Ignore);
            bool stuck = false;
            for (int i = 0; i < count; i++)
            {
                stuck |= !Someone(Touching[i]);
                Touching[i] = null;
            }
            return stuck;
        }

        /// <summary>是活物就不挡路。</summary>
        private static bool Someone(Collider c)
        {
            return c == null || c.GetComponentInParent<CharacterMainControl>() != null;
        }
    }
}
