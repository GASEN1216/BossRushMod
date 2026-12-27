<script setup lang="ts">
/**
 * WikiHeadSearch — 标签行右侧那个搜索框，加它底下的联想下拉。
 *
 *   联想下拉（本组件）—— 打字即出，每页只占一条，选中直接跳。
 *     名字里就有这几个字的条目排最前：读者多半要的就是那一页，而且不用等索引下载完；
 *     后面接正文命中的页，标题写页名，副标题写是哪一节。
 *   完整结果（WikiSearchBox）—— 回车没选中候选时打开，带上已输入的词；
 *                               它是 vitepress 搜索弹层的 fork，带摘录、高亮与详细视图。
 *
 * 索引走 composables/searchIndex.ts 的模块级缓存 + search.mts 里的中文二元组切词；
 * Layout 的首屏空闲预热盯的就是本组件的 #searchInput。
 *
 * 两个键盘上的坑，和 fork 里那两条同源：
 *   - 上下键要判 isComposing，否则中文输入法候选框开着时按上下会去翻搜索结果；
 *   - 回车也要判，拼音没上屏就回车不该跳页。
 */
import { computed, nextTick, onMounted, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { defineAsyncComponent } from 'vue'
import { useData, useRouter } from 'vitepress'
import WikiIcon from './WikiIcon.vue'
import { useUiText } from '../composables/useUiText'
import { useWiki } from '../composables/useWiki'
import { loadSearchIndex } from '../composables/searchIndex'
import { canonicalPath, locate } from '../../data/structure.mts'

const WikiSearchBox = defineAsyncComponent(() => import('./WikiSearchBox.vue'))

const ui = useUiText()
const router = useRouter()
const { localeIndex, theme, site } = useData()
const { categories, href, entryLabel, categoryLabel } = useWiki()

const input = shallowRef<HTMLInputElement>()
const root = shallowRef<HTMLElement>()
const query = ref('')
const open = ref(false)
const active = ref(-1)
const loading = ref(false)
const showOverlay = ref(false)
const overlayQuery = ref('')

interface Suggestion {
  /** 点了去哪（带 base，正文命中的还带小节锚点） */
  id: string
  /** 规范路径，去重用 */
  page: string
  title: string
  description: string
  icon?: string
}
const results = ref<Suggestion[]>([])

const index = shallowRef<any>(null)
let loaderPromise: Promise<void> | null = null
let indexGeneration = 0

/** 索引按需拉：读者不搜索就不该替他下载这 250 KB（预热逻辑在 Layout 里）。 */
function ensureIndex() {
  if (index.value || loaderPromise) return loaderPromise ?? Promise.resolve()
  const generation = indexGeneration
  const locale = localeIndex.value
  loading.value = true
  loaderPromise = import('@localSearchIndex')
    .then((m: any) => loadSearchIndex(locale, m.default ?? {}, theme.value))
    .then((loaded) => {
      if (generation === indexGeneration) index.value = loaded
    })
    .catch(() => {
      if (generation === indexGeneration) index.value = null
    })
    .finally(() => {
      if (generation === indexGeneration) {
        loading.value = false
        loaderPromise = null
      }
    })
  return loaderPromise
}

const MAX = 8
const norm = (path: string) => (path.length > 1 ? path.replace(/\/$/, '') : path)

/** 名字对得上的条目：全等在前，其次开头就对上的，再看名字长短。 */
function byName(q: string): Suggestion[] {
  const needle = q.toLowerCase()
  const hits: { rank: number; item: Suggestion }[] = []
  for (const category of categories) {
    for (const entry of category.entries) {
      const name = entryLabel(entry)
      const at = name.toLowerCase().indexOf(needle)
      if (at < 0) continue
      hits.push({
        rank: (name.length === q.length ? 0 : at === 0 ? 100 : 200) + name.length,
        item: {
          id: href(entry.path),
          page: norm(entry.path),
          title: name,
          description: categoryLabel(category),
          icon: entry.icon,
        },
      })
    }
  }
  return hits.sort((a, b) => a.rank - b.rank).map((hit) => hit.item)
}

/** 正文命中：标题写页名，副标题写命中的那一节。 */
function byText(q: string): Suggestion[] {
  if (!index.value) return []
  // 先 AND（二元组下约等于短语匹配），不足再用 OR 补齐——与弹层里同一套口径
  const strict = index.value.search(q, { combineWith: 'AND' })
  let hits = strict
  if (strict.length < MAX) {
    const seen = new Set(strict.map((r: any) => r.id))
    hits = strict.concat(index.value.search(q).filter((r: any) => !seen.has(r.id)))
  }
  return hits.map((hit: any): Suggestion => {
    const page = norm(canonicalPath(String(hit.id).split('#')[0].replace(/\.html$/, ''), site.value.base))
    const located = locate(page)
    const crumbs: string[] = Array.isArray(hit.titles) ? hit.titles.filter(Boolean) : []
    const title = located ? entryLabel(located.entry) : crumbs[0] || hit.title || page
    const section = hit.title && hit.title !== title ? hit.title : ''
    return {
      id: hit.id,
      page,
      title,
      description: [section, located ? categoryLabel(located.category) : ''].filter(Boolean).join(' · '),
      icon: located?.entry.icon,
    }
  })
}

function runSearch() {
  const q = query.value.trim()
  const seen = new Set<string>()
  const out: Suggestion[] = []
  for (const item of q ? [...byName(q), ...byText(q)] : []) {
    if (seen.has(item.page)) continue
    seen.add(item.page)
    out.push(item)
    if (out.length >= MAX) break
  }
  results.value = out
  active.value = -1
}

let timer: ReturnType<typeof setTimeout> | null = null
watch(localeIndex, () => {
  indexGeneration++
  index.value = null
  loaderPromise = null
  loading.value = false
  results.value = []
  active.value = -1
  if (timer) clearTimeout(timer)
  if (query.value.trim()) ensureIndex().then(runSearch)
}, { flush: 'sync' })
watch(query, () => {
  open.value = true
  if (timer) clearTimeout(timer)
  timer = setTimeout(() => {
    if (!index.value) runSearch() // 索引还没到手，名字对得上的先出来
    ensureIndex()?.then(runSearch)
  }, 120)
})

const hasPanel = computed(() => open.value && query.value.trim().length > 0)

function go(item: Suggestion) {
  open.value = false
  router.go(item.id)
}

function submit() {
  if (active.value >= 0 && results.value[active.value]) {
    go(results.value[active.value])
    return
  }
  const q = query.value.trim()
  if (!q) return
  overlayQuery.value = q
  showOverlay.value = true
  open.value = false
}

function move(delta: number, event: KeyboardEvent) {
  if (event.isComposing) return
  if (!hasPanel.value) return
  event.preventDefault()
  const total = results.value.length
  if (!total) return
  // active 是 -1..total-1：-1 表示落在末行「搜索包含…的页面」上。
  // 取模前先 +1 抬进 0..total 再减回来，少了这个 +1 就会「按下键原地不动、
  // 按上键一次跳两条」——两个方向都错，而且不报错。
  active.value = (active.value + 1 + delta + total + 1) % (total + 1) - 1
}

function onEnter(event: KeyboardEvent) {
  if (event.isComposing) return
  event.preventDefault()
  submit()
}

function onGlobalKey(event: KeyboardEvent) {
  if ((event.key === 'k' || event.key === 'K') && (event.metaKey || event.ctrlKey)) {
    event.preventDefault()
    overlayQuery.value = query.value.trim()
    showOverlay.value = true
    return
  }
  if (event.key === '/' && !isEditable(event.target)) {
    event.preventDefault()
    input.value?.focus()
  }
}

function isEditable(target: EventTarget | null) {
  const el = target as HTMLElement | null
  if (!el) return false
  const tag = el.tagName
  return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || el.isContentEditable
}

function onDocPointer(event: Event) {
  if (!root.value?.contains(event.target as Node)) open.value = false
}

onMounted(() => {
  window.addEventListener('keydown', onGlobalKey)
  document.addEventListener('pointerdown', onDocPointer)
})
onBeforeUnmount(() => {
  indexGeneration++
  window.removeEventListener('keydown', onGlobalKey)
  document.removeEventListener('pointerdown', onDocPointer)
  if (timer) clearTimeout(timer)
})

function closeOverlay() {
  showOverlay.value = false
  nextTick(() => input.value?.blur())
}
</script>

<template>
  <div ref="root" class="wiki-headsearch">
    <h3>{{ ui.search }}</h3>
    <form id="searchform" role="search" @submit.prevent="submit">
      <div id="simpleSearch">
        <input
          id="searchInput"
          ref="input"
          v-model="query"
          type="search"
          name="search"
          accesskey="f"
          autocomplete="off"
          spellcheck="false"
          :placeholder="ui.searchPlaceholder"
          :aria-label="ui.searchPlaceholder"
          @focus="ensureIndex(); open = true"
          @keydown.down="move(1, $event)"
          @keydown.up="move(-1, $event)"
          @keydown.enter="onEnter"
          @keydown.esc="open = false"
        />
        <button id="searchButton" type="submit" :title="ui.search">{{ ui.search }}</button>

        <div v-if="hasPanel" class="suggestions">
          <div v-if="results.length" class="suggestions-results">
            <a
              v-for="(item, i) in results"
              :key="item.id"
              class="suggestions-result"
              :class="{ 'is-current': i === active }"
              :href="item.id"
              @click.prevent="go(item)"
              @mouseenter="active = i"
            >
              <span class="suggestions-thumbnail">
                <WikiIcon :icon="item.icon" label="" :size="24" />
              </span>
              <span class="suggestions-text">
                <span class="suggestions-label">{{ item.title }}</span>
                <span v-if="item.description" class="suggestions-description">
                  {{ item.description }}
                </span>
              </span>
            </a>
          </div>
          <div v-else-if="loading" class="suggestions-empty">{{ ui.loadingIndex }}</div>
          <div v-else class="suggestions-empty">{{ ui.noResults }}</div>

          <a
            class="suggestions-special"
            :class="{ 'is-current': active === -1 && results.length > 0 }"
            href="#"
            @click.prevent="submit"
          >
            {{ ui.searchAll(query.trim()) }}
          </a>
        </div>
      </div>
    </form>

    <ClientOnly>
      <WikiSearchBox v-if="showOverlay" :query="overlayQuery" @close="closeOverlay" />
    </ClientOnly>
  </div>
</template>
