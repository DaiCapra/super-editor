using SuperEditor.Commands;

namespace SuperEditor.Checking;

/// <summary>Runs a check to its end before it answers, for the command line, where no ticks go by to move it on.</summary>
public sealed class WaitingCheck(ContentCheck check) : IGameRuns
{
    public CommandResult Check() => Wait(check.Check());

    public CommandResult RefreshSchemas() => Wait(check.RefreshSchemas());

    private CommandResult Wait(CommandResult begun)
    {
        if (!begun.Ok)
        {
            return begun;
        }

        while (check.Running)
        {
            check.Update();
            Thread.Sleep(10);
        }

        return check.Answer!;
    }
}
