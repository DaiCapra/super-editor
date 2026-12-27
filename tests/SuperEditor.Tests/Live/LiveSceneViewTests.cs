using System.Numerics;
using Super;
using SuperEditor.Live;
using SuperEditor.Scenes;
using SuperEditor.SceneView;
using SuperEditor.Tests.SceneView;
using SuperEditor.Tests.Speed;
using Xunit.Abstractions;
using static SuperEditor.Tests.Vectors;
using SuperEditor.Docking;

namespace SuperEditor.Tests.Live;

/// <summary>The scene view of the whole editor while the running game shows in it.</summary>
public class LiveSceneViewTests(ITestOutputHelper output)
{
    private const string Yard = """
        {
          "entities": {
            "enemy": { "transform": { "position": [5, 0, 0] }, "model": "cube" },
            "post": { "transform": { "position": [-3, 0, 0] }, "model": "cube" },
          },
        }
        """;

    /// <summary>How far along an arrow of the handle it's taken hold of, seen from <see cref="Editing"/>'s camera.</summary>
    private const float Grip = 0.8f;

    /// <summary>The enemy has walked to the middle of the view. The shot is the game's own, and so is the light.</summary>
    private static readonly string[] Told =
    [
        "spawn #1.0 yard enemy", At("#1.0", "[0,0,0]", "[0,30,0]"), Cube("#1.0"),
        "spawn #2.0 yard post", At("#2.0", "[-3,0,0]"), Cube("#2.0"),
        "spawn #3.0", At("#3.0", "[3,0,0]"), Cube("#3.0"),
        "spawn #4.0", At("#4.0", "[0,3,0]"), """set #4.0 pointLight {"color":[1,1,1],"range":2,"position":[0,0,0]}""",
    ];

    private static string At(string id, string position, string rotation = "[0,0,0]") =>
        $$"""set {{id}} transform {"position":{{position}},"rotation":{{rotation}},"scale":1}""";

    private static string Cube(string id) => $$"""set {{id}} model {"value":"cube"}""";

    /// <summary>The editor on a yard beside its running game, seen level from ten units in front of the middle.</summary>
    private sealed class Editing : IDisposable
    {
        private int _tick = 10;

        public Editing(string[]? told = null, bool shows = true, string yard = Yard)
        {
            var project = TempProject.Yard(yard);
            var session = project.Open();
            session.Camera.LookAt(new Vector3(0f, 0.5f, 0f), 10f);
            var run = Editor.Start(session, Game.Play);
            Host = new SceneViewHost<EditorGame>(project, run, run.Game.Viewport);
            Game.Start(Step);
            Step(2);
            if (shows)
            {
                Show(told ?? Told);
            }
        }

        public FakeLinkedGame Game { get; } = new();

        public SceneViewHost<EditorGame> Host { get; }

        public LiveView Live => Host.Game.Live;

        public SceneViewGame Picture => Host.Viewport.Game!;

        public void Show(string[] told)
        {
            Host.Click(DockHeader.TabId(EditorPanel.Live));
            Game.Tell(1, Step, told);
            Step(3);
        }

        public void Step() => Host.Run.Ticks(1);

        public void Step(int ticks) => Host.Run.Ticks(ticks);

        public void Say(params string[] lines)
        {
            _tick++;
            Game.Say([.. lines, $"tick {_tick}"]);
            Game.Until(() => Live.Game.World.Tick == _tick, "the game's next tick", Step);
            Step(3);
        }

        /// <summary>What the editor asks the game next.</summary>
        public string Asked()
        {
            string[] asked = [];
            Game.Until(() => (asked = Game.TakeAsked()).Length > 0, "the editor to ask", Step);
            return Assert.Single(asked);
        }

        /// <summary>Checks that the editor asks the game nothing. What it did ask would be there after a few frames.</summary>
        public void AsksNothing()
        {
            Step(5);
            Thread.Sleep(50);
            Assert.Empty(Game.TakeAsked());
        }

        public string File => Host.Project.Read("yard");

        public Vector3 InFile(string path) => SceneTransform.Values(Host.Session.Whole!.Scene.Find(path)!)!.Value.Position;

        public Vector3 PlaceOf(string id) => Live.Scene.Find(id)!.World.Translation;

        /// <summary>Takes hold of the arrow along x of an entity and moves the mouse this far along it, with the button still down.</summary>
        public void Pull(string id, float by)
        {
            var from = PlaceOf(id) + new Vector3(Grip, 0f, 0f);
            Host.HoldAt(from);
            Host.MoveTo(from + new Vector3(by, 0f, 0f));
        }

        /// <summary>Every place in the picture that a model or a box shows at.</summary>
        public Vector3[] Solids()
        {
            var places = new List<Vector3>();
            foreach (var solid in Picture.World.Query<Model>())
            {
                places.Add(Picture.World.Get<Transform>(Picture.World.Get<Parent>(solid.Entity).Value).Position);
            }

            return [.. places.OrderBy(place => place.X)];
        }

        public void Dispose()
        {
            Host.Dispose();
            Game.Dispose();
        }
    }

    /// <summary>What the badge over the scene view says it's of.</summary>
    private static string Badge(SceneViewHost<EditorGame> host)
    {
        var badge = host.Run.FrameOf("scene-badge");
        return Assert.Single(host.Run.ShownText, text => badge.Contains(text.Frame.Middle.X, text.Frame.Middle.Y)).Text;
    }

    [Fact]
    public void Shows_the_game_while_its_tab_does_and_the_file_again_after_that_from_where_the_camera_was_left()
    {
        using var editing = new Editing(shows: false);
        var host = editing.Host;
        Assert.Equal("Scene", Badge(host));
        Assert.Equal([new Vector3(-3f, 0f, 0f), new Vector3(5f, 0f, 0f)], editing.Solids());

        editing.Show(Told);
        Assert.Equal([new Vector3(-3f, 0f, 0f), Vector3.Zero, new Vector3(3f, 0f, 0f)], editing.Solids());
        Assert.Equal("Live", Badge(host));

        host.Camera.LookAt(new Vector3(1f, 2f, 0f), 7f);
        host.Click(DockHeader.TabId(EditorPanel.Hierarchy));
        editing.Step(3);
        Assert.Equal([new Vector3(-3f, 0f, 0f), new Vector3(5f, 0f, 0f)], editing.Solids());
        Assert.Equal("Scene", Badge(host));
        Assert.Equal((new Vector3(1f, 2f, 0f), 7f), (host.Camera.Pivot, host.Camera.Distance));
    }

    [Fact]
    public void Follows_what_moves_comes_and_goes_without_making_the_rest_again()
    {
        using var editing = new Editing();
        int builds = editing.Picture.Builds;

        editing.Say(At("#1.0", "[1,0,0]"));
        Assert.Equal([new Vector3(-3f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(3f, 0f, 0f)], editing.Solids());

        editing.Say("spawn #5.0", At("#5.0", "[0,1,0]"), Cube("#5.0"), """set #5.0 parent {"value":"#1.0"}""");
        Assert.Equal(4, editing.Solids().Length);

        // What was under the enemy is on its own now, so it has to outlive it.
        editing.Say("unset #5.0 parent", At("#5.0", "[2,0,0]"), "destroy #1.0");
        Assert.Equal([new Vector3(-3f, 0f, 0f), new Vector3(2f, 0f, 0f), new Vector3(3f, 0f, 0f)], editing.Solids());
        Assert.Equal(builds, editing.Picture.Builds);
    }

    [Fact]
    public void Rests_while_the_game_is_paused_and_draws_again_when_it_moves_or_fades()
    {
        using var editing = new Editing();
        editing.Step(SceneViewHost.LongEnough);
        editing.Host.AssertRests();

        int frames = editing.Picture.Frames;
        editing.Say(At("#1.0", "[1,0,0]"));
        Assert.True(editing.Picture.Frames > frames);

        editing.Step(SceneViewHost.LongEnough);
        frames = editing.Picture.Frames;
        editing.Say("""set #2.0 model {"value":"cube","opacity":0.5}""");
        Assert.True(editing.Picture.Frames > frames);
    }

    [Fact]
    public void Selects_what_is_clicked_in_the_game_and_leaves_its_tab_open()
    {
        using var editing = new Editing();
        var host = editing.Host;

        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        Assert.Equal("#1.0", editing.Live.Selected);
        host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Equal("#3.0", editing.Live.Selected);
        host.ClickAt(new Vector3(0f, 3f, 0f));
        Assert.Equal("#4.0", editing.Live.Selected);
        Assert.Equal(PlacedLook.Icon, editing.Live.Scene.Find("#4.0")!.Look);
        Assert.Equal("pointLight", Assert.Single(host.Viewport.Handle.Shapes.LookOf(editing.Live.Scene.Placed).Shapes!).Component);
        Assert.Null(host.Viewport.Handle.Shapes.LookOf(editing.Live.Scene.Placed).Points);

        // A click on nothing, and a box, whose last entity counts.
        host.ClickAt(new Vector3(-1.5f, 3f, 0f));
        Assert.Null(editing.Live.Selected);
        host.Drag(new Vector3(-4f, 1.5f, 0f), new Vector3(-2f, -0.5f, 0f));
        Assert.Equal("#2.0", editing.Live.Selected);

        Assert.True(editing.Live.Showing);
        Assert.Null(host.Session.Selected);
    }

    [Fact]
    public void Frames_what_is_selected_in_the_game()
    {
        using var editing = new Editing();
        editing.Host.ClickAt(new Vector3(3f, 0.5f, 0f));

        editing.Host.MoveTo(editing.Host.Middle);
        editing.Host.Press(Key.F);

        AssertNear(new Vector3(3f, 0f, 0f), editing.Host.Camera.Pivot, within: 0.6f);
    }

    [Fact]
    public void Saves_where_an_entity_of_the_file_is_dropped_and_tells_the_game_and_takes_both_back()
    {
        using var editing = new Editing();
        var host = editing.Host;
        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        Assert.Contains(host.Run.ShownText, shown => shown.Text == "Moving it is saved in yard, as where it starts.");
        Assert.True(host.Has(SceneViewPane.PlaceId));
        string before = editing.File;

        editing.Pull("#1.0", 2f);
        AssertNear(new Vector3(2f, 0f, 0f), editing.PlaceOf("#1.0"), within: 2e-2f);
        Assert.Equal(before, editing.File);
        editing.AsksNothing();
        host.LetGo();

        // Only the position is said. The game may have turned it since.
        Assert.StartsWith("""set #1.0 transform { "position": [""", editing.Asked());
        AssertNear(new Vector3(2f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
        Assert.DoesNotContain("rotation", editing.File);
        AssertNear(new Vector3(2f, 0f, 0f), editing.PlaceOf("#1.0"), within: 2e-2f);
        Assert.True(editing.Live.Showing);

        host.PressWithControl(Key.Z);
        Assert.Equal("""set #1.0 transform { "position": [5, 0, 0] }""", editing.Asked());
        Assert.Equal(before, editing.File);

        // There's nothing more to take back that was changed here.
        host.PressWithControl(Key.Z);
        editing.AsksNothing();

        host.PressWithControl(Key.Y);
        Assert.StartsWith("""set #1.0 transform { "position": [2""", editing.Asked());
        AssertNear(new Vector3(2f, 0f, 0f), editing.InFile("enemy"), within: 2e-2f);
    }

    [Fact]
    public void Takes_back_nothing_that_was_changed_in_the_scene_before_or_by_a_command_since()
    {
        using var editing = new Editing(shows: false);
        var host = editing.Host;
        host.Game.Commands.Run("scene set yard post transform.position [-3, 1, 0]");
        editing.Show(Told);

        host.PressWithControl(Key.Z);
        Assert.Equal(new Vector3(-3f, 1f, 0f), editing.InFile("post"));

        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        editing.Pull("#1.0", 2f);
        host.LetGo();
        editing.Asked();
        host.Game.Commands.Run("scene set yard post transform.position [-3, 2, 0]");
        string file = editing.File;
        host.PressWithControl(Key.Z);
        Assert.Equal(file, editing.File);
    }

    /// <summary>An agent with no window writes to the same history, which this editor's own commands don't hear of.</summary>
    [Fact]
    public void Takes_back_nothing_that_another_run_changed()
    {
        using var editing = new Editing();
        var host = editing.Host;
        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        editing.Pull("#1.0", 2f);
        host.LetGo();
        editing.Asked();

        Assert.True(new SuperEditor.Commands.EditorCommands(host.Project.Open()).Run("scene set yard post transform.position [-3, 2, 0]").Ok);
        string file = editing.File;
        host.PressWithControl(Key.Z);

        Assert.Equal(file, editing.File);
    }

    [Fact]
    public void Moves_what_the_game_made_in_the_game_alone()
    {
        using var editing = new Editing();
        var host = editing.Host;
        string before = editing.File;
        host.ClickAt(new Vector3(3f, 0.5f, 0f));
        Assert.Contains(host.Run.ShownText, shown => shown.Text == "The game made it, so moving it isn't saved.");
        Assert.True(host.Has(SceneViewPane.PlaceId));

        editing.Pull("#3.0", 1f);
        host.LetGo();

        Assert.StartsWith("""set #3.0 transform { "position": [""", editing.Asked());
        Assert.Equal(before, editing.File);
        host.PressWithControl(Key.Z);
        editing.AsksNothing();
        Assert.Equal(before, editing.File);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Lets_go_with_nothing_changed_when_the_entity_or_the_game_ends_while_it_is_dragged(bool game)
    {
        using var editing = new Editing();
        var host = editing.Host;
        string before = editing.File;
        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        editing.Pull("#1.0", 2f);
        Assert.True(host.Viewport.Handle.Holds);

        if (game)
        {
            editing.Game.HangUp();
            editing.Game.Until(() => !editing.Live.Showing, "the end of the game", editing.Step);
        }
        else
        {
            editing.Say("destroy #1.0");
        }

        editing.Step(2);
        Assert.False(host.Viewport.Handle.Holds);
        host.LetGo();
        Assert.Null(editing.Live.Scene.Tried);
        Assert.Equal(before, editing.File);
        Assert.Equal(!game, host.Shows("Live"));
        Assert.Equal(2, editing.Solids().Length);
    }

    /// <summary>A walking enemy that's only turned goes on walking, and one that's moved stays under the mouse.</summary>
    [Fact]
    public void Goes_on_with_a_drag_while_the_game_moves_the_entity()
    {
        using var editing = new Editing();
        editing.Host.ClickAt(new Vector3(0f, 0.5f, 0f));
        editing.Pull("#1.0", 2f);

        editing.Say(At("#1.0", "[0,0,-1]", "[0,60,0]"), "spawn #9.0");

        Assert.True(editing.Host.Viewport.Handle.Holds);
        AssertNear(new Vector3(2f, 0f, 0f), editing.PlaceOf("#1.0"), within: 2e-2f);
        Assert.Equal(60f, editing.Live.Scene.ValuesOf("#1.0")!.Value.Rotation.Y);
    }

    [Fact]
    public void Drops_to_the_floor_and_snaps_in_the_game_too()
    {
        using var editing = new Editing([.. Told, At("#1.0", "[0.3,2,0]")]);
        var host = editing.Host;
        host.ClickAt(new Vector3(0.3f, 2.5f, 0f));

        host.Click("scene-tool:floor");
        Assert.Equal("""set #1.0 transform { "position": [0.3, 0.5, 0] }""", editing.Asked());
        Assert.Equal(new Vector3(0.3f, 0.5f, 0f), editing.InFile("enemy"));

        host.Click("scene-tool:snap");
        Assert.Equal("""set #1.0 transform { "position": [0.25, 0.5, 0] }""", editing.Asked());
    }

    [Fact]
    public void Saves_a_place_that_is_typed_as_one_that_is_dragged()
    {
        using var editing = new Editing();
        var host = editing.Host;
        host.ClickAt(new Vector3(0f, 0.5f, 0f));
        Assert.True(host.Shows("Everything else you change here is only in the running game, and isn't saved."));

        host.Enter("transform.position.y", "2");

        Assert.Equal("""set #1.0 transform { "position": [0, 2, 0] }""", editing.Asked());
        Assert.Equal(new Vector3(0f, 2f, 0f), editing.InFile("enemy"));
        host.PressWithControl(Key.Z);
        Assert.Equal("""set #1.0 transform { "position": [5, 0, 0] }""", editing.Asked());
        Assert.Equal(new Vector3(5f, 0f, 0f), editing.InFile("enemy"));
    }

    [Fact]
    public void Keeps_the_game_in_view_for_a_command_that_moves_the_camera_and_shows_the_scene_for_one_that_names_it()
    {
        using var editing = new Editing();
        var commands = editing.Host.Game.Commands;

        Assert.True(commands.Run("camera view top").Ok);
        editing.Step();
        Assert.True(editing.Live.Showing);
        Assert.Equal(CameraView.Top, editing.Host.Camera.View);

        Assert.True(commands.Run("select yard post").Ok);
        editing.Step(2);
        Assert.False(editing.Live.Showing);
        Assert.Equal("post", editing.Host.Session.Selected);
        Assert.True(editing.Host.Shows("Scene"));
    }

    [Fact]
    public void Follows_5000_moving_entities_in_the_whole_editor()
    {
        const int count = 5000;
        using var editing = new Editing([.. Enumerable.Range(0, count).SelectMany(i => (string[])[$"spawn #{i}.0", At($"#{i}.0", $"[{i % 100},0,{-i / 100}]"), Cube($"#{i}.0")])]);
        Assert.Equal(count, editing.Solids().Length);
        int builds = editing.Picture.Builds;
        int tick = 100;

        SpeedBudget.Keeps(
            output,
            TimeSpan.FromMilliseconds(100),
            _ => editing.Step(2),
            round => Assert.Equal(round + 0.5f, editing.PlaceOf("#7.0").Y),
            before: round =>
            {
                tick++;
                foreach (string line in Enumerable.Range(0, count).Select(i => At($"#{i}.0", $"[{i % 100},{round}.5,{-i / 100}]")).Append($"tick {tick}"))
                {
                    editing.Live.Game.World.Read(new LinkWords(line));
                }
            });
        Assert.Equal(builds, editing.Picture.Builds);
    }
}
