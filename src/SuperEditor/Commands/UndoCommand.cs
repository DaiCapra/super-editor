namespace SuperEditor.Commands;

/// <summary>Takes back the last command the caller ran that changed something, whatever others have run since.</summary>
public sealed class UndoCommand() : EditorCommand(
    "undo",
    "",
    "Takes back your own last command that changed something.",
    "undo",
    CommandEffect.History)
{
    public override CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        var undone = call.History.Undo();
        return new CommandResult(true, $"Took back {undone.Command}.") { Moved = undone.Moved?.Back() };
    }
}
