<script setup>
// The trainer's screen: every learner's progress, and links to edit each module's lessons.
import { ref, computed, watch } from 'vue'
import AppIcon from '@/components/AppIcon.vue'
import { api } from '@/services/api'
import { auth, isAdmin } from '@/stores/auth'
import { courseState, pad, isWritten } from '@/stores/course'

const learners = ref(null)
const totalLessons = ref(0)
const courseTotals = ref({}) // lessons in each course, by course slug
const moduleCount = computed(() => courseState.courses.reduce((n, c) => n + c.modules.length, 0))
const health = ref(null)
const error = ref('')
const confirmDelete = ref(null)

async function load() {
  error.value = ''
  try {
    const data = await api('/api/admin/learners')
    learners.value = data.users
    totalLessons.value = data.totalLessons
    courseTotals.value = data.courses ?? {}
    health.value = await api('/api/health')
  } catch (err) {
    error.value = err.message
  }
}
// Opened straight from the address bar, the sign-in check may still be running: wait for it.
watch(isAdmin, (admin) => admin && load(), { immediate: true })

const learnerCount = computed(() => learners.value?.filter((u) => u.role === 'learner').length ?? 0)

async function setRole(user, role) {
  try {
    await api(`/api/admin/users/${user.id}/role`, { method: 'PUT', body: { role } })
    await load()
  } catch (err) {
    error.value = err.message
  }
}

async function remove(user) {
  if (confirmDelete.value !== user.id) {
    confirmDelete.value = user.id
    setTimeout(() => confirmDelete.value === user.id && (confirmDelete.value = null), 4000)
    return
  }
  confirmDelete.value = null
  try {
    await api(`/api/admin/users/${user.id}`, { method: 'DELETE' })
    await load()
  } catch (err) {
    error.value = err.message
  }
}

const percent = (u) => (totalLessons.value ? Math.round((u.lessonsDone / totalLessons.value) * 100) : 0)
const coursePercent = (u, slug) => {
  const total = courseTotals.value[slug] ?? 0
  return total ? Math.round(((u.courseDone?.[slug] ?? 0) / total) * 100) : 0
}

function ago(iso) {
  if (!iso) return 'never'
  const seconds = (Date.now() - new Date(iso.endsWith('Z') ? iso : iso + 'Z').getTime()) / 1000
  if (seconds < 90) return 'just now'
  if (seconds < 3600) return `${Math.round(seconds / 60)} min ago`
  if (seconds < 86400) return `${Math.round(seconds / 3600)} h ago`
  return `${Math.round(seconds / 86400)} days ago`
}
</script>

<template>
  <article class="page wide">
    <header class="head">
      <div class="eyebrow"><AppIcon name="shield" :size="15" /> For trainers</div>
      <h1>Admin</h1>
    </header>

    <div v-if="!auth.ready" class="muted">Loading…</div>
    <div v-else-if="!isAdmin" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>This page is for the course admin.</strong>
        <p v-if="!auth.user">Please <RouterLink :to="{ path: '/account', query: { next: '/admin' } }">sign in</RouterLink> with the admin account.</p>
        <p v-else>You're signed in as a learner. If you're a trainer, ask the course admin to make you an admin too.</p>
      </div>
    </div>

    <template v-else>
      <p v-if="error" class="error" role="alert"><AppIcon name="info" :size="15" /> {{ error }}</p>

      <section class="block">
        <div class="block-head">
          <h2><AppIcon name="users" :size="20" /> Learners</h2>
          <span class="muted">{{ learnerCount }} learner{{ learnerCount === 1 ? '' : 's' }} · {{ totalLessons }} lessons in the course</span>
          <button class="btn sm ghost" title="Refresh" @click="load"><AppIcon name="refresh" :size="15" /> Refresh</button>
        </div>
        <div v-if="learners" class="card table-card">
          <table>
            <thead>
              <tr><th>Name</th><th>Progress</th><th>Quizzes passed</th><th>Last seen</th><th>Role</th><th></th></tr>
            </thead>
            <tbody>
              <tr v-for="u in learners" :key="u.id">
                <td>
                  <div class="name">{{ u.name }} <span v-if="u.id === auth.user.id" class="badge brand">you</span></div>
                  <div class="muted small">{{ u.email }}</div>
                </td>
                <td class="progress-cell">
                  <div v-for="c in courseState.courses" :key="c.slug" class="course-progress">
                    <span class="small course-name">{{ c.short }}</span>
                    <div class="progress-track"><div class="progress-fill" :style="{ width: coursePercent(u, c.slug) + '%' }" /></div>
                    <span class="small">{{ u.courseDone?.[c.slug] ?? 0 }} / {{ courseTotals[c.slug] ?? 0 }}</span>
                  </div>
                </td>
                <td>{{ u.quizzesPassed }} / {{ moduleCount }}</td>
                <td>
                  {{ ago(u.lastSeenAt) }}
                  <RouterLink v-if="u.lastLesson" :to="u.lastLesson" class="small link">last page</RouterLink>
                </td>
                <td>
                  <span class="badge" :class="{ brand: u.role === 'admin' }">{{ u.role }}</span>
                </td>
                <td class="actions">
                  <button v-if="u.role === 'learner'" class="btn sm ghost" @click="setRole(u, 'admin')">Make admin</button>
                  <button v-else-if="u.id !== auth.user.id" class="btn sm ghost" @click="setRole(u, 'learner')">Make learner</button>
                  <button v-if="u.id !== auth.user.id" class="btn sm ghost danger" @click="remove(u)">
                    <AppIcon name="trash" :size="14" /> {{ confirmDelete === u.id ? 'Sure? Click again' : 'Delete' }}
                  </button>
                </td>
              </tr>
            </tbody>
          </table>
          <p v-if="learnerCount === 0" class="empty muted">
            No learners yet. They create their own accounts with <strong>Sign in → Create an account</strong>.
          </p>
        </div>
      </section>

      <section class="block">
        <div class="block-head">
          <h2><AppIcon name="pencil" :size="20" /> Edit lessons</h2>
          <span class="muted">Saving writes the module's file in <code>content/&lt;course&gt;/modules</code> and updates the site straight away.</span>
        </div>
        <div v-if="health && (health.contentErrors.length || health.contentWarnings.length)" class="card problems">
          <strong>Problems in the content files</strong>
          <ul>
            <li v-for="p in health.contentErrors" :key="p" class="bad">{{ p }}</li>
            <li v-for="p in health.contentWarnings" :key="p">{{ p }}</li>
          </ul>
        </div>
        <template v-for="c in courseState.courses" :key="c.slug">
          <h3 class="course-title">{{ c.title }}</h3>
          <div class="module-grid">
            <RouterLink v-for="m in c.modules" :key="m.slug" :to="`/admin/modules/${m.slug}`" class="card module">
              <span class="num">{{ pad(m.number) }}</span>
              <span class="title">{{ m.title }}</span>
              <span class="muted small">{{ m.topics.length }} topics<template v-if="!isWritten(m)"> · not written yet</template></span>
            </RouterLink>
          </div>
        </template>
      </section>
    </template>
  </article>
</template>

<style scoped>
.course-progress { display: grid; grid-template-columns: 82px 1fr auto; align-items: center; gap: 8px; }
.course-progress + .course-progress { margin-top: 4px; }
.course-name { color: var(--text-2); white-space: nowrap; }
.course-title { font-size: 15px; margin: 18px 0 10px; color: var(--text-2); }
.head { margin-bottom: 22px; }
h1 { font-family: var(--font-display); font-size: 34px; margin: 8px 0 0; }
.notice { display: flex; gap: 14px; padding: 22px; color: var(--text-2); }
.notice strong { color: var(--text); }
.notice p { margin: 6px 0 0; }
.error { display: flex; align-items: center; gap: 8px; padding: 10px 12px; border-radius: var(--radius-sm); background: var(--advanced-soft); color: var(--advanced); }
.block { margin-bottom: 40px; }
.block-head { display: flex; align-items: center; flex-wrap: wrap; gap: 12px; margin-bottom: 14px; }
.block-head h2 { display: flex; align-items: center; gap: 9px; margin: 0; font-size: 21px; }
.block-head .btn { margin-left: auto; }
.small { font-size: 13px; }
.table-card { padding: 0; overflow-x: auto; }
table { width: 100%; border-collapse: collapse; font-size: 14.5px; }
th { text-align: left; padding: 12px 16px; font-size: 12px; text-transform: uppercase; letter-spacing: 0.05em; color: var(--text-3); border-bottom: 1px solid var(--border); white-space: nowrap; }
td { padding: 12px 16px; border-bottom: 1px solid var(--border); vertical-align: middle; }
tr:last-child td { border-bottom: 0; }
.name { display: flex; align-items: center; gap: 6px; font-weight: 600; }
.progress-cell { min-width: 170px; }
.progress-cell .progress-track { margin-bottom: 5px; }
.link { display: block; color: var(--brand-text); }
.actions { white-space: nowrap; text-align: right; }
.danger { color: var(--advanced); }
.empty { padding: 14px 16px; margin: 0; border-top: 1px solid var(--border); }
.problems { padding: 16px 20px; margin-bottom: 16px; }
.problems ul { margin: 8px 0 0; padding-left: 20px; color: var(--text-2); font-size: 14px; }
.problems .bad { color: var(--advanced); }
.module-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(240px, 1fr)); gap: 12px; }
.module { display: grid; grid-template-columns: auto 1fr; gap: 2px 12px; padding: 14px 16px; color: var(--text); text-decoration: none; transition: border-color 0.15s, box-shadow 0.15s; }
.module:hover { border-color: var(--brand); box-shadow: var(--shadow); }
.module .num { grid-row: span 2; font-family: var(--mono); font-weight: 700; color: var(--brand-text); }
.module .title { font-weight: 600; }
</style>
