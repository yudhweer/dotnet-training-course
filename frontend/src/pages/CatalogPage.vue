<script setup>
// The front page: every course on the platform, with your progress in each.
import { computed } from 'vue'
import AppIcon from '@/components/AppIcon.vue'
import { courseState, courseOfPath, getCourse, daysOf, courseLogo, logoSize } from '@/stores/course'
import { progressOf, lastLesson, lastLessonIn, nextLessonIn } from '@/stores/progress'

const cards = computed(() =>
  courseState.courses.map((c) => {
    const progress = progressOf(c)
    const resume = progress.completed > 0 ? (lastLessonIn(c) ?? nextLessonIn(c)?.to) : null
    return {
      course: c,
      progress,
      resume,
      topics: c.modules.reduce((n, m) => n + m.topics.length, 0),
      days: daysOf(c),
    }
  }),
)

// The cards in their groups ("tracks" in catalog.json), in catalog order. Without tracks: one group, no heading.
const groups = computed(() => {
  const out = []
  for (const card of cards.value) {
    const title = card.course.track ?? null
    if (!out.length || out.at(-1).title !== title) out.push({ title, summary: card.course.trackSummary ?? null, cards: [] })
    out.at(-1).cards.push(card)
  }
  return out
})

// "Continue where you left off": the last lesson you opened, in any course.
const last = computed(() => {
  const course = getCourse(courseOfPath(lastLesson.value))
  return course ? { course, to: lastLesson.value } : null
})
</script>

<template>
  <div class="page wide catalog">
    <section class="intro">
      <span class="badge brand"><AppIcon name="graduation" :size="14" /> Beginner friendly · learn by doing</span>
      <h1>Learn to code, one small step at a time</h1>
      <p class="lead">
        Short lessons in plain English. Every example runs right on the page, and every module ends with practice,
        a self-check and a quiz. Pick a course to begin.
      </p>
      <RouterLink v-if="last" :to="last.to" class="btn primary lg">
        Continue {{ last.course.short }} where you left off <AppIcon name="arrow-right" />
      </RouterLink>
    </section>

    <section v-for="group in groups" :key="group.title ?? 'all'" class="group">
      <header v-if="group.title" class="group-head">
        <h2>{{ group.title }}</h2>
        <p v-if="group.summary" class="muted-text">{{ group.summary }}</p>
      </header>
      <div class="courses">
      <article v-for="card in group.cards" :key="card.course.slug" class="card course" :class="card.course.language">
        <div class="top">
          <span class="logo" :class="[card.course.language, logoSize(card.course)]">{{ courseLogo(card.course) }}</span>
          <div>
            <h2>{{ card.course.title }}</h2>
            <p class="muted-text">{{ card.course.subtitle }}</p>
          </div>
        </div>
        <ul class="facts">
          <li><AppIcon name="layers" :size="15" /> {{ card.course.modules.length }} modules · {{ card.topics }} topics</li>
          <li><AppIcon name="clock" :size="15" /> {{ card.course.schedule.length }} at {{ card.course.schedule.hoursPerDay }} h a day ({{ card.days }} study days)</li>
          <li><AppIcon name="code" :size="15" /> {{ card.course.schedule.tools }}</li>
        </ul>
        <div class="progress">
          <div class="row"><span>Your progress</span><strong>{{ card.progress.percent }}%</strong></div>
          <div class="progress-track"><div class="progress-fill" :style="{ width: card.progress.percent + '%' }" /></div>
          <small class="muted">{{ card.progress.completed }} of {{ card.progress.total }} lessons done</small>
        </div>
        <div class="actions">
          <RouterLink :to="`/courses/${card.course.slug}`" class="btn" :class="{ primary: !card.resume }">
            {{ card.resume ? 'Course overview' : 'See the course' }}
          </RouterLink>
          <RouterLink v-if="card.resume" :to="card.resume" class="btn primary">Continue <AppIcon name="arrow-right" /></RouterLink>
        </div>
      </article>
      </div>
    </section>

    <section class="hint card">
      <AppIcon name="lightbulb" :size="20" />
      <p>
        New to programming? Start with <strong>C# and .NET</strong>. Already know a little C#, or need databases for work?
        The <strong>SQL Server</strong> course stands on its own, and its last module connects SQL Server to C#.
        Finished the <strong>Web API</strong> course? Each short course after it stands on its own, so pick the one your work needs next.
      </p>
    </section>
  </div>
</template>

<style scoped>
.catalog { display: grid; gap: 32px; }
.intro { display: grid; gap: 14px; justify-items: start; max-width: 760px; }
.intro h1 { font-size: clamp(28px, 4vw, 40px); line-height: 1.15; letter-spacing: -0.02em; }
.lead { font-size: 17px; color: var(--text-2); line-height: 1.6; }
.group { display: grid; gap: 16px; }
.group-head { display: grid; gap: 6px; max-width: 760px; }
.group-head h2 { font-size: 22px; letter-spacing: -0.01em; }
.group-head p { font-size: 15px; line-height: 1.55; }
.courses { display: grid; grid-template-columns: repeat(auto-fit, minmax(340px, 1fr)); gap: 20px; }
.course { display: grid; gap: 18px; padding: 24px; align-content: start; }
.top { display: flex; gap: 16px; align-items: flex-start; }
.top h2 { font-size: 21px; line-height: 1.25; margin-bottom: 6px; }
.logo {
  flex: none;
  display: grid;
  place-items: center;
  width: 52px;
  height: 52px;
  border-radius: 14px;
  font-family: var(--mono);
  font-weight: 800;
  font-size: 18px;
  color: #fff;
  background: linear-gradient(135deg, #8b6cff, #5b3fd6);
}
.logo.long { font-size: 15px; }
.logo.xlong { font-size: 13px; letter-spacing: -0.03em; }
.logo.sql { background: linear-gradient(135deg, #f29b4b, #d1561d); font-size: 15px; }
.facts { list-style: none; display: grid; gap: 8px; font-size: 14px; color: var(--text-2); }
.facts li { display: flex; gap: 8px; align-items: flex-start; line-height: 1.45; }
.facts li :deep(svg) { flex: none; margin-top: 2px; color: var(--text-3); }
.progress { display: grid; gap: 6px; }
.progress .row { display: flex; justify-content: space-between; font-size: 13.5px; color: var(--text-2); }
.progress .row strong { color: var(--text); }
.actions { display: flex; flex-wrap: wrap; gap: 10px; }
.hint { display: flex; gap: 14px; align-items: flex-start; padding: 18px 20px; color: var(--analogy); }
.hint p { color: var(--text-2); font-size: 15px; line-height: 1.6; }
</style>
