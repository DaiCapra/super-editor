using Super.Ui;
using SuperEditor.Docking;
using SuperEditor.SceneView;

namespace SuperEditor.Tests;

/// <summary>Where things are before anyone has moved a panel, worked out by hand.</summary>
internal static class UsualLayout
{
    /// <summary>How much of a group its tabs take, with the line under them.</summary>
    public const float Tabs = DockPlace.HeaderHeight + EditorLayout.Line;

    /// <summary>The scene view in a window of this size: between the hierarchy and the properties, and over the log or the problems when they show. The tabs of the open scenes are over it.</summary>
    public static UiRect SceneView(float width, float height, bool bottomOpen = false)
    {
        const float left = EditorLayout.HierarchyWidth + EditorLayout.Line;
        const float right = EditorLayout.PropertiesWidth + EditorLayout.Line;
        const float top = TitleBar.Height + EditorLayout.Line + Tabs + SceneTabs.Height;
        float bottom = StatusBar.Height + EditorLayout.Line + (bottomOpen ? EditorLayout.LogHeight + EditorLayout.Line : 0f);
        return new UiRect(left, top, width - left - right, height - top - bottom);
    }
}
