/**
 * figures.mts — 正文配图、编号列表与中文加粗的渲染期处理（config.mts 的 markdown-it 插件用）。
 *
 * 都只改 HTML，不动 sync 生成的 .md（那份被 guard 逐字节比对）：
 *   1. imageSize   构建时读 WebP 文件头，把真实宽高写到 <img> 上。没有宽高，懒加载的图
 *                  在下载完之前只占 12px，图一到整页往下跳；
 *   2. 配图块分型  机制图要放大到能看清字，横图画廊每格要比图标宽，单张图靠右让文字绕着排
 *                  ——按图的真实比例和所在位置定，不用在 illustrations.json 里另写一个字段；
 *   3. numberedList  游戏内百科不认编号列表，源文写成「- 1. …」，网页上会圆点编号叠两层；
 *   4. tableColumns  整句的列给够宽、短的列不折行，手机上才不会压成一字一行；
 *   5. cjkEmphasis 中文没有空格，`**「朝阳」**出来` 这种写法按英文的规则算不上加粗，
 *                  页面上会露出两个星号。
 */
import { closeSync, openSync, readSync } from 'fs'
import { dirname, resolve } from 'path'
import { fileURLToPath } from 'url'
import { columnKind } from './theme/composables/tableColumns.ts'

const PUBLIC_DIR = resolve(dirname(fileURLToPath(import.meta.url)), '..', 'public')

export interface Size {
  w: number
  h: number
}
const SIZES = new Map<string, Size | null>()

/** 站内 WebP 的像素尺寸；不是 WebP、读不到或不认识的编码一律返回 null，页面照常渲染。 */
export function imageSize(src: string): Size | null {
  if (!src.startsWith('/images/') || !src.endsWith('.webp')) return null
  if (SIZES.has(src)) return SIZES.get(src)!
  const size = readWebpSize(resolve(PUBLIC_DIR, src.slice(1)))
  SIZES.set(src, size)
  return size
}

function readWebpSize(file: string): Size | null {
  const b = Buffer.alloc(30)
  try {
    const fd = openSync(file, 'r')
    try {
      if (readSync(fd, b, 0, 30, 0) < 30) return null
    } finally {
      closeSync(fd)
    }
  } catch {
    return null
  }
  if (b.toString('latin1', 0, 4) !== 'RIFF' || b.toString('latin1', 8, 12) !== 'WEBP') return null
  switch (b.toString('latin1', 12, 16)) {
    case 'VP8X':
      return { w: b.readUIntLE(24, 3) + 1, h: b.readUIntLE(27, 3) + 1 }
    case 'VP8L': {
      const bits = b.readUInt32LE(21)
      return { w: (bits & 0x3fff) + 1, h: ((bits >>> 14) & 0x3fff) + 1 }
    }
    case 'VP8 ':
      return { w: b.readUInt16LE(26) & 0x3fff, h: b.readUInt16LE(28) & 0x3fff }
    default:
      return null
  }
}

/** 机制图：图里有字，按正文宽度展示。 */
export const isDiagram = (src: string) => src.startsWith('/images/diagrams/')

export interface Figure {
  /** 块在 token 流里的起止下标（含两头的 html_block） */
  from: number
  to: number
  kind: string
  images: { src: string; alt: string }[]
}

const OPEN_RE = /^<div class="(brs-gallery|brs-figure|brs-icon)">\s*$/

/** 找出 [start, end) 里 sync 写进来的配图块。 */
export function findFigures(tokens: any[], start = 0, end = tokens.length): Figure[] {
  const out: Figure[] = []
  for (let i = start; i < end; i++) {
    const m = tokens[i].type === 'html_block' ? OPEN_RE.exec(tokens[i].content) : null
    if (!m) continue
    const images: Figure['images'] = []
    let j = i + 1
    for (; j < end; j++) {
      if (tokens[j].type === 'html_block' && tokens[j].content.trim() === '</div>') break
      for (const c of tokens[j].children ?? []) {
        if (c.type === 'image' && !c.attrGet('class')) images.push({ src: c.attrGet('src') ?? '', alt: c.content })
      }
    }
    if (j >= end) break // 没有收口就当它不是配图块，原样留着
    out.push({ from: i, to: j, kind: m[1], images })
    i = j
  }
  return out
}

/** 横图：宽高比过 1.4 的场景图、横幅、群系图。 */
function isWide(src: string): boolean {
  const s = imageSize(src)
  return s !== null && s.w / s.h > 1.4
}

/**
 * 靠右排的图：单张小图（.brs-icon）与小节里的单张场景图（.brs-figure--side）。
 * 宽屏上它们右浮（responsive.css），浮动框只能和排在它后面的文字并排，所以挪到本节标题
 * 正下方；留在原处的话，图旁边空着、文字全在上头。
 */
function sideFigures(tokens: any[]) {
  /** 已经就位的图：收尾 token → 它是不是在小节里 */
  const settled = new Map<any, boolean>()
  for (const f of findFigures(tokens)) {
    if (f.kind === 'brs-gallery' || f.images.length !== 1 || isDiagram(f.images[0].src)) continue
    let at = f.from
    let inSection = false
    for (; at > 0; at--) {
      const prev = tokens[at - 1]
      if (settled.has(prev)) {
        inSection = settled.get(prev)! // 同一节里先来的图排在前面
        break
      }
      if (prev.type === 'heading_close' && /^h[23]$/.test(prev.tag)) {
        inSection = true
        break
      }
      // 到了栏的开头还没遇到标题：这是导语里的图
      if (prev.type === 'html_block' && prev.content.includes('class="mw-main"')) break
    }
    if (f.kind === 'brs-figure') {
      if (!inSection) continue // 导语里的大图是这一页的门面，留在原处、按原来的大小
      tokens[f.from].content = '<div class="brs-figure brs-figure--side">\n'
    }
    settled.set(tokens[f.to], inSection)
    if (at === 0 || at === f.from) continue
    tokens.splice(at, 0, ...tokens.splice(f.from, f.to - f.from + 1))
  }
}

/** 图标画廊一行放几张：挑最后一行空得最少的排法，一样空就取张数多的。 */
function evenColumns(n: number): number {
  if (n <= 5) return 5
  const empty = (columns: number) => (columns - (n % columns)) % columns
  return [6, 5, 4].reduce((best, columns) => (empty(columns) < empty(best) ? columns : best))
}

/**
 * 给配图块补版式类与尺寸：机制图 brs-figure--diagram，横图画廊 brs-gallery--wide，
 * 单张图见 sideFigures。样式在 theme/css/content.css 与 responsive.css。
 * 横图画廊带 --tile（格子的宽高比，取里面最高的那张横图）：每格一样高，又不会给一排扁图
 * 留出大片空边。图标画廊带 --cols：宽屏上每行一样满。
 */
export function figureShapePlugin(md: any) {
  md.core.ruler.push('brs_figure_shape', (state: any) => {
    if (state.inlineMode) return
    sideFigures(state.tokens)
    for (const f of findFigures(state.tokens)) {
      if (!f.images.length) continue
      // 一块里放了好几张小图：按画廊排成一行，竖着叠会空出半页
      if (f.kind === 'brs-icon' && f.images.length > 1) {
        f.kind = 'brs-gallery'
      }
      const wide = f.images.filter((i) => isWide(i.src))
      let attrs = ''
      if (f.kind === 'brs-gallery') {
        if (wide.length * 2 >= f.images.length) {
          const ratios = wide.map((i) => imageSize(i.src)!).map((s) => s.w / s.h)
          attrs = `class="brs-gallery brs-gallery--wide" style="--tile: ${Math.min(...ratios).toFixed(3)}"`
        } else attrs = `class="brs-gallery" style="--cols: ${evenColumns(f.images.length)}"`
      } else if (f.images.every((i) => isDiagram(i.src))) attrs = `class="${f.kind} ${f.kind}--diagram"`
      if (attrs) state.tokens[f.from].content = `<div ${attrs}>\n`
    }
  })
}

/** 与 tokens[open] 配对的收尾 token 的下标。 */
function closingOf(tokens: any[], open: number): number {
  const type = tokens[open].type.replace(/_open$/, '_close')
  for (let i = open + 1; i < tokens.length; i++) {
    if (tokens[i].type === type && tokens[i].level === tokens[open].level) return i
  }
  return -1
}

/**
 * 「- 1. 先做这个」在 markdown 里是圆点套着编号，页面上两个记号叠在一起。
 * 一整段都这么写时，换成一份真正的编号列表。
 */
export function numberedList(md: any) {
  md.core.ruler.push('brs_numbered_list', (state: any) => {
    const tokens = state.tokens
    for (let i = 0; i < tokens.length; i++) {
      if (tokens[i].type !== 'bullet_list_open') continue
      const end = closingOf(tokens, i)
      const lists: [number, number][] = []
      let item = i + 1
      while (item < end) {
        const itemEnd = closingOf(tokens, item)
        const nested = tokens[item + 1]?.type === 'ordered_list_open' ? closingOf(tokens, item + 1) : -1
        if (itemEnd < 0 || nested !== itemEnd - 1) break
        lists.push([item + 1, nested])
        item = itemEnd + 1
      }
      if (!lists.length || item < end) continue // 有一条不是这个写法就整段不动
      const merged = [tokens[lists[0][0]]]
      for (const [from, to] of lists) merged.push(...tokens.slice(from + 1, to))
      merged.push(tokens[lists[0][1]])
      tokens.splice(i, end - i + 1, ...merged)
    }
  })
}

/** 给正文表格的每一列标上版式类，规则在 theme/composables/tableColumns.ts。 */
export function tableColumns(md: any) {
  md.core.ruler.push('brs_table_columns', (state: any) => {
    let columns: { cells: any[]; texts: string[] }[] = []
    let at = 0
    state.tokens.forEach((token: any, i: number) => {
      if (token.type === 'table_open') columns = []
      else if (token.type === 'tr_open') at = 0
      else if (token.type === 'th_open' || token.type === 'td_open') {
        const column = (columns[at++] ??= { cells: [], texts: [] })
        column.cells.push(token)
        if (token.type === 'td_open') {
          const parts = state.tokens[i + 1]?.children ?? []
          column.texts.push(parts.map((c: any) => (/^(text|code_inline)$/.test(c.type) ? c.content : '')).join(''))
        }
      } else if (token.type === 'table_close') {
        for (const { cells, texts } of columns) {
          const kind = columnKind(texts)
          for (const cell of cells) cell.attrJoin('class', kind)
        }
      }
    })
  })
}

// 中日韩文字、全角标点与全角字符
const CJK = /[\u2e80-\u9fff\uac00-\ud7af\uf900-\ufaff\ufe30-\ufe4f\uff00-\uffef]/

/**
 * 星号加粗在中文里照常生效。
 *
 * CommonMark 规定：右边挨着文字、左边挨着标点的 `**` 不能当收尾。英文里标点后面总有空格，
 * 中文没有，于是 `**20%**的` `**「朝阳」**出来` 都原样露出星号。
 * 这里把「挨着中日韩文字」当成和「挨着空格」一样，其余判定逐条照旧；下划线的规则不动。
 */
export function cjkEmphasis(md: any) {
  const { isWhiteSpace, isPunctChar, isMdAsciiPunct } = md.utils
  const proto = md.inline.State.prototype
  const original = proto.brsScanDelims ?? proto.scanDelims
  proto.brsScanDelims = original
  proto.scanDelims = function (start: number, canSplitWord: boolean) {
    const scanned = original.call(this, start, canSplitWord)
    if (this.src.charCodeAt(start) !== 0x2a /* * */) return scanned
    const end = start + scanned.length
    const prev = start > 0 ? this.src.charCodeAt(start - 1) : 0x20
    const next = end < this.posMax ? this.src.charCodeAt(end) : 0x20
    const cjk = (c: number) => CJK.test(String.fromCharCode(c))
    const punct = (c: number) => !cjk(c) && (isMdAsciiPunct(c) || isPunctChar(String.fromCharCode(c)))
    const loose = (c: number) => isWhiteSpace(c) || punct(c) || cjk(c)
    return {
      can_open: !isWhiteSpace(next) && (!punct(next) || loose(prev)),
      can_close: !isWhiteSpace(prev) && (!punct(prev) || loose(next)),
      length: scanned.length,
    }
  }
}
