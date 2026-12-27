using System.Numerics;
using Super;
using SuperEditor.SceneView;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.SceneView;

/// <summary>What shows where a scene's cameras look, and giving one the view the scene view has.</summary>
public class CameraAimTests
{
    private const string Yard = """
        {
          "entities": {
            "eye": { "transform": { "position": [2, 1, 0] }, "camera": { "position": [0, 0, 0], "target": [0, 0, -5] } },
            "blind": { "transform": { "position": [-2, 1, 0] }, "camera": { "position": [0, 0, 0], "target": [0, 0, 0] } },
            "door": { "transform": {} },
          },
        }
        """;

    private static readonly DebugLook Small = new(Thickness: 1.2f);

    private static DebugLine[] Drawn(SceneViewHost<BareView> host) => [.. host.Run.Debug.Lines.ToArray().Where(line => line.Look == Small)];

    [Fact]
    public void Every_camera_shows_the_way_it_looks_until_it_is_selected_and_shows_all_it_sees()
    {
        using var host = StartBareYard();
        Assert.Contains(Drawn(host), line => Near(line.From, new Vector3(2f, 1f, 0f)) && Near(line.To, new Vector3(2f, 1f, -0.8f)));

        host.Session.Select("eye");
        host.Run.Ticks(1);

        Assert.Empty(Drawn(host));
        Assert.Contains(host.Run.Debug.Lines.ToArray(), line => Near(line.From, new Vector3(2f, 1f, 0f)) && Near(line.To, new Vector3(2f, 1f, -5f)));

        static bool Near(Vector3 one, Vector3 other) => Vector3.Distance(one, other) < 1e-3f;
    }

    [Theory]
    [InlineData("eye")]
    [InlineData("blind")]
    public void Ctrl_Shift_F_gives_the_selected_camera_the_view_and_leaves_the_scene_views_own(string selected)
    {
        using var host = SceneViewHost.StartEditor(selected, yard: Yard);
        host.Camera.Place(new Vector3(4f, 5f, 6f), new Vector3(0f, 1f, 0f));
        var view = host.Camera.Current;

        AlignCamera(host);

        var seen = SeenBy(host, selected);
        AssertNear(view.Position, seen.Position, 5e-3f);
        AssertNear(Vector3.Normalize(view.Target - view.Position), Vector3.Normalize(seen.Target - seen.Position), 2e-3f);
        Assert.Equal(view, host.Camera.Current);
    }

    [Fact]
    public void A_view_with_no_perspective_puts_it_where_as_much_would_show()
    {
        using var host = SceneViewHost.StartEditor("eye", yard: Yard);
        host.Camera.LookAt(Vector3.Zero, 10f);
        host.Camera.LookFrom(CameraView.Top);

        AlignCamera(host);

        AssertNear(new Vector3(0f, 10f, 0f), SeenBy(host, "eye").Position, 5e-3f);
        Assert.Equal(CameraView.Top, host.Camera.View);
    }

    [Fact]
    public void The_menu_has_it_only_for_an_entity_with_a_camera()
    {
        using var host = SceneViewHost.StartEditor("door", yard: Yard);
        Assert.False(CameraAim.CanAim(host.Session));
        host.Session.Select("eye");
        Assert.True(CameraAim.CanAim(host.Session));
        host.Camera.Place(new Vector3(0f, 3f, 9f), new Vector3(0f, 3f, 0f));

        host.Run.Click("scene-tool:view");
        host.Run.PickItem("Align camera with view");
        host.Run.Ticks(2);

        AssertNear(new Vector3(0f, 3f, 9f), SeenBy(host, "eye").Position, 5e-3f);
    }

    private static SceneViewHost<BareView> StartBareYard() => SceneViewHost.StartBare(yard: Yard);

    private static Camera SeenBy(SceneViewHost<EditorGame> host, string path)
    {
        var session = host.Project.Open();
        Assert.Null(StartView.Apply(session, view: null, camera: path));
        return session.Camera.Current;
    }

    private static void AlignCamera(SceneViewHost<EditorGame> host)
    {
        host.Run.Input.Hold(Key.LeftShift);
        host.Run.PressWith(Key.LeftControl, Key.F);
        host.Run.Input.Release(Key.LeftShift);
        host.Run.Ticks(1);
    }
}
