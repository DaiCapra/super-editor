using System.Numerics;
using SuperEditor.Commands;
using SuperEditor.Live;
using SuperEditor.Records;
using SuperEditor.Scenes;

namespace SuperEditor.Tests.Live;

public class LiveMovesTests
{
    private const string Yard = """
        {
          "entities": {
            "cart": {
              "transform": { "position": [1, 0, 0] },
              "children": { "crate": { "transform": { "position": [0, 1, 0], "rotation": [0, 45, 0] } } },
            },
            "enemy": { "transform": { "position": [5, 0, 0] } },
            "lamp": { "scene": "props/lamp", "flame/transform": { "scale": 2 } },
            "torch": { "scene": "props/torch" },
          },
        }
        """;

    /// <summary>What the game says of the yard. The enemy and the cart have moved since it started.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard cart", At("#1.0", "[10,0,0]"),
        "spawn #2.0 yard cart/crate", At("#2.0", "[0,1,0]"), Under("#2.0", "#1.0"),
        "spawn #3.0 yard enemy", """set #3.0 transform {"position":[8,0,2],"rotation":[0,30,0],"scale":1}""",
        "spawn #4.0 yard lamp", At("#4.0", "[0,2,0]"),
        "spawn #5.0 yard lamp/flame", At("#5.0", "[0,1,0]"), Under("#5.0", "#4.0"),
        "spawn #6.0 yard torch", At("#6.0", "[0,0,0]"),
        "spawn #7.0 yard torch/flame", At("#7.0", "[1,0,0]"), Under("#7.0", "#6.0"),
        "spawn #8.0", At("#8.0", "[0,0,0]"),
        "spawn #9.0 yard torch/bracket",
    ];

    private static string At(string id, string position) => $$"""set {{id}} transform {"position":{{position}},"rotation":[0,0,0],"scale":1}""";

    private static string Under(string id, string parent) => $$"""set {{id}} parent {"value":"{{parent}}"}""";

    /// <summary>A project's scene open beside its running game, with what an editor does each tick to keep up with it.</summary>
    private sealed class Host : IDisposable
    {
        private int _tick = 10;

        public Host(string scene, string[] told, bool notes = false)
        {
            Project = TempProject.YardWithLamp(Yard);
            Session = SceneSession.Start(Project.FileOf(scene));
            Noted = notes ? new NotingRunner() : null;
            Commands = (ICommandRunner?)Noted ?? new EditorCommands(Session, author: "daniel");
            Live = new LiveView(Game.Play.Live, new RecordSession(Session), Session);
            Moves = new LiveMoves(Live, Session, Commands);
            Game.Start(Step);
            Live.Show(true);
            Game.Tell(1, Step, told);
            Step();
        }

        public FakeLinkedGame Game { get; } = new();

        public TempProject Project { get; }

        public SceneSession Session { get; }

        public NotingRunner? Noted { get; }

        public ICommandRunner Commands { get; }

        public LiveView Live { get; }

        public LiveMoves Moves { get; }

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

        /// <summary>What the editor asks next, once it has.</summary>
        public string Asked()
        {
            string[] asked = [];
            Game.Until(() => (asked = Game.TakeAsked()).Length > 0, "the editor to ask", Step);
            return Assert.Single(asked);
        }

        public Vector3 InFile(string path) => SceneTransform.Values(Session.Whole!.Scene.Find(path)!)!.Value.Position;

        public void Dispose()
        {
            Game.Dispose();
            Project.Dispose();
        }
    }

    private static Host Start(string scene = "yard", string[]? told = null, bool notes = false) => new(scene, told ?? Told, notes);

    private static TransformChange To(float x, float y, float z) => new(Position: new Vector3(x, y, z));

    [Fact]
    public void Knows_the_scenes_own_entities_and_those_inside_a_placed_one()
    {
        using var host = Start();
        var origins = host.Live.Origins;

        Assert.Equal("cart/crate", origins.KeyOf("#2.0"));
        Assert.Equal("lamp", origins.KeyOf("#4.0"));
        Assert.Equal("lamp//flame", origins.KeyOf("#5.0"));
        Assert.Equal("torch//flame", origins.KeyOf("#7.0"));
        Assert.Null(origins.KeyOf("#8.0"));
        Assert.Null(origins.KeyOf("#99.0"));
        Assert.Equal(["#5.0"], origins.IdsOf("lamp//flame"));
        Assert.Empty(origins.IdsOf("lamp/flame"));

        host.Commands.Run("scene rename yard enemy ghoul");
        Assert.Null(origins.KeyOf("#3.0"));
        host.Session.Open("props/torch");
        Assert.Null(origins.KeyOf("#7.0"));
    }

    [Fact]
    public void Finds_every_copy_that_code_placed_of_the_open_scene()
    {
        using var host = Start("props/lamp", ["spawn #1.0 props/lamp post", "spawn #2.0 props/lamp post", "spawn #3.0 props/lamp post/flame"]);

        Assert.Equal(["#1.0", "#2.0"], host.Live.Origins.IdsOf("post"));
        Assert.Equal("post/flame", host.Live.Origins.KeyOf("#3.0"));
    }

    [Fact]
    public void Saves_where_an_enemy_that_has_walked_is_dropped_as_where_it_starts_and_tells_the_game_too()
    {
        using var host = Start();

        var answer = host.Moves.Set("#3.0", To(8f, 0f, 6f));

        Assert.True(answer.Ok, answer.Text);
        Assert.Equal("""set #3.0 transform { "position": [8, 0, 6] }""", host.Asked());
        Assert.Equal(new Vector3(8f, 0f, 6f), host.InFile("enemy"));
        Assert.True(host.Moves.PlaceOf("#3.0")!.Saved);
        Assert.True(host.Moves.CanUndo);

        Assert.True(host.Commands.Run("undo").Ok);
        Assert.Equal(new Vector3(5f, 0f, 0f), host.InFile("enemy"));
        Assert.False(host.Moves.CanUndo);
    }

    /// <summary>The file wouldn't change then, so the game would hear nothing of it from there.</summary>
    [Fact]
    public void Tells_the_game_also_when_the_file_has_that_place_already()
    {
        using var host = Start();

        Assert.True(host.Moves.Set("#3.0", To(5f, 0f, 0f)).Ok);

        Assert.Equal("""set #3.0 transform { "position": [5, 0, 0] }""", host.Asked());
    }

    [Fact]
    public void Shows_the_new_place_until_the_game_has_it()
    {
        using var host = Start();
        host.Moves.Set("#3.0", To(8f, 0f, 6f));
        host.Asked();

        host.Say(At("#1.0", "[11,0,0]"));
        Assert.Equal(new Vector3(8f, 0f, 6f), host.Live.Scene.Find("#3.0")!.World.Translation);

        host.Say("ok 2", """set #3.0 transform {"position":[8,0,6.5],"rotation":[0,30,0],"scale":1}""");
        Assert.Null(host.Live.Scene.Tried);
        Assert.Equal(new Vector3(8f, 0f, 6.5f), host.Live.Scene.Find("#3.0")!.World.Translation);
        Assert.Null(host.Moves.Refused);
    }

    [Fact]
    public void Shows_the_old_place_again_when_the_game_refuses_and_says_why()
    {
        using var host = Start();
        host.Moves.Set("#8.0", To(1f, 1f, 1f));
        host.Asked();

        host.Say("refused 2 \"not now\"");
        host.Say();

        Assert.Equal("not now", host.Moves.Refused);
        Assert.Equal(Vector3.Zero, host.Live.Scene.Find("#8.0")!.World.Translation);
    }

    [Fact]
    public void Changes_one_inside_a_placed_scene_in_that_place_only()
    {
        using var host = Start();

        var answer = host.Moves.Set("#5.0", To(0f, 3f, 0f));

        Assert.True(answer.Ok, answer.Text);
        Assert.Equal("Moving it is saved in yard, for what lamp places alone.", host.Moves.PlaceOf("#5.0")!.Note);
        Assert.Equal(TempProject.Lamp, host.Project.Read("props/lamp"));
        Assert.Equal(new Vector3(0f, 3f, 0f), host.InFile("lamp//flame"));

        // With several at once, what the yard changes in there already stays.
        Assert.True(host.Moves.Set("#5.0", new TransformChange(new Vector3(0f, 4f, 0f), new Vector3(0f, 90f, 0f))).Ok);
        Assert.Equal(
            new TransformValues(new Vector3(0f, 4f, 0f), new Vector3(0f, 90f, 0f), new Vector3(2f)),
            SceneTransform.Values(host.Session.Whole!.Scene.Find("lamp//flame")!));
    }

    [Fact]
    public void Arranges_one_of_the_scenes_own_when_several_values_change_at_once()
    {
        using var host = Start(notes: true);

        host.Moves.Set("#2.0", new TransformChange(new Vector3(0f, 4f, 0f), Scale: new Vector3(2f)));

        Assert.Equal(["""scene arrange yard { "cart/crate": { "position": [0, 4, 0], "scale": 2 } }"""], host.Noted!.Lines);
        Assert.Equal("""set #2.0 transform { "position": [0, 4, 0], "scale": [2, 2, 2] }""", host.Asked());
    }

    [Fact]
    public void Saves_several_values_as_one_step_that_an_undo_takes_back()
    {
        using var host = Start();

        var answer = host.Moves.Set("#2.0", new TransformChange(new Vector3(0f, 4f, 0f), Scale: new Vector3(2f)));

        Assert.True(answer.Ok, answer.Text);
        Assert.Equal(new TransformValues(new Vector3(0f, 4f, 0f), new Vector3(0f, 45f, 0f), new Vector3(2f)), SceneTransform.Values(host.Session.Scene!.Find("cart/crate")!));
        Assert.True(host.Commands.Run("undo").Ok);
        Assert.Equal(new TransformValues(new Vector3(0f, 1f, 0f), new Vector3(0f, 45f, 0f), Vector3.One), SceneTransform.Values(host.Session.Scene!.Find("cart/crate")!));
    }

    /// <summary>So it starts as far from where the cart starts as it was dropped from where the cart is.</summary>
    [Fact]
    public void Counts_a_place_from_the_parent_where_the_game_has_that()
    {
        using var host = Start();

        var position = host.Live.Scene.PositionAt("#2.0", new Vector3(12f, 1f, 0f))!.Value;
        Assert.True(host.Moves.Set("#2.0", new TransformChange(position)).Ok);

        Assert.Equal(new Vector3(2f, 1f, 0f), host.InFile("cart/crate"));
        Assert.Equal(new Vector3(3f, 1f, 0f), ScenePlacement.Find(host.Session.Placed, "cart/crate")!.World.Translation);
    }

    [Fact]
    public void Moves_one_that_the_game_made_in_the_game_alone_and_says_so()
    {
        using var host = Start(notes: true);

        var answer = host.Moves.Set("#8.0", To(1f, 0f, 0f));

        Assert.True(answer.Ok);
        Assert.Equal("The game made it, so moving it isn't saved.", answer.Text);
        Assert.False(host.Moves.PlaceOf("#8.0")!.Saved);
        Assert.Empty(host.Noted!.Lines);
        Assert.Equal("""set #8.0 transform { "position": [1, 0, 0] }""", host.Asked());
    }

    [Theory]
    [InlineData("spawn #1.0 cellar rat", "It's from cellar, which isn't the open scene")]
    [InlineData("spawn #1.0 yard gone", "yard has no gone any more")]
    [InlineData("spawn #1.0 yard cart/crate", "under another entity than the file")]
    [InlineData("spawn #1.0 yard enemy\nset #1.0 parent {\"value\":\"#2.0\"}\nspawn #2.0", "under another entity than the file")]
    [InlineData("spawn #1.0 yard enemy\nspawn #2.0 yard enemy", "code may have placed this yard")]
    public void Leaves_the_file_alone_when_the_games_place_means_nothing_there(string told, string why)
    {
        using var host = Start(told: [.. told.Split('\n'), At("#1.0", "[0,0,0]")], notes: true);

        var place = host.Moves.PlaceOf("#1.0")!;

        Assert.False(place.Saved);
        Assert.Contains(why, place.Note);
        Assert.True(host.Moves.Set("#1.0", To(1f, 0f, 0f)).Ok);
        Assert.Empty(host.Noted!.Lines);
    }

    /// <summary>The lamp's own file says nothing of where a level's code puts it, but it does say where its flame is.</summary>
    [Fact]
    public void Takes_a_scene_with_one_top_among_others_for_one_that_code_placed()
    {
        using var host = Start("props/lamp", ["spawn #1.0 props/lamp post", At("#1.0", "[4,0,0]"), "spawn #2.0 props/lamp post/flame", At("#2.0", "[0,1,0]"), Under("#2.0", "#1.0"), "spawn #3.0 yard cart"]);

        Assert.False(host.Moves.PlaceOf("#1.0")!.Saved);
        Assert.Equal(new LivePlace("post/flame", "transform", "Moving it is saved in props/lamp, as where it starts."), host.Moves.PlaceOf("#2.0"));

        host.Say("destroy #3.0");
        Assert.True(host.Moves.PlaceOf("#1.0")!.Saved);
    }

    [Fact]
    public void Refuses_what_is_no_place_and_an_entity_that_has_none()
    {
        using var host = Start(notes: true);

        Assert.False(host.Moves.Set("#3.0", new TransformChange()).Ok);
        Assert.False(host.Moves.Set("#3.0", To(float.NaN, 0f, 0f)).Ok);
        Assert.False(host.Moves.Set("#9.0", To(0f, 0f, 0f)).Ok);
        Assert.False(host.Moves.Set("#99.0", To(0f, 0f, 0f)).Ok);
        Assert.Null(host.Moves.PlaceOf("#9.0"));

        host.Noted!.Answer = new CommandResult(false, "The file can't be written.");
        Assert.Equal("The file can't be written.", host.Moves.Set("#3.0", To(0f, 0f, 0f)).Text);
        Assert.Null(host.Live.Scene.Tried);
        Assert.Empty(host.Game.TakeAsked());
    }

    /// <summary>A game that follows its file takes the whole transform from it, and with that where the enemy starts.</summary>
    [Fact]
    public void Gives_an_enemy_that_was_only_turned_back_where_it_had_walked_to()
    {
        using var host = Start();
        host.Moves.Set("#3.0", new TransformChange(Rotation: new Vector3(0f, 90f, 0f)));
        Assert.Equal("""set #3.0 transform { "rotation": [0, 90, 0] }""", host.Asked());

        host.Say("ok 2", """set #3.0 transform {"position":[8,0,2.1],"rotation":[0,90,0],"scale":1}""");
        host.Say("""set #3.0 transform {"position":[8,0,2.2],"rotation":[0,90,0],"scale":1}""");
        Assert.Empty(host.Game.TakeAsked());

        // It takes the file in, and walks on a step.
        host.Say("""set #3.0 transform {"position":[5,0,0.1],"rotation":[0,90,0],"scale":1}""");
        Assert.Equal("""set #3.0 transform { "position": [8, 0, 2.2], "scale": [1, 1, 1] }""", host.Asked());

        host.Say("ok 3", """set #3.0 transform {"position":[5,0,0.2],"rotation":[0,90,0],"scale":1}""");
        Assert.Empty(host.Game.TakeAsked());
    }

    [Fact]
    public void Gives_an_enemy_that_was_only_moved_back_the_way_it_looked()
    {
        using var host = Start();
        host.Moves.Set("#3.0", To(8f, 0f, 6f));
        host.Asked();

        host.Say("ok 2", """set #3.0 transform {"position":[8,0,6],"rotation":[0,30,0],"scale":1}""");
        host.Say("""set #3.0 transform {"position":[8,0,6],"rotation":[0,0,0],"scale":1}""");

        Assert.Equal("""set #3.0 transform { "rotation": [0, 30, 0], "scale": [1, 1, 1] }""", host.Asked());
    }
}
