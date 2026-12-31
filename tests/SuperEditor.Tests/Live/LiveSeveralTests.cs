using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Hierarchy;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Live.LiveSceneViewTests;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.Live;

/// <summary>Several of the running game's entities that are selected and changed together.</summary>
public class LiveSeveralTests
{
    /// <summary>The enemy, the post and a shot that the game made stand in a row, and the enemy has a sword that the game made.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard enemy", At("#1.0", "[0,0,0]"), Cube("#1.0"),
        "spawn #2.0 yard post", At("#2.0", "[-3,0,0]"), Cube("#2.0"),
        "spawn #3.0", At("#3.0", "[3,0,0]"), Cube("#3.0"),
        "spawn #4.0", At("#4.0", "[0,2,0]"), Cube("#4.0"), """set #4.0 parent {"value":"#1.0"}""",
    ];

    private static readonly Vector3 Enemy = new(0f, 0.5f, 0f);
    private static readonly Vector3 Post = new(-3f, 0.5f, 0f);
    private static readonly Vector3 Shot = new(3f, 0.5f, 0f);
    private static readonly Vector3 Sword = new(0f, 2.5f, 0f);

    private static Editing Select(params Vector3[] places)
    {
        var editing = new Editing(Told);
        editing.Host.ClickAt(places[0]);
        With(editing, Key.LeftControl, () =>
        {
            foreach (var place in places[1..])
            {
                editing.Host.ClickAt(place);
            }
        });
        return editing;
    }

    private static void With(Editing editing, Key key, Action act)
    {
        editing.Host.Run.Input.Hold(key);
        act();
        editing.Host.Run.Input.Release(key);
        editing.Step(2);
    }

    private static List<string> Asked(Editing editing, int count)
    {
        var asked = new List<string>();
        editing.Game.Until(() =>
        {
            asked.AddRange(editing.Game.TakeAsked());
            return asked.Count >= count;
        }, $"the editor to ask {count} things", editing.Step);
        Assert.Equal(count, asked.Count);
        return [.. asked.Order(StringComparer.Ordinal)];
    }

    /// <summary>Where each request puts its entity along x, by the entity's id.</summary>
    private static (string Id, float X)[] Places(IEnumerable<string> asked) =>
    [
        .. asked.Select(line => line.Split(' ', 4)).Select(words =>
            (words[1], MathF.Round(JsonDocument.Parse(words[3]).RootElement.GetProperty("position")[0].GetSingle(), 1))),
    ];

    private static string[] Rows(Editing editing) =>
        [.. new[] { "enemy", "post", "#3.0", "#4.0" }.Where(row => editing.Host.Run.Element(HierarchyPanel.RowId(row)).Checked == true)];

    [Fact]
    public void Adds_what_is_clicked_with_control_and_takes_it_out_again()
    {
        using var editing = Select(Enemy, Post);
        Assert.Equal(["#1.0", "#2.0"], editing.Live.Selection);
        Assert.Equal(["enemy", "post"], editing.Host.Session.Selection);
        Assert.False(editing.Live.OnlyInGame);

        // With one of the game's own among them, no key or menu of the scene is to change the others.
        With(editing, Key.LeftControl, () => editing.Host.ClickAt(Shot));
        Assert.Equal(["#1.0", "#2.0", "#3.0"], editing.Live.Selection);
        Assert.Empty(editing.Host.Session.Selection);
        Assert.Equal(["enemy", "post", "#3.0"], Rows(editing));
        Assert.Contains(editing.Host.Run.ShownText, shown => shown.Text.StartsWith("3 selected. These are the values of ", StringComparison.Ordinal));
        string before = editing.File;
        editing.Host.Press(Key.Delete);
        Assert.Equal(before, editing.File);

        // Beside the handle, which is on the one that was picked last.
        With(editing, Key.LeftControl, () => editing.Host.ClickAt(new Vector3(2.7f, 0.35f, 0f)));
        Assert.Equal(["#1.0", "#2.0"], editing.Live.Selection);
        Assert.Equal(["enemy", "post"], editing.Host.Session.Selection);
        Assert.Equal(["enemy", "post"], Rows(editing));
    }

    [Fact]
    public void Selects_everything_in_a_box()
    {
        using var editing = new Editing(Told);

        editing.Host.Drag(new Vector3(-4f, 1.1f, 0f), new Vector3(1f, -0.5f, 0f));

        Assert.Equal(["#1.0", "#2.0"], editing.Live.Selection.Order(StringComparer.Ordinal));
        Assert.Equal(["enemy", "post"], editing.Host.Session.Selection.Order(StringComparer.Ordinal));
    }

    /// <summary>The scene's two are saved as one step, and the shot goes back with them though it's in no file.</summary>
    [Fact]
    public void Moves_all_of_them_and_takes_that_back_at_one_undo()
    {
        using var editing = Select(Post, Shot, Enemy);
        string before = editing.File;
        Assert.Contains(editing.Host.Run.ShownText, shown => shown.Text == "Moving 2 of these 3 is saved in yard, and the rest only moves in the game.");

        editing.Pull("#1.0", 1f);
        Assert.Equal([("#1.0", 1f), ("#2.0", -2f), ("#3.0", 4f)], Places(Asked(editing, 3)));
        Assert.Equal(before, editing.File);
        AssertNear(new Vector3(4f, 0f, 0f), editing.PlaceOf("#3.0"), within: 2e-2f);
        editing.Host.LetGo();

        Assert.Equal([("#1.0", 1f), ("#2.0", -2f), ("#3.0", 4f)], Places(Asked(editing, 3)));
        AssertNear(new Vector3(1f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
        AssertNear(new Vector3(-2f, 0f, 0f), editing.InFile("post"), within: 2e-2f);

        // It's shown there until the game has answered for the last of them, and has told where they are.
        editing.Say("ok 2", "ok 3", "ok 4", "ok 5", "ok 6", At("#1.0", "[1,0,0]"));
        AssertNear(new Vector3(4f, 0f, 0f), editing.PlaceOf("#3.0"), within: 2e-2f);
        editing.Say("ok 7", "ok 8", At("#2.0", "[-2,0,0]"), At("#3.0", "[4,0,0]"));
        editing.Say();
        Assert.Null(editing.Live.Scene.Tried);

        editing.Host.PressWithControl(Key.Z);
        Assert.Equal(before, editing.File);
        Assert.Equal([("#1.0", 5f), ("#2.0", -3f), ("#3.0", 3f)], Places(Asked(editing, 3)));

        editing.Host.PressWithControl(Key.Y);
        Assert.Equal([("#1.0", 1f), ("#2.0", -2f), ("#3.0", 4f)], Places(Asked(editing, 3)));
        AssertNear(new Vector3(-2f, 0f, 0f), editing.InFile("post"), within: 2e-2f);
    }

    [Fact]
    public void Puts_all_of_them_back_for_escape()
    {
        using var editing = Select(Post, Enemy);
        string before = editing.File;
        Assert.Contains(editing.Host.Run.ShownText, shown => shown.Text == "Moving these 2 is saved in yard, as where they start.");
        editing.Pull("#1.0", 1f);
        Asked(editing, 2);

        editing.Host.Press(Key.Escape);

        Assert.Equal([("#1.0", 0f), ("#2.0", -3f)], Places(Asked(editing, 2)));
        editing.Host.LetGo();
        Assert.Equal(before, editing.File);
    }

    /// <summary>The sword counts its place from the enemy, so it would go twice as far.</summary>
    [Fact]
    public void Leaves_what_is_under_another_selected_one_to_go_along_with_that()
    {
        using var editing = Select(Sword, Enemy);
        Assert.Equal(["#4.0", "#1.0"], editing.Live.Selection);

        editing.Pull("#1.0", 1f);

        Assert.Equal([("#1.0", 1f)], Places(Asked(editing, 1)));
        AssertNear(new Vector3(1f, 2f, 0f), editing.PlaceOf("#4.0"), within: 2e-2f);
    }

    [Fact]
    public void Puts_all_of_them_on_the_floor()
    {
        using var editing = new Editing([.. Told, At("#2.0", "[-3,2,0]"), At("#3.0", "[3,2,0]")]);
        editing.Live.SelectSeveral(["#2.0", "#3.0"]);
        editing.Step(2);

        editing.Host.Viewport.Sources.Now.DropToFloor();

        Assert.Equal([("#2.0", -3f), ("#3.0", 3f)], Places(Asked(editing, 2)));
        Assert.Equal(0f, editing.PlaceOf("#3.0").Y, 0.51f);
        Assert.Equal(editing.PlaceOf("#2.0").Y, editing.PlaceOf("#3.0").Y);
    }

    /// <summary>A game makes an entity anew when it takes in a file, and what it made itself can be gone at any time.</summary>
    [Fact]
    public void Keeps_the_scenes_selected_when_they_are_made_anew_and_drops_what_is_gone_from_the_rest()
    {
        using var editing = Select(Enemy, Post);
        editing.Say("destroy #1.0", "spawn #11.0 yard enemy", At("#11.0", "[0,0,0]"), Cube("#11.0"));
        Assert.Equal(["#11.0", "#2.0"], editing.Live.Selection);

        With(editing, Key.LeftControl, () => editing.Host.ClickAt(Shot));
        editing.Say("destroy #11.0");
        Assert.Equal(["#2.0", "#3.0"], editing.Live.Selection);
        editing.Say("destroy #3.0", "destroy #2.0");
        Assert.Equal("#3.0", editing.Live.Selected);
        Assert.True(editing.Live.OnlyInGame);
    }

    [Fact]
    public void Selects_what_the_scene_has_selected_when_the_game_comes_in_view()
    {
        using var editing = new Editing(shows: false);
        editing.Host.Session.SelectSeveral(["enemy", "post"]);

        editing.Show(Told);

        Assert.Equal(["#1.0", "#2.0"], editing.Live.Selection);
        Assert.Equal("#2.0", editing.Live.Selected);
    }

    [Fact]
    public void Selects_rows_with_control_and_shift_among_the_games_own()
    {
        using var editing = new Editing(Told);
        editing.Host.Run.Click(HierarchyPanel.RowId("enemy"));
        With(editing, Key.LeftControl, () => editing.Host.Run.Click(HierarchyPanel.RowId("#3.0")));
        Assert.Equal(["#1.0", "#3.0"], editing.Live.Selection);
        With(editing, Key.LeftControl, () => editing.Host.Run.Click(HierarchyPanel.RowId("post")));
        Assert.Equal(["#1.0", "#3.0", "#2.0"], editing.Live.Selection);

        // The rows are the enemy, its sword, the post and the shot.
        editing.Host.Run.Click(HierarchyPanel.RowId("#3.0"));
        editing.Step(2);
        Assert.Equal(["#3.0"], editing.Live.Selection);
        With(editing, Key.LeftShift, () => editing.Host.Run.Click(HierarchyPanel.RowId("#4.0")));
        Assert.Equal(["#3.0", "#2.0", "#4.0"], editing.Live.Selection);

        // It goes from the same one again.
        With(editing, Key.LeftShift, () => editing.Host.Run.Click(HierarchyPanel.RowId("post")));
        Assert.Equal(["#3.0", "#2.0"], editing.Live.Selection);
    }

    /// <summary>What's turned round the post while it's let go of flies off along the circle.</summary>
    [Fact]
    public void Flings_all_of_them_when_physics_moves_all()
    {
        const string Body = """body {"kind":"dynamic","friction":0.5}""";
        using var editing = new Editing([.. Told, $"set #1.0 {Body}", $"set #3.0 {Body}"]);
        editing.Live.SelectSeveral(["#2.0", "#3.0"]);
        Assert.False(editing.Host.Viewport.Sources.Live!.CanFling);
        editing.Live.SelectSeveral(["#3.0", "#1.0"]);
        Assert.True(editing.Host.Viewport.Sources.Live!.CanFling);

        editing.Host.Viewport.Sources.Live!.Fling(new Fling(new Vector3(0f, 1f, 0f), new Vector3(0f, 2f, 0f)));

        var released = Asked(editing, 6).Where(line => line.StartsWith("release", StringComparison.Ordinal)).ToList();
        Assert.Equal(2, released.Count);
        Assert.StartsWith("release #1.0", released[0]);
        Assert.Equal([0f, 1f, 0f], Velocity(released[0]));

        // Three to the side of the one it turns round, at two radians a second.
        Assert.Equal([0f, 1f, -6f], Velocity(released[1]));

        static float[] Velocity(string release) =>
            [.. JsonDocument.Parse(release.Split(' ', 3)[2]).RootElement.GetProperty("velocity").EnumerateArray().Select(number => number.GetSingle())];
    }
}
