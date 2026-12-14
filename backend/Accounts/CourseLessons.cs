using CoursePlatform.Data;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Accounts;

/// <summary>
/// The ids of every lesson, the same way the website builds them:
/// "module/topic", "module/practice", "module/self-check", "module/quiz" and "finish/page".
/// Module and finish slugs are unique across courses, so an id belongs to exactly one course.
/// Progress is only kept for real lessons, so a typo or an old lesson never counts.
/// </summary>
public static class CourseLessons
{
    public static async Task<HashSet<string>> IdsAsync(CourseDb db) =>
        (await IdsByCourseAsync(db)).Values.SelectMany(ids => ids).ToHashSet(StringComparer.Ordinal);

    /// <summary>The lesson ids of each course, keyed by the course slug, in catalog order.</summary>
    public static async Task<Dictionary<string, HashSet<string>>> IdsByCourseAsync(CourseDb db)
    {
        var courses = await db.CourseInfo.AsNoTracking().OrderBy(c => c.Position).Select(c => c.Slug).ToListAsync();
        var result = courses.ToDictionary(c => c, _ => new HashSet<string>(StringComparer.Ordinal));

        var modules = await db.Modules.AsNoTracking()
            .Select(m => new { m.CourseSlug, m.Slug, Topics = m.Topics.Select(t => t.Slug).ToList() })
            .ToListAsync();
        foreach (var m in modules)
        {
            if (!result.TryGetValue(m.CourseSlug, out var ids)) continue;
            foreach (var topic in m.Topics) ids.Add($"{m.Slug}/{topic}");
            ids.Add($"{m.Slug}/practice");
            ids.Add($"{m.Slug}/self-check");
            ids.Add($"{m.Slug}/quiz");
        }
        foreach (var page in await db.FinishPages.AsNoTracking().Select(f => new { f.CourseSlug, f.Slug }).ToListAsync())
        {
            if (result.TryGetValue(page.CourseSlug, out var ids)) ids.Add($"finish/{page.Slug}");
        }
        return result;
    }

    public static async Task<HashSet<string>> ModuleSlugsAsync(CourseDb db) =>
        (await db.Modules.AsNoTracking().Select(m => m.Slug).ToListAsync()).ToHashSet(StringComparer.Ordinal);
}
