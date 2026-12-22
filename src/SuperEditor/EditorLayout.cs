using Super.Ui;

namespace SuperEditor;

/// <summary>
/// Where the window's parts are, in interface units from its top left corner. The scene view reads the mouse itself,
/// before the interface has laid anything out, so it works from the sizes here and not from the views.
/// </summary>
public static class EditorLayout
{
    public const float HierarchyWidth = 280f;

    /// <summary>How thick the line between two parts is, which is a <see cref="Divider"/>'s.</summary>
    public const float Line = 1f;

    /// <summary>
    /// The scene view's place in a window of this size: all of it right of the hierarchy, under the title bar and over
    /// the status bar.
    /// </summary>
    public static UiRect SceneView(float width, float height)
    {
        const float left = HierarchyWidth + Line;
        const float top = TitleBar.Height + Line;
        const float bottom = StatusBar.Height + Line;
        return new UiRect(left, top, MathF.Max(width - left, 0f), MathF.Max(height - top - bottom, 0f));
    }
}
