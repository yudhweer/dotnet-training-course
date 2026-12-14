// A course's "kit": the NuGet libraries every C# example of the course uses (like EF Core)
// and the shared code files they are built with (like Shop.cs, in content/<course>/files/).
// Learners see shared files in their own read-only tab next to Program.cs; Run builds them
// together, and Download puts them in the project.
// A web course (the Web API course) also gives each example its requests.http (the requests
// sent to the app when it runs) and, if it has one, its own appsettings.json.
// A self-hosted web course (like SignalR) has no requests.http: each program starts its own
// app, talks to it and stops it.
import { fetchSharedFile } from '@/services/contentService'

const text = (v) => (v == null ? null : Array.isArray(v) ? v.join('\n') + '\n' : String(v))

/**
 * What a C# example of this course is built with, or null if the course has no kit.
 * shared === false: the example brings its own classes, so it gets the libraries but not the files.
 * webFiles: { requests, appsettings } of a web course's example (arrays of lines).
 */
export function courseKit(course, shared = true, webFiles = null) {
  const packages = course?.packages ?? []
  const files = shared === false ? [] : (course?.files ?? [])
  const web = course?.web === true
  const selfHosted = web && course?.selfHosted === true
  if (!packages.length && !files.length && !web) return null
  return {
    course: course.slug,
    shared: shared !== false,
    packages,
    files,
    web,
    selfHosted,
    requests: web && !selfHosted ? text(webFiles?.requests) : null,
    appsettings: web ? text(webFiles?.appsettings) : null,
  }
}

/** A web example's own files, shown in read-only tabs next to Program.cs: [{ name, text, lang }]. */
export const webTabs = (kit) =>
  kit?.web
    ? [
        ...(kit.requests ? [{ name: 'requests.http', text: kit.requests, lang: 'http' }] : []),
        ...(kit.appsettings ? [{ name: 'appsettings.json', text: kit.appsettings, lang: 'json' }] : []),
      ]
    : []

/** The kit's libraries plus the example's own, without repeats. */
export const kitPackages = (kit, packages) => [...new Set([...(kit?.packages ?? []), ...(packages ?? [])])]

const cache = new Map()

/** One shared file's text. */
export function loadSharedFile(course, name) {
  const key = `${course}/${name}`
  if (!cache.has(key)) {
    cache.set(key, fetchSharedFile(course, name).catch((e) => (cache.delete(key), Promise.reject(e))))
  }
  return cache.get(key)
}

/** All of a kit's shared files: [{ name, code }]. */
export const loadKitFiles = (kit) =>
  Promise.all((kit?.files ?? []).map(async (name) => ({ name, code: await loadSharedFile(kit.course, name) })))
