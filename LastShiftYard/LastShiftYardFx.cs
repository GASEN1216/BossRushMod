using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 站场里会动、会亮的东西（2026-12-24）：信号臂和进路灯跟着道岔走，扳岔后沿选中的股道贴轨流一道光（取代原来九个平涂箭头），
    /// 检修蒸汽、试车蜂鸣器的旋转警灯、两台设备的就绪小灯、押运库屋顶炉子的炊烟；人进了屋，雨丝不往屋里落。
    /// 零件都在场景包里，按名字取；缺哪件就少那一样，不影响扳岔、蒸汽遮挡和蜂鸣器引人。
    /// 屋顶下的臂和灯随官方屋顶显隐走（ShadowOnly 写的是投影方式），这里只写启用与角度，两边互不覆盖。
    /// </summary>
    internal sealed class LastShiftYardFx : IDisposable
    {
        private sealed class Arm
        {
            internal Transform Node;
            internal Quaternion Rest;
            /// <summary>导出时停的角度（弧度）；西臂往左抬、东臂往右抬。</summary>
            internal float Built, Side, From, To, Now;
            internal char Line;
        }

        /// <summary>扳岔后流光亮多久。</summary>
        internal const float RouteSeconds = 8f;
        private const float Raised = 0.62f, Dropped = 0.12f, ArmSeconds = 1.1f;
        private const float SteamReach = 9.4f;
        private const int BeaconSlot = 1;
        private const string Loco = "Visual/VIS_buildings/BLD_loco017/BLD_loco017_Roof/", Fx = "Visual/VIS_fx/";
        private static readonly string[] ArmPaths =
        {
            Loco + "Arm top_", Loco + "Arm nose_", Fx + "Arm platW_", Fx + "Arm platE_", Fx + "Arm south_",
        };
        private static readonly Vector3 SteamMouth = new Vector3(-31.9f, 0.95f, -13.3f), Chimney = new Vector3(58.6f, 8.14f, 22.6f), Beacon = new Vector3(-40.2f, 1.78f, -5.5f);
        private static readonly Color SteamColor = new Color(0.94f, 0.95f, 0.96f), StoveSmoke = new Color(0.62f, 0.61f, 0.60f), Amber = new Color(1f, 0.52f, 0.12f);
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity"), FlowId = Shader.PropertyToID("_Flow");

        private readonly LastShiftWorld world;
        private readonly List<Arm> arms = new List<Arm>();
        private readonly Renderer[] flow = new Renderer[2];
        private readonly Renderer[] red = new Renderer[2], green = new Renderer[2], board = new Renderer[2];
        private readonly Renderer buzzerGlow, buzzerReady, steamReady;
        private readonly Transform buzzerHead;
        private readonly Quaternion buzzerRest;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly List<ParticleSystemRenderer> shelteredRain = new List<ParticleSystemRenderer>();
        private ParticleSystem steam, stove;
        private char routeLine, flowLine;
        private bool closed, primed, disposed, indoors;
        private float armsFrom = -10f, flowFrom = -100f, buzzFrom = -100f, buzzFor, buzzHot, steamFrom = -100f, steamFor, steamHot, steamDue, stoveDue;

        internal LastShiftYardFx(LastShiftWorld world)
        {
            this.world = world;
            Transform root = world.Root.transform;
            foreach (string path in ArmPaths)
                for (int side = 0; side < 2; side++)
                {
                    Transform node = root.Find(path + (side == 0 ? "W" : "E"));
                    if (node == null) continue;
                    // 场景包里西臂停在抬起、东臂停在放下的位置；归零从这里算。
                    float built = side == 0 ? -Raised : -Dropped;
                    arms.Add(new Arm { Node = node, Rest = node.localRotation, Built = built, Now = built, From = built, To = built, Side = side == 0 ? -1f : 1f, Line = side == 0 ? 'W' : 'E' });
                }
            for (int side = 0; side < 2; side++)
            {
                string tag = side == 0 ? "W" : "E";
                flow[side] = Find(root, Fx + "Fx flow " + tag, false);
                red[side] = Find(root, Loco + "Fx route " + tag + " red", true);
                green[side] = Find(root, Loco + "Fx route " + tag + " green", false);
                board[side] = Find(root, Fx + "Fx board " + tag, false);
            }
            buzzerHead = root.Find(Fx + "Fx buzzer");
            buzzerRest = buzzerHead == null ? Quaternion.identity : buzzerHead.localRotation;
            buzzerGlow = Find(root, Fx + "Fx buzzer", false);
            buzzerReady = Find(root, Fx + "Fx panel", true);
            steamReady = Find(root, Fx + "Fx steam", true);
            steam = LastShiftPuffs.Create(world, "LastShiftServiceSteam", 124, 0.30f, 0.09f, 2.0f, new Vector3(0.10f, 0.34f, 0.04f));
            stove = LastShiftPuffs.Create(world, "LastShiftStoveSmoke", 14, 0.16f, 0.14f, 0.25f, new Vector3(0.16f, 0.02f, 0.05f));
            if (arms.Count == 0) Debug.LogWarning(LastShiftRaidScene.LogTag + " 场景包里没有信号臂，道岔照常可用");
        }

        private static Renderer Find(Transform root, string path, bool on)
        {
            Transform node = root.Find(path);
            Renderer renderer = node == null ? null : node.GetComponentInChildren<Renderer>(true);
            if (renderer != null) renderer.enabled = on;
            return renderer;
        }

        /// <summary>贴轨流光此刻亮着没有。</summary>
        internal bool RouteLit { get; private set; }

        /// <summary>刚扳了岔：从岔心亮起，沿选中的股道一路铺到月台尽头，光一道道往月台走。</summary>
        internal void ShowRoute(char line)
        {
            HideRoute();
            flowLine = line;
            flowFrom = Time.time;
            RouteLit = true;
            TickFlow(Time.time);
        }

        internal void HideRoute()
        {
            RouteLit = false;
            foreach (Renderer r in flow) if (r != null) r.enabled = false;
        }

        /// <summary>试车蜂鸣器响了：旋转警灯转 <paramref name="seconds"/> 秒，之后就绪小灯要到 <paramref name="cooldown"/> 秒才再亮。</summary>
        internal void Buzz(float seconds, float cooldown)
        {
            buzzFrom = Time.time; buzzFor = seconds; buzzHot = Time.time + cooldown;
        }

        /// <summary>检修蒸汽：从阀口往坑道前方喷，<paramref name="seconds"/> 秒里填满遮挡盒。</summary>
        internal void Steam(float seconds, float cooldown)
        {
            steamFrom = Time.time; steamFor = seconds; steamHot = Time.time + cooldown; steamDue = 6f;
        }

        /// <param name="line">这一班走的股道；<paramref name="yardClosed"/> 封站后两侧都落臂亮红。</param>
        internal void Tick(char line, bool yardClosed, LastShiftLighting lights)
        {
            if (disposed) return;
            float now = Time.time;
            if (!primed || line != routeLine || yardClosed != closed)
            {
                // 开局直接摆到位，之后才慢慢抬落。
                armsFrom = primed ? now : now - ArmSeconds;
                primed = true; routeLine = line; closed = yardClosed;
                foreach (Arm arm in arms)
                {
                    arm.From = arm.Now;
                    arm.To = arm.Side * (!closed && arm.Line == line ? Raised : -Dropped);
                }
            }
            TickArms(now);
            if (RouteLit) TickFlow(now);
            TickBuzzer(now, lights);
            TickSteam(now);
            string room; Bounds bounds;
            bool inside = world.IndoorRoofs.TryGetInside(out room, out bounds);
            if (inside != indoors) ShelterRain(inside);
            TickStove(inside && room == "bond");
        }

        private void TickArms(float now)
        {
            float t = Mathf.Clamp01((now - armsFrom) / ArmSeconds);
            // 重锤带着臂走：起得慢、中段快、到位前收住。
            float eased = t * t * (3f - 2f * t);
            foreach (Arm arm in arms)
            {
                float angle = Mathf.Lerp(arm.From, arm.To, eased);
                if (Mathf.Approximately(angle, arm.Now) && t >= 1f) continue;
                arm.Now = angle;
                arm.Node.localRotation = arm.Rest * Quaternion.Euler(0f, 0f, (angle - arm.Built) * Mathf.Rad2Deg);
            }
            for (int side = 0; side < 2; side++)
            {
                // 臂到位才给绿灯，动着的时候两边都是红的。
                bool go = t >= 1f && !closed && routeLine == (side == 0 ? 'W' : 'E');
                if (green[side] != null && green[side].enabled != go) green[side].enabled = go;
                if (red[side] != null && red[side].enabled == go) red[side].enabled = !go;
                // 司机室的进路盘：手一扳盘上就换线，不等外面的臂抬到位。
                bool lit = !closed && routeLine == (side == 0 ? 'W' : 'E');
                if (board[side] != null && board[side].enabled != lit) board[side].enabled = lit;
            }
        }

        private void TickFlow(float now)
        {
            float t = now - flowFrom;
            if (t >= RouteSeconds) { HideRoute(); return; }
            Renderer r = flow[flowLine == 'E' ? 1 : 0];
            if (r == null) return;
            block.Clear();
            block.SetFloat(FlowId, t);
            block.SetFloat(IntensityId, Mathf.Clamp01(t / 0.18f) * Mathf.Clamp01((RouteSeconds - t) / 1.6f));
            r.SetPropertyBlock(block);
            if (!r.enabled) r.enabled = true;
        }

        private void TickBuzzer(float now, LastShiftLighting lights)
        {
            if (buzzerReady != null)
            {
                bool ready = now >= buzzHot;
                if (buzzerReady.enabled != ready) buzzerReady.enabled = ready;
            }
            float t = now - buzzFrom;
            bool on = t < buzzFor;
            if (buzzerGlow == null) return;
            if (!on)
            {
                if (!buzzerGlow.enabled) return;
                buzzerGlow.enabled = false;
                if (lights != null) lights.SetAccent(BeaconSlot, Beacon, 0f, Color.black);
                return;
            }
            float level = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((buzzFor - t) / 0.7f), angle = t * 205f;
            buzzerHead.localRotation = buzzerRest * Quaternion.Euler(0f, angle, 0f);
            block.Clear();
            block.SetFloat(IntensityId, level);
            buzzerGlow.SetPropertyBlock(block);
            buzzerGlow.enabled = true;
            // 灯头对着镜头那一侧扫过时，地上跟着亮一下。
            float sweep = Mathf.Abs(Mathf.Cos((angle - 30f) * Mathf.Deg2Rad));
            if (lights != null) lights.SetAccent(BeaconSlot, Beacon, 8.5f, Amber * (level * (0.45f + 1.35f * sweep * sweep)));
        }

        private void TickSteam(float now)
        {
            if (steamReady != null)
            {
                bool ready = now >= steamHot;
                if (steamReady.enabled != ready) steamReady.enabled = ready;
            }
            float t = now - steamFrom;
            if (t >= steamFor || steam == null) return;
            float left = steamFor - t;
            // 一开阀压力最大，往后渐弱；最后半秒收口，让已经喷出去的自己散。
            float force = 0.55f + 0.45f * Mathf.Exp(-t * 1.3f);
            steamDue += Mathf.Lerp(20f, 42f, force) * Mathf.Clamp01(left / 0.8f) * Time.deltaTime;
            float front = SteamReach * (1f - Mathf.Exp(-t * 1.5f));
            for (; steamDue >= 1f; steamDue -= 1f)
            {
                bool jet = UnityEngine.Random.value < 0.42f;
                if (jet)
                {
                    // 阀口：贴地往坑道前方冲。
                    Vector3 aim = new Vector3(UnityEngine.Random.Range(-0.24f, 0.30f), UnityEngine.Random.Range(0.02f, 0.26f), 1f).normalized;
                    LastShiftPuffs.Emit(steam, SteamMouth + aim * 0.2f, aim * (UnityEngine.Random.Range(8f, 13f) * force), UnityEngine.Random.Range(2.8f, 4.2f),
                        UnityEngine.Random.Range(1.5f, 2.4f), LastShiftPuffs.Shade(SteamColor, 0.56f));
                    continue;
                }
                // 前锋扫到哪里，雾就在哪里翻起来，越往前越高。
                float along = UnityEngine.Random.Range(0.12f, 1f) * front;
                Vector3 at = new Vector3(UnityEngine.Random.Range(-34.0f, -28.0f), UnityEngine.Random.Range(0.35f, 0.7f + along * 0.24f), SteamMouth.z + 0.6f + along);
                LastShiftPuffs.Emit(steam, at, new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.1f, 0.6f), UnityEngine.Random.Range(0.4f, 1.6f)),
                    UnityEngine.Random.Range(3.6f, 5.4f), UnityEngine.Random.Range(1.9f, 2.9f), LastShiftPuffs.Shade(SteamColor, 0.50f));
            }
        }

        /// <summary>押运库的炉子一直烧着；人在库里时屋顶收起来了，烟也跟着不冒。</summary>
        private void TickStove(bool roofHidden)
        {
            if (stove == null || roofHidden) return;
            stoveDue += 1.7f * Time.deltaTime;
            for (; stoveDue >= 1f; stoveDue -= 1f)
                LastShiftPuffs.Emit(stove, Chimney, new Vector3(UnityEngine.Random.Range(-0.05f, 0.15f), UnityEngine.Random.Range(0.75f, 1.05f), UnityEngine.Random.Range(-0.06f, 0.06f)),
                    UnityEngine.Random.Range(1.5f, 2.2f), UnityEngine.Random.Range(4.2f, 5.6f), LastShiftPuffs.Shade(StoveSmoke, 0.34f));
        }

        /// <summary>官方的雨和风沙跟着镜头走，只按整张场景分室内外，管不到室外图里的屋子：屋顶收起来以后雨丝会直接落在地板上。进屋收起来，出门还原；雨声照旧。</summary>
        private void ShelterRain(bool inside)
        {
            indoors = inside;
            foreach (ParticleSystemRenderer r in shelteredRain) if (r != null) r.forceRenderingOff = false;
            shelteredRain.Clear();
            GameCamera view = GameCamera.Instance;
            if (!inside || view == null) return;
            foreach (WeatherFxControl fx in view.GetComponentsInChildren<WeatherFxControl>(true))
            {
                if (!fx.onlyOutDoor) continue;
                foreach (ParticleSystemRenderer r in fx.GetComponentsInChildren<ParticleSystemRenderer>(true))
                    if (!r.forceRenderingOff) { r.forceRenderingOff = true; shelteredRain.Add(r); }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            HideRoute();
            ShelterRain(false);
            LastShiftPuffs.Release(ref steam);
            LastShiftPuffs.Release(ref stove);
        }
    }
}
