<script setup>
// The playground: a free space to write any C# program (or, at /playground/sql, any SQL query), saved in this browser.
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import EditorPanel from '@/components/EditorPanel.vue'
import SqlEditorPanel from '@/components/SqlEditorPanel.vue'
import { backend } from '@/services/api'
import { courseState } from '@/stores/course'
import { downloadPracticeDatabase } from '@/lib/practiceDatabase'
import { canRunInBrowser } from '@/lib/browserRunner'

const route = useRoute()
const isSql = computed(() => route.params.lang === 'sql')
// Without the course server, C# runs in this browser instead (lib/browserRunner.js).
const runsInBrowser = computed(() => !backend.canRun && canRunInBrowser())

const sqlStarter = `-- Your SQL playground: try any query here!
-- It's saved in this browser. Press Run (or F5) to run it on a fresh copy of ShopDB.
-- The tables: Categories, Products, Customers, Orders, OrderItems, Employees, Visits.

SELECT TOP (5) Name, Price
FROM Products
ORDER BY Price DESC;
`

const sqlTips = [
  ['sel', 'then Tab: SELECT … FROM'],
  ['ins, upd, del', 'then Tab: INSERT, UPDATE or DELETE'],
  ['ct, proc, tran', 'then Tab: CREATE TABLE, a procedure, or a transaction'],
  ['F5', 'runs the query, like in SSMS'],
  ['Ctrl + /', 'turns the selected lines into comments (and back)'],
  ['Alt + ↑ / ↓', 'moves the current line up or down'],
  ['Ctrl + Z', 'undoes, even after Reset'],
]

const starter = `// Your playground: try anything here!
// Your code is saved in this browser. Press Run (or Ctrl+Enter) to try it.

string name = "World";
Console.WriteLine($"Hello, {name}!");
`

const tips = [
  ['cw', 'then Tab: writes Console.WriteLine();'],
  ['for, foreach, if, while', 'then Tab: a ready-made loop or check'],
  ['prop, class, ctor, try', 'then Tab: a property, class, constructor or try-catch'],
  ['Ctrl + /', 'turns the selected lines into comments (and back)'],
  ['Alt + ↑ / ↓', 'moves the current line up or down'],
  ['Ctrl + F', 'finds text; Ctrl + H finds and replaces'],
  ['Ctrl + Z', 'undoes, even after Reset'],
]
</script>

<template>
  <article class="page wide">
    <header v-if="isSql" class="head">
      <div class="eyebrow"><AppIcon name="database" :size="15" /> Practise freely</div>
      <h1>SQL playground</h1>
      <p v-if="backend.canRunSql" class="lead">
        A scratch pad for your own queries, on the practice database <strong>ShopDB</strong>. Write any SQL; it's saved in this
        browser as you type. Click <strong>Run</strong> (or press <kbd>F5</kbd>). Every run starts from a fresh copy of ShopDB,
        so you can't break anything: try a DELETE without a WHERE and see!
      </p>
      <p v-else class="lead">
        A scratch pad for your own queries. Write any SQL; it's saved in this browser as you type. To see it run, copy it into
        SSMS on your own ShopDB (<a href="#" @click.prevent="downloadPracticeDatabase(courseState.course.slug)">download the
        script</a>)<template v-if="!backend.staticSite">, or start the course server (<code>dotnet run</code> in the
        <code>backend</code> folder) and a <strong>Run</strong> button works right here</template>.
      </p>
    </header>
    <header v-else class="head">
      <div class="eyebrow"><AppIcon name="code" :size="15" /> Practise freely</div>
      <h1>Code playground</h1>
      <p v-if="backend.canRun || runsInBrowser" class="lead">
        A scratch pad for your own experiments. It's the same editor as VS Code. Write any C# program; it's saved in this
        browser as you type. Click <strong>Run</strong> (or press <kbd>Ctrl</kbd> + <kbd>Enter</kbd>) to build and run it
        right here. If it asks a question, click the terminal and type your answer.<template v-if="runsInBrowser"> It runs
        in your browser: the first Run loads C# into it, which takes a little while, and after that it's quick.</template>
        Need more room? Click <strong>Full screen</strong>.
      </p>
      <p v-else class="lead">
        A scratch pad for your own experiments. It's the same editor as VS Code. Write any C# program; it's saved in this
        browser as you type. When you want to see it run, click <strong>Download project</strong>, unzip it, open the
        folder in VS Code and type <code>dotnet run</code>.<template v-if="!backend.staticSite"> (Start the course server
        with <code>dotnet run</code> in the <code>backend</code> folder, and a <strong>Run</strong> button appears here.)</template>
        Need more room? Click <strong>Full screen</strong>.
      </p>
    </header>

    <SqlEditorPanel v-if="isSql" storage-key="sql-playground" :initial="sqlStarter" :min-lines="16" />
    <EditorPanel v-else storage-key="playground" :initial="starter" project-name="Playground" :min-lines="20" :max-lines="40" />

    <section class="card tips">
      <h2>Handy keys, just like VS Code</h2>
      <ul>
        <li v-for="[key, what] in isSql ? sqlTips : tips" :key="key"><kbd>{{ key }}</kbd> <span>{{ what }}</span></li>
      </ul>
    </section>
  </article>
</template>

<style scoped>
.head { display: grid; gap: 12px; margin-bottom: 24px; }
h1 { font-size: clamp(28px, 4vw, 36px); font-weight: 750; letter-spacing: -0.02em; }
.lead { font-size: 16.5px; color: var(--text-2); max-width: 72ch; }
.lead a { color: var(--brand-text); font-weight: 600; }
.tips { margin-top: 24px; padding: 20px 24px; display: grid; gap: 12px; }
.tips h2 { font-size: 16px; }
.tips ul { list-style: none; display: grid; gap: 8px; grid-template-columns: repeat(auto-fill, minmax(320px, 1fr)); }
.tips li { display: flex; gap: 10px; align-items: baseline; font-size: 14.5px; color: var(--text-2); }
kbd {
  flex: none;
  padding: 1px 7px;
  border-radius: 6px;
  border: 1px solid var(--border-strong);
  border-bottom-width: 2px;
  background: var(--surface-2);
  font-family: var(--mono);
  font-size: 12.5px;
  color: var(--text);
}
</style>
