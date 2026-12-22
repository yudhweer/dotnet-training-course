// The C# runner's web worker: starts .NET (WebAssembly) with the C# compiler, then builds and runs
// programs when the page asks (frontend/src/lib/browserRunner.js). It runs apart from the page, so a
// program stuck in an endless loop never freezes it: the page just ends this worker.
//
// Messages from the page:   { kind: 'run', id, code, args, columns, rows }
// Messages to the page:     { kind: 'status', id, status }          'loading' | 'compiling' | 'running'
//                           { kind: 'compiled', id, ok, ms, messages }
//                           { kind: 'output', id, text, error }
//                           { kind: 'input', id, mode }              the program waits for a 'line' or a 'key'
//                           { kind: 'no-input', id }                 this browser can't pass typing to the program
//                           { kind: 'exit', id, reason, exitCode, ms, message, broken }
//                           { kind: 'tick' }                         twice a second while not busy (see browserRunner.js)
//
// Typing reaches a waiting program through input-sw.js: Console.ReadLine can't wait for a message here
// (the worker is busy running the program), but it can wait for a web request, and the service worker
// answers that request with what the learner typed.
import { dotnet } from './_framework/dotnet.js'

let runner = null // the C# side (Runner in Program.cs), once .NET has started
let starting = null
let runId = null

const post = (message) => postMessage(message)
setInterval(() => post({ kind: 'tick' }), 500)

// The big files have a gzip copy next to them (made by dotnet publish): fetching that and unpacking it here
// downloads about a third as much, on any web server (GitHub Pages doesn't compress them itself).
const PACKED = new Set(['assembly', 'pdb', 'icu', 'dotnetwasm'])

async function fetchPacked(url) {
  if (typeof DecompressionStream === 'undefined') return fetch(url)
  // The file names carry a hash of their contents, so a copy the browser already has is always right.
  const packed = await fetch(url + '.gz', { cache: 'force-cache' }).catch(() => null)
  if (!packed?.ok) return fetch(url)
  const bytes = new Uint8Array(await packed.arrayBuffer())
  // A server that sends .gz files already unpacked (Content-Encoding: gzip) leaves nothing to unpack.
  const body = bytes[0] === 0x1f && bytes[1] === 0x8b ? new Blob([bytes]).stream().pipeThrough(new DecompressionStream('gzip')) : bytes
  return new Response(body, { headers: { 'Content-Type': url.endsWith('.wasm') ? 'application/wasm' : 'application/octet-stream' } })
}

async function start() {
  const runtime = await dotnet
    .withResourceLoader((type, name, defaultUri) => (PACKED.has(type) ? fetchPacked(defaultUri) : null))
    .create()
  runtime.setModuleImports('runner', {
    output: (text, error) => post({ kind: 'output', id: runId, text, error }),
    readLine: () => waitForInput('line'),
    readKey: () => waitForInput('key'),
  })
  const exports = await runtime.getAssemblyExports('BrowserRunner')
  exports.BrowserRunner.Runner.WarmUp()
  runner = exports.BrowserRunner.Runner
}

/** Waits (blocking this worker) until the learner has typed a line or pressed a key. Null: the input has ended. */
function waitForInput(mode) {
  const id = runId
  post({ kind: 'input', id, mode })
  for (;;) {
    const request = new XMLHttpRequest()
    request.open('GET', `input?run=${encodeURIComponent(id)}&t=${Date.now()}`, false)
    try {
      request.send()
    } catch {
      request.abort()
    }
    // No answer from input-sw.js (it isn't installed, as in some private windows): the page stops the program.
    if (request.getResponseHeader('X-Runner-Input') !== 'yes') {
      post({ kind: 'no-input', id })
      return null
    }
    if (request.status === 200) return request.responseText
    if (request.status === 205) return null // Ctrl+Z: the end of the input
    // 204: nothing typed yet. Ask again.
  }
}

self.onmessage = async ({ data }) => {
  if (data?.kind !== 'run') return
  const id = (runId = data.id)
  try {
    if (!runner) {
      post({ kind: 'status', id, status: 'loading' })
      await (starting ??= start())
    }
    post({ kind: 'status', id, status: 'compiling' })
    const built = JSON.parse(runner.Compile(data.code))
    post({ kind: 'compiled', id, ok: built.ok, ms: built.ms, messages: built.messages })
    if (!built.ok) return post({ kind: 'exit', id, reason: 'compile-error' })
    post({ kind: 'status', id, status: 'running' })
    const started = performance.now()
    const exitCode = await runner.RunAsync(data.args ?? [], data.columns ?? 80, data.rows ?? 25)
    post({ kind: 'exit', id, reason: 'finished', exitCode, ms: Math.round(performance.now() - started) })
  } catch (err) {
    console.error(err)
    // .NET itself stopped (the program recursed too deep, say) or never started: this worker can't be used again.
    const message = runner
      ? `The program crashed the runner${/call stack|recursion/i.test(String(err)) ? ' (endless recursion?)' : ''}`
      : `Couldn't load C# into this browser (${err?.message ?? err})`
    post({ kind: 'exit', id, reason: 'crashed', message, broken: true })
  }
}
