using SuperEditor.Commands;

namespace SuperEditor.Checking;

/// <summary>Runs a check to its end before it answers, for the command line, where no ticks go by to move it on.</summary>
public sealed class WaitingCheck(ContentCheck check) : IGameRuns
{
    public CommandResult Check(bool forSchemas = false)
    {
        var begun = check.Check(forSchemas);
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

    public CommandResult LeaveOutOfDefender(bool leaveOut)
    {
        var begun = check.LeaveOutOfDefender(leaveOut);
        while (check.AsksWindows)
        {
            check.Update();
            Thread.Sleep(10);
        }

        return begun.Ok ? check.DefenderAnswer! : begun;
    }
}
