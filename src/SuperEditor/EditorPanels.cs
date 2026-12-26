using SuperEditor.Remembering;

namespace SuperEditor;

/// <summary>Which of the window's parts were showing, kept between runs.</summary>
public sealed class OpenPanels
{
    /// <summary>Whether the log was.</summary>
    public bool Log { get; set; }

    /// <summary>Whether the problems were.</summary>
    public bool Problems { get; set; }
}

/// <summary>
/// Which of the window's parts that can be put away are showing. The scene view gets the room of one that isn't. The
/// next run starts with them as this one left them.
/// </summary>
/// <param name="kept">What was showing before. Without it nothing is, and nothing is kept.</param>
public sealed class EditorPanels(Remembered<OpenPanels>? kept = null)
{
    private readonly Remembered<OpenPanels> _kept = kept ?? new Remembered<OpenPanels>();

    /// <summary>Whether the log shows along the bottom of the window.</summary>
    public bool LogOpen => _kept.Value.Log;

    /// <summary>Whether the problems show there. They and the log share the place, so only one does.</summary>
    public bool ProblemsOpen => _kept.Value.Problems;

    /// <summary>Whether anything shows along the bottom.</summary>
    public bool BottomOpen => LogOpen || ProblemsOpen;

    public void ShowLog(bool open) => Show(log: open, problems: ProblemsOpen && !open);

    public void ShowProblems(bool open) => Show(log: LogOpen && !open, problems: open);

    /// <summary>Changes what shows, and only then, so that asking for what already shows leaves nothing to save.</summary>
    private void Show(bool log, bool problems)
    {
        if ((log, problems) != (LogOpen, ProblemsOpen))
        {
            _kept.Change(open => (open.Log, open.Problems) = (log, problems));
        }
    }

    public void ToggleProblems() => ShowProblems(!ProblemsOpen);

    public void ToggleLog() => ShowLog(!LogOpen);
}
