using Super.Ui;
using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Records;

namespace SuperEditor.Checking;

/// <summary>
/// Every problem the last check found, along the bottom of the window where the log shows otherwise. A click on one
/// goes to its record.
/// </summary>
public sealed record ProblemsPanel(ContentCheck Check, RecordSession Records, ICommandRunner Commands, EditorPanels Panels) : UiView
{
    public const string PanelId = "problems";
    public const string CheckId = "problems-check";
    public const string CloseId = "problems-close";
    public const string NoteId = "problems-note";

    private const float ButtonHeight = 20f;

    /// <summary>The id of the row for a problem, by its place in the list.</summary>
    public static string RowId(int index) => $"problem:{index}";

    protected override UiView Build()
    {
        bool open = Use(() => Panels.ProblemsOpen);
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            open ? new Divider() : null,
            open ? Panel() : null,
        }
        .Frame(maxWidth: UiExtensions.Infinity);
    }

    private UiView Panel()
    {
        var problems = Use(() => Check.Problems);
        bool running = Use(() => Check.Running);
        var answer = Use(() => Check.Answer);
        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 4f)
            {
                EditorLook.Title("Problems"),
                new Spacer(),
                new LogButton(CheckId, "Check", "Build the game if it needs it and look for mistakes in its content", () => Commands.Run("check"), new Text(running ? "Checking…" : "Check").FontSize(12f).Padding(8f, 0f), ButtonHeight),
                new LogButton(CloseId, "Close", "Put the problems away", () => Panels.ShowProblems(false), new Icon(IconName.Close).FontSize(12f).Frame(width: 24f), ButtonHeight),
            }
            .AsHeader(LogPanel.HeaderHeight),
            new Divider(),
            problems.Count > 0
                ? new ScrollView { new LazyVStack<(ContentProblem Problem, int Index)>([.. problems.Select((problem, index) => (problem, index))], row => new ProblemRow(Records, row.Problem, row.Index), LogList.RowHeight) }.Stretched()
                : EditorLook.Note(Note(running, answer)).Padding(12f, 8f).Id(NoteId),
        }
        .Frame(height: EditorLayout.LogHeight, maxWidth: UiExtensions.Infinity, alignment: Alignment.TopLeading)
        .Background(Environment.Theme.Colors.Surface)
        .Id(PanelId);
    }

    private string Note(bool running, CommandResult? answer) =>
        Check.Unavailable is { } why ? why
        : running ? "Checking the content…"
        : answer is null ? "Nothing has been checked yet. Check builds the game if it needs it and lists every mistake in its content."
        : answer.Text.Contains('\n') ? "Everything the last check found has been changed since. Check again to see whether that fixed it."
        : answer.Text;
}

/// <summary>One problem: the record or file it's in, and what's wrong.</summary>
internal sealed record ProblemRow(RecordSession Records, ContentProblem Problem, int Index) : UiView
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
                new Text(Problem.Text).FontSize(12f).Foreground(colors.Foreground).LineLimit(1),
            }
            .Padding(0f, 8f, 0f, 12f)
            .AsRow(LogList.RowHeight, selected: false, look.Hovered && Problem.File is not null, colors),
            Go)
        .Semantics(UiRole.Button, Problem.ToString())
        .Id(ProblemsPanel.RowId(Index));
    }

    /// <summary>A scene's file, or one that's in no catalog, is no record, and then the records stay as they are.</summary>
    private void Go()
    {
        if (Problem.File is { } file)
        {
            Records.RevealFile(file);
        }
    }
}
