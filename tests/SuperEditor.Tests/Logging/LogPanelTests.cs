using System.Globalization;
using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;
using SuperEditor.Fonts;
using SuperEditor.Logging;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Logging;

public class LogPanelTests
{
    private const string Toggle = "toggle-log";

    /// <summary>The bar beside the lines, whose strips are numbered from the top.</summary>
    private const string BarTop = "log-bar:0";

    private readonly EditorLog _log = new();

    /// <summary>The editor with the log showing and this many lines in it, "line 0" the first.</summary>
    private HeadlessRun<EditorGame> Start(int lines, SceneSession? session = null)
    {
        Print(0, lines);
        var panels = new EditorPanels();
        panels.ShowLog(true);
        return Editor.Start(session, log: _log, panels: panels);
    }

    /// <summary>Puts this many lines in the log, numbered from <paramref name="from"/> on.</summary>
    private void Print(int from, int count)
    {
        for (int i = from; i < from + count; i++)
        {
            _log.Add(LogKind.Game, $"line {i}");
        }
    }

    /// <summary>Has more lines arrive while the editor runs.</summary>
    private void Print(HeadlessRun<EditorGame> run, int from, int count)
    {
        Print(from, count);
        run.Ticks(2);
    }

    /// <summary>Checks that nothing is written anywhere in the log's panel.</summary>
    private static void AssertNoText(HeadlessRun<EditorGame> run)
    {
        var panel = run.FrameOf(LogPanel.PanelId);
        Assert.DoesNotContain(run.ShownText, shown => panel.Contains(shown.Frame.Middle.X, shown.Frame.Middle.Y));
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
        run.Wheel(new Vector2(panel.X + 200f, panel.Y + 100f), notches);
    }

    [Theory]
    [InlineData(Toggle)]
    [InlineData(LogPanel.CloseId)]
    public void Shows_from_the_status_bar_while_the_scene_view_makes_room_and_hides_from_there_and_with_its_own_button(string close)
    {
        using var run = Editor.Start();
        var before = run.Game.Viewport.Pane;
        Assert.False(run.Has(LogPanel.PanelId));
        Assert.False(run.Element(Toggle).Checked);

        run.Click(Toggle);
        var panel = run.FrameOf(LogPanel.PanelId);
        Assert.Equal((run.ScreenSize.X, EditorLayout.LogHeight - UsualLayout.Tabs), (panel.Width, panel.Height));
        Assert.Equal(before.Height - EditorLayout.LogHeight - EditorLayout.Line, run.Game.Viewport.Pane.Height);
        Assert.True(run.Element(Toggle).Checked);

        run.Click(close);
        Assert.False(run.Has(LogPanel.PanelId));
        Assert.Equal(before, run.Game.Viewport.Pane);
        Assert.False(run.Element(Toggle).Checked);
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
        var log = run.FrameOf("log");
        var kind = run.ShownText.Single(shown => shown.Text == "Game" && shown.Frame.Y > log.Y);
        Assert.Equal(line.Frame.Y + line.Frame.Height / 2f, kind.Frame.Y + kind.Frame.Height / 2f, 1f);
        Assert.True(kind.Frame.Right <= line.Frame.X);
        Assert.Contains(run.ShownText, shown => shown.Text == "Editor");

        // The status bar has it too.
        Assert.Equal(2, run.ShownText.Count(shown => shown.Text == "Playing Demo"));
    }

    /// <summary>A clock that always says the same, in a place two hours ahead of UTC.</summary>
    private sealed class StoppedClock(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone { get; } = TimeZoneInfo.CreateCustomTimeZone("ahead", TimeSpan.FromHours(2), "ahead", "ahead");

        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Shows_the_local_time_a_line_came_at_before_where_it_is_from_the_same_in_every_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            // Danish writes a time with points.
            CultureInfo.CurrentCulture = new CultureInfo("da-DK");
            var log = new EditorLog(new StoppedClock(new DateTimeOffset(2026, 12, 28, 15, 4, 9, TimeSpan.Zero)));
            log.Add(LogKind.Game, "Loaded 3 catalogs.");
            var panels = new EditorPanels();
            panels.ShowLog(true);
            using var run = Editor.Start(log: log, panels: panels);

            var time = Assert.Single(run.ShownText, shown => shown.Text == "17:04:09");
            var line = Assert.Single(run.ShownText, shown => shown.Text == "Loaded 3 catalogs.");
            var kind = Assert.Single(run.ShownText, shown => shown.Text == "Game" && shown.Frame.Middle.Y > line.Frame.Y && shown.Frame.Middle.Y < line.Frame.Bottom);
            Assert.True(time.Frame.Right < kind.Frame.X);
            Assert.True(kind.Frame.Right < line.Frame.X);
            Assert.InRange(time.Frame.Middle.Y, line.Frame.Y, line.Frame.Bottom);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void Writes_lines_in_letters_that_are_all_equally_wide()
    {
        _log.Add(LogKind.Game, "iiiiiiii");
        _log.Add(LogKind.Game, "WWWWWWWW");
        using var run = Start(0);

        var narrow = Assert.Single(run.ShownText, shown => shown.Text == "iiiiiiii");
        var wide = Assert.Single(run.ShownText, shown => shown.Text == "WWWWWWWW");
        Assert.Same(EditorFonts.Mono, narrow.Font);
        Assert.Equal(narrow.Frame.Width, wide.Frame.Width);
    }

    [Fact]
    public void Marks_a_problem_and_keeps_a_long_line_on_one_row()
    {
        _log.Add(LogKind.Game, "quiet");
        _log.Add(LogKind.Game, "long " + new string('x', 2000));
        _log.Add(LogKind.Game, "first\nsecond", problem: true);
        using var run = Start(0);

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
    public void Has_no_text_until_a_line_arrives_or_once_it_is_cleared()
    {
        using var run = Start(0);
        AssertNoText(run);

        Print(run, 0, 3);
        Assert.Equal([0, 1, 2], Shown(run));

        run.Click(LogPanel.ClearId);
        Assert.Empty(_log.Lines);
        Assert.Empty(Shown(run));
        AssertNoText(run);
    }

    [Fact]
    public void Makes_only_the_rows_that_fit_and_keeps_them_all_inside_the_panel()
    {
        using var run = Start(EditorLog.Capacity);

        var shown = Shown(run);
        var panel = run.FrameOf(LogPanel.PanelId);
        Assert.InRange(shown.Count, 5, 12);
        Assert.Equal(Enumerable.Range(EditorLog.Capacity - shown.Count, shown.Count), shown);
        Assert.All(
            run.ShownText.Where(text => text.Text.StartsWith("line ")),
            text => Assert.InRange(text.Frame.Bottom, panel.Y, panel.Bottom));
    }

    [Fact]
    public void Stays_at_the_newest_line_as_lines_arrive()
    {
        using var run = Start(2);

        Print(run, 2, 100);
        Assert.Equal(101, Shown(run)[^1]);

        // Past what the log keeps too, when the oldest make room.
        Print(run, 102, EditorLog.Capacity);
        Assert.Equal(EditorLog.Capacity + 101, Shown(run)[^1]);
    }

    [Fact]
    public void Stays_where_someone_has_scrolled_to_until_they_scroll_back_to_the_end()
    {
        using var run = Start(100);
        var newest = Shown(run);

        Scroll(run, 4f);
        var read = Shown(run);
        Assert.True(read[^1] < 99, "The wheel should have scrolled up.");

        Print(run, 100, 50);
        Assert.Equal(read, Shown(run));

        // Part of the way down isn't the end.
        Scroll(run, -4f);
        Assert.Equal(newest, Shown(run));
        Print(run, 150, 1);
        Assert.Equal(newest, Shown(run));

        Scroll(run, -100f);
        Assert.Equal(150, Shown(run)[^1]);
        Print(run, 151, 10);
        Assert.Equal(160, Shown(run)[^1]);
    }

    [Fact]
    public void Follows_again_after_going_as_far_down_as_up()
    {
        using var run = Start(100);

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

        Print(run, 100, 5);
        Assert.Equal(104, Shown(run)[^1]);
    }

    [Fact]
    public void Keeps_the_lines_someone_reads_in_place_when_the_log_drops_its_oldest()
    {
        using var run = Start(EditorLog.Capacity);
        Scroll(run, 20f);
        var read = Shown(run);

        Print(run, EditorLog.Capacity, 700);

        Assert.True(_log.Gone > 0);
        Assert.Equal(read, Shown(run));
    }

    [Fact]
    public void Goes_back_to_the_newest_line_when_the_log_is_cleared()
    {
        using var run = Start(100);
        Scroll(run, 10f);

        _log.Clear();
        Print(run, 100, 200);

        Assert.Equal(299, Shown(run)[^1]);
    }

    [Fact]
    public void Goes_to_the_place_on_the_bar_that_is_clicked()
    {
        using var run = Start(1000);

        run.Click(BarTop);
        Assert.Equal(0, Shown(run)[0]);
        Assert.InRange(run.FrameOf("log-thumb").Y, run.FrameOf(BarTop).Y, run.FrameOf(BarTop).Y + 1f);

        var bar = run.FrameOf(BarTop);
        run.ClickAt(new Vector2(bar.X + 5f, run.FrameOf(LogPanel.PanelId).Bottom - 2f));
        Assert.Equal(999, Shown(run)[^1]);

        Print(run, 1000, 5);
        Assert.Equal(1004, Shown(run)[^1]);
    }

    [Fact]
    public void Has_no_bar_while_every_line_fits()
    {
        using var run = Start(3);
        Assert.False(run.Has("log-thumb"));

        Scroll(run, 5f);
        Assert.Equal([0, 1, 2], Shown(run));

        Print(run, 3, 50);
        Assert.Equal(52, Shown(run)[^1]);
        Assert.True(run.FrameOf("log-thumb").Height > 0f);
    }

    [Fact]
    public void Leaves_the_scene_views_camera_alone_when_the_wheel_turns_over_the_log()
    {
        using var project = TempProject.With(("yard", """{ "entities": { "crate": { "transform": {}, "model": "models/crate.glb" } } }"""));
        var session = project.Open();
        using var run = Start(100, session);
        float distance = session.Camera.Distance;

        Scroll(run, 3f);

        Assert.True(Shown(run)[^1] < 99);
        Assert.Equal(distance, session.Camera.Distance);
    }

    [Fact]
    public void Opens_at_the_newest_line_after_it_was_put_away_scrolled_up()
    {
        using var run = Start(100);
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
        using var run = Editor.Start(log: _log);
        _log.Add(LogKind.Game, "Loaded 3 catalogs.");
        run.Ticks(2);
        Assert.Null(run.Element(Toggle).Value);

        _log.Add(LogKind.Build, "Program.cs(14,9): error CS1002: ; expected", problem: true);
        run.Ticks(2);
        Assert.NotNull(run.Element(Toggle).Value);
        Assert.True(run.FrameOf(mark).Width > 0f);

        run.Click(Toggle);
        Assert.Null(run.Element(Toggle).Value);

        // One that comes while the log shows is seen too.
        _log.Add(LogKind.Game, "error: no world", problem: true);
        run.Ticks(2);
        run.Click(Toggle);
        Assert.False(run.Game.Panels.LogOpen);
        Assert.Null(run.Element(Toggle).Value);
        Assert.False(run.Has(mark));

        _log.Add(LogKind.Editor, "The build failed.", problem: true);
        run.Ticks(2);
        Assert.NotNull(run.Element(Toggle).Value);
    }

    /// <summary>Where a line's text shows.</summary>
    private static UiRect FrameOfLine(HeadlessRun<EditorGame> run, string text) => run.ShownText.Single(shown => shown.Text == text).Frame;

    /// <summary>Just inside the start of a line's text, or just past its end.</summary>
    private static Vector2 StartOf(UiRect line) => new(line.X + 0.5f, line.Middle.Y);

    private static Vector2 EndOf(UiRect line) => new(line.Right + 5f, line.Middle.Y);

    private static void DragTo(HeadlessRun<EditorGame> run, Vector2 from, Vector2 to)
    {
        run.HoldAt(from);
        run.MoveTo(to, ticks: 3);
        run.LetGo();
    }

    [Fact]
    public void Copies_a_part_of_a_line_that_the_mouse_is_dragged_over()
    {
        _log.Add(LogKind.Game, "iiiiWWWW");
        _log.Add(LogKind.Game, "iiii");
        using var run = Start(0);
        var line = FrameOfLine(run, "iiiiWWWW");

        DragTo(run, new Vector2(FrameOfLine(run, "iiii").Right, line.Middle.Y), EndOf(line));
        run.PressWith(Key.LeftControl, Key.C);
        Assert.Equal("WWWW", run.Game.Copied);

        DragTo(run, new Vector2(FrameOfLine(run, "iiii").Right, line.Middle.Y), StartOf(line));
        run.PressWith(Key.LeftControl, Key.C);
        Assert.Equal("iiii", run.Game.Copied);
    }

    [Fact]
    public void Copies_several_lines_and_whole_ones_as_they_were_said()
    {
        _log.Add(LogKind.Build, "first");
        _log.Add(LogKind.Game, "one\ntwo");
        _log.Add(LogKind.Game, "last");
        using var run = Start(0);

        DragTo(run, EndOf(FrameOfLine(run, "last")), StartOf(FrameOfLine(run, "first")));
        run.PressWith(Key.LeftControl, Key.C);

        Assert.Equal(string.Join(Environment.NewLine, "first", "one\ntwo", "last"), run.Game.Copied);
    }

    [Fact]
    public void Copies_all_of_a_line_that_is_cut_off()
    {
        string text = "long " + new string('x', 3000);
        _log.Add(LogKind.Game, text);
        using var run = Start(0);
        var line = run.ShownText.Single(shown => shown.Text.StartsWith("long ")).Frame;

        DragTo(run, StartOf(line), new Vector2(run.FrameOf(LogPanel.PanelId).Right - 14f, line.Middle.Y));

        Assert.Equal(text, run.Game.LogText.Text);
    }

    [Fact]
    public void Stops_selecting_when_the_button_is_let_go_and_a_click_selects_nothing()
    {
        using var run = Start(5);
        DragTo(run, StartOf(FrameOfLine(run, "line 1")), EndOf(FrameOfLine(run, "line 2")));
        string selected = run.Game.LogText.Text;
        Assert.Equal("line 1" + Environment.NewLine + "line 2", selected);

        run.MoveTo(FrameOfLine(run, "line 4").Middle, ticks: 5);
        Assert.Equal(selected, run.Game.LogText.Text);

        run.Input.Hold(Key.LeftShift);
        run.ClickAt(EndOf(FrameOfLine(run, "line 3")));
        run.Input.Release(Key.LeftShift);
        run.Ticks(1);
        Assert.EndsWith("line 3", run.Game.LogText.Text);

        run.ClickAt(FrameOfLine(run, "line 4").Middle);
        Assert.False(run.Game.LogText.Any);
        run.PressWith(Key.LeftControl, Key.C);
        Assert.Null(run.Game.Copied);
    }

    [Fact]
    public void Scrolls_while_a_drag_is_held_over_the_lines_and_stops_when_it_ends()
    {
        using var run = Start(100);
        var bottom = FrameOfLine(run, "line 99");

        run.HoldAt(EndOf(bottom));
        run.MoveTo(new Vector2(bottom.X, run.FrameOf(LogPanel.PanelId).Y - 40f), ticks: 60);
        run.LetGo();
        int top = Shown(run)[0];
        Assert.True(top < 85, "It should have scrolled up.");
        Assert.StartsWith($"line {top}", run.Game.LogText.Text);
        Assert.EndsWith("line 99", run.Game.LogText.Text);

        run.Ticks(30);
        Assert.Equal(top, Shown(run)[0]);
    }

    [Fact]
    public void Keeps_the_same_text_selected_as_lines_arrive_and_loses_what_the_log_drops()
    {
        using var run = Start(EditorLog.Capacity);
        run.Click(BarTop);
        DragTo(run, StartOf(FrameOfLine(run, "line 1")), EndOf(FrameOfLine(run, "line 2")));
        string selected = run.Game.LogText.Text;
        Assert.Equal("line 1" + Environment.NewLine + "line 2", selected);

        _log.TakeBack(1);
        Print(run, EditorLog.Capacity - 1, 1);
        Assert.Equal(selected, run.Game.LogText.Text);

        Print(run, EditorLog.Capacity, 1);
        Assert.True(_log.Gone > 0);
        Assert.False(run.Game.LogText.Any);
    }

    [Fact]
    public void Selects_everything_for_the_key_over_the_log_and_from_the_menu()
    {
        using var run = Start(30);
        string all = string.Join(Environment.NewLine, Enumerable.Range(0, 30).Select(i => $"line {i}"));
        run.PressWith(Key.LeftControl, Key.A);
        Assert.False(run.Game.LogText.Any);

        run.MoveTo(FrameOfLine(run, "line 29").Middle, ticks: 3);
        run.PressWith(Key.LeftControl, Key.A);
        Assert.Equal(all, run.Game.LogText.Text);

        run.Click(LogPanel.ClearId);
        Assert.False(run.Game.LogText.Any);
        Print(run, 0, 30);
        run.ClickAt(FrameOfLine(run, "line 29").Middle, MouseButton.Right);
        run.PickItem("Select all");
        run.ClickAt(FrameOfLine(run, "line 29").Middle, MouseButton.Right);
        run.PickItem("Copy");
        run.Ticks(2);
        Assert.Equal(all, run.Game.Copied);
    }
}
