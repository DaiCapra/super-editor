using System.Numerics;
using Super.Testing;
using Super.Ui;
using SuperEditor.Logging;
using SuperEditor.Tests.Play;
using static SuperEditor.Tests.RunHelp;

namespace SuperEditor.Tests.Logging;

public class LogPanelTests
{
    private const string Toggle = "toggle-log";

    /// <summary>The bar beside the lines, whose strips are numbered from the top.</summary>
    private const string BarTop = "log-bar:0";

    /// <summary>The editor with the log showing and this many lines in it, "line 0" the first.</summary>
    private static HeadlessRun<EditorGame> Start(EditorLog log, int lines)
    {
        Print(log, 0, lines);
        var panels = new EditorPanels();
        panels.ShowLog(true);
        return Editor.Start(log: log, panels: panels);
    }

    private static void Print(EditorLog log, int from, int count)
    {
        for (int i = from; i < from + count; i++)
        {
            log.Add(LogKind.Game, $"line {i}");
        }
    }

    /// <summary>The numbers of the lines the panel shows, from the top.</summary>
    private static List<int> Shown(HeadlessRun<EditorGame> run) =>
    [
        .. run.ShownText
            .Where(shown => shown.Text.StartsWith("line "))
            .OrderBy(shown => shown.Frame.Y)
            .Select(shown => int.Parse(shown.Text["line ".Length..])),
    ];

    /// <summary>Turns the wheel over the lines: up for a positive number of notches.</summary>
    private static void Scroll(HeadlessRun<EditorGame> run, float notches)
    {
        var panel = run.FrameOf(LogPanel.PanelId);
        run.Input.MoveMouse(new Vector2(panel.X + 200f, panel.Y + 100f));
        run.Ticks(1);
        run.Input.Scroll(notches);
        run.Ticks(3);
    }

    [Fact]
    public void Shows_and_hides_from_the_status_bar_and_the_scene_view_makes_room()
    {
        using var run = Editor.Start();
        var before = run.Game.Viewport.Pane;
        Assert.Throws<InvalidOperationException>(() => run.FrameOf(LogPanel.PanelId));
        Assert.False(run.Element(Toggle).Checked);

        Click(run, Toggle);
        var panel = run.FrameOf(LogPanel.PanelId);
        Assert.Equal((run.ScreenSize.X, EditorLayout.LogHeight), (panel.Width, panel.Height));
        Assert.Equal(before.Height - EditorLayout.LogHeight - EditorLayout.Line, run.Game.Viewport.Pane.Height);
        Assert.True(run.Element(Toggle).Checked);

        Click(run, Toggle);
        Assert.Throws<InvalidOperationException>(() => run.FrameOf(LogPanel.PanelId));
        Assert.Equal(before, run.Game.Viewport.Pane);
        Assert.False(run.Element(Toggle).Checked);
    }

    [Fact]
    public void Closes_from_its_own_button()
    {
        using var run = Start(new EditorLog(), 0);

        Click(run, LogPanel.CloseId);

        Assert.False(run.Game.Panels.LogOpen);
        Assert.Throws<InvalidOperationException>(() => run.FrameOf(LogPanel.PanelId));
    }

    [Fact]
    public void Shows_what_the_build_and_the_game_say_with_where_each_line_is_from()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        run.Game.Panels.ShowLog(true);
        game.PlayThroughBuild().Say("Loaded 3 catalogs.");
        run.Ticks(3);

        var line = run.ShownText.Single(shown => shown.Text == "Loaded 3 catalogs.");
        var kind = run.ShownText.Single(shown => shown.Text == "Game");
        Assert.Equal(line.Frame.Y + line.Frame.Height / 2f, kind.Frame.Y + kind.Frame.Height / 2f, 1f);
        Assert.True(kind.Frame.Right <= line.Frame.X);
        Assert.Contains(run.ShownText, shown => shown.Text == "Editor");

        // The status bar has it too.
        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "Playing Demo"));
    }

    [Fact]
    public void Marks_a_problem_and_keeps_a_long_line_on_one_row()
    {
        var log = new EditorLog();
        log.Add(LogKind.Game, "quiet");
        log.Add(LogKind.Game, "long " + new string('x', 2000));
        log.Add(LogKind.Game, "first\nsecond", problem: true);
        using var run = Start(log, 0);

        var panel = run.FrameOf(LogPanel.PanelId);
        var quiet = run.ShownText.Single(shown => shown.Text == "quiet");
        var wide = run.ShownText.Single(shown => shown.Text.StartsWith("long "));
        var problem = run.ShownText.Single(shown => shown.Text == "first second");
        Assert.Equal(quiet.Frame.Height, wide.Frame.Height);
        Assert.True(wide.Frame.Right <= panel.Right);
        Assert.Equal(wide.Frame.Y - quiet.Frame.Y, problem.Frame.Y - wide.Frame.Y);
        Assert.NotEqual(quiet.Color, problem.Color);
        Assert.Equal(Theme.Dark.Colors.Warning, problem.Color);
    }

    [Fact]
    public void Says_that_it_is_empty_until_a_line_arrives_and_again_once_it_is_cleared()
    {
        var log = new EditorLog();
        using var run = Start(log, 0);
        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("The log is empty."));

        Print(log, 0, 3);
        run.Ticks(2);
        Assert.Equal([0, 1, 2], Shown(run));
        Assert.DoesNotContain(run.ShownText, shown => shown.Text.StartsWith("The log is empty."));

        Click(run, LogPanel.ClearId);
        Assert.Empty(log.Lines);
        Assert.Empty(Shown(run));
        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("The log is empty."));
    }

    [Fact]
    public void Makes_only_the_rows_that_fit_and_keeps_them_all_inside_the_panel()
    {
        var log = new EditorLog();
        using var run = Start(log, EditorLog.Capacity);

        var shown = Shown(run);
        var panel = run.FrameOf(LogPanel.PanelId);
        Assert.InRange(shown.Count, 5, 12);
        Assert.Equal(Enumerable.Range(EditorLog.Capacity - shown.Count, shown.Count), shown);
        Assert.All(
            run.ShownText.Where(text => text.Text.StartsWith("line ")),
            text => Assert.InRange(text.Frame.Bottom, panel.Y + LogPanel.HeaderHeight, panel.Bottom));
    }

    [Fact]
    public void Stays_at_the_newest_line_as_lines_arrive()
    {
        var log = new EditorLog();
        using var run = Start(log, 2);

        Print(log, 2, 100);
        run.Ticks(2);
        Assert.Equal(101, Shown(run)[^1]);

        // Past what the log keeps too, when the oldest make room.
        Print(log, 102, EditorLog.Capacity);
        run.Ticks(2);
        Assert.Equal(EditorLog.Capacity + 101, Shown(run)[^1]);
    }

    [Fact]
    public void Stays_where_someone_has_scrolled_to_until_they_scroll_back_to_the_end()
    {
        var log = new EditorLog();
        using var run = Start(log, 100);
        var newest = Shown(run);

        Scroll(run, 4f);
        var read = Shown(run);
        Assert.True(read[^1] < 99, "The wheel should have scrolled up.");

        Print(log, 100, 50);
        run.Ticks(2);
        Assert.Equal(read, Shown(run));

        // Part of the way down isn't the end.
        Scroll(run, -4f);
        Assert.Equal(newest, Shown(run));
        Print(log, 150, 1);
        run.Ticks(2);
        Assert.Equal(newest, Shown(run));

        Scroll(run, -100f);
        Assert.Equal(150, Shown(run)[^1]);
        Print(log, 151, 10);
        run.Ticks(2);
        Assert.Equal(160, Shown(run)[^1]);
    }

    [Fact]
    public void Follows_again_after_going_as_far_down_as_up()
    {
        var log = new EditorLog();
        using var run = Start(log, 100);

        // A touchpad turns the wheel a little at a time.
        for (int i = 0; i < 7; i++)
        {
            Scroll(run, 0.3f);
        }

        Assert.True(Shown(run)[^1] < 99);
        for (int i = 0; i < 7; i++)
        {
            Scroll(run, -0.3f);
        }

        Print(log, 100, 5);
        run.Ticks(2);
        Assert.Equal(104, Shown(run)[^1]);
    }

    [Fact]
    public void Keeps_the_lines_someone_reads_in_place_when_the_log_drops_its_oldest()
    {
        var log = new EditorLog();
        using var run = Start(log, EditorLog.Capacity);
        Scroll(run, 20f);
        var read = Shown(run);

        Print(log, EditorLog.Capacity, 700);
        run.Ticks(2);

        Assert.True(log.Gone > 0);
        Assert.Equal(read, Shown(run));
    }

    [Fact]
    public void Goes_back_to_the_newest_line_when_the_log_is_cleared()
    {
        var log = new EditorLog();
        using var run = Start(log, 100);
        Scroll(run, 10f);

        log.Clear();
        Print(log, 100, 200);
        run.Ticks(2);

        Assert.Equal(299, Shown(run)[^1]);
    }

    [Fact]
    public void Goes_to_the_place_on_the_bar_that_is_clicked()
    {
        var log = new EditorLog();
        using var run = Start(log, 1000);

        Click(run, BarTop);
        Assert.Equal(0, Shown(run)[0]);
        Assert.InRange(run.FrameOf("log-thumb").Y, run.FrameOf(BarTop).Y, run.FrameOf(BarTop).Y + 1f);

        var bar = run.FrameOf(BarTop);
        ClickAt(run, new Vector2(bar.X + 5f, run.FrameOf(LogPanel.PanelId).Bottom - 2f));
        Assert.Equal(999, Shown(run)[^1]);

        Print(log, 1000, 5);
        run.Ticks(2);
        Assert.Equal(1004, Shown(run)[^1]);
    }

    [Fact]
    public void Has_no_bar_while_every_line_fits()
    {
        var log = new EditorLog();
        using var run = Start(log, 3);
        Assert.Throws<InvalidOperationException>(() => run.FrameOf("log-thumb"));

        Scroll(run, 5f);
        Assert.Equal([0, 1, 2], Shown(run));

        Print(log, 3, 50);
        run.Ticks(2);
        Assert.Equal(52, Shown(run)[^1]);
        Assert.True(run.FrameOf("log-thumb").Height > 0f);
    }

    [Fact]
    public void Leaves_the_scene_views_camera_alone_when_the_wheel_turns_over_the_log()
    {
        using var project = new TempProject();
        project.Write("yard", """{ "entities": { "crate": { "transform": {}, "model": "models/crate.glb" } } }""");
        var session = project.Open();
        var log = new EditorLog();
        Print(log, 0, 100);
        using var run = Editor.Start(session, log: log);
        run.Game.Panels.ShowLog(true);
        run.Ticks(2);
        float distance = session.Camera.Distance;

        Scroll(run, 3f);

        Assert.True(Shown(run)[^1] < 99);
        Assert.Equal(distance, session.Camera.Distance);
    }

    [Fact]
    public void Opens_at_the_newest_line_after_it_was_put_away_scrolled_up()
    {
        var log = new EditorLog();
        using var run = Start(log, 100);
        Scroll(run, 10f);

        run.Game.Panels.ShowLog(false);
        run.Ticks(2);
        run.Game.Panels.ShowLog(true);
        run.Ticks(2);

        Assert.Equal(99, Shown(run)[^1]);
    }

    [Fact]
    public void Has_a_dot_on_its_toggle_from_a_problem_until_the_log_shows()
    {
        const string mark = "toggle-log-problem";
        var log = new EditorLog();
        using var run = Editor.Start(log: log);
        log.Add(LogKind.Game, "Loaded 3 catalogs.");
        run.Ticks(2);
        Assert.Null(run.Element(Toggle).Value);

        log.Add(LogKind.Build, "Program.cs(14,9): error CS1002: ; expected", problem: true);
        run.Ticks(2);
        Assert.NotNull(run.Element(Toggle).Value);
        Assert.True(run.FrameOf(mark).Width > 0f);

        Click(run, Toggle);
        Assert.Null(run.Element(Toggle).Value);

        // One that comes while the log shows is seen too.
        log.Add(LogKind.Game, "error: no world", problem: true);
        run.Ticks(2);
        Click(run, Toggle);
        Assert.False(run.Game.Panels.LogOpen);
        Assert.Null(run.Element(Toggle).Value);
        Assert.Throws<InvalidOperationException>(() => run.FrameOf(mark));

        log.Add(LogKind.Editor, "The build failed.", problem: true);
        run.Ticks(2);
        Assert.NotNull(run.Element(Toggle).Value);
    }
}
