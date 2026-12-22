using System.Collections.Immutable;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;

namespace BrowserRunner;

/// <summary>
/// Adds "in Program.cs:line 5" to the lines of a crashed program's stack trace, as dotnet run shows them.
/// A browser's .NET doesn't read debug information itself, but it does say which method each frame is in and
/// where in that method (the IL offset), and the debug information the compiler made maps those to lines.
/// </summary>
internal sealed class SourceLines(Assembly program, byte[] symbols) : IDisposable
{
    private readonly MetadataReaderProvider _pdb = MetadataReaderProvider.FromPortablePdbImage(ImmutableArray.Create(symbols));

    /// <summary>The exception as Exception.ToString() writes it, with the program's own lines' places added.</summary>
    public string Describe(Exception e)
    {
        var lines = e.ToString().Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var next = 0;
        // ToString() writes the innermost exception's frames first, so go through them in that order.
        foreach (var exception in Chain(e))
        {
            foreach (var frame in new StackTrace(exception, false).GetFrames())
            {
                if (frame.GetMethod() is not { } method || method.Module.Assembly != program) continue;
                if (Place(method.MetadataToken, frame.GetILOffset()) is not { } place) continue;
                // The frame as ToString() wrote it: find that line (after the ones already done) and add the place.
                var text = new StackTrace(frame).ToString().Trim();
                var index = lines.FindIndex(next, l => l.Trim() == text);
                if (index < 0) continue;
                lines[index] += " in " + place;
                next = index + 1;
            }
        }
        return string.Join(Environment.NewLine, lines);
    }

    private static IEnumerable<Exception> Chain(Exception e)
    {
        var chain = new List<Exception>();
        for (Exception? x = e; x is not null; x = x.InnerException) chain.Add(x);
        chain.Reverse();
        return chain;
    }

    /// <summary>"Program.cs:line 5" for a place in one of the program's methods, or null if it isn't in Program.cs.</summary>
    private string? Place(int methodToken, int ilOffset)
    {
        if (ilOffset < 0 || (methodToken >> 24) != 0x06) return null; // not known, or not a method of the program's own
        var reader = _pdb.GetMetadataReader();
        var info = reader.GetMethodDebugInformation(MetadataTokens.MethodDebugInformationHandle(methodToken & 0xFFFFFF));
        SequencePoint? found = null;
        foreach (var point in info.GetSequencePoints())
        {
            if (point.Offset > ilOffset) break;
            if (!point.IsHidden) found = point;
        }
        if (found is not { } p) return null;
        var file = reader.GetString(reader.GetDocument(p.Document).Name);
        return file == "Program.cs" ? $"{file}:line {p.StartLine}" : null;
    }

    public void Dispose() => _pdb.Dispose();
}
