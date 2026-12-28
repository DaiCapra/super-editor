using System.Diagnostics;

namespace SuperEditor.Play;

/// <summary>
/// Keeps the running game as quiet as was asked for. A game opens its sound a while after it starts, and Windows
/// remembers what it was told of a program the last time, so each new game is told again, muted or not.
/// </summary>
internal sealed class GameMute
{
    /// <summary>How often a game that has no sound yet is looked at. It's short, as a muted one is heard until then.</summary>
    private static readonly TimeSpan Waiting = TimeSpan.FromMilliseconds(100);

    /// <summary>How often a muted game is told again, as it may have opened its sound on another device.</summary>
    private static readonly TimeSpan Again = TimeSpan.FromSeconds(1);

    private IRunningProgram? _game;
    private bool? _told;
    private bool _asked;
    private long _at;
    private Task<bool>? _telling;

    /// <summary>Tells the game when it's time to. It's done on another thread, as Windows takes a few milliseconds.</summary>
    public void Update(IRunningProgram game, bool muted)
    {
        if (_telling is { IsCompleted: false })
        {
            return;
        }

        if (_telling is { } told)
        {
            _told = told.IsCompletedSuccessfully && told.Result ? _asked : null;
            _telling = null;
        }

        if (game != _game)
        {
            (_game, _told, _at) = (game, null, 0);
        }

        bool heard = _told == muted;
        if ((heard && !muted) || (_at != 0 && _asked == muted && Stopwatch.GetElapsedTime(_at) < (heard ? Again : Waiting)))
        {
            return;
        }

        _asked = muted;
        _at = Stopwatch.GetTimestamp();
        _telling = Task.Run(() => game.Mute(muted));
    }
}
