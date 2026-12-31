using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Live;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Live;

/// <summary>A prefab that's open while the game runs a scene that places it: what's dragged in the prefab goes along in every copy.</summary>
public class LiveCopyTests
{
    private const string Yard = """
        {
          "entities": {
            "plain": { "prefab": "props/lamp", "transform": { "position": [1, 0, 0] } },
            "own": { "prefab": "props/lamp", "flame/transform": { "scale": 2 }, "flame/pointLight": { "range": 3 } },
            "dark": { "prefab": "props/lamp", "flame": null, "children": { "flame": { "transform": {} } } },
            "rack": { "prefab": "props/rack", "left/flame/transform": { "position": [0, 7, 0] } },
            "post": { "transform": {}, "children": { "flame": { "transform": {} } } },
          },
        }
        """;

    /// <summary>It has a lamp under it, and one that takes the place of what's written there.</summary>
    private const string Rack = """
        { "entities": { "frame": { "transform": {}, "children": { "left": { "prefab": "props/lamp" }, "right": { "prefab": "props/lit" } } } } }
        """;

    private const string Lit = """{ "entities": { "lit": { "prefab": "props/lamp", "flame/pointLight": { "color": [1, 1, 1] } } } }""";

    private static readonly string[] Told =
    [
        "spawn #1.0 yard plain opened", At("#1.0", "[1,0,0]"),
        "spawn #2.0 yard plain/flame opened", At("#2.0", "[0,1,0]"), Under("#2.0", "#1.0"), Light("#2.0", 6),
        "spawn #3.0 yard own opened", At("#3.0", "[0,2,0]"),
        "spawn #4.0 yard own/flame opened", At("#4.0", "[0,1,0]"), Under("#4.0", "#3.0"), Light("#4.0", 3),
        "spawn #5.0 yard dark opened", At("#5.0", "[0,2,0]"),
        "spawn #6.0 yard dark/flame opened", At("#6.0", "[0,0,0]"), Under("#6.0", "#5.0"),
        "spawn #7.0 yard rack opened", At("#7.0", "[0,0,0]"),
        "spawn #8.0 yard rack/left opened", At("#8.0", "[0,2,0]"), Under("#8.0", "#7.0"),
        "spawn #9.0 yard rack/left/flame opened", At("#9.0", "[0,7,0]"), Under("#9.0", "#8.0"), Light("#9.0", 6),
        "spawn #10.0 yard rack/right opened", At("#10.0", "[0,2,0]"), Under("#10.0", "#7.0"),
        "spawn #11.0 yard rack/right/flame opened", At("#11.0", "[0,1,0]"), Under("#11.0", "#10.0"), Light("#11.0", 6),
        "spawn #12.0 yard post opened", At("#12.0", "[0,0,0]"),
        "spawn #13.0 yard post/flame opened", At("#13.0", "[0,0,0]"), Under("#13.0", "#12.0"),
        "spawn #14.0", At("#14.0", "[0,0,0]"),
    ];

    private static string At(string id, string position) => $$"""set {{id}} transform {"position":{{position}},"rotation":[0,0,0],"scale":1}""";

    private static string Under(string id, string parent) => $$"""set {{id}} parent {"value":"{{parent}}"}""";

    private static string Light(string id, int range) => $$"""set {{id}} pointLight {"color":[1,0.6,0.2],"range":{{range}}}""";

    private sealed class Host : IDisposable
    {
        private int _tick = 10;

        public Host(params string[] more)
        {
            Project = TempProject.Yard(Yard);
            Project.Write("props/lamp.prefab", TempProject.Lamp);
            Project.Write("props/rack.prefab", Rack);
            Project.Write("props/lit.prefab", Lit);
            Session = SceneSession.Start(Project.FileOf("props/lamp.prefab"));
            Live = new LiveView(Game.Play.Live, Session);
            Moves = new LiveMoves(Live, Session, new EditorCommands(Session, author: "daniel"));
            Game.Start(Step);
            Live.List(true, true);
            Game.Tell(1, Step, [.. Told, .. more]);
            Step();
        }

        public FakeLinkedGame Game { get; } = new();

        public TempProject Project { get; }

        public SceneSession Session { get; }

        public LiveView Live { get; }

        public LiveMoves Moves { get; }

        public string[] Copies(string key) => [.. Live.Origins.CopiesOf(key).Select(copy => copy.Id).Order(StringComparer.Ordinal)];

        public void Step()
        {
            Game.Play.Update();
            Live.Follow();
            Moves.Update();
        }

        public void Say(params string[] lines)
        {
            _tick++;
            Game.Say([.. lines, $"tick {_tick}"]);
            Game.Until(() => Live.Game.World.Tick == _tick, "the game's next tick", Step);
        }

        /// <summary>The next things the editor asks, sorted, and nothing besides, which something it's made to ask after them shows.</summary>
        public string[] Asked()
        {
            Step();
            Live.Game.Step();
            var asked = new List<string>();
            Game.Until(() =>
            {
                asked.AddRange(Game.TakeAsked());
                return asked.Contains("step");
            }, "the editor to ask", Step);
            return [.. asked.Where(line => line != "step").Order(StringComparer.Ordinal)];
        }

        public void Dispose()
        {
            Game.Dispose();
            Project.Dispose();
        }
    }

    [Fact]
    public void Finds_the_copies_in_the_scene_that_the_game_runs_also_those_in_another_prefab()
    {
        using var host = new Host();

        Assert.Equal(["#1.0", "#10.0", "#3.0", "#5.0", "#8.0"], host.Copies("post"));
        Assert.Equal(["#11.0", "#2.0", "#4.0", "#9.0"], host.Copies("post/flame"));
        Assert.Empty(host.Copies("plain"));

        host.Say("destroy #2.0");
        Assert.Equal(["#11.0", "#4.0", "#9.0"], host.Copies("post/flame"));
        host.Session.Open("yard");
        Assert.Empty(host.Copies("post/flame"));
        Assert.Equal(["#13.0"], host.Live.Origins.IdsOf("post/flame"));
        host.Session.Open("props/rack.prefab");
        Assert.Equal(["#9.0"], host.Copies("frame/left//flame"));
    }

    [Fact]
    public void Moves_a_part_in_every_copy_but_where_that_has_a_place_of_its_own_and_puts_them_back()
    {
        using var host = new Host();

        host.Session.Try("post/flame", new Vector3(0f, 4f, 0f));

        string[] moved = [Set("#11.0", 4), Set("#2.0", 4), Set("#4.0", 4)];
        Assert.Equal(moved, host.Asked());

        host.Session.StopTrying();
        Assert.Equal([Set("#11.0", 1), Set("#2.0", 1), Set("#4.0", 1)], host.Asked());

        static string Set(string id, int y) => $$"""set {{id}} transform { "position": [0, {{y}}, 0] }""";
    }

    [Fact]
    public void Scales_and_moves_a_part_with_only_the_one_of_those_that_a_copy_does_not_write()
    {
        using var host = new Host();

        host.Session.Try(new Dictionary<string, TransformValues>
        {
            ["post/flame"] = TransformValues.Unchanged with { Position = new Vector3(0f, 4f, 0f), Scale = new Vector3(3f) },
        });

        const string Both = """transform { "position": [0, 4, 0], "scale": [3, 3, 3] }""";
        Assert.Equal(
            [$"set #11.0 {Both}", $"set #2.0 {Both}", """set #4.0 transform { "position": [0, 4, 0] }""", """set #9.0 transform { "scale": [3, 3, 3] }"""], host.Asked());
    }

    [Fact]
    public void Shows_a_value_in_every_copy_that_does_not_write_it()
    {
        using var host = new Host();

        host.Session.Try([new TriedField("post/flame", "pointLight", "range", "9")]);
        Assert.Equal([.. new[] { "#11.0", "#2.0", "#9.0" }.Select(id => $$"""set {{id}} pointLight { "range": 9 }""")], host.Asked().Select(line => line.Replace("{\"range\":9}", "{ \"range\": 9 }")));

        host.Session.Try([new TriedField("post/flame", "pointLight", "color", "[0, 1, 0]")]);
        Assert.Equal(["#2.0", "#4.0", "#9.0"], host.Asked().Where(line => line.Contains("[0, 1, 0]")).Select(line => line.Split(' ')[1]));
    }

    /// <summary>The yard isn't open, so nothing but a look at its file tells that it changed.</summary>
    [Fact]
    public void Knows_at_the_next_drag_what_changed_in_the_scene_with_the_copies()
    {
        using var host = new Host();
        host.Session.Try("post/flame", new Vector3(0f, 4f, 0f));
        Assert.Equal(3, host.Asked().Length);
        host.Session.StopTrying();
        host.Asked();
        host.Say("ok 1", "ok 2", "ok 3", "ok 4", "ok 5", "ok 6", "ok 7", "ok 8");
        host.Say();

        host.Project.Write("yard", Yard.Replace("\"plain\": {", "\"plain\": { \"flame/transform\": { \"position\": [0, 1, 0] },"));
        host.Session.Try("post/flame", new Vector3(0f, 4f, 0f));

        Assert.Equal(["#11.0", "#4.0"], host.Asked().Select(line => line.Split(' ')[1]));
    }

    /// <summary>The place at the top is the code's, and one that was picked up counts its place from the hand.</summary>
    [Fact]
    public void Leaves_what_code_put_somewhere_and_what_is_under_another_entity_than_in_the_file()
    {
        using var host = new Host(
            "spawn #20.0 props/lit.prefab lit placed", At("#20.0", "[5,0,0]"),
            "spawn #21.0 props/lit.prefab lit/flame placed", At("#21.0", "[0,1,0]"), Under("#21.0", "#20.0"));
        host.Say(Under("#2.0", "#14.0"));

        host.Session.Try(new Dictionary<string, TransformValues>
        {
            ["post"] = TransformValues.Unchanged with { Position = new Vector3(0f, 3f, 0f), Rotation = new Vector3(0f, 90f, 0f) },
            ["post/flame"] = TransformValues.Unchanged with { Position = new Vector3(0f, 4f, 0f) },
        });

        Assert.Equal(["#10.0", "#11.0", "#21.0", "#3.0", "#4.0", "#5.0", "#8.0"], host.Asked().Select(line => line.Split(' ')[1]));
    }

    [Fact]
    public void Leaves_the_copies_where_a_drag_that_is_saved_ends()
    {
        using var host = new Host();
        var commands = new EditorCommands(host.Session, author: "daniel");
        host.Session.Try("post/flame", new Vector3(0f, 4f, 0f));
        Assert.Equal(3, host.Asked().Length);

        host.Session.StopTrying();
        Assert.True(commands.Run("scene set props/lamp.prefab post/flame transform.position [0, 4, 0]").Ok);

        Assert.Empty(host.Asked());
    }
}
