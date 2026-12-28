using System;
using System.Collections.Generic;
using UnityEngine;
using Role = BossRush.MoonwatchCombatTuning.Role;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private sealed class Fixture
        {
            internal string Id;
            internal Transform Head, ReelFront, ReelBack;
            internal Quaternion FrontRest, BackRest;
            internal Light Beam;
            internal int Hits, Frame;
            internal float Phase, SwitchTime, Start, End, Reach, Base;
            internal float HalfPeriod = 5, Radius = 2.5f;
            internal readonly MoonwatchSpot Tracking = new MoonwatchSpot();
            internal GameObject Dust;
            internal Transform Shaft, Motes;
            internal bool Projector { get { return Id == "projector"; } }
        }

        private sealed class WorkOrder
        {
            internal string Id;
            internal Vector3 Point;
            internal float Started = -1;
            internal bool Called;
        }

        private readonly List<Fixture> fixtures = new List<Fixture>();
        private readonly List<WorkOrder> orders = new List<WorkOrder>();
        private readonly HashSet<string> restored = new HashSet<string>();
        private float nightCheck;
        private bool afterDark;

        private RenderTexture filmCookie;
        private MoonwatchProjection projection;
        private MoonwatchGlow screenGlow;
        private Texture still;
        private bool failedProjection;

        private void CastFilm(Fixture lamp)
        {
            if (failedProjection || !still) return;
            try
            {
                if (projection == null)
                {
                    var lens = lamp.Beam.transform;
                    Vector3 center = lens.position + Vector3.back * 6;
                    if (!world.TryGroundAt(center, out float y)) return;
                    center.y = y + .035f;
                    projection = new MoonwatchProjection(root.transform, lens, center);
                    // 南墙在 z=22，灯光不受墙体遮挡。只将座席映光移至厅内 (167.2, 27.9)，
                    // 半径 5.2 米，最南侧止于 z=22.7。银幕、投影落点及人物投影不动。
                    Vector3 seats = center + new Vector3(1.2f, 1.1f, 1.35f);
                    screenGlow = new MoonwatchGlow(world, root.transform, "MoonwatchFilmGlow", seats, 5.2f);
                }
                // 画面映亮前几排座位：换片那一下暗下去再起来，平时轻轻地抖。
                float level = 1.1f - .5f * Mathf.Exp(-(elapsed % 4f) * 6f) + .07f * Mathf.Sin(elapsed * 5.1f) * Mathf.Sin(elapsed * 2.3f);
                // 官方灯不认墙：人不在厅里就不点，免得映光漏到南墙外头和屋顶上。
                if (inCinema) screenGlow.Set(new Color(1.5f, 1.16f, .8f, 0f) * level);
                else screenGlow.Hide();
                if (!projection.Begin(elapsed, still)) return;
                bool shadow = projection.Cast(player);
                foreach (var post in posts)
                    if (!post.Sleeping && post.Region == "main" && post.Alive)
                        shadow |= projection.Cast(post.Actor);
                projection.End(still, shadow);
            }
            catch (Exception e)
            {
                failedProjection = true;
                HideFilm();
                TickFault("projection", e);
            }
        }

        // Unity 的聚光灯只接受正方形纹理。保留原画比例，上下黑边不投光。
        private void ProjectFrame(Light lamp, Texture source)
        {
            const int size = 512;
            if (!filmCookie)
            {
                filmCookie = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32);
                filmCookie.wrapMode = TextureWrapMode.Clamp;
                filmCookie.Create();
            }
            int height = Mathf.Clamp(Mathf.RoundToInt(size * (float)source.height / source.width), 1, size);
            var target = RenderTexture.GetTemporary(size, height, 0, RenderTextureFormat.ARGB32);
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target);
                RenderTexture.active = filmCookie;
                GL.Clear(false, true, Color.black);
                Graphics.CopyTexture(target, 0, 0, 0, 0, size, height, filmCookie, 0, 0, 0, (size - height) / 2);
                lamp.cookie = filmCookie;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        private void HideFilm()
        {
            projection?.Hide();
            screenGlow?.Hide();
        }

        private void ReleaseProjection()
        {
            projection?.Dispose();
            projection = null;
            screenGlow?.Dispose();
            screenGlow = null;
            still = null;
            if (!filmCookie) return;
            foreach (var f in fixtures) if (f.Projector && f.Beam) f.Beam.cookie = null;
            filmCookie.Release();
            Destroy(filmCookie);
            filmCookie = null;
        }

        private void BindLights()
        {
            BindFixture("projector");
            if (states == null) return;
            foreach (var id in navigation.States.MotionOrder)
                if (id.StartsWith("searchlight", StringComparison.Ordinal)) BindFixture(id);
        }

        private void BindFixture(string id)
        {
            if (id != "projector" && (states == null || !states.HasMotion(id))) return;
            // 5.1 只有实景镜头位置，没有独立碰撞。沿用正式放映厅标记测灯光，不补造实体。
            Transform head = states?.Mover(id) ?? root.transform.Find("Markers/Interact/projector");
            if (!head) return;
            var contact = head.GetComponentsInChildren<Collider>(true);
            var fixture = new Fixture { Head = head, Id = id, Phase = fixtures.Count * 1.7f };
            if (fixture.Projector)
            {
                fixture.ReelFront = head.Find("reel_front");
                fixture.ReelBack = head.Find("reel_back");
                if (fixture.ReelFront && fixture.ReelBack)
                {
                    fixture.FrontRest = fixture.ReelFront.localRotation;
                    fixture.BackRest = fixture.ReelBack.localRotation;
                }
            }
            var lamp = new GameObject("MoonwatchBeam");
            lamp.transform.SetParent(head, false);
            var beam = fixture.Beam = lamp.AddComponent<Light>();
            beam.type = LightType.Spot;
            beam.shadows = LightShadows.Soft;
            beam.color = new Color(1, .91f, .77f);
            beam.range = fixture.Projector ? 13 : 45;
            beam.intensity = fixture.Projector ? 15 : 25;
            beam.spotAngle = 18;
            beam.enabled = false;
            if (id == "searchlight_west" || id == "searchlight_east" || id == "searchlight_roof")
            {
                var row = navigation.Mechanisms.GetArray("searchlights").Find(s => s.GetString("id", "") == id);
                if (row == null) throw new FormatException(id);
                fixture.Start = row.GetFloat("start", 0);
                fixture.End = row.GetFloat("end", 0);
                fixture.Reach = row.GetFloat("range", 0);
                fixture.Base = row.GetFloat("base", 10);
                fixture.HalfPeriod = row.GetFloat("periodSeconds", 10) / 2;
                fixture.Radius = row.GetFloat("spotDiameter", 5) / 2;
                if (fixture.HalfPeriod <= 0 || fixture.Reach <= 0 || fixture.Radius <= 0 || fixture.Start == fixture.End)
                    throw new FormatException("探照范围 " + id);
                beam.range = fixture.Reach + 2;
            }
            foreach (var shape in contact)
                MoonwatchSceneryHit.Attach(shape, damage => HitFixture(fixture, damage));
            fixtures.Add(fixture);
        }

        private void HitFixture(Fixture f, DamageInfo damage)
        {
            if (!IsReady || f.Hits >= 3 || damage.damageValue <= 0) return;
            f.Hits += damage.isExplosion ? 3 : 1;
            if (f.Hits < 3) return;
            PowerFixture(f, false);
            if (!f.Projector) show?.Cue("searchlight", 3, f.Head.position, 11);
            sounds.Play(f.Projector ? "film_break" : "lamp_break", f.Head);
            AskCrew(f.Id, f.Head.position);
        }

        private void PowerFixture(Fixture f, bool on)
        {
            if (f.Beam.enabled == on) return;
            f.Beam.enabled = on;
            f.SwitchTime = elapsed;
            f.Tracking.Advance(0, false, false);
            Transform lens = f.Beam.transform;
            if (f.Projector)
            {
                if (on)
                {
                    lens.position = f.Head.position + Vector3.up * (states == null ? 1.5f : .55f) + Vector3.back * .45f;
                    // 5.2 的银幕位于放映机后方。按 D8 以过道地面接光，穿过锥束的角色参与实时阴影。
                    lens.rotation = Quaternion.LookRotation(Vector3.back + Vector3.down * .245f);
                    f.Beam.spotAngle = 30;
                    f.Beam.innerSpotAngle = 26;
                    f.Beam.shadowBias = .02f;
                    f.Beam.shadowNormalBias = .1f;
                    f.Beam.intensity = 15f;
                    f.Frame = 0;
                    if (Event == MoonwatchEvent.Moon) f.Beam.cookie = null;
                    show?.Loop("projector", 1, lens);
                    if (Event == MoonwatchEvent.Moon)
                    {
                        sounds.Play("projector_loop", lens, true);
                        sounds.Play("drill", lens, true);
                        show?.Loop("projector", 2, lens);
                    }
                }
                else
                {
                    HideFilm();
                    still = null;
                    show?.Stop("projector", 1, lens);
                    show?.Stop("projector", 2, lens);
                    sounds.Stop("projector_loop");
                    sounds.Stop("drill");
                }
            }
            else if (on)
            {
                sounds.Play("lamp_click", f.Head);
                show?.Cue("power_on", 3, f.Head.position, .6f);
                f.Dust = show?.Loop("searchlight", 1, f.Head);
                f.Shaft = f.Dust ? f.Dust.transform.Find("Stage1_BeamAndSpot_Loop/BeamCone_StretchRoot") : null;
                f.Motes = f.Dust ? f.Dust.transform.Find("Stage1_BeamAndSpot_Loop/BeamDustMotes_Anchor") : null;
            }
            else show?.Stop("searchlight", 1, f.Head);
        }

        private void RefreshFilm(Fixture f)
        {
            if (Event != MoonwatchEvent.Moon && region == "main" &&
                (player.transform.position - f.Head.position).sqrMagnitude < 900)
            {
                int frame = 1 + (int)(elapsed / 4f) % 4;
                if (f.Frame != frame)
                {
                    f.Frame = frame;
                    var strip = ModSprites.Get(System.IO.Path.Combine("Assets", "ui", "Moonwatch",
                        "moonwatch_film_frame_" + frame + ".png"));
                    still = strip ? strip.texture : null;
                    if (still) ProjectFrame(f.Beam, still);
                    else HideFilm();
                }
                CastFilm(f);
            }
            else HideFilm();
        }

        private void TickLights(float dt)
        {
            if ((nightCheck -= dt) <= 0)
            {
                afterDark = SkyIslandNight.IsNight(SkyIslandLighting.ClockHours());
                nightCheck = 1;
            }
            foreach (var f in fixtures)
            {
                bool active = f.Hits < 3 && (f.Projector || Powered && afterDark);
                PowerFixture(f, active);
                float switched = elapsed - f.SwitchTime;
                if (!active)
                {
                    if (f.Hits >= 3 && switched <= 1.1f)
                    {
                        string which = f.Projector ? "projector" : "searchlight";
                        float stop = show.Travel(which, f.Projector ? "break" : "broken",
                            f.Projector ? "projector_upper_arm" : "searchlight_head", f.Projector ? switched : switched / .6f);
                        states?.Move(f.Id, stop);
                    }
                    continue;
                }
                if (f.Projector)
                {
                    RefreshFilm(f);
                    // turn 是整机倾倒，卷盘绕机身纵轴自转。旧包只在事件放映时做光强变化。
                    if (f.ReelFront && f.ReelBack)
                    {
                        f.Phase += dt;
                        float spin = Reel("projector", "run_loop", "projector_reel_lower", f.Phase);
                        var turn = Quaternion.AngleAxis(360 * spin, Vector3.forward);
                        f.ReelFront.localRotation = turn * f.FrontRest;
                        f.ReelBack.localRotation = turn * f.BackRest;
                    }
                    else if (Event == MoonwatchEvent.Moon)
                    {
                        float spin = Reel("projector", "run_loop", "projector_reel_lower", elapsed);
                        f.Beam.intensity = 15f + .5f * Mathf.Cos(spin * 2 * Mathf.PI);
                    }
                    continue;
                }
                Vector3 origin = f.Head.position;
                bool locked = f.Tracking.Locked > 0 && region == "main";
                if (!locked) f.Phase += dt;
                float t = Mathf.PingPong(f.Phase / f.HalfPeriod, 1);
                float startup = switched < 1 ? show.Travel("searchlight", "power_on", "searchlight_head", switched) : 1;
                states.Move(f.Id, t * startup);
                Vector3 foot = player.transform.position;
                Vector3 center = f.Id == "searchlight" && crane ? crane.position : origin - Vector3.up * 2;
                Vector3 spot = locked ? foot : center + Vector3.right * Mathf.Lerp(-14, 14, t);
                if (!locked && f.Reach > 0)
                {
                    float angle = Mathf.Lerp(f.Start, f.End, t * startup) * Mathf.Deg2Rad;
                    var direction = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    var pivot = new Vector3(origin.x, f.Base, origin.z);
                    float distanceAlong = Mathf.Clamp(Vector3.Dot(foot - pivot, direction), 0, f.Reach);
                    spot = pivot + direction * distanceAlong;
                    if (region != "main" || Mathf.Abs(foot.y - f.Base) > 2 ||
                        (spot - foot).sqrMagnitude > f.Radius * f.Radius)
                        spot = pivot + direction * f.Reach;
                }
                Vector3 target = spot - origin;
                float distance = target.magnitude;
                if (distance < .1f) continue;
                f.Beam.transform.rotation = Quaternion.LookRotation(target);
                f.Beam.spotAngle = 2 * Mathf.Atan2(f.Radius, distance) * Mathf.Rad2Deg;
                if (f.Dust)
                {
                    f.Dust.transform.position = spot;
                    // 光柱是一米长、一米半径的锥，从灯头拉到地上的光圈；浮尘留在光圈跟前那一截。
                    if (f.Shaft)
                    {
                        f.Shaft.SetPositionAndRotation(origin, f.Beam.transform.rotation);
                        f.Shaft.localScale = new Vector3(f.Radius, f.Radius, distance);
                    }
                    if (f.Motes) f.Motes.SetPositionAndRotation(spot - target / distance * Mathf.Min(7, distance * .5f), f.Beam.transform.rotation);
                }
                if (!f.Tracking.Advance(dt, true, region == "main" && (spot - foot).sqrMagnitude <= f.Radius * f.Radius)) continue;
                show?.Cue("searchlight", 2, foot);
                Recall(foot, 2, false, 0, 0, true);
            }
        }

        private void AskCrew(string id, Vector3 at)
        {
            if (restored.Contains(id) || orders.Exists(r => r.Id == id)) return;
            Vector3 point;
            if (!TryLanding("main", at, out point)) return;
            var workers = posts.FindAll(p => p.Role == Role.Repair && p.Region == "main" &&
                !p.Dead && !p.Busy && !p.Recalled && !p.Siege && p.March == null &&
                (!p.Issued || p.Alive && !p.AI.searchedEnemy));
            if (workers.Count == 0) return;
            workers.Sort((a, b) => ((a.Alive ? a.Actor.transform.position : a.Home) - at).sqrMagnitude.CompareTo(
                ((b.Alive ? b.Actor.transform.position : b.Home) - at).sqrMagnitude));
            var order = new WorkOrder { Id = id, Point = point };
            orders.Add(order);
            for (int i = 0; i < Math.Min(workers.Count, 2); i++)
            {
                var p = workers[i];
                if (p.Sleeping) SetSleep(p, false);
                Wake(p);
                p.Recalled = true;
                p.Repairing = order;
                p.March = new Route { Id = "repair", Points = new[] { point }, Wait = new float[1] };
            }
        }

        private void CancelRepair(string id)
        {
            var job = orders.Find(r => r.Id == id);
            if (job == null) return;
            foreach (var p in posts)
            {
                if (p.Repairing != job) continue;
                p.Repairing = null;
                p.SearchEnds = 0;
                p.March = null;
            }
            orders.Remove(job);
        }

        private void TickCrew()
        {
            for (int i = orders.Count - 1; i >= 0; i--)
            {
                WorkOrder job = orders[i];
                Post working = null;
                bool pending = false;
                foreach (var p in posts)
                {
                    if (p.Repairing != job || p.Dead) continue;
                    pending = true;
                    if (!p.Alive || p.Sleeping || p.AI.searchedEnemy) continue;
                    if (!job.Called)
                    {
                        Shout(p, job.Id == "gantry" ? L10n.T("箱子吊半截就撂这儿？放回去！", "Who left the crate hanging? Lower it back down!") :
                            job.Id == "projector" ? L10n.T("放映机又卡了，谁弄的？", "Projector's jammed again. Who did this?") :
                            L10n.T("灯又坏了，扛梯子来。", "Lamp's out again. Bring the ladder."));
                        job.Called = true;
                    }
                    if (p.March != null) continue;
                    if ((p.Actor.transform.position - job.Point).sqrMagnitude > 4)
                    {
                        p.March = new Route { Id = "repair", Points = new[] { job.Point }, Wait = new float[1] };
                        continue;
                    }
                    p.AI.StopMove();
                    working = p;
                }
                if (!pending) { CancelRepair(job.Id); continue; }
                if (working == null) { job.Started = -1; continue; }
                if (job.Started < 0) job.Started = elapsed;
                if (elapsed - job.Started < 10) continue;
                if (job.Id == "gantry")
                {
                    LowerGantry();
                }
                else foreach (var f in fixtures) if (f.Id == job.Id) f.Hits = 0;
                Shout(working, L10n.T("修好了，回岗。", "Fixed. Back to post."));
                restored.Add(job.Id);
                CancelRepair(job.Id);
            }
        }
    }
}
