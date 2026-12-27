using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Docking;
using SuperEditor.Logging;
using SuperEditor.Records;

namespace SuperEditor.Checking;

/// <summary>
/// Every problem the last check found. A click on one
/// goes to its record or its scene, and one with a fix has a button that runs that.
/// </summary>
public sealed record ProblemsPanel(ContentCheck Check, SceneSession Scenes, RecordSession Records, ICommandRunner Commands, EditorPanels Panels) : UiView
{
    public const string PanelId = "problems";
    public const string CheckId = "problems-check";
    public const string NoteId = "problems-note";

    /// <summary>As tall as the button in it.</summary>
    internal const float RowHeight = 20f;

    /// <summary>The id of the row for a problem, by its place in the list.</summary>
    public static string RowId(int index) => $"problem:{index}";

    /// <summary>The id of the button in that row that fixes it.</summary>
    public static string FixId(int index) => $"fix:{index}";

    protected override UiView Build()
    {
        var problems = Use(() => Check.Problems);
        bool running = Use(() => Check.Running);
        var answer = Use(() => Check.Answer);
        return EditorLook.Panel(
            problems.Count > 0
                ? new ScrollView { new LazyVStack<(ContentProblem Problem, int Index)>([.. problems.Select((problem, index) => (problem, index))], row => new ProblemRow(Check, Scenes, Records, Commands, Panels, row.Problem, row.Index), RowHeight) }.Stretched()
                : EditorLook.Note(Note(running, answer)).Padding(12f, 8f).Id(NoteId),
            Environment.Theme.Colors).Id(PanelId);
    }

    private string Note(bool running, CommandResult? answer) =>
        Check.Unavailable is { } why ? why
        : running ? "Checking the content…"
        : answer is null && Check.OnlyScenes ? "Nothing has been checked yet. There's no game here, so Check only looks for mistakes in the scenes."
        : answer is null ? "Nothing has been checked yet. Check builds the game if it needs it and lists every mistake in its content."
        : answer.Text.Contains('\n') ? "Everything the last check found has been changed since. Check again to see whether that fixed it."
        : answer.Text;
}

/// <summary>The button that checks the content, at the end of the line with the tab.</summary>
internal sealed record CheckButton(ContentCheck Check, ICommandRunner Commands) : UiView
{
    protected override UiView Build()
    {
        bool running = Use(() => Check.Running);
        return new LogButton(ProblemsPanel.CheckId, "Check", "Build the game if it needs it and look for mistakes in its content", () => Commands.Run("check"), new Text(running ? "Checking…" : "Check").FontSize(12f).Padding(8f, 0f));
    }
}

/// <summary>One problem: the record or file it's in, what's wrong, and what fixes it when the game says so.</summary>
internal sealed record ProblemRow(ContentCheck Check, SceneSession Scenes, RecordSession Records, ICommandRunner Commands, EditorPanels Panels, ContentProblem Problem, int Index) : UiView
{
    private const float PlaceWidth = 260f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        string place = Problem.File is null ? "" : Problem.Line is null ? Problem.File : $"{Problem.File}:{Problem.Line}";
        return EditorLook.Clickable(
            look => new HStack(VerticalAlignment.Center, 12f)
            {
                new Text(place).FontSize(12f).Foreground(colors.MutedForeground).LineLimit(1).Frame(width: PlaceWidth, alignment: Alignment.Leading),
                new Text(Problem.Text).FontSize(12f).Foreground(colors.Foreground).LineLimit(1).Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
                Problem.Fix is { } fix ? new FixButton(ProblemsPanel.FixId(Index), fix, () => Run(fix)) : null,
            }
            .Padding(0f, 8f, 0f, 12f)
            .AsRow(ProblemsPanel.RowHeight, selected: false, look.Hovered && Problem.File is not null, colors),
            Go)
        .Semantics(UiRole.Button, Problem.ToString())
        .Id(ProblemsPanel.RowId(Index));
    }

    /// <summary>One that's refused says why in the log, and the problem stays.</summary>
    private void Run(string fix)
    {
        if (Commands.Run(fix).Ok)
        {
            Check.CheckAgain();
        }
    }

    private void Go()
    {
        if (Problem.File is not { } file)
        {
            return;
        }

        if (Scenes.RevealFile(file, Problem.Entity))
        {
            Panels.Show(EditorPanel.Hierarchy);
            Panels.Show(EditorPanel.Scene);
        }
        else
        {
            Records.RevealFile(file);
        }
    }
}
