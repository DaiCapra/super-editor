using SuperEditor.Play;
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
