<script setup>
// A full "Program.cs" editor for practice pages and the playground.
// The code is saved in this browser as you type (localStorage), so it's still
// there after a refresh. Download turns it into a project you can run with dotnet run.
// Run (or Ctrl+Enter) builds and runs it in a live terminal: on the course server when it's running,
// otherwise in this browser (lib/browserRunner.js), if the program needs no NuGet libraries or shared files.
// kit: a course's shared files (like Shop.cs) get read-only tabs, and Run and Download include them.
// Full screen fills the browser window with the editor, for more room to type.
import { LANG_NAMES } from '@/lib/languages'
import { ref, computed, watch, nextTick, onBeforeUnmount, defineAsyncComponent } from 'vue'
import AppIcon from './AppIcon.vue'
import CodeEditor from './CodeEditor.vue'
import SharedFileView from './SharedFileView.vue'
import { downloadProject } from '@/lib/project'
import { kitPackages, loadKitFiles, webTabs } from '@/lib/courseKit'
import { copyText } from '@/lib/clipboard'
import { backend } from '@/services/api'
import { canRunInBrowser } from '@/lib/browserRunner'
import { useFullScreen } from '@/lib/fullScreen'

const LiveTerminal = defineAsyncComponent(() => import('./LiveTerminal.vue'))

const props = defineProps({
  storageKey: { type: String, required: true }, // where this code is saved, e.g. "getting-started/practice"
  initial: { type: String, required: true }, // the starting code, and what Reset goes back to
  projectName: { type: String, default: 'Practice' },
  packages: { type: Array, default: null },
  kit: { type: Object, default: null }, // the course's libraries and shared files (see lib/courseKit.js)
  minLines: { type: Number, default: 14 },
  maxLines: { type: Number, default: 34 },
  fileName: { type: String, default: 'Program.cs' }, // the file the learner writes, like "PriceTests.cs"
  runnable: { type: Boolean, default: true }, // false: code that can't run here (like a test class): no Run or Download
  lang: { type: String, default: 'csharp' }, // the file's language, like "dockerfile" or "yaml" for a practice that isn't C#
})
const isCsharp = computed(() => props.lang === 'csharp')
// Names in the status bar, like VS Code's.

const key = computed(() => `course:code:${props.storageKey}`)
const read = () => localStorage.getItem(key.value)
const code = ref(read() ?? props.initial)
const modified = computed(() => code.value !== props.initial)

// ── Saving ──
const status = ref(read() === null ? 'new' : 'saved') // new | saving | saved | full
let saveTimer = null
function saveNow() {
  clearTimeout(saveTimer)
  try {
    if (modified.value) localStorage.setItem(key.value, code.value)
    else localStorage.removeItem(key.value) // back to the start: nothing to keep
    status.value = 'saved'
  } catch {
    status.value = 'full' // the browser's storage is full or turned off
  }
}
watch(code, () => {
  status.value = 'saving'
  clearTimeout(saveTimer)
  saveTimer = setTimeout(saveNow, 400)
})
onBeforeUnmount(saveNow)

// Ctrl+S in the editor: save straight away and flash the status.
const flash = ref(false)
function onSave() {
  saveNow()
  flash.value = true
  setTimeout(() => (flash.value = false), 1200)
}

// ── Reset: click twice, so a single slip can't wipe your work (Ctrl+Z still undoes it) ──
const confirming = ref(false)
let confirmTimer = null
function reset() {
  if (!confirming.value) {
    confirming.value = true
    confirmTimer = setTimeout(() => (confirming.value = false), 3000)
    return
  }
  clearTimeout(confirmTimer)
  confirming.value = false
  code.value = props.initial
}

// ── Copy and Download ──
const copied = ref(false)
async function copy() {
  await copyText(code.value)
  copied.value = true
  setTimeout(() => (copied.value = false), 1600)
}
async function download() {
  downloadProject({
    name: props.projectName,
    code: code.value,
    packages: kitPackages(props.kit, props.packages),
    files: await loadKitFiles(props.kit),
    web: props.kit?.web ? { requests: props.kit.requests, appsettings: props.kit.appsettings, selfHosted: props.kit.selfHosted } : null,
  })
}

// The open tab: null = Program.cs, or a shared file's name like "Shop.cs",
// or (web course) the practice's requests.http or appsettings.json.
const tab = ref(null)
const fileTabs = computed(() => (props.runnable ? webTabs(props.kit) : []))
const fileTab = computed(() => fileTabs.value.find((f) => f.name === tab.value) ?? null)

// ── Run for real: on the course server, or else in this browser ──
const inBrowser = computed(() => !backend.canRun)
const canRun = computed(
  () => props.runnable && (backend.canRun || (isCsharp.value && canRunInBrowser({ packages: props.packages, kit: props.kit }))),
)
const editor = ref(null)
const terminalOpen = ref(false)
const runKey = ref(0)
const markers = ref([])
function run() {
  if (!canRun.value) return
  saveNow()
  if (terminalOpen.value) runKey.value++ // already open: run again
  else terminalOpen.value = true // opening it starts the run
}
function goTo(p) {
  if (p.file && p.file !== 'Program.cs' && props.kit?.files.includes(p.file)) return (tab.value = p.file) // a shared file: show it
  tab.value = null
  editor.value?.goTo(p.line, p.column)
}

// ── Full screen ──
const { full, toggle: toggleFull } = useFullScreen()
watch(full, () => nextTick(() => !tab.value && editor.value?.focus()))

// ── Status bar ──
const cursor = ref({ line: 1, column: 1 })
const statusText = computed(
  () =>
    ({
      new: 'Saved in this browser as you type',
      saving: 'Saving…',
      saved: 'Saved in this browser',
      full: "Can't save: the browser's storage is full or turned off",
    })[status.value],
)
</script>

<template>
  <div class="code-wrap panel" :class="{ full }">
    <div class="tabbar">
      <div class="tabs">
        <component :is="kit?.files.length || fileTabs.length ? 'button' : 'div'" class="tab" :class="{ active: !tab }" @click="tab = null">
          <span v-if="isCsharp" class="file-icon cs">C#</span>
          <AppIcon v-else :name="lang === 'shellscript' || lang === 'powershell' ? 'terminal' : 'code'" :size="14" class="file-icon" />
          {{ fileName }}
          <span v-if="modified" class="modified" title="Changed from the starting code" />
        </component>
        <button
          v-for="f in kit?.files ?? []"
          :key="f"
          class="tab"
          :class="{ active: tab === f }"
          :title="`${f} is shared by every example in this course`"
          @click="tab = f"
        >
          <span class="file-icon cs">C#</span>{{ f }}<AppIcon name="lock" :size="12" class="lock" />
        </button>
        <button
          v-for="f in fileTabs"
          :key="f.name"
          class="tab"
          :class="{ active: tab === f.name }"
          :title="f.name === 'requests.http' ? 'The requests that Run sends to your app' : 'Your app\'s settings'"
          @click="tab = f.name"
        >
          <span class="file-icon" :class="f.lang">{{ f.lang === 'http' ? 'HTTP' : '{ }' }}</span>{{ f.name }}<AppIcon name="lock" :size="12" class="lock" />
        </button>
      </div>
      <div class="tools">
        <button v-if="modified" class="tool" :class="{ warn: confirming }" title="Go back to the starting code" @click="reset">
          <AppIcon name="undo" :size="14" /><span class="label">{{ confirming ? 'Sure? Click again' : 'Reset' }}</span>
        </button>
        <button class="tool" :class="{ ok: copied }" title="Copy the code" @click="copy">
          <AppIcon :name="copied ? 'check' : 'copy'" :size="14" />
          <span class="label">{{ copied ? 'Copied!' : 'Copy' }}</span>
        </button>
        <button v-if="runnable" class="tool" :class="{ run: !canRun }" title="Download as a project you can run with dotnet run" @click="download">
          <AppIcon name="download" :size="14" /><span class="label">Download project</span>
        </button>
        <button v-if="canRun" class="tool run" title="Build and run your code (Ctrl+Enter)" @click="run">
          <AppIcon name="play" :size="13" /><span class="label">Run</span>
        </button>
        <button class="tool" :title="full ? 'Back to the page (Esc)' : 'Fill the window with the editor, for more room to type'" @click="toggleFull">
          <AppIcon :name="full ? 'minimize' : 'maximize'" :size="14" /><span class="label">{{ full ? 'Exit full screen' : 'Full screen' }}</span>
        </button>
      </div>
    </div>

    <SharedFileView v-if="fileTab" class="fill-room" :name="fileTab.name" :text="fileTab.text" :lang="fileTab.lang" />
    <SharedFileView v-else-if="tab" class="fill-room" :course="kit.course" :name="tab" />
    <CodeEditor
      v-show="!tab"
      ref="editor"
      v-model="code"
      :markers="markers"
      @run="run"
      :min-lines="minLines"
      :max-lines="maxLines"
      :fill="full"
      :aria-label="`Your ${fileName}`"
      :language="lang"
      @save="onSave"
      @cursor="cursor = $event"
    />

    <LiveTerminal
      v-if="terminalOpen"
      :run-key="runKey"
      :code="code"
      :packages="packages"
      :course="kit?.course ?? null"
      :shared="kit?.shared ?? null"
      :requests="kit?.requests ?? null"
      :appsettings="kit?.appsettings ?? null"
      :in-browser="inBrowser"
      :rows="14"
      @messages="markers = $event.filter((m) => (m.file ?? 'Program.cs') === 'Program.cs')"
      @goto="goTo"
      @close="(terminalOpen = false), (markers = [])"
    />

    <div class="statusbar" :class="{ flash, problem: status === 'full' }">
      <span><AppIcon :name="status === 'full' ? 'info' : 'check'" :size="12" :stroke-width="2.5" /> {{ statusText }}</span>
      <span class="right">Ln {{ cursor.line }}, Col {{ cursor.column }}<span class="sep">Spaces: {{ lang === 'yaml' || lang === 'vue' ? 2 : 4 }}</span><span class="sep">{{ LANG_NAMES[lang] ?? lang }}</span></span>
    </div>
  </div>
</template>

<style scoped>
.statusbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  height: 26px;
  padding: 0 12px;
  background: #181818;
  border-top: 1px solid #2b2b2b;
  color: #9d9d9d;
  font-size: 12px;
  transition: background 0.3s, color 0.3s;
}
.statusbar > span { display: inline-flex; align-items: center; gap: 6px; white-space: nowrap; overflow: hidden; }
.statusbar.flash { background: #2b7a4b; color: #fff; }
.statusbar.problem { color: #ffd866; }
.right .sep { margin-left: 14px; }
@media (max-width: 720px) { .right .sep { display: none; } }
</style>
