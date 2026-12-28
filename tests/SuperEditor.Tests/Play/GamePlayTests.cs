using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public sealed class GamePlayTests : IDisposable
{
    private readonly TempGame _game = new();
    private readonly GamePlay _play;

    public GamePlayTests() => _play = _game.Play;

    public void Dispose() => _game.Dispose();

    private void Until(Func<bool> done, string what) => TempGame.Until(_play, done, what);

    private void Until(PlayState state, string what) => Until(() => _play.State == state, what);

    private void Stop()
    {
        _play.Stop();
        Until(PlayState.Stopped, "it to stop");
    }

    /// <summary>Has a build or a game print these lines and end, and waits for the editor to notice.</summary>
    private void End(FakeProgram program, int code, params string[] lines)
    {
        foreach (string line in lines)
        {
            program.Say(line);
        }

        program.Exit(code);
        Until(PlayState.Stopped, "the editor to notice");
    }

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

        // Started on nothing, it asks for a project.
        Assert.Equal("Open a project to play its game.", GamePlay.For(null, programs).Unavailable);
    }

    [Fact]
    public void Finds_the_game_from_a_scene_file_inside_the_project_and_says_what_is_wrong_with_a_bad_launcher_file()
    {
        _game.WriteFile("content/scenes/yard.scene", "{}");
        using var broken = new TempGame("{ \"name\": \"Demo\" }");

        Assert.Equal("Demo", GamePlay.For(_game.Path_("content/scenes/yard.scene"), _game.Programs).Profile?.Name);
        Assert.Equal("Demo", GamePlay.For(_game.Path_("content/scenes"), _game.Programs).Profile?.Name);

        var play = GamePlay.For(broken.Root, broken.Programs);
        Assert.Null(play.Profile);
        Assert.Contains("needs \"name\" and \"gameProject\"", play.Unavailable);
    }

    [Fact]
    public void Builds_the_game_and_starts_it_the_way_the_launcher_file_says()
    {
        Assert.True(_play.CanPlay);
        Assert.Equal("", _play.Status);

        _play.Play();
        Assert.Equal(PlayState.Building, _play.State);
        Assert.True(_play.CanStop);
        Assert.False(_play.CanPlay);
        Until(() => _game.Programs.Started.Count == 1, "the build to start");

        var build = _game.Programs.Last.Command;
        Assert.Equal("dotnet", build.FileName);
        Assert.Equal(["build", _game.Path_("src/Demo/Demo.csproj"), "-c", "Debug", "--artifacts-path", _game.Path_("src/Demo/bin/editor"), "-p:SuperWebShaders=false", "-p:SuperCookFromCopy=true", "-nologo", "-v:q"], build.Arguments);
        Assert.Equal(_game.Root, build.WorkingDirectory);
        Assert.Equal("Building Demo…", _play.Status);

        _game.MakeExe();
        _game.Programs.Last.Exit(0);
        Until(PlayState.Playing, "the game to start");

        var started = _game.Programs.Last.Command;
        Assert.Equal(2, _game.Programs.Started.Count);
        Assert.Equal(_game.PlayedExe, started.FileName);
        Assert.Equal(["--quick", "--seed", "7"], started.Arguments);
        Assert.Equal(_game.Root, started.WorkingDirectory);
        Assert.Equal(_game.Path_("src/Demo/bin/Debug/net10.0/saves"), started.Environment["DEMO_SAVE_FOLDER"]);
        Assert.Equal(_game.Marker, started.Environment[GameRecording.EnvironmentVariable]);
        Assert.Equal("Playing Demo", _play.Status);
        Assert.True(_play.CanPlay);
        Assert.True(_play.CanStop);
        Assert.Empty(_play.Problems);
    }

    [Fact]
    public void Plays_at_once_when_nothing_changed_since_its_last_build_and_builds_again_when_something_did()
    {
        var first = _game.PlayThroughBuild();
        _play.Stop();
        Assert.False(_play.CanStop);
        Until(PlayState.Stopped, "the game to stop");
        Assert.True(first.Killed);
        Assert.Equal("Stopped.", _play.Status);

        _play.Play();
        Until(PlayState.Playing, "the game to start again");
        Assert.Equal(3, _game.Programs.Started.Count);
        Assert.Equal(_game.PlayedExe, _game.Programs.Last.Command.FileName);

        Stop();
        _game.WriteFile("src/Demo/Program.cs", "// the game, changed");
        Assert.Equal("dotnet", _game.StartBuild().Command.FileName);
    }

    [Fact]
    public void Builds_again_when_the_last_build_is_gone_though_nothing_changed()
    {
        _game.PlayThroughBuild();
        Stop();

        File.Delete(_game.Exe);

        Assert.Equal("dotnet", _game.StartBuild().Command.FileName);
    }

    [Fact]
    public void Shows_a_failed_builds_errors_once_each_and_starts_no_game()
    {
        string source = _game.Path_("src/Demo/Program.cs");
        string project = _game.Path_("src/Demo/Demo.csproj");

        End(
            _game.StartBuild(),
            1,
            $"{source}(12,5): warning CS0168: The variable 'error' is declared but never used [{project}]",
            $"{source}(14,9): error CS1002: ; expected [{project}]",
            $"{source}(14,9): error CS1002: ; expected [{project}]",
            "MSBUILD : error MSB1009: Project file does not exist.");

        Assert.Equal("The build failed.", _play.Status);
        Assert.Equal(
            [Path.Combine("src", "Demo", "Program.cs") + "(14,9): error CS1002: ; expected", "MSBUILD : error MSB1009: Project file does not exist."],
            _play.Problems);
        Assert.Single(_game.Programs.Started);
        Assert.True(_play.CanPlay);

        // The next Play starts clean.
        _play.Play();
        Assert.Empty(_play.Problems);
    }

    [Fact]
    public void Shows_the_last_a_failed_build_said_when_it_named_no_error()
    {
        End(_game.StartBuild(), 1, "The build stopped unexpectedly.", "");

        Assert.Equal(["The build stopped unexpectedly."], _play.Problems);
    }

    [Fact]
    public void Says_so_when_a_build_that_succeeded_left_no_game_where_the_launcher_file_says()
    {
        End(_game.StartBuild(), 0);

        Assert.Equal("The build made no game.", _play.Status);
        Assert.Contains("src/Demo/bin/editor/bin/Demo/debug/Demo", Assert.Single(_play.Problems));
    }

    [Fact]
    public void Says_so_when_the_build_cant_be_started_at_all()
    {
        _game.Programs.Missing = "dotnet";

        _play.Play();
        Until(PlayState.Stopped, "the build to fail to start");

        Assert.Equal("Couldn't start dotnet.", _play.Status);
        Assert.Single(_play.Problems);
    }

    [Fact]
    public void Stops_a_build_that_is_running()
    {
        _game.StartBuild();

        Stop();

        Assert.True(_game.Programs.Last.Killed);
        Assert.Equal("Stopped.", _play.Status);
        Assert.Single(_game.Programs.Started);
        Assert.Empty(_play.Problems);
    }

    [Fact]
    public void Stops_before_anything_was_started_when_stop_comes_at_once()
    {
        _play.Play();
        Stop();
        Thread.Sleep(50);
        _play.Update();

        Assert.Empty(_game.Programs.Started);
        Assert.Equal("Stopped.", _play.Status);
    }

    [Fact]
    public void Stops_the_game_and_starts_it_again_when_play_is_pressed_while_it_plays()
    {
        var first = _game.PlayThroughBuild();

        _play.Play();
        Until(() => _game.Programs.Started.Count == 3 && _play.State == PlayState.Playing, "the game to start again");

        Assert.True(first.Killed);
        Assert.False(_game.Programs.Last.Killed);
        Assert.Equal(_game.PlayedExe, _game.Programs.Last.Command.FileName);
        Assert.Equal("Playing Demo", _play.Status);
    }

    [Fact]
    public void Builds_the_game_and_starts_it_in_a_scene_and_as_usual_again_with_the_next_play()
    {
        using var game = new TempGame(TempGame.LauncherWithScene);
        var play = game.Play;

        play.PlayScene("props/torch");
        Assert.Equal("props/torch", play.Scene);
        TempGame.Until(play, () => game.Programs.Started.Count == 1, "the build to start");
        Assert.Equal("dotnet", game.Programs.Last.Command.FileName);
        game.MakeExe();
        game.Programs.Last.Exit(0);
        TempGame.Until(play, () => play.State == PlayState.Playing, "the game to start");

        var inScene = game.Programs.Last;
        Assert.Equal(game.PlayedExe, inScene.Command.FileName);
        Assert.Equal(["--fast", "--scene", "props/torch"], inScene.Command.Arguments);
        Assert.Equal("Playing Demo in props/torch", play.Status);
        Assert.Equal("props/torch", play.Scene);

        play.Play();
        Assert.Null(play.Scene);
        TempGame.Until(play, () => game.Programs.Started.Count == 3 && play.State == PlayState.Playing, "the game to start again");

        Assert.True(inScene.Killed);
        Assert.Empty(game.Programs.Last.Command.Arguments);
        Assert.Equal("Playing Demo", play.Status);
        Assert.Null(play.Scene);
    }

    [Fact]
    public void Stops_a_game_that_plays_and_starts_it_in_the_scene()
    {
        using var game = new TempGame(TempGame.LauncherWithScene);
        var play = game.Play;
        var usual = game.PlayThroughBuild();

        foreach (string scene in new[] { "crypt", "props/torch" })
        {
            var before = game.Programs.Last;
            int started = game.Programs.Started.Count;
            play.PlayScene(scene);
            TempGame.Until(play, () => game.Programs.Started.Count == started + 1 && play.State == PlayState.Playing, "the game to start in the scene");

            Assert.True(before.Killed);
            Assert.Equal(["--fast", "--scene", scene], game.Programs.Last.Command.Arguments);
        }

        play.Stop();
        TempGame.Until(play, () => play.State == PlayState.Stopped, "the game to stop");
        Assert.True(usual.Killed);
        Assert.Null(play.Scene);
    }

    [Fact]
    public void Keeps_to_what_is_being_built_when_a_scene_is_asked_for_meanwhile()
    {
        using var game = new TempGame(TempGame.LauncherWithScene);
        var build = game.StartBuild();

        game.Play.PlayScene("crypt");
        game.MakeExe();
        build.Exit(0);
        TempGame.Until(game.Play, () => game.Play.State == PlayState.Playing, "the game to start");

        Assert.Empty(game.Programs.Last.Command.Arguments);
        Assert.Null(game.Play.Scene);
    }

    [Fact]
    public void Says_what_to_add_to_the_launcher_file_of_a_game_that_cant_be_started_in_a_scene_and_starts_nothing()
    {
        string? cant = _play.CantPlayScene("crypt");
        _play.PlayScene("crypt");
        _play.Update();

        Assert.Contains("\"starts\": { \"scene\": [\"--scene\", \"{scene}\"] }", cant);
        Assert.Contains(GameProfile.FileName, cant);
        Assert.Equal(PlayState.Stopped, _play.State);
        Assert.Empty(_game.Programs.Started);

        using var game = new TempGame(TempGame.LauncherWithScene);
        Assert.Null(game.Play.CantPlayScene("crypt"));
        Assert.Equal("Open a scene to run it.", game.Play.CantPlayScene(null));
        Assert.Equal("Open a project to play its game.", GamePlay.For(null, _game.Programs).CantPlayScene("crypt"));
    }

    [Fact]
    public void Notices_when_the_game_is_closed_and_shows_what_it_last_said_when_it_failed()
    {
        End(_game.PlayThroughBuild(), 0, "Loaded 3 catalogs.");
        Assert.Equal("Demo was closed.", _play.Status);
        Assert.Empty(_play.Problems);

        _play.Play();
        Until(PlayState.Playing, "the game to start again");
        End(_game.Programs.Last, 134, "Loaded 3 catalogs.", "Unhandled exception. System.InvalidOperationException: No world.", "   at Demo.Program.Main()");

        Assert.Equal("Demo stopped with exit code 134.", _play.Status);
        Assert.Equal(["Loaded 3 catalogs.", "Unhandled exception. System.InvalidOperationException: No world.", "at Demo.Program.Main()"], _play.Problems);
    }

    [Fact]
    public void Records_by_naming_a_video_in_the_marker_the_game_watches_and_ends_by_taking_it_away()
    {
        Assert.Equal("Play the game to record it.", _play.CantRecord);
        _play.ToggleRecording();
        Assert.False(File.Exists(_game.Marker));

        _game.PlayThroughBuild();
        Assert.Null(_play.CantRecord);
        _play.ToggleRecording();

        string video = _game.Path_("out/recordings/2026-12-22_14-03-10.mp4");
        Assert.True(_play.Recording);
        Assert.Equal([video, "60", "0"], File.ReadAllLines(_game.Marker));
        Assert.True(Directory.Exists(Path.GetDirectoryName(video)));
        Assert.Equal("Recording out/recordings/2026-12-22_14-03-10.mp4", _play.Status);

        _play.ToggleRecording();

        Assert.False(_play.Recording);
        Assert.False(File.Exists(_game.Marker));
        Assert.Equal("Recorded out/recordings/2026-12-22_14-03-10.mp4", _play.Status);
        Assert.Equal(PlayState.Playing, _play.State);
    }

    [Fact]
    public void Does_not_record_without_ffmpeg_and_says_how_to_get_it()
    {
        var play = _game.Open(ffmpeg: false);
        _game.PlayThroughBuild(play);

        play.ToggleRecording();

        Assert.False(play.Recording);
        Assert.False(File.Exists(_game.Marker));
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
        var running = _game.PlayThroughBuild();
        _play.ToggleRecording();

        // The game keeps this file for as long as it has the video open.
        File.WriteAllText(_game.Marker + ".open", "");
        _play.Stop();
        for (int i = 0; i < 20; i++)
        {
            _play.Update();
            Thread.Sleep(2);
        }

        Assert.Equal(PlayState.Stopping, _play.State);
        Assert.False(running.Killed, "The game should still be finishing its video.");
        Assert.False(File.Exists(_game.Marker), "The marker goes at once, which is what tells the game to finish.");

        File.Delete(_game.Marker + ".open");
        Until(PlayState.Stopped, "the game to stop");

        Assert.True(running.Killed);
        Assert.False(_play.Recording);
    }

    [Fact]
    public void Notices_when_the_game_ends_the_recording_by_itself()
    {
        _game.PlayThroughBuild();
        _play.ToggleRecording();

        File.Delete(_game.Marker);
        _play.Update();

        Assert.False(_play.Recording);
        Assert.StartsWith("The game ended the recording", _play.Status);
        Assert.EndsWith("out/recordings/2026-12-22_14-03-10.mp4", _play.Status);
        Assert.Equal(PlayState.Playing, _play.State);
    }

    [Fact]
    public void Clears_a_marker_left_behind_before_it_starts_the_game_and_ends_a_recording_when_the_game_goes()
    {
        _game.WriteFile(_game.Marker, "left behind by an editor that was closed mid-video");

        var running = _game.PlayThroughBuild();
        Assert.False(File.Exists(_game.Marker));

        _play.ToggleRecording();
        End(running, 0);

        Assert.False(_play.Recording);
        Assert.False(File.Exists(_game.Marker));
    }

    [Fact]
    public void Ends_the_game_with_the_editor()
    {
        var running = _game.PlayThroughBuild();

        _play.Dispose();

        Assert.True(running.Killed);
    }

    [Fact]
    public void Lets_the_game_play_on_until_the_next_one_is_built()
    {
        var first = _game.PlayThroughBuild();
        _game.WriteFile("src/Demo/Program.cs", "// changed");

        var build = _game.StartBuild();
        Assert.Equal("msbuild", build.Command.Arguments[0]);
        Assert.Equal(PlayState.Playing, _play.State);
        Assert.False(_play.CanPlay);
        Assert.True(_play.CanStop);
        Assert.False(first.Killed);

        build.Exit(0);
        Until(() => _game.Programs.Started.Count == 4 && _play.State == PlayState.Playing, "the new game to start");
        Assert.True(first.Killed);
        Assert.True(_play.CanPlay);
    }

    [Fact]
    public void Builds_everything_when_building_what_changed_fails_and_keeps_the_game_that_plays_when_that_fails_too()
    {
        var first = _game.PlayThroughBuild();
        _game.WriteFile("src/Demo/Program.cs", "half a line");
        var quick = _game.StartBuild();
        quick.Say("Program.cs(1,1): error CS0001: from the quick build");
        quick.Exit(1);
        Until(() => _game.Programs.Started.Count == 4, "the build of everything");
        Assert.Equal("build", _game.Programs.Last.Command.Arguments[0]);
        _game.Programs.Last.Say("Program.cs(1,1): error CS1002: ; expected");
        _game.Programs.Last.Exit(1);
        Until(() => _play.CanPlay, "the build to have failed");

        Assert.Equal(PlayState.Playing, _play.State);
        Assert.False(first.Killed);
        Assert.Equal("The build failed. Demo plays on as it was.", _play.Status);
        Assert.Equal(["Program.cs(1,1): error CS1002: ; expected"], _play.Problems);

        // The next one works.
        _game.StartBuild().Exit(0);
        Until(() => _game.Programs.Started.Count == 6 && _play.State == PlayState.Playing, "the new game to start");
        Assert.True(first.Killed);
    }

    [Fact]
    public void Stops_the_game_and_the_build_of_the_next_one_together()
    {
        var first = _game.PlayThroughBuild();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        var build = _game.StartBuild();

        Stop();

        Assert.True(first.Killed);
        Assert.True(build.Killed);
        Assert.True(_play.CanPlay);
        Assert.Equal("dotnet", _game.StartBuild().Command.FileName);
    }

    [Fact]
    public void Starts_the_next_game_when_the_one_that_played_was_closed_meanwhile()
    {
        var first = _game.PlayThroughBuild();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        var build = _game.StartBuild();
        first.Exit(0);
        Until(PlayState.Building, "the editor to notice");

        build.Exit(0);
        Until(PlayState.Playing, "the new game to start");
        Assert.Equal(4, _game.Programs.Started.Count);

        // Also when both end at the same moment.
        _game.WriteFile("src/Demo/Program.cs", "// changed again");
        _game.StartBuild().Exit(0);
        _game.Programs.Started[3].Exit(0);
        Until(() => _game.Programs.Started.Count == 6 && _play.State == PlayState.Playing, "the next game to start");
    }

    [Fact]
    public void Says_how_long_it_took_once_the_games_window_shows()
    {
        var running = _game.PlayThroughBuild();
        _play.Update();
        Assert.DoesNotContain(_play.Log.Lines, line => line.Text.Contains("window showed"));

        running.HasWindow = true;
        Until(() => _play.Log.Lines.Any(line => line.Text.StartsWith("Demo's window showed ", StringComparison.Ordinal)), "the time in the log");
        Assert.Equal("Playing Demo", _play.Log.Said?.Text);
    }
}
