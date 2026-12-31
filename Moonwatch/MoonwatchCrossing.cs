using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Pathfinding;
using UnityEngine;
using UnityEngine.UI;

namespace BossRush
{
    // 跨层与洪峰的收尾：界外换层补短黑场；官方脱困的位置表按层分开存；洪峰时被深水围栏关在河里的人送上岸。
    internal sealed partial class MoonwatchSession
    {
        private MoonwatchDip dip;

        // 设计 README「独立室内区传送」：界外换层是读条 → 黑场 → 落地。导流洞、厂房三层和各处副图都搭在主图界外，
        // 不遮一下，镜头会在同一帧从坝上跳到几百米外的洞里，显示也一起换掉。
        private void Dip()
        {
            try
            {
                if (dip == null) dip = new MoonwatchDip();
                dip.Play();
            }
            catch (Exception e) { TickFault("dip", e); }
        }

        // 落点不可用时读条白读一趟，没有任何反馈。
        private static string WayBlocked
        {
            get { return L10n.T("那头被堵住了，过不去。", "The way through is blocked."); }
        }

        // 官方脱困（PlayerPositionBackupManager）只有一张按时间记的位置表。不分层的话，刚进导流洞、厂房或楼上就脱困，
        // 会被送回上一层的旧坐标，本趟却仍按原层显示和开放交互：脚下没有画面，楼梯和井口也都用不了。
        // 设计要求照百兽厅隔离回退记录，这里按 M 图层各存一张，换层时换表。
        private static readonly FieldInfo RecoveryHistory =
            typeof(PlayerPositionBackupManager).GetField("backups", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo RecoveryPoint = RecoveryHistory == null || !RecoveryHistory.FieldType.IsGenericType ? null
            : RecoveryHistory.FieldType.GetGenericArguments()[0].GetField("position", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        private readonly Dictionary<string, object> recoveryByLayer = new Dictionary<string, object>(StringComparer.Ordinal);
        private PlayerPositionBackupManager recovery;
        private bool recoverySought;
        private string recoveryLayer;

        private void SyncRecoveryLayer()
        {
            string layer = MapLayer;
            if (recoveryLayer == null) { recoveryLayer = layer; return; }
            if (string.Equals(layer, recoveryLayer, StringComparison.Ordinal)) return;
            string left = recoveryLayer;
            recoveryLayer = layer;
            if (!FindRecovery()) return;
            object current = RecoveryHistory.GetValue(recovery);
            if (current != null)
            {
                // 换层那一帧官方可能已先记下一条新层的点（两边 Update 先后不定），它不属于旧层，摘掉。
                IList old = current as IList;
                if (old != null && old.Count > 0 && RecoveryPoint != null
                    && (((Vector3)RecoveryPoint.GetValue(old[old.Count - 1])) - player.transform.position).sqrMagnitude < 1f)
                    old.RemoveAt(old.Count - 1);
                recoveryByLayer[left] = current;
            }
            object next;
            if (!recoveryByLayer.TryGetValue(layer, out next) || next == null)
                next = Activator.CreateInstance(RecoveryHistory.FieldType);
            RecoveryHistory.SetValue(recovery, next);
        }

        private bool FindRecovery()
        {
            if (!recoverySought)
            {
                recoverySought = true;
                LevelManager level = LevelManager.Instance;
                recovery = level ? level.GetComponentInChildren<PlayerPositionBackupManager>(true) : null;
                if (!recovery || RecoveryHistory == null)
                    Debug.LogWarning(MoonwatchRaidScene.LogTag + " 官方脱困位置表未接管，换层后脱困可能回到别层");
            }
            return recovery && RecoveryHistory != null;
        }

        private void RemoveRotorBackups(Vector3 floor)
        {
            if (RecoveryPoint == null || !FindRecovery()) return;
            object history;
            // 使用已经接管的层，避免换层当帧删到上一层的位置表。
            if (recoveryLayer == "G") history = RecoveryHistory.GetValue(recovery);
            else if (!recoveryByLayer.TryGetValue("G", out history)) return;
            var points = history as IList;
            if (points == null) return;
            // 原版回退只比较距离。当年的安全点现在可能在新落地的转子里面。
            for (int i = points.Count - 1; i >= 0; i--)
                if (InsideRotorFootprint((Vector3)RecoveryPoint.GetValue(points[i]), floor, PlantBodyRadius))
                    points.RemoveAt(i);
        }

        // MW32：洪峰（洞内渗水高位）那一刻还站在河槽深水里的人，会被同时立起来的深水围栏关在墙后，要等 180 秒退水。
        // 围栏两个方向都挡，只改数据留不出口。判据：人不在导航面上，到最近可走导航点的直线只隔着
        // 隐形空气墙、没有实体墙；不在急流里的还要比那一点低 0.3 m 以上，免得把贴着墙站在岸上的人送走。
        // 隔着的可能只有常驻空气墙：人卡在新墙和常驻墙之间的窄缝时，直线上已经碰不到新墙。
        // 直线被洞壁这类实体墙挡住时，再往八个方向各找两处岸点（同样的条件）：有一处直线没墙就是能自己走出去，不管；
        // 有只隔空气墙的，取最近的。照急流冲人上岸的跳法每秒送一跳，最多 3 m，离任何墙都还远时才在水里跳；
        // 够得着墙就一跳落到岸上导航面里（不落急流），胶囊不压墙。送岸本身不掉血。
        // 站在急流面上的人另有冲人上岸；洞里不冲人、主图冲不动时也走这里，否则 MW32 把能走出去的急流变成走不出去的掉血坑。
        // 急流里先只试「落到岸上」（landOnly），送成了这一跳不冲也不扣血；离墙还远时朝岸跳一步的那种排在冲人之后，
        // 只在冲不动时跳，跳成了这一跳也不扣血。冲得动的照常冲、照常掉血。
        // 导流洞贴洞壁的缝里，到哪处岸的直线都擦着洞壁：先隔着新墙挪到缝外一步，再从那一步看岸（两跳都只许穿空气墙）。
        private static readonly Vector3[] AshoreProbes =
        {
            new Vector3(1, 0, 0), new Vector3(.7071f, 0, .7071f), new Vector3(0, 0, 1), new Vector3(-.7071f, 0, .7071f),
            new Vector3(-1, 0, 0), new Vector3(-.7071f, 0, -.7071f), new Vector3(0, 0, -1), new Vector3(.7071f, 0, -.7071f),
        };

        // 缝里找出口用的格子：人脚下为中心、半米一格、半径 9 格；按距离由近到远铺开，最多看 CreviceBudget 格。
        private const int CreviceRadius = 9, CreviceBudget = 240;
        private const float CreviceStep = .5f;
        private float[] creviceFloor;
        private bool[] creviceSeen;
        private int[] creviceQueue;

        private bool FreeFromFloodWall(Vector3 at, bool surge, bool landOnly)
        {
            Vector3 bank;
            float clear;
            int walls = Ashore(at, at, surge, out bank, out clear);
            if (walls == 3) return false;
            if (walls == 2)
            {
                float best = float.MaxValue;
                foreach (var d in AshoreProbes)
                    for (float r = 3f; r <= 6f; r += 3f)
                    {
                        Vector3 b;
                        float c;
                        int v = Ashore(at, at + d * r, surge, out b, out c);
                        if (v == 0) return false;
                        float far = (b - at).sqrMagnitude;
                        if (v == 1 && far < best) { best = far; bank = b; clear = c; walls = 1; }
                    }
                if (walls == 2 && surge && CreviceExit(at, out bank)) { clear = 0f; walls = 1; }
            }
            if (walls != 1) return false;
            Vector3 dir = bank - at;
            dir.y = 0;
            dir.Normalize();
            Vector3 to;
            if (clear > SurgeLeap + .5f)
            {
                if (landOnly) return false;
                float floor;
                to = at + dir * SurgeLeap;
                if (!world.TryGroundAt(new Vector3(to.x, Mathf.Max(at.y, bank.y) + .35f, to.z), out floor)) return false;
                to.y = floor + .05f;
            }
            else if ((!TryLanding(region, bank + dir * .45f, out to) && !TryLanding(region, bank, out to))
                || navigation.InSurge(region, to)) return false;
            player.SetPosition(to);
            Debug.Log(MoonwatchRaidScene.LogTag + " FLOOD_WALL_RESCUE " + region + " " + at + " -> " + to);
            return true;
        }

        // 缝里：四面不是新墙就是洞壁，出口只有一两掌宽，直线怎么拉都擦着洞壁。在脚下铺半米格往外找，
        // 相邻两格之间只许穿空气墙（齐胸高看墙）、地面高差不过半米；找到第一格能看到岸的（只隔空气墙或没墙），就落那处岸。
        private bool CreviceExit(Vector3 at, out Vector3 bank)
        {
            bank = at;
            int n = 2 * CreviceRadius + 1;
            if (creviceSeen == null)
            {
                creviceFloor = new float[n * n];
                creviceSeen = new bool[n * n];
                creviceQueue = new int[n * n];
            }
            Array.Clear(creviceSeen, 0, creviceSeen.Length);
            int head = 0, tail = 0, start = CreviceRadius * n + CreviceRadius;
            creviceFloor[start] = at.y;
            creviceSeen[start] = true;
            creviceQueue[tail++] = start;
            while (head < tail && head < CreviceBudget)
            {
                int cell = creviceQueue[head++], cx = cell % n, cz = cell / n;
                Vector3 from = new Vector3(at.x + (cx - CreviceRadius) * CreviceStep, creviceFloor[cell], at.z + (cz - CreviceRadius) * CreviceStep);
                Vector3 b;
                float c;
                if (cell != start && Ashore(from, from, true, out b, out c) <= 1) { bank = b; return true; }
                for (int k = 0; k < 4; k++)
                {
                    int nx = cx + (k == 0 ? 1 : k == 1 ? -1 : 0), nz = cz + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (nx < 0 || nz < 0 || nx >= n || nz >= n || creviceSeen[nz * n + nx]) continue;
                    Vector3 to = new Vector3(at.x + (nx - CreviceRadius) * CreviceStep, from.y, at.z + (nz - CreviceRadius) * CreviceStep);
                    float floor;
                    if (!world.TryGroundAt(new Vector3(to.x, from.y + .6f, to.z), out floor) || Mathf.Abs(floor - from.y) > .5f) continue;
                    to.y = floor;
                    if (world.WallsBetween(from + Vector3.up, to + Vector3.up, out c) > 1) continue;
                    creviceSeen[nz * n + nx] = true;
                    creviceFloor[nz * n + nx] = floor;
                    creviceQueue[tail++] = nz * n + nx;
                }
            }
            return false;
        }

        // 从 probe 附近取最近的可走导航点当岸。返回 0 = 人已在导航面上，或到岸的直线没有墙（走得出去）；
        // 1 = 只隔空气墙；2 = 隔着实体墙；3 = 这处岸不能用（找不到、太远、不在急流里却不比岸低）。
        // 岸点常落在急流面的边上，这里不查急流，送到的落点再查。
        private int Ashore(Vector3 at, Vector3 probe, bool surge, out Vector3 bank, out float clear)
        {
            bank = at;
            clear = 0f;
            NNConstraint c = NNConstraint.None;
            c.graphMask = navigation.Mask(region);
            c.constrainWalkability = c.walkable = true;
            var hit = AstarPath.active.GetNearest(probe, c);
            if (hit.node == null) return 3;
            bank = hit.position;
            Vector3 dir = bank - at;
            dir.y = 0;
            float reach = dir.magnitude;
            if (reach < .2f) return 0;
            if (reach > 12f || (!surge && at.y > bank.y - .3f)) return 3;
            return world.WallsBetween(at + Vector3.up * .5f, bank + Vector3.up * .5f, out clear);
        }
    }

    /// <summary>
    /// 界外换层的短黑场：落地那一帧全黑，稍停后淡开，约半秒。只用自己的一块全屏黑图，
    /// 不借官方 BlackScreen（它和切图加载共用一个引用计数，会话中途切图时容易错位留黑）。
    /// </summary>
    internal sealed class MoonwatchDip : IDisposable
    {
        private const float Hold = .08f, Fade = .4f;
        private readonly Canvas canvas;
        private readonly Image black;
        private float age = -1f;

        internal MoonwatchDip()
        {
            canvas = BossRushUI.CreateCanvasRoot("BossRush_MoonwatchDip", BossRushUILayers.Cutscene, false);
            black = new GameObject("Black").AddComponent<Image>();
            black.raycastTarget = false;
            RectTransform rect = black.rectTransform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            canvas.gameObject.SetActive(false);
        }

        internal void Play()
        {
            if (!canvas) return;
            age = 0f;
            black.color = Color.black;
            canvas.gameObject.SetActive(true);
        }

        /// <summary>用不受暂停影响的时间：读条已完成，暂停菜单盖上来时也不该停在全黑。</summary>
        internal void Tick(float dt)
        {
            if (age < 0f) return;
            if (!canvas) { age = -1f; return; }
            age += dt;
            float t = Mathf.Clamp01((age - Hold) / Fade);
            if (t >= 1f)
            {
                age = -1f;
                canvas.gameObject.SetActive(false);
                return;
            }
            black.color = new Color(0f, 0f, 0f, 1f - t * t * (3f - 2f * t));
        }

        public void Dispose()
        {
            age = -1f;
            if (canvas) UnityEngine.Object.Destroy(canvas.gameObject);
        }
    }
}
