namespace SuperEditor.Scenes;

/// <summary>
/// An entity of a scene that has another path than it had, as it was renamed or put under another parent. What was under
/// it went along.
/// </summary>
/// <param name="Scene">The scene it's in, by name.</param>
/// <param name="From">The path it had.</param>
/// <param name="To">The path it has.</param>
public sealed record EntityMove(string Scene, string From, string To)
{
    /// <summary>The way back.</summary>
    public EntityMove Back() => new(Scene, To, From);

    /// <summary>The path that an entity has now, or null when it's one that didn't move.</summary>
    public string? Moved(string path) =>
        path == From ? To : ScenePath.IsUnder(path, From) ? To + path[From.Length..] : null;
}
