<script setup>
import { ref, computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import CodeBlock from '@/components/CodeBlock.vue'
import BrowserScreen from '@/components/BrowserScreen.vue'
import RunLocallyTip from '@/components/RunLocallyTip.vue'
import EditorPanel from '@/components/EditorPanel.vue'
import SqlEditorPanel from '@/components/SqlEditorPanel.vue'
import SqlBlock from '@/components/SqlBlock.vue'
import SqlResults from '@/components/SqlResults.vue'
import SqlRunTip from '@/components/SqlRunTip.vue'
import ComingSoon from '@/components/ComingSoon.vue'
import LessonFooter from '@/components/LessonFooter.vue'
import NotFoundPage from './NotFoundPage.vue'
import { getModule, getCourse, loadModuleContent, languageOf } from '@/stores/course'
import { courseKit } from '@/lib/courseKit'
import { rememberLesson } from '@/stores/progress'
import { inline, paragraphs, splitTyped, codeText } from '@/lib/format'
import { toProjectName } from '@/lib/project'

const route = useRoute()
const mod = getModule(route.params.module)
const isSql = languageOf(mod) === 'sql'
// The course's libraries and shared files (like Shop.cs) that the practice code is built with.
const kit = computed(() => (isSql || !practice.value ? null : courseKit(getCourse(mod?.course), practice.value.shared, practice.value)))
const practice = ref(null)
const loading = ref(true)
const showHint = ref(false)
const showSolution = ref(false)
const ticked = ref(new Set())

if (mod) {
  rememberLesson(route.path)
  loadModuleContent(mod).then((c) => ((practice.value = c?.practice ?? null), (loading.value = false)))
}

// Where the learner's code starts: the starter code if the exercise has one.
const starter = computed(() =>
  practice.value?.starter
    ? codeText(practice.value.starter)
    : isSql
      ? `-- ${practice.value?.title}\n-- Follow the steps above. Your query is saved in this browser as you type.\n\n`
      : `// ${practice.value?.title}\n// Follow the steps above. Your code is saved in this browser as you type.\n\n`,
)
const projectName = computed(() => toProjectName(practice.value?.title, 'Practice'))

const tick = (i) => (ticked.value.has(i) ? ticked.value.delete(i) : ticked.value.add(i))
</script>

<template>
  <NotFoundPage v-if="!mod" />
  <article v-else class="page">
    <header class="head">
      <div class="eyebrow"><AppIcon name="wrench" :size="15" /> Practice · Module {{ mod.number }}</div>
      <h1>{{ practice?.title ?? `Practice: ${mod.title}` }}</h1>
    </header>

    <div v-if="loading" class="muted">Loading…</div>
    <ComingSoon v-else-if="!practice" :title="`Module ${mod.number} is being written`">
      A small hands-on exercise for this module will appear here.
    </ComingSoon>

    <div v-else class="body">
      <div class="prose">
        <p v-for="(p, i) in paragraphs(practice.task)" :key="i" v-html="inline(p)" />
      </div>

      <section v-if="practice.steps?.length" class="card steps">
        <h2>Your steps</h2>
        <ul>
          <li v-for="(step, i) in practice.steps" :key="i" :class="{ ticked: ticked.has(i) }" @click="tick(i)">
            <span class="box"><AppIcon v-if="ticked.has(i)" name="check" :size="13" :stroke-width="3.5" /></span>
            <span v-html="inline(step)" />
          </li>
        </ul>
        <small class="muted">Tick each step as you finish it.</small>
      </section>

      <section class="part">
        <h2 class="label">Your code</h2>
        <template v-if="isSql">
          <SqlEditorPanel :storage-key="`${mod.slug}/practice`" :initial="starter" />
          <SqlRunTip />
        </template>
        <EditorPanel
          v-else
          :storage-key="`${mod.slug}/practice`"
          :initial="starter"
          :project-name="projectName"
          :packages="practice.packages ?? null"
          :kit="kit"
          :file-name="practice.filename ?? 'Program.cs'"
          :lang="practice.lang ?? 'csharp'"
          :runnable="!practice.fragment"
        />
        <RunLocallyTip v-if="!isSql && !practice.fragment" :packages="practice.packages ?? null" :kit="kit" downloadable />
        <p v-if="practice.fragment && (practice.lang ?? 'csharp') === 'csharp'" class="muted small">This code can't run on this site: build and run it on your own computer, as the module's lessons show.</p>
        <p v-else-if="practice.fragment" class="muted small">This file isn't a program the site can run: save it in your project and use it on your own computer, as the module's lessons show.</p>
      </section>

      <section v-if="practice.expected" class="part">
        <h2 class="label">When it works, you should see something like</h2>
        <div v-if="isSql" class="expected-sql"><SqlResults :lines="practice.expected" note="The result your query should give" /></div>
        <pre v-else class="expected"><template v-for="(line, i) in practice.expected" :key="i"><template v-for="(s, j) in splitTyped(line)" :key="j"><span v-if="s.typed" class="typed">{{ s.text }}</span><template v-else>{{ s.text }}</template></template>
</template></pre>
      </section>

      <section v-if="practice.screen" class="part">
        <h2 class="label">When it works, the page should show something like</h2>
        <BrowserScreen :screen="practice.screen" />
      </section>

      <div class="reveal-row">
        <button v-if="practice.hint" class="btn" @click="showHint = !showHint">
          <AppIcon name="lightbulb" :size="17" /> {{ showHint ? 'Hide hint' : 'Show a hint' }}
        </button>
        <button v-if="practice.solution" class="btn" @click="showSolution = !showSolution">
          <AppIcon name="eye" :size="17" /> {{ showSolution ? 'Hide solution' : 'Show the solution' }}
        </button>
      </div>

      <p v-if="showHint" class="hint" v-html="inline(practice.hint)" />

      <section v-if="showSolution" class="part">
        <h2 class="label">One possible solution</h2>
        <p class="muted small">Try it yourself first. There is more than one right answer.</p>
        <SqlBlock v-if="isSql" :code="practice.solution" :output="practice.output ?? null" filename="solution.sql" />
        <CodeBlock
          v-else
          :code="practice.solution"
          :output="practice.output ?? null"
          :any-order="!!practice.anyOrder"
          :filename="practice.filename ?? 'Program.cs'"
          :lang="practice.lang ?? 'csharp'"
          :editable="!practice.fragment"
          :downloadable="!practice.fragment"
          :runnable="!practice.fragment"
          :fragment="!!practice.fragment"
          :run-command="practice.runCommand ?? null"
          :project-name="projectName + 'Solution'"
          :packages="practice.packages ?? null"
          :kit="kit"
        />
      </section>
    </div>

    <LessonFooter :lesson-id="`${mod.slug}/practice`" :can-complete="!!practice" />
  </article>
</template>

<style scoped>
.head { display: grid; gap: 12px; margin-bottom: 28px; }
h1 { font-size: clamp(28px, 4vw, 36px); font-weight: 750; letter-spacing: -0.02em; }
.body { display: grid; gap: 28px; }
.steps { padding: 22px 24px; display: grid; gap: 12px; }
.steps h2 { font-size: 17px; }
.steps ul { list-style: none; display: grid; gap: 6px; }
.steps li { display: flex; gap: 12px; align-items: flex-start; padding: 8px 10px; border-radius: 8px; cursor: pointer; font-size: 16px; user-select: none; }
.steps li:hover { background: var(--surface-2); }
.steps li.ticked > span:last-child { color: var(--text-3); text-decoration: line-through; }
.box { flex: none; display: grid; place-items: center; width: 20px; height: 20px; margin-top: 3px; border-radius: 6px; border: 1.5px solid var(--border-strong); color: #fff; }
.ticked .box { background: var(--done); border-color: var(--done); }
.part { display: grid; gap: 10px; }
.label { font-size: 13px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--text-2); }
.expected { margin: 0; padding: 14px 16px; border-radius: var(--radius-sm); background: var(--terminal-bg); color: #ccc; font-family: var(--mono); font-size: 14px; white-space: pre-wrap; }
.expected .typed { color: #ffd866; font-weight: 600; }
.expected-sql { border-radius: var(--radius-sm); overflow: hidden; }
.expected-sql :deep(.close) { display: none; }
.reveal-row { display: flex; flex-wrap: wrap; gap: 10px; }
.hint { padding: 14px 18px; border-radius: var(--radius); background: var(--analogy-soft); border: 1px solid var(--analogy-border); font-size: 16px; }
.small { font-size: 14px; }
</style>
