<script setup lang="ts">
/**
 * WikiContentSub — 标题底下的位置提示：首页 › 类目；版本日志再加一个发布日期。
 *
 * 由 config.mts 的 contentSubSlotPlugin 在渲染期插到第一个 h1 之后，所以生成的 .md
 * 一个字节不变。#siteSub（来自 异象 Wiki）只在打印出来的纸上出现，屏幕上 Logo 就在头顶。
 */
import { computed } from 'vue'
import { useWiki } from '../composables/useWiki'
import { useUiText } from '../composables/useUiText'

const props = defineProps<{ path?: string; date?: string }>()
const ui = useUiText()
const { located, href, categoryLabel, canonical } = useWiki()

/** 注入时写死的 path 优先；没有就退回当前路由（手工写进 markdown 时仍可用）。 */
const here = computed(() => props.path || canonical.value)
const category = computed(() => located.value?.category ?? null)
const isHub = computed(
  () => category.value != null && category.value.path.replace(/\/$/, '') === here.value.replace(/\/$/, '')
)
</script>

<template>
  <div class="wiki-contentsub">
    <div id="siteSub">{{ ui.fromWiki }}</div>
    <div id="contentSub">
      <a :href="href('/')">{{ ui.mainPage }}</a>
      <template v-if="category && !isHub">
        <span class="subpages__sep" aria-hidden="true">›</span>
        <a :href="href(category.path)">{{ categoryLabel(category) }}</a>
      </template>
      <span v-if="date" class="released">
        {{ ui.released }} <time :datetime="date">{{ date }}</time>
      </span>
    </div>
  </div>
</template>
