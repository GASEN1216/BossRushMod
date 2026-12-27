/**
 * tableColumns.ts — 表格的列按内容长短分三种，正文表格（figures.mts）和对比表（WikiCompare）共用。
 *
 * 中文哪里都能折行，浏览器排表时会把整句话的列压到三四个字一行，去迁就别的列。
 * 所以数字和短词的列标 is-short（不折行），其余按最长的那格标 is-medium / is-wordy
 * （留够宽，最多折两三行），放不下就整张表在框里横着滚。样式在 theme/css/content.css「表格」。
 *
 * config.mts 也引用这个文件，不要在这里引 .vue 或 .css。
 */

/** 文字大约占几个汉字宽 */
export function textWidth(text: string): number {
  let width = 0
  for (const ch of text) width += ch.charCodeAt(0) > 0xff ? 1 : 0.55
  return width
}

export function columnKind(texts: string[]): 'is-short' | 'is-medium' | 'is-wordy' {
  const widest = Math.max(0, ...texts.map(textWidth))
  if (widest <= 8) return 'is-short'
  return widest <= 14 ? 'is-medium' : 'is-wordy'
}
