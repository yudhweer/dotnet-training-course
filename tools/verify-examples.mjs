#!/usr/bin/env node
// ─────────────────────────────────────────────────────────────────────────────
// verify-examples.mjs: runs every example that has an "output" and checks that it
// really gives those lines. This keeps the Run button honest.
//
// Usage (from the repo root):
//   node tools/verify-examples.mjs content/csharp/modules/01-getting-started.json
//   node tools/verify-examples.mjs content/csharp/modules/*.json content/sql/modules/*.json
//   node tools/verify-examples.mjs --quiz-only content/csharp/modules/*.json   (just the quizzes)
//
// C# needs the .NET SDK: each example is pasted into Program.cs of a temporary console
// project and run with `dotnet run`. A course's own libraries ("packages" in course.json) are
// added, and its shared files ("files", like Shop.cs) sit next to Program.cs unless the example
// says "shared": false. Database files (*.db) left by an earlier example are removed first, so
// each example starts like the Run button does: in a fresh folder.
// A web course ("web": true in course.json, the Web API course) builds each example as an
// ASP.NET Core app, with its requests.http and appsettings.json next to Program.cs, plus the
// platform's request sender (backend/Running/Web/WebRequests.cs). The app starts, the requests
// are sent, the responses printed, and the app stops: the same as the Run button.
// A self-hosted web course ("selfHosted": true, like SignalR) gets the same project, but the
// program starts its own app and talks to it, so no requests are sent (SelfHosted.cs tells
// the request sender to stand aside, like the marker the course site adds).
// SQL needs SQL Server LocalDB and a built backend (cd backend; dotnet build): every SQL
// example of a file is run by the backend (dotnet CoursePlatform.dll --run-sql), each on a
// fresh copy of the course's practice database, exactly like the Run button does.
// ─────────────────────────────────────────────────────────────────────────────
import { readFileSync, writeFileSync, mkdtempSync, rmSync, readdirSync } from 'node:fs'
import { spawnSync } from 'node:child_process'
import { tmpdir } from 'node:os'
import { join, basename, dirname, resolve } from 'node:path'
import { existsSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

const repo = resolve(dirname(fileURLToPath(import.meta.url)), '..')

// --quiz-only: check just the quiz questions (much faster than every example).
const quizOnly = process.argv.includes('--quiz-only')
const files = process.argv.slice(2).filter((a) => !a.startsWith('--'))
if (!files.length) {
  console.error('Usage: node tools/verify-examples.mjs <module.json> [more.json ...]')
  process.exit(1)
}

// Editors can hook their own build steps into every build (VS Code's C# Dev Kit sets these in its
// terminals). Its hook needs a newer .NET than the examples build with, so the checker leaves them out.
const EDITOR_HOOKS = ['CustomAfterMicrosoftCommonTargets', 'CustomAfterMicrosoftCommonCrossTargetingTargets', 'EnableProjectDataOnBuild', 'EnableProjectDataInProjectFolder']
const env = { ...process.env, DOTNET_NOLOGO: '1', DOTNET_CLI_TELEMETRY_OPTOUT: '1' }
for (const name of EDITOR_HOOKS) delete env[name]
const lines = (v) => (Array.isArray(v) ? v.join('\n') : (v ?? ''))
const normalise = (text) => text.replace(/\r/g, '').split('\n').map((l) => l.trimEnd()).join('\n').trimEnd()

/**
 * Output may mark what the user types with {{double braces}}, e.g. "Your name? {{Asha}}".
 * The typed values become keyboard input (one per line), and they are removed from the
 * expected output, because a program's output never contains what the user typed.
 */
function splitInput(output, input) {
  const text = lines(output)
  if (!text.includes('{{')) return { expected: text, stdin: lines(input) }
  const typed = [...text.matchAll(/\{\{(.*?)\}\}/g)].map((m) => m[1])
  return { expected: text.replace(/\{\{.*?\}\}(\n|$)/g, ''), stdin: typed.join('\n') + '\n' }
}

/**
 * Every C# example in a content file: topics, practice solution, finish-line steps.
 * Examples WITH "output" must print exactly that. Examples WITHOUT it must still
 * build and run without errors, unless marked "fragment": true (a piece of code
 * that isn't a whole program on its own).
 */
function examplesIn(json, language = 'csharp') {
  const list = []
  if (language !== 'csharp') {
    // A SQL course can still have C# topics (lang: "csharp"); its practice and quiz are SQL.
    for (const t of json.topics ?? []) {
      if (t.code && !t.fragment && t.lang === 'csharp') list.push({ name: `topic: ${t.slug}`, code: t.code, output: t.output, input: t.input, args: t.args, anyOrder: t.anyOrder, packages: t.packages, allowWarnings: t.allowWarnings, shared: t.shared })
    }
    return list
  }
  for (const t of json.topics ?? []) {
    if (t.code && !t.fragment && (t.lang ?? 'csharp') === 'csharp') list.push({ name: `topic: ${t.slug}`, code: t.code, output: t.output, input: t.input, args: t.args, anyOrder: t.anyOrder, packages: t.packages, allowWarnings: t.allowWarnings, shared: t.shared, requests: t.requests, appsettings: t.appsettings })
  }
  const p = json.practice
  if (p?.solution && p.output && !p.fragment) list.push({ name: 'practice solution', code: p.solution, output: p.output, input: p.input, anyOrder: p.anyOrder, packages: p.packages, shared: p.shared, requests: p.requests, appsettings: p.appsettings })
  // A web practice's starting code must at least build and run (with the practice's requests).
  if (p?.starter && p.requests && !p.fragment) list.push({ name: 'practice starter (builds and runs)', code: p.starter, packages: p.packages, shared: p.shared, requests: p.requests, appsettings: p.appsettings })
  for (const [i, s] of (json.steps ?? []).entries()) {
    if (s.code && s.output && (s.lang ?? 'csharp') === 'csharp' && !s.fragment) list.push({ name: `step ${i + 1}: ${s.title}`, code: s.code, output: s.output, input: s.input, anyOrder: s.anyOrder, shared: s.shared, packages: s.packages, requests: s.requests, appsettings: s.appsettings })
  }
  // Quiz questions with code: "runs" means the right answer is exactly what the code prints;
  // other code (not "fails", not "fragment") must at least build and run.
  for (const [i, q] of (json.quiz ?? []).entries()) {
    if (!q.code || q.fails || q.fragment) continue
    if (q.runs) list.push({ name: `quiz ${i + 1}: the right answer is ${q.status ? 'the status the app answers with' : q.body ? 'what the app answers' : 'what the code prints'}`, code: q.code, output: String(q.options?.[q.answer] ?? '').split('\n'), shared: q.shared, requests: q.requests, status: q.status, body: q.body })
    else list.push({ name: `quiz ${i + 1}: the code runs`, code: q.code, shared: q.shared, requests: q.requests })
  }
  return list
}

/**
 * Checks each quiz question's shape: 3 to 5 different options, one valid answer,
 * a "why", and (if given) a topic slug that exists in this module.
 */
function quizProblems(json, file) {
  const problems = []
  if (!json.quiz) return problems
  let topics = null
  try {
    const course = JSON.parse(readFileSync(join(dirname(file), '..', 'course.json'), 'utf8'))
    const slug = basename(file, '.json').replace(/^\d+-/, '')
    topics = new Set(course.modules.find((m) => m.slug === slug)?.topics.map((t) => t.slug) ?? [])
  } catch {}
  json.quiz.forEach((q, i) => {
    const at = `quiz ${i + 1}`
    if (!q.q?.trim()) problems.push(`${at}: no question text`)
    if (!Array.isArray(q.options) || q.options.length < 3 || q.options.length > 5) problems.push(`${at}: needs 3 to 5 options`)
    else if (new Set(q.options).size !== q.options.length) problems.push(`${at}: two options are the same`)
    if (!Number.isInteger(q.answer) || q.answer < 0 || q.answer >= (q.options?.length ?? 0)) problems.push(`${at}: "answer" must be the index of the right option`)
    if (!q.why?.trim()) problems.push(`${at}: no "why" explanation`)
    if (q.topic && topics && !topics.has(q.topic)) problems.push(`${at}: topic "${q.topic}" is not in this module`)
    if ((q.runs || q.fails) && !q.code) problems.push(`${at}: "runs"/"fails" needs code`)
    if (q.status && (!q.runs || !q.requests)) problems.push(`${at}: "status" also needs "runs" and "requests"`)
    if (q.body && (!q.runs || !q.requests)) problems.push(`${at}: "body" also needs "runs" and "requests"`)
    if (q.body && q.status) problems.push(`${at}: choose "status" or "body", not both`)
    if (q.options?.some((o) => /\b(all|none) of the above\b/i.test(o))) problems.push(`${at}: options are shuffled, so "all/none of the above" doesn't work`)
  })
  return problems
}

/**
 * The course site's runner runs programs on the .NET version the backend runs on: its TargetFramework
 * (like net10.0), or, when the backend rolls forward (<RollForward>LatestMajor</RollForward>), the newest
 * .NET installed. The examples are checked on that same version, with the newest installed SDK of it,
 * even when a newer SDK is the computer's default.
 */
const backendProject = readFileSync(join(repo, 'backend', 'CoursePlatform.csproj'), 'utf8')
const targetMajor = Number(/<TargetFramework>net(\d+)\./.exec(backendProject)[1])
const installedMajors = [...(spawnSync('dotnet', ['--list-runtimes'], { encoding: 'utf8' }).stdout ?? '')
  .matchAll(/^Microsoft\.AspNetCore\.App (\d+)\.\d+\.\d+ /gm)].map((m) => Number(m[1]))
const runnerMajor = /<RollForward>LatestMajor<\/RollForward>/i.test(backendProject)
  ? Math.max(targetMajor, ...installedMajors)
  : targetMajor
const globalJson = JSON.stringify({ sdk: { version: `${runnerMajor}.0.100`, rollForward: 'latestFeature' } }, null, 2) + '\n'

/**
 * A fresh project in a temp folder: a console app, or (web) an ASP.NET Core app like
 * `dotnet new webapi` makes, on the runner's .NET version.
 */
function newProject(web = false, selfHosted = false) {
  const dir = mkdtempSync(join(tmpdir(), 'csharp-verify-'))
  writeFileSync(join(dir, 'global.json'), globalJson)
  const made = spawnSync('dotnet', ['new', 'console', '-n', 'Verify', '-o', '.', '--force'], { cwd: dir, env, encoding: 'utf8' })
  if (made.status !== 0) {
    console.error('Could not create a test project. Is the .NET SDK installed?\n' + made.stderr)
    process.exit(1)
  }
  if (web) {
    const csproj = join(dir, 'Verify.csproj')
    writeFileSync(csproj, readFileSync(csproj, 'utf8').replace('Sdk="Microsoft.NET.Sdk"', 'Sdk="Microsoft.NET.Sdk.Web"').replace(/\s*<OutputType>Exe<\/OutputType>/, '')
      // The site's runner names every program "Program"; ASP.NET Core shows the name (like the OpenAPI title).
      .replace('<PropertyGroup>', '<PropertyGroup>\n    <AssemblyName>Program</AssemblyName>'))
    writeFileSync(join(dir, 'WebRequests.cs'), readFileSync(join(repo, 'backend', 'Running', 'Web', 'WebRequests.cs'), 'utf8'))
    if (selfHosted) writeFileSync(join(dir, 'SelfHosted.cs'), SELF_HOSTED_MARKER + '\n')
  }
  return dir
}

// The same line as CSharpCompiler.SelfHostedMarker in the backend.
const SELF_HOSTED_MARKER = '[assembly: global::System.Reflection.AssemblyMetadata("CoursePlatform.SelfHosted", "true")]'

const plainProjects = {}
const work = (web = false, selfHosted = false) =>
  (plainProjects[selfHosted ? 'self' : web ? 'web' : 'console'] ??= newProject(web, selfHosted))

/**
 * Examples with "packages": ["AutoMapper@17.0.0", ...] run in their own project with
 * those NuGet packages added. The project gets its own nuget.config pointing at
 * nuget.org, so the check works even on a machine whose NuGet setup lacks it, and
 * nothing outside the temp folder is changed.
 */
const packageProjects = new Map()
function projectFor(packages, web = false, selfHosted = false) {
  if (!packages?.length) return work(web, selfHosted)
  const key = [...packages].sort().join(' ') + (selfHosted ? ' +self' : web ? ' +web' : '')
  if (packageProjects.has(key)) return packageProjects.get(key)
  const dir = newProject(web, selfHosted)
  writeFileSync(join(dir, 'nuget.config'),
    '<?xml version="1.0" encoding="utf-8"?>\n<configuration>\n  <packageSources>\n' +
    '    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />\n' +
    '  </packageSources>\n</configuration>\n')
  for (const spec of packages) {
    const [name, version] = spec.split('@')
    const add = spawnSync('dotnet', ['add', dir, 'package', name, ...(version ? ['--version', version] : [])], { cwd: dir, env, encoding: 'utf8' })
    if (add.status !== 0) {
      console.error(`Could not add the NuGet package ${spec}:\n${add.stdout}\n${add.stderr}`)
      process.exit(1)
    }
    for (const w of new Set(add.stdout.match(/warning [A-Z]+\d+: [^[\r\n]+/g) ?? [])) console.log(`  ⚠ package ${spec}: ${w.trim()}`)
  }
  packageProjects.set(key, dir)
  return dir
}

// Code lines longer than this need sideways scrolling in the lesson's code box.
const MAX_LINE = 76

/** Warn about long lines in every code block (C#, SQL and terminal), so code fits on screen. */
function warnLongLines(json) {
  const blocks = [
    ...(json.topics ?? []).filter((t) => !t.longLinesOk).map((t) => [`topic: ${t.slug}`, t.code]),  // longLinesOk: a terminal command that must stay on one line
    ...(json.topics ?? []).flatMap((t) => (t.steps ?? []).map((s, i) => [`topic: ${t.slug}, step ${i + 1}`, s.code])),
    ['practice starter', json.practice?.starter],
    ['practice solution', json.practice?.solution],
    ...(json.steps ?? []).map((s, i) => [`step ${i + 1}`, s.longLinesOk ? null : s.code]),
    ...(json.quiz ?? []).map((q, i) => [`quiz ${i + 1}`, q.code]),
    ...(json.topics ?? []).map((t) => [`topic: ${t.slug}, requests.http`, t.requests]),
    ['practice requests.http', json.practice?.requests],
    ...(json.steps ?? []).map((s, i) => [`step ${i + 1}, requests.http`, s.requests]),
  ]
  for (const [name, code] of blocks) {
    if (!code) continue
    lines(code).split('\n').forEach((line, i) => {
      if (line.length > MAX_LINE) console.log(`  ⚠ ${name}, line ${i + 1} is ${line.length} characters (keep it to ${MAX_LINE} so it fits without scrolling)`)
    })
  }
}

/**
 * A switched-off line such as   // p.pin = 5;   // error: pin is private
 * claims that the line fails. Each one is switched back on, and the program must
 * then really fail: either it won't build, or it stops with an exception.
 */
function claimsIn(json, language = 'csharp') {
  const list = []
  if (language !== 'csharp') return list
  for (const t of json.topics ?? []) {
    if (!t.code || t.fragment || (t.lang ?? 'csharp') !== 'csharp') continue
    t.code.forEach((line, i) => {
      const m = line.match(/^(\s*)\/\/\s?(.+?[;}])\s+\/\/.*\b(error|stops?)\b/i)
      if (!m) return
      const code = [...t.code]
      code[i] = m[1] + m[2]
      list.push({ name: `topic: ${t.slug}, switched-off line ${i + 1} really fails`, code, args: t.args, output: t.output, input: t.input, packages: t.packages, shared: t.shared, requests: t.requests, appsettings: t.appsettings })
    })
  }
  // A quiz question marked "fails" says its code won't build or stops with an error.
  for (const [i, q] of (json.quiz ?? []).entries()) {
    if (q.code && q.fails) list.push({ name: `quiz ${i + 1}: the code really fails, as the answer says`, code: q.code, shared: q.shared, requests: q.requests })
  }
  return list
}

/**
 * Paste the code into Program.cs and run it. cwd = the temp project, so files never touch this repo.
 * course: the course's libraries and shared files (see courseOf), added like the Run button does.
 */
function runProgram(ex, course = {}) {
  const packages = [...new Set([...(course.packages ?? []), ...(ex.packages ?? [])])]
  const web = !!course.web
  const selfHosted = web && !!course.selfHosted
  const dir = projectFor(packages, web, selfHosted)
  const shared = ex.shared === false ? [] : (course.files ?? [])
  const keep = (f) => f === 'Program.cs' || (web && f === 'WebRequests.cs') || (selfHosted && f === 'SelfHosted.cs') || shared.some((s) => s.name === f)
  for (const f of readdirSync(dir)) {
    const stale = /\.db(-shm|-wal|-journal)?$/i.test(f) || (f.endsWith('.cs') && !keep(f)) || f === 'requests.http' || f === 'appsettings.json'
    if (stale) rmSync(join(dir, f), { force: true })
  }
  for (const f of shared) writeFileSync(join(dir, f.name), f.code)
  writeFileSync(join(dir, 'Program.cs'), lines(ex.code) + '\n')
  if (web) {
    if (ex.requests && !selfHosted) writeFileSync(join(dir, 'requests.http'), lines(ex.requests) + '\n')
    writeFileSync(join(dir, 'appsettings.json'), ex.appsettings ? lines(ex.appsettings) + '\n' : DEFAULT_APPSETTINGS)
  }
  const { expected, stdin } = splitInput(ex.output, ex.input)
  const runArgs = ['run', '--project', dir, '--no-launch-profile', ...(ex.args?.length ? ['--', ...ex.args] : [])]
  const run = spawnSync('dotnet', runArgs, { cwd: dir, env, encoding: 'utf8', input: stdin, timeout: 120_000 })
  if (web) {
    run.stdout = webNormalise(run.stdout ?? '')
    if (ex.status) run.stdout = statusLines(run.stdout)
    else if (ex.body) run.stdout = bodyLines(run.stdout)
  }
  return { run, wanted: web ? webNormalise(expected) : expected }
}

// appsettings.json of a new `dotnet new webapi` project (the same as WebFiles.DefaultAppsettings in the backend).
const DEFAULT_APPSETTINGS = `{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
`

/**
 * Values a web app makes new on every run (signed tokens, trace and span ids, Kestrel connection ids,
 * GUIDs, timings like "9.68ms", timestamps and durations) become placeholders, so a lesson's recorded output still matches. Bare trace and span ids
 * must contain a letter, so plain numbers stay. The same rules as ExampleChecker.WebNormalise.
 */
const webNormalise = (text) =>
  text
    .replace(/eyJ[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]+/g, '<a JWT>')
    .replace(/\b00-[0-9a-f]{32}-[0-9a-f]{16}-0[01]\b/g, '<a trace id>')
    .replace(/\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b/g, '<a GUID>')
    .replace(/\b(?=[0-9]*[a-f])[0-9a-f]{32}\b/g, '<a trace id>')
    .replace(/\b(?=[0-9]*[a-f])[0-9a-f]{16}\b/g, '<a span id>')
    .replace(/\b0H[0-9A-V]{11}\b/g, '<a connection id>')
    .replace(/\b\d+(?:\.\d+)?\s?ms\b/g, '<a time>')
    .replace(/\b\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})?/g, '<a time>')
    .replace(/\b\d{2}:\d{2}:\d{2}\.\d{7}\b/g, '<a time>')

/** "status": true quiz questions compare just the status line of each response: "404 Not Found". */
const statusLines = (text) =>
  text.replace(/\r/g, '').split('\n').filter((l) => l.startsWith('HTTP/1.1 ')).map((l) => l.slice(9).trimEnd()).join('\n')

/**
 * "body": true quiz questions compare just the body of each response, one after another.
 * A response is the lines from its "> GET …" line: status line and headers, an empty line, the body.
 */
function bodyLines(text) {
  const bodies = []
  let body = null
  let inHeaders = false
  const finish = (b) => b.join('\n').replace(/^\n+|\n+$/g, '')
  for (const raw of text.replace(/\r/g, '').split('\n')) {
    const line = raw.trimEnd()
    if (line.startsWith('> ')) {
      if (body) bodies.push(finish(body))
      body = []
      inHeaders = true
    } else if (!body) continue
    else if (inHeaders) inHeaders = line.length > 0
    else body.push(line)
  }
  if (body) bodies.push(finish(body))
  return bodies.join('\n')
}

// ── SQL ──────────────────────────────────────────────────────────────────────

/** The course a content file belongs to: its folder, the language of its examples, and its libraries and shared files. */
function courseOf(file) {
  try {
    const dir = resolve(dirname(file), '..')
    const course = JSON.parse(readFileSync(join(dir, 'course.json'), 'utf8'))
    const files = (course.files ?? []).map((name) => ({ name, code: readFileSync(join(dir, 'files', name), 'utf8') }))
    return { slug: basename(dir), language: course.language ?? 'csharp', packages: course.packages ?? [], files, web: course.web === true, selfHosted: course.selfHosted === true }
  } catch {
    return { slug: null, language: 'csharp', packages: [], files: [], web: false }
  }
}

const isSqlError = (line) => /^(Msg \d+, Level (1[1-9]|2\d), State \d+.*|Stopped)$/.test(line)
const sqlNormalise = (text) => normalise(text).replace(/Process ID \d+/g, 'Process ID N')

/** The values in a SQL result: one line per row, cells joined by ", ", plus messages (the same as frontend/src/lib/sqlResults.js). */
function sqlValues(out) {
  const values = []
  for (let i = 0; i < out.length; i++) {
    const line = out[i]
    if (line === '' || line.startsWith('-- Step ') || /^\(\d+ rows? affected\)$/.test(line) || line === 'Commands completed successfully.') continue
    if (i + 1 < out.length && /^-+(?: {2}-+)*$/.test(out[i + 1])) {
      const cols = [...out[i + 1].matchAll(/-+/g)].map((m) => [m.index, m[0].length])
      let j = i + 2
      for (; j < out.length && out[j] !== ''; j++) values.push(cols.map(([s, w]) => out[j].slice(s, s + w).trimEnd()).join(', '))
      i = j
      continue
    }
    if (isSqlError(line) || line.startsWith('Msg ')) {
      values.push(out[i + 1] ?? '')
      i++
      continue
    }
    values.push(line)
  }
  return values.join('\n')
}

/**
 * Every SQL example in a file. Topics and the practice solution must give exactly their output;
 * code without output must run without errors. A capstone step runs after the steps before it.
 * A switched-off line like   -- INSERT INTO ...;   -- error: ...   is switched on and must fail.
 */
function sqlJobsIn(json) {
  const jobs = []
  const isSqlTopic = (t) => (t.code || t.steps) && !t.fragment && (t.lang ?? 'sql') === 'sql'
  for (const t of json.topics ?? []) {
    if (!isSqlTopic(t)) continue
    jobs.push({ name: `topic: ${t.slug}`, code: t.code ?? null, steps: t.steps ?? null, output: t.output })
    ;(t.code ?? []).forEach((line, i) => {
      const m = line.match(/^(\s*)--\s?(.+?;)\s+--.*\b(error|fails?)\b/i)
      if (!m) return
      const code = [...t.code]
      code[i] = m[1] + m[2]
      jobs.push({ name: `topic: ${t.slug}, switched-off line ${i + 1} really fails`, code, mustFail: true })
    })
  }
  const p = json.practice
  if (p?.solution) jobs.push({ name: 'practice solution', code: p.solution, output: p.output })
  const setup = []
  for (const [i, s] of (json.steps ?? []).entries()) {
    if (!s.code || (s.lang ?? 'sql') !== 'sql') continue
    jobs.push({ name: `step ${i + 1}: ${s.title}`, code: s.code, output: s.output, setup: setup.length ? [...setup] : null })
    setup.push(...s.code, 'GO')
  }
  for (const [i, q] of (json.quiz ?? []).entries()) {
    if (!q.code || q.fragment) continue
    if (q.fails) jobs.push({ name: `quiz ${i + 1}: the code really fails, as the answer says`, code: q.code, mustFail: true })
    else if (q.runs) jobs.push({ name: `quiz ${i + 1}: the right answer is what the query returns`, code: q.code, values: String(q.options?.[q.answer] ?? '') })
    else jobs.push({ name: `quiz ${i + 1}: the code runs`, code: q.code })
  }
  return jobs
}

/** Runs SQL jobs through the backend, each on a fresh practice database. */
function runSqlJobs(course, jobs) {
  const dll = join(repo, 'backend', 'bin', 'Debug', `net${targetMajor}.0`, 'CoursePlatform.dll')
  if (!existsSync(dll)) {
    console.error('To check SQL examples, build the backend first: cd backend, then dotnet build')
    process.exit(1)
  }
  const dir = mkdtempSync(join(tmpdir(), 'sql-verify-'))
  const file = join(dir, 'jobs.json')
  writeFileSync(file, JSON.stringify({ course, jobs: jobs.map((j, i) => ({ id: String(i), code: j.code, steps: j.steps, setup: j.setup })) }))
  const run = spawnSync('dotnet', [dll, '--run-sql', file], { cwd: join(repo, 'backend'), env, encoding: 'utf8', timeout: 30 * 60_000, maxBuffer: 64 * 1024 * 1024 })
  rmSync(dir, { recursive: true, force: true })
  if (run.status !== 0) {
    console.error('The SQL runner failed:\n' + (run.stderr || run.stdout))
    process.exit(1)
  }
  return JSON.parse(run.stdout.slice(run.stdout.indexOf('[')))
}

function checkSql(file, json, course) {
  const only = (list) => (quizOnly ? list.filter((x) => x.name.startsWith('quiz')) : list)
  const jobs = only(sqlJobsIn(json))
  if (!jobs.length) return
  const results = runSqlJobs(course, jobs)
  jobs.forEach((job, i) => {
    const r = results[i]
    const out = r.lines ?? []
    const hasError = out.some(isSqlError)
    let ok
    let expected = null
    let actual = out.join('\n')
    if (r.problem) ok = false
    else if (job.mustFail) ok = hasError
    else if (job.values !== undefined) {
      expected = job.values
      actual = sqlValues(out)
      ok = !hasError && sqlNormalise(actual) === sqlNormalise(expected)
    } else if (job.output !== undefined) {
      expected = lines(job.output)
      ok = sqlNormalise(actual) === sqlNormalise(expected)
    } else ok = !hasError
    if (ok) {
      passed++
      console.log(`  ✓ ${job.name}${job.output === undefined && job.values === undefined && !job.mustFail ? ' (runs without errors; no output to compare)' : ''}`)
      return
    }
    failed++
    console.log(`  ✗ ${job.name}${job.mustFail ? ': it ran without an error, so the comment is wrong' : ''}`)
    if (r.problem) console.log('    problem: ' + r.problem)
    if (expected !== null) console.log('    expected:\n' + expected.replace(/^/gm, '      '))
    console.log('    actual:\n' + (actual || '(nothing)').replace(/^/gm, '      '))
  })
}

let passed = 0
let failed = 0
for (const file of files) {
  console.log(`\n${basename(file)}`)
  const json = JSON.parse(readFileSync(file, 'utf8'))
  const course = courseOf(file)
  warnLongLines(json)
  for (const problem of quizProblems(json, file)) {
    failed++
    console.log(`  ✗ ${problem}`)
  }
  if (json.quiz) console.log(`  · quiz: ${json.quiz.length} questions checked`)
  const only = (list) => (quizOnly ? list.filter((x) => x.name.startsWith('quiz')) : list)
  if (course.language === 'sql') checkSql(file, json, course.slug)
  for (const claim of only(claimsIn(json, course.language))) {
    const { run } = runProgram(claim, course)
    if (run.status !== 0) {
      passed++
      console.log(`  ✓ ${claim.name}`)
    } else {
      failed++
      console.log(`  ✗ ${claim.name}: it built and ran fine, so the comment is wrong`)
    }
  }
  for (const ex of only(examplesIn(json, course.language))) {
    const { run, wanted } = runProgram(ex, course)
    // Build warnings show up in the learner's terminal too, so the code should have none.
    // "allowWarnings": true marks an example whose warnings are expected and explained on the page.
    for (const w of ex.allowWarnings ? [] : new Set((run.stdout ?? '').match(/warning [A-Z]+\d+: [^[\r\n]+/g) ?? [])) {
      console.log(`  ⚠ ${ex.name}: ${w.trim()}`)
    }
    // With allowWarnings, the build's warning lines aren't part of the program's output: `dotnet run` prints them
    // before it, but the site's runner shows no warnings from libraries' analyzers (like EF1003 or AV0016) at all.
    if (ex.allowWarnings) run.stdout = (run.stdout ?? '').split('\n').filter((l) => !/: warning [A-Z]+\d+: /.test(l)).join('\n')
    // "anyOrder": lines may come out in a different order each run (e.g. threads).
    const sortIf = (text) => (ex.anyOrder ? text.split('\n').sort().join('\n') : text)
    const actual = sortIf(normalise(run.stdout ?? ''))
    const expected = sortIf(normalise(wanted))
    const checksOutput = ex.output !== undefined
    if (run.status === 0 && (!checksOutput || actual === expected)) {
      passed++
      console.log(`  ✓ ${ex.name}${checksOutput ? '' : ' (runs without errors; no output to compare)'}`)
    } else {
      failed++
      console.log(`  ✗ ${ex.name}`)
      console.log('    expected:\n' + expected.replace(/^/gm, '      '))
      console.log('    actual:\n' + (actual || '(nothing)').replace(/^/gm, '      '))
      if (run.stderr?.trim()) console.log('    errors:\n' + run.stderr.trim().replace(/^/gm, '      '))
    }
  }
}

for (const dir of Object.values(plainProjects)) rmSync(dir, { recursive: true, force: true })
for (const dir of packageProjects.values()) rmSync(dir, { recursive: true, force: true })
console.log(`\n${passed} passed, ${failed} failed`)
process.exit(failed ? 1 : 0)
