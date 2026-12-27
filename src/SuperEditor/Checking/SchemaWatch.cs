using System.Diagnostics;
using SuperEditor.Play;

namespace SuperEditor.Checking;

/// <summary>
/// Has the game write its schemas again once its code has changed since it last did, so the form of a record has a field
/// that was just added to it. The code counts as changed once it has stood still for a moment, and one try is made for
/// each change, so code that doesn't build isn't built over and over.
/// </summary>
/// <param name="between">How long there is between two looks at the code. It has to be the same at two of them.</param>
public sealed class SchemaWatch(GamePlay play, ContentCheck check, TimeSpan? between = null)
{
    private readonly TimeSpan _between = between ?? TimeSpan.FromSeconds(2);

    private Task<string>? _look;
    private long _lookedAt;
    private string _seen = "";
    private string _tried = "";

    /// <summary>Looks at the code now and then, and has the schemas written when it's time.</summary>
    /// <param name="awake">
    /// Whether someone is at the editor. Nothing is built while they work elsewhere, as that's likely on this very code.
    /// </param>
    public void Update(bool awake)
    {
        // A build and a second game could be felt in one that plays, and a check that runs writes the schemas itself.
        // What's about to be built ahead of Play, or just didn't build there, needn't be tried here as well.
        if (!awake || play.Profile is not { } profile || play.State != PlayState.Stopped || check.Running || play.Ahead.HoldsBack)
        {
            return;
        }

        if (_look is null)
        {
            if (_lookedAt == 0 || Stopwatch.GetElapsedTime(_lookedAt) >= _between)
            {
                _look = GameBuild.LookAtCode(profile);
            }
        }
        else if (_look.IsCompleted)
        {
            string code = _look.Result;
            bool still = code.Length > 0 && code == _seen;
            (_look, _lookedAt, _seen) = (null, Stopwatch.GetTimestamp(), code);
            if (still && code != _tried)
            {
                _tried = code;
                if (!GameBuild.SchemasAreCurrent(profile, code))
                {
                    check.RefreshByItself();
                }
            }
        }
    }
}
