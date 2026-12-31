const API = 'https://open.feishu.cn/open-apis';
const FIELDS = ['时间', '版本', '玩家名', '心愿内容', '场景', '语言'];
const MAX_BYTES = 64 * 1024;
const TOKEN_ERRORS = new Set([99991661, 99991663, 99991668, 99991671]);
const query = new URLSearchParams({
  page_size: '500',
  sort: JSON.stringify(['时间 DESC']),
  field_names: JSON.stringify(['时间', '心愿内容'])
});

class Failure extends Error {
  constructor(status) {
    super();
    this.status = status;
  }
}

function reply(data, status = 200) {
  const headers = { 'cache-control': 'no-store', 'x-content-type-options': 'nosniff' };
  if (status === 429) headers['retry-after'] = '60';
  return Response.json(data, { status, headers });
}

// Keep only completed results in an isolate. Never reuse another request's I/O.
let current;
function settings(secret) {
  if (!secret || typeof secret !== 'string') throw new Failure(503);
  if (current?.secret === secret) return current;
  let config;
  try { config = JSON.parse(secret); } catch { throw new Failure(503); }
  if (!['app_id', 'app_secret', 'app_token', 'table_id'].every(k =>
    typeof config?.[k] === 'string' && config[k].trim() !== '') ||
    ![config.app_token, config.table_id].every(s => /^[a-zA-Z0-9_-]+$/.test(s))) {
    throw new Failure(503);
  }
  const base = API + '/bitable/v1/apps/' + config.app_token + '/tables/' + config.table_id;
  current = { secret, config, base, token: null, recent: null, revision: 0 };
  return current;
}

async function fieldsFrom(request) {
  if (!/^application\/json(?:\s*;\s*charset\s*=\s*"?utf-8"?)?$/i.test(request.headers.get('content-type') || '')) {
    throw new Failure(415);
  }
  if (Number(request.headers.get('content-length')) > MAX_BYTES) throw new Failure(413);
  if (!request.body) throw new Failure(400);
  const reader = request.body.getReader();
  const bytes = new Uint8Array(MAX_BYTES);
  let size = 0;
  for (;;) {
    const { value, done } = await reader.read();
    if (done) break;
    if (size + value.length > MAX_BYTES) {
      await reader.cancel();
      throw new Failure(413);
    }
    bytes.set(value, size);
    size += value.length;
  }
  let body;
  try {
    body = JSON.parse(new TextDecoder('utf-8', { fatal: true }).decode(bytes.subarray(0, size)));
  } catch { throw new Failure(400); }
  const fields = body?.fields;
  if (!fields || Object.keys(body).length !== 1 || Object.keys(fields).length !== FIELDS.length ||
      !FIELDS.every(k => typeof fields[k] === 'string')) throw new Failure(400);

  const { 时间, 版本, 玩家名, 心愿内容, 场景, 语言 } = fields;
  const wish = 心愿内容.replace(/^【生日】/, '');
  if (!/^\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}$/.test(时间) ||
      !Number.isFinite(Date.parse(时间.replace(' ', 'T') + 'Z')) ||
      !/^v\d{1,5}\.\d{1,5}\.\d{1,5}$/.test(版本) || !['zh-CN', 'en'].includes(语言) ||
      !玩家名.trim() || 玩家名.length > 128 || 场景.length > 256 ||
      /[\x00-\x1f]/.test(玩家名 + 场景) || wish.includes('\0') ||
      wish.length > 10000 || (wish.match(/[\p{L}\p{Nd}]/gu) || []).length < 4) {
    throw new Failure(400);
  }
  return { 时间, 版本, 玩家名, 心愿内容, 场景, 语言 };
}

async function fetchJson(url, signal, body, token) {
  const headers = { 'content-type': 'application/json; charset=utf-8' };
  if (token) headers.authorization = 'Bearer ' + token;
  const response = await fetch(url, {
    method: body ? 'POST' : 'GET',
    headers, signal, redirect: 'manual', body: body && JSON.stringify(body)
  });
  if (response.status === 429) throw new Failure(429);
  if (response.status === 401) return { expired: true };
  if (response.status >= 500 || (response.status >= 300 && response.status < 400)) throw new Failure(502);
  const json = await response.json();
  if (TOKEN_ERRORS.has(json.code)) return { expired: true };
  if (!response.ok || json.code !== 0) throw new Failure(502);
  return { json };
}

async function credentials(state, signal) {
  if (state.token?.until > Date.now()) return state.token;
  const { app_id, app_secret } = state.config;
  const { json } = await fetchJson(API + '/auth/v3/tenant_access_token/internal', signal, { app_id, app_secret });
  if (!json || typeof json.tenant_access_token !== 'string' || !json.tenant_access_token) throw new Failure(502);
  const until = Date.now() + Math.max(0, Number(json.expire) - 60) * 1000;
  state.token = { value: json.tenant_access_token, until };
  return state.token;
}

async function table(state, signal, path, body) {
  // Only an explicit token rejection permits a retry. An interrupted write may already exist.
  for (let i = 0; i < 2; i++) {
    const token = await credentials(state, signal);
    const result = await fetchJson(state.base + path, signal, body, token.value);
    if (!result.expired) return result.json.data;
    if (state.token === token) state.token = null;
  }
  throw new Failure(502);
}

function plain(value) {
  if (typeof value === 'string') return value;
  if (!Array.isArray(value)) return '';
  return value.map(part => typeof part?.text === 'string' ? part.text : '').join('');
}

async function recent(state, signal) {
  if (state.recent?.until > Date.now()) return state.recent.data;
  const revision = state.revision;
  const data = await table(state, signal, '/records?' + query);
  if (!Array.isArray(data?.items)) throw new Failure(502);
  const items = [];
  for (const row of data.items.slice(0, 500)) {
    const 时间 = plain(row?.fields?.时间);
    const 心愿内容 = plain(row?.fields?.心愿内容);
    // Exclude temporary end-to-end probes even if the table grants only create/read.
    if (时间 === '2000-01-01 00:00:00' && /^许愿台验证 [0-9a-f-]{36}$/.test(心愿内容)) continue;
    if (心愿内容.trim()) items.push({ fields: { 时间, 心愿内容 } });
  }
  const result = { code: 0, data: { items } };
  if (revision === state.revision) state.recent = { data: result, until: Date.now() + 30000 };
  return result;
}

async function run(request, env) {
  const { pathname, search } = new URL(request.url);
  if (pathname === '/v1/health' && !search && request.method === 'GET') {
    settings(env.WISH_CONFIG);
    return reply({ ok: true });
  }
  const check = pathname === '/v1/check';
  if (search || (!check && pathname !== '/v1/wishes')) throw new Failure(404);
  const write = request.method === 'POST';
  if (!write && (check || request.method !== 'GET')) throw new Failure(405);
  const limit = write ? env.WRITE_LIMIT : env.READ_LIMIT;
  if (!limit) throw new Failure(503);
  const key = pathname + ':' + (request.headers.get('cf-connecting-ip') || 'unknown');
  if (!(await limit.limit({ key })).success) throw new Failure(429);

  const fields = write ? await fieldsFrom(request) : null;
  const state = settings(env.WISH_CONFIG);
  const signal = AbortSignal.timeout(8000);
  if (!write) return reply(await recent(state, signal));
  if (check) {
    const data = await table(state, signal, '/fields?page_size=100');
    if (!Array.isArray(data?.items) || !FIELDS.every(name =>
      data.items.some(col => col.field_name === name && col.type === 1))) throw new Failure(502);
  } else {
    const data = await table(state, signal, '/records', { fields });
    if (!data?.record?.record_id) throw new Failure(502);
    state.revision++;
    state.recent = null;
  }
  return reply({ code: 0, ok: true });
}

export default {
  async fetch(request, env) {
    try {
      return await run(request, env);
    } catch (error) {
      const status = error instanceof Failure ? error.status :
        ['AbortError', 'TimeoutError'].includes(error?.name) ? 504 : 502;
      return reply({ code: status, ok: false }, status);
    }
  }
};
