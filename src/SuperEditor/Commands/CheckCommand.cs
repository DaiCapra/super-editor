namespace SuperEditor.Commands;

/// <summary>Finds every mistake in the project's content, as the game itself sees it.</summary>
public sealed class CheckCommand() : EditorCommand(
    "check",
    "",
    "Builds the game if it needs it and lists every mistake in its content.",
    "check",
    CommandEffect.Game)
{
    /// <summary>Why a command that needs the game can't have it.</summary>
    internal const string NoGame = "There's nothing here that can build and run the project's game.";

    public override CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        return (call.Game ?? throw new CommandRefused(NoGame)).Check();
    }
}
