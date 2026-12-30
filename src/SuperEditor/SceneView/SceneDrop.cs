using Super.Ui;
using SuperEditor.Browser;
using SuperEditor.Hierarchy;

namespace SuperEditor.SceneView;

/// <summary>
/// Takes a prefab or a scene that's dragged from the files into the scene view, and puts it where the mouse lets go of it.
/// It's only over the picture while one is dragged, as the mouse is the scene's at any other time.
/// </summary>
/// <param name="files">What knows of the drag.</param>
/// <param name="edits">What puts it in the open scene.</param>
public sealed class SceneDrop(ContentBrowser files, HierarchyEdits edits, SceneViewport viewport)
{
    /// <summary>The id of what's over the picture during a drag.</summary>
    public const string DropId = "scene-drop";

    /// <summary>Whether something is dragged that can go in the open scene.</summary>
    public bool Waits => viewport.Sources.Live is null && files.Carried is { } carried && edits.CanPlace(carried);

    /// <summary>What's over the picture during a drag.</summary>
    internal UiView View(ThemeColors colors) => new Rectangle().Fill(default)
        .Frame(maxWidth: UiExtensions.Infinity, maxHeight: UiExtensions.Infinity)
        .Border(2f, colors.Primary)
        .DropTarget<CarriedFile>(Drop, edits.CanPlace)
        .Id(DropId);

    private void Drop(CarriedFile file)
    {
        files.Carry(null);
        edits.Place(file, parent: null, viewport.PointUnderMouse());
    }
}
