<script setup>
// The module quiz: multiple choice with instant feedback.
// Pick an answer → it turns green or red at once, with a short "why" and a link back
// to the topic. The options are shuffled on every try. Passing (80%+) marks the quiz done.
import { ref, reactive, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import CodeBlock from '@/components/CodeBlock.vue'
import { languageOf } from '@/stores/course'
import ComingSoon from '@/components/ComingSoon.vue'
import LessonFooter from '@/components/LessonFooter.vue'
import NotFoundPage from './NotFoundPage.vue'
import { getModule, getCourse, loadModuleContent } from '@/stores/course'
import { courseKit } from '@/lib/courseKit'
import { rememberLesson, setDone, isDone, quizBest, saveQuizScore } from '@/stores/progress'
import { inline } from '@/lib/format'

const PASS = 0.8
const route = useRoute()
const mod = getModule(route.params.module)
// A web course's question can show the requests sent to its code, in a requests.http tab.
const quizKit = (item) => (item.requests ? courseKit(getCourse(mod?.course), false, item) : null)
// The tab name over a question's code: Program.cs, or a file of the code's own language
const FILES = { sql: 'query.sql', javascript: 'app.js', vue: 'App.vue', html: 'index.html', razor: 'Rooms.razor' }
const quizFilename = (item) => FILES[item.lang ?? languageOf(mod)] ?? 'Program.cs'
const lessonId = mod ? `${mod.slug}/quiz` : ''
const quiz = ref(null)
const loading = ref(true)

if (mod) {
  rememberLesson(route.path)
  loadModuleContent(mod).then((c) => {
    quiz.value = c?.quiz?.length ? c.quiz : null
    loading.value = false
    if (quiz.value) start()
  })
}

// ── One attempt ──
const order = ref([]) // per question: the option indexes in the order they're shown
const picked = reactive({}) // question index → option index the learner chose
const shuffle = (list) => {
  const a = [...list]
  for (let i = a.length - 1; i > 0; i--) {
    const j = Math.floor(Math.random() * (i + 1))
    ;[a[i], a[j]] = [a[j], a[i]]
  }
  return a
}
function start() {
  order.value = quiz.value.map((q) => shuffle(q.options.map((_, i) => i)))
  for (const k of Object.keys(picked)) delete picked[k]
}
function pick(qi, oi) {
  if (qi in picked) return // one try per question; "Try again" starts over
  picked[qi] = oi
  if (answered.value === quiz.value.length) finish()
}

const answered = computed(() => Object.keys(picked).length)
const correct = computed(() => Object.entries(picked).filter(([qi, oi]) => quiz.value[qi].answer === oi).length)
const finished = computed(() => quiz.value && answered.value === quiz.value.length)
const percent = computed(() => (quiz.value ? Math.round((correct.value / quiz.value.length) * 100) : 0))

// ── Best score (saved in this browser, and on the server when you're signed in) ──
const best = ref(mod ? quizBest(mod.slug) : null)
const justPassed = ref(false)
function finish() {
  const total = quiz.value.length
  best.value = saveQuizScore(mod.slug, correct.value, total)
  justPassed.value = correct.value / total >= PASS && !isDone(lessonId)
  if (correct.value / total >= PASS) setDone(lessonId, true)
}
function tryAgain() {
  justPassed.value = false
  start()
  window.scrollTo({ top: 0, behavior: 'smooth' })
}

const message = computed(() => {
  if (percent.value === 100) return 'Perfect score! You really know this module.'
  if (percent.value >= PASS * 100) return 'Great job! You passed. Look at the explanations for anything you missed.'
  if (percent.value >= 50) return 'Good start. Re-read the topics linked under the questions you missed, then try again.'
  return 'This module needs another look. Re-read the linked topics, then try again. You can take the quiz as often as you like.'
})

const topicTitle = (slug) => mod?.topics.find((t) => t.slug === slug)?.title ?? null
const LETTERS = 'ABCDEF'
</script>

<template>
  <NotFoundPage v-if="!mod" />
  <article v-else class="page">
    <header class="head">
      <div class="eyebrow"><AppIcon name="list-check" :size="15" /> Quiz · Module {{ mod.number }}</div>
      <h1>Quiz: {{ mod.title }}</h1>
      <p v-if="quiz" class="muted lead">
        {{ quiz.length }} questions. Pick an answer to see straight away whether you're right, and why.
        Get {{ Math.ceil(quiz.length * PASS) }} or more right to pass.
      </p>
      <p v-if="best" class="best"><AppIcon name="sparkles" :size="14" /> Your best: {{ best.correct }} of {{ best.total }}</p>
    </header>

    <div v-if="loading" class="muted">Loading…</div>
    <ComingSoon v-else-if="!quiz" :title="`The quiz for Module ${mod.number} is being written`">
      A few multiple-choice questions with instant feedback will appear here.
    </ComingSoon>

    <template v-else>
      <div class="progress" role="status" aria-live="polite">
        <div class="bar"><span :style="{ width: (answered / quiz.length) * 100 + '%' }" /></div>
        <small>{{ answered }} of {{ quiz.length }} answered · {{ correct }} right</small>
      </div>

      <div class="qs">
        <section
          v-for="(item, qi) in quiz"
          :key="qi"
          class="card q"
          :class="{ right: qi in picked && picked[qi] === item.answer, wrong: qi in picked && picked[qi] !== item.answer }"
        >
          <span class="q-num">Question {{ qi + 1 }} of {{ quiz.length }}</span>
          <p class="q-text" v-html="inline(item.q)" />
          <CodeBlock v-if="item.code" :code="item.code" :lang="item.lang ?? languageOf(mod)" :filename="quizFilename(item)" :kit="quizKit(item)" class="q-code" />

          <div class="options" role="group" :aria-label="`Answers for question ${qi + 1}`">
            <button
              v-for="(oi, pos) in order[qi]"
              :key="oi"
              class="option"
              :class="{
                chosen: picked[qi] === oi,
                correct: qi in picked && oi === item.answer,
                incorrect: picked[qi] === oi && oi !== item.answer,
                faded: qi in picked && oi !== item.answer && picked[qi] !== oi,
              }"
              :disabled="qi in picked"
              :aria-pressed="picked[qi] === oi"
              @click="pick(qi, oi)"
            >
              <span class="letter">{{ LETTERS[pos] }}</span>
              <span class="opt-text" :class="{ mono: item.mono ?? item.runs }" v-html="inline(item.options[oi])" />
              <AppIcon v-if="qi in picked && oi === item.answer" name="check" :size="18" :stroke-width="3" class="mark" />
              <AppIcon v-else-if="picked[qi] === oi" name="x" :size="18" :stroke-width="3" class="mark" />
            </button>
          </div>

          <div v-if="qi in picked" class="why" :class="picked[qi] === item.answer ? 'ok' : 'no'">
            <strong>{{ picked[qi] === item.answer ? 'Correct!' : 'Not quite.' }}</strong>
            <p v-html="inline(item.why)" />
            <RouterLink
              v-if="picked[qi] !== item.answer && item.topic && topicTitle(item.topic)"
              :to="`/learn/${mod.slug}/${item.topic}`"
              class="review"
            >
              <AppIcon name="book" :size="14" /> Read again: {{ topicTitle(item.topic) }}
            </RouterLink>
          </div>
        </section>
      </div>

      <div v-if="finished" class="result card" :class="{ pass: percent >= PASS * 100 }">
        <div class="score-ring" :style="{ '--p': percent }"><span>{{ correct }}/{{ quiz.length }}</span></div>
        <div class="result-text">
          <strong>{{ percent >= PASS * 100 ? 'Passed' : 'Not passed yet' }} · {{ percent }}%</strong>
          <p>{{ message }}</p>
          <p v-if="justPassed" class="muted small"><AppIcon name="check-circle" :size="14" /> This quiz is now marked as done.</p>
        </div>
        <button class="btn" @click="tryAgain"><AppIcon name="refresh" :size="16" /> Try again</button>
      </div>
    </template>

    <LessonFooter :lesson-id="lessonId" :can-complete="!!quiz" />
  </article>
</template>

<style scoped>
.head { display: grid; gap: 12px; margin-bottom: 24px; }
h1 { font-size: clamp(28px, 4vw, 36px); font-weight: 750; letter-spacing: -0.02em; }
.lead { font-size: 16.5px; }
.best { display: inline-flex; align-items: center; gap: 6px; justify-self: start; padding: 4px 12px; border-radius: 999px; background: var(--brand-soft); color: var(--brand-text); font-size: 13.5px; font-weight: 600; }

.progress { position: sticky; top: var(--topbar-h); z-index: 2; display: grid; gap: 6px; padding: 10px 0 14px; background: var(--bg); }
.bar { height: 6px; border-radius: 999px; background: var(--surface-2); overflow: hidden; }
.bar span { display: block; height: 100%; background: var(--brand); border-radius: inherit; transition: width 0.3s; }
.progress small { color: var(--text-3); font-size: 13px; }

.qs { display: grid; gap: 16px; }
.q { padding: 22px 24px; display: grid; gap: 14px; border-left: 4px solid var(--border-strong); transition: border-color 0.2s; }
.q.right { border-left-color: var(--done); }
.q.wrong { border-left-color: var(--advanced); }
.q-num { font-size: 12.5px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--text-3); }
.q-text { font-size: 18px; font-weight: 600; line-height: 1.5; }
.q-code { margin: 2px 0; }

.options { display: grid; gap: 8px; }
.option {
  display: flex;
  align-items: center;
  gap: 12px;
  width: 100%;
  padding: 11px 14px;
  border-radius: var(--radius-sm);
  border: 1.5px solid var(--border);
  background: var(--surface);
  color: var(--text);
  font: inherit;
  font-size: 16px;
  text-align: left;
  cursor: pointer;
  transition: border-color 0.15s, background 0.15s, opacity 0.2s;
}
.option:not(:disabled):hover { border-color: var(--brand); background: var(--brand-soft); }
.option:disabled { cursor: default; }
.letter {
  flex: none;
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  border-radius: 8px;
  background: var(--surface-2);
  font-size: 13px;
  font-weight: 700;
  color: var(--text-2);
}
.opt-text { flex: 1; white-space: pre-wrap; }
.opt-text.mono { font-family: var(--mono); font-size: 14.5px; }
.mark { flex: none; }
.option.correct { border-color: var(--done); background: color-mix(in srgb, var(--done) 12%, var(--surface)); }
.option.correct .letter { background: var(--done); color: #fff; }
.option.correct .mark { color: var(--done); }
.option.incorrect { border-color: var(--advanced); background: var(--advanced-soft); }
.option.incorrect .letter { background: var(--advanced); color: #fff; }
.option.incorrect .mark { color: var(--advanced); }
.option.faded { opacity: 0.55; }

.why { display: grid; gap: 6px; justify-items: start; padding: 14px 16px; border-radius: var(--radius-sm); border: 1px solid var(--why-border); background: var(--why-soft); }
.why strong { font-size: 13px; letter-spacing: 0.04em; text-transform: uppercase; }
.why.ok strong { color: var(--done); }
.why.no strong { color: var(--advanced); }
.review { display: inline-flex; align-items: center; gap: 6px; margin-top: 2px; font-size: 14.5px; font-weight: 600; }

.result { display: flex; align-items: center; gap: 18px; margin-top: 20px; padding: 20px 22px; border-left: 4px solid var(--advanced); }
.result.pass { border-left-color: var(--done); }
.result-text { flex: 1; display: grid; gap: 4px; }
.result-text strong { font-size: 17px; }
.small { font-size: 14px; display: inline-flex; align-items: center; gap: 6px; }
.score-ring {
  flex: none;
  display: grid;
  place-items: center;
  width: 72px;
  height: 72px;
  border-radius: 50%;
  background: conic-gradient(var(--done) calc(var(--p) * 1%), var(--surface-2) 0);
}
.result:not(.pass) .score-ring { background: conic-gradient(var(--advanced) calc(var(--p) * 1%), var(--surface-2) 0); }
.score-ring span { display: grid; place-items: center; width: 56px; height: 56px; border-radius: 50%; background: var(--surface); font-weight: 750; font-size: 16px; }
@media (max-width: 560px) { .result { flex-wrap: wrap; } }
</style>
