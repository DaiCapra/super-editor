using SuperEditor.Browser;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>What the commands that make prefabs do. Each takes a prefab's name with or without <c>.prefab</c> after it.</summary>
internal static class PrefabCommands
{
    /// <summary>What's written for an entity that only has a place.</summary>
    private const string AtItsParent = $$"""{ "{{SceneTransform.Component}}": {} }""";

    /// <summary>Makes a prefab with one entity at its top, which is called what the prefab is.</summary>
    public static CommandResult New(CommandCall call)
    {
        string prefab = SceneNames.Prefab(call.Arguments.Next());
        call.Arguments.End();
        string file = NewScene.FileOf(call, prefab);
        call.Values.SetText(file, NewScene.Text(call, prefab, OneTop(prefab, AtItsParent)));
        return new CommandResult(true, $"{prefab} is a new prefab, in {file}.");
    }

    /// <summary>
    /// Makes a prefab that places another one at its top, so it's the same but for what's changed in it, and goes on
    /// following the other in the rest.
    /// </summary>
    public static CommandResult Variant(CommandCall call)
    {
        string prefab = SceneTree.Of(call, SceneNames.Prefab(call.Arguments.Next())).Name;
        string variant = SceneNames.Prefab(call.Arguments.Next());
        call.Arguments.End();
        string file = NewScene.FileOf(call, variant);
        call.Values.SetText(file, NewScene.Text(call, variant, OneTop(variant, $$"""{ {{SceneNames.Placing(prefab)}}, "{{SceneTransform.Component}}": {} }""")));
        return new CommandResult(true, $"{variant} is a new variant of {prefab}, in {file}. What isn't changed in it follows {prefab}.");
    }

    /// <summary>
    /// Makes a scene a prefab with the same name, and has everything that places it place the prefab. Several entities at its
    /// top go under one, which has nothing of its own, so everything stays where it was.
    /// </summary>
    public static CommandResult Convert(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        call.Arguments.End();
        string scene = tree.Name;
        string prefab = SceneNames.Prefab(scene);
        Check(tree);
        string file = NewScene.FileOf(call, prefab);

        string wrapped = Wrap(call, tree);
        var changed = new List<string>();
        foreach (var (user, placings) in SceneTree.ThatPlace(call, scene))
        {
            foreach (string placing in placings)
            {
                call.Values.Rename(user.File, [.. user.At(placing), SceneReader.SceneKey], SceneReader.PrefabKey);
            }

            changed.Add(user.Name);
        }

        var mentions = new FileReferences(call, ContentFiles.PathOf(scene), ContentFiles.PathOf(prefab)).Mentions();
        call.Values.Move(tree.File, file);
        string also = changed.Count == 0 ? "" : $", and {Wording.Listed(changed)} {(changed.Count == 1 ? "places" : "place")} that";
        return new CommandResult(true, $"The scene {scene} is the prefab {prefab} now, in {file}{also}.{wrapped}"
            + Wording.Lines("These lines have its name too and weren't changed. A game places a prefab, and can't go to it:", mentions));
    }

    /// <summary>Refuses a scene that no prefab can be made of as it is.</summary>
    private static void Check(SceneTree tree)
    {
        if (SceneNames.IsPrefab(tree.Name))
        {
            throw new CommandRefused($"{tree.Name} is a prefab already.");
        }

        if (tree.Problems is [var problem, ..])
        {
            throw new CommandRefused($"{tree.File} has a mistake on line {problem.Line} that has to be fixed first. {problem.Message}");
        }

        if (tree.Read() is not { Entities.Count: > 0 } read)
        {
            throw new CommandRefused($"{tree.Name} has no entities, and a prefab has one at its top. Add one first.");
        }

        if (read.All.FirstOrDefault(SceneNames.PlacesScene) is { } placing)
        {
            throw new CommandRefused($"{placing.Path} places the scene {placing.PlacedScene}, and a prefab can only have other prefabs placed in it. Make that one a prefab first, with prefab convert {CommandArguments.Written(placing.PlacedScene!)}.");
        }
    }

    /// <summary>Puts the entities at the top of a scene under one when there are several, and gives what the answer says of it.</summary>
    private static string Wrap(CommandCall call, SceneTree tree)
    {
        var tops = tree.Read()!.Entities;
        if (tops.Count == 1)
        {
            return "";
        }

        // Everything goes one entity down, so what names one of them has the new one's name before it.
        string top = ScenePath.NameOf(tree.Name);
        var paths = tree.Paths();
        tree.ChangeTexts(text => paths.Contains(text) ? ScenePath.Join(top, text) : null);

        const string Step = NewScene.Step;
        string entities = JsonSpace.Indented(call.Values.Get(tree.File, [SceneReader.EntitiesKey])!.ReplaceLineEndings("\n"), Step + Step);
        string inside = $"{{\n{Step + Step + Step}\"{SceneTransform.Component}\": {{}},\n{Step + Step + Step}\"{SceneReader.ChildrenKey}\": {entities},\n{Step + Step}}}";
        call.Values.Set(tree.File, [SceneReader.EntitiesKey], OneTop(tree.Name, inside));
        return $" Its {tops.Count} entities are under a new one, {top}, as a prefab has one at its top.";
    }

    /// <summary>The object with the one entity of a prefab, which has the last part of its name. A comma after it lets another change no line but its own.</summary>
    private static string OneTop(string prefab, string entity) =>
        $"{{\n{NewScene.Step + NewScene.Step}{JsonValues.Text(ScenePath.NameOf(SceneNames.Plain(prefab)))}: {entity},\n{NewScene.Step}}}";
}
