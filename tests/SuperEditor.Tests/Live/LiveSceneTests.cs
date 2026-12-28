using System.Numerics;
using SuperEditor.Live;
using SuperEditor.Scenes;
using SuperEditor.Tests.Speed;
using Xunit.Abstractions;

namespace SuperEditor.Tests.Live;

public class LiveSceneTests(ITestOutputHelper output)
{
    private readonly LiveWorld _world = new();
    private long _tick;

    /// <summary>Has the game tell this, as of its next tick.</summary>
    private LiveScene Tell(LiveScene scene, params string[] lines)
    {
        foreach (string line in lines.Append($"tick {++_tick}"))
        {
            _world.Read(line);
        }

        scene.Update();
        return scene;
    }

    private LiveScene Told(params string[] lines) => Tell(new LiveScene(_world), lines);

    private static string At(string id, string position) => $$"""set {{id}} transform {"position":{{position}},"rotation":[0,0,0],"scale":1}""";

    private static string Under(string id, string parent) => $$"""set {{id}} parent {"value":"{{parent}}"}""";

    private static Vector3 PlaceOf(LiveScene scene, string id) => scene.Find(id)!.World.Translation;

    [Fact]
    public void Shows_what_the_game_has_as_a_scene_file_with_the_same_would()
    {
        var scene = Told(
            "spawn #1.0 yard door",
            """set #1.0 transform {"position":[1,2,3],"rotation":[0,90,0],"scale":2}""",
            """set #1.0 model {"value":"models/door.glb","color":[1,0.5,0],"opacity":0.5}""",
            "spawn #2.0 yard door/handle",
            """set #2.0 transform {"position":[0,0,1],"rotation":[0,0,0],"scale":[1,2,3]}""",
            """set #2.0 model {"value":"sphere"}""",
            Under("#2.0", "#1.0"),
            "spawn #3.0",
            """set #3.0 health {"amount":4}""");

        Assert.Equal(["#1.0", "#2.0", "#3.0"], scene.Placed.Select(placed => placed.Key).Order());
        Assert.All(scene.Placed, placed => Assert.Equal(placed.Key, placed.Owner));
        var door = scene.Find("#1.0")!;
        Assert.Equal((PlacedLook.Model, "models/door.glb", null), (door.Look, door.Model, door.Parent));
        Assert.Equal((new Vector3(1f, 0.5f, 0f), 0.5f), (door.Dress.Color, door.Dress.Opacity));
        Assert.Equal(new TransformValues(new Vector3(1f, 2f, 3f), new Vector3(0f, 90f, 0f), new Vector3(2f)), scene.ValuesOf("#1.0"));
        var handle = scene.Find("#2.0")!;
        Assert.Equal(("#1.0", ModelBox.OfShape("sphere")), (handle.Parent, handle.Size));
        Assert.Equal(new Vector3(1f, 2f, 3f), handle.Local.Scale);

        // One along the door's own z is two along the world's x, as the door is turned and twice its size.
        Vectors.AssertNear(new Vector3(3f, 2f, 3f), handle.World.Translation);
        Assert.Equal(PlacedLook.None, scene.Find("#3.0")!.Look);
        Assert.Null(scene.ValuesOf("#3.0"));
    }

    [Fact]
    public void Gives_a_new_list_only_when_something_shows_differently_and_says_when_that_is_more_than_a_move()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[0,0,0]"), "spawn #2.0", At("#2.0", "[1,0,0]"), Under("#2.0", "#1.0"), "spawn #3.0", At("#3.0", "[5,0,0]"));
        var placed = scene.Placed;
        int shape = scene.Shape;

        Tell(scene, """set #1.0 health {"amount":3}""");
        Tell(scene, At("#1.0", "[0, 0, 0]"));
        Assert.Same(placed, scene.Placed);

        Tell(scene, At("#1.0", "[0,4,0]"));
        Assert.NotSame(placed, scene.Placed);
        Assert.Equal(shape, scene.Shape);
        Assert.Equal(placed.Select(one => one.Key), scene.Placed.Select(one => one.Key));
        Assert.Equal(new Vector3(1f, 4f, 0f), PlaceOf(scene, "#2.0"));
        Assert.Same(placed.Single(one => one.Key == "#3.0"), scene.Find("#3.0"));

        foreach (string change in new[] { """set #3.0 model {"value":"cube"}""", Under("#3.0", "#1.0"), "unset #2.0 parent", "spawn #4.0", "destroy #4.0", "unset #3.0 transform" })
        {
            shape = scene.Shape;
            Tell(scene, change);
            Assert.True(scene.Shape > shape, change);
        }
    }

    /// <summary>A game that fades something does it on every tick.</summary>
    [Fact]
    public void Tells_another_colour_from_another_shape()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[0,0,0]"), """set #1.0 model {"value":"cube","opacity":1}""");
        var (shape, placed) = (scene.Shape, scene.Placed);

        Tell(scene, """set #1.0 model {"value":"cube","opacity":0.5}""");

        Assert.Equal(shape, scene.Shape);
        Assert.NotSame(placed, scene.Placed);
        Assert.Equal(0.5f, scene.Find("#1.0")!.Dress.Opacity);
    }

    [Fact]
    public void Reads_a_component_again_only_when_the_game_sent_another()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[0,0,0]"), """set #1.0 model {"value":"cube"}""", "spawn #2.0", At("#2.0", "[1,0,0]"));
        Assert.Equal(3, scene.Reads);

        Tell(scene, At("#1.0", "[2,0,0]"), """set #2.0 health {"amount":3}""");
        Tell(scene, "spawn #3.0");
        Tell(scene);

        Assert.Equal(4, scene.Reads);
    }

    [Fact]
    public void Puts_parents_first_whichever_came_first()
    {
        var scene = Told(
            "spawn #1.0", At("#1.0", "[1,0,0]"), Under("#1.0", "#2.0"),
            "spawn #2.0", At("#2.0", "[10,0,0]"), Under("#2.0", "#3.0"),
            "spawn #3.0", At("#3.0", "[100,0,0]"));

        Assert.Equal(["#3.0", "#2.0", "#1.0"], scene.Placed.Select(placed => placed.Key));
        Assert.Equal(new Vector3(111f, 0f, 0f), PlaceOf(scene, "#1.0"));
        Assert.True(scene.IsWithin("#1.0", "#3.0"));
        Assert.True(scene.IsWithin("#1.0", "#1.0"));
        Assert.False(scene.IsWithin("#3.0", "#1.0"));
    }

    [Fact]
    public void Shows_everything_in_a_ring_of_parents_and_under_one_that_is_gone()
    {
        var scene = Told(
            "spawn #1.0", At("#1.0", "[1,0,0]"), Under("#1.0", "#2.0"),
            "spawn #2.0", At("#2.0", "[2,0,0]"), Under("#2.0", "#1.0"),
            "spawn #3.0", At("#3.0", "[3,0,0]"), Under("#3.0", "#3.0"),
            "spawn #4.0", At("#4.0", "[4,0,0]"), Under("#4.0", "#9.0"));

        Assert.Equal(4, scene.Placed.Count);
        var seen = new HashSet<string>();
        Assert.All(scene.Placed, placed =>
        {
            Assert.True(placed.Parent is null || seen.Contains(placed.Parent));
            seen.Add(placed.Key);
        });
        Assert.Equal(new Vector3(4f, 0f, 0f), PlaceOf(scene, "#4.0"));
    }

    /// <summary>Super counts such a one from the middle of the world.</summary>
    [Fact]
    public void Counts_nothing_from_an_entity_with_no_transform()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[7,0,0]"), "spawn #2.0", Under("#2.0", "#1.0"), "spawn #3.0", At("#3.0", "[1,0,0]"), Under("#3.0", "#2.0"));

        Assert.Equal(new Vector3(1f, 0f, 0f), PlaceOf(scene, "#3.0"));
        Assert.Null(scene.CountedFrom("#2.0"));
    }

    [Fact]
    public void Is_not_broken_by_numbers_that_are_none_or_too_big()
    {
        var scene = Told(
            "spawn #1.0", """set #1.0 transform {"position":["NaN",0,0],"rotation":[0,"Infinity",0],"scale":"NaN"}""",
            "spawn #2.0", """set #2.0 transform {"position":[3E+38,0,0],"rotation":[0,0,0],"scale":3E+38}""",
            "spawn #3.0", At("#3.0", "[3E+38,1,1]"), Under("#3.0", "#2.0"),
            "spawn #4.0", "set #4.0 transform \"<it can't be written>\"", "set #4.0 model \"<nor this>\"");

        Assert.Equal(TransformValues.Unchanged, scene.ValuesOf("#1.0"));
        Assert.Null(scene.Find("#3.0")!.Box);
        Assert.Equal((PlacedLook.Model, null), (scene.Find("#4.0")!.Look, scene.Find("#4.0")!.Model));
        Assert.All(scene.Placed.Select(placed => placed.Box).OfType<Matrix4x4>(), box => Assert.True(float.IsFinite(box.M41)));
    }

    /// <summary>The first is as the link writes them, which is read another way than the rest.</summary>
    [Theory]
    [InlineData("""{"position":[1.5,-2E-05,3],"rotation":[0,90.25,0],"scale":[1,2,3]}""")]
    [InlineData("""{ "position": [1.5, -2E-05, 3], "rotation": [0, 90.25, 0], "scale": [1, 2, 3] }""")]
    [InlineData("""{"scale":[1,2,3],"rotation":[0,90.25,0],"position":[1.5,-2E-05,3]}""")]
    [InlineData("""{"position":[1.5,-2E-05,3],"rotation":[0,90.25,0],"scale":[1,2,3],"later":7}""")]
    public void Reads_a_transform_however_it_is_written(string transform)
    {
        var scene = Told("spawn #1.0", $"set #1.0 transform {transform}");

        Assert.Equal(new TransformValues(new Vector3(1.5f, -2E-05f, 3f), new Vector3(0f, 90.25f, 0f), new Vector3(1f, 2f, 3f)), scene.ValuesOf("#1.0"));
    }

    [Fact]
    public void Has_a_box_for_a_model_that_code_made_and_takes_over_how_big_the_others_are()
    {
        var scene = Told(
            "spawn #1.0", At("#1.0", "[0,0,0]"), """set #1.0 model {"value":"<model 3>"}""",
            "spawn #2.0", At("#2.0", "[0,0,0]"), """set #2.0 model {"value":"models/door.glb"}""");
        var made = scene.Find("#1.0")!;
        Assert.Equal((PlacedLook.Model, null, PlacedEntity.StandIn.Matrix), (made.Look, made.Model, made.Box));

        int shape = scene.Shape;
        var box = new ModelBox(Vector3.Zero, new Vector3(1f, 2f, 0.1f));
        scene.Measure(new Dictionary<string, ModelBox> { ["models/door.glb"] = box });
        Assert.Equal(box, scene.Find("#2.0")!.Size);
        Assert.Equal(shape, scene.Shape);
        Assert.Same(made, scene.Find("#1.0"));
    }

    [Fact]
    public void Shows_what_is_tried_while_the_rest_of_the_entity_goes_on()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[0,0,0]"), "spawn #2.0", At("#2.0", "[1,0,0]"), Under("#2.0", "#1.0"));
        int shape = scene.Shape;

        Assert.True(scene.Try("#1.0", new TransformChange(Position: new Vector3(0f, 9f, 0f))));
        Assert.Equal(new Vector3(1f, 9f, 0f), PlaceOf(scene, "#2.0"));
        Tell(scene, """set #1.0 transform {"position":[5,0,0],"rotation":[0,90,0],"scale":1}""");
        Assert.Equal(new TransformValues(new Vector3(0f, 9f, 0f), new Vector3(0f, 90f, 0f), Vector3.One), scene.ValuesOf("#1.0"));

        scene.StopTryingWhenTold();
        scene.Update();
        Assert.Equal(new Vector3(0f, 9f, 0f), PlaceOf(scene, "#1.0"));
        Tell(scene);
        Assert.Null(scene.Tried);
        Assert.Equal(new Vector3(5f, 0f, 0f), PlaceOf(scene, "#1.0"));
        Assert.Equal(shape, scene.Shape);

        Assert.False(scene.Try("#8.0", new TransformChange(Position: Vector3.One)));
        Assert.Null(scene.Tried);
    }

    [Fact]
    public void Says_what_position_a_place_in_the_world_is_under_a_parent_that_moved()
    {
        var scene = Told("spawn #1.0", """set #1.0 transform {"position":[10,0,0],"rotation":[0,90,0],"scale":2}""", "spawn #2.0", At("#2.0", "[0,0,1]"), Under("#2.0", "#1.0"));
        Vectors.AssertNear(new Vector3(0f, 0f, 1f), scene.PositionAt("#2.0", PlaceOf(scene, "#2.0"))!.Value);

        Tell(scene, """set #1.0 transform {"position":[20,0,0],"rotation":[0,90,0],"scale":2}""");
        Vectors.AssertNear(new Vector3(0f, 0f, -4f), scene.PositionAt("#2.0", new Vector3(12f, 0f, 0f))!.Value);

        Tell(scene, """set #1.0 transform {"position":[20,0,0],"rotation":[0,90,0],"scale":[1,0,1]}""");
        Assert.Null(scene.PositionAt("#2.0", Vector3.Zero));
    }

    [Fact]
    public void Takes_an_id_that_is_used_again_for_another_entity()
    {
        var scene = Told("spawn #1.0", At("#1.0", "[1,0,0]"));
        _world.Clear();
        scene.Update();
        Assert.Empty(scene.Placed);

        Tell(scene, "spawn #1.0", """set #1.0 model {"value":"cube"}""");
        Assert.Equal((PlacedLook.Model, Vector3.Zero), (scene.Find("#1.0")!.Look, PlaceOf(scene, "#1.0")));
    }

    /// <summary>
    /// A game can send them 60 times a second, so this has to fit in a small part of a frame's 16 ms. It goes on for as
    /// long as the editor shows the game, so what's timed is the code as .NET has it after the first second.
    /// </summary>
    [Fact]
    public void Follows_5000_entities_that_all_move_in_a_small_part_of_a_frame()
    {
        const int count = 5000;
        const int warmUp = 100;
        var scene = Told([.. Enumerable.Range(0, count).SelectMany(i => (string[])
        [
            $"spawn #{i}.0", At($"#{i}.0", $"[{i},0,0]"), $$"""set #{{i}}.0 model {"value":"models/enemy-{{i % 20}}.glb"}""", $$"""set #{{i}}.0 health {"amount":4}""",
            .. (string[])(i % 5 == 0 ? [] : [Under($"#{i}.0", $"#{i - i % 5}.0")]),
        ])]);
        int shape = scene.Shape;
        for (int i = 0; i < warmUp; i++)
        {
            MoveAll(-1 - i);
            scene.Update();
        }

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(10),
            _ => scene.Update(),
            round =>
            {
                Assert.Equal(shape, scene.Shape);
                Assert.Equal(round + 0.125f, scene.Find("#5.0")!.Local.Position.Y);
            },
            before: MoveAll);

        void MoveAll(int round)
        {
            foreach (string line in Enumerable.Range(0, count).Select(i => At($"#{i}.0", $"[{i}.375,{round}.125,-12.0625]")).Append($"tick {++_tick}"))
            {
                _world.Read(line);
            }
        }
    }

    /// <summary>Only what's another number is read again, so each of the three has to be noticed whichever changed before it.</summary>
    [Fact]
    public void Reads_a_place_a_turn_and_a_size_that_change_one_after_another()
    {
        var scene = new LiveScene(_world);
        Say("spawn #1.0", """set #1.0 transform {"position":[1,2,3],"rotation":[0,30,0],"scale":2}""");
        AssertValues(new Vector3(1f, 2f, 3f), 30f, 2f);

        Say("""set #1.0 transform {"position":[4,2,3],"rotation":[0,30,0],"scale":2}""");
        AssertValues(new Vector3(4f, 2f, 3f), 30f, 2f);

        Say("""set #1.0 transform {"position":[5,2,3],"rotation":[0,90,0],"scale":2}""");
        AssertValues(new Vector3(5f, 2f, 3f), 90f, 2f);

        Say("""set "#1.0" "transform" {"position":[5,2,3],"rotation":[0,90,0],"scale":3}""");
        AssertValues(new Vector3(5f, 2f, 3f), 90f, 3f);

        void AssertValues(Vector3 position, float turn, float size)
        {
            Assert.Equal(new TransformValues(position, new Vector3(0f, turn, 0f), new Vector3(size)), scene.ValuesOf("#1.0"));
            var local = scene.Find("#1.0")!.Local;
            Assert.Equal(position, local.Position);
            Assert.Equal(new Vector3(size), local.Scale);
            Assert.True(MathF.Abs(Quaternion.Dot(Quaternion.CreateFromAxisAngle(Vector3.UnitY, turn * MathF.PI / 180f), local.Rotation)) > 0.99999f);
        }

        void Say(params string[] lines)
        {
            foreach (string line in lines.Append($"tick {++_tick}"))
            {
                _world.Read(line);
            }

            scene.Update();
        }
    }
}
