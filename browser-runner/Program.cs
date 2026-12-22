using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;

[assembly: SupportedOSPlatform("browser")]

namespace BrowserRunner;

/// <summary>
/// The C# runner inside the browser. wwwroot/worker.js starts .NET in a web worker and calls Compile and RunAsync;
/// what the program prints goes back through the "runner" JavaScript module (output, readLine, readKey).
/// </summary>
public static partial class Runner
{
    public static void Main() { } // nothing to do at start: worker.js calls the methods below

    private static readonly Compiler Compiler = new();
    private static CompiledProgram? _program;
    private static int _runs;

    /// <summary>What a crashed program's exit code is on Windows (0xE0434352), as the course server shows it.</summary>
    private const int CrashExitCode = -532462766;

    /// <summary>Builds once with no real work, so the learner's first build doesn't wait for the compiler to warm up.</summary>
    [JSExport]
    public static void WarmUp() => Compiler.Compile("System.Console.WriteLine(1);");

    /// <summary>Builds Program.cs. Returns JSON: { ok, ms, messages: [{ severity, id, message, line, column, endLine, endColumn, file }] }.</summary>
    [JSExport]
    public static string Compile(string code)
    {
        var result = Compiler.Compile(code);
        _program = result.Program;
        return JsonSerializer.Serialize(new { ok = result.Program is not null, ms = result.Milliseconds, messages = result.Messages }, JsonOptions);
    }

    /// <summary>Runs the program Compile built, like dotnet run. Returns its exit code.</summary>
    [JSExport]
    public static async Task<int> RunAsync(string[] args, int columns, int rows)
    {
        var program = _program ?? throw new InvalidOperationException("Nothing has been built.");
        TerminalConsole.Begin(columns, rows);
        // Each run gets its own empty folder (in memory), so files from an earlier run don't get in the way.
        var folder = $"/home/learner/run{++_runs}";
        Directory.CreateDirectory(folder);
        Environment.CurrentDirectory = folder;
        var assembly = Assembly.Load(program.Assembly);
        using var sourceLines = new SourceLines(assembly, program.Symbols);
        try
        {
            var main = FindMain(assembly);
            var result = main.Invoke(null, BindingFlags.DoNotWrapExceptions, null, main.GetParameters().Length == 0 ? null : [args], null);
            return result switch
            {
                Task<int> task => await task,
                Task task => await Done(task),
                int code => code,
                _ => 0,
            };
        }
        catch (Exception e) when (e.GetType().FullName == "CoursePlatformRunner.ProgramExit")
        {
            return e.HResult; // Environment.Exit(code)
        }
        catch (Exception e)
        {
            Console.Out.Flush();
            Console.Error.WriteLine("Unhandled exception. " + WithoutRunnerLines(sourceLines.Describe(e)));
            if (Unsupported(e))
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("\u001b[33mThis program uses something a browser can't do, like starting threads or waiting for a task with .Wait() or .Result. Run it on your computer with dotnet run instead.\u001b[0m");
            }
            return CrashExitCode;
        }
        finally
        {
            TerminalConsole.End();
        }

        static async Task<int> Done(Task task)
        {
            await task;
            return 0;
        }
    }

    /// <summary>
    /// The method to start. For an async Main (or top-level code with await), the compiler's entry point is a
    /// wrapper that blocks until the work is done, and a browser can't block: so the async method is called instead.
    /// </summary>
    private static MethodInfo FindMain(Assembly assembly)
    {
        var entry = assembly.EntryPoint ?? throw new InvalidOperationException("The program has no Main method.");
        if (entry.Name != "<Main>") return entry;
        var parameters = entry.GetParameters().Length;
        return entry.DeclaringType!
            .GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(m => m != entry && m.Name is "<Main>$" or "Main" && typeof(Task).IsAssignableFrom(m.ReturnType) && m.GetParameters().Length == parameters)
            ?? entry;
    }

    private static bool Unsupported(Exception? e)
    {
        for (; e is not null; e = e.InnerException)
            if (e is PlatformNotSupportedException || (e is AggregateException a && a.InnerExceptions.Any(Unsupported))) return true;
        return false;
    }

    /// <summary>A crashed program's stack trace without the runner's own lines (how the program was started), as dotnet run shows it.</summary>
    private static string WithoutRunnerLines(string text)
    {
        var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => !IsRunnerFrame(l)).ToList();
        // A "--- End of stack trace ---" line with nothing of the program's after it is the runner's too.
        while (lines.Count > 0 && lines[^1].TrimStart().StartsWith("--- End of stack trace", StringComparison.Ordinal)) lines.RemoveAt(lines.Count - 1);
        return string.Join(Environment.NewLine, lines);
    }

    private static bool IsRunnerFrame(string line)
    {
        var frame = line.TrimStart();
        return frame.StartsWith("at BrowserRunner.", StringComparison.Ordinal)
            || frame.StartsWith("at System.Reflection.", StringComparison.Ordinal)
            || frame.StartsWith("at System.RuntimeMethodHandle.", StringComparison.Ordinal)
            || frame.StartsWith("at System.Runtime.InteropServices.JavaScript.", StringComparison.Ordinal);
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    // ── The page's side (wwwroot/worker.js) ──

    /// <summary>Text the program printed. error: it went to Console.Error.</summary>
    [JSImport("output", "runner")]
    internal static partial void Output(string text, bool error);

    /// <summary>Waits for the learner to type a line and press Enter. Null: the input has ended (Ctrl+Z).</summary>
    [JSImport("readLine", "runner")]
    internal static partial string? ReadLine();

    /// <summary>Waits for one key. Returns what the terminal sends for it, like "a", "\r" or "\u001b[A" (up arrow).</summary>
    [JSImport("readKey", "runner")]
    internal static partial string? ReadKey();
}
