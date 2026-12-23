using System.Numerics;
using Super;
using Super.Testing;
using SuperEditor.SceneView;
using static SuperEditor.Tests.RunHelp;
using static SuperEditor.Tests.SceneView.SceneViewHelp;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>Moving an entity with the mouse in the editor: what shows, what's sent, and what's in the file meanwhile.</summary>
public class MoveHandleDragTests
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

    private const string Torch = """{ "entities": { "flame": { "transform": { "position": [1, 0, 0] }, "model": "models/flame.glb" } } }""";

    /// <summary>How far along an arrow the tests take hold of it, in units, which is well on it from where the camera is.</summary>
    private const float Grip = 0.8f;

    private static TempProject Project() => TempProject.With(("yard", Yard), ("props/torch", Torch));

    private static Vector3 PlaceOf(SceneSession session, string key) =>
        Assert.Single(session.Placed, placed => placed.Key == key).World.Translation;

    private static void AssertAt(Vector3 expected, Vector3 actual) => AssertNear(expected, actual, within: 2e-3f);

    /// <summary>Presses the left button at a point of the world and holds it.</summary>
    private static void PressAt(HeadlessRun<EditorGame> run, SceneSession session, Vector3 point)
    {
        run.Input.MoveMouse(OnScreen(run, session, point));
        run.Ticks(1);
        run.Input.Hold(MouseButton.Left);
        run.Ticks(1);
    }

    private static void MoveTo(HeadlessRun<EditorGame> run, SceneSession session, Vector3 point)
    {
        run.Input.MoveMouse(OnScreen(run, session, point));
        run.Ticks(1);
    }

    private static void LetGo(HeadlessRun<EditorGame> run)
    {
        run.Input.Release(MouseButton.Left);
        run.Ticks(1);
    }

    [Fact]
    public void Shows_the_entity_where_it_is_dragged_and_sends_one_command_when_it_is_let_go()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);
        byte[] file = File.ReadAllBytes(project.FileOf("yard"));

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 0.5f, 0f, 0f));
        AssertAt(new Vector3(0.5f, 0f, 0f), PlaceOf(session, "near"));

        // The entity keeps to the arrow's line, also while the mouse strays off it.
        MoveTo(run, session, new Vector3(Grip + 1f, -1f, 0f));
        var strayed = PlaceOf(session, "near");
        Assert.InRange(strayed.X, 0.9f, 1.1f);
        Assert.Equal((0f, 0f), (strayed.Y, strayed.Z));
        MoveTo(run, session, new Vector3(Grip + 1.25f, 0f, 0f));
        AssertAt(new Vector3(1.25f, 0f, 0f), PlaceOf(session, "near"));
        Assert.Equal(new TriedPosition("near", new Vector3(1.25f, 0f, 0f)), session.Tried);
        Assert.Empty(commands.Lines);
        Assert.Equal(file, File.ReadAllBytes(project.FileOf("yard")));

        LetGo(run);
        Assert.Equal(["scene set yard near transform.position [1.25, 0, 0]"], commands.Lines);

        // These commands do nothing, so what shows is what the file still has.
        Assert.Null(session.Tried);
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        Assert.Equal("near", session.Selected);

        run.Ticks(5);
        Assert.Single(commands.Lines);
    }

    [Fact]
    public void Moves_up_along_the_green_arrow_and_rounds_to_a_thousandth()
    {
        using var project = Project();
        var session = Open(project, "aside");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(3f, Grip, 0f));
        MoveTo(run, session, new Vector3(3f, Grip + 1.23456f, 0f));
        LetGo(run);

        Assert.Equal(["scene set yard aside transform.position [3, 1.235, 0]"], commands.Lines);
    }

    [Fact]
    public void Leaves_the_two_numbers_it_is_not_dragged_along_as_the_file_has_them()
    {
        using var project = Project();
        project.Write("yard", Yard.Replace("\"position\": [0, 0, 0]", "\"position\": [0, 0.12345, -0.00025]"));
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0.12345f, -0.00025f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0.12345f, -0.00025f));
        LetGo(run);

        Assert.Equal(["scene set yard near transform.position [1, 0.12345, -0.00025]"], commands.Lines);
    }

    [Fact]
    public void Counts_the_position_from_a_parent_that_is_moved_and_turned()
    {
        using var project = Project();
        var session = Open(project, "cart/lamp");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);
        AssertAt(new Vector3(-3f, 0.5f, -1f), PlaceOf(session, "cart/lamp"));

        // The cart is turned a quarter to the left, so the lamp's z runs along the world's x, and it's twice its size.
        PressAt(run, session, new Vector3(-3f + Grip, 0.5f, -1f));
        MoveTo(run, session, new Vector3(-2f + Grip, 0.5f, -1f));
        AssertAt(new Vector3(-2f, 0.5f, -1f), PlaceOf(session, "cart/lamp"));
        LetGo(run);

        Assert.Equal(["scene set yard cart/lamp transform.position [0.5, 0.25, 0.5]"], commands.Lines);
    }

    [Fact]
    public void Takes_everything_under_the_entity_along()
    {
        using var project = Project();
        var session = Open(project, "cart");
        using var run = Editor.Start(session, commands: new NotingRunner());

        PressAt(run, session, new Vector3(-3f + Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(-2f + Grip, 0f, 0f));
        AssertAt(new Vector3(-2f, 0f, 0f), PlaceOf(session, "cart"));
        AssertAt(new Vector3(-2f, 0.5f, -1f), PlaceOf(session, "cart/lamp"));
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        LetGo(run);

        session.Select("torch");
        PressAt(run, session, new Vector3(Grip, 3f, 0f));
        MoveTo(run, session, new Vector3(Grip - 2f, 3f, 0f));
        AssertAt(new Vector3(-2f, 3f, 0f), PlaceOf(session, "torch"));
        AssertAt(new Vector3(-1f, 3f, 0f), PlaceOf(session, "torch//flame"));
    }

    [Fact]
    public void Gives_a_drag_up_with_escape()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        Assert.True(run.Game.Viewport.Moving);
        run.Input.Press(Key.Escape);
        run.Ticks(1);

        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        Assert.Null(session.Tried);
        Assert.True(run.Game.Viewport.Moving, "The tick of the Escape should still be the drag's, so nothing else acts on the key.");

        // The button is still down, and nothing is held by it any more.
        MoveTo(run, session, new Vector3(Grip + 2f, 0f, 0f));
        Assert.False(run.Game.Viewport.Moving);
        LetGo(run);
        run.Ticks(2);
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Gives_a_drag_up_when_the_settings_window_opens_over_it()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        run.Game.SettingsWindow.Show();
        run.Ticks(1);

        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        run.Game.SettingsWindow.Close();
        MoveTo(run, session, new Vector3(Grip + 2f, 0f, 0f));
        LetGo(run);
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        Assert.Empty(commands.Lines);
        Assert.Equal("near", session.Selected);
    }

    [Fact]
    public void Sends_nothing_for_an_arrow_that_is_pressed_and_let_go_and_keeps_the_selection()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        // Nothing is behind the end of the arrow, so a click there would let the selection go.
        ClickAt(run, OnScreen(run, session, new Vector3(Grip, 0f, 0f)));
        Assert.Equal("near", session.Selected);

        // Nor is anything sent for one that's taken away and back.
        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip, 0f, 0f));
        LetGo(run);

        Assert.Empty(commands.Lines);
        Assert.Null(session.Tried);
        Assert.Equal("near", session.Selected);
    }

    [Fact]
    public void Picks_with_a_click_beside_the_handle()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        // A little under the arrow there's nothing, and further along there's the other crate.
        ClickAt(run, OnScreen(run, session, new Vector3(Grip, 0f, 0f)) + new Vector2(0f, MoveHandle.Reach + 2f));
        Assert.Null(session.Selected);

        session.Select("near");
        ClickAt(run, OnScreen(run, session, new Vector3(3f, 0.5f, 0f)));
        Assert.Equal("aside", session.Selected);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Turns_and_zooms_the_camera_from_on_top_of_an_arrow()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);
        var arrow = OnScreen(run, session, new Vector3(Grip, 0f, 0f));

        run.Input.MoveMouse(arrow);
        run.Ticks(1);
        run.Input.Scroll(1f);
        run.Ticks(1);
        Assert.Equal(8.5f, session.Camera.Distance, 3);

        run.Input.Hold(MouseButton.Right);
        run.Ticks(1);
        run.Input.MoveMouse(arrow + new Vector2(40f, 0f));
        run.Ticks(1);
        run.Input.Release(MouseButton.Right);
        run.Ticks(1);
        Assert.Equal(-0.2f, session.Camera.Yaw, 3);

        var pivot = session.Camera.Pivot;
        run.Input.MoveMouse(OnScreen(run, session, new Vector3(Grip, 0f, 0f)));
        run.Ticks(1);
        run.Input.Hold(MouseButton.Middle);
        run.Ticks(1);
        run.Input.MoveMouse(arrow + new Vector2(80f, 0f));
        run.Ticks(1);
        run.Input.Release(MouseButton.Middle);
        run.Ticks(1);
        Assert.NotEqual(pivot, session.Camera.Pivot);

        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        Assert.Empty(commands.Lines);
    }

    [Theory]
    [InlineData("aside/note", 3f, 0f)]
    [InlineData("torch//flame", 1f, 3f)]
    public void Has_no_handle_for_an_entity_without_a_transform_or_one_inside_a_placed_scene(string path, float x, float y)
    {
        using var project = Project();
        var session = Open(project, path);
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        // Where its x arrow would be, beside the box that shows there.
        PressAt(run, session, new Vector3(x + Grip, y, 0f));
        MoveTo(run, session, new Vector3(x + Grip + 1f, y, 0f));

        Assert.Null(session.Tried);
        LetGo(run);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Puts_the_entity_back_when_the_command_is_refused()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = NotingRunner.Refusing("The file is locked.");
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        LetGo(run);

        Assert.Single(commands.Lines);
        Assert.Null(session.Tried);
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
    }

    [Fact]
    public void Moves_in_quarters_of_a_unit_while_ctrl_is_held()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        run.Input.Hold(Key.LeftControl);
        MoveTo(run, session, new Vector3(Grip + 0.1f, 0f, 0f));
        AssertAt(Vector3.Zero, PlaceOf(session, "near"));
        MoveTo(run, session, new Vector3(Grip + 0.66f, 0f, 0f));
        AssertAt(new Vector3(0.75f, 0f, 0f), PlaceOf(session, "near"));

        run.Input.Release(Key.LeftControl);
        run.Ticks(1);
        AssertAt(new Vector3(0.66f, 0f, 0f), PlaceOf(session, "near"));
        run.Input.Hold(Key.LeftControl);
        LetGo(run);

        Assert.Equal(["scene set yard near transform.position [0.75, 0, 0]"], commands.Lines);
    }

    [Fact]
    public void Stays_in_sight_when_it_is_dragged_past_the_horizon_and_comes_back_from_there()
    {
        using var project = Project();
        var session = Open(project, "near");
        session.Camera.Pitch = 0.3f;
        using var run = Editor.Start(session, commands: new NotingRunner());
        var view = run.FrameOf("scene-view");

        // Up the screen is away from the camera, to where the blue arrow's axis runs out at the horizon and beyond.
        PressAt(run, session, new Vector3(0f, 0f, Grip));
        MoveTo(run, session, new Vector3(0f, 0f, Grip - 5f));
        AssertAt(new Vector3(0f, 0f, -5f), PlaceOf(session, "near"));
        for (float y = OnScreen(run, session, new Vector3(0f, 0f, -5f)).Y; y > view.Y; y -= 3f)
        {
            run.Input.MoveMouse(new Vector2(view.X + view.Width / 2f, y));
            run.Ticks(1);
            Assert.InRange(PlaceOf(session, "near").Z, -10f / MoveHandle.EndOn, -5f + Grip);
        }

        MoveTo(run, session, new Vector3(0f, 0f, Grip - 2f));
        AssertAt(new Vector3(0f, 0f, -2f), PlaceOf(session, "near"));
    }

    [Fact]
    public void Goes_on_when_the_files_are_read_again_in_the_middle_and_ends_when_the_entity_is_gone()
    {
        using var project = Project();
        var session = Open(project, "near");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        project.Write("yard", Yard.Replace("[3, 0, 0]", "[5, 0, 0]"));
        run.Ticks(20);
        AssertAt(new Vector3(5f, 0f, 0f), PlaceOf(session, "aside"));
        AssertAt(new Vector3(1f, 0f, 0f), PlaceOf(session, "near"));

        project.Write("yard", Yard.Replace("\"near\"", "\"far\""));
        run.Ticks(20);
        Assert.Null(session.Tried);
        AssertAt(Vector3.Zero, PlaceOf(session, "far"));
        LetGo(run);
        Assert.Empty(commands.Lines);
    }

    [Fact]
    public void Writes_a_name_with_a_space_in_quotes()
    {
        using var project = new TempProject();
        project.Write("yard", Yard.Replace("\"near\"", "\"near crate\""));
        project.Write("props/torch", Torch);
        var session = Open(project, "near crate");
        var commands = new NotingRunner();
        using var run = Editor.Start(session, commands: commands);

        PressAt(run, session, new Vector3(Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(Grip + 1f, 0f, 0f));
        LetGo(run);

        Assert.Equal(["scene set yard \"near crate\" transform.position [1, 0, 0]"], commands.Lines);
    }

    /// <summary>With the editor's real commands: the file has the new position and nothing else new, and undo takes it back.</summary>
    [Fact]
    public void Writes_the_new_position_to_the_file_and_undo_takes_it_back()
    {
        using var project = Project();
        var session = Open(project, "aside");
        using var run = Editor.Start(session);

        PressAt(run, session, new Vector3(3f + Grip, 0f, 0f));
        MoveTo(run, session, new Vector3(1.5f + Grip, 0f, 0f));
        AssertAt(new Vector3(1.5f, 0f, 0f), PlaceOf(session, "aside"));
        Assert.Equal(Yard, File.ReadAllText(project.FileOf("yard")));
        LetGo(run);

        Assert.True(run.Game.Commands.Last is { Ok: true }, run.Game.Commands.Last?.Text);
        Assert.Equal(Yard.Replace("\"position\": [3, 0, 0],", "\"position\": [1.5, 0, 0],"), File.ReadAllText(project.FileOf("yard")));
        Assert.Null(session.Tried);
        AssertAt(new Vector3(1.5f, 0f, 0f), PlaceOf(session, "aside"));

        var undone = run.Game.Commands.Run("undo");
        Assert.True(undone.Ok, undone.Text);
        Assert.Equal(Yard, File.ReadAllText(project.FileOf("yard")));
        AssertAt(new Vector3(3f, 0f, 0f), PlaceOf(session, "aside"));
    }
}
