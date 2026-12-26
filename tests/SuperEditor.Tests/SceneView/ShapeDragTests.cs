using System.Numerics;
using Super;
using SuperEditor.SceneView;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

/// <summary>Changing a light's range and a collider's size with the mouse, by the points on their shapes.</summary>
public sealed class ShapeDragTests : IDisposable
{
    private const string Yard = """
        {
          "entities": {
            // Lights the way.
            "lamp": { "transform": { "position": [0, 0.5, 0] }, "pointLight": { "range": 2, "color": [1, 0.6, 0.2] } },
            "wall": { "transform": { "position": [0, 0.5, 0], "scale": 4 }, "collider": { "shape": "box", "size": [1, 0.5, 1] } },
            "torch": { "scene": "props/lamp", "transform": { "position": [0, 0.5, 0] } },
          },
        }
        """;

    /// <summary>The point at the right of the lamp's ball, which is past the end of the red arrow, and of the wall's box.</summary>
    private static readonly Vector3 Right = new(2f, 0.5f, 0f);

    private readonly SceneViewHost<BareView> _host = StartBare("lamp", yard: Yard);

    public void Dispose() => _host.Dispose();

    private MoveDrag Handle => _host.Viewport.Handle;

    private ShapesLook Look => Handle.Shapes.LookOf(_host.Session.Placed);

    private float Radius => Assert.IsType<BallShape>(Assert.Single(Look.Shapes!).Shape).Radius;

    private static Vector3 At(float x) => new(x, 0.5f, 0f);

    [Fact]
    public void Shows_the_range_as_it_is_dragged_and_sends_one_command_when_it_is_let_go()
    {
        string file = _host.Project.Read("yard");
        _host.HoldAt(Right);
        _host.MoveTo(At(2.6f));
        _host.MoveTo(At(3.25f));

        Assert.Equal(3.25f, Radius, 2);
        Assert.Empty(_host.Commands.Lines);
        Assert.Equal("lamp", _host.Session.Selected);

        _host.LetGo();

        Assert.Equal(["scene set yard lamp pointLight.range 3.25"], _host.Commands.Lines);
        Assert.Equal(2f, Radius);
        Assert.Equal(file, _host.Project.Read("yard"));
    }

    [Fact]
    public void The_real_command_changes_the_number_and_nothing_else_and_undo_brings_it_back()
    {
        using var host = StartEditor("lamp", yard: Yard);
        host.Drag(Right, At(3.25f));
        Assert.Equal(Yard.Replace("\"range\": 2", "\"range\": 3.25"), host.Project.Read("yard"));

        host.PressWithControl(Key.Z);
        Assert.Equal(Yard, host.Project.Read("yard"));
    }

    [Fact]
    public void A_boxs_side_goes_with_the_mouse_and_the_one_across_as_far_the_other_way()
    {
        _host.Session.Select("wall");
        _host.Run.Ticks(1);
        _host.HoldAt(Right);
        Assert.True(Handle.Shapes.Holds);

        _host.MoveTo(At(3f));

        // Its entity is four times its size, so a side that's 3 units off is of a box of 1.5.
        var box = Assert.IsType<BoxShape>(Assert.Single(Look.Shapes!).Shape);
        Assert.Equal(3f, Vector3.Transform(new Vector3(0.5f, 0f, 0f), box.Box).X, 2);
        Assert.Equal(-3f, Vector3.Transform(new Vector3(-0.5f, 0f, 0f), box.Box).X, 2);

        _host.LetGo();
        Assert.Equal(["scene set yard wall collider.size [1.5, 0.5, 1]"], _host.Commands.Lines);
    }

    [Fact]
    public void Goes_in_steps_while_control_is_held()
    {
        _host.HoldAt(Right);
        _host.Run.Input.Hold(Key.LeftControl);
        _host.MoveTo(At(3.2f));
        Assert.Equal(3.25f, Radius);

        // It stops at the last step above nothing.
        _host.MoveTo(At(-3f));
        Assert.Equal(0.25f, Radius);

        _host.LetGo();
        _host.Run.Input.Release(Key.LeftControl);
        Assert.Equal(["scene set yard lamp pointLight.range 0.25"], _host.Commands.Lines);
    }

    [Fact]
    public void Never_gets_so_small_that_it_cannot_be_dragged_out_again()
    {
        _host.HoldAt(Right);
        _host.MoveTo(At(-3f));

        Assert.Equal(ShapeGrip.Least, Radius);
    }

    [Fact]
    public void A_click_or_a_drag_back_to_where_it_was_sends_nothing()
    {
        _host.ClickAt(Right);
        Assert.Equal("lamp", _host.Session.Selected);

        _host.HoldAt(Right);
        _host.MoveTo(At(3f));
        _host.MoveTo(Right);
        _host.LetGo();

        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Another_selection_meanwhile_ends_it_with_nothing_sent()
    {
        _host.HoldAt(Right);
        _host.MoveTo(At(3f));
        _host.Session.Select("wall");
        _host.MoveTo(At(3.5f));
        _host.LetGo();

        Assert.False(Handle.Holds);
        Assert.Empty(_host.Commands.Lines);
    }

    [Fact]
    public void Lights_the_point_under_the_mouse_and_draws_the_picture_again_for_it()
    {
        using var host = StartEditor("lamp", new NotingRunner(), Yard);
        host.Run.Ticks(LongEnough);
        host.AssertRests();
        int frames = host.Viewport.Game!.Frames;

        host.MoveTo(Right, ticks: 3);
        Assert.NotNull(host.Viewport.Handle.Shapes.LookOf(host.Session.Placed).Lit);
        Assert.True(host.Viewport.Game.Frames > frames);

        host.Run.Ticks(LongEnough);
        host.AssertRests();
    }

    [Fact]
    public void What_is_inside_a_placed_scene_shows_its_shape_and_has_no_points_to_drag()
    {
        _host.Project.Write("props/lamp", TempProject.Lamp);
        _host.Session.Refresh();
        _host.Session.Select("torch");
        _host.Camera.LookAt(new Vector3(0f, 2f, 0f), 25f);
        _host.Run.Ticks(1);
        var look = Look;
        var ball = Assert.IsType<BallShape>(Assert.Single(look.Shapes!).Shape);
        Assert.NotEqual(look.Points, look.Shapes![0].Key);

        foreach (var grip in ball.Grips)
        {
            _host.MoveTo(grip.At);
            Assert.Null(Look.Lit);
        }
    }

    [Fact]
    public void Works_from_the_top_as_well()
    {
        _host.Camera.LookFrom(CameraView.Top);
        _host.Run.Ticks(1);

        _host.HoldAt(Right);
        _host.MoveTo(At(3f));
        _host.LetGo();

        Assert.Equal(["scene set yard lamp pointLight.range 3"], _host.Commands.Lines);
    }
}
