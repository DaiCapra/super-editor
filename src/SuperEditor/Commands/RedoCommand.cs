namespace SuperEditor.Commands;

/// <summary>Does the command the caller last undid again, until they run another that changes something.</summary>
public sealed class RedoCommand() : EditorCommand(
    "redo",
    "",
    "Does the command you last undid again.",
    "redo",
    CommandEffect.History)
{
    public override CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        var redone = call.History.Redo();
        return new CommandResult(true, $"Did again {redone.Command}.") { Moved = redone.Moved };
    }
}
