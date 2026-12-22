using System.Numerics;
using Super;
using SuperEditor.Scenes;
using Scene = SuperEditor.Scenes.Scene;

namespace SuperEditor.Tests.Scenes;

public class ScenePlacementTests
{
    private const string Torch = """
        {
          "entities": {
            "bracket": { "model": "models/torch.glb" },
            "flame": { "transform": { "position": [0, 0.5, 0] }, "model": "models/flame.glb" },
          },
        }
        """;

    private static Scene Read(string text)
    {
        var reading = SceneReader.Read(text);
        Assert.Empty(reading.Problems);
        return reading.Scene!;
    }

    private static void AssertNear(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"Expected {expected}, and got {actual}.");

    [Fact]
    public void Counts_a_child_from_its_parent_however_that_is_moved_turned_and_sized()
    {
        var scene = Read("""
            {
              "entities": {
                "cart": {
                  "transform": { "position": [10, 0, 0], "rotation": [0, 90, 0], "scale": 2 },
                  "children": {
                    "lamp": { "transform": { "position": [1, 0, 0] }, "model": "models/lamp.glb" },
                  },
                },
              },
            }
            """);

        var placed = ScenePlacement.Of(scene, "yard", _ => null);

        Assert.Equal(["cart", "cart/lamp"], placed.Select(entity => entity.Key));
        var lamp = placed[1];
        Assert.Equal("cart", lamp.Parent);
        Assert.Equal("cart/lamp", lamp.Owner);
        Assert.Equal("models/lamp.glb", lamp.Model);

        // One unit along the cart's x, which is twice as long and points along -z.
        AssertNear(new Vector3(10f, 0f, -2f), lamp.World.Translation);

        // Its box stands on its origin and is as big as the cart makes it.
        AssertNear(new Vector3(10f, 1f, -2f), Vector3.Transform(Vector3.Zero, lamp.Box!.Value));
        AssertNear(new Vector3(10f, 2f, -2f), Vector3.Transform(new Vector3(0f, 0.5f, 0f), lamp.Box!.Value));
    }

    [Fact]
    public void Shows_a_box_for_a_model_axes_for_a_place_without_one_and_nothing_for_what_has_no_place()
    {
        var scene = Read("""
            {
              "entities": {
                "door": { "model": "models/door.glb" },
                "spawn": { "transform": { "position": [0, 0, 3] } },
                "rules": { "music": {} },
              },
            }
            """);

        var placed = ScenePlacement.Of(scene, "crypt", _ => null);

        Assert.Equal([PlacedLook.Model, PlacedLook.Marker, PlacedLook.None], placed.Select(entity => entity.Look));
        Assert.NotNull(placed[0].Box);
        Assert.NotNull(placed[1].Box);
        Assert.Null(placed[2].Box);
    }

    [Fact]
    public void Lays_a_placed_scene_out_under_the_entity_that_places_it_and_a_click_on_any_of_it_picks_that_entity()
    {
        var scene = Read("""
            {
              "entities": {
                "torch-left": {
                  "scene": "props/torch",
                  "transform": { "position": [-2, 1, 0] },
                  "children": { "soot": { "transform": {} } },
                },
              },
            }
            """);
        var torch = Read(Torch);
        var missing = new List<Unplaced>();

        var placed = ScenePlacement.Of(scene, "crypt", name => name == "props/torch" ? torch : null, missing.Add);

        Assert.Empty(missing);
        Assert.Equal(["torch-left", "torch-left//bracket", "torch-left//flame", "torch-left/soot"], placed.Select(entity => entity.Key));
        Assert.Equal(PlacedLook.None, placed[0].Look);

        var flame = placed[2];
        Assert.Equal("torch-left", flame.Owner);
        Assert.Equal("torch-left", flame.Parent);
        Assert.Equal(PlacedLook.Model, flame.Look);
        AssertNear(new Vector3(-2f, 1.5f, 0f), flame.World.Translation);
        Assert.Equal("torch-left/soot", placed[3].Owner);
    }

    [Fact]
    public void Stops_at_a_scene_that_places_itself_through_another_and_says_so()
    {
        var crypt = Read("""{ "entities": { "side-room": { "scene": "room" } } }""");
        var room = Read("""{ "entities": { "way-back": { "scene": "crypt", "transform": {} } } }""");
        var asked = new List<string>();
        var unplaced = new List<Unplaced>();

        var placed = ScenePlacement.Of(
            crypt,
            "crypt",
            name =>
            {
                asked.Add(name);
                return name == "room" ? room : crypt;
            },
            unplaced.Add);

        Assert.Equal(["room"], asked);
        Assert.Equal(["side-room", "side-room//way-back"], placed.Select(entity => entity.Key));
        Assert.Equal(PlacedLook.Missing, placed[1].Look);
        var loop = Assert.Single(unplaced);
        Assert.True(loop.Loops);
        Assert.Equal("side-room//way-back", loop.Key);
    }

    [Fact]
    public void Shows_a_placed_scene_that_is_not_there_as_missing()
    {
        var scene = Read("""{ "entities": { "ghost": { "scene": "props/ghost", "transform": {} } } }""");
        var unplaced = new List<Unplaced>();

        var placed = ScenePlacement.Of(scene, "crypt", _ => null, unplaced.Add);

        Assert.Equal(PlacedLook.Missing, Assert.Single(placed).Look);
        Assert.False(Assert.Single(unplaced).Loops);
    }

    [Fact]
    public void Picks_the_nearest_thing_a_ray_goes_through()
    {
        var scene = Read("""
            {
              "entities": {
                "near": { "transform": { "position": [0, 0, 0] }, "model": "models/crate.glb" },
                "behind": { "transform": { "position": [0, 0, -5] }, "model": "models/crate.glb" },
                "aside": { "transform": { "position": [3, 0, 0] }, "model": "models/crate.glb" },
              },
            }
            """);
        var placed = ScenePlacement.Of(scene, "yard", _ => null);

        Assert.Equal("near", ScenePlacement.Pick(placed, new Ray(new Vector3(0f, 0.5f, 10f), -Vector3.UnitZ)));
        Assert.Equal("behind", ScenePlacement.Pick(placed, new Ray(new Vector3(0f, 0.5f, -10f), Vector3.UnitZ)));
        Assert.Equal("aside", ScenePlacement.Pick(placed, new Ray(new Vector3(3f, 0.5f, 10f), -Vector3.UnitZ)));
        Assert.Null(ScenePlacement.Pick(placed, new Ray(new Vector3(-3f, 0.5f, 10f), -Vector3.UnitZ)));
        Assert.Null(ScenePlacement.Pick(placed, new Ray(new Vector3(0f, 0.5f, 10f), Vector3.UnitZ)));
    }

    [Fact]
    public void Hits_a_box_that_is_turned_and_stretched_where_it_really_is()
    {
        // A plank eight long and a quarter thick, turned a quarter round y so it lies along z.
        var plank = new Transform(new Vector3(0f, 0f, 0f), Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2f), new Vector3(8f, 1f, 0.25f)).Matrix;

        Assert.Equal(9.875f, ScenePlacement.Hit(plank, new Ray(new Vector3(10f, 0f, 3.5f), -Vector3.UnitX))!.Value, 3);
        Assert.Null(ScenePlacement.Hit(plank, new Ray(new Vector3(10f, 0f, 4.5f), -Vector3.UnitX)));
        Assert.Null(ScenePlacement.Hit(plank, new Ray(new Vector3(3.5f, 0f, 10f), -Vector3.UnitZ)));

        // From inside it's hit at once, and a longer direction counts the way in its own lengths.
        Assert.Equal(0f, ScenePlacement.Hit(plank, new Ray(Vector3.Zero, Vector3.UnitX))!.Value);
        Assert.Equal(4.9375f, ScenePlacement.Hit(plank, new Ray(new Vector3(10f, 0f, 3.5f), -2f * Vector3.UnitX))!.Value, 3);
    }

    [Fact]
    public void Bounds_what_it_is_asked_about_and_nothing_when_none_of_it_shows()
    {
        var scene = Read("""
            {
              "entities": {
                "left": { "transform": { "position": [-4, 0, 0] }, "model": "models/crate.glb" },
                "right": { "transform": { "position": [4, 0, 0] }, "model": "models/crate.glb" },
                "rules": {},
              },
            }
            """);
        var placed = ScenePlacement.Of(scene, "yard", _ => null);

        var all = ScenePlacement.Bounds(placed, _ => true)!.Value;
        AssertNear(new Vector3(0f, 0.5f, 0f), all.Center);
        Assert.Equal(Vector3.Distance(new Vector3(-4.5f, 0f, -0.5f), new Vector3(4.5f, 1f, 0.5f)) / 2f, all.Radius, 3);

        AssertNear(new Vector3(4f, 0.5f, 0f), ScenePlacement.Bounds(placed, entity => entity.Owner == "right")!.Value.Center);
        Assert.Null(ScenePlacement.Bounds(placed, entity => entity.Owner == "rules"));
    }
}
