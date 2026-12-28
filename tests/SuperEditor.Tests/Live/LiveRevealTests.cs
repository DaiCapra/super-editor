using Super.Testing;
using SuperEditor.Live;
using SuperEditor.Hierarchy;

namespace SuperEditor.Tests.Live;

public class LiveRevealTests
{
    private static bool Has(HeadlessRun<EditorGame> run, string id) => Record.Exception(() => run.FrameOf(id)) is null;

    /// <summary>The editor beside a game with a chest that has a key in a box, after more entities than the tree has room for.</summary>
    private static HeadlessRun<EditorGame> Show(FakeLinkedGame game)
    {
        var run = Editor.Start(play: game.Play);
        game.Start(() => run.Ticks(1));
        run.Ticks(2);
        game.Tell(1, () => run.Ticks(1),
        [
            .. Enumerable.Range(100, 200).Select(i => $"spawn #{i}.0 yard a{i}"),
            "spawn #1.0 yard chest",
            "spawn #2.0 yard chest/box", """set #2.0 parent {"value":"#1.0"}""",
            "spawn #3.0 yard chest/box/key", """set #3.0 parent {"value":"#2.0"}""",
            "spawn #4.0", """set #4.0 parent {"value":"#5.0"}""",
            "spawn #5.0", """set #5.0 parent {"value":"#4.0"}""",
        ]);
        run.Ticks(2);
        return run;
    }

    [Fact]
    public void Opens_the_parents_of_an_entity_picked_elsewhere_and_scrolls_to_it()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);
        var live = run.Game.Live;
        live.Toggle("#1.0");
        live.Toggle("#2.0");
        run.Ticks(2);
        Assert.False(Has(run, HierarchyPanel.RowId("#3.0")));

        live.Select("#3.0", reveal: true);
        run.Ticks(3);

        Assert.True(run.Element(HierarchyPanel.RowId("#3.0")).Checked);
        var row = run.FrameOf(HierarchyPanel.RowId("#3.0"));
        var tree = run.FrameOf("hierarchy");
        Assert.InRange(row.Y, tree.Y, tree.Y + tree.Height);

        live.Select(null);
        run.Ticks(1);
        Assert.False(run.Element(HierarchyPanel.RowId("#3.0")).Checked);
    }

    /// <summary>A click on a row is where the mouse is already, so nothing scrolls away under it.</summary>
    [Fact]
    public void Leaves_the_tree_where_it_is_for_a_click_on_a_row()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);
        int reveals = run.Game.Live.Reveals;

        run.Click(HierarchyPanel.RowId("#100.0"));

        Assert.Equal("#100.0", run.Game.Live.Selected);
        Assert.Equal(reveals, run.Game.Live.Reveals);
        Assert.Null(run.Game.Live.Revealed);
    }

    [Fact]
    public void Selects_one_in_a_ring_of_parents()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        run.Game.Live.Select("#4.0", reveal: true);
        run.Ticks(2);

        Assert.Equal("#4.0", run.Game.Live.Selected);
    }

    [Fact]
    public void Says_that_what_the_game_made_is_not_saved_and_which_scene_the_rest_is_from()
    {
        using var game = new FakeLinkedGame();
        using var run = Show(game);

        run.Game.Live.Select("#4.0");
        run.Ticks(1);
        Assert.Contains(run.ShownText, shown => shown.Text == "Made by the game.");
        Assert.Contains(run.ShownText, shown => shown.Text == "Changes aren't saved.");

        run.Game.Live.Select("#1.0");
        run.Ticks(1);
        Assert.Contains(run.ShownText, shown => shown.Text == "From yard.");
    }
}
