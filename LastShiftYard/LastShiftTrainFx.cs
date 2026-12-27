using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// 编组站的烟、蒸汽、扬尘共用一套粒子（2026-12-24）。材质是场景包里的 `BossRush/LastShift/Smoke`：同一团烟从六个方向各照过一遍，
    /// 着色器按太阳、天光、工灯、车头灯的方向混合。这里只把粒子系统配好，发多少、往哪发由各处自己 Emit。
    /// </summary>
    internal static class LastShiftPuffs
    {
        /// <param name="bornSize">出生时的个头占最终个头的几成；<paramref name="fadeIn"/> 前几成寿命淡入。</param>
        /// <param name="drag">空气阻力；<paramref name="drift"/> 是风和热气的加速度（世界方向，米/秒²）。</param>
        internal static ParticleSystem Create(LastShiftWorld world, string name, int max, float bornSize, float fadeIn, float drag, Vector3 drift)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter(name, world.Root.transform, Vector3.zero, world.SmokeMaterial, max, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, bornSize, 0f, (1f - bornSize) * 2.8f), new Keyframe(1f, 1f, (1f - bornSize) * 0.25f, 0f)));

            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0.85f, 0.5f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 100f;
            limit.dampen = 0f;
            limit.drag = drag;
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;

            ParticleSystem.ForceOverLifetimeModule force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.World;
            force.x = drift.x; force.y = drift.y; force.z = drift.z;

            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-0.32f, 0.32f);

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            // 着色器要寿命进度、每颗自己的随机数（挑图集里哪一团、翻得多快、散到第几成）和个头（烟团有多厚，贴着车顶、地面时按厚度淡）。
            renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.AgePercent, ParticleSystemVertexStream.StableRandomX, ParticleSystemVertexStream.SizeX,
            });
            renderer.sortMode = ParticleSystemSortMode.Distance;
            renderer.maxParticleSize = 2f;
            ps.Play();
            return ps;
        }

        internal static void Emit(ParticleSystem ps, Vector3 at, Vector3 velocity, float size, float life, Color color)
        {
            if (ps == null) return;
            var one = new ParticleSystem.EmitParams { position = at, velocity = velocity, startSize = size, startLifetime = life, startColor = color };
            ps.Emit(one, 1);
        }

        internal static void Release(ref ParticleSystem ps)
        {
            if (ps != null) UnityEngine.Object.Destroy(ps.gameObject);
            ps = null;
        }

        internal static Color Shade(Color color, float alpha) { return new Color(color.r, color.g, color.b, alpha); }
    }

    /// <summary>
    /// 列车的表现层（2026-12-24）：车轮和连杆随行程转，烟囱按出力吐烟，大灯照亮前方的轨道和草，停车前轮缘迸火花，
    /// 车身带起尘土（雨里是水汽）和气流，车头擦着人过去、挂钩顶死那一下镜头轻轻一沉。
    /// 只读班次表与车厢摆位，不改位置、碰撞、判定和时刻；少了哪个零件就少那一样，列车照常开。
    /// 材质和发光体都在场景包里：大灯、尾灯挂在车身模板下，克隆列车时一起带出来。
    /// </summary>
    internal sealed class LastShiftTrainFx : IDisposable
    {
        private sealed class Axle
        {
            internal Transform Node;
            internal Quaternion Rest;
            internal float Radius, Z;
        }

        private sealed class Rod
        {
            internal Transform Node;
            internal Vector3 Rest, Pin;
        }

        private const float EngineWheel = 0.679f, WagonWheel = 0.41f, EngineAxleHeight = 0.85f, Skirt = 1.28f;
        /// <summary>车身坐标（车鼻 +Z，离地按车根算）：排气管口、两盏大灯。</summary>
        private static readonly Vector3 Stack = new Vector3(-0.43f, 3.06f, 1.15f), Lamp = new Vector3(0.78f, 1.95f, 5.0f);
        private static readonly Color HeadColor = new Color(1f, 0.86f, 0.62f), SparkColor = new Color(1f, 0.62f, 0.24f);
        // 烟要比地面深、尘要比地面浅：站场地面是中灰的土黄，颜色一接近就糊进去看不见。
        private static readonly Color HeavySmoke = new Color(0.27f, 0.26f, 0.255f), IdleSmoke = new Color(0.52f, 0.51f, 0.50f);
        private static readonly Color DryDust = new Color(0.98f, 0.90f, 0.77f), WetMist = new Color(0.88f, 0.92f, 0.96f), Vapour = new Color(0.93f, 0.94f, 0.95f);
        private const float BeamReach = 36f, BeamEdge = 0.957f, NoseShake = 0.16f, StopShake = 0.14f, VentSeconds = 1.7f;
        /// <summary>局内镜头方位固定，火花多半从朝镜头的一侧甩出来，才不会全被车身挡住。</summary>
        private static readonly Vector3 TowardCamera = new Vector3(0.5f, 0f, -0.866f);
        private const int WheelLampSlot = 0;

        private static readonly int BeamCountId = Shader.PropertyToID("_LastShiftBeamCount");
        private static readonly int BeamPositionsId = Shader.PropertyToID("_LastShiftBeamPositions");
        private static readonly int BeamDirectionsId = Shader.PropertyToID("_LastShiftBeamDirections");
        private static readonly int BeamColorsId = Shader.PropertyToID("_LastShiftBeamColors");
        private static readonly int GustId = Shader.PropertyToID("_LastShiftGust");
        private static readonly int GustPowerId = Shader.PropertyToID("_LastShiftGustPower");
        private static readonly int IntensityId = Shader.PropertyToID("_Intensity");

        private readonly GameObject[] cars;
        private readonly Quaternion[] unturn;
        private readonly List<Axle>[] axles;
        private readonly List<Rod> rods = new List<Rod>();
        private readonly Renderer headlight;
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Vector4[] beamPositions = new Vector4[2], beamDirections = new Vector4[2], beamColors = new Vector4[2];
        private ParticleSystem exhaust, dust, sparks;
        private readonly double[] travelled;
        private float lastSpeed, push, load = 0.1f, head, gust, exhaustDue, dustDue, sparkDue, wheelGlow, vent, ventDue, bitten;
        private float noseSide = float.NaN, sparkSide = 1f;
        private int sparkCar;
        private Axle sparkAxle;
        private Vector3 sparkAt;
        private LastShiftPhase phase = LastShiftPhase.Clear;
        private bool disposed, beamsOn;

        internal LastShiftTrainFx(LastShiftWorld world, GameObject[] cars, Quaternion[] baseRotation)
        {
            this.cars = cars;
            unturn = new Quaternion[cars.Length];
            axles = new List<Axle>[cars.Length];
            travelled = new double[cars.Length];
            for (int i = 0; i < cars.Length; i++)
            {
                unturn[i] = Quaternion.Inverse(baseRotation[i]);
                axles[i] = new List<Axle>();
                foreach (Transform node in cars[i].transform)
                {
                    // 刚克隆出来、还没摆上轨道：朝向就是模板自己的朝向，差值直接是车身坐标。
                    Vector3 local = node.position - cars[i].transform.position;
                    if (node.name.StartsWith("Axle ", StringComparison.Ordinal))
                        axles[i].Add(new Axle { Node = node, Rest = node.localRotation, Radius = i == 0 ? EngineWheel : WagonWheel, Z = local.z });
                    else if (i == 0 && node.name.StartsWith("Rod ", StringComparison.Ordinal))
                        rods.Add(new Rod { Node = node, Rest = node.localPosition, Pin = new Vector3(0f, local.y - EngineAxleHeight, local.z) });
                }
            }
            Transform lampNode = cars[0].transform.Find("Fx headlight");
            headlight = lampNode == null ? null : lampNode.GetComponentInChildren<Renderer>(true);

            // 机车烟往上冒得快、被风带偏；车身两侧的尘贴着地翻，慢慢散开。
            exhaust = LastShiftPuffs.Create(world, "LastShiftExhaust", 104, 0.24f, 0.06f, 1.0f, new Vector3(0.50f, 0.80f, 0.18f));
            dust = LastShiftPuffs.Create(world, "LastShiftTrackDust", 168, 0.34f, 0.14f, 1.6f, new Vector3(0.16f, 0.12f, 0.08f));
            sparks = CreateSparks(world.Root.transform);
        }

        private static ParticleSystem CreateSparks(Transform parent)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter("LastShiftBrakeSparks", parent, Vector3.zero,
                BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, 4.5f), 220, true);
            if (ps == null) return null;
            ParticleSystem.MainModule main = ps.main;
            main.gravityModifier = 1.0f;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = BossRushFxKit.FadeGradient(new Color(1f, 0.80f, 0.46f, 1f), new Color(1f, 0.46f, 0.12f, 1f), new Color(0.62f, 0.10f, 0.02f, 0f), 0f);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.06f;
            renderer.lengthScale = 1.1f;
            ps.Play();
            return ps;
        }

        /// <summary>此刻车头朝向与位置（车鼻 +Z）。</summary>
        private Quaternion Heading(int car) { return cars[car].transform.rotation * unturn[car]; }

        private Vector3 Place(int car, Quaternion heading, Vector3 local) { return cars[car].transform.position + heading * local; }

        /// <param name="advance">本帧推进的游戏秒数；官方界面打开时为 0，烟照常飘、车不动。</param>
        internal void Tick(LastShiftTimetable table, float advance, LastShiftLighting lights, CharacterMainControl player)
        {
            if (disposed) return;
            float speed = (float)table.Speed;
            if (advance > 0f)
            {
                float change = Mathf.Clamp((speed - lastSpeed) / advance, -6f, 6f);
                push = Mathf.Lerp(push, change, 1f - Mathf.Exp(-advance * 6f));
                lastSpeed = speed;
            }
            bool engineOut = cars[0].activeSelf;
            Turn(speed * advance);
            float night = lights == null ? 0f : lights.NightFactor, wet = lights == null ? 0f : lights.Wet;
            if (phase != table.Phase)
            {
                OnPhase(table.Phase, player);
                phase = table.Phase;
            }
            TickHead(table, advance, night, engineOut);
            TickGust(speed, advance, engineOut);
            if (advance > 0f && engineOut)
            {
                TickExhaust(speed, advance);
                TickDust(speed, advance, wet);
                TickSparks(speed, advance);
                TickVent(advance);
                TickNose(speed, player);
            }
            wheelGlow = Mathf.MoveTowards(wheelGlow, 0f, advance * 5f);
            if (lights != null) lights.SetAccent(WheelLampSlot, sparkAt, 5.5f, SparkColor * (wheelGlow * 1.7f));
        }

        // ---------------- 车轮与连杆 ----------------
        private void Turn(float metres)
        {
            if (metres <= 0f) return;
            for (int i = 0; i < cars.Length; i++)
            {
                if (!cars[i].activeSelf || axles[i].Count == 0) continue;
                travelled[i] += metres;
                foreach (Axle axle in axles[i])
                    axle.Node.localRotation = axle.Rest * Quaternion.Euler((float)(travelled[i] / axle.Radius * Mathf.Rad2Deg % 360.0), 0f, 0f);
            }
            if (rods.Count == 0 || !cars[0].activeSelf) return;
            // 连杆挂在三根轴的曲柄销上：杆身始终水平，只跟着销子画圈；左右两根差四分之一圈。
            Quaternion turn = Quaternion.Euler((float)(travelled[0] / EngineWheel * Mathf.Rad2Deg % 360.0), 0f, 0f), heading = Heading(0);
            foreach (Rod rod in rods)
            {
                rod.Node.localPosition = rod.Rest;
                rod.Node.position += heading * (turn * rod.Pin - rod.Pin);
            }
        }

        // ---------------- 大灯 ----------------
        /// <summary>车还在南端车棚里就先亮灯：预告的后半段，棚口的轨道一点点亮起来。</summary>
        private void TickHead(LastShiftTimetable table, float advance, float night, bool engineOut)
        {
            float target = 0f;
            if (engineOut)
                target = table.Phase == LastShiftPhase.Approach ? Mathf.Clamp01(1f - ((float)table.SecondsLeft - 1.5f) / 5f)
                    : table.Phase == LastShiftPhase.Dwell ? 0.45f : 1f;
            head = Mathf.MoveTowards(head, target, Mathf.Max(advance, 0.001f) * 0.8f);
            if (headlight != null && engineOut)
            {
                block.SetFloat(IntensityId, head);
                headlight.SetPropertyBlock(block);
            }
            if (!engineOut || head <= 0.01f) { StopBeams(); return; }
            Quaternion heading = Heading(0);
            Color color = HeadColor * (head * Mathf.Lerp(0.10f, 1.9f, night));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Vector3 at = Place(0, heading, new Vector3(Lamp.x * side, Lamp.y, Lamp.z)), to = heading * new Vector3(side * 0.03f, -0.075f, 1f).normalized;
                beamPositions[i] = new Vector4(at.x, at.y, at.z, BeamReach);
                beamDirections[i] = new Vector4(to.x, to.y, to.z, BeamEdge);
                beamColors[i] = new Vector4(color.r, color.g, color.b, 1f);
            }
            Shader.SetGlobalVectorArray(BeamPositionsId, beamPositions);
            Shader.SetGlobalVectorArray(BeamDirectionsId, beamDirections);
            Shader.SetGlobalVectorArray(BeamColorsId, beamColors);
            Shader.SetGlobalFloat(BeamCountId, 2f);
            beamsOn = true;
        }

        private void StopBeams()
        {
            if (!beamsOn) return;
            beamsOn = false;
            Shader.SetGlobalFloat(BeamCountId, 0f);
        }

        // ---------------- 气流 ----------------
        private void TickGust(float speed, float advance, bool engineOut)
        {
            float before = gust;
            gust = Mathf.MoveTowards(gust, engineOut ? Mathf.Clamp01(speed / 9f) : 0f, Mathf.Max(advance, 0.001f) * 0.9f);
            if (engineOut && gust > 0f)
            {
                Vector3 front = cars[0].transform.position + Heading(0) * new Vector3(0f, 0f, 5f), rear = front;
                for (int i = cars.Length - 1; i > 0; i--)
                    if (cars[i].activeSelf && (cars[i].transform.position - front).sqrMagnitude > (rear - front).sqrMagnitude) rear = cars[i].transform.position;
                Shader.SetGlobalVector(GustId, new Vector4(front.x, front.z, rear.x, rear.z));
            }
            if (gust != before) Shader.SetGlobalFloat(GustPowerId, gust);
        }

        // ---------------- 烟、尘、火花 ----------------
        private void TickExhaust(float speed, float advance)
        {
            // 起步一脚油、匀速中等、制动和停靠只剩怠速。
            float target = push > 0.18f ? 1f : push < -0.18f || speed < 0.1f ? 0.08f : 0.40f;
            load = Mathf.MoveTowards(load, target, advance * (target > load ? 1.8f : 0.7f));
            exhaustDue += Mathf.Lerp(3.2f, 22f, load) * advance;
            if (exhaustDue < 1f) return;
            Quaternion heading = Heading(0);
            Vector3 ahead = heading * Vector3.forward, at = Place(0, heading, Stack), carried = ahead * (speed * 0.26f);
            for (; exhaustDue >= 1f; exhaustDue -= 1f)
            {
                Vector3 up = Vector3.up * (Mathf.Lerp(1.2f, 4.0f, load) * UnityEngine.Random.Range(0.8f, 1.2f));
                Vector3 loose = new Vector3(UnityEngine.Random.Range(-0.35f, 0.35f), 0f, UnityEngine.Random.Range(-0.35f, 0.35f));
                Color color = Color.Lerp(IdleSmoke, HeavySmoke, Mathf.Clamp01(load * 1.6f) * UnityEngine.Random.Range(0.85f, 1f));
                // 一帧里多吐几团时沿走过的那一小段错开，烟才连成一条。
                LastShiftPuffs.Emit(exhaust, at - ahead * (speed * advance * UnityEngine.Random.value), carried + up + loose, Mathf.Lerp(1.7f, 4.2f, load) * UnityEngine.Random.Range(0.8f, 1.2f),
                    Mathf.Lerp(2.2f, 3.7f, load) * UnityEngine.Random.Range(0.85f, 1.15f), LastShiftPuffs.Shade(color, Mathf.Lerp(0.38f, 0.84f, Mathf.Clamp01(load * 1.35f))));
            }
        }

        private void TickDust(float speed, float advance, float wet)
        {
            if (speed < 1.8f) { dustDue = 0f; return; }
            dustDue += (speed - 1.2f) * 4.4f * advance;
            for (; dustDue >= 1f; dustDue -= 1f)
            {
                int car = PickCar(false);
                Quaternion heading = Heading(car);
                float side = UnityEngine.Random.value < 0.5f ? -1f : 1f;
                Vector3 at = Place(car, heading, new Vector3(side * UnityEngine.Random.Range(1.4f, 2.0f), 0.42f, UnityEngine.Random.Range(-4.2f, 3.2f)));
                Vector3 velocity = heading * new Vector3(side * UnityEngine.Random.Range(0.8f, 1.9f), UnityEngine.Random.Range(0.3f, 0.9f), speed * 0.34f);
                LastShiftPuffs.Emit(dust, at, velocity, UnityEngine.Random.Range(2.4f, 4.3f), UnityEngine.Random.Range(1.5f, 2.6f),
                    LastShiftPuffs.Shade(Color.Lerp(DryDust, WetMist, wet), Mathf.Lerp(0.30f, 0.24f, wet) * Mathf.Clamp01(speed / 6f)));
            }
        }

        private void TickSparks(float speed, float advance)
        {
            // 只有真在制动、轮子还在转的那几秒：一根轴咬住迸一阵，松开，换一根轴。
            float bite = push < -0.5f && speed > 0.4f ? Mathf.Clamp01((-push - 0.5f) / 0.9f + 0.3f) * Mathf.Clamp01(speed / 1.8f) : 0f;
            if (bite <= 0f) { sparkDue = 0f; sparkAxle = null; return; }
            bitten -= advance;
            if (sparkAxle == null || bitten <= 0f)
            {
                sparkCar = PickCar(true);
                if (axles[sparkCar].Count == 0) return;
                sparkAxle = axles[sparkCar][UnityEngine.Random.Range(0, axles[sparkCar].Count)];
                sparkSide = Vector3.Dot(Heading(sparkCar) * Vector3.right, TowardCamera) > 0f ? 1f : -1f;
                if (UnityEngine.Random.value < 0.22f) sparkSide = -sparkSide;
                bitten = UnityEngine.Random.Range(0.14f, 0.38f);
            }
            Quaternion heading = Heading(sparkCar);
            sparkAt = Place(sparkCar, heading, new Vector3(sparkSide * Skirt, 0.30f, sparkAxle.Z - sparkAxle.Radius * 0.5f));
            wheelGlow = Mathf.Max(wheelGlow, bite * UnityEngine.Random.Range(0.7f, 1.1f));
            sparkDue += bite * 230f * advance;
            for (; sparkDue >= 1f; sparkDue -= 1f)
            {
                float kick = UnityEngine.Random.value;
                Vector3 velocity = heading * new Vector3(sparkSide * UnityEngine.Random.Range(0.6f, 4.2f), UnityEngine.Random.Range(0.8f, 3.6f) * (0.4f + kick), speed * 0.3f - UnityEngine.Random.Range(1.0f, 6.0f));
                if (sparks != null)
                    sparks.Emit(new ParticleSystem.EmitParams
                    {
                        position = sparkAt + UnityEngine.Random.insideUnitSphere * 0.05f, velocity = velocity, startSize = UnityEngine.Random.Range(0.05f, 0.12f),
                        startLifetime = UnityEngine.Random.Range(0.28f, 0.8f), startColor = Color.white,
                    }, 1);
            }
        }

        /// <summary>停稳后制动缸放气：两侧白汽一开始又急又平，一秒多里慢慢泄完。</summary>
        private void TickVent(float advance)
        {
            if (vent <= 0f) return;
            float gone = 1f - vent / VentSeconds;
            vent -= advance;
            ventDue += Mathf.Lerp(34f, 8f, gone) * advance;
            Quaternion heading = Heading(0);
            for (; ventDue >= 1f; ventDue -= 1f)
                for (int side = -1; side <= 1; side += 2)
                    LastShiftPuffs.Emit(dust, Place(0, heading, new Vector3(side * 1.4f, 0.6f, -1.3f + UnityEngine.Random.Range(-0.25f, 0.5f))),
                        heading * new Vector3(side * UnityEngine.Random.Range(2.6f, 6.2f) * Mathf.Lerp(1f, 0.5f, gone), UnityEngine.Random.Range(0.1f, 0.9f), UnityEngine.Random.Range(-0.8f, 0.8f)),
                        UnityEngine.Random.Range(1.8f, 3.4f), UnityEngine.Random.Range(1.3f, 2.4f), LastShiftPuffs.Shade(Vapour, 0.56f));
        }

        /// <summary>随机挑一节在场的车；要有轮子时跳过没有轮对的。</summary>
        private int PickCar(bool wheels)
        {
            int start = UnityEngine.Random.Range(0, cars.Length);
            for (int k = 0; k < cars.Length; k++)
            {
                int i = (start + k) % cars.Length;
                if (cars[i].activeSelf && (!wheels || axles[i].Count > 0)) return i;
            }
            return 0;
        }

        // ---------------- 一下就过的事 ----------------
        private void OnPhase(LastShiftPhase next, CharacterMainControl player)
        {
            noseSide = float.NaN;
            if (next != LastShiftPhase.Dwell || !cars[0].activeSelf) return;
            // 停稳：挂钩一节节顶死，制动缸放气。
            vent = VentSeconds;
            ventDue = 1f;
            Shake(cars[0].transform.position, StopShake, 20f, player);
        }

        /// <summary>车头从主角身边擦过去的那一下。</summary>
        private void TickNose(float speed, CharacterMainControl player)
        {
            if (player == null || speed < 3f) return;
            Vector3 local = Quaternion.Inverse(Heading(0)) * (player.transform.position - cars[0].transform.position);
            float along = local.z - 5f;
            if (!float.IsNaN(noseSide) && noseSide > 0f && along <= 0f && Mathf.Abs(local.x) < 9f && Mathf.Abs(local.y) < 7f)
                Shake(cars[0].transform.position, NoseShake * Mathf.Clamp01(speed / 9f), 14f, player);
            noseSide = along;
        }

        private static void Shake(Vector3 at, float strength, float within, CharacterMainControl player)
        {
            if (player == null || (player.transform.position - at).sqrMagnitude > within * within) return;
            SkyIslandImpactFx.Shake(at, strength);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            LastShiftPuffs.Release(ref exhaust);
            LastShiftPuffs.Release(ref dust);
            LastShiftPuffs.Release(ref sparks);
            Shader.SetGlobalFloat(BeamCountId, 0f);
            Shader.SetGlobalFloat(GustPowerId, 0f);
        }
    }
}
