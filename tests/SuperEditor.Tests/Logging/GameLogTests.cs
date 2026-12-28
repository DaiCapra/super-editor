using SuperEditor.Logging;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Logging;

/// <summary>What Play writes to the log.</summary>
public class GameLogTests
{
    private static LogLine Said(string text, bool problem = false) => new(LogKind.Editor, text, problem);

    private static void UntilStopped(TempGame game) =>
        TempGame.Until(game.Play, () => game.Play.State == PlayState.Stopped, "it to stop");

    [Fact]
    public void Has_what_the_build_and_the_game_say_in_order_between_what_the_editor_says()
    {
        using var game = new TempGame();
        var build = game.StartBuild();
        build.Say("Program.cs(3,5): warning CS0168: The variable 'x' is declared but never used");
        build.Say("");
        build.Say("Build succeeded.");
        game.MakeExe();
        build.Exit(0);
        TempGame.Until(game.Play, () => game.Play.State == PlayState.Playing, "the game to start");
        game.Programs.Last.Say("Loaded 3 catalogs.");
        game.Programs.Last.Say("   at Demo.Program.Main()");
        game.Programs.Last.Exit(0);
        UntilStopped(game);

        Assert.Equal(
            [
                Said("Looking for what changed in Demo…"),
                Said("Building Demo…"),
                new LogLine(LogKind.Build, "Program.cs(3,5): warning CS0168: The variable 'x' is declared but never used"),
                new LogLine(LogKind.Build, "Build succeeded."),
                Said("Playing Demo"),
                new LogLine(LogKind.Game, "Loaded 3 catalogs."),
                new LogLine(LogKind.Game, "   at Demo.Program.Main()"),
                Said("Demo was closed."),
            ],
            game.Play.Log.Lines.Untimed());
    }

    [Fact]
    public void Marks_a_failed_builds_errors_and_says_that_it_failed()
    {
        using var game = new TempGame();
        var build = game.StartBuild();
        string error = $"{game.Path_("src/Demo/Program.cs")}(14,9): error CS1002: ; expected [{game.Path_("src/Demo/Demo.csproj")}]";
        build.Say(error);
        build.Say(error);
        build.Say("    1 Error(s)");
        build.Exit(1);
        UntilStopped(game);

        // The file is counted from the project's folder, and an error the build says twice is there twice, as it was said.
        var marked = new LogLine(LogKind.Build, Path.Combine("src", "Demo", "Program.cs") + "(14,9): error CS1002: ; expected", Problem: true);
        Assert.Equal(
            [marked, marked, new LogLine(LogKind.Build, "1 Error(s)"), Said("The build failed.", problem: true)],
            game.Play.Log.Lines.Skip(2).Untimed());
    }

    [Fact]
    public void Marks_a_game_that_failed_and_not_one_that_was_stopped()
    {
        using var game = new TempGame();
        game.PlayThroughBuild().Exit(3);
        UntilStopped(game);
        Assert.Equal(Said("Demo stopped with exit code 3.", problem: true), game.Play.Log.Lines[^1].Untimed());

        game.Play.Play();
        TempGame.Until(game.Play, () => game.Play.State == PlayState.Playing, "the game to start again");
        game.Play.Stop();
        UntilStopped(game);
        Assert.Equal([Said("Stopping…"), Said("Stopped.")], game.Play.Log.Lines.TakeLast(2).Untimed());
    }

    [Fact]
    public void Marks_a_build_that_couldnt_start_and_one_that_made_no_game()
    {
        using var game = new TempGame();
        game.StartBuild().Exit(0);
        UntilStopped(game);
        Assert.Equal(Said("The build made no game.", problem: true), game.Play.Log.Lines[^1].Untimed());

        // Why is in the log too, over the line that sums it up.
        Assert.Equal(Said(Assert.Single(game.Play.Problems), problem: true), game.Play.Log.Lines[^2].Untimed());
        Assert.StartsWith("There's no ", game.Play.Log.Lines[^2].Text);

        game.Programs.Missing = "dotnet";
        game.Play.Play();
        UntilStopped(game);
        Assert.Equal(Said("Couldn't start dotnet.", problem: true), game.Play.Log.Lines[^1].Untimed());
        Assert.Equal(Said(Assert.Single(game.Play.Problems), problem: true), game.Play.Log.Lines[^2].Untimed());
    }

    [Fact]
    public void Says_what_became_of_a_recording_and_marks_one_that_couldnt_start()
    {
        using var game = new TempGame();
        game.PlayThroughBuild();
        game.Play.ToggleRecording();
        game.Play.ToggleRecording();
        Assert.Equal(
            [Said("Recording out/recordings/2026-12-22_14-03-10.mp4"), Said("Recorded out/recordings/2026-12-22_14-03-10.mp4")],
            game.Play.Log.Lines.TakeLast(2).Untimed());

        var without = game.Open(ffmpeg: false);
        without.Play();
        TempGame.Until(without, () => without.State == PlayState.Playing, "the game to start");
        without.ToggleRecording();
        Assert.Contains("ffmpeg", without.Log.Lines[^1].Text);
        Assert.True(without.Log.Lines[^1].Problem);
    }

    [Fact]
    public void Writes_to_the_log_it_is_given()
    {
        using var game = new TempGame();
        var log = new EditorLog();
        var play = GamePlay.For(game.Root, game.Programs, game.StateFolder, log);
        Assert.Same(log, play.Log);

        play.Play();
        Assert.Equal("Looking for what changed in Demo…", Assert.Single(log.Lines).Text);
    }
}
