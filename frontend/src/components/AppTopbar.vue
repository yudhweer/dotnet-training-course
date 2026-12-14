<script setup>
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import AppIcon from './AppIcon.vue'
import { courseState, getModule, getLevel } from '@/stores/course'
import { overall } from '@/stores/progress'
import { isDark, toggleTheme } from '@/stores/theme'
import { backend } from '@/services/api'
import { auth, isAdmin } from '@/stores/auth'

const initials = computed(() =>
  (auth.user?.name ?? '')
    .split(/\s+/)
    .map((w) => w[0])
    .join('')
    .slice(0, 2)
    .toUpperCase(),
)

defineEmits(['toggle-menu'])
const route = useRoute()

// Breadcrumb: Level › Module › Lesson
const crumbs = computed(() => {
  const list = []
  const mod = route.params.module ? getModule(route.params.module) : null
  const course = courseState.course
  const inCourse = mod || ['finish', 'course', 'playground'].includes(route.name)
  if (inCourse && courseState.courses.length > 1) list.push({ label: course?.short, to: `/courses/${course?.slug}` })
  if (mod) {
    list.push({ label: getLevel(mod.level)?.name ?? '', cls: mod.level })
    list.push({ label: `Module ${mod.number}: ${mod.title}`, to: `/learn/${mod.slug}` })
    if (route.name === 'topic') list.push({ label: mod.topics.find((t) => t.slug === route.params.topic)?.title ?? 'Topic' })
    if (route.name === 'practice') list.push({ label: 'Practice' })
    if (route.name === 'self-check') list.push({ label: 'Self-check' })
    if (route.name === 'quiz') list.push({ label: 'Quiz' })
  } else if (route.name === 'finish') {
    const item = courseState.course?.finish.items.find((i) => i.slug === route.params.part)
    list.push({ label: courseState.course?.finish.title }, { label: item?.title ?? '' })
  } else if (route.name === 'course') {
    list.push({ label: 'Course overview' })
  } else if (route.name === 'playground') {
    list.push({ label: 'Playground' })
  } else if (route.name === 'home') {
    list.push({ label: 'All courses' })
  } else if (route.name === 'account') {
    list.push({ label: 'Your account' })
  } else if (route.name === 'admin') {
    list.push({ label: 'Admin' })
  } else if (route.name === 'admin-module') {
    list.push({ label: 'Admin', to: '/admin' }, { label: 'Edit lessons' })
  }
  return list
})
</script>

<template>
  <header class="topbar">
    <button class="icon-btn menu" aria-label="Open syllabus" @click="$emit('toggle-menu')">
      <AppIcon name="menu" />
    </button>

    <nav class="crumbs" aria-label="Breadcrumb">
      <template v-for="(c, i) in crumbs" :key="i">
        <AppIcon v-if="i > 0" name="chevron-right" :size="14" class="sep" />
        <RouterLink v-if="c.to" :to="c.to" class="crumb">{{ c.label }}</RouterLink>
        <span v-else class="crumb" :class="[c.cls, { last: i === crumbs.length - 1 }]">{{ c.label }}</span>
      </template>
    </nav>

    <div class="actions">
      <span class="pill" :title="`${overall.completed} of ${overall.total} lessons done`">
        <svg width="18" height="18" viewBox="0 0 36 36" aria-hidden="true">
          <circle cx="18" cy="18" r="15" fill="none" stroke="var(--surface-3)" stroke-width="5" />
          <circle
            cx="18" cy="18" r="15" fill="none" stroke="var(--brand)" stroke-width="5" stroke-linecap="round"
            :stroke-dasharray="`${(overall.percent / 100) * 94.2} 94.2`" transform="rotate(-90 18 18)"
          />
        </svg>
        {{ overall.percent }}% done
      </span>
      <template v-if="backend.available && auth.ready">
        <RouterLink v-if="isAdmin" to="/admin" class="icon-btn" title="Admin: learners and lesson editor" aria-label="Admin">
          <AppIcon name="shield" />
        </RouterLink>
        <RouterLink v-if="auth.user" to="/account" class="me" :title="`Signed in as ${auth.user.name}`">
          <span class="avatar">{{ initials }}</span><span class="me-name">{{ auth.user.name }}</span>
        </RouterLink>
        <RouterLink v-else to="/account" class="btn sm">Sign in</RouterLink>
      </template>
      <button class="icon-btn" :aria-label="isDark ? 'Switch to light mode' : 'Switch to dark mode'" :title="isDark ? 'Light mode' : 'Dark mode'" @click="toggleTheme">
        <AppIcon :name="isDark ? 'sun' : 'moon'" />
      </button>
    </div>
  </header>
</template>

<style scoped>
.topbar {
  position: sticky;
  top: 0;
  z-index: 30;
  display: flex;
  align-items: center;
  gap: 12px;
  height: var(--topbar-h);
  padding: 0 20px 0 28px;
  background: color-mix(in srgb, var(--bg) 82%, transparent);
  backdrop-filter: saturate(1.4) blur(12px);
  border-bottom: 1px solid var(--border);
}
.menu { display: none; margin-left: -8px; }
.crumbs { flex: 1; min-width: 0; display: flex; align-items: center; gap: 6px; font-size: 13.5px; overflow: hidden; }
.crumb { white-space: nowrap; overflow: hidden; text-overflow: ellipsis; color: var(--text-3); }
a.crumb { color: var(--text-2); }
.crumb.last { color: var(--text); font-weight: 600; }
.crumb.beginner { color: var(--beginner); font-weight: 600; }
.crumb.intermediate { color: var(--intermediate); font-weight: 600; }
.crumb.advanced { color: var(--advanced); font-weight: 600; }
.sep { color: var(--text-3); flex: none; }
.actions { display: flex; align-items: center; gap: 6px; }
.pill {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  height: 32px;
  padding: 0 12px 0 8px;
  border-radius: 999px;
  border: 1px solid var(--border);
  background: var(--surface);
  font-size: 13px;
  font-weight: 600;
  color: var(--text-2);
}
@media (max-width: 1023px) {
  .menu { display: inline-grid; }
  .topbar { padding: 0 14px; }
}
@media (max-width: 560px) {
  .pill { display: none; }
}
.me { display: inline-flex; align-items: center; gap: 8px; height: 36px; padding: 0 12px 0 4px; border-radius: 999px; border: 1px solid var(--border); color: var(--text); font-size: 14px; font-weight: 600; text-decoration: none; }
.me:hover { background: var(--surface-2); }
.avatar { display: grid; place-items: center; width: 28px; height: 28px; border-radius: 50%; background: var(--brand); color: #fff; font-size: 12px; font-weight: 700; }
@media (max-width: 720px) { .me-name { display: none; } .me { padding: 0 4px; } }
</style>
