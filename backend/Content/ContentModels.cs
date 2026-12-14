using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoursePlatform.Content;

// ─────────────────────────────────────────────────────────────────────────────
// The shapes of the JSON files in content/ (see content/README.md).
// Reading is strict: a field this code doesn't know about is an error, so nothing
// in a file can be lost on its way into the database.
// The property order below is the order the files use, so a saved file reads the same.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>
/// content/catalog.json: the courses, in the order the website lists them. Either a plain list ("courses"),
/// or groups of courses with a heading ("tracks"), like "Start here" and "After the Web API course".
/// </summary>
public sealed record CatalogFile
{
    public List<string>? Courses { get; init; }
    public List<CatalogTrack>? Tracks { get; init; }
}

/// <summary>A group of courses on the course list and in the course menu.</summary>
public sealed record CatalogTrack
{
    public required string Title { get; init; }
    /// <summary>One or two sentences under the heading on the course list.</summary>
    public string? Summary { get; init; }
    public required List<string> Courses { get; init; }
}

/// <summary>content/&lt;course&gt;/course.json: one course's outline.</summary>
public sealed record CourseFile
{
    public required string Title { get; init; }
    /// <summary>A short name for menus, like "C# and .NET".</summary>
    public required string Short { get; init; }
    /// <summary>1 to 4 characters on the course's badge, like "API" (default: "C#", or "SQL" for a SQL course).</summary>
    public string? Logo { get; init; }
    /// <summary>What the examples are written in: "csharp" or "sql".</summary>
    public required string Language { get; init; }
    /// <summary>NuGet libraries every C# example of the course uses, like "Microsoft.EntityFrameworkCore.Sqlite@9.0.23".</summary>
    public List<string>? Packages { get; init; }
    /// <summary>Code files in content/&lt;course&gt;/files/ that every C# example is built with, like "Shop.cs".</summary>
    public List<string>? Files { get; init; }
    /// <summary>true: the examples are ASP.NET Core apps (the Web API course). Run sends their requests.http to them.</summary>
    public bool? Web { get; init; }
    /// <summary>With web: each example starts its own app, talks to it (like a SignalR client) and stops it. No requests.http.</summary>
    public bool? SelfHosted { get; init; }
    public required string Subtitle { get; init; }
    public required JsonElement Schedule { get; init; }
    public required JsonElement Audience { get; init; }
    public required List<string> Outcomes { get; init; }
    public required List<LevelFile> Levels { get; init; }
    public required JsonElement LessonFormat { get; init; }
    public required List<OutlineModule> Modules { get; init; }
    public required FinishOutline Finish { get; init; }
}

public sealed record LevelFile
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Summary { get; init; }
}

public sealed record OutlineModule
{
    public required int Number { get; init; }
    public required string Slug { get; init; }
    public required string Title { get; init; }
    public required string Level { get; init; }
    public required int Days { get; init; }
    public string? Note { get; init; }
    public string? Tag { get; init; }
    public required List<OutlineTopic> Topics { get; init; }
}

public sealed record OutlineTopic
{
    public required string Slug { get; init; }
    public required string Title { get; init; }
    public string? Tag { get; init; }
    public string? Note { get; init; }
}

public sealed record FinishOutline
{
    public required string Title { get; init; }
    public required int Days { get; init; }
    public required List<FinishItem> Items { get; init; }
}

public sealed record FinishItem
{
    public required string Slug { get; init; }
    public required string Title { get; init; }
}

/// <summary>content/&lt;course&gt;/modules/NN-slug.json: the lessons of one module.</summary>
public sealed record ModuleFile
{
    public required List<string> Goals { get; init; }
    public required List<TopicContent> Topics { get; init; }
    public required PracticeContent Practice { get; init; }
    public required List<SelfCheckItem> SelfCheck { get; init; }
    public List<QuizQuestion>? Quiz { get; init; }
}

/// <summary>One topic's lesson: what it is, a daily-life comparison, a tiny example and why it matters.</summary>
public sealed record TopicContent
{
    public required string Slug { get; init; }
    public required string What { get; init; }
    public required string Analogy { get; init; }
    public List<string>? Args { get; init; }
    public string? Filename { get; init; }
    public string? Lang { get; init; }
    public List<string>? Code { get; init; }
    /// <summary>SQL only: code typed in two or three query windows, one step at a time (instead of code).</summary>
    public List<SqlStepContent>? Steps { get; init; }
    public List<string>? Output { get; init; }
    /// <summary>Front-end examples: what the page showed in the browser when the example really ran.</summary>
    public ScreenContent? Screen { get; init; }
    public bool? AnyOrder { get; init; }
    public List<string>? Packages { get; init; }
    /// <summary>false: this example doesn't use the course's shared files (it brings its own classes).</summary>
    public bool? Shared { get; init; }
    public string? CodeNote { get; init; }
    public bool? AllowWarnings { get; init; }
    public bool? Fragment { get; init; }
    /// <summary>A recorded fragment's command, like "dotnet test", shown in the terminal instead of dotnet run.</summary>
    public string? RunCommand { get; init; }
    /// <summary>true: the code holds a terminal command that must stay on one line, so the checker doesn't warn about its length.</summary>
    public bool? LongLinesOk { get; init; }
    /// <summary>Web course: requests.http, the requests sent to the app once it has started (shown in its own tab).</summary>
    public List<string>? Requests { get; init; }
    /// <summary>Web course: the example's own appsettings.json (otherwise it gets a new project's).</summary>
    public List<string>? Appsettings { get; init; }
    public required string Why { get; init; }
}

/// <summary>
/// What a web page showed in the browser: its address, and its text line by line. A line that
/// starts with "▸ " is something the learner does, like "▸ Click Book"; the lines after it are
/// what the page shows next.
/// </summary>
public sealed record ScreenContent
{
    public required string Url { get; init; }
    public required List<string> Lines { get; init; }
}

/// <summary>One step of a SQL example that uses several query windows (connections), like two people at once.</summary>
public sealed record SqlStepContent
{
    public required int Window { get; init; }
    public required List<string> Code { get; init; }
}

public sealed record PracticeContent
{
    public required string Title { get; init; }
    public required string Task { get; init; }
    public required List<string> Steps { get; init; }
    public List<string>? Starter { get; init; }
    public List<string>? Expected { get; init; }
    public required string Hint { get; init; }
    public required List<string> Solution { get; init; }
    public List<string>? Output { get; init; }
    /// <summary>Front-end practice: what the finished page should show in the browser.</summary>
    public ScreenContent? Screen { get; init; }
    public bool? AnyOrder { get; init; }
    public List<string>? Packages { get; init; }
    public bool? Shared { get; init; }
    /// <summary>Web course: requests.http for the starter and the solution.</summary>
    public List<string>? Requests { get; init; }
    /// <summary>Web course: appsettings.json for the starter and the solution.</summary>
    public List<string>? Appsettings { get; init; }
    /// <summary>The file the learner writes, like "PriceTests.cs" (default: Program.cs).</summary>
    public string? Filename { get; init; }
    /// <summary>The file's language when it isn't C#, like "dockerfile" or "yaml" (then the practice is a fragment).</summary>
    public string? Lang { get; init; }
    /// <summary>Code that can't run on this site, like a test class: shown with its recorded output, never built.</summary>
    public bool? Fragment { get; init; }
    /// <summary>A fragment's command, like "dotnet test", shown in the terminal instead of dotnet run.</summary>
    public string? RunCommand { get; init; }
}

public sealed record SelfCheckItem
{
    public required string Q { get; init; }
    public required string A { get; init; }
    public bool? Interview { get; init; }
}

public sealed record QuizQuestion
{
    public required string Q { get; init; }
    public List<string>? Code { get; init; }
    /// <summary>The code's language when it isn't the course's, like "javascript" (then it never runs here).</summary>
    public string? Lang { get; init; }
    public required List<string> Options { get; init; }
    public required int Answer { get; init; }
    public bool? Runs { get; init; }
    public bool? Fails { get; init; }
    public bool? Fragment { get; init; }
    public bool? Shared { get; init; }
    public bool? Mono { get; init; }
    /// <summary>Web course: requests.http sent to the code's app.</summary>
    public List<string>? Requests { get; init; }
    /// <summary>Web course, with runs: the right answer is the status line of each response ("404 Not Found"), not the whole output.</summary>
    public bool? Status { get; init; }
    /// <summary>Web course, with runs: the right answer is the body of each response, one after another, not the whole output.</summary>
    public bool? Body { get; init; }
    public required string Why { get; init; }
    public string? Topic { get; init; }
}

/// <summary>JSON settings shared by the files, the database columns and the web API.</summary>
public static class ContentJson
{
    /// <summary>Reading content files: strict, so a typo in a field name is reported instead of ignored.</summary>
    public static readonly JsonSerializerOptions Strict = Configure(new JsonSerializerOptions
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    });

    /// <summary>Writing: camelCase names, missing values left out, and text like &lt;T&gt; kept readable.</summary>
    public static readonly JsonSerializerOptions Web = Configure(new JsonSerializerOptions());

    public static JsonSerializerOptions Configure(JsonSerializerOptions options)
    {
        options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        options.Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping;
        options.ReadCommentHandling = JsonCommentHandling.Disallow;
        return options;
    }
}
