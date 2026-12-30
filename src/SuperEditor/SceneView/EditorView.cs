using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>The scene and the camera of a session, for the commands that select and look.</summary>
/// <param name="show">
/// Has the window show the scene in place of whatever else it does, such as the records or the running game: a command that
/// names a scene and its entities means those in the file.
/// </param>
/// <param name="look">
/// Has the window show the scene view, whatever that's of. The camera is the same one for the scene and the running game, so
/// a command that only moves it leaves the game in view.
/// </param>
public sealed class EditorView(SceneSession session, Action? show = null, Action? look = null) : IEditorView
{
    public void Select(string scene, IReadOnlyList<string> entities)
    {
        Open(scene);
        session.SelectSeveral(entities, reveal: true);
    }

    public bool Frame(string scene, IReadOnlyList<string> entities)
    {
        Open(scene);
        if (ScenePlacement.Bounds(session.Placed, placed => entities.Any(entity => ScenePath.IsWithin(WholeScene.PathOf(placed.Key), entity))) is not { } bounds)
        {
            return false;
        }

        session.Camera.Frame(bounds.Center, bounds.Radius);
        return true;
    }

    public void LookFrom(CameraView view)
    {
        look?.Invoke();
        session.Camera.LookFrom(view);
    }

    public void Place(Vector3 position, Vector3 target)
    {
        look?.Invoke();
        session.Camera.Place(position, target);
    }

    /// <summary>Opens a scene unless it's open already, with what's in its files now.</summary>
    private void Open(string scene)
    {
        show?.Invoke();
        if (session.Name != scene)
        {
            session.Open(scene);
        }
        else
        {
            session.Refresh();
        }
    }
}
