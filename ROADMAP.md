# Roadmap

## Phase 1: Course platform ✅
- [x] Vue 3 + Vite app with a fixed syllabus sidebar on the left and the lesson on the right
- [x] Course overview: who it's for, outcomes, three levels, module table with times, lesson format
- [x] Module, topic, practice, self-check and finish-line pages
- [x] VS Code-style code blocks: VS Code colours, line numbers, **Copy**, and **Run** (shows the output in a terminal panel)
- [x] "How do I run this on my own computer?" help under every example
- [x] Progress tracking (saved in the browser), topic search (press `/`), dark mode, phone layout
- [x] Content stored as JSON files in `content/`. This is the "database" until the backend exists.

## Phase 2: Write the content ✅
- [x] All 24 modules, one file each in `content/csharp/modules/NN-slug.json` (Modules 13, 15 and 17 in Part A and Part B)
- [x] The Finish Line: `content/csharp/finish/capstone.json` (ShopKeeper app) and `content/csharp/finish/next-steps.json`
- [x] Every code example compiled and run with `dotnet run` by `tools/verify-examples.mjs`, so the output shown is real
  (including typed input, command line arguments and NuGet packages). Re-run it after any content change:
  `node tools/verify-examples.mjs content/csharp/modules/*.json content/csharp/finish/capstone.json`

## Phase 3: Practise in the browser (frontend only) ✅
- [x] A code editor on every practice page (Monaco, the editor inside VS Code). Your code is saved in the browser as you type.
- [x] **Edit** on every lesson example: change the code right on the page; Reset goes back to the original.
- [x] **Download project** on every whole program: a zip with `Program.cs`, a `.csproj` (plus NuGet packages and a
  `nuget.config` when needed) and a README, ready for `dotnet run`. The .NET version is set in `frontend/src/lib/project.js`.
- [x] A **Code playground** page (in the sidebar) for free experiments.
- [x] A **quiz** at the end of every module: 139 multiple-choice questions with instant feedback, a "why" for each answer
  and a link back to the topic. Options are shuffled on every try; 80% passes and marks the quiz done. Every
  "what does this print?" answer is checked by really running the code (`node tools/verify-examples.mjs --quiz-only ...`).
- Without the course server running, edited code can't run in the browser: Run shows a message and points to
  Download instead. With the server (Phase 4), edited code runs for real.

## Phase 4: .NET backend (ASP.NET Core) ✅
- [x] A course server in `backend/` (ASP.NET Core minimal API). `content/` stays the source of truth: the server copies it
  into a SQLite database (Entity Framework Core) at start-up and again within a second of any file change. A broken file
  never takes the site down: the last good copy is kept and the problem is shown on the admin screen.
- [x] `frontend/src/services/contentService.js` reads from the API when the server is running, and from the files when it isn't.
- [x] **Run for real:** the server compiles the code in memory (Roslyn, about 20–60 ms) and runs it in a real Windows
  console (ConPTY) that streams to a terminal in the browser (xterm.js over SignalR). Typing (`Console.ReadLine`,
  `ReadKey`), colours, `Console.Clear`, command line words and NuGet libraries all work. Compiler errors are listed and
  underlined in the editor. Limits: 10 s of CPU, 5 min in total, 512 MB, 200k characters of output, 4 runs at once.
- [x] **Accounts:** sign in or create an account; progress, quiz scores and the last lesson are saved on the server and
  follow you to any browser. What you did before signing in is added to your account. The first account is the admin.
- [x] **Admin screen:** every learner's progress; make admins; delete accounts.
- [x] **Lesson editor** in the browser for every module, with **Check example** (really runs the code), rule checks on
  save, and a warning when the file was changed somewhere else in the meantime.
- Still to do before going online: run learners' code in a sandbox (for example a container), and allow other
  computers in `backend/appsettings.json`. The backend targets .NET 10.

## Phase 5: SQL Server course ✅
- [x] **Several courses on one platform.** `content/catalog.json` lists them; each has its own folder
  (`content/csharp/`, `content/sql/`) with a `course.json`, `modules/` and `finish/`. The home page is now a
  course catalogue, and the sidebar switches between courses. Module and finish slugs are unique across courses.
- [x] **SQL Server: Zero to Advanced**: 17 modules, 131 topics, about 4 months at 1.5 hours a day. Written after
  reviewing every lesson of the source course (`docs/sql-source-review.md`): one practice database (ShopDB) from the
  first lesson to the last, topics reordered so each uses only what came before, 16 topics marked [Added]
  (INSERT/UPDATE/DELETE, NULL, CASE, subqueries, CTEs, variables, execution plans, Query Store, temporal tables,
  SQL from C# and more), and modern ways first (TRY…CATCH and THROW, Extended Events, Query Store).
- [x] Every module has a practice, a self-check and a quiz (111 questions). The Finish Line has a capstone (a library
  database in 8 steps, plus a C# bonus) and "What to learn next".
- [x] **Run SQL for real.** The server runs queries on its own SQL Server LocalDB instance, `(localdb)\CoursePlatform`,
  which it creates itself. Every run starts from a fresh copy of ShopDB, as `course_learner` (owner of ShopDB, not a
  server administrator). Results show as text grids, like SSMS's "Results to Text", with errors underlined in the editor.
- [x] **Two- and three-window examples** for blocking, isolation levels and deadlocks: each window is its own
  connection, a step that has to wait for another window's lock is shown as waiting, and deadlocks really happen.
- [x] SQL editor (Monaco) on practice pages and a SQL playground (`/playground/sql`); `database.sql` can be downloaded to
  build ShopDB on your own SQL Server.
- [x] Every SQL example, practice solution, capstone step and quiz answer is run by `tools/verify-examples.mjs`:
  `node tools/verify-examples.mjs content/sql/modules/*.json content/sql/finish/sql-capstone.json`.
  The C# code in Module 17 and the capstone's bonus step was run against a scratch copy of ShopDB; it is shown, not run,
  on the site (it needs the Microsoft.Data.SqlClient library and your own SQL Server).

## Phase 6: Entity Framework Core course ✅
- [x] **Entity Framework Core: Zero to Advanced**: 15 modules, 80 topics, about 3 months at 1.5 hours a day, in
  `content/efcore/`. It follows the order of the source course's 53 lessons; CRUD and LINQ to Entities are split into
  short topics, and 19 topics are marked [Added] (migrations, AsNoTracking, N+1 and split queries, delete behaviour,
  value conversions, ExecuteUpdate/ExecuteDelete, raw SQL, dependency injection, performance tips and more).
- [x] **One practice shop from start to finish.** `content/efcore/files/Shop.cs` holds the same shop as the SQL course's
  ShopDB (categories, products, customers, orders, items, employees) as EF Core classes, seeded with `HasData`, on SQLite.
  `ShopContext.Fresh()` rebuilds it, so every example starts from the same data, and `ShowSql` prints the SQL.
- [x] **Course kit (new platform feature).** A `course.json` can list NuGet `packages` and shared code `files`; every C#
  example of the course is built with them. On the site the shared file has its own read-only tab next to `Program.cs`,
  and Run, Edit and Download all include it. An example with `"shared": false` brings its own classes.
- [x] Every module has a practice, a self-check and a quiz (88 questions). The Finish Line has a capstone (LibraryApp:
  a library with loans, fines, reports and soft delete, wired with dependency injection like an ASP.NET Core app) and
  "What to learn next".
- [x] Every example, practice solution, capstone step and "what does this print?" answer was run with `dotnet`:
  `node tools/verify-examples.mjs content/efcore/modules/*.json content/efcore/finish/efcore-capstone.json`.
  SQL Server-only code (stored procedures, the switch to SQL Server) was run on LocalDB and its output is shown, not run;
  SQL Server table scripts are made offline with `GenerateCreateScript()` and need no server.
- The examples use EF Core 10.0.16.

## Phase 7: ASP.NET Core Web API course ✅
- [x] **ASP.NET Core Web API: Zero to Advanced**: 20 modules, 154 topics, about 4 to 5 months at 1.5 hours a day, in
  `content/webapi/`. It follows the source course's order (routing, HTTP methods, model binding, middleware, filters,
  logging, caching, FluentValidation, EF Core, DTOs, repositories, security, JWT, versioning, minimal APIs, testing);
  11 topics are marked [Added] (OpenAPI, output caching, HybridCache, rate limiting, Mapperly and more).
- [x] **Web examples (new platform feature).** With `"web": true` in `course.json`, every example is a real ASP.NET Core
  app: Run starts it, sends the requests in its `requests.http` and shows every answer (status, headers, JSON), with
  the app's own log lines in between. Examples can bring their own `appsettings.json`. `content/webapi/files/Products.cs` (the
  practice shop's products) is shared by every example.
- [x] **Quiz questions about answers:** "which status codes come back?" (`status`) and "what does the API answer?"
  (`body`), checked by really sending the requests.
- [x] **Practice files that can't run here:** a practice can name its file (like `CouponServiceTests.cs`) and be a
  `fragment` (no Run or Download; the recorded run is replayed). Module 20's tests use it.
- [x] Every module has a practice, a self-check and a quiz (123 questions). The Finish Line has a capstone (HotelApi: a
  hotel booking API with JWT logins, hashed passwords, no double-booking, cached room searches, a login rate limit and
  an admin report) and "What to learn next".
- [x] Every example, practice solution, capstone step and quiz answer was run:
  `node tools/verify-examples.mjs content/webapi/modules/*.json content/webapi/finish/webapi-capstone.json`.
  Code that can't run on the site (Elasticsearch, NCache, Mapperly, single sign-on, the xUnit tests) was run on this
  computer and its output is shown, not run.
- Examples target .NET 10, like the backend, with AutoMapper 17.

## Phase 8: After the Web API course (eight short courses) ✅
The eight "What to learn next" topics of the Web API course, each as its own short course on the platform, written and
checked the same way as the others: practice, self-check and quiz in every module, a capstone and next steps.
- [x] **Course menu:** the course tabs at the top of the sidebar became a drop-down that fits any number of courses,
  with your progress in each and a link to the course list.
- [x] **Course groups:** `content/catalog.json` can group courses into `tracks` ("Start here", "After the Web API
  course"); the course list and the menu show the headings. A course can have its own badge text (`"logo": "API"`).
- [x] **Self-hosted examples** (`"selfHosted": true` with `"web": true`): each program starts its own ASP.NET Core
  app, talks to it (a SignalR client, a background worker) and stops it, so the output shows both sides. Run, the
  checker and downloads all support it.
- [x] More code colours: Dockerfile, YAML, Nginx, PowerShell, JavaScript, Vue, Razor, Protobuf and GraphQL (loaded only
  when a page needs them).
- [x] A recorded example can show the command it ran (`"runCommand": "dotnet test"`), instead of `dotnet run`.
- [x] Deploying Your API (`content/deploy`): 6 modules, Docker, Nginx, Azure and GitHub Actions, all recorded for real
- [x] Clean Architecture (`content/cleanarch`): 6 modules; the capstone rebuilds the hotel API as 4 projects with 14 tests
- [x] Health Checks, Metrics and Tracing (`content/observability`): 5 modules, OpenTelemetry; the capstone makes the
  layered hotel observable and was checked against the Aspire dashboard
- [x] The request sender waits until a request is fully finished (its span has ended) before printing the response, so
  tracing examples print the same way every time; timings and timestamps are compared as placeholders.
- [x] Background Work and Messaging (`content/background`): 5 modules, hosted services, channels, Hangfire, RabbitMQ
  and reliable messaging; the capstone adds an outbox and an email worker to the hotel, recorded with RabbitMQ stopped
  and restarted halfway
- [x] The checker skips the long-line warning for capstone steps marked `longLinesOk`, as it already did for topics.
- [x] Real Identity Providers (`content/identity`): 5 modules, ASP.NET Core Identity's endpoints, email
  confirmation, lockout, two-step login and recovery codes, then OpenID Connect with Keycloak and Entra ID; the
  capstone moves the hotel's logins to Keycloak, recorded against Keycloak 26.8, with web tests that use test tokens
- [x] Real-Time Updates with SignalR (`content/signalr`): 5 modules, hubs, typed clients, groups, sending from
  anywhere, client results, the JavaScript client, reconnecting, streaming both ways, MessagePack, securing hubs,
  sending to one user, hub filters, a Redis backplane (recorded against `redis:8`), Azure SignalR Service, testing,
  errors, limits and Server-Sent Events; the capstone gives the hotel a live front desk page, with 8 web tests that
  use real hub connections
- [x] gRPC and GraphQL (`content/apis`): 5 modules, gRPC services, errors, deadlines, streaming, interceptors and
  security, then GraphQL with Hot Chocolate 16: queries, mutations, a real database, paging, DataLoaders and limits; the
  capstone gives the hotel a gRPC partner API and a GraphQL API, with 24 tests and live runs of a partner client
- [x] The request sender also sends GraphQL requests, and the runner honours the global usings a library adds.
- [x] Front Ends with Vue and Blazor (`content/frontend`): 5 modules, how browsers call APIs (CORS, JSON, errors),
  JavaScript for C# developers, Vue 3 (components, state, forms, props and events), Vue with an API (the Vite proxy,
  loading states, sign-in with tokens, the API's errors, Vue Router, building and serving from the API), and Blazor
  (render modes, Razor components, forms with validation, parameters, HttpClient); the capstone is a Vue booking
  website for the Clean Architecture hotel, served by the API itself
- [x] **Browser screens:** a topic, practice or capstone step can have a `screen`: what the page showed in a real
  browser (Edge, run by a script), drawn as a small browser window with its buttons, boxes and links. Every Vue and
  Blazor example in the front end course was recorded this way.
- [x] Quiz questions can have their own `lang` (a Vue or Razor question in a C# course), and JavaScript examples show
  `node app.js` as their command.
- [x] The Web API course's "What to learn next" cards link to these courses (`"course": "deploy"`, checked by the
  server), and the course list says the short courses can be taken in any order.
- [x] The Web API course's JWT lessons pin `Microsoft.Bcl.Cryptography` 10.0.16: JwtBearer brings 10.0.2, which has a
  high-severity advisory (GHSA-jhxf-6qff-p2jg).
- [x] Every course re-checked on .NET 10, which the site now runs examples on (1,033 examples and quiz answers). Three
  outputs were re-recorded for .NET 10's changes: a 501 problem now has a title, an exception an `IExceptionHandler`
  handled is no longer logged, and the JSON log formatter no longer repeats `Message` under `State`. The Hangfire
  lessons pin `Newtonsoft.Json` 13.0.4, because .NET 10's restore warns about the old version Hangfire brings.

## Phase 9: Everything on .NET 10 ✅
- [x] The course server targets .NET 10 (EF Core 10.0.16, SqlClient 8.0.0, `dotnet-ef` 10.0.16), so the site runs
  learners' code on .NET 10 even when a newer .NET is installed. SqlClient brings an old `Microsoft.Bcl.Cryptography`
  with a security advisory, so the server pins 10.0.16.
- [x] Every lesson's packages moved to their .NET 10 versions: Microsoft's packages 9.0.23 → 10.0.16, AutoMapper
  15.1.4 → 17.0.0 (Web API), Asp.Versioning 8.1.1 → 10.2, OpenTelemetry 1.20 → 1.21.0, Serilog.AspNetCore 10.0.0,
  HybridCache 10.11.1. Each was checked for security advisories first.
- [x] Install commands fixed: since .NET 11 came out, `dotnet add package` with no version picks version 11 and fails
  in a .NET 10 project, so lessons now say `--version 10.0.16` (EF Core and Web API courses), and notes give the
  version. The SQL course's Module 17 adds the `Microsoft.Bcl.Cryptography` fix next to SqlClient.
- [x] PowerShell commands in the Deploy and gRPC courses ended lines with a backslash and a backtick, which passes a
  stray `\` to the command; they now end with the backtick alone.
- [x] Web API Module 20: `dotnet new xunit3` now makes a project for .NET 10's new `dotnet test`, which fails if run from
  the folder above. The lesson says to run it in the test folder, and every test run was re-recorded in the new format.
  The JSON Patch note now teaches .NET 10's `Microsoft.AspNetCore.JsonPatch.SystemTextJson`.
- [x] Outputs re-recorded for the new versions: OpenAPI 3.1 (numbers may also be text), OpenTelemetry 1.21, and EF
  Core 10's SQLite scripts for TPT. AutoMapper 17 checks its licence in the background, so the Web API example builds
  its maps at start-up to keep the warning before the first request.
- [x] New build warnings explained in the lessons: EF Core 10's EF1003 on the deliberately unsafe `FromSqlRaw` line,
  and Asp.Versioning 10's AV0016 on `AssumeDefaultVersionWhenUnspecified`, which is wrong there: without the setting a
  request with no version gets 400. The checker leaves out warning lines when an example has `allowWarnings`.
- [x] All 12 courses re-checked on the new versions: 1,033 examples and quiz answers pass.

## Phase 10: A public copy on GitHub Pages ✅
- [x] `npm run build:pages` builds the site for GitHub Pages: it lives in the `/dotnet-training-course/` folder, a copy
  of `index.html` as `404.html` makes direct links work, and it never looks for a course server. The SQL blocks, the
  playgrounds and the account page explain what to do without one (copy into SSMS, download the project, progress
  saved in this browser).
- [x] `.github/workflows/pages.yml` builds and publishes it on every push to `main`.
- [x] Tested in a browser on a copy served like GitHub Pages: deep links, recorded Run for C#, SQL and Web API, the
  editor and Download button, browser screens, quizzes, the account page, and no requests for a server.
- [x] The repository `yudhweer/dotnet-training-course` (public) has its own git settings: commits use the account's
  GitHub no-reply email, and the remote address names the `yudhweer` account, so this computer's other GitHub login
  isn't used.

## Phase 11: Accounts on the public copy (Firebase)
- [x] **Sign in with Google, or with an email and password**, on the account page when there's no course server, with
  **Forgot your password?** (Firebase emails a link). Firebase Authentication does the sign-in, and one Firestore document per learner (`progress/{sign-in id}`) for lessons done, best quiz scores and the
  last lesson. What a learner did before signing in is added to their account, as on the course server.
- [x] `stores/progress.js` sends changes to "the account", which is either the course server or Firebase
  (`services/firebase.js`), so both kinds of account behave the same. The Firebase library only downloads when it's
  used.
- [x] `firestore.rules`: each learner reads and changes only their own document; everything else is closed.
- [ ] Fill in `firebaseConfig`, then test signing in, saving and signing out on the published site.

## Phase 12: Run without the course server, and more room to type ✅
- [x] **The C# runner for the browser** (`browser-runner/`, built with `npm run build:runner`): .NET 10 and Roslyn in
  WebAssembly, in a web worker. Without the course server, Run in the practice editor and the playground builds and
  runs the program in the learner's browser, and so does Run on a lesson example the learner changed. It builds like
  the server (the same usings, nullable warnings, Problems list), types into `Console.ReadLine` and `ReadKey` through a
  service worker, turns console colours into terminal colours, and adds line numbers to crashes from the debug
  information. Endless loops stop after 10 seconds; threads explain themselves.
- [x] The GitHub Pages workflow builds the runner, so the public copy runs learners' code too.
- [x] **Full screen** on the practice, playground and SQL editors: the editor fills the window; Esc goes back.
- [x] Tested in Edge: input, colours, compile errors, crashes with line numbers, async code, endless loops, the
  public copy's folder, a phone-sized window, and the course server still running code when it's there.
- [ ] Try it in Firefox and Safari (typing into a program depends on the service worker reaching the runner's worker).
- [ ] Maybe: download only the parts of .NET a program uses, to make the first Run's 15 MB smaller.

## Ideas for later
- Run learners' code in a sandbox, then open the server to other computers (see Phase 4).
- More courses: testing in depth (xUnit, Playwright, bUnit), Blazor WebAssembly, or a React or Angular front end.
