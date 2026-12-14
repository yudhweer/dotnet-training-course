using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoursePlatform.Accounts;
using CoursePlatform.Content;
using CoursePlatform.Data;
using CoursePlatform.Running;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Admin;

public sealed record RoleRequest(string Role);
public sealed record SaveModuleRequest(string? Version, JsonObject Content);

/// <summary>
/// The trainer's tools (admin accounts only): see learners' progress, edit lessons, and check examples.
/// Saving a lesson writes its file in content/&lt;course&gt;/modules (the source of the course) and then refreshes the database.
/// </summary>
public static class AdminEndpoints
{
    public static void MapAdminApi(this WebApplication app)
    {
        var admin = app.MapGroup("/api/admin").RequireAuthorization("admin");

        admin.MapGet("/learners", async (CourseDb db) =>
        {
            // Only lessons that are still in the course count (a renamed topic leaves its old id behind).
            var lessons = await CourseLessons.IdsAsync(db);
            var byCourse = await CourseLessons.IdsByCourseAsync(db);
            var users = await db.Users.AsNoTracking().OrderBy(u => u.CreatedAt).Select(u => new
            {
                u.Id,
                u.Name,
                u.Email,
                u.Role,
                u.CreatedAt,
                u.LastSeenAt,
                u.LastLesson,
                Done = u.Progress.Select(p => p.LessonId).ToList(),
                quizzesPassed = u.QuizResults.Count(q => q.Correct * 5 >= q.Total * 4),
            }).ToListAsync();
            return Results.Ok(new
            {
                totalLessons = lessons.Count,
                courses = byCourse.ToDictionary(c => c.Key, c => c.Value.Count),
                users = users.Select(u => new
                {
                    u.Id, u.Name, u.Email, u.Role, u.CreatedAt, u.LastSeenAt, u.LastLesson,
                    lessonsDone = u.Done.Count(lessons.Contains),
                    courseDone = byCourse.ToDictionary(c => c.Key, c => u.Done.Count(c.Value.Contains)),
                    u.quizzesPassed,
                }),
            });
        });

        admin.MapPut("/users/{id:int}/role", async (int id, RoleRequest r, ClaimsPrincipal me, CourseDb db) =>
        {
            if (r.Role is not (Roles.Admin or Roles.Learner)) return Error("The role must be admin or learner.");
            var user = await db.Users.FindAsync(id);
            if (user is null) return Results.NotFound();
            if (r.Role == Roles.Learner && user.Role == Roles.Admin && await db.Users.CountAsync(u => u.Role == Roles.Admin) == 1)
                return Error("This is the only admin. Make someone else an admin first.");
            user.Role = r.Role;
            await db.SaveChangesAsync();
            return Results.NoContent();
        });

        admin.MapDelete("/users/{id:int}", async (int id, ClaimsPrincipal me, CourseDb db) =>
        {
            if (id == AccountEndpoints.UserId(me)) return Error("You can't delete your own account here.");
            var deleted = await db.Users.Where(u => u.Id == id).ExecuteDeleteAsync();
            return deleted == 0 ? Results.NotFound() : Results.NoContent();
        });

        // A module's lessons for editing, with a version, so two saves can't silently overwrite each other.
        admin.MapGet("/modules/{slug}", async (string slug, CourseDb db, CoursePaths paths) =>
        {
            var module = await db.Modules.AsNoTracking().Include(m => m.Topics).FirstOrDefaultAsync(m => m.Slug == slug);
            if (module is null) return Results.NotFound();
            var file = Path.Combine(paths.Modules(module.CourseSlug), module.FileName);
            if (!File.Exists(file)) return Results.Ok(new { version = (string?)null, content = (JsonNode?)null });
            var text = await File.ReadAllTextAsync(file);
            return Results.Ok(new { version = Version(text), content = JsonNode.Parse(text) });
        });

        admin.MapPut("/modules/{slug}", async (string slug, SaveModuleRequest r, CourseDb db, CoursePaths paths, ContentImporter importer) =>
        {
            var module = await db.Modules.AsNoTracking().Include(m => m.Topics).FirstOrDefaultAsync(m => m.Slug == slug);
            if (module is null) return Results.NotFound();

            ModuleFile lessons;
            try
            {
                lessons = r.Content.Deserialize<ModuleFile>(ContentJson.Strict) ?? throw new JsonException("The module is empty.");
            }
            catch (JsonException ex)
            {
                return Error(ex.Message);
            }
            var outline = new OutlineModule
            {
                Number = module.Number, Slug = module.Slug, Title = module.Title, Level = module.LevelId, Days = module.Days,
                Topics = module.Topics.OrderBy(t => t.Position).Select(t => new OutlineTopic { Slug = t.Slug, Title = t.Title }).ToList(),
            };
            var problems = ContentRules.Check(lessons, outline);
            if (problems.Count > 0) return Results.Json(new { error = "Please fix these first:", problems }, statusCode: 400);

            var file = Path.Combine(paths.Modules(module.CourseSlug), module.FileName);
            var current = File.Exists(file) ? await File.ReadAllTextAsync(file) : null;
            if (current is not null && r.Version != Version(current))
                return Error("This module was changed somewhere else (maybe in VS Code) after you opened it. Reload, then make your change again.", 409);

            var text = ContentRules.ToFileText(ContentRules.WithoutNulls(r.Content)!);
            await File.WriteAllTextAsync(file, text, new UTF8Encoding(false));
            await importer.ImportIfChangedAsync();
            return importer.Errors.Count > 0
                ? Error($"Saved, but the course couldn't be reloaded: {string.Join(" ", importer.Errors)}", 500)
                : Results.Ok(new { version = Version(text) });
        });

        // Runs an example and compares what it prints with what the lesson says.
        admin.MapPost("/check", async (CheckRequest r, ExampleChecker checker, CancellationToken ct) =>
            Results.Ok(await checker.CheckAsync(r, ct)));
    }

    private static string Version(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    private static IResult Error(string message, int status = 400) => Results.Json(new { error = message }, statusCode: status);
}
