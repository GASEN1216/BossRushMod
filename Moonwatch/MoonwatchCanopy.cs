using UnityEngine;
using Pathfinding;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private Transform lowerRung, upperRung;
        private Vector3 lastPlank;
        private GameObject hoistBlock;
        private Post hoister, leaper, roofWalker;
        private bool restoreMovement, restoreLeap;
        private int roofWarnings;
        private float hoistTime, leapTime, roofAt;
        private Vector3 underRope, takeoff, contact;

        private bool BelowBridge(Vector3 at, out Vector3 floor)
        {
            floor = at;
            if (!MoonwatchFieldRules.OverSpan(at.x, at.z)) return false;
            at.y -= 2;
            return TryLanding("main", at, out floor);
        }

        // 只有已经走到塔脚，才可走作者导出的同一个梯口。战斗打断后仍核对实际距离。
        private bool ApproachSpan(Post post, Pattern phase)
        {
            if (bridgeCut || !lowerRung || !upperRung) { phase.Climbing = false; return false; }
            if (elapsed < phase.Order || post.AI.WaitingForPathResult()) return true;
            phase.Order = elapsed + 1.5f;
            bool below = post.Surface == "main";
            Vector3 goal = below ? lowerRung.position : new Vector3(-105, 12.6f, -230);
            Vector3 pos = post.Actor.transform.position;
            if (below && (pos - goal).sqrMagnitude <= 2.72f)
            {
                Vector3 end;
                if (TryLanding("canopy", upperRung.position, out end)) LandPost(post, "canopy", end);
                return true;
            }
            if (!below && MoonwatchFieldRules.OverSpan(pos.x, pos.z))
            {
                phase.Climbing = false;
                post.AI.patrolPosition = goal;
                if ((player.transform.position - pos).sqrMagnitude < 1600 && Sees(post, player.transform.position))
                    post.AI.SetNoticedToTarget(player.mainDamageReceiver);
                return false;
            }
            post.AI.searchedEnemy = null;
            post.AI.patrolPosition = goal;
            post.AI.MoveToPos(goal);
            return true;
        }

        private bool StartHoist(Post post)
        {
            underRope = player.transform.position;
            if (surface == "canopy" || !player.movementControl ||
                Physics.SphereCast(underRope + Vector3.up, .3f, Vector3.up, out _, 1.65f,
                    Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask |
                    Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask, QueryTriggerInteraction.Ignore)) return false;
            hoistBlock = new GameObject("MoonwatchHoist");
            hoistBlock.transform.SetParent(root.transform, false);
            hoister = post;
            hoistTime = 0;
            restoreMovement = player.movementControl.enabled;
            try
            {
                InputManager.DisableInput(hoistBlock);
                player.movementControl.enabled = false;
                return true;
            }
            catch { ReleaseHoist(); throw; }
        }

        private void TickHoist(float dt)
        {
            if (surface == "canopy" && (lastPlank - player.transform.position).sqrMagnitude >= 1)
            {
                lastPlank = player.transform.position;
                sounds.Play("bridge_step", player.transform);
                if (!bridgeCut)
                {
                    float sway = Oscillation("rope_bridge", "idle_sway", "bridge_plank_11", elapsed);
                    if (Mathf.Abs(sway) > .001f) SkyIslandImpactFx.Shake(lastPlank, Mathf.Abs(sway) * .35f);
                }
                Noise(player.transform, player.Running ? 25 : 15);
            }
            if (!hoistBlock) return;
            hoistTime += dt;
            if (hoistTime >= 1.5f || !hoister.Alive || region != "main" || bridgeCut) { ReleaseHoist(); return; }
            float rise = Mathf.Clamp01(Mathf.Min(hoistTime, 1.5f - hoistTime) / .25f);
            player.SetPosition(underRope + Vector3.up * (1.4f * rise));
        }

        private void ReleaseHoist()
        {
            if (!hoistBlock) return;
            try
            {
                if (player && player.movementControl)
                {
                    player.movementControl.enabled = restoreMovement;
                    if (region == "main") player.SetPosition(underRope);
                }
            }
            finally
            {
                Destroy(hoistBlock);
                hoistBlock = null;
                hoister = null;
            }
        }

        // 飞猫居中的开局点离檐口六米多。先在屋顶图上走到目标一侧的檐口，再预告下扑。
        private bool ReachEaves(Post cat, Vector3 feet)
        {
            if (surface == "roofs") return true;
            var here = cat.Actor.transform.position;
            var query = NNConstraint.None;
            query.graphMask = navigation.Mask("roofs");
            query.constrainWalkability = query.walkable = true;
            query.distanceMetric = DistanceMetric.ClosestAsSeenFromAbove();
            var nearest = AstarPath.active.GetNearest(new Vector3(feet.x, here.y, feet.z), query);
            if (nearest.node == null) return false;
            var edge = nearest.position;
            if (Mathf.Abs(edge.y - here.y) > 2 || (edge - here).sqrMagnitude > 256) return false;
            if ((edge - here).sqrMagnitude <= 2.56f) return true;
            if (elapsed >= cat.NextOrder && !cat.AI.WaitingForPathResult())
            {
                cat.NextOrder = elapsed + 1.5f;
                cat.AI.patrolPosition = edge;
                cat.AI.MoveToPos(edge);
            }
            return false;
        }

        private void StartPounce(Post cat, Vector3 at)
        {
            if (leaper != null || !cat.Actor.movementControl || !TryLanding(surface, at, out contact)) return;
            takeoff = cat.Actor.transform.position;
            if ((takeoff - contact).sqrMagnitude > 225 || world.Sheltered(contact)) return;
            // 视线会撞到屋檐，判真实抛物线。分段检查实体墙和上层楼板，不能借跳跃穿屋顶。
            var previous = takeoff;
            for (int i = 1; i <= 12; i++)
            {
                var next = LeapPoint(i / 12f);
                if (LeapBlocked(previous, next)) return;
                previous = next;
            }
            leaper = cat;
            leapTime = 0;
            restoreLeap = cat.Actor.movementControl.enabled;
            cat.Actor.movementControl.enabled = false;
        }

        private Vector3 LeapPoint(float t)
        {
            float rise = 6 + Mathf.Max(0, takeoff.y - contact.y);
            return Vector3.Lerp(takeoff, contact, t) + Vector3.up * (rise * t * (1 - t));
        }

        private static bool LeapBlocked(Vector3 a, Vector3 b)
        {
            var layers = Duckov.Utilities.GameplayDataSettings.Layers;
            return Physics.Linecast(a + Vector3.up * .65f, b + Vector3.up * .65f,
                layers.wallLayerMask | layers.groundLayerMask, QueryTriggerInteraction.Ignore);
        }

        private void TickPounce(float dt)
        {
            if (roofWarnings > 0 && elapsed >= roofAt)
            {
                roofWarnings--;
                roofAt = elapsed + .45f;
                if (roofWalker.Alive)
                {
                    sounds.Play("roof_step", roofWalker.Actor.transform);
                    show?.Cue("zuodihu_feimao", 1, roofWalker.Actor.transform.position, .5f);
                }
            }
            if (leaper == null) return;
            if (!leaper.Alive || region != "main") { EndPounce(); return; }
            float before = leapTime;
            leapTime += dt;
            float t = Mathf.Clamp01(1 - Mathf.Abs(leapTime - .45f) / .45f);
            var next = LeapPoint(t);
            var here = leaper.Actor.transform.position;
            if (LeapBlocked(here, next)) { EndPounce(); return; }
            leaper.Actor.SetPosition(next);
            if (before < .45f && leapTime >= .45f)
            {
                sounds.Play("pounce_land", leaper.Actor.transform);
                show?.Cue("zuodihu_feimao", 2, contact);
                if (!player.Dashing && (player.transform.position - contact).sqrMagnitude < 4)
                    Impact(playerHealth, .14f, contact);
            }
            if (leapTime >= .9f) EndPounce();
        }

        private void EndPounce()
        {
            if (leaper == null) return;
            var cat = leaper;
            leaper = null;
            if (!cat.Actor || !cat.Actor.movementControl) return;
            cat.Actor.movementControl.enabled = restoreLeap;
            if (cat.Alive) cat.Actor.SetPosition(takeoff);
        }
    }
}
