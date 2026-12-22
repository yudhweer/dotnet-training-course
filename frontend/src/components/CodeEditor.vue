<script setup>
// An editable code editor (C# or SQL): Monaco, the editor inside VS Code, with VS Code's dark theme.
// Use it with v-model. It grows with the code between minLines and maxLines, or (fill) fills its box.
// While Monaco loads (or if it can't load), the code shows as plain text.
import { ref, shallowRef, watch, nextTick, onMounted, onBeforeUnmount } from 'vue'
import { loadMonaco } from '@/lib/monaco'

// Lesson language names (as in content files) that Monaco calls something else.
const MONACO_LANGS = { shellscript: 'shell', proto: 'protobuf', vue: 'html', nginx: 'ini', text: 'plaintext', http: 'plaintext' }

const props = defineProps({
  modelValue: { type: String, required: true },
  minLines: { type: Number, default: 10 },
  maxLines: { type: Number, default: 32 },
  ariaLabel: { type: String, default: 'C# code editor' },
  language: { type: String, default: 'csharp' }, // 'csharp', 'sql', or a lesson language like 'dockerfile' (see MONACO_LANGS)
  autofocus: { type: Boolean, default: false },
  fill: { type: Boolean, default: false }, // as tall as the box it's in (a full-screen panel), not as the code
  // Compiler errors and warnings to underline, from a run: [{ severity, id, message, line, column, endLine, endColumn }]
  markers: { type: Array, default: () => [] },
})
const emit = defineEmits(['update:modelValue', 'save', 'cursor', 'run'])
let monacoApi = null

const LINE_HEIGHT = 25
const PADDING = 14
const host = ref(null)
const editor = shallowRef(null)
const failed = ref(false)
const height = ref(heightFor(props.modelValue.split('\n').length * LINE_HEIGHT))
let unmounted = false

function heightFor(contentHeight) {
  const min = props.minLines * LINE_HEIGHT + PADDING * 2
  const max = props.maxLines * LINE_HEIGHT + PADDING * 2
  return Math.min(max, Math.max(min, contentHeight + PADDING * 2))
}

onMounted(async () => {
  let monaco
  try {
    monaco = await loadMonaco()
  } catch {
    failed.value = true
    return
  }
  if (unmounted) return
  monacoApi = monaco
  const mono = getComputedStyle(document.documentElement).getPropertyValue('--mono').trim()
  const ed = monaco.editor.create(host.value, {
    value: props.modelValue,
    language: MONACO_LANGS[props.language] ?? props.language,
    theme: 'vs-dark',
    ariaLabel: props.ariaLabel,
    fontFamily: mono,
    fontSize: 14.5,
    lineHeight: LINE_HEIGHT,
    fontLigatures: false, // show exactly what learners must type (no -> or != joined)
    tabSize: 4,
    insertSpaces: true,
    padding: { top: PADDING, bottom: PADDING },
    lineNumbersMinChars: 3,
    minimap: { enabled: false },
    stickyScroll: { enabled: false },
    scrollBeyondLastLine: false,
    automaticLayout: true,
    fixedOverflowWidgets: true, // suggestion lists can spill outside the editor box
    overviewRulerLanes: 0,
    overviewRulerBorder: false,
    hideCursorInOverviewRuler: true,
    scrollbar: { alwaysConsumeMouseWheel: false, verticalScrollbarSize: 10, horizontalScrollbarSize: 10 },
    bracketPairColorization: { enabled: true },
    renderLineHighlight: 'line',
    cursorBlinking: 'smooth',
    smoothScrolling: true,
    contextmenu: true,
    tabCompletion: 'onlySnippets', // type cw then Tab → Console.WriteLine(); like VS Code
  })
  editor.value = ed

  ed.onDidChangeModelContent(() => {
    const value = ed.getValue()
    if (value !== props.modelValue) emit('update:modelValue', value)
    // The underlines belong to the code as it was when it ran: once you change it, they go.
    monaco.editor.setModelMarkers(ed.getModel(), 'compiler', [])
  })
  ed.onDidContentSizeChange((e) => (height.value = heightFor(e.contentHeight - PADDING * 2)))
  ed.onDidChangeCursorPosition((e) => emit('cursor', { line: e.position.lineNumber, column: e.position.column }))
  // Ctrl+S / Cmd+S: the code is saved automatically, so just say so instead of the browser's "Save page".
  ed.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.KeyS, () => emit('save'))
  // Ctrl+Enter: run the code.
  ed.addCommand(monaco.KeyMod.CtrlCmd | monaco.KeyCode.Enter, () => emit('run'))
  // F5 runs a query, like in SQL Server Management Studio.
  if (props.language === 'sql') ed.addCommand(monaco.KeyCode.F5, () => emit('run'))
  showMarkers(props.markers)

  // Cascadia Code may finish loading after the editor measured the font.
  document.fonts?.ready.then(() => !unmounted && monaco.editor.remeasureFonts())
  // Focus once Vue has shown the editor: a hidden element can't take the keyboard.
  if (props.autofocus) nextTick(() => ed.focus())
})

// Outside changes (like Reset) go in as an edit, so Ctrl+Z can bring the old code back.
watch(
  () => props.modelValue,
  (value) => {
    const ed = editor.value
    if (!ed || value === ed.getValue()) return
    const model = ed.getModel()
    ed.pushUndoStop()
    ed.executeEdits('outside-change', [{ range: model.getFullModelRange(), text: value }])
    ed.pushUndoStop()
  },
)

// Red and yellow squiggly underlines, like VS Code shows for build errors and warnings.
function showMarkers(list) {
  const ed = editor.value
  if (!ed || !monacoApi) return
  const { MarkerSeverity } = monacoApi
  monacoApi.editor.setModelMarkers(
    ed.getModel(),
    'compiler',
    list.map((m) => ({
      severity: m.severity === 'error' ? MarkerSeverity.Error : MarkerSeverity.Warning,
      message: m.message,
      code: m.id,
      source: 'C#',
      startLineNumber: m.line,
      startColumn: m.column,
      endLineNumber: m.endLine,
      endColumn: m.endColumn,
    })),
  )
}
watch(() => props.markers, showMarkers)

/** Puts the cursor on a line (and column), and scrolls it into view. */
function goTo(line, column = 1) {
  const ed = editor.value
  if (!ed) return
  ed.setPosition({ lineNumber: line, column })
  ed.revealLineInCenterIfOutsideViewport(line)
  ed.focus()
}

onBeforeUnmount(() => {
  unmounted = true
  editor.value?.dispose()
})

defineExpose({ focus: () => editor.value?.focus(), goTo })
</script>

<template>
  <div class="code-editor" :class="{ fill }" :style="fill ? null : { height: height + 'px' }">
    <div ref="host" class="host" :class="{ hidden: !editor }" />
    <pre v-if="!editor" class="placeholder"><code>{{ modelValue }}</code></pre>
    <span v-if="!editor && !failed" class="loading">Loading editor…</span>
    <textarea
      v-if="failed"
      class="fallback"
      :value="modelValue"
      :aria-label="ariaLabel"
      spellcheck="false"
      @input="emit('update:modelValue', $event.target.value)"
    />
  </div>
</template>

<style scoped>
.code-editor { position: relative; background: var(--code-bg); }
.code-editor.fill { flex: 1 1 auto; min-height: 120px; }
.host { position: absolute; inset: 0; }
.host.hidden { visibility: hidden; }
.placeholder {
  position: absolute;
  inset: 0;
  margin: 0;
  padding: 14px 20px 14px 62px;
  overflow: hidden;
  font-family: var(--mono);
  font-size: 14.5px;
  line-height: 25px;
  color: #9da5b4;
  white-space: pre;
}
.loading { position: absolute; top: 10px; right: 14px; font-size: 12px; color: #8b8b8b; }
.fallback {
  position: absolute;
  inset: 0;
  width: 100%;
  padding: 14px 20px;
  border: 0;
  resize: none;
  outline: none;
  background: var(--code-bg);
  color: #d4d4d4;
  font-family: var(--mono);
  font-size: 14.5px;
  line-height: 25px;
  tab-size: 4;
  white-space: pre;
}
/* Monaco's own widgets (find box, suggestions) follow VS Code's look; only round the corners a little. */
:deep(.suggest-widget), :deep(.find-widget) { border-radius: 6px; }
</style>
