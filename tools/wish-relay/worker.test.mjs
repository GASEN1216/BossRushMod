import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import worker from './worker.mjs';

const fields = {
  时间: '2026-12-29 10:11:12', 版本: 'v2.10.2', 玩家名: '旅鸭',
  心愿内容: '一路平安！', 场景: '', 语言: 'zh-CN'
};
const columns = Object.keys(fields).map(field_name => ({ field_name, type: 1 }));
const success = { code: 0, ok: true };
const auth = { code: 0, tenant_access_token: 'mock-token', expire: 7200 };
const saved = { code: 0, data: { record: { record_id: 'internal-only', fields } } };
const records = { code: 0, data: { items: [saved.data.record] } };
const allow = { async limit() { return { success: true }; } };
let id = 0;

function mockWorker(t, ...responses) {
  const env = {
    WISH_CONFIG: JSON.stringify({
      app_id: 'mock-id', app_secret: 'mock-secret', app_token: 'app', table_id: 'tbl' + (++id)
    }),
    READ_LIMIT: allow, WRITE_LIMIT: allow
  };
  const calls = [];
  t.mock.method(globalThis, 'fetch', async (url, init) => {
    calls.push({ url: new URL(url), ...init });
    const value = responses.shift();
    if (value instanceof Error) throw value;
    if (value instanceof Response) return value;
    return Response.json(value);
  });

  async function send(path = '/v1/wishes', data, type = 'application/json; charset=utf-8') {
    const req = new Request('https://example.org' + path, {
      method: data === undefined ? 'GET' : 'POST',
      headers: { 'Content-Type': type, 'CF-Connecting-IP': '192.0.2.1' },
      body: typeof data === 'string' ? data : JSON.stringify(data)
    });
    const res = await worker.fetch(req, env);
    const json = await res.json();
    assert.equal(res.headers.get('cache-control'), 'no-store');
    if (!res.ok) assert.deepEqual(json, { code: res.status, ok: false });
    return { status: res.status, json };
  }
  return { env, calls, send };
}

test('production config declares both rate limits and disables observability', () => {
  const config = JSON.parse(readFileSync(new URL('wrangler.jsonc', import.meta.url)));
  assert.deepEqual(config.ratelimits.map(l => l.name).sort(), ['READ_LIMIT', 'WRITE_LIMIT']);
  assert.equal(config.observability.enabled, false);
  assert.equal(config.workers_dev, true);
  assert.equal(config.vars, undefined);
});

test('only two plain fields survive, rich text joins and local writes evict the cache', async t => {
  const row = { ...fields, 心愿内容: [{ text: '旅途', link: 'hidden' }, { text: '平安' }], 时间: [{ text: fields.时间 }] };
  const items = [{ fields: row, record_id: 'hidden' }, { fields: { 心愿内容: ' ' } },
    { fields: { 时间: '2000-01-01 00:00:00', 心愿内容: '许愿台验证 12345678-1234-1234-1234-123456789abc' } }];
  const { calls, send } = mockWorker(t, auth, { code: 0, data: { items } }, saved, records);
  const expected = { code: 0, data: { items: [{ fields: { 时间: fields.时间, 心愿内容: '旅途平安' } }] } };
  assert.deepEqual((await send()).json, expected);
  assert.deepEqual((await send()).json, expected);
  assert.equal(calls.length, 2);
  const query = calls[1].url.searchParams;
  assert.equal(query.get('sort'), '["时间 DESC"]');
  assert.equal(query.get('page_size'), '500');
  assert.equal(query.get('field_names'), '["时间","心愿内容"]');
  assert.deepEqual((await send('/v1/wishes', { fields })).json, success);
  assert.deepEqual(JSON.parse(calls[2].body), { fields });
  assert.equal(calls[2].method, 'POST');
  assert.match(calls[2].url.pathname, /\/records$/);
  assert.equal((await send()).json.data.items[0].fields.心愿内容, fields.心愿内容);
  assert.equal(calls.length, 4);
  for (const call of calls) {
    assert.equal(call.url.origin, 'https://open.feishu.cn');
    assert.equal(call.redirect, 'manual');
    assert.ok(call.signal instanceof AbortSignal);
  }
});

test('preflight uses the real submission rules and reads the six text fields without a write', async t => {
  const schema = items => ({ code: 0, data: { items } });
  const { calls, send } = mockWorker(t, auth, schema(columns), schema(columns.slice(1)),
    schema([{ ...columns[0], type: 5 }, ...columns.slice(1)]));
  const body = { fields: { ...fields, 心愿内容: '【生日】' + 'abcd'.repeat(2500) } };
  assert.deepEqual((await send('/v1/check', body)).json, success);
  assert.equal((await send('/v1/check', body)).status, 502);
  assert.equal((await send('/v1/check', body)).status, 502);
  assert.equal(calls.length, 4);
  for (const call of calls.slice(1)) {
    assert.match(call.url.pathname, /\/fields$/);
    assert.equal(call.method, 'GET');
    assert.equal(call.body, undefined);
  }
});

test('rejects bad schemas, malformed inputs and oversized streams before accessing Feishu', async t => {
  const { send, calls } = mockWorker(t);
  for (const path of ['/v1/check', '/v1/wishes']) {
    for (const changes of [
      { 版本: '2.10' }, { 时间: 'yesterday' }, { 语言: 'unknown' }, { 场景: [] },
      { 心愿内容: '【生日】三字啊！！！' }, { 心愿内容: ' '.repeat(10000) + 'abcd' },
      { 玩家名: 'test\nname' }, { extra: 'unintended' }
    ]) assert.equal((await send(path, { fields: { ...fields, ...changes } })).status, 400);
    assert.equal((await send(path, { fields, url: 'https://example.org' })).status, 400);
    assert.equal((await send(path, '{')).status, 400);
    assert.equal((await send(path, { fields }, 'text/plain')).status, 415);
    assert.equal((await send(path, '鸭'.repeat(22000))).status, 413);
  }
  assert.equal((await send('/v1/check')).status, 405);
  assert.equal((await send('/v1/wishes?view=extra')).status, 404);
  assert.equal((await send('/v1/other')).status, 404);
  assert.equal(calls.length, 0);
});

test('missing bindings and rate limits stop reads and writes before upstream auth', async t => {
  const { send, env, calls } = mockWorker(t);
  env.WISH_CONFIG = '';
  assert.equal((await send()).status, 503);
  env.READ_LIMIT = null;
  assert.equal((await send()).status, 503);
  env.WRITE_LIMIT = env.READ_LIMIT = { async limit() { return { success: false }; } };
  assert.equal((await send()).status, 429);
  assert.equal((await send('/v1/wishes', { fields })).status, 429);
  assert.equal(calls.length, 0);
});

test('refreshes the tenant token once on explicit expiry, even when HTTP status is 200', async t => {
  const { calls, send } = mockWorker(t, auth, { code: 99991663 }, { ...auth, tenant_access_token: 'new' }, saved);
  assert.deepEqual((await send('/v1/wishes', { fields })).json, success);
  assert.equal(calls[1].headers.authorization, 'Bearer mock-token');
  assert.equal(calls[3].headers.authorization, 'Bearer new');
  assert.equal(calls.length, 4);
});

test('no retry after ambiguous writes, no detailed error leaks or redirects', async t => {
  const { calls, send } = mockWorker(t, auth,
    new DOMException('private info', 'TimeoutError'),
    { code: 10001, msg: 'internal details' },
    Response.redirect('https://example.org/private'),
    new Response('private details', { status: 429 }),
    { code: 0, data: {} });
  for (const status of [504, 502, 502, 429, 502]) {
    assert.equal((await send('/v1/wishes', { fields })).status, status);
  }
  assert.equal(calls.length, 6);
});

test('a new secret cannot reuse cached entries or auth from a previous table', async t => {
  const empty = { code: 0, data: { items: [] } };
  const { env, send, calls } = mockWorker(t, auth, records, auth, empty);
  assert.equal((await send()).json.data.items.length, 1);
  env.WISH_CONFIG = env.WISH_CONFIG.replace(/tbl\d+/, 'tblNew');
  assert.deepEqual((await send()).json, empty);
  assert.equal(calls.length, 4);
  assert.match(calls[3].url.pathname, /\/tblNew\/records$/);
});

test('connectivity check never reads the table or returns configuration', async t => {
  const { send, calls } = mockWorker(t);
  const r = await send('/v1/health');
  assert.equal(r.status, 200);
  assert.deepEqual(r.json, { ok: true });
  assert.equal(calls.length, 0);
});
