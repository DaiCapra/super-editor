namespace SuperEditor;

/// <summary>Which of the window's parts that can be put away are showing. The scene view gets the room of one that isn't.</summary>
public sealed class EditorPanels
{
    /// <summary>Whether the log shows along the bottom of the window.</summary>
    public bool LogOpen { get; private set; }

    public void ShowLog(bool open) => LogOpen = open;

    public void ToggleLog() => ShowLog(!LogOpen);
}
