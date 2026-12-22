using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class GamePlayTests
{
    private static void Until(GamePlay play, Func<bool> done, string what) => TempGame.Until(play, done, what);

    [Fact]
    public void Has_no_game_to_play_for_a_folder_with_no_launcher_file_and_says_so()
    {
        using var project = new TempProject();
        var programs = new FakePrograms();

        var play = GamePlay.For(project.Root, programs);
        play.Play();
        play.Stop();
        play.ToggleRecording();
        play.Update();

        Assert.Null(play.Profile);
        Assert.Contains(GameProfile.FileName, play.Unavailable);
        Assert.False(play.CanPlay);
        Assert.False(play.CanStop);
        Assert.Equal(play.Unavailable, play.CantRecord);
        Assert.Equal(PlayState.Stopped, play.State);
        Assert.Empty(programs.Started);
    }

    [Fact]
    public void Has_no_game_to_play_when_it_is_started_on_nothing()
    {
        var play = GamePlay.For(null, new FakePrograms());

        Assert.Null(play.Profile);
        Assert.Equal("Open a project to play its game.", play.Unavailable);
    }

    [Fact]
    public void Finds_the_game_from_a_scene_file_inside_the_project_and_says_what_is_wrong_with_a_bad_launcher_file()
    {
        using var game = new TempGame();
        game.Write("content/scenes/yard.json", "{}");
        using var broken = new TempGame("{ \"name\": \"Demo\" }");

        Assert.Equal("Demo", GamePlay.For(game.Path_("content/scenes/yard.json"), game.Programs).Profile?.Name);
        Assert.Equal("Demo", GamePlay.For(game.Path_("content/scenes"), game.Programs).Profile?.Name);

        var play = GamePlay.For(broken.Root, broken.Programs);
        Assert.Null(play.Profile);
        Assert.Contains("needs \"name\" and \"gameProject\"", play.Unavailable);
    }

    [Fact]
    public void Builds_the_game_and_starts_it_the_way_the_launcher_file_says()
    {
        using var game = new TempGame();
        var play = game.Play;
        Assert.True(play.CanPlay);
        Assert.Equal("", play.Status);

        play.Play();
        Assert.Equal(PlayState.Building, play.State);
        Assert.True(play.CanStop);
        Assert.False(play.CanPlay);
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");

        var build = game.Programs.Last.Command;
        Assert.Equal("dotnet", build.FileName);
        Assert.Equal(["build", game.Path_("src/Demo/Demo.csproj"), "-c", "Debug", "-p:SuperWebShaders=false", "-nologo", "-v:q"], build.Arguments);
        Assert.Equal(game.Root, build.WorkingDirectory);
        Assert.Equal("Building Demo…", play.Status);

        game.MakeExe();
        game.Programs.Last.Exit(0);
        Until(play, () => play.State == PlayState.Playing, "the game to start");

        var started = game.Programs.Last.Command;
        Assert.Equal(2, game.Programs.Started.Count);
        Assert.Equal(game.Exe, started.FileName);
        Assert.Equal(["--quick", "--seed", "7"], started.Arguments);
        Assert.Equal(game.Root, started.WorkingDirectory);
        Assert.Equal(game.Marker, started.Environment[GameRecording.EnvironmentVariable]);
        Assert.Equal("Playing Demo", play.Status);
        Assert.True(play.CanPlay);
        Assert.True(play.CanStop);
        Assert.Empty(play.Problems);
    }

    [Fact]
    public void Plays_at_once_when_nothing_changed_since_its_last_build_and_builds_again_when_something_did()
    {
        using var game = new TempGame();
        var play = game.Play;
        var first = game.PlayThroughBuild();
        play.Stop();
        Until(play, () => play.State == PlayState.Stopped, "the game to stop");
        Assert.True(first.Killed);

        play.Play();
        Until(play, () => play.State == PlayState.Playing, "the game to start again");
        Assert.Equal(3, game.Programs.Started.Count);
        Assert.Equal(game.Exe, game.Programs.Last.Command.FileName);

        play.Stop();
        Until(play, () => play.State == PlayState.Stopped, "the game to stop again");
        game.Write("src/Demo/Program.cs", "// the game, changed");
        play.Play();
        Until(play, () => game.Programs.Started.Count == 4, "a build after the change");
        Assert.Equal("dotnet", game.Programs.Last.Command.FileName);
    }

    [Fact]
    public void Builds_again_when_the_last_build_is_gone_though_nothing_changed()
    {
        using var game = new TempGame();
        var play = game.Play;
        game.PlayThroughBuild();
        play.Stop();
        Until(play, () => play.State == PlayState.Stopped, "the game to stop");

        File.Delete(game.Exe);
        play.Play();
        Until(play, () => game.Programs.Started.Count == 3, "a build");

        Assert.Equal("dotnet", game.Programs.Last.Command.FileName);
    }

    [Fact]
    public void Shows_a_failed_builds_errors_once_each_and_starts_no_game()
    {
        using var game = new TempGame();
        var play = game.Play;
        play.Play();
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");
        var build = game.Programs.Last;
        string source = game.Path_("src/Demo/Program.cs");
        string project = game.Path_("src/Demo/Demo.csproj");

        build.Say($"{source}(12,5): warning CS0168: The variable 'error' is declared but never used [{project}]");
        build.Say($"{source}(14,9): error CS1002: ; expected [{project}]");
        build.Say($"{source}(14,9): error CS1002: ; expected [{project}]");
        build.Say("MSBUILD : error MSB1009: Project file does not exist.");
        build.Exit(1);
        Until(play, () => play.State == PlayState.Stopped, "the build to fail");

        Assert.Equal("The build failed.", play.Status);
        Assert.Equal(
            [Path.Combine("src", "Demo", "Program.cs") + "(14,9): error CS1002: ; expected", "MSBUILD : error MSB1009: Project file does not exist."],
            play.Problems);
        Assert.Single(game.Programs.Started);
        Assert.True(play.CanPlay);

        // The next Play starts clean.
        play.Play();
        Assert.Empty(play.Problems);
    }

    [Fact]
    public void Shows_the_last_a_failed_build_said_when_it_named_no_error()
    {
        using var game = new TempGame();
        var play = game.Play;
        play.Play();
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");

        game.Programs.Last.Say("The build stopped unexpectedly.");
        game.Programs.Last.Say("");
        game.Programs.Last.Exit(1);
        Until(play, () => play.State == PlayState.Stopped, "the build to fail");

        Assert.Equal(["The build stopped unexpectedly."], play.Problems);
    }

    [Fact]
    public void Says_so_when_a_build_that_succeeded_left_no_game_where_the_launcher_file_says()
    {
        using var game = new TempGame();
        var play = game.Play;
        play.Play();
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");

        game.Programs.Last.Exit(0);
        Until(play, () => play.State == PlayState.Stopped, "the start to fail");

        Assert.Equal("The build made no game.", play.Status);
        Assert.Contains("src/Demo/bin/Debug/net10.0/Demo", Assert.Single(play.Problems));
    }

    [Fact]
    public void Says_so_when_the_build_cant_be_started_at_all()
    {
        using var game = new TempGame();
        game.Programs.Missing = "dotnet";
        var play = game.Play;

        play.Play();
        Until(play, () => play.State == PlayState.Stopped, "the build to fail to start");

        Assert.Equal("Couldn't start dotnet.", play.Status);
        Assert.Single(play.Problems);
    }

    [Fact]
    public void Stops_a_build_that_is_running()
    {
        using var game = new TempGame();
        var play = game.Play;
        play.Play();
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");

        play.Stop();
        Until(play, () => play.State == PlayState.Stopped, "the build to stop");

        Assert.True(game.Programs.Last.Killed);
        Assert.Equal("Stopped.", play.Status);
        Assert.Single(game.Programs.Started);
        Assert.Empty(play.Problems);
    }

    [Fact]
    public void Stops_before_anything_was_started_when_stop_comes_at_once()
    {
        using var game = new TempGame();
        var play = game.Play;

        play.Play();
        play.Stop();
        Until(play, () => play.State == PlayState.Stopped, "it to stop");
        Thread.Sleep(50);
        play.Update();

        Assert.Empty(game.Programs.Started);
        Assert.Equal("Stopped.", play.Status);
    }

    [Fact]
    public void Stops_the_game()
    {
        using var game = new TempGame();
        var play = game.Play;
        var running = game.PlayThroughBuild();

        play.Stop();
        Assert.False(play.CanStop);
        Until(play, () => play.State == PlayState.Stopped, "the game to stop");

        Assert.True(running.Killed);
        Assert.Equal("Stopped.", play.Status);
    }

    [Fact]
    public void Stops_the_game_and_starts_it_again_when_play_is_pressed_while_it_plays()
    {
        using var game = new TempGame();
        var play = game.Play;
        var first = game.PlayThroughBuild();

        play.Play();
        Until(play, () => game.Programs.Started.Count == 3 && play.State == PlayState.Playing, "the game to start again");

        Assert.True(first.Killed);
        Assert.False(game.Programs.Last.Killed);
        Assert.Equal(game.Exe, game.Programs.Last.Command.FileName);
        Assert.Equal("Playing Demo", play.Status);
    }

    [Fact]
    public void Notices_when_the_game_is_closed_and_shows_what_it_last_said_when_it_failed()
    {
        using var game = new TempGame();
        var play = game.Play;
        var closed = game.PlayThroughBuild();

        closed.Say("Loaded 3 catalogs.");
        closed.Exit(0);
        Until(play, () => play.State == PlayState.Stopped, "the editor to notice");
        Assert.Equal("Demo was closed.", play.Status);
        Assert.Empty(play.Problems);

        play.Play();
        Until(play, () => play.State == PlayState.Playing, "the game to start again");
        var crashed = game.Programs.Last;
        crashed.Say("Loaded 3 catalogs.");
        crashed.Say("Unhandled exception. System.InvalidOperationException: No world.");
        crashed.Say("   at Demo.Program.Main()");
        crashed.Exit(134);
        Until(play, () => play.State == PlayState.Stopped, "the editor to notice");

        Assert.Equal("Demo stopped with exit code 134.", play.Status);
        Assert.Equal(["Loaded 3 catalogs.", "Unhandled exception. System.InvalidOperationException: No world.", "at Demo.Program.Main()"], play.Problems);
    }

    [Fact]
    public void Records_by_naming_a_video_in_the_marker_the_game_watches_and_ends_by_taking_it_away()
    {
        using var game = new TempGame();
        var play = game.Play;
        Assert.Equal("Play the game to record it.", play.CantRecord);
        play.ToggleRecording();
        Assert.False(File.Exists(game.Marker));

        game.PlayThroughBuild();
        Assert.Null(play.CantRecord);
        play.ToggleRecording();

        string video = game.Path_("out/recordings/2026-12-22_14-03-10.mp4");
        Assert.True(play.Recording);
        Assert.Equal([video, "60", "0"], File.ReadAllLines(game.Marker));
        Assert.Equal("Recording out/recordings/2026-12-22_14-03-10.mp4", play.Status);

        play.ToggleRecording();

        Assert.False(play.Recording);
        Assert.False(File.Exists(game.Marker));
        Assert.Equal("Recorded out/recordings/2026-12-22_14-03-10.mp4", play.Status);
        Assert.Equal(PlayState.Playing, play.State);
    }

    [Fact]
    public void Does_not_record_without_ffmpeg_and_says_how_to_get_it()
    {
        using var game = new TempGame();
        var play = game.Open(ffmpeg: false);
        game.PlayThroughBuild(play);

        play.ToggleRecording();

        Assert.False(play.Recording);
        Assert.False(File.Exists(game.Marker));
        Assert.Contains("ffmpeg", play.Status);
    }

    [Fact]
    public void Says_that_a_game_records_no_videos_when_its_launcher_file_names_no_folder_for_them()
    {
        using var game = new TempGame("""{ "name": "Demo", "gameProject": "src/Demo/Demo.csproj", "engineFolder": "" }""");
        var play = game.Play;
        var running = game.PlayThroughBuild();

        play.ToggleRecording();

        Assert.Contains("gameRecordFolder", play.CantRecord);
        Assert.False(play.Recording);
        Assert.False(running.Command.Environment.ContainsKey(GameRecording.EnvironmentVariable));
    }

    [Fact]
    public void Lets_a_recording_game_finish_its_video_before_it_stops_it()
    {
        using var game = new TempGame();
        var play = game.Play;
        var running = game.PlayThroughBuild();
        play.ToggleRecording();

        // The game keeps this file for as long as it has the video open.
        File.WriteAllText(game.Marker + ".open", "");
        play.Stop();
        for (int i = 0; i < 20; i++)
        {
            play.Update();
            Thread.Sleep(2);
        }

        Assert.Equal(PlayState.Stopping, play.State);
        Assert.False(running.Killed, "The game should still be finishing its video.");
        Assert.False(File.Exists(game.Marker), "The marker goes at once, which is what tells the game to finish.");

        File.Delete(game.Marker + ".open");
        Until(play, () => play.State == PlayState.Stopped, "the game to stop");

        Assert.True(running.Killed);
        Assert.False(play.Recording);
    }

    [Fact]
    public void Notices_when_the_game_ends_the_recording_by_itself()
    {
        using var game = new TempGame();
        var play = game.Play;
        game.PlayThroughBuild();
        play.ToggleRecording();

        File.Delete(game.Marker);
        play.Update();

        Assert.False(play.Recording);
        Assert.StartsWith("The game ended the recording", play.Status);
        Assert.EndsWith("out/recordings/2026-12-22_14-03-10.mp4", play.Status);
        Assert.Equal(PlayState.Playing, play.State);
    }

    [Fact]
    public void Clears_a_marker_left_behind_before_it_starts_the_game_and_ends_a_recording_when_the_game_goes()
    {
        using var game = new TempGame();
        var play = game.Play;
        Directory.CreateDirectory(Path.GetDirectoryName(game.Marker)!);
        File.WriteAllText(game.Marker, "left behind by an editor that was closed mid-video");

        var running = game.PlayThroughBuild();
        Assert.False(File.Exists(game.Marker));

        play.ToggleRecording();
        running.Exit(0);
        Until(play, () => play.State == PlayState.Stopped, "the editor to notice");

        Assert.False(play.Recording);
        Assert.False(File.Exists(game.Marker));
    }

    [Fact]
    public void Ends_the_game_with_the_editor()
    {
        using var game = new TempGame();
        var running = game.PlayThroughBuild();

        game.Play.Dispose();

        Assert.True(running.Killed);
    }

    [Fact]
    public void Tells_a_view_to_look_again_whenever_what_it_shows_changes()
    {
        using var game = new TempGame();
        var play = game.Play;
        int before = play.Revision;

        play.Play();
        Assert.True(play.Revision > before);

        before = play.Revision;
        play.Update();
        play.Update();
        int idle = play.Revision;
        Until(play, () => game.Programs.Started.Count == 1, "the build to start");
        Assert.True(play.Revision >= idle);
    }
}
