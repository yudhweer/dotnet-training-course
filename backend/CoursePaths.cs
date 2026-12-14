namespace CoursePlatform;

/// <summary>
/// Where things live on disk. The backend sits in <c>backend/</c>, next to <c>content/</c> and <c>frontend/</c>,
/// so it finds the repo folder by walking up until it sees <c>content/catalog.json</c>. That works whether you
/// start it with <c>dotnet run</c> inside <c>backend/</c> or from somewhere else.
///
/// Each course has its own folder: <c>content/csharp/</c>, <c>content/sql/</c>, … with a <c>course.json</c>,
/// a <c>modules/</c> folder and a <c>finish/</c> folder. <c>content/catalog.json</c> lists them in order.
/// </summary>
public sealed class CoursePaths
{
    public required string Root { get; init; }
    public string Content => Path.Combine(Root, "content");
    public string Catalog => Path.Combine(Content, "catalog.json");
    public string Course(string course) => Path.Combine(Content, course);
    public string Modules(string course) => Path.Combine(Content, course, "modules");
    public string Finish(string course) => Path.Combine(Content, course, "finish");
    /// <summary>A SQL course's practice database: the script that creates its tables and rows.</summary>
    public string DatabaseScript(string course) => Path.Combine(Content, course, "database.sql");
    /// <summary>A course's shared code files (like Shop.cs), built together with every example.</summary>
    public string SharedFiles(string course) => Path.Combine(Content, course, "files");
    public string Data => Path.Combine(Root, "data");
    public string Database => Path.Combine(Data, "course.db");
    public string Runner => Path.Combine(Data, "runner");
    public string FrontendBuild => Path.Combine(Root, "frontend", "dist");

    public static CoursePaths Find(params string[] startFolders)
    {
        foreach (var start in startFolders)
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "content", "catalog.json")))
                {
                    var paths = new CoursePaths { Root = dir.FullName };
                    Directory.CreateDirectory(paths.Data);
                    return paths;
                }
            }
        }
        throw new InvalidOperationException(
            "Couldn't find the course folder (the one with content/catalog.json). Run the backend from inside the project.");
    }
}
