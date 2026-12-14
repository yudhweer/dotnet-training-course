// Reads the text a SQL run gives back (see backend/Running/SqlOutput.cs) and splits it into
// blocks the page can draw: result tables, messages, row counts, errors and (in examples
// with several query windows) step headings.
//
//   ProductId  Name      Price        ← a header line, then a line of dashes, starts a table;
//   ---------  --------  ------         the dashes show where each column starts
//   1          Notebook  60.00
//
//   (1 row affected)                   ← a row count
//   Msg 547, Level 16, State 0, Line 3 ← an error: this line and the next one
//   The INSERT statement conflicted ...

const DASHES = /^-+(?: {2}-+)*$/
const STEP = /^-- Step (\d+) \(Window (\d+)\)( finished waiting)? --$/
const ERROR = /^(?:Msg \d+, Level \d+, State \d+(?:, Procedure .+)?, Line \d+|Stopped)$/
const COUNT = /^\(\d+ rows? affected\)$/
const NUMBER = /^-?\d+(?:\.\d+)?$/

export function parseSqlOutput(lines = []) {
  const blocks = []
  for (let i = 0; i < lines.length; i++) {
    const line = lines[i]
    if (line === '') continue

    const step = STEP.exec(line)
    if (step) {
      blocks.push({ type: 'step', number: +step[1], window: +step[2], finished: !!step[3] })
      continue
    }

    if (i + 1 < lines.length && DASHES.test(lines[i + 1])) {
      const dashes = lines[i + 1]
      const cols = [...dashes.matchAll(/-+/g)].map((m) => ({ start: m.index, width: m[0].length }))
      const cell = (text, c) => text.slice(c.start, c.start + c.width).trimEnd()
      const columns = cols.map((c) => cell(line, c))
      const rows = []
      let note = null
      let j = i + 2
      for (; j < lines.length && lines[j] !== ''; j++) {
        if (/^\(and \d+ more rows?, not shown\)$/.test(lines[j])) note = lines[j]
        else rows.push(cols.map((c) => cell(lines[j], c)))
      }
      const numeric = cols.map((_, k) => rows.length > 0 && rows.every((r) => r[k] === 'NULL' || NUMBER.test(r[k])))
      blocks.push({ type: 'table', columns, rows, numeric, note })
      i = j
      continue
    }

    if (ERROR.test(line)) {
      blocks.push({ type: 'error', header: line, message: lines[i + 1] ?? '' })
      i++
      continue
    }
    if (COUNT.test(line)) blocks.push({ type: 'count', text: line })
    else if (line === 'Commands completed successfully.') blocks.push({ type: 'ok', text: line })
    else if (line.startsWith('Still running:') || / was still waiting at the end/.test(line)) blocks.push({ type: 'waiting', text: line })
    else blocks.push({ type: 'message', text: line })
  }
  return blocks
}

/** The values in a result, one line per row with cells joined by ", " (used by quiz answers). */
// Row counts ("(2 rows affected)") and "Commands completed successfully." are left out: a quiz answer is about the data.
export function sqlValues(lines = []) {
  return parseSqlOutput(lines)
    .flatMap((b) => (b.type === 'table' ? b.rows.map((r) => r.join(', ')) : b.type === 'error' ? [b.message] : b.text && !isCountOrDone(b.text) ? [b.text] : []))
    .join('\n')
}

const isCountOrDone = (text) => /^\(\d+ rows? affected\)$/.test(text) || text === 'Commands completed successfully.'
