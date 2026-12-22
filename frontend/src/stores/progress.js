// Learner progress: which lessons are done, best quiz scores, and the last lesson opened.
// It's always kept in this browser (localStorage), so it survives a refresh.
// When you're signed in, it's also saved to your account, so it follows you to any browser: on the course server, or
// on the public copy of the site, in Firebase (see services/firebase.js).
import { reactive, ref, computed } from 'vue'
import { allLessons, courseLessons, courseOfPath } from './course'
import { api } from '@/services/api'

const DONE_KEY = 'course:progress:v1'
const LAST_KEY = 'course:last-lesson'
const QUIZ_PREFIX = 'course:quiz:'

function read() {
  try {
    return JSON.parse(localStorage.getItem(DONE_KEY) ?? '[]')
  } catch {
    return []
  }
}

const done = reactive(new Set(read()))
const save = () => localStorage.setItem(DONE_KEY, JSON.stringify([...done]))

/** Progress kept by the course server. Firebase's version (services/firebase.js, cloudProgress) has the same shape. */
export const serverProgress = {
  merge: (local) => api('/api/progress/merge', { method: 'POST', body: local }),
  lesson: (lessonId, isDone) => api('/api/progress/lesson', { method: 'PUT', body: { lessonId, done: isDone } }),
  quiz: (module, { correct, total }) => api('/api/progress/quiz', { method: 'PUT', body: { module, correct, total } }),
  last: (path) => api('/api/progress/last', { method: 'PUT', body: { path } }),
  reset: () => api('/api/progress', { method: 'DELETE' }),
}

// While you're signed in: where your account keeps your progress (serverProgress or Firebase's). Every change is
// also sent there.
let account = null
const toAccount = (send) => account && send(account).catch(() => {}) // the browser copy still has it

export const isDone = (id) => done.has(id)

export function setDone(id, value = true) {
  if (done.has(id) === value) return
  value ? done.add(id) : done.delete(id)
  save()
  toAccount((a) => a.lesson(id, value))
}

export const toggleDone = (id) => setDone(id, !done.has(id))

export const countDone = (ids) => ids.reduce((n, id) => n + (done.has(id) ? 1 : 0), 0)

export const overall = computed(() => {
  const total = allLessons.value.length
  const completed = countDone(allLessons.value.map((l) => l.id))
  return { total, completed, percent: total ? Math.round((completed / total) * 100) : 0 }
})

/** Progress in any course (the overview pages show every course). */
export function progressOf(course) {
  const lessons = courseLessons(course)
  const completed = countDone(lessons.map((l) => l.id))
  return { total: lessons.length, completed, percent: lessons.length ? Math.round((completed / lessons.length) * 100) : 0 }
}

/** The first lesson of a course you haven't marked as done yet. */
export const nextLessonIn = (course) => courseLessons(course).find((l) => !done.has(l.id)) ?? null

export const lastLesson = ref(localStorage.getItem(LAST_KEY))
// The last lesson in each course, so "Continue" on a course goes back to where you were in that course.
const lastByCourse = reactive({})
for (const key of Object.keys(localStorage)) if (key.startsWith(LAST_KEY + ':')) lastByCourse[key.slice(LAST_KEY.length + 1)] = localStorage.getItem(key)

/** Where to continue in a course: the last lesson you opened there, if any. */
export function lastLessonIn(course) {
  if (lastLesson.value && courseOfPath(lastLesson.value) === course?.slug) return lastLesson.value
  return lastByCourse[course?.slug] ?? null
}

export function rememberLesson(path) {
  const course = courseOfPath(path)
  if (course && lastByCourse[course] !== path) {
    lastByCourse[course] = path
    localStorage.setItem(`${LAST_KEY}:${course}`, path)
  }
  if (lastLesson.value === path) return
  lastLesson.value = path
  localStorage.setItem(LAST_KEY, path)
  toAccount((a) => a.last(path))
}

// ── Quiz scores ──
const quizKeys = () => Object.keys(localStorage).filter((k) => k.startsWith(QUIZ_PREFIX))

/** Your best score in a module's quiz: { correct, total }, or null. */
export function quizBest(moduleSlug) {
  try {
    return JSON.parse(localStorage.getItem(QUIZ_PREFIX + moduleSlug) ?? 'null')
  } catch {
    return null
  }
}

/** Keeps a quiz score if it's your best so far, and returns your best. */
export function saveQuizScore(moduleSlug, correct, total) {
  const best = quizBest(moduleSlug)
  if (best && best.correct / best.total >= correct / total) return best
  const score = { correct, total }
  localStorage.setItem(QUIZ_PREFIX + moduleSlug, JSON.stringify(score))
  toAccount((a) => a.quiz(moduleSlug, score))
  return score
}

export function resetProgress() {
  done.clear()
  save()
  quizKeys().forEach((k) => localStorage.removeItem(k))
  toAccount((a) => a.reset())
}

// ── Accounts ──

/** After signing in: adds what you did in this browser to your account, then shows your account's progress.
 *  `target`: where the account keeps progress, serverProgress or Firebase's (see stores/auth.js). */
export async function connectAccount(target) {
  const quizzes = Object.fromEntries(quizKeys().map((k) => [k.slice(QUIZ_PREFIX.length), quizBest(k.slice(QUIZ_PREFIX.length))]))
  const merged = await target.merge({ done: [...done], quizzes, lastLesson: lastLesson.value })
  done.clear()
  merged.done.forEach((id) => done.add(id))
  save()
  quizKeys().forEach((k) => localStorage.removeItem(k))
  for (const [slug, score] of Object.entries(merged.quizzes)) localStorage.setItem(QUIZ_PREFIX + slug, JSON.stringify(score))
  if (merged.lastLesson) {
    lastLesson.value = merged.lastLesson
    localStorage.setItem(LAST_KEY, merged.lastLesson)
  }
  account = target
}

/** After signing out: clears this browser's copy, so the next person on this computer starts fresh. */
export function disconnectAccount() {
  account = null
  done.clear()
  save()
  quizKeys().forEach((k) => localStorage.removeItem(k))
  lastLesson.value = null
  localStorage.removeItem(LAST_KEY)
}
