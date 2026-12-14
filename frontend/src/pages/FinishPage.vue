<script setup>
// The Finish Line: the capstone project and "What to learn next".
import { ref, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import CodeBlock from '@/components/CodeBlock.vue'
import BrowserScreen from '@/components/BrowserScreen.vue'
import SqlBlock from '@/components/SqlBlock.vue'
import ComingSoon from '@/components/ComingSoon.vue'
import LessonFooter from '@/components/LessonFooter.vue'
import NotFoundPage from './NotFoundPage.vue'
import { courseState, loadFinishContent, getCourse } from '@/stores/course'
import { defaultTab } from '@/lib/languages'
import { rememberLesson } from '@/stores/progress'
import { inline, paragraphs } from '@/lib/format'
import { courseKit } from '@/lib/courseKit'

const route = useRoute()
const item = courseState.course.finish.items.find((i) => i.slug === route.params.part)
const content = ref(null)
const loading = ref(true)
if (item) {
  rememberLesson(route.path)
  loadFinishContent(item.slug).then((c) => ((content.value = c), (loading.value = false)))
}
const isCapstone = computed(() => item?.slug.endsWith('capstone'))
const language = courseState.course.language
const stepLang = (step) => step.lang ?? language
// C# steps are built with the course's libraries and shared files (like Shop.cs), unless "shared": false.
const stepKit = (step) => ((step.lang ?? 'csharp') === 'csharp' ? courseKit(courseState.course, step.shared, step) : null)

// In a SQL project each step builds on the ones before it: Run first runs the earlier steps
// (silently) on a fresh database, then this one.
function setupFor(index) {
  const lines = []
  for (const step of content.value.steps.slice(0, index)) {
    if (stepLang(step) === 'sql' && step.code) lines.push(...step.code, 'GO')
  }
  return lines.length ? lines : null
}
</script>

<template>
  <NotFoundPage v-if="!item" />
  <article v-else class="page">
    <header class="head">
      <div class="eyebrow"><AppIcon :name="isCapstone ? 'flag' : 'sparkles'" :size="15" /> {{ courseState.course.finish.title }}</div>
      <h1>{{ item.title }}</h1>
    </header>

    <div v-if="loading" class="muted">Loading…</div>
    <ComingSoon v-else-if="!content" title="Written at the end of the course">
      {{ isCapstone
        ? 'A step-by-step project that uses skills from every level will appear here after all the modules are written.'
        : 'A short list of what to learn after this course will appear here after all the modules are written.' }}
    </ComingSoon>

    <div v-else class="body">
      <div class="prose">
        <p v-for="(p, i) in paragraphs(content.intro)" :key="i" v-html="inline(p)" />
      </div>

      <ol v-if="content.steps" class="steps">
        <li v-for="(step, i) in content.steps" :key="i" class="card step">
          <span class="step-num">Step {{ i + 1 }}</span>
          <h2>{{ step.title }}</h2>
          <p v-html="inline(step.text)" />
          <p v-if="step.skills" class="skills muted">Uses: {{ step.skills }}</p>
          <SqlBlock
            v-if="step.code && stepLang(step) === 'sql'"
            :code="step.code"
            :output="step.output ?? null"
            :setup="setupFor(i)"
            :filename="step.filename ?? 'project.sql'"
          />
          <CodeBlock
            v-else-if="step.code"
            :code="step.code"
            :output="step.output ?? null"
            :lang="step.lang ?? 'csharp'"
            :filename="step.filename ?? defaultTab(step.lang)"
            :editable="!!step.output && !step.fragment"
            :downloadable="!!step.output && !step.fragment"
            :fragment="!!step.fragment"
            :run-command="step.runCommand ?? null"
            :project-name="step.projectName ?? 'Project'"
            :packages="step.packages ?? null"
            :kit="stepKit(step)"
          />
          <BrowserScreen v-if="step.screen" :screen="step.screen" />
          <p v-if="step.codeNote" class="code-note" v-html="inline(step.codeNote)" />
        </li>
      </ol>

      <ul v-if="content.items" class="next-list">
        <li v-for="n in content.items" :key="n.title" class="card next-item">
          <AppIcon name="arrow-right" :size="18" />
          <div>
            <strong>{{ n.title }}</strong><p v-html="inline(n.text)" />
            <RouterLink v-if="n.course && getCourse(n.course)" :to="`/courses/${n.course}`" class="next-course">
              Take the course: {{ getCourse(n.course).title }} <AppIcon name="arrow-right" :size="14" />
            </RouterLink>
          </div>
        </li>
      </ul>
    </div>

    <LessonFooter :lesson-id="`finish/${item.slug}`" :can-complete="!!content" />
  </article>
</template>

<style scoped>
.head { display: grid; gap: 12px; margin-bottom: 28px; }
h1 { font-size: clamp(28px, 4vw, 36px); font-weight: 750; letter-spacing: -0.02em; }
.body { display: grid; grid-template-columns: minmax(0, 1fr); gap: 28px; }  /* long code lines scroll in their box, not the page */
.steps, .next-list { list-style: none; display: grid; grid-template-columns: minmax(0, 1fr); gap: 14px; }
.step { padding: 22px 24px; display: grid; grid-template-columns: minmax(0, 1fr); gap: 10px; }
.step-num { font-size: 12.5px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--brand-text); }
.step h2 { font-size: 19px; }
.skills { font-size: 14px; }
.next-item { display: flex; gap: 14px; padding: 16px 20px; }
.next-item .icon { margin-top: 3px; color: var(--brand-text); }
.next-item p { color: var(--text-2); }
.next-course { display: inline-block; margin-top: 8px; font-weight: 600; color: var(--brand-text); text-decoration: none; }
.next-course:hover { text-decoration: underline; }
.next-item .next-course .icon { display: inline-block; margin: 0 0 0 4px; vertical-align: -2px; }
.code-note { font-size: 14.5px; color: var(--text-2); margin-top: 10px; }
</style>
