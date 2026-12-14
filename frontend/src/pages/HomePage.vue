<script setup>
import { computed } from 'vue'
import AppIcon from '@/components/AppIcon.vue'
import CodeBlock from '@/components/CodeBlock.vue'
import TopicLesson from '@/components/TopicLesson.vue'
import TagBadge from '@/components/TagBadge.vue'
import SqlBlock from '@/components/SqlBlock.vue'
import { courseState, levelsWithModules, modules, totalDays, isWritten, isFinishWritten, moduleLessons, pad } from '@/stores/course'
import { overall, lastLessonIn, countDone } from '@/stores/progress'
import { downloadPracticeDatabase } from '@/lib/practiceDatabase'

const c = computed(() => courseState.course)
const s = computed(() => c.value.schedule)
const totalTopics = computed(() => modules.value.reduce((n, m) => n + m.topics.length, 0))
const weeks = (days) => Math.round(days / s.value.daysPerWeek)
const hours = (days) => +(days * s.value.hoursPerDay).toFixed(1)
const startLink = computed(() => moduleLessons(modules.value[0])[0].to)
const resume = computed(() => (overall.value.completed > 0 ? lastLessonIn(c.value) : null))
const isSql = computed(() => c.value.language === 'sql')
const firstFinish = computed(() => c.value.finish.items[0]?.slug)
const writtenCount = computed(() => modules.value.filter(isWritten).length)

const hello = ['// Your first C# program', 'Console.WriteLine("Hello! Welcome to C#.");', 'Console.WriteLine("Let\'s build something!");']
const helloOutput = ['Hello! Welcome to C#.', "Let's build something!"]
// The SQL course's first taste. The result was recorded by really running it on ShopDB.
const helloSql = ['-- Your first SQL query', 'SELECT Name, Price', 'FROM Products', 'WHERE Price < 100;']
const helloSqlOutput = ['Name        Price', '----------  -----', 'Notebook    60.00', 'Gel Pen     25.00', 'Pencil Box  90.00']

// The tables in the SQL course's practice database.
const shopTables = [
  ['Categories', 'Kinds of products: Stationery, Electronics, Books, Kitchen, Toys'],
  ['Products', '10 products with a price, how many are in stock, and their category'],
  ['Customers', '8 customers with an email and a city (a few are missing)'],
  ['Orders', '10 orders: who ordered, when, and the status'],
  ['OrderItems', 'What is inside each order: which product, how many, at what price'],
  ['Employees', '8 people who work at the shop, and who their manager is'],
  ['Visits', '20,000 visits to the shop\'s website: a big table for the lessons on speed'],
]

const partIcons = { what: 'book', analogy: 'lightbulb', code: 'code', why: 'target' }
</script>

<template>
  <div class="page wide home">
    <!-- Hero -->
    <section class="hero">
      <div class="hero-text">
        <span class="badge brand"><AppIcon name="graduation" :size="14" /> Complete course · Beginner friendly</span>
        <h1>{{ c.title }}</h1>
        <p class="lead">{{ c.subtitle }}</p>
        <div class="cta">
          <RouterLink v-if="resume" :to="resume" class="btn primary lg">Continue where you left off <AppIcon name="arrow-right" /></RouterLink>
          <RouterLink v-else :to="startLink" class="btn primary lg">Start learning <AppIcon name="arrow-right" /></RouterLink>
          <a href="#modules" class="btn lg">See all modules</a>
        </div>
        <ul class="stats">
          <li><strong>{{ s.length }}</strong><span>{{ s.hoursPerDay }} h a day, {{ s.daysPerWeek }} days a week</span></li>
          <li><strong>{{ modules.length }} modules</strong><span>{{ totalTopics }} short topics</span></li>
          <li><strong>3 levels</strong><span>Beginner → Advanced</span></li>
        </ul>
      </div>
      <div class="hero-demo">
        <SqlBlock v-if="isSql" :code="helloSql" :output="helloSqlOutput" :course="c.slug" />
        <CodeBlock v-else :code="hello" :output="helloOutput" />
        <p class="demo-hint"><AppIcon name="play" :size="12" /> Press <strong>Run</strong> to try it</p>
      </div>
    </section>

    <!-- Who + outcomes -->
    <section class="two-col">
      <div class="card panel">
        <h2><AppIcon name="user" :size="20" /> Who this course is for</h2>
        <p class="muted-text">{{ c.audience.summary }}</p>
        <ul class="ticks">
          <li v-for="p in c.audience.points" :key="p"><AppIcon name="check" :size="16" />{{ p }}</li>
        </ul>
      </div>
      <div class="card panel">
        <h2><AppIcon name="sparkles" :size="20" /> By the end, you'll be able to…</h2>
        <ul class="ticks">
          <li v-for="o in c.outcomes" :key="o"><AppIcon name="check" :size="16" />{{ o }}</li>
        </ul>
      </div>
    </section>

    <!-- Levels -->
    <section>
      <h2 class="section-title">Three levels, one step at a time</h2>
      <div class="levels">
        <RouterLink v-for="(lvl, i) in levelsWithModules" :key="lvl.id" :to="`/learn/${lvl.modules[0].slug}`" class="card level" :class="lvl.id">
          <div class="level-top">
            <span class="badge" :class="lvl.id">Level {{ i + 1 }} · {{ lvl.name }}</span>
            <span class="level-time"><AppIcon name="clock" :size="14" /> ~{{ weeks(lvl.days) }} weeks</span>
          </div>
          <p>{{ lvl.summary }}</p>
          <span class="level-mods">Modules {{ lvl.range }}</span>
        </RouterLink>
      </div>
    </section>

    <!-- Module table -->
    <section id="modules">
      <div class="section-head">
        <h2 class="section-title">All modules</h2>
        <span class="muted">{{ totalDays }} study days · about {{ hours(totalDays) }} hours · {{ writtenCount }} of {{ modules.length }} modules written</span>
      </div>
      <div class="card table-card">
        <table>
          <thead>
            <tr><th>#</th><th>Module</th><th>Level</th><th>Suggested time</th><th>Topics</th><th>Status</th></tr>
          </thead>
          <tbody>
            <tr v-for="m in modules" :key="m.slug">
              <td class="num">{{ pad(m.number) }}</td>
              <td>
                <RouterLink :to="`/learn/${m.slug}`" class="mod-link">{{ m.title }}</RouterLink>
                <TagBadge v-if="m.tag" :tag="m.tag" class="inline-tag" />
              </td>
              <td><span class="badge" :class="m.level">{{ m.level[0].toUpperCase() + m.level.slice(1) }}</span></td>
              <td class="time">{{ m.days }} {{ m.days === 1 ? 'day' : 'days' }} <span class="muted">· {{ hours(m.days) }} h</span></td>
              <td>{{ m.topics.length }}</td>
              <td>
                <span v-if="!isWritten(m)" class="status soon">Coming soon</span>
                <span v-else-if="countDone(moduleLessons(m).map((l) => l.id)) === moduleLessons(m).length" class="status done"><AppIcon name="check" :size="13" /> Completed</span>
                <span v-else class="status ready">Ready</span>
              </td>
            </tr>
            <tr class="finish-row">
              <td class="num"><AppIcon name="flag" :size="15" /></td>
              <td><RouterLink :to="`/finish/${firstFinish}`" class="mod-link">{{ c.finish.title }}: capstone project and next steps</RouterLink></td>
              <td><span class="badge brand">All levels</span></td>
              <td class="time">{{ c.finish.days }} days <span class="muted">· {{ hours(c.finish.days) }} h</span></td>
              <td>{{ c.finish.items.length }}</td>
              <td>
                <span v-if="isFinishWritten(firstFinish)" class="status ready">Ready</span>
                <span v-else class="status soon">Coming soon</span>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <!-- The SQL course's practice database -->
    <section v-if="isSql">
      <div class="section-head">
        <h2 class="section-title">The practice database: ShopDB</h2>
        <button class="btn" @click="downloadPracticeDatabase(c.slug)"><AppIcon name="download" :size="16" /> Download ShopDB.sql</button>
      </div>
      <p class="section-lead">
        Every example runs on the same small online shop, so the results always make sense. Press <strong>Run</strong> on any
        example to try it on a fresh copy here, or download the script and run it once in SSMS to get your own copy.
      </p>
      <div class="db-tables">
        <div v-for="[name, about] in shopTables" :key="name" class="card db-table">
          <AppIcon name="database" :size="18" />
          <div><strong>{{ name }}</strong><small>{{ about }}</small></div>
        </div>
      </div>
    </section>

    <!-- Lesson format -->
    <section>
      <h2 class="section-title">How every lesson works</h2>
      <p class="section-lead">{{ c.lessonFormat.intro }}</p>
      <div class="parts">
        <div v-for="(p, i) in c.lessonFormat.parts" :key="p.key" class="part-chip" :class="p.key">
          <span class="part-num">{{ i + 1 }}</span>
          <AppIcon :name="partIcons[p.key]" :size="18" />
          <div>
            <strong>{{ p.title }}</strong>
            <small>{{ p.text }}</small>
          </div>
        </div>
      </div>
      <div class="preview card">
        <div class="preview-label"><AppIcon name="eye" :size="14" /> Example lesson</div>
        <h3>{{ c.lessonFormat.example.title }}</h3>
        <TopicLesson :topic="c.lessonFormat.example" :show-run-tip="false" />
      </div>
    </section>
  </div>
</template>

<style scoped>
.db-tables { display: grid; grid-template-columns: repeat(auto-fill, minmax(260px, 1fr)); gap: 12px; }
.db-table { display: flex; gap: 12px; align-items: flex-start; padding: 14px 16px; color: var(--brand-text); }
.db-table div { display: grid; gap: 2px; }
.db-table strong { color: var(--text); font-family: var(--mono); font-size: 14.5px; }
.db-table small { color: var(--text-2); font-size: 13.5px; line-height: 1.45; }
.home { display: grid; gap: 64px; }

/* Hero */
.hero { display: grid; grid-template-columns: 1.15fr 1fr; gap: 48px; align-items: center; padding-top: 12px; }
.hero-text { display: grid; gap: 20px; justify-items: start; }
.hero h1 { font-size: clamp(34px, 4.6vw, 52px); font-weight: 800; letter-spacing: -0.03em; line-height: 1.08; }
.lead { font-size: 19px; color: var(--text-2); max-width: 34em; }
.cta { display: flex; flex-wrap: wrap; gap: 12px; }
.stats { list-style: none; display: flex; flex-wrap: wrap; gap: 28px; margin-top: 8px; }
.stats li { display: grid; gap: 2px; padding-left: 14px; border-left: 3px solid var(--brand-soft); }
.stats strong { font-size: 17px; }
.stats span { font-size: 13.5px; color: var(--text-3); }
.hero-demo { display: grid; gap: 10px; }
.demo-hint { display: flex; align-items: center; gap: 6px; justify-content: center; font-size: 13.5px; color: var(--text-3); }

/* Panels */
.two-col { display: grid; grid-template-columns: 1fr 1fr; gap: 20px; }
.panel { padding: 26px; display: grid; gap: 14px; align-content: start; }
.panel h2 { display: flex; align-items: center; gap: 10px; font-size: 20px; }
.panel h2 .icon { color: var(--brand-text); }
.muted-text { color: var(--text-2); }
.ticks { list-style: none; display: grid; gap: 10px; }
.ticks li { display: flex; gap: 10px; align-items: flex-start; color: var(--text); }
.ticks .icon { margin-top: 4px; color: var(--done); }

.section-title { font-size: 26px; font-weight: 750; letter-spacing: -0.02em; margin-bottom: 18px; }
.section-head { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 8px 20px; margin-bottom: 18px; }
.section-head .section-title { margin: 0; }
.section-head .muted { font-size: 14px; }
.section-lead { color: var(--text-2); margin: -8px 0 20px; font-size: 17px; }

/* Levels */
.levels { display: grid; grid-template-columns: repeat(3, 1fr); gap: 18px; }
.level {
  position: relative;
  display: grid;
  gap: 14px;
  align-content: start;
  padding: 22px;
  color: var(--text);
  text-decoration: none !important;
  overflow: hidden;
  transition: transform 0.15s, box-shadow 0.15s, border-color 0.15s;
}
.level::before { content: ''; position: absolute; inset: 0 0 auto; height: 4px; }
.level.beginner::before { background: var(--beginner); }
.level.intermediate::before { background: var(--intermediate); }
.level.advanced::before { background: var(--advanced); }
.level:hover { transform: translateY(-2px); box-shadow: var(--shadow); border-color: var(--border-strong); }
.level-top { display: flex; justify-content: space-between; align-items: center; gap: 8px; }
.level-time { display: inline-flex; align-items: center; gap: 5px; font-size: 13px; color: var(--text-3); }
.level p { color: var(--text-2); font-size: 15px; }
.level-mods { font-size: 13.5px; font-weight: 600; color: var(--text-3); }

/* Table */
.table-card { overflow-x: auto; }
table { width: 100%; border-collapse: collapse; font-size: 14.5px; }
th { text-align: left; font-size: 12px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--text-3); padding: 14px 16px; border-bottom: 1px solid var(--border); background: var(--surface-2); }
td { padding: 12px 16px; border-bottom: 1px solid var(--border); vertical-align: middle; }
tbody tr:last-child td { border-bottom: 0; }
tbody tr:hover td { background: var(--surface-2); }
.num { font-family: var(--mono); color: var(--text-3); width: 52px; }
.mod-link { color: var(--text); font-weight: 600; }
.inline-tag { margin-left: 8px; }
.time { white-space: nowrap; }
.status { display: inline-flex; align-items: center; gap: 4px; font-size: 13px; font-weight: 600; white-space: nowrap; }
.status.soon { color: var(--text-3); font-style: italic; font-weight: 500; }
.status.ready { color: var(--brand-text); }
.status.done { color: var(--done); }
.finish-row .num { color: var(--brand-text); }

/* Lesson format */
.parts { display: grid; grid-template-columns: repeat(4, 1fr); gap: 12px; margin-bottom: 20px; }
.part-chip { position: relative; display: flex; gap: 10px; align-items: flex-start; padding: 14px; border-radius: var(--radius); background: var(--surface); border: 1px solid var(--border); }
.part-chip > .icon { margin-top: 2px; color: var(--brand-text); }
.part-chip.analogy > .icon { color: var(--analogy); }
.part-chip.why > .icon { color: var(--why); }
.part-chip.code > .icon { color: var(--text-2); }
.part-chip div { display: grid; gap: 2px; }
.part-chip strong { font-size: 14.5px; }
.part-chip small { font-size: 13px; color: var(--text-3); line-height: 1.45; }
.part-num { position: absolute; top: -9px; right: 12px; font-size: 11px; font-weight: 700; padding: 1px 7px; border-radius: 999px; background: var(--brand); color: #fff; }
html.dark .part-num { color: #0d0c12; }
.preview { padding: 28px 32px 32px; position: relative; display: grid; gap: 18px; }
.preview h3 { font-size: 28px; font-weight: 700; }
.preview-label { display: inline-flex; align-items: center; gap: 6px; justify-self: start; font-size: 12px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--text-3); padding: 4px 10px; border-radius: 999px; border: 1px dashed var(--border-strong); }

@media (max-width: 1100px) {
  .hero { grid-template-columns: 1fr; }
  .parts { grid-template-columns: repeat(2, 1fr); }
}
@media (max-width: 780px) {
  .two-col, .levels { grid-template-columns: 1fr; }
  .preview { padding: 20px; }
}
@media (max-width: 480px) {
  .parts { grid-template-columns: 1fr; }
}
</style>
