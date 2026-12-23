namespace SuperEditor.Commands;

/// <summary>Does the command the caller last undid again, until they run another that changes something.</summary>
public sealed class RedoCommand : IEditorCommand
{
    public string Name => "redo";

    public string Arguments => "";

    public string Summary => "Does the command you last undid again.";

    public string Example => "redo";

    public CommandEffect Effect => CommandEffect.History;

    public CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        var redone = call.History.Redo();
        return new CommandResult(true, $"Did again {redone.Command}.") { Moved = redone.Moved };
    }
}
