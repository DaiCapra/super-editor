using SuperEditor.Commands;

namespace SuperEditor.Tests;

/// <summary>A runner that does nothing but note the commands it's sent, and answers what the test wants.</summary>
internal sealed class NotingRunner : ICommandRunner
{
    /// <summary>Every command it was sent, in order, but for the ones that another came in the place of.</summary>
    public List<string> Lines { get; } = [];

    /// <summary>What it answers from now on.</summary>
    public CommandResult Answer { get; set; } = new(true, "Done.");

    public CommandResult? Last { get; private set; }

    public int Revision { get; private set; }

    /// <summary>A runner that refuses every command and says why.</summary>
    public static NotingRunner Refusing(string why) => new() { Answer = new CommandResult(false, why) };

    public CommandResult Run(string command)
    {
        Lines.Add(command);
        Revision++;
        return Last = Answer;
    }

    public CommandResult Instead(string? command)
    {
        Lines.RemoveAt(Lines.Count - 1);
        if (command is not null)
        {
            Lines.Add(command);
        }

        Revision++;
        return Last = Answer;
    }
}
