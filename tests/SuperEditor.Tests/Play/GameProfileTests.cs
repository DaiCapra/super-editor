using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public class GameProfileTests
{
    [Fact]
    public void Reads_what_the_launcher_file_says_with_full_paths_and_allows_comments_and_trailing_commas()
    {
        using var game = new TempGame();

        var (profile, problem) = GameProfile.Read(game.Root);

        Assert.Null(problem);
        Assert.NotNull(profile);
        Assert.Equal("Demo", profile.Name);
        Assert.Equal(game.Path_("src/Demo/Demo.csproj"), profile.Project);
        Assert.Equal(game.Path_("src/Demo"), profile.GameFolder);
        Assert.Equal([game.Path_("src/Lib/Lib.csproj")], profile.Libraries);
        Assert.Equal([game.Path_("data")], profile.SourceFolders);
        Assert.Equal([game.Path_("data/downloads")], profile.SourceExcludes);
        Assert.Null(profile.EngineFolder);
        Assert.Equal(game.Path_("out/recordings"), profile.RecordFolder);
        Assert.Equal("src/Demo/Program.cs", profile.FromRoot(game.Path_("src/Demo/Program.cs")));
    }

    [Fact]
    public void Starts_the_game_quickly_as_the_launcher_does_unless_it_only_has_a_usual_start()
    {
        using var quick = new TempGame();
        using var usual = new TempGame("""{ "name": "Demo", "gameProject": "Demo.csproj", "starts": { "normal": ["--menu"] } }""");
        using var plain = new TempGame("""{ "name": "Demo", "gameProject": "Demo.csproj" }""");

        Assert.Equal(["--quick", "--seed", "7"], quick.Play.Profile!.StartArguments);
        Assert.Equal(["--menu"], usual.Play.Profile!.StartArguments);
        Assert.Empty(plain.Play.Profile!.StartArguments);
    }

    [Fact]
    public void Starts_the_game_in_a_scene_with_its_name_in_the_place_the_launcher_file_has_for_it()
    {
        using var game = new TempGame(TempGame.LauncherWithScene);
        using var glued = new TempGame("""{ "name": "Demo", "gameProject": "Demo.csproj", "starts": { "normal": ["--menu"], "Scene": ["--open={scene}"] } }""");

        Assert.Equal(["--fast", "--scene", "props/torch"], game.Play.Profile!.Arguments("props/torch"));
        Assert.Equal(["--open=my hall"], glued.Play.Profile!.Arguments("my hall"));

        // The entry for a scene isn't one of the usual starts, so they stay as they were.
        Assert.Empty(game.Play.Profile.Arguments(null));
        Assert.Equal(["--menu"], glued.Play.Profile.Arguments(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData(""", "starts": { "normal": [] }""")]
    [InlineData(""", "starts": { "scene": [] }""")]
    [InlineData(""", "starts": { "scene": "--scene {scene}" }""")]
    [InlineData(""", "starts": { "scene": ["--scene"] }""")]
    public void Has_no_start_in_a_scene_when_the_launcher_file_doesnt_say_where_its_name_goes(string starts)
    {
        using var game = new TempGame($$"""{ "name": "Demo", "gameProject": "Demo.csproj"{{starts}} }""");

        Assert.Null(game.Play.Profile!.SceneArguments);
    }

    [Fact]
    public void The_sample_can_be_started_in_a_scene_and_its_launcher_file_is_as_the_message_says_to_write_it()
    {
        var profile = GameProfile.Read(Repository.Sample).Profile!;

        Assert.Equal(["--scene", "props/torch"], profile.Arguments("props/torch"));
        Assert.Empty(profile.Arguments(null));

        using var written = new TempGame($$"""{ "name": "Demo", "gameProject": "Demo.csproj", {{GameProfile.SceneExample}} }""");
        Assert.Equal(profile.SceneArguments, written.Play.Profile!.SceneArguments);
    }

    [Fact]
    public void Names_the_program_after_the_project_and_looks_for_it_where_a_debug_build_leaves_it()
    {
        using var game = new TempGame("""{ "Name": "Demo", "GameProject": "src/Demo.Game/Demo.Game.csproj" }""");
        using var named = new TempGame("""{ "name": "Demo", "gameProject": "src/Demo/Demo.csproj", "exeName": "Play", "targetFramework": "net9.0" }""");

        var profile = game.Play.Profile!;
        string suffix = OperatingSystem.IsWindows() ? ".exe" : "";

        // Keys are read whatever their case, as the launcher reads them.
        Assert.Equal("Demo.Game", profile.ExeName);
        Assert.Equal(game.Path_("src/Demo.Game/bin/editor/bin/Demo.Game/debug/Demo.Game" + suffix), profile.Exe("Debug"));
        Assert.Equal(named.Path_("src/Demo/bin/editor/bin/Demo/debug/Play" + suffix), named.Play.Profile!.Exe("Debug"));

        // With no engine folder named, the game builds against the checkout beside it.
        Assert.Equal(Path.GetFullPath(Path.Combine(game.Root, "..", "super")), profile.EngineFolder);
        Assert.Null(profile.RecordFolder);
    }

    [Theory]
    [InlineData("""{ "name": "Demo" }""", "needs \"name\" and \"gameProject\"")]
    [InlineData("""{ "gameProject": "a.csproj" }""", "needs \"name\" and \"gameProject\"")]
    [InlineData("[]", "isn't an object")]
    [InlineData("{\n  \"name\": \"Demo\",\n  \"gameProject\": oops\n}", "at line 3")]
    public void Says_what_is_wrong_with_a_file_it_cant_use(string launcher, string expected)
    {
        using var game = new TempGame(launcher);

        var (profile, problem) = GameProfile.Read(game.Root);

        Assert.Null(profile);
        Assert.Contains(expected, problem);
        Assert.StartsWith(GameProfile.FileName, problem);
    }

    [Fact]
    public void Finds_the_project_from_any_folder_inside_it_and_none_from_outside()
    {
        using var game = new TempGame();
        using var other = new TempProject();

        Assert.Equal(game.Root, GameProfile.FindRoot(game.Path_("src/Demo")));
        Assert.Equal(game.Root, GameProfile.FindRoot(game.Root));
        Assert.Null(GameProfile.FindRoot(other.Scenes));
    }
}
