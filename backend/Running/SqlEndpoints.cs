using System.Text.Json;
using CoursePlatform.Content;
using CoursePlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Running;

/// <summary>Run for SQL lessons: POST /api/run/sql, and "dotnet CoursePlatform.dll --run-sql jobs.json" for the checker.</summary>
public static class SqlEndpoints
{
    public static void MapSqlRunApi(this WebApplication app)
    {
        app.MapPost("/api/run/sql", async (SqlRunRequest request, CourseDb db, SqlRunner runner, CancellationToken ct) =>
        {
            var script = await db.CourseInfo.AsNoTracking()
                .Where(c => c.Slug == request.Course)
                .Select(c => c.DatabaseScript)
                .FirstOrDefaultAsync(ct);
            if (script is null) return Results.Json(new { error = "That course has no practice database." }, statusCode: 400);
            var result = await runner.RunAsync(request, script, prepareNextInBackground: true, ct);
            return result.Problem is null ? Results.Ok(result) : Results.Json(new { error = result.Problem }, statusCode: 400);
        }).RequireRateLimiting("run-sql");
    }

    public sealed record Job(string Id, List<string>? Code, List<SqlStep>? Steps, List<string>? Setup);
    public sealed record JobFile(string Course, List<Job> Jobs);
    public sealed record JobResult(string Id, List<string> Lines, string? Problem, long Ms);

    /// <summary>
    /// The checker (tools/verify-examples.mjs) sends every SQL example of a module at once and gets back
    /// what each one really returns. Reads the jobs from a file and writes the results as JSON to stdout.
    /// </summary>
    public static async Task<int> RunJobsAsync(CoursePaths paths, string jobFile)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var jobs = JsonSerializer.Deserialize<JobFile>(await File.ReadAllTextAsync(jobFile), ContentJson.Web)!;
        var scriptFile = paths.DatabaseScript(jobs.Course);
        if (!File.Exists(scriptFile))
        {
            Console.Error.WriteLine($"No practice database script at {scriptFile}.");
            return 2;
        }
        var script = (await File.ReadAllTextAsync(scriptFile)).ReplaceLineEndings("\n");
        using var logs = LoggerFactory.Create(b => b.AddSimpleConsole().SetMinimumLevel(LogLevel.Warning));
        var runner = new SqlRunner(Microsoft.Extensions.Options.Options.Create(new SqlRunnerOptions()), logs.CreateLogger<SqlRunner>());

        var results = new List<JobResult>();
        foreach (var job in jobs.Jobs)
        {
            var r = await runner.RunAsync(new SqlRunRequest(jobs.Course, job.Code, job.Steps, job.Setup), script, prepareNextInBackground: false, CancellationToken.None);
            results.Add(new JobResult(job.Id, r.Lines, r.Problem, r.Ms));
        }
        Console.WriteLine(JsonSerializer.Serialize(results, ContentJson.Web));
        return 0;
    }
}
