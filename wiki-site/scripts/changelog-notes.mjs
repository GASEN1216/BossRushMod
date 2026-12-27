/**
 * changelog-notes.mjs — 从版本日志原文里取「发布日期」和几条要点。
 *
 * 首页「最近更新」与更新日志时间线（WikiTimeline）都用它。要点直接来自
 * WikiContent/{zh,en}/changelog__v*.md，不另写一份摘要：写日志的人不用多维护一处，
 * 两边也不会对不上。
 *
 * 取法：先取专门起了名字的小节标题（「岚潮外溢重做」），不够再取改动条目的开头——
 * 加粗的开头就是现成的短句，没加粗的取第一句，太长截到逗号。
 */
import { existsSync, readFileSync } from 'fs';
import { join } from 'path';
import { MOD_ROOT } from './entry-map.mjs';

const DATE_HEADING = /^(发布日期|release date)$/i;
/** 每一版都有的通用小节：标题本身不说明改了什么 */
const COMMON_HEADING = /^(发布日期|新内容|调整|修复|release date|new|changes|fixes)$/i;
/** 新地图那几版的加粗小标题，不是改动 */
const SUBTOPIC = /^(怎么去|getting there)$/i;

const plain = (text) =>
  text
    .replace(/!\[[^\]]*\]\([^)]*\)/g, '')
    .replace(/\[([^\]]+)\]\([^)]*\)/g, '$1')
    .replace(/\*\*|`/g, '')
    .trim();

/** 半句话（「退出重进后」「Once both lights are fixed」）单独拿出来没有意思，得接上后半句 */
const isFragment = (clause) =>
  /(后|时|里|前|越多)$/.test(clause) || /^(after|once|if|when|while|at|in)\b/i.test(clause);

/** 一条改动压成一句短话 */
export function leadOf(item) {
  const bold = item.match(/^\*\*(.+?)\*\*/);
  if (bold) {
    const name = plain(bold[1]).replace(/[:：。.]$/, '');
    if (!isFragment(name)) return name;
  }
  const text = plain(item).replace(/,?\s*(e\.g\.|i\.e\.).*$/, '');
  // 英文页里也会出现「卢敖」这种人名，连着四个汉字才算中文句子
  const cjk = /[一-龥]{4}/.test(text);
  const sentence = text.split(cjk ? /[。；：]/ : /\.(?:\s|$)|;\s|:\s/)[0].trim();
  if (sentence.length <= (cjk ? 32 : 110)) return sentence;

  const comma = cjk ? '，' : ', ';
  const clauses = sentence.split(comma);
  let lead = clauses[0];
  for (let i = 1; i < clauses.length && (isFragment(lead) || lead.length < (cjk ? 6 : 24)); i++) {
    lead += comma + clauses[i];
  }
  return lead;
}

/** 日志原文 → { date: 'YYYY-MM-DD' | '', notes: string[] } */
export function parseRelease(markdown, limit) {
  const sections = [];
  for (const line of markdown.replace(/\r\n/g, '\n').split('\n')) {
    const heading = line.match(/^#{2,4}\s+(.+?)\s*$/);
    if (heading) {
      sections.push({ title: plain(heading[1]), items: [] });
      continue;
    }
    const bullet = line.match(/^[-*]\s+(.+)$/);
    if (bullet && sections.length) sections[sections.length - 1].items.push(bullet[1]);
  }

  const date = sections.find((s) => DATE_HEADING.test(s.title))?.items[0]?.match(/\d{4}-\d{2}-\d{2}/)?.[0] ?? '';
  const named = sections.filter((s) => s.items.length && !COMMON_HEADING.test(s.title)).map((s) => s.title);
  const leads = sections
    .filter((s) => COMMON_HEADING.test(s.title) && !DATE_HEADING.test(s.title))
    .flatMap((s) => s.items.map(leadOf));

  const notes = [];
  for (const note of [...named, ...leads]) {
    if (note && !SUBTOPIC.test(note) && !notes.includes(note)) notes.push(note);
  }
  return { date, notes: notes.slice(0, limit) };
}

/** 读某个版本的日志；文件不在就返回空的 */
export function readRelease(entryId, lang, limit = 4) {
  const file = join(MOD_ROOT, 'WikiContent', lang, `${entryId}.md`);
  return existsSync(file) ? parseRelease(readFileSync(file, 'utf-8'), limit) : { date: '', notes: [] };
}

/** 更新日志总览里每个大版本的一句话：`- **2.9.x**：…` → { '2.9': '…' }，英文补句首大写 */
export function readSeriesSummaries(lang) {
  const file = join(MOD_ROOT, 'WikiContent', lang, 'changelog__highlights.md');
  const out = {};
  if (!existsSync(file)) return out;
  for (const m of readFileSync(file, 'utf-8').matchAll(/^[-*]\s+\*\*(\d+\.\d+)\.x\*\*\s*[:：]\s*(.+?)\s*$/gm)) {
    const text = plain(m[2]);
    out[m[1]] = text[0].toUpperCase() + text.slice(1);
  }
  return out;
}
