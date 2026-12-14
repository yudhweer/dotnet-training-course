<script setup>
import { computed, ref, watch, onMounted, onBeforeUnmount, nextTick } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from './AppIcon.vue'
import CourseMenu from './CourseMenu.vue'
import { isAdmin } from '@/stores/auth'
import LessonStatus from './LessonStatus.vue'
import { courseState, levelsWithModules, moduleLessons, isWritten, isFinishWritten, pad, courseLogo, logoSize, courseTagline } from '@/stores/course'
import { isDone, countDone, overall } from '@/stores/progress'

const route = useRoute()
const course = computed(() => courseState.course)
const playground = computed(() => (course.value?.language === 'sql' ? '/playground/sql' : '/playground'))

const query = ref('')
const searchInput = ref(null)
const nav = ref(null)
const expanded = ref(new Set())

// Always open the module you are reading.
watch(
  () => route.params.module,
  (slug) => slug && expanded.value.add(slug),
  { immediate: true },
)

// Keep the current lesson visible in the sidebar.
watch(
  () => route.path,
  async () => {
    await nextTick()
    nav.value?.querySelector('.lesson.active')?.scrollIntoView({ block: 'nearest' })
  },
)

function toggle(slug) {
  expanded.value.has(slug) ? expanded.value.delete(slug) : expanded.value.add(slug)
}

const q = computed(() => query.value.trim().toLowerCase())

// Levels → modules → lessons, filtered by the search box.
const groups = computed(() =>
  levelsWithModules.value
    .map((level) => ({
      ...level,
      modules: level.modules
        .map((mod) => {
          const lessons = moduleLessons(mod)
          const titleHit = !q.value || `${mod.number} ${mod.title}`.toLowerCase().includes(q.value)
          const shown = titleHit ? lessons : lessons.filter((l) => l.title.toLowerCase().includes(q.value))
          return {
            mod,
            lessons: shown,
            written: isWritten(mod),
            done: countDone(lessons.map((l) => l.id)),
            total: lessons.length,
            visible: titleHit || shown.length > 0,
          }
        })
        .filter((m) => m.visible),
    }))
    .filter((level) => level.modules.length),
)

const finishItems = computed(() => {
  const items = courseState.course?.finish?.items ?? []
  return items.filter((i) => !q.value || i.title.toLowerCase().includes(q.value))
})

const isOpen = (slug) => q.value !== '' || expanded.value.has(slug)

// Press "/" anywhere to jump to the search box.
function onKey(e) {
  const el = document.activeElement
  // Not while typing: in a text box, or in the code editor (where "/" is part of C#, like // comments).
  const typing = ['INPUT', 'TEXTAREA'].includes(el?.tagName) || el?.isContentEditable || el?.closest?.('.monaco-editor')
  if (e.key === '/' && !typing) {
    e.preventDefault()
    searchInput.value?.focus()
  }
}
onMounted(() => window.addEventListener('keydown', onKey))
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <aside class="sidebar">
    <RouterLink to="/" class="brand" title="All courses">
      <span class="logo" :class="[course?.language, logoSize(course)]">{{ courseLogo(course) }}</span>
      <span class="brand-text">
        <strong>{{ course?.short }}</strong>
        <small>{{ courseTagline(course) }}</small>
      </span>
    </RouterLink>

    <CourseMenu v-if="courseState.courses.length > 1" />

    <div class="overall">
      <div class="overall-row">
        <span>Your progress</span>
        <strong>{{ overall.percent }}%</strong>
      </div>
      <div class="progress-track"><div class="progress-fill" :style="{ width: overall.percent + '%' }" /></div>
      <small class="muted">{{ overall.completed }} of {{ overall.total }} lessons done</small>
    </div>

    <label class="search">
      <AppIcon name="search" :size="16" />
      <input ref="searchInput" v-model="query" type="search" placeholder="Search topics" aria-label="Search topics" />
      <kbd v-if="!query">/</kbd>
    </label>

    <nav ref="nav" class="nav" aria-label="Course syllabus">
      <RouterLink :to="`/courses/${course?.slug}`" class="home-link" :class="{ active: route.name === 'course' }">
        <AppIcon name="home" :size="16" />
        Course overview
      </RouterLink>
      <RouterLink :to="playground" class="home-link" :class="{ active: route.name === 'playground' }">
        <AppIcon name="code" :size="16" />
        Code playground
      </RouterLink>
      <RouterLink v-if="isAdmin" to="/admin" class="home-link" :class="{ active: route.name === 'admin' || route.name === 'admin-module' }">
        <AppIcon name="shield" :size="16" />
        Admin
      </RouterLink>

      <section v-for="level in groups" :key="level.id" class="level">
        <h3 class="level-title" :class="level.id">
          <span class="dot" />{{ level.name }}
        </h3>

        <div v-for="m in level.modules" :key="m.mod.slug" class="module" :class="{ current: route.params.module === m.mod.slug }">
          <button class="module-head" :aria-expanded="isOpen(m.mod.slug)" @click="toggle(m.mod.slug)">
            <span class="num">{{ pad(m.mod.number) }}</span>
            <span class="module-title">{{ m.mod.title }}</span>
            <span v-if="!m.written" class="soon">soon</span>
            <span v-else class="count" :class="{ complete: m.done === m.total }">{{ m.done }}/{{ m.total }}</span>
            <AppIcon :name="isOpen(m.mod.slug) ? 'chevron-down' : 'chevron-right'" :size="15" class="chev" />
          </button>

          <ul v-if="isOpen(m.mod.slug)" class="lessons">
            <li>
              <RouterLink :to="`/learn/${m.mod.slug}`" class="lesson overview" :class="{ active: route.name === 'module' && route.params.module === m.mod.slug }">
                <AppIcon name="layers" :size="15" />
                <span>Module overview</span>
              </RouterLink>
            </li>
            <li v-for="l in m.lessons" :key="l.id">
              <RouterLink :to="l.to" class="lesson" :class="[l.kind, { active: route.path === l.to, unwritten: !m.written }]">
                <LessonStatus :done="isDone(l.id)" :kind="l.kind" />
                <span>{{ l.title }}</span>
              </RouterLink>
            </li>
          </ul>
        </div>
      </section>

      <section v-if="finishItems.length" class="level">
        <h3 class="level-title finish"><span class="dot" />{{ courseState.course.finish.title }}</h3>
        <ul class="lessons flat">
          <li v-for="item in finishItems" :key="item.slug">
            <RouterLink :to="`/finish/${item.slug}`" class="lesson" :class="{ active: route.path === `/finish/${item.slug}`, unwritten: !isFinishWritten(item.slug) }">
              <AppIcon :name="item.slug.endsWith('capstone') ? 'flag' : 'sparkles'" :size="15" />
              <span>{{ item.title }}</span>
            </RouterLink>
          </li>
        </ul>
      </section>

      <p v-if="q && !groups.length && !finishItems.length" class="no-results">No topics match “{{ query }}”.</p>
    </nav>
  </aside>
</template>

<style scoped>
.logo.sql, .logo.long { font-size: 12px; letter-spacing: -0.02em; }
.logo.xlong { font-size: 10px; letter-spacing: -0.04em; }
.sidebar {
  position: fixed;
  inset: 0 auto 0 0;
  width: var(--sidebar-w);
  display: flex;
  flex-direction: column;
  background: var(--surface);
  border-right: 1px solid var(--border);
  z-index: 40;
}

.brand {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 18px 20px 14px;
  color: var(--text);
  text-decoration: none !important;
}
.logo {
  display: grid;
  place-items: center;
  width: 38px;
  height: 38px;
  border-radius: 10px;
  background: linear-gradient(135deg, #512bd4, #7c4dff);
  color: #fff;
  font-weight: 800;
  font-size: 15px;
  letter-spacing: -0.02em;
  box-shadow: 0 6px 16px -8px #512bd4;
}
.brand-text { display: flex; flex-direction: column; line-height: 1.2; }
.brand-text strong { font-size: 15.5px; }
.brand-text small { color: var(--text-3); font-size: 12.5px; }

.overall { margin: 4px 20px 14px; display: grid; gap: 6px; }
.overall-row { display: flex; justify-content: space-between; font-size: 13px; color: var(--text-2); }
.overall-row strong { color: var(--text); }
.overall small { font-size: 12px; }

.search {
  position: relative;
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0 16px 10px;
  padding: 0 10px;
  height: 38px;
  border-radius: 10px;
  border: 1px solid var(--border);
  background: var(--surface-2);
  color: var(--text-3);
  transition: border-color 0.15s, box-shadow 0.15s;
}
.search:focus-within { border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-ring); }
.search input {
  flex: 1;
  min-width: 0;
  border: 0;
  outline: 0;
  background: transparent;
  font: inherit;
  font-size: 14px;
  color: var(--text);
}
.search kbd {
  font-family: var(--mono);
  font-size: 11px;
  padding: 1px 6px;
  border-radius: 5px;
  border: 1px solid var(--border-strong);
  color: var(--text-3);
}

.nav { flex: 1; overflow-y: auto; padding: 4px 10px 32px; overscroll-behavior: contain; }
.nav::-webkit-scrollbar { width: 8px; }
.nav::-webkit-scrollbar-thumb { background: var(--surface-3); border-radius: 8px; }

.home-link {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 8px 10px;
  border-radius: 8px;
  color: var(--text-2);
  font-size: 14px;
  font-weight: 600;
  text-decoration: none !important;
}
.home-link:hover { background: var(--surface-2); color: var(--text); }
.home-link.active { background: var(--brand-soft); color: var(--brand-text); }

.level { margin-top: 14px; }
.level-title {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 6px 10px;
  font-size: 11.5px;
  font-weight: 700;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--text-3);
}
.dot { width: 7px; height: 7px; border-radius: 50%; background: currentColor; }
.level-title.beginner .dot { background: var(--beginner); }
.level-title.intermediate .dot { background: var(--intermediate); }
.level-title.advanced .dot { background: var(--advanced); }
.level-title.finish .dot { background: var(--brand); }

.module-head {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 8px 10px;
  border: 0;
  border-radius: 8px;
  background: transparent;
  text-align: left;
  cursor: pointer;
  color: var(--text);
}
.module-head:hover { background: var(--surface-2); }
.num {
  flex: none;
  font-family: var(--mono);
  font-size: 12px;
  font-weight: 600;
  color: var(--text-3);
  width: 20px;
}
.module.current .num { color: var(--brand-text); }
.module-title { flex: 1; font-size: 14px; font-weight: 600; line-height: 1.35; }
.count, .soon {
  flex: none;
  font-size: 11.5px;
  font-weight: 600;
  padding: 1px 7px;
  border-radius: 999px;
  background: var(--surface-2);
  color: var(--text-3);
}
.count.complete { background: var(--beginner-soft); color: var(--done); }
.soon { font-style: italic; font-weight: 500; }
.chev { flex: none; color: var(--text-3); }

.lessons { list-style: none; margin: 2px 0 8px 19px; padding-left: 12px; border-left: 1px solid var(--border); }
.lessons.flat { margin-left: 0; padding-left: 0; border-left: 0; }

.lesson {
  position: relative;
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: 6px 10px;
  border-radius: 8px;
  font-size: 13.5px;
  line-height: 1.4;
  color: var(--text-2);
  text-decoration: none !important;
}
.lesson > :deep(.status), .lesson > .icon { margin-top: 1px; }
.lesson:hover { background: var(--surface-2); color: var(--text); }
.lesson.active { background: var(--brand-soft); color: var(--brand-text); font-weight: 600; }
.lesson.active::before {
  content: '';
  position: absolute;
  left: -13px;
  top: 6px;
  bottom: 6px;
  width: 2px;
  border-radius: 2px;
  background: var(--brand);
}
.lessons.flat .lesson.active::before { display: none; }
.lesson.unwritten:not(.active) { color: var(--text-3); }
.lesson.overview { color: var(--text-3); }
.lesson.overview.active { color: var(--brand-text); }
.lesson.practice, .lesson.self-check, .lesson.quiz { font-weight: 600; }

.no-results { padding: 16px 10px; color: var(--text-3); font-size: 14px; }
</style>
