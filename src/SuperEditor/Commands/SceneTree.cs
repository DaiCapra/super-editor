using SuperEditor.Files;
using SuperEditor.Properties;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Commands;

/// <summary>
/// The tree of entities in a scene's file, as the scene commands read and change it. An entity is named by its path, such
/// as <c>door/handle</c>.
/// </summary>
/// <param name="name">The scene's name, such as <c>crypt</c>.</param>
/// <param name="file">What the project calls the scene's file, such as <c>content/scenes/crypt.scene</c>.</param>
/// <param name="find">Any scene of the project as it reads now, by its name, or null when there's none.</param>
/// <param name="texts">What finds the texts in its components that name entities.</param>
public sealed class SceneTree(RecordedValues values, string name, string file, Func<string, SceneReading?> find, SceneTexts texts)
{
    public string Name { get; } = name;

    public string File { get; } = file;

    /// <summary>What finds the texts in its components that name entities.</summary>
    public SceneTexts Texts { get; } = texts;

    /// <summary>Takes the argument that names a scene, and refuses one that isn't there.</summary>
    public static SceneTree Next(CommandCall call) => Of(call, call.Arguments.Next());

    /// <summary>The tree of the scene with this name. One that isn't there is refused.</summary>
    public static SceneTree Of(CommandCall call, string scene)
    {
        var scenes = call.Scenes.Names();
        if (!scenes.Contains(scene))
        {
            string word = SceneNames.WordFor(scene);
            string other = SceneNames.IsPrefab(scene) ? SceneNames.Plain(scene) : SceneNames.Prefab(scene);
            string[] alike = [.. scenes.Where(name => SceneNames.IsPrefab(name) == SceneNames.IsPrefab(scene))];
            throw new CommandRefused($"There's no {word} {scene}. "
                + (scenes.Contains(other) ? $"There's a {SceneNames.WordFor(other)} {other}." : alike.Length == 0 ? "The project has none yet." : $"The project has {Wording.Sorted(alike)}."));
        }

        return new SceneTree(call.Values, scene, FileOf(call, scene), name => scenes.Contains(name) ? Read(call.Values, FileOf(call, name)) : null, TextsOf(call.Records));
    }

    /// <summary>What the project calls the file of a scene, which needn't be there.</summary>
    internal static string FileOf(CommandCall call, string scene) => call.Project.NameOf(call.Scenes.FileOf(scene));

    /// <summary>
    /// The scenes that place another one straight away, each with the paths of its entities that do. Only a file that has
    /// the name in it is read as a scene.
    /// </summary>
    public static IEnumerable<(SceneTree Tree, IReadOnlyList<string> Placings)> ThatPlace(CommandCall call, string scene)
    {
        foreach (string name in call.Scenes.Names())
        {
            if (call.Values.Text(FileOf(call, name)) is { } text && RecordReferences.MayHave(text, [SceneNames.Plain(scene)]))
            {
                var tree = Of(call, name);
                string[] placings = [.. (tree.Read()?.All ?? []).Where(entity => entity.PlacedScene == scene).Select(entity => entity.Path)];
                if (placings.Length > 0)
                {
                    yield return (tree, placings);
                }
            }
        }
    }

    /// <summary>The schema is only looked at once something may name an entity, which it rarely does.</summary>
    private static SceneTexts TextsOf(RecordFolder records)
    {
        var schemas = new Lazy<ComponentSchemas>(() =>
        {
            var read = new ComponentSchemas(records);
            read.Refresh();
            return read;
        });
        return new SceneTexts(component => schemas.Value.Of(component)?.Fields);
    }

    /// <summary>The scene as it reads now, with what this command has changed so far.</summary>
    public Scene? Read() => Read(values, File)?.Scene;

    /// <summary>What's wrong in the scene's own file, as far as its reader can tell.</summary>
    public IReadOnlyList<SceneProblem> Problems => Read(values, File)?.Problems ?? [];

    /// <summary>The scene as it reads now with all it places, or null when it can't be read.</summary>
    public WholeScene? Whole() => Placed(Name);

    /// <summary>The path of every entity that a value in the scene can name, those inside the scenes it places too.</summary>
    public HashSet<string> Paths() =>
        [.. (Whole()?.Scene.All ?? []).Select(entity => WholeScene.PathOf(entity.Path))];

    /// <summary>The names of the values that say an entity's path, or the path of one under it.</summary>
    public IReadOnlyList<string> Naming(string entity) => Texts.Naming(Read(), entity);

    /// <summary>The scene that an entity places, or null when it places none. An entity that isn't there is refused.</summary>
    public string? PlacedBy(string entity) => PlacedBy(At(entity));

    /// <summary>
    /// The keys that lead to the entity at a path from what holds the entity its first name is of. Whether it's there isn't
    /// looked at.
    /// </summary>
    public static IEnumerable<string> KeysTo(string path) => path.Split(ScenePath.Separator).SelectMany((name, i) => i == 0 ? [name] : new[] { SceneReader.ChildrenKey, name });

    private static SceneReading? Read(RecordedValues values, string file) => values.Get(file, []) is { } text ? SceneReader.Read(text) : null;

    /// <summary>What's wrong with how a scene that isn't in a file yet would place others.</summary>
    public IReadOnlyList<PlacingProblem> Placing(Scene scene) => new WholeScene(Name, scene, find).Problems;

    /// <summary>
    /// Refuses a component with a path before its name, such as <c>flame/pointLight</c>, unless that leads to an entity
    /// inside the scene that this one places.
    /// </summary>
    public void CheckInside(string entity, string component)
    {
        if (ScenePath.ParentOf(component) is not { } inside)
        {
            return;
        }

        if (PlacedBy(At(entity)) is not { } placed)
        {
            throw new CommandRefused($"{Name}: {entity} places no scene, so there's no {inside} in it to change. An entity of {Name} itself is named by its path.");
        }

        if (Placed(placed) is { } whole && whole.FindInside(inside) is null)
        {
            string there = whole.Inside.Count == 0 ? "nothing" : Wording.Sorted(whole.Inside.Select(one => one.Name));
            throw new CommandRefused($"{Name}: {entity} places {placed}, which has no entity {inside}. From {entity} on it has {there}.");
        }
    }

    /// <summary>Whether the scene that an entity places has an entity at this path from it.</summary>
    public bool HasInside(string entity, string inside) => PlacedBy(At(entity)) is { } placed && Placed(placed)?.FindInside(inside) is not null;

    /// <summary>
    /// Takes an entity or a component out of the scene that an entity places, by writing null for it there. When both have the
    /// path it's the entity, as the game takes it. It says which it was, and which changes to it were taken out of
    /// the file.
    /// </summary>
    public (bool IsEntity, IReadOnlyList<string> Dropped) TakeOut(string entity, string path)
    {
        string[] at = At(entity);
        string[] names = Names(path);
        if (PlacedBy(at) is not { } placed)
        {
            throw new CommandRefused($"{Name}: {entity} places no scene, so there's nothing to take out of it. scene remove removes an entity of {Name} itself, and scene unset a component.");
        }

        string[] keys = [.. JsonValues.Keys(values.Get(File, at))];
        if (keys.FirstOrDefault(key => ScenePath.IsWithin(path, key) && values.Get(File, [.. at, key]) == "null") is { } already)
        {
            throw new CommandRefused($"{Name}: {already} is taken out of {entity} already.");
        }

        if (Placed(placed) is not { } whole)
        {
            throw new CommandRefused($"{Name}: {entity} places {placed}, which can't be read, so there's no telling what's in it.");
        }

        bool isEntity = whole.FindInside(path) is not null;
        var holder = ScenePath.ParentOf(path) is { } inside ? whole.FindInside(inside) : whole.Scene.Entities is [var top] ? top : null;
        if (!isEntity && holder?.Has(names[^1]) != true)
        {
            string written = keys.Contains(path) && !SceneReader.IsOwnKey(path) ? $" It's only written here, and scene unset removes it." : "";
            throw new CommandRefused($"{Name}: {entity} places {placed}, which has no entity or component {path}.{written}");
        }

        string[] dropped = isEntity ? [.. keys.Where(key => ScenePath.IsUnder(key, path))] : [];
        foreach (string key in dropped)
        {
            values.Remove(File, [.. at, key], above: true);
        }

        values.Set(File, [.. at, path], "null", [path, SceneReader.ChildrenKey]);
        return (isEntity, keys.Contains(path) ? [path, .. dropped] : dropped);
    }

    /// <summary>The scene that the entity at these keys places, or null when it places none.</summary>
    private string? PlacedBy(string[] at) =>
        JsonValues.TextOf(values.Get(File, [.. at, SceneReader.SceneKey]))
        ?? (JsonValues.TextOf(values.Get(File, [.. at, SceneReader.PrefabKey])) is { } prefab ? SceneNames.Prefab(prefab) : null);

    /// <summary>
    /// Refuses to have anything but one entity at the top of a prefab, as the entity that places it is that one.
    /// </summary>
    private void CheckOneTop(string entity)
    {
        if (SceneNames.IsPrefab(Name) && ScenePath.ParentOf(entity) is null && Read()?.Entities is [var top, ..])
        {
            throw new CommandRefused($"{Name} is a prefab, which has one entity at its top, and that's {top.Path}. Put {entity} under it, as {ScenePath.Join(top.Path, entity)}.");
        }
    }

    /// <summary>A scene of the project with all it places, or null for one that can't be read.</summary>
    private WholeScene? Placed(string scene) => find(scene)?.Scene is { } read ? new WholeScene(scene, read, find) : null;

    /// <summary>Where the file has an entity: <c>door/handle</c> is at entities, door, children, handle. One that isn't there is refused.</summary>
    public string[] At(string entity)
    {
        List<string> at = [SceneReader.EntitiesKey];
        string parent = "";
        foreach (string name in Names(entity))
        {
            if (parent.Length > 0)
            {
                at.Add(SceneReader.ChildrenKey);
            }

            var siblings = JsonValues.Keys(values.Get(File, at));
            if (!siblings.Contains(name))
            {
                throw NoEntity(entity, parent, parent.Length > 0 ? PlacedBy([.. at[..^1]]) : null, siblings);
            }

            at.Add(name);
            parent = ScenePath.Join(parent, name);
        }

        return [.. at];
    }

    /// <summary>
    /// The scene's own entity that a path is of, or that brings what the path leads to, such as <c>torch-left</c> for
    /// <c>torch-left/flame</c>, and the way on from there or null. A path that leads nowhere is refused.
    /// </summary>
    public (string Entity, string? Inside) Reach(string path)
    {
        var scene = Read();
        if (scene?.Find(path) is null)
        {
            for (string? above = ScenePath.ParentOf(path); above is not null; above = ScenePath.ParentOf(above))
            {
                string inside = path[(above.Length + 1)..];
                if (scene?.Find(above) is { PlacedScene: not null } && HasInside(above, inside))
                {
                    return (above, inside);
                }
            }

            At(path);
        }

        return (path, null);
    }

    /// <summary>The refusal for an entity that isn't there.</summary>
    /// <param name="parent">How far its path does lead, or nothing when it's not at the top either.</param>
    /// <param name="placed">The scene that the parent places, or null when it places none.</param>
    /// <param name="siblings">What there is under the parent.</param>
    private CommandRefused NoEntity(string entity, string parent, string? placed, IReadOnlyList<string> siblings)
    {
        if (placed is null)
        {
            string has = siblings.Count == 0 ? "nothing" : Wording.Sorted(siblings);
            return new CommandRefused($"{Name} has no entity {entity}. {(parent.Length == 0 ? "At its top" : $"Under {parent}")} it has {has}.");
        }

        // What shows under an entity that places a scene is that scene's, and is changed in its file. The entity here stands
        // for the one at the top of a scene that has only that one.
        string inside = entity[(parent.Length + 1)..];
        string there = find(placed)?.Scene is { Entities: [var top] } ? ScenePath.Join(top.Path, inside) : inside;
        string here = Placed(placed)?.FindInside(inside) is null ? "" : $" To change it only here, write {inside}/ before its component on {parent}, such as {inside}/{SceneTransform.Component}.";
        return new CommandRefused($"{Name} has no entity {entity}. {parent} places the {SceneNames.WordFor(placed)} {placed}, so what's under it is in that {SceneNames.WordFor(placed)}. Name it there: {placed} {there}.{here}");
    }

    /// <summary>
    /// Adds an entity at a path, among its siblings by name. Its parent has to be there, and nothing by its name. The
    /// entities that are there stay in the order the file has them in.
    /// </summary>
    /// <param name="json">The entity's object.</param>
    /// <param name="notes">The comments that go with it.</param>
    public void Add(string entity, string json, JsonNotes? notes = null)
    {
        string name = Names(entity)[^1];
        CheckOneTop(entity);
        string[] holder = ScenePath.ParentOf(entity) is { } parent ? [.. At(parent), SceneReader.ChildrenKey] : [SceneReader.EntitiesKey];
        CheckFree(holder, entity, name);
        var after = JsonValues.Keys(values.Get(File, holder)).Where(sibling => EntityNames.Compare(sibling, name) > 0);
        values.Set(File, [.. holder, name], json, [name, .. after], notes);
    }

    /// <summary>
    /// Takes an entity out with everything under it and the comments written for it. A parent left with no children has
    /// no place for them left either.
    /// </summary>
    public void Remove(string entity)
    {
        string[] at = At(entity);
        bool alone = at[^2] == SceneReader.ChildrenKey && at.Length > 2 && JsonValues.Keys(values.Get(File, at[..^1])).Count == 1;
        values.Remove(File, alone ? at[..^1] : at, above: true);
    }

    /// <summary>Calls an entity something else, and gives its new path. It stays where it is in the file.</summary>
    public string Rename(string entity, string name)
    {
        string[] at = At(entity);
        string path = ScenePath.Join(ScenePath.ParentOf(entity) ?? "", name);
        if (name.Length == 0 || name.Contains(ScenePath.Separator))
        {
            throw new CommandRefused(name.Length == 0
                ? "An entity needs a name."
                : $"{name} can't be a name, as a slash goes between the names in a path. scene move puts an entity under another one.");
        }

        CheckFree(at[..^1], path, name);
        values.Rename(File, at, name);
        return path;
    }

    /// <summary>Takes an entity from where it is, with everything under it and its comments, to another path.</summary>
    public void Move(string entity, string to)
    {
        string[] at = At(entity);
        string json = values.Get(File, at)!;
        var notes = values.Notes(File, at);
        Remove(entity);
        Add(to, json, notes);
    }

    /// <summary>
    /// Adds an entity at a path with everything another one has and what's under that. What in it names the other one,
    /// or something under it, names the same thing in the copy. The comments round the other one stay its own.
    /// </summary>
    public void Copy(string entity, string to)
    {
        Add(to, values.Get(File, At(entity))!);
        ChangeTexts(new EntityMove(Name, entity, to).Moved, to);
    }

    /// <summary>
    /// Every value of the scene's components with the texts in it changed, as <see cref="JsonText.ChangeTexts"/> does.
    /// It gives the names of the ones that were, such as <c>lever opens</c>.
    /// </summary>
    /// <param name="within">The entity to change them in, with what's under it. Without one, it's every entity.</param>
    public IReadOnlyList<string> ChangeTexts(Func<string, string?> change, string? within = null)
    {
        SceneText[] wanted =
        [
            .. Texts.In(Read(), text => change(text) is not null)
                .Where(value => within is null || ScenePath.IsWithin(value.Entity, within)),
        ];
        foreach (var value in wanted)
        {
            string[] at = [.. At(value.Entity), .. value.Keys];
            values.Set(File, at, JsonText.ChangeTexts(values.Get(File, at)!, change));
        }

        return [.. wanted.Select(value => value.Name)];
    }

    /// <summary>
    /// Follows an entity of a placed scene to another path there: the keys of the entity that places the scene which change
    /// it or something under it, such as <c>flame/pointLight</c>, or take it out, are written with the new path. It gives the names of the
    /// ones that were, such as <c>torch-left flame/pointLight</c>.
    /// </summary>
    /// <param name="placing">The entity of this scene that places the other.</param>
    /// <param name="from">The path it had, counted from the placing entity.</param>
    /// <param name="to">The path it has.</param>
    public IReadOnlyList<string> RenameInside(string placing, string from, string to)
    {
        string[] at = At(placing);
        var changed = new List<string>();
        foreach (string key in JsonValues.Keys(values.Get(File, at)))
        {
            // A key is the path of what it changes with a component after it, or when it's null, of an entity it takes out.
            if (ScenePath.IsUnder(key, from) || (key == from && values.Get(File, [.. at, key]) == "null"))
            {
                values.Rename(File, [.. at, key], to + key[from.Length..]);
                changed.Add($"{placing} {key}");
            }
        }

        return changed;
    }

    /// <summary>The names in an entity's path. One with an empty name in it is refused.</summary>
    private static string[] Names(string entity)
    {
        string[] names = entity.Split(ScenePath.Separator);
        return names.Contains("")
            ? throw new CommandRefused($"{CommandArguments.Written(entity)} isn't an entity's path, which is names with a slash between them, such as door/handle.")
            : names;
    }

    private void CheckFree(string[] holder, string entity, string name)
    {
        if (JsonValues.Keys(values.Get(File, holder)).Contains(name))
        {
            throw new CommandRefused($"{Name} has an entity {entity} already. Give this one another name.");
        }

        // What's added beside a placed scene goes in among what's in that.
        if (ScenePath.ParentOf(entity) is { } parent
            && PlacedBy(holder[..^1]) is { } placed
            && Placed(placed) is { } whole
            && whole.Inside.Any(inside => inside.Name == name))
        {
            throw new CommandRefused($"{Name}: {parent} places {placed}, which has an entity {name} there already. Give this one another name.");
        }
    }
}
