using System.Numerics;
using Super;
using SuperEditor.SceneView;
using SuperEditor.Scenes;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>Moving an entity with the mouse in the editor: what shows, what's sent, and what's in the file meanwhile.</summary>
public sealed class MoveHandleDragTests : IDisposable
{
    /// <summary>
    /// Two crates beside each other in front of the camera the tests set, one of them with a note on it that has no
    /// place of its own, a cart that's turned and twice its size with a lamp on it, and a placed torch.
    /// </summary>
    private const string Yard = """
        {
          // The two crates.
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": {
              "transform": {
                "position": [3, 0, 0],
              },
              "model": "models/crate.glb",
              "children": { "note": { "text": "Fragile" } },
            },
            "cart": {
              "transform": { "position": [-3, 0, 0], "rotation": [0, 90, 0], "scale": 2 },
              "children": {
                "lamp": { "transform": { "position": [0.5, 0.25, 0] }, "model": "models/lamp.glb" },
              },
            },
            "torch": { "scene": "props/torch", "transform": { "position": [0, 3, 0] } },
          },
        }
        """;

    /// <summary>How far along an arrow the tests take hold of it, in units, which is well on it from where the camera is.</summary>
    private const float Grip = 0.8f;

    /// <summary>Where the tests take hold of the red arrow of an entity at the origin.</summary>
    private static readonly Vector3 Red = new(Grip, 0f, 0f);

    /// <summary>The editor with the crate selected and commands that do nothing, so what shows after a drag is what the file still has.</summary>
    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor("near", new NotingRunner(), Yard);

    public void Dispose() => _host.Dispose();

    private static void AssertAt(Vector3 expected, Vector3 actual) => AssertNear(expected, actual, within: 2e-3f);

    [Fact]
    public void Shows_the_entity_where_it_is_dragged_and_sends_one_command_when_it_is_let_go()
    {
        byte[] file = File.ReadAllBytes(_host.Project.FileOf("yard"));

        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 0.5f, 0f, 0f));
        AssertAt(new Vector3(0.5f, 0f, 0f), _host.PlaceOf("near"));

        // The entity keeps to the arrow's line, also while the mouse strays off it.
        _host.MoveTo(new Vector3(Grip + 1f, -1f, 0f));
        var strayed = _host.PlaceOf("near");
        Assert.InRange(strayed.X, 0.9f, 1.1f);
        Assert.Equal((0f, 0f), (strayed.Y, strayed.Z));
        _host.MoveTo(new Vector3(Grip + 1.25f, 0f, 0f));
        AssertAt(new Vector3(1.25f, 0f, 0f), _host.PlaceOf("near"));
        Assert.Equal(new Vector3(1.25f, 0f, 0f), Assert.Single(_host.Session.Tried!, tried => tried.Key == "near").Value.Position);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal(file, File.ReadAllBytes(_host.Project.FileOf("yard")));

        _host.LetGo();
        Assert.Equal(["scene set yard near transform.position [1.25, 0, 0]"], _host.Commands.Lines);
        Assert.Null(_host.Session.Tried);
        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Equal("near", _host.Session.Selected);

        _host.Run.Ticks(5);
        Assert.Single(_host.Commands.Lines);
    }

    [Fact]
    public void Rounds_the_number_it_is_dragged_along_to_a_thousandth_and_leaves_the_other_two_as_the_file_has_them()
    {
        string yard = Yard.Replace("\"near\"", "\"near crate\"").Replace("[0, 0, 0]", "[0.12345, 0, -0.00025]");
        using var host = SceneViewHost.StartEditor("near crate", new NotingRunner(), yard);

        // Up the green arrow. The name has a space in it, so it's written in quotes.
        host.Drag(new Vector3(0.12345f, Grip, -0.00025f), new Vector3(0.12345f, Grip + 1.23456f, -0.00025f));

        Assert.Equal(["scene set yard \"near crate\" transform.position [0.12345, 1.235, -0.00025]"], host.Commands.Lines);
    }

    [Fact]
    public void Counts_the_position_from_a_parent_that_is_moved_and_turned()
    {
        _host.Session.Select("cart/lamp");
        AssertAt(new Vector3(-3f, 0.5f, -1f), _host.PlaceOf("cart/lamp"));

        // The cart is turned a quarter to the left, so the lamp's z runs along the world's x, and it's twice its size.
        _host.HoldAt(new Vector3(-3f + Grip, 0.5f, -1f));
        _host.MoveTo(new Vector3(-2f + Grip, 0.5f, -1f));
        AssertAt(new Vector3(-2f, 0.5f, -1f), _host.PlaceOf("cart/lamp"));
        _host.LetGo();

        Assert.Equal(["scene set yard cart/lamp transform.position [0.5, 0.25, 0.5]"], _host.Commands.Lines);
    }

    [Fact]
    public void Takes_everything_under_the_entity_along()
    {
        _host.Session.Select("cart");

        _host.HoldAt(new Vector3(-3f + Grip, 0f, 0f));
        _host.MoveTo(new Vector3(-2f + Grip, 0f, 0f));
        AssertAt(new Vector3(-2f, 0f, 0f), _host.PlaceOf("cart"));
        AssertAt(new Vector3(-2f, 0.5f, -1f), _host.PlaceOf("cart/lamp"));
        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        _host.LetGo();

        _host.Session.Select("torch");
        _host.HoldAt(new Vector3(Grip, 3f, 0f));
        _host.MoveTo(new Vector3(Grip - 2f, 3f, 0f));
        AssertAt(new Vector3(-2f, 3f, 0f), _host.PlaceOf("torch"));
        AssertAt(new Vector3(-1f, 3f, 0f), _host.PlaceOf("torch//flame"));
    }

    [Fact]
    public void Gives_a_drag_up_with_escape()
    {
        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));
        Assert.True(_host.Viewport.Dragging);
        _host.Run.Input.Press(Key.Escape);
        _host.Run.Ticks(1);

        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Null(_host.Session.Tried);
        Assert.True(_host.Viewport.Dragging, "The tick of the Escape should still be the drag's, so nothing else acts on the key.");

        // The button is still down, and nothing is held by it any more.
        _host.MoveTo(new Vector3(Grip + 2f, 0f, 0f));
        Assert.False(_host.Viewport.Dragging);
        _host.LetGo(ticks: 3);
        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Gives_a_drag_up_when_the_settings_window_opens_over_it()
    {
        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));
        _host.Run.Game.SettingsWindow.Show();
        _host.Run.Ticks(1);

        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        _host.Run.Game.SettingsWindow.Close();
        _host.MoveTo(new Vector3(Grip + 2f, 0f, 0f));
        _host.LetGo();
        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("near", _host.Session.Selected);
    }

    [Fact]
    public void Sends_nothing_for_an_arrow_that_is_pressed_and_let_go_and_keeps_the_selection()
    {
        // Nothing is behind the end of the arrow, so a click there would let the selection go.
        _host.ClickAt(Red);
        Assert.Equal("near", _host.Session.Selected);

        // Nor is anything sent for one that's taken away and back.
        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));
        _host.MoveTo(Red);
        _host.LetGo();

        Assert.Empty(_host.Commands.Lines);
        Assert.Null(_host.Session.Tried);
        Assert.Equal("near", _host.Session.Selected);
    }

    [Fact]
    public void Picks_with_a_click_beside_the_handle()
    {
        // A little under the arrow there's nothing, and further along there's the other crate.
        _host.Run.ClickAt(_host.OnScreen(Red) + new Vector2(0f, MoveHandle.Reach + 2f));
        Assert.Null(_host.Session.Selected);

        _host.Session.Select("near");
        _host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal("aside", _host.Session.Selected);
        Assert.Empty(_host.Commands.Lines);
    }

    [Theory]
    [InlineData(Key.LeftShift)]
    [InlineData(Key.RightControl)]
    public void A_click_with_Shift_or_Ctrl_adds_what_it_hits_to_the_selected_ones_or_takes_it_out(Key held)
    {
        _host.Run.Input.Hold(held);
        _host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal(["near", "aside"], _host.Session.Selection);
        Assert.Equal("aside", _host.Session.Selected);

        // A click on nothing leaves them as they are.
        _host.Run.ClickAt(_host.OnScreen(Red) + new Vector2(0f, MoveHandle.Reach + 2f));
        Assert.Equal(["near", "aside"], _host.Session.Selection);

        // With Shift that goes for a click on the handle too. With Ctrl the handle is taken hold of, to move in steps.
        _host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal(held == Key.LeftShift ? ["near"] : ["near", "aside"], _host.Session.Selection);
        Assert.Equal(held == Key.LeftShift ? "near" : "aside", _host.Session.Selected);

        _host.Run.Input.Release(held);
        _host.Run.ClickAt(_host.OnScreen(Red) + new Vector2(0f, MoveHandle.Reach + 2f));
        Assert.Empty(_host.Session.Selection);
    }

    [Fact]
    public void Drags_an_entity_from_where_the_scene_it_places_has_it()
    {
        using var host = SceneViewHost.StartEditor(yard: """{ "entities": { "lamp": { "scene": "props/lamp" } } }""");
        host.Project.Write("props/lamp", TempProject.Lamp);
        host.Run.Ticks(SceneViewHost.LongEnough);
        host.Session.Select("lamp");

        host.HoldAt(new Vector3(Grip, 2f, 0f));
        host.MoveTo(new Vector3(Grip + 0.5f, 2f, 0f));
        AssertAt(new Vector3(0.5f, 2f, 0f), host.PlaceOf("lamp"));
        AssertAt(new Vector3(0.5f, 3f, 0f), host.PlaceOf("lamp//flame"));
        host.LetGo();

        // Only its position is written, so it's still turned as its scene has it.
        Assert.Equal("""{ "entities": { "lamp": { "scene": "props/lamp", "transform": { "position": [0.5, 2, 0] } } } }""", host.Project.Read("yard"));
        AssertAt(new Vector3(0.5f, 2f, 0f), host.PlaceOf("lamp"));
        Assert.Equal(new Vector3(0f, 90f, 0f), SceneTransform.Values(host.Session.Whole!.Scene.Find("lamp")!)!.Value.Rotation);
    }

    [Fact]
    public void Turns_and_zooms_the_camera_from_on_top_of_an_arrow()
    {
        var arrow = _host.OnScreen(Red);

        _host.MoveTo(arrow);
        _host.Run.Input.Scroll(1f);
        _host.Run.Ticks(1);
        Assert.Equal(8.5f, _host.Camera.Distance, 3);

        _host.Run.HoldAt(arrow, MouseButton.Right);
        _host.MoveTo(arrow + new Vector2(40f, 0f));
        _host.LetGo(MouseButton.Right);
        Assert.Equal(-0.2f, _host.Camera.Yaw, 3);

        var pivot = _host.Camera.Pivot;
        _host.Run.HoldAt(_host.OnScreen(Red), MouseButton.Middle);
        _host.MoveTo(arrow + new Vector2(80f, 0f));
        _host.LetGo(MouseButton.Middle);
        Assert.NotEqual(pivot, _host.Camera.Pivot);

        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Has_no_handle_for_an_entity_without_a_transform()
    {
        _host.Session.Select("aside/note");

        // Where its x arrow would be, beside the box that shows there.
        _host.HoldAt(new Vector3(3f + Grip, 0f, 0f));
        _host.MoveTo(new Vector3(3f + Grip + 1f, 0f, 0f));

        Assert.Null(_host.Session.Tried);
        _host.LetGo();
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Moves_what_is_inside_a_placed_scene_in_that_place_only()
    {
        _host.Session.Select("torch//flame");

        _host.HoldAt(new Vector3(1f + Grip, 3f, 0f));
        _host.MoveTo(new Vector3(1f + Grip + 1f, 3f, 0f));
        var tried = Assert.Single(_host.Session.Tried!);
        Assert.Equal("torch//flame", tried.Key);
        _host.LetGo();

        Assert.StartsWith("scene set yard torch flame/transform.position [", Assert.Single(_host.Commands.Lines));
    }

    [Fact]
    public void Moves_in_quarters_of_a_unit_while_ctrl_is_held()
    {
        _host.HoldAt(Red);
        _host.Run.Input.Hold(Key.LeftControl);
        _host.MoveTo(new Vector3(Grip + 0.1f, 0f, 0f));
        AssertAt(Vector3.Zero, _host.PlaceOf("near"));
        _host.MoveTo(new Vector3(Grip + 0.66f, 0f, 0f));
        AssertAt(new Vector3(0.75f, 0f, 0f), _host.PlaceOf("near"));

        _host.Run.Input.Release(Key.LeftControl);
        _host.Run.Ticks(1);
        AssertAt(new Vector3(0.66f, 0f, 0f), _host.PlaceOf("near"));
        _host.Run.Input.Hold(Key.LeftControl);
        _host.LetGo();

        Assert.Equal(["scene set yard near transform.position [0.75, 0, 0]"], _host.Commands.Lines);
    }

    [Fact]
    public void Moves_in_the_steps_of_the_settings_while_ctrl_is_held()
    {
        _host.Run.Game.Settings.Change(settings => settings.SnapStep = 0.5f);

        _host.HoldAt(Red);
        _host.Run.Input.Hold(Key.LeftControl);
        _host.MoveTo(new Vector3(Grip + 0.66f, 0f, 0f));
        AssertAt(new Vector3(0.5f, 0f, 0f), _host.PlaceOf("near"));
        _host.LetGo();

        Assert.Equal(["scene set yard near transform.position [0.5, 0, 0]"], _host.Commands.Lines);
    }

    [Fact]
    public void Moves_in_steps_without_ctrl_while_snapping_is_on_and_freely_with_it()
    {
        _host.Run.Game.Settings.Change(settings =>
        {
            settings.SnapStep = 0.5f;
            settings.SnapWhileMoving = true;
        });

        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 0.66f, 0f, 0f));
        AssertAt(new Vector3(0.5f, 0f, 0f), _host.PlaceOf("near"));

        // Ctrl does the other: the same drag moves freely.
        _host.Run.Input.Hold(Key.LeftControl);
        _host.MoveTo(new Vector3(Grip + 0.66f, 0f, 0f));
        AssertAt(new Vector3(0.66f, 0f, 0f), _host.PlaceOf("near"));
        _host.Run.Input.Release(Key.LeftControl);
        _host.LetGo();
    }

    [Fact]
    public void Stays_in_sight_when_it_is_dragged_past_the_horizon_and_comes_back_from_there()
    {
        _host.Camera.Pitch = 0.3f;

        // Up the screen is away from the camera, to where the blue arrow's axis runs out at the horizon and beyond.
        _host.HoldAt(new Vector3(0f, 0f, Grip));
        _host.MoveTo(new Vector3(0f, 0f, Grip - 5f));
        AssertAt(new Vector3(0f, 0f, -5f), _host.PlaceOf("near"));
        for (float y = _host.OnScreen(new Vector3(0f, 0f, -5f)).Y; y > _host.Viewport.Pane.Y; y -= 3f)
        {
            _host.MoveTo(new Vector2(_host.Middle.X, y));
            Assert.InRange(_host.PlaceOf("near").Z, -10f / MoveHandle.EndOn, -5f + Grip);
        }

        _host.MoveTo(new Vector3(0f, 0f, Grip - 2f));
        AssertAt(new Vector3(0f, 0f, -2f), _host.PlaceOf("near"));
    }

    [Fact]
    public void Goes_on_when_the_files_are_read_again_in_the_middle_and_ends_when_the_entity_is_gone()
    {
        _host.HoldAt(Red);
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));
        _host.Project.Write("yard", Yard.Replace("[3, 0, 0]", "[5, 0, 0]"));
        _host.Run.Ticks(20);
        AssertAt(new Vector3(5f, 0f, 0f), _host.PlaceOf("aside"));
        AssertAt(new Vector3(1f, 0f, 0f), _host.PlaceOf("near"));

        _host.Project.Write("yard", Yard.Replace("\"near\"", "\"far\""));
        _host.Run.Ticks(20);
        Assert.Null(_host.Session.Tried);
        AssertAt(Vector3.Zero, _host.PlaceOf("far"));
        _host.LetGo();
        Assert.Empty(_host.Commands.Lines);
    }

    /// <summary>With the editor's real commands: the file has the new position and nothing else new, and undo takes it back.</summary>
    [Fact]
    public void Writes_the_new_position_to_the_file_and_undo_takes_it_back()
    {
        using var host = SceneViewHost.StartEditor("aside", yard: Yard);
        string file = host.Project.FileOf("yard");
        var commands = host.Run.Game.Commands;

        host.HoldAt(new Vector3(3f + Grip, 0f, 0f));
        host.MoveTo(new Vector3(1.5f + Grip, 0f, 0f));
        AssertAt(new Vector3(1.5f, 0f, 0f), host.PlaceOf("aside"));
        Assert.Equal(Yard, File.ReadAllText(file));
        host.LetGo();

        Assert.True(commands.Last is { Ok: true }, commands.Last?.Text);
        Assert.Equal(Yard.Replace("\"position\": [3, 0, 0],", "\"position\": [1.5, 0, 0],"), File.ReadAllText(file));
        Assert.Null(host.Session.Tried);
        AssertAt(new Vector3(1.5f, 0f, 0f), host.PlaceOf("aside"));

        var undone = commands.Run("undo");
        Assert.True(undone.Ok, undone.Text);
        Assert.Equal(Yard, File.ReadAllText(file));
        AssertAt(new Vector3(3f, 0f, 0f), host.PlaceOf("aside"));
    }
}
