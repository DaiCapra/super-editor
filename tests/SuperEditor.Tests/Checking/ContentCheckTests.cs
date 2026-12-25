using System.Text;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Checking;

/// <summary>A check of a game's content, with stand-ins for the build and the game. Each test says what those print.</summary>
public sealed class ContentCheckTests : IDisposable
{
    private const string Axe = """{ "id": "axe", "chopPower": 30, "tags": ["wood", 4], "foo": 1 }""";
    private const string AxeFile = "content/items/axe.json";
    private const string SchemaFile = "content/.schemas/items.schema.json";

    private const string Schema = """
        { "type": "object", "properties": { "id": { "type": "string" }, "name": { "type": "string", "default": "" }, "chopPower": { "type": "integer", "default": 1 },
          "tags": { "type": "array", "items": { "type": "string" }, "default": [] } } }
        """;

    private static readonly string[] Mistakes =
    [
        "items/axe.json:2: chopPower must be from 0 to 10",
        "items/axe.json:3: tags[1] must be text",
        "items/axe.json:4: foo is not a field of Item",
    ];

    private readonly TempGame _game = new();
    private readonly ContentCheck _check;

    public ContentCheckTests()
    {
        _game.WriteFile("content/scenes/yard.json", """{ "entities": {} }""");
        _game.WriteFile(AxeFile, Axe);
        _game.WriteFile(SchemaFile, Schema);
        _check = new ContentCheck(_game.Play, SceneSession.Start(_game.Root));
    }

    public void Dispose()
    {
        _check.Dispose();
        _game.Dispose();
    }

    private void Until(Func<bool> done, string what) => TempGame.Until(_game.Play, done, what, () =>
    {
        _check.Update();
        _game.Play.Update();
    });

    /// <summary>Leaves what a build makes, with a Super that can check content or an older one.</summary>
    private void MakeGame(bool knows = true)
    {
        _game.MakeExe();
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(_game.Exe)!, "Super.dll"), Encoding.Unicode.GetBytes(knows ? "MZ--check-content" : "MZ--bake"));
    }

    /// <summary>Begins a check and lets its build succeed, so that the game is looking at its content.</summary>
    private FakeProgram Begin(bool schemas = false)
    {
        int before = _game.Programs.Started.Count;
        Assert.True((schemas ? _check.RefreshSchemas() : _check.Check()).Ok);
        Until(() => _game.Programs.Started.Count > before, "the build or the game to start");
        if (_game.Programs.Last.Command.FileName == "dotnet")
        {
            MakeGame();
            _game.Programs.Last.Exit(0);
            Until(() => _game.Programs.Started.Count > before + 1, "the game to start");
        }

        return _game.Programs.Last;
    }

    private CommandResult End(FakeProgram program, int code, params string[] printed)
    {
        foreach (string line in printed)
        {
            program.Say(line);
        }

        program.Exit(code);
        Until(() => !_check.Running, "the check to end");
        return _check.Answer!;
    }

    [Fact]
    public void Builds_the_game_and_runs_it_without_a_window_and_says_that_nothing_is_wrong()
    {
        var game = Begin();
        Assert.Equal((_game.Exe, _game.Root), (game.Command.FileName, game.Command.WorkingDirectory));
        Assert.Equal(["--check-content"], game.Command.Arguments);
        Assert.False(_check.Check().Ok);

        Assert.Equal(new CommandResult(true, "No mistakes in items."), End(game, 0, "Hello from the game", "No mistakes in items."));
        Assert.Empty(_check.Problems);

        Begin();
        Assert.Equal(3, _game.Programs.Started.Count); // Nothing changed, so it isn't built again.
    }

    [Fact]
    public void Lists_what_the_game_finds_by_the_files_names_in_the_project()
    {
        var answer = End(Begin(), 1, ["Hello from the game", .. Mistakes, "models/x.glb isn't in the cooked content"]);

        Assert.False(answer.Ok);
        Assert.Equal(
            ["Demo has 4 problems in its content.", .. Mistakes.Select(line => "content/" + line), "models/x.glb isn't in the cooked content"],
            answer.Text.Split('\n'));
        Assert.Equal(3, _check.Of(AxeFile).Count());
        Assert.Equal("Demo has 4 problems in its content.", _game.Play.Log.Said?.Text);
    }

    [Fact]
    public void Says_when_the_game_stopped_before_it_had_looked_at_everything()
    {
        const string Stopped = "The game stopped while it was loading, so what it loads after that wasn't checked and the schemas weren't written: the last problem above";
        var game = Begin();
        game.SayError(Stopped);
        Assert.EndsWith(Stopped, End(game, 1, Mistakes[0]).Text);
        Assert.Equal(2, _check.Problems.Count);

        game = Begin();
        game.SayError("Unhandled exception. No GPU.");
        Assert.Equal("Demo stopped with exit code 134 before its content was checked.\nUnhandled exception. No GPU.", End(game, 134).Text);
    }

    [Fact]
    public void Shows_a_file_the_build_cant_read_as_a_problem_and_any_other_error_as_the_builds()
    {
        _check.Check();
        Until(() => _game.Programs.Started.Count == 1, "the build to start");
        string file = _game.Path_(AxeFile);
        Assert.Equal(
            "Demo has 1 problem in its content.\ncontent/items/axe.json:3: ',' is wrong.",
            End(_game.Programs.Last, 1, $"{file}(3): error SUPER001: ',' is wrong. LineNumber: 2 | BytePositionInLine: 14. [{_game.Path_("src/Demo/Demo.csproj")}]").Text);

        _check.Check();
        Until(() => _game.Programs.Started.Count == 2, "the next build to start");
        Assert.StartsWith("The build failed.\n", End(_game.Programs.Last, 1, $"{_game.Path_("src/Demo/Program.cs")}(3,4): error CS1002: ; expected").Text);
        Assert.Null(Assert.Single(_check.Problems).File);
    }

    [Fact]
    public void Never_runs_a_game_whose_super_would_open_a_window_instead()
    {
        _check.Check();
        Until(() => _game.Programs.Started.Count == 1, "the build to start");
        MakeGame(knows: false);

        Assert.Contains("can't check content yet", End(_game.Programs.Last, 0).Text);
        Assert.Single(_game.Programs.Started);
    }

    [Fact]
    public void Takes_turns_with_play()
    {
        var build = _game.StartBuild();
        _check.Check();
        for (int i = 0; i < 50; i++)
        {
            _check.Update();
            _game.Play.Update();
            Thread.Sleep(2);
        }

        Assert.Single(_game.Programs.Started);

        // Play's build is good for both, and the two then run side by side.
        MakeGame();
        build.Exit(0);
        Until(() => _game.Programs.Started.Count == 3, "both to start");
        End(_game.Programs.Started.Single(program => program.Command.Arguments.Contains("--check-content")), 0, "No mistakes in items.");
        Assert.Equal(PlayState.Playing, _game.Play.State);

        _game.WriteFile("src/Demo/Program.cs", "// changed");
        _check.Check();
        Until(() => !_check.Running, "the check to end");
        Assert.Contains("can't be built while it plays", _check.Answer!.Text);
        Assert.Equal(3, _game.Programs.Started.Count);
    }

    [Fact]
    public void Play_waits_for_the_build_of_a_check()
    {
        _check.Check();
        Until(() => _game.Programs.Started.Count == 1, "the build to start");
        _game.Play.Play();
        for (int i = 0; i < 50; i++)
        {
            _check.Update();
            _game.Play.Update();
            Thread.Sleep(2);
        }

        Assert.Single(_game.Programs.Started);

        MakeGame();
        _game.Programs.Last.Exit(0);
        Until(() => _game.Programs.Started.Count == 2, "the game to be checked");
        End(_game.Programs.Last, 0);
        Until(() => _game.Play.State == PlayState.Playing, "the game to play");
        Assert.Equal(3, _game.Programs.Started.Count);
    }

    [Fact]
    public void Refreshing_the_schemas_says_which_changed_and_mistakes_dont_stop_it()
    {
        Assert.Equal(new CommandResult(true, "The schemas were up to date."), End(Begin(schemas: true), 0, "No mistakes in items."));

        var game = Begin(schemas: true);
        _game.WriteFile(SchemaFile, "{}");
        _game.WriteFile("content/.schemas/recipes.schema.json", "{}");
        var answer = End(game, 1, Mistakes[0]);
        Assert.True(answer.Ok);
        Assert.StartsWith("Wrote content/.schemas/items.schema.json, content/.schemas/recipes.schema.json. Demo has 1 problem in its content.\n", answer.Text);

        game = Begin(schemas: true);
        game.SayError("The game stopped while it was loading, so what it loads after that wasn't checked and the schemas weren't written: no");
        Assert.False(End(game, 1).Ok);
        Assert.StartsWith("The schemas weren't written", _check.Answer!.Text);
    }

    [Fact]
    public void A_problem_goes_once_its_field_is_changed_and_is_back_when_that_is_undone()
    {
        End(Begin(), 1, [.. Mistakes, "items/axe.json:1: name is missing"]);
        string[] Fields()
        {
            _check.Refresh();
            return [.. _check.Problems.Select(problem => problem.Field!)];
        }

        _game.WriteFile(AxeFile, Axe.Replace("\"axe\",", "\"axe\", /* the same */"));
        Assert.Equal(["chopPower", "tags[1]", "foo", "name"], Fields());

        _game.WriteFile(AxeFile, Axe.Replace("30", "3").Replace(", \"foo\": 1", ", \"name\": \"Axe\""));
        Assert.Equal(["tags[1]"], Fields());

        _game.WriteFile(AxeFile, Axe);
        Assert.Equal(["chopPower", "tags[1]", "foo", "name"], Fields());

        File.Delete(_game.Path_(AxeFile));
        Assert.Empty(Fields());
    }

    [Fact]
    public void The_command_line_waits_for_the_game_and_fails_when_something_is_wrong()
    {
        var programs = new EndingPrograms(() => MakeGame());
        var output = new StringWriter { NewLine = "\n" };

        Assert.Equal(1, CommandLine.Run([_game.Root, "--do", "check"], output, programs));
        Assert.Equal($"Demo has 1 problem in its content.\ncontent/{Mistakes[0]}\n", output.ToString());
        Assert.Equal(0, CommandLine.Run([_game.Root, "--do", "schemas refresh"], output, programs));
    }

    [Fact]
    public void Shows_each_problem_beside_its_field_and_in_a_list_that_goes_to_its_record()
    {
        var session = SceneSession.Start(_game.Root);
        using var run = Editor.Start(session, _game.Play);
        var check = run.Game.Check;
        run.Click(ProblemsToggleId);
        Assert.Contains(run.ShownText, shown => shown.Text.StartsWith("Nothing has been checked yet."));

        run.Click(ProblemsPanel.CheckId);
        void RunUntil(Func<bool> done, string what) => TempGame.Until(_game.Play, done, what, () => run.Ticks(1));
        RunUntil(() => _game.Programs.Started.Count == 1, "the build to start");
        run.Game.Panels.ShowProblems(false);
        MakeGame();
        _game.Programs.Last.Exit(0);
        RunUntil(() => _game.Programs.Started.Count == 2, "the game to start");
        foreach (string line in Mistakes)
        {
            _game.Programs.Last.Say(line);
        }

        _game.Programs.Last.Exit(1);
        RunUntil(() => !check.Running, "the check to end");
        run.Ticks(3);

        // They show by themselves, and one click further is the record with them in its form.
        Assert.True(run.Game.Panels.ProblemsOpen);
        Assert.Equal(EditorLayout.SceneView(run.ScreenSize.X, run.ScreenSize.Y, bottomOpen: true), run.Game.Viewport.Pane);
        Assert.True(run.Shows("content/items/axe.json:2"));
        run.Click(ProblemsPanel.RowId(0));
        run.Ticks(3);
        Assert.Equal(AxeFile, run.Game.Records.Selected);
        Assert.True(run.Has("refused:chopPower"));
        Assert.True(run.Has("refused:tags[1]"));
        Assert.False(run.Has("refused:name"));
        float form = run.FrameOf("record-problems").X;
        Assert.Single(run.ShownText, shown => shown.Text == "foo is not a field of Item" && shown.Frame.X >= form);

        // Setting the field takes its problem away, and undo brings it back.
        run.Game.Commands.Run("set items/axe chopPower 3");
        run.Ticks(20);
        Assert.False(run.Has("refused:chopPower"));
        Assert.Equal(2, check.Problems.Count);
        run.Game.Commands.Run("undo");
        run.Ticks(20);
        Assert.True(run.Has("refused:chopPower"));

        run.Game.Panels.ShowLog(true);
        Assert.False(run.Game.Panels.ProblemsOpen);
    }

    private const string ProblemsToggleId = "toggle-problems";

    /// <summary>A build that succeeds and a game that finds one mistake, both of which are done at once.</summary>
    private sealed class EndingPrograms(Action make) : IPrograms
    {
        public IRunningProgram Start(ProgramCommand command, Action<string> onLine, Action<string>? onError = null)
        {
            var program = new FakeProgram(command, onLine, onError ?? onLine);
            if (command.FileName == "dotnet")
            {
                make();
                program.Exit(0);
            }
            else
            {
                program.Say(Mistakes[0]);
                program.Exit(1);
            }

            return program;
        }
    }
}
