using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Channels;
using Microsoft.Win32.SafeHandles;

namespace CoursePlatform.Running;

/// <summary>
/// Runs a program inside a Windows pseudo console (ConPTY), the same thing the VS Code terminal uses.
/// The program sees a real console, so colours, Console.ReadLine (with the typed text echoed),
/// Console.ReadKey and Console.Clear all work. Whatever it draws comes out as terminal text, which
/// xterm.js shows in the browser.
///
/// The program also runs inside a Windows "job": a box that limits its memory and makes sure it,
/// and anything it starts, is stopped when the run ends or the backend closes.
/// This needs Windows 10 (version 1809) or newer.
/// </summary>
public sealed class ConsoleProcess : IDisposable
{
    private readonly IntPtr _console;
    private readonly IntPtr _job;
    private readonly IntPtr _process;
    private readonly FileStream _input;
    private readonly FileStream _output;
    private readonly Channel<string> _text = Channel.CreateUnbounded<string>(new() { SingleReader = true });
    private readonly TaskCompletionSource _exited = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _closed;

    /// <summary>Everything the program draws, in order. Completes once the program has ended and all output is read.</summary>
    public ChannelReader<string> Output => _text.Reader;

    /// <summary>Completes when the program ends.</summary>
    public Task Exited => _exited.Task;

    public ConsoleProcess(string exe, IEnumerable<string> arguments, string workingFolder, int columns, int rows, long memoryLimitBytes)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 17763))
            throw new PlatformNotSupportedException("Running code needs Windows 10 (version 1809) or newer.");

        // Two pipes: one for what we type into the console, one for what it draws.
        Check(CreatePipe(out var inputRead, out var inputWrite, IntPtr.Zero, 0));
        Check(CreatePipe(out var outputRead, out var outputWrite, IntPtr.Zero, 0));
        var hr = CreatePseudoConsole(Size(columns, rows), inputRead, outputWrite, 0, out _console);
        if (hr != 0) throw new Win32Exception(hr, "Couldn't create a console for the program.");
        inputRead.Dispose();     // the console has its own copies now
        outputWrite.Dispose();
        _input = new FileStream(inputWrite, FileAccess.Write, 1, false);
        _output = new FileStream(outputRead, FileAccess.Read, 1, false);

        _job = CreateJob(memoryLimitBytes);

        // Start the program attached to the pseudo console, paused, so it's inside the job before it runs.
        IntPtr size = IntPtr.Zero;
        InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
        var attributes = Marshal.AllocHGlobal(size);
        try
        {
            Check(InitializeProcThreadAttributeList(attributes, 1, 0, ref size));
            Check(UpdateProcThreadAttribute(attributes, 0, (IntPtr)PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE, _console,
                (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero));

            var startup = new STARTUPINFOEX();
            startup.StartupInfo.cb = Marshal.SizeOf<STARTUPINFOEX>();
            // No standard handles of our own: the program must use the pseudo console, not the backend's output.
            startup.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
            startup.lpAttributeList = attributes;

            var commandLine = new StringBuilder();
            foreach (var part in arguments.Prepend(exe)) AppendArgument(commandLine, part);

            Check(CreateProcessW(null, commandLine, IntPtr.Zero, IntPtr.Zero, false,
                EXTENDED_STARTUPINFO_PRESENT | CREATE_SUSPENDED | CREATE_UNICODE_ENVIRONMENT,
                IntPtr.Zero, workingFolder, ref startup, out var info));
            _process = info.hProcess;
            AssignProcessToJobObject(_job, info.hProcess);
            ResumeThread(info.hThread);
            CloseHandle(info.hThread);
        }
        finally
        {
            DeleteProcThreadAttributeList(attributes);
            Marshal.FreeHGlobal(attributes);
        }

        new Thread(ReadOutput) { IsBackground = true, Name = "console output" }.Start();
        ThreadPool.RegisterWaitForSingleObject(new ProcessHandle(_process), (_, _) => OnExited(), null, -1, true);
    }

    /// <summary>Sends keys to the program, as if typed (Enter is "\r").</summary>
    public void Write(string keys)
    {
        try
        {
            var bytes = Encoding.UTF8.GetBytes(keys);
            _input.Write(bytes);
            _input.Flush();
        }
        catch (IOException) { }          // the program has already ended
        catch (ObjectDisposedException) { }
    }

    public void Resize(int columns, int rows)
    {
        if (Volatile.Read(ref _closed) == 0) ResizePseudoConsole(_console, Size(columns, rows));
    }

    /// <summary>Stops the program and everything it started.</summary>
    public void Kill() => TerminateJobObject(_job, 1);

    public int ExitCode => GetExitCodeProcess(_process, out var code) ? unchecked((int)code) : -1;

    /// <summary>Processor time used so far by the program (and anything it started).</summary>
    public TimeSpan CpuTime
    {
        get
        {
            if (!QueryInformationJobObject(_job, JobObjectBasicAccountingInformation, out JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info,
                    Marshal.SizeOf<JOBOBJECT_BASIC_ACCOUNTING_INFORMATION>(), IntPtr.Zero))
                return TimeSpan.Zero;
            return TimeSpan.FromTicks(info.TotalUserTime + info.TotalKernelTime);
        }
    }

    private void ReadOutput()
    {
        var buffer = new byte[16 * 1024];
        var chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
        var decoder = Encoding.UTF8.GetDecoder();      // keeps a character that was split between two reads
        try
        {
            int n;
            while ((n = _output.Read(buffer, 0, buffer.Length)) > 0)
            {
                var count = decoder.GetChars(buffer, 0, n, chars, 0);
                if (count > 0) _text.Writer.TryWrite(new string(chars, 0, count));
            }
        }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
        finally
        {
            _text.Writer.TryComplete();
        }
    }

    private void OnExited()
    {
        _exited.TrySetResult();
        // Closing the console sends its last output and then ends the output pipe,
        // which lets ReadOutput finish. It can wait for the reader, so it runs on its own thread.
        Task.Run(CloseConsole);
    }

    private void CloseConsole()
    {
        if (Interlocked.Exchange(ref _closed, 1) == 0) ClosePseudoConsole(_console);
    }

    public void Dispose()
    {
        Kill();
        CloseConsole();
        _input.Dispose();
        _output.Dispose();
        CloseHandle(_job);
        CloseHandle(_process);
    }

    private static IntPtr CreateJob(long memoryLimitBytes)
    {
        var job = CreateJobObjectW(IntPtr.Zero, null);
        if (job == IntPtr.Zero) throw new Win32Exception();
        var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
        limits.BasicLimitInformation.LimitFlags =
            JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE | JOB_OBJECT_LIMIT_PROCESS_MEMORY | JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION;
        limits.ProcessMemoryLimit = (UIntPtr)(ulong)memoryLimitBytes;
        Check(SetInformationJobObject(job, JobObjectExtendedLimitInformation, ref limits, Marshal.SizeOf(limits)));
        return job;
    }

    /// <summary>Adds one argument to a Windows command line, with the quoting Windows programs expect.</summary>
    private static void AppendArgument(StringBuilder sb, string arg)
    {
        if (sb.Length > 0) sb.Append(' ');
        if (arg.Length > 0 && !arg.Any(c => char.IsWhiteSpace(c) || c == '"'))
        {
            sb.Append(arg);
            return;
        }
        sb.Append('"');
        for (var i = 0; i < arg.Length; i++)
        {
            var slashes = 0;
            while (i < arg.Length && arg[i] == '\\') { slashes++; i++; }
            if (i == arg.Length) { sb.Append('\\', slashes * 2); break; }
            if (arg[i] == '"') sb.Append('\\', slashes * 2 + 1).Append('"');
            else sb.Append('\\', slashes).Append(arg[i]);
        }
        sb.Append('"');
    }

    private static COORD Size(int columns, int rows) =>
        new() { X = (short)Math.Clamp(columns, 20, 500), Y = (short)Math.Clamp(rows, 5, 200) };

    private static void Check(bool ok)
    {
        if (!ok) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    private sealed class ProcessHandle : WaitHandle
    {
        public ProcessHandle(IntPtr handle) => SafeWaitHandle = new SafeWaitHandle(handle, ownsHandle: false);
    }

    // ── Windows API ──────────────────────────────────────────────────────────
    private const int PROC_THREAD_ATTRIBUTE_PSEUDOCONSOLE = 0x00020016;
    private const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;
    private const uint CREATE_SUSPENDED = 0x00000004;
    private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;
    private const int STARTF_USESTDHANDLES = 0x00000100;
    private const int JobObjectBasicAccountingInformation = 1;
    private const int JobObjectExtendedLimitInformation = 9;
    private const uint JOB_OBJECT_LIMIT_PROCESS_MEMORY = 0x00000100;
    private const uint JOB_OBJECT_LIMIT_DIE_ON_UNHANDLED_EXCEPTION = 0x00000400;
    private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x00002000;

    [StructLayout(LayoutKind.Sequential)]
    private struct COORD { public short X; public short Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct STARTUPINFO
    {
        public int cb;
        public IntPtr lpReserved, lpDesktop, lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2;
        public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
    {
        public long PerProcessUserTimeLimit, PerJobUserTimeLimit;
        public uint LimitFlags;
        public UIntPtr MinimumWorkingSetSize, MaximumWorkingSetSize;
        public uint ActiveProcessLimit;
        public UIntPtr Affinity;
        public uint PriorityClass, SchedulingClass;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct IO_COUNTERS
    {
        public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
    {
        public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
        public IO_COUNTERS IoInfo;
        public UIntPtr ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JOBOBJECT_BASIC_ACCOUNTING_INFORMATION
    {
        public long TotalUserTime, TotalKernelTime, ThisPeriodTotalUserTime, ThisPeriodTotalKernelTime;
        public uint TotalPageFaultCount, TotalProcesses, ActiveProcesses, TotalTerminatedProcesses;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CreatePipe(out SafeFileHandle read, out SafeFileHandle write, IntPtr attributes, int size);

    [DllImport("kernel32.dll")]
    private static extern int CreatePseudoConsole(COORD size, SafeFileHandle input, SafeFileHandle output, uint flags, out IntPtr console);

    [DllImport("kernel32.dll")]
    private static extern int ResizePseudoConsole(IntPtr console, COORD size);

    [DllImport("kernel32.dll")]
    private static extern void ClosePseudoConsole(IntPtr console);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);

    [DllImport("kernel32.dll")]
    private static extern void DeleteProcThreadAttributeList(IntPtr list);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcessW(string? application, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        bool inheritHandles, uint flags, IntPtr environment, string? currentDirectory, ref STARTUPINFOEX startup, out PROCESS_INFORMATION info);

    [DllImport("kernel32.dll")]
    private static extern uint ResumeThread(IntPtr thread);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetExitCodeProcess(IntPtr process, out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateJobObjectW(IntPtr attributes, string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetInformationJobObject(IntPtr job, int infoClass, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool QueryInformationJobObject(IntPtr job, int infoClass, out JOBOBJECT_BASIC_ACCOUNTING_INFORMATION info, int size, IntPtr returned);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool TerminateJobObject(IntPtr job, uint exitCode);
}
