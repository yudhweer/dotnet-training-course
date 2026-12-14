using System.Text.Json;
using System.Text.RegularExpressions;

namespace CoursePlatform.Running;

/// <summary>
/// An extra code file built together with Program.cs, like a course's shared Shop.cs
/// (content/&lt;course&gt;/files/). Learners see it in its own tab next to Program.cs.
/// </summary>
public sealed partial record CodeFile(string Name, string Code)
{
    public const int MaxFiles = 5;

    /// <summary>"Shop.cs": a plain C# file name, never a path.</summary>
    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]{0,40}\.cs$")]
    public static partial Regex NamePattern();

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static List<CodeFile> Parse(string? json) =>
        json is null ? [] : JsonSerializer.Deserialize<List<CodeFile>>(json, Json) ?? [];
}
