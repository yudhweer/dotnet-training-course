using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoursePlatform.Content;

/// <summary>
/// <c>dotnet run -- --check-content</c>: reads every content file the way the backend does and reports
/// problems, without starting the website. It also makes sure that nothing in a file is lost on its way
/// into the database, and that saving a file from the admin screen would keep its layout.
/// </summary>
public static class ContentCheck
{
    public static async Task<int> RunAsync(CoursePaths paths)
    {
        var importer = new ContentImporter(null!, paths, NullLogger<ContentImporter>.Instance);
        var loaded = await importer.LoadAsync();
        var failures = loaded.Errors.Select(e => $"✗ {e}").ToList();

        var files = loaded.Courses.SelectMany<ContentImporter.LoadedCourse, string>(course => Directory.Exists(paths.Modules(course.Slug))
            ? Directory.EnumerateFiles(paths.Modules(course.Slug), "*.json").Order()
            : []);
        foreach (var file in files)
        {
            var name = Path.GetRelativePath(paths.Content, file).Replace('\\', '/');
            var text = await File.ReadAllTextAsync(file);
            var original = JsonNode.Parse(text)!;

            var typed = JsonSerializer.Deserialize<ModuleFile>(text, ContentJson.Strict)!;
            var copy = JsonSerializer.SerializeToNode(typed, ContentJson.Web);
            if (!JsonNode.DeepEquals(original, copy)) failures.Add($"✗ {name}: the database copy would differ from the file.");

            if (ContentRules.ToFileText(original) != text.ReplaceLineEndings("\n"))
                failures.Add($"✗ {name}: saving it from the admin screen would change its layout.");
        }

        foreach (var w in loaded.Warnings) Console.WriteLine($"⚠ {w}");
        foreach (var f in failures) Console.WriteLine(f);
        Console.WriteLine(failures.Count == 0
            ? $"✓ All content files are fine ({loaded.Courses.Count} courses, {loaded.ModuleCount} modules, {loaded.FinishCount} finish pages)."
            : $"{failures.Count} problem(s).");
        return failures.Count == 0 ? 0 : 1;
    }
}
