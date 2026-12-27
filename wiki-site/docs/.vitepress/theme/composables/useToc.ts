/**
 * useToc.ts — 目录够不够长、标题怎么摊平。
 *
 * config.mts 在构建期按 TOC_MIN 决定给不给这一页开右栏，WikiToc 在页面上按同一条标准
 * 决定画不画：各写一遍迟早会出现「目录没出来，右边却空着一条」。
 * 本文件被 config.mts（Node 侧）引用，别在这里 import vue 或 .css。
 */
export interface TocHeader {
  level: number
  title: string
  link: string
  children?: TocHeader[]
}

/** 四个及以上标题才出目录。三条以内的目录帮不上忙，只会把正文往下挤。 */
export const TOC_MIN = 4

export function flattenHeaders(list: TocHeader[]): TocHeader[] {
  return list.flatMap((h) => [h, ...flattenHeaders(h.children ?? [])])
}

export function hasToc(headers: unknown): boolean {
  return flattenHeaders((headers ?? []) as TocHeader[]).length >= TOC_MIN
}
