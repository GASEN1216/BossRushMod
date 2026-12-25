import { CATALOG_PATH, readCatalog, versionOf } from '../../../scripts/entry-map.mjs'
import { readRelease, readSeriesSummaries } from '../../../scripts/changelog-notes.mjs'

/**
 * release-notes.data.mts — 每个版本的日期与要点，按大版本（2.9.x）归成段。
 * 只有更新日志总览的时间线（WikiTimeline）用；版本列表本身在 changelog.data.mts。
 */

export interface ReleaseNote {
  version: string
  path: string
  date: string
  zh: string[]
  en: string[]
}

export interface ReleaseSeries {
  /** '2.9' */
  id: string
  zh: string
  en: string
  releases: ReleaseNote[]
}

declare const data: ReleaseSeries[]
export { data }

export default {
  watch: [CATALOG_PATH],
  load(): ReleaseSeries[] {
    const summary = { zh: readSeriesSummaries('zh'), en: readSeriesSummaries('en') }
    const series = new Map<string, ReleaseSeries>()

    const rows = readCatalog()
      .map((row) => ({ row, sort: versionOf(row.entryId) as number[] | null }))
      .filter((x): x is { row: typeof x.row; sort: number[] } => x.sort !== null)
      .sort((a, b) => b.sort[0] - a.sort[0] || b.sort[1] - a.sort[1] || b.sort[2] - a.sort[2])

    for (const { row, sort } of rows) {
      const id = `${sort[0]}.${sort[1]}`
      if (!series.has(id)) {
        series.set(id, { id, zh: summary.zh[id] ?? '', en: summary.en[id] ?? '', releases: [] })
      }
      const zh = readRelease(row.entryId, 'zh')
      series.get(id)!.releases.push({
        version: sort.join('.'),
        path: `/changelog/v${sort.join('.')}`,
        date: zh.date,
        zh: zh.notes,
        en: readRelease(row.entryId, 'en').notes,
      })
    }
    return [...series.values()]
  },
}
