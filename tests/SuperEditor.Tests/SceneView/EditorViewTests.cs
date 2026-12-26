using System.Numerics;
using Super;
using SuperEditor.Commands;
using SuperEditor.SceneView;
using SuperEditor.Tests.Commands;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>
/// What an open editor shows, by its commands, by the number pad and as it's started.
/// </summary>
public class EditorViewTests
{
    private const string Yard = """
        {
          "entities": {
            "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
            "aside": { "transform": { "position": [30, 0, 0] }, "model": "models/crate.glb", "children": { "note": { "text": "Fragile" } } },
            "eyes": {
              "transform": { "position": [0, 0, 5] },
              "children": { "view": { "transform": {}, "camera": { "position": [0, 2, 0], "target": [0, 0, -5], "fieldOfView": 30 } } },
            },
            "blind": { "camera": {} },
            "rules": { "music": {} },
          },
        }
        """;

    private static EditorCommands Commands(SceneSession session) => new(session, view: new EditorView(session));

    [Fact]
    public void Selects_one_or_several_and_the_last_is_the_one_picked_last()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open();
        var commands = Commands(session);

        commands.Does("select yard aside/note");
        Assert.Equal(["aside/note"], session.Selection);

        commands.Does("""select yard ["near", "rules"]""");
        Assert.Equal(["near", "rules"], session.Selection);
        Assert.Equal("rules", session.Selected);
    }

    [Fact]
    public void Opens_the_scene_that_is_named_when_another_one_is_open()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open("near");

        Commands(session).Does("select props/torch flame");

        Assert.Equal(("props/torch", "flame"), (session.Name, session.Selected));
    }

    [Fact]
    public void Refuses_what_is_not_there_and_leaves_what_shows()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open("near");
        var commands = Commands(session);
        var before = session.Camera.Current;

        Assert.Contains("has no entity ghost", commands.Refuses("""select yard ["aside", "ghost"]"""));
        commands.Refuses("select nowhere near");
        Assert.Contains("has no place in the world", commands.Refuses("camera frame yard rules"));
        Assert.Equal("There's no view up. The views are perspective, top, front, right, left, back, bottom.", commands.Refuses("camera view up"));
        Assert.StartsWith("1,2 isn't a point.", commands.Refuses("camera place 1,2 0,0,0"));
        Assert.StartsWith("a,b,c isn't a point.", commands.Refuses("camera place 0,0,0 a,b,c"));
        commands.Refuses("camera place 1,2,3 1,2,3");
        commands.Refuses("camera place 1,2,3");

        Assert.Equal("near", session.Selected);
        Assert.Equal(before, session.Camera.Current);
    }

    [Fact]
    public void Aims_the_camera_and_leaves_the_selection()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open("near");
        var commands = Commands(session);

        commands.Does("camera frame yard aside");
        Assert.InRange(session.Camera.Pivot.X, 29f, 31f);
        float close = session.Camera.Distance;
        commands.Does("""camera frame yard ["near", "aside"]""");
        Assert.True(session.Camera.Distance > 3f * close);

        commands.Does("camera view top");
        Assert.Equal(CameraView.Top, session.Camera.View);

        commands.Does("camera place 0,6,8 0,1,0");
        AssertNear(new Vector3(0f, 6f, 8f), session.Camera.Position);
        AssertNear(new Vector3(0f, 1f, 0f), session.Camera.Pivot);
        Assert.Equal(CameraView.Perspective, session.Camera.View);
        commands.Does("camera place [1.5,-2,3] [0,0,0]");
        AssertNear(new Vector3(1.5f, -2f, 3f), session.Camera.Position);

        Assert.Equal("near", session.Selected);
    }

    [Fact]
    public void Works_in_the_open_editor_with_nothing_in_the_history()
    {
        using var host = SceneViewHost.StartEditor(yard: Yard);
        var commands = host.Game.Commands;

        commands.Does("select yard aside");
        commands.Does("camera view front");
        host.Run.Ticks(2);

        Assert.Equal(("aside", CameraView.Front), (host.Session.Selected, host.Camera.View));
        Assert.StartsWith("There's no command", commands.Refuses("undo"));
    }

    [Theory]
    [InlineData(Key.KeyPad7, false, CameraView.Top)]
    [InlineData(Key.KeyPad7, true, CameraView.Bottom)]
    [InlineData(Key.KeyPad1, false, CameraView.Front)]
    [InlineData(Key.KeyPad1, true, CameraView.Back)]
    [InlineData(Key.KeyPad3, false, CameraView.Right)]
    [InlineData(Key.KeyPad3, true, CameraView.Left)]
    public void The_number_pad_looks_from_a_side_and_back(Key key, bool control, CameraView view)
    {
        using var host = SceneViewHost.StartEditor("near", yard: Yard);

        if (control)
        {
            host.PressWithControl(key);
        }
        else
        {
            host.Press(key);
        }

        Assert.Equal(view, host.Camera.View);

        host.Press(Key.KeyPad5);
        Assert.Equal(CameraView.Perspective, host.Camera.View);
        Assert.Equal("near", host.Session.Selected);
    }

    [Theory]
    [InlineData(CameraView.Top)]
    [InlineData(CameraView.Front)]
    public void The_mouse_picks_boxes_and_moves_things_in_a_view_from_a_side(CameraView view)
    {
        using var host = SceneViewHost.StartBare(yard: SceneViewHost.Yard);
        host.Camera.LookAt(new Vector3(0f, 0.5f, 0f), 10f);
        host.Camera.LookFrom(view);
        host.Run.Ticks(1);

        host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal("aside", host.Session.Selected);

        host.HoldAt(new Vector3(3.8f, 0f, 0f));
        host.MoveTo(new Vector3(5.05f, 0f, 0f));
        host.LetGo();
        Assert.Equal(["scene set yard aside transform.position [4.25, 0, 0]"], host.Commands.Lines);

        // Round the first crate and the bare place beside it, and not the other crate.
        host.Run.Drag(host.OnScreen(new Vector3(-4.5f, 2.5f, -2.5f)), host.OnScreen(new Vector3(1.5f, -1.5f, 1.5f)) - host.OnScreen(new Vector3(-4.5f, 2.5f, -2.5f)));
        Assert.Equal(["near", "spot"], host.Session.Selection.Order());
        Assert.Equal(view, host.Camera.View);
    }

    [Fact]
    public void Starts_seen_through_a_camera_of_the_scene_where_its_entity_stands()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open();

        Assert.Null(StartView.Apply(session, view: null, "eyes/view"));

        Assert.Equal(new Camera(new Vector3(0f, 2f, 5f), Vector3.Zero, float.DegreesToRadians(30f)), session.Camera.Current);
    }

    [Fact]
    public void Starts_with_all_of_the_scene_in_a_view_from_a_side()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open();

        Assert.Null(StartView.Apply(session, "top", camera: null));

        Assert.Equal(CameraView.Top, session.Camera.View);
        Assert.InRange(session.Camera.Pivot.X, 14f, 16f);
        Assert.True(session.Camera.Distance > 15f);
        Assert.Null(StartView.Apply(session, view: null, camera: null));
    }

    [Fact]
    public void Says_what_is_wrong_with_how_it_is_started()
    {
        using var project = TempProject.Yard(Yard);
        var session = project.Open();

        Assert.Equal("There's no view up. The views are perspective, top, front, right, left, back, bottom.", StartView.Apply(session, "up", null));
        Assert.Equal("The scene yard has no entity ghost. Its cameras are eyes/view, blind.", StartView.Apply(session, null, "ghost"));
        Assert.Equal("near has no camera. Its cameras are eyes/view, blind.", StartView.Apply(session, null, "near"));
        Assert.Equal("The camera of blind doesn't say where it is and what it looks at.", StartView.Apply(session, null, "blind"));
    }
}
