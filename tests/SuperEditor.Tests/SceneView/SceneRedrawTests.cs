using System.Numerics;
using Super;
using SuperEditor.Scenes;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

public class SceneRedrawTests
{
    private static readonly string[] Doors = ["door"];

    private static readonly SceneLook Look = new(
        new Camera(new Vector3(0f, 2f, 10f), Vector3.Zero),
        Distance: 10f,
        new Shadows(7.5f),
        Revision: 1,
        Placed: [],
        new HandleLook(400f, Lit: null),
        Selected: "door",
        Selection: Doors,
        Grid: true,
        SunShadows: true,
        ContactShadows: true,
        AmbientOcclusion: true,
        AntiAliasing: true);

    /// <summary>A look that differs from <see cref="Look"/> in one thing, by the name of what differs.</summary>
    public static TheoryData<string> Changes => [.. typeof(SceneLook).GetProperties().Select(property => property.Name)];

    private static SceneLook Changed(string what) => what switch
    {
        nameof(SceneLook.Camera) => Look with { Camera = Look.Camera with { FieldOfView = 1.2f } },
        nameof(SceneLook.Distance) => Look with { Distance = 11f },
        nameof(SceneLook.Shadows) => Look with { Shadows = new Shadows(8f) },
        nameof(SceneLook.Revision) => Look with { Revision = 2 },
        nameof(SceneLook.Placed) => Look with { Placed = new List<PlacedEntity>() },
        nameof(SceneLook.Handle) => Look with { Handle = new HandleLook(600f, Lit: null) },
        nameof(SceneLook.Selected) => Look with { Selected = null },
        nameof(SceneLook.RenderScale) => Look with { RenderScale = 0.75f },
        nameof(SceneLook.Selection) => Look with { Selection = ["door", "lever"] },
        nameof(SceneLook.Grid) => Look with { Grid = false },
        nameof(SceneLook.SunShadows) => Look with { SunShadows = false },
        nameof(SceneLook.ContactShadows) => Look with { ContactShadows = false },
        nameof(SceneLook.AmbientOcclusion) => Look with { AmbientOcclusion = false },
        nameof(SceneLook.AntiAliasing) => Look with { AntiAliasing = false },
        nameof(SceneLook.Mode) => Look with { Mode = DrawMode.Wireframe },
        nameof(SceneLook.Models) => Look with { Models = 1 },
        nameof(SceneLook.Shapes) => Look with { Shapes = new ShapesLook([], "door", (0, 1)) },
        _ => throw new ArgumentException($"Say here how a look with another {what} differs."),
    };

    /// <summary>Checks that a look wants to be drawn for exactly as many frames as it takes to settle.</summary>
    private static void AssertSettles(SceneRedraw redraw, SceneLook look)
    {
        for (int i = 0; i < SceneRedraw.SettleFrames; i++)
        {
            Assert.True(redraw.Wants(look));
            redraw.Drew(look);
        }

        Assert.False(redraw.Wants(look));
    }

    [Fact]
    public void Wants_a_frame_before_the_first_and_until_the_look_has_been_drawn_long_enough_to_settle()
    {
        var redraw = new SceneRedraw();

        AssertSettles(redraw, Look);

        Assert.Equal(SceneRedraw.SettleFrames, redraw.Frames);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void Wants_a_frame_when_any_part_of_the_look_changes_and_settles_again_from_there(string what)
    {
        var redraw = new SceneRedraw();
        AssertSettles(redraw, Look);

        AssertSettles(redraw, Changed(what));
    }

    [Fact]
    public void Settles_all_over_again_after_a_single_frame_of_another_look()
    {
        var redraw = new SceneRedraw();
        AssertSettles(redraw, Look);
        redraw.Drew(Changed(nameof(SceneLook.Selected)));

        // The picture shows the other look now, so going back to the first takes as long as any change.
        AssertSettles(redraw, Look);
    }
}
