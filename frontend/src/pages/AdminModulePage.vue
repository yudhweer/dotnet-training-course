<script setup>
// The trainer's lesson editor for one module. It edits the module's file in content/modules
// through the course server, which checks it, saves it and updates the site straight away.
import { ref, reactive, computed, watch, onMounted, onBeforeUnmount, toRaw } from 'vue'
import { useRoute, onBeforeRouteLeave } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import FieldText from '@/components/admin/FieldText.vue'
import FieldLines from '@/components/admin/FieldLines.vue'
import FieldCheck from '@/components/admin/FieldCheck.vue'
import CheckButton from '@/components/admin/CheckButton.vue'
import { api } from '@/services/api'
import { auth, isAdmin } from '@/stores/auth'
import { getModule, getCourse, forgetModuleContent, pad, languageOf } from '@/stores/course'

const route = useRoute()
const slug = computed(() => route.params.module)
const mod = computed(() => getModule(slug.value))

const content = ref(null) // the module file, as it's being edited
const version = ref(null) // which version of the file we started from
const savedJson = ref('')
const loadError = ref('')
const saving = ref(false)
const message = ref(null) // { ok, text, conflict? }
const problems = ref([])
const tab = ref('topics')
const open = reactive(new Set()) // which topics and quiz questions are expanded

// ── Keeping the file tidy ──
// Fields are written in this order. A lesson you didn't change keeps its order, so saving
// one typo fix doesn't reshuffle the rest of the file.
const ORDER = {
  module: ['goals', 'topics', 'practice', 'selfCheck', 'quiz'],
  topic: ['slug', 'what', 'analogy', 'filename', 'lang', 'args', 'code', 'steps', 'output', 'screen', 'anyOrder', 'packages', 'codeNote', 'allowWarnings', 'fragment', 'runCommand', 'why'],
  practice: ['title', 'task', 'steps', 'starter', 'expected', 'hint', 'solution', 'output', 'screen', 'anyOrder', 'packages', 'filename', 'fragment', 'runCommand'],
  selfCheck: ['q', 'a', 'interview'],
  quiz: ['q', 'code', 'lang', 'options', 'answer', 'runs', 'fails', 'fragment', 'mono', 'why', 'topic'],
}
const loadedKeys = new WeakMap()
const keysOf = (o) => Object.keys(o).join(',')

function ordered(obj, order) {
  const raw = toRaw(obj)
  if (loadedKeys.get(raw) === keysOf(raw)) return { ...raw }
  const out = {}
  for (const k of order) if (k in raw) out[k] = raw[k]
  for (const k of Object.keys(raw)) if (!(k in out)) out[k] = raw[k]
  return out
}

function toFile(c) {
  const raw = toRaw(c)
  return ordered(
    {
      ...raw,
      topics: raw.topics.map((t) => ordered(t, ORDER.topic)),
      practice: ordered(raw.practice, ORDER.practice),
      selfCheck: raw.selfCheck.map((s) => ordered(s, ORDER.selfCheck)),
      ...(raw.quiz ? { quiz: raw.quiz.map((q) => ordered(q, ORDER.quiz)) } : {}),
    },
    ORDER.module,
  )
}

// Same content = same text, whatever order the fields were added in.
const stable = (value) =>
  JSON.stringify(value, (_, v) => (v && typeof v === 'object' && !Array.isArray(v) ? Object.fromEntries(Object.keys(v).sort().map((k) => [k, v[k]])) : v))

const dirty = computed(() => content.value !== null && stable(content.value) !== savedJson.value)

// ── Loading and saving ──
async function load() {
  loadError.value = ''
  message.value = null
  problems.value = []
  try {
    const data = await api(`/api/admin/modules/${slug.value}`)
    if (!data.content) {
      loadError.value = "This module hasn't been written yet, so there's nothing to edit."
      content.value = null
      return
    }
    const c = data.content
    for (const o of [...c.topics, c.practice, ...c.selfCheck, ...(c.quiz ?? [])]) loadedKeys.set(o, keysOf(o))
    content.value = c
    version.value = data.version
    savedJson.value = stable(c)
  } catch (err) {
    loadError.value = err.message
  }
}

async function save() {
  if (saving.value || !dirty.value) return
  saving.value = true
  message.value = null
  problems.value = []
  try {
    await api(`/api/admin/modules/${slug.value}`, { method: 'PUT', body: { version: version.value, content: toFile(content.value) } })
    forgetModuleContent(slug.value)
    await load() // read back exactly what was saved
    message.value = { ok: true, text: 'Saved. Learners see the change the next time they open the lesson.' }
  } catch (err) {
    message.value = { ok: false, text: err.message, conflict: err.status === 409 }
    problems.value = err.details ?? []
  } finally {
    saving.value = false
  }
}

function reload() {
  if (dirty.value && !confirm('Throw away your unsaved changes and load the file again?')) return
  open.clear()
  load()
}

// Load when the admin is known, and again when you switch to another module.
// (Two separate sources, so the page only reloads when one of them really changes.)
watch(
  [isAdmin, slug],
  ([admin]) => {
    content.value = null
    open.clear()
    if (admin) load()
  },
  { immediate: true },
)

// ── Don't lose work ──
onBeforeRouteLeave(() => !dirty.value || confirm('You have unsaved changes. Leave without saving?'))
const beforeUnload = (e) => {
  if (dirty.value) e.preventDefault()
}
const ctrlS = (e) => {
  if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 's' && content.value) {
    e.preventDefault()
    save()
  }
}
onMounted(() => {
  window.addEventListener('beforeunload', beforeUnload)
  window.addEventListener('keydown', ctrlS, true)
})
onBeforeUnmount(() => {
  window.removeEventListener('beforeunload', beforeUnload)
  window.removeEventListener('keydown', ctrlS, true)
})

// ── Small helpers for the lists ──
const toggle = (key) => (open.has(key) ? open.delete(key) : open.add(key))
const topicTitle = (s) => mod.value?.topics.find((t) => t.slug === s)?.title ?? s
// The course's language (C# or SQL) is the default for every example; a topic can say otherwise with lang.
const courseLang = computed(() => languageOf(mod.value))
// A web course (Web API): examples also have requests.http and appsettings.json.
const isWeb = computed(() => getCourse(mod.value?.course)?.web === true)
// A self-hosted course (like SignalR): its programs talk to their own app, so there are no requests to send.
const sendsRequests = computed(() => isWeb.value && getCourse(mod.value?.course)?.selfHosted !== true)
const langOf = (t) => t.lang ?? courseLang.value
const canCheck = (t) => (langOf(t) === 'csharp' || langOf(t) === 'sql') && !t.fragment

function move(list, i, step) {
  const j = i + step
  if (j < 0 || j >= list.length) return
  const [item] = list.splice(i, 1)
  list.splice(j, 0, item)
}

function setOptional(target, field, value) {
  if (value === '' || value == null) delete target[field]
  else target[field] = value
}

function addSelfCheck() {
  content.value.selfCheck.push({ q: '', a: '' })
}

function addQuestion() {
  const list = (content.value.quiz ??= [])
  list.push({ q: '', options: ['', '', ''], answer: 0, why: '' })
  open.add(`quiz-${list.length - 1}`)
}

function removeQuestion(i) {
  if (!confirm(`Delete question ${i + 1}?`)) return
  content.value.quiz.splice(i, 1)
  open.clear()
}

function removeOption(q, i) {
  q.options.splice(i, 1)
  if (q.answer > i) q.answer--
  else if (q.answer === i) q.answer = 0
}

function setQuizCode(q, on) {
  if (on) q.code = ['']
  else ['code', 'runs', 'fails', 'fragment'].forEach((k) => delete q[k])
}

// What "Check" sends to the server for each kind of example.
const topicExample = (t) => () => ({
  lang: langOf(t),
  course: mod.value?.course,
  steps: t.steps ?? null,
  code: t.code ?? null,
  output: t.output ?? null,
  args: t.args ?? null,
  packages: t.packages ?? null,
  anyOrder: t.anyOrder ?? null,
  allowWarnings: t.allowWarnings ?? null,
  shared: t.shared ?? null,
  requests: t.requests ?? null,
  appsettings: t.appsettings ?? null,
})
const practiceExample = () => {
  const p = content.value.practice
  return {
    lang: courseLang.value,
    course: mod.value?.course,
    code: p.solution,
    output: p.output ?? null,
    packages: p.packages ?? null,
    anyOrder: p.anyOrder ?? null,
    shared: p.shared ?? null,
    requests: p.requests ?? null,
    appsettings: p.appsettings ?? null,
  }
}
const quizExample = (q) => () => ({
  lang: courseLang.value,
  course: mod.value?.course,
  values: courseLang.value === 'sql',
  code: q.code,
  output: q.runs ? (q.options[q.answer] ?? '').split('\n') : null,
  expectFailure: q.fails ?? null,
  shared: q.shared ?? null,
  requests: q.requests ?? null,
  status: q.status ?? null,
  body: q.body ?? null,
})

const tabs = computed(() => [
  { id: 'goals', label: 'Goals', count: content.value?.goals.length },
  { id: 'topics', label: 'Topics', count: content.value?.topics.length },
  { id: 'practice', label: 'Practice' },
  { id: 'self-check', label: 'Self-check', count: content.value?.selfCheck.length },
  { id: 'quiz', label: 'Quiz', count: content.value?.quiz?.length ?? 0 },
])
</script>

<template>
  <article class="page wide editor-page">
    <div v-if="!auth.ready" class="muted">Loading…</div>
    <div v-else-if="!isAdmin" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>This page is for the course admin.</strong>
        <p><RouterLink :to="{ path: '/account', query: { next: route.fullPath } }">Sign in</RouterLink> with the admin account.</p>
      </div>
    </div>

    <template v-else>
      <header class="edit-bar">
        <div class="title">
          <div class="eyebrow"><AppIcon name="pencil" :size="14" /> Edit lessons</div>
          <h1 v-if="mod">Module {{ pad(mod.number) }}: {{ mod.title }}</h1>
        </div>
        <div class="bar-actions">
          <span v-if="content" class="state" :class="{ unsaved: dirty }">
            {{ saving ? 'Saving…' : dirty ? 'Unsaved changes' : 'All changes saved' }}
          </span>
          <RouterLink v-if="mod" :to="`/learn/${mod.slug}`" class="btn sm ghost"><AppIcon name="eye" :size="15" /> View lessons</RouterLink>
          <button class="btn sm primary" :disabled="!dirty || saving" title="Save (Ctrl+S)" @click="save">
            <AppIcon name="save" :size="15" /> Save
          </button>
        </div>
      </header>

      <p v-if="loadError" class="msg bad">{{ loadError }}</p>
      <div v-if="message" class="msg" :class="message.ok ? 'good' : 'bad'" role="status">
        <strong><AppIcon :name="message.ok ? 'check-circle' : 'info'" :size="15" /> {{ message.text }}</strong>
        <ul v-if="problems.length">
          <li v-for="p in problems" :key="p">{{ p }}</li>
        </ul>
        <button v-if="message.conflict" class="btn sm" @click="reload"><AppIcon name="refresh" :size="14" /> Load the file again</button>
      </div>

      <template v-if="content">
        <nav class="tabs" role="tablist">
          <button v-for="t in tabs" :key="t.id" role="tab" :aria-selected="tab === t.id" :class="{ on: tab === t.id }" @click="tab = t.id">
            {{ t.label }}<span v-if="t.count != null" class="count">{{ t.count }}</span>
          </button>
        </nav>
        <p class="format-tip muted">
          In text you can write <code>`code`</code> and <code>**bold**</code>. A blank line starts a new paragraph.
        </p>

        <!-- Goals -->
        <section v-if="tab === 'goals'" class="card pane">
          <FieldLines :target="content" field="goals" label="Learning goals" hint="One goal per line. Each one starts with “By the end you can…”" :rows="4" />
        </section>

        <!-- Topics -->
        <section v-else-if="tab === 'topics'" class="stack">
          <div v-for="(t, i) in content.topics" :key="t.slug" class="card item" :class="{ expanded: open.has(t.slug) }">
            <button class="item-head" :aria-expanded="open.has(t.slug)" @click="toggle(t.slug)">
              <span class="num">{{ i + 1 }}</span>
              <span class="item-title">{{ topicTitle(t.slug) }}</span>
              <span v-if="t.code" class="badge">example</span>
              <span v-if="t.output" class="badge">output</span>
              <AppIcon name="chevron-down" :size="18" class="chev" />
            </button>
            <div v-if="open.has(t.slug)" class="item-body">
              <FieldText :target="t" field="what" label="What it is" multiline :rows="5" hint="2–3 short sentences in plain English." />
              <FieldText :target="t" field="analogy" label="Real-life comparison" multiline :rows="2" />
              <FieldLines :target="t" field="code" label="Tiny example" code :language="langOf(t)" optional hint="3–8 lines with a short comment on each. Leave it empty if code doesn't help." />
              <p v-if="t.steps" class="muted small">This example has {{ t.steps.length }} steps in several query windows. Edit them in the module's JSON file.</p>
              <template v-if="t.code">
                <FieldLines
                  :target="t" field="output" label="What it prints" optional
                  hint="Leave empty if it isn't a whole program. Write what the learner types in double braces: Your name? {{Asha}}"
                />
                <CheckButton v-if="canCheck(t) && (t.code || t.steps)" :example="topicExample(t)" @use-output="(lines) => (t.output = lines)" />
              </template>
              <FieldText :target="t" field="codeNote" label="Note under the example" multiline optional :rows="2" />
              <FieldText :target="t" field="why" label="Why it matters" multiline :rows="2" />
              <details class="more">
                <summary>More settings</summary>
                <div class="more-grid">
                  <label class="field">
                    <span class="label">Kind of code</span>
                    <select :value="t.lang ?? ''" @change="setOptional(t, 'lang', $event.target.value)">
                      <option value="">{{ courseLang === 'sql' ? 'SQL query' : 'C# program' }}</option>
                      <option v-if="courseLang === 'sql'" value="csharp">C# program</option>
                      <option value="shellscript">Terminal commands</option>
                      <option value="text">Plain text</option>
                    </select>
                  </label>
                  <FieldText :target="t" field="filename" label="Tab name" optional hint="Shown above the code. Default: Program.cs for C#, Terminal for commands" />
                  <FieldLines :target="t" field="args" label="Command line words" optional :rows="2" hint="One per line. Run shows dotnet run -- with these." />
                  <FieldLines :target="t" field="packages" label="NuGet libraries" optional :rows="2" hint="One per line, like Humanizer.Core@3.0.10" />
                  <FieldLines v-if="sendsRequests" :target="t" field="requests" label="requests.http" optional :rows="6" hint="Sent to the app when it runs. Use http://localhost:5000, and ### between requests." />
                  <FieldLines v-if="isWeb" :target="t" field="appsettings" label="appsettings.json" optional :rows="4" hint="Default: the file of a new Web API project." />
                </div>
                <div class="checks">
                  <FieldCheck :target="t" field="anyOrder" label="Lines can print in any order" hint="For examples with threads." />
                  <FieldCheck :target="t" field="allowWarnings" label="Allow build warnings" />
                  <FieldCheck :target="t" field="fragment" label="Not a whole program" hint="A piece of code that isn't run or checked." />
                  <FieldText v-if="t.fragment" :target="t" field="runCommand" label="Command shown in the terminal" optional hint="Like dotnet test. Default: dotnet run." />
                </div>
              </details>
            </div>
          </div>
        </section>

        <!-- Practice -->
        <section v-else-if="tab === 'practice'" class="card pane">
          <FieldText :target="content.practice" field="title" label="Exercise title" />
          <FieldText :target="content.practice" field="task" label="The task" multiline :rows="4" />
          <FieldLines :target="content.practice" field="steps" label="Steps" hint="One step per line. Learners tick them off." />
          <FieldLines :target="content.practice" field="expected" label="What the result should look like" optional :rows="3" />
          <FieldText :target="content.practice" field="hint" label="Hint" multiline :rows="3" />
          <FieldLines :target="content.practice" field="solution" label="Solution" code :language="courseLang" />
          <FieldLines :target="content.practice" field="output" label="What the solution prints" optional hint="Write what the learner types in double braces: {{Asha}}" />
          <CheckButton v-if="!content.practice.fragment" :example="practiceExample" label="Check the solution" @use-output="(lines) => (content.practice.output = lines)" />
          <details class="more">
            <summary>More settings</summary>
            <div class="more-grid">
              <FieldLines :target="content.practice" field="starter" label="Starting code" code :language="courseLang" optional hint="What the editor shows first. Default: an empty program." />
              <FieldLines :target="content.practice" field="packages" label="NuGet libraries" optional :rows="2" hint="One per line, like Humanizer.Core@3.0.10" />
              <FieldLines v-if="sendsRequests" :target="content.practice" field="requests" label="requests.http" optional :rows="6" hint="Sent to the learner's app and the solution when they run." />
              <FieldLines v-if="isWeb" :target="content.practice" field="appsettings" label="appsettings.json" optional :rows="4" />
              <FieldText :target="content.practice" field="filename" label="File name" optional hint="The file the learner writes. Default: Program.cs." />
              <FieldText v-if="content.practice.fragment" :target="content.practice" field="runCommand" label="Command shown in the terminal" optional hint="Like dotnet test. Default: dotnet run." />
            </div>
            <div class="checks">
              <FieldCheck :target="content.practice" field="anyOrder" label="Lines can print in any order" />
              <FieldCheck :target="content.practice" field="fragment" label="Can't run on this site" hint="Like a test class: shown with its recorded output, never built." />
            </div>
          </details>
        </section>

        <!-- Self-check -->
        <section v-else-if="tab === 'self-check'" class="stack">
          <div v-for="(s, i) in content.selfCheck" :key="i" class="card pane">
            <div class="pane-head">
              <strong>Question {{ i + 1 }}</strong>
              <div class="order">
                <button class="btn sm ghost" title="Move up" :disabled="i === 0" @click="move(content.selfCheck, i, -1)"><AppIcon name="arrow-up" :size="15" /></button>
                <button class="btn sm ghost" title="Move down" :disabled="i === content.selfCheck.length - 1" @click="move(content.selfCheck, i, 1)"><AppIcon name="arrow-down" :size="15" /></button>
                <button class="btn sm ghost danger" title="Delete" @click="content.selfCheck.splice(i, 1)"><AppIcon name="trash" :size="15" /></button>
              </div>
            </div>
            <FieldText :target="s" field="q" label="Question" />
            <FieldText :target="s" field="a" label="Answer" multiline :rows="3" />
            <FieldCheck :target="s" field="interview" label="Interview question" hint="Shows an “Interview question” label." />
          </div>
          <button class="btn add" @click="addSelfCheck"><AppIcon name="plus" :size="16" /> Add a question</button>
        </section>

        <!-- Quiz -->
        <section v-else-if="tab === 'quiz'" class="stack">
          <p class="muted">Options are shuffled for learners, so never write “all of the above”. 80% or more passes.</p>
          <div v-for="(q, i) in content.quiz ?? []" :key="i" class="card item" :class="{ expanded: open.has(`quiz-${i}`) }">
            <button class="item-head" :aria-expanded="open.has(`quiz-${i}`)" @click="toggle(`quiz-${i}`)">
              <span class="num">{{ i + 1 }}</span>
              <span class="item-title">{{ q.q || 'New question' }}</span>
              <span v-if="q.code" class="badge">code</span>
              <AppIcon name="chevron-down" :size="18" class="chev" />
            </button>
            <div v-if="open.has(`quiz-${i}`)" class="item-body">
              <FieldText :target="q" field="q" label="Question" multiline :rows="2" />
              <FieldLines v-if="q.code" :target="q" field="code" label="Code shown with the question" code :language="courseLang" />
              <div>
                <button class="btn sm ghost" @click="setQuizCode(q, !q.code)">
                  <AppIcon :name="q.code ? 'trash' : 'plus'" :size="14" /> {{ q.code ? 'Remove the code' : 'Add code to this question' }}
                </button>
              </div>
              <div class="field">
                <span class="label">Options <span class="opt">(pick the right one)</span></span>
                <div v-for="(_, j) in q.options" :key="j" class="option" :class="{ right: q.answer === j }">
                  <input v-model="q.answer" type="radio" :name="`answer-${i}`" :value="j" :aria-label="`Option ${j + 1} is the right answer`" />
                  <textarea v-model="q.options[j]" :rows="Math.max(1, q.options[j].split('\n').length)" :class="{ mono: q.mono || q.runs }" />
                  <button class="btn sm ghost" title="Remove this option" :disabled="q.options.length <= 3" @click="removeOption(q, j)">
                    <AppIcon name="x" :size="14" />
                  </button>
                </div>
                <div>
                  <button class="btn sm ghost" :disabled="q.options.length >= 5" @click="q.options.push('')"><AppIcon name="plus" :size="14" /> Add an option</button>
                </div>
                <span class="hint">3 to 5 options. The green one is the right answer.</span>
              </div>
              <FieldText :target="q" field="why" label="Why (shown after answering)" multiline :rows="2" />
              <label class="field">
                <span class="label">Topic to read again <span class="opt">(optional)</span></span>
                <select :value="q.topic ?? ''" @change="setOptional(q, 'topic', $event.target.value)">
                  <option value="">None</option>
                  <option v-for="t in content.topics" :key="t.slug" :value="t.slug">{{ topicTitle(t.slug) }}</option>
                </select>
              </label>
              <div class="checks">
                <FieldCheck v-if="q.code" :target="q" field="runs" label="The right option is what the code prints" hint="Checked by really running the code." />
                <FieldCheck v-if="q.code" :target="q" field="fails" label="The code doesn't build or stops with an error" />
                <FieldCheck v-if="q.code" :target="q" field="fragment" label="Not a whole program" />
                <FieldCheck :target="q" field="mono" label="Show options as code" />
                <FieldCheck v-if="q.code && sendsRequests" :target="q" field="status" label="The right option is the status of each response" hint="Like 404 Not Found. Needs requests and the runs box." />
                <FieldCheck v-if="q.code && sendsRequests" :target="q" field="body" label="The right option is the body of each response" hint="One after another, like 1 then 2. Needs requests and the runs box." />
              </div>
              <FieldLines v-if="q.code && sendsRequests" :target="q" field="requests" label="requests.http" optional :rows="4" />
              <CheckButton
                v-if="q.code && !q.fragment"
                :example="quizExample(q)"
                label="Check the code"
                @use-output="(lines) => (q.options[q.answer] = lines.join('\n'))"
              />
              <div class="order">
                <button class="btn sm ghost" :disabled="i === 0" @click="move(content.quiz, i, -1); open.clear()"><AppIcon name="arrow-up" :size="15" /> Move up</button>
                <button class="btn sm ghost" :disabled="i === content.quiz.length - 1" @click="move(content.quiz, i, 1); open.clear()"><AppIcon name="arrow-down" :size="15" /> Move down</button>
                <button class="btn sm ghost danger" @click="removeQuestion(i)"><AppIcon name="trash" :size="15" /> Delete question</button>
              </div>
            </div>
          </div>
          <button class="btn add" :disabled="(content.quiz?.length ?? 0) >= 8" @click="addQuestion"><AppIcon name="plus" :size="16" /> Add a question</button>
        </section>
      </template>
    </template>
  </article>
</template>

<style scoped>
.notice { display: flex; gap: 14px; padding: 22px; color: var(--text-2); }
.notice strong { color: var(--text); }
.notice p { margin: 6px 0 0; }

.edit-bar {
  position: sticky;
  top: var(--topbar-h, 56px);
  z-index: 20;
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 12px;
  padding: 14px 0;
  margin-bottom: 14px;
  background: var(--bg);
  border-bottom: 1px solid var(--border);
}
.edit-bar h1 { margin: 4px 0 0; font-family: var(--font-display); font-size: 26px; }
.bar-actions { display: flex; align-items: center; gap: 8px; margin-left: auto; }
.state { font-size: 13.5px; color: var(--done); font-weight: 600; }
.state.unsaved { color: var(--intermediate); }

.msg { padding: 12px 14px; border-radius: var(--radius-sm); font-size: 14.5px; margin: 0 0 14px; }
.msg strong { display: flex; align-items: center; gap: 7px; }
.msg ul { margin: 8px 0; padding-left: 22px; }
.msg.good { background: var(--beginner-soft); color: var(--beginner); }
.msg.bad { background: var(--advanced-soft); color: var(--advanced); }

.tabs { display: flex; flex-wrap: wrap; gap: 4px; padding: 4px; border-radius: 12px; background: var(--surface-2); width: fit-content; }
.tabs button { display: inline-flex; align-items: center; gap: 7px; height: 36px; padding: 0 14px; border: 0; border-radius: 8px; background: transparent; color: var(--text-2); font: inherit; font-weight: 600; cursor: pointer; }
.tabs button.on { background: var(--surface); color: var(--text); box-shadow: var(--shadow-sm); }
.count { padding: 0 7px; border-radius: 999px; background: var(--surface-3); font-size: 12px; }
.format-tip { font-size: 13px; margin: 10px 0 18px; }

.stack { display: grid; gap: 10px; }
.pane { display: grid; gap: 18px; padding: 22px; }
.pane-head { display: flex; align-items: center; justify-content: space-between; }
.item { padding: 0; overflow: hidden; }
.item.expanded { border-color: var(--brand); }
.item-head { display: flex; align-items: center; gap: 12px; width: 100%; padding: 14px 18px; border: 0; background: transparent; color: var(--text); font: inherit; text-align: left; cursor: pointer; }
.item-head:hover { background: var(--surface-2); }
.num { display: grid; place-items: center; min-width: 26px; height: 26px; border-radius: 7px; background: var(--brand-soft); color: var(--brand-text); font-family: var(--mono); font-size: 13px; font-weight: 700; }
.item-title { flex: 1; font-weight: 600; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.chev { color: var(--text-3); transition: transform 0.15s; }
.expanded .chev { transform: rotate(180deg); }
.item-body { display: grid; gap: 18px; padding: 6px 18px 20px; border-top: 1px solid var(--border); padding-top: 18px; }

.more { border-top: 1px dashed var(--border); padding-top: 12px; }
.more summary { cursor: pointer; font-weight: 600; font-size: 14px; color: var(--text-2); }
.more-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 16px; margin: 14px 0; }
.checks { display: grid; gap: 10px; }
@media (max-width: 860px) { .more-grid { grid-template-columns: 1fr; } }

.option { display: grid; grid-template-columns: auto 1fr auto; align-items: start; gap: 10px; padding: 6px 8px; border-radius: var(--radius-sm); border: 1px solid transparent; }
.option.right { border-color: var(--done); background: var(--beginner-soft); }
.option input[type='radio'] { margin-top: 12px; width: 17px; height: 17px; accent-color: var(--done); }
.option textarea { resize: vertical; }
.order { display: flex; flex-wrap: wrap; gap: 6px; }
.danger { color: var(--advanced); }
.add { justify-self: start; }
</style>
