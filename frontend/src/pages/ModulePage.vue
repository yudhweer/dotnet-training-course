<script setup>
import { ref, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import TagBadge from '@/components/TagBadge.vue'
import LessonStatus from '@/components/LessonStatus.vue'
import ComingSoon from '@/components/ComingSoon.vue'
import NotFoundPage from './NotFoundPage.vue'
import { getModule, getLevel, loadModuleContent, moduleLessons, courseState, pad } from '@/stores/course'
import { isDone, countDone } from '@/stores/progress'

const route = useRoute()
const mod = getModule(route.params.module)
const level = mod ? getLevel(mod.level) : null
const lessons = mod ? moduleLessons(mod) : []
const hours = mod ? +(mod.days * courseState.course.schedule.hoursPerDay).toFixed(1) : 0

const content = ref(null)
const loading = ref(true)
if (mod) loadModuleContent(mod).then((c) => ((content.value = c), (loading.value = false)))

const done = computed(() => countDone(lessons.map((l) => l.id)))
const percent = computed(() => Math.round((done.value / lessons.length) * 100))
const nextUp = computed(() => lessons.find((l) => !isDone(l.id)) ?? lessons[0])
const topicLessons = lessons.filter((l) => l.kind === 'topic')
const extraLessons = lessons.filter((l) => l.kind !== 'topic')
const extras = {
  practice: { icon: 'wrench', text: 'One small hands-on exercise' },
  'self-check': { icon: 'help', text: '3 quick questions with answers' },
  quiz: { icon: 'list-check', text: 'Multiple choice, instant feedback' },
}
</script>

<template>
  <NotFoundPage v-if="!mod" />
  <div v-else class="page">
    <header class="hero card" :class="mod.level">
      <div class="eyebrow">
        <span class="badge" :class="mod.level">{{ level?.name }}</span>
        Module {{ pad(mod.number) }}
        <TagBadge v-if="mod.tag" :tag="mod.tag" />
      </div>
      <h1>{{ mod.title }}</h1>
      <ul class="meta">
        <li><AppIcon name="clock" :size="16" /> {{ mod.days }} study days (about {{ hours }} hours)</li>
        <li><AppIcon name="book" :size="16" /> {{ mod.topics.length }} topics + practice + self-check + quiz</li>
      </ul>
      <div class="progress-row">
        <div class="progress-track"><div class="progress-fill" :style="{ width: percent + '%' }" /></div>
        <span>{{ done }}/{{ lessons.length }} done</span>
      </div>
      <RouterLink :to="nextUp.to" class="btn primary start">
        {{ done === 0 ? 'Start this module' : done === lessons.length ? 'Review this module' : 'Continue' }}
        <AppIcon name="arrow-right" :size="17" />
      </RouterLink>
    </header>

    <p v-if="mod.note" class="note"><AppIcon name="info" :size="16" />{{ mod.note }}</p>

    <section v-if="content?.goals?.length" class="block">
      <h2>Learning goals</h2>
      <ul class="goals">
        <li v-for="g in content.goals" :key="g"><AppIcon name="target" :size="17" />{{ g }}</li>
      </ul>
    </section>
    <ComingSoon v-else-if="!loading" :title="`Module ${mod.number} is being written`" class="block">
      All the topics are listed below. The lessons, practice exercise, self-check and quiz will appear once this module is written.
    </ComingSoon>

    <section class="block">
      <h2>Topics</h2>
      <ol class="topics">
        <li v-for="(l, i) in topicLessons" :key="l.id">
          <RouterLink :to="l.to" class="topic-row">
            <span class="t-num">{{ i + 1 }}</span>
            <span class="t-title">
              {{ l.title }}
              <TagBadge v-if="l.topic.tag" :tag="l.topic.tag" />
              <small v-if="l.topic.note" class="moved">Moved topic</small>
            </span>
            <LessonStatus :done="isDone(l.id)" />
          </RouterLink>
        </li>
      </ol>
    </section>

    <section class="block extras">
      <RouterLink v-for="l in extraLessons" :key="l.id" :to="l.to" class="extra card">
        <span class="extra-icon" :class="l.kind"><AppIcon :name="extras[l.kind].icon" :size="20" /></span>
        <span>
          <strong>{{ l.title }}</strong>
          <small>{{ extras[l.kind].text }}</small>
        </span>
        <LessonStatus :done="isDone(l.id)" :kind="l.kind" />
      </RouterLink>
    </section>
  </div>
</template>

<style scoped>
.hero { position: relative; display: grid; gap: 14px; padding: 30px 32px; overflow: hidden; }
.hero::before { content: ''; position: absolute; inset: 0 0 auto; height: 4px; }
.hero.beginner::before { background: var(--beginner); }
.hero.intermediate::before { background: var(--intermediate); }
.hero.advanced::before { background: var(--advanced); }
h1 { font-size: clamp(28px, 4vw, 38px); font-weight: 750; letter-spacing: -0.02em; }
.meta { list-style: none; display: flex; flex-wrap: wrap; gap: 8px 22px; color: var(--text-2); font-size: 14.5px; }
.meta li { display: inline-flex; align-items: center; gap: 7px; }
.progress-row { display: flex; align-items: center; gap: 12px; font-size: 13.5px; color: var(--text-3); font-weight: 600; }
.progress-row .progress-track { flex: 1; max-width: 340px; }
.start { justify-self: start; margin-top: 4px; }

.note { display: flex; gap: 8px; margin-top: 18px; padding: 10px 14px; border-radius: var(--radius-sm); background: var(--surface-2); color: var(--text-2); font-size: 14px; }
.note .icon { margin-top: 3px; color: var(--brand-text); }

.block { margin-top: 36px; }
.block h2 { font-size: 20px; margin-bottom: 14px; }
.goals { list-style: none; display: grid; gap: 10px; }
.goals li { display: flex; gap: 10px; font-size: 16.5px; }
.goals .icon { margin-top: 4px; color: var(--brand-text); }

.topics { list-style: none; display: grid; gap: 8px; }
.topic-row {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 12px 16px;
  border-radius: var(--radius-sm);
  border: 1px solid var(--border);
  background: var(--surface);
  color: var(--text);
  text-decoration: none !important;
  transition: border-color 0.15s, transform 0.15s;
}
.topic-row:hover { border-color: var(--brand); transform: translateX(2px); }
.t-num { flex: none; display: grid; place-items: center; width: 28px; height: 28px; border-radius: 8px; background: var(--surface-2); font-family: var(--mono); font-size: 13px; font-weight: 600; color: var(--text-2); }
.t-title { flex: 1; display: flex; flex-wrap: wrap; align-items: center; gap: 6px 10px; font-weight: 600; font-size: 15.5px; }
.moved { font-size: 12px; font-weight: 600; color: var(--text-3); padding: 1px 8px; border-radius: 999px; border: 1px dashed var(--border-strong); }

.extras { display: grid; grid-template-columns: repeat(3, 1fr); gap: 14px; }
.extra { display: flex; align-items: center; gap: 14px; padding: 18px; color: var(--text); text-decoration: none !important; transition: border-color 0.15s; }
.extra:hover { border-color: var(--brand); }
.extra > span:nth-child(2) { flex: 1; display: grid; }
.extra small { color: var(--text-3); font-size: 13.5px; }
.extra-icon { display: grid; place-items: center; width: 42px; height: 42px; border-radius: 11px; background: var(--brand-soft); color: var(--brand-text); }
.extra-icon.self-check { background: var(--why-soft); color: var(--why); }
.extra-icon.quiz { background: var(--analogy-soft); color: var(--analogy); }
@media (max-width: 900px) { .extras { grid-template-columns: 1fr 1fr; } }
@media (max-width: 560px) { .extras { grid-template-columns: 1fr; } .hero { padding: 24px 20px; } }
</style>
