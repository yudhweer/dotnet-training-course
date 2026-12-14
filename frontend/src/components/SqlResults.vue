<script setup>
// What a SQL query gave back, drawn like the Results and Messages tabs of SQL Server Management Studio:
// each result is a grid (with row numbers), and messages, row counts and errors are listed in order.
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import { parseSqlOutput } from '@/lib/sqlResults'

const props = defineProps({
  lines: { type: Array, required: true },
  note: { type: String, default: '' }, // shown in the bar, e.g. "SQL Server · 120 ms"
})
defineEmits(['close'])

const blocks = computed(() => parseSqlOutput(props.lines))
const rowWord = (n) => (n === 1 ? '1 row' : `${n} rows`)
</script>

<template>
  <div class="results" role="region" aria-label="Query results">
    <div class="bar">
      <span class="tab">RESULTS</span>
      <span class="note">{{ note }}</span>
      <button class="close" aria-label="Close results" @click="$emit('close')"><AppIcon name="x" :size="14" /></button>
    </div>
    <div class="body">
      <template v-for="(b, i) in blocks" :key="i">
        <div v-if="b.type === 'step'" class="step" :class="`w${b.window}`">
          <span class="win">Window {{ b.window }}</span>
          <span>Step {{ b.number }}<template v-if="b.finished"> finished waiting</template></span>
        </div>
        <div v-else-if="b.type === 'table'" class="grid-wrap">
          <table class="grid">
            <thead>
              <tr><th class="rn" /><th v-for="(c, k) in b.columns" :key="k" :class="{ num: b.numeric[k] }">{{ c }}</th></tr>
            </thead>
            <tbody>
              <tr v-for="(r, n) in b.rows" :key="n">
                <td class="rn">{{ n + 1 }}</td>
                <td v-for="(v, k) in r" :key="k" :class="{ num: b.numeric[k], null: v === 'NULL' }">{{ v }}</td>
              </tr>
              <tr v-if="!b.rows.length"><td class="rn" /><td :colspan="b.columns.length" class="empty">No rows</td></tr>
            </tbody>
          </table>
          <div class="grid-foot">{{ rowWord(b.rows.length) }}<template v-if="b.note"> · {{ b.note.slice(1, -1) }}</template></div>
        </div>
        <div v-else-if="b.type === 'error'" class="msg error">
          <AppIcon name="x-circle" :size="15" />
          <div><strong>{{ b.header }}</strong><span>{{ b.message }}</span></div>
        </div>
        <div v-else-if="b.type === 'count'" class="msg count">{{ b.text }}</div>
        <div v-else-if="b.type === 'ok'" class="msg ok"><AppIcon name="check" :size="14" /> {{ b.text }}</div>
        <div v-else-if="b.type === 'waiting'" class="msg waiting"><AppIcon name="clock" :size="14" /> {{ b.text }}</div>
        <div v-else class="msg">{{ b.text }}</div>
      </template>
    </div>
  </div>
</template>

<style scoped>
.results { background: var(--terminal-bg); border-top: 1px solid #2b2b2b; }
.bar { display: flex; align-items: center; gap: 12px; padding: 0 8px 0 16px; height: 34px; border-bottom: 1px solid #2b2b2b; }
.tab { font-size: 11px; font-weight: 600; letter-spacing: 0.06em; color: #e7e7e7; border-bottom: 1px solid #e7e7e7; padding: 8px 0 7px; }
.note { flex: 1; font-size: 12px; color: #8b8b8b; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.close { display: grid; place-items: center; width: 26px; height: 26px; border: 0; border-radius: 5px; background: transparent; color: #a0a0a0; cursor: pointer; }
.close:hover { background: #2d2d2d; color: #fff; }

.body { padding: 12px 16px 16px; display: grid; gap: 8px; font-family: var(--mono); font-size: 13.5px; color: #cccccc; }
.grid-wrap { overflow-x: auto; }
.grid { border-collapse: collapse; min-width: 100%; width: max-content; background: #1e1e1e; }
.grid th, .grid td { border: 1px solid #3a3a3a; padding: 4px 12px; text-align: left; white-space: pre; }
.grid th { background: #2a2d2e; color: #e7e7e7; font-weight: 600; position: sticky; top: 0; }
.grid td.num, .grid th.num { text-align: right; }
.grid .rn { width: 1%; color: #6e7681; text-align: right; background: #252526; padding: 4px 8px; }
.grid td.null { color: #b5a35a; font-style: italic; }
.grid tbody tr:hover td { background: #2a2d2e; }
.grid td.empty { color: #8b8b8b; font-style: italic; }
.grid-foot { margin-top: 4px; font-size: 12px; color: #8b8b8b; font-family: var(--font); }

.msg { white-space: pre-wrap; line-height: 1.55; }
.msg.count { color: #9cdcfe; }
.msg.ok { color: #89d185; display: flex; align-items: center; gap: 6px; }
.msg.waiting { color: #ffd866; display: flex; align-items: center; gap: 6px; }
.msg.error { display: flex; gap: 8px; color: #f48771; }
.msg.error > div { display: grid; gap: 2px; }
.msg.error strong { font-weight: 600; }
.msg.error span { color: #f0a9a0; }

.step { display: flex; align-items: center; gap: 10px; margin-top: 6px; padding-top: 10px; border-top: 1px dashed #3a3a3a; font-family: var(--font); font-size: 12.5px; color: #a0a0a0; }
.step:first-child { margin-top: 0; padding-top: 0; border-top: 0; }
.win { padding: 2px 8px; border-radius: 999px; font-weight: 700; font-size: 11.5px; letter-spacing: 0.02em; }
.w1 .win { background: #0e3a5c; color: #8ccfff; }
.w2 .win { background: #5c3a0e; color: #ffcf8c; }
.w3 .win { background: #1f4d2b; color: #9fe0ae; }
</style>
