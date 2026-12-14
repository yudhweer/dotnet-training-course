<script setup>
// "Check example": runs the code on the course server and compares what it prints with the
// lesson's output, like tools/verify-examples.mjs does for the whole course.
import { ref } from 'vue'
import AppIcon from '../AppIcon.vue'
import { api } from '@/services/api'

const props = defineProps({
  // { code, output?, args?, packages?, anyOrder?, allowWarnings?, expectFailure? }
  example: { type: Function, required: true },
  label: { type: String, default: 'Check example' },
})
const emit = defineEmits(['use-output'])

const busy = ref(false)
const result = ref(null)
const error = ref('')

async function check() {
  busy.value = true
  error.value = ''
  result.value = null
  try {
    result.value = await api('/api/admin/check', { method: 'POST', body: props.example() })
  } catch (err) {
    error.value = err.message
  } finally {
    busy.value = false
  }
}

// When the only difference is the printed text, offer to copy what it really prints into the lesson.
const canUseActual = () => result.value && !result.value.passed && result.value.actual != null && result.value.expected != null && !props.example().output?.some((l) => l.includes('{{'))
function useActual() {
  emit('use-output', result.value.actual.split('\n'))
  result.value = null
}
</script>

<template>
  <div class="check">
    <button class="btn sm" :disabled="busy" @click="check">
      <AppIcon :name="busy ? 'clock' : 'play'" :size="14" /> {{ busy ? 'Checking…' : label }}
    </button>
    <p v-if="error" class="result bad">{{ error }}</p>
    <div v-if="result" class="result" :class="result.passed ? 'good' : 'bad'">
      <strong><AppIcon :name="result.passed ? 'check-circle' : 'info'" :size="15" /> {{ result.summary }}</strong>
      <ul v-if="result.messages?.length" class="messages">
        <li v-for="(m, i) in result.messages" :key="i">Line {{ m.line }}: {{ m.id }} {{ m.message }}</li>
      </ul>
      <div v-if="!result.passed && result.expected != null" class="diff">
        <div><span class="muted">The lesson says</span><pre>{{ result.expected }}</pre></div>
        <div><span class="muted">It really prints</span><pre>{{ result.actual }}</pre></div>
      </div>
      <button v-if="canUseActual()" class="btn sm" @click="useActual">Use what it really prints as the output</button>
    </div>
  </div>
</template>

<style scoped>
.check { display: grid; gap: 10px; justify-items: start; }
.result { width: 100%; margin: 0; padding: 12px 14px; border-radius: var(--radius-sm); font-size: 14px; }
.result strong { display: flex; align-items: center; gap: 7px; }
.good { background: var(--beginner-soft); color: var(--beginner); }
.bad { background: var(--advanced-soft); color: var(--advanced); }
.messages { margin: 8px 0 0; padding-left: 20px; color: var(--text-2); }
.diff { display: grid; grid-template-columns: 1fr 1fr; gap: 12px; margin: 10px 0; }
.diff pre { margin: 4px 0 0; padding: 10px; border-radius: 6px; background: var(--code-bg); color: #d4d4d4; font-family: var(--mono); font-size: 13px; white-space: pre-wrap; max-height: 260px; overflow: auto; }
@media (max-width: 720px) { .diff { grid-template-columns: 1fr; } }
</style>
