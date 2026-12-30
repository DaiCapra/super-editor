using Super.Ui;
using SuperEditor.Logging;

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

        Assert.Equal(width, grip.Right, 0.01f);
        Assert.Equal(height, grip.Bottom);
        Assert.True(StatusBar.IsGrip(grip.X + 1f, grip.Y + 1f, width, height));
        Assert.True(StatusBar.IsGrip(grip.Right - 1f, grip.Bottom - 1f, width, height));
        Assert.False(StatusBar.IsGrip(grip.X - 1f, grip.Y + 1f, width, height));
        Assert.False(StatusBar.IsGrip(grip.X + 1f, grip.Y - 1f, width, height));
    }

    [Fact]
    public void Names_the_selected_entity_and_says_nothing_while_none_is()
    {
        using var project = TempProject.With(("yard", Yard));
        var session = project.Open();
        using var run = Editor.Start(session);

        Assert.False(run.Has("status-selection"));

        session.Select("door/handle");
        run.Ticks(2);

        // The hierarchy shows the entity's own name, so the whole path is only in the status bar.
        Assert.Contains(run.ShownText, shown => shown.Text == "door/handle");
    }

    [Fact]
    public void Says_nothing_of_what_goes_into_the_log()
    {
        var log = new EditorLog();
        using var run = Editor.Start(log: log);

        log.Add(LogKind.Editor, "Playing Demo");
        log.Add(LogKind.Command, "crypt has no entity door/handel.", problem: true);
        run.Ticks(2);

        Assert.DoesNotContain(run.ShownText, shown => shown.Text is "Playing Demo" or "crypt has no entity door/handel.");
        Assert.True(run.Has("toggle-log-problem"));
    }

    [Fact]
    public void Has_the_logs_toggle_at_its_left_end()
    {
        using var run = Editor.Start();

        var bar = run.FrameOf("status-bar");
        var toggle = run.FrameOf("toggle-log");
        Assert.Equal(bar.X, toggle.X, 0.01f);
        Assert.Equal((bar.Y, bar.Height), (toggle.Y, toggle.Height));
    }
}

/// <summary>A fact about the editor's own window frame, which only Windows has.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() => Skip = OperatingSystem.IsWindows() ? null : "Only Windows has the editor's own window frame.";
}
