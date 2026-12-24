namespace SuperEditor.Commands;

/// <summary>
/// Takes an entity out of a scene file with everything under it. What still names it is left as it is and said, as only
/// whoever removed it knows what that should name now.
/// </summary>
public sealed class SceneRemoveCommand() : EditorCommand(
    "scene remove",
    "<scene> <entity>",
    "Removes an entity from a scene file, with everything under it.",
    "scene remove crypt pillars/pillar-4")
{
    public override CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        call.Arguments.End();
        tree.Remove(entity);
        var naming = SceneTexts.Naming(tree.Read(), entity);
        string still = naming.Count == 0 ? "" : $" {Wording.Listed(naming)} still {(naming.Count == 1 ? "names" : "name")} it.";
        return new CommandResult(true, $"{tree.Name}: {entity} is removed.{still}");
    }
}
