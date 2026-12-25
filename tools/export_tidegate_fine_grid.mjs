// 潮闸镇地面的高清分区：把布局唯一数据源 docs/design/tidegate-town/v2/js/layout.js 原样按 11 厘米一格重算一遍。
// 不改布局、不改碰撞，只是把 1 米一格的同一套矩形、曲线、斜坡算细，给 tools/build_tidegate_ground.py 画地面用。
// 用法：node tools/export_tidegate_fine_grid.mjs   → ArtSource/Tidegate/surface/ground/fine_*.bin、fine.json，标记 TIDEGATE_FINE_OK
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL, fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const out = path.join(root, 'ArtSource/Tidegate/surface/ground');
fs.mkdirSync(out, { recursive: true });
const RECT = { x0: -114, width: 228, cols: 2048, rows: 1688 };                       // 可玩区四周各多出 24 米（一屏约 28 × 20 米）
const S = RECT.cols / RECT.width, depth = RECT.rows / S, z0 = -depth / 2;

let text = fs.readFileSync(path.join(root, 'docs/design/tidegate-town/v2/js/layout.js'), 'utf8');
const swap = (from, to) => { if (text.split(from).length !== 2) throw new Error('layout.js 对不上：' + from.slice(0, 60)); text = text.replace(from, () => to); };
swap('export const W = 180, H = 140, OX = -90, OZ = -70, N = W * H;', `export const S = ${S}, W = ${RECT.cols}, H = ${RECT.rows}, OX = ${RECT.x0}, OZ = ${z0}, N = W * H;\nexport const under = new Uint8Array(N).fill(255);`);
swap('const i = Math.floor(x - OX), j = Math.floor(z - OZ); return', 'const i = Math.floor((x - OX) * S), j = Math.floor((z - OZ) * S); return');
swap('const i0 = Math.max(0, Math.ceil(x0 - OX - 0.5)), i1 = Math.min(W - 1, Math.ceil(x1 - OX - 0.5) - 1);', 'const i0 = Math.max(0, Math.ceil((x0 - OX) * S - 0.5)), i1 = Math.min(W - 1, Math.ceil((x1 - OX) * S - 0.5) - 1);');
swap('const j0 = Math.max(0, Math.ceil(z0 - OZ - 0.5)), j1 = Math.min(H - 1, Math.ceil(z1 - OZ - 0.5) - 1);', 'const j0 = Math.max(0, Math.ceil((z0 - OZ) * S - 0.5)), j1 = Math.min(H - 1, Math.ceil((z1 - OZ) * S - 0.5) - 1);');
swap('fn(j * W + i, OX + i + 0.5, OZ + j + 0.5);', 'fn(j * W + i, OX + (i + 0.5) / S, OZ + (j + 0.5) / S);');
swap('flag[k] &= ~(F_WALL | F_PROP); zone[k] = Z.WOOD; });', 'flag[k] &= ~(F_WALL | F_PROP); if (under[k] === 255) under[k] = zone[k]; zone[k] = Z.WOOD; });'); // 栈桥、木桥底下原来是什么地
swap('(hash(x | 0, z | 0) > 0.3 ? Z.GRASS : Z.ROCK)', '(patch(x, z) > 0.40 ? Z.GRASS : Z.ROCK)');       // 灯塔岬的草和岩原是 1 米棋盘格，改成连片
text += `\nfunction patch(x, z) { const f = (u, v) => { const i = Math.floor(u), j = Math.floor(v), a = smooth(u - i), b = smooth(v - j); return lerp(lerp(hash(i, j), hash(i + 1, j), a), lerp(hash(i, j + 1), hash(i + 1, j + 1), a), b); }; return f(x / 3.4, z / 3.4) * 0.65 + f(x / 1.3 + 40, z / 1.3 + 9) * 0.35; }\n`;
const patched = path.join(out, '_layout_fine.mjs');
fs.writeFileSync(patched, text);
const L = await import(pathToFileURL(patched));
fs.unlinkSync(patched);

// 可玩区外：同一套海岸 / 灯塔岬 / 小河 / 码头外延公式（terrain.js outerH 的地表部分），道路顺着原方向再延出去
const outer = new Uint8Array(L.N), Z = L.Z;
for (let j = 0; j < L.H; j++) for (let i = 0; i < L.W; i++) {
  const x = L.OX + (i + 0.5) / S, z = L.OZ + (j + 0.5) / S; let zn = Z.GRASS;
  if (z > 6) {
    const coast = 17 + 2.2 * Math.sin(x * 0.09) + 1.4 * Math.sin(x * 0.23 + 1.3), t = (z - coast) / 9;
    if (z >= coast) { zn = t < 0.5 ? Z.SAND : Z.MUD; if (z > 61 + 3 * Math.sin(x * 0.11 + 0.7) + 1.8 * Math.sin(x * 0.29)) zn = Z.SEABED; }
    if (x > 44) { const cx = 72 - (z > 34 ? (z - 34) * 0.6 : 0) + 3 * Math.sin(z * 0.2), cz = 64 + 2 * Math.sin(x * 0.25), d = Math.min(x - cx, cz - z); if (d > 0) zn = d < 3 ? Z.ROCK : Z.GRASS; }
  }
  if (x < -90 && z > 6 && z < 40 && (z - 30) / 12 < 0.5) zn = Z.CONC;
  if (z < -70) { const d = Math.abs(x - (33 + 6 * Math.sin((z + 70) * 0.04))); if (d < 5) zn = Z.SEABED; else if (d < 8) zn = Z.SAND; }
  if (x < -90 && z > -12 && z < -6) zn = Z.ROAD;
  if (z < -70 && x > -78 && x < -72) zn = Z.ROAD;
  outer[j * L.W + i] = zn;
}
const zone = Uint8Array.from(L.zone, (v, k) => (v === Z.WOOD && L.under[k] !== 255) ? L.under[k] : v);
const deck = Uint8Array.from(L.zone, v => v === Z.WOOD ? 1 : 0);
const save = (name, a) => fs.writeFileSync(path.join(out, name), Buffer.from(a.buffer, a.byteOffset, a.byteLength));
save('fine_zone.bin', zone); save('fine_deck.bin', deck); save('fine_outer.bin', outer); save('fine_walk.bin', L.hgt); save('fine_ground.bin', L.vis); save('fine_flag.bin', L.flag);
fs.writeFileSync(path.join(out, 'fine.json'), JSON.stringify({
  cols: L.W, rows: L.H, x0: L.OX, z0: L.OZ, width: RECT.width, depth, cellsPerMetre: S, zones: Z, flags: { wall: L.F_WALL, prop: L.F_PROP, lagoon: L.F_LAG, deck: L.F_DECK },
  buildings: L.BUILDINGS, exits: L.EXTRACTS, props: L.BIG_PROPS, containers: L.CONTAINERS, valves: L.VALVES, channels: L.CHANNELS, wreck: L.WRECK,
}, null, 1));
console.log('TIDEGATE_FINE_OK', L.W, L.H, S.toFixed(5), 'z0', L.OZ, 'zones', Object.entries(Z).map(([k, v]) => k + ':' + zone.reduce((s, q) => s + (q === v ? 1 : 0), 0)).join(' '));
