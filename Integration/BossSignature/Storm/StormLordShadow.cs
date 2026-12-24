// ============================================================================
// StormLordShadow.cs - 岚潮外溢以后，岚君没被打赢之前，出击时隔几分钟从脚边掠过去的那片影子
// ============================================================================
// 2026-12-24 owner：只做影子。没有龙，没有字，不碰人也不拦枪。同日又加：掠过去时云上面传下来一声低沉的龙吼（StormLordSound.Above），跟着头的方向走。
// 影子是真龙从正上方拍的一圈（stormlord_shadow，32 格，正好扇两下翅膀），着色器按太阳的方向把它投下来，地面、车顶、房顶各按各的高低落。
// 平时每秒只比一次时间；飞过来那六七秒多画一个盒子。包在头一回快到点时才读，随这一趟出击收掉。
// ============================================================================

using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed class StormLordShadow : MonoBehaviour
    {
        internal const string BundleFile = "stormlord_shadow";
        /// <summary>剪影一格盖多大一块地、上下各管多高；头在格子中间往前多远。和着色器里的 Span、拍的时候取的景是一套数。</summary>
        private const float Wide = 34.6667f, Long = 52f, Tall = 14f, HeadAhead = 19f;
        private const int Frames = 32;
        /// <summary>拍的时候 3.2 秒一圈、每秒飞 14 米：飞多快就按多快翻，身子扭的那道波才留在原地。</summary>
        private const float LoopMetres = 3.2f * 14f;
        private static readonly int ShapeId = Shader.PropertyToID("_Shape"), AtId = Shader.PropertyToID("_At"), SunId = Shader.PropertyToID("_Sun"),
            BeatId = Shader.PropertyToID("_Beat"), LevelId = Shader.PropertyToID("_Level");

        private AssetBundle bundle;
        private Material paint;
        private MeshRenderer pane;
        private Transform mouth;
        private CharacterMainControl ear;
        private Vector3 from, ahead;
        private Vector2 slide;
        private float began, nextAt;
        private bool flying, second;

        internal static StormLordShadow Open(float now)
        {
            var go = new GameObject("BossRush_StormLordShadow");
            StormLordShadow shadow = go.AddComponent<StormLordShadow>();
            shadow.nextAt = now + StormLordRules.ShadowWait(true, UnityEngine.Random.value);
            shadow.enabled = false;
            return shadow;
        }

        /// <summary>每秒一次。clear 是这会儿头顶有天、场上也没有真的岚君。</summary>
        internal void Tick(CharacterMainControl player, bool clear, float now)
        {
            if (flying || now < nextAt) return;
            if (!clear) { nextAt = now + StormLordRules.ShadowRetry; return; }
            if (paint == null) Load();
            nextAt = now + StormLordRules.ShadowWait(false, UnityEngine.Random.value);
            Fly(player, now);
        }

        /// <summary>从主角旁边几米掠过去：瞄他一秒多以后在的地方，免得他跑着就错开了。</summary>
        internal void Fly(CharacterMainControl player, float now)
        {
            if (paint == null) Load();
            Vector3 speed = player.Velocity;
            Vector3 aim = StormSurgeCall.Ground(player.transform.position) + new Vector3(speed.x, 0f, speed.z) * 1.2f;
            ahead = Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f) * Vector3.forward;
            float side = UnityEngine.Random.Range(StormLordRules.ShadowSideMin, StormLordRules.ShadowSideMax) * (UnityEngine.Random.value < 0.5f ? -1f : 1f);
            from = aim + new Vector3(ahead.z, 0f, -ahead.x) * side - ahead * StormLordRules.ShadowLead;
            Light sun = RenderSettings.sun;
            Vector3 ray = sun != null ? sun.transform.forward : new Vector3(0.3f, -1f, 0.2f);
            slide = Vector2.ClampMagnitude(new Vector2(ray.x, ray.z) / Mathf.Max(0.1f, -ray.y), 0.55f);   // 再斜，车顶上的那块就和地上的错开太远，看着像漏了
            float lean = 2f * Tall * slide.magnitude;
            pane.transform.rotation = Quaternion.LookRotation(ahead);
            pane.transform.localScale = new Vector3(Wide + lean, 2f * Tall, Long + lean);
            began = now;
            flying = enabled = true;
            ear = player;
            Draw(now);
            pane.enabled = true;
            StormLordSound.Above(mouth.gameObject, second);
            second = !second;
        }

        private void Update() { Draw(Time.time); }

        private void Draw(float now)
        {
            float gone = (now - began) * StormLordRules.ShadowSpeed, all = StormLordRules.ShadowLead + StormLordRules.ShadowPast;
            if (gone >= all) { flying = enabled = pane.enabled = false; return; }
            Vector3 middle = from + ahead * (gone - HeadAhead);
            pane.transform.position = middle;
            paint.SetVector(AtId, new Vector4(middle.x, middle.z, ahead.x, ahead.z));
            paint.SetVector(SunId, new Vector4(slide.x, slide.y, middle.y, Tall));
            paint.SetFloat(BeatId, Mathf.Repeat(gone / LoopMetres, 1f) * Frames % Frames);
            if (ear != null) mouth.position = Heard(ear.transform.position, from + ahead * gone);
            paint.SetFloat(LevelId, Mathf.SmoothStep(0f, 1f, gone / 8f) * Mathf.SmoothStep(0f, 1f, (all - gone) / 8f));
        }

        /// <summary>发声点一直悬在头顶，只往头在的那边偏一点：真放到旁边去，官方的声像会把整声吼挤进一只耳朵。</summary>
        private static Vector3 Heard(Vector3 ear, Vector3 head)
        {
            Vector3 d = head - ear;
            d.y = 0f;
            return ear + Vector3.up * StormLordRules.ShadowHigh + d * (StormLordRules.ShadowSway / (d.magnitude + 12f));
        }

        /// <summary>着色器、剪影缺一样都抛，不拿别的顶替。</summary>
        private void Load()
        {
            string file = Path.Combine(ModBehaviour.GetModPath(), StormLordBody.Folder + BundleFile);
            if (!File.Exists(file)) throw new InvalidOperationException("stormlord_shadow_missing " + file);
            bundle = ResourceBundleLoader.LoadFromFile(file);
            if (!bundle) throw new InvalidOperationException("stormlord_shadow_unreadable " + file);
            Shader[] shaders = ResourceBundleLoader.LoadAllAssets<Shader>(bundle);
            Texture2D[] shapes = ResourceBundleLoader.LoadAllAssets<Texture2D>(bundle);
            if (shaders.Length != 1 || shapes.Length != 1) throw new InvalidOperationException("stormlord_shadow_incomplete");
            if (!shaders[0].isSupported) throw new InvalidOperationException("stormlord_shadow_unsupported");
            paint = new Material(shaders[0]);
            paint.SetTexture(ShapeId, shapes[0]);
            mouth = new GameObject("Mouth").transform;
            mouth.SetParent(transform, false);
            var box = new GameObject("Pane");
            box.transform.SetParent(transform, false);
            box.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            pane = box.AddComponent<MeshRenderer>();
            pane.sharedMaterial = paint;
            pane.shadowCastingMode = ShadowCastingMode.Off;
            pane.receiveShadows = false;
            pane.lightProbeUsage = LightProbeUsage.Off;
            pane.reflectionProbeUsage = ReflectionProbeUsage.Off;
            pane.enabled = false;
        }

        private void OnDestroy()
        {
            if (paint != null) Destroy(paint);
            if (bundle) bundle.Unload(true);
        }
    }
}
