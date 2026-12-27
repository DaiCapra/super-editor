using SuperEditor.Play;
using SuperEditor.Tasks;

namespace SuperEditor.Tests.Play;

public sealed class BuildAheadTests : IDisposable
{
    private readonly TempGame _game = new();
    private readonly BuildAhead _ahead;
    private bool _awake = true;

    public BuildAheadTests() => _ahead = new BuildAhead(_game.Play, TimeSpan.FromMilliseconds(60));

    public void Dispose()
    {
        _ahead.Dispose();
        _game.Dispose();
    }

    private int Started => _game.Programs.Started.Count;

    private void Step()
    {
        _game.Play.Update();
        _ahead.Update(_awake);
    }

    private void Until(Func<bool> done, string what) => TempGame.Until(_game.Play, done, what, Step);

    private void StaysAt(int programs)
    {
        for (int i = 0; i < 100; i++)
        {
            Step();
            Thread.Sleep(3);
        }

        Assert.Equal(programs, Started);
    }

    /// <summary>Plays the game once and stops it, so that the editor has built it.</summary>
    private void PlayOnce()
    {
        _game.PlayThroughBuild();
        _game.Play.Stop();
        Until(() => _game.Play.State == PlayState.Stopped, "the game to stop");
        StaysAt(2);
    }

    [Fact]
    public void Leaves_a_game_alone_that_was_never_built()
    {
        StaysAt(0);
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        StaysAt(0);
    }

    [Fact]
    public void Builds_what_changed_so_that_play_only_starts_the_game()
    {
        PlayOnce();
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        Until(() => Started == 3, "the build");
        Assert.Equal("msbuild", _game.Programs.Last.Command.Arguments[0]);
        Assert.Equal(PlayState.Stopped, _game.Play.State);
        Assert.Equal("Building Demo", _game.Play.Tasks.Running?.Title);

        // Play waits for the build that runs and then has nothing to build.
        _game.Play.Play();
        StaysAt(3);
        _game.Programs.Last.Exit(0);
        Until(() => _game.Play.State == PlayState.Playing, "the game to start");
        Assert.Equal(4, Started);
        Assert.Equal(_game.PlayedExe, _game.Programs.Last.Command.FileName);
        Assert.Null(_game.Play.Tasks.Running);
    }

    [Fact]
    public void Tries_a_build_that_fails_once_until_something_changes_again()
    {
        PlayOnce();
        _game.WriteFile("src/Demo/Program.cs", "half a line");
        Until(() => Started == 3, "the build");
        _game.Programs.Last.Exit(1);
        StaysAt(3);
        Assert.Contains(_game.Play.Log.Lines, line => line.Problem && line.Text == "Demo doesn't build as it is now.");
        Assert.Equal(TaskOutcome.Failed, _game.Play.Tasks.All[0].Outcome);

        _game.WriteFile("src/Demo/Program.cs", "// a whole line");
        Until(() => Started == 4, "the next build");
    }

    [Fact]
    public void Waits_for_someone_to_be_at_the_editor_and_for_a_game_that_plays_to_end()
    {
        PlayOnce();
        _awake = false;
        _game.WriteFile("src/Demo/Program.cs", "// changed");
        StaysAt(2);
        _awake = true;
        Until(() => Started == 3, "the build");
        _game.Programs.Last.Exit(0);
        Until(() => _game.Play.Tasks.Running is null, "it to end");

        _game.Play.Play();
        Until(() => _game.Play.State == PlayState.Playing, "the game to start");
        _game.WriteFile("src/Demo/Program.cs", "// changed once more");
        StaysAt(4);
        _game.Play.Stop();
        Until(() => Started == 5, "the build after it");
    }
}
