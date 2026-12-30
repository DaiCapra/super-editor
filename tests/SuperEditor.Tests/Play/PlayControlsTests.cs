using Super.Testing;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class PlayControlsTests
{
    private static void Until(HeadlessRun<EditorGame> run, TempGame game, Func<bool> done, string what) =>
        TempGame.Until(game.Play, done, what, () => run.Ticks(1));

    [Fact]
    public void Shows_play_stop_record_and_sound_in_the_middle_of_the_title_bar()
    {
        using var run = Editor.Start();

        var bar = run.FrameOf("title-bar");
        var controls = run.FrameOf("play-controls");
        var play = run.FrameOf(PlayControls.PlayId);
        var stop = run.FrameOf(PlayControls.StopId);
        var record = run.FrameOf(PlayControls.RecordId);
        var sound = run.FrameOf(PlayControls.SoundId);

        Assert.Equal(PlayControls.Width, controls.Width);
        Assert.Equal(bar.X + bar.Width / 2f, controls.X + controls.Width / 2f, 1);
        Assert.Equal(bar.Y + bar.Height / 2f, controls.Y + controls.Height / 2f, 1);
        Assert.True(controls.X <= play.X && play.Right <= stop.X && stop.Right <= record.X && record.Right <= sound.X && sound.Right <= controls.Right,
            $"Play {play}, Stop {stop}, Record {record} and Sound {sound} should be side by side inside {controls}.");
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

        Assert.True(run.Element(PlayControls.PlayId).Disabled);
        Assert.True(run.Element(PlayControls.StopId).Disabled);
        Assert.True(run.Element(PlayControls.RecordId).Disabled);
        Assert.True(run.Element(PlayControls.SoundId).Disabled);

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
        Assert.Equal("Building Demo…", game.Play.Log.Said?.Text);

        game.MakeExe();
        game.Programs.Last.Exit(0);
        Until(run, game, () => game.Play.State == PlayState.Playing, "the game to start");
        run.Ticks(2);
        Assert.Equal("Playing Demo", game.Play.Log.Said?.Text);
        Assert.False(run.Element(PlayControls.RecordId).Disabled);

        run.Input.Click(PlayControls.StopId);
        Until(run, game, () => game.Play.State == PlayState.Stopped, "the game to stop");
        run.Ticks(2);

        Assert.True(game.Programs.Last.Killed);
        Assert.False(run.Element(PlayControls.PlayId).Checked);
        Assert.True(run.Element(PlayControls.StopId).Checked);
        Assert.Equal("Stopped.", game.Play.Log.Said?.Text);
    }

    [Fact]
    public void Stops_the_game_from_the_play_button_while_it_plays()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        game.PlayThroughBuild();
        run.Ticks(2);
        var playing = game.Programs.Last;
        int started = game.Programs.Started.Count;

        run.Click(PlayControls.PlayId);
        Until(run, game, () => game.Play.State == PlayState.Stopped, "the game to stop");

        Assert.True(playing.Killed);
        Assert.Equal(started, game.Programs.Started.Count);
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
        Assert.Equal("Recording out/recordings/2026-12-22_14-03-10.mp4", game.Play.Log.Said?.Text);

        run.Click(PlayControls.RecordId);
        Assert.False(game.Play.Recording);
        Assert.False(run.Element(PlayControls.RecordId).Checked);
    }

    [WindowsFact]
    public void Mutes_the_game_from_the_sound_button_and_the_next_one_once_it_has_sound()
    {
        using var game = new TempGame();
        using var run = Editor.Start(play: game.Play);
        game.PlayThroughBuild();
        Until(run, game, () => game.Programs.Last.Muted == false, "the game to be told that it's heard");
        Assert.True(run.Element(PlayControls.SoundId).Checked);

        run.Click(PlayControls.SoundId);
        Assert.False(run.Element(PlayControls.SoundId).Checked);
        Until(run, game, () => game.Programs.Last.Muted == true, "the game to be muted");

        run.Click(PlayControls.StopId);
        Until(run, game, () => game.Play.State == PlayState.Stopped, "the game to stop");
        game.Programs.HaveSound = false;
        run.Click(PlayControls.PlayId);
        Until(run, game, () => game.Programs.Started.Count == 3 && game.Play.State == PlayState.Playing, "the next game to start");
        var next = game.Programs.Last;
        Until(run, game, () => next.Asked > 1, "the next game to be tried more than once");
        Assert.Null(next.Muted);
        next.HasSound = true;
        Until(run, game, () => next.Muted == true, "the next game to be muted once it has sound");

        run.Click(PlayControls.SoundId);
        Assert.True(run.Element(PlayControls.SoundId).Checked);
        Until(run, game, () => next.Muted == false, "the game to be heard again");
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

        Assert.Equal("The build failed.", game.Play.Log.Said?.Text);
        Assert.Contains(run.ShownText, shown => shown.Text == "Program.cs(14,9): error CS1002: ; expected");
    }
}
