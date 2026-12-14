<script setup>
// A course's shared code file (like Shop.cs), shown read-only in its own tab next to Program.cs.
// Every example of the course is built with it, so Program.cs can use its classes.
// With text: one of a web example's own files instead (requests.http or appsettings.json).
import { ref, watch } from 'vue'
import AppIcon from './AppIcon.vue'
import { highlight } from '@/lib/highlight'
import { loadSharedFile } from '@/lib/courseKit'

const props = defineProps({
  course: { type: String, default: null },
  name: { type: String, required: true },
  text: { type: String, default: null }, // the file's text, when it belongs to this example
  lang: { type: String, default: 'csharp' },
})

const code = ref('')
const html = ref('')
const problem = ref('')

watch(
  () => [props.course, props.name, props.text],
  async ([course, name, text]) => {
    problem.value = ''
    try {
      code.value = text ?? (await loadSharedFile(course, name))
      html.value = await highlight(code.value, text == null ? 'csharp' : props.lang).catch(() => '')
    } catch (e) {
      problem.value = e.message
    }
  },
  { immediate: true },
)

defineExpose({ text: () => code.value })
</script>

<template>
  <div class="shared">
    <p class="note">
      <AppIcon name="lock" :size="13" />
      <span v-if="name === 'requests.http'">Read-only. When you press <strong>Run</strong>, the app starts and these requests are sent to it, one after another. Each response is shown below the code.</span>
      <span v-else-if="text != null">Read-only. The app's settings file, next to <code>Program.cs</code>.</span>
      <span v-else>Read-only. Every example in this course is built with <strong>{{ name }}</strong>, so <code>Program.cs</code> can use its classes.</span>
    </p>
    <p v-if="problem" class="note problem">{{ problem }}</p>
    <div class="code numbered">
      <div v-if="html" v-html="html" />
      <pre v-else class="shiki plain"><code>{{ code }}</code></pre>
    </div>
  </div>
</template>

<style scoped>
.note { display: flex; align-items: center; gap: 6px; margin: 0; padding: 7px 16px; font-size: 12.5px; color: #a8a8a8; background: #1b1b1b; border-bottom: 1px solid #2b2b2b; }
.note code { font-family: var(--mono); font-size: 12px; color: #dcdcaa; background: #2a2a2a; border: 0; padding: 1px 5px; border-radius: 4px; }
.note strong { color: #e8e8e8; font-weight: 600; }
.note.problem { color: #f48771; }
.code { overflow: auto; max-height: 520px; }
.code :deep(pre) { margin: 0; padding: 16px 20px 18px 0; font-family: var(--mono); font-size: 14.5px; line-height: 1.7; background: var(--code-bg) !important; tab-size: 4; min-width: max-content; }
.code :deep(pre.plain) { color: #d4d4d4; padding-left: 20px; }
.code :deep(code) { counter-reset: line; display: block; }
.code :deep(.line) { display: inline-block; min-width: 100%; }
.code :deep(.line)::before { counter-increment: line; content: counter(line); display: inline-block; width: 3.2em; padding-right: 1.4em; text-align: right; color: #6e7681; user-select: none; }
</style>
