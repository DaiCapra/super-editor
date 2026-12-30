using System.Text.Json;

namespace SuperEditor.Scenes;

/// <summary>
/// A placed scene that couldn't be laid out: the entity that places it, and whether that's because the scene is already
/// being laid out round it. When it isn't, no such scene could be read.
/// </summary>
/// <param name="Way">
/// The way to the entity through the files: its path, and for one in a placed scene the way to the entity that places
/// that, two slashes and its path in its own file, such as <c>torch-left//flame</c>.
/// </param>
/// <param name="Owner">The path of the open scene's entity that it's in, or that it is.</param>
public sealed record Unplaced(string Way, string Owner, SceneEntity Entity, bool Loops);

/// <summary>A mistake in how a scene's file places another scene, and the scene whose file it's in, by name.</summary>
public sealed record PlacingProblem(string Scene, SceneProblem Problem);

/// <summary>
/// A scene with every scene it places laid in it, the way the game builds it:
/// <list type="bullet">
/// <item>An entity that places a scene with one entity at its top takes that one's place. It has everything that one
/// has, with what's written for itself over it.</item>
/// <item>One that places a scene with several at its top holds them all.</item>
/// <item>A component with a path before its name, such as <c>flame/pointLight</c>, changes an entity inside, in this
/// copy of the scene only.</item>
/// <item>A path that's set to null takes the entity it leads to out of this copy, with everything under that, or the
/// component when no entity has that path.</item>
/// <item>The children written beside <c>scene</c> are added to what's under it, and can't have a name that's there.</item>
/// </list>
/// </summary>
public sealed class WholeScene
{
    /// <summary>What's between the key of an entity that places a scene and the path of one inside that.</summary>
    private const string InnerSeparator = "//";

    private readonly Func<string, SceneReading?> _find;
    private readonly HashSet<string> _open;
    private readonly List<Unplaced> _unplaced = [];
    private readonly List<PlacingProblem> _problems = [];
    private readonly HashSet<string> _missing = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlyDictionary<string, JsonElement>> _given = new(StringComparer.Ordinal);

    /// <summary>What a component written with a path, such as <c>flame/pointLight</c>, goes over, by the entity that writes it.</summary>
    private readonly Dictionary<(string Key, string Component), JsonElement> _under = [];

    /// <summary>The components written with a path that go over nothing, as the entity inside has none of that name.</summary>
    private readonly HashSet<(string Key, string Component)> _overNothing = [];

    /// <summary>The entities the scene's own file takes out of the scenes it places, by the key of the one each was under.</summary>
    private readonly Dictionary<string, List<SceneEntity>> _takenOut = new(StringComparer.Ordinal);

    /// <summary>The scene's own name.</summary>
    private readonly string _name;

    /// <summary>How many things have gone wrong so far, those in the files that were read too.</summary>
    private int _wrong;

    /// <param name="name">The scene's own name, so placing it in itself counts as that.</param>
    /// <param name="scene">What its file holds.</param>
    /// <param name="find">What a placed scene's file holds, by the scene's name, or null when there's none.</param>
    public WholeScene(string name, Scene scene, Func<string, SceneReading?> find)
    {
        _find = find;
        _name = name;
        _open = new HashSet<string>(StringComparer.Ordinal) { name };
        Scene = new Scene([.. scene.Entities.Select(entity => Lay(entity, name, entity.Path, $"{ScenePath.Separator}", "").Done())]);

        // A scene that's placed twice has its mistakes twice.
        Problems = [.. _problems.Distinct()];
    }

    /// <summary>
    /// The scene with everything in it. An entity's path is its key among all of it: the path its own scene has it by, and
    /// for one inside a placed scene, the placing entity's key, two slashes and its path from there, such as
    /// <c>torch-left//flame</c>. One still says it places a scene when it holds what's in that, or when it
    /// <see cref="IsMissing"/>, and not when it took the place of the one entity at its top.
    /// </summary>
    public Scene Scene { get; }

    /// <summary>Each placed scene that couldn't be laid out.</summary>
    public IReadOnlyList<Unplaced> Unplaced => _unplaced;

    /// <summary>What's wrong with how the scene, and those placed in it, place others. Each mistake is there once.</summary>
    public IReadOnlyList<PlacingProblem> Problems { get; }

    /// <summary>Whether the entity with this key places a scene that couldn't be laid out.</summary>
    public bool IsMissing(string key) => _missing.Contains(key);

    /// <summary>The components that an entity has from the scene it places, before what's written for itself, by its key.</summary>
    public IReadOnlyDictionary<string, JsonElement> Given(string key) => _given.GetValueOrDefault(key) ?? SceneEntity.NoComponents;

    /// <summary>
    /// What an entity's component goes over, by the key of that entity and the name its file has for the component: the one
    /// from the scene it places, which for <c>flame/pointLight</c> is that of an entity inside. Null when it's over nothing.
    /// </summary>
    public JsonElement? Under(string key, string component) =>
        ScenePath.ParentOf(component) is null
            ? Given(key).TryGetValue(component, out var given) ? given : null
            : _under.TryGetValue((key, component), out var under) ? under
            : !_overNothing.Contains((key, component)) && KeyOf(key, ScenePath.ParentOf(component)!) is { } inside
                && Scene.Find(inside)!.Components.TryGetValue(ScenePath.NameOf(component), out var unwritten) ? unwritten
            : null;

    /// <summary>The key of the entity that's inside what one of the scene's own places, by its path from that one, or null when there's none.</summary>
    public string? KeyOf(string owner, string inside) =>
        Scene.All.FirstOrDefault(entity => OwnerOf(entity.Path) == owner && PathInside(entity.Path) == inside)?.Path;

    /// <summary>
    /// The key of the entity with this path, which for one inside a placed scene is that of the entity that places it with
    /// the way on from there, such as <c>torch-left/flame</c>. A key is taken as it is. Null when there's no such entity.
    /// </summary>
    public string? KeyAt(string path)
    {
        if (Scene.Find(path) is not null)
        {
            return path;
        }

        for (string? above = ScenePath.ParentOf(path); above is not null; above = ScenePath.ParentOf(above))
        {
            if (Scene.Find(above) is not null)
            {
                string owner = OwnerOf(above);
                return KeyOf(owner, path[(owner.Length + 1)..]);
            }
        }

        return null;
    }

    /// <summary>The path of the entity with this key as a person and a command write it, such as <c>torch-left/flame</c>.</summary>
    public static string PathOf(string key) => PathInside(key) is { } inside ? ScenePath.Join(OwnerOf(key), inside) : key;

    /// <summary>The path of the scene's own entity that the one with this key is in, or that it is.</summary>
    public static string OwnerOf(string key) => key.IndexOf(InnerSeparator, StringComparison.Ordinal) is >= 0 and var inside ? key[..inside] : key;

    /// <summary>
    /// The path that an entity inside a placed scene has from the scene's own entity that it's in, such as <c>flame</c>, or
    /// null for one of the scene's own.
    /// </summary>
    public static string? PathInside(string key) =>
        OwnerOf(key) is { } owner && owner != key ? key[(owner.Length + InnerSeparator.Length)..].Replace(InnerSeparator, $"{ScenePath.Separator}", StringComparison.Ordinal) : null;

    /// <summary>
    /// The entities that the scene's own file takes out from under the one with this key, each with the key it would have.
    /// What a placed scene's file takes out isn't among them, as that isn't put back from here.
    /// </summary>
    public IReadOnlyList<SceneEntity> TakenOut(string key) => _takenOut.GetValueOrDefault(key) ?? [];

    /// <summary>Everything inside the scene that one of the scene's own entities places, by its path from that entity.</summary>
    public IEnumerable<(string Path, SceneEntity Entity)> AllInside(string owner) =>
        Scene.All.Where(entity => entity.Path.StartsWith(owner + InnerSeparator, StringComparison.Ordinal)).Select(entity => (PathInside(entity.Path)!, entity));

    /// <summary>What's straight under an entity that places this scene.</summary>
    public IReadOnlyList<SceneEntity> Inside => Scene.Entities is [var top] ? top.Children : Scene.Entities;

    /// <summary>The entity that's known by a path, such as <c>flame</c>, from an entity that places this scene, or null when none is.</summary>
    public SceneEntity? FindInside(string path) => Down(path, Inside, entity => entity.Name, entity => entity.Children);

    /// <summary>An entity as it is with all it places, and everything under it.</summary>
    /// <param name="file">The scene whose file it's in, by name.</param>
    /// <param name="key">Its key, which starts those of the entities under it.</param>
    /// <param name="separator">What's between its key and the names of its children.</param>
    /// <param name="way">What the ways to the entities of its file start with.</param>
    private Laid Lay(SceneEntity entity, string file, string key, string separator, string way)
    {
        var laid = Place(entity, key, way);
        foreach (var (component, value) in entity.Components)
        {
            Change(laid, entity, file, component, value);
        }

        Laid[] inside = [.. laid.Children];
        foreach (var child in entity.Children)
        {
            string childKey = key + separator + child.Name;
            if (inside.FirstOrDefault(placed => placed.Name == child.Name) is { } there)
            {
                Problem(file, child.Line, child.Path, $"\"{child.Name}\" is in {entity.PlacedScene} already. To change it here, write its path before the component, as in \"{child.Name}/{SceneTransform.Component}\".");
                if (there.Key == childKey)
                {
                    continue;
                }
            }

            laid.Children.Add(Lay(child, file, childKey, $"{ScenePath.Separator}", way));
        }

        return laid;
    }

    /// <summary>An entity as it is before what's written for itself: with the scene it places, if it does.</summary>
    private Laid Place(SceneEntity entity, string key, string way)
    {
        if (entity.PlacedScene is not { } placed)
        {
            return new Laid(entity, key);
        }

        bool loops = !_open.Add(placed);
        var reading = loops ? null : _find(placed);
        Laid laid;
        int wrong = _wrong;
        _wrong += reading?.Problems.Count ?? 0;
        if (reading?.Scene is not { } scene)
        {
            _wrong++;
            _unplaced.Add(new Unplaced(way + entity.Path, OwnerOf(key), entity, loops));
            _missing.Add(key);
            laid = new Laid(entity, key);
        }
        else
        {
            string inside = way + entity.Path + InnerSeparator;
            if (scene.Entities is [var top])
            {
                laid = Lay(top, placed, key, InnerSeparator, inside).As(entity);
                _given[key] = new Dictionary<string, JsonElement>(laid.Components, StringComparer.Ordinal);
            }
            else
            {
                laid = new Laid(entity, key);
                laid.Children.AddRange(scene.Entities.Select(one => Lay(one, placed, key + InnerSeparator + one.Name, $"{ScenePath.Separator}", inside)));
            }
        }

        if (!loops)
        {
            _open.Remove(placed);
        }

        laid.Unsure = _wrong > wrong;
        return laid;
    }

    /// <summary>
    /// Does what a component of an entity says to it, or to one inside the scene it places: writes the component over what's
    /// there, or takes out what a null is for.
    /// </summary>
    private void Change(Laid laid, SceneEntity entity, string file, string component, JsonElement value)
    {
        string? inside = ScenePath.ParentOf(component);
        var changed = inside is null ? laid : Down(inside, laid.Children, one => one.Name, one => one.Children);
        if (entity.PlacedScene is not null && value.ValueKind == JsonValueKind.Null)
        {
            TakeOut(laid, changed, entity, file, component);
        }
        else
        {
            Write(laid, changed, entity, file, component, value);
        }
    }

    /// <summary>Takes the entity or the component that a null is for out of <paramref name="holder"/>, which is null when no entity has its path.</summary>
    private void TakeOut(Laid laid, Laid? holder, SceneEntity entity, string file, string component)
    {
        string name = ScenePath.NameOf(component);
        if (file == _name && holder?.Children.Find(child => child.Name == name) is { } gone)
        {
            if (!_takenOut.TryGetValue(holder.Key, out var from))
            {
                _takenOut[holder.Key] = from = [];
            }

            from.Add(gone.Done());
        }

        if (!(holder?.Children.RemoveAll(child => child.Name == name) > 0 || holder?.Components.Remove(name) == true || laid.Unsure))
        {
            Problem(file, entity.LineOf(component), entity.Path, $"\"{component}\" is null, which takes it out of {entity.PlacedScene}, and that has no entity or component there.");
        }
    }

    /// <summary>Writes a component over what <paramref name="changed"/> has, which is null when no entity has its path.</summary>
    private void Write(Laid laid, Laid? changed, SceneEntity entity, string file, string component, JsonElement value)
    {
        string name = ScenePath.NameOf(component);
        string? inside = ScenePath.ParentOf(component);
        string? wrong = inside is null ? null
            : entity.PlacedScene is not { } placed ? $"\"{component}\" changes \"{inside}\" in a placed scene, and this entity places none."
            : changed is null ? $"\"{component}\" changes \"{inside}\" in {placed}, which has no entity there."
            : SceneReader.IsOwnKey(name) ? $"\"{component}\" can't be changed from outside its scene. Only components can."
            : null;
        if (changed is not null && wrong is null)
        {
            bool over = changed.Components.TryGetValue(name, out var under);
            changed.Components[name] = over ? SceneComponent.Over(under, value) : value;
            if (over && inside is not null)
            {
                _under[(laid.Key, component)] = under;
            }
            else if (inside is not null)
            {
                _overNothing.Add((laid.Key, component));
            }
        }
        else if (changed is not null || !laid.Unsure)
        {
            // An entity that isn't there may only have been left out for what's wrong with its scene, which is said already.
            Problem(file, entity.LineOf(component), entity.Path, wrong!);
        }
    }

    private void Problem(string file, int line, string entity, string message)
    {
        _wrong++;
        _problems.Add(new PlacingProblem(file, new SceneProblem(line, message, entity)));
    }

    /// <summary>The entity that the names in a path lead to from these, or null when one of the names isn't there.</summary>
    private static T? Down<T>(string path, IReadOnlyList<T> from, Func<T, string> name, Func<T, IReadOnlyList<T>> under)
        where T : class
    {
        int slash = path.IndexOf(ScenePath.Separator);
        string first = slash < 0 ? path : path[..slash];
        var found = from.FirstOrDefault(one => name(one) == first);
        return found is null || slash < 0 ? found : Down(path[(slash + 1)..], under(found), name, under);
    }

    /// <summary>An entity while its scene is laid out, when what places the scene can still change it.</summary>
    private sealed class Laid(SceneEntity entity, string key)
    {
        private SceneEntity _entity = entity;

        /// <summary>The scene whose entities it holds, or that couldn't be laid out.</summary>
        private readonly string? _placed = entity.PlacedScene;

        public string Name => _entity.Name;

        public string Key => key;

        public Dictionary<string, JsonElement> Components { get; } = new(StringComparer.Ordinal);

        public List<Laid> Children { get; } = [];

        /// <summary>Whether something is wrong with the scene it places, so what's said to be in that may be left out.</summary>
        public bool Unsure { get; set; }

        /// <summary>The same with another entity in its place, which goes by its own name.</summary>
        public Laid As(SceneEntity placing)
        {
            _entity = placing;
            return this;
        }

        public SceneEntity Done() => new()
        {
            Name = Name,
            Path = key,
            Line = _entity.Line,
            Components = Components,
            PlacedScene = _placed,
            Children = [.. Children.Select(child => child.Done())],
        };
    }
}
