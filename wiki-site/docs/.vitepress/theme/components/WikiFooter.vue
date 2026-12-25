<script setup lang="ts">
/**
 * WikiFooter — 页脚（MediaWiki 的 #footer）。
 *
 * 三段：
 *   #footer-info   最后编辑时间 + 版权。首页由各处数据拼成，它自己的 index.md 很少改，
 *                  写出来只会像很久没更新，所以首页不写时间
 *   #footer-places 一排普通链接
 *   #footer-icons  右浮的 88×31 徽标（这里是自制的文字徽标，不用别家的图）
 *
 * 「最后编辑于」的日期在 onMounted 之后才格式化。page.lastUpdated 是个时间戳，
 * 服务端与浏览器所在时区不一定相同，直接在 SSR 里格式化会与 hydration 后的结果
 * 对不上，Vue 会整块重画并在控制台报 mismatch。
 */
import { computed, onMounted, ref, watch } from 'vue'
import { useData } from 'vitepress'
import { useUiText } from '../composables/useUiText'
import { usePageLinks } from '../composables/usePageLinks'
import { useWiki } from '../composables/useWiki'
import { CHANGELOG_CATEGORY } from '../../data/structure.mts'

const ui = useUiText()
const { page, theme, lang } = useData()
const { repo, editPage, issues } = usePageLinks()
const { href, canonical } = useWiki()

const formatted = ref('')
const mounted = ref(false)
onMounted(() => { mounted.value = true })
watch([mounted, () => page.value.lastUpdated, lang, canonical], () => {
  formatted.value = ''
  if (!mounted.value) return
  const stamp = page.value.lastUpdated
  if (!stamp || canonical.value === '/') return
  formatted.value = new Intl.DateTimeFormat(lang.value.startsWith('en') ? 'en-US' : 'zh-CN', {
    dateStyle: 'long',
    timeStyle: 'short',
  }).format(new Date(stamp))
}, { immediate: true })

const feedHref = computed<string | null>(() => theme.value.feedUrl ?? null)
const footerText = computed(() => theme.value.footer ?? {})
</script>

<template>
  <div id="footer" class="mw-footer" role="contentinfo">
    <ul id="footer-icons" class="noprint">
      <li>
        <a href="https://vitepress.dev" target="_blank" rel="noopener">Powered by VitePress</a>
      </li>
      <li>
        <a :href="repo" target="_blank" rel="noopener">{{ ui.modName }}</a>
      </li>
      <li>
        <a href="https://store.steampowered.com/app/3167020/" target="_blank" rel="noopener">
          Escape from Duckov
        </a>
      </li>
    </ul>

    <ul id="footer-info">
      <li v-if="formatted" id="footer-info-lastmod">{{ ui.lastEdited(formatted) }}</li>
      <li id="footer-info-copyright">
        {{ footerText.message }} · {{ footerText.copyright }}
      </li>
    </ul>

    <ul id="footer-places">
      <li><a :href="href('/getting-started/overview')">{{ ui.about }}</a></li>
      <li><a :href="href(CHANGELOG_CATEGORY.path)">{{ ui.changelog }}</a></li>
      <li v-if="feedHref"><a :href="feedHref">{{ ui.feed }}</a></li>
      <li v-if="editPage">
        <a :href="editPage" target="_blank" rel="noopener">{{ ui.edit }}</a>
      </li>
      <li><a :href="issues" target="_blank" rel="noopener">{{ ui.talk }}</a></li>
      <li><a :href="repo" target="_blank" rel="noopener">{{ ui.sourceRepo }}</a></li>
    </ul>
  </div>
</template>
