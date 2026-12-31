using System.Diagnostics;
using SuperEditor.Commands;
using SuperEditor.Play;
using SuperEditor.Tests.Play;

namespace SuperEditor.Tests.Live;

public class LiveGameTests
{
    [Fact]
    public void Starts_a_game_that_has_content_with_a_place_to_listen_and_links_up_once_it_answers()
    {
        using var game = new FakeLinkedGame();
        Assert.Equal("Play the game to pause it.", game.Play.Live.Unavailable("Demo", playing: false));
        game.Listen();
        game.Play.Update();

        Assert.Equal(["--quick", "--seed", "7", "--link", game.Path], game.Project.Programs.Last.Command.Arguments);
        Assert.False(game.Play.Live.Linked);
        Assert.StartsWith("Waiting for Demo to answer.", game.Play.Live.Unavailable("Demo", playing: true));

        game.Say("super-link 1", "game \"Demo\" 60", "playing");
        game.Until(() => game.Play.Live.Linked, "the link");
        Assert.Null(game.Play.Live.Unavailable("Demo", playing: true));
    }

    /// <summary>Super stops a game with no content at the option, so it wouldn't start at all.</summary>
    [Fact]
    public void Starts_a_game_without_content_as_it_always_did()
    {
        using var game = new TempGame();

        Assert.Equal(["--quick", "--seed", "7"], game.PlayThroughBuild().Command.Arguments);
        Assert.Equal("Demo can't be paused, as only a game with content has a link.", game.Play.Live.Unavailable("Demo", playing: true));
    }

    [Fact]
    public void Pauses_steps_and_goes_on_as_the_game_says_it_does()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        var live = game.Play.Live;

        live.Pause();
        live.Step();
        live.Resume();
        var asked = new List<string>();
        game.Until(() => { asked.AddRange(game.TakeAsked()); return asked.Count == 3; }, "the editor to ask");
        Assert.Equal(["pause", "step", "resume"], asked);
        Assert.False(live.Paused, "The game hasn't said so.");

        int revision = live.Revision;
        game.Say("paused");
        game.Until(() => live.Paused, "the pause");
        Assert.NotEqual(revision, live.Revision);
        game.Say("playing");
        game.Until(() => !live.Paused, "it to go on");
    }

    [Fact]
    public void Follows_the_entities_only_while_asked_to_and_takes_in_what_changed()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        var live = game.Play.Live;
        live.Watch(true);
        game.Tell(1, null,
            "spawn #1.0 yard \"big door\"",
            "set #1.0 transform {\"position\":[1,2,3]}",
            "spawn #2.0 yard \"big door/handle\"",
            "set #2.0 parent {\"value\":\"#1.0\"}",
            "spawn #3.0",
            "sing #3.0 a line from later versions",
            "set #3.0 model {\"value\":\"models/axe.glb\"}");

        var entities = live.World.Entities;
        Assert.Equal(["#1.0", "#2.0", "#3.0"], entities.Keys.Order());
        Assert.Equal(("big door", "yard", "big door"), (entities["#1.0"].Name, entities["#1.0"].Scene, entities["#1.0"].Path));
        Assert.Equal("{\"position\":[1,2,3]}", entities["#1.0"].Components["transform"]);
        Assert.Equal(("handle", "#1.0"), (entities["#2.0"].Name, entities["#2.0"].Parent));
        Assert.Equal(("axe", null), (entities["#3.0"].Name, entities["#3.0"].Scene));

        int shape = live.World.Shape;
        game.Say("set #1.0 transform {\"position\":[9,2,3]}", "tick 11");
        game.Until(() => live.World.Tick == 11, "the change");
        Assert.Equal("{\"position\":[9,2,3]}", entities["#1.0"].Components["transform"]);
        Assert.Equal(shape, live.World.Shape);

        game.Say("unset #2.0 parent", "destroy #3.0", "tick 12");
        game.Until(() => live.World.Tick == 12, "the next change");
        Assert.Null(entities["#2.0"].Parent);
        Assert.DoesNotContain("#3.0", entities.Keys);
        Assert.NotEqual(shape, live.World.Shape);

        live.Watch(false);
        live.Watch(true);
        // Still about the last time, until the game has answered.
        game.Say("ok 2", "spawn #8.0", "tick 13");
        game.Tell(3, null, "spawn #1.0 yard \"big door\"");
        Assert.Equal(["#1.0"], entities.Keys);
    }

    [Theory]
    [InlineData("super-link 2\nplaying", "The game is made with a Super whose link is newer than this editor.")]
    [InlineData("super-link 1\nrefused 0 \"Another program is on this game's link.\"", "Another program is on this game's link.")]
    public void Says_why_it_has_no_link(string hello, string why)
    {
        using var game = new FakeLinkedGame();
        game.Listen();
        game.Say(hello.Split('\n'));

        game.Until(() => game.Play.Live.Unavailable("Demo", playing: true) == why, why);
        Assert.False(game.Play.Live.Linked);
    }

    [Fact]
    public void Sets_values_in_the_game_and_tells_whoever_set_each_how_the_game_took_it()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        var live = game.Play.Live;
        var answers = new List<string>();

        live.Pause();
        live.Set("#3.0", "health", "{\"amount\":4}", why => answers.Add($"four: {why ?? "done"}"));
        live.Set("#3.0", "health", "{\"amount\":\"x\"}", why => answers.Add($"x: {why ?? "done"}"));
        var asked = new List<string>();
        game.Until(() => { asked.AddRange(game.TakeAsked()); return asked.Count == 3; }, "the editor to ask");
        Assert.Equal(["pause", "set #3.0 health {\"amount\":4}", "set #3.0 health {\"amount\":\"x\"}"], asked);

        game.Say("ok 1", "ok 2", "refused 3 \"health.amount must be a whole number\"");
        game.Until(() => answers.Count == 2, "the answers");
        Assert.Equal(["four: done", "x: health.amount must be a whole number"], answers);
        Assert.True(live.Linked);
    }

    [Fact]
    public void Captures_the_game_as_a_scene_with_what_no_file_can_hold()
    {
        using var game = new FakeLinkedGame();
        game.Answer("capture", "left-out model.texture 2 \"was made in code\"", "tick 4", "scene {\"entities\":{\"big door\":{}}}", "ok 1");
        game.Start();

        var captured = game.Play.Live.Capture();

        Assert.Equal("{\"entities\":{\"big door\":{}}}", captured.Scene);
        Assert.Equal([new LeftOut("model.texture", 2, "was made in code")], captured.LeftOut);

        // What came with one answer isn't in the next.
        game.Answer("capture", "scene {\"entities\":{}}", "ok 2");
        Assert.Empty(game.Play.Live.Capture().LeftOut);
    }

    [Fact]
    public void Captures_one_entity_and_not_the_whole_game_that_an_older_one_sends()
    {
        using var game = new FakeLinkedGame();
        game.Answer("capture #6.0", "scene #6.0 {\"entities\":{\"goblin\":{}}}", "ok 1");
        game.Start();
        Assert.Equal("{\"entities\":{\"goblin\":{}}}", game.Play.Live.Capture("#6.0").Scene);

        game.Answer("capture #6.0", "scene {\"entities\":{\"goblin\":{}}}", "ok 2");
        Assert.Equal("The game is made with an older Super, which can't send one entity alone.", Assert.Throws<CommandRefused>(() => game.Play.Live.Capture("#6.0")).Message);
    }

    [Fact]
    public void Says_why_it_captures_nothing()
    {
        using var game = new FakeLinkedGame();
        Assert.Equal("There's no running game to take the entities of. Play it in the editor first.", Assert.Throws<CommandRefused>(game.Play.Live.Capture).Message);

        game.Answer("capture", "refused 1 \"There's no request capture.\"");
        game.Start();
        Assert.Equal("There's no request capture.", Assert.Throws<CommandRefused>(game.Play.Live.Capture).Message);
    }

    [Fact]
    public void Stops_waiting_for_a_game_that_ends_while_it_captures()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        var hangsUp = new Thread(() =>
        {
            SpinWait.SpinUntil(() => game.TakeAsked().Contains("capture"), TimeSpan.FromSeconds(10));
            game.HangUp();
        });
        hangsUp.Start();
        long asked = Stopwatch.GetTimestamp();

        Assert.Equal("The game ended before it could answer.", Assert.Throws<CommandRefused>(game.Play.Live.Capture).Message);
        Assert.True(Stopwatch.GetElapsedTime(asked) < TimeSpan.FromSeconds(4), "It waited as long as for a game that's stuck.");
        hangsUp.Join();
    }

    [Fact]
    public void Forgets_the_game_when_it_ends_and_takes_its_file_away()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        game.Play.Live.Watch(true);
        game.Tell(1, null, "spawn #1.0");
        game.Say("paused");
        game.Until(() => game.Play.Live.Paused, "the pause");
        Assert.True(Path.Exists(game.Path));

        game.HangUp();
        game.Until(() => !game.Play.Live.Linked, "the editor to notice");
        Assert.Equal("The game let go of the link.", game.Play.Live.Unavailable("Demo", playing: true));
        game.Project.Programs.Last.Exit(0);
        game.Until(() => game.Play.State == PlayState.Stopped, "the game to end");

        Assert.False(game.Play.Live.Paused);
        Assert.Empty(game.Play.Live.World.Entities);
        Assert.False(Path.Exists(game.Path));
    }

    /// <summary>A game that stands still writes no frames, so it would never finish the file.</summary>
    [Fact]
    public void Has_a_paused_game_go_on_to_finish_its_video_before_it_is_stopped()
    {
        using var game = new FakeLinkedGame();
        game.Start();
        game.Play.ToggleRecording();
        Assert.True(game.Play.Recording);
        game.Play.Live.Pause();

        game.Play.Stop();

        var asked = new List<string>();
        game.Until(() => { asked.AddRange(game.TakeAsked()); return asked.Contains("resume"); }, "the game to be told to go on");
        Assert.Equal(["pause", "resume"], asked);
    }
}
