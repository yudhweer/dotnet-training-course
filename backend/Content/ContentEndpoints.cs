using System.Text.Json;
using CoursePlatform.Data;
using CoursePlatform.Running;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Content;

// The answers have the same shape as the files in content/, so the frontend reads them the same way.
// Additions: each course says its slug (its folder name), and "written" on each module and finish item
// says whether its lessons exist yet.

public sealed record CourseResponse(
    string Slug,
    string Title,
    string Short,
    string Language,
    List<string>? Packages,
    List<string>? Files,
    bool? Web,
    string Subtitle,
    JsonElement Schedule,
    JsonElement Audience,
    List<string> Outcomes,
    List<LevelFile> Levels,
    JsonElement LessonFormat,
    List<ModuleOutlineResponse> Modules,
    FinishResponse Finish,
    string? Logo = null,
    bool? SelfHosted = null,
    string? Track = null,
    string? TrackSummary = null);

public sealed record ModuleOutlineResponse(
    int Number, string Slug, string Title, string Level, int Days, string? Note, string? Tag, bool Written,
    List<OutlineTopic> Topics);

public sealed record FinishResponse(string Title, int Days, List<FinishItemResponse> Items);

public sealed record FinishItemResponse(string Slug, string Title, bool Written);

public static class ContentEndpoints
{
    public static void MapContentApi(this WebApplication app)
    {
        var api = app.MapGroup("/api");

        // Every course's outline, in catalog order. They're small, so the website loads them all at once.
        api.MapGet("/courses", async (CourseDb db) =>
        {
            var courses = await db.CourseInfo.AsNoTracking().OrderBy(c => c.Position).ToListAsync();
            if (courses.Count == 0) return Results.Problem("The course content hasn't been imported yet. Check the backend's log.");

            var levels = await db.Levels.AsNoTracking().OrderBy(l => l.Position).ToListAsync();
            var modules = await db.Modules.AsNoTracking().Include(m => m.Topics).OrderBy(m => m.Number).ToListAsync();
            var finish = await db.FinishPages.AsNoTracking().OrderBy(f => f.Position).ToListAsync();

            return Results.Ok(courses.Select(info => new CourseResponse(
                info.Slug,
                info.Title,
                info.Short,
                info.Language,
                info.Packages.Count > 0 ? info.Packages : null,
                info.FilesJson is null ? null : CodeFile.Parse(info.FilesJson).Select(f => f.Name).ToList(),
                info.Web ? true : null,
                info.Subtitle,
                Json(info.ScheduleJson),
                Json(info.AudienceJson),
                info.Outcomes,
                levels.Where(l => l.CourseSlug == info.Slug)
                    .Select(l => new LevelFile { Id = l.Id, Name = l.Name, Summary = l.Summary }).ToList(),
                Json(info.LessonFormatJson),
                modules.Where(m => m.CourseSlug == info.Slug).Select(m => new ModuleOutlineResponse(
                    m.Number, m.Slug, m.Title, m.LevelId, m.Days, m.Note, m.Tag, m.IsWritten,
                    m.Topics.OrderBy(t => t.Position)
                        .Select(t => new OutlineTopic { Slug = t.Slug, Title = t.Title, Tag = t.Tag, Note = t.Note })
                        .ToList())).ToList(),
                new FinishResponse(info.FinishTitle, info.FinishDays,
                    finish.Where(f => f.CourseSlug == info.Slug)
                        .Select(f => new FinishItemResponse(f.Slug, f.Title, f.ContentJson is not null)).ToList()),
                info.Logo,
                info.SelfHosted ? true : null,
                info.Track,
                info.TrackSummary)));
        });

        // A SQL course's practice database script, for "Download the practice database".
        api.MapGet("/courses/{slug}/database.sql", async (string slug, CourseDb db) =>
        {
            var script = await db.CourseInfo.AsNoTracking().Where(c => c.Slug == slug).Select(c => c.DatabaseScript).FirstOrDefaultAsync();
            return script is null ? Results.NotFound() : Results.Text(script, "text/plain; charset=utf-8");
        });

        // A course's shared code file (like Shop.cs), shown in its own tab and built with every example.
        api.MapGet("/courses/{slug}/files/{name}", async (string slug, string name, CourseDb db) =>
        {
            var json = await db.CourseInfo.AsNoTracking().Where(c => c.Slug == slug).Select(c => c.FilesJson).FirstOrDefaultAsync();
            var file = CodeFile.Parse(json).FirstOrDefault(f => f.Name == name);
            return file is null ? Results.NotFound() : Results.Text(file.Code, "text/plain; charset=utf-8");
        });

        api.MapGet("/modules/{slug}", async (string slug, CourseDb db) =>
        {
            var module = await db.Modules.AsNoTracking().Include(m => m.Topics).FirstOrDefaultAsync(m => m.Slug == slug);
            if (module is null || !module.IsWritten) return Results.NotFound();
            return Results.Ok(ToFile(module));
        });

        api.MapGet("/finish/{slug}", async (string slug, CourseDb db) =>
        {
            var page = await db.FinishPages.AsNoTracking().FirstOrDefaultAsync(f => f.Slug == slug);
            return page?.ContentJson is null ? Results.NotFound() : Results.Text(page.ContentJson, "application/json");
        });
    }

    /// <summary>A module from the database, in the same shape as its file.</summary>
    public static ModuleFile ToFile(Module module) => new()
    {
        Goals = module.Goals ?? [],
        Topics = module.Topics.OrderBy(t => t.Position).Where(t => t.Content is not null).Select(t => t.Content!).ToList(),
        Practice = module.Practice!,
        SelfCheck = module.SelfCheck ?? [],
        Quiz = module.Quiz,
    };

    private static JsonElement Json(string text) => JsonDocument.Parse(text).RootElement.Clone();
}
