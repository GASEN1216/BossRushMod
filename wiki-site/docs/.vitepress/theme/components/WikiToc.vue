<script setup lang="ts">
/**
 * WikiToc — 目录。
 *
 * 宽屏上它是右侧栏的一部分：站在速查框下面，往下读时贴住顶栏跟着走，读到哪一节
 * 哪一行就亮着。1000px 以下没有侧栏，收成一条「目录 ▾」，点了才展开——
 * 手机上摊开的目录能占掉大半屏，读者得先滑过它才看得到第一句正文。
 *
 * 展开还是收起分三态：读者没点过时听 CSS 的（宽屏展开、窄屏收起），点过之后听读者的。
 * 首帧不读 localStorage 也不量视口：服务端不知道这两样，猜错了 hydration 会整块重画。
 *
 * 插在哪由 config.mts 的 tocSlotPlugin 决定；出不出由 useToc.ts 的 hasToc 决定，
 * Layout 用同一条判断来留右侧栏的位置。
 */
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { useData } from 'vitepress'
import { useUiText } from '../composables/useUiText'
import { flattenHeaders, hasToc, type TocHeader } from '../composables/useToc'

const ui = useUiText()
const { page } = useData()

const headers = computed<TocHeader[]>(() => (page.value.headers ?? []) as TocHeader[])
/** 标题自己带着「1. 」的，目录里已经有编号，不写两遍 */
const label = (h: TocHeader) => h.title.replace(/^\d+[.、．)）]\s+/, '')
const enough = computed(() => hasToc(headers.value))

// ── 折叠 ────────────────────────────────────────────────
/** 与 responsive.css 里收起侧栏的那一档是同一个数 */
const WIDE = '(min-width: 1000px)'
const STORE = 'brs-toc-collapsed'
const wide = ref(true)
const manual = ref<boolean | null>(null)
const expanded = computed(() => manual.value ?? wide.value)

function toggle() {
  manual.value = !expanded.value
  if (!wide.value) return // 窄屏每页都从收起开始，不记
  try {
    localStorage.setItem(STORE, manual.value ? '0' : '1')
  } catch {
    // 隐私模式：记不住不影响这一次
  }
}

// ── 读到哪一节 ──────────────────────────────────────────
const root = ref<HTMLElement | null>(null)
const active = ref('')
let targets: { link: string; el: HTMLElement }[] = []
let queued = false

function locate() {
  queued = false
  // 顶栏 35px，再往下让一行：标题刚滑到顶栏底下就算进入这一节
  const line = 35 + 40
  let current = ''
  for (const t of targets) {
    if (t.el.getBoundingClientRect().top > line) break
    current = t.link
  }
  if (current === active.value) return
  active.value = current
  nextTick(keepInView)
}

/** 目录比屏幕高时它自己会滚，亮着的那行要跟着露出来。只动目录自己的滚动条，不动页面。 */
function keepInView() {
  const box = root.value
  const row = box?.querySelector<HTMLElement>('[aria-current]')
  if (!box || !row || box.scrollHeight <= box.clientHeight) return
  const b = box.getBoundingClientRect()
  const r = row.getBoundingClientRect()
  if (r.top < b.top + 40) box.scrollTop -= b.top + 40 - r.top
  else if (r.bottom > b.bottom - 12) box.scrollTop += r.bottom - b.bottom + 12
}

function onScroll() {
  if (queued) return
  queued = true
  requestAnimationFrame(locate)
}

let media: MediaQueryList | null = null
const onMedia = () => {
  wide.value = media?.matches ?? true
  manual.value = null
}

onMounted(() => {
  media = window.matchMedia(WIDE)
  wide.value = media.matches
  media.addEventListener('change', onMedia)
  try {
    if (wide.value && localStorage.getItem(STORE) === '1') manual.value = false
  } catch {
    // 同上
  }
  targets = flattenHeaders(headers.value)
    .map((h) => ({ link: h.link, el: document.getElementById(h.link.slice(1)) }))
    .filter((t): t is { link: string; el: HTMLElement } => t.el !== null)
  window.addEventListener('scroll', onScroll, { passive: true })
  locate()
})

onBeforeUnmount(() => {
  window.removeEventListener('scroll', onScroll)
  media?.removeEventListener('change', onMedia)
})
</script>

<template>
  <div
    v-if="enough"
    id="toc"
    ref="root"
    class="toc"
    :class="{ 'is-open': manual === true, 'is-collapsed': manual === false }"
    role="navigation"
    :aria-label="ui.contents"
  >
    <button
      class="toctitle"
      type="button"
      :title="ui.toggleContents"
      :aria-expanded="expanded"
      aria-controls="toc-list"
      @click="toggle"
    >
      <span class="toctitle__label">{{ ui.contents }}</span>
      <span class="toctitle__arrow" aria-hidden="true" />
    </button>
    <ul id="toc-list">
      <li
        v-for="(h1, i) in headers"
        :key="h1.link"
        class="toclevel-1"
        :class="'tocsection-' + (i + 1)"
      >
        <a :href="h1.link" :aria-current="active === h1.link ? 'location' : undefined">
          <span class="tocnumber">{{ i + 1 }}</span>
          <span class="toctext">{{ label(h1) }}</span>
        </a>
        <ul v-if="h1.children && h1.children.length">
          <li v-for="(h2, j) in h1.children" :key="h2.link" class="toclevel-2">
            <a :href="h2.link" :aria-current="active === h2.link ? 'location' : undefined">
              <span class="tocnumber">{{ i + 1 }}.{{ j + 1 }}</span>
              <span class="toctext">{{ label(h2) }}</span>
            </a>
          </li>
        </ul>
      </li>
    </ul>
  </div>
</template>
