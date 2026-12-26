using Super;
using Super.Testing;
using SuperEditor.Live;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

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
        Assert.False(Has(run, SideTabs.GameId), "There's no game to show yet.");
        game.Start(() => run.Ticks(1));
        run.Ticks(2);
        Assert.Empty(game.TakeAsked());
        run.Click(SideTabs.GameId);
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
        Assert.Contains(run.ShownText, shown => shown.Text == "[0, 90, 0]");

        run.Click(LiveTreePanel.RowId("#3.0"));
        Assert.Contains(run.ShownText, shown => shown.Text == "<Mood can't be shown: not today>");
        Assert.True(run.Element(LiveTreePanel.RowId("#3.0")).Checked);
        Assert.Contains(run.ShownText, shown => shown.Text == "#3.0, made by the game");
        Assert.True(Has(run, LivePropertiesPanel.ComponentId("health")));
        Assert.Contains(run.ShownText, shown => shown.Text == "4");

        game.Say("set #3.0 health {\"amount\":3}", "tick 11");
        game.Until(() => game.Play.Live.World.Tick == 11, "the change", () => run.Ticks(1));
        run.Ticks(1);
        Assert.Contains(run.ShownText, shown => shown.Text == "3");
        Assert.DoesNotContain(run.ShownText, shown => shown.Text == "4");

        game.Say("destroy #3.0", "tick 12");
        game.Until(() => game.Play.Live.World.Tick == 12, "the end of it", () => run.Ticks(1));
        run.Ticks(1);
        Assert.False(Has(run, LiveTreePanel.RowId("#3.0")));
        Assert.Contains(run.ShownText, shown => shown.Text == "#3.0 is gone from the game.");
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
    public void Goes_back_to_the_scene_when_the_game_ends_or_another_tab_is_picked()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        run.Click(SideTabs.HierarchyId);
        Assert.True(Has(run, "hierarchy"));
        Assert.False(run.Game.Live.Showing);
        game.Until(() => game.TakeAsked().Contains("unwatch entities"), "the editor to stop asking", () => run.Ticks(1));

        run.Click(SideTabs.GameId);
        run.Click(SideTabs.RecordsId);
        Assert.True(run.Game.Records.Showing);
        Assert.False(run.Game.Live.Showing);
        run.Click(SideTabs.GameId);
        Assert.False(run.Game.Records.Showing);
        Assert.True(Has(run, "live-tree"));

        game.Project.Programs.Last.Exit(0);
        game.Until(() => game.Play.State == PlayState.Stopped, "the game to end", () => run.Ticks(1));
        run.Ticks(2);
        Assert.True(Has(run, "hierarchy"));
        Assert.False(Has(run, SideTabs.GameId));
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
