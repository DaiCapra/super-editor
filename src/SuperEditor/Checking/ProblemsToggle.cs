using Super.Ui;
using SuperEditor.Logging;

namespace SuperEditor.Checking;

/// <summary>The word beside the log's in the status bar that shows the problems and puts them away, with how many there are.</summary>
internal sealed record ProblemsToggle(ContentCheck Check, EditorPanels Panels) : UiView
{
    public const string ToggleId = "toggle-problems";

    protected override UiView Build()
    {
        bool open = Use(() => Panels.ProblemsOpen);
        int count = Use(() => Check.Problems.Count);
        return new LogButton(
            ToggleId,
            "Problems",
            open ? "Put the problems away" : "Show the problems in the content",
            Panels.ToggleProblems,
            new HStack(VerticalAlignment.Center, 5f)
            {
                new Text("Problems").FontSize(12f),
                count > 0 ? new Text($"{count}").FontSize(12f).Foreground(Environment.Theme.Colors.Warning) : null,
            }
            .Padding(12f, 0f),
            StatusBar.Height) { On = open, Radius = 0f };
    }
}
