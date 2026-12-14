<script setup>
import { ref, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import TagBadge from '@/components/TagBadge.vue'
import TopicLesson from '@/components/TopicLesson.vue'
import LessonFooter from '@/components/LessonFooter.vue'
import ComingSoon from '@/components/ComingSoon.vue'
import NotFoundPage from './NotFoundPage.vue'
import { getModule, getLevel, loadModuleContent } from '@/stores/course'
import { rememberLesson } from '@/stores/progress'

const route = useRoute()
const mod = getModule(route.params.module)
const meta = mod?.topics.find((t) => t.slug === route.params.topic)
const index = mod ? mod.topics.indexOf(meta) : -1
const level = mod ? getLevel(mod.level) : null

const loading = ref(true)
const content = ref(null)

if (mod && meta) {
  rememberLesson(route.path)
  loadModuleContent(mod).then((c) => {
    content.value = c?.topics?.find((t) => t.slug === meta.slug) ?? null
    loading.value = false
  })
}

const topic = computed(() => (content.value ? { ...meta, ...content.value } : null))
</script>

<template>
  <NotFoundPage v-if="!mod || !meta" />
  <article v-else class="page">
    <header class="head">
      <div class="eyebrow">
        <span class="badge" :class="mod.level">{{ level?.name }}</span>
        Module {{ mod.number }} · Topic {{ index + 1 }} of {{ mod.topics.length }}
      </div>
      <h1>{{ meta.title }}</h1>
      <div v-if="meta.tag" class="tags"><TagBadge :tag="meta.tag" /></div>
      <p v-if="meta.note" class="note"><AppIcon name="info" :size="16" />{{ meta.note }}</p>
    </header>

    <div v-if="loading" class="loading">Loading lesson…</div>
    <TopicLesson v-else-if="topic" :topic="topic" />
    <ComingSoon v-else :title="`Module ${mod.number} is being written`">
      This topic is in the outline. Its explanation, real-life comparison and example will appear here once the module is written.
    </ComingSoon>

    <LessonFooter :lesson-id="`${mod.slug}/${meta.slug}`" :can-complete="!!topic" />
  </article>
</template>

<style scoped>
.head { display: grid; gap: 14px; margin-bottom: 32px; }
h1 { font-size: clamp(28px, 4vw, 38px); font-weight: 700; letter-spacing: -0.02em; }
.tags { display: flex; gap: 8px; }
.note {
  display: flex;
  gap: 8px;
  align-items: flex-start;
  padding: 10px 14px;
  border-radius: var(--radius-sm);
  background: var(--surface-2);
  color: var(--text-2);
  font-size: 14px;
}
.note .icon { margin-top: 3px; color: var(--brand-text); }
.loading { color: var(--text-3); padding: 40px 0; }
</style>
