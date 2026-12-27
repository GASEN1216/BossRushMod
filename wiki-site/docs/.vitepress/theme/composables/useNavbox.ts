/**
 * useNavbox.ts — 给类目里的条目分组。
 *
 * 类目主页的宫格（WikiCardGrid）、页尾导航（WikiNavbox）、速查对比表（WikiCompare）
 * 和首页共用这一份，组名与顺序写在 structure.mts 的 groups 里。
 *
 * 条目归哪组：先看它自己的 group；没写就拿速查框眉标的第一段去对组名
 * （「近战武器 · 火焰」→「近战武器」）；类目没声明 groups 的，眉标第一段直接当组名。
 * 都对不上的归到「其它」，排在最后。
 */
import { INFOBOX } from '../../data/infobox.mts'
import type { Locale, WikiCategory, WikiEntry } from '../../data/structure.mts'

export interface EntryGroup {
  id: string
  label: string
  entries: WikiEntry[]
}

const trim = (path: string) => (path.length > 1 ? path.replace(/\/$/, '') : path)
const lead = (eyebrow: string) => eyebrow.split(' · ')[0].trim()

/** 类目主页自己不进分组：读者就站在那一页上。空组不返回。 */
export function groupEntries(
  category: WikiCategory,
  locale: Locale,
  otherLabel: string
): EntryGroup[] {
  const declared = category.groups ?? []
  const groups = new Map<string, EntryGroup>(
    declared.map((g) => [g.id, { id: g.id, label: locale === 'en' ? g.en : g.zh, entries: [] }])
  )
  const other: EntryGroup = { id: 'other', label: otherLabel, entries: [] }

  for (const entry of category.entries) {
    if (trim(entry.path) === trim(category.path)) continue
    const box = INFOBOX[trim(entry.path)]
    const zh = box ? lead(box.eyebrowZh) : ''
    const id =
      entry.group ?? declared.find((g) => g.zh === zh)?.id ?? (declared.length ? '' : zh)

    if (id && !groups.has(id)) {
      groups.set(id, { id, label: locale === 'en' && box ? lead(box.eyebrowEn) : zh || id, entries: [] })
    }
    ;(groups.get(id) ?? other).entries.push(entry)
  }

  return [...groups.values(), other].filter((group) => group.entries.length)
}
