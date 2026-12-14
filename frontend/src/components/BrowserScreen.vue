<script setup>
// What a web page showed in the browser when the example really ran: a small browser
// window with the address and the page's text. Front-end examples use it instead of a
// terminal. A line starting with "▸ " is something the learner does, like
// "▸ Click Book on room 102"; the lines after it are what the page shows next.
// Markers in a line: "# " a heading, [[Book]] a button ([[Book|disabled]] greyed out,
// [[Rooms|link]] a link), [(3)] a box with what is typed in it, or a drop-down.
import { computed } from 'vue'

const props = defineProps({
  screen: { type: Object, required: true }, // { url: 'http://localhost:5173', lines: [...] }
})

const MARK = /\[\[(.*?)(?:\|(disabled|link))?\]\]|\[\((.*?)\)\]/g
const NBSP = ' '

// "Room 102 [[Book]]" → [{ text: 'Room 102 ' }, { button: 'Book' }]
function parts(text) {
  const out = []
  let last = 0
  for (const m of text.matchAll(MARK)) {
    if (m.index > last) out.push({ text: text.slice(last, m.index) })
    if (m[3] !== undefined) out.push({ box: m[3] || NBSP })
    else if (m[2] === 'link') out.push({ link: m[1] })
    else out.push({ button: m[1], disabled: m[2] === 'disabled' })
    last = m.index + m[0].length
  }
  if (last < text.length) out.push({ text: text.slice(last) })
  if (!out.length) out.push({ text: NBSP })
  return out
}

const lines = computed(() =>
  props.screen.lines.map((text) => {
    if (text.startsWith('▸ ')) return { action: true, text: text.slice(2) }
    if (text.startsWith('# ')) return { heading: true, parts: parts(text.slice(2)) }
    return { parts: parts(text) }
  }),
)
</script>

<template>
  <figure class="browser" aria-label="What the page shows in the browser">
    <div class="bar">
      <span class="dots" aria-hidden="true"><i /><i /><i /></span>
      <span class="address" title="The page's address">{{ screen.url }}</span>
    </div>
    <div class="page">
      <template v-for="(line, i) in lines" :key="i">
        <p v-if="line.action" class="action"><span class="arrow" aria-hidden="true">▸</span> {{ line.text }}</p>
        <p v-else class="line" :class="{ heading: line.heading }">
          <template v-for="(p, j) in line.parts" :key="j">
            <span v-if="p.button !== undefined" class="ui button" :class="{ disabled: p.disabled }">{{ p.button }}</span>
            <span v-else-if="p.link !== undefined" class="ui link">{{ p.link }}</span>
            <span v-else-if="p.box !== undefined" class="ui box">{{ p.box }}</span>
            <template v-else>{{ p.text }}</template>
          </template>
        </p>
      </template>
    </div>
    <figcaption class="caption">In the browser: what the page showed when this really ran.</figcaption>
  </figure>
</template>

<style scoped>
.browser {
  margin: 12px 0 0;
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-sm);
  background: var(--surface);
  overflow: hidden;
  box-shadow: var(--shadow-sm);
}
.bar {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 8px 12px;
  background: var(--bg);
  border-bottom: 1px solid var(--border);
}
.dots { display: inline-flex; gap: 6px; }
.dots i { width: 10px; height: 10px; border-radius: 50%; background: var(--border-strong); }
.address {
  flex: 1;
  min-width: 0;
  padding: 3px 12px;
  border-radius: 999px;
  background: var(--surface);
  border: 1px solid var(--border);
  font-size: 13px;
  color: var(--text);
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}
.page { padding: 14px 18px; font-size: 15px; line-height: 1.55; }
.line { margin: 0; white-space: pre-wrap; color: var(--text); }
.line + .line { margin-top: 2px; }
.heading { font-weight: 700; font-size: 17px; margin: 6px 0 2px; }
.ui {
  display: inline-block;
  margin: 1px 2px;
  padding: 0 9px;
  border-radius: 6px;
  font-size: 14px;
  line-height: 24px;
  vertical-align: baseline;
}
.button { background: var(--brand); color: #fff; font-weight: 600; }
.button.disabled { background: var(--border); color: var(--text); opacity: 0.65; }
.link { padding: 0 2px; color: var(--brand-text); text-decoration: underline; }
.box {
  min-width: 52px;
  border: 1px solid var(--border-strong);
  background: var(--surface);
  color: var(--text);
  font-family: var(--mono);
  font-size: 13.5px;
}
.action {
  margin: 10px -18px;
  padding: 6px 18px;
  background: var(--brand-soft);
  color: var(--brand-text);
  font-size: 14px;
  font-weight: 600;
}
.action:first-child { margin-top: -14px; }
.action:last-child { margin-bottom: -14px; }
.arrow { margin-right: 4px; }
.caption {
  padding: 6px 12px;
  border-top: 1px solid var(--border);
  background: var(--bg);
  font-size: 12.5px;
  color: var(--text);
  opacity: 0.75;
}
</style>
