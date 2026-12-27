using Super.Ui;

namespace SuperEditor;

/// <summary>
/// How big the window's parts are to start with, in interface units, and the room they have. The scene view reads the
/// mouse itself, before the interface has laid anything out, so it works from the sizes and not from the views.
/// </summary>
public static class EditorLayout
{
    public const float HierarchyWidth = 280f;

    public const float PropertiesWidth = 300f;

    /// <summary>How tall the log and the problems are with their tabs, without the line above them.</summary>
    public const float LogHeight = 208f;

    /// <summary>How thick the line between two parts is, which is a <see cref="Divider"/>'s.</summary>
    public const float Line = 1f;

    /// <summary>The room the panels share in a window of this size: all that's between the title bar and the status bar.</summary>
    public static UiRect Room(float width, float height)
    {
        const float top = TitleBar.Height + Line;
        const float bottom = StatusBar.Height + Line;
        return new UiRect(0f, top, MathF.Max(width, 0f), MathF.Max(height - top - bottom, 0f));
    }
}
