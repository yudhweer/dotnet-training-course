<script setup>
// A field that the file keeps as a list of lines, e.g. topic.code or practice.steps.
// One line in the box = one item in the list. Code fields use the real C# editor.
import { computed, defineAsyncComponent } from 'vue'

const CodeEditor = defineAsyncComponent(() => import('../CodeEditor.vue'))

const props = defineProps({
  target: { type: Object, required: true },
  field: { type: String, required: true },
  label: { type: String, required: true },
  hint: { type: String, default: '' },
  optional: { type: Boolean, default: false },
  code: { type: Boolean, default: false },
  language: { type: String, default: 'csharp' }, // for code fields: 'csharp' or 'sql'
  rows: { type: Number, default: 4 },
})

const value = computed({
  get: () => (props.target[props.field] ?? []).join('\n'),
  set: (v) => {
    if (props.optional && v.trim() === '') delete props.target[props.field]
    else props.target[props.field] = v.split('\n')
  },
})
const lineCount = computed(() => value.value.split('\n').length)
</script>

<template>
  <div class="field">
    <span class="label">{{ label }}<span v-if="optional" class="opt"> (optional)</span></span>
    <div v-if="code" class="code-box">
      <CodeEditor v-model="value" :language="language" :min-lines="Math.max(4, Math.min(lineCount, 8))" :max-lines="30" :aria-label="label" />
    </div>
    <textarea v-else v-model="value" :rows="Math.max(rows, Math.min(lineCount + 1, 14))" class="mono" spellcheck="false" />
    <span v-if="hint" class="hint">{{ hint }}</span>
  </div>
</template>
