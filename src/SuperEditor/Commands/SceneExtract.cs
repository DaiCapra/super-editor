using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// Makes a scene of its own out of an entity, for <c>scene extract</c>. The new scene has that entity at its top, alone,
/// so the entity that places it takes its place: it has the same path, and so has everything under it. What names or
/// changes one of them from elsewhere goes on working.
/// </summary>
internal static class SceneExtract
{
    /// <summary>
    /// What stays with the entity that places the scene. Where it stands and which way it faces is of this place, and how big
    /// it is belongs to the thing itself, so another placing starts out as it was made, only somewhere else.
    /// </summary>
    private static readonly string[] OfThePlace = [SceneTransform.Position, SceneTransform.Rotation];

    public static CommandResult Run(CommandCall call)
    {
        var tree = SceneTree.Next(call);
        string entity = call.Arguments.Next();
        string scene = call.Arguments.Next();
        call.Arguments.End();

        string[] at = tree.At(entity);
        string file = NewScene.FileOf(call, scene);
        Check(tree, entity, scene);

        string before = call.Values.Get(tree.File, at)!;
        string inside = before;
        var outside = new List<(string Key, string Json, JsonNotes Notes)>();
        if (JsonValues.IsObject(JsonText.Get(before, [SceneTransform.Component])))
        {
            var ofThePlace = OfThePlace
                .Select(name => (Name: name, Json: JsonText.Get(before, [SceneTransform.Component, name])))
                .Where(value => value.Json is not null)
                .Select(value => (value.Name, JsonValues.Spaced(JsonFiles.Parse(value.Json!))))
                .ToList();
            inside = ofThePlace.Aggregate(inside, (text, value) => JsonText.Cut(text, [SceneTransform.Component, value.Name], above: true).Text);
            outside.Add((SceneTransform.Component, JsonValues.Object(ofThePlace), JsonNotes.None));
        }

        // A file can only name its own entities. A component that names another one stays here, as what the placing entity
        // writes over the new scene, where it means the same as before.
        var staying = NamingOthers(tree, entity);
        foreach (var (holder, component) in staying)
        {
            string[] under = holder == entity ? [] : [.. SceneTree.KeysTo(holder[(entity.Length + 1)..]).Prepend(SceneReader.ChildrenKey)];
            string[] from = [.. under, component];
            outside.Add((holder == entity ? component : ScenePath.Join(holder[(entity.Length + 1)..], component), JsonText.Get(inside, from)!, JsonText.Notes(inside, from)));
            inside = JsonText.Cut(inside, from, above: true).Text;
        }

        call.Values.SetText(file, Text(call, tree, entity, scene, inside));
        call.Values.Set(tree.File, at, outside.Aggregate(Placing(before, scene), (text, one) => JsonText.Set(text, [one.Key], one.Json, notes: one.Notes)));

        string left = staying.Count == 0 ? ""
            : $" {Wording.Listed([.. staying.Select(one => $"{one.Holder} {one.Component}")])} {(staying.Count == 1 ? "names an entity that isn't" : "name entities that aren't")} in it, and stayed in {tree.Name}.";
        return new CommandResult(true, $"{tree.Name}: {entity} is a {SceneNames.WordFor(scene)} of its own now, {scene} in {file}, and places that where it was.{left}");
    }

    /// <summary>Refuses an entity that couldn't be taken over as it is, or that would end up in itself.</summary>
    private static void Check(SceneTree tree, string entity, string scene)
    {
        if (tree.Problems.FirstOrDefault(problem => problem.Entity is { } wrong && ScenePath.IsWithin(wrong, entity)) is { } found)
        {
            throw new CommandRefused($"{tree.File} has a mistake in {found.Entity}, on line {found.Line}, that has to be fixed first. {found.Message}");
        }

        if (SceneNames.IsPrefab(tree.Name) && !SceneNames.IsPrefab(scene))
        {
            throw new CommandRefused($"{tree.Name} is a prefab, which can only have other prefabs placed in it. Name the new one {SceneNames.Prefab(scene)}.");
        }

        if (SceneNames.IsPrefab(scene) && tree.Read()?.All.FirstOrDefault(one => ScenePath.IsWithin(one.Path, entity) && SceneNames.PlacesScene(one)) is { } scenic)
        {
            throw new CommandRefused($"{scenic.Path} places the scene {scenic.PlacedScene}, and a prefab can only have other prefabs placed in it. prefab convert makes one of it.");
        }

        if (tree.Whole()?.Unplaced.FirstOrDefault(one => one.Entity.PlacedScene == scene && ScenePath.IsWithin(one.Owner, entity)) is { } itself)
        {
            throw new CommandRefused($"{itself.Owner} places a scene {scene}, which isn't there. The new one would be placed in itself then, which would never end. Pick another name.");
        }
    }

    /// <summary>The components of an entity, and of what's under it, that name an entity which is neither.</summary>
    private static List<(string Holder, string Component)> NamingOthers(SceneTree tree, string entity)
    {
        var there = tree.Paths();
        return
        [
            .. tree.Texts.In(tree.Read(), text => !ScenePath.IsWithin(text, entity), there.Contains)
                .Where(value => ScenePath.IsWithin(value.Entity, entity))
                .Select(value => (value.Entity, value.Keys[0]))
                .Distinct(),
        ];
    }

    /// <summary>The new scene's file. What names one of its entities does so from the top of that file.</summary>
    private static string Text(CommandCall call, SceneTree tree, string entity, string scene, string json)
    {
        string name = ScenePath.NameOf(entity);
        string lines = JsonSpace.Indented(json.ReplaceLineEndings("\n"), NewScene.Step + NewScene.Step);
        // With a comma after it, so that an entity added later changes no line but its own.
        string text = NewScene.Text(call, scene, $"{{\n{NewScene.Step}{NewScene.Step}{JsonValues.Text(name)}: {lines},\n{NewScene.Step}}}");
        if (entity == name)
        {
            return text;
        }

        foreach (var value in tree.Texts.In(SceneReader.Read(text).Scene, path => ScenePath.IsWithin(path, entity)))
        {
            string[] at = [SceneReader.EntitiesKey, .. SceneTree.KeysTo(value.Entity), .. value.Keys];
            text = JsonText.Set(text, at, JsonText.ChangeTexts(JsonText.Get(text, at)!, path => ScenePath.IsWithin(path, entity) ? name + path[entity.Length..] : null));
        }

        return text;
    }

    /// <summary>The object that places the scene, over several lines when the entity was, and with a comma after its last member if that had one.</summary>
    private static string Placing(string before, string scene)
    {
        string placed = SceneNames.Placing(scene);
        var outline = JsonOutline.Read(before);
        if (outline.Members is not [var first, ..] || JsonSpace.Breaks(before, outline.Start, first.Start) == 0)
        {
            return $"{{ {placed} }}";
        }

        string line = JsonSpace.BreakAt(before, JsonSpace.LineEnd(before, 0))!;
        return $"{{{line}{JsonSpace.Indent(before, first.Start)}{placed}{(outline.Members[^1].Comma >= 0 ? "," : "")}{line}{JsonSpace.Indent(before, before.Length)}}}";
    }
}
