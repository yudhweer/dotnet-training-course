// ─────────────────────────────────────────────────────────────────────────────
// api.js: talking to the .NET backend (the folder backend/, started with "dotnet run").
//
// The website also works without the backend: lessons then come from the JSON files,
// and Run shows a recorded preview. With the backend running you also get Run for real,
// accounts (progress saved on the server) and the admin screens.
// ─────────────────────────────────────────────────────────────────────────────
import { reactive } from 'vue'

// The public copy of the site (npm run build:pages, on GitHub Pages) has no course server, so it doesn't look for one.
const staticSite = import.meta.env.MODE === 'pages'

/** What the backend can do. `checked` turns true once we know. `staticSite`: the public copy, which never has one. */
export const backend = reactive({ checked: staticSite, available: false, canRun: false, canRunSql: false, staticSite })

let checking = null

/** Finds out once whether the backend is running. Waits at most 2.5 seconds. */
export function checkBackend() {
  checking ??= (async () => {
    if (staticSite) return false
    try {
      const res = await fetch('/api/health', { signal: AbortSignal.timeout(2500) })
      const health = res.ok ? await res.json() : null
      backend.available = health?.ok === true
      backend.canRun = backend.available && health.canRun === true
      backend.canRunSql = backend.available && health.canRunSql === true
    } catch {
      backend.available = false
    }
    backend.checked = true
    return backend.available
  })()
  return checking
}

export class ApiError extends Error {
  constructor(message, status, details) {
    super(message)
    this.status = status
    this.details = details // e.g. a list of problems found in a lesson
  }
}

/** Calls the backend and returns the JSON answer. Errors become an ApiError with a readable message. */
export async function api(path, { method = 'GET', body } = {}) {
  let res
  try {
    res = await fetch(path, {
      method,
      credentials: 'same-origin',
      headers: body === undefined ? {} : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new ApiError("Can't reach the course server. Is the backend running (dotnet run in the backend folder)?", 0)
  }
  if (res.status === 204) return null
  const data = await res.json().catch(() => null)
  if (!res.ok) {
    const message =
      data?.error ??
      { 401: 'Please sign in first.', 403: "You don't have access to this.", 404: "That wasn't found.", 429: 'Too many tries. Please wait a minute.' }[res.status] ??
      `The server had a problem (${res.status}).`
    throw new ApiError(message, res.status, data?.problems)
  }
  return data
}
