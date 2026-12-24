using System.Numerics;
using Super;
using static SuperEditor.Tests.SceneView.SceneViewHost;

namespace SuperEditor.Tests.SceneView;

/// <summary>What the scene view's picture shows of the move handle and of a drag, and when it's drawn again for them.</summary>
public class MoveHandlePictureTests
{
    private const string Yard = """
        {
          "entities": {
            "near": {
              "transform": { "position": [0, 0, 0] },
              "model": "models/crate.glb",
              "children": { "lid": { "transform": { "position": [0, 1, 0] }, "model": "models/lid.glb" } },
            },
            "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
            "rules": { "music": {} },
          },
        }
        """;

    /// <summary>How far along the red arrow the tests take hold of it, in units.</summary>
    private const float Grip = 0.8f;

    private static readonly Vector3 Lid = new(0f, 1f, 0f);
    private static readonly Vector3 Aside = new(3f, 0f, 0f);

    private readonly NotingRunner _refusing = NotingRunner.Refusing("The file is locked.");

    /// <summary>The arrows' own lines, without their heads: the only ones over everything that are thicker than an outline.</summary>
    private static DebugLine[] Arrows(SceneViewHost<BareView> host) =>
        [.. host.Run.Debug.Lines.ToArray().Where(line => line.Look is { OnTop: true, Thickness: > 2f })];

    [Fact]
    public void Draws_the_arrows_from_the_selected_entity_and_none_with_nothing_to_move()
    {
        using var host = StartBare("aside", commands: _refusing, yard: Yard);
        host.Camera.Pitch = 0.4f;
        host.Run.Ticks(1);

        var arrows = Arrows(host);
        Assert.Equal(3, arrows.Length);
        Assert.All(arrows, arrow => Assert.Equal(new Vector3(3f, 0f, 0f), arrow.From));
        Assert.Contains(arrows, arrow => arrow.To is { X: > 3.5f, Y: 0f, Z: 0f });
        Assert.Contains(arrows, arrow => arrow.To is { X: 3f, Y: > 0.5f, Z: 0f });
        Assert.Contains(arrows, arrow => arrow.To is { X: 3f, Y: 0f, Z: > 0.5f });

        foreach (string? path in new[] { null, "rules" })
        {
            host.Session.Select(path);
            host.Run.Ticks(1);
            Assert.Empty(Arrows(host));
        }
    }

    [Fact]
    public void Has_no_arrows_when_there_are_no_commands_to_move_anything_with()
    {
        using var host = StartBare("aside", yard: Yard);

        Assert.Empty(Arrows(host));

        // Where the red one would be a click is a click, and there's nothing there.
        host.ClickAt(new Vector3(3f + Grip, 0f, 0f));
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Lights_the_arrow_under_the_mouse_and_the_one_that_is_dragged()
    {
        using var host = StartBare("near", commands: _refusing, yard: Yard);
        Color Red() => Assert.Single(Arrows(host), arrow => arrow.To.X > arrow.From.X + 0.1f).Color;
        Color Green() => Assert.Single(Arrows(host), arrow => arrow.To.Y > arrow.From.Y + 0.1f).Color;
        var red = Red();
        var green = Green();

        host.MoveTo(new Vector3(Grip, 0f, 0f), ticks: 2);
        Assert.NotEqual(red, Red());
        Assert.Equal(green, Green());

        // The one that's dragged stays lit wherever the mouse goes.
        host.HoldAt(new Vector3(Grip, 0f, 0f));
        host.MoveTo(new Vector3(Grip + 1f, 2f, 0f), ticks: 2);
        Assert.NotEqual(red, Red());

        host.LetGo(ticks: 2);
        Assert.Equal(red, Red());

        // Under a window over the view the mouse isn't the view's.
        host.MoveTo(new Vector3(0f, Grip, 0f), ticks: 2);
        Assert.NotEqual(green, Green());
        host.Run.Game.Steers = false;
        host.Run.Ticks(2);
        Assert.Equal(green, Green());
    }

    [Fact]
    public void Moves_the_entity_in_the_picture_with_its_outline_and_handle_and_without_building_the_world_again()
    {
        using var host = StartBare("near", commands: _refusing, yard: Yard);
        var game = host.Viewport.Game!;
        int builds = game.Builds;
        float OutlineLeft() => host.Run.Debug.Lines.ToArray().Where(line => line.Look is { OnTop: true, Thickness: 2f, Channel: null } && line.From.Y == 0f && line.To.Y == 0f && line.From.X == line.To.X).Min(line => line.From.X);
        Assert.Equal([Vector3.Zero, Lid, Aside], Places(game.World));

        host.HoldAt(new Vector3(Grip, 0f, 0f));
        host.MoveTo(new Vector3(Grip + 1f, 0f, 0f), ticks: 2);

        // The lid counts its place from the crate, so the world takes it along with nothing of its own changed.
        Assert.Equal([new Vector3(1f, 0f, 0f), Lid, Aside], Places(game.World));
        Assert.All(Arrows(host), arrow => Assert.Equal(new Vector3(1f, 0f, 0f), arrow.From));
        Assert.Equal(0.5f, OutlineLeft(), 3);

        // Refused, it's back where its file has it, and that takes no new world either.
        host.LetGo(ticks: 2);
        Assert.Equal([Vector3.Zero, Lid, Aside], Places(game.World));
        Assert.All(Arrows(host), arrow => Assert.Equal(Vector3.Zero, arrow.From));
        Assert.Equal(builds, game.Builds);
    }

    [Fact]
    public void Is_drawn_while_the_handle_is_used_and_rests_again_after()
    {
        using var host = StartEditor("near", _refusing, Yard);
        var view = host.Viewport;
        host.Run.Ticks(LongEnough);
        host.AssertRests();

        // The mouse on the arrow lights it.
        host.MoveTo(new Vector3(Grip, 0f, 0f), ticks: 2);
        Assert.True(view.WantsFrame);
        host.Run.Ticks(LongEnough);
        host.AssertRests();

        host.HoldAt(new Vector3(Grip, 0f, 0f));
        for (int i = 1; i <= LongEnough; i++)
        {
            int frames = view.Game!.Frames;
            host.MoveTo(new Vector3(Grip + i * 0.01f, 0f, 0f));
            Assert.True(i == 1 || view.Game.Frames == frames + 1, "Every tick that moves the entity should be drawn.");
        }

        // Held still, the picture has nothing new to show.
        host.Run.Ticks(LongEnough);
        host.AssertRests();

        host.LetGo(ticks: 2);
        Assert.True(view.WantsFrame);
        host.Run.Ticks(LongEnough);
        host.AssertRests();
    }

    /// <summary>The place of each entity that has a box standing for its model, counted from its parent, in the file's order.</summary>
    private static List<Vector3> Places(World world)
    {
        var places = new List<Vector3>();
        foreach (var box in world.Query<Model, Parent>())
        {
            places.Add(world.Get<Transform>(box.Second.Value).Position);
        }

        return places;
    }
}
