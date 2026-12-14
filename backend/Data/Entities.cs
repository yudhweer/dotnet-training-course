using CoursePlatform.Content;

namespace CoursePlatform.Data;

// ─────────────────────────────────────────────────────────────────────────────
// The database tables.
//
// Course content (courses, levels, modules, topics, finish pages) is a copy of the files in content/.
// Module slugs and finish-page slugs are unique across all courses, so a lesson id like
// "sql-joins/inner-join" or "finish/capstone" says which course it belongs to.
// The files stay the source: they are easy to read, and tools/verify-examples.mjs checks them.
// The backend re-imports them whenever they change, so the copy is always up to date.
//
// Learner data (users, progress, quiz results) lives only here.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>One course's overview (C#, SQL, …). One row per course, in the order of content/catalog.json.</summary>
public class CourseInfo
{
    public required string Slug { get; set; }      // the course's folder name: "csharp", "sql"
    public int Position { get; set; }
    public required string Title { get; set; }
    public required string Short { get; set; }
    public required string Language { get; set; }  // what its examples are written in: "csharp" or "sql"
    public required string Subtitle { get; set; }
    public required string ScheduleJson { get; set; }
    public required string AudienceJson { get; set; }
    public List<string> Outcomes { get; set; } = [];
    public required string LessonFormatJson { get; set; }
    public required string FinishTitle { get; set; }
    public int FinishDays { get; set; }

    /// <summary>A SQL course's practice database (content/sql/database.sql). Null for other courses.</summary>
    public string? DatabaseScript { get; set; }

    /// <summary>NuGet libraries every C# example of the course uses ("Name@1.2.3").</summary>
    public List<string> Packages { get; set; } = [];

    /// <summary>The course's shared code files, as JSON: [{ "name": "Shop.cs", "code": "…" }]. Null when it has none.</summary>
    public string? FilesJson { get; set; }

    /// <summary>true: its examples are ASP.NET Core apps (the Web API course).</summary>
    public bool Web { get; set; }

    /// <summary>With Web: each example starts its own app and talks to it (no requests.http).</summary>
    public bool SelfHosted { get; set; }

    /// <summary>The text on the course's badge, like "API". Null: "C#", or "SQL" for a SQL course.</summary>
    public string? Logo { get; set; }

    /// <summary>The catalog group the course is in (its heading and summary), or null when the catalog has no groups.</summary>
    public string? Track { get; set; }
    public string? TrackSummary { get; set; }

    /// <summary>A fingerprint of all content files, to tell when they have changed.</summary>
    public required string ContentHash { get; set; }
    public DateTime ImportedAt { get; set; }
}

public class Level
{
    public required string CourseSlug { get; set; }
    public required string Id { get; set; }          // "beginner"
    public int Position { get; set; }
    public required string Name { get; set; }
    public required string Summary { get; set; }
}

public class Module
{
    public int Id { get; set; }
    public required string CourseSlug { get; set; }
    public int Number { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public required string LevelId { get; set; }
    public int Days { get; set; }
    public string? Note { get; set; }
    public string? Tag { get; set; }
    public List<Topic> Topics { get; set; } = [];

    // The lessons. All null until the module's file has been written.
    public List<string>? Goals { get; set; }
    public PracticeContent? Practice { get; set; }
    public List<SelfCheckItem>? SelfCheck { get; set; }
    public List<QuizQuestion>? Quiz { get; set; }

    /// <summary>The module's file name in its course's modules folder, e.g. "02-csharp-basics.json".</summary>
    public string FileName => $"{Number:00}-{Slug}.json";
    public bool IsWritten => Goals is not null;
}

public class Topic
{
    public int Id { get; set; }
    public int ModuleId { get; set; }
    public Module? Module { get; set; }
    public int Position { get; set; }
    public required string Slug { get; set; }
    public required string Title { get; set; }
    public string? Tag { get; set; }
    public string? Note { get; set; }

    /// <summary>The lesson itself (stored as JSON). Null until written.</summary>
    public TopicContent? Content { get; set; }
}

/// <summary>A finish-line page: the capstone project or "What to learn next".</summary>
public class FinishPage
{
    public required string Slug { get; set; }
    public required string CourseSlug { get; set; }
    public int Position { get; set; }
    public required string Title { get; set; }
    public string? ContentJson { get; set; }
}

public static class Roles
{
    public const string Admin = "admin";
    public const string Learner = "learner";
}

public class User
{
    public int Id { get; set; }
    public required string Email { get; set; }      // always lower case
    public required string Name { get; set; }
    public required string PasswordHash { get; set; }
    public required string Role { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSeenAt { get; set; }
    public string? LastLesson { get; set; }
    public List<LessonProgress> Progress { get; set; } = [];
    public List<QuizResult> QuizResults { get; set; } = [];
}

/// <summary>One lesson a learner has marked as done. LessonId is like "csharp-basics/variables".</summary>
public class LessonProgress
{
    public int UserId { get; set; }
    public required string LessonId { get; set; }
    public DateTime DoneAt { get; set; }
}

/// <summary>A learner's best score in one module's quiz.</summary>
public class QuizResult
{
    public int UserId { get; set; }
    public required string ModuleSlug { get; set; }
    public int Correct { get; set; }
    public int Total { get; set; }
    public DateTime At { get; set; }
}
