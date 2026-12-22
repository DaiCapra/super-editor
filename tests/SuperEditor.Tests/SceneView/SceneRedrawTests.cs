using System.Numerics;
using Super;
using SuperEditor.SceneView;

namespace SuperEditor.Tests.SceneView;

public class SceneRedrawTests
{
    private static readonly SceneLook Look = new(
        new Camera(new Vector3(0f, 2f, 10f), Vector3.Zero),
        Distance: 10f,
        new Shadows(7.5f),
        Revision: 1,
        Builds: 1,
        Selected: "door",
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
        nameof(SceneLook.Builds) => Look with { Builds = 2 },
        nameof(SceneLook.Selected) => Look with { Selected = null },
        nameof(SceneLook.Grid) => Look with { Grid = false },
        nameof(SceneLook.SunShadows) => Look with { SunShadows = false },
        nameof(SceneLook.ContactShadows) => Look with { ContactShadows = false },
        nameof(SceneLook.AmbientOcclusion) => Look with { AmbientOcclusion = false },
        nameof(SceneLook.AntiAliasing) => Look with { AntiAliasing = false },
        _ => throw new ArgumentException($"Say here how a look with another {what} differs."),
    };

    private static void Draw(SceneRedraw redraw, SceneLook look, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            redraw.Drew(look);
        }
    }

    [Fact]
    public void Wants_a_frame_before_the_first_and_until_the_look_has_been_drawn_long_enough_to_settle()
    {
        var redraw = new SceneRedraw();
        Assert.True(redraw.Wants(Look));

        Draw(redraw, Look, SceneRedraw.SettleFrames - 1);
        Assert.True(redraw.Wants(Look));

        Draw(redraw, Look, 1);
        Assert.False(redraw.Wants(Look));
        Assert.Equal(SceneRedraw.SettleFrames, redraw.Frames);
    }

    [Theory]
    [MemberData(nameof(Changes))]
    public void Wants_a_frame_when_any_part_of_the_look_changes_and_settles_again_from_there(string what)
    {
        var changed = Changed(what);
        var redraw = new SceneRedraw();
        Draw(redraw, Look, SceneRedraw.SettleFrames);

        Assert.True(redraw.Wants(changed));

        Draw(redraw, changed, SceneRedraw.SettleFrames - 1);
        Assert.True(redraw.Wants(changed));
        Draw(redraw, changed, 1);
        Assert.False(redraw.Wants(changed));
    }

    [Fact]
    public void Settles_all_over_again_after_a_single_frame_of_another_look()
    {
        var redraw = new SceneRedraw();
        Draw(redraw, Look, SceneRedraw.SettleFrames - 1);
        Draw(redraw, Changed(nameof(SceneLook.Selected)), 1);

        // The picture shows the other look now, so going back to the first takes as long as any change.
        Assert.True(redraw.Wants(Look));
        Draw(redraw, Look, SceneRedraw.SettleFrames - 1);
        Assert.True(redraw.Wants(Look));
        Draw(redraw, Look, 1);
        Assert.False(redraw.Wants(Look));
    }
}
