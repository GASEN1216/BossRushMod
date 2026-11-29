// ============================================================================
// ZhurongFlameTextures.cs - 祝融喷火器自己的火团 / 烟团序列帧（程序化生成，预乘 RGBA）
// ============================================================================
// 2026-11-29 owner：「不依赖游戏已有的火焰粒子特效，做得更像喷火器，要最像的」。
// 两张贴图都是 4×4 共 16 帧，帧与帧首尾相接（噪声相位绕一圈），可以按固定帧率循环：
//   - 火团（512²，每帧 128 px）：域扭曲 fBm 噪声定外形与内部纹理，「温度」查表成发光色
//     （暗红 → 红橙 → 橙 → 橙黄 → 黄 → 白热）；火边薄而焦、亮芯透光。
//     各向同性：不带「火舌朝上」之类的方向，拉伸粒子沿速度拉长时不依赖 Unity 把贴图哪条边当前进方向。
//   - 烟团（256²，每帧 64 px）：同一套噪声，灰度，上亮下暗一点，有体积；RGB 存的是 0.83 倍的明暗，
//     ZhurongFlameFx 给烟的顶点色乘回 SmokeShadeScale 的倒数。
// 贴图口径：预乘（BossRushFxBlend.Premultiplied）——RGB 是「发出的光」，A 是「挡住背后多少」，线性空间的值；
//   存成 sRGB 贴图（RGB 过 LinearToGamma 查表，A 原样），采样时硬件换回线性，暗部不掉色阶。
// 与离线原型（2026-11-29 numpy 版 tex.py）逐式一致：梯度噪声的整数哈希、五次平滑、fBm 的种子与倍频、温度色表都相同。
//
// 生成时机（AGENTS §4.12）：只在主角手上拿着祝融、火焰特效建出来之后才生成，进程内只生成一次。
//   不喷的时候按帧分摊（每帧预算 BuildBudgetMilliseconds，按行推进），约半秒多完成；
//   没生成完就开喷时把这一帧的预算提到 FiringBuildBudgetMilliseconds，仍按帧推进、不当帧补完
//   （CR-2026-11-29-003：当帧补完冷启动要 100 ms 以上）。同一帧里几处一起要贴图，合计也不超过当帧预算。
// 卸载路径：NewWeaponRuntime 的清理调 ResetStaticCaches 销毁贴图（HideAndDontSave，切场景不会自动回收）。
// ============================================================================

using UnityEngine;

namespace BossRush
{
    internal static class ZhurongFlameTextures
    {
        internal const int Tiles = 4;
        internal const int FrameCount = Tiles * Tiles;
        internal const int FlameFrameSize = 128;
        internal const int SmokeFrameSize = 64;
        /// <summary>烟团 RGB 存的是「明暗 × 这个数」（明暗最高 1.2，存进 8 位前压到 1 以内）。</summary>
        internal const float SmokeShadeScale = 1f / 1.2f;
        /// <summary>不喷的时候每帧最多花多少毫秒生成。</summary>
        internal const float BuildBudgetMilliseconds = 3f;
        /// <summary>贴图没好就开喷时每帧最多花多少毫秒生成（约 0.3 秒补完，这段时间火流不画）。</summary>
        internal const float FiringBuildBudgetMilliseconds = 6f;

        private const float Tau = 6.2831853f;
        private const int GammaLutSize = 4096;

        // 火团参数（与原型 FLAME 相同；lift / tongue / center_drop 置 0、v_squash 置 1 即各向同性）
        private const float FlameWarpFreq = 1.1f;
        private const float FlameLoopRadius = 0.6f;
        private const float FlameWarp = 0.38f;
        private const float FlameEdgeFreq = 1.5f;
        private const float FlameDetailFreq = 2f;
        private const float FlameEdgeAmp = 0.5f;
        private const float FlameInner = 0.15f;
        private const float FlameOuter = 1f;
        private const float FlameCoreRadius = 0.9f;
        private const float HeatBase = 0.12f;
        private const float HeatDetail = 0.85f;
        private const float HeatCore = 0.3f;
        private const float HeatPower = 1.1f;
        private const float AlphaBase = 0.3f;
        private const float AlphaCool = 0.15f;
        /// <summary>帧边缘几成内羽化到 0：贴图压缩出的低级 mip 不串到相邻帧。</summary>
        private const float FrameEdgeFeather = 0.06f;

        // 温度 → 发光色（线性空间）
        private static readonly float[] RampT = { 0f, 0.14f, 0.32f, 0.52f, 0.72f, 0.88f, 1f };
        private static readonly float[] RampR = { 0f, 0.10f, 0.62f, 1f, 1f, 1f, 1f };
        private static readonly float[] RampG = { 0f, 0.006f, 0.05f, 0.2f, 0.45f, 0.76f, 0.95f };
        private static readonly float[] RampB = { 0f, 0f, 0f, 0.008f, 0.05f, 0.25f, 0.72f };

        private static Texture2D flame;
        private static Texture2D smoke;
        private static Color32[] pending;
        private static int stage;
        private static int nextRow;
        private static int uploadAfterFrame = -1;
        // 当帧预算记账：同一帧里 Update、开喷火球、命中、溅火都可能来要贴图，合计不超过其中最大的那份预算
        private static int budgetFrame = -1;
        private static float budgetSpentMilliseconds;
        private static float[] gradX;
        private static float[] gradY;
        private static byte[] gammaLut;
        // 每帧的相位：cos / sin(θ)、(θ+1)、(θ+1.7)、(θ+2.1)，θ = 2π·k / 16
        private static float[] phaseCos;
        private static float[] phaseSin;

        internal static bool Ready
        {
            get { return flame != null && smoke != null; }
        }

        internal static Texture2D Flame
        {
            get { return flame; }
        }

        internal static Texture2D Smoke
        {
            get { return smoke; }
        }

        /// <summary>
        /// 推进生成：budgetMilliseconds &gt; 0 时这一帧合计最多花这么久（同一帧里多处调用共用一份预算，按行推进）；
        /// ≤ 0 时当场生成完，生产代码不这样调。返回是否两张都好了。
        /// </summary>
        internal static bool Build(float budgetMilliseconds)
        {
            if (Ready) return true;
            bool budgeted = budgetMilliseconds > 0f;
            float allowance = budgetMilliseconds;
            if (budgeted)
            {
                int frame = Time.frameCount;
                if (frame == uploadAfterFrame) return false;
                if (frame != budgetFrame)
                {
                    budgetFrame = frame;
                    budgetSpentMilliseconds = 0f;
                }
                allowance = budgetMilliseconds - budgetSpentMilliseconds;
                if (allowance <= 0f) return false;
            }
            float start = Time.realtimeSinceStartup;
            try
            {
                EnsureTables();
                while (stage < 2)
                {
                    int frameSize = stage == 0 ? FlameFrameSize : SmokeFrameSize;
                    int size = frameSize * Tiles;
                    if (pending == null || pending.Length != size * size)
                    {
                        pending = new Color32[size * size];
                        nextRow = 0;
                    }
                    while (nextRow < size)
                    {
                        FillRow(stage == 0, nextRow, frameSize, size);
                        nextRow++;
                        if (budgeted && nextRow < size && (Time.realtimeSinceStartup - start) * 1000f >= allowance) return false;
                        if (budgeted && nextRow == size)
                        {
                            // 纹理上传与 mip 生成不可拆，单独留一帧，不叠加逐行计算或下一张图。
                            uploadAfterFrame = Time.frameCount;
                            return false;
                        }
                    }
                    Texture2D texture = CreateTexture(stage == 0 ? "Zhurong_FlameSheet" : "Zhurong_SmokeSheet", size, pending);
                    if (stage == 0) flame = texture;
                    else smoke = texture;
                    pending = null;
                    nextRow = 0;
                    stage++;
                    if (budgeted)
                    {
                        uploadAfterFrame = Time.frameCount;
                        return Ready;
                    }
                }
                return Ready;
            }
            finally
            {
                if (budgeted) budgetSpentMilliseconds += (Time.realtimeSinceStartup - start) * 1000f;
            }
        }

        private static Texture2D CreateTexture(string name, int size, Color32[] pixels)
        {
            // 第四个参数 false = sRGB 贴图：RGB 按 sRGB 存、采样时换回线性；A 不换
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true, false);
            texture.name = name;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);   // 生成 mip、释放 CPU 副本
            return texture;
        }

        /// <summary>填一行像素。贴图第 0 行在最下面；序列帧第 0 帧在左上角，所以帧号按「从上数第几行」算。</summary>
        private static void FillRow(bool isFlame, int y, int frameSize, int size)
        {
            int tileRowFromTop = Tiles - 1 - y / frameSize;
            float v = ((y % frameSize) + 0.5f) / frameSize * 2f - 1f;   // 上为正
            int rowBase = y * size;
            for (int x = 0; x < size; x++)
            {
                int k = tileRowFromTop * Tiles + x / frameSize;
                float u = ((x % frameSize) + 0.5f) / frameSize * 2f - 1f;
                pending[rowBase + x] = isFlame ? FlamePixel(u, v, k) : SmokePixel(u, v, k);
            }
        }

        private static Color32 FlamePixel(float u, float v, int k)
        {
            float c0 = phaseCos[k * 4], s0 = phaseSin[k * 4];
            float c1 = phaseCos[k * 4 + 1], s1 = phaseSin[k * 4 + 1];
            float c21 = phaseCos[k * 4 + 3], s21 = phaseSin[k * 4 + 3];
            float wx = Fbm(u * FlameWarpFreq + 3.1f + FlameLoopRadius * c0, v * FlameWarpFreq + 1.7f + FlameLoopRadius * s0, 2, 1f);
            float wy = Fbm(u * FlameWarpFreq + 8.3f + FlameLoopRadius * c21, v * FlameWarpFreq + 5.2f + FlameLoopRadius * s21, 2, 2f);
            float pu = u + FlameWarp * wx;
            float pv = v + FlameWarp * wy;
            float b = Fbm(pu * FlameEdgeFreq + 0.7f * c0, pv * FlameEdgeFreq + 0.7f * s0, 3, 4f);
            float d = Fbm(pu * FlameDetailFreq + 0.5f * c1, pv * FlameDetailFreq + 0.5f * s1, 4, 3f);
            float r = Mathf.Sqrt(u * u + v * v);
            float m = 1f - SmoothStep(FlameInner, FlameOuter, r - FlameEdgeAmp * b);
            float core = Mathf.Pow(Mathf.Clamp01(1f - r / FlameCoreRadius), 1.5f);
            float heat = Mathf.Pow(m, 0.8f) * Mathf.Clamp01(HeatBase + HeatDetail * (d + 0.3f) + HeatCore * core);
            heat = Mathf.Pow(Mathf.Clamp01(heat), HeatPower);
            float alpha = m * Mathf.Clamp01(AlphaBase + AlphaCool * (1f - heat)) * SmoothStep(0f, 0.5f, m);
            float edge = FrameEdge(u, v);
            float red, green, blue;
            Ramp(heat, out red, out green, out blue);
            return new Color32(Gamma(red * edge), Gamma(green * edge), Gamma(blue * edge), Linear(alpha * edge));
        }

        private static Color32 SmokePixel(float u, float v, int k)
        {
            float c0 = phaseCos[k * 4], s0 = phaseSin[k * 4];
            float c17 = phaseCos[k * 4 + 2], s17 = phaseSin[k * 4 + 2];
            float wx = Fbm(u * 0.9f + 13.1f + 0.5f * c0, v * 0.9f + 4.7f + 0.5f * s0, 3, 5f);
            float wy = Fbm(u * 0.9f + 2.3f + 0.5f * c17, v * 0.9f + 9.2f + 0.5f * s17, 3, 6f);
            float pu = u + 0.45f * wx;
            float pv = v + 0.45f * wy;
            float d = Fbm(pu * 1.5f + 0.5f * c0, pv * 1.5f + 0.5f * s0, 4, 7f);
            float r = Mathf.Sqrt(u * u + v * v);
            float m = 1f - SmoothStep(0.1f, 0.9f, r - 0.6f * d);
            float density = m * Mathf.Clamp01(0.55f + 0.9f * d);
            float alpha = Mathf.Clamp01(density) * SmoothStep(0f, 0.3f, m) * FrameEdge(u, v);
            float shade = Mathf.Clamp(0.75f + 0.6f * (d + 0.15f) + 0.25f * v, 0.4f, 1.2f);
            byte grey = Gamma(alpha * shade * SmokeShadeScale);
            return new Color32(grey, grey, grey, Linear(alpha));
        }

        private static float FrameEdge(float u, float v)
        {
            return Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) / FrameEdgeFeather);
        }

        private static void Ramp(float t, out float r, out float g, out float b)
        {
            int i = 1;
            while (i < RampT.Length - 1 && t > RampT[i]) i++;
            float f = Mathf.Clamp01((t - RampT[i - 1]) / (RampT[i] - RampT[i - 1]));
            r = RampR[i - 1] + (RampR[i] - RampR[i - 1]) * f;
            g = RampG[i - 1] + (RampG[i] - RampG[i - 1]) * f;
            b = RampB[i - 1] + (RampB[i] - RampB[i - 1]) * f;
        }

        private static float SmoothStep(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        private static float Fbm(float x, float y, int octaves, float seed)
        {
            float sum = 0f;
            float amplitude = 0.5f;
            float frequency = 1f;
            for (int o = 0; o < octaves; o++)
            {
                sum += amplitude * GradientNoise(x * frequency + seed + o * 17.13f, y * frequency - seed * 0.7f + o * 9.71f);
                amplitude *= 0.5f;
                frequency *= 2f;
            }
            return sum;
        }

        /// <summary>2D 梯度噪声，约 [-0.7, 0.7]；五次平滑。</summary>
        private static float GradientNoise(float x, float y)
        {
            float fx0 = Mathf.Floor(x);
            float fy0 = Mathf.Floor(y);
            int ix = (int)fx0;
            int iy = (int)fy0;
            float fx = x - fx0;
            float fy = y - fy0;
            float n00 = Dot(ix, iy, fx, fy);
            float n10 = Dot(ix + 1, iy, fx - 1f, fy);
            float n01 = Dot(ix, iy + 1, fx, fy - 1f);
            float n11 = Dot(ix + 1, iy + 1, fx - 1f, fy - 1f);
            float ux = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            float uy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float nx0 = n00 + (n10 - n00) * ux;
            float nx1 = n01 + (n11 - n01) * ux;
            return nx0 + (nx1 - nx0) * uy;
        }

        /// <summary>32 位无符号整数哈希取第 8–15 位当梯度表下标（与原型逐位一致）。</summary>
        private static float Dot(int ix, int iy, float dx, float dy)
        {
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                int g = (int)((h >> 8) & 255u);
                return gradX[g] * dx + gradY[g] * dy;
            }
        }

        private static byte Gamma(float linear)
        {
            int index = (int)(Mathf.Clamp01(linear) * (GammaLutSize - 1) + 0.5f);
            return gammaLut[index];
        }

        private static byte Linear(float value)
        {
            return (byte)(Mathf.Clamp01(value) * 255f + 0.5f);
        }

        private static void EnsureTables()
        {
            if (gradX != null) return;
            gradX = new float[256];
            gradY = new float[256];
            for (int i = 0; i < 256; i++)
            {
                gradX[i] = Mathf.Cos(i * Tau / 256f);
                gradY[i] = Mathf.Sin(i * Tau / 256f);
            }
            gammaLut = new byte[GammaLutSize];
            for (int i = 0; i < GammaLutSize; i++)
            {
                gammaLut[i] = (byte)(Mathf.Clamp01(Mathf.LinearToGammaSpace(i / (float)(GammaLutSize - 1))) * 255f + 0.5f);
            }
            float[] offsets = { 0f, 1f, 1.7f, 2.1f };
            phaseCos = new float[FrameCount * 4];
            phaseSin = new float[FrameCount * 4];
            for (int k = 0; k < FrameCount; k++)
            {
                float theta = Tau * k / FrameCount;
                for (int j = 0; j < 4; j++)
                {
                    phaseCos[k * 4 + j] = Mathf.Cos(theta + offsets[j]);
                    phaseSin[k * 4 + j] = Mathf.Sin(theta + offsets[j]);
                }
            }
        }

        /// <summary>销毁两张贴图、丢掉生成到一半的进度（Mod 卸载路径）。下次拿到手上会重新生成。</summary>
        internal static void ResetStaticCaches()
        {
            if (flame != null) Object.Destroy(flame);
            if (smoke != null) Object.Destroy(smoke);
            flame = null;
            smoke = null;
            pending = null;
            stage = 0;
            nextRow = 0;
            uploadAfterFrame = -1;
            budgetFrame = -1;
            budgetSpentMilliseconds = 0f;
        }
    }
}
