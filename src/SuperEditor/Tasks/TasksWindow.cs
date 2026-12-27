using System.Globalization;
using Super;
using Super.Ui;
using SuperEditor.Logging;

namespace SuperEditor.Tasks;

/// <summary>
/// The small window in the bottom right corner with what the editor does in the background and the last few things it did there:
/// how long each took, how it ended, and a button that stops one that runs. It lies over the properties and is no wider than they are,
/// as the system shows a game in the middle of the window over anything there.
/// </summary>
public sealed record TasksWindow(BackgroundTasks Tasks, EditorPanels Panels) : UiView
{
    public const string WindowId = "tasks";
    public const string CloseId = "tasks-close";

    private const float Margin = 8f;

    /// <summary>The id of the button that stops a task, by its place in the list.</summary>
    public static string StopId(int index) => $"task-stop:{index}";

    protected override UiView Build()
    {
        bool open = Use(() => Panels.TasksOpen);
        var tasks = Use(() => Tasks.All);
        if (!open)
        {
            return new Spacer().Frame(0f, 0f);
        }

        var colors = Environment.Theme.Colors;
        var rows = new VStack(HorizontalAlignment.Leading, 0f);
        foreach (var (index, task) in tasks.Index())
        {
            rows.Add(new TaskRow(task, index));
        }

        return new VStack(HorizontalAlignment.Leading, 0f)
        {
            new HStack(VerticalAlignment.Center, 4f)
            {
                EditorLook.Title("Background tasks"),
                new Spacer(),
                new LogButton(CloseId, "Close", "Put the background tasks away", Panels.ToggleTasks, new Icon(IconName.Close).FontSize(12f).Frame(width: 24f)),
            }
            .AsHeader(LogPanel.HeaderHeight),
            new Divider(),
            tasks.Count > 0 ? rows.Padding(0f, 4f) : EditorLook.Note("Nothing has run in the background yet.").Padding(12f, 8f),
        }
        .Frame(width: EditorLayout.PropertiesWidth - 2f * Margin, alignment: Alignment.TopLeading)
        .Background(colors.Surface)
        .Border(1f, colors.Border)
        .CornerRadius(6f)
        .Id(WindowId)
        .Padding(Margin);
    }
}

/// <summary>One task: how it goes, its name with more about it under that, and how long it takes.</summary>
internal sealed record TaskRow(BackgroundTask Task, int Index) : UiView
{
    private const float MarkSize = 12f;

    protected override UiView Build()
    {
        var colors = Environment.Theme.Colors;
        var outcome = Use(() => Task.Outcome);
        string took = Use(() => Time(Task));
        bool running = outcome == TaskOutcome.Running;
        UiView mark = outcome switch
        {
            TaskOutcome.Running => new TurningRing(MarkSize),
            TaskOutcome.Done => new Icon(IconName.Check).FontSize(MarkSize).Foreground(colors.MutedForeground),
            TaskOutcome.Failed => new Icon(IconName.Close).FontSize(MarkSize).Foreground(colors.Warning),
            _ => new Icon(IconName.Minus).FontSize(MarkSize).Foreground(colors.MutedForeground),
        };
        string detail = outcome switch { TaskOutcome.Failed => "Failed", TaskOutcome.Stopped => "Stopped", _ => Task.Detail };
        return new HStack(VerticalAlignment.Center, 8f)
        {
            mark.Frame(MarkSize, MarkSize),
            new VStack(HorizontalAlignment.Leading, 1f)
            {
                new Text(Task.Title).FontSize(12f).Foreground(running ? colors.Foreground : colors.MutedForeground).LineLimit(1),
                detail.Length > 0 ? new Text(detail).FontSize(11f).Foreground(outcome == TaskOutcome.Failed ? colors.Warning : colors.MutedForeground).LineLimit(1) : null,
            }
            .Frame(maxWidth: UiExtensions.Infinity, alignment: Alignment.Leading),
            EditorLook.Note(took, 11f),
            running && Task.Stop is { } stop
                ? new LogButton(TasksWindow.StopId(Index), "Stop", $"Stop {char.ToLowerInvariant(Task.Title[0])}{Task.Title[1..]}", stop, new Text("Stop").FontSize(11f).Padding(6f, 0f))
                : null,
        }
        .Padding(5f, 8f, 5f, 12f);
    }

    /// <summary>Whole seconds while it runs, so that the window is drawn for it once a second and not every frame.</summary>
    private static string Time(BackgroundTask task) => task.Took is var took && task.Outcome == TaskOutcome.Running
        ? $"{(int)took.TotalSeconds} s"
        : string.Create(CultureInfo.InvariantCulture, $"{took.TotalSeconds:0.0} s");
}
