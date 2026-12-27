using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

/// <summary>Stands in for the system's programs, so a test builds and runs nothing and decides itself how each one ends.</summary>
internal sealed class FakePrograms : IPrograms
{
    /// <summary>Every program that was started, in order.</summary>
    public List<FakeProgram> Started { get; } = [];

    /// <summary>A file name that can't be started, as a program that isn't installed.</summary>
    public string? Missing { get; set; }

    public FakeProgram Last => Started[^1];

    public IRunningProgram Start(ProgramCommand command, Action<string> onLine, Action<string>? onError = null)
    {
        if (command.FileName == Missing)
        {
            throw new ProgramNotStarted("The system cannot find the file specified.", new FileNotFoundException());
        }

        var program = new FakeProgram(command, onLine, onError ?? onLine);
        Started.Add(program);
        return program;
    }
}

internal sealed class FakeProgram(ProgramCommand command, Action<string> onLine, Action<string> onError) : IRunningProgram
{
    public ProgramCommand Command => command;

    public bool HasExited { get; private set; }

    public int ExitCode { get; private set; }

    public bool HasWindow { get; set; }

    public bool Killed { get; private set; }

    /// <summary>Writes a line, as the program would to its output.</summary>
    public void Say(string line) => onLine(line);

    /// <summary>Writes a line to its error output.</summary>
    public void SayError(string line) => onError(line);

    public void Exit(int code)
    {
        ExitCode = code;
        HasExited = true;
    }

    public void Kill()
    {
        Killed = true;
        Exit(-1);
    }
}
