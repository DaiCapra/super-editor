using SuperEditor.Commands;
using SuperEditor.Live;

namespace SuperEditor.SceneView;

/// <summary>Says what the scene view is of now: the running game while that shows, and else the open scene.</summary>
/// <param name="commands">What changes the open scene's files.</param>
/// <param name="moves">What changes the running game's entities, or null where no game can show.</param>
public sealed class SceneSources(SceneSession session, ICommandRunner commands, LiveMoves? moves = null)
{
    private readonly FileSceneSource _file = new(session, commands);
    private readonly LiveSceneSource? _live = moves is null ? null : new LiveSceneSource(moves, session.Camera);

    public ISceneSource Now => (ISceneSource?)Live ?? _file;

    /// <summary>The running game while the view is of that, or null while it's of the open scene.</summary>
    public LiveSceneSource? Live => moves is { View.InView: true } ? _live : null;

    /// <summary>The running game's entities, whether they're in view or not, or null where no game can show.</summary>
    internal LiveScene? Game => moves?.View.Scene;

    /// <summary>Whether there's a running game to have in view.</summary>
    public bool HasGame => moves is { View.Game.Linked: true };

    /// <summary>Goes from the open scene to the running game, or back.</summary>
    public void Switch() => moves?.View.Show(!moves.View.Showing);

    /// <summary>
    /// Whether the running game is to show but hasn't told of its entities yet. The open scene is still in view for that
    /// moment, and a click there would put the game away.
    /// </summary>
    public bool Waits => moves is { View: { Showing: true, InView: false } };
}
