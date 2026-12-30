using System.Text.Json;
using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>
/// A scene as its file has it: a tree of entities. An entity is known by its name, which none of its siblings share,
/// and by its path from the top, such as <c>door/handle</c>. See plans/scenes.md for the format.
/// </summary>
public sealed class Scene(IReadOnlyList<SceneEntity> entities)
{
    private readonly Dictionary<string, SceneEntity> _byPath = AllIn(entities).ToDictionary(entity => entity.Path, StringComparer.Ordinal);

    /// <summary>The entities at the top of the tree, in the file's order, which means nothing.</summary>
    public IReadOnlyList<SceneEntity> Entities { get; } = entities;

    /// <summary>The entities at every depth in the file's order, each before the ones under it.</summary>
    public IReadOnlyList<SceneEntity> All { get; } = [.. AllIn(entities)];

    /// <summary>The entity at a path, such as <c>door/handle</c>, or null when the scene has none there.</summary>
    public SceneEntity? Find(string path) => _byPath.GetValueOrDefault(path);

    private static IEnumerable<SceneEntity> AllIn(IReadOnlyList<SceneEntity> entities) =>
        entities.SelectMany(entity => AllIn(entity.Children).Prepend(entity));
}

/// <summary>One entity of a <see cref="Scene"/>: its components as the file writes them, and its children.</summary>
public sealed class SceneEntity
{
    internal const string ModelComponent = "model";

    internal static readonly IReadOnlyDictionary<string, JsonElement> NoComponents = new Dictionary<string, JsonElement>();

    /// <summary>Its name, which none of its siblings share.</summary>
    public required string Name { get; init; }

    /// <summary>Its name after its parents', with slashes between, such as <c>door/handle</c>.</summary>
    public required string Path { get; init; }

    /// <summary>The line of the file its name is on, from 1.</summary>
    public int Line { get; init; }

    /// <summary>
    /// Its components by name, such as <c>transform</c> and <c>model</c>, each as its JSON. In a scene's own file, one with
    /// a path before its name, such as <c>flame/pointLight</c>, is what the entity changes inside the scene it places.
    /// </summary>
    public IReadOnlyDictionary<string, JsonElement> Components { get; init; } = NoComponents;

    /// <summary>The line of each key in it, such as a component's name or <c>scene</c>, from 1.</summary>
    internal IReadOnlyDictionary<string, int> Lines { private get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// The scene or the prefab placed here, by its name in the editor, such as <c>rooms/hall</c> or
    /// <c>props/torch.prefab</c>, or null for an entity that places none.
    /// </summary>
    public string? PlacedScene { get; init; }

    /// <summary>The line of the file that says what's placed here.</summary>
    internal int PlacedLine => LineOf(SceneNames.WordFor(PlacedScene ?? ""));

    /// <summary>Its own children, in the file's order.</summary>
    public IReadOnlyList<SceneEntity> Children { get; init; } = [];

    /// <summary>Whether it has a <c>transform</c> component, without which it stands on its parent and can't be moved.</summary>
    public bool HasTransform => Has(SceneTransform.Component);

    /// <summary>Whether it has a <c>model</c> component.</summary>
    public bool HasModel => Has(ModelComponent);

    /// <summary>
    /// What its <c>model</c> component names, such as <c>models/door.glb</c>, or null when it has none. One that names no
    /// text is given as the file writes it.
    /// </summary>
    public string? Model => Components.TryGetValue(ModelComponent, out var model)
        ? JsonValues.TextOf(SceneComponent.ValueOf(model)) ?? model.GetRawText()
        : null;

    public bool Has(string component) => Components.ContainsKey(component);

    /// <summary>The line of the file one of its keys is on, or of its name when it has no such key.</summary>
    public int LineOf(string key) => Lines.GetValueOrDefault(key, Line);
}

/// <summary>The paths that name entities in a scene.</summary>
public static class ScenePath
{
    public const char Separator = '/';

    /// <summary>The path of a child with this name under a parent, which is empty at the top.</summary>
    public static string Join(string parent, string name) => parent.Length == 0 ? name : $"{parent}{Separator}{name}";

    /// <summary>The path of the entity's parent, or null for an entity at the top.</summary>
    public static string? ParentOf(string path) => path.LastIndexOf(Separator) is >= 0 and var slash ? path[..slash] : null;

    /// <summary>The last name in a path, of an entity or of a scene.</summary>
    public static string NameOf(string path) => path[(path.LastIndexOf(Separator) + 1)..];

    /// <summary>Whether a path is of an entity anywhere under the one at <paramref name="parent"/>, which itself isn't.</summary>
    public static bool IsUnder(string path, string parent) =>
        path.Length > parent.Length && path[parent.Length] == Separator && path.StartsWith(parent, StringComparison.Ordinal);

    /// <summary>Whether a path is of the entity at <paramref name="top"/> or of one under it.</summary>
    public static bool IsWithin(string path, string top) => path == top || IsUnder(path, top);
}
