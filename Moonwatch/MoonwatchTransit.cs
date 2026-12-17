using System;
using BossRush.Utils;
using Pathfinding;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private string region = "main";
        private string surface = "main";
        private int journeyDuty;
        private Transform trolley;
        private GameObject cableBlock;
        private Vector3 landing, cableOrigin;
        private bool movementWasEnabled;
        private float cableTime;
        private bool riding, returningTrolley;
        internal string Region { get { return region; } }
        internal string MapLayer { get { return region == "main" ? surface : region; } }

        private bool TryLanding(string graph, Vector3 requested, out Vector3 position)
        {
            position = requested;
            float ground;
            if (!world.TryGroundAt(requested, out ground)) return false;
            requested.y = ground;
            NNConstraint c = NNConstraint.None;
            c.graphMask = navigation.Mask(graph);
            c.constrainWalkability = c.walkable = true;
            var hit = AstarPath.active.GetNearest(requested, c);
            if (hit.node == null || !hit.node.Walkable || Vector3.Distance(hit.position, requested) > 1.5f)
                return false;
            if (!world.TryGroundAt(hit.position, out ground) || Mathf.Abs(ground - hit.position.y) > .4f)
                return false;
            position = hit.position;
            position.y = ground + .05f;
            return true;
        }

        private void BindCable()
        {
            if (states == null || !(trolley = states.Mover("zipline_trolley"))) return;
            // 互动锚点不随滑车下行。仅在作者平台与滑车齐全时挂接。
            states.Pose("zipline_trolley", "tower");
            cableOrigin = trolley.position - Vector3.up * 2.8f;
            Vector3 platform;
            if (!TryLanding("tower", cableOrigin, out platform)) throw new InvalidOperationException("zipline_trolley/tower");
            var station = new GameObject("MoonwatchCableStation").transform;
            station.SetParent(root.transform, false);
            station.position = platform;
            MoonwatchDevices.Bind(station, 1f, () => MoonwatchDevices.Zip,
                () => IsReady && !riding && !returningTrolley && region == "main" && surface == "tower", RideCable);
        }

        private static readonly Vector3 CableEnd = new Vector3(150f, 3.71f, 85f);
        private Vector3 Cable(float t)
        {
            return Vector3.Lerp(cableOrigin, CableEnd, t) + Vector3.up * (.65f - 4*t*(1-t));
        }

        private void RideCable()
        {
            if (!TryLanding("main", CableEnd, out landing)) { Status(WayBlocked, false); return; }
            cableBlock = new GameObject("MoonwatchCableInput");
            cableBlock.transform.SetParent(root.transform, false);
            movementWasEnabled = player.movementControl.enabled;
            riding = true;
            cableTime = 0;
            try
            {
                InputManager.DisableInput(cableBlock);
                player.movementControl.enabled = false;
                show?.Cue("zipline_sparks", 1, trolley.position);
                show?.Loop("zipline_sparks", 2, trolley);
                show?.Act(player, "player_zipline", "zipline_grab");
                sounds.Play("zip_latch", trolley);
                sounds.Play("zip_ride", trolley);
                Noise(trolley, 40);
            }
            catch { ReleaseCable(); throw; }
        }

        private void TickCable(float dt)
        {
            if ((!riding && !returningTrolley) || dt <= 0) return;
            float before = cableTime;
            cableTime += dt;
            if (before < .3f && cableTime >= .3f) show?.Act(player, "player_zipline", "zipline_hang", 3.7f);
            if (cableTime < 4)
            {
                Vector3 at = Cable(cableTime / 4);
                trolley.position = at + Vector3.up * 2.15f;
                player.SetPosition(at);
                return;
            }
            if (before < 4)
            {
                returningTrolley = true;
                if (!TryLanding("main", CableEnd, out landing)) landing = cableOrigin;
                player.SetPosition(landing);
                if (landing != cableOrigin) surface = "main";
                player.movementControl.enabled = movementWasEnabled;
                show?.Stop("zipline_sparks", 2, trolley);
                show?.Cue("zipline_sparks", 3, trolley.position);
                sounds.Play("zip_brake", trolley);
            }
            if (riding && cableTime >= 4.3f) ReleaseCable();
            float t = Mathf.Clamp01(1 - (cableTime - 4) / 20);
            trolley.position = Cable(t) + Vector3.up * 2.15f;
            if (t <= 0) returningTrolley = false;
        }

        private void ReleaseCable()
        {
            if (riding && player && player.movementControl) player.movementControl.enabled = movementWasEnabled;
            if (cableBlock) Destroy(cableBlock);
            cableBlock = null;
            riding = false;
        }

        internal static string Destination(string to)
        {
            switch (to)
            {
                case "tower": return L10n.T("坝顶塔台", "Crest Tower");
                case "gallery": return L10n.T("坝体维修廊道", "Dam Maintenance Gallery");
                case "upper": return L10n.T("楼上", "Upper Floors");
                case "roofs": return L10n.T("老街屋顶", "Old Street Rooftops");
                case "canopy": return L10n.T("林场树上栈道", "Forest Canopy Walk");
                case "dome_ring": return L10n.T("圆顶检修环道", "Dome Maintenance Ring");
                case "truck_roof": return L10n.T("翻斗车顶", "Tipper Roof");
                case "air_raid": return L10n.T("人防地道", "Civil Defense Tunnel");
                case "archive": return L10n.T("坝史馆地下库房", "Dam Museum Archives");
                case "obs2": return L10n.T("宿舍与储藏室", "Dormitory and Storage");
                case "obs3": return L10n.T("数据机房", "Data Room");
                case "obs4": return L10n.T("井底", "Shaft Bottom");
                case "observatory": return L10n.T("地下观测室", "Underground Observatory");
                case "conveyor": return L10n.T("输料廊道", "Conveyor Gallery");
                case "soundstage": return L10n.T("七号片场地下摄影棚", "Unit 7 Underground Sound Stage");
                case "tunnel": return L10n.T("导流洞", "Diversion Tunnel");
                case "G": return L10n.T("发电机层（含安装间）", "Generator Floor & Erection Bay");
                case "T": return L10n.T("水轮机层", "Turbine Floor");
                case "D": return L10n.T("蜗壳与尾水管层", "Scroll Case & Draft Tube Floor");
                default: return L10n.T("回到地面", "Back to Surface");
            }
        }

        // 同一主场景内的两个端点。上下层导航图互不连通，必须从对应一侧跨层。
        private void BindSurfaceLinks()
        {
            foreach (var hop in navigation.Hops)
            {
                string id = hop.GetString("source", "");
                if (!id.EndsWith("-a", StringComparison.Ordinal) && !id.EndsWith("-b", StringComparison.Ordinal)) continue;
                string other = id.Substring(0, id.Length - 1) + (id.EndsWith("-a", StringComparison.Ordinal) ? "b" : "a");
                var back = navigation.Hops.Find(h => h.GetString("source", "") == other);
                if (back == null || hop.GetBool("oneWay", false)) throw new FormatException("缺少返回点 " + id);
                string from = back.GetString("dest", ""), to = hop.GetString("dest", "");
                if (states != null && from != hop.GetString("layer", "")) throw new FormatException("起点 " + id);
                var destination = root.transform.Find("Markers/Interact/" + other);
                if (!destination) throw new FormatException("缺少落点 " + other);
                int blocked = hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0);
                string stair = id.Substring(0, id.Length - 2);
                if (Array.IndexOf(WalkedStairs, stair) >= 0) continue;
                if (Array.IndexOf(CappedStairs, stair) >= 0)
                {
                    if (id.EndsWith("-a", StringComparison.Ordinal)) AddCappedStair(hop, back, blocked, destination);
                    continue;
                }
                bool tea = id.StartsWith("ladder-s_tea-", StringComparison.Ordinal);
                bool vault = id.StartsWith("station-vault-", StringComparison.Ordinal);
                bool wired = id.StartsWith("station-vault-0-", StringComparison.Ordinal);
                var device = MoonwatchDevices.Bind(root, "Interact/" + id, vault ? 4 : hop.GetFloat("seconds", 2),
                    () => SurfaceLabel(id, from, to),
                    () => IsReady && !riding && !hoistBlock && region == "main" && surface == from &&
                        (!tea || teaStarted < 0 && states?.Current("outer.teahouse") != "shut") &&
                        (blocked & ((FloodPhase == "peak" ? 2 : 0) | (Wet ? 4 : 0))) == 0,
                    () =>
                    {
                        Vector3 landingPoint;
                        var goal = states == null ? destination.position : ResolveFeet(to, navigation.LandingCell(hop));
                        if (!TryLanding(to, goal, out landingPoint)) { Status(WayBlocked, false); return; }
                        player.SetPosition(landingPoint);
                        surface = to;
                        world.SetGallery(to == "gallery");
                        map?.Tick(landingPoint);
                        if (vault && !(wired && alarmCut)) Noise(destination, 25);
                    });
                if (wired) device.HoldSeconds = () => alarmCut ? 1 : 4;
                if ((blocked & 2) != 0) floodReads.Add(device);
            }
        }

        internal static string SurfaceLabel(string id, string from, string to)
        {
            if (id.StartsWith("station-", StringComparison.Ordinal)) return L10n.T("翻过站墙矮段", "Vault the low wall");
            if (id.StartsWith("back_window", StringComparison.Ordinal)) return L10n.T("翻窗", "Climb through window");
            if (from == "truck_roof" || from == "dome_ring" || from == "tower")
                return L10n.T("沿梯下到地面", "Climb down to ground level");
            if (to == "truck_roof") return L10n.T("翻斗车侧梯", "Tipper Side Ladder");
            if (to == "dome_ring") return L10n.T("圆顶检修梯", "Dome Maintenance Ladder");
            if (to == "gallery") return L10n.T("维修廊道", "Maintenance Gallery");
            if (from == "gallery") return L10n.T("离开维修廊道", "Leave Maintenance Gallery");
            return to == "main" ? L10n.T("下楼", "Go down") : L10n.T("上楼", "Go up");
        }

        private Vector3 ResolveFeet(string graph, Vector3 point)
        {
            var c = NNConstraint.None;
            c.graphMask = navigation.Mask(graph);
            c.constrainWalkability = c.walkable = true;
            c.distanceMetric = DistanceMetric.ClosestAsSeenFromAbove();
            var hit = AstarPath.active.GetNearest(point, c);
            if (hit.node != null) point.y = hit.position.y;
            return point;
        }

        private void BindLinks()
        {
            PrepareSurfaces();
            if (states != null)
            {
                liftBase = states.PosePosition("lift", "G");
                ParkElevator("main");
            }
            foreach (var link in navigation.Mechanisms.GetArray("links"))
            {
                string id = link.GetString("id", "");
                string from = link.GetString("from", ""), to = link.GetString("to", "");
                string kind = link.GetString("sourceId", "");
                if (!MoonwatchRaidScene.OpenLayer(from) || !MoonwatchRaidScene.OpenLayer(to)) continue;
                if (kind == "zipline") continue; // 单向滑行走 BindCable，不能再注册一条瞬移。
                var hop = navigation.Hops.Find(h => h.GetString("source", "") == id && h.GetString("dest", "") == to);
                if (hop == null || states != null && (hop.GetString("layer", "") != from ||
                    hop.GetString("lockMode", "") == "insideOnly" && (from == "main" || !hop.GetBool("oneWay", false))))
                    throw new InvalidOperationException("缺少层间导航 " + id);
                var point = link.GetArray("land");
                var at = new Vector3(point[0].AsFloat(0), 0, point[1].AsFloat(0));
                // land 是区域内坐标，在这里换算一次，主图与斜坡按对应图找真实脚高。
                switch (to)
                {
                    case "tunnel": at += new Vector3(520, 0, -240); break;
                    case "G": at += new Vector3(424, 2.5f, -112); break;
                    case "T": at += new Vector3(504, -2.5f, -112); break;
                    case "D": at += new Vector3(584, -8, -112); break;
                    case "main": at.y = kind == "lift" ? 10 : kind == "outlet" ? 0 : 3; break;
                    default:
                        float east, height;
                        MoonwatchRooms.Offset(to, out east, out height);
                        at.x += east;
                        at.y = height;
                        break;
                }
                if (states != null) at = navigation.LandingCell(hop);
                // 三套检修通道均有独立标记和落点，只开放本趟检修机组。
                string variant = link.GetString("variant", "");
                string shape = link.GetString("kind", "");
                if (shape == "stair" || shape == "spiral")
                {
                    AddStairLink(id, kind, shape, from, to, at, variant,
                        hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0));
                    continue;
                }
                float transferTime = link.GetFloat("transferSeconds", 2);
                MoonwatchDeviceInteractable device = null;
                device = MoonwatchDevices.Bind(root, "Interact/" + id, transferTime,
                    () => kind == "lift" ? LiftLabel(from) : LinkLabel(kind, to),
                    () => IsReady && !riding && !hoistBlock && surface == "main"
                        && (liftControl ? liftControl == device : region == from)
                        && (string.IsNullOrEmpty(variant) || variant == InspectionUnit)
                        && (kind != "lift" || CanLift && player.movementControl)
                        && (kind != "outlet" || (CanStartFerry && states?.Current("seep") != "high"))
                        && (hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0) & ((FloodPhase == "peak" ? 2 : 0) | (Wet ? 4 : 0))) == 0,
                    () => SwitchRegion(kind, to, at));
                if (kind == "outlet" || (hop.GetInt("blocked", hop.GetBool("blockedOnPeak", false) ? 2 : 0) & 2) != 0) floodReads.Add(device);
                if (kind == "lift")
                {
                    float crankTime = link.GetFloat("crankSeconds", 20);
                    device.HoldSeconds = () => Powered ? transferTime : crankTime;
                    device.AdvanceRide = TickElevator;
                    device.Operating = on =>
                    {
                        if (on) BoardElevator(device, from == "G");
                        else if (!liftControl || liftControl == device) ReleaseElevator();
                    };
                    if (from == "G") BindLiftExtraction(device);
                }
            }
            BindCable();
        }

        // 洪峰封住的读条（出②与涨水封路的换层）。官方读条途中不再复查可用条件，读满才发现走不了，
        // 会白读一条、没有提示。设计 D3：洪峰到达这一帧打断，并提示改道。
        private readonly System.Collections.Generic.HashSet<MoonwatchDeviceInteractable> floodReads =
            new System.Collections.Generic.HashSet<MoonwatchDeviceInteractable>();

        private void InterruptFloodReads()
        {
            var action = player ? player.interactAction : null;
            var target = action ? action.InteractingTarget as MoonwatchDeviceInteractable : null;
            if (!target || !floodReads.Contains(target)) return;
            target.StopInteract();
            Status(region == "tunnel"
                ? L10n.T("洪峰顶住了出口铁栅，推不开了！退回洞里，走集水井爬梯。",
                    "The flood crest is pinning the outlet grille shut! Back into the tunnel and take the sump shaft ladder.")
                : L10n.T("洪峰漫上来了，这段过不去，改走坝顶或桥上！",
                    "The flood crest is over this stretch. Go by the dam crest or the bridges!"), false);
        }

        private string LiftLabel(string from)
        {
            if (from == "G")
                return Powered ? L10n.T("乘电梯上坝顶", "Ride to Dam Crest")
                    : L10n.T("手摇电梯上坝顶", "Crank Lift to Dam Crest");
            return Powered ? L10n.T("乘电梯下到发电机层", "Ride to Generator Floor")
                : L10n.T("手摇电梯下到发电机层", "Crank Lift to Generator Floor");
        }

        private void BindLiftExtraction(MoonwatchDeviceInteractable device)
        {
            var group = NPCInteractionGroupHelper.PrepareGroupedInteractionOwner(device, MoonwatchRaidScene.LogTag);
            var option = NPCInteractionGroupHelper.AddSubInteractable<MoonwatchDeviceInteractable>(device.transform,
                "Extract", group, x =>
                {
                    NPCInteractionGroupHelper.GetOrCreateGroupList(x, MoonwatchRaidScene.LogTag);
                    x.Bind("lift_extract", 0,
                        () => L10n.T("乘电梯撤离回基地（离圈取消）", "Extract to Base (leave circle to cancel)"),
                        () => IsReady && !riding && !hoistBlock && !liftControl && region == "G" && CanLift,
                        () => extraction.RequestLift());
                });
            if (!option) throw new InvalidOperationException("缺少电梯撤离选项");
            // 组员只由主按钮展开，避免独立传感器在下梯时抢到默认选项。
            option.GetComponent<Collider>().enabled = false;
        }

        private Transform crankHandle;
        private float crankPeriod;
        internal bool CanLift
        {
            get { return Powered || TidegateInventory.Find(player, BossRushItemIds.MoonwatchFreightLiftCrank) != null; }
        }

        private GameObject crankProp;
        private bool cranking;
        private void ReleaseCrank()
        {
            if (cranking) sounds.Stop("lift_crank_loop");
            cranking = false;
            crankPeriod = 0;
            if (crankProp) Destroy(crankProp);
            crankProp = null;
        }

        private void Crank(Transform at, float dt)
        {
            if (!at || Powered || dt <= 0)
            {
                if (cranking) ReleaseCrank();
                return;
            }
            if (!cranking)
            {
                cranking = true;
                sounds.Play("lift_crank_loop", at, true);
            }
            if (!crankProp && crankPeriod <= 0)
                crankProp = MoonwatchModels.Copy("mw_lift_crank", player.RightHandSocket, player);
            if (crankProp)
                crankProp.transform.localRotation = Quaternion.AngleAxis(Reel("freight_lift", "crank_loop",
                    "lift_crank", elapsed) * 360, Vector3.forward);
            if ((crankPeriod -= dt) > 0) return;
            crankPeriod = 1;
            Noise(at, 25);
        }

        internal static string LinkLabel(string kind, string to)
        {
            if (kind == "soundstage_0") return L10n.T("掀开活板门下去", "Lift the trapdoor and climb down");
            if (kind == "soundstage_1") return L10n.T("顺楼梯上到道具间", "Climb the stairs to the prop room");
            if (kind == "soundstage_2") return L10n.T("钻进涵管，从芦苇里出去", "Crawl through the culvert into the reeds");
            if (kind.StartsWith("spiral_", StringComparison.Ordinal))
                return L10n.T("螺旋梯", "Spiral Staircase");
            if (kind.StartsWith("chute_", StringComparison.Ordinal))
                return L10n.T("溜槽", "Chute");
            if (kind == "lift") return MoonwatchDevices.Lift;
            if (kind == "well") return MoonwatchDevices.Well;
            if (kind == "outlet") return MoonwatchDevices.Outlet;
            if (kind == "tail" || kind == "tail2" || kind == "tail3") return MoonwatchDevices.Tail;
            return Destination(to);
        }

        private void SwitchRegion(string kind, string to, Vector3 requested)
        {
            if (!MoonwatchRaidScene.OpenLayer(to) || hoistBlock || riding || !player.movementControl) return;
            if (kind == "lift" && states != null && !liftControl) return;
            string before = region;
            string previousSurface = surface;
            Vector3 start = player.transform.position;
            bool enabled = player.movementControl.enabled;
            try
            {
                player.movementControl.enabled = false;
                // 从厂房南门或其他楼层首次进 G 时，乘梯前轿厢应已在此层。
                ParkElevator(to);
                world.ShowRegion(to);
                Vector3 at;
                if (!TryLanding(to, ResolveFeet(to, requested), out at))
                {
                    ParkElevator(before);
                    world.ShowRegion(before);
                    ApplyRegionLighting(start);
                    Debug.LogWarning("[Moonwatch] 层间落点不可用 " + to + " " + requested);
                    Status(WayBlocked, false);
                    return;
                }
                if (kind == "lift" && to == "G" && states != null) at.y += .15f;
                player.SetPosition(at);
                region = to;
                surface = "main";
                if (before != to) Dip();
                ApplyRegionLighting(at);
                map?.Tick(at);
                if (kind == "lift")
                {
                    sounds.Play("lift_gate", player.transform);
                    liftArrived = true;
                }
                if (kind == "outlet") journeyDuty |= 1 << 9;
            }
            catch
            {
                ParkElevator(before);
                world.ShowRegion(before);
                region = before;
                surface = previousSurface;
                player.SetPosition(start);
                ApplyRegionLighting(start);
                map?.Tick(start);
                throw;
            }
            finally
            {
                if (player && player.movementControl) player.movementControl.enabled = enabled;
            }
        }

        // 能直接走通的楼梯两头不挂交互：上下由 TrackSurface 按脚下导航面改认所在面。
        private static readonly string[] WalkedStairs = { "zip_stairs", "ext_stair_2f" };
        // 楼板压住梯顶头高、走到最后几级就顶住的楼梯：走上梯段后半程送到楼上，走到楼上梯口送回梯脚。
        private static readonly string[] CappedStairs = { "control_stairs", "dorm2_stairs" };
        private static readonly string[] OpenSurfaces = { "main", "upper", "tower", "roofs", "canopy", "dome_ring", "truck_roof" };

        // 走进去就换层的楼梯口。窗口是脚高相对 Base 的上下限，区域是 Start 到 End 线段两侧 Radius 内。
        private sealed class StairMouth
        {
            internal string Kind, From, To, Variant;
            internal bool Region, Armed;
            internal int Blocked;
            internal Vector3 Start, End, Landing, Push;
            internal float Base, Low, High, Radius;

            internal bool Contains(Vector3 feet)
            {
                float h = feet.y - Base;
                if (h < Low || h > High) return false;
                var p = new Vector2(feet.x, feet.z);
                var a = new Vector2(Start.x, Start.z);
                var ab = new Vector2(End.x, End.z) - a;
                float t = ab.sqrMagnitude > .0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
                return (a + ab * t - p).sqrMagnitude <= Radius * Radius;
            }
        }

        private readonly System.Collections.Generic.List<StairMouth> mouths = new System.Collections.Generic.List<StairMouth>();
        private readonly System.Collections.Generic.List<string> trackedSurfaces = new System.Collections.Generic.List<string>();
        private NNConstraint footing;
        private string stairRegion;
        private float stairProbe, stairRest;
        private readonly Collider[] buried = new Collider[8];
        private readonly RaycastHit[] between = new RaycastHit[8];

        // 厂房楼梯间的梯段走几级就到头（另一层的碰撞不在这一层）：往目的层方向走下 / 走上 0.4 m 就换层。
        // 观测井环梯每层走到井底平台换到下一层，下一层落在井口边，站上井口边回到上一层井底。
        // 落点都在对向入口的窗口外或刚好站在对向入口里；入口要先离开一次才再生效，不会来回弹。
        private void AddStairLink(string id, string kind, string shape, string from, string to, Vector3 at, string variant, int blocked)
        {
            var mark = root.transform.Find("Markers/Interact/" + id);
            if (!mark) throw new InvalidOperationException(id);
            float floor = mark.position.y;
            var m = new StairMouth { Kind = kind, From = from, To = to, Variant = variant, Region = true, Blocked = blocked,
                Start = mark.position, End = mark.position, Landing = at, Base = floor };
            bool up;
            if (shape == "spiral")
            {
                // 四层叠在一处，下层井口与上层井底同高，按层序判上下。
                float east, above, below;
                MoonwatchRooms.Offset(to, out east, out above);
                MoonwatchRooms.Offset(from, out east, out below);
                up = above > below;
                m.Radius = up ? .6f : 1.1f;
                m.Low = -.6f;
                m.High = .6f;
            }
            else
            {
                up = ResolveFeet(to, at).y > floor;
                m.Radius = 2.2f;
                m.Low = up ? .4f : -3f;
                m.High = up ? 3f : -.4f;
            }
            mouths.Add(m);
        }

        private void AddCappedStair(BossRushJsonValue climb, BossRushJsonValue descend, int blocked, Transform top)
        {
            var bottom = root.transform.Find("Markers/Interact/" + climb.GetString("source", ""));
            string low = descend.GetString("dest", ""), high = climb.GetString("dest", "");
            if (!bottom) throw new FormatException("缺少梯脚 " + climb.GetString("source", ""));
            Vector3 a = ResolveFeet(low, bottom.position), b = ResolveFeet(high, top.position), edge;
            if (b.y < a.y + 1 || !StairEdge(a, b, out edge)) throw new FormatException("找不到梯口 " + climb.GetString("source", ""));
            Vector3 run = b - a;
            run.y = 0;
            run.Normalize();
            float rise = b.y - a.y;
            Vector3 upper = states == null ? top.position : ResolveFeet(high, navigation.LandingCell(climb));
            Vector3 lower = states == null ? bottom.position : ResolveFeet(low, navigation.LandingCell(descend));
            // 两头都要朝梯段方向推着走才换：梯上停脚、倒着走下来不会被拽回楼上。
            // 往下走出楼板边人会悬着漂过梯井，下行入口从楼板边往梯井里多伸 0.9 m。
            mouths.Add(new StairMouth { Kind = "stairs", From = low, To = high, Blocked = blocked, Start = a, End = edge,
                Landing = upper, Base = a.y, Low = rise * .45f, High = rise - .3f, Radius = .9f, Push = run });
            mouths.Add(new StairMouth { Kind = "stairs", From = high, To = low, Blocked = blocked, Start = edge - run * .9f,
                End = edge + run * .15f, Landing = lower, Base = b.y, Low = -.9f, High = .5f, Radius = .55f, Push = -run });
        }

        // 从楼上落脚点朝梯脚逐 0.1 m 往下打射线，地面掉下去 0.3 m 处就是楼板边。
        private static bool StairEdge(Vector3 bottom, Vector3 top, out Vector3 edge)
        {
            edge = top;
            Vector3 run = bottom - top;
            run.y = 0;
            float length = run.magnitude;
            if (length < .5f) return false;
            run /= length;
            int mask = Duckov.Utilities.GameplayDataSettings.Layers.groundLayerMask |
                Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask;
            for (float s = 0; s < length; s += .1f)
            {
                Vector3 p = top + run * s;
                RaycastHit hit;
                if (!Physics.Raycast(p + Vector3.up * .6f, Vector3.down, out hit, 1f, mask, QueryTriggerInteraction.Ignore) ||
                    hit.point.y < top.y - .3f)
                    return s > .25f;
                edge = p;
            }
            return false;
        }

        private void PrepareSurfaces()
        {
            footing = NNConstraint.None;
            footing.constrainWalkability = footing.walkable = true;
            foreach (string id in OpenSurfaces)
            {
                try { navigation.Mask(id); trackedSurfaces.Add(id); }
                catch (ArgumentOutOfRangeException) { }
            }
        }

        private bool OnSurface(string graph, Vector3 feet, float reach)
        {
            footing.graphMask = navigation.Mask(graph);
            var hit = AstarPath.active.GetNearest(feet, footing);
            return hit.node != null && (hit.position - feet).sqrMagnitude <= reach * reach;
        }

        // 主场景里各面导航图互不连通。脚下离开当前面 0.6 m 以上、又踩在别的面上时改认所在面（真楼梯、从楼上跳下）。
        // 廊道两头有封口，只能经交互进出，不参与自动认面。
        private void TrackSurface(Vector3 feet)
        {
            if (surface == "gallery" || footing == null || OnSurface(surface, feet, .6f)) return;
            foreach (string to in trackedSurfaces)
            {
                if (to == surface || !OnSurface(to, feet, .35f)) continue;
                surface = to;
                map?.Tick(feet);
                return;
            }
        }

        // 每 0.2 秒一次；站在当前面上时只查一次最近导航点。
        private void TickStairs(float dt)
        {
            if (dt <= 0 || (stairProbe -= dt) > 0) return;
            stairProbe = .2f;
            if (region != stairRegion)
            {
                stairRegion = region;
                foreach (var m in mouths) m.Armed = false;
            }
            if (!IsReady || riding || returningTrolley || hoistBlock || liftControl || !player.movementControl ||
                !player.movementControl.enabled || player.interactAction && player.interactAction.Running) return;
            Vector3 feet = player.transform.position;
            int flood = (FloodPhase == "peak" ? 2 : 0) | (Wet ? 4 : 0);
            for (int i = 0; i < mouths.Count; i++)
            {
                var m = mouths[i];
                if (m.Region ? region != m.From : region != "main" || surface == "gallery") continue;
                if ((m.Blocked & flood) != 0 || !string.IsNullOrEmpty(m.Variant) && m.Variant != InspectionUnit) continue;
                if (!m.Contains(feet)) { m.Armed = true; continue; }
                if (!m.Armed || Time.time < stairRest || Vector3.Dot(player.MoveInput, m.Push) < m.Push.sqrMagnitude * .3f) continue;
                Climb(m);
                return;
            }
            if (region == "main") TrackSurface(feet);
        }

        private void Climb(StairMouth m)
        {
            stairRest = Time.time + 1f;
            foreach (var other in mouths) other.Armed = false;
            if (m.Region)
            {
                SwitchRegion(m.Kind, m.To, m.Landing);
                return;
            }
            Vector3 landingPoint;
            if (!TryLanding(m.To, m.Landing, out landingPoint)) { Status(WayBlocked, false); return; }
            player.SetPosition(landingPoint);
            surface = m.To;
            map?.Tick(landingPoint);
        }

        // 官方交互只在脚底上方 0.5 m 处查半径 0.3 m 的球，球心朝准星再挪 0.2 m；箱子的判定盒半宽约 0.47 m。
        // 箱位埋在摊桌下、石堆里时人贴不过去：从最近的导航点朝箱位走，人身胶囊碰到东西的地方才是实际站位
        // （导航点本身被挡就往回退到空处）。站位离箱位水平超过 0.4 m 的，把判定盒挪到离站位 0.35 m 处，
        // 准星朝哪都够得着。隔墙、跨层、离得太远的不挪。
        internal Vector3 Reachable(Vector3 at)
        {
            if (footing == null || !player) return at;
            footing.graphMask = GraphMask.everything;
            var hit = AstarPath.active.GetNearest(at, footing);
            if (hit.node == null || Mathf.Abs(hit.position.y - at.y) > .6f) return at;
            Vector3 stand = hit.position, flat = at - stand;
            flat.y = 0;
            float d = flat.magnitude;
            if (d > 3f || d < .05f) return at;
            flat /= d;
            var body = player.GetComponent<ECM2.CharacterMovement>();
            int mask = body ? body.collisionLayers.value : Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
            if (Blocked(stand, mask))
            {
                int back = 0;
                while (++back <= 30 && Blocked(stand - flat * (.05f * back), mask)) { }
                if (back > 30) return at;
                stand -= flat * (.05f * back);
            }
            else
                for (float s = .05f; s <= d && !Blocked(stand + flat * .05f, mask); s += .05f) stand += flat * .05f;
            if ((at - stand).x * (at - stand).x + (at - stand).z * (at - stand).z <= .16f) return at;
            Vector3 to = stand + flat * .35f;
            to.y = Mathf.Max(at.y, stand.y);
            // 箱子自己埋着的那张摊桌、那堆石头不算隔断；中间另有墙或别的东西挡着才不挪。
            int wall = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
            int own = Physics.OverlapBoxNonAlloc(at + Vector3.up * .3f, new Vector3(.45f, .25f, .45f), buried,
                Quaternion.identity, wall, QueryTriggerInteraction.Ignore);
            Vector3 from = at + Vector3.up * .3f, path = to - at;
            int hits = Physics.RaycastNonAlloc(from, path, between, path.magnitude, wall, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits; i++)
                if (Array.IndexOf(buried, between[i].collider, 0, own) < 0) return at;
            return to;
        }

        private static bool Blocked(Vector3 feet, int mask)
        {
            return Physics.CheckCapsule(feet + Vector3.up * .56f, feet + Vector3.up * .72f, .28f, mask, QueryTriggerInteraction.Ignore);
        }
    }
}
