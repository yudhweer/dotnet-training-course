using System.Text;

namespace BrowserRunner;

/// <summary>
/// Connects a running program's Console to the page's terminal: what it writes goes to the terminal,
/// and Console.ReadLine, Read and ReadKey wait for the learner to type.
/// </summary>
internal static class TerminalConsole
{
    private static TextWriter? _out, _error;

    public static void Begin(int columns, int rows)
    {
        _out ??= Console.Out;
        _error ??= Console.Error;
        Console.SetOut(new TerminalWriter(error: false));
        Console.SetError(new TerminalWriter(error: true));
        // .NET marks Console.SetIn as unsupported in a browser, because a browser's console can't be read;
        // setting a reader of our own works, and Console.ReadLine and Console.Read then use it.
#pragma warning disable CA1416
        Console.SetIn(new TerminalReader());
#pragma warning restore CA1416
        // For the program's Console.ReadKey and Console.WindowWidth (see Support/BrowserConsole.cs).
        AppDomain.CurrentDomain.SetData("CoursePlatform.ReadKey", (Func<bool, ConsoleKeyInfo>)ReadKey);
        AppDomain.CurrentDomain.SetData("CoursePlatform.Columns", columns);
        AppDomain.CurrentDomain.SetData("CoursePlatform.Rows", rows);
    }

    public static void End()
    {
        Console.Out.Flush();
        Console.SetOut(_out!);
        Console.SetError(_error!);
    }

    /// <summary>Console.ReadKey: waits for a key, shows it (unless intercept), and describes it like .NET does.</summary>
    private static ConsoleKeyInfo ReadKey(bool intercept)
    {
        Console.Out.Flush();
        var keys = Runner.ReadKey() ?? "\u001a"; // the input has ended: Ctrl+Z
        var info = Describe(keys);
        if (!intercept && info.KeyChar != '\0') Console.Out.Write(info.KeyChar == '\r' ? "\r\n" : info.KeyChar.ToString());
        return info;
    }

    /// <summary>What the terminal sent for a key, as a ConsoleKeyInfo.</summary>
    private static ConsoleKeyInfo Describe(string keys)
    {
        ConsoleKeyInfo Key(char c, ConsoleKey key, bool shift = false, bool control = false) => new(c, key, shift, alt: false, control);
        switch (keys)
        {
            case "\r" or "\n": return Key('\r', ConsoleKey.Enter);
            case "\u007f" or "\b": return Key('\b', ConsoleKey.Backspace);
            case "\t": return Key('\t', ConsoleKey.Tab);
            case "\u001b": return Key('\u001b', ConsoleKey.Escape);
            case " ": return Key(' ', ConsoleKey.Spacebar);
            case "\u001b[A" or "\u001bOA": return Key('\0', ConsoleKey.UpArrow);
            case "\u001b[B" or "\u001bOB": return Key('\0', ConsoleKey.DownArrow);
            case "\u001b[C" or "\u001bOC": return Key('\0', ConsoleKey.RightArrow);
            case "\u001b[D" or "\u001bOD": return Key('\0', ConsoleKey.LeftArrow);
            case "\u001b[H" or "\u001bOH": return Key('\0', ConsoleKey.Home);
            case "\u001b[F" or "\u001bOF": return Key('\0', ConsoleKey.End);
            case "\u001b[3~": return Key('\0', ConsoleKey.Delete);
        }
        var c = keys[0];
        if (c is >= 'a' and <= 'z') return Key(c, ConsoleKey.A + (c - 'a'));
        if (c is >= 'A' and <= 'Z') return Key(c, ConsoleKey.A + (c - 'A'), shift: true);
        if (c is >= '0' and <= '9') return Key(c, ConsoleKey.D0 + (c - '0'));
        if (c is >= '\u0001' and <= '\u001a') return Key(c, ConsoleKey.A + (c - 1), control: true); // Ctrl+A … Ctrl+Z
        return Key(c, 0);
    }

    /// <summary>Console.Out and Console.Error: everything written goes straight to the terminal.</summary>
    private sealed class TerminalWriter(bool error) : TextWriter
    {
        public override Encoding Encoding { get; } = new UTF8Encoding(false);
        private void Send(string text)
        {
            if (text.Length > 0) Runner.Output(text, error);
        }
        private readonly string _newLine = Environment.NewLine;
        public override void Write(char value) => Send(value.ToString());
        public override void Write(string? value) => Send(value ?? "");
        public override void Write(char[] buffer, int index, int count) => Send(new string(buffer, index, count));
        public override void Write(ReadOnlySpan<char> buffer) => Send(buffer.ToString());
        public override void WriteLine(string? value) => Send(value + _newLine);
        public override void WriteLine(ReadOnlySpan<char> buffer) => Send(buffer.ToString() + _newLine);
    }

    /// <summary>Console.In: a line at a time from the terminal, as the learner types it.</summary>
    private sealed class TerminalReader : TextReader
    {
        private string _rest = ""; // what's left of a line that Read() started on, with its line break

        public override string? ReadLine()
        {
            if (_rest.Length > 0)
            {
                var line = _rest.TrimEnd('\r', '\n');
                _rest = "";
                return line;
            }
            Console.Out.Flush();
            return Runner.ReadLine();
        }

        public override int Peek() => Fill() ? _rest[0] : -1;

        public override int Read()
        {
            if (!Fill()) return -1;
            var c = _rest[0];
            _rest = _rest[1..];
            return c;
        }

        /// <summary>Console.Read gets the characters of a line one by one, then its line break (\r\n, as on Windows).</summary>
        private bool Fill()
        {
            if (_rest.Length > 0) return true;
            Console.Out.Flush();
            var line = Runner.ReadLine();
            if (line is null) return false;
            _rest = line + "\r\n";
            return true;
        }
    }
}
