using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace CoursePlatform.Running;

/// <summary>
/// A set of NuGet libraries, downloaded and ready: the folder to copy next to the program, the DLLs to compile
/// against, and the global usings the libraries add to a project (like HotChocolate's), as `dotnet build` would.
/// </summary>
public sealed record PackageSet(string Folder, IReadOnlyList<string> LibraryFiles, IReadOnlyList<string> Usings);

/// <summary>
/// Gets NuGet libraries (like AutoMapper) for examples that use them. The first time a set of libraries is
/// needed, it builds a small project with them using `dotnet build`, which downloads them from nuget.org.
/// The result is kept in data/runner/packages, so later runs are instant.
/// </summary>
public sealed partial class PackageCache(CoursePaths paths, ILogger<PackageCache> log)
{
    /// <summary>Environment variables an editor uses to add its own steps to every build.</summary>
    private static readonly string[] EditorBuildHooks =
    [
        "CustomAfterMicrosoftCommonTargets", "CustomAfterMicrosoftCommonCrossTargetingTargets",
        "EnableProjectDataOnBuild", "EnableProjectDataInProjectFolder",
    ];

    private readonly ConcurrentDictionary<string, Lazy<Task<PackageSet>>> _sets = new();

    /// <summary>"Name@1.2.3", the way content files list packages.</summary>
    [GeneratedRegex(@"^[A-Za-z0-9_.\-]{1,100}@[0-9A-Za-z.+\-]{1,40}$")]
    public static partial Regex PackagePattern();

    /// <param name="web">true: for an ASP.NET Core app, so the libraries are resolved against ASP.NET Core too.</param>
    public Task<PackageSet> GetAsync(IReadOnlyList<string> packages, bool web = false)
    {
        var sorted = packages.Order(StringComparer.OrdinalIgnoreCase).ToList();
        var text = string.Join(";", sorted).ToLowerInvariant() + (web ? ";+aspnetcore" : "");
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];
        var lazy = _sets.GetOrAdd(key, k => new Lazy<Task<PackageSet>>(() => BuildAsync(k, sorted, web)));
        var task = lazy.Value;
        // If it failed (for example no internet), forget it so the next run tries again.
        task.ContinueWith(t => _sets.TryRemove(new(key, lazy)), TaskContinuationOptions.OnlyOnFaulted);
        return task;
    }

    private async Task<PackageSet> BuildAsync(string key, List<string> packages, bool web)
    {
        var folder = Path.Combine(paths.Runner, "packages", key);
        var output = Path.Combine(folder, "out");
        var ready = Path.Combine(output, ".ready");
        if (!File.Exists(ready))
        {
            log.LogInformation("Downloading libraries for the first time: {Packages}", string.Join(", ", packages));
            Directory.CreateDirectory(folder);
            var major = Environment.Version.Major;
            var references = string.Join("\n", packages.Select(p => p.Split('@')).Select(p => $"""    <PackageReference Include="{p[0]}" Version="{p[1]}" />"""));
            await File.WriteAllTextAsync(Path.Combine(folder, "Program.csproj"), $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <OutputType>Exe</OutputType>
                    <TargetFramework>net{major}.0</TargetFramework>
                    <ImplicitUsings>enable</ImplicitUsings>
                    <Nullable>enable</Nullable>
                  </PropertyGroup>
                  <ItemGroup>
                {references}{(web ? "\n    <FrameworkReference Include=\"Microsoft.AspNetCore.App\" />" : "")}
                  </ItemGroup>
                </Project>
                """);
            await File.WriteAllTextAsync(Path.Combine(folder, "Program.cs"), "Console.WriteLine();\n");
            await File.WriteAllTextAsync(Path.Combine(folder, "nuget.config"), """
                <?xml version="1.0" encoding="utf-8"?>
                <configuration>
                  <packageSources>
                    <clear />
                    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
                  </packageSources>
                </configuration>
                """);

            var start = new ProcessStartInfo("dotnet", ["build", "-c", "Debug", "-o", output, "--nologo", "-v", "q"])
            {
                WorkingDirectory = folder,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
            start.Environment["DOTNET_NOLOGO"] = "1";
            // Editors can hook their own build steps into every build (VS Code's C# Dev Kit does, in
            // its terminals). Its hook can need a newer .NET than this build uses, so leave it out.
            foreach (var hook in EditorBuildHooks) start.Environment.Remove(hook);
            using var build = Process.Start(start)!;
            var text = build.StandardOutput.ReadToEndAsync();
            var errors = build.StandardError.ReadToEndAsync();
            await build.WaitForExitAsync();
            if (build.ExitCode != 0)
            {
                var details = (await text + await errors).Trim();
                log.LogError("Couldn't get the libraries {Packages}: {Details}", string.Join(", ", packages), details);
                throw new InvalidOperationException(
                    $"Couldn't download the libraries ({string.Join(", ", packages)}). Is the internet connected?\n{details}");
            }
            await File.WriteAllTextAsync(ready, DateTime.UtcNow.ToString("O"));
        }

        var libraries = Directory.EnumerateFiles(output, "*.dll")
            .Where(f => !Path.GetFileName(f).Equals("Program.dll", StringComparison.OrdinalIgnoreCase) && IsDotNetLibrary(f))
            .ToList();
        return new PackageSet(output, libraries, PackageUsings(folder));
    }

    /// <summary>
    /// The "global using" lines that the libraries add to every project using them (their build files list
    /// them as &lt;Using Include="..." /&gt;). The build wrote them all into obj/.../Program.GlobalUsings.g.cs, next to
    /// a console project's usual ones, which the compiler adds itself.
    /// </summary>
    private static List<string> PackageUsings(string folder)
    {
        var obj = Path.Combine(folder, "obj");
        var file = Directory.Exists(obj) ? Directory.EnumerateFiles(obj, "*.GlobalUsings.g.cs", SearchOption.AllDirectories).FirstOrDefault() : null;
        if (file is null) return [];
        var usual = CSharpCompiler.ImplicitUsings.Select(u => $"global using global::{u};").ToHashSet(StringComparer.Ordinal);
        return [.. File.ReadLines(file).Select(l => l.Trim())
            .Where(l => l.StartsWith("global using ", StringComparison.Ordinal) && l.EndsWith(';') && !usual.Contains(l))];
    }

    /// <summary>True for .NET libraries; false for Windows-only native DLLs, which the compiler can't read.</summary>
    private static bool IsDotNetLibrary(string file)
    {
        using var pe = new PEReader(File.OpenRead(file));
        return pe.HasMetadata;
    }
}
