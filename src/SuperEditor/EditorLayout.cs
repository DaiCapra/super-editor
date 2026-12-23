using Super.Ui;

namespace SuperEditor;

/// <summary>
/// Where the window's parts are, in interface units from its top left corner. The scene view reads the mouse itself,
/// before the interface has laid anything out, so it works from the sizes here and not from the views.
/// </summary>
public static class EditorLayout
{
    public const float HierarchyWidth = 280f;

    public const float PropertiesWidth = 300f;

    /// <summary>How tall the log is while it shows, without the line above it.</summary>
    public const float LogHeight = 200f;

    /// <summary>How thick the line between two parts is, which is a <see cref="Divider"/>'s.</summary>
    public const float Line = 1f;

    /// <summary>
    /// The scene view's place in a window of this size: between the hierarchy and the properties, under the title bar,
    /// and over the status bar and the log when that shows.
    /// </summary>
    public static UiRect SceneView(float width, float height, bool logOpen = false)
    {
        const float left = HierarchyWidth + Line;
        const float right = PropertiesWidth + Line;
        const float top = TitleBar.Height + Line;
        float bottom = StatusBar.Height + Line + (logOpen ? LogHeight + Line : 0f);
        return new UiRect(left, top, MathF.Max(width - left - right, 0f), MathF.Max(height - top - bottom, 0f));
    }
}
