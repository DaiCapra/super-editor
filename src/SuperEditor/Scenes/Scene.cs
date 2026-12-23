using System.Text.Json;

namespace SuperEditor.Scenes;

/// <summary>
/// A scene as its file has it: a tree of entities. An entity is known by its name, which none of its siblings share,
/// and by its path from the top, such as <c>door/handle</c>. See plans/scenes.md for the format.
/// </summary>
public sealed class Scene
{
    private readonly Dictionary<string, SceneEntity> _byPath = new(StringComparer.Ordinal);

    public Scene(IReadOnlyList<SceneEntity> entities)
    {
        Entities = entities;
        Index(entities);
    }

    /// <summary>The entities at the top of the tree, in the file's order, which means nothing.</summary>
    public IReadOnlyList<SceneEntity> Entities { get; }

    /// <summary>How many entities the scene has, at every depth.</summary>
    public int Count => _byPath.Count;

    /// <summary>The entity at a path, such as <c>door/handle</c>, or null when the scene has none there.</summary>
    public SceneEntity? Find(string path) => _byPath.GetValueOrDefault(path);

    private void Index(IReadOnlyList<SceneEntity> entities)
    {
        foreach (var entity in entities)
        {
            _byPath[entity.Path] = entity;
            Index(entity.Children);
        }
    }
}

/// <summary>One entity of a <see cref="Scene"/>: its components as the file writes them, and its children.</summary>
public sealed class SceneEntity
{
    private const string ModelComponent = "model";

    /// <summary>Its name, which none of its siblings share.</summary>
    public required string Name { get; init; }

    /// <summary>Its name after its parents', with slashes between, such as <c>door/handle</c>.</summary>
    public required string Path { get; init; }

    /// <summary>The line of the file its name is on, from 1.</summary>
    public int Line { get; init; }

    /// <summary>Its components by name, such as <c>transform</c> and <c>model</c>, each as its JSON.</summary>
    public IReadOnlyDictionary<string, JsonElement> Components { get; init; } = new Dictionary<string, JsonElement>();

    /// <summary>The scene placed here, such as <c>props/torch</c>, or null for an entity that places none.</summary>
    public string? PlacedScene { get; init; }

    /// <summary>Its own children, in the file's order.</summary>
    public IReadOnlyList<SceneEntity> Children { get; init; } = [];

    /// <summary>Whether it has a <c>transform</c> component, without which it stands on its parent and can't be moved.</summary>
    public bool HasTransform => Has(SceneTransform.Component);

    /// <summary>Whether it has a <c>model</c> component.</summary>
    public bool HasModel => Has(ModelComponent);

    /// <summary>What its <c>model</c> component names, such as <c>models/door.glb</c>, or null when it has none.</summary>
    public string? Model => Components.TryGetValue(ModelComponent, out var model) ? Named(model) : null;

    public bool Has(string component) => Components.ContainsKey(component);

    /// <summary>The text a value holds, or the value as the file writes it when it isn't a text that can be read.</summary>
    private static string Named(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.String)
        {
            return value.GetRawText();
        }

        try
        {
            return value.GetString()!;
        }
        catch (InvalidOperationException)
        {
            // An escape for half of a letter that needs two, with the other half missing.
            return value.GetRawText();
        }
    }
}

/// <summary>The paths that name entities in a scene.</summary>
public static class ScenePath
{
    public const char Separator = '/';

    /// <summary>The path of a child with this name under a parent, which is empty at the top.</summary>
    public static string Join(string parent, string name) => parent.Length == 0 ? name : $"{parent}{Separator}{name}";

    /// <summary>The path of the entity's parent, or null for an entity at the top.</summary>
    public static string? ParentOf(string path)
    {
        int slash = path.LastIndexOf(Separator);
        return slash < 0 ? null : path[..slash];
    }

    /// <summary>Whether a path is of an entity anywhere under the one at <paramref name="parent"/>, which itself isn't.</summary>
    public static bool IsUnder(string path, string parent) =>
        path.Length > parent.Length && path[parent.Length] == Separator && path.StartsWith(parent, StringComparison.Ordinal);
}
