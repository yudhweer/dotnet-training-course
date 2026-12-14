using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace CoursePlatform.Content;

/// <summary>
/// The rules a module file must follow (the same ones tools/verify-examples.mjs checks),
/// and how a module file is written back to disk so it looks like the hand-written ones.
/// </summary>
public static partial class ContentRules
{
    private static readonly string[] Languages =
    [
        "csharp", "sql", "shellscript", "xml", "json", "http", "text", "dockerfile", "yaml", "nginx", "ini", "powershell",
        "javascript", "typescript", "html", "css", "vue", "razor", "proto", "graphql",
    ];

    /// <summary>Problems in one module's lessons, as plain sentences. Empty means it's fine.</summary>
    public static List<string> Check(ModuleFile module, OutlineModule outline)
    {
        var problems = new List<string>();
        var outlineSlugs = outline.Topics.Select(t => t.Slug).ToHashSet();

        if (module.Goals.Count == 0) problems.Add("Add at least one learning goal.");

        var seen = new HashSet<string>();
        foreach (var topic in module.Topics)
        {
            var name = $"Topic \"{topic.Slug}\"";
            if (!seen.Add(topic.Slug)) problems.Add($"{name} appears twice.");
            if (!outlineSlugs.Contains(topic.Slug)) problems.Add($"{name} isn't in this module's outline in course.json.");
            if (string.IsNullOrWhiteSpace(topic.What)) problems.Add($"{name}: \"What it is\" is empty.");
            if (string.IsNullOrWhiteSpace(topic.Analogy)) problems.Add($"{name}: the real-life comparison is empty.");
            if (string.IsNullOrWhiteSpace(topic.Why)) problems.Add($"{name}: \"Why it matters\" is empty.");
            if (topic.Output is not null && topic.Code is null && topic.Steps is null) problems.Add($"{name} has output but no code.");
            if (topic.Steps is not null && topic.Code is not null) problems.Add($"{name} has both code and steps: use one of them.");
            if (topic.Steps?.Any(s => s.Window is < 1 or > 3 || s.Code.Count == 0) == true)
                problems.Add($"{name}: every step needs a window (1 to 3) and some code.");
            if (topic.Lang is not null && !Languages.Contains(topic.Lang))
                problems.Add($"{name}: lang must be one of {string.Join(", ", Languages)}.");
            CheckScreen(topic.Screen, name, topic.Code is not null, problems);
        }

        var p = module.Practice;
        if (string.IsNullOrWhiteSpace(p.Title)) problems.Add("Practice: the title is empty.");
        if (string.IsNullOrWhiteSpace(p.Task)) problems.Add("Practice: the task is empty.");
        if (p.Solution.Count == 0) problems.Add("Practice: the solution is empty.");
        if (p.Lang is not null && !Languages.Contains(p.Lang))
            problems.Add($"Practice: lang must be one of {string.Join(", ", Languages)}.");
        if (p.Lang is not null and not "csharp" and not "sql" && p.Fragment != true)
            problems.Add("Practice: a practice that isn't C# can't run here, so it needs \"fragment\": true.");
        CheckScreen(p.Screen, "Practice", true, problems);

        foreach (var (item, i) in module.SelfCheck.Select((x, i) => (x, i + 1)))
        {
            if (string.IsNullOrWhiteSpace(item.Q) || string.IsNullOrWhiteSpace(item.A))
                problems.Add($"Self-check question {i} needs both a question and an answer.");
        }

        foreach (var (q, i) in (module.Quiz ?? []).Select((x, i) => (x, i + 1)))
        {
            var name = $"Quiz question {i}";
            if (string.IsNullOrWhiteSpace(q.Q)) problems.Add($"{name} has no question text.");
            if (q.Options.Count is < 3 or > 5) problems.Add($"{name} needs 3 to 5 options (it has {q.Options.Count}).");
            if (q.Options.Distinct().Count() != q.Options.Count) problems.Add($"{name} has two options that are the same.");
            if (q.Answer < 0 || q.Answer >= q.Options.Count) problems.Add($"{name}: the answer must point at one of the options.");
            if (string.IsNullOrWhiteSpace(q.Why)) problems.Add($"{name} needs a \"why\".");
            if (q.Topic is not null && !outlineSlugs.Contains(q.Topic)) problems.Add($"{name} links to a topic that doesn't exist: \"{q.Topic}\".");
            if ((q.Runs == true || q.Fails == true) && q.Code is null) problems.Add($"{name} is marked runs/fails but has no code.");
            if (q.Lang is not null && !Languages.Contains(q.Lang))
                problems.Add($"{name}: lang must be one of {string.Join(", ", Languages)}.");
            if (q.Lang is not null and not "csharp" and not "sql" && q.Code is not null && q.Fragment != true)
                problems.Add($"{name}: code that isn't C# or SQL can't run here, so it needs \"fragment\": true.");
            if (q.Status == true && (q.Runs != true || q.Requests is null)) problems.Add($"{name} is marked status, so it also needs runs and requests.");
            if (q.Body == true && (q.Runs != true || q.Requests is null)) problems.Add($"{name} is marked body, so it also needs runs and requests.");
            if (q.Body == true && q.Status == true) problems.Add($"{name} is marked both status and body: choose one.");
            if (q.Options.Any(o => AllOrNone().IsMatch(o)))
                problems.Add($"{name}: options are shuffled, so \"all of the above\" or \"none of the above\" won't make sense.");
        }
        return problems;
    }

    /// <summary>Problems that would hide lessons. These stop an import; the others are only warnings.</summary>
    public static bool IsSerious(string problem) =>
        problem.Contains("isn't in this module's outline") || problem.Contains("appears twice");

    [GeneratedRegex(@"\b(all|none) of the above\b", RegexOptions.IgnoreCase)]
    private static partial Regex AllOrNone();

    private static readonly JsonSerializerOptions FileFormat = new()
    {
        WriteIndented = true,
        IndentSize = 2,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// Turns a module into file text: 2-space indents, one array item per line, and short
    /// "args" lists on one line, the same layout as the files written by hand.
    /// </summary>
    public static string ToFileText(JsonNode module)
    {
        var text = module.ToJsonString(FileFormat);
        text = ArgsList().Replace(text, m =>
        {
            var items = StringItem().Matches(m.Groups["items"].Value).Select(x => x.Value);
            return $"\"args\": [{string.Join(", ", items)}]";
        });
        return text + "\n";
    }

    [GeneratedRegex(@"""args"": \[(?<items>(?:\s*""(?:[^""\\]|\\.)*"",?)*)\s*\]")]
    private static partial Regex ArgsList();

    [GeneratedRegex(@"""(?:[^""\\]|\\.)*""")]
    private static partial Regex StringItem();

    /// <summary>Removes "name": null entries, so a cleared field disappears from the file.</summary>
    public static JsonNode? WithoutNulls(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Where(kv => kv.Value is null).Select(kv => kv.Key).ToList()) obj.Remove(key);
                foreach (var (_, value) in obj) WithoutNulls(value);
                break;
            case JsonArray arr:
                foreach (var value in arr) WithoutNulls(value);
                break;
        }
        return node;
    }

    // A browser screen needs an address, some text, and code that made it.
    static void CheckScreen(ScreenContent? screen, string name, bool hasCode, List<string> problems)
    {
        if (screen is null) return;
        if (!hasCode) problems.Add($"{name} has a browser screen but no code.");
        if (!Uri.TryCreate(screen.Url, UriKind.Absolute, out _))
            problems.Add($"{name}: the screen's url must be a whole address, like http://localhost:5173.");
        if (screen.Lines.Count == 0) problems.Add($"{name}: the screen has no lines.");
    }
}
