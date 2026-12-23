using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Puts an entity of a scene file under another parent, with everything under it. Its transform keeps the numbers it
/// has, which count from the new parent then.
/// </summary>
public sealed class SceneMoveCommand : IEditorCommand
{
    /// <summary>What's written for the parent of an entity that goes to the top of the scene.</summary>
    public const string Top = "/";

    public string Name => "scene move";

    public string Arguments => "<scene> <entity> <parent>";

    public string Summary => "Puts an entity under another one, or at the top of the scene for /. Its transform counts from there then.";

    public string Example => "scene move crypt lever walls";

    public CommandEffect Effect => CommandEffect.Edit;

    public CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();

        string parent = to == Top ? "" : to;
        tree.At(entity);
        if (parent.Length > 0)
        {
            tree.At(parent);
        }

        if (parent == (ScenePath.ParentOf(entity) ?? ""))
        {
            throw new CommandRefused($"{tree.Name}: {entity} is {(parent.Length == 0 ? "at the top" : $"under {parent}")} already.");
        }

        if (parent == entity || ScenePath.IsUnder(parent, entity))
        {
            throw new CommandRefused($"{entity} can't go under {(parent == entity ? "itself" : $"{parent}, which is under it")}.");
        }

        string path = ScenePath.Join(parent, entity[(entity.LastIndexOf(ScenePath.Separator) + 1)..]);
        tree.Move(entity, path);
        return Moved(tree, entity, path);
    }

    /// <summary>
    /// The answer for an entity that has another path now. What names it, or one under it, by the path it had is changed
    /// too, and the answer says which values those were.
    /// </summary>
    internal static CommandResult Moved(SceneTree tree, string from, string to)
    {
        var move = new EntityMove(tree.Name, from, to);
        var changed = tree.ChangeTexts(move.Moved);
        string named = changed.Count == 0 ? "" : $" {Wording.Listed(changed)} named it, and {(changed.Count == 1 ? "does" : "do")} by its new path.";
        return new CommandResult(true, $"{tree.Name}: {from} is {to} now.{named}") { Moved = move };
    }
}
