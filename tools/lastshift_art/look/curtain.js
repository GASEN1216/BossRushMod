// 切图过场小景的网页预览：同一套着色核心、同一台过场镜头，配着画师的远景看构图和颜色接不接得上。图存到 look/out。
// 控制台：await curtain({name: 'c_go'})、await curtain({name: 'c_back', variant: 'back'})，aspect 换宽高比，look 里可以临时改配光。
const log = t => { document.getElementById('log').textContent += '\n' + t; console.log(t); };
const canvas = document.getElementById('c'), gl = canvas.getContext('webgl2', {antialias: false, powerPreference: 'high-performance'});
gl.getExtension('EXT_color_buffer_float'); gl.getExtension('OES_texture_float_linear');
const aniso = gl.getExtension('EXT_texture_filter_anisotropic');
const get = async (url, kind) => { const r = await fetch(url, {cache: 'no-store'}); if (!r.ok) throw url + ' ' + r.status; return r[kind](); };
const HEAD = `#version 300 es
precision highp float; precision highp int; precision highp sampler2DArray; precision highp sampler2DShadow;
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
uniform mat4 uVP; out vec3 vP; out vec3 vN; out vec4 vC; out vec2 vT; out vec4 vE; out vec4 vS; flat out float vK;
void main() { vP = p; vN = n.xyz; vC = c; vT = t; vE = e; vS = s; vK = s.z; gl_Position = uVP * vec4(p, 1.); gl_Position.z -= min(floor((1. - c.a) * 8. + .5), 7.) * 4e-5 * gl_Position.w; }`;
const DEPTH_V = HEAD + `layout(location=0) in vec3 p; uniform mat4 uVP; void main() { gl_Position = uVP * vec4(p, 1.); }`;
const fragment = (classes, core) => HEAD + `
uniform sampler2DArray uDetail; uniform sampler2D uTex; uniform highp sampler2DShadow uShadow; uniform mat4 uSVP;
uniform vec4 uEmis, uLamp; uniform vec3 uGlow, uEye, uSunDir, uSun, uAmb, uFillDir, uFill; uniform float uDuck;
#define LS_DETAIL(uv, layer) texture(uDetail, vec3(uv, layer))
${classes}
${core}
in vec3 vP; in vec3 vN; in vec4 vC; in vec2 vT; in vec4 vE; in vec4 vS; flat in float vK; layout(location=0) out vec4 o;
vec3 linear(vec3 c) { return mix(c / 12.92, pow((c + .055) / 1.055, vec3(2.4)), step(vec3(.04045), c)); }
float shadow(vec3 p, vec3 n) {
  vec4 q = uSVP * vec4(p + n * .03, 1.); vec3 s = q.xyz * .5 + .5;
  if (any(lessThan(s, vec3(0.))) || any(greaterThan(s, vec3(1.)))) return 1.;
  float r = 0., w = 1.1 / 2048.;
  for (int y = -1; y <= 2; y++) for (int x = -1; x <= 2; x++) r += texture(uShadow, vec3(s.xy + (vec2(x, y) - .5) * w, s.z - .0006));
  return mix(1., r / 16., .85);
}
void main() {
  vec3 n = normalize(vN) * (gl_FrontFacing ? 1. : -1.), base = texture(uTex, vT).rgb * linear(vC.rgb), V = normalize(uEye - vP);
  if (uDuck > .5) { o = vec4(base * (uAmb + uSun * clamp(dot(n, uSunDir), 0., 1.) * shadow(vP, n) + uFill * clamp(dot(n, uFillDir), 0., 1.)), 1.); return; }
  vec3 toLamp = uLamp.xyz - vP; float d2 = dot(toLamp, toLamp), f = clamp(1. - d2 / (uLamp.w * uLamp.w), 0., 1.);
  vec3 dir = toLamp / sqrt(max(d2, 1e-4)), c = uGlow * (f * f * mix(1., .25, clamp(dot(uSun, vec3(.3)), 0., 1.)));
  LSMaterial m = LSSurface(vP, vP, n, base, vE, vS, 0.);
  LSLightIn l; l.direction = uSunDir; l.sun = uSun; l.shadow = shadow(vP, n); l.sky = uAmb; l.equator = uAmb; l.ground = uAmb; l.occlusion = vS.w;
  o = vec4(LSLit(m, V, l, c * (clamp(dot(m.normal, dir), 0., 1.) * .8 + .2), c * pow(clamp(dot(m.normal, normalize(dir + V)), 0., 1.), 40.)) + uEmis.rgb, 1.);
}`;
const QUAD = `#version 300 es
out vec2 u; void main() { vec2 p = vec2((gl_VertexID << 1) & 2, gl_VertexID & 2); u = p; gl_Position = vec4(p * 2. - 1., 0., 1.); }`;
const PICTURE = `#version 300 es
precision highp float; uniform sampler2D a; uniform vec2 k; uniform vec3 tint; in vec2 u; out vec4 o; void main() { o = vec4(texture(a, (u - .5) * k + .5).rgb * tint, 1.); }`;
const BLUR = `#version 300 es
precision highp float; uniform sampler2D a; uniform vec2 d; uniform float k; in vec2 u; out vec4 o;
void main() { vec3 c = vec3(0.); float w = 0.; for (int i = -6; i <= 6; i++) { float g = exp(-float(i * i) / 14.); vec3 s = texture(a, u + d * float(i)).rgb;
  if (k > 0.) { float b = max(s.r, max(s.g, s.b)), knee = k * .5, q = clamp(b - k + knee, 0., 2. * knee); q = q * q / (4. * knee + 1e-4); s *= max(b - k, q) / max(b, 1e-4); }
  c += min(s, vec3(12.)) * g; w += g; } o = vec4(c / w, 1.); }`;
// 与 URP 的 ColorAdjustments 同法：对比度在 LogC 里拉，再乘滤色、调饱和
const POST = `#version 300 es
precision highp float; uniform sampler2D a, b0, b1, b2; uniform float uBloom, uVig, uCon, uSat; uniform vec3 uFilter; uniform vec2 uSize; in vec2 u; out vec4 o;
vec3 toLog(vec3 x) { return .244161 * log(max(5.555556 * x + .047996, 1e-6)) / log(10.) + .386036; }
vec3 toLin(vec3 x) { return (pow(vec3(10.), (x - .386036) / .244161) - .047996) / 5.555556; }
void main() {
  vec3 c = texture(a, u).rgb; c = mix(c, texture(b0, u).rgb * .5 + texture(b1, u).rgb * .3 + texture(b2, u).rgb * .2 + c, uBloom);
  vec2 q = abs(u - .5) * uVig * 3. * vec2(1., 1.); float v = pow(clamp(1. - dot(q, q), 0., 1.), .5 * 5.); c *= mix(vec3(.10, .06, .04), vec3(1.), v);
  c = max(toLin((toLog(c) - .4135884) * uCon + .4135884), 0.) * uFilter; float y = dot(c, vec3(.2126729, .7151522, .0721750)); c = max(mix(vec3(y), c, uSat), 0.);
  c = mix(c * 12.92, 1.055 * pow(max(c, vec3(1e-5)), vec3(1. / 2.4)) - .055, step(vec3(.0031308), c)); o = vec4(clamp(c, 0., 1.), 1.);
}`;
function program(vertex, frag) {
  const p = gl.createProgram();
  for (const [type, source] of [[gl.VERTEX_SHADER, vertex], [gl.FRAGMENT_SHADER, frag]]) {
    const s = gl.createShader(type); gl.shaderSource(s, source); gl.compileShader(s);
    if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) throw 'shader ' + gl.getShaderInfoLog(s);
    gl.attachShader(p, s);
  }
  gl.linkProgram(p); if (!gl.getProgramParameter(p, gl.LINK_STATUS)) throw 'link ' + gl.getProgramInfoLog(p);
  p.u = {}; for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const a = gl.getActiveUniform(p, i); p.u[a.name] = gl.getUniformLocation(p, a.name); }
  return p;
}
const S = window.S = {tex: {}};
async function picture(name, wrap) {
  const image = await createImageBitmap(await get('curtain/' + name, 'blob'), {premultiplyAlpha: 'none', colorSpaceConversion: 'none', imageOrientation: 'flipY'}), t = gl.createTexture();
  gl.bindTexture(gl.TEXTURE_2D, t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.SRGB8_ALPHA8, gl.RGBA, gl.UNSIGNED_BYTE, image); gl.generateMipmap(gl.TEXTURE_2D);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); if (aniso) gl.texParameterf(gl.TEXTURE_2D, aniso.TEXTURE_MAX_ANISOTROPY_EXT, 8);
  if (!wrap) for (const k of ['S', 'T']) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_WRAP_' + k], gl.CLAMP_TO_EDGE);
  return t;
}
function shape(parts) {                                                              // 替身鸭子：几个椭球，只看站位和受光
  const P = [];
  for (const [c, r, rgb] of parts) for (let i = 0; i < 16; i++) for (let j = 0; j < 24; j++) {
    const at = (a, b) => { const t = Math.PI * a / 16, f = 2 * Math.PI * b / 24, n = [Math.sin(t) * Math.cos(f), Math.cos(t), Math.sin(t) * Math.sin(f)]; return [...n.map((x, k) => c[k] + x * r[k]), ...n.map((x, k) => x / r[k]), ...rgb]; };
    for (const [a, b] of [[i, j], [i + 1, j], [i + 1, j + 1], [i, j], [i + 1, j + 1], [i, j + 1]]) P.push(...at(a, b));
  }
  return new Float32Array(P);
}
async function load() {
  const B = S.book = JSON.parse(await get('curtain/art.json', 'text')), layers = (await get('classes.glsl', 'text')).match(/LS_LAYER_\w+ (\d+)/g).length, names = await get('curtain/layers.json', 'json');
  S.detail = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D_ARRAY, S.detail); gl.texStorage3D(gl.TEXTURE_2D_ARRAY, 10, gl.RGBA8, 512, 512, layers);
  for (let k = 0; k < layers; k++) gl.texSubImage3D(gl.TEXTURE_2D_ARRAY, 0, 0, 0, k, 512, 512, 1, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array(await get('curtain/d_' + names[k] + '.raw', 'arrayBuffer')));
  gl.generateMipmap(gl.TEXTURE_2D_ARRAY); gl.texParameteri(gl.TEXTURE_2D_ARRAY, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); if (aniso) gl.texParameterf(gl.TEXTURE_2D_ARRAY, aniso.TEXTURE_MAX_ANISOTROPY_EXT, 2);
  const [classes, core] = await Promise.all(['classes.glsl', 'core.glsl'].map(f => get(f, 'text')));
  S.main = program(VERTEX, fragment(classes, core)); S.depth = program(DEPTH_V, HEAD + 'void main() {}'); S.paint = program(QUAD, PICTURE); S.blur = program(QUAD, BLUR); S.post = program(QUAD, POST);
  const vtx = await get('curtain/art.vtx', 'arrayBuffer'), idx = await get('curtain/art.idx', 'arrayBuffer');
  S.meshes = B.meshes.map(m => {
    const array = gl.createVertexArray(); gl.bindVertexArray(array);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Uint8Array(vtx, m.vo, m.vn * 48), gl.STATIC_DRAW);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint8Array(idx, m.io * 4, m.tn * 12), gl.STATIC_DRAW);
    [[3, gl.FLOAT, false, 0], [4, gl.BYTE, true, 12], [4, gl.UNSIGNED_BYTE, true, 16], [2, gl.HALF_FLOAT, false, 20], [4, gl.HALF_FLOAT, false, 24], [4, gl.FLOAT, false, 32]].forEach(([n, type, norm, at], k) => { gl.enableVertexAttribArray(k); gl.vertexAttribPointer(k, n, type, norm, 48, at); });
    return {array, count: m.tn * 3, shadow: m.shadow, mat: B.materials[m.mat], name: m.name};
  });
  const body = shape([[[0, .40, 0], [.30, .33, .30], [.86, .84, .78]], [[0, .84, 0], [.27, .28, .27], [.86, .84, .78]], [[0, .80, .26], [.13, .05, .12], [.85, .45, .10]], [[-.12, .05, .04], [.09, .05, .13], [.85, .45, .10]], [[.12, .05, .04], [.09, .05, .13], [.85, .45, .10]]]);
  S.duckData = body; S.duck = gl.createVertexArray(); gl.bindVertexArray(S.duck); S.duckBuffer = gl.createBuffer(); gl.bindBuffer(gl.ARRAY_BUFFER, S.duckBuffer);
  gl.bufferData(gl.ARRAY_BUFFER, body.byteLength, gl.DYNAMIC_DRAW); [[0, 3, 0], [1, 3, 12], [2, 3, 24]].forEach(([k, n, at]) => { gl.enableVertexAttribArray(k); gl.vertexAttribPointer(k, n, gl.FLOAT, false, 36, at); });
  gl.bindVertexArray(null);
  S.white = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, S.white); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, new Uint8Array([255, 255, 255, 255]));
  for (const name of new Set(B.meshes.map(m => B.materials[m.mat].tex).filter(Boolean))) S.tex[name] = await picture(name + '.png', name.includes('floor'));
  for (const v of ['go', 'back']) S.tex[v] = await picture('backdrop_' + v + '.jpg');
  S.shadow = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, S.shadow); gl.texStorage2D(gl.TEXTURE_2D, 1, gl.DEPTH_COMPONENT32F, 2048, 2048);
  gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_COMPARE_MODE, gl.COMPARE_REF_TO_TEXTURE); for (const k of ['MIN', 'MAG']) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_' + k + '_FILTER'], gl.LINEAR);
  S.shadowTarget = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, S.shadowTarget); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.TEXTURE_2D, S.shadow, 0);
  log('就绪：' + B.meshes.reduce((a, m) => a + m.tn, 0) + ' 三角');
}
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]], unit = a => a.map(x => x / Math.hypot(...a));
const mul = (a, b) => { const o = new Float32Array(16); for (let c = 0; c < 4; c++) for (let r = 0; r < 4; r++) for (let k = 0; k < 4; k++) o[c * 4 + r] += a[k * 4 + r] * b[c * 4 + k]; return o; };
function view(eye, forward) { const f = unit(forward), r = unit(cross([0, 1, 0], f)), u = cross(f, r); return new Float32Array([r[0], u[0], -f[0], 0, r[1], u[1], -f[1], 0, r[2], u[2], -f[2], 0, -dot(r, eye), -dot(u, eye), dot(f, eye), 1]); }
const perspective = (fov, aspect, n, f) => { const t = 1 / Math.tan(fov * Math.PI / 360); return new Float32Array([t / aspect, 0, 0, 0, 0, t, 0, 0, 0, 0, -(f + n) / (f - n), -1, 0, 0, -2 * f * n / (f - n), 0]); };
const orthographic = (s, n, f) => new Float32Array([1 / s, 0, 0, 0, 0, 1 / s, 0, 0, 0, 0, -2 / (f - n), 0, 0, 0, -(f + n) / (f - n), 1]);
const lin = c => c.map(x => x <= .04045 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4);
// 与 BossRushCurtainStage.LookOf(LastShift, …) 对应
const LOOK = window.LOOK = {
  go: {key: [33, 147], keyColor: [1, .86, .70], keyPower: 1.45, fill: [26, 32], fillColor: [.98, .94, .88], fillPower: .48, ambient: [.55, .52, .56], tint: [1, 1, 1], filter: [1, 1, 1], bloom: .6, threshold: .95, vignette: .2, contrast: 7, saturation: 5, picture: 'go', duck: -15},
  back: {key: [11, -141], keyColor: [.72, .80, 1], keyPower: .8, fill: [24, 150], fillColor: [1, .76, .48], fillPower: .55, ambient: [.24, .24, .30], tint: [1, 1, 1], filter: [1, 1, 1], bloom: .95, threshold: .85, vignette: .32, contrast: 8, saturation: -4, picture: 'back', duck: 145},
  fallen: {key: [20, -141], keyColor: [.66, .71, .86], keyPower: .8, fill: [30, 38], fillColor: [.55, .60, .76], fillPower: .34, ambient: [.28, .30, .36], tint: [.52, .55, .64], filter: [.92, .95, 1], bloom: .35, threshold: 1, vignette: .36, contrast: 6, saturation: -38, picture: 'back', duck: 90, down: 1},
};
function target(w, h, n) {                                                            // n：每像素几个采样。游戏里是延迟渲染，没有多重采样，看细线断不断要用 0
  if (S.target && S.target.w === w && S.target.h === h && S.target.n === n) return S.target;
  const texture = (W, H, f) => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); gl.texStorage2D(gl.TEXTURE_2D, 1, f, W, H); for (const [k, q] of [['MIN_FILTER', gl.LINEAR], ['MAG_FILTER', gl.LINEAR], ['WRAP_S', gl.CLAMP_TO_EDGE], ['WRAP_T', gl.CLAMP_TO_EDGE]]) gl.texParameteri(gl.TEXTURE_2D, gl['TEXTURE_' + k], q); return t; };
  const frame = c => { const f = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, c, 0); return f; };
  const r = {w, h, n, color: texture(w, h, gl.RGBA16F), out: texture(w, h, gl.RGBA8), blur: []}; r.resolved = frame(r.color); r.final = frame(r.out);
  r.samples = gl.createFramebuffer(); gl.bindFramebuffer(gl.FRAMEBUFFER, r.samples);
  for (const [slot, f] of [[gl.COLOR_ATTACHMENT0, gl.RGBA16F], [gl.DEPTH_ATTACHMENT, gl.DEPTH_COMPONENT32F]]) { const b = gl.createRenderbuffer(); gl.bindRenderbuffer(gl.RENDERBUFFER, b); gl.renderbufferStorageMultisample(gl.RENDERBUFFER, n, f, w, h); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, slot, gl.RENDERBUFFER, b); }
  for (const q of [4, 12, 32]) { const W = Math.ceil(w / q), H = Math.ceil(h / q), x = texture(W, H, gl.RGBA16F), y = texture(W, H, gl.RGBA16F); r.blur.push({W, H, x, y, across: frame(x), down: frame(y)}); }
  return S.target = r;
}
window.curtain = async (o = {}) => {
  const h = o.h || 1080, w = Math.round(h * (o.aspect || 16 / 9)), R = target(w, h, o.samples ?? 0), L = {...LOOK[o.variant || 'go'], ...(o.look || {})}, B = S.book;
  const push = o.t || 0, forward = unit(B.look.map((x, k) => x - B.camera[k])), right = unit(cross([0, 1, 0], forward)), eye = B.camera.map((x, k) => x + right[k] * .12 * push + forward[k] * .5 * push);
  const yaw = Math.atan2(forward[0], forward[2]) * 180 / Math.PI, toLight = ([p, y]) => { const a = p * Math.PI / 180, b = (y + yaw) * Math.PI / 180; return [-Math.sin(b) * Math.cos(a), Math.sin(a), -Math.cos(b) * Math.cos(a)]; };
  const VP = o.eye ? mul(perspective(o.fov || B.fov, w / h, .1, 600), view(o.eye, o.at.map((x, k) => x - o.eye[k]))) : mul(perspective(B.fov, w / h, .1, 600), view(eye, forward)), E = o.eye || eye;
  const sun = toLight(L.key), fill = toLight(L.fill), SVP = mul(orthographic(17, 1, 120), view([0, 0, -7].map((x, k) => x + sun[k] * 60), sun.map(x => -x)));
  // 替身鸭子摆好姿势
  const turn = (yaw + (L.duck || 0)) * Math.PI / 180, D = new Float32Array(S.duckData), spot = o.duck === false ? 1e4 : 0;
  for (let i = 0; i < D.length; i += 9) for (const a of [0, 3]) {
    let [x, y, z] = [D[i + a], D[i + a + 1], D[i + a + 2]]; if (L.down) [y, z] = [z + (a ? 0 : .27), -y];
    D[i + a] = Math.cos(turn) * x + Math.sin(turn) * z + (a ? 0 : (L.down ? right[0] * .9 : 0) + spot); D[i + a + 1] = y; D[i + a + 2] = -Math.sin(turn) * x + Math.cos(turn) * z + (a ? 0 : L.down ? right[2] * .9 : 0);
  }
  gl.bindBuffer(gl.ARRAY_BUFFER, S.duckBuffer); gl.bufferSubData(gl.ARRAY_BUFFER, 0, D);
  const hide = o.hide && new RegExp(o.hide), draws = S.meshes.filter(m => !(hide && hide.test(m.name)));
  gl.disable(gl.CULL_FACE); gl.frontFace(gl.CW); gl.enable(gl.DEPTH_TEST); gl.disable(gl.BLEND);
  let u = S.depth.u; gl.bindFramebuffer(gl.FRAMEBUFFER, S.shadowTarget); gl.viewport(0, 0, 2048, 2048); gl.clear(gl.DEPTH_BUFFER_BIT); gl.useProgram(S.depth); gl.uniformMatrix4fv(u.uVP, false, SVP);
  gl.enable(gl.POLYGON_OFFSET_FILL); gl.polygonOffset(1.5, 2);
  for (const m of draws) if (m.shadow) { gl.bindVertexArray(m.array); gl.drawElements(gl.TRIANGLES, m.count, gl.UNSIGNED_INT, 0); }
  gl.bindVertexArray(S.duck); gl.drawArrays(gl.TRIANGLES, 0, D.length / 9); gl.disable(gl.POLYGON_OFFSET_FILL);
  const bind = (slot, kind, t, where) => { gl.activeTexture(gl.TEXTURE0 + slot); gl.bindTexture(kind, t); gl.uniform1i(where, slot); };
  gl.bindFramebuffer(gl.FRAMEBUFFER, R.samples); gl.viewport(0, 0, w, h); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
  gl.bindVertexArray(null); gl.disable(gl.DEPTH_TEST); gl.useProgram(S.paint); bind(0, gl.TEXTURE_2D, S.tex[L.picture], S.paint.u.a); gl.uniform2f(S.paint.u.k, Math.min(1, w / h / 2), Math.min(1, 2 / (w / h))); gl.uniform3f(S.paint.u.tint, ...lin(L.tint)); gl.drawArrays(gl.TRIANGLES, 0, 3); gl.enable(gl.DEPTH_TEST);
  u = S.main.u; gl.useProgram(S.main); bind(1, gl.TEXTURE_2D_ARRAY, S.detail, u.uDetail); bind(2, gl.TEXTURE_2D, S.shadow, u.uShadow); gl.uniformMatrix4fv(u.uVP, false, VP); gl.uniformMatrix4fv(u.uSVP, false, SVP);
  for (const [k, v] of Object.entries({uEye: E, uSunDir: sun, uSun: lin(L.keyColor).map(x => x * L.keyPower), uAmb: lin(L.ambient), uFillDir: fill, uFill: lin(L.fillColor).map(x => x * L.fillPower)})) gl.uniform3f(u[k], ...v);
  for (const m of draws) {
    gl.bindVertexArray(m.array); bind(0, gl.TEXTURE_2D, S.tex[m.mat.tex] || S.white, u.uTex); gl.uniform4f(u.uEmis, ...m.mat.emission, 1); gl.uniform4f(u.uLamp, ...m.mat.lamp); gl.uniform3f(u.uGlow, ...(o.glow || m.mat.glow)); gl.uniform1f(u.uDuck, 0);
    gl.drawElements(gl.TRIANGLES, m.count, gl.UNSIGNED_INT, 0);
  }
  gl.bindVertexArray(S.duck); bind(0, gl.TEXTURE_2D, S.white, u.uTex); gl.uniform1f(u.uDuck, 1); gl.drawArrays(gl.TRIANGLES, 0, D.length / 9); gl.bindVertexArray(null);
  gl.bindFramebuffer(gl.READ_FRAMEBUFFER, R.samples); gl.bindFramebuffer(gl.DRAW_FRAMEBUFFER, R.resolved); gl.blitFramebuffer(0, 0, w, h, 0, 0, w, h, gl.COLOR_BUFFER_BIT, gl.NEAREST);
  u = S.blur.u; gl.disable(gl.DEPTH_TEST); gl.useProgram(S.blur); let source = R.color, k = lin([L.threshold])[0];
  for (const b of R.blur) { gl.viewport(0, 0, b.W, b.H); for (const [f, from, step] of [[b.across, source, [1 / b.W, 0]], [b.down, b.x, [0, 1 / b.H]]]) { gl.bindFramebuffer(gl.FRAMEBUFFER, f); bind(0, gl.TEXTURE_2D, from, u.a); gl.uniform2f(u.d, ...step); gl.uniform1f(u.k, k); gl.drawArrays(gl.TRIANGLES, 0, 3); k = 0; } source = b.y; }
  u = S.post.u; gl.useProgram(S.post); gl.bindFramebuffer(gl.FRAMEBUFFER, R.final); gl.viewport(0, 0, w, h); [[R.color, u.a], [R.blur[0].y, u.b0], [R.blur[1].y, u.b1], [R.blur[2].y, u.b2]].forEach(([t, where], i) => bind(i, gl.TEXTURE_2D, t, where));
  gl.uniform1f(u.uBloom, L.bloom); gl.uniform1f(u.uVig, L.vignette); gl.uniform1f(u.uCon, 1 + L.contrast / 100); gl.uniform1f(u.uSat, 1 + L.saturation / 100); gl.uniform3f(u.uFilter, ...lin(L.filter)); gl.drawArrays(gl.TRIANGLES, 0, 3);
  const pixels = new Uint8ClampedArray(w * h * 4), image = new ImageData(w, h); gl.readPixels(0, 0, w, h, gl.RGBA, gl.UNSIGNED_BYTE, pixels);
  for (let r = 0; r < h; r++) image.data.set(pixels.subarray((h - 1 - r) * w * 4, (h - r) * w * 4), r * w * 4);
  const page = new OffscreenCanvas(w, h), pen = page.getContext('2d'); pen.putImageData(image, 0, 0);
  if (o.words !== false) {                                                             // 压字带和字的位置，看背后安不安静
    const z = h / 1080, g = pen.createLinearGradient(0, h, 0, h - 470 * z); for (let i = 0; i <= 10; i++) g.addColorStop(i / 10, `rgba(15,10,8,${.66 * (1 - i / 10) ** 1.35})`);
    const band = new OffscreenCanvas(w, h), q = band.getContext('2d'); q.fillStyle = g; q.fillRect(0, h - 470 * z, w, 470 * z); q.globalCompositeOperation = 'destination-in'; const e = q.createLinearGradient(0, 0, w, 0); for (let i = 0; i <= 10; i++) e.addColorStop(i / 10, `rgba(0,0,0,${.4 + .6 * (1 - i / 10) ** 2})`); q.fillStyle = e; q.fillRect(0, 0, w, h); pen.drawImage(band, 0, 0);
    pen.fillStyle = '#faf0d9'; pen.font = `${27 * z}px "Microsoft YaHei"`; pen.fillText('末 班 编 组 站', 153 * z, h - 276 * z); pen.font = `bold ${86 * z}px "Microsoft YaHei"`; pen.fillText({go: '发车！', back: '收工', fallen: '误点了'}[o.variant || 'go'], 150 * z, h - 182 * z); pen.fillRect(154 * z, h - 157 * z, 200 * z, 2 * z); pen.font = `${30 * z}px "Microsoft YaHei"`; pen.fillText('过场小字占位，只看背后安不安静', 153 * z, h - 110 * z);
  }
  const saved = await fetch('/__save?name=' + (o.name || 'curtain') + '.jpg', {method: 'POST', body: await page.convertToBlob({type: 'image/jpeg', quality: .93})}); return (o.name || 'curtain') + ' ' + saved.status + (gl.getError() ? ' GL 出错' : '');
};
load().then(() => { window.READY = 1; }, e => { log('失败：' + e + ' ' + (e.stack || '')); window.READY = -1; });
