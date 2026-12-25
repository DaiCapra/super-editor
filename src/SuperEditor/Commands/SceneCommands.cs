using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What the commands on a scene and its entities do. <see cref="CommandList"/> says how each is written.</summary>
internal static class SceneCommands
{
    /// <summary>What's written for the parent of an entity that goes to the top of the scene.</summary>
    public const string Top = "/";

    private const string AtItsParent = $$"""{ "{{SceneTransform.Component}}": {} }""";

    /// <summary>Sets a component of an entity, or one value in it, in the entity's scene file.</summary>
    public static CommandResult Set(CommandCall call)
    {
        var value = SceneValue.Next(call);
        string json = call.Arguments.Json();
        return new CommandResult(true, value.Set(json) ? $"{value.Name} is {json}." : $"{value.Name} is already {json}.");
    }

    /// <summary>Takes a component away from an entity, or one value out of it, in the entity's scene file.</summary>
    public static CommandResult Unset(CommandCall call)
    {
        var value = SceneValue.Next(call);
        call.Arguments.End();
        return value.Remove()
            ? new CommandResult(true, $"{value.Name} is no longer set.")
            : throw new CommandRefused($"{value.Name} isn't set, so there's nothing to remove.");
    }

    /// <summary>
    /// Adds an entity to a scene file. It gets a place in the world unless it's told what to have, so that it shows in the
    /// scene view and can be moved there.
    /// </summary>
    public static CommandResult Add(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string json = call.Arguments.Any ? call.Arguments.Rest() : AtItsParent;
        CheckEntity(call, tree.Name, json);
        tree.Add(entity, json);
        return new CommandResult(true, $"{tree.Name}: {entity} is added.");
    }

    private static void CheckEntity(CommandCall call, string scene, string json)
    {
        if (!JsonValues.IsValue(json) || !JsonValues.IsObject(json))
        {
            throw new CommandRefused($"{json} isn't an entity's components, which are one JSON object, such as {AtItsParent}.");
        }

        // It may have children and place scenes, and what's wrong with one of those is best said before it's in the file.
        var read = SceneReader.Read($$"""{ "{{SceneReader.EntitiesKey}}": { "new": {{json}} } }""");
        if (read.Problems is [var problem, ..])
        {
            throw new CommandRefused(problem.Message);
        }

        foreach (string placed in PlacedIn(read.Scene?.Entities ?? []))
        {
            CheckPlaced(call, placed, scene);
        }
    }

    /// <summary>Adds an entity to a scene file that places another scene, such as a torch in a room.</summary>
    public static CommandResult Place(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string placed = call.Arguments.Next();
        string entity = call.Arguments.Next();
        call.Arguments.End();
        CheckPlaced(call, placed, tree.Name);

        // The transform is empty, so it changes nothing of the placed scene's, and it's what makes the entity one that can be moved.
        tree.Add(entity, $$"""{ "{{SceneReader.SceneKey}}": {{JsonValues.Text(placed)}}, "{{SceneTransform.Component}}": {} }""");
        return new CommandResult(true, $"{tree.Name}: {entity} is added and places {placed}.");
    }

    /// <summary>
    /// Refuses a placed scene that isn't there, and one that has the scene it would go in inside it, as that would never end.
    /// </summary>
    private static void CheckPlaced(CommandCall call, string placed, string scene)
    {
        var first = SceneTree.Of(call, placed);
        if (placed == scene)
        {
            throw new CommandRefused($"{scene} can't be placed in itself, as that would never end.");
        }

        var names = call.Scenes.Names();
        var seen = new HashSet<string>(StringComparer.Ordinal) { placed };
        var left = new Queue<SceneTree>([first]);
        while (left.TryDequeue(out var tree))
        {
            foreach (string inside in PlacedIn(tree.Read()?.Entities ?? []).Where(names.Contains).Where(seen.Add))
            {
                if (inside == scene)
                {
                    throw new CommandRefused($"{placed} has {scene} placed in it, straight away or through another scene, so placing it in {scene} would never end.");
                }

                left.Enqueue(SceneTree.Of(call, inside));
            }
        }
    }

    /// <summary>The scenes that entities place, the ones under an entity before its own.</summary>
    private static IEnumerable<string> PlacedIn(IReadOnlyList<SceneEntity> entities) =>
        entities.SelectMany(entity => PlacedIn(entity.Children).Concat(entity.PlacedScene is { } placed ? [placed] : []));

    /// <summary>
    /// Adds an entity to a scene file that's a copy of another, with everything under it. It's told the copy's path, so it
    /// does the same every time: whoever asks for a copy picks a name for it.
    /// </summary>
    public static CommandResult Copy(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string to = call.Arguments.Next();
        call.Arguments.End();
        tree.Copy(entity, to);
        return new CommandResult(true, $"{tree.Name}: {to} is added, a copy of {entity}.");
    }

    /// <summary>
    /// Puts an entity of a scene file under another parent, with everything under it. Its transform keeps the numbers it
    /// has, which count from the new parent then.
    /// </summary>
    public static CommandResult Move(CommandCall call)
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

        string path = ScenePath.Join(parent, ScenePath.NameOf(entity));
        tree.Move(entity, path);
        return Moved(tree, entity, path);
    }

    /// <summary>Gives an entity of a scene file another name, in the components that name it too.</summary>
    public static CommandResult Rename(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string name = call.Arguments.Next();
        call.Arguments.End();
        return Moved(tree, entity, tree.Rename(entity, name));
    }

    /// <summary>
    /// The answer for an entity that has another path now. What names it, or one under it, by the path it had is changed
    /// too, and the answer says which values those were.
    /// </summary>
    private static CommandResult Moved(SceneTree tree, string from, string to)
    {
        var move = new EntityMove(tree.Name, from, to);
        var changed = tree.ChangeTexts(move.Moved);
        string named = changed.Count == 0 ? "" : $" {Wording.Listed(changed)} named it, and {(changed.Count == 1 ? "does" : "do")} by its new path.";
        return new CommandResult(true, $"{tree.Name}: {from} is {to} now.{named}") { Moved = move };
    }

    /// <summary>
    /// Takes an entity out of a scene file with everything under it. What still names it is left as it is and said, as only
    /// whoever removed it knows what that should name now.
    /// </summary>
    public static CommandResult Remove(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        call.Arguments.End();
        tree.Remove(entity);
        var naming = SceneTexts.Naming(tree.Read(), entity);
        string still = naming.Count == 0 ? "" : $" {Wording.Listed(naming)} still {(naming.Count == 1 ? "names" : "name")} it.";
        return new CommandResult(true, $"{tree.Name}: {entity} is removed.{still}");
    }

    /// <summary>Answers with a scene as text, for an agent to look at what it built.</summary>
    public static CommandResult Describe(CommandCall call)
    {
        string scene = SceneTree.Next(call).Name;
        call.Arguments.End();
        var files = new SceneFiles(call.Scenes, scene, null);
        return new CommandResult(true, string.Join('\n', SceneDescription.Of(scene, files.Scene, files.Problems)));
    }
}
