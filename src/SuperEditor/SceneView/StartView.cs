using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>Where the scene view looks from as the editor starts, as its command line says, such as for a screenshot.</summary>
public static class StartView
{
    /// <summary>The component that makes an entity a camera of the game.</summary>
    private const string CameraComponent = "camera";

    /// <summary>
    /// Looks from a side at the whole scene, or through one of its own cameras, and says what's wrong with what was asked,
    /// or null when nothing is.
    /// </summary>
    /// <param name="view">The name of a view, such as <c>top</c>, or null for none.</param>
    /// <param name="camera">The path of an entity with a camera, such as <c>cameras/door</c>, or null for none.</param>
    public static string? Apply(SceneSession session, string? view, string? camera)
    {
        if (view is not null)
        {
            if (CameraViews.Named(view) is not { } side)
            {
                return $"There's no view {view}. The views are {string.Join(", ", CameraViews.Names)}.";
            }

            session.Camera.LookFrom(side);

            // Framed by the session, so that it's done again once the models are as big as they really are.
            session.FrameAll();
        }

        return camera is null ? null : LookThrough(session, camera);
    }

    private static string? LookThrough(SceneSession session, string path)
    {
        if (ScenePlacement.Find(session.Placed, path) is not { } entity)
        {
            return $"The scene {session.Name} has no entity {path}.{Cameras(session)}";
        }

        if (!entity.Components.TryGetValue(CameraComponent, out var component))
        {
            return $"{path} has no camera.{Cameras(session)}";
        }

        if (ComponentShapes.CameraOf(component, entity.World) is not { } seen)
        {
            return $"The camera of {path} doesn't say where it is and what it looks at.";
        }

        session.Camera.LookThrough(seen);
        return null;
    }

    private static string Cameras(SceneSession session)
    {
        string[] paths = [.. session.Placed.Where(entity => entity.Components.ContainsKey(CameraComponent)).Select(entity => entity.Key)];
        return paths.Length == 0 ? " The scene has no cameras." : $" Its cameras are {string.Join(", ", paths)}.";
    }
}
