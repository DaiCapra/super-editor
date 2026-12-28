using Super;
using Super.Testing;
using SuperEditor.Live;
using SuperEditor.Play;
using SuperEditor.Tests.Play;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Live;

public class LivePanelsTests
{
    private static readonly string[] Yard =
    [
        "spawn #1.0 yard door",
        "set #1.0 transform {\"position\":[1,2,3],\"rotation\":[0,90,0],\"scale\":1}",
        "spawn #2.0 yard door/handle",
        "set #2.0 parent {\"value\":\"#1.0\"}",
        "spawn #3.0",
        "set #3.0 health {\"amount\":4}",
        "set #3.0 mood \"<Mood can't be shown: not today>\"",
    ];

    private static bool Has(HeadlessRun<EditorGame> run, string id) => Record.Exception(() => run.FrameOf(id)) is null;

    /// <summary>The editor beside a game whose entities it shows.</summary>
    private static HeadlessRun<EditorGame> Show(FakeLinkedGame game, SceneSession? session = null)
    {
        var run = Editor.Start(session, game.Play);
        Assert.False(Has(run, DockHeader.TabId(EditorPanel.Live)), "There's no game to show yet.");
        game.Start(() => run.Ticks(1));
        run.Ticks(2);
        Assert.Empty(game.TakeAsked());
        run.Click(DockHeader.TabId(EditorPanel.Live));
        game.Tell(1, () => run.Ticks(1), Yard);
        run.Ticks(2);
        return run;
    }

    [Fact]
    public void Shows_the_games_entities_as_a_tree_with_the_components_of_the_selected_one()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        var door = run.FrameOf(LiveTreePanel.RowId("#1.0"));
        var handle = run.FrameOf(LiveTreePanel.RowId("#2.0"));
        Assert.True(handle.Y > door.Y);
        Assert.Contains(run.ShownText, shown => shown.Text == "#3.0");
        Assert.Contains(run.ShownText, shown => shown.Text == "Nothing is selected.");

        run.Click(LiveTreePanel.RowId("#2.0"));
        Assert.Contains(run.ShownText, shown => shown.Text == "#2.0, from the scene yard");
        Assert.Contains(run.ShownText, shown => shown.Text == "door/handle");
        Assert.Contains(run.ShownText, shown => shown.Text == "door #1.0");

        run.Click(LiveTreePanel.RowId("#1.0"));
        Assert.Equal("90", run.Element("edit:transform.rotation.y").Value);

        run.Click(LiveTreePanel.RowId("#3.0"));
        Assert.Contains(run.ShownText, shown => shown.Text == "<Mood can't be shown: not today>");
        Assert.True(run.Element(LiveTreePanel.RowId("#3.0")).Checked);
        Assert.Contains(run.ShownText, shown => shown.Text == "#3.0, made by the game");
        Assert.True(Has(run, LivePropertiesPanel.ComponentId("health")));
        Assert.Equal("4", run.Element("edit:health.amount").Value);

        game.Say("set #3.0 health {\"amount\":3}", "tick 11");
        game.Until(() => game.Play.Live.World.Tick == 11, "the change", () => run.Ticks(1));
        run.Ticks(1);
        Assert.Equal("3", run.Element("edit:health.amount").Value);

        game.Say("destroy #3.0", "tick 12");
        game.Until(() => game.Play.Live.World.Tick == 12, "the end of it", () => run.Ticks(1));
        run.Ticks(1);
        Assert.False(Has(run, LiveTreePanel.RowId("#3.0")));
        Assert.Contains(run.ShownText, shown => shown.Text == "#3.0 is gone from the game.");
    }

    [Theory]
    [InlineData("health.amount", "2.5", """set #1.0 health {"amount":2.5}""")]
    [InlineData("health.armor.plates", "7", """set #1.0 health {"armor":{"plates":7}}""")]
    [InlineData("health.note", "by \"hand\"", """set #1.0 health {"note":"by \"hand\""}""")]
    [InlineData("transform.position.y", "5", """set #1.0 transform {"position":[1, 5, 3]}""")]
    [InlineData("model.value", "models/axe.glb", """set #1.0 model {"value":"models/axe.glb"}""")]
    public void Sends_what_is_typed_to_the_game_and_shows_it_once_the_game_has_it(string field, string typed, string request)
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        Enter(run, field, typed);

        Assert.Equal([request], Asked(game, run));
        game.Say("ok 2", request.Replace("[1, 5, 3]", "[1,5,3]"), "tick 11");
        game.Until(() => game.Play.Live.World.Tick == 11, "the change", () => run.Ticks(1));
        run.Ticks(1);
        Assert.Equal(typed, run.Element("edit:" + field).Value);
        Assert.False(Has(run, "refused:" + field));
    }

    [Fact]
    public void Turns_a_yes_or_no_over()
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        run.Click("edit:health.shielded");

        Assert.Equal(["""set #1.0 health {"shielded":true}"""], Asked(game, run));
    }

    [Fact]
    public void Says_under_a_field_why_the_game_refused_its_value_until_it_takes_one()
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        Enter(run, "health.amount", "-1");
        Asked(game, run);
        game.Say("refused 2 \"health.amount must be at least 0\"");
        game.Until(() => Has(run, "refused:health.amount"), "the refusal", () => run.Ticks(1));
        Assert.Contains(run.ShownText, shown => shown.Text == "health.amount must be at least 0");
        Assert.Equal("4", run.Element("edit:health.amount").Value);

        run.Click(LiveTreePanel.RowId("#2.0"));
        Assert.False(Has(run, "refused:health.amount"), "It's another entity's.");
        run.Click(LiveTreePanel.RowId("#1.0"));
        Assert.True(Has(run, "refused:health.amount"));

        Enter(run, "health.amount", "1");
        Assert.Equal(["""set #1.0 health {"amount":1}"""], Asked(game, run));
        run.Ticks(1);
        Assert.False(Has(run, "refused:health.amount"));
    }

    [Fact]
    public void Finishes_what_was_typed_for_an_entity_when_another_is_selected()
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        run.Click("edit:health.amount");
        run.Type("6");
        run.Click(LiveTreePanel.RowId("#2.0"));

        Assert.Equal(["""set #1.0 health {"amount":6}"""], Asked(game, run));
        Assert.Equal("9", run.Element("edit:health.amount").Value);
    }

    [Fact]
    public void Gives_up_what_was_typed_at_an_escape()
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        run.Click("edit:health.amount");
        run.Type("6");
        Assert.Equal("6", run.Element("edit:health.amount").Value);
        run.Press(Key.Escape);
        run.Ticks(2);
        Assert.Equal("4", run.Element("edit:health.amount").Value);

        run.Click("edit:health.shielded");
        List<string> asked = [];
        game.Until(() => { asked.AddRange(game.TakeAsked()); return asked.Count >= 3; }, "the editor to ask", () => run.Ticks(1));
        Assert.Equal(["""set #1.0 health {"amount":6}""", """set #1.0 health {"amount":4}""", """set #1.0 health {"shielded":true}"""], asked);
    }

    /// <summary>What the game can't write out comes as a text that stands for it, which would be refused.</summary>
    [Fact]
    public void Has_no_field_for_what_the_game_only_has_a_word_for()
    {
        using var game = new FakeLinkedGame();
        using var run = Edit(game);

        Assert.True(Has(run, "field:health.bag"));
        Assert.False(Has(run, "edit:health.bag"));
        Assert.Contains(run.ShownText, shown => shown.Text.Contains("<Inventory>"));
        Assert.False(Has(run, "reset:health.amount"), "The game has a value for every field.");
    }

    /// <summary>What Ctrl+Z would take back there is in a file that doesn't show.</summary>
    [Fact]
    public void Leaves_the_files_alone_at_an_undo_while_the_game_shows()
    {
        using var project = TempProject.Yard("""{ "entities": { "lamp": { "transform": {} } } }""");
        var session = SceneSession.Start(project.Root);
        using var game = new FakeLinkedGame();
        using var run = Show(game, session);
        Assert.True(run.Game.Commands.Run("scene remove yard lamp").Ok);

        run.PressWith(Key.LeftControl, Key.Z);
        run.Ticks(2);
        Assert.Null(session.Scene!.Find("lamp"));

        run.Click(DockHeader.TabId(EditorPanel.Hierarchy));
        run.PressWith(Key.LeftControl, Key.Z);
        run.Ticks(2);
        Assert.NotNull(session.Scene!.Find("lamp"));
    }

    [Fact]
    public void Saves_the_running_game_as_a_scene_with_a_command()
    {
        using var project = TempProject.Yard("""{ "entities": {} }""");
        using var game = new FakeLinkedGame();
        game.Answer("capture", "scene {\"entities\":{\"door\":{}}}", "ok 2");
        using var run = Show(game, SceneSession.Start(project.Root));

        var result = run.Game.Commands.Run("scene capture night");

        Assert.True(result.Ok, result.Text);
        Assert.Contains("\"door\": {}", File.ReadAllText(Path.Combine(project.Root, "content/scenes/night.scene")));
    }

    /// <summary>The editor beside a game with an entity that has every kind of value, which is selected, and another with one of its components.</summary>
    private static HeadlessRun<EditorGame> Edit(FakeLinkedGame game)
    {
        var run = Show(game);
        game.Say(
            """set #1.0 health {"amount":4,"shielded":false,"note":"","bag":"<Inventory>","armor":{"plates":2}}""",
            """set #1.0 model {"value":"models/door.glb"}""",
            """set #2.0 health {"amount":9}""",
            "tick 10");
        game.Until(() => game.Play.Live.World.Entities["#2.0"].Components.ContainsKey("health"), "its components", () => run.Ticks(1));
        run.Ticks(1);
        run.Click(LiveTreePanel.RowId("#1.0"));
        game.TakeAsked();
        return run;
    }

    private static void Enter(HeadlessRun<EditorGame> run, string field, string text)
    {
        run.Click("edit:" + field);
        run.PressWith(Key.LeftControl, Key.A);
        run.Press(Key.Backspace);
        run.Type(text);
        run.Press(Key.Enter);
    }

    /// <summary>What the editor asks next, once it has.</summary>
    private static string[] Asked(FakeLinkedGame game, HeadlessRun<EditorGame> run)
    {
        string[] asked = [];
        game.Until(() => (asked = game.TakeAsked()).Length > 0, "the editor to ask", () => run.Ticks(1));
        return asked;
    }

    [Fact]
    public void Folds_an_entity()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        run.Click(LiveTreePanel.ArrowId("#1.0"));
        Assert.False(Has(run, LiveTreePanel.RowId("#2.0")));

        run.Click(LiveTreePanel.ArrowId("#1.0"));
        Assert.True(Has(run, LiveTreePanel.RowId("#2.0")));
    }

    [Fact]
    public void Goes_back_to_the_scene_when_the_game_ends_or_the_hierarchy_is_picked()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        run.Click(DockHeader.TabId(EditorPanel.Hierarchy));
        Assert.True(Has(run, "hierarchy"));
        Assert.False(run.Game.Live.Showing);
        game.Until(() => game.TakeAsked().Contains("unwatch entities"), "the editor to stop asking", () => run.Ticks(1));

        run.Click(DockHeader.TabId(EditorPanel.Live));
        run.Click(DockHeader.TabId(EditorPanel.Records));
        Assert.True(Has(run, "records"));
        Assert.True(Has(run, "live-tree"));

        game.Project.Programs.Last.Exit(0);
        game.Until(() => game.Play.State == PlayState.Stopped, "the game to end", () => run.Ticks(1));
        run.Ticks(2);
        Assert.True(Has(run, "hierarchy"));
        Assert.False(Has(run, DockHeader.TabId(EditorPanel.Live)));
    }

    /// <summary>The scene's own entity is still selected behind it, and Delete would take it out of the file unseen.</summary>
    [Fact]
    public void Leaves_the_scene_alone_when_a_key_is_pressed_and_gives_way_to_an_entity_picked_in_the_scene_view()
    {
        using var project = TempProject.Yard("""{ "entities": { "lamp": { "transform": {} }, "post": { "transform": {} } } }""");
        var session = SceneSession.Start(project.Root);
        session.Select("lamp");
        using var game = new FakeLinkedGame();
        using var run = Show(game, session);

        run.Input.Press(Key.Delete);
        run.Ticks(3);
        Assert.NotNull(session.Scene!.Find("lamp"));
        Assert.True(run.Game.Live.Showing);

        session.Select("post");
        run.Ticks(2);
        Assert.False(run.Game.Live.Showing);

        run.Input.Press(Key.Delete);
        run.Ticks(3);
        Assert.Null(session.Scene!.Find("post"));
    }

    [Fact]
    public void Pauses_and_steps_from_the_title_bar()
    {
        using var game = new FakeLinkedGame();
        using var run = Editor.Start(play: game.Play);
        Assert.True(run.Element(PlayControls.PauseId).Disabled);
        Assert.True(run.Element(PlayControls.StepId).Disabled);

        game.Start(() => run.Ticks(1));
        run.Ticks(2);
        run.Click(PlayControls.PauseId);
        game.Say("paused");
        game.Until(() => game.Play.Live.Paused, "the pause", () => run.Ticks(1));
        run.Ticks(1);
        Assert.True(run.Element(PlayControls.PauseId).Checked);

        run.Click(PlayControls.StepId);
        run.Click(PlayControls.PauseId);
        var asked = new List<string>();
        game.Until(() => { asked.AddRange(game.TakeAsked()); return asked.Count == 3; }, "the editor to ask", () => run.Ticks(1));
        Assert.Equal(["pause", "step", "resume"], asked);
    }
}
