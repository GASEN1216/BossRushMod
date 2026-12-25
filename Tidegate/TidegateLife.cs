using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 潮闸镇的海鸥和螃蟹。海鸥在码头、栈桥、滩涂、大闸和灯塔岬一带盘旋，落下来踱两步、啄两口，人走近或附近打枪就飞；
    /// 螃蟹只在退出来的泥滩上横着跑，人一靠近就钻进泥里。都没有碰撞、不进 AI，也不发声源。
    /// 只养玩家附近这一小群：走远了收起来，在新地方从画面外重新飞进来。
    /// </summary>
    internal sealed class TidegateLife : IDisposable
    {
        private const int GullCount = 7, CrabCount = 9;
        private const float GullNear = 38f, GullFar = 46f, GullSpook = 5f, ShotSpook = 34f, StandHeight = 0.147f;
        private const float CrabNear = 5f, CrabFar = 15f, CrabSpook = 2.6f;

        /// <summary>有海鸥的地方：x、z、活动半径。</summary>
        private static readonly Vector3[] Haunts =
        {
            new Vector3(-66f, -25f, 13f), new Vector3(-50f, -40f, 9f), new Vector3(-54f, -60f, 8f), new Vector3(-16f, -34f, 13f), new Vector3(4f, -52f, 11f),
            new Vector3(24f, -40f, 12f), new Vector3(36f, -59f, 8f), new Vector3(48f, -20f, 9f), new Vector3(62f, -20f, 8f), new Vector3(60f, 10f, 14f),
            new Vector3(80f, -44f, 10f), new Vector3(75f, -61f, 9f), new Vector3(64f, 44f, 13f), new Vector3(-17f, 22f, 8f),
        };

        private enum GullMode { Away, Fly, Land, Ground, Rise }

        private sealed class Gull
        {
            internal GameObject Host;
            internal Transform Body, RightWing, LeftWing, RightTip, LeftTip;
            internal GullMode Mode;
            internal Vector2 Center;
            internal float Radius, Altitude, Angle, Turn, Timer, Progress, Length, Phase, Clock;
            internal Vector3 From, To, At;
            internal float Yaw, Bank, Pitch, Fold = 0f, Beat = 0.2f;
            internal float Bed; // 落脚那一点的泥面
            internal bool Floating;
        }

        private sealed class Crab
        {
            internal Transform Body;
            internal Vector3 From, To, At;
            internal float Yaw, Timer, Progress, Length, Shown, Clock;
            internal bool Hidden = true, Running, Fleeing;
        }

        private readonly TidegateWorld world;
        private readonly TidegateTide tide;
        private readonly GameObject root;
        private readonly List<Gull> gulls = new List<Gull>();
        private readonly List<Crab> crabs = new List<Crab>();
        private readonly int solid;
        private Vector3 alarmAt;
        private float alarmRadius;
        private bool alarmed, disposed, listening;

        internal TidegateLife(TidegateWorld world, TidegateTide tide)
        {
            this.world = world;
            this.tide = tide;
            solid = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
            Transform moving = world.Root.transform.Find("Visual/VIS_Moving");
            Transform gull = moving != null ? moving.Find("Gull") : null, crab = moving != null ? moving.Find("Crab") : null;
            root = new GameObject("TidegateLife");
            root.transform.SetParent(world.Root.transform, false);
            for (int i = 0; gull != null && i < GullCount; i++) gulls.Add(NewGull(gull, i));
            for (int i = 0; crab != null && i < CrabCount; i++)
            {
                Transform body = UnityEngine.Object.Instantiate(crab, root.transform);
                body.gameObject.SetActive(false);
                crabs.Add(new Crab { Body = body, Timer = UnityEngine.Random.Range(0f, 2f), Clock = UnityEngine.Random.Range(0f, 9f) });
            }
            AIMainBrain.OnSoundSpawned += OnSound;
            listening = true;
        }

        private Gull NewGull(Transform template, int index)
        {
            Transform body = UnityEngine.Object.Instantiate(template, root.transform);
            body.gameObject.SetActive(false);
            Transform right = body.Find("WingR"), left = body.Find("WingL");
            return new Gull
            {
                Host = body.gameObject, Body = body, RightWing = right, LeftWing = left, RightTip = right != null ? right.Find("Wrist") : null, LeftTip = left != null ? left.Find("Wrist") : null,
                Timer = 0.2f * index, Phase = UnityEngine.Random.Range(0f, 6.28f), Clock = UnityEngine.Random.Range(0f, 20f),
            };
        }

        /// <summary>官方声音事件：枪响、爆炸和手雷落地才算惊动；脚步和鸭叫不算。</summary>
        private void OnSound(AISound sound)
        {
            if (sound.soundType != SoundTypes.combatSound && sound.soundType != SoundTypes.grenadeDropSound) return;
            alarmed = true;
            alarmAt = sound.pos;
            alarmRadius = ShotSpook;
        }

        internal void Tick(Vector3 player, float dt)
        {
            if (disposed) return;
            foreach (Gull gull in gulls) TickGull(gull, player, dt);
            alarmed = false;
            foreach (Crab crab in crabs) TickCrab(crab, player, dt);
        }

        // ---------------- 海鸥 ----------------
        private void TickGull(Gull g, Vector3 player, float dt)
        {
            g.Clock += dt;
            g.Timer -= dt;
            if (g.Mode == GullMode.Away) { if (g.Timer < 0f) { g.Timer = UnityEngine.Random.Range(0.8f, 2.2f); Arrive(g, player); } return; }
            Vector2 toCenter = g.Center - new Vector2(player.x, player.z);
            if (toCenter.sqrMagnitude > GullFar * GullFar) { g.Mode = GullMode.Away; g.Timer = UnityEngine.Random.Range(0.5f, 3f); g.Host.SetActive(false); return; }
            float beat = 0.12f, fold = 0f, yaw = g.Yaw, bank = 0f, pitch = 0f;
            switch (g.Mode)
            {
                case GullMode.Fly:
                    g.Angle += g.Turn * dt;
                    g.At = Circle(g);
                    yaw = Mathf.Atan2(-Mathf.Sin(g.Angle) * g.Turn, Mathf.Cos(g.Angle) * g.Turn) * Mathf.Rad2Deg;
                    bank = -21f * Mathf.Sign(g.Turn);
                    beat = Mathf.Sin(g.Clock * 0.5f + g.Phase) > 0.5f ? 0.95f : 0.12f;
                    if (g.Timer < 0f) { if (PickPerch(g, player)) Begin(g, GullMode.Land, g.To, 4.6f); else g.Timer = 5f; }
                    break;
                case GullMode.Land:
                {
                    g.Progress = Mathf.Min(1f, g.Progress + dt / g.Length);
                    float k = g.Progress;
                    g.To.y = Mathf.Max(g.Bed + StandHeight, tide.WaterLevelAt(g.To) + 0.055f); // 降落这几秒水位还在走：落在泥滩上的，水漫过来也跟着抬
                    g.At = Vector3.Lerp(g.From, g.To, k * k * (3f - 2f * k)) + Vector3.up * (Mathf.Sin(k * Mathf.PI) * 1.2f * (1f - k));
                    yaw = Toward(g.From, g.To, g.Yaw);
                    pitch = -16f * Mathf.Sin(k * Mathf.PI * 0.5f);
                    beat = k > 0.7f ? 1f : 0.2f;
                    if (Scared(g.To, player)) { Leave(g, player); break; }
                    if (k >= 1f) { g.Mode = GullMode.Ground; g.Timer = UnityEngine.Random.Range(6f, 16f); }
                    break;
                }
                case GullMode.Ground:
                {
                    fold = 1f;
                    beat = 0f;
                    float peck = Mathf.Sin(g.Clock * 1.9f + g.Phase);
                    if (g.Floating)
                    {
                        // 水退到脚下的泥露出来就站住，不跟着水面往地里沉。
                        float water = tide.WaterLevelAt(g.At);
                        g.At.y = Mathf.Max(g.Bed + StandHeight, water + 0.055f + 0.02f * Mathf.Sin(g.Clock * 1.4f + g.Phase));
                        if (water < g.Bed + 0.04f) { g.Floating = false; g.To.y = g.Bed + StandHeight; }
                        yaw = g.Yaw + 14f * Mathf.Sin(g.Clock * 0.35f + g.Phase) * dt;
                    }
                    else
                    {
                        // 退潮涨潮：脚下的泥滩淹了就浮起来。
                        float water = tide.WaterLevelAt(g.At);
                        if (water > g.At.y - 0.1f) g.Floating = true;
                        pitch = peck > 0.86f ? 32f : 0f;
                        if (peck < -0.35f && peck > -0.75f)
                        {
                            Vector3 step = Quaternion.Euler(0f, g.Yaw, 0f) * Vector3.forward * (0.28f * dt);
                            g.At += step;
                            g.At.y = g.To.y + Mathf.Abs(Mathf.Sin(g.Clock * 9f)) * 0.012f;
                        }
                        if (UnityEngine.Random.value < dt * 0.4f) yaw = g.Yaw = g.Yaw + UnityEngine.Random.Range(-35f, 35f);
                    }
                    if (g.Timer < 0f || Scared(g.At, player)) Leave(g, player);
                    break;
                }
                default:
                {
                    g.Progress = Mathf.Min(1f, g.Progress + dt / g.Length);
                    float k = g.Progress, e = k * k * (3f - 2f * k);
                    g.To = Circle(g);
                    g.At = Vector3.Lerp(g.From, g.To, e);
                    g.At.y = Mathf.Lerp(g.From.y, g.To.y, Mathf.Pow(k, 0.85f));
                    yaw = Toward(g.From, g.To, g.Yaw);
                    pitch = -20f * (1f - k);
                    beat = 1f;
                    if (k >= 1f) { g.Mode = GullMode.Fly; g.Timer = UnityEngine.Random.Range(14f, 34f); }
                    break;
                }
            }
            g.Yaw = Mathf.LerpAngle(g.Yaw, yaw, 1f - Mathf.Exp(-4f * dt));
            g.Bank = Mathf.Lerp(g.Bank, bank, 1f - Mathf.Exp(-2.2f * dt));
            g.Pitch = Mathf.Lerp(g.Pitch, pitch, 1f - Mathf.Exp(-6f * dt));
            g.Fold = Mathf.Lerp(g.Fold, fold, 1f - Mathf.Exp(-(fold > g.Fold ? 7f : 9f) * dt));
            g.Beat = Mathf.Lerp(g.Beat, beat, 1f - Mathf.Exp(-3.5f * dt));
            g.Body.SetPositionAndRotation(g.At, Quaternion.Euler(g.Pitch, g.Yaw, g.Bank));
            float stroke = g.Clock * 10.5f + g.Phase, open = 1f - g.Fold;
            float shoulder = (Mathf.Sin(stroke) * 40f * g.Beat + 7f) * open, wrist = (Mathf.Sin(stroke - 0.95f) * 30f * g.Beat - 6f) * open;
            Wing(g.RightWing, g.RightTip, 1f, shoulder, wrist, g.Fold);
            Wing(g.LeftWing, g.LeftTip, -1f, shoulder, wrist, g.Fold);
        }

        /// <summary>翅膀两节：肩上下扇、腕慢半拍跟着；收翅时往后折、贴着身子。</summary>
        private static void Wing(Transform shoulder, Transform tip, float side, float lift, float bend, float fold)
        {
            if (shoulder == null) return;
            shoulder.localRotation = Quaternion.Euler(0f, 80f * fold * side, 0f) * Quaternion.Euler(0f, 0f, lift * side);
            shoulder.localScale = new Vector3(1f - 0.45f * fold, 1f, 1f - 0.25f * fold);
            if (tip != null) tip.localRotation = Quaternion.Euler(0f, 9f * fold * side, bend * side);
        }

        private Vector3 Circle(Gull g)
        {
            return new Vector3(g.Center.x + Mathf.Cos(g.Angle) * g.Radius, g.Altitude + 0.5f * Mathf.Sin(g.Angle * 1.3f + g.Phase), g.Center.y + Mathf.Sin(g.Angle) * g.Radius);
        }

        private static float Toward(Vector3 from, Vector3 to, float fallback)
        {
            float dx = to.x - from.x, dz = to.z - from.z;
            return dx * dx + dz * dz < 0.01f ? fallback : Mathf.Atan2(dx, dz) * Mathf.Rad2Deg;
        }

        private static void Begin(Gull g, GullMode mode, Vector3 to, float seconds)
        {
            g.Mode = mode;
            g.From = g.At;
            g.To = to;
            g.Progress = 0f;
            g.Length = seconds;
        }

        private bool Scared(Vector3 at, Vector3 player)
        {
            float dx = at.x - player.x, dz = at.z - player.z;
            if (dx * dx + dz * dz < GullSpook * GullSpook) return true;
            if (!alarmed) return false;
            dx = at.x - alarmAt.x; dz = at.z - alarmAt.z;
            return dx * dx + dz * dz < alarmRadius * alarmRadius;
        }

        /// <summary>朝背着人的那一头起飞，盘旋的圈也挪过去一点。</summary>
        private void Leave(Gull g, Vector3 player)
        {
            Vector2 away = new Vector2(g.At.x - player.x, g.At.z - player.z);
            if (away.sqrMagnitude < 0.01f) away = UnityEngine.Random.insideUnitCircle;
            g.Center += away.normalized * 5f;
            g.Angle = Mathf.Atan2(away.y, away.x);
            g.Floating = false;
            Begin(g, GullMode.Rise, Circle(g), 3.4f);
        }

        /// <summary>挑一个离玩家近的地方，从画面外飞进来。</summary>
        private void Arrive(Gull g, Vector3 player)
        {
            int start = UnityEngine.Random.Range(0, Haunts.Length);
            for (int i = 0; i < Haunts.Length; i++)
            {
                Vector3 haunt = Haunts[(start + i) % Haunts.Length];
                float dx = haunt.x - player.x, dz = haunt.y - player.z;
                if (dx * dx + dz * dz > GullNear * GullNear) continue;
                Vector2 off = UnityEngine.Random.insideUnitCircle * haunt.z * 0.6f;
                g.Center = new Vector2(haunt.x, haunt.y) + off;
                g.Radius = UnityEngine.Random.Range(5f, 10f);
                g.Altitude = UnityEngine.Random.Range(7.5f, 11f);
                g.Turn = (UnityEngine.Random.value < 0.5f ? -1f : 1f) * UnityEngine.Random.Range(0.34f, 0.52f);
                g.Angle = UnityEngine.Random.Range(0f, 6.28f);
                Vector2 outward = g.Center - new Vector2(player.x, player.z);
                if (outward.sqrMagnitude < 1f) outward = UnityEngine.Random.insideUnitCircle.normalized;
                Vector2 entry = new Vector2(player.x, player.z) + outward.normalized * 30f;
                g.At = new Vector3(entry.x, g.Altitude + 2f, entry.y);
                Begin(g, GullMode.Rise, Circle(g), 5.5f);
                g.Yaw = Toward(g.From, g.To, 0f);
                g.Fold = 0f;
                g.Host.SetActive(true);
                return;
            }
        }

        /// <summary>落脚处要露天、四周没有挡着的东西；水上也能落。</summary>
        private bool PickPerch(Gull g, Vector3 player)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 spot = g.Center + UnityEngine.Random.insideUnitCircle * (g.Radius + 3f);
                Vector3 at = new Vector3(spot.x, 3f, spot.y);
                float dx = at.x - player.x, dz = at.z - player.z, ground;
                if (TidegateWorld.OutsidePlayArea(at) || dx * dx + dz * dz < 81f || !world.TryGroundAt(at, out ground)) continue;
                float water = tide.WaterLevelAt(at);
                g.Floating = water > ground + 0.05f;
                at.y = g.Floating ? water + 0.055f : ground + StandHeight;
                if (Physics.CheckSphere(at + Vector3.up * 0.3f, 0.32f, solid, QueryTriggerInteraction.Ignore)
                    || Physics.Raycast(at + Vector3.up * 0.3f, Vector3.up, 9f, solid, QueryTriggerInteraction.Ignore)) continue;
                g.To = at;
                g.Bed = ground;
                return true;
            }
            return false;
        }

        // ---------------- 螃蟹 ----------------
        private void TickCrab(Crab c, Vector3 player, float dt)
        {
            c.Clock += dt;
            c.Timer -= dt;
            float dx = c.At.x - player.x, dz = c.At.z - player.z, away = dx * dx + dz * dz;
            if (c.Hidden)
            {
                if (c.Shown > 0f) { c.Shown = Mathf.Max(0f, c.Shown - dt * 3.2f); Place(c); if (c.Shown <= 0f) c.Body.gameObject.SetActive(false); }
                if (c.Timer < 0f) { c.Timer = UnityEngine.Random.Range(0.4f, 1.6f); Emerge(c, player); }
                return;
            }
            c.Shown = Mathf.Min(1f, c.Shown + dt * 2.6f);
            if (away > (CrabFar + 6f) * (CrabFar + 6f) || tide.WaterLevelAt(c.At) > c.At.y + 0.01f) { Bury(c, 1.5f); return; }
            if (!c.Fleeing && away < CrabSpook * CrabSpook)
            {
                c.Fleeing = true;
                Vector3 off = new Vector3(dx, 0f, dz).normalized;
                if (!Run(c, Quaternion.Euler(0f, UnityEngine.Random.Range(-35f, 35f), 0f) * off, UnityEngine.Random.Range(1.3f, 2f), 1.9f)) { Bury(c, 5f); return; }
            }
            if (c.Running)
            {
                c.Progress = Mathf.Min(1f, c.Progress + dt / c.Length);
                c.At = Vector3.Lerp(c.From, c.To, c.Progress);
                if (c.Progress >= 1f)
                {
                    c.Running = false;
                    if (c.Fleeing) { Bury(c, 6f); return; }
                    c.Timer = UnityEngine.Random.Range(0.4f, 2.2f);
                }
            }
            else if (c.Timer < 0f)
            {
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                if (!Run(c, Quaternion.Euler(0f, c.Yaw + UnityEngine.Random.Range(-30f, 30f), 0f) * Vector3.right * side, UnityEngine.Random.Range(0.4f, 1.3f), 0.75f)) c.Timer = 0.6f;
            }
            Place(c);
        }

        private bool Run(Crab c, Vector3 direction, float metres, float speed)
        {
            Vector3 to = c.At + direction * metres;
            float ground;
            if (!Mud(to) || !world.TryGroundAt(to, out ground) || Mathf.Abs(ground - c.At.y) > 0.3f) return false;
            c.From = c.At;
            c.To = new Vector3(to.x, ground, to.z);
            c.Progress = 0f;
            c.Length = metres / speed;
            c.Running = true;
            // 横着跑：身子和去路垂直。
            float heading = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float a = heading - 90f, b = heading + 90f;
            c.Yaw = Mathf.Abs(Mathf.DeltaAngle(c.Yaw, a)) < Mathf.Abs(Mathf.DeltaAngle(c.Yaw, b)) ? a : b;
            return true;
        }

        private void Bury(Crab c, float seconds)
        {
            c.Hidden = true;
            c.Running = c.Fleeing = false;
            c.Timer = seconds + UnityEngine.Random.Range(0f, 3f);
            Place(c);
        }

        private void Emerge(Crab c, Vector3 player)
        {
            if (c.Shown > 0f) return;
            Vector2 off = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(CrabNear, CrabFar);
            Vector3 at = new Vector3(player.x + off.x, 0f, player.z + off.y);
            float ground;
            if (!Mud(at) || !world.TryGroundAt(at, out ground) || ground > 0.3f) return;
            c.At = new Vector3(at.x, ground, at.z);
            c.Yaw = UnityEngine.Random.Range(0f, 360f);
            c.Hidden = c.Running = c.Fleeing = false;
            c.Timer = UnityEngine.Random.Range(0.5f, 1.6f);
            c.Body.gameObject.SetActive(true);
            Place(c);
        }

        /// <summary>露在外面的泥滩：床面低于高潮线、眼下又没泡着。</summary>
        private bool Mud(Vector3 at)
        {
            if (TidegateWorld.OutsidePlayArea(at)) return false;
            float bed = world.BedAt(at);
            return bed < 0.25f && bed > -1.6f && tide.WaterLevelAt(at) < bed - 0.03f;
        }

        private static void Place(Crab c)
        {
            float scuttle = c.Running ? 1f : 0f;
            c.Body.SetPositionAndRotation(c.At + Vector3.up * (0.008f * Mathf.Abs(Mathf.Sin(c.Clock * 27f)) * scuttle - 0.075f * (1f - c.Shown)),
                Quaternion.Euler(0f, c.Yaw, 4.5f * Mathf.Sin(c.Clock * 27f) * scuttle));
            c.Body.localScale = Vector3.one * (1.15f * Mathf.Lerp(0.55f, 1f, c.Shown));
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (listening) AIMainBrain.OnSoundSpawned -= OnSound;
            listening = false;
            gulls.Clear();
            crabs.Clear();
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }
}
