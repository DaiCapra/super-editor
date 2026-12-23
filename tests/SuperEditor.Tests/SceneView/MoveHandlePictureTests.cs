using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.SceneView;
using static SuperEditor.Tests.RunHelp;
using static SuperEditor.Tests.SceneView.SceneViewHelp;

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

    private static TempProject Project() => TempProject.With(("yard", Yard));

    /// <summary>The arrows' own lines, without their heads: the only ones over everything that are thicker than an outline.</summary>
    private static DebugLine[] Arrows<TGame>(HeadlessRun<TGame> run)
        where TGame : class, IGame =>
        [.. run.Debug.Lines.ToArray().Where(line => line.Look is { OnTop: true, Thickness: > 2f })];

    [Fact]
    public void Draws_the_arrows_from_the_selected_entity_and_none_with_nothing_to_move()
    {
        using var project = Project();
        var session = Open(project, "aside");
        session.Camera.Pitch = 0.4f;
        using var run = BareView.Start(session, commands: NotingRunner.Refusing("The file is locked."));

        var arrows = Arrows(run);
        Assert.Equal(3, arrows.Length);
        Assert.All(arrows, arrow => Assert.Equal(new Vector3(3f, 0f, 0f), arrow.From));
        Assert.Contains(arrows, arrow => arrow.To is { X: > 3.5f, Y: 0f, Z: 0f });
        Assert.Contains(arrows, arrow => arrow.To is { X: 3f, Y: > 0.5f, Z: 0f });
        Assert.Contains(arrows, arrow => arrow.To is { X: 3f, Y: 0f, Z: > 0.5f });

        foreach (string? path in new[] { null, "rules" })
        {
            session.Select(path);
            run.Ticks(1);
            Assert.Empty(Arrows(run));
        }
    }

    [Fact]
    public void Has_no_arrows_when_there_are_no_commands_to_move_anything_with()
    {
        using var project = Project();
        var session = Open(project, "aside");
        using var run = BareView.Start(session);

        Assert.Empty(Arrows(run));

        // Where the red one would be a click is a click, and there's nothing there.
        ClickAt(run, OnScreen(run.Game.Viewport.Pane, session, new Vector3(3f + Grip, 0f, 0f)));
        Assert.Null(session.Selected);
    }

    [Fact]
    public void Lights_the_arrow_under_the_mouse_and_the_one_that_is_dragged()
    {
        using var project = Project();
        var session = Open(project, "near");
        using var run = BareView.Start(session, commands: NotingRunner.Refusing("The file is locked."));
        var viewport = run.Game.Viewport;
        DebugLine Red() => Assert.Single(Arrows(run), arrow => arrow.To.X > arrow.From.X + 0.1f);
        DebugLine Green() => Assert.Single(Arrows(run), arrow => arrow.To.Y > arrow.From.Y + 0.1f);
        var red = Red();
        var green = Green();

        run.Input.MoveMouse(OnScreen(viewport.Pane, session, new Vector3(Grip, 0f, 0f)));
        run.Ticks(2);
        Assert.NotEqual(red.Color, Red().Color);
        Assert.Equal(green.Color, Green().Color);

        // The one that's dragged stays lit wherever the mouse goes.
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        run.Input.MoveMouse(OnScreen(viewport.Pane, session, new Vector3(Grip + 1f, 2f, 0f)));
        run.Ticks(2);
        Assert.NotEqual(red.Color, Red().Color);

        run.Input.Release(MouseButton.Left);
        run.Ticks(2);
        Assert.Equal(red.Color, Red().Color);

        // Under a window over the view the mouse isn't the view's.
        run.Input.MoveMouse(OnScreen(viewport.Pane, session, new Vector3(0f, Grip, 0f)));
        run.Ticks(2);
        Assert.NotEqual(green.Color, Green().Color);
        run.Game.Steers = false;
        run.Ticks(2);
        Assert.Equal(green.Color, Green().Color);
    }

    [Fact]
    public void Moves_the_entity_in_the_picture_with_its_outline_and_handle_and_without_building_the_world_again()
    {
        using var project = Project();
        var session = Open(project, "near");
        using var run = BareView.Start(session, commands: NotingRunner.Refusing("The file is locked."));
        var viewport = run.Game.Viewport;
        var game = viewport.Game!;
        int builds = game.Builds;
        float OutlineLeft() => run.Debug.Lines.ToArray().Where(line => line.Look is { OnTop: true, Thickness: 2f, Channel: null } && line.From.Y == 0f && line.To.Y == 0f && line.From.X == line.To.X).Min(line => line.From.X);
        Assert.Equal([Vector3.Zero, Lid, Aside], Places(game.World));

        run.Input.MoveMouse(OnScreen(viewport.Pane, session, new Vector3(Grip, 0f, 0f)));
        run.Ticks(1);
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        run.Input.MoveMouse(OnScreen(viewport.Pane, session, new Vector3(Grip + 1f, 0f, 0f)));
        run.Ticks(2);

        // The lid counts its place from the crate, so the world takes it along with nothing of its own changed.
        Assert.Equal([new Vector3(1f, 0f, 0f), Lid, Aside], Places(game.World));
        Assert.All(Arrows(run), arrow => Assert.Equal(new Vector3(1f, 0f, 0f), arrow.From));
        Assert.Equal(0.5f, OutlineLeft(), 3);

        // Refused, it's back where its file has it, and that takes no new world either.
        run.Input.Release(MouseButton.Left);
        run.Ticks(2);
        Assert.Equal([Vector3.Zero, Lid, Aside], Places(game.World));
        Assert.All(Arrows(run), arrow => Assert.Equal(Vector3.Zero, arrow.From));
        Assert.Equal(builds, game.Builds);
    }

    [Fact]
    public void Is_drawn_while_the_handle_is_used_and_rests_again_after()
    {
        using var project = Project();
        var session = Open(project, "near");
        using var run = Editor.Start(session, commands: NotingRunner.Refusing("The file is locked."));
        var view = run.Game.Viewport;
        run.Ticks(LongEnough);
        AssertRests(run);

        // The mouse on the arrow lights it.
        run.Input.MoveMouse(OnScreen(view.Pane, session, new Vector3(Grip, 0f, 0f)));
        run.Ticks(2);
        Assert.True(view.WantsFrame);
        run.Ticks(LongEnough);
        AssertRests(run);

        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
        for (int i = 1; i <= LongEnough; i++)
        {
            int frames = view.Game!.Frames;
            run.Input.MoveMouse(OnScreen(view.Pane, session, new Vector3(Grip + i * 0.01f, 0f, 0f)));
            run.Ticks(1);
            Assert.True(i == 1 || view.Game.Frames == frames + 1, "Every tick that moves the entity should be drawn.");
        }

        // Held still, the picture has nothing new to show.
        run.Ticks(LongEnough);
        AssertRests(run);

        run.Input.Release(MouseButton.Left);
        run.Ticks(2);
        Assert.True(view.WantsFrame);
        run.Ticks(LongEnough);
        AssertRests(run);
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
