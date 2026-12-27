import { CATALOG_PATH, readCatalog, versionOf } from '../../../scripts/entry-map.mjs'
import { readRelease } from '../../../scripts/changelog-notes.mjs'

/**
 * changelog.data.mts — 全部版本的列表（按版本号降序）。
 * 首页「最近更新」取前几条；门户栏、面包屑与同类导航（useWiki 的虚拟类目）取全部。
 * 每一版的要点只给最近 RECENT 版带上：这份数据随主题打进每一页都要下载的 bundle，
 * 全部版本的要点在 release-notes.data.mts，只有更新日志总览会去取。
 *
 * VitePress 数据加载器：load() 在构建期跑在 Node 里，产物被静态内联进页面，
 * 所以首页组件不必在浏览器里读文件，也不用把 catalog.tsv 打进 bundle。
 *
 * 排序按语义版本号数值比较，不能按字符串——否则 v2.1.9 会排在 v2.1.37 后面。
 * catalog.tsv 的读取与版本号解析都在 scripts/entry-map.mjs，与 sync / config / feed 共用一份。
 */

export interface ChangelogRelease {
  version: string
  /** 不带语言前缀的站内路径 */
  path: string
  zh: string
  en: string
  /** 发布日期 YYYY-MM-DD，取自日志正文 */
  date: string
  notesZh?: string[]
  notesEn?: string[]
}

/** 首页要展开写的版本数 */
const RECENT = 6

declare const data: ChangelogRelease[]
export { data }

export default {
  watch: [CATALOG_PATH],
  load(): ChangelogRelease[] {
    return readCatalog()
      .map((row) => ({ row, sort: versionOf(row.entryId) as number[] | null }))
      .filter((x): x is { row: typeof x.row; sort: number[] } => x.sort !== null)
      .sort((a, b) => b.sort[0] - a.sort[0] || b.sort[1] - a.sort[1] || b.sort[2] - a.sort[2])
      .map(({ row, sort }, index) => {
        const version = sort.join('.')
        const zh = readRelease(row.entryId, 'zh')
        const release: ChangelogRelease = {
          version,
          path: `/changelog/v${version}`,
          zh: row.titleZh,
          en: row.titleEn,
          date: zh.date,
        }
        if (index < RECENT) {
          release.notesZh = zh.notes
          release.notesEn = readRelease(row.entryId, 'en').notes
        }
        return release
      })
  },
}
