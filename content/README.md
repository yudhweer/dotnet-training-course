# Course content

This folder is the course itself, and the source of truth. The course server (`backend/`) copies it into its database
when it starts and whenever a file changes; without the server, the website reads these files directly.

Two ways to edit a module: change its JSON file here (in VS Code), or sign in as the admin and use
**Admin → Edit lessons** in the browser, which checks the module and writes the same file.

`catalog.json` lists the courses, in the order the home page shows them, grouped under headings:
`{ "tracks": [{ "title": "Start here", "summary": "...", "courses": ["csharp", "sql", "efcore", "webapi"] }, ...] }`
(a plain `{ "courses": [...] }` list works too). Each course has its own folder (`csharp/`, `webapi/`, `frontend/`
and so on), laid out like this:

| File | What it holds |
|---|---|
| `course.json` | The outline: overview text, levels, every module and topic title. The sidebar is built from this. `"language"` is `"csharp"` or `"sql"`: the language of the course's examples, practice editor and quizzes. |
| `modules/NN-slug.json` | The full lessons for one module. File name = 2-digit module number + module slug, e.g. `02-csharp-basics.json`. A module counts as "written" as soon as its file exists. |
| `finish/<slug>.json` | The finish-line pages, named after their slugs in `course.json` (`capstone.json` and `next-steps.json` for C#, `sql-capstone.json` and `sql-next-steps.json` for SQL, `efcore-capstone.json` and `efcore-next-steps.json` for EF Core, `webapi-capstone.json` and `webapi-next-steps.json` for the Web API course). |
| `files/*.cs` (optional) | Shared code files that every C# example of the course is built with, like the EF Core course's `Shop.cs` or the Web API course's `Products.cs`. See "Course kit" below. |
| `database.sql` (SQL only) | ShopDB, the practice database. Every SQL example, practice and quiz starts from a fresh copy of exactly these tables and rows. |

Module and finish slugs must be unique across **all** courses, because lesson addresses (`/learn/<module>/…`) don't name the course.

## Module file

Topic titles live in `course.json`. A module file holds only the lesson content and matches topics by `slug`.

```json
{
  "goals": ["By the end you can ...", "By the end you can ..."],
  "topics": [
    {
      "slug": "data-types",
      "what": "Two or three plain sentences. A blank line starts a new paragraph.",
      "analogy": "One line comparing it to daily life.",
      "code": ["string name = \"Ravi\";    // text", "Console.WriteLine(name);  // print it"],
      "output": ["Ravi"],
      "why": "One line on when a real developer uses it."
    }
  ],
  "practice": {
    "title": "Build a ...",
    "task": "What to build, in plain words.",
    "steps": ["First ...", "Then ..."],
    "starter": ["optional starter code lines"],
    "expected": ["optional: what the output should look like"],
    "hint": "A gentle nudge.",
    "solution": ["solution code lines"],
    "output": ["what the solution prints"]
  },
  "selfCheck": [
    { "q": "Question?", "a": "Answer.", "interview": true }
  ],
  "quiz": [
    {
      "q": "What does this print?",
      "code": ["Console.WriteLine(17 % 5);"],
      "options": ["2", "3", "3.4", "12"],
      "answer": 0,
      "runs": true,
      "why": "Shown straight after the learner answers: why the right answer is right.",
      "topic": "operators"
    }
  ]
}
```

- **Text** may use `` `code` `` and `**bold**`. Everything else is plain text.
- **code** is a list of lines (easy to read and edit). Leave it out if a topic doesn't need code.
- **output** is what the program prints. If it is there, the code block gets a **Run** button. Only add output to code you have actually run.
- **What the user types** goes in double braces at the end of its line: `"Your name? {{Asha}}"`. The Run preview types it out in yellow,
  and the checker sends it to the program as keyboard input. Use the same format in a practice's `expected` lines.
- **filename** (optional, per topic) changes the tab name from `Program.cs`.
- **args** (optional, per topic) are command line arguments, like `["Asha", "3"]`. The Run preview shows `dotnet run -- Asha 3`, and the checker passes them to the program.
- **packages** (optional, per topic or practice) lists NuGet packages the code needs, like `["AutoMapper@17.0.0"]`. The "run it on your computer" tip then shows the `dotnet add package` commands, and the checker adds the packages (from nuget.org) before running the code.
- **allowWarnings** (optional, per topic) stops the checker from flagging build warnings in that example, and leaves the
  warning lines out when it compares the output (`dotnet run` prints them first; the site never shows warnings from
  libraries' analyzers). Use it only when the page explains the warnings, like the Data types example in Module 2,
  EF Core's EF1003 in the raw SQL module, and Asp.Versioning's AV0016 in the Web API versioning module.
- **anyOrder** (optional, per topic or practice) set to `true` when the output lines can come out in a different order each run (threads, parallel loops). The checker then compares the lines in any order, and the Run preview says so.
- **lang** (optional, per topic) is `csharp` by default. Use `shellscript` or `powershell` for terminal commands (with `"filename": "Terminal"`), `xml` for project files (`.csproj`), `json` for settings files, `javascript`, `vue`, `razor`, `html`, `css`, `proto`, `graphql`, `dockerfile` or `yaml` for those files, and `text` for anything else shown as plain text, such as IL code. Only `csharp` (and `sql`) examples are run by the checker; JavaScript examples with `output` show `node app.js` as their command (or their `runCommand`).
- **screen** (optional, per topic or practice) is what the page showed in a real browser, drawn under the code as a
  small browser window: `{ "url": "http://localhost:5173/", "lines": [...] }`. In the lines, `# Rooms` is a heading,
  `[[Book]]` a button (`[[Book|disabled]]` a greyed-out one), `[[Rooms|link]]` a link, `[(2)]` a box with what is
  typed in it, `[(Double ▾)]` a drop-down and `[(✓)]` or `[( )]` a tick box. A line starting with `▸ ` is something
  the learner does ("▸ Click Book"), and the lines after it show the page afterwards. A screen needs code, and its
  `url` must be a whole address. Only add a screen you really saw: the front end course's screens were recorded by a
  script that opened each page in Edge.
- **codeNote** (optional, per topic) is a short line shown under the code.
- **longLinesOk** (optional, per topic) stops the checker from warning about lines over 76 characters. Use it only for a terminal command that has to stay on one line, like a `dotnet ef dbcontext scaffold` command.
- **Practice `filename` and `fragment`** (optional): `"filename": "CouponServiceTests.cs"` names the file the learner
  writes (default `Program.cs`). `"fragment": true` is for a practice that can't run on this site, like a test class:
  the editor has no Run or Download button, the page says to build it on your own computer, the solution's `output`
  is replayed by Run, and the checker skips it. Only add that output after really running it.

### Quiz questions

- **options**: 3 to 5 different answers. They're **shuffled** on every try, so never write "all of the above" or "none of the above".
- **answer**: the index (from 0) of the right option in `options`.
- **why**: one or two sentences, shown as soon as the learner picks an answer.
- **topic** (optional): the slug of the topic to re-read. A wrong answer shows a "Read again" link to it.
- **code** (optional): a short program shown above the options.
  - **runs: true** means the right option is exactly what the code prints (use `\n` for several lines). The checker runs it to make sure.
  - **fails: true** means the code doesn't build or stops with an error, as the right answer says. The checker makes sure it really fails.
  - Other code must build and run. Mark a piece that isn't a whole program with `"fragment": true`.
- **lang** (optional) is the language of the question's code when it isn't the course's own, like `"vue"` or
  `"razor"` in the front end course. The checker doesn't run such code, so it must be a `"fragment": true`.
- Passing is 80% or more. Passing marks the quiz as done, and the best score is saved in the browser.

## Checking the examples

Every example with an `output` must print exactly that. To check a module, run this from the repo root (it needs the .NET SDK):

```bash
node tools/verify-examples.mjs content/csharp/modules/01-getting-started.json
```

It pastes each example into a temporary console project, runs it with `dotnet run`, and reports ✓ or ✗ with the difference.
Add `--quiz-only` to check just the quiz questions, which is much faster.

- Examples **with** `output` must print exactly that.
- C# examples **without** `output` must still build and run without errors. Mark a piece of code that isn't a whole program with `"fragment": true` to skip it.
- A **switched-off line** with a comment that says it fails, like `// p.pin = 5;   // error: pin is private` or `// ...;   // stops with ...`, is switched back on and must really fail (not build, or stop with an exception). This keeps every "this is an error" claim honest.
- It warns (⚠) about code lines longer than 76 characters, because they need sideways scrolling on screen.
- **interview: true** puts an "Interview question" label on a self-check question.

## Finish files

- `capstone.json`: `{ "intro": "...", "steps": [{ "title": "...", "text": "...", "skills": "...", "code": [...], "output": [...], "projectName": "..." }] }`. A step with `output` is a whole program: it gets Run, Edit and Download (as `projectName`).
  In a SQL capstone, SQL steps build on each other: each one runs after all the SQL steps before it. So a step must
  never end with an error (catch expected errors with TRY…CATCH), or every later step would stop. A step with
  `"lang": "csharp"` and `"fragment": true` is shown with its recorded `output` (Run replays it) but never built.
- A capstone step can also have `lang`, `filename`, `runCommand` (the command its recorded `output` came from, like
  `"npm run build"`), `codeNote` and `screen`, as a topic can.
- `next-steps.json`: `{ "intro": "...", "items": [{ "title": "...", "text": "..." }] }`. An item can link to another
  course on the platform with `"course": "deploy"`: the card then shows "Take the course: ...". The server checks
  that the course exists.

## Course kit: shared packages and files (EF Core course)

A C# course can give every example the same NuGet packages and code files, in `course.json`:

```json
"packages": ["Microsoft.EntityFrameworkCore.Sqlite@10.0.16"],
"files": ["Shop.cs"]
```

- **packages** are added to every C# example, practice, quiz and capstone step of the course, on top of their own
  `packages`. Write them as `Name@Version`.
- **files** live in the course's `files/` folder (names like `Shop.cs`: letters, digits and `_`, ending in `.cs`).
  Each example is built as `Program.cs` plus these files. On the site each file gets a read-only tab next to
  `Program.cs`; Run, Edit, the practice editor and Download all include it, and the "run it on your computer" tip
  says how to add it.
- **"shared": false** (per topic, practice, quiz question or capstone step) builds that example without the shared
  files, for code that brings its own classes. It still gets the course's packages.
- Changing a shared file changes every example, so run the checker on the whole course afterwards.

## The EF Core course

- **Shop.cs** is the practice shop: the same categories, products, customers, orders, items and employees as the SQL
  course's ShopDB, seeded with `HasData` into a SQLite file, `shop.db`. `ShopContext.Fresh()` deletes and recreates
  it, so every example starts from the same rows; `Fresh(showSql: true)` or `db.ShowSql = true` prints each SQL
  command, and `db.CommandCount` counts them (used to show the N+1 problem).
- Shop.cs stores every `decimal` as a SQLite REAL (`ConfigureConventions`), because SQLite can't sort or compare
  decimals. Examples with their own classes and decimals (`"shared": false`) print money with `:0.00`. A
  `decimal` parameter in raw SQL reaches SQLite as text, so compare money with `int` or `double` parameters there.
- Examples that show SQL Server tables use the topic package `Microsoft.EntityFrameworkCore.SqlServer@10.0.16` and
  `db.Database.GenerateCreateScript()` with `UseSqlServer("Server=.;Database=...")`: the script is made offline and the
  server is never contacted.
- Code that needs a real SQL Server (stored procedures, the switch to SQL Server in Module 15) is a C# `fragment`
  with recorded `output`. It was run on LocalDB against a scratch database, which was then deleted.
- Migrations and scaffolding are `shellscript` blocks; the output in their comments came from really running
  `dotnet ef` in a scratch project (re-checked with EF Core 10.0.16).
- To move the course to a new EF Core, change the version in `course.json`, in the topics that list their own
  `packages` and in the install commands (`--version`), then run the checker on the whole course.

```bash
node tools/verify-examples.mjs content/efcore/modules/*.json content/efcore/finish/efcore-capstone.json
```

## The Web API course

- `"web": true` in `course.json` makes every C# example an **ASP.NET Core app**. Run starts the app, sends the
  requests in the example's **requests** (the lines of a `requests.http` file, with `###` between requests), prints
  each answer, and stops the app. The checker does exactly the same.
- **requests** may name a request with `# @name login` and use its answer later:
  `{{login.response.body.$.token}}` or `{{login.response.headers.Location}}`. Requests are sent to
  `http://localhost:5000` with `Host: localhost:5000`, whatever port the app really uses.
- **appsettings** (optional, per topic, practice or capstone step) is the example's `appsettings.json`, as a list of
  lines. Without it, the example gets the one a new `dotnet new webapi` project has (Information logs, and Warning for
  `Microsoft.AspNetCore`).
- **How an answer is printed**: `> METHOD url`, then anything the app logged while answering, then the status line,
  the headers in A–Z order, a blank line, and the body (JSON and XML are indented). `Date`, `Server`,
  `Transfer-Encoding`, `Content-Length` and `Age` are left out, because they change from run to run or say nothing
  useful. A logged exception keeps its message but its stack trace is replaced with "(the stack trace is left out on
  this site)".
- Signed tokens (`eyJ…`), trace ids and GUIDs are different on every run, so the checker treats each one as a
  placeholder: any token matches any token.
- **Quiz questions** about an app use `"runs": true` with **requests**, and one of: `"status": true` (the right option
  is the status line of each answer, like `HTTP/1.1 404 Not Found`) or `"body": true` (the right option is the body
  of the answer). Quiz questions can't have `packages`, so code that needs a library is a `fragment`.
- Every program is built as `Program` (the site's runner does the same), with `Products.cs` from `files/` unless the
  example says `"shared": false`. Controllers need `using Microsoft.AspNetCore.Mvc;` at the top: the web SDK's global
  usings don't include it.
- Examples with a database use SQLite (`"ConnectionStrings": { "Shop": "Data Source=shop.db" }` in their
  appsettings) and recreate the file on start, so every run gives the same answers. They store `decimal` as a
  SQLite REAL (`ConfigureConventions`), as the EF Core course does.
- **Code that can't run here** is a `fragment` with recorded `output`: Elasticsearch, NCache, Mapperly (it needs a
  source generator, which the site's compiler doesn't run), single sign-on, and all of Module 20's tests. The tests
  were run with `dotnet test` in a scratch solution (an API project plus an xUnit v3 test project), and the output
  shows the folder as `C:\Projects\Shop\`.
- **GraphQL requests** (the gRPC and GraphQL course) use the REST Client format: the header
  `X-REQUEST-TYPE: GraphQL`, then the query as the body, optionally followed by a blank line and a JSON object of
  variables. The request sender posts them as `{ "query": ..., "variables": ... }`.
- Libraries that add their own global usings (like Hot Chocolate's `using HotChocolate;`) get them on the site too,
  as `dotnet build` would.
- The site's runner builds and runs examples on the .NET the course server targets (`net10.0` in
  `backend/CoursePlatform.csproj`), and the checker uses the same version (it writes a `global.json` for it). Every
  course uses the 10.0 versions of Microsoft's packages (10.0.16), AutoMapper 17, Asp.Versioning 10 and
  OpenTelemetry 1.21.
- Install commands in lessons give Microsoft's ASP.NET Core and EF Core packages a version (`--version 10.0.16`, or
  `Name@10.0.16` where a line would be too long): since .NET 11 came out, `dotnet add package` with no version picks
  version 11, which a .NET 10 project can't use. Notes that name such a package say "(10.0.16)". The `dotnet-ef` tool
  needs no version: version 11 works with EF Core 10.
- The JWT lessons add `Microsoft.Bcl.Cryptography@10.0.16` next to JwtBearer: JwtBearer brings version 10.0.2, which
  has a high-severity security advisory, and a newer version in your own project replaces it. The SQL course's
  Module 17 says the same for `Microsoft.Data.SqlClient` 8, which brings 10.0.15.
- The Web API course's test runs (Module 20) were recorded with what `dotnet new xunit3` makes today: the
  `xunit.v3.mtp-v2` package and .NET 10's new `dotnet test`, run inside the test folder, where the template puts the
  `global.json` that switches it on. The scratch projects and `record10.mjs` that recorded them were in a temporary
  folder.

```bash
node tools/verify-examples.mjs content/webapi/modules/*.json content/webapi/finish/webapi-capstone.json
```

## The front end course

- Its JavaScript, Vue and Blazor examples can't run on this site (they need Node.js, a browser or a second app), so
  they are fragments with recorded `output` and `screen`s. Every one was really run: the JavaScript with Node.js 22,
  the Vue apps in a project made by `npm create vue@latest -- --router` (Vue 3.5, Vite 8, Vue Router 5) and opened in
  Edge, and the Blazor pages in a `dotnet new blazor` project on .NET 10. The Vue and Blazor examples that call an
  API were recorded with that API running on port 5299, and again with it stopped where the lesson shows both.
- The small C# APIs in Modules 1 and 4 are ordinary web examples (`"web": true`), checked like the Web API course's.
- Learners need **Node.js 22.18 or newer** (Vite 8's minimum), and the nuget.org package source for
  `dotnet new blazor`, which downloads one small package when it restores.
- When you change a Vue or Blazor example, run it yourself and update its `screen` lines to what the page shows.

## The SQL course

SQL module files use the same keys, with a few differences:

- **code** is T-SQL. Batches are split by lines that say only `GO` (`GO 3` runs the batch above it three times),
  like in SSMS. CREATE VIEW, PROCEDURE, FUNCTION and TRIGGER must start a batch.
- **output** is what SQL Server returns, written like SSMS's "Results to Text": each result is a header line, a line of
  dashes (columns separated by 2 spaces), the rows and a blank line; NULL shows as `NULL`. Row counts appear as
  `(3 rows affected)`, except right after a result whose rows they count. Errors appear as
  `Msg 547, Level 16, State 0, Line 4` and the message on the next line; line numbers count from the top of the
  example. PRINT and warnings are plain lines. A run with nothing to show prints `Commands completed successfully.`
- **steps** (instead of code) make a two- or three-window example: `[{ "window": 1, "code": [...] }, ...]`. Each
  window is its own connection, and steps run in order. A step that has to wait for another window's lock is shown as
  `Still running: Window 2 has to wait for another window.` and its result appears later, under
  `-- Step 2 (Window 2) finished waiting --`. Deadlocks really happen; the checker ignores the changing Process ID.
- **fragment: true** shows a SQL example without Run (for code that can't run here, like SQL Server Agent jobs or
  server-wide triggers). A topic with `"lang": "csharp"` (Module 17) is shown as C#; as a fragment with `output`,
  Run replays the recorded output.
- **starter** (practice, optional): code that is already in the learner's editor when they start.
- **Quiz** `runs: true` answers list values, not grids: the values of a row joined with ", ", and rows on separate
  lines. Row counts and "Commands completed successfully." are left out.
- The big **Visits** table (20,000 website visits) is there for the lessons on indexes and speed. Its numbers are
  the same on every run: a full scan reads 125 pages, SessionId 7919 is VisitId 1, and each Page has 3,333 or 3,334 visits.

To record a new SQL example's real output, write it, then run it in the playground (or **Check example** in the
lesson editor) and copy the result. The checker runs SQL through the course server, so build the backend first:

```bash
node tools/verify-examples.mjs content/sql/modules/*.json content/sql/finish/sql-capstone.json
```

The switched-off-line rule works for SQL too: `-- DROP TABLE Products;   -- error: ...` must really fail when switched on.

## Writing rules (from the course brief)

- Learners are complete beginners with no computer science background. Use simple English and a friendly teacher's tone.
- Each topic is about 80–120 words: **What it is** (2–3 short sentences), **Real-life comparison** (one line),
  **Tiny example** (3–8 lines of C#, a short comment on each line; leave it out if it doesn't help), **Why it matters** (one line).
- No jargon. If a technical word can't be avoided, explain it in brackets the first time.
- Skip history, memory internals, edge cases and long lists of options.
- Never rely on something that hasn't been taught in an earlier module.
- If a topic repeats, explain it once.
- Topics tagged `older` (Older .NET Framework): 2–3 sentences, plus how modern .NET handles the same thing.
- Use modern C# and .NET (.NET 10) in every example, unless the topic is about older behaviour.
- Each module has 2–3 goals starting with "By the end you can...", one small practice exercise, and 3 self-check
  questions with answers (use common interview questions where the topic list mentions them).

### Topics moved from the original order (C# course)
| Topic | From | To | Why |
|---|---|---|---|
| Top-level statements | Module 23 | Module 2 | Every modern program from Module 1 already uses them |
| Command line arguments | Module 4 | Module 5 | They arrive as an array |
| Generic delegates (Func, Action, Predicate) | Module 12 | Module 13 | They need generics |
| Exporting and importing Excel data | Module 14 | Module 24 | It needs a NuGet library |

### SQL course
- Moved: **SELECT statement**, from the end of the source's Basics section to Module 2, straight after INSERT,
  because you need SELECT to see the rows you add.
- Added (tagged `added`): 16 topics the source course uses or needs but never teaches, like INSERT, UPDATE and DELETE,
  aggregate functions, NULL, subqueries, CASE, CTEs, variables, execution plans, temporal tables and Query Store, plus
  all of Module 17 (SQL from C#).
- Tagged `legacy`: RAISERROR and @@ERROR (Module 10) and SQL Profiler (Module 14), each with the modern way next to it.

### EF Core course
- Kept the source course's order of topics. Split: **CRUD** (one lesson in the source) into four topics, one per
  operation, and **LINQ to Entities** into short topics, one for each kind of question.
- Added (tagged `added`): 19 topics, such as the practice shop, seeing the SQL, AsNoTracking, client evaluation,
  migrations (creating, changing and applying), the N+1 problem and split queries, delete behaviour, value conversions,
  ExecuteUpdate/ExecuteDelete, saving only changed columns, raw SQL queries and commands, moving to SQL Server,
  dependency injection and performance tips.
- Z.EntityFramework.Extensions and EFCore.BulkExtensions are taught as shown-only code, because both need a licence for
  most commercial use; the built-in ExecuteUpdate/ExecuteDelete come first.
