using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using CoursePlatform.Data;
using CoursePlatform.Running;
using Microsoft.EntityFrameworkCore;

namespace CoursePlatform.Content;

/// <summary>
/// Copies the content/ files into the database: once at start-up, and again whenever a file changes
/// (for example when you save a lesson in VS Code). If a file has a mistake, the database keeps the last
/// good copy, and the problem is shown at /api/health and in the backend's log.
/// </summary>
public sealed partial class ContentImporter(IServiceScopeFactory scopes, CoursePaths paths, ILogger<ContentImporter> log)
    : BackgroundService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Mistakes found in the last import. Errors stop the import; warnings don't.</summary>
    public IReadOnlyList<string> Errors { get; private set; } = [];
    public IReadOnlyList<string> Warnings { get; private set; } = [];

    /// <summary>Imports the files if they changed since the last import.</summary>
    public async Task ImportIfChangedAsync(CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var hash = await HashContentAsync(ct);
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<CourseDb>();
            var stored = await db.CourseInfo.AsNoTracking().Select(c => c.ContentHash).FirstOrDefaultAsync(ct);
            if (stored == hash && Errors.Count == 0) return;

            var loaded = await LoadAsync(ct);
            if (loaded.Errors.Count > 0)
            {
                Errors = loaded.Errors;
                foreach (var e in loaded.Errors) log.LogError("Content not imported: {Problem}", e);
                return;
            }

            await ReplaceContentAsync(db, loaded, hash, ct);
            Errors = [];
            Warnings = loaded.Warnings;
            foreach (var w in loaded.Warnings) log.LogWarning("Content: {Problem}", w);
            log.LogInformation("Imported the course content ({Courses} courses, {Modules} modules written).", loaded.Courses.Count, loaded.ModuleCount);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Watches content/ and re-imports shortly after a file changes.</summary>
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var changed = new SemaphoreSlim(0);
        using var watcher = new FileSystemWatcher(paths.Content, "*.*")
        {
            IncludeSubdirectories = true,
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        FileSystemEventHandler onChange = (_, _) => changed.Release();
        watcher.Changed += onChange;
        watcher.Created += onChange;
        watcher.Deleted += onChange;
        watcher.Renamed += (_, _) => changed.Release();
        watcher.EnableRaisingEvents = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            await changed.WaitAsync(stoppingToken);
            // Editors often write a file in several steps: wait until it has been quiet for a moment.
            while (await changed.WaitAsync(400, stoppingToken)) { }
            try
            {
                await ImportIfChangedAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Re-importing the content failed.");
            }
        }
    }

    /// <summary>One course, read from its folder.</summary>
    public sealed record LoadedCourse(
        string Slug,
        CourseFile Course,
        Dictionary<string, ModuleFile> Modules,
        Dictionary<string, string> FinishPages,
        string? DatabaseScript,
        List<CodeFile> Files,
        CatalogTrack? Track = null);

    public sealed record Loaded(List<LoadedCourse> Courses, List<string> Errors, List<string> Warnings)
    {
        public int ModuleCount => Courses.Sum(c => c.Modules.Count);
        public int FinishCount => Courses.Sum(c => c.FinishPages.Count);
    }

    public static readonly string[] CourseLanguages = ["csharp", "sql"];

    /// <summary>Reads and checks every content file, without touching the database.</summary>
    public async Task<Loaded> LoadAsync(CancellationToken ct = default)
    {
        var errors = new List<string>();
        var warnings = new List<string>();
        var courses = new List<LoadedCourse>();

        var catalog = await ReadAsync<CatalogFile>(paths.Catalog, errors, ct);
        if (catalog is null) return new Loaded(courses, errors, warnings);

        // Lesson ids are "module/topic" and "finish/page", so module and finish slugs must be unique across courses.
        var moduleOwner = new Dictionary<string, string>();
        var finishOwner = new Dictionary<string, string>();

        if (catalog.Courses is not null && catalog.Tracks is not null) errors.Add("catalog.json: use either \"courses\" or \"tracks\", not both.");
        var entries = catalog.Tracks is not null
            ? catalog.Tracks.SelectMany(t => t.Courses.Select(c => (Slug: c, Track: (CatalogTrack?)t))).ToList()
            : (catalog.Courses ?? []).Select(c => (Slug: c, Track: (CatalogTrack?)null)).ToList();
        if (entries.Count == 0) errors.Add("catalog.json: there are no courses in it.");
        foreach (var twice in entries.GroupBy(e => e.Slug).Where(g => g.Count() > 1))
            errors.Add($"catalog.json: the course \"{twice.Key}\" is listed {twice.Count()} times.");

        foreach (var (slug, track) in entries.DistinctBy(e => e.Slug))
        {
            if (!SlugPattern().IsMatch(slug) || !Directory.Exists(paths.Course(slug)))
            {
                errors.Add($"catalog.json: there's no course folder content/{slug}.");
                continue;
            }
            var course = await ReadAsync<CourseFile>(Path.Combine(paths.Course(slug), "course.json"), errors, ct);
            if (course is null) continue;
            if (!CourseLanguages.Contains(course.Language))
                errors.Add($"{slug}/course.json: language must be one of {string.Join(", ", CourseLanguages)}.");
            if (course.Logo is { } logo && (logo.Length is < 1 or > 4 || logo.Trim() != logo))
                errors.Add($"{slug}/course.json: logo must be 1 to 4 characters, like \"API\".");
            if (course.SelfHosted == true && course.Web != true)
                errors.Add($"{slug}/course.json: selfHosted needs \"web\": true (the examples are ASP.NET Core apps).");

            foreach (var m in course.Modules)
            {
                if (!moduleOwner.TryAdd(m.Slug, slug))
                    errors.Add($"{slug}/course.json: the module slug \"{m.Slug}\" is also used in {moduleOwner[m.Slug]}. Module slugs must be unique across courses.");
            }
            foreach (var f in course.Finish.Items)
            {
                if (!finishOwner.TryAdd(f.Slug, slug))
                    errors.Add($"{slug}/course.json: the finish page slug \"{f.Slug}\" is also used in {finishOwner[f.Slug]}. Finish slugs must be unique across courses.");
            }

            var modules = new Dictionary<string, ModuleFile>();
            var outline = course.Modules.ToDictionary(m => $"{m.Number:00}-{m.Slug}.json", StringComparer.OrdinalIgnoreCase);
            var moduleDir = paths.Modules(slug);
            foreach (var file in Directory.Exists(moduleDir) ? Directory.EnumerateFiles(moduleDir, "*.json").Order() : Enumerable.Empty<string>())
            {
                var name = $"{slug}/modules/{Path.GetFileName(file)}";
                if (!outline.TryGetValue(Path.GetFileName(file), out var mod))
                {
                    errors.Add($"{name}: no module in {slug}/course.json matches this file name (it should be NN-slug.json).");
                    continue;
                }
                var content = await ReadAsync<ModuleFile>(file, errors, ct);
                if (content is null) continue;
                var problems = ContentRules.Check(content, mod);
                // A topic that isn't in the outline would be invisible: that's an error. The rest are warnings.
                errors.AddRange(problems.Where(ContentRules.IsSerious).Select(p => $"{name}: {p}"));
                warnings.AddRange(problems.Where(p => !ContentRules.IsSerious(p)).Select(p => $"{name}: {p}"));
                modules[mod.Slug] = content;
            }

            var finish = new Dictionary<string, string>();
            foreach (var item in course.Finish.Items)
            {
                var file = Path.Combine(paths.Finish(slug), $"{item.Slug}.json");
                if (!File.Exists(file)) continue;
                try
                {
                    var text = await ReadTextAsync(file, ct);
                    if (JsonNode.Parse(text) is not JsonObject) throw new JsonException("The file must hold one JSON object.");
                    finish[item.Slug] = text;
                }
                catch (JsonException ex)
                {
                    errors.Add($"{slug}/finish/{item.Slug}.json: {ex.Message}");
                }
            }

            string? script = null;
            if (course.Language == "sql")
            {
                var file = paths.DatabaseScript(slug);
                if (File.Exists(file)) script = (await ReadTextAsync(file, ct)).ReplaceLineEndings("\n");
                else errors.Add($"{slug}: a SQL course needs its practice database script, {slug}/database.sql.");
            }
            // Course-wide libraries and shared code files (like Shop.cs), built with every C# example.
            foreach (var p in course.Packages ?? [])
            {
                if (!PackageCache.PackagePattern().IsMatch(p))
                    errors.Add($"{slug}/course.json: \"{p}\" isn't a library name with a version, like \"Name@1.2.3\".");
            }
            var files = new List<CodeFile>();
            foreach (var name in course.Files ?? [])
            {
                var file = Path.Combine(paths.SharedFiles(slug), name);
                if (!CodeFile.NamePattern().IsMatch(name)) errors.Add($"{slug}/course.json: \"{name}\" isn't a valid code file name, like \"Shop.cs\".");
                else if (!File.Exists(file)) errors.Add($"{slug}/course.json: the shared file {slug}/files/{name} doesn't exist.");
                else files.Add(new CodeFile(name, (await ReadTextAsync(file, ct)).ReplaceLineEndings("\n")));
            }
            courses.Add(new LoadedCourse(slug, course, modules, finish, script, files, track));
        }

        // A "What to learn next" card can link to another course: { "title", "text", "course": "deploy" }
        var known = courses.Select(c => c.Slug).ToHashSet();
        foreach (var c in courses)
        {
            foreach (var (page, text) in c.FinishPages)
            {
                if (JsonNode.Parse(text)?["items"] is not JsonArray items) continue;
                foreach (var item in items)
                {
                    if (item?["course"] is not { } link) continue;
                    var target = link.GetValueKind() == JsonValueKind.String ? link.GetValue<string>() : null;
                    if (target is null || !known.Contains(target))
                        errors.Add($"{c.Slug}/finish/{page}.json: \"course\": {link.ToJsonString()} isn't a course in catalog.json.");
                    else if (target == c.Slug)
                        errors.Add($"{c.Slug}/finish/{page}.json: a card links to its own course, \"{target}\".");
                }
            }
        }
        return new Loaded(courses, errors, warnings);
    }

    private async Task ReplaceContentAsync(CourseDb db, Loaded loaded, string hash, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Topics.ExecuteDeleteAsync(ct);
        await db.Modules.ExecuteDeleteAsync(ct);
        await db.Levels.ExecuteDeleteAsync(ct);
        await db.FinishPages.ExecuteDeleteAsync(ct);
        await db.CourseInfo.ExecuteDeleteAsync(ct);

        foreach (var (lc, position) in loaded.Courses.Select((c, i) => (c, i)))
        {
            var c = lc.Course;
            db.CourseInfo.Add(new CourseInfo
            {
                Slug = lc.Slug,
                Position = position,
                Title = c.Title,
                Short = c.Short,
                Language = c.Language,
                Subtitle = c.Subtitle,
                ScheduleJson = c.Schedule.GetRawText(),
                AudienceJson = c.Audience.GetRawText(),
                Outcomes = c.Outcomes,
                LessonFormatJson = c.LessonFormat.GetRawText(),
                FinishTitle = c.Finish.Title,
                FinishDays = c.Finish.Days,
                DatabaseScript = lc.DatabaseScript,
                Packages = c.Packages ?? [],
                FilesJson = lc.Files.Count > 0 ? JsonSerializer.Serialize(lc.Files, CodeFile.Json) : null,
                Web = c.Web == true,
                SelfHosted = c.SelfHosted == true,
                Logo = c.Logo,
                Track = lc.Track?.Title,
                TrackSummary = lc.Track?.Summary,
                ContentHash = hash,
                ImportedAt = DateTime.UtcNow,
            });

            db.Levels.AddRange(c.Levels.Select((l, i) => new Level { CourseSlug = lc.Slug, Id = l.Id, Position = i, Name = l.Name, Summary = l.Summary }));

            foreach (var m in c.Modules)
            {
                lc.Modules.TryGetValue(m.Slug, out var lessons);
                var byTopic = lessons?.Topics.ToDictionary(t => t.Slug) ?? [];
                db.Modules.Add(new Module
                {
                    CourseSlug = lc.Slug,
                    Number = m.Number,
                    Slug = m.Slug,
                    Title = m.Title,
                    LevelId = m.Level,
                    Days = m.Days,
                    Note = m.Note,
                    Tag = m.Tag,
                    Goals = lessons?.Goals,
                    Practice = lessons?.Practice,
                    SelfCheck = lessons?.SelfCheck,
                    Quiz = lessons?.Quiz,
                    Topics = m.Topics.Select((t, i) => new Topic
                    {
                        Position = i,
                        Slug = t.Slug,
                        Title = t.Title,
                        Tag = t.Tag,
                        Note = t.Note,
                        Content = byTopic.GetValueOrDefault(t.Slug),
                    }).ToList(),
                });
            }

            db.FinishPages.AddRange(c.Finish.Items.Select((f, i) => new FinishPage
            {
                Slug = f.Slug,
                CourseSlug = lc.Slug,
                Position = i,
                Title = f.Title,
                ContentJson = lc.FinishPages.GetValueOrDefault(f.Slug),
            }));
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<T?> ReadAsync<T>(string file, List<string> errors, CancellationToken ct) where T : class
    {
        var shortName = Path.GetRelativePath(paths.Content, file).Replace('\\', '/');
        try
        {
            var text = await ReadTextAsync(file, ct);
            return JsonSerializer.Deserialize<T>(text, ContentJson.Strict) ?? throw new JsonException("The file is empty.");
        }
        catch (JsonException ex)
        {
            errors.Add($"{shortName}: {ex.Message}");
            return null;
        }
    }

    /// <summary>Reads a file, retrying for a moment if an editor is still writing it.</summary>
    public static async Task<string> ReadTextAsync(string file, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await File.ReadAllTextAsync(file, ct);
            }
            catch (IOException) when (attempt < 5)
            {
                await Task.Delay(150, ct);
            }
        }
    }

    /// <summary>A fingerprint of every content file: if any byte changes, so does this.</summary>
    private async Task<string> HashContentAsync(CancellationToken ct)
    {
        var files = Directory.EnumerateFiles(paths.Content, "*", SearchOption.AllDirectories)
            .Where(IsContentFile)
            .Select(f => (Full: f, Rel: Path.GetRelativePath(paths.Content, f).Replace('\\', '/')))
            .OrderBy(f => f.Rel, StringComparer.Ordinal);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var (full, rel) in files)
        {
            sha.AppendData(Encoding.UTF8.GetBytes(rel + "\0"));
            sha.AppendData(Encoding.UTF8.GetBytes(await ReadTextAsync(full, ct)));
            sha.AppendData([0]);
        }
        return Convert.ToHexString(sha.GetHashAndReset());
    }

    /// <summary>The files the course is made of: JSON lessons and SQL scripts (not the Markdown notes).</summary>
    private static bool IsContentFile(string file) =>
        file.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".sql", StringComparison.OrdinalIgnoreCase)
        || file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex("^[a-z0-9-]+$")]
    private static partial Regex SlugPattern();
}
