using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossRush
{
    internal static class MyriadView
    {
        /// <summary>镜头就在主角头上：第一人称。俯视时镜头离人四十多米。</summary>
        internal static bool EyeLevel(Camera eye)
        {
            var who = CharacterMainControl.Main;
            return eye && who && (eye.transform.position - who.transform.position - Vector3.up).sqrMagnitude < 9f;
        }

        /// <summary>第一人称会把主角自己的渲染器关掉。照着主角抄替身时，这些关着的也要算上，不然抄出来是空的。</summary>
        internal static bool Unseen(CharacterModel model)
        {
            var who = CharacterMainControl.Main;
            return who && model && model == who.characterModel && GameCamera.Instance && EyeLevel(GameCamera.Instance.renderCamera);
        }

        // 平视模组有的只关 Renderer，有的把 CharacterModel 整组停掉。只越过模型根的开关，
        // 根以下仍按穿戴后的 activeSelf 取舍，免得帽下收起的头发和其他备选外观一起显形。
        internal static bool Worn(Transform root, Transform part)
        {
            if (part.gameObject.activeInHierarchy) return true;
            for (; part && part != root; part = part.parent)
                if (!part.gameObject.activeSelf) return false;
            return part == root;
        }

        internal static bool InFrame(Camera eye, Vector3 point)
        {
            if (!eye) return false;
            Vector3 v = eye.WorldToViewportPoint(point);
            return v.z > .3f && v.x > .05f && v.x < .95f && v.y > .06f && v.y < .94f;
        }

        // 俯视时一屏约 28×20 米。第一人称没有这样一个框，就在人四周照这个大小划一圈，对边照样接得上。
        private const float FrameX = 28f, FrameZ = 20f;

        internal static Vector3 ToFrame(Camera eye, Vector3 point)
        {
            if (!EyeLevel(eye)) return eye.WorldToViewportPoint(point);
            Vector3 off = point - CharacterMainControl.Main.transform.position;
            return new Vector3(.5f + off.x / FrameX, .5f + off.z / FrameZ, 1f);
        }

        internal static bool FromFrame(Camera eye, float x, float y, float height, out Vector3 point)
        {
            if (EyeLevel(eye))
            {
                point = CharacterMainControl.Main.transform.position + new Vector3((x - .5f) * FrameX, 0, (y - .5f) * FrameZ);
                point.y = height;
                return true;
            }
            var ray = eye.ViewportPointToRay(new Vector3(x, y, 0));
            float distance;
            bool hit = new Plane(Vector3.up, new Vector3(0, height, 0)).Raycast(ray, out distance);
            point = hit ? ray.GetPoint(distance) : ray.origin;
            return hit;
        }
    }

    /// <summary>
    /// 照你的样子糊出来的纸人。走马灯留在原地的替身是它，灯灭时站在圈外的那个你，转过身来也是它。
    /// 先一格一格扭过身，露出一张没点睛的白脸，接着睁眼咧嘴，越抽越长，末了从脚底烧上去。
    /// 只管看得见的部分：敌人瞄哪里、什么时候准它扑脸，都由叫它出来的那一方决定。
    /// </summary>
    internal sealed class MyriadPaperDouble : MonoBehaviour
    {
        // 动起来、起火的时刻按寿命的比例排，寿命改了演法跟着走。
        private const float Wake = .15f, Scream = .70f, Beat = .085f, Unpainted = .15f;
        private const int Wide = 160, Tall = 224, Near = 4, Cols = 9, Rows = 13, Across = 6, Down = 8;
        private static readonly Color Paper = new Color(.80f, .77f, .68f), Ink = new Color(.045f, .04f, .05f), Coal = new Color(1f, .43f, .10f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly Texture2D[] faces = new Texture2D[3];
        private static Color32[] strokes;
        private static int drawn, which;

        private struct Piece { internal Renderer Shell; internal Mesh Mesh; internal Color[] Shade, Now; internal float[] High; internal float Mid; }
        private readonly List<Piece> pieces = new List<Piece>(8);
        private readonly List<Material> owned = new List<Material>(4);
        private Transform pose, watcher;
        private BossRushGroundSheet mask, pool, rush, dark;
        private Material skin, visage;
        private float born, life, step, twist, tall, height, yaw, shown = -1;
        private int face = -1, side;
        private float landingX;
        private bool calm, lit, leap, burnt;
        internal Action<Vector3> Burning;
        // 只由孤灯纸人挂上。走马灯替身不扑镜头，不依赖万间的战局。
        internal Func<MyriadPaperDouble, bool> CanPerform;
        internal Action<MyriadPaperDouble> Rushed;
        // 从起飞就交接黑幕，抵达镜头才写记忆。两者之间仍可能被战斗或开图打断。
        internal bool Flying { get { return rush != null; } }
        internal bool Leapt { get; private set; }
        internal float Age { get { return Time.time - born; } }
        internal static bool Drawn { get { return faces[2]; } }

        /// <summary>三张脸每帧描几行。带上走马灯就开始描，头一次翻滚时已经备好。贴近镜头的张嘴那张用 640 × 896，远景仍用原尺寸和 mip。</summary>
        internal static void Draw(int rows)
        {
            for (; rows > 0 && !Drawn; --rows)
            {
                int w = Wide * (which == 2 ? Near : 1), h = Tall * (which == 2 ? Near : 1);
                if (strokes == null) strokes = new Color32[w * h];
                for (int x = 0; x < w; ++x) strokes[x + drawn * w] = Paint((x + .5f) * 2 / w - 1, (drawn + .5f) * 2 / h - 1, which);
                if (++drawn < h) continue;
                var sheet = new Texture2D(w, h, TextureFormat.RGBA32, true)
                    { name = "MyriadDoll" + which, wrapMode = TextureWrapMode.Clamp, mipMapBias = -.45f, filterMode = FilterMode.Trilinear };
                sheet.SetPixels32(strokes);
                sheet.Apply(true, true);
                faces[which++] = sheet;
                strokes = null;
                drawn = 0;
            }
        }

        private static float Soft(float from, float to, float x) { return Mathf.SmoothStep(0, 1, (x - from) / (to - from)); }

        // 短纸绒沿着帘纹横卧，长纤维斜穿其间。纸纹随脸走，不在运动中重新取样。
        private static float Pulp(float u, float v)
        {
            float fibre = Mathf.PerlinNoise(47 + u * 38 + v * 4, 19 + v * 183 + u * 12) - .5f;
            float thread = Mathf.PerlinNoise(11 + u * 164 - v * 49, 5 + v * 43) - .5f;
            return fibre + thread * .56f;
        }

        // 纸扎铺里的脸：糊得发灰的长脸、两点胭脂、湿头发贴着腮垂到胸口。0 还没点睛，1 睁眼咧嘴，2 下巴掉下来。
        private static Color32 Paint(float u, float v, int mood)
        {
            float n = Mathf.PerlinNoise(u * 3.3f + 11, v * 3.9f + 5) - .5f, f = Mathf.PerlinNoise(u * 19 + 23, v * 23 + 29) - .5f;
            float b = v - .26f, wide = Mathf.Abs(u), gape = mood == 2 ? 1 : 0;
            float x = u / (.58f * Mathf.Lerp(1, .60f, Soft(.05f, -.66f, b))), y = b / (b < 0 ? .72f + .10f * gape : .62f), r = Mathf.Sqrt(x * x + y * y);
            float fibre = mood == 2 ? Pulp(u, v) : 0;
            float edge = f * .027f + fibre * .022f;
            float cover = Soft(1.01f, .96f, r + edge);
            // 鼻梁一条浅折，左腮斜搭一层，折棱迎光窄、背面宽。不拿成片的噪声等高线当皱纹。
            float seam = u + .29f + b * .24f + .024f * n + edge * .29f;
            float ridge = u + .028f * n + .002f * fibre;
            float fold = Soft(.035f, 0, Mathf.Abs(seam)) * .108f - Soft(.009f, 0, Mathf.Abs(seam - .009f)) * .152f;
            fold += (Soft(.08f, 0, Mathf.Abs(ridge - .042f)) - Soft(.025f, 0, Mathf.Abs(ridge))) * .095f * Soft(.34f, .05f, Mathf.Abs(b));
            float dx = (wide - .33f) / .13f, dy = (b + .30f) / .17f;
            float hollow = .44f * Mathf.Exp(-dx * dx - dy * dy);
            float tone = Mathf.Clamp01(.99f - .31f * r * r - fold - hollow - u * .22f + f * .095f + n * .13f + fibre * .19f);
            var c = new Color(.947f * tone, .895f * tone, .766f * tone);
            float stain = Mathf.Sqrt((wide - .34f) * (wide - .34f) + (b + .12f) * (b + .12f)) + edge;
            float rouge = Soft(.13f, .073f, stain) * .44f + Soft(.099f, .084f, stain) * .47f;
            c = Color.Lerp(c, new Color(.51f + fibre * .19f, .077f, .043f), rouge);
            var black = new Color(.010f, .006f, .010f);
            if (mood == 0)
            {
                // 只描了一点嘴，眼睛的地方是两块凹下去的白纸。
                float lips = Soft(.075f, .04f, Mathf.Sqrt(u * u * .6f + (b + .36f) * (b + .36f) * 3));
                c = Color.Lerp(c, new Color(.42f, .02f, .025f), lips);
                for (int s = -1; s < 2; s += 2)
                    c = Color.Lerp(c, c * .62f, Soft(.17f, .05f, Mathf.Sqrt((u - s * .23f) * (u - s * .23f) + (b - .10f) * (b - .10f) * 1.8f)));
            }
            else
            {
                float run = Mathf.PerlinNoise(u * 21 + 31, 2.3f);
                for (int s = -1; s < 2; s += 2)
                {
                    // 两只眼不一样大，墨顺着往下淌。
                    float ex = u - s * .225f, ey = b - .10f + (s < 0 ? .035f : 0), rx = s < 0 ? .150f : .132f, ry = (s < 0 ? .125f : .150f) + .05f * gape;
                    float q = Mathf.Sqrt(ex * ex / (rx * rx) + (ey + s * ex * .30f) * (ey + s * ex * .30f) / (ry * ry)) + n * .30f;
                    // 眼窝里凝着浓墨。外沿有一圈淡墨晕开，底边留下细长的墨脚。
                    q += edge * 3f;
                    c = Color.Lerp(c * .39f, c, Soft(.95f, 1.86f, q));
                    c = Color.Lerp(black, c, Soft(.904f, 1.025f, q));
                    float trail = Mathf.Abs(ex + .024f * n + .018f * f);
                    float drip = Soft(.45f, .68f, run) * Soft(.097f, .021f, trail) * Soft(-.18f - .85f * run, -.05f, ey);
                    drip += Soft(.009f, .001f, Mathf.Abs(trail - .057f)) * Soft(-.53f, -.23f, ey) * .87f;
                    c = Color.Lerp(c, black, drip * Soft(.02f, -.06f, ey));
                }
                // 咧开时是一道细长的口子，一直裂到腮边；末了整个下巴往下坠，成一个黑窟窿。
                float lip = -.40f + 1.05f * u * u, reach = Soft(.46f, .36f, wide);
                float half = Mathf.Lerp(.022f + .018f * Soft(.30f, 0, wide), 0, gape) * reach;
                float torn = Mathf.Abs(b - lip + n * .05f) + (1 - reach);
                float cut = Soft(half - .012f, half + .014f, torn);
                if (gape > 0)
                {
                    float hole = Mathf.Sqrt(u * u / (.205f * .205f) + (b + .47f) * (b + .47f) / (.255f * .255f)) + n * .22f + f * .10f;
                    hole += fibre * .055f;
                    cut = Soft(.94f, 1.013f, hole);
                    c = Color.Lerp(c * .48f, c, Soft(.98f, 1.33f, hole));
                    // 朱砂勾边已掉色，边上能看见断开的纸丝。
                    c = Color.Lerp(c, new Color(.355f + f * .23f, .052f, .025f),
                        Soft(.115f, .022f, Mathf.Abs(hole - 1.045f)) * (.75f + fibre));
                }
                else c = Color.Lerp(new Color(.30f, .012f, .018f), c, Soft(half, half + .05f, torn));
                c = Color.Lerp(black, c, cut);
            }
            // 湿发从头顶分到两边，几绺搭在脸上，发梢越往下越稀。
            float lank = Mathf.PerlinNoise(u * 9.5f + 41, v * .7f + 3), fine = Mathf.PerlinNoise(u * 36 + 47, v * 1.1f + 13);
            float part = Mathf.Abs(u + .07f + n * .10f), dome = Mathf.Sqrt(u * u / (.70f * .70f) + b * b / (.72f * .72f));
            float inner = Mathf.Lerp(-.12f, .43f, Soft(.60f, .16f, b)) - .10f * Soft(-.2f, -.9f, b);
            float hair = Soft(inner - .05f, inner + .07f, part + (lank - .5f) * .30f * Soft(.72f, .45f, b));
            hair *= Soft(1.02f, .92f, (b > 0 ? dome : wide / .70f) + (lank - .5f) * .14f);
            hair *= Soft(-1.04f, -.35f, v + (lank - .5f) * 1.5f);
            float lockX = u + n * .044f + v * .037f;
            float strand = mood == 2 ? Mathf.PerlinNoise(lockX * 130 + 70, v * 1.86f + 8) : fine;
            float stray = Soft(.67f, .736f, lank + (strand - .5f) * .16f) * Soft(.50f, .30f, b) * Soft(-.62f, -.25f, b) * cover;
            float wisp = Soft(.009f, .001f, Mathf.Abs(lockX + .126f + .08f * b * b)) * Soft(-.53f, .13f, b) * cover;
            hair = Mathf.Max(hair, Mathf.Max(stray, wisp)) * Mathf.Lerp(.68f, 1, Soft(.23f, .55f, strand));
            float glint = fine * .062f + Soft(.55f, .79f, strand) * (.059f + .083f * Soft(.46f, .07f, Mathf.Abs(v - .3f)));
            c = Color.Lerp(c, new Color(.032f + glint, .024f + glint, .038f + glint * 1.08f), hair);
            c.a = Mathf.Clamp01(Mathf.Max(cover, hair * .98f));
            return c;
        }

        internal static MyriadPaperDouble Raise(CharacterMainControl who, float seconds, bool gentle, bool jump)
        {
            var flat = BossRushFxKit.GetMaterial(BossRushFxBlend.Alpha, Texture2D.whiteTexture, BossRushFxKit.GainSoft);
            if (!flat || !who || !who.characterModel) return null;
            var holder = new GameObject("MyriadPaperDouble");
            holder.transform.position = who.transform.position;
            var doll = holder.AddComponent<MyriadPaperDouble>();
            try { doll.Fold(who, flat, seconds, gentle, jump); }
            catch { Destroy(holder); throw; }
            return doll;
        }

        private void Fold(CharacterMainControl who, Material flat, float seconds, bool gentle, bool jump)
        {
            life = seconds;
            born = Time.time;
            calm = gentle;
            leap = jump && !gentle;
            watcher = who.transform;
            side = UnityEngine.Random.value < .5f ? -1 : 1;
            skin = Own(flat, "MyriadDollPaper");
            // 只留最外一层，手脚叠着身子时不会透出里面的面。
            if (skin.HasProperty("_ZWrite")) skin.SetFloat("_ZWrite", 1f);
            if (skin.HasProperty("_Cull")) skin.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            pose = new GameObject("Pose").transform;
            pose.SetParent(transform, false);
            yaw = who.characterModel.transform.eulerAngles.y;
            pose.rotation = who.characterModel.transform.rotation;
            var top = who.characterModel.HelmatSocket;
            height = top ? Mathf.Max(.5f, top.position.y - who.transform.position.y) : .95f;
            bool unseen = MyriadView.Unseen(who.characterModel);
            foreach (var source in who.characterModel.GetComponentsInChildren<Renderer>(unseen))
                if (BossSignatureFx.IsBody(source, unseen) && MyriadView.Worn(who.characterModel.transform, source.transform))
                    Cast(source);
            var blot = BestiaryFxAtlas.MaterialOf(BestiaryFxTex.InkBlot, BossRushFxBlend.Alpha, BossRushFxKit.GainSoft);
            if (blot)
            {
                pool = new BossRushGroundSheet(transform, "Pool", blot, 1, 2, 2, -3);
                for (int i = 0; i < 4; ++i) pool.Uv[i] = new Vector2(i % 2, i / 2);
            }
            visage = Own(flat, "MyriadDollFace");
            mask = new BossRushGroundSheet(transform, "Mask", visage, 1, Rows, Cols, 57);
            for (int i = 0; i < mask.Uv.Length; ++i) mask.Uv[i] = new Vector2(i % Cols / (Cols - 1f), i / Cols / (Rows - 1f));
            Pose(0);
        }

        /// <summary>换到别处站着，面朝 <paramref name="facing"/>。</summary>
        internal void Stand(Vector3 at, float facing)
        {
            transform.position = at;
            yaw = facing;
            step = 0;
            Pose(Time.time - born);
        }

        private Material Own(Material from, string label)
        {
            var copy = new Material(from) { name = label };
            owned.Add(copy);
            return copy;
        }

        // 不复制原角色的血条、碰撞、脚本和装备。读得到顶点的部位按朝向上明暗，读不到的压暗一档垫在底下。
        private void Cast(Renderer source)
        {
            var bend = source as SkinnedMeshRenderer;
            var filter = bend ? null : source.GetComponent<MeshFilter>();
            var mesh = bend ? bend.sharedMesh : filter ? filter.sharedMesh : null;
            if (!mesh) return;
            var piece = new Piece();
            if (bend)
            {
                piece.Mesh = new Mesh();
                bend.BakeMesh(piece.Mesh, true);
            }
            else if (mesh.isReadable) piece.Mesh = Instantiate(mesh);
            var obj = new GameObject("Paper");
            obj.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
            obj.transform.localScale = source.transform.lossyScale;
            obj.transform.SetParent(pose, true);
            obj.AddComponent<MeshFilter>().sharedMesh = piece.Mesh ? piece.Mesh : mesh;
            piece.Shell = obj.AddComponent<MeshRenderer>();
            var cover = skin;
            if (piece.Mesh)
            {
                var points = piece.Mesh.vertices;
                var normals = piece.Mesh.normals;
                piece.Shade = new Color[points.Length];
                piece.Now = new Color[points.Length];
                piece.High = new float[points.Length];
                Vector3 floor = transform.position, light = new Vector3(-.35f, .80f, -.48f);
                for (int i = 0; i < points.Length; ++i)
                {
                    Vector3 p = obj.transform.TransformPoint(points[i]) - floor;
                    float grain = Mathf.PerlinNoise(p.x * 5.3f + 7 + p.z * 2, p.y * 6.1f + 3);
                    float day = normals.Length == points.Length ? Vector3.Dot(obj.transform.TransformDirection(normals[i]), light) : .4f;
                    float tone = Mathf.Clamp01(.30f + .62f * day + (grain - .5f) * .42f) * Mathf.Lerp(.16f, 1, Soft(.02f, .62f, p.y));
                    piece.High[i] = p.y + (grain - .5f) * .34f;
                    tone *= Soft(.86f, .66f, p.y / height);
                    piece.Shade[i] = Color.Lerp(Ink, Paper, tone).linear;
                }
            }
            else
            {
                piece.Mid = source.bounds.center.y - transform.position.y;
                cover = Own(skin, "MyriadDollSleeve");
                cover.SetColor(BaseColor, Color.Lerp(Ink, Paper, .26f));
            }
            var slots = new Material[(piece.Mesh ? piece.Mesh : mesh).subMeshCount];
            for (int i = 0; i < slots.Length; ++i) slots[i] = cover;
            piece.Shell.sharedMaterials = slots;
            piece.Shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            piece.Shell.receiveShadows = false;
            pieces.Add(piece);
        }

        private bool Interrupted()
        {
            if (CanPerform == null || CanPerform(this)) return false;
            if (Rushed != null) Leapt = false;
            gameObject.SetActive(false);
            Destroy(gameObject);
            return true;
        }

        // 在抬脸前和本帧操作完成后各核一次。射击、用药或开界面时，不能留一帧盖住准星的黑幕。
        private void LateUpdate()
        {
            if (Interrupted() || !Leapt || Rushed == null) return;
            // 同一帧的开枪等输入也可能晚于 Pose。等输入处理完、画面即将呈现时才记这一次。
            var seen = Rushed;
            Rushed = null;
            seen(this);
            if (watcher) MyriadSounds.Equipment("B07", watcher.position);
        }

        private void Update()
        {
            if (Interrupted()) return;
            float age = Time.time - born;
            if (age >= life) { Destroy(gameObject); return; }
            Pose(age);
            if (burnt || age < Scream * life) return;
            burnt = true;
            Burning?.Invoke(transform.position + Vector3.up * .55f);
        }

        private void Pose(float age)
        {
            float t = Mathf.Clamp01(age / life), burn = Mathf.Clamp01((t - Scream) / (1 - Scream));
            // 像翻页的走马灯，一格一格地动，两格之间纹丝不动。
            if (age >= step)
            {
                step = Mathf.Floor(age / Beat + 1) * Beat;
                bool awake = !calm && t >= Wake;
                float grow = awake ? Mathf.Clamp01((t - Wake) / (Scream - Wake)) : 0, off = 180;
                tall = 1 + 1.35f * grow * (2 - grow) + (awake ? UnityEngine.Random.Range(-.05f, .05f) : 0);
                if (watcher)
                {
                    Vector3 to = watcher.position - transform.position;
                    to.y = 0;
                    if (to.sqrMagnitude > .04f)
                    {
                        float aim = Quaternion.LookRotation(to).eulerAngles.y;
                        if (awake) yaw = Mathf.MoveTowardsAngle(yaw, aim, 36);
                        off = Mathf.Abs(Mathf.DeltaAngle(yaw, aim));
                    }
                }
                twist = awake ? side * (grow < .30f ? 0 : grow < .72f ? 21 : 43) + UnityEngine.Random.Range(-3f, 3f) : 0;
                // 背对着你时只看得见一头湿发。扭过来先是一张白脸，停一口气才点上眼睛。
                if (shown < 0 && !calm && off < 80) shown = age;
                Wear(shown < 0 ? -1 : t >= Scream ? 2 : age - shown < Unpainted ? 0 : 1);
                pose.localPosition = awake ? new Vector3(UnityEngine.Random.Range(-1f, 1f), 0, UnityEngine.Random.Range(-1f, 1f)) * .022f : Vector3.zero;
                pose.rotation = Quaternion.Euler(awake ? 5 + 11 * grow : 0, yaw, 0);
                pose.localScale = new Vector3(1 - .20f * (tall - 1), tall, 1 - .20f * (tall - 1));
            }
            var eye = GameCamera.Instance ? GameCamera.Instance.renderCamera : null;
            // 第一人称时替身就立在眼睛的位置，走出一步再让它现形。
            bool inside = eye && (eye.transform.position - transform.position - Vector3.up * .8f).sqrMagnitude < 1.3f;
            if (pose.gameObject.activeSelf == inside) pose.gameObject.SetActive(!inside);
            Char(burn * 1.22f - .14f);
            Pool(t);
            if (eye) Face(eye, inside, t, burn);
        }

        // 脸还没描完就先用描好的那张，不为它卡一下。
        private void Wear(int mood)
        {
            mood = Mathf.Min(mood, which - 1);
            if (mood < 0 || mood == face) return;
            if (mood == 1) MyriadSounds.Equipment("P14", transform.position);
            face = mood;
            visage.mainTexture = faces[mood];
            if (visage.HasProperty("_BaseMap")) visage.SetTexture("_BaseMap", faces[mood]);
        }

        private void Pool(float t)
        {
            if (pool == null) return;
            float r = Mathf.Lerp(.42f, .95f, Soft(0, Scream, t));
            Vector3 at = transform.position + Vector3.up * .045f;
            for (int i = 0; i < 4; ++i) pool.Points[i] = at + new Vector3(i % 2 * 2 - 1, 0, i / 2 * 2 - 1) * r;
            pool.Reshape();
            pool.Fill(new Color(.01f, .008f, .012f, .85f * Soft(1, .86f, t)));
            pool.Shown = true;
        }

        // 火从脚底往上走，前沿一线橘红，后面一段焦黑。
        private static Color Singe(Color paper, float high, float front, out float left)
        {
            float gap = high - front;
            left = Soft(-.035f, .015f, gap);
            return Color.Lerp(Coal.linear, Color.Lerp(Ink.linear, paper, Soft(.05f, .25f, gap)), Soft(.03f, .075f, gap));
        }

        private void Char(float front)
        {
            bool still = front <= -.13f;
            if (still && lit) return;
            lit = still;
            foreach (var piece in pieces)
            {
                float left;
                if (!piece.Mesh) { piece.Shell.enabled = piece.Mid / height > front; continue; }
                for (int i = 0; i < piece.Now.Length; ++i)
                {
                    var c = Singe(piece.Shade[i], piece.High[i] / height, front, out left);
                    c.a = left;
                    piece.Now[i] = still ? piece.Shade[i] : c;
                }
                piece.Mesh.SetColors(piece.Now);
            }
        }

        private void Face(Camera eye, bool inside, float t, float burn)
        {
            if (face < 0 || inside) { mask.Shown = false; return; }
            bool level = MyriadView.EyeLevel(eye);
            // 脸糊在头顶偏前，永远正对着看他的人。张嘴的那一下往你这边扑。
            Vector3 head = pose.TransformPoint(Vector3.up * height * .84f), back = -eye.transform.forward;
            if (leap && t >= Scream)
            {
                // 起火这一刻人还看着它，才扑得上来。转头走开的人只听见背后纸响。
                if (Flying || MyriadView.InFrame(eye, head)) { Rush(eye, head, level, (t - Scream) * life); return; }
                leap = false;
            }
            float lunge = burn * burn, half = .40f * (1 + .50f * lunge), up = half * Tall / Wide;
            head += back * ((level ? .34f : .75f) + lunge) - eye.transform.up * .05f;
            Quaternion roll = Quaternion.AngleAxis(twist, back);
            Vector3 x = roll * eye.transform.right * half, y = roll * eye.transform.up * up;
            for (int i = 0; i < mask.Points.Length; ++i)
            {
                float a = i % Cols * 2f / (Cols - 1) - 1, b = i / Cols * 2f / (Rows - 1) - 1;
                // 头发和下巴比额头晚半步，歪头时往下坠。
                Vector3 sag = Vector3.down * (.10f * (1 - b) * (1 - b) * Mathf.Abs(twist) / 43 * half);
                mask.Points[i] = head + x * a + y * (b - .24f) + sag;
                float left, grain = Mathf.PerlinNoise(a * 2.3f + 5, b * 2.7f + 9) - .5f;
                var c = Singe(Color.white, (b + 1) * .5f + grain * .42f, (burn - .42f) * 2.05f - .14f, out left);
                c.a = left;
                mask.Tints[i] = c;
            }
            mask.Reshape();
            mask.Recolor();
            mask.Shown = true;
        }

        // 起火那一下，脸从身子上直扑到镜头跟前，停一口气，碎成纸片往四面飞。前后不到半秒。
        private const float Fly = .11f, Stare = .15f, Tear = .19f;

        // 碎片的角各挪一点，拼着时严丝合缝，飞开后不是一样大的方块。
        private static Vector2 Corner(int x, int y)
        {
            bool side = x == 0 || x == Across, end = y == 0 || y == Down;
            return new Vector2((x + (side ? 0 : Lot(x * 7 + y * 31) - .5f) * .84f) / Across, (y + (end ? 0 : Lot(x * 17 + y * 5) - .5f) * .84f) / Down);
        }

        private static float Lot(int i) { return Mathf.Repeat(Mathf.Sin((i + 1) * 12.9898f) * 43758.547f, 1); }

        private void Rush(Camera eye, Vector3 from, bool level, float age)
        {
            if (rush == null)
            {
                var flat = BossRushFxKit.GetMaterial(BossRushFxBlend.Alpha, Texture2D.whiteTexture, BossRushFxKit.GainSoft);
                dark = new BossRushGroundSheet(transform, "Dark", flat, 1, 2, 2, 71);
                rush = new BossRushGroundSheet(transform, "Rush", visage, Across * Down, 2, 2, 73);
                for (int i = 0; i < rush.Uv.Length; ++i)
                    rush.Uv[i] = Corner(i / 4 % Across + i % 2, i / 4 / Across + i % 4 / 2);
                mask.Shown = false;
                // 人物血条仍由官方 HUD 绘制。以屏高为尺，从角色另一侧扑来，途中不因角色过中线而变向。
                // 第一人称没有头顶血条，沿正中来。窄屏优先保留整张脸的外缘。
                if (!level && watcher)
                {
                    float bar = (eye.WorldToViewportPoint(watcher.position + Vector3.up * 1.6f).x - .5f) * eye.aspect;
                    float room = Mathf.Clamp(eye.aspect * .5f - .34f, 0, .33f);
                    landingX = (bar >= 0 ? -1 : 1) * Mathf.Clamp(.389f - Mathf.Abs(bar), 0, room);
                }
            }
            // 第一人称站在屋里，三米外常常已经是墙，贴到一臂之内才不会被墙挡掉半张脸。
            var view = eye.transform;
            float close = level ? .75f : 3f;
            float fly = Mathf.Clamp01(age / Fly), tear = Mathf.Clamp01((age - Fly - Stare) / Tear), gone = 1 - Soft(.25f, 1, tear);
            float far = Mathf.Max(close, Vector3.Dot(from - view.position, view.forward));
            // 越近越快：距离按倒数插值，画面上的大小就是匀着涨的。
            float depth = 1 / Mathf.Lerp(1 / far, 1 / close, fly * fly);
            Vector3 aside = view.InverseTransformPoint(from) / far, shake = age > Fly && tear <= 0 ? (Vector3)UnityEngine.Random.insideUnitCircle * .010f : Vector3.zero;
            float tan = Mathf.Tan(eye.fieldOfView * .5f * Mathf.Deg2Rad);
            aside = Vector3.Lerp(new Vector3(aside.x, aside.y, 1), new Vector3(2f * tan * landingX, -.02f, 1), fly * fly) + shake;
            Vector3 at = view.TransformPoint(aside * depth);
            float up = Mathf.Lerp(.40f * Tall / Wide, close * tan * 1.30f, fly) * (1 + .10f * tear);
            var roll = Quaternion.AngleAxis(twist * (1 - .55f * fly), -view.forward);
            Vector3 x = roll * view.right * (up * Wide / Tall), y = roll * view.up * up;
            for (int i = 0; i < rush.Points.Length; ++i)
            {
                int cell = i / 4;
                float cx = (cell % Across + .5f) * 2 / Across - 1, cy = (cell / Across + .5f) * 2 / Down - 1;
                float lot = Lot(cell), lean = (lot - .5f) * 150 * tear;
                float sx = rush.Uv[i].x * 2 - 1 - cx, sy = rush.Uv[i].y * 2 - 1 - cy, c = Mathf.Cos(lean * Mathf.Deg2Rad), s = Mathf.Sin(lean * Mathf.Deg2Rad);
                float apart = 1 + tear * (.55f + .9f * lot), curl = 1 - .55f * tear * lot;
                rush.Points[i] = at + x * (cx * apart + (sx * c - sy * s) * curl) + y * (cy * apart - .25f * tear * tear + (sx * s + sy * c) * curl);
                var tint = Color.Lerp(Color.white, Color.Lerp(Coal.linear, Ink.linear, tear), Soft(0, .55f, tear * (.6f + lot)));
                tint.a = gone;
                rush.Tints[i] = tint;
            }
            rush.Reshape();
            rush.Recolor();
            rush.Shown = gone > 0;
            Vector3 behind = view.position + view.forward * (close * 1.13f);
            float tallScreen = (close * 1.13f) * tan * 1.5f;
            for (int i = 0; i < 4; ++i) dark.Points[i] = behind + view.right * ((i % 2 * 2 - 1) * tallScreen * eye.aspect) + view.up * ((i / 2 * 2 - 1) * tallScreen);
            dark.Reshape();
            // 从头一帧就压到底，接住让开的那层黑幕，屋子不会先亮一下。
            dark.Fill(new Color(.004f, .002f, .004f, .94f * gone));
            dark.Shown = gone > 0;
            if (age >= Fly && gone > 0) Leapt = true;
        }

        private void OnDestroy()
        {
            rush?.Dispose();
            dark?.Dispose();
            mask?.Dispose();
            pool?.Dispose();
            foreach (var piece in pieces) if (piece.Mesh) Destroy(piece.Mesh);
            foreach (var paint in owned) if (paint) Destroy(paint);
        }
    }
}
