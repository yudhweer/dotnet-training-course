<script setup>
// A SQL example, in the same VS Code-style frame as the C# code blocks:
//  • Copy (paste it into SSMS or VS Code)
//  • Edit: change the query right here (F5 or Ctrl+Enter runs it)
//  • Run: with the course server running, really runs it on a fresh copy of the practice database
//    and draws the results as grids. Without it, shows the recorded result of the original query.
// Examples that show two people working at once have "steps": each step runs in its own query
// window (Window 1, Window 2), one after another, so you can watch them block each other.
import { ref, computed, watch, nextTick, defineAsyncComponent } from 'vue'
import AppIcon from './AppIcon.vue'
import SqlResults from './SqlResults.vue'
import { highlight } from '@/lib/highlight'
import { codeText } from '@/lib/format'
import { copyText } from '@/lib/clipboard'
import { api, backend } from '@/services/api'
import { courseState } from '@/stores/course'

const CodeEditor = defineAsyncComponent(() => import('./CodeEditor.vue'))

const props = defineProps({
  code: { type: [String, Array], default: null },
  steps: { type: Array, default: null }, // [{ window: 1, code: [...] }, ...]
  output: { type: Array, default: null }, // the recorded result lines
  setup: { type: Array, default: null }, // SQL run first, silently (e.g. the earlier steps of a project)
  filename: { type: String, default: 'query.sql' },
  runnable: { type: Boolean, default: true }, // false for a piece of SQL that isn't meant to run on its own (a syntax outline)
  editable: { type: Boolean, default: true },
  course: { type: String, default: null }, // which course's practice database (default: the current course)
  lineNumbers: { type: Boolean, default: true },
})
const emit = defineEmits(['ran'])

const isSteps = computed(() => (props.steps?.length ?? 0) > 0)
const original = computed(() => (isSteps.value ? props.steps.map((s) => codeText(s.code)).join('\n\n') : codeText(props.code)))

// ── Edit ──
const editing = ref(false)
const draft = ref(null)
const edited = computed(() => draft.value !== null && draft.value !== original.value)
const text = computed(() => draft.value ?? original.value)
const canEdit = computed(() => props.editable && !isSteps.value)
const editor = ref(null)
const markers = ref([])

function toggleEdit() {
  if (!editing.value) draft.value ??= original.value
  else if (!edited.value) draft.value = null
  editing.value = !editing.value
}
const resetDraft = () => ((draft.value = original.value), (markers.value = []))
watch(original, () => ((draft.value = null), (editing.value = false), close()))

// ── Highlighting (each step separately) ──
const html = ref([])
watch(
  [text, () => props.steps],
  async () => {
    const parts = isSteps.value ? props.steps.map((s) => codeText(s.code)) : [text.value]
    try {
      html.value = await Promise.all(parts.map((p) => highlight(p, 'sql')))
    } catch {
      html.value = []
    }
  },
  { immediate: true },
)

const copied = ref(false)
async function copy() {
  await copyText(text.value)
  copied.value = true
  setTimeout(() => (copied.value = false), 1600)
}

// ── Run ──
const state = ref('idle') // idle | running | done
const result = ref(null) // { lines, note } | { message }
const live = computed(() => backend.canRunSql)

async function run() {
  if (state.value === 'running') return
  state.value = 'running'
  markers.value = []
  if (live.value) {
    try {
      const body = {
        course: props.course ?? courseState.course?.slug,
        code: isSteps.value ? null : text.value.split('\n'),
        steps: isSteps.value ? props.steps : null,
        setup: props.setup,
      }
      const r = await api('/api/run/sql', { method: 'POST', body })
      result.value = { lines: r.lines, note: `Ran on SQL Server · a fresh copy of the practice database · ${seconds(r.ms)}` }
      markers.value = r.markers.map((m) => ({ severity: 'error', id: 'SQL', message: m.message, line: m.line, column: 1, endLine: m.line, endColumn: 1000 }))
      emit('ran', r.lines)
    } catch (err) {
      result.value = { message: err.message }
    }
    state.value = 'done'
    return
  }
  // No course server: show the recorded result (it only fits the original query).
  await new Promise((r) => setTimeout(r, 300))
  result.value =
    props.output && !edited.value
      ? { lines: props.output, note: backend.staticSite ? 'Recorded result · copy the query into SSMS to run it yourself' : 'Recorded result · start the course server to run queries for real' }
      : {
          message: backend.staticSite
            ? 'This site shows recorded results only. To run your own SQL, copy the query into SSMS and press F5 on your ShopDB.'
            : 'To run your own SQL here, start the course server (cd backend, then dotnet run). Or copy the query into SSMS and press F5.',
        }
  state.value = 'done'
}

function close() {
  state.value = 'idle'
  result.value = null
}

const seconds = (ms) => (ms < 1000 ? `${ms} ms` : `${(ms / 1000).toFixed(1)} s`)
const canRun = computed(() => props.runnable && (live.value || props.output !== null))
const lineCount = computed(() => original.value.split('\n').length)

function goTo(line) {
  if (!editing.value) toggleEdit()
  nextTick(() => setTimeout(() => editor.value?.goTo(line, 1), 50))
}
</script>

<template>
  <div class="code-wrap sql">
    <div class="editor">
      <div class="tabbar">
        <div class="tab">
          <AppIcon name="database" :size="14" class="file-icon" />
          {{ isSteps ? 'Two query windows' : filename }}
          <span v-if="edited" class="modified" title="You changed this query" />
        </div>
        <div class="tools">
          <button v-if="edited" class="tool warn" title="Go back to the original query" @click="resetDraft">
            <AppIcon name="undo" :size="14" /><span class="label">Reset</span>
          </button>
          <button class="tool" :class="{ ok: copied }" :title="copied ? 'Copied' : 'Copy the SQL'" @click="copy">
            <AppIcon :name="copied ? 'check' : 'copy'" :size="14" />
            <span class="label">{{ copied ? 'Copied!' : 'Copy' }}</span>
          </button>
          <button v-if="canEdit" class="tool" :class="{ on: editing }" :title="editing ? 'Stop editing' : 'Change this query and try things out'" @click="toggleEdit">
            <AppIcon :name="editing ? 'check' : 'pencil'" :size="14" />
            <span class="label">{{ editing ? 'Done' : 'Edit' }}</span>
          </button>
          <button v-if="canRun" class="tool run" :disabled="state === 'running'" :title="live ? 'Run it on the practice database (F5 in the editor)' : 'Show the result'" @click="run">
            <AppIcon :name="state === 'done' ? 'refresh' : 'play'" :size="13" />
            <span class="label">{{ state === 'running' ? 'Running…' : state === 'done' ? 'Run again' : 'Run' }}</span>
          </button>
        </div>
      </div>

      <template v-if="isSteps">
        <div v-for="(s, i) in steps" :key="i" class="step" :class="`w${s.window}`">
          <div class="step-head"><span class="win">Window {{ s.window }}</span> Step {{ i + 1 }}</div>
          <div class="code" :class="{ numbered: lineNumbers }">
            <div v-if="html[i]" v-html="html[i]" />
            <pre v-else class="shiki plain"><code>{{ s.code.join('\n') }}</code></pre>
          </div>
        </div>
      </template>
      <CodeEditor
        v-else-if="editing"
        ref="editor"
        v-model="draft"
        language="sql"
        :markers="markers"
        @run="run"
        :min-lines="Math.min(lineCount, 6)"
        :max-lines="Math.max(lineCount + 6, 14)"
        :autofocus="true"
        :aria-label="`Edit ${filename}`"
      />
      <div v-else class="code" :class="{ numbered: lineNumbers }">
        <div v-if="html[0]" v-html="html[0]" />
        <pre v-else class="shiki plain"><code>{{ text }}</code></pre>
      </div>
    </div>

    <Transition name="slide">
      <div v-if="state !== 'idle'">
        <div v-if="state === 'running'" class="running"><span class="spinner" /> Running the query…</div>
        <SqlResults v-else-if="result?.lines" :lines="result.lines" :note="result.note" @close="close" />
        <div v-else class="running notice">
          {{ result?.message }}
          <button class="close-note" aria-label="Close" @click="close"><AppIcon name="x" :size="14" /></button>
        </div>
        <div v-if="markers.length && !editing" class="jump">
          <button v-for="m in markers" :key="m.line" class="tool" @click="goTo(m.line)">Show line {{ m.line }} in the editor</button>
        </div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
/* The frame, tab and tool buttons are shared: see styles/code-chrome.css. */
.code { overflow-x: auto; }
.code :deep(pre) {
  margin: 0;
  padding: 16px 20px 18px 0;
  font-family: var(--mono);
  font-size: 14.5px;
  line-height: 1.7;
  background: var(--code-bg) !important;
  tab-size: 4;
  min-width: max-content;
}
.code :deep(pre.plain) { color: #d4d4d4; padding-left: 20px; }
.code :deep(code) { counter-reset: line; display: block; }
.code :deep(.line) { display: inline-block; min-width: 100%; padding-left: 20px; }
.code.numbered :deep(.line) { padding-left: 0; }
.code.numbered :deep(.line)::before {
  counter-increment: line;
  content: counter(line);
  display: inline-block;
  width: 3.2em;
  padding-right: 1.4em;
  text-align: right;
  color: #6e7681;
  user-select: none;
}
.code :deep(.line:hover) { background: rgba(255, 255, 255, 0.04); }

.step + .step { border-top: 1px solid #2b2b2b; }
.step-head { display: flex; align-items: center; gap: 10px; padding: 10px 16px 0; font-size: 12.5px; color: #a0a0a0; }
.step .code :deep(pre) { padding-top: 8px; padding-bottom: 12px; }
.win { padding: 2px 8px; border-radius: 999px; font-weight: 700; font-size: 11.5px; }
.w1 .win { background: #0e3a5c; color: #8ccfff; }
.w2 .win { background: #5c3a0e; color: #ffcf8c; }
.w3 .win { background: #1f4d2b; color: #9fe0ae; }
.w1 { box-shadow: inset 3px 0 0 #3b8ed8; }
.w2 { box-shadow: inset 3px 0 0 #d8913b; }
.w3 { box-shadow: inset 3px 0 0 #4caf6a; }

.running { display: flex; align-items: center; gap: 10px; padding: 14px 16px; background: var(--terminal-bg); border-top: 1px solid #2b2b2b; color: #cccccc; font-size: 13.5px; }
.notice { justify-content: space-between; line-height: 1.5; }
.close-note { display: grid; place-items: center; width: 26px; height: 26px; border: 0; border-radius: 5px; background: transparent; color: #a0a0a0; cursor: pointer; flex: none; }
.spinner { width: 14px; height: 14px; border-radius: 50%; border: 2px solid #555; border-top-color: #4fc1ff; animation: spin 0.8s linear infinite; }
@keyframes spin { to { transform: rotate(360deg); } }
.jump { display: flex; flex-wrap: wrap; gap: 6px; padding: 0 16px 12px; background: var(--terminal-bg); }

.slide-enter-active, .slide-leave-active { transition: opacity 0.2s, transform 0.2s; }
.slide-enter-from, .slide-leave-to { opacity: 0; transform: translateY(-6px); }
</style>
