// ─────────────────────────────────────────────────────────────────────────────
// contentService.js — the ONLY place that knows where course content comes from.
//
//  • When the .NET backend is running: from its web API (/api/courses, /api/modules/...),
//    which serves the lessons from its database.
//  • Otherwise: straight from the JSON files in /content at the repo root, so the site
//    still works with just "npm run dev".
// Both give exactly the same shapes, so the rest of the app doesn't care which one it is.
//
// content/catalog.json lists the courses; each course has its own folder:
// content/<course>/course.json, content/<course>/modules/NN-slug.json, content/<course>/finish/*.json
// and, for a SQL course, content/<course>/database.sql (its practice database).
// A course can also have shared code files, content/<course>/files/*.cs (like Shop.cs), listed in course.json.
// ─────────────────────────────────────────────────────────────────────────────
import catalog from '@content/catalog.json'
import { api, backend, checkBackend } from './api'

const outlineFiles = import.meta.glob('@content/*/course.json', { import: 'default', eager: true })
// Lazy loaders: each module file is only downloaded when you open that module.
const moduleFiles = import.meta.glob('@content/*/modules/*.json', { import: 'default' })
const finishFiles = import.meta.glob('@content/*/finish/*.json', { import: 'default' })
const databaseFiles = import.meta.glob('@content/*/database.sql', { query: '?raw', import: 'default' })
const sharedFiles = import.meta.glob('@content/*/files/*.cs', { query: '?raw', import: 'default' })

const pad = (n) => String(n).padStart(2, '0')
const find = (files, ending) => {
  const key = Object.keys(files).find((k) => k.endsWith(ending))
  return key ? files[key] : null
}

// Module 2 of the SQL course, slug "sql-tables-and-data", lives in content/sql/modules/02-sql-tables-and-data.json
const moduleLoader = (mod) => find(moduleFiles, `/${mod.course}/modules/${pad(mod.number)}-${mod.slug}.json`)
const finishLoader = (course, slug) => find(finishFiles, `/${course}/finish/${slug}.json`)

// The outlines from the backend say which modules and finish pages are written.
let fromApi = null

// While developing (npm run dev): when a lesson file changes, reload the page to show it.
// The lesson editor (/admin) skips this: it loads what it saved by itself.
if (import.meta.hot) {
  import.meta.hot.on('course:content-changed', () => {
    if (location.pathname.startsWith('/admin')) return
    setTimeout(() => location.reload(), fromApi ? 1200 : 0) // the course server needs a moment to read the file
  })
}

/** Every course's outline (overview, levels, modules and topic titles), in catalog order. */
export async function fetchCourses() {
  if (await checkBackend()) {
    try {
      fromApi = await api('/api/courses')
      return fromApi
    } catch {
      backend.available = false // the backend is up but not ready: use the files this time
    }
  }
  fromApi = null
  // catalog.json: a plain list of courses, or groups of them ("tracks") with a heading and summary.
  const entries = catalog.tracks
    ? catalog.tracks.flatMap((t) => t.courses.map((slug) => ({ slug, track: t.title, trackSummary: t.summary })))
    : (catalog.courses ?? []).map((slug) => ({ slug }))
  return entries
    .map(({ slug, ...track }) => {
      const outline = find(outlineFiles, `/${slug}/course.json`)
      return outline ? { slug, ...outline, ...track } : null
    })
    .filter(Boolean)
}

/** True when the full lessons for this module have been written. */
export function hasModuleContent(mod) {
  return fromApi ? mod.written === true : moduleLoader(mod) !== null
}

/** The full lessons for one module, or null if not written yet. */
export async function fetchModuleContent(mod) {
  if (fromApi) return mod.written ? api(`/api/modules/${mod.slug}`) : null
  const load = moduleLoader(mod)
  return load ? await load() : null
}

/** True when a finish-line page (capstone, next steps) has been written. */
export function hasFinishContent(course, slug) {
  if (fromApi) return fromApi.some((c) => c.slug === course && c.finish.items.some((i) => i.slug === slug && i.written))
  return finishLoader(course, slug) !== null
}

/** A finish-line page, or null if not written yet. */
export async function fetchFinishContent(course, slug) {
  if (fromApi) return hasFinishContent(course, slug) ? api(`/api/finish/${slug}`) : null
  const load = finishLoader(course, slug)
  return load ? await load() : null
}

/** A course's shared code file (like Shop.cs), built with every example of the course. */
export async function fetchSharedFile(course, name) {
  if (fromApi) {
    const res = await fetch(`/api/courses/${course}/files/${encodeURIComponent(name)}`)
    if (res.ok) return res.text()
  }
  const load = find(sharedFiles, `/${course}/files/${name}`)
  if (!load) throw new Error(`The shared file ${name} wasn't found.`)
  return await load()
}

/** A SQL course's practice database script (the tables and rows every example starts from). */
export async function fetchDatabaseScript(course) {
  if (fromApi) {
    const res = await fetch(`/api/courses/${course}/database.sql`)
    if (res.ok) return res.text()
  }
  const load = find(databaseFiles, `/${course}/database.sql`)
  return load ? await load() : null
}
