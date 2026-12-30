using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace SuperEditor.Play;

/// <summary>One program to run: a build, or the game.</summary>
public sealed record ProgramCommand(
    string FileName,
    IReadOnlyList<string> Arguments,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string?> Environment)
{
    /// <summary>A file it reads that's written just before it starts, or null for none.</summary>
    public (string File, string Text)? Writes { get; init; }

    /// <summary>Whether it ends with the editor even when that's killed, on Windows.</summary>
    public bool EndsWithEditor { get; init; }
}

/// <summary>A program that was started.</summary>
public interface IRunningProgram
{
    bool HasExited { get; }

    /// <summary>What it exited with, once it has.</summary>
    int ExitCode { get; }

    /// <summary>Whether it has opened a window of its own. One inside another program's window doesn't count.</summary>
    bool HasWindow { get; }

    /// <summary>Turns its sound off or on. Returns whether it has any yet.</summary>
    bool Mute(bool muted);

    /// <summary>Asks its own window to close, as its close button does. Returns whether it has one. One inside another program's window doesn't count.</summary>
    bool AskToClose();

    /// <summary>Has it stand still or go on. A program that stands still keeps its memory and uses nothing else.</summary>
    void Freeze(bool frozen);

    /// <summary>Ends it and everything it started, and waits a moment for them to be gone.</summary>
    void Kill();
}

/// <summary>Starts programs. A test puts its own in place of the system's, so no test builds or runs a game.</summary>
public interface IPrograms
{
    /// <summary>
    /// Starts a program with no console of its own. Each line it writes goes to <paramref name="onLine"/>, on
    /// another thread. It throws <see cref="ProgramNotStarted"/> for one that can't be started.
    /// </summary>
    /// <param name="onError">Where the lines of its error output go instead, or null for the same place.</param>
    IRunningProgram Start(ProgramCommand command, Action<string> onLine, Action<string>? onError = null);
}

/// <summary>A program couldn't be started, such as one that isn't installed.</summary>
public sealed class ProgramNotStarted(string message, Exception inner) : Exception(message, inner);

/// <summary>Programs run as processes of this machine.</summary>
public sealed class SystemPrograms : IPrograms
{
    public IRunningProgram Start(ProgramCommand command, Action<string> onLine, Action<string>? onError = null)
    {
        var start = new ProcessStartInfo(command.FileName, command.Arguments)
        {
            WorkingDirectory = command.WorkingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        foreach (var (key, value) in command.Environment)
        {
            start.Environment[key] = value;
        }

        var process = new Process { StartInfo = start };
        var running = new Running(process);
        process.OutputDataReceived += SendTo(onLine);
        process.ErrorDataReceived += SendTo(onError ?? onLine);
        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            process.Dispose();
            throw new ProgramNotStarted(exception.Message, exception);
        }

        if (command.EndsWithEditor && OperatingSystem.IsWindows())
        {
            EditorJob.Add(process);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return running;

        DataReceivedEventHandler SendTo(Action<string> send) => (_, e) =>
        {
            if (e.Data is { } line)
            {
                send(line);
            }
            else
            {
                running.StreamEnded();
            }
        };
    }

    /// <summary>Whether a program of this name can be run from anywhere.</summary>
    public static bool OnPath(string program)
    {
        string[] names = OperatingSystem.IsWindows() ? [program + ".exe", program + ".cmd", program + ".bat"] : [program];
        return (Environment.GetEnvironmentVariable("PATH") ?? "")
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Any(folder => names.Any(name => File.Exists(Path.Combine(folder, name))));
    }

    private sealed class Running(Process process) : IRunningProgram
    {
        /// <summary>
        /// How long a program that has ended is given for its last lines to be read. Something it started, such as a
        /// build server, can keep its output open for as long as it lives, so the wait has an end.
        /// </summary>
        private static readonly TimeSpan LastLines = TimeSpan.FromMilliseconds(500);

        /// <summary>How many of its two outputs, what it prints and its errors, haven't been read to their end.</summary>
        private int _open = 2;
        private long _endedAt;

        /// <summary>
        /// Whether it has ended and what it printed has been read. The lines come on other threads and can arrive a
        /// moment after the process is gone, and whoever asks then reads the exit code and sums up what was said.
        /// </summary>
        public bool HasExited
        {
            get
            {
                if (!process.HasExited)
                {
                    return false;
                }

                if (Volatile.Read(ref _open) <= 0)
                {
                    return true;
                }

                long now = Stopwatch.GetTimestamp();
                long ended = Interlocked.CompareExchange(ref _endedAt, now, 0);
                return ended != 0 && Stopwatch.GetElapsedTime(ended, now) >= LastLines;
            }
        }

        /// <summary>Notes that one of its outputs has been read to its end.</summary>
        public void StreamEnded() => Interlocked.Decrement(ref _open);

        public int ExitCode => process.ExitCode;

        public bool HasWindow
        {
            get
            {
                try
                {
                    return OperatingSystem.IsWindows() && process.MainWindowHandle != 0;
                }
                catch (InvalidOperationException)
                {
                    return false;
                }
            }
        }

        public bool Mute(bool muted) => OperatingSystem.IsWindows() && ProgramSound.Mute(process.Id, muted);

        public bool AskToClose()
        {
            try
            {
                return HasWindow && process.CloseMainWindow();
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        public void Freeze(bool frozen)
        {
            if (!OperatingSystem.IsWindows())
            {
                return;
            }

            try
            {
                _ = frozen ? WindowsApi.NtSuspendProcess(process.Handle) : WindowsApi.NtResumeProcess(process.Handle);
            }
            catch (InvalidOperationException)
            {
                // It's gone.
            }
        }

        public void Kill()
        {
            try
            {
                if (!process.HasExited)
                {
                    // A build starts compilers and a game may start a cook, so the whole tree goes.
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(5000);
                }
            }
            catch (Exception exception) when (exception is InvalidOperationException or Win32Exception or NotSupportedException or AggregateException)
            {
                // It was gone already, or part of its tree couldn't be reached.
            }
        }
    }
}
