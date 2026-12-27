// 末班编组站表面质感与光照核心。Unity 着色器和网页预览（tools/lastshift_art/look）编译的是同一份文件：
// 只用 HLSL 与 GLSL 的交集写法（不写 1.0h 后缀、不写 mul、标量不隐式扩成向量、数组下标用 int）。
// 外面要先准备好：half/float 类型名、lerp/frac/saturate、LS_DETAIL(uv, layer)、LSClassA/B/C、LS_LAYER_* 常量。
// 数据来源：tools/lastshift_art/surface.py 把离边距离、米制坐标、材质类别烘进顶点流；detail.py 生成细节层。

struct LSMaterial { half3 albedo; half3 normal; half gloss; half spec; half cavity; half thin; half glow; half glare; };   // thin：叶子和草，透光、不分正反面；glow：窗玻璃，夜里透出屋里的灯光；glare：太阳反光最亮到多少
struct LSLightIn { half3 direction; half3 sun; half shadow; half3 sky; half3 equator; half3 ground; half occlusion; };

half LSMin4(float4 v) { return min(min(v.x, v.y), min(v.z, v.w)); }
half LSLuma(half3 c) { return dot(c, half3(0.30, 0.59, 0.11)); }
half LSRamp(half a, half b, half v) { half t = saturate((v - a) / (b - a)); return t * t * (3.0 - 2.0 * t); }

// 由屏幕导数还原切线方向：细节法线不用另存一份切线
half3 LSBump(float3 pos, half3 n, float2 uv, half2 slope)
{
    float3 dx = ddx(pos), dy = ddy(pos);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 px = cross(dy, n), py = cross(n, dx);
    float3 t = px * ux.x + py * uy.x, b = px * ux.y + py * uy.y;
    float k = 1.0 / sqrt(max(max(dot(t, t), dot(b, b)), 1e-20));
    return normalize(n + (t * slope.x + b * slope.y) * k);
}

// world 世界坐标，pos 锚点坐标（车辆用自己的，静止物两者相同）；base 线性固有色；edge 到四条特征边的距离（凸正凹负）；surf = 米制 u、米制 v、类别 + 种子、逐顶点遮蔽
LSMaterial LSSurface(float3 world, float3 pos, half3 n, half3 base, float4 edge, float4 surf, half wet)
{
    LSMaterial o;
    int c = int(surf.z);
    half seed = surf.z - float(c);
    half4 A = LSClassA[c]; half4 B = LSClassB[c]; half4 C = LSClassC[c];
    float2 uv = surf.xy * (1.0 / 5.12);
    half4 d = LS_DETAIL(uv, A.x);
    half4 big = LS_DETAIL(float2(pos.x + pos.y * 0.37, pos.z - pos.y * 0.61) * (1.0 / 41.0), LS_LAYER_MACRO);
    float px = max(length(ddx(world)), length(ddy(world)));

    float4 inner = step(edge, float4(-0.0001, -0.0001, -0.0001, -0.0001));
    half convex = LSMin4(edge + inner * 200.0);
    half crease = max(LSMin4(abs(edge) + (1.0 - inner) * 200.0) - 0.002, 0.0);

    // 固有色：细节明暗、大片云斑、每件各差一点
    half tone = 1.0 + (d.r - 0.5) * 2.0 * A.y;
    half3 col = base * tone;
    col *= 0.93 + 0.14 * big.r;
    col *= 0.945 + 0.11 * frac(seed * 7.31);
    half up = saturate(n.y * 1.8 - 0.8);
    half bleach = (0.04 + 0.14 * big.g) * up * C.a;                       // 朝天的漆面被晒褪
    col = lerp(col, LSLuma(col) * half3(1.10, 1.04, 0.94) + half3(0.012, 0.011, 0.009), bleach);

    // 露底：凸边先磨掉，平面上只有零星几处。瓦楞板和砖的蒙版自己就是锈和灰缝
    half band = saturate(1.0 - convex * B.z);
    half mask;
    if (B.y < 0.0) mask = LSRamp(0.40 + 0.10 * C.a, 0.62 + 0.10 * C.a, d.g + (big.b - 0.5) * 0.24);     // C.a：瓦楞板 1（锈斑收一收）、砖缝 0
    else
    {
        half rough = d.g * 0.66 + big.b * 0.34;
        half reach = saturate(0.02 / max(px, 0.001));                     // 远到一个像素装不下磨损带时收掉，免得闪
        mask = saturate((rough + band * (0.30 + 0.34 * reach) - (1.03 - 0.42 * B.y)) * 6.0) * min(1.0, B.y * 3.0);
    }
    col = lerp(col, C.rgb * (0.80 + 0.40 * d.r) * (0.86 + 0.28 * big.a), mask);

    // 棱上一线高光似的亮边，凹角里压暗积灰
    half bevel = saturate(1.0 - convex / max(0.013, px * 1.15));
    col *= 1.0 + bevel * (0.20 + 0.12 * up) * (1.0 - mask);
    half groove = exp2(-crease * 17.0);
    o.cavity = 1.0 - 0.42 * groove;
    half3 grime = half3(0.225, 0.195, 0.150);
    col = lerp(col, grime * (0.55 + 0.6 * LSLuma(base)), groove * 0.20);

    // 朝上的面落灰，贴地的墙脚溅泥
    half dust = up * B.w * saturate(0.25 + 0.75 * big.a) * (1.0 - 0.6 * wet);
    col = lerp(col, half3(0.335, 0.300, 0.232), dust * 0.46);
    half low = saturate(1.0 - pos.y * 1.9) * step(-0.05, pos.y) * (1.0 - up);
    col = lerp(col, col * half3(0.66, 0.59, 0.50), low * low * (0.35 + 0.65 * big.b) * 0.62);

    half2 slope = (d.ba - half2(0.5, 0.5)) * 2.0 * A.z * 1.35;
    o.normal = A.z > 0.0 ? LSBump(world, n, uv, slope) : n;
    o.gloss = A.w * (1.0 - 0.55 * mask) * (1.0 - 0.5 * dust) * (0.82 + 0.36 * d.g);
    o.spec = B.x;

    // 雨：吸水的变深，朝上的面起一层水膜
    half film = wet * saturate(n.y * 1.4 - 0.15);
    col *= 1.0 - wet * (0.34 - 0.20 * A.w) * (0.55 + 0.45 * saturate(n.y + 0.4));
    // 雨后出太阳：水膜是一层柔亮，不是一片死白，所以反光收得宽、封顶压得低
    o.gloss = lerp(o.gloss, max(o.gloss, 0.62), film * (0.55 + 0.35 * big.r));
    o.spec = lerp(o.spec, max(o.spec, 0.045), film);
    o.glare = lerp(1.6, 0.28, film);
    o.normal = normalize(lerp(o.normal, n, film * 0.6));
    o.albedo = max(col, half3(0.0, 0.0, 0.0));
    o.thin = 0.0;
    o.glow = c == 20 ? LSRamp(0.22, 0.34, frac(seed * 5.71)) * (0.55 + 0.45 * frac(seed * 3.37)) * (0.55 + 0.45 * saturate(convex * 5.0)) : 0.0;     // 三成窗子是黑的
    return o;
}

// 植被：一片叶子只有几个像素大，不采叶脉；深浅靠逐叶固有色、圆冠法线和大片云斑
LSMaterial LSLeaf(float3 pos, half3 n, half3 base, half wet)
{
    LSMaterial o;
    half4 big = LS_DETAIL(pos.xz * (1.0 / 41.0), LS_LAYER_MACRO);
    o.albedo = base * (0.90 + 0.20 * big.r) * (1.0 - 0.20 * wet);
    o.normal = n;
    o.gloss = lerp(0.20, 0.62, wet);
    o.spec = 0.036;
    o.cavity = 1.0;
    o.thin = 1.0;
    o.glow = 0.0;
    o.glare = lerp(1.6, 0.6, wet);
    return o;
}

// 雨点落在水面上的圈：两层格子，每格一圈圈往外散。返回水面坡度
half2 LSRings(float2 p, float time)
{
    half2 s = half2(0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float2 q = p * (1.7 + 1.1 * float(k)) + float2(7.3, 3.1) * float(k);
        float2 cell = floor(q);
        float2 h = frac(sin(float2(dot(cell, float2(127.1, 311.7)), dot(cell, float2(269.5, 183.3)))) * 43758.5453);
        float age = frac(time * (0.85 + 0.5 * h.x) + h.y);
        float2 d = frac(q) - (float2(0.32, 0.32) + 0.36 * h);
        float r = length(d);
        float w = r - age * 0.36;
        half a = saturate(1.0 - abs(w) * 15.0) * (1.0 - age) * saturate(age * 9.0);
        s += d * (sin(w * 62.0) * a / max(r, 0.02));
    }
    return s;
}

// 静水（沉砂池、洗车池）：深色的水体，细浪顺着风一道道排过去；一阵风扫到哪片，哪片才碎碎地亮几下；下雨时起圈。
// 白天太阳正好照进镜头的角度，反光瓣必须又窄又有封顶：放宽一点，整池水就会亮成一块白板
LSMaterial LSWater(float3 pos, float time, half rain)
{
    LSMaterial o;
    float2 p = pos.xz;
    half4 big = LS_DETAIL(p * (1.0 / 17.0), LS_LAYER_MACRO);
    half4 gust = LS_DETAIL(p * (1.0 / 37.0) - float2(time * 0.012, time * 0.009), LS_LAYER_MACRO);
    // 浪峰弯弯曲曲，四道浪在各处强弱不同，不会交织成一片整齐的鱼鳞
    float2 q = p + 0.42 * sin(p.yx * float2(0.83, 0.71) + float2(0.7, 2.1)) + 0.17 * sin(p.yx * float2(2.05, 1.77) + float2(1.9, 0.4));
    half4 share = half4(0.55, 0.30, 0.30, 0.30) + half4(0.9, 1.4, 1.4, 1.4) * big;
    float2 s = float2(0.84, 0.54) * (cos(dot(q, float2(0.84, 0.54)) * 4.1 - time * 1.5) * 0.024 * share.r);
    s += float2(0.66, 0.75) * (cos(dot(q, float2(0.66, 0.75)) * 7.4 - time * 2.1) * 0.030 * share.g);
    s += float2(0.97, 0.24) * (cos(dot(q, float2(0.97, 0.24)) * 12.1 - time * 2.9) * 0.030 * share.b);
    s += float2(0.45, 0.89) * (cos(dot(q, float2(0.45, 0.89)) * 18.7 - time * 3.7) * 0.030 * share.a);
    half breeze = LSRamp(0.46, 0.76, gust.g);
    s *= lerp(0.75, 1.90, breeze);
    half2 ring = LSRings(p, time) * rain;
    s += float2(ring.x, ring.y) * 0.30;
    o.normal = normalize(half3(-s.x, 1.0, -s.y));
    o.albedo = lerp(half3(0.034, 0.058, 0.054), half3(0.056, 0.084, 0.072), big.r) * (1.0 + clamp(dot(s, float2(0.54, 0.84)) * 3.4, -0.6, 0.9));     // 迎天光的一面亮一点，背光的一面沉下去
    o.gloss = 1.34;
    o.spec = 0.016;
    o.glare = lerp(0.030, 0.30, breeze);
    o.cavity = 1.0;
    o.thin = 0.0;
    o.glow = 0.0;
    return o;
}

// 三向环境光 + 太阳 + 天空反光。lamps 是场内工灯的漫反射，lampSpec 是工灯的高光
half3 LSLit(LSMaterial m, half3 view, LSLightIn l, half3 lamps, half3 lampSpec)
{
    half ndl = saturate(dot(m.normal, l.direction));
    ndl = lerp(ndl, 0.22 + 0.62 * saturate(dot(m.normal, l.direction) * 0.6 + 0.4), m.thin);
    half ndv = saturate(dot(m.normal, view));
    half3 ambient = lerp(l.equator, l.sky, saturate(m.normal.y)) + (l.ground - l.equator) * saturate(-m.normal.y);
    half ao = l.occlusion * m.cavity;
    // 遮蔽深处偏暖、不死黑：站场地面会反上来一点光
    half3 aoTint = lerp(half3(ao * 0.94 + 0.035, ao * 0.955 + 0.018, ao), half3(1.0, 1.0, 1.0), ao);
    half3 light = ambient * 0.98 * aoTint * ao + l.sun * (ndl * l.shadow * lerp(0.80, 1.0, m.cavity)) + lamps * lerp(0.5, 1.0, ao);
    half3 result = m.albedo * light;

    half3 h = normalize(l.direction + view);
    half ndh = saturate(dot(m.normal, h)), vdh = saturate(dot(view, h));
    half power = exp2(9.5 * m.gloss + 1.0);
    half graze = 1.0 - vdh; half graze2 = graze * graze;
    half fres = m.spec + (1.0 - m.spec) * (graze2 * graze2 * graze) * m.gloss;
    // 白天太阳几乎正对着镜头反光：粗糙的漆面和铸铁压低，免得朝天的面都蒙一层塑料似的白光；湿面、玻璃、水照常。越亮越压，慢慢贴到各自的封顶，不会齐刷刷削成一块平白
    half sheen = lerp(0.34, 1.0, LSRamp(0.46, 0.74, m.gloss));
    half3 glint = l.sun * (l.shadow * ndl * fres * sheen * pow(ndh, power) * (power + 2.0) * 0.125);
    result += (half3(1.0, 1.0, 1.0) - exp(-glint / m.glare)) * m.glare;
    // 日头低的时候镜头接不到太阳的正反光，静水会灰成一块布：朝着落日最陡的浪尖上留一道道碎金（只有静水的光泽超过 1.1；白天和夜里太阳高，这一项是 0）
    half dusk = saturate(m.gloss * 5.0 - 5.6) * saturate(1.5 - l.direction.y * 2.0);
    half crest = LSRamp(0.974, 0.996, ndh);
    result += l.sun * half3(1.0, 0.86, 0.62) * (l.shadow * dusk * 0.30 * crest * crest);

    half3 r = reflect(-view, m.normal);
    half3 env = lerp(l.ground * 0.55, l.sky * 1.15, LSRamp(-0.25, 0.55, r.y));
    half rim = 1.0 - ndv; half rim2 = rim * rim;
    half envF = m.spec + (max(m.gloss, m.spec) - m.spec) * (rim2 * rim2 * rim);
    // 水洼和静水照得出云：云影按反射方向取，人一走动，云就在水里跟着滑，比一整片匀匀的天色像水
    half mirror = saturate(m.gloss * 5.0 - 4.0);
    if (mirror > 0.01) env *= lerp(1.0, lerp(0.60, 1.40, LSRamp(0.30, 0.76, LS_DETAIL(r.xz * (0.62 / (r.y + 0.30)), LS_LAYER_MACRO).g)), mirror);
    result += env * (envF * m.gloss * ao * 1.3);
    result += lampSpec * (m.spec * m.gloss * 3.0);
    return result;
}
