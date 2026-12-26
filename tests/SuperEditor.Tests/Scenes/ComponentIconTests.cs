using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Scenes;
using static SuperEditor.Tests.Vectors;

namespace SuperEditor.Tests.Scenes;

/// <summary>Which entities show as an icon, where it is, and what a click and a box find of it.</summary>
public class ComponentIconTests
{
    private const string Yard = """
        {
          "entities": {
            "lamp": { "transform": { "position": [2, 0, 0], "rotation": [0, 90, 0], "scale": 4 }, "pointLight": { "position": [0, 0, 1], "range": 5 } },
            "post": { "transform": { "position": [0, 0, -5] }, "model": "models/post.glb", "pointLight": { "range": 5 } },
            "view": { "camera": { "position": [0, 6, 8], "target": [0, 0, 0] } },
            "day": { "sun": { "direction": [0, -1, 0] } },
            "odd": { "transform": {}, "wobble": {} },
            "start": { "transform": { "position": [-4, 0, 0] }, "team": 2, "spawnPoint": { "team": 1 } },
            "held": { "scene": "props/lamp", "transform": { "position": [0, 0, 9] } },
          },
        }
        """;

    private static readonly Vector2 Screen = new(800f, 600f);

    private static IReadOnlyDictionary<string, JsonElement> Components(params string[] names) =>
        names.ToDictionary(name => name, _ => JsonDocument.Parse("{}").RootElement);

    private static PlacedEntity Find(SceneSession session, string key) => ScenePlacement.Find(session.Placed, key)!;

    [Fact]
    public void Each_is_of_one_component_and_drawn_inside_its_square()
    {
        Assert.Distinct(ComponentIcons.All.Select(icon => icon.Component));
        Assert.All(ComponentIcons.All, icon =>
        {
            Assert.InRange(icon.Lines.Count, 3, 40);
            Assert.All(icon.Lines.SelectMany(line => new[] { line.From, line.To }), point =>
            {
                Assert.InRange(point.X, -1f, 1f);
                Assert.InRange(point.Y, -1f, 1f);
            });
        });
    }

    [Fact]
    public void An_entity_with_several_shows_the_most_telling()
    {
        Assert.Equal("pointLight", ComponentIcons.Of(Components("collider", "sound", "pointLight"), placed: true)?.Component);
        Assert.Equal("trigger", ComponentIcons.Of(Components("collider", "trigger"), placed: true)?.Component);
        Assert.Null(ComponentIcons.Of(Components("wobble"), placed: true));

        // Without a place of its own there's only one to show for a component that says where it is.
        Assert.Null(ComponentIcons.Of(Components("sound"), placed: false));
        Assert.Equal("camera", ComponentIcons.Of(Components("sound", "camera"), placed: false)?.Component);
    }

    [Fact]
    public void Shows_for_what_has_no_model_and_the_axes_where_no_icon_is_known()
    {
        using var project = TempProject.YardWithLamp(Yard);
        var session = project.Open();

        Assert.Equal(PlacedLook.Icon, Find(session, "lamp").Look);
        Assert.Equal(PlacedLook.Model, Find(session, "post").Look);
        Assert.Equal(PlacedLook.Icon, Find(session, "view").Look);
        Assert.Equal(PlacedLook.None, Find(session, "day").Look);
        Assert.Equal(PlacedLook.Marker, Find(session, "odd").Look);
        Assert.Equal("spawnPoint", Find(session, "start").Icon?.Component);
        Assert.Equal(PlacedLook.Icon, session.Placed.Single(placed => placed.Key.EndsWith("flame", StringComparison.Ordinal)).Look);
    }

    [Fact]
    public void Stands_where_the_component_says_it_is()
    {
        using var project = TempProject.YardWithLamp(Yard);
        var session = project.Open();

        AssertNear(new Vector3(6f, 0f, 0f), Find(session, "lamp").IconPlace, 1e-3f);
        AssertNear(new Vector3(0f, 6f, 8f), Find(session, "view").IconPlace);
        AssertNear(new Vector3(-4f, 0f, 0f), Find(session, "start").IconPlace);
    }

    [Theory]
    [InlineData(12f)]
    [InlineData(300f)]
    public void Is_hit_within_its_square_on_the_screen_from_any_distance(float distance)
    {
        using var project = TempProject.Yard("""{ "entities": { "start": { "transform": { "position": [-4, 0, 0] }, "spawnPoint": {} } } }""");
        var placed = project.Open().Placed;
        var camera = new Camera(new Vector3(-4f, 0f, distance), new Vector3(-4f, 0f, 0f), 1f);
        float half = ComponentIcon.Size / 2f;

        foreach (var (off, hits) in new[] { (Vector2.Zero, true), (new Vector2(half - 1f, 1f - half), true), (new Vector2(half + 1f, 0f), false) })
        {
            Assert.Equal(hits ? "start" : null, ScenePlacement.Pick(placed, camera, Screen, Screen / 2f + off));
            Assert.Equal(hits, ScenePlacement.Inside(placed, camera, Screen, Screen / 2f + off, Screen / 2f + off).Contains("start"));
        }

        AssertNear(new Vector3(-4f, 0f, 0f), ScenePlacement.Touched(placed, camera, Screen, Screen / 2f)!.Value);
    }

    [Fact]
    public void Is_hit_through_a_box_in_front_of_it_and_the_nearer_of_two_first()
    {
        using var project = TempProject.Yard("""
            {
              "entities": {
                "crate": { "transform": { "position": [0, 0, 5] }, "model": "models/crate.glb" },
                "far": { "transform": { "position": [0, 0.5, -5] }, "sound": {} },
                "near": { "transform": { "position": [0, 0.5, 0] }, "sound": {} },
              },
            }
            """);
        var placed = project.Open().Placed;
        var camera = new Camera(new Vector3(0f, 0.5f, 20f), new Vector3(0f, 0.5f, 0f), 1f);

        Assert.Equal("near", ScenePlacement.Pick(placed, camera, Screen, Screen / 2f));
        Assert.Equal("crate", ScenePlacement.Pick(placed, camera, Screen, Screen / 2f + new Vector2(14f, 0f)));
        Assert.Equal("crate", ScenePlacement.Pick(placed, camera.Ray(Screen / 2f, Screen)));
    }
}
