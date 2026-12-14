using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using CoursePlatform.Data;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Running;

/// <summary>Limits that keep a run from hurting the computer (set in appsettings.json, "Runner").</summary>
public sealed class RunnerOptions
{
    public int MaxCpuSeconds { get; set; } = 10;
    public int MaxMinutes { get; set; } = 5;
    public int MaxOutputCharacters { get; set; } = 200_000;
    public int MemoryLimitMb { get; set; } = 512;
    public int MaxRunsAtOnce { get; set; } = 4;
}

/// <summary>
/// What the browser sends when you press Run. Course: the course the example belongs to. Its libraries
/// (like EF Core) are always added, and its shared files (like Shop.cs) too, unless Shared is false.
/// Requests and Appsettings: a web course's requests.http and appsettings.json (see WebFiles).
/// </summary>
public sealed record RunRequest(string RunId, string Code, List<string>? Args, List<string>? Packages, int Columns, int Rows,
    string? Course = null, bool? Shared = null, string? Requests = null, string? Appsettings = null);

/// <summary>
/// A course's shared code files and libraries, built with each of its examples. Web: its examples are ASP.NET Core apps.
/// SelfHosted (with Web): the apps start themselves, talk to themselves and stop; no requests are sent to them.
/// </summary>
public sealed record CourseExtras(List<CodeFile> Files, List<string> Packages, bool Web = false, bool SelfHosted = false)
{
    public static readonly CourseExtras None = new([], []);
}

/// <summary>
/// The two files next to a web example's Program.cs: requests.http (the requests sent to the app once it
/// has started; see Running/Web/WebRequests.cs) and appsettings.json (the settings of a new project when
/// the example has none of its own). SelfHosted: the app drives itself (a self-hosted course, like SignalR's),
/// so the request sender stays out of the way and no requests.http is written.
/// </summary>
public sealed record WebFiles(string? Requests, string? Appsettings, bool SelfHosted = false)
{
    public const int MaxLength = 20_000;

    /// <summary>appsettings.json of a new `dotnet new webapi` project.</summary>
    public const string DefaultAppsettings = """
        {
          "Logging": {
            "LogLevel": {
              "Default": "Information",
              "Microsoft.AspNetCore": "Warning"
            }
          },
          "AllowedHosts": "*"
        }

        """;

    public async Task WriteToAsync(string folder, CancellationToken token)
    {
        if (Requests is not null && !SelfHosted) await File.WriteAllTextAsync(Path.Combine(folder, "requests.http"), Requests, token);
        await File.WriteAllTextAsync(Path.Combine(folder, "appsettings.json"), Appsettings ?? DefaultAppsettings, token);
    }
}

/// <summary>A compiled program, written to its own folder, ready to start with `dotnet Program.dll`.</summary>
public sealed record BuiltProgram(CompileResult Compile, string? Folder);

/// <summary>
/// Runs learners' programs: compile, start in a console, stream what it prints to the browser,
/// pass on what the learner types, and stop it when asked or when it breaks a limit.
/// Each browser connection has at most one run going; starting another stops the first.
/// </summary>
public sealed class RunService(
    CSharpCompiler compiler,
    PackageCache packages,
    CoursePaths paths,
    IHubContext<RunHub> hub,
    IServiceScopeFactory scopes,
    Microsoft.Extensions.Options.IOptions<RunnerOptions> settings,
    ILogger<RunService> log)
{
    private readonly RunnerOptions _limits = settings.Value;
    private readonly ConcurrentDictionary<string, Session> _sessions = new();
    private readonly SemaphoreSlim _slots = new(settings.Value.MaxRunsAtOnce);

    private sealed class Session(string runId)
    {
        public string RunId { get; } = runId;
        public CancellationTokenSource Cancel { get; } = new();
        public ConsoleProcess? Process { get; set; }
        public string? StopReason;
    }

    /// <summary>The `dotnet` program that belongs to the .NET runtime this backend runs on.</summary>
    public static string DotnetExe
    {
        get
        {
            var root = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location)!, "..", "..", ".."));
            var exe = Path.Combine(root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
            return File.Exists(exe) ? exe : "dotnet";
        }
    }

    public Task StartAsync(string connectionId, RunRequest request)
    {
        Stop(connectionId);
        var session = new Session(request.RunId);
        _sessions[connectionId] = session;
        _ = Task.Run(() => RunAsync(connectionId, session, request));
        return Task.CompletedTask;
    }

    public void Input(string connectionId, string keys)
    {
        if (_sessions.TryGetValue(connectionId, out var s) && keys.Length <= 4096) s.Process?.Write(keys);
    }

    public void Resize(string connectionId, int columns, int rows)
    {
        if (_sessions.TryGetValue(connectionId, out var s)) s.Process?.Resize(columns, rows);
    }

    public void Stop(string connectionId)
    {
        if (!_sessions.TryGetValue(connectionId, out var s)) return;
        s.StopReason ??= "stopped";
        s.Cancel.Cancel();
        s.Process?.Kill();
    }

    private async Task RunAsync(string connectionId, Session session, RunRequest request)
    {
        var client = hub.Clients.Client(connectionId);
        Task Send(object message) => client.SendAsync("run", message);
        var runId = session.RunId;
        string? folder = null;
        var token = session.Cancel.Token;
        try
        {
            var extras = await CourseExtrasAsync(request.Course, request.Shared);
            var packageList = AllPackages(extras, request.Packages);
            var web = extras.Web ? new WebFiles(request.Requests, request.Appsettings, extras.SelfHosted) : null;
            var problem = await ValidateAsync(request.Code, request.Args, packageList, web);
            if (problem is not null)
            {
                await Send(new { runId, kind = "exit", reason = "invalid", message = problem });
                return;
            }
            if (!OperatingSystem.IsWindows())
            {
                await Send(new { runId, kind = "exit", reason = "invalid", message = "Running code needs Windows for now." });
                return;
            }

            if (!_slots.Wait(0))
            {
                await Send(new { runId, kind = "status", status = "waiting" });
                await _slots.WaitAsync(token);
            }
            try
            {
                var built = await BuildAsync(request.Code, packageList, extras.Files, s => Send(new { runId, kind = "status", status = s }), token, web);
                folder = built.Folder;
                var c = built.Compile;
                await Send(new { runId, kind = "compiled", ok = c.Success, ms = c.Milliseconds, messages = c.Messages });
                if (folder is null)
                {
                    await Send(new { runId, kind = "exit", reason = "compile-error" });
                    return;
                }

                var clock = Stopwatch.StartNew();
                using var process = new ConsoleProcess(DotnetExe, [Path.Combine(folder, "Program.dll"), .. request.Args ?? []],
                    folder, request.Columns, request.Rows, _limits.MemoryLimitMb * 1024L * 1024L);
                session.Process = process;
                if (session.StopReason is not null) process.Kill();     // Stop was pressed while it was starting
                await Send(new { runId, kind = "status", status = "running" });

                var watchdog = WatchAsync(session, process, clock);
                var sent = 0;
                var text = new StringBuilder();
                while (await process.Output.WaitToReadAsync(CancellationToken.None))
                {
                    text.Clear();
                    while (text.Length < 32_000 && process.Output.TryRead(out var chunk)) text.Append(chunk);
                    if (sent >= _limits.MaxOutputCharacters) continue;      // over the limit: keep reading, stop sending
                    sent += text.Length;
                    await Send(new { runId, kind = "output", text = text.ToString() });
                    if (sent >= _limits.MaxOutputCharacters)
                    {
                        session.StopReason ??= "output-limit";
                        process.Kill();
                    }
                }
                await process.Exited;
                await watchdog;
                await Send(new { runId, kind = "exit", reason = session.StopReason ?? "finished", exitCode = process.ExitCode, ms = clock.ElapsedMilliseconds });
            }
            finally
            {
                _slots.Release();
            }
        }
        catch (OperationCanceledException)
        {
            await Send(new { runId, kind = "exit", reason = "stopped" });
        }
        catch (Exception ex)
        {
            log.LogError(ex, "A run failed.");
            await Send(new { runId, kind = "exit", reason = "error", message = ex.Message });
        }
        finally
        {
            _sessions.TryRemove(new(connectionId, session));
            DeleteFolder(folder);
        }
    }

    /// <summary>Checks the limits every quarter of a second, and stops the program if it goes over one.</summary>
    private async Task WatchAsync(Session session, ConsoleProcess process, Stopwatch clock)
    {
        while (!process.Exited.IsCompleted)
        {
            await Task.WhenAny(process.Exited, Task.Delay(250));
            if (process.Exited.IsCompleted) break;
            if (process.CpuTime.TotalSeconds > _limits.MaxCpuSeconds)
            {
                session.StopReason ??= "cpu-limit";
                process.Kill();
            }
            else if (clock.Elapsed.TotalMinutes > _limits.MaxMinutes)
            {
                session.StopReason ??= "time-limit";
                process.Kill();
            }
        }
    }

    /// <summary>The libraries of a course and, unless withFiles is false, its shared files (none for null or an unknown course).</summary>
    public async Task<CourseExtras> CourseExtrasAsync(string? course, bool? withFiles = true)
    {
        if (string.IsNullOrEmpty(course)) return CourseExtras.None;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourseDb>();
        var info = await db.CourseInfo.AsNoTracking().Where(c => c.Slug == course)
            .Select(c => new { c.FilesJson, c.Packages, c.Web, c.SelfHosted }).FirstOrDefaultAsync();
        return info is null ? CourseExtras.None : new CourseExtras(withFiles == false ? [] : CodeFile.Parse(info.FilesJson), info.Packages, info.Web, info.SelfHosted);
    }

    /// <summary>The libraries for a run: the course's own, then the example's, without repeats.</summary>
    public static List<string> AllPackages(CourseExtras extras, List<string>? requested) =>
        [.. extras.Packages.Concat(requested ?? []).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Problems with a request, or null if it's fine.</summary>
    public async Task<string?> ValidateAsync(string code, List<string>? args, List<string>? requested, WebFiles? web = null)
    {
        if (code.Length > 100_000) return "That program is too long to run here (over 100,000 characters).";
        if (args is { Count: > 20 } || args?.Any(a => a.Length > 200) == true) return "Too many command line arguments.";
        if (web?.Requests?.Length > WebFiles.MaxLength || web?.Appsettings?.Length > WebFiles.MaxLength)
            return "requests.http or appsettings.json is too long to use here (over 20,000 characters).";
        if (requested is not { Count: > 0 }) return null;
        if (requested.Any(p => !PackageCache.PackagePattern().IsMatch(p))) return "A library name isn't valid.";

        // Only the libraries the course itself uses can be downloaded.
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CourseDb>();
        var allowed = (await db.Topics.AsNoTracking().Select(t => t.Content).ToListAsync())
            .SelectMany(c => c?.Packages ?? [])
            .Concat((await db.Modules.AsNoTracking().Select(m => m.Practice).ToListAsync()).SelectMany(p => p?.Packages ?? []))
            .Concat((await db.CourseInfo.AsNoTracking().Select(c => c.Packages).ToListAsync()).SelectMany(p => p))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var unknown = requested.Where(p => !allowed.Contains(p)).ToList();
        return unknown.Count == 0 ? null : $"Only the libraries used in the course can be used here. Not allowed: {string.Join(", ", unknown)}.";
    }

    /// <summary>
    /// Compiles the code and, if that works, writes the program to its own folder.
    /// web: an ASP.NET Core app, written with its requests.http and appsettings.json.
    /// </summary>
    public async Task<BuiltProgram> BuildAsync(string code, IReadOnlyList<string> packageList, IReadOnlyList<CodeFile> extraFiles, Func<string, Task> status, CancellationToken token, WebFiles? web = null)
    {
        PackageSet? set = null;
        if (packageList.Count > 0)
        {
            await status("libraries");
            set = await packages.GetAsync(packageList, web is not null).WaitAsync(token);
        }
        await status("compiling");
        var result = await Task.Run(() => compiler.Compile(code, set?.LibraryFiles ?? [], extraFiles, web is not null, web?.SelfHosted == true, set?.Usings), token);
        if (!result.Success) return new BuiltProgram(result, null);

        var folder = Path.Combine(paths.Runner, "runs", Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(folder);
        if (set is not null) CopyLibraries(set.Folder, folder);
        else await File.WriteAllTextAsync(Path.Combine(folder, "Program.runtimeconfig.json"), CSharpCompiler.RuntimeConfig(web is not null), token);
        await File.WriteAllBytesAsync(Path.Combine(folder, "Program.dll"), result.Assembly, token);
        if (web is not null) await web.WriteToAsync(folder, token);
        return new BuiltProgram(result, folder);
    }

    private static void CopyLibraries(string from, string to)
    {
        string[] skip = ["Program.dll", "Program.pdb", "Program.exe", ".ready", "appsettings.json", "appsettings.Development.json"];
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(from, file);
            if (skip.Contains(relative, StringComparer.OrdinalIgnoreCase)) continue;
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>Deletes a run's folder. A program that just ended can hold its files for a moment, so it retries.</summary>
    public static void DeleteFolder(string? folder)
    {
        if (folder is null) return;
        _ = Task.Run(async () =>
        {
            for (var attempt = 0; attempt < 10 && Directory.Exists(folder); attempt++)
            {
                try { Directory.Delete(folder, true); }
                catch (IOException) { await Task.Delay(500); }
                catch (UnauthorizedAccessException) { await Task.Delay(500); }
            }
        });
    }

    /// <summary>Removes run folders left behind if the backend was closed in the middle of a run.</summary>
    public void CleanUpOldRuns()
    {
        var runs = Path.Combine(paths.Runner, "runs");
        if (!Directory.Exists(runs)) return;
        foreach (var folder in Directory.EnumerateDirectories(runs)) DeleteFolder(folder);
    }
}

/// <summary>
/// The live connection the browser's terminal talks to (SignalR, at /hubs/run).
/// Browser → backend: Run, Input (keys typed), Resize, Stop.  Backend → browser: "run" events.
/// </summary>
public sealed class RunHub(RunService runs) : Hub
{
    public Task Run(RunRequest request) => runs.StartAsync(Context.ConnectionId, request);
    public void Input(string keys) => runs.Input(Context.ConnectionId, keys);
    public void Resize(int columns, int rows) => runs.Resize(Context.ConnectionId, columns, rows);
    public void Stop() => runs.Stop(Context.ConnectionId);

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        runs.Stop(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }
}
