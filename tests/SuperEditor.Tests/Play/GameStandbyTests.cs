using System.Net.Sockets;
using SuperEditor.Play;

namespace SuperEditor.Tests.Play;

public sealed class GameStandbyTests : IDisposable
{
    private const int Room = 815;

    private readonly TempGame _game = new();
    private Socket? _listener;
    private Socket? _editor;
    private StreamReader? _asked;
    private bool _wanted = true;
    private bool _taken;
    private int _closesAsked;

    public GameStandbyTests()
    {
        Play.Standby = new GameStandby(Play, TimeSpan.Zero, TimeSpan.FromMilliseconds(100), TimeSpan.Zero, Data);
        Directory.CreateDirectory(Data);
        Play.WaitingWindow = () => Room;
        Play.TakeWaiting = () => _taken = true;
        Play.CloseWaiting = () =>
        {
            Interlocked.Increment(ref _closesAsked);
            return true;
        };

        // What a build leaves beside a game with content, which has a link.
        _game.WriteFile(Path.Combine(Path.GetDirectoryName(_game.Exe)!, "content.dev.json"), "{}");
    }

    private GamePlay Play => _game.Play;

    private string Data => Path.Combine(_game.Root, "app-data");

    /// <summary>Takes the game that waits with Play, and waits for the next to be readied beside it.</summary>
    private (FakeProgram Playing, FakeProgram Next) PlayBesideNext()
    {
        var game = WaitForGame();
        Play.Play();
        Play.Update();
        Until(() => Started.Count == 4, "the next game beside the one that plays");
        Assert.Equal(PlayState.Playing, Play.State);
        return (game, Started[3]);
    }

    private List<FakeProgram> Started => _game.Programs.Started;

    public void Dispose()
    {
        _editor?.Dispose();
        _listener?.Dispose();
        Play.Dispose();
        _game.Dispose();
    }

    private void Step()
    {
        Play.Update();
        Play.Ahead.Update(true);
        Play.Standby.Update(_wanted, true);
    }

    private void Until(Func<bool> done, string what) => TempGame.Until(Play, done, what, Step);

    /// <summary>Plays once, so that the game is built, stops it, and waits for the one that's to be ready for the next Play.</summary>
    private FakeProgram WaitForGame()
    {
        _game.PlayThroughBuild();
        Play.Stop();
        Until(() => Started.Count == 3, "the game that waits");
        return Started[2];
    }

    /// <summary>Has the game answer the editor's call and do the first two things it's asked, as one does that has loaded.</summary>
    private void Load(FakeProgram game)
    {
        var arguments = game.Command.Arguments.ToList();
        _listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        _listener.Bind(new UnixDomainSocketEndPoint(arguments[arguments.IndexOf("--link") + 1]));
        _listener.Listen();
        _editor = _listener.Accept();

        // So that a test which waits for a line that never comes fails.
        _editor.ReceiveTimeout = 10_000;
        _asked = new StreamReader(new NetworkStream(_editor));
        Assert.Equal("pause", _asked.ReadLine());
        Assert.Equal("step", _asked.ReadLine());
        Say("super-link 1\ngame \"Demo\" 60\nplaying\npaused\nok 1\nok 2\n");
    }

    private void Say(string lines) => _editor!.Send(System.Text.Encoding.UTF8.GetBytes(lines));

    [Fact]
    public void Play_goes_on_with_the_game_that_was_loaded_and_frozen_out_of_sight()
    {
        var game = WaitForGame();
        Assert.Equal(_game.PlayedExe, game.Command.FileName);
        Assert.Equal(["--parent-window", "815"], game.Command.Arguments.TakeLast(2));
        Assert.True(game.Command.EndsWithEditor);
        Assert.False(game.Frozen);
        game.Say("seed 7");
        Load(game);
        Until(() => game.Frozen, "the game to be frozen");
        Assert.True(game.Muted);
        Assert.Equal(PlayState.Stopped, Play.State);
        Assert.False(Play.Live.Linked);
        Assert.DoesNotContain(Play.Log.Lines, line => line.Text == "seed 7");

        Play.Play();
        Play.Update();
        Assert.Equal(PlayState.Playing, Play.State);
        Assert.Equal("Playing Demo", Play.Status);
        Assert.Equal(3, Started.Count);
        Assert.True(_taken);
        Assert.False(game.Frozen);
        Assert.True(Play.Live.Paused);

        Assert.Equal("pause", _asked!.ReadLine());
        Say("ok 3\n");
        Until(() => _editor!.Available > 0, "the game to be told to go on");
        Assert.Equal("resume", _asked.ReadLine());
        Say("playing\nok 4\n");
        Until(() => Play.Live is { Linked: true, Paused: false }, "the game to go on");
        Until(() => game.Muted == false, "the game to be heard");
        Assert.Contains(Play.Log.Lines, line => line.Text == "seed 7");
        Assert.False(game.HasExited);
    }

    [Fact]
    public void Play_right_after_stop_shows_the_game_that_was_readied_while_the_last_one_played()
    {
        var (game, next) = PlayBesideNext();
        Until(() => next.Muted == true && game.Muted == false, "only the next one to be muted");
        Play.Stop();

        // It's pressed before the last game is gone.
        Assert.Equal(PlayState.Stopping, Play.State);
        Assert.True(Play.CanPlay);
        Play.Play();
        Until(() => Play.State == PlayState.Playing, "the next game to play");
        Assert.True(game.HasExited);
        Assert.False(next.HasExited);
        Until(() => Started.Count == 5, "one more to be readied");
        Assert.All(Started.Skip(2), started => Assert.Equal(_game.PlayedExe, started.Command.FileName));
    }

    [Fact]
    public void Play_while_the_game_plays_shows_the_one_that_was_readied_beside_it()
    {
        var (game, next) = PlayBesideNext();
        Play.Play();
        Until(() => game.HasExited && Play.State == PlayState.Playing, "the next game to play");
        Assert.False(next.HasExited);
    }

    [Theory]
    [InlineData("app-data/options.json")]
    [InlineData("src/Demo/bin/Debug/net10.0/saves/one.save")]
    public void Loads_the_game_again_when_the_last_one_saved_something_after_it_was_readied(string saved)
    {
        var (_, next) = PlayBesideNext();
        _game.WriteFile(saved, "{}");
        Play.Stop();
        Play.Play();
        Until(() => Play.State == PlayState.Playing && Volatile.Read(ref _closesAsked) > 0, "another game to play");
        Assert.True(next.HasExited);
        Assert.False(Started[4].HasExited);
    }

    [Fact]
    public void Tells_the_next_game_its_driver_when_the_one_that_plays_has_not_drawn_for_long_enough_to_trust_it()
    {
        var game = WaitForGame();
        Assert.DoesNotContain("--gpu", game.Command.Arguments);
        _game.WriteFile("app-data/gpu-backend.json", """{ "State": "Starting" }""");
        Play.Play();
        Until(() => Started.Count == 4, "the next game");
        var arguments = Started[3].Command.Arguments.ToList();
        Assert.Contains("--gpu", arguments);
        Assert.Equal("vulkan", arguments[arguments.IndexOf("--gpu") + 1]);
    }

    [Fact]
    public void Readies_none_beside_a_game_whose_driver_failed()
    {
        var game = WaitForGame();
        _game.WriteFile("app-data/gpu-backend.json", """{ "State": "Failed" }""");
        Play.Play();
        for (int i = 0; i < 50; i++)
        {
            // Time to start one all the same.
            Step();
            Thread.Sleep(3);
        }

        Assert.Equal(PlayState.Playing, Play.State);
        Assert.Equal(3, Started.Count);
        File.Delete(Path.Combine(Data, "gpu-backend.json"));
        Until(() => Started.Count == 4, "the next game");
        Assert.DoesNotContain("--gpu", Started[3].Command.Arguments);
        Assert.False(game.HasExited);
    }

    [Fact]
    public void Play_takes_a_game_that_is_still_loading()
    {
        var game = WaitForGame();
        Play.Play();
        Play.Update();
        Assert.Equal(PlayState.Playing, Play.State);
        Assert.Equal(3, Started.Count);
        Load(game);
        Until(() => _editor!.Available > 0, "the game to be asked once more");
        Assert.Equal("pause", _asked!.ReadLine());
        Say("ok 3\n");
        Until(() => _editor!.Available > 0, "the game to be told to go on");
        Assert.Equal("resume", _asked.ReadLine());
    }

    [Fact]
    public void Ends_the_game_that_waits_when_something_changes_and_readies_the_next_once_that_is_built()
    {
        var game = WaitForGame();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Until(() => Volatile.Read(ref _closesAsked) > 0, "the game to be asked to close");
        Assert.False(game.Killed);
        game.Exit(0);
        Until(() => Started.Count == 4, "the build");
        Assert.Equal("dotnet", Started[3].Command.FileName);
        Started[3].Exit(0);
        Until(() => Started.Count == 5, "the next game that waits");
        Assert.Equal(_game.PlayedExe, Started[4].Command.FileName);
    }

    [Fact]
    public void Play_builds_when_something_changed_a_moment_ago_and_waits_for_the_old_game_to_be_gone()
    {
        var game = WaitForGame();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Until(() => !Play.Standby.IsCurrent, "the change to be seen");
        Play.Play();
        Until(() => Started.Count == 4, "the build");
        Started[3].Exit(0);
        Until(() => Play.Status == "Starting Demo…" || Play.State == PlayState.Playing, "the build to be taken in");
        Until(() => Play.State == PlayState.Playing, "the new game to start");
        Assert.True(game.HasExited);
        Assert.False(_taken);
        Assert.Equal(5, Started.Count);
    }

    [Fact]
    public void Play_starts_the_game_as_usual_when_the_one_that_waited_ended_by_itself()
    {
        var game = WaitForGame();
        game.Exit(3);
        Until(() => !Play.Standby.IsCurrent, "that to be seen");
        Play.Play();
        Until(() => Play.State == PlayState.Playing, "the game to start");
        Assert.False(_taken);
        Assert.Equal(4, Started.Count);
        Started[3].Exit(3);
        Until(() => Play.State == PlayState.Stopped, "it to end");
        Assert.Equal("Demo stopped with exit code 3.", Play.Status);
    }

    [Fact]
    public void Tries_a_game_that_ended_by_itself_again_only_once_something_changed()
    {
        WaitForGame().Exit(3);
        for (int i = 0; i < 50; i++)
        {
            // Time to start another one, which would come before the build.
            Step();
            Thread.Sleep(3);
        }

        _game.WriteFile("src/Demo/Program.cs", "// mended");
        Until(() => Started.Count == 4, "the build");
        Assert.Equal("dotnet", Started[3].Command.FileName);
        Started[3].Exit(0);
        Until(() => Started.Count == 5, "the next game that waits");
        Assert.Equal(_game.PlayedExe, Started[4].Command.FileName);
    }

    [Fact]
    public void Ends_the_game_that_waits_when_the_setting_is_turned_off_and_with_the_editor()
    {
        var game = WaitForGame();
        _wanted = false;
        Until(() => Volatile.Read(ref _closesAsked) > 0, "the game to be asked to close");
        game.Exit(0);
        _wanted = true;
        Until(() => Started.Count == 4, "another game that waits");
        Play.Dispose();
        Assert.True(Started[3].Killed);
    }

    [Fact]
    public void Stop_lets_a_game_close_itself_and_kills_it_only_when_it_does_not()
    {
        var game = _game.PlayThroughBuild();
        bool asked = false;
        Play.CloseGame = () => asked = true;
        Play.Stop();
        Assert.True(asked);
        Assert.False(game.Killed);
        TempGame.Until(Play, () => game.Killed, "the game to be ended all the same");

        TempGame.Until(Play, () => Play.State == PlayState.Stopped, "the game to stop");
        Play.CloseGame = () => false;
        Play.Play();
        TempGame.Until(Play, () => Play.State == PlayState.Playing, "the game to start again");
        _game.Programs.Last.Closes = true;
        Play.Stop();
        Assert.Equal(0, _game.Programs.Last.ExitCode);
        TempGame.Until(Play, () => Play.State == PlayState.Stopped, "the game to stop once more");
    }
}
