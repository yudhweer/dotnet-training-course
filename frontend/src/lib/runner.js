// ─────────────────────────────────────────────────────────────────────────────
// runner.js: Run for real. Sends code to the backend, which compiles it and runs it in a
// real Windows console. What the program prints streams back here, and what you type in
// the terminal goes to the program. One live connection (SignalR) is shared by every terminal.
// ─────────────────────────────────────────────────────────────────────────────
let connecting = null
const handlers = new Map() // runId → function(event)
let counter = 0

async function connection() {
  connecting ??= (async () => {
    const signalR = await import('@microsoft/signalr')
    const conn = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/run')
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build()
    conn.on('run', (event) => handlers.get(event.runId)?.(event))
    // If the connection drops, every run on it has ended.
    conn.onreconnecting(() => {
      for (const [runId, handle] of handlers) handle({ runId, kind: 'exit', reason: 'disconnected' })
    })
    await conn.start()
    return conn
  })().catch((err) => {
    connecting = null
    throw err
  })
  return connecting
}

/**
 * Starts a run. onEvent gets every event for it:
 *   { kind: 'status', status }               'libraries' | 'waiting' | 'compiling' | 'running'
 *   { kind: 'compiled', ok, ms, messages }   compiler errors and warnings
 *   { kind: 'output', text }                 what the program drew (terminal text with colours)
 *   { kind: 'exit', reason, exitCode, ms, message }
 * Returns controls for this run: input(keys), resize(columns, rows), stop().
 */
export async function startRun({ code, args = null, packages = null, course = null, shared = null, requests = null, appsettings = null, columns = 80, rows = 14 }, onEvent) {
  const conn = await connection()
  const runId = `run-${Date.now()}-${++counter}`
  // The backend runs one program per connection: starting this one stops any other, which then gets its own exit event.
  handlers.set(runId, (event) => {
    if (event.kind === 'exit') handlers.delete(runId)
    onEvent(event)
  })
  // course: the course's libraries and shared files (like Shop.cs) are built in too, unless shared is false.
  // requests, appsettings: a web course's requests.http and appsettings.json.
  await conn.invoke('Run', { runId, code, args, packages, columns, rows, course, shared, requests, appsettings })
  const live = () => handlers.has(runId)
  return {
    input: (keys) => live() && conn.invoke('Input', keys).catch(() => {}),
    resize: (c, r) => live() && conn.invoke('Resize', c, r).catch(() => {}),
    stop: () => live() && conn.invoke('Stop').catch(() => {}),
  }
}

/** Turns an exit event into a short sentence for the terminal's title bar. */
export function describeExit(e) {
  const time = e.ms != null ? ` in ${e.ms < 1000 ? `${e.ms} ms` : `${(e.ms / 1000).toFixed(1)} s`}` : ''
  switch (e.reason) {
    case 'finished':
      return e.exitCode === 0 ? `Finished${time}` : `Stopped with an error (exit code ${e.exitCode})`
    case 'compile-error':
      return "Didn't run: fix the errors above first"
    case 'stopped':
      return 'Stopped'
    case 'cpu-limit':
      return 'Stopped: it kept the processor busy for too long (an endless loop?)'
    case 'time-limit':
      return 'Stopped: it ran for too long'
    case 'output-limit':
      return 'Stopped: it printed too much (an endless loop?)'
    case 'disconnected':
      return 'Lost the connection to the course server'
    default:
      return e.message ?? "Couldn't run it"
  }
}
