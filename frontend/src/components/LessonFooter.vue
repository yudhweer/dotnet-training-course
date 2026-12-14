<script setup>
// Bottom of every lesson: "Mark as done" and Previous / Next.
import { computed } from 'vue'
import { useRouter } from 'vue-router'
import AppIcon from './AppIcon.vue'
import { neighbours } from '@/stores/course'
import { isDone, toggleDone, setDone } from '@/stores/progress'

const props = defineProps({ lessonId: { type: String, required: true }, canComplete: { type: Boolean, default: true } })
const router = useRouter()
const nav = computed(() => neighbours(props.lessonId))
const done = computed(() => isDone(props.lessonId))

function completeAndContinue() {
  setDone(props.lessonId, true)
  if (nav.value.next) router.push(nav.value.next.to)
}
</script>

<template>
  <footer class="lesson-footer">
    <div v-if="canComplete" class="complete-row">
      <button class="btn" :class="{ success: done }" @click="toggleDone(lessonId)">
        <AppIcon :name="done ? 'check-circle' : 'circle'" :size="17" />
        {{ done ? 'Done' : 'Mark as done' }}
      </button>
      <button v-if="nav.next" class="btn primary" @click="completeAndContinue">
        {{ done ? 'Continue' : 'Done, next lesson' }}
        <AppIcon name="arrow-right" :size="17" />
      </button>
    </div>

    <nav class="prev-next" aria-label="Lesson navigation">
      <RouterLink v-if="nav.prev" :to="nav.prev.to" class="pn prev">
        <small><AppIcon name="arrow-left" :size="14" /> Previous</small>
        <span>{{ nav.prev.title }}</span>
      </RouterLink>
      <span v-else />
      <RouterLink v-if="nav.next" :to="nav.next.to" class="pn next">
        <small>Next <AppIcon name="arrow-right" :size="14" /></small>
        <span>{{ nav.next.title }}</span>
      </RouterLink>
    </nav>
  </footer>
</template>

<style scoped>
.lesson-footer { margin-top: 48px; padding-top: 28px; border-top: 1px solid var(--border); display: grid; gap: 24px; }
.complete-row { display: flex; flex-wrap: wrap; gap: 10px; }
.prev-next { display: grid; grid-template-columns: 1fr 1fr; gap: 14px; }
.pn {
  display: grid;
  gap: 4px;
  padding: 14px 16px;
  border-radius: var(--radius);
  border: 1px solid var(--border);
  background: var(--surface);
  color: var(--text);
  text-decoration: none !important;
  transition: border-color 0.15s, box-shadow 0.15s, transform 0.15s;
}
.pn:hover { border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-ring); }
.pn small { display: inline-flex; align-items: center; gap: 6px; font-size: 12.5px; font-weight: 600; color: var(--text-3); }
.pn span { font-weight: 600; font-size: 15px; line-height: 1.35; }
.pn.next { text-align: right; }
.pn.next small { justify-content: flex-end; }
@media (max-width: 560px) { .prev-next { grid-template-columns: 1fr; } }
</style>
