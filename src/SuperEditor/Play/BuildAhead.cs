using System.Diagnostics;
using SuperEditor.Logging;

namespace SuperEditor.Play;

/// <summary>
/// Builds the game a moment after something it's built from has changed, so that Play has nothing left to build. While
/// the game plays only its content is cooked, which the models in the editor are shown from, as a build could be felt in it. A
/// build that fails isn't tried again until something changes, and Play then builds as it always does. A game the
/// editor has never built is left alone: that first build comes with the first Play.
/// </summary>
/// <param name="quiet">How long nothing has to change before it builds.</param>
public sealed class BuildAhead(GamePlay play, TimeSpan? quiet = null) : IDisposable
{
    private readonly TimeSpan _quiet = quiet ?? TimeSpan.FromSeconds(2);
    private readonly ProgramOutput _output = new(play.Log, play.Profile?.Root);
    private readonly List<FileSystemWatcher> _watchers = [];
    private GameBuilder? _builder;
    private bool _watching;

    /// <summary>When something last changed, which the system says on other threads.</summary>
    private long _changedAt;

    /// <summary>The change that was built last, or tried to be. Another one than <see cref="_changedAt"/> means there's something to do.</summary>
    private long _handled;

    /// <summary>The change that waits for the game to end.</summary>
    private long _left;
    private bool _on;
    private bool _failed;

    /// <summary>The change that was built and works.</summary>
    private long _built;

    /// <summary>Whether the game is about to be built here, or didn't build and nothing has changed since.</summary>
    internal bool HoldsBack => _on && (_failed || _builder is { Going: true } || Volatile.Read(ref _changedAt) != _handled);

    /// <summary>When something last changed, which tells one state of the sources from another.</summary>
    internal long Change => Volatile.Read(ref _changedAt);

    /// <summary>Whether the build is as the sources are now, with nothing to look for.</summary>
    internal bool IsBuilt => _built != 0 && _built == Change;

    /// <summary>Moves on, and builds when it's time.</summary>
    /// <param name="awake">
    /// Whether someone is at the editor and wants this. Nothing is built while they work elsewhere, as that's likely on
    /// this very code. What they changed there is built as soon as they're back.
    /// </param>
    public void Update(bool awake)
    {
        if (play.Profile is not { } profile)
        {
            return;
        }

        _output.Drain();
        _builder ??= new GameBuilder(play, _output);
        if (_builder.Going)
        {
            if (_builder.Update() is { } outcome)
            {
                Ended(profile, outcome);
            }

            return;
        }

        _on = awake && GameBuild.WasBuilt(profile);
        if (!_on)
        {
            return;
        }

        Watch(profile);
        long changed = Volatile.Read(ref _changedAt);
        bool playing = play.State == PlayState.Playing;
        if (changed == _handled || (playing ? play.Replacing || changed == _left : play.State != PlayState.Stopped)
            || Stopwatch.GetElapsedTime(changed) < _quiet)
        {
            return;
        }

        _handled = changed;
        _left = 0;
        _failed = false;
        _output.ClearProblems();
        _builder.Begin(triesAll: false, wants: plan => play.State != PlayState.Playing || plan.Size == BuildSize.Content);
    }

    public void Dispose()
    {
        _builder?.Kill();
        _watchers.ForEach(watcher => watcher.Dispose());
    }

    private void Ended(GameProfile profile, BuildOutcome outcome)
    {
        _builder!.Release();
        switch (outcome)
        {
            case BuildOutcome.Built:
                _built = _handled;
                break;
            case BuildOutcome.Left:
                (_left, _handled) = (_handled, 0);
                break;
            case BuildOutcome.Failed:
                _failed = true;
                play.Log.Add(LogKind.Editor, _builder.NotStarted is { } why ? $"{profile.Name} couldn't be built: {why}" : $"{profile.Name} doesn't build as it is now.", problem: true);
                break;
        }
    }

    /// <summary>Begins to listen for changes. What changed before that, such as while the editor was closed, counts as one.</summary>
    private void Watch(GameProfile profile)
    {
        if (_watching)
        {
            return;
        }

        _watching = true;
        _changedAt = Stopwatch.GetTimestamp() - (long)(_quiet.TotalSeconds * Stopwatch.Frequency);
        foreach (string folder in SourceStamp.Folders(profile))
        {
            try
            {
                var watcher = new FileSystemWatcher(folder) { IncludeSubdirectories = true, InternalBufferSize = 64 * 1024 };
                watcher.Changed += (_, e) => Note(e.Name);
                watcher.Created += (_, e) => Note(e.Name);
                watcher.Deleted += (_, e) => Note(e.Name);
                watcher.Renamed += (_, e) => Note(e.Name);

                // It has missed something, so anything may have changed.
                watcher.Error += (_, _) => Note(null);
                _watchers.Add(watcher);
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception exception) when (exception is IOException or ArgumentException or UnauthorizedAccessException)
            {
                // Play finds what changed there.
            }
        }
    }

    private void Note(string? name)
    {
        if (name is null || !SourceStamp.IsLeftOut(name))
        {
            Volatile.Write(ref _changedAt, Stopwatch.GetTimestamp());
        }
    }
}
