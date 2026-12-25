namespace SuperEditor.Commands;

/// <summary>Brings the schemas, which say what the fields of a record are, up to date with the game's code.</summary>
public sealed class SchemasRefreshCommand() : EditorCommand(
    "schemas refresh",
    "",
    "Builds the game if it needs it and has it write the schemas of its records.",
    "schemas refresh",
    CommandEffect.Game)
{
    public override CommandResult Run(CommandCall call)
    {
        call.Arguments.End();
        return (call.Game ?? throw new CommandRefused(CheckCommand.NoGame)).RefreshSchemas();
    }
}
