// ─────────────────────────────────────────────────────────────────────────────
// The course platform's backend: an ASP.NET Core Web API.
//
//   cd backend
//   dotnet run          → http://localhost:5080
//
// What it does:
//   /api/courses, /api/modules/{slug}, /api/finish/{slug}  the lessons (from the database)
//   /hubs/run                                              Run: compiles and runs code in a real console
//   /api/run/sql                                           Run for SQL: runs a script on a fresh practice database
//   /api/auth/..., /api/progress/...                       accounts, and each learner's progress
//   /api/admin/...                                         the trainer's tools: learners, lesson editor
//   /api/health                                            is it running? any content problems?
//   everything else                                        the website itself (after "npm run build")
// ─────────────────────────────────────────────────────────────────────────────
using CoursePlatform;
using CoursePlatform.Accounts;
using CoursePlatform.Admin;
using CoursePlatform.Content;
using CoursePlatform.Data;
using CoursePlatform.Running;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

var builder = WebApplication.CreateBuilder(args);

var paths = CoursePaths.Find(builder.Environment.ContentRootPath, AppContext.BaseDirectory);
builder.Services.AddSingleton(paths);

// dotnet run -- --check-content : check the content files, then stop.
if (args.Contains("--check-content")) return await ContentCheck.RunAsync(paths);
// dotnet run -- --run-sql jobs.json : run SQL examples for tools/verify-examples.mjs, then stop.
if (args is ["--run-sql", var jobFile]) return await SqlEndpoints.RunJobsAsync(paths, jobFile);

builder.Services.AddDbContext<CourseDb>(o => o.UseSqlite($"Data Source={paths.Database}"));
builder.Services.ConfigureHttpJsonOptions(o => ContentJson.Configure(o.SerializerOptions));

builder.Services.AddSingleton<ContentImporter>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<ContentImporter>());

builder.Services.Configure<RunnerOptions>(builder.Configuration.GetSection("Runner"));
builder.Services.AddSingleton<CSharpCompiler>();
builder.Services.AddSingleton<PackageCache>();
builder.Services.AddSingleton<RunService>();
builder.Services.AddSingleton<ExampleChecker>();
builder.Services.Configure<SqlRunnerOptions>(builder.Configuration.GetSection("SqlRunner"));
builder.Services.AddSingleton<SqlRunner>();
builder.Services.AddSignalR().AddJsonProtocol(o => ContentJson.Configure(o.PayloadSerializerOptions));

builder.AddCourseSecurity(paths);

var app = builder.Build();

// Create or update the database tables, then copy the content files in.
using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<CourseDb>().Database.MigrateAsync();
}
await app.Services.GetRequiredService<ContentImporter>().ImportIfChangedAsync();

app.Services.GetRequiredService<RunService>().CleanUpOldRuns();
_ = Task.Run(() => app.Services.GetRequiredService<CSharpCompiler>().WarmUp());
// Start LocalDB and prepare the SQL course's practice database, so the first SQL Run is quick.
_ = Task.Run(async () =>
{
    using var scope = app.Services.CreateScope();
    var script = await scope.ServiceProvider.GetRequiredService<CourseDb>().CourseInfo
        .Where(c => c.DatabaseScript != null).Select(c => c.DatabaseScript).FirstOrDefaultAsync();
    if (script is not null) await app.Services.GetRequiredService<SqlRunner>().WarmUpAsync(script);
});

app.UseOriginCheck();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/api/health", (ContentImporter content, SqlRunner sql) => new
{
    ok = true,
    canRun = OperatingSystem.IsWindows(),
    canRunSql = sql.Unavailable is null,
    sqlProblem = sql.Unavailable,
    contentErrors = content.Errors,
    contentWarnings = content.Warnings,
});
app.MapContentApi();
app.MapAccountApi();
app.MapAdminApi();
app.MapHub<RunHub>("/hubs/run");
app.MapSqlRunApi();
app.MapFallback("/api/{**path}", () => Results.NotFound());

// The built website (frontend/dist), so one "dotnet run" serves everything at http://localhost:5080.
if (Directory.Exists(paths.FrontendBuild))
{
    var site = new PhysicalFileProvider(paths.FrontendBuild);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = site });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = site });
    app.MapFallbackToFile("index.html", new StaticFileOptions { FileProvider = site });
}

app.Run();
return 0;
