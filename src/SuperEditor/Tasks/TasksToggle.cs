using Super.Ui;
using SuperEditor.Logging;

namespace SuperEditor.Tasks;

/// <summary>
/// The word at the right end of the status bar that shows the background tasks and puts them away. While one runs there's a
/// ring that turns beside it. Which one it is, the tasks say.
/// </summary>
public sealed record TasksToggle(BackgroundTasks Tasks, EditorPanels Panels) : UiView
{
    public const string ToggleId = "toggle-tasks";

    /// <summary>The id of the ring.</summary>
    public const string RingId = "toggle-tasks-ring";

    private const float RingSize = 11f;

    protected override UiView Build()
    {
        bool open = Use(() => Panels.TasksOpen);
        var running = Use(() => Tasks.Running is not null);
        return new LogButton(
            ToggleId,
            "Tasks",
            open ? "Put the background tasks away" : "Show what the editor does in the background",
            Panels.ToggleTasks,
            new HStack(VerticalAlignment.Center, 6f)
            {
                running ? new TurningRing(RingSize).Id(RingId) : null,
                new Text("Tasks").FontSize(12f),
            }
            .Padding(12f, 0f)) { On = open };
    }
}
