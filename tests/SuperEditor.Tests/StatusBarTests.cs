using Super.Ui;
using SuperEditor.Logging;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests;

public class StatusBarTests
{
    private const string Yard = """{ "entities": { "crate": {}, "door": { "children": { "handle": {} } } } }""";

    /// <summary>Windows is told where the grip is from fixed sizes, so those must match where it's drawn.</summary>
    [WindowsFact]
    public void Finds_the_grip_where_it_is_drawn_in_the_bottom_right_corner()
    {
        using var run = Editor.Start();
        var grip = run.FrameOf("resize-grip");
        var (width, height) = (run.ScreenSize.X, run.ScreenSize.Y);

        Assert.Equal(width, grip.Right);
        Assert.Equal(height, grip.Bottom);
        Assert.True(StatusBar.IsGrip(grip.X + 1f, grip.Y + 1f, width, height));
        Assert.True(StatusBar.IsGrip(grip.Right - 1f, grip.Bottom - 1f, width, height));
        Assert.False(StatusBar.IsGrip(grip.X - 1f, grip.Y + 1f, width, height));
        Assert.False(StatusBar.IsGrip(grip.X + 1f, grip.Y - 1f, width, height));
    }

    [Fact]
    public void Counts_the_scenes_entities_until_one_is_selected_and_then_names_it()
    {
        using var project = new TempProject();
        project.Write("yard", Yard);
        var session = project.Open();
        using var run = Editor.Start(session);

        Assert.Contains(run.ShownText, shown => shown.Text == "3 entities");

        session.Select("door/handle");
        run.Ticks(2);

        // The hierarchy shows the entity's own name, so the whole path is only in the status bar.
        Assert.Contains(run.ShownText, shown => shown.Text == "door/handle");
        Assert.DoesNotContain(run.ShownText, shown => shown.Text == "3 entities");
    }

    [Fact]
    public void Says_nothing_about_entities_with_no_scene_open()
    {
        using var run = Editor.Start();

        Assert.DoesNotContain(run.ShownText, shown => shown.Text.EndsWith("entities") || shown.Text.EndsWith("entity"));
    }

    [Fact]
    public void Says_what_the_game_is_doing()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);

        game.PlayThroughBuild();
        run.Ticks(2);
        Assert.Contains(run.ShownText, shown => shown.Text == "Playing Demo");

        game.Programs.Last.Exit(0);
        run.Ticks(3);
        Assert.Contains(run.ShownText, shown => shown.Text == "Demo was closed.");
    }

    [Fact]
    public void Shows_the_last_the_editor_or_a_command_said_and_marks_it_when_something_went_wrong()
    {
        var log = new EditorLog();
        using var run = Editor.Start(log: log);

        log.Add(LogKind.Command, "scene set crypt door/handel transform.position [1, 0, 2]");
        log.Add(LogKind.Command, "crypt has no entity door/handel.", problem: true);
        log.Add(LogKind.Game, "Loaded 3 catalogs.");
        run.Ticks(2);
        var refused = run.ShownText.Single(shown => shown.Text == "crypt has no entity door/handel.");
        Assert.Equal(Theme.Dark.Colors.Warning, refused.Color);
        Assert.Equal(run.FrameOf("status").X, refused.Frame.X);
        Assert.DoesNotContain(run.ShownText, shown => shown.Text == "Loaded 3 catalogs.");

        log.Add(LogKind.Command, "Moved door/handle.");
        run.Ticks(2);
        var done = run.ShownText.Single(shown => shown.Text == "Moved door/handle.");
        Assert.Equal(Theme.Dark.Colors.MutedForeground, done.Color);
        Assert.DoesNotContain(run.ShownText, shown => shown.Text == "crypt has no entity door/handel.");
    }

    [Fact]
    public void Has_the_logs_toggle_at_its_left_end_and_the_text_beside_it()
    {
        var log = new EditorLog();
        log.Add(LogKind.Editor, "Playing Demo");
        using var run = Editor.Start(log: log);

        var bar = run.FrameOf("status-bar");
        var toggle = run.FrameOf("toggle-log");
        Assert.Equal((bar.X, bar.Y, bar.Height), (toggle.X, toggle.Y, toggle.Height));
        Assert.True(toggle.Right < run.FrameOf("status").X);
    }
}

/// <summary>A fact about the editor's own window frame, which only Windows has.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute()
    {
        if (!OperatingSystem.IsWindows())
        {
            Skip = "Only Windows has the editor's own window frame.";
        }
    }
}
