using System.Text.Json;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public sealed class BuildPlanTests : IDisposable
{
    private const string Launcher = """
        {
          "name": "Demo",
          "gameProject": "src/Demo/Demo.csproj",
          "libraryProjects": ["src/Base/Base.csproj", "src/Lib/Lib.csproj"],
          "sourceFolders": ["data", "content"],
          "engineFolder": "engine"%MORE%
        }
        """;

    private TempGame _game = Make();

    private GameProfile Profile => _game.Play.Profile!;

    public void Dispose() => _game.Dispose();

    private static TempGame Make(string more = "")
    {
        var game = new TempGame(Launcher.Replace("%MORE%", more));
        game.WriteFile("src/Base/Base.csproj", "<Project />");
        game.WriteFile("content/items/axe.json", "{}");
        game.WriteFile("engine/src/Super/Game.cs", "// the engine");
        return game;
    }

    /// <summary>Leaves what a build does: the game, what says how its content is cooked, and the list of what it was made of.</summary>
    private void Built(Dictionary<string, string[]>? only = null)
    {
        _game.MakeExe();
        string output = Path.GetDirectoryName(_game.Exe)!;
        Directory.CreateDirectory(Path.Combine(output, "content"));
        _game.WriteFile("engine/bin/super-cook.dll", "");
        string tool = _game.Path_("engine/bin/super-cook.dll");
        File.WriteAllText(Path.Combine(output, "content.dev.json"), JsonSerializer.Serialize(new { roots = new[] { _game.Path_("content") }, tool, target = "desktop", only }));
        GameBuild.KeepSources(Profile, SourceSnapshot.Of(Profile));
    }

    private BuildPlan Plan() => GameBuild.Look(Profile).GetAwaiter().GetResult().Plan;

    /// <summary>The projects a quick build builds, in order.</summary>
    private static string[] Projects(ProgramCommand build) =>
        [.. build.Writes!.Value.Text.Split('"').Where(part => part.EndsWith(".csproj")).Select(part => Path.GetFileNameWithoutExtension(part))];

    [Fact]
    public void Builds_everything_at_first_and_nothing_until_something_changes()
    {
        Assert.Equal(BuildSize.Everything, Plan().Size);
        Built();
        Assert.Equal(BuildSize.None, Plan().Size);

        File.Delete(_game.Exe);
        Assert.Equal(BuildSize.Everything, Plan().Size);
    }

    [Fact]
    public void Only_cooks_when_only_content_changed_came_or_went()
    {
        foreach (Action change in new Action[]
        {
            () => _game.WriteFile("content/items/axe.json", """{ "damage": 3 }"""),
            () => _game.WriteFile("content/scenes/yard.scene", "{}"),
            () => File.Delete(_game.Path_("content/items/axe.json")),
        })
        {
            Built();
            change();
            var plan = Plan();

            Assert.Equal(BuildSize.Content, plan.Size);
            Assert.Equal(
                [_game.Path_("engine/bin/super-cook.dll"), "--content", _game.Path_("content"), "--out", Profile.ContentFolder("Debug"), "--target", "desktop"],
                Assert.Single(plan.Steps).Arguments);
        }
    }

    [Theory]
    [InlineData("src/Demo/Program.cs", "Demo")]
    [InlineData("data/items.json", "Demo")]
    [InlineData("src/Lib/New.cs", "Lib Demo")]
    [InlineData("src/Base/New.cs", "Base Lib Demo")]
    [InlineData("content/stone.material.cs", "Demo")]
    public void Builds_only_the_project_that_changed_and_those_after_it(string file, string projects)
    {
        Built();
        _game.WriteFile(file, "// changed");
        var plan = Plan();

        Assert.Equal(BuildSize.Changed, plan.Size);
        var build = Assert.Single(plan.Steps);
        Assert.Equal(projects, string.Join(' ', Projects(build)));
        Assert.Contains("-p:BuildProjectReferences=false", build.Arguments);
        Assert.Equal(build.Writes!.Value.File, build.Arguments[1]);
    }

    [Theory]
    [InlineData("engine/src/Super/Game.cs", "the engine's Game.cs changed")]
    [InlineData("src/Lib/Lib.csproj", "src/Lib/Lib.csproj changed")]
    [InlineData("Directory.Build.props", "Directory.Build.props changed")]
    public void Builds_everything_when_the_engine_or_how_the_game_is_built_changed(string file, string why)
    {
        Built();
        _game.WriteFile(file, "<Project>changed</Project>");

        Assert.Equal((BuildSize.Everything, why), (Plan().Size, Plan().Why));
    }

    [Fact]
    public void Builds_everything_for_content_that_isnt_cooked_whole_and_for_a_game_with_fast_builds_off()
    {
        Built(only: new() { [_game.Path_("content")] = ["items/**"] });
        _game.WriteFile("content/items/axe.json", "[]  ");
        Assert.Equal(BuildSize.Everything, Plan().Size);

        _game.Dispose();
        _game = Make(""", "fastBuild": false """);
        Built();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Assert.Equal(BuildSize.Everything, Plan().Size);
    }

    [Fact]
    public void Cooks_apart_from_the_build_of_a_game_that_can_skip_its_cook_and_only_when_content_changed()
    {
        _game.Dispose();
        _game = Make(""", "skipCookProperty": "DemoSkipCook" """);
        Built();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Assert.Contains("DemoSkipCook=true", Assert.Single(Plan().Steps).Writes!.Value.Text);

        _game.WriteFile("content/items/axe.json", "[]  ");
        var plan = Plan();
        Assert.Equal(2, plan.Steps.Count);
        Assert.EndsWith("super-cook.dll", plan.Steps[1].Arguments[0]);
    }
}
