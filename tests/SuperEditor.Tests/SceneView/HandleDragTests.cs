using System.Numerics;
using Super;
using SuperEditor.SceneView;
using SuperEditor.Settings;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// Moving several entities with the mouse, and turning and scaling them: what shows meanwhile, and the one command that's
/// sent. <see cref="MoveHandleDragTests"/> has what goes for a single one that's moved.
/// </summary>
public sealed class HandleDragTests : IDisposable
{
    /// <summary>Two crates beside each other, and a cart that's turned a quarter and twice its size with a lamp on it.</summary>
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [3, 0, 0], "scale": [1, 2, 1] }, "model": "models/crate.glb" },
            "cart": {
              "transform": { "position": [-3, 0, 0], "rotation": [0, 90, 0], "scale": 2 },
              "children": {
                "lamp": { "transform": { "position": [0.5, 0.25, 0] }, "model": "models/lamp.glb" },
              },
            },
          },
        }
        """;

    private const float Grip = 0.8f;

    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor("near", new NotingRunner(), Yard);

    /// <summary>Looks from above and beside, so every ring and axis of a handle shows.</summary>
    public HandleDragTests()
    {
        _host.Camera.Yaw = 0.5f;
        _host.Camera.Pitch = 0.6f;
        _host.Run.Ticks(1);
    }

    public void Dispose() => _host.Dispose();

    private HandleTool Tool
    {
        get => _host.Viewport.Drawing.Tool;
        set => _host.Viewport.Drawing.Tool = value;
    }

    private static HandlePlace Place(SceneViewHost<EditorGame> host) => MoveHandle.Of(host.Session.Whole, host.Session.Placed, host.Session.Selected)!.Value;

    /// <summary>Where the ring for an axis is at an angle, in the window.</summary>
    private static Vector2 OnRing(SceneViewHost<EditorGame> host, int axis, float degrees)
    {
        var place = Place(host);
        float size = RotateHandle.Radius * HandleSize.UnitAt(host.Camera.Current, host.Viewport.Pane.Height, place.Origin)!.Value;
        return host.OnScreen(place.Origin + RotateHandle.Ring(place, axis).At(float.DegreesToRadians(degrees)) * size);
    }

    private Vector2 OnRing(int axis, float degrees) => OnRing(_host, axis, degrees);

    /// <summary>Where the box for an axis is, in the window, or the place this many times as far from the middle.</summary>
    private Vector2 OnBox(int axis, float times = 1f)
    {
        var (from, to) = ScaleHandle.Line(_host.Camera.Current, _host.Viewport.Pane.Height, Place(_host), axis)!.Value;
        return _host.OnScreen(from + (to - from) * times);
    }

    private void Drag(Vector2 from, Vector2 to, bool snap = false)
    {
        _host.Run.HoldAt(from);
        if (snap)
        {
            _host.Run.Input.Hold(Key.LeftControl);
        }

        _host.MoveTo(to);
        _host.LetGo();
        _host.Run.Input.Release(Key.LeftControl);
        _host.Run.Ticks(1);
    }

    private string Sent() => Assert.Single(_host.Commands.Lines);

    [Fact]
    public void Moves_every_selected_entity_the_same_way_in_the_world_with_one_command()
    {
        _host.Session.SelectSeveral(["aside", "cart/lamp", "near"]);

        _host.HoldAt(new Vector3(Grip, 0f, 0f));
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));
        AssertNear(new Vector3(1f, 0f, 0f), _host.PlaceOf("near"), within: 2e-3f);
        AssertNear(new Vector3(4f, 0f, 0f), _host.PlaceOf("aside"), within: 2e-3f);
        AssertNear(new Vector3(-2f, 0.5f, -1f), _host.PlaceOf("cart/lamp"), within: 2e-3f);
        AssertNear(new Vector3(-3f, 0f, 0f), _host.PlaceOf("cart"));
        Assert.Empty(_host.Commands.Lines);
        _host.LetGo();

        // The lamp counts its place from the cart, whose z runs along the world's x and is twice as long.
        Assert.Equal(
            """scene arrange yard {"near": {"position": [1, 0, 0]}, "aside": {"position": [4, 0, 0]}, "cart/lamp": {"position": [0.5, 0.25, 0.5]}}""",
            Sent());
        Assert.Null(_host.Session.Tried);
        AssertNear(Vector3.Zero, _host.PlaceOf("near"));
        Assert.Equal(3, _host.Session.Selection.Count);
    }

    [Fact]
    public void Changes_only_the_top_of_what_is_selected_by_the_handle_of_something_on_it()
    {
        _host.Session.SelectSeveral(["cart", "cart/lamp"]);
        var lamp = _host.PlaceOf("cart/lamp");

        _host.HoldAt(lamp + new Vector3(Grip, 0f, 0f));
        _host.MoveTo(lamp + new Vector3(Grip + 1f, 0f, 0f));
        AssertNear(lamp + Vector3.UnitX, _host.PlaceOf("cart/lamp"), within: 2e-3f);
        _host.MoveTo(lamp + new Vector3(Grip + 2f, 0f, 0f));
        AssertNear(lamp + 2f * Vector3.UnitX, _host.PlaceOf("cart/lamp"), within: 2e-3f);
        _host.LetGo();

        Assert.Equal("scene set yard cart transform.position [-1, 0, 0]", Sent());
    }

    [Theory]
    [InlineData(0, "[45, 0, 0]")]
    [InlineData(1, "[0, 45, 0]")]
    [InlineData(2, "[0, 0, 45]")]
    public void Turns_the_entity_by_the_ring_of_one_number_in_steps_of_the_angle(int axis, string rotation)
    {
        Tool = HandleTool.Rotate;

        // Where the ring is nearest to the camera, which is between the two axes it goes through.
        Drag(OnRing(axis, 30f), OnRing(axis, 71f), snap: true);

        Assert.Equal("scene arrange yard {\"near\": {\"rotation\": " + rotation + "}}", Sent());
    }

    [Fact]
    public void Turns_freely_in_tenths_of_a_degree_and_shows_it_meanwhile()
    {
        Tool = HandleTool.Rotate;
        _host.Session.Select("cart");
        var lamp = _host.PlaceOf("cart/lamp") - _host.PlaceOf("cart");

        _host.Run.HoldAt(OnRing(1, 30f));
        _host.MoveTo(OnRing(1, 50f));

        AssertNear(Vector3.Transform(lamp, Quaternion.CreateFromAxisAngle(Vector3.UnitY, float.DegreesToRadians(20f))), _host.PlaceOf("cart/lamp") - _host.PlaceOf("cart"), within: 5e-3f);
        var tried = Assert.Single(_host.Session.Tried!).Value.Rotation;
        Assert.InRange(tried.Y, 109.8f, 110.2f);
        Assert.Equal(MathF.Round(tried.Y, 1), tried.Y);
        Assert.Equal((0f, 0f), (tried.X, tried.Z));
        Assert.Empty(_host.Commands.Lines);

        _host.Run.Input.Press(Key.Escape);
        _host.Run.Ticks(1);
        Assert.Null(_host.Session.Tried);
        _host.LetGo(ticks: 3);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("cart", _host.Session.Selected);
    }

    [Fact]
    public void Turns_several_round_the_one_with_the_handle()
    {
        Tool = HandleTool.Rotate;
        _host.Game.Settings.Change(settings => settings.SnapAngle = 90f);
        _host.Session.SelectSeveral(["aside", "cart", "near"]);

        Drag(OnRing(1, 20f), OnRing(1, 105f), snap: true);

        Assert.Equal(
            "scene arrange yard {\"near\": {\"rotation\": [0, 90, 0]}, \"aside\": {\"position\": [0, 0, -3], \"rotation\": [0, 90, 0]}, "
                + "\"cart\": {\"position\": [0, 0, 3], \"rotation\": [0, 180, 0]}}",
            Sent());
    }

    [Fact]
    public void Scales_along_an_axis_and_along_all_from_the_middle()
    {
        Tool = HandleTool.Scale;
        Drag(OnBox(0), OnBox(0, 1.52f), snap: true);
        Drag(_host.OnScreen(Vector3.Zero), _host.OnScreen(Vector3.Zero) + new Vector2(MoveHandle.ArrowLength / 2f, 0f));

        Assert.Equal(
            ["""scene arrange yard {"near": {"scale": [1.5, 1, 1]}}""", """scene arrange yard {"near": {"scale": 1.5}}"""],
            _host.Commands.Lines);
    }

    [Fact]
    public void Scales_several_by_as_much_where_they_stand()
    {
        Tool = HandleTool.Scale;
        _host.Session.SelectSeveral(["cart", "aside", "near"]);

        Drag(OnBox(1), OnBox(1, 1.5f), snap: true);

        Assert.Equal(
            """scene arrange yard {"near": {"scale": [1, 1.5, 1]}, "aside": {"scale": [1, 3, 1]}, "cart": {"scale": [2, 3, 2]}}""",
            Sent());
    }

    [Theory]
    [InlineData(true, "[1, 0.1, 1]")]
    [InlineData(false, "[1, 0.01, 1]")]
    public void Never_scales_to_nothing_or_turns_a_thing_inside_out(bool snap, string scale)
    {
        Tool = HandleTool.Scale;

        Drag(OnBox(1), OnBox(1, -2f), snap);

        Assert.Equal("scene arrange yard {\"near\": {\"scale\": " + scale + "}}", Sent());
    }

    [Theory]
    [InlineData(HandleTool.Move)]
    [InlineData(HandleTool.Rotate)]
    [InlineData(HandleTool.Scale)]
    public void Lights_the_part_under_the_mouse_and_takes_a_click_on_it_for_a_click(HandleTool tool)
    {
        Tool = tool;
        var on = tool == HandleTool.Rotate ? OnRing(1, 30f) : OnBox(1, 0.8f);
        _host.MoveTo(on, ticks: 2);
        Assert.Equal(new HandleLook(_host.Viewport.Pane.Height, Lit: 1, tool), Look());

        _host.ClickAt(on);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("near", _host.Session.Selected);

        _host.MoveTo(on + new Vector2(200f, 0f), ticks: 2);
        Assert.Null(Look().Lit);
    }

    /// <summary>With Alt the left button is the camera's, also on top of the handle.</summary>
    [Theory]
    [InlineData(HandleTool.Move)]
    [InlineData(HandleTool.Rotate)]
    [InlineData(HandleTool.Scale)]
    public void Turns_the_camera_with_alt_held_and_changes_nothing(HandleTool tool)
    {
        Tool = tool;
        var on = tool == HandleTool.Rotate ? OnRing(1, 30f) : OnBox(1, 0.8f);
        float yaw = _host.Camera.Yaw;

        _host.Run.Input.Hold(Key.LeftAlt);
        _host.MoveTo(on, ticks: 2);
        Assert.Null(Look().Lit);
        _host.Run.HoldAt(on);
        _host.MoveTo(on + new Vector2(60f, 0f), ticks: 2);
        Assert.Null(_host.Session.Tried);
        _host.LetGo();
        _host.Run.Input.Release(Key.LeftAlt);
        _host.Run.Ticks(1);

        Assert.NotEqual(yaw, _host.Camera.Yaw);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("near", _host.Session.Selected);
    }

    [Fact]
    public void Picks_a_handle_with_a_key_or_on_the_toolbar_but_not_while_flying()
    {
        foreach (var (key, tool) in new[] { (Key.E, HandleTool.Rotate), (Key.R, HandleTool.Scale), (Key.W, HandleTool.Move) })
        {
            _host.Press(key);
            Assert.Equal(tool, Tool);
        }

        _host.PressWithControl(Key.R);
        _host.Run.HoldAt(_host.Middle, MouseButton.Right);
        _host.Press(Key.E);
        _host.LetGo(MouseButton.Right);
        Assert.Equal(HandleTool.Move, Tool);

        foreach (var (id, tool) in new[] { ("handle-rotate", HandleTool.Rotate), ("handle-scale", HandleTool.Scale), ("handle-move", HandleTool.Move) })
        {
            _host.Click("scene-tool:" + id);
            Assert.Equal(tool, Tool);
            Assert.True(_host.Run.Element("scene-tool:" + id).Checked);
        }
    }

    [Fact]
    public void Draws_another_handle_at_once_and_rests_after_it()
    {
        _host.Run.Ticks(SceneViewHost.LongEnough);
        _host.AssertRests();

        foreach (var key in new[] { Key.E, Key.R })
        {
            _host.Press(key);
            Assert.True(_host.Viewport.WantsFrame);
            _host.Run.Ticks(SceneViewHost.LongEnough);
            _host.AssertRests();
        }
    }

    [Fact]
    public void Remembers_the_handle_for_the_next_run()
    {
        using var folder = new TempFolder();
        using (var first = SceneViewHost.StartEditor("near", userData: new UserData(folder.Root)))
        {
            first.Press(Key.E);
        }

        using var second = SceneViewHost.StartEditor("near", userData: new UserData(folder.Root));
        Assert.Equal(HandleTool.Rotate, second.Viewport.Drawing.Tool);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Drops_what_is_selected_to_the_floor_with_one_command(bool key)
    {
        using var host = SceneViewHost.StartEditor(yard: """
            {
              "entities": {
                "one": { "transform": { "position": [0, 2, 0] }, "model": "cube" },
                "two": { "transform": { "position": [3, 4, 0] }, "model": "cube" },
              },
            }
            """);
        string before = host.Project.Read("yard");
        host.Session.SelectSeveral(["one", "two"]);
        host.Run.Ticks(2);

        if (key)
        {
            host.Press(Key.End);
        }
        else
        {
            host.Click("scene-tool:floor");
        }

        AssertNear(new Vector3(0f, 0.5f, 0f), host.PlaceOf("one"));
        AssertNear(new Vector3(3f, 0.5f, 0f), host.PlaceOf("two"));
        Assert.True(host.Game.Commands.Run("undo").Ok);
        Assert.Equal(before, host.Project.Read("yard"));
    }

    /// <summary>With the editor's real commands: the file has the turn of both and nothing else new, and one undo takes it back.</summary>
    [Fact]
    public void Writes_a_turn_of_several_to_the_file_and_one_undo_takes_it_back()
    {
        using var host = SceneViewHost.StartEditor("near", yard: Yard);
        host.Camera.Pitch = 0.8f;
        host.Viewport.Drawing.Tool = HandleTool.Rotate;
        host.Game.Settings.Change(settings => (settings.SnapWhileMoving, settings.SnapAngle) = (true, 90f));
        host.Session.SelectSeveral(["aside", "near"]);
        host.Run.Ticks(1);

        host.Run.HoldAt(OnRing(host, 1, 20f));
        host.MoveTo(OnRing(host, 1, 105f));
        host.LetGo();

        Assert.True(host.Game.Commands.Last is { Ok: true }, host.Game.Commands.Last?.Text);
        Assert.Equal(
            Yard.Replace("\"position\": [0, 0, 0]", "\"position\": [0, 0, 0], \"rotation\": [0, 90, 0]")
                .Replace("\"position\": [3, 0, 0]", "\"position\": [0, 0, -3], \"rotation\": [0, 90, 0]"),
            host.Project.Read("yard"));
        AssertNear(new Vector3(0f, 0f, -3f), host.PlaceOf("aside"));

        Assert.True(host.Game.Commands.Run("undo").Ok);
        Assert.Equal(Yard, host.Project.Read("yard"));
    }

    /// <summary>For a moment after the log opens, the picture has the shape the view had, and is squeezed into what's left.</summary>
    [Fact]
    public void Is_where_it_shows_while_the_picture_is_stretched()
    {
        Tool = HandleTool.Rotate;
        _host.Game.Panels.ShowLog(true);
        _host.Run.Ticks(1);
        var pane = _host.Viewport.Pane;
        var picture = _host.Viewport.Handle.Screen;
        Assert.True(picture.Y > pane.Height + 100f, "The picture should still have the shape it had.");
        Vector2 At(float degrees)
        {
            var place = Place(_host);
            float size = RotateHandle.Radius * HandleSize.UnitAt(_host.Camera.Current, picture.Y, place.Origin)!.Value;
            var point = place.Origin + RotateHandle.Ring(place, 1).At(float.DegreesToRadians(degrees)) * size;
            return new Vector2(pane.X, pane.Y) + _host.Camera.Current.Pixel(point, picture)!.Value * new Vector2(pane.Width, pane.Height) / picture;
        }

        Drag(At(30f), At(71f), snap: true);

        Assert.Equal(picture, _host.Viewport.Handle.Screen);
        Assert.Equal("""scene arrange yard {"near": {"rotation": [0, 45, 0]}}""", Sent());
    }

    [Fact]
    public void Goes_on_from_what_the_files_have_when_they_change_in_the_middle_and_ends_when_an_entity_is_gone()
    {
        _host.Session.SelectSeveral(["aside", "near"]);
        _host.HoldAt(new Vector3(Grip, 0f, 0f));
        _host.MoveTo(new Vector3(Grip + 1f, 0f, 0f));

        _host.Project.Write("yard", Yard.Replace("[3, 0, 0]", "[5, 0, 0]"));
        _host.Run.Ticks(20);
        AssertNear(new Vector3(6f, 0f, 0f), _host.PlaceOf("aside"), within: 2e-3f);
        AssertNear(new Vector3(1f, 0f, 0f), _host.PlaceOf("near"), within: 2e-3f);

        _host.Project.Write("yard", Yard.Replace("\"aside\"", "\"beside\""));
        _host.Run.Ticks(20);
        Assert.Null(_host.Session.Tried);
        _host.LetGo();
        Assert.Empty(_host.Commands.Lines);
    }

    private HandleLook Look() => _host.Viewport.Handle.Look;
}
