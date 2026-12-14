// Course state shared by every page: every course's outline, which course you are in now,
// the flat lesson list used for Previous/Next, and a cache of module lessons that have been loaded.
//
// Module slugs and finish-page slugs are unique across courses, so a page like /learn/sql-joins/inner-join
// tells us which course we're in. `courseState.course` is always the current course.
import { reactive, computed } from 'vue'
import {
  fetchCourses,
  fetchModuleContent,
  hasModuleContent,
  fetchFinishContent,
  hasFinishContent,
} from '@/services/contentService'

const state = reactive({ courses: [], current: null, ready: false, error: null })
export const courseState = reactive({
  courses: computed(() => state.courses),
  course: computed(() => state.courses.find((c) => c.slug === state.current) ?? state.courses[0] ?? null),
  ready: computed(() => state.ready),
  error: computed(() => state.error),
})
const moduleCache = reactive({})
const finishCache = reactive({})

/** The text on a course's badge: its own "logo" (like "API"), or "C#" / "SQL" from its language. */
export const courseLogo = (c) => c?.logo ?? (c?.language === 'sql' ? 'SQL' : 'C#')
/** A class that makes a 3- or 4-letter badge text smaller, so it fits. */
export const logoSize = (c) => ({ 3: 'long', 4: 'xlong' })[courseLogo(c).length] ?? null
/** The part of the title after the colon ("Zero to Advanced"), shown under the course's name. */
export const courseTagline = (c) => (c?.title?.includes(': ') ? c.title.slice(c.title.indexOf(': ') + 2) : 'Zero to Advanced')

const CURRENT_KEY = 'course:current-course'

export async function initCourse() {
  try {
    const courses = await fetchCourses()
    // Each module remembers its course, so its lessons can be found.
    for (const c of courses) for (const m of c.modules) m.course = c.slug
    state.courses = courses
    const saved = localStorage.getItem(CURRENT_KEY)
    state.current = courses.some((c) => c.slug === saved) ? saved : (courses[0]?.slug ?? null)
    state.ready = true
  } catch (err) {
    state.error = err?.message ?? String(err)
  }
}

export function getCourse(slug) {
  return state.courses.find((c) => c.slug === slug) ?? null
}

/** Makes a course the current one (the sidebar shows its syllabus). */
export function setCurrentCourse(slug) {
  if (!slug || slug === state.current || !getCourse(slug)) return
  state.current = slug
  localStorage.setItem(CURRENT_KEY, slug)
}

/** The course a page belongs to, from its route: a course overview, a module, or a finish page. */
export function courseForRoute(route) {
  if (route.params.course) return getCourse(route.params.course)?.slug ?? null
  if (route.params.module) return getModule(route.params.module)?.course ?? null
  if (route.params.part) return state.courses.find((c) => c.finish?.items.some((i) => i.slug === route.params.part))?.slug ?? null
  if (route.name === 'playground') return state.courses.find((c) => c.language === (route.params.lang || 'csharp'))?.slug ?? null
  return null
}

export const pad = (n) => String(n).padStart(2, '0')

/** The current course's modules. */
export const modules = computed(() => courseState.course?.modules ?? [])

/** Any module of any course (module slugs are unique across courses). */
export function getModule(slug) {
  for (const c of state.courses) {
    const m = c.modules.find((x) => x.slug === slug)
    if (m) return m
  }
  return null
}

export function getLevel(id, course = courseState.course) {
  return course?.levels.find((l) => l.id === id) ?? null
}

/** The language a module's examples are written in: "csharp" or "sql". */
export function languageOf(mod) {
  return getCourse(mod?.course)?.language ?? 'csharp'
}

export function levelsOf(course) {
  return (course?.levels ?? []).map((level) => {
    const mods = course.modules.filter((m) => m.level === level.id)
    const days = mods.reduce((sum, m) => sum + m.days, 0)
    return { ...level, modules: mods, days, range: mods.length ? `${mods[0].number}–${mods.at(-1).number}` : '' }
  })
}

export const levelsWithModules = computed(() => levelsOf(courseState.course))

export function daysOf(course) {
  return (course?.modules ?? []).reduce((s, m) => s + m.days, 0) + (course?.finish?.days ?? 0)
}

export const totalDays = computed(() => daysOf(courseState.course))

export const isWritten = (mod) => hasModuleContent(mod)
export const isFinishWritten = (slug, course = courseState.course?.slug) => hasFinishContent(course, slug)

/** Lessons inside one module, in reading order: topics, practice, self-check, then the quiz. */
export function moduleLessons(mod) {
  const base = `/learn/${mod.slug}`
  return [
    ...mod.topics.map((t, i) => ({
      id: `${mod.slug}/${t.slug}`,
      kind: 'topic',
      title: t.title,
      to: `${base}/${t.slug}`,
      module: mod,
      topic: t,
      index: i,
    })),
    { id: `${mod.slug}/practice`, kind: 'practice', title: 'Practice', to: `${base}/practice`, module: mod },
    { id: `${mod.slug}/self-check`, kind: 'self-check', title: 'Self-check', to: `${base}/self-check`, module: mod },
    { id: `${mod.slug}/quiz`, kind: 'quiz', title: 'Quiz', to: `${base}/quiz`, module: mod },
  ]
}

/** Every lesson of one course, in order. */
export function courseLessons(course) {
  if (!course) return []
  const list = course.modules.flatMap(moduleLessons)
  for (const item of course.finish?.items ?? []) {
    list.push({ id: `finish/${item.slug}`, kind: 'finish', title: item.title, to: `/finish/${item.slug}` })
  }
  return list
}

/** Every lesson in the current course, in order. Used for Previous/Next and progress. */
export const allLessons = computed(() => courseLessons(courseState.course))

/** The course a lesson path (like /learn/sql-joins/inner-join) belongs to. */
export function courseOfPath(path) {
  const [, kind, slug] = (path ?? '').split('/')
  if (kind === 'learn') return getModule(slug)?.course ?? null
  if (kind === 'finish') return state.courses.find((c) => c.finish?.items.some((i) => i.slug === slug))?.slug ?? null
  if (kind === 'courses') return getCourse(slug)?.slug ?? null
  return null
}

export function neighbours(id) {
  const list = allLessons.value
  const i = list.findIndex((l) => l.id === id)
  return { prev: i > 0 ? list[i - 1] : null, next: i >= 0 && i < list.length - 1 ? list[i + 1] : null }
}

export async function loadModuleContent(mod) {
  if (!(mod.slug in moduleCache)) moduleCache[mod.slug] = await fetchModuleContent(mod)
  return moduleCache[mod.slug]
}

export async function loadFinishContent(slug, course = courseState.course?.slug) {
  if (!(slug in finishCache)) finishCache[slug] = await fetchFinishContent(course, slug)
  return finishCache[slug]
}

/** Forgets a module's cached lessons, so the next visit loads them again (after an admin edits them). */
export function forgetModuleContent(slug) {
  delete moduleCache[slug]
}
