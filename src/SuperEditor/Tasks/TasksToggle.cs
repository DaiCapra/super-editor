using Super.Ui;
using SuperEditor.Logging;

namespace SuperEditor.Tasks;

/// <summary>
/// The word at the right end of the status bar that shows the background tasks and puts them away. While one runs it's that
/// task's name beside a ring that turns, so what the editor is doing shows with the tasks put away too.
/// </summary>
public sealed record TasksToggle(BackgroundTasks Tasks, EditorPanels Panels) : UiView
{
    public const string ToggleId = "toggle-tasks";

    private const float RingSize = 11f;

    protected override UiView Build()
    {
        bool open = Use(() => Panels.TasksOpen);
        var running = Use(() => Tasks.Running);
        return new LogButton(
            ToggleId,
            "Tasks",
            open ? "Put the background tasks away" : "Show what the editor does in the background",
            Panels.ToggleTasks,
            new HStack(VerticalAlignment.Center, 6f)
            {
                running is null ? null : new TurningRing(RingSize),
                new Text(running is null ? "Tasks" : $"{running.Title}…").FontSize(12f).LineLimit(1),
            }
            .Padding(12f, 0f)) { On = open };
    }
}
