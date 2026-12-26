using System.Text.Json;
using SuperEditor.Files;
using SuperEditor.Scenes;

namespace SuperEditor.Properties;

/// <summary>A component that Super gives an entity by itself, as another one needs it.</summary>
/// <param name="Name">What a scene file calls it, such as <c>transform</c>.</param>
/// <param name="By">The component of the entity that needs it, such as <c>model</c>.</param>
/// <param name="Values">What it has in it then that its schema has no default for.</param>
public sealed record AddedComponent(string Name, string By, JsonElement Values)
{
    /// <summary>Whether a file that writes some of it has to write these values too.</summary>
    public bool HasValues => Values.GetPropertyCount() > 0;
}

/// <summary>
/// Which components Super adds by itself. The schema that a game writes for its scenes doesn't say, so this is a table of the
/// engine's own, from its <c>World/RequiredComponents.cs</c>. A test asks the engine whether it still does as this says.
/// <list type="bullet">
/// <item>What it adds for its own use, such as where an entity was at the last tick, is left out, as no file can write that.
/// So is what needs something but can't be in a file itself, such as a pose.</item>
/// <item>What a game asks for with <c>world.Require</c> isn't known here.</item>
/// </list>
/// </summary>
public static class AddedComponents
{
    private static readonly JsonElement Nothing = JsonFiles.Parse("{}");

    private static readonly AddedComponent[] All =
    [
        new(SceneTransform.Component, SceneEntity.ModelComponent, Nothing),
        new(SceneTransform.Component, "animated", Nothing),
        new("camera", "onRig", JsonFiles.Parse("""{ "position": [0, 5, 8], "target": [0, 0, 0] }""")),
    ];

    /// <summary>What Super adds to an entity that has these components, each once.</summary>
    public static IReadOnlyList<AddedComponent> To(IReadOnlySet<string> components) =>
        [.. All.Where(added => components.Contains(added.By) && !components.Contains(added.Name)).DistinctBy(added => added.Name)];
}
