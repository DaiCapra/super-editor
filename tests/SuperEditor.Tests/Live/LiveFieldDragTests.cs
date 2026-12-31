using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Super;
using SuperEditor.Forms;
using SuperEditor.Tests.Properties;
using SuperEditor.Tests.SceneView;

namespace SuperEditor.Tests.Live;

/// <summary>Dragging a value of the open scene that isn't a place, which the running game shows as it goes.</summary>
public class LiveFieldDragTests
{
    private const string Yard = """
        {
          "entities": {
            "lamp": {
              "transform": { "position": [0, 0.5, 0] },
              "pointLight": { "color": [1, 1, 1], "range": 2, "offset": [1, 0, 0], "falloff": { "way": [1, 0, 0] } },
            },
            "horn": { "sound": { "clip": "hum.ogg", "volume": 0.2 } },
            "post": { "transform": { "position": [9, 0, 0] }, "pointLight": { "color": [1, 1, 1], "range": 2, "offset": [1, 0, 0] } },
            "torch": { "scene": "props/lamp", "transform": { "position": [20, 0, 0] }, "flame/pointLight": { "offset": [1, 0, 0] } },
          },
        }
        """;

    /// <summary>The game has made the lamp's light smaller than the file has it, and two torches are there.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard lamp", LiveSceneViewTests.At("#1.0", "[0,0.5,0]"), Light("#1.0", 1.5f, """{"way":[4,0,0],"curve":1}"""),
        "spawn #5.0 yard horn", """set #5.0 sound {"clip":"hum.ogg","volume":0.1}""",
        "spawn #2.0 yard post", LiveSceneViewTests.At("#2.0", "[9,0,0]"), Light("#2.0", 2f, "null"),
        "spawn #3.0 yard torch", LiveSceneViewTests.At("#3.0", "[20,0,0]"),
        "spawn #4.0 yard torch/flame", LiveSceneViewTests.At("#4.0", "[0,1,0]"), """set #4.0 parent {"value":"#3.0"}""", Light("#4.0", 7f, "null"),
    ];

    private const string Vector = """{ "type": "array", "items": { "type": "number" }, "minItems": 3, "maxItems": 3 }""";

    private static string Light(string id, float range, string falloff) =>
        string.Create(CultureInfo.InvariantCulture, $$"""set {{id}} pointLight {"color":[1,1,1],"range":{{range}},"offset":[4,5,6],"falloff":{{falloff}}}""");

    /// <summary>The whole editor on the open scene beside its running game, with these selected.</summary>
    private sealed class Dragging : IDisposable
    {
        private int _tick = 10;

        public Dragging(params string[] selected)
        {
            var project = TempProject.YardWithLamp(Yard);
            project.WriteFile(PropertiesHost.SchemaFile, PropertiesHost.Schema
                .Replace("\"volume\": { \"type\": \"number\",", "\"volume\": { \"type\": \"number\", \"minimum\": 0, \"maximum\": 1,")
                .Replace("\"range\": { \"type\": \"number\" },", $"\"range\": {{ \"type\": \"number\", \"minimum\": 0, \"maximum\": 20 }}, \"offset\": {Vector},")
                .Replace("\"start\": { \"type\": \"number\", \"default\": 0.85 }", $"\"way\": {Vector}"));
            var session = project.Open();
            session.Camera.LookAt(new Vector3(0f, 0.5f, 0f), 10f);
            var run = Editor.Start(session, Game.Play);
            Host = new SceneViewHost<EditorGame>(project, run, run.Game.Viewport);
            Game.Start(Step);
            Host.Run.Ticks(2);
            Host.Click("scene-badge");
            Host.Run.Ticks(2);
            Host.Session.SelectSeveral(selected);
            Game.Tell(1, Step, Told);
            Host.Run.Ticks(2);
            Assert.False(Host.Game.Live.Showing);
        }

        public FakeLinkedGame Game { get; } = new();

        public SceneViewHost<EditorGame> Host { get; }

        public string File => Host.Project.Read("yard");

        public void Step() => Host.Run.Ticks(1);

        public string Asked() => Assert.Single(Asked(1));

        public List<string> Asked(int count)
        {
            var asked = new List<string>();
            Game.Until(() =>
            {
                asked.AddRange(Game.TakeAsked());
                return asked.Count >= count;
            }, $"the editor to ask {count} things", Step);
            return asked;
        }

        /// <summary>Checks that the editor asks nothing, by what it's made to ask after a few frames.</summary>
        public void AsksNothing()
        {
            Host.Run.Ticks(5);
            Game.Play.Live.Step();
            Assert.Equal("step", Asked());
        }

        public void Say(params string[] lines)
        {
            _tick++;
            Game.Say([.. lines, $"tick {_tick}"]);
            Game.Until(() => Game.Play.Live.World.Tick == _tick, "the game's next tick", Step);
            Host.Run.Ticks(2);
        }

        /// <summary>Takes hold of the letter that drags a number, and gives where that is.</summary>
        public Vector2 Take(string field)
        {
            var (panel, id) = (Host.Run.FrameOf("properties"), "drag:" + field);
            if (Host.Run.FrameOf(id).Bottom > panel.Bottom)
            {
                Host.Run.Wheel(panel.Middle, -40f);
            }

            var at = Host.Run.FrameOf(id).Middle;
            Assert.True(panel.Contains(at.X, at.Y), $"{field} is out of sight.");
            Host.Run.HoldAt(at);
            Host.Run.Ticks(2);
            return at;
        }

        public void Dispose()
        {
            Host.Dispose();
            Game.Dispose();
        }
    }

    /// <summary>The number that a request sets for a field, after checking that it sets nothing else.</summary>
    private static double Number(string asked, string id, string component, params string[] field)
    {
        string start = $"set {id} {component} ";
        Assert.StartsWith(start, asked);
        var value = JsonDocument.Parse(asked[start.Length..]).RootElement;
        foreach (string name in field)
        {
            var only = Assert.Single(value.EnumerateObject());
            Assert.Equal(name, only.Name);
            value = only.Value;
        }

        // Of three numbers the first is the one that's dragged, and the others go along as the file has them.
        if (value.ValueKind == JsonValueKind.Array)
        {
            Assert.Equal((0d, 0d), (value[1].GetDouble(), value[2].GetDouble()));
            value = value[0];
        }

        return value.GetDouble();
    }

    [Fact]
    public void Shows_a_number_in_the_game_while_it_is_dragged_and_saves_where_that_ends()
    {
        using var dragging = new Dragging("lamp");
        string before = dragging.File;

        var at = dragging.Take("pointLight.offset.x");
        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));
        double first = Number(dragging.Asked(), "#1.0", "pointLight", "offset");
        Assert.True(first > 1);
        dragging.Host.Run.MoveTo(at + new Vector2(80f, 0f));
        double second = Number(dragging.Asked(), "#1.0", "pointLight", "offset");
        Assert.True(second > first);
        Assert.Equal(before, dragging.File);

        // The game has the value already when it's saved.
        dragging.Host.Run.LetGo();
        dragging.AsksNothing();
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"\"offset\": [{second}, 0, 0]"), dragging.File);
        Assert.False(dragging.Host.Session.Tries);
    }

    [Fact]
    public void Puts_back_what_the_game_had_and_not_what_the_file_has_when_a_drag_is_given_up()
    {
        using var dragging = new Dragging("lamp");
        string before = dragging.File;
        var at = dragging.Take("pointLight.offset.x");
        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));
        dragging.Asked();
        dragging.Say("ok 2", Light("#1.0", 5f, "null").Replace("[4,5,6]", "[2,0,0]"));

        dragging.Host.Press(Key.Escape);

        Assert.Equal("""set #1.0 pointLight { "offset": [4,5,6] }""", dragging.Asked());
        dragging.Say("ok 3", Light("#1.0", 1.5f, "null"));
        dragging.Host.Run.LetGo();
        dragging.AsksNothing();
        Assert.Equal(before, dragging.File);
    }

    [Theory]
    [InlineData("""{"way":[4,0,0],"curve":1}""", """set #1.0 pointLight { "falloff": { "way": [4,0,0] } }""")]
    [InlineData("null", """set #1.0 pointLight { "falloff": null }""")]
    public void Changes_one_number_inside_another_value_and_puts_back_none_where_there_was_none(string had, string given)
    {
        using var dragging = new Dragging("lamp");
        dragging.Say(Light("#1.0", 1.5f, had));
        var at = dragging.Take("pointLight.falloff.way.x");

        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));
        Assert.True(Number(dragging.Asked(), "#1.0", "pointLight", "falloff", "way") > 1);
        dragging.Host.Press(Key.Escape);

        Assert.Equal(given, dragging.Asked());
    }

    [Fact]
    public void Changes_what_is_inside_a_placed_scene()
    {
        using var dragging = new Dragging("torch");
        var at = dragging.Take("flame/pointLight.offset.x");

        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));

        Assert.True(Number(dragging.Asked(), "#4.0", "pointLight", "offset") > 1);
    }

    [Fact]
    public void Changes_all_the_entities_that_are_selected()
    {
        using var dragging = new Dragging("lamp", "post");
        var at = dragging.Take("pointLight.offset.x");

        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));

        var asked = dragging.Asked(2).Order(StringComparer.Ordinal).ToList();
        Assert.Equal(2, asked.Count);
        Assert.Equal(Number(asked[0], "#1.0", "pointLight", "offset"), Number(asked[1], "#2.0", "pointLight", "offset"));
    }

    [Fact]
    public void Shows_a_slider_in_the_game_before_it_rests()
    {
        using var dragging = new Dragging("horn");
        string before = dragging.File;
        var slider = dragging.Host.Run.FrameOf("slide:sound.volume");
        Vector2 At(float along) => new(slider.X + slider.Width * along, slider.Middle.Y);

        Assert.True(dragging.Host.Has(FieldRow.InGameId("sound.volume")));

        dragging.Host.Run.HoldAt(At(0.5f));
        Assert.Equal(0.5, Number(dragging.Asked(), "#5.0", "sound", "volume"));
        dragging.Host.Run.MoveTo(At(0.99f));

        // What the game had goes away meanwhile, and the slider stays as wide as it was.
        Assert.False(dragging.Host.Has(FieldRow.InGameId("sound.volume")));
        Assert.Equal(1, Number(dragging.Asked(), "#5.0", "sound", "volume"));
        Assert.Equal(before, dragging.File);
        dragging.Host.Run.LetGo();
        dragging.Host.Run.Ticks(30);
        Assert.Contains("\"volume\": 1", dragging.File);
        dragging.AsksNothing();
    }

    [Fact]
    public void Draws_a_lights_ball_as_big_as_its_slider_has_it_before_that_is_saved()
    {
        using var dragging = new Dragging("lamp");
        string before = dragging.File;
        var slider = dragging.Host.Run.FrameOf("slide:pointLight.range");

        dragging.Host.Run.HoldAt(slider.Middle);
        Assert.Equal(10, Number(dragging.Asked(), "#1.0", "pointLight", "range"), 1);
        Assert.Equal(10f, Radius(), 1f);

        Assert.Equal(before, dragging.File);

        float Radius() => Assert.IsType<SuperEditor.SceneView.BallShape>(
            Assert.Single(dragging.Host.Viewport.Handle.Shapes.LookOf(dragging.Host.Session.Placed).Shapes!).Shape).Radius;
    }

    [Fact]
    public void Goes_on_when_another_program_changes_the_file_and_after_a_step_the_game_refuses()
    {
        using var dragging = new Dragging("lamp");
        var at = dragging.Take("pointLight.offset.x");
        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));
        dragging.Asked();
        dragging.Say("refused 2 \"too much\"");

        dragging.Host.Project.Write("yard", dragging.File.Replace("[9, 0, 0]", "[8, 0, 0]"));
        dragging.Game.Until(() => dragging.Host.Session.Placed.First(entity => entity.Key == "post").World.Translation.X == 8f, "the changed file to show", dragging.Step);
        Assert.True(dragging.Host.Session.Tries);

        dragging.Host.Run.MoveTo(at + new Vector2(80f, 0f));
        Assert.True(Number(dragging.Asked(), "#1.0", "pointLight", "offset") > 1);
        dragging.Host.Press(Key.Escape);
        Assert.Equal("""set #1.0 pointLight { "offset": [4,5,6] }""", dragging.Asked());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Shows_a_lights_range_in_the_game_while_the_point_on_its_ball_is_dragged(bool drops)
    {
        using var dragging = new Dragging("lamp");
        dragging.Host.HoldAt(new Vector3(2f, 0.5f, 0f));
        dragging.Host.MoveTo(new Vector3(3f, 0.5f, 0f));
        Assert.Equal(3, Number(dragging.Asked(), "#1.0", "pointLight", "range"), 1);

        if (drops)
        {
            dragging.Host.LetGo();
            Assert.Contains("\"range\": 3", dragging.File);
        }
        else
        {
            dragging.Host.Press(Key.Escape);
            Assert.Equal(1.5, Number(dragging.Asked(), "#1.0", "pointLight", "range"));
            Assert.Contains("\"range\": 2", dragging.File);
        }

        Assert.False(dragging.Host.Session.Tries);
        dragging.AsksNothing();
    }

    [Fact]
    public void Sends_a_game_that_does_not_answer_three_steps_and_then_what_was_saved()
    {
        using var dragging = new Dragging("lamp");
        var at = dragging.Take("pointLight.offset.x");
        for (int i = 1; i <= 6; i++)
        {
            dragging.Host.Run.MoveTo(at + new Vector2(20f * i, 0f));
        }

        Assert.Equal(3, dragging.Asked(3).Count);
        dragging.Host.Run.LetGo();
        dragging.AsksNothing();
        dragging.Say("ok 2", "ok 3", "ok 4");

        double last = Number(dragging.Asked(), "#1.0", "pointLight", "offset");
        Assert.Contains(string.Create(CultureInfo.InvariantCulture, $"\"offset\": [{last}, 0, 0]"), dragging.File);
    }

    [Fact]
    public void Leaves_a_component_alone_that_the_game_took_off()
    {
        using var dragging = new Dragging("lamp");
        dragging.Say("unset #1.0 pointLight");

        var at = dragging.Take("pointLight.offset.x");
        dragging.Host.Run.MoveTo(at + new Vector2(40f, 0f));

        dragging.AsksNothing();
    }
}
