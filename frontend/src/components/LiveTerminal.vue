<script setup>
// A real terminal (xterm.js, the same one VS Code uses) connected to a running program: on the
// course server, or (inBrowser) in this browser when there is no course server (lib/browserRunner.js).
// What the program prints appears here; what you type goes to the program.
// Compiler errors and warnings are listed above it, like VS Code's Problems panel.
import { ref, computed, watch, onMounted, onBeforeUnmount, nextTick } from 'vue'
import { Terminal } from '@xterm/xterm'
import { FitAddon } from '@xterm/addon-fit'
import '@xterm/xterm/css/xterm.css'
import AppIcon from './AppIcon.vue'
import { startRun, describeExit } from '@/lib/runner'
import { startBrowserRun } from '@/lib/browserRunner'

const props = defineProps({
  code: { type: String, required: true },
  args: { type: Array, default: null },
  packages: { type: Array, default: null },
  course: { type: String, default: null }, // the course's libraries and shared files (like Shop.cs) are built in too
  shared: { type: Boolean, default: null }, // false: without the shared files
  requests: { type: String, default: null }, // web course: requests.http, sent to the app once it has started
  appsettings: { type: String, default: null }, // web course: the example's own appsettings.json
  rows: { type: Number, default: 12 },
  runKey: { type: Number, default: 0 }, // a new number starts a new run (the first one starts when the terminal opens)
  inBrowser: { type: Boolean, default: false }, // run it in this browser, not on the course server
})
const emit = defineEmits(['close', 'messages', 'goto'])

const host = ref(null)
const state = ref('idle') // idle | starting | running | done
const status = ref('') // the latest status from the server
const exit = ref(null)
const problems = ref([])
const failedToBuild = ref(false)
let term = null
let fit = null
let run = null
let observer = null
let current = 0 // which start() is the latest: events from an older run are ignored

/** Makes the terminal as wide as its box. The height stays at the rows asked for. */
function fitWidth() {
  const size = fit?.proposeDimensions()
  if (size?.cols && size.cols !== term.cols) term.resize(size.cols, props.rows)
}

// The command, as you'd type it in VS Code's terminal.
const command = computed(() => {
  if (!props.args?.length) return 'dotnet run'
  return 'dotnet run -- ' + props.args.map((a) => (/\s/.test(a) ? `"${a}"` : a)).join(' ')
})

const note = computed(() => {
  if (state.value === 'done') return describeExit(exit.value)
  return (
    {
      loading: 'Loading C# into this browser (only slow the first time)…',
      libraries: 'Getting the NuGet libraries (only slow the first time)…',
      waiting: 'Waiting for a free spot on the server…',
      compiling: 'Building…',
      running: 'Running · click here and type when it asks you something',
    }[status.value] ?? 'Connecting…'
  )
})
const exitOk = computed(() => exit.value?.reason === 'finished' && exit.value.exitCode === 0)

onMounted(() => {
  const css = getComputedStyle(document.documentElement)
  term = new Terminal({
    rows: props.rows,
    fontFamily: css.getPropertyValue('--mono').trim() || 'Consolas, monospace',
    fontSize: 14,
    lineHeight: 1.25,
    cursorBlink: true,
    convertEol: false,
    scrollback: 2000,
    disableStdin: true,
    theme: {
      background: '#181818',
      foreground: '#cccccc',
      cursor: '#cccccc',
      selectionBackground: '#264f78',
      black: '#000000', red: '#cd3131', green: '#0dbc79', yellow: '#e5e510',
      blue: '#2472c8', magenta: '#bc3fbc', cyan: '#11a8cd', white: '#e5e5e5',
      brightBlack: '#666666', brightRed: '#f14c4c', brightGreen: '#23d18b', brightYellow: '#f5f543',
      brightBlue: '#3b8eea', brightMagenta: '#d670d6', brightCyan: '#29b8db', brightWhite: '#e5e5e5',
    },
  })
  fit = new FitAddon()
  term.loadAddon(fit)
  term.open(host.value)
  fitWidth()
  term.onData((keys) => state.value === 'running' && run?.input(keys))
  // Fit the terminal to its box when the page width changes (on the next frame, to avoid resize loops).
  let frame = 0
  observer = new ResizeObserver(() => {
    cancelAnimationFrame(frame)
    frame = requestAnimationFrame(() => {
      if (!host.value?.offsetWidth || !term) return
      const before = term.cols
      fitWidth()
      if (state.value === 'running' && term.cols !== before) run?.resize(term.cols, term.rows)
    })
  })
  observer.observe(host.value)
  start()
})
watch(() => props.runKey, () => start())

/** Builds and runs the code. Calling it again starts over. */
async function start() {
  const mine = ++current
  run?.stop()
  term.reset()
  problems.value = []
  failedToBuild.value = false
  exit.value = null
  status.value = ''
  state.value = 'starting'
  emit('messages', [])
  await nextTick()
  fitWidth()
  try {
    run = await (props.inBrowser ? startBrowserRun : startRun)(
      {
        code: props.code,
        args: props.args,
        packages: props.packages,
        course: props.course,
        shared: props.shared,
        requests: props.requests,
        appsettings: props.appsettings,
        columns: term.cols,
        rows: term.rows,
      },
      (e) => mine === current && onEvent(e),
    )
  } catch {
    const message = props.inBrowser ? "Couldn't start C# in this browser" : "Can't reach the course server. Is the backend running?"
    if (mine === current) onEvent({ kind: 'exit', reason: 'error', message })
  }
}

function onEvent(e) {
  if (e.kind === 'status') {
    status.value = e.status
    if (e.status === 'running') {
      state.value = 'running'
      term.options.disableStdin = false
      term.focus()
    }
  } else if (e.kind === 'compiled') {
    problems.value = e.messages
    failedToBuild.value = !e.ok
    emit('messages', e.messages)
  } else if (e.kind === 'output') {
    term.write(e.text)
  } else if (e.kind === 'exit') {
    exit.value = e
    state.value = 'done'
    term.options.disableStdin = true
    term.write('\x1b[?25l') // hide the cursor: nothing more to type
  }
}

function stop() {
  run?.stop()
}

function close() {
  run?.stop()
  emit('close')
}

onBeforeUnmount(() => {
  run?.stop()
  observer?.disconnect()
  term?.dispose()
})

defineExpose({ start })
</script>

<template>
  <div class="terminal live" role="region" aria-label="Program output">
    <div class="term-bar">
      <span class="term-tab">TERMINAL</span>
      <span class="term-cmd">{{ command }}</span>
      <span class="term-note" :class="{ ok: state === 'done' && exitOk, bad: state === 'done' && !exitOk }">
        <span v-if="state === 'starting' || state === 'running'" class="spinner" />{{ note }}
      </span>
      <button v-if="state === 'running' || state === 'starting'" class="term-btn" title="Stop the program" @click="stop">
        <AppIcon name="x" :size="13" /> Stop
      </button>
      <button v-else-if="state === 'done'" class="term-btn" title="Build and run it again" @click="start">
        <AppIcon name="refresh" :size="13" /> Run again
      </button>
      <button class="term-close" aria-label="Close the terminal" @click="close"><AppIcon name="x" :size="14" /></button>
    </div>

    <ul v-if="problems.length" class="problems" aria-label="Problems">
      <li v-for="(p, i) in problems" :key="i" :class="p.severity">
        <button class="where" :title="`Go to line ${p.line}`" @click="emit('goto', p)">
          <AppIcon :name="p.severity === 'error' ? 'x' : 'info'" :size="13" :stroke-width="2.5" />
          <template v-if="p.file && p.file !== 'Program.cs'">{{ p.file }}, </template>Ln {{ p.line }}, Col {{ p.column }}
        </button>
        <span class="id">{{ p.id }}</span>
        <span class="text">{{ p.message }}</span>
      </li>
    </ul>

    <div v-show="!failedToBuild" ref="host" class="xterm-host" @click="term?.focus()" />
  </div>
</template>

<style scoped>
.terminal { background: var(--terminal-bg); border-top: 1px solid #2b2b2b; }
.term-bar { display: flex; align-items: center; gap: 12px; padding: 0 8px 0 16px; height: 34px; border-bottom: 1px solid #2b2b2b; }
.term-tab { font-size: 11px; font-weight: 600; letter-spacing: 0.06em; color: #e7e7e7; border-bottom: 1px solid #e7e7e7; padding: 8px 0 7px; }
.term-cmd { font-family: var(--mono); font-size: 12.5px; color: #dcdcaa; white-space: nowrap; }
.term-note { flex: 1; display: inline-flex; align-items: center; gap: 8px; min-width: 0; font-size: 12px; color: #8b8b8b; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.term-note.ok { color: #23d18b; }
.term-note.bad { color: #f5a97f; }
.term-btn { display: inline-flex; align-items: center; gap: 5px; height: 24px; padding: 0 9px; border: 1px solid #3c3c3c; border-radius: 5px; background: #252526; color: #d4d4d4; font: inherit; font-size: 12px; cursor: pointer; }
.term-btn:hover { background: #2d2d2d; color: #fff; }
.term-close { display: grid; place-items: center; width: 26px; height: 26px; border: 0; border-radius: 5px; background: transparent; color: #a0a0a0; cursor: pointer; }
.term-close:hover { background: #2d2d2d; color: #fff; }
.spinner { width: 11px; height: 11px; border: 2px solid #555; border-top-color: #cccccc; border-radius: 50%; animation: spin 0.8s linear infinite; flex: none; }
@keyframes spin { to { transform: rotate(360deg); } }

.problems { list-style: none; margin: 0; padding: 6px 0; border-bottom: 1px solid #2b2b2b; max-height: 180px; overflow-y: auto; }
.problems li { display: flex; align-items: baseline; gap: 10px; padding: 3px 16px; font-size: 13px; color: #cccccc; }
.problems .where { display: inline-flex; align-items: center; gap: 5px; flex: none; border: 0; background: none; padding: 0; font: inherit; font-size: 12px; cursor: pointer; }
.problems .error .where { color: #f14c4c; }
.problems .warning .where { color: #cca700; }
.problems .where:hover { text-decoration: underline; }
.problems .id { flex: none; font-family: var(--mono); font-size: 12px; color: #8b8b8b; }
.problems .text { min-width: 0; }

.xterm-host { padding: 10px 6px 10px 16px; }
.xterm-host :deep(.xterm-viewport) { background: transparent !important; }
@media (max-width: 720px) { .term-cmd { display: none; } }
</style>
