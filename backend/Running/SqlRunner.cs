using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;

namespace CoursePlatform.Running;

public sealed class SqlRunnerOptions
{
    /// <summary>The LocalDB instance the runner uses. It's created when missing, and holds nothing else.</summary>
    public string Instance { get; set; } = "CoursePlatform";
    public int BatchTimeoutSeconds { get; set; } = 15;
    public int MaxSeconds { get; set; } = 40;
    public int MaxRowsShown { get; set; } = 200;
    public int MaxCharacters { get; set; } = 20000;
    /// <summary>
    /// In a multi-window example, a step still running after this long is shown as waiting. A step that had to wait
    /// for another window's lock is shown as waiting too, however short the wait, so a run looks the same every time.
    /// </summary>
    public int WaitingAfterMs { get; set; } = 1200;
}

public sealed record SqlStep(int Window, List<string> Code);
/// <summary>What to run. Setup (optional) runs first, silently, in the same connection: for example the earlier steps of a project.</summary>
public sealed record SqlRunRequest(string Course, List<string>? Code, List<SqlStep>? Steps, List<string>? Setup = null);
public sealed record SqlMarker(int Line, string Message);
public sealed record SqlRunResult(List<string> Lines, List<SqlMarker> Markers, long Ms, string? Problem);

/// <summary>
/// Runs learners' SQL for real, on SQL Server LocalDB.
///
/// Every run starts from a fresh copy of the course's practice database (ShopDB), so examples always show
/// the same results and nobody can break the database for the next run. How it stays safe:
///  • it uses its own LocalDB instance, (localdb)\CoursePlatform, so your own databases are never touched;
///  • learners' code runs as "course_learner", a login that owns ShopDB but isn't an administrator of the
///    server (it may create databases and logins, which are removed after the run);
///  • only one run at a time (a lock inside SQL Server, so the checker and the website take turns);
///  • time limits per batch and per run, and a limit on rows shown.
/// After a run, the next fresh ShopDB is prepared straight away, so the next Run starts quickly.
/// </summary>
public sealed partial class SqlRunner(IOptions<SqlRunnerOptions> options, ILogger<SqlRunner> log)
{
    public const string NothingToShow = "Commands completed successfully.";
    public const string StepMark = "-- Step ";
    private const string Learner = "course_learner";
    private const string Database = "ShopDB";
    private const string LockName = "course-platform-sql-runner";

    private readonly SqlRunnerOptions _o = options.Value;
    private readonly SemaphoreSlim _setupGate = new(1, 1);
    private bool _instanceReady;

    /// <summary>Null when SQL can run here, otherwise why not.</summary>
    public string? Unavailable { get; private set; } = OperatingSystem.IsWindows() ? null : "SQL examples need Windows with SQL Server LocalDB.";

    private string Server => $@"(localdb)\{_o.Instance}";

    private string ConnectionString(string database) => new SqlConnectionStringBuilder
    {
        DataSource = Server,
        InitialCatalog = database,
        IntegratedSecurity = true,
        TrustServerCertificate = true,
        Pooling = false,          // learner connections can't be reused (they can't switch back to admin)
        ConnectTimeout = 60,      // LocalDB may need a few seconds to wake up
        ApplicationName = "Course platform",
    }.ConnectionString;

    /// <summary>Starts the instance and prepares ShopDB, so the first Run is quick. Safe to call more than once.</summary>
    public async Task WarmUpAsync(string setupScript, CancellationToken ct = default)
    {
        try
        {
            await using var admin = await LockAsync(ct);
            if (await ReadyHashAsync(admin, ct) != Hash(setupScript)) await ResetAsync(admin, setupScript, ct);
            Unavailable = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Unavailable = ex.Message;
            log.LogWarning("SQL examples can't run on this computer: {Reason}", ex.Message);
        }
    }

    /// <summary>Runs a script (or a multi-window example) on a fresh practice database.</summary>
    /// <param name="prepareNextInBackground">Website: prepare the next database after answering. Checker: before returning.</param>
    public async Task<SqlRunResult> RunAsync(SqlRunRequest request, string setupScript, bool prepareNextInBackground, CancellationToken ct)
    {
        var problem = Validate(request);
        if (problem is not null) return new SqlRunResult([], [], 0, problem);

        SqlConnection admin;
        try
        {
            admin = await LockAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Unavailable = ex.Message;
            return new SqlRunResult([], [], 0, $"SQL Server LocalDB isn't available: {ex.Message}");
        }

        var watch = Stopwatch.StartNew();
        var output = new SqlOutput(_o.MaxRowsShown);
        try
        {
            if (await ReadyHashAsync(admin, ct) != Hash(setupScript)) await ResetAsync(admin, setupScript, ct);
            await SetReadyHashAsync(admin, null, ct); // this copy is now used
            Unavailable = null;
            watch.Restart();

            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(TimeSpan.FromSeconds(_o.MaxSeconds));
            if (request.Steps is { Count: > 0 }) await RunStepsAsync(request.Steps, request.Setup, output, limit.Token);
            else await RunScriptAsync(string.Join("\n", request.Code ?? []), request.Setup, output, limit.Token);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning(ex, "A SQL run failed.");
            output.AddProblem(ex is OperationCanceledException ? $"The run took longer than {_o.MaxSeconds} seconds." : ex.Message);
        }
        var result = new SqlRunResult(output.ToLines(), output.Markers, watch.ElapsedMilliseconds, null);

        // Clean up and prepare the next fresh copy, still holding the lock.
        var next = Task.Run(async () =>
        {
            try
            {
                await ResetAsync(admin, setupScript, CancellationToken.None);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Preparing the next practice database failed. The next run will try again.");
            }
            finally
            {
                await admin.DisposeAsync(); // closing the connection releases the lock
            }
        }, CancellationToken.None);
        if (!prepareNextInBackground) await next;
        return result;
    }

    private string? Validate(SqlRunRequest r)
    {
        var steps = r.Steps ?? [];
        var size = (r.Code ?? []).Sum(l => l.Length + 1) + steps.Sum(s => s.Code.Sum(l => l.Length + 1));
        var setupSize = (r.Setup ?? []).Sum(l => l.Length + 1);
        if (setupSize > _o.MaxCharacters * 3) return "The setup for this example is too long.";
        if (size == 0) return "There's no SQL to run.";
        if (size > _o.MaxCharacters) return $"That's too much SQL for one run (the limit is {_o.MaxCharacters:N0} characters).";
        if (steps.Count > 20) return "An example can have at most 20 steps.";
        if (steps.Any(s => s.Window is < 1 or > 3)) return "Steps use windows 1 to 3.";
        return null;
    }

    // ── Running learners' code ───────────────────────────────────────────────────────────────

    private async Task<SqlConnection> OpenLearnerAsync(CancellationToken ct)
    {
        var c = new SqlConnection(ConnectionString(Database)) { FireInfoMessageEventOnUserErrors = true };
        await c.OpenAsync(ct);
        // Like SSMS, and as indexed views need. Then become the learner, with no way back.
        await using var cmd = new SqlCommand($"SET ARITHABORT ON; EXECUTE AS LOGIN = '{Learner}' WITH NO REVERT;", c);
        await cmd.ExecuteNonQueryAsync(ct);
        return c;
    }

    private async Task RunScriptAsync(string script, List<string>? setup, SqlOutput output, CancellationToken ct)
    {
        await using var c = await OpenLearnerAsync(ct);
        if (!await SetupAsync(c, setup, output, ct)) return;
        await ExecuteAsync(c, script, output, markLines: true, ct);
    }

    /// <summary>Runs the setup lines, showing nothing unless they fail.</summary>
    private async Task<bool> SetupAsync(SqlConnection c, List<string>? setup, SqlOutput output, CancellationToken ct)
    {
        if (setup is not { Count: > 0 }) return true;
        var quiet = new SqlOutput(_o.MaxRowsShown);
        await ExecuteAsync(c, string.Join("\n", setup), quiet, markLines: false, ct);
        if (!quiet.HasErrors) return true;
        output.AddProblem("The setup for this example failed, so the example didn't run. Here is what the setup reported:");
        output.Append(quiet);
        return false;
    }

    /// <summary>Runs every batch of a script (split at GO lines), like SSMS does.</summary>
    private async Task ExecuteAsync(SqlConnection c, string script, SqlOutput output, bool markLines, CancellationToken ct)
    {
        foreach (var batch in Batches(script))
        {
            for (var i = 0; i < batch.Repeat; i++)
            {
                if (c.State != System.Data.ConnectionState.Open) return;
                await ExecuteBatchAsync(c, batch.Text, batch.FirstLine, output, markLines, ct);
            }
        }
    }

    private async Task ExecuteBatchAsync(SqlConnection c, string text, int firstLine, SqlOutput output, bool markLines, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        await using var cmd = new SqlCommand(text, c) { CommandTimeout = _o.BatchTimeoutSeconds };
        SqlInfoMessageEventHandler onMessage = (_, e) =>
        {
            foreach (SqlError error in e.Errors) output.Add(error, firstLine, markLines);
        };
        cmd.StatementCompleted += (_, e) => output.RowCount(e.RecordCount);
        c.InfoMessage += onMessage;
        try
        {
            await using var reader = await cmd.ExecuteReaderAsync(ct);
            do
            {
                if (reader.FieldCount == 0) continue;
                var addRow = output.StartTable(reader);
                while (await reader.ReadAsync(ct)) addRow(reader);
            } while (await reader.NextResultAsync(ct));
        }
        catch (SqlException ex) when (ex.Number == -2)
        {
            output.AddProblem($"This batch ran for more than {_o.BatchTimeoutSeconds} seconds, so it was stopped.");
        }
        catch (SqlException ex) when (!ct.IsCancellationRequested)
        {
            foreach (SqlError error in ex.Errors) output.Add(error, firstLine, markLines);
        }
        finally
        {
            c.InfoMessage -= onMessage;
        }
    }

    /// <summary>
    /// A multi-window example: each step runs in its window's own connection, in order. A step that is still
    /// running after a moment (usually because another window holds a lock it needs) is shown as waiting;
    /// its results appear later, when it finishes. A deadlock shows as an error in one of the windows.
    /// </summary>
    private async Task RunStepsAsync(List<SqlStep> steps, List<string>? setup, SqlOutput output, CancellationToken ct)
    {
        var windows = new Dictionary<int, SqlConnection>();
        var running = new List<(int Number, int Window, Task Task, SqlOutput Output)>();
        // Watches the windows' lock waits (the learner can't see other sessions' waits).
        await using var monitor = new SqlConnection(ConnectionString("master"));
        await monitor.OpenAsync(ct);
        try
        {
            if (setup is { Count: > 0 })
            {
                await using var first = await OpenLearnerAsync(ct);
                if (!await SetupAsync(first, setup, output, ct)) return;
            }
            for (var i = 0; i < steps.Count; i++)
            {
                var step = steps[i];
                var number = i + 1;

                // A window can't start its next step while its last one is still running.
                var busy = running.FirstOrDefault(r => r.Window == step.Window);
                if (busy.Task is not null) await busy.Task.WaitAsync(ct);
                await ReportFinishedAsync(running, output, 0);

                if (!windows.TryGetValue(step.Window, out var c)) windows[step.Window] = c = await OpenLearnerAsync(ct);
                var stepOutput = new SqlOutput(_o.MaxRowsShown);
                var waitsBefore = await LockWaitsAsync(monitor, c.ServerProcessId, ct);
                var task = ExecuteAsync(c, string.Join("\n", step.Code), stepOutput, markLines: false, ct);

                // A step that had to wait for another window's lock is shown as waiting, even if the wait was
                // short (a deadlock can be found in 0.1 or in 5 seconds), so the result is the same every run.
                output.AddHeading($"{StepMark}{number} (Window {step.Window}) --");
                if (await Task.WhenAny(task, Task.Delay(_o.WaitingAfterMs, ct)) == task
                    && await LockWaitsAsync(monitor, c.ServerProcessId, ct) == waitsBefore)
                {
                    await task;
                    output.Append(stepOutput);
                }
                else
                {
                    output.AddText($"Still running: Window {step.Window} has to wait for another window.");
                    running.Add((number, step.Window, task, stepOutput));
                }
                await ReportFinishedAsync(running, output, 300);
            }

            // The end: let waiting steps finish (or a deadlock be found), then show them in step order.
            if (running.Count > 0)
            {
                try
                {
                    await Task.WhenAll(running.Select(r => r.Task)).WaitAsync(ct);
                }
                catch (OperationCanceledException)
                {
                }
                await ReportFinishedAsync(running, output, 0);
                foreach (var r in running) output.AddText($"Window {r.Window} was still waiting at the end, so the run was stopped.");
            }
        }
        finally
        {
            foreach (var c in windows.Values) await c.DisposeAsync();
        }
    }

    /// <summary>How many times a session has had to wait for a lock so far.</summary>
    private static async Task<long> LockWaitsAsync(SqlConnection monitor, int sessionId, CancellationToken ct)
    {
        await using var cmd = new SqlCommand(
            "SELECT ISNULL(SUM(waiting_tasks_count), 0) FROM sys.dm_exec_session_wait_stats " +
            "WHERE session_id = @id AND wait_type LIKE N'LCK[_]M[_]%';", monitor);
        cmd.Parameters.AddWithValue("@id", sessionId);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
    }

    private static async Task ReportFinishedAsync(List<(int Number, int Window, Task Task, SqlOutput Output)> running, SqlOutput output, int graceMs)
    {
        if (running.Count == 0) return;
        if (graceMs > 0)
        {
            var all = Task.WhenAll(running.Select(r => r.Task));
            await Task.WhenAny(all, Task.Delay(graceMs));
            // One window finishing often frees another a moment later (a deadlock victim lets the other go on):
            // give it time, so the two are always reported together and in step order.
            if (running.Any(r => r.Task.IsCompleted)) await Task.WhenAny(all, Task.Delay(250));
        }
        foreach (var r in running.Where(r => r.Task.IsCompleted).OrderBy(r => r.Number).ToList())
        {
            output.AddHeading($"{StepMark}{r.Number} (Window {r.Window}) finished waiting --");
            if (r.Task.IsFaulted) output.AddProblem(r.Task.Exception!.GetBaseException().Message);
            else output.Append(r.Output);
            running.Remove(r);
        }
    }

    private sealed record Batch(string Text, int FirstLine, int Repeat);

    /// <summary>Splits a script at lines that say only GO (or GO 5, to run the batch 5 times).</summary>
    private static IEnumerable<Batch> Batches(string script)
    {
        var lines = script.ReplaceLineEndings("\n").Split('\n');
        var start = 0;
        for (var i = 0; i <= lines.Length; i++)
        {
            var go = i < lines.Length ? GoLine().Match(lines[i]) : null;
            if (i < lines.Length && !go!.Success) continue;
            var repeat = go is { Success: true } && go.Groups[1].Success ? Math.Clamp(int.Parse(go.Groups[1].Value), 1, 100) : 1;
            yield return new Batch(string.Join("\n", lines[start..i]), start + 1, repeat);
            start = i + 1;
        }
    }

    [GeneratedRegex(@"^\s*GO(?:\s+(\d+))?\s*(?:--.*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex GoLine();

    // ── The instance, the lock and a fresh database ──────────────────────────────────────────

    /// <summary>Opens an admin connection and takes the runner's lock (it's released when the connection closes).</summary>
    private async Task<SqlConnection> LockAsync(CancellationToken ct)
    {
        await EnsureInstanceAsync(ct);
        var admin = new SqlConnection(ConnectionString("master"));
        try
        {
            await admin.OpenAsync(ct);
            await using var cmd = new SqlCommand(
                "DECLARE @r int; EXEC @r = sp_getapplock @Resource = @name, @LockMode = 'Exclusive', @LockOwner = 'Session', @LockTimeout = 90000; SELECT @r;",
                admin) { CommandTimeout = 120 };
            cmd.Parameters.AddWithValue("@name", LockName);
            if ((int)(await cmd.ExecuteScalarAsync(ct))! < 0) throw new TimeoutException("Another SQL run is taking too long. Try again in a minute.");
            return admin;
        }
        catch
        {
            await admin.DisposeAsync();
            throw;
        }
    }

    private async Task EnsureInstanceAsync(CancellationToken ct)
    {
        if (_instanceReady) return;
        await _setupGate.WaitAsync(ct);
        try
        {
            if (_instanceReady) return;
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("SQL examples need Windows with SQL Server LocalDB.");
            // "create" fails harmlessly when it exists; "start" wakes it up.
            await LocalDbAsync($"create \"{_o.Instance}\"", ct);
            await LocalDbAsync($"start \"{_o.Instance}\"", ct);

            await using var c = new SqlConnection(ConnectionString("master"));
            await c.OpenAsync(ct);
            // The learner login: disabled, so nobody can sign in with it; the runner only impersonates it.
            var password = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)) + "aA1!";
            await using var cmd = new SqlCommand($"""
                IF SUSER_ID('{Learner}') IS NULL
                BEGIN
                    CREATE LOGIN {Learner} WITH PASSWORD = '{password}', CHECK_POLICY = ON;
                END
                ALTER LOGIN {Learner} DISABLE;
                GRANT CREATE ANY DATABASE TO {Learner};
                GRANT ALTER ANY LOGIN TO {Learner};
                GRANT VIEW SERVER STATE TO {Learner};
                IF OBJECT_ID('dbo.CourseRunnerState') IS NULL
                    CREATE TABLE dbo.CourseRunnerState (ReadyFor nvarchar(100) NULL);
                IF NOT EXISTS (SELECT * FROM dbo.CourseRunnerState) INSERT dbo.CourseRunnerState VALUES (NULL);
                """, c);
            await cmd.ExecuteNonQueryAsync(ct);
            _instanceReady = true;
        }
        finally
        {
            _setupGate.Release();
        }
    }

    private static async Task LocalDbAsync(string arguments, CancellationToken ct)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("sqllocaldb", arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            })!;
            await p.WaitForExitAsync(ct);
        }
        catch (System.ComponentModel.Win32Exception)
        {
            throw new InvalidOperationException(
                "SQL Server LocalDB isn't installed. Install SQL Server Express LocalDB (it comes with Visual Studio, or from Microsoft's SQL Server Express download).");
        }
    }

    private static async Task<string?> ReadyHashAsync(SqlConnection admin, CancellationToken ct)
    {
        await using var cmd = new SqlCommand("SELECT TOP (1) ReadyFor FROM dbo.CourseRunnerState; SELECT DB_ID('ShopDB');", admin);
        await using var r = await cmd.ExecuteReaderAsync(ct);
        var ready = await r.ReadAsync(ct) && !r.IsDBNull(0) ? r.GetString(0) : null;
        await r.NextResultAsync(ct);
        var exists = await r.ReadAsync(ct) && !r.IsDBNull(0);
        return exists ? ready : null;
    }

    private static async Task SetReadyHashAsync(SqlConnection admin, string? hash, CancellationToken ct)
    {
        await using var cmd = new SqlCommand("UPDATE dbo.CourseRunnerState SET ReadyFor = @h;", admin);
        cmd.Parameters.AddWithValue("@h", (object?)hash ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Removes everything a run made (databases, logins), then builds a fresh ShopDB from the course's script.</summary>
    private async Task ResetAsync(SqlConnection admin, string setupScript, CancellationToken ct)
    {
        await SetReadyHashAsync(admin, null, ct);
        await using (var cmd = new SqlCommand($"""
            DECLARE @sql nvarchar(max) = N'';
            SELECT @sql += N'ALTER DATABASE ' + QUOTENAME(name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(name) + N'; '
            FROM sys.databases WHERE database_id > 4;
            SELECT @sql += N'DROP LOGIN ' + QUOTENAME(name) + N'; '
            FROM sys.server_principals
            WHERE type IN ('S', 'U', 'G') AND name NOT LIKE '##%' AND name NOT IN ('sa', '{Learner}') AND name <> SUSER_NAME()
              AND create_date > (SELECT create_date FROM sys.server_principals WHERE name = '{Learner}');
            EXEC (@sql);
            CREATE DATABASE {Database};
            """, admin) { CommandTimeout = 120 })
        {
            await cmd.ExecuteNonQueryAsync(ct);
        }

        // The course's script makes the tables and rows (as the admin, in the new database).
        await using (var setup = new SqlConnection(ConnectionString(Database)))
        {
            await setup.OpenAsync(ct);
            foreach (var batch in Batches(setupScript))
            {
                if (string.IsNullOrWhiteSpace(batch.Text)) continue;
                await using var cmd = new SqlCommand(batch.Text, setup) { CommandTimeout = 120 };
                await cmd.ExecuteNonQueryAsync(ct);
            }
            await using var user = new SqlCommand(
                $"CREATE USER {Learner} FOR LOGIN {Learner}; ALTER ROLE db_owner ADD MEMBER {Learner};", setup);
            await user.ExecuteNonQueryAsync(ct);
        }
        SqlConnection.ClearAllPools();
        await SetReadyHashAsync(admin, Hash(setupScript), ct);
    }

    private static string Hash(string script) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(script)))[..32];
}
