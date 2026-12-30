using SuperEditor.Scenes;

namespace SuperEditor.SceneView;

/// <summary>
/// What the scene view is of: the open scene as its files have it, or the running game. The view draws, picks and drags the
/// same way whichever it is, and only this knows where an entity comes from and where a change to it goes.
/// </summary>
public interface ISceneSource
{
    /// <summary>
    /// Everything that shows and where it stands, parents before their children. It's a new list whenever any of that
    /// changes, and it holds the same entities in the same order until <see cref="Revision"/> changes.
    /// </summary>
    IReadOnlyList<PlacedEntity> Placed { get; }

    /// <summary>Another number once there are other entities, or other models on them.</summary>
    int Revision { get; }

    /// <summary>The name of the scene that's open, or null where entities don't come from one.</summary>
    string? Scene { get; }

    /// <summary>
    /// Another number once the numbers a drag counts from were read again, so that the drag goes on from the new ones. A game
    /// changes its numbers all the time, and a drag there goes on from those it began with.
    /// </summary>
    int Reading { get; }

    /// <summary>The key of the selected entity, which has the handle, or null when nothing is selected.</summary>
    string? Selected { get; }

    /// <summary>The key of every selected entity. It's a new list whenever it changes.</summary>
    IReadOnlyList<string> Selection { get; }

    /// <summary>Another number once the selected entity has other components than <see cref="Placed"/> had for it before, without that being a new list.</summary>
    int Components { get; }

    /// <summary>Whether the points on a component's shape can be dragged.</summary>
    bool HasShapePoints { get; }

    bool IsSelected(string key);

    /// <summary>Whether an entity is one of the selected ones or under one of them.</summary>
    bool IsWithinSelection(string key);

    /// <summary>The numbers of an entity's transform as it shows, with what's tried on it, or null when it has none.</summary>
    TransformValues? ValuesOf(string key);

    /// <summary>Where the handle on the selected entity stands among these entities, or null when there's none.</summary>
    HandlePlace? HandleIn(IReadOnlyList<PlacedEntity> placed);

    /// <summary>Those of these entities that a handle can change, with the numbers they have now.</summary>
    IReadOnlyList<HandledEntity> Handled(IReadOnlyList<string> keys);

    /// <summary>What a handle changes: the selected entities that aren't under another selected one.</summary>
    IReadOnlyList<string> SelectedTops { get; }

    /// <summary>Whether an entity that was taken hold of is still there to be changed the same way.</summary>
    bool Has(HandledEntity entity);

    /// <summary>Shows entities with these transforms, and changes nothing yet. An entity that isn't among them is where it was.</summary>
    /// <param name="from">The entities as they were when the change began, so that only what's another number is changed.</param>
    void Try(IReadOnlyDictionary<string, TransformValues> transforms, IReadOnlyList<HandledEntity> from);

    /// <summary>Shows everything where it really is again.</summary>
    void StopTrying();

    /// <summary>Makes what's tried so, and says whether there was anything to change.</summary>
    bool Drop();

    /// <summary>Selects what was clicked, or nothing for a click on nothing.</summary>
    /// <param name="key">What brought it here, for something inside a placed scene.</param>
    /// <param name="more">Whether it's added to what's selected, or taken out of it.</param>
    /// <param name="inside">What was clicked itself.</param>
    void Click(string? key, bool more, string? inside = null);

    /// <summary>Selects what a box was dragged over.</summary>
    void SelectIn(IReadOnlyList<string> keys, bool more);

    /// <summary>Has the tree beside the view show where the selected entity is.</summary>
    void RevealSelected();

    /// <summary>Points the camera at what's selected and everything under it, or at everything when nothing is.</summary>
    void FrameSelection();

    /// <summary>Puts what's selected on what's below it.</summary>
    void DropToFloor();
}
