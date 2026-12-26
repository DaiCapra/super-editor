using Super.Testing;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class PlayControlsTests
{
    private static void Until(HeadlessRun<EditorGame> run, TempGame game, Func<bool> done, string what) =>
        TempGame.Until(game.Play, done, what, () => run.Ticks(1));

    [Fact]
    public void Shows_run_this_scene_play_stop_and_record_in_the_middle_of_the_title_bar()
    {
        using var run = Editor.Start();

        var bar = run.FrameOf("title-bar");
        var controls = run.FrameOf("play-controls");
        var scene = run.FrameOf(PlayControls.SceneId);
        var play = run.FrameOf(PlayControls.PlayId);
        var stop = run.FrameOf(PlayControls.StopId);
        var record = run.FrameOf(PlayControls.RecordId);

        Assert.Equal(PlayControls.Width, controls.Width);
        Assert.Equal(bar.X + bar.Width / 2f, controls.X + controls.Width / 2f, 1);
        Assert.Equal(bar.Y + bar.Height / 2f, controls.Y + controls.Height / 2f, 1);
        Assert.True(controls.X <= scene.X && scene.Right <= play.X && play.Right <= stop.X && stop.Right <= record.X && record.Right <= controls.Right,
            $"Run this scene {scene}, Play {play}, Stop {stop} and Record {record} should be side by side inside {controls}.");
    }

    /// <summary>Windows is told where the controls are from fixed sizes, so that a press on one doesn't move the window.</summary>
    [Fact]
    public void Keeps_the_controls_out_of_the_part_of_the_title_bar_that_moves_the_window()
    {
        using var run = Editor.Start();
        var controls = run.FrameOf("play-controls");
        float width = run.ScreenSize.X;
        float y = controls.Y + controls.Height / 2f;

        Assert.Equal(TitleBarPart.Controls, TitleBar.PartAt(controls.X + 1f, y, width));
        Assert.Equal(TitleBarPart.Controls, TitleBar.PartAt(controls.Right - 1f, y, width));
        Assert.Equal(TitleBarPart.Controls, TitleBar.PartAt(controls.X + 1f, 1f, width));
        Assert.Equal(TitleBarPart.Handle, TitleBar.PartAt(controls.X - 2f, y, width));
        Assert.Equal(TitleBarPart.Handle, TitleBar.PartAt(controls.Right + 2f, y, width));
        Assert.Equal(TitleBarPart.None, TitleBar.PartAt(controls.X + 1f, TitleBar.Height + 1f, width));
    }

    [Fact]
    public void Turns_every_control_off_with_no_game_to_play_and_says_why_when_one_is_pointed_at()
    {
        using var run = Editor.Start();

        Assert.True(run.Element(PlayControls.SceneId).Disabled);
        Assert.True(run.Element(PlayControls.PlayId).Disabled);
        Assert.True(run.Element(PlayControls.StopId).Disabled);
        Assert.True(run.Element(PlayControls.RecordId).Disabled);

        run.MoveTo(run.FrameOf(PlayControls.PlayId).Middle, ticks: 90);

        Assert.Contains(run.ShownText, shown => shown.Text == "Open a project to play its game.");
    }

    [Fact]
    public void Builds_and_plays_from_the_play_button_and_stops_from_the_stop_button()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        Assert.False(run.Element(PlayControls.PlayId).Disabled);
        Assert.True(run.Element(PlayControls.StopId).Disabled, "There's nothing to stop yet.");
        Assert.True(run.Element(PlayControls.RecordId).Disabled, "There's nothing to record yet.");
        Assert.False(run.Element(PlayControls.PlayId).Checked);

        run.Input.Click(PlayControls.PlayId);
        Until(run, game, () => game.Programs.Started.Count == 1, "the build to start");
        Assert.True(run.Element(PlayControls.PlayId).Checked);
        Assert.False(run.Element(PlayControls.StopId).Disabled);
        Assert.Contains(run.ShownText, shown => shown.Text == "Building Demo…");

        game.MakeExe();
        game.Programs.Last.Exit(0);
        Until(run, game, () => game.Play.State == PlayState.Playing, "the game to start");
        run.Ticks(2);
        Assert.Contains(run.ShownText, shown => shown.Text == "Playing Demo");
        Assert.False(run.Element(PlayControls.RecordId).Disabled);

        run.Input.Click(PlayControls.StopId);
        Until(run, game, () => game.Play.State == PlayState.Stopped, "the game to stop");
        run.Ticks(2);

        Assert.True(game.Programs.Last.Killed);
        Assert.False(run.Element(PlayControls.PlayId).Checked);
        Assert.True(run.Element(PlayControls.StopId).Checked);
        Assert.Contains(run.ShownText, shown => shown.Text == "Stopped.");
    }

    [Fact]
    public void Runs_the_scene_that_is_open_from_its_button_and_the_game_as_usual_from_play()
    {
        using var project = new TempProject();
        project.Write("crypt", "{}");
        project.Write("props/torch", "{}");
        using var game = new TempGame(TempGame.LauncherWithScene);
        var session = SceneSession.Start(project.Root);
        using var run = Editor.Start(session, game.Play);
        Assert.False(run.Element(PlayControls.SceneId).Disabled);

        run.MoveTo(run.FrameOf(PlayControls.SceneId).Middle, ticks: 90);
        Assert.Contains(run.ShownText, shown => shown.Text == "Run this scene: build what changed and start Demo in crypt");

        // Another scene is opened, and that's the one it runs.
        session.Open("props/torch");
        run.Ticks(2);
        run.Input.Click(PlayControls.SceneId);
        Until(run, game, () => game.Programs.Started.Count == 1, "the build to start");
        Assert.True(run.Element(PlayControls.SceneId).Checked);
        Assert.True(run.Element(PlayControls.SceneId).Disabled, "A build that runs isn't started over.");
        game.MakeExe();
        game.Programs.Last.Exit(0);
        Until(run, game, () => game.Play.State == PlayState.Playing, "the game to start");
        run.Ticks(2);

        Assert.Equal(["--fast", "--scene", "props/torch"], game.Programs.Last.Command.Arguments);
        Assert.True(run.Element(PlayControls.SceneId).Checked);
        Assert.True(run.Element(PlayControls.PlayId).Checked);
        Assert.Contains(run.ShownText, shown => shown.Text == "Playing Demo in props/torch");

        run.Input.Click(PlayControls.PlayId);
        Until(run, game, () => game.Programs.Started.Count == 3 && game.Play.State == PlayState.Playing, "the game to start again");
        run.Ticks(2);

        Assert.Empty(game.Programs.Last.Command.Arguments);
        Assert.False(run.Element(PlayControls.SceneId).Checked);
        Assert.True(run.Element(PlayControls.PlayId).Checked);
    }

    [Fact]
    public void Turns_run_this_scene_off_for_a_game_that_doesnt_say_how_and_says_what_to_add()
    {
        using var project = new TempProject();
        project.Write("crypt", "{}");
        using var game = new TempGame();
        using var run = Editor.Start(SceneSession.Start(project.Root), game.Play);

        Assert.True(run.Element(PlayControls.SceneId).Disabled);
        Assert.False(run.Element(PlayControls.PlayId).Disabled);

        run.MoveTo(run.FrameOf(PlayControls.SceneId).Middle, ticks: 90);

        Assert.Contains(run.ShownText, shown => shown.Text.Contains("\"{scene}\"") && shown.Text.Contains(GameProfile.FileName));
    }

    [Fact]
    public void Records_from_the_record_button_while_the_game_plays()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        game.PlayThroughBuild();
        run.Ticks(2);

        run.Click(PlayControls.RecordId);
        Assert.True(game.Play.Recording);
        Assert.True(run.Element(PlayControls.RecordId).Checked);
        Assert.Contains(run.ShownText, shown => shown.Text == "Recording out/recordings/2026-12-22_14-03-10.mp4");

        run.Click(PlayControls.RecordId);
        Assert.False(game.Play.Recording);
        Assert.False(run.Element(PlayControls.RecordId).Checked);
    }

    [Fact]
    public void Lists_a_failed_builds_errors_over_the_scene_view()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);

        run.Input.Click(PlayControls.PlayId);
        Until(run, game, () => game.Programs.Started.Count == 1, "the build to start");
        game.Programs.Last.Say("Program.cs(14,9): error CS1002: ; expected");
        game.Programs.Last.Exit(1);
        Until(run, game, () => game.Play.State == PlayState.Stopped, "the build to fail");
        run.Ticks(2);

        Assert.Contains(run.ShownText, shown => shown.Text == "The build failed.");
        Assert.Contains(run.ShownText, shown => shown.Text == "Program.cs(14,9): error CS1002: ; expected");
    }
}
