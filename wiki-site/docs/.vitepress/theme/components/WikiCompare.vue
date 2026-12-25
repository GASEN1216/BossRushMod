<script setup lang="ts">
/**
 * WikiCompare — 类目主页的「速查对比」表。
 *
 * 读者要比两把武器，扫一行就够。速查框（WikiInfobox）已经把每个条目的硬数据
 * 结构化在 infobox.mts 里，这里只是把同一类目下所有条目的速查框**横向拼成一张表**——
 * 数据仍然只有那一份，本组件零维护。只有 structure.mts 里写了 compare 的类目出这张表。
 *
 * 分组：与宫格、页尾导航同一份（composables/useNavbox.ts），近战 / 枪械 / 套装 / 图腾
 *   各一张，各自的列才可比。
 * 列：六成以上的条目都有的标签才成列，按首次出现的顺序排。少数条目才有的属性
 *   留在它自己的条目页——否则一张表拖出十几列，大半是「—」。
 *   组里只有一个条目时不出表：一行没什么可比的。
 * 别名：「获取」与「来源」、「触发」与「效果」在数据里是两种写法、一个意思，
 *   合并成一列。这是表现层的合并，不动 infobox.mts。
 * 排序：点表头。值开头有数字按数字排，星级按 ★ 的个数，都没有按字符串；
 *   缺值的行永远沉底。
 * 样式：表格用 theme/css/content.css 里的 table.terraria（与正文表格同一套皮），
 *   排序表头在 widgets.css §4；带 tier 的格子复用稀有度色片 .wiki-rarity，
 *   定义在 widgets.css §0（与 WikiInfobox 共用，刻意不放在任一组件的 <style> 里）。
 */
import { computed, ref } from 'vue'
import WikiIcon from './WikiIcon.vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'
import { groupEntries } from '../composables/useNavbox'
import { columnKind } from '../composables/tableColumns'
import { INFOBOX } from '../../data/infobox.mts'
import type { WikiCategory, WikiEntry } from '../../data/structure.mts'

const props = defineProps<{ category: WikiCategory }>()

const ui = useUiText()
const { locale, t, href, entryLabel } = useWiki()

interface Cell {
  text: string
  tier?: number
}
interface Row {
  entry: WikiEntry
  cells: Record<string, Cell>
}
interface Group {
  key: string
  label: string
  columns: string[]
  /** 列 → 版式类（见 tableColumns.ts） */
  kinds: Record<string, string>
  rows: Row[]
}

const ALIAS: Record<string, string> = {
  获取: '来源',
  Availability: 'Source',
  触发: '效果',
  Trigger: 'Effect',
  基础伤害: '伤害',
  'Base damage': 'Damage',
  基础生命: '生命值',
  'Base health': 'Health',
}

/** 速查框里给人查的、但拿来「比」没有意义的行：内部 TypeID 留在条目页，不进对比表。 */
const HIDDEN = new Set(['物品 ID', 'Internal ID'])

const NAME_COL = '__name'

/** 一列至少要有这么多比例的条目填得上，才值得占一列。 */
const COLUMN_FILL = 0.6

/** 把一组条目的速查框拼成一张表；凑不出可比的内容就返回 null。 */
function buildTable(key: string, label: string, entries: WikiEntry[]): Group | null {
  const en = locale.value === 'en'
  const group: Group = { key, label, columns: [], kinds: {}, rows: [] }

  for (const entry of entries) {
    const box = INFOBOX[entry.path.replace(/\/$/, '')]
    if (!box) continue
    const cells: Record<string, Cell> = {}
    for (const row of box.rows) {
      const raw = en ? row.en : row.zh
      if (HIDDEN.has(raw)) continue
      const col = ALIAS[raw] ?? raw
      if (!(col in cells)) cells[col] = { text: en ? row.ve || row.vz : row.vz, tier: row.tier }
      if (!group.columns.includes(col)) group.columns.push(col)
    }
    group.rows.push({ entry, cells })
  }

  if (group.rows.length < 2) return null
  const need = Math.max(2, Math.ceil(group.rows.length * COLUMN_FILL))
  group.columns = group.columns.filter(
    (col) => group.rows.filter((row) => col in row.cells).length >= need
  )
  for (const col of group.columns) {
    group.kinds[col] = columnKind(group.rows.map((row) => row.cells[col]?.text ?? ''))
  }
  return group.columns.length ? group : null
}

const groups = computed<Group[]>(() =>
  groupEntries(props.category, locale.value, ui.value.otherEntries)
    .map((set) => buildTable(set.id, set.label, set.entries))
    .filter((table): table is Group => table !== null)
)

// ── 排序 ────────────────────────────────────────────────
const sortState = ref<Record<string, { col: string; dir: 1 | -1 }>>({})

function toggle(groupKey: string, col: string) {
  const current = sortState.value[groupKey]
  const dir: 1 | -1 = current && current.col === col && current.dir === 1 ? -1 : 1
  sortState.value = { ...sortState.value, [groupKey]: { col, dir } }
}

/** tablesorter 那套类名：升 headerSortUp / 降 headerSortDown，样式在 widgets.css §4 */
function sortClass(groupKey: string, col: string): string {
  const s = sortState.value[groupKey]
  if (!s || s.col !== col) return ''
  return s.dir === 1 ? 'headerSortUp' : 'headerSortDown'
}

function ariaSort(groupKey: string, col: string): 'ascending' | 'descending' | 'none' {
  const s = sortState.value[groupKey]
  if (!s || s.col !== col) return 'none'
  return s.dir === 1 ? 'ascending' : 'descending'
}

/** 「6（史诗）」→ 6，「1.56 / 2.22 米」→ 1.56，「★★★☆☆」→ 3；没有数字 → null */
function numeric(text: string): number | null {
  if (text.includes('★')) return (text.match(/★/g) ?? []).length
  const m = text.match(/-?\d+(?:\.\d+)?/)
  return m ? parseFloat(m[0]) : null
}

function compareCells(a: Cell, b: Cell): number {
  const na = numeric(a.text)
  const nb = numeric(b.text)
  if (na !== null && nb !== null) return na - nb
  if (na !== null) return -1
  if (nb !== null) return 1
  return a.text.localeCompare(b.text, locale.value === 'en' ? 'en' : 'zh')
}

function sortedRows(group: Group): Row[] {
  const s = sortState.value[group.key]
  if (!s) return group.rows
  const lang = locale.value === 'en' ? 'en' : 'zh'
  const rows = group.rows.slice()
  if (s.col === NAME_COL) {
    return rows.sort((x, y) => entryLabel(x.entry).localeCompare(entryLabel(y.entry), lang) * s.dir)
  }
  return rows.sort((x, y) => {
    const a = x.cells[s.col]
    const b = y.cells[s.col]
    if (!a && !b) return 0
    if (!a) return 1
    if (!b) return -1
    return compareCells(a, b) * s.dir
  })
}
</script>

<template>
  <section v-if="groups.length" class="wiki-compare brs-compare" :aria-label="t('速查对比', 'Comparison table')">
    <h2 id="compare" class="brs-compare__title">
      {{ t('速查对比', 'Compare at a glance') }}
      <span class="brs-compare__hint">{{ t('点击表头排序', 'Click a header to sort') }}</span>
    </h2>

    <div v-for="group in groups" :key="group.key" class="brs-compare__group">
      <h3 v-if="groups.length > 1" class="brs-compare__subtitle">
        {{ group.label }}
        <span class="brs-compare__count">{{ group.rows.length }}</span>
      </h3>

      <div class="brs-table-scroll">
        <table class="terraria lined sortable">
          <thead>
            <tr>
              <th
                scope="col"
                class="headerSort"
                :class="sortClass(group.key, NAME_COL)"
                :aria-sort="ariaSort(group.key, NAME_COL)"
              >
                <button type="button" @click="toggle(group.key, NAME_COL)">
                  {{ t('名称', 'Name') }}
                  <span class="headerSort__arrow" aria-hidden="true"></span>
                </button>
              </th>
              <th
                v-for="col in group.columns"
                :key="col"
                scope="col"
                class="headerSort"
                :class="sortClass(group.key, col)"
                :aria-sort="ariaSort(group.key, col)"
              >
                <button type="button" @click="toggle(group.key, col)">
                  {{ col }}
                  <span class="headerSort__arrow" aria-hidden="true"></span>
                </button>
              </th>
            </tr>
          </thead>
          <tbody>
            <tr v-for="row in sortedRows(group)" :key="row.entry.path">
              <th scope="row">
                <a class="i" :href="href(row.entry.path)">
                  <!-- 名字就在同一格里，图标再报一次等于念两遍 -->
                  <WikiIcon :icon="row.entry.icon" label="" :size="26" />
                  <span>{{ entryLabel(row.entry) }}</span>
                </a>
              </th>
              <td
                v-for="col in group.columns"
                :key="col"
                :class="[group.kinds[col], { 'is-empty': !row.cells[col] }]"
              >
                <template v-if="row.cells[col]">
                  <span v-if="row.cells[col].tier" class="wiki-rarity" :data-tier="row.cells[col].tier">
                    {{ row.cells[col].text }}
                  </span>
                  <template v-else>{{ row.cells[col].text }}</template>
                </template>
                <template v-else>—</template>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>
  </section>
</template>
