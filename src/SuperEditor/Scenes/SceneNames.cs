using SuperEditor.Files;

namespace SuperEditor.Scenes;

/// <summary>
/// What scenes and prefabs are called in the editor. A prefab is read, shown and edited as a scene is, so it's a scene
/// with <c>.prefab</c> after its name, such as <c>props/torch.prefab</c>. That keeps it apart from a scene that's called
/// the same, and says what it is wherever its name is.
/// </summary>
public static class SceneNames
{
    internal const string PrefabExtension = ".prefab";

    /// <summary>Whether a name is a prefab's: a thing to place, which a game never goes to.</summary>
    public static bool IsPrefab(string name) => name.EndsWith(PrefabExtension, StringComparison.Ordinal);

    /// <summary>What the prefab is called here that files and code call this. It may be written as it's called here already.</summary>
    public static string Prefab(string plain) => IsPrefab(plain) ? plain : plain + PrefabExtension;

    /// <summary>What files and code call it, such as <c>props/torch</c>.</summary>
    public static string Plain(string name) => IsPrefab(name) ? name[..^PrefabExtension.Length] : name;

    /// <summary>The word for what it is, which is also the key that places one in a file.</summary>
    public static string WordFor(string name) => IsPrefab(name) ? SceneReader.PrefabKey : SceneReader.SceneKey;

    /// <summary>The key and the value that place it, as a file has them.</summary>
    internal static string Placing(string name) => $"\"{WordFor(name)}\": {JsonValues.Text(Plain(name))}";

    /// <summary>Whether an entity places a scene that's no prefab, which a prefab can't have in it.</summary>
    internal static bool PlacesScene(SceneEntity entity) => entity.PlacedScene is { } placed && !IsPrefab(placed);

    /// <summary>What's wrong with a prefab as a whole, which no other scene has to keep to.</summary>
    internal static IEnumerable<SceneProblem> Problems(string name, Scene scene)
    {
        if (!IsPrefab(name))
        {
            yield break;
        }

        if (scene.Entities.Count != 1)
        {
            yield return scene.Entities is [_, var second, ..]
                ? new SceneProblem(second.Line, $"A prefab has one entity at its top, and this one has {scene.Entities.Count}. Put them under one, as its children.", second.Path)
                : new SceneProblem(1, "This prefab has no entity, and it needs one at its top.");
        }

        foreach (var entity in scene.All.Where(PlacesScene))
        {
            yield return new SceneProblem(entity.PlacedLine, $"\"{entity.Name}\" places the scene {entity.PlacedScene}, and a prefab can only place prefabs.", entity.Path);
        }
    }
}
