using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BossRush
{
    /// <summary>
    /// 一场切图幕布的现场：搭在官方纯黑幕布场景里，随它卸载一起销毁。
    /// 远景是摄像机空间里最远的一张画，3D 小景来自幕布包的预制体，鸭子是玩家模型的静态副本（只留骨骼、网格与动画器）。
    /// 画面按过场镜头做：主光跟画里的太阳、补光从镜头侧、自带后期（泛光、暗角、调色、抗锯齿）；
    /// 动作只有慢推镜、远景轻移和字的缓入，慢而沉，不回弹。
    /// </summary>
    internal sealed class BossRushCurtainStage : MonoBehaviour
    {
        // 预制体约定（作者工程 BossRushCurtainBuilder 生成）：Camera / Sun / DuckSpot 三个子物体，缺哪个就用下面的默认。
        private const string CameraName = "Camera";
        private const string SunName = "Sun";
        private const string DuckSpotName = "DuckSpot";
        private const float TextLeft = 150f;

        private static readonly int HurtValueId = Shader.PropertyToID("_HurtValue");
        private static readonly Color Cream = new Color(0.98f, 0.94f, 0.85f, 1f);
        private static readonly Color Vermilion = new Color(0.70f, 0.15f, 0.10f, 1f);

        private Camera stageCamera;
        private Vector3 cameraStart;
        private RawImage backdropImage;
        private BossRushCurtainVariant variant;
        private float startedAt;
        private bool lightingApplied;
        private Look look;
        private Light stageSun;
        private VolumeProfile profile;

        // 字的几段缓入：地名、大字、细线、小字、朱印，各自有起点和时长。
        private CanvasGroup placeGroup, titleGroup, smallGroup, sealGroup;
        private RectTransform placeRect, titleRect, smallRect, sealRect, ruleRect;
        private Vector2 placeHome, titleHome, smallHome;
        private float ruleWidth;

        // 小景着色器（天空岛 / 潮闸镇 / 末班编组站）只认自己那组光照全局量。只在幕布相机渲染的那一刻换成小景的值、
        // 渲染完立即换回：离场的地图会话在幕布期间照样写它的光（每帧 Tick、退场清零），两边互不覆盖，也不会漏还。
        private bool lightingHeld, lightingSwapped;
        /// <summary>幕布借用的着色器全局量：小景要的值，和本次渲染前别人写下的值（渲染完还回去）。</summary>
        private struct HeldGlobal { public int Id; public bool IsVector; public Vector4 Outside, Written; }
        private readonly List<HeldGlobal> held = new List<HeldGlobal>();

        private Texture2D shade, sealTexture, moteTexture;
        private RectTransform motesRoot;
        private RawImage[] motes;
        private Vector4[] moteSeeds; // x、y 起点（0~1），速度，闪烁相位
        private float[] moteSizes;
        private Material titleMaterial, smallMaterial, placeMaterial;

        /// <summary>每种结局一套光与色。方向是相对镜头的（俯角, 偏航）：偏航 180 附近是从画里迎着镜头照过来。</summary>
        private struct Look
        {
            public Vector2 KeyAngles, FillAngles;
            public Color KeyColor, FillColor, Ambient, DioramaAmbient, BackdropTint, ColorFilter;
            public float KeyIntensity, FillIntensity, Bloom, BloomThreshold, Vignette, Contrast, Saturation;
            /// <summary>小景自研着色器的昼夜系数（0 白天 … 1 夜里，窗户与灯箱随它亮）。</summary>
            public float Night;
            /// <summary>小景淋湿几分（潮闸镇着色器的雨量，木板变深、映出天光）；别的小景着色器没有这个量。</summary>
            public float Wet;
        }

        /// <summary>
        /// 每个主题按自己那两张画配光：方向沿用出发 / 归来的约定（出发主光在画面左上远处，归来在右侧低处），
        /// 色温和明暗跟着画走。倒下统一用压暗推冷的一套。
        /// </summary>
        private static Look LookOf(BossRushCurtainTheme theme, BossRushCurtainVariant variant)
        {
            Look look = LookOf(variant);
            if (variant == BossRushCurtainVariant.Fallen)
            {
                if (theme == BossRushCurtainTheme.Tidegate) look.Wet = 0.8f;
                if (theme == BossRushCurtainTheme.Myriad)
                {
                    // 合门画已经是蓝调，保留左边仅剩的那扇暖窗。
                    look.BackdropTint = Color.white;
                    look.Saturation = -7f;
                    look.Vignette = .26f;
                    look.KeyAngles = new Vector2(16f, 145f);
                    look.KeyColor = new Color(.98f, .70f, .5f);
                }
                return look;
            }
            bool go = variant == BossRushCurtainVariant.Go;
            switch (theme)
            {
                case BossRushCurtainTheme.Tidegate:
                    if (go)
                    {
                        // 退潮的清晨薄雾：光软、偏中性，阴影淡。
                        look.KeyColor = new Color(1f, 0.93f, 0.82f); look.KeyIntensity = 1.25f;
                        look.FillColor = new Color(0.90f, 0.94f, 0.98f); look.FillIntensity = 0.55f;
                        look.Ambient = new Color(0.58f, 0.60f, 0.62f); look.DioramaAmbient = new Color(0.54f, 0.56f, 0.58f);
                        look.Contrast = 5f; look.Saturation = 0f; look.Bloom = 0.55f;
                        look.Wet = 0.25f;
                    }
                    else
                    {
                        // 雨后傍晚：天压得低，夕阳的暖光只剩一线。
                        look.KeyColor = new Color(1f, 0.68f, 0.44f); look.KeyIntensity = 1.4f;
                        look.FillColor = new Color(0.88f, 0.80f, 0.78f); look.FillIntensity = 0.45f;
                        look.Ambient = new Color(0.46f, 0.42f, 0.42f); look.DioramaAmbient = new Color(0.43f, 0.39f, 0.40f);
                        look.Night = 0.35f;
                        look.Wet = 1f;
                    }
                    return look;
                case BossRushCurtainTheme.Myriad:
                    // 晨光顺着左侧回廊铺过来，归来时青灯在右脸上留一层冷补光。
                    look.KeyColor = go ? new Color(1f, .79f, .55f) : new Color(1f, .55f, .36f);
                    look.KeyIntensity = go ? 1.32f : 1.15f;
                    look.FillColor = go ? new Color(.94f, .86f, .8f) : new Color(.58f, .84f, .8f);
                    look.FillIntensity = go ? .48f : .34f;
                    look.Contrast = go ? 4f : 6f;
                    look.Saturation = 0f;
                    look.Bloom = go ? .34f : .46f;
                    return look;
                case BossRushCurtainTheme.Moonwatch:
                    // 去程河谷朝雾，返程井口天光。倒下沿用公共冷光。
                    look.KeyColor = go ? new Color(1, .83f, .65f) : new Color(1, .97f, .86f);
                    look.FillColor = new Color(.68f, .81f, .94f);
                    look.KeyIntensity = go ? 1.1f : 1.35f;
                    look.FillIntensity = go ? .48f : .34f;
                    look.Contrast = go ? 3 : 7;
                    look.Bloom = .5f;
                    return look;
                case BossRushCurtainTheme.LastShift:
                    if (go)
                    {
                        // 收工前的傍晚：太阳还高，带一点粉。
                        look.KeyColor = new Color(1f, 0.86f, 0.70f); look.KeyIntensity = 1.45f;
                        look.Ambient = new Color(0.55f, 0.52f, 0.56f); look.DioramaAmbient = new Color(0.52f, 0.49f, 0.53f);
                    }
                    else
                    {
                        // 深夜：右侧低处的月光勾边，画里探照灯那边来一点暖光托住正面。
                        look.KeyColor = new Color(0.72f, 0.80f, 1f); look.KeyIntensity = 0.8f;
                        look.FillAngles = new Vector2(24f, 150f); look.FillColor = new Color(1f, 0.76f, 0.48f); look.FillIntensity = 0.55f;
                        look.Ambient = new Color(0.24f, 0.24f, 0.30f); look.DioramaAmbient = new Color(0.22f, 0.22f, 0.28f);
                        look.ColorFilter = Color.white; look.Bloom = 0.95f; look.BloomThreshold = 0.85f; look.Vignette = 0.32f;
                        look.Contrast = 8f; look.Saturation = -4f; look.Night = 1f;
                    }
                    return look;
                case BossRushCurtainTheme.Arena:
                    if (go)
                    {
                        // 扬尘的下午：暖黄偏橙。
                        look.KeyColor = new Color(1f, 0.84f, 0.62f); look.KeyIntensity = 1.5f;
                        look.FillColor = new Color(1f, 0.90f, 0.80f); look.FillIntensity = 0.45f;
                        look.Ambient = new Color(0.60f, 0.51f, 0.44f); look.DioramaAmbient = new Color(0.62f, 0.48f, 0.38f);
                        look.Saturation = 6f;
                    }
                    else
                    {
                        // 散场的夜里：右侧低处的场灯打过来，其余压暗。
                        look.KeyColor = new Color(1f, 0.74f, 0.44f); look.KeyIntensity = 1.25f;
                        look.FillColor = new Color(0.86f, 0.66f, 0.56f); look.FillIntensity = 0.38f;
                        look.Ambient = new Color(0.30f, 0.25f, 0.24f); look.DioramaAmbient = new Color(0.30f, 0.24f, 0.21f);
                        look.ColorFilter = Color.white; look.Bloom = 0.95f; look.BloomThreshold = 0.85f; look.Vignette = 0.3f;
                        look.Saturation = 2f; look.Night = 1f;
                    }
                    return look;
                case BossRushCurtainTheme.Zombie:
                    if (go)
                    {
                        // 烟里透出来的残阳：暗红琥珀，阴影重。
                        look.KeyColor = new Color(1f, 0.62f, 0.38f); look.KeyIntensity = 1.2f;
                        look.FillColor = new Color(0.78f, 0.52f, 0.42f); look.FillIntensity = 0.35f;
                        look.Ambient = new Color(0.38f, 0.30f, 0.27f); look.DioramaAmbient = new Color(0.35f, 0.27f, 0.25f);
                        look.Vignette = 0.32f; look.Contrast = 9f; look.Saturation = 2f;
                    }
                    else
                    {
                        // 破晓：右侧山脊后面的金光。
                        look.KeyColor = new Color(1f, 0.78f, 0.52f); look.KeyIntensity = 1.4f;
                        look.FillColor = new Color(0.86f, 0.80f, 0.80f); look.FillIntensity = 0.45f;
                        look.Ambient = new Color(0.50f, 0.45f, 0.45f); look.DioramaAmbient = new Color(0.46f, 0.41f, 0.42f);
                    }
                    return look;
                default:
                    return look;
            }
        }

        private static Look LookOf(BossRushCurtainVariant variant)
        {
            switch (variant)
            {
                case BossRushCurtainVariant.Back:
                    // 夕阳在画面右侧低处：逆光勾出右边一道亮边，镜头左侧一点暖紫补光托住脸。
                    return new Look
                    {
                        KeyAngles = new Vector2(11f, -141f), KeyColor = new Color(1f, 0.64f, 0.40f), KeyIntensity = 1.55f,
                        FillAngles = new Vector2(22f, 36f), FillColor = new Color(1f, 0.78f, 0.72f), FillIntensity = 0.5f,
                        Ambient = new Color(0.50f, 0.42f, 0.44f), DioramaAmbient = new Color(0.46f, 0.37f, 0.40f),
                        BackdropTint = Color.white, ColorFilter = new Color(1f, 0.97f, 0.94f),
                        Bloom = 0.85f, BloomThreshold = 0.92f, Vignette = 0.26f, Contrast = 9f, Saturation = 6f
                    };
                case BossRushCurtainVariant.Fallen:
                    // 复用归来的画，整体压暗推冷；光弱、无暖色。
                    return new Look
                    {
                        KeyAngles = new Vector2(20f, -141f), KeyColor = new Color(0.66f, 0.71f, 0.86f), KeyIntensity = 0.8f,
                        FillAngles = new Vector2(30f, 38f), FillColor = new Color(0.55f, 0.60f, 0.76f), FillIntensity = 0.34f,
                        Ambient = new Color(0.28f, 0.30f, 0.36f), DioramaAmbient = new Color(0.26f, 0.28f, 0.35f),
                        BackdropTint = new Color(0.57f, 0.54f, 0.64f), ColorFilter = new Color(0.92f, 0.95f, 1f),
                        Bloom = 0.35f, BloomThreshold = 1f, Vignette = 0.36f, Contrast = 6f, Saturation = -38f
                    };
                default:
                    // 上午的太阳在画面左上的远处：主光迎着镜头勾出左边一道亮边，镜头侧一道中性偏暖的补光，白鸭子还是白的。
                    return new Look
                    {
                        KeyAngles = new Vector2(33f, 147f), KeyColor = new Color(1f, 0.92f, 0.78f), KeyIntensity = 1.45f,
                        FillAngles = new Vector2(26f, 32f), FillColor = new Color(0.98f, 0.94f, 0.88f), FillIntensity = 0.48f,
                        Ambient = new Color(0.54f, 0.54f, 0.57f), DioramaAmbient = new Color(0.50f, 0.49f, 0.52f),
                        BackdropTint = Color.white, ColorFilter = Color.white,
                        Bloom = 0.6f, BloomThreshold = 0.95f, Vignette = 0.2f, Contrast = 7f, Saturation = 5f
                    };
            }
        }

        /// <summary>趁人还在场复制玩家模型。返回挂在 DontDestroyOnLoad 下、尚未激活的托架；没有模型返回 null。</summary>
        internal static GameObject CloneDuck(CharacterMainControl main)
        {
            if (main == null || main.characterModel == null) return null;
            GameObject holder = new GameObject("BossRushCurtainDuck");
            holder.SetActive(false);
            DontDestroyOnLoad(holder);
            try
            {
                Transform source = main.characterModel.transform;
                GameObject copy = Instantiate(source.gameObject, holder.transform);
                copy.name = "Duck";
                // 捏脸配色在官方 MaterialPropertyBlock 里（CustomFaceInstance.SetMainColor、CustomFacePart），Instantiate 不带它，
                // 不拷就是一只灰鸭子。层级一模一样，按渲染器顺序一一对应；先拷再摘手持物，摘了顺序就对不上了。
                CopyPropertyBlocks(source.gameObject, copy);
                copy.transform.localPosition = Vector3.zero;
                copy.transform.localRotation = Quaternion.identity;
                copy.transform.localScale = source.lossyScale;
                if (!copy.activeSelf) copy.SetActive(true);
                // 手里的枪和近战武器摘掉：没有官方手持脚本摆姿势，留着会悬在手边。
                CharacterModel model = copy.GetComponent<CharacterModel>();
                if (model != null)
                {
                    ClearChildren(model.RightHandSocket);
                    ClearChildren(model.LefthandSocket);
                    ClearStatusEffects(model.ArmorSocket);
                }
                // 组件之间有依赖，删到没有为止（同百兽厅石台上的那只）。
                for (int round = 0; round < 6; round++)
                {
                    bool any = false;
                    foreach (MonoBehaviour script in copy.GetComponentsInChildren<MonoBehaviour>(true))
                        if (script != null) { DestroyImmediate(script); any = true; }
                    if (!any) break;
                }
                foreach (Collider c in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
                foreach (Rigidbody c in copy.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(c);
                foreach (AudioSource c in copy.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(c);
                return holder;
            }
            catch (Exception)
            {
                Destroy(holder);
                throw;
            }
        }

        private static void CopyPropertyBlocks(GameObject source, GameObject copy)
        {
            Renderer[] from = source.GetComponentsInChildren<Renderer>(true);
            Renderer[] to = copy.GetComponentsInChildren<Renderer>(true);
            if (from.Length != to.Length) return;
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            for (int i = 0; i < from.Length; i++)
            {
                if (from[i] == null || to[i] == null || !from[i].HasPropertyBlock()) continue;
                from[i].GetPropertyBlock(block);
                // 受击闪红也存在块里：正挨打时离场，幕布上的鸭子不该一直红着。
                block.SetFloat(HurtValueId, 0f);
                to[i].SetPropertyBlock(block);
                int count = from[i].sharedMaterials.Length;
                for (int m = 0; m < count; m++)
                {
                    block.Clear();
                    from[i].GetPropertyBlock(block, m);
                    if (!block.isEmpty) to[i].SetPropertyBlock(block, m);
                }
                block.Clear();
            }
        }

        private static void ClearChildren(Transform socket)
        {
            if (socket == null) return;
            for (int i = socket.childCount - 1; i >= 0; i--) DestroyImmediate(socket.GetChild(i).gameObject);
        }

        /// <summary>
        /// 官方把燃烧、中毒、空间风暴这些状态的特效（火苗、碎片、点光）挂在胸甲挂点下（Buff.Setup）。不摘的话，离场那一刻
        /// 身上带着什么，幕布上就一直演什么：空间状态的紫光会把旁边的栏杆一起照紫。护甲本身带 ItemAgent，留着。
        /// </summary>
        private static void ClearStatusEffects(Transform socket)
        {
            if (socket == null) return;
            for (int i = socket.childCount - 1; i >= 0; i--)
            {
                Transform child = socket.GetChild(i);
                if (child.name.EndsWith("(Clone)", StringComparison.Ordinal) && child.GetComponent<ItemStatsSystem.ItemAgent>() == null)
                    DestroyImmediate(child.gameObject);
            }
        }

        internal static BossRushCurtainStage Build(Scene scene, BossRushCurtainTheme theme, BossRushCurtainVariant variant,
            GameObject setPrefab, Texture2D backdrop, GameObject duck)
        {
            // 官方幕布原有的摄像机、灯和文字一律关掉，画面只归这一场。
            foreach (GameObject root in scene.GetRootGameObjects()) root.SetActive(false);

            GameObject stageRoot = new GameObject("BossRushCurtain");
            SceneManager.MoveGameObjectToScene(stageRoot, scene);
            BossRushCurtainStage stage = stageRoot.AddComponent<BossRushCurtainStage>();
            stage.variant = variant;
            stage.look = LookOf(theme, variant);
            stage.startedAt = Time.unscaledTime;
            GameObject set = Instantiate(setPrefab, stageRoot.transform);
            set.name = "Set";

            stage.stageCamera = stage.SetUpCamera(set.transform);
            stage.SetUpLights(set.transform);
            stage.HoldThemeLighting(BossRushCurtainCatalog.LightingPrefix(theme));
            stage.SetUpPost();
            stage.PlaceDuck(set.transform, duck, theme);
            stage.SetUpBackdrop(backdrop);
            stage.SetUpMotes();
            string title, small;
            BossRushCurtainCatalog.Lines(theme, variant, out title, out small);
            stage.SetUpWords(BossRushCurtainCatalog.Place(theme), title, small, BossRushCurtainCatalog.SealGlyph(theme));
            return stage;
        }

        private Camera SetUpCamera(Transform set)
        {
            Transform spot = set.Find(CameraName);
            Camera cam = spot == null ? null : spot.GetComponent<Camera>();
            if (cam == null)
            {
                GameObject go = new GameObject(CameraName);
                go.transform.SetParent(set, false);
                go.transform.localPosition = new Vector3(0f, 1.35f, -5.6f);
                go.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                cam = go.AddComponent<Camera>();
                cam.fieldOfView = 32f;
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.05f, 1f);
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 600f;
            cam.depth = 10f;
            cam.enabled = true;
            // 官方黑幕自带的 Main Camera 已随根节点停用；顶替它当主摄像机，按 Camera.main 找镜头的代码拿到的是幕布这台。
            cam.gameObject.tag = "MainCamera";
            if (FindObjectOfType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cameraStart = cam.transform.localPosition;
            return cam;
        }

        private void SetUpLights(Transform set)
        {
            Transform spot = set.Find(SunName);
            Light sun = spot == null ? null : spot.GetComponent<Light>();
            if (sun == null)
            {
                GameObject go = new GameObject(SunName);
                go.transform.SetParent(set, false);
                sun = go.AddComponent<Light>();
            }
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            stageSun = sun;
            // 方向按镜头朝向算，和画里的太阳一致：光从远处迎着镜头照过来。
            Quaternion view = Quaternion.Euler(0f, stageCamera.transform.eulerAngles.y, 0f);
            sun.transform.rotation = view * Quaternion.Euler(look.KeyAngles.x, look.KeyAngles.y, 0f);
            sun.color = look.KeyColor;
            sun.intensity = look.KeyIntensity;

            GameObject fillObject = new GameObject("Fill");
            fillObject.transform.SetParent(set, false);
            fillObject.transform.rotation = view * Quaternion.Euler(look.FillAngles.x, look.FillAngles.y, 0f);
            Light fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.shadows = LightShadows.None;
            fill.color = look.FillColor;
            fill.intensity = look.FillIntensity;
        }

        private void HoldThemeLighting(string prefix)
        {
            if (string.IsNullOrEmpty(prefix) || stageSun == null) return;
            Vector3 toSun = -stageSun.transform.forward;
            Color sun = look.KeyColor * look.KeyIntensity;
            Color ambient = look.DioramaAmbient;
            HoldGlobal(prefix + "LightingEnabled", new Vector4(1f, 0f, 0f, 0f), false);
            HoldGlobal(prefix + "SunDirection", new Vector4(toSun.x, toSun.y, toSun.z, 0f), true);
            HoldGlobal(prefix + "SunColor", new Vector4(sun.r, sun.g, sun.b, 1f), true);
            HoldGlobal(prefix + "AmbientColor", new Vector4(ambient.r, ambient.g, ambient.b, 1f), true);
            // 昼夜系数按画来；地图的夜灯数组清零（灯位是地图坐标，照不到小景）。
            HoldGlobal(prefix + "Night", new Vector4(look.Night, 0f, 0f, 0f), false);
            HoldGlobal(prefix + "LampCount", Vector4.zero, false);
            if (prefix == "_Tidegate")
            {
                // 潮位压到小景地面以下：沙滩、滩涂都是干的，不跟着上一局的潮水湿一截。
                HoldGlobal("_TidegateTide", new Vector4(-1f, 0f, 0f, 0f), false);
                HoldGlobal("_TidegateLagoon", new Vector4(-1f, 0f, 0f, 0f), false);
                HoldGlobal("_TidegateWetTide", new Vector4(-0.6f, 0f, 0f, 0f), false);
                HoldGlobal("_TidegateWetLagoon", new Vector4(-1f, 0f, 0f, 0f), false);
                // 木板湿几分按这一幕来，不跟着离场那一刻的天气；夜里撤离时灯塔的扫光也不许照进来。
                HoldGlobal("_TidegateRain", new Vector4(look.Wet, 0f, 0f, 0f), false);
                HoldGlobal("_TidegateBeamPosition", Vector4.zero, true);
            }
            if (held.Count == 0) return;
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            lightingHeld = true;
        }

        private void HoldGlobal(string name, Vector4 value, bool isVector)
        {
            held.Add(new HeldGlobal { Id = Shader.PropertyToID(name), IsVector = isVector, Written = value });
        }

        private void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != stageCamera || stageCamera == null || lightingSwapped) return;
            for (int i = 0; i < held.Count; i++)
            {
                HeldGlobal entry = held[i];
                entry.Outside = entry.IsVector ? Shader.GetGlobalVector(entry.Id) : new Vector4(Shader.GetGlobalFloat(entry.Id), 0f, 0f, 0f);
                held[i] = entry;
                if (entry.IsVector) Shader.SetGlobalVector(entry.Id, entry.Written); else Shader.SetGlobalFloat(entry.Id, entry.Written.x);
            }
            lightingSwapped = true;
        }

        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera == stageCamera) RestoreOutsideLighting();
        }

        private void RestoreOutsideLighting()
        {
            if (!lightingSwapped) return;
            lightingSwapped = false;
            foreach (HeldGlobal entry in held)
                if (entry.IsVector) Shader.SetGlobalVector(entry.Id, entry.Outside); else Shader.SetGlobalFloat(entry.Id, entry.Outside.x);
        }

        /// <summary>幕布销毁时退订渲染回调；万一停在换入状态（渲染中途出错）就把别人的值还回去。</summary>
        private void ReleaseThemeLighting()
        {
            if (!lightingHeld) return;
            lightingHeld = false;
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;
            RestoreOutsideLighting();
            held.Clear();
        }

        private void SetUpPost()
        {
            // 后期只给幕布这台摄像机：体积放在一个没人用的层上，摄像机只认这一层，
            // 目标地图叠加加载进来的全局体积（雾、调色）影响不到幕布。
            int layer = 31;
            for (int i = 31; i >= 8; i--)
                if (string.IsNullOrEmpty(LayerMask.LayerToName(i))) { layer = i; break; }
            UniversalAdditionalCameraData data = stageCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.volumeLayerMask = 1 << layer;
            data.volumeTrigger = stageCamera.transform;

            GameObject volumeObject = new GameObject("Post");
            volumeObject.transform.SetParent(transform, false);
            volumeObject.layer = layer;
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            Bloom bloom = profile.Add<Bloom>(false);
            bloom.intensity.Override(look.Bloom);
            bloom.threshold.Override(look.BloomThreshold);
            bloom.scatter.Override(0.72f);
            Vignette vignette = profile.Add<Vignette>(false);
            vignette.intensity.Override(look.Vignette);
            vignette.smoothness.Override(0.5f);
            vignette.color.Override(new Color(0.10f, 0.06f, 0.04f));
            ColorAdjustments grade = profile.Add<ColorAdjustments>(false);
            grade.contrast.Override(look.Contrast);
            grade.saturation.Override(look.Saturation);
            grade.colorFilter.Override(look.ColorFilter);
            volume.sharedProfile = profile;
        }

        private void PlaceDuck(Transform set, GameObject duck, BossRushCurtainTheme theme)
        {
            if (duck == null) return;
            Transform spot = set.Find(DuckSpotName);
            duck.transform.SetParent(spot != null ? spot : set, false);
            // DuckSpot 按「出发」摆：背向镜头、望向远处的地标。归来与倒下按镜头朝向算（镜头偏航 +180 是正对镜头）：
            // 归来转过来朝镜头、偏向画面右边的夕阳；倒下是四脚朝天仰躺，身子横在画面里，口吻同官方的「噶了 / 小问题」。
            float facingCamera = stageCamera.transform.eulerAngles.y + 180f;
            switch (variant)
            {
                case BossRushCurtainVariant.Back:
                    duck.transform.localPosition = Vector3.zero;
                    duck.transform.rotation = Quaternion.Euler(0f, facingCamera - 35f, 0f);
                    break;
                case BossRushCurtainVariant.Fallen:
                    // 先把脸朝向画面右边，再绕自身横轴往后仰 90°：肚皮朝天、头朝画面左边，身子贴地。
                    // 躺下的身子往画面左边伸出一米多，整体沿镜头右方挪 0.9 米，免得压到官方居中的「点击屏幕继续」。
                    duck.transform.localPosition = Vector3.zero;
                    // 万间的近景木廊比通用小景高一些，抬起翼尖免得压进木板。
                    float height = theme == BossRushCurtainTheme.Myriad ? .295f : .27f;
                    duck.transform.position += stageCamera.transform.right * 0.9f + Vector3.up * height;
                    duck.transform.rotation = Quaternion.Euler(0f, facingCamera - 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                    break;
                default:
                    duck.transform.localPosition = Vector3.zero;
                    duck.transform.localRotation = Quaternion.identity;
                    break;
            }
            duck.SetActive(true);
            Animator animator = duck.GetComponentInChildren<Animator>(true);
            if (animator != null)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                foreach (AnimatorControllerParameter p in animator.parameters)
                {
                    // 两手空空地站着：官方动画器的移动速度 0 是站立待机，手持状态 0 是空手。
                    if (p.name == "MoveSpeed" && p.type == AnimatorControllerParameterType.Float) animator.SetFloat(p.nameHash, 0f);
                    else if (p.name == "HandState" && p.type == AnimatorControllerParameterType.Int) animator.SetInteger(p.nameHash, 0);
                    else if (p.name == "GunReady" && p.type == AnimatorControllerParameterType.Bool) animator.SetBool(p.nameHash, false);
                }
            }
        }

        private void SetUpBackdrop(Texture2D backdrop)
        {
            Canvas canvas = NewCameraCanvas("Backdrop", stageCamera.farClipPlane * 0.85f, -100);
            GameObject image = new GameObject("Painting", typeof(RectTransform));
            image.transform.SetParent(canvas.transform, false);
            Stretch((RectTransform)image.transform);
            backdropImage = image.AddComponent<RawImage>();
            backdropImage.raycastTarget = false;
            if (backdrop != null)
            {
                backdropImage.texture = backdrop;
                AspectRatioFitter fit = image.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = backdrop.width / (float)Mathf.Max(1, backdrop.height);
                backdropImage.color = look.BackdropTint;
            }
            else
            {
                backdropImage.color = stageCamera.backgroundColor;
            }
        }

        // ---------------- 光尘 ----------------

        /// <summary>
        /// 一层很淡的漂浮光尘，放在鸭子身后、远景前面（摄像机前 9 米的画布），近处的地面会把它挡住。
        /// 出发是暖白花粉往右飘，归来是金色微光往上升，倒下只剩几粒冷色的。
        /// </summary>
        private void SetUpMotes()
        {
            int count = variant == BossRushCurtainVariant.Fallen ? 9 : variant == BossRushCurtainVariant.Back ? 22 : 26;
            Canvas canvas = NewCameraCanvas("Motes", 9f, -50);
            BossRushUIKit.ConfigureCanvasScaler(canvas.gameObject.AddComponent<CanvasScaler>());
            motesRoot = (RectTransform)canvas.transform;
            moteTexture = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            moteTexture.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(16f, 16f)) / 16f;
                    float a = Mathf.Clamp01(1f - d);
                    moteTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(a, 1.5f)));
                }
            moteTexture.Apply(false, true);
            Color tint = variant == BossRushCurtainVariant.Back ? new Color(1f, 0.82f, 0.56f)
                : variant == BossRushCurtainVariant.Fallen ? new Color(0.74f, 0.80f, 0.92f) : new Color(1f, 0.97f, 0.88f);
            var random = new System.Random(1209 + (int)variant);
            motes = new RawImage[count];
            moteSeeds = new Vector4[count];
            moteSizes = new float[count];
            for (int i = 0; i < count; i++)
            {
                GameObject go = new GameObject("Mote", typeof(RectTransform));
                go.transform.SetParent(canvas.transform, false);
                RectTransform rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = Vector2.zero;
                RawImage image = go.AddComponent<RawImage>();
                image.texture = moteTexture;
                image.raycastTarget = false;
                image.color = new Color(tint.r, tint.g, tint.b, 0f);
                motes[i] = image;
                moteSizes[i] = 12f + (float)random.NextDouble() * 16f;
                rect.sizeDelta = new Vector2(moteSizes[i], moteSizes[i]);
                // 只在画面中上部（地平线附近到天空），不往字块和地面上落。
                moteSeeds[i] = new Vector4((float)random.NextDouble(), 0.30f + (float)random.NextDouble() * 0.6f,
                    0.6f + (float)random.NextDouble() * 0.8f, (float)random.NextDouble() * 6.283f);
            }
            AnimateMotes(0f);
        }

        private void AnimateMotes(float t)
        {
            if (motes == null || motesRoot == null) return;
            float width = Mathf.Max(1f, motesRoot.rect.width), height = Mathf.Max(1f, motesRoot.rect.height);
            float fadeIn = EaseOut((t - 0.3f) / 2.2f);
            for (int i = 0; i < motes.Length; i++)
            {
                Vector4 seed = moteSeeds[i];
                float x, y;
                if (variant == BossRushCurtainVariant.Back)
                {
                    // 往上升，带一点左右摆。
                    x = seed.x * width + Mathf.Sin(t * 0.35f * seed.z + seed.w) * 18f;
                    y = Mathf.Repeat(seed.y * height + t * 9f * seed.z, height * 0.75f) + height * 0.22f;
                }
                else
                {
                    // 顺着风往右飘，轻微起伏。
                    x = Mathf.Repeat(seed.x * width + t * 11f * seed.z, width + 40f) - 20f;
                    y = seed.y * height + Mathf.Sin(t * 0.5f * seed.z + seed.w) * 14f;
                }
                motes[i].rectTransform.anchoredPosition = new Vector2(x, y);
                float twinkle = 0.55f + 0.45f * Mathf.Sin(t * 1.3f * seed.z + seed.w * 3f);
                Color c = motes[i].color;
                c.a = fadeIn * twinkle * (variant == BossRushCurtainVariant.Fallen ? 0.3f : variant == BossRushCurtainVariant.Back ? 0.62f : 0.55f);
                motes[i].color = c;
            }
        }

        // ---------------- 字 ----------------

        private void SetUpWords(string place, string title, string small, string seal)
        {
            Canvas canvas = NewCameraCanvas("Words", stageCamera.nearClipPlane + 0.4f, 0);
            BossRushUIKit.ConfigureCanvasScaler(canvas.gameObject.AddComponent<CanvasScaler>());

            // 左下一块由暗到透明的压字带：越往下、越往左越深，右边留给鸭子。
            shade = new Texture2D(64, 32, TextureFormat.RGBA32, false);
            shade.wrapMode = TextureWrapMode.Clamp;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 64; x++)
                {
                    float v = 1f - y / 31f, h = 1f - x / 63f;
                    float a = 0.66f * Mathf.Pow(v, 1.35f) * (0.4f + 0.6f * h * h);
                    shade.SetPixel(x, y, new Color(0.06f, 0.04f, 0.03f, a));
                }
            shade.Apply(false, true);
            GameObject band = new GameObject("Shade", typeof(RectTransform));
            band.transform.SetParent(canvas.transform, false);
            RectTransform bandRect = (RectTransform)band.transform;
            bandRect.anchorMin = new Vector2(0f, 0f);
            bandRect.anchorMax = new Vector2(1f, 0f);
            bandRect.pivot = new Vector2(0.5f, 0f);
            bandRect.sizeDelta = new Vector2(0f, 470f);
            RawImage bandImage = band.AddComponent<RawImage>();
            bandImage.texture = shade;
            bandImage.raycastTarget = false;

            TextMeshProUGUI placeText = NewText(canvas.transform, "Place", place, 27f, new Vector2(TextLeft + 3f, 268f), FontStyles.Normal, 20f, out placeMaterial);
            placeText.color = new Color(Cream.r, Cream.g, Cream.b, 0.92f);
            placeRect = placeText.rectTransform; placeHome = placeRect.anchoredPosition; placeGroup = placeText.gameObject.AddComponent<CanvasGroup>();

            TextMeshProUGUI titleText = NewText(canvas.transform, "Title", title, 86f, new Vector2(TextLeft, 160f), FontStyles.Bold, 6f, out titleMaterial);
            titleRect = titleText.rectTransform; titleHome = titleRect.anchoredPosition; titleGroup = titleText.gameObject.AddComponent<CanvasGroup>();

            GameObject rule = new GameObject("Rule", typeof(RectTransform));
            rule.transform.SetParent(canvas.transform, false);
            ruleRect = (RectTransform)rule.transform;
            ruleRect.anchorMin = ruleRect.anchorMax = Vector2.zero;
            ruleRect.pivot = new Vector2(0f, 0.5f);
            ruleRect.anchoredPosition = new Vector2(TextLeft + 4f, 156f);
            ruleRect.sizeDelta = new Vector2(0f, 2f);
            Image ruleImage = rule.AddComponent<Image>();
            ruleImage.color = new Color(Cream.r, Cream.g, Cream.b, 0.55f);
            ruleImage.raycastTarget = false;
            ruleWidth = Mathf.Clamp(titleText.preferredWidth * 0.62f, 180f, 360f);

            TextMeshProUGUI smallText = NewText(canvas.transform, "Small", small, 30f, new Vector2(TextLeft + 3f, 102f), FontStyles.Normal, 4f, out smallMaterial);
            smallText.color = new Color(Cream.r, Cream.g, Cream.b, 0.9f);
            smallRect = smallText.rectTransform; smallHome = smallRect.anchoredPosition; smallGroup = smallText.gameObject.AddComponent<CanvasGroup>();

            if (!string.IsNullOrEmpty(seal))
            {
                sealTexture = BuildSealTexture();
                GameObject stamp = new GameObject("Seal", typeof(RectTransform));
                stamp.transform.SetParent(canvas.transform, false);
                sealRect = (RectTransform)stamp.transform;
                sealRect.anchorMin = sealRect.anchorMax = Vector2.zero;
                sealRect.pivot = new Vector2(0.5f, 0.5f);
                sealRect.sizeDelta = new Vector2(70f, 70f);
                sealRect.anchoredPosition = new Vector2(TextLeft + titleText.preferredWidth + 58f, 160f + 86f * 0.52f);
                sealRect.localRotation = Quaternion.Euler(0f, 0f, -4f);
                RawImage sealImage = stamp.AddComponent<RawImage>();
                sealImage.texture = sealTexture;
                sealImage.raycastTarget = false;
                Material unused;
                TextMeshProUGUI glyph = NewText(stamp.transform, "Glyph", seal, 43f, Vector2.zero, FontStyles.Bold, 0f, out unused);
                glyph.rectTransform.anchorMin = Vector2.zero;
                glyph.rectTransform.anchorMax = Vector2.one;
                glyph.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                glyph.rectTransform.offsetMin = glyph.rectTransform.offsetMax = Vector2.zero;
                glyph.alignment = TextAlignmentOptions.Center;
                glyph.color = new Color(0.97f, 0.91f, 0.80f, 0.96f);
                sealGroup = stamp.AddComponent<CanvasGroup>();
            }
            Animate(0f);
        }

        /// <summary>朱印底：圆角方块，边缘按固定种子啃出几处缺口，像真盖上去的印泥。</summary>
        private static Texture2D BuildSealTexture()
        {
            const int size = 96;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            var random = new System.Random(20261209);
            var bites = new Vector3[14];
            for (int i = 0; i < bites.Length; i++)
            {
                // 缺口落在四条边附近，半径 2~6 像素。
                float along = (float)random.NextDouble() * size;
                int side = random.Next(4);
                float inset = 3f + (float)random.NextDouble() * 4f;
                Vector2 c = side == 0 ? new Vector2(along, inset) : side == 1 ? new Vector2(along, size - inset)
                    : side == 2 ? new Vector2(inset, along) : new Vector2(size - inset, along);
                bites[i] = new Vector3(c.x, c.y, 2f + (float)random.NextDouble() * 4f);
            }
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    // 圆角矩形的有向距离（像素），1 像素羽化。
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - size * 0.5f) - (size * 0.5f - 12f), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - size * 0.5f) - (size * 0.5f - 12f), 0f);
                    float outside = Mathf.Sqrt(dx * dx + dy * dy) - 10f;
                    float a = Mathf.Clamp01(0.5f - outside);
                    foreach (Vector3 bite in bites)
                    {
                        float d = Vector2.Distance(new Vector2(x, y), new Vector2(bite.x, bite.y));
                        a *= Mathf.Clamp01((d - bite.z) * 0.6f + 0.2f + 0.8f * Mathf.Clamp01(d / (bite.z + 3f)));
                    }
                    // 印泥不匀：极轻的颗粒。
                    float grain = 0.9f + 0.1f * (float)random.NextDouble();
                    texture.SetPixel(x, y, new Color(Vermilion.r * grain, Vermilion.g * grain, Vermilion.b * grain, a * 0.94f));
                }
            texture.Apply(false, true);
            return texture;
        }

        private Canvas NewCameraCanvas(string name, float distance, int order)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = stageCamera;
            canvas.planeDistance = distance;
            canvas.sortingOrder = order;
            return canvas;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI NewText(Transform parent, string name, string text, float size, Vector2 position,
            FontStyles style, float spacing, out Material shadowMaterial)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0f, 0f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(1400f, size * 1.6f);
            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            TMP_FontAsset font = BossRushUIKit.GetGameFont();
            if (font != null) tmp.font = font;
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.characterSpacing = spacing;
            tmp.color = Cream;
            tmp.alignment = TextAlignmentOptions.BottomLeft;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            shadowMaterial = null;
            if (spacing > 0f && tmp.fontSharedMaterial != null)
            {
                // 一层柔和的暗影托住字，亮天空上也读得清；没有这个变体的着色器只是不显影子。
                shadowMaterial = new Material(tmp.fontSharedMaterial);
                shadowMaterial.EnableKeyword("UNDERLAY_ON");
                shadowMaterial.SetColor("_UnderlayColor", new Color(0.06f, 0.03f, 0.02f, 0.55f));
                shadowMaterial.SetFloat("_UnderlayOffsetX", 0.35f);
                shadowMaterial.SetFloat("_UnderlayOffsetY", -0.45f);
                shadowMaterial.SetFloat("_UnderlayDilate", 0.15f);
                shadowMaterial.SetFloat("_UnderlaySoftness", 0.65f);
                tmp.fontSharedMaterial = shadowMaterial;
            }
            return tmp;
        }

        private static float EaseOut(float x)
        {
            x = Mathf.Clamp01(x);
            float inv = 1f - x;
            return 1f - inv * inv * inv;
        }

        private void Animate(float t)
        {
            float place = EaseOut((t - 0.45f) / 0.9f), title = EaseOut((t - 0.75f) / 1.0f);
            float rule = EaseOut((t - 1.15f) / 1.1f), small = EaseOut((t - 1.4f) / 1.0f), seal = EaseOut((t - 1.95f) / 0.35f);
            if (placeGroup != null) { placeGroup.alpha = place; placeRect.anchoredPosition = placeHome + new Vector2(0f, -10f * (1f - place)); }
            if (titleGroup != null) { titleGroup.alpha = title; titleRect.anchoredPosition = titleHome + new Vector2(0f, -14f * (1f - title)); }
            if (ruleRect != null) ruleRect.sizeDelta = new Vector2(ruleWidth * rule, 2f);
            if (smallGroup != null) { smallGroup.alpha = small; smallRect.anchoredPosition = smallHome + new Vector2(0f, -8f * (1f - small)); }
            if (sealGroup != null)
            {
                // 盖印：从略大落到原大，只往下压，不回弹。
                sealGroup.alpha = seal;
                float scale = 1.16f - 0.16f * seal;
                sealRect.localScale = new Vector3(scale, scale, 1f);
            }
        }

        private void Update()
        {
            if (stageCamera == null) return;
            float t = Time.unscaledTime - startedAt;
            // 慢推镜：14 秒推近 0.5 米并略往右带 0.12 米，近处的地面和远处的画拉开一点视差；之后停住。
            float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 14f));
            Quaternion r = stageCamera.transform.localRotation;
            stageCamera.transform.localPosition = cameraStart + r * new Vector3(0.12f * move, 0f, 0.5f * move);
            if (backdropImage != null)
            {
                // 远景只在被裁掉的左右出血里缓缓横移（16:9 上约 0.8%）；超宽屏两边不裁，就不动。
                float crop = 0f;
                Texture painting = backdropImage.texture;
                if (painting != null && Screen.height > 0)
                {
                    float paintingAspect = painting.width / (float)Mathf.Max(1, painting.height);
                    crop = Mathf.Max(0f, (paintingAspect - Screen.width / (float)Screen.height) / paintingAspect * 0.5f);
                }
                float drift = Mathf.Sin(t * 0.07f) * Mathf.Min(0.008f, crop);
                backdropImage.uvRect = new Rect(drift, 0f, 1f, 1f);
            }
            Animate(t);
            AnimateMotes(t);
        }

        private void LateUpdate()
        {
            // 环境光属于当前活动场景：官方把幕布设为活动场景之后再改，改的就是幕布自己的设置。
            if (lightingApplied || SceneManager.GetActiveScene() != gameObject.scene) return;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = look.Ambient;
            RenderSettings.fog = false;
            // URP 的主光先认 RenderSettings.sun；不指定时挑最亮的平行光，目标场景叠加加载进来的太阳可能抢走。
            if (stageSun != null) RenderSettings.sun = stageSun;
            lightingApplied = true;
        }

        private void OnDestroy()
        {
            ReleaseThemeLighting();
            if (profile != null) Destroy(profile);
            if (shade != null) Destroy(shade);
            if (sealTexture != null) Destroy(sealTexture);
            if (moteTexture != null) Destroy(moteTexture);
            if (titleMaterial != null) Destroy(titleMaterial);
            if (smallMaterial != null) Destroy(smallMaterial);
            if (placeMaterial != null) Destroy(placeMaterial);
            profile = null; shade = null; sealTexture = null; moteTexture = null; titleMaterial = smallMaterial = placeMaterial = null;
        }
    }
}
