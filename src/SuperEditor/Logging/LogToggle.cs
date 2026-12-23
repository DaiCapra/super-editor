using Super.Ui;

namespace SuperEditor.Logging;

/// <summary>
/// The word at the left end of the status bar that shows the log and puts it away. It's lit while the log shows, and has
/// a dot when something went wrong since it last did, so a build that failed isn't missed.
/// </summary>
internal sealed record LogToggle(EditorLog Log, EditorPanels Panels) : UiView
{
    public const string ToggleId = "toggle-log";

    /// <summary>The id of the dot.</summary>
    public const string MarkId = "toggle-log-problem";

    private const float MarkSize = 5f;

    protected override UiView Build()
    {
        bool open = Use(() => Panels.LogOpen);
        int problems = Use(() => Log.Problems);

        // How many problems there had been when the log last showed. Every one that comes while it shows is seen.
        var seen = UseState(0);
        if (open)
        {
            seen.Value = problems;
        }

        bool missed = !open && problems > seen.Value;
        UiView word = new Text("Log").FontSize(12f).Padding(12f, 0f);
        if (missed)
        {
            word = word.Overlay(
                new Circle()
                    .Fill(Environment.Theme.Colors.Warning)
                    .Frame(MarkSize, MarkSize)
                    .Id(MarkId)
                    .Padding(0f, 4f, 0f, 0f),
                Alignment.Trailing);
        }

        string tip = open ? "Put the log away" : missed ? "Show the log: something went wrong" : "Show the log";
        return new LogButton(ToggleId, "Log", tip, Panels.ToggleLog, word, StatusBar.Height)
        {
            On = open,
            Note = missed ? "Something went wrong" : null,
            Radius = 0f,
        };
    }
}
