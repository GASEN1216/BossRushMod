// 末班编组站网页预览：按游戏镜头离屏渲染，图经 tools/tidegate_dev_server.py 的 /__save 存到 look/out。准备数据见 prepare.py。
// 控制台里用：
//   await go(['spawn', 'platW'])                               内置机位，1600×900
//   await go(['cab'], {hide: '_Roof'})                         收起屋顶看屋内
//   await go(['coal'], {light: 'night', wet: 1, rain: 1})      雨夜
//   await shot({name: 'x', at: [x, y, z], arm: 24})            任意位置（Unity 坐标）
//   await shot({name: 'x', entry: 1, at: [1.5, .8, -1], arm: 45}) 仓库区剪票处（小包自己的本地坐标，按仓库区里的朝向摆好）
//   await mapShot()                                            M 键地图底图，正北朝上 208 m 见方
//   await sweep()                                              全场网格扫图 56 张
const log = t => { document.getElementById('log').textContent += '\n' + t; console.log(t); };
const canvas = document.getElementById('c'), gl = canvas.getContext('webgl2', {antialias: false, powerPreference: 'high-performance'});
gl.getExtension('EXT_color_buffer_float');
gl.getExtension('OES_texture_float_linear');
const aniso = gl.getExtension('EXT_texture_filter_anisotropic');
const get = async (url, kind) => { const r = await fetch(url, {cache: 'no-store'}); if (!r.ok) throw url + ' ' + r.status; return r[kind](); };

// ---------------- 着色器 ----------------
const HEAD = `#version 300 es
precision highp float; precision highp int; precision highp sampler2DArray; precision highp sampler3D; precision highp sampler2DShadow;
#define half float
#define half2 vec2
#define half3 vec3
#define half4 vec4
#define float2 vec2
#define float3 vec3
#define float4 vec4
#define lerp mix
#define frac fract
#define ddx dFdx
#define ddy dFdy
#define saturate(x) clamp(x, 0.0, 1.0)
`;
const VERTEX = HEAD + `
layout(location=0) in vec3 p; layout(location=1) in vec4 n; layout(location=2) in vec4 c; layout(location=3) in vec2 t; layout(location=4) in vec4 e; layout(location=5) in vec4 s;
uniform mat4 uVP; uniform vec3 uMove;
out vec3 vP; out vec3 vN; out vec4 vC; out vec2 vT; out vec4 vE; out vec4 vS; flat out float vK; out float vW;
void main() {
  vP = p + uMove; vN = n.xyz; vC = c; vT = t; vE = e; vS = s; vK = s.z; vW = 1. - n.w;
  gl_Position = uVP * vec4(vP, 1.);
  gl_Position.z -= min(floor((1. - c.a) * 8. + .5), 7.) * 4e-5 * gl_Position.w;       // 共面分层，同 LastShiftLayerBias
}`;
const SHADOW_VERTEX = HEAD + `
layout(location=0) in vec3 p; layout(location=3) in vec2 t; uniform mat4 uVP; uniform vec3 uMove; out vec2 vT;
void main() { vT = t; gl_Position = uVP * vec4(p + uMove, 1.); }`;
const SHADOW_FRAGMENT = HEAD + `uniform sampler2D uTex; uniform float uCut; in vec2 vT; void main() { if (texture(uTex, vT).a < uCut) discard; }`;
const fragment = (classes, core, ground) => HEAD + `
uniform sampler2DArray uDetail; uniform sampler3D uAO; uniform sampler2D uTex, uGMap, uGSplat, uGOcc; uniform highp sampler2DShadow uShadow; uniform mat4 uSVP;
uniform vec4 uEmis; uniform float uCut, uNight, uDay, uNightF, uWet, uTime, uGround, uRain, uRipple; uniform vec3 uEye, uSunDir, uSun, uSky, uEqu, uGnd, uAOmin, uAOspan;
uniform int uLamps; uniform vec4 uLampP[16], uLampC[16];
#define LS_DETAIL(uv, layer) texture(uDetail, vec3(uv, layer))
${classes}
${core}
in vec3 vP; in vec3 vN; in vec4 vC; in vec2 vT; in vec4 vE; in vec4 vS; flat in float vK; in float vW; layout(location=0) out vec4 o;
vec3 linear(vec3 c) { return mix(c / 12.92, pow((c + .055) / 1.055, vec3(2.4)), step(vec3(.04045), c)); }
float shadow(vec3 p, vec3 n) {
  vec4 q = uSVP * vec4(p + n * .045, 1.); vec3 s = q.xyz / q.w * .5 + .5;
  if (any(lessThan(s, vec3(0.))) || any(greaterThan(s, vec3(1.)))) return 1.;
  float r = 0., w = .55 / 4096. * 1.6;
  for (int y = -1; y <= 2; y++) for (int x = -1; x <= 2; x++) r += texture(uShadow, vec3(s.xy + (vec2(x, y) - .5) * w, s.z - .00035));
  return r / 16.;
}
${ground}
void main() {
  vec4 tx = texture(uTex, vT);
  if (tx.a < uCut) discard;
  int kind = int(vK); bool leafy = kind == 15 || kind == 18;
  vec3 n = normalize(vN) * (gl_FrontFacing || leafy ? 1. : -1.), base = tx.rgb * linear(vC.rgb), V = normalize(uEye - vP);
  vec3 lamps = vec3(0.), shine = vec3(0.);
  for (int i = 0; i < uLamps; i++) {
    vec3 d = uLampP[i].xyz - vP; float q = dot(d, d), r2 = uLampP[i].w * uLampP[i].w;
    if (q >= r2) continue;
    float f = 1. - q / r2; f *= f; vec3 l = d / sqrt(max(q, 1e-4));
    lamps += uLampC[i].rgb * f * (clamp(dot(n, l), 0., 1.) * .8 + .2);
    shine += uLampC[i].rgb * f * pow(clamp(dot(n, normalize(l + V)), 0., 1.), 40.);
  }
  LSMaterial m;
  if (uGround > .5) m = groundSurface(vP, n);
  else if (uRipple > .5) m = LSWater(vP, uTime, uRain);
  else if (leafy) m = LSLeaf(vP, n, base, uWet);
  else m = LSSurface(vP, vP, n, base, vE, vS, uWet * vW);
  LSLightIn l;
  l.direction = uSunDir; l.sun = uSun; l.shadow = shadow(vP, n); l.sky = uSky; l.equator = uEqu; l.ground = uGnd;
  l.occlusion = texture(uAO, (vP + n * .22 - uAOmin) / uAOspan).r * vS.w;
  o = vec4(LSLit(m, V, l, lamps, shine) + uEmis.rgb * mix(1., mix(uDay, 1., uNightF), uNight), 1.);
}`;
const QUAD = `#version 300 es
out vec2 u; void main() { vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2); u = p; gl_Position = vec4(p * 2. - 1., 0., 1.); }`;
const BLUR = `#version 300 es
precision highp float; uniform sampler2D a; uniform vec2 d; uniform float k; in vec2 u; out vec4 o;
void main() { vec3 c = vec3(0.); float w = 0.; for (int i = -6; i <= 6; i++) { float g = exp(-float(i * i) / 14.); vec3 s = texture(a, u + d * float(i)).rgb; if (k > .5) s = max(s - 1.2, 0.); c += min(s, vec3(12.)) * g; w += g; } o = vec4(c / w, 1.); }`;
const POST = `#version 300 es
precision highp float; uniform sampler2D a, b0, b1, b2, dz; uniform vec4 uFog, uSunF, uGrade; uniform vec2 uClip, uNF; uniform float uBloom, uVignette; uniform mat3 uMix; in vec2 u; out vec4 o;
vec3 aces(vec3 x) {
  mat3 I = mat3(.59719, .076, .0284, .35458, .90834, .13383, .04823, .01566, .83777), O = mat3(1.60475, -.10208, -.00327, -.53108, 1.10813, -.07276, -.07367, -.00605, 1.07602);
  x = I * x; x = (x * (x + .0245786) - .000090537) / (x * (.983729 * x + .4329510) + .238081); return clamp(O * x, 0., 1.);
}
void main() {
  vec3 c = texture(a, u).rgb; float z = texture(dz, u).r * 2. - 1., d = 2. * uNF.x * uNF.y / (uNF.y + uNF.x - z * (uNF.y - uNF.x));
  c = mix(c, uFog.rgb, clamp((d - uClip.x) / (uClip.y - uClip.x), 0., 1.) * uFog.a);
  c += uSunF.rgb * uSunF.a * exp(-length((u - vec2(0., 1.)) * vec2(1.78, 1.)) * 1.7);
  c += (texture(b0, u).rgb * .5 + texture(b1, u).rgb * .3 + texture(b2, u).rgb * .2) * uBloom;
  c = pow(aces(c * uGrade.x), vec3(1. / 2.2)); c = (c - .5) * uGrade.y + .5 + uGrade.w;
  c = mix(vec3(dot(c, vec3(.3, .59, .11))), c, uGrade.z); c = clamp(uMix * c, 0., 1.);
  o = vec4(c * (1. - dot(u - .5, u - .5) * uVignette), 1.);
}`;
function program(vertex, frag) {
  const p = gl.createProgram();
  for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, frag]]) {
    const s = gl.createShader(type);
    gl.shaderSource(s, source); gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) {
      const e = gl.getShaderInfoLog(s), line = +(e.match(/0:(\d+)/) || [])[1];
      throw 'shader ' + e + (line ? source.split('\n').slice(line - 3, line + 1).join('\n') : '');
    }
    gl.attachShader(p, s);
  }
  gl.linkProgram(p);
  if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw 'link ' + gl.getProgramInfoLog(p);
  p.u = {};
  for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const a = gl.getActiveUniform(p, i); p.u[a.name.replace('[0]', '')] = gl.getUniformLocation(p, a.name); }
  return p;
}

// ---------------- 数据 ----------------
const S = window.S = {tex: {}, maps: {}, grade: [.464, 1.361, 1.215, .126], mix: [1.046, .200, .113, -.019, .694, -.008, .224, .257, .905], fog: .588, bloom: .06, vignette: .886};
const filter = (target, repeat) => {
  gl.generateMipmap(target);
  gl.texParameteri(target, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR);
  if (!repeat) for (const k of ['S', 'T']) gl.texParameteri(target, gl['TEXTURE_WRAP_' + k], gl.CLAMP_TO_EDGE);
  if (aniso) gl.texParameterf(target, aniso.TEXTURE_MAX_ANISOTROPY_EXT, 4);
};
async function picture(name) {
  if (S.tex[name]) return S.tex[name];
  const image = await createImageBitmap(await get('tex/' + name + '.png', 'blob'), {premultiplyAlpha: 'none', colorSpaceConversion: 'none', imageOrientation: 'flipY'});
  const t = S.tex[name] = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, t);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.SRGB8_ALPHA8, gl.RGBA, gl.UNSIGNED_BYTE, image);
  filter(gl.TEXTURE_2D, true);
  return t;
}
async function sheet(url, [w, h], inner, format) {
  const data = new Uint8Array(await get(url, 'arrayBuffer')), t = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, t);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texImage2D(gl.TEXTURE_2D, 0, inner, w, h, 0, format, gl.UNSIGNED_BYTE, data);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4);
  filter(gl.TEXTURE_2D, false);
  return t;
}
async function load() {
  const scene = S.scene = JSON.parse(await get('scene.json', 'text'));
  S.detail = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D_ARRAY, S.detail);
  gl.texStorage3D(gl.TEXTURE_2D_ARRAY, 11, gl.RGBA8, 1024, 1024, scene.layers.length);
  for (let k = 0; k < scene.layers.length; k++) {
    const data = await get('detail_' + scene.layers[k] + '.npy', 'arrayBuffer');                 // npy 文件头固定在前面，数据是末尾 4 MB
    gl.texSubImage3D(gl.TEXTURE_2D_ARRAY, 0, 0, 0, k, 1024, 1024, 1, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(data, data.byteLength - 4194304));
  }
  filter(gl.TEXTURE_2D_ARRAY, true);
  const v = scene.volume;
  S.volume = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_3D, S.volume);
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1);
  gl.texImage3D(gl.TEXTURE_3D, 0, gl.R8, ...v.size, 0, gl.RED, gl.UNSIGNED_BYTE, new Uint8Array(await get('ao.bin', 'arrayBuffer')));
  gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4);
  for (const k of ['WRAP_S', 'WRAP_T', 'WRAP_R']) gl.texParameteri(gl.TEXTURE_3D, gl['TEXTURE_' + k], gl.CLAMP_TO_EDGE);
  for (const k of ['MIN', 'MAG']) gl.texParameteri(gl.TEXTURE_3D, gl['TEXTURE_' + k + '_FILTER'], gl.LINEAR);
  const [classes, core, ground] = await Promise.all(['classes.glsl', 'core.glsl', 'ground.glsl'].map(f => get(f, 'text')));
  S.main = program(VERTEX, fragment(classes, core, ground));
  S.depth = program(SHADOW_VERTEX, SHADOW_FRAGMENT);
  S.blur = program(QUAD, BLUR);
  S.post = program(QUAD, POST);
  S.array = gl.createVertexArray();
  gl.bindVertexArray(S.array);
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER, await get('scene.vtx', 'arrayBuffer'), gl.STATIC_DRAW);
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, await get('scene.idx', 'arrayBuffer'), gl.STATIC_DRAW);
  [[3, gl.FLOAT, false, 0], [4, gl.BYTE, true, 12], [4, gl.UNSIGNED_BYTE, true, 16], [2, gl.HALF_FLOAT, false, 20], [4, gl.HALF_FLOAT, false, 24], [4, gl.FLOAT, false, 32]]
    .forEach(([n, type, norm, at], k) => { gl.enableVertexAttribArray(k); gl.vertexAttribPointer(k, n, type, norm, scene.stride, at); });
  gl.bindVertexArray(null);
  S.white = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, S.white);
  gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([255, 255, 255, 255]));
  for (const d of scene.draws) if (d.tex) d.texture = await picture(d.tex);
  for (const [k, size] of Object.entries(scene.maps)) {
    const half = size.map(q => q >> 1);
    S.maps[k] = [await sheet(k + '_color.rgb', size, gl.RGB8, gl.RGB), await sheet(k + '_splat.rgba', half, gl.RGBA8, gl.RGBA), await sheet(k + '_occ.rg', half, gl.RG8, gl.RG)];
  }
  S.shadow = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, S.shadow);
  gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT32F, 4096, 4096);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE);
  for (const k of ['MIN', 'MAG']) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_' + k + '_FILTER'], gl.LINEAR);
  S.shadowTarget = gl.createFramebuffer();
  gl.bindFramebuffer(gl.FRAMEBUFFER, S.shadowTarget);
  gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, S.shadow, 0);
  log('就绪：' + scene.verts + ' 顶点，' + scene.draws.length + ' 件');
}

// ---------------- 镜头（左手系，同 Unity） ----------------
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = a => { const l = Math.hypot(...a); return a.map(x => x / l); };
const mul = (a, b) => { const o = new Float32Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
function view(eye, forward, up) {
  const f = unit(forward), r = unit(cross(up, f)), u = cross(f, r);
  return new Float32Array([r[0], u[0], -f[0], 0, r[1], u[1], -f[1], 0, r[2], u[2], -f[2], 0, -dot(r, eye), -dot(u, eye), dot(f, eye), 1]);
}
const perspective = (fov, aspect, n, f) => { const t = 1 / Math.tan(fov * Math.PI / 360); return new Float32Array([t / aspect, 0, 0, 0, 0, t, 0, 0, 0, 0, -(f + n) / (f - n), -1, 0, 0, -2 * f * n / (f - n), 0]); };
const orthographic = (s, n, f) => new Float32Array([1 / s, 0, 0, 0, 0, 1 / s, 0, 0, 0, 0, -2 / (f - n), 0, 0, 0, -(f + n) / (f - n), 1]);

function target(w, h, samples) {
  const key = w + 'x' + h + 'x' + samples;
  if (S.target && S.target.key === key) return S.target;
  const texture = (W, H, format, how = gl.LINEAR) => {
    const t = gl.createTexture();
    gl.bindTexture(gl.TEXTURE_2D, t);
    gl.texStorage2D(gl.TEXTURE_2D, 1, format, W, H);
    for (const [k, q] of [['MIN_FILTER', how], ['MAG_FILTER', how], ['WRAP_S', gl.CLAMP_TO_EDGE], ['WRAP_T', gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_' + k], q);
    return t;
  };
  const frame = (color, depth) => {
    const f = gl.createFramebuffer();
    gl.bindFramebuffer(gl.FRAMEBUFFER, f);
    gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, color, 0);
    if (depth) gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, depth, 0);
    return f;
  };
  const r = {key, color: texture(w, h, gl.RGBA16F), depth: texture(w, h, gl.DEPTH_COMPONENT32F, gl.NEAREST), out: texture(w, h, gl.RGBA8), blur: []};
  r.resolved = frame(r.color, r.depth);
  r.final = frame(r.out);
  r.samples = gl.createFramebuffer();
  gl.bindFramebuffer(gl.FRAMEBUFFER, r.samples);
  for (const [slot, format] of [[gl.COLOR_ATTACHMENT0, gl.RGBA16F], [gl.DEPTH_ATTACHMENT, gl.DEPTH_COMPONENT32F]]) {
    const buffer = gl.createRenderbuffer();
    gl.bindRenderbuffer(gl.RENDERBUFFER, buffer);
    gl.renderbufferStorageMultisample(gl.RENDERBUFFER, samples, format, w, h);
    gl.framebufferRenderbuffer(gl.FRAMEBUFFER, slot, gl.RENDERBUFFER, buffer);
  }
  for (const q of [4, 12, 32]) {
    const W = Math.ceil(w / q), H = Math.ceil(h / q), x = texture(W, H, gl.RGBA16F), y = texture(W, H, gl.RGBA16F);
    r.blur.push({W, H, x, y, across: frame(x), down: frame(y)});
  }
  return S.target = r;
}

// ---------------- 光（仓库区实测；和 LastShiftDaylight 的三个时段对得上） ----------------
const LIGHT = window.LIGHT = {
  day: {dir: [-.437, .857, .265], sun: [2.5, 2.255, 1.9925], sky: [.682, .768, .887], equator: [.887, .774, .749], ground: [.679, .395, .266], fog: [.469, 1.027, 1.442, 1], clip: [41, 86.84], glow: [4.38, 3.4, 2.91, .031], night: 0},
  night: {dir: [-.14, .48, .87], sun: [.348, .553, .792], sky: [.287, .386, .443], equator: [.574, .623, .651], ground: [.153, .204, .255], fog: [.138, .182, .217, 1], clip: [41, 71], glow: [0, 0, 0, 0], night: 1},
  map: {dir: [-.30, .93, .21], sun: [2.064, 1.944, 1.752], sky: [1.224, 1.26, 1.32], equator: [1.008, 1.008, .984], ground: [.54, .432, .336], fog: [0, 0, 0, 0], clip: [41, 86], glow: [0, 0, 0, 0], night: 0},
};

// 选项：at, arm, yaw, pitch, fov, ortho（半边长，米）；light, wet, rain, time, lamps [[x,y,z,半径,r,g,b]]；hide / only（路径正则）；vehicles；w, h
async function shot(o) {
  const w = o.w || 1600, h = o.h || 900, R = target(w, h, 4), L = typeof o.light === 'object' ? o.light : LIGHT[o.light || 'day'];
  const yaw = (o.yaw ?? 330) * Math.PI / 180, pitch = (o.pitch ?? 55) * Math.PI / 180, arm = o.arm ?? 45, near = 10, far = 300;
  if (o.entry) o = {...o, at: [o.at[2], o.at[1] + S.scene.lift, -o.at[0]]};
  const f = [Math.sin(yaw) * Math.cos(pitch), -Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch)], eye = o.at.map((x, k) => x - f[k] * arm);
  const VP = mul(o.ortho ? orthographic(o.ortho, .1, 400) : perspective(o.fov ?? 23.5, w / h, near, far), view(eye, f, Math.abs(f[1]) > .999 ? [Math.sin(yaw), 0, Math.cos(yaw)] : [0, 1, 0]));
  const sunVP = mul(orthographic(o.ortho ? o.ortho * 1.5 : 38, 1, 260), view(o.at.map((x, k) => x + L.dir[k] * 120), L.dir.map(x => -x), [0, 1, 0]));
  const hide = o.hide && new RegExp(o.hide), only = o.only && new RegExp(o.only);
  const draws = S.scene.draws.filter(d => !o.entry === !d.path.startsWith('/Entry/') && (!d.vehicle || o.vehicles) && !(hide && hide.test(d.path)) && !(only && !only.test(d.path)));
  gl.bindVertexArray(S.array);
  gl.disable(gl.CULL_FACE); gl.frontFace(gl.CW); gl.disable(gl.BLEND); gl.enable(gl.DEPTH_TEST);

  let u = S.depth.u;
  gl.bindFramebuffer(gl.FRAMEBUFFER, S.shadowTarget);
  gl.viewport(0, 0, 4096, 4096); gl.clear(gl.DEPTH_BUFFER_BIT); gl.useProgram(S.depth);
  gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(1.5, 2);
  gl.uniformMatrix4fv(u.uVP, false, sunVP); gl.uniform1i(u.uTex, 0); gl.activeTexture(gl.TEXTURE0);
  for (const d of draws) {
    if (!d.shadow) continue;
    gl.bindTexture(gl.TEXTURE_2D, d.texture || S.white); gl.uniform1f(u.uCut, d.texture ? d.cut : 0); gl.uniform3f(u.uMove, ...(d.move || [0, 0, 0]));
    gl.drawElements(gl.TRIANGLES, d.count, gl.UNSIGNED_INT, d.first * 4);
  }
  gl.disable(gl.POLYGON_OFFSET_FILL);

  u = S.main.u;
  gl.bindFramebuffer(gl.FRAMEBUFFER, R.samples);
  gl.viewport(0, 0, w, h); gl.clearColor(.02, .022, .025, 1); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT); gl.useProgram(S.main);
  const bind = (slot, kind, texture, where) => { gl.activeTexture(gl.TEXTURE0 + slot); gl.bindTexture(kind, texture); gl.uniform1i(where, slot); };
  bind(1, gl.TEXTURE_2D_ARRAY, S.detail, u.uDetail); bind(2, gl.TEXTURE_2D, S.shadow, u.uShadow); bind(3, gl.TEXTURE_3D, S.volume, u.uAO);
  gl.uniform1i(u.uTex, 0);
  gl.uniformMatrix4fv(u.uVP, false, VP); gl.uniformMatrix4fv(u.uSVP, false, sunVP);
  for (const [k, value] of Object.entries({uEye: eye, uSunDir: unit(L.dir), uSun: L.sun, uSky: L.sky, uEqu: L.equator, uGnd: L.ground, uAOmin: S.scene.volume.min, uAOspan: S.scene.volume.span})) gl.uniform3f(u[k], ...value);
  for (const [k, value] of Object.entries({uNightF: L.night, uWet: o.wet || 0, uTime: o.time || 0, uRain: o.rain || 0})) gl.uniform1f(u[k], value);
  const lamps = o.lamps || [];
  gl.uniform1i(u.uLamps, lamps.length);
  if (lamps.length) { gl.uniform4fv(u.uLampP, lamps.flatMap(q => q.slice(0, 4))); gl.uniform4fv(u.uLampC, lamps.flatMap(q => [...q.slice(4), 1])); }
  for (const d of draws) {
    if (d.only) continue;                                          // 树冠的影子轮廓：只进阴影图
    const [color, weight, extra] = S.maps[d.outer ? 'o' : 'g'];
    bind(4, gl.TEXTURE_2D, color, u.uGMap); bind(5, gl.TEXTURE_2D, weight, u.uGSplat); bind(6, gl.TEXTURE_2D, extra, u.uGOcc); bind(0, gl.TEXTURE_2D, d.texture || S.white, u.uTex);
    gl.uniform4f(u.uGRect, ...S.scene.rects[d.outer ? 'outer' : 'inner']); gl.uniform4f(u.uEmis, ...d.emis); gl.uniform3f(u.uMove, ...(d.move || [0, 0, 0]));
    for (const [k, value] of Object.entries({uGround: +d.ground, uRipple: d.ripple, uCut: d.texture ? d.cut : 0, uNight: d.night, uDay: d.day})) gl.uniform1f(u[k], value);
    gl.drawElements(gl.TRIANGLES, d.count, gl.UNSIGNED_INT, d.first * 4);
  }
  gl.bindVertexArray(null);
  gl.bindFramebuffer(gl.READ_FRAMEBUFFER, R.samples); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, R.resolved);
  for (const bit of [gl.COLOR_BUFFER_BIT, gl.DEPTH_BUFFER_BIT]) gl.blitFramebuffer(0, 0, w, h, 0, 0, w, h, bit, gl.NEAREST);

  u = S.blur.u;
  gl.disable(gl.DEPTH_TEST); gl.useProgram(S.blur);
  let source = R.color, first = 1;
  for (const b of R.blur) {
    gl.viewport(0, 0, b.W, b.H);
    for (const [frame, from, step] of [[b.across, source, [1 / b.W, 0]], [b.down, b.x, [0, 1 / b.H]]]) {
      gl.bindFramebuffer(gl.FRAMEBUFFER, frame); bind(0, gl.TEXTURE_2D, from, u.a); gl.uniform2f(u.d, ...step); gl.uniform1f(u.k, first);
      gl.drawArrays(gl.TRIANGLES, 0, 3);
      first = 0;
    }
    source = b.y;
  }
  u = S.post.u;
  gl.useProgram(S.post); gl.bindFramebuffer(gl.FRAMEBUFFER, R.final); gl.viewport(0, 0, w, h);
  [[R.color, u.a], [R.blur[0].y, u.b0], [R.blur[1].y, u.b1], [R.blur[2].y, u.b2], [R.depth, u.dz]].forEach(([t, where], k) => bind(k, gl.TEXTURE_2D, t, where));
  gl.uniform4f(u.uFog, L.fog[0], L.fog[1], L.fog[2], o.ortho ? 0 : S.fog * L.fog[3]); gl.uniform4f(u.uSunF, ...L.glow); gl.uniform4f(u.uGrade, ...S.grade);
  gl.uniform2f(u.uClip, ...L.clip); gl.uniform2f(u.uNF, near, far); gl.uniform1f(u.uBloom, o.bloom ?? S.bloom); gl.uniform1f(u.uVignette, o.vignette ?? S.vignette); gl.uniformMatrix3fv(u.uMix, false, S.mix);
  gl.drawArrays(gl.TRIANGLES, 0, 3);

  const pixels = new Uint8ClampedArray(w * h * 4), image = new ImageData(w, h);
  gl.readPixels(0, 0, w, h, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  for (let r = 0; r < h; r++) image.data.set(pixels.subarray((h - 1 - r) * w * 4, (h - r) * w * 4), r * w * 4);
  const page = new OffscreenCanvas(w, h);
  page.getContext('2d').putImageData(image, 0, 0);
  const saved = await fetch('/__save?name=' + o.name + '.jpg', {method: 'POST', body: await page.convertToBlob({type: 'image/jpeg', quality: .92})});
  return o.name + ' ' + saved.status + (gl.getError() ? ' GL 出错' : '');
}
window.shot = shot;

// 内置机位，三维原型坐标（z 朝南），和隔离副本里实拍用的 25 个点相同
const POI = window.POI = {
  spawn: [-10, 0, 51], waiting: [11, 0, 41], crew: [-23, 0, 47], loco017: [1, 0, 9], cab: [-10, 5.2, 8], repair: [-49, 0, -4], coal: [-65, 0, -10], wash: [-58, 0, 23], platW: [-33, 0, -33],
  platE: [33, 0, -33], bond: [51, 0, -15], forecourt: [45, 0, -1], bondbay: [68, 0, -8], bridge: [0, 0, -47], north: [0, 0, -57], eastlane: [69, 0, -31], westlane: [-74, 0, -2], bell: [33, 0, 44],
  tools: [-60, 0, 7], steam: [-32, 0, 14], ne: [61, 0, -43], nw: [-60, 0, -36], se: [58, 0, 20], sw: [-50, 0, 40], mid: [20, 0, 20],
};
window.go = async (names, options = {}) => {
  const done = [];
  for (const n of names) { const [x, y, z] = POI[n]; done.push(await shot({name: (options.prefix || 'p_') + n, at: [x, y + .9, -z], ...options})); }
  return done.join(' | ');
};
window.sweep = async () => {
  let k = 0;
  for (let z = -58; z <= 62; z += 17) for (let x = -72; x <= 72; x += 24) await shot({name: 's_t' + String(k++).padStart(2, '0'), at: [x, .9, -z]});
  return k;
};
// 拍完先看一眼：显存吃紧时地坪贴图偶尔会采成一片白，重拍即可。缩成 1440² 存 ArtSource/LastShiftYard/minimap/lastshift_ortho.png，再跑 sync_lastshift_to_unity.py。
window.mapShot = () => shot({name: 'ortho', at: [0, 0, 0], yaw: 0, pitch: 90, arm: 120, ortho: 104, w: 2880, h: 2880, light: 'map', vignette: 0, bloom: .012});

load().then(() => { window.READY = 1; }, e => { log('失败：' + e + ' ' + (e.stack || '')); window.READY = -1; });
