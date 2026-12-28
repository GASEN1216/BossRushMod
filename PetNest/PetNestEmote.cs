// ============================================================================
// PetNestEmote.cs - 崽头顶的小表情，和它自己的叫声
// ============================================================================
// 崽不说人话（owner：不要 AI 感、NPC 不讲机制）：开心、想睡、想吃、害怕，各有一个小图标，配一声叫。
//   - 图标是代码画的墨团加鎏金笔画，不加美术资源；贴图按需画、随组件销毁，没有静态缓存；
//   - 出现、停住、淡掉，动作慢而稳，不弹；
//   - 叫声用官方角色语音（Char/Voice/vo_*），音高按崽的编号错开，每只嗓音都不一样，长大了会沉一点；
//   - 叫声只给玩家听，不经 AIMainBrain，不会把敌人招来。
// ============================================================================

using System;
using Duckov;
using UnityEngine;

namespace BossRush
{
    /// <summary>头顶表情。</summary>
    internal enum PetNestMood
    {
        Heart,
        Note,
        Sleep,
        Alert,
        Ask,
        Food,
        Sweat,
        Angry,
        Star,
    }

    /// <summary>崽的嗓音。</summary>
    internal static class PetNestVoice
    {
        /// <summary>叫一声；surprised 用惊叫那一条。失败只是少一声，不影响别的。</summary>
        internal static void Speak(CharacterMainControl self, PetNestPetRecord pet, bool surprised)
        {
            if (self == null || pet == null || !self.gameObject.activeInHierarchy) return;
            object instance;
            Exception error;
            if (!BossRushOfficialAudio.TryPost("Char/Voice/vo_" + Species(self, pet) + (surprised ? "_surprise" : "_normal"),
                self.gameObject, out instance, out error) || instance == null) return;
            BossRushOfficialAudio.TrySetEventPitch(instance, Pitch(pet), out error);
        }

        private static string Species(CharacterMainControl self, PetNestPetRecord pet)
        {
            // 自家三个 Boss 借的是官方角色的身体，嗓音另配：龙崽像小兽，女巫像小鸦
            if (pet.lineageKey == DragonKingConfig.BossNameKey
                || pet.lineageKey == DragonDescendantConfig.BOSS_NAME_KEY) return "wolf";
            if (pet.lineageKey == PhantomWitchConfig.BossNameKey) return "crow";
            return self.AudioVoiceType.ToString().ToLowerInvariant();
        }

        /// <summary>奶声奶气，每只不同，越长大越沉。</summary>
        internal static float Pitch(PetNestPetRecord pet)
        {
            int hash = 17;
            string id = pet.id ?? string.Empty;
            for (int i = 0; i < id.Length; i++) hash = unchecked(hash * 31 + id[i]);
            return 1.34f + (hash & 15) * 0.014f - Mathf.Clamp(pet.level, 1, PetNestTuning.PetMaxLevel) * 0.016f;
        }
    }

    /// <summary>头顶表情牌。一只崽一块，反复用。</summary>
    internal sealed class PetNestEmote : MonoBehaviour
    {
        private const int TextureSize = 96;
        private const float InSeconds = 0.22f;
        private const float OutSeconds = 0.4f;
        private const float WorldSize = 0.85f;

        private Transform _head;
        private Transform _scaleSource;
        private Transform _plate;
        private Material _material;
        private MeshRenderer _renderer;
        private readonly Texture2D[] _textures = new Texture2D[(int)PetNestMood.Star + 1];
        private float _time;
        private float _hold;

        internal static PetNestEmote For(CharacterMainControl self)
        {
            if (self == null || self.characterModel == null) return null;
            PetNestEmote emote = self.GetComponent<PetNestEmote>();
            if (emote != null) return emote;
            emote = self.gameObject.AddComponent<PetNestEmote>();
            emote._head = self.characterModel.HelmatSocket != null ? self.characterModel.HelmatSocket : self.characterModel.transform;
            emote._scaleSource = self.modelRoot != null ? self.modelRoot : self.transform;
            emote.enabled = false;
            return emote;
        }

        /// <summary>亮出一个表情，停 seconds 秒。已经亮着就直接换。</summary>
        internal void Show(PetNestMood mood, float seconds)
        {
            if (!EnsurePlate()) return;
            int index = (int)mood;
            if (_textures[index] == null) _textures[index] = PetNestEmotePainter.Create(mood, TextureSize);
            _material.mainTexture = _textures[index];
            _time = _renderer.enabled && enabled ? Mathf.Min(_time, InSeconds) : 0f;
            _hold = seconds;
            _renderer.enabled = true;
            enabled = true;
        }

        internal void Hide()
        {
            if (enabled && _time < InSeconds + _hold) _time = InSeconds + _hold;
        }

        private bool EnsurePlate()
        {
            if (_plate != null) return true;
            Material source = BossRushFxMaterials.Get(BossRushFxBlend.Alpha);
            if (source == null) return false;
            _material = new Material(source);
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plate.name = "PetNestEmote";
            Collider collider = plate.GetComponent<Collider>();
            if (collider != null) DestroyImmediate(collider);
            _plate = plate.transform;
            _plate.SetParent(transform, false);
            _renderer = plate.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            return true;
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (_plate == null || _head == null || camera == null) return;
            _time += Time.deltaTime;
            float show = BossRushUI.EaseOut(Mathf.Clamp01(_time / InSeconds));
            float hide = Mathf.Clamp01((_time - InSeconds - _hold) / OutSeconds);
            if (hide >= 1f)
            {
                _renderer.enabled = false;
                enabled = false;
                return;
            }
            float unit = Mathf.Clamp(_scaleSource.lossyScale.y, 0.5f, 1.4f);
            _plate.position = _head.position + Vector3.up * ((0.86f + 0.1f * show + 0.12f * hide) * unit);
            _plate.rotation = camera.transform.rotation;
            _plate.localScale = Vector3.one * (WorldSize * Mathf.Lerp(0.7f, 1f, show));
            Color color = Color.white;
            color.a = show * (1f - BossRushUI.SmoothStep(hide));
            _material.color = color;
        }

        private void OnDestroy()
        {
            if (_material != null) Destroy(_material);
            for (int i = 0; i < _textures.Length; i++)
                if (_textures[i] != null) Destroy(_textures[i]);
        }
    }

    /// <summary>表情图标的画师：墨团底，鎏金笔画。纯函数，不持有贴图。</summary>
    internal static class PetNestEmotePainter
    {
        private static readonly Color Ink = new Color(0.055f, 0.046f, 0.040f, 0.90f);
        private static readonly Color Gold = new Color(0.960f, 0.790f, 0.420f, 1f);
        private static readonly Color Cinnabar = new Color(0.860f, 0.200f, 0.130f, 1f);
        private static readonly Color Rim = new Color(0.788f, 0.635f, 0.290f, 0.80f);

        internal static Texture2D Create(PetNestMood mood, int size)
        {
            Color32[] pixels = new Color32[size * size];
            float soft = 2.4f / size;
            Color symbol = mood == PetNestMood.Heart || mood == PetNestMood.Angry ? Cinnabar : Gold;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float wobble = Noise(u * 3.1f + 7f, v * 3.1f + 3f) * 0.05f;
                    float plate = Mathf.Sqrt(u * u + v * v) - 0.84f + wobble;
                    Color color = Ink;
                    color.a *= Cover(plate, soft * 1.6f);
                    color = Over(color, Rim, Cover(Mathf.Abs(plate + 0.06f) - 0.018f - wobble * 0.3f, soft));
                    color = Over(color, symbol, Cover(Symbol(mood, u / 0.62f, v / 0.62f) + wobble * 0.5f, soft * 1.6f));
                    pixels[y * size + x] = color;
                }
            }
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = "PetNestEmote_" + mood;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>到笔画边缘的距离，里面是负的。</summary>
        private static float Symbol(PetNestMood mood, float x, float y)
        {
            switch (mood)
            {
                case PetNestMood.Heart: return Heart(x, y + 0.82f);
                case PetNestMood.Note:
                    return Min(Ellipse(x + 0.30f, y + 0.58f, 0.36f, 0.27f),
                        Stroke(x, y, 0.02f, -0.56f, 0.02f, 0.78f, 0.085f),
                        Stroke(x, y, 0.02f, 0.78f, 0.56f, 0.36f, 0.12f));
                case PetNestMood.Sleep:
                    return Mathf.Min(Zed(x + 0.22f, y + 0.18f, 0.48f, 0.105f), Zed(x - 0.52f, y - 0.52f, 0.27f, 0.08f));
                case PetNestMood.Alert:
                    return Mathf.Min(Taper(x, y, 0f, 0.80f, 0f, -0.24f, 0.19f, 0.09f), Circle(x, y + 0.68f, 0.145f));
                case PetNestMood.Ask:
                    return Min(Arc(x, y - 0.36f, 0.36f, 0.115f), Stroke(x, y, 0.02f, 0f, 0.02f, -0.28f, 0.105f), Circle(x - 0.02f, y + 0.68f, 0.135f));
                case PetNestMood.Food:
                {
                    // 一条小鱼：身子、尾巴、眼睛
                    float fish = Mathf.Min(Ellipse(x + 0.14f, y, 0.60f, 0.36f), Triangle(x, y));
                    return Mathf.Max(fish, -Circle(x + 0.46f, y - 0.08f, 0.075f));
                }
                case PetNestMood.Sweat:
                    return Mathf.Min(Circle(x, y + 0.24f, 0.40f), Taper(x, y, 0f, -0.06f, 0f, 0.84f, 0.36f, 0.015f));
                case PetNestMood.Angry:
                    return Min(Stroke(x, y, -0.72f, 0.26f, -0.20f, 0.20f, 0.10f), Stroke(x, y, -0.26f, 0.72f, -0.20f, 0.20f, 0.10f),
                        Mathf.Min(Stroke(x, y, 0.72f, -0.26f, 0.20f, -0.20f, 0.10f), Stroke(x, y, 0.26f, -0.72f, 0.20f, -0.20f, 0.10f)),
                        Mathf.Min(Stroke(x, y, 0.72f, 0.26f, 0.20f, 0.20f, 0.10f), Stroke(x, y, 0.26f, 0.72f, 0.20f, 0.20f, 0.10f)),
                        Mathf.Min(Stroke(x, y, -0.72f, -0.26f, -0.20f, -0.20f, 0.10f), Stroke(x, y, -0.26f, -0.72f, -0.20f, -0.20f, 0.10f)));
                default:
                {
                    // 四芒星
                    float ax = Mathf.Abs(x);
                    float ay = Mathf.Abs(y);
                    return (Mathf.Sqrt(ax) + Mathf.Sqrt(ay) - 0.94f) * 0.5f;
                }
            }
        }

        private static float Heart(float x, float y)
        {
            x = Mathf.Abs(x) * 0.62f;
            y *= 0.62f;
            float d;
            if (y + x > 1f)
            {
                d = Mathf.Sqrt(Square(x - 0.25f) + Square(y - 0.75f)) - 0.35355f;
            }
            else
            {
                float m = 0.5f * Mathf.Max(x + y, 0f);
                d = Mathf.Sqrt(Mathf.Min(x * x + Square(y - 1f), Square(x - m) + Square(y - m))) * Mathf.Sign(x - y);
            }
            return d / 0.62f;
        }

        private static float Zed(float x, float y, float s, float w)
        {
            return Min(Stroke(x, y, -s, s, s, s, w), Stroke(x, y, s, s, -s, -s, w), Stroke(x, y, -s, -s, s, -s, w));
        }

        /// <summary>问号上半截：一段四分之三圆弧。</summary>
        private static float Arc(float x, float y, float radius, float width)
        {
            float angle = Mathf.Atan2(y, x);
            if (angle < -Mathf.PI * 0.5f) angle += Mathf.PI * 2f;
            if (angle <= Mathf.PI * 1.06f) return Mathf.Abs(Mathf.Sqrt(x * x + y * y) - radius) - width;
            return Circle(x + radius, y, width);
        }

        private static float Triangle(float x, float y)
        {
            float k = Mathf.Clamp01((x - 0.28f) / 0.56f);
            return Mathf.Max(Mathf.Abs(y) - k * 0.42f, Mathf.Max(0.28f - x, x - 0.84f));
        }

        private static float Circle(float x, float y, float r)
        {
            return Mathf.Sqrt(x * x + y * y) - r;
        }

        private static float Ellipse(float x, float y, float a, float b)
        {
            return (Mathf.Sqrt(x * x / (a * a) + y * y / (b * b)) - 1f) * Mathf.Min(a, b);
        }

        private static float Stroke(float x, float y, float ax, float ay, float bx, float by, float width)
        {
            return Taper(x, y, ax, ay, bx, by, width, width * 0.8f);
        }

        /// <summary>一笔：从 a 粗到 b 细。</summary>
        private static float Taper(float x, float y, float ax, float ay, float bx, float by, float from, float to)
        {
            float dx = bx - ax;
            float dy = by - ay;
            float t = Mathf.Clamp01(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy));
            return Circle(x - ax - dx * t, y - ay - dy * t, Mathf.Lerp(from, to, t));
        }

        private static float Min(params float[] values)
        {
            float min = values[0];
            for (int i = 1; i < values.Length; i++) if (values[i] < min) min = values[i];
            return min;
        }

        private static float Square(float value)
        {
            return value * value;
        }

        private static float Cover(float distance, float soft)
        {
            return Mathf.Clamp01(0.5f - distance / soft);
        }

        private static Color Over(Color below, Color above, float cover)
        {
            float a = above.a * cover;
            float outA = a + below.a * (1f - a);
            if (outA <= 0.0001f) return below;
            Color result = (above * a + below * (below.a * (1f - a))) / outA;
            result.a = outA;
            return result;
        }

        private static float Noise(float x, float y)
        {
            return Mathf.PerlinNoise(x, y) * 2f - 1f;
        }
    }
}
