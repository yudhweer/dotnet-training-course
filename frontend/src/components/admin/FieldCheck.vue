<script setup>
// A yes/no setting of a lesson, e.g. topic.anyOrder. "No" removes it from the file.
import { computed } from 'vue'

const props = defineProps({
  target: { type: Object, required: true },
  field: { type: String, required: true },
  label: { type: String, required: true },
  hint: { type: String, default: '' },
})

const value = computed({
  get: () => props.target[props.field] === true,
  set: (v) => {
    if (v) props.target[props.field] = true
    else delete props.target[props.field]
  },
})
</script>

<template>
  <label class="check-field">
    <input v-model="value" type="checkbox" />
    <span>
      <span class="label">{{ label }}</span>
      <span v-if="hint" class="hint">{{ hint }}</span>
    </span>
  </label>
</template>

<style scoped>
.check-field { display: flex; align-items: flex-start; gap: 9px; cursor: pointer; font-size: 14px; }
.check-field input { margin-top: 3px; width: 16px; height: 16px; accent-color: var(--brand); }
.label { font-weight: 600; }
.hint { display: block; font-size: 12.5px; color: var(--text-3); }
</style>
