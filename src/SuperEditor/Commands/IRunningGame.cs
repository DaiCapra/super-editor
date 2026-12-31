namespace SuperEditor.Commands;

/// <summary>The project's game while it plays, for a command that takes something from it.</summary>
public interface IRunningGame
{
    /// <summary>The game's entities as they are now, as a scene file. It waits for the game, which answers within a frame or two.</summary>
    /// <exception cref="CommandRefused">No game is running, or it can't.</exception>
    GameCapture Capture();

    /// <summary>The same for one entity and what's under it. It's the only one at the top of the file, and has its place there from what it's under in the game.</summary>
    /// <param name="entity">Its id, such as <c>#12.0</c>.</param>
    /// <exception cref="CommandRefused">No game is running, it has no such entity, or it can't.</exception>
    GameCapture Capture(string entity);

    /// <summary>Tells the game that a command has changed these files, so it can have what's in them now. It doesn't wait.</summary>
    /// <param name="names">What they're called in the project. Some may be gone.</param>
    void Wrote(ProjectFolder project, IEnumerable<string> names);
}

/// <summary>A running game's entities as a scene file.</summary>
/// <param name="Scene">The file's text, on one line.</param>
/// <param name="LeftOut">What no file can hold and so isn't in it.</param>
public sealed record GameCapture(string Scene, IReadOnlyList<LeftOut> LeftOut);

/// <summary>A component, or a field of one, that a scene file can't have.</summary>
/// <param name="What">Its name, such as <c>hunger</c> or <c>model.texture</c>.</param>
/// <param name="Entities">How many entities it was left out of.</param>
/// <param name="Why">What's in the way, to go after its name in a sentence.</param>
public sealed record LeftOut(string What, int Entities, string Why);
