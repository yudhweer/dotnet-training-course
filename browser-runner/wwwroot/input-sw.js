// Passes what the learner types to a C# program running in the browser (see worker.js).
// When the program calls Console.ReadLine, the worker asks for <this folder>/input?run=<id> and waits.
// This service worker holds that request until the page sends the typed line (a message
// { run, text }; text null = the input has ended), then answers it. Its scope is only this folder,
// so it never touches the rest of the site.
const waiting = new Map() // run id → function that answers the waiting request
const typed = new Map() // run id → lines typed before the program asked for them

self.addEventListener('install', () => self.skipWaiting())
self.addEventListener('activate', (event) => event.waitUntil(self.clients.claim()))

self.addEventListener('message', (event) => {
  const { run, text } = event.data ?? {}
  if (!run) return
  const answer = waiting.get(run)
  if (answer) {
    waiting.delete(run)
    answer(text)
  } else {
    if (!typed.has(run)) typed.set(run, [])
    typed.get(run).push(text)
  }
})

const reply = (status, text = null) =>
  new Response(status === 200 ? text : null, {
    status,
    headers: { 'Content-Type': 'text/plain; charset=utf-8', 'Cache-Control': 'no-store', 'X-Runner-Input': 'yes' },
  })

self.addEventListener('fetch', (event) => {
  const url = new URL(event.request.url)
  if (url.pathname !== new URL('input', self.registration.scope).pathname) return
  const run = url.searchParams.get('run')
  event.respondWith(
    new Promise((resolve) => {
      const answer = (text) => resolve(text === null || text === undefined ? reply(205) : reply(200, text))
      const early = typed.get(run)
      if (early?.length) return answer(early.shift())
      // Nothing yet: wait, but answer "nothing yet" (204) after 20 seconds so the browser never gives up on
      // the request; the worker then simply asks again.
      const timer = setTimeout(() => {
        if (waiting.get(run) === done) waiting.delete(run)
        resolve(reply(204))
      }, 20000)
      const done = (text) => {
        clearTimeout(timer)
        answer(text)
      }
      waiting.set(run, done)
    }),
  )
})
