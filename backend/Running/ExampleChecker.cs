using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using CoursePlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Running;

/// <summary>An example to check: its code, and what it should print (with typed input in {{double braces}}).</summary>
public sealed record CheckRequest(
    List<string> Code,
    List<string>? Output,
    List<string>? Args,
    List<string>? Packages,
    bool? AnyOrder,
    bool? AllowWarnings,
    bool? ExpectFailure,
    string? Lang = null,                 // "sql" for SQL examples; C# otherwise
    string? Course = null,               // SQL: whose practice database
    List<SqlStep>? Steps = null,         // SQL: a multi-window example
    bool? Values = false,                // SQL quiz: compare only the values (cells, messages), not the table layout
    bool? Shared = null,                 // C#: false = don't build with the course's shared files
    List<string>? Requests = null,       // web course: requests.http
    List<string>? Appsettings = null,    // web course: appsettings.json
    bool? Status = false,                // web quiz: compare only the responses' status lines
    bool? Body = false);                 // web quiz: compare only the responses' bodies

public sealed record CheckResult(bool Passed, string Summary, string? Expected, string? Actual, List<CompileMessage> Messages);

/// <summary>
/// Runs an example without a console window and compares what it prints with what the lesson says,
/// the same way tools/verify-examples.mjs does. The admin screen uses it to check an edited example.
/// </summary>
public sealed partial class ExampleChecker(RunService runs, SqlRunner sql, IServiceScopeFactory scopes)
{
    public async Task<CheckResult> CheckAsync(CheckRequest request, CancellationToken token)
    {
        if (request.Lang == "sql") return await CheckSqlAsync(request, token);

        // C# examples get their course's libraries, and its shared files (like Shop.cs) unless "shared": false.
        var extras = await runs.CourseExtrasAsync(request.Course, request.Shared);
        var packageList = RunService.AllPackages(extras, request.Packages);
        var web = extras.Web ? new WebFiles(Join(request.Requests), Join(request.Appsettings), extras.SelfHosted) : null;
        var problem = await runs.ValidateAsync(string.Join("\n", request.Code), request.Args, packageList, web);
        if (problem is not null) return new CheckResult(false, problem, null, null, []);

        var built = await runs.BuildAsync(string.Join("\n", request.Code), packageList, extras.Files, _ => Task.CompletedTask, token, web);
        var messages = built.Compile.Messages;
        try
        {
            if (built.Folder is null)
            {
                return request.ExpectFailure == true
                    ? new CheckResult(true, "It doesn't build, as expected.", null, null, messages)
                    : new CheckResult(false, "It doesn't build.", null, null, messages);
            }
            if (request.ExpectFailure != true && request.AllowWarnings != true && messages.Count > 0)
                return new CheckResult(false, "It builds, but with warnings.", null, null, messages);

            var (expected, input) = SplitInput(request.Output ?? []);
            var (exitCode, actual, timedOut) = await RunAsync(built.Folder, request.Args ?? [], input, token);
            if (web is not null)
            {
                // Tokens and trace ids are new every run, so they're compared as placeholders.
                expected = WebNormalise(expected);
                actual = WebNormalise(actual);
                if (request.Status == true) actual = StatusLines(actual);
                else if (request.Body == true) actual = BodyLines(actual);
            }

            if (timedOut) return new CheckResult(false, "It didn't finish within 30 seconds.", expected, actual, messages);
            if (request.ExpectFailure == true)
            {
                return exitCode != 0
                    ? new CheckResult(true, "It stops with an error, as expected.", null, actual, messages)
                    : new CheckResult(false, "It was expected to fail, but it ran without an error.", null, actual, messages);
            }
            if (exitCode != 0) return new CheckResult(false, $"It stopped with an error (exit code {exitCode}).", expected, actual, messages);
            if (request.Output is null) return new CheckResult(true, "It builds and runs without errors.", null, actual, messages);

            var same = request.AnyOrder == true
                ? Sorted(Normalise(actual)) == Sorted(Normalise(expected))
                : Normalise(actual) == Normalise(expected);
            return same
                ? new CheckResult(true, "It prints exactly what the lesson shows.", expected, actual, messages)
                : new CheckResult(false, "It prints something different from the lesson.", Normalise(expected), Normalise(actual), messages);
        }
        finally
        {
            RunService.DeleteFolder(built.Folder);
        }
    }

    /// <summary>A SQL example: run it on a fresh practice database and compare the result lines.</summary>
    private async Task<CheckResult> CheckSqlAsync(CheckRequest request, CancellationToken token)
    {
        string? script;
        using (var scope = scopes.CreateScope())
        {
            script = await scope.ServiceProvider.GetRequiredService<CourseDb>().CourseInfo.AsNoTracking()
                .Where(c => c.Slug == request.Course).Select(c => c.DatabaseScript).FirstOrDefaultAsync(token);
        }
        if (script is null) return new CheckResult(false, "This course has no practice database to run SQL on.", null, null, []);

        var r = await sql.RunAsync(new SqlRunRequest(request.Course!, request.Code, request.Steps), script, prepareNextInBackground: true, token);
        if (r.Problem is not null) return new CheckResult(false, r.Problem, null, null, []);
        var actual = request.Values == true ? SqlValues(r.Lines) : string.Join("\n", r.Lines);
        var failed = HasSqlError(r.Lines);

        if (request.ExpectFailure == true)
        {
            return failed
                ? new CheckResult(true, "It stops with an error, as expected.", null, actual, [])
                : new CheckResult(false, "It was expected to fail, but it ran without an error.", null, actual, []);
        }
        if (request.Output is null)
        {
            return failed
                ? new CheckResult(false, "It runs, but SQL Server reports an error.", null, actual, [])
                : new CheckResult(true, "It runs without errors.", null, actual, []);
        }
        var expected = string.Join("\n", request.Output);
        return SameSql(expected, actual)
            ? new CheckResult(true, "It gives exactly the result the lesson shows.", expected, actual, [])
            : new CheckResult(false, "It gives a different result from the lesson.", Normalise(expected), Normalise(actual), []);
    }

    /// <summary>Compares SQL results, ignoring the process number in deadlock messages (it's different every run).</summary>
    public static bool SameSql(string expected, string actual) =>
        ProcessId().Replace(Normalise(expected), "Process ID N") == ProcessId().Replace(Normalise(actual), "Process ID N");

    [GeneratedRegex(@"Process ID \d+")]
    private static partial Regex ProcessId();

    private static bool HasSqlError(List<string> lines) => lines.Any(l => SqlErrorHeader().IsMatch(l));

    [GeneratedRegex(@"^(Msg \d+, Level (1[1-9]|2\d), State \d+.*|Stopped)$")]
    private static partial Regex SqlErrorHeader();

    /// <summary>The values in a SQL result, one line per row with cells joined by ", " (the same as lib/sqlResults.js).</summary>
    public static string SqlValues(List<string> lines)
    {
        var values = new List<string>();
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i];
            if (line.Length == 0 || line.StartsWith(SqlRunner.StepMark, StringComparison.Ordinal)) continue;
            if (RowCount().IsMatch(line) || line == "Commands completed successfully.") continue;   // a quiz answer is about the data
            if (i + 1 < lines.Count && Dashes().IsMatch(lines[i + 1]))
            {
                var cols = Regex.Matches(lines[i + 1], "-+").Select(m => (m.Index, m.Length)).ToList();
                var j = i + 2;
                for (; j < lines.Count && lines[j].Length > 0; j++)
                {
                    var row = lines[j];
                    values.Add(string.Join(", ", cols.Select(c => c.Index >= row.Length ? "" : row.Substring(c.Index, Math.Min(c.Length, row.Length - c.Index)).TrimEnd())));
                }
                i = j;
                continue;
            }
            if (SqlErrorHeader().IsMatch(line) || line.StartsWith("Msg ", StringComparison.Ordinal))
            {
                if (i + 1 < lines.Count) values.Add(lines[i + 1]);
                i++;
                continue;
            }
            values.Add(line);
        }
        return string.Join("\n", values);
    }

    [GeneratedRegex(@"^\(\d+ rows? affected\)$")]
    private static partial Regex RowCount();

    [GeneratedRegex(@"^-+(  -+)*$")]
    private static partial Regex Dashes();

    private static async Task<(int ExitCode, string Output, bool TimedOut)> RunAsync(string folder, List<string> args, string input, CancellationToken token)
    {
        var start = new ProcessStartInfo(RunService.DotnetExe, [Path.Combine(folder, "Program.dll"), .. args])
        {
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(token);
        var errors = process.StandardError.ReadToEndAsync(token);
        try
        {
            await process.StandardInput.WriteAsync(input);
            process.StandardInput.Close();
        }
        catch (IOException) { }     // the program ended without reading its input

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            return (-1, await output, true);
        }
        // Only what the program prints normally is compared. Error text is added when it stopped with an error.
        var stdout = await output;
        var stderr = await errors;
        return (process.ExitCode, process.ExitCode == 0 ? stdout : stdout + stderr, false);
    }

    private static string? Join(List<string>? lines) => lines is null ? null : string.Join("\n", lines) + "\n";

    /// <summary>
    /// Values a web app makes new on every run: signed tokens (JWTs), trace ids ("00-…-…-00", or
    /// on their own as 32 hex digits), span ids (16 hex digits), Kestrel connection ids, GUIDs and
    /// timings in milliseconds ("completed after 9.68ms"), timestamps and durations ("00:00:00.0123456").
    /// They become placeholders, so a lesson's recorded output still matches a new run. Bare trace
    /// and span ids must have a letter in them, so plain numbers (like a test card number) stay.
    /// The same rules are in tools/verify-examples.mjs.
    /// </summary>
    public static string WebNormalise(string text)
    {
        text = Jwt().Replace(text, "<a JWT>");
        text = TraceId().Replace(text, "<a trace id>");
        text = Guid().Replace(text, "<a GUID>");
        text = BareTraceId().Replace(text, "<a trace id>");
        text = SpanId().Replace(text, "<a span id>");
        text = ConnectionId().Replace(text, "<a connection id>");
        text = Milliseconds().Replace(text, "<a time>");
        text = Timestamp().Replace(text, "<a time>");
        return Duration().Replace(text, "<a time>");
    }

    /// <summary>The status line of each response, without "HTTP/1.1 ": "200 OK", "404 Not Found".</summary>
    public static string StatusLines(string output) =>
        string.Join("\n", output.Replace("\r", "").Split('\n').Where(l => l.StartsWith("HTTP/1.1 ")).Select(l => l["HTTP/1.1 ".Length..].TrimEnd()));

    /// <summary>
    /// The body of each response, one after another ("1\n2"). A response is the lines from its "> GET …" line:
    /// the status line and headers, an empty line, then the body. A response without a body adds an empty line.
    /// </summary>
    public static string BodyLines(string output)
    {
        var bodies = new List<string>();
        List<string>? body = null;
        var inHeaders = false;
        foreach (var raw in output.Replace("\r", "").Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.StartsWith("> "))
            {
                if (body is not null) bodies.Add(string.Join("\n", body).Trim('\n'));
                body = [];
                inHeaders = true;
            }
            else if (body is null) continue;
            else if (inHeaders) inHeaders = line.Length > 0;
            else body.Add(line);
        }
        if (body is not null) bodies.Add(string.Join("\n", body).Trim('\n'));
        return string.Join("\n", bodies);
    }

    [GeneratedRegex(@"eyJ[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+\.[A-Za-z0-9_\-]+")]
    private static partial Regex Jwt();

    [GeneratedRegex(@"\b00-[0-9a-f]{32}-[0-9a-f]{16}-0[01]\b")]
    private static partial Regex TraceId();

    [GeneratedRegex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b")]
    private static partial Regex Guid();

    [GeneratedRegex(@"\b(?=[0-9]*[a-f])[0-9a-f]{32}\b")]
    private static partial Regex BareTraceId();

    [GeneratedRegex(@"\b(?=[0-9]*[a-f])[0-9a-f]{16}\b")]
    private static partial Regex SpanId();

    [GeneratedRegex(@"\b0H[0-9A-V]{11}\b")]
    private static partial Regex ConnectionId();

    [GeneratedRegex(@"\b\d+(?:\.\d+)?\s?ms\b")]
    private static partial Regex Milliseconds();

    [GeneratedRegex(@"\b\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(?:\.\d+)?(?:Z|[+-]\d{2}:\d{2})?")]
    private static partial Regex Timestamp();

    [GeneratedRegex(@"\b\d{2}:\d{2}:\d{2}\.\d{7}\b")]
    private static partial Regex Duration();

    /// <summary>"Your name? {{Asha}}" → the program should print "Your name? " and is given "Asha" as typed input.</summary>
    public static (string Expected, string Input) SplitInput(List<string> output)
    {
        var text = string.Join("\n", output);
        if (!text.Contains("{{")) return (text, "");
        var typed = Typed().Matches(text).Select(m => m.Groups[1].Value);
        return (TypedWithNewline().Replace(text, ""), string.Join("\n", typed) + "\n");
    }

    [GeneratedRegex(@"\{\{(.*?)\}\}")]
    private static partial Regex Typed();

    [GeneratedRegex(@"\{\{.*?\}\}(\n|$)")]
    private static partial Regex TypedWithNewline();

    private static string Normalise(string text) =>
        string.Join("\n", text.Replace("\r", "").Split('\n').Select(l => l.TrimEnd())).TrimEnd();

    private static string Sorted(string text) => string.Join("\n", text.Split('\n').Order(StringComparer.Ordinal));
}
