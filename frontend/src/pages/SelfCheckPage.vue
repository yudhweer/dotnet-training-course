<script setup>
import { ref, reactive, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import ComingSoon from '@/components/ComingSoon.vue'
import LessonFooter from '@/components/LessonFooter.vue'
import NotFoundPage from './NotFoundPage.vue'
import { getModule, loadModuleContent } from '@/stores/course'
import { rememberLesson } from '@/stores/progress'
import { inline } from '@/lib/format'

const route = useRoute()
const mod = getModule(route.params.module)
const questions = ref(null)
const loading = ref(true)
const revealed = reactive({})
const verdict = reactive({}) // index → 'got' | 'review'

if (mod) {
  rememberLesson(route.path)
  loadModuleContent(mod).then((c) => ((questions.value = c?.selfCheck ?? null), (loading.value = false)))
}

const answered = computed(() => Object.keys(verdict).length)
const correct = computed(() => Object.values(verdict).filter((v) => v === 'got').length)
const finished = computed(() => questions.value && answered.value === questions.value.length)
function reset() {
  for (const k of Object.keys(revealed)) delete revealed[k]
  for (const k of Object.keys(verdict)) delete verdict[k]
}
</script>

<template>
  <NotFoundPage v-if="!mod" />
  <article v-else class="page">
    <header class="head">
      <div class="eyebrow"><AppIcon name="help" :size="15" /> Self-check · Module {{ mod.number }}</div>
      <h1>Check what you learned</h1>
      <p class="muted lead">Think of your answer first, then reveal it. Be honest with yourself, it's just for you.</p>
    </header>

    <div v-if="loading" class="muted">Loading…</div>
    <ComingSoon v-else-if="!questions" :title="`Module ${mod.number} is being written`">
      Three quick questions with answers will appear here.
    </ComingSoon>

    <div v-else class="qs">
      <section v-for="(item, i) in questions" :key="i" class="card q" :class="verdict[i]">
        <div class="q-top">
          <span class="q-num">Question {{ i + 1 }}</span>
          <span v-if="item.interview" class="badge interview">Interview question</span>
        </div>
        <p class="q-text" v-html="inline(item.q)" />

        <button v-if="!revealed[i]" class="btn sm" @click="revealed[i] = true"><AppIcon name="eye" :size="15" /> Show answer</button>
        <template v-else>
          <div class="answer">
            <strong>Answer</strong>
            <p v-html="inline(item.a)" />
          </div>
          <div class="verdict">
            <span class="muted">Did you get it?</span>
            <button class="btn sm" :class="{ success: verdict[i] === 'got' }" @click="verdict[i] = 'got'"><AppIcon name="check" :size="15" /> Yes</button>
            <button class="btn sm" :class="{ review: verdict[i] === 'review' }" @click="verdict[i] = 'review'"><AppIcon name="refresh" :size="15" /> Not yet</button>
          </div>
        </template>
      </section>

      <div v-if="finished" class="score card">
        <AppIcon :name="correct === questions.length ? 'sparkles' : 'book'" :size="22" />
        <div>
          <strong>You got {{ correct }} of {{ questions.length }}.</strong>
          <p v-if="correct === questions.length">Brilliant! You're ready for the next module.</p>
          <p v-else>Good effort. Re-read the topics for the questions marked “Not yet”, then try again.</p>
        </div>
        <button class="btn sm ghost" @click="reset"><AppIcon name="refresh" :size="15" /> Try again</button>
      </div>
    </div>

    <LessonFooter :lesson-id="`${mod.slug}/self-check`" :can-complete="!!questions" />
  </article>
</template>

<style scoped>
.head { display: grid; gap: 12px; margin-bottom: 28px; }
h1 { font-size: clamp(28px, 4vw, 36px); font-weight: 750; letter-spacing: -0.02em; }
.lead { font-size: 16.5px; }
.qs { display: grid; gap: 16px; }
.q { padding: 22px 24px; display: grid; gap: 14px; justify-items: start; border-left: 4px solid var(--border-strong); transition: border-color 0.2s; }
.q.got { border-left-color: var(--done); }
.q.review { border-left-color: var(--advanced); }
.q-top { display: flex; gap: 10px; align-items: center; }
.q-num { font-size: 12.5px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--text-3); }
.badge.interview { background: var(--analogy-soft); color: var(--analogy); border-color: transparent; }
.q-text { font-size: 18px; font-weight: 600; line-height: 1.5; }
.answer { width: 100%; padding: 14px 16px; border-radius: var(--radius-sm); background: var(--why-soft); border: 1px solid var(--why-border); display: grid; gap: 4px; }
.answer strong { font-size: 12.5px; letter-spacing: 0.06em; text-transform: uppercase; color: var(--why); }
.verdict { display: flex; align-items: center; gap: 8px; font-size: 14px; }
.btn.review { background: var(--advanced-soft); border-color: var(--advanced); color: var(--advanced); }
.score { display: flex; align-items: center; gap: 14px; padding: 18px 20px; background: var(--brand-soft); border-color: transparent; color: var(--brand-text); }
.score div { flex: 1; color: var(--text); }
</style>
