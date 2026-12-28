using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal sealed partial class MoonwatchSession
    {
        private Transform moon;
        private Light moonLight;
        private float rollingTime;
        private bool rolling, wallOpen, shelfReady;
        private readonly HashSet<Health> moonVictims = new HashSet<Health>();
        private readonly List<CharacterMainControl> nearbyActors = new List<CharacterMainControl>();
        private int crushed;

        internal bool HasMoon { get { return moon != null; } }
        internal bool MoonLanded { get; private set; }
        internal static string CutLabel { get { return L10n.T("剪断假月亮的吊缆", "Cut the Prop Moon's Rigging Cable"); } }

        private void BindStage()
        {
            BindLights();
            if (states == null) return;
            if (!states.HasMotion("moon") || states.Current("moon_drop") != "hanging") return;
            moon = states.Mover("moon");
            if (Event == MoonwatchEvent.Moon)
            {
                var glow = new GameObject("MoonwatchMoonlight").transform;
                glow.SetParent(root.transform, false);
                glow.position = moon.position;
                moonLight = glow.gameObject.AddComponent<Light>();
                moonLight.color = new Color(1, .92f, .7f);
                moonLight.range = 13;
                moonLight.intensity = 2;
            }
            MoonwatchDevices.Bind(root, "POI/moon", 4, () => CutLabel,
                () => IsReady && region == "main" && !rolling && !MoonLanded, CutMoon);
        }

        // layout.js 单列的事件箱在旧导出里没有静态箱壳，用本图同一套可搜的官方箱。
        private void MoonCabinet(string id, Vector3 feet)
        {
            if (cabinets.Exists(b => b.Id == id)) return;
            Vector3 point;
            if (!TryLanding("main", feet, out point)) return;
            cabinets.Add(new Cabinet { Id = id, Position = point, Kind = Kind.Supply, Seed = rng.Next() });
        }

        private void OpenDebris(string id, Kind kind)
        {
            Transform marker = root.transform.Find("Markers/Interact/" + id);
            if (!marker || cabinets.Exists(b => b.Id == id)) return;
            marker.gameObject.SetActive(true);
            cabinets.Add(new Cabinet { Id = id, Position = marker.position, Marker = marker,
                Seed = rng.Next(), Kind = kind });
        }

        private void CutMoon()
        {
            if (!moon || rolling || MoonLanded) return;
            if (winch.Running || FloodPhase == "warning")
            {
                Status(L10n.T("坝上轰隆声正紧，先看清哪头出了动静再剪。",
                    "Something huge is roaring across the dam — let the dust settle before cutting."), false);
                return;
            }
            states.StartMotion("moon_drop", "moon");
            if (moonLight) moonLight.transform.SetParent(moon, true);
            rolling = true;
            sounds.Play("moon_drop", moon);
            Noise(moon, 55);
            show?.Cue("moonfall", 1, moon.position);
            float below;
            if (!world.TryGroundAt(moon.position, out below)) below = moon.position.y - 4.75f;
            show?.Cue("moonfall", 2, new Vector3(moon.position.x, below, moon.position.z));
        }

        private void MoveMoonAfterDeath(float time)
        {
            if (!rolling || !moon) return;
            if (time < 2)
            {
                SwayMoon("cut_drop", Mathf.Min(1.499f, time));
                return;
            }
            states.Move("moon", Mathf.Clamp01((time - 2) / 8));
            if (time < 10) SwayMoon("roll_wobble", time);
        }

        private void TickStage(float dt)
        {
            if (dt <= 0) return;
            TickLights(dt);
            if (states == null) return;
            if (!rolling)
            {
                if (moon && !MoonLanded && (moon.position - player.transform.position).sqrMagnitude < 6400)
                {
                    states.StartMotion("moon_drop", "moon");
                    SwayMoon("idle_sway", elapsed);
                }
                else if (moon && !MoonLanded && moon.gameObject.activeSelf)
                    states.EndMotion("moon_drop", "moon");
                return;
            }
            float before = rollingTime;
            rollingTime += dt;
            if (rollingTime < 2)
            {
                SwayMoon("cut_drop", Mathf.Min(1.499f, rollingTime));
                return;
            }
            if (before < 2)
            {
                sounds.Play("moon_roll_loop", moon, true);
                show?.Loop("moonfall", 3, moon);
            }
            float t = Mathf.Clamp01((rollingTime - 2) / 8);
            // 帧间跨过弯道或多个身位时也要扫完整段轨道，不能只查最后一个点。
            int steps = Mathf.Max(1, Mathf.CeilToInt((t - Mathf.Max(0, (before - 2) / 8)) * 105));
            float start = Mathf.Max(0, (before - 2) / 8);
            for (int i = 1; i <= steps; i++)
            {
                Vector3 from = moon.position;
                states.Move("moon", Mathf.Lerp(start, t, (float)i / steps));
                Vector3 at = moon.position;
                SweepImpact(from, at, 2, moonVictims);
                if (!wallOpen && at.x <= 198)
                {
                    states.Switch("moon_drop", "landed", FloodPhase == "peak", Wet, closedDoors);
                    wallOpen = true;
                    sounds.Play("moon_wall", moon);
                    // 墙沿南北立着，月亮朝西撞穿：碎墙和灰从墙脚起，朝它滚的方向喷。
                    show?.Cue("moonfall", 4, new Vector3(198, at.y - 2, at.z), Quaternion.LookRotation(Vector3.left));
                    Noise(moon, 60);
                }
                if (!shelfReady && at.x < 182)
                {
                    shelfReady = true;
                    OpenDebris("moon_shelf", Kind.Pile);
                }
            }
            if (t < 1)
            {
                SwayMoon("roll_wobble", rollingTime);
                return;
            }
            rolling = false;
            MoonLanded = true;
            sounds.Stop("moon_roll_loop");
            show?.Stop("moonfall", 3, moon);
            // 水花起在浅滩的水面上，跟着月亮冲过去的方向扑
            show?.Cue("moonfall", 5, new Vector3(moon.position.x, FloodPhase == "peak" ? .53f : -1.2f, moon.position.z), Quaternion.LookRotation(Vector3.left));
            moonCaptured = false;
            splashTime = 0;
            sounds.Play("moon_splash", moon);
            Noise(moon, 50);
            if (moonLight) moonLight.enabled = false;
            OpenDebris("moon_shards", Kind.Shards);
            map?.Invalidate();
            if (posts.Exists(p => p.Alive && (p.Id == "wangshu" || p.Role == MoonwatchCombatTuning.Role.Observatory)))
                Status(L10n.T("【测月站广播】目标回波归零！重复——东偏南方位目标消失！谁动了校准仪？！",
                    "[Lunar Survey Station PA] Target return dropped to zero! Repeat — ESE target gone! Who touched the calibrator?!"), false);
        }

        // 导流洞主洞的中线，从堵头顺坡往下到出口闸室。
        private static readonly Vector3[] Bore =
        {
            new Vector3(546, -5, -162), new Vector3(558, -5.22f, -163), new Vector3(569.9f, -5.44f, -164.1f), new Vector3(577.6f, -5.58f, -165.4f),
            new Vector3(585, -5.72f, -168.1f), new Vector3(591.8f, -5.87f, -172), new Vector3(597.8f, -6.01f, -177.1f), new Vector3(602.9f, -6.15f, -183.1f),
            new Vector3(609.2f, -6.35f, -192.1f), new Vector3(615.5f, -6.55f, -201.1f), new Vector3(620.6f, -6.7f, -207.1f), new Vector3(626.6f, -6.84f, -212.2f),
            new Vector3(633.4f, -6.98f, -216.1f), new Vector3(640.5f, -7.12f, -219), new Vector3(652, -7.35f, -223.2f), new Vector3(665, -7.6f, -228)
        };

        /// <summary>洪峰灌进洞里：一道浪头从上游十来米外扑过来。已经积了水的那一段，浪走在水面上。</summary>
        private void TunnelCrest()
        {
            Vector3 me = player.transform.position;
            int near = 0;
            for (int i = 1; i < Bore.Length; i++)
                if ((Bore[i] - me).sqrMagnitude < (Bore[near] - me).sqrMagnitude) near = i;
            int from = Mathf.Clamp(near - 1, 0, Bore.Length - 2);
            Vector3 at = Bore[from], way = Bore[from + 1] - at;
            at.y = Mathf.Max(at.y, -5.3f);
            way.y = 0;
            show?.Cue("tunnel_flood", 1, at, Quaternion.LookRotation(way));
            SkyIslandImpactFx.Shake(me, SkyIslandImpactFx.BossShake);
        }

        private void SweepImpact(Vector3 from, Vector3 to, float radius, HashSet<Health> hits)
        {
            Vector3 delta = to - from;
            float length = delta.sqrMagnitude;
            nearbyActors.Clear();
            MoonwatchRuntimeModule.Gear?.Nearby((from + to) * .5f, radius + 2 + delta.magnitude, nearbyActors);
            nearbyActors.Add(player);
            foreach (var actor in nearbyActors)
            {
                if (!actor || !actor.Health || actor.Health.IsDead || actor.Health.Invincible || hits.Contains(actor.Health)) continue;
                Vector3 pt = actor.transform.position + Vector3.up;
                Vector3 nearest = from + delta * (length > 0 ? Mathf.Clamp01(Vector3.Dot(pt - from, delta) / length) : 0);
                if ((nearest - pt).sqrMagnitude > radius * radius) continue;
                Health health = actor.Health;
                hits.Add(health);
                bool self = actor == player;
                bool droppedMoon = hits == moonVictims;
                health.Hurt(new DamageInfo(!self && droppedMoon ? player : null)
                {
                    damageType = DamageTypes.realDamage, damagePoint = pt,
                    damageValue = health.MaxHealth * (self ? .65f : 1.1f), ignoreArmor = true, ignoreDifficulty = true
                });
                if (droppedMoon && !self && health && health.IsDead && Team.IsEnemy(actor.Team, player.Team) &&
                    ++crushed == 3) MoonwatchHonors.Award("moonfall");
            }
        }
    }
}
