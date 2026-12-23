namespace SuperEditor.Commands;

/// <summary>Takes back the last command the caller ran that changed something, whatever others have run since.</summary>
public sealed class UndoCommand : IEditorCommand
{
    public string Name => "undo";

    public string Arguments => "";

    public string Summary => "Takes back your own last command that changed something.";

    public string Example => "undo";

    public CommandEffect Effect => CommandEffect.History;

    public CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        var undone = call.History.Undo();
        return new CommandResult(true, $"Took back {undone.Command}.") { Moved = undone.Moved?.Back() };
    }
}
