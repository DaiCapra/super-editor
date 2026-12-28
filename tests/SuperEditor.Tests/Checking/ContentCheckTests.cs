using System.Text;
using Super.Testing;
using SuperEditor.Checking;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Tests.Commands;
using SuperEditor.Tests.Play;
using SuperEditor.Docking;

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

    private const string Fix = "set items/axe chopPower 10";

    /// <summary>A scene with a mistake that only the editor knows, on the second line, and what that is.</summary>
    private const string Ghost = "{ \"entities\": {\n  \"hall\": { \"children\": { \"ghost\": { \"scene\": \"props/ghost\" } } } } }";
    private const string InGhost = "content/scenes/cellar.scene:2: \"ghost\" places props/ghost, which isn't among the scenes.";

    private readonly TempGame _game = new();

    /// <summary>Whether the game is made with a Super that reads scene files, and so looks for the mistakes in those itself.</summary>
    private bool _readsScenes;
    private readonly ContentCheck _check;

    public ContentCheckTests()
    {
        _game.WriteFile("content/scenes/yard.scene", """{ "entities": {} }""");
        _game.WriteFile(AxeFile, Axe);
        _game.WriteFile(SchemaFile, Schema);
        _check = new ContentCheck(_game.Play, SceneSession.Start(_game.Root));
    }

    public void Dispose()
    {
        _check.Dispose();
        _game.Dispose();
    }

    private void Step()
    {
        _check.Update();
        _game.Play.Update();
    }

    private void Until(Func<bool> done, string what) => TempGame.Until(_game.Play, done, what, Step);

    /// <summary>Gives another program time to start beside this many, which it mustn't.</summary>
    private void StaysAt(int programs)
    {
        for (int i = 0; i < 50; i++)
        {
            Step();
            Thread.Sleep(2);
        }

        Assert.Equal(programs, _game.Programs.Started.Count);
    }

    /// <summary>Leaves what a build makes, with a Super that can check content or an older one.</summary>
    private void MakeGame(bool knows = true)
    {
        _game.MakeExe();
        byte[] scenes = _readsScenes ? Encoding.UTF8.GetBytes("SceneComponentAttribute") : [];
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(_game.Exe)!, "Super.dll"), [.. Encoding.Unicode.GetBytes(knows ? "MZ--check-content" : "MZ--bake"), .. scenes]);
    }

    /// <summary>Begins a check and waits for what it starts first, which is the build unless there's nothing to build.</summary>
    private FakeProgram Start(bool schemas = false)
    {
        int before = _game.Programs.Started.Count;
        Assert.True(_check.Check(schemas).Ok);
        Until(() => _game.Programs.Started.Count > before, "the build or the game to start");
        return _game.Programs.Last;
    }

    /// <summary>Begins a check and lets its build succeed, so that the game is looking at its content.</summary>
    private FakeProgram Begin(bool schemas = false)
    {
        var first = Start(schemas);
        if (first.Command.FileName == "dotnet")
        {
            MakeGame();
            first.Exit(0);
            Until(() => _game.Programs.Last != first, "the game to start");
        }

        return _game.Programs.Last;
    }

    private CommandResult End(FakeProgram program, int code, params string[] printed)
    {
        Finish(program, code, printed);
        Until(() => !_check.Running, "the check to end");
        return _check.Answer!;
    }

    private static void Finish(FakeProgram program, int code, params string[] printed)
    {
        foreach (string line in printed)
        {
            program.Say(line);
        }

        program.Exit(code);
    }

    /// <summary>The editor on the game, after a check in which the game printed this.</summary>
    private HeadlessRun<EditorGame> Checked(params string[] printed)
    {
        End(Begin(), 0);
        var run = Editor.Start(SceneSession.Start(_game.Root), _game.Play);
        run.Game.Commands.Run("check");
        NextRun(run, 3, 1, printed);
        return run;
    }

    /// <summary>Waits for the editor to start the game once more, as this many programs in all, and lets it end.</summary>
    private void NextRun(HeadlessRun<EditorGame> run, int programs, int code, params string[] printed)
    {
        TempGame.Until(_game.Play, () => _game.Programs.Started.Count == programs, "the game to start", () => run.Ticks(1));
        Finish(_game.Programs.Last, code, printed);
        TempGame.Until(_game.Play, () => !run.Game.Check.Running, "the check to end", () => run.Ticks(1));
        run.Ticks(3);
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
        string file = _game.Path_(AxeFile);
        Assert.Equal(
            "Demo has 1 problem in its content.\ncontent/items/axe.json:3: ',' is wrong.",
            End(Start(), 1, $"{file}(3): error SUPER001: ',' is wrong. LineNumber: 2 | BytePositionInLine: 14. [{_game.Path_("src/Demo/Demo.csproj")}]").Text);

        Assert.StartsWith("The build failed.\n", End(Start(), 1, $"{_game.Path_("src/Demo/Program.cs")}(3,4): error CS1002: ; expected").Text);
        Assert.Null(Assert.Single(_check.Problems).File);
    }

    [Fact]
    public void Never_runs_a_game_whose_super_would_open_a_window_instead()
    {
        var build = Start();
        MakeGame(knows: false);

        Assert.Contains("can't check content yet", End(build, 0).Text);
        Assert.Single(_game.Programs.Started);
    }

    [Fact]
    public void Takes_turns_with_play()
    {
        var build = _game.StartBuild();
        _check.Check();
        StaysAt(1);

        // Play's build is good for both, and the two then run side by side.
        MakeGame();
        build.Exit(0);
        Until(() => _game.Programs.Started.Count == 3, "both to start");
        End(_game.Programs.Started.Single(program => program.Command.Arguments.Contains("--check-content")), 0, "No mistakes in items.");
        Assert.Equal(PlayState.Playing, _game.Play.State);

        // The game plays from a copy of its build, so a check can build beside it.
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Assert.Equal("dotnet", Start().Command.FileName);
        Assert.Equal(PlayState.Playing, _game.Play.State);
    }

    [Fact]
    public void Play_waits_for_the_build_of_a_check()
    {
        var build = Start();
        _game.Play.Play();
        StaysAt(1);

        MakeGame();
        build.Exit(0);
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
    public void A_rule_of_the_games_own_that_fails_is_a_problem_too()
    {
        const string Failed = "The rule FoodHeals failed on items/axe.json: InvalidOperationException: Oh no.";
        var game = Begin();
        game.SayError(Failed);
        Assert.Equal("Demo has 1 problem in its content.\n" + Failed, End(game, 1).Text);

        game = Begin();
        game.SayError(Failed);
        Assert.Equal([$"content/{Mistakes[0]}", Failed], End(game, 1, Mistakes[0]).Text.Split('\n').Skip(1));
    }

    [Fact]
    public void Prints_what_fixes_a_mistake_under_it_and_counts_that_as_none()
    {
        var answer = End(Begin(), 1, "Hello from the game", Mistakes[0], "    fix: " + Fix, Mistakes[1]);

        Assert.Equal(["Demo has 2 problems in its content.", $"content/{Mistakes[0]}", $"    fix: {Fix}", $"content/{Mistakes[1]}"], answer.Text.Split('\n'));
        Assert.Equal([Fix, null], _check.Problems.Select(problem => problem.Fix));
    }

    [Fact]
    public void A_mistake_in_a_scene_fails_a_check_the_game_finds_nothing_in()
    {
        _game.WriteFile("content/scenes/cellar.scene", Ghost);

        Assert.Equal(new CommandResult(false, $"Demo has 1 problem in its content.\n{InGhost}"), End(Begin(), 0, "No mistakes in items."));
        Assert.Equal("hall/ghost", Assert.Single(_check.Problems).Entity);
        Assert.Equal([$"content/{Mistakes[0]}", InGhost], End(Begin(), 1, Mistakes[0]).Text.Split('\n').Skip(1));

        // It keeps no schema from being written, and is still there after the game has written those.
        Assert.Equal(new CommandResult(true, $"The schemas were up to date. Demo has 1 problem in its content.\n{InGhost}"), End(Begin(schemas: true), 0));
        Assert.Single(_check.Problems);
    }

    [Fact]
    public void Mistakes_in_scenes_hide_no_game_that_didnt_get_to_look_at_its_content()
    {
        _game.WriteFile("content/scenes/cellar.scene", Ghost);

        string error = $"{_game.Path_(AxeFile)}(3): error SUPER001: ',' is wrong. [{_game.Path_("src/Demo/Demo.csproj")}]";
        Assert.Equal("Demo has 1 problem in its content.\ncontent/items/axe.json:3: ',' is wrong.", End(Start(), 1, error).Text);
        Assert.Equal("Demo stopped with exit code 1 before its content was checked.", End(Begin(), 1).Text);
        Assert.Equal("Demo stopped with exit code 134 before its content was checked.", End(Begin(), 134).Text);
    }

    [Fact]
    public void A_game_that_reads_scenes_has_the_last_word_on_them_and_a_mistake_is_listed_once()
    {
        _readsScenes = true;
        _game.WriteFile("content/scenes/cellar.scene", Ghost);

        var answer = End(
            Begin(), 1,
            Mistakes[0],
            "scenes/cellar.scene:2: hall/ghost scene props/ghost isn't one of the scenes",
            "scenes/cellar.scene:2: hall opens-with is not a component. The name is opensWith");

        Assert.Equal(
            [
                "Demo has 3 problems in its content.",
                "content/items/axe.json:2: chopPower must be from 0 to 10",
                "content/scenes/cellar.scene:2: hall/ghost scene props/ghost isn't one of the scenes",
                "content/scenes/cellar.scene:2: hall opens-with is not a component. The name is opensWith",
            ],
            answer.Text.Split('\n'));
        Assert.Equal([null, "hall/ghost", "hall"], _check.Problems.Select(problem => problem.Entity));

        // What the game lets pass is right, whatever the editor would say.
        Assert.Equal(new CommandResult(true, "No mistakes in items, scenes."), End(Begin(), 0, "No mistakes in items, scenes."));
        Assert.Empty(_check.Problems);
    }

    [Fact]
    public void The_editor_speaks_for_the_scenes_a_game_didnt_come_to_before_it_stopped()
    {
        const string Stopped = "The game stopped while it was loading, so what it loads after that wasn't checked and the schemas weren't written: no";
        const string InYard = "scenes/yard.scene:1: gate model must be text";
        _readsScenes = true;
        _game.WriteFile("content/scenes/cellar.scene", Ghost);
        _game.WriteFile("content/scenes/yard.scene", """{ "entities": { "gate": { "model": 4, "scene": "gone" } } }""");

        var game = Begin();
        game.SayError(Stopped);

        Assert.Equal(["content/" + InYard, Stopped, InGhost], End(game, 1, InYard).Text.Split('\n').Skip(1));
    }

    [Fact]
    public void A_click_on_a_mistake_the_game_found_in_a_scene_opens_it_with_the_entity_selected()
    {
        _readsScenes = true;
        _game.WriteFile("content/scenes/cellar.scene", Ghost);
        using var run = Checked("scenes/cellar.scene:2: hall/ghost scene props/ghost isn't one of the scenes");

        run.Click(ProblemsPanel.RowId(0));

        var scenes = run.Service<SceneSession>();
        Assert.Equal(("cellar", "hall/ghost", false), (scenes.Name, scenes.Selected, run.Game.Records.Showing));
    }

    [Fact]
    public void Checks_only_the_scenes_where_there_is_no_game()
    {
        using var project = TempProject.With(("yard", """{ "entities": {} }"""));
        using var play = GamePlay.For(project.Root, _game.Programs);
        using var run = Editor.Start(SceneSession.Start(project.Root), play);
        var check = run.Game.Check;
        CommandResult Answer()
        {
            Assert.True(run.Game.Commands.Run("check").Ok);
            TempGame.Until(play, () => !check.Running, "the scenes to be checked", () => run.Ticks(1));
            return check.Answer!;
        }

        run.Game.Panels.ShowProblems(true);
        run.Ticks(3);
        Assert.True(run.Shows("Nothing has been checked yet. There's no game here, so Check only looks for mistakes in the scenes."));
        Assert.True(Answer().Ok);
        Assert.EndsWith("Only the scenes were checked. They have no mistakes.", check.Answer!.Text);

        project.Write("cellar", Ghost);
        project.Write("yard", """{ "lights": {}, "entities": {} }""");
        Assert.False(Answer().Ok);
        Assert.EndsWith(
            $"Only the scenes were checked. They have 2 problems.\n{InGhost}\ncontent/scenes/yard.scene:1: \"lights\" isn't something a scene has. Its entities go under \"entities\".",
            check.Answer!.Text);
        run.Ticks(120); // The list of scenes is looked at only now and then.
        run.Click(ProblemsPanel.RowId(0));
        Assert.Equal(("cellar", "hall/ghost"), (run.Service<SceneSession>().Name, run.Service<SceneSession>().Selected));

        // The schemas are the game's to write, and nothing was started.
        Assert.False(run.Game.Commands.Run("schemas refresh").Ok);
        Assert.Empty(_game.Programs.Started);
    }

    [Fact]
    public void Says_that_only_the_scenes_were_checked_when_the_game_loads_no_data() =>
        Assert.Equal(
            new CommandResult(true, "The game loads no data, so only the scenes were checked. They have no mistakes."),
            End(Begin(), 0, "The game loads no data, so there's nothing to check."));

    [Fact]
    public void Checks_once_more_by_itself_however_much_was_fixed_and_not_while_the_game_plays()
    {
        var game = Begin();
        _check.CheckAgain();
        _check.CheckAgain();
        End(game, 1, Mistakes);
        Until(() => _game.Programs.Started.Count == 3, "the content to be checked again");
        Assert.True(_check.ByItself);
        End(_game.Programs.Last, 1, Mistakes[1]);
        Assert.Single(_check.Problems);
        StaysAt(3);

        _game.Play.Play();
        Until(() => _game.Play.State == PlayState.Playing, "the game to play");
        _check.CheckAgain();
        StaysAt(4);

        _game.Programs.Last.Exit(0);
        Until(() => _game.Programs.Started.Count == 5, "the content to be checked again");

        // One that ends early leaves what was found.
        _game.Programs.Last.SayError("No GPU.");
        Assert.StartsWith("Demo has 1 problem", End(_game.Programs.Last, 134).Text);
        Assert.Single(_check.Problems);
        Assert.Equal("The content couldn't be checked again. Demo stopped with exit code 134 before its content was checked.", _game.Play.Log.Said?.Text);
    }

    [Fact]
    public void A_click_on_fix_runs_the_command_and_has_the_content_checked_again()
    {
        using var run = Checked(Mistakes[0], "    fix: " + Fix, Mistakes[1]);
        Assert.False(run.Has(ProblemsPanel.FixId(1))); // The game knew none for that one.

        run.Click(ProblemsPanel.FixId(0));
        Assert.Equal(Axe.Replace("30", "10"), _game.ReadFile(AxeFile));
        Assert.Null(run.Game.Records.Selected); // The click was the button's alone.

        NextRun(run, 4, 1, Mistakes[1]);
        Assert.Equal("tags[1] must be text", Assert.Single(run.Game.Check.Problems).Text);

        run.Game.Commands.Run("undo");
        Assert.Equal(Axe, _game.ReadFile(AxeFile));
        Assert.False(run.Game.Commands.Run("undo").Ok);
    }

    [Theory]
    [InlineData("set items/axe weight 1", "items/axe has no field weight.")]
    [InlineData("take the axe out", "There's no command take.")]
    public void A_fix_that_is_refused_leaves_the_problem_and_says_why(string fix, string why)
    {
        using var run = Checked(Mistakes[0], "    fix: " + fix);

        run.Click(ProblemsPanel.FixId(0));
        run.Ticks(30);

        Assert.Single(run.Game.Check.Problems);
        Assert.StartsWith(why, _game.Play.Log.Said?.Text);
        Assert.Equal(3, _game.Programs.Started.Count);
        Assert.Equal(Axe, _game.ReadFile(AxeFile));
    }

    [Fact]
    public void The_button_stays_in_sight_after_a_long_problem()
    {
        using var run = Checked($"{Mistakes[0]} {new string('x', 500)}", "    fix: " + Fix);

        Assert.InRange(run.FrameOf(ProblemsPanel.FixId(0)).X, 0f, run.ScreenSize.X - run.FrameOf(ProblemsPanel.FixId(0)).Width);
    }

    [Fact]
    public void A_click_on_a_mistake_in_a_scene_opens_that_scene_with_the_entity_selected()
    {
        _game.WriteFile("content/scenes/cellar.scene", Ghost);
        _game.WriteFile("content/scenes/attic.scene", """{ "entities": {} }""");
        using var run = Checked(Mistakes[0]);
        run.Click(ProblemsPanel.RowId(0));
        var scenes = run.Service<SceneSession>();
        Assert.Equal(("attic", true), (scenes.Name, run.Game.Records.Showing));

        run.Click(ProblemsPanel.RowId(1));

        Assert.Equal(("cellar", "hall/ghost", false), (scenes.Name, scenes.Selected, run.Game.Records.Showing));
    }

    [Fact]
    public void A_click_on_a_mistake_in_the_open_scene_itself_puts_the_files_away()
    {
        _readsScenes = true;
        _game.WriteFile("content/scenes/cellar.scene", """{ "lights": {}, "entities": {} }""");
        using var run = Checked("scenes/cellar.scene:1: lights isn't something a scene has");
        run.Click(DockHeader.TabId(EditorPanel.Files));
        Assert.True(run.Game.Files.Showing);

        run.Click(ProblemsPanel.RowId(0));
        run.Ticks(2);

        Assert.False(run.Game.Files.Showing);
        Assert.True(run.Has("hierarchy"));
    }

    /// <summary>Gives the watch time to look at the code more than twice, with someone at the editor or not.</summary>
    private void Watch(SchemaWatch watch, bool awake = true, Func<bool>? until = null)
    {
        var limit = DateTime.UtcNow.AddSeconds(until is null ? 0.3 : 10);
        while (until?.Invoke() != true && DateTime.UtcNow < limit)
        {
            watch.Update(awake);
            Step();
            Thread.Sleep(2);
        }

        Assert.True(until?.Invoke() ?? true, "Waited ten seconds for the watch.");
    }

    private SchemaWatch NewWatch() => new(_game.Play, _check, TimeSpan.FromMilliseconds(10));

    [Fact]
    public void Code_that_changed_has_the_schemas_written_once_someone_is_at_the_editor()
    {
        End(Begin(schemas: true), 0, "No mistakes in items.");
        Assert.Equal(2, _game.Programs.Started.Count);
        var watch = NewWatch();
        Watch(watch);
        _game.WriteFile("data/items.json", """{ "changed": true }""");
        Watch(watch);
        Assert.Equal(2, _game.Programs.Started.Count); // The schemas are as the code has them, and content isn't code.

        _game.WriteFile("src/Demo/Item.cs", "// a new field");
        Watch(watch, awake: false);
        Assert.Equal(2, _game.Programs.Started.Count);

        Watch(watch, until: () => _game.Programs.Started.Count == 3);
        Assert.True(_check.ByItself);
        Assert.Equal("dotnet", _game.Programs.Last.Command.FileName);
        _game.Programs.Last.Exit(0);
        Watch(watch, until: () => _game.Programs.Started.Count == 4);
        _game.WriteFile(SchemaFile, "{}");
        Assert.StartsWith("Wrote content/.schemas/items.schema.json.", End(_game.Programs.Last, 1, Mistakes[0]).Text);
        Assert.Single(_check.Problems);

        Watch(watch);
        Watch(NewWatch()); // As the editor's next start.
        Assert.Equal(4, _game.Programs.Started.Count);
    }

    [Fact]
    public void Code_that_doesnt_build_is_tried_once_and_leaves_what_was_found()
    {
        End(Begin(), 1, Mistakes);
        var found = _check.Problems;
        var answer = _check.Answer;
        var watch = NewWatch();
        _game.WriteFile("src/Demo/Item.cs", "half a line");
        Watch(watch, until: () => _game.Programs.Started.Count == 3);
        _game.Programs.Last.Say($"{_game.Path_("src/Demo/Item.cs")}(1,1): error CS1002: ; expected");
        _game.Programs.Last.Exit(1);
        Watch(watch);

        Assert.Equal(3, _game.Programs.Started.Count);
        Assert.Same(found, _check.Problems);
        Assert.Same(answer, _check.Answer);
        Assert.Contains(_game.Play.Log.Lines, line => line.Text.StartsWith("The schemas couldn't be refreshed. The build failed.", StringComparison.Ordinal));

        _game.WriteFile("src/Demo/Item.cs", "// a whole line");
        Watch(watch, until: () => _game.Programs.Started.Count == 4);
    }

    [Fact]
    public void The_watch_leaves_a_game_that_plays_and_an_older_super_alone()
    {
        MakeGame(knows: false);
        Watch(NewWatch());
        Assert.Empty(_game.Programs.Started);

        MakeGame();
        var build = _game.StartBuild();
        var watch = NewWatch();
        Watch(watch);
        build.Exit(0);
        TempGame.Until(_game.Play, () => _game.Play.State == PlayState.Playing, "the game to play");
        _game.WriteFile("src/Demo/Item.cs", "// a new field");
        Watch(watch);
        Assert.Equal(2, _game.Programs.Started.Count);

        _game.Programs.Last.Exit(0);
        Watch(watch, until: () => _game.Programs.Started.Count == 3);
    }

    [Fact]
    public void An_editor_without_a_window_builds_nothing_by_itself()
    {
        using var run = Editor.Start(SceneSession.Start(_game.Root), _game.Play);
        for (int i = 0; i < 30; i++)
        {
            run.Ticks(10);
            Thread.Sleep(100);
        }

        Assert.Empty(_game.Programs.Started);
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
        _game.WriteFile("content/scenes/cellar.scene", Ghost);
        var programs = new EndingPrograms(() => MakeGame());
        var output = new StringWriter { NewLine = "\n" };

        Assert.Equal(1, CommandLine.Run([_game.Root, "--do", "check"], output, programs));
        Assert.Equal($"Demo has 2 problems in its content.\ncontent/{Mistakes[0]}\n    fix: {Fix}\n{InGhost}\n", output.ToString());
        Assert.Equal(0, CommandLine.Run([_game.Root, "--do", "schemas refresh"], output, programs));
    }

    [Fact]
    public void Shows_each_problem_beside_its_field_and_in_a_list_that_goes_to_its_record()
    {
        var session = SceneSession.Start(_game.Root);
        using var run = Editor.Start(session, _game.Play);
        var check = run.Game.Check;
        run.Click("toggle-problems");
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
        Assert.Equal(UsualLayout.SceneView(run.ScreenSize.X, run.ScreenSize.Y, bottomOpen: true), run.Game.Viewport.Pane);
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

    /// <summary>The lines are what the sample's game prints when its rules are broken.</summary>
    [Theory]
    [InlineData("bread", "healing", "content/items/bread.json", "items/bread.json:1: healing must be set, as food heals", "set items/bread healing { \"amount\": 10 }")]
    [InlineData("axe", "upgradesTo", "content/items/axe.json", "items/axe.json:10: upgradesTo is no upgrade: steel-axe chops 2 and this chops 3", "unset items/axe upgradesTo")]
    public void A_broken_rule_of_the_sample_shows_beside_its_field_and_its_fix_puts_it_right(string id, string field, string file, string line, string fix)
    {
        using var project = CommandProject.Sample();
        if (id == "bread")
        {
            string text = File.ReadAllText(Path.Combine(project.Root, file));
            File.WriteAllLines(Path.Combine(project.Root, file), text.Split('\n').Where(each => !each.Contains("\"healing\"")));
        }

        var programs = new FakePrograms();
        using var play = GamePlay.For(project.Root, programs, Path.Combine(project.Root, "editor-state"));
        string exe = play.Profile!.Exe(GameBuild.Configuration);
        using var run = Editor.Start(SceneSession.Start(project.Root), play);
        run.Game.Commands.Run("check");
        TempGame.Until(play, () => programs.Started.Count == 1, "the build to start", () => run.Ticks(1));
        Directory.CreateDirectory(Path.GetDirectoryName(exe)!);
        File.WriteAllText(exe, "");
        File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(exe)!, "Super.dll"), Encoding.Unicode.GetBytes("--check-content"));
        programs.Last.Exit(0);
        TempGame.Until(play, () => programs.Started.Count == 2, "the game to start", () => run.Ticks(1));
        Finish(programs.Last, 1, line, "    fix: " + fix);
        TempGame.Until(play, () => !run.Game.Check.Running, "the check to end", () => run.Ticks(1));

        run.Game.Records.RevealFile(file);
        run.Ticks(3);
        Assert.Equal(file, run.Game.Records.Selected);
        Assert.True(run.Has("refused:" + field));

        string broken = project.ReadFile(file);
        run.Click(ProblemsPanel.FixId(0));
        run.Ticks(20);
        Assert.False(run.Has("refused:" + field));
        Assert.Equal(id == "bread", project.ReadFile(file).Contains($"\"{field}\"")); // One is set by it, and the other taken out.
        run.Game.Commands.Run("undo");
        Assert.Equal(broken, project.ReadFile(file));
    }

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
                Finish(program, 1, Mistakes[0], "    fix: " + Fix);
            }

            return program;
        }
    }
}
