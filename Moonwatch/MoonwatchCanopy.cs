using System.Collections.Generic;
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
        private List<GameObject> rail;
        private bool railHeld;

        // 套索站在栈道上时，桥上的护绳照官方 HalfObsticle 的做法登记进它的 nearByHalfObsticles，
        // 本图视线（Sees）不把登记过的半掩体算遮挡，套绳不再被身前护绳挡住。下了栈道或桥断就撤回。
        // 子弹不受影响：官方枪械虽给非主角持枪人追加这份名单，Projectile.Init 随后会重建已命中列表，原版敌人也一样。
        private void HoldRail(Post p)
        {
            bool want = !bridgeCut && p.Surface == "canopy";
            if (want == railHeld) return;
            if (rail == null)
            {
                rail = new List<GameObject>();
                var whole = root.transform.Find("States/outer.rope/whole");
                int wall = MoonwatchWorld.WallLayer;
                if (whole)
                    foreach (var shape in whole.GetComponentsInChildren<Collider>(true))
                    {
                        if (shape.isTrigger || shape.gameObject.layer != wall) continue;
                        rail.Add(shape.gameObject);
                        foreach (Transform sensor in shape.transform)
                            if (sensor.name == "MoonwatchSceneryHit") rail.Add(sensor.gameObject);
                    }
            }
            if (want) p.Actor.AddnearByHalfObsticles(rail);
            else p.Actor.RemoveNearByHalfObsticles(rail);
            railHeld = want;
        }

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

        // 预告前先判弧线：扑不到的位置（屋檐死角）不预告，免得屋瓦响了三声却不下来。
        private bool PlanPounce(Post cat, Vector3 feet, out Vector3 landing)
        {
            landing = feet;
            return leaper == null && cat.Actor.movementControl && TryLanding(surface, feet, out landing) &&
                LeapClear(cat.Actor.transform.position, landing);
        }

        private void StartPounce(Post cat, Vector3 at)
        {
            if (leaper != null || !cat.Actor.movementControl || !TryLanding(surface, at, out contact)) return;
            takeoff = cat.Actor.transform.position;
            if (!LeapClear(takeoff, contact)) return;
            leaper = cat;
            leapTime = 0;
            restoreLeap = cat.Actor.movementControl.enabled;
            cat.Actor.movementControl.enabled = false;
        }

        // 视线会撞到屋檐，判真实抛物线。分段检查实体墙和上层楼板，不能借跳跃穿屋顶；
        // 再按猫的身体（离地 0.3–1.15 m、半径 0.15 m）逐点查一遍，贴着外墙下扑会半个身子穿墙。
        private bool LeapClear(Vector3 from, Vector3 to)
        {
            if ((from - to).sqrMagnitude > 225 || world.Sheltered(to)) return false;
            var previous = from;
            for (int i = 1; i <= 12; i++)
            {
                var next = LeapPoint(from, to, i / 12f);
                if (LeapBlocked(previous, next)) return false;
                previous = next;
            }
            var layers = Duckov.Utilities.GameplayDataSettings.Layers;
            int solid = layers.wallLayerMask | layers.groundLayerMask;
            for (int i = 1; i < 24; i++)
            {
                var body = LeapPoint(from, to, i / 24f);
                if (Physics.CheckCapsule(body + Vector3.up * .45f, body + Vector3.up, .15f, solid, QueryTriggerInteraction.Ignore)) return false;
            }
            return true;
        }

        private Vector3 LeapPoint(float t)
        {
            return LeapPoint(takeoff, contact, t);
        }

        private static Vector3 LeapPoint(Vector3 from, Vector3 to, float t)
        {
            float rise = 6 + Mathf.Max(0, from.y - to.y);
            return Vector3.Lerp(from, to, t) + Vector3.up * (rise * t * (1 - t));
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
