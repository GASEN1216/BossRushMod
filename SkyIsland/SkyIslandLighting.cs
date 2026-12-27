using System;
using SodaCraft;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>独立场景光照 owner；自动跟随官方时钟，导览牌可暂时锁定四档光色。</summary>
    internal sealed class SkyIslandLighting : IDisposable
    {
        private const string Enabled = "_SkyIslandLightingEnabled";
        private const string Direction = "_SkyIslandSunDirection";
        private const string Sun = "_SkyIslandSunColor";
        private const string Ambient = "_SkyIslandAmbientColor";
        private const string Owner = "_SkyIslandLightingOwner";
        private float previousEnabled;
        private float previousOwner, ownerId;
        private Vector4 previousDirection, previousSun, previousAmbient;
        private bool acquired;
        private Light ownSun;
        private Umbra.UmbraProfile shadowProfile;
        private UniversalRenderPipelineAsset pipeline;
        private float previousReach, previousFade;
        private Light previousSceneSun;
        private bool previousSunEnabled;
        private Color previousSky, previousEquator, previousGround;
        private AmbientMode previousAmbientMode;
        private Scene scene;
        private GameObject volumeObject;
        private VolumeProfile profile, hazeProfile, tintProfile;
        private LightControl lightControl;
        private SunFogTD fog, fogTint;
        private Volume tintVolume;
        // 天晴了几成：晴天盖自己的雾色，转阴时慢慢让给官方的雨雾；后一个是上次写下去的
        private float clear, fogClear = -1f;
        private int presetIndex = -1;
        private int automaticIndex;
        // 上一次真正写下去的四个量，见 Tick() 的变化阈值。dirty 保证首次与切档时必写。
        private bool dirty = true;
        private Color appliedSun, appliedAmbient;
        private float appliedIntensity;
        private Quaternion appliedRotation;
        // 天阴了多少、雨正下得多大、地面湿了多少（都是 0–1）；进岛那一下直接到位，之后慢慢变
        private float gloom, rain, wet;
        private bool weathered;

        /// <summary>
        /// 写入阈值。取值都在感知阈以下：0.002 的颜色分量约合 8 位色的 0.5 级，
        /// 0.05° 的太阳角在最快的黄昏过渡里也不到一帧的变化量（实测约 0.0044°/帧 @60fps）。
        /// 目的只是把「锁定预设时结果恒定却每帧照写」和「自动档每帧写入不可见的增量」两种
        /// 无效写入去掉：`RenderSettings.ambient*Color` 在 Trilight 下每次赋值都会让 Unity
        /// 重算环境球，属于 AGENTS 4.12 说的每帧重工作。
        /// </summary>
        private const float ColorEpsilon = 0.002f;
        private const float IntensityEpsilon = 0.002f;
        private const float RotationEpsilonDegrees = 0.05f;

        // 与 Unity 作者预览共用的四档调色；只读取官方 GameClock，不改游戏时间。
        // 底色改为原版鸭科夫的暖琥珀后，奇幻感改由这里承担：环境光压暗并推冷、主光提亮并推暖，
        // 形成原版截图里那种「暖光 + 深冷阴影」的高对比；太阳高度角一并放低，让物体拉出长影出体积。
        // 环境光亮度约为旧值的 0.65 倍，主光强度约 1.2 倍，整体曝光基本持平而对比度显著提高。
        // 夜档把环境光压得最狠，是为了让灯笼、晶簇和月光蘑菇的自发光成为夜里的主角。
        // 2026-12-24 岛面改成真正受光：暮色与晨光太阳只有十几度高，平地只收到三成光，强度按落到地上的量补回来。
        private static readonly Preset[] Presets =
        {
            new Preset("晴昼", "Daylight", new Color(1.00f, 0.91f, 0.72f), new Color(0.24f, 0.30f, 0.40f), new Vector3(48, -35, 0), 2.15f),
            new Preset("暮色", "Dusk", new Color(1f, 0.56f, 0.28f), new Color(0.27f, 0.23f, 0.38f), new Vector3(19, -65, 0), 2.40f),
            new Preset("星夜", "Starlight", new Color(0.26f, 0.37f, 0.58f), new Color(0.09f, 0.13f, 0.24f), new Vector3(38, 135, 0), 0.42f),
            new Preset("晨光", "Morning", new Color(1.00f, 0.82f, 0.62f), new Color(0.26f, 0.33f, 0.45f), new Vector3(17, 60, 0), 2.30f)
        };

        /// <summary>
        /// 远处天色：云海低处、崖脚、远雾都化进这一色，夜里跟着沉下去。入参是写进着色器的日光色与天光色（不含强度）。
        /// </summary>
        internal static Color HazeColor(Vector4 sun, Vector4 sky)
        {
            float day = Mathf.Clamp01((0.2126f * sun.x + 0.7152f * sun.y + 0.0722f * sun.z - .25f) / .5f);
            // 夜里云海与崖下再压一截，岛面和灯火才是最亮的；只看天光有多暗，晨昏和阴天不动。系数与 SkyCloud.shader 里那句同改
            float night = Mathf.Clamp01((.245f - (0.2126f * sky.x + 0.7152f * sky.y + 0.0722f * sky.z)) * 10f);
            float dim = Mathf.Lerp(.25f, 1f, Mathf.Clamp01(day / .75f)) * Mathf.Lerp(1f, .42f, night);
            return new Color((sky.x * 1.7f + sun.x * .22f) * dim, (sky.y * 1.75f + sun.y * .24f) * dim, (sky.z * 1.75f + sun.z * .24f) * dim, 0f);
        }

        /// <summary>
        /// 远雾从镜头前多远开始、多远到顶（米）。岛面离镜头 40–54 m：官方户外那份 50 m 起雾、颜色发青，屏幕上半截总蒙着一层；
        /// 这里推到岛面之外，雾只落在崖下和云海上。
        /// </summary>
        private static readonly Vector2 FogRange = new Vector2(62f, 190f);
        /// <summary>阴雨、风暴天：官方那份 41–72 m 就到顶，云海整片成了一块平色。雾色照用官方的，只把到顶的距离推远，岛面上仍留一层薄雾。</summary>
        private static readonly Vector2 WetFogRange = new Vector2(46f, 170f);
        /// <summary>远雾那份配置的优先级：官方关卡底雾 0–4，受击 10，头目光环 99。</summary>
        private const float HazePriority = 5f;

        /// <summary>
        /// 影子画到镜头前多远（米），最后多大一截淡出。官方按画质给 70–90 米，而镜头里同一层地面最远只有 57 米：
        /// 收到刚好盖住，同一张影子图摊在更小的一块地上，边缘更细，每帧还少画三成投影件。
        /// </summary>
        internal const float ShadowReach = 66f, ShadowFade = 0.05f;

        // 阴雨天：云挡掉一截日头，影子发虚，天光变灰、变匀。数是同一批机位晴雨对着拍定的，压到底也看得清敌人
        private const float GloomSun = 0.52f, GloomShade = 0.62f, GloomSky = 1.34f, GloomGray = 0.45f;
        /// <summary>天色转阴转晴、地面淋湿、晾干各要多少秒。官方的雨从起到停也是几秒的过渡。</summary>
        private const float GloomSeconds = 7f, SoakSeconds = 16f, DrySeconds = 45f;

        /// <summary>这种天气天阴多少、雨多大。</summary>
        internal static void Overcast(Duckov.Weathers.Weather weather, out float cover, out float fall)
        {
            switch (weather)
            {
                case Duckov.Weathers.Weather.Rainy: cover = .85f; fall = .75f; break;
                case Duckov.Weathers.Weather.Stormy_I: cover = .92f; fall = .85f; break;
                case Duckov.Weathers.Weather.Stormy_II: cover = 1f; fall = 1f; break;
                case Duckov.Weathers.Weather.Snow: cover = .6f; fall = 0f; break;
                default: cover = 0f; fall = 0f; break;
            }
        }

        private void TickWeather()
        {
            float cover, fall;
            Overcast(OfficialWeather(), out cover, out fall);
            float soaked = fall > 0f ? 1f : 0f, pace = weathered ? Time.deltaTime : float.MaxValue;
            weathered = true;
            gloom = Mathf.MoveTowards(gloom, cover, pace / GloomSeconds);
            rain = Mathf.MoveTowards(rain, fall, pace / GloomSeconds);
            wet = Mathf.MoveTowards(wet, soaked, pace / (soaked > wet ? SoakSeconds : DrySeconds));
            clear = Mathf.MoveTowards(clear, ClearSky() ? 1f : 0f, pace / GloomSeconds);
        }

        /// <summary>岛面着色器读的天气：x 地面湿了多少，y 雨正下得多大，z 日头被云挡掉多少。</summary>
        internal Vector4 Rain { get { return new Vector4(wet, rain, 1f - Mathf.Lerp(1f, GloomSun, gloom), 0f); } }

        /// <summary>晴天、多云用岛上的雾色；阴雨、风暴的颜色是官方天气的一部分，不盖。跟着天色几秒里让过去，一帧换掉会看见雾跳出来。</summary>
        private void DressFog()
        {
            if (fog == null || clear == fogClear) return;
            fogClear = clear;
            fog.clipPlanes.Override(Vector2.Lerp(WetFogRange, FogRange, clear));
            tintVolume.weight = clear;
        }

        private static bool ClearSky()
        {
            Duckov.Weathers.Weather weather = OfficialWeather();
            return weather == Duckov.Weathers.Weather.Sunny || weather == Duckov.Weathers.Weather.Cloudy;
        }

        private static Duckov.Weathers.Weather OfficialWeather()
        {
            TimeOfDayController controller = TimeOfDayController.Instance;
            return controller == null ? Duckov.Weathers.Weather.Sunny : controller.CurrentWeather;
        }

        /// <summary>最近一次写下去的日光色（路灯的昼夜系数按它算，与着色器自发光的压暗同一口径）。</summary>
        internal Color AppliedSun { get { return appliedSun; } }

        internal string PresetName
        {
            get { return presetIndex < 0 ? L10n.T("自动 · ", "Auto · ") + Presets[automaticIndex].Name : Presets[presetIndex].Name; }
        }

        /// <summary>
        /// 导览牌「换一种天色」之后给玩家的回话（2026-09-24 UI 共识对照审查 B-33，owner 定：对玩家开放）。
        /// 说白话、不叫 preset，并说清只换景色、不拨时间（判夜照旧读官方时钟）；转回自动档时说「跟着时间走」。
        /// </summary>
        internal string PlayerCaption
        {
            get
            {
                return presetIndex < 0
                    ? L10n.T("群岛天色：跟着时间走（现在是", "Island sky: following the clock (now ") + Presets[automaticIndex].Name + L10n.T("）", ")")
                    : L10n.T("群岛天色：", "Island sky: ") + Presets[presetIndex].Name +
                        L10n.T("（只换景色，时间照常走；再看一次换下一种）", " (just the view; the clock keeps running. Look again for the next one)");
            }
        }

        internal void Apply(GameObject root)
        {
            if (acquired) throw new InvalidOperationException("天空岛光照租约已经启用");
            if (root == null || !root.scene.isLoaded || SceneManager.GetActiveScene().handle != root.scene.handle)
                throw new InvalidOperationException("天空岛光照必须在自己的活动 Scene 创建");
            scene = root.scene;
            previousEnabled = Shader.GetGlobalFloat(Enabled);
            previousOwner = Shader.GetGlobalFloat(Owner);
            previousDirection = Shader.GetGlobalVector(Direction);
            previousSun = Shader.GetGlobalVector(Sun);
            previousAmbient = Shader.GetGlobalVector(Ambient);
            previousSceneSun = RenderSettings.sun;
            previousSunEnabled = previousSceneSun != null && previousSceneSun.enabled;
            previousSky = RenderSettings.ambientSkyColor;
            previousEquator = RenderSettings.ambientEquatorColor;
            previousGround = RenderSettings.ambientGroundColor;
            previousAmbientMode = RenderSettings.ambientMode;
            acquired = true;
            GameObject sunObject = new GameObject("SkyIslandDaylightSun");
            // 柔影组件一启用就向管线登记：先停用，配好再亮
            sunObject.SetActive(false);
            sunObject.transform.SetParent(root.transform, false);
            ownSun = sunObject.AddComponent<Light>();
            ownSun.type = LightType.Directional;
            ownSun.shadows = LightShadows.Soft;
            shadowProfile = RaidOfficialLighting.AddOfficialShadows(sunObject);
            sunObject.SetActive(true);
            ownerId = ownSun.GetInstanceID();
            Shader.SetGlobalFloat(Owner, ownerId);
            RenderSettings.sun = ownSun;
            if (previousSceneSun != null && previousSceneSun.gameObject.scene.handle == scene.handle)
                previousSceneSun.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            volumeObject = new GameObject("SkyIslandDaylightVolume");
            volumeObject.transform.SetParent(root.transform, false);
            Camera camera = GameCamera.Instance == null ? null : GameCamera.Instance.renderCamera;
            if (camera == null) throw new InvalidOperationException("天空岛相机未初始化");
            UniversalAdditionalCameraData cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            int mask = cameraData == null ? 1 : cameraData.volumeLayerMask.value;
            for (int layer = 0; layer < 32; layer++)
                if ((mask & (1 << layer)) != 0) { volumeObject.layer = layer; break; }
            Volume volume = volumeObject.AddComponent<Volume>();
            float priority = 1;
            foreach (Volume existing in UnityEngine.Object.FindObjectsOfType<Volume>())
                if (existing != volume && existing.priority >= priority) priority = existing.priority + 1;
            volume.priority = priority;
            volume.isGlobal = true;
            volume.weight = 1;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            lightControl = profile.Add<LightControl>(false);
            lightControl.enable.Override(true);
            lightControl.SodaLightTint.Override(Color.white);
            // 远雾单独一份、优先级放低：只盖过官方的全局底雾，头目身上那圈染色的雾和受击画面照旧压在它上面
            GameObject hazeObject = new GameObject("SkyIslandHazeVolume") { layer = volumeObject.layer };
            hazeObject.transform.SetParent(volumeObject.transform, false);
            Volume haze = hazeObject.AddComponent<Volume>();
            haze.priority = HazePriority;
            haze.isGlobal = true;
            haze.weight = 1;
            hazeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            haze.sharedProfile = hazeProfile;
            fog = hazeProfile.Add<SunFogTD>(false);
            fog.enable.Override(true);
            // 雾色另放一份：盖几成跟着天晴走，雾从多远起一直归上面那份
            tintVolume = hazeObject.AddComponent<Volume>();
            tintVolume.priority = HazePriority;
            tintVolume.isGlobal = true;
            tintProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            tintVolume.sharedProfile = tintProfile;
            fogTint = tintProfile.Add<SunFogTD>(false);
            fogTint.sunAlphaGain.Override(0f);
            Tick();
        }

        internal void CyclePreset()
        {
            if (!acquired || ownSun == null || lightControl == null)
                throw new InvalidOperationException("天空岛光照尚未就绪");
            presetIndex++;
            if (presetIndex >= Presets.Length) presetIndex = -1;
            // 切档必须落地：新档与当前值可能相差不到阈值（例如自动档正好停在该预设上）。
            dirty = true;
            Tick();
        }

        /// <summary>
        /// 官方每次载入关卡、玩家每次改画质都会重写影子距离，所以每帧看一眼；画质里关了影子时是 0，不碰。
        /// 距离被重写就说明画质刚定过，柔影那份副本也跟一次。
        /// </summary>
        private void TrimShadows()
        {
            var current = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (current == null || current.shadowDistance <= ShadowReach) return;
            if (pipeline != current)
            {
                RestoreShadows();
                pipeline = current;
                previousFade = current.cascadeBorder;
            }
            previousReach = current.shadowDistance;
            current.shadowDistance = ShadowReach;
            current.cascadeBorder = ShadowFade;
            RaidOfficialLighting.FollowOfficialShadows(shadowProfile);
        }

        /// <summary>管线资产是全局的：离岛把距离和淡出还给别的图。中途被官方改过的距离以官方为准。</summary>
        private void RestoreShadows()
        {
            if (pipeline == null) return;
            if (pipeline.shadowDistance == ShadowReach) pipeline.shadowDistance = previousReach;
            pipeline.cascadeBorder = previousFade;
            pipeline = null;
        }

        internal void Tick()
        {
            if (!acquired || ownSun == null || lightControl == null || !scene.isLoaded ||
                SceneManager.GetActiveScene().handle != scene.handle || Shader.GetGlobalFloat(Owner) != ownerId) return;
            TrimShadows();
            int from, to; float blend;
            ResolveTimeBlend(ClockHours(), out from, out to, out blend);
            automaticIndex = blend < .5f ? from : to;
            if (presetIndex >= 0) { from = to = presetIndex; blend = 0; }
            Preset first = Presets[from], second = Presets[to];
            Color sun = Color.Lerp(first.SunColor, second.SunColor, blend);
            Color ambient = Color.Lerp(first.AmbientColor, second.AmbientColor, blend);
            float intensity = Mathf.Lerp(first.Intensity, second.Intensity, blend);
            Quaternion rotation = Quaternion.Slerp(Quaternion.Euler(first.Rotation), Quaternion.Euler(second.Rotation), blend);
            TickWeather();
            // 只压日光强度、不动日光色：判昼夜、路灯亮灭都按日光色算。夜里云只遮月亮，不把天提亮
            intensity *= Mathf.Lerp(1f, GloomSun, gloom);
            ambient = Overcast(ambient, gloom * Mathf.Clamp01((0.2126f * sun.r + 0.7152f * sun.g + 0.0722f * sun.b - .25f) / .5f));
            DressFog();
            // 值没有可见变化就不写：锁定预设时这四个量恒定，自动档每帧的增量也远在感知阈之下。
            if (!dirty && Similar(sun, appliedSun) && Similar(ambient, appliedAmbient) &&
                Mathf.Abs(intensity - appliedIntensity) < IntensityEpsilon &&
                Quaternion.Angle(rotation, appliedRotation) < RotationEpsilonDegrees) return;
            dirty = false;
            appliedSun = sun;
            appliedAmbient = ambient;
            appliedIntensity = intensity;
            appliedRotation = rotation;
            Color stored = Stored(sun), equator = Stored(ambient), sky = Stored(ScaleRgb(ambient, 1.25f)), ground = Stored(ScaleRgb(ambient, .65f));
            ownSun.color = stored;
            ownSun.intensity = intensity;
            ownSun.shadowStrength = Mathf.Lerp(1f, GloomShade, gloom);
            ownSun.transform.rotation = rotation;
            lightControl.sunColor.Override(stored);
            lightControl.sunIntensity.Override(intensity);
            lightControl.sunRotation.Override(rotation.eulerAngles);
            lightControl.skyColor.Override(sky);
            lightControl.equatorColor.Override(equator);
            lightControl.groundColor.Override(ground);
            if (fog != null)
            {
                Color haze = HazeColor(sun, ambient);
                // 雾色由官方组件用 SetGlobalColor 原样写进着色器，不转色彩空间：给线性值
                fogTint.fogColor.Override(haze);
                fogTint.sunColor.Override(new Color(haze.r * 1.15f + sun.r * .12f, haze.g * 1.05f + sun.g * .10f, haze.b + sun.b * .06f, 0f));
            }
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            // 专用材质与官方角色/真实阴影共用同一方向和调色，避免夜色只覆盖场景材质。
            Vector3 toSun = -ownSun.transform.forward;
            Shader.SetGlobalFloat(Enabled, 1f);
            Shader.SetGlobalVector(Direction, new Vector4(toSun.x, toSun.y, toSun.z, 0));
            Shader.SetGlobalVector(Sun, sun);
            Shader.SetGlobalVector(Ambient, ambient);
        }

        /// <summary>
        /// 本 Mod 读到的钟点，光照、夜风、云蚋共用（判夜的唯一口径在 <see cref="SkyIslandNight"/>）。官方 `GameClock` 没有实例时
        /// `TimeOfDay` 恒为 00:00（反编译源 `GameClock.cs` 的 `SecondsOfDay`），照读会把整趟判成夜里：这里返回 NaN——不算夜里、光照回退晴昼。
        /// Dev 构建的「强制夜里」也只改这里读出来的数，不拨官方时钟（时钟随存档保存）。
        /// </summary>
        internal static double ClockHours()
        {
            bool available = GameClock.Instance != null;
            return SkyIslandNight.EffectiveHours(available, available ? GameClock.TimeOfDay.TotalHours : double.NaN);
        }

        /// <summary>
        /// 官方时钟的倍速（<c>GameClock.clockTimeScale</c>，默认 60：一现实秒走 60 游戏秒）。和 <see cref="ClockHours"/> 并排放，
        /// 让「读官方时钟」仍然只有这一个文件。没有实例或读出非正数时回落 <see cref="SkyIslandNight.DefaultClockScale"/>。
        /// 只有「今晚还剩多久」（<see cref="SkyIslandNight.RealSecondsUntilDawn"/>）用得到它——判夜本身不看倍速。
        /// </summary>
        internal static double ClockScale()
        {
            GameClock clock = GameClock.Instance;
            if (clock == null) return SkyIslandNight.DefaultClockScale;
            double scale = clock.clockTimeScale;
            return scale > 0.0 && !double.IsNaN(scale) && !double.IsInfinity(scale) ? scale : SkyIslandNight.DefaultClockScale;
        }

        /// <summary>复用地图工灯的昼夜渐变；只返回灯具调度系数，官方太阳与天气 Volume 由原版更新。</summary>
        internal static float StreetLampNightFactor(double hours)
        {
            ResolveTimeBlend(hours, out int from, out int to, out float blend);
            Color tint = Color.Lerp(Presets[from].SunColor, Presets[to].SunColor, blend);
            return SkyIslandStreetLampRules.NightFactor(tint.r, tint.g, tint.b);
        }

        // 0–6 星夜；6–7 晨光；7–10 晴昼；10–16 晴昼恒定；16–18 晴昼→暮色；18–22 暮色→星夜；22–24 星夜。
        // 星夜整档的起止取 SkyIslandNight（与夜风、云蚋同一份），与官方 TimeOfDayController 运行时的 morningStart=6 / nightStart=22 同相。
        // 以连续小时和 SmoothStep 插值，午夜仍在同一星夜档，不产生跳变。
        internal static void ResolveTimeBlend(double hours, out int from, out int to, out float blend)
        {
            if (double.IsNaN(hours) || double.IsInfinity(hours)) hours = 12;
            hours = (hours % 24 + 24) % 24;
            double start, end;
            if (SkyIslandNight.IsNight(hours)) { from = to = 2; start = 0; end = 24; }
            else if (hours < 7) { from = 2; to = 3; start = SkyIslandNight.EndHour; end = 7; }
            else if (hours < 10) { from = 3; to = 0; start = 7; end = 10; }
            else if (hours < 16) { from = to = 0; start = 10; end = 16; }
            else if (hours < 18) { from = 0; to = 1; start = 16; end = 18; }
            else { from = 1; to = 2; start = 18; end = SkyIslandNight.StartHour; }
            float t = (float)((hours - start) / (end - start));
            blend = from == to ? 0 : t * t * (3 - 2 * t);
        }

        /// <summary>
        /// 四档预设的颜色是线性的，岛面着色器直接拿来乘；官方灯光与环境光的颜色字段按 sRGB 存，进管线前还要再转一次线性。
        /// 不先反着转一道，晴昼的日光会偏黄、暮色发血红、星夜发黑。
        /// </summary>
        private static Color Stored(Color linear) { return linear.gamma; }

        /// <summary>云盖住天以后的天光：往灰里走，满天都亮一点。</summary>
        internal static Color Overcast(Color sky, float amount)
        {
            float gray = (0.2126f * sky.r + 0.7152f * sky.g + 0.0722f * sky.b) * GloomGray, keep = 1f - GloomGray;
            Color cloudy = new Color((sky.r * keep + gray * .94f) * GloomSky, (sky.g * keep + gray) * GloomSky, (sky.b * keep + gray * 1.10f) * GloomSky, sky.a);
            return Color.Lerp(sky, cloudy, amount);
        }

        private static Color ScaleRgb(Color color, float scale)
        {
            return new Color(color.r * scale, color.g * scale, color.b * scale, color.a);
        }

        /// <summary>纯逻辑：两种颜色是否已经没有可见差别。隔离回归可直接钉住阈值语义。</summary>
        internal static bool Similar(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < ColorEpsilon && Mathf.Abs(a.g - b.g) < ColorEpsilon &&
                Mathf.Abs(a.b - b.b) < ColorEpsilon;
        }

        private struct Preset
        {
            private readonly string chinese, english;
            internal readonly Color SunColor, AmbientColor;
            internal readonly Vector3 Rotation;
            internal readonly float Intensity;
            internal string Name { get { return L10n.T(chinese, english); } }

            internal Preset(string chinese, string english, Color sun, Color ambient, Vector3 rotation, float intensity)
            {
                this.chinese = chinese;
                this.english = english;
                SunColor = sun;
                AmbientColor = ambient;
                Rotation = rotation;
                Intensity = intensity;
            }
        }

        public void Dispose()
        {
            if (!acquired) return;
            acquired = false;
            RestoreShadows();
            bool sameScene = scene.isLoaded && SceneManager.GetActiveScene().handle == scene.handle;
            bool ownsShader = Shader.GetGlobalFloat(Owner) == ownerId;
            if (volumeObject != null) { volumeObject.SetActive(false); UnityEngine.Object.Destroy(volumeObject); }
            foreach (VolumeProfile owned in new[] { profile, hazeProfile, tintProfile })
            {
                if (owned == null) continue;
                foreach (VolumeComponent component in owned.components) if (component != null) UnityEngine.Object.Destroy(component);
                UnityEngine.Object.Destroy(owned);
            }
            if (sameScene && ownsShader)
            {
                if (RenderSettings.sun == ownSun) RenderSettings.sun = previousSceneSun;
                if (previousSceneSun != null && previousSceneSun.gameObject.scene.handle == scene.handle)
                    previousSceneSun.enabled = previousSunEnabled;
                RenderSettings.ambientMode = previousAmbientMode;
                RenderSettings.ambientSkyColor = previousSky;
                RenderSettings.ambientEquatorColor = previousEquator;
                RenderSettings.ambientGroundColor = previousGround;
            }
            if (ownSun != null) { ownSun.enabled = false; UnityEngine.Object.Destroy(ownSun.gameObject); }
            if (shadowProfile != null) UnityEngine.Object.Destroy(shadowProfile);
            shadowProfile = null;
            if (ownsShader)
            {
                Shader.SetGlobalFloat(Owner, previousOwner);
                Shader.SetGlobalFloat(Enabled, previousEnabled);
                Shader.SetGlobalVector(Direction, previousDirection);
                Shader.SetGlobalVector(Sun, previousSun);
                Shader.SetGlobalVector(Ambient, previousAmbient);
            }
            ownSun = null;
            lightControl = null;
            fog = fogTint = null;
            tintVolume = null;
            fogClear = -1f;
            volumeObject = null;
            profile = hazeProfile = tintProfile = null;
        }
    }
}
