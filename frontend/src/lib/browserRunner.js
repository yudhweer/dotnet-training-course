// ─────────────────────────────────────────────────────────────────────────────
// browserRunner.js: Run for real without the course server (as on the public site). The program is
// built and run in this browser: .NET and the C# compiler, compiled to WebAssembly, in a web worker
// (public/csharp-runner/, built from the browser-runner/ folder with "npm run build:runner").
// It sends the same events as runner.js, so the live terminal shows both the same way. Like a
// terminal, it shows what the learner types and sends a line to the program when they press Enter.
// ─────────────────────────────────────────────────────────────────────────────

const FOLDER = `${import.meta.env.BASE_URL}csharp-runner/`

/** Whether this copy of the site has the runner: vite.config.js checks for public/csharp-runner/. */
export const browserRunnerBuilt = __BROWSER_RUNNER__

/**
 * Whether code can run in this browser: a C# console program on its own. Not one that needs NuGet
 * libraries, a course's shared files or a web server: those need the course server, or dotnet run.
 */
export function canRunInBrowser({ packages = null, kit = null } = {}) {
  return browserRunnerBuilt && !kit && !packages?.length && typeof Worker !== 'undefined' && typeof WebAssembly === 'object'
}

// The same limits as the course server's (backend/appsettings.json, "Runner"). A browser can't measure
// processor time, so "busy" is how long the program has run without a break (see the watchdog below).
const LIMITS = { busySeconds: 10, minutes: 5, outputCharacters: 200_000 }

let worker = null // reused from run to run, until a program has to be stopped by ending it
let listener = null // the run that gets the worker's messages
let current = null // that run's controls
let counter = 0

function getWorker() {
  if (!worker) {
    worker = new Worker(FOLDER + 'worker.js', { type: 'module' })
    worker.onmessage = ({ data }) => listener?.(data)
    worker.onerror = () => listener?.({ kind: 'fatal' }) // its files couldn't be loaded
  }
  return worker
}

function endWorker() {
  worker?.terminate()
  worker = null
}

// The service worker that passes typing to a waiting program (see csharp-runner/input-sw.js).
// The program's worker is only connected to it if the service worker was running first.
let inputService = null
function inputWorker() {
  inputService ??= (async () => {
    if (!navigator.serviceWorker) return null
    try {
      const registration = await navigator.serviceWorker.register(FOLDER + 'input-sw.js', { scope: FOLDER })
      const sw = registration.installing ?? registration.waiting ?? registration.active
      if (sw && sw.state !== 'activated') {
        await new Promise((resolve) => {
          sw.addEventListener('statechange', () => sw.state !== 'installing' && sw.state !== 'installed' && sw.state !== 'activating' && resolve())
          setTimeout(resolve, 5000)
        })
      }
      return registration
    } catch {
      return null // not allowed here (some private windows): programs still run, but can't be typed to
    }
  })()
  return inputService
}

// One key from what the terminal sends: Enter as \r\n (a paste), an escape sequence (arrows) or one character.
const KEY = /^(\r\n|\x1b\[[0-9;]*[A-Za-z~]|\x1bO[A-Za-z]|\x1b|[\s\S])/u

/**
 * Builds and runs a C# program in this browser. onEvent gets the same events as runner.js's startRun:
 *   { kind: 'status', status }               'loading' (the first time) | 'compiling' | 'running'
 *   { kind: 'compiled', ok, ms, messages }   compiler errors and warnings
 *   { kind: 'output', text }                 what the program printed, and the learner's typing
 *   { kind: 'exit', reason, exitCode, ms, message }
 * Returns controls for this run: input(keys), resize(columns, rows), stop().
 * Like the course server, it runs one program at a time: starting one stops any other.
 */
export async function startBrowserRun({ code, args = null, columns = 80, rows = 14 }, onEvent) {
  current?.stop()
  const registration = await inputWorker()
  const id = `run-${Date.now()}-${++counter}`
  const started = performance.now()
  let ended = false
  let running = false
  let lastTick = started // the worker's last sign of life (see the watchdog)
  let printed = 0
  let wanted = null // 'line' or 'key' while the program waits for the learner
  let line = '' // the line being typed
  let ahead = '' // keys typed before the program asked for them

  const show = (text) => onEvent({ kind: 'output', text })
  const send = (text) => {
    lastTick = performance.now()
    registration?.active?.postMessage({ run: id, text })
  }

  function finish(event, { kill = false } = {}) {
    if (ended) return
    ended = true
    clearInterval(watchdog)
    if (listener === handle) listener = null
    if (current === controls) current = null
    if (kill || event.broken) endWorker() // a stuck or broken worker can only be ended; the next run starts a new one
    onEvent(event)
  }

  // Typing, as a terminal handles it: characters show as you type, Backspace takes one back, and Enter sends the line.
  function take(keys) {
    ahead += keys
    while (wanted && ahead) {
      const [key] = ahead.match(KEY)
      ahead = ahead.slice(key.length)
      if (wanted === 'key') {
        wanted = null
        send(key === '\r\n' ? '\r' : key)
      } else if (key === '\r' || key === '\n' || key === '\r\n') {
        show('\r\n')
        wanted = null
        send(line)
        line = ''
      } else if (key === '\x7f' || key === '\b') {
        if (line) {
          line = [...line].slice(0, -1).join('')
          show('\b \b')
        }
      } else if ((key === '\x1a' || key === '\x04') && !line) {
        // Ctrl+Z (or Ctrl+D): the end of the input, so Console.ReadLine() returns null.
        show('^Z\r\n')
        wanted = null
        send(null)
      } else if (key >= ' ' && key !== '\x7f' && !key.startsWith('\x1b')) {
        line += key
        show(key)
      }
    }
  }

  function handle(e) {
    if (e.kind === 'tick') return void (lastTick = performance.now())
    if (e.kind === 'fatal') return finish({ kind: 'exit', reason: 'crashed', message: "Couldn't start C# in this browser" }, { kill: true })
    if (e.id !== id) return
    switch (e.kind) {
      case 'status':
        running = e.status === 'running'
        lastTick = performance.now()
        onEvent(e)
        break
      case 'compiled':
        onEvent(e)
        break
      case 'output':
        printed += e.text.length
        show(e.text.replace(/\r?\n/g, '\r\n'))
        if (printed > LIMITS.outputCharacters) finish({ kind: 'exit', reason: 'output-limit' }, { kill: true })
        break
      case 'input':
        wanted = e.mode
        take('')
        break
      case 'no-input':
        finish(
          { kind: 'exit', reason: 'no-input', message: "Stopped: this browser can't pass what you type to the program (a private window?)" },
          { kill: true },
        )
        break
      case 'exit':
        finish(e)
        break
    }
  }

  // The worker says it's alive twice a second, but only between pieces of work: a program in an endless
  // loop never lets it. Waiting for the learner to type doesn't count.
  const watchdog = setInterval(() => {
    const now = performance.now()
    if (now - started > LIMITS.minutes * 60_000) finish({ kind: 'exit', reason: 'time-limit' }, { kill: true })
    else if (running && !wanted && now - lastTick > LIMITS.busySeconds * 1000) finish({ kind: 'exit', reason: 'cpu-limit' }, { kill: true })
  }, 1000)

  const controls = {
    input(keys) {
      if (ended) return
      if (keys.includes('\x03')) return controls.stop() // Ctrl+C stops the program, as in a terminal
      take(keys)
    },
    resize() {}, // a running program reads the size once, when it starts
    stop: () => finish({ kind: 'exit', reason: 'stopped' }, { kill: true }),
  }
  current = controls
  listener = handle
  getWorker().postMessage({ kind: 'run', id, code, args: args ?? [], columns, rows })
  return controls
}
