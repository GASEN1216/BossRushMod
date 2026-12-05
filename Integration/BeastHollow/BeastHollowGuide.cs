// ============================================================================
// BeastHollowGuide.cs - 厅里的考古学家：跟在你旁边走，走到哪只跟前就忍不住说两句
// ============================================================================
// 厅里没有寻路图，沿着你走过的路跟；迎面走来就让开，落得太远就在你身后的路上赶上来。闲逛组件全程挂起，出厅时放开。
// ============================================================================

using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using Duckov.UI.DialogueBubbles;
using UnityEngine;

namespace BossRush
{
    internal sealed class BeastHollowGuide : IDisposable
    {
        private const float Near = 2.4f, Far = 3.6f, Close = 1.15f, Lost = 16f, Step = 0.55f, RemarkWithin = 3.6f, RemarkGap = 9f;
        private readonly CharacterMainControl guide, player;
        private readonly BeastHollowScenery scenery;
        private readonly BeastHollowExhibits exhibits;
        private readonly DuckNpcMovement movement;
        private readonly int wallMask;
        private readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<Vector3> trail = new List<Vector3>();
        private Vector3 goal;
        private bool walking, closed;
        private float nextRemark, nextLook, nextGoal;

        internal BeastHollowGuide(CharacterMainControl guide, CharacterMainControl player, BeastHollowScenery scenery, BeastHollowExhibits exhibits)
        {
            this.guide = guide;
            this.player = player;
            this.scenery = scenery;
            this.exhibits = exhibits;
            wallMask = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
            movement = guide.GetComponent<DuckNpcMovement>();
            if (movement != null) { movement.Hold(); movement.enabled = false; } // 挂起时它每帧还会改朝向
            nextRemark = Time.time + 4f;
        }

        internal void Tick(float now)
        {
            if (closed || guide == null || player == null) return;
            if (DialogueManager.IsDialogueActive)
            {
                Stop();
                guide.SetAimPoint(player.transform.position);
                return;
            }
            Vector3 here = player.transform.position;
            // 你忽然到了别处，原来那条路就不作数了。
            if (trail.Count > 0 && (trail[trail.Count - 1] - here).sqrMagnitude > 9f) trail.Clear();
            if (trail.Count == 0 || (trail[trail.Count - 1] - here).sqrMagnitude > Step * Step)
            {
                trail.Add(here);
                if (trail.Count > 120) trail.RemoveAt(0);
            }
            Vector3 to = here - guide.transform.position;
            to.y = 0f;
            float distance = to.magnitude;
            if (distance > Lost)
            {
                guide.SetPosition(trail[Mathf.Max(0, trail.Count - 9)] + Vector3.up * 0.1f);
                return;
            }
            if (distance < Close)
            {
                // 你往这边挤，就退开让路。
                walking = true;
                guide.SetRunInput(false);
                guide.SetMoveInput(Steer(distance > 0.05f ? -to / distance : guide.transform.right));
                guide.SetAimPoint(here);
            }
            else if (walking ? distance < Near : distance < Far)
            {
                Stop();
                guide.SetAimPoint(here);
            }
            else
            {
                walking = true;
                if (now >= nextGoal)
                {
                    nextGoal = now + 0.15f;
                    goal = Reachable(here);
                }
                Vector3 way = goal - guide.transform.position;
                way.y = 0f;
                Vector3 direction = way.sqrMagnitude > 0.01f ? way.normalized : to / distance;
                guide.SetRunInput(distance > 5f);
                guide.SetMoveInput(direction);
                guide.SetAimPoint(guide.transform.position + direction * 10f);
            }
            if (now >= nextLook && now >= nextRemark)
            {
                nextLook = now + 0.4f;
                Remark(now);
            }
        }

        /// <summary>你脚下走得到就直接过去，不然挑你走过的、离你最近又走得到的一步。</summary>
        private Vector3 Reachable(Vector3 here)
        {
            if (Clear(here)) return here;
            for (int i = trail.Count - 1; i >= 0; i--) if (Clear(trail[i])) return trail[i];
            return here;
        }

        private bool Clear(Vector3 to)
        {
            Vector3 from = guide.transform.position + Vector3.up * 0.6f, way = to + Vector3.up * 0.6f - from;
            float length = way.magnitude;
            return length < 0.1f || !Physics.SphereCast(from, 0.26f, way / length, out _, length, wallMask, QueryTriggerInteraction.Ignore);
        }

        private Vector3 Steer(Vector3 want)
        {
            Vector3 from = guide.transform.position + Vector3.up * 0.6f;
            for (int i = 0; i < 6; i++)
            {
                float angle = (i + 1) / 2 * 35f * (i % 2 == 0 ? 1f : -1f);
                Vector3 direction = Quaternion.Euler(0f, angle, 0f) * want;
                if (!Physics.SphereCast(from, 0.35f, direction, out _, 1.6f, wallMask, QueryTriggerInteraction.Ignore)) return direction;
            }
            return want;
        }

        private void Stop()
        {
            if (!walking) return;
            walking = false;
            guide.SetMoveInput(Vector3.zero);
            guide.SetRunInput(false);
        }

        private void Remark(float now)
        {
            HollowSpot near = null;
            float best = RemarkWithin;
            foreach (HollowSpot spot in exhibits.Spots)
            {
                if (told.Contains(spot.Family.Id)) continue;
                float d = Vector3.Distance(scenery.World(spot.Local), player.transform.position);
                if (d < best) { best = d; near = spot; }
            }
            if (near == null) return;
            told.Add(near.Family.Id);
            nextRemark = now + RemarkGap;
            DialogueBubblesManager.Show(ArchaeologistText.Remark(near.Family, near.Known, L10n.IsChinese, told.Count), guide.transform, -1f, false, false, -1f, 4f).Forget();
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            if (guide == null) return;
            Stop();
            if (movement != null) { movement.enabled = true; movement.Release(9f); } // 回到基地先陪你站一会儿
        }
    }
}
