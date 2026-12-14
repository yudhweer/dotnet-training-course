<script setup>
// One text field of a lesson, e.g. topic.what. An optional field left empty is removed from the file.
import { computed } from 'vue'

const props = defineProps({
  target: { type: Object, required: true },
  field: { type: String, required: true },
  label: { type: String, required: true },
  hint: { type: String, default: '' },
  multiline: { type: Boolean, default: false },
  optional: { type: Boolean, default: false },
  rows: { type: Number, default: 3 },
  mono: { type: Boolean, default: false },
})

const value = computed({
  get: () => props.target[props.field] ?? '',
  set: (v) => {
    if (props.optional && v.trim() === '') delete props.target[props.field]
    else props.target[props.field] = v
  },
})
</script>

<template>
  <label class="field">
    <span class="label">{{ label }}<span v-if="optional" class="opt"> (optional)</span></span>
    <textarea v-if="multiline" v-model="value" :rows="rows" :class="{ mono }" spellcheck="true" />
    <input v-else v-model="value" type="text" :class="{ mono }" />
    <span v-if="hint" class="hint">{{ hint }}</span>
  </label>
</template>

<style>
/* Shared by all admin fields (not scoped). */
.field { display: grid; gap: 6px; }
.field .label { font-weight: 600; font-size: 14px; }
.field .opt { font-weight: 400; color: var(--text-3); }
.field .hint { font-size: 12.5px; color: var(--text-3); }
.field input[type='text'],
.field textarea,
.field select {
  width: 100%;
  padding: 9px 11px;
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-sm);
  background: var(--surface);
  color: var(--text);
  font: inherit;
  font-size: 15px;
  line-height: 1.5;
}
.field textarea { resize: vertical; }
.field .mono { font-family: var(--mono); font-size: 14px; }
.field input:focus,
.field textarea:focus,
.field select:focus { outline: none; border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-ring); }
.field .code-box { border-radius: var(--radius-sm); overflow: hidden; border: 1px solid var(--code-border); }
</style>
