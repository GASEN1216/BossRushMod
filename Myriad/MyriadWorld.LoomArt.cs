using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace BossRush
{
    internal sealed partial class MyriadWorld
    {
        private Transform loomFray;

        // 画面随人进出，梁柱和地板留在原处托住散物。两个根都归万间本趟的 Rooms 管。
        private void DressLoom(Transform hall)
        {
            var frame = MyriadHouse.Child(hall.parent, "LoomStructure");
            frame.localPosition = hall.localPosition;
            frame.localRotation = hall.localRotation;
            frame.localScale = hall.localScale;
            var stone = MyriadHouse.Child(frame, "Frame", 6);
            var floor = MyriadHouse.Child(frame, "Walk", 7);
            LoomSurface(hall, "WovenGallery", g => g.WeaveHall(stone, floor));
            loomFray = LoomSurface(hall, "LostStitch", g => g.FrayedDoor());

            // 靠窗的两盏灯也照到角色。复用普通门灯的官方照明与回退路径。
            if (!Session) return;
            for (int s = -1; s <= 1; s += 2)
            {
                var lamp = new HouseLight
                {
                    Anchor = hall,
                    Point = new Vector3(-s * 2.56f, 1.82f, s * 3.47f),
                    Colour = s < 0 ? new Color(1.06f, .52f, .26f) : new Color(.44f, .72f, .98f)
                };
                lamp.Render(hall, Session, .85f, 6.8f);
            }
        }

        // 框外只留丝线和盘长结。印子贴地，吊穗悬空，不在可走区放门柱。
        private Transform LoomMark(Transform parent, bool isWeaver)
        {
            return LoomSurface(parent, isWeaver ? "WarpKnot" : "WeftKnot", g => g.WeaveToken(isWeaver));
        }

        private Transform LoomSurface(Transform parent, string name, Action<MyriadJoinery> build)
        {
            var part = Utensil(parent, name, Vector3.zero, build);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }
    }

    internal sealed partial class MyriadJoinery
    {
        private const int LoomInk = 0x30202A, VermilionSilk = 0xCF452C, IndigoSilk = 0x338BC4;
        private const int PaleGold = 0xFFD389, DeepGold = 0xBB6C29;
        private const float LoomTurn = 2 * Mathf.PI;

        private static void LoomBox(Transform parent, Vector3 center, Vector3 size)
        {
            var box = parent.gameObject.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
        }

        private void LoomTimber(Transform frame, float x, float y, float z, float w, float h, float d,
            int tint, int finish = 26)
        {
            Rail(x, y, z, w, h, d, tint, finish);
            LoomBox(frame, new Vector3(x, y, z), new Vector3(w, h, d));
        }

        internal void WeaveHall(Transform frame, Transform floor)
        {
            LoomBox(floor, new Vector3(0, -.12f, 0), new Vector3(6.56f, .24f, 12.56f));
            Rail(0, -.126f, 0, 6.56f, .228f, 12.56f, LoomInk);
            // 整块走面顶高为零。板缝下方有深色实底，平绣只做几个毫米厚的贴面。
            for (int plank = 0; plank < 36; ++plank)
            {
                float z = (plank - 17.5f) / 3f;
                float seam = ((plank * 7) % 13 - 6) * .383f;
                int tint = plank % 3 == 0 ? 0x885035 : plank % 3 == 1 ? 0x74432E : 0x78432A;
                MatPatch((-3 + seam) * .5f, 0, z, 3 + seam - .009f, .324f, tint, 3);
                MatPatch((3 + seam) * .5f, 0, z, 3 - seam - .009f, .324f, tint + 0x090500, 3);
            }
            WeaveCarpet();

            for (int s = -1; s <= 1; s += 2)
            {
                // 满墙为漆木背板，浅嵌丝绢与细木棂。帘子前的门槛可走到尽头。
                LoomTimber(frame, 3.14f * s, 1.36f, 0, .28f, 2.72f, 12.56f, 0x492A28, 3);
                LoomTimber(frame, 0, 1.36f, 6.14f * s, 6, 2.72f, .28f, LoomInk);
                LoomTimber(frame, 3.1f * s, 2.81f, 0, .43f, .18f, 12.65f, LoomInk);
                LoomTimber(frame, 0, 2.81f, 6.1f * s, 5.77f, .18f, .43f, LoomInk);
                LoomTimber(frame, 2.956f * s, .138f, 0, .122f, .276f, 12, 0x6A3026);
                LoomTimber(frame, 0, .138f, 5.956f * s, 5.78f, .276f, .122f, 0x6A3026);
                for (int j = -1; j <= 1; j += 2)
                {
                    LoomPier(frame, 2.868f * j, 5.836f * s);
                    LoomPier(frame, 2.868f * j, 1.322f * s);
                    LoomPier(frame, 1.341f * j, 5.836f * s);
                    WarpWindow(s, j);
                    SpindlePanel(s, j);
                }
                LoomTimber(frame, 0, 2.627f, 5.81f * s, 2.44f, .18f, .337f, 0x793929);
                Rail(0, 2.61f, 5.637f * s, 2.395f, .042f, .014f, Brass, 1);
                // 帘后的窄亮线在侧视角提示门缝。南北两端用不同绣纹。
                Rail(0, 1.38f, 5.98f * s, .09f, 2.19f, .045f, s < 0 ? 0xFFA758 : 0x7BD1FF, 27);
                LoomDrape(new Vector3(0, 0, s * 6), Vector3.right, Vector3.back * s, s);
            }
            // 西壁剩一束拉到一半的经线。东壁同一副空绷，只有漏针时露出金穗。
            for (int s = -1; s <= 1; s += 2)
            {
                LoomTimber(frame, 2.873f * s, 2.618f, 0, .263f, .194f, 2.391f, 0x743125);
                Rail(2.739f * s, 2.62f, 0, .016f, .033f, 2.174f, Brass, 1);
            }
            for (int i = -11; i <= 11; ++i)
            {
                float z = .092f * i, end = .49f + .26f * Mathf.Cos(i * .53f);
                Rail(-2.957f, 1.27f + end * .5f, z, .014f, 2.54f - end, .015f,
                    i % 3 == 0 ? 0xD58744 : 0xD1A473, 8);
                Rail(-2.948f, end, z, .041f, .105f, .046f, i % 3 == 0 ? Brass : Rose, 1);
            }
        }

        private void LoomPier(Transform frame, float x, float z)
        {
            LoomTimber(frame, x, 1.33f, z, .253f, 2.66f, .253f, 0x812F22);
            LoomTimber(frame, x, .212f, z, .354f, .424f, .354f, 0x463945, 24);
            LoomTimber(frame, x, 2.594f, z, .39f, .25f, .39f, 0x582529);
            Rail(x, .441f, z, .327f, .045f, .327f, Brass, 1);
            Rail(x, 2.434f, z, .297f, .057f, .297f, Brass, 1);
            Rail(x, 2.568f, z, .401f, .031f, .401f, DeepGold, 1);
        }

        // 侧墙四组绢灯。上下横栏夹着斜编的棂花，近端枣红，远端月白。
        private void WarpWindow(int side, int end)
        {
            float z = end * 3.537f;
            int light = end < 0 ? 0xFFBF71 : 0x96C2DD;
            for (int i = -3; i <= 3; ++i)
            {
                float at = z + i * .55f;
                Rail(side * 2.99f, 1.51f, at, .029f, 1.78f, .488f, light, 27);
                for (int j = -1; j <= 1; j += 2)
                {
                    Rail(side * 2.957f, 1.51f, at + .236f * j, .047f, 1.838f, .031f, LoomInk);
                    Rail(side * 2.944f, 1.51f + j * .634f, at, .056f, .054f, .453f, 0x542729);
                }
                Rail(side * 2.929f, 1.51f, at, .04f, .417f, .039f, 0x582620);
                Rail(side * 2.929f, 1.51f, at, .037f, .036f, .426f, 0x582620);
                for (int k = 0; k < 4; ++k)
                {
                    float a = k * Mathf.PI * .5f + .25f * Mathf.PI;
                    Rail(side * 2.94f, 1.51f + .154f * Mathf.Cos(a), at + .154f * Mathf.Sin(a),
                        .042f, .028f, .319f, 0x682F23, 26, k * 90 + 45);
                }
            }
            for (int i = -1; i <= 1; i += 2)
            {
                Rail(side * 2.946f, 1.51f + i * .927f, z, .114f, .108f, 3.96f, 0x753326);
                Rail(side * 2.884f, 1.51f + i * .916f, z, .018f, .018f, 3.92f, Brass, 1);
            }
        }

        // 两侧门联用织线分栏，主色与地面绣线一一对应。
        private void SpindlePanel(int side, int end)
        {
            float x = side * 2.078f;
            for (int i = -3; i <= 3; ++i)
            {
                float y = 1.502f + i * .257f;
                Rail(x, y, 5.969f * end, 1.062f, .225f, .075f, i == 0 ? 0xDF9C55 :
                    end < 0 ? (i % 2 == 0 ? 0x772820 : 0xBD482B) : (i % 2 == 0 ? 0x174552 : 0x337080), 8);
                Rail(x, y, 5.927f * end, .71f, .017f, .016f, PaleGold, 8);
            }
            for (int j = -1; j <= 1; j += 2)
            {
                Rail(x + .361f * j, 1.502f, 5.913f * end, .051f, 1.903f, .046f, 0x542125);
                Rail(x, 1.502f + j * .979f, 5.936f * end, 1.146f, .102f, .132f, 0x793328);
            }
        }

        private void MatPatch(float x, float y, float z, float width, float depth, int rgb, int recipe = 8)
        {
            Face(new Vector3(x, y, z), Vector3.forward * (depth * .5f),
                Vector3.right * (width * .5f), Dye(rgb, recipe));
        }

        private void WeaveCarpet()
        {
            // 两色绣带迎面相接。借丝带本身标出两端，不在地上画字。
            for (int s = -1; s <= 1; s += 2)
            {
                int baseDye = s < 0 ? 0x852423 : 0x15476A;
                int edge = s < 0 ? 0xCA5331 : 0x397DA2;
                MatPatch(0, .008f, 2.93f * s, 2.37f, 5.86f, baseDye);
                MatPatch(0, .012f, 2.93f * s, 1.61f, 5.86f, s < 0 ? 0xA43422 : 0x24557A);
                for (int f = -1; f <= 1; f += 2)
                {
                    MatPatch(f * 1.133f, .015f, 2.93f * s, .055f, 5.86f, PaleGold);
                    MatPatch(f * .826f, .015f, 2.93f * s, .037f, 5.86f, PaleGold);
                    for (int j = 0; j < 16; ++j)
                    {
                        float z = s * (.184f + .366f * j);
                        MatPatch(f * .978f, .015f, z, .185f, .251f, edge);
                        MatPatch(f * .978f, .018f, z, .073f, .111f, j % 4 == 0 ? PaleGold : baseDye);
                    }
                }
                for (int i = 0; i < 3; ++i)
                {
                    float h = (1.68f + i * 1.391f) * s;
                    FlatStitch(0, h, .54f, .022f, edge, 4);
                    FlatStitch(0, h, .435f, .019f, PaleGold, 4);
                    FlatStitch(0, h, .211f, .053f, edge, s < 0 ? 4 : 8);
                    MatPatch(0, .021f, h, .11f, .11f, PaleGold);
                }
            }
            FlatStitch(0, 0, .982f, .058f, LoomInk, 40);
            FlatStitch(0, 0, .92f, .053f, PaleGold, 40);
            FlatStitch(0, 0, .818f, .024f, PaleGold, 40);
            for (int i = 0; i < 8; ++i)
            {
                float t = i * LoomTurn / 8;
                FlatStitch(.471f * Mathf.Cos(t), .471f * Mathf.Sin(t), .179f,
                    .06f, i % 2 == 0 ? PaleGold : 0xF8A13B, 4);
            }
            FlatStitch(0, 0, .219f, .059f, PaleGold, 8);
        }

        private void FlatStitch(float x, float z, float radius, float width, int rgb, int count, bool loose = false)
        {
            var tint = Dye(rgb, loose ? 27 : 8);
            Vector3 StitchPoint(int i, float r)
            {
                float angle = (i % count) * LoomTurn / count;
                return new Vector3(x + Mathf.Cos(angle) * r, .026f, z + Mathf.Sin(angle) * r);
            }
            int gap = loose ? 2 : 0;
            for (int i = gap; i < count - gap; ++i)
                Face(StitchPoint(i, radius), StitchPoint(i, radius - width),
                    StitchPoint(i + 1, radius - width), StitchPoint(i + 1, radius), tint);
        }

        internal void FrayedDoor()
        {
            LoomDrape(Vector3.right * 3, Vector3.forward, Vector3.left, 0);
            // 绣圈向毯边退半步，开口朝东。两根线从缺口散出来，随残帘一起显隐。
            FlatStitch(1.97f, 0, .494f, .062f, PaleGold, 32, true);
            for (int i = 0; i < 12; ++i)
            {
                float x = 1.234f + i * .139f;
                MatPatch(x, .035f, .068f * Mathf.Sin(i * .74f), .095f, .048f, 0xFFDC8B, 27);
                if (i >= 5)
                    MatPatch(x, .035f, .155f + .101f * Mathf.Cos(i * .60f), .077f, .033f, 0xFFAC37, 27);
            }
        }

        // 经线沿名义门宽取样。中间束起、下端放松，金帘破口按一束一束的丝下垂。
        private void LoomDrape(Vector3 origin, Vector3 across, Vector3 inward, int end)
        {
            bool torn = end == 0;
            int body = torn ? 0xDF8D25 : end < 0 ? VermilionSilk : IndigoSilk;
            int shade = torn ? 0xA45623 : end < 0 ? 0x8D2129 : 0x1C4D89;
            const int cols = 24, rows = 16;
            // 俯视镜头从东南看过来。南帘和东帘的外幅沿门楣翻到墙外，墙内的落点不动。
            int first = end > 0 ? 0 : -10;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 DrapePoint(int column, int row)
                {
                    float u = column / (float)cols;
                    if (row < 0)
                    {
                        // 两侧门楣的顶高都是 2.90，外沿距墙内面 .315。绢面略高于漆木压条。
                        float drop = Mathf.Max(0, -row - 3) / 7f;
                        float rib = Mathf.Cos(column * Mathf.PI / 3 + .64f * drop);
                        float fall = torn ? .73f + u * .85f + .22f * Mathf.Cos(column * 1.73f + side)
                            : 1.43f + .21f * u + .068f * Mathf.Sin(u * 8 + side);
                        float y = row >= -2 ? 2.939f + .017f * rib : 2.864f - drop * fall;
                        float depth = row == -1 ? .184f + .045f * rib : row == -2 ? -.316f
                            : -.371f - drop * .06f + rib * (.025f + .041f * drop);
                        float split = .032f + drop * drop * (torn ? .24f : .105f);
                        return origin + across * (side * Mathf.Lerp(split, 1.165f, u))
                            + Vector3.up * y + inward * depth;
                    }
                    float v = row / (float)rows;
                    float gather = Mathf.Sin(v * Mathf.PI * .83f);
                    float fold = Mathf.Cos(column * Mathf.PI / 3 + .69f * v) * (.045f + .035f * v);
                    float edge = .032f + (torn ? .247f : .114f) * gather * gather;
                    float height = torn ? 1.24f + .88f * u + .235f * Mathf.Cos(column * 1.73f + side)
                        : 2.278f + .077f * Mathf.Sin(8 * u + .62f * side) + .46f * fold;
                    return origin + across * (side * Mathf.Lerp(edge, 1.165f, u))
                        + Vector3.up * (2.595f - v * height) + inward * (.184f + .1f * gather + fold);
                }
                for (int i = 0; i < cols; ++i)
                    for (int j = first; j < rows; ++j)
                    {
                        bool braid = j == 1 || j == 14 || j == -9 || i == 0 || i == 22;
                        bool jacquard = (j >= 8 && j <= 12 && (i + j) % 6 == 0) ||
                            j == -5 - Math.Abs(i - 11) / 4;
                        int color = braid ? PaleGold : jacquard ? 0xF7B059 : (i + 1) % 6 < 3 ? body : shade;
                        // 外幅背着室内灯，用透光绢保留红金色和褶皱。
                        Color tint = Dye(color, j < 0 || (braid && (i == 0 || torn)) || jacquard ? 27 : 8);
                        var a = DrapePoint(i, j);
                        var b = DrapePoint(i + 1, j);
                        var c = DrapePoint(i + 1, j + 1);
                        var d = DrapePoint(i, j + 1);
                        Face(a, b, c, d, tint);
                        Face(d, c, b, a, tint);
                    }
                for (int k = 0; k < cols; k += torn ? 1 : 2)
                {
                    Vector3 p = DrapePoint(k, rows);
                    float length = torn ? .12f + .43f * Mathf.Abs(Mathf.Cos(k * 2.44f + side)) : .111f;
                    length = Mathf.Min(length, p.y - .036f);
                    var d = p - Vector3.up * length + across * (.014f * Mathf.Sin(k * 3));
                    SilkStrip(p, d, across * .008f, Dye(k % 3 == 0 ? PaleGold : body, 8));
                    if (first < 0)
                    {
                        var hem = DrapePoint(k, first);
                        var tip = hem - Vector3.up * (torn ? length : .157f);
                        SilkStrip(hem, tip, across * .011f, Dye(k % 3 == 0 ? PaleGold : body, 27));
                    }
                }
            }
        }

        private void SilkStrip(Vector3 a, Vector3 b, Vector3 half, Color tint)
        {
            Face(a - half, a + half, b + half, b - half, tint);
            Face(b - half, b + half, a + half, a - half, tint);
        }

        // 盘长结用四瓣和六瓣区分两端。绳面向后仰，保持俯视镜头下的轮廓。
        internal void WeaveToken(bool weaver)
        {
            int thread = weaver ? 0xFF4824 : 0x40C9FF;
            int tail = weaver ? VermilionSilk : IndigoSilk;
            FlatStitch(0, 0, .641f, .041f, thread, 32);
            FlatStitch(0, 0, .514f, .017f, PaleGold, 32);
            FlatStitch(0, 0, .371f, .068f, thread, weaver ? 4 : 8);
            for (int k = 0; k < 12; ++k)
            {
                float a = LoomTurn * k / 12;
                MatPatch(.716f * Mathf.Cos(a), .026f, .716f * Mathf.Sin(a), .059f, .059f, PaleGold, 27);
            }
            var spin = Quaternion.Euler(32, -28, 0);
            var centre = new Vector3(0, 1.235f, 0);
            Vector3 Bead(int strand, float a)
            {
                float radius = strand == 0 ? .305f + .087f * Mathf.Cos(a * (weaver ? 4 : 6)) : .213f;
                return centre + spin * new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius,
                    .049f * Mathf.Sin(a * 4 + strand * 3));
            }
            for (int strand = 0; strand < 2; ++strand)
            {
                var tint = Dye(strand == 0 ? thread : PaleGold, 27);
                for (int i = 0; i < 64; ++i)
                {
                    float a = i * LoomTurn / 64, b = (i + 1) * LoomTurn / 64;
                    Vector3 p = Bead(strand, a), q = Bead(strand, b);
                    Vector3 wide = spin * new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (strand == 0 ? .042f : .019f);
                    Vector3 next = spin * new Vector3(Mathf.Cos(b), Mathf.Sin(b), 0) * wide.magnitude;
                    Face(p - wide, p + wide, q + next, q - next, tint);
                    Face(q - next, q + next, p + wide, p - wide, tint);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 along = spin * Vector3.right;
                SilkStrip(centre + spin * new Vector3(-.155f, s * .155f, s * .009f),
                    centre + spin * new Vector3(.155f, -s * .155f, s * .009f), along * .028f, Dye(thread, 27));
                for (int i = 0; i < 5; ++i)
                {
                    Vector3 from = centre + spin * new Vector3((.088f + i * .017f) * s, -.206f, 0);
                    Vector3 tip = from + along * (.047f * s) - Vector3.up * (.43f + .045f * (i % 3));
                    SilkStrip(from, tip, along * .011f, Dye(i == 2 ? PaleGold : tail, i == 2 ? 27 : 8));
                }
            }
        }
    }
}
