# Learn to code, one small step at a time — learning platform

An interactive, text-based course platform (like Udemy, but with lessons and runnable code instead of videos).
The syllabus sits in a fixed sidebar on the left. The lesson is on the right. It has twelve courses. Four take you
from zero to advanced:

- **C# and .NET: Zero to Advanced**: 24 modules, about 6 months at 1.5 hours a day.
- **SQL Server: Zero to Advanced**: 17 modules, about 4 months at 1.5 hours a day.
- **Entity Framework Core: Zero to Advanced**: 15 modules, about 3 months at 1.5 hours a day.
- **ASP.NET Core Web API: Zero to Advanced**: 20 modules, about 4 to 5 months at 1.5 hours a day. Every example is a
  real web app: Run starts it, sends its requests and shows the answers.

Eight short courses then take a Web API further, 3 to 5 weeks each at 1.5 hours a day, in any order: **Deploying
Your API** (Docker, Nginx, Azure, GitHub Actions), **Clean Architecture**, **Health Checks, Metrics and Tracing**,
**Background Work and Messaging**, **Real Logins** (ASP.NET Core Identity, OpenID Connect), **Real-Time Updates with
SignalR**, **gRPC and GraphQL**, and **Front Ends with Vue and Blazor**.

## Run it on your computer

You need [Node.js](https://nodejs.org) 20 or newer, and the [.NET SDK](https://dotnet.microsoft.com/download)
(version 10) for the course server: it runs learners' code on .NET 10, the courses' version. To run SQL on the site, you also need
**SQL Server LocalDB** 2019 or newer (it comes with Visual Studio, or with the SQL Server Express installer). The
server makes its own LocalDB instance, `(localdb)\CoursePlatform`, the first time someone runs a query, so your own
databases are never touched. Some short courses' lessons use Docker Desktop on the learner's computer, and the front
end course's own examples need Node.js 22.18 or newer.

### Everyday: two terminals (best while you change things)

```bash
# Terminal 1: the course server (lessons, accounts, running code) on http://localhost:5080
cd backend
dotnet run

# Terminal 2: the website on http://localhost:5173 (opens by itself)
cd frontend
npm install      # first time, and again whenever package.json changes
npm run dev
```

Open **http://localhost:5173**. The website talks to the course server through Vite, so both must be running
for accounts, the admin screen and **Run** (real running of C# code and SQL queries). Without the server, the website still
works from the files in `content/`: progress is kept in the browser, and Run shows the recorded output, or runs C#
programs in the browser itself once the C# runner is built (see below).

### One command (no Vite needed)

```bash
cd frontend
npm run build    # again after any change in frontend/
cd ../backend
dotnet run       # everything on http://localhost:5080
```

The course server serves the built website itself when `frontend/dist` exists.

### Run without the course server: the C# runner for the browser (optional)

Without the course server, **Run** can still build and run C# programs, in the learner's own browser. The C# runner
(`browser-runner/`) is .NET and the C# compiler (Roslyn), compiled to WebAssembly. Build it once (it needs the .NET
SDK, like the server), and again after changing anything in `browser-runner/`:

```bash
cd frontend
npm run build:runner   # into frontend/public/csharp-runner/ (not kept in git); restart npm run dev afterwards
```

- It runs console programs on their own: printing, colours, `Console.ReadLine` and `ReadKey` (the learner types in the
  terminal, as with the server), files (kept in memory), `async`/`await`, compiler errors in the Problems list and
  crashes with line numbers. Programs that need NuGet libraries, a course's shared files or a web server still need the
  course server, or **Download project**.
- A browser runs .NET on one thread, so a program that starts threads, or waits for a task with `.Wait()` or
  `.Result`, stops with a note saying to run it with `dotnet run` instead.
- The first Run downloads about 15 MB, once (the browser keeps it). Lesson examples still show their recorded output
  until the learner changes them; then Run runs their version.
- With the course server running, Run always uses the server.
- How it fits together: `src/lib/browserRunner.js` starts `csharp-runner/worker.js` (a web worker, so a program stuck
  in a loop can be stopped without freezing the page), which loads .NET and calls `Runner.Compile` and
  `Runner.RunAsync` (`browser-runner/Program.cs`). What the learner types reaches a waiting `Console.ReadLine` through
  `input-sw.js`, a small service worker whose scope is only the runner's folder.

Every editor panel (practice, playground, SQL) also has **Full screen**: the editor fills the browser window, for more
room to type. **Esc** goes back.

### Your account

Open **Sign in → Create an account**. **The very first account becomes the admin** (that's you, the trainer).
Everyone after that is a learner. As the admin you get:

- **Admin** in the sidebar: every learner's progress, quiz passes and last page; make someone an admin; delete an account.
- **Edit lessons**: change any module's goals, topics, examples, practice, self-check and quiz in the browser.
  **Check example** really runs the code and compares it with the output on the page. **Save** (or Ctrl+S)
  checks the module, writes its file in `content/<course>/modules/`, and the site updates straight away.

You can still edit the JSON files in VS Code instead: the server notices and reloads them within a second.

## Folders

```
dot-net-training-course/
├── content/                 ← the courses themselves: the files are the source of truth
│   ├── catalog.json         ← which courses there are, in order
│   ├── csharp/              ← the C# course
│   │   ├── course.json      ← outline: overview, levels, modules, topic titles
│   │   ├── modules/         ← one file per module, e.g. 01-getting-started.json
│   │   └── finish/          ← capstone.json and next-steps.json
│   ├── sql/                 ← the SQL Server course: the same layout, plus
│   │   └── database.sql     ← ShopDB, the practice database every SQL example starts from
│   ├── efcore/              ← the EF Core course: the same layout, plus
│   │   └── files/Shop.cs    ← the practice shop as EF Core classes, shared by every example
│   ├── webapi/              ← the Web API course: the same layout, plus
│   │   └── files/Products.cs  ← the shop's products, shared by every example
│   ├── deploy/ … frontend/  ← the eight short courses after the Web API course: the same layout
│   └── README.md            ← how the files are laid out
├── backend/                 ← ASP.NET Core course server (C#)
│   ├── Program.cs           ← start-up: services, security and every web address (API)
│   ├── Content/             ← reads content/ into the database; checks lesson files
│   ├── Data/                ← database tables (Entity Framework Core + SQLite)
│   ├── Accounts/            ← sign-in, accounts and saved progress
│   ├── Admin/               ← the trainer's API: learners, lesson editing, example checks
│   ├── Running/             ← compiles learners' C# (Roslyn) and runs it in a real console; runs SQL on LocalDB;
│   │                           Web/ starts web examples and sends their requests
│   └── Migrations/          ← how the database is created (dotnet ef)
├── browser-runner/          ← the C# runner for the browser (.NET and Roslyn in WebAssembly): Run without the server
├── data/                    ← made by the server: course.db (accounts, progress, a copy of the lessons),
│                               sign-in keys and the code runner's work folders. Not part of the course.
├── frontend/                ← Vue 3 + Vite website
│   └── src/
│       ├── services/        ← api.js (talks to the server), contentService.js (server or files)
│       ├── stores/          ← course outline, progress, sign-in, theme
│       ├── components/      ← sidebar, code block, code editor (Monaco), live terminal (xterm.js), admin fields…
│       ├── lib/             ← runner.js (live runs over SignalR), browserRunner.js (runs in the browser),
│       │                       project.js ("Download project" zips)
│       └── pages/           ← overview, lessons, playground, account, admin, lesson editor
├── docs/                    ← notes, e.g. the review of the source SQL course
├── tools/verify-examples.mjs  ← runs every code example (C# and SQL) and checks its output
└── ROADMAP.md               ← the plan, phase by phase
```

## Useful commands

```bash
# Check every lesson file (run in backend/; stop the server first, or add --no-build)
dotnet run -- --check-content

# Run every code example and quiz question and compare the output (run in the repo root).
# SQL examples need the backend built (they run through it); C# examples need only the .NET SDK.
node tools/verify-examples.mjs content/csharp/modules/*.json content/csharp/finish/capstone.json
node tools/verify-examples.mjs content/sql/modules/*.json content/sql/finish/sql-capstone.json
node tools/verify-examples.mjs content/efcore/modules/*.json content/efcore/finish/efcore-capstone.json
node tools/verify-examples.mjs content/webapi/modules/*.json content/webapi/finish/webapi-capstone.json
```

**Start again with no accounts:** stop the server and delete the `data/course.db*` files. The next start makes a
fresh database from `content/` (the lessons are never lost: they live in `content/`).

## The public site (GitHub Pages)

A public copy of the site is published to GitHub Pages from the repository `yudhweer/dotnet-training-course`:
**https://yudhweer.github.io/dotnet-training-course/**. GitHub Pages only serves files, so this copy has no course
server:

- **Works:** every course, lesson, quiz, practice page and capstone; **Run** plays back the recorded, checked output,
  and builds and runs the C# programs learners write or change, in their own browser (the C# runner, above); the code
  editor, **Download project** and the recorded browser screens; progress and quiz scores, saved in the learner's
  browser, and saved online too when they sign in (see below).
- **Doesn't work:** running programs that need NuGet libraries, a course's shared files or a web server (learners
  download the project and run it in VS Code instead), live SQL (they copy the query into SSMS), and the admin
  screens.

### Signing in on the public copy (Firebase)

On the public copy, learners sign in with their Google account or with an email and password, and their progress and
quiz scores follow them to any browser. **Forgot your password?** emails them a link to choose a new one. Firebase (Google's free Spark plan) keeps the sign-ins, and a Firestore database keeps one small
record per learner, `progress/{sign-in id}`. Whatever they did before signing in is added to their account, just as
on the course server. With the course server running, the site uses the server's own accounts instead.

- The Firebase project is set in `frontend/src/services/firebase.js` (`firebaseConfig`). Those values only name the
  project; they aren't secrets. Set it to `null` and the public copy has no accounts again.
- `firestore.rules` holds the security rules: each learner can read and change only their own record. They live in
  the Firebase console (**Firestore Database > Rules**): after changing the file, paste it there and click
  **Publish**.
- The site's address must be listed in the Firebase console under **Authentication > Settings > Authorized
  domains** (`yudhweer.github.io`; `localhost` is there already). To try it on your computer, run the website
  without the course server (`npm run dev`, or the `build:pages` preview below).
- Who has signed in: **Authentication > Users** in the Firebase console. Their progress: **Firestore Database >
  Data > progress**. Both ways of signing in are turned on under **Authentication > Sign-in method**; the wording of
  the password-reset email is under **Authentication > Templates**.

How it's published: every push to `main` runs `.github/workflows/pages.yml`, which builds the site with
`npm run build:pages` and puts it online in a minute or two (watch it under **Actions** on GitHub). One-time setup
on GitHub: **Settings > Pages > Source: GitHub Actions**.

To try the public copy on your computer first:

```powershell
cd frontend
npm run build:pages   # the site, in frontend/dist-pages, for the /dotnet-training-course/ folder
npx vite preview --mode pages   # open http://localhost:4173/dotnet-training-course/
```

`build:pages` builds the site in Vite's `pages` mode, into `frontend/dist-pages` (`frontend/dist` stays the course
server's copy): `vite.config.js` sets the sub-folder (`PAGES_BASE` overrides
it) and copies `index.html` to `404.html`, so links like `/dotnet-training-course/learn/csharp-basics` open the
right page; `services/api.js` then never looks for a course server, and the pages that mention the server say what
to do instead.

## Safety

**Run** compiles and runs C# code on the computer the server runs on. Each run has limits: 10 seconds of CPU
time, 5 minutes in total, 512 MB of memory and 200,000 characters of output, and at most 4 runs at once.

- The server only answers visits from **this computer** (`AllowedHosts` and `AllowedOrigins` in
  `backend/appsettings.json`). Opening it to other computers is a later step.
- **Before putting the server on the internet**, run learners' code inside a proper sandbox (for example a
  locked-down container), because their code can do anything your Windows account can.
- Running code needs Windows 10 (version 1809) or newer.
- **Without the server**, programs run in the learner's own browser (the C# runner), inside its sandbox, in a web
  worker apart from the page. The same limits apply: 10 seconds busy without a break, 5 minutes in total and 200,000
  characters of output.
- **SQL** runs on the server's own LocalDB instance, never on your other databases. Every run gets a fresh copy of
  ShopDB and runs as `course_learner`, a login that owns ShopDB but isn't a server administrator. A run may take at
  most 40 seconds (15 per batch) and shows up to 200 rows per result; runs take turns, one at a time.
