using System;
using System.Collections.Generic;
using SodaCraft;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace BossRush
{
    /// <summary>一块独立场地的日照与环境色。默认值是石堡前哨的白天；地底百兽厅用自己的一组。</summary>
    internal sealed class ArenaLightLook
    {
        internal Color Sun = new Color(1f, 0.94f, 0.82f);
        internal float SunIntensity = 1.8f;
        internal Vector3 SunAngles = new Vector3(55, -35, 0);
        internal Color Sky = new Color(0.85f, 0.92f, 1f);
        internal Color Equator = new Color(0.65f, 0.70f, 0.76f);
        internal Color Ground = new Color(0.42f, 0.40f, 0.36f);
        /// <summary>不要基地自己的那层偏黄调色和重暗角。</summary>
        internal bool Clean;
        internal float Exposure;
    }

    /// <summary>通过官方 LightControl 调日照，租约结束撤销 Volume 并返还灯光状态。</summary>
    internal sealed class ArenaPrototypeLighting : IDisposable
    {
        private GameObject volumeObject;
        private VolumeProfile profile;
        private LightControl control;
        private ColorAdjustments grading;
        private Light sun;
        private Light ownSun;
        private Scene entryScene;
        private bool sunEnabled;
        private Color sunColor;
        private float sunIntensity;
        private Quaternion sunRotation;
        private Color sky, equator, ground;
        private AmbientMode ambientMode;
        private bool acquired;
        private readonly List<GameObject> lamps = new List<GameObject>();
        private SodaPointLight lampSource;

        internal void Apply(GameObject root, ArenaLightLook look = null)
        {
            if (look == null) look = new ArenaLightLook();
            sun = RenderSettings.sun;
            entryScene = SceneManager.GetActiveScene();
            if (sun != null)
            {
                sunEnabled = sun.enabled;
                sunColor = sun.color;
                sunIntensity = sun.intensity;
                sunRotation = sun.transform.rotation;
            }
            sky = RenderSettings.ambientSkyColor;
            equator = RenderSettings.ambientEquatorColor;
            ground = RenderSettings.ambientGroundColor;
            ambientMode = RenderSettings.ambientMode;
            acquired = true;
            // 基地可能没有活动日照；本次自建主光源由 RenderSettings.sun 显式选择。
            GameObject sunObject = new GameObject("ArenaDaylightSun");
            sunObject.transform.SetParent(root.transform, false);
            ownSun = sunObject.AddComponent<Light>();
            ownSun.type = LightType.Directional;
            ownSun.color = look.Sun;
            ownSun.intensity = look.SunIntensity;
            ownSun.shadows = LightShadows.Soft;
            ownSun.transform.rotation = Quaternion.Euler(look.SunAngles);
            RenderSettings.sun = ownSun;
            if (sun != null) sun.enabled = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            volumeObject = new GameObject("ArenaDaylightVolume");
            volumeObject.transform.SetParent(root.transform, false);
            Volume volume = volumeObject.AddComponent<Volume>();
            // 使用摄像机已接收的官方 Volume 层，不假定作者工程的 Layer 编号。
            Camera camera = GameCamera.Instance.renderCamera;
            UniversalAdditionalCameraData cameraData = camera.GetComponent<UniversalAdditionalCameraData>();
            int mask = cameraData == null ? 1 : cameraData.volumeLayerMask.value;
            for (int i = 0; i < 32; i++) if ((mask & (1 << i)) != 0) { volumeObject.layer = i; break; }
            float priority = 0;
            foreach (Volume existing in UnityEngine.Object.FindObjectsOfType<Volume>())
                if (existing != volume && existing.priority >= priority) priority = existing.priority + 1;
            volume.priority = priority;
            volume.isGlobal = true;
            volume.weight = 1;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            volume.sharedProfile = profile;
            control = profile.Add<LightControl>(false);
            control.enable.Override(true);
            control.SodaLightTint.Override(Color.white);
            if (look.Clean)
            {
                // 地下展厅的空气由场景自己着色，远端肋骨也应保留轮廓。退场时整个 Volume 一并回收。
                SunFogTD fog = profile.Add<SunFogTD>(false);
                fog.enable.Override(false);
                fog.clipPlanes.Override(new Vector2(450f, 650f));
                profile.Add<ColorLookup>(false).contribution.Override(0f);
                ShadowsMidtonesHighlights tone = profile.Add<ShadowsMidtonesHighlights>(false);
                tone.shadows.Override(new Vector4(1f, 1f, 1f, 0f));
                tone.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
                tone.highlights.Override(new Vector4(1f, 0.98f, 0.95f, 0f));
                profile.Add<Vignette>(false).intensity.Override(0.12f);
                grading = profile.Add<ColorAdjustments>(false);
                grading.contrast.Override(4f);
                grading.saturation.Override(5f);
                Bloom bloom = profile.Add<Bloom>(false);
                bloom.threshold.Override(0.86f);
                bloom.intensity.Override(0.42f);
                bloom.scatter.Override(0.65f);
            }
            Look(look);
            foreach (Transform marker in root.GetComponentsInChildren<Transform>(true))
                if (marker.name.StartsWith("Lamp", StringComparison.Ordinal) && marker.name != "LampFixture")
                    AddLamp(root.transform, marker.position + Vector3.up * 2, new Vector3(14, 8, 14), new Color(1.8f, 1.2f, 0.55f));
            Debug.Log("[ArenaPrototype] LIGHTING_READY sun=" + ownSun.name + " priority=" + priority + " rooms=" + lamps.Count);
        }

        /// <summary>换天色。百兽厅每帧往当前生态的颜色靠。</summary>
        internal void Look(ArenaLightLook look)
        {
            if (grading != null) grading.postExposure.Override(look.Exposure);
            control.skyColor.Override(look.Sky);
            control.equatorColor.Override(look.Equator);
            control.groundColor.Override(look.Ground);
            control.sunColor.Override(look.Sun);
            control.sunIntensity.Override(look.SunIntensity);
            control.sunRotation.Override(look.SunAngles);
            ownSun.color = look.Sun;
            ownSun.intensity = look.SunIntensity;
        }

        /// <summary>一盏灯：复用游戏现有的体积灯材质与网格，复制对象只含渲染器。随 Dispose 一起回收。</summary>
        internal GameObject AddLamp(Transform root, Vector3 position, Vector3 scale, Color color)
        {
            if (lampSource == null)
                foreach (SodaPointLight candidate in Resources.FindObjectsOfTypeAll<SodaPointLight>())
                    if (candidate.GetComponent<Renderer>() != null && candidate.GetComponent<MeshFilter>() != null)
                    { lampSource = candidate; break; }
            if (lampSource == null) throw new InvalidOperationException("基地缺少可复用的 SodaPointLight 网格灯");
            GameObject lamp = new GameObject("OutpostRoomLight");
            lamps.Add(lamp);
            lamp.transform.SetParent(root, false);
            lamp.transform.position = position;
            // 网格灯只在官方灯光层上起作用；样板物体不一定在这一层（有的挂在角色身上）。
            lamp.layer = LayerMask.NameToLayer("SodaLight");
            lamp.AddComponent<MeshFilter>().sharedMesh = lampSource.GetComponent<MeshFilter>().sharedMesh;
            MeshRenderer renderer = lamp.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = lampSource.GetComponent<Renderer>().sharedMaterials;
            lamp.transform.localScale = scale;
            TintLamp(lamp, color);
            return lamp;
        }

        internal static void TintLamp(GameObject lamp, Color color)
        {
            MeshRenderer renderer = lamp == null ? null : lamp.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            block.SetColor("_LightColor", color);
            block.SetFloat("_FallOff", 1.5f);
            block.SetFloat("_Hardness", 0.25f);
            block.SetFloat("_EnviromentTintOn", 0);
            renderer.SetPropertyBlock(block);
        }

        public void Dispose()
        {
            if (!acquired) return;
            acquired = false;
            if (volumeObject != null) { volumeObject.SetActive(false); UnityEngine.Object.Destroy(volumeObject); }
            if (profile != null)
            {
                foreach (VolumeComponent component in profile.components) if (component != null) UnityEngine.Object.Destroy(component);
                UnityEngine.Object.Destroy(profile);
            }
            foreach (GameObject lamp in lamps) if (lamp != null) UnityEngine.Object.Destroy(lamp);
            lamps.Clear();
            if (ownSun != null)
            {
                ownSun.enabled = false;
                if (RenderSettings.sun == ownSun) RenderSettings.sun = sun;
                UnityEngine.Object.Destroy(ownSun.gameObject);
            }
            if (sun != null)
            {
                sun.enabled = sunEnabled;
                sun.color = sunColor;
                sun.intensity = sunIntensity;
                sun.transform.rotation = sunRotation;
            }
            if (entryScene.isLoaded && SceneManager.GetActiveScene().handle == entryScene.handle)
            {
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
            }
        }
    }
}
