namespace SuperEditor;

/// <summary>Which of the window's parts that can be put away are showing. The scene view gets the room of one that isn't.</summary>
public sealed class EditorPanels
{
    /// <summary>Whether the log shows along the bottom of the window.</summary>
    public bool LogOpen { get; private set; }

    /// <summary>Whether the problems show there. They and the log share the place, so only one does.</summary>
    public bool ProblemsOpen { get; private set; }

    /// <summary>Whether anything shows along the bottom.</summary>
    public bool BottomOpen => LogOpen || ProblemsOpen;

    public void ShowLog(bool open)
    {
        LogOpen = open;
        ProblemsOpen &= !open;
    }

    public void ShowProblems(bool open)
    {
        ProblemsOpen = open;
        LogOpen &= !open;
    }

    public void ToggleProblems() => ShowProblems(!ProblemsOpen);

    public void ToggleLog() => ShowLog(!LogOpen);
}
