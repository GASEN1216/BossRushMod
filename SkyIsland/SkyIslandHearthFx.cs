using UnityEngine;

namespace BossRush
{
    /// <summary>
    /// COMPAT：岛上的火和灯看得见的那一件——三处居民的灶台（石圈、炭、铁壶、火苗与烟），七盏点起来的风晶灯架。
    /// 没有碰撞体、不参与交互竞争；造形和火苗的着色器在天空岛观感包里（<see cref="SkyIslandKit"/> 的 hearth / windlamp）。
    ///
    /// 内容批次四里灶火的烟是云蚋的安全区，玩家得看得出烟往哪飘、哪儿能躲。落点不压在装置或居民站位上：
    /// 复用全岛唯一经过真实几何回归的放置算法（`SkyIslandRewardCrate.TryFindCratePosition`，方位按标记名取稳定散列）
    /// 退开 <see cref="SpotDistance"/> 米；找不到净空就贴着标记下方的地面。调用方把点光、取暖、驱蚋与招蚋的判定一并挪到这个落点：
    /// 看见的火就是算数的火。火苗由着色器画（一直烧着、不费粒子），这里只放火星和烟：火星发光、烟不发光，跟着天光变暗。
    /// 灶火点光由 <see cref="SkyIslandFireFlicker"/> 在近处跟着火苗闪（`SkyIslandFieldcraft.AddFire` 挂）。
    /// </summary>
    internal static class SkyIslandHearthFx
    {
        internal const float SpotDistance = 2.4f;
        /// <summary>点光离地多高：低了会把身边的石头和灯架照成一团白。</summary>
        internal const float LightHeight = 1.6f;
        /// <summary>点光强度：夜里照亮周围三四米的地，白天只留一点暖意。</summary>
        internal const float NightLight = 5f, DayLight = 1.2f;
        /// <summary>烟往哪边飘：与草木、云海同一阵风。</summary>
        private static readonly Vector3 Drift = new Vector3(0.40f, 0f, 0.23f);
        private static readonly Color SmokeAlbedo = new Color(0.30f, 0.285f, 0.27f, 1f);

        /// <summary>灶台或灯架的地面落点：标记旁一个交互间距以外、站得住、不贴墙的地方。<paramref name="what"/> 是散列方位的后缀。</summary>
        internal static Vector3 FindSpot(Transform root, Transform marker, int groundMask, string what = "hearth")
        {
            Vector3 spot;
            float bearing, distance;
            SkyIslandLootTables.PlacementFor(marker.name + ":" + what, SpotDistance, out bearing, out distance);
            if (SkyIslandRewardCrate.TryFindCratePosition(root, marker.position, bearing,
                distance, groundMask, out spot)) return spot;
            RaycastHit hit;
            if (Physics.Raycast(marker.position + Vector3.up * 2f, Vector3.down, out hit, 4f, groundMask, QueryTriggerInteraction.Ignore))
                return hit.point;
            return marker.position;
        }

        /// <summary>在 <paramref name="spot"/> 垒一个灶台，生火冒烟；挂在 <paramref name="parent"/> 下，随灶火一起销毁。返回那股烟。</summary>
        internal static ParticleSystem Build(Transform parent, Vector3 spot, SkyIslandKit kit)
        {
            Transform stove = kit.Take("hearth", parent, parent.InverseTransformPoint(spot), Quaternion.identity).transform;
            Embers(stove);
            return Smoke(stove);
        }

        /// <summary>点起来的风晶灯：木架上托着一块亮着的风晶。</summary>
        internal static void Lamp(Transform parent, Vector3 spot, SkyIslandKit kit)
        {
            kit.Take("windlamp", parent, parent.InverseTransformPoint(spot), Quaternion.identity);
        }

        /// <summary>从火苗里蹿出来的火星：几颗、热亮、打着旋往上飘，没多高就灭了。</summary>
        private static void Embers(Transform stove)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Embers", stove, new Vector3(0f, 0.35f, 0f),
                BossRushFxKit.GetShapeMaterial(BossRushParticleShape.GlowDot, BossRushFxBlend.Additive, BossRushFxKit.GainHot), 16, true);
            if (ps == null) return;
            Aim(ps, 9f, 0.16f);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.46f, 0.14f, 1f), new Color(1f, 0.74f, 0.34f, 1f));
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 6f;
            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 1.1f;
            noise.scrollSpeed = 0.4f;
            Blow(ps, 0.6f);
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = BossRushFxKit.FadeGradient(Color.white, new Color(1f, 0.82f, 0.66f, 0.9f), new Color(0.8f, 0.24f, 0.10f, 0f), 0f);
            ps.Play();
        }

        /// <summary>灶火的烟：从火尖上接着往上飘，越高越淡越散，跟着风走。</summary>
        private static ParticleSystem Smoke(Transform stove)
        {
            ParticleSystem ps = BossRushFxKit.CreateEmitter("Smoke", stove, new Vector3(0f, 0.85f, 0f),
                BestiaryFxAtlas.MaterialOf(BestiaryFxTex.MistPuff, BossRushFxBlend.Alpha, BossRushFxKit.GainBright), 28, true);
            if (ps == null) return null;
            Aim(ps, 7f, 0.08f);
            ParticleSystem.MainModule main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.4f, 4.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 0.85f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.34f, 0.52f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = SmokeColor();
            main.prewarm = true;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 5f;
            ParticleSystem.RotationOverLifetimeModule roll = ps.rotationOverLifetime;
            roll.enabled = true;
            roll.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            Blow(ps, 1f);
            ParticleSystem.SizeOverLifetimeModule grow = ps.sizeOverLifetime;
            grow.enabled = true;
            grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 3.6f));
            Gradient gradient = new Gradient();
            // 刚离开火尖那一截还映着火光
            gradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.80f, 0.62f, 1f), 0f), new GradientColorKey(Color.white, 0.22f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.42f, 0.14f), new GradientAlphaKey(0.26f, 0.5f), new GradientAlphaKey(0f, 1f) });
            ParticleSystem.ColorOverLifetimeModule fade = ps.colorOverLifetime;
            fade.enabled = true;
            fade.color = gradient;
            ps.Play();
            return ps;
        }

        /// <summary>眼下这股烟该是什么颜色：白天是浅灰，夜里沉成暗蓝灰。</summary>
        internal static Color SmokeColor() { return SkyIslandGrain.Lit(SmokeAlbedo, 1f); }

        /// <summary>锥形往上发射。</summary>
        private static void Aim(ParticleSystem ps, float angle, float radius)
        {
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = angle;
            shape.radius = radius;
            shape.rotation = new Vector3(-90f, 0f, 0f);
        }

        private static void Blow(ParticleSystem ps, float share)
        {
            ParticleSystem.VelocityOverLifetimeModule drift = ps.velocityOverLifetime;
            drift.enabled = true;
            drift.space = ParticleSystemSimulationSpace.World;
            drift.x = new ParticleSystem.MinMaxCurve(Drift.x * share);
            drift.y = new ParticleSystem.MinMaxCurve(0f);
            drift.z = new ParticleSystem.MinMaxCurve(Drift.z * share);
        }

        /// <summary>给灶火的点光挂上闪烁（只挂灶火，风晶灯是稳的光）；烟的颜色也由它顺着天光改。</summary>
        internal static void Flicker(Light light, ParticleSystem smoke)
        {
            if (light == null || light.GetComponent<SkyIslandFireFlicker>() != null) return;
            light.gameObject.AddComponent<SkyIslandFireFlicker>().Bind(light, smoke);
        }
    }

    /// <summary>
    /// 灶火点光的闪烁（VB-27）：在当前基准强度上 ±1/6，7 Hz 与 3 Hz 两个正弦叠加，和跳动的火苗对得上。
    /// 基准强度由 `SkyIslandFieldcraft.UpdateFires` 在昼夜切换时写：检测到外部改写就改用新的基准，不和它抢。
    /// 只在主角 30 m 内闪（每 0.5 s 查一次距离）；远处写回基准就停，不进每帧热路径。游戏时间驱动，暂停时不动。
    /// </summary>
    internal sealed class SkyIslandFireFlicker : MonoBehaviour
    {
        private const float NearRadius = 30f;
        private const float Amplitude = 1f / 6f;

        private Light target;
        private ParticleSystem smoke;
        private float baseIntensity, lastWritten, seed, nextNearCheck;
        private bool near;

        internal void Bind(Light light, ParticleSystem plume)
        {
            target = light;
            smoke = plume;
            baseIntensity = light.intensity;
            lastWritten = light.intensity;
            seed = Random.Range(0f, 10f);
        }

        private void Update()
        {
            if (target == null) return;
            float now = Time.time;
            if (Mathf.Abs(target.intensity - lastWritten) > 0.0001f) baseIntensity = target.intensity;
            if (now >= nextNearCheck)
            {
                nextNearCheck = now + 0.5f;
                CharacterMainControl main = CharacterMainControl.Main;
                near = main != null && (main.transform.position - transform.position).sqrMagnitude <= NearRadius * NearRadius;
                if (near && smoke != null)
                {
                    ParticleSystem.MainModule plume = smoke.main;
                    plume.startColor = SkyIslandHearthFx.SmokeColor();
                }
            }
            float value = baseIntensity;
            if (near)
            {
                float t = now + seed;
                float wave = Mathf.Sin(t * 44f) * 0.6f + Mathf.Sin(t * 19.5f) * 0.4f;
                value = baseIntensity * (1f + Amplitude * wave);
            }
            if (Mathf.Abs(value - lastWritten) <= 0.0001f) return;
            target.intensity = value;
            lastWritten = value;
        }
    }
}
