using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What the commands on a scene and its entities do. <see cref="CommandList"/> says how each is written.</summary>
internal static class SceneCommands
{
    /// <summary>What's written for the parent of an entity that goes to the top of the scene.</summary>
    public const string Top = "/";

    private const string AtItsParent = $$"""{ "{{SceneTransform.Component}}": {} }""";

    /// <summary>Sets a component of an entity or of several, or one value in it, in the entity's scene file.</summary>
    public static CommandResult Set(CommandCall call)
    {
        var values = SceneValue.Next(call);
        string json = call.Arguments.Json();
        int changed = values.Count(value => value.Set(json));
        string name = values[0].Name;
        return new CommandResult(true, values.Count == 1
            ? changed == 1 ? $"{name} is {json}." : $"{name} is already {json}."
            : $"{values[0].Scene}: {values[0].Value} is {json} in {values.Count} entities{(changed == values.Count ? "" : $", {values.Count - changed} of which had that already")}.");
    }

    /// <summary>Takes a component away from an entity or from several, or one value out of it, in the entity's scene file.</summary>
    public static CommandResult Unset(CommandCall call)
    {
        var values = SceneValue.Next(call);
        call.Arguments.End();
        string name = values[0].Name;
        int removed = values.Count(value => value.Remove());
        if (removed == 0)
        {
            throw new CommandRefused(values.Count == 1
                ? $"{name} isn't set, so there's nothing to remove."
                : $"{values[0].Scene}: {values[0].Value} isn't set in any of them, so there's nothing to remove.");
        }

        return new CommandResult(true, values.Count == 1
            ? $"{name} is no longer set."
            : $"{values[0].Scene}: {values[0].Value} is no longer set in {removed} {(removed == 1 ? "entity" : "entities")}.");
    }

    /// <summary>Makes a scene with nothing in it.</summary>
    public static CommandResult New(CommandCall call)
    {
        string scene = call.Arguments.Next();
        call.Arguments.End();
        if (SceneNames.IsPrefab(scene))
        {
            throw new CommandRefused($"{scene} is a prefab's name. Use prefab new {CommandArguments.Written(SceneNames.Plain(scene))}, or leave out {SceneNames.PrefabExtension}.");
        }

        string file = NewScene.FileOf(call, scene);
        call.Values.SetText(file, NewScene.Text(call, scene, "{}"));
        return new CommandResult(true, $"{scene} is a new scene, in {file}.");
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
        CheckEntity(call, tree, json);
        tree.Add(entity, json);
        return new CommandResult(true, $"{tree.Name}: {entity} is added.");
    }

    internal static void CheckEntity(CommandCall call, SceneTree tree, string json)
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

        foreach (string placed in PlacedIn(read.Scene!.Entities))
        {
            CheckPlaced(call, placed, tree.Name);
        }

        if (tree.Placing(read.Scene).FirstOrDefault(placing => placing.Scene == tree.Name) is { } wrong)
        {
            throw new CommandRefused(wrong.Problem.Message);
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
        tree.Add(entity, $$"""{ {{SceneNames.Placing(placed)}}, "{{SceneTransform.Component}}": {} }""");
        return new CommandResult(true, $"{tree.Name}: {entity} is added and places {placed}.");
    }

    /// <summary>
    /// Refuses a placed scene that isn't there, and one that has the scene it would go in inside it, as that would never end.
    /// </summary>
    internal static void CheckPlaced(CommandCall call, string placed, string scene)
    {
        var first = SceneTree.Of(call, placed);
        if (SceneNames.IsPrefab(scene) && !SceneNames.IsPrefab(placed))
        {
            throw new CommandRefused($"{scene} is a prefab, which can only have other prefabs placed in it, and {placed} is a scene. prefab convert makes it one.");
        }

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
        var under = Under(tree, entity);
        tree.Move(entity, path);
        return Moved(call, tree, entity, path, under);
    }

    /// <summary>Gives an entity of a scene file another name, in the components that name it too.</summary>
    public static CommandResult Rename(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string name = call.Arguments.Next();
        call.Arguments.End();
        var under = Under(tree, entity);
        return Moved(call, tree, entity, tree.Rename(entity, name), under);
    }

    /// <summary>What the paths of an entity and of everything under it, in placed scenes too, have after the entity's own.</summary>
    private static string[] Under(SceneTree tree, string entity) =>
        [.. tree.Paths().Where(path => ScenePath.IsWithin(path, entity)).Select(path => path[entity.Length..])];

    /// <summary>
    /// The answer for an entity that has another path now. What names it, or one under it, by the path it had is changed
    /// too, and the answer says which values those were.
    /// </summary>
    /// <param name="under">What the paths of the entity and of everything under it have after its own.</param>
    private static CommandResult Moved(CommandCall call, SceneTree tree, string from, string to, string[] under)
    {
        var move = new EntityMove(tree.Name, from, to);
        var changed = tree.ChangeTexts(move.Moved);
        string named = changed.Count == 0 ? "" : $" {Wording.Listed(changed)} named it, and {(changed.Count == 1 ? "does" : "do")} by its new path.";
        var old = new List<string> { from };
        var placing = FollowWherePlaced(call, tree, from, to, [tree.Name], old);
        string followed = placing.Count == 0 ? "" : $" Where {tree.Name} is placed, {Wording.Listed(placing)} {(placing.Count == 1 ? "follows" : "follow")} it.";
        return new CommandResult(true, $"{tree.Name}: {from} is {to} now.{named}{followed}{InCode(call, old, under)}") { Moved = move };
    }

    /// <summary>
    /// The lines of code that still have an old path as a whole text, such as <c>scene.Find("door/handle")</c>. Code isn't
    /// changed, as only a person knows whether that's what the text means.
    /// </summary>
    private static string InCode(CommandCall call, List<string> old, string[] under)
    {
        var paths = old.SelectMany(path => under.Select(rest => path + rest)).ToHashSet(StringComparer.Ordinal);
        var lines = FileLines.Named(call.Project, FileLines.Code(call.Project), line => line.Contains('"') && ContentFiles.Quoted(line).Any(paths.Contains));
        return Wording.Lines("These lines of code have the old path too and weren't changed:", lines);
    }

    /// <summary>
    /// Has the scenes that place a scene follow an entity of it to its new path: what they change inside it, such as
    /// <c>flame/pointLight</c>, and the values of theirs that name it. The scenes that place those follow too. It gives
    /// what was changed, each with its scene, such as <c>crypt torch-left flame/pointLight</c>.
    /// </summary>
    /// <param name="seen">The scenes that were followed already, as scenes that place each other would never end.</param>
    /// <param name="old">Gets the other paths that the entity was known by: from what places it, and in each scene that does.</param>
    private static List<string> FollowWherePlaced(CommandCall call, SceneTree placed, string from, string to, HashSet<string> seen, List<string> old)
    {
        var changed = new List<string>();

        // An entity that places a scene with one entity at its top is that entity, so paths inside count from under it.
        string? top = placed.Read()?.Entities is [var only] ? only.Path : null;
        if (Inside(from) is not { } was || Inside(to) is not { } now)
        {
            return changed;
        }

        old.Add(was);
        foreach (var (tree, placings) in SceneTree.ThatPlace(call, placed.Name).Where(place => !seen.Contains(place.Tree.Name)))
        {
            string name = tree.Name;
            seen.Add(name);
            foreach (string placing in placings)
            {
                changed.AddRange(tree.RenameInside(placing, was, now).Select(key => $"{name} {key}"));
                var move = new EntityMove(name, ScenePath.Join(placing, was), ScenePath.Join(placing, now));
                old.Add(move.From);
                changed.AddRange(tree.ChangeTexts(move.Moved).Select(value => $"{name} {value}"));
                changed.AddRange(FollowWherePlaced(call, tree, move.From, move.To, seen, old));
            }
        }

        return changed;

        string? Inside(string path) => top is null ? path : ScenePath.IsUnder(path, top) ? path[(top.Length + 1)..] : null;
    }

    /// <summary>
    /// Takes an entity out of a scene file with everything under it, or several written as a JSON list. What still names
    /// one is left as it is and said, as only whoever removed it knows what that should name now.
    /// </summary>
    public static CommandResult Remove(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        var asked = call.Arguments.NextNames();
        call.Arguments.End();

        // All of them have to be there before any is removed. One under another of them goes with that one.
        foreach (string entity in asked)
        {
            tree.At(entity);
            if (SceneNames.IsPrefab(tree.Name) && ScenePath.ParentOf(entity) is null)
            {
                throw new CommandRefused($"{entity} is the one entity at the top of the prefab {tree.Name}, which can't be without it.");
            }
        }

        string[] entities = [.. asked.Where(entity => !asked.Any(other => ScenePath.IsUnder(entity, other)))];
        foreach (string entity in entities)
        {
            tree.Remove(entity);
        }

        string[] naming = [.. entities.SelectMany(tree.Naming).Distinct()];
        bool one = entities.Length == 1;
        return new CommandResult(true, $"{tree.Name}: {Wording.Listed(entities)} {(one ? "is" : "are")} removed.{StillNaming(naming, one ? "it" : "them")}");
    }

    /// <summary>What an answer says of the values that still name what's gone, or nothing when none does.</summary>
    /// <param name="gone">What the sentence calls that: it or them.</param>
    private static string StillNaming(IReadOnlyList<string> naming, string gone) =>
        naming.Count == 0 ? "" : $" {Wording.Listed(naming)} still {(naming.Count == 1 ? "names" : "name")} {gone}.";

    /// <summary>
    /// Takes an entity or a component out of the scene that an entity places, in that place only. What was changed in it there
    /// goes too, as that would change something that's gone. What still names an entity is left as it is and said.
    /// </summary>
    public static CommandResult TakeOut(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string path = call.Arguments.Next();
        call.Arguments.End();

        var (isEntity, dropped) = tree.TakeOut(entity, path);
        string gone = dropped.Count == 0 ? "" : $" What was changed in it there is gone too: {Wording.Listed(dropped)}.";
        var naming = isEntity ? tree.Naming(ScenePath.Join(entity, path)) : [];
        return new CommandResult(true, $"{tree.Name}: {path} is taken out of {entity}.{gone}{StillNaming(naming, "it")}");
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
