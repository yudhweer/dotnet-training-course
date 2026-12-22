<script setup>
// A SQL editor for practice and the playground: Monaco (the editor inside VS Code) with SQL colours.
// The query is saved in this browser as you type (localStorage), so it's still there tomorrow.
// Run (or F5, or Ctrl+Enter) runs it on a fresh copy of the practice database when the course
// server is running, and shows the results as grids. Full screen fills the browser window with the editor.
import { ref, computed, watch, nextTick } from 'vue'
import AppIcon from './AppIcon.vue'
import CodeEditor from './CodeEditor.vue'
import SqlResults from './SqlResults.vue'
import { api, backend } from '@/services/api'
import { courseState } from '@/stores/course'
import { copyText } from '@/lib/clipboard'
import { useFullScreen } from '@/lib/fullScreen'

const props = defineProps({
  storageKey: { type: String, required: true }, // where this query is saved, e.g. "sql-joins/practice"
  initial: { type: String, required: true }, // the starter query
  filename: { type: String, default: 'query.sql' },
  minLines: { type: Number, default: 10 },
})

const key = computed(() => `course:code:${props.storageKey}`)
const code = ref(localStorage.getItem(key.value) ?? props.initial)
const modified = computed(() => code.value !== props.initial)
let saveTimer = null
watch(code, () => {
  clearTimeout(saveTimer)
  saveTimer = setTimeout(() => {
    if (modified.value) localStorage.setItem(key.value, code.value)
    else localStorage.removeItem(key.value) // back to the start: nothing to keep
  }, 300)
})

const editor = ref(null)
const markers = ref([])
const state = ref('idle') // idle | running | done
const result = ref(null)

async function run() {
  if (state.value === 'running') return
  if (!backend.canRunSql) {
    state.value = 'done'
    result.value = {
      message: backend.staticSite
        ? "This site can't run SQL. Click Copy and run it in SSMS on your ShopDB with F5."
        : 'To run SQL here, start the course server (cd backend, then dotnet run). Or click Copy and run it in SSMS on your ShopDB with F5.',
    }
    return
  }
  state.value = 'running'
  markers.value = []
  try {
    const r = await api('/api/run/sql', { method: 'POST', body: { course: courseState.course?.slug, code: code.value.split('\n') } })
    result.value = { lines: r.lines, note: `Ran on a fresh copy of the practice database · ${r.ms < 1000 ? r.ms + ' ms' : (r.ms / 1000).toFixed(1) + ' s'}` }
    markers.value = r.markers.map((m) => ({ severity: 'error', id: 'SQL', message: m.message, line: m.line, column: 1, endLine: m.line, endColumn: 1000 }))
  } catch (err) {
    result.value = { message: err.message }
  }
  state.value = 'done'
}

function reset() {
  code.value = props.initial
  markers.value = []
}

const copied = ref(false)
async function copy() {
  await copyText(code.value)
  copied.value = true
  setTimeout(() => (copied.value = false), 1600)
}

const { full, toggle: toggleFull } = useFullScreen()
watch(full, () => nextTick(() => editor.value?.focus()))

function goTo(line) {
  nextTick(() => editor.value?.goTo(line, 1))
}
</script>

<template>
  <div class="code-wrap" :class="{ full }">
    <div class="tabbar">
      <div class="tab">
        <AppIcon name="database" :size="14" class="file-icon" />
        {{ filename }}
        <span v-if="modified" class="modified" title="Changed from the start" />
      </div>
      <div class="tools">
        <button v-if="modified" class="tool warn" title="Go back to the starting query (Ctrl+Z undoes this)" @click="reset">
          <AppIcon name="undo" :size="14" /><span class="label">Reset</span>
        </button>
        <button class="tool" :class="{ ok: copied }" title="Copy the SQL" @click="copy">
          <AppIcon :name="copied ? 'check' : 'copy'" :size="14" /><span class="label">{{ copied ? 'Copied!' : 'Copy' }}</span>
        </button>
        <button class="tool run" :disabled="state === 'running'" title="Run it on the practice database (F5)" @click="run">
          <AppIcon :name="state === 'done' ? 'refresh' : 'play'" :size="13" />
          <span class="label">{{ state === 'running' ? 'Running…' : state === 'done' ? 'Run again' : 'Run' }}</span>
        </button>
        <button class="tool" :title="full ? 'Back to the page (Esc)' : 'Fill the window with the editor, for more room to type'" @click="toggleFull">
          <AppIcon :name="full ? 'minimize' : 'maximize'" :size="14" /><span class="label">{{ full ? 'Exit full screen' : 'Full screen' }}</span>
        </button>
      </div>
    </div>
    <CodeEditor
      ref="editor"
      v-model="code"
      language="sql"
      :markers="markers"
      :min-lines="minLines"
      :max-lines="30"
      :fill="full"
      aria-label="SQL editor"
      @run="run"
    />
    <div v-if="state === 'running'" class="running"><span class="spinner" /> Running the query…</div>
    <SqlResults v-else-if="state === 'done' && result?.lines" :lines="result.lines" :note="result.note" @close="state = 'idle'" />
    <div v-else-if="state === 'done'" class="running notice">
      {{ result?.message }}
      <button class="close-note" aria-label="Close" @click="state = 'idle'"><AppIcon name="x" :size="14" /></button>
    </div>
    <div v-if="markers.length && state === 'done'" class="jump">
      <button v-for="m in markers" :key="m.line" class="tool" @click="goTo(m.line)">Go to line {{ m.line }}</button>
    </div>
  </div>
</template>

<style scoped>
.running { display: flex; align-items: center; gap: 10px; padding: 14px 16px; background: var(--terminal-bg); border-top: 1px solid #2b2b2b; color: #cccccc; font-size: 13.5px; }
.notice { justify-content: space-between; line-height: 1.5; }
.close-note { display: grid; place-items: center; width: 26px; height: 26px; border: 0; border-radius: 5px; background: transparent; color: #a0a0a0; cursor: pointer; flex: none; }
.spinner { width: 14px; height: 14px; border-radius: 50%; border: 2px solid #555; border-top-color: #4fc1ff; animation: spin 0.8s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
/* Full screen: long results scroll, so the editor keeps its room. */
.code-wrap.full :deep(.results) { max-height: 45vh; overflow: auto; }
.jump { display: flex; flex-wrap: wrap; gap: 6px; padding: 0 16px 12px; background: var(--terminal-bg); }
</style>
