using System.Text.Json;
using SuperEditor.Commands;
using SuperEditor.Logging;
using SuperEditor.Play;

namespace SuperEditor.Tests.Live;

/// <summary>Sending the running game the scenes and prefabs that commands change.</summary>
public class LiveFilesTests
{
    private const string Yard = "{ \"entities\": { \"post\": { \"transform\": { \"position\": [0, 0, 0] } }, \"ox\": {} } } // Blåbær\n";
    private const string Torch = """{ "entities": { "flame": { "transform": {} } } }""";

    private static string Moved(int x) => $"scene set yard post transform.position [{x}, 0, 0]";

    /// <summary>A game that plays, and the commands that change its scenes.</summary>
    private sealed class Host : IDisposable
    {
        public Host(bool playing = true)
        {
            Scenes = TempProject.With(("yard", Yard), ("props/torch.prefab", Torch));
            Commands = new EditorCommands(Scenes.Open(), author: "daniel", running: Game.Play.Live);
            if (playing)
            {
                Game.Start();
            }
        }

        public FakeLinkedGame Game { get; } = new();

        public TempProject Scenes { get; }

        public EditorCommands Commands { get; }

        public IEnumerable<string> Logged => Game.Play.Log.Lines.Where(line => line.Kind == LogKind.Editor && line.Problem).Select(line => line.Text);

        public void Run(string command)
        {
            var result = Commands.Run(command);
            Assert.True(result.Ok, result.Text);
        }

        /// <summary>The next files the editor sends, with their texts by their paths.</summary>
        public Dictionary<string, string> Sent()
        {
            string[] asked = [];
            Game.Until(() => (asked = Game.TakeAll()).Length > 0, "the editor to send files");
            string request = Assert.Single(asked);
            Assert.StartsWith("files ", request);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(request["files ".Length..])!;
        }

        /// <summary>Checks that nothing was sent up to now, by what comes after it on the same line to the game.</summary>
        public void SentNothing()
        {
            Game.Play.Live.Step();
            string[] asked = [];
            Game.Until(() => (asked = Game.TakeAll()).Length > 0, "the editor to ask for a step");
            Assert.Equal(["step"], asked);
        }

        /// <summary>Has the game say these, and waits until the editor has read them.</summary>
        public void Say(params string[] lines)
        {
            int before = Game.Play.Live.Revision;
            Game.Say([.. lines, Game.Play.Live.Paused ? "paused" : "playing"]);
            Game.Until(() => Game.Play.Live.Revision != before, "the editor to hear it");
        }

        public void Pause()
        {
            Game.Say("paused");
            Game.Until(() => Game.Play.Live.Paused, "the editor to hear of the pause");
        }

        public void Dispose()
        {
            Game.Dispose();
            Scenes.Dispose();
        }
    }

    [Fact]
    public void Sends_the_whole_text_of_a_scene_and_a_prefab_after_a_command_an_undo_and_a_redo()
    {
        using var host = new Host();

        host.Run(Moved(3));
        var sent = host.Sent();
        Assert.Equal(["scenes/yard.scene"], sent.Keys);
        Assert.Equal(host.Scenes.Read("yard"), sent["scenes/yard.scene"]);
        Assert.Contains("[3, 0, 0]", sent["scenes/yard.scene"]);
        Assert.Contains("Blåbær", sent["scenes/yard.scene"]);

        host.Say("ok 1");
        host.Run("undo");
        Assert.Equal(Yard, host.Sent()["scenes/yard.scene"]);

        host.Say("ok 2");
        host.Run("redo");
        Assert.Contains("[3, 0, 0]", host.Sent()["scenes/yard.scene"]);

        host.Say("ok 3");
        host.Run("scene set props/torch.prefab flame transform.position [0, 1, 0]");
        sent = host.Sent();
        Assert.Equal(["prefabs/props/torch.prefab"], sent.Keys);
        Assert.Equal(host.Scenes.Read("props/torch.prefab"), sent["prefabs/props/torch.prefab"]);
    }

    [Fact]
    public void Sends_what_is_typed_in_the_place_of_something_else_and_what_it_was_when_that_is_given_up()
    {
        using var host = new Host();
        host.Run(Moved(3));
        host.Sent();
        host.Say("ok 1");

        Assert.True(host.Commands.Instead(Moved(35)).Ok);
        Assert.Contains("[35, 0, 0]", host.Sent()["scenes/yard.scene"]);
        host.Say("ok 2");

        Assert.True(host.Commands.Instead(null).Ok);
        Assert.Equal(Yard, host.Sent()["scenes/yard.scene"]);
    }

    [Fact]
    public void Sends_only_the_latest_of_what_was_changed_while_the_game_had_one_to_answer_for()
    {
        using var host = new Host();
        host.Run(Moved(1));
        host.Sent();

        host.Run(Moved(2));
        host.Run(Moved(3));
        host.Run("scene set props/torch.prefab flame transform.position [0, 1, 0]");
        host.SentNothing();

        host.Say("ok 1");
        var sent = host.Sent();
        Assert.Equal(["prefabs/props/torch.prefab", "scenes/yard.scene"], sent.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("[3, 0, 0]", sent["scenes/yard.scene"]);

        // With nothing changed since, the answer to that is the end of it.
        host.Say("ok 2", "ok 3");
        host.SentNothing();
    }

    [Fact]
    public void Sends_a_renamed_prefab_by_its_new_name_with_the_scene_that_places_it()
    {
        using var host = new Host();
        host.Scenes.Write("yard", """{ "entities": { "left": { "prefab": "props/torch" } } }""");

        host.Run("rename prefabs/props/torch.prefab lamp");

        var sent = host.Sent();
        Assert.Equal(["prefabs/props/lamp.prefab", "scenes/yard.scene"], sent.Keys.Order(StringComparer.Ordinal));
        Assert.Contains("props/lamp", sent["scenes/yard.scene"]);
    }

    [Fact]
    public void Sends_nothing_that_is_gone_or_that_is_no_scene()
    {
        using var host = new Host();

        host.Run("scene new cellar");
        Assert.Equal(["scenes/cellar.scene"], host.Sent().Keys);
        host.Say("ok 1");

        host.Run("undo");
        Assert.False(File.Exists(host.Scenes.FileOf("cellar")));
        host.SentNothing();
    }

    [Fact]
    public void Sends_no_more_to_a_game_that_does_not_know_files_until_the_next_one()
    {
        using var host = new Host();
        host.Run(Moved(1));
        host.Sent();
        host.Run(Moved(2));

        host.Say("refused 1 \"There's no request files. This game knows set.\"");

        Assert.False(host.Game.Play.Live.CanTakeFiles);
        host.Run(Moved(3));
        host.SentNothing();
        Assert.Empty(host.Logged);
        host.Game.Play.Live.Close();
        Assert.True(host.Game.Play.Live.CanTakeFiles);
    }

    [Fact]
    public void Goes_on_after_a_refusal_and_leaves_it_to_a_game_that_plays_to_say_why()
    {
        using var host = new Host();
        host.Run(Moved(1));
        host.Sent();

        host.Say("refused 1 \"there's no model ox.glb\"");
        Assert.Empty(host.Logged);
        host.Run(Moved(2));

        Assert.Contains("[2, 0, 0]", host.Sent()["scenes/yard.scene"]);
    }

    /// <summary>It takes in no cook while it stands still, so nothing else would say why the change isn't there.</summary>
    [Fact]
    public void Says_why_a_paused_game_refuses()
    {
        using var host = new Host();
        host.Pause();
        host.Run(Moved(1));
        host.Sent();

        host.Say("refused 1 \"there's no model ox.glb\"");

        Assert.Equal(["The paused game doesn't take in scenes/yard.scene before it goes on: there's no model ox.glb"], host.Logged);
    }

    [Fact]
    public void Says_that_the_games_own_code_failed_on_a_change_that_is_in()
    {
        using var host = new Host();
        host.Run(Moved(1));
        host.Sent();
        const string why = "The files are in, but the game's own code failed on the change: no";

        host.Say($"refused 1 \"{why}\"");

        Assert.Equal([why], host.Logged);
    }

    /// <summary>An answer that the last game still owed never comes, and what waited for it isn't the next one's.</summary>
    [Fact]
    public void Starts_over_with_the_next_game()
    {
        using var host = new Host();
        host.Run(Moved(1));
        host.Sent();
        host.Run(Moved(2));
        host.Game.Project.Programs.Last.Exit(0);
        host.Game.Until(() => host.Game.Play.State == PlayState.Stopped, "the game to end");
        host.Run(Moved(3));

        host.Game.Project.WriteFile("src/Demo/Program.cs", "// the next game");
        host.Game.Start();
        host.SentNothing();
        host.Run(Moved(4));

        Assert.Contains("[4, 0, 0]", host.Sent()["scenes/yard.scene"]);
    }
}
