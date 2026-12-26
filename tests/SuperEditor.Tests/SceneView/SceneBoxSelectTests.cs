using System.Numerics;
using Super;
using SuperEditor.SceneView;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.SceneView;

/// <summary>Dragging a box over the scene view to select what's in it.</summary>
public sealed class SceneBoxSelectTests : IDisposable
{
    private static readonly Vector3 Near = new(0f, 0.5f, 0f);
    private static readonly Vector3 Aside = new(3f, 0.5f, 0f);
    private static readonly Vector2 Margin = new(25f, 25f);

    private readonly SceneViewHost<EditorGame> _host = SceneViewHost.StartEditor();

    public void Dispose() => _host.Dispose();

    /// <summary>Holds the left button at one corner of a box round these points of the world and moves to the other.</summary>
    private void DragRound(params Vector3[] points)
    {
        var shown = points.Select(_host.OnScreen).ToArray();
        _host.Run.HoldAt(shown.Aggregate(Vector2.Min) - Margin);
        _host.MoveTo(shown.Aggregate(Vector2.Max) + Margin, ticks: 3);
    }

    /// <summary>Drags a small box where nothing shows.</summary>
    private void DragOverNothing() => _host.Run.Drag(_host.OnScreen(Near) + new Vector2(0f, 150f), new Vector2(30f, 30f));

    [Fact]
    public void A_drag_shows_a_box_and_selects_what_is_in_it()
    {
        Assert.False(_host.Has(SceneViewPane.BoxId));

        DragRound(Near, Aside);
        Assert.True(_host.Has(SceneViewPane.BoxId));
        Assert.Empty(_host.Session.Selection);

        _host.LetGo();
        Assert.False(_host.Has(SceneViewPane.BoxId));
        Assert.Equal(["near", "aside"], _host.Session.Selection);
        Assert.Equal("aside", _host.Session.Selected);
    }

    [Fact]
    public void A_box_round_one_thing_leaves_the_others_and_one_round_nothing_selects_nothing()
    {
        DragRound(Aside);
        _host.LetGo();
        Assert.Equal(["aside"], _host.Session.Selection);

        DragOverNothing();
        Assert.Empty(_host.Session.Selection);
    }

    [Fact]
    public void A_box_over_any_part_of_a_thing_selects_it_and_one_just_past_its_edge_does_not()
    {
        // The crate is one unit wide and stands on its origin, so this is just inside its top, far from its middle.
        var top = _host.OnScreen(new Vector3(3f, 0.95f, 0f));
        _host.Run.Drag(top - new Vector2(6f, 40f), new Vector2(12f, 40f));
        Assert.Equal(["aside"], _host.Session.Selection);

        var above = _host.OnScreen(new Vector3(3f, 1.3f, 0f));
        _host.Run.Drag(above - new Vector2(6f, 40f), new Vector2(12f, 40f));
        Assert.Empty(_host.Session.Selection);
    }

    [Fact]
    public void Goes_by_the_shape_a_box_has_in_the_picture_and_not_by_a_rectangle_round_it()
    {
        // A crate turned a quarter of a quarter looks like a diamond from above, and the corners of the rectangle round
        // it are empty.
        var turned = new Transform(Vector3.Zero, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 4f), Vector3.One);
        PlacedEntity[] placed = [new("crate", "crate", null, turned, turned.Matrix, PlacedLook.Model)];
        var camera = new Camera(new Vector3(0f, 20f, 0.001f), new Vector3(0f, 0.5f, 0f));
        var screen = new Vector2(800f, 600f);
        var middle = camera.Pixel(new Vector3(0f, 1f, 0f), screen)!.Value;
        var corner = camera.Pixel(new Vector3(0.5f, 1f, 0.5f), screen)!.Value;
        var reach = Vector2.Abs(corner - middle);

        Assert.Equal(["crate"], ScenePlacement.Inside(placed, camera, screen, middle - reach, middle));
        Assert.Empty(ScenePlacement.Inside(placed, camera, screen, middle + reach * 0.8f, middle + reach * 1.2f));
        Assert.Empty(ScenePlacement.Inside(placed, new Camera(new Vector3(0f, 0.5f, 5f), new Vector3(0f, 0.5f, 10f)), screen, Vector2.Zero, screen));
    }

    [Fact]
    public void A_box_the_camera_stands_in_counts_by_the_part_in_front_of_it()
    {
        // A floor far wider than the view, seen from just above it: every corner is behind the camera or out of sight.
        var floor = new Transform(Vector3.Zero, Quaternion.Identity, new Vector3(100f, 1f, 100f));
        PlacedEntity[] placed = [new("floor", "floor", null, floor, floor.Matrix * Matrix4x4.CreateTranslation(0f, -0.5f, 0f), PlacedLook.Model)];
        var camera = new Camera(new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, -3f));
        var screen = new Vector2(800f, 600f);

        Assert.Equal(["floor"], ScenePlacement.Inside(placed, camera, screen, new Vector2(390f, 400f), new Vector2(410f, 420f)));
    }

    [Theory]
    [InlineData(Key.LeftShift)]
    [InlineData(Key.LeftControl)]
    public void With_Shift_or_Ctrl_a_box_adds_to_what_is_selected(Key held)
    {
        _host.Session.Select("spot");
        _host.Run.Input.Hold(held);

        DragRound(Near);
        _host.LetGo();
        Assert.Equal(["spot", "near"], _host.Session.Selection);

        DragOverNothing();
        Assert.Equal(["spot", "near"], _host.Session.Selection);
    }

    [Fact]
    public void Escape_gives_the_box_up_and_leaves_the_selection()
    {
        _host.Session.Select("spot");
        DragRound(Near, Aside);

        _host.Press(Key.Escape);
        Assert.False(_host.Has(SceneViewPane.BoxId));
        _host.LetGo();

        Assert.Equal(["spot"], _host.Session.Selection);
    }

    [Fact]
    public void A_drag_that_starts_on_the_handle_moves_the_entity_and_makes_no_box()
    {
        _host.Session.Select("near");
        _host.Run.Ticks(2);

        _host.HoldAt(new Vector3(0.5f, 0f, 0f));
        _host.MoveTo(new Vector3(1.5f, 0f, 0f), ticks: 3);

        Assert.False(_host.Has(SceneViewPane.BoxId));
        _host.LetGo();
        Assert.Equal(["near"], _host.Session.Selection);
    }
}
