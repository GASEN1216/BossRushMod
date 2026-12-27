using System;
using UnityEngine;

namespace BossRush
{
    // 四段时间从货物的位置直接推导；只在落地的边沿判一次，停在地上和上升都没有伤害。
    internal struct TidegateCraneCycle
    {
        internal const float HalfX = 0.65f, HalfZ = 0.80f, Hanging = 3f;
        internal const float Idle = 6f, Warning = 3.6f, Drop = 0.80f, Rest = 1.3f, Raise = 2.5f;
        internal float Elapsed;
        internal bool Trained;
        internal bool Warns { get { return Elapsed >= Idle && Elapsed < Idle + Warning + Drop; } }
        internal bool Down { get { return Trained && Elapsed >= Idle + Warning + Drop && Elapsed < Idle + Warning + Drop + Rest; } }
        internal float Height
        {
            get
            {
                float t = Elapsed - Idle - Warning;
                if (t <= 0f) return Hanging;
                float stop = Trained ? 0f : 2.05f; // 首吊试闸，货底始终高过鸭子；第二吊才接地。
                if (t < Drop) { float p = t / Drop; return Hanging - (Hanging - stop) * p * p; }
                t -= Drop + Rest;
                if (t <= 0f) return stop;
                return Math.Min(Hanging, stop + (Hanging - stop) * t / Raise);
            }
        }
        internal bool Step(float delta)
        {
            if (!(delta > 0f) || float.IsInfinity(delta)) return false;
            // 掉帧不能一帧吞掉预警直接砸下去；只在玩家附近的可运行帧推进。
            float before = Elapsed, impact = Idle + Warning + Drop;
            Elapsed += Math.Min(delta, 0.125f);
            if (Elapsed >= impact + Rest + Raise) { Elapsed = 0f; Trained = true; }
            return Trained && before < impact && Elapsed >= impact;
        }
        internal static bool UnderLoad(float dx, float dy, float dz)
        {
            return Math.Abs(dx) <= HalfX && Math.Abs(dz) <= HalfZ && dy >= -0.55f && dy <= 1.5f;
        }
    }

    internal sealed class TidegateCraneDanger : IDisposable
    {
        private const string HookOwner = "Visual/VIS_props/PROP_dockCrane_-44_37";
        // 货捆和地上的警戒框在场景包里（作者工程 TidegateMovingParts.Crane），尺寸与下面的致死范围同一份。
        private const string LoadPath = "Visual/VIS_Moving/CraneLoad", ZonePath = "Visual/VIS_props/CraneZone/Hazard";
        /// <summary>吊钩滑轮盒顶离货底多高：钢丝绳从吊臂头接到这里。</summary>
        private const float CargoHeight = 0.73f, HookTop = 1.54f, HookBottom = 4.62f;
        private const float DustRange = 16f;
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        /// <summary>货落地那一下，落在哪（岚使「沉锚」在这底下会被砸趴）。谁订谁退。</summary>
        internal static event Action<Vector3> CargoLanded;
        private readonly Action<string, bool> announce;
        private readonly TidegateTide tide;
        private GameObject root, load;
        private LineRenderer cable;
        private Renderer zone;
        private MaterialPropertyBlock glow;
        private BoxCollider landedBox;
        private float shownGlow = -1f;
        private AudioClip bell;
        private AudioSource audio;
        private Vector3 center;
        private bool running, warned, disposed, liveHinted;
        private TidegateCraneCycle cycle;
        private int impactSequence;
        private bool receivedCoop, pendingImpact;

        internal TidegateCraneDanger(TidegateWorld world, TidegateTide tide, Action<string, bool> announce)
        {
            this.announce = announce; this.tide = tide;
            try
            {
                Transform crane = world.Root.transform.Find(HookOwner);
                if (crane == null || !crane.gameObject.activeInHierarchy) return;
                // 作者吊臂长 4.60m，底座绕 Y 旋转 180°。只认这一座实体，作者移动吊车时不凭旧坐标留下隐形杀区。
                Vector3 origin = crane.position;
                if ((origin - new Vector3(-44f, 0.75f, -37f)).sqrMagnitude > 0.2f) return;
                center = origin + new Vector3(-4.6f, 0f, 0.04f);
                float ground;
                if (!world.TryGroundAt(center, out ground) || Math.Abs(ground - origin.y) > 0.45f) return;
                center.y = ground + 0.025f;
                Transform cargo = world.Root.transform.Find(LoadPath), marks = world.Root.transform.Find(ZonePath);
                if (cargo == null || marks == null) throw new InvalidOperationException("场景包里没有吊货或警戒框");
                zone = marks.GetComponent<Renderer>();
                glow = new MaterialPropertyBlock();
                // 警戒框的内缘即致死边界；线外安全。
                float w = TidegateCraneCycle.HalfX * 2f, d = TidegateCraneCycle.HalfZ * 2f;
                root = new GameObject("TidegateCraneLoad");
                root.transform.SetParent(world.Root.transform, false); root.transform.position = center;
                load = cargo.gameObject;
                load.SetActive(true);
                Renderer chain = cargo.Find("Chains") != null ? cargo.Find("Chains").GetComponent<Renderer>() : null;
                if (chain != null) cable = Cable(chain.sharedMaterial);
                var box = new GameObject("LandedCargo");
                box.transform.SetParent(load.transform, false);
                landedBox = box.AddComponent<BoxCollider>();
                landedBox.center = Vector3.up * (CargoHeight * 0.5f); landedBox.size = new Vector3(w, CargoHeight, d);
                int walls = Duckov.Utilities.GameplayDataSettings.Layers.wallLayerMask.value;
                for (int i = 0; i < 32; i++) if ((walls & (1 << i)) != 0) { box.layer = i; break; }
                Pose();
                audio = root.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 1f;
                audio.minDistance = 3f; audio.maxDistance = 22f; audio.volume = 0.6f;
                bell = MakeBell();
            }
            catch (Exception e) { Dispose(); Debug.LogWarning(TidegateRaidScene.LogTag + " 吊货区未启用：" + e.Message); }
        }

        internal bool Tick(Vector3 playerPosition, float delta)
        {
            if (disposed || root == null) return false;
            Vector3 local = playerPosition - center;
            if (BossRushCoop.IsClient)
            {
                bool hit = pendingImpact;
                pendingImpact = false;
                if (hit) Thud(playerPosition);
                return hit && TidegateCraneCycle.UnderLoad(local.x, local.y, local.z);
            }
            CharacterMainControl nearest = BossRushCoop.IsHost ? BossRushCoop.GetCombatTarget(center) : null;
            if (BossRushCoop.IsHost && nearest == null) return false;
            Vector3 nearby = nearest == null ? local : nearest.transform.position - center;
            float range = cycle.Trained ? 22f : 9f; // 不能让玩家还在邻街时就把教学轮用掉。
            if (nearby.x * nearby.x + nearby.z * nearby.z > range * range || (tide != null && tide.IsDeepAt(center)))
            {
                if (running) { running = warned = false; cycle.Elapsed = 0f; Pose(); }
                return false;
            }
            running = true;
            float previous = cycle.Elapsed;
            bool impact = cycle.Step(delta);
            if (impact) impactSequence++;
            UpdateWarnings(previous);
            Pose();
            if (impact && CargoLanded != null) CargoLanded(center);
            if (impact) Thud(playerPosition);
            return impact && TidegateCraneCycle.UnderLoad(local.x, local.y, local.z);
        }

        private void UpdateWarnings(float previous)
        {
            if (previous < TidegateCraneCycle.Idle && cycle.Warns)
            {
                Ring();
                if (!warned && (!cycle.Trained || !liveHinted) && announce != null)
                {
                    warned = true;
                    if (cycle.Trained) liveHinted = true;
                    announce(cycle.Trained ? L10n.T("码头落货！避开地上警戒线，砸中非死即残。", "Cargo dropping! Clear the ground hazard lines; the impact is fatal.")
                        : L10n.T("吊机鸣铃试闸：这次停在半空，赶紧撤出警戒线外，下一吊会重重砸下！", "Crane brake test: this load stops mid-air. Step outside the hazard lines; the next drop slams all the way down!"), true);
                }
            }
            else if (previous < TidegateCraneCycle.Idle + 2f && cycle.Elapsed >= TidegateCraneCycle.Idle + 2f) Ring();
            if (previous > cycle.Elapsed) warned = false;
        }

        internal TidegateCoopCraneState CaptureCoop()
        { return new TidegateCoopCraneState { Elapsed = cycle.Elapsed, Trained = cycle.Trained, Impact = impactSequence }; }

        internal void ApplyCoop(TidegateCoopCraneState state)
        {
            if (disposed || root == null || state == null || !(state.Elapsed >= 0f) || state.Elapsed >= 15f || state.Impact < impactSequence) return;
            float previous = cycle.Elapsed;
            cycle.Elapsed = state.Elapsed;
            cycle.Trained = state.Trained;
            if (receivedCoop)
            {
                pendingImpact |= state.Impact > impactSequence && cycle.Down;
                UpdateWarnings(previous);
            }
            receivedCoop = true;
            impactSequence = state.Impact;
            Pose();
        }

        private void Pose()
        {
            float bottom = cycle.Height;
            // 吊着的时候慢慢晃，预警一响就收住；往下砸那一下是直的。
            float loose = cycle.Warns || cycle.Down ? 0f : Mathf.Clamp01(bottom - 0.6f);
            Vector3 sway = new Vector3(Mathf.Sin(Time.time * 0.9f), 0f, Mathf.Cos(Time.time * 0.7f)) * (0.035f * loose);
            load.transform.SetPositionAndRotation(center + Vector3.up * bottom + sway, Quaternion.Euler(0f, 4f * loose * Mathf.Sin(Time.time * 0.45f), 0f));
            if (cable != null)
            {
                cable.SetPosition(0, center + Vector3.up * HookBottom);
                cable.SetPosition(1, load.transform.position + Vector3.up * HookTop);
            }
            landedBox.enabled = cycle.Down;
            // 地上的黄黑框在铃响以后一明一暗，越到落货越急。
            float lit = 0f;
            if (cycle.Warns)
            {
                float gone = cycle.Elapsed - TidegateCraneCycle.Idle;
                lit = 0.35f + 0.65f * (0.5f - 0.5f * Mathf.Cos(gone * (4.2f + gone * 0.9f)));
            }
            if (Mathf.Abs(lit - shownGlow) < 0.004f) return;
            shownGlow = lit;
            zone.GetPropertyBlock(glow);
            glow.SetColor(EmissionId, new Color(1.5f, 0.42f, 0.10f) * lit);
            zone.SetPropertyBlock(glow);
        }

        /// <summary>货砸在栈桥板上：四周腾起一圈灰，脚下一震。</summary>
        private void Thud(Vector3 player)
        {
            float away = (player - center).magnitude;
            if (away > DustRange) return;
            Color dust = tide != null ? tide.Daylight : Color.grey;
            dust = new Color(dust.r * 0.66f, dust.g * 0.60f, dust.b * 0.52f, 0.42f);
            BossRushFxBurst ring = BossRushFxKit.Dust(dust, 12);
            ring.ShapeRadius = 0.75f;
            BossRushFxKit.PlayBurst(center + Vector3.up * 0.08f, ring);
            BossRushFxBurst grit = BossRushFxKit.Dust(new Color(dust.r, dust.g, dust.b, 0.8f), 14);
            grit.Shape = BossRushParticleShape.Shard;
            grit.FlatOnGround = false; grit.Radial = false; grit.Upward = true;
            grit.SpeedMin = 1.4f; grit.SpeedMax = 3f; grit.SizeMin = 0.03f; grit.SizeMax = 0.07f;
            grit.LifeMin = 0.45f; grit.LifeMax = 0.8f; grit.Gravity = 1.2f; grit.Drag = 0.6f; grit.GrowTo = 0.8f; grit.ShapeRadius = 0.7f;
            BossRushFxKit.PlayBurst(center + Vector3.up * 0.06f, grit);
            CameraShaker.Shake(Vector3.down * (0.20f * (1f - 0.75f * away / DustRange)), CameraShaker.CameraShakeTypes.explosion);
        }

        private LineRenderer Cable(Material material)
        {
            var go = new GameObject("HoistLine");
            go.transform.SetParent(root.transform, false);
            LineRenderer line = go.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.useWorldSpace = true;
            line.generateLightingData = true;
            line.positionCount = 2;
            line.widthMultiplier = 0.045f;
            line.textureMode = LineTextureMode.Tile;
            return line;
        }
        private void Ring() { if (audio != null && bell != null) audio.PlayOneShot(bell); }
        private static AudioClip MakeBell()
        {
            const int rate = 22050;
            var samples = new float[11025];
            for (int i = 0; i < samples.Length; i++)
            {
                double t = (double)i / rate;
                samples[i] = (float)(Math.Min(1.0, t * 115.0) * Math.Exp(-10 * t)
                    * (0.46 * Math.Sin(2 * Math.PI * 710 * t) + 0.19 * Math.Sin(2 * Math.PI * 1640 * t)));
            }
            var clip = AudioClip.Create("TidegateHoistBell", samples.Length, 1, rate, false);
            clip.SetData(samples, 0); return clip;
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (root != null) { root.SetActive(false); UnityEngine.Object.Destroy(root); }
            if (landedBox != null) UnityEngine.Object.Destroy(landedBox.gameObject);
            if (load != null) load.SetActive(false);
            if (bell != null) UnityEngine.Object.Destroy(bell);
        }
    }
}
