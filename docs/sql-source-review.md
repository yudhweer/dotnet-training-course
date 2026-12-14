# SQL Server course: review of the source lessons

Reviewed on 2026-12-12: all 108 lesson pages of https://dotnettutorials.net/course/ms-sql-server/ (the ad page and the
two book lists skipped). Purpose: plan our own beginner SQL course. As with the C# course, **every explanation is
written in our own words**; this file only records how the source teaches each topic, what's wrong or outdated, and
what to do differently. Claims marked *(verify)* must be checked against Microsoft's docs before we teach them.

## What the source is like overall

- **Dated:** written July 2018 – Jan 2020. Nothing about SQL Server 2019/2022/2025; screenshots from SSMS 2014-era.
- **Pattern:** "In this article…", definition, syntax image, setup script, several queries, **results only as
  screenshots**, "next article" link. Almost no real-life comparisons (only the bank transfer, a library and a few
  view examples), no exercises, interview framing on a handful of pages.
- **No single sample database.** `Employee` appears with 6+ different column sets; `TableA/TableB`, `Product`,
  `ProductSales`, `Customer` are redefined page to page, so scripts clash when run in order (no `DROP … IF EXISTS`).
- **Copy-paste hazards:** curly quotes in many SQL literals, en dashes used as comments, missing `GO` between
  `CREATE PROCEDURE` statements, `CREATE` repeated without `DROP`, typos in names (`QunatitSold`, `FastName`, `tblOrde`).
- **Order problems everywhere:** aggregates used before they're taught; subqueries (ALL/ANY/EXISTS), CTEs, JOINs,
  variables (`DECLARE/SET`), `IF/WHILE`, `CASE`, `PRINT`, TRY/CATCH and triggers all used before their lessons;
  normalization (table design) sits near the end; users/logins sits in the middle of triggers.
- **Missing for beginners:** NULL behaviour (`IS NULL`, `NOT IN` with NULL), INSERT/UPDATE/DELETE as a lesson, aggregates
  as a lesson, CASE, date and conversion functions (`DATEADD`, `CAST/CONVERT`, `datetime2`), variables and `IF/WHILE`,
  subqueries, CTEs, `GO`, schemas, `CREATE OR ALTER`, `DROP … IF EXISTS`, modern string functions (`CONCAT_WS`,
  `TRIM`, `STRING_SPLIT`, `STRING_AGG`), `THROW`, Query Store, Extended Events.
- **Outdated methods taught as current:** `RAISERROR` + `@@ERROR` as the main error handling; SQL Profiler and trace
  flag 1222 for deadlocks; Database Engine Tuning Advisor; `syscomments` / `sp_depends`; `sp_renameDB`;
  `text/ntext/image` not flagged as deprecated; indexed views "Enterprise only" (all editions since 2016 SP1).
- **Bad habits modelled:** `WITH (NOLOCK)` as routine; `MAX()+1` for new IDs; CATCH blocks that swallow errors;
  triggers written for one row at a time; `sysadmin` for a test login and password policy turned off; logon trigger that
  locks everyone out; `UPDATE/DELETE TOP` without ORDER BY; SSNs as sample data.

## Lesson by lesson

Format: **Lesson** — how they teach it · what's wrong · what we do.

### Basics
- **Connecting with SSMS** — GUI steps, SQL Server vs SSMS, auth types · 2014 Start-menu path; nothing on encrypted
  connections / "trust server certificate" errors; auth explanations misleading · current SSMS, client-vs-server idea,
  a "can't connect?" checklist.
- **Create/alter/drop database** — system databases, MDF/LDF, GUI + one-line CREATE · MSSQL10 (2008) path;
  `sp_renameDB` deprecated → `ALTER DATABASE … MODIFY NAME`; wrong tempdb claim · keep system-db list and the "database in
  use" drop error.
- **Create/alter/drop tables** — DDL/DML/DQL/TCL/DCL groups, CREATE, ALTER list, TRUNCATE vs DELETE · wrong SQL history
  (Codd "German", 1968); "dbo extension" (dbo is a schema); "TRUNCATE can't be rolled back" is false · keep statement
  groups table; warn ALTER to NOT NULL fails on existing NULLs.
- **Data types** — integers, decimal(p,s) worked example, money, dates, char/varchar/nchar, binary, bit, others · no
  `datetime2`/`datetimeoffset`; wrong units (nvarchar "4000 bytes", varchar(max) "8000"); `timestamp` isn't a date;
  cursor/sql_variant shown as normal column types · add a "which type should I pick?" table; Unicode vs not.
- **Constraints** — integrity, NULL vs 0 vs empty, DEFAULT/NOT NULL/UNIQUE/CHECK, "allowed / not allowed" inserts ·
  mostly fine; repeated CREATE without DROP · keep the NULL section and allowed/not-allowed pattern; split in two.
- **Primary key** — UNIQUE + NOT NULL, one per table, composite PK, PK vs unique · "PK = candidate key" wrong;
  "any data type" wrong (not LOB/xml) · keep composite-PK demo and duplicate/NULL errors.
- **Foreign key** — Dept/Employee, three blocking rules, PK vs FK · "PK will also be identity" false; MONEY for salary;
  `GO` unexplained · keep the three rules; explain GO; DECIMAL.
- **PK–FK across tables** — Customer/Products/Orders trio, ALTER TABLE to add constraints · constraints named X/Y/Z;
  positional inserts · good running sample idea; descriptive names; column lists.
- **Cascading actions** — NO ACTION / SET NULL / SET DEFAULT / CASCADE, Gender/Person · wrong Male id in text;
  self-referencing example's DEFAULT fails its own CHECK · keep four-action table; fix examples.
- **Identity** — seed/increment, IDENTITY_INSERT, reseed, SCOPE_IDENTITY vs @@IDENTITY vs IDENT_CURRENT · adds
  identity by dropping a column (data loss); no "gaps are normal"; scope explained via triggers not yet taught · move
  SCOPE_IDENTITY later; say gaps happen.
- **Sequence** — CREATE SEQUENCE options, NEXT VALUE FOR, DEFAULT use · `WITH (NOLOCK)` habit; every example re-creates
  the same sequence · keep DEFAULT NEXT VALUE FOR; warn about gaps (cache).
- **Sequence vs identity** — shared sequence across two tables (best demo) · "IDENTITY from SQL 2000" wrong · keep
  demo + summary; add TRUNCATE difference.
- **SELECT** — six-row Person sample, two queries, full syntax dumped · TOP without ORDER BY; forward references ·
  teach SELECT step by step; full syntax only as a recap.

### Clauses
- **WHERE** — one condition, AND/OR, parentheses, WHERE in UPDATE/DELETE · curly quotes; no "forgot the WHERE" warning;
  no NULL · keep the progression; add IS NULL and a safety warning.
- **ORDER BY** — ASC/DESC, position, multi-column, OFFSET/FETCH · no 2012+ note; ORDER BY 1 not discouraged; doesn't say
  order is only guaranteed with ORDER BY · teach paging later.
- **TOP n** — TOP, PERCENT, WITH TIES (good Person tie data), TOP in UPDATE/DELETE · WITH TIES rules wrong; TOP without
  ORDER BY · always pair with ORDER BY; drop UPDATE/DELETE TOP.
- **GROUP BY** — aggregates used without a lesson, ungrouped-column error · "never GROUP BY a unique column" wrong ·
  teach aggregates first; keep the error as a lesson.
- **HAVING** — group filter, WHERE+HAVING together · treats plain-column HAVING as equal to WHERE; performance
  contradicts next page · "rows → WHERE, groups → HAVING".
- **WHERE vs HAVING** — small Sales table (iPhone/Speakers) · its failing query errors because of clause order, not the
  rule it explains · keep Sales example; show the real error.

### Operators
- **Assignment** — `=` for variables and aliases, compound operators · variables never taught; `=` also means
  comparison · teach variables first; compound operators in UPDATE.
- **Arithmetic** — + - * / %, precedence, dates ± days, NULL · **no integer division warning** (17/4 = 4); no DATEADD;
  string `+` never taught · add CAST fix; DATEADD.
- **Comparison** — one query per operator, `!<` `!>` · no `IS NULL`; deprecated types mentioned · one table of 6
  operators + NULL section.
- **Logical** — AND/OR/NOT, precedence · claims condition order changes results; "returns Boolean" · recommend
  parentheses.
- **IN / BETWEEN / LIKE** — inclusive BETWEEN, wildcards · `LIKE '[J, H, K, U]%'` wrong; no NOT IN + NULL trap; no
  collation note · split into two lessons.
- **ALL / ANY / SOME** — two tables Permanent/Contract employees, MAX/MIN equivalence · need subqueries (untaught);
  ANY definition wrong; SOME is a synonym but gets a full page · teach after subqueries; merge SOME into ANY.
- **EXISTS** — EXISTS / NOT EXISTS · "very inefficient" overstated; INT vs VARCHAR join · explain correlated subqueries
  simply.
- **UNION / UNION ALL** — EmployeeIndia/EmployeeUK · "much faster" overstated · keep; rules first.
- **EXCEPT** — both directions, vs NOT IN · "same as NOT IN" wrong (whole rows vs one column; NULLs) · keep
  single-table example + NULL point.
- **INTERSECT** — vs INNER JOIN, NULL handling · **queries use tables the page never creates** · fix; place after joins.
- **UNION vs EXCEPT vs INTERSECT** — repetition · one summary table instead.

### Joins
- **Joins overview** — Employee/Projects, row counts · "ANSI vs NON-ANSI" taxonomy, NATURAL JOIN (not T-SQL) · drop the
  taxonomy; keep row-count checks.
- **Inner / Left / Right / Full** — Company/Candidate (NULL CompanyId rows: great for outer joins) + Address · Address FK
  points to the wrong table and has a trailing comma (4 pages); Right-join "no match" example contradicts its text ·
  keep Company/Candidate idea; "customers with no orders" (LEFT JOIN … IS NULL); RIGHT = LEFT with tables swapped;
  FULL: 5 + 2 + 1 row breakdown.
- **Self join** — Employee/Manager · CROSS self join has no purpose · aliases = two labels on one table.
- **Cross join** — 7 × 4 = 28 · no real use · sizes × colours example.

### Indexes
- **Indexes** — table scan vs seek, hand-traced B-tree, plan before/after · no book-index analogy; "WHERE column must be
  indexed" overstated · book index analogy; simple diagram.
- **Clustered** — one per table, PK creates it, composite · "SELECT * comes back sorted because of the clustered
  index" wrong (ORDER BY only) · keep out-of-order insert demo with ORDER BY.
- **Non-clustered** — 3,000-row generated table, INCLUDE, missing-index hint · broken SQL (curly quotes, typo) · "sorted
  side copy with pointers".
- **Index impact on DML** — byte arithmetic, page splits · INT "8 bytes" wrong; varchar counted at full size · skip
  bytes; measure instead.
- **Unique index** — constraint vs index (strong) · DROP restriction overgeneralized; curly quotes · keep comparison.
- **Index in GROUP BY** — plans step by step · misspelled column everywhere; internals · later "how plans work".
- **Pros and cons** — checklist, sp_spaceused · numbers from a 7-row table · use as the overview.

### Built-in functions and window functions
- **String functions** — one function per line with output (good), email-domain example · no CONCAT/CONCAT_WS/TRIM/
  STRING_SPLIT/STRING_AGG/REPLACE; DECLARE/WHILE used untaught · run on a table; add modern functions.
- **OVER** — GROUP BY collapses rows vs OVER keeps them (good before/after) · no ORDER BY in OVER, no running total ·
  add running total.
- **ROW_NUMBER** — numbering, restart per partition, dedupe with CTE · dedupe partitions only by ID; CTE untaught ·
  teach after CTEs.
- **RANK / DENSE_RANK** — 80000 tie table (clearest), nth-highest salary · CREATE TABLE trailing comma; typos · keep.

### Procedures and functions
- **Stored procedure** — huge page (≈3,000 words): create, exec, alter, rename, drop, params, output, plan caching ·
  no CREATE OR ALTER; "pre-compiled"; VARCHAR without length · split into 3 lessons.
- **Return value** — RETURN vs OUTPUT comparison table · good table; quoted error may be wrong *(verify)*.
- **Temporary procedures** — #/## scope · outdated justification; typo bug · one-line note or skip.
- **Encryption / recompile** — sp_helptext etc. · syscomments, sp_depends legacy; encryption ≠ security · hiding only.
- **Scalar function** — cube example, CalculateAge · "two employees over 31" now stale; CASE/DATEDIFF untaught; no UDF
  inlining note · fixed reference date.
- **Inline TVF** — Student by ID/branch/gender, "parameterized view" · no CROSS APPLY; DATETIME · keep progression.
- **Multi-statement TVF** — side by side with inline · "inline always faster" outdated (interleaved execution 2017+)
  *(verify)*.
- **Encryption / schema binding (functions)** — DROP TABLE blocked demo · `@Gender INT` on a varchar column (broken) ·
  run on a copy.
- **Deterministic** — GETDATE vs SQUARE, RAND · RAND(seed) claim *(verify)*; no "why it matters" (indexed views,
  computed columns).

### Transactions and errors
- **Transactions** — bank transfer, Product table · "DDL can't be rolled back" false; @@ERROR pattern · TRY/CATCH.
- **Types (autocommit / implicit / explicit)** — Customer table · implicit mode not warned about; typos · implicit as
  a warning box.
- **Nested transactions / savepoints** — @@TRANCOUNT demo, SAVE TRANSACTION · "SAVEPOINT command" wrong; no warning that
  ROLLBACK undoes everything · keep @@TRANCOUNT demo.
- **ACID** — four properties, two-window isolation demo · CATCH swallows the error; MAX()+1 IDs; RAISERROR · rewrite
  with THROW and IDENTITY.
- **Exception handling / RAISERROR / raising errors / TRY…CATCH** — divide by zero, ERROR_* functions, RAISERROR vs
  THROW · RAISERROR/@@ERROR presented as the main way; state range contradictory; CATCH never rethrows; no XACT_STATE ·
  **teach TRY…CATCH + THROW first**, RAISERROR/@@ERROR only as "you'll see this in old code".

### Views
- **Views** — Department/Employee (good), DML through a view, FAQ · dropped-table answer wrong; FAQ before basics.
- **Pros and cons** — hide joins, limit rows/columns, limitations list · calls WHERE filters "row-level security"
  (real RLS exists); broken snippet · keep the limitations checklist; GRANT instead.
- **Complex views** — update through a join view changes the wrong rows (very teachable) · inconsistent definition.
- **CHECK OPTION / ENCRYPTION / SCHEMABINDING** — one demo each · SYSCOMMENTS → `OBJECT_DEFINITION`.
- **Indexed views** — rules, benchmark · **"Enterprise only" wrong** (all editions since 2016 SP1) · keep rules, small demo.

### Triggers and security
- **DML triggers** — blocking triggers with PRINT + ROLLBACK · weekday/hour tricks depend on settings · "fires once per
  statement, not per row".
- **inserted / deleted tables** — insert/update/delete demos, multi-row UPDATE · keep; add row-count check.
- **Audit trigger** — EmployeeAudit · **one-row-at-a-time variables + WHILE loop** · set-based `INSERT … SELECT FROM inserted`.
- **INSTEAD OF** — updating a two-table view · multi-row bug; CREATE VIEW repeated; RAISERROR · fix; THROW.
- **DDL triggers** — block CREATE/DROP TABLE, EVENTDATA audit · XML too much · keep blocking + simple audit.
- **Trigger order** — sp_settriggerorder · demo names don't match (broken) · optional note.
- **Users and logins** — GUI only · **testuser given sysadmin, password policy disabled**; logins and users conflated ·
  T-SQL `CREATE LOGIN` / `CREATE USER` / `ALTER ROLE`, read-only role.
- **Logon triggers** — session cap, office hours, host whitelist, audit · whitelist locks out everyone incl. sa ·
  audit only + lockout warning (or skip).

### Concurrency and deadlocks
- **Concurrency problems** — Customer story, four problems, isolation levels list · locks used before taught.
- **Dirty read / lost update / non-repeatable / phantom** — Products (Mobile 10 / Tablet 20 / Laptop 30) with **two
  query windows and WAITFOR** (the best demos in the course) · "two instances of SSMS"; lost update "fixed" with
  REPEATABLE READ which then deadlocks — the real fix is one atomic `UPDATE … SET Quantity = Quantity - 2`; NOLOCK
  risks understated · keep the two-window demos as timelines.
- **Snapshot / RCSI / difference** — row versioning, update conflict · pages contradict each other on timing
  (statement vs transaction level) · one clear timeline.
- **Deadlocks** — TableA/TableB two-window demo, error 1205, priority/cost · fine idea.
- **Deadlock logging / analysis / Profiler** — trace flag 1222, SQL Profiler · **outdated → Extended Events /
  `system_health` session, XML deadlock graph**.
- **Deadlock retry** — TRY/CATCH + retry loop · **retry code is broken** (ERROR_MESSAGE read inside TRY) · write our own.
- **Blocking queries** — DMV query of open transactions · doesn't find blockers; leaves a transaction open ·
  `sys.dm_exec_requests.blocking_session_id`.

### Design, admin and advanced
- **Normalization** — Customer/Product/Model, 1NF/2NF/3NF · SSNs as sample data; UNIQUE ModelId contradiction; DROP and
  rebuild · **move early** (after keys); Orders example; 1NF/2NF/3NF as questions.
- **De-normalization** — Customers/Orders/OrderDetails report, SELECT INTO copy · copy goes stale (not said);
  contradicts star/snowflake page.
- **Star vs snowflake** — diagrams only, no SQL · its "star" is actually snowflaked · build a tiny star in SQL.
- **SQL Server Agent jobs** — GUI archive job · owner SYSTEM; two-step archive loses rows (no transaction); Agent not in
  Express/LocalDB · concept + T-SQL, archive in one transaction.
- **How data is stored** — 8 KB pages, DBCC IND/PAGE · undocumented commands · one-screen "pages" idea only.
- **Change Data Capture** — enable, _CT table, operation codes · needs SQL Agent; no reading functions · optional/skip.
- **PIVOT / UNPIVOT / reverse pivot** — Customers/ProductSales · fine; add CASE-based pivot; aggregation is lossy.

### Performance
- **Plans and reads** — Ctrl+L, STATISTICS IO · read definitions wrong; no Ctrl+M (actual plan).
- **Unique keys** — 20,001-row loop · gain comes from the index, not "uniqueness" · reframe as scan → seek.
- **Scan vs seek** — "seek-scan" isn't a real operator; arbitrary 30–40 rows rule · real operator names; optimizer decides.
- **Covering index / RID lookup** — INCLUDE example (good) · keep; the SELECT list decides coverage.
- **Index on the right column** — narrow keys · numbers contradict each other · re-measure ourselves.
- **Tuning Advisor** — Profiler + DTA GUI · **outdated → Query Store, actual plans, missing-index hints**.

## Facts about our environment

- This computer has **SQL Server 2019 Express LocalDB** (`(localdb)\MSSQLLocalDB`, installed with Visual Studio) and
  `sqlcmd` 15. Enough to run every beginner example for real (one throwaway database per run, like the C# runner).
- LocalDB has **no SQL Server Agent** (Agent jobs, CDC), no logon triggers worth demoing on a shared box, and is 2019
  (no SQL Server 2022 features such as `GREATEST`, `DATE_BUCKET`, `IS [NOT] DISTINCT FROM`, `STRING_SPLIT` ordinal).
