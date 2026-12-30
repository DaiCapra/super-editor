using SuperEditor.Play;
using SuperEditor.Tasks;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Tasks;

public class TasksWindowTests
{
    [Fact]
    public void Shows_and_hides_from_the_status_bar_and_its_own_button_over_the_properties()
    {
        using var run = Editor.Start();
        var pane = run.Game.Viewport.Pane;
        Assert.False(run.Has(TasksWindow.WindowId));

        run.Click(TasksToggle.ToggleId);
        Assert.Contains(run.ShownText, shown => shown.Text == "No tasks yet.");
        var window = run.FrameOf(TasksWindow.WindowId);
        Assert.True(window.X >= pane.Right, "A game in the middle would hide it.");
        Assert.True(window.Bottom <= run.FrameOf("status-bar").Y);
        Assert.Equal(pane, run.Game.Viewport.Pane);
        Assert.True(run.Element(TasksToggle.ToggleId).Checked);

        run.Click(TasksWindow.CloseId);
        Assert.False(run.Has(TasksWindow.WindowId));
        run.Click(TasksToggle.ToggleId);
        run.Click(TasksToggle.ToggleId);
        Assert.False(run.Has(TasksWindow.WindowId));
    }

    [Fact]
    public void Shows_a_build_while_it_runs_how_it_ended_and_stops_it()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        game.Play.Play();
        TempGame.Until(game.Play, () => game.Programs.Started.Count == 1, "the build", () => run.Ticks(1));
        run.Ticks(2);

        // With the window put away, the status bar has only a ring for it.
        Assert.True(run.Has(TasksToggle.RingId));
        Assert.DoesNotContain(run.ShownText, shown => shown.Text.StartsWith("Building", StringComparison.Ordinal));

        run.Click(TasksToggle.ToggleId);
        Assert.Contains(run.ShownText, shown => shown.Text == "Building Demo");
        run.Click(TasksWindow.StopId(0));
        TempGame.Until(game.Play, () => game.Play.State == PlayState.Stopped, "it to stop", () => run.Ticks(1));
        run.Ticks(2);

        Assert.True(game.Programs.Last.Killed);
        Assert.Contains(run.ShownText, shown => shown.Text == "Stopped");
        Assert.False(run.Has(TasksWindow.StopId(0)));
        Assert.False(run.Has(TasksToggle.RingId));
    }

    [Fact]
    public void Keeps_every_task_that_runs_and_the_last_few_that_ended()
    {
        var tasks = new BackgroundTasks();
        var long_ = tasks.Begin("long");
        for (int i = 0; i < 10; i++)
        {
            tasks.End(tasks.Begin($"{i}"), TaskOutcome.Done);
        }

        Assert.Equal(["9", "8", "7", "6", "5", "long"], tasks.All.Select(task => task.Title));
        Assert.Same(long_, tasks.Running);
    }
}
