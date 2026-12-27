using SuperEditor.Scenes;

namespace SuperEditor.Live;

/// <summary>Where a change to the place of one of the running game's entities goes.</summary>
/// <param name="Entity">The open scene's entity whose place in the file changes, or null when no file does.</param>
/// <param name="Component">What that entity's file has for the place, such as <c>transform</c>, or <c>flame/transform</c> for one inside the scene it places.</param>
/// <param name="Note">Where it goes, said for whoever is about to move it.</param>
public sealed record LivePlace(string? Entity, string Component, string Note)
{
    /// <summary>Whether it's kept once the game ends.</summary>
    public bool Saved => Entity is not null;
}

/// <summary>
/// Tells where a change to the place of one of the running game's entities goes: into the open scene's file, or only into
/// the game when that file has no place for it.
/// </summary>
internal sealed class LivePlaces(LiveView live, SceneSession session)
{
    /// <summary>Where a change to an entity's place goes, or null when the game has no such entity or it has no place.</summary>
    public LivePlace? Of(string id)
    {
        if (live.Game.World.Entities.GetValueOrDefault(id) is not { } entity || !entity.Components.ContainsKey(LiveWorld.Transform))
        {
            return null;
        }

        if (entity.Path is not { } path || entity.Scene is not { } scene)
        {
            return Unsaved("The game made it, so moving it isn't saved.");
        }

        if (scene != session.Name)
        {
            return Unsaved($"It's from {scene}, which isn't the open scene, so moving it isn't saved.");
        }

        if (live.Origins.KeyOf(id) is not { } key)
        {
            return Unsaved($"{scene} has no {path} any more, so moving it isn't saved.");
        }

        if (!IsWhereTheFileHasIt(entity))
        {
            return Unsaved("The game has put it under another entity than the file has it under, so moving it isn't saved.");
        }

        if (IsPlacedByCode(entity))
        {
            return Unsaved($"The game's code may have placed this {scene}, and the file doesn't say where, so moving it isn't saved.");
        }

        string owner = WholeScene.OwnerOf(key);
        string copies = live.Origins.IdsOf(key).Count > 1 ? $", and changes every {scene} in the game" : "";
        return WholeScene.PathInside(key) is { } inside
            ? new LivePlace(owner, $"{inside}{ScenePath.Separator}{SceneTransform.Component}", $"Moving it is saved in {scene}, for what {owner} places alone{copies}.")
            : new LivePlace(owner, SceneTransform.Component, $"Moving it is saved in {scene}, as where it starts{copies}.");
    }

    private static LivePlace Unsaved(string note) => new(null, SceneTransform.Component, note);

    /// <summary>
    /// Whether an entity has the parent in the game that its file gives it. The file's numbers count from that one, so
    /// those from under another, such as the hand that picked a sword up, would mean nothing there.
    /// </summary>
    private bool IsWhereTheFileHasIt(LiveEntity entity)
    {
        var above = entity.Parent is { } parent ? live.Game.World.Entities.GetValueOrDefault(parent) : null;
        return ScenePath.ParentOf(entity.Path!) is { } path ? above?.Scene == entity.Scene && above?.Path == path : entity.Parent is null;
    }

    /// <summary>
    /// Whether an entity at the top of its scene may stand where code put it. The game doesn't say which scenes it opened
    /// and which its code placed, such as a torch, and there the file's place counts from the one the code gave. A scene
    /// that's there several times was placed, and so, most likely, was one with a single entity at its top beside others.
    /// </summary>
    private bool IsPlacedByCode(LiveEntity entity) =>
        ScenePath.ParentOf(entity.Path!) is null
        && (live.Origins.IdsOf(entity.Path!).Count > 1
            || (session.Whole!.Scene.Entities.Count == 1 && live.Game.World.Entities.Values.Any(other => other.Scene is { } scene && scene != entity.Scene)));
}
