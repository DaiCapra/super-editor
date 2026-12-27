using System.Numerics;

namespace SuperEditor.Scenes;

/// <summary>What the editor knows of a scene file's <c>camera</c> component: a camera of the game, counted from its entity.</summary>
public static class SceneCameraComponent
{
    public const string Name = "camera";
    public const string Position = "position";
    public const string Target = "target";

    /// <summary>
    /// The way a new camera looks, one unit long and counted from its entity. It's the way the scene view looks at the scene
    /// from the front, so an entity that isn't turned sees the scene from there.
    /// </summary>
    public static readonly Vector3 Ahead = -Vector3.UnitZ;

    /// <summary>How far ahead a new camera's target is.</summary>
    private const float Usual = 5f;

    /// <summary>
    /// A new camera's values, as JSON. Zeros for both would have it look at the point it's at, which is no way at all: a
    /// game then shows nothing.
    /// </summary>
    public static string Start { get; } = $$"""{ "{{Position}}": {{SceneTransform.Json(Vector3.Zero)}}, "{{Target}}": {{SceneTransform.Json(Ahead * Usual)}} }""";
}
