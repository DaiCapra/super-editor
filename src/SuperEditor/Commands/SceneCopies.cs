using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What the commands do that are of one place of a scene or a prefab as a whole: putting it back, replacing it and unpacking it.</summary>
internal static class SceneCopies
{
    /// <summary>Takes out everything that entities change of what they place, so that they're as that is again.</summary>
    public static CommandResult Revert(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        var entities = call.Arguments.NextNames();
        call.Arguments.End();
        var reverted = new List<string>();
        foreach (string entity in entities)
        {
            var (at, _, read) = Placing(tree, entity);
            var changes = PlacedChanges.Of(read);
            foreach (string change in changes)
            {
                call.Values.Remove(tree.File, [.. at, .. PlacedChanges.KeysTo(change)], above: true);
            }

            reverted.AddRange(changes.Select(change => entities.Count == 1 ? change : $"{entity} {change}"));
        }

        return reverted.Count == 0
            ? throw new CommandRefused($"{tree.Name}: {Wording.Listed(entities)} {(entities.Count == 1 ? "changes" : "change")} nothing of what {(entities.Count == 1 ? "it places" : "they place")}, so there's nothing to put back.")
            : new CommandResult(true, $"{tree.Name}: {Wording.Listed(entities)} {(entities.Count == 1 ? "is as what it places" : "are as what they place")} again, without {Wording.Listed(reverted)}.");
    }

    /// <summary>
    /// Has entities place something else where they stand. What they changed in it stays where the new one has the same
    /// entities, and is left out where it doesn't.
    /// </summary>
    public static CommandResult Replace(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        var entities = call.Arguments.NextNames();
        string placed = call.Arguments.Next();
        call.Arguments.End();
        SceneCommands.CheckPlaced(call, placed, tree.Name);
        var whole = SceneTree.Of(call, placed).Whole() ?? throw new CommandRefused($"{placed} can't be read. Fix {SceneTree.FileOf(call, placed)} by hand first.");
        var dropped = new List<string>();
        foreach (string entity in entities)
        {
            var (at, was, read) = Placing(tree, entity);
            if (was == placed)
            {
                throw new CommandRefused($"{tree.Name}: {entity} places {placed} already.");
            }

            if (read.Children.FirstOrDefault(child => whole.FindInside(child.Name) is not null) is { } clash)
            {
                throw new CommandRefused($"{tree.Name}: {placed} has an entity {clash.Name}, and {entity} has one of its own there. Give that one another name first.");
            }

            foreach (string key in read.Components.Keys.Where(key => !Fits(whole, key, read.Components[key].ValueKind == JsonValueKind.Null)))
            {
                call.Values.Remove(tree.File, [.. at, key], above: true);
                dropped.Add($"{entity} {key}");
            }

            string word = SceneNames.WordFor(was);
            call.Values.Set(tree.File, [.. at, word], JsonValues.Text(SceneNames.Plain(placed)));
            if (word != SceneNames.WordFor(placed))
            {
                call.Values.Rename(tree.File, [.. at, word], SceneNames.WordFor(placed));
            }
        }

        string gone = dropped.Count == 0 ? "" : $" {placed} has nothing for {Wording.Listed(dropped)}, so {(dropped.Count == 1 ? "that's" : "those are")} gone.";
        return new CommandResult(true, $"{tree.Name}: {Wording.Listed(entities)} {(entities.Count == 1 ? "places" : "place")} {placed} now.{gone}");
    }

    /// <summary>Whether what an entity writes under a key has something to go over in another scene, or may stand by itself.</summary>
    private static bool Fits(WholeScene whole, string key, bool takesOut)
    {
        var holder = ScenePath.ParentOf(key) is { } inside ? whole.FindInside(inside) : whole.Scene.Entities is [var top] ? top : null;
        return takesOut ? whole.FindInside(key) is not null || holder?.Has(ScenePath.NameOf(key)) == true
            : ScenePath.ParentOf(key) is null || holder is not null;
    }

    /// <summary>
    /// Writes what an entity places into the scene itself, with its changes in it, so that it's the scene's own and no longer
    /// follows the file it came from. What that places in turn is still placed. Everything keeps its path and its place.
    /// </summary>
    public static CommandResult Unpack(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        call.Arguments.End();
        var (at, placed, read) = Placing(tree, entity);
        var source = SceneTree.Of(call, placed);
        if (source.Read() is not { } scene || source.Problems.Count > 0 || Laid(tree, entity) is not { } before)
        {
            throw new CommandRefused($"{placed} has a mistake in it, so it can't be unpacked. Fix {source.File} first.");
        }

        string written = call.Values.Get(tree.File, at)!;
        string? top = scene.Entities is [var one] ? one.Path : null;
        string own = top is not null
            ? call.Values.Get(source.File, source.At(top))!
            : Holding(call.Values.Get(source.File, [SceneReader.EntitiesKey])!);
        call.Values.Set(tree.File, at, JsonSpace.Indented(own.ReplaceLineEndings("\n"), JsonText.IndentOf(call.Values.Text(tree.File)!, at)));

        // The scene names its entities from its own top, which is another place here.
        var paths = source.Paths();
        string? Here(string text) => !paths.Contains(text) ? null : top is null ? ScenePath.Join(entity, text) : entity + text[top.Length..];
        tree.ChangeTexts(Here, entity);
        foreach (string key in read.Components.Keys)
        {
            Lay(call, tree, entity, key, JsonText.Get(written, [key])!);
        }

        foreach (var child in read.Children)
        {
            string[] childAt = [SceneReader.ChildrenKey, child.Name];
            tree.Add(ScenePath.Join(entity, child.Name), JsonText.Get(written, childAt)!, JsonText.Notes(written, childAt));
        }

        // Everything has to be as it was. What can't be written so isn't unpacked.
        if ((Laid(tree, entity) is { } after ? Different(before, after, Here) : entity) is { } other)
        {
            throw new CommandRefused($"{tree.Name}: {entity} can't be unpacked, as {other} wouldn't be the same then.");
        }

        return new CommandResult(true, $"{tree.Name}: {entity} is unpacked, and no longer follows {placed}.");
    }

    /// <summary>The object of an entity that holds these, with a line each.</summary>
    private static string Holding(string entities)
    {
        const string Indent = NewScene.Step + NewScene.Step;
        return $"{{\n{Indent}{JsonValues.Text(SceneReader.ChildrenKey)}: {JsonSpace.Indented(entities.ReplaceLineEndings("\n"), Indent)},\n{NewScene.Step}}}";
    }

    /// <summary>Writes one of the changes of what was placed over the entity it's for, which is the scene's own now.</summary>
    private static void Lay(CommandCall call, SceneTree tree, string entity, string change, string json)
    {
        // The way goes on inside another placed scene from the first name that the file has no entity for.
        string holder = entity;
        string[] names = change.Split(ScenePath.Separator);
        int down = 0;
        while (tree.Read()!.Find(ScenePath.Join(holder, names[down])) is not null && (down < names.Length - 1 || json == "null"))
        {
            holder = ScenePath.Join(holder, names[down++]);
            if (down == names.Length)
            {
                tree.Remove(holder);
                return;
            }
        }

        string key = string.Join(ScenePath.Separator, names.Skip(down));
        string[] holderAt = tree.At(holder);
        if (json == "null")
        {
            var whole = tree.Whole()!;
            bool isInside = tree.PlacedBy(holder) is not null && (names.Length - down > 1 || whole.Given(holder).ContainsKey(key) || tree.HasInside(holder, key));
            if (isInside)
            {
                tree.TakeOut(holder, key);
            }
            else
            {
                call.Values.Remove(tree.File, [.. holderAt, key], above: true);
            }

            return;
        }

        SceneApply.Write(call.Values, tree, new SceneValue(call.Values, tree, holder, holderAt, [key], $"{tree.Name}: {holder} {key}"), json);
    }

    /// <summary>An entity and everything under it with all they have, by their paths, or null when something in it can't be laid out.</summary>
    private static Dictionary<string, SceneEntity>? Laid(SceneTree tree, string entity)
    {
        var whole = tree.Whole();
        return whole is null || whole.Problems.Any(problem => problem.Scene == tree.Name && ScenePath.IsWithin(problem.Problem.Entity ?? "", entity))
            ? null
            : whole.Scene.All
                .Select(one => (Path: WholeScene.PathOf(one.Path), Entity: one))
                .Where(one => ScenePath.IsWithin(one.Path, entity))
                .ToDictionary(one => one.Path, one => one.Entity, StringComparer.Ordinal);
    }

    /// <summary>The first entity that has something else in one of these than in the other, or null when they're the same.</summary>
    /// <param name="here">What an entity that was placed is called now, for a text that names one, or null for any other text.</param>
    private static string? Different(Dictionary<string, SceneEntity> before, Dictionary<string, SceneEntity> after, Func<string, string?> here)
    {
        return before.Keys.Union(after.Keys).FirstOrDefault(path =>
            !before.TryGetValue(path, out var was) || !after.TryGetValue(path, out var now)
            || was.Components.Count != now.Components.Count
            || was.Components.Any(component => !now.Components.TryGetValue(component.Key, out var other)
                || !JsonValues.Same(Called(component.Value), Called(other))));

        string Called(JsonElement component) => JsonText.ChangeTexts(SceneComponent.AsObject(component).GetRawText(), here);
    }

    /// <summary>Where the file has an entity that places something, what that is, and the entity. One that places nothing is refused.</summary>
    private static (string[] At, string Placed, SceneEntity Entity) Placing(SceneTree tree, string entity)
    {
        string[] at = tree.At(entity);
        return tree.PlacedBy(entity) is { } placed && tree.Read()?.Find(entity) is { } read
            ? (at, placed, read)
            : throw new CommandRefused($"{tree.Name}: {entity} places no scene and no prefab.");
    }
}
