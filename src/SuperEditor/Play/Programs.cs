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
    public override string ToString() => $"{FileName} {string.Join(' ', Arguments)}";
}

/// <summary>A program that was started.</summary>
public interface IRunningProgram
{
    bool HasExited { get; }

    /// <summary>What it exited with, once it has.</summary>
    int ExitCode { get; }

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
    IRunningProgram Start(ProgramCommand command, Action<string> onLine);
}

/// <summary>A program couldn't be started, such as one that isn't installed.</summary>
public sealed class ProgramNotStarted(string message, Exception inner) : Exception(message, inner);

/// <summary>Programs run as processes of this machine.</summary>
public sealed class SystemPrograms : IPrograms
{
    public IRunningProgram Start(ProgramCommand command, Action<string> onLine)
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
        void Send(object _, DataReceivedEventArgs e)
        {
            if (e.Data is { } line)
            {
                onLine(line);
            }
        }

        process.OutputDataReceived += Send;
        process.ErrorDataReceived += Send;
        try
        {
            process.Start();
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            process.Dispose();
            throw new ProgramNotStarted(exception.Message, exception);
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        return new Running(process);
    }

    private sealed class Running(Process process) : IRunningProgram
    {
        public bool HasExited => process.HasExited;

        public int ExitCode => process.ExitCode;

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
