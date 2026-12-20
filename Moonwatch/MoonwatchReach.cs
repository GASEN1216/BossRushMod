using System;
using System.Collections.Generic;
using Duckov.Utilities;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 望月川交互点「够得着」（2026-12-18 owner：大坝那里很多交互点在墙里面或在头顶上，够不到）。
    /// 官方 CA_Interact.SearchInteractableAround 每帧只在主角脚底上方 0.5 m、朝准星挪 0.2 m 处查半径 0.3 m 的球，
    /// 交互层里碰到的取离主角最近的那个；不看墙，也不看高差。这里按同一规则判一处交互够不够得着：
    /// 站位是竖直射线打到的实地、人身胶囊不碰墙，从最近的可走导航点一步步走得过去（导航面铺进了洪峰河床，只信导航会站进水里），
    /// 导航点所在连通块是出生点、换层落点、门两侧或本层最大的那块，或者够大（柜顶、石堆顶那种小岛不算）；
    /// 站位上能选中、胸口和物件之间没隔着别的东西（从物件那头往回看也算：埋在石堆、柜里、墙里的物件从里往外看得见人），
    /// 就算够得着，原样不动。
    /// 够不着的挪到离物件最近的一处站位：机关只挪判定球（可见模型、交互提示和官方「取最近」比的物体位置都不动），
    /// 搜刮箱整只挪（箱子本身不显示，看到的是场景里的柜、摊、石堆）。找不到站位的不挪。
    /// </summary>
    internal sealed class MoonwatchReach
    {
        internal const float ProbeHeight = .5f, ProbeShift = .2f, ProbeRadius = .3f;
        // 物件四周 3 m、上 0.8 m 下 2.8 m 里每 0.2 m 找站位（头顶的柜面、墙上的电闸往下找地面）。
        private const float Range = 3f, Step = .2f, Above = .8f, Below = 2.8f;
        // 现有判定要让探测球扎进去 5 cm 才算选得中，贴着边擦到的不算（人站得稍偏一点就选不中）。
        private const float Margin = .05f;
        // 挪过去的判定球：站位胸口前 0.15 m、半径 0.4 m。人在站位一米内朝它就选得中，又不至于从薄墙另一侧也选得中。
        private const float Lean = .15f, Sensor = .4f;
        // 连通块不到 40 个导航三角形、又不是出生点 / 换层落点 / 本层最大的块，按柜顶石堆那种上不去的小岛算。
        private const int Island = 40;

        private readonly Dictionary<uint, int> areas = new Dictionary<uint, int>();
        private readonly HashSet<uint> seeds = new HashSet<uint>();
        private readonly NNConstraint walk = NNConstraint.None;
        private readonly List<Vector2> columns = new List<Vector2>();
        private readonly HashSet<Collider> own = new HashSet<Collider>();
        private readonly Collider[] near = new Collider[32];
        private readonly RaycastHit[] hits = new RaycastHit[16];
        private readonly float[] floors = new float[4];
        private readonly int solid;
        private readonly Vector3 crateCenter, crateHalf;
        internal int Kept, Moved, Missed;

        internal MoonwatchReach(IEnumerable<Vector3> anchors)
        {
            // 人身碰撞层同主角 ECM2 的 collisionLayers：地面、墙和默认层（运行时补的封墙在默认层）。
            var layers = GameplayDataSettings.Layers;
            solid = layers.groundLayerMask.value | layers.wallLayerMask.value | 1;
            walk.constrainWalkability = walk.walkable = true;
            var astar = AstarPath.active;
            var graphOf = new Dictionary<uint, uint>();
            foreach (var graph in astar.data.graphs)
                if (graph != null)
                    graph.GetNodes((Action<GraphNode>)(n =>
                    {
                        if (!n.Walkable) return;
                        int count;
                        areas.TryGetValue(n.Area, out count);
                        areas[n.Area] = count + 1;
                        graphOf[n.Area] = n.GraphIndex;
                    }));
            // 每层导航最大的那块是这层的地面，走楼梯上来的小平台（塔吊顶）也算一层。
            var largest = new Dictionary<uint, KeyValuePair<uint, int>>();
            foreach (var pair in areas)
            {
                KeyValuePair<uint, int> top;
                uint graph = graphOf[pair.Key];
                if (!largest.TryGetValue(graph, out top) || pair.Value > top.Value)
                    largest[graph] = new KeyValuePair<uint, int>(pair.Key, pair.Value);
            }
            foreach (var top in largest.Values) seeds.Add(top.Key);
            var above = NNConstraint.None;
            above.constrainWalkability = above.walkable = true;
            above.distanceMetric = DistanceMetric.ClosestAsSeenFromAbove();
            foreach (var p in anchors)
            {
                var hit = astar.GetNearest(p + Vector3.up, above);
                if (hit.node != null) seeds.Add(hit.node.Area);
            }
            for (float x = -Range; x <= Range + .01f; x += Step)
                for (float z = -Range; z <= Range + .01f; z += Step)
                    if (x * x + z * z <= Range * Range + .01f) columns.Add(new Vector2(x, z));
            columns.Sort((a, b) => a.sqrMagnitude.CompareTo(b.sqrMagnitude));
            // 官方战利品箱的判定盒；预制体上取不到就按实测的约 0.94 m 见方估。
            var prefab = GameplayDataSettings.Prefabs.LootBoxPrefab;
            BoxCollider box = null;
            if (prefab) box = prefab.interactCollider as BoxCollider;
            if (!box && prefab) box = prefab.GetComponent<BoxCollider>();
            crateCenter = box ? box.center : Vector3.up * .3f;
            crateHalf = box ? box.size * .5f : new Vector3(.47f, .3f, .47f);
        }

        /// <summary>机关：现有判定球在某处站位上选得中就不动；选不中把判定球挪到离物件最近那处站位的胸口前。</summary>
        internal bool Fit(SphereCollider sensor, Vector3 anchor)
        {
            Transform t = sensor.transform;
            float scale = Mathf.Max(Mathf.Abs(t.lossyScale.x), Mathf.Abs(t.lossyScale.y), Mathf.Abs(t.lossyScale.z));
            Vector3 center = t.TransformPoint(sensor.center);
            float radius = sensor.radius * scale;
            Vector3 stand;
            if (!Find(anchor, q => Vector3.Distance(q, center) - radius, Flat(center - anchor) + radius + ProbeShift + ProbeRadius, out stand))
                return false;
            sensor.center = t.InverseTransformPoint(Chest(stand, anchor));
            sensor.radius = Sensor / scale;
            Moved++;
            return true;
        }

        /// <summary>搜刮箱：返回箱子该放的位置。箱子判定盒按官方预制体和箱子朝向算，摆在站位胸口前；够得着的原样返回。</summary>
        internal Vector3 Crate(Vector3 at, float yaw)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f), back = Quaternion.Inverse(turn);
            Vector3 c = at + turn * crateCenter, half = crateHalf;
            Vector3 stand;
            if (!Find(at, q =>
                {
                    Vector3 d = back * (q - c);
                    d.x = Mathf.Max(0, Mathf.Abs(d.x) - half.x);
                    d.y = Mathf.Max(0, Mathf.Abs(d.y) - half.y);
                    d.z = Mathf.Max(0, Mathf.Abs(d.z) - half.z);
                    return d.magnitude;
                }, Flat(crateCenter) + new Vector2(half.x, half.z).magnitude + ProbeShift + ProbeRadius, out stand))
                return at;
            Moved++;
            // 判定盒中心对到站位胸口前；箱子按官方读的是物体位置，判定盒相对物体的偏移原样保留。
            return Chest(stand, at) - turn * crateCenter;
        }

        private static float Flat(Vector3 v)
        {
            v.y = 0;
            return v.magnitude;
        }

        private static Vector3 Chest(Vector3 stand, Vector3 anchor)
        {
            Vector3 toward = anchor - stand;
            toward.y = 0;
            float d = toward.magnitude;
            return stand + Vector3.up * ProbeHeight + (d > .01f ? toward * (Mathf.Min(Lean, d) / d) : Vector3.zero);
        }

        // 从离物件最近的一圈往外找站位。gap 是官方探测球心到判定体表面的距离；horizon 之外的站位已不可能选中现有判定。
        // 现有判定在某处站位上选得中返回 false（不用挪）；否则返回离物件最近的一处站位。
        private bool Find(Vector3 anchor, Func<Vector3, float> gap, float horizon, out Vector3 stand)
        {
            stand = anchor;
            Vector3 target = anchor + Vector3.up * .35f;
            CollectOwn(target);
            bool found = false;
            foreach (var column in columns)
            {
                if (found && column.magnitude > horizon) break;
                float x = anchor.x + column.x, z = anchor.z + column.y;
                int n = Floors(x, z, anchor.y + Above, anchor.y - Below);
                for (int i = 0; i < n; i++)
                {
                    var feet = new Vector3(x, floors[i], z);
                    if (Blocked(feet) || !Clear(feet, target)) continue;
                    // 查导航最费：已有备选站位、这处又选不中现有判定时不用再查。
                    bool selects = Selects(feet, gap);
                    if (found && !selects || !Live(feet)) continue;
                    if (selects)
                    {
                        Kept++;
                        return false;
                    }
                    found = true;
                    stand = feet;
                }
            }
            if (!found) Missed++;
            return found;
        }

        private bool Selects(Vector3 feet, Func<Vector3, float> gap)
        {
            Vector3 probe = feet + Vector3.up * ProbeHeight;
            for (int k = 0; k < 16; k++)
            {
                float a = k * Mathf.PI / 8;
                if (gap(probe + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ProbeShift) < ProbeRadius - Margin) return true;
            }
            return false;
        }

        // 自上而下逐层找朝上的实地（楼板、台面、地面），射线从上一层面下方 5 cm 接着往下打。
        private int Floors(float x, float z, float top, float bottom)
        {
            int n = 0;
            float y = top;
            while (n < floors.Length && y > bottom)
            {
                RaycastHit hit;
                if (!Physics.Raycast(new Vector3(x, y, z), Vector3.down, out hit, y - bottom, solid, QueryTriggerInteraction.Ignore))
                    break;
                if (hit.normal.y >= .7f) floors[n++] = hit.point.y;
                y = hit.point.y - .05f;
            }
            return n;
        }

        private bool Blocked(Vector3 feet)
        {
            return Physics.CheckCapsule(feet + Vector3.up * .56f, feet + Vector3.up * .72f, .28f, solid, QueryTriggerInteraction.Ignore);
        }

        // 站位得从导航面走得过去：取最近的导航点（水平 1.5 m 内、所在连通块走得到），从那里每 0.15 m 一步走到站位，
        // 每步脚下有实地、比上一步高低不过一步（0.25 m）、人身胶囊不碰墙。导航面离实地实测不过 ±0.07 m（p99），
        // 但按人身半径往里收过，窄屋里、贴墙处离导航面能有一米多；摊桌、柜顶比地面高出一大截，走不上去。
        private const float Walk = 1.5f, Pace = .15f, Lift = .25f;

        private bool Live(Vector3 feet)
        {
            var hit = AstarPath.active.GetNearest(feet, walk);
            if (hit.node == null) return false;
            Vector3 from = hit.position, flat = feet - from;
            flat.y = 0;
            float d = flat.magnitude;
            if (d > Walk || Mathf.Abs(feet.y - from.y) > Walk) return false;
            int size;
            if (!seeds.Contains(hit.node.Area) && !(areas.TryGetValue(hit.node.Area, out size) && size >= Island)) return false;
            float y = from.y;
            int steps = Mathf.Max(1, Mathf.CeilToInt(d / Pace));
            for (int i = 1; i <= steps; i++)
            {
                Vector3 p = from + flat * ((float)i / steps);
                RaycastHit ground;
                if (!Physics.Raycast(new Vector3(p.x, y + Lift + .05f, p.z), Vector3.down, out ground, 2 * Lift + .1f, solid, QueryTriggerInteraction.Ignore)
                    || ground.normal.y < .7f) return false;
                y = ground.point.y;
                if (Blocked(new Vector3(p.x, y, p.z))) return false;
            }
            return Mathf.Abs(y - feet.y) <= .1f;
        }

        // 物件自己：锚点上方 0.35 m、半径 0.5 m 内碰到的小件（柜、摊桌、石堆，三边都不过 3 m）。
        private void CollectOwn(Vector3 target)
        {
            own.Clear();
            int n = Physics.OverlapSphereNonAlloc(target, .5f, near, solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Vector3 size = near[i].bounds.size;
                if (size.x <= 3f && size.z <= 3f && size.y <= 3.2f) own.Add(near[i]);
            }
        }

        // 站位和物件之间只能隔着物件自己。合并过的大块碰撞（石堆、摊桌、柜子并进整片 Detail）认不出是不是物件自己，
        // 再从物件往回看一次：射线从碰撞体里面出发碰不到它，物件埋在里面时回看是通的。摊桌下的物资堆被桌面挡着胸口，
        // 从膝盖、腰、胸口三个高度各看一次，有一条通就算；隔着一堵墙时都不通。
        private static readonly float[] Sight = { .3f, .6f, 1f };

        private bool Clear(Vector3 feet, Vector3 target)
        {
            foreach (float h in Sight)
            {
                Vector3 eye = feet + Vector3.up * h, at = target + Vector3.up * (Mathf.Min(h, .5f) - .35f);
                if (Open(eye, at) || Open(at, eye)) return true;
            }
            return false;
        }

        private bool Open(Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            int n = Physics.RaycastNonAlloc(from, d.normalized, hits, d.magnitude, solid, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (!own.Contains(hits[i].collider)) return false;
            return true;
        }
    }

    internal sealed partial class MoonwatchSession
    {
        private MoonwatchReach reach;
        private readonly Dictionary<Vector3, Vector3> cratePlaces = new Dictionary<Vector3, Vector3>();
        private static readonly string[] FocusedLayers = { "observatory", "obs2", "obs3", "obs4", "gallery" };

        // Build 里机关全部挂好之后查一遍（读条期间）：固定位置的机关够不着，就把判定球挪到人站得到的地方；
        // 搜刮箱也在这里算好摆放位置，懒建时直接取。居民、小贩身上的对话跟着人走，不查；答到电台跟着主角走、开局之后才挂。
        // 全图约九百处、一口气查要将近一秒，分帧：主图每帧查到 ReachBudget 毫秒就让一帧；
        // 观测井、廊道要临时切那层的碰撞，一层一口气查完再复原，不跨帧留着别的层的碰撞。
        private IEnumerable<object> FitReaches()
        {
            var groups = new Dictionary<string, List<Action>>();
            Safe("reach", () => PlanReaches(groups));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            foreach (var pair in groups)
            {
                if (pair.Key != "main") Safe("reach", () => FitFocused(pair.Key, pair.Value));
                else
                    foreach (var fit in pair.Value)
                    {
                        Safe("reach", fit);
                        if (clock.ElapsedMilliseconds < ReachBudget) continue;
                        yield return null;
                        clock.Restart();
                    }
                if (clock.ElapsedMilliseconds < ReachBudget) continue;
                yield return null;
                clock.Restart();
            }
            if (reach != null) ModBehaviour.DevLog("[Moonwatch] REACH kept=" + reach.Kept + " moved=" + reach.Moved + " missed=" + reach.Missed);
        }

        private const long ReachBudget = 30;

        private void PlanReaches(Dictionary<string, List<Action>> groups)
        {
            // 走得到的连通块：出生点、换层落点，以及每扇门两侧（锁着的门把屋里切成单独的小块，开门后连得上）。
            var anchors = new List<Vector3> { root.transform.Find("Markers/StartPoints/PlayerSpawn/" + Spawn).position };
            foreach (var hop in navigation.Hops) anchors.Add(navigation.LandingCell(hop));
            foreach (var door in navigation.Mechanisms.GetArray("doors"))
            {
                var at = new Vector3(door.GetFloat("x", 0), door.GetFloat("base", 0), door.GetFloat("z", 0));
                anchors.Add(at + Vector3.right * 1.2f);
                anchors.Add(at + Vector3.left * 1.2f);
                anchors.Add(at + Vector3.forward * 1.2f);
                anchors.Add(at + Vector3.back * 1.2f);
            }
            reach = new MoonwatchReach(anchors);
            cratePlaces.Clear();
            foreach (var device in root.GetComponentsInChildren<MoonwatchDeviceInteractable>(true))
            {
                var sensor = device.GetComponent<SphereCollider>();
                if (!sensor || !sensor.enabled || !device.transform.parent || device.GetComponentInParent<CharacterMainControl>()) continue;
                Vector3 anchor = device.transform.parent.position;
                Queue(groups, anchor, () => reach.Fit(sensor, anchor));
            }
            foreach (var box in cabinets)
            {
                Vector3 at = box.Position;
                float yaw = box.Marker ? box.Marker.eulerAngles.y : 0f;
                Queue(groups, at, () => cratePlaces[at] = reach.Crate(at, yaw));
            }
            Physics.SyncTransforms();
        }

        // 观测井四层叠在一处，只开当前那层的碰撞；维修廊道的封墙进廊道才有。开着那层查，查完复原。
        private void FitFocused(string layer, List<Action> fits)
        {
            try
            {
                if (layer == "gallery") world.SetGallery(true);
                else world.ShowRegion(layer);
                Physics.SyncTransforms();
                foreach (var fit in fits) fit();
            }
            finally
            {
                if (layer == "gallery") world.SetGallery(false);
                else world.ShowRegion("main");
            }
        }

        private void Queue(Dictionary<string, List<Action>> groups, Vector3 at, Action fit)
        {
            string layer = FocusOf(at);
            List<Action> list;
            if (!groups.TryGetValue(layer, out list)) groups.Add(layer, list = new List<Action>());
            list.Add(fit);
        }

        private string FocusOf(Vector3 at)
        {
            var hit = AstarPath.active.GetNearest(at, NNConstraint.None);
            if (hit.node == null) return "main";
            foreach (string id in FocusedLayers)
                if (navigation.Mask(id).Contains((int)hit.node.GraphIndex)) return id;
            return "main";
        }

        // 搜刮箱的摆放位置：够得着原样，够不着挪到人站得到的地方（见 MoonwatchReach.Crate）。
        // 开局后才加进来的箱子（月亮落地、碎石堆）读条时没算到：第一次建箱时在主图层现算一次并记住；
        // 观测井、廊道那几层的碰撞平时关着，现算不准，原样放。
        internal Vector3 Reachable(Vector3 at, float yaw)
        {
            Vector3 place;
            if (cratePlaces.TryGetValue(at, out place)) return place;
            Vector3 fitted = at;
            if (reach != null && FocusOf(at) == "main") Safe("reach", () => fitted = reach.Crate(at, yaw));
            cratePlaces[at] = fitted;
            return fitted;
        }
    }
}
