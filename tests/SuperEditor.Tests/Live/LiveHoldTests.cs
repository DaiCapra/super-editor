using System.Numerics;
using System.Text.Json;
using Rendition;
using Super;
using SuperEditor.Live;
using SuperEditor.Tests.SceneView;
using static SuperEditor.Tests.Live.LiveSceneViewTests;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.Live;

/// <summary>Dragging and flinging what physics moves in the running game.</summary>
public class LiveHoldTests
{
    /// <summary>How far along an arrow of the handle it's taken hold of.</summary>
    private const float Grip = 0.8f;

    /// <summary>The yard's enemy is a ball in the middle of the view, and so is what the game made at 3.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard enemy", At("#1.0", "[0,0,0]"), Cube("#1.0"), Body("#1.0", "dynamic"),
        "spawn #2.0 yard post", At("#2.0", "[-3,0,0]"), Cube("#2.0"), Body("#2.0", "static"),
        "spawn #3.0", At("#3.0", "[3,0,0]"), Cube("#3.0"), Body("#3.0", "dynamic"),
    ];

    private static string Body(string id, string kind) => $$"""set {{id}} body {"kind":"{{kind}}","friction":0.5}""";

    /// <summary>The next things the editor asks the game, as many as these.</summary>
    private static List<string> Asked(Editing editing, int count)
    {
        var asked = new List<string>();
        editing.Game.Until(() =>
        {
            asked.AddRange(editing.Game.TakeAsked());
            return asked.Count >= count;
        }, $"the editor to ask {count} things", editing.Step);
        Assert.Equal(count, asked.Count);
        return asked;
    }

    private static Editing Select(float x)
    {
        var editing = new Editing(Told);
        editing.Host.ClickAt(new Vector3(x, 0.5f, 0f));
        return editing;
    }

    /// <summary>
    /// Moves the mouse along a line in the world a tenth of a unit further on each tick, with the button down from the start
    /// and Shift from the middle. At the editor's 30 ticks a second that's 3 units a second.
    /// </summary>
    private static void Swing(Editing editing, Vector3 from, Vector3 way, int ticks = 12)
    {
        editing.Host.HoldAt(from);
        for (int i = 1; i <= ticks; i++)
        {
            if (i == ticks / 2)
            {
                editing.Host.Run.Input.Hold(Key.LeftShift);
            }

            editing.Host.MoveTo(from + way * (0.1f * i));
        }
    }

    private static Vector3 Speed(string release, string id, string name)
    {
        string start = $"release {id} ";
        Assert.StartsWith(start, release);
        var speed = JsonDocument.Parse(release[start.Length..]).RootElement.GetProperty(name);
        return new Vector3(speed[0].GetSingle(), speed[1].GetSingle(), speed[2].GetSingle());
    }

    [Fact]
    public void Holds_what_falls_while_it_is_dragged_and_lets_go_of_it_at_rest_where_it_is_dropped()
    {
        using var editing = Select(0f);

        editing.Pull("#1.0", 1f);
        var asked = Asked(editing, 2);
        Assert.Equal("hold #1.0", asked[0]);
        Assert.StartsWith("""set #1.0 transform { "position": [1""", asked[1]);
        editing.Host.MoveTo(new Vector3(2f + Grip, 0f, 0f));
        Assert.StartsWith("""set #1.0 transform { "position": [2""", Asked(editing, 1)[0]);

        editing.Host.LetGo();
        asked = Asked(editing, 2);
        Assert.StartsWith("""set #1.0 transform { "position": [2""", asked[0]);
        Assert.Equal("release #1.0", asked[1]);
        AssertNear(new Vector3(2f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
    }

    [Fact]
    public void Puts_what_falls_back_at_rest_when_the_drag_is_given_up()
    {
        using var editing = Select(0f);
        editing.Pull("#1.0", 1f);
        Asked(editing, 2);

        editing.Host.Press(Key.Escape);

        var asked = Asked(editing, 2);
        Assert.StartsWith("""set #1.0 transform { "position": [0, 0, 0]""", asked[0]);
        Assert.Equal("release #1.0", asked[1]);
        editing.Say("ok 2", "ok 3", "ok 4", "ok 5", At("#1.0", "[0,0,0]"));

        // The next drag holds it again.
        editing.Host.LetGo();
        editing.Pull("#1.0", 1f);
        Assert.Equal("hold #1.0", Asked(editing, 2)[0]);
    }

    [Fact]
    public void Holds_what_falls_while_it_is_dragged_in_the_open_scene()
    {
        using var editing = new Editing(shows: false);
        editing.Host.Camera.LookAt(new Vector3(5f, 0.5f, 0f), 10f);
        editing.Host.Session.Select("enemy");
        editing.Step(2);
        editing.Host.HoldAt(new Vector3(5f + Grip, 0f, 0f));
        editing.Host.MoveTo(new Vector3(6f + Grip, 0f, 0f));
        editing.Game.Tell(1, editing.Step, Told);

        var asked = Asked(editing, 2);
        Assert.Equal("hold #1.0", asked[0]);
        Assert.StartsWith("""set #1.0 transform { "position": [6""", asked[1]);

        editing.Host.LetGo();
        Assert.Equal("release #1.0", Asked(editing, 1)[0]);
    }

    [Fact]
    public void Resets_the_speed_of_what_is_put_on_the_floor_and_of_an_undo()
    {
        using var editing = new Editing([.. Told, At("#1.0", "[0.3,2,0]")]);
        editing.Host.ClickAt(new Vector3(0.3f, 2.5f, 0f));

        editing.Host.Press(Key.End);
        Assert.Equal(["hold #1.0", """set #1.0 transform { "position": [0.3, 0.5, 0] }""", "release #1.0"], Asked(editing, 3));

        editing.Host.PressWithControl(Key.Z);
        Assert.Equal(["hold #1.0", """set #1.0 transform { "position": [5, 0, 0] }""", "release #1.0"], Asked(editing, 3));
    }

    [Fact]
    public void Holds_nothing_that_physics_does_not_move()
    {
        using var editing = Select(-3f);

        editing.Pull("#2.0", 1f);

        Assert.StartsWith("set #2.0 transform", editing.Asked());
        editing.Host.LetGo();
        Assert.StartsWith("set #2.0 transform", editing.Asked());
    }

    [Fact]
    public void Drags_as_before_in_a_game_that_can_not_hold()
    {
        using var editing = Select(0f);
        editing.Pull("#1.0", 1f);
        Asked(editing, 2);
        editing.Say("refused 2 \"There's no request hold. This game knows set.\"", "ok 3", At("#1.0", "[1,0,0]"));
        Assert.False(editing.Live.Game.CanHold);

        editing.Host.MoveTo(new Vector3(2f + Grip, 0f, 0f));
        Assert.StartsWith("set #1.0 transform", editing.Asked());

        // Shift means nothing there, so the place is saved.
        editing.Host.Run.Input.Hold(Key.LeftShift);
        editing.Host.LetGo();
        Assert.StartsWith("set #1.0 transform", editing.Asked());
        AssertNear(new Vector3(2f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
    }

    /// <summary>The button goes up in a tick without a move, so two of the last three count, which is 2 units a second.</summary>
    [Fact]
    public void Flings_what_falls_with_the_speed_of_the_drag_when_shift_is_held_and_saves_nothing()
    {
        using var editing = Select(0f);
        string before = editing.File;

        Swing(editing, new Vector3(Grip, 0f, 0f), Vector3.UnitX);
        var shown = editing.Host.Viewport.Handle.Look.Fling;
        Assert.NotNull(shown);
        Assert.Equal(3f, shown.Value.Velocity.X, 0.1f);
        editing.Host.LetGo();

        // The game hasn't answered, so it's sent the first three steps of the drag and then where that ended.
        var asked = Asked(editing, 6);
        Assert.Equal("hold #1.0", asked[0]);
        Assert.StartsWith("""set #1.0 transform { "position": [1.2""", asked[4]);
        AssertNear(new Vector3(2f, 0f, 0f), Speed(asked[5], "#1.0", "velocity"), within: 0.1f);
        Assert.Equal(Vector3.Zero, Speed(asked[5], "#1.0", "spin"));
        Assert.Null(editing.Host.Viewport.Handle.Look.Fling);

        editing.Say("ok 2", "ok 3", "ok 4", "ok 5", "ok 6", "ok 7", At("#1.0", "[1.3,0,0]"));
        Assert.Equal(new Vector3(1.3f, 0f, 0f), editing.PlaceOf("#1.0"));
        Assert.Equal(before, editing.File);
        editing.Host.Run.Input.Release(Key.LeftShift);
        editing.Host.PressWithControl(Key.Z);
        editing.AsksNothing();
        Assert.Equal(before, editing.File);
    }

    [Fact]
    public void Undo_does_not_move_what_was_flung_after_it_was_saved_somewhere()
    {
        using var editing = Select(0f);
        editing.Pull("#1.0", 1f);
        editing.Host.LetGo();
        Asked(editing, 4);
        editing.Say("ok 2", "ok 3", "ok 4", "ok 5", At("#1.0", "[1,0,0]"));
        Swing(editing, new Vector3(1f + Grip, 0f, 0f), Vector3.UnitX);
        editing.Host.LetGo();
        Assert.StartsWith("release #1.0 {", Asked(editing, 6)[5]);

        editing.Host.Run.Input.Release(Key.LeftShift);
        editing.Host.PressWithControl(Key.Z);

        editing.AsksNothing();
    }

    [Fact]
    public void Flings_what_the_game_made_and_snapping_changes_nothing_about_its_speed()
    {
        using var editing = Select(3f);
        editing.Host.Viewport.Settings.SnapWhileMoving = true;

        Swing(editing, new Vector3(3f + Grip, 0f, 0f), Vector3.UnitX);
        editing.Host.LetGo();

        string release = Asked(editing, 6)[5];
        AssertNear(new Vector3(2f, 0f, 0f), Speed(release, "#3.0", "velocity"), within: 0.1f);
    }

    [Fact]
    public void Drops_and_saves_what_rested_before_it_was_let_go_though_shift_is_held()
    {
        using var editing = Select(0f);
        Swing(editing, new Vector3(Grip, 0f, 0f), Vector3.UnitX);

        editing.Step(8);
        Assert.Null(editing.Host.Viewport.Handle.Look.Fling);
        editing.Host.LetGo();

        Assert.Equal("release #1.0", Asked(editing, 6)[5]);
        AssertNear(new Vector3(1.2f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
    }

    [Fact]
    public void Drops_and_saves_what_still_moves_when_shift_is_not_held()
    {
        using var editing = Select(0f);
        Swing(editing, new Vector3(Grip, 0f, 0f), Vector3.UnitX);

        editing.Host.Run.Input.Release(Key.LeftShift);
        editing.Host.MoveTo(new Vector3(1.3f + Grip, 0f, 0f));
        editing.Host.LetGo();

        Assert.Equal("release #1.0", Asked(editing, 6)[5]);
        AssertNear(new Vector3(1.3f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
    }

    /// <summary>Seen from the front, up on the right of the ring round z is anticlockwise, which is a spin along +z.</summary>
    [Fact]
    public void Spins_what_is_let_go_of_by_the_rotate_handle()
    {
        using var editing = Select(0f);
        editing.Host.Game.Viewport.Drawing.Tool = SuperEditor.SceneView.HandleTool.Rotate;
        editing.Step(2);
        var middle = editing.Host.OnScreen(Vector3.Zero);
        const float radius = SuperEditor.SceneView.RotateHandle.Radius;
        Vector2 At(float angle) => middle + new Vector2(MathF.Cos(angle), -MathF.Sin(angle)) * radius;

        editing.Host.Run.HoldAt(At(0.6f));
        editing.Host.Run.Input.Hold(Key.LeftShift);
        for (int i = 1; i <= 12; i++)
        {
            editing.Host.MoveTo(At(0.6f + 0.05f * i));
        }

        editing.Host.LetGo();
        // 0.05 of a radian a tick at 30 ticks a second, for two of the last three, is 1 a second.
        string release = Asked(editing, 6)[5];
        Assert.Equal(Vector3.Zero, Speed(release, "#1.0", "velocity"));
        AssertNear(new Vector3(0f, 0f, 1f), Speed(release, "#1.0", "spin"), within: 0.05f);
    }

    /// <summary>
    /// The game takes the file in about half a second after it was saved, and by then the ball is somewhere else. It has to
    /// go on from there.
    /// </summary>
    [Fact]
    public void Leaves_a_ball_where_it_has_fallen_to_when_the_game_takes_in_the_file_it_was_saved_in()
    {
        using var editing = Select(0f);
        editing.Pull("#1.0", 1f);
        editing.Host.LetGo();
        Asked(editing, 4);
        var dropped = editing.InFile("enemy");
        string x = dropped.X.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // It still tells of where it was before, and then of the drop and the fall.
        editing.Say(At("#1.0", "[0,0,0]"));
        editing.Say("ok 2", "ok 3", "ok 4", "ok 5", At("#1.0", $"[{x},0,0]"));
        editing.Say(At("#1.0", $"[{x},-0.5,0]", "[0,0,20]"));
        editing.Say(At("#1.0", $"[{x},-1.5,0]", "[0,0,40]"));
        editing.AsksNothing();

        editing.Say(At("#1.0", $"[{x},0,0]"));

        string given = editing.Asked();
        Assert.StartsWith($$"""set #1.0 transform { "position": [{{x}}, -1.5, 0], "rotation": [0, 0, 40]""", given);
    }

    [Fact]
    public void Says_that_what_falls_can_be_flung_and_nothing_of_it_for_the_rest()
    {
        using var editing = Select(0f);
        Assert.Contains(editing.Host.Run.ShownText, shown => shown.Text == "Moving it is saved in yard, as where it starts. Hold Shift as you let go to fling it.");

        editing.Host.ClickAt(new Vector3(-3f, 0.5f, 0f));
        Assert.Contains(editing.Host.Run.ShownText, shown => shown.Text == "Moving it is saved in yard, as where it starts.");
    }
}
