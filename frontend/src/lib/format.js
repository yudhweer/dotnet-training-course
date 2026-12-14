// Tiny formatter for lesson text: `code`, **bold** and *italics* only. Everything else is escaped.
const escape = (s) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;')

// *word*: a star right before and after the text, not touching letters or other stars,
// so "2 * 3" and "a*b" stay as they are.
const ITALIC = /(^|[^\w*])\*(?=\S)([^*]+?)(?<=\S)\*(?![\w*])/g

// Inline code longer than this may wrap at its spaces (a long command), so it never widens the page.
const LONG_CODE = 40

export function inline(text = '') {
  // Odd parts are `code`: shown exactly as written, without bold or italics.
  return escape(text)
    .split(/(`[^`]+`)/g)
    .map((part, i) =>
      i % 2 === 1
        ? (part.length - 2 > LONG_CODE ? `<code class="long">` : '<code>') + `${part.slice(1, -1)}</code>`
        : part.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>').replace(ITALIC, '$1<em>$2</em>'),
    )
    .join('')
}

/** Split text on blank lines into paragraphs. */
export const paragraphs = (text = '') => text.split(/\n\s*\n/).map((p) => p.trim()).filter(Boolean)

/**
 * Program output can mark what the user types with {{double braces}}:
 *   "Your name? {{Asha}}"  →  [{ text: 'Your name? ' }, { text: 'Asha', typed: true }]
 */
export function splitTyped(line = '') {
  const parts = []
  const re = /\{\{(.*?)\}\}/g
  let last = 0
  let m
  while ((m = re.exec(line))) {
    if (m.index > last) parts.push({ text: line.slice(last, m.index), typed: false })
    parts.push({ text: m[1], typed: true })
    last = re.lastIndex
  }
  if (last < line.length) parts.push({ text: line.slice(last), typed: false })
  return parts.length ? parts : [{ text: '', typed: false }]
}

/** Code can be stored as an array of lines (easy to read in JSON) or a single string. */
export const codeText = (code) => (Array.isArray(code) ? code.join('\n') : code ?? '')
