<script setup>
// A code block that looks like a VS Code editor tab:
//  • VS Code "Dark+" colours and line numbers
//  • Copy button (paste straight into Program.cs)
//  • Run button: with the course server running (cd backend; dotnet run), really builds and runs
//    the code in a live terminal you can type into. Without it, it plays the recorded output; code the
//    learner changed runs for real in this browser (lib/browserRunner.js), if it needs no NuGet libraries.
//  • Edit button (editable): opens the code in a real editor right here
//  • Download button (downloadable): the code as a ready-to-run project zip
//  • kit: a course's shared files (like Shop.cs) get their own read-only tabs; Run and Download include them
import { ref, computed, watch, nextTick, onBeforeUnmount, defineAsyncComponent } from 'vue'
import AppIcon from './AppIcon.vue'
import { isTerminalLang } from '@/lib/languages'
import SharedFileView from './SharedFileView.vue'
import { highlight } from '@/lib/highlight'
import { kitPackages, loadKitFiles, loadSharedFile, webTabs } from '@/lib/courseKit'
import { codeText, splitTyped } from '@/lib/format'
import { downloadProject } from '@/lib/project'
import { copyText } from '@/lib/clipboard'
import { backend } from '@/services/api'
import { canRunInBrowser } from '@/lib/browserRunner'

// The editor (Monaco) is big, so it only loads when someone clicks Edit.
const CodeEditor = defineAsyncComponent(() => import('./CodeEditor.vue'))
// The live terminal (xterm.js) also loads only when someone runs code for real.
const LiveTerminal = defineAsyncComponent(() => import('./LiveTerminal.vue'))

const props = defineProps({
  code: { type: [String, Array], required: true },
  lang: { type: String, default: 'csharp' },
  filename: { type: String, default: 'Program.cs' },
  output: { type: Array, default: null }, // lines the program prints; {{text}} = what the user types
  args: { type: Array, default: null }, // command line arguments: dotnet run -- <args>
  anyOrder: { type: Boolean, default: false }, // output lines can come in a different order each run
  lineNumbers: { type: Boolean, default: true },
  editable: { type: Boolean, default: false }, // show an Edit button (C# only)
  downloadable: { type: Boolean, default: false }, // show a Download project button (whole C# programs only)
  projectName: { type: String, default: 'Practice' }, // folder and .csproj name in the zip
  packages: { type: Array, default: null }, // NuGet packages the code needs, like ["AutoMapper@17.0.0"]
  runnable: { type: Boolean, default: false }, // a whole program: can run for real even without recorded output
  fragment: { type: Boolean, default: false },
  runCommand: { type: String, default: null }, // what a recorded fragment ran instead, like "dotnet test" // part of a program: never built, but its recorded output can be replayed
  kit: { type: Object, default: null }, // the course's libraries and shared files (see lib/courseKit.js)
})

// The open tab: null = this example's own file, or the name of a shared file like "Shop.cs",
// or (web course) of the example's requests.http or appsettings.json.
const tab = ref(null)
const sharedTabs = computed(() => (isCsharp.value ? (props.kit?.files ?? []) : []))
const fileTabs = computed(() => (isCsharp.value ? webTabs(props.kit) : []))
const fileTab = computed(() => fileTabs.value.find((f) => f.name === tab.value) ?? null)

// The command shown in the terminal, e.g. dotnet run -- Asha 3, or a recorded fragment's
// own command, like node app.js. A terminal example shows none: its code is the commands,
// and its output is what they printed.
const command = computed(() => {
  if (props.lang === 'shellscript' || props.lang === 'powershell') return null
  if (props.runCommand) return props.runCommand
  if (props.lang !== 'csharp') return null
  if (!props.args?.length) return 'dotnet run'
  return 'dotnet run -- ' + props.args.map((a) => (/\s/.test(a) ? `"${a}"` : a)).join(' ')
})

// Each output line split into printed text and typed text.
const lines = computed(() => props.output?.map(splitTyped) ?? [])
const hasTyped = computed(() => lines.value.some((segs) => segs.some((s) => s.typed)))

const original = computed(() => codeText(props.code))

// ── Edit ──
const editing = ref(false)
const draft = ref(null) // the learner's version, once they start editing
const edited = computed(() => draft.value !== null && draft.value !== original.value)
const text = computed(() => draft.value ?? original.value) // what Copy and Download use

function toggleEdit() {
  tab.value = null
  if (!editing.value) draft.value ??= original.value
  else if (!edited.value) draft.value = null
  editing.value = !editing.value
  if (!live.value) closeConsole()
}
const resetDraft = () => (draft.value = original.value)
watch(original, () => ((draft.value = null), (editing.value = false), (tab.value = null))) // a different lesson's code

const html = ref('')
const copied = ref(false)

watch(
  [text, () => props.lang],
  async ([code, lang]) => {
    try {
      html.value = await highlight(code, lang)
    } catch {
      html.value = '' // falls back to plain text below
    }
  },
  { immediate: true },
)

async function copy() {
  await copyText(fileTab.value ? fileTab.value.text : tab.value ? await loadSharedFile(props.kit.course, tab.value) : text.value)
  copied.value = true
  setTimeout(() => (copied.value = false), 1600)
}

// ── Run (output preview) ──
const runState = ref('idle') // idle | building | running | done
const shownLines = ref(0) // complete lines on screen
const typing = ref(null) // { index, chars } while the "user" is typing on a line
let timers = []
const clearTimers = () => (timers.forEach(clearTimeout), (timers = []))
const at = (ms, fn) => timers.push(setTimeout(fn, ms))

// ── Run for real: on the course server when it's running, or else in this browser ──
const live = computed(() => backend.canRun && isCsharp.value && !props.fragment && (props.output !== null || props.runnable))
// In this browser: the learner's own version (the recorded output only fits the original), or a program with no recording.
const browserLive = computed(
  () =>
    !backend.canRun &&
    isCsharp.value &&
    !props.fragment &&
    (props.output !== null || props.runnable) &&
    canRunInBrowser({ packages: props.packages, kit: props.kit }),
)
const runsLive = computed(() => live.value || (browserLive.value && (edited.value || !props.output)))
const liveOpen = ref(false)
const runKey = ref(0)
const editor = ref(null)
const markers = ref([])

function run() {
  if (runsLive.value) {
    runState.value = 'idle'
    if (liveOpen.value) runKey.value++ // already open: run again
    else liveOpen.value = true // opening it starts the run
    return
  }
  liveOpen.value = false
  preview()
}

function goTo(p) {
  // A problem in a shared file (like Shop.cs) can't be fixed here: show that file.
  if (p.file && p.file !== 'Program.cs' && sharedTabs.value.includes(p.file)) return (tab.value = p.file)
  if (!editing.value) toggleEdit()
  nextTick(() => setTimeout(() => editor.value?.goTo(p.line, p.column), 50))
}

function preview() {
  clearTimers()
  shownLines.value = 0
  typing.value = null
  // The preview can only replay the output of the original code.
  if (edited.value) return (runState.value = 'edited')
  runState.value = 'building'
  let t = 650
  at(t, () => (runState.value = 'running'))
  lines.value.forEach((segs, i) => {
    const typed = segs.find((s) => s.typed)
    if (typed) {
      // Show the question, pause, then type the answer one letter at a time.
      t += 250
      at(t, () => (typing.value = { index: i, chars: 0 }))
      t += 450
      for (let k = 1; k <= typed.text.length; k++) {
        t += 90
        at(t, () => (typing.value = { index: i, chars: k }))
      }
      t += 350
      at(t, () => ((typing.value = null), (shownLines.value = i + 1)))
    } else {
      t += 110
      at(t, () => (shownLines.value = i + 1))
    }
  })
  at(t + 110, () => (runState.value = 'done'))
}

function closeConsole() {
  clearTimers()
  typing.value = null
  runState.value = 'idle'
}

onBeforeUnmount(clearTimers)

const isCsharp = computed(() => props.lang === 'csharp')
const lineCount = computed(() => original.value.split('\n').length)

async function download() {
  downloadProject({
    name: props.projectName,
    code: text.value,
    packages: kitPackages(props.kit, props.packages),
    files: await loadKitFiles(isCsharp.value ? props.kit : null),
    web: isCsharp.value && props.kit?.web ? { requests: props.kit.requests, appsettings: props.kit.appsettings, selfHosted: props.kit.selfHosted } : null,
  })
}
</script>

<template>
  <div class="code-wrap">
    <div class="editor">
      <div class="tabbar">
        <div class="tabs">
          <component :is="sharedTabs.length || fileTabs.length ? 'button' : 'div'" class="tab" :class="{ active: !tab }" @click="tab = null">
            <span v-if="isCsharp" class="file-icon cs">C#</span>
            <AppIcon v-else :name="isTerminalLang(lang) ? 'terminal' : 'code'" :size="14" class="file-icon" />
            {{ filename }}
            <span v-if="edited" class="modified" title="You changed this code" />
          </component>
          <button
            v-for="f in sharedTabs"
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
            :title="f.name === 'requests.http' ? 'The requests that Run sends to this app' : 'This app\'s settings'"
            @click="tab = f.name"
          >
            <span class="file-icon" :class="f.lang">{{ f.lang === 'http' ? 'HTTP' : '{ }' }}</span>{{ f.name }}<AppIcon name="lock" :size="12" class="lock" />
          </button>
        </div>
        <div class="tools">
          <button v-if="edited" class="tool warn" title="Go back to the original code" @click="resetDraft">
            <AppIcon name="undo" :size="14" /><span class="label">Reset</span>
          </button>
          <button class="tool" :class="{ ok: copied }" :title="copied ? 'Copied' : 'Copy the code'" @click="copy">
            <AppIcon :name="copied ? 'check' : 'copy'" :size="14" />
            <span class="label">{{ copied ? 'Copied!' : 'Copy' }}</span>
          </button>
          <button v-if="editable && isCsharp" class="tool" :class="{ on: editing }" :title="editing ? 'Stop editing' : 'Change this code and try things out'" @click="toggleEdit">
            <AppIcon :name="editing ? 'check' : 'pencil'" :size="14" />
            <span class="label">{{ editing ? 'Done' : 'Edit' }}</span>
          </button>
          <button v-if="downloadable && isCsharp" class="tool" title="Download as a project you can run with dotnet run" @click="download">
            <AppIcon name="download" :size="14" /><span class="label">Download</span>
          </button>
          <button v-if="output || live || browserLive" class="tool run" :disabled="runState === 'building' || runState === 'running'" :title="runsLive ? 'Build and run it (Ctrl+Enter in the editor)' : 'Show what it prints'" @click="run">
            <AppIcon :name="runState === 'done' ? 'refresh' : 'play'" :size="13" />
            <span class="label">{{ runState === 'done' ? 'Run again' : 'Run' }}</span>
          </button>
        </div>
      </div>
      <SharedFileView v-if="fileTab" :name="fileTab.name" :text="fileTab.text" :lang="fileTab.lang" />
      <SharedFileView v-else-if="tab" :course="kit.course" :name="tab" />
      <CodeEditor
        v-else-if="editing"
        ref="editor"
        v-model="draft"
        :markers="markers"
        @run="run"
        :min-lines="Math.min(lineCount, 8)"
        :max-lines="Math.max(lineCount + 6, 16)"
        :autofocus="true"
        :aria-label="`Edit ${filename}`"
      />
      <div v-else class="code" :class="{ numbered: lineNumbers }">
        <div v-if="html" v-html="html" />
        <pre v-else class="shiki plain"><code>{{ text }}</code></pre>
      </div>
    </div>

    <LiveTerminal
      v-if="liveOpen"
      :run-key="runKey"
      :code="text"
      :args="args"
      :packages="packages"
      :course="kit?.course ?? null"
      :shared="kit?.shared ?? null"
      :requests="kit?.requests ?? null"
      :appsettings="kit?.appsettings ?? null"
      :in-browser="!live"
      @messages="markers = $event.filter((m) => (m.file ?? 'Program.cs') === 'Program.cs')"
      @goto="goTo"
      @close="(liveOpen = false), (markers = [])"
    />

    <Transition name="slide">
      <div v-if="output && runState !== 'idle'" class="terminal" role="region" aria-label="Program output">
        <div class="term-bar">
          <span class="term-tab">TERMINAL</span>
          <span class="term-note">
            Output preview<template v-if="runState === 'edited'"> · your edited code</template><template v-if="hasTyped && runState !== 'edited'"> · <span class="typed">yellow</span> = what the user types</template><template v-if="anyOrder"> · the line order can change each run</template><template v-if="isCsharp"> · run it in VS Code to see it for real</template><template v-else> · recorded on a real computer; yours will differ in places like times and ids</template>
          </span>
          <button class="term-close" aria-label="Close output" @click="closeConsole"><AppIcon name="x" :size="14" /></button>
        </div>
        <pre class="term-body"><template v-if="command"><span class="prompt">PS C:\Practice&gt;</span> <span class="cmd">{{ command }}</span>
</template><template v-if="runState === 'edited'"><span class="dim">You changed the code, so this preview can't show what your version prints.
</span><template v-if="downloadable">Click <span class="cmd">Download</span>, unzip it, open the folder in VS Code and type <span class="cmd">dotnet run</span>.</template><template v-else>Copy it into Program.cs in VS Code and type <span class="cmd">dotnet run</span>.</template>
<span class="prompt">PS C:\Practice&gt; </span><span class="cursor" /></template><template v-else-if="runState === 'building'"><span class="dim">Building...</span><span class="cursor" /></template><template v-else><template v-for="(segs, i) in lines.slice(0, shownLines)" :key="i"><template v-for="(s, j) in segs" :key="j"><span v-if="s.typed" class="typed">{{ s.text }}</span><template v-else>{{ s.text }}</template></template>
</template><template v-if="typing"><template v-for="(s, j) in lines[typing.index]" :key="'t' + j"><span v-if="s.typed" class="typed">{{ s.text.slice(0, typing.chars) }}</span><template v-else>{{ s.text }}</template></template></template><span v-if="runState === 'done'" class="prompt">PS C:\Practice&gt; </span><span class="cursor" /></template></pre>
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

.terminal { background: var(--terminal-bg); border-top: 1px solid #2b2b2b; }
.term-bar { display: flex; align-items: center; gap: 12px; padding: 0 8px 0 16px; height: 34px; border-bottom: 1px solid #2b2b2b; }
.term-tab { font-size: 11px; font-weight: 600; letter-spacing: 0.06em; color: #e7e7e7; border-bottom: 1px solid #e7e7e7; padding: 8px 0 7px; }
.term-note { flex: 1; font-size: 12px; color: #8b8b8b; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.term-close { display: grid; place-items: center; width: 26px; height: 26px; border: 0; border-radius: 5px; background: transparent; color: #a0a0a0; cursor: pointer; }
.term-close:hover { background: #2d2d2d; color: #fff; }
.term-body { margin: 0; padding: 12px 16px 16px; font-family: var(--mono); font-size: 14px; line-height: 1.6; color: #cccccc; white-space: pre-wrap; min-height: 74px; }
.prompt { color: #4fc1ff; }
.cmd { color: #dcdcaa; }
.typed { color: #ffd866; font-weight: 600; }
.dim { color: #8b8b8b; }
.cursor { display: inline-block; width: 8px; height: 1.05em; vertical-align: text-bottom; background: #cccccc; animation: blink 1.1s steps(1) infinite; }
@keyframes blink { 50% { opacity: 0; } }

.slide-enter-active, .slide-leave-active { transition: opacity 0.2s, transform 0.2s; }
.slide-enter-from, .slide-leave-to { opacity: 0; transform: translateY(-6px); }
</style>
