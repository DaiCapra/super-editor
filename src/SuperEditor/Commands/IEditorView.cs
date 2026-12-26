using System.Numerics;
using SuperEditor.SceneView;

namespace SuperEditor.Commands;

/// <summary>
/// What the window of an open editor shows, for a command that changes that and nothing in a file. Where there's no window
/// there's none of these.
/// </summary>
public interface IEditorView
{
    /// <summary>Shows a scene of the project and selects these entities in it, the last of them as the one picked last.</summary>
    void Select(string scene, IReadOnlyList<string> entities);

    /// <summary>
    /// Shows a scene and points the camera at these entities with everything under them, whatever is selected. It's false,
    /// and the camera stays, when nothing of them has a place.
    /// </summary>
    bool Frame(string scene, IReadOnlyList<string> entities);

    /// <summary>Looks at what the camera looks at now from another side.</summary>
    void LookFrom(CameraView view);

    /// <summary>Puts the camera at a point of the world, looking at another one.</summary>
    void Place(Vector3 position, Vector3 target);
}
